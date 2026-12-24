const { isSafeName, quoteName } = require('../game/text');

const FILE = /^\d{4}-\d{2}-\d{2}_\d{2}-\d{2}-\d{2}-\d{3}_[A-Za-z0-9_-]{1,60}\.json$/;
const PLACES = ['belt', 'bag'];

function missing(server) {
  if (!server.botcore) return `${server.name} has no BotCore server mod, so there are no inventory tools.`;
  return `The BotCore on ${server.name} has no inventory part. Update BotCore on the game server.`;
}

function parse(r) {
  if (r.result != null && typeof r.result === 'object') return r.result;
  const text = String(typeof r.result === 'string' && r.result.trim() ? r.result : r.resultString ?? '').trim();
  if (!/^[[{]/.test(text)) return null;
  try {
    return JSON.parse(text);
  } catch {
    return null;
  }
}

async function ask(server, line) {
  let r;
  try {
    r = await server.run(line, { allowError: true, timeout: 30000 });
  } catch (e) {
    return { error: e.message };
  }
  const json = r && !r.error ? parse(r) : null;
  if (!json || typeof json !== 'object') return { off: true, why: missing(server) };
  if (!Array.isArray(json) && json.on === false) return { off: true, why: String(json.why || 'The inventory tools are off on the game server.') };
  if (!Array.isArray(json) && typeof json.error === 'string') return { error: json.error };
  return { json };
}

function player(server, name) {
  const text = typeof name === 'string' ? name.trim() : '';
  if (!isSafeName(text)) return null;
  const online = server.roster.get(text.toLowerCase());
  return online && isSafeName(online.username) ? online.username : text;
}

function file(name) {
  return typeof name === 'string' && FILE.test(name) ? name : null;
}

function line(verb, name, ...rest) {
  return ['botcore inv', verb, quoteName(name), ...rest].join(' ');
}

function rows(inv) {
  const out = new Map();
  for (const where of PLACES) {
    const list = inv && Array.isArray(inv[where]) ? inv[where] : [];
    for (const r of list) {
      if (!r || typeof r !== 'object') continue;
      const slot = Number(r.slot);
      const sub = r.sub == null ? null : Number(r.sub);
      const row = { where, slot, sub, name: String(r.name ?? ''), quantity: Number(r.quantity ?? 1) };
      if (r.code != null) row.code = r.code;
      out.set(`${where}:${slot}:${sub ?? ''}`, row);
    }
  }
  return out;
}

function order(a, b) {
  return PLACES.indexOf(a.where) - PLACES.indexOf(b.where) || a.slot - b.slot || (a.sub ?? -1) - (b.sub ?? -1);
}

function diff(now, then) {
  const before = rows(now);
  const after = rows(then);
  const added = [];
  const removed = [];
  const changed = [];
  let same = 0;
  for (const [key, r] of after) {
    const old = before.get(key);
    if (!old) added.push(r);
    else if (old.name !== r.name || old.quantity !== r.quantity) changed.push({ where: r.where, slot: r.slot, sub: r.sub, from: old, to: r });
    else same += 1;
  }
  for (const [key, r] of before) if (!after.has(key)) removed.push(r);
  added.sort(order);
  removed.sort(order);
  changed.sort(order);
  return { added, removed, changed, same };
}

function spot(raw) {
  if (!raw || typeof raw !== 'object') return null;
  const where = raw.where === 'belt' || raw.where === 'bag' ? raw.where : null;
  const slot = Number(raw.slot);
  const sub = raw.sub == null || raw.sub === '' ? null : Number(raw.sub);
  if (!where || !Number.isInteger(slot) || slot < 0 || slot > 63) return null;
  if (sub != null && (!Number.isInteger(sub) || sub < 0 || sub > 199)) return null;
  return { where, slot, sub };
}

function spotArgs(s) {
  return [s.where, String(s.slot), s.sub == null ? 'none' : String(s.sub)];
}

function spotText(s) {
  return `${s.where} slot ${s.slot + 1}${s.sub == null ? '' : `, inside ${s.sub + 1}`}`;
}

function code(raw) {
  const t = String(raw ?? '').trim();
  return /^\d{1,10}$/.test(t) && Number(t) > 0 && Number(t) <= 4294967295 ? t : null;
}

function expect(raw) {
  const t = String(raw ?? 'any').trim().toLowerCase();
  return t === 'any' || t === 'empty' || code(t) ? t : null;
}

function summary(inv) {
  const o = inv && typeof inv === 'object' ? inv : {};
  return { username: o.username ?? null, offline: o.offline === true, cached: o.cached === true, file: o.file ?? null };
}

module.exports = { ask, player, file, line, diff, summary, missing, spot, spotArgs, spotText, code, expect, FILE };
