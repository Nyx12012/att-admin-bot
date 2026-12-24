(function () {
  'use strict';
  var el = TP.el;
  var me = null;
  var players = [];
  var places = [];
  var target = null;
  var rows = [];

  var targetsBox = document.getElementById('targets');
  var targetLine = document.getElementById('targetLine');
  var you = document.getElementById('you');
  var note = document.getElementById('refreshNote');
  var cats = document.getElementById('categories');

  function youName() {
    return me && !me.local ? me.name : (you.value || '').trim();
  }

  function youOnline() {
    var n = youName().toLowerCase();
    for (var i = 0; i < players.length; i++) if (players[i].name.toLowerCase() === n) return players[i];
    return null;
  }

  function pickTarget(p) {
    target = p;
    Array.prototype.forEach.call(targetsBox.querySelectorAll('.tab'), function (b) {
      b.setAttribute('aria-pressed', p && b.dataset.id === String(p.id) ? 'true' : 'false');
    });
    if (p) TP.tag(targetLine, 'live', p.name);
    else TP.tag(targetLine, 'cold', 'No target chosen');
    rows.forEach(function (r) { r.reset(); r.preview(); });
  }

  function loadPlayers() {
    note.textContent = '';
    return TP.api('/api/players').then(function (j) {
      if (!j.ok) {
        TP.tag(note, 'crit', j.error || 'Could not list players');
        return;
      }
      players = j.players || [];
      targetsBox.textContent = '';
      if (players.length === 0) targetsBox.appendChild(el('span', 'tnone', 'Nobody is online.'));
      players.forEach(function (p) {
        var b = el('button', 'tab', p.name);
        b.type = 'button';
        b.dataset.id = String(p.id);
        b.setAttribute('aria-pressed', 'false');
        b.addEventListener('click', function () { pickTarget(p); });
        targetsBox.appendChild(b);
      });
      var still = null;
      if (target) players.forEach(function (p) { if (p.id === target.id) still = p; });
      pickTarget(still);
      TP.tag(note, 'live', players.length + (players.length === 1 ? ' player online' : ' players online'));
    });
  }

  function field(entry, a) {
    var box = el('div', 'cmd__f');
    var id = 'f_' + entry.id + '_' + a.name;
    var lab = el('label', null, a.label || a.name);
    lab.htmlFor = id;
    box.appendChild(lab);
    var input;
    if (a.options || a.kind === 'place') {
      input = el('select', 'field');
      var opts = a.options || places.map(function (p) { return { value: p, label: p }; });
      opts.forEach(function (o) {
        var opt = el('option', null, o.label || o.value);
        opt.value = o.value;
        input.appendChild(opt);
      });
    } else {
      input = el('input', 'field');
      input.type = a.kind === 'number' ? 'number' : 'text';
      input.maxLength = a.kind === 'message' ? 200 : 40;
      input.autocomplete = 'off';
    }
    input.id = id;
    input.dataset.arg = a.name;
    box.appendChild(input);
    return { box: box, input: input, arg: a };
  }

  function row(entry) {
    var r = {};
    var wrap = el('div', 'cmd' + (entry.destructive ? ' danger' : ''));
    var left = el('div');
    left.appendChild(el('h4', 'cmd__n', entry.label + (entry.needsMe ? ' (Me)' : '')));
    left.appendChild(el('p', 'cmd__d', entry.desc || ''));
    wrap.appendChild(left);
    var right = el('div', 'cmd__r');
    var fields = (entry.args || []).map(function (a) { return field(entry, a); });
    fields.forEach(function (f) { right.appendChild(f.box); });
    if (entry.destructive) {
      var warn = el('p', 'cmd__warn');
      var lamp = el('span', 'lamp');
      lamp.setAttribute('data-s', 'crit');
      warn.appendChild(lamp);
      warn.appendChild(el('span', null, 'Asks for a confirm first.'));
      right.appendChild(warn);
    }
    var run = el('button', 'btn cmd__run' + (entry.destructive ? ' btn--crit' : ' btn--primary'), 'Run');
    run.type = 'button';
    right.appendChild(run);
    wrap.appendChild(right);
    var pre = null, code = null;
    if (entry.template) {
      pre = el('div', 'cmd__pre');
      pre.appendChild(el('span', 'cmd__prel', 'Sends'));
      code = el('code', 'raw');
      pre.appendChild(code);
      wrap.appendChild(pre);
    }
    var res = el('div', 'cmd__res');
    res.setAttribute('aria-live', 'polite');
    wrap.appendChild(res);
    var hash = null, timer = null;

    function args() {
      var o = {};
      fields.forEach(function (f) { o[f.arg.name] = f.input.value; });
      return o;
    }

    r.preview = function () {
      if (!code) return;
      var a = args();
      code.textContent = entry.template
        .replace('{target}', target ? target.name : '<target>')
        .replace('{me}', youName() || '<you>')
        .replace(/\{arg:([a-z]+)\}/g, function (m, n) { return a[n] || '<' + n + '>'; });
    };

    r.reset = function () {
      hash = null;
      if (timer) clearTimeout(timer);
      timer = null;
      run.textContent = 'Run';
    };

    function show(state, text, raw) {
      res.textContent = '';
      res.classList.add('has');
      var t = el('span', 'tag');
      TP.tag(t, state, text);
      res.appendChild(t);
      if (raw) res.appendChild(el('code', 'raw', raw));
    }

    fields.forEach(function (f) { f.input.addEventListener('input', r.preview); f.input.addEventListener('change', r.preview); });

    run.addEventListener('click', function () {
      var needsTarget = entry.needsTarget;
      var needsMe = entry.needsMe;
      if (needsTarget && !target) { show('warn', 'Pick a player first.'); return; }
      var mine = youOnline();
      if (needsMe && !mine) { show('warn', me.local ? 'Type your in-game name in You are. You must be online.' : 'You must be online for this one.'); return; }
      var body = { id: entry.id, target: target ? String(target.id) : null, me: mine ? String(mine.id) : null, args: args() };
      if (hash) body.hash = hash;
      run.disabled = true;
      TP.api('/api/run', body).then(function (j) {
        run.disabled = false;
        if (j.ok && j.preview) {
          hash = j.hash;
          run.textContent = 'Confirm';
          show('warn', j.text, j.line || null);
          timer = setTimeout(r.reset, 110000);
          return;
        }
        r.reset();
        var raw = null;
        if (j.raw) raw = (j.line ? j.line + '\n' : '') + (j.raw.error || (j.raw.json != null ? JSON.stringify(j.raw.json) : j.raw.text || ''));
        show(j.ok ? 'live' : 'crit', j.text || j.error || 'No answer', raw);
      });
    });

    r.node = wrap;
    r.preview();
    return r;
  }

  function render(entries) {
    cats.textContent = '';
    rows = [];
    var groups = {};
    var order = [];
    entries.forEach(function (e) {
      if (!groups[e.group]) { groups[e.group] = []; order.push(e.group); }
      groups[e.group].push(e);
    });
    if (order.length === 0) {
      var none = el('div', 'cmdnote');
      none.appendChild(el('p', null, 'No buttons for your role on this server.'));
      cats.appendChild(none);
      return;
    }
    order.forEach(function (g) {
      var sec = el('section', 'sec cmdgroup');
      var head = el('div', 'sechead');
      var hd = el('div');
      hd.appendChild(el('span', 'eyebrow', 'Commands'));
      hd.appendChild(el('h2', 'disp', g));
      head.appendChild(hd);
      sec.appendChild(head);
      groups[g].forEach(function (e) {
        var r = row(e);
        rows.push(r);
        sec.appendChild(r.node);
      });
      cats.appendChild(sec);
    });
  }

  TP.start('/').then(function (m) {
    if (!m) return;
    me = m;
    if (me.local) {
      you.value = TP.store('you') || '';
      you.addEventListener('input', function () {
        TP.store('you', you.value.trim() || null);
        rows.forEach(function (r) { r.preview(); });
      });
    } else {
      you.value = me.name;
      you.disabled = true;
    }
    document.getElementById('refreshTargets').addEventListener('click', loadPlayers);
    Promise.all([TP.api('/api/catalogue'), TP.api('/api/places'), loadPlayers()]).then(function (all) {
      places = all[1].ok ? all[1].places : [];
      if (!all[0].ok) {
        cats.textContent = '';
        cats.appendChild(el('p', 'note problem', all[0].error || 'Could not load the buttons.'));
        return;
      }
      render(all[0].entries);
    });
  });
})();
