const fs = require('fs');
const net = require('net');
const path = require('path');
const { spawn } = require('child_process');
const { alive } = require('../autostart');
const procs = require('../game/procs');
const { UserError, quoteText } = require('../game/text');

const HOLD_MS = 5 * 60 * 1000;
const EXIT_MS = 90000;
const FORCE_MS = 15000;
const CRASH_WINDOW_MS = 10 * 60 * 1000;
const CRASH_LIMIT = 3;

function spell(sec) {
  if (sec >= 7200) return `${Math.round(sec / 3600)} hours`;
  if (sec >= 120) return `${Math.round(sec / 60)} minutes`;
  if (sec >= 60) return '1 minute';
  return `${sec} seconds`;
}
const NO_WAY = 'The bot does not know how to start this server yet. Start it once by hand with BotCore 1.3.0 installed and the bot on the same PC, or set SERVER_START in .env.';

class Power {
  constructor(bot) {
    this.bot = bot;
    this.starting = new Map();
    this.busy = new Set();
    this.pollMs = 1000;
    this.procs = procs;
    this.watches = new Map();
    this.ticking = new Set();
    this.tickMs = 5000;
    this.crashDelayMs = 10000;
    this.now = () => Date.now();
    this.timer = null;
  }

  start() {
    for (const server of this.bot.servers.values()) {
      server.on('ready', () => {
        this.starting.delete(server.id);
        this.remember(server).catch(() => {});
      });
    }
    this.timer = setInterval(() => this.tickAll(), this.tickMs);
    this.timer.unref?.();
  }

  stop() {
    clearInterval(this.timer);
    this.timer = null;
    for (const w of this.watches.values()) clearTimeout(w.revive);
  }

  state(server) {
    let w = this.watches.get(server.id);
    if (!w) {
      w = { pid: null, since: null, expected: false, copies: 0, copiesSaid: '', crashes: [], revive: null, last: null };
      this.watches.set(server.id, w);
    }
    return w;
  }

  exeOf(server) {
    const r = this.recorded(server);
    return r ? r.exe : null;
  }

  autoRestart(server) {
    return this.bot.store.get(`server-${server.id}-watch`, {}).auto !== false;
  }

  setAutoRestart(server, on) {
    this.bot.store.update(`server-${server.id}-watch`, {}, (d) => {
      d.auto = Boolean(on);
    });
    if (on) this.state(server).crashes = [];
  }

  crashes(server) {
    return this.bot.store.get(`server-${server.id}-crashes`, { list: [] }).list || [];
  }

  say(server, text) {
    console.log(`[watch] ${server.name}: ${text}`);
    if (this.bot.logs && this.bot.logs.line) this.bot.logs.line(server, 'crash', text);
  }

  async copies(server) {
    const exe = this.exeOf(server);
    if (!exe) return [];
    return this.procs.find(exe).catch(() => []);
  }

  async tickAll() {
    for (const server of this.bot.servers.values()) {
      if (this.ticking.has(server.id)) continue;
      this.ticking.add(server.id);
      try {
        await this.tick(server);
      } catch (e) {
        console.error(`[watch] ${server.name}: ${e.message}`);
      } finally {
        this.ticking.delete(server.id);
      }
    }
  }

  async tick(server) {
    const exe = this.exeOf(server);
    if (!exe) return;
    let rows;
    try {
      rows = await this.procs.find(exe);
    } catch {
      return;
    }
    const w = this.state(server);
    w.copies = rows.length;
    if (rows.length > 1) {
      const ids = rows.map((r) => r.pid).join(', ');
      if (w.copiesSaid !== ids) {
        w.copiesSaid = ids;
        this.say(server, `${rows.length} copies of the game server are running (processes ${ids}). The bot watches the oldest and never starts another. Close the newer one by hand.`);
      }
    } else {
      w.copiesSaid = '';
    }
    const row = rows[0] || null;
    if (w.pid && (!row || row.pid !== w.pid)) this.exited(server, w, row);
    if (row && w.pid !== row.pid) {
      w.pid = row.pid;
      w.since = row.startedAt || this.now();
    }
  }

  exited(server, w, next) {
    const pid = w.pid;
    const up = w.since ? Math.max(0, Math.round((this.now() - w.since) / 1000)) : null;
    w.pid = null;
    w.since = null;
    if (w.expected) {
      w.expected = false;
      return;
    }
    if (next) {
      this.say(server, `The game server (process ${pid}) closed and another (process ${next.pid}) is running now, started outside the bot.`);
      return;
    }
    this.crashed(server, w, pid, up);
  }

  crashed(server, w, pid, up) {
    const at = this.now();
    w.crashes = w.crashes.filter((t) => at - t < CRASH_WINDOW_MS);
    w.crashes.push(at);
    w.last = { at, pid, up };
    this.bot.store.update(`server-${server.id}-crashes`, { list: [] }, (d) => {
      d.list = (d.list || []).concat([{ at, pid, up }]).slice(-20);
    });
    const after = up == null ? '' : ` after ${spell(up)}`;
    const what = `The game server crashed: process ${pid} closed on its own${after}.`;
    if (!this.autoRestart(server)) return this.say(server, `${what} Auto restart is off, so start it with /boot.`);
    if (!this.canBoot(server)) return this.say(server, `${what} The bot does not know how to start it, so start it by hand.`);
    if (w.crashes.length >= CRASH_LIMIT) return this.say(server, `${what} That is ${w.crashes.length} crashes in 10 minutes, so the bot stopped starting it. Fix it, then use /boot.`);
    this.say(server, `${what} Starting it again in ${Math.round(this.crashDelayMs / 1000)} seconds.`);
    clearTimeout(w.revive);
    w.revive = setTimeout(() => {
      w.revive = null;
      this.revive(server).catch((e) => this.say(server, `The crashed server could not be started again: ${e.message}`));
    }, this.crashDelayMs);
    w.revive.unref?.();
    return null;
  }

  async revive(server) {
    const w = this.state(server);
    if (w.pid || server.online) return;
    await this.guarded(server, async () => {
      if ((await this.copies(server)).length) return;
      await this.run(server, this.needPlan(server));
      this.say(server, 'The game server is starting again after the crash.');
    });
  }

  key(server) {
    return `server-${server.id}-boot`;
  }

  async remember(server) {
    const file = String(await server.value('botcore startfile', { timeout: 10000 }).catch(() => 'none'));
    if (file === 'none' || !fs.existsSync(file)) return;
    this.bot.store.update(this.key(server), {}, (d) => {
      d.file = file;
    });
  }

  recorded(server) {
    const { file } = this.bot.store.get(this.key(server), {});
    if (!file) return null;
    let lines;
    try {
      lines = fs.readFileSync(file, 'utf8').split(/\r?\n/);
    } catch {
      return null;
    }
    const [pid, exe, cwd, ...args] = lines;
    if (!exe || !fs.existsSync(exe)) return null;
    return { pid: Number(pid) || null, exe, cwd: cwd || path.dirname(exe), args: args.filter((a) => a !== '') };
  }

  custom(text) {
    const whole = text.trim().replace(/^"(.*)"$/, '$1');
    if (fs.existsSync(whole)) return { command: `"${whole}"`, cwd: path.dirname(whole) };
    return { command: text.trim(), cwd: this.bot.config.root || process.cwd() };
  }

  plan(server) {
    const record = this.recorded(server);
    if (server.config.start) return { ...this.custom(server.config.start), pid: record ? record.pid : null };
    return record;
  }

  canBoot(server) {
    return Boolean(this.plan(server));
  }

  needPlan(server) {
    const plan = this.plan(server);
    if (!plan) throw new UserError(NO_WAY);
    return plan;
  }

  launch(plan) {
    return new Promise((resolve, reject) => {
      const child = plan.command
        ? spawn(plan.command, [], { shell: true, cwd: plan.cwd, detached: true, stdio: 'ignore', windowsHide: true })
        : spawn(plan.exe, plan.args, { cwd: plan.cwd, detached: true, stdio: 'ignore' });
      child.once('error', reject);
      child.once('spawn', () => {
        child.unref();
        resolve();
      });
    });
  }

  portOpen(server) {
    return new Promise((resolve) => {
      const socket = net.connect({ host: server.config.host, port: server.config.port });
      const done = (open) => {
        socket.destroy();
        resolve(open);
      };
      socket.setTimeout(1500, () => done(false));
      socket.once('connect', () => done(true));
      socket.once('error', () => done(false));
    });
  }

  alive(pid) {
    return alive(pid);
  }

  async gone(server, pid, ms) {
    const end = Date.now() + ms;
    for (;;) {
      if (!(pid ? this.alive(pid) : await this.portOpen(server))) return true;
      if (Date.now() >= end) return false;
      await new Promise((r) => setTimeout(r, this.pollMs));
    }
  }

  async guarded(server, work) {
    if (this.busy.has(server.id)) throw new UserError(`${server.name} is being closed or restarted right now.`);
    this.busy.add(server.id);
    try {
      return await work();
    } finally {
      this.busy.delete(server.id);
    }
  }

  async run(server, plan) {
    try {
      await this.launch(plan);
    } catch (e) {
      throw new UserError(`The server could not be started: ${e.message}`);
    }
    this.starting.set(server.id, Date.now());
  }

  async boot(server) {
    return this.guarded(server, async () => {
      if (server.online) throw new UserError(`${server.name} is already running.`);
      const plan = this.needPlan(server);
      const since = this.starting.get(server.id);
      if (since && Date.now() - since < HOLD_MS) throw new UserError(`${server.name} was started a moment ago. Loading the world takes a few minutes.`);
      const rows = await this.copies(server);
      if (rows.length) throw new UserError(`${server.name} is already running (process ${rows[0].pid}), so a second copy was not started. It may still be loading the world.`);
      if (await this.portOpen(server)) throw new UserError(`The console of ${server.name} already answers, so a server is starting or stuck on this PC. Give it a few minutes, or close it by hand.`);
      clearTimeout(this.state(server).revive);
      await this.run(server, plan);
    });
  }

  async close(server, { seconds = 0, reason = null, what }) {
    if (seconds > 0 && server.players().length) {
      const text = `Server ${what} in ${seconds} seconds${reason ? `: ${reason}` : ''}`;
      const banner = seconds >= 10 && typeof server.canShow === 'function' && server.canShow();
      const shown = banner ? await server.bell(`Server ${what} in {t}${reason ? `: ${reason}` : ''}`, seconds, { count: true }).catch(() => null) : null;
      if (!shown) await server.run(`player message * ${quoteText(text, 150)} ${Math.min(seconds, 60)}`, { allowError: true });
      await new Promise((r) => setTimeout(r, seconds * 1000));
    }
    const saved = await server.run('save now', { allowError: true, timeout: 120000 });
    if (saved.error) throw new UserError(`The world did not save, so the server stays up. ${saved.error}`);
    const w = this.state(server);
    w.expected = true;
    clearTimeout(w.revive);
    await server.run('quit', { allowError: true, timeout: 8000 }).catch(() => {});
  }

  async closed(server, pid, ms) {
    if (!this.exeOf(server)) return this.gone(server, pid, ms);
    const end = Date.now() + ms;
    for (;;) {
      if (!(await this.copies(server)).length) return true;
      if (Date.now() >= end) return false;
      await new Promise((r) => setTimeout(r, this.pollMs));
    }
  }

  async shutdown(server, options) {
    return this.guarded(server, () => this.close(server, { ...options, what: 'closes' }));
  }

  async restart(server, options) {
    const plan = this.needPlan(server);
    return this.guarded(server, async () => {
      await this.close(server, { ...options, what: 'restarts' });
      const w = this.state(server);
      const pid = w.pid || plan.pid;
      let forced = false;
      if (!(await this.closed(server, pid, EXIT_MS))) {
        forced = true;
        const left = (await this.copies(server)).map((r) => r.pid);
        const targets = left.length ? left : pid ? [pid] : [];
        if (!targets.length) forced = false;
        for (const p of targets) await this.procs.kill(p);
        if (!(await this.closed(server, pid, FORCE_MS))) throw new UserError(`${server.name} saved but the game did not close, so it was not started again. Close it by hand, then use /boot.`);
      }
      const rows = await this.copies(server);
      if (rows.length) throw new UserError(`${server.name} closed, but another copy is running (process ${rows[0].pid}), so a second one was not started.`);
      await this.run(server, plan);
      return { forced };
    });
  }
}

module.exports = Power;
