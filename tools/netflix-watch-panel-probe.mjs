// Probe of the audio and subtitle panel of the Netflix player (ticket 12.9, EXPERIENCE W1-W10, DW-159): does the panel open and
// close from page events the driver can make (all `isTrusted: false`, AD-1 sends no key but `Space`, `ArrowLeft`, `ArrowRight`),
// what its DOM looks like, the background under its items for the ring variant (DESIGN `focus-ring-injected-inset`), and whether a
// ring or a scroll inside it moves the page. Not product code, and it never touches `profiles\netflix`: like
// `tools/netflix-dump-screens.mjs` it works on a copy without caches in a temp folder, on a port outside AD-11, over raw CDP without
// `Runtime.enable`, with `CalculateNativeWinOcclusion` off instead of the foreground. Raw evidence (HTML, screenshots, item text) has
// account data, so it goes to `%LOCALAPPDATA%\MediaStation\logs\watch-panel-probe-<ts>`, outside the repo.
//
// The account: only the title of a `progress-card` starts (already in its history), by address, and only without the profile gate (it
// never chooses a profile). The probe pauses it as soon as it plays, plays it again for the openers tried on a playing video (a few
// seconds each) and pauses it once the panel is open; at the end, also after a failure, the player is paused and seeks back to the
// position it started at, which the probe reads only once the title plays (it may be before the resume point, DW-168). Besides reads it
// plays, pauses and seeks the video and sends untrusted events through `Runtime.evaluate`. It never clicks an item of the panel, so the
// audio and subtitle choice of the account stays as it is (the choice belongs to the epic's acceptance, J5).
//
// Refuses (code 2) like the dump probe: MediaStation running, profile in use, port answering, `foreground.lock` held. No session or
// `limit` is code 2 with a reason, another error code 1. Output: JSON on stdout without titles or addresses.
//   node tools/netflix-watch-panel-probe.mjs
import { spawn, spawnSync } from 'node:child_process';
import { closeSync, existsSync, mkdirSync, mkdtempSync, openSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

const EDGE = 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const CDP_PORT = 9434;
const BASE = 'https://www.netflix.com';
const PAGE_WAIT_MS = 30_000;
const VIDEO_WAIT_MS = 60_000;
// The audio and subtitle panel of the player, as `PANEL` in web/page/drivers/netflix/watch-dom.ts (DW-213).
const PANEL = '[data-uia="selector-audio-subtitle"]';
const dataRoot = join(process.env.LOCALAPPDATA, 'MediaStation');
const sourceProfile = join(dataRoot, 'profiles', 'netflix');
const lockPath = join(dataRoot, 'pause-measure', 'foreground.lock');
const EXCLUDED_DIRS = ['Cache', 'Code Cache', 'GPUCache', 'CacheStorage', 'DawnCache', 'DawnGraphiteCache', 'DawnWebGPUCache', 'GraphiteDawnCache', 'ShaderCache', 'GrShaderCache', 'GPUPersistentCache', 'component_crx_cache', 'extensions_crx_cache'];
const sleep = (ms) => new Promise((done) => setTimeout(done, ms));
const LIMIT_PATTERN = /too many (people|devices|screens)|more (devices|screens)|in use on (too many|another)|zbyt wiel\p{L}* (os|urządz|ekran)|zbyt dużo (os|urządz|ekran)|limit (ekran|urządze)/iu;

// ── Page functions, evaluated as `(${fn})(arg)` ─────────────────────────────

function installSpy() {
  if (window.__msPanelProbe) return true;
  const log = [];
  const types = ['click', 'mousedown', 'mouseup', 'pointerdown', 'pointerup', 'mouseover', 'mouseout', 'mouseenter', 'mouseleave', 'pointerover', 'pointerout', 'pointerenter', 'pointerleave', 'mousemove', 'pointermove', 'keydown', 'keyup', 'focusin', 'focusout'];
  for (const type of types) {
    window.addEventListener(
      type,
      (event) => {
        const target = event.target;
        const uia = target && target.closest ? (target.closest('[data-uia]')?.getAttribute('data-uia') ?? null) : null;
        // A running number per entry: the log drops its oldest entries, so an index into it would drift.
        log.push({ seq: ++window.__msPanelProbe.seq, type, trusted: event.isTrusted, uia, key: event.key ?? null, ms: Math.round(performance.now()) });
        if (log.length > 600) log.shift();
      },
      true,
    );
  }
  window.__msPanelProbe = { log, seq: 0, mark: 0 };
  return true;
}

function takeEvents() {
  const probe = window.__msPanelProbe;
  if (!probe) return null;
  const slice = probe.log.filter((entry) => entry.seq > probe.mark);
  probe.mark = probe.seq;
  return slice;
}

function uiaCounts() {
  const counts = {};
  for (const element of document.querySelectorAll('[data-uia]')) {
    const uia = element.getAttribute('data-uia');
    counts[uia] = (counts[uia] ?? 0) + 1;
  }
  return counts;
}

function playerState() {
  const video = document.querySelector('video');
  const button = document.querySelector('[data-uia="control-audio-subtitle"]');
  const rect = (element) => {
    if (!element) return null;
    const r = element.getBoundingClientRect();
    return { x: Math.round(r.x), y: Math.round(r.y), w: Math.round(r.width), h: Math.round(r.height) };
  };
  return {
    paused: video ? video.paused : null,
    t: video ? Math.round(video.currentTime * 100) / 100 : null,
    readyState: video ? video.readyState : null,
    scrollTop: document.scrollingElement ? document.scrollingElement.scrollTop : null,
    video: rect(video),
    player: rect(document.querySelector('[data-uia="watch-video"]')),
    button: button ? { rect: rect(button), visibility: getComputedStyle(button).visibility, opacity: getComputedStyle(button).opacity, ariaExpanded: button.getAttribute('aria-expanded'), ariaHaspopup: button.getAttribute('aria-haspopup') } : null,
    active: document.activeElement ? (document.activeElement.getAttribute('data-uia') ?? document.activeElement.localName) : null,
    visibility: document.visibilityState,
    hasFocus: document.hasFocus(),
  };
}

// The new `data-uia` after an action, and an outline of the smallest element holding all of them that is not the player itself.
function describeNew(before) {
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
function handlers(selector) {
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

function dispatch({ selector, kinds }) {
  const element = selector === ':active' ? document.activeElement ?? document.body : document.querySelector(selector);
  if (!element) return false;
  const r = element.getBoundingClientRect();
  const at = { clientX: Math.round(r.x + r.width / 2), clientY: Math.round(r.y + r.height / 2), bubbles: true, cancelable: true, composed: true, view: window };
  for (const kind of kinds) {
    if (kind === 'click()') element.click();
    else if (kind === 'focus()') element.focus();
    else if (kind.startsWith('key:')) {
      const [, type, key] = kind.split(':');
      element.dispatchEvent(new KeyboardEvent(type, { key, code: key === ' ' ? 'Space' : key, bubbles: true, cancelable: true, composed: true }));
    } else if (kind.startsWith('pointer')) element.dispatchEvent(new PointerEvent(kind, { ...at, bubbles: !kind.endsWith('enter') && !kind.endsWith('leave'), pointerType: 'mouse', isPrimary: true }));
    else element.dispatchEvent(new MouseEvent(kind, { ...at, bubbles: !kind.endsWith('enter') && !kind.endsWith('leave') }));
  }
  return true;
}

// Items of the panel: what the driver would ring. Text is the raw label, kept outside the repo only.
function panelItems(rootSelector) {
  const root = document.querySelector(rootSelector);
  if (!root) return null;
  const candidates = Array.from(root.querySelectorAll('li, [role="option"], [role="menuitemradio"], [role="radio"], [role="button"], button, [data-uia*="item"]'));
  const clipOf = (element) => {
    for (let node = element.parentElement; node && node !== document.body; node = node.parentElement) {
      const s = getComputedStyle(node);
      if (s.overflowX !== 'visible' || s.overflowY !== 'visible') {
        const r = node.getBoundingClientRect();
        return { uia: node.getAttribute('data-uia'), tag: node.localName, overflow: `${s.overflowX}/${s.overflowY}`, rect: [Math.round(r.x), Math.round(r.y), Math.round(r.width), Math.round(r.height)], scroll: [node.scrollTop, node.scrollHeight, node.clientHeight] };
      }
    }
    return null;
  };
  const bgUnder = (element) => {
    for (let node = element; node; node = node.parentElement) {
      const bg = getComputedStyle(node).backgroundColor;
      if (bg && bg !== 'transparent' && !/rgba\([^)]*,\s*0\)$/.test(bg)) return { bg, uia: node.getAttribute('data-uia'), tag: node.localName, opacity: getComputedStyle(node).opacity };
    }
    return null;
  };
  return candidates.map((element) => {
    const r = element.getBoundingClientRect();
    const attrs = {};
    for (const { name, value } of element.attributes) if (name === 'data-uia' || name === 'role' || name === 'tabindex' || name.startsWith('aria-')) attrs[name] = name === 'aria-label' ? value.slice(0, 40) : value;
    const s = getComputedStyle(element);
    return { tag: element.localName, attrs, text: (element.textContent ?? '').trim().slice(0, 40), rect: [Math.round(r.x), Math.round(r.y), Math.round(r.width), Math.round(r.height)], radius: s.borderRadius, weight: s.fontWeight, color: s.color, bgUnder: bgUnder(element), clip: clipOf(element), hasSvg: element.querySelector('svg') !== null };
  });
}

function ring({ selector, index, css }) {
  const element = document.querySelectorAll(selector)[index];
  if (!element) return false;
  if (css === null) element.style.removeProperty('box-shadow');
  else element.style.setProperty('box-shadow', css, 'important');
  return true;
}

function scrollTest({ selector }) {
  const items = document.querySelectorAll(selector);
  const last = items[items.length - 1];
  if (!last) return null;
  let box = last.parentElement;
  while (box && box !== document.body && !(box.scrollHeight > box.clientHeight + 1 && /auto|scroll/.test(getComputedStyle(box).overflowY))) box = box.parentElement;
  const page = () => ({ doc: document.scrollingElement.scrollTop, video: Math.round(document.querySelector('video')?.getBoundingClientRect().y ?? -1), player: Math.round(document.querySelector('[data-uia="watch-video"]')?.getBoundingClientRect().y ?? -1) });
  const result = { box: box && box !== document.body ? { uia: box.getAttribute('data-uia'), tag: box.localName, scroll: [box.scrollTop, box.scrollHeight, box.clientHeight] } : null, before: page() };
  const start = box && box !== document.body ? box.scrollTop : 0;
  last.scrollIntoView({ block: 'nearest', inline: 'nearest' });
  result.nearest = { ...page(), box: box && box !== document.body ? box.scrollTop : null };
  last.scrollIntoView({ block: 'center', inline: 'nearest' });
  result.center = { ...page(), box: box && box !== document.body ? box.scrollTop : null };
  if (box && box !== document.body) box.scrollTop = start;
  document.scrollingElement.scrollTop = result.before.doc;
  result.restored = page();
  return result;
}

function pauseVideo() {
  const video = document.querySelector('video');
  if (video && !video.paused) video.pause();
  return video ? video.paused : null;
}

function seekTo(ms) {
  try {
    const player = window.netflix.appContext.state.playerApp.getAPI().videoPlayer;
    const ids = player.getAllPlayerSessionIds();
    player.getVideoPlayerBySessionId(ids.find((id) => id.indexOf('watch') === 0) || ids[0]).seek(ms);
    return true;
  } catch {
    return false;
  }
}

const SNAPSHOT = `(()=>{const c=document.documentElement.cloneNode(true);c.querySelectorAll('script,noscript').forEach((e)=>e.remove());return c.outerHTML;})()`;
const call = (fn, arg) => `(${fn.toString()})(${arg === undefined ? '' : JSON.stringify(arg)})`;

// ── CDP ─────────────────────────────────────────────────────────────────────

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
    if (method === 'Runtime.enable' || method.startsWith('Input.')) throw new Error('AD-1: the probe sends no input and never Runtime.enable');
    const id = ++this.nextId;
    return new Promise((done, fail) => {
      this.pending.set(id, { done, fail });
      this.ws.send(JSON.stringify({ id, method, params }));
    });
  }

  async evaluate(expression) {
    const reply = await this.send('Runtime.evaluate', { expression, returnByValue: true });
    if (reply.exceptionDetails) throw new Error(`page evaluate failed: ${reply.exceptionDetails.exception?.description?.slice(0, 200) ?? ''}`);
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

// As netflix-dump-screens.mjs: an unreadable lock or one without a pid counts as held, so the probe refuses.
function lockHeld() {
  if (!existsSync(lockPath)) return false;
  let record = null;
  try {
    record = JSON.parse(readFileSync(lockPath, 'utf8').replace(/^\uFEFF/, ''));
  } catch {
    return true;
  }
  if (!record?.pid) return true;
  try {
    process.kill(record.pid, 0);
    return true;
  } catch (error) {
    return error.code === 'EPERM';
  }
}

function refuse(reason) {
  console.log(JSON.stringify({ refused: true, reason }, null, 2));
  process.exit(2);
}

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

const exists = (selector) => `!!document.querySelector(${JSON.stringify(selector)})`;

// ── Measurement ─────────────────────────────────────────────────────────────

const OPENERS = [
  { name: 'click()', selector: '[data-uia="control-audio-subtitle"]', kinds: ['click()'] },
  { name: 'hover', selector: '[data-uia="control-audio-subtitle"]', kinds: ['pointerover', 'pointerenter', 'mouseover', 'mouseenter', 'pointermove', 'mousemove'] },
  { name: 'focus+Enter', selector: '[data-uia="control-audio-subtitle"]', kinds: ['focus()', 'key:keydown:Enter', 'key:keyup:Enter'] },
  { name: 'pointer-sequence', selector: '[data-uia="control-audio-subtitle"]', kinds: ['pointerover', 'pointerenter', 'mouseover', 'mouseenter', 'pointerdown', 'mousedown', 'pointerup', 'mouseup', 'click'] },
];

async function shot(cdp, outDir, name) {
  const image = await cdp.send('Page.captureScreenshot', { format: 'png' });
  writeFileSync(join(outDir, `${name}.png`), Buffer.from(image.data, 'base64'));
}

async function attempt(cdp, outDir, results, label, opener) {
  const before = await cdp.evaluate(call(uiaCounts));
  await read(cdp, call(takeEvents));
  const sent = await cdp.evaluate(call(dispatch, { selector: opener.selector, kinds: opener.kinds }));
  await sleep(1500);
  const change = await cdp.evaluate(call(describeNew, before));
  const state = await cdp.evaluate(call(playerState));
  const events = await read(cdp, call(takeEvents));
  await shot(cdp, outDir, label);
  const record = { label, opener: opener.name, sent, added: change.added, removed: change.removed, rootUia: change.rootUia, state, events: (events ?? []).map((e) => `${e.type}${e.trusted ? '+T' : ''}@${e.uia ?? '-'}${e.key ? `:${e.key}` : ''}`) };
  results.attempts.push(record);
  writeFileSync(join(outDir, `${label}.outline.json`), JSON.stringify(change, null, 2), 'utf8');
  return { record, change };
}

async function close(cdp, outDir, results, label, panelSelector) {
  const closers = [
    { name: 'Escape on active', selector: ':active', kinds: ['key:keydown:Escape', 'key:keyup:Escape'] },
    { name: 'click() again', selector: '[data-uia="control-audio-subtitle"]', kinds: ['click()'] },
    { name: 'leave', selector: panelSelector, kinds: ['pointerout', 'pointerleave', 'mouseout', 'mouseleave'] },
    { name: 'leave button', selector: '[data-uia="control-audio-subtitle"]', kinds: ['pointerout', 'pointerleave', 'mouseout', 'mouseleave'] },
  ];
  for (const closer of closers) {
    await read(cdp, call(takeEvents));
    const sent = await read(cdp, call(dispatch, { selector: closer.selector, kinds: closer.kinds }));
    await sleep(1200);
    const open = await read(cdp, exists(panelSelector));
    const events = await read(cdp, call(takeEvents));
    results.closes.push({ label, closer: closer.name, sent, stillOpen: open, state: await read(cdp, call(playerState)), events: (events ?? []).map((e) => `${e.type}${e.trusted ? '+T' : ''}@${e.uia ?? '-'}${e.key ? `:${e.key}` : ''}`) });
    if (!open) {
      await shot(cdp, outDir, `${label}-closed`);
      return closer.name;
    }
  }
  return null;
}

async function measure(cdp, outDir, results) {
  await cdp.send('Page.enable');
  await cdp.send('Page.navigate', { url: `${BASE}/browse` });
  await sleep(500);
  if (!(await waitFor(cdp, `${exists('[data-uia="profile-gate-screen"], [data-uia="profile-selector"]')}||${exists('a[data-uia="nav-home"]')}||${exists('input[data-uia="field-userLoginId"]')}`))) throw new NotApplicable('page-unreadable');
  if (await read(cdp, exists('input[data-uia="field-userLoginId"]'))) throw new NotApplicable('no-session');
  // The probe never chooses a profile: the first tile could be another member's or a kids profile, whose history the title would reach.
  if (await read(cdp, exists('[data-uia="profile-gate-screen"], [data-uia="profile-selector"]'))) throw new NotApplicable('profile gate');
  if (!(await waitFor(cdp, exists('a[data-uia="progress-card"]')))) throw new NotApplicable('no progress-card, so no title starts');
  const jbv = await read(cdp, `(()=>{const a=document.querySelector('a[data-uia="progress-card"]');return a?new URL(a.href).searchParams.get('jbv'):null;})()`);
  if (!jbv) throw new NotApplicable('no progress-card id');

  await cdp.send('Page.navigate', { url: `${BASE}/watch/${jbv}` });
  await sleep(500);
  if (!(await waitFor(cdp, `(()=>{const v=document.querySelector('video');return !!v&&v.readyState>=2;})()`, VIDEO_WAIT_MS))) {
    if (LIMIT_PATTERN.test((await read(cdp, 'document.body?document.body.innerText:""')) ?? '')) throw new NotApplicable('limit');
    throw new NotApplicable('no video ready in time');
  }
  await cdp.evaluate(call(installSpy));
  // The position to come back to: read once the title plays, because right after `readyState` 2 it can still be before the resume point.
  if (!(await waitFor(cdp, `(()=>{const v=document.querySelector('video');return !!v&&!v.paused&&v.currentTime>0.5;})()`, 15_000))) throw new NotApplicable('not playing');
  const start = await cdp.evaluate(call(playerState));
  results.start = start;
  results.t0 = start.t;

  // 0. Hidden controls: Netflix takes them out of the DOM when idle (evidence 20261110-082434, `controls: []`), so the button of the
  // panel is not there. Which page event on the player brings them back.
  await read(cdp, call(pauseVideo));
  const button = exists('[data-uia="control-audio-subtitle"]');
  const hideStarted = Date.now();
  results.controlsHidden = await waitFor(cdp, `!${button}`, 20_000);
  results.controlsHiddenAfterMs = Date.now() - hideStarted;
  results.wakers = [];
  if (results.controlsHidden) {
    for (const waker of [
      { name: 'pointermove+mousemove on player', selector: '[data-uia="player"]', kinds: ['pointermove', 'mousemove'] },
      { name: 'pointerover+mouseover+move on player', selector: '[data-uia="player"]', kinds: ['pointerover', 'mouseover', 'pointermove', 'mousemove'] },
      { name: 'mousemove on watch-video', selector: '[data-uia="watch-video"]', kinds: ['pointermove', 'mousemove'] },
    ]) {
      await read(cdp, call(takeEvents));
      const sent = await read(cdp, call(dispatch, { selector: waker.selector, kinds: waker.kinds }));
      const woke = await waitFor(cdp, button, 1500);
      const events = await read(cdp, call(takeEvents));
      results.wakers.push({ waker: waker.name, sent, woke, state: await read(cdp, call(playerState)), events: (events ?? []).map((e) => `${e.type}${e.trusted ? '+T' : ''}@${e.uia ?? '-'}`) });
      if (woke) {
        // The click right after the wake, as the driver would do it.
        await read(cdp, call(dispatch, { selector: '[data-uia="control-audio-subtitle"]', kinds: ['click()'] }));
        results.openAfterWake = await waitFor(cdp, exists(PANEL), 1500);
        await shot(cdp, outDir, 'open-after-wake');
        // Does the panel keep the controls from hiding again while it is open?
        await sleep(8000);
        results.openAfterWake8s = { panel: await read(cdp, exists(PANEL)), button: await read(cdp, button) };
        await read(cdp, call(dispatch, { selector: PANEL, kinds: ['pointerout', 'pointerleave', 'mouseout', 'mouseleave'] }));
        await sleep(1000);
        results.closedAfterWake = !(await read(cdp, exists(PANEL)));
        results.activeAfterClose = (await read(cdp, call(playerState)))?.active ?? null;
        break;
      }
      await waitFor(cdp, `!${button}`, 10_000);
    }
  }
  // Back to playing for the W1 part below.
  await read(cdp, `(()=>{const v=document.querySelector('video');if(v)v.play().catch(()=>{});return true;})()`);
  await waitFor(cdp, button, 3000);
  await sleep(500);

  // 1. Playing: which opener opens the panel. The playback must not change (W1).
  let opened = null;
  let panel = null;
  for (const opener of OPENERS) {
    const { record, change } = await attempt(cdp, outDir, results, `open-playing-${opener.name.replace(/[^a-z]+/gi, '-')}`, opener);
    if (change.added.length > 0 && change.rootUia !== null) {
      opened = opener;
      panel = `[data-uia="${change.rootUia}"]`;
      record.opened = true;
      break;
    }
    record.opened = false;
  }
  results.opener = opened?.name ?? null;
  results.panelSelector = panel;
  if (opened === null) {
    results.handlers = { button: await read(cdp, call(handlers, '[data-uia="control-audio-subtitle"]')) };
    await read(cdp, call(pauseVideo));
    return;
  }
  writeFileSync(join(outDir, 'panel-open.html'), await cdp.evaluate(SNAPSHOT), 'utf8');
  results.playingAfterOpen = await read(cdp, call(playerState));

  // 2. Pause right away to keep the account's position, then measure on the open panel.
  results.pausedByProbe = await read(cdp, call(pauseVideo));
  await sleep(500);
  results.stillOpenAfterPause = await read(cdp, exists(panel));
  const items = await read(cdp, call(panelItems, panel));
  results.items = items;
  writeFileSync(join(outDir, 'panel-items.json'), JSON.stringify(items, null, 2), 'utf8');
  results.handlers = { button: await read(cdp, call(handlers, '[data-uia="control-audio-subtitle"]')), firstItem: await read(cdp, call(handlers, `${panel} li`)) };

  // 3. Ring variants on the first two items, for the screenshots (W9).
  const itemSelector = `${panel} li`;
  for (const [name, css] of [['ring-outset', '0 0 0 5px #FFFFFF, 0 0 0 8px #0F1012'], ['ring-inset', 'inset 0 0 0 5px #FFFFFF, inset 0 0 0 8px #0F1012']]) {
    await read(cdp, call(ring, { selector: itemSelector, index: 0, css }));
    await read(cdp, call(ring, { selector: itemSelector, index: 1, css }));
    await sleep(300);
    await shot(cdp, outDir, name);
    await read(cdp, call(ring, { selector: itemSelector, index: 0, css: null }));
    await read(cdp, call(ring, { selector: itemSelector, index: 1, css: null }));
  }
  results.scroll = await read(cdp, call(scrollTest, { selector: itemSelector }));

  // 4. Does it stay open while nothing happens (controls hide on idle)?
  await sleep(6000);
  results.stillOpenAfter6s = await read(cdp, exists(panel));
  results.stateAfter6s = await read(cdp, call(playerState));
  await shot(cdp, outDir, 'panel-after-6s');

  // 5. Which page event closes it.
  if (results.stillOpenAfter6s) results.closer = await close(cdp, outDir, results, 'close-paused', panel);
  else results.closer = 'closed by itself within 6 s';

  // 6. Paused: the same opener opens it again and the video stays paused (W1).
  const { record } = await attempt(cdp, outDir, results, 'open-paused', opened);
  record.opened = await read(cdp, exists(panel));
  results.openPaused = record.opened;
  if (record.opened) results.closerPaused = await close(cdp, outDir, results, 'close-paused-2', panel);
}

// ── Entry ───────────────────────────────────────────────────────────────────

if (lockHeld()) refuse('foreground.lock is held');
if (powershell("@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count").stdout.trim() !== '0') refuse('MediaStation is running');
if (!existsSync(EDGE)) refuse('msedge.exe not found');
if (!existsSync(sourceProfile)) refuse('no profiles\\netflix to copy');
if (profileHeld(sourceProfile)) refuse('profiles\\netflix is in use');
const portAnswers = await fetch(`http://127.0.0.1:${CDP_PORT}/json/version`, { signal: AbortSignal.timeout(2000) }).then(() => true, () => false);
if (portAnswers) refuse(`port ${CDP_PORT} already answers CDP`);

const stamp = new Date().toISOString().replace(/[-:]/g, '').replace('T', '-').slice(0, 15);
const outDir = join(dataRoot, 'logs', `watch-panel-probe-${stamp}`);
mkdirSync(outDir, { recursive: true });
const copy = mkdtempSync(join(tmpdir(), 'netflix-panel-'));
const args = [`--user-data-dir=${copy}`, `--remote-debugging-port=${CDP_PORT}`, '--no-first-run', '--no-default-browser-check', '--autoplay-policy=no-user-gesture-required', '--disable-features=CalculateNativeWinOcclusion', '--kiosk', '--mute-audio', 'about:blank'];
const results = { computer: process.env.COMPUTERNAME, outDir, attempts: [], closes: [] };
let exitCode = 0;
let edge = null;
let cdp = null;
try {
  const robocopy = spawnSync('robocopy', [sourceProfile, copy, '/E', '/XJ', '/R:1', '/W:1', '/NFL', '/NDL', '/NJH', '/NJS', '/NP', '/XD', ...EXCLUDED_DIRS, '/XF', 'lockfile', 'SingletonLock', 'SingletonCookie', 'SingletonSocket'], { stdio: 'ignore', windowsHide: true });
  if (robocopy.status === null || robocopy.status >= 8) throw new Error(`robocopy exit code ${robocopy.status}`);
  const env = { ...process.env };
  delete env.__COMPAT_LAYER;
  edge = spawn(EDGE, args, { env, stdio: 'ignore' });
  let target = null;
  for (let i = 0; i < 120 && !target; i++) {
    await sleep(500);
    const list = await fetch(`http://127.0.0.1:${CDP_PORT}/json/list`).then((reply) => reply.json(), () => null);
    target = list?.find((entry) => entry.type === 'page' && !entry.url.startsWith('devtools://')) ?? null;
  }
  if (!target) throw new Error('no page target');
  results.product = (await (await fetch(`http://127.0.0.1:${CDP_PORT}/json/version`)).json()).Browser;
  cdp = await Cdp.open(target.webSocketDebuggerUrl);
  await measure(cdp, outDir, results);
} catch (error) {
  const reason = String(error.message ?? error).replace(/https?:\/\/\S+/g, '<url>');
  if (error instanceof NotApplicable) {
    results.notApplicable = reason;
    exitCode = 2;
  } else {
    results.error = reason;
    exitCode = 1;
  }
} finally {
  // Stopped before `t0` (not playing in time, or a failure): the title must not keep playing on the account either.
  if (cdp && typeof results.t0 !== 'number') await read(cdp, call(pauseVideo));
  if (cdp && typeof results.t0 === 'number') {
    // Back to where the title started, paused, so the account keeps its position (DW-168).
    await read(cdp, call(pauseVideo));
    results.seekBack = await read(cdp, call(seekTo, Math.round(results.t0 * 1000)));
    await sleep(2500);
    results.end = await read(cdp, call(playerState));
    await cdp.send('Page.navigate', { url: `${BASE}/browse` }).catch(() => {});
    await sleep(3000);
  }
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
    results.profileCopyLeft = copy;
    exitCode = exitCode === 0 ? 1 : exitCode;
  }
}

writeFileSync(join(outDir, 'results.json'), JSON.stringify(results, null, 2), 'utf8');
console.log(JSON.stringify({ outDir, exitCode, controlsHidden: results.controlsHidden ?? null, wakers: (results.wakers ?? []).map((w) => `${w.waker}: ${w.woke}`), openAfterWake: results.openAfterWake ?? null, openAfterWake8s: results.openAfterWake8s ?? null, closedAfterWake: results.closedAfterWake ?? null, opener: results.opener ?? null, panelSelector: results.panelSelector ?? null, closer: results.closer ?? null, openPaused: results.openPaused ?? null, t0: results.t0 ?? null, end: results.end?.t ?? null, notApplicable: results.notApplicable, error: results.error }, null, 2));
process.exit(exitCode);
