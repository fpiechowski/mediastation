// Sonda kryterium 6 story 7.3 (DW-56, AD-5): co Netflix robi po cichym `Page.reload` na `/watch`, gdy okno jest
// zminimalizowane, a pauzę ustawiła sonda (`video.pause()`, bo krok `pause` produktu powstaje później). Nie jest kodem
// produktu i nie dotyka `profiles\netflix`: pracuje na kopii bez katalogów cache w katalogu tymczasowym, na porcie spoza
// AD-11, z flagami AD-1, `--kiosk` i `--mute-audio`. Odmawia (kod 2), gdy `foreground.lock` żyje, działa MediaStation albo
// profil jest zajęty. Brak sesji, ekran profili, `limit` albo brak odtwarzania dają `notApplicable` z powodem (kod 0).
// Bez `Runtime.enable`. Wynik: JSON na stdout, bez `/watch/<id>`, adresu e-mail i nazw profili.
import { spawn, spawnSync } from 'node:child_process';
import { existsSync, closeSync, mkdtempSync, openSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

const EDGE = 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const CDP_PORT = 9432;
const BASE = 'https://www.netflix.com';
const MIN_PLAYED_SECONDS = 30;
const SAMPLE_EVERY_MS = 5_000;
const SAMPLE_FOR_MS = 60_000;
const POSITION_TOLERANCE_SECONDS = 30;
const SW_SHOWMINNOACTIVE = 7;
const dataRoot = join(process.env.LOCALAPPDATA, 'MediaStation');
const sourceProfile = join(dataRoot, 'profiles', 'netflix');
const lockPath = join(dataRoot, 'pause-measure', 'foreground.lock');
// Te same katalogi co `$ExcludedProfileDirs` w `tools/pause-measure.ps1`.
const EXCLUDED_DIRS = ['Cache', 'Code Cache', 'GPUCache', 'CacheStorage', 'DawnCache', 'DawnGraphiteCache', 'DawnWebGPUCache', 'GraphiteDawnCache', 'ShaderCache', 'GrShaderCache', 'GPUPersistentCache', 'component_crx_cache', 'extensions_crx_cache'];
const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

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
const VIDEO_PLAY = `(function () { var v = document.querySelector('video'); if (!v) { return 'no-video'; } v.play().catch(function () {}); return 'play'; })()`;
const VIDEO_PAUSE = `(function () { var v = document.querySelector('video'); if (!v) { return 'no-video'; } v.pause(); return 'paused'; })()`;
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
    ws.addEventListener('message', (e) => {
      const m = JSON.parse(e.data);
      if (m.id && this.pending.has(m.id)) {
        const { resolve, reject } = this.pending.get(m.id);
        this.pending.delete(m.id);
        if (m.error) reject(new Error(m.error.message));
        else resolve(m.result);
      }
    });
    ws.addEventListener('close', () => {
      for (const { reject } of this.pending.values()) reject(new Error('cdp closed'));
      this.pending.clear();
    });
  }

  send(method, params = {}) {
    if (method === 'Runtime.enable') throw new Error('AD-1');
    const id = ++this.nextId;
    return new Promise((resolve, reject) => {
      this.pending.set(id, { resolve, reject });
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

/** Fakty i ekran; w trakcie nawigacji kontekst znika, więc błąd odczytu to `null`, a nie koniec sondy. */
async function read(cdp) {
  try {
    const facts = JSON.parse(await cdp.evaluate(FACTS));
    return { facts, screen: screenOf(facts) };
  } catch {
    return null;
  }
}

function powershell(script) {
  const encoded = Buffer.from(script, 'utf16le').toString('base64');
  return spawnSync('powershell.exe', ['-NoProfile', '-NonInteractive', '-EncodedCommand', encoded], { encoding: 'utf8', windowsHide: true });
}

function psLiteral(text) {
  return `'${text.replaceAll("'", "''")}'`;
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

function foregroundOrMinimize(dir, command) {
  // Okno jest szukane po profilu, bo msedge.exe może przekazać pracę innemu korzeniowi i zakończyć się.
  const result = powershell(`
    Add-Type -Namespace Dw56 -Name Native -MemberDefinition @'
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
      [void][Dw56.Native]::ShowWindow($window, ${SW_SHOWMINNOACTIVE})
    } else {
      [void][Dw56.Native]::ShowWindow($window, 9)
      [Dw56.Native]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero)
      [Dw56.Native]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
      [void][Dw56.Native]::SetForegroundWindow($window)
    }
    [Dw56.Native]::IsIconic($window)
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

async function target() {
  const list = await (await fetch(`http://127.0.0.1:${CDP_PORT}/json/list`)).json();
  return list.find((t) => t.type === 'page' && !t.url.startsWith('devtools://'));
}

/** Czeka, aż `/browse` przestanie być ekranem przejściowym (albo termin); zwraca ostatni odczyt. */
async function waitSettled(cdp, ms) {
  const until = Date.now() + ms;
  let last = null;
  while (Date.now() < until) {
    last = (await read(cdp)) ?? last;
    if (last && last.screen !== 'other' && !(last.screen === 'browse' && (await cdp.evaluate(FIRST_WATCH_LINK).catch(() => null)) === null)) return last;
    await sleep(1000);
  }
  return last;
}

function notApplicable(results, reason) {
  results.notApplicable = true;
  results.reason = reason;
  return results;
}

/** Odtwarzanie do `MIN_PLAYED_SECONDS`: pozycja ma się ruszać, bo wstrzymany albo zawieszony odtwarzacz się nie liczy. */
async function waitPlayed(cdp, dir) {
  const until = Date.now() + 180_000;
  let lastPlayCall = 0;
  let firstPosition = null;
  let last = null;
  while (Date.now() < until) {
    last = (await read(cdp)) ?? last;
    if (last) {
      if (['login', 'limit', 'error', 'profiles'].includes(last.screen)) return last;
      if (last.facts.visibility === 'hidden') foregroundOrMinimize(dir, 'foreground');
      if (last.screen === 'watch' && last.facts.hasVideo && last.facts.readyState >= 2) {
        firstPosition ??= last.facts.currentTime;
        if (last.facts.paused && Date.now() - lastPlayCall >= 5000) {
          await cdp.evaluate(VIDEO_PLAY).catch(() => {});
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

function sampleOf(reading, atSeconds) {
  if (!reading) return { atSeconds, unread: true };
  return {
    atSeconds,
    screen: reading.screen,
    hasVideo: reading.facts.hasVideo,
    paused: reading.facts.paused,
    currentTime: reading.facts.currentTime,
    readyState: reading.facts.readyState,
    visibilityState: reading.facts.visibility,
  };
}

async function measure(cdp, dir, results) {
  await cdp.send('Page.enable');
  await cdp.send('Page.navigate', { url: `${BASE}/browse` });
  let reading = await waitSettled(cdp, 45_000);
  if (reading?.screen === 'profiles') {
    // Pierwszy wpis listy, jak w `tools/pause-measure.ps1`; nazwa profilu nie trafia do wyniku.
    if (!(await cdp.evaluate(CLICK_FIRST_PROFILE).catch(() => false))) return notApplicable(results, 'profile-gate');
    await sleep(3000);
    reading = await waitSettled(cdp, 45_000);
  }

  if (!reading) return notApplicable(results, 'page-unreadable');
  if (reading.screen === 'login') return notApplicable(results, 'no-session');
  if (reading.screen === 'limit') return notApplicable(results, 'limit');
  if (reading.screen === 'profiles') return notApplicable(results, 'profile-gate');

  const path = await cdp.evaluate(FIRST_WATCH_LINK).catch(() => null);
  if (!path) return notApplicable(results, `no-title (${reading.screen})`);

  await cdp.send('Page.navigate', { url: BASE + path });
  const played = await waitPlayed(cdp, dir);
  if (!played?.played) {
    const reason = { login: 'no-session', limit: 'limit', profiles: 'profile-gate', error: 'page-error' }[played?.screen] ?? 'no-playback';
    return notApplicable(results, reason);
  }

  await cdp.evaluate(VIDEO_PAUSE);
  await sleep(1000);
  results.minimized = foregroundOrMinimize(dir, 'minimize');
  await sleep(2000);
  results.sampleBeforeReload = sampleOf(await read(cdp), 0);
  results.positionBefore = results.sampleBeforeReload.currentTime ?? null;
  if (results.minimized !== 'True' || results.sampleBeforeReload.paused !== true || results.sampleBeforeReload.visibilityState !== 'hidden') {
    return notApplicable(results, 'precondition-not-met');
  }

  await cdp.send('Page.reload');
  const started = Date.now();
  results.samples = [];
  while (Date.now() - started < SAMPLE_FOR_MS) {
    await sleep(SAMPLE_EVERY_MS);
    results.samples.push(sampleOf(await read(cdp), Math.round((Date.now() - started) / 1000)));
  }

  results.screenAfter = results.samples.at(-1)?.screen ?? null;
  const withVideo = results.samples.filter((s) => s.hasVideo && typeof s.currentTime === 'number');
  if (withVideo.length === 0) {
    // Bez wideo nie ma czego ocenić: to nie jest „nie wznowił”.
    results.resumedWithoutOk = null;
    results.positionAfter = null;
    results.positionKept = null;
    return notApplicable(results, ['limit', 'login', 'error', 'profiles'].includes(results.screenAfter) ? results.screenAfter : 'no-video-after-reload');
  }

  // Wznowienie to ruch pozycji między sąsiednimi próbkami z danymi, z których późniejsza gra: skok do zakładki to nie
  // odtwarzanie, a samo `paused: false` w ukrytym oknie niczego nie gra.
  results.resumedWithoutOk = results.samples.some((s, i) => {
    const previous = results.samples[i - 1];
    return i > 0 && previous.readyState >= 2 && s.readyState >= 2 && s.paused === false && s.currentTime - previous.currentTime >= 1;
  });
  results.anyNotPaused = withVideo.some((s) => s.paused === false);
  // Pierwsza próbka z danymi: późniejsza przy wznowieniu oddaliłaby się o czas samego odtwarzania.
  const settled = withVideo.find((s) => s.readyState >= 2 && s.currentTime > 0);
  results.positionAfter = settled?.currentTime ?? null;
  results.positionKept = results.positionBefore !== null && results.positionAfter !== null
    ? Math.abs(results.positionAfter - results.positionBefore) <= POSITION_TOLERANCE_SECONDS
    : null;
  return results;
}

// ── Warunki wejścia ─────────────────────────────────────────────────────────

const holder = lockHolder();
if (holder) refuse(`foreground.lock names a live owner (${holder})`);
if (powershell("@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count").stdout.trim() !== '0') refuse('MediaStation is running');
if (!existsSync(EDGE)) refuse('msedge.exe not found');
if (!existsSync(sourceProfile)) {
  console.log(JSON.stringify({ notApplicable: true, reason: 'no-netflix-profile' }, null, 2));
  process.exit(0);
}
if (profileHeld(sourceProfile)) refuse('profiles\\netflix is in use');

const copy = mkdtempSync(join(tmpdir(), 'dw56-netflix-'));
const args = [
  `--user-data-dir=${copy}`,
  `--remote-debugging-port=${CDP_PORT}`,
  '--no-first-run',
  '--no-default-browser-check',
  '--autoplay-policy=no-user-gesture-required',
  '--kiosk',
  '--mute-audio',
  'about:blank',
];
const results = { computer: process.env.COMPUTERNAME, edgeArgs: args.filter((a) => !a.startsWith('--user-data-dir')) };
let edge = null;
let cdp = null;
try {
  copyProfile(copy);
  const env = { ...process.env };
  delete env.__COMPAT_LAYER;
  edge = spawn(EDGE, args, { env, stdio: 'ignore' });

  let t = null;
  for (let i = 0; i < 120 && !t; i++) {
    await sleep(500);
    t = await target().catch(() => null);
  }
  if (!t) throw new Error('no page target');
  results.product = (await (await fetch(`http://127.0.0.1:${CDP_PORT}/json/version`)).json()).Browser;
  cdp = await Cdp.open(t.webSocketDebuggerUrl);
  foregroundOrMinimize(copy, 'foreground');
  await measure(cdp, copy, results);
} catch (error) {
  // Komunikat bez adresów: błąd może nieść URL strony.
  results.error = String(error).replace(/https?:\/\/\S+/g, '<url>');
} finally {
  // `/browse` przed zamknięciem, żeby zamknięta przeglądarka nie trzymała ekranu planu.
  if (cdp) {
    await cdp.send('Page.navigate', { url: `${BASE}/browse` }).catch(() => {});
    await sleep(5000);
    cdp.close();
  }
  if (edge) {
    spawnSync('taskkill', ['/PID', String(edge.pid), '/T'], { stdio: 'ignore' });
    await sleep(3000);
  }
  for (const line of powershell(`
    $dir = ${psLiteral(copy)}
    Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.Replace('"', '') -like "*--user-data-dir=$dir*" } | ForEach-Object { $_.ProcessId }
  `).stdout.split(/\r?\n/).filter(Boolean)) {
    spawnSync('taskkill', ['/PID', line.trim(), '/T', '/F'], { stdio: 'ignore' });
  }
  await sleep(1500);
  try {
    rmSync(copy, { recursive: true, force: true, maxRetries: 10, retryDelay: 1000 });
  } catch {
    // Kopia ma zalogowaną sesję Netflixa, więc wynik podaje, co usunąć ręcznie.
    results.profileCopyLeft = copy;
  }
}

console.log(JSON.stringify(results, null, 2));
process.exit(results.error || results.profileCopyLeft ? 1 : 0);
