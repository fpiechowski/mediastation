// @vitest-environment jsdom
// Przyciski czołówki i następnego odcinka na `watch` przez cały runtime, na fixture'ach: prawdziwy `deliver`, tik, driver i koperta z bindingu.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { start, type PageConfig, type PageRuntime, type PageWindow } from '../../runtime/runtime';
import { SCREEN_CHECK_MS, TICK_MS } from '../../runtime/screen';
import browseFixture from './fixtures/browse.html?raw';
import errorFixture from './fixtures/error.html?raw';
import limitFixture from './fixtures/limit.html?raw';
import modalFixture from './fixtures/modal.html?raw';
import profilesFixture from './fixtures/profiles.html?raw';
import searchFixture from './fixtures/search.html?raw';
import titleFixture from './fixtures/title.html?raw';
import nextFixture from './fixtures/watch-next-episode.html?raw';
import skipFixture from './fixtures/watch-skip-intro.html?raw';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };
const SKIP = '[data-uia="player-skip-intro"]';
const NEXT = '[data-uia="next-episode-seamless-button-draining"]';
const CREDITS = '[data-uia="watch-credits-seamless-button"]';
const PLAYER = '[data-uia="player"]';
const ERROR_ACTION = '.error-page--content--buttons button';

const PROMPTS = [
  ['czołówka', skipFixture, SKIP],
  ['następny odcinek', nextFixture, NEXT],
] as const;

const rect = (left: number, top: number, width: number, height = 100) => ({ left, right: left + width, top, bottom: top + height, width, height }) as DOMRect;
const everything = () => [...document.querySelectorAll<HTMLElement>('*')];
const ringed = () => everything().filter((element) => element.style.getPropertyValue('box-shadow') !== '');
const element = (selector: string) => document.querySelector<HTMLElement>(selector)!;

function layout(): void {
  for (const item of everything()) item.scrollIntoView = vi.fn();
  [...document.querySelectorAll('a, button, [role="button"]')].forEach((item, index) => {
    item.getBoundingClientRect = () => rect(20 + (index % 8) * 200, 300, 150, 40);
  });
}

// jsdom daje `paused: true`, a OK → `Space` dotyczy grającego wideo.
function markVideosPlaying(): void {
  for (const video of document.querySelectorAll('video')) Object.defineProperty(video, 'paused', { configurable: true, value: false });
}

function load(html: string, path: string): void {
  document.documentElement.innerHTML = new DOMParser().parseFromString(html, 'text/html').documentElement.innerHTML;
  window.history.replaceState(null, '', path);
  layout();
  markVideosPlaying();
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

// Krótsze niż `TICK_MS`, więc po starcie tik jeszcze nie biegł.
const settle = async () => {
  await vi.advanceTimersByTimeAsync(SCREEN_CHECK_MS + 1);
};
const tick = async (count = 1) => {
  await vi.advanceTimersByTimeAsync(TICK_MS * count);
};

async function startRuntime(): Promise<void> {
  vi.resetModules();
  const { netflixDriver } = await import('./driver');
  (window as unknown as Record<string, unknown>).__msBridge = (json: string) => sent.push(JSON.parse(json) as (typeof sent)[number]);
  runtime = start(config, testWindow(), { netflix: netflixDriver })!;
  await settle();
}

async function startOn(html: string, path: string): Promise<void> {
  load(html, path);
  await startRuntime();
}

const press = (key: string) => runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: `a-${next++}`, payload: { key, repeat: false } }));
const trusted = () => sent.filter((message) => message.type === 'trustedKey').map((message) => message.payload);
const SPACE = { key: 'Space' };
const WATCH_SCREEN = { v: 1, type: 'screen', id: null, payload: { name: 'watch', root: false } };

function promptButton(uia = 'player-skip-intro'): HTMLButtonElement {
  const button = document.createElement('button');
  button.setAttribute('data-uia', uia);
  button.getBoundingClientRect = () => rect(600, 500, 150, 40);
  button.scrollIntoView = vi.fn();
  return button;
}

/** Widok odtwarzacza z przyciskiem, dopisany do już załadowanej strony. */
function appendView(button: HTMLElement): HTMLElement {
  const view = document.createElement('div');
  view.setAttribute('data-uia', 'watch-video');
  view.append(button);
  document.body.append(view);
  return view;
}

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

describe('przycisk się pokazuje, bez klawisza', () => {
  it.each(PROMPTS)('%s: ring na nim z tiku, 0 klików, 0 `trustedKey`', async (_name, html, selector) => {
    await startOn(html, '/watch/1');
    expect(sent.at(-1)).toEqual(WATCH_SCREEN);
    expect(ringed()).toEqual([]);

    await tick();

    expect(ringed()).toEqual([element(selector)]);
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
  });

  it('następny odcinek obok napisów: ring nie staje na napisach', async () => {
    await startOn(nextFixture, '/watch/1');
    expect(element(CREDITS).compareDocumentPosition(element(NEXT)) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();

    await tick();

    expect(ringed()).toEqual([element(NEXT)]);
  });

  it.each(['next-episode-seamless-button', 'player-skip-recap'])('wariant `%s`: tak samo', async (uia) => {
    load(skipFixture, '/watch/1');
    element(SKIP).setAttribute('data-uia', uia);
    await startRuntime();

    await tick();

    expect(ringed()).toEqual([element(`[data-uia="${uia}"]`)]);
  });

  // Pomiar: `scrollIntoView` z `set` przesuwał cały odtwarzacz o 45 px.
  it.each(PROMPTS)('%s: ring bez przewijania, a `scrollIntoView` przycisku wraca do prototypu', async (_name, html, selector) => {
    await startOn(html, '/watch/1');
    const button = element(selector);
    const scroll = button.scrollIntoView;

    await tick(3);

    expect(ringed()).toEqual([button]);
    expect(scroll).not.toHaveBeenCalled();
    expect(Object.hasOwn(button, 'scrollIntoView')).toBe(false);
  });

  it('OK, zanim tik postawił ring: też bez przewijania', async () => {
    await startOn(skipFixture, '/watch/1');
    const scroll = element(SKIP).scrollIntoView;

    press('ok');

    expect(ringed()).toEqual([element(SKIP)]);
    expect(scroll).not.toHaveBeenCalled();
  });

  it('pokazanie bez mutacji DOM: bez ringu przy `hidden` z rodzica, a po zmianie samego stylu ring w ciągu jednego tiku', async () => {
    load(skipFixture, '/watch/1');
    element(PLAYER).style.setProperty('visibility', 'hidden');
    await startRuntime();

    await tick(3);
    expect(ringed()).toEqual([]);

    element(PLAYER).style.removeProperty('visibility');
    await tick();

    expect(ringed()).toEqual([element(SKIP)]);
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
  });
});

describe('OK', () => {
  it.each(PROMPTS)('%s z ringiem: 1 klik w przycisk, 0 `trustedKey`', async (_name, html, selector) => {
    await startOn(html, '/watch/1');
    await tick();

    expect(press('ok')).toBe('handled');

    expect(clicks).toEqual([element(selector)]);
    expect(trusted()).toEqual([]);
  });

  it.each(PROMPTS)('%s na zatrzymanym wideo: 1 klik w przycisk, bez `play()` i `trustedKey`', async (_name, html, selector) => {
    await startOn(html, '/watch/1');
    await tick();
    const video = document.querySelector('video')!;
    Object.defineProperty(video, 'paused', { configurable: true, value: true });
    const play = vi.spyOn(video, 'play').mockResolvedValue();

    press('ok');

    expect(clicks).toEqual([element(selector)]);
    expect(play).not.toHaveBeenCalled();
    expect(trusted()).toEqual([]);
  });

  it.each(PROMPTS)('%s, zanim tik postawił ring: ring i 1 klik, 0 `trustedKey`', async (_name, html, selector) => {
    await startOn(html, '/watch/1');
    expect(ringed()).toEqual([]);

    press('ok');

    expect(ringed()).toEqual([element(selector)]);
    expect(clicks).toEqual([element(selector)]);
    expect(trusted()).toEqual([]);
  });

  it('ukryty przycisk przed widocznym: ring na widocznym, OK klika go, 0 `trustedKey`', async () => {
    load(nextFixture, '/watch/1');
    const hidden = promptButton();
    hidden.style.setProperty('visibility', 'hidden');
    element(NEXT).before(hidden);
    await startRuntime();

    await tick();
    expect(ringed()).toEqual([element(NEXT)]);

    press('ok');

    expect(clicks).toEqual([element(NEXT)]);
    expect(trusted()).toEqual([]);
  });

  it.each(PROMPTS)('%s, cała sekwencja: ring, OK klika, przycisk znika, po tiku 0 ringów, OK to jeden `Space`', async (_name, html, selector) => {
    await startOn(html, '/watch/1');
    await tick();
    const button = element(selector);
    expect(ringed()).toEqual([button]);

    press('ok');
    expect(clicks).toEqual([button]);
    expect(trusted()).toEqual([]);

    button.remove();
    await tick();
    expect(ringed()).toEqual([]);

    press('ok');
    expect(trusted()).toEqual([SPACE]);
    expect(clicks).toEqual([button]);
  });

  it.each([
    ['`visibility: hidden` na przycisku', () => element(SKIP).style.setProperty('visibility', 'hidden')],
    ['`visibility: hidden` z rodzica', () => element(PLAYER).style.setProperty('visibility', 'hidden')],
    [
      'szerokość 0',
      () => {
        element(SKIP).getBoundingClientRect = () => rect(600, 500, 0, 40);
      },
    ],
    [
      'poza ekranem',
      () => {
        element(SKIP).getBoundingClientRect = () => rect(2000, 500, 150, 40);
      },
    ],
  ])('przy przycisku ukrytym, %s: `Space`, 0 klików, bez ringu', async (_name, hide) => {
    load(skipFixture, '/watch/1');
    hide();
    await startRuntime();

    press('ok');

    expect(trusted()).toEqual([SPACE]);
    expect(clicks).toEqual([]);
    expect(ringed()).toEqual([]);
  });
});

describe('przycisk znika', () => {
  it('usunięty z DOM: po tiku 0 ringów, OK to `Space`', async () => {
    await startOn(skipFixture, '/watch/1');
    await tick();
    element(SKIP).remove();

    await tick();
    expect(ringed()).toEqual([]);

    press('ok');
    expect(trusted()).toEqual([SPACE]);
    expect(clicks).toEqual([]);
  });

  it('ukryty w DOM: po tiku 0 ringów, OK to `Space`', async () => {
    await startOn(nextFixture, '/watch/1');
    await tick();
    element(PLAYER).style.setProperty('visibility', 'hidden');

    await tick();
    expect(ringed()).toEqual([]);

    press('ok');
    expect(trusted()).toEqual([SPACE]);
    expect(clicks).toEqual([]);
  });

  it('ukryty tuż przed OK, bez tiku: stan czytany przy akcji, więc `Space`, 0 klików i 0 ringów', async () => {
    await startOn(skipFixture, '/watch/1');
    await tick();
    const button = element(SKIP);
    button.style.setProperty('visibility', 'hidden');

    press('ok');

    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([SPACE]);
    expect(ringed()).toEqual([]);
  });
});

describe('strzałki przy przycisku', () => {
  it.each([
    ['left', 'ArrowLeft'],
    ['right', 'ArrowRight'],
  ])('%s: %s, ring stoi, 0 klików', async (key, expected) => {
    await startOn(skipFixture, '/watch/1');
    await tick();

    press(key);

    expect(trusted()).toEqual([{ key: expected }]);
    expect(ringed()).toEqual([element(SKIP)]);
    expect(clicks).toEqual([]);
  });

  it('up: nic, 0 `trustedKey`, 0 klików, ring stoi (W2)', async () => {
    await startOn(nextFixture, '/watch/1');
    await tick();

    expect(press('up')).toBe('handled');

    expect(trusted()).toEqual([]);
    expect(clicks).toEqual([]);
    expect(ringed()).toEqual([element(NEXT)]);
  });

  it('down on the end-credits screen (the controls of the bar are not on it): the bar is asked for, no click, and the ring stays on the prompt (W1, W6)', async () => {
    await startOn(nextFixture, '/watch/1');
    await tick();

    expect(press('down')).toBe('handled');

    expect(sent.at(-1)!.payload).toEqual({ target: 'ring' });
    expect(trusted()).toEqual([]);
    expect(clicks).toEqual([]);
    expect(ringed()).toEqual([element(NEXT)]);
  });

  it('down at the skip prompt: the ring goes to play/pause, the prompt is not clicked, 0 `trustedKey` (W1, W6)', async () => {
    await startOn(skipFixture, '/watch/1');
    await tick();

    expect(press('down')).toBe('handled');

    expect(sent.at(-1)!.payload).toEqual({ target: 'ring' });
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
    expect(ringed()).toEqual([element('[data-uia^="control-play-pause-"]')]);
  });
});

describe('sam przycisk kontrolek nie jest celem', () => {
  it.each([
    ['`control-next` i `control-episodes`', skipFixture, SKIP, ['control-next', 'control-episodes']],
    ['napisy bez następnego odcinka', nextFixture, NEXT, ['watch-credits-seamless-button']],
  ])('%s: bez ringu, OK to `Space`', async (_name, html, removed, shown) => {
    load(html, '/watch/1');
    element(removed).remove();
    for (const uia of shown) expect(element(`[data-uia="${uia}"]`).getBoundingClientRect().width).toBeGreaterThan(0);
    await startRuntime();

    await tick(2);
    expect(ringed()).toEqual([]);

    press('ok');

    expect(trusted()).toEqual([SPACE]);
    expect(clicks).toEqual([]);
    expect(ringed()).toEqual([]);
  });
});

describe('ring z innego źródła', () => {
  async function ringOnCardThenWatch(button: HTMLElement | null): Promise<HTMLElement> {
    await startOn(browseFixture, '/browse');
    press('down');
    const [card] = ringed();
    expect(card).toBeDefined();
    const view = appendView(document.createElement('div'));
    if (button !== null) view.append(button);
    window.history.replaceState(null, '', '/watch/1');
    await settle();
    expect(sent.at(-1)).toEqual(WATCH_SCREEN);
    return card!;
  }

  it('ring z poprzedniego ekranu i przycisk: ring na przycisku, a po zniknięciu 0 ringów', async () => {
    const button = promptButton();
    const card = await ringOnCardThenWatch(button);

    await tick();
    expect(ringed()).toEqual([button]);
    expect(ringed()).not.toContain(card);

    button.remove();
    await tick();

    expect(ringed()).toEqual([]);
  });

  it('ring bez przycisku: stoi jak dotąd, tik go nie zdejmuje', async () => {
    const card = await ringOnCardThenWatch(null);

    await tick(4);

    expect(ringed()).toEqual([card]);
    expect(clicks).toEqual([]);
  });

  it('wyjście z `watch` z ringiem obcym: ring stoi, bo driver go nie postawił', async () => {
    const card = await ringOnCardThenWatch(null);

    window.history.replaceState(null, '', '/browse');
    element('[data-uia="watch-video"]').removeAttribute('data-uia');
    const home = document.createElement('a');
    home.setAttribute('data-uia', 'nav-home');
    document.body.append(home);
    await settle();

    expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'browse', root: true } });
    expect(ringed()).toEqual([card]);
  });

  it('ring obcy i OK bez przycisku: `Space`, ring stoi', async () => {
    const card = await ringOnCardThenWatch(null);

    press('ok');

    expect(ringed()).toEqual([card]);
    expect(trusted()).toEqual([SPACE]);
    expect(clicks).toEqual([]);
  });
});

describe('`limit` i `error` z przyciskiem w `WATCH_VIEW`', () => {
  it.each([
    ['`error`', errorFixture],
    ['`limit`', limitFixture],
  ])('%s: ring na głównej akcji, tik go nie rusza, OK klika ją, a nie przycisk', async (_name, html) => {
    load(html, '/watch/1');
    const button = promptButton();
    appendView(button);
    await startRuntime();
    const main = element(ERROR_ACTION);
    expect(ringed()).toEqual([main]);

    await tick(3);
    expect(ringed()).toEqual([main]);

    press('ok');

    expect(clicks).toEqual([main]);
    expect(trusted()).toEqual([]);
  });

  it('błąd pojawia się przy ringu na przycisku: ring przechodzi na główną akcję i nie wraca', async () => {
    await startOn(skipFixture, '/watch/1');
    await tick();
    expect(ringed()).toEqual([element(SKIP)]);

    const errorPage = new DOMParser().parseFromString(errorFixture, 'text/html').body;
    document.body.append(...errorPage.children);
    layout();
    await settle();
    await tick(2);

    expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'error', root: true } });
    expect(ringed()).toEqual([element(ERROR_ACTION)]);

    press('ok');
    expect(clicks).toEqual([element(ERROR_ACTION)]);
  });
});

describe('inny ekran: tik nic nie robi', () => {
  const OTHER = [
    ['browse', browseFixture, '/browse'],
    ['modal', modalFixture, '/browse'],
    ['title', titleFixture, '/title/1'],
    ['search', searchFixture, '/search'],
    ['profiles', profilesFixture, '/browse'],
  ] as const;

  it.each(OTHER)('%s, element o tym `data-uia` poza `WATCH_VIEW`: ring bez zmian', async (_name, html, path) => {
    load(html, path);
    document.body.append(promptButton(), promptButton('next-episode-seamless-button'));
    await startRuntime();
    const before = ringed();

    await tick(4);

    expect(ringed()).toEqual(before);
    expect(clicks).toEqual([]);
  });

  // Sam `WATCH_VIEW` nie wystarcza: tik pyta o ostatni `screen`.
  it.each(OTHER)('%s, przycisk w `WATCH_VIEW` poza adresem `/watch`: ring bez zmian', async (_name, html, path) => {
    load(html, path);
    const button = promptButton();
    appendView(button);
    await startRuntime();
    const before = ringed();

    await tick(4);

    expect(ringed()).toEqual(before);
    expect(ringed()).not.toContain(button);
    expect(clicks).toEqual([]);
  });

  it('`watch` na `/watch` poza `WATCH_VIEW`: przycisk gdzie indziej nie jest celem, OK to `Space`', async () => {
    load(skipFixture, '/watch/1');
    const outside = promptButton();
    element(SKIP).remove();
    document.body.append(outside);
    await startRuntime();

    await tick(2);
    press('ok');

    expect(ringed()).toEqual([]);
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([SPACE]);
  });

  it('wyjście z `watch` przy ringu na przycisku: ring schodzi, choć przycisk jest jeszcze w DOM', async () => {
    await startOn(skipFixture, '/watch/1');
    await tick();
    const button = element(SKIP);
    expect(ringed()).toEqual([button]);

    window.history.replaceState(null, '', '/browse');
    element('[data-uia="watch-video"]').removeAttribute('data-uia');
    const home = document.createElement('a');
    home.setAttribute('data-uia', 'nav-home');
    document.body.append(home);
    await settle();

    expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'browse', root: true } });
    expect(button.isConnected).toBe(true);
    expect(ringed()).toEqual([]);
  });
});
