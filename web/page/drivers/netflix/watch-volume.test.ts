// @vitest-environment jsdom
// Ticket 13.8: the volume panel of the control bar of the Netflix player on `watch` (EXPERIENCE W2, W3, W5–W9, W11; AD-6 "OK na kontrolce", "Suwak",
// decision 13.2, DW-366, AD-7), through the whole runtime on the cleaned dumps `watch-bar.html` and `watch-volume.html`: real `deliver`, tick, driver
// and envelope from the binding, and a fake clock. jsdom has no Netflix, so a small stand-in does what the measurement of 13.1 saw: the pointer arriving
// on the volume button draws the panel 1.5 s later, leave events on the button or the root remove it 1.2 s later, and a `pointerdown` on the slider sets
// `video.volume` from `clientY` and the rectangle of the rail, takes the mute off and renames the button (`-high`, `-low`, `-off`). A `click()` on the
// button toggles the mute, as it does at Netflix, so a click of the driver would show.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { FOCUS_RING, FOCUS_RING_INSET } from '../../runtime/focus';
import { start, type PageConfig, type PageRuntime, type PageWindow } from '../../runtime/runtime';
import { SCREEN_CHECK_MS, TICK_MS } from '../../runtime/screen';
import barFixture from './fixtures/watch-bar.html?raw';
import volumeFixture from './fixtures/watch-volume.html?raw';
import { BAR_RING_MS } from './watch-bar-controller';
import { PANEL_WAIT_MS } from './watch-panel-controller';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };
const VIEW = '[data-uia="watch-video"]';
const PLAYER = '[data-uia="player"]';
const ROOT = '[data-uia="watch-video-volume-content"]';
const BUTTON = '[data-uia^="control-volume-"]';
const OPEN_MS = 1500;
const CLOSE_MS = 1200;
const LEAVE = ['pointerout', 'pointerleave', 'mouseout', 'mouseleave'];
const HOVER = ['pointerover', 'pointerenter', 'mouseover', 'mouseenter', 'pointermove', 'mousemove'];
// The sequence of one step on the slider: the pointer arrives, goes down with the button held, goes up and clicks (D3).
const PRESS = [...HOVER, 'pointerdown', 'mousedown', 'pointerup', 'mouseup', 'click'];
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
// The rail of the stand-in: 150 px high from y = 600 (its bottom is 0 %, its top 100 %).
const RAIL_TOP = 600;
const RAIL_HEIGHT = 150;

const rect = (left: number, top: number, width: number, height = 100) => ({ left, right: left + width, top, bottom: top + height, width, height, x: left, y: top }) as DOMRect;
const everything = () => [...document.querySelectorAll<HTMLElement>('*')];
const ringed = () => everything().filter((element) => element.style.getPropertyValue('box-shadow') !== '');
const ringNames = () => ringed().map((element) => element.getAttribute('data-uia'));
const element = (selector: string) => document.querySelector<HTMLElement>(selector)!;
const shadow = (css: string) => {
  const probe = document.createElement('div');
  probe.style.setProperty('box-shadow', css);
  return probe.style.getPropertyValue('box-shadow');
};
const parse = (html: string) => new DOMParser().parseFromString(html, 'text/html');
const template = parse(volumeFixture).querySelector<HTMLElement>(ROOT)!;
const video = () => element('video') as HTMLVideoElement;

/** Every pointer or mouse event of the driver on a button or the slider, with what the page can tell about it. */
type Seen = { type: string; on: string; trusted: boolean; buttons: number; y: number };
let runtime: PageRuntime;
let next = 0;
let clicks: EventTarget[] = [];
let seen: Seen[] = [];
let playerMoves: Array<{ at: number }> = [];
let sent: Array<{ v: number; type: string; id: unknown; payload: unknown }> = [];
let historyBack: ReturnType<typeof vi.fn<() => void>>;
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

// A click on the volume button toggles the mute at Netflix (W3, measurement 13.1): the stand-in does the same, so a click of the driver would show.
const countClick = (event: Event) => {
  event.preventDefault();
  clicks.push(event.target!);
  seen.push({ type: 'click', on: (event.target as Element).closest?.('[data-uia]')?.getAttribute('data-uia') ?? '?', trusted: event.isTrusted, buttons: (event as MouseEvent).buttons, y: (event as MouseEvent).clientY });
  if ((event.target as Element).closest?.(BUTTON) !== null) video().muted = !video().muted;
};
const RECORDED = [...HOVER, ...LEAVE, 'pointerdown', 'mousedown', 'pointerup', 'mouseup'];
const record = (event: Event) => {
  const target = event.target as Element;
  const mouse = event as MouseEvent;
  if (target.matches?.(PLAYER)) {
    if (event.type === 'pointermove') playerMoves.push({ at: Date.now() });
    return;
  }
  const uia = target.closest?.('[data-uia]')?.getAttribute('data-uia') ?? '?';
  seen.push({ type: event.type, on: uia, trusted: event.isTrusted, buttons: mouse.buttons, y: mouse.clientY });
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

/** The buttons of the bar in a line at y = 900, all in view. */
function layoutBar(): void {
  [...document.querySelectorAll<HTMLElement>('button, [role="button"]')].forEach((button, index) => {
    button.getBoundingClientRect = () => rect(20 + (index % 9) * 200, 900, 150, 40);
    button.scrollIntoView = scrolled;
  });
}

/** Where Netflix leaves the value and the name of the button after a press on the slider (the rail of the stand-in, bottom 0 %). */
function setVolume(value: number): void {
  video().volume = value;
  element(BUTTON).setAttribute('data-uia', value > 0.5 ? 'control-volume-high' : value > 0 ? 'control-volume-low' : 'control-volume-off');
}

/** Netflix draws the panel: the DOM focus goes to it, and a `pointerdown` on the slider is the press that sets the value. */
function showPanel(): HTMLElement {
  const shown = template.cloneNode(true) as HTMLElement;
  element(VIEW).append(shown);
  shown.querySelector<HTMLElement>('[data-uia="scrubber"]')!.getBoundingClientRect = () => rect(1690, RAIL_TOP - 13, 40, RAIL_HEIGHT + 26);
  shown.querySelector<HTMLElement>('[data-uia="scrubber-rail"]')!.getBoundingClientRect = () => rect(1700, RAIL_TOP, 20, RAIL_HEIGHT);
  shown.addEventListener('pointerdown', (event) => {
    const y = (event as MouseEvent).clientY;
    setVolume(Math.min(1, Math.max(0, (RAIL_TOP + RAIL_HEIGHT - y) / RAIL_HEIGHT)));
    video().muted = false;
  });
  shown.focus();
  return shown;
}

/** The stand-in for Netflix: the pointer arriving on the button draws the panel after `OPEN_MS`, and leave events on the button or the root remove it after `CLOSE_MS`. */
function netflixOpens(): void {
  let drawing = false;
  const leave = () => {
    setTimeout(() => document.querySelector(ROOT)?.remove(), CLOSE_MS);
  };
  const button = element(BUTTON);
  button.addEventListener('mouseenter', () => {
    if (drawing || document.querySelector(ROOT) !== null) return;
    drawing = true;
    setTimeout(() => {
      drawing = false;
      showPanel().addEventListener('mouseleave', leave);
    }, OPEN_MS);
  });
  button.addEventListener('mouseleave', leave);
}

/** `watch` playing with the bar fixture, the controls on the screen, the volume at `volume` and the stand-in for the panel. */
async function startWatching(volume = 0.5, standIn = true): Promise<void> {
  document.documentElement.innerHTML = parse(barFixture).documentElement.innerHTML;
  window.history.replaceState(null, '', '/watch/1');
  layoutBar();
  Object.defineProperty(video(), 'paused', { configurable: true, value: false });
  video().volume = volume;
  video().muted = false;
  if (standIn) netflixOpens();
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
  vi.spyOn(video(), 'pause').mockImplementation(() => undefined);
  expect(runtime.deliver(JSON.stringify({ v: 1, type: 'pause', id: `p-${next++}`, payload: null }))).toBe('handled');
};
const trusted = () => sent.filter((message) => message.type === 'trustedKey').map((message) => message.payload);
const tick = async (count = 1) => {
  await vi.advanceTimersByTimeAsync(TICK_MS * count);
};
const advance = (ms: number) => vi.advanceTimersByTimeAsync(ms);
const walkTo = (uia: string) => {
  for (let step = 0; step < ROW.length && ringNames()[0] !== uia; step++) press('right');
  expect(ringNames()).toEqual([uia]);
};
const panel = () => document.querySelector<HTMLElement>(ROOT);

/** The way to the open panel: ↓, → to the volume button, OK, and the time Netflix needs to draw the panel and the tick that rings it. */
async function openVolume(): Promise<void> {
  press('down');
  walkTo('control-volume-high');
  expect(press('ok')).toBe('panel');
  await advance(OPEN_MS + TICK_MS);
  expect(panel()).not.toBeNull();
  clicks = [];
  seen = [];
}

beforeEach(() => {
  vi.useFakeTimers();
  window.innerWidth = 1920;
  window.localStorage.clear();
  window.sessionStorage.clear();
  clicks = [];
  seen = [];
  playerMoves = [];
  sent = [];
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

describe('OK on the volume button (W3, AD-6 "OK na kontrolce", decision 13.2)', () => {
  it('the pointer arrives on the button (six events, in order, no button down, untrusted), no click(), the mute is as it was, `panel`; the second OK while it opens is `none`', async () => {
    await startWatching();
    press('down');
    walkTo('control-volume-high');
    seen = [];

    expect(press('ok')).toBe('panel');

    expect(seenOn('control-volume-high')).toEqual(HOVER);
    expect(seen.every((entry) => !entry.trusted && entry.buttons === 0)).toBe(true);
    expect(clicks).toEqual([]);
    expect(video().muted).toBe(false);
    expect(press('ok')).toBe('none');
    expect(seenOn('control-volume-high')).toEqual(HOVER);
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
    expect(ringNames()).toEqual(['control-volume-high']);
  });

  it('the panel Netflix draws takes an inset ring on the slider; the bar leaves the ring, and the panel (only `div` elements) is not an overlay', async () => {
    await startWatching();
    press('down');
    walkTo('control-volume-high');
    press('ok');
    await advance(OPEN_MS + TICK_MS);

    expect(ringNames()).toEqual(['scrubber']);
    expect(ringed()[0]!.style.getPropertyValue('box-shadow')).toBe(shadow(FOCUS_RING_INSET));
    expect(ringed()[0]!.style.getPropertyValue('box-shadow')).not.toBe(shadow(FOCUS_RING));
    await tick(4);
    expect(panel()).not.toBeNull();
    expect(ringNames()).toEqual(['scrubber']);
    expect(seen.filter((entry) => LEAVE.includes(entry.type))).toEqual([]);
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
    expect(video().volume).toBe(0.5);
    expect(video().muted).toBe(false);
    expect(scrolled).not.toHaveBeenCalled();
  });

  it('a panel that does not come in 2 s: the ring stays on the button, and the next OK opens it again', async () => {
    await startWatching(0.5, false);
    press('down');
    walkTo('control-volume-high');
    expect(press('ok')).toBe('panel');
    expect(press('ok')).toBe('none');
    await advance(PANEL_WAIT_MS + TICK_MS);
    expect(ringNames()).toEqual(['control-volume-high']);
    seen = [];

    expect(press('ok')).toBe('panel');

    expect(seenOn('control-volume-high')).toEqual(HOVER);
    expect(clicks).toEqual([]);
  });
});

describe('↑/↓ on the slider (W3, AD-6 "Suwak", D3)', () => {
  it.each([
    ['up', 0.5, 0.6],
    ['down', 0.5, 0.4],
  ] as const)('%s from %s: one press on the slider at the point of %s on the rail (hover, down with the button held, up, click), `panel`, the ring stays, the value moves one step', async (key, from, to) => {
    await startWatching(from);
    await openVolume();

    expect(press(key)).toBe('panel');

    expect(seenOn('scrubber')).toEqual(PRESS);
    expect(seen.every((entry) => !entry.trusted)).toBe(true);
    expect(seen.filter((entry) => entry.type === 'pointerdown' || entry.type === 'mousedown').every((entry) => entry.buttons === 1)).toBe(true);
    expect(seen.filter((entry) => entry.type !== 'pointerdown' && entry.type !== 'mousedown').every((entry) => entry.buttons === 0)).toBe(true);
    // Hover, down, up and click all at the one point: no move between down and up, so no drag.
    expect(new Set(seen.map((entry) => Math.round(entry.y))).size).toBe(1);
    expect(video().volume).toBeCloseTo(to, 2);
    expect(video().muted).toBe(false);
    expect(ringNames()).toEqual(['scrubber']);
    expect(trusted()).toEqual([]);
    // The page did not get a click on the button of the bar, so the mute is untouched.
    expect(clicks.filter((target) => (target as Element).closest(BUTTON) !== null)).toEqual([]);
  });

  it('the next step counts from the value now, not from a copy: after ↑ ↑ ↓ the value is one step above the start, and the muted player is unmuted by the press, not by the key', async () => {
    await startWatching(0.5);
    await openVolume();

    press('up');
    press('up');
    press('down');

    expect(video().volume).toBeCloseTo(0.6, 2);
    video().muted = true;
    video().volume = 0.3;
    expect(press('up')).toBe('panel');
    expect(video().volume).toBeCloseTo(0.4, 2);
    expect(video().muted).toBe(false);
  });

  it('the rail is the slider when the rail is not there: the step still presses at the point of the value on the slider', async () => {
    await startWatching(0.5);
    await openVolume();
    panel()!.querySelector('[data-uia="scrubber-rail"]')!.remove();

    expect(press('up')).toBe('panel');

    expect(seenOn('scrubber')).toEqual(PRESS);
  });

  it.each([
    ['up', 1, 'none'],
    ['down', 0, 'none'],
    ['up', 0.96, 'panel'],
    ['down', 0.04, 'panel'],
  ] as const)('the limit: %s at %s is `%s`', async (key, from, result) => {
    await startWatching(from);
    await openVolume();

    expect(press(key)).toBe(result);

    if (result === 'none') {
      expect(seen).toEqual([]);
      expect(video().volume).toBe(from);
    } else {
      expect(seenOn('scrubber')).toEqual(PRESS);
      expect(video().volume).toBeCloseTo(key === 'up' ? 1 : 0, 2);
    }
    expect(ringNames()).toEqual(['scrubber']);
  });

  it('`repeat` steps like a press (a held ↑ goes up by ten per cent each time, up to the limit)', async () => {
    await startWatching(0.5);
    await openVolume();

    expect(press('up', true)).toBe('panel');
    expect(press('up', true)).toBe('panel');
    expect(press('up', true)).toBe('panel');

    expect(video().volume).toBeCloseTo(0.8, 2);
    expect(seen.filter((entry) => entry.type === 'click')).toHaveLength(3);
    expect(trusted()).toEqual([]);
  });

  it('←, → and OK on the slider: `none`, no event, the value and the mute as they were', async () => {
    await startWatching(0.5);
    await openVolume();

    for (const key of ['left', 'right', 'ok']) expect(press(key)).toBe('none');

    expect(seen).toEqual([]);
    expect(clicks).toEqual([]);
    expect(video().volume).toBe(0.5);
    expect(video().muted).toBe(false);
    expect(ringNames()).toEqual(['scrubber']);
    expect(trusted()).toEqual([]);
  });

  it('no `video` in the player: `none`, no event', async () => {
    await startWatching(0.5);
    await openVolume();
    video().remove();

    expect(press('up')).toBe('none');

    expect(seen).toEqual([]);
  });

  it('the ring that left the slider (a redraw of the panel) comes back to it, and the key goes on from there', async () => {
    await startWatching(0.5);
    await openVolume();
    const old = panel()!;
    old.remove();
    element(VIEW).append(template.cloneNode(true) as HTMLElement);
    panel()!.querySelector<HTMLElement>('[data-uia="scrubber"]')!.getBoundingClientRect = () => rect(1690, RAIL_TOP - 13, 40, RAIL_HEIGHT + 26);
    panel()!.querySelector<HTMLElement>('[data-uia="scrubber-rail"]')!.getBoundingClientRect = () => rect(1700, RAIL_TOP, 20, RAIL_HEIGHT);

    press('right');

    expect(ringNames()).toEqual(['scrubber']);
    expect(press('up')).toBe('panel');
    expect(seenOn('scrubber')).toEqual(PRESS);
  });
});

describe('closing the volume panel (W5–W8, W11)', () => {
  it('W5: Back closes the panel with leave events on its root and its button, puts the ring on the button, `handled`, no history.back, nothing changed in the player', async () => {
    await startWatching(0.5);
    await openVolume();
    press('up');
    seen = [];
    clicks = [];
    const after = video().volume;

    expect(back()).toBe(true);

    expect(seenOn('watch-video-volume-content')).toEqual(LEAVE);
    expect(seenOn('control-volume-high')).toEqual(LEAVE);
    expect(seen.every((entry) => !entry.trusted)).toBe(true);
    expect(ringNames()).toEqual(['control-volume-high']);
    expect(historyBack).not.toHaveBeenCalled();
    await advance(CLOSE_MS + TICK_MS);
    expect(panel()).toBeNull();
    expect(ringNames()).toEqual(['control-volume-high']);
    expect(video().volume).toBe(after);
    expect(video().muted).toBe(false);
    expect(trusted()).toEqual([]);
    expect(clicks).toEqual([]);
  });

  it('W5: Back after the value fell under 50 % (the button is `-low` now) still puts the ring on the volume button', async () => {
    await startWatching(0.6);
    await openVolume();
    press('down');
    press('down');
    expect(element(BUTTON).getAttribute('data-uia')).toBe('control-volume-low');

    expect(back()).toBe(true);

    expect(ringNames()).toEqual(['control-volume-low']);
    await advance(CLOSE_MS + TICK_MS);
    expect(ringNames()).toEqual(['control-volume-low']);
    expect(historyBack).not.toHaveBeenCalled();
  });

  it('W11: with the panel open the bar is held: a move on the player at least every second for 10 s, the panel and the ring stay', async () => {
    await startWatching(0.5);
    await openVolume();
    playerMoves = [];

    await advance(10_000);

    expect(playerMoves.length).toBeGreaterThanOrEqual(10);
    for (let index = 1; index < playerMoves.length; index++) expect(playerMoves[index]!.at - playerMoves[index - 1]!.at).toBeLessThanOrEqual(1000);
    expect(ringNames()).toEqual(['scrubber']);
    expect(panel()).not.toBeNull();
  });

  it('W7: Netflix closes the panel by itself: the ring goes to the volume button and the count starts again', async () => {
    await startWatching(0.5);
    await openVolume();

    panel()!.remove();
    await tick();

    expect(ringNames()).toEqual(['control-volume-high']);
    expect(seen.filter((entry) => LEAVE.includes(entry.type))).toEqual([]);
    await advance(BAR_RING_MS - TICK_MS * 3);
    expect(ringNames()).toEqual(['control-volume-high']);
    await advance(TICK_MS * 4);
    expect(ringNames()).toEqual([]);
  });

  it('W6: an overlay that shows closes the panel and takes the ring', async () => {
    await startWatching(0.5);
    await openVolume();
    const dialog = document.createElement('div');
    dialog.setAttribute('role', 'dialog');
    dialog.innerHTML = '<button data-uia="interrupt-autoplay-continue" type="button">Akcja 1</button>';
    const main = dialog.querySelector('button')!;
    main.getBoundingClientRect = () => rect(700, 500, 200, 60);
    element(PLAYER).append(dialog);

    await tick(2);

    expect(seenOn('control-volume-high')).toEqual(LEAVE);
    expect(ringed()).toEqual([main]);
    await advance(CLOSE_MS + TICK_MS * 2);
    expect(panel()).toBeNull();
    expect(ringed()).toEqual([main]);
  });

  it('W8: leaving the app closes the panel with leave events and drops the ring', async () => {
    await startWatching(0.5);
    await openVolume();

    pause();

    expect(seenOn('control-volume-high')).toEqual(LEAVE);
    expect(ringNames()).toEqual([]);
    await advance(CLOSE_MS + TICK_MS);
    expect(panel()).toBeNull();
    expect(ringNames()).toEqual([]);
  });
});

describe('outside the bar and the panel (W2)', () => {
  it('↑ does nothing and sends no key, ↓ shows the bar, and the volume is untouched', async () => {
    await startWatching(0.5);

    expect(press('up')).toBe('none');
    expect(press('up', true)).toBe('none');
    expect(press('down')).toBe('ring');

    expect(video().volume).toBe(0.5);
    expect(video().muted).toBe(false);
    expect(trusted()).toEqual([]);
    expect(seen.filter((entry) => entry.on === 'scrubber')).toEqual([]);
  });

  it('with the ring on the row ↑ and ↓ do not change the volume either, and the volume button is on the row for a ring only', async () => {
    await startWatching(0.5);
    press('down');
    walkTo('control-volume-high');

    press('down');
    press('up', true);

    expect(video().volume).toBe(0.5);
    expect(seen.filter((entry) => entry.on === 'scrubber')).toEqual([]);
    expect(trusted()).toEqual([]);
  });
});
