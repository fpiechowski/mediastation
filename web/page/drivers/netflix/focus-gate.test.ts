// @vitest-environment jsdom
// Bramka profili oraz główna akcja `limit` i `error` na fixture'ach, przez cały runtime. jsdom nie liczy układu, więc rozmiary są
// z pomiaru w planie. Fixture ma pusty sufiks `data-uia`, bo strażnik zakazuje identyfikatora, więc kafelki dostają go tutaj.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { start, type PageConfig, type PageRuntime } from '../../runtime/runtime';
import { SCREEN_CHECK_MS, UNRECOGNIZED_AFTER_MS } from '../../runtime/screen';
import browse from './fixtures/browse.html?raw';
import errorFixture from './fixtures/error.html?raw';
import limitFixture from './fixtures/limit.html?raw';
import loginFixture from './fixtures/login.html?raw';
import modalFixture from './fixtures/modal.html?raw';
import profiles from './fixtures/profiles.html?raw';

const VIEWPORT = 1899;
const LAST_PROFILE_KEY = 'ms-netflix-last-profile';
const TILE_IDS = ['profile-selector+tile-A', 'profile-selector+tile-B', 'profile-selector+tile-C', 'profile-selector+tile-D'];
const MODAL_SELECTOR = '[data-uia="modal-motion-container-DETAIL_MODAL"]';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };

const rect = (left: number, top: number, width: number, height = 100) => ({ left, right: left + width, top, bottom: top + height, width, height }) as DOMRect;
const stub = (element: Element, box: DOMRect) => {
  element.getBoundingClientRect = () => box;
};
const everything = () => [...document.querySelectorAll<HTMLElement>('*')];
const ringed = () => everything().filter((element) => element.style.getPropertyValue('box-shadow') !== '');
const tiles = () => [...document.querySelectorAll<HTMLElement>('button[data-uia^="profile-selector+tile-"]')];
const uia = (name: string) => document.querySelector<HTMLElement>(`[data-uia="${name}"]`)!;
const firstCard = () => document.querySelector<HTMLElement>('[data-uia^="carousel-row-section"] a[data-uia$="-card"]')!;
const errorButtons = () => [...document.querySelectorAll<HTMLElement>('.error-page--content--buttons button')];
const remembered = () => document.defaultView!.localStorage.getItem(LAST_PROFILE_KEY);

/** Pomiar: kafelki od x = 534 co 168, y = 660, 160×206; `add` w tym samym wierszu, `manage` pod nim. Reszta widoczna, w kolejności dokumentu. */
function layout(root: ParentNode = document): void {
  [...root.querySelectorAll('a, button, [role="button"]')].forEach((element, index) => stub(element, rect(20 + (index % 8) * 200, 300, 150, 40)));
  document.querySelectorAll('[data-uia^="carousel-row-section"]').forEach((row, line) => {
    row.querySelectorAll('a[data-uia$="-card"]').forEach((card, index) => stub(card, rect(60 + index * 256, 300 + line * 200, 248)));
  });
  const shown = tiles();
  shown.forEach((tile, index) => stub(tile, rect(534 + index * 168, 660, 160, 206)));
  if (shown.length > 0) {
    stub(uia('profile-selector+add'), rect(534 + shown.length * 168, 660, 160, 206));
    stub(uia('profile-gate-screen+manage'), rect(800, 900, 300, 50));
  }
}

function identify(root: ParentNode = document): void {
  root.querySelectorAll<HTMLElement>('button[data-uia="profile-selector+tile-"]').forEach((tile, index) => tile.setAttribute('data-uia', TILE_IDS[index]!));
}

function prepare(): void {
  identify();
  for (const element of everything()) element.scrollIntoView = vi.fn();
  layout();
}

function load(html: string, path: string): void {
  document.documentElement.innerHTML = new DOMParser().parseFromString(html, 'text/html').documentElement.innerHTML;
  window.history.replaceState(null, '', path);
  prepare();
}

let runtime: PageRuntime;
let next = 0;
const press = (key: string) => runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: `g-${next++}`, payload: { key, repeat: false } }));
const settle = async () => {
  await vi.advanceTimersByTimeAsync(SCREEN_CHECK_MS + 1);
};
const pastDeadline = async () => {
  await vi.advanceTimersByTimeAsync(UNRECOGNIZED_AFTER_MS + SCREEN_CHECK_MS);
};

// Liczone na `document`, więc widać każdy klik na stronie, a `preventDefault` trzyma jsdom z dala od nawigacji po `a`.
let clicks: EventTarget[] = [];
let focusins: EventTarget[] = [];
let pageErrors: unknown[] = [];
const countClick = (event: Event) => {
  event.preventDefault();
  clicks.push(event.target!);
};
const countFocusin = (event: Event) => focusins.push(event.target!);
const countError = (event: ErrorEvent) => {
  event.preventDefault();
  pageErrors.push(event.error);
};

// Okno jest wspólne dla testów, więc poprzedni runtime musi zamilknąć: jego silnik narysowałby drugi ring.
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

/** Każdy test to świeży dokument, więc stan modułu drivera nie przeżywa, tak jak w produkcie po nawigacji. */
async function startOn(html: string, path: string): Promise<void> {
  load(html, path);
  await startRuntime();
}

async function startRuntime(): Promise<void> {
  vi.resetModules();
  const { netflixDriver } = await import('./driver');
  runtime = start(config, window, { netflix: netflixDriver })!;
  await settle();
}

beforeEach(() => {
  vi.useFakeTimers();
  window.innerWidth = VIEWPORT;
  document.defaultView!.localStorage.clear();
  // jsdom nie nawiguje, więc znacznik przeładowania przeżyłby do następnego testu i uzbroił trzymanie.
  document.defaultView!.sessionStorage.clear();
  clicks = [];
  focusins = [];
  pageErrors = [];
  document.addEventListener('click', countClick);
  document.addEventListener('focusin', countFocusin);
  document.defaultView!.addEventListener('error', countError);
  for (const target of [window, document] as unknown as Listening[]) spies.push({ target, spy: vi.spyOn(target, 'addEventListener') as never });
});

afterEach(() => {
  for (const { target, spy } of spies.splice(0)) {
    for (const call of spy.mock.calls) (target.removeEventListener as (...args: unknown[]) => void)(...call);
  }
  document.removeEventListener('click', countClick);
  document.removeEventListener('focusin', countFocusin);
  document.defaultView!.removeEventListener('error', countError);
  for (const observer of observers.splice(0)) observer.disconnect();
  vi.useRealTimers();
  vi.restoreAllMocks();
});

/** Dopina bramkę z fixture'a do bieżącej strony, jak Netflix po wybudzeniu. */
function drawGate(): HTMLElement {
  const source = new DOMParser().parseFromString(profiles, 'text/html').querySelector('[data-uia="profile-gate-screen"]')!;
  const gate = document.importNode(source, true) as HTMLElement;
  document.body.append(gate);
  prepare();
  return gate;
}

/** Przerysowanie przez stronę: te same elementy, nowe węzły bez stylu inline, ten sam ekran, więc `onScreen` się nie budzi. */
function redraw(element: Element): void {
  const fresh = element.cloneNode(true) as Element;
  for (const node of [fresh, ...fresh.querySelectorAll('[style]')]) node.removeAttribute('style');
  element.replaceWith(fresh);
  prepare();
}

const redrawGate = () => redraw(uia('profile-selector'));

describe('bramka profili', () => {
  it('bez zapamiętania: ring na pierwszym kafelku bez klawisza, bez kliku', async () => {
    await startOn(profiles, '/browse');

    expect(ringed()).toEqual([tiles()[0]]);
    expect(clicks).toEqual([]);
    expect(focusins).toEqual([]);
    expect(remembered()).toBeNull();
  });

  it('z zapamiętaniem: ring na tym kafelku bez klawisza, bez kliku', async () => {
    document.defaultView!.localStorage.setItem(LAST_PROFILE_KEY, TILE_IDS[2]!);

    await startOn(profiles, '/browse');

    expect(ringed()).toEqual([tiles()[2]]);
    expect(clicks).toEqual([]);
  });

  it('zapamiętany profil zniknął: ring na pierwszym', async () => {
    document.defaultView!.localStorage.setItem(LAST_PROFILE_KEY, 'profile-selector+tile-Z');

    await startOn(profiles, '/browse');

    expect(ringed()).toEqual([tiles()[0]]);
  });

  describe('`localStorage` rzuca', () => {
    const denied = () => {
      throw new Error('denied');
    };

    it.each([
      ['getter', () => vi.spyOn(document.defaultView!, 'localStorage', 'get').mockImplementation(denied)],
      ['getItem i setItem', () => [vi.spyOn(Storage.prototype, 'getItem').mockImplementation(denied), vi.spyOn(Storage.prototype, 'setItem').mockImplementation(denied)]],
    ])('%s: ring na pierwszym, OK dalej klika, bez wyjątku na stronie', async (_name, breakStorage) => {
      breakStorage();

      await startOn(profiles, '/browse');
      expect(ringed()).toEqual([tiles()[0]]);

      expect(press('right')).toBe('handled');
      expect(ringed()).toEqual([tiles()[1]]);

      expect(press('ok')).toBe('handled');
      expect(clicks).toEqual([tiles()[1]]);
      expect(ringed()).toEqual([tiles()[1]]);
      expect(pageErrors).toEqual([]);
    });
  });

  it('OK na kafelku: dokładnie jeden klik tego kafelka, zapis, ring zostaje; kolejne OK ponawia, gdy klik był bez skutku', async () => {
    await startOn(profiles, '/browse');
    press('right');

    expect(press('ok')).toBe('handled');

    expect(clicks).toEqual([tiles()[1]]);
    expect(remembered()).toBe(TILE_IDS[1]);
    expect(ringed()).toEqual([tiles()[1]]);

    press('ok');
    expect(clicks).toEqual([tiles()[1], tiles()[1]]);
  });

  it('klik myszą w kafelek: zapis tego kafelka, driver nie klika, ring nie idzie za myszą', async () => {
    await startOn(profiles, '/browse');
    const inner = document.createElement('span');
    tiles()[3]!.append(inner);

    inner.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true }));

    expect(remembered()).toBe(TILE_IDS[3]);
    expect(clicks).toEqual([inner]);
    expect(ringed()).toEqual([tiles()[0]]);
  });

  it.each(['profile-selector+add', 'profile-gate-screen+manage'])('klik myszą w %s: klucz bez zmian', async (name) => {
    document.defaultView!.localStorage.setItem(LAST_PROFILE_KEY, TILE_IDS[2]!);
    await startOn(profiles, '/browse');

    uia(name).dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true }));

    expect(remembered()).toBe(TILE_IDS[2]);
  });

  it('klik bez elementu (`document`): bez wyjątku', async () => {
    await startOn(profiles, '/browse');

    document.dispatchEvent(new MouseEvent('click', { bubbles: true }));

    expect(pageErrors).toEqual([]);
    expect(remembered()).toBeNull();
  });

  it('lewo i prawo: kolejny kafelek, krawędź stoi, `add` nie jest celem', async () => {
    await startOn(profiles, '/browse');

    for (const index of [1, 2, 3, 3, 3]) {
      expect(press('right')).toBe('handled');
      expect(ringed()).toEqual([tiles()[index]]);
    }
    for (const index of [2, 1, 0, 0]) {
      expect(press('left')).toBe('handled');
      expect(ringed()).toEqual([tiles()[index]]);
    }
    expect(uia('profile-selector+add').style.getPropertyValue('box-shadow')).toBe('');
    expect(clicks).toEqual([]);
  });

  it.each(['up', 'down'])('%s: ring stoi, handled, `manage` nie jest celem', async (key) => {
    await startOn(profiles, '/browse');
    press('right');

    expect(press(key)).toBe('handled');

    expect(ringed()).toEqual([tiles()[1]]);
    expect(uia('profile-gate-screen+manage').style.getPropertyValue('box-shadow')).toBe('');
  });

  it.each(['up', 'down', 'left', 'right', 'ok'])('klawisz %s bez ringu po przerysowaniu: tylko ring na zapamiętanym, bez kliku', async (key) => {
    document.defaultView!.localStorage.setItem(LAST_PROFILE_KEY, TILE_IDS[2]!);
    await startOn(profiles, '/browse');
    redrawGate();
    expect(ringed()).toEqual([]);

    expect(press(key)).toBe('handled');

    expect(ringed()).toEqual([tiles()[2]]);
    expect(clicks).toEqual([]);
  });

  it('OK bez ringu po przerysowaniu bez zapamiętania: ring na pierwszym, bez kliku', async () => {
    await startOn(profiles, '/browse');
    redrawGate();

    press('ok');

    expect(ringed()).toEqual([tiles()[0]]);
    expect(clicks).toEqual([]);
  });

  it('ring poza kafelkami: karta z ringiem pod bramką, OK stawia ring na kafelku i niczego nie klika', async () => {
    await startOn(browse, '/browse');
    press('down');
    const card = firstCard();
    expect(ringed()).toEqual([card]);
    drawGate();

    press('ok');

    expect(ringed()).toEqual([tiles()[0]]);
    expect(clicks).toEqual([]);
    expect(card.style.getPropertyValue('box-shadow')).toBe('');
  });

  it('powrót na bramkę w tym samym dokumencie: ring na zapamiętanym bez klawisza, pamiętana karta nie dostaje ringu', async () => {
    document.defaultView!.localStorage.setItem(LAST_PROFILE_KEY, TILE_IDS[2]!);
    await startOn(browse, '/browse');
    press('down');
    const card = firstCard();
    press('ok');
    expect(clicks).toEqual([card]);
    expect(ringed()).toEqual([]);

    const gate = drawGate();
    await settle();

    expect(ringed()).toEqual([tiles()[2]]);
    expect(clicks).toEqual([card]);
    expect(card.style.getPropertyValue('box-shadow')).toBe('');

    // Po wyborze profilu strona jest innego profilu, więc karta sprzed bramki też nie wraca.
    gate.remove();
    await settle();

    expect(ringed()).toEqual([]);
  });

  it('powrót na bramkę w nowym dokumencie: ten sam kafelek', async () => {
    await startOn(profiles, '/browse');
    press('right');
    press('right');
    press('ok');
    for (const observer of observers.splice(0)) observer.disconnect();

    await startOn(profiles, '/browse');

    expect(ringed()).toEqual([tiles()[2]]);
    expect(clicks).toHaveLength(1);
  });

  it('`onScreen` przenosi ring stojący poza kafelkami: ring na zapamiętanym, bez kliku, karta bez ringu', async () => {
    document.defaultView!.localStorage.setItem(LAST_PROFILE_KEY, TILE_IDS[2]!);
    await startOn(browse, '/browse');
    press('down');
    const card = firstCard();
    drawGate();

    await settle();

    expect(ringed()).toEqual([tiles()[2]]);
    expect(clicks).toEqual([]);
    expect(card.style.getPropertyValue('box-shadow')).toBe('');
  });

  it('bramka nad polem z fokusem DOM: pole oddaje fokus', async () => {
    await startOn(browse, '/browse');
    const field = uia('navigation+actions+search+input');
    field.focus();
    expect(document.activeElement).toBe(field);
    drawGate();

    await settle();

    expect(ringed()).toEqual([tiles()[0]]);
    expect(document.activeElement).not.toBe(uia('navigation+actions+search+input'));
  });

  it('zapis idzie w capture: `stopPropagation` na kafelku go nie zatrzymuje', async () => {
    await startOn(profiles, '/browse');
    tiles()[1]!.addEventListener('click', (event) => event.stopPropagation());
    press('right');

    press('ok');

    expect(remembered()).toBe(TILE_IDS[1]);
  });

  it('bfcache: ring przesunięty przez użytkownika zostaje, bez przewijania', async () => {
    await startOn(profiles, '/browse');
    press('right');
    press('right');
    const tile = tiles()[2]!;
    expect(ringed()).toEqual([tile]);
    const scrolls = vi.mocked(tile.scrollIntoView).mock.calls.length;

    const event = new Event('pageshow');
    Object.defineProperty(event, 'persisted', { value: true });
    window.dispatchEvent(event);

    expect(ringed()).toEqual([tile]);
    expect(tile.scrollIntoView).toHaveBeenCalledTimes(scrolls);
  });

  it('po wyborze: bramka zniknęła, `browse`, a pierwszy klawisz stawia ring na pierwszej karcie', async () => {
    await startOn(profiles, '/browse');
    press('ok');
    clicks = [];

    load(browse, '/browse');
    await settle();
    expect(ringed()).toEqual([]);

    press('right');

    expect(ringed()).toEqual([firstCard()]);
    expect(clicks).toEqual([]);
  });
});

describe('główna akcja', () => {
  it('`limit`: ring na przycisku `--buttons` bez klawisza, bez kliku', async () => {
    await startOn(limitFixture, '/watch/1');

    expect(ringed()).toEqual(errorButtons());
    expect(errorButtons()).toHaveLength(1);
    expect(clicks).toEqual([]);
  });

  /** Prawdziwy `/watch/1` z pomiaru: logo jako pierwszy `a` poza `--buttons`, główna akcja i pomoc na zewnętrznym adresie. */
  function withSecondAction(): HTMLElement[] {
    const page = document.querySelector('.error-page')!;
    const logo = document.createElement('a');
    logo.href = '/';
    logo.setAttribute('data-uia', 'logo');
    page.prepend(logo);
    const help = document.createElement('a');
    help.href = 'https://help.example/';
    const second = document.createElement('button');
    second.className = 'color-secondary';
    help.append(second);
    page.querySelector('.error-page--content--buttons')!.append(help);
    prepare();
    return errorButtons();
  }

  it('`error`, dwie akcje: ring na pierwszej; prawo, lewo, góra i dół stoją; logo i druga akcja nie są celem', async () => {
    load(errorFixture, '/watch/1');
    const [main, second] = withSecondAction();
    await startRuntime();

    expect(ringed()).toEqual([main]);
    for (const key of ['right', 'left', 'up', 'down', 'right', 'right']) {
      expect(press(key)).toBe('handled');
      expect(ringed()).toEqual([main]);
    }
    expect(second!.style.getPropertyValue('box-shadow')).toBe('');
    expect(clicks).toEqual([]);
  });

  it('OK na głównej akcji: dokładnie jeden klik, ring zostaje', async () => {
    await startOn(errorFixture, '/watch/1');
    const [main] = errorButtons();

    expect(press('ok')).toBe('handled');

    expect(clicks).toEqual([main]);
    expect(ringed()).toEqual([main]);
  });

  it('OK bez ringu na `error`: tylko ring, bez kliku', async () => {
    await startOn(errorFixture, '/watch/1');
    redraw(errorButtons()[0]!);
    expect(ringed()).toEqual([]);

    press('ok');

    expect(ringed()).toEqual(errorButtons());
    expect(clicks).toEqual([]);
  });

  it('główna akcja poza ekranem: bez ringu, a druga akcja go nie dostaje i OK jej nie klika', async () => {
    load(errorFixture, '/watch/1');
    const [hidden, second] = withSecondAction();
    stub(hidden!, rect(0, 0, 0, 0));
    await startRuntime();

    expect(ringed()).toEqual([]);
    expect(second!.style.getPropertyValue('box-shadow')).toBe('');

    press('ok');

    expect(second!.style.getPropertyValue('box-shadow')).toBe('');
    expect(clicks).toEqual([]);
  });

  it('`error` nad kartą z ringiem: ring przechodzi na główną akcję bez klawisza, karta niekliknięta', async () => {
    await startOn(browse, '/browse');
    press('down');
    const card = firstCard();
    document.body.insertAdjacentHTML('beforeend', '<div class="error-page"><div class="error-page--content--buttons"><button data-uia="main"></button></div></div>');
    prepare();

    await settle();

    expect(ringed()).toEqual([uia('main')]);
    expect(clicks).toEqual([]);
    expect(card.style.getPropertyValue('box-shadow')).toBe('');
  });

  it('`limit` z tekstu na /watch bez `video`: ring na przycisku, a po `video` i `watch` bez ringu, OK nie klika', async () => {
    await startOn('<!doctype html><body><div data-uia="watch-video"><p>Zbyt wiele osób korzysta teraz z Twojego konta.</p><button data-uia="player"></button></div></body>', '/watch/1');
    expect(ringed()).toEqual([uia('player')]);

    uia('watch-video').append(document.createElement('video'));
    await settle();
    expect(ringed()).toEqual([]);

    expect(press('ok')).toBe('handled');

    expect(clicks).toEqual([]);
  });

  it('`.error-page` bez `--buttons`: pierwszy widoczny przycisk tej strony', async () => {
    await startOn('<!doctype html><body><button data-uia="outside"></button><div class="nfp-fatal-error-view"><div role="button" data-uia="inside"></div></div></body>', '/browse');

    expect(ringed()).toEqual([uia('inside')]);
  });

  it('`error` bez przycisku: bez ringu i bez wyjątku, a klawisz daje zwykłe rzędy', async () => {
    load(browse, '/browse');
    document.body.append(Object.assign(document.createElement('div'), { className: 'error-page' }));
    await startRuntime();
    expect(ringed()).toEqual([]);

    expect(press('down')).toBe('handled');

    expect(ringed()).toEqual([firstCard()]);
    expect(clicks).toEqual([]);
  });

  it('błąd nad modalem: ring na głównej akcji, nie w modalu, a OK klika ją', async () => {
    load(errorFixture, '/watch/1');
    const source = new DOMParser().parseFromString(modalFixture, 'text/html').querySelector(MODAL_SELECTOR)!;
    document.body.append(document.importNode(source, true));
    prepare();
    await startRuntime();
    const [main] = errorButtons();

    expect(ringed()).toEqual([main]);
    press('right');
    expect(ringed()).toEqual([main]);
    press('ok');
    expect(clicks).toEqual([main]);
  });
});

describe('nierozpoznany ekran po terminie `error`', () => {
  it('logowanie: przed terminem bez ringu, po nim ring na `continue-button`, bez kliku i bez `focusin`', async () => {
    load(loginFixture, '/login');
    // Pomoc przed przyciskiem: `continue-button` ma pierwszeństwo przed kolejnością dokumentu.
    const help = document.createElement('button');
    help.setAttribute('data-uia', 'help-menu-toggle-expanded');
    document.body.prepend(help);
    prepare();
    await startRuntime();
    expect(ringed()).toEqual([]);

    await pastDeadline();

    expect(ringed()).toEqual([uia('continue-button')]);
    expect(clicks).toEqual([]);
    expect(focusins).toEqual([]);
    expect(document.activeElement).toBe(document.body);
  });

  it('OK na `continue-button`: jeden klik', async () => {
    await startOn(loginFixture, '/login');
    await pastDeadline();

    press('ok');

    expect(clicks).toEqual([uia('continue-button')]);
  });

  it('bez nawigacji: ring na pierwszym widocznym przycisku, ukryty pomijany', async () => {
    await startOn('<!doctype html><body><button data-uia="hidden"></button><button data-uia="shown"></button></body>', '/nieznany');
    stub(uia('hidden'), rect(0, 0, 0, 0));

    await pastDeadline();

    expect(ringed()).toEqual([uia('shown')]);
  });

  it('ring po terminie, a potem `nav-home` i `browse`: bez ringu, OK nie klika', async () => {
    await startOn('<!doctype html><body><button data-uia="content"></button></body>', '/browse');
    await pastDeadline();
    expect(ringed()).toEqual([uia('content')]);

    const home = document.createElement('a');
    home.setAttribute('data-uia', 'nav-home');
    document.body.append(home);
    await settle();
    expect(ringed()).toEqual([]);

    expect(press('ok')).toBe('handled');

    expect(clicks).toEqual([]);
  });

  it('bez przycisku: bez ringu, bez wyjątku', async () => {
    await startOn('<!doctype html><body><p></p></body>', '/nieznany');

    await pastDeadline();

    expect(ringed()).toEqual([]);
    expect(press('ok')).toBe('handled');
    expect(ringed()).toEqual([]);
  });

  it('strona członka: bez ringu bez klawisza, klawisz daje zwykłe rzędy, `play-video-button` nietknięty', async () => {
    load(browse, '/nieznany');
    const play = document.createElement('button');
    play.setAttribute('data-uia', 'play-video-button');
    document.body.prepend(play);
    prepare();
    await startRuntime();

    await pastDeadline();
    expect(ringed()).toEqual([]);

    expect(press('ok')).toBe('handled');

    expect(ringed()).toEqual([firstCard()]);
    expect(clicks).toEqual([]);
    expect(play.style.getPropertyValue('box-shadow')).toBe('');
  });
});

describe('bez UI MediaStation', () => {
  it.each([
    ['profiles', profiles, '/browse'],
    ['limit', limitFixture, '/watch/1'],
    ['error', errorFixture, '/watch/1'],
    ['login', loginFixture, '/login'],
  ])('%s: te same węzły i outerHTML bez atrybutu style', async (_name, html, path) => {
    const strip = () => {
      const copy = document.documentElement.cloneNode(true) as HTMLElement;
      for (const element of copy.querySelectorAll('[style]')) element.removeAttribute('style');
      return copy.outerHTML;
    };
    load(html, path);
    const nodes = everything();
    const before = strip();
    await startRuntime();
    await pastDeadline();

    expect(ringed()).toHaveLength(1);
    for (const key of ['right', 'down', 'left', 'up']) press(key);

    expect(everything()).toEqual(nodes);
    expect(strip()).toBe(before);
    expect(document.activeElement).toBe(document.body);
  });
});
