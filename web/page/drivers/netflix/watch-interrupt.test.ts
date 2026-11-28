// @vitest-environment jsdom
// Nakładki przerywające odtwarzanie na `watch` („Czy nadal oglądasz?”, ekran po ostatnim odcinku) przez cały runtime, na ręcznych
// fixture'ach: prawdziwy `deliver`, tik, driver i koperta z bindingu. Struktury tych ekranów nikt nie zmierzył, więc reguła mówi,
// co jest odtwarzaczem, a resztę pokazanych przycisków w `WATCH_VIEW` traktuje jako nakładkę (7.28).
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { start, type PageConfig, type PageRuntime, type PageWindow } from '../../runtime/runtime';
import { SCREEN_CHECK_MS, TICK_MS } from '../../runtime/screen';
import { netflixDriver as staticDriver } from './driver';
import browseFixture from './fixtures/browse.html?raw';
import errorFixture from './fixtures/error.html?raw';
import limitFixture from './fixtures/limit.html?raw';
import seriesEndFixture from './fixtures/watch-series-end.html?raw';
import stillWatchingFixture from './fixtures/watch-still-watching.html?raw';
import nextFixture from './fixtures/watch-next-episode.html?raw';
import skipFixture from './fixtures/watch-skip-intro.html?raw';
import watchFixture from './fixtures/watch.html?raw';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };
const CONTINUE = '[data-uia="interrupt-autoplay-continue"]';
const SKIP = '[data-uia="player-skip-intro"]';
const NEXT = '[data-uia="next-episode-seamless-button-draining"]';
const CREDITS = '[data-uia="watch-credits-seamless-button"]';
const EXIT = '[data-uia="nfplayer-exit"]';
const NAV_BACK = '[data-uia="control-nav-back"]';
const VIEW = '[data-uia="watch-video"]';
const ERROR_ACTION = '.error-page--content--buttons button';

const rect = (left: number, top: number, width: number, height = 100) => ({ left, right: left + width, top, bottom: top + height, width, height }) as DOMRect;
const everything = () => [...document.querySelectorAll<HTMLElement>('*')];
const ringed = () => everything().filter((element) => element.style.getPropertyValue('box-shadow') !== '');
const element = (selector: string) => document.querySelector<HTMLElement>(selector)!;
const byText = (text: string) => [...document.querySelectorAll<HTMLElement>('button')].find((button) => button.textContent === text)!;
/** Kontener nakładki: rodzic jej przycisków w obu fixture'ach. */
const overlay = () => byText('Akcja 1').parentElement!;

// Nakładka, jej główna akcja i druga akcja; główna akcja na końcu serialu to pierwszy przycisk w DOM, bo żaden nie ma `continue`.
const SCREENS = [
  ['„Czy nadal oglądasz?”', stillWatchingFixture, () => element(CONTINUE), () => byText('Akcja 2')],
  ['koniec serialu', seriesEndFixture, () => byText('Akcja 1'), () => byText('Akcja 2')],
] as const;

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
let historyBack: ReturnType<typeof vi.fn<() => void>>;
let assign: ReturnType<typeof vi.fn<(path: string) => void>>;
let historyLength = 2;

const countClick = (event: Event) => {
  event.preventDefault();
  clicks.push(event.target!);
};

/** Prawdziwe okno z podstawioną nawigacją, bo jsdom nie nawiguje. Funkcje okna muszą dostać prawdziwe `this`. */
function testWindow(): PageWindow {
  const location = {
    get pathname() {
      return window.location.pathname;
    },
    assign: (path: string) => assign(path),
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

/** Sends a key and returns the `actionResult` target the driver answered with. */
const press = (key: string) => {
  const id = `a-${next++}`;
  runtime.deliver(JSON.stringify({ v: 1, type: 'action', id, payload: { key, repeat: false } }));
  const reply = sent.find((message) => message.type === 'actionResult' && message.id === id);
  return (reply?.payload as { target?: string } | undefined)?.target;
};
const trusted = () => sent.filter((message) => message.type === 'trustedKey').map((message) => message.payload);
const SPACE = { key: 'Space' };
const WATCH_SCREEN = { v: 1, type: 'screen', id: null, payload: { name: 'watch', root: false } };

function back(): { result: string; handled: unknown } {
  const id = `b-${next++}`;
  const result = runtime.deliver(JSON.stringify({ v: 1, type: 'back', id, payload: null }));
  const reply = sent.find((message) => message.type === 'backResult' && message.id === id);
  return { result, handled: (reply?.payload as { handled?: unknown } | undefined)?.handled };
}

/** Przycisk bez `data-uia` w kształcie przycisku nakładki, na ekranie. */
function plainButton(): HTMLButtonElement {
  const button = document.createElement('button');
  button.type = 'button';
  button.getBoundingClientRect = () => rect(600, 500, 150, 40);
  button.scrollIntoView = vi.fn();
  return button;
}

const SKIP_UIA = 'player-skip-intro';
const PROMPT_UIAS = [
  ['skip-intro button', SKIP_UIA],
  ['next-episode button', 'next-episode-seamless-button-draining'],
] as const;

/** A skip or next-episode button (`PROMPTS`) on the screen, outside the row of overlay buttons. */
function promptButton(uia: string): HTMLButtonElement {
  const button = plainButton();
  button.setAttribute('data-uia', uia);
  button.getBoundingClientRect = () => rect(1500, 700, 150, 40);
  return button;
}

/** An overlay shaped like "Czy nadal oglądasz?": a main action with `continue` and a second action beside it. */
function overlayDialog(): HTMLElement {
  const dialog = document.createElement('div');
  dialog.setAttribute('role', 'dialog');
  dialog.innerHTML = '<button data-uia="interrupt-autoplay-continue" type="button">Akcja 1</button><button type="button">Akcja 2</button>';
  [...dialog.querySelectorAll<HTMLElement>('button')].forEach((button, index) => {
    button.getBoundingClientRect = () => rect(700 + index * 300, 500, 200, 60);
    button.scrollIntoView = vi.fn();
  });
  return dialog;
}

/** Wychodzi z `watch` na `browse`: adres, bez `WATCH_VIEW` w DOM, z linkiem strony członka. */
async function leaveToBrowse(): Promise<void> {
  window.history.replaceState(null, '', '/browse');
  element(VIEW).removeAttribute('data-uia');
  const home = document.createElement('a');
  home.setAttribute('data-uia', 'nav-home');
  document.body.append(home);
  await settle();
  expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'browse', root: true } });
}

beforeEach(() => {
  vi.useFakeTimers();
  window.innerWidth = 1899;
  document.defaultView!.localStorage.clear();
  // jsdom nie nawiguje, więc znacznik przeładowania przeżyłby do następnego testu i uzbroił trzymanie.
  document.defaultView!.sessionStorage.clear();
  clicks = [];
  sent = [];
  historyBack = vi.fn<() => void>();
  assign = vi.fn<(path: string) => void>();
  historyLength = 2;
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

describe('ręczne fixture’y', () => {
  it.each(SCREENS)('%s: `recognizeScreen` to `watch`, nie `root`', (_name, html) => {
    const document = new DOMParser().parseFromString(html, 'text/html');
    expect(staticDriver.recognizeScreen({ document, location: { pathname: '/watch/1' } })).toEqual({ name: 'watch', root: false });
  });
});

describe('nakładka się pokazuje, bez klawisza', () => {
  it.each(SCREENS)('%s: w ciągu tiku ring na głównej akcji, 0 klików, 0 `trustedKey`, bez przewijania', async (_name, html, main) => {
    await startOn(html, '/watch/1');
    expect(sent.at(-1)).toEqual(WATCH_SCREEN);
    const scrolls = everything().map((item) => item.scrollIntoView);

    await tick();

    expect(ringed()).toEqual([main()]);
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
    for (const scroll of scrolls) expect(scroll).not.toHaveBeenCalled();
    expect(Object.hasOwn(main(), 'scrollIntoView')).toBe(false);
  });

  it('przycisk `continue` nie jest pierwszy w DOM: ring na nim', async () => {
    load(stillWatchingFixture, '/watch/1');
    byText('Akcja 2').after(element(CONTINUE));
    expect(byText('Akcja 2').compareDocumentPosition(element(CONTINUE)) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    await startRuntime();

    await tick();

    expect(ringed()).toEqual([element(CONTINUE)]);
  });

  it('`continue` bez względu na wielkość liter', async () => {
    load(seriesEndFixture, '/watch/1');
    byText('Akcja 2').setAttribute('data-uia', 'interrupt-autoplay-CONTINUE');
    await startRuntime();

    await tick();

    expect(ringed()).toEqual([byText('Akcja 2')]);
  });

  it('koniec serialu: ring nie staje na napisach, wyjściu ani kontrolkach', async () => {
    await startOn(seriesEndFixture, '/watch/1');
    for (const chrome of [CREDITS, EXIT, NAV_BACK]) {
      expect(element(chrome).compareDocumentPosition(byText('Akcja 1')) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
      expect(element(chrome).getBoundingClientRect().width).toBeGreaterThan(0);
    }

    await tick(3);

    expect(ringed()).toEqual([byText('Akcja 1')]);
  });
});

describe('strzałki na nakładce', () => {
  it.each(SCREENS)('%s, jeden wiersz: prawo, lewo i brzeg; góra i dół stoją; 0 `trustedKey`, 0 klików, bez przewijania', async (_name, html, main, other) => {
    await startOn(html, '/watch/1');
    await tick();
    // Ring z tiku oddał `scrollIntoView` głównej akcji prototypowi, więc szpiedzy od nowa.
    const scrolls = everything().map((item) => (item.scrollIntoView = vi.fn()));

    press('right');
    expect(ringed()).toEqual([other()]);
    press('right');
    expect(ringed()).toEqual([other()]);
    press('up');
    expect(ringed()).toEqual([other()]);
    press('down');
    expect(ringed()).toEqual([other()]);
    press('left');
    expect(ringed()).toEqual([main()]);
    press('left');
    expect(ringed()).toEqual([main()]);

    expect(trusted()).toEqual([]);
    expect(clicks).toEqual([]);
    for (const scroll of scrolls) expect(scroll).not.toHaveBeenCalled();
    expect([main(), other()].some((button) => Object.hasOwn(button, 'scrollIntoView'))).toBe(false);
  });

  it('dwa wiersze (`lineRows`): dół i góra przechodzą, bok i brzeg stoją', async () => {
    load(stillWatchingFixture, '/watch/1');
    element(CONTINUE).getBoundingClientRect = () => rect(800, 400, 150, 40);
    byText('Akcja 2').getBoundingClientRect = () => rect(800, 500, 150, 40);
    await startRuntime();
    await tick();
    expect(ringed()).toEqual([element(CONTINUE)]);

    press('up');
    expect(ringed()).toEqual([element(CONTINUE)]);
    press('down');
    expect(ringed()).toEqual([byText('Akcja 2')]);
    press('down');
    expect(ringed()).toEqual([byText('Akcja 2')]);
    press('left');
    press('right');
    expect(ringed()).toEqual([byText('Akcja 2')]);
    press('up');
    expect(ringed()).toEqual([element(CONTINUE)]);

    expect(trusted()).toEqual([]);
    expect(clicks).toEqual([]);
  });

  it('ring przesunięty przez użytkownika zostaje po tikach', async () => {
    await startOn(seriesEndFixture, '/watch/1');
    await tick();
    press('right');

    await tick(4);

    expect(ringed()).toEqual([byText('Akcja 2')]);
  });
});

describe('OK na nakładce', () => {
  it.each(SCREENS)('%s, ring na drugim przycisku: 1 klik w niego, 0 `trustedKey`, bez `play()`', async (_name, html, _main, other) => {
    await startOn(html, '/watch/1');
    await tick();
    const video = document.querySelector('video')!;
    Object.defineProperty(video, 'paused', { configurable: true, value: true });
    const play = vi.spyOn(video, 'play').mockResolvedValue();
    press('right');

    expect(press('ok')).toBe('overlay');

    expect(clicks).toEqual([other()]);
    expect(trusted()).toEqual([]);
    expect(play).not.toHaveBeenCalled();
  });

  it.each(SCREENS)('%s, ring na głównej akcji na grającym wideo: 1 klik w nią, 0 `trustedKey`', async (_name, html, main) => {
    await startOn(html, '/watch/1');
    await tick();

    press('ok');

    expect(clicks).toEqual([main()]);
    expect(trusted()).toEqual([]);
  });
});

describe('klawisz przed tikiem', () => {
  it.each(['ok', 'left', 'right', 'up', 'down'])('bez ringu, %s: ring na głównej akcji, bez kliku, bez `trustedKey`, bez przewijania', async (key) => {
    await startOn(stillWatchingFixture, '/watch/1');
    expect(ringed()).toEqual([]);
    const scroll = element(CONTINUE).scrollIntoView;

    press(key);

    expect(ringed()).toEqual([element(CONTINUE)]);
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
    expect(scroll).not.toHaveBeenCalled();
  });

  it('ring z poprzedniego ekranu: OK stawia ring na głównej akcji, bez kliku; po zniknięciu nakładki 0 ringów', async () => {
    await startOn(browseFixture, '/browse');
    press('down');
    const [card] = ringed();
    expect(card).toBeDefined();
    const view = document.createElement('div');
    view.setAttribute('data-uia', 'watch-video');
    const buttons = [plainButton(), plainButton()];
    buttons[1]!.getBoundingClientRect = () => rect(800, 500, 150, 40);
    view.append(...buttons);
    document.body.append(view);
    window.history.replaceState(null, '', '/watch/1');
    await settle();
    expect(sent.at(-1)).toEqual(WATCH_SCREEN);

    press('ok');
    expect(ringed()).toEqual([buttons[0]]);
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);

    for (const button of buttons) button.remove();
    await tick();
    expect(ringed()).toEqual([]);
  });
});

describe('przycisk z ringiem znika, reszta nakładki zostaje', () => {
  it.each([
    ['ukryty `visibility`', (button: HTMLElement) => button.style.setProperty('visibility', 'hidden')],
    [
      'szerokość 0',
      (button: HTMLElement) => {
        button.getBoundingClientRect = () => rect(600, 300, 0, 40);
      },
    ],
    ['usunięty', (button: HTMLElement) => button.remove()],
  ])('%s: po tiku ring na głównej akcji', async (_name, hide) => {
    await startOn(seriesEndFixture, '/watch/1');
    await tick();
    press('right');
    expect(ringed()).toEqual([byText('Akcja 2')]);

    hide(byText('Akcja 2'));
    await tick();

    expect(ringed()).toEqual([byText('Akcja 1')]);
    expect(clicks).toEqual([]);
  });
});

describe('nakładka znika', () => {
  const HIDE = [
    ['usunięta', () => overlay().remove()],
    ['ukryta `visibility`', () => overlay().style.setProperty('visibility', 'hidden')],
    [
      'szerokość 0',
      () => {
        for (const button of overlay().querySelectorAll('button')) button.getBoundingClientRect = () => rect(600, 300, 0, 40);
      },
    ],
  ] as const;

  const CASES = SCREENS.flatMap(([screen, html]) => HIDE.map(([how, hide]) => [`${screen}, ${how}`, html, hide] as const));

  it.each(CASES)('%s: po tiku 0 ringów, OK to jeden `Space`, a bok to `ArrowLeft`/`ArrowRight`', async (_name, html, hide) => {
    await startOn(html, '/watch/1');
    await tick();
    expect(ringed()).toHaveLength(1);

    hide();
    await tick();
    expect(ringed()).toEqual([]);

    press('ok');
    press('left');
    press('right');

    expect(trusted()).toEqual([SPACE, { key: 'ArrowLeft' }, { key: 'ArrowRight' }]);
    expect(clicks).toEqual([]);
    expect(ringed()).toEqual([]);
  });

  it.each(CASES)('%s tuż przed OK, bez tiku: `Space`, 0 klików, 0 ringów', async (_name, html, hide) => {
    await startOn(html, '/watch/1');
    await tick();
    expect(ringed()).toHaveLength(1);

    hide();
    press('ok');

    expect(trusted()).toEqual([SPACE]);
    expect(clicks).toEqual([]);
    expect(ringed()).toEqual([]);
  });
});

describe('Back na nakładce', () => {
  it.each(SCREENS)('%s, jest historia: `history.back()`, `handled`, 0 klików, 0 `trustedKey`', async (_name, html) => {
    await startOn(html, '/watch/1');
    await tick();

    expect(back()).toEqual({ result: 'handled', handled: true });

    expect(historyBack).toHaveBeenCalledTimes(1);
    expect(assign).not.toHaveBeenCalled();
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
  });

  it.each(SCREENS)('%s, `history.length` 1: `navigate(/browse)`, `handled`, 0 klików', async (_name, html) => {
    historyLength = 1;
    await startOn(html, '/watch/1');
    await tick();

    expect(back().handled).toBe(true);

    expect(assign).toHaveBeenCalledExactlyOnceWith('/browse');
    expect(historyBack).not.toHaveBeenCalled();
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
  });
});

describe('wyjście z `watch`', () => {
  it.each(SCREENS)('%s, ring na nakładce: ring schodzi, choć przycisk jest jeszcze w DOM', async (_name, html, main) => {
    await startOn(html, '/watch/1');
    await tick();
    const button = main();
    expect(ringed()).toEqual([button]);

    await leaveToBrowse();

    expect(button.isConnected).toBe(true);
    expect(ringed()).toEqual([]);
  });
});

describe('wyjście przed pierwszym `screen` `watch`', () => {
  it('klawisz na `/watch` z nakładką, zanim `watch` zgłoszono, potem `browse`: 0 ringów, choć przycisk jest w DOM', async () => {
    load(stillWatchingFixture, '/watch/1');
    vi.resetModules();
    const { netflixDriver } = await import('./driver');
    (window as unknown as Record<string, unknown>).__msBridge = (json: string) => sent.push(JSON.parse(json) as (typeof sent)[number]);
    runtime = start(config, testWindow(), { netflix: netflixDriver })!;
    expect(sent.filter((message) => message.type === 'screen')).toEqual([]);

    press('ok');
    const button = element(CONTINUE);
    expect(ringed()).toEqual([button]);
    expect(clicks).toEqual([]);

    await leaveToBrowse();

    expect(sent.filter((message) => message.type === 'screen')).toHaveLength(1);
    expect(button.isConnected).toBe(true);
    expect(ringed()).toEqual([]);
  });
});

describe('pierwszeństwo (W6, DW-219)', () => {
  // An overlay from the SCREENS fixtures plus a skip or next-episode button: the W6 chain gives the ring and OK to the overlay.
  const BOTH = SCREENS.flatMap(([screen, html, main, other]) =>
    PROMPT_UIAS.map(([prompt, uia]) => [`${screen} with ${prompt}`, html, uia, main, other] as const),
  );

  async function startBoth(html: string, uia: string): Promise<HTMLElement> {
    load(html, '/watch/1');
    const prompt = promptButton(uia);
    element('[data-uia="player"]').append(prompt);
    await startRuntime();
    return prompt;
  }

  it.each(BOTH)('%s, tick: ring on the overlay main action, none on the prompt, 0 clicks, 0 `trustedKey`', async (_name, html, uia, main) => {
    const prompt = await startBoth(html, uia);

    await tick();

    expect(ringed()).toEqual([main()]);
    expect(ringed()).not.toContain(prompt);
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
  });

  it.each(BOTH)('%s, OK: 1 click on the main action, 0 on the prompt, 0 `trustedKey`, result `overlay`', async (_name, html, uia, main) => {
    const prompt = await startBoth(html, uia);
    await tick();

    expect(press('ok')).toBe('overlay');

    expect(clicks).toEqual([main()]);
    expect(clicks).not.toContain(prompt);
    expect(trusted()).toEqual([]);
  });

  it.each(BOTH)('%s, ←/→: the ring walks the overlay buttons, stops at the edge, 0 `trustedKey`', async (_name, html, uia, main, other) => {
    await startBoth(html, uia);
    await tick();

    expect(press('right')).toBe('ring');
    expect(ringed()).toEqual([other()]);
    expect(press('right')).toBe('none');
    expect(ringed()).toEqual([other()]);
    expect(press('left')).toBe('ring');
    expect(ringed()).toEqual([main()]);

    expect(trusted()).toEqual([]);
    expect(clicks).toEqual([]);
  });

  it.each(BOTH)('%s, key before the tick: ring on the main action, result `ring`, 0 clicks, 0 `trustedKey`', async (_name, html, uia, main) => {
    await startBoth(html, uia);

    expect(press('left')).toBe('ring');

    expect(ringed()).toEqual([main()]);
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
  });

  it.each(PROMPT_UIAS)('overlay beside `control-audio-subtitle`, %s: ↓ stays on the overlay, clicks no subtitles and opens no panel', async (_name, uia) => {
    load(skipFixture, '/watch/1');
    element('[data-uia="player"]').append(overlayDialog());
    if (uia !== SKIP_UIA) element(SKIP).replaceWith(promptButton(uia));
    await startRuntime();
    await tick();
    expect(ringed()).toEqual([element(CONTINUE)]);

    expect(press('down')).toBe('none');
    expect(press('right')).toBe('ring');

    expect(ringed()).toEqual([byText('Akcja 2')]);
    expect(press('down')).toBe('none');
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([]);
    expect(document.querySelector('[data-uia="selector-audio-subtitle"]')).toBeNull();
  });

  it('overlay after a prompt: the ring moves from the prompt to the overlay main action', async () => {
    load(skipFixture, '/watch/1');
    await startRuntime();
    await tick();
    expect(ringed()).toEqual([element(SKIP)]);

    element('[data-uia="player"]').append(overlayDialog());
    await tick();

    expect(ringed()).toEqual([element(CONTINUE)]);
    expect(press('ok')).toBe('overlay');
    expect(clicks).toEqual([element(CONTINUE)]);
  });

  it('overlay shows with the ring on the prompt, key before the tick: the first OK only rings the overlay, the second clicks it', async () => {
    load(skipFixture, '/watch/1');
    await startRuntime();
    await tick();
    expect(ringed()).toEqual([element(SKIP)]);

    element('[data-uia="player"]').append(overlayDialog());

    expect(press('ok')).toBe('ring');
    expect(clicks).toEqual([]);
    expect(ringed()).toEqual([element(CONTINUE)]);
    expect(press('ok')).toBe('overlay');
    expect(clicks).toEqual([element(CONTINUE)]);
    expect(trusted()).toEqual([]);
  });

  it('overlay gone, prompt stays: the ring returns to the prompt and OK clicks it (R5)', async () => {
    load(skipFixture, '/watch/1');
    const dialog = overlayDialog();
    element('[data-uia="player"]').append(dialog);
    await startRuntime();
    await tick();
    expect(ringed()).toEqual([element(CONTINUE)]);

    dialog.remove();
    await tick();

    expect(ringed()).toEqual([element(SKIP)]);
    expect(press('ok')).toBe('prompt');
    expect(clicks).toEqual([element(SKIP)]);
    expect(trusted()).toEqual([]);
  });

  it('overlay gone, prompt stays: a key before the tick also rings the prompt and OK clicks it', async () => {
    load(skipFixture, '/watch/1');
    const dialog = overlayDialog();
    element('[data-uia="player"]').append(dialog);
    await startRuntime();
    await tick();

    dialog.remove();

    expect(press('ok')).toBe('prompt');
    expect(clicks).toEqual([element(SKIP)]);
  });

  it('skip prompt alone: R5, ring on the prompt, OK clicks it, the side arrows are player keys', async () => {
    load(skipFixture, '/watch/1');
    await startRuntime();

    await tick();
    expect(ringed()).toEqual([element(SKIP)]);

    press('left');
    expect(trusted()).toEqual([{ key: 'ArrowLeft' }]);
    expect(ringed()).toEqual([element(SKIP)]);

    press('ok');
    expect(clicks).toEqual([element(SKIP)]);
    expect(trusted()).toEqual([{ key: 'ArrowLeft' }]);
  });

  // D1 (plan 13.5): the driver cannot tell a foreign button from an overlay, so a foreign button beside the skip prompt is an overlay.
  it('false overlay (a foreign button without `data-uia` beside the prompt): the ring and OK belong to it, the prompt is not clicked', async () => {
    load(skipFixture, '/watch/1');
    const foreign = plainButton();
    element(VIEW).append(foreign);
    await startRuntime();

    await tick();
    expect(ringed()).toEqual([foreign]);

    press('left');
    expect(trusted()).toEqual([]);
    expect(press('ok')).toBe('overlay');
    expect(clicks).toEqual([foreign]);
    expect(trusted()).toEqual([]);
  });

  it('false overlay gone: the ring returns to the skip prompt and OK clicks it', async () => {
    load(skipFixture, '/watch/1');
    const foreign = plainButton();
    element(VIEW).append(foreign);
    await startRuntime();
    await tick();
    expect(ringed()).toEqual([foreign]);

    foreign.remove();
    await tick();

    expect(ringed()).toEqual([element(SKIP)]);
    expect(press('ok')).toBe('prompt');
    expect(clicks).toEqual([element(SKIP)]);
  });

  it('prompt gone while an overlay shows: the ring stays on the overlay', async () => {
    load(skipFixture, '/watch/1');
    const button = plainButton();
    element(VIEW).append(button);
    await startRuntime();
    await tick();
    expect(ringed()).toEqual([button]);

    element(SKIP).remove();
    await tick();

    expect(ringed()).toEqual([button]);
  });

  it.each([
    ['`error`', errorFixture],
    ['`limit`', limitFixture],
  ])('%s with overlay buttons and a skip prompt in `WATCH_VIEW`: ring and OK on the error main action', async (_name, html) => {
    load(html, '/watch/1');
    element(VIEW).append(plainButton(), plainButton(), promptButton(SKIP_UIA));
    await startRuntime();
    const main = element(ERROR_ACTION);
    expect(ringed()).toEqual([main]);

    await tick(3);
    expect(ringed()).toEqual([main]);

    press('ok');

    expect(clicks).toEqual([main]);
    expect(trusted()).toEqual([]);
  });
});

describe('same przyciski odtwarzacza', () => {
  it.each([
    ['`watch.html`', watchFixture, null],
    ['czołówka bez przycisku pominięcia', skipFixture, SKIP],
    ['napisy bez następnego odcinka', nextFixture, NEXT],
  ])('%s: bez ringu, OK to `Space`', async (_name, html, removed) => {
    load(html, '/watch/1');
    if (removed !== null) element(removed).remove();
    await startRuntime();

    await tick(2);
    expect(ringed()).toEqual([]);

    press('ok');

    expect(trusted()).toEqual([SPACE]);
    expect(clicks).toEqual([]);
    expect(ringed()).toEqual([]);
  });

  // Żywa kontrola 20261106-013906: po klawiszu pasek kontrolek pokazuje suwak osi czasu, a reguła wzięła go za nakładkę.
  it.each([
    ['suwak `timeline-knob` w osi czasu', ['timeline', 'timeline-bar']],
    ['zwykły przycisk wprost w `controls-standard`', []],
  ] as const)('pasek kontrolek, %s: 0 ringów, OK to `Space`, bok to `ArrowLeft`/`ArrowRight`, 0 klików', async (_name, path) => {
    load(watchFixture, '/watch/1');
    const bar = document.createElement('div');
    bar.setAttribute('data-uia', 'controls-standard');
    let parent: HTMLElement = bar;
    for (const uia of path) {
      const child = document.createElement('div');
      child.setAttribute('data-uia', uia);
      parent.append(child);
      parent = child;
    }
    const button = document.createElement('button');
    if (path.length > 0) {
      button.setAttribute('data-uia', 'timeline-knob');
      button.setAttribute('role', 'slider');
    }
    button.getBoundingClientRect = () => rect(1036, 949, 15, 15);
    button.scrollIntoView = vi.fn();
    parent.append(button);
    element(VIEW).append(bar);
    await startRuntime();

    await tick(3);
    expect(ringed()).toEqual([]);

    press('ok');
    press('left');
    press('right');

    expect(trusted()).toEqual([SPACE, { key: 'ArrowLeft' }, { key: 'ArrowRight' }]);
    expect(clicks).toEqual([]);
    expect(ringed()).toEqual([]);
  });

  it('przycisk w środku przycisku odtwarzacza nie jest nakładką', async () => {
    load(watchFixture, '/watch/1');
    const inner = document.createElement('span');
    inner.setAttribute('role', 'button');
    inner.getBoundingClientRect = () => rect(600, 500, 150, 40);
    element(NAV_BACK).append(inner);
    await startRuntime();

    await tick(2);
    press('ok');

    expect(ringed()).toEqual([]);
    expect(trusted()).toEqual([SPACE]);
  });
});

describe('nakładka poza `WATCH_VIEW` albo na innym ekranie', () => {
  it('`/watch`, przycisk poza `WATCH_VIEW`: tik nic nie robi, OK to `Space`', async () => {
    load(watchFixture, '/watch/1');
    document.body.append(plainButton());
    await startRuntime();

    await tick(3);
    press('ok');

    expect(ringed()).toEqual([]);
    expect(clicks).toEqual([]);
    expect(trusted()).toEqual([SPACE]);
  });

  it('`/browse` z `WATCH_VIEW` i przyciskiem w nim: ring bez zmian', async () => {
    load(browseFixture, '/browse');
    const view = document.createElement('div');
    view.setAttribute('data-uia', 'watch-video');
    const button = plainButton();
    view.append(button);
    document.body.append(view);
    await startRuntime();
    const before = ringed();

    await tick(4);

    expect(ringed()).toEqual(before);
    expect(ringed()).not.toContain(button);
    expect(clicks).toEqual([]);
  });

  it('ring obcy bez nakładki: tik go nie zdejmuje, a wyjście z `watch` też nie', async () => {
    await startOn(browseFixture, '/browse');
    press('down');
    const [card] = ringed();
    const view = document.createElement('div');
    view.setAttribute('data-uia', 'watch-video');
    document.body.append(view);
    window.history.replaceState(null, '', '/watch/1');
    await settle();
    expect(sent.at(-1)).toEqual(WATCH_SCREEN);

    await tick(4);
    expect(ringed()).toEqual([card]);

    await leaveToBrowse();
    expect(ringed()).toEqual([card]);
  });
});
