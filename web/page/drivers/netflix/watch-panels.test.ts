// @vitest-environment jsdom
// Ticket 13.7: the speed and episode panels of the control bar of the Netflix player on `watch` (EXPERIENCE W1, W3–W9, W11; AD-6 "OK na kontrolce",
// decision 13.3 D2, AD-7), through the whole runtime on the cleaned dumps `watch-bar.html`, `watch-speed.html` and `watch-episodes.html`: real
// `deliver`, tick, driver and envelope from the binding, and a fake clock. jsdom has no Netflix, so a small stand-in does what the measurement of
// 13.1 saw: the pointer arriving on the button draws the panel 1.5 s later, leave events on the button or the root remove it 1.2 s later, a click on
// a speed moves its `-active`, and `pointerdown` on the items of the episode panel swaps the lists of episodes and seasons. The panel of audio and
// subtitles is in `watch-panel.test.ts`. The live checks never press an item of these panels (account limits, epic Notes 2026-11-27): this file does.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { FOCUS_RING, FOCUS_RING_INSET } from '../../runtime/focus';
import { start, type PageConfig, type PageRuntime, type PageWindow } from '../../runtime/runtime';
import { SCREEN_CHECK_MS, TICK_MS } from '../../runtime/screen';
import barFixture from './fixtures/watch-bar.html?raw';
import episodesFixture from './fixtures/watch-episodes.html?raw';
import speedFixture from './fixtures/watch-speed.html?raw';
import { BAR_HOLD_MS, BAR_NUDGE_MS, BAR_RING_MS } from './watch-bar-controller';
import { PANEL_WAIT_MS } from './watch-panel-controller';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };
const VIEW = '[data-uia="watch-video"]';
const PLAYER = '[data-uia="player"]';
const OPEN_MS = 1500;
const CLOSE_MS = 1200;
const LEAVE = ['pointerout', 'pointerleave', 'mouseout', 'mouseleave'];
const HOVER = ['pointerover', 'pointerenter', 'mouseover', 'mouseenter', 'pointermove', 'mousemove'];
// The row of W10, from the left, in `watch-bar.html`.
const ROW = [
  'control-play-pause-play',
  'control-back10',
  'control-forward10',
  'control-volume-high',
  'control-next',
  'control-episodes',
  'control-audio-subtitle',
  'control-speed',
];

const rect = (left: number, top: number, width: number, height = 100) => ({ left, right: left + width, top, bottom: top + height, width, height, x: left, y: top }) as DOMRect;
const everything = () => [...document.querySelectorAll<HTMLElement>('*')];
const ringed = () => everything().filter((element) => element.style.getPropertyValue('box-shadow') !== '');
const ringNames = () => ringed().map((element) => element.getAttribute('data-uia'));
const element = (selector: string) => document.querySelector<HTMLElement>(selector)!;
const elements = (selector: string) => [...document.querySelectorAll<HTMLElement>(selector)];
const shadow = (css: string) => {
  const probe = document.createElement('div');
  probe.style.setProperty('box-shadow', css);
  return probe.style.getPropertyValue('box-shadow');
};
const parse = (html: string) => new DOMParser().parseFromString(html, 'text/html');

interface Kind {
  readonly name: 'speed' | 'episodes';
  readonly root: string;
  readonly button: string;
  readonly buttonUia: string;
  readonly template: HTMLElement;
}
const KINDS = {
  speed: { name: 'speed', root: '[data-uia="watch-video-speed-controls"]', button: '[data-uia="control-speed"]', buttonUia: 'control-speed', template: parse(speedFixture).querySelector<HTMLElement>('[data-uia="watch-video-speed-controls"]')! },
  episodes: { name: 'episodes', root: '[data-uia="selector-episode"]', button: '[data-uia="control-episodes"]', buttonUia: 'control-episodes', template: parse(episodesFixture).querySelector<HTMLElement>('[data-uia="selector-episode"]')! },
} satisfies Record<string, Kind>;
const AUDIO = '[data-uia="control-audio-subtitle"]';

/** Every pointer or mouse event of the driver on a button, a panel or an item, with what the page can tell about it. */
type Seen = { type: string; on: string; trusted: boolean; buttons: number };
let runtime: PageRuntime;
let next = 0;
let clicks: EventTarget[] = [];
let seen: Seen[] = [];
let playerMoves: Array<{ at: number; x: number; y: number }> = [];
let sent: Array<{ v: number; type: string; id: unknown; payload: unknown }> = [];
let historyBack: ReturnType<typeof vi.fn<() => void>>;
let onLeave: 'closes' | 'ignores' = 'closes';
// What the stand-in of Netflix keeps: the list the episode panel shows, the speed that is on and the picks of an episode.
let shownList: 'episodes' | 'seasons' = 'episodes';
let picked: string[] = [];
const scrolled = vi.fn();

const observers: MutationObserver[] = [];
const RealObserver = window.MutationObserver;
window.MutationObserver = class extends RealObserver {
  constructor(callback: MutationCallback) {
    super(callback);
    observers.push(this);
  }
};

type Listening = { addEventListener: (...args: never[]) => void; removeEventListener: (...args: never[]) => void };
const spies: Array<{ target: Listening; spy: { mock: { calls: unknown[][] } } }> = [];

const countClick = (event: Event) => {
  event.preventDefault();
  clicks.push(event.target!);
};
const RECORDED = [...HOVER, ...LEAVE, 'pointerdown', 'mousedown', 'pointerup', 'mouseup'];
const record = (event: Event) => {
  const target = event.target as Element;
  const mouse = event as MouseEvent;
  if (target.matches?.(PLAYER)) {
    // The moves that hold the control bar (W11) are counted apart.
    if (event.type === 'pointermove') playerMoves.push({ at: Date.now(), x: mouse.clientX, y: mouse.clientY });
    return;
  }
  const uia = target.closest?.('[data-uia]')?.getAttribute('data-uia') ?? '?';
  const inPanel = target.closest?.(`${KINDS.speed.root}, ${KINDS.episodes.root}`) !== null;
  seen.push({ type: event.type, on: `${inPanel ? 'panel:' : ''}${uia}`, trusted: event.isTrusted, buttons: mouse.buttons });
};
const seenOn = (on: string) => seen.filter((entry) => entry.on === on).map((entry) => entry.type);

function testWindow(): PageWindow {
  const history = {
    get length() {
      return 2;
    },
    back: () => historyBack(),
  };
  const page: PageWindow = new Proxy(window as unknown as PageWindow, {
    get(target, key) {
      if (key === 'history') return history;
      if (key === 'top') return page;
      const value = Reflect.get(target, key) as unknown;
      return typeof value === 'function' && key !== 'MutationObserver' ? (value as (...args: unknown[]) => unknown).bind(target) : value;
    },
  });
  return page;
}

function setPaused(target: HTMLVideoElement, paused: boolean): void {
  Object.defineProperty(target, 'paused', { configurable: true, value: paused });
}

/** The buttons of the bar in a line at y = 900, all in view. */
function layoutBar(): void {
  [...document.querySelectorAll<HTMLElement>('button, [role="button"]')].forEach((button, index) => {
    button.getBoundingClientRect = () => rect(20 + (index % 9) * 200, 900, 150, 40);
    button.scrollIntoView = scrolled;
  });
}

const LIST_TOP = 100;
const ITEM_HEIGHT = 100;
// Three items fit in the pane: the list of the fixture has the back item and 5 items (DW-367), so the ring of the playing one starts below the fold.
const PANE_HEIGHT = 300;

/** Where the pane and its items stand: the shown list in the rectangle of the root and visible, the other off to the side and `visibility: hidden`. */
function layoutEpisodes(root: HTMLElement): void {
  root.getBoundingClientRect = () => rect(1200, LIST_TOP, 600, PANE_HEIGHT);
  const panes = { episodes: root.querySelector<HTMLElement>('[data-uia="episode-pane"]')!, seasons: root.querySelector<HTMLElement>('[data-uia="season-pane"]')! };
  for (const [list, pane] of Object.entries(panes) as Array<['episodes' | 'seasons', HTMLElement]>) {
    const shown = list === shownList;
    pane.style.overflowY = 'auto';
    pane.style.visibility = shown ? 'visible' : 'hidden';
    pane.getBoundingClientRect = () => rect(shown ? 1200 : -2000, LIST_TOP, 600, PANE_HEIGHT);
    [...pane.querySelectorAll<HTMLElement>('[data-uia="episode-pane-back"], [data-uia="episode-pane-item"], [data-uia^="season-pane-item-"]')].forEach((item, index) => {
      item.getBoundingClientRect = () => rect(shown ? 1200 : -2000, LIST_TOP + index * ITEM_HEIGHT - pane.scrollTop, 600, ITEM_HEIGHT);
    });
  }
}

function layoutSpeed(root: HTMLElement): void {
  root.getBoundingClientRect = () => rect(1300, 600, 500, 150);
  [...root.querySelectorAll<HTMLElement>('[data-uia^="playback-speed-item"]')].forEach((item, index) => {
    item.getBoundingClientRect = () => rect(1300 + index * 100, 620, 90, 100);
  });
}

/** Netflix draws the panel: the DOM focus goes to it, and what a pick does is the stand-in's to say. */
function showPanel(kind: Kind): HTMLElement {
  const shown = kind.template.cloneNode(true) as HTMLElement;
  element(VIEW).append(shown);
  if (kind.name === 'speed') {
    layoutSpeed(shown);
    // A click on a speed makes it the one that is on.
    shown.addEventListener('click', (event) => {
      const item = (event.target as Element).closest<HTMLElement>('[data-uia^="playback-speed-item"]');
      if (item === null) return;
      for (const other of shown.querySelectorAll('[data-uia="playback-speed-item-active"]')) other.setAttribute('data-uia', 'playback-speed-item');
      item.setAttribute('data-uia', 'playback-speed-item-active');
      picked.push(`speed:${[...shown.querySelectorAll('[data-uia^="playback-speed-item"]')].indexOf(item)}`);
    });
  } else {
    layoutEpisodes(shown);
    // The items of the episode panel only know the pointer going down (13.1).
    shown.addEventListener('pointerdown', (event) => {
      const item = (event.target as Element).closest<HTMLElement>('[data-uia="episode-pane-back"], [data-uia="episode-pane-item"], [data-uia^="season-pane-item-"]');
      if (item === null) return;
      const uia = item.getAttribute('data-uia')!;
      if (uia === 'episode-pane-back') shownList = 'seasons';
      else if (uia === 'episode-pane-item') picked.push(`episode:${[...shown.querySelectorAll('[data-uia="episode-pane-item"]')].indexOf(item)}`);
      else {
        shownList = 'episodes';
        for (const season of shown.querySelectorAll('[data-uia^="season-pane-item-"]')) season.setAttribute('aria-selected', season === item ? 'true' : 'false');
        // Another season has no episode that plays now.
        if (uia !== 'season-pane-item-3') for (const mark of shown.querySelectorAll('[data-uia="episode-pane-item-now-playing"]')) mark.remove();
        for (const episode of shown.querySelectorAll('[data-uia="episode-pane-item"]')) episode.setAttribute('aria-selected', episode.querySelector('[data-uia="episode-pane-item-now-playing"]') === null ? 'false' : 'true');
      }
      layoutEpisodes(shown);
    });
  }
  shown.focus();
  return shown;
}

/** The stand-in for Netflix: the pointer arriving on the button draws the panel after `after`, and leave events on the button or the root remove it after `CLOSE_MS`. */
function netflixOpens(kind: Kind, after = OPEN_MS): void {
  let drawing = false;
  const leave = () => {
    if (onLeave === 'ignores') return;
    setTimeout(() => document.querySelector(kind.root)?.remove(), CLOSE_MS);
  };
  element(kind.button).addEventListener('mouseenter', () => {
    if (drawing || document.querySelector(kind.root) !== null) return;
    drawing = true;
    setTimeout(() => {
      drawing = false;
      showPanel(kind).addEventListener('mouseleave', leave);
    }, after);
  });
  element(kind.button).addEventListener('mouseleave', leave);
}

/** `watch` playing with the bar fixture, the controls on the screen and the stand-in for the panels of `kinds`. */
async function startWatching(...kinds: Kind[]): Promise<void> {
  document.documentElement.innerHTML = parse(barFixture).documentElement.innerHTML;
  window.history.replaceState(null, '', '/watch/1');
  layoutBar();
  for (const video of document.querySelectorAll('video')) setPaused(video, false);
  for (const kind of kinds) netflixOpens(kind);
  vi.resetModules();
  const { netflixDriver } = await import('./driver');
  (window as unknown as Record<string, unknown>).__msBridge = (json: string) => sent.push(JSON.parse(json) as (typeof sent)[number]);
  runtime = start(config, testWindow(), { netflix: netflixDriver })!;
  await vi.advanceTimersByTimeAsync(SCREEN_CHECK_MS + 1);
  expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'watch', root: false } });
}

/** Sends a key and returns the `actionResult` target the driver answered with. */
const press = (key: string, repeat = false) => {
  const id = `a-${next++}`;
  expect(runtime.deliver(JSON.stringify({ v: 1, type: 'action', id, payload: { key, repeat } }))).toBe('handled');
  return (sent.find((message) => message.type === 'actionResult' && message.id === id)?.payload as { target?: string } | undefined)?.target;
};
const back = () => {
  const id = `b-${next++}`;
  expect(runtime.deliver(JSON.stringify({ v: 1, type: 'back', id, payload: null }))).toBe('handled');
  return (sent.find((message) => message.type === 'backResult' && message.id === id)!.payload as { handled: boolean }).handled;
};
const pause = () => {
  vi.spyOn(element('video') as HTMLVideoElement, 'pause').mockImplementation(() => setPaused(element('video') as HTMLVideoElement, true));
  expect(runtime.deliver(JSON.stringify({ v: 1, type: 'pause', id: `p-${next++}`, payload: null }))).toBe('handled');
};
const trusted = () => sent.filter((message) => message.type === 'trustedKey').map((message) => message.payload);
const tick = async (count = 1) => {
  await vi.advanceTimersByTimeAsync(TICK_MS * count);
};
const advance = (ms: number) => vi.advanceTimersByTimeAsync(ms);

/** → along the row until the ring stands on `uia`, at most as many times as the row is long (a mutated driver must fail, not loop). */
const walkTo = (uia: string) => {
  for (let step = 0; step < ROW.length && ringNames()[0] !== uia; step++) press('right');
  expect(ringNames()).toEqual([uia]);
};
/** ↓ shows the bar, → walks to the button of the panel and OK asks for it; the ring is on the button of the bar. */
const toButton = (kind: Kind) => {
  press('down');
  walkTo(kind.buttonUia);
};
/** The way to the open panel: the button, OK, and the time Netflix needs to draw the panel and the tick that rings it. */
async function openPanel(kind: Kind): Promise<void> {
  toButton(kind);
  expect(press('ok')).toBe('panel');
  await advance(OPEN_MS + TICK_MS);
  expect(document.querySelector(kind.root)).not.toBeNull();
  clicks = [];
  seen = [];
}
const panel = (kind: Kind) => document.querySelector<HTMLElement>(kind.root);
const items = (kind: Kind) => (kind.name === 'speed' ? elements(`${kind.root} [data-uia^="playback-speed-item"]`) : elements(`${kind.root} [data-uia="episode-pane-back"], ${kind.root} [data-uia="episode-pane-item"]`));

beforeEach(() => {
  vi.useFakeTimers();
  window.innerWidth = 1920;
  window.localStorage.clear();
  window.sessionStorage.clear();
  clicks = [];
  seen = [];
  playerMoves = [];
  sent = [];
  picked = [];
  shownList = 'episodes';
  onLeave = 'closes';
  historyBack = vi.fn<() => void>();
  scrolled.mockClear();
  (Element.prototype as { scrollIntoView?: unknown }).scrollIntoView = scrolled;
  document.addEventListener('click', countClick);
  for (const type of RECORDED) document.addEventListener(type, record, true);
  for (const target of [window, document] as unknown as Listening[]) spies.push({ target, spy: vi.spyOn(target, 'addEventListener') as never });
});

afterEach(() => {
  for (const { target, spy } of spies.splice(0)) {
    for (const call of spy.mock.calls) (target.removeEventListener as (...args: unknown[]) => void)(...call);
  }
  document.removeEventListener('click', countClick);
  for (const type of RECORDED) document.removeEventListener(type, record, true);
  delete (Element.prototype as { scrollIntoView?: unknown }).scrollIntoView;
  for (const observer of observers.splice(0)) observer.disconnect();
  vi.useRealTimers();
  vi.restoreAllMocks();
});

describe.each([KINDS.speed, KINDS.episodes])('$name panel: opening, ring, Back, closing (W1, W3, W5–W9, W11)', (kind) => {
  const START = kind.name === 'speed' ? 'playback-speed-item-active' : 'episode-pane-item';

  it('OK on the button: the pointer arrives on it (six events, in order, no button down, untrusted), no click(), `panel`; the second OK while it opens is `none`', async () => {
    await startWatching(kind);
    toButton(kind);
    seen = [];

    expect(press('ok')).toBe('panel');

    expect(seenOn(kind.buttonUia)).toEqual(HOVER);
    expect(seen.every((entry) => !entry.trusted && entry.buttons === 0)).toBe(true);
    expect(clicks).toEqual([]);
    expect(press('ok')).toBe('none');
    expect(seenOn(kind.buttonUia)).toEqual(HOVER);
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
    expect(ringNames()).toEqual([kind.buttonUia]);
  });

  it('the panel Netflix draws takes the ring on its start item (inset); the bar leaves the ring, and the buttons of the panel are not an overlay', async () => {
    await startWatching(kind);
    toButton(kind);
    press('ok');
    await advance(OPEN_MS + TICK_MS);

    expect(ringNames()).toEqual([START]);
    expect(ringed()[0]!.style.getPropertyValue('box-shadow')).toBe(shadow(FOCUS_RING_INSET));
    expect(ringed()[0]!.style.getPropertyValue('box-shadow')).not.toBe(shadow(FOCUS_RING));
    if (kind.name === 'episodes') expect(ringed()[0]!.querySelector('[data-uia="episode-pane-item-now-playing"]')).not.toBeNull();
    // A few more ticks: the panel stays open (an overlay would be closed, W6) and the ring stays in it.
    await tick(4);
    expect(panel(kind)).not.toBeNull();
    expect(ringNames()).toEqual([START]);
    expect(seen.filter((entry) => LEAVE.includes(entry.type))).toEqual([]);
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
    // The page did not scroll for the ring (W9).
    expect(scrolled).not.toHaveBeenCalled();
  });

  it('a panel that does not come in 2 s: the ring stays on the button, and the next OK opens it again', async () => {
    await startWatching();
    // No stand-in: Netflix never draws the panel.
    toButton(kind);
    expect(press('ok')).toBe('panel');
    expect(press('ok')).toBe('none');
    await advance(PANEL_WAIT_MS + TICK_MS);
    expect(ringNames()).toEqual([kind.buttonUia]);
    seen = [];

    expect(press('ok')).toBe('panel');

    expect(seenOn(kind.buttonUia)).toEqual(HOVER);
    expect(clicks).toEqual([]);
  });

  it('W11: the bar holds while the panel is open: a move on the player at least every second, each at another point, the ring stays in the panel', async () => {
    await startWatching(kind);
    await openPanel(kind);
    playerMoves = [];

    await advance(10_000);

    expect(playerMoves.length).toBeGreaterThanOrEqual(10_000 / 1000);
    for (let index = 1; index < playerMoves.length; index++) {
      expect(playerMoves[index]!.at - playerMoves[index - 1]!.at).toBeLessThanOrEqual(1000);
      expect([playerMoves[index]!.x, playerMoves[index]!.y]).not.toEqual([playerMoves[index - 1]!.x, playerMoves[index - 1]!.y]);
    }
    expect(playerMoves[0]!.at - (Date.now() - 10_000)).toBeLessThanOrEqual(BAR_NUDGE_MS + TICK_MS);
    expect(ringNames()).toEqual([START]);
    expect(panel(kind)).not.toBeNull();
    expect(BAR_NUDGE_MS + TICK_MS).toBeLessThanOrEqual(1000);
    expect(BAR_HOLD_MS).toBeLessThan(10_000);
  });

  it('W5: Back closes the panel with leave events on its root and its button, puts the ring on the button, `handled` and no history.back; the count for hiding starts again', async () => {
    await startWatching(kind);
    await openPanel(kind);

    expect(back()).toBe(true);

    expect(seenOn(`panel:${kind.root.slice(11, -2)}`)).toEqual(LEAVE);
    expect(seenOn(kind.buttonUia)).toEqual(LEAVE);
    expect(seen.every((entry) => !entry.trusted)).toBe(true);
    expect(ringNames()).toEqual([kind.buttonUia]);
    expect(historyBack).not.toHaveBeenCalled();
    await advance(CLOSE_MS + TICK_MS);
    expect(panel(kind)).toBeNull();
    expect(ringNames()).toEqual([kind.buttonUia]);
    // The count started again: the ring drops BAR_RING_MS after Back, not after the key before it.
    await advance(BAR_RING_MS - CLOSE_MS - TICK_MS * 2);
    expect(ringNames()).toEqual([kind.buttonUia]);
    await advance(TICK_MS * 4);
    expect(ringNames()).toEqual([]);
    expect(trusted()).toEqual([]);
  });

  it('W7: Netflix closes the panel by itself: the ring goes to the button of the panel and the count starts again; with the bar gone the ring just goes', async () => {
    await startWatching(kind);
    await openPanel(kind);

    panel(kind)!.remove();
    await tick();

    expect(ringNames()).toEqual([kind.buttonUia]);
    expect(seen.filter((entry) => LEAVE.includes(entry.type))).toEqual([]);
    await advance(BAR_RING_MS - TICK_MS * 3);
    expect(ringNames()).toEqual([kind.buttonUia]);
    await advance(TICK_MS * 4);
    expect(ringNames()).toEqual([]);

    await openPanel(kind);
    element(kind.button).style.visibility = 'hidden';
    panel(kind)!.remove();
    await tick();

    expect(ringNames()).toEqual([]);
    expect(press('ok')).toBe('player');
    expect(trusted()).toEqual([{ key: 'Space' }]);
  });

  it('DW-201: a panel Netflix did not close does not take keys; OK on its button takes it back with the ring and without a new opening; Back on the bar hides the bar, the next one leaves', async () => {
    await startWatching(kind);
    await openPanel(kind);
    onLeave = 'ignores';

    expect(back()).toBe(true);
    await advance(PANEL_WAIT_MS + TICK_MS * 2);

    expect(panel(kind)).not.toBeNull();
    expect(ringNames()).toEqual([kind.buttonUia]);
    // The keys follow the bar: → moves along the row, not in the panel.
    seen = [];
    expect(press('left')).toBe('ring');
    expect(press('right')).toBe('ring');
    expect(ringNames()).toEqual([kind.buttonUia]);
    expect(clicks).toEqual([]);

    expect(press('ok')).toBe('panel');

    expect(ringNames()).toEqual([START]);
    expect(seenOn(kind.buttonUia)).toEqual([]);
    expect(clicks).toEqual([]);

    expect(back()).toBe(true);
    await advance(PANEL_WAIT_MS + TICK_MS * 2);
    expect(back()).toBe(true);
    expect(ringNames()).toEqual([]);
    expect(historyBack).not.toHaveBeenCalled();
    expect(back()).toBe(true);
    expect(historyBack).toHaveBeenCalledTimes(1);
  });

  it('W6: an overlay that shows closes the panel and takes the ring; the move of the bar ends', async () => {
    await startWatching(kind);
    await openPanel(kind);
    const dialog = document.createElement('div');
    dialog.setAttribute('role', 'dialog');
    dialog.innerHTML = '<button data-uia="interrupt-autoplay-continue" type="button">Akcja 1</button>';
    const main = dialog.querySelector('button')!;
    main.getBoundingClientRect = () => rect(700, 500, 200, 60);
    element(PLAYER).append(dialog);

    await tick(2);

    expect(seenOn(kind.buttonUia)).toEqual(LEAVE);
    expect(ringed()).toEqual([main]);
    await advance(CLOSE_MS + TICK_MS * 2);
    expect(panel(kind)).toBeNull();
    expect(ringed()).toEqual([main]);
    playerMoves = [];
    await advance(5000);
    expect(playerMoves).toEqual([]);
  });

  it('W8: leaving the app closes the panel with leave events and drops the ring; the video stops', async () => {
    await startWatching(kind);
    await openPanel(kind);

    pause();

    expect(seenOn(kind.buttonUia)).toEqual(LEAVE);
    expect(ringNames()).toEqual([]);
    await advance(CLOSE_MS + TICK_MS);
    expect(panel(kind)).toBeNull();
    expect(ringNames()).toEqual([]);
  });

  it('W8: an opening given up before the panel shows (another key): the panel that Netflix draws later closes, with no ring', async () => {
    await startWatching(kind);
    toButton(kind);
    expect(press('ok')).toBe('panel');

    expect(press('left')).toBe('ring');
    await advance(OPEN_MS + TICK_MS);

    expect(seenOn(kind.buttonUia)).toEqual([...HOVER, ...LEAVE]);
    // The ring is on the button the key took it to, none in the panel that came late.
    expect(ringNames()).toEqual([ROW[ROW.indexOf(kind.buttonUia) - 1]]);
    await advance(CLOSE_MS + TICK_MS);
    expect(panel(kind)).toBeNull();
  });
});

describe('speed panel: walking and picking (W3, W4, W9)', () => {
  const kind = KINDS.speed;

  it('←/→ walk the speeds without wrapping (`ring`, at the ends `none`), ↑/↓ are `none`; the ring is inset on each and never scrolls the page', async () => {
    await startWatching(kind);
    await openPanel(kind);
    const speeds = items(kind);
    expect(speeds).toHaveLength(5);
    // The one that is on is the last of the five.
    expect(ringed()).toEqual([speeds[4]]);

    expect(press('right')).toBe('none');
    expect(press('up')).toBe('none');
    expect(press('down')).toBe('none');
    for (const index of [3, 2, 1, 0]) {
      expect(press('left')).toBe('ring');
      expect(ringed()).toEqual([speeds[index]]);
      expect(ringed()[0]!.style.getPropertyValue('box-shadow')).toBe(shadow(FOCUS_RING_INSET));
    }
    expect(press('left')).toBe('none');
    expect(press('right')).toBe('ring');
    expect(ringed()).toEqual([speeds[1]]);
    expect(clicks).toEqual([]);
    expect(scrolled).not.toHaveBeenCalled();
    expect(trusted()).toEqual([]);
  });

  it('OK on another speed: one click() on it, `panel`; the panel stays and the ring is on the speed that is on now, after the redraw too', async () => {
    await startWatching(kind);
    await openPanel(kind);
    press('left');
    press('left');
    const chosen = items(kind)[2]!;
    expect(ringed()).toEqual([chosen]);

    expect(press('ok')).toBe('panel');

    expect(clicks).toEqual([chosen]);
    expect(picked).toEqual(['speed:2']);
    expect(chosen.getAttribute('data-uia')).toBe('playback-speed-item-active');
    expect(panel(kind)).not.toBeNull();
    await tick(2);
    expect(ringed()).toEqual([chosen]);
    expect(seen.filter((entry) => LEAVE.includes(entry.type))).toEqual([]);
  });

  it('OK on the speed that is on: a click like the one in Netflix, nothing changes', async () => {
    await startWatching(kind);
    await openPanel(kind);
    const active = element('[data-uia="playback-speed-item-active"]');

    expect(press('ok')).toBe('panel');

    expect(clicks).toEqual([active]);
    expect(element('[data-uia="playback-speed-item-active"]')).toBe(active);
    expect(ringed()).toEqual([active]);
  });

  it('the panel redrawn with new elements: the ring comes back to the speed that is on, and a key moves on from there', async () => {
    await startWatching(kind);
    await openPanel(kind);
    press('left');
    const old = panel(kind)!;
    const fresh = old.cloneNode(true) as HTMLElement;
    // Netflix draws new elements: the ring styles of the engine were on the old ones.
    fresh.querySelectorAll('[style]').forEach((styled) => styled.removeAttribute('style'));
    layoutSpeed(fresh);
    old.replaceWith(fresh);
    fresh.querySelectorAll('[data-uia="playback-speed-item-active"]').forEach((item) => item.setAttribute('data-uia', 'playback-speed-item'));
    fresh.querySelectorAll('[data-uia^="playback-speed-item"]')[1]!.setAttribute('data-uia', 'playback-speed-item-active');
    fresh.querySelectorAll<HTMLElement>('[data-uia^="playback-speed-item"]').forEach((item, index) => {
      item.getBoundingClientRect = () => rect(1300 + index * 100, 620, 90, 100);
    });

    await tick();

    expect(ringed()).toEqual([fresh.querySelector('[data-uia="playback-speed-item-active"]')]);
    expect(press('right')).toBe('ring');
    expect(ringed()).toEqual([fresh.querySelectorAll('[data-uia^="playback-speed-item"]')[2]]);
  });
});

describe('episode panel: walking, scrolling and picking (W3, W4, W9, D4, D6)', () => {
  const kind = KINDS.episodes;
  const list = () => element('[data-uia="episode-pane"]');
  const seasons = () => element('[data-uia="season-pane"]');
  const rows = () => items(kind);

  it('the ring starts on the episode that plays; ↑/↓ walk `episode-pane-back` and the episodes without wrapping, ←/→ are `none`', async () => {
    await startWatching(kind);
    await openPanel(kind);
    const all = rows();
    expect(all[0]!.getAttribute('data-uia')).toBe('episode-pane-back');
    expect(all).toHaveLength(6);
    const playing = all[3]!;
    expect(playing.querySelector('[data-uia="episode-pane-item-now-playing"]')).not.toBeNull();
    expect(ringed()).toEqual([playing]);

    expect(press('left')).toBe('none');
    expect(press('right')).toBe('none');
    for (let index = 2; index >= 0; index--) {
      expect(press('up')).toBe('ring');
      expect(ringed()).toEqual([all[index]]);
    }
    expect(press('up')).toBe('none');
    expect(ringNames()).toEqual(['episode-pane-back']);
    for (let index = 1; index <= 5; index++) expect(press('down')).toBe('ring');
    expect(ringed()).toEqual([all[5]]);
    expect(press('down')).toBe('none');
    expect(clicks).toEqual([]);
    expect(seen.filter((entry) => entry.type.includes('down'))).toEqual([]);
    expect(trusted()).toEqual([]);
  });

  it('the list scrolls so that the ringed item is whole in view; the page and the video do not scroll', async () => {
    await startWatching(kind);
    await openPanel(kind);
    // Three items fit in the pane of 300 px: the episode that plays is the fourth item (after the back item), so the ring started below the fold.
    const all = rows();
    expect(list().scrollTop).toBeGreaterThan(0);
    const after = (index: number) => {
      const box = list().getBoundingClientRect();
      const itemRect = all[index]!.getBoundingClientRect();
      expect(itemRect.top).toBeGreaterThanOrEqual(box.top);
      expect(itemRect.bottom).toBeLessThanOrEqual(box.bottom);
    };
    after(3);
    for (let index = 0; index < 3; index++) press('up');
    after(0);
    expect(list().scrollTop).toBe(0);
    for (let index = 1; index <= 5; index++) {
      press('down');
      after(index);
    }
    expect(scrolled).not.toHaveBeenCalled();
    expect(document.documentElement.scrollTop).toBe(0);
  });

  it('OK on `episode-pane-back`: the whole pointer sequence on it (`buttons: 1` only between down and up), `panel`; the ring goes to the current season', async () => {
    await startWatching(kind);
    await openPanel(kind);
    for (let index = 0; index < 3; index++) press('up');
    expect(ringNames()).toEqual(['episode-pane-back']);
    seen = [];

    expect(press('ok')).toBe('panel');

    const back = seen.filter((entry) => entry.on === 'panel:episode-pane-back');
    expect(back.map((entry) => entry.type)).toEqual([...HOVER, 'pointerdown', 'mousedown', 'pointerup', 'mouseup']);
    expect(back.map((entry) => [entry.type, entry.buttons]).filter(([, buttons]) => buttons === 1)).toEqual([
      ['pointerdown', 1],
      ['mousedown', 1],
    ]);
    expect(back.every((entry) => !entry.trusted)).toBe(true);
    expect(clicks).toEqual([element('[data-uia="episode-pane-back"]')]);
    expect(trusted()).toEqual([]);
    expect(shownList).toBe('seasons');

    await tick();

    expect(ringNames()).toEqual(['season-pane-item-3']);
    expect(element('[data-uia="season-pane-item-3"]').getAttribute('aria-selected')).toBe('true');
    expect(ringed()[0]!.style.getPropertyValue('box-shadow')).toBe(shadow(FOCUS_RING_INSET));
    expect(panel(kind)).not.toBeNull();
  });

  it('a key between the swap of the lists and the tick: the ring comes to the seasons first and the key moves on from there', async () => {
    await startWatching(kind);
    await openPanel(kind);
    for (let index = 0; index < 3; index++) press('up');
    press('ok');

    expect(press('up')).toBe('ring');

    expect(ringNames()).toEqual(['season-pane-item-2']);
  });

  it('OK on the current season: the sequence on it, `panel`, the episodes show again and the ring goes to the episode that plays', async () => {
    await startWatching(kind);
    await openPanel(kind);
    for (let index = 0; index < 3; index++) press('up');
    press('ok');
    await tick();
    expect(ringNames()).toEqual(['season-pane-item-3']);
    seen = [];

    expect(press('ok')).toBe('panel');

    expect(seenOn('panel:season-pane-item-3')).toEqual([...HOVER, 'pointerdown', 'mousedown', 'pointerup', 'mouseup']);
    await tick();
    expect(shownList).toBe('episodes');
    expect(ringed()).toEqual([rows()[3]]);
    expect(ringed()[0]!.querySelector('[data-uia="episode-pane-item-now-playing"]')).not.toBeNull();
    expect(picked).toEqual([]);
  });

  it('OK on another season: the episodes of it show, and the ring goes to the first episode, as none of them plays', async () => {
    await startWatching(kind);
    await openPanel(kind);
    for (let index = 0; index < 3; index++) press('up');
    press('ok');
    await tick();
    expect(press('up')).toBe('ring');
    expect(ringNames()).toEqual(['season-pane-item-2']);

    expect(press('ok')).toBe('panel');

    await tick();
    expect(shownList).toBe('episodes');
    expect(ringed()).toEqual([rows()[1]]);
    expect(rows()[1]!.getAttribute('data-uia')).toBe('episode-pane-item');
  });

  it('↑/↓ in the list of seasons walk the seasons without wrapping', async () => {
    await startWatching(kind);
    await openPanel(kind);
    for (let index = 0; index < 3; index++) press('up');
    press('ok');
    await tick();
    const all = elements('[data-uia^="season-pane-item-"]');
    expect(all).toHaveLength(5);
    // The current season stands at position 3 (DW-367): the keys move both ways from it.
    expect(ringed()).toEqual([all[2]]);

    for (let index = 3; index <= 4; index++) {
      expect(press('down')).toBe('ring');
      expect(ringed()).toEqual([all[index]]);
    }
    expect(press('down')).toBe('none');
    for (let index = 3; index >= 0; index--) {
      expect(press('up')).toBe('ring');
      expect(ringed()).toEqual([all[index]]);
    }
    expect(press('up')).toBe('none');
    expect(press('left')).toBe('none');
  });

  it('D6: OK on an episode (Vitest only: a live run would start another episode): the whole sequence, `panel`; the panel closes as on leaving and neither the panel ring nor the bar ring stays', async () => {
    await startWatching(kind);
    await openPanel(kind);
    press('down');
    const other = rows()[4]!;
    expect(ringed()).toEqual([other]);
    seen = [];

    expect(press('ok')).toBe('panel');

    const on = seen.filter((entry) => entry.on === 'panel:episode-pane-item');
    expect(on.map((entry) => entry.type)).toEqual([...HOVER, 'pointerdown', 'mousedown', 'pointerup', 'mouseup']);
    expect(on.every((entry) => !entry.trusted)).toBe(true);
    expect(clicks).toEqual([other]);
    expect(picked).toEqual(['episode:3']);
    expect(trusted()).toEqual([]);
    expect(seenOn(kind.buttonUia)).toEqual(LEAVE);
    expect(ringNames()).toEqual([]);
    await advance(CLOSE_MS + TICK_MS * 2);
    expect(panel(kind)).toBeNull();
    // No W7: the ring does not come to the button, and the keys are the player's.
    expect(ringNames()).toEqual([]);
    expect(press('ok')).toBe('player');
  });

  it('D4: with both lists passing the test the episodes win; a list hidden only by `visibility`, or only by its place, does not count', async () => {
    await startWatching(kind);
    await openPanel(kind);
    const root = panel(kind)!;
    // Both lists in the root and visible: the episodes.
    seasons().style.visibility = 'visible';
    seasons().getBoundingClientRect = () => rect(1200, LIST_TOP, 600, PANE_HEIGHT);
    expect(rows()).toHaveLength(6);
    expect(press('up')).toBe('ring');
    expect(ringed()[0]!.getAttribute('data-uia')).toBe('episode-pane-item');

    // The episodes hidden only by `visibility`, the seasons shown: the seasons.
    list().style.visibility = 'hidden';
    await tick();
    expect(root.isConnected).toBe(true);
    expect(ringed()[0]!.getAttribute('data-uia')).toBe('season-pane-item-3');

    // The episodes back, the seasons off to the side only by their place: the episodes.
    list().style.visibility = 'visible';
    seasons().getBoundingClientRect = () => rect(-2000, LIST_TOP, 600, PANE_HEIGHT);
    await tick();
    expect(ringed()[0]!.getAttribute('data-uia')).toBe('episode-pane-item');
  });
});

describe('the bar around the panels (W1, W10, W6)', () => {
  it('a film has no episodes button: the ring skips its place and OK on it opens nothing', async () => {
    await startWatching(KINDS.episodes, KINDS.speed);
    element(KINDS.episodes.button).remove();
    press('down');

    walkTo('control-next');
    expect(press('right')).toBe('ring');
    expect(ringNames()).toEqual(['control-audio-subtitle']);
    seen = [];
    walkTo('control-speed');
    expect(ringNames()).toEqual(['control-speed']);
    expect(press('left')).toBe('ring');
    expect(press('left')).toBe('ring');
    expect(ringNames()).toEqual(['control-next']);
    expect(seen.filter((entry) => entry.type === 'mouseenter')).toEqual([]);
    expect(press('ok')).toBe('player');
  });

  it('OK on the button of another panel while one Netflix did not close is open: that other panel opens', async () => {
    await startWatching(KINDS.speed, KINDS.episodes);
    await openPanel(KINDS.speed);
    onLeave = 'ignores';
    expect(back()).toBe(true);
    await advance(PANEL_WAIT_MS + TICK_MS * 2);
    expect(panel(KINDS.speed)).not.toBeNull();
    expect(press('left')).toBe('ring');
    expect(press('left')).toBe('ring');
    expect(ringNames()).toEqual(['control-episodes']);
    onLeave = 'closes';

    expect(press('ok')).toBe('panel');

    await advance(OPEN_MS + TICK_MS);
    expect(panel(KINDS.episodes)).not.toBeNull();
    expect(ringNames()).toEqual(['episode-pane-item']);
  });

  it('the panel of audio and subtitles (12.9) still opens by a click, and the other kinds do not click', async () => {
    await startWatching(KINDS.speed);
    press('down');
    walkTo('control-audio-subtitle');
    seen = [];

    expect(press('ok')).toBe('panel');

    expect(clicks).toEqual([element(AUDIO)]);
    expect(seenOn('control-audio-subtitle')).toEqual([]);
  });
});
