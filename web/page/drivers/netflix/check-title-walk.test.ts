// @vitest-environment jsdom
// Pomiar po tytule kroków 5 i 6 `tools/check-netflix-dpad.ps1` (wpis 35, DW-128): `$MarkTemplate` i `$StateTemplate` czytane
// z `tools/check-netflix-dpad/page-expressions.ps1`, więc test sprawdza ten sam tekst, który kontrola wysyła na stronę. Test werdyktu
// bez Netflixa: rząd z prostokątami, ring stawiany ręcznie tak, jak robi to produkt, i odczyty stanu jak po każdym klawiszu.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import pageExpressions from '../../../../tools/check-netflix-dpad/page-expressions.ps1?raw';
import { FOCUS_RING } from '../../runtime/focus';

const CARD = 'a[data-uia$="-card"]';
const ROW = '[data-uia^="carousel-row-section"]';

/** Treść here-stringu `$Name = @' ... '@` z pliku PowerShella. */
function hereString(source: string, name: string): string {
  const match = new RegExp(String.raw`^\$${name} = @'\r?\n([\s\S]*?)\r?\n'@`, 'm').exec(source);
  if (match === null) throw new Error(`no here-string $${name} in tools/check-netflix-dpad/page-expressions.ps1`);
  return match[1]!;
}

// Podstawienia jak w `tools/check-netflix-dpad.ps1`: token ringu z `focus.ts` i klucz profilu.
const markExpression = hereString(pageExpressions, 'MarkTemplate').replace('__RING__', FOCUS_RING);
const stateExpression = hereString(pageExpressions, 'StateTemplate').replace('__RING__', FOCUS_RING).replace('__KEY__', 'ms-netflix-last-profile');

// Pośredni `eval`: wyrażenie biegnie w zasięgu globalnym jak `Runtime.evaluate`, z oknem jsdom i fałszywymi timerami.
const evaluate = (expression: string): unknown => (0, eval)(expression);

interface State {
  ringCount: number;
  titleStep: number | null;
  titleWalk: number | null;
  titleCount: number;
  onMarkTitle: boolean;
  inMarkedTitles: boolean;
  walkBroken: boolean | null;
  fromLast: number | null;
  inMarkedPage: boolean;
  isMark: boolean;
}

const state = () => JSON.parse(evaluate(stateExpression) as string) as State;
const mark = () => evaluate(markExpression) as boolean;

const rect = (left: number, top: number, width: number, height = 140) => ({ left, right: left + width, top, bottom: top + height, width, height, x: left, y: top }) as DOMRect;
const cards = () => [...document.querySelectorAll<HTMLElement>(`${ROW} ${CARD}`)];

/** Karta co 256 px od x = 60 w kolejności DOM rzędu, więc 7 w ekranie 1920; poza kartami bez rozmiaru. */
function layout(this: Element): DOMRect {
  const row = this.isConnected && this.matches(CARD) ? this.closest(ROW) : null;
  if (row === null) return rect(0, 0, 0, 0);
  return rect(60 + [...row.querySelectorAll(CARD)].indexOf(this) * 256, 300, 248);
}

function card(title: number): HTMLElement {
  const element = document.createElement('a');
  element.setAttribute('data-uia', 'standard-card');
  element.setAttribute('href', `/browse?jbv=${title}`);
  return element;
}

/** Rząd z kartami tytułów `titles` w tej kolejności DOM. */
function row(titles: readonly number[]): HTMLElement {
  const section = document.createElement('section');
  section.setAttribute('data-uia', 'carousel-row-section-0');
  const scroller = document.createElement('div');
  scroller.setAttribute('data-uia', 'carousel-scroller');
  scroller.append(...titles.map(card));
  section.append(scroller);
  document.body.append(section);
  return section;
}

/** Ring produktu: jeden element z tokenem `important`. */
function ringOn(element: HTMLElement | undefined): void {
  for (const other of document.querySelectorAll<HTMLElement>('[style]')) other.style.removeProperty('box-shadow');
  element?.style.setProperty('box-shadow', FOCUS_RING, 'important');
}

const ringed = () => cards().find((element) => element.style.getPropertyValue('box-shadow') !== '');
const titleOf = (element: Element | undefined) => Number(new URLSearchParams(element?.getAttribute('href')?.split('?')[1]).get('jbv'));
/** Pierwsza karta tytułu w DOM rzędu. */
const cardOf = (title: number) => cards().find((element) => titleOf(element) === title);

/** Rząd jak po przerysowaniu: nowe elementy z tymi samymi `href`, a ring produktu na karcie tego samego tytułu. */
function redraw(section: HTMLElement): void {
  const title = titleOf(ringed());
  const scroller = section.querySelector('[data-uia="carousel-scroller"]')!;
  scroller.replaceChildren(...[...scroller.children].map((element) => card(titleOf(element))));
  ringOn(cardOf(title));
}

type Holder = Record<string, unknown> & { msWalkTimer?: ReturnType<typeof setInterval>; msWalkStop?: ReturnType<typeof setTimeout> };

beforeEach(() => {
  vi.useFakeTimers();
  window.innerWidth = 1920;
  document.body.replaceChildren();
  // jsdom nie ma `elementFromPoint`, a stan czyta z niego tylko `ringOnTop`.
  document.elementFromPoint = () => null;
  vi.spyOn(Element.prototype, 'getBoundingClientRect').mockImplementation(layout);
});

afterEach(() => {
  const holder = console.info as unknown as Holder;
  if (holder.msWalkTimer !== undefined) clearInterval(holder.msWalkTimer);
  if (holder.msWalkStop !== undefined) clearTimeout(holder.msWalkStop);
  for (const name of Object.keys(holder)) if (name.startsWith('ms')) delete holder[name];
  vi.useRealTimers();
  vi.restoreAllMocks();
});

describe('krok 5: 8 × prawo i 8 × lewo po tytule', () => {
  it('podmiana elementów rzędu w środku drogi w lewo: kroki ±1, przechadzka 8 i 0, `left-settled` na tytule znacznika', () => {
    const section = row(Array.from({ length: 20 }, (_, index) => index + 1));
    ringOn(cardOf(1));
    expect(mark()).toBe(true);
    expect(state().titleStep).toBe(0);

    for (let i = 1; i <= 8; i++) {
      ringOn(cardOf(1 + i));
      vi.advanceTimersByTime(300);
      const right = state();
      expect(right.titleStep).toBe(1);
      expect(right.titleWalk).toBe(i);
    }
    const settled = state();
    expect(settled).toMatchObject({ titleStep: 0, titleWalk: 8, titleCount: 20, onMarkTitle: false, walkBroken: false });

    for (let i = 1; i <= 8; i++) {
      // Między `left-5` a `left-6` (dowody 20261107-222706): te same `href` w nowych elementach.
      if (i === 6) redraw(section);
      ringOn(cardOf(9 - i));
      vi.advanceTimersByTime(300);
      const left = state();
      expect(left.titleStep).toBe(-1);
      // Odległość w DOM nie przeżywa podmiany: poprzedni element z ringiem wypadł z DOM.
      if (i === 6) expect(left.fromLast).toBeNull();
    }
    const back = state();

    expect(back).toMatchObject({ titleStep: 0, titleWalk: 0, onMarkTitle: true, inMarkedTitles: true, walkBroken: false });
    // Pola DOM zostają jako dowód: znacznik to już inny element.
    expect(back.isMark).toBe(false);
    expect(back.inMarkedPage).toBe(false);
  });

  it('ring znika i wraca: odczyt bez ringu ma `titleStep` null, a następny liczy krok od ostatniego odczytu z ringiem', () => {
    row([1, 2, 3, 4, 5, 6, 7, 8, 9]);
    ringOn(cardOf(1));
    mark();
    state();

    ringOn(undefined);
    expect(state()).toMatchObject({ ringCount: 0, titleStep: null, titleWalk: 0 });
    ringOn(cardOf(2));

    expect(state()).toMatchObject({ ringCount: 1, titleStep: 1, titleWalk: 1 });
  });
});

describe('rząd kołowy 8 tytułów (DW-128, dowody 20261106-010158)', () => {
  /** Cykl kopii przed tytułami, tytuły i cykl klonów po nich, jak na żywo po pierwszym przesunięciu. */
  const circular = () => row([...Array.from({ length: 8 }, (_, index) => index + 1), ...Array.from({ length: 8 }, (_, index) => index + 1), ...Array.from({ length: 8 }, (_, index) => index + 1)]);

  it('8 × prawo, potem przestawienie o cykl: `right-settled` ma `titleStep` 0 i przechadzkę 8, choć element jest inny', () => {
    circular();
    const all = cards();
    ringOn(all[8]);
    mark();
    state();
    for (let i = 1; i <= 8; i++) {
      ringOn(all[8 + i]);
      expect(state().titleStep).toBe(1);
    }
    // Netflix przestawia tor o cykl: ten sam tytuł w elemencie o cykl wcześniej.
    ringOn(all[8]);
    vi.advanceTimersByTime(1200);

    const settled = state();
    expect(settled).toMatchObject({ titleStep: 0, titleWalk: 8, titleCount: 8, onMarkTitle: true, walkBroken: false });
    expect(settled.fromLast).toBe(-8);
  });

  it('trzymana strzałka: 24 ruchy co 130 ms z przestawieniami o cykl, bez odczytu po drodze, dają przechadzkę 24 (≥ 8)', () => {
    circular();
    const all = cards();
    ringOn(all[8]);
    mark();
    state();
    let at = 8;
    for (let i = 0; i < 24; i++) {
      at += 1;
      // Po końcu cyklu klonów tor wraca o cykl, a ring idzie za tytułem.
      if (at >= 24) at -= 8;
      ringOn(all[at]);
      vi.advanceTimersByTime(130);
    }

    const released = state();
    expect(released.titleWalk).toBe(24);
    expect(released.titleStep).toBe(24);
    vi.advanceTimersByTime(700);
    expect(state()).toMatchObject({ titleStep: 0, titleWalk: 24, walkBroken: false });
  });
});

describe('przechadzka przerwana i poza rzędem', () => {
  it('poprzedni `href` zniknął z rzędu: `walkBroken` i `titleStep` null, a następny krok znów się liczy', () => {
    row([1, 2, 3, 4, 5, 6, 7, 8]);
    ringOn(cardOf(1));
    mark();
    ringOn(cardOf(2));
    expect(state().titleStep).toBe(1);

    cardOf(2)!.remove();
    ringOn(cardOf(3));
    const broken = state();
    expect(broken).toMatchObject({ titleStep: null, walkBroken: true });

    ringOn(cardOf(4));
    expect(state()).toMatchObject({ titleStep: 1, walkBroken: true });
  });

  it('ring w innym rzędzie: `titleStep` null, przechadzka stoi', () => {
    row([1, 2, 3]);
    const other = row([7, 8, 9]);
    other.setAttribute('data-uia', 'carousel-row-section-1');
    ringOn(cardOf(1));
    mark();

    ringOn(other.querySelector<HTMLElement>(CARD)!);
    vi.advanceTimersByTime(200);

    expect(state()).toMatchObject({ titleStep: null, titleWalk: 0, onMarkTitle: false });
  });

  it('bez znacznika: pola tytułu są null albo false, a stan nie rzuca', () => {
    row([1, 2]);
    ringOn(cardOf(1));

    expect(state()).toMatchObject({ titleStep: null, titleWalk: null, walkBroken: null, onMarkTitle: false, inMarkedTitles: false, titleCount: 2 });
  });

  it('nowy znacznik zastępuje próbnik, a ten gaśnie sam po 30 s', () => {
    row([1, 2, 3, 4]);
    ringOn(cardOf(1));
    mark();
    const first = (console.info as unknown as Holder).msWalkTimer;
    mark();
    expect((console.info as unknown as Holder).msWalkTimer).not.toBe(first);

    vi.advanceTimersByTime(30_001);
    ringOn(cardOf(2));
    vi.advanceTimersByTime(200);
    // Bez próbnika krok liczy dopiero odczyt stanu.
    expect((console.info as unknown as Record<string, unknown>).msWalk).toBe(0);
    expect(state().titleStep).toBe(1);
  });

  it('na stronę nie wychodzi żaden `href`: w stanie są tylko liczby, wartości logiczne i `data-uia`', () => {
    row([1, 2, 3]);
    ringOn(cardOf(1));
    mark();
    ringOn(cardOf(2));

    expect(evaluate(stateExpression) as string).not.toContain('jbv=');
    expect(String(evaluate(markExpression))).toBe('true');
  });
});

// Ticket 8.23 (review): the page holds a `pointer-events: none` sheet while the cursor is hidden, so the probe turns such sheets off for its one hit test.
describe('ringOnTop under the hover hold of the idle cursor', () => {
  interface FakeSheet {
    disabled: boolean;
    cssRules: { cssText: string }[];
  }

  const sheet = (cssText: string, disabled = false): FakeSheet => ({ disabled, cssRules: [{ cssText }] });

  afterEach(() => {
    delete (document as unknown as { adoptedStyleSheets?: unknown }).adoptedStyleSheets;
  });

  it('turns the enabled pointer-events sheets off only for the hit test, restores them, and leaves other sheets alone', () => {
    row([1, 2, 3]);
    ringOn(cardOf(2));
    const hover = sheet(':not(:root) { pointer-events: none !important; }');
    const cursor = sheet('* { cursor: none !important; }');
    const off = sheet(':not(:root) { pointer-events: none !important; }', true);
    Object.defineProperty(document, 'adoptedStyleSheets', { value: [cursor, hover, off], configurable: true, writable: true });
    const seen: boolean[][] = [];
    document.elementFromPoint = () => {
      seen.push([hover.disabled, cursor.disabled, off.disabled]);
      return hover.disabled ? cardOf(2)! : document.documentElement;
    };

    const result = JSON.parse(evaluate(stateExpression) as string) as { ringOnTop: boolean };

    expect(result.ringOnTop).toBe(true);
    expect(seen).toEqual([[true, false, true]]);
    expect([hover.disabled, cursor.disabled, off.disabled]).toEqual([false, false, true]);
  });

  it('restores the sheets when the hit test throws', () => {
    row([1, 2]);
    ringOn(cardOf(1));
    const hover = sheet(':not(:root) { pointer-events: none !important; }');
    Object.defineProperty(document, 'adoptedStyleSheets', { value: [hover], configurable: true, writable: true });
    document.elementFromPoint = () => {
      throw new Error('hit test failed');
    };

    expect(() => evaluate(stateExpression)).toThrow('hit test failed');
    expect(hover.disabled).toBe(false);
  });
});

describe('a row with a title repeated outside the clone cycle (DW-152)', () => {
  /** Title 1 stands in two elements (0 and 3), and the row has no cycle: its period would be the length of the row. */
  const repeated = () => row([1, 2, 3, 1, 4, 5, 6, 7]);

  it('7 × right and 7 × left by elements: each step is ±1, the walk is 7 and 0, also across the jump from title 3 to the second element of title 1', () => {
    const section = repeated();
    ringOn(cards()[0]);
    expect(mark()).toBe(true);
    expect(state().titleStep).toBe(0);

    for (let i = 1; i <= 7; i++) {
      ringOn(cards()[i]);
      vi.advanceTimersByTime(300);
      // A redraw midway (title 5 stands once) changes no step.
      if (i === 5) redraw(section);
      const right = state();
      expect(right.titleStep).toBe(1);
      expect(right.titleWalk).toBe(i);
    }
    expect(state()).toMatchObject({ titleStep: 0, titleWalk: 7, walkBroken: false });

    for (let i = 6; i >= 0; i--) {
      ringOn(cards()[i]);
      vi.advanceTimersByTime(300);
      const left = state();
      expect(left.titleStep).toBe(-1);
      expect(left.titleWalk).toBe(i);
    }
    expect(state()).toMatchObject({ titleStep: 0, titleWalk: 0, walkBroken: false });
  });

  it('a ring jump from element 3 to element 0 (the same title) with no read between gives step -3, not 0', () => {
    repeated();
    ringOn(cards()[3]);
    mark();
    state();

    ringOn(cards()[0]);
    vi.advanceTimersByTime(300);

    expect(state()).toMatchObject({ titleStep: -3, titleWalk: -3, walkBroken: false });
  });

  it('a redraw with the ring on the second element of the repeated title keeps its place: the next move is +1, not +4', () => {
    const section = repeated();
    ringOn(cards()[3]);
    mark();
    state();

    // New elements with the same `href`; the product puts the ring back on the element at the same place.
    const scroller = section.querySelector('[data-uia="carousel-scroller"]')!;
    scroller.replaceChildren(...[...scroller.children].map((element) => card(titleOf(element))));
    ringOn(cards()[3]);
    vi.advanceTimersByTime(300);
    expect(state()).toMatchObject({ titleStep: 0, titleWalk: 0, walkBroken: false });

    ringOn(cards()[4]);
    vi.advanceTimersByTime(300);
    expect(state()).toMatchObject({ titleStep: 1, titleWalk: 1, walkBroken: false });
  });

  it('a row with a cycle and a row with no repeats count as before: 6 titles in two cycles, a move by one cycle gives 0', () => {
    row([1, 2, 3, 4, 5, 6, 1, 2, 3, 4, 5, 6]);
    ringOn(cards()[0]);
    mark();
    state();
    ringOn(cards()[6]);
    vi.advanceTimersByTime(300);

    expect(state()).toMatchObject({ titleStep: 0, titleWalk: 0, walkBroken: false });
  });
});
