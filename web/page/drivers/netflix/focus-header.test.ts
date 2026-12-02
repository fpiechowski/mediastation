// @vitest-environment jsdom
// Nagłówek, pole wyszukiwania, propozycje i wiersze wyników na fixture'ach `browse.html` i `search.html`, przez cały runtime.
// jsdom nie liczy układu, więc rozmiary i `visibility` są podstawione z pomiaru w planie, a ikona ma podsłuch naśladujący Netflixa.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { ServiceDriver } from '../../runtime/driver';
import { start, type PageConfig, type PageRuntime, type PageWindow } from '../../runtime/runtime';
import { SCREEN_CHECK_MS } from '../../runtime/screen';
import browse from './fixtures/browse.html?raw';
import modalFixture from './fixtures/modal.html?raw';
import profiles from './fixtures/profiles.html?raw';
import search from './fixtures/search.html?raw';

const VIEWPORT = 1920;
const MODAL_SELECTOR = '[data-uia="modal-motion-container-DETAIL_MODAL"]';
const ICON = '[data-uia="navigation+actions+search+icon"]';
const FIELD = '[data-uia="navigation+actions+search+input"]';
const PROFILE = '[data-uia="navigation+profile-menu+trigger"]';
// They open popups without targets or duplicate other targets, so they are never a target. The profile icon is a target: OK on it goes to the gate, with no click (AD-6).
const FORBIDDEN = ['navigation+logo', 'notification-bell', 'navigation+actions+kids', 'navigation+actions+search+submit'];

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };

const rect = (left: number, top: number, width: number, height = 100) => ({ left, right: left + width, top, bottom: top + height, width, height }) as DOMRect;
const everything = () => [...document.querySelectorAll<HTMLElement>('*')];
const ringed = () => everything().filter((element) => element.style.getPropertyValue('box-shadow') !== '');
const nameOf = (element: HTMLElement | undefined) => element?.getAttribute('data-uia');
const icon = () => document.querySelector<HTMLElement>(ICON)!;
const field = () => document.querySelector<HTMLInputElement>(FIELD)!;
const links = () => [...document.querySelectorAll<HTMLElement>('a[data-uia^="nav-"]')];
const suggestions = () => [...document.querySelectorAll<HTMLElement>('a[data-uia="search-suggestion-item-link"]')];
const results = () => [...document.querySelectorAll<HTMLElement>('[data-uia="gallery"] a[data-uia$="-card"]')];
const carouselRows = () => [...document.querySelectorAll<HTMLElement>('[data-uia^="carousel-row-section"]')];
const cardsOf = (row: Element) => [...row.querySelectorAll<HTMLElement>('a[data-uia$="-card"]')];
const stub = (element: HTMLElement, box: DOMRect) => {
  element.getBoundingClientRect = () => box;
};

/** Zamknięte pole z pomiaru: ikona widoczna, a `input` szerszy i ukryty, także z rozmiarem. */
function closeField(): void {
  icon().style.visibility = 'visible';
  field().style.visibility = 'hidden';
}

function openField(): void {
  icon().style.visibility = 'hidden';
  field().style.visibility = 'visible';
}

/** Układ z pomiaru: linki y = 20, ikona 1579,20, pole 1219,12, propozycje y = 119, wyniki po 6 w wierszu co 187 px. */
function layout(): void {
  const nav = document.querySelector<HTMLElement>('[data-uia="navigation"]');
  if (nav) {
    stub(nav, rect(0, 0, 1905, 80));
    links().forEach((link, index) => stub(link, rect(160 + index * 116, 20, 115, 41)));
  }
  // Bramka profili ma `navigation`, ale bez ikony i pola.
  if (document.querySelector(ICON)) {
    stub(icon(), rect(1579, 20, 40, 40));
    stub(field(), rect(1219, 12, 400, 56));
    closeField();
  }
  suggestions().forEach((link, index) => stub(link, rect(60 + index * 120, 119, 110, 24)));
  // Mała różnica `top` w wierszu nie może go rozbić: tolerancja 8 px.
  results().forEach((card, index) => stub(card, rect(60 + (index % 6) * 305, 179 + Math.floor(index / 6) * 187 + (index % 2) * 3, 291, 163)));
  carouselRows().forEach((row, line) => cardsOf(row).forEach((card, index) => stub(card, rect(60 + index * 256, 300 + line * 200, 248))));
}

function load(html: string, path: string): void {
  document.documentElement.innerHTML = new DOMParser().parseFromString(html, 'text/html').documentElement.innerHTML;
  window.history.replaceState(null, '', path);
  for (const element of everything()) element.scrollIntoView = vi.fn();
  layout();
}

let runtime: PageRuntime;
let driver: ServiceDriver;
let next = 0;
const press = (key: string) => runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: `h-${next++}`, payload: { key, repeat: false } }));
const pressAll = (...keys: string[]) => keys.forEach((key) => press(key));
const settle = async () => {
  await vi.advanceTimersByTimeAsync(SCREEN_CHECK_MS + 1);
};

// Liczone na `document`, więc każdy klik i każde wejście fokusu na stronie są widoczne.
let focusins: EventTarget[] = [];
let clicks: EventTarget[] = [];
const countFocusin = (event: Event) => focusins.push(event.target!);
const countClick = (event: Event) => {
  event.preventDefault();
  clicks.push(event.target!);
};

// Okno jest wspólne dla testów, więc obserwator poprzedniego runtime musi zamilknąć, bo inaczej jego silnik rysuje drugi ring.
const observers: MutationObserver[] = [];
const RealObserver = window.MutationObserver;
window.MutationObserver = class extends RealObserver {
  constructor(callback: MutationCallback) {
    super(callback);
    observers.push(this);
  }
};

beforeEach(async () => {
  // Każdy test to świeży dokument: `clicked` i `firstScreen` drivera nie przeżywają między testami.
  vi.resetModules();
  driver = (await import('./driver')).netflixDriver;
  vi.useFakeTimers();
  window.innerWidth = VIEWPORT;
  focusins = [];
  clicks = [];
  document.addEventListener('focusin', countFocusin);
  document.addEventListener('click', countClick);
});

afterEach(() => {
  document.removeEventListener('focusin', countFocusin);
  document.removeEventListener('click', countClick);
  for (const observer of observers.splice(0)) observer.disconnect();
  vi.useRealTimers();
  vi.restoreAllMocks();
});

async function startOn(html: string, path: string): Promise<void> {
  load(html, path);
  runtime = start(config, window, { netflix: driver })!;
  await settle();
}

/** Podsłuch naśladujący Netflixa: klik ikony odsłania pole i daje mu fokus. */
function iconOpensField(): void {
  icon().addEventListener('click', () => {
    openField();
    field().focus();
  });
}

/** Modal z fixture'a dopięty do strony, jak po OK na karcie. */
function openModal(): HTMLElement {
  const source = new DOMParser().parseFromString(modalFixture, 'text/html').querySelector(MODAL_SELECTOR)!;
  const modal = document.importNode(source, true) as HTMLElement;
  document.body.append(modal);
  for (const element of modal.querySelectorAll<HTMLElement>('*')) element.scrollIntoView = vi.fn();
  modal.querySelectorAll<HTMLElement>('[data-uia="play-button"], [data-uia="add-to-my-list"], [data-uia="thumbs-rate-button"], [data-uia^="audio-toggle"], [data-uia="previewModal-closebtn"]').forEach((action, index) => stub(action, rect(483 + index * 120, 506, 100)));
  return modal;
}

/** Najwyżej 12 klawiszy: pętla synchroniczna bez limitu przy regresji nie kończy się, a timeout vitesta nie ma kiedy zadziałać. */
function rightUntil(target: HTMLElement): void {
  for (let i = 0; i < 12 && ringed()[0] !== target; i++) press('right');
  expect(ringed()).toEqual([target]);
}

/** Ring na ikonie: z pierwszego rzędu góra do nagłówka, potem w prawo do końca. */
function toIcon(): void {
  pressAll('down', 'up');
  rightUntil(icon());
}

describe('/browse: nagłówek', () => {
  beforeEach(() => startOn(browse, '/browse'));

  it.each(['up', 'down', 'left', 'right', 'ok'])('pierwszy klawisz %s stawia ring na pierwszej karcie, nigdy w nagłówku, bez kliku', (key) => {
    press(key);

    expect(ringed()).toEqual([cardsOf(carouselRows()[0]!)[0]]);
    expect(clicks).toEqual([]);
  });

  it('góra z pierwszego rzędu: element nagłówka najbliższy w poziomie', () => {
    // Środek pierwszej karty (x = 184) jest najbliżej `nav-home` (217), a drugiej (440) najbliżej `nav-movies` (449).
    pressAll('down', 'up');
    expect(ringed().map(nameOf)).toEqual(['nav-home']);

    pressAll('down', 'right', 'up');
    expect(ringed().map(nameOf)).toEqual(['nav-movies']);
  });

  it('góra w nagłówku: ring stoi, handled', () => {
    pressAll('down', 'up');
    const ring = ringed();

    expect(press('up')).toBe('handled');

    expect(ringed()).toEqual(ring);
  });

  it('dół z nagłówka: pierwszy rząd z widocznym celem, najbliżej w poziomie', () => {
    for (const card of cardsOf(carouselRows()[0]!)) stub(card, rect(0, 0, 0));
    press('down');
    // Pierwszy rząd bez widocznej karty: ring stanął w drugim.
    const second = cardsOf(carouselRows()[1]!);
    expect(ringed()).toEqual([second[0]]);
    pressAll('up', 'right', 'right');
    expect(ringed().map(nameOf)).toEqual(['nav-movies']);

    press('down');

    // Środek `nav-movies` (x = 449) jest najbliżej drugiej karty (x = 440).
    expect(ringed()).toEqual([second[1]]);
  });

  it('dół z nagłówka bez celu: ring stoi', () => {
    pressAll('down', 'up');
    const ring = ringed();
    for (const card of carouselRows().flatMap(cardsOf)) stub(card, rect(0, 0, 0));

    expect(press('down')).toBe('handled');

    expect(ringed()).toEqual(ring);
  });

  it('prawo: kolejno linki, potem ikona; krawędź stoi; lewo wraca do pierwszego linku', () => {
    pressAll('down', 'up');
    const order = ['nav-series', 'nav-movies', 'nav-games', 'nav-latest', 'nav-myProfile', 'nav-audioSubtitles', 'navigation+actions+search+icon', 'navigation+actions+search+icon'];

    for (const name of order) {
      expect(press('right')).toBe('handled');
      expect(ringed().map(nameOf)).toEqual([name]);
    }

    for (const name of ['nav-audioSubtitles', 'nav-myProfile', 'nav-latest', 'nav-games', 'nav-movies', 'nav-series', 'nav-home', 'nav-home']) {
      press('left');
      expect(ringed().map(nameOf)).toEqual([name]);
    }
  });

  it('pole zamknięte: celem jest tylko ikona, `input` nie, mimo rozmiaru', () => {
    toIcon();
    press('right');

    expect(ringed()).toEqual([icon()]);
    expect(field().style.getPropertyValue('box-shadow')).toBe('');
  });

  it('pole otwarte: celem jest tylko pole, ikona nie, mimo rozmiaru', () => {
    openField();
    pressAll('down', 'up');
    rightUntil(field());
    press('right');

    expect(ringed()).toEqual([field()]);
    press('left');
    expect(ringed().map(nameOf)).toEqual(['nav-audioSubtitles']);
    expect(icon().style.getPropertyValue('box-shadow')).toBe('');
  });

  it.each(FORBIDDEN)('%s nie jest celem, nawet z rozmiarem', (name) => {
    const nav = document.querySelector('[data-uia="navigation"]')!;
    const forbidden = document.createElement(name === 'navigation+logo' ? 'a' : 'button');
    forbidden.setAttribute('data-uia', name);
    forbidden.scrollIntoView = vi.fn();
    stub(forbidden, rect(1700, 20, 40));
    nav.append(forbidden);

    pressAll('down', 'up');
    for (let i = 0; i < 12; i++) {
      press('right');
      expect(ringed()).not.toContain(forbidden);
    }
    expect(ringed()).toEqual([icon()]);
  });

  it('ring na ikonie i na polu nie daje fokusu DOM: brak `focusin`, `activeElement` bez zmian', () => {
    toIcon();
    expect(focusins).toEqual([]);
    expect(document.activeElement).toBe(document.body);

    openField();
    press('left');
    press('right');

    expect(ringed()).toEqual([field()]);
    expect(focusins).toEqual([]);
    expect(document.activeElement).toBe(document.body);
  });

  it('brak zmiany układu: te same węzły i outerHTML bez atrybutu style', () => {
    const strip = () => {
      const copy = document.documentElement.cloneNode(true) as HTMLElement;
      for (const element of copy.querySelectorAll('[style]')) element.removeAttribute('style');
      return copy.outerHTML;
    };
    const nodes = everything();
    const before = strip();

    pressAll('down', 'up', 'right', 'right', 'right', 'down', 'up', 'left');

    expect(everything()).toEqual(nodes);
    expect(strip()).toBe(before);
  });
});

describe('OK w nagłówku', () => {
  beforeEach(() => startOn(browse, '/browse'));

  it('OK na ikonie: jeden klik, ring od razu na polu, driver nie woła `focus()`, a jeden `focusin` daje Netflix', () => {
    toIcon();
    const netflixFocus = vi.spyOn(field(), 'focus');
    iconOpensField();

    expect(press('ok')).toBe('handled');

    expect(clicks).toEqual([icon()]);
    expect(ringed()).toEqual([field()]);
    expect(netflixFocus).toHaveBeenCalledOnce();
    expect(focusins).toEqual([field()]);
    expect(document.activeElement).toBe(field());
  });

  it('OK na ikonie, gdy Netflix nie dał fokusu: ring stoi na polu, kolejne OK wchodzi', () => {
    toIcon();
    icon().addEventListener('click', openField);
    const focusSpy = vi.spyOn(field(), 'focus');

    press('ok');
    expect(ringed()).toEqual([field()]);
    expect(focusSpy).not.toHaveBeenCalled();
    expect(focusins).toEqual([]);

    press('ok');
    expect(focusSpy).toHaveBeenCalledOnce();
    expect(focusins).toEqual([field()]);
    expect(ringed()).toEqual([field()]);
  });

  it('OK na polu bez fokusu DOM: dokładnie jeden `focus()`, bez `click()`, ring zostaje', () => {
    openField();
    pressAll('down', 'up');
    rightUntil(field());
    const focusSpy = vi.spyOn(field(), 'focus');

    press('ok');

    expect(focusSpy).toHaveBeenCalledOnce();
    expect(clicks).toEqual([]);
    expect(ringed()).toEqual([field()]);
    expect(document.activeElement).toBe(field());
  });

  it('drugie OK w polu: bez `focus()` i bez `click()`', () => {
    toIcon();
    iconOpensField();
    press('ok');
    const focusSpy = vi.spyOn(field(), 'focus');
    clicks = [];

    press('ok');

    expect(focusSpy).not.toHaveBeenCalled();
    expect(clicks).toEqual([]);
    expect(focusins).toEqual([field()]);
  });

  it('ring opuszcza pole z fokusem: `blur()`; powrót na pole bez fokusu, a OK znów wchodzi', () => {
    toIcon();
    iconOpensField();
    press('ok');
    expect(document.activeElement).toBe(field());
    // Karta pod polem: środek x = 1424 jest najbliżej pola (1419), więc góra na nie wraca.
    stub(cardsOf(carouselRows()[0]!)[1]!, rect(1300, 300, 248));

    press('down');
    expect(document.activeElement).toBe(document.body);
    expect(ringed()).not.toContain(field());

    press('up');
    expect(ringed()).toEqual([field()]);
    expect(document.activeElement).toBe(document.body);
    expect(focusins).toEqual([field()]);

    press('ok');
    expect(document.activeElement).toBe(field());
    expect(focusins).toEqual([field(), field()]);
  });

  it('strzałka w lewo z pola z fokusem przenosi ring w nagłówku i robi `blur()`', () => {
    toIcon();
    iconOpensField();
    press('ok');

    press('left');

    expect(ringed().map(nameOf)).toEqual(['nav-audioSubtitles']);
    expect(document.activeElement).toBe(document.body);
  });

  it.each(['up', 'right'])('%s, gdy ring stoi na polu z fokusem: bez `blur()`', (key) => {
    toIcon();
    iconOpensField();
    press('ok');
    const blurSpy = vi.spyOn(field(), 'blur');

    press(key);

    expect(blurSpy).not.toHaveBeenCalled();
    expect(ringed()).toEqual([field()]);
    expect(document.activeElement).toBe(field());
  });

  it('pole ma fokus, a ring jest gdzie indziej: strzałka rusza ring i robi `blur()`', () => {
    openField();
    press('down');
    field().focus();

    press('down');

    expect(ringed()).toEqual([cardsOf(carouselRows()[1]!)[0]]);
    expect(document.activeElement).toBe(document.body);
  });

  it('pole ma fokus, ring wraca na pamiętaną kartę: też `blur()`', () => {
    openField();
    const card = cardsOf(carouselRows()[0]!)[0]!;
    press('down');
    press('ok');
    expect(ringed()).toEqual([]);
    field().focus();

    press('down');

    expect(ringed()).toEqual([card]);
    expect(document.activeElement).toBe(document.body);
  });

  it('pole ma fokus, a ringu nie ma: pierwszy klawisz stawia ring i robi `blur()`', () => {
    openField();
    field().focus();

    press('down');

    expect(ringed()).toEqual([cardsOf(carouselRows()[0]!)[0]]);
    expect(document.activeElement).toBe(document.body);
  });

  it('OK na linku: jeden klik, ring zostaje', () => {
    pressAll('down', 'up');
    const link = ringed()[0]!;
    expect(links()).toContain(link);

    expect(press('ok')).toBe('handled');

    expect(clicks).toEqual([link]);
    expect(ringed()).toEqual([link]);
  });

  it('OK na linku nie zapamiętuje go jak karty: po modalu ring nie wraca na link bez klawisza', async () => {
    pressAll('down', 'up', 'ok');
    const modal = openModal();
    await settle();
    expect(ringed().map(nameOf)).toEqual(['play-button']);

    modal.remove();
    await settle();

    expect(ringed()).toEqual([]);
  });

  it('OK na linku, który zniknął: bez kliku, a pierwszy klawisz stawia ring na linku nagłówka, bo tam jest najnowsza kotwica', () => {
    pressAll('down', 'up');
    const link = ringed()[0]!;
    link.remove();
    expect(ringed()).toEqual([]);

    press('ok');

    expect(clicks).toEqual([]);
    expect(ringed()).toHaveLength(1);
    expect(links()).toContain(ringed()[0]);
  });

  it('surowy klawisz nad polem z fokusem przechodzi, a nad resztą strony nie', () => {
    openField();
    field().focus();
    const overField = new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true, cancelable: true });
    field().dispatchEvent(overField);
    expect(overField.defaultPrevented).toBe(false);

    field().blur();
    const overBody = new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true, cancelable: true });
    document.body.dispatchEvent(overBody);
    expect(overBody.defaultPrevented).toBe(true);
  });
});

describe('profile icon in the header', () => {
  const POINTER_EVENTS = ['pointerover', 'pointerenter', 'pointerdown', 'mouseover', 'mouseenter', 'mousedown', 'click'];
  type Sent = { type: string; id: unknown; payload: unknown };
  let sent: Sent[] = [];
  let assign: ReturnType<typeof vi.fn<(path: string) => void>>;
  let historyBack: ReturnType<typeof vi.fn<() => void>>;
  let touched: string[] = [];

  /** The real window with a stubbed navigation (the pattern of `testWindow()` in back.test.ts): jsdom does not navigate, and `location.assign` cannot be replaced. */
  function pageWindow(): PageWindow {
    const location = {
      get pathname() {
        return window.location.pathname;
      },
      assign: (path: string) => assign(path),
      replace: (path: string) => assign(path),
    };
    const history = { length: 2, back: () => historyBack() };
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

  async function startPage(html: string, path: string): Promise<void> {
    load(html, path);
    (window as unknown as Record<string, unknown>).__msBridge = (json: string) => sent.push(JSON.parse(json) as Sent);
    runtime = start(config, pageWindow(), { netflix: driver })!;
    await settle();
  }

  /** The header of Netflix after the search field, in the document order of the measurement: the kids profile, the bell, the profile icon (all sized and in view). */
  function addProfileIcon(): HTMLElement {
    const nav = document.querySelector<HTMLElement>('[data-uia="navigation"]')!;
    const made = (tag: string, name: string, left: number) => {
      const element = document.createElement(tag);
      element.setAttribute('data-uia', name);
      element.scrollIntoView = vi.fn();
      stub(element, rect(left, 20, 40));
      nav.append(element);
      return element;
    };
    made('button', 'navigation+actions+kids', 1625);
    made('button', 'notification-bell', 1665);
    const profile = made('button', 'navigation+profile-menu+trigger', 1705);
    for (const type of POINTER_EVENTS) profile.addEventListener(type, () => touched.push(type));
    return profile;
  }

  /** At most 14 keys, as `rightUntil`, but with an assertion message, so a regression reads as a failed assertion and not as a compile error. */
  function walkRightTo(target: HTMLElement, what: string): void {
    for (let i = 0; i < 14 && ringed()[0] !== target; i++) press('right');
    expect(ringed().map(nameOf), `ring after → stands on: ${what}`).toEqual([nameOf(target)]);
  }

  /** Ring in the header: ↑ from the first row (on `/search` once more, because the suggestions are above the results). */
  function enterHeader(path: string): void {
    pressAll('down', 'up');
    if (path.startsWith('/search')) press('up');
  }

  const profileRing = () => ringed().filter((element) => element.matches(PROFILE));
  const backRequest = () => {
    const id = `b-${next++}`;
    const result = runtime.deliver(JSON.stringify({ v: 1, type: 'back', id, payload: null }));
    const replies = sent.filter((message) => message.type === 'backResult' && message.id === id);
    return { result, handled: (replies[0]?.payload as { handled?: unknown } | undefined)?.handled, replies: replies.length };
  };
  const actionTargets = () => sent.filter((message) => message.type === 'actionResult').map((message) => (message.payload as { target: unknown }).target);

  beforeEach(() => {
    sent = [];
    touched = [];
    assign = vi.fn<(path: string) => void>();
    historyBack = vi.fn<() => void>();
  });

  afterEach(() => {
    delete (window as unknown as Record<string, unknown>).__msBridge;
  });

  describe('/browse', () => {
    let profile: HTMLElement;

    beforeEach(async () => {
      await startPage(browse, '/browse');
      profile = addProfileIcon();
    });

    it('→ from the search icon puts the ring on the profile icon, another → keeps it, ← goes back to the search icon', () => {
      toIcon();

      expect(press('right'), '→ on the search icon is handled').toBe('handled');
      expect(ringed().map(nameOf), '→ from the search icon puts the ring on the profile icon').toEqual([nameOf(profile)]);

      press('right');
      expect(ringed().map(nameOf), 'row edge: → keeps the ring on the profile icon').toEqual([nameOf(profile)]);

      press('left');
      expect(ringed().map(nameOf), '← from the profile icon goes back to the search icon').toEqual([nameOf(icon())]);
    });

    it('the kids profile and the bell still get no ring on the way to the profile icon', () => {
      pressAll('down', 'up');
      const seen = new Set<string>();
      for (let i = 0; i < 14; i++) {
        press('right');
        for (const element of ringed()) seen.add(nameOf(element)!);
      }

      expect([...seen].filter((name) => FORBIDDEN.includes(name)), 'forbidden targets that got a ring').toEqual([]);
      expect(seen.has(nameOf(profile)!), 'the profile icon got a ring').toBe(true);
    });

    it('OK on the profile icon: one `location.assign` with the gate, no click and no pointer events, the result is `header`', () => {
      pressAll('down', 'up');
      walkRightTo(profile, 'the profile icon');

      expect(press('ok'), 'OK on the profile icon is handled').toBe('handled');

      expect(assign, 'number of `location.assign` calls').toHaveBeenCalledTimes(1);
      expect(assign, 'address of the profile gate').toHaveBeenCalledWith('/ProfilesGate');
      expect(clicks, 'clicked elements').toEqual([]);
      expect(touched, 'click and pointer events on the profile icon').toEqual([]);
      expect(actionTargets().at(-1), 'target of the last `actionResult`').toBe('header');
      expect(profileRing(), 'the ring stays on the profile icon (the new document replaces the page anyway)').toEqual([profile]);
    });

    it('another OK on the profile icon calls `navigate` again, still without a click', () => {
      pressAll('down', 'up');
      walkRightTo(profile, 'the profile icon');

      press('ok');
      press('ok');

      expect(assign, 'number of `location.assign` calls after two OKs').toHaveBeenCalledTimes(2);
      expect(clicks, 'clicked elements').toEqual([]);
    });

    it('the ring on the profile icon gives no DOM focus', () => {
      pressAll('down', 'up');
      walkRightTo(profile, 'the profile icon');

      expect(focusins, '`focusin` after the ring on the profile icon').toEqual([]);
      expect(document.activeElement, '`activeElement` after the ring on the profile icon').toBe(document.body);
    });

    it('open field: → from the field puts the ring on the profile icon, ← goes back to the field', () => {
      openField();
      pressAll('down', 'up');
      walkRightTo(field(), 'the search field');

      press('right');
      expect(ringed().map(nameOf), '→ from the field puts the ring on the profile icon').toEqual([nameOf(profile)]);

      press('left');
      expect(ringed().map(nameOf), '← from the profile icon goes back to the field').toEqual([nameOf(field())]);
    });

    it('a profile icon with `visibility: hidden` is not a target: → from the search icon stays on it', () => {
      profile.style.visibility = 'hidden';
      toIcon();

      press('right');

      expect(ringed().map(nameOf), 'ring after → from the search icon when the profile icon is hidden').toEqual([nameOf(icon())]);
      expect(profileRing(), 'ring on the hidden profile icon').toEqual([]);
    });

    it('Back with the ring on the profile icon: `handled:false`, no navigation and no click', () => {
      pressAll('down', 'up');
      walkRightTo(profile, 'the profile icon');

      expect(backRequest(), 'reply to Back').toEqual({ result: 'handled', handled: false, replies: 1 });

      expect(assign, '`location.assign` after Back').not.toHaveBeenCalled();
      expect(historyBack, '`history.back` after Back').not.toHaveBeenCalled();
      expect(clicks, 'clicked elements').toEqual([]);
      expect(profileRing(), 'ring after Back').toEqual([profile]);
    });
  });

  describe('/browse without the profile icon', () => {
    it('header as before the change: → from the search icon keeps the ring, OK on it does not navigate', async () => {
      await startPage(browse, '/browse');
      toIcon();

      press('right');

      expect(ringed().map(nameOf), 'ring after → from the search icon, the last target of the row').toEqual([nameOf(icon())]);
      expect(assign, '`location.assign` after the walk').not.toHaveBeenCalled();
    });
  });

  describe('/search', () => {
    it('OK on the profile icon: one `location.assign` with the gate, no click, the result is `header`', async () => {
      await startPage(search, '/search?q=1');
      const profile = addProfileIcon();
      enterHeader('/search?q=1');
      walkRightTo(profile, 'the profile icon');

      expect(press('ok'), 'OK on the profile icon is handled').toBe('handled');

      expect(assign, 'number of `location.assign` calls').toHaveBeenCalledTimes(1);
      expect(assign, 'address of the profile gate').toHaveBeenCalledWith('/ProfilesGate');
      expect(clicks, 'clicked elements').toEqual([]);
      expect(touched, 'click and pointer events on the profile icon').toEqual([]);
      expect(actionTargets().at(-1), 'target of the last `actionResult`').toBe('header');
    });
  });
});

describe('/search: propozycje i wyniki', () => {
  beforeEach(() => startOn(search, '/search?q=1'));

  it('pierwszy klawisz: ring na pierwszej karcie pierwszego wiersza wyników, bez kliku', () => {
    press('down');

    expect(ringed()).toEqual([results()[0]]);
    expect(clicks).toEqual([]);
  });

  it('wiersze po `top` z tolerancją 8 px: lewo i prawo w wierszu, krawędź stoi bez kliku', () => {
    const cards = results();
    press('down');
    for (let i = 1; i < 6; i++) {
      press('right');
      expect(ringed()).toEqual([cards[i]]);
    }
    press('right');
    expect(ringed()).toEqual([cards[5]]);

    for (let i = 4; i >= 0; i--) press('left');
    expect(ringed()).toEqual([cards[0]]);
    press('left');
    expect(ringed()).toEqual([cards[0]]);
    expect(clicks).toEqual([]);
  });

  it('góra i dół między wierszami: najbliżej w poziomie, krawędź dolna stoi', () => {
    const cards = results();
    press('down');
    press('right');

    press('down');
    expect(ringed()).toEqual([cards[7]]);
    press('down');
    expect(ringed()).toEqual([cards[7]]);

    press('up');
    expect(ringed()).toEqual([cards[1]]);
  });

  it('dół z ostatniej karty pierwszego wiersza: najbliższa w krótszym wierszu', () => {
    const cards = results();
    press('down');
    for (let i = 0; i < 5; i++) press('right');

    press('down');

    expect(ringed()).toEqual([cards[7]]);
  });

  it('góra z pierwszego wiersza: propozycje, kolejna góra nagłówek', () => {
    press('down');

    press('up');
    expect(suggestions()).toContain(ringed()[0]);
    expect(ringed()).toHaveLength(1);

    press('up');
    expect(links()).toContain(ringed()[0]);
    expect(ringed()).toHaveLength(1);
  });

  it('dół z nagłówka: propozycje, potem wyniki', () => {
    pressAll('down', 'up', 'up');
    expect(links()).toContain(ringed()[0]);

    press('down');
    expect(suggestions()).toContain(ringed()[0]);

    press('down');
    expect(results()).toContain(ringed()[0]);
  });

  it('propozycje: jeden rząd, prawo i lewo po linkach', () => {
    pressAll('down', 'up');
    const start = suggestions().indexOf(ringed()[0]!);

    press('right');
    expect(ringed()).toEqual([suggestions()[start + 1]]);
    press('left');
    expect(ringed()).toEqual([suggestions()[start]]);
  });

  it('bez propozycji góra z wyników idzie od razu do nagłówka', () => {
    document.querySelector('[data-uia="suggestion-list-section"]')!.remove();
    press('down');

    press('up');

    expect(links()).toContain(ringed()[0]);
  });

  it('OK na propozycji: jeden klik, ring zostaje', () => {
    pressAll('down', 'up');
    const link = ringed()[0]!;

    press('ok');

    expect(clicks).toEqual([link]);
    expect(ringed()).toEqual([link]);
  });

  it('OK na wyniku: jeden klik, ring zdjęty, po zamknięciu modalu i `screen` search wraca na kartę bez klawisza', async () => {
    const card = results()[1]!;
    pressAll('down', 'right');

    press('ok');
    expect(clicks).toEqual([card]);
    expect(ringed()).toEqual([]);

    const modal = openModal();
    await settle();
    expect(ringed().map(nameOf)).toEqual(['play-button']);

    modal.remove();
    await settle();

    expect(ringed()).toEqual([card]);
  });

  it('OK na wyniku, karty brak po zamknięciu modalu: bez ringu do klawisza', async () => {
    const card = results()[1]!;
    pressAll('down', 'right', 'ok');
    const modal = openModal();
    await settle();
    card.remove();

    modal.remove();
    await settle();
    expect(ringed()).toEqual([]);

    press('down');
    expect(ringed()).toHaveLength(1);
    expect(results()).toContain(ringed()[0]);
  });

  it('propozycje zawinięte na drugi wiersz: dwa rzędy, prawo nie przechodzi między nimi, a dół z pierwszego trafia w drugi', () => {
    const [first, second] = [suggestions().slice(0, 6), suggestions().slice(6)];
    second.forEach((link, index) => stub(link, rect(60 + index * 120, 150, 110, 24)));
    pressAll('down', 'up', 'up');
    expect(first).toContain(ringed()[0]);

    rightUntil(first.at(-1)!);
    press('right');
    expect(ringed()).toEqual([first.at(-1)]);

    for (let i = 0; i < 5; i++) press('left');
    expect(ringed()).toEqual([first[0]]);

    press('down');
    expect(ringed()).toEqual([second[0]]);
    press('up');
    expect(ringed()).toEqual([first[0]]);
  });

  it('otwarte pole na `/search`: droga bez `focusin`, OK wchodzi, dół robi `blur()` i staje na propozycjach, kolejny dół na wynikach', () => {
    openField();
    pressAll('down', 'up', 'up');
    expect(links()).toContain(ringed()[0]);
    rightUntil(field());
    expect(focusins).toEqual([]);
    expect(document.activeElement).toBe(document.body);

    press('ok');
    expect(document.activeElement).toBe(field());
    expect(focusins).toEqual([field()]);
    expect(clicks).toEqual([]);

    press('down');
    expect(document.activeElement).toBe(document.body);
    expect(suggestions()).toContain(ringed()[0]);

    press('down');
    expect(results()).toContain(ringed()[0]);
    expect(focusins).toEqual([field()]);
  });

  it.each(['up', 'down', 'left', 'right'])('modal otwarty, klawisz %s: nagłówek, propozycje i wyniki nie są celem', async (key) => {
    const modal = openModal();
    await settle();
    for (let i = 0; i < 4; i++) {
      press(key);
      const [one, ...rest] = ringed();
      expect(rest).toEqual([]);
      expect(modal.contains(one!)).toBe(true);
    }
  });

  it('przez wszystkie kierunki dokładnie jeden ring, a pole nie dostaje fokusu', () => {
    const keys = ['down', 'up', 'up', 'up', 'right', 'right', 'right', 'down', 'down', 'right', 'down', 'left', 'up', 'up', 'left', 'up', 'down', 'down', 'right', 'up'];
    for (const key of keys) {
      press(key);
      expect(ringed()).toHaveLength(1);
    }
    expect(focusins).toEqual([]);
    expect(clicks).toEqual([]);
  });
});

describe('strona bez kart', () => {
  it('propozycje są, kart brak: pierwszy klawisz stawia ring na propozycjach', async () => {
    await startOn(search, '/search?q=1');
    document.querySelector('[data-uia="gallery"]')!.remove();

    press('down');

    expect(ringed()).toEqual([suggestions()[0]]);
  });

  it('członek bez kart (zmierzone `/latest`): pierwszy klawisz stawia ring w nagłówku', async () => {
    await startOn(browse, '/latest');
    document.querySelector('[data-uia="browse-page-sections"]')!.remove();

    press('down');

    expect(ringed()).toEqual([links()[0]]);
  });

  it('bez celów: bez ringu, handled', async () => {
    await startOn(browse, '/latest');
    document.querySelector('[data-uia="browse-page-sections"]')!.remove();
    document.querySelector('[data-uia="navigation"]')!.remove();

    expect(press('down')).toBe('handled');

    expect(ringed()).toEqual([]);
  });
});

describe('strona bez nagłówka', () => {
  it('bramka profili bez kafelków: bez wyjątku, handled, bez ringu i bez kliku', async () => {
    await startOn(profiles.replace(/<button data-uia="profile-selector\+tile-"[^>]*><\/button>/g, ''), '/browse');

    expect(press('down')).toBe('handled');
    expect(press('ok')).toBe('handled');
    expect(ringed()).toEqual([]);
    expect(clicks).toEqual([]);
  });

  it('rzędy bez `navigation`: ruch po kartach bez wyjątku, góra stoi', async () => {
    await startOn(browse, '/browse');
    document.querySelector('[data-uia="navigation"]')!.remove();
    const card = cardsOf(carouselRows()[0]!)[0];

    press('down');
    expect(press('up')).toBe('handled');

    expect(ringed()).toEqual([card]);
  });
});

describe('fokus Netflixa przy zmianie ekranu', () => {
  it('autofokus: pierwszy `screen` dokumentu to search, a pole ma fokus: `blur()`, bez ringu do klawisza', async () => {
    load(search, '/search?q=1');
    openField();
    field().focus();
    expect(document.activeElement).toBe(field());

    runtime = start(config, window, { netflix: driver })!;
    await settle();

    expect(document.activeElement).toBe(document.body);
    expect(ringed()).toEqual([]);

    press('down');
    expect(ringed()).toEqual([results()[0]]);
  });

  it('`browse` zmienione na `search` w trakcie wpisywania: pole zostaje z fokusem', async () => {
    await startOn(browse, '/browse');
    openField();
    field().focus();

    window.history.replaceState(null, '', '/search?q=1');
    document.body.append(document.createElement('div'));
    await settle();

    expect(document.activeElement).toBe(field());
  });

  it('pierwszy `screen` to nie search: pole z fokusem zostaje', async () => {
    load(browse, '/browse');
    openField();
    field().focus();

    runtime = start(config, window, { netflix: driver })!;
    await settle();

    expect(document.activeElement).toBe(field());
  });

  it('kolejny `screen` search po modalu nie zabiera fokusu polu', async () => {
    await startOn(search, '/search?q=1');
    const modal = openModal();
    await settle();
    modal.remove();
    openField();
    field().focus();
    await settle();

    expect(document.activeElement).toBe(field());
  });
});
