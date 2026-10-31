// Kursor w bezruchu (AD-8, `pointer: blocked`): chowa go wyłącznie konstruowany arkusz, bez nowego węzła DOM.
// Mysz nie jest połykana: zdarzenia wskaźnika tylko się obserwuje, więc fizyczna mysz zawsze działa.

/** Tyle bezruchu i kursor znika. */
export const IDLE_CURSOR_MS = 3000;

const NO_CURSOR = '* { cursor: none !important; }';

export interface IdleCursorWindow {
  readonly document: Pick<Document, 'adoptedStyleSheets'>;
  readonly CSSStyleSheet?: new () => CSSStyleSheet;
  addEventListener(type: string, listener: (event: object) => void, options?: boolean | AddEventListenerOptions): void;
}

export function hideIdleCursor(win: IdleCursorWindow): void {
  // Brak API nie może zatrzymać runtime: `action` działa dalej, a kursor zostaje widoczny.
  try {
    const sheet = new win.CSSStyleSheet!();
    sheet.replaceSync(NO_CURSOR);

    // Strona może nadpisać `adoptedStyleSheets`, więc każde ukrycie sprawdza, czy arkusz wciąż tam jest.
    const hide = (): void => {
      const { document } = win;
      if (!document.adoptedStyleSheets.includes(sheet)) document.adoptedStyleSheets = [...document.adoptedStyleSheets, sheet];
      sheet.disabled = false;
    };

    let timer: ReturnType<typeof setTimeout> | null = null;
    const wake = (): void => {
      sheet.disabled = true;
      if (timer !== null) clearTimeout(timer);
      timer = setTimeout(hide, IDLE_CURSOR_MS);
    };

    // Chromium wysyła `mousemove` bez ruchu po zmianie układu i po starcie, więc liczy się tylko inna pozycja na ekranie.
    let last: { x: number; y: number } | null = null;
    const moved = (event: object): void => {
      const { screenX: x, screenY: y } = event as MouseEvent;
      const known = last;
      last = { x, y };
      if (known !== null && (known.x !== x || known.y !== y)) wake();
    };

    hide();
    const observe = { capture: true, passive: true };
    win.addEventListener('mousemove', moved, observe);
    win.addEventListener('mousedown', wake, observe);
    win.addEventListener('wheel', wake, observe);
  } catch {
    // Zob. wyżej.
  }
}
