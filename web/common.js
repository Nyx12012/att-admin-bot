(function () {
  'use strict';

  function el(tag, cls, text) {
    var e = document.createElement(tag);
    if (cls) e.className = cls;
    if (text != null) e.textContent = text;
    return e;
  }

  function store(key, value) {
    try {
      if (value === undefined) return window.localStorage.getItem('tp.' + key);
      if (value === null) window.localStorage.removeItem('tp.' + key);
      else window.localStorage.setItem('tp.' + key, value);
    } catch (e) { return null; }
    return null;
  }

  function withServer(path) {
    var id = store('server');
    if (!id) return path;
    return path + (path.indexOf('?') < 0 ? '?' : '&') + 'server=' + encodeURIComponent(id);
  }

  function api(path, body) {
    var opts = { credentials: 'same-origin', headers: {} };
    path = withServer(path);
    if (body !== undefined) {
      opts.method = 'POST';
      opts.headers['Content-Type'] = 'application/json';
      opts.body = JSON.stringify(body);
    }
    return fetch(path, opts).then(function (r) {
      return r.json().catch(function () { return { ok: false, error: 'the server sent something that is not JSON' }; }).then(function (j) {
        j.status = r.status;
        if (r.status === 401) signedOut();
        return j;
      });
    }, function () {
      return { ok: false, status: 0, error: 'the panel cannot reach the server' };
    });
  }

  function signedOut() {
    var main = document.getElementById('main');
    if (!main || main.dataset.out) return;
    main.dataset.out = '1';
    main.textContent = '';
    var page = el('div', 'authpage');
    var card = el('div', 'card');
    card.appendChild(el('h1', null, 'Sign in'));
    card.appendChild(el('p', null, 'Open a new one-time sign-in link: /panel in Discord, or ask your server owner. A link works once.'));
    page.appendChild(card);
    main.appendChild(page);
  }

  function bar(me, current) {
    var host = document.getElementById('sitebar');
    if (!host) return;
    host.className = 'sitebar';
    host.textContent = '';
    var brand = el('a', 'sitebar__brand');
    brand.href = '/';
    brand.appendChild(el('span', 'sitebar__mark'));
    brand.appendChild(el('span', null, me && me.brand ? me.brand : 'TavernPanel'));
    host.appendChild(brand);
    var nav = el('nav');
    nav.setAttribute('aria-label', 'Pages');
    var pages = [['/', 'Commands', true], ['/inventory', 'Inventory', me && me.inventory], ['/console', 'Console', me && me.console], ['/audit', 'Audit', me && me.console]];
    pages.forEach(function (p) {
      if (!p[2]) return;
      var a = el('a', null, p[1]);
      a.href = p[0];
      if (p[0] === current) a.setAttribute('aria-current', 'page');
      nav.appendChild(a);
    });
    host.appendChild(nav);
    var end = el('div', 'sitebar__end');
    if (me && me.servers && me.servers.length > 1) {
      var pick = el('select', 'field');
      pick.setAttribute('aria-label', 'Server');
      me.servers.forEach(function (s) {
        var o = el('option', null, s.name + (s.tavernpanel ? ' (own TavernPanel)' : ''));
        o.value = s.id;
        if (s.id === me.server) o.selected = true;
        pick.appendChild(o);
      });
      pick.addEventListener('change', function () {
        store('server', pick.value);
        location.reload();
      });
      end.appendChild(pick);
    }
    if (me) {
      end.appendChild(el('span', 'sitebar__who', me.local ? 'This PC, owner' : me.name + ', ' + me.role));
      if (!me.local) {
        var out = el('button', 'signout', 'Sign out');
        out.type = 'button';
        out.addEventListener('click', function () {
          out.disabled = true;
          api('/api/signout', {}).then(function () { location.href = '/'; });
        });
        end.appendChild(out);
      }
    }
    host.appendChild(end);
  }

  function redeem() {
    var q = new URLSearchParams(location.search || '');
    var h = /^#t=([A-Za-z0-9_-]{16,64})$/.exec(location.hash || '');
    var t = h ? h[1] : q.get('t');
    if (!t || !/^[A-Za-z0-9_-]{16,64}$/.test(t)) return Promise.resolve(null);
    q.delete('t');
    var rest = q.toString();
    try { history.replaceState(null, '', location.pathname + (rest ? '?' + rest : '')); } catch (e) { location.hash = ''; }
    return api('/api/redeem', { token: t });
  }

  function start(current) {
    bar(null, current);
    return redeem().then(function (r) {
      if (r && !r.ok) {
        var main = document.getElementById('main');
        if (main) {
          main.dataset.out = '1';
          main.textContent = '';
          var page = el('div', 'authpage');
          var card = el('div', 'card');
          card.appendChild(el('h1', null, 'Link not accepted'));
          card.appendChild(el('p', null, r.error || 'Ask for a new link.'));
          page.appendChild(card);
          main.appendChild(page);
        }
        return null;
      }
      return api('/api/me').then(function (me) {
        if (!me.ok) {
          if (me.status === 403) {
            var main = document.getElementById('main');
            main.dataset.out = '1';
            main.textContent = '';
            var page = el('div', 'authpage');
            var card = el('div', 'card');
            card.appendChild(el('h1', null, 'No access'));
            card.appendChild(el('p', null, 'Your login has no owner, admin or moderator role on this server.'));
            page.appendChild(card);
            main.appendChild(page);
          }
          return null;
        }
        if (me.server) store('server', me.server);
        if (me.brand) Array.prototype.forEach.call(document.querySelectorAll('.pagehead .eyebrow'), function (e) { e.textContent = me.brand; });
        bar(me, current);
        return me;
      });
    });
  }

  function tag(node, state, text) {
    node.textContent = '';
    node.setAttribute('data-s', state);
    var lamp = el('span', 'lamp');
    lamp.setAttribute('data-s', state);
    node.appendChild(lamp);
    node.appendChild(el('span', null, text));
  }

  window.TP = { el: el, api: api, store: store, start: start, tag: tag };
})();
