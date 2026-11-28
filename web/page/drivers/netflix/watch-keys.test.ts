// @vitest-environment jsdom
// Klawisze na `watch` przez cały runtime, na fixture'ach: prawdziwy `deliver`, driver i koperta z bindingu.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { start, type PageConfig, type PageRuntime, type PageWindow } from '../../runtime/runtime';
import { SCREEN_CHECK_MS, UNRECOGNIZED_AFTER_MS } from '../../runtime/screen';
import browseFixture from './fixtures/browse.html?raw';
import errorFixture from './fixtures/error.html?raw';
import limitFixture from './fixtures/limit.html?raw';
import modalFixture from './fixtures/modal.html?raw';
import profilesFixture from './fixtures/profiles.html?raw';
import searchFixture from './fixtures/search.html?raw';
import titleFixture from './fixtures/title.html?raw';
import watchFixture from './fixtures/watch.html?raw';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };
const KEYS = ['up', 'down', 'left', 'right', 'ok'] as const;
const WATCH_VIEW = '[data-uia="watch-video"]';
const LOADING = '<!doctype html><body><p></p></body>';

const rect = (left: number, top: number, width: number, height = 100) => ({ left, right: left + width, top, bottom: top + height, width, height }) as DOMRect;
const everything = () => [...document.querySelectorAll<HTMLElement>('*')];
const ringed = () => everything().filter((element) => element.style.getPropertyValue('box-shadow') !== '');

function layout(): void {
  for (const element of everything()) element.scrollIntoView = vi.fn();
  [...document.querySelectorAll('a, button, [role="button"]')].forEach((element, index) => {
    element.getBoundingClientRect = () => rect(20 + (index % 8) * 200, 300, 150, 40);
  });
  // jsdom daje `paused: true`, a OK → `Space` dotyczy grającego wideo; zatrzymane ma własne przypadki.
  for (const video of document.querySelectorAll('video')) setPaused(video, false);
}

function setPaused(video: HTMLVideoElement, paused: boolean): void {
  Object.defineProperty(video, 'paused', { configurable: true, value: paused });
}

function load(html: string, path: string): void {
  document.documentElement.innerHTML = new DOMParser().parseFromString(html, 'text/html').documentElement.innerHTML;
  window.history.replaceState(null, '', path);
  layout();
}

// Poprzedni runtime musi zamilknąć, bo okno jest wspólne dla testów.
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

let runtime: PageRuntime;
let next = 0;
let clicks: EventTarget[] = [];
let sent: Array<{ v: number; type: string; id: unknown; payload: unknown }> = [];

const countClick = (event: Event) => {
  event.preventDefault();
  clicks.push(event.target!);
};

/** Prawdziwe okno; funkcje okna muszą dostać prawdziwe `this`. */
function testWindow(): PageWindow {
  const page: PageWindow = new Proxy(window as unknown as PageWindow, {
    get(target, key) {
      if (key === 'top') return page;
      const value = Reflect.get(target, key) as unknown;
      return typeof value === 'function' && key !== 'MutationObserver' ? (value as (...args: unknown[]) => unknown).bind(target) : value;
    },
  });
  return page;
}

const settle = async () => {
  await vi.advanceTimersByTimeAsync(SCREEN_CHECK_MS + 1);
};

async function startRuntime(pageConfig: PageConfig = config): Promise<void> {
  vi.resetModules();
  const { netflixDriver } = await import('./driver');
  (window as unknown as Record<string, unknown>).__msBridge = (json: string) => sent.push(JSON.parse(json) as (typeof sent)[number]);
  runtime = start(pageConfig, testWindow(), { netflix: netflixDriver })!;
  await settle();
}

async function startOn(html: string, path: string): Promise<void> {
  load(html, path);
  await startRuntime();
}

const press = (key: string) => runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: `a-${next++}`, payload: { key, repeat: false } }));
const trusted = () => sent.filter((message) => message.type === 'trustedKey');

beforeEach(() => {
  vi.useFakeTimers();
  window.innerWidth = 1899;
  document.defaultView!.localStorage.clear();
  // jsdom nie nawiguje, więc znacznik przeładowania przeżyłby do następnego testu i uzbroił trzymanie.
  document.defaultView!.sessionStorage.clear();
  clicks = [];
  sent = [];
  document.addEventListener('click', countClick);
  for (const target of [window, document] as unknown as Listening[]) spies.push({ target, spy: vi.spyOn(target, 'addEventListener') as never });
});

afterEach(() => {
  for (const { target, spy } of spies.splice(0)) {
    for (const call of spy.mock.calls) (target.removeEventListener as (...args: unknown[]) => void)(...call);
  }
  document.removeEventListener('click', countClick);
  for (const observer of observers.splice(0)) observer.disconnect();
  vi.useRealTimers();
  vi.restoreAllMocks();
});

describe('`watch` z widokiem odtwarzacza', () => {
  it.each([
    ['ok', 'Space'],
    ['left', 'ArrowLeft'],
    ['right', 'ArrowRight'],
  ])('%s: jeden `trustedKey` %s z `id: null`, bez kliku i bez ringu', async (key, expected) => {
    await startOn(watchFixture, '/watch/1');
    expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'watch', root: false } });

    expect(press(key)).toBe('handled');

    expect(trusted()).toEqual([{ v: 1, type: 'trustedKey', id: null, payload: { key: expected } }]);
    expect(clicks).toEqual([]);
    expect(ringed()).toEqual([]);
  });

  describe('OK na zatrzymanym wideo', () => {
    const video = () => document.querySelector('video')!;

    it('`play()`, bez `trustedKey`, kliku i ringu', async () => {
      await startOn(watchFixture, '/watch/1');
      setPaused(video(), true);
      const play = vi.spyOn(video(), 'play').mockResolvedValue();

      expect(press('ok')).toBe('handled');

      expect(play).toHaveBeenCalledTimes(1);
      expect(trusted()).toEqual([]);
      expect(clicks).toEqual([]);
      expect(ringed()).toEqual([]);
    });

    it('odrzucone `play()`: wynik to `handled`, a OK idzie jednym `Space`', async () => {
      await startOn(watchFixture, '/watch/1');
      setPaused(video(), true);
      vi.spyOn(video(), 'play').mockRejectedValue(new Error('NotAllowedError'));

      expect(press('ok')).toBe('handled');
      expect(trusted()).toEqual([]);

      await vi.advanceTimersByTimeAsync(0);

      expect(trusted()).toEqual([{ v: 1, type: 'trustedKey', id: null, payload: { key: 'Space' } }]);
    });

    it('`play()` przerwane przez `pause()`: bez `Space`, bo cofnąłby decyzję użytkownika', async () => {
      await startOn(watchFixture, '/watch/1');
      setPaused(video(), true);
      vi.spyOn(video(), 'play').mockRejectedValue(new DOMException('interrupted', 'AbortError'));

      expect(press('ok')).toBe('handled');
      await vi.advanceTimersByTimeAsync(0);

      expect(trusted()).toEqual([]);
    });

    it('`ended`: `Space` jak dotąd, bez `play()`', async () => {
      await startOn(watchFixture, '/watch/1');
      setPaused(video(), true);
      Object.defineProperty(video(), 'ended', { configurable: true, value: true });
      const play = vi.spyOn(video(), 'play').mockResolvedValue();

      press('ok');

      expect(play).not.toHaveBeenCalled();
      expect(trusted().map((message) => message.payload)).toEqual([{ key: 'Space' }]);
    });

    it('grające: `Space`, bez `play()`', async () => {
      await startOn(watchFixture, '/watch/1');
      const play = vi.spyOn(video(), 'play').mockResolvedValue();

      press('ok');

      expect(play).not.toHaveBeenCalled();
      expect(trusted().map((message) => message.payload)).toEqual([{ key: 'Space' }]);
    });

    it.each(['left', 'right'])('%s na pauzie: klawisz jak dotąd, bez `play()`', async (key) => {
      await startOn(watchFixture, '/watch/1');
      setPaused(video(), true);
      const play = vi.spyOn(video(), 'play').mockResolvedValue();

      press(key);

      expect(play).not.toHaveBeenCalled();
      expect(trusted()).toHaveLength(1);
    });

    it('bez `<video>` w widoku odtwarzacza: `Space` jak dotąd', async () => {
      await startOn(watchFixture, '/watch/1');
      video().remove();

      press('ok');

      expect(trusted().map((message) => message.payload)).toEqual([{ key: 'Space' }]);
    });
  });

  describe('`pause` z hosta na `/watch`', () => {
    const pause = (id: string) => runtime.deliver(JSON.stringify({ v: 1, type: 'pause', id, payload: null }));
    const answers = () => sent.filter((message) => message.type === 'pauseResult');

    it('wideo jeszcze nie ma: odpowiedź od razu, a wideo, które ruszy, stoi, dopóki OK go nie wznowi', async () => {
      await startOn(LOADING, '/watch/1');

      expect(pause('p-1')).toBe('handled');
      expect(answers()).toEqual([{ v: 1, type: 'pauseResult', id: 'p-1', payload: { paused: true, position: null } }]);

      document.body.innerHTML = watchFixture.slice(watchFixture.indexOf('<body>') + 6);
      const video = document.querySelector('video')!;
      setPaused(video, false);
      const stop = vi.spyOn(video, 'pause').mockImplementation(() => setPaused(video, true));
      video.dispatchEvent(new Event('playing'));
      expect(stop).toHaveBeenCalledTimes(1);

      await settle();
      const play = vi.spyOn(video, 'play').mockImplementation(async () => setPaused(video, false));
      expect(press('ok')).toBe('handled');

      expect(play).toHaveBeenCalledTimes(1);
      expect(trusted()).toEqual([]);
      await vi.advanceTimersByTimeAsync(1000);
      expect(stop).toHaveBeenCalledTimes(1);
    });

    it('poza `/watch`: `paused: true`, a trzymanie nie rusza podglądu, więc gra dalej', async () => {
      await startOn(browseFixture, '/browse');

      pause('p-1');
      expect(answers()[0]!.payload).toEqual({ paused: true, position: null });

      const preview = document.createElement('video');
      setPaused(preview, false);
      const stop = vi.spyOn(preview, 'pause');
      document.body.append(preview);
      await vi.advanceTimersByTimeAsync(1000);

      expect(stop).not.toHaveBeenCalled();
    });

    it('na `/browse` z grającym podglądem: podgląd stoi, ale `position: null`, bo to nie treść', async () => {
      await startOn(browseFixture, '/browse');
      const preview = document.createElement('video');
      setPaused(preview, false);
      Object.defineProperty(preview, 'currentTime', { configurable: true, value: 12.5 });
      const stop = vi.spyOn(preview, 'pause').mockImplementation(() => setPaused(preview, true));
      document.body.append(preview);

      pause('p-1');

      expect(answers()).toEqual([{ v: 1, type: 'pauseResult', id: 'p-1', payload: { paused: true, position: null } }]);
      expect(stop).toHaveBeenCalledTimes(1);
    });
  });

  it('adres z prefiksem języka: tak samo', async () => {
    await startOn(watchFixture, '/pl-pl/watch/1');

    press('ok');

    expect(trusted().map((message) => message.payload)).toEqual([{ key: 'Space' }]);
  });

  it('kolejne `action right`: po jednym `trustedKey` na każdą', async () => {
    await startOn(watchFixture, '/watch/1');

    for (let i = 0; i < 8; i++) expect(press('right')).toBe('handled');

    expect(trusted().map((message) => message.payload)).toEqual(Array.from({ length: 8 }, () => ({ key: 'ArrowRight' })));
    expect(ringed()).toEqual([]);
  });

  it('up: nic, 0 `trustedKey`, 0 ruchu ringu, 0 klików (W2)', async () => {
    await startOn(watchFixture, '/watch/1');

    expect(press('up')).toBe('handled');

    expect(trusted()).toEqual([]);
    expect(ringed()).toEqual([]);
    expect(clicks).toEqual([]);
  });

  it('down: the control bar with the ring on play/pause, no click, 0 `trustedKey` (W1, ticket 13.6)', async () => {
    await startOn(watchFixture, '/watch/1');

    expect(press('down')).toBe('handled');

    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
    expect(ringed()).toEqual([document.querySelector('[data-uia^="control-play-pause-"]')]);
    expect(sent.at(-1)!.payload).toEqual({ target: 'ring' });
  });

  it('ring, który przeszedł na `watch` z poprzedniego ekranu, stoi w miejscu', async () => {
    await startOn(browseFixture, '/browse');
    press('down');
    const [card] = ringed();
    expect(card).toBeDefined();
    const view = document.createElement('div');
    view.setAttribute('data-uia', 'watch-video');
    document.body.append(view);
    window.history.replaceState(null, '', '/watch/1');
    await settle();
    expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'watch', root: false } });

    // Not ↓: it shows the control bar and takes the ring to it (13.6).
    for (const key of KEYS.filter((other) => other !== 'down')) press(key);

    expect(ringed()).toEqual([card]);
    expect(clicks).toEqual([]);
    expect(trusted().map((message) => message.payload)).toEqual([{ key: 'ArrowLeft' }, { key: 'ArrowRight' }, { key: 'Space' }]);
  });

  it('surowy klawisz dochodzi do strony, bo zaufany idzie tą samą drogą', async () => {
    await startOn(watchFixture, '/watch/1');
    const seen: string[] = [];
    document.addEventListener('keydown', (event) => seen.push(event.key));

    const raw = new KeyboardEvent('keydown', { key: ' ', bubbles: true, cancelable: true });
    document.body.dispatchEvent(raw);

    expect(raw.defaultPrevented).toBe(false);
    expect(seen).toEqual([' ']);
  });
});

describe('`/watch` przed `WATCH_VIEW`, `recognizeScreen` `null`', () => {
  it.each(KEYS)('świeży dokument, %s: 0 `trustedKey`, 0 ruchu ringu', async (key) => {
    await startOn(LOADING, '/watch/1');

    expect(press(key)).toBe('handled');

    expect(trusted()).toEqual([]);
    expect(ringed()).toEqual([]);
    expect(clicks).toEqual([]);
  });

  it.each(KEYS)('`reported` `browse`, start tytułu w tym samym dokumencie, %s: 0 `trustedKey`, ring stoi', async (key) => {
    await startOn(browseFixture, '/browse');
    press('down');
    const ring = ringed();
    expect(ring).toHaveLength(1);
    window.history.replaceState(null, '', '/watch/1');
    await settle();
    clicks = [];

    press(key);

    expect(trusted()).toEqual([]);
    expect(ringed()).toEqual(ring);
    expect(clicks).toEqual([]);
  });

  // Tu `watch` musi iść po `soleTargets`: kafelki wybranego profilu jeszcze są, a klawisz ma je dalej obsługiwać.
  it('`reported` `profiles`, kafelki jeszcze w DOM: OK klika kafelek z ringiem, 0 `trustedKey`', async () => {
    await startOn(profilesFixture, '/browse');
    expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'profiles', root: true } });
    const ring = ringed();
    expect(ring).toHaveLength(1);
    for (const gate of document.querySelectorAll('[data-uia="profile-gate-screen"], [data-uia="profile-selector"]')) gate.removeAttribute('data-uia');
    window.history.replaceState(null, '', '/watch/1');

    press('ok');

    expect(clicks).toEqual(ring);
    expect(trusted()).toEqual([]);
  });

  it('znika widok odtwarzacza: klawisz nie idzie do hosta', async () => {
    await startOn(watchFixture, '/watch/1');
    document.querySelector(WATCH_VIEW)!.remove();

    press('ok');
    press('right');

    expect(trusted()).toEqual([]);
  });
});

describe('`limit` i `error` na `/watch`: jak dotąd', () => {
  it.each([
    ['fixture `error`', errorFixture],
    ['fixture `limit`', limitFixture],
  ])('%s: ring na głównej akcji, OK ją klika, 0 `trustedKey`', async (_name, html) => {
    await startOn(html, '/watch/1');
    const ring = ringed();
    expect(ring).toHaveLength(1);

    for (const key of ['left', 'right', 'up', 'down']) press(key);
    expect(ringed()).toEqual(ring);
    expect(clicks).toEqual([]);

    press('ok');

    expect(clicks).toEqual(ring);
    expect(trusted()).toEqual([]);
  });

  it('`reported` `error` bez widoku odtwarzacza, po terminie: 0 `trustedKey`', async () => {
    await startOn(LOADING, '/watch/1');
    await vi.advanceTimersByTimeAsync(UNRECOGNIZED_AFTER_MS + SCREEN_CHECK_MS);
    expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'error', root: true } });

    for (const key of KEYS) press(key);

    expect(trusted()).toEqual([]);
  });

  it('`reported` `limit`, tekst limitu zniknął, przycisk został: ring na nim, OK go klika, 0 `trustedKey`', async () => {
    await startOn(limitFixture, '/watch/1');
    expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'limit', root: true } });
    const [button] = ringed();
    expect(button).toBeDefined();
    document.body.replaceChildren(button!);
    await settle();
    const { netflixDriver } = await import('./driver');
    expect(netflixDriver.recognizeScreen({ document, location: window.location })).toBeNull();
    expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'limit', root: true } });

    expect(ringed()).toEqual([button]);
    press('ok');

    expect(clicks).toEqual([button]);
    expect(trusted()).toEqual([]);
  });
});

describe('inne ekrany: 0 `trustedKey`', () => {
  it.each([
    ['browse', browseFixture, '/browse'],
    ['modal', modalFixture, '/browse'],
    ['title', titleFixture, '/title/1'],
    ['search', searchFixture, '/search'],
    ['profiles', profilesFixture, '/browse'],
  ])('%s', async (_name, html, path) => {
    await startOn(html, path);

    for (const key of KEYS) expect(press(key)).toBe('handled');

    expect(trusted()).toEqual([]);
  });
});

describe('usługa bez drivera', () => {
  it('na `/watch`: wpis w konsoli, 0 `trustedKey`', async () => {
    load(watchFixture, '/watch/1');
    const info = vi.spyOn(console, 'info').mockImplementation(() => {});
    await startRuntime({ ...config, service: 'browserhost-sample' });

    for (const key of KEYS) expect(press(key)).toBe('handled');

    expect(info).toHaveBeenCalledTimes(KEYS.length);
    expect(trusted()).toEqual([]);
  });
});
