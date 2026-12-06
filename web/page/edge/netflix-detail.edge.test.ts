// L3 cases of the detail screens of the Netflix driver (AD-19, ticket 4.10): `modal`, `title` and the panel of audio and subtitles of `watch`
// on the cleaned fixtures, in a real headless Edge, through the transport of the host. The file is outside `tsc` (see harness.ts). Run by
// `npm run test:edge`; none of the cases skips.
//
// Every case asserts the behaviour that holds on every cleaned dump of its screen (AD-19, "an L3 case does not depend on the content of a
// dump"): the name and the `root` of the screen, the driver selector that the ring stands on, the place of the ring in the window, its
// place against the one before (the index in the DOM order, `left`), the `id` of the ringed element, the `target` of the `actionResult`, the
// `handled` of the `backResult` and the count of the clicks on a target. No label, no `href`, no title, no name of an audio track or of a
// subtitle and no fixed count of items: a loop over the items has its limit from the DOM. What the L2 tests of these screens check and L3
// cannot repeat is in the plan of the ticket.
// The cleaned dumps hold no script of the service. A change of screen in one document is done by a stand-in of the service that the case puts
// in the page before the key (it removes the modal or the panel, changes the address, swaps the body); it does what the service does and
// nothing else, and the driver runs unchanged. Every case stands on its fixture files by `fixtureSuite` and `fixtureCase`, starts its own
// Edge, and ends with `expect(run.errors).toEqual([])`.
import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { afterEach, describe, expect, it } from 'vitest';
import { fixtureCase, fixtureSuite } from './fixture-cases';
import { fixtureSource, launchEdge, type EdgeRun } from './harness';
import { act, back, messagesOf, ringInWindow, ringState, type RingProbe, type RingState } from './page-steps';

const FIXTURES_DIR = fileURLToPath(new URL('../drivers/netflix/fixtures/', import.meta.url));
const MANIFEST_FILE = join(FIXTURES_DIR, '..', 'manifest.json');

// The selectors of the driver that a case stands on (`web/page/drivers/netflix/driver.ts`, `watch-dom.ts`).
const CARD = 'a[data-uia$="-card"]';
const MODAL = '[data-uia="modal-motion-container-DETAIL_MODAL"]';
const CLOSE = '[data-uia="previewModal-closebtn"]';
const PLAY = '[data-uia="play-button"]';
const CARD_ITEM = '[data-uia="titleCard--container"]';
// The actions of a modal: the ones outside a title card of its content.
const ACTION = [PLAY, '[data-uia="add-to-my-list"]', '[data-uia="thumbs-rate-button"]', '[data-uia^="audio-toggle"]', CLOSE].map((part) => `${part}:not(${CARD_ITEM} *)`).join(', ');
const CONTENT = `[data-uia="dropdown-toggle"], ${CARD_ITEM}:not([tabindex="-1"]), [data-uia="section-expand"]`;
const PANEL = '[data-uia="selector-audio-subtitle"]';
const SUBTITLE_SELECTED = '[data-uia^="subtitle-item-selected"]';
const AUDIO_SELECTED = '[data-uia^="audio-item-selected"]';
const PANEL_BUTTON = '[data-uia="control-audio-subtitle"]';
// The limit of the wait for a ring that the runtime sets on a tick (ms of the page).
const RING_LIMIT_MS = 10_000;
const BAR = '[data-uia="controls-standard"]';

// The ring in a modal: the index counts the actions first, then the content, in the order of the DOM.
const MODAL_PROBE: RingProbe = {
  selectors: { play: PLAY, action: ACTION, content: CONTENT, inModal: `${MODAL} *`, card: CARD },
  row: { container: MODAL, item: `${ACTION}, ${CONTENT}` },
};
const CARD_PROBE: RingProbe = { selectors: { card: CARD, inModal: `${MODAL} *` } };
const PANEL_PROBE: RingProbe = {
  selectors: { subtitle: SUBTITLE_SELECTED, audio: AUDIO_SELECTED, inPanel: `${PANEL} li`, panelButton: PANEL_BUTTON },
  row: { container: `${PANEL} ul`, item: 'li' },
};
const BAR_PROBE: RingProbe = { selectors: { panelButton: PANEL_BUTTON, button: `${BAR} button`, inPanel: `${PANEL} li` }, row: { container: BAR, item: 'button' } };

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

/** The address of a page of the service under the origin of the fixtures. */
function pageUrl(path: string): string {
  return new URL(path, startUrl()).href;
}

/** Starts Edge, opens the fixture and waits for the `hello` of the page. */
async function start(file: string, url?: string): Promise<EdgeRun> {
  run = await launchEdge({ tempRoot: newRoot() });
  await run.openFixture({ driver: 'netflix', file, url });
  await run.waitMessage((message) => message.type === 'hello');
  return run;
}

/** The first `screen` message of the document: its payload. */
async function screenOf(current: EdgeRun): Promise<{ name: string; root: boolean }> {
  return (await current.waitMessage((message) => message.type === 'screen')).payload as { name: string; root: boolean };
}

/** The `screen` message that comes after the first `seen` ones: its payload. */
async function nextScreen(current: EdgeRun, seen: number): Promise<{ name: string; root: boolean }> {
  const message = await current.waitMessage((candidate) => candidate.type === 'screen' && messagesOf(current, 'screen').indexOf(candidate) >= seen);
  return message.payload as { name: string; root: boolean };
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
 * The ring of the panel appears on a tick of the runtime after the screen, not at the `screen` message: waits in the page until an element has the
 * inline ring or the limit of the page is over, then reads it. The wait is for a state, never for a fixed time (DW-463).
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
/** The text of a fixture of the source of the run. */
function textOf(file: string): string {
  return readFileSync(join(fixtureSource('netflix').dir, file), 'utf8');
}

/** The text between `<body` and `</body>` of a fixture of the source of the run: what the swap of a body puts in the page. */
function bodyOf(file: string): string {
  const found = /<body[^>]*>([\s\S]*)<\/body>/i.exec(textOf(file));
  if (found === null) throw new Error(`${file} has no body`);
  return found[1]!;
}

/** The number of the elements of the document that match `selector`: the upper limit of a walk. */
async function countOf(current: EdgeRun, selector: string): Promise<number> {
  return (await current.cdp.evaluate(`document.querySelectorAll(${JSON.stringify(selector)}).length`)) as number;
}

/** The count of the clicks on the target of the stand-in (`window.__l3Clicks[name]`). */
async function clicksOn(current: EdgeRun, name: string): Promise<number> {
  return (await current.cdp.evaluate(`(window.__l3Clicks || {})[${JSON.stringify(name)}] || 0`)) as number;
}

// Stand-ins of the service (the page runs them before the key; capture phase on the document, so they come before the handler of the driver).

/** Counts the clicks on `selector` as `name`; `cancel` stops the navigation of the click (the fixture holds no address to go to). */
function countClicks(name: string, selector: string, cancel: boolean): string {
  return `(() => {
    const clicks = (window.__l3Clicks = window.__l3Clicks || {});
    document.addEventListener('click', (event) => {
      if (event.target.closest(${JSON.stringify(selector)}) === null) return;
      clicks[${JSON.stringify(name)}] = (clicks[${JSON.stringify(name)}] || 0) + 1;
      ${cancel ? 'event.preventDefault();' : ''}
    }, true);
    return true;
  })()`;
}

/** What the service does on a click on the close button: the modal leaves the page; `address` (optional) is the address that stays. */
function closeRemovesModal(address?: string): string {
  return `(() => {
    document.addEventListener('click', (event) => {
      if (event.target.closest(${JSON.stringify(CLOSE)}) === null) return;
      const modal = document.querySelector(${JSON.stringify(MODAL)});
      if (modal !== null) modal.remove();
      ${address === undefined ? '' : `history.replaceState({}, '', ${JSON.stringify(address)});`}
    }, true);
    return true;
  })()`;
}

// --- modal ---------------------------------------------------------------------------------------------------------------------------------

fixtureSuite(['modal.html'], 'L3 detail: modal.html', () => {
  fixtureCase(['modal.html'], 'reports the screen modal as a screen that is not a root screen', async () => {
    const current = await start('modal.html');
    const screen = await screenOf(current);

    expect(screen.name).toBe(listedScreen('modal.html'));
    expect(screen).toEqual({ name: 'modal', root: false });
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['modal.html'], 'puts the ring on the play button in the modal with no key', async () => {
    const current = await start('modal.html');
    await screenOf(current);
    const ring = await ringState(current, MODAL_PROBE);

    expectRing(ring, 'play');
    expect(ring.matches['inModal'], describeRing(ring)).toBe(true);
    expect(messagesOf(current, 'actionResult')).toEqual([]);
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['modal.html'], 'moves the ring over the actions, down over the content and back up, and keeps it in the modal', async () => {
    const current = await start('modal.html');
    await screenOf(current);
    const actions = await countOf(current, ACTION);
    const contents = await countOf(current, CONTENT);
    expect(actions, 'the modal has actions').toBeGreaterThan(1);
    expect(contents, 'the modal has content').toBeGreaterThan(1);
    let ring = await ringState(current, MODAL_PROBE);
    expectRing(ring, 'play');

    // Right over the actions: one step less than the actions, then the edge.
    for (let step = 1; step < actions; step++) {
      const before = ring;
      const moved = await key(current, 'right', MODAL_PROBE);
      expect(moved.target, `right ${step}`).toBe('ring');
      ring = moved.ring;
      expectRing(ring, 'action');
      expect(ring.matches['inModal'], describeRing(ring)).toBe(true);
      expect(ring.index, describeRing(ring)).toBe(before.index + 1);
      expect(ring.left, describeRing(ring)).toBeGreaterThan(before.left);
    }
    const edge = await key(current, 'right', MODAL_PROBE);
    expect(edge.target).toBe('none');
    expect(edge.ring.id, describeRing(edge.ring)).toBe(ring.id);

    const left = await key(current, 'left', MODAL_PROBE);
    expect(left.target).toBe('ring');
    expectRing(left.ring, 'action');
    expect(left.ring.index, describeRing(left.ring)).toBe(ring.index - 1);
    expect(left.ring.left, describeRing(left.ring)).toBeLessThan(ring.left);
    ring = left.ring;

    // Down: the content under the actions, one item at a time, until the last one.
    const first = await key(current, 'down', MODAL_PROBE);
    expect(first.target).toBe('ring');
    expectRing(first.ring, 'content');
    expect(first.ring.matches['inModal'], describeRing(first.ring)).toBe(true);
    ring = first.ring;
    let steps = 0;
    for (; steps <= contents; steps++) {
      const before = ring;
      const moved = await key(current, 'down', MODAL_PROBE);
      if (moved.target === 'none') {
        expect(moved.ring.id, describeRing(moved.ring)).toBe(before.id);
        break;
      }
      expect(moved.target, `down ${steps}`).toBe('ring');
      ring = moved.ring;
      expectRing(ring, 'content');
      expect(ring.matches['inModal'], describeRing(ring)).toBe(true);
      expect(ring.index, describeRing(ring)).toBe(before.index + 1);
    }
    expect(steps, `the last content item was not reached within ${contents} steps`).toBeLessThan(contents);

    // Up: back over the content, then from the first content item to an action.
    for (let step = 0; step <= contents; step++) {
      const moved = await key(current, 'up', MODAL_PROBE);
      expect(moved.target, `up ${step}`).toBe('ring');
      expect(moved.ring.matches['inModal'], describeRing(moved.ring)).toBe(true);
      expectRing(moved.ring, moved.ring.matches['action'] ? 'action' : 'content');
      ring = moved.ring;
      if (ring.matches['action']) break;
    }
    expect(ring.matches['action'], `no action within ${contents} steps up: ${describeRing(ring)}`).toBe(true);
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['modal.html'], 'handles Back on the modal with one click on the close button and no ring, and the page behind it is browse', async () => {
    const current = await start('modal.html');
    expect(await screenOf(current)).toEqual({ name: 'modal', root: false });
    await current.cdp.evaluate(countClicks('close', CLOSE, false));
    await current.cdp.evaluate(closeRemovesModal());
    const before = await ringState(current, MODAL_PROBE);
    expectRing(before, 'play');

    const answer = await back(current);
    expect(answer.handled).toBe(true);
    expect(await clicksOn(current, 'close')).toBe(1);
    const after = await nextScreen(current, 1);
    expect(after).toEqual({ name: 'browse', root: true });
    expect((await ringState(current, MODAL_PROBE)).count).toBe(0);
    // The page is the same document: the runtime was not started again.
    expect(messagesOf(current, 'hello')).toHaveLength(1);
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['modal.html'], 'goes back to browse in the same document when the history goes back and the stand-in of the service closes the modal', async () => {
    const current = await start('modal.html');
    expect(await screenOf(current)).toEqual({ name: 'modal', root: false });
    // The service adds an entry for the modal and removes the modal when the user goes back.
    await current.cdp.evaluate(`(() => {
      history.pushState({}, '', ${JSON.stringify(pageUrl('/browse?l3=modal'))});
      window.addEventListener('popstate', () => {
        const modal = document.querySelector(${JSON.stringify(MODAL)});
        if (modal !== null) modal.remove();
      });
      return true;
    })()`);
    await current.cdp.evaluate('history.back()');

    const after = await nextScreen(current, 1);
    expect(after).toEqual({ name: 'browse', root: true });
    expect(messagesOf(current, 'hello')).toHaveLength(1);
    expect(current.errors).toEqual([]);
  });
});

// The modal and the player in one document (`check-netflix-screens#6`, the part of the modal): OK on the play button opens `watch`, and Back
// of the driver goes back in the history to the modal. The stand-in of the service swaps the body and keeps the address with `pushState`.
fixtureSuite(['modal.html', 'watch-audio-subtitle.html'], 'L3 detail: the modal and watch in one document', () => {
  fixtureCase(['modal.html', 'watch-audio-subtitle.html'], 'opens watch on OK on the play button and returns to the modal with the ring on the play button on Back', async () => {
    const current = await start('modal.html');
    expect(await screenOf(current)).toEqual({ name: 'modal', root: false });
    // The panel of the dump is open, so the stand-in drops it: the player the service shows after a click has no panel.
    const player = bodyOf('watch-audio-subtitle.html').replace(/<div data-uia="selector-audio-subtitle"[\s\S]*?<\/ul>\s*<\/div>\s*(?=<\/div>\s*$)/, '');
    expect(player.includes('selector-audio-subtitle'), 'the player of the stand-in has no panel').toBe(false);
    await current.cdp.evaluate(countClicks('play', PLAY, true));
    await current.cdp.evaluate(`(() => {
      const modalBody = ${JSON.stringify(bodyOf('modal.html'))};
      const playerBody = ${JSON.stringify(player)};
      document.addEventListener('click', (event) => {
        if (event.target.closest(${JSON.stringify(PLAY)}) === null) return;
        setTimeout(() => { history.pushState({}, '', ${JSON.stringify(pageUrl('/watch/1'))}); document.body.innerHTML = playerBody; }, 0);
      }, true);
      window.addEventListener('popstate', () => { document.body.innerHTML = modalBody; });
      return true;
    })()`);

    const click = await act(current, 'ok');
    expect(click.result).toBe('handled');
    expect(click.target).toBe('modalAction');
    expect(await clicksOn(current, 'play')).toBe(1);
    expect(await nextScreen(current, 1)).toEqual({ name: 'watch', root: false });

    const answer = await back(current);
    expect(answer.handled).toBe(true);
    expect(await nextScreen(current, 2)).toEqual({ name: 'modal', root: false });
    await current.settle();
    expectRing(await ringState(current, MODAL_PROBE), 'play');
    expect(messagesOf(current, 'hello')).toHaveLength(1);
    expect(current.errors).toEqual([]);
  });
});

// The card and its modal in one document (`check-netflix-dpad#7`): OK on a card opens the modal, the ring stays in the modal while the keys
// move it, and Back puts the ring back on the card that opened the modal.
fixtureSuite(['browse.html', 'modal.html'], 'L3 detail: the card and its modal in one document', () => {
  fixtureCase(['browse.html', 'modal.html'], 'opens the modal on OK on a card, keeps the ring in it and puts the ring back on the same card on Back', async () => {
    const current = await start('browse.html');
    expect(await screenOf(current)).toEqual({ name: 'browse', root: true });
    await current.cdp.evaluate(countClicks('card', CARD, true));
    await current.cdp.evaluate(countClicks('close', CLOSE, false));
    await current.cdp.evaluate(`(() => {
      const modal = new DOMParser().parseFromString(${JSON.stringify(textOf('modal.html'))}, 'text/html').querySelector(${JSON.stringify(MODAL)});
      document.addEventListener('click', (event) => {
        if (event.target.closest(${JSON.stringify(CARD)}) === null) return;
        setTimeout(() => document.body.appendChild(document.importNode(modal, true)), 0);
      }, true);
      document.addEventListener('click', (event) => {
        if (event.target.closest(${JSON.stringify(CLOSE)}) === null) return;
        const open = document.querySelector(${JSON.stringify(MODAL)});
        if (open !== null) open.remove();
      }, true);
      return true;
    })()`);

    const entered = await key(current, 'right', CARD_PROBE);
    expectRing(entered.ring, 'card');
    const cardId = entered.ring.id;

    const click = await act(current, 'ok', MODAL_PROBE);
    expect(click.result).toBe('handled');
    expect(click.target).toBe('card');
    expect(await clicksOn(current, 'card')).toBe(1);
    expect(await nextScreen(current, 1)).toEqual({ name: 'modal', root: false });
    await current.settle();
    expectRing(await ringState(current, MODAL_PROBE), 'play');

    for (const name of ['right', 'down', 'up', 'left']) {
      const moved = await act(current, name, MODAL_PROBE);
      expect(moved.result, name).toBe('handled');
      expect(moved.ring.matches['inModal'], `${name}: ${describeRing(moved.ring)}`).toBe(true);
      expect(moved.ring.matches['card'], `${name}: ${describeRing(moved.ring)}`).toBe(false);
      expect(ringInWindow(moved.ring), `${name}: ${describeRing(moved.ring)}`).toBe(true);
    }

    const answer = await back(current);
    expect(answer.handled).toBe(true);
    expect(await clicksOn(current, 'close')).toBe(1);
    expect(await nextScreen(current, 2)).toEqual({ name: 'browse', root: true });
    await current.settle();
    const returned = await ringState(current, CARD_PROBE);
    expectRing(returned, 'card');
    expect(returned.id, describeRing(returned)).toBe(cardId);
    expect(messagesOf(current, 'hello')).toHaveLength(1);
    expect(current.errors).toEqual([]);
  });
});

// --- title ---------------------------------------------------------------------------------------------------------------------------------

fixtureSuite(['title.html'], 'L3 detail: title.html', () => {
  const titleUrl = (): string => pageUrl('/title/1');

  fixtureCase(['title.html'], 'reports the screen title under the title address and not as a root screen', async () => {
    const current = await start('title.html', titleUrl());
    const screen = await screenOf(current);

    expect(screen.name).toBe(listedScreen('title.html'));
    expect(screen).toEqual({ name: 'title', root: false });
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['title.html'], 'puts the ring on the play button in the modal of the title with no key', async () => {
    const current = await start('title.html', titleUrl());
    await screenOf(current);
    const ring = await ringState(current, MODAL_PROBE);

    expectRing(ring, 'play');
    expect(ring.matches['inModal'], describeRing(ring)).toBe(true);
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['title.html'], 'moves the ring from an action to the next action, down to the content and up to the actions', async () => {
    const current = await start('title.html', titleUrl());
    await screenOf(current);
    const contents = await countOf(current, CONTENT);
    expect(contents, 'the modal has content').toBeGreaterThan(1);
    const start0 = await ringState(current, MODAL_PROBE);
    expectRing(start0, 'play');

    const right = await key(current, 'right', MODAL_PROBE);
    expect(right.target).toBe('ring');
    expectRing(right.ring, 'action');
    expect(right.ring.index, describeRing(right.ring)).toBe(start0.index + 1);
    expect(right.ring.left, describeRing(right.ring)).toBeGreaterThan(start0.left);

    const down = await key(current, 'down', MODAL_PROBE);
    expect(down.target).toBe('ring');
    expectRing(down.ring, 'content');
    expect(down.ring.matches['inModal'], describeRing(down.ring)).toBe(true);

    let ring = down.ring;
    for (let step = 0; step <= contents; step++) {
      const moved = await key(current, 'up', MODAL_PROBE);
      expect(moved.target, `up ${step}`).toBe('ring');
      expect(moved.ring.matches['inModal'], describeRing(moved.ring)).toBe(true);
      ring = moved.ring;
      if (ring.matches['action']) break;
    }
    expectRing(ring, 'action');
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['title.html'], 'handles Back on the title with one click on the close button and no ring, and then reports browse', async () => {
    const current = await start('title.html', titleUrl());
    expect(await screenOf(current)).toEqual({ name: 'title', root: false });
    await current.cdp.evaluate(countClicks('close', CLOSE, false));
    // The service leaves the title address when the modal closes (DW-229): the stand-in removes the modal and changes the address.
    await current.cdp.evaluate(closeRemovesModal(pageUrl('/browse')));
    expectRing(await ringState(current, MODAL_PROBE), 'play');

    const answer = await back(current);
    expect(answer.handled).toBe(true);
    expect(await clicksOn(current, 'close')).toBe(1);
    expect(await nextScreen(current, 1)).toEqual({ name: 'browse', root: true });
    expect((await ringState(current, MODAL_PROBE)).count).toBe(0);
    expect(messagesOf(current, 'hello')).toHaveLength(1);
    expect(current.errors).toEqual([]);
  });
});

// --- watch: the panel of audio and subtitles -----------------------------------------------------------------------------------------------

fixtureSuite(['watch-audio-subtitle.html'], 'L3 detail: watch-audio-subtitle.html', () => {
  const watchUrl = (): string => pageUrl('/watch/1');

  fixtureCase(['watch-audio-subtitle.html'], 'reports the screen watch under the watch address and not as a root screen', async () => {
    const current = await start('watch-audio-subtitle.html', watchUrl());
    const screen = await screenOf(current);

    expect(screen.name).toBe(listedScreen('watch-audio-subtitle.html'));
    expect(screen).toEqual({ name: 'watch', root: false });
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['watch-audio-subtitle.html'], 'puts the ring on the selected subtitle of the open panel with no key', async () => {
    const current = await start('watch-audio-subtitle.html', watchUrl());
    await screenOf(current);
    const ring = await ringWhenSet(current, PANEL_PROBE);

    expectRing(ring, 'subtitle');
    expect(ring.matches['inPanel'], describeRing(ring)).toBe(true);
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['watch-audio-subtitle.html'], 'moves the ring down and up the column, says none at its top, says none to the right and goes left to the audio column', async () => {
    const current = await start('watch-audio-subtitle.html', watchUrl());
    await screenOf(current);
    let ring = await ringWhenSet(current, PANEL_PROBE);
    expectRing(ring, 'subtitle');
    const items = ring.rowSize;
    expect(items, describeRing(ring)).toBeGreaterThan(2);

    const down = await key(current, 'down', PANEL_PROBE);
    expect(down.target).toBe('ring');
    expectRing(down.ring, 'inPanel');
    expect(down.ring.index, describeRing(down.ring)).toBe(ring.index + 1);
    expect(down.ring.rowIndex, describeRing(down.ring)).toBe(ring.rowIndex);

    // Up to the top of the column; the limit is the count of its items.
    ring = down.ring;
    for (let step = 0; step <= items && ring.index > 0; step++) {
      const moved = await key(current, 'up', PANEL_PROBE);
      expect(moved.target, `up ${step}`).toBe('ring');
      expectRing(moved.ring, 'inPanel');
      expect(moved.ring.index, describeRing(moved.ring)).toBe(ring.index - 1);
      ring = moved.ring;
    }
    expect(ring.index, describeRing(ring)).toBe(0);
    const top = await key(current, 'up', PANEL_PROBE);
    expect(top.target).toBe('none');
    expect(top.ring.id, describeRing(top.ring)).toBe(ring.id);

    // The column of the subtitles is the right one.
    const right = await key(current, 'right', PANEL_PROBE);
    expect(right.target).toBe('none');
    expect(right.ring.id, describeRing(right.ring)).toBe(ring.id);

    const left = await key(current, 'left', PANEL_PROBE);
    expect(left.target).toBe('ring');
    expectRing(left.ring, 'audio');
    // The columns lie one under the other in the unstyled dump, so the check is the column (the list), not the place on the x axis.
    expect(left.ring.rowIndex, describeRing(left.ring)).not.toBe(ring.rowIndex);
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['watch-audio-subtitle.html'], 'closes the panel on Back with exit events that are not trusted, rings the panel button, moves along the bar and hides the bar on the second Back', async () => {
    const current = await start('watch-audio-subtitle.html', watchUrl());
    await screenOf(current);
    // The stand-in of the service: the panel leaves the page on `mouseleave`. The events of the driver are not trusted (`isTrusted: false`).
    await current.cdp.evaluate(`(() => {
      const exits = (window.__l3Exits = []);
      const panel = document.querySelector(${JSON.stringify(PANEL)});
      for (const type of ['pointerout', 'pointerleave', 'mouseout', 'mouseleave']) {
        panel.addEventListener(type, (event) => {
          exits.push({ type: event.type, trusted: event.isTrusted });
          if (event.type === 'mouseleave') panel.remove();
        });
      }
      return true;
    })()`);
    expectRing(await ringWhenSet(current, PANEL_PROBE), 'subtitle');

    const first = await back(current);
    expect(first.handled).toBe(true);
    const exits = (await current.cdp.evaluate('window.__l3Exits')) as Array<{ type: string; trusted: boolean }>;
    expect(exits.length, JSON.stringify(exits)).toBeGreaterThanOrEqual(1);
    expect(
      exits.filter((exit) => exit.trusted),
      JSON.stringify(exits),
    ).toEqual([]);
    expect(await countOf(current, PANEL)).toBe(0);
    const buttonRing = await ringWhenSet(current, BAR_PROBE);
    expectRing(buttonRing, 'panelButton');

    // The bar: right to the next button and left back to the panel button.
    const buttons = await countOf(current, `${BAR} button`);
    expect(buttons, 'the bar has buttons').toBeGreaterThan(1);
    const right = await key(current, 'right', BAR_PROBE);
    expect(right.target).toBe('ring');
    expectRing(right.ring, 'button');
    expect(right.ring.index, describeRing(right.ring)).toBe(buttonRing.index + 1);
    expect(right.ring.left, describeRing(right.ring)).toBeGreaterThan(buttonRing.left);
    const left = await key(current, 'left', BAR_PROBE);
    expect(left.target).toBe('ring');
    expect(left.ring.id, describeRing(left.ring)).toBe(buttonRing.id);

    const second = await back(current);
    expect(second.handled).toBe(true);
    const bare = await ringState(current, BAR_PROBE);
    expect(bare.count, describeRing(bare)).toBe(0);
    const up = await act(current, 'up', BAR_PROBE);
    expect(up.result).toBe('handled');
    expect(up.target).toBe('none');
    expect(up.ring.count, describeRing(up.ring)).toBe(0);
    expect(messagesOf(current, 'hello')).toHaveLength(1);
    expect(current.errors).toEqual([]);
  });
});

// No Edge and no `meta`: the screens that the cases of this file expect are the ones that `screens.json` lists. It also keeps the file from
// ending with no case at all when a fresh dump holds none of the files above (a file with no case fails in Vitest).
describe('L3 detail: the list of the screens', () => {
  it('screens.json gives each fixture of this file the screen that its cases expect', () => {
    const expected = { 'modal.html': 'modal', 'title.html': 'title', 'watch-audio-subtitle.html': 'watch', 'browse.html': 'browse' };
    expect(Object.fromEntries(Object.keys(expected).map((file) => [file, listedScreen(file)]))).toEqual(expected);
  });
});
