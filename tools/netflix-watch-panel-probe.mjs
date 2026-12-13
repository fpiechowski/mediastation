// Probe of the audio and subtitle panel of the Netflix player (ticket 12.9, EXPERIENCE W1-W10, DW-159): does the panel open and
// close from page events the driver can make (all `isTrusted: false`, AD-1 sends no key but `Space`, `ArrowLeft`, `ArrowRight`),
// what its DOM looks like, the background under its items for the ring variant (DESIGN `focus-ring-injected-inset`), and whether a
// ring or a scroll inside it moves the page. Not product code, and it never touches `profiles\netflix`: like
// `tools/netflix-dump-screens.mjs` it works on a copy without caches in a temp folder, on a port outside AD-11, over raw CDP without
// `Runtime.enable`, with `CalculateNativeWinOcclusion` off instead of the foreground. The shared parts are in
// `tools/netflix-probe-common.mjs`. Raw evidence (HTML, screenshots, item text) has account data, so it goes to
// `%LOCALAPPDATA%\MediaStation\logs\watch-panel-probe-<ts>`, outside the repo.
//
// The account: only the title of a `progress-card` starts (already in its history), by address, and by default only without the profile
// gate (it never chooses a profile). `--pass-gate` is the exception: on the profile copy it clicks the gate tile at index 1 (the second
// one) like the bar probe (at most 8 clicks), and that tile can be another member's or a kids profile, whose history the title then comes from. The probe pauses it as soon as it plays, plays it again for the openers tried on a playing video (a few
// seconds each) and pauses it once the panel is open. The position to come back to is read before the navigation, from the page model
// of /browse (DW-180, `resumeRule` in the common module), so a title that did not start at the account's position still goes back to it;
// at the end, also after a failure, the player is paused and seeks back to that position (a title that never played is only paused). Besides reads it plays, pauses and seeks the
// video and sends untrusted events through `Runtime.evaluate`. It never clicks an item of the panel, so the audio and subtitle choice of
// the account stays as it is (the choice belongs to the epic's acceptance, J5).
//
// Refuses (code 2) like the dump probe: MediaStation running, profile in use, port answering, `foreground.lock` held. No session, the
// profile gate, `limit` or a position mismatch is code 2 with a reason, another error code 1. Output: JSON on stdout without titles or
// addresses, with `resume {source, beforeNavS, atLoadS, targetS, endT, endOk}`.
// AD-21 (ticket 6.13): refuses (code 2, `not-under-runner`) outside `tools/live-run.ps1`, that is without MS_FOREGROUND_LOCK_OWNER, unless a person
// passes `--manual`. An agent does not pass `--manual`.
//   node tools/netflix-watch-panel-probe.mjs [--pass-gate] [--manual]
import { mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { BASE, LIMIT_PATTERN, NotApplicable, SNAPSHOT, VIDEO_WAIT_MS, call, dataRoot, describeNew, dispatch, exists, handlers, installSpy, openBrowse, pauseVideo, read, playingVideoId, readResumeBefore, redactVideoId, refuseOnBlocks, resumeRule, seekBackAndVerify, sleep, startSession, stampNow, stopSession, takeEvents, uiaCounts, waitFor } from './netflix-probe-common.mjs';

const CDP_PORT = 9434;
// Off by default (the 12.9 rule: no profile is chosen). `--pass-gate` passes the gate on the profile copy as the bar probe does (tile 1, at most 8 clicks).
const PASS_GATE = process.argv.includes('--pass-gate');
// The audio and subtitle panel of the player, as `PANEL` in web/page/drivers/netflix/watch-dom.ts (DW-213).
const PANEL = '[data-uia="selector-audio-subtitle"]';

// ── Page functions, evaluated as `(${fn})(arg)` ─────────────────────────────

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
  const { jbvs } = await openBrowse(cdp, { passGate: PASS_GATE, log: (line) => console.error(line) });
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
  // The position to come back to: read once the title plays, because right after `readyState` 2 it can still be before the resume point.
  if (!(await waitFor(cdp, `(()=>{const v=document.querySelector('video');return !!v&&!v.paused&&v.currentTime>0.5;})()`, 15_000))) throw new NotApplicable('not playing');
  const start = await cdp.evaluate(call(playerState));
  results.start = start;
  // DW-364: the id the player reports must be the one of the bookmark entry; the ids stay out of the results (only `videoId.check`).
  results.resume = redactVideoId(resumeRule(before, start.t, await read(cdp, call(playingVideoId))));
  if (results.resume.otherVideo) throw new NotApplicable('another video started than the one with the bookmark, so no seek back (DW-364)');
  if (results.resume.mismatch) throw new NotApplicable(`resume point mismatch: the title started ${Math.round(Math.abs(start.t - before.beforeNavS))} s from the position before the navigation (DW-180)`);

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

await refuseOnBlocks(CDP_PORT);

const outDir = join(dataRoot, 'logs', `watch-panel-probe-${stampNow()}`);
mkdirSync(outDir, { recursive: true });
const results = { computer: process.env.COMPUTERNAME, outDir, attempts: [], closes: [] };
const session = {};
let exitCode = 0;
try {
  const cdp = await startSession(CDP_PORT, 'netflix-panel-', session);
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
  // Always paused. With a position (DW-180) the title goes back to where the account was, also after a mismatch or a failure.
  if (cdp) await read(cdp, call(pauseVideo));
  if (cdp && (await seekBackAndVerify(cdp, results.resume))) {
    results.end = await read(cdp, call(playerState));
    if (results.resume.endOk === false && exitCode === 0) {
      results.error = `the position after the seek back is ${results.resume.endS} s, not near ${results.resume.atLoadS} s (DW-180)`;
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
console.log(JSON.stringify({ outDir, exitCode, controlsHidden: results.controlsHidden ?? null, wakers: (results.wakers ?? []).map((w) => `${w.waker}: ${w.woke}`), openAfterWake: results.openAfterWake ?? null, openAfterWake8s: results.openAfterWake8s ?? null, closedAfterWake: results.closedAfterWake ?? null, opener: results.opener ?? null, panelSelector: results.panelSelector ?? null, closer: results.closer ?? null, openPaused: results.openPaused ?? null, resume: results.resume ? { source: results.resume.source, beforeNavS: results.resume.beforeNavS, atLoadS: results.resume.atLoadS, targetS: results.resume.targetS, endT: results.resume.endS ?? null, endOk: results.resume.endOk ?? null } : null, notApplicable: results.notApplicable, error: results.error }, null, 2));
process.exit(exitCode);
