// L3 cases of the player screen of the Netflix driver (AD-19, ticket 4.16): `watch` on the nine cleaned fixtures of the player (the bar, the panels of
// the speed, the episodes and the volume, the prompts and the overlays), in a real headless Edge, through the transport of the host. The panel of audio
// and subtitles has its cases in `netflix-detail.edge.test.ts` (ticket 10). The file is outside `tsc` (see harness.ts). Run by `npm run test:edge`;
// none of the cases skips.
//
// Every case asserts the behaviour that holds on every cleaned dump of its screen (AD-19, "an L3 case does not depend on the content of a dump"):
// the name and the `root` of the screen, the driver selector that the ring stands on, the place of the ring in the window, its place against the
// one before (the index in the DOM order, `left`), the `id` of the ringed element, the `target` of the `actionResult`, the `handled` of the
// `backResult`, the count of the clicks on a target and the kinds of the events on it (`isTrusted: false`). No label, no text of a button and no
// fixed count of items: a loop over the items has its limit from the DOM. What the L2 tests of this screen check and L3 cannot repeat is in the
// plan of the ticket.
// The fixtures hold no script of the service. The state of the page that a case needs (a counter of the clicks, a log of the events, the volume of
// the video) is put in the page by `Runtime.evaluate` before the key. The driver runs unchanged. Every case stands on its fixture files by
// `fixtureSuite` and `fixtureCase`, starts its own Edge, and ends with `expect(run.errors).toEqual([])`. The cases of the bar end their keys
// well before the 6 s after which the driver takes the ring off the bar.
import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { afterEach, describe, expect, it } from 'vitest';
import { fixtureCase, fixtureSuite } from './fixture-cases';
import { launchEdge, type EdgeRun } from './harness';
import { act, back, messagesOf, ringInWindow, ringState, type RingProbe, type RingState } from './page-steps';

const FIXTURES_DIR = fileURLToPath(new URL('../drivers/netflix/fixtures/', import.meta.url));
const MANIFEST_FILE = join(FIXTURES_DIR, '..', 'manifest.json');

// The selectors of the driver that a case stands on (`web/page/drivers/netflix/watch-dom.ts`, `watch-bar-controller.ts`, `watch-panel-kinds.ts`).
const WATCH = '[data-uia="watch-video"]';
const PLAYER = '[data-uia="player"]';
const TIMELINE = '[data-uia="timeline"]';
const PLAY_PAUSE = '[data-uia^="control-play-pause-"]';
const EPISODES_BUTTON = '[data-uia="control-episodes"]';
const SPEED_BUTTON = '[data-uia="control-speed"]';
const VOLUME_BUTTON = '[data-uia^="control-volume-"]';
// The buttons of the row of the bar that take the ring, in the order of the DOM.
const BAR_ITEMS = [
  PLAY_PAUSE,
  '[data-uia="control-back10"]',
  '[data-uia="control-forward10"]',
  VOLUME_BUTTON,
  '[data-uia="control-next"]',
  EPISODES_BUTTON,
  '[data-uia="control-audio-subtitle"]',
  SPEED_BUTTON,
].join(', ');
const PROMPTS = '[data-uia^="player-skip-"], [data-uia^="next-episode-seamless-button"]';
// An overlay button is a button of the view that is not a part of the chrome of the player.
const OVERLAY_ITEM = `${WATCH} button:not([data-uia^="control-"], [data-uia^="controls-"], [data-uia="timeline"], [data-uia="nfplayer-exit"], [data-uia="watch-credits-seamless-button"], ${PROMPTS})`;
const SPEED_ROOT = '[data-uia="watch-video-speed-controls"]';
const SPEED_ITEM = '[data-uia^="playback-speed-item"]';
const SPEED_ACTIVE = '[data-uia="playback-speed-item-active"]';
const EPISODE_LIST = '[data-uia="episode-pane"]';
const EPISODE_ROOT = '[data-uia="selector-episode"]';
const EPISODE_ITEM = '[data-uia="episode-pane-item"]';
const EPISODE_BACK = '[data-uia="episode-pane-back"]';
const EPISODE_NOW = `${EPISODE_ITEM}:has([data-uia="episode-pane-item-now-playing"])`;
const VOLUME_ROOT = '[data-uia="watch-video-volume-content"]';
const SCRUBBER = '[data-uia="scrubber"]';
// The limit of the wait for a ring that the runtime sets on a tick (ms of the page).
const RING_LIMIT_MS = 10_000;

// What each probe tells about the ringed element; the key of `matches` is the name of the case, the value is a selector of the driver.
const SELECTORS: Record<string, string> = {
  playPause: PLAY_PAUSE,
  bar: BAR_ITEMS,
  timeline: TIMELINE,
  prompt: PROMPTS,
  overlay: OVERLAY_ITEM,
  episodesButton: EPISODES_BUTTON,
  speedButton: SPEED_BUTTON,
  volumeButton: VOLUME_BUTTON,
  speedItem: SPEED_ITEM,
  speedActive: SPEED_ACTIVE,
  episodeItem: EPISODE_ITEM,
  episodeBack: EPISODE_BACK,
  episodeNow: EPISODE_NOW,
  scrubber: SCRUBBER,
};
const BAR_PROBE: RingProbe = { selectors: SELECTORS, row: { container: WATCH, item: BAR_ITEMS } };
const OVERLAY_PROBE: RingProbe = { selectors: SELECTORS, row: { container: WATCH, item: OVERLAY_ITEM } };
const SPEED_PROBE: RingProbe = { selectors: SELECTORS, row: { container: SPEED_ROOT, item: SPEED_ITEM } };
const EPISODE_PROBE: RingProbe = { selectors: SELECTORS, row: { container: EPISODE_LIST, item: `${EPISODE_BACK}, ${EPISODE_ITEM}` } };
const PLAIN_PROBE: RingProbe = { selectors: SELECTORS };

let run: EdgeRun | null = null;
const roots: string[] = [];

function newRoot(): string {
  const root = mkdtempSync(join(tmpdir(), 'ms-l3-root-'));
  roots.push(root);
  return root;
}

afterEach(async () => {
  const current = run;
  run = null;
  try {
    if (current !== null) await current.close();
  } finally {
    for (const root of roots.splice(0)) rmSync(root, { recursive: true, force: true });
  }
});

// The screen that the list `fixtures/screens.json` gives for the file: the driver has to report the same.
function listedScreen(file: string): string {
  const list = JSON.parse(readFileSync(join(FIXTURES_DIR, 'screens.json'), 'utf8')) as Array<{ file: string; screen: string }>;
  const entry = list.find((item) => item.file === file);
  if (entry === undefined) throw new Error(`no entry for ${file} in screens.json`);
  return entry.screen;
}

function startUrl(): string {
  return (JSON.parse(readFileSync(MANIFEST_FILE, 'utf8')) as { startUrl: string }).startUrl;
}

/** Starts Edge, opens the fixture under the address of the player (the driver knows `watch` by the address) and waits for the `hello` of the page. */
async function start(file: string): Promise<EdgeRun> {
  run = await launchEdge({ tempRoot: newRoot() });
  await run.openFixture({ driver: 'netflix', file, url: new URL('/watch/1', startUrl()).href });
  await run.waitMessage((message) => message.type === 'hello');
  return run;
}

/** The first `screen` message of the document: its payload. */
async function screenOf(current: EdgeRun): Promise<{ name: string; root: boolean }> {
  return (await current.waitMessage((message) => message.type === 'screen')).payload as { name: string; root: boolean };
}

function describeRing(ring: RingState): string {
  return JSON.stringify(ring);
}

/** The rule of every case: one ring, on the kind of element the case names, in the window, with no sideways scroll. */
function expectRing(ring: RingState, kind: string): void {
  expect(ring.count, `the ring is not on one element: ${describeRing(ring)}`).toBe(1);
  expect(ring.matches[kind], `the ring is not on a ${kind}: ${describeRing(ring)}`).toBe(true);
  expect(ringInWindow(ring), `the ring is not in the window: ${describeRing(ring)}`).toBe(true);
  expect(ring.scrollX, `the document scrolled sideways: ${describeRing(ring)}`).toBe(0);
}

/** `expect` on a key: the page answers `handled` and reports the target. */
async function key(current: EdgeRun, name: string, probe: RingProbe): Promise<{ target: string | undefined; ring: RingState }> {
  const step = await act(current, name, probe);
  expect(step.result, `deliver of ${name}`).toBe('handled');
  return { target: step.target, ring: step.ring };
}

/**
 * The ring of a prompt, an overlay or a panel appears on a tick of the runtime after the screen, not at the `screen` message: waits in the page
 * until an element has the inline ring or the limit of the page is over, then reads it. The wait is for a state, never for a fixed time (DW-463).
 */
async function ringWhenSet(current: EdgeRun, probe: RingProbe): Promise<RingState> {
  const reply = await current.cdp.send(
    'Runtime.evaluate',
    {
      expression: `new Promise((done) => {
        const limit = performance.now() + ${RING_LIMIT_MS};
        const look = () => {
          const rings = [...document.querySelectorAll('*')].filter((element) => element.style.getPropertyValue('box-shadow') !== '');
          if (rings.length > 0 || performance.now() > limit) done(rings.length);
          else requestAnimationFrame(look);
        };
        look();
      })`,
      awaitPromise: true,
      returnByValue: true,
    },
    { timeoutMs: RING_LIMIT_MS + 5_000 },
  );
  if (reply.exceptionDetails) throw new Error(`the wait for the ring failed: ${reply.exceptionDetails.exception?.description?.slice(0, 200) ?? reply.exceptionDetails.text}`);
  return ringState(current, probe);
}

/** The number of the elements of the document that match `selector`: the upper limit of a walk. */
async function countOf(current: EdgeRun, selector: string): Promise<number> {
  return (await current.cdp.evaluate(`document.querySelectorAll(${JSON.stringify(selector)}).length`)) as number;
}

/** The count of the clicks on the target of the counter (`window.__l3Clicks[name]`). */
async function clicksOn(current: EdgeRun, name: string): Promise<number> {
  return (await current.cdp.evaluate(`(window.__l3Clicks || {})[${JSON.stringify(name)}] || 0`)) as number;
}

interface LoggedEvent {
  type: string;
  trusted: boolean;
  /** The `data-uia` of the target of the event, so that a failure message names the element. */
  uia: string;
}

/** The events that the log `name` holds (`window.__l3Events[name]`), in the order they came. */
async function eventsOf(current: EdgeRun, name: string): Promise<LoggedEvent[]> {
  return (await current.cdp.evaluate(`(window.__l3Events || {})[${JSON.stringify(name)}] || []`)) as LoggedEvent[];
}

// Page state of a case (put in the page before the key; the capture phase on the document comes before the handler of the driver).

/** Counts the clicks on `selector` as `name`; the click is cancelled, as the fixture holds no address to go to. */
function countClicks(name: string, selector: string): string {
  return `(() => {
    const clicks = (window.__l3Clicks = window.__l3Clicks || {});
    document.addEventListener('click', (event) => {
      if (event.target.closest(${JSON.stringify(selector)}) === null) return;
      clicks[${JSON.stringify(name)}] = (clicks[${JSON.stringify(name)}] || 0) + 1;
      event.preventDefault();
    }, true);
    return true;
  })()`;
}

/** Logs the events of the types `types` on `selector` as `name`, with the `isTrusted` of each (`enter` and `leave` do not bubble, but the capture phase sees them). */
function logEvents(name: string, selector: string, types: readonly string[]): string {
  return `(() => {
    const log = (window.__l3Events = window.__l3Events || {});
    log[${JSON.stringify(name)}] = [];
    for (const type of ${JSON.stringify(types)}) {
      document.addEventListener(type, (event) => {
        if (!(event.target instanceof Element) || event.target.closest(${JSON.stringify(selector)}) === null) return;
        log[${JSON.stringify(name)}].push({ type: event.type, trusted: event.isTrusted, uia: event.target.getAttribute('data-uia') || '' });
      }, true);
    }
    return true;
  })()`;
}

const POINTER_EVENTS = ['pointerover', 'pointerenter', 'pointermove', 'pointerdown', 'pointerup', 'mouseover', 'mouseenter', 'mousemove', 'mousedown', 'mouseup'];
const HOVER_ONLY = ['pointerover', 'pointerenter', 'mouseover', 'mouseenter'];
const EXIT_EVENTS = ['pointerout', 'pointerleave', 'mouseout', 'mouseleave'];

function expectUntrusted(events: readonly LoggedEvent[], what: string): void {
  expect(events.length, `${what}: no event`).toBeGreaterThanOrEqual(1);
  expect(
    events.filter((event) => event.trusted),
    `${what}: ${JSON.stringify(events)}`,
  ).toEqual([]);
}

/** The case that every file has: the screen is `watch`, not a root screen, as `screens.json` lists it; one `hello`. */
function screenCase(file: string): void {
  fixtureCase([file], 'reports the screen watch under the watch address and not as a root screen', async () => {
    const current = await start(file);
    const screen = await screenOf(current);

    expect(screen.name).toBe(listedScreen(file));
    expect(screen).toEqual({ name: 'watch', root: false });
    expect(messagesOf(current, 'hello')).toHaveLength(1);
    expect(current.errors).toEqual([]);
  });
}

/** ↓ shows the bar and puts the ring on the play/pause button; leaves the ring state of that step. */
async function ringPlayPause(current: EdgeRun): Promise<RingState> {
  const down = await key(current, 'down', BAR_PROBE);
  expect(down.target).toBe('ring');
  expectRing(down.ring, 'playPause');
  expectRing(down.ring, 'bar');
  return down.ring;
}

/** OK on a prompt: the one ring on it with no key, ↑ gives `none`, OK clicks it once and answers `prompt`. */
async function expectPromptCase(current: EdgeRun): Promise<void> {
  await screenOf(current);
  await current.cdp.evaluate(countClicks('prompt', PROMPTS));
  const ring = await ringWhenSet(current, PLAIN_PROBE);
  expectRing(ring, 'prompt');

  const up = await key(current, 'up', PLAIN_PROBE);
  expect(up.target).toBe('none');
  expect(up.ring.id, describeRing(up.ring)).toBe(ring.id);

  const ok = await key(current, 'ok', PLAIN_PROBE);
  expect(ok.target).toBe('prompt');
  expect(await clicksOn(current, 'prompt')).toBe(1);
  expect(current.errors).toEqual([]);
}

// --- the bar --------------------------------------------------------------------------------------------------------------------------------

fixtureSuite(['watch.html'], 'L3 watch: watch.html', () => {
  screenCase('watch.html');

  fixtureCase(['watch.html'], 'shows the bar on down, walks the ring along it to its ends, goes up to the timeline and back down, and hides the ring on Back', async () => {
    const current = await start('watch.html');
    await screenOf(current);
    await current.cdp.evaluate(logEvents('wake', PLAYER, ['pointermove', 'mousemove']));
    const buttons = await countOf(current, BAR_ITEMS);
    expect(buttons, 'the bar has buttons').toBeGreaterThan(1);

    const first = await ringPlayPause(current);
    // The bar is awake: the driver moves the pointer over the player (an event that is not trusted).
    expectUntrusted(await eventsOf(current, 'wake'), 'the pointer moves on the player');

    // Right along the bar: one button at a time, to the last one; the limit is the count of its buttons.
    let ring = first;
    let steps = 0;
    for (; steps <= buttons; steps++) {
      const before = ring;
      const moved = await key(current, 'right', BAR_PROBE);
      if (moved.target === 'none') {
        expect(moved.ring.id, describeRing(moved.ring)).toBe(before.id);
        break;
      }
      expect(moved.target, `right ${steps}`).toBe('ring');
      ring = moved.ring;
      expectRing(ring, 'bar');
      expect(ring.index, describeRing(ring)).toBe(before.index + 1);
      expect(ring.left, describeRing(ring)).toBeGreaterThan(before.left);
    }
    expect(steps, `the end of the bar was not reached within ${buttons} steps`).toBeLessThan(buttons);
    // The row of the probe is the row of the bar: its last button is the end.
    expect(ring.index, describeRing(ring)).toBe(ring.rowSize - 1);

    const left = await key(current, 'left', BAR_PROBE);
    expect(left.target).toBe('ring');
    expectRing(left.ring, 'bar');
    expect(left.ring.index, describeRing(left.ring)).toBe(ring.index - 1);
    expect(left.ring.left, describeRing(left.ring)).toBeLessThan(ring.left);

    // Up: the timeline above the row; up again has no level above; down brings the ring back to the button it left.
    const up = await key(current, 'up', BAR_PROBE);
    expect(up.target).toBe('ring');
    expectRing(up.ring, 'timeline');
    const top = await key(current, 'up', BAR_PROBE);
    expect(top.target).toBe('none');
    expect(top.ring.id, describeRing(top.ring)).toBe(up.ring.id);
    const down = await key(current, 'down', BAR_PROBE);
    expect(down.target).toBe('ring');
    expectRing(down.ring, 'bar');
    expect(down.ring.id, describeRing(down.ring)).toBe(left.ring.id);

    const answer = await back(current);
    expect(answer.handled).toBe(true);
    expect((await ringState(current, BAR_PROBE)).count).toBe(0);
    expect(messagesOf(current, 'hello')).toHaveLength(1);
    expect(current.errors).toEqual([]);
  });
});

fixtureSuite(['watch-bar.html'], 'L3 watch: watch-bar.html', () => {
  screenCase('watch-bar.html');

  fixtureCase(['watch-bar.html'], 'puts the ring on the play/pause button of the bar on down', async () => {
    const current = await start('watch-bar.html');
    await screenOf(current);
    const ring = await ringPlayPause(current);
    expect(ring.index, describeRing(ring)).toBe(0);
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['watch-bar.html'], 'clicks the play/pause button once on OK and answers player', async () => {
    const current = await start('watch-bar.html');
    await screenOf(current);
    await current.cdp.evaluate(countClicks('playPause', PLAY_PAUSE));
    await ringPlayPause(current);

    const ok = await key(current, 'ok', BAR_PROBE);
    expect(ok.target).toBe('player');
    expect(await clicksOn(current, 'playPause')).toBe(1);
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['watch-bar.html'], 'opens a panel of the bar on OK with the pointer and no click, and gives none on the second OK', async () => {
    const current = await start('watch-bar.html');
    await screenOf(current);
    await current.cdp.evaluate(countClicks('episodes', EPISODES_BUTTON));
    await current.cdp.evaluate(logEvents('hover', EPISODES_BUTTON, HOVER_ONLY));
    let ring = await ringPlayPause(current);
    // Right to the button of the episodes; the limit is the count of the buttons of the bar.
    const buttons = ring.rowSize;
    for (let step = 0; step < buttons && !ring.matches['episodesButton']; step++) {
      const moved = await key(current, 'right', BAR_PROBE);
      expect(moved.target, `right ${step}`).toBe('ring');
      ring = moved.ring;
    }
    expectRing(ring, 'episodesButton');

    const first = await key(current, 'ok', BAR_PROBE);
    expect(first.target).toBe('panel');
    expectUntrusted(await eventsOf(current, 'hover'), 'the pointer arrives on the button of the panel');
    expect(await clicksOn(current, 'episodes')).toBe(0);
    // The panel is still opening: a second OK within the wait of the driver does nothing.
    const second = await key(current, 'ok', BAR_PROBE);
    expect(second.target).toBe('none');
    expect(await clicksOn(current, 'episodes')).toBe(0);
    expect(current.errors).toEqual([]);
  });
});

// --- the prompts ----------------------------------------------------------------------------------------------------------------------------

fixtureSuite(['watch-skip-intro.html'], 'L3 watch: watch-skip-intro.html', () => {
  screenCase('watch-skip-intro.html');

  fixtureCase(['watch-skip-intro.html'], 'puts the ring on the prompt with no key, says none on up and clicks the prompt once on OK', async () => {
    const current = await start('watch-skip-intro.html');
    await expectPromptCase(current);
  });

  fixtureCase(['watch-skip-intro.html'], 'moves the ring to the bar on down and back to the same prompt on Back', async () => {
    const current = await start('watch-skip-intro.html');
    await screenOf(current);
    const prompt = await ringWhenSet(current, PLAIN_PROBE);
    expectRing(prompt, 'prompt');

    await ringPlayPause(current);
    const answer = await back(current);
    expect(answer.handled).toBe(true);
    const returned = await ringWhenSet(current, PLAIN_PROBE);
    expectRing(returned, 'prompt');
    expect(returned.id, describeRing(returned)).toBe(prompt.id);
    expect(messagesOf(current, 'hello')).toHaveLength(1);
    expect(current.errors).toEqual([]);
  });
});

fixtureSuite(['watch-next-episode.html'], 'L3 watch: watch-next-episode.html', () => {
  screenCase('watch-next-episode.html');

  fixtureCase(['watch-next-episode.html'], 'puts the ring on the prompt with no key, says none on up and clicks the prompt once on OK', async () => {
    const current = await start('watch-next-episode.html');
    await expectPromptCase(current);
  });
});

// --- the overlays ---------------------------------------------------------------------------------------------------------------------------

/** The cases of an overlay: the ring is on its main button with no key, right goes to the next button, left comes back, OK clicks the main button once. */
function overlaySuite(file: string): void {
  fixtureSuite([file], `L3 watch: ${file}`, () => {
    screenCase(file);

    fixtureCase([file], 'puts the ring on the main button of the overlay, moves it along the overlay and clicks the main button once on OK', async () => {
      const current = await start(file);
      await screenOf(current);
      await current.cdp.evaluate(countClicks('overlay', OVERLAY_ITEM));
      // The main button: the first one with `continue` in its `data-uia`, else the first one of the overlay.
      const main = (await current.cdp.evaluate(`(() => {
        const items = [...document.querySelectorAll(${JSON.stringify(OVERLAY_ITEM)})];
        const found = items.findIndex((item) => /continue/i.test(item.getAttribute('data-uia') || ''));
        return found < 0 ? 0 : found;
      })()`)) as number;
      const ring = await ringWhenSet(current, OVERLAY_PROBE);
      expectRing(ring, 'overlay');
      expect(ring.rowSize, describeRing(ring)).toBeGreaterThan(1);
      expect(ring.index, describeRing(ring)).toBe(main);

      const right = await key(current, 'right', OVERLAY_PROBE);
      expect(right.target).toBe('ring');
      expectRing(right.ring, 'overlay');
      expect(right.ring.index, describeRing(right.ring)).toBe(ring.index + 1);
      const left = await key(current, 'left', OVERLAY_PROBE);
      expect(left.target).toBe('ring');
      expect(left.ring.id, describeRing(left.ring)).toBe(ring.id);

      const ok = await key(current, 'ok', OVERLAY_PROBE);
      expect(ok.target).toBe('overlay');
      expect(await clicksOn(current, 'overlay')).toBe(1);
      expect(current.errors).toEqual([]);
    });
  });
}

overlaySuite('watch-series-end.html');
overlaySuite('watch-still-watching.html');

// --- the panels -----------------------------------------------------------------------------------------------------------------------------

fixtureSuite(['watch-speed.html'], 'L3 watch: watch-speed.html', () => {
  screenCase('watch-speed.html');

  fixtureCase(['watch-speed.html'], 'puts the ring on the active speed, walks it along the speeds to the left edge, says none up and down and clicks the speed once on OK', async () => {
    const current = await start('watch-speed.html');
    await screenOf(current);
    await current.cdp.evaluate(countClicks('speed', SPEED_ITEM));
    let ring = await ringWhenSet(current, SPEED_PROBE);
    expectRing(ring, 'speedActive');
    expectRing(ring, 'speedItem');
    const items = ring.rowSize;
    expect(items, describeRing(ring)).toBeGreaterThan(2);

    // Left to the first speed, one at a time; the limit is the count of the speeds. The speeds do not wrap.
    let steps = 0;
    for (; steps <= items; steps++) {
      const before = ring;
      const moved = await key(current, 'left', SPEED_PROBE);
      if (moved.target === 'none') {
        expect(moved.ring.id, describeRing(moved.ring)).toBe(before.id);
        break;
      }
      expect(moved.target, `left ${steps}`).toBe('ring');
      ring = moved.ring;
      expectRing(ring, 'speedItem');
      expect(ring.index, describeRing(ring)).toBe(before.index - 1);
      expect(ring.left, describeRing(ring)).toBeLessThan(before.left);
    }
    expect(steps, `the first speed was not reached within ${items} steps`).toBeLessThan(items);
    expect(ring.index, describeRing(ring)).toBe(0);

    const right = await key(current, 'right', SPEED_PROBE);
    expect(right.target).toBe('ring');
    expectRing(right.ring, 'speedItem');
    expect(right.ring.index, describeRing(right.ring)).toBe(1);
    for (const name of ['up', 'down']) {
      const same = await key(current, name, SPEED_PROBE);
      expect(same.target, name).toBe('none');
      expect(same.ring.id, `${name}: ${describeRing(same.ring)}`).toBe(right.ring.id);
    }

    const ok = await key(current, 'ok', SPEED_PROBE);
    expect(ok.target).toBe('panel');
    expect(await clicksOn(current, 'speed')).toBe(1);
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['watch-speed.html'], 'closes the panel on Back with exit events that are not trusted, rings the button of the panel and gives none on OK', async () => {
    const current = await start('watch-speed.html');
    await screenOf(current);
    await current.cdp.evaluate(logEvents('exit', SPEED_ROOT, EXIT_EVENTS));
    expectRing(await ringWhenSet(current, SPEED_PROBE), 'speedItem');

    const answer = await back(current);
    expect(answer.handled).toBe(true);
    expectUntrusted(await eventsOf(current, 'exit'), 'the exit events on the root of the panel');
    const button = await ringWhenSet(current, BAR_PROBE);
    expectRing(button, 'speedButton');

    const ok = await key(current, 'ok', BAR_PROBE);
    expect(ok.target).toBe('none');
    expect(messagesOf(current, 'hello')).toHaveLength(1);
    expect(current.errors).toEqual([]);
  });
});

fixtureSuite(['watch-episodes.html'], 'L3 watch: watch-episodes.html', () => {
  screenCase('watch-episodes.html');

  fixtureCase(['watch-episodes.html'], 'puts the ring on the episode that plays, walks it down to the last one and up to the back item, and says none to the sides', async () => {
    const current = await start('watch-episodes.html');
    await screenOf(current);
    let ring = await ringWhenSet(current, EPISODE_PROBE);
    expectRing(ring, 'episodeNow');
    const items = ring.rowSize;
    expect(items, describeRing(ring)).toBeGreaterThan(2);

    // Down to the last episode; the limit is the count of the items of the list. The list does not wrap.
    let steps = 0;
    for (; steps <= items; steps++) {
      const before = ring;
      const moved = await key(current, 'down', EPISODE_PROBE);
      if (moved.target === 'none') {
        expect(moved.ring.id, describeRing(moved.ring)).toBe(before.id);
        break;
      }
      expect(moved.target, `down ${steps}`).toBe('ring');
      ring = moved.ring;
      expectRing(ring, 'episodeItem');
      expect(ring.index, describeRing(ring)).toBe(before.index + 1);
      expect(ring.top, describeRing(ring)).toBeGreaterThan(before.top);
    }
    expect(steps, `the last episode was not reached within ${items} steps`).toBeLessThan(items);
    expect(ring.index, describeRing(ring)).toBe(items - 1);

    // Up to the first item of the list, the one that goes back to the seasons.
    for (steps = 0; steps <= items && ring.index > 0; steps++) {
      const before = ring;
      const moved = await key(current, 'up', EPISODE_PROBE);
      expect(moved.target, `up ${steps}`).toBe('ring');
      ring = moved.ring;
      expectRing(ring, ring.index === 0 ? 'episodeBack' : 'episodeItem');
      expect(ring.index, describeRing(ring)).toBe(before.index - 1);
    }
    expect(ring.index, describeRing(ring)).toBe(0);
    for (const name of ['up', 'left', 'right']) {
      const same = await key(current, name, EPISODE_PROBE);
      expect(same.target, name).toBe('none');
      expect(same.ring.id, `${name}: ${describeRing(same.ring)}`).toBe(ring.id);
    }
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['watch-episodes.html'], 'clicks the episode once on OK, answers panel and takes the ring off', async () => {
    const current = await start('watch-episodes.html');
    await screenOf(current);
    await current.cdp.evaluate(countClicks('episode', EPISODE_ITEM));
    expectRing(await ringWhenSet(current, EPISODE_PROBE), 'episodeNow');

    const ok = await key(current, 'ok', EPISODE_PROBE);
    expect(ok.target).toBe('panel');
    expect(await clicksOn(current, 'episode')).toBe(1);
    expect(ok.ring.count, describeRing(ok.ring)).toBe(0);
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['watch-episodes.html'], 'closes the panel on Back and puts the ring on the button of the episodes', async () => {
    const current = await start('watch-episodes.html');
    await screenOf(current);
    expectRing(await ringWhenSet(current, EPISODE_PROBE), 'episodeNow');

    const answer = await back(current);
    expect(answer.handled).toBe(true);
    expectRing(await ringWhenSet(current, BAR_PROBE), 'episodesButton');
    expect(messagesOf(current, 'hello')).toHaveLength(1);
    expect(current.errors).toEqual([]);
  });
});

fixtureSuite(['watch-volume.html'], 'L3 watch: watch-volume.html', () => {
  screenCase('watch-volume.html');

  fixtureCase(['watch-volume.html'], 'puts the ring on the slider, says none on left, right and OK, none up at the full volume and a pointer sequence on the slider at half', async () => {
    const current = await start('watch-volume.html');
    await screenOf(current);
    await current.cdp.evaluate(countClicks('slider', SCRUBBER));
    await current.cdp.evaluate(logEvents('slider', SCRUBBER, POINTER_EVENTS));
    const ring = await ringWhenSet(current, PLAIN_PROBE);
    expectRing(ring, 'scrubber');

    for (const name of ['left', 'right', 'ok']) {
      const same = await key(current, name, PLAIN_PROBE);
      expect(same.target, name).toBe('none');
      expect(same.ring.id, `${name}: ${describeRing(same.ring)}`).toBe(ring.id);
    }
    // The video has no source: its volume is the state that the case sets, as the handler of the service does after a press.
    await current.cdp.evaluate(`(() => { document.querySelector('video').volume = 1; return true; })()`);
    const full = await key(current, 'up', PLAIN_PROBE);
    expect(full.target).toBe('none');
    expect(await clicksOn(current, 'slider')).toBe(0);

    await current.cdp.evaluate(`(() => { document.querySelector('video').volume = 0.5; return true; })()`);
    const up = await key(current, 'up', PLAIN_PROBE);
    expect(up.target).toBe('panel');
    expect(await clicksOn(current, 'slider')).toBe(1);
    const events = await eventsOf(current, 'slider');
    expectUntrusted(events, 'the pointer sequence on the slider');
    expect(
      events.map((event) => event.type),
      JSON.stringify(events),
    ).toEqual(expect.arrayContaining(['pointerdown', 'pointerup']));
    const down = await key(current, 'down', PLAIN_PROBE);
    expect(down.target).toBe('panel');
    expect(await clicksOn(current, 'slider')).toBe(2);
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['watch-volume.html'], 'closes the panel on Back and puts the ring on the volume button', async () => {
    const current = await start('watch-volume.html');
    await screenOf(current);
    expectRing(await ringWhenSet(current, PLAIN_PROBE), 'scrubber');

    const answer = await back(current);
    expect(answer.handled).toBe(true);
    expectRing(await ringWhenSet(current, BAR_PROBE), 'volumeButton');
    expect(messagesOf(current, 'hello')).toHaveLength(1);
    expect(current.errors).toEqual([]);
  });
});

// No Edge and no `meta`: the screens that the cases of this file expect are the ones that `screens.json` lists. It also keeps the file from
// ending with no case at all when a fresh dump holds none of the files above (a file with no case fails in Vitest).
describe('L3 watch: the list of the screens', () => {
  it('screens.json gives each fixture of this file the screen that its cases expect', () => {
    const files = [
      'watch.html',
      'watch-bar.html',
      'watch-skip-intro.html',
      'watch-next-episode.html',
      'watch-series-end.html',
      'watch-still-watching.html',
      'watch-speed.html',
      'watch-episodes.html',
      'watch-volume.html',
    ];
    expect(Object.fromEntries(files.map((file) => [file, listedScreen(file)]))).toEqual(Object.fromEntries(files.map((file) => [file, 'watch'])));
  });
});
