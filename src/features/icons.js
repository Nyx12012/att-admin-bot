const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const { isSafeName, UserError, own } = require('../game/text');

const PICTURES = [
  { value: 'farmer', name: 'Farmer', kind: 'job' },
  { value: 'forager', name: 'Forager', kind: 'job' },
  { value: 'hunter', name: 'Hunter', kind: 'job' },
  { value: 'lumberjack', name: 'Lumberjack', kind: 'job' },
  { value: 'miner', name: 'Miner', kind: 'job' },
  { value: 'admin', name: 'Admin', kind: 'staff' },
  { value: 'headadmin', name: 'Head Admin', kind: 'staff' },
  { value: 'owner', name: 'Owner', kind: 'staff' },
  { value: 'serverhost', name: 'Server Host', kind: 'staff' },
  { value: 'dev', name: 'Dev', kind: 'staff' },
];
const KEY = /^[a-z0-9_]{1,24}$/;
const MAX_ENTRIES = 25;
const MAX_ROLES = 5;
const MAX_GIVEN = 200;
const MAX_PICTURES = 40;
const MAX_PICTURE_BYTES = 65536;
const PIECE = 1800;
const SCAN_MS = 10000;
const REFRESH_MS = 120000;
const PUSH_GAP_MS = 250;

function titled(key) {
  return key.split('_').filter(Boolean).map((w) => w[0].toUpperCase() + w.slice(1)).join(' ') || key;
}

class Icons {
  constructor(bot) {
    this.bot = bot;
    this.sent = new Map();
    this.timer = null;
    this.running = new Map();
    this.again = new Set();
    this.folder = path.join((bot.config && bot.config.dataDir) || 'data', 'icons');
    this.scanned = null;
    this.scannedAt = 0;
    this.synced = new Map();
  }

  doc(server) {
    const d = this.bot.store.get(`server-${server.id}-icons`, () => ({}));
    if (!d.entries) d.entries = {};
    if (!d.players) d.players = {};
    if (!d.hidden) d.hidden = { players: [], roles: [] };
    if (!Array.isArray(d.hidden.players)) d.hidden.players = [];
    if (!Array.isArray(d.hidden.roles)) d.hidden.roles = [];
    return d;
  }

  save(server) {
    this.bot.store.save(`server-${server.id}-icons`);
    this.refresh(server).catch((e) => console.warn(`[icons] ${e.message}`));
  }

  entries(server) {
    return Object.values(this.doc(server).entries).sort((a, b) => (a.at || 0) - (b.at || 0));
  }

  seed() {
    try {
      fs.mkdirSync(this.folder, { recursive: true });
    } catch (e) {
      console.warn(`[icons] could not make the pictures folder ${this.folder}: ${e.message}`);
    }
  }

  folderPictures(force = false) {
    if (!force && this.scanned && Date.now() - this.scannedAt < SCAN_MS) return this.scanned;
    const found = new Map();
    let names = [];
    try {
      names = fs.existsSync(this.folder) ? fs.readdirSync(this.folder) : [];
    } catch (e) {
      names = [];
    }
    for (const f of names.sort()) {
      const m = f.toLowerCase().match(/^(.+)\.png$/);
      if (!m || !KEY.test(m[1]) || found.size >= MAX_PICTURES) continue;
      try {
        const file = path.join(this.folder, f);
        const st = fs.statSync(file);
        if (!st.isFile() || st.size === 0 || st.size > MAX_PICTURE_BYTES) {
          if (st.size > MAX_PICTURE_BYTES) console.warn(`[icons] ${f} is over ${MAX_PICTURE_BYTES / 1024} KB, so it is skipped`);
          continue;
        }
        const bytes = fs.readFileSync(file);
        if (bytes.length < 8 || bytes.readUInt32BE(0) !== 0x89504e47) continue;
        const sha = crypto.createHash('sha256').update(bytes).digest('hex').slice(0, 16);
        found.set(m[1], { value: m[1], sha, bytes, file });
      } catch (e) {
        console.warn(`[icons] could not read ${f}: ${e.message}`);
      }
    }
    this.scanned = found;
    this.scannedAt = Date.now();
    return found;
  }

  pictures() {
    const out = new Map();
    for (const [k, f] of this.folderPictures()) {
      const known = PICTURES.find((p) => p.value === k);
      out.set(k, { value: k, name: known ? known.name : titled(k), kind: known ? known.kind : 'job', sha: f.sha });
    }
    return out;
  }

  picture(value) {
    return this.pictures().get(String(value || '').toLowerCase()) || null;
  }

  missing() {
    if (this.pictures().size) return 'Pick a picture from the list.';
    return `There are no pictures yet. Put a PNG in ${this.folder}, wait 10 seconds and try again.`;
  }

  pictureName(value) {
    const p = this.picture(value);
    return p ? p.name : value;
  }

  rolesText(entry) {
    return (entry.only || []).map((r) => (r.k.startsWith('d:') ? `@${r.name}` : `game role ${r.name}`)).join(' or ') || 'no role, only players it is given to';
  }

  set(server, key, picture, kind, label, picked) {
    const d = this.doc(server);
    const was = d.entries[key];
    if (!was && Object.keys(d.entries).length >= MAX_ENTRIES) throw new UserError(`A server can have ${MAX_ENTRIES} icons at most.`);
    const entry = was || { name: label, picture, kind, only: [], at: Date.now() };
    entry.name = label;
    entry.picture = picture;
    entry.kind = kind;
    for (const p of picked) {
      const at = entry.only.findIndex((r) => r.k === p.k);
      if (at >= 0) entry.only[at] = p;
      else entry.only.push(p);
    }
    if (entry.only.length > MAX_ROLES) throw new UserError(`An icon can follow ${MAX_ROLES} roles at most.`);
    d.entries[key] = entry;
    this.save(server);
    return entry;
  }

  remove(server, key, picked) {
    const d = this.doc(server);
    const entry = d.entries[key];
    if (!entry) throw new UserError(`There is no icon called "${key}". See /icons list.`);
    if (picked.length) {
      entry.only = entry.only.filter((r) => !picked.some((p) => p.k === r.k));
      this.save(server);
      return entry;
    }
    delete d.entries[key];
    for (const [who, g] of Object.entries(d.players)) if (g && g.icon === key) delete d.players[who];
    this.save(server);
    return null;
  }

  entryFor(server, key) {
    const d = this.doc(server);
    const k = String(key || '').toLowerCase();
    const hit = own(d.entries, k);
    if (hit) return [k, hit];
    const pic = this.picture(k);
    if (!pic) throw new UserError(this.pictures().size ? `There is no icon or picture called "${key}". See /icons list.` : this.missing());
    if (Object.keys(d.entries).length >= MAX_ENTRIES) throw new UserError(`A server can have ${MAX_ENTRIES} icons at most.`);
    d.entries[k] = { name: pic.name, picture: pic.value, kind: pic.kind, only: [], at: Date.now() };
    return [k, d.entries[k]];
  }

  give(server, username, key) {
    if (!isSafeName(username)) throw new UserError('That is not a valid in-game name.');
    const d = this.doc(server);
    const lower = username.toLowerCase();
    if (!own(d.players, lower) && Object.keys(d.players).length >= MAX_GIVEN) throw new UserError(`At most ${MAX_GIVEN} players can be given an icon.`);
    const [k, entry] = this.entryFor(server, key);
    d.players[lower] = { icon: k, name: username, at: Date.now() };
    this.save(server);
    return entry;
  }

  take(server, username) {
    const d = this.doc(server);
    const lower = String(username || '').toLowerCase();
    const had = own(d.players, lower);
    if (!had) throw new UserError(`${username} was not given an icon.`);
    delete d.players[lower];
    this.save(server);
    return had;
  }

  hide(server, { player = null, picked = [] }, hidden) {
    const d = this.doc(server);
    if (player) {
      if (!isSafeName(player)) throw new UserError('That is not a valid in-game name.');
      const lower = player.toLowerCase();
      d.hidden.players = d.hidden.players.filter((n) => n !== lower);
      if (hidden) d.hidden.players.push(lower);
    }
    for (const p of picked) {
      d.hidden.roles = d.hidden.roles.filter((r) => r.k !== p.k);
      if (hidden) d.hidden.roles.push(p);
    }
    this.save(server);
    return d.hidden;
  }

  hiddenText(server) {
    const h = this.doc(server).hidden;
    const parts = h.players.slice();
    for (const r of h.roles) parts.push(r.k.startsWith('d:') ? `@${r.name}` : `game role ${r.name}`);
    return parts.join(', ') || 'nobody';
  }

  holds(only, held) {
    return (only || []).some((r) => (r.k.startsWith('d:') ? held.discord.has(r.k.slice(2)) : held.game.has(r.k.slice(2))));
  }

  pick(server, held, username = '') {
    const d = this.doc(server);
    const lower = String(username || '').toLowerCase();
    const out = { job: null, staff: null, hidden: false, given: null };
    if ((lower && d.hidden.players.includes(lower)) || this.holds(d.hidden.roles, held)) {
      out.hidden = true;
      return out;
    }
    const given = lower ? own(d.players, lower) : null;
    const g = given ? own(d.entries, given.icon) : null;
    if (g && this.picture(g.picture)) {
      out[g.kind] = g;
      out.given = g;
    }
    for (const e of this.entries(server)) {
      if (out[e.kind] || !this.picture(e.picture)) continue;
      if (this.holds(e.only, held)) out[e.kind] = e;
    }
    return out;
  }

  shown(got) {
    if (got.staff) return got.staff;
    if (got.job) return got.job;
    return null;
  }

  async held(server, username) {
    const eco = this.bot.economy;
    const found = await this.bot.memberOf(server, this.bot.links.ownerOf(server, username)).catch(() => null);
    const member = found ? found.member : null;
    const discord = member && member.roles && member.roles.cache ? new Set(member.roles.cache.keys()) : new Set();
    const d = this.doc(server);
    const wantsGame = this.entries(server).some((e) => (e.only || []).some((r) => r.k.startsWith('g:'))) || d.hidden.roles.some((r) => r.k.startsWith('g:'));
    const game = new Set(wantsGame && eco ? await eco.gameRoles(server, username) : []);
    return { discord, game };
  }

  async of(server, username) {
    return this.pick(server, await this.held(server, username), username);
  }

  async push(server, username, job, staff) {
    const key = `${server.id}:${username.toLowerCase()}`;
    const line = `${job}|${staff}`;
    if (this.sent.get(key) === line || (!this.sent.has(key) && line === '-|-')) return false;
    const r = await server.run(`botcore icons set "${username}" ${job} ${staff}`, { allowError: true });
    const text = String((r && (r.resultString ?? r.result)) || r.error || '');
    if (r.error || /^error/.test(text)) {
      console.warn(`[icons] the server refused the icons of ${username}: ${text}`);
      return false;
    }
    this.sent.set(key, line);
    return true;
  }

  ready(server) {
    return server.online && server.botcoreAtLeast && server.botcoreAtLeast(1, 9);
  }

  async player(server, username) {
    if (!this.ready(server) || !isSafeName(username)) return null;
    const got = await this.of(server, username);
    const one = this.shown(got);
    const job = one && one.kind === 'job' ? one.picture : '-';
    const staff = one && one.kind === 'staff' ? one.picture : '-';
    await this.push(server, username, job, staff);
    return got;
  }

  async syncPictures(server, force = false) {
    if (!server.online || !server.botcoreAtLeast || !server.botcoreAtLeast(1, 10)) return null;
    const folder = this.folderPictures(force);
    const sig = [...folder.values()].map((p) => `${p.value}:${p.sha}`).join(',');
    if (!force && this.synced.get(server.id) === sig) return { sent: 0, dropped: 0 };
    const r = await server.run('botcore icons pics', { allowError: true });
    const text = String((r && (r.resultString ?? r.result)) || '');
    const m = text.match(/^pics (.*)$/);
    if (!m) return null;
    const have = new Map(m[1] === '-' ? [] : m[1].split(',').map((x) => x.split(':')).filter((x) => x.length === 2));
    let sent = 0;
    let dropped = 0;
    for (const p of folder.values()) {
      if (have.get(p.value) === p.sha) continue;
      const b64 = p.bytes.toString('base64').replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
      const count = Math.ceil(b64.length / PIECE);
      for (let i = 0; i < count; i += 1) {
        const res = await server.run(`botcore icons pic ${p.value} ${p.sha} ${i} ${count} "${b64.slice(i * PIECE, (i + 1) * PIECE)}"`, { allowError: true });
        const t = String((res && (res.resultString ?? res.result)) || res.error || '');
        if (res.error || /^error/.test(t)) {
          console.warn(`[icons] the server refused the picture ${p.value}: ${t}`);
          break;
        }
      }
      sent += 1;
    }
    for (const k of have.keys()) {
      if (folder.has(k)) continue;
      await server.run(`botcore icons forget ${k}`, { allowError: true });
      dropped += 1;
    }
    this.synced.set(server.id, sig);
    if (sent || dropped) console.log(`[icons] ${server.id}: pictures sent ${sent}, dropped ${dropped}`);
    return { sent, dropped };
  }

  refresh(server) {
    if (!this.ready(server)) return Promise.resolve();
    if (this.running.has(server.id)) {
      this.again.add(server.id);
      return this.running.get(server.id);
    }
    const p = this.sweep(server).finally(() => this.running.delete(server.id));
    this.running.set(server.id, p);
    return p;
  }

  async sweep(server) {
    await this.syncPictures(server).catch((e) => console.warn(`[icons] pictures: ${e.message}`));
    do {
      this.again.delete(server.id);
      const d = this.doc(server);
      const any = this.entries(server).length > 0 || Object.keys(d.players).length > 0;
      let first = true;
      for (const p of server.players()) {
        const key = `${server.id}:${p.username.toLowerCase()}`;
        if (!any && !this.sent.has(key)) continue;
        if (!first) await new Promise((r) => setTimeout(r, PUSH_GAP_MS));
        first = false;
        await this.player(server, p.username).catch((e) => console.warn(`[icons] ${p.username}: ${e.message}`));
      }
    } while (this.again.has(server.id));
  }

  async reset(server) {
    if (!this.ready(server)) return;
    for (const k of [...this.sent.keys()]) if (k.startsWith(`${server.id}:`)) this.sent.delete(k);
    this.synced.delete(server.id);
    await server.run('botcore icons clear', { allowError: true });
    await this.refresh(server);
  }

  start() {
    this.seed();
    for (const server of this.bot.servers.values()) {
      server.on('ready', () => this.reset(server).catch((e) => console.warn(`[icons] ${e.message}`)));
      server.on('rosterJoin', (p) => this.player(server, p.username).catch(() => {}));
      server.on('PlayerJoined', (d) => {
        const name = d && d.user && d.user.username;
        if (name) this.player(server, name).catch(() => {});
      });
      server.on('rosterLeave', (p) => this.sent.delete(`${server.id}:${String(p.username).toLowerCase()}`));
      server.on('BotCoreRoles', (d) => {
        if (d && d.player) this.player(server, d.player).catch(() => {});
      });
    }
    this.timer = setInterval(() => {
      for (const server of this.bot.servers.values()) this.refresh(server).catch(() => {});
    }, REFRESH_MS);
    this.timer.unref?.();
  }

  stop() {
    clearInterval(this.timer);
  }
}

Icons.PICTURES = PICTURES;
module.exports = Icons;
