(function () {
  'use strict';
  var el = TP.el;
  var me = null;
  var player = null;
  var picked = null;
  var hash = null;
  var timer = null;
  var pictures = {};
  var byName = {};
  var admin = false;
  var live = null;
  var items = [];
  var chosen = null;
  var editing = null;
  var dragFrom = null;
  var clearArmed = false;
  var clearTimer = null;

  var state = document.getElementById('state');
  var tools = document.getElementById('tools');
  var online = document.getElementById('online');
  var nameBox = document.getElementById('name');
  var nowSec = document.getElementById('nowSec');
  var nowHead = document.getElementById('nowHead');
  var nowMsg = document.getElementById('nowMsg');
  var nowBox = document.getElementById('now');
  var backSec = document.getElementById('backSec');
  var backMsg = document.getElementById('backMsg');
  var backBody = document.querySelector('#backups tbody');
  var thenSec = document.getElementById('thenSec');
  var thenHead = document.getElementById('thenHead');
  var thenMsg = document.getElementById('thenMsg');
  var thenBox = document.getElementById('then');
  var change = document.getElementById('change');
  var restoreBtn = document.getElementById('restore');
  var unqueueBtn = document.getElementById('unqueue');
  var dialog = document.getElementById('edit');
  var editHead = document.getElementById('editHead');
  var editNow = document.getElementById('editNow');
  var editPic = document.getElementById('editPic');
  var editMsg = document.getElementById('editMsg');
  var findBox = document.getElementById('find');
  var groupBox = document.getElementById('group');
  var resultsBox = document.getElementById('results');
  var countBox = document.getElementById('count');
  var chosenText = document.getElementById('chosen');
  var saveBtn = document.getElementById('save');
  var clearBtn = document.getElementById('clear');
  var moveTo = document.getElementById('moveTo');
  var moveBtn = document.getElementById('doMove');

  function squash(name) {
    return String(name || '').replace(/^\d+\s*-\s*/, '').replace(/\(Clone\)$/i, '').toLowerCase().replace(/[^a-z0-9]/g, '');
  }

  function size(bytes) {
    var n = Number(bytes) || 0;
    if (n >= 1048576) return (n / 1048576).toFixed(1) + ' MB';
    if (n >= 1024) return Math.round(n / 1024) + ' KB';
    return n + ' B';
  }

  function when(at) {
    var d = new Date(at);
    return isNaN(d.getTime()) ? String(at || '') : d.toLocaleString();
  }

  function say(node, s, text) {
    node.textContent = '';
    if (!text) return;
    var t = el('span', 'tag');
    TP.tag(t, s, text);
    node.appendChild(t);
  }

  function picture(row) {
    var box = el('span', 'inv__pic');
    var code = /^\d+$/.test(String(row.code)) && pictures[row.code] ? String(row.code) : byName[squash(row.name)];
    if (code && pictures[code]) {
      var img = el('img');
      img.src = '/items/' + code;
      img.alt = '';
      img.loading = 'lazy';
      img.addEventListener('error', function () { box.textContent = ''; });
      box.appendChild(img);
    }
    return box;
  }

  function item(row, extra) {
    var li = el('li', 'inv' + (row.sub != null ? ' inv--in' : '') + (extra ? ' ' + extra : ''));
    li.appendChild(picture(row));
    li.appendChild(el('span', 'inv__n', row.name || 'Unknown item'));
    li.appendChild(el('span', 'inv__q', Number(row.quantity) > 1 ? 'x ' + row.quantity : ''));
    var where = 'slot ' + row.slot + (row.sub != null ? ', inside ' + row.sub : '');
    if (row.subSlots != null) where += ', holds ' + (row.inside != null ? row.inside + ' of ' : '') + row.subSlots;
    li.appendChild(el('span', 'inv__s', where));
    return li;
  }

  function order(a, b) {
    return (Number(a.slot) - Number(b.slot)) || ((a.sub == null ? -1 : Number(a.sub)) - (b.sub == null ? -1 : Number(b.sub)));
  }

  function box(title, rows, slots) {
    var wrap = el('div', 'invbox');
    var h = el('h3', null, title);
    var list = Array.isArray(rows) ? rows.slice().sort(order) : [];
    var top = list.filter(function (r) { return r.sub == null; }).length;
    if (slots != null) h.appendChild(el('span', 'count', top + ' of ' + slots + ' slots used'));
    wrap.appendChild(h);
    if (list.length === 0) {
      wrap.appendChild(el('p', 'empty', 'Empty.'));
      return wrap;
    }
    var ul = el('ul', 'invlist');
    list.forEach(function (r) { ul.appendChild(item(r)); });
    wrap.appendChild(ul);
    return wrap;
  }

  function draw(into, inv) {
    into.textContent = '';
    into.appendChild(box('Belt', inv.belt, inv.beltSlots));
    into.appendChild(box('Bag', inv.bag, inv.bagSlots));
  }

  function place(r) {
    return (r.where === 'bag' ? 'Bag' : 'Belt') + ' slot ' + r.slot + (r.sub != null ? ', inside ' + r.sub : '');
  }

  function spotOf(r) {
    return { where: r.where, slot: Number(r.slot), sub: r.sub == null ? null : Number(r.sub) };
  }

  function holds(r) {
    if (r.empty) return 'empty';
    return /^\d+$/.test(String(r.code)) ? String(r.code) : 'any';
  }

  function range(n) {
    var out = [];
    for (var i = 0; i < n; i++) out.push(i);
    return out;
  }

  function slotRows(list, count, where) {
    var rows = Array.isArray(list) ? list : [];
    var out = [];
    var n = Number(count) || 0;
    rows.forEach(function (r) { if (r.sub == null && Number(r.slot) + 1 > n) n = Number(r.slot) + 1; });
    for (var i = 0; i < n; i++) {
      var top = null;
      rows.forEach(function (r) { if (Number(r.slot) === i && r.sub == null) top = r; });
      out.push(top ? Object.assign({ where: where }, top) : { where: where, slot: i, sub: null, empty: true });
      if (!top) continue;
      var inner = rows.filter(function (r) { return Number(r.slot) === i && r.sub != null; });
      var subs = Array.isArray(top.subUsable) ? top.subUsable.slice() : range(Number(top.subSlots) || 0);
      inner.forEach(function (r) { if (subs.indexOf(Number(r.sub)) < 0) subs.push(Number(r.sub)); });
      subs.sort(function (a, b) { return a - b; });
      subs.forEach(function (k) {
        var hit = null;
        inner.forEach(function (r) { if (Number(r.sub) === k) hit = r; });
        out.push(hit ? Object.assign({ where: where }, hit) : { where: where, slot: i, sub: k, empty: true, inside: top.name });
      });
    }
    return out;
  }

  function editRow(r) {
    var li = r.empty ? el('li', 'inv inv--empty inv--edit' + (r.sub != null ? ' inv--in' : '')) : item(r, 'inv--edit');
    if (r.empty) {
      li.appendChild(el('span', 'inv__pic'));
      li.appendChild(el('span', 'inv__n', 'Empty'));
      li.appendChild(el('span', 'inv__q', ''));
      li.appendChild(el('span', 'inv__s', 'slot ' + r.slot + (r.sub != null ? ', inside ' + r.sub : '')));
    }
    var b = el('button', 'btn btn--sm', 'Edit');
    b.type = 'button';
    b.setAttribute('aria-label', 'Edit ' + place(r));
    b.addEventListener('click', function () { openEditor(r); });
    li.appendChild(b);
    if (!r.empty) {
      li.draggable = true;
      li.addEventListener('dragstart', function (ev) {
        dragFrom = r;
        try { ev.dataTransfer.setData('text/plain', place(r)); } catch (e) { }
      });
      li.addEventListener('dragend', function () { dragFrom = null; });
    }
    li.addEventListener('dragover', function (ev) {
      if (!dragFrom || dragFrom === r) return;
      ev.preventDefault();
      li.classList.add('inv--over');
    });
    li.addEventListener('dragleave', function () { li.classList.remove('inv--over'); });
    li.addEventListener('drop', function (ev) {
      ev.preventDefault();
      li.classList.remove('inv--over');
      var from = dragFrom;
      dragFrom = null;
      if (!from || from === r) return;
      var text = r.empty ? 'Move ' + (from.name || 'it') + ' from ' + place(from) + ' to ' + place(r) + '?' : 'Swap ' + (from.name || 'it') + ' (' + place(from) + ') with ' + (r.name || 'it') + ' (' + place(r) + ')?';
      if (!window.confirm(text)) return;
      move(from, r, nowMsg);
    });
    return li;
  }

  function editBox(title, rows, slots) {
    var wrap = el('div', 'invbox');
    var h = el('h3', null, title);
    var top = rows.filter(function (r) { return r.sub == null && !r.empty; }).length;
    if (slots != null) h.appendChild(el('span', 'count', top + ' of ' + slots + ' slots used'));
    wrap.appendChild(h);
    if (rows.length === 0) {
      wrap.appendChild(el('p', 'empty', 'No slots.'));
      return wrap;
    }
    var ul = el('ul', 'invlist');
    rows.forEach(function (r) { ul.appendChild(editRow(r)); });
    wrap.appendChild(ul);
    return wrap;
  }

  function drawEdit(into, inv) {
    into.textContent = '';
    var belt = slotRows(inv.belt, inv.beltSlots, 'belt');
    var bag = slotRows(inv.bag, inv.bagSlots, 'bag');
    live = belt.concat(bag);
    into.appendChild(editBox('Belt', belt, inv.beltSlots));
    into.appendChild(editBox('Bag', bag, inv.bagSlots));
  }

  function after(j, node, what) {
    if (gone(j)) return false;
    if (!j.ok) {
      say(node, 'crit', j.error || 'That did not work.');
      return false;
    }
    var r = j.result || {};
    if (r.queued) say(nowMsg, 'warn', player + ' is offline. ' + what + ' waits until they join' + (r.waiting ? ' (' + r.waiting + ' waiting)' : '') + '.');
    else say(nowMsg, r.warning ? 'warn' : 'live', (r.said ? 'Done: ' + r.said : 'Done') + (r.warning ? '. ' + r.warning : '') + (r.before ? '. The backup from just before is ' + r.before : ''));
    loadNow();
    loadBackups();
    return true;
  }

  function move(from, to, node) {
    TP.api('/api/inv/move', { player: player, from: spotOf(from), to: spotOf(to), expectFrom: holds(from), expectTo: holds(to) }).then(function (j) {
      if (after(j, node, 'The move')) closeEditor();
    });
  }

  function resetClear() {
    clearArmed = false;
    if (clearTimer) clearTimeout(clearTimer);
    clearTimer = null;
    clearBtn.textContent = 'Clear this slot';
  }

  function openEditor(r) {
    editing = r;
    chosen = null;
    resetClear();
    editHead.textContent = place(r) + (r.inside ? ' (inside ' + r.inside + ')' : '');
    editNow.textContent = r.empty ? 'Empty' : (r.name || 'Unknown item') + (Number(r.quantity) > 1 ? ' x ' + r.quantity : '');
    editPic.textContent = '';
    if (!r.empty) editPic.appendChild(picture(r).firstChild || document.createTextNode(''));
    editMsg.textContent = '';
    if (r.where === 'bag' && r.sub == null && !r.empty) say(editMsg, 'warn', 'This is the bag itself. Clearing it or putting something else here also removes everything inside it.');
    countBox.value = r.empty ? 1 : Math.max(1, Number(r.quantity) || 1);
    clearBtn.hidden = !!r.empty;
    saveBtn.disabled = true;
    chosenText.textContent = r.empty ? 'No item picked.' : 'Pick an item, or keep ' + (r.name || 'it') + ' and change how many.';
    if (!r.empty && /^\d+$/.test(String(r.code))) {
      chosen = { code: String(r.code), name: r.name };
      saveBtn.disabled = false;
      saveBtn.textContent = 'Save';
    } else {
      saveBtn.textContent = 'Put it in';
    }
    moveTo.textContent = '';
    var none = el('option', null, r.empty ? 'Nothing here to move' : 'Pick a slot');
    none.value = '';
    moveTo.appendChild(none);
    (live || []).forEach(function (o, i) {
      if (o === r || r.empty) return;
      var opt = el('option', null, place(o) + ': ' + (o.empty ? 'empty' : (o.name || 'item') + (Number(o.quantity) > 1 ? ' x ' + o.quantity : '')));
      opt.value = String(i);
      moveTo.appendChild(opt);
    });
    moveTo.disabled = !!r.empty;
    moveBtn.disabled = !!r.empty;
    findBox.value = '';
    results();
    if (typeof dialog.showModal === 'function') dialog.showModal();
    else dialog.setAttribute('open', '');
    findBox.focus();
  }

  function closeEditor() {
    editing = null;
    resetClear();
    if (typeof dialog.close === 'function' && dialog.open) dialog.close();
    else dialog.removeAttribute('open');
  }

  function results() {
    resultsBox.textContent = '';
    var q = squash(findBox.value);
    var g = groupBox.value;
    var shown = 0;
    for (var i = 0; i < items.length && shown < 90; i++) {
      var it = items[i];
      if (g && it.group !== g) continue;
      if (q && it.key.indexOf(q) < 0) continue;
      shown++;
      resultsBox.appendChild(pickButton(it));
    }
    if (!shown) resultsBox.appendChild(el('p', 'note', items.length ? 'No item matches.' : 'The item list did not load.'));
  }

  function pickButton(it) {
    var b = el('button', 'invpick__i');
    b.type = 'button';
    b.setAttribute('role', 'option');
    b.setAttribute('aria-selected', chosen && chosen.code === it.code ? 'true' : 'false');
    var pic = el('span', 'inv__pic');
    if (pictures[it.code]) {
      var img = el('img');
      img.src = '/items/' + it.code;
      img.alt = '';
      img.loading = 'lazy';
      pic.appendChild(img);
    }
    b.appendChild(pic);
    b.appendChild(el('span', null, it.name));
    b.addEventListener('click', function () {
      chosen = { code: it.code, name: it.name };
      Array.prototype.forEach.call(resultsBox.querySelectorAll('.invpick__i'), function (x) { x.setAttribute('aria-selected', 'false'); });
      b.setAttribute('aria-selected', 'true');
      chosenText.textContent = 'Picked: ' + it.name;
      saveBtn.disabled = false;
      saveBtn.textContent = editing && !editing.empty ? 'Replace with ' + it.name : 'Put it in';
    });
    return b;
  }

  function setupEditor() {
    var groups = {};
    items.forEach(function (it) { groups[it.group] = true; });
    groupBox.textContent = '';
    var all = el('option', null, 'Every group');
    all.value = '';
    groupBox.appendChild(all);
    Object.keys(groups).sort().forEach(function (g) {
      var o = el('option', null, g);
      o.value = g;
      groupBox.appendChild(o);
    });
    findBox.addEventListener('input', results);
    groupBox.addEventListener('change', results);
    document.getElementById('close').addEventListener('click', closeEditor);
    dialog.addEventListener('cancel', function () { editing = null; resetClear(); });
    saveBtn.addEventListener('click', function () {
      if (!editing || !chosen) return;
      var n = Math.max(1, Math.min(999, parseInt(countBox.value, 10) || 1));
      saveBtn.disabled = true;
      TP.api('/api/inv/set', { player: player, slot: spotOf(editing), item: chosen.code, count: n, expect: holds(editing) }).then(function (j) {
        saveBtn.disabled = false;
        if (after(j, editMsg, 'The change')) closeEditor();
      });
    });
    clearBtn.addEventListener('click', function () {
      if (!editing || editing.empty) return;
      if (!clearArmed) {
        clearArmed = true;
        clearBtn.textContent = 'Press again to clear';
        clearTimer = setTimeout(resetClear, 5000);
        return;
      }
      resetClear();
      clearBtn.disabled = true;
      TP.api('/api/inv/set', { player: player, slot: spotOf(editing), clear: true, expect: holds(editing) }).then(function (j) {
        clearBtn.disabled = false;
        if (after(j, editMsg, 'Clearing the slot')) closeEditor();
      });
    });
    moveBtn.addEventListener('click', function () {
      if (!editing || !moveTo.value) return;
      var to = (live || [])[Number(moveTo.value)];
      if (!to) return;
      move(editing, to, editMsg);
    });
  }

  function changes(d) {
    change.textContent = '';
    var any = d.added.length + d.removed.length + d.changed.length;
    if (!any) {
      change.appendChild(el('p', 'note', 'Putting this back would change nothing.'));
      return;
    }
    function group(title, list, cls, make) {
      if (!list.length) return;
      var wrap = el('div', 'invbox');
      wrap.appendChild(el('h3', null, title));
      var ul = el('ul', 'invlist');
      list.forEach(function (r) { ul.appendChild(make(r, cls)); });
      wrap.appendChild(ul);
      change.appendChild(wrap);
    }
    var label = function (r) { return r.where === 'bag' ? 'Bag' : 'Belt'; };
    group('Comes back', d.added, 'inv--add', function (r, cls) {
      var li = item(r, cls);
      li.lastChild.textContent = label(r) + ' ' + li.lastChild.textContent;
      return li;
    });
    group('Goes away', d.removed, 'inv--del', function (r, cls) {
      var li = item(r, cls);
      li.lastChild.textContent = label(r) + ' ' + li.lastChild.textContent;
      return li;
    });
    group('Changes', d.changed, 'inv--chg', function (c, cls) {
      var li = item(c.to, cls);
      var from = (c.from.name || 'nothing') + (Number(c.from.quantity) > 1 ? ' x ' + c.from.quantity : '');
      li.children[1].textContent = from + ' becomes ' + (c.to.name || 'nothing');
      li.lastChild.textContent = label(c) + ' ' + li.lastChild.textContent;
      return li;
    });
  }

  function resetRestore() {
    hash = null;
    if (timer) clearTimeout(timer);
    timer = null;
    restoreBtn.textContent = 'Put this back';
  }

  function gone(j) {
    if (j && j.off) {
      say(state, 'crit', j.why || 'The inventory tools are off on the game server.');
      tools.hidden = true;
      return true;
    }
    return false;
  }

  function loadBackups() {
    backMsg.textContent = '';
    return TP.api('/api/inv/backups?player=' + encodeURIComponent(player)).then(function (j) {
      if (gone(j)) return;
      backBody.textContent = '';
      if (!j.ok) { say(backMsg, 'crit', j.error || 'Could not list the backups.'); return; }
      if (j.backups.length === 0) { say(backMsg, 'cold', 'No backups of ' + player + ' yet.'); return; }
      say(backMsg, 'live', j.backups.length + (j.backups.length === 1 ? ' backup, newest first' : ' backups, newest first'));
      j.backups.forEach(function (b) {
        var tr = el('tr');
        tr.appendChild(el('td', 'nowrap', when(b.at)));
        tr.appendChild(el('td', null, b.reason || ''));
        tr.appendChild(el('td', 'r', size(b.bytes)));
        var td = el('td', 'nowrap');
        var look = el('button', 'btn btn--sm', 'Look');
        look.type = 'button';
        look.addEventListener('click', function () { openBackup(b.file); });
        td.appendChild(look);
        tr.appendChild(td);
        backBody.appendChild(tr);
      });
    });
  }

  function loadNow() {
    nowMsg.textContent = '';
    return TP.api('/api/inv/read?player=' + encodeURIComponent(player)).then(function (j) {
      if (gone(j)) return;
      nowBox.textContent = '';
      if (!j.ok) { say(nowMsg, 'crit', j.error || 'Could not read the inventory.'); return; }
      var inv = j.inv;
      nowHead.textContent = inv.username || player;
      var waiting = Number(inv.waiting) > 0 ? ' ' + inv.waiting + ' slot change(s) wait for them to join.' : '';
      if (!inv.offline) say(nowMsg, 'live', 'Online now' + (inv.spawned === false ? ', not in the world yet' : '') + '.' + waiting);
      else if (inv.cached) say(nowMsg, 'warn', 'Offline. This is the newest backup: ' + inv.file + '.' + waiting);
      else say(nowMsg, 'cold', 'Offline, and no backup is known.' + waiting);
      document.getElementById('unqueueNow').hidden = !waiting;
      var editable = admin && inv.spawned !== false && (!inv.offline || inv.cached);
      document.getElementById('editHint').hidden = !editable;
      if (editable) drawEdit(nowBox, inv);
      else if (!inv.offline || inv.cached) draw(nowBox, inv);
    });
  }

  function open(name) {
    player = name;
    picked = null;
    resetRestore();
    nowSec.hidden = false;
    backSec.hidden = false;
    thenSec.hidden = true;
    unqueueBtn.hidden = true;
    Array.prototype.forEach.call(online.querySelectorAll('.tab'), function (b) {
      b.setAttribute('aria-pressed', b.dataset.name === name ? 'true' : 'false');
    });
    return Promise.all([loadNow(), loadBackups()]);
  }

  function openBackup(file) {
    picked = file;
    resetRestore();
    thenSec.hidden = false;
    thenHead.textContent = file;
    thenMsg.textContent = '';
    change.textContent = '';
    thenBox.textContent = '';
    var q = '?player=' + encodeURIComponent(player) + '&file=' + encodeURIComponent(file);
    Promise.all([TP.api('/api/inv/show' + q), TP.api('/api/inv/diff' + q)]).then(function (all) {
      if (gone(all[0]) || gone(all[1])) return;
      if (!all[0].ok) { say(thenMsg, 'crit', all[0].error || 'Could not open the backup.'); return; }
      draw(thenBox, all[0].inv);
      if (all[1].ok) changes(all[1].diff);
      thenSec.scrollIntoView({ behavior: 'smooth', block: 'start' });
    });
  }

  function loadPlayers() {
    return TP.api('/api/players').then(function (j) {
      online.textContent = '';
      if (!j.ok) { online.appendChild(el('span', 'tnone problem', j.error || 'Could not list players.')); return; }
      if (j.players.length === 0) online.appendChild(el('span', 'tnone', 'Nobody is online. Type a name below.'));
      j.players.forEach(function (p) {
        var b = el('button', 'tab', p.name);
        b.type = 'button';
        b.dataset.name = p.name;
        b.setAttribute('aria-pressed', p.name === player ? 'true' : 'false');
        b.addEventListener('click', function () { open(p.name); });
        online.appendChild(b);
      });
    });
  }

  function loadPictures() {
    return Promise.all([
      fetch('/itemCodes.json', { credentials: 'same-origin' }).then(function (r) { return r.json(); }).catch(function () { return {}; }),
      TP.api('/api/inv/pictures'),
    ]).then(function (all) {
      (all[1].codes || []).forEach(function (c) { pictures[String(c)] = true; });
      var seen = {};
      Object.keys(all[0] || {}).forEach(function (group) {
        var names = all[0][group] || {};
        Object.keys(names).forEach(function (n) {
          byName[squash(n)] = String(names[n]);
          var code = String(names[n]);
          if (!/^\d+$/.test(code) || seen[code]) return;
          seen[code] = true;
          items.push({ name: n, code: code, group: group, key: squash(n) });
        });
      });
      items.sort(function (a, b) { return a.name.localeCompare(b.name); });
      if (admin) setupEditor();
    });
  }

  function setup() {
    admin = me.role === 'admin' || me.role === 'owner';
    document.getElementById('unqueueNow').addEventListener('click', function () {
      var btn = this;
      btn.disabled = true;
      TP.api('/api/inv/unqueue', { player: player }).then(function (j) {
        btn.disabled = false;
        if (gone(j)) return;
        if (!j.ok) { say(nowMsg, 'crit', j.error || 'Could not call them off.'); return; }
        btn.hidden = true;
        say(nowMsg, 'live', 'Called off: ' + (j.edits || 0) + ' slot change(s)' + (j.removed ? ' and the queued restore' : '') + '.');
      });
    });
    restoreBtn.hidden = !admin;
    document.getElementById('pick').addEventListener('submit', function (ev) {
      ev.preventDefault();
      var n = nameBox.value.trim();
      if (n) open(n);
    });
    document.getElementById('reload').addEventListener('click', function () { if (player) open(player); });
    document.getElementById('backup').addEventListener('click', function () {
      if (!player) return;
      var btn = this;
      btn.disabled = true;
      TP.api('/api/inv/backup', { player: player }).then(function (j) {
        btn.disabled = false;
        if (gone(j)) return;
        if (!j.ok) { say(nowMsg, 'crit', j.error || 'The backup failed.'); return; }
        say(nowMsg, 'live', j.same ? 'Nothing changed since the last backup: ' + j.file : 'Backed up as ' + j.file);
        loadBackups();
      });
    });
    restoreBtn.addEventListener('click', function () {
      if (!player || !picked) return;
      var body = { player: player, file: picked };
      if (hash) body.hash = hash;
      restoreBtn.disabled = true;
      TP.api('/api/inv/restore', body).then(function (j) {
        restoreBtn.disabled = false;
        if (gone(j)) return;
        if (j.ok && j.preview) {
          hash = j.hash;
          restoreBtn.textContent = 'Confirm';
          changes(j.diff);
          say(thenMsg, 'warn', j.text);
          timer = setTimeout(resetRestore, 110000);
          return;
        }
        resetRestore();
        if (!j.ok) { say(thenMsg, 'crit', j.error || 'Putting it back failed.'); return; }
        var r = j.result || {};
        if (r.queued) {
          say(thenMsg, 'warn', player + ' is offline. It happens when they next join.');
          unqueueBtn.hidden = false;
          return;
        }
        var failed = Array.isArray(r.failed) ? r.failed : [];
        var text = 'Done: ' + (r.put != null ? r.put : '?') + ' put back' + (failed.length ? ', ' + failed.length + ' failed (' + failed.map(function (f) { return f && f.name ? f.name : String(f); }).join(', ') + ')' : '') + (r.before ? '. What they had before is kept as ' + r.before : '');
        say(thenMsg, failed.length ? 'warn' : 'live', text);
        loadNow();
        loadBackups();
      });
    });
    unqueueBtn.addEventListener('click', function () {
      unqueueBtn.disabled = true;
      TP.api('/api/inv/unqueue', { player: player }).then(function (j) {
        unqueueBtn.disabled = false;
        if (gone(j)) return;
        if (!j.ok) { say(thenMsg, 'crit', j.error || 'Could not call it off.'); return; }
        unqueueBtn.hidden = true;
        var what = [];
        if (j.removed) what.push('the queued restore');
        if (j.edits) what.push(j.edits + ' slot change(s)');
        say(thenSec.hidden ? nowMsg : thenMsg, 'live', what.length ? 'Called off: ' + what.join(' and ') + '.' : 'Nothing was waiting.');
      });
    });
  }

  TP.start('/inventory').then(function (m) {
    if (!m) return;
    me = m;
    TP.api('/api/inv/status').then(function (s) {
      if (gone(s)) return;
      if (!s.ok) { say(state, 'crit', s.error || 'Could not ask the game server.'); return; }
      say(state, 'live', 'Backups on: ' + s.backups + ' backups of ' + s.players + ' players, ' + size(s.bytes) + (s.queued ? ', ' + s.queued + ' restores waiting for players to join' : ''));
      tools.hidden = false;
      setup();
      loadPictures();
      loadPlayers().then(function () {
        var asked = new URLSearchParams(location.search).get('player');
        if (asked && /^[A-Za-z0-9_ .-]{1,40}$/.test(asked)) open(asked);
      });
    });
  });
})();
