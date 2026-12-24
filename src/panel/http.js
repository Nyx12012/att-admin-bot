const http = require('http');
const fs = require('fs');
const path = require('path');

const WEB = path.resolve(__dirname, '..', '..', 'web');
const MAX_BODY = 65536;
const PAGES = { '/': 'index.html', '/console': 'console.html', '/audit': 'audit.html', '/inventory': 'inventory.html' };
const TOP = /^\/([A-Za-z0-9_-]+\.(?:html|js|css|json))$/;
const FONT = /^\/fonts\/([A-Za-z0-9_-]+\.(?:woff2|txt))$/;
const ITEM = /^\/items\/(\d{1,9})$/;
const HIDDEN = new Set(['catalogue.json']);
const TYPES = {
  '.html': 'text/html; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.js': 'text/javascript; charset=utf-8',
  '.json': 'application/json; charset=utf-8',
  '.txt': 'text/plain; charset=utf-8',
  '.woff2': 'font/woff2',
  '.png': 'image/png',
  '.jpg': 'image/jpeg',
};
const SAFETY = {
  'Content-Security-Policy': "default-src 'self'; img-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'",
  'X-Frame-Options': 'DENY',
  'X-Content-Type-Options': 'nosniff',
  'Referrer-Policy': 'no-referrer',
  'Cross-Origin-Resource-Policy': 'same-origin',
};

function inside(file) {
  const rel = path.relative(WEB, file);
  return rel && !rel.startsWith('..') && !path.isAbsolute(rel);
}

function fileFor(urlPath) {
  let name = null;
  if (PAGES[urlPath]) name = PAGES[urlPath];
  let m = urlPath.match(TOP);
  if (m && !HIDDEN.has(m[1])) name = m[1];
  m = urlPath.match(FONT);
  if (m) name = path.join('fonts', m[1]);
  m = urlPath.match(ITEM);
  if (m) {
    for (const ext of ['.png', '.jpg']) {
      const f = path.join(WEB, 'items', `${m[1]}${ext}`);
      if (fs.existsSync(f)) return f;
    }
    return null;
  }
  if (!name) return null;
  const file = path.join(WEB, name);
  if (!inside(file)) return null;
  try {
    return fs.statSync(file).isFile() ? file : null;
  } catch {
    return null;
  }
}

function pictures() {
  try {
    return fs.readdirSync(path.join(WEB, 'items')).map((f) => f.match(/^(\d+)\.(?:png|jpg)$/)).filter(Boolean).map((m) => Number(m[1])).sort((a, b) => a - b);
  } catch {
    return [];
  }
}

class Request {
  constructor(raw, url, body) {
    this.method = raw.method;
    this.path = url.pathname;
    this.query = url.searchParams;
    this.headers = raw.headers;
    this.body = body;
    this.remote = raw.socket.remoteAddress || '?';
    this.origin = `http://${String(raw.headers.host || '').toLowerCase()}`;
  }

  arg(name) {
    return this.query.get(name);
  }

  json() {
    try {
      const v = JSON.parse(this.body);
      return v && typeof v === 'object' && !Array.isArray(v) ? v : null;
    } catch {
      return null;
    }
  }

  cookie(name) {
    for (const part of String(this.headers.cookie || '').split(';')) {
      const k = part.indexOf('=');
      if (k > 0 && part.slice(0, k).trim() === name) return part.slice(k + 1).trim();
    }
    return null;
  }
}

function send(res, code, type, body, extra = {}) {
  res.writeHead(code, { 'Content-Type': type, 'Content-Length': body.length, 'Cache-Control': 'no-store', ...SAFETY, ...extra, Connection: 'close' });
  res.end(body);
}

function sendJson(res, code, obj, extra) {
  send(res, code, TYPES['.json'], Buffer.from(JSON.stringify(obj)), extra);
}

class Web {
  constructor(handler, hosts) {
    this.handler = handler;
    this.hosts = hosts;
    this.server = http.createServer((req, res) => this.serve(req, res));
    this.server.requestTimeout = 15000;
    this.server.headersTimeout = 10000;
    this.server.maxConnections = 64;
  }

  listen(host, port) {
    return new Promise((resolve, reject) => {
      const onError = (e) => reject(e);
      this.server.once('error', onError);
      this.server.listen(port, host, () => {
        this.server.off('error', onError);
        this.server.on('error', (e) => console.error(`[panel] ${e.message}`));
        resolve(this.server.address().port);
      });
    });
  }

  close() {
    return new Promise((resolve) => {
      this.server.close(() => resolve());
      if (this.server.closeAllConnections) this.server.closeAllConnections();
    });
  }

  serve(req, res) {
    const chunks = [];
    let size = 0;
    let dropped = false;
    req.on('data', (c) => {
      if (dropped) return;
      size += c.length;
      if (size > MAX_BODY) {
        dropped = true;
        sendJson(res, 413, { ok: false, error: 'too much data' });
        req.destroy();
        return;
      }
      chunks.push(c);
    });
    req.on('end', () => {
      if (dropped) return;
      this.answer(req, res, Buffer.concat(chunks).toString('utf8')).catch((e) => {
        console.error('[panel]', e);
        if (!res.headersSent) sendJson(res, 500, { ok: false, error: 'the panel hit an error, see the bot window' });
      });
    });
  }

  async answer(raw, res, body) {
    const host = String(raw.headers.host || '').toLowerCase();
    if (!this.hosts().includes(host)) return sendJson(res, 421, { ok: false, error: 'wrong host' });
    let url;
    try {
      url = new URL(raw.url, `http://${host}`);
    } catch {
      return sendJson(res, 400, { ok: false, error: 'bad address' });
    }
    if (!url.pathname.startsWith('/api/')) return this.page(raw, res, url.pathname);
    const reply = await this.handler(new Request(raw, url, body));
    const extra = reply.cookie ? { 'Set-Cookie': reply.cookie } : {};
    return sendJson(res, reply.code, reply.body, extra);
  }

  page(raw, res, urlPath) {
    if (raw.method !== 'GET' && raw.method !== 'HEAD') return sendJson(res, 405, { ok: false, error: 'method not allowed' });
    const file = fileFor(urlPath);
    if (!file) return sendJson(res, 404, { ok: false, error: 'not found' });
    const type = TYPES[path.extname(file).toLowerCase()] || 'application/octet-stream';
    const cache = /[\\/](fonts|items)[\\/]/.test(file) ? { 'Cache-Control': 'max-age=3600' } : {};
    const body = fs.readFileSync(file);
    if (raw.method === 'HEAD') {
      res.writeHead(200, { 'Content-Type': type, 'Content-Length': body.length, 'Cache-Control': 'no-store', ...SAFETY, ...cache });
      return res.end();
    }
    return send(res, 200, type, body, cache);
  }
}

module.exports = { Web, WEB, fileFor, pictures };
