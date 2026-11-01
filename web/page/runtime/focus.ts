// Silnik fokusu PageRuntime (AD-6): jeden element z podświetleniem według tokenu `focus-ring-injected`.
// Zna tylko rzędy i elementy od drivera, a selektorów nie zna. Podświetlenie to inline `box-shadow`, bez nowego węzła,
// bez `transform` i bez `el.focus()`, więc układ strony się nie zmienia. Zejście z elementu przywraca styl inline.
// Driver buduje rzędy przy każdej akcji, więc silnik trzyma z DOM tylko element z ringiem, kotwice rzędów i okna przewijania.
// Przy otwartej OSK silnik jest zawieszony (`suspend`): strona nie rysuje własnego fokusu, skąd by nie przyszła prośba (AD-7, AD-9).

/** `focus-ring-injected.css` z DESIGN.md: `{colors.focus}` i `{colors.focus-halo}`; zgodność pilnuje focus.test.ts. */
export const FOCUS_RING = '0 0 0 5px #FFFFFF, 0 0 0 8px #0F1012';

/** `{rounded.injected-fallback}` z DESIGN.md: promień, gdy element nie ma własnego. */
export const FOCUS_RADIUS_FALLBACK = '4px';

/** Tyle po kliku przycisku karuzeli liczy się okno docelowe; pomiar: animacja stabilna od ~810 ms. */
export const PAGE_MS = 1000;

export type FocusMove = 'up' | 'down' | 'left' | 'right';

export interface FocusRow {
  /** Tożsamość rzędu między akcjami. */
  key: Element;
  /** Kolejność dokumentu, także poza ekranem. */
  items: readonly HTMLElement[];
  /** Klik przewijania; `false`, gdy nie ma dokąd. */
  page?(delta: -1 | 1): boolean;
}

export interface FocusEngine {
  /** Element z podświetleniem; `null`, gdy go nie ma albo element wypadł z DOM. */
  current(): HTMLElement | null;
  /** Przenosi podświetlenie; `null` je zdejmuje. Przewija tylko przy zmianie elementu. Kotwicy nie rusza. */
  set(element: HTMLElement | null): void;
  /** Ruch po rzędach. Bez ringu na liście albo z ringiem poza ekranem tylko stawia ring, bez przesunięcia. */
  move(rows: readonly FocusRow[], key: FocusMove): void;
  /** Element w DOM i w całości w poziomie na ekranie; pionu nie sprawdzamy, bo `set` przewija wiersz do środka. */
  isInView(element: Element): boolean;
}

/** Część `window`, której używa silnik; czytana dopiero przy akcji, bo skrypt startowy biegnie przed `documentElement`. */
export interface FocusWindow {
  getComputedStyle(element: Element): CSSStyleDeclaration;
  readonly innerWidth: number;
  readonly performance: { now(): number };
}

export interface InlineValue {
  name: string;
  value: string;
  priority: string;
}

/** Wartość i priorytet stylu inline przed podmianą. */
export function saveInline(element: HTMLElement, name: string): InlineValue {
  return { name, value: element.style.getPropertyValue(name), priority: element.style.getPropertyPriority(name) };
}

export function restoreInline(element: HTMLElement, saved: readonly InlineValue[]): void {
  for (const { name, value, priority } of saved) {
    if (value === '') element.style.removeProperty(name);
    else element.style.setProperty(name, value, priority);
  }
}

function middleOf(element: Element): number {
  const { left, right } = element.getBoundingClientRect();
  return (left + right) / 2;
}

export function createFocusEngine(win: FocusWindow): FocusEngine & { suspend(on: boolean): void } {
  let active: { element: HTMLElement; saved: InlineValue[] } | null = null;
  let suspended = false;
  // Ostatnie `x` w każdym rzędzie, najnowszy wpis na końcu: rzędy modalu nie mogą zgubić pozycji na stronie.
  const anchors = new Map<Element, number>();
  const pages = new WeakMap<Element, { until: number; targets: readonly HTMLElement[]; slots: readonly number[] }>();

  const release = (): void => {
    if (active === null) return;
    const { element, saved } = active;
    active = null;
    restoreInline(element, saved);
  };

  const current = (): HTMLElement | null => (active !== null && active.element.isConnected ? active.element : null);

  const set = (element: HTMLElement | null): void => {
    if (suspended) return;
    if (element !== null && active?.element === element) return;
    release();
    if (element === null) return;

    const saved = [saveInline(element, 'box-shadow')];
    const radius = win.getComputedStyle(element).borderRadius;
    element.style.setProperty('box-shadow', FOCUS_RING, 'important');
    // Zapis tylko przy fallbacku: usunięcie skrótu `border-radius` przy zejściu skasowałoby inline `border-top-left-radius`.
    // Wszystkie rogi, bo `parseFloat` czyta tylko pierwszy, a element może mieć `0px 12px 12px 0px`.
    if (radius === '' || radius.split(/[\s/]+/).every((corner) => parseFloat(corner) === 0)) {
      saved.push(saveInline(element, 'border-radius'));
      element.style.setProperty('border-radius', FOCUS_RADIUS_FALLBACK);
    }
    active = { element, saved };
    // Nie rusza karuzeli, bo ta jest na `transform` (pomiar); przewija wiersz i modal w oknie.
    element.scrollIntoView({ block: 'center', inline: 'nearest' });
  };

  const isInView = (element: Element): boolean => {
    if (!element.isConnected) return false;
    const { left, right, width } = element.getBoundingClientRect();
    return width > 0 && left >= 0 && right <= win.innerWidth;
  };

  /** Trwające przewijanie; z odłączonym elementem albo po terminie wypada i liczy się geometria. */
  const livePage = (key: Element) => {
    const page = pages.get(key);
    if (page === undefined) return null;
    if (win.performance.now() < page.until && page.targets.every((item) => item.isConnected)) return page;
    pages.delete(key);
    return null;
  };

  const inView = (row: FocusRow): readonly HTMLElement[] => livePage(row.key)?.targets ?? row.items.filter(isInView);

  /** Środek w poziomie; karta w oknie docelowym jest w ruchu, więc liczy się miejsce, na którym stanie. */
  const restX = (key: Element, element: HTMLElement): number => {
    const page = livePage(key);
    const slot = page === null ? -1 : page.targets.indexOf(element);
    return slot < 0 ? middleOf(element) : page!.slots[slot]!;
  };

  const nearestTo = (key: Element, items: readonly HTMLElement[], x: number): HTMLElement =>
    items.reduce((best, item) => (Math.abs(restX(key, item) - x) < Math.abs(restX(key, best) - x) ? item : best));

  const place = (element: HTMLElement, key: Element): void => {
    const x = restX(key, element);
    for (const known of anchors.keys()) if (!known.isConnected) anchors.delete(known);
    anchors.delete(key);
    anchors.set(key, x);
    set(element);
  };

  /**
   * Stawia ring bez przesunięcia. Karta jeszcze w DOM, ale poza ekranem (np. karuzela przesunięta myszą): pierwsza widoczna
   * w jej rzędzie, bo stary `x` nic już nie znaczy. Karta wypadła z DOM: najbliżej starego `x` w jej rzędzie.
   */
  const enter = (rows: readonly FocusRow[], home: FocusRow | undefined): void => {
    const homeItems = home === undefined ? [] : inView(home);
    if (home !== undefined && homeItems[0] !== undefined) {
      place(homeItems[0], home.key);
      return;
    }

    // Najnowsza kotwica wśród tych rzędów, a nie po prostu najnowsza: po zamknięciu modalu liczy się pozycja na stronie.
    const newest = home === undefined ? [...anchors.keys()].reverse().find((key) => rows.some((row) => row.key === key)) : undefined;
    const anchored = rows.find((row) => row.key === newest);
    const anchoredItems = anchored === undefined ? [] : inView(anchored);
    if (anchored !== undefined && anchoredItems.length > 0) {
      place(nearestTo(anchored.key, anchoredItems, anchors.get(anchored.key)!), anchored.key);
      return;
    }

    for (const row of rows) {
      const first = inView(row)[0];
      if (first !== undefined) {
        place(first, row.key);
        return;
      }
    }
    set(null);
  };

  const sideways = (row: FocusRow, focused: HTMLElement, delta: -1 | 1): void => {
    const index = row.items.indexOf(focused);
    const next = row.items[index + delta];
    if (next === undefined) return;

    const visible = inView(row);
    if (visible.includes(next)) {
      place(next, row.key);
      return;
    }
    if (livePage(row.key) !== null) return;

    // Przed kliknięciem, bo potem karty są w ruchu. W prawo okno zaczyna się na pierwszym miejscu, w lewo kończy na ostatnim.
    const rest = visible.map(middleOf);
    if (row.page?.(delta) !== true) return;

    const targets = delta > 0 ? row.items.slice(index + 1, index + 1 + visible.length) : row.items.slice(Math.max(0, index - visible.length), index);
    const slots = delta > 0 ? rest.slice(0, targets.length) : rest.slice(rest.length - targets.length);
    pages.set(row.key, { until: win.performance.now() + PAGE_MS, targets, slots });
    place(next, row.key);
  };

  const vertically = (rows: readonly FocusRow[], from: number, focused: HTMLElement, delta: -1 | 1): void => {
    const x = restX(rows[from]!.key, focused);
    for (let index = from + delta; index >= 0 && index < rows.length; index += delta) {
      const row = rows[index]!;
      const items = inView(row);
      if (items.length > 0) {
        place(nearestTo(row.key, items, x), row.key);
        return;
      }
    }
  };

  const move = (rows: readonly FocusRow[], key: FocusMove): void => {
    // Przed kotwicami: ruch, którego nie widać, nie może zmienić tego, dokąd ring wróci.
    if (suspended) return;
    const focused = current();
    const index = focused === null ? -1 : rows.findIndex((row) => row.items.includes(focused));
    const row = rows[index];
    if (focused === null || row === undefined || !inView(row).includes(focused)) {
      enter(rows, row);
      return;
    }

    if (key === 'left') sideways(row, focused, -1);
    else if (key === 'right') sideways(row, focused, 1);
    else vertically(rows, index, focused, key === 'up' ? -1 : 1);
  };

  const suspend = (on: boolean): void => {
    if (on) release();
    suspended = on;
  };

  return { current, set, move, isInView, suspend };
}
