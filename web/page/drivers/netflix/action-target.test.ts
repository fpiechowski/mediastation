// @vitest-environment jsdom
// Ticket 12.1: what each key hit, through the whole runtime on the fixtures. The page replies to every `action` with `actionResult`
// carrying only the kind of target, and an OK without a ring on `/browse` before the cards are drawn does nothing instead of ringing the header.
// jsdom computes no layout, so sizes come from the measurement in focus-header.test.ts.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { ServiceDriver } from '../../runtime/driver';
import { start, type PageConfig, type PageRuntime } from '../../runtime/runtime';
import { SCREEN_CHECK_MS } from '../../runtime/screen';
import browse from './fixtures/browse.html?raw';
import errorFixture from './fixtures/error.html?raw';
import modalFixture from './fixtures/modal.html?raw';
import profiles from './fixtures/profiles.html?raw';
import search from './fixtures/search.html?raw';
import skipIntro from './fixtures/watch-skip-intro.html?raw';
import audioSubtitle from './fixtures/watch-audio-subtitle.html?raw';
import stillWatching from './fixtures/watch-still-watching.html?raw';
import watch from './fixtures/watch.html?raw';

const VIEWPORT = 1920;
const MODAL_SELECTOR = '[data-uia="modal-motion-container-DETAIL_MODAL"]';
const MODAL_ACTIONS = '[data-uia="play-button"], [data-uia="add-to-my-list"], [data-uia="thumbs-rate-button"], [data-uia^="audio-toggle"], [data-uia="previewModal-closebtn"]';
const MODAL_CONTENT = '[data-uia="dropdown-toggle"], [data-uia="titleCard--container"]:not([tabindex="-1"]), [data-uia="section-expand"]';
const ICON = '[data-uia="navigation+actions+search+icon"]';
const FIELD = '[data-uia="navigation+actions+search+input"]';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };

const rect = (left: number, top: number, width: number, height = 100) => ({ left, right: left + width, top, bottom: top + height, width, height }) as DOMRect;
const everything = () => [...document.querySelectorAll<HTMLElement>('*')];
const ringed = () => everything().filter((element) => element.style.getPropertyValue('box-shadow') !== '');
const nameOf = (element: HTMLElement | undefined) => element?.getAttribute('data-uia');
const icon = () => document.querySelector<HTMLElement>(ICON)!;
const field = () => document.querySelector<HTMLInputElement>(FIELD)!;
const links = () => [...document.querySelectorAll<HTMLElement>('a[data-uia^="nav-"]')];
const carouselRows = () => [...document.querySelectorAll<HTMLElement>('[data-uia^="carousel-row-section"]')];
const cardsOf = (row: Element) => [...row.querySelectorAll<HTMLElement>('a[data-uia$="-card"]')];
const stub = (element: HTMLElement, box: DOMRect) => {
  element.getBoundingClientRect = () => box;
};

/** The layout of focus-header.test.ts: links at y = 20, the icon at 1579,20, the closed field hidden, cards 256 px apart. */
function layout(): void {
  for (const element of everything()) element.scrollIntoView = vi.fn();
  const nav = document.querySelector<HTMLElement>('[data-uia="navigation"]');
  if (nav) {
    stub(nav, rect(0, 0, 1905, 80));
    links().forEach((link, index) => stub(link, rect(160 + index * 116, 20, 115, 41)));
  }
  if (document.querySelector(ICON)) {
    stub(icon(), rect(1579, 20, 40, 40));
    stub(field(), rect(1219, 12, 400, 56));
    icon().style.visibility = 'visible';
    field().style.visibility = 'hidden';
  }
  carouselRows().forEach((row, line) => cardsOf(row).forEach((card, index) => stub(card, rect(60 + index * 256, 300 + line * 200, 248))));
}

/** The layout of watch-interrupt.test.ts for screens without rows: every link and button in view, at y = 300; videos play. */
function layoutButtons(): void {
  for (const element of everything()) element.scrollIntoView = vi.fn();
  [...document.querySelectorAll<HTMLElement>('a, button, [role="button"], [data-uia^="player-skip-"]')].forEach((item, index) => stub(item, rect(20 + (index % 8) * 200, 300, 150, 40)));
  for (const video of document.querySelectorAll('video')) Object.defineProperty(video, 'paused', { configurable: true, value: false });
}

function load(html: string, path: string, arrange: () => void = layout): void {
  document.documentElement.innerHTML = new DOMParser().parseFromString(html, 'text/html').documentElement.innerHTML;
  window.history.replaceState(null, '', path);
  arrange();
}

type Sent = { v: number; type: string; id: unknown; payload: unknown };
let sent: Sent[] = [];
let runtime: PageRuntime;
let driver: ServiceDriver;
let next = 0;
let clicks: EventTarget[] = [];

const press = (key: string) => runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: `t-${next++}`, payload: { key, repeat: false } }));
/** Kinds of target from every `actionResult` the page sent, in order. */
const targets = () => sent.filter((message) => message.type === 'actionResult').map((message) => (message.payload as { target: unknown }).target);
const settle = async () => {
  await vi.advanceTimersByTimeAsync(SCREEN_CHECK_MS + 1);
};
const countClick = (event: Event) => {
  event.preventDefault();
  clicks.push(event.target!);
};

// The window is shared by the tests, so the observer of the previous runtime must go quiet.
const observers: MutationObserver[] = [];
const RealObserver = window.MutationObserver;
window.MutationObserver = class extends RealObserver {
  constructor(callback: MutationCallback) {
    super(callback);
    observers.push(this);
  }
};

beforeEach(async () => {
  // A fresh driver module per test: `clicked` and `reported` do not survive between tests.
  vi.resetModules();
  driver = (await import('./driver')).netflixDriver;
  vi.useFakeTimers();
  window.innerWidth = VIEWPORT;
  window.localStorage.clear();
  window.sessionStorage.clear();
  sent = [];
  clicks = [];
  (window as unknown as Record<string, unknown>).__msBridge = (json: string) => sent.push(JSON.parse(json) as Sent);
  document.addEventListener('click', countClick);
});

afterEach(() => {
  document.removeEventListener('click', countClick);
  for (const observer of observers.splice(0)) observer.disconnect();
  vi.useRealTimers();
  vi.restoreAllMocks();
});

async function startOn(html: string, path: string, arrange: () => void = layout): Promise<void> {
  load(html, path, arrange);
  runtime = start(config, window, { netflix: driver })!;
  await settle();
}

/** The modal of the fixture appended to the page, as after an OK on a card, with its main actions in view. */
function openModal(): HTMLElement {
  const source = new DOMParser().parseFromString(modalFixture, 'text/html').querySelector(MODAL_SELECTOR)!;
  const modal = document.importNode(source, true) as HTMLElement;
  document.body.append(modal);
  for (const element of modal.querySelectorAll<HTMLElement>('*')) element.scrollIntoView = vi.fn();
  modal.querySelectorAll<HTMLElement>(MODAL_ACTIONS).forEach((action, index) => stub(action, rect(483 + index * 120, 506, 100)));
  return modal;
}

/** `/browse` with the header but no rows yet, as on a slow Netflix; the returned function draws the rows in their places. */
async function startOnBrowseWithoutRows(): Promise<() => void> {
  load(browse, '/browse');
  const held = carouselRows().map((row) => {
    const mark = document.createComment('row');
    row.replaceWith(mark);
    return { row, mark };
  });
  runtime = start(config, window, { netflix: driver })!;
  await settle();
  return () => {
    for (const { row, mark } of held) mark.replaceWith(row);
    layout();
  };
}

describe('/browse before the cards are drawn', () => {
  it('OK without a ring does nothing: no ring in the header, no click, target none', async () => {
    await startOnBrowseWithoutRows();
    expect(sent.find((message) => message.type === 'screen')?.payload).toEqual({ name: 'browse', root: true });

    expect(press('ok')).toBe('handled');

    expect(ringed()).toEqual([]);
    expect(clicks).toEqual([]);
    expect(targets()).toEqual(['none']);
  });

  it('cards drawn later: the next OK rings the first card, and the one after it clicks the card', async () => {
    const drawRows = await startOnBrowseWithoutRows();
    press('ok');
    drawRows();

    press('ok');
    const first = cardsOf(carouselRows()[0]!)[0]!;
    expect(ringed()).toEqual([first]);
    expect(clicks).toEqual([]);

    press('ok');
    expect(clicks).toEqual([first]);
    expect(targets()).toEqual(['none', 'ring', 'card']);
  });

  it.each([
    ['of width 0', rect(0, 300, 0)],
    ['right of the window', rect(1900, 300, 248)],
    ['left of the window', rect(-300, 300, 248)],
  ])('cards in the DOM but %s: OK without a ring gives none; once laid out the next OK rings a card', async (_name, box) => {
    await startOn(browse, '/browse');
    for (const card of carouselRows().flatMap(cardsOf)) stub(card, box);

    press('ok');
    expect(ringed()).toEqual([]);
    expect(clicks).toEqual([]);

    layout();
    press('ok');

    expect(ringed()).toEqual([cardsOf(carouselRows()[0]!)[0]]);
    expect(targets()).toEqual(['none', 'ring']);
  });

  it.each(['down', 'up'])('%s without rows still enters the header, as before', async (key) => {
    await startOnBrowseWithoutRows();

    press(key);

    expect(ringed().map(nameOf)).toEqual(['nav-home']);
    expect(targets()).toEqual(['ring']);
  });
});

/** The row drawn again as a new element, as Netflix does after a reply: the ringed card leaves the DOM before the tick restores it. */
function rerender(row: HTMLElement): HTMLElement {
  const fresh = row.cloneNode(true) as HTMLElement;
  for (const node of [fresh, ...fresh.querySelectorAll<HTMLElement>('*')]) node.removeAttribute('style');
  row.replaceWith(fresh);
  layout();
  return fresh;
}

describe('a ring restored before the key', () => {
  it('an arrow that stops at the row edge after `recover` is still ring', async () => {
    await startOn(browse, '/browse');
    press('down');
    const fresh = rerender(carouselRows()[0]!);

    press('left');

    expect(ringed()).toEqual([cardsOf(fresh)[0]]);
    expect(targets()).toEqual(['ring', 'ring']);
  });

  it('an OK that only restores the ring is ring, without a click', async () => {
    await startOn(browse, '/browse');
    press('down');
    press('right');
    const fresh = rerender(carouselRows()[0]!);

    press('ok');

    expect(ringed()).toEqual([cardsOf(fresh)[1]]);
    expect(clicks).toEqual([]);
    expect(targets()).toEqual(['ring', 'ring', 'ring']);
  });
});

describe('the OK guard is only on `browse`', () => {
  it('/search without results or suggestions: OK without a ring still enters the header', async () => {
    await startOn(search, '/search?q=1');
    document.querySelector('[data-uia="gallery"]')!.remove();
    for (const suggestion of document.querySelectorAll('a[data-uia="search-suggestion-item-link"]')) suggestion.remove();
    expect(sent.filter((message) => message.type === 'screen').at(-1)?.payload).toEqual({ name: 'search', root: false });

    press('ok');

    expect(ringed()).toHaveLength(1);
    expect(ringed()[0]!.closest('[data-uia="navigation"]')).not.toBeNull();
    expect(clicks).toEqual([]);
    expect(targets()).toEqual(['ring']);
  });
});

describe('kind of target per branch', () => {
  it('header: OK on a header link', async () => {
    await startOn(browse, '/browse');
    press('down');
    press('up');
    expect(ringed().map(nameOf)).toEqual(['nav-home']);

    press('ok');

    expect(clicks.map((target) => nameOf(target as HTMLElement))).toEqual(['nav-home']);
    expect(targets()).toEqual(['ring', 'ring', 'header']);
  });

  it('field: OK on the open search field gives it DOM focus', async () => {
    await startOn(browse, '/browse');
    // Netflix opens the field and focuses it on a click on the icon (measurement in focus-header.test.ts).
    icon().addEventListener('click', () => {
      icon().style.visibility = 'hidden';
      field().style.visibility = 'visible';
      field().focus();
    });
    press('down');
    press('up');
    for (let i = 0; i < 12 && ringed()[0] !== icon(); i++) press('right');
    expect(ringed()).toEqual([icon()]);
    sent = [];

    press('ok');
    expect(ringed()).toEqual([field()]);
    press('ok');

    expect(targets()).toEqual(['header', 'field']);
    expect(document.activeElement).toBe(field());
  });

  it('modalAction: OK on the main action of a modal', async () => {
    await startOn(browse, '/browse');
    openModal();
    await settle();
    expect(sent.filter((message) => message.type === 'screen').at(-1)?.payload).toEqual({ name: 'modal', root: false });
    expect(nameOf(ringed()[0])).toBe('play-button');

    press('ok');

    expect(clicks.map((target) => nameOf((target as HTMLElement).closest('[data-uia]') as HTMLElement))).toEqual(['play-button']);
    expect(targets()).toEqual(['modalAction']);
  });

  it('tile: OK on a tile of the profile gate', async () => {
    await startOn(profiles, '/browse');
    expect(nameOf(ringed()[0])).toMatch(/^profile-selector\+tile-/);

    press('ok');

    expect(clicks).toHaveLength(1);
    expect(targets()).toEqual(['tile']);
  });

  it.each([
    ['ok', 'player'],
    ['left', 'player'],
    ['up', 'none'],
  ])('watch: %s gives %s', async (key, target) => {
    await startOn(watch, '/watch/1');
    for (const video of document.querySelectorAll('video')) Object.defineProperty(video, 'paused', { configurable: true, value: false });

    press(key);

    expect(targets()).toEqual([target]);
  });

  it('none: an arrow at the row edge leaves the ring where it was', async () => {
    await startOn(browse, '/browse');
    press('down');
    const first = cardsOf(carouselRows()[0]!)[0]!;
    expect(ringed()).toEqual([first]);

    press('left');

    expect(ringed()).toEqual([first]);
    expect(targets()).toEqual(['ring', 'none']);
  });

  it('modalContent: OK on an episode of a modal', async () => {
    await startOn(browse, '/browse');
    const modal = openModal();
    modal.querySelectorAll<HTMLElement>(MODAL_CONTENT).forEach((item, index) => stub(item, rect(483 + (index % 3) * 320, 700 + Math.floor(index / 3) * 200, 300)));
    await settle();
    expect(nameOf(ringed()[0])).toBe('play-button');

    press('down');
    const item = ringed()[0]!;
    expect(item.matches(MODAL_CONTENT)).toBe(true);
    press('ok');

    expect(clicks).toEqual([item]);
    expect(targets()).toEqual(['ring', 'modalContent']);
  });

  it('screenAction: OK on the main action of an error screen', async () => {
    await startOn(errorFixture, '/browse', layoutButtons);
    const main = document.querySelector<HTMLElement>('.error-page--content--buttons button')!;
    expect(ringed()).toEqual([main]);

    press('ok');

    expect(clicks).toEqual([main]);
    expect(targets()).toEqual(['screenAction']);
  });

  it('prompt: OK on the skip button of the player', async () => {
    await startOn(skipIntro, '/watch/1', layoutButtons);
    const skip = document.querySelector<HTMLElement>('[data-uia^="player-skip-"]')!;

    press('ok');

    expect(clicks.some((target) => skip.contains(target as Node))).toBe(true);
    expect(targets()).toEqual(['prompt']);
  });

  it('overlay: OK on the main action of an overlay that interrupts the playback', async () => {
    await startOn(stillWatching, '/watch/1', layoutButtons);
    // The first key only rings the main action, unless the tick already did; OK with the ring clicks it.
    press('down');
    const main = ringed()[0]!;
    expect(main.closest('[data-uia="watch-video"]')).not.toBeNull();

    press('ok');

    expect(clicks).toEqual([main]);
    expect(targets().at(-1)).toBe('overlay');
  });

  it('panel: OK on the audio and subtitle button of the bar opens the panel, and OK on one of its items; moving in it is ring', async () => {
    await startOn(watch, '/watch/1', layoutButtons);
    const button = document.querySelector<HTMLElement>('[data-uia="control-audio-subtitle"]')!;
    // Netflix draws the panel on the click; here at once, so the key rings it without a tick.
    button.addEventListener('click', () => {
      const panel = new DOMParser().parseFromString(audioSubtitle, 'text/html').querySelector('[data-uia="selector-audio-subtitle"]')!;
      document.querySelector('[data-uia="watch-video"]')!.append(document.importNode(panel, true));
    });

    // ↓ shows the bar with the ring on play/pause, → walks the row (−10 s, +10 s, volume, then the button of this fixture), OK opens the panel (13.6).
    press('down');
    for (let step = 0; step < 4; step++) press('right');
    press('ok');
    press('down');
    press('ok');

    expect(ringed().map(nameOf)).toEqual(['subtitle-item-2']);
    expect(clicks).toEqual([button, ringed()[0]]);
    expect(targets()).toEqual(['ring', 'ring', 'ring', 'ring', 'ring', 'panel', 'ring', 'panel']);
  });

  it('ring: an arrow on the player that rings a skip button the tick has not reached yet', async () => {
    await startOn(skipIntro, '/watch/1', layoutButtons);
    const skip = document.querySelector<HTMLElement>('[data-uia^="player-skip-"]')!;
    const place = skip.parentElement!;
    skip.remove();
    await settle();
    expect(ringed()).toEqual([]);
    place.append(skip);

    press('up');
    press('up');

    expect(ringed()).toEqual([skip]);
    expect(targets()).toEqual(['ring', 'none']);
  });

  it('the reply carries the id of the action and nothing but the kind', async () => {
    await startOn(browse, '/browse');

    press('ok');

    const reply = sent.find((message) => message.type === 'actionResult')!;
    expect(reply).toEqual({ v: 1, type: 'actionResult', id: `t-${next - 1}`, payload: { target: 'ring' } });
  });
});
