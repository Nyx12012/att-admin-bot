const { UserError, safeKey, own, prefabName } = require('../game/text');

const SAVE_STRING = /^[0-9,|]{5,6000}$/;
const PIECE = /^[0-9,|]{1,700}$/;
const MAX = 200;
const PART = 640;
const PARTS = 10;
const UPLOAD_MS = 2 * 60000;

function squash(text) {
  return String(text ?? '').replace(/\s+/g, '');
}

function check(text) {
  const t = squash(text);
  if (!SAVE_STRING.test(t)) throw new UserError('A save string only has digits, commas and pipes, from 5 to 6000 of them.');
  return t;
}

function keyOf(raw) {
  return safeKey(String(raw ?? '').trim().replace(/\s+/g, '-'));
}

function baseOf(item) {
  try {
    return keyOf(item);
  } catch {
    return 'item';
  }
}

class Strings {
  constructor(bot) {
    this.bot = bot;
    this.ups = new Map();
  }

  doc(server) {
    return this.bot.store.get(`server-${server.id}-strings`, {});
  }

  save(server) {
    this.bot.store.save(`server-${server.id}-strings`);
  }

  list(server) {
    return Object.entries(this.doc(server)).sort(([a], [b]) => a.localeCompare(b)).map(([key, v]) => ({ key, ...v }));
  }

  get(server, raw) {
    const key = keyOf(raw);
    const v = own(this.doc(server), key);
    if (!v) throw new UserError(`There is no saved string called "${key}".`);
    return { key, ...v };
  }

  free(server, base) {
    const doc = this.doc(server);
    let key = base.slice(0, 32);
    for (let n = 2; own(doc, key); n++) {
      const tail = `-${n}`;
      key = `${base.slice(0, 32 - tail.length)}${tail}`;
    }
    return key;
  }

  put(server, raw, text, { by = '', from = '', item = '' } = {}) {
    const data = check(text);
    const doc = this.doc(server);
    const key = keyOf(raw);
    const old = own(doc, key);
    if (old && old.data === data) return { key, same: true, size: data.length };
    if (!old && Object.keys(doc).length >= MAX) throw new UserError(`This server already keeps ${MAX} saved strings. Delete some first.`);
    doc[key] = { data, item: String(item || (old && old.item) || '').slice(0, 40), by: String(by).slice(0, 64), from, at: Date.now() };
    this.save(server);
    return { key, replaced: Boolean(old), size: data.length };
  }

  remove(server, raw) {
    const x = this.get(server, raw);
    delete this.doc(server)[x.key];
    this.save(server);
    return x;
  }

  rename(server, raw, to) {
    const x = this.get(server, raw);
    const key = keyOf(to);
    if (key === x.key) return { from: x.key, key };
    const doc = this.doc(server);
    if (own(doc, key)) throw new UserError(`"${key}" is taken. Pick another name or delete that one first.`);
    const rest = { ...x };
    delete rest.key;
    doc[key] = rest;
    delete doc[x.key];
    this.save(server);
    return { from: x.key, key };
  }

  async held(server, player) {
    const inv = await server.inventory(player);
    return inv ? [inv.RightHand, inv.LeftHand].filter((e) => e && e.Identifier != null) : [];
  }

  async capture(server, entity, { by = '', from = 'held', name = null } = {}) {
    const item = prefabName(entity.Name || '') || 'item';
    const text = await server.entityString(Number(entity.Identifier));
    if (!text) throw new UserError(`The game gave no save string for ${item}. Hold it still and try again.`);
    const data = check(text);
    if (name) return { ...this.put(server, name, data, { by, from, item }), item };
    const same = this.list(server).find((x) => x.data === data);
    if (same) return { key: same.key, same: true, size: data.length, item };
    return { ...this.put(server, this.free(server, baseOf(item)), data, { by, from, item }), item };
  }

  part(server, player, { name, i, of, d }) {
    const key = keyOf(name);
    if (!Number.isInteger(of) || of < 1 || of > PARTS || !Number.isInteger(i) || i < 0 || i >= of) throw new UserError('That piece of a save string is out of order.');
    const piece = squash(d);
    if (!PIECE.test(piece)) throw new UserError('A save string only has digits, commas and pipes.');
    const now = Date.now();
    for (const [k, u] of this.ups) if (now - u.at > UPLOAD_MS) this.ups.delete(k);
    const id = `${server.id}|${String(player).toLowerCase()}|${key}`;
    let u = this.ups.get(id);
    if (i === 0) u = { of, parts: [], at: now };
    if (!u || u.of !== of || u.parts.length !== i) {
      this.ups.delete(id);
      throw new UserError('A piece of that save string went missing. Send the file again.');
    }
    u.parts.push(piece);
    u.at = now;
    if (u.parts.length < of) {
      if (this.ups.size >= 50 && !this.ups.has(id)) throw new UserError('Too many strings are on their way. Try again in a minute.');
      this.ups.set(id, u);
      return { key, done: false, got: u.parts.length, of };
    }
    this.ups.delete(id);
    return { key, done: true, text: u.parts.join('') };
  }

  piece(server, raw, i) {
    const x = this.get(server, raw);
    const of = Math.max(1, Math.ceil(x.data.length / PART));
    if (!Number.isInteger(i) || i < 0 || i >= of) throw new UserError('That piece of the save string is out of range.');
    return { key: x.key, of, d: x.data.slice(i * PART, (i + 1) * PART) };
  }
}

module.exports = Strings;
module.exports.check = check;
module.exports.keyOf = keyOf;
module.exports.PART = PART;
module.exports.MAX = MAX;
