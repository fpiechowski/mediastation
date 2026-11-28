// @vitest-environment jsdom
// Ticket 12.9, changed by 13.6 (the panel opens by OK on its button in the control bar): the audio and subtitle panel of the Netflix player on `watch` (EXPERIENCE W1–W10 and its table of contexts), through the whole
// runtime on the cleaned dump `watch-audio-subtitle.html`: real `deliver`, tick, driver and envelope from the binding. jsdom has no Netflix,
// so a small stand-in does what the measurement saw: the button's click draws the panel 1.5 s later, leave events on it remove it 1.2 s later,
// and Netflix gives the DOM focus to the panel when it opens and leaves it on `body` when it closes.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { FOCUS_RING, FOCUS_RING_INSET } from '../../runtime/focus';
import { start, type PageConfig, type PageRuntime, type PageWindow } from '../../runtime/runtime';
import { SCREEN_CHECK_MS, TICK_MS } from '../../runtime/screen';
import panelFixture from './fixtures/watch-audio-subtitle.html?raw';
import { BAR_RING_MS } from './watch-bar-controller';
import { PANEL_DISMISS_MS, PANEL_WAIT_MS } from './watch-panel-controller';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };
const PANEL = '[data-uia="selector-audio-subtitle"]';
const BUTTON = '[data-uia="control-audio-subtitle"]';
const PLAYER = '[data-uia="player"]';
const VIEW = '[data-uia="watch-video"]';
const KEYS = ['up', 'down', 'left', 'right', 'ok'] as const;
const OPEN_MS = 1500;
const CLOSE_MS = 1200;
const LEAVE = ['pointerout', 'pointerleave', 'mouseout', 'mouseleave'];

const rect = (left: number, top: number, width: number, height = 100) => ({ left, right: left + width, top, bottom: top + height, width, height, x: left, y: top }) as DOMRect;
const everything = () => [...document.querySelectorAll<HTMLElement>('*')];
const ringed = () => everything().filter((element) => element.style.getPropertyValue('box-shadow') !== '');
const ringNames = () => ringed().map((element) => element.getAttribute('data-uia'));
/** The ring on an item of the panel, as opposed to the ring on a button of the control bar (ticket 13.6). */
const panelRinged = () => ringed().filter((element) => element.matches(`${PANEL} li`));
const element = (selector: string) => document.querySelector<HTMLElement>(selector)!;
const item = (uia: string) => element(`li[data-uia="${uia}"]`);
const panel = () => document.querySelector<HTMLElement>(PANEL);
const video = () => document.querySelector('video')!;
/** The computed text of a `box-shadow`, as the engine's inline value reads back. */
const shadow = (css: string) => {
  const probe = document.createElement('div');
  probe.style.setProperty('box-shadow', css);
  return probe.style.getPropertyValue('box-shadow');
};

let runtime: PageRuntime;
let next = 0;
let clicks: EventTarget[] = [];
let sent: Array<{ v: number; type: string; id: unknown; payload: unknown }> = [];
let historyBack: ReturnType<typeof vi.fn<() => void>>;
let template: HTMLElement;
// Every page event on the player and the panel, with its `isTrusted`: the driver may only send untrusted ones.
let events: Array<{ type: string; on: string; trusted: boolean }> = [];
const scrolled = vi.fn();

// The window is shared by the tests, so the observer of the previous runtime must go quiet.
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

const record = (event: Event) => {
  const target = event.target as Element;
  const on = target.closest?.(PANEL) ? 'panel' : target.matches?.(PLAYER) ? 'player' : 'other';
  // The moves that hold the control bar are the bar's own business (watch-bar.test.ts).
  if (on === 'player' && (event.type === 'pointermove' || event.type === 'mousemove')) return;
  if (on !== 'other') events.push({ type: event.type, on, trusted: event.isTrusted });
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

function setPaused(target: HTMLVideoElement, paused: boolean): void {
  Object.defineProperty(target, 'paused', { configurable: true, value: paused });
}

/** Buttons in a line at y = 900 (all in view), items of a column 62 px tall in a list 300 px tall that scrolls. */
function layout(): void {
  [...document.querySelectorAll<HTMLElement>('button, [role="button"]')].forEach((button, index) => {
    button.getBoundingClientRect = () => rect(20 + (index % 9) * 200, 900, 150, 40);
  });
  for (const list of document.querySelectorAll<HTMLElement>(`${PANEL} ul`)) layoutList(list);
}

function layoutList(list: HTMLElement): void {
  list.getBoundingClientRect = () => rect(100, 200, 400, 300);
  [...list.querySelectorAll<HTMLElement>('li')].forEach((li, index) => {
    li.getBoundingClientRect = () => rect(100, 200 + index * 62 - list.scrollTop, 400, 62);
  });
}

/**
 * How the stand-in handles leave events on the panel: `closes` as measured, `ignores` as a throttled or hidden Netflix that keeps the panel,
 * `whenVisible` closes only while the page is visible (ticket 12.14).
 */
let onLeave: 'closes' | 'ignores' | 'whenVisible' = 'closes';
let visibility: DocumentVisibilityState = 'visible';

/** Hides or shows the page as the window does: `document.visibilityState` and a `visibilitychange` event. */
function setVisibility(state: DocumentVisibilityState): void {
  visibility = state;
  Object.defineProperty(document, 'visibilityState', { configurable: true, get: () => visibility });
  document.dispatchEvent(new Event('visibilitychange'));
}

/** Shows the panel as Netflix does after the click: the DOM focus goes to it, and leave events close it after `CLOSE_MS`. */
function showPanel(): HTMLElement {
  const shown = template.cloneNode(true) as HTMLElement;
  element(VIEW).append(shown);
  for (const list of shown.querySelectorAll<HTMLElement>('ul')) layoutList(list);
  shown.addEventListener('mouseleave', () => {
    if (onLeave === 'ignores' || (onLeave === 'whenVisible' && document.visibilityState === 'hidden')) return;
    setTimeout(() => shown.remove(), CLOSE_MS);
  });
  shown.focus();
  return shown;
}

/** The stand-in for Netflix: the button opens the panel after `OPEN_MS`, and a second click on an open panel does nothing (measurement). */
function netflixOpens(after = OPEN_MS): void {
  element(BUTTON).addEventListener('click', () => {
    if (panel() === null) setTimeout(showPanel, after);
  });
}

/** `watch` playing, the panel closed, the controls on the screen. */
async function startWatching(): Promise<void> {
  document.documentElement.innerHTML = new DOMParser().parseFromString(panelFixture, 'text/html').documentElement.innerHTML;
  template = panel()!;
  template.remove();
  window.history.replaceState(null, '', '/watch/1');
  layout();
  setPaused(video(), false);
  vi.resetModules();
  const { netflixDriver } = await import('./driver');
  (window as unknown as Record<string, unknown>).__msBridge = (json: string) => sent.push(JSON.parse(json) as (typeof sent)[number]);
  runtime = start(config, testWindow(), { netflix: netflixDriver })!;
  await vi.advanceTimersByTimeAsync(SCREEN_CHECK_MS + 1);
  expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'watch', root: false } });
}

/** `watch` with the panel open by the way through the bar (↓, →, OK) and the ring on the subtitle selection. */
async function startInPanel(): Promise<void> {
  await startWatching();
  netflixOpens();
  openByBar();
  await vi.advanceTimersByTimeAsync(OPEN_MS + TICK_MS);
  expect(ringNames()).toEqual(['subtitle-item-selected-1']);
  clicks = [];
  events = [];
}

const press = (key: string) => {
  expect(runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: `a-${next++}`, payload: { key, repeat: false } }))).toBe('handled');
  return (sent.at(-1)!.payload as { target: string }).target;
};
/** The way to the panel (ticket 13.6): ↓ shows the bar with the ring on play/pause, then → along the row to the audio and subtitle button. */
const toButton = () => {
  press('down');
  for (let i = 0; i < 3; i++) press('right');
  return press('right');
};
const openByBar = () => {
  toButton();
  return press('ok');
};
const back = () => {
  const id = `b-${next++}`;
  expect(runtime.deliver(JSON.stringify({ v: 1, type: 'back', id, payload: null }))).toBe('handled');
  return (sent.find((message) => message.type === 'backResult' && message.id === id)!.payload as { handled: boolean }).handled;
};
const trusted = () => sent.filter((message) => message.type === 'trustedKey').map((message) => message.payload);
const tick = async (count = 1) => {
  await vi.advanceTimersByTimeAsync(TICK_MS * count);
};

beforeEach(() => {
  vi.useFakeTimers();
  window.innerWidth = 1920;
  window.localStorage.clear();
  window.sessionStorage.clear();
  clicks = [];
  sent = [];
  events = [];
  historyBack = vi.fn<() => void>();
  onLeave = 'closes';
  scrolled.mockClear();
  // jsdom has no `scrollIntoView`: a scroll of the document or of the video would land here.
  (Element.prototype as { scrollIntoView?: unknown }).scrollIntoView = scrolled;
  document.addEventListener('click', countClick);
  for (const type of ['pointermove', 'mousemove', ...LEAVE]) document.addEventListener(type, record, true);
  for (const target of [window, document] as unknown as Listening[]) spies.push({ target, spy: vi.spyOn(target, 'addEventListener') as never });
});

afterEach(() => {
  for (const { target, spy } of spies.splice(0)) {
    for (const call of spy.mock.calls) (target.removeEventListener as (...args: unknown[]) => void)(...call);
  }
  document.removeEventListener('click', countClick);
  for (const type of ['pointermove', 'mousemove', ...LEAVE]) document.removeEventListener(type, record, true);
  delete (Element.prototype as { scrollIntoView?: unknown }).scrollIntoView;
  // The own property shadows jsdom's getter, which `pretendToBeVisual` keeps at `visible`.
  delete (document as { visibilityState?: unknown }).visibilityState;
  visibility = 'visible';
  for (const observer of observers.splice(0)) observer.disconnect();
  vi.useRealTimers();
  vi.restoreAllMocks();
});

describe('W1: OK on the audio and subtitle button opens the panel', () => {
  it('controls on the screen: one click on the button, then the ring on the subtitle selection, inset; the video keeps playing; `panel`', async () => {
    await startWatching();
    netflixOpens();
    const pause = vi.spyOn(video(), 'pause');
    const play = vi.spyOn(video(), 'play');

    expect(toButton()).toBe('ring');
    expect(clicks).toEqual([]);
    expect(press('ok')).toBe('panel');
    expect(clicks).toEqual([element(BUTTON)]);
    // The ring stays on the button until Netflix draws the panel.
    expect(ringed()).toEqual([element(BUTTON)]);

    await vi.advanceTimersByTimeAsync(OPEN_MS + TICK_MS);

    expect(ringed()).toEqual([item('subtitle-item-selected-1')]);
    expect(item('subtitle-item-selected-1').style.getPropertyValue('box-shadow')).toBe(shadow(FOCUS_RING_INSET));
    expect(trusted()).toEqual([]);
    expect(pause).not.toHaveBeenCalled();
    expect(play).not.toHaveBeenCalled();
    expect(scrolled).not.toHaveBeenCalled();
    expect(clicks).toEqual([element(BUTTON)]);
  });

  it('with a skip prompt on the screen: the way through the bar opens the panel too, and the ring leaves the prompt for the panel', async () => {
    await startWatching();
    netflixOpens();
    const skip = document.createElement('button');
    skip.setAttribute('data-uia', 'player-skip-intro');
    skip.getBoundingClientRect = () => rect(1500, 700, 150, 40);
    element(PLAYER).append(skip);
    await tick();
    expect(ringed()).toEqual([skip]);

    expect(openByBar()).toBe('panel');
    await vi.advanceTimersByTimeAsync(OPEN_MS + TICK_MS);

    expect(ringNames()).toEqual(['subtitle-item-selected-1']);
    expect(clicks).toEqual([element(BUTTON)]);
  });

  it('no subtitle selected: the ring on the first subtitle item', async () => {
    await startWatching();
    netflixOpens();
    template.querySelector('[data-uia="subtitle-item-selected-1"]')!.setAttribute('data-uia', 'subtitle-item-1');

    openByBar();
    await vi.advanceTimersByTimeAsync(OPEN_MS + TICK_MS);

    expect(ringNames()).toEqual(['subtitle-item-Off']);
  });

  it('the panel does not show within 2 s: the ring stays on the button meanwhile, and a panel shown later still gets the ring (an open panel always has one)', async () => {
    await startWatching();
    netflixOpens(2500);

    openByBar();
    await vi.advanceTimersByTimeAsync(2000 + TICK_MS);
    expect(ringed()).toEqual([element(BUTTON)]);
    await vi.advanceTimersByTimeAsync(1000 + TICK_MS * 2);

    expect(panel()).not.toBeNull();
    expect(ringNames()).toEqual(['subtitle-item-selected-1']);
    expect(clicks).toEqual([element(BUTTON)]);
  });

  it('OK, then ← before Netflix draws the panel: the opening is given up, and the panel that shows closes without a ring', async () => {
    await startWatching();
    netflixOpens();

    expect(openByBar()).toBe('panel');
    expect(press('left')).toBe('ring');
    expect(trusted()).toEqual([]);
    await vi.advanceTimersByTimeAsync(OPEN_MS + TICK_MS);

    expect(events.map((event) => event.type)).toEqual(LEAVE);
    expect(ringNames()).toEqual(['control-episodes']);
    await vi.advanceTimersByTimeAsync(CLOSE_MS + TICK_MS);
    expect(panel()).toBeNull();

    // The next OK on the button is a new request: its panel gets the ring.
    press('right');
    expect(press('ok')).toBe('panel');
    await vi.advanceTimersByTimeAsync(OPEN_MS + TICK_MS);
    expect(ringNames()).toEqual(['subtitle-item-selected-1']);
  });

  it('a second OK while the panel is still opening does not click the button again', async () => {
    await startWatching();
    netflixOpens();

    openByBar();
    expect(press('ok')).toBe('none');

    expect(clicks).toEqual([element(BUTTON)]);
  });
});
describe('W2: ↑ outside the panel and the overlay', () => {
  it('nothing: no trusted key, no click, no ring, `none`', async () => {
    await startWatching();

    expect(press('up')).toBe('none');

    expect(trusted()).toEqual([]);
    expect(clicks).toEqual([]);
    expect(ringed()).toEqual([]);
  });
});

describe('W3: moving in the panel', () => {
  it('↑/↓ go to the neighbouring item without wrapping, and no key is a trusted key', async () => {
    await startInPanel();

    expect(press('up')).toBe('ring');
    expect(ringNames()).toEqual(['subtitle-item-Off']);
    expect(press('up')).toBe('none');
    expect(ringNames()).toEqual(['subtitle-item-Off']);
    expect(press('down')).toBe('ring');
    expect(press('down')).toBe('ring');
    expect(ringNames()).toEqual(['subtitle-item-2']);

    for (let i = 0; i < 20; i++) press('down');
    expect(ringNames()).toEqual(['subtitle-item-12']);
    expect(press('down')).toBe('none');

    expect(trusted()).toEqual([]);
    expect(clicks).toEqual([]);
  });

  it('←/→ go to the other column on its selection; outward from an edge column nothing', async () => {
    await startInPanel();
    press('down');

    expect(press('left')).toBe('ring');
    expect(ringNames()).toEqual(['audio-item-selected-1']);
    expect(press('left')).toBe('none');
    expect(ringNames()).toEqual(['audio-item-selected-1']);
    expect(press('right')).toBe('ring');
    expect(ringNames()).toEqual(['subtitle-item-selected-1']);
    expect(press('right')).toBe('none');

    expect(trusted()).toEqual([]);
  });

  it('a long list scrolls inside its `ul` until the item is whole in view; the document does not scroll', async () => {
    await startInPanel();
    const list = item('subtitle-item-Off').closest('ul')!;

    // The list is 300 px tall (200 to 500) and an item 62 px: index 4 ends at 510 and index 5 at 572, so the list scrolls by 10 and then 62.
    for (let i = 0; i < 4; i++) press('down');
    expect(ringNames()).toEqual(['subtitle-item-5']);
    expect(list.scrollTop).toBe(72);
    const box = list.getBoundingClientRect();
    const ring = item('subtitle-item-5').getBoundingClientRect();
    expect(ring.top).toBeGreaterThanOrEqual(box.top);
    expect(ring.bottom).toBeLessThanOrEqual(box.bottom);

    for (let i = 0; i < 5; i++) press('up');
    expect(ringNames()).toEqual(['subtitle-item-Off']);
    expect(list.scrollTop).toBe(0);
    expect(scrolled).not.toHaveBeenCalled();
    expect(document.documentElement.scrollTop).toBe(0);
  });

  it('a ring outside the panel (here none) only lands on the subtitle selection first: `ring`', async () => {
    await startWatching();
    element(VIEW).append(template.cloneNode(true));

    expect(press('down')).toBe('ring');

    expect(ringNames()).toEqual(['subtitle-item-selected-1']);
    expect(clicks).toEqual([]);
  });
});

describe('W4: OK chooses the item', () => {
  it('a click on the ringed item; the panel and the ring stay, no pause, no trusted key, `panel`', async () => {
    await startInPanel();
    press('down');
    const pause = vi.spyOn(video(), 'pause');
    const play = vi.spyOn(video(), 'play');

    expect(press('ok')).toBe('panel');

    expect(clicks).toEqual([item('subtitle-item-2')]);
    expect(panel()).not.toBeNull();
    expect(ringNames()).toEqual(['subtitle-item-2']);
    expect(trusted()).toEqual([]);
    expect(pause).not.toHaveBeenCalled();
    expect(play).not.toHaveBeenCalled();
  });

  it('Netflix redraws the column with the new selection: the tick puts the ring on that column`s `*-selected-*`, and keys go on from there', async () => {
    await startInPanel();
    press('left');
    press('down');
    expect(ringNames()).toEqual(['audio-item-2']);
    // The redraw after the click: new elements, the clicked language now selected.
    item('audio-item-2').addEventListener('click', () => {
      const list = item('audio-item-2').closest('ul')!;
      const fresh = [...list.children].map((_old, index) => {
        const copy = document.createElement('li');
        copy.setAttribute('data-uia', index === 1 ? 'audio-item-selected-2' : `audio-item-${index + 1}`);
        return copy;
      });
      list.replaceChildren(...fresh);
      layoutList(list);
    });

    expect(press('ok')).toBe('panel');
    await tick();

    expect(ringNames()).toEqual(['audio-item-selected-2']);
    expect(press('down')).toBe('ring');
    expect(ringNames()).toEqual(['audio-item-3']);
  });

  it('a key after the redraw, before the tick: the arrow moves on from the selection, OK only restores the ring', async () => {
    await startInPanel();
    const list = item('subtitle-item-Off').closest('ul')!;
    // A redraw gives new elements with the same names, without the ring's inline style.
    const redraw = () => {
      list.replaceChildren(
        ...[...list.children].map((old) => {
          const fresh = document.createElement('li');
          fresh.setAttribute('data-uia', old.getAttribute('data-uia')!);
          return fresh;
        }),
      );
      layoutList(list);
    };
    item('subtitle-item-selected-1').addEventListener('click', redraw);

    press('ok');
    expect(press('ok')).toBe('ring');
    expect(ringNames()).toEqual(['subtitle-item-selected-1']);

    redraw();
    expect(press('down')).toBe('ring');
    expect(ringNames()).toEqual(['subtitle-item-2']);
  });
});

describe('W5: Back in the panel', () => {
  it('untrusted leave events on the panel, the ring goes, `handled` without `history.back`, and the DOM focus comes back to the player', async () => {
    await startInPanel();
    expect(document.activeElement).toBe(panel());

    expect(back()).toBe(true);

    expect(events).toEqual(LEAVE.map((type) => ({ type, on: 'panel', trusted: false })));
    // The ring leaves the panel for its button in the bar (W5).
    expect(ringed()).toEqual([element(BUTTON)]);
    // At once, not when Netflix removes the panel: a trusted key in that second goes to the player, not to the panel's own keys.
    expect(document.activeElement).toBe(element(PLAYER));
    expect(historyBack).not.toHaveBeenCalled();
    expect(sent.filter((message) => message.type === 'trustedKey')).toEqual([]);

    await vi.advanceTimersByTimeAsync(CLOSE_MS + TICK_MS);
    expect(panel()).toBeNull();
    expect(document.activeElement).toBe(element(PLAYER));
    expect(ringed()).toEqual([element(BUTTON)]);
  });

  it('keys follow the bar at once: a key while the panel is closing does not ring it again, and OK on the button does not click it while Netflix draws the panel', async () => {
    await startInPanel();
    back();
    clicks = [];

    expect(press('up')).toBe('none');
    expect(ringed()).toEqual([element(BUTTON)]);
    expect(press('ok')).toBe('none');
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
    await vi.advanceTimersByTimeAsync(CLOSE_MS + TICK_MS);
    expect(panel()).toBeNull();
    expect(press('ok')).toBe('panel');
    expect(clicks).toEqual([element(BUTTON)]);
  });

  it('a skip prompt on the screen: Back on the bar sends the ring to it', async () => {
    await startInPanel();
    const skip = document.createElement('button');
    skip.setAttribute('data-uia', 'player-skip-intro');
    skip.getBoundingClientRect = () => rect(1500, 700, 150, 40);
    element(PLAYER).append(skip);
    await tick();
    // W6: the prompt does not take the ring from the panel.
    expect(ringNames()).toEqual(['subtitle-item-selected-1']);

    // Back in the panel brings the ring to its button, and the prompt does not take it from the bar (W6); Back on the bar gives it to the prompt (W5).
    back();
    expect(ringed()).toEqual([element(BUTTON)]);
    expect(back()).toBe(true);

    expect(ringed()).toEqual([skip]);
    expect(skip.style.getPropertyValue('box-shadow')).toBe(shadow(FOCUS_RING));
    expect(historyBack).not.toHaveBeenCalled();
  });

  it('Back outside the panel: `history.back` as before', async () => {
    await startWatching();

    expect(back()).toBe(true);

    expect(historyBack).toHaveBeenCalledTimes(1);
    expect(events).toEqual([]);
  });
});

describe('W6: precedence', () => {
  function overlay(): HTMLElement {
    const dialog = document.createElement('div');
    dialog.setAttribute('role', 'dialog');
    dialog.innerHTML = '<button data-uia="interrupt-autoplay-continue" type="button">Akcja 1</button><button type="button">Akcja 2</button>';
    [...dialog.querySelectorAll<HTMLElement>('button')].forEach((button, index) => {
      button.getBoundingClientRect = () => rect(700 + index * 300, 500, 200, 60);
    });
    element(PLAYER).append(dialog);
    return dialog;
  }

  it('an overlay that shows with the panel open takes the ring onto its main action and closes the panel, which does not come back', async () => {
    await startInPanel();
    const dialog = overlay();

    await tick();

    expect(ringed()).toEqual([element('[data-uia="interrupt-autoplay-continue"]')]);
    expect(events.map((event) => event.type)).toEqual(LEAVE);
    await vi.advanceTimersByTimeAsync(CLOSE_MS + TICK_MS * 2);
    expect(panel()).toBeNull();

    // ↓ at the overlay walks its buttons and does not open the panel.
    expect(press('right')).toBe('ring');
    expect(ringed()).toEqual([dialog.querySelectorAll('button')[1]]);
    press('down');
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
  });

  it('an overlay before the tick: the key closes the panel and goes to the overlay', async () => {
    await startInPanel();
    overlay();

    expect(press('down')).toBe('ring');

    expect(ringed()).toEqual([element('[data-uia="interrupt-autoplay-continue"]')]);
    expect(events.map((event) => event.type)).toEqual(LEAVE);
  });

  it('panel open, prompt visible, then an overlay shows: the panel closes, the ring goes to the overlay main action and not to the prompt, and the panel does not come back (W6)', async () => {
    await startInPanel();
    const skip = document.createElement('button');
    skip.setAttribute('data-uia', 'player-skip-intro');
    skip.getBoundingClientRect = () => rect(1500, 700, 150, 40);
    element(PLAYER).append(skip);
    await tick(2);
    expect(ringNames()).toEqual(['subtitle-item-selected-1']);
    events.length = 0;
    overlay();

    await tick();

    expect(ringed()).toEqual([element('[data-uia="interrupt-autoplay-continue"]')]);
    expect(ringed()).not.toContain(skip);
    expect(events.map((event) => event.type)).toEqual(LEAVE);
    await vi.advanceTimersByTimeAsync(CLOSE_MS + TICK_MS * 2);
    expect(panel()).toBeNull();
    expect(ringed()).toEqual([element('[data-uia="interrupt-autoplay-continue"]')]);

    clicks.length = 0;
    expect(press('ok')).toBe('overlay');
    expect(clicks).toEqual([element('[data-uia="interrupt-autoplay-continue"]')]);
    expect(clicks).not.toContain(skip);
    expect(trusted()).toEqual([]);
  });

  it('a prompt that shows with the panel open does not take the ring: OK chooses the panel item, not the prompt', async () => {
    await startInPanel();
    const skip = document.createElement('button');
    skip.setAttribute('data-uia', 'player-skip-intro');
    skip.getBoundingClientRect = () => rect(1500, 700, 150, 40);
    element(PLAYER).append(skip);
    await tick(2);

    expect(ringNames()).toEqual(['subtitle-item-selected-1']);
    expect(press('ok')).toBe('panel');
    expect(clicks).toEqual([item('subtitle-item-selected-1')]);
  });
});

describe('W7: Netflix closes the panel by itself', () => {
  it('the ring goes within a tick, and keys follow the row under the panel', async () => {
    await startInPanel();

    panel()!.remove();
    expect(document.activeElement).toBe(document.body);
    await tick();

    // 13.7 (W7): the ring goes to the button of the panel in the bar, as after Back, and keys follow the row.
    expect(ringNames()).toEqual(['control-audio-subtitle']);
    // Netflix leaves the DOM focus on `body`; the driver gives it back to the player.
    expect(document.activeElement).toBe(element(PLAYER));
    expect(press('up')).toBe('none');
    netflixOpens();
    expect(press('ok')).toBe('panel');
    expect(trusted()).toEqual([]);
  });

  it('with the bar gone (the button not on the screen) the ring just goes, and keys belong to the player again', async () => {
    await startInPanel();
    // Netflix keeps the hidden bar in the DOM with `visibility: hidden` (measurement).
    element(BUTTON).style.visibility = 'hidden';

    panel()!.remove();
    await tick();

    expect(ringed()).toEqual([]);
    expect(document.activeElement).toBe(element(PLAYER));
    expect(press('ok')).toBe('player');
    expect(trusted()).toEqual([{ key: 'Space' }]);
  });

  it('an overlay that shows with the panel closed by Netflix wins: the ring goes to the overlay (W6)', async () => {
    await startInPanel();
    const overlay = document.createElement('button');
    overlay.setAttribute('data-uia', 'interrupt-autoplay-continue');
    overlay.getBoundingClientRect = () => rect(800, 500, 150, 40);
    element(VIEW).append(overlay);

    panel()!.remove();
    await tick(2);

    expect(ringed()).toEqual([overlay]);
  });
});

describe('W11: the bar holds while the panel is open (13.7)', () => {
  it('a move on the player at least every second for as long as the panel is open, each at another point, and the ring stays in the panel', async () => {
    await startInPanel();
    const moves: Array<{ x: number; y: number; at: number }> = [];
    const watchMoves = (event: Event) => {
      if (event.type === 'pointermove') moves.push({ x: (event as MouseEvent).clientX, y: (event as MouseEvent).clientY, at: Date.now() });
    };
    element(PLAYER).addEventListener('pointermove', watchMoves);

    await vi.advanceTimersByTimeAsync(BAR_RING_MS * 2);

    element(PLAYER).removeEventListener('pointermove', watchMoves);
    expect(moves.length).toBeGreaterThanOrEqual(12);
    for (let i = 1; i < moves.length; i++) {
      expect(moves[i]!.at - moves[i - 1]!.at).toBeLessThanOrEqual(1000);
      expect(`${moves[i]!.x},${moves[i]!.y}`).not.toBe(`${moves[i - 1]!.x},${moves[i - 1]!.y}`);
    }
    expect(ringNames()).toEqual(['subtitle-item-selected-1']);
  });

  it('after the panel closes (Back) the moves stop once the bar holds no more', async () => {
    await startInPanel();
    expect(back()).toBe(true);
    await vi.advanceTimersByTimeAsync(CLOSE_MS + TICK_MS);
    const moves: string[] = [];
    const watchMoves = (event: Event) => moves.push(event.type);
    element(PLAYER).addEventListener('pointermove', watchMoves);

    await vi.advanceTimersByTimeAsync(BAR_RING_MS * 2);

    element(PLAYER).removeEventListener('pointermove', watchMoves);
    // The ring on the button holds the bar for 2.5 s after Back and drops after 6 s: well under 2 moves per second for the 12 s.
    expect(moves.length).toBeLessThanOrEqual(5);
    expect(ringed()).toEqual([]);
  });
});

describe('W8: leaving the app with the panel open', () => {
  it('`pause`: the panel closes, the ring goes, the video stops; back, OK resumes it', async () => {
    await startInPanel();
    const stop = vi.spyOn(video(), 'pause').mockImplementation(() => setPaused(video(), true));

    expect(runtime.deliver(JSON.stringify({ v: 1, type: 'pause', id: 'p-1', payload: null }))).toBe('handled');

    expect(events.map((event) => event.type)).toEqual(LEAVE);
    expect(ringed()).toEqual([]);
    expect(stop).toHaveBeenCalledTimes(1);
    expect(sent.find((message) => message.type === 'pauseResult')!.payload).toMatchObject({ paused: true });

    await vi.advanceTimersByTimeAsync(CLOSE_MS + TICK_MS);
    expect(panel()).toBeNull();
    expect(ringed()).toEqual([]);
    const play = vi.spyOn(video(), 'play').mockResolvedValue();
    expect(press('ok')).toBe('player');
    expect(play).toHaveBeenCalledTimes(1);
  });

  const pause = () => {
    vi.spyOn(video(), 'pause').mockImplementation(() => setPaused(video(), true));
    expect(runtime.deliver(JSON.stringify({ v: 1, type: 'pause', id: `p-${next++}`, payload: null }))).toBe('handled');
  };

  it('`pause` after the button was clicked: the panel Netflix draws later closes with leave events, without a ring', async () => {
    await startWatching();
    netflixOpens();

    expect(openByBar()).toBe('panel');
    expect(clicks).toEqual([element(BUTTON)]);
    pause();
    expect(events).toEqual([]);
    await vi.advanceTimersByTimeAsync(OPEN_MS + TICK_MS);

    expect(events.map((event) => event.type)).toEqual(LEAVE);
    expect(panelRinged()).toEqual([]);
    await vi.advanceTimersByTimeAsync(CLOSE_MS + TICK_MS);
    expect(panel()).toBeNull();
  });

  it('`pause` after the click, and the hidden window draws the panel only 3 s later: it still closes, and back OK resumes', async () => {
    await startWatching();
    netflixOpens(3200);

    openByBar();
    vi.advanceTimersByTime(200);
    pause();
    await vi.advanceTimersByTimeAsync(3000 + TICK_MS);

    expect(events.map((event) => event.type)).toEqual(LEAVE);
    expect(panelRinged()).toEqual([]);
    await vi.advanceTimersByTimeAsync(CLOSE_MS + TICK_MS);
    expect(panel()).toBeNull();
    // The bar the OK brought has no key for 6 s and is gone (W11); onPause does not touch it until ticket 13.9.
    await vi.advanceTimersByTimeAsync(BAR_RING_MS);
    vi.spyOn(video(), 'play').mockResolvedValue();
    expect(press('ok')).toBe('player');
  });

  it('`pause` after Back and a new OK on the button: the new panel drawn later closes too', async () => {
    await startInPanel();
    back();
    // The old panel is still in the DOM: OK on the button does nothing until Netflix removes it.
    expect(press('ok')).toBe('none');
    await vi.advanceTimersByTimeAsync(CLOSE_MS + TICK_MS);
    expect(panel()).toBeNull();
    clicks = [];
    expect(press('ok')).toBe('panel');
    expect(clicks).toEqual([element(BUTTON)]);
    pause();
    events = [];

    // Netflix draws the requested panel.
    await vi.advanceTimersByTimeAsync(OPEN_MS + TICK_MS);

    expect(events.map((event) => event.type)).toEqual(LEAVE);
    expect(panelRinged()).toEqual([]);
  });
});

describe('W9: the ring in the panel', () => {
  it('inset, on one item only, and no player control is ever ringed (W10)', async () => {
    await startInPanel();

    for (const key of ['down', 'left', 'down', 'right', 'up', 'ok']) {
      press(key);
      expect(ringed()).toHaveLength(1);
      expect(ringed()[0]!.matches(`${PANEL} li`)).toBe(true);
      expect(ringed()[0]!.style.getPropertyValue('box-shadow')).toBe(shadow(FOCUS_RING_INSET));
    }
    expect(scrolled).not.toHaveBeenCalled();
  });
});

describe('W10: the rest of the controls', () => {
  it('outside the panel no key rings a control and OK never clicks one', async () => {
    await startWatching();

    for (const key of ['up', 'left', 'right', 'ok']) press(key);

    expect(ringed()).toEqual([]);
    expect(clicks).toEqual([]);
  });
});

describe('loading: `/watch` without the player view', () => {
  it('every key does nothing and Back is `history.back`', async () => {
    await startWatching();
    element(VIEW).remove();

    for (const key of KEYS) expect(press(key)).toBe('none');
    expect(back()).toBe(true);

    expect(historyBack).toHaveBeenCalledTimes(1);
    expect(clicks).toEqual([]);
    expect(events).toEqual([]);
    expect(trusted()).toEqual([]);
  });
});

describe('leaving `watch` with the panel open', () => {
  it('the ring goes, and a panel left in the DOM does not catch keys on the next screen', async () => {
    await startInPanel();

    window.history.replaceState(null, '', '/browse');
    element(VIEW).removeAttribute('data-uia');
    const nav = document.createElement('a');
    nav.setAttribute('data-uia', 'nav-home');
    document.body.append(nav);
    await vi.advanceTimersByTimeAsync(SCREEN_CHECK_MS + 1);

    expect(sent.at(-1)!.type).toBe('screen');
    expect(ringed().filter((ring) => ring.matches(`${PANEL} li`))).toEqual([]);
  });
});

describe('a panel Netflix does not close (ticket 12.14)', () => {
  const leaveEvents = (times: number) => Array.from({ length: times }, () => LEAVE.map((type) => ({ type, on: 'panel', trusted: false }))).flat();
  const pause = () => {
    vi.spyOn(video(), 'pause').mockImplementation(() => setPaused(video(), true));
    expect(runtime.deliver(JSON.stringify({ v: 1, type: 'pause', id: `p-${next++}`, payload: null }))).toBe('handled');
  };
  const skipPrompt = () => {
    const skip = document.createElement('button');
    skip.setAttribute('data-uia', 'player-skip-intro');
    skip.getBoundingClientRect = () => rect(1500, 700, 150, 40);
    element(PLAYER).append(skip);
    return skip;
  };

  /** The panel open with the ring, Netflix ignoring leave events, then Back, the one repeat and its wait: a failed close. */
  async function closeAndFail(): Promise<void> {
    onLeave = 'ignores';
    await startInPanel();
    expect(back()).toBe(true);
    await vi.advanceTimersByTimeAsync(PANEL_WAIT_MS * 2 + TICK_MS * 4);
    expect(panel()).not.toBeNull();
    expect(events).toEqual(leaveEvents(2));
    events = [];
    clicks = [];
  }

  it('AC1: Back on a panel Netflix keeps: the leave events go once more after `PANEL_WAIT_MS`, then never again, and the panel stays without a ring', async () => {
    onLeave = 'ignores';
    await startInPanel();

    expect(back()).toBe(true);
    expect(events).toEqual(leaveEvents(1));
    await vi.advanceTimersByTimeAsync(PANEL_WAIT_MS + TICK_MS * 2);
    expect(events).toEqual(leaveEvents(2));
    await vi.advanceTimersByTimeAsync(60_000);

    expect(events).toEqual(leaveEvents(2));
    expect(panel()).not.toBeNull();
    expect(ringed()).toEqual([]);
    expect(historyBack).not.toHaveBeenCalled();
    // The table of contexts as outside the panel: a skip prompt that shows gets the ring.
    const skip = skipPrompt();
    await tick();
    expect(ringed()).toEqual([skip]);
  });

  it('AC1: a skip prompt on the screen at Back keeps the ring through the failed close', async () => {
    onLeave = 'ignores';
    await startInPanel();
    const skip = skipPrompt();
    await tick();

    back();
    await vi.advanceTimersByTimeAsync(PANEL_WAIT_MS * 2 + TICK_MS * 4);

    // The ring went to the button in the bar and stays there (W6); Back on the bar gives it to the prompt (W5).
    expect(panel()).not.toBeNull();
    expect(ringed()).toEqual([element(BUTTON)]);
    expect(back()).toBe(true);
    expect(ringed()).toEqual([skip]);
    expect(historyBack).not.toHaveBeenCalled();
  });

  it('AC2: Back after the failed close is `history.back` once, without new leave events; ↑ is `none`, OK on the playing video is `Space`', async () => {
    await closeAndFail();
    // The bar the closing brought is gone after 6 s without a key; only then Back leaves.
    await vi.advanceTimersByTimeAsync(60_000);

    expect(back()).toBe(true);
    expect(historyBack).toHaveBeenCalledTimes(1);
    expect(events).toEqual([]);

    expect(press('up')).toBe('none');
    expect(press('ok')).toBe('player');
    expect(trusted()).toEqual([{ key: 'Space' }]);
    expect(ringed()).toEqual([]);
    expect(clicks).toEqual([]);
  });

  it('AC3: `pause` with the page hidden and a panel Netflix keeps: no repeat while hidden, one when shown; no ring, OK plays, Back leaves', async () => {
    onLeave = 'ignores';
    await startInPanel();

    setVisibility('hidden');
    pause();
    expect(events).toEqual(leaveEvents(1));
    await vi.advanceTimersByTimeAsync(60_000);
    expect(events).toEqual(leaveEvents(1));

    setVisibility('visible');
    await tick();
    expect(events).toEqual(leaveEvents(2));
    await vi.advanceTimersByTimeAsync(PANEL_WAIT_MS * 2 + TICK_MS * 4);

    expect(events).toEqual(leaveEvents(2));
    expect(panel()).not.toBeNull();
    expect(ringed()).toEqual([]);
    const play = vi.spyOn(video(), 'play').mockResolvedValue();
    expect(press('ok')).toBe('player');
    expect(play).toHaveBeenCalledTimes(1);
    expect(trusted()).toEqual([]);
    expect(back()).toBe(true);
    expect(historyBack).toHaveBeenCalledTimes(1);
    expect(events).toEqual(leaveEvents(2));
  });

  it('AC3: `pause` with the page hidden, and Netflix closes the panel only while visible: the repeat after the return closes it', async () => {
    onLeave = 'whenVisible';
    await startInPanel();

    setVisibility('hidden');
    pause();
    await vi.advanceTimersByTimeAsync(60_000);
    expect(panel()).not.toBeNull();
    expect(events).toEqual(leaveEvents(1));

    setVisibility('visible');
    await tick();
    expect(events).toEqual(leaveEvents(2));
    await vi.advanceTimersByTimeAsync(CLOSE_MS + TICK_MS);

    expect(panel()).toBeNull();
    expect(ringed()).toEqual([]);
    expect(document.activeElement).toBe(element(PLAYER));
    const play = vi.spyOn(video(), 'play').mockResolvedValue();
    expect(press('ok')).toBe('player');
    expect(play).toHaveBeenCalledTimes(1);
  });

  it('AC4: the dismiss of a given-up opening lapses after `PANEL_DISMISS_MS` of visible page: a panel the mouse opens then keeps, with the ring', async () => {
    // No stand-in for the button: Netflix does not draw the panel for this click.
    await startWatching();
    expect(openByBar()).toBe('panel');
    expect(clicks).toEqual([element(BUTTON)]);
    pause();
    await vi.advanceTimersByTimeAsync(PANEL_DISMISS_MS + TICK_MS * 2);

    // The physical mouse opens the panel.
    showPanel();
    await tick();

    expect(events).toEqual([]);
    expect(panel()).not.toBeNull();
    expect(ringNames()).toEqual(['subtitle-item-selected-1']);
  });

  it.each([
    ['before', 'hidden before `pause`'],
    ['after', 'hidden right after `pause`'],
  ])('AC4: time with the page hidden does not count (%s): the panel drawn on the return closes with leave events, without a ring', async (when) => {
    await startWatching();
    expect(openByBar()).toBe('panel');
    if (when === 'before') setVisibility('hidden');
    pause();
    if (when === 'after') setVisibility('hidden');
    await vi.advanceTimersByTimeAsync(60_000);

    setVisibility('visible');
    showPanel();
    await tick();

    expect(events.map((event) => event.type)).toEqual(LEAVE);
    expect(ringed()).toEqual([]);
  });

  it('OK on the button of a failed close takes the panel back without a click: inset ring on the subtitle selection, `panel`; Back then closes it again', async () => {
    await closeAndFail();

    expect(press('ok')).toBe('panel');
    expect(clicks).toEqual([]);
    expect(ringNames()).toEqual(['subtitle-item-selected-1']);
    expect(item('subtitle-item-selected-1').style.getPropertyValue('box-shadow')).toBe(shadow(FOCUS_RING_INSET));
    await tick();
    expect(ringNames()).toEqual(['subtitle-item-selected-1']);
    expect(press('down')).toBe('ring');
    expect(ringNames()).toEqual(['subtitle-item-2']);

    expect(back()).toBe(true);
    expect(events).toEqual(leaveEvents(1));
    expect(historyBack).not.toHaveBeenCalled();
    expect(ringed()).toEqual([element(BUTTON)]);
    expect(trusted()).toEqual([]);
  });

  it('AC5: a panel Netflix removes within `CLOSE_MS` gets no repeat of the leave events', async () => {
    await startInPanel();

    back();
    await vi.advanceTimersByTimeAsync(PANEL_WAIT_MS * 3);

    expect(panel()).toBeNull();
    expect(events).toEqual(leaveEvents(1));
    expect(panelRinged()).toEqual([]);
  });

  it('Netflix removes the failed-close panel later: the DOM focus goes back to the player, and the next panel counts as usual', async () => {
    await closeAndFail();
    // Netflix leaves the DOM focus on `body`.
    element(PLAYER).blur();
    expect(document.activeElement).toBe(document.body);

    panel()!.remove();
    await tick();

    expect(document.activeElement).toBe(element(PLAYER));
    expect(ringed()).toEqual([element(BUTTON)]);
    onLeave = 'closes';
    expect(press('ok')).toBe('panel');
    expect(clicks).toEqual([element(BUTTON)]);
    await vi.advanceTimersByTimeAsync(OPEN_MS + TICK_MS);
    expect(ringNames()).toEqual(['subtitle-item-selected-1']);
  });

  it('OK right after the repeat takes the panel back: the window where OK does nothing stays `PANEL_WAIT_MS`', async () => {
    onLeave = 'ignores';
    await startInPanel();
    back();
    await vi.advanceTimersByTimeAsync(PANEL_WAIT_MS + TICK_MS * 2);
    expect(events).toEqual(leaveEvents(2));

    expect(press('ok')).toBe('panel');

    expect(clicks).toEqual([]);
    expect(ringNames()).toEqual(['subtitle-item-selected-1']);
    expect(item('subtitle-item-selected-1').style.getPropertyValue('box-shadow')).toBe(shadow(FOCUS_RING_INSET));
  });

  it('the hidden page stops the dismiss clock on `visibilitychange` even when no tick runs while hidden', async () => {
    await startWatching();
    expect(openByBar()).toBe('panel');
    pause();
    setVisibility('hidden');
    // A hidden window that does not tick: the clock moves, no timer fires.
    vi.setSystemTime(Date.now() + 60_000);
    setVisibility('visible');

    showPanel();
    await tick();

    expect(events.map((event) => event.type)).toEqual(LEAVE);
    expect(ringed()).toEqual([]);
  });

  it('the dismiss deadline starts in full on the return: a panel drawn 4 s after it still closes, without a ring', async () => {
    await startWatching();
    expect(openByBar()).toBe('panel');
    setVisibility('hidden');
    pause();
    await vi.advanceTimersByTimeAsync(60_000);
    setVisibility('visible');
    await vi.advanceTimersByTimeAsync(4000);

    showPanel();
    await tick();

    expect(events.map((event) => event.type)).toEqual(LEAVE);
    expect(ringed()).toEqual([]);
  });

  it('`pause` on a failed-close panel Netflix still keeps: leave events at `pause` and one repeat later; no ring, OK plays, Back leaves', async () => {
    await closeAndFail();

    pause();
    expect(events).toEqual(leaveEvents(1));
    await vi.advanceTimersByTimeAsync(PANEL_WAIT_MS + TICK_MS * 2);
    expect(events).toEqual(leaveEvents(2));
    await vi.advanceTimersByTimeAsync(60_000);

    expect(events).toEqual(leaveEvents(2));
    expect(panel()).not.toBeNull();
    expect(ringed()).toEqual([]);
    const play = vi.spyOn(video(), 'play').mockResolvedValue();
    expect(press('ok')).toBe('player');
    expect(play).toHaveBeenCalledTimes(1);
    expect(back()).toBe(true);
    expect(historyBack).toHaveBeenCalledTimes(1);
  });

  it('AC4: `pause` with a panel already open (no clicked opening) arms no dismiss: a panel the mouse opens later keeps, with the ring', async () => {
    await startInPanel();

    pause();
    await vi.advanceTimersByTimeAsync(CLOSE_MS + PANEL_DISMISS_MS + TICK_MS * 2);
    expect(panel()).toBeNull();
    events = [];

    showPanel();
    await tick();

    expect(events).toEqual([]);
    expect(ringNames()).toEqual(['subtitle-item-selected-1']);
  });

  it('W8 in the real order: `pause` on a visible page, hidden at once, and a panel Netflix keeps: no repeat while hidden, one on the return', async () => {
    onLeave = 'ignores';
    await startInPanel();

    pause();
    setVisibility('hidden');
    await vi.advanceTimersByTimeAsync(60_000);
    expect(events).toEqual(leaveEvents(1));

    setVisibility('visible');
    await tick();
    expect(events).toEqual(leaveEvents(2));
    await vi.advanceTimersByTimeAsync(PANEL_WAIT_MS * 2);

    expect(events).toEqual(leaveEvents(2));
    expect(ringed()).toEqual([]);
  });
});

describe('the measured panel timings (12.9) are pinned', () => {
  it('keeps the wait for the panel at 2 s and its dismiss clock at 5 s', () => {
    // The tests above advance the fake timers by these constants, so they follow any value; this one pins the measured numbers.
    expect(PANEL_WAIT_MS).toBe(2000);
    expect(PANEL_DISMISS_MS).toBe(5000);
  });
});
