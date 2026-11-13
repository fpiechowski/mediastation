// @vitest-environment jsdom
// R13, DW-84: the screen check also runs on the runtime tick, so a screen that changed with no `childList` mutation is recognized again.
// The real runtime, the real driver and jsdom's own MutationObserver (`childList` + `subtree`, as in screen.ts): each change below is
// an address, a class or a text node's data, which that observer never reports. Nothing else in these tests mutates the tree after start.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { ServiceDriver } from '../../runtime/driver';
import { start, type PageConfig } from '../../runtime/runtime';
import { SCREEN_CHECK_MS, TICK_MS } from '../../runtime/screen';
import browse from './fixtures/browse.html?raw';
import errorFixture from './fixtures/error.html?raw';
import search from './fixtures/search.html?raw';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };
const POLISH_LIMIT = 'Zbyt wiele osób korzysta teraz z Twojego konta.';

let driver: ServiceDriver;
let sent: Array<{ type: string; payload: unknown }>;
const screens = () => sent.filter((message) => message.type === 'screen').map((message) => message.payload);

// The window is shared by the tests, so the previous runtime's observer must go quiet.
const observers: MutationObserver[] = [];
const RealObserver = window.MutationObserver;
let mutations = 0;
window.MutationObserver = class extends RealObserver {
  constructor(callback: MutationCallback) {
    super((records, observer) => {
      mutations += records.length;
      callback(records, observer);
    });
    observers.push(this);
  }
};

beforeEach(async () => {
  // A fresh document per test: the driver's `firstScreen` and `reported` do not survive between tests.
  vi.resetModules();
  driver = (await import('./driver')).netflixDriver;
  vi.useFakeTimers();
  window.innerWidth = 1920;
  sent = [];
  mutations = 0;
  (window as unknown as Record<string, unknown>).__msBridge = (json: string) => sent.push(JSON.parse(json));
});

afterEach(() => {
  for (const observer of observers.splice(0)) observer.disconnect();
  vi.useRealTimers();
  vi.restoreAllMocks();
});

async function startOn(html: string, path: string, prepare: () => void = () => {}): Promise<void> {
  document.documentElement.innerHTML = new DOMParser().parseFromString(html, 'text/html').documentElement.innerHTML;
  window.history.replaceState(null, '', path);
  for (const element of document.querySelectorAll<HTMLElement>('*')) element.scrollIntoView = vi.fn();
  prepare();
  start(config, window, { netflix: driver });
  await vi.advanceTimersByTimeAsync(SCREEN_CHECK_MS + 1);
  mutations = 0;
}

/** Lets the observer's microtask run: a change it would report must show up in `mutations`. */
const flush = () => vi.advanceTimersByTimeAsync(TICK_MS + SCREEN_CHECK_MS);

describe('ekran zmieniony bez mutacji childList (R13, DW-84)', () => {
  it('sam adres: /browse → /search na tym samym DOM daje screen search', async () => {
    await startOn(browse, '/browse');
    expect(screens()).toEqual([{ name: 'browse', root: true }]);

    window.history.replaceState(null, '', '/search?q=x');
    await flush();

    expect(mutations).toBe(0);
    expect(screens()).toEqual([
      { name: 'browse', root: true },
      { name: 'search', root: false },
    ]);
  });

  it('sama klasa: element dostaje klasę widoku błędu, więc browse → error', async () => {
    await startOn(browse, '/browse', () => {
      const probe = document.createElement('div');
      probe.id = 'late-error';
      document.body.append(probe);
    });
    expect(screens()).toEqual([{ name: 'browse', root: true }]);

    document.getElementById('late-error')!.className = 'error-page';
    await flush();

    expect(mutations).toBe(0);
    expect(screens()).toEqual([
      { name: 'browse', root: true },
      { name: 'error', root: true },
    ]);
  });

  it('sam tekst w miejscu: error → limit, a root zostaje prawdą', async () => {
    await startOn(errorFixture, '/watch/1');
    expect(screens()).toEqual([{ name: 'error', root: true }]);

    const heading = document.querySelector('.error-page--content h1')!.firstChild as Text;
    heading.data = POLISH_LIMIT;
    await flush();

    expect(mutations).toBe(0);
    expect(screens()).toEqual([
      { name: 'error', root: true },
      { name: 'limit', root: true },
    ]);
  });

  it('wyszukiwarka OSK pracuje na ekranie search: adres /search na tym samym DOM, potem /browse wraca', async () => {
    await startOn(search, '/search?q=a');
    expect(screens()).toEqual([{ name: 'search', root: false }]);

    window.history.replaceState(null, '', '/browse');
    await flush();
    window.history.replaceState(null, '', '/search?q=ab');
    await flush();

    expect(mutations).toBe(0);
    expect(screens().map((screen) => (screen as { name: string }).name)).toEqual(['search', 'browse', 'search']);
  });

  it('ta sama para name + root: zmiana adresu, klasy i tekstu w miejscu nie wysyła drugiego screen', async () => {
    await startOn(browse, '/browse');

    window.history.replaceState(null, '', '/browse?jbv=1');
    document.body.className = 'other';
    await flush();
    await flush();

    expect(mutations).toBe(0);
    expect(screens()).toEqual([{ name: 'browse', root: true }]);
  });
});
