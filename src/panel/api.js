const fs = require('fs');
const path = require('path');
const { AREAS } = require('../game/server');
const { cleanText, quoteName, isSafeName } = require('../game/text');
const inv = require('./inventory');
const { Sessions } = require('./sessions');
const { WEB, pictures } = require('./http');
const { version } = require('../../package.json');

const COOKIE = 'botpanel';
const RANK = { moderator: 1, admin: 2, owner: 3 };
const WORD = /^[A-Za-z0-9:._-]{1,40}$/;
const HOLES = /\{([a-z]+)(?::([a-z]+))?\}/g;
const NUMBER = /^-?\d+(\.\d+)?([eE][-+]?\d+)?$/;
const ACTIONS_PER_MINUTE = 60;

const ROUTES = {
  '/api/players': ['GET', 'players'],
  '/api/places': ['GET', 'places'],
  '/api/catalogue': ['GET', 'catalogue'],
  '/api/run': ['POST', 'run'],
  '/api/console': ['POST', 'console'],
  '/api/audit': ['GET', 'audit'],
  '/api/inv/status': ['GET', 'invStatus'],
  '/api/inv/pictures': ['GET', 'invPictures'],
  '/api/inv/read': ['GET', 'invRead'],
  '/api/inv/backups': ['GET', 'invBackups'],
  '/api/inv/show': ['GET', 'invShow'],
  '/api/inv/diff': ['GET', 'invDiff'],
  '/api/inv/backup': ['POST', 'invBackup'],
  '/api/inv/restore': ['POST', 'invRestore'],
  '/api/inv/unqueue': ['POST', 'invUnqueue'],
  '/api/inv/set': ['POST', 'invSet'],
  '/api/inv/move': ['POST', 'invMove'],
  '/api/inv/edits': ['GET', 'invEdits'],
};

function ok(body = {}) {
  return { code: 200, body: { ok: true, ...body } };
}

function fail(code, error, extra = {}) {
  return { code, body: { ok: false, error, ...extra } };
}

function off(r) {
  if (r.off) return { code: 200, body: { ok: false, off: true, why: r.why, error: r.why } };
  return fail(200, r.error || 'no answer');
}

function loadCatalogue() {
  const root = JSON.parse(fs.readFileSync(path.join(WEB, 'catalogue.json'), 'utf8'));
  return root.entries.map((raw) => {
    const role = String(raw.role || '').toLowerCase();
    if (!RANK[role]) throw new Error(`catalogue entry ${raw.id} has no role`);
    return {
      raw,
      id: raw.id,
      verb: raw.verb,
      template: raw.template,
      role,
      destructive: raw.destructive === true,
      needsTarget: raw.template.includes('{target}'),
      needsMe: raw.template.includes('{me}'),
      args: (raw.args || []).map((a) => ({
        name: a.name,
        kind: a.kind,
        min: a.min ?? -Infinity,
        max: a.max ?? Infinity,
        options: (a.options || []).map((o) => String(o && typeof o === 'object' ? o.value : o)),
      })),
    };
  });
}

function value(a, v) {
  if (a.options.length) return a.options.includes(v) ? { text: v } : { error: `${a.name} must be one of the listed choices` };
  if (a.kind === 'message') {
    const t = cleanText(v, 200);
    return t ? { text: `"${t}"` } : { error: `${a.name} is empty` };
  }
  if (a.kind === 'number') {
    const n = Number(v);
    if (!NUMBER.test(v) || !Number.isFinite(n) || n < a.min || n > a.max) return { error: `${a.name} must be a number${a.min > -Infinity ? ` from ${a.min} to ${a.max}` : ''}` };
    return { text: String(n) };
  }
  if (a.kind === 'place') return AREAS.includes(v) ? { text: v } : { error: 'that place is not on this map' };
  return WORD.test(v) ? { text: v } : { error: `${a.name} may only use letters, digits and : . _ -` };
}

function build(entry, target, me, args) {
  let error = null;
  const line = entry.template.replace(HOLES, (m, kind, name) => {
    if (error) return '';
    if (kind === 'target') return target;
    if (kind === 'me') return me;
    const a = kind === 'arg' ? entry.args.find((x) => x.name === name) : null;
    if (!a) {
      error = kind === 'arg' ? `the button has no field ${name}` : 'the button is broken';
      return '';
    }
    const given = Object.prototype.hasOwnProperty.call(args, name) && args[name] != null ? String(args[name]).trim() : '';
    const v = value(a, given);
    if (v.error) error = v.error;
    return v.text || '';
  });
  return error ? { error } : { line };
}

function ref(p) {
  return p.id != null ? String(p.id) : quoteName(p.username);
}

function clean(e) {
  return String(e && e.message ? e.message : e).replace(/\s+/g, ' ').trim().slice(0, 300);
}

function plain(r) {
  if (!r.ok) return `Failed: ${r.error || 'no answer'}`;
  if (r.json != null) {
    const j = JSON.stringify(r.json);
    return j.length > 400 ? `${j.slice(0, 400)}...` : j;
  }
  if (r.text && r.text !== 'Success') return r.text;
  return 'Done';
}

function raw(r) {
  return { text: r.text ?? null, error: r.error ?? null, ms: r.ms, json: r.json ?? null };
}

function tick(text) {
  return String(text).replace(/`/g, "'").slice(0, 200);
}

class Api {
  constructor(panel) {
    this.panel = panel;
    this.bot = panel.bot;
    this.entries = loadCatalogue();
    this.help = new Map();
    this.hits = new Map();
    this.pictures = null;
  }

  get sessions() {
    return this.panel.sessions;
  }

  forget(server) {
    this.help.delete(server.id);
  }

  limit(key, perMinute) {
    const now = Date.now();
    const list = (this.hits.get(key) || []).filter((t) => now - t < 60000);
    if (list.length >= perMinute) {
      this.hits.set(key, list);
      return true;
    }
    list.push(now);
    this.hits.set(key, list);
    if (this.hits.size > 5000) for (const [k, v] of this.hits) if (!v.some((t) => now - t < 60000)) this.hits.delete(k);
    return false;
  }

  limited(c) {
    return this.limit(c.who.key, ACTIONS_PER_MINUTE) || this.limit(`a:${c.req.remote}`, ACTIONS_PER_MINUTE * 2);
  }

  deny(req, who, code, why, server = null) {
    this.panel.record(server, who ? who.tag : req.remote, 'denied', req.path, '', false, why);
    return fail(code, why);
  }

  identify(req) {
    return this.sessions.find(req.cookie(COOKIE));
  }

  serverFor(who, wanted) {
    const ids = Object.keys(who.roles || {}).filter((id) => this.bot.servers.has(id));
    let id = null;
    if (wanted) id = ids.includes(wanted) ? wanted : null;
    else id = ids.includes(who.home) ? who.home : ids[0] || null;
    return id ? this.bot.servers.get(id) : null;
  }

  async handle(req) {
    if (req.method === 'POST') {
      if (!/^application\/json/i.test(String(req.headers['content-type'] || ''))) return this.deny(req, null, 415, 'POST needs application/json');
      if (!req.headers.origin || String(req.headers.origin).toLowerCase() !== req.origin) return this.deny(req, null, 403, 'POST from another site');
    } else if (req.method !== 'GET') {
      return fail(405, 'method not allowed');
    }
    if (req.path === '/api/redeem') return req.method === 'POST' ? this.redeem(req) : fail(405, 'use POST');
    const who = this.identify(req);
    if (!who) return fail(401, 'sign in with a new link from /panel in Discord');
    if (req.path === '/api/me') return this.me(req, who);
    if (req.path === '/api/signout') return req.method === 'POST' ? this.signout(req, who) : fail(405, 'use POST');
    const route = ROUTES[req.path];
    if (!route) return fail(404, 'no such route');
    if (req.method !== route[0]) return fail(405, `use ${route[0]}`);
    const server = this.serverFor(who, req.arg('server'));
    if (!server) return this.deny(req, who, 403, 'you have no panel role on that server');
    if (await this.panel.modOf(server)) return fail(409, `${server.name} runs its own TavernPanel, which serves its panel. Use /panel in Discord for a link to it.`);
    return this[route[1]]({ req, who, server, level: who.roles[server.id] });
  }

  redeem(req) {
    if (this.limit(`r:${req.remote}`, 10)) return fail(429, 'too many tries, wait a minute');
    const body = req.json();
    const got = body && typeof body.token === 'string' ? this.sessions.redeem(body.token) : null;
    if (!got) {
      this.panel.record(null, req.remote, 'redeem', '', '', false, 'link unknown, used or expired');
      return fail(403, 'this link was used already or has expired, ask for a new one with /panel in Discord');
    }
    this.panel.record(null, got.who.tag, 'redeem', '', '', true, `signed in from ${req.remote}`);
    const r = ok({ name: got.who.tag });
    r.cookie = `${COOKIE}=${got.session}; Path=/; HttpOnly; SameSite=Strict; Max-Age=${Math.floor(Sessions.SESSION_MS / 1000)}`;
    return r;
  }

  signout(req, who) {
    this.sessions.end(req.cookie(COOKIE));
    this.panel.record(null, who.tag, 'signout', '', '', true, '');
    const r = ok();
    r.cookie = `${COOKIE}=; Path=/; HttpOnly; SameSite=Strict; Max-Age=0`;
    return r;
  }

  me(req, who) {
    const server = this.serverFor(who, req.arg('server')) || this.serverFor(who, null);
    if (!server) return this.deny(req, who, 403, 'you have no panel role on any server of this bot');
    const level = who.roles[server.id];
    const link = this.bot.links.of(server, who.user);
    const servers = Object.keys(who.roles).filter((id) => this.bot.servers.has(id)).map((id) => {
      const s = this.bot.servers.get(id);
      return { id, name: s.name, role: who.roles[id], tavernpanel: Boolean(this.panel.mod.get(id)) };
    });
    return ok({
      name: link ? link.username : who.tag,
      discord: who.tag,
      local: false,
      role: level,
      console: level === 'owner',
      version,
      brand: 'ATT Admin Bot',
      server: server.id,
      servers,
      inventory: true,
    });
  }

  async fresh(server) {
    if (server.online && Date.now() - (server.rosterAt || 0) > 15000) await server.refreshRoster().catch(() => {});
  }

  async players(c) {
    if (!c.server.online) return fail(503, `${c.server.name} is not connected right now`);
    await this.fresh(c.server);
    return ok({ players: c.server.players().map((p) => ({ id: p.id ?? p.username, name: p.username })) });
  }

  places() {
    return ok({ places: [...AREAS].sort() });
  }

  async present(server, entry) {
    const [module, verb] = String(entry.verb).split(' ');
    let cache = this.help.get(server.id);
    if (!cache) {
      cache = new Map();
      this.help.set(server.id, cache);
    }
    if (!cache.has(module)) {
      let text;
      try {
        const r = await server.run(`help ${module}`, { allowError: true, timeout: 15000 });
        const extra = r.result == null ? '' : typeof r.result === 'string' ? r.result : JSON.stringify(r.result);
        text = r.error ? '' : `${r.resultString ?? ''} ${extra}`.trim();
      } catch {
        return null;
      }
      cache.set(module, text);
    }
    const text = cache.get(module);
    if (!verb) return text.length > 0;
    return new RegExp(`(^|[^A-Za-z0-9-])${verb.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')}([^A-Za-z0-9-]|$)`, 'i').test(text);
  }

  async catalogue(c) {
    const all = c.level === 'owner' && c.req.arg('all') === '1';
    const entries = [];
    for (const e of this.entries) {
      if (RANK[e.role] > RANK[c.level]) continue;
      const present = await this.present(c.server, e);
      if (present === false && !all) continue;
      const o = structuredClone(e.raw);
      if (c.level !== 'owner') delete o.template;
      o.present = present !== false;
      o.needsTarget = e.needsTarget;
      o.needsMe = e.needsMe;
      entries.push(o);
    }
    return ok({ entries });
  }

  async exec(server, line) {
    const t = Date.now();
    try {
      const r = await server.run(line, { allowError: true, timeout: 30000 });
      const ms = Date.now() - t;
      if (r.error) return { ok: false, error: clean(r.error), ms };
      let text = r.resultString ?? null;
      let json = null;
      if (r.result != null && typeof r.result !== 'string') json = r.result;
      else if (typeof r.result === 'string' && r.result) text = r.result;
      return { ok: true, text, json, ms };
    } catch (e) {
      return { ok: false, error: clean(e), ms: Date.now() - t };
    }
  }

  async run(c) {
    if (this.limited(c)) return this.deny(c.req, c.who, 429, 'too many actions, wait a minute', c.server);
    const body = c.req.json();
    if (!body) return fail(400, 'bad JSON');
    const id = typeof body.id === 'string' ? body.id : null;
    const e = id ? this.entries.find((x) => x.id === id) : null;
    if (!e || RANK[e.role] > RANK[c.level]) return this.deny(c.req, c.who, 403, `button ${id || '?'} is not yours to press`, c.server);
    if (!c.server.online) return fail(503, `${c.server.name} is not connected right now`);
    if ((await this.present(c.server, e)) === false) return fail(400, `this server has no '${e.verb}' command`);
    await this.fresh(c.server);
    let target = null;
    let me = null;
    if (e.needsTarget) {
      target = c.server.players().find((p) => String(p.id ?? p.username) === String(body.target ?? '')) || null;
      if (!target || !isSafeName(target.username)) return fail(400, 'pick a player who is online');
    }
    if (e.needsMe) {
      const link = this.bot.links.of(c.server, c.who.user);
      me = link ? c.server.roster.get(String(link.username).toLowerCase()) : null;
      if (!me) return fail(400, link ? 'you need to be online for this button' : 'link your game account with /link in Discord to use the Me buttons');
    }
    const args = body.args && typeof body.args === 'object' && !Array.isArray(body.args) ? body.args : {};
    const built = build(e, target ? ref(target) : '', me ? ref(me) : '', args);
    if (built.error) return fail(400, built.error);
    const { line } = built;
    const label = String(e.raw.label);
    const name = target ? target.username : '';
    if (e.destructive) {
      const what = `run\n${c.server.id}\n${e.id}\n${line}`;
      if (!body.hash) {
        const hash = this.sessions.confirm(c.who.key, what);
        const pv = { preview: true, hash, text: `${label}${name ? `: ${name}` : ''}. Press Confirm to do it.` };
        if (c.level === 'owner') pv.line = line;
        return ok(pv);
      }
      if (!this.sessions.take(String(body.hash), c.who.key, what)) return this.deny(c.req, c.who, 409, 'the confirm does not match this action, press the button again', c.server);
    }
    const r = await this.exec(c.server, line);
    this.panel.record(c.server, c.who.tag, e.id, name, line, r.ok, r.ok ? plain(r) : r.error,
      `**${c.who.tag}** pressed ${label}${name ? ` on **${name}**` : ''} in the web panel: ${r.ok ? 'done' : `failed, ${r.error}`}.`);
    const o = { ok: r.ok, text: `${label}${name ? `: ${name}` : ''}${r.ok ? ', done' : `, failed: ${r.error}`}` };
    if (c.level === 'owner') {
      o.line = line;
      o.raw = raw(r);
    }
    return { code: 200, body: o };
  }

  async console(c) {
    if (c.level !== 'owner') return this.deny(c.req, c.who, 403, 'the console is for the owner', c.server);
    if (this.limited(c)) return this.deny(c.req, c.who, 429, 'too many actions, wait a minute', c.server);
    const body = c.req.json();
    const line = body && typeof body.line === 'string' ? body.line.trim() : '';
    if (!line) return fail(400, 'type a command');
    if (line.length > 1000 || /[\r\n]/.test(line)) return fail(400, 'one line, up to 1000 characters');
    const r = await this.exec(c.server, line);
    this.panel.record(c.server, c.who.tag, 'console', '', line, r.ok, r.ok ? plain(r) : r.error,
      `**${c.who.tag}** ran \`${tick(line)}\` in the web panel console${r.ok ? '' : `: failed, ${r.error}`}.`);
    return { code: 200, body: { ...raw(r), ok: r.ok } };
  }

  audit(c) {
    if (c.level !== 'owner') return this.deny(c.req, c.who, 403, 'the audit log is for the owner', c.server);
    const n = Math.max(1, Math.min(Number.parseInt(c.req.arg('n') || '200', 10) || 200, 2000));
    return ok({ lines: this.panel.tail(n, c.server.id) });
  }

  async invStatus(c) {
    const r = await inv.ask(c.server, 'botcore inv status');
    if (!r.json) return off(r);
    return ok({ ...r.json, on: true });
  }

  invPictures() {
    if (!this.pictures) this.pictures = pictures();
    return ok({ codes: this.pictures });
  }

  named(c, from) {
    const name = inv.player(c.server, from);
    if (!name) return { error: fail(400, 'type a player name: letters, digits, spaces and _ . - only') };
    return { name };
  }

  async invRead(c) {
    const p = this.named(c, c.req.arg('player'));
    if (p.error) return p.error;
    const r = await inv.ask(c.server, inv.line('read', p.name));
    return r.json ? ok({ inv: r.json }) : off(r);
  }

  async invBackups(c) {
    const p = this.named(c, c.req.arg('player'));
    if (p.error) return p.error;
    const r = await inv.ask(c.server, inv.line('backups', p.name));
    if (!r.json) return off(r);
    return ok({ player: p.name, backups: Array.isArray(r.json) ? r.json : [] });
  }

  async invShow(c) {
    const p = this.named(c, c.req.arg('player'));
    if (p.error) return p.error;
    const file = inv.file(c.req.arg('file'));
    if (!file) return fail(400, 'that is not a backup file name');
    const r = await inv.ask(c.server, inv.line('show', p.name, file));
    return r.json ? ok({ inv: r.json }) : off(r);
  }

  async compare(server, name, file) {
    const now = await inv.ask(server, inv.line('read', name));
    if (!now.json) return { reply: off(now) };
    const then = await inv.ask(server, inv.line('show', name, file));
    if (!then.json) return { reply: off(then) };
    return { player: name, file, now: inv.summary(now.json), diff: inv.diff(now.json, then.json) };
  }

  async invDiff(c) {
    const p = this.named(c, c.req.arg('player'));
    if (p.error) return p.error;
    const file = inv.file(c.req.arg('file'));
    if (!file) return fail(400, 'that is not a backup file name');
    const d = await this.compare(c.server, p.name, file);
    return d.reply || ok(d);
  }

  async invBackup(c) {
    if (this.limited(c)) return this.deny(c.req, c.who, 429, 'too many actions, wait a minute', c.server);
    const body = c.req.json() || {};
    const p = this.named(c, body.player);
    if (p.error) return p.error;
    const line = inv.line('backup', p.name, 'panel');
    const r = await inv.ask(c.server, line);
    if (!r.json) {
      this.panel.record(c.server, c.who.tag, 'backup', p.name, line, false, r.why || r.error);
      return off(r);
    }
    const file = String(r.json.file || '');
    this.panel.record(c.server, c.who.tag, 'backup', p.name, line, true, file,
      `**${c.who.tag}** backed up the inventory of **${p.name}** in the web panel: ${file}${r.json.same ? ' (same as the last backup)' : ''}.`);
    return ok({ player: p.name, file, same: r.json.same === true });
  }

  async invRestore(c) {
    if (RANK[c.level] < RANK.admin) return this.deny(c.req, c.who, 403, 'putting a backup back is for admins', c.server);
    if (this.limited(c)) return this.deny(c.req, c.who, 429, 'too many actions, wait a minute', c.server);
    const body = c.req.json() || {};
    const p = this.named(c, body.player);
    if (p.error) return p.error;
    const file = inv.file(body.file);
    if (!file) return fail(400, 'that is not a backup file name');
    const what = `restore\n${c.server.id}\n${p.name.toLowerCase()}\n${file}`;
    if (!body.hash) {
      const d = await this.compare(c.server, p.name, file);
      if (d.reply) return d.reply;
      const hash = this.sessions.confirm(c.who.key, what);
      return ok({ preview: true, hash, ...d, text: `Put back ${file} for ${p.name}. Press Confirm within 2 minutes to do it.` });
    }
    if (!this.sessions.take(String(body.hash), c.who.key, what)) return this.deny(c.req, c.who, 409, 'the confirm does not match this restore, press Restore again', c.server);
    const line = inv.line('restore', p.name, file);
    const r = await inv.ask(c.server, line);
    if (!r.json) {
      this.panel.record(c.server, c.who.tag, 'restore', p.name, line, false, r.why || r.error, `**${c.who.tag}** tried to put back ${file} for **${p.name}** in the web panel: ${r.why || r.error}.`);
      return off(r);
    }
    const j = r.json;
    const failed = Array.isArray(j.failed) ? j.failed : [];
    const how = j.queued ? 'queued until they join' : `${j.put ?? '?'} put back${failed.length ? `, ${failed.length} failed` : ''}`;
    this.panel.record(c.server, c.who.tag, 'restore', p.name, line, true, JSON.stringify(j),
      `**${c.who.tag}** put back the inventory of **${p.name}** from ${file} in the web panel: ${how}.`);
    return ok({ player: p.name, file, result: j });
  }

  editDone(c, name, verb, line, r, what) {
    if (!r.json) {
      this.panel.record(c.server, c.who.tag, verb, name, line, false, r.why || r.error);
      return off(r);
    }
    const j = r.json;
    if (j.error && !j.changed) {
      this.panel.record(c.server, c.who.tag, verb, name, line, false, String(j.error));
      return fail(200, String(j.error), { result: j });
    }
    const how = j.queued ? 'queued until they join' : `${j.said || 'done'}${j.warning ? ` (${j.warning})` : ''}`;
    this.panel.record(c.server, c.who.tag, verb, name, line, true, JSON.stringify(j),
      `**${c.who.tag}** changed the inventory of **${name}** in the web panel, ${what}: ${how}.`);
    return ok({ player: name, result: j });
  }

  editAllowed(c) {
    if (RANK[c.level] < RANK.admin) return this.deny(c.req, c.who, 403, 'changing an inventory is for admins', c.server);
    if (this.limited(c)) return this.deny(c.req, c.who, 429, 'too many actions, wait a minute', c.server);
    return null;
  }

  async invSet(c) {
    const no = this.editAllowed(c);
    if (no) return no;
    const body = c.req.json() || {};
    const p = this.named(c, body.player);
    if (p.error) return p.error;
    const at = inv.spot(body.slot);
    if (!at) return fail(400, 'pick a slot');
    const item = body.clear === true ? 'clear' : inv.code(body.item);
    if (!item) return fail(400, 'pick an item');
    const count = Math.max(1, Math.min(Number.parseInt(body.count, 10) || 1, 999));
    const want = inv.expect(body.expect);
    if (!want) return fail(400, 'that is not what the slot holds');
    const line = ['botcore inv set', quoteName(p.name), ...inv.spotArgs(at), item, String(count), want].join(' ');
    const r = await inv.ask(c.server, line);
    return this.editDone(c, p.name, 'edit', line, r, inv.spotText(at));
  }

  async invMove(c) {
    const no = this.editAllowed(c);
    if (no) return no;
    const body = c.req.json() || {};
    const p = this.named(c, body.player);
    if (p.error) return p.error;
    const from = inv.spot(body.from);
    const to = inv.spot(body.to);
    if (!from || !to) return fail(400, 'pick both slots');
    const a = inv.expect(body.expectFrom);
    const b = inv.expect(body.expectTo);
    if (!a || !b) return fail(400, 'that is not what the slots hold');
    const line = ['botcore inv move', quoteName(p.name), ...inv.spotArgs(from), ...inv.spotArgs(to), `${a},${b}`].join(' ');
    const r = await inv.ask(c.server, line);
    return this.editDone(c, p.name, 'move', line, r, `${inv.spotText(from)} and ${inv.spotText(to)}`);
  }

  async invEdits(c) {
    const p = this.named(c, c.req.arg('player'));
    if (p.error) return p.error;
    const r = await inv.ask(c.server, inv.line('edits', p.name));
    if (!r.json) return off(r);
    return ok({ player: p.name, edits: Array.isArray(r.json.edits) ? r.json.edits : [] });
  }

  async invUnqueue(c) {
    if (RANK[c.level] < RANK.admin) return this.deny(c.req, c.who, 403, 'queued restores are for admins', c.server);
    const body = c.req.json() || {};
    const p = this.named(c, body.player);
    if (p.error) return p.error;
    const line = inv.line('unqueue', p.name);
    const r = await inv.ask(c.server, line);
    if (!r.json) return off(r);
    this.panel.record(c.server, c.who.tag, 'unqueue', p.name, line, true, JSON.stringify(r.json),
      `**${c.who.tag}** called off what was waiting for **${p.name}** in the web panel: ${r.json.removed ? 'a restore' : 'no restore'}, ${r.json.edits || 0} slot edit(s).`);
    return ok({ player: p.name, removed: r.json.removed ?? null, edits: r.json.edits ?? 0 });
  }
}

module.exports = { Api, COOKIE, RANK, build, loadCatalogue };
