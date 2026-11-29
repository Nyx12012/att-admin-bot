const RAD = Math.PI / 180;

function rx(a) {
  const c = Math.cos(a), s = Math.sin(a);
  return [[1, 0, 0], [0, c, -s], [0, s, c]];
}

function ry(a) {
  const c = Math.cos(a), s = Math.sin(a);
  return [[c, 0, s], [0, 1, 0], [-s, 0, c]];
}

function rz(a) {
  const c = Math.cos(a), s = Math.sin(a);
  return [[c, -s, 0], [s, c, 0], [0, 0, 1]];
}

function mul(a, b) {
  const out = [[0, 0, 0], [0, 0, 0], [0, 0, 0]];
  for (let i = 0; i < 3; i++) for (let j = 0; j < 3; j++) for (let k = 0; k < 3; k++) out[i][j] += a[i][k] * b[k][j];
  return out;
}

function axis(v, a) {
  const [x, y, z] = v;
  const c = Math.cos(a), s = Math.sin(a), t = 1 - c;
  return [
    [t * x * x + c, t * x * y - s * z, t * x * z + s * y],
    [t * x * y + s * z, t * y * y + c, t * y * z - s * x],
    [t * x * z - s * y, t * y * z + s * x, t * z * z + c],
  ];
}

function fromEuler([x, y, z]) {
  return mul(ry(y * RAD), mul(rx(x * RAD), rz(z * RAD)));
}

function wrap(d) {
  let v = d % 360;
  if (v < 0) v += 360;
  return Math.abs(v - 360) < 1e-6 ? 0 : v;
}

function toEuler(m) {
  const sx = Math.max(-1, Math.min(1, -m[1][2]));
  const x = Math.asin(sx);
  let y, z;
  if (Math.abs(sx) > 0.99999) {
    y = Math.atan2(-m[2][0], m[0][0]);
    z = 0;
  } else {
    y = Math.atan2(m[0][2], m[2][2]);
    z = Math.atan2(m[1][0], m[1][1]);
  }
  return [wrap(x / RAD), wrap(y / RAD), wrap(z / RAD)];
}

function headings(yaw) {
  const a = Number(yaw) * RAD || 0;
  return { forward: [Math.sin(a), 0, Math.cos(a)], right: [Math.cos(a), 0, -Math.sin(a)] };
}

const MOVES = {
  fwd: ['forward', 1, 'forward'],
  back: ['forward', -1, 'back'],
  right: ['right', 1, 'right'],
  left: ['right', -1, 'left'],
  up: ['up', 1, 'up'],
  down: ['up', -1, 'down'],
};
const TURNS = {
  turnl: ['up', -1, 'turned left'],
  turnr: ['up', 1, 'turned right'],
  tiltf: ['right', 1, 'tilted away'],
  tiltb: ['right', -1, 'tilted back'],
};
const WORLD = {
  n: [[0, 0, 1], 'north'],
  s: [[0, 0, -1], 'south'],
  e: [[1, 0, 0], 'east'],
  w: [[-1, 0, 0], 'west'],
};
const OWN = {
  yawl: [[0, 1, 0], -1, 'turned left'],
  yawr: [[0, 1, 0], 1, 'turned right'],
  pitchf: [[1, 0, 0], 1, 'tipped forward'],
  pitchb: [[1, 0, 0], -1, 'tipped back'],
  rolll: [[0, 0, 1], 1, 'rolled left'],
  rollr: [[0, 0, 1], -1, 'rolled right'],
};
const DIRS = [...Object.keys(MOVES), ...Object.keys(TURNS), ...Object.keys(WORLD), ...Object.keys(OWN), 'level'];

function moved(pos, rot, dir, step, deg, yaw) {
  const h = headings(yaw);
  const ax = { forward: h.forward, right: h.right, up: [0, 1, 0] };
  if (MOVES[dir]) {
    const [k, sign, word] = MOVES[dir];
    const v = ax[k];
    return { pos: pos.map((p, i) => p + v[i] * step * sign), rot: rot.slice(), label: `${step} m ${word}` };
  }
  if (TURNS[dir]) {
    const [k, sign, word] = TURNS[dir];
    const m = mul(axis(ax[k], sign * deg * RAD), fromEuler(rot));
    return { pos: pos.slice(), rot: toEuler(m), label: `${word} ${deg} degrees` };
  }
  if (WORLD[dir]) {
    const [v, word] = WORLD[dir];
    return { pos: pos.map((p, i) => p + v[i] * step), rot: rot.slice(), label: `${step} m ${word}` };
  }
  if (OWN[dir]) {
    const [v, sign, word] = OWN[dir];
    const m = mul(fromEuler(rot), axis(v, sign * deg * RAD));
    return { pos: pos.slice(), rot: toEuler(m), label: `${word} ${deg} degrees` };
  }
  if (dir === 'level') {
    const e = toEuler(fromEuler(rot));
    return { pos: pos.slice(), rot: [0, e[1], 0], label: 'levelled' };
  }
  return null;
}

function posed(from, pos, rot) {
  const p = (pos || []).map(Number);
  const r = (rot || []).map(Number);
  if (p.length !== 3 || r.length !== 3 || ![...p, ...r].every(Number.isFinite)) return { error: 'The place or turn did not come through.' };
  const far = Math.hypot(p[0] - from[0], p[1] - from[1], p[2] - from[2]);
  if (far > MAX_DRAG) return { error: `That is ${Math.round(far)} m from where it was. One drag moves at most ${MAX_DRAG} m.` };
  return { pos: p.map((v) => Math.round(v * 1000) / 1000), rot: toEuler(fromEuler(r)), far };
}

const MAX_DRAG = 50;

module.exports = { moved, posed, fromEuler, toEuler, headings, DIRS, MAX_DRAG };
