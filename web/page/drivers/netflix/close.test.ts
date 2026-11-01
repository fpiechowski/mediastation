// @vitest-environment jsdom
// `prepareClose` przez cały runtime, na fixture'ach. jsdom nie nawiguje, więc `location.assign` podaje okno testu, a dwa dokumenty
// to dwa `start` z tym samym `sessionStorage` i świeżym stanem modułu drivera, jak w produkcie po nawigacji.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { start, type PageConfig, type PageRuntime, type PageWindow } from '../../runtime/runtime';
import { SCREEN_CHECK_MS, UNRECOGNIZED_AFTER_MS } from '../../runtime/screen';
import browseFixture from './fixtures/browse.html?raw';
import errorFixture from './fixtures/error.html?raw';
import limitFixture from './fixtures/limit.html?raw';
import loginFixture from './fixtures/login.html?raw';
import profilesFixture from './fixtures/profiles.html?raw';
import searchFixture from './fixtures/search.html?raw';
import titleFixture from './fixtures/title.html?raw';
import watchFixture from './fixtures/watch.html?raw';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };
const ID = 'abc-c20';
const TILE = 'button[data-uia^="profile-selector+tile-"]';

const everything = () => [...document.querySelectorAll<HTMLElement>('*')];

function load(html: string, path: string): void {
  document.documentElement.innerHTML = new DOMParser().parseFromString(html, 'text/html').documentElement.innerHTML;
  window.history.replaceState(null, '', path);
  for (const element of everything()) element.scrollIntoView = vi.fn();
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
let sent: Array<{ type: string; id: unknown; payload: unknown }> = [];
let assign: ReturnType<typeof vi.fn<(path: string) => void>>;
let replace: ReturnType<typeof vi.fn<(path: string) => void>>;
let assignedWithMark: unknown[] = [];

function testWindow(storage: 'real' | 'throws' | 'full' = 'real'): PageWindow {
  const location = {
    get pathname() {
      return window.location.pathname;
    },
    assign: (path: string) => {
      assignedWithMark.push(window.sessionStorage.getItem('ms-close-ready'));
      assign(path);
    },
    replace: (path: string) => replace(path),
  };
  const history = { length: 2, back: () => {} };
  const full = { getItem: () => null, setItem: () => { throw new Error('QuotaExceededError'); } };
  const page: PageWindow = new Proxy(window as unknown as PageWindow, {
    get(target, key) {
      if (key === 'location') return location;
      if (key === 'history') return history;
      if (key === 'top') return page;
      if (key === 'sessionStorage' && storage === 'throws') throw new Error('SecurityError');
      if (key === 'sessionStorage' && storage === 'full') return full;
      const value = Reflect.get(target, key) as unknown;
      return typeof value === 'function' && key !== 'MutationObserver' ? (value as (...args: unknown[]) => unknown).bind(target) : value;
    },
  });
  return page;
}

const settle = async () => {
  await vi.advanceTimersByTimeAsync(SCREEN_CHECK_MS + 1);
};

async function startOn(html: string, path: string, storage: 'real' | 'throws' | 'full' = 'real'): Promise<void> {
  load(html, path);
  vi.resetModules();
  const { netflixDriver } = await import('./driver');
  (window as unknown as Record<string, unknown>).__msBridge = (json: string) => void sent.push(JSON.parse(json) as (typeof sent)[number]);
  runtime = start(config, testWindow(storage), { netflix: netflixDriver })!;
  await settle();
}

function leaveDocument(): void {
  window.dispatchEvent(new Event('pagehide'));
  for (const { target, spy } of spies) {
    for (const call of spy.mock.calls) (target.removeEventListener as (...args: unknown[]) => void)(...call);
    spy.mockClear();
  }
  for (const observer of observers.splice(0)) observer.disconnect();
  vi.clearAllTimers();
  sent = [];
}

async function nextDocument(html: string, path: string): Promise<void> {
  leaveDocument();
  await startOn(html, path);
}

const prepareClose = (id = ID) => runtime.deliver(JSON.stringify({ v: 1, type: 'prepareClose', id, payload: null }));
const types = () => sent.map((message) => message.type);
const closeReady = () => sent.filter((message) => message.type === 'closeReady');

beforeEach(() => {
  vi.useFakeTimers();
  window.innerWidth = 1899;
  window.sessionStorage.clear();
  sent = [];
  assignedWithMark = [];
  assign = vi.fn<(path: string) => void>();
  replace = vi.fn<(path: string) => void>();
  for (const target of [window, document] as unknown as Listening[]) spies.push({ target, spy: vi.spyOn(target, 'addEventListener') as never });
});

afterEach(() => {
  for (const { target, spy } of spies.splice(0)) {
    for (const call of spy.mock.calls) (target.removeEventListener as (...args: unknown[]) => void)(...call);
  }
  for (const observer of observers.splice(0)) observer.disconnect();
  vi.clearAllTimers();
  vi.useRealTimers();
  vi.restoreAllMocks();
});

describe('zamknięcie z `/watch`', () => {
  it.each(['/watch/1', '/pl/watch/1'])('%s: znacznik przed przejściem na `/browse`, a stary dokument nie odpowiada', async (path) => {
    await startOn(watchFixture, path);
    sent = [];

    expect(prepareClose()).toBe('handled');

    expect(assign).toHaveBeenCalledExactlyOnceWith('/browse');
    expect(assignedWithMark).toEqual([JSON.stringify({ id: ID })]);
    expect(replace).not.toHaveBeenCalled();
    expect(closeReady()).toEqual([]);
    await vi.advanceTimersByTimeAsync(5_000);
    expect(closeReady()).toEqual([]);
  });

  it('nowy dokument: `hello`, pierwszy `screen`, `closeReady` z tym samym `id` i `payload: null`', async () => {
    await startOn(watchFixture, '/watch/1');
    prepareClose();

    await nextDocument(browseFixture, '/browse');

    expect(types().filter((type) => ['hello', 'screen', 'closeReady'].includes(type))).toEqual(['hello', 'screen', 'closeReady']);
    expect(closeReady()).toEqual([{ v: 1, type: 'closeReady', id: ID, payload: null }]);
    expect(sent.find((message) => message.type === 'screen')?.payload).toEqual({ name: 'browse', root: true });
  });

  it('dokument z odpowiedzią do wysłania rozpoznaje ekran przy mutacji, bez czekania na timer', async () => {
    await startOn(watchFixture, '/watch/1');
    prepareClose();
    leaveDocument();

    // Dokument dopiero się ładuje: pusta strona, a rzędy i `nav-home` dochodzą później, jak na żywo.
    load('<!doctype html><body><p></p></body>', '/browse');
    vi.resetModules();
    const { netflixDriver } = await import('./driver');
    runtime = start(config, testWindow(), { netflix: netflixDriver })!;
    expect(types()).toEqual(['hello']);

    document.body.innerHTML = new DOMParser().parseFromString(browseFixture, 'text/html').body.innerHTML;
    await Promise.resolve();

    expect(types().filter((type) => ['hello', 'screen', 'closeReady'].includes(type))).toEqual(['hello', 'screen', 'closeReady']);
    expect(closeReady()).toEqual([{ v: 1, type: 'closeReady', id: ID, payload: null }]);
  });

  it('następny `screen` tego dokumentu i następny dokument nie odpowiadają drugi raz', async () => {
    await startOn(watchFixture, '/watch/1');
    prepareClose();
    await nextDocument(browseFixture, '/browse');

    load(searchFixture, '/search?q=a');
    await settle();
    expect(closeReady()).toHaveLength(1);

    await nextDocument(browseFixture, '/browse');
    expect(closeReady()).toEqual([]);
  });

  it('przekierowanie na bramkę: pierwszy `screen` (`profiles`) odpowiada, a profil nie jest wybierany', async () => {
    await startOn(watchFixture, '/watch/1');
    prepareClose();
    const click = vi.spyOn(HTMLElement.prototype, 'click');

    await nextDocument(profilesFixture, '/browse');

    expect(document.querySelector(TILE)).not.toBeNull();
    expect(sent.find((message) => message.type === 'screen')?.payload).toEqual({ name: 'profiles', root: true });
    expect(closeReady()).toEqual([{ v: 1, type: 'closeReady', id: ID, payload: null }]);
    expect(click).not.toHaveBeenCalled();
  });

  it('nowy dokument bez rozpoznania milczy do reguły 10 s, więc zamknięcie daje termin w Core', async () => {
    await startOn(watchFixture, '/watch/1');
    prepareClose();

    await nextDocument(loginFixture, '/login');
    expect(closeReady()).toEqual([]);
    await vi.advanceTimersByTimeAsync(3_000);
    expect(closeReady()).toEqual([]);

    await vi.advanceTimersByTimeAsync(UNRECOGNIZED_AFTER_MS);
    expect(closeReady()).toEqual([{ v: 1, type: 'closeReady', id: ID, payload: null }]);
  });
});

describe('już na bezpiecznej stronie', () => {
  it.each(['/browse', '/pl/browse', '/browse/my-list', '/latest', '/games'])('%s: odpowiedź od razu z tego dokumentu, bez przejścia i bez znacznika', async (path) => {
    await startOn(browseFixture, path);

    expect(prepareClose()).toBe('handled');

    expect(closeReady()).toEqual([{ v: 1, type: 'closeReady', id: ID, payload: null }]);
    expect(assign).not.toHaveBeenCalled();
    expect(window.sessionStorage.getItem('ms-close-ready')).toBeNull();
  });
});

describe('inny ekran Netflixa', () => {
  it.each([
    ['`/title`', titleFixture, '/title/1'],
    ['`/search`', searchFixture, '/search?q=a'],
    ['`limit` na `/watch`', limitFixture, '/watch/1'],
    ['`error` na `/watch`', errorFixture, '/watch/1'],
    ['logowanie', loginFixture, '/login'],
  ])('%s: przejście na `/browse` bez odpowiedzi tego dokumentu', async (_name, html, path) => {
    await startOn(html, path);

    expect(prepareClose()).toBe('handled');

    expect(assign).toHaveBeenCalledExactlyOnceWith('/browse');
    expect(closeReady()).toEqual([]);
  });
});

describe('brak zapisu znacznika', () => {
  it.each(['throws', 'full'] as const)('`sessionStorage` %s: przejście i tak, bez wyjątku na stronie i bez odpowiedzi', async (storage) => {
    await startOn(watchFixture, '/watch/1', storage);

    expect(prepareClose()).toBe('handled');

    expect(assign).toHaveBeenCalledExactlyOnceWith('/browse');
    expect(closeReady()).toEqual([]);
  });
});
