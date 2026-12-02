// @vitest-environment jsdom
// Ticket 13.8: the timeline of the control bar of the Netflix player on `watch` (EXPERIENCE W1, W2, W5, W7, W9–W11; AD-6 "Oś czasu", AD-1, AD-7), through
// the whole runtime on the cleaned dump `watch-bar.html`: real `deliver`, tick, driver and envelope from the binding, and a fake clock. ↑ from the row puts
// the ring on the timeline, ↓ brings it back, and ←/→ and OK there are the trusted player keys, the same ones as when watching. The page must see no pointer
// event on the timeline: listeners on it count them.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { FOCUS_RING, FOCUS_RING_INSET } from '../../runtime/focus';
import { start, type PageConfig, type PageRuntime, type PageWindow } from '../../runtime/runtime';
import { SCREEN_CHECK_MS, TICK_MS } from '../../runtime/screen';
import barFixture from './fixtures/watch-bar.html?raw';
import { BAR_RING_MS } from './watch-bar-controller';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };
const PLAYER = '[data-uia="player"]';
const TIMELINE = '[data-uia="timeline"]';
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
// The keys the driver may send (AD-1).
const ALLOWED = ['Space', 'ArrowLeft', 'ArrowRight'];
const ON_TIMELINE = ['pointerover', 'pointerenter', 'pointermove', 'pointerdown', 'pointerup', 'pointerout', 'pointerleave', 'mouseover', 'mouseenter', 'mousemove', 'mousedown', 'mouseup', 'mouseout', 'mouseleave', 'click'];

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
const video = () => element('video') as HTMLVideoElement;

let runtime: PageRuntime;
let next = 0;
let clicks: EventTarget[] = [];
let onTimeline: string[] = [];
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

const countClick = (event: Event) => {
  event.preventDefault();
  clicks.push(event.target!);
};
// Everything that reaches the timeline or something inside it, in capture on the document, so a stopped event is counted too.
const record = (event: Event) => {
  const target = event.target as Element;
  if (target.matches?.(PLAYER) && event.type === 'pointermove') playerMoves.push({ at: Date.now() });
  if (target.closest?.(TIMELINE) !== null && target.closest?.(TIMELINE) !== undefined) onTimeline.push(event.type);
};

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

/** The buttons of the bar in a line at y = 900, and the timeline above them, all in view. */
function layoutBar(): void {
  [...document.querySelectorAll<HTMLElement>('button, [role="button"]')].forEach((button, index) => {
    button.getBoundingClientRect = () => rect(20 + (index % 9) * 200, 900, 150, 40);
    button.scrollIntoView = scrolled;
  });
  layoutTimeline(element(TIMELINE));
}
function layoutTimeline(timeline: HTMLElement): void {
  timeline.getBoundingClientRect = () => rect(100, 850, 1700, 20);
  timeline.scrollIntoView = scrolled;
}

/** `watch` with the bar fixture, the controls on the screen and the video playing (or stopped). */
async function startWatching(paused = false): Promise<void> {
  document.documentElement.innerHTML = parse(barFixture).documentElement.innerHTML;
  window.history.replaceState(null, '', '/watch/1');
  layoutBar();
  Object.defineProperty(video(), 'paused', { configurable: true, value: paused });
  vi.resetModules();
  const { netflixDriver } = await import('./driver');
  (window as unknown as Record<string, unknown>).__msBridge = (json: string) => sent.push(JSON.parse(json) as (typeof sent)[number]);
  runtime = start(config, testWindow(), { netflix: netflixDriver })!;
  await vi.advanceTimersByTimeAsync(SCREEN_CHECK_MS + 1);
  expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'watch', root: false } });
}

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
const trusted = () => sent.filter((message) => message.type === 'trustedKey').map((message) => (message.payload as { key: string }).key);
const tick = async (count = 1) => {
  await vi.advanceTimersByTimeAsync(TICK_MS * count);
};
const advance = (ms: number) => vi.advanceTimersByTimeAsync(ms);
const walkTo = (uia: string) => {
  for (let step = 0; step < ROW.length && ringNames()[0] !== uia; step++) press('right');
  expect(ringNames()).toEqual([uia]);
};
/** ↓ shows the bar, → walks to `uia` (the play/pause button when none is given), ↑ takes the ring up to the timeline. */
const toTimeline = (uia = 'control-play-pause-play') => {
  press('down');
  walkTo(uia);
  expect(press('up')).toBe('ring');
  expect(ringNames()).toEqual(['timeline']);
  onTimeline = [];
};

beforeEach(() => {
  vi.useFakeTimers();
  window.innerWidth = 1920;
  window.localStorage.clear();
  window.sessionStorage.clear();
  clicks = [];
  onTimeline = [];
  playerMoves = [];
  sent = [];
  historyBack = vi.fn<() => void>();
  scrolled.mockClear();
  (Element.prototype as { scrollIntoView?: unknown }).scrollIntoView = scrolled;
  document.addEventListener('click', countClick);
  for (const type of ON_TIMELINE) document.addEventListener(type, record, true);
  for (const target of [window, document] as unknown as Listening[]) spies.push({ target, spy: vi.spyOn(target, 'addEventListener') as never });
});

afterEach(() => {
  for (const { target, spy } of spies.splice(0)) {
    for (const call of spy.mock.calls) (target.removeEventListener as (...args: unknown[]) => void)(...call);
  }
  document.removeEventListener('click', countClick);
  for (const type of ON_TIMELINE) document.removeEventListener(type, record, true);
  delete (Element.prototype as { scrollIntoView?: unknown }).scrollIntoView;
  for (const observer of observers.splice(0)) observer.disconnect();
  vi.useRealTimers();
  vi.restoreAllMocks();
});

describe('↑ and ↓ between the row and the timeline (W1, D1)', () => {
  it('↑ from a button of the row: the outer ring on the whole timeline (not inset), `ring`, no scroll, no key, no event on the timeline', async () => {
    await startWatching();
    press('down');
    expect(ringNames()).toEqual(['control-play-pause-play']);

    expect(press('up')).toBe('ring');

    expect(ringNames()).toEqual(['timeline']);
    expect(ringed()[0]!.style.getPropertyValue('box-shadow')).toBe(shadow(FOCUS_RING));
    expect(ringed()[0]!.style.getPropertyValue('box-shadow')).not.toBe(shadow(FOCUS_RING_INSET));
    expect(scrolled).not.toHaveBeenCalled();
    expect(trusted()).toEqual([]);
    expect(clicks).toEqual([]);
    expect(onTimeline).toEqual([]);
  });

  it('↓ in the row and ↑ on the timeline do nothing (`none`, the ring stays), and a key starts the count for hiding again', async () => {
    await startWatching();
    press('down');
    expect(press('down')).toBe('none');
    expect(ringNames()).toEqual(['control-play-pause-play']);
    expect(press('up')).toBe('ring');
    await advance(3000);
    const before = playerMoves.length;

    expect(press('up')).toBe('none');

    expect(ringNames()).toEqual(['timeline']);
    expect(playerMoves.length).toBe(before + 1);
    // The count started again at that key: 5.5 s later the ring is still there, 6 s later it is gone.
    await advance(BAR_RING_MS - 500);
    expect(ringNames()).toEqual(['timeline']);
    await advance(500 + TICK_MS);
    expect(ringed()).toEqual([]);
    expect(trusted()).toEqual([]);
  });

  it('↓ from the timeline: the ring goes back to the button it left, wherever that was', async () => {
    await startWatching();
    toTimeline('control-speed');

    expect(press('down')).toBe('ring');

    expect(ringNames()).toEqual(['control-speed']);
    expect(ringed()[0]!.style.getPropertyValue('box-shadow')).toBe(shadow(FOCUS_RING));
    expect(trusted()).toEqual([]);
    expect(onTimeline).toEqual([]);
  });

  it('↓ from the timeline when the button left the bar: play/pause; and without play/pause the first button of the row; with an empty row `none`', async () => {
    await startWatching();
    toTimeline('control-speed');
    element('[data-uia="control-speed"]').style.visibility = 'hidden';

    expect(press('down')).toBe('ring');
    expect(ringNames()).toEqual(['control-play-pause-play']);

    press('up');
    element('[data-uia="control-speed"]').style.visibility = 'hidden';
    element('[data-uia="control-play-pause-play"]').style.visibility = 'hidden';
    expect(press('down')).toBe('ring');
    // The first button of the row is now −10 s (W10 gives the seek buttons a ring).
    expect(ringNames()).toEqual(['control-back10']);

    press('up');
    for (const uia of ROW) element(`[data-uia="${uia}"]`).style.visibility = 'hidden';
    expect(press('down')).toBe('none');
    expect(ringNames()).toEqual(['timeline']);
  });

  it('↑ with the timeline not shown (Netflix keeps it hidden): `none`, the ring stays on the button', async () => {
    await startWatching();
    press('down');
    walkTo('control-next');
    element(TIMELINE).style.visibility = 'hidden';

    expect(press('up')).toBe('none');

    expect(ringNames()).toEqual(['control-next']);
  });

  it('↑ and ↓ with `repeat`: `none`, the ring does not move between the levels', async () => {
    await startWatching();
    press('down');

    expect(press('up', true)).toBe('none');
    expect(ringNames()).toEqual(['control-play-pause-play']);
    press('up');
    expect(press('down', true)).toBe('none');
    expect(ringNames()).toEqual(['timeline']);
    expect(trusted()).toEqual([]);
  });

  it('↓ after a trip to the timeline and back: the ring is on the row again, and ←/→ walk it from there', async () => {
    await startWatching();
    toTimeline('control-next');
    press('down');

    expect(press('right')).toBe('ring');

    expect(ringNames()).toEqual(['control-episodes']);
  });
});

describe('←/→ and OK on the timeline (W11, AD-6 "Oś czasu", AD-1)', () => {
  it.each([
    ['left', 'ArrowLeft'],
    ['right', 'ArrowRight'],
  ])('%s: one trusted %s, `player`, the ring stays on the timeline, no event of the pointer on it', async (key, trustedKey) => {
    await startWatching();
    toTimeline();

    expect(press(key)).toBe('player');

    expect(trusted()).toEqual([trustedKey]);
    expect(ringNames()).toEqual(['timeline']);
    expect(onTimeline).toEqual([]);
    expect(clicks).toEqual([]);
    expect(historyBack).not.toHaveBeenCalled();
  });

  it('`repeat`: three actions with `repeat: true` every 500 ms are three keys, no acceleration, each `player`; the ring is there 5 s after the last one', async () => {
    await startWatching();
    toTimeline();

    for (let count = 0; count < 3; count++) {
      expect(press('right', true)).toBe('player');
      await advance(500);
    }

    expect(trusted()).toEqual(['ArrowRight', 'ArrowRight', 'ArrowRight']);
    await advance(4500 - TICK_MS);
    expect(ringNames()).toEqual(['timeline']);
    expect(onTimeline).toEqual([]);
    await advance(2000);
    expect(ringed()).toEqual([]);
  });

  it('a repeat starts the count for hiding again and sends no move of its own; a press sends one', async () => {
    await startWatching();
    toTimeline();
    await advance(1000);
    const before = playerMoves.length;

    press('right', true);
    expect(playerMoves.length).toBe(before);
    press('left');
    expect(playerMoves.length).toBe(before + 1);
  });

  it('OK on a stopped video: `video.play()` and no key; `player`; the ring stays', async () => {
    await startWatching(true);
    const play = vi.spyOn(video(), 'play').mockImplementation(() => Promise.resolve());
    toTimeline();

    expect(press('ok')).toBe('player');

    expect(play).toHaveBeenCalledTimes(1);
    expect(trusted()).toEqual([]);
    expect(ringNames()).toEqual(['timeline']);
    expect(clicks).toEqual([]);
    expect(onTimeline).toEqual([]);
  });

  it('OK on a stopped video that refuses `play()`: the Space key, as when watching', async () => {
    await startWatching(true);
    vi.spyOn(video(), 'play').mockImplementation(() => Promise.reject(new DOMException('no gesture', 'NotAllowedError')));
    toTimeline();

    expect(press('ok')).toBe('player');
    await advance(1);

    expect(trusted()).toEqual(['Space']);
  });

  it('OK on a playing video: the Space key, `player`', async () => {
    await startWatching(false);
    toTimeline();

    expect(press('ok')).toBe('player');

    expect(trusted()).toEqual(['Space']);
    expect(ringNames()).toEqual(['timeline']);
  });

  it('the keys of the timeline are the keys of watching: the same three, and no other key goes out in a walk over the whole bar', async () => {
    await startWatching();
    press('down');
    for (const key of ['right', 'right', 'up', 'left', 'right', 'ok', 'down', 'left', 'up', 'up', 'down', 'down']) press(key);
    press('left', true);

    expect(trusted().every((key) => ALLOWED.includes(key))).toBe(true);
    expect(trusted().length).toBeGreaterThan(0);
  });
});

describe('Back, redraw and the rest of the chain on the timeline (W5, W6, W7, W2)', () => {
  it('Back on the timeline hides the bar and the ring, `handled`, no history.back, no key', async () => {
    await startWatching();
    toTimeline();

    expect(back()).toBe(true);

    expect(ringed()).toEqual([]);
    expect(historyBack).not.toHaveBeenCalled();
    expect(trusted()).toEqual([]);
    expect(onTimeline).toEqual([]);
    await advance(10_000);
    expect(playerMoves.filter((move) => move.at > Date.now() - 3000)).toEqual([]);
    expect(back()).toBe(true);
    expect(historyBack).toHaveBeenCalledTimes(1);
  });

  it('W7: the timeline redrawn (a new element in the DOM) gets the ring in the same tick; without a timeline the ring goes', async () => {
    await startWatching();
    toTimeline();
    const old = element(TIMELINE);
    const fresh = old.cloneNode(true) as HTMLElement;
    old.replaceWith(fresh);
    layoutTimeline(fresh);

    await tick();

    expect(ringed()).toEqual([fresh]);
    expect(press('right')).toBe('player');

    fresh.remove();
    await tick();

    expect(ringed()).toEqual([]);
    expect(press('right')).toBe('player');
  });

  it('W6: an overlay that shows takes the ring from the timeline; the keys are the overlay\'s', async () => {
    await startWatching();
    toTimeline();
    const dialog = document.createElement('div');
    dialog.setAttribute('role', 'dialog');
    dialog.innerHTML = '<button data-uia="interrupt-autoplay-continue" type="button">Akcja 1</button>';
    const main = dialog.querySelector('button')!;
    main.getBoundingClientRect = () => rect(700, 500, 200, 60);
    element(PLAYER).append(dialog);

    await tick(2);

    expect(ringed()).toEqual([main]);
    // The only button of the overlay has no neighbour: the key is the overlay's and stays `none`, with no trusted key.
    expect(press('right')).toBe('none');
    expect(trusted()).toEqual([]);
  });

  it('W2: outside the bar ↑ does nothing and sends no key; ↓ shows the bar with the ring on play/pause, not on the timeline', async () => {
    await startWatching();

    expect(press('up')).toBe('none');
    expect(trusted()).toEqual([]);
    expect(press('down')).toBe('ring');
    expect(ringNames()).toEqual(['control-play-pause-play']);
  });

  it('W10: the timeline is not a stop of ←/→ in the row', async () => {
    await startWatching();
    press('down');
    for (let step = 0; step < ROW.length + 2; step++) press('left');
    expect(ringNames()).toEqual(['control-play-pause-play']);
    for (let step = 0; step < ROW.length + 2; step++) press('right');
    expect(ringNames()).toEqual(['control-speed']);
  });
});
