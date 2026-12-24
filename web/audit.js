(function () {
  'use strict';
  var el = TP.el;
  var body = document.querySelector('#log tbody');
  var msg = document.getElementById('msg');

  function load() {
    msg.textContent = '';
    TP.api('/api/audit?n=200').then(function (j) {
      if (!j.ok) { msg.textContent = j.error || 'Could not read the audit log.'; return; }
      body.textContent = '';
      j.lines.forEach(function (a) {
        var tr = el('tr');
        tr.appendChild(el('td', 'nowrap', (a.t || '').replace('T', ' ').replace('Z', '')));
        tr.appendChild(el('td', null, a.who));
        var act = el('td');
        act.appendChild(el('span', null, a.action));
        if (a.line) {
          act.appendChild(document.createElement('br'));
          act.appendChild(el('code', 'raw', a.line));
        }
        tr.appendChild(act);
        tr.appendChild(el('td', null, a.target));
        var res = el('td');
        var pill = el('span', 'pill', a.ok ? 'ok' : 'refused or failed');
        pill.setAttribute('data-s', a.ok ? 'live' : 'crit');
        res.appendChild(pill);
        if (a.result) res.appendChild(el('span', 'muted', ' ' + a.result));
        tr.appendChild(res);
        body.appendChild(tr);
      });
      msg.textContent = j.lines.length + ' lines';
    });
  }

  TP.start('/audit').then(function (me) {
    if (!me) return;
    if (!me.console) { msg.textContent = 'The audit log is for the server owner.'; return; }
    document.getElementById('reload').addEventListener('click', load);
    load();
  });
})();
