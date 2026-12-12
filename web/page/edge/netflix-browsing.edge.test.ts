// L3 cases of the browsing screens of the Netflix driver (AD-19, ticket 4.9): `profiles`, `browse`, `browse-progress-row`, `search` and `login`
// on the cleaned fixtures, in a real headless Edge, through the transport of the host. The file is checked by `tsc -p tsconfig.edge.json` (see harness.ts). Run by
// `npm run test:edge`; none of the cases skips.
//
// Every case asserts the behaviour that holds on every cleaned dump of its screen (AD-19, "an L3 case does not depend on the content of a
// dump"): the name and the `root` of the screen, the driver selector that the ring stands on, the place of the ring in the window, its
// place against the one before (the index in the DOM order of the row, `left`, `top`, the middle of x), the `target` of the `actionResult`
// and the `handled` of the `backResult`. No label, no `href`, no title, no name of a profile and no fixed count of cards: a loop over the
// cards has its limit from the DOM. What the L2 tests of these screens check and L3 cannot repeat is in the plan of the ticket.
// Each case stands on its fixture files by `fixtureSuite` and `fixtureCase` and starts its own Edge (one Edge per case: the storage, the
// session and the virtual clock of the page are the case's own); every case ends with `expect(run.errors).toEqual([])`.
import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { afterEach, describe, expect, it } from 'vitest';
import { fixtureCase, fixtureSuite } from './fixture-cases';
import { fixtureSource, launchEdge, type EdgeRun } from './harness';
import { SCREEN_CHECK_MS, UNRECOGNIZED_AFTER_MS } from '../runtime/screen';
import { CARD, listedScreen, startUrl, screenOf, describeRing, expectRing, key, countOf } from './netflix-cases';
import { act, advancePageClock, back, holdPageClock, messagesOf, ringInWindow, ringState, waitAnimationsAtRest, type RingProbe } from './page-steps';

// The selectors of the driver that a case stands on (`web/page/drivers/netflix/driver.ts`).
const NAV = '[data-uia="navigation"]';
const ROW = '[data-uia^="carousel-row-section"]';
const RIGHT_BUTTON = '[data-uia="carousel-hawkins-right-button"]';
const LEFT_BUTTON = '[data-uia="carousel-hawkins-left-button"]';
const PROGRESS_CARD = '[data-uia="progress-card"]';
const TILE = 'button[data-uia^="profile-selector+tile-"]';
const GATE = '[data-uia="profile-selector"]';
const GALLERY = '[data-uia="gallery"]';
const SUGGESTION = 'a[data-uia="search-suggestion-item-link"]';
const SUGGESTIONS = '[data-uia="suggestion-list-section"]';
const HOME_LINK = 'a[data-uia="nav-home"]';
const CONTINUE = 'button[data-uia="continue-button"]';
// A move between two rows keeps the column: the middle of the card moves less than this (px, the limit of the L2 tests and of the live check).
const MAX_COLUMN_DRIFT_PX = 150;

// The ring on a card of a row, with the right button of that row and a title card of that row.
const ROW_PROBE: RingProbe = { selectors: { card: CARD, header: `${NAV} *` }, row: { container: ROW, item: CARD }, inRow: { right: RIGHT_BUTTON, progress: PROGRESS_CARD } };
const TILE_PROBE: RingProbe = { selectors: { tile: TILE }, row: { container: GATE, item: TILE } };
const RESULT_PROBE: RingProbe = { selectors: { result: `${GALLERY} ${CARD}`, header: `${NAV} *` }, row: { container: GALLERY, item: CARD } };
const SUGGESTION_PROBE: RingProbe = { selectors: { suggestion: SUGGESTION, header: `${NAV} *` }, row: { container: SUGGESTIONS, item: SUGGESTION } };
const HEADER_PROBE: RingProbe = { selectors: { header: `${NAV} *`, suggestion: SUGGESTION, result: `${GALLERY} ${CARD}`, card: CARD } };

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

/**
 * Starts Edge, opens the fixture and waits for the `hello` of the page. The screen is not awaited: `login` has none until its term.
 * `edit` changes the text of the fixture before it is served.
 */
async function start(file: string, url?: string, edit?: (html: string) => string): Promise<EdgeRun> {
  run = await launchEdge({ tempRoot: newRoot() });
  await run.openFixture({ driver: 'netflix', file, url, edit });
  await run.waitMessage((message) => message.type === 'hello');
  return run;
}

/** The text between `<body` and `</body>` of a fixture of the source of the run: what the replacement of the gate puts in the page. */
function bodyOf(file: string): string {
  const text = readFileSync(join(fixtureSource('netflix').dir, file), 'utf8');
  const found = /<body[^>]*>([\s\S]*)<\/body>/i.exec(text);
  if (found === null) throw new Error(`${file} has no body`);
  return found[1]!;
}

// --- profiles ------------------------------------------------------------------------------------------------------------------------------

fixtureSuite(['profiles.html'], 'L3 browsing: profiles.html', () => {
  fixtureCase(['profiles.html'], 'reports the screen profiles as a root screen', async () => {
    const current = await start('profiles.html');
    const screen = await screenOf(current);

    expect(screen.name).toBe(listedScreen('profiles.html'));
    expect(screen).toEqual({ name: 'profiles', root: true });
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['profiles.html'], 'puts the ring on the first visible tile with no key', async () => {
    const current = await start('profiles.html');
    await screenOf(current);
    const ring = await ringState(current, TILE_PROBE);

    expectRing(ring, 'tile');
    expect(ring.index, describeRing(ring)).toBe(0);
    expect(messagesOf(current, 'actionResult')).toEqual([]);
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['profiles.html'], 'moves the ring over the tiles with right and left, stands still for up and down and says none at the edge', async () => {
    const current = await start('profiles.html');
    await screenOf(current);
    let ring = await ringState(current, TILE_PROBE);
    expectRing(ring, 'tile');
    const size = ring.rowSize;
    expect(size, describeRing(ring)).toBeGreaterThan(1);

    // The limit is the count of the tiles in the DOM: one step less than the tiles, then the edge.
    for (let step = 1; step < size; step++) {
      const before = ring;
      const moved = await key(current, 'right', TILE_PROBE);
      expect(moved.target, `step ${step}`).toBe('ring');
      ring = moved.ring;
      expectRing(ring, 'tile');
      expect(ring.index, describeRing(ring)).toBe(before.index + 1);
      expect(ring.left, describeRing(ring)).toBeGreaterThan(before.left);
    }
    const edge = await key(current, 'right', TILE_PROBE);
    expect(edge.target).toBe('none');
    expect(edge.ring.id, describeRing(edge.ring)).toBe(ring.id);

    const left = await key(current, 'left', TILE_PROBE);
    expect(left.target).toBe('ring');
    expectRing(left.ring, 'tile');
    expect(left.ring.index, describeRing(left.ring)).toBe(ring.index - 1);
    expect(left.ring.left, describeRing(left.ring)).toBeLessThan(ring.left);

    for (const name of ['up', 'down']) {
      const stood = await key(current, name, TILE_PROBE);
      expect(stood.target, name).toBe('none');
      expect(stood.ring.id, `${name}: ${describeRing(stood.ring)}`).toBe(left.ring.id);
    }
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['profiles.html'], 'does not handle Back on the gate and leaves the ring where it is', async () => {
    const current = await start('profiles.html');
    await screenOf(current);
    const before = await ringState(current, TILE_PROBE);
    expectRing(before, 'tile');

    const answer = await back(current);
    expect(answer.handled).toBe(false);
    const after = await ringState(current, TILE_PROBE);
    expect(after.id, describeRing(after)).toBe(before.id);
    expect(current.errors).toEqual([]);
  });
});

// The gate and the page after it in one document (`check-netflix-screens#2`): a click on a tile makes the stand-in of the service put the
// body of `browse.html` in the same document. The runtime is not started again: one `hello`, a second `screen`.
fixtureSuite(['profiles.html', 'browse.html'], 'L3 browsing: the gate and browse in one document', () => {
  fixtureCase(['profiles.html'], 'reports browse in the same document after OK on a tile and puts the ring on a card', async () => {
    const current = await start('profiles.html');
    expect(await screenOf(current)).toEqual({ name: 'profiles', root: true });
    // The stand-in of the stimulus runs in the page before the key (capture phase on the window: before the handler of the driver). It swaps the
    // body after the click, in a task of its own.
    await current.cdp.evaluate(`(() => {
      const next = ${JSON.stringify(bodyOf('browse.html'))};
      window.addEventListener('click', (event) => {
        if (event.target.closest(${JSON.stringify(TILE)}) === null) return;
        setTimeout(() => { document.body.innerHTML = next; }, 0);
      }, true);
      return true;
    })()`);

    const click = await act(current, 'ok');
    expect(click.result).toBe('handled');
    expect(click.target).toBe('tile');
    const second = await current.waitMessage((message) => message.type === 'screen' && message.payload?.name !== 'profiles');
    expect(second.payload).toEqual({ name: 'browse', root: true });
    expect(second.payload.name).toBe(listedScreen('browse.html'));
    expect(messagesOf(current, 'hello')).toHaveLength(1);

    const moved = await key(current, 'right', ROW_PROBE);
    expect(moved.target).toBe('ring');
    expectRing(moved.ring, 'card');
    expect(current.errors).toEqual([]);
  }, { reads: ['browse.html'] });
});

// --- browse --------------------------------------------------------------------------------------------------------------------------------

fixtureSuite(['browse.html'], 'L3 browsing: browse.html', () => {
  fixtureCase(['browse.html'], 'reports the screen browse as a root screen', async () => {
    const current = await start('browse.html');
    const screen = await screenOf(current);

    expect(screen.name).toBe(listedScreen('browse.html'));
    expect(screen).toEqual({ name: 'browse', root: true });
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['browse.html'], 'puts the ring on a visible card of a row with a paging button on the first key', async () => {
    const current = await start('browse.html');
    await screenOf(current);
    const first = await key(current, 'right', ROW_PROBE);

    expect(first.target).toBe('ring');
    expectRing(first.ring, 'card');
    // A row that the ring is in can page: its right button has a width.
    expect(first.ring.rowWidths['right'], describeRing(first.ring)).toBeGreaterThan(0);
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['browse.html'], 'moves the ring along a row, to the next row, back and from the first row to the header', async () => {
    const current = await start('browse.html');
    await screenOf(current);
    const first = await key(current, 'right', ROW_PROBE);
    expect(first.target).toBe('ring');
    // The first key enters the first row, so the last `up` below has no row above it.
    expect(first.ring.rowIndex, describeRing(first.ring)).toBe(0);
    expectRing(first.ring, 'card');
    expect(first.ring.rowSize, describeRing(first.ring)).toBeGreaterThan(1);

    const next = await key(current, 'right', ROW_PROBE);
    expect(next.target).toBe('ring');
    expectRing(next.ring, 'card');
    expect(next.ring.rowIndex, describeRing(next.ring)).toBe(first.ring.rowIndex);
    expect(next.ring.index, describeRing(next.ring)).toBe(first.ring.index + 1);
    expect(next.ring.left, describeRing(next.ring)).toBeGreaterThan(first.ring.left);

    const down = await key(current, 'down', ROW_PROBE);
    expect(down.target).toBe('ring');
    expectRing(down.ring, 'card');
    expect(down.ring.rowIndex, describeRing(down.ring)).toBe(next.ring.rowIndex + 1);
    expect(down.ring.top, describeRing(down.ring)).toBeGreaterThan(next.ring.top);
    expect(Math.abs(down.ring.centerX - next.ring.centerX), `${describeRing(next.ring)} -> ${describeRing(down.ring)}`).toBeLessThanOrEqual(MAX_COLUMN_DRIFT_PX);

    const up = await key(current, 'up', ROW_PROBE);
    expect(up.target).toBe('ring');
    expectRing(up.ring, 'card');
    expect(up.ring.rowIndex, describeRing(up.ring)).toBe(first.ring.rowIndex);
    expect(Math.abs(up.ring.centerX - down.ring.centerX), `${describeRing(down.ring)} -> ${describeRing(up.ring)}`).toBeLessThanOrEqual(MAX_COLUMN_DRIFT_PX);

    // The first row has no row above it: the ring goes to the header.
    const header = await key(current, 'up', ROW_PROBE);
    expect(header.target).toBe('ring');
    expect(header.ring.count, describeRing(header.ring)).toBe(1);
    expect(header.ring.matches['header'], describeRing(header.ring)).toBe(true);
    expect(ringInWindow(header.ring), describeRing(header.ring)).toBe(true);
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['browse.html'], 'does not handle Back on browse and leaves the ring where it is', async () => {
    const current = await start('browse.html');
    await screenOf(current);
    const first = await key(current, 'right', ROW_PROBE);
    expectRing(first.ring, 'card');

    const answer = await back(current);
    expect(answer.handled).toBe(false);
    const after = await ringState(current, ROW_PROBE);
    expect(after.id, describeRing(after)).toBe(first.ring.id);
    expect(current.errors).toEqual([]);
  });
});

// --- browse-progress-row -------------------------------------------------------------------------------------------------------------------

// The stand-in of the carousel of the service. The cleaned dump has no script of the service, so a click on a paging button does nothing. This
// stimulus (installed in the page before the keys) does what the service does: it moves the track of the row with a real CSS transition on
// `transform`. A step is the distance of the first two cards, a page is the cards that fit in the row less one (at least one), and the
// offset stays between 0 and the part of the track that is outside the row. The counters tell the case that the clicks and the transitions happened.
const CAROUSEL_STAND_IN = `(() => {
  const state = (window.__l3Carousel = { clicks: { left: 0, right: 0 }, ended: 0 });
  document.addEventListener('transitionend', (event) => { if (event.propertyName === 'transform') state.ended += 1; }, true);
  document.addEventListener('click', (event) => {
    const button = event.target.closest('${LEFT_BUTTON}, ${RIGHT_BUTTON}');
    if (button === null) return;
    const direction = button.matches('${RIGHT_BUTTON}') ? 1 : -1;
    state.clicks[direction > 0 ? 'right' : 'left'] += 1;
    const row = button.closest('${ROW}');
    const track = row.querySelector('[data-uia="carousel-scroller"]');
    const cards = [...track.querySelectorAll('${CARD}')];
    const step = cards.length > 1 ? cards[1].offsetLeft - cards[0].offsetLeft : cards[0].offsetWidth;
    const page = Math.max(1, Math.floor(row.clientWidth / step) - 1);
    const limit = Math.max(0, track.scrollWidth - row.clientWidth);
    const offset = Math.min(limit, Math.max(0, (track.__l3Offset || 0) + direction * page * step));
    track.__l3Offset = offset;
    track.style.transition = 'transform 600ms linear';
    track.style.transform = 'translateX(-' + offset + 'px)';
  }, true);
  return true;
})()`;

fixtureSuite(['browse-progress-row.html'], 'L3 browsing: browse-progress-row.html', () => {
  fixtureCase(['browse-progress-row.html'], 'reports the screen browse as a root screen', async () => {
    const current = await start('browse-progress-row.html');
    const screen = await screenOf(current);

    expect(screen.name).toBe(listedScreen('browse-progress-row.html'));
    expect(screen).toEqual({ name: 'browse', root: true });
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['browse-progress-row.html'], 'puts the ring on a visible card on the first key', async () => {
    const current = await start('browse-progress-row.html');
    await screenOf(current);
    const first = await key(current, 'right', ROW_PROBE);

    expect(first.target).toBe('ring');
    expectRing(first.ring, 'card');
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['browse-progress-row.html'], 'moves the ring one title at a time over a progress row with a real CSS transition and keeps it in the window at rest', async () => {
    const current = await start('browse-progress-row.html');
    await screenOf(current);
    await current.cdp.evaluate(CAROUSEL_STAND_IN);

    let ring = (await key(current, 'right', ROW_PROBE)).ring;
    expectRing(ring, 'card');
    // Down to the row with a progress card; the limit is the count of the rows in the DOM.
    const rows = await countOf(current, ROW);
    for (let step = 0; step < rows && ring.rowWidths['progress']! <= 0; step++) {
      const moved = await key(current, 'down', ROW_PROBE);
      expect(moved.target, `down ${step}`).toBe('ring');
      ring = moved.ring;
    }
    expect(ring.rowWidths['progress'], `no row with a progress card within ${rows} rows: ${describeRing(ring)}`).toBeGreaterThan(0);
    await waitAnimationsAtRest(current);
    ring = await ringState(current, ROW_PROBE);
    expectRing(ring, 'card');

    // Right until the end of the row: one title a time, the ring in the window at rest after every step.
    const size = ring.rowSize;
    expect(size, describeRing(ring)).toBeGreaterThan(1);
    let steps = 0;
    for (; steps <= size; steps++) {
      const before = ring;
      const moved = await act(current, 'right');
      expect(moved.result).toBe('handled');
      await waitAnimationsAtRest(current);
      ring = await ringState(current, ROW_PROBE);
      if (moved.target === 'none') {
        expect(ring.id, describeRing(ring)).toBe(before.id);
        break;
      }
      expect(moved.target, `right ${steps}`).toBe('ring');
      expectRing(ring, 'card');
      expect(ring.rowIndex, describeRing(ring)).toBe(before.rowIndex);
      expect(ring.index, describeRing(ring)).toBe(before.index + 1);
    }
    expect(steps, `the end of the row was not reached within ${size} steps`).toBeLessThan(size);
    expect(ring.index, describeRing(ring)).toBe(size - 1);

    // And left to the start.
    for (steps = 0; steps <= size; steps++) {
      const before = ring;
      const moved = await act(current, 'left');
      expect(moved.result).toBe('handled');
      await waitAnimationsAtRest(current);
      ring = await ringState(current, ROW_PROBE);
      if (moved.target === 'none') {
        expect(ring.id, describeRing(ring)).toBe(before.id);
        break;
      }
      expect(moved.target, `left ${steps}`).toBe('ring');
      expectRing(ring, 'card');
      expect(ring.index, describeRing(ring)).toBe(before.index - 1);
    }
    expect(steps, `the start of the row was not reached within ${size} steps`).toBeLessThan(size);
    expect(ring.index, describeRing(ring)).toBe(0);

    // The row moved by the transition of the stand-in, in both directions.
    const carousel = (await current.cdp.evaluate('window.__l3Carousel')) as { clicks: { left: number; right: number }; ended: number };
    expect(carousel.clicks.right, JSON.stringify(carousel)).toBeGreaterThanOrEqual(1);
    expect(carousel.clicks.left, JSON.stringify(carousel)).toBeGreaterThanOrEqual(1);
    expect(carousel.ended, JSON.stringify(carousel)).toBeGreaterThanOrEqual(1);
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['browse-progress-row.html'], 'does not handle Back on browse and leaves the ring where it is', async () => {
    const current = await start('browse-progress-row.html');
    await screenOf(current);
    const first = await key(current, 'right', ROW_PROBE);
    expectRing(first.ring, 'card');

    const answer = await back(current);
    expect(answer.handled).toBe(false);
    const after = await ringState(current, ROW_PROBE);
    expect(after.id, describeRing(after)).toBe(first.ring.id);
    expect(current.errors).toEqual([]);
  });
});

// --- search --------------------------------------------------------------------------------------------------------------------------------

fixtureSuite(['search.html'], 'L3 browsing: search.html', () => {
  const searchUrl = (): string => new URL('/search?q=l3', startUrl()).href;

  fixtureCase(['search.html'], 'reports the screen search under the search address and not as a root screen', async () => {
    const current = await start('search.html', searchUrl());
    const screen = await screenOf(current);

    expect(screen.name).toBe(listedScreen('search.html'));
    expect(screen).toEqual({ name: 'search', root: false });
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['search.html'], 'puts the ring on a visible result card on the first key', async () => {
    const current = await start('search.html', searchUrl());
    await screenOf(current);
    const first = await key(current, 'right', RESULT_PROBE);

    expect(first.target).toBe('ring');
    expectRing(first.ring, 'result');
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['search.html'], 'moves the ring along the results, to the next line, to the suggestions and to the header', async () => {
    const current = await start('search.html', searchUrl());
    await screenOf(current);
    const first = await key(current, 'right', RESULT_PROBE);
    expectRing(first.ring, 'result');
    expect(first.ring.rowSize, describeRing(first.ring)).toBeGreaterThan(2);

    const right = await key(current, 'right', RESULT_PROBE);
    expect(right.target).toBe('ring');
    expectRing(right.ring, 'result');
    expect(right.ring.index, describeRing(right.ring)).toBe(first.ring.index + 1);
    expect(right.ring.left, describeRing(right.ring)).toBeGreaterThan(first.ring.left);
    expect(right.ring.top, describeRing(right.ring)).toBe(first.ring.top);

    const left = await key(current, 'left', RESULT_PROBE);
    expect(left.target).toBe('ring');
    expectRing(left.ring, 'result');
    expect(left.ring.id, describeRing(left.ring)).toBe(first.ring.id);

    const down = await key(current, 'down', RESULT_PROBE);
    expect(down.target).toBe('ring');
    expectRing(down.ring, 'result');
    expect(down.ring.top, describeRing(down.ring)).toBeGreaterThan(left.ring.top);
    expect(down.ring.index, describeRing(down.ring)).toBeGreaterThan(left.ring.index);

    const up = await key(current, 'up', RESULT_PROBE);
    expect(up.target).toBe('ring');
    expectRing(up.ring, 'result');
    expect(up.ring.top, describeRing(up.ring)).toBe(first.ring.top);

    // The first line of the results has no line above it: the suggestions come first, then the header.
    const suggestion = await key(current, 'up', SUGGESTION_PROBE);
    expect(suggestion.target).toBe('ring');
    expectRing(suggestion.ring, 'suggestion');

    const header = await key(current, 'up', HEADER_PROBE);
    expect(header.target).toBe('ring');
    expect(header.ring.count, describeRing(header.ring)).toBe(1);
    expect(header.ring.matches['header'], describeRing(header.ring)).toBe(true);
    expect(ringInWindow(header.ring), describeRing(header.ring)).toBe(true);
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['search.html'], 'handles Back on search with one click on the home link and no ring', async () => {
    const current = await start('search.html', searchUrl());
    await screenOf(current);
    // The click on the home link is counted and cancelled, as L2 does: the fixture holds no address to go to.
    await current.cdp.evaluate(`(() => {
      window.__l3Home = 0;
      document.addEventListener('click', (event) => {
        if (event.target.closest(${JSON.stringify(HOME_LINK)}) === null) return;
        window.__l3Home += 1;
        event.preventDefault();
      }, true);
      return true;
    })()`);
    const first = await key(current, 'right', RESULT_PROBE);
    expectRing(first.ring, 'result');

    const answer = await back(current);
    expect(answer.handled).toBe(true);
    expect(await current.cdp.evaluate('window.__l3Home')).toBe(1);
    const after = await ringState(current, RESULT_PROBE);
    expect(after.count, describeRing(after)).toBe(0);
    expect(current.errors).toEqual([]);
  });
});

// --- login ---------------------------------------------------------------------------------------------------------------------------------

// The page that no driver selector recognises reports `error` 10 s after its first screen check that finds no screen (`UNRECOGNIZED_AFTER_MS`,
// DW-463). That check comes `SCREEN_CHECK_MS` after the start of the runtime, and on a slow machine the start comes late on the clock of the
// page. The cases do not wait 10 s of the wall: they stop the clock of the page after `hello` (`held`) and move it by the virtual time policy.
// The runtime sent `hello` before `held`, so the term starts at `held + SCREEN_CHECK_MS` at the latest. The target after the term is that
// moment, `UNRECOGNIZED_AFTER_MS` and a margin of 1 s; it does not depend on the speed of the machine. The term does not start before 100 ms
// (the first check), so nothing is reported before 10.1 s and the target before the term stays at 9.5 s.
// The clock stays in the Edge of the case, so each `login` case has its own Edge.
const BEFORE_TERM_MS = 9_500;
const TERM_MARGIN_MS = 1_000;
const LATE_START_MS = 1_500;

fixtureSuite(['login.html'], 'L3 browsing: login.html', () => {
  const loginUrl = (): string => new URL('/login', startUrl()).href;
  // Opens the fixture, stops the clock of the page and gives the target of the clock that is past the term, from the value that it stopped at.
  const startLogin = async (edit?: (html: string) => string): Promise<{ current: EdgeRun; held: number; afterTermMs: number }> => {
    const current = await start('login.html', loginUrl(), edit);
    const held = await holdPageClock(current);
    return { current, held, afterTermMs: Math.ceil(held) + SCREEN_CHECK_MS + UNRECOGNIZED_AFTER_MS + TERM_MARGIN_MS };
  };

  fixtureCase(['login.html'], 'reports the screen error as a root screen only after the term of 10 s of the page clock', async () => {
    const { current, afterTermMs } = await startLogin();
    await advancePageClock(current, BEFORE_TERM_MS);
    expect(messagesOf(current, 'screen'), 'no screen before the term').toEqual([]);

    await advancePageClock(current, afterTermMs);
    const screen = await screenOf(current);
    expect(screen.name).toBe(listedScreen('login.html'));
    expect(screen).toEqual({ name: 'error', root: true });
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['login.html'], 'puts the ring on the continue button after the term with no key and has none before it', async () => {
    const { current, afterTermMs } = await startLogin();
    await advancePageClock(current, BEFORE_TERM_MS);
    const before = await ringState(current, { selectors: { action: CONTINUE } });
    expect(before.count, describeRing(before)).toBe(0);

    await advancePageClock(current, afterTermMs);
    await screenOf(current);
    const after = await ringState(current, { selectors: { action: CONTINUE } });
    expectRing(after, 'action');
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['login.html'], 'answers none to the arrows before the term and after it, and keeps the ring after it', async () => {
    const probe: RingProbe = { selectors: { action: CONTINUE } };
    const { current, afterTermMs } = await startLogin();
    await advancePageClock(current, BEFORE_TERM_MS);
    for (const name of ['up', 'down', 'left', 'right']) {
      const stood = await key(current, name, probe);
      expect(stood.target, `${name} before the term`).toBe('none');
      expect(stood.ring.count, `${name}: ${describeRing(stood.ring)}`).toBe(0);
    }

    await advancePageClock(current, afterTermMs);
    await screenOf(current);
    const ringed = await ringState(current, probe);
    expectRing(ringed, 'action');
    for (const name of ['up', 'down', 'left', 'right']) {
      const stood = await key(current, name, probe);
      expect(stood.target, `${name} after the term`).toBe('none');
      expect(stood.ring.id, `${name}: ${describeRing(stood.ring)}`).toBe(ringed.id);
    }
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['login.html'], 'does not handle Back before the term and after it', async () => {
    const { current, afterTermMs } = await startLogin();
    await advancePageClock(current, BEFORE_TERM_MS);
    expect((await back(current)).handled).toBe(false);

    await advancePageClock(current, afterTermMs);
    await screenOf(current);
    expect((await back(current)).handled).toBe(false);
    expect(current.errors).toEqual([]);
  });

  // The fixture blocks the thread of the page for 1.5 s before its body, so the first screen check of the runtime, and the term that it
  // starts, come late on the clock of the page. A target of a fixed 11 s misses that term; the case fails on it with no page message.
  fixtureCase(['login.html'], 'reports the screen error after the term also when the first screen check of the runtime comes late', async () => {
    const { current, held, afterTermMs } = await startLogin((html) => {
      if (!/<body/i.test(html)) throw new Error('login.html has no body');
      return html.replace(/<body/i, `<script>{const t=performance.now();while(performance.now()-t<${LATE_START_MS}){}}</script><body`);
    });
    expect(held, 'the page started late').toBeGreaterThanOrEqual(LATE_START_MS);
    await advancePageClock(current, BEFORE_TERM_MS);
    expect(messagesOf(current, 'screen'), 'no screen before the term').toEqual([]);

    await advancePageClock(current, afterTermMs);
    const screen = await screenOf(current);
    expect(screen).toEqual({ name: 'error', root: true });
    expect(current.errors).toEqual([]);
  });
});

// No Edge and no `meta`: the screens that the cases of this file expect are the ones that `screens.json` lists. It also keeps the file from
// ending with no case at all when a fresh dump holds none of the files above (a file with no case fails in Vitest).
describe('L3 browsing: the list of the screens', () => {
  it('screens.json gives each fixture of this file the screen that its cases expect', () => {
    const expected = { 'browse.html': 'browse', 'browse-progress-row.html': 'browse', 'profiles.html': 'profiles', 'login.html': 'error', 'search.html': 'search' };
    expect(Object.fromEntries(Object.keys(expected).map((file) => [file, listedScreen(file)]))).toEqual(expected);
  });
});
