// @vitest-environment jsdom
// Ticket 13.6: the control bar of the Netflix player on `watch` (EXPERIENCE W1, W5, W6, W7, W10, W11; AD-6 "Pasek kontrolek na `watch`", AD-7), through
// the whole runtime on the cleaned dumps `watch-bar.html`, `watch.html`, `watch-skip-intro.html` and `watch-next-episode.html`: real `deliver`,
// tick, driver and envelope from the binding, and a fake clock for the 750 ms, 2.5 s, 5 s and 6 s of the rules. jsdom has no Netflix, so small
// stand-ins do what the measurement saw: a move over the player brings the controls back after 1 s and they go 2.5 s after the last move.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { FOCUS_RING, FOCUS_RING_INSET } from '../../runtime/focus';
import { start, type PageConfig, type PageRuntime, type PageWindow } from '../../runtime/runtime';
import { SCREEN_CHECK_MS, TICK_MS } from '../../runtime/screen';
import barFixture from './fixtures/watch-bar.html?raw';
import nextFixture from './fixtures/watch-next-episode.html?raw';
import skipFixture from './fixtures/watch-skip-intro.html?raw';
import watchFixture from './fixtures/watch.html?raw';
import { BAR_HOLD_MS, BAR_NUDGE_MS, BAR_RING_MS } from './watch-bar-controller';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };
const VIEW = '[data-uia="watch-video"]';
const PLAYER = '[data-uia="player"]';
const PLAY_PAUSE = '[data-uia^="control-play-pause-"]';
const AUDIO = '[data-uia="control-audio-subtitle"]';
const NEXT = '[data-uia="control-next"]';
const PANEL = '[data-uia="selector-audio-subtitle"]';
const SKIP = '[data-uia="player-skip-intro"]';
const CONTINUE = '[data-uia="interrupt-autoplay-continue"]';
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
const BACK10 = '[data-uia="control-back10"]';
const FORWARD10 = '[data-uia="control-forward10"]';
// The controls that never have a ring (W10): the player never walks to them.
const NO_RING = ['control-nav-back', 'control-flag', 'control-fullscreen-enter'];
// What Netflix draws after a click on the button (measured 1.5 s) and removes after leave events (1.2 s); the controls come back 1 s after a move and go 2.5 s after the last one.
const OPEN_MS = 1500;
const CLOSE_MS = 1200;
const WAKE_MS = 1000;
const NETFLIX_HIDES_MS = 2500;
const LEAVE = ['pointerout', 'pointerleave', 'mouseout', 'mouseleave'];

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

type Move = { type: string; at: number; x: number; y: number; trusted: boolean; buttons: number };
let runtime: PageRuntime;
let next = 0;
let clicks: EventTarget[] = [];
let moves: Move[] = [];
let leaves: string[] = [];
let sent: Array<{ v: number; type: string; id: unknown; payload: unknown }> = [];
let historyBack: ReturnType<typeof vi.fn<() => void>>;
let historyLength = 2;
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
const recordMove = (event: Event) => {
  const mouse = event as MouseEvent;
  if (!(event.target as Element).matches?.(PLAYER)) return;
  moves.push({ type: event.type, at: Date.now(), x: mouse.clientX, y: mouse.clientY, trusted: event.isTrusted, buttons: mouse.buttons });
};
const recordLeave = (event: Event) => {
  if ((event.target as Element).closest?.(PANEL)) leaves.push(event.type);
};
/** The count of moves: each one is a `pointermove` and a `mousemove` on the player. */
const nudges = () => moves.filter((move) => move.type === 'pointermove');

function testWindow(): PageWindow {
  const history = {
    get length() {
      return historyLength;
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

/** The buttons in a line at y = 900, all in view (the same layout as the panel tests). */
function layout(): void {
  [...document.querySelectorAll<HTMLElement>('button, [role="button"]')].forEach((button, index) => {
    button.getBoundingClientRect = () => rect(20 + (index % 9) * 200, 900, 150, 40);
    button.scrollIntoView = scrolled;
  });
}

function setPaused(target: HTMLVideoElement, paused: boolean): void {
  Object.defineProperty(target, 'paused', { configurable: true, value: paused });
}

async function startOn(html: string, path = '/watch/1', arrange: () => void = () => {}): Promise<void> {
  document.documentElement.innerHTML = new DOMParser().parseFromString(html, 'text/html').documentElement.innerHTML;
  window.history.replaceState(null, '', path);
  layout();
  arrange();
  for (const video of document.querySelectorAll('video')) setPaused(video, false);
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
/** → along the row until the ring stands on `uia`, at most as many times as the row is long (a mutated driver must fail, not loop). */
const walkTo = (uia: string) => {
  for (let step = 0; step < ROW.length && ringNames()[0] !== uia; step++) press('right');
};
const trusted = () => sent.filter((message) => message.type === 'trustedKey').map((message) => message.payload);
const tick = async (count = 1) => {
  await vi.advanceTimersByTimeAsync(TICK_MS * count);
};

/** Netflix's idle state: no `control-*` and no timeline in the DOM. The returned function brings the controls back as they were. */
function hideControls(): () => void {
  const controls = element('[data-uia="controls-standard"]');
  const nav = element('[data-uia="control-nav-back"]');
  const flag = element('[data-uia="control-flag"]');
  controls.remove();
  nav.remove();
  flag.remove();
  return () => {
    element(PLAYER).append(nav, flag, controls);
  };
}

/** Netflix as measured: a move over the player brings the controls back after 1 s, and 2.5 s after the last move they go again. */
function netflixShowsOnMove(): void {
  const comeBack = hideControls();
  let hideTimer: ReturnType<typeof setTimeout> | undefined;
  let shown = false;
  let goneAgain: () => void = () => {};
  element(PLAYER).addEventListener('mousemove', () => {
    if (!shown) {
      shown = true;
      setTimeout(() => {
        comeBack();
        goneAgain = hideControls;
      }, WAKE_MS);
    }
    clearTimeout(hideTimer);
    hideTimer = setTimeout(() => {
      if (document.querySelector(PLAY_PAUSE) !== null) goneAgain();
      shown = false;
    }, NETFLIX_HIDES_MS);
  });
}

/** Netflix draws the panel after the click and removes it after the leave events (the stand-in of the panel tests, in short). */
function netflixDrawsPanel(after = OPEN_MS): void {
  element(AUDIO).addEventListener('click', () => {
    if (document.querySelector(PANEL) !== null) return;
    setTimeout(() => {
      const panel = document.createElement('div');
      panel.setAttribute('data-uia', 'selector-audio-subtitle');
      panel.tabIndex = 0;
      panel.innerHTML = '<ul><li data-uia="subtitle-item-selected-1" tabindex="0"></li><li data-uia="subtitle-item-2" tabindex="0"></li></ul>';
      panel.querySelector('ul')!.getBoundingClientRect = () => rect(100, 200, 400, 300);
      panel.querySelectorAll<HTMLElement>('li').forEach((li, index) => {
        li.getBoundingClientRect = () => rect(100, 200 + index * 62, 400, 62);
      });
      panel.addEventListener('mouseleave', () => setTimeout(() => panel.remove(), CLOSE_MS));
      element(VIEW).append(panel);
      panel.focus();
    }, after);
  });
}

function skipButton(): HTMLButtonElement {
  const skip = document.createElement('button');
  skip.setAttribute('data-uia', 'player-skip-intro');
  skip.getBoundingClientRect = () => rect(1500, 700, 150, 40);
  skip.scrollIntoView = scrolled;
  return skip;
}

function overlay(): HTMLElement {
  const dialog = document.createElement('div');
  dialog.setAttribute('role', 'dialog');
  dialog.innerHTML = '<button data-uia="interrupt-autoplay-continue" type="button">Akcja 1</button><button type="button">Akcja 2</button>';
  [...dialog.querySelectorAll<HTMLElement>('button')].forEach((button, index) => {
    button.getBoundingClientRect = () => rect(700 + index * 300, 500, 200, 60);
    button.scrollIntoView = scrolled;
  });
  element(PLAYER).append(dialog);
  return dialog;
}

beforeEach(() => {
  vi.useFakeTimers();
  window.innerWidth = 1920;
  window.localStorage.clear();
  window.sessionStorage.clear();
  clicks = [];
  moves = [];
  leaves = [];
  sent = [];
  historyLength = 2;
  historyBack = vi.fn<() => void>();
  scrolled.mockClear();
  document.addEventListener('click', countClick);
  for (const type of ['pointermove', 'mousemove']) document.addEventListener(type, recordMove, true);
  for (const type of LEAVE) document.addEventListener(type, recordLeave, true);
  for (const target of [window, document] as unknown as Listening[]) spies.push({ target, spy: vi.spyOn(target, 'addEventListener') as never });
});

afterEach(() => {
  for (const { target, spy } of spies.splice(0)) {
    for (const call of spy.mock.calls) (target.removeEventListener as (...args: unknown[]) => void)(...call);
  }
  document.removeEventListener('click', countClick);
  for (const type of ['pointermove', 'mousemove']) document.removeEventListener(type, recordMove, true);
  for (const type of LEAVE) document.removeEventListener(type, recordLeave, true);
  for (const observer of observers.splice(0)) observer.disconnect();
  vi.useRealTimers();
  vi.restoreAllMocks();
});

describe('W1: ↓ shows the bar with the ring on play/pause', () => {
  it('the bar Netflix shows: untrusted move on the player, the ring on play/pause (outset), `ring`, no trusted key, no click, no panel', async () => {
    await startOn(barFixture);

    expect(press('down')).toBe('ring');

    expect(moves.map((move) => [move.type, move.trusted, move.buttons])).toEqual([
      ['pointermove', false, 0],
      ['mousemove', false, 0],
    ]);
    expect(ringed()).toEqual([element(PLAY_PAUSE)]);
    expect(element(PLAY_PAUSE).style.getPropertyValue('box-shadow')).toBe(shadow(FOCUS_RING));
    expect(trusted()).toEqual([]);
    expect(clicks).toEqual([]);
    expect(document.querySelector(PANEL)).toBeNull();
    expect(scrolled).not.toHaveBeenCalled();
  });

  it('hidden bar: the move goes at once with `ring`, and the first tick that finds the play/pause button rings it', async () => {
    await startOn(barFixture);
    const comeBack = hideControls();

    expect(press('down')).toBe('ring');
    expect(nudges()).toHaveLength(1);
    expect(ringed()).toEqual([]);

    await vi.advanceTimersByTimeAsync(WAKE_MS);
    comeBack();
    await tick();

    expect(ringNames()).toEqual(['control-play-pause-play']);
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
  });

  it('hidden bar that does not come back within 2.5 s: no ring, and the controls shown later are not rung', async () => {
    await startOn(barFixture);
    const comeBack = hideControls();

    expect(press('down')).toBe('ring');
    await vi.advanceTimersByTimeAsync(BAR_HOLD_MS + TICK_MS * 2);
    comeBack();
    await tick(2);

    expect(ringed()).toEqual([]);
    expect(clicks).toEqual([]);
  });

  it('a prompt on the screen: ↓ moves the ring from the skip button to play/pause and does not click the button', async () => {
    await startOn(skipFixture);
    await tick();
    expect(ringNames()).toEqual(['player-skip-intro']);

    expect(press('down')).toBe('ring');

    expect(ringNames()).toEqual(['control-play-pause-pause']);
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
  });

  it('a playing and a stopped video alike: nothing is paused or played', async () => {
    await startOn(barFixture);
    const video = document.querySelector('video')!;
    const pause = vi.spyOn(video, 'pause');
    const play = vi.spyOn(video, 'play');
    setPaused(video, true);

    expect(press('down')).toBe('ring');

    expect(pause).not.toHaveBeenCalled();
    expect(play).not.toHaveBeenCalled();
  });
});

describe('W10: ←/→ walk the row of buttons with a ring', () => {
  it('→ goes to the next button of the row, the seek buttons included, without the buttons without a ring, and stops at the end; ← goes back', async () => {
    await startOn(barFixture);
    press('down');
    const visited = [ringNames()[0]];

    for (let step = 0; step < ROW.length - 1; step++) {
      expect(press('right')).toBe('ring');
      visited.push(ringNames()[0]);
    }
    expect(visited).toEqual(ROW);
    expect(press('right')).toBe('none');
    expect(ringNames()).toEqual(['control-speed']);

    expect(press('left')).toBe('ring');
    expect(ringNames()).toEqual(['control-audio-subtitle']);
    expect(trusted()).toEqual([]);
    expect(clicks).toEqual([]);
    expect(scrolled).not.toHaveBeenCalled();
  });

  it('← at the start of the row stays: `none`', async () => {
    await startOn(barFixture);
    press('down');

    expect(press('left')).toBe('none');

    expect(ringNames()).toEqual(['control-play-pause-play']);
    expect(trusted()).toEqual([]);
  });

  it('a button that is not shown is not walked to (a title without the episodes button)', async () => {
    await startOn(barFixture);
    element('[data-uia="control-episodes"]').remove();
    press('down');
    walkTo('control-next');

    expect(press('right')).toBe('ring');
    expect(ringNames()).toEqual(['control-audio-subtitle']);
  });

  it('`repeat` in the row does nothing: the ring stands, `none`, and the count for hiding starts again', async () => {
    await startOn(barFixture);
    press('down');
    walkTo('control-volume-high');
    const before = nudges().length;

    expect(press('right', true)).toBe('none');
    expect(press('left', true)).toBe('none');

    expect(ringNames()).toEqual(['control-volume-high']);
    // A repeat sends no move of its own (the tick holds the bar), so a held arrow does not flood the page.
    expect(nudges().length).toBe(before);
    expect(trusted()).toEqual([]);

    // The count started again at the last repeat: 5.5 s later the ring is still there, 6 s later it is gone.
    await vi.advanceTimersByTimeAsync(BAR_RING_MS - 500);
    expect(ringNames()).toEqual(['control-volume-high']);
    await vi.advanceTimersByTimeAsync(500 + TICK_MS);
    expect(ringed()).toEqual([]);
  });

  // ↑ in the row goes to the timeline (13.8): `watch-timeline.test.ts`.
  it('↓ in the row does nothing, and starts the count again (D1)', async () => {
    await startOn(barFixture);
    press('down');
    await vi.advanceTimersByTimeAsync(3000);
    const before = nudges().length;

    expect(press('down')).toBe('none');

    expect(ringNames()).toEqual(['control-play-pause-play']);
    expect(nudges().length).toBe(before + 1);
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
  });
});

describe('W10 (backlog-28): the seek buttons have a ring', () => {
  it('→ walks play/pause, −10 s, +10 s, volume, next episode, episodes, audio and subtitles, speed; the eighth → is `none`; ← walks it back', async () => {
    await startOn(barFixture);
    press('down');
    const forward = [ringNames()[0]];
    const results: string[] = [];

    for (let step = 0; step < ROW.length; step++) {
      results.push(press('right')!);
      forward.push(ringNames()[0]);
    }

    expect(forward).toEqual([...ROW, 'control-speed']);
    expect(results).toEqual([...ROW.slice(1).map(() => 'ring'), 'none']);
    const backward = [ringNames()[0]];
    for (let step = 0; step < ROW.length; step++) {
      results.push(press('left')!);
      backward.push(ringNames()[0]);
    }
    expect(backward).toEqual([...ROW].reverse().concat('control-play-pause-play'));
    expect(results.slice(ROW.length)).toEqual([...ROW.slice(1).map(() => 'ring'), 'none']);
    expect(trusted()).toEqual([]);
    expect(clicks).toEqual([]);
  });

  it('← from the volume goes through +10 s and −10 s to play/pause, and the fourth ← is `none`', async () => {
    await startOn(barFixture);
    press('down');
    walkTo('control-volume-high');

    for (const expected of ['control-forward10', 'control-back10', 'control-play-pause-play']) {
      expect(press('left')).toBe('ring');
      expect(ringNames()).toEqual([expected]);
    }
    expect(press('left')).toBe('none');
    expect(ringNames()).toEqual(['control-play-pause-play']);
  });

  it.each([
    ['−10 s', 'control-back10', BACK10],
    ['+10 s', 'control-forward10', FORWARD10],
  ])('OK on %s: one untrusted click on the button, `player`, no trusted key, and the ring is still on it 5.5 s after the key', async (_name, uia, selector) => {
    await startOn(barFixture);
    press('down');
    walkTo(uia);
    expect(ringNames()).toEqual([uia]);

    expect(press('ok')).toBe('player');

    expect(clicks).toEqual([element(selector)]);
    expect(trusted()).toEqual([]);
    expect(ringed()).toEqual([element(selector)]);
    await vi.advanceTimersByTimeAsync(BAR_RING_MS - 500);
    expect(ringNames()).toEqual([uia]);
    expect(press('ok')).toBe('player');
    expect(clicks).toEqual([element(selector), element(selector)]);
  });

  const HIDERS: Array<[string, (target: HTMLElement) => void]> = [
    ['removed from the DOM', (target) => target.remove()],
    ['`visibility: hidden`', (target) => void (target.style.visibility = 'hidden')],
  ];
  it.each(HIDERS)('a title without the −10 s button (%s): → from play/pause goes to +10 s', async (_name, hide) => {
    await startOn(barFixture);
    hide(element(BACK10));
    press('down');

    expect(press('right')).toBe('ring');

    expect(ringNames()).toEqual(['control-forward10']);
  });

  it('without both seek buttons → from play/pause goes to the volume, as before', async () => {
    await startOn(barFixture);
    element(BACK10).remove();
    element(FORWARD10).remove();
    press('down');

    expect(press('right')).toBe('ring');

    expect(ringNames()).toEqual(['control-volume-high']);
  });

  it('the back, flag and full-screen controls never have a ring on the way through the row', async () => {
    await startOn(barFixture);
    press('down');
    const seen = new Set(ringNames());
    for (let step = 0; step < ROW.length; step++) {
      press('right');
      ringNames().forEach((name) => seen.add(name));
    }
    for (let step = 0; step < ROW.length; step++) {
      press('left');
      ringNames().forEach((name) => seen.add(name));
    }

    expect(NO_RING.filter((name) => seen.has(name))).toEqual([]);
    expect(NO_RING.every((name) => element(`[data-uia="${name}"]`) !== null)).toBe(true);
  });
});

describe('a key while the bar is showing', () => {
  it('←/→, ↑, ↓ and OK before the buttons are there: `none`, no trusted key, no click; Back ends the showing without `history.back`', async () => {
    await startOn(barFixture);
    const comeBack = hideControls();
    press('down');

    for (const key of ['left', 'right', 'up', 'down', 'ok']) expect(press(key)).toBe('none');
    expect(trusted()).toEqual([]);
    expect(clicks).toEqual([]);

    expect(back()).toBe(true);
    expect(historyBack).not.toHaveBeenCalled();
    const sentMoves = nudges().length;
    await vi.advanceTimersByTimeAsync(BAR_HOLD_MS * 2);
    expect(nudges().length).toBe(sentMoves);
    comeBack();
    await tick(2);
    expect(ringed()).toEqual([]);
  });

  it('a key when the button is already shown (before the tick): the ring on play/pause, `ring`, no click', async () => {
    await startOn(barFixture);
    const comeBack = hideControls();
    press('down');
    comeBack();

    expect(press('right')).toBe('ring');

    expect(ringNames()).toEqual(['control-play-pause-play']);
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
  });
});

describe('OK on the ring of the bar', () => {
  it('play/pause: one click on the button, `player`, 0 trusted keys, and the ring stays on it when Netflix changes its `data-uia`', async () => {
    await startOn(barFixture);
    press('down');

    expect(press('ok')).toBe('player');

    expect(clicks).toEqual([element(PLAY_PAUSE)]);
    expect(trusted()).toEqual([]);
    element(PLAY_PAUSE).setAttribute('data-uia', 'control-play-pause-pause');
    await tick();
    expect(ringNames()).toEqual(['control-play-pause-pause']);
  });

  it('play/pause redrawn as another element: the ring comes back to the button of the same place in the tick and at a key (D5)', async () => {
    await startOn(barFixture);
    press('down');
    const old = element(PLAY_PAUSE);
    const replacement = old.cloneNode(false) as HTMLElement;
    replacement.setAttribute('data-uia', 'control-play-pause-pause');
    replacement.getBoundingClientRect = old.getBoundingClientRect;
    old.replaceWith(replacement);
    await tick();
    expect(ringed()).toEqual([replacement]);

    const again = replacement.cloneNode(false) as HTMLElement;
    again.setAttribute('data-uia', 'control-play-pause-play');
    again.getBoundingClientRect = old.getBoundingClientRect;
    replacement.replaceWith(again);

    expect(press('ok')).toBe('player');
    expect(clicks).toEqual([again]);
    expect(ringed()).toEqual([again]);
  });

  it('next episode: one click on the control, `player` (Vitest only: a live click would start another episode)', async () => {
    await startOn(barFixture);
    press('down');
    walkTo('control-next');
    expect(ringNames()).toEqual(['control-next']);

    expect(press('ok')).toBe('player');

    expect(clicks).toEqual([element(NEXT)]);
    expect(trusted()).toEqual([]);
  });

  // The episode, speed and volume panels open from 13.7 and 13.8 (`watch-panels.test.ts`, `watch-volume.test.ts`).
  it('audio and subtitles: the click of 12.9, the panel with an inset ring on the subtitle selection, `panel`; a second OK while it opens is `none`', async () => {
    await startOn(barFixture);
    netflixDrawsPanel();
    press('down');
    walkTo('control-audio-subtitle');

    expect(press('ok')).toBe('panel');
    expect(press('ok')).toBe('none');
    expect(clicks).toEqual([element(AUDIO)]);
    await vi.advanceTimersByTimeAsync(OPEN_MS + TICK_MS);

    expect(ringNames()).toEqual(['subtitle-item-selected-1']);
    expect(ringed()[0]!.style.getPropertyValue('box-shadow')).toBe(shadow(FOCUS_RING_INSET));
    expect(clicks).toEqual([element(AUDIO)]);
    expect(trusted()).toEqual([]);
    // The panel took the ring, but the bar stays while the panel is open (W11, 13.7): the moves go on past BAR_RING_MS, and the ring stays in the panel.
    const sentMoves = nudges().length;
    await vi.advanceTimersByTimeAsync(BAR_RING_MS);
    expect(nudges().length).toBeGreaterThan(sentMoves);
    expect(ringNames()).toEqual(['subtitle-item-selected-1']);
  });
});

describe('W5: Back', () => {
  it('Back in the panel closes it, puts the ring on its button, and `handled` without `history.back`; the count starts again', async () => {
    await startOn(barFixture);
    netflixDrawsPanel();
    press('down');
    walkTo('control-audio-subtitle');
    press('ok');
    await vi.advanceTimersByTimeAsync(OPEN_MS + TICK_MS);
    expect(ringNames()).toEqual(['subtitle-item-selected-1']);

    expect(back()).toBe(true);

    expect(leaves).toEqual(LEAVE);
    expect(ringNames()).toEqual(['control-audio-subtitle']);
    expect(historyBack).not.toHaveBeenCalled();
    await vi.advanceTimersByTimeAsync(CLOSE_MS + TICK_MS);
    expect(document.querySelector(PANEL)).toBeNull();
    expect(ringNames()).toEqual(['control-audio-subtitle']);
    // The moves hold the bar again, and the ring leaves 6 s after Back (W11).
    expect(nudges().length).toBeGreaterThan(1);
    await vi.advanceTimersByTimeAsync(BAR_RING_MS);
    expect(ringed()).toEqual([]);
  });

  it('Back in the panel while the button is not shown: the ring comes in the first tick with the button', async () => {
    await startOn(barFixture);
    netflixDrawsPanel();
    press('down');
    walkTo('control-audio-subtitle');
    press('ok');
    await vi.advanceTimersByTimeAsync(OPEN_MS + TICK_MS);
    const comeBack = hideControls();

    expect(back()).toBe(true);
    expect(ringed()).toEqual([]);
    comeBack();
    await tick();

    expect(ringNames()).toEqual(['control-audio-subtitle']);
  });

  it('Back on the bar hides the ring and stays on `watch`; the moves stop; the second Back is `history.back`', async () => {
    await startOn(barFixture);
    press('down');
    press('right');

    expect(back()).toBe(true);

    expect(ringed()).toEqual([]);
    expect(historyBack).not.toHaveBeenCalled();
    const sentMoves = nudges().length;
    await vi.advanceTimersByTimeAsync(BAR_HOLD_MS * 2);
    expect(nudges().length).toBe(sentMoves);

    expect(back()).toBe(true);
    expect(historyBack).toHaveBeenCalledTimes(1);
  });

  it('Back on the bar with a skip button on the screen: the ring goes to it (W5)', async () => {
    await startOn(skipFixture);
    await tick();
    press('down');
    expect(ringNames()).toEqual(['control-play-pause-pause']);

    expect(back()).toBe(true);

    expect(ringNames()).toEqual(['player-skip-intro']);
    expect(historyBack).not.toHaveBeenCalled();
    expect(clicks).toEqual([]);
  });

  it('the second Back without history goes to `/browse`', async () => {
    await startOn(barFixture);
    historyLength = 1;
    press('down');
    back();

    expect(back()).toBe(true);

    expect(historyBack).not.toHaveBeenCalled();
  });
});

describe('W6: the bar and an opening that was clicked', () => {
  it('Back with the ring on the bar and an overlay that showed since the last tick: Back leaves as before, the overlay is not the bar\'s (W6)', async () => {
    await startOn(barFixture);
    press('down');
    overlay();

    expect(back()).toBe(true);

    expect(historyBack).toHaveBeenCalledTimes(1);
  });

  it('OK on the audio button, then the bar goes before the panel is drawn: OK outside the bar gives the opening up, and the panel that shows closes without a ring', async () => {
    await startOn(barFixture);
    netflixDrawsPanel();
    press('down');
    walkTo('control-audio-subtitle');
    expect(press('ok')).toBe('panel');
    hideControls();
    await tick();
    expect(ringed()).toEqual([]);

    expect(press('ok')).toBe('player');
    expect(trusted()).toEqual([{ key: 'Space' }]);
    await vi.advanceTimersByTimeAsync(OPEN_MS + TICK_MS);

    expect(leaves).toEqual(LEAVE);
    expect(ringed()).toEqual([]);
  });
});

describe('W11: holding and hiding', () => {
  it('without a key the moves go from the tick every 750 ms to 1 s, each at another point, the last at most 2.5 s after the key', async () => {
    await startOn(barFixture);
    press('down');
    const keyAt = Date.now();

    await vi.advanceTimersByTimeAsync(10_000);

    const times = nudges().map((move) => move.at - keyAt);
    expect(times[0]).toBe(0);
    for (let index = 1; index < times.length; index++) {
      expect(times[index]! - times[index - 1]!).toBeGreaterThanOrEqual(BAR_NUDGE_MS);
      expect(times[index]! - times[index - 1]!).toBeLessThanOrEqual(1000);
    }
    expect(Math.max(...times)).toBeLessThanOrEqual(BAR_HOLD_MS);
    expect(times.length).toBeGreaterThanOrEqual(3);
    const points = nudges().map((move) => `${move.x},${move.y}`);
    for (let index = 1; index < points.length; index++) expect(points[index]).not.toBe(points[index - 1]);
    expect(moves.every((move) => !move.trusted && move.buttons === 0)).toBe(true);
  });

  it('with Netflix hiding the bar 2.5 s after the last move: the ring and the bar go together within 5 s of the last key', async () => {
    await startOn(barFixture);
    netflixShowsOnMove();
    press('down');
    await vi.advanceTimersByTimeAsync(WAKE_MS + TICK_MS);
    expect(ringNames()).toEqual(['control-play-pause-play']);
    const keyAt = Date.now() - WAKE_MS - TICK_MS;

    await vi.advanceTimersByTimeAsync(5000 + TICK_MS * 2 - WAKE_MS - TICK_MS);

    expect(document.querySelector(PLAY_PAUSE)).toBeNull();
    expect(ringed()).toEqual([]);
    expect(Date.now() - keyAt).toBeLessThanOrEqual(5000 + TICK_MS * 2);
    // After the hiding OK is the plain `Space` of watching.
    expect(press('ok')).toBe('player');
    expect(trusted()).toEqual([{ key: 'Space' }]);
  });

  it('a bar that Netflix still shows 6 s after the last key loses the ring (W1: a bar Netflix shows has none), and OK is the player key', async () => {
    await startOn(barFixture);
    press('down');
    await vi.advanceTimersByTimeAsync(BAR_RING_MS - TICK_MS * 2);
    expect(ringNames()).toEqual(['control-play-pause-play']);

    await vi.advanceTimersByTimeAsync(TICK_MS * 3);

    expect(ringed()).toEqual([]);
    expect(document.querySelector(PLAY_PAUSE)).not.toBeNull();
    expect(press('ok')).toBe('player');
    expect(trusted()).toEqual([{ key: 'Space' }]);
    expect(clicks).toEqual([]);
  });

  it('a key keeps the ring: 5 s after the last key it is still there when Netflix still shows the bar', async () => {
    await startOn(barFixture);
    press('down');
    await vi.advanceTimersByTimeAsync(4000);
    walkTo('control-volume-high');
    await vi.advanceTimersByTimeAsync(4000);

    expect(ringNames()).toEqual(['control-volume-high']);
  });

  it('W7: Netflix hides the button with the ring (removed or `visibility: hidden`): the ring goes in the first tick, the shown skip button gets it', async () => {
    await startOn(skipFixture);
    press('down');
    walkTo('control-volume-medium');
    expect(ringNames()).toEqual(['control-volume-medium']);

    element('[data-uia="control-volume-medium"]').style.visibility = 'hidden';
    await tick();

    expect(ringNames()).toEqual(['player-skip-intro']);
    expect(press('ok')).toBe('prompt');
    expect(clicks).toEqual([element(SKIP)]);
  });

  it('W7 without a prompt: the controls leave the DOM, the ring goes in the first tick, and the moves stop', async () => {
    await startOn(barFixture);
    press('down');
    hideControls();

    await tick();
    const sentMoves = nudges().length;
    await vi.advanceTimersByTimeAsync(BAR_HOLD_MS * 2);

    expect(ringed()).toEqual([]);
    expect(nudges().length).toBe(sentMoves);
  });
});

describe('W6: precedence', () => {
  it('an overlay that shows with the ring on the bar: the tick gives the ring to its main action, the moves stop, and the bar does not come back', async () => {
    await startOn(barFixture);
    press('down');
    press('right');
    const dialog = overlay();

    await tick();

    expect(ringed()).toEqual([element(CONTINUE)]);
    const sentMoves = nudges().length;
    await vi.advanceTimersByTimeAsync(BAR_RING_MS);
    expect(nudges().length).toBe(sentMoves);
    expect(ringed()).toEqual([element(CONTINUE)]);
    dialog.remove();
    await tick(2);
    expect(ringed()).toEqual([]);
    expect(press('ok')).toBe('player');
  });

  it('↓ at an overlay walks its buttons and does not show the bar', async () => {
    await startOn(barFixture);
    const dialog = overlay();
    await tick();
    expect(ringed()).toEqual([element(CONTINUE)]);

    // The two buttons stand in one line, so ↓ does not leave it, and the bar does not show.
    expect(press('down')).toBe('none');
    expect(press('right')).toBe('ring');

    expect(ringed()).toEqual([dialog.querySelectorAll('button')[1]]);
    expect(nudges()).toHaveLength(0);
    expect(element(PLAY_PAUSE).style.getPropertyValue('box-shadow')).toBe('');
  });

  it('an overlay before the tick: the key goes to the overlay, and the bar is gone', async () => {
    await startOn(barFixture);
    press('down');
    overlay();

    expect(press('right')).toBe('ring');

    expect(ringed()).toEqual([element(CONTINUE)]);
    expect(clicks).toEqual([]);
  });

  it('a skip button that shows with the ring on the bar does not take the ring, and OK clicks the control of the bar, not the button', async () => {
    await startOn(barFixture);
    press('down');
    const skip = skipButton();
    element(PLAYER).append(skip);
    await tick(2);

    expect(ringNames()).toEqual(['control-play-pause-play']);
    expect(press('ok')).toBe('player');
    expect(clicks).toEqual([element(PLAY_PAUSE)]);

    // When the bar goes, the ring goes to the button that is still shown (W5, W6).
    hideControls();
    await tick();
    expect(ringed()).toEqual([skip]);
  });
});

describe('watching without the bar', () => {
  it('no ring: OK is `Space`, ←/→ are the side arrows also with `repeat`, ↑ does nothing, and no move is sent', async () => {
    await startOn(watchFixture);

    expect(press('ok')).toBe('player');
    expect(press('left')).toBe('player');
    expect(press('right')).toBe('player');
    expect(press('left', true)).toBe('player');
    expect(press('right', true)).toBe('player');
    expect(press('up')).toBe('none');

    expect(trusted()).toEqual([{ key: 'Space' }, { key: 'ArrowLeft' }, { key: 'ArrowRight' }, { key: 'ArrowLeft' }, { key: 'ArrowRight' }]);
    expect(moves).toEqual([]);
    expect(ringed()).toEqual([]);
  });

  it('a bar Netflix shows by itself has no ring and changes no key', async () => {
    await startOn(barFixture);

    expect(press('right')).toBe('player');
    expect(press('ok')).toBe('player');

    expect(trusted()).toEqual([{ key: 'ArrowRight' }, { key: 'Space' }]);
    expect(ringed()).toEqual([]);
    expect(clicks).toEqual([]);
  });

  it('a screen without the player controls (end credits): ↓ asks for the bar, the ring stays on the prompt, no click', async () => {
    await startOn(nextFixture);
    await tick();
    const prompt = ringed();

    expect(press('down')).toBe('ring');

    expect(ringed()).toEqual(prompt);
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
  });
});

describe('leaving `watch`', () => {
  it('the ring goes and the moves stop', async () => {
    await startOn(barFixture);
    press('down');
    window.history.replaceState(null, '', '/browse');
    element(VIEW).removeAttribute('data-uia');
    const nav = document.createElement('a');
    nav.setAttribute('data-uia', 'nav-home');
    document.body.append(nav);
    await vi.advanceTimersByTimeAsync(SCREEN_CHECK_MS + 1);
    expect(sent.at(-1)!.type).toBe('screen');
    const sentMoves = nudges().length;

    await vi.advanceTimersByTimeAsync(BAR_RING_MS);

    expect(ringed().filter((ring) => ring.matches('[data-uia^="control-"]'))).toEqual([]);
    expect(nudges().length).toBe(sentMoves);
  });
});
