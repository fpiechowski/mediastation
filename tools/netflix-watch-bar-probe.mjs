// Probe of the control bar of the Netflix player (ticket 13.1, EXPERIENCE "Kierunek docelowy: pasek kontrolek odtwarzacza", DW-198):
// which controls of the bar and which items of the episode, speed and volume panels answer an untrusted `click()` or untrusted pointer
// events (all `isTrusted: false`, AD-1 and AD-6), whether the volume slider and the timeline take pointer events and what value they give,
// whether such events keep the bar on screen, after how long without events it hides, whether leaving it hides it, and which control takes
// only the keyboard. Not product code, and it never touches `profiles\netflix`: like `tools/netflix-watch-panel-probe.mjs` it works on a
// copy without caches in a temp folder, on a port outside AD-11, over raw CDP without `Runtime.enable` and without `Input.*`. The shared
// parts are in `tools/netflix-probe-common.mjs`. Raw evidence (HTML, screenshots, item text) has account data, so it goes to
// `%LOCALAPPDATA%\MediaStation\logs\watch-bar-probe-<ts>`, outside the repo; the stdout has no titles, addresses or names.
//
// The account (Build lead decision 2026-11-27 (auto), commit 9882b12): the probe passes the profile gate on the copy like `Wait-Browse` in
// `tools/check-netflix-pause.ps1` (the tile at index 1, the second one, at most 8 clicks 8 s apart); only the title of a `progress-card`
// starts, by address. It never clicks the next-episode control, an item of the episode panel (another episode on the account), an item of
// the audio and subtitle panel (measured in J5), the back control (it leaves `watch`), and it never sends the report of `control-flag` (it
// opens the dialog and closes it; a dialog that does not close stops the probe). `neverClick` refuses a click or an Enter on these and
// inside them, on every click path. The position to come back to is read before the navigation (DW-180, `resumeRule` in the common module). Volume, muted and speed are
// read before the first change and set back at the end, also after a failure, together with a pause and the seek back to the position.
//
// Refuses (code 2): MediaStation running, profile in use, port answering, `foreground.lock` held, no session, `limit`, the profile gate
// that tile 1 does not pass, a position mismatch. Another error is code 1.
// AD-21 (ticket 6.13): refuses (code 2, `not-under-runner`) outside `tools/live-run.ps1`, that is without MS_FOREGROUND_LOCK_OWNER, unless a person
// passes `--manual`. An agent does not pass `--manual`.
//   node tools/netflix-watch-bar-probe.mjs [--manual]
import { mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { BASE, LIMIT_PATTERN, NotApplicable, ON_WATCH_WITH_VIDEO, SNAPSHOT, VIDEO_WAIT_MS, call, dataRoot, describeNew, dispatch, exists, handlers, installSpy, openBrowse, pauseVideo, read, playingVideoId, readResumeBefore, redactVideoId, refuseOnBlocks, resumeRule, seekBackAndVerify, seekTo, sleep, startSession, stampNow, stopSession, takeEvents, uiaCounts, waitFor } from './netflix-probe-common.mjs';

const CDP_PORT = 9435;
const PLAYER = '[data-uia="player"]';
// Never clicked: the next-episode control starts another episode on the account, the back control leaves `watch` during the measurement.
const NEVER_CLICK = new Map([
  ['control-next', 'starts another episode on the account'],
  ['control-nav-back', 'leaves watch during the measurement'],
]);
const WAKERS = [
  { selector: PLAYER, kinds: ['pointermove', 'mousemove'] },
  { selector: PLAYER, kinds: ['pointerover', 'mouseover', 'pointermove', 'mousemove'] },
  { selector: '[data-uia="watch-video"]', kinds: ['pointermove', 'mousemove'] },
];
const LEAVE = ['pointerout', 'pointerleave', 'mouseout', 'mouseleave'];
const HOVER = ['pointerover', 'pointerenter', 'mouseover', 'mouseenter', 'pointermove', 'mousemove'];
const POINTER_SEQUENCE = ['pointerover', 'pointerenter', 'mouseover', 'mouseenter', 'pointerdown', 'mousedown', 'pointerup', 'mouseup', 'click'];
const SLIDER_PRESS = ['pointerover', 'pointerenter', 'mouseover', 'mouseenter', 'pointermove', 'mousemove', 'pointerdown', 'mousedown'];
const NO_EFFECT = new Set(['element missing', 'unreadable', 'refused: never clicked']);
const KEYBOARD = ['focus()', 'key:keydown:Enter', 'key:keyup:Enter'];
const HIDE_PAUSED_MS = 20_000;
const HIDE_PLAYING_MS = 15_000;
const KEEP_MS = 15_000;

// ── Page functions, evaluated as `(${fn})(arg)`: each one is self-contained ─

function facts() {
  const video = document.querySelector('video');
  let api = null;
  try {
    const player = window.netflix.appContext.state.playerApp.getAPI().videoPlayer;
    const ids = player.getAllPlayerSessionIds();
    api = player.getVideoPlayerBySessionId(ids.find((id) => id.indexOf('watch') === 0) || ids[0]);
  } catch {
    api = null;
  }
  const num = (name) => {
    try {
      return api && typeof api[name] === 'function' ? api[name]() : null;
    } catch {
      return null;
    }
  };
  const round = (value, digits) => (typeof value === 'number' ? Math.round(value * 10 ** digits) / 10 ** digits : value);
  return {
    paused: video ? video.paused : null,
    t: video ? round(video.currentTime, 2) : null,
    volume: video ? round(video.volume, 3) : null,
    muted: video ? video.muted : null,
    rate: video ? video.playbackRate : null,
    apiVolume: round(num('getVolume'), 3),
    apiMuted: num('getMuted'),
    apiRate: num('getPlaybackRate'),
    fullscreen: document.fullscreenElement !== null,
    onWatch: /\/watch\//.test(location.pathname),
    visibility: document.visibilityState,
  };
}

function apiMethods() {
  try {
    const player = window.netflix.appContext.state.playerApp.getAPI().videoPlayer;
    const ids = player.getAllPlayerSessionIds();
    const api = player.getVideoPlayerBySessionId(ids.find((id) => id.indexOf('watch') === 0) || ids[0]);
    const names = new Set();
    for (let o = api; o && o !== Object.prototype; o = Object.getPrototypeOf(o)) for (const name of Object.getOwnPropertyNames(o)) if (/volume|mute|rate|speed/i.test(name)) names.add(name);
    return Array.from(names);
  } catch {
    return null;
  }
}

// Sets back what a measurement may have changed: through the player API when it has the setter, else on the video element.
function setSettings(want) {
  const video = document.querySelector('video');
  let api = null;
  try {
    const player = window.netflix.appContext.state.playerApp.getAPI().videoPlayer;
    const ids = player.getAllPlayerSessionIds();
    api = player.getVideoPlayerBySessionId(ids.find((id) => id.indexOf('watch') === 0) || ids[0]);
  } catch {
    api = null;
  }
  const done = {};
  const apply = (key, setter, value, direct) => {
    if (value === null || value === undefined) return;
    try {
      if (api && typeof api[setter] === 'function') {
        api[setter](value);
        done[key] = 'api';
      } else if (video) {
        direct(video, value);
        done[key] = 'video';
      }
    } catch {
      done[key] = 'failed';
    }
  };
  apply('volume', 'setVolume', want.volume, (v, value) => (v.volume = value));
  apply('muted', 'setMuted', want.muted, (v, value) => (v.muted = value));
  apply('rate', 'setPlaybackRate', want.rate, (v, value) => (v.playbackRate = value));
  if (document.fullscreenElement) document.exitFullscreen().catch(() => {});
  return done;
}

function playVideo() {
  const video = document.querySelector('video');
  if (video) video.play().catch(() => {});
  return video ? true : null;
}

// The facts of every control of the bar, the timeline and the container: `data-uia`, geometry, what the style says about visibility.
function barFacts() {
  const selector = '[data-uia^="control-"], [data-uia^="controls-"], [data-uia="timeline"], [data-uia="timeline-bar"], [data-uia="timeline-knob"]';
  return Array.from(document.querySelectorAll(selector)).map((element) => {
    const r = element.getBoundingClientRect();
    const s = getComputedStyle(element);
    return {
      uia: element.getAttribute('data-uia'),
      tag: element.localName,
      role: element.getAttribute('role'),
      type: element.getAttribute('type'),
      tabindex: element.getAttribute('tabindex'),
      ariaLabel: element.getAttribute('aria-label'),
      rect: [Math.round(r.x), Math.round(r.y), Math.round(r.width), Math.round(r.height)],
      visibility: s.visibility,
      opacity: s.opacity,
      display: s.display,
      inView: r.width > 0 && r.height > 0 && r.bottom > 0 && r.right > 0 && r.top < innerHeight && r.left < innerWidth,
    };
  });
}

// The bar is on screen when some control of it is in view and not hidden by the style.
function barShown() {
  return Array.from(document.querySelectorAll('[data-uia^="control-"]')).some((element) => {
    const r = element.getBoundingClientRect();
    const s = getComputedStyle(element);
    return r.width > 0 && r.height > 0 && r.top < innerHeight && r.bottom > 0 && s.visibility !== 'hidden' && s.display !== 'none' && Number(s.opacity) > 0;
  });
}

// The panel that an action opened: the smallest element holding the new `data-uia` that do not belong to the bar itself (the bar redraws
// its own controls, `control-volume-high` becomes `control-volume-off`, and that is not a panel). Null when nothing but the bar changed.
function newPanel(before) {
  const after = {};
  for (const element of document.querySelectorAll('[data-uia]')) {
    const uia = element.getAttribute('data-uia');
    after[uia] = (after[uia] ?? 0) + 1;
  }
  const added = Object.keys(after).filter((uia) => (before[uia] ?? 0) < after[uia] && !/^(control-|controls-|timeline|video-title)/.test(uia));
  const nodes = added.flatMap((uia) => Array.from(document.querySelectorAll(`[data-uia="${CSS.escape(uia)}"]`)));
  let root = nodes[0] ?? null;
  while (root && !nodes.every((node) => root.contains(node))) root = root.parentElement;
  return { added, rootUia: root?.getAttribute('data-uia') ?? null };
}

// A click or a key on this element or inside it ends the episode, starts another one, leaves `watch` or sends a report.
function neverClick(selector) {
  const element = selector === ':active' ? document.activeElement : document.querySelector(selector);
  return !!element && element.closest('[data-uia="control-next"], [data-uia="control-nav-back"], [data-uia="nfplayer-exit"], [data-uia^="episode-pane-item"], [data-uia^="season-pane-item"], [data-uia*="next-episode"], [data-uia*="seamless"], [data-uia*="submit"]') !== null;
}

// Items of a panel: what the driver would ring. The text is the raw label, kept outside the repo only.
function listItems(rootSelector) {
  const root = document.querySelector(rootSelector);
  if (!root) return null;
  const candidates = Array.from(root.querySelectorAll('li, [role="option"], [role="menuitem"], [role="menuitemradio"], [role="radio"], [role="slider"], [role="button"], button, [data-uia*="item"]'));
  return candidates.map((element, index) => {
    const r = element.getBoundingClientRect();
    let onClick = false;
    for (let node = element, depth = 0; node && depth < 4 && !onClick; node = node.parentElement, depth++) {
      const key = Object.keys(node).find((name) => name.startsWith('__reactProps'));
      if (key && typeof node[key]?.onClick === 'function') onClick = true;
    }
    return { index, tag: element.localName, uia: element.getAttribute('data-uia'), role: element.getAttribute('role'), tabindex: element.getAttribute('tabindex'), aria: element.getAttribute('aria-label'), text: (element.textContent ?? '').trim().slice(0, 40), rect: [Math.round(r.x), Math.round(r.y), Math.round(r.width), Math.round(r.height)], onClick, inView: r.width > 0 && r.height > 0 && r.top < innerHeight && r.bottom > 0 };
  });
}

// Marks the nth candidate (same order as `listItems`) so a selector can reach it.
function markItem({ root, index }) {
  for (const old of document.querySelectorAll('[data-ms-probe]')) old.removeAttribute('data-ms-probe');
  const element = document.querySelector(root)?.querySelectorAll('li, [role="option"], [role="menuitem"], [role="menuitemradio"], [role="radio"], [role="slider"], [role="button"], button, [data-uia*="item"]')[index];
  if (!element) return false;
  element.setAttribute('data-ms-probe', 'item');
  return true;
}

// The slider inside a panel, marked so a selector can reach it.
function markSlider(root) {
  for (const old of document.querySelectorAll('[data-ms-probe]')) old.removeAttribute('data-ms-probe');
  const scope = document.querySelector(root);
  if (!scope) return null;
  const element = scope.matches('[role="slider"]') ? scope : scope.querySelector('[role="slider"], [data-uia="scrubber"], [data-uia*="slider"], [data-uia="scrubber-rail"]');
  if (!element) return null;
  element.setAttribute('data-ms-probe', 'slider');
  const r = element.getBoundingClientRect();
  return { uia: element.getAttribute('data-uia'), tag: element.localName, role: element.getAttribute('role'), now: element.getAttribute('aria-valuenow'), min: element.getAttribute('aria-valuemin'), max: element.getAttribute('aria-valuemax'), rect: [Math.round(r.x), Math.round(r.y), Math.round(r.width), Math.round(r.height)] };
}

function rectOf(selector) {
  const element = document.querySelector(selector);
  if (!element) return null;
  const r = element.getBoundingClientRect();
  return { x: r.x, y: r.y, w: r.width, h: r.height };
}

// A button of the dialog or panel that only closes it (the report is never sent).
function markCloseButton(root) {
  for (const old of document.querySelectorAll('[data-ms-probe]')) old.removeAttribute('data-ms-probe');
  const scope = document.querySelector(root);
  if (!scope) return false;
  const element = Array.from(scope.querySelectorAll('[data-uia], button')).find((node) => /close|cancel|dismiss/i.test(node.getAttribute('data-uia') ?? '') && !/submit|send/i.test(node.getAttribute('data-uia') ?? ''));
  if (!element) return false;
  element.setAttribute('data-ms-probe', 'close');
  return true;
}

// ── Measurement helpers ─────────────────────────────────────────────────────

const events = (list) => (list ?? []).map((e) => `${e.type}${e.trusted ? '+T' : ''}@${e.uia ?? '-'}${e.key ? `:${e.key}` : ''}`);
const settingsOf = (f) => ({ volume: f.apiVolume ?? f.volume, muted: f.apiMuted ?? f.muted, rate: f.apiRate ?? f.rate });
// A `data-uia` without account data: digits become `#`, and the language or the title at the end of an item name is dropped.
const uiaPattern = (uia) => (uia === null || uia === undefined ? null : uia.replace(/^((?:audio|subtitle)-item(?:-selected)?)-.+$/, '$1-<name>').replace(/\d+/g, '#'));
const worked = (step) => (step?.effect ?? []).some((effect) => !NO_EFFECT.has(effect));
// The kinds that activate an element: a click, or a key that a button takes as one.
const activates = (kinds) => kinds.some((kind) => kind === 'click()' || kind === 'click' || /^key:[^:]+:(Enter| )$/.test(kind));

// `dispatch`, but an activating event on an element that `neverClick` names is not sent (returns false).
async function guardedDispatch(cdp, options) {
  if (activates(options.kinds) && (await read(cdp, call(neverClick, options.selector))) !== false) return false;
  return read(cdp, call(dispatch, options));
}

async function shot(cdp, outDir, name) {
  const image = await cdp.send('Page.captureScreenshot', { format: 'png' });
  writeFileSync(join(outDir, `${name}.png`), Buffer.from(image.data, 'base64'));
}

// The wake events at a point that moves a little each time: a real pointer moves, and the same coordinates twice may not count as a move.
let wakeSeq = 0;
async function wake(cdp, waker) {
  const r = await read(cdp, call(rectOf, waker.selector));
  wakeSeq++;
  const jitter = (wakeSeq % 2 === 0 ? 1 : -1) * (8 + (wakeSeq % 5) * 3);
  const at = r ? { x: r.x + r.w / 2 + jitter, y: r.y + r.h / 2 + jitter } : undefined;
  return read(cdp, call(dispatch, { ...waker, at }));
}

// Brings the bar back with the page events a driver can make.
async function ensureBar(cdp) {
  if (await read(cdp, call(barShown))) return true;
  for (const waker of WAKERS) {
    await wake(cdp, waker);
    if (await waitFor(cdp, call(barShown), 1500)) return true;
  }
  return false;
}

// What an action changed: the player facts, the new and the gone `data-uia`.
function effectsOf(f0, f1, change) {
  const effect = [];
  if (!f1) return ['unreadable'];
  if (f1.onWatch === false) effect.push('left-watch');
  if (f0.paused !== f1.paused) effect.push(f1.paused ? 'paused' : 'playing');
  if (f0.t !== null && f1.t !== null && (f0.paused ? Math.abs(f1.t - f0.t) > 1 : Math.abs(f1.t - f0.t) > 4)) effect.push(`seek ${Math.round((f1.t - f0.t) * 10) / 10} s`);
  const a = settingsOf(f0);
  const b = settingsOf(f1);
  if (a.volume !== b.volume) effect.push(`volume ${a.volume}->${b.volume}`);
  if (a.muted !== b.muted) effect.push(`muted ${a.muted}->${b.muted}`);
  if (a.rate !== b.rate) effect.push(`rate ${a.rate}->${b.rate}`);
  if (f0.fullscreen !== f1.fullscreen) effect.push(`fullscreen ${f1.fullscreen}`);
  if (change?.added?.length > 0) effect.push(`new ${change.added.map(uiaPattern).join(',')}`);
  if (change?.removed?.length > 0) effect.push(`gone ${change.removed.map(uiaPattern).join(',')}`);
  return effect;
}

// Events on one element, then what changed. The bar is woken first, because it hides while the probe works.
async function attempt(cdp, { selector, kinds, at, wait = 1200, wake = true }) {
  const woke = wake ? await ensureBar(cdp) : null;
  const counts = await cdp.evaluate(call(uiaCounts));
  const f0 = await cdp.evaluate(call(facts));
  if (!f0.onWatch) throw new Error('the page is not on watch any more');
  if (activates(kinds) && (await read(cdp, call(neverClick, selector))) !== false) return { woke, sent: false, effect: ['refused: never clicked'], f0, f1: f0, change: { added: [], removed: [], rootUia: null }, panel: { added: [], rootUia: null }, events: [] };
  await read(cdp, call(takeEvents));
  const sent = await read(cdp, call(dispatch, { selector, kinds, at }));
  await sleep(wait);
  const change = await read(cdp, call(describeNew, counts));
  const panel = await read(cdp, call(newPanel, counts));
  const f1 = await read(cdp, call(facts));
  const seen = await read(cdp, call(takeEvents));
  return { woke, sent, effect: sent ? effectsOf(f0, f1, change) : ['element missing'], f0, f1, change, panel, events: events(seen) };
}

// Puts back what an attempt may have changed: paused, position, volume, muted, speed, fullscreen.
async function restore(cdp, base) {
  await read(cdp, call(pauseVideo));
  await read(cdp, call(setSettings, settingsOf(base)));
  const now = await read(cdp, call(facts));
  if (now && base.t !== null && now.t !== null && Math.abs(now.t - base.t) > 1) {
    await read(cdp, call(seekTo, Math.round(base.t * 1000)));
    await sleep(1500);
  }
  return read(cdp, call(facts));
}

// Closes a panel or dialog with the page events a driver can make; returns the first one that did, in measured order.
async function closePanel(cdp, rootUia, openerSelector, hoverOpened) {
  const root = rootUia ? `[data-uia="${rootUia}"]` : null;
  if (!root || !(await read(cdp, exists(root)))) return 'already closed';
  const closers = [
    { name: 'Escape on active', selector: ':active', kinds: ['key:keydown:Escape', 'key:keyup:Escape'] },
    { name: 'click() on opener', selector: openerSelector, kinds: ['click()'] },
    { name: 'leave root', selector: root, kinds: LEAVE },
    { name: 'leave opener', selector: openerSelector, kinds: LEAVE },
    { name: 'leave player', selector: PLAYER, kinds: LEAVE },
  ];
  if (hoverOpened) closers.unshift(closers.splice(3, 1)[0], closers.splice(2, 1)[0]);
  for (const closer of closers) {
    await guardedDispatch(cdp, { selector: closer.selector, kinds: closer.kinds });
    await sleep(1000);
    if (!(await read(cdp, exists(root)))) return closer.name;
  }
  if (await read(cdp, call(markCloseButton, root))) {
    await guardedDispatch(cdp, { selector: '[data-ms-probe="close"]', kinds: ['click()'] });
    await sleep(1000);
    if (!(await read(cdp, exists(root)))) return 'click() on a close button of the panel';
  }
  return null;
}

// A point inside a rectangle at a fraction of its longer side (the volume slider can be vertical: 0 is the bottom).
const pointAt = (r, fraction) => (r.w >= r.h ? { x: r.x + r.w * fraction, y: r.y + r.h / 2 } : { x: r.x + r.w / 2, y: r.y + r.h * (1 - fraction) });

// (4): pointer events on a slider or the timeline: the value they give at 25% and 75%, on the element and with the drag on the document.
async function sliderTest(cdp, results, name, selector, base) {
  const out = { selector: name, runs: [] };
  results.sliders.push(out);
  for (const [variant, fraction] of [['element', 0.25], ['element', 0.75], ['document', 0.25], ['document', 0.75]]) {
    if (!(await ensureBar(cdp)) && !name.startsWith('volume')) {
      out.runs.push({ variant, fraction, error: 'the bar did not come back' });
      continue;
    }
    const geometry = await read(cdp, call(rectOf, selector));
    if (!geometry) {
      out.runs.push({ variant, fraction, error: 'slider gone' });
      continue;
    }
    const at = pointAt(geometry, fraction);
    const counts = await cdp.evaluate(call(uiaCounts));
    const f0 = await cdp.evaluate(call(facts));
    await read(cdp, call(takeEvents));
    // The hover and the press, then the drag with the button held, then the release and the click.
    const moving = variant === 'element' ? selector : 'body';
    await read(cdp, call(dispatch, { selector, kinds: SLIDER_PRESS, at }));
    await read(cdp, call(dispatch, { selector: moving, kinds: ['pointermove', 'mousemove'], at, held: true }));
    await read(cdp, call(dispatch, { selector: moving, kinds: ['pointerup', 'mouseup'], at }));
    await read(cdp, call(dispatch, { selector, kinds: ['click'], at }));
    await sleep(1500);
    const change = await read(cdp, call(describeNew, counts));
    const f1 = await read(cdp, call(facts));
    const seen = await read(cdp, call(takeEvents));
    const aria = await read(cdp, call((s) => document.querySelector(s)?.getAttribute('aria-valuenow') ?? null, selector));
    out.runs.push({ variant, fraction, effect: effectsOf(f0, f1, change), f0: settingsOf(f0), f1: f1 ? settingsOf(f1) : null, t0: f0.t, t1: f1?.t ?? null, aria, events: events(seen) });
    if (f1?.onWatch === false) throw new Error(`the page left watch during the slider test on ${name}`);
    await restore(cdp, { ...f0, ...base, t: f0.t });
  }
  return out;
}

// ── The measurement ─────────────────────────────────────────────────────────

async function hideTime(cdp, label, { play, limitMs }) {
  if (play) {
    await read(cdp, call(playVideo));
    await sleep(1500);
  } else await read(cdp, call(pauseVideo));
  const woke = await ensureBar(cdp);
  const started = Date.now();
  // The bar can already be gone by the time ensureBar returns on a slow page, so the wake events are sent again right before the clock starts.
  await wake(cdp, WAKERS[0]);
  // A bar that is not shown when the clock starts would give a hide time of about 0 ms: no time then.
  if (!woke || !(await read(cdp, call(barShown)))) {
    if (play) await read(cdp, call(pauseVideo));
    return { label, woke, hiddenAfterMs: null, limitMs, error: 'the bar was not shown when the clock started' };
  }
  const clockStart = Date.now();
  const hidden = await waitFor(cdp, `!${call(barShown)}`, limitMs);
  const out = { label, woke, hiddenAfterMs: hidden ? Date.now() - clockStart : null, limitMs, wakeMs: clockStart - started };
  if (play) await read(cdp, call(pauseVideo));
  return out;
}

async function measureHiding(cdp, results) {
  results.hiding = [];
  results.hiding.push(await hideTime(cdp, 'paused, no events after the wake', { play: false, limitMs: HIDE_PAUSED_MS }));
  results.hiding.push(await hideTime(cdp, 'paused, no events after the wake (again)', { play: false, limitMs: HIDE_PAUSED_MS }));
  results.hiding.push(await hideTime(cdp, 'playing, no events after the wake', { play: true, limitMs: HIDE_PLAYING_MS }));

  // Do untrusted pointer events keep the bar: one pair a second for KEEP_MS, then the time to hide after the last one.
  await read(cdp, call(pauseVideo));
  await ensureBar(cdp);
  const keep = { label: `pointermove+mousemove every 1 s for ${KEEP_MS / 1000} s, paused`, shownEachSecond: [] };
  for (let second = 0; second < KEEP_MS / 1000; second++) {
    await wake(cdp, WAKERS[0]);
    await sleep(1000);
    keep.shownEachSecond.push(await read(cdp, call(barShown)));
  }
  keep.holds = keep.shownEachSecond.every(Boolean);
  const afterLast = Date.now();
  keep.hiddenAfterLastEventMs = (await waitFor(cdp, `!${call(barShown)}`, HIDE_PAUSED_MS)) ? Date.now() - afterLast : null;
  results.hiding.push(keep);

  // Does a leave event hide the bar before its own timer would.
  for (const [label, selector] of [['leave events on the player', PLAYER], ['leave events on watch-video', '[data-uia="watch-video"]'], ['leave events on the bar container', '[data-uia="controls-standard"]']]) {
    if (!(await ensureBar(cdp))) {
      results.hiding.push({ label, hiddenWithin3s: null, hiddenAfterMs: null, error: 'the bar was not shown before the leave events' });
      continue;
    }
    await read(cdp, call(dispatch, { selector, kinds: LEAVE }));
    const started = Date.now();
    const hidden = await waitFor(cdp, `!${call(barShown)}`, 3000);
    results.hiding.push({ label, hiddenWithin3s: hidden, hiddenAfterMs: hidden ? Date.now() - started : null });
  }
  writeFileSync(join(results.outDir, 'results.json'), JSON.stringify(results, null, 2), 'utf8');
}

function panelKind(controlUia) {
  if (controlUia === 'control-episodes') return 'episodes';
  if (controlUia === 'control-speed') return 'speed';
  if (controlUia.startsWith('control-volume')) return 'volume';
  if (controlUia === 'control-audio-subtitle') return 'audio-subtitle';
  if (controlUia === 'control-flag') return 'flag';
  return 'other';
}

// A panel that a control opened: raw HTML, its items, what each item answers. Episode and audio/subtitle items are never clicked.
async function measurePanel(cdp, results, outDir, control, how, kinds, change, base) {
  const kind = panelKind(control.uia);
  const rootUia = change.rootUia;
  const root = rootUia ? `[data-uia="${rootUia}"]` : null;
  const opener = `[data-uia="${control.uia}"]`;
  const panel = { control: control.uia, kind, how, rootUia: uiaPattern(rootUia), added: change.added.map(uiaPattern), items: [], itemTests: [], closedBy: null };
  results.panels.push(panel);
  if (!root) return panel;
  writeFileSync(join(outDir, `panel-${kind}.html`), await cdp.evaluate(SNAPSHOT), 'utf8');
  await shot(cdp, outDir, `panel-${kind}`);
  panel.items = (await read(cdp, call(listItems, root))) ?? [];
  // Handlers of the first item of each kind (by `data-uia` with the digits dropped): the item itself and its ancestors.
  panel.handlersByKind = {};
  for (const item of panel.items) {
    const kindKey = `${item.tag}:${uiaPattern(item.uia) ?? item.role ?? '-'}`;
    if (kindKey in panel.handlersByKind) continue;
    panel.handlersByKind[kindKey] = (await read(cdp, call(markItem, { root, index: item.index }))) ? await read(cdp, call(handlers, '[data-ms-probe="item"]')) : null;
  }

  if (kind === 'speed') {
    // Each speed: click() on it, read the rate, set the rate back. The panel can close after a click, so it is opened again.
    for (let index = 0; index < Math.min(panel.items.length, 12); index++) {
      // Only a speed item is clicked: a root that grew wider than the speed panel must not reach an episode item or a report.
      if (!/^(watch-video-speed-controls|playback-speed)$/.test(rootUia) || !/^playback-speed-item/.test(panel.items[index].uia ?? '')) {
        panel.itemTests.push({ index, notClicked: 'not a speed item of the speed panel' });
        continue;
      }
      if (!(await read(cdp, exists(root)))) {
        await attempt(cdp, { selector: opener, kinds });
        await waitFor(cdp, exists(root), 1500);
      }
      if (!(await read(cdp, call(markItem, { root, index })))) {
        panel.itemTests.push({ index, error: 'item gone' });
        continue;
      }
      const test = await attempt(cdp, { selector: '[data-ms-probe="item"]', kinds: ['click()'], wake: false });
      panel.itemTests.push({ index, item: { text: panel.items[index].text, uia: panel.items[index].uia }, effect: test.effect, rate: [settingsOf(test.f0).rate, settingsOf(test.f1 ?? test.f0).rate], events: test.events });
      await read(cdp, call(setSettings, settingsOf(base)));
    }
  } else if (kind === 'volume') {
    const slider = await read(cdp, call(markSlider, root));
    panel.slider = slider;
    if (slider) await sliderTest(cdp, results, `volume (${how})`, '[data-ms-probe="slider"]', base);
  } else if (kind === 'episodes') {
    // DOM and handlers only: a click on an episode starts it on the account.
    panel.itemTests = panel.items.map((item) => ({ index: item.index, notClicked: 'starts another episode on the account', onClick: item.onClick }));
  } else if (kind === 'audio-subtitle') {
    panel.itemTests = panel.items.map((item) => ({ index: item.index, notClicked: 'audio and subtitle choice is measured in J5', onClick: item.onClick }));
  }
  panel.closedBy = await closePanel(cdp, rootUia, opener, how.startsWith('hover'));
  // An open report dialog would take the events sent to the next controls: stop, and let `finally` leave the page.
  if (kind === 'flag' && panel.closedBy === null) throw new Error('the report dialog of control-flag did not close');
  return panel;
}

async function measureControls(cdp, results, outDir, base) {
  await ensureBar(cdp);
  const list = Array.from(new Map(((await read(cdp, call(barFacts))) ?? []).filter((e) => e.uia.startsWith('control-')).map((e) => [e.uia, e])).values());
  results.table = [];
  results.panels = [];
  results.sliders = [];
  for (const control of list) {
    const selector = `[data-uia="${control.uia}"]`;
    const row = { uia: control.uia, rect: control.rect, handlers: await read(cdp, call(handlers, selector)) };
    results.table.push(row);
    if (NEVER_CLICK.has(control.uia)) {
      row.notMeasured = NEVER_CLICK.get(control.uia);
      continue;
    }
    // (2)/(3): click(). Then hover, which opens the volume panel in the real player; the pointer sequence and the keyboard only when nothing reacted.
    const steps = [
      ['click', ['click()']],
      ['hover', HOVER],
      ['pointer', POINTER_SEQUENCE],
      ['keyboard', KEYBOARD],
    ];
    for (const [name, kinds] of steps) {
      if (name === 'pointer' && (worked(row.click) || worked(row.hover))) continue;
      if (name === 'keyboard' && (worked(row.click) || worked(row.hover) || worked(row.pointer))) continue;
      const run = await attempt(cdp, { selector, kinds });
      row[name] = { effect: run.effect, events: run.events, woke: run.woke };
      if (run.f1?.onWatch === false) throw new Error(`the page left watch after ${name} on ${control.uia}`);
      const opened = run.panel?.added?.length > 0 && run.panel.rootUia !== null;
      if (opened) {
        await measurePanel(cdp, results, outDir, control, name, kinds, run.panel, run.f0);
        if (name === 'keyboard') row.keyboard.opensPanel = true;
      }
      await restore(cdp, run.f0);
      // The bar can have changed shape; a control that cannot be reached again counts as measured so far.
      await ensureBar(cdp);
    }
    if (control.uia === 'control-play-pause-play') {
      // The pause control exists only while the title plays: click play, then click it, then pause for good.
      const pauseRow = { uia: 'control-play-pause-pause', rect: control.rect, handlers: null };
      results.table.push(pauseRow);
      await attempt(cdp, { selector, kinds: ['click()'] });
      pauseRow.handlers = await read(cdp, call(handlers, '[data-uia="control-play-pause-pause"]'));
      const stop = await attempt(cdp, { selector: '[data-uia="control-play-pause-pause"]', kinds: ['click()'] });
      pauseRow.click = { effect: stop.effect, events: stop.events, woke: stop.woke };
      pauseRow.clickWorks = worked(pauseRow.click);
      await restore(cdp, { ...base, t: stop.f1?.t ?? base.t });
      await ensureBar(cdp);
    }
    row.clickWorks = worked(row.click);
    row.hoverWorks = worked(row.hover);
    row.pointerWorks = row.pointer ? worked(row.pointer) : null;
    row.keyboardOnly = !row.clickWorks && !row.hoverWorks && row.pointerWorks === false && worked(row.keyboard);
    writeFileSync(join(outDir, 'results.json'), JSON.stringify(results, null, 2), 'utf8');
  }
}

async function measure(cdp, outDir, results) {
  const { jbvs, gateClicks } = await openBrowse(cdp, { passGate: true, log: (line) => console.error(line) });
  results.gateClicks = gateClicks;
  // DW-180: the position to come back to is read before the navigation, while the page still has the account's bookmark.
  const before = await readResumeBefore(cdp, jbvs);
  const jbv = before.jbv;
  results.resume = { source: before.source, beforeNavS: before.beforeNavS, atLoadS: null, targetS: before.beforeNavS };

  await cdp.send('Page.navigate', { url: `${BASE}/watch/${jbv}` });
  await sleep(500);
  if (!(await waitFor(cdp, `(()=>{const v=document.querySelector('video');return !!v&&v.readyState>=2;})()`, VIDEO_WAIT_MS))) {
    if (LIMIT_PATTERN.test((await read(cdp, 'document.body?document.body.innerText:""')) ?? '')) throw new NotApplicable('limit');
    throw new NotApplicable('no video ready in time');
  }
  await cdp.evaluate(call(installSpy));
  if (!(await waitFor(cdp, `(()=>{const v=document.querySelector('video');return !!v&&!v.paused&&v.currentTime>0.5;})()`, 15_000))) throw new NotApplicable('not playing');
  const start = await cdp.evaluate(call(facts));
  results.start = start;
  results.settingsBefore = settingsOf(start);
  // DW-364: the id the player reports must be the one of the bookmark entry; the ids stay out of the results (only `videoId.check`).
  results.resume = redactVideoId(resumeRule(before, start.t, await read(cdp, call(playingVideoId))));
  if (results.resume.otherVideo) throw new NotApplicable('another video started than the one with the bookmark, so no seek back (DW-364)');
  if (results.resume.mismatch) throw new NotApplicable(`resume point mismatch: the title started ${Math.round(Math.abs(start.t - before.beforeNavS))} s from the position before the navigation (DW-180)`);
  results.apiMethods = await read(cdp, call(apiMethods));
  const base = { ...start, paused: true };
  await read(cdp, call(pauseVideo));

  // (1) The bar hidden: Netflix takes the controls out of the DOM or hides them when idle.
  // The time counts only when the bar is shown after the start; else it was hidden already and the time would be about 0 ms.
  const idleStarted = Date.now();
  results.idleShownAtStart = await read(cdp, call(barShown));
  results.idleHiddenAfterMs = results.idleShownAtStart && (await waitFor(cdp, `!${call(barShown)}`, HIDE_PAUSED_MS)) ? Date.now() - idleStarted : null;
  results.barHidden = await read(cdp, call(barFacts));
  writeFileSync(join(outDir, 'bar-hidden.html'), await cdp.evaluate(SNAPSHOT), 'utf8');

  // The bar shown.
  results.barWoke = await ensureBar(cdp);
  results.barShown = await read(cdp, call(barFacts));
  writeFileSync(join(outDir, 'bar-shown.html'), await cdp.evaluate(SNAPSHOT), 'utf8');
  await shot(cdp, outDir, 'bar-shown');
  writeFileSync(join(outDir, 'results.json'), JSON.stringify(results, null, 2), 'utf8');

  // (5) Hiding, first: the bar behaves as it does before the other measurements touch it.
  await measureHiding(cdp, results);
  // (2), (3), (6) and the panels.
  await measureControls(cdp, results, outDir, base);
  // (4) The timeline.
  await ensureBar(cdp);
  await sliderTest(cdp, results, 'timeline', '[data-uia="timeline-bar"]', base);
}

function summary(results) {
  const mark = (step) => (step ? (worked(step) ? step.effect.join('; ') : `no effect (${step.effect.join('; ') || 'nothing changed'})`) : '-');
  return (results.table ?? []).map((row) => ({
    control: row.uia,
    notMeasured: row.notMeasured ?? null,
    click: row.click ? mark(row.click) : null,
    hover: row.hover ? mark(row.hover) : null,
    pointer: row.pointer ? mark(row.pointer) : null,
    keyboard: row.keyboard ? mark(row.keyboard) : null,
    keyboardOnly: row.keyboardOnly ?? null,
    onClickHandler: (row.handlers ?? []).some((level) => level.handlers.some((h) => h.name === 'onClick')),
  }));
}

// ── Entry ───────────────────────────────────────────────────────────────────

await refuseOnBlocks(CDP_PORT);

const outDir = join(dataRoot, 'logs', `watch-bar-probe-${stampNow()}`);
mkdirSync(outDir, { recursive: true });
const results = { computer: process.env.COMPUTERNAME, outDir, sliders: [], panels: [] };
const session = {};
let exitCode = 0;
try {
  const cdp = await startSession(CDP_PORT, 'netflix-bar-', session);
  results.product = session.product;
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
  const cdp = session.cdp;
  // Always paused, and what the measurement may have changed set back. With a position (DW-180) the title goes back to where the account was.
  if (cdp) await read(cdp, call(pauseVideo));
  // Only on `watch`: on /browse the billboard `<video>` would take the settings and the seek.
  if (cdp && (await read(cdp, ON_WATCH_WITH_VIDEO))) {
    if (results.settingsBefore) results.restoreSettings = await read(cdp, call(setSettings, results.settingsBefore));
    await sleep(500);
    await seekBackAndVerify(cdp, results.resume);
    results.end = await read(cdp, call(facts));
    results.settingsAfter = results.end && results.settingsBefore ? settingsOf(results.end) : null;
    const restored = results.settingsAfter === null || JSON.stringify(results.settingsAfter) === JSON.stringify(results.settingsBefore);
    if (exitCode === 0 && (results.resume?.endOk === false || !restored)) {
      results.error = restored ? `the position after the seek back is ${results.resume.endS} s, not near ${results.resume.atLoadS} s (DW-180)` : `volume, muted or speed were not set back: ${JSON.stringify(results.settingsBefore)} -> ${JSON.stringify(results.settingsAfter)}`;
      exitCode = 1;
    }
  }
  if (cdp) {
    await cdp.send('Page.navigate', { url: `${BASE}/browse` }).catch(() => {});
    await sleep(3000);
  }
  if (!(await stopSession(session))) {
    results.profileCopyLeft = session.copy;
    exitCode = exitCode === 0 ? 1 : exitCode;
  }
}

writeFileSync(join(outDir, 'results.json'), JSON.stringify(results, null, 2), 'utf8');
const resume = results.resume ? { source: results.resume.source, beforeNavS: results.resume.beforeNavS, atLoadS: results.resume.atLoadS, targetS: results.resume.targetS, endT: results.resume.endS ?? null, endOk: results.resume.endOk ?? null } : null;
console.log(
  JSON.stringify(
    {
      outDir,
      exitCode,
      resume,
      settings: { before: results.settingsBefore ?? null, after: results.settingsAfter ?? null, same: results.settingsBefore && results.settingsAfter ? JSON.stringify(results.settingsBefore) === JSON.stringify(results.settingsAfter) : null },
      gateClicks: results.gateClicks ?? null,
      idleHiddenAfterMs: results.idleHiddenAfterMs ?? null,
      hiding: results.hiding ?? null,
      controls: summary(results),
      panels: (results.panels ?? []).map((p) => ({ control: p.control, kind: p.kind, how: p.how, root: p.rootUia, items: p.items.length, closedBy: p.closedBy })),
      sliders: (results.sliders ?? []).map((s) => ({ selector: s.selector, runs: s.runs.map((r) => ({ variant: r.variant, fraction: r.fraction, effect: r.effect, error: r.error })) })),
      notApplicable: results.notApplicable,
      error: results.error,
    },
    null,
    2,
  ),
);
process.exit(exitCode);
