// @vitest-environment jsdom
// Ticket 13.9: the memory of the last control used for the title, and leaving the app with the bar shown (EXPERIENCE W1, W8, J5; AD-6 "Pasek kontrolek na
// `watch`", "Schowanie", AD-13), through the whole runtime on the cleaned dump `watch-bar.html` with the player model of the fixtures: real `deliver`, tick,
// driver and envelope from the binding, and a fake clock. ↓ puts the ring on the control used last for the same title (a series or a film, by its id) and on
// play/pause without it; the memory lives for the document only and is never written (no `Storage.setItem`). Every row of the matrix of the plan has a case.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { FOCUS_RING } from '../../runtime/focus';
import { start, type PageConfig, type PageRuntime, type PageWindow } from '../../runtime/runtime';
import { SCREEN_CHECK_MS, TICK_MS } from '../../runtime/screen';
import barFixture from './fixtures/watch-bar.html?raw';
import { BAR_RING_MS } from './watch-bar-controller';
import { EPISODE_ID, FILM_ID, movie, playingModel, show } from './player-model.fixture';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };
const VIEW = '[data-uia="watch-video"]';
const PLAYER = '[data-uia="player"]';
const TIMELINE = '[data-uia="timeline"]';
const AUDIO = '[data-uia="control-audio-subtitle"]';
const PANEL = '[data-uia="selector-audio-subtitle"]';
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
const OTHER_EPISODE_ID = '82000103';
const LEAVE = ['pointerout', 'pointerleave', 'mouseout', 'mouseleave'];
// What Netflix draws after a click on the button (measured 1.5 s) and removes after leave events (1.2 s).
const OPEN_MS = 1500;
const CLOSE_MS = 1200;

const rect = (left: number, top: number, width: number, height = 100) => ({ left, right: left + width, top, bottom: top + height, width, height, x: left, y: top }) as DOMRect;
const everything = () => [...document.querySelectorAll<HTMLElement>('*')];
const ringed = () => everything().filter((element) => element.style.getPropertyValue('box-shadow') !== '');
const ringNames = () => ringed().map((element) => element.getAttribute('data-uia'));
const element = (selector: string) => document.querySelector<HTMLElement>(selector)!;
const video = () => element('video') as HTMLVideoElement;
const shadow = (css: string) => {
  const probe = document.createElement('div');
  probe.style.setProperty('box-shadow', css);
  return probe.style.getPropertyValue('box-shadow');
};

let runtime: PageRuntime;
let next = 0;
let clicks: EventTarget[] = [];
let leaves: string[] = [];
let moves: number[] = [];
let sent: Array<{ v: number; type: string; id: unknown; payload: unknown }> = [];
let setItem: ReturnType<typeof vi.spyOn>;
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
  if (event.type === 'pointermove' && (event.target as Element).matches?.(PLAYER)) moves.push(Date.now());
};
const recordLeave = (event: Event) => {
  if ((event.target as Element).closest?.(PANEL)) leaves.push(event.type);
};

function testWindow(): PageWindow {
  const history = { length: 2, back: () => {} };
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

function layout(): void {
  [...document.querySelectorAll<HTMLElement>('button, [role="button"]')].forEach((button, index) => {
    button.getBoundingClientRect = () => rect(20 + (index % 9) * 200, 900, 150, 40);
    button.scrollIntoView = scrolled;
  });
  element(TIMELINE).getBoundingClientRect = () => rect(100, 850, 1700, 20);
  element(TIMELINE).scrollIntoView = scrolled;
}

const setModel = (key: string, video: unknown, movieId: unknown = key) => {
  (window as unknown as Record<string, unknown>).netflix = playingModel(key, video, movieId);
};

/** `watch` with the bar fixture, the controls on the screen, the video playing and the player model of the film (or of what `arrange` sets). */
async function startWatching(arrange: () => void = () => setModel(FILM_ID, movie), path = `/watch/${FILM_ID}`): Promise<void> {
  document.documentElement.innerHTML = new DOMParser().parseFromString(barFixture, 'text/html').documentElement.innerHTML;
  window.history.replaceState(null, '', path);
  layout();
  arrange();
  Object.defineProperty(video(), 'paused', { configurable: true, value: false });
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
const advance = (ms: number) => vi.advanceTimersByTimeAsync(ms);
const walkTo = (uia: string) => {
  for (let step = 0; step < ROW.length && ringNames()[0] !== uia; step++) press('right');
  expect(ringNames()).toEqual([uia]);
};
const pause = () => {
  vi.spyOn(video(), 'pause').mockImplementation(() => Object.defineProperty(video(), 'paused', { configurable: true, value: true }));
  expect(runtime.deliver(JSON.stringify({ v: 1, type: 'pause', id: `p-${next++}`, payload: null }))).toBe('handled');
};

/** ↓, → to the button, OK: a use of the button that clicks (the next-episode button is a click in the stand-in, never on the account). */
const useButton = (uia: string) => {
  press('down');
  walkTo(uia);
  expect(press('ok')).toBe('player');
};

/** Netflix draws the panel after the click and removes it after the leave events (the stand-in of the panel tests, in short). */
function netflixDrawsPanel(): void {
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
    }, OPEN_MS);
  });
}

/** The audio and subtitle panel used from the bar: OK on its button, the panel drawn, Back (the bar again with the ring on the button), Back (the bar is hidden). */
async function usePanelAndLeave(): Promise<void> {
  netflixDrawsPanel();
  press('down');
  walkTo('control-audio-subtitle');
  expect(press('ok')).toBe('panel');
  await advance(OPEN_MS + TICK_MS);
  expect(back()).toBe(true);
  await advance(CLOSE_MS + TICK_MS);
  expect(ringNames()).toEqual(['control-audio-subtitle']);
  expect(back()).toBe(true);
  expect(ringed()).toEqual([]);
}

beforeEach(() => {
  vi.useFakeTimers();
  window.innerWidth = 1920;
  window.localStorage.clear();
  window.sessionStorage.clear();
  clicks = [];
  leaves = [];
  moves = [];
  sent = [];
  scrolled.mockClear();
  (Element.prototype as { scrollIntoView?: unknown }).scrollIntoView = scrolled;
  setItem = vi.spyOn(Storage.prototype, 'setItem');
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
  delete (Element.prototype as { scrollIntoView?: unknown }).scrollIntoView;
  for (const observer of observers.splice(0)) observer.disconnect();
  delete (window as unknown as Record<string, unknown>).netflix;
  vi.useRealTimers();
  vi.restoreAllMocks();
});

describe('↓ with and without a memory (W1, D1, D3)', () => {
  it('no memory: a new title, ↓ puts the ring on play/pause (`ring`)', async () => {
    await startWatching();

    expect(press('down')).toBe('ring');

    expect(ringNames()).toEqual(['control-play-pause-play']);
    expect(ringed()[0]!.style.getPropertyValue('box-shadow')).toBe(shadow(FOCUS_RING));
    expect(trusted()).toEqual([]);
  });

  it('a button of a panel: OK, Back, Back, ↓ puts the ring at once on `control-audio-subtitle` (`ring`)', async () => {
    await startWatching();
    await usePanelAndLeave();

    expect(press('down')).toBe('ring');

    expect(ringNames()).toEqual(['control-audio-subtitle']);
    expect(trusted()).toEqual([]);
    expect(setItem).not.toHaveBeenCalled();
  });

  it('a button that clicks (`player`): the next-episode button is remembered the same way', async () => {
    await startWatching();
    useButton('control-next');
    expect(back()).toBe(true);
    expect(ringed()).toEqual([]);

    expect(press('down')).toBe('ring');

    expect(ringNames()).toEqual(['control-next']);
  });

  it.each(['control-back10', 'control-forward10'])('a seek button (backlog-28): OK on %s is a use, so Back and ↓ ring it again (W1)', async (uia) => {
    await startWatching();
    useButton(uia);
    expect(back()).toBe(true);
    expect(ringed()).toEqual([]);

    expect(press('down')).toBe('ring');

    expect(ringNames()).toEqual([uia]);
  });

  it('the timeline: → there (`player`), Back, ↓ puts the outer ring on `timeline`, and ↓ from it goes to play/pause', async () => {
    await startWatching();
    press('down');
    walkTo('control-speed');
    expect(press('up')).toBe('ring');
    expect(press('right')).toBe('player');
    expect(trusted()).toEqual(['ArrowRight']);
    expect(back()).toBe(true);
    expect(ringed()).toEqual([]);

    expect(press('down')).toBe('ring');

    expect(ringNames()).toEqual(['timeline']);
    expect(ringed()[0]!.style.getPropertyValue('box-shadow')).toBe(shadow(FOCUS_RING));
    expect(press('down')).toBe('ring');
    expect(ringNames()).toEqual(['control-play-pause-play']);
    expect(trusted()).toEqual(['ArrowRight']);
  });

  it('the timeline with `repeat`: a held → is the use too', async () => {
    await startWatching();
    press('down');
    press('up');
    expect(press('right', true)).toBe('player');
    expect(back()).toBe(true);

    press('down');

    expect(ringNames()).toEqual(['timeline']);
  });

  it('the remembered button is not on the bar that shows buttons: play/pause, and without it the first button of the row', async () => {
    await startWatching();
    useButton('control-next');
    expect(back()).toBe(true);
    element('[data-uia="control-next"]').style.visibility = 'hidden';

    expect(press('down')).toBe('ring');
    expect(ringNames()).toEqual(['control-play-pause-play']);

    expect(back()).toBe(true);
    element('[data-uia="control-play-pause-play"]').style.visibility = 'hidden';
    expect(press('down')).toBe('ring');
    // The first button of the row is now −10 s (W10 gives the seek buttons a ring).
    expect(ringNames()).toEqual(['control-back10']);
  });

  it('the timeline is not on the bar that shows buttons: play/pause', async () => {
    await startWatching();
    press('down');
    press('up');
    press('left');
    expect(back()).toBe(true);
    element(TIMELINE).style.visibility = 'hidden';

    expect(press('down')).toBe('ring');

    expect(ringNames()).toEqual(['control-play-pause-play']);
  });

  it('↓ before the buttons are shown waits like today (2.5 s) and then rings the remembered button, not play/pause', async () => {
    await startWatching();
    useButton('control-next');
    expect(back()).toBe(true);
    const controls = element('[data-uia="controls-standard"]');
    const nav = element('[data-uia="control-nav-back"]');
    const flag = element('[data-uia="control-flag"]');
    controls.remove();
    nav.remove();
    flag.remove();

    expect(press('down')).toBe('ring');
    expect(ringed()).toEqual([]);
    await advance(1000);
    element(PLAYER).append(nav, flag, controls);
    await advance(TICK_MS * 2);

    expect(ringNames()).toEqual(['control-next']);
  });

  it('↓ before the buttons are shown, and the bar comes back without the remembered button: the tick rings play/pause (D3)', async () => {
    await startWatching();
    useButton('control-next');
    expect(back()).toBe(true);
    const controls = element('[data-uia="controls-standard"]');
    const nav = element('[data-uia="control-nav-back"]');
    const flag = element('[data-uia="control-flag"]');
    const nextButton = element('[data-uia="control-next"]');
    controls.remove();
    nav.remove();
    flag.remove();

    expect(press('down')).toBe('ring');
    nextButton.style.visibility = 'hidden';
    element(PLAYER).append(nav, flag, controls);
    await advance(TICK_MS * 2);

    expect(ringNames()).toEqual(['control-play-pause-play']);
  });

  it('the same, and a key comes before the tick: it rings play/pause (`ring`)', async () => {
    await startWatching();
    useButton('control-next');
    expect(back()).toBe(true);
    const controls = element('[data-uia="controls-standard"]');
    const nav = element('[data-uia="control-nav-back"]');
    const flag = element('[data-uia="control-flag"]');
    const nextButton = element('[data-uia="control-next"]');
    controls.remove();
    nav.remove();
    flag.remove();
    expect(press('down')).toBe('ring');
    nextButton.style.visibility = 'hidden';
    element(PLAYER).append(nav, flag, controls);

    expect(press('right')).toBe('ring');

    expect(ringNames()).toEqual(['control-play-pause-play']);
  });

  it('the remembered timeline, the bar comes back without it: the key rings play/pause', async () => {
    await startWatching();
    press('down');
    press('up');
    press('right');
    expect(back()).toBe(true);
    const controls = element('[data-uia="controls-standard"]');
    const nav = element('[data-uia="control-nav-back"]');
    const flag = element('[data-uia="control-flag"]');
    const timeline = element(TIMELINE);
    controls.remove();
    nav.remove();
    flag.remove();
    expect(press('down')).toBe('ring');
    timeline.style.visibility = 'hidden';
    element(PLAYER).append(nav, flag, controls);

    expect(press('left')).toBe('ring');

    expect(ringNames()).toEqual(['control-play-pause-play']);
  });

  it('↓ before the buttons are shown and they never come: the wait lapses and nothing is ringed later', async () => {
    await startWatching();
    useButton('control-next');
    expect(back()).toBe(true);
    const controls = element('[data-uia="controls-standard"]');
    controls.remove();

    press('down');
    await advance(3000);
    element(PLAYER).append(controls);
    await advance(TICK_MS * 2);

    expect(ringed()).toEqual([]);
  });
});

describe('what is a use and what is not (D1)', () => {
  it('moves are not a use: ← → along the row, ↑ to the timeline and ↓ back, then Back and ↓ keep the memory from before the moves', async () => {
    await startWatching();
    // No memory first: the moves leave play/pause.
    press('down');
    walkTo('control-volume-high');
    expect(press('up')).toBe('ring');
    expect(press('down')).toBe('ring');
    expect(back()).toBe(true);
    press('down');
    expect(ringNames()).toEqual(['control-play-pause-play']);
    expect(back()).toBe(true);

    // With the memory the moves leave it.
    useButton('control-next');
    expect(back()).toBe(true);
    press('down');
    walkTo('control-speed');
    press('up');
    press('down');
    expect(back()).toBe(true);

    press('down');

    expect(ringNames()).toEqual(['control-next']);
  });

  it('↓ and Back are not a use: a memory of the timeline stays after ↓ from it', async () => {
    await startWatching();
    press('down');
    press('up');
    press('right');
    press('down');
    expect(ringNames()).toEqual(['control-play-pause-play']);
    expect(back()).toBe(true);

    press('down');

    expect(ringNames()).toEqual(['timeline']);
  });

  it('an opening that gave `none` does not change the memory', async () => {
    await startWatching();
    netflixDrawsPanel();
    press('down');
    walkTo('control-audio-subtitle');
    expect(press('ok')).toBe('panel');
    await advance(OPEN_MS + TICK_MS);
    expect(back()).toBe(true);
    // Netflix still draws the panel that was closed: OK on another panel button does nothing (`none`).
    expect(document.querySelector(PANEL)).not.toBeNull();
    walkTo('control-speed');
    expect(press('ok')).toBe('none');
    await advance(CLOSE_MS + TICK_MS);
    expect(back()).toBe(true);

    press('down');

    expect(ringNames()).toEqual(['control-audio-subtitle']);
  });
});

describe('the title and the document (W1, D2)', () => {
  it('another title: ↓ goes to play/pause, and the memory of the first title is gone (back to it: play/pause too)', async () => {
    await startWatching(() => setModel(EPISODE_ID, show));
    useButton('control-next');
    expect(back()).toBe(true);

    setModel(FILM_ID, movie);
    press('down');
    expect(ringNames()).toEqual(['control-play-pause-play']);
    expect(back()).toBe(true);

    setModel(EPISODE_ID, show);
    press('down');
    expect(ringNames()).toEqual(['control-play-pause-play']);
  });

  it('the same series: the next episode keeps the memory (the key is the id of the series)', async () => {
    const nextEpisode = { ...show, currentEpisode: Number(OTHER_EPISODE_ID) };
    await startWatching(() => setModel(EPISODE_ID, show));
    useButton('control-next');
    expect(back()).toBe(true);

    setModel(OTHER_EPISODE_ID, nextEpisode);
    press('down');

    expect(ringNames()).toEqual(['control-next']);
  });

  it('leaving `watch`: the memory is gone, and the same title after it starts with play/pause', async () => {
    await startWatching();
    element(VIEW).setAttribute('data-test-view', '');
    useButton('control-next');
    expect(back()).toBe(true);

    window.history.replaceState(null, '', '/browse');
    element(VIEW).removeAttribute('data-uia');
    const home = document.createElement('a');
    home.setAttribute('data-uia', 'nav-home');
    document.body.append(home);
    await advance(SCREEN_CHECK_MS + 1);
    expect(sent.at(-1)!.type).toBe('screen');
    expect(sent.at(-1)!.payload).toMatchObject({ name: 'browse' });
    home.remove();
    window.history.replaceState(null, '', `/watch/${FILM_ID}`);
    element('[data-test-view]').setAttribute('data-uia', 'watch-video');
    await advance(SCREEN_CHECK_MS + 1);
    expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'watch', root: false } });

    press('down');

    expect(ringNames()).toEqual(['control-play-pause-play']);
  });

  it('a new document: the runtime and the driver imported again stand on the same title with play/pause, and nothing was written to a `Storage`', async () => {
    await startWatching();
    useButton('control-next');
    expect(back()).toBe(true);

    await startWatching();
    press('down');

    expect(ringNames()).toEqual(['control-play-pause-play']);
    expect(setItem).not.toHaveBeenCalled();
    expect(window.localStorage.length).toBe(0);
    expect(window.sessionStorage.length).toBe(0);
  });

  it('a model missing for a moment: ↓ goes to play/pause, a use writes nothing, and the memory of the title is back with the model', async () => {
    await startWatching();
    useButton('control-next');
    expect(back()).toBe(true);

    delete (window as unknown as Record<string, unknown>).netflix;
    press('down');
    expect(ringNames()).toEqual(['control-play-pause-play']);
    expect(press('right')).toBe('ring');
    expect(press('left')).toBe('ring');
    expect(back()).toBe(true);

    setModel(FILM_ID, movie);
    press('down');
    expect(ringNames()).toEqual(['control-next']);
  });

  it('no key (no player model): ↓ goes to play/pause, and a use keeps nothing', async () => {
    await startWatching(() => {});
    useButton('control-next');
    expect(back()).toBe(true);

    press('down');

    expect(ringNames()).toEqual(['control-play-pause-play']);
  });
});

describe('W8: leaving the app with the bar shown (`pause`)', () => {
  it('the ring on a button of the row goes at once, the bar does not move after it, and OK resumes the video (`player`, no trusted key)', async () => {
    await startWatching();
    press('down');
    walkTo('control-next');
    moves = [];

    pause();

    expect(ringed()).toEqual([]);
    await advance(3000);
    expect(moves).toEqual([]);
    expect(ringed()).toEqual([]);
    const play = vi.spyOn(video(), 'play').mockResolvedValue();
    expect(press('ok')).toBe('player');
    expect(play).toHaveBeenCalledTimes(1);
    expect(trusted()).toEqual([]);
    expect(clicks).toEqual([]);
  });

  it('the ring on the timeline goes too', async () => {
    await startWatching();
    press('down');
    press('up');
    expect(ringNames()).toEqual(['timeline']);

    pause();

    expect(ringed()).toEqual([]);
    await advance(BAR_RING_MS);
    expect(ringed()).toEqual([]);
  });

  it('↓ waiting for the buttons: the buttons shown after `pause` get no ring', async () => {
    await startWatching();
    const controls = element('[data-uia="controls-standard"]');
    const nav = element('[data-uia="control-nav-back"]');
    const flag = element('[data-uia="control-flag"]');
    controls.remove();
    nav.remove();
    flag.remove();
    expect(press('down')).toBe('ring');

    pause();
    element(PLAYER).append(nav, flag, controls);
    await advance(TICK_MS * 4);

    expect(ringed()).toEqual([]);
  });

  it('the panel open: the leave events as before (13.7), no ring and no move, and the memory stays for ↓ after the return', async () => {
    await startWatching();
    netflixDrawsPanel();
    press('down');
    walkTo('control-audio-subtitle');
    expect(press('ok')).toBe('panel');
    await advance(OPEN_MS + TICK_MS);
    expect(element(PANEL)).not.toBeNull();
    moves = [];

    pause();

    expect(leaves).toEqual(LEAVE);
    expect(ringed()).toEqual([]);
    await advance(CLOSE_MS + TICK_MS);
    expect(document.querySelector(PANEL)).toBeNull();
    expect(ringed()).toEqual([]);
    expect(moves).toEqual([]);

    expect(press('down')).toBe('ring');
    expect(ringNames()).toEqual(['control-audio-subtitle']);
  });

  it('the return: the memory `control-audio-subtitle`, `pause`, ↓ rings that button', async () => {
    await startWatching();
    await usePanelAndLeave();
    press('down');

    pause();
    expect(ringed()).toEqual([]);

    expect(press('down')).toBe('ring');
    expect(ringNames()).toEqual(['control-audio-subtitle']);
  });

  it('`pause` without the bar changes nothing (no ring, no move)', async () => {
    await startWatching();

    pause();

    expect(ringed()).toEqual([]);
    expect(moves).toEqual([]);
  });
});
