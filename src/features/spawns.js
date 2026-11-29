const { prefabName, vec, vecText, UserError } = require('../game/text');
const { moved, posed } = require('../core/pose');

const KEEP = 5;
const WINDOW_MS = 10 * 60000;
const MAX_IDS = 60;

class Spawns {
  constructor(bot) {
    this.bot = bot;
    this.batches = new Map();
    this.starts = new Map();
  }

  start() {
    for (const server of this.bot.servers.values()) server.on('ready', () => this.forget(server));
  }

  key(server, actor) {
    return `${server.id}:${String(actor).toLowerCase()}`;
  }

  forget(server) {
    for (const map of [this.batches, this.starts]) {
      for (const k of [...map.keys()]) if (k.startsWith(`${server.id}:`)) map.delete(k);
    }
  }

  async info(server, id) {
    const n = Number(id);
    if (!Number.isInteger(n) || n <= 0) return null;
    const v = await server.value(`select get ${n}`, { allowError: true }).catch(() => null);
    if (!v || typeof v !== 'object' || v.Identifier == null) return null;
    return {
      id: Number(v.Identifier),
      hash: Number(v.PrefabHash),
      name: prefabName(v.Name || ''),
      pos: vec(v.Position),
      rot: vec(v.Rotation),
      parent: Number(v.ChunkingParent) || 0,
    };
  }

  async record(server, actor, label, made) {
    const entries = [];
    for (const e of made || []) {
      if (entries.length >= MAX_IDS) break;
      const id = Number(e && (e.Identifier ?? e.identifier));
      if (!Number.isInteger(id) || id <= 0) continue;
      const got = await this.info(server, id);
      if (!got || !Number.isFinite(got.hash)) continue;
      entries.push({ id, hash: got.hash, name: got.name || prefabName(e.Name || '') || label });
    }
    if (!entries.length) return null;
    const key = this.key(server, actor);
    const list = (this.batches.get(key) || []).filter((b) => Date.now() - b.at < WINDOW_MS);
    const batch = { at: Date.now(), label, entries };
    list.unshift(batch);
    this.batches.set(key, list.slice(0, KEEP));
    return batch;
  }

  last(server, actor) {
    const list = (this.batches.get(this.key(server, actor)) || []).filter((b) => Date.now() - b.at < WINDOW_MS);
    return list[0] || null;
  }

  recent(server, actor) {
    const seen = new Set();
    const out = [];
    for (const b of this.batches.get(this.key(server, actor)) || []) {
      if (Date.now() - b.at >= WINDOW_MS) continue;
      for (const e of b.entries) {
        if (seen.has(e.id)) continue;
        seen.add(e.id);
        out.push({ ...e, at: b.at });
      }
    }
    return out;
  }

  async undo(server, actor) {
    const key = this.key(server, actor);
    const batch = this.last(server, actor);
    if (!batch) throw new UserError('Nothing to undo: no spawn of yours in the last 10 minutes.');
    let removed = 0;
    let skipped = 0;
    for (const e of batch.entries) {
      const now = await this.info(server, e.id);
      if (!now || now.hash !== e.hash) {
        skipped += 1;
        continue;
      }
      if (await server.destroyEntity(e.id)) removed += 1;
      else skipped += 1;
    }
    this.batches.set(key, (this.batches.get(key) || []).filter((b) => b !== batch));
    return { label: batch.label, removed, skipped, total: batch.entries.length };
  }

  async move(server, actor, id, hash, dir, step, deg, yaw) {
    const now = await this.info(server, id);
    if (!now || now.hash !== hash) throw new UserError('That thing is gone or changed. Refresh the list.');
    if (now.parent) throw new UserError(`${now.name || 'That'} is held or in a slot, so it cannot be moved.`);
    if (!now.pos || !now.rot) throw new UserError('The game did not say where that is.');
    const sk = `${this.key(server, actor)}:${id}`;
    if (!this.starts.has(sk) || this.starts.get(sk).hash !== hash) this.starts.set(sk, { hash, pos: now.pos, rot: now.rot, name: now.name });
    const next = moved(now.pos, now.rot, dir, step, deg, yaw);
    if (!next) throw new UserError('Unknown move.');
    await this.place(server, id, now, next.pos, next.rot);
    return { name: now.name, label: next.label, pos: next.pos, rot: next.rot };
  }

  async set(server, actor, id, hash, pos, rot) {
    const now = await this.info(server, id);
    if (!now || now.hash !== hash) throw new UserError('That thing is gone or changed. Refresh the list.');
    if (now.parent) throw new UserError(`${now.name || 'That'} is held or in a slot, so it cannot be moved.`);
    if (!now.pos || !now.rot) throw new UserError('The game did not say where that is.');
    const next = posed(now.pos, pos, rot);
    if (next.error) throw new UserError(next.error);
    const sk = `${this.key(server, actor)}:${id}`;
    if (!this.starts.has(sk) || this.starts.get(sk).hash !== hash) this.starts.set(sk, { hash, pos: now.pos, rot: now.rot, name: now.name });
    await this.place(server, id, now, next.pos, next.rot);
    return { name: now.name, pos: next.pos, rot: next.rot, far: next.far };
  }

  async remove(server, id, hash) {
    const now = await this.info(server, id);
    if (!now || now.hash !== hash) throw new UserError('That has changed or is gone. Refresh the list.');
    if (now.parent) throw new UserError(`${now.name || 'That'} is held or in a slot, so it cannot be removed.`);
    if (!(await server.destroyEntity(id))) throw new UserError('The game did not remove it.');
    return now;
  }

  async undoMove(server, actor, id, hash) {
    const sk = `${this.key(server, actor)}:${id}`;
    const start = this.starts.get(sk);
    if (!start || start.hash !== hash) throw new UserError('Nothing to undo for that one yet.');
    const now = await this.info(server, id);
    if (!now || now.hash !== hash) throw new UserError('That thing is gone or changed.');
    if (now.parent) throw new UserError(`${now.name || 'That'} is held or in a slot now.`);
    await this.place(server, id, now, start.pos, start.rot);
    this.starts.delete(sk);
    return { name: now.name, pos: start.pos };
  }

  place(server, id, now, pos, rot) {
    return server.selected(async () => {
      if (!(await server.pick(id))) throw new UserError('The game could not select that thing.');
      const same = (a, b) => a.every((v, i) => Math.abs(v - b[i]) < 0.0005);
      if (!same(pos, now.pos)) await server.run(`select move exact ${vecText(pos)}`);
      if (!same(rot, now.rot)) await server.run(`select rotate exact ${vecText(rot)}`);
    });
  }
}

module.exports = Spawns;
