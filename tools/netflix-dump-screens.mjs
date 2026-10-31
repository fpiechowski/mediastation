// Zrzut ekranów Netflixa do fixture'ów DOM (AD-13): powtarzalna sonda na wypadek zmiany DOM i hotfixu drivera. Nie jest kodem
// produktu i nie dotyka `profiles\netflix`: pracuje na kopii bez katalogów cache w katalogu tymczasowym, na porcie spoza AD-11,
// przez surowe CDP bez `Runtime.enable`. Surowe zrzuty mają dane konta, więc leżą poza repo, w
// `%LOCALAPPDATA%\MediaStation\logs\fixture-dump-<ts>`, a do repo trafia tylko wynik `web/scripts/sanitize-fixture.mjs`.
//
// Bez klawiszy i bez pierwszego planu: flaga `CalculateNativeWinOcclusion` należy do tej sondy, nie do produktu. W oknie
// zasłoniętym `visibilityState` to `hidden`, a odtwarzacz stoi w widoku ładowania ponad 120 s (pomiar 2026-10-31, UM760).
// Na `/watch` idzie tylko tytuł z karty `progress-card`, bo nowy tytuł trafiłby do historii konta. Bez takiej karty kroki `/watch`
// mają „nie dotyczy”. Wylogowanie (krok 13) czyści cookies wyłącznie tej kopii.
//
// Czeka na `foreground.lock`. Odmawia (kod 2), gdy działa MediaStation, profil jest zajęty albo port CDP już odpowiada. Brak sesji albo `limit` to kod 2
// z powodem, inny błąd to kod 1. Wynik: JSON na stdout, same nazwy kroków i liczby, bez tytułów, nazw profili i adresów.
//   node tools/netflix-dump-screens.mjs
import { spawn, spawnSync } from 'node:child_process';
import { closeSync, existsSync, mkdirSync, mkdtempSync, openSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';

const EDGE = 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const CDP_PORT = 9433;
const BASE = 'https://www.netflix.com';
const LOCK_WAIT_MS = 240 * 60_000;
const PAGE_WAIT_MS = 30_000;
const VIDEO_WAIT_MS = 60_000;
const SETTLE_MS = 2500;
const dataRoot = join(process.env.LOCALAPPDATA, 'MediaStation');
const sourceProfile = join(dataRoot, 'profiles', 'netflix');
const lockPath = join(dataRoot, 'pause-measure', 'foreground.lock');
// Te same katalogi co `$ExcludedProfileDirs` w `tools/pause-measure.ps1`.
const EXCLUDED_DIRS = ['Cache', 'Code Cache', 'GPUCache', 'CacheStorage', 'DawnCache', 'DawnGraphiteCache', 'DawnWebGPUCache', 'GraphiteDawnCache', 'ShaderCache', 'GrShaderCache', 'GPUPersistentCache', 'component_crx_cache', 'extensions_crx_cache'];
const sleep = (ms) => new Promise((done) => setTimeout(done, ms));

const SELECT = {
  gate: '[data-uia="profile-gate-screen"], [data-uia="profile-selector"]',
  tile: 'button[data-uia^="profile-selector+tile-"]',
  home: 'a[data-uia="nav-home"]',
  card: 'a[data-uia$="-card"]',
  progressCard: 'a[data-uia="progress-card"]',
  modal: '[data-uia="modal-motion-container-DETAIL_MODAL"]',
  close: '[data-uia="previewModal-closebtn"]',
  search: '[data-uia="search-page"]',
  watch: '[data-uia="watch-video"]',
  errorView: '.error-page, .nfp-fatal-error-view, .watch-video--error-view',
  login: 'input[data-uia="field-userLoginId"]',
};
const LIMIT_PATTERN = /too many (people|devices|screens)|more (devices|screens)|in use on (too many|another)|zbyt wiel\p{L}* (os|urządz|ekran)|zbyt dużo (os|urządz|ekran)|limit (ekran|urządze)/iu;

const exists = (selector) => `!!document.querySelector(${JSON.stringify(selector)})`;
const click = (selector) => `(()=>{const e=document.querySelector(${JSON.stringify(selector)});if(e)e.click();return !!e;})()`;
const jbvOf = (selector) => `(()=>{const a=document.querySelector(${JSON.stringify(selector)});return a?new URL(a.href).searchParams.get('jbv'):null;})()`;
const SNAPSHOT = `(()=>{const c=document.documentElement.cloneNode(true);c.querySelectorAll('script,noscript').forEach((e)=>e.remove());return c.outerHTML;})()`;
const ERROR_TEXT = `(()=>{const e=document.querySelector(${JSON.stringify(SELECT.errorView)});return e?e.textContent:'';})()`;
const VIDEO_READY = `(()=>{const v=document.querySelector('video');return !!v&&v.readyState>=2;})()`;
const VIDEO_PAUSE = `(()=>{const v=document.querySelector('video');if(v)v.pause();return !!v;})()`;
const FACTS = `JSON.stringify({visibility:document.visibilityState,video:!!document.querySelector('video'),cards:document.querySelectorAll(${JSON.stringify(SELECT.card)}).length,uia:document.querySelectorAll('[data-uia]').length})`;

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
        const { done, fail } = this.pending.get(message.id);
        this.pending.delete(message.id);
        if (message.error) fail(new Error(message.error.message));
        else done(message.result);
      }
    });
    ws.addEventListener('close', () => {
      for (const { fail } of this.pending.values()) fail(new Error('cdp closed'));
      this.pending.clear();
    });
  }

  send(method, params = {}) {
    if (method === 'Runtime.enable') throw new Error('AD-1');
    const id = ++this.nextId;
    return new Promise((done, fail) => {
      this.pending.set(id, { done, fail });
      this.ws.send(JSON.stringify({ id, method, params }));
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

class NotApplicable extends Error {}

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
  // Wzorzec z gwiazdką dopasuje też `profiles\netflix-*`, więc działająca kopia kontroli daje odmowę, a nie zły zrzut.
  // Nieudany odczyt procesów też znaczy „zajęty”.
  const ids = profileProcessIds(dir);
  return ids === null || ids.length > 0;
}

/** Wolny, gdy pliku nie ma albo nazywa martwy `pid` (AGENTS.md); nieczytelny plik to zapis w toku. */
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
  return list.find((target) => target.type === 'page' && !target.url.startsWith('devtools://'));
}

/** W trakcie nawigacji kontekst znika, więc błąd odczytu to `null`, a nie koniec sondy. */
async function read(cdp, expression) {
  try {
    return await cdp.evaluate(expression);
  } catch {
    return null;
  }
}

async function waitFor(cdp, expression, ms = PAGE_WAIT_MS) {
  const until = Date.now() + ms;
  while (Date.now() < until) {
    if (await read(cdp, expression)) return true;
    await sleep(250);
  }
  return false;
}

/** Zapis jednego kroku: HTML i zrzut ekranu poza repo, na wyjście tylko liczby. */
async function dump(cdp, outDir, step, results) {
  await sleep(SETTLE_MS);
  const html = await cdp.evaluate(SNAPSHOT);
  writeFileSync(join(outDir, `${step}.html`), html, 'utf8');
  const shot = await cdp.send('Page.captureScreenshot', { format: 'png' });
  writeFileSync(join(outDir, `${step}.png`), Buffer.from(shot.data, 'base64'));
  const facts = JSON.parse(await cdp.evaluate(FACTS));
  results.steps.push({ step, htmlBytes: Buffer.byteLength(html), ...facts });
}

async function go(cdp, path) {
  await cdp.send('Page.navigate', { url: BASE + path });
  await sleep(500);
}

async function stopOnLimit(cdp) {
  if (LIMIT_PATTERN.test((await read(cdp, ERROR_TEXT)) ?? '')) throw new NotApplicable('limit');
}

async function capture(cdp, outDir, results) {
  await cdp.send('Page.enable');
  await go(cdp, '/browse');

  const entered = await waitFor(cdp, `${exists(SELECT.gate)}||${exists(SELECT.home)}||${exists(SELECT.login)}||${exists(SELECT.errorView)}`);
  if (!entered) throw new NotApplicable('page-unreadable');
  if (await read(cdp, exists(SELECT.login))) throw new NotApplicable('no-session');
  await stopOnLimit(cdp);
  await dump(cdp, outDir, '01-entry', results);

  // Pierwszy klik zaraz po pojawieniu się bramki bywa bez skutku (`tools/check-netflix-dpad.ps1`), stąd kilka prób.
  for (let i = 0; i < 8 && (await read(cdp, exists(SELECT.gate))); i++) {
    await read(cdp, click(SELECT.tile));
    if (await waitFor(cdp, exists(SELECT.home), 8000)) break;
  }
  if (!(await waitFor(cdp, exists(SELECT.card)))) throw new NotApplicable('no-cards');
  await stopOnLimit(cdp);
  await dump(cdp, outDir, '02-browse', results);

  const progressJbv = await read(cdp, jbvOf(SELECT.progressCard));
  const anyJbv = progressJbv ?? (await read(cdp, jbvOf(SELECT.card)));
  results.progressCard = progressJbv !== null;

  await read(cdp, click(results.progressCard ? SELECT.progressCard : SELECT.card));
  if (await waitFor(cdp, exists(SELECT.modal))) await dump(cdp, outDir, '03-modal', results);
  await read(cdp, click(SELECT.close));
  await sleep(1500);
  await dump(cdp, outDir, '04-browse-after-modal', results);

  if (anyJbv !== null) {
    await go(cdp, `/title/${anyJbv}`);
    await waitFor(cdp, exists(SELECT.modal));
    await dump(cdp, outDir, '05-title-url', results);
  }

  await go(cdp, '/search?q=a');
  await waitFor(cdp, exists(SELECT.search));
  await waitFor(cdp, exists(SELECT.card), 10_000);
  await dump(cdp, outDir, '06-search-results', results);

  for (const [step, path] of [['07-genre', '/browse/genre/83'], ['08-mylist', '/browse/my-list'], ['20-latest', '/latest'], ['21-games', '/games']]) {
    await go(cdp, path);
    await waitFor(cdp, exists(SELECT.home));
    await waitFor(cdp, exists(SELECT.card), 10_000);
    await dump(cdp, outDir, step, results);
  }

  await go(cdp, '/definitely-not-a-page');
  await waitFor(cdp, exists(SELECT.errorView));
  await dump(cdp, outDir, '10-unknown-path', results);

  await go(cdp, '/watch/1');
  await waitFor(cdp, exists(SELECT.errorView));
  await dump(cdp, outDir, '11-watch-bad-id', results);

  await go(cdp, '/title/1');
  await waitFor(cdp, exists(SELECT.home));
  await dump(cdp, outDir, '12-title-bad-id', results);

  if (progressJbv === null) {
    results.watch = 'not applicable: no progress-card, so no title starts';
  } else {
    await go(cdp, `/watch/${progressJbv}`);
    if (await waitFor(cdp, VIDEO_READY, VIDEO_WAIT_MS)) {
      await dump(cdp, outDir, '22-watch-playing', results);
      await read(cdp, VIDEO_PAUSE);
      await dump(cdp, outDir, '23-watch-paused', results);
      results.watch = 'dumped';
    } else {
      await stopOnLimit(cdp);
      await dump(cdp, outDir, '22-watch-loading', results);
      results.watch = 'no video ready in time; dumped the loading view';
    }
  }

  // `/browse` przed wylogowaniem: zamknięta przeglądarka nie trzyma ekranu planu.
  await go(cdp, '/browse');
  await waitFor(cdp, exists(SELECT.home));
  if (resolve(cdp.profile).toLowerCase() === resolve(sourceProfile).toLowerCase()) throw new Error('refusing to clear cookies of the real profile');
  await cdp.send('Network.clearBrowserCookies');
  await go(cdp, '/browse');
  await waitFor(cdp, exists(SELECT.login));
  await dump(cdp, outDir, '13-signed-out', results);
}

// ── Warunki wejścia ─────────────────────────────────────────────────────────

const lockDeadline = Date.now() + LOCK_WAIT_MS;
while (lockHolder()) {
  if (Date.now() >= lockDeadline) refuse('foreground.lock still held after 240 minutes');
  await sleep(15_000);
}
if (powershell("@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count").stdout.trim() !== '0') refuse('MediaStation is running');
if (!existsSync(EDGE)) refuse('msedge.exe not found');
if (!existsSync(sourceProfile)) refuse('no profiles\\netflix to copy');
if (profileHeld(sourceProfile)) refuse('profiles\\netflix is in use');
// Przeglądarka już na tym porcie byłaby sterowana przez sondę i straciłaby cookies.
const portAnswers = await fetch(`http://127.0.0.1:${CDP_PORT}/json/version`, { signal: AbortSignal.timeout(2000) }).then(() => true, () => false);
if (portAnswers) refuse(`port ${CDP_PORT} already answers CDP`);

const stamp = new Date().toISOString().replace(/[-:]/g, '').replace('T', '-').slice(0, 15);
const outDir = join(dataRoot, 'logs', `fixture-dump-${stamp}`);
mkdirSync(outDir, { recursive: true });
const copy = mkdtempSync(join(tmpdir(), 'netflix-dump-'));
const args = [
  `--user-data-dir=${copy}`,
  `--remote-debugging-port=${CDP_PORT}`,
  '--no-first-run',
  '--no-default-browser-check',
  '--autoplay-policy=no-user-gesture-required',
  '--disable-features=CalculateNativeWinOcclusion',
  '--kiosk',
  '--mute-audio',
  'about:blank',
];
const results = { computer: process.env.COMPUTERNAME, outDir, steps: [] };
let exitCode = 0;
let edge = null;
let cdp = null;
try {
  copyProfile(copy);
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
  cdp = await Cdp.open(target.webSocketDebuggerUrl);
  cdp.profile = copy;
  await capture(cdp, outDir, results);
} catch (error) {
  // Komunikat bez adresów: błąd może nieść URL strony.
  const reason = String(error.message ?? error).replace(/https?:\/\/\S+/g, '<url>');
  if (error instanceof NotApplicable) {
    results.notApplicable = reason;
    exitCode = 2;
  } else {
    results.error = reason;
    exitCode = 1;
  }
} finally {
  if (cdp) cdp.close();
  if (edge) {
    spawnSync('taskkill', ['/PID', String(edge.pid), '/T'], { stdio: 'ignore' });
    await sleep(3000);
  }
  for (const id of profileProcessIds(copy) ?? []) spawnSync('taskkill', ['/PID', id, '/T', '/F'], { stdio: 'ignore' });
  await sleep(1500);
  try {
    rmSync(copy, { recursive: true, force: true, maxRetries: 10, retryDelay: 1000 });
  } catch {
    // Kopia ma zalogowaną sesję Netflixa, więc wynik podaje, co usunąć ręcznie.
    results.profileCopyLeft = copy;
    exitCode = exitCode === 0 ? 1 : exitCode;
  }
}

console.log(JSON.stringify(results, null, 2));
process.exit(exitCode);
