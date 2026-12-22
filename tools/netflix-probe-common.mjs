// Shared parts of the live Netflix probes (`netflix-watch-panel-probe.mjs` from ticket 12.9, `netflix-watch-bar-probe.mjs` from
// ticket 13.1): the refusals, the profile copy and the Edge start and stop, the page functions that spy on events and
// send untrusted ones, and the rule for the position to come back to (DW-180). Not product code. A probe never touches
// `profiles\netflix`: it works on a copy without caches in a temp folder, on a port outside AD-11, over the raw CDP client of `cdp.mjs` in the
// mode `account-manual`: no `Runtime.enable` and no `Input.*` (the rule in `Cdp.send`, AD-1, AD-19).
// A probe on the account refuses to run outside `tools/live-run.ps1` (ticket 6.13, AD-21): `runnerRefusal` gives `not-under-runner` when
// MS_FOREGROUND_LOCK_OWNER is not set, unless a person passes `--manual`. An agent does not pass `--manual`.
import { spawn, spawnSync } from 'node:child_process';
import { closeSync, existsSync, mkdtempSync, openSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { Cdp, selectPageTarget } from './cdp.mjs';
import { EDGE, EXCLUDED_DIRS, copyServiceProfile, dataRoot, sourceProfile } from './service-profile.mjs';

// The copy of the profile and its constants are in `service-profile.mjs` (AD-19, ticket 12); the probes still import them from here.
export { EDGE, EXCLUDED_DIRS, dataRoot, sourceProfile };
export const BASE = 'https://www.netflix.com';
export const PAGE_WAIT_MS = 30_000;
export const VIDEO_WAIT_MS = 60_000;
export const lockPath = join(dataRoot, 'pause-measure', 'foreground.lock');
export const LIMIT_PATTERN = /too many (people|devices|screens)|more (devices|screens)|in use on (too many|another)|zbyt wiel\p{L}* (os|urządz|ekran)|zbyt dużo (os|urządz|ekran)|limit (ekran|urządze)/iu;
export const sleep = (ms) => new Promise((done) => setTimeout(done, ms));

// ── Page functions, evaluated as `(${fn})(arg)`: each one is self-contained ─

export function installSpy() {
  if (window.__msProbeSpy) return true;
  const log = [];
  const types = ['click', 'mousedown', 'mouseup', 'pointerdown', 'pointerup', 'mouseover', 'mouseout', 'mouseenter', 'mouseleave', 'pointerover', 'pointerout', 'pointerenter', 'pointerleave', 'mousemove', 'pointermove', 'keydown', 'keyup', 'focusin', 'focusout'];
  for (const type of types) {
    window.addEventListener(
      type,
      (event) => {
        const target = event.target;
        const uia = target && target.closest ? (target.closest('[data-uia]')?.getAttribute('data-uia') ?? null) : null;
        // A running number per entry: the log drops its oldest entries, so an index into it would drift.
        log.push({ seq: ++window.__msProbeSpy.seq, type, trusted: event.isTrusted, uia, key: event.key ?? null, ms: Math.round(performance.now()) });
        if (log.length > 600) log.shift();
      },
      true,
    );
  }
  window.__msProbeSpy = { log, seq: 0, mark: 0 };
  return true;
}

export function takeEvents() {
  const probe = window.__msProbeSpy;
  if (!probe) return null;
  const slice = probe.log.filter((entry) => entry.seq > probe.mark);
  probe.mark = probe.seq;
  return slice;
}

export function uiaCounts() {
  const counts = {};
  for (const element of document.querySelectorAll('[data-uia]')) {
    const uia = element.getAttribute('data-uia');
    counts[uia] = (counts[uia] ?? 0) + 1;
  }
  return counts;
}

// The new `data-uia` after an action, and an outline of the smallest element holding all of them that is not the player itself.
export function describeNew(before) {
  const after = {};
  for (const element of document.querySelectorAll('[data-uia]')) {
    const uia = element.getAttribute('data-uia');
    after[uia] = (after[uia] ?? 0) + 1;
  }
  const added = Object.keys(after).filter((uia) => (before[uia] ?? 0) < after[uia]);
  const removed = Object.keys(before).filter((uia) => (after[uia] ?? 0) < before[uia]);
  const nodes = added.flatMap((uia) => Array.from(document.querySelectorAll(`[data-uia="${CSS.escape(uia)}"]`)));
  let root = nodes[0] ?? null;
  while (root && !nodes.every((node) => root.contains(node))) root = root.parentElement;
  const style = (element) => {
    const s = getComputedStyle(element);
    return { bg: s.backgroundColor, color: s.color, overflowX: s.overflowX, overflowY: s.overflowY, position: s.position, opacity: s.opacity, visibility: s.visibility, radius: s.borderRadius, weight: s.fontWeight, display: s.display };
  };
  const outline = (element, depth) => {
    const r = element.getBoundingClientRect();
    const attrs = {};
    for (const { name, value } of element.attributes) if (name === 'data-uia' || name === 'role' || name === 'tabindex' || name === 'type' || name.startsWith('aria-')) attrs[name] = name === 'aria-label' ? value.slice(0, 40) : value;
    const own = Array.from(element.childNodes).filter((node) => node.nodeType === 3).map((node) => node.nodeValue.trim()).join(' ').slice(0, 40);
    const entry = { tag: element.localName, attrs, cls: (element.getAttribute('class') ?? '').slice(0, 80), text: own, rect: [Math.round(r.x), Math.round(r.y), Math.round(r.width), Math.round(r.height)], scroll: element.scrollHeight > element.clientHeight + 1 ? [element.scrollTop, element.scrollHeight, element.clientHeight] : null, style: style(element) };
    if (depth < 14 && element.children.length > 0) entry.children = Array.from(element.children).slice(0, 40).map((child) => outline(child, depth + 1));
    return entry;
  };
  return { added, removed, root: root ? outline(root, 0) : null, rootUia: root?.getAttribute('data-uia') ?? null };
}

// Handler names of React props on an element and its ancestors, and whether a handler's source reads `isTrusted`.
export function handlers(selector) {
  const element = document.querySelector(selector);
  if (!element) return null;
  const out = [];
  for (let node = element, depth = 0; node && depth < 8; node = node.parentElement, depth++) {
    const key = Object.keys(node).find((name) => name.startsWith('__reactProps'));
    if (!key) continue;
    const props = node[key] ?? {};
    const names = Object.keys(props).filter((name) => /^on[A-Z]/.test(name) && typeof props[name] === 'function');
    if (names.length === 0) continue;
    out.push({ depth, uia: node.getAttribute('data-uia'), tag: node.localName, handlers: names.map((name) => ({ name, readsTrusted: String(props[name]).includes('isTrusted') })) });
  }
  return out;
}

// Untrusted events on one element. `at` is a point in client coordinates (default: the centre of the element). `held` says the primary
// button is down for the moves (`buttons: 1`), as in a drag after `pointerdown`; a plain hover or wake has `buttons: 0`.
export function dispatch({ selector, kinds, at, held = false }) {
  const element = selector === ':active' ? document.activeElement ?? document.body : document.querySelector(selector);
  if (!element) return false;
  const r = element.getBoundingClientRect();
  const point = { clientX: Math.round(at ? at.x : r.x + r.width / 2), clientY: Math.round(at ? at.y : r.y + r.height / 2), bubbles: true, cancelable: true, composed: true, view: window };
  for (const kind of kinds) {
    if (kind === 'click()') element.click();
    else if (kind === 'focus()') element.focus();
    else if (kind.startsWith('key:')) {
      const [, type, key] = kind.split(':');
      element.dispatchEvent(new KeyboardEvent(type, { key, code: key === ' ' ? 'Space' : key, bubbles: true, cancelable: true, composed: true }));
    } else if (kind.startsWith('pointer')) element.dispatchEvent(new PointerEvent(kind, { ...point, bubbles: !kind.endsWith('enter') && !kind.endsWith('leave'), pointerType: 'mouse', isPrimary: true, button: kind === 'pointermove' ? -1 : 0, buttons: kind === 'pointerdown' || (held && kind === 'pointermove') ? 1 : 0 }));
    else element.dispatchEvent(new MouseEvent(kind, { ...point, bubbles: !kind.endsWith('enter') && !kind.endsWith('leave'), button: 0, buttons: kind === 'mousedown' || (held && kind === 'mousemove') ? 1 : 0 }));
  }
  return true;
}

export function pauseVideo() {
  const video = document.querySelector('video');
  if (video && !video.paused) video.pause();
  return video ? video.paused : null;
}

// The seek API of the player model, in milliseconds.
export function seekTo(ms) {
  try {
    const player = window.netflix.appContext.state.playerApp.getAPI().videoPlayer;
    const ids = player.getAllPlayerSessionIds();
    player.getVideoPlayerBySessionId(ids.find((id) => id.indexOf('watch') === 0) || ids[0]).seek(ms);
    return true;
  } catch {
    return false;
  }
}

export const SNAPSHOT = `(()=>{const c=document.documentElement.cloneNode(true);c.querySelectorAll('script,noscript').forEach((e)=>e.remove());return c.outerHTML;})()`;
export const call = (fn, arg) => `(${fn.toString()})(${arg === undefined ? '' : JSON.stringify(arg)})`;
export const exists = (selector) => `!!document.querySelector(${JSON.stringify(selector)})`;

// The probe cannot measure here for a reason that is not an error (exit code 2).
export class NotApplicable extends Error {}

export async function read(cdp, expression) {
  try {
    return await cdp.evaluate(expression);
  } catch {
    return null;
  }
}

export async function waitFor(cdp, expression, ms = PAGE_WAIT_MS) {
  const until = Date.now() + ms;
  while (Date.now() < until) {
    if (await read(cdp, expression)) return true;
    await sleep(250);
  }
  return false;
}

// ── Refusals, profile copy, Edge ────────────────────────────────────────────

export function powershell(script) {
  const encoded = Buffer.from(script, 'utf16le').toString('base64');
  return spawnSync('powershell.exe', ['-NoProfile', '-NonInteractive', '-EncodedCommand', encoded], { encoding: 'utf8', windowsHide: true });
}

const psLiteral = (text) => `'${text.replaceAll("'", "''")}'`;

export function profileProcessIds(dir) {
  const result = powershell(`
    $dir = ${psLiteral(dir)}
    Get-CimInstance Win32_Process -Filter "Name='msedge.exe' OR Name='chrome.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.Replace('"', '') -like "*--user-data-dir=$dir*" } | ForEach-Object { $_.ProcessId }
  `);
  if (result.status !== 0) return null;
  return result.stdout.split(/\r?\n/).map((line) => line.trim()).filter(Boolean);
}

export function profileHeld(dir) {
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

// The pid in MS_FOREGROUND_LOCK_OWNER (6.12, AD-21): the live-run script sets it for the checks it runs, so a lock that names the script
// is its own and not a reason to wait. Only a positive int32 without spaces counts (`^[1-9][0-9]{0,9}$`, at most 2147483647); any other
// value is as good as none. The same rule is in `Get-ForegroundLockEnvOwner` of MediaStation.Checks.psm1. Read at the time of the call.
export function lockOwnerEnv(env = process.env) {
  const value = env.MS_FOREGROUND_LOCK_OWNER;
  if (typeof value !== 'string' || !/^[1-9][0-9]{0,9}$/.test(value)) return 0;
  const owner = Number(value);
  return owner <= 2147483647 ? owner : 0;
}

// Who holds `foreground.lock` (DW-213, one rule for every probe): null when the file is gone, names a dead `pid` or names the pid in
// MS_FOREGROUND_LOCK_OWNER (the live run, 6.12); `'unreadable'` for a file that does not parse or has no `pid` (a write in progress);
// else the `pid` as a string. The rule stays strict on purpose: no 5 s grace for an unreadable file (it stays held, also with the
// variable) and no check of the start time against `startedAt` (8.11 kept the behaviour of the probes).
export function lockHolder(path = lockPath) {
  if (!existsSync(path)) return null;
  let record = null;
  try {
    record = JSON.parse(readFileSync(path, 'utf8').replace(/^\uFEFF/, ''));
  } catch {
    return 'unreadable';
  }
  if (!record?.pid) return 'unreadable';
  const owner = lockOwnerEnv();
  if (owner !== 0 && Number(record.pid) === owner) return null;
  try {
    process.kill(record.pid, 0);
    return String(record.pid);
  } catch (error) {
    return error.code === 'EPERM' ? String(record.pid) : null;
  }
}

// AD-21 (only through the script, ticket 6.13): `null` when a probe on the account may run, else `'not-under-runner'`. It may run when
// MS_FOREGROUND_LOCK_OWNER holds a pid (`tools/live-run.ps1` sets it for what it runs; the rule of the value is `lockOwnerEnv`, so the liveness of
// the pid does not matter) or when a person passes `--manual`. A probe has no self-test mode. The same rule is in `Get-RunnerRefusal` of
// MediaStation.Checks.psm1 (one table, `tools/fixtures/runner-refusal-cases.json`). `env` and `argv` are parameters for the test.
export function runnerRefusal({ env = process.env, argv = process.argv } = {}) {
  if (argv.includes('--manual')) return null;
  return lockOwnerEnv(env) > 0 ? null : 'not-under-runner';
}

// An unreadable lock or one without a pid counts as held, so a probe that refuses on it refuses.
export const lockHeld = (path = lockPath) => lockHolder(path) !== null;

export function refuse(reason) {
  console.log(JSON.stringify({ refused: true, reason }, null, 2));
  process.exit(2);
}

// Code 2 with the reason when something blocks the probe: no live-run script (AD-21), lock, MediaStation, Edge, source profile in use, the port answering.
export async function refuseOnBlocks(port) {
  const why = runnerRefusal();
  if (why) refuse(why);
  if (lockHeld()) refuse('foreground.lock is held');
  if (powershell("@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count").stdout.trim() !== '0') refuse('MediaStation is running');
  if (!existsSync(EDGE)) refuse('msedge.exe not found');
  if (!existsSync(sourceProfile)) refuse('no profiles\\netflix to copy');
  if (profileHeld(sourceProfile)) refuse('profiles\\netflix is in use');
  const portAnswers = await fetch(`http://127.0.0.1:${port}/json/version`, { signal: AbortSignal.timeout(2000) }).then(() => true, () => false);
  if (portAnswers) refuse(`port ${port} already answers CDP`);
}

// The wait for the page target of a probe (DW-409, DW-468). The choice is `selectPageTarget` of `cdp.mjs`, the one rule of the tools (AD-19);
// no probe has a filter of its own. It asks `/json/list` every `stepMs` for at most `tries` tries. An Edge that does not answer yet, a
// list with no page and a list that `selectPageTarget` refuses are the next try, not an error. `stopped()` true before a try ends the wait
// with `null` (the caller reads its own reason, such as `spawnError`). After the last try it throws `no page target after <n> tries: <reason>`;
// the reason is the last failed try as `pageTargetReason` gives it: the refusal of `selectPageTarget` or the error of the fetch, with no
// text of the reply and no address. The test on the table `fixtures/cdp-targets.json` is in `netflix-probe-common.test.mjs` (AD-19, DW-468).
export async function waitForPageTarget(port, { tries = 120, stepMs = 500, fetchList = (url) => fetch(url).then((reply) => reply.json()), stopped = () => false } = {}) {
  let reason = 'no try';
  for (let i = 0; i < tries; i++) {
    if (stopped()) return null;
    await sleep(stepMs);
    try {
      return selectPageTarget(await fetchList(`http://127.0.0.1:${port}/json/list`));
    } catch (error) {
      reason = pageTargetReason(error);
    }
  }
  throw new Error(`no page target after ${tries} tries: ${reason}`);
}

// The reason of a failed try of `waitForPageTarget`, with no text of the reply and no address of a page (7.3 review). A reply that is no
// JSON is named only, because its `SyntaxError` quotes the body. An address in another message is replaced by `<address>`. The
// `cause.code` of a failed fetch (such as `ECONNREFUSED`) is added, because the message of the fetch is only `fetch failed`.
export function pageTargetReason(error) {
  if (error instanceof SyntaxError) return 'the reply of /json/list is no JSON';
  const message = String(error?.message ?? error).replace(/\b[a-z][a-z0-9+.-]*:\/\/\S*/gi, '<address>');
  return error?.cause?.code ? `${message} (${error.cause.code})` : message;
}

// The page target of a probe session (DW-468, 7.3 review): `waitForPageTarget` that a start error of Edge (`session.spawnError`) stops. The
// start error comes before `no page target`, also when it arrives during the last try. `options` go to `waitForPageTarget` (the tests give
// `fetchList`, `tries` and `stepMs`); `stopped` is always the start error.
export async function waitForSessionTarget(port, session, options = {}) {
  const target = await waitForPageTarget(port, { ...options, stopped: () => Boolean(session.spawnError) }).catch((error) => {
    if (session.spawnError) return null;
    throw error;
  });
  if (session.spawnError) throw new Error(`msedge.exe did not start: ${session.spawnError.code ?? session.spawnError.message}`);
  if (!target) throw new Error('no page target: the wait was stopped');
  return target;
}

export const stampNow = () => new Date().toISOString().replace(/[-:]/g, '').replace('T', '-').slice(0, 15);

// A copy of the profile without caches, Edge on it (kiosk, muted, no foreground) and a CDP client on its page. `session.copy` is the
// temp folder. On a failure the caller still calls `stopSession` with what `startSession` left in `session`.
export async function startSession(port, prefix, session) {
  session.copy = mkdtempSync(join(tmpdir(), prefix));
  copyServiceProfile(sourceProfile, session.copy);
  const args = [`--user-data-dir=${session.copy}`, `--remote-debugging-port=${port}`, '--no-first-run', '--no-default-browser-check', '--autoplay-policy=no-user-gesture-required', '--disable-features=CalculateNativeWinOcclusion', '--kiosk', '--mute-audio', 'about:blank'];
  const env = { ...process.env };
  delete env.__COMPAT_LAYER;
  session.edge = spawn(EDGE, args, { env, stdio: 'ignore' });
  // Without a listener a failed spawn is an uncaught exception, and the caller's `finally` (which removes the copy) does not run.
  session.edge.on('error', (error) => {
    session.spawnError = error;
  });
  // The rule of the target is `selectPageTarget` (DW-468); a start error of Edge ends the wait and comes before `no page target`.
  const target = await waitForSessionTarget(port, session);
  session.product = (await (await fetch(`http://127.0.0.1:${port}/json/version`)).json()).Browser;
  session.cdp = await Cdp.open(target.webSocketDebuggerUrl, 'account-manual');
  return session.cdp;
}

// Closes the client, ends Edge and its children, removes the copy. Returns false when the copy could not be removed.
export async function stopSession(session) {
  if (session.cdp) session.cdp.close();
  if (session.edge) {
    spawnSync('taskkill', ['/PID', String(session.edge.pid), '/T'], { stdio: 'ignore' });
    await sleep(3000);
  }
  if (!session.copy) return true;
  for (const id of profileProcessIds(session.copy) ?? []) spawnSync('taskkill', ['/PID', id, '/T', '/F'], { stdio: 'ignore' });
  await sleep(1500);
  try {
    rmSync(session.copy, { recursive: true, force: true, maxRetries: 10, retryDelay: 1000 });
    return true;
  } catch {
    return false;
  }
}

// ── The page of /browse, as the probes enter it ─────────────────────────────

export const GATE = '[data-uia="profile-gate-screen"], [data-uia="profile-selector"]';
export const GATE_TILE = 1;
export const GATE_CLICKS = 8;
export const GATE_CLICK_MS = 8000;

// Opens /browse and returns the `jbv` of the first `progress-card` and of all of them. By default it never chooses a profile (the 12.9 rule: the first tile
// could be another member's or a kids profile, whose history the title would reach). With `passGate` it passes the gate on the profile
// copy like `Wait-Browse` in `tools/check-netflix-pause.ps1`: tile `GATE_TILE`, at most `GATE_CLICKS` clicks `GATE_CLICK_MS` apart (the
// first click right after the gate appears did nothing when measured); fewer tiles, or a gate after the last click, is `NotApplicable`.
// The log gets a line per click, without account data. Anything else that stops the probe is `NotApplicable`. `waitMs`, `clickMs` and
// `stepMs` are the page wait, the time between gate clicks and the poll step; only the tests change them.
export async function openBrowse(cdp, { passGate = false, log = () => {}, waitMs = PAGE_WAIT_MS, clickMs = GATE_CLICK_MS, stepMs = 500 } = {}) {
  await cdp.send('Page.enable');
  await cdp.send('Page.navigate', { url: `${BASE}/browse` });
  await sleep(stepMs);
  if (!(await waitFor(cdp, `${exists(GATE)}||${exists('a[data-uia="nav-home"]')}||${exists('input[data-uia="field-userLoginId"]')}`, waitMs))) {
    // A limit screen has none of these markers: give its own reason.
    if (LIMIT_PATTERN.test((await read(cdp, 'document.body?document.body.innerText:""')) ?? '')) throw new NotApplicable('limit');
    throw new NotApplicable('page-unreadable');
  }
  let clicks = 0;
  let nextClick = Date.now();
  let deadline = Date.now() + waitMs;
  for (;;) {
    if (await read(cdp, exists('input[data-uia="field-userLoginId"]'))) throw new NotApplicable('no-session');
    if (LIMIT_PATTERN.test((await read(cdp, 'document.body?document.body.innerText:""')) ?? '')) throw new NotApplicable('limit');
    if (await read(cdp, exists('a[data-uia="progress-card"]'))) break;
    const tiles = await read(cdp, `document.querySelectorAll('button[data-uia^="profile-selector+tile-"]').length`);
    if (tiles > 0 || (await read(cdp, exists(GATE)))) {
      if (!passGate) throw new NotApplicable('profile gate');
      // The gate container can be there before its tiles are drawn: wait for them until the deadline.
      if ((tiles ?? 0) === 0 && Date.now() <= deadline) {
        await sleep(stepMs);
        continue;
      }
      if (Date.now() >= nextClick) {
        if ((tiles ?? 0) <= GATE_TILE) throw new NotApplicable(`profile gate has ${tiles ?? 0} tiles, so no tile ${GATE_TILE}`);
        if (clicks >= GATE_CLICKS) throw new NotApplicable(`profile gate still showing after ${GATE_CLICKS} clicks`);
        await read(cdp, `(()=>{const b=document.querySelectorAll('button[data-uia^="profile-selector+tile-"]')[${GATE_TILE}];if(b)b.click();return !!b;})()`);
        clicks++;
        log(`gate click ${clicks}`);
        nextClick = Date.now() + clickMs;
        deadline = Date.now() + waitMs;
      }
    }
    if (Date.now() > deadline) throw new NotApplicable('no progress-card, so no title starts');
    await sleep(stepMs);
  }
  const jbvs = await read(cdp, `Array.from(document.querySelectorAll('a[data-uia="progress-card"]')).map((a)=>new URL(a.href).searchParams.get('jbv')).filter(Boolean)`);
  if (!jbvs || jbvs.length === 0) throw new NotApplicable('no progress-card id');
  return { jbv: jbvs[0], jbvs, gateClicks: clicks };
}

// ── The position to come back to (DW-180) ───────────────────────────────────

// Read on /browse, before the navigation: the bookmark of the title in the page model (seconds) and its length. The model keeps one
// entry per video in `models.graphql.data`, keyed `Movie:{"videoId":<id>}`, `Episode:{"videoId":<id>}` or `Show:{"videoId":<id>}`
// (found live, 2026-11-27). A `progress-card` of a series carries the id of the show: its `currentEpisode.__ref` points at the entry of
// the episode that `/watch/<show id>` starts, and that entry has the bookmark.
export function resumeFromModel(jbv) {
  try {
    const data = window.netflix.appContext.state.model.models.graphql.data;
    for (const key of Object.keys(data)) {
      if (!/^(Movie|Episode|Show):/.test(key) || !key.endsWith(`"videoId":${jbv}}`)) continue;
      let entry = data[key];
      const ref = entry?.currentEpisode?.__ref;
      if (typeof ref === 'string' && data[ref]) entry = data[ref];
      const position = entry?.bookmark?.position;
      const durationS = typeof entry?.runtimeSec === 'number' ? entry.runtimeSec : null;
      // Below 1 s the title was never started (no place to come back to); within 120 s of the end the probe's play phases can reach the
      // credits and the next-episode countdown. Both count as no bookmark, so the caller takes the next card.
      if (typeof position !== 'number' || position < 1) continue;
      if (durationS !== null && durationS - position < 120) continue;
      // The id of the entry that holds the bookmark: the episode that `/watch/<jbv>` starts (DW-364).
      const idKey = entry !== data[key] ? ref : key;
      const idMatch = /"videoId":(\d+)\}$/.exec(idKey);
      return { source: 'model', beforeNavS: position, durationS, viaShow: entry !== data[key], videoId: idMatch ? idMatch[1] : null };
    }
  } catch {
    // no model: the caller refuses
  }
  return null;
}

// The player starts a few seconds before the bookmark of the model (measured 2026-11-27: bookmark 294 s, start 288.29 s, and `seek(294000)`
// lands on 288.29 s again: the player snaps to the point before the request). So the tolerance is wide enough for that and still far
// below a title that starts somewhere else.
export const RESUME_TOLERANCE_S = 15;
// The seek back must land this close to the position the title had when it started.
export const RESUME_END_TOLERANCE_S = 2;
// How far before the requested point a seek can land (measured 2.1-5.7 s), for the check where the start of the player is no guide.
export const RESUME_SNAP_S = 8;

// The rule for both probes: the point is read before `Page.navigate` to `/watch`. Once the title plays, the player position is compared
// with it. `targetS` is where the probe seeks back to at the end: the point from before the navigation; `atLoadS` is where the player put
// the title, which is where the same seek lands. A mismatch is `NotApplicable` (the title did not start where the account was), and the
// caller still seeks back to `targetS`.
//
// DW-364: `playingId` is the id the player reports once the title plays (`playingVideoId`). When it is known and differs from the id of
// the bookmark entry (`before.videoId`), another video started: `videoId.check` is `other`, the rule is a mismatch and `otherVideo`
// tells `seekBackAndVerify` to only pause, because the bookmark is not that video's. `same` is a match; with either id unknown the
// check is `unknown` and the ±`RESUME_TOLERANCE_S` rule decides alone, as before. The ids name a title: `redactVideoId` takes them
// out before a rule goes to a result file.
export function resumeRule(before, atLoadS, playingId = null) {
  const rule = { source: before.source, beforeNavS: before.beforeNavS, atLoadS, targetS: before.beforeNavS, toleranceS: RESUME_TOLERANCE_S, mismatch: false };
  rule.offsetS = typeof atLoadS === 'number' ? Math.round((atLoadS - before.beforeNavS) * 100) / 100 : null;
  const expected = typeof before.videoId === 'string' && before.videoId !== '' ? before.videoId : null;
  const playing = typeof playingId === 'string' && playingId !== '' ? playingId : null;
  const check = expected === null || playing === null ? 'unknown' : expected === playing ? 'same' : 'other';
  rule.videoId = { expected, playing, check };
  rule.otherVideo = check === 'other';
  rule.mismatch = rule.otherVideo || typeof atLoadS !== 'number' || Math.abs(atLoadS - before.beforeNavS) > RESUME_TOLERANCE_S;
  return rule;
}

// The rule for a result file: `videoId` keeps only its `check`.
export function redactVideoId(rule) {
  if (rule.videoId) rule.videoId = { check: rule.videoId.check };
  return rule;
}

// The id of the player's `watch` session (DW-364), as `$TitleIdExpression` in `tools/check-netflix-pause.ps1` reads it (12.4, live): a
// number becomes a string, two different ids are none, no API or an empty id is null. A page function.
export function playingVideoId() {
  let found = null;
  try {
    const player = window.netflix.appContext.state.playerApp.getAPI().videoPlayer;
    for (const session of player.getAllPlayerSessionIds()) {
      if (typeof session !== 'string' || session.indexOf('watch') !== 0) continue;
      const movie = player.getVideoPlayerBySessionId(session)?.getMovieId?.();
      const id = typeof movie === 'number' ? String(movie) : typeof movie === 'string' && movie.trim() !== '' ? movie : null;
      if (id === null) continue;
      if (found !== null && found !== id) {
        found = null;
        break;
      }
      found = id;
    }
  } catch {
    found = null;
  }
  return found;
}

// The expression that is true only on `watch` with a video: on /browse the billboard has a `<video>` of its own.
export const ON_WATCH_WITH_VIDEO = "/\\/watch\\//.test(location.pathname)&&!!document.querySelector('video')";

// At the end of a probe: pause, seek to `targetS`, wait, read the position. When the title started at its position (no mismatch, start
// not after the target), `endOk` is true within `RESUME_END_TOLERANCE_S` of `atLoadS`, where the same seek lands. Otherwise (a mismatch,
// or a start after the target) the end must be in [`targetS` - `RESUME_SNAP_S`, `targetS` + `RESUME_END_TOLERANCE_S`]. A seek that was
// not sent is never ok. When the title never played (`atLoadS` is not a number) the player is only paused: it is still where the account
// put it, and a seek could move another title. Returns false when there was no seek: no target, no position, or no video on `watch`.
export async function seekBackAndVerify(cdp, resume, settleMs = 3000) {
  if (!resume || typeof resume.targetS !== 'number') return false;
  if (!(await read(cdp, ON_WATCH_WITH_VIDEO))) return false;
  await read(cdp, call(pauseVideo));
  if (resume.otherVideo) {
    resume.seekSkipped = 'another video than the one with the bookmark started, so it was only paused (DW-364)';
    return false;
  }
  if (typeof resume.atLoadS !== 'number') {
    resume.seekSkipped = 'the title never played, so it was only paused';
    return false;
  }
  resume.seekSent = (await read(cdp, call(seekTo, Math.round(resume.targetS * 1000)))) === true;
  await sleep(settleMs);
  const end = await read(cdp, `(()=>{const v=document.querySelector('video');return v?Math.round(v.currentTime*100)/100:null;})()`);
  resume.endS = end;
  const fromStart = !resume.mismatch && resume.atLoadS <= resume.targetS + RESUME_END_TOLERANCE_S;
  const near = typeof end !== 'number' ? false : fromStart ? Math.abs(end - resume.atLoadS) <= RESUME_END_TOLERANCE_S : end >= resume.targetS - RESUME_SNAP_S && end <= resume.targetS + RESUME_END_TOLERANCE_S;
  resume.endOk = resume.seekSent && near;
  return true;
}

// Between /browse and /watch: the first `progress-card` title whose model has a bookmark. A title without one (a new one, or one with no
// position in the model) has no position to come back to, so it is skipped; none at all refuses.
export async function readResumeBefore(cdp, jbvs) {
  for (const jbv of Array.isArray(jbvs) ? jbvs : [jbvs]) {
    const before = await read(cdp, call(resumeFromModel, jbv));
    if (before) return { jbv, ...before };
  }
  throw new NotApplicable('no progress-card title has a bookmark in the page model on /browse, so no position to come back to (DW-180)');
}
