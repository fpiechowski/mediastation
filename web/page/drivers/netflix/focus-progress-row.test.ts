// @vitest-environment jsdom
// DW-94 (7.27) przez cały runtime na `browse-progress-row.html` (zrzut /browse z 2026-11-06): krótki rząd `progress-card` (rząd 2),
// który Netflix przesuwa o mniej niż
// stronę. Karuzela jest udawana jak na żywo (pomiar z 2026-11-06): klik przycisku ustawia po chwili (React) inline `transform`
// toru na wartość końcową, a przejście CSS na `transform` (750 ms, z wygaszeniem) zwraca `getAnimations` sekcji. Prostokąty kart
// idą za bieżącym przesunięciem toru w udawanym czasie. Kroki i trzymana strzałka jak w krokach 5-7 `tools/check-netflix-dpad.ps1`.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { createFocusEngine, type FocusEngine, type FocusRow } from '../../runtime/focus';
import { start, type PageConfig, type PageRuntime } from '../../runtime/runtime';
import { SCREEN_CHECK_MS } from '../../runtime/screen';
import { netflixDriver, translateXPx } from './driver';
import fixture from './fixtures/browse-progress-row.html?raw';
import modalFixture from './fixtures/modal.html?raw';

const VIEWPORT = 1920;
const CARD_X = 60;
const STEP = 256;
const CARD_WIDTH = 248;
const VISIBLE = 7;
const DURATION = 750;
// Przejścia nie ma jeszcze w tym samym zadaniu co klik (pomiar), więc rusza chwilę później.
const COMMIT_MS = 20;
const TRACK_WIDTH = 1800;
const CARD = 'a[data-uia$="-card"]';
// Tor kart: w zrzucie karty są dziećmi `carousel-scroller`.
const TRACK = '[data-uia="carousel-scroller"]';
const MODAL_SELECTOR = '[data-uia="modal-motion-container-DETAIL_MODAL"]';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };

const rect = (left: number, top: number, width: number, height = 140) => ({ left, right: left + width, top, bottom: top + height, width, height, x: left, y: top }) as DOMRect;
const everything = () => [...document.querySelectorAll<HTMLElement>('*')];
const ringed = () => everything().filter((element) => element.style.getPropertyValue('box-shadow') !== '');
const sections = () => [...document.querySelectorAll<HTMLElement>('section')];
const cardsOf = (section: Element) => [...section.querySelectorAll<HTMLElement>(CARD)];
const onScreen = (element: Element) => {
  const { left, right, width } = element.getBoundingClientRect();
  return element.isConnected && width > 0 && left >= 0 && right <= VIEWPORT;
};
// `cubic-bezier(0.4, 0, 0.2, 1)` z pomiaru w przybliżeniu: szybki start, długie wygaszenie.
const ease = (progress: number) => 1 - (1 - progress) ** 3;

/** `getComputedStyle(tor).transform` w trakcie przejścia, jak w przeglądarce: bieżąca macierz. */
const computedTransform = new Map<Element, () => string>();

/** Kopia karty jak nowy węzeł Reacta, a nie kopia DOM: bez stylu inline, więc i bez ringu oryginału. */
function cloneCard(card: HTMLElement): HTMLElement {
  const clone = card.cloneNode(true) as HTMLElement;
  clone.removeAttribute('style');
  return clone;
}

/**
 * Karuzela Netflixa na sekcji: klik przesuwa o najwyżej stronę (`perPage`; krótkie rzędy 2026-11-06 przesuwały o 6 i 4), ale nie
 * dalej niż do końca kart w DOM, a drugi klik w trakcie przejścia przestawia cel o kolejną stronę. `appendOnFirst` kart-klonów
 * dochodzi na końcu przy pierwszym przesunięciu: na żywo 2026-11-01 (dowody 20261101-012913) stan `right-7`, czytany ok. 300 ms
 * po klawiszu, miał już 311 kart zamiast 303.
 * `circular`: rząd kołowy jak 8 tytułów `progress-card` na żywo 2026-11-06 (dowody 20261106-004233). Przed tytułami stoi cykl kopii
 * poza ekranem (na żywo `left-2` trafił w kartę przed oznaczoną), lewy przycisk pokazuje się po pierwszym przesunięciu, a gdy
 * przejście skończy się co najmniej cykl za tytułami, tor wraca bez animacji o cykl: każda karta skacze o 8 × 256 px w prawo,
 * a to samo miejsce zajmuje inny element tego samego tytułu.
 */
function netflixCarousel(section: HTMLElement, top: number, { appendOnFirst = 0, perPage = VISIBLE, circular = false } = {}) {
  const track = section.querySelector<HTMLElement>(TRACK)!;
  Object.defineProperty(track, 'offsetWidth', { configurable: true, get: () => TRACK_WIDTH });
  const cards = () => [...track.querySelectorAll<HTMLElement>(CARD)];
  const titles = cards();
  const cycle = circular ? titles.length : 0;
  for (const title of titles.slice(0, cycle)) track.insertBefore(cloneCard(title), titles[0]!);
  // Przesunięcie toru w px; kopie przed tytułami stoją poza ekranem po lewej.
  let from = -cycle * STEP;
  let to = from;
  let goal = from;
  // Suma przestawień o cykl: cel kliku, którego przejście jeszcze nie ruszyło, liczy się od bieżącej bazy.
  let base = 0;
  let begun = -Infinity;
  let appended = false;
  let scrolled = false;
  const now = () => performance.now();
  const offset = () => {
    const time = now();
    return time >= begun + DURATION ? to : from + (to - from) * ease((time - begun) / DURATION);
  };
  const draw = (card: HTMLElement) => {
    card.scrollIntoView = vi.fn();
    card.getBoundingClientRect = () => rect(CARD_X + cards().indexOf(card) * STEP + offset(), top, CARD_WIDTH);
  };
  cards().forEach(draw);

  const firstAt = (value: number) => Math.round(-value / STEP);
  const room = (delta: -1 | 1) => (delta > 0 ? cards().length - (firstAt(goal) + VISIBLE) : firstAt(goal));
  const button = (side: 'left' | 'right') => section.querySelector<HTMLElement>(`[data-uia="carousel-hawkins-${side}-button"]`)!;
  const endValue = () => `translateX(calc(${(to / TRACK_WIDTH) * 100}% + 0px))`;
  button('right').getBoundingClientRect = () => rect(VIEWPORT - 28, top, room(1) > 0 ? 28 : 0);
  button('left').getBoundingClientRect = () => rect(0, top, room(-1) > 0 && (scrolled || !circular) ? 28 : 0);
  const clicks: Array<-1 | 1> = [];
  for (const delta of [-1, 1] as const) {
    button(delta > 0 ? 'right' : 'left').addEventListener('click', () => {
      const count = Math.min(perPage, room(delta));
      if (count <= 0) return;
      clicks.push(delta);
      scrolled = true;
      goal -= delta * count * STEP;
      const target = goal - base;
      setTimeout(() => {
        from = offset();
        to = target + base;
        begun = now();
        const started = begun;
        track.style.transform = endValue();
        if (!appended && appendOnFirst > 0) {
          appended = true;
          const originals = cards().slice(cycle);
          for (let i = 0; i < appendOnFirst; i++) {
            const clone = cloneCard(originals[i % originals.length]!);
            track.insertBefore(clone, button('right'));
            draw(clone);
          }
        }
        if (circular) {
          setTimeout(() => {
            if (begun !== started || firstAt(to) < 2 * cycle) return;
            to += cycle * STEP;
            from = to;
            goal += cycle * STEP;
            base += cycle * STEP;
            track.style.transform = endValue();
          }, DURATION);
        }
      }, COMMIT_MS);
    });
  }
  const running = () => now() < begun + DURATION;
  (section as { getAnimations?: unknown }).getAnimations = () => (running() ? [{ playState: 'running', transitionProperty: 'transform', effect: { target: track } }] : []);
  computedTransform.set(track, () => `matrix(1, 0, 0, 1, ${offset()}, 0)`);
  /** Lewa krawędź karty po wszystkich klikach, z celu samej symulacji. */
  const restLeft = (card: HTMLElement) => CARD_X + cards().indexOf(card) * STEP + goal;
  return { cards, titles, clicks, track, running, restLeft, leftWidth: () => button('left').getBoundingClientRect().width };
}

function load(html: string): void {
  document.documentElement.innerHTML = new DOMParser().parseFromString(html, 'text/html').documentElement.innerHTML;
  window.history.replaceState(null, '', '/browse');
  for (const element of document.querySelectorAll<HTMLElement>('*')) element.scrollIntoView = vi.fn();
}

/** Modal z fixture'a z akcjami w wierszu y = 506, jak w `focus-modal.test.ts`. */
function openModal(): HTMLElement {
  const source = new DOMParser().parseFromString(modalFixture, 'text/html').querySelector(MODAL_SELECTOR)!;
  const modal = document.importNode(source, true) as HTMLElement;
  document.body.append(modal);
  for (const element of modal.querySelectorAll<HTMLElement>('*')) element.scrollIntoView = vi.fn();
  const actions = [...modal.querySelectorAll<HTMLElement>('[data-uia="play-button"], [data-uia="add-to-my-list"], [data-uia="thumbs-rate-button"], [data-uia^="audio-toggle"], [data-uia="previewModal-closebtn"]')];
  actions.forEach((action, index) => {
    action.getBoundingClientRect = () => rect(483 + index * 120, 506, 100);
  });
  return modal;
}

let runtime: PageRuntime;
let next = 0;
const press = (key: string) => runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: `p-${next++}`, payload: { key, repeat: false } }));
const tick = (ms: number) => vi.advanceTimersByTimeAsync(ms);
const settle = () => tick(SCREEN_CHECK_MS + 1);

// Okno jest wspólne dla testów, więc obserwator poprzedniego runtime musi zamilknąć.
const observers: MutationObserver[] = [];
const RealObserver = window.MutationObserver;
window.MutationObserver = class extends RealObserver {
  constructor(callback: MutationCallback) {
    super(callback);
    observers.push(this);
  }
};

beforeEach(() => {
  vi.useFakeTimers();
  window.innerWidth = VIEWPORT;
  computedTransform.clear();
  const real = window.getComputedStyle.bind(window);
  vi.spyOn(window, 'getComputedStyle').mockImplementation((element, pseudo) => {
    const transform = computedTransform.get(element);
    return transform === undefined ? real(element, pseudo) : ({ transform: transform() } as CSSStyleDeclaration);
  });
});

afterEach(() => {
  for (const observer of observers.splice(0)) observer.disconnect();
  vi.useRealTimers();
  vi.restoreAllMocks();
});

/** Kopie kart wiersza przed prawym przyciskiem, aż wiersz ma `count` kart. */
function fillRow(section: HTMLElement, count: number): void {
  const originals = cardsOf(section);
  const right = section.querySelector('[data-uia="carousel-hawkins-right-button"]')!;
  for (let i = originals.length; i < count; i++) right.parentElement!.insertBefore(cloneCard(originals[i % originals.length]!), right);
}

/** Fixture, karuzele i runtime; dwie strzałki w dół stawiają ring na pierwszym tytule rzędu `progress-card`. */
async function startOnFixture({ controlCards = 8, perPage = VISIBLE } = {}) {
  load(fixture);
  const progress = sections().find((section) => section.querySelector('a[data-uia="progress-card"]') !== null)!;
  const [above, control] = sections().filter((section) => section !== progress);
  // Rząd kontrolny pod rzędem `progress-card` dostaje kopie kart przed startem, bo pełna strona to 7 kart za oknem.
  fillRow(control!, controlCards);
  netflixCarousel(above!, 100);
  const short = netflixCarousel(progress, 300, { appendOnFirst: 8, perPage, circular: true });
  const full = netflixCarousel(control!, 600);
  runtime = start(config, window, { netflix: netflixDriver })!;
  await settle();
  press('down');
  press('down');
  expect(ringed()).toEqual([short.titles[0]]);
  return { short, full, mark: short.titles[0]! };
}

const ringIndex = (cards: readonly HTMLElement[]) => cards.indexOf(ringed()[0]!);
const hrefOf = (element: Element | undefined) => element?.getAttribute('href') ?? null;

/** Krok w kolejności tytułów rzędu kołowego: 0, +1 albo −1, bo element tytułu zmienia się po przestawieniu o cykl. */
function titleStep(titles: readonly HTMLElement[], before: string | null, after: string | null): number {
  const hrefs = titles.map((title) => hrefOf(title));
  const n = hrefs.length;
  const delta = (hrefs.indexOf(after) - hrefs.indexOf(before) + n) % n;
  return delta > n / 2 ? delta - n : delta;
}

/**
 * 24 × prawo co 130 ms, jak trzymany klawisz; każdy o jeden tytuł albo postój na krawędzi, a ring zaraz po klawiszu na karcie,
 * która stanie na ekranie (z celu symulacji). Zwraca liczbę ruchów i tytuł, na który ring poszedł ostatnio.
 */
async function holdRight(short: ReturnType<typeof netflixCarousel>): Promise<{ moves: number; title: string | null }> {
  let moves = 0;
  for (let i = 0; i < 24; i++) {
    const before = hrefOf(ringed()[0]);
    expect(press('right')).toBe('handled');
    expect(ringed()).toHaveLength(1);
    const step = titleStep(short.titles, before, hrefOf(ringed()[0]));
    expect([0, 1]).toContain(step);
    moves += step;
    const left = short.restLeft(ringed()[0]!);
    expect(left).toBeGreaterThanOrEqual(0);
    expect(left + CARD_WIDTH).toBeLessThanOrEqual(VIEWPORT);
    await tick(130);
  }
  return { moves, title: hrefOf(ringed()[0]) };
}

/** Po przejściu i przestawieniu: jeden ring, na ekranie w bieżącej geometrii, na tytule, na który ring poszedł ostatnio. */
function expectSettledOn(title: string | null): HTMLElement {
  expect(ringed()).toHaveLength(1);
  const ring = ringed()[0]!;
  expect(onScreen(ring)).toBe(true);
  expect(hrefOf(ring)).toBe(title);
  return ring;
}

describe('krótki rząd progress-card (DW-94)', () => {
  it('kroki: 8 × prawo po jednej karcie, w spoczynku ring na ekranie; 8 × lewo z powrotem na pierwszą stronę', async () => {
    const { short, mark } = await startOnFixture();
    const start = short.cards().indexOf(mark);

    for (let index = 1; index <= 8; index++) {
      press('right');
      expect(ringIndex(short.cards())).toBe(start + index);
      await tick(500);
    }
    const last = hrefOf(ringed()[0]);
    await tick(1200);
    // Osiem tytułów i osiem kroków: rząd kołowy wrócił o cykl, a ring stoi na tym samym tytule w innym elemencie.
    expectSettledOn(last);
    expect(short.leftWidth()).toBeGreaterThan(0);
    // Pierwszy klik przesunął o 1 kartę, a drugi, w trakcie przejścia i po dojściu klonów, o stronę.
    expect(short.clicks).toEqual([1, 1]);

    for (let i = 0; i < 8; i++) {
      const before = ringed()[0]!;
      press('left');
      expect(ringIndex(short.cards())).toBe(short.cards().indexOf(before) - 1);
      expect(titleStep(short.titles, hrefOf(before), hrefOf(ringed()[0]))).toBe(-1);
      await tick(500);
    }
    const back = hrefOf(ringed()[0]);
    await tick(1200);

    expect(back).toBe(hrefOf(mark));
    expectSettledOn(back);
  });

  it('przestawienie rzędu kołowego o cykl: ring bez klawisza przechodzi na ten sam tytuł na ekranie', async () => {
    const { short, mark } = await startOnFixture();
    for (let i = 0; i < 8; i++) {
      press('right');
      await tick(500);
    }
    const jumped = ringed()[0]!;
    expect(hrefOf(jumped)).toBe(hrefOf(mark));

    await tick(1200);

    expect(onScreen(jumped)).toBe(false);
    expect(ringed()).toEqual([mark]);
    expect(onScreen(mark)).toBe(true);
    expect(short.running()).toBe(false);
  });

  it('trzymane prawo: po puszczeniu ring na ekranie, co najmniej 8 kart dalej, a 500 ms później stoi', async () => {
    const { short } = await startOnFixture();

    const { moves, title } = await holdRight(short);
    await tick(1200);
    const settled = expectSettledOn(title);
    await tick(500);

    expect(ringed()).toEqual([settled]);
    expect(moves).toBeGreaterThanOrEqual(8);
    expect(short.running()).toBe(false);
  });

  it.each([4, 6])('trzymane prawo na rzędzie przesuwanym o %i karty: ring zawsze na karcie, która stanie na ekranie', async (perPage) => {
    const { short } = await startOnFixture({ perPage });

    const { moves, title } = await holdRight(short);
    await tick(1200);

    expectSettledOn(title);
    expect(moves).toBeGreaterThanOrEqual(8);
  });

  it.each([VISIBLE, 4])('modal po trzymanej strzałce, rząd przesuwany o %i: OK na karcie z ringiem, zamknięcie, ring z powrotem na niej i na ekranie', async (perPage) => {
    const { short } = await startOnFixture({ perPage });
    const { title } = await holdRight(short);
    await tick(1200);
    const released = expectSettledOn(title);
    const clicked: HTMLElement[] = [];
    released.addEventListener('click', (event) => {
      event.preventDefault();
      clicked.push(released);
    });

    press('ok');
    expect(clicked).toEqual([released]);
    const modal = openModal();
    await settle();
    expect(ringed().map((element) => element.getAttribute('data-uia'))).toEqual(['play-button']);
    modal.remove();
    await settle();

    expect(ringed()).toEqual([released]);
    expect(onScreen(released)).toBe(true);
  });
});

describe('rząd kontrolny z pełną stroną', () => {
  it('8 × prawo po jednej karcie, jeden klik przesuwa o 7, w spoczynku ring na ekranie', async () => {
    const { full } = await startOnFixture({ controlCards: 14 });
    press('down');
    expect(ringed()).toEqual([full.cards()[0]]);

    for (let index = 1; index <= 8; index++) {
      press('right');
      expect(ringIndex(full.cards())).toBe(index);
      await tick(500);
    }
    await tick(1200);

    expect(full.clicks).toEqual([1]);
    expect(full.track.style.transform).not.toBe('');
    expect(onScreen(ringed()[0]!)).toBe(true);
  });
});

describe('translateXPx', () => {
  it.each([
    ['matrix(1, 0, 0, 1, -548.571, 0)', 1000, -548.571],
    ['matrix3d(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, -120.5, 4, 0, 1)', 1000, -120.5],
    ['translateX(calc(-214.286% + 300px))', 1000, -2142.86 + 300],
    ['translateX(calc(10px - 50%))', 200, -90],
    ['translateX(-50px)', 1000, -50],
    ['translateX(-12.5%)', 1600, -200],
    ['translateX(0)', 1000, 0],
    ['translate(10%, 5px)', 200, 20],
    ['translate3d(-120px, 0px, 0px)', 1000, -120],
    ['translate3d(calc(-100% + 60px), 0px, 0px)', 1800, -1740],
    ['none', 1000, 0],
    ['', 1000, 0],
    ['  none ', 1000, 0],
  ])('%s przy szerokości %i: %d px', (value, width, expected) => {
    expect(translateXPx(value, width)).toBeCloseTo(expected, 6);
  });

  it.each([
    'translateX(5em)',
    'translateX(1vw)',
    'translateX(7)',
    'translateX(calc(10px 5%))',
    'translateX(calc(10px + 1em))',
    'translateX(calc(min(1px, 2px)))',
    'translateX(10px) scale(2)',
    'scale(2)',
    'rotate(1deg)',
    'translateY(10px)',
    'matrix(1, 0, 0, 1)',
    'matrix(1, 0, 0, 1, x, 0)',
    'translate3d(1px, 2px)',
    'inherit',
  ])('%s: null', (value) => {
    expect(translateXPx(value, 1000)).toBeNull();
  });
});

describe('travel rzędu karuzeli', () => {
  /** Rzędy, które driver daje silnikowi przy strzałce, bez prawdziwego silnika. */
  function rowsOf(): FocusRow[] {
    const engine = createFocusEngine(window);
    let rows: readonly FocusRow[] = [];
    const focus: FocusEngine = { ...engine, move: (given) => void (rows = given) };
    netflixDriver.onAction('right', { document, focus, history: window.history, navigate: () => {}, reloadPaused: () => false, trustedKey: () => {} }, false);
    return [...rows];
  }

  function progressRow(): { row: FocusRow; section: HTMLElement; track: HTMLElement } {
    load(fixture);
    const section = sections().find((candidate) => candidate.querySelector('a[data-uia="progress-card"]') !== null)!;
    const track = section.querySelector<HTMLElement>(TRACK)!;
    Object.defineProperty(track, 'offsetWidth', { configurable: true, get: () => TRACK_WIDTH });
    return { row: rowsOf().find((candidate) => candidate.key === section)!, section, track };
  }

  const transition = (target: Element, property = 'transform', playState = 'running') => ({ playState, transitionProperty: property, effect: { target } });
  const withAnimations = (section: HTMLElement, animations: () => unknown) => {
    (section as { getAnimations?: unknown }).getAnimations = animations;
  };

  it('każdy rząd karuzeli ma travel, a bez getAnimations (jsdom) daje null', () => {
    const { row } = progressRow();

    expect(rowsOf().filter((candidate) => candidate.key.matches('[data-uia^="carousel-row-section"]')).every((candidate) => typeof candidate.travel === 'function')).toBe(true);
    expect(row.travel!()).toBeNull();
  });

  it('jedno trwające przejście transform toru: koniec z inline minus bieżące z getComputedStyle', () => {
    const { row, section, track } = progressRow();
    track.style.transform = 'translateX(calc(-100% + 60px))';
    computedTransform.set(track, () => 'matrix(1, 0, 0, 1, -500, 0)');
    withAnimations(section, () => [transition(track), transition(track, 'opacity')]);

    expect(row.travel!()).toBeCloseTo(-1740 + 500, 6);
  });

  it('getAnimations dostaje subtree', () => {
    const { row, section } = progressRow();
    const spy = vi.fn(() => []);
    withAnimations(section, spy);

    row.travel!();

    expect(spy).toHaveBeenCalledWith({ subtree: true });
  });

  it('przejście toru obok przejścia samej karty: liczy się tylko tor', () => {
    const { row, section, track } = progressRow();
    track.style.transform = 'translateX(-256px)';
    computedTransform.set(track, () => 'matrix(1, 0, 0, 1, -100, 0)');
    withAnimations(section, () => [transition(cardsOf(section)[0]!), transition(track)]);

    expect(row.travel!()).toBeCloseTo(-156, 6);
  });

  type Animations = (track: Element, section: Element) => unknown;
  const cases = (entries: ReadonlyArray<readonly [string, Animations]>) => entries;

  // Rząd, o którym wiadomo, że stoi: `getAnimations` jest, a żaden tor z kartami się nie przesuwa.
  it.each(
    cases([
      ['brak przejść', () => []],
      ['przejście wstrzymane', (track) => [transition(track, 'transform', 'paused')]],
      ['tylko inna właściwość', (track) => [transition(track, 'opacity')]],
      ['cel bez kart', (_track, section) => [transition(section.querySelector('[data-uia="carousel-hawkins-right-button"]')!)]],
      ['tylko przejście karty', (_track, section) => [transition(cardsOf(section)[0]!)]],
      ['bez celu', () => [{ playState: 'running', transitionProperty: 'transform', effect: null }]],
    ]),
  )('%s: 0', (_name, animations) => {
    const { row, section, track } = progressRow();
    track.style.transform = 'translateX(-256px)';
    computedTransform.set(track, () => 'matrix(1, 0, 0, 1, -100, 0)');
    withAnimations(section, () => animations(track, section));

    expect(row.travel!()).toBe(0);
  });

  it.each(
    cases([
      ['dwa przejścia transform toru', (track) => [transition(track), transition(track)]],
      ['nie tablica', () => 'x'],
      [
        'rzuca',
        () => {
          throw new Error('x');
        },
      ],
    ]),
  )('%s: null', (_name, animations) => {
    const { row, section, track } = progressRow();
    track.style.transform = 'translateX(-256px)';
    computedTransform.set(track, () => 'matrix(1, 0, 0, 1, -100, 0)');
    withAnimations(section, () => animations(track, section));

    expect(row.travel!()).toBeNull();
  });

  it.each([
    ['pusty koniec', '', 'matrix(1, 0, 0, 1, -100, 0)'],
    ['nieznana jednostka końca', 'translateX(5em)', 'matrix(1, 0, 0, 1, -100, 0)'],
    ['nieznany zapis bieżący', 'translateX(-256px)', 'perspective(10px)'],
  ])('%s: null', (_name, end, current) => {
    const { row, section, track } = progressRow();
    track.style.transform = end;
    // jsdom może nie przyjąć zapisu inline, więc odczyt końca idzie przez podstawiony styl.
    Object.defineProperty(track, 'style', { configurable: true, value: { transform: end } });
    computedTransform.set(track, () => current);
    withAnimations(section, () => [transition(track)]);

    expect(row.travel!()).toBeNull();
  });
});

describe('ring za tytułem po przestawieniu rzędu kołowego', () => {
  const api = (focus: FocusEngine) => ({ document, focus, history: window.history, navigate: () => {}, reloadPaused: () => false, trustedKey: () => {} });
  const place = (element: HTMLElement, left: number) => {
    element.getBoundingClientRect = () => rect(left, 300, CARD_WIDTH);
  };

  /** Rząd `progress-card`: ring na karcie 0 poza ekranem (x 2108), a jej kopia z tym samym `href` w miejscu 0. */
  function rebased() {
    load(fixture);
    const section = sections().find((candidate) => candidate.querySelector('a[data-uia="progress-card"]') !== null)!;
    const scroller = section.querySelector<HTMLElement>(TRACK)!;
    const cards = cardsOf(section);
    const twin = cloneCard(cards[0]!);
    twin.scrollIntoView = vi.fn();
    scroller.insertBefore(twin, cards[0]!);
    cards.forEach((card, index) => place(card, CARD_X + (index + 8) * STEP));
    place(twin, CARD_X);
    // Rząd stoi: `getAnimations` jest i nic się nie przesuwa.
    (section as { getAnimations?: unknown }).getAnimations = () => [];
    const engine = createFocusEngine(window);
    engine.set(cards[0]!);
    return { section, scroller, cards, twin, engine };
  }

  it('w spoczynku: ring przechodzi na jedyną kartę z tym samym href na ekranie, bez klawisza', () => {
    const { cards, twin, engine } = rebased();
    expect(engine.isInView(cards[0]!)).toBe(false);

    netflixDriver.onTick!(api(engine));

    expect(engine.current()).toBe(twin);
  });

  it('strzałka po przestawieniu rusza od kopii na ekranie', () => {
    const { cards, twin, engine } = rebased();
    // Za kopią w DOM stoi następny tytuł, w miejscu 1.
    const next = cloneCard(cards[1]!);
    next.scrollIntoView = vi.fn();
    twin.after(next);
    place(next, CARD_X + STEP);

    expect(netflixDriver.onAction('right', api(engine), false)).toBe('ring');

    expect(engine.current()).toBe(next);
  });

  it('an arrow that stops at the row edge after the ring followed the twin is still `ring`', () => {
    const { twin, engine } = rebased();

    expect(netflixDriver.onAction('left', api(engine), false)).toBe('ring');

    expect(engine.current()).toBe(twin);
  });

  it.each([
    ['travel nieznany (bez getAnimations)', ({ section }: ReturnType<typeof rebased>) => delete (section as { getAnimations?: unknown }).getAnimations],
    [
      'rząd w ruchu',
      ({ section, scroller }: ReturnType<typeof rebased>) => {
        scroller.style.transform = 'translateX(-256px)';
        computedTransform.set(scroller, () => 'matrix(1, 0, 0, 1, -100, 0)');
        (section as { getAnimations?: unknown }).getAnimations = () => [{ playState: 'running', transitionProperty: 'transform', effect: { target: scroller } }];
      },
    ],
    ['ring na ekranie', ({ cards, twin }: ReturnType<typeof rebased>) => (place(cards[0]!, CARD_X + STEP), place(twin, CARD_X + 2 * STEP))],
    ['kopia poza ekranem', ({ twin }: ReturnType<typeof rebased>) => place(twin, -400)],
    ['na ekranie tylko inny tytuł', ({ twin }: ReturnType<typeof rebased>) => twin.setAttribute('href', '/browse?jbv=99')],
    [
      'kopia w innym rzędzie',
      ({ twin }: ReturnType<typeof rebased>) => {
        const other = sections().find((candidate) => candidate.querySelector('a[data-uia="standard-card"]') !== null)!;
        other.querySelector(TRACK)!.prepend(twin);
      },
    ],
    [
      'dwie kopie na ekranie',
      ({ scroller, twin }: ReturnType<typeof rebased>) => {
        const second = cloneCard(twin);
        place(second, CARD_X + STEP);
        scroller.prepend(second);
      },
    ],
    [
      'otwarty modal',
      () => {
        const modal = document.createElement('div');
        modal.setAttribute('data-uia', 'modal-motion-container-DETAIL_MODAL');
        document.body.append(modal);
      },
    ],
  ] as const)('%s: ring zostaje', (_name, change) => {
    const setup = rebased();
    change(setup);

    netflixDriver.onTick!(api(setup.engine));

    expect(setup.engine.current()).toBe(setup.cards[0]);
  });
});
