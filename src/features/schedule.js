const { UserError, cleanText } = require('../game/text');

const WARN_EARLY = 5 * 60000;
const WARN_LAST = 60000;
const TICK_MS = 5000;
const DAY = 24 * 3600000;

function clock(text) {
  const m = String(text || '').trim().match(/^(\d{1,2})[:.h](\d{2})$/);
  if (!m) return null;
  const h = Number(m[1]);
  const mm = Number(m[2]);
  if (h > 23 || mm > 59) return null;
  return { h, m: mm };
}

function nextAt(c, now = Date.now()) {
  const d = new Date(now);
  d.setHours(c.h, c.m, 0, 0);
  if (d.getTime() <= now + 30000) d.setTime(d.getTime() + DAY);
  return d.getTime();
}

function hhmm(c) {
  return `${String(c.h).padStart(2, '0')}:${String(c.m).padStart(2, '0')}`;
}

class Schedule {
  constructor(bot) {
    this.bot = bot;
    this.timer = null;
    this.now = () => Date.now();
    this.running = false;
  }

  key(server) {
    return `server-${server.id}-schedule`;
  }

  doc(server) {
    return this.bot.store.get(this.key(server), {});
  }

  list(server) {
    return Object.values(this.doc(server)).sort((a, b) => a.at - b.at);
  }

  add(server, { at = null, minutes = null, daily = false, reason = null }) {
    if (this.bot.power && !this.bot.power.canBoot(server)) throw new UserError('The bot cannot start this server again yet, so it cannot schedule a restart. Use /restart once by hand first, or set SERVER_START in .env.');
    const now = this.now();
    let when;
    let c = null;
    if (at) {
      c = clock(at);
      if (!c) throw new UserError('Give the time as HH:MM on the 24 hour clock, like 04:30.');
      when = nextAt(c, now);
    } else if (minutes) {
      if (daily) throw new UserError('A daily restart needs a clock time, not minutes.');
      when = now + Math.max(1, Math.min(10080, Math.round(minutes))) * 60000;
    } else {
      throw new UserError('Give a clock time or a number of minutes.');
    }
    const d = this.doc(server);
    const seq = this.bot.store.get(`${this.key(server)}-seq`, { n: 0 });
    let n = (Number(seq.n) || 0) + 1;
    while (d[`r${n}`]) n += 1;
    seq.n = n;
    this.bot.store.save(`${this.key(server)}-seq`);
    const id = `r${n}`;
    const why = cleanText(reason || '', 80) || null;
    d[id] = { id, at: when, daily: daily && c ? hhmm(c) : null, reason: why, early: when - now < WARN_EARLY - 15000, last: false };
    this.bot.store.save(this.key(server));
    return d[id];
  }

  remove(server, id) {
    const d = this.doc(server);
    const r = d[id];
    if (!r) return null;
    delete d[id];
    this.bot.store.save(this.key(server));
    return r;
  }

  roll(server, r, now) {
    const d = this.doc(server);
    if (r.daily) {
      const c = clock(r.daily);
      r.at = nextAt(c, now);
      r.early = false;
      r.last = false;
      r.warned = false;
    } else {
      delete d[r.id];
    }
    this.bot.store.save(this.key(server));
  }

  line(server, text) {
    if (this.bot.logs && this.bot.logs.line) this.bot.logs.line(server, 'power', text);
  }

  async due(server, r, now) {
    const left = r.at - now;
    const tail = r.reason ? `: ${r.reason}` : '';
    if (left <= 0) {
      this.roll(server, r, now);
      if (!server.online) {
        this.line(server, `The restart **${r.id}** was due but the server was offline.`);
        return;
      }
      try {
        await this.bot.power.restart(server, { seconds: 0, reason: r.reason });
        this.line(server, `Scheduled restart **${r.id}** done${tail}.`);
      } catch (e) {
        this.line(server, `Scheduled restart **${r.id}** failed: ${e.message}`);
      }
      return;
    }
    if (!server.online || server.roster.size === 0) return;
    if (left <= WARN_LAST && !r.last) {
      r.last = true;
      r.early = true;
      r.warned = true;
      this.bot.store.save(this.key(server));
      await server.bell(`Server restarts in {t}${tail}`, Math.max(3, Math.round(left / 1000)), { count: true }).catch((e) => console.warn(`[schedule] ${e.message}`));
      return;
    }
    if (left <= WARN_EARLY && !r.early) {
      r.early = true;
      r.warned = true;
      this.bot.store.save(this.key(server));
      const mins = Math.max(2, Math.round(left / 60000));
      await server.bell(`Restart: Server restarts in ${mins} minutes${tail}`, 15).catch((e) => console.warn(`[schedule] ${e.message}`));
    }
  }

  async tick() {
    if (this.running) return;
    this.running = true;
    try {
      const now = this.now();
      for (const server of this.bot.servers.values()) {
        for (const r of this.list(server)) await this.due(server, r, now);
      }
    } finally {
      this.running = false;
    }
  }

  start() {
    this.timer = setInterval(() => this.tick().catch(() => {}), TICK_MS);
    this.timer.unref?.();
  }

  stop() {
    clearInterval(this.timer);
  }
}

Schedule.clock = clock;
Schedule.nextAt = nextAt;
module.exports = Schedule;
