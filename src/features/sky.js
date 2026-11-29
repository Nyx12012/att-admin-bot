const { UserError, quoteName } = require('../game/text');

const SPOT = [-300, 900, 700];
const RADIUS = 30;
const RADIUS_MIN = 10;
const RADIUS_MAX = 100;
const SEATS = 8;
const RING = 2.5;
const LIFT = 0.15;
const NEAR = 40;
const BACK_MS = 4000;
const RETRY_MS = 3000;
const TRIES = 20;

function vecOf(v) {
  const p = (Array.isArray(v) ? v : String(v || '').split(',')).map(Number);
  return p.length === 3 && p.every(Number.isFinite) ? p : null;
}

function text(v) {
  return v.map((n) => (Math.round(n * 100) / 100).toString()).join(',');
}

function atLeast(textValue, major, minor) {
  const m = String(textValue || '').match(/^BotCore (\d+)\.(\d+)/);
  return Boolean(m) && (Number(m[1]) > major || (Number(m[1]) === major && Number(m[2]) >= minor));
}

class Sky {
  constructor(bot) {
    this.bot = bot;
    this.pending = new Set();
    this.timers = new Set();
  }

  doc(server) {
    const d = this.bot.store.get(`server-${server.id}-sky`, () => ({ spot: null, in: {} }));
    if (!d.in || typeof d.in !== 'object') d.in = {};
    return d;
  }

  radius(server) {
    const r = Number(this.doc(server).radius);
    return Number.isFinite(r) && r >= RADIUS_MIN && r <= RADIUS_MAX ? r : RADIUS;
  }

  guard(server) {
    return this.doc(server).guard !== false;
  }

  setRadius(server, value) {
    const r = Number(value);
    if (!Number.isFinite(r) || r < RADIUS_MIN || r > RADIUS_MAX) throw new UserError(`The radius must be ${RADIUS_MIN} to ${RADIUS_MAX} metres.`);
    this.doc(server).radius = Math.round(r);
    this.save(server);
    return this.radius(server);
  }

  setGuard(server, on) {
    this.doc(server).guard = Boolean(on);
    this.save(server);
    return this.guard(server);
  }

  async push(server) {
    if (!server.online) return null;
    if (!server.botcore) await server.probeBotCore().catch(() => null);
    if (!atLeast(server.botcore, 1, 8)) return null;
    const set = String(await server.value(`botcore room set ${text(this.spot(server))} ${this.radius(server)}`));
    if (/^error/.test(set)) throw new UserError(`BotCore refused the room: ${set.replace(/^error\s*/, '')}`);
    const g = String(await server.value(`botcore room guard ${this.guard(server) ? 'on' : 'off'}`));
    return `${set}; ${g}`;
  }

  async show(server) {
    if (!server.online || !atLeast(server.botcore, 1, 8)) return null;
    return String(await server.value('botcore room show'));
  }

  guarded(server, d) {
    if (!d || typeof d !== 'object') return;
    const name = String(d.player || '?').slice(0, 64);
    const did = d.did === 'kicked' ? 'kicked' : 'moved';
    const why = String(d.why || '').slice(0, 120);
    const at = String(d.at || '').slice(0, 40);
    const to = String(d.to || '').slice(0, 40);
    this.bot.audit.write({ guildId: server.guildId, userId: 'bot', userTag: 'room guard', command: 'room guard', args: name, outcome: did, detail: `${why} at ${at}${did === 'moved' ? ` to ${to}` : ''}` });
    const line = did === 'kicked' ? `**${name}** was kicked from the control room: ${why}.` : `**${name}** was moved out of the control room (${why}), from ${at} to ${to}.`;
    if (this.bot.logs) this.bot.logs.line(server, 'room', line);
  }

  save(server) {
    this.bot.store.save(`server-${server.id}-sky`);
  }

  spot(server) {
    return vecOf(this.doc(server).spot) || SPOT.slice();
  }

  setSpot(server, value) {
    const d = this.doc(server);
    if (value == null || String(value).trim().toLowerCase() === 'default') {
      d.spot = null;
    } else {
      const p = vecOf(value);
      if (!p) throw new UserError('Give the spot as x,y,z, for example -300,900,700, or default.');
      if (Math.abs(p[0]) > 2040 || Math.abs(p[2]) > 2040 || p[1] < 300 || p[1] > 990) throw new UserError('The spot must be inside the map (x and z from -2040 to 2040) and from 300 to 990 high, where the game still has chunks.');
      d.spot = p;
    }
    this.save(server);
    this.push(server).catch((e) => server.log('warn', `the room could not be sent to BotCore: ${e.message}`));
    return this.spot(server);
  }

  inside(server) {
    return Object.entries(this.doc(server).in).map(([key, r]) => ({ key, ...r }));
  }

  record(server, name) {
    return this.doc(server).in[String(name).toLowerCase()] || null;
  }

  seatOf(server, k) {
    const s = this.spot(server);
    const a = (k / SEATS) * Math.PI * 2;
    return [s[0] + Math.sin(a) * RING, s[1] + LIFT, s[2] + Math.cos(a) * RING];
  }

  freeSeat(server, name) {
    const d = this.doc(server);
    const mine = d.in[String(name).toLowerCase()];
    if (mine) return mine.k;
    const used = new Set(Object.values(d.in).map((r) => r.k));
    for (let k = 0; k < SEATS; k++) if (!used.has(k)) return k;
    throw new UserError(`The control room holds ${SEATS} people and is full.`);
  }

  plan(server, name) {
    const k = this.freeSeat(server, name);
    return { spot: this.spot(server), seat: this.seatOf(server, k), k };
  }

  async where(server, name) {
    const out = String(await server.value('botcore where'));
    for (const line of out.split('\n').slice(1)) {
      const m = line.match(/^(\d+) (-?[\d.]+) (-?[\d.]+) (-?[\d.]+) (-?\d+) (.+)$/);
      if (m && m[6].toLowerCase() === String(name).toLowerCase()) return [Number(m[2]), Number(m[3]), Number(m[4])];
    }
    return null;
  }

  near(server, at) {
    const s = this.spot(server);
    return Math.hypot(at[0] - s[0], at[2] - s[2]) < NEAR && Math.abs(at[1] - s[1]) < NEAR;
  }

  async enter(server, name) {
    const key = String(name).toLowerCase();
    const d = this.doc(server);
    const at = await this.where(server, name);
    if (!at) throw new UserError('The bot could not read where you stand. Try again in a moment.');
    const old = d.in[key];
    if (old && this.near(server, at)) {
      await server.teleportToPoint(name, old.seat);
      return { ...old, again: true };
    }
    if (!old && this.near(server, at)) throw new UserError('You are already up at the control room spot.');
    const k = this.freeSeat(server, name);
    const rec = { k, seat: this.seatOf(server, k), entry: old ? old.entry : at, at: Date.now() };
    d.in[key] = rec;
    this.save(server);
    await server.run(`player god-mode ${quoteName(name)} true`).catch(() => null);
    try {
      await server.teleportToPoint(name, rec.seat);
    } catch (e) {
      delete d.in[key];
      this.save(server);
      await server.run(`player god-mode ${quoteName(name)} false`).catch(() => null);
      throw e;
    }
    return rec;
  }

  async leave(server, name) {
    const key = String(name).toLowerCase();
    const d = this.doc(server);
    const rec = d.in[key];
    if (!rec) throw new UserError('You are not in the control room.');
    await server.teleportToPoint(name, rec.entry);
    await server.run(`player god-mode ${quoteName(name)} false`).catch(() => null);
    delete d.in[key];
    this.save(server);
    return rec;
  }

  joined(server, name) {
    if (!name || !this.record(server, name)) return;
    const key = `${server.id}:${String(name).toLowerCase()}`;
    if (this.pending.has(key)) return;
    this.pending.add(key);
    this.back(server, name, key, 0);
  }

  back(server, name, key, tries) {
    const t = setTimeout(async () => {
      this.timers.delete(t);
      try {
        if (!this.record(server, name)) {
          this.pending.delete(key);
          return;
        }
        const at = await this.where(server, name);
        if (!at) throw new UserError('not in the world yet');
        if (!this.near(server, at)) {
          delete this.doc(server).in[String(name).toLowerCase()];
          this.save(server);
          await server.run(`player god-mode ${quoteName(name)} false`).catch(() => null);
          this.pending.delete(key);
          return;
        }
        const rec = await this.leave(server, name);
        this.pending.delete(key);
        this.bot.tablet.note({ server, player: name, discordId: null }, 'room back', name, 'ok', `left from the room, back to ${text(rec.entry)}`);
        await server.message(name, 'You left the game in the control room, so you are back where you were before.', 8).catch(() => null);
      } catch (e) {
        if (tries + 1 < TRIES) return this.back(server, name, key, tries + 1);
        this.pending.delete(key);
        console.warn(`[sky] ${name}: ${e.message}`);
      }
    }, tries === 0 ? BACK_MS : RETRY_MS);
    t.unref?.();
    this.timers.add(t);
  }

  start() {
    for (const server of this.bot.servers.values()) {
      server.on('PlayerJoined', (d) => this.joined(server, d.user && d.user.username));
      server.on('BotCoreRoom', (d) => this.guarded(server, d));
      server.on('ready', () => this.push(server).catch((e) => server.log('warn', `the room could not be sent to BotCore: ${e.message}`)));
      if (server.online) this.push(server).catch(() => null);
    }
  }

  stop() {
    for (const t of this.timers) clearTimeout(t);
  }
}

Sky.SPOT = SPOT;
Sky.RADIUS = RADIUS;
Sky.SEATS = SEATS;
Sky.atLeast = atLeast;
Sky.text = text;
module.exports = Sky;
