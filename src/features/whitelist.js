const { isSafeName, UserError } = require('../game/text');

const MAX_NAMES = 500;
const PASS = ['owner', 'admin'];
const KICK_TEXT = 'This server is whitelisted. Ask an admin to add you.';

class Whitelist {
  constructor(bot) {
    this.bot = bot;
    this.pushed = new Map();
    this.recent = new Map();
    this.timers = new Map();
  }

  doc(server) {
    const d = this.bot.store.get(`server-${server.id}-whitelist`, () => ({}));
    if (typeof d.on !== 'boolean') d.on = false;
    if (!Array.isArray(d.names)) d.names = [];
    if (!Array.isArray(d.pass)) d.pass = [...PASS];
    if (PASS.some((r) => !d.pass.includes(r))) d.pass = [...new Set([...PASS, ...d.pass])];
    return d;
  }

  setPass(server, list) {
    const extra = String(list || '').split(/[,|]/).map((r) => r.trim().toLowerCase()).filter((r) => r && r !== 'none' && r !== '-');
    for (const r of extra) if (!/^[a-z0-9 _-]{1,40}$/.test(r)) throw new UserError(`"${r}" is not a game role name.`);
    const d = this.doc(server);
    d.pass = [...new Set([...PASS, ...extra])].slice(0, 20);
    this.save(server);
    return d.pass;
  }

  save(server) {
    this.bot.store.save(`server-${server.id}-whitelist`);
    this.pushed.delete(server.id);
    this.schedulePush(server);
  }

  listed(server, name) {
    const lower = String(name || '').toLowerCase();
    return this.doc(server).names.some((n) => n.toLowerCase() === lower);
  }

  add(server, name) {
    if (!isSafeName(name)) throw new UserError('That is not a valid in-game name.');
    const d = this.doc(server);
    if (this.listed(server, name)) return false;
    if (d.names.length >= MAX_NAMES) throw new UserError(`The whitelist holds ${MAX_NAMES} names at most.`);
    d.names.push(name);
    d.names.sort((a, b) => a.localeCompare(b, undefined, { sensitivity: 'base' }));
    this.save(server);
    return true;
  }

  remove(server, name) {
    const d = this.doc(server);
    const lower = String(name || '').toLowerCase();
    const before = d.names.length;
    d.names = d.names.filter((n) => n.toLowerCase() !== lower);
    if (d.names.length === before) return false;
    this.save(server);
    return true;
  }

  setOn(server, on) {
    this.doc(server).on = on === true;
    this.save(server);
  }

  serverSide(server) {
    return Boolean(server.online && server.botcoreAtLeast && server.botcoreAtLeast(1, 12));
  }

  async push(server) {
    if (!server.online) return false;
    if (!server.botcore && server.probeBotCore) await server.probeBotCore().catch(() => null);
    if (!this.serverSide(server)) return false;
    const d = this.doc(server);
    const names = d.names.filter((n) => isSafeName(n) && !/[|"\\]/.test(n));
    const pass = d.pass.filter((r) => /^[a-z0-9 _-]{1,40}$/i.test(r)).map((r) => r.toLowerCase());
    const lines = [
      `botcore whitelist names "${names.join('|') || '-'}"`,
      `botcore whitelist pass "${pass.join('|') || '-'}"`,
      `botcore whitelist set ${d.on ? 'on' : 'off'}`,
    ];
    const key = lines.join('\n');
    if (this.pushed.get(server.id) === key) return true;
    let ok = true;
    for (const line of lines) {
      const r = await server.run(line, { allowError: true });
      const text = String((r && (r.resultString ?? r.result)) || (r && r.error) || '');
      if ((r && r.error) || /^error/.test(text)) {
        ok = false;
        console.warn(`[whitelist] the server refused ${line.slice(0, 60)}: ${text}`);
      }
    }
    if (ok) this.pushed.set(server.id, key);
    return ok;
  }

  schedulePush(server) {
    if (!server || this.timers.has(server.id)) return;
    const t = setTimeout(() => {
      this.timers.delete(server.id);
      this.push(server).catch((e) => console.warn(`[whitelist] could not send the whitelist to the server: ${e.message}`));
    }, 500);
    t.unref?.();
    this.timers.set(server.id, t);
  }

  async status(server) {
    if (!this.serverSide(server)) return null;
    const r = await server.run('botcore whitelist status', { allowError: true }).catch(() => null);
    const text = String((r && (r.resultString ?? r.result)) || '');
    return /^whitelist /.test(text) ? text : null;
  }

  async passes(server, name) {
    if (this.listed(server, name)) return true;
    const pass = this.doc(server).pass.map((r) => r.toLowerCase());
    const roles = this.bot.economy && this.bot.economy.gameRoles ? await this.bot.economy.gameRoles(server, name).catch(() => []) : [];
    return roles.some((r) => pass.includes(String(r).toLowerCase()));
  }

  async enforce(server, name) {
    const d = this.doc(server);
    if (!d.on || !isSafeName(name) || this.serverSide(server)) return false;
    const key = `${server.id}:${name.toLowerCase()}`;
    if ((this.recent.get(key) || 0) > Date.now()) return false;
    if (await this.passes(server, name)) return false;
    this.recent.set(key, Date.now() + 3000);
    try {
      await server.run(`player kick "${name}" "${KICK_TEXT}"`);
    } catch (e) {
      this.recent.delete(key);
      this.bot.logs.line(server, 'bans', `Could not kick **${name}**, who is not on the whitelist: ${e.message}`);
      return false;
    }
    this.bot.logs.line(server, 'bans', `Kicked **${name}** on join: not on the whitelist.`);
    return true;
  }

  start() {
    for (const server of this.bot.servers.values()) {
      server.on('ready', () => {
        this.pushed.delete(server.id);
        this.schedulePush(server);
      });
      server.on('BotCoreWhitelist', (d) => {
        if (d && d.player && d.did === 'refused') this.bot.logs.line(server, 'bans', `Refused **${d.player}** at the door: not on the whitelist.`);
        if (d && d.player && d.did === 'removed') this.bot.logs.line(server, 'bans', `Sent **${d.player}** out of the game: not on the whitelist any more.`);
      });
      server.on('PlayerJoined', (data) => {
        const name = data.user && data.user.username;
        if (name && this.doc(server).on && !this.serverSide(server)) setTimeout(() => this.enforce(server, name).catch(() => {}), 4000);
      });
    }
  }

  stop() {
    for (const t of this.timers.values()) clearTimeout(t);
    this.timers.clear();
  }
}

Whitelist.PASS = PASS;
module.exports = Whitelist;
