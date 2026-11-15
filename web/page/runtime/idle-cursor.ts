// Kursor w bezruchu (AD-8, `pointer: blocked`): chowa go wyłącznie konstruowany arkusz, bez nowego węzła DOM.
// Mysz nie jest połykana: zdarzenia wskaźnika tylko się obserwuje, więc fizyczna mysz zawsze działa.
// An event the page dispatched itself (`isTrusted: false`, e.g. the Netflix driver waking the player controls) is not the mouse, so it shows no cursor.
//
// Ticket 8.23 (AD-8, "Kursor stoi tam, gdzie go zostawiono"): the product does not move the cursor, so a cursor left over a card would start its preview as
// soon as the page hears a hover. A second constructed sheet, `pointer-events: none` on everything but the root, stops the page from hearing it while the
// cursor is hidden and for the whole time the on-screen keyboard is open. The sheet is no node and no message; a real move, press or wheel wakes both sheets,
// and `mousemove`, `mousedown` and `wheel` still reach `window` (the target is the root), which is how the next wake is seen.

/** Tyle bezruchu i kursor znika. */
export const IDLE_CURSOR_MS = 3000;

const NO_CURSOR = '* { cursor: none !important; }';

/** Everything but the root: a hit test then lands on `html`, so no card, link or video gets the hover, and the trusted events still bubble to `window`. */
const NO_HOVER = ':not(:root) { pointer-events: none !important; }';

export interface IdleCursorWindow {
  readonly document: Pick<Document, 'adoptedStyleSheets'>;
  readonly CSSStyleSheet?: new () => CSSStyleSheet;
  addEventListener(type: string, listener: (event: object) => void, options?: boolean | AddEventListenerOptions): void;
}

/** What the runtime tells the idle cursor: the on-screen keyboard opened or closed (`osk` of the host and the lost `osk{false}` of `action`, `back` and `pagehide`). */
export interface IdleCursor {
  osk(active: boolean): void;
}

/** The handle of a service without the idle cursor (`pointer: allowed`) and of a window without the API: every call is safe and does nothing. */
export const NO_IDLE_CURSOR: IdleCursor = { osk() {} };

export function hideIdleCursor(win: IdleCursorWindow): IdleCursor {
  // Brak API nie może zatrzymać runtime: `action` działa dalej, a kursor zostaje widoczny.
  try {
    const cursorSheet = new win.CSSStyleSheet!();
    cursorSheet.replaceSync(NO_CURSOR);
    const hoverSheet = new win.CSSStyleSheet!();
    hoverSheet.replaceSync(NO_HOVER);

    let hidden = false;
    let oskActive = false;

    // The cursor sheet follows `hidden`; the hover sheet holds while the cursor is hidden and during the whole `osk`.
    // Strona może nadpisać `adoptedStyleSheets`, więc każda zmiana sprawdza, czy włączone arkusze wciąż tam są.
    const apply = (): void => {
      cursorSheet.disabled = !hidden;
      hoverSheet.disabled = !(hidden || oskActive);
      const { document } = win;
      const missing = [cursorSheet, hoverSheet].filter((sheet) => !sheet.disabled && !document.adoptedStyleSheets.includes(sheet));
      if (missing.length > 0) document.adoptedStyleSheets = [...document.adoptedStyleSheets, ...missing];
    };

    const hide = (): void => {
      hidden = true;
      apply();
    };

    const untrusted = (event: object): boolean => (event as Partial<Event>).isTrusted === false;

    let timer: ReturnType<typeof setTimeout> | null = null;
    const wake = (event: object): void => {
      if (untrusted(event)) return;
      hidden = false;
      apply();
      if (timer !== null) clearTimeout(timer);
      timer = setTimeout(hide, IDLE_CURSOR_MS);
    };

    // Chromium wysyła `mousemove` bez ruchu po zmianie układu i po starcie, więc liczy się tylko inna pozycja na ekranie.
    let last: { x: number; y: number } | null = null;
    const moved = (event: object): void => {
      // Before the reference point: a synthetic event's coordinates are not where the cursor is.
      if (untrusted(event)) return;
      const { screenX: x, screenY: y } = event as MouseEvent;
      const known = last;
      last = { x, y };
      if (known !== null && (known.x !== x || known.y !== y)) wake(event);
    };

    hide();
    const observe = { capture: true, passive: true };
    win.addEventListener('mousemove', moved, observe);
    win.addEventListener('mousedown', wake, observe);
    win.addEventListener('wheel', wake, observe);

    return {
      osk(active) {
        if (active === oskActive) return;
        oskActive = active;
        if (active) {
          apply();
          return;
        }
        // The keyboard closed: the cursor is where the user left it, over whatever is there, so it is hidden again with the hover held, the idle clock stops
        // and the reference point is forgotten; the first trusted move only sets the new one and the second wakes both sheets.
        if (timer !== null) clearTimeout(timer);
        timer = null;
        last = null;
        hide();
      },
    };
  } catch {
    // Zob. wyżej.
    return NO_IDLE_CURSOR;
  }
}
