// Spike 8.1 (epic-osk): does a topmost WS_EX_NOACTIVATE OSK overlay work over Edge in --kiosk, and which panel technique
// (WPF or WebView2) to use. Not product code. Starts its own Edge with the AD-1 flags and --kiosk on CDP port 9224, a local
// page with an input field, and the prototype `osk-overlay-probe.exe` once per technique and scenario, and measures:
//   M1 visibility  WindowFromPoint of 5 points inside the overlay has GA_ROOT = overlay; screenshot.
//   M2 focus       foreground root = Edge, document.hasFocus(), activeElement === field, overlay activation counters = 0.
//   M3 insertText  Input.insertText with the overlay visible ends the field value with the letter and sets ?q= (<= 3 s).
//   M4 pointer     5 SendInput moves and 3 clicks on keys: the panel logs hover and clicks, M2 unchanged, then M3 again.
//   M5 DPI         GetWindowRect corners = hook pt = GetCursorPos (+-1 px); ClipCursor(rect) keeps cursor and pt inside.
//   M6 Home        (a) hide, stand-in shell, minimize and restore Edge, show again -> M1, M2; (b) the same with the overlay
//                  visible all the time -> M1.
// Scenarios: local (127.0.0.1 page) and Netflix (/search?q=a on a copy of profiles\netflix, only focus and insertText of b, c;
// no playback, no profile choice, no settings). Profile gate, login or no field -> Netflix notApplicable with the reason.
// Results: probes/osk-overlay-results-{local,netflix}.json, local screenshots in probes/osk-overlay-shots/, Netflix screenshots
// and logs outside the repo in %LOCALAPPDATA%\MediaStation\logs\osk-overlay-probe-<stamp>\.
// Refuses (exit 2) when MediaStation runs, port 9224 answers CDP, profiles\netflix is in use or foreground.lock is held.
// Exit codes: 0 = every step measured, 1 = a step threw, 2 = could not start. No Runtime.enable, never touches port 9222.
//   dotnet build tools/osk-overlay-probe/osk-overlay-probe.csproj -c Release
//   node tools/osk-overlay-probe/run.mjs [--skip-netflix]
import { spawn, spawnSync } from 'node:child_process';
import { closeSync, existsSync, mkdirSync, mkdtempSync, openSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { createServer } from 'node:http';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { createInterface } from 'node:readline';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = resolve(HERE, '..', '..');
const EXE = join(HERE, 'bin', 'Release', 'net10.0-windows', 'osk-overlay-probe.exe');
const PROBES = join(ROOT, '_bmad-output', 'initiative-mediastation-mvp', 'architecture-mediastation', 'probes');
const SHOTS = join(PROBES, 'osk-overlay-shots');
const FONT = join(ROOT, 'web', 'node_modules', '@fontsource-variable', 'roboto-flex', 'files', 'roboto-flex-latin-standard-normal.woff2');
const EDGE = 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const CDP_PORT = 9224;
const NETFLIX = 'https://www.netflix.com';
const SKIP_NETFLIX = process.argv.includes('--skip-netflix');
const TECHNIQUES = ['wpf', 'webview2'];
const WARM_SHOWS = 5;
const FIELD_WAIT_MS = 30_000;
const INSERT_WAIT_MS = 3000;
const CDP_REPLY_MS = 20_000;
const PARK = { x: 0, y: 0 };
const dataRoot = join(process.env.LOCALAPPDATA, 'MediaStation');
const sourceProfile = join(dataRoot, 'profiles', 'netflix');
const lockPath = join(dataRoot, 'pause-measure', 'foreground.lock');
// The same directories as `$ExcludedProfileDirs` in `tools/pause-measure.ps1`.
const EXCLUDED_DIRS = ['Cache', 'Code Cache', 'GPUCache', 'CacheStorage', 'DawnCache', 'DawnGraphiteCache', 'DawnWebGPUCache', 'GraphiteDawnCache', 'ShaderCache', 'GrShaderCache', 'GPUPersistentCache', 'component_crx_cache', 'extensions_crx_cache'];
const SELECT = {
  local: '#q',
  netflix: 'input[data-uia="navigation+actions+search+input"]',
  gate: '[data-uia="profile-gate-screen"], [data-uia="profile-selector"]',
  login: 'input[data-uia="field-userLoginId"]',
};
const sleep = (ms) => new Promise((done) => setTimeout(done, ms));
const log = (text) => process.stderr.write(`${new Date().toISOString()} ${text}\n`);
const median = (values) => {
  const sorted = [...values].sort((a, b) => a - b);
  return sorted.length ? sorted[Math.floor(sorted.length / 2)] : null;
};

/** Messages without addresses or account data: errors can carry the page URL. */
const scrub = (text) => String(text).replace(/https?:\/\/\S+/g, '<url>').replace(/\S+@\S+/g, '<email>');

class NotApplicable extends Error {}

// ── CDP (no Runtime.enable, AD-1) ───────────────────────────────────────────

class Cdp {
  static open(url) {
    return new Promise((done, fail) => {
      const ws = new WebSocket(url);
      const cdp = new Cdp(ws);
      ws.addEventListener('open', () => done(cdp));
      ws.addEventListener('error', () => fail(new Error('ws error')));
    });
  }

  constructor(ws) {
    this.ws = ws;
    this.nextId = 0;
    this.pending = new Map();
    ws.addEventListener('message', (event) => {
      const message = JSON.parse(event.data);
      if (message.id && this.pending.has(message.id)) {
        const { done, fail, timer } = this.pending.get(message.id);
        clearTimeout(timer);
        this.pending.delete(message.id);
        if (message.error) fail(new Error(message.error.message));
        else done(message.result);
      }
    });
    ws.addEventListener('close', () => {
      for (const { fail, timer } of this.pending.values()) {
        clearTimeout(timer);
        fail(new Error('cdp closed'));
      }
      this.pending.clear();
    });
  }

  /** A reply that does not come within `ms` fails the call, so a page that hangs cannot stall the run (DW-225). */
  send(method, params = {}, ms = CDP_REPLY_MS) {
    if (method === 'Runtime.enable') throw new Error('AD-1');
    const id = ++this.nextId;
    return new Promise((done, fail) => {
      const timer = setTimeout(() => {
        if (this.pending.delete(id)) fail(new Error(`cdp reply timeout: ${method}`));
      }, ms);
      this.pending.set(id, { done, fail, timer });
      try {
        this.ws.send(JSON.stringify({ id, method, params }));
      } catch (error) {
        // A socket that is closing throws here: drop the entry and its timer, or the timer keeps the process alive.
        clearTimeout(timer);
        this.pending.delete(id);
        fail(error);
      }
    });
  }

  async evaluate(expression) {
    const reply = await this.send('Runtime.evaluate', { expression, returnByValue: true });
    if (reply.exceptionDetails) throw new Error('page evaluate failed');
    return reply.result.value;
  }

  close() {
    this.ws.close();
  }
}

async function read(cdp, expression) {
  try {
    return await cdp.evaluate(expression);
  } catch {
    return null;
  }
}

async function waitFor(cdp, expression, ms) {
  const until = Date.now() + ms;
  while (Date.now() < until) {
    const value = await read(cdp, expression);
    if (value) return value;
    await sleep(250);
  }
  return null;
}

// ── Prototype process ───────────────────────────────────────────────────────

class Overlay {
  static async start(technique, dataDir, logDir) {
    const args = ['--technique', technique, '--data', dataDir];
    if (existsSync(FONT)) args.push('--font', FONT);
    const child = spawn(EXE, args, { stdio: ['pipe', 'pipe', 'pipe'], windowsHide: true });
    const overlay = new Overlay(child, join(logDir, `prototype-${technique}-${Date.now()}.jsonl`));
    let ready;
    try {
      ready = await overlay.next(60_000);
    } catch (error) {
      overlay.kill();
      throw error;
    }
    if (ready.event !== 'ready') {
      overlay.kill();
      throw new Error(`prototype did not start: ${ready.error ?? JSON.stringify(ready)}`);
    }
    overlay.ready = ready;
    return overlay;
  }

  constructor(child, logFile) {
    this.child = child;
    this.logFile = logFile;
    this.lines = [];
    this.waiters = [];
    this.exited = false;
    this.exitCode = null;
    createInterface({ input: child.stdout }).on('line', (line) => {
      writeFileSync(this.logFile, `${line}\n`, { flag: 'a' });
      let message;
      try {
        message = JSON.parse(line);
      } catch {
        return;
      }
      const waiter = this.waiters.shift();
      if (waiter) waiter(message);
      else this.lines.push(message);
    });
    child.stderr.on('data', (data) => writeFileSync(this.logFile, `stderr: ${data}`, { flag: 'a' }));
    // A write to a prototype that is gone raises EPIPE here; the exit reply of the next `send` carries the failure (DW-225).
    child.stdin.on('error', (error) => writeFileSync(this.logFile, `stdin: ${error.message}\n`, { flag: 'a' }));
    child.on('exit', (code) => {
      this.exited = true;
      this.exitCode = code;
      for (const waiter of this.waiters.splice(0)) waiter({ ok: false, error: `prototype exited with ${code}` });
    });
  }

  next(ms) {
    if (this.lines.length) return Promise.resolve(this.lines.shift());
    if (this.exited) return Promise.resolve({ ok: false, error: `prototype exited with ${this.exitCode}` });
    return new Promise((done, fail) => {
      const timer = setTimeout(() => {
        this.waiters.splice(this.waiters.indexOf(waiter), 1);
        fail(new Error('prototype reply timeout'));
      }, ms);
      const waiter = (message) => {
        clearTimeout(timer);
        done(message);
      };
      this.waiters.push(waiter);
    });
  }

  /** The prototype process and its children, killed. */
  kill() {
    if (!this.exited) spawnSync('taskkill', ['/PID', String(this.child.pid), '/T', '/F'], { stdio: 'ignore' });
  }

  async send(cmd, args = {}, ms = 20_000) {
    this.child.stdin.write(`${JSON.stringify({ cmd, ...args })}\n`);
    const until = Date.now() + ms;
    for (;;) {
      const reply = await this.next(Math.max(1, until - Date.now()));
      // A reply of another command is one that came late after a timeout: it must not pass for the answer to this one (DW-225).
      if (typeof reply.cmd === 'string' && reply.cmd !== '?' && reply.cmd !== cmd) {
        log(`skipped a late reply of ${reply.cmd} while waiting for ${cmd}`);
        continue;
      }
      if (!reply.ok) throw new Error(`${cmd}: ${reply.error}`);
      return reply;
    }
  }

  async quit() {
    if (this.exited) return this.exitCode;
    try {
      await this.send('quit', {}, 10_000);
    } catch {
      // Killed below.
    }
    for (let i = 0; i < 50 && !this.exited; i++) await sleep(100);
    if (!this.exited) {
      this.kill();
      await sleep(500);
    }
    return this.exitCode;
  }
}

// ── Entry conditions and environment ────────────────────────────────────────

function powershell(script) {
  const encoded = Buffer.from(script, 'utf16le').toString('base64');
  return spawnSync('powershell.exe', ['-NoProfile', '-NonInteractive', '-EncodedCommand', encoded], { encoding: 'utf8', windowsHide: true });
}

const psLiteral = (text) => `'${text.replaceAll("'", "''")}'`;

function profileProcessIds(dir) {
  const result = powershell(`
    $dir = ${psLiteral(dir)}
    Get-CimInstance Win32_Process -Filter "Name='msedge.exe' OR Name='chrome.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.Replace('"', '') -like "*--user-data-dir=$dir*" } | ForEach-Object { $_.ProcessId }
  `);
  if (result.status !== 0) return null;
  return result.stdout.split(/\r?\n/).map((line) => line.trim()).filter(Boolean);
}

/** Rule of `BrowserPreflight.IsProfileInUse`: Chromium keeps `lockfile` open for the whole life of the profile. */
function profileHeld(dir) {
  const lockfile = join(dir, 'lockfile');
  if (existsSync(lockfile)) {
    try {
      closeSync(openSync(lockfile, 'r+'));
    } catch (error) {
      if (['EBUSY', 'EPERM', 'EACCES'].includes(error.code)) return true;
    }
  }
  const ids = profileProcessIds(dir);
  return ids === null || ids.length > 0;
}

/** Free when the file is gone or names a dead `pid` (AGENTS.md); an unreadable file is a write in progress. */
function lockHolder() {
  if (!existsSync(lockPath)) return null;
  let record = null;
  try {
    record = JSON.parse(readFileSync(lockPath, 'utf8').replace(/^\uFEFF/, ''));
  } catch {
    return 'unreadable';
  }
  if (!record?.pid) return 'unreadable';
  try {
    process.kill(record.pid, 0);
    return String(record.pid);
  } catch (error) {
    return error.code === 'EPERM' ? String(record.pid) : null;
  }
}

function refuse(reason) {
  console.log(JSON.stringify({ refused: true, notApplicable: reason }, null, 2));
  process.exit(2);
}

function copyProfile(destination) {
  const args = [sourceProfile, destination, '/E', '/XJ', '/R:1', '/W:1', '/NFL', '/NDL', '/NJH', '/NJS', '/NP', '/XD', ...EXCLUDED_DIRS, '/XF', 'lockfile', 'SingletonLock', 'SingletonCookie', 'SingletonSocket'];
  const copy = spawnSync('robocopy', args, { stdio: 'ignore', windowsHide: true });
  if (copy.status === null || copy.status >= 8) throw new Error(`robocopy exit code ${copy.status}`);
}

function machine() {
  const result = powershell('$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model');
  const [computer, board, model] = result.stdout.split(/\r?\n/).map((line) => line.trim());
  return { computer, board, model };
}

async function pageTarget() {
  const list = await (await fetch(`http://127.0.0.1:${CDP_PORT}/json/list`)).json();
  const pages = list.filter((target) => target.type === 'page' && !target.url.startsWith('devtools://'));
  return pages.find((target) => target.url === 'about:blank') ?? pages[0];
}

// ── Measurements ────────────────────────────────────────────────────────────

const focusExpression = (field) =>
  `JSON.stringify({hasFocus:document.hasFocus(),field:!!document.querySelector(${JSON.stringify(field)}),fieldFocused:!!document.querySelector(${JSON.stringify(field)})&&document.activeElement===document.querySelector(${JSON.stringify(field)}),visibility:document.visibilityState})`;
const insertExpression = (field, letter) =>
  `JSON.stringify({endsWith:((document.querySelector(${JSON.stringify(field)})||{}).value||'').endsWith(${JSON.stringify(letter)}),path:location.pathname,q:new URLSearchParams(location.search).get('q')})`;
const activations = (state) => state.activation.activated + state.activation.ncActivated + state.activation.setFocus;
const near = (a, b) => Math.abs(a.x - b.x) <= 1 && Math.abs(a.y - b.y) <= 1;
const inside = (p, r) => p.x >= r.left && p.x < r.right && p.y >= r.top && p.y < r.bottom;
const keyCenter = (state, key) => {
  const k = state.keys.find((entry) => entry.key === key);
  if (!k) throw new Error(`key ${key} not reported`);
  return { x: k.x + Math.floor(k.width / 2), y: k.y + Math.floor(k.height / 2) };
};

/** M2 snapshot. */
async function focusSnapshot(ctx, label) {
  const state = await ctx.overlay.send('state');
  const page = JSON.parse(await ctx.cdp.evaluate(focusExpression(ctx.field)));
  const snapshot = {
    label,
    foregroundIsEdge: state.foreground.root === ctx.edgeHwnd,
    foregroundClass: state.foreground.class,
    hasFocus: page.hasFocus,
    fieldFocused: page.fieldFocused,
    visibility: page.visibility,
    overlayActivations: activations(state),
    activation: state.activation,
  };
  snapshot.pass = snapshot.foregroundIsEdge && snapshot.hasFocus && snapshot.fieldFocused && snapshot.overlayActivations === 0;
  ctx.m2.push(snapshot);
  return snapshot;
}

/** M1 from one `state`. */
async function visibility(ctx, label, shotName) {
  const state = await ctx.overlay.send('state');
  const result = {
    label,
    visible: state.overlay.visible && state.overlay.win32Visible,
    points: state.points.map((p) => ({ name: p.name, rootIsOverlay: p.rootIsOverlay, class: p.class })),
    rect: state.overlay.rect,
    exStyle: state.overlay.exStyle,
  };
  result.pass = result.visible && state.points.every((p) => p.rootIsOverlay);
  if (shotName) {
    const path = ctx.scenario === 'local' ? join(SHOTS, `${shotName}.png`) : join(ctx.outDir, `${shotName}.png`);
    await ctx.overlay.send('shot', { path });
    result.shot = ctx.scenario === 'local' ? `probes/osk-overlay-shots/${shotName}.png` : 'outside repo (Netflix)';
  }
  return { result, state };
}

/** M3: insertText of one letter with the overlay visible. */
async function insert(ctx, letter) {
  const before = JSON.parse(await ctx.cdp.evaluate(insertExpression(ctx.field, letter)));
  const expected = (before.q ?? '') + letter;
  await ctx.cdp.send('Input.insertText', { text: letter });
  const started = Date.now();
  let after = null;
  while (Date.now() - started < INSERT_WAIT_MS) {
    after = JSON.parse(await ctx.cdp.evaluate(insertExpression(ctx.field, letter)));
    if (after.endsWith && after.q === expected) break;
    await sleep(100);
  }
  const ms = Date.now() - started;
  const path = after.path === '/search' || ctx.scenario === 'local' ? after.path : '<other>';
  const visible = (await ctx.overlay.send('state')).overlay.visible;
  return { letter, overlayVisible: visible, valueEndsWithLetter: after.endsWith, path, q: after.q, expectedQ: expected, ms, pass: visible && after.endsWith && after.q === expected };
}

/** Moves or clicks only where the overlay is under the point, so no input reaches the page (Netflix). */
async function pointer(ctx, cmd, point) {
  const hit = await ctx.overlay.send('hit', point);
  if (!hit.isOverlay) return { skipped: true, reason: 'overlay is not under the point' };
  return ctx.overlay.send(cmd, point);
}

async function m4(ctx) {
  const state = await ctx.overlay.send('state');
  const before = state.panel;
  const moves = [];
  for (const key of ['q', 't', 'g', 'b', 'p']) {
    const reply = await pointer(ctx, 'move', keyCenter(state, key));
    moves.push({ key, skipped: !!reply.skipped });
  }
  const clicks = [];
  for (const key of ['q', 'g', 'm']) {
    const reply = await pointer(ctx, 'click', keyCenter(state, key));
    clicks.push({ key, skipped: !!reply.skipped });
  }
  await sleep(300);
  const after = (await ctx.overlay.send('state')).panel;
  const logged = after.clicks.slice(before.clicks.length);
  const m2 = await focusSnapshot(ctx, 'after-pointer');
  const m3 = await insert(ctx, 'c');
  const result = {
    moves,
    clicks,
    hoverDelta: after.hover - before.hover,
    clickDelta: after.click - before.click,
    clickedKeys: logged,
    m2AfterPointer: m2.pass,
    m3Again: m3,
  };
  result.pass = result.hoverDelta >= 5 && logged.join('') === 'qgm' && m2.pass && m3.pass;
  return result;
}

async function m5(ctx) {
  const state = await ctx.overlay.send('state');
  const rect = state.overlay.rect;
  const corners = [];
  const outside = [];
  const screen = state.screen;
  let clip;
  let afterClip;
  let unclip = null;
  let unclipError = null;
  try {
    for (const target of [{ x: rect.left, y: rect.top }, { x: rect.right - 1, y: rect.bottom - 1 }]) {
      const reply = await ctx.overlay.send('move', target);
      corners.push({ target, cursor: reply.cursor, hook: { x: reply.hook.x, y: reply.hook.y }, injected: reply.hook.injected, pass: near(reply.cursor, target) && near(reply.hook, target) });
    }
    clip = await ctx.overlay.send('clip');
    for (const target of [{ x: Math.max(0, rect.left - 100), y: Math.max(0, rect.top - 100) }, { x: Math.min(screen.width - 1, rect.right + 100), y: Math.min(screen.height - 1, rect.bottom + 50) }, { x: Math.floor(screen.width / 2), y: 10 }]) {
      const reply = await ctx.overlay.send('move', target);
      outside.push({ target, cursor: reply.cursor, hook: { x: reply.hook.x, y: reply.hook.y }, cursorInside: inside(reply.cursor, rect), hookInside: inside(reply.hook, rect) });
    }
    afterClip = await ctx.overlay.send('state');
  } finally {
    // The clip is lifted also when a step above threw (DW-225); the error of the step stays the step's error.
    try {
      unclip = await ctx.overlay.send('unclip');
    } catch (error) {
      unclipError = error;
    }
    try {
      await ctx.overlay.send('move', PARK);
    } catch {
      // The prototype may be gone; cleanup unclips again.
    }
  }
  if (!unclip) throw unclipError ?? new Error('unclip did not report');
  const clipEqualsRect = ['left', 'top', 'right', 'bottom'].every((side) => clip.clip[side] === rect[side]);
  const unclipped = unclip.clip.left <= 0 && unclip.clip.top <= 0 && unclip.clip.right >= screen.width && unclip.clip.bottom >= screen.height;
  const result = {
    dpi: state.dpi,
    screen,
    rect,
    corners,
    clip: clip.clip,
    clipEqualsRect,
    clipHeldAfterMoves: ['left', 'top', 'right', 'bottom'].every((side) => afterClip.clip[side] === rect[side]),
    outside,
    unclipped,
    otherScale: { notApplicable: 'one monitor; a monitor with a scale other than the system one stays in DW-11 for entry 6' },
  };
  result.cursorPass = corners.every((c) => near(c.cursor, c.target)) && outside.every((o) => o.cursorInside);
  result.hookPass = corners.every((c) => near(c.hook, c.target)) && outside.every((o) => o.hookInside);
  result.pass = result.cursorPass && result.hookPass && clipEqualsRect && unclipped;
  return result;
}

/** Home and return: stand-in shell takes the foreground, Edge is minimized (SW_SHOWMINNOACTIVE) and restored. */
async function homeAndBack(ctx) {
  const standin = await ctx.overlay.send('standin', { show: true });
  await sleep(500);
  const minimized = await ctx.overlay.send('minimize', { hwnd: ctx.edgeHwnd });
  await sleep(1000);
  const restored = await ctx.overlay.send('restore', { hwnd: ctx.edgeHwnd });
  const fg = await ctx.overlay.send('fg', { hwnd: ctx.edgeHwnd });
  await ctx.overlay.send('standin', { show: false });
  await sleep(700);
  return { standinForeground: standin.foreground, edgeMinimized: minimized.iconic, edgeRestored: !restored.iconic, edgeForeground: fg.foreground, fgMethod: fg.method };
}

async function m6(ctx, technique) {
  await ctx.overlay.send('move', PARK);
  await ctx.overlay.send('hide');
  const aTrip = await homeAndBack(ctx);
  const aShow = await ctx.overlay.send('show');
  const aM1 = (await visibility(ctx, 'm6a-after-show', `${ctx.scenario}-${technique}-m6a`)).result;
  const aM2 = await focusSnapshot(ctx, 'm6a-after-show');
  const a = { ...aTrip, showToPaintMs: aShow.showToPaintMs, m1: aM1, m2: aM2, pass: aM1.pass && aM2.pass };

  const bTrip = await homeAndBack(ctx);
  const bM1 = (await visibility(ctx, 'm6b-overlay-kept', `${ctx.scenario}-${technique}-m6b`)).result;
  const bM2 = await focusSnapshot(ctx, 'm6b-overlay-kept');
  const b = { ...bTrip, m1: bM1, m2: bM2, pass: bM1.pass };
  return { a, b, pass: a.pass && b.pass };
}

/** One step: an exception is the step's `error`, the run goes on and ends with exit code 1. */
async function step(record, name, run, errors) {
  try {
    record[name] = await run();
  } catch (error) {
    record[name] = { error: scrub(error.message ?? error) };
    errors.push(`${record.technique}/${name}: ${scrub(error.message ?? error)}`);
    log(`step ${name} failed: ${error.stack ?? error}`);
  }
}

async function openField(cdp, scenario, localUrl) {
  if (scenario === 'local') {
    await cdp.send('Page.navigate', { url: localUrl });
    if (!(await waitFor(cdp, `!!document.querySelector(${JSON.stringify(SELECT.local)})`, FIELD_WAIT_MS))) throw new Error('local field did not load');
    await read(cdp, `document.querySelector(${JSON.stringify(SELECT.local)}).focus()`);
    return SELECT.local;
  }
  await cdp.send('Page.navigate', { url: `${NETFLIX}/search?q=a` });
  await sleep(1000);
  const found = await waitFor(cdp, `(()=>{if(document.querySelector(${JSON.stringify(SELECT.netflix)}))return 'field';if(document.querySelector(${JSON.stringify(SELECT.gate)}))return 'gate';if(document.querySelector(${JSON.stringify(SELECT.login)}))return 'login';return '';})()`, FIELD_WAIT_MS);
  if (found === 'gate') throw new NotApplicable('profile gate ("Who is watching?") shown; not clicked');
  if (found === 'login') throw new NotApplicable('no session: login form shown');
  if (found !== 'field') throw new NotApplicable('no search field within 30 s');
  await read(cdp, `document.querySelector(${JSON.stringify(SELECT.netflix)}).focus()`);
  return SELECT.netflix;
}

async function runTechnique(env, scenario, technique, results, errors) {
  const record = { technique };
  results.techniques[technique] = record;
  const ctx = { scenario, cdp: env.cdp, edgeHwnd: env.edgeHwnd, outDir: env.outDir, m2: [], field: null, overlay: null };
  try {
    ctx.field = await openField(env.cdp, scenario, env.localUrl);
    ctx.overlay = await Overlay.start(technique, env.outDir, env.outDir);
    env.current = ctx.overlay;
    record.startupMs = ctx.overlay.ready.startupMs;
    record.font = ctx.overlay.ready.font;
    if (!env.edgeHwnd) {
      for (let i = 0; i < 40 && !env.edgeHwnd; i++) {
        env.edgeHwnd = (await ctx.overlay.send('find', { pid: env.edgePid })).hwnd || null;
        if (!env.edgeHwnd) await sleep(250);
      }
      if (!env.edgeHwnd) throw new Error('Edge kiosk window not found');
      ctx.edgeHwnd = env.edgeHwnd;
    }
    await ctx.overlay.send('move', PARK);
    const fg = await ctx.overlay.send('fg', { hwnd: ctx.edgeHwnd });
    record.edgeForegroundAtStart = { foreground: fg.foreground, method: fg.method };
    await read(env.cdp, `document.querySelector(${JSON.stringify(ctx.field)}).focus()`);
    await sleep(300);
    await focusSnapshot(ctx, 'before-show');

    await step(record, 'M1', async () => {
      const show = await ctx.overlay.send('show');
      const { result, state } = await visibility(ctx, 'after-cold-show', `${scenario}-${technique}-m1`);
      result.coldShowToPaintMs = show.showToPaintMs;
      if (scenario === 'local') {
        const warm = [];
        for (let i = 0; i < WARM_SHOWS; i++) {
          await ctx.overlay.send('hide');
          await sleep(300);
          warm.push((await ctx.overlay.send('show')).showToPaintMs);
        }
        result.warmShowToPaintMs = warm;
        result.warmMedianMs = median(warm.filter((value) => value !== null));
        result.warmMaxMs = Math.max(...warm.filter((value) => value !== null));
        result.memory = (await ctx.overlay.send('state')).memory;
      }
      result.dpi = state.dpi;
      return result;
    }, errors);
    await focusSnapshot(ctx, 'after-show');
    await step(record, 'M3', () => insert(ctx, 'b'), errors);
    await step(record, 'M4', () => m4(ctx), errors);
    if (scenario === 'local') await step(record, 'M5', () => m5(ctx), errors);
    else record.M5 = { notApplicable: 'window geometry does not depend on the page; measured in the local scenario with the same Edge and screen' };
    await step(record, 'M6', () => m6(ctx, technique), errors);
    await ctx.overlay.send('hide');
  } catch (error) {
    if (error instanceof NotApplicable) throw error;
    record.error = scrub(error.message ?? error);
    errors.push(`${technique}: ${record.error}`);
    log(`technique ${technique} failed: ${error.stack ?? error}`);
  } finally {
    record.M2 = { snapshots: ctx.m2, pass: ctx.m2.length > 0 && ctx.m2.every((s) => s.pass) };
    if (ctx.overlay) {
      try {
        await ctx.overlay.send('move', PARK);
        await ctx.overlay.send('unclip');
      } catch {
        // The prototype may be gone; cleanup unclips again.
      }
      record.prototypeExitCode = await ctx.overlay.quit();
      env.current = null;
    }
  }
}

/** Techniques measured before the scenario became not applicable keep their results. */
function notApplicableScenario(results, reason) {
  results.notApplicable = reason;
  for (const technique of TECHNIQUES) {
    if (results.techniques[technique]?.M1) continue;
    results.techniques[technique] = Object.fromEntries(['M1', 'M2', 'M3', 'M4', 'M5', 'M6'].map((m) => [m, { notApplicable: reason }]));
  }
}

const passOrNa = (value) => !!value && (value.pass === true || 'notApplicable' in value);

/** Design Notes rule: route = overlay when a technique meets M1-M4 and M6(a); a technique with a failed point drops out. */
function select(local, netflix) {
  const verdict = {};
  for (const technique of TECHNIQUES) {
    const points = {};
    for (const m of ['M1', 'M2', 'M3', 'M4', 'M6']) points[m] = passOrNa(local.techniques[technique]?.[m]) && passOrNa(netflix.techniques[technique]?.[m]);
    const m6a = (r) => !!r?.M6 && ('notApplicable' in r.M6 || r.M6.a?.pass === true);
    points.M6a = m6a(local.techniques[technique]) && m6a(netflix.techniques[technique]);
    points.M5 = passOrNa(local.techniques[technique]?.M5);
    verdict[technique] = {
      points,
      routeOk: points.M1 && points.M2 && points.M3 && points.M4 && points.M6a,
      techniqueOk: points.M1 && points.M2 && points.M3 && points.M4 && points.M6,
      warmMedianMs: local.techniques[technique]?.M1?.warmMedianMs ?? null,
    };
  }
  const route = TECHNIQUES.some((t) => verdict[t].routeOk) ? 'overlay' : 'fallback (PageRuntime OSK) - blocked, needs Winston';
  const passing = TECHNIQUES.filter((t) => verdict[t].techniqueOk);
  let technique = null;
  if (passing.length === 2) technique = verdict.webview2.warmMedianMs !== null && verdict.webview2.warmMedianMs > 300 ? 'wpf' : 'webview2';
  else if (passing.length === 1) technique = passing[0];
  return { rule: 'Design Notes of plan 8.1', verdict, route, technique };
}

// ── Main ────────────────────────────────────────────────────────────────────

const holder = lockHolder();
if (holder) refuse(`foreground.lock is held (${holder})`);
if (powershell("@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count").stdout.trim() !== '0') refuse('MediaStation is running');
if (!existsSync(EDGE)) refuse('msedge.exe not found');
if (!existsSync(EXE)) refuse('prototype not built: dotnet build tools/osk-overlay-probe/osk-overlay-probe.csproj -c Release');
const portAnswers = await fetch(`http://127.0.0.1:${CDP_PORT}/json/version`, { signal: AbortSignal.timeout(2000) }).then(() => true, () => false);
if (portAnswers) refuse(`port ${CDP_PORT} already answers CDP`);
const haveProfile = !SKIP_NETFLIX && existsSync(sourceProfile);
if (haveProfile && profileHeld(sourceProfile)) refuse('profiles\\netflix is in use');

const stamp = new Date().toISOString().replace(/[-:]/g, '').replace('T', '-').slice(0, 15);
const outDir = join(dataRoot, 'logs', `osk-overlay-probe-${stamp}`);
mkdirSync(outDir, { recursive: true });
mkdirSync(SHOTS, { recursive: true });
// A hard kill of an earlier run leaves its copy of the profile (a logged-in one for Netflix) in the temp folder: the start removes those (DW-225).
// The port is free and MediaStation does not run (checked above), so no Edge of ours uses them.
let tempEntries = [];
try {
  tempEntries = readdirSync(tmpdir(), { withFileTypes: true });
} catch (error) {
  log(`could not list ${tmpdir()}: ${error.message ?? error}`);
}
for (const entry of tempEntries) {
  if (!entry.isDirectory() || !entry.name.startsWith('osk-overlay-probe-')) continue;
  try {
    rmSync(join(tmpdir(), entry.name), { recursive: true, force: true, maxRetries: 3, retryDelay: 500 });
    log(`removed ${entry.name} left by an earlier run`);
  } catch {
    log(`could not remove ${entry.name}`);
  }
}
const userDataDir = mkdtempSync(join(tmpdir(), 'osk-overlay-probe-'));
const edgeArgs = [`--user-data-dir=${userDataDir}`, `--remote-debugging-port=${CDP_PORT}`, '--no-first-run', '--no-default-browser-check', '--autoplay-policy=no-user-gesture-required', '--kiosk', 'about:blank'];
const page = readFileSync(join(HERE, 'local-page.html'));
const server = createServer((request, response) => {
  response.writeHead(200, { 'content-type': 'text/html; charset=utf-8', 'cache-control': 'no-store' });
  response.end(page);
});
await new Promise((done) => server.listen(0, '127.0.0.1', done));

const base = { ticket: '8.1', ...machine(), startedAt: new Date().toISOString(), edgeFlags: edgeArgs.map((arg) => arg.replace(userDataDir, '<temp>')) };
const local = { ...base, scenario: 'local', field: `local page input ${SELECT.local}`, techniques: {} };
const netflix = { ...base, scenario: 'netflix', field: `Netflix ${SELECT.netflix} on /search`, techniques: {} };
const errors = { local: [], netflix: [], run: [] };
const env = { cdp: null, edgePid: null, edgeHwnd: null, outDir, localUrl: `http://127.0.0.1:${server.address().port}/`, current: null };
let edge = null;
let cleaned = null;

async function cleanup() {
  if (cleaned) return cleaned;
  const report = {};
  // One step that throws must not skip the rest: the clip, Edge and the profile copy are lifted one by one (DW-225); a failed step is in `errors`.
  const attempt = async (name, run) => {
    try {
      await run();
    } catch (error) {
      (report.errors ??= []).push(`${name}: ${scrub(error.message ?? error)}`);
    }
  };
  await attempt('quit prototype', async () => {
    if (env.current) await env.current.quit();
  });
  await attempt('unclip', async () => {
    const unclip = spawnSync(EXE, ['--unclip'], { encoding: 'utf8', windowsHide: true });
    try {
      report.clip = JSON.parse(unclip.stdout.trim());
    } catch {
      report.clip = { error: 'unclip did not report' };
    }
  });
  await attempt('close cdp', async () => {
    if (env.cdp) env.cdp.close();
  });
  await attempt('close edge', async () => {
    if (!edge) return;
    powershell(`$p = Get-Process -Id ${edge.pid} -ErrorAction SilentlyContinue; if ($p) { [void]$p.CloseMainWindow() }`);
    for (let i = 0; i < 20 && (profileProcessIds(userDataDir) ?? []).length > 0; i++) await sleep(500);
    const left = profileProcessIds(userDataDir) ?? [];
    report.edgeClosedByCloseMainWindow = left.length === 0;
    // Only our own Edge (its --user-data-dir is our temp folder).
    for (const id of left) spawnSync('taskkill', ['/PID', id, '/T', '/F'], { stdio: 'ignore' });
    await sleep(1500);
  });
  try {
    rmSync(userDataDir, { recursive: true, force: true, maxRetries: 10, retryDelay: 1000 });
    report.profileCopyRemoved = true;
  } catch {
    report.profileCopyRemoved = false;
    report.profileCopyLeft = userDataDir;
  }
  await attempt('close server', async () => {
    server.close();
  });
  await attempt('count leftovers', async () => {
    const edges = powershell(`@(Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object { $_.CommandLine -match 'remote-debugging-port=${CDP_PORT}' }).Count`).stdout.trim();
    const probes = powershell("@(Get-Process -Name 'osk-overlay-probe' -ErrorAction SilentlyContinue).Count").stdout.trim();
    report.edgeOnPortLeft = Number(edges);
    report.prototypesLeft = Number(probes);
  });
  cleaned = report;
  return report;
}

process.on('SIGINT', async () => {
  log('interrupted; cleaning up');
  await cleanup();
  process.exit(1);
});

let exitCode = 0;
try {
  if (haveProfile) {
    log('copying profiles\\netflix');
    copyProfile(userDataDir);
  }
  const childEnv = { ...process.env };
  delete childEnv.__COMPAT_LAYER;
  edge = spawn(EDGE, edgeArgs, { env: childEnv, stdio: 'ignore' });
  env.edgePid = edge.pid;
  let target = null;
  for (let i = 0; i < 120 && !target; i++) {
    await sleep(500);
    target = await pageTarget().catch(() => null);
  }
  if (!target) throw new Error('no page target');
  const browser = (await (await fetch(`http://127.0.0.1:${CDP_PORT}/json/version`)).json()).Browser;
  local.edge = browser;
  netflix.edge = browser;
  env.cdp = await Cdp.open(target.webSocketDebuggerUrl);

  for (const technique of TECHNIQUES) {
    log(`local ${technique}`);
    await runTechnique(env, 'local', technique, local, errors.local);
  }
  if (!haveProfile) {
    notApplicableScenario(netflix, SKIP_NETFLIX ? 'skipped with --skip-netflix' : 'no profiles\\netflix to copy');
  } else {
    try {
      for (const technique of TECHNIQUES) {
        log(`netflix ${technique}`);
        await runTechnique(env, 'netflix', technique, netflix, errors.netflix);
      }
    } catch (error) {
      if (!(error instanceof NotApplicable)) throw error;
      log(`netflix not applicable: ${error.message}`);
      notApplicableScenario(netflix, `${error.message}; the field measurement stays on the local page, the Netflix repeat goes to entry 8.4`);
    }
  }
} catch (error) {
  errors.run.push(scrub(error.message ?? error));
  log(`run failed: ${error.stack ?? error}`);
} finally {
  const report = await cleanup();
  for (const results of [local, netflix]) {
    results.finishedAt = new Date().toISOString();
    results.cleanup = report;
    results.errors = [...errors[results.scenario], ...errors.run];
  }
  local.selection = select(local, netflix);
  netflix.selection = local.selection;
  if (errors.local.length + errors.netflix.length + errors.run.length) exitCode = 1;
  if (report.edgeOnPortLeft || report.prototypesLeft || report.clip?.fullScreen === false || report.profileCopyRemoved === false || report.errors) exitCode = 1;
  // The evidence in probes/ is the run on UM760 (8.1). Every run keeps its own results in its log folder; probes/ is replaced only by a run
  // that measured every technique (no failure of the run or of the scenario, an M1 of each that is neither an error nor not applicable) and, for
  // the Netflix file, was not started with --skip-netflix (DW-225).
  const measuredM1 = (m1) => !!m1 && !('error' in m1) && !('notApplicable' in m1);
  const measured = (results) => TECHNIQUES.every((technique) => measuredM1(results.techniques[technique]?.M1));
  const keepEvidence = (name, results, wanted) => {
    const text = `${JSON.stringify(results, null, 2)}\n`;
    writeFileSync(join(outDir, name), text);
    if (wanted && errors.run.length === 0 && errors[results.scenario].length === 0 && measured(results)) writeFileSync(join(PROBES, name), text);
    else log(`${name}: not written to probes/ (early failure, --skip-netflix or nothing measured); this run's copy is in ${outDir}`);
  };
  keepEvidence('osk-overlay-results-local.json', local, true);
  keepEvidence('osk-overlay-results-netflix.json', netflix, haveProfile);
}

console.log(JSON.stringify({ exitCode, errors, selection: local.selection, cleanup: cleaned, outDir }, null, 2));
process.exit(exitCode);
