const fs = require('fs');
const net = require('net');
const path = require('path');
const { Sessions } = require('../panel/sessions');
const { Web } = require('../panel/http');
const { Api } = require('../panel/api');

const MAX_AUDIT = 5 * 1024 * 1024;
const OPEN = new Set(['0.0.0.0', '::', '*', '+', '[::]']);

class Panel {
  constructor(bot) {
    this.bot = bot;
    this.sessions = new Sessions(bot.store);
    this.api = new Api(this);
    this.mod = new Map();
    this.web = null;
    this.host = null;
    this.port = null;
    this.error = null;
  }

  settings() {
    const s = this.bot.config.panel || {};
    let host = String(s.host || '127.0.0.1').trim();
    if (OPEN.has(host) || !net.isIP(host)) {
      console.error(`[panel] PANEL_HOST ${host} is ${OPEN.has(host) ? 'every network at once' : 'not an IP address'}. Refused: give one address, like a LAN or Tailscale address. The panel stays on 127.0.0.1.`);
      host = '127.0.0.1';
    }
    const port = Number(s.port ?? 18791);
    return { on: s.on === true, host, port: Number.isInteger(port) && port >= 0 && port <= 65535 ? port : 18791 };
  }

  start() {
    for (const server of this.bot.servers.values()) {
      server.on('ready', () => {
        this.api.forget(server);
        this.probe(server).catch(() => {});
      });
    }
    const s = this.settings();
    if (s.on) this.listen(s.host, s.port).catch(() => {});
  }

  stop() {
    if (this.web) this.web.close();
    this.web = null;
  }

  hostText() {
    return this.host && this.host.includes(':') ? `[${this.host}]` : this.host;
  }

  hosts() {
    if (!this.port) return [];
    const list = [`${this.hostText()}:${this.port}`];
    if (this.host === '127.0.0.1' || this.host === '::1') list.push(`localhost:${this.port}`);
    return list;
  }

  base() {
    return this.port ? `http://${this.hostText()}:${this.port}` : null;
  }

  async listen(host, port) {
    const web = new Web((req) => this.api.handle(req), () => this.hosts());
    try {
      this.port = await web.listen(host, port);
      this.host = host;
      this.web = web;
      this.error = null;
      console.log(`[panel] web panel on ${this.base()}. Staff sign in with /panel in Discord.`);
    } catch (e) {
      this.error = e.code === 'EADDRINUSE' ? `port ${port} is taken by another program` : e.message;
      console.error(`[panel] the web panel could not start on ${host}:${port}: ${this.error}. Set PANEL_PORT in .env to a free port.`);
      this.port = null;
    }
    return this.port;
  }

  async probe(server) {
    let text = '';
    try {
      const r = await server.run('tavernpanel status', { allowError: true, timeout: 10000 });
      if (r && !r.error) text = String((typeof r.result === 'string' && r.result) || r.resultString || '').trim();
    } catch {
      return this.mod.get(server.id) || null;
    }
    const wins = /^TavernPanel \d/.test(text) ? text : null;
    const was = this.mod.get(server.id);
    this.mod.set(server.id, wins);
    if (wins && !was) this.say(server, `${server.name} runs ${wins.split(' ').slice(0, 2).join(' ')}, so its own panel serves it and the bot's web panel stays off for it.`);
    if (!wins && was) this.say(server, `${server.name} no longer runs TavernPanel, so the bot's web panel serves it again.`);
    return wins;
  }

  say(server, text) {
    console.log(`[panel] ${text}`);
    if (this.bot.logs) this.bot.logs.line(server, 'panel', text);
  }

  async modOf(server) {
    if (!this.mod.has(server.id) && server.online) await this.probe(server);
    return this.mod.get(server.id) || null;
  }

  levelIn(server, userId, member, guild) {
    const p = this.bot.permissions;
    const asked = { member, guild, user: { id: userId }, guildId: server.guildId || null };
    if (p.isOwner(member, guild, userId)) return 'owner';
    if (p.allows(asked, 'panel.admin', 'admin', { baseCovers: false })) return 'admin';
    if (p.allows(asked, 'panel', 'admin')) return 'moderator';
    return null;
  }

  async rolesFor(interaction) {
    const roles = {};
    const userId = interaction.user.id;
    for (const server of this.bot.servers.values()) {
      let member = null;
      let guild = null;
      if (server.guildId && server.guildId === interaction.guildId) {
        member = interaction.member;
        guild = interaction.guild;
      } else if (server.guildId) {
        const m = await this.bot.memberOf(server, userId).catch(() => null);
        if (m) ({ member, guild } = m);
      }
      const level = this.levelIn(server, userId, member, guild);
      if (level) roles[server.id] = level;
    }
    return roles;
  }

  makeLink(user, roles, home) {
    const token = this.sessions.makeLink({ user: user.id, tag: user.tag || user.id, roles, home });
    return `${this.base()}/?t=${token}`;
  }

  auditFile() {
    return path.join(this.bot.config.dataDir, 'panel-audit.jsonl');
  }

  record(server, who, action, target, line, ok, result, text) {
    const entry = {
      t: new Date().toISOString().replace(/\.\d+Z$/, 'Z'),
      server: server ? server.id : '',
      who: String(who || ''),
      action: String(action || ''),
      target: String(target || ''),
      line: String(line || ''),
      ok: Boolean(ok),
      result: String(result ?? '').slice(0, 300),
    };
    const file = this.auditFile();
    try {
      if (fs.existsSync(file) && fs.statSync(file).size > MAX_AUDIT) fs.renameSync(file, file.replace(/\.jsonl$/, '.1.jsonl'));
      fs.appendFileSync(file, `${JSON.stringify(entry)}\n`);
    } catch (e) {
      console.warn(`[panel] could not write the audit file: ${e.message}`);
    }
    if (text && server && this.bot.logs) this.bot.logs.line(server, 'panel', text);
  }

  tail(n, serverId) {
    let text = '';
    try {
      text = fs.readFileSync(this.auditFile(), 'utf8');
    } catch {
      return [];
    }
    const out = [];
    const lines = text.split('\n');
    for (let i = lines.length - 1; i >= 0 && out.length < n; i -= 1) {
      if (!lines[i]) continue;
      try {
        const e = JSON.parse(lines[i]);
        if (!e.server || e.server === serverId) out.push(e);
      } catch {
        continue;
      }
    }
    return out;
  }
}

module.exports = Panel;
