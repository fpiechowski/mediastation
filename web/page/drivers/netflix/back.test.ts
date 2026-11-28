// @vitest-environment jsdom
// Reguła Back każdego ekranu Netflixa przez cały runtime, na fixture'ach. jsdom nie ma nawigacji, więc `history` i `location.assign`
// podaje okno testu, a reszta to prawdziwe okno jsdom; `document.location` czyta driver, więc ścieżka zostaje prawdziwa.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { start, type PageConfig, type PageRuntime, type PageWindow } from '../../runtime/runtime';
import { SCREEN_CHECK_MS, UNRECOGNIZED_AFTER_MS } from '../../runtime/screen';
import browseFixture from './fixtures/browse.html?raw';
import errorFixture from './fixtures/error.html?raw';
import limitFixture from './fixtures/limit.html?raw';
import loginFixture from './fixtures/login.html?raw';
import modalFixture from './fixtures/modal.html?raw';
import profilesFixture from './fixtures/profiles.html?raw';
import searchFixture from './fixtures/search.html?raw';
import titleFixture from './fixtures/title.html?raw';
import watchFixture from './fixtures/watch.html?raw';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };
const VIEWPORT = 1899;
const CLOSE = '[data-uia="previewModal-closebtn"]';
const MODAL = '[data-uia="modal-motion-container-DETAIL_MODAL"]';
const FIELD = 'input[data-uia="navigation+actions+search+input"]';
const HOME = 'a[data-uia="nav-home"]';

const rect = (left: number, top: number, width: number, height = 100) => ({ left, right: left + width, top, bottom: top + height, width, height }) as DOMRect;
const everything = () => [...document.querySelectorAll<HTMLElement>('*')];
const ringed = () => everything().filter((element) => element.style.getPropertyValue('box-shadow') !== '');
const firstCard = () => document.querySelector<HTMLElement>('[data-uia^="carousel-row-section"] a[data-uia$="-card"]')!;

function layout(): void {
  for (const element of everything()) element.scrollIntoView = vi.fn();
  [...document.querySelectorAll('a, button, [role="button"]')].forEach((element, index) => {
    element.getBoundingClientRect = () => rect(20 + (index % 8) * 200, 300, 150, 40);
  });
  document.querySelectorAll('[data-uia^="carousel-row-section"]').forEach((row, line) => {
    row.querySelectorAll('a[data-uia$="-card"]').forEach((card, index) => {
      card.getBoundingClientRect = () => rect(60 + index * 256, 300 + line * 200, 248);
    });
  });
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
let sent: Array<{ type: string; id: unknown; payload: unknown }> = [];
let historyBack: ReturnType<typeof vi.fn<() => void>>;
let assign: ReturnType<typeof vi.fn<(path: string) => void>>;
let historyLength = 2;

const countClick = (event: Event) => {
  event.preventDefault();
  clicks.push(event.target!);
};

/** Prawdziwe okno z podstawioną nawigacją. Funkcje okna muszą dostać prawdziwe `this`. */
function testWindow(): PageWindow {
  const location = {
    get pathname() {
      return window.location.pathname;
    },
    assign: (path: string) => assign(path),
    // Reload na ekranie błędu to też nawigacja, więc `expectNoNavigation` ma go widzieć.
    replace: (path: string) => assign(path),
  };
  const history = {
    get length() {
      return historyLength;
    },
    back: () => historyBack(),
  };
  const page: PageWindow = new Proxy(window as unknown as PageWindow, {
    get(target, key) {
      if (key === 'location') return location;
      if (key === 'history') return history;
      if (key === 'top') return page;
      const value = Reflect.get(target, key) as unknown;
      return typeof value === 'function' && key !== 'MutationObserver' ? (value as (...args: unknown[]) => unknown).bind(target) : value;
    },
  });
  return page;
}

async function startOn(html: string, path: string): Promise<void> {
  load(html, path);
  await startRuntime();
}

async function startRuntime(): Promise<void> {
  vi.resetModules();
  const { netflixDriver } = await import('./driver');
  (window as unknown as Record<string, unknown>).__msBridge = (json: string) => sent.push(JSON.parse(json) as (typeof sent)[number]);
  runtime = start(config, testWindow(), { netflix: netflixDriver })!;
  await settle();
}

const settle = async () => {
  await vi.advanceTimersByTimeAsync(SCREEN_CHECK_MS + 1);
};

/** Back przez `deliver`: wynik dostarczenia i odpowiedź `backResult` tego `id`. */
function back(): { result: string; handled: unknown; replies: number } {
  const id = `b-${next++}`;
  const result = runtime.deliver(JSON.stringify({ v: 1, type: 'back', id, payload: null }));
  const replies = sent.filter((message) => message.type === 'backResult' && message.id === id);
  return { result, handled: (replies[0]?.payload as { handled?: unknown } | undefined)?.handled, replies: replies.length };
}

const press = (key: string) => runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: `a-${next++}`, payload: { key, repeat: false } }));

function expectNoNavigation(): void {
  expect(historyBack).not.toHaveBeenCalled();
  expect(assign).not.toHaveBeenCalled();
}

beforeEach(() => {
  vi.useFakeTimers();
  window.innerWidth = VIEWPORT;
  document.defaultView!.localStorage.clear();
  // jsdom nie nawiguje, więc znacznik przeładowania przeżyłby do następnego testu i uzbroił trzymanie.
  document.defaultView!.sessionStorage.clear();
  clicks = [];
  sent = [];
  historyLength = 2;
  historyBack = vi.fn<() => void>();
  assign = vi.fn<(path: string) => void>();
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

describe('`root`: `handled:false`, bez kliku i nawigacji, ring bez zmian', () => {
  it.each([
    ['browse', browseFixture, '/browse'],
    ['profiles', profilesFixture, '/browse'],
    ['limit', limitFixture, '/watch/1'],
    ['error', errorFixture, '/watch/1'],
  ])('%s', async (_name, html, path) => {
    // Ten adres przeładował się przed chwilą, więc `error` zostaje na stronie; Back przy pierwszym przeładowaniu sprawdza page-error.test.ts.
    window.sessionStorage.setItem('ms-paused-reload', JSON.stringify({ path, at: Date.now(), pending: false }));
    await startOn(html, path);
    const ring = ringed();

    expect(back()).toEqual({ result: 'handled', handled: false, replies: 1 });

    expect(clicks).toEqual([]);
    expectNoNavigation();
    expect(ringed()).toEqual(ring);
  });

  it('`browse` z ringiem na karcie: ring zostaje', async () => {
    await startOn(browseFixture, '/browse');
    press('down');
    const card = firstCard();
    expect(ringed()).toEqual([card]);

    expect(back().handled).toBe(false);

    expect(ringed()).toEqual([card]);
    expect(clicks).toEqual([]);
  });
});

describe('nierozpoznany ekran', () => {
  it('po terminie (`reported` `error`, `recognizeScreen` `null`): `handled:false`', async () => {
    await startOn(loginFixture, '/login');
    await vi.advanceTimersByTimeAsync(UNRECOGNIZED_AFTER_MS + SCREEN_CHECK_MS);

    expect(back().handled).toBe(false);

    expect(clicks).toEqual([]);
    expectNoNavigation();
  });

  it('przed pierwszym `screen` (`reported` `null`): `handled:false`', async () => {
    load('<!doctype html><body><p></p></body>', '/nieznany');
    vi.resetModules();
    const { netflixDriver } = await import('./driver');
    (window as unknown as Record<string, unknown>).__msBridge = (json: string) => sent.push(JSON.parse(json) as (typeof sent)[number]);
    runtime = start(config, testWindow(), { netflix: netflixDriver })!;

    expect(sent.map((message) => message.type)).toEqual(['hello']);
    expect(back().handled).toBe(false);

    expect(clicks).toEqual([]);
    expectNoNavigation();
  });
});

describe('`watch`', () => {
  it('jest historia: `history.back()` raz, `handled:true`', async () => {
    await startOn(watchFixture, '/watch/1');

    expect(back()).toEqual({ result: 'handled', handled: true, replies: 1 });

    expect(historyBack).toHaveBeenCalledTimes(1);
    expect(assign).not.toHaveBeenCalled();
    expect(clicks).toEqual([]);
  });

  it('`history.length` 1: `navigate(/browse)`, bez `history.back()`, `handled:true`', async () => {
    historyLength = 1;
    await startOn(watchFixture, '/watch/1');

    expect(back().handled).toBe(true);

    expect(assign).toHaveBeenCalledExactlyOnceWith('/browse');
    expect(historyBack).not.toHaveBeenCalled();
  });

  describe('`/watch` przed `WATCH_VIEW`, `recognizeScreen` `null`', () => {
    const LOADING = '<!doctype html><body><p></p></body>';

    it('świeży dokument: przez historię, `handled:true`', async () => {
      await startOn(LOADING, '/watch/1');

      expect(back()).toEqual({ result: 'handled', handled: true, replies: 1 });

      expect(historyBack).toHaveBeenCalledTimes(1);
      expect(assign).not.toHaveBeenCalled();
    });

    it('`reported` `browse`, start tytułu w tym samym dokumencie: przez historię, `handled:true`', async () => {
      await startOn(browseFixture, '/browse');
      expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'browse', root: true } });
      document.body.innerHTML = '<p></p>';
      window.history.replaceState(null, '', '/watch/1');
      await settle();

      expect(back()).toEqual({ result: 'handled', handled: true, replies: 1 });

      expect(historyBack).toHaveBeenCalledTimes(1);
      expect(assign).not.toHaveBeenCalled();
    });

    it('`reported` `error`: dalej `handled:false`, bez nawigacji', async () => {
      await startOn(LOADING, '/watch/1');
      await vi.advanceTimersByTimeAsync(UNRECOGNIZED_AFTER_MS + SCREEN_CHECK_MS);
      expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'error', root: true } });

      expect(back().handled).toBe(false);

      expectNoNavigation();
    });

    it('`reported` `limit`, tekst limitu zniknął: dalej `handled:false`, bez nawigacji', async () => {
      await startOn(limitFixture, '/watch/1');
      expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'limit', root: true } });
      document.body.innerHTML = '<p></p>';
      await settle();

      expect(back().handled).toBe(false);

      expectNoNavigation();
    });
  });

  it('`history.length` 2: granica, jeszcze `history.back()`', async () => {
    historyLength = 2;
    await startOn(watchFixture, '/watch/1');

    back();

    expect(historyBack).toHaveBeenCalledTimes(1);
    expect(assign).not.toHaveBeenCalled();
  });
});

describe('`modal`', () => {
  it('klik `previewModal-closebtn` raz, `handled:true`, bez nawigacji', async () => {
    await startOn(modalFixture, '/browse');
    const close = document.querySelector<HTMLElement>(CLOSE)!;

    expect(back()).toEqual({ result: 'handled', handled: true, replies: 1 });

    expect(clicks).toEqual([close]);
    expectNoNavigation();
  });

  it('bez przycisku: `navigate(/browse)`, `handled:true`', async () => {
    load(modalFixture, '/browse');
    document.querySelector(CLOSE)!.remove();
    await startRuntime();

    expect(back().handled).toBe(true);

    expect(assign).toHaveBeenCalledExactlyOnceWith('/browse');
    expect(historyBack).not.toHaveBeenCalled();
    expect(clicks).toEqual([]);
  });

  it('po zamknięciu i `browse` ring wraca na kliknięta kartę, bez klawisza', async () => {
    await startOn(browseFixture, '/browse');
    press('down');
    const card = firstCard();
    press('ok');
    expect(clicks).toEqual([card]);
    expect(ringed()).toEqual([]);

    const source = new DOMParser().parseFromString(modalFixture, 'text/html').querySelector(MODAL)!;
    const modal = document.importNode(source, true) as HTMLElement;
    document.body.append(modal);
    layout();
    await settle();
    expect(ringed()).toHaveLength(1);
    expect(modal.contains(ringed()[0]!)).toBe(true);
    clicks = [];

    expect(back().handled).toBe(true);
    expect(clicks).toEqual([modal.querySelector(CLOSE)]);

    // Netflix usuwa modal po animacji.
    modal.remove();
    await settle();

    expect(ringed()).toEqual([card]);
  });

  it('OK, zanim modal zniknie, nie klika `play-button`, a ring i tak wraca na kartę', async () => {
    await startOn(browseFixture, '/browse');
    press('down');
    const card = firstCard();
    press('ok');

    const source = new DOMParser().parseFromString(modalFixture, 'text/html').querySelector(MODAL)!;
    const modal = document.importNode(source, true) as HTMLElement;
    document.body.append(modal);
    layout();
    await settle();
    expect(ringed()).toEqual([modal.querySelector('[data-uia="play-button"]')]);
    clicks = [];

    expect(back().handled).toBe(true);
    expect(ringed()).toEqual([]);

    // Modal jest jeszcze w DOM: OK tylko stawia ring, bez kliku.
    press('ok');
    expect(clicks).toEqual([modal.querySelector(CLOSE)]);

    modal.remove();
    await settle();

    expect(ringed()).toEqual([card]);
  });
});

describe('`title`', () => {
  it('klik `previewModal-closebtn` raz, `handled:true`', async () => {
    await startOn(titleFixture, '/title/1');
    const close = document.querySelector<HTMLElement>(CLOSE)!;

    expect(back()).toEqual({ result: 'handled', handled: true, replies: 1 });

    expect(clicks).toEqual([close]);
    expectNoNavigation();
  });

  it('bez przycisku: `navigate(/browse)`, `handled:true`', async () => {
    load(titleFixture, '/title/1');
    document.querySelector(CLOSE)!.remove();
    await startRuntime();

    expect(back().handled).toBe(true);

    expect(assign).toHaveBeenCalledExactlyOnceWith('/browse');
    expect(clicks).toEqual([]);
  });
});

describe('`search`', () => {
  it('klik `nav-home` raz, `handled:true`, pole traci fokus DOM, ring zdjęty, bez nawigacji', async () => {
    await startOn(searchFixture, '/search');
    const field = document.querySelector<HTMLElement>(FIELD)!;
    press('down');
    expect(ringed()).toHaveLength(1);
    field.focus();
    expect(document.activeElement).toBe(field);

    expect(back()).toEqual({ result: 'handled', handled: true, replies: 1 });

    expect(clicks).toEqual([document.querySelector(HOME)]);
    expect(document.activeElement).not.toBe(field);
    expect(ringed()).toEqual([]);
    expectNoNavigation();
  });

  it('fokus DOM poza polem zostaje', async () => {
    await startOn(searchFixture, '/search');
    const button = document.createElement('button');
    document.body.append(button);
    button.focus();

    back();

    expect(document.activeElement).toBe(button);
  });

  it('karta kliknięta przed `search` nie dostaje ringu po powrocie', async () => {
    await startOn(browseFixture, '/browse');
    press('down');
    const card = firstCard();
    press('ok');
    // Poza ekranem `onScreen` nie zużyje `clicked` na `search`, więc zapomnieć ma ją dopiero Back.
    const box = card.getBoundingClientRect;
    card.getBoundingClientRect = () => rect(0, 0, 0, 0);
    window.history.replaceState(null, '', '/search');
    document.body.append(document.createElement('div'));
    await settle();
    expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'search', root: false } });
    expect(ringed()).toEqual([]);

    expect(back().handled).toBe(true);

    card.getBoundingClientRect = box;
    window.history.replaceState(null, '', '/browse');
    document.body.append(document.createElement('div'));
    await settle();
    expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'browse', root: true } });

    expect(ringed()).toEqual([]);
    expect(card.style.getPropertyValue('box-shadow')).toBe('');
  });

  it('bez `nav-home`, rozpoznane z `reported`: `navigate(/browse)`, `handled:true`', async () => {
    await startOn(searchFixture, '/search');
    document.querySelector(HOME)!.remove();
    await settle();

    expect(back().handled).toBe(true);

    expect(assign).toHaveBeenCalledExactlyOnceWith('/browse');
    expect(historyBack).not.toHaveBeenCalled();
    expect(clicks).toEqual([]);
  });
});

describe('wyjątek w regule', () => {
  it('`error` bez `backResult`, a następny Back odpowiada', async () => {
    await startOn(modalFixture, '/browse');
    const close = document.querySelector<HTMLElement>(CLOSE)!;
    close.click = () => {
      throw new Error('strona');
    };

    expect(back()).toEqual({ result: 'error', handled: undefined, replies: 0 });

    close.click = HTMLElement.prototype.click;
    expect(back()).toEqual({ result: 'handled', handled: true, replies: 1 });
  });
});
