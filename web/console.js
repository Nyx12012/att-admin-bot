(function () {
  'use strict';
  var form = document.getElementById('form');
  var line = document.getElementById('line');
  var out = document.getElementById('out');
  var run = document.getElementById('run');
  var history = [];
  var at = -1;

  try { history = JSON.parse(TP.store('history') || '[]'); } catch (e) { history = []; }
  if (!Array.isArray(history)) history = [];

  function print(text) {
    out.textContent = text + (out.textContent ? '\n\n' + out.textContent : '');
  }

  function shape(j) {
    if (!j.ok) return 'error: ' + (j.error || 'no answer');
    if (j.json != null) return JSON.stringify(j.json, null, 1);
    return j.text || 'Success';
  }

  TP.start('/console').then(function (me) {
    if (!me) return;
    if (!me.console) {
      print('The console is for the server owner.');
      run.disabled = true;
      return;
    }
    form.addEventListener('submit', function (ev) {
      ev.preventDefault();
      var text = line.value.trim();
      if (!text) return;
      history = history.filter(function (h) { return h !== text; });
      history.unshift(text);
      history = history.slice(0, 50);
      TP.store('history', JSON.stringify(history));
      at = -1;
      run.disabled = true;
      TP.api('/api/console', { line: text }).then(function (j) {
        run.disabled = false;
        print('> ' + text + (j.ms != null ? '   (' + j.ms + ' ms)' : '') + '\n' + shape(j));
        line.value = '';
        line.focus();
      });
    });
    line.addEventListener('keydown', function (ev) {
      if (ev.key === 'ArrowUp' && at < history.length - 1) { at++; line.value = history[at]; ev.preventDefault(); }
      else if (ev.key === 'ArrowDown') { at = Math.max(-1, at - 1); line.value = at < 0 ? '' : history[at]; ev.preventDefault(); }
    });
    document.getElementById('clear').addEventListener('click', function () { out.textContent = ''; });
    line.focus();
  });
})();
