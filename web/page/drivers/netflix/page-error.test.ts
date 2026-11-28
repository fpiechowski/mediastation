// @vitest-environment jsdom
// `page-error` przez cały runtime, na fixture'ach. jsdom nie nawiguje, więc `location.replace` podaje okno testu, a dwa dokumenty
// to dwa `start` z tym samym `sessionStorage` i świeżym stanem modułu drivera, jak w produkcie po nawigacji.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { PAUSE_HOLD_MS } from '../../runtime/pause';
import { PAUSED_RELOAD_GUARD_MS } from '../../runtime/paused-reload';
import { start, type PageConfig, type PageRuntime, type PageWindow } from '../../runtime/runtime';
import { SCREEN_CHECK_MS, UNRECOGNIZED_AFTER_MS } from '../../runtime/screen';
import browseFixture from './fixtures/browse.html?raw';
import errorFixture from './fixtures/error.html?raw';
import limitFixture from './fixtures/limit.html?raw';
import watchFixture from './fixtures/watch.html?raw';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };
const KEY = 'ms-paused-reload';
const MAIN_ACTION = '.error-page--content--buttons button';
const LOADING = '<!doctype html><body><p></p></body>';
const ERROR_SCREEN = { name: 'error', root: true };
// Odtwarzacz bez `<video>`: test sam dokłada wideo, które rusza później.
const PLAYER = watchFixture.replace('<video></video>', '');

const rect = (left: number, top: number, width: number, height = 100) => ({ left, right: left + width, top, bottom: top + height, width, height }) as DOMRect;
const everything = () => [...document.querySelectorAll<HTMLElement>('*')];
const ringed = () => everything().filter((element) => element.style.getPropertyValue('box-shadow') !== '');
const mainAction = () => document.querySelector<HTMLElement>(MAIN_ACTION)!;

function load(html: string, path: string): void {
  document.documentElement.innerHTML = new DOMParser().parseFromString(html, 'text/html').documentElement.innerHTML;
  window.history.replaceState(null, '', path);
  for (const element of everything()) element.scrollIntoView = vi.fn();
  [...document.querySelectorAll('a, button, [role="button"]')].forEach((element, index) => {
    element.getBoundingClientRect = () => rect(20 + (index % 8) * 200, 300, 150, 40);
  });
}

// Poprzedni runtime musi zamilknąć, bo okno jest wspólne dla dokumentów.
const observers: MutationObserver[] = [];
const RealObserver = window.MutationObserver;
window.MutationObserver = class extends RealObserver {
  constructor(callback: MutationCallback) {
    super(callback);
    observers.push(this);
  }
};

type Listening = { addEventListener: (...args: never[]) => void; removeEventListener: (...args: never[]) => void };
type ListenerSpy = { mock: { calls: unknown[][] }; mockClear(): void };
const spies: Array<{ target: Listening; spy: ListenerSpy }> = [];

let runtime: PageRuntime;
let next = 0;
let sent: Array<{ type: string; id: unknown; payload: unknown }> = [];
let replace: ReturnType<typeof vi.fn<(path: string) => void>>;
let assign: ReturnType<typeof vi.fn<(path: string) => void>>;
let historyBack: ReturnType<typeof vi.fn<() => void>>;
// Co było uzbrojone w chwili `hello` tego dokumentu.
let armedAtHello: boolean[] = [];

function testWindow(storage: 'real' | 'throws' = 'real'): PageWindow {
  const location = {
    get pathname() {
      return window.location.pathname;
    },
    assign: (path: string) => assign(path),
    replace: (path: string) => replace(path),
  };
  const history = {
    get length() {
      return 2;
    },
    back: () => historyBack(),
  };
  const page: PageWindow = new Proxy(window as unknown as PageWindow, {
    get(target, key) {
      if (key === 'location') return location;
      if (key === 'history') return history;
      if (key === 'top') return page;
      if (key === 'sessionStorage' && storage === 'throws') throw new Error('SecurityError');
      const value = Reflect.get(target, key) as unknown;
      return typeof value === 'function' && key !== 'MutationObserver' ? (value as (...args: unknown[]) => unknown).bind(target) : value;
    },
  });
  return page;
}

const settle = async () => {
  await vi.advanceTimersByTimeAsync(SCREEN_CHECK_MS + 1);
};

const armed = () => spies.some(({ target, spy }) => target === (document as unknown as Listening) && spy.mock.calls.some(([type]) => type === 'playing'));

async function startRuntime(storage: 'real' | 'throws' = 'real'): Promise<void> {
  vi.resetModules();
  const { netflixDriver } = await import('./driver');
  (window as unknown as Record<string, unknown>).__msBridge = (json: string) => {
    const message = JSON.parse(json) as (typeof sent)[number];
    if (message.type === 'hello') armedAtHello.push(armed());
    sent.push(message);
  };
  runtime = start(config, testWindow(storage), { netflix: netflixDriver })!;
}

async function startOn(html: string, path: string, storage: 'real' | 'throws' = 'real'): Promise<void> {
  load(html, path);
  await startRuntime(storage);
  await settle();
}

/** Stary dokument znika: `pagehide`, a jego listenery, obserwatory i timery kończą się razem z nim. */
function leaveDocument(): void {
  window.dispatchEvent(new Event('pagehide'));
  for (const { target, spy } of spies) {
    for (const call of spy.mock.calls) (target.removeEventListener as (...args: unknown[]) => void)(...call);
    spy.mockClear();
  }
  for (const observer of observers.splice(0)) observer.disconnect();
  vi.clearAllTimers();
  sent = [];
  armedAtHello = [];
}

async function nextDocument(html: string, path: string): Promise<void> {
  leaveDocument();
  await startOn(html, path);
}

const press = (key: string) => runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: `a-${next++}`, payload: { key, repeat: false } }));
const trusted = () => sent.filter((message) => message.type === 'trustedKey');
const screens = () => sent.filter((message) => message.type === 'screen').map((message) => message.payload);

function back(): { handled: unknown } {
  const id = `b-${next++}`;
  runtime.deliver(JSON.stringify({ v: 1, type: 'back', id, payload: null }));
  return { handled: (sent.find((message) => message.type === 'backResult' && message.id === id)?.payload as { handled?: unknown } | undefined)?.handled };
}

/** Wideo, które gra albo stoi; `play` i `pause` jsdom nie są zaimplementowane. */
function addVideo(paused = false) {
  const video = document.createElement('video');
  let state = paused;
  Object.defineProperty(video, 'paused', { configurable: true, get: () => state });
  const pauseCall = vi.fn(() => {
    state = true;
  });
  const playCall = vi.fn(async () => {
    state = false;
  });
  video.pause = pauseCall;
  video.play = playCall;
  document.querySelector('[data-uia="watch-video"]')!.append(video);
  return { video, pauseCall, playCall, setPlaying: () => (state = false) };
}

const playing = (video: HTMLVideoElement) => video.dispatchEvent(new Event('playing'));

const seed = (mark: unknown) => window.sessionStorage.setItem(KEY, typeof mark === 'string' ? mark : JSON.stringify(mark));
const stored = () => JSON.parse(window.sessionStorage.getItem(KEY) ?? 'null') as unknown;

beforeEach(() => {
  vi.useFakeTimers();
  window.innerWidth = 1899;
  window.sessionStorage.clear();
  sent = [];
  armedAtHello = [];
  replace = vi.fn<(path: string) => void>();
  assign = vi.fn<(path: string) => void>();
  historyBack = vi.fn<() => void>();
  for (const target of [window, document] as unknown as Listening[]) spies.push({ target, spy: vi.spyOn(target, 'addEventListener') as never });
});

afterEach(() => {
  // Wpis historii z `assign` wróciłby Backiem na adres błędu bez znacznika.
  const assigned = assign.mock.calls.length;
  for (const { target, spy } of spies.splice(0)) {
    for (const call of spy.mock.calls) (target.removeEventListener as (...args: unknown[]) => void)(...call);
  }
  for (const observer of observers.splice(0)) observer.disconnect();
  vi.clearAllTimers();
  vi.useRealTimers();
  vi.restoreAllMocks();
  expect(assigned).toBe(0);
});

describe('błąd na `/watch/<id>`', () => {
  it('jeden reload na ten adres, `screen` idzie jak dotąd, a ring stoi na głównej akcji', async () => {
    await startOn(errorFixture, '/watch/1');

    expect(replace).toHaveBeenCalledExactlyOnceWith('/watch/1');
    expect(screens()).toEqual([ERROR_SCREEN]);
    expect(ringed()).toEqual([mainAction()]);
    expect(stored()).toMatchObject({ path: '/watch/1', pending: true });
  });

  it('adres z prefiksem języka: reload z prefiksem', async () => {
    await startOn(errorFixture, '/pl-pl/watch/81771640');

    expect(replace).toHaveBeenCalledExactlyOnceWith('/pl-pl/watch/81771640');
  });

  it('bez UI i bez komunikatów poza `hello` i `screen`', async () => {
    await startOn(errorFixture, '/watch/1');

    expect(sent.map((message) => message.type)).toEqual(['hello', 'screen']);
  });

  it('błąd narysowany w trakcie odtwarzania: reload bez dotykania wideo', async () => {
    await startOn(PLAYER, '/watch/1');
    const { pauseCall, playCall } = addVideo();
    replace.mockClear();

    document.querySelector('[data-uia="watch-video"]')!.insertAdjacentHTML('beforeend', '<div class="watch-video--error-view"><div class="error-page player"></div></div>');
    await settle();

    expect(replace).toHaveBeenCalledExactlyOnceWith('/watch/1');
    expect(pauseCall).not.toHaveBeenCalled();
    expect(playCall).not.toHaveBeenCalled();
  });
});

describe('nowy dokument po reloadzie', () => {
  async function reloaded(html = LOADING): Promise<void> {
    await startOn(errorFixture, '/watch/1');
    await nextDocument(html, '/watch/1');
  }

  it('znacznik zużyty przy starcie, a trzymanie uzbrojone przed `hello`, bez `<video>`', async () => {
    await reloaded();

    expect(armedAtHello).toEqual([true]);
    expect(stored()).toMatchObject({ path: '/watch/1', pending: false });
  });

  it('wideo, które ruszy, jest zatrzymywane, a `play()` nikt nie woła', async () => {
    await reloaded(PLAYER);

    const { video, pauseCall, playCall } = addVideo();
    playing(video);

    expect(pauseCall).toHaveBeenCalledTimes(1);
    expect(playCall).not.toHaveBeenCalled();
  });

  it('30 s liczy się od pierwszego wideo: po długim ładowaniu wideo dalej stoi, a po końcu trzymania nic go nie rusza', async () => {
    await reloaded(PLAYER);
    await vi.advanceTimersByTimeAsync(PAUSE_HOLD_MS + 60_000);

    const { video, pauseCall, playCall, setPlaying } = addVideo();
    playing(video);
    expect(pauseCall).toHaveBeenCalledTimes(1);

    await vi.advanceTimersByTimeAsync(PAUSE_HOLD_MS - 1000);
    setPlaying();
    playing(video);
    expect(pauseCall).toHaveBeenCalledTimes(2);

    await vi.advanceTimersByTimeAsync(2000);
    expect(video.paused).toBe(true);
    expect(playCall).not.toHaveBeenCalled();
  });

  it('następny dokument: bez trzymania, wideo gra', async () => {
    await reloaded(PLAYER);
    await nextDocument(PLAYER, '/watch/1');

    const { video, pauseCall } = addVideo();
    playing(video);
    await vi.advanceTimersByTimeAsync(1000);

    expect(armedAtHello).toEqual([false]);
    expect(pauseCall).not.toHaveBeenCalled();
  });

  it('`pagehide` starego dokumentu nie kasuje znacznika', async () => {
    await startOn(errorFixture, '/watch/1');
    window.dispatchEvent(new Event('pagehide'));

    expect(stored()).toMatchObject({ pending: true });
  });
});

describe('OK po reloadzie', () => {
  async function standing() {
    await startOn(errorFixture, '/watch/1');
    await nextDocument(PLAYER, '/watch/1');
    const video = addVideo();
    playing(video.video);
    return video;
  }

  it('w trakcie trzymania: `play()` bez `trustedKey`, a wideo już nie jest zatrzymywane', async () => {
    const { video, pauseCall, playCall } = await standing();

    press('ok');
    await settle();
    playing(video);
    await vi.advanceTimersByTimeAsync(1000);

    expect(playCall).toHaveBeenCalledTimes(1);
    expect(trusted()).toEqual([]);
    expect(pauseCall).toHaveBeenCalledTimes(1);
    expect(video.paused).toBe(false);
  });

  it('po końcu trzymania: `play()` bez `trustedKey`', async () => {
    const { playCall } = await standing();
    await vi.advanceTimersByTimeAsync(PAUSE_HOLD_MS + 1000);

    press('ok');
    await settle();

    expect(playCall).toHaveBeenCalledTimes(1);
    expect(trusted()).toEqual([]);
  });
});

describe('błąd w `Background`', () => {
  it('ten sam reload, a `pause` po `hello` nowego dokumentu odpowiada od razu i odcinek stoi', async () => {
    await startOn(errorFixture, '/watch/1');
    expect(replace).toHaveBeenCalledExactlyOnceWith('/watch/1');
    await nextDocument(PLAYER, '/watch/1');
    const { video, pauseCall } = addVideo();

    runtime.deliver(JSON.stringify({ v: 1, type: 'pause', id: 'p-1', payload: null }));

    expect(sent.find((message) => message.type === 'pauseResult')?.payload).toMatchObject({ paused: true });
    expect(pauseCall).toHaveBeenCalledTimes(1);
    expect(video.paused).toBe(true);
  });
});

describe('blokada 10 min', () => {
  it('drugi błąd tego adresu w tym samym dokumencie: bez reloadu, ring na głównej akcji', async () => {
    await startOn(watchFixture, '/watch/1');
    const view = document.querySelector('[data-uia="watch-video"]')!;
    const drawError = async () => {
      const error = new DOMParser().parseFromString(errorFixture, 'text/html').querySelector('.watch-video--error-view')!;
      view.append(error);
      error.querySelector<HTMLElement>(MAIN_ACTION)!.getBoundingClientRect = () => rect(20, 300, 150, 40);
      error.querySelector<HTMLElement>(MAIN_ACTION)!.scrollIntoView = vi.fn();
      await settle();
      return error;
    };

    (await drawError()).remove();
    await settle();
    expect(replace).toHaveBeenCalledTimes(1);

    await drawError();

    expect(replace).toHaveBeenCalledTimes(1);
    expect(screens()).toEqual([{ name: 'watch', root: false }, ERROR_SCREEN, { name: 'watch', root: false }, ERROR_SCREEN]);
    expect(ringed()).toEqual([mainAction()]);
  });

  it('drugi błąd w nowym dokumencie: bez reloadu, ring na głównej akcji, a znacznik nie przedłuża blokady', async () => {
    await startOn(errorFixture, '/watch/1');
    const { at } = stored() as { at: number };
    await vi.advanceTimersByTimeAsync(1000);
    replace.mockClear();

    await nextDocument(errorFixture, '/watch/1');

    expect(replace).not.toHaveBeenCalled();
    expect(screens()).toEqual([ERROR_SCREEN]);
    expect(ringed()).toEqual([mainAction()]);
    expect(stored()).toEqual({ path: '/watch/1', at, pending: false });
  });

  it('błąd po 10 min: znów jeden reload', async () => {
    seed({ path: '/watch/1', at: Date.now() - PAUSED_RELOAD_GUARD_MS, pending: false });

    await startOn(errorFixture, '/watch/1');

    expect(replace).toHaveBeenCalledExactlyOnceWith('/watch/1');
  });

  it('tuż przed końcem 10 min: bez reloadu', async () => {
    seed({ path: '/watch/1', at: Date.now() - PAUSED_RELOAD_GUARD_MS + SCREEN_CHECK_MS + 2, pending: false });

    await startOn(errorFixture, '/watch/1');

    expect(replace).not.toHaveBeenCalled();
  });

  it('inny tytuł: reload mimo świeżego znacznika', async () => {
    seed({ path: '/watch/1', at: Date.now(), pending: false });

    await startOn(errorFixture, '/watch/2');

    expect(replace).toHaveBeenCalledExactlyOnceWith('/watch/2');
  });

  it('powrót z bfcache: `resend` idzie przez tę samą regułę', async () => {
    await startOn(errorFixture, '/watch/1');
    expect(replace).toHaveBeenCalledTimes(1);

    window.dispatchEvent(Object.assign(new Event('pageshow'), { persisted: true }));
    expect(replace).toHaveBeenCalledTimes(1);
    expect(screens()).toEqual([ERROR_SCREEN, ERROR_SCREEN]);

    vi.setSystemTime(Date.now() + PAUSED_RELOAD_GUARD_MS);
    window.dispatchEvent(Object.assign(new Event('pageshow'), { persisted: true }));
    expect(replace).toHaveBeenCalledTimes(2);
  });
});

describe('bez reloadu', () => {
  it('ekran limitu na `/watch/<id>`', async () => {
    await startOn(limitFixture, '/watch/1');

    expect(screens()).toEqual([{ name: 'limit', root: true }]);
    expect(replace).not.toHaveBeenCalled();
    expect(window.sessionStorage.getItem(KEY)).toBeNull();
  });

  it('limit w widoku błędu', async () => {
    await startOn('<!doctype html><body><div class="error-page player"><h1>Zbyt wiele osób korzysta teraz z Twojego konta.</h1></div></body>', '/watch/1');

    expect(screens()).toEqual([{ name: 'limit', root: true }]);
    expect(replace).not.toHaveBeenCalled();
  });

  it.each(['/browse', '/pl/browse', '/watch', '/watch/', '/watch/abc', '/title/1', '/watchlist/1'])('`error` na %s', async (path) => {
    await startOn(errorFixture, path);

    expect(screens()).toEqual([ERROR_SCREEN]);
    expect(replace).not.toHaveBeenCalled();
    expect(window.sessionStorage.getItem(KEY)).toBeNull();
  });

  it('`error` z terminu na `/watch/<id>`, bez elementu błędu', async () => {
    await startOn(LOADING, '/watch/1');
    await vi.advanceTimersByTimeAsync(UNRECOGNIZED_AFTER_MS + SCREEN_CHECK_MS);

    expect(screens()).toEqual([ERROR_SCREEN]);
    expect(replace).not.toHaveBeenCalled();
    expect(window.sessionStorage.getItem(KEY)).toBeNull();
  });

  it('`browse`: reguła dotyczy tylko `error`', async () => {
    await startOn(browseFixture, '/browse');

    expect(replace).not.toHaveBeenCalled();
  });

  it('dostęp do `sessionStorage` rzuca: `error` i ring zostają, a wyjątek nie wychodzi na stronę', async () => {
    await startOn(errorFixture, '/watch/1', 'throws');

    expect(replace).not.toHaveBeenCalled();
    expect(screens()).toEqual([ERROR_SCREEN]);
    expect(ringed()).toEqual([mainAction()]);
  });

  it('zapis do `sessionStorage` rzuca: `error` i ring zostają', async () => {
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('QuotaExceededError');
    });

    await startOn(errorFixture, '/watch/1');

    expect(replace).not.toHaveBeenCalled();
    expect(ringed()).toEqual([mainAction()]);
  });
});

describe('zły znacznik', () => {
  it.each(['{nie json', 'null', '[]', '{"path":1,"at":0,"pending":true}', '{"path":"/watch/1","pending":true}'])('%s: bez trzymania, a błąd przeładowuje', async (raw) => {
    seed(raw);

    await startOn(errorFixture, '/watch/1');

    expect(armedAtHello).toEqual([false]);
    expect(replace).toHaveBeenCalledExactlyOnceWith('/watch/1');
  });
});

describe('wyjście przed zatwierdzeniem nowego dokumentu', () => {
  it('Back: `handled:false`, bez nawigacji poza reloadem, a nowy dokument i tak stoi', async () => {
    await startOn(errorFixture, '/watch/1');

    expect(back()).toEqual({ handled: false });
    expect(historyBack).not.toHaveBeenCalled();
    expect(replace).toHaveBeenCalledTimes(1);

    await nextDocument(PLAYER, '/watch/1');
    const { video, pauseCall } = addVideo();
    playing(video);

    expect(pauseCall).toHaveBeenCalledTimes(1);
  });

  it('Home: `pause` na ekranie błędu odpowiada jak dotąd, a nowy dokument i tak stoi', async () => {
    await startOn(errorFixture, '/watch/1');

    runtime.deliver(JSON.stringify({ v: 1, type: 'pause', id: 'p-1', payload: null }));
    expect(sent.find((message) => message.type === 'pauseResult')?.payload).toEqual({ paused: true, position: null });

    await nextDocument(PLAYER, '/watch/1');
    const { video, pauseCall } = addVideo();
    playing(video);

    expect(pauseCall).toHaveBeenCalledTimes(1);
  });
});
