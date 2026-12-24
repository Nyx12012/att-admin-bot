const crypto = require('crypto');

const LINK_MS = 10 * 60000;
const SESSION_MS = 12 * 3600000;
const CONFIRM_MS = 2 * 60000;
const TOKEN = /^[A-Za-z0-9_-]{16,64}$/;

function newToken() {
  return crypto.randomBytes(24).toString('base64url');
}

function digest(text) {
  return crypto.createHash('sha256').update(String(text ?? '')).digest();
}

function hashOf(text) {
  return digest(text).toString('hex');
}

function same(a, b) {
  return crypto.timingSafeEqual(digest(a), digest(b));
}

function isToken(text) {
  return typeof text === 'string' && TOKEN.test(text);
}

class Sessions {
  constructor(store, now = () => Date.now()) {
    this.store = store;
    this.now = now;
    this.confirms = new Map();
  }

  doc() {
    const d = this.store.get('panel-sessions', () => ({ links: {}, sessions: {} }));
    if (!d.links) d.links = {};
    if (!d.sessions) d.sessions = {};
    return d;
  }

  save() {
    this.store.save('panel-sessions');
  }

  sweep() {
    const now = this.now();
    const d = this.doc();
    let changed = false;
    for (const list of [d.links, d.sessions]) {
      for (const [k, g] of Object.entries(list)) {
        if (g.until < now) {
          delete list[k];
          changed = true;
        }
      }
    }
    for (const [k, c] of this.confirms) if (c.until < now) this.confirms.delete(k);
    if (changed) this.save();
  }

  makeLink(who) {
    this.sweep();
    const token = newToken();
    this.doc().links[hashOf(token)] = { ...who, until: this.now() + LINK_MS };
    this.save();
    return token;
  }

  redeem(token) {
    if (!isToken(token)) return null;
    const d = this.doc();
    const key = hashOf(token);
    const link = Object.prototype.hasOwnProperty.call(d.links, key) ? d.links[key] : null;
    if (!link) return null;
    delete d.links[key];
    this.save();
    if (link.until < this.now()) return null;
    const session = newToken();
    const who = { ...link, until: this.now() + SESSION_MS };
    d.sessions[hashOf(session)] = who;
    this.save();
    return { session, who };
  }

  find(session) {
    if (!isToken(session)) return null;
    const d = this.doc();
    const key = hashOf(session);
    const who = Object.prototype.hasOwnProperty.call(d.sessions, key) ? d.sessions[key] : null;
    if (!who) return null;
    if (who.until < this.now()) {
      delete d.sessions[key];
      this.save();
      return null;
    }
    return { ...who, key: `s:${key.slice(0, 16)}` };
  }

  end(session) {
    if (!isToken(session)) return;
    const d = this.doc();
    const key = hashOf(session);
    if (Object.prototype.hasOwnProperty.call(d.sessions, key)) {
      delete d.sessions[key];
      this.save();
    }
  }

  confirm(owner, what) {
    this.sweep();
    const token = newToken();
    this.confirms.set(hashOf(token), { owner, what, until: this.now() + CONFIRM_MS });
    return token;
  }

  take(token, owner, what) {
    if (!isToken(token)) return false;
    const key = hashOf(token);
    const c = this.confirms.get(key);
    if (!c) return false;
    this.confirms.delete(key);
    if (c.until < this.now()) return false;
    const a = same(c.owner, owner);
    const b = same(c.what, what);
    return a && b;
  }
}

Sessions.LINK_MS = LINK_MS;
Sessions.SESSION_MS = SESSION_MS;
Sessions.CONFIRM_MS = CONFIRM_MS;
module.exports = { Sessions };
