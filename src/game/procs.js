const fs = require('fs');
const path = require('path');
const { execFile } = require('child_process');

const MARK = '/start_server';

const FIND = [
  '$ErrorActionPreference = "Stop"',
  '$exe = $env:ATT_FIND_EXE',
  '$rows = @(Get-CimInstance Win32_Process -Filter "CommandLine LIKE \'%/start[_]server%\'" | Where-Object { $_.ExecutablePath -and [string]::Equals($_.ExecutablePath, $exe, [StringComparison]::OrdinalIgnoreCase) } | ForEach-Object { [pscustomobject]@{ pid = [int]$_.ProcessId; created = $_.CreationDate.ToUniversalTime().ToString("o") } })',
  'ConvertTo-Json -Compress -InputObject $rows',
].join('\n');

function powershell(script, env, timeout = 30000) {
  return new Promise((resolve, reject) => {
    const encoded = Buffer.from(script, 'utf16le').toString('base64');
    execFile('powershell.exe', ['-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-EncodedCommand', encoded], { env: { ...process.env, ...env }, windowsHide: true, timeout, maxBuffer: 1024 * 1024 }, (err, stdout, stderr) => {
      if (err) return reject(new Error(String(stderr || err.message).trim().split(/\r?\n/)[0] || 'powershell failed'));
      return resolve(String(stdout).trim());
    });
  });
}

async function findWindows(exe) {
  const out = await powershell(FIND, { ATT_FIND_EXE: path.win32.resolve(exe) });
  if (!out) return [];
  const parsed = JSON.parse(out);
  const rows = Array.isArray(parsed) ? parsed : [parsed];
  return rows.filter((r) => r && Number.isInteger(r.pid)).map((r) => ({ pid: r.pid, startedAt: Date.parse(r.created) || null }));
}

function findProc(exe) {
  const base = path.basename(String(exe).replace(/\\/g, '/')).toLowerCase();
  const rows = [];
  let dirs = [];
  try {
    dirs = fs.readdirSync('/proc').filter((d) => /^\d+$/.test(d));
  } catch {
    return rows;
  }
  for (const d of dirs) {
    let args;
    try {
      args = fs.readFileSync(`/proc/${d}/cmdline`, 'utf8').split('\0');
    } catch {
      continue;
    }
    if (!args.includes(MARK)) continue;
    if (!args.some((a) => path.basename(a.replace(/\\/g, '/')).toLowerCase() === base)) continue;
    let startedAt = null;
    try {
      startedAt = fs.statSync(`/proc/${d}`).mtimeMs;
    } catch {}
    rows.push({ pid: Number(d), startedAt });
  }
  return rows;
}

async function find(exe, platform = process.platform) {
  if (!exe) return [];
  const rows = platform === 'win32' ? await findWindows(exe) : findProc(exe);
  return rows.filter((r) => r.pid !== process.pid).sort((a, b) => (a.startedAt || 0) - (b.startedAt || 0));
}

function alive(pid) {
  try {
    process.kill(pid, 0);
    return true;
  } catch (e) {
    return e.code === 'EPERM';
  }
}

function kill(pid, platform = process.platform) {
  return new Promise((resolve) => {
    if (platform !== 'win32') {
      try {
        process.kill(pid, 'SIGKILL');
        resolve(true);
      } catch {
        resolve(false);
      }
      return;
    }
    execFile('taskkill.exe', ['/PID', String(Number(pid)), '/T', '/F'], { windowsHide: true, timeout: 30000 }, (err) => resolve(!err));
  });
}

module.exports = { find, alive, kill, MARK };
