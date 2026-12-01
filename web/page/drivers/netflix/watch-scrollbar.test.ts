// @vitest-environment jsdom
// Ticket backlog-25: the document scrollbar is hidden on `/watch` only, by one constructed sheet that the Netflix driver adopts (no DOM node).
// The whole runtime runs here with the real `netflixDriver` on the fixtures; the sheets are fakes, because jsdom has no constructed sheets.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { start, type PageConfig, type PageRuntime, type PageWindow } from '../../runtime/runtime';
import { SCREEN_CHECK_MS, TICK_MS } from '../../runtime/screen';
import browseFixture from './fixtures/browse.html?raw';
import searchFixture from './fixtures/search.html?raw';
import titleFixture from './fixtures/title.html?raw';
import watchFixture from './fixtures/watch.html?raw';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };
const LOADING = '<!doctype html><body><p></p></body>';
const HIDES_SCROLLBAR = 'scrollbar-width: none';

class FakeSheet {
  static instances: FakeSheet[] = [];
  disabled = false;
  css = '';

  constructor() {
    FakeSheet.instances.push(this);
  }

  replaceSync(css: string) {
    this.css = css;
  }
}

const rect = (left: number, top: number, width: number, height = 100) => ({ left, right: left + width, top, bottom: top + height, width, height }) as DOMRect;
const everything = () => [...document.querySelectorAll<HTMLElement>('*')];
const adopted = () => document.adoptedStyleSheets as unknown as FakeSheet[];

/** Every sheet of the scrollbar rule, wherever it is (adopted or not, enabled or not). */
const scrollbarSheets = () => FakeSheet.instances.filter((sheet) => sheet.css.includes(HIDES_SCROLLBAR));
/** Whether an enabled adopted sheet hides the document scrollbar: the root is its target, so the browser draws no bar for the window. */
const scrollbarHidden = () => adopted().some((sheet) => sheet.css.includes(HIDES_SCROLLBAR) && sheet.css.includes(':root') && !sheet.disabled);

function layout(): void {
  for (const element of everything()) element.scrollIntoView = vi.fn();
  [...document.querySelectorAll('a, button, [role="button"]')].forEach((element, index) => {
    element.getBoundingClientRect = () => rect(20 + (index % 8) * 200, 300, 150, 40);
  });
  for (const video of document.querySelectorAll('video')) Object.defineProperty(video, 'paused', { configurable: true, value: false });
}

function load(html: string, path: string): void {
  document.documentElement.innerHTML = new DOMParser().parseFromString(html, 'text/html').documentElement.innerHTML;
  window.history.replaceState(null, '', path);
  layout();
}

// The previous runtime must go silent, because the window is shared by the tests.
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
let sent: Array<{ v: number; type: string; id: unknown; payload: unknown }> = [];
let realSheet: PropertyDescriptor | undefined;

/** The real window; the functions of the window need the real `this`. */
function testWindow(): PageWindow {
  const page: PageWindow = new Proxy(window as unknown as PageWindow, {
    get(target, key) {
      if (key === 'top') return page;
      const value = Reflect.get(target, key) as unknown;
      return typeof value === 'function' && key !== 'MutationObserver' && key !== 'CSSStyleSheet' ? (value as (...args: unknown[]) => unknown).bind(target) : value;
    },
  });
  return page;
}

const settle = async () => {
  await vi.advanceTimersByTimeAsync(SCREEN_CHECK_MS + 1);
};
const tick = async () => {
  await vi.advanceTimersByTimeAsync(TICK_MS + 1);
};

async function startRuntime(): Promise<void> {
  vi.resetModules();
  const { netflixDriver } = await import('./driver');
  (window as unknown as Record<string, unknown>).__msBridge = (json: string) => sent.push(JSON.parse(json) as (typeof sent)[number]);
  runtime = start(config, testWindow(), { netflix: netflixDriver })!;
  await settle();
  await tick();
}

async function startOn(html: string, path: string): Promise<void> {
  load(html, path);
  await startRuntime();
}

const press = (key: string) => runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: `a-${next++}`, payload: { key, repeat: false } }));
const screens = () => sent.filter((message) => message.type === 'screen').map((message) => (message.payload as { name: string }).name);
const trusted = () => sent.filter((message) => message.type === 'trustedKey');

beforeEach(() => {
  vi.useFakeTimers();
  window.innerWidth = 1899;
  document.defaultView!.localStorage.clear();
  document.defaultView!.sessionStorage.clear();
  sent = [];
  FakeSheet.instances = [];
  // jsdom has neither constructed sheets nor `adoptedStyleSheets`.
  realSheet = Object.getOwnPropertyDescriptor(window, 'CSSStyleSheet');
  Object.defineProperty(window, 'CSSStyleSheet', { configurable: true, writable: true, value: FakeSheet });
  Object.defineProperty(document, 'adoptedStyleSheets', { configurable: true, writable: true, value: [] });
  for (const target of [window, document] as unknown as Listening[]) spies.push({ target, spy: vi.spyOn(target, 'addEventListener') as never });
});

afterEach(() => {
  for (const { target, spy } of spies.splice(0)) {
    for (const call of spy.mock.calls) (target.removeEventListener as (...args: unknown[]) => void)(...call);
  }
  for (const observer of observers.splice(0)) observer.disconnect();
  if (realSheet === undefined) delete (window as unknown as Record<string, unknown>).CSSStyleSheet;
  else Object.defineProperty(window, 'CSSStyleSheet', realSheet);
  delete (document as unknown as Record<string, unknown>).adoptedStyleSheets;
  vi.useRealTimers();
  vi.restoreAllMocks();
});

describe('document scrollbar on `/watch`', () => {
  it('playback: an enabled sheet hides the scrollbar of the document', async () => {
    await startOn(watchFixture, '/watch/1');

    expect(screens().at(-1)).toBe('watch');
    expect(scrollbarHidden(), 'no enabled adopted sheet hides the document scrollbar on /watch').toBe(true);
  });

  it('control bar shown: the sheet stays and the key still goes the same way', async () => {
    await startOn(watchFixture, '/watch/1');

    expect(press('down')).toBe('handled');
    await tick();

    expect(scrollbarHidden(), 'the scrollbar sheet is gone after the control bar is shown').toBe(true);
    expect(trusted()).toEqual([]);
    expect(press('ok')).toBe('handled');
  });

  it('loading (no screen yet): the address alone enables the sheet', async () => {
    await startOn(LOADING, '/watch/1');

    expect(screens()).toEqual([]);
    expect(scrollbarHidden(), 'no enabled adopted sheet hides the document scrollbar while /watch loads').toBe(true);
  });

  it('language prefix: `/pl/watch/1` is `/watch`', async () => {
    await startOn(watchFixture, '/pl/watch/1');

    expect(scrollbarHidden(), 'no enabled adopted sheet hides the document scrollbar on /pl/watch').toBe(true);
  });

  it('the rule hides the bar only: no overflow rule and no node for it', async () => {
    const before = document.querySelectorAll('style').length;
    await startOn(watchFixture, '/watch/1');

    const [sheet] = scrollbarSheets();
    expect(sheet, 'the scrollbar sheet was never built').toBeDefined();
    expect(sheet!.css).not.toMatch(/overflow|::-webkit-scrollbar/);
    expect(document.querySelectorAll('style').length).toBe(before);
  });
});

describe('other screens', () => {
  it.each([
    ['browse', browseFixture, '/browse'],
    ['title', titleFixture, '/title/1'],
    ['search', searchFixture, '/search?q=x'],
  ])('%s: no enabled sheet hides the scrollbar', async (_name, html, path) => {
    await startOn(html, path);

    expect(scrollbarHidden(), `an enabled adopted sheet hides the document scrollbar on ${path}`).toBe(false);
  });
});

describe('leaving and entering `/watch` in the same document', () => {
  it('disables the sheet on `/browse` and enables the same one again on `/watch`', async () => {
    await startOn(watchFixture, '/watch/1');
    expect(scrollbarHidden(), 'no enabled adopted sheet hides the document scrollbar on /watch').toBe(true);

    load(browseFixture, '/browse');
    await settle();
    await tick();
    expect(scrollbarSheets().map((sheet) => sheet.disabled), 'the sheet is still enabled after leaving /watch').toEqual([true]);
    expect(scrollbarHidden()).toBe(false);

    load(watchFixture, '/watch/1');
    await settle();
    await tick();
    expect(scrollbarHidden(), 'the sheet is not enabled again on returning to /watch').toBe(true);
    expect(scrollbarSheets(), 'a second scrollbar sheet was built').toHaveLength(1);
  });
});

describe('sheet list', () => {
  it('a page that replaced `adoptedStyleSheets` gets the sheet appended once, behind its own', async () => {
    await startOn(watchFixture, '/watch/1');
    const [ours] = scrollbarSheets();
    const foreign = new FakeSheet();
    document.adoptedStyleSheets = [foreign as unknown as CSSStyleSheet];

    await tick();
    await tick();

    expect(adopted(), 'the sheet list is not [foreign, scrollbar sheet] after the page replaced it').toEqual([foreign, ours]);
  });

  it('idle cursor sheets and the scrollbar sheet live side by side', async () => {
    await startOn(watchFixture, '/watch/1');

    const cursor = adopted().filter((sheet) => sheet.css.includes('cursor: none'));
    const hover = adopted().filter((sheet) => sheet.css.includes('pointer-events: none'));
    expect(cursor).toHaveLength(1);
    expect(hover).toHaveLength(1);
    expect(scrollbarHidden(), 'the scrollbar sheet is missing next to the idle cursor sheets').toBe(true);
  });
});

describe('a window without the API', () => {
  const works = async () => {
    expect(screens().at(-1)).toBe('watch');
    expect(press('ok')).toBe('handled');
    expect(trusted()).toEqual([{ v: 1, type: 'trustedKey', id: null, payload: { key: 'Space' } }]);
    await tick();
  };

  it('`CSSStyleSheet` is undefined: the screen and the tick still work, the scrollbar stays', async () => {
    Object.defineProperty(window, 'CSSStyleSheet', { configurable: true, writable: true, value: undefined });
    await startOn(watchFixture, '/watch/1');

    await works();
    expect(scrollbarHidden()).toBe(false);
  });

  it('the constructor throws: the screen and the tick still work, the scrollbar stays', async () => {
    Object.defineProperty(window, 'CSSStyleSheet', {
      configurable: true,
      writable: true,
      value: class {
        constructor() {
          throw new TypeError('Illegal constructor');
        }
      },
    });
    await startOn(watchFixture, '/watch/1');

    await works();
    expect(scrollbarHidden()).toBe(false);
  });

  it('there is no `adoptedStyleSheets`: the screen and the tick still work', async () => {
    delete (document as unknown as Record<string, unknown>).adoptedStyleSheets;
    await startOn(watchFixture, '/watch/1');

    await works();
  });

  it('there is no `replaceSync`: the screen and the tick still work', async () => {
    Object.defineProperty(window, 'CSSStyleSheet', { configurable: true, writable: true, value: class {} });
    await startOn(watchFixture, '/watch/1');

    await works();
    expect(scrollbarHidden()).toBe(false);
  });
});
