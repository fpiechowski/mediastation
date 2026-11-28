// @vitest-environment jsdom
// Strażnik przycisków odtwarzacza z kroku 14 `tools/check-netflix-dpad.ps1` (wpis 34) przy regule produktu R5: OK na pokazanym
// przycisku pominięcia klika go (driver), a strażnik zapisuje to pokazanie i zatrzymuje klik, zanim dojdzie do handlera przycisku.
// Wyrażenia są czytane z `tools/check-netflix-dpad/page-expressions.ps1`, więc test sprawdza ten sam tekst, który kontrola wysyła na stronę.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import pageExpressions from '../../../../tools/check-netflix-dpad/page-expressions.ps1?raw';
import type { DriverApi } from '../../runtime/driver';
import { createFocusEngine } from '../../runtime/focus';
import { netflixDriver } from './driver';
import panelFixture from './fixtures/watch-audio-subtitle.html?raw';
import nextFixture from './fixtures/watch-next-episode.html?raw';
import barFixture from './fixtures/watch-bar.html?raw';
import episodesFixture from './fixtures/watch-episodes.html?raw';
import speedFixture from './fixtures/watch-speed.html?raw';
import volumeFixture from './fixtures/watch-volume.html?raw';
import skipFixture from './fixtures/watch-skip-intro.html?raw';
import stillWatchingFixture from './fixtures/watch-still-watching.html?raw';
import watchFixture from './fixtures/watch.html?raw';

const SKIP = '[data-uia="player-skip-intro"]';

/** Treść here-stringu `$Name = @' ... '@` z pliku PowerShella. */
function hereString(source: string, name: string): string {
  const match = new RegExp(String.raw`^\$${name} = @'\r?\n([\s\S]*?)\r?\n'@`, 'm').exec(source);
  if (match === null) throw new Error(`no here-string $${name} in tools/check-netflix-dpad/page-expressions.ps1`);
  return match[1]!;
}

const guardExpression = hereString(pageExpressions, 'WatchPromptGuardTemplate');
const stateExpression = hereString(pageExpressions, 'WatchPromptStateExpression');

interface GuardState {
  seenAt: number | null;
  uia: string | null;
  t: number | null;
  stopped: number;
  panelStopped: number;
  nextStopped: number;
  volumeStopped: number;
  timelineStopped: number;
}

// Pośredni `eval`: wyrażenie biegnie w zasięgu globalnym jak `Runtime.evaluate`, z oknem jsdom i fałszywymi timerami.
const evaluate = (expression: string): unknown => (0, eval)(expression);
const guardState = () => JSON.parse(evaluate(stateExpression) as string) as GuardState | null;

const rect = (left: number, top: number, width: number, height = 40) => ({ left, right: left + width, top, bottom: top + height, width, height, x: left, y: top }) as DOMRect;

function load(html: string, path: string): void {
  document.documentElement.innerHTML = new DOMParser().parseFromString(html, 'text/html').documentElement.innerHTML;
  window.history.replaceState(null, '', path);
  // Przyciski w ekranie; jsdom nie liczy układu.
  [...document.querySelectorAll('button, [role="button"]')].forEach((element, index) => {
    (element as HTMLElement).getBoundingClientRect = () => rect(20 + (index % 8) * 200, 500, 150);
  });
}

function driverApi(): DriverApi & { trusted: string[] } {
  const trusted: string[] = [];
  return {
    document,
    focus: createFocusEngine(window),
    history: window.history,
    navigate: () => {},
    reloadPaused: () => false,
    trustedKey: (key) => trusted.push(key),
    trusted,
  };
}

type GuardHolder = { msWatchPromptTimer?: ReturnType<typeof setInterval>; msWatchPromptClick?: EventListener; msWatchPromptDown?: EventListener; msWatchPrompt?: unknown };

beforeEach(() => {
  vi.useFakeTimers();
  window.innerWidth = 1899;
});

afterEach(() => {
  const holder = console.info as unknown as GuardHolder;
  if (holder.msWatchPromptTimer !== undefined) clearInterval(holder.msWatchPromptTimer);
  if (holder.msWatchPromptClick !== undefined) window.removeEventListener('click', holder.msWatchPromptClick, true);
  if (holder.msWatchPromptDown !== undefined) for (const type of ['pointerdown', 'mousedown']) window.removeEventListener(type, holder.msWatchPromptDown, true);
  delete holder.msWatchPromptTimer;
  delete holder.msWatchPromptClick;
  delete holder.msWatchPromptDown;
  delete holder.msWatchPrompt;
  vi.useRealTimers();
  vi.restoreAllMocks();
});

describe('strażnik przycisków odtwarzacza kroku 14', () => {
  it('czołówka: OK drivera klika `player-skip-intro`, strażnik ma `uia`, `t` i `stopped` 1, a handler przycisku nie dostał kliku', () => {
    load(skipFixture, '/watch/1');
    const video = document.querySelector('video')!;
    Object.defineProperty(video, 'paused', { configurable: true, value: false });
    Object.defineProperty(video, 'currentTime', { configurable: true, value: 87.13 });
    const button = document.querySelector<HTMLElement>(SKIP)!;
    const handler = vi.fn();
    button.addEventListener('click', handler);
    const bubbled = vi.fn();
    document.addEventListener('click', bubbled);

    expect(evaluate(guardExpression)).toBe(true);
    const api = driverApi();
    netflixDriver.onAction('ok', api, false);
    document.removeEventListener('click', bubbled);

    // Reguła produktu (R5): ring na przycisku i klik w niego zamiast `Space`.
    expect(api.focus.current()).toBe(button);
    expect(api.trusted).toEqual([]);
    // Zasada kontroli: klik zatrzymany w capture na `window`.
    expect(handler).not.toHaveBeenCalled();
    expect(bubbled).not.toHaveBeenCalled();
    const state = guardState()!;
    expect(state.uia).toBe('player-skip-intro');
    expect(state.stopped).toBe(1);
    expect(state.seenAt).not.toBeNull();
    expect(state.t).toBe(87.13);
  });

  it('czołówka bez klawisza: interwał zapisuje pokazany przycisk, 0 zatrzymanych klików', () => {
    load(skipFixture, '/watch/1');
    evaluate(guardExpression);
    expect(guardState()!.seenAt).toBeNull();

    vi.advanceTimersByTime(60);

    const state = guardState()!;
    expect(state.uia).toBe('player-skip-intro');
    expect(state.seenAt).not.toBeNull();
    expect(state.stopped).toBe(0);
  });

  it('ukryty przycisk (`visibility: hidden`): nic nie zapisane', () => {
    load(skipFixture, '/watch/1');
    document.querySelector<HTMLElement>(SKIP)!.style.setProperty('visibility', 'hidden');
    evaluate(guardExpression);

    vi.advanceTimersByTime(200);

    expect(guardState()).toEqual({ seenAt: null, uia: null, t: null, stopped: 0, panelStopped: 0, nextStopped: 0, volumeStopped: 0, timelineStopped: 0 });
  });

  it('`watch.html` bez przycisku: OK to `Space`, `seenAt` null, `stopped` 0', () => {
    load(watchFixture, '/watch/1');
    const video = document.querySelector('video')!;
    Object.defineProperty(video, 'paused', { configurable: true, value: false });
    evaluate(guardExpression);
    const api = driverApi();

    netflixDriver.onAction('ok', api, false);
    vi.advanceTimersByTime(200);

    expect(api.trusted).toEqual(['Space']);
    expect(guardState()).toEqual({ seenAt: null, uia: null, t: null, stopped: 0, panelStopped: 0, nextStopped: 0, volumeStopped: 0, timelineStopped: 0 });
  });

  it('ponowne wywołanie zastępuje poprzedniego strażnika: świeży stan i jeden słuchacz', () => {
    load(skipFixture, '/watch/1');
    evaluate(guardExpression);
    vi.advanceTimersByTime(60);
    expect(guardState()!.seenAt).not.toBeNull();

    document.querySelector(SKIP)!.remove();
    evaluate(guardExpression);
    expect(guardState()).toEqual({ seenAt: null, uia: null, t: null, stopped: 0, panelStopped: 0, nextStopped: 0, volumeStopped: 0, timelineStopped: 0 });

    const other = document.createElement('button');
    other.setAttribute('data-uia', 'player-skip-recap');
    other.getBoundingClientRect = () => rect(2000, 500, 150);
    document.body.append(other);
    other.click();

    expect(guardState()!.stopped).toBe(1);
  });

  it('button out of view: the driver does not take it (OK is `Space`), and a click on it is stopped but not noted', () => {
    load(skipFixture, '/watch/1');
    const video = document.querySelector('video')!;
    Object.defineProperty(video, 'paused', { configurable: true, value: false });
    const button = document.querySelector<HTMLElement>(SKIP)!;
    button.getBoundingClientRect = () => rect(2000, 500, 150);
    const handler = vi.fn();
    button.addEventListener('click', handler);
    evaluate(guardExpression);
    const api = driverApi();

    netflixDriver.onAction('ok', api, false);
    vi.advanceTimersByTime(200);
    expect(api.trusted).toEqual(['Space']);
    expect(guardState()).toEqual({ seenAt: null, uia: null, t: null, stopped: 0, panelStopped: 0, nextStopped: 0, volumeStopped: 0, timelineStopped: 0 });

    // A click outside the product rule: the account does not skip, but there is no "not applicable", so the step counts the missing `Space` as a problem.
    button.click();
    expect(handler).not.toHaveBeenCalled();
    expect(guardState()).toEqual({ seenAt: null, uia: null, t: null, stopped: 1, panelStopped: 0, nextStopped: 0, volumeStopped: 0, timelineStopped: 0 });
  });

  it('„Czy nadal oglądasz?” (nakładka, R18): OK drivera klika przycisk nakładki, strażnik go nie widzi i nie zatrzymuje', () => {
    load(stillWatchingFixture, '/watch/1');
    const button = document.querySelector<HTMLElement>('[data-uia="interrupt-autoplay-continue"]')!;
    const handler = vi.fn();
    button.addEventListener('click', handler);
    evaluate(guardExpression);
    const api = driverApi();

    // Pierwszy klawisz stawia ring na głównej akcji, a OK z ringiem ją klika.
    netflixDriver.onAction('ok', api, false);
    netflixDriver.onAction('ok', api, false);
    vi.advanceTimersByTime(200);

    expect(api.focus.current()).toBe(button);
    expect(handler).toHaveBeenCalledTimes(1);
    expect(guardState()).toEqual({ seenAt: null, uia: null, t: null, stopped: 0, panelStopped: 0, nextStopped: 0, volumeStopped: 0, timelineStopped: 0 });
  });

  it('następny odcinek: strażnik zapisuje `next-episode-seamless-button*` i zatrzymuje jego klik, a klik napisów przechodzi', () => {
    load(nextFixture, '/watch/1');
    const next = document.querySelector<HTMLElement>('[data-uia^="next-episode-seamless-button"]')!;
    const credits = document.querySelector<HTMLElement>('[data-uia="watch-credits-seamless-button"]')!;
    const nextHandler = vi.fn();
    const creditsHandler = vi.fn();
    next.addEventListener('click', nextHandler);
    credits.addEventListener('click', creditsHandler);
    evaluate(guardExpression);
    const api = driverApi();

    netflixDriver.onAction('ok', api, false);
    credits.click();

    expect(api.focus.current()).toBe(next);
    expect(nextHandler).not.toHaveBeenCalled();
    expect(creditsHandler).toHaveBeenCalledTimes(1);
    const state = guardState()!;
    expect(state.uia).toBe('next-episode-seamless-button-draining');
    expect(state.stopped).toBe(1);
  });

  it('dokument bez strażnika: stan null', () => {
    expect(guardState()).toBeNull();
  });

  it('ticket 12.9: OK of the driver on an item of the audio and subtitle panel is stopped and counted, so a live run changes no choice', () => {
    load(panelFixture, '/watch/1');
    const item = document.querySelector<HTMLElement>('[data-uia^="subtitle-item-selected-"]')!;
    const handler = vi.fn();
    item.addEventListener('click', handler);
    evaluate(guardExpression);
    const api = driverApi();

    // The first key rings the subtitle selection, OK clicks it.
    expect(netflixDriver.onAction('down', api, false)).toBe('ring');
    expect(netflixDriver.onAction('ok', api, false)).toBe('panel');

    expect(api.focus.current()).toBe(item);
    expect(handler).not.toHaveBeenCalled();
    expect(guardState()).toEqual({ seenAt: null, uia: null, t: null, stopped: 0, panelStopped: 1, nextStopped: 0, volumeStopped: 0, timelineStopped: 0 });
    netflixDriver.onPause!(api);
  });
  it('ticket 13.6: OK of the driver on `control-next` of the bar is stopped and counted, so a live run starts no other episode', () => {
    load(barFixture, '/watch/1');
    const next = document.querySelector<HTMLElement>('[data-uia="control-next"]')!;
    const handler = vi.fn();
    next.addEventListener('click', handler);
    evaluate(guardExpression);
    const api = driverApi();

    // ↓ shows the bar with the ring on play/pause, → walks the row to the next-episode control, OK clicks it.
    expect(netflixDriver.onAction('down', api, false)).toBe('ring');
    expect(netflixDriver.onAction('right', api, false)).toBe('ring');
    expect(netflixDriver.onAction('right', api, false)).toBe('ring');
    expect(api.focus.current()).toBe(next);
    expect(netflixDriver.onAction('ok', api, false)).toBe('player');

    expect(handler).not.toHaveBeenCalled();
    expect(guardState()).toEqual({ seenAt: null, uia: null, t: null, stopped: 0, panelStopped: 0, nextStopped: 1, volumeStopped: 0, timelineStopped: 0 });
    netflixDriver.onPause!(api);
  });

  it('ticket 13.7: OK of the driver on a speed is stopped and counted, so a live run never changes the speed of the account', () => {
    load(speedFixture, '/watch/1');
    const handler = vi.fn();
    document.addEventListener('click', handler);
    evaluate(guardExpression);
    const api = driverApi();

    expect(netflixDriver.onAction('down', api, false)).toBe('ring');
    expect(api.focus.current()!.getAttribute('data-uia')).toBe('playback-speed-item-active');
    expect(netflixDriver.onAction('ok', api, false)).toBe('panel');

    document.removeEventListener('click', handler);
    expect(handler).not.toHaveBeenCalled();
    expect(guardState()).toEqual({ seenAt: null, uia: null, t: null, stopped: 0, panelStopped: 1, nextStopped: 0, volumeStopped: 0, timelineStopped: 0 });
    netflixDriver.onPause!(api);
  });

  it('ticket 13.7: OK of the driver on an episode sends the pointer going down and the click, and the guard stops each of them before the page sees it', () => {
    load(episodesFixture, '/watch/1');
    const seen = vi.fn();
    const types = ['pointerdown', 'mousedown', 'click'];
    for (const type of types) document.addEventListener(type, seen);
    evaluate(guardExpression);
    const api = driverApi();

    expect(netflixDriver.onAction('down', api, false)).toBe('ring');
    expect(api.focus.current()!.getAttribute('data-uia')).toBe('episode-pane-item');
    expect(netflixDriver.onAction('ok', api, false)).toBe('panel');

    for (const type of types) document.removeEventListener(type, seen);
    expect(seen).not.toHaveBeenCalled();
    expect(guardState()).toMatchObject({ panelStopped: 3, nextStopped: 0 });
    netflixDriver.onPause!(api);
  });

  it('ticket 13.7: the guard put in twice leaves one set of listeners, so a press is counted once per event', () => {
    load(episodesFixture, '/watch/1');
    evaluate(guardExpression);
    evaluate(guardExpression);
    const api = driverApi();

    netflixDriver.onAction('down', api, false);
    netflixDriver.onAction('ok', api, false);

    expect(guardState()).toMatchObject({ panelStopped: 3 });
    netflixDriver.onPause!(api);
  });
});

describe('ticket 13.8: the guard and the volume and the timeline of the bar', () => {
  // A fresh driver module per test: the state of the bar and the panel is module state, and the tests before this block leave it behind.
  let driver: typeof netflixDriver;
  beforeEach(async () => {
    vi.resetModules();
    driver = (await import('./driver')).netflixDriver;
  });

  const timelineEvents = ['pointerdown', 'mousedown', 'click'];

  it('a click on the volume button (it toggles the mute) is stopped before the page and counted in `volumeStopped`', () => {
    load(volumeFixture, '/watch/1');
    const handler = vi.fn();
    document.addEventListener('click', handler);
    evaluate(guardExpression);

    document.querySelector<HTMLElement>('[data-uia^="control-volume-"]')!.click();

    document.removeEventListener('click', handler);
    expect(handler).not.toHaveBeenCalled();
    expect(guardState()).toMatchObject({ volumeStopped: 1, timelineStopped: 0, panelStopped: 0, nextStopped: 0 });
  });

  it('the pointer in the timeline (`pointerdown`, `mousedown`, `click`) is stopped and counted in `timelineStopped`', () => {
    load(barFixture, '/watch/1');
    const seen = vi.fn();
    for (const type of timelineEvents) document.addEventListener(type, seen);
    evaluate(guardExpression);
    const knob = document.querySelector<HTMLElement>('[data-uia="timeline-knob"]')!;

    knob.dispatchEvent(new MouseEvent('pointerdown', { bubbles: true, cancelable: true }));
    knob.dispatchEvent(new MouseEvent('mousedown', { bubbles: true, cancelable: true }));
    knob.click();

    for (const type of timelineEvents) document.removeEventListener(type, seen);
    expect(seen).not.toHaveBeenCalled();
    expect(guardState()).toMatchObject({ timelineStopped: 3, volumeStopped: 0, panelStopped: 0 });
  });

  it('the timeline keys of the driver are trusted keys and no pointer event, so the guard counts nothing', () => {
    load(barFixture, '/watch/1');
    const timeline = document.querySelector<HTMLElement>('[data-uia="timeline"]')!;
    timeline.getBoundingClientRect = () => rect(100, 850, 1700, 20);
    timeline.scrollIntoView = () => {};
    evaluate(guardExpression);
    const api = driverApi();

    expect(driver.onAction('down', api, false)).toBe('ring');
    expect(driver.onAction('up', api, false)).toBe('ring');
    expect(api.focus.current()).toBe(timeline);
    expect(driver.onAction('right', api, false)).toBe('player');
    expect(driver.onAction('left', api, false)).toBe('player');

    expect(api.trusted).toEqual(['ArrowRight', 'ArrowLeft']);
    expect(guardState()).toMatchObject({ timelineStopped: 0, volumeStopped: 0, panelStopped: 0, nextStopped: 0 });
    driver.onPause!(api);
  });

  it("the step on the slider is the product's own press and the guard lets it through (the step puts the volume back itself)", () => {
    load(volumeFixture, '/watch/1');
    const slider = document.querySelector<HTMLElement>('[data-uia="scrubber"]')!;
    slider.getBoundingClientRect = () => rect(1690, 587, 40, 176);
    document.querySelector<HTMLElement>('[data-uia="scrubber-rail"]')!.getBoundingClientRect = () => rect(1700, 600, 20, 150);
    const downs = vi.fn();
    slider.addEventListener('pointerdown', downs);
    const video = document.querySelector('video')!;
    video.volume = 0.5;
    evaluate(guardExpression);
    const api = driverApi();

    expect(driver.onAction('down', api, false)).toBe('ring');
    expect(api.focus.current()).toBe(slider);
    expect(driver.onAction('up', api, false)).toBe('panel');

    expect(downs).toHaveBeenCalledTimes(1);
    expect(guardState()).toMatchObject({ volumeStopped: 0, timelineStopped: 0, panelStopped: 0, nextStopped: 0 });
    driver.onPause!(api);
  });
});
