// Silnik fokusu PageRuntime (AD-6): jeden element z podświetleniem według tokenu `focus-ring-injected`.
// Zna tylko rzędy i elementy od drivera, a selektorów nie zna. Podświetlenie to inline `box-shadow`, bez nowego węzła,
// bez `transform` i bez `el.focus()`, więc układ strony się nie zmienia. Zejście z elementu przywraca styl inline.
// Driver buduje rzędy przy każdej akcji, więc silnik trzyma z DOM tylko element z ringiem, kotwice rzędów i okna przewijania.
// Rząd z `travel` liczy się w geometrii spoczynku: karta jest tam, gdzie stanie po trwającej animacji, a nie tam, gdzie jest teraz.
// Przy otwartej OSK silnik jest zawieszony (`suspend`): strona nie rysuje własnego fokusu, skąd by nie przyszła prośba (AD-7, AD-9).
// Rząd z `identity` pozwala odzyskać ring, gdy strona przerysuje rząd nowymi elementami (`recover`, wpis 35): ring przechodzi na
// widoczny element o tej samej tożsamości, a klawisz bez ringu rusza od niego.

/** `focus-ring-injected.css` z DESIGN.md: `{colors.focus}` i `{colors.focus-halo}`; zgodność pilnuje focus.test.ts. */
export const FOCUS_RING = '0 0 0 5px #FFFFFF, 0 0 0 8px #0F1012';

/** `focus-ring-injected-inset.css` from DESIGN.md: the same bands drawn inward, for an item whose container clips the outer ring (EXPERIENCE W9). */
export const FOCUS_RING_INSET = 'inset 0 0 0 5px #FFFFFF, inset 0 0 0 8px #0F1012';

/** Ring variant: `outset` is `focus-ring-injected`, `inset` is `focus-ring-injected-inset`. */
export type FocusRing = 'outset' | 'inset';

const RING_CSS: Readonly<Record<FocusRing, string>> = { outset: FOCUS_RING, inset: FOCUS_RING_INSET };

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
  /**
   * Ile px w poziomie karty rzędu jeszcze przejadą do końca trwającej animacji przewijania; `0`, gdy wiadomo, że rząd stoi.
   * `null`, gdy nie wiadomo: taki rząd liczy się jak rząd bez `travel`. Czytane najwyżej raz na `move`.
   */
  travel?(): number | null;
  /**
   * Tożsamość elementu, która przeżywa przerysowanie rzędu nowymi elementami (np. `href` karty), albo `null`, gdy jej nie ma.
   * Bez tej metody ring z tego rzędu nie wraca po wypadnięciu elementu z DOM.
   */
  identity?(item: HTMLElement): string | null;
}

export interface FocusEngine {
  /** Element z podświetleniem; `null`, gdy go nie ma albo element wypadł z DOM. */
  current(): HTMLElement | null;
  /**
   * Przenosi podświetlenie; `null` je zdejmuje. Przewija tylko przy zmianie elementu. Kotwicy nie rusza. Z `rows` element z rzędu
   * z `identity` jest zapamiętany jak po `move`, więc `recover` odzyska go po przerysowaniu; bez `rows` nie wraca.
   * `ring` picks the variant (default `outset`); the same element with another variant is repainted in place, without a scroll.
   */
  set(element: HTMLElement | null, rows?: readonly FocusRow[], ring?: FocusRing): void;
  /**
   * Ruch po rzędach. Bez ringu na liście albo z ringiem poza ekranem tylko stawia ring, bez przesunięcia. Wyjątek: ring wypadł
   * z DOM, a `recover` znajduje element tej samej tożsamości; wtedy ruch idzie od niego.
   */
  move(rows: readonly FocusRow[], key: FocusMove): void;
  /** Element w DOM i w całości w poziomie na ekranie; pionu nie sprawdzamy, bo `set` przewija wiersz do środka. */
  isInView(element: Element): boolean;
  /**
   * Element z ringiem wypadł z DOM (nie zdjęty przez `set`), a strona narysowała jego tożsamość (`FocusRow.identity`) w nowym
   * elemencie: ring przechodzi na jedyny taki element na ekranie (w geometrii spoczynku) w rzędzie o tym samym indeksie co dawniej,
   * liczonym wśród rzędów z `identity`; w innym rzędzie nie szuka. `true`, gdy ring przeszedł; bez takiego elementu nic się nie zmienia.
   */
  recover(rows: readonly FocusRow[]): boolean;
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

/**
 * @param onRecovered Called after every successful `recover`, also the one inside `move` (AD-7 `ringRecovered`); the runtime decides whether a fact goes out.
 */
export function createFocusEngine(win: FocusWindow, onRecovered: () => void = () => {}): FocusEngine & { suspend(on: boolean, restore?: boolean): void } {
  let active: { element: HTMLElement; saved: InlineValue[]; ring: FocusRing } | null = null;
  let suspended = false;
  // The ring that `suspend(true)` took off: the same element and variant, for `suspend(false, true)` (keyboard closed with no field, ticket 13.13).
  let parked: { element: HTMLElement; ring: FocusRing } | null = null;
  // Ostatnie `x` w każdym rzędzie, najnowszy wpis na końcu: rzędy modalu nie mogą zgubić pozycji na stronie.
  const anchors = new Map<Element, number>();
  // Okno przewidziane przy kliku. `ref` to karta, na którą poszedł ring, a `refRest` jej środek spoczynkowy przed klikiem: w rzędzie
  // z `travel` okno wypada, gdy ten środek się zmienił, bo animacja jest już widoczna albo skończona i liczy się geometria spoczynku.
  const pages = new WeakMap<Element, { until: number; targets: readonly HTMLElement[]; slots: readonly number[]; ref: HTMLElement; refRest: number }>();
  // `travel` z bieżącego `move`: w jednej akcji rząd ma jedną geometrię spoczynku.
  const travels = new Map<Element, number | null>();
  // Tożsamość elementu, na który ring poszedł przez `place` albo `set` z `rows`, i indeks jego rzędu wśród rzędów z `identity`.
  // Ważna tylko, dopóki ring stoi na tym elemencie: `set` na inny element albo `null` ją kasuje, więc zdjęty ring nie wraca.
  let placed: { element: HTMLElement; identity: string; row: number } | null = null;

  const release = (): void => {
    if (active === null) return;
    const { element, saved } = active;
    active = null;
    restoreInline(element, saved);
  };

  const current = (): HTMLElement | null => (active !== null && active.element.isConnected ? active.element : null);

  /** Draws the ring on `element` and records it as the active one; no scroll and no recover memory. */
  const paint = (element: HTMLElement, ring: FocusRing): void => {
    const saved = [saveInline(element, 'box-shadow')];
    const radius = win.getComputedStyle(element).borderRadius;
    element.style.setProperty('box-shadow', RING_CSS[ring], 'important');
    // Zapis tylko przy fallbacku: usunięcie skrótu `border-radius` przy zejściu skasowałoby inline `border-top-left-radius`.
    // Wszystkie rogi, bo `parseFloat` czyta tylko pierwszy, a element może mieć `0px 12px 12px 0px`.
    if (radius === '' || radius.split(/[\s/]+/).every((corner) => parseFloat(corner) === 0)) {
      saved.push(saveInline(element, 'border-radius'));
      element.style.setProperty('border-radius', FOCUS_RADIUS_FALLBACK);
    }
    active = { element, saved, ring };
  };

  const set = (element: HTMLElement | null, rows?: readonly FocusRow[], ring: FocusRing = 'outset'): void => {
    if (suspended) {
      // D3 (ticket 13.13): a driver that takes the ring away or moves it while the keyboard is open cancels the ring that waits for the close.
      if (parked !== null && element !== parked.element) parked = null;
      return;
    }
    if (element !== null && active?.element === element) {
      if (active.ring === ring) return;
      // Another variant on the same element: only the shadow changes, so the saved inline values and the anchors stay.
      element.style.setProperty('box-shadow', RING_CSS[ring], 'important');
      active.ring = ring;
      return;
    }
    release();
    placed = null;
    if (element === null) return;

    paint(element, ring);
    // Nie rusza karuzeli, bo ta jest na `transform` (pomiar); przewija wiersz i modal w oknie.
    element.scrollIntoView({ block: 'center', inline: 'nearest' });
    const row = rows?.find((candidate) => candidate.items.includes(element));
    if (rows !== undefined && row !== undefined) remember(element, row, rows);
  };

  const isInView = (element: Element): boolean => {
    if (!element.isConnected) return false;
    const { left, right, width } = element.getBoundingClientRect();
    return width > 0 && left >= 0 && right <= win.innerWidth;
  };

  /** Reszta drogi trwającej animacji rzędu; `null` bez `travel`, gdy nie wiadomo albo z wartością, której nie da się użyć. */
  const travelOf = (row: FocusRow): number | null => {
    if (row.travel === undefined) return null;
    if (!travels.has(row.key)) {
      const value = row.travel();
      travels.set(row.key, typeof value === 'number' && Number.isFinite(value) ? value : null);
    }
    return travels.get(row.key)!;
  };

  /** Środek w poziomie tam, gdzie karta stanie po animacji rzędu. */
  const restMiddle = (row: FocusRow, element: Element): number => middleOf(element) + (travelOf(row) ?? 0);

  /** `isInView` w geometrii spoczynku; bez `travel` to samo co `isInView`. */
  const onScreenAtRest = (row: FocusRow, element: Element): boolean => {
    if (!element.isConnected) return false;
    const shift = travelOf(row) ?? 0;
    const { left, right, width } = element.getBoundingClientRect();
    return width > 0 && left + shift >= 0 && right + shift <= win.innerWidth;
  };

  /**
   * Trwające przewijanie; z odłączonym elementem albo po terminie wypada i liczy się geometria. Przy znanym `travel` wypada też,
   * gdy środek spoczynkowy karty z kliku przesunął się o więcej niż 1 px: przewidziane okno trzyma tylko do chwili, w której animację
   * widać. Nieznany `travel` (`null`) zostawia okno jak w rzędzie bez `travel`.
   */
  const livePage = (row: FocusRow) => {
    const page = pages.get(row.key);
    if (page === undefined) return null;
    const timely = win.performance.now() < page.until && page.targets.every((item) => item.isConnected);
    if (timely && (travelOf(row) === null || Math.abs(restMiddle(row, page.ref) - page.refRest) <= 1)) return page;
    pages.delete(row.key);
    return null;
  };

  const inView = (row: FocusRow): readonly HTMLElement[] => livePage(row)?.targets ?? row.items.filter((item) => onScreenAtRest(row, item));

  /** Środek w poziomie; karta w oknie docelowym albo w rzędzie w ruchu jest w drodze, więc liczy się miejsce, na którym stanie. */
  const restX = (row: FocusRow, element: HTMLElement): number => {
    const page = livePage(row);
    const slot = page === null ? -1 : page.targets.indexOf(element);
    return slot < 0 ? restMiddle(row, element) : page!.slots[slot]!;
  };

  const nearestTo = (row: FocusRow, items: readonly HTMLElement[], x: number): HTMLElement =>
    items.reduce((best, item) => (Math.abs(restX(row, item) - x) < Math.abs(restX(row, best) - x) ? item : best));

  /** Indeks rzędu wśród rzędów z `identity`; `-1` dla rzędu bez niej. Kolejność rzędów zależy od drivera, a ta liczba nie. */
  const identityIndex = (rows: readonly FocusRow[], row: FocusRow): number => rows.filter((candidate) => candidate.identity !== undefined).indexOf(row);

  /** Zapamiętuje ring na `element` do `recover`; rząd bez `identity` albo element bez tożsamości nic nie zapisuje. */
  const remember = (element: HTMLElement, row: FocusRow, rows: readonly FocusRow[]): void => {
    const identity = row.identity?.(element) ?? null;
    if (active?.element === element && identity !== null) placed = { element, identity, row: identityIndex(rows, row) };
  };

  const place = (element: HTMLElement, row: FocusRow, rows: readonly FocusRow[]): void => {
    const x = restX(row, element);
    for (const known of anchors.keys()) if (!known.isConnected) anchors.delete(known);
    anchors.delete(row.key);
    anchors.set(row.key, x);
    set(element);
    remember(element, row, rows);
  };

  /** `recover` bez czyszczenia `travels`: wołane w `move` albo przez publiczne `recover`, które czyści samo. */
  const recoverOnce = (rows: readonly FocusRow[]): boolean => {
    const lost = placed;
    if (active === null || active.element.isConnected || lost === null || lost.element !== active.element) return false;
    // Tylko rząd o zapamiętanym indeksie: ten sam tytuł w innym rzędzie (Top 10 i „Kontynuuj”) to nie ten ring. Geometria
    // spoczynku jak w `moveOnce`, bo karta odzyskana w rzędzie w ruchu musi przejść jego `inView`.
    const row = rows.filter((candidate) => candidate.identity !== undefined)[lost.row];
    if (row === undefined) return false;
    const found = row.items.filter((item) => onScreenAtRest(row, item) && row.identity!(item) === lost.identity);
    if (found.length !== 1) return false;
    place(found[0]!, row, rows);
    onRecovered();
    return true;
  };

  /**
   * Stawia ring bez przesunięcia. Karta jeszcze w DOM, ale poza ekranem (np. karuzela przesunięta myszą): pierwsza widoczna
   * w jej rzędzie, bo stary `x` nic już nie znaczy. Karta wypadła z DOM: najbliżej starego `x` w jej rzędzie.
   */
  const enter = (rows: readonly FocusRow[], home: FocusRow | undefined): void => {
    const homeItems = home === undefined ? [] : inView(home);
    if (home !== undefined && homeItems[0] !== undefined) {
      place(homeItems[0], home, rows);
      return;
    }

    // Najnowsza kotwica wśród tych rzędów, a nie po prostu najnowsza: po zamknięciu modalu liczy się pozycja na stronie.
    const newest = home === undefined ? [...anchors.keys()].reverse().find((key) => rows.some((row) => row.key === key)) : undefined;
    const anchored = rows.find((row) => row.key === newest);
    const anchoredItems = anchored === undefined ? [] : inView(anchored);
    if (anchored !== undefined && anchoredItems.length > 0) {
      place(nearestTo(anchored, anchoredItems, anchors.get(anchored.key)!), anchored, rows);
      return;
    }

    for (const row of rows) {
      const first = inView(row)[0];
      if (first !== undefined) {
        place(first, row, rows);
        return;
      }
    }
    set(null);
  };

  const sideways = (rows: readonly FocusRow[], row: FocusRow, focused: HTMLElement, delta: -1 | 1): void => {
    const index = row.items.indexOf(focused);
    const next = row.items[index + delta];
    if (next === undefined) return;

    const visible = inView(row);
    if (visible.includes(next)) {
      place(next, row, rows);
      return;
    }
    // Drugi klik tylko wtedy, gdy przewidzianego okna już nie ma. W rzędzie w ruchu okno znika, gdy `livePage` widzi, że środek
    // spoczynkowy `ref` się przesunął, a to zdarza się tylko przy znanym `travel`; klik w ruchu przestawia wtedy cel Netflixa
    // o kolejną stronę (pomiar z 2026-11-06).
    if (livePage(row) !== null) return;

    // Przed kliknięciem, bo potem karty są w ruchu. W prawo okno zaczyna się na pierwszym miejscu, w lewo kończy na ostatnim.
    // Miejsca to środki spoczynkowe, bo rząd może być jeszcze w drodze po poprzednim kliku.
    const rest = visible.map((item) => restMiddle(row, item));
    const refRest = restMiddle(row, next);
    if (row.page?.(delta) !== true) return;

    const targets = delta > 0 ? row.items.slice(index + 1, index + 1 + visible.length) : row.items.slice(Math.max(0, index - visible.length), index);
    const slots = delta > 0 ? rest.slice(0, targets.length) : rest.slice(rest.length - targets.length);
    pages.set(row.key, { until: win.performance.now() + PAGE_MS, targets, slots, ref: next, refRest });
    place(next, row, rows);
  };

  const vertically = (rows: readonly FocusRow[], from: number, focused: HTMLElement, delta: -1 | 1): void => {
    const x = restX(rows[from]!, focused);
    for (let index = from + delta; index >= 0 && index < rows.length; index += delta) {
      const row = rows[index]!;
      const items = inView(row);
      if (items.length > 0) {
        place(nearestTo(row, items, x), row, rows);
        return;
      }
    }
  };

  const moveOnce = (rows: readonly FocusRow[], key: FocusMove): void => {
    // Pierwsza gałąź bez ringu: element z ringiem wypadł z DOM przy przerysowaniu, więc klawisz rusza od elementu tej samej
    // tożsamości, a nie wchodzi od nowa (`enter` nie zna nowych `row.key` i wziąłby pierwszy rząd).
    let focused = current();
    if (focused === null && recoverOnce(rows)) focused = current();
    const index = focused === null ? -1 : rows.findIndex((row) => row.items.includes(focused!));
    const row = rows[index];
    if (focused === null || row === undefined || !inView(row).includes(focused)) {
      enter(rows, row);
      return;
    }

    if (key === 'left') sideways(rows, row, focused, -1);
    else if (key === 'right') sideways(rows, row, focused, 1);
    else vertically(rows, index, focused, key === 'up' ? -1 : 1);
  };

  const move = (rows: readonly FocusRow[], key: FocusMove): void => {
    // Przed kotwicami: ruch, którego nie widać, nie może zmienić tego, dokąd ring wróci.
    if (suspended) return;
    try {
      moveOnce(rows, key);
    } finally {
      travels.clear();
    }
  };

  const recover = (rows: readonly FocusRow[]): boolean => {
    if (suspended) return false;
    try {
      return recoverOnce(rows);
    } finally {
      travels.clear();
    }
  };

  const suspend = (on: boolean, restore = false): void => {
    if (on) {
      if (!suspended) parked = active === null ? null : { element: active.element, ring: active.ring };
      release();
      suspended = true;
      return;
    }
    suspended = false;
    const back = restore ? parked : null;
    parked = null;
    // No `scrollIntoView`: the keyboard did not move the page, so the ring comes back where it was (EXPERIENCE "Zamknięcie OSK bez pola").
    if (back !== null && back.element.isConnected && isInView(back.element)) paint(back.element, back.ring);
  };

  return { current, set, move, isInView, recover, suspend };
}
