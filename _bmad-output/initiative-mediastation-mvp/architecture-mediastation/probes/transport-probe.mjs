// Sonda spike'a „Transport host → strona bez Runtime.enable” (epic-netflix-dpad, wpis 4). Mierzy `Runtime.evaluate` bez
// `Runtime.enable` przy oknie widocznym i zminimalizowanym oraz trzy sposoby dojścia do `deliver` bez nowego globala. Nie jest
// kodem produktu: skrypt strony to stub zgodny z kontraktem `web/page/runtime/bridge.ts`, nie bundle.
//   --local  lokalny serwer i profil tymczasowy.
//   bez flag Netflix na kopii `profiles\netflix` bez cache, z `--mute-audio`; brak sesji, `limit` albo brak odtwarzania dają
//            `notApplicable` z powodem (kod 0).
// W obu trybach kod 1, gdy pada asercja T1 albo wspólna; porażka T2 lub T3 to wynik kandydata.
// Flagi AD-1 z `--kiosk`, port spoza AD-11 i spoza portów runnera pauzy. Odmawia (kod 2), gdy `foreground.lock` żyje, działa
// MediaStation, port jest zajęty albo profil jest w użyciu. Bez `Runtime.enable`, bez `SW_HIDE`. Wynik: JSON na stdout, bez
// `/watch/<id>`, adresu e-mail, nazw profili i tytułów. Postęp: stderr.
import { spawn, spawnSync } from 'node:child_process';
import { closeSync, existsSync, mkdtempSync, openSync, readFileSync, rmSync } from 'node:fs';
import { createServer } from 'node:http';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

const LOCAL = process.argv.includes('--local');
const EDGE = 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const CDP_PORT = 9434;
const BASE_NETFLIX = 'https://www.netflix.com';
const BINDING = '__msBridge';
const EVENT = '__msDeliver';
const WORLD = '__msProbeWorld';
const PINGS = 30;
const PAUSE_RUNS = 5;
const REPLY_LIMIT_MS = 10_000;
const LONG_HIDDEN_MS = LOCAL ? 60_000 : 6 * 60_000 + 15_000;
const LONG_HIDDEN_POSITION_TOLERANCE_SECONDS = 5;
const BUSY_LOOP_MS = 2000;
const STOOD_TOLERANCE_SECONDS = 0.25;
const MIN_PLAYED_SECONDS = 30;
const SW_SHOWMINNOACTIVE = 7;
const CONFIRMATION_STEPS_MS = [500, 1000, 2000];
const dataRoot = join(process.env.LOCALAPPDATA, 'MediaStation');
const sourceProfile = join(dataRoot, 'profiles', 'netflix');
const lockPath = join(dataRoot, 'pause-measure', 'foreground.lock');
// Te same katalogi co `$ExcludedProfileDirs` w `tools/pause-measure.ps1`.
const EXCLUDED_DIRS = ['Cache', 'Code Cache', 'GPUCache', 'CacheStorage', 'DawnCache', 'DawnGraphiteCache', 'DawnWebGPUCache', 'GraphiteDawnCache', 'ShaderCache', 'GrShaderCache', 'GPUPersistentCache', 'component_crx_cache', 'extensions_crx_cache'];
const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
const round = (value) => (typeof value === 'number' ? Math.round(value * 100) / 100 : value);
const log = (text) => process.stderr.write(`${new Date().toISOString()} ${text}\n`);

/** Komunikaty bez adresów i identyfikatorów: błąd może nieść URL strony. */
function scrub(text) {
  return String(text)
    .replace(/https?:\/\/\S+/g, '<url>')
    .replace(/\/watch\/\d+/g, '/watch/<id>')
    .replace(/\S+@\S+/g, '<email>');
}

/** Koniec fazy bez błędu sondy: brak sesji, `limit`, blokada przejęta przez runner. */
class NotApplicable extends Error {}

// ── Skrypt strony ───────────────────────────────────────────────────────────

// Stub `createBridge` z `bridge.ts`: koperta `{v,type,id,payload}`, duplikaty `id`, spóźnione odpowiedzi, kolejka z ponowieniami
// co 50 ms. Handlery `ping` i `action` nie dotykają strony; `pause` odpowiada `pauseResult` jak proponowany AD-7.
const pageCore = `
  const BINDING = ${JSON.stringify(BINDING)};
  const queue = [];
  let timer = null;
  let attempts = 0;
  const retry = () => {
    if (timer !== null || attempts >= 600) return;
    attempts += 1;
    timer = setTimeout(() => { timer = null; flush(); }, 50);
  };
  const flush = () => {
    const target = window[BINDING];
    if (typeof target !== 'function') { retry(); return; }
    while (queue.length > 0) {
      try { target(queue[0]); } catch { retry(); return; }
      queue.shift();
    }
    attempts = 0;
  };
  const enqueue = (type, id, payload) => {
    if (queue.length >= 256) queue.shift();
    queue.push(JSON.stringify({ v: 1, type, id, payload: payload === undefined ? null : payload }));
    if (timer === null) attempts = 0;
    flush();
  };
  const send = (type, payload) => enqueue(type, null, payload);
  const seen = [];
  const latest = new Map();
  const handlers = new Map();
  const parse = (json) => {
    if (typeof json !== 'string') return 'invalid';
    let e;
    try { e = JSON.parse(json); } catch { return 'invalid'; }
    if (typeof e !== 'object' || e === null || Array.isArray(e) || !Number.isInteger(e.v)) return 'invalid';
    if (e.v !== 1) return 'version';
    if (typeof e.type !== 'string' || !e.type || typeof e.id !== 'string' || !e.id || !Object.hasOwn(e, 'payload')) return 'invalid';
    return e;
  };
  const deliver = (json) => {
    try {
      const e = parse(json);
      if (typeof e === 'string') return e;
      if (seen.includes(e.id)) return 'duplicate';
      seen.push(e.id);
      if (seen.length > 64) seen.shift();
      latest.set(e.type, e.id);
      const handler = handlers.get(e.type);
      if (!handler) return 'unhandled';
      let answered = false;
      const reply = (type, payload) => {
        if (answered || latest.get(e.type) !== e.id) return false;
        answered = true;
        enqueue(type, e.id, payload);
        return true;
      };
      try { handler(e.payload, reply, e.id); } catch { return 'error'; }
      return 'handled';
    } catch { return 'error'; }
  };
  handlers.set('ping', (payload, reply) => { reply('pong', null); });
  handlers.set('action', (payload, reply) => { reply('actionAck', { key: payload && payload.key }); });
  handlers.set('pause', (payload, reply, id) => {
    const video = document.querySelector('video');
    if (!video) { reply('pauseResult', { paused: true, position: null }); return; }
    const startedAt = performance.now();
    if (!video.paused) {
      video.addEventListener('pause', () => send('pausedEvent', { forId: id, ms: performance.now() - startedAt }), { once: true });
    }
    video.pause();
    reply('pauseResult', { paused: video.paused, position: Number.isFinite(video.currentTime) ? video.currentTime : null });
  });
`;

// T1 i T2 w głównym świecie, jedno `deliver`. Lista nazw na początku i na końcu pokazuje, co skrypt dodał do `window`.
const MAIN_SCRIPT = `(() => {
  const namesAtStart = Object.getOwnPropertyNames(window);
  if (window !== window.top) return;
  ${pageCore}
  window.addEventListener(${JSON.stringify(EVENT)}, (e) => { e.detail.result = deliver(e.detail.json); });
  const attach = (left) => {
    const binding = window[BINDING];
    if (typeof binding === 'function') {
      if (!Object.hasOwn(binding, 'deliver')) Object.defineProperty(binding, 'deliver', { value: deliver, enumerable: false, configurable: true });
      return;
    }
    if (left > 0) setTimeout(() => attach(left - 1), 50);
  };
  attach(600);
  const known = new Set(namesAtStart);
  const added = Object.getOwnPropertyNames(window).filter((name) => !known.has(name));
  send('hello', { service: 'transport-probe', driverVersion: null, world: 'main', webdriver: navigator.webdriver === true, globalsDiff: added });
})();`;

// T3: izolowany świat. Nazwa w jego `globalThis` nie jest widoczna dla strony.
const ISOLATED_SCRIPT = `(() => {
  if (window !== window.top) return;
  ${pageCore}
  globalThis.__msIsoDeliver = deliver;
  send('hello', { service: 'transport-probe', driverVersion: null, world: 'isolated', webdriver: navigator.webdriver === true, globalsDiff: [] });
})();`;

const expressions = {
  T1: (json) => `(()=>{const d={json:${JSON.stringify(json)},result:null};window.dispatchEvent(new CustomEvent(${JSON.stringify(EVENT)},{detail:d}));return d.result;})()`,
  T2: (json) => `window.${BINDING}.deliver(${JSON.stringify(json)})`,
  T3: (json) => `__msIsoDeliver(${JSON.stringify(json)})`,
};

const STATE = `(function () {
  var v = document.querySelector('video');
  return JSON.stringify({ visibilityState: document.visibilityState, webdriver: navigator.webdriver === true, readyState: document.readyState, hasVideo: !!v, paused: v ? v.paused : null, position: v ? v.currentTime : null, videoReadyState: v ? v.readyState : null });
})()`;
const GLOBAL_NAMES = 'JSON.stringify(Object.getOwnPropertyNames(window))';
const NATIVES = `JSON.stringify({
  dispatchEvent: /\\[native code\\]/.test(Function.prototype.toString.call(window.dispatchEvent)),
  CustomEvent: /\\[native code\\]/.test(Function.prototype.toString.call(window.CustomEvent))
})`;
const VIDEO_PLAY = `(function () { var v = document.querySelector('video'); if (!v) { return 'no-video'; } v.play().catch(function () {}); return 'play'; })()`;
// Łańcuch sześciu timerów po 100 ms: dławienie intensywne (do 1 min) obejmuje dopiero zagnieżdżenie ≥ 5, pojedynczy timer go nie pokaże.
const TIMER_DELAY = 'new Promise(function (r) { var t = performance.now(); var n = 0; (function next() { if (++n > 6) { r(performance.now() - t); return; } setTimeout(next, 100); })(); })';

// Te same selektory i ta sama normalizacja ścieżki co `$PageFactsExpression` w `tools/pause-measure.ps1`.
const FACTS = `(function () {
  var path = location.pathname.replace(/^\\/[a-z]{2}(-[a-z]{2})?(?=\\/|$)/i, '') || '/';
  var gate = ['[data-uia="profile-gate-screen"]', '[data-uia="profile-selector"]', '.profiles-gate-container', '[data-uia="profile-choices-page"]', '.list-profiles', '[data-uia="profile-link"]'].some(function (s) { return !!document.querySelector(s); });
  var err = '';
  var errs = document.querySelectorAll('.nfp-fatal-error-view, .error-page, [data-uia*="error"], [class*="ErrorView"]');
  for (var i = 0; i < errs.length && !err; i++) { err = (errs[i].innerText || '').trim().slice(0, 400); }
  var video = document.querySelector('video');
  var limitText = err;
  if (!limitText && !video && /^\\/watch/.test(path) && document.body) { limitText = (document.body.innerText || '').slice(0, 2000); }
  return JSON.stringify({
    path: path,
    hasProfileGate: gate,
    errorText: err,
    limitText: limitText,
    hasLoginForm: !!document.querySelector('input[name="userLoginId"], [data-uia="login-page-container"], [data-uia="header-login-link"]'),
    visibility: document.visibilityState,
    hasVideo: !!video,
    paused: video ? video.paused : null,
    currentTime: video ? video.currentTime : null,
    readyState: video ? video.readyState : null
  });
})()`;
const CLICK_FIRST_PROFILE = `(function () {
  var a = document.querySelector('[data-uia^="profile-selector+tile-"], [data-uia="profile-link"], .profile-link, .list-profiles a, .profiles-gate-container a');
  if (!a) { return false; }
  a.click();
  return true;
})()`;
const FIRST_WATCH_LINK = `(function () { var a = document.querySelector('a[href*="/watch/"]') || document.querySelector('a[href*="/title/"]'); return a ? new URL(a.href).pathname.replace('/title/', '/watch/') : null; })()`;
const LIMIT_PATTERN = /too many (people|devices|screens)|more (devices|screens)|in use on (too many|another)|zbyt wiel\p{L}* (os|urządz|ekran)|zbyt dużo (os|urządz|ekran)|limit (ekran\p{L}*|urządzeń)/iu;

/** Fakty strony na nazwę ekranu: jak `Get-ScreenFromFacts` w `tools/pause-measure.ps1`, bez treści komunikatów w wyniku. */
function screenOf(facts) {
  if (LIMIT_PATTERN.test(facts.limitText ?? '')) return 'limit';
  if (/^\/login/i.test(facts.path) || facts.hasLoginForm) return 'login';
  if ((facts.errorText ?? '').trim()) return 'error';
  if (facts.hasProfileGate) return 'profiles';
  if (/^\/watch/i.test(facts.path)) return 'watch';
  if (/^\/browse/i.test(facts.path)) return 'browse';
  return 'other';
}

// Lokalna strona: `<video>` z `canvas.captureStream()`, bez pliku multimedialnego.
const LOCAL_PAGES = {
  '/plain': '<!doctype html><title>plain</title><p>plain</p>',
  '/video': `<!doctype html><title>video</title><canvas id="c" width="64" height="36" style="display:none"></canvas><video id="v" playsinline style="width:100vw"></video><script>
const canvas = document.getElementById('c');
const context = canvas.getContext('2d');
let frame = 0;
setInterval(() => { context.fillStyle = frame++ % 2 ? '#111' : '#eee'; context.fillRect(0, 0, 64, 36); }, 100);
const video = document.getElementById('v');
video.srcObject = canvas.captureStream(10);
video.play().catch(() => {});
</script>`,
};

// ── CDP ─────────────────────────────────────────────────────────────────────

class Cdp {
  static open(url) {
    return new Promise((resolve, reject) => {
      const ws = new WebSocket(url);
      const cdp = new Cdp(ws);
      ws.addEventListener('open', () => resolve(cdp));
      ws.addEventListener('error', () => reject(new Error('ws error')));
    });
  }

  constructor(ws) {
    this.ws = ws;
    this.nextId = 0;
    this.pending = new Map();
    this.messages = [];
    this.closed = false;
    this.refreshBindings = false;
    this.t3ContextId = null;
    this.onHello = null;
    ws.addEventListener('message', (e) => this.dispatch(JSON.parse(e.data)));
    ws.addEventListener('close', () => {
      this.closed = true;
      for (const { reject, timer } of this.pending.values()) {
        clearTimeout(timer);
        reject(new Error('cdp closed'));
      }
      this.pending.clear();
    });
  }

  dispatch(m) {
    if (m.id && this.pending.has(m.id)) {
      const { resolve, reject, timer } = this.pending.get(m.id);
      this.pending.delete(m.id);
      clearTimeout(timer);
      if (m.error) reject(new Error(m.error.message));
      else resolve(m.result);
      return;
    }
    if (m.method === 'Runtime.bindingCalled' && m.params.name === BINDING) {
      const envelope = JSON.parse(m.params.payload);
      this.messages.push({ at: performance.now(), contextId: m.params.executionContextId, envelope });
      if (envelope.type === 'hello') {
        if (envelope.payload.world === 'isolated') this.t3ContextId = m.params.executionContextId;
        this.onHello?.(envelope.payload);
      }
    } else if (m.method === 'Page.frameNavigated' && !m.params.frame.parentId && this.refreshBindings) {
      // Jak BrowserHost.OnCdpEvent: bez Runtime.enable binding nie przechodzi na nowy dokument.
      this.send('Runtime.addBinding', { name: BINDING }).catch(() => {});
      this.send('Runtime.addBinding', { name: BINDING, executionContextName: WORLD }).catch(() => {});
    }
  }

  send(method, params = {}, timeoutMs = 30_000) {
    if (method === 'Runtime.enable') throw new Error('AD-1');
    const id = ++this.nextId;
    return new Promise((resolve, reject) => {
      const timer = setTimeout(() => {
        this.pending.delete(id);
        reject(new Error('cdp timeout'));
      }, timeoutMs);
      this.pending.set(id, { resolve, reject, timer });
      this.ws.send(JSON.stringify({ id, method, params }));
    });
  }

  async evaluate(expression, extra = {}) {
    const reply = await this.send('Runtime.evaluate', { expression, returnByValue: true, silent: true, ...extra }, extra.awaitPromise ? 150_000 : 30_000);
    if (reply.exceptionDetails) throw new Error('page evaluate failed');
    return reply.result.value;
  }

  /** Pierwsza koperta od indeksu `from` spełniająca warunek, albo `null` po terminie. */
  async waitEnvelope(predicate, ms, from = 0) {
    const until = performance.now() + ms;
    for (;;) {
      const found = this.messages.slice(from).find((m) => predicate(m.envelope));
      if (found) return found;
      if (performance.now() >= until) return null;
      await sleep(5);
    }
  }

  close() {
    if (this.closed) return Promise.resolve();
    return new Promise((resolve) => {
      this.ws.addEventListener('close', () => resolve());
      this.ws.close();
    });
  }
}

let nextMessage = 0;

/** Jedno dostarczenie jak w produkcie: tylko `expression`, `returnByValue`, `silent`, bez gestu i Command Line API. */
async function deliverVia(s, candidate, type, payload, { contextId = s.t3ContextId, timeoutMs = REPLY_LIMIT_MS } = {}) {
  const id = `probe-${++nextMessage}`;
  const params = { expression: expressions[candidate](JSON.stringify({ v: 1, type, id, payload })), returnByValue: true, silent: true };
  if (candidate === 'T3') {
    if (contextId === null) return { id, sentAt: performance.now(), result: 'no-context', evaluateMs: null };
    params.contextId = contextId;
  }
  const sentAt = performance.now();
  try {
    const reply = await s.send('Runtime.evaluate', params, timeoutMs);
    const evaluateMs = performance.now() - sentAt;
    if (reply.exceptionDetails) return { id, sentAt, evaluateMs, result: 'exception' };
    return { id, sentAt, evaluateMs, result: reply.result.value ?? null };
  } catch (error) {
    const message = scrub(error.message);
    return { id, sentAt, evaluateMs: performance.now() - sentAt, result: message === 'cdp timeout' ? 'timeout' : 'cdp-error', error: message };
  }
}

function stats(values) {
  const sorted = values.filter((v) => typeof v === 'number').sort((a, b) => a - b);
  if (sorted.length === 0) return null;
  const middle = Math.floor(sorted.length / 2);
  const median = sorted.length % 2 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
  return { min: round(sorted[0]), median: round(median), max: round(sorted.at(-1)) };
}

/** Seria pingów: każda próba czeka na wynik `evaluate` i na `pong` przez binding. */
async function pings(s, candidate, count, options = {}) {
  const evaluateMs = [];
  const replyMs = [];
  const outcomes = {};
  let replied = 0;
  let firstError = null;
  for (let i = 0; i < count; i++) {
    const sent = await deliverVia(s, candidate, 'ping', null, options);
    outcomes[sent.result] = (outcomes[sent.result] ?? 0) + 1;
    evaluateMs.push(sent.evaluateMs);
    firstError ??= sent.error ?? null;
    if (sent.result === 'handled') {
      const reply = await s.waitEnvelope((e) => e.type === 'pong' && e.id === sent.id, 5000);
      if (reply) {
        replied += 1;
        replyMs.push(reply.at - sent.sentAt);
      }
    }
    await sleep(20);
  }
  return { attempts: count, handled: outcomes.handled ?? 0, replied, outcomes, evaluateMs: stats(evaluateMs), replyMs: stats(replyMs), firstError };
}

const pingsPassed = (row) => row.handled === row.attempts && row.replied === row.attempts;

// ── System ──────────────────────────────────────────────────────────────────

function powershell(script) {
  const encoded = Buffer.from(script, 'utf16le').toString('base64');
  return spawnSync('powershell.exe', ['-NoProfile', '-NonInteractive', '-EncodedCommand', encoded], { encoding: 'utf8', windowsHide: true });
}

function psLiteral(text) {
  return `'${text.replaceAll("'", "''")}'`;
}

function machine() {
  const lines = powershell('$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model').stdout.split(/\r?\n/).filter(Boolean);
  return { computer: lines[0] ?? null, board: lines[1] ?? null, model: lines[2] ?? null };
}

/** Procesy przeglądarki z danym profilem; główny korzeń to wpis bez ` --type=`. */
function profileProcessCount(dir) {
  const result = powershell(`
    $dir = ${psLiteral(dir)}
    @(Get-CimInstance Win32_Process -Filter "Name='msedge.exe' OR Name='chrome.exe'" |
      Where-Object { $_.CommandLine -and $_.CommandLine.Replace('"', '') -like "*--user-data-dir=$dir*" }).Count
  `);
  return Number.parseInt(result.stdout.trim(), 10);
}

/** Okno szukane po profilu, bo msedge.exe może przekazać pracę innemu korzeniowi i zakończyć się. Zwraca `IsIconic`. */
function windowCommand(dir, command) {
  const result = powershell(`
    Add-Type -Namespace TransportProbe -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
'@
    $dir = ${psLiteral(dir)}
    $root = @(Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine -notmatch ' --type=' -and $_.CommandLine.Replace('"', '') -like "*--user-data-dir=$dir*" }) | Select-Object -First 1
    if ($null -eq $root) { 'no-root'; exit }
    $window = (Get-Process -Id $root.ProcessId).MainWindowHandle
    if ($window -eq [IntPtr]::Zero) { 'no-window'; exit }
    if (${psLiteral(command)} -eq 'minimize') {
      [void][TransportProbe.Native]::ShowWindow($window, ${SW_SHOWMINNOACTIVE})
    } else {
      [void][TransportProbe.Native]::ShowWindow($window, 9)
      [TransportProbe.Native]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero)
      [TransportProbe.Native]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
      [void][TransportProbe.Native]::SetForegroundWindow($window)
    }
    [TransportProbe.Native]::IsIconic($window)
  `);
  return result.stdout.trim();
}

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

/** Reguła `BrowserPreflight.IsProfileInUse`: Chromium trzyma `lockfile` otwarty przez całe życie profilu. */
function profileHeld(dir) {
  const lockfile = join(dir, 'lockfile');
  if (existsSync(lockfile)) {
    try {
      closeSync(openSync(lockfile, 'r+'));
    } catch (error) {
      if (['EBUSY', 'EPERM', 'EACCES'].includes(error.code)) return true;
    }
  }
  // Nieudany odczyt daje NaN: tylko dokładne 0 znaczy, że profil jest wolny.
  return profileProcessCount(dir) !== 0;
}

function refuse(reason) {
  console.log(JSON.stringify({ refused: true, reason }, null, 2));
  process.exit(2);
}

function copyProfile(destination) {
  const args = [sourceProfile, destination, '/E', '/XJ', '/R:1', '/W:1', '/NFL', '/NDL', '/NJH', '/NJS', '/NP', '/XD', ...EXCLUDED_DIRS, '/XF', 'lockfile', 'SingletonLock', 'SingletonCookie', 'SingletonSocket'];
  const copy = spawnSync('robocopy', args, { stdio: 'ignore', windowsHide: true });
  // Kody robocopy poniżej 8 znaczą sukces.
  if (copy.status === null || copy.status >= 8) throw new Error(`robocopy exit code ${copy.status}`);
}

async function pageTarget() {
  const list = await (await fetch(`http://127.0.0.1:${CDP_PORT}/json/list`)).json();
  return list.find((t) => t.type === 'page' && !t.url.startsWith('devtools://'));
}

// ── Kontekst przebiegu ──────────────────────────────────────────────────────

const results = {
  mode: LOCAL ? 'local' : 'netflix',
  ...machine(),
  startedAt: new Date().toISOString(),
  checks: [],
  ping: {},
  pauseRuns: [],
  globals: { helloCount: 0, nonEmptyDiffs: [], webdriverTrue: 0 },
};
const ctx = { session: null, endpoint: null, dir: null };

function check(id, pass, detail = {}, candidate = null) {
  results.checks.push({ id, ...(candidate ? { candidate } : {}), pass, ...detail });
  log(`check ${id}${candidate ? ` ${candidate}` : ''}: ${pass === null ? 'n/a' : pass ? 'pass' : 'FAIL'}`);
}

function trackHello(payload) {
  if (payload.world !== 'main') return;
  results.globals.helloCount += 1;
  if (payload.webdriver) results.globals.webdriverTrue += 1;
  if (payload.globalsDiff.length > 0) results.globals.nonEmptyDiffs.push(payload.globalsDiff);
}

async function openSession() {
  const s = await Cdp.open(ctx.endpoint);
  s.onHello = trackHello;
  return s;
}

/** Instalacja jak `BrowserHost.InstallAsync` plus T3; binding świata z nazwą oddzielnie. */
async function install(s) {
  await s.send('Runtime.addBinding', { name: BINDING });
  await s.send('Runtime.addBinding', { name: BINDING, executionContextName: WORLD });
  await s.send('Page.enable');
  await s.send('Page.addScriptToEvaluateOnNewDocument', { source: MAIN_SCRIPT });
  await s.send('Page.addScriptToEvaluateOnNewDocument', { source: ISOLATED_SCRIPT, worldName: WORLD });
  s.refreshBindings = true;
}

const readState = async (s) => JSON.parse(await s.evaluate(STATE));
const isHello = (world) => (e) => e.type === 'hello' && e.payload.world === world;

/** Nawigacja i czekanie na `hello` obu światów nowego dokumentu. */
async function navigate(s, url, helloMs = 30_000) {
  const from = s.messages.length;
  await s.send('Page.navigate', { url });
  const main = await s.waitEnvelope(isHello('main'), helloMs, from);
  const isolated = await s.waitEnvelope(isHello('isolated'), 5000, from);
  return { main: main !== null, isolated: isolated !== null };
}

function assertLockFree() {
  const holder = lockHolder();
  if (holder) throw new NotApplicable(`foreground-lock-taken (${holder})`);
}

/** Stan okna; blokada przejęta przez runner kończy pomiar, bo oba procesy walczyłyby o foreground. */
async function setWindow(state) {
  assertLockFree();
  const iconic = windowCommand(ctx.dir, state === 'hidden' ? 'minimize' : 'foreground');
  await sleep(2000);
  return iconic;
}

/** Odtwarzanie: pozycja ma się ruszać; lokalny strumień bez klatek w ukryciu stoi, więc tam wystarcza brak pauzy. */
async function isMoving(s, ms) {
  const until = Date.now() + ms;
  let first = null;
  while (Date.now() < until) {
    const state = await readState(s).catch(() => null);
    if (state?.hasVideo && !state.paused) {
      if (LOCAL) return true;
      first ??= state.position;
      if (state.position - first >= 1) return true;
    }
    await sleep(250);
  }
  return false;
}

async function ensurePlaying(state) {
  const s = ctx.session;
  if (await isMoving(s, 2500)) return { resumedViaForeground: false };
  await s.evaluate(VIDEO_PLAY).catch(() => {});
  if (await isMoving(s, 10_000)) return { resumedViaForeground: false };
  if (state !== 'hidden') return { resumedViaForeground: false, notPlaying: true };
  // Netflix może nie startować w `hidden` (AD-1): w tym stanie liczy się pauza, nie sposób wznowienia.
  await setWindow('visible');
  await s.evaluate(VIDEO_PLAY).catch(() => {});
  const moving = await isMoving(s, 20_000);
  await setWindow('hidden');
  return { resumedViaForeground: true, notPlaying: !moving };
}

/** Jedno `pause` w grającym wideo przez T1. Czasy: `evaluateMs` i `replyMs` z hosta, `pausedEventMs` ze strony. */
async function pauseRun(state, iconic, label) {
  const s = ctx.session;
  const play = await ensurePlaying(state);
  const sent = await deliverVia(s, 'T1', 'pause', null);
  const reply = sent.result === 'handled'
    ? await s.waitEnvelope((e) => e.type === 'pauseResult' && e.id === sent.id, REPLY_LIMIT_MS)
    : null;
  const pausedEvent = reply ? await s.waitEnvelope((e) => e.type === 'pausedEvent' && e.payload?.forId === sent.id, 3000) : null;
  const run = {
    label,
    state,
    iconic,
    ...play,
    result: sent.result,
    timedOut: reply === null,
    evaluateMs: round(sent.evaluateMs),
    replyMs: reply ? round(reply.at - sent.sentAt) : null,
    pausedEventMs: round(pausedEvent?.envelope.payload.ms ?? null),
    paused: reply?.envelope.payload.paused ?? null,
    position: reply?.envelope.payload.position ?? null,
  };
  const standing = await readState(s).catch(() => null);
  await sleep(2000);
  const after = await readState(s).catch(() => null);
  run.visibilityState = standing?.visibilityState ?? null;
  run.webdriver = standing?.webdriver ?? null;
  run.positionAfter2s = after?.position ?? null;
  run.stood = typeof run.position === 'number' && typeof after?.position === 'number' && Math.abs(after.position - run.position) <= STOOD_TOLERANCE_SECONDS && after.paused === true;
  run.pass = !play.notPlaying && !run.timedOut && run.result === 'handled' && run.paused === true && run.pausedEventMs !== null && run.stood && run.webdriver === false
    && run.visibilityState === (state === 'hidden' ? 'hidden' : 'visible') && (state !== 'hidden' || iconic === 'True');
  results.pauseRuns.push(run);
  log(`pause ${label}: evaluate ${run.evaluateMs} ms, reply ${run.replyMs} ms, event ${run.pausedEventMs} ms, pass ${run.pass}`);
  return run;
}

// ── Wiersze macierzy ────────────────────────────────────────────────────────

async function pingRow(state, iconic) {
  const s = ctx.session;
  const page = await readState(s);
  const row = { iconic, visibilityState: page.visibilityState, webdriver: page.webdriver };
  const expected = state === 'hidden' ? 'hidden' : 'visible';
  const windowOk = page.visibilityState === expected && page.webdriver === false && (state === 'hidden' ? iconic === 'True' : iconic === 'False');
  for (const candidate of ['T1', 'T2', 'T3']) {
    row[candidate] = await pings(s, candidate, PINGS);
    check(`ping-${state}`, pingsPassed(row[candidate]) && windowOk, { visibilityState: page.visibilityState, webdriver: page.webdriver, iconic }, candidate);
  }
  results.ping[state] = row;
}

async function pauseRow(state, iconic) {
  const runs = [];
  for (let i = 1; i <= PAUSE_RUNS; i++) runs.push(await pauseRun(state, iconic, `${state}-${i}`));
  check(`pause-playing-${state}`, runs.every((r) => r.pass), { passed: runs.filter((r) => r.pass).length, runs: runs.length, timedOut: runs.filter((r) => r.timedOut).length }, 'T1');
}

async function pauseWithoutVideo() {
  const s = ctx.session;
  const sent = await deliverVia(s, 'T1', 'pause', null);
  const reply = sent.result === 'handled' ? await s.waitEnvelope((e) => e.type === 'pauseResult' && e.id === sent.id, 5000) : null;
  const payload = reply?.envelope.payload ?? null;
  results.pauseNoVideo = { result: sent.result, evaluateMs: round(sent.evaluateMs), replyMs: reply ? round(reply.at - sent.sentAt) : null, paused: payload?.paused ?? null, position: payload?.position ?? null };
  check('pause-no-video', payload?.paused === true && payload?.position === null, {}, 'T1');
}

/** Lokalnie: różnica dokumentu ze skryptem i bez niego. Skrypt ginie z sesją, binding nie przechodzi na nowy dokument. */
async function documentGlobalsDiff() {
  const withScript = JSON.parse(await ctx.session.evaluate(GLOBAL_NAMES));
  await ctx.session.close();
  ctx.session = await openSession();
  const plain = ctx.session;
  await plain.send('Page.enable');
  await plain.send('Page.reload');
  await waitLoaded(plain);
  const withoutScript = JSON.parse(await plain.evaluate(GLOBAL_NAMES));
  const onlyWith = withScript.filter((n) => !withoutScript.includes(n));
  const onlyWithout = withoutScript.filter((n) => !withScript.includes(n));
  results.globals.documentDiff = { onlyWithScript: onlyWith, onlyWithoutScript: onlyWithout };
  check('no-new-global-document', onlyWith.length === 1 && onlyWith[0] === BINDING && onlyWithout.length === 0);
  await plain.close();
  ctx.session = await openSession();
  await install(ctx.session);
  const from = ctx.session.messages.length;
  await ctx.session.send('Page.reload');
  await ctx.session.waitEnvelope(isHello('main'), 15_000, from);
  await ctx.session.waitEnvelope(isHello('isolated'), 5000, from);
}

async function waitLoaded(s) {
  const until = Date.now() + 30_000;
  await sleep(300);
  while (Date.now() < until) {
    const state = await readState(s).catch(() => null);
    if (state?.readyState === 'complete') return;
    await sleep(100);
  }
}

/** Czas łańcucha timerów na stronie (bez dławienia ok. 600 ms): dowód stanu dławienia w chwili pomiaru. */
async function timerDelay(s) {
  const value = await s.evaluate(TIMER_DELAY, { awaitPromise: true }).catch(() => null);
  return round(value);
}

/** Długo ukryte: granie w zminimalizowanym, `pause`, potem pauza, ping i `action`. */
async function longHidden() {
  const s = ctx.session;
  const iconic = await setWindow('hidden');
  const play = await ensurePlaying('hidden');
  const start = await readState(s);
  log(`long hidden: playing for ${LONG_HIDDEN_MS / 1000} s`);
  await waitWithLock(LONG_HIDDEN_MS);
  const end = await readState(s);
  const row = {
    hiddenPlayMs: LONG_HIDDEN_MS,
    iconic,
    notPlayingAtStart: play.notPlaying === true,
    positionMovedSeconds: round(end.position - start.position),
    stillPlaying: end.paused === false,
    timerDelayWhilePlayingMs: await timerDelay(s),
  };
  const run = await pauseRun('hidden', iconic, 'long-hidden');
  row.pause = { pass: run.pass, evaluateMs: run.evaluateMs, replyMs: run.replyMs, pausedEventMs: run.pausedEventMs, resumedViaForeground: run.resumedViaForeground };
  const playedThrough = !row.notPlayingAtStart && row.stillPlaying === true && Math.abs(row.positionMovedSeconds - LONG_HIDDEN_MS / 1000) <= LONG_HIDDEN_POSITION_TOLERANCE_SECONDS;
  check('long-hidden-pause', run.pass && playedThrough, { visibilityState: run.visibilityState, webdriver: run.webdriver, playedThrough }, 'T1');

  log(`long hidden: paused for ${LONG_HIDDEN_MS / 1000} s`);
  await waitWithLock(LONG_HIDDEN_MS);
  row.hiddenPausedMs = LONG_HIDDEN_MS;
  row.timerDelayWhilePausedMs = await timerDelay(s);
  const page = await readState(s);
  row.visibilityState = page.visibilityState;
  row.webdriver = page.webdriver;
  row.stayedPaused = page.paused === true;
  for (const candidate of ['T1', 'T2', 'T3']) {
    row[`ping${candidate}`] = await pings(s, candidate, 5);
    check('long-hidden-ping', pingsPassed(row[`ping${candidate}`]) && page.visibilityState === 'hidden' && page.webdriver === false && row.stayedPaused === true, {}, candidate);
  }
  const sent = await deliverVia(s, 'T1', 'action', { key: 'ok' });
  const ack = sent.result === 'handled' ? await s.waitEnvelope((e) => e.type === 'actionAck' && e.id === sent.id, 5000) : null;
  row.action = { result: sent.result, evaluateMs: round(sent.evaluateMs), replyMs: ack ? round(ack.at - sent.sentAt) : null };
  check('long-hidden-action', ack !== null, {}, 'T1');
  results.longHidden = row;
}

async function waitWithLock(ms) {
  const until = Date.now() + ms;
  while (Date.now() < until) {
    await sleep(Math.min(15_000, until - Date.now()));
    assertLockFree();
  }
}

/** Reconnect, ten sam dokument: zamknięcie gniazda, nowa sesja, instalacja bez nawigacji. */
async function reconnect() {
  const old = ctx.session;
  const staleContextId = old.t3ContextId;
  await old.close();
  await sleep(500);
  const s = await openSession();
  ctx.session = s;
  await install(s);
  await sleep(500);
  const row = {
    T1: await pings(s, 'T1', 5),
    T2: await pings(s, 'T2', 5),
    T3WithRememberedContext: await pings(s, 'T3', 5, { contextId: staleContextId }),
    secondHelloOnNewSession: false,
    t3ContextVisibleWithoutMemory: false,
  };
  await sleep(1500);
  row.secondHelloOnNewSession = s.messages.some((m) => m.envelope.type === 'hello');
  row.t3ContextVisibleWithoutMemory = s.t3ContextId !== null;
  const page = await readState(s);
  row.visibilityState = page.visibilityState;
  row.webdriver = page.webdriver;
  results.reconnect = row;
  check('reconnect', pingsPassed(row.T1) && page.webdriver === false, {}, 'T1');
  check('reconnect', pingsPassed(row.T2), { note: 'T2 po ponownym Runtime.addBinding' }, 'T2');
  check('reconnect', pingsPassed(row.T3WithRememberedContext), { note: 'contextId zapamiętany z poprzedniej sesji; adopcja go nie ma', contextVisibleWithoutMemory: row.t3ContextVisibleWithoutMemory }, 'T3');
}

/** `evaluate` tuż po `Page.navigate`: seria do `hello`, żeby trafić każdy moment przejścia. */
async function inNavigation(url) {
  const s = ctx.session;
  const attempts = [];
  for (let i = 0; i < 10; i++) {
    const from = s.messages.length;
    const navigation = s.send('Page.navigate', { url: typeof url === 'function' ? url(i) : url }).catch((e) => ({ errorText: scrub(e.message) }));
    const outcomes = {};
    let first = null;
    const until = Date.now() + 15_000;
    for (;;) {
      const sent = await deliverVia(s, 'T1', 'ping', null, { timeoutMs: 8000 });
      first ??= sent.result;
      outcomes[String(sent.result)] = (outcomes[String(sent.result)] ?? 0) + 1;
      if (Date.now() >= until || s.messages.slice(from).some((m) => isHello('main')(m.envelope))) break;
    }
    await navigation;
    const hello = await s.waitEnvelope(isHello('main'), 30_000, from);
    attempts.push({ first, outcomes, hello: hello !== null });
    await s.waitEnvelope(isHello('isolated'), 5000, from);
    await sleep(250);
  }
  const nulls = attempts.reduce((sum, a) => sum + (a.outcomes.null ?? 0), 0);
  results.inNavigation = { attempts, nullOutcomes: nulls };
  check('evaluate-in-navigation', nulls === 0 && attempts.every((a) => a.hello), { nullOutcomes: nulls }, 'T1');
}

/** Dokument bez PageRuntime: sesja bez skryptu przeładowuje, potem sesja jak przy adopcji pyta, a jeden reload naprawia. */
async function documentWithoutRuntime() {
  await ctx.session.close();
  const plain = await openSession();
  ctx.session = plain;
  await plain.send('Page.enable');
  await plain.send('Page.reload');
  await waitLoaded(plain);
  await plain.close();

  const adopted = await openSession();
  ctx.session = adopted;
  await install(adopted);
  await sleep(500);
  const asked = await deliverVia(adopted, 'T1', 'ping', null);
  const from = adopted.messages.length;
  await adopted.send('Page.reload');
  const hello = await adopted.waitEnvelope(isHello('main'), 30_000, from);
  await adopted.waitEnvelope(isHello('isolated'), 5000, from);
  const after = await pings(adopted, 'T1', 1);
  const page = await readState(adopted);
  results.documentWithoutRuntime = { before: asked.result, evaluateMs: round(asked.evaluateMs), helloAfterReload: hello !== null, after: after.outcomes, replied: after.replied, webdriver: page.webdriver };
  check('document-without-runtime', asked.result === null && hello !== null && pingsPassed(after) && page.webdriver === false, {}, 'T1');
}

/** Zajęty wątek strony: `evaluate` czeka na koniec pętli, więc host nie może na nim czekać. */
async function busyThread() {
  const s = ctx.session;
  await s.evaluate(`setTimeout(function () { var t = performance.now(); while (performance.now() - t < ${BUSY_LOOP_MS}) {} }, 0); 1`);
  const sent = await deliverVia(s, 'T1', 'ping', null);
  results.busyThread = { loopMs: BUSY_LOOP_MS, evaluateMs: round(sent.evaluateMs), result: sent.result };
  check('busy-thread', sent.result === 'handled' && sent.evaluateMs >= BUSY_LOOP_MS - 200, {}, 'T1');
}

/** Wspólna część: oba stany okna na grającym wideo, długo ukryte, reconnect. */
async function measureVideo(visibleIconic) {
  results.natives = JSON.parse(await ctx.session.evaluate(NATIVES));
  await pingRow('visible', visibleIconic);
  await pauseRow('visible', visibleIconic);
  const iconic = await setWindow('hidden');
  await ensurePlaying('hidden');
  await pingRow('hidden', iconic);
  await pauseRow('hidden', iconic);
  await longHidden();
  await reconnect();
}

async function measureLocal(base) {
  const s = ctx.session;
  const opened = await navigate(s, `${base}/plain`);
  results.hellosOnFirstDocument = opened;
  const iconic = await setWindow('visible');
  await documentGlobalsDiff();
  await pauseWithoutVideo();
  await navigate(ctx.session, `${base}/video`);
  await ctx.session.waitEnvelope(() => false, 500);
  await setWindow('visible');
  await measureVideo(iconic);
  await setWindow('visible');
  await navigate(ctx.session, `${base}/plain`);
  await busyThread();
  await inNavigation((i) => `${base}/plain?n=${i}`);
  await documentWithoutRuntime();
}

// ── Netflix ─────────────────────────────────────────────────────────────────

async function read(s) {
  try {
    const facts = JSON.parse(await s.evaluate(FACTS));
    return { facts, screen: screenOf(facts) };
  } catch {
    return null;
  }
}

/** Czeka, aż `/browse` przestanie być ekranem przejściowym (albo termin); zwraca ostatni odczyt. */
async function waitSettled(s, ms) {
  const until = Date.now() + ms;
  let last = null;
  while (Date.now() < until) {
    last = (await read(s)) ?? last;
    if (last && last.screen !== 'other' && !(last.screen === 'browse' && (await s.evaluate(FIRST_WATCH_LINK).catch(() => null)) === null)) return last;
    await sleep(1000);
  }
  return last;
}

/** Odtwarzanie do `MIN_PLAYED_SECONDS`: pozycja ma się ruszać, bo wstrzymany albo zawieszony odtwarzacz się nie liczy. */
async function waitPlayed(s) {
  const until = Date.now() + 180_000;
  let lastPlayCall = 0;
  let firstPosition = null;
  let last = null;
  while (Date.now() < until) {
    last = (await read(s)) ?? last;
    if (last) {
      if (['login', 'limit', 'error', 'profiles'].includes(last.screen)) return last;
      if (last.facts.visibility === 'hidden') {
        assertLockFree();
        windowCommand(ctx.dir, 'foreground');
      }
      if (last.screen === 'watch' && last.facts.hasVideo && last.facts.readyState >= 2) {
        firstPosition ??= last.facts.currentTime;
        if (last.facts.paused && Date.now() - lastPlayCall >= 5000) {
          await s.evaluate(VIDEO_PLAY).catch(() => {});
          lastPlayCall = Date.now();
        } else if (!last.facts.paused && last.facts.currentTime - firstPosition >= MIN_PLAYED_SECONDS) {
          return { ...last, played: true };
        }
      }
    }
    await sleep(1000);
  }
  return last;
}

async function measureNetflix() {
  const s = ctx.session;
  // Kolejność z planu: `/browse`, `/watch` w obu stanach, długo ukryte, reconnect, a dokument bez PageRuntime na `/browse`.
  let iconic = await setWindow('visible');
  const from = s.messages.length;
  await s.send('Page.navigate', { url: `${BASE_NETFLIX}/browse` });
  let reading = await waitSettled(s, 45_000);
  if (reading?.screen === 'profiles') {
    // Pierwszy wpis listy, jak w `tools/pause-measure.ps1`; nazwa profilu nie trafia do wyniku.
    if (!(await s.evaluate(CLICK_FIRST_PROFILE).catch(() => false))) throw new NotApplicable('profile-gate');
    await sleep(3000);
    reading = await waitSettled(s, 45_000);
  }
  if (!reading) throw new NotApplicable('page-unreadable');
  if (reading.screen === 'login') throw new NotApplicable('no-session');
  if (reading.screen === 'limit') throw new NotApplicable('limit');
  if (reading.screen === 'profiles') throw new NotApplicable('profile-gate');
  results.hellosOnBrowse = (await s.waitEnvelope(isHello('main'), 15_000, from)) !== null;
  const path = await s.evaluate(FIRST_WATCH_LINK).catch(() => null);
  if (!path) throw new NotApplicable(`no-title (${reading.screen})`);

  // `pause` bez wideo: billboard na `/browse` może mieć `<video>`, wtedy lista bez billboardu.
  let state = await readState(s);
  results.browseHadVideo = state.hasVideo;
  if (state.hasVideo) {
    await navigate(s, `${BASE_NETFLIX}/browse/my-list`);
    await sleep(3000);
    state = await readState(s);
  }
  if (state.hasVideo) check('pause-no-video', null, { note: 'strona ma <video>; dowód lokalny' }, 'T1');
  else await pauseWithoutVideo();

  const watchFrom = s.messages.length;
  await s.send('Page.navigate', { url: BASE_NETFLIX + path });
  const played = await waitPlayed(s);
  if (!played?.played) {
    throw new NotApplicable({ login: 'no-session', limit: 'limit', profiles: 'profile-gate', error: 'page-error' }[played?.screen] ?? 'no-playback');
  }
  await s.waitEnvelope(isHello('isolated'), 5000, watchFrom);
  iconic = await setWindow('visible');
  await measureVideo(iconic);

  await setWindow('visible');
  await navigate(ctx.session, `${BASE_NETFLIX}/browse`);
  await sleep(3000);
  await inNavigation(`${BASE_NETFLIX}/browse`);
  await sleep(3000);
  await documentWithoutRuntime();
}

// ── Decyzje ─────────────────────────────────────────────────────────────────

/** Reguły 1, 4 i 6 z Design Notes planu, policzone z pomiaru. */
function decide() {
  const failed = (candidate) => results.checks.filter((c) => c.pass === false && (!c.candidate || c.candidate === candidate)).map((c) => c.id);
  const passedRow = (candidate, id) => results.checks.some((c) => c.id === id && c.candidate === candidate && c.pass === true);
  const globalsClean = results.globals.helloCount > 0 && results.globals.nonEmptyDiffs.length === 0 && results.globals.webdriverTrue === 0;
  if (results.globals.helloCount > 0) check('no-new-global-script', globalsClean, { hellos: results.globals.helloCount, nonEmptyDiffs: results.globals.nonEmptyDiffs.length, webdriverTrue: results.globals.webdriverTrue });
  const candidates = {};
  for (const name of ['T1', 'T2', 'T3']) {
    const failures = failed(name);
    const complete = ['ping-visible', 'ping-hidden', 'long-hidden-ping', 'reconnect'].every((id) => passedRow(name, id));
    candidates[name] = { pass: failures.length === 0 && complete && globalsClean, failed: failures, complete };
  }
  const winner = ['T1', 'T2', 'T3'].find((name) => candidates[name].pass) ?? null;
  const pauseReplies = results.pauseRuns.filter((r) => typeof r.replyMs === 'number').map((r) => r.replyMs);
  // Reguła mówi o wszystkich przebiegach, więc liczą się też odpowiedzi na ping i `action`.
  const series = [...Object.values(results.ping).flatMap((row) => [row.T1, row.T2, row.T3]), results.longHidden?.pingT1, results.longHidden?.pingT2, results.longHidden?.pingT3, results.reconnect?.T1, results.reconnect?.T3WithRememberedContext];
  const otherReplies = [...series.map((row) => row?.replyMs?.max), results.longHidden?.action.replyMs, results.pauseNoVideo?.replyMs].filter((v) => typeof v === 'number');
  const timedOut = results.pauseRuns.filter((r) => r.timedOut).length;
  const replies = [...pauseReplies, ...otherReplies];
  const maxReplyMs = replies.length > 0 ? Math.max(...replies) : null;
  const threeTimes = maxReplyMs === null ? null : round(3 * maxReplyMs);
  const confirmationMs = threeTimes === null || timedOut > 0 ? null : (CONFIRMATION_STEPS_MS.find((step) => step >= threeTimes) ?? null);
  const healthyHandled = passedRow('T1', 'ping-visible') && passedRow('T1', 'ping-hidden');
  const noRuntimeNull = results.documentWithoutRuntime?.before === null && results.documentWithoutRuntime !== undefined;
  const navigationNeverNull = results.inNavigation?.nullOutcomes === 0;
  return {
    candidates,
    globalsClean,
    winner,
    pauseRuns: results.pauseRuns.length,
    timedOutRuns: timedOut,
    maxPauseReplyMs: pauseReplies.length > 0 ? Math.max(...pauseReplies) : null,
    maxReplyMs,
    threeTimesMaxReplyMs: threeTimes,
    confirmationMs,
    adoptionEvidence: { healthyHandled, noRuntimeNull, navigationNeverNull, sufficient: healthyHandled && noRuntimeNull && navigationNeverNull },
  };
}

// ── Warunki wejścia ─────────────────────────────────────────────────────────

const holder = lockHolder();
if (holder) refuse(`foreground.lock names a live owner (${holder})`);
if (powershell("@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count").stdout.trim() !== '0') refuse('MediaStation is running');
if (!existsSync(EDGE)) refuse('msedge.exe not found');
if (await fetch(`http://127.0.0.1:${CDP_PORT}/json/version`).then(() => true, () => false)) refuse(`port ${CDP_PORT} is in use`);
if (!LOCAL) {
  if (!existsSync(sourceProfile)) {
    console.log(JSON.stringify({ notApplicable: true, reason: 'no-netflix-profile' }, null, 2));
    process.exit(0);
  }
  if (profileHeld(sourceProfile)) refuse('profiles\\netflix is in use');
}

ctx.dir = mkdtempSync(join(tmpdir(), LOCAL ? 'transport-local-' : 'transport-netflix-'));
const args = [
  `--user-data-dir=${ctx.dir}`,
  `--remote-debugging-port=${CDP_PORT}`,
  '--no-first-run',
  '--no-default-browser-check',
  '--autoplay-policy=no-user-gesture-required',
  '--kiosk',
  ...(LOCAL ? [] : ['--mute-audio']),
  'about:blank',
];
results.edgeArgs = args.filter((a) => !a.startsWith('--user-data-dir'));

let server = null;
let base = null;
if (LOCAL) {
  server = createServer((req, res) => {
    const page = LOCAL_PAGES[new URL(req.url, 'http://local').pathname] ?? LOCAL_PAGES['/plain'];
    res.writeHead(200, { 'content-type': 'text/html', 'cache-control': 'no-store' });
    res.end(page);
  });
  await new Promise((resolve) => server.listen(0, '127.0.0.1', resolve));
  base = `http://127.0.0.1:${server.address().port}`;
}

let edge = null;
try {
  if (!LOCAL) copyProfile(ctx.dir);
  const env = { ...process.env };
  delete env.__COMPAT_LAYER;
  edge = spawn(EDGE, args, { env, stdio: 'ignore' });

  let target = null;
  for (let i = 0; i < 120 && !target; i++) {
    await sleep(500);
    target = await pageTarget().catch(() => null);
  }
  if (!target) throw new Error('no page target');
  results.product = (await (await fetch(`http://127.0.0.1:${CDP_PORT}/json/version`)).json()).Browser;
  ctx.endpoint = target.webSocketDebuggerUrl;
  ctx.session = await openSession();
  await install(ctx.session);
  if (LOCAL) await measureLocal(base);
  else await measureNetflix();
} catch (error) {
  if (error instanceof NotApplicable) {
    results.notApplicable = true;
    results.reason = error.message;
    results.repeatIn = 'wpis 7';
  } else {
    results.error = scrub(error.stack ?? error);
  }
} finally {
  results.decision = decide();
  results.checksFailed = results.checks.filter((c) => c.pass === false).map((c) => `${c.id}${c.candidate ? `:${c.candidate}` : ''}`);
  // `/browse` przed zamknięciem, żeby zamknięta przeglądarka nie trzymała ekranu planu.
  if (!LOCAL && edge && ctx.endpoint) {
    try {
      if (!ctx.session || ctx.session.closed) ctx.session = await openSession();
      results.leftOnBrowse = await ctx.session.send('Page.navigate', { url: `${BASE_NETFLIX}/browse` }, 10_000).then(() => true, () => false);
      await sleep(5000);
    } catch {
      results.leftOnBrowse = false;
    }
  }
  await ctx.session?.close().catch(() => {});
  if (edge) {
    spawnSync('taskkill', ['/PID', String(edge.pid), '/T'], { stdio: 'ignore' });
    await sleep(3000);
  }
  for (const line of powershell(`
    $dir = ${psLiteral(ctx.dir)}
    Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.Replace('"', '') -like "*--user-data-dir=$dir*" } | ForEach-Object { $_.ProcessId }
  `).stdout.split(/\r?\n/).filter(Boolean)) {
    spawnSync('taskkill', ['/PID', line.trim(), '/T', '/F'], { stdio: 'ignore' });
  }
  await sleep(1500);
  server?.close();
  server?.closeAllConnections();
  try {
    rmSync(ctx.dir, { recursive: true, force: true, maxRetries: 10, retryDelay: 1000 });
  } catch {
    // Kopia może mieć zalogowaną sesję Netflixa, więc wynik podaje, co usunąć ręcznie.
    results.profileCopyLeft = ctx.dir;
  }
}

results.finishedAt = new Date().toISOString();
let output = JSON.stringify(results, null, 2);
const privacyLeak = /\/watch\/\d|@/.test(output);
if (privacyLeak) {
  results.privacyScrubbed = true;
  output = scrub(JSON.stringify(results, null, 2));
}
console.log(output);

const t1Failed = results.checks.some((c) => c.pass === false && !['T2', 'T3'].includes(c.candidate));
const failedExit = results.error || results.profileCopyLeft || privacyLeak || t1Failed || (LOCAL && results.notApplicable);
process.exit(failedExit ? 1 : 0);
