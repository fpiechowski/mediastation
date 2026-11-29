// Fokus pola tekstowego i OSK w PageRuntime (AD-6, AD-7, AD-9). Listener capture na `window`, więc strona go nie zatrzyma, a skrypt startowy biegnie przed nią.
// Host dostaje sam fakt `active`: wartości pola tu nie czytamy. Stan pochodzi z samych zdarzeń, bo DOM nie istnieje przy starcie.
// Usługa z driverem wstrzymuje fakt do pierwszego `screen`: pierwszy `onScreen` może zdjąć autofokus usługi, a `true` przed tym `blur` otworzyłoby klawiaturę na ułamek sekundy.
// Przy otwartej OSK pole ma styl `input-active` z DESIGN.md, też inline i bez zmiany układu, a fokus DOM zostaje w polu. Runtime nie zna selektorów, więc pole to każdy `activeElement` z tej listy.
import { restoreInline, saveInline, type InlineValue } from './focus';

/** `{colors.text}` z `input-active`; zgodność z DESIGN.md pilnuje text-focus.test.ts. */
export const INPUT_ACTIVE_CARET = '#FFFFFF';

/** Linia 2 px `{colors.text-2}` z `input-active`. Cień wewnętrzny, a nie `border-bottom`, który zmienia układ strony. */
export const INPUT_ACTIVE_UNDERLINE = 'inset 0 -2px 0 #C4C7CC';

// Longhand, bo usunięcie skrótu `outline` przy przywracaniu skasowałoby inline `outline-color`.
const INPUT_ACTIVE_STYLE: ReadonlyArray<readonly [name: string, value: string]> = [
  ['caret-color', INPUT_ACTIVE_CARET],
  ['box-shadow', INPUT_ACTIVE_UNDERLINE],
  ['outline-style', 'none'],
];

// Bez `select` i typów bez wpisywania: inaczej niż w raw-keys.ts, gdzie `select` ma przepuszczać klawisze.
const TEXT_INPUT_TYPES = new Set(['text', 'search', 'email', 'url', 'tel', 'password', 'number']);

function isTextInput(target: unknown): target is HTMLElement {
  const element = target as Partial<HTMLInputElement> | null | undefined;
  if (element?.isContentEditable === true) return true;
  if (element?.readOnly === true) return false;
  return element?.localName === 'textarea' || (element?.localName === 'input' && TEXT_INPUT_TYPES.has(element.type ?? ''));
}

/** Część `window`, której używa obserwator; `document` czytany dopiero przy `osk` i przy wejściu pola, bo skrypt startowy biegnie przed `documentElement`. */
export interface TextFocusWindow {
  readonly document: Document;
  addEventListener(type: string, listener: (event: object) => void, options?: boolean | AddEventListenerOptions): void;
}

export interface TextFocusWatch {
  /** Pierwszy `screen` już jest: fakt może iść. */
  ready(): void;
  /** Bfcache: dokument wróci z tym samym fokusem, a host ma go dostać jeszcze raz. Bez wysyłki. */
  pageHidden(): void;
  /** Wysyła fakt, gdy host zna inny; po powrocie z bfcache. */
  flush(): void;
  /**
   * Opens or closes the keyboard; `true` only for a real change. Only a real change calls `changed` (on open before the style is applied, on close after the style
   * is removed); an exception goes on, and the style is already restored. `withField`: some field got `input-active` in this keyboard episode (ticket 13.13, AD-8).
   */
  osk(active: boolean, changed?: (withField: boolean) => void): boolean;
  isOskOpen(): boolean;
  /** `activeElement` is a text field, so the keyboard has somewhere to type. */
  isFieldActive(): boolean;
}

/** @param hold `true`: nic nie idzie do `ready()`. */
export function watchTextFocus(win: TextFocusWindow, send: (active: boolean) => void, hold: boolean): TextFocusWatch {
  let focused = false;
  let sent = false;
  let open = !hold;
  let oskOpen = false;
  let styled: { element: HTMLElement; saved: InlineValue[] } | null = null;
  // Some field got `input-active` since the keyboard opened. A field that lost its focus later still counts (AD-8: "jakieś pole dostało `input-active`").
  let fieldInEpisode = false;

  const flush = (): void => {
    if (!open || focused === sent) return;
    sent = focused;
    send(focused);
  };

  const unstyle = (): void => {
    if (styled === null) return;
    restoreInline(styled.element, styled.saved);
    styled = null;
  };

  const style = (): void => {
    const target = win.document.activeElement;
    if (!isTextInput(target)) return;
    fieldInEpisode = true;
    if (styled?.element === target) return;
    unstyle();
    styled = { element: target, saved: INPUT_ACTIVE_STYLE.map(([name]) => saveInline(target, name)) };
    for (const [name, value] of INPUT_ACTIVE_STYLE) target.style.setProperty(name, value, 'important');
  };

  win.addEventListener(
    'focusin',
    (event) => {
      if (!isTextInput((event as FocusEvent).target)) return;
      focused = true;
      flush();
      if (oskOpen) style();
    },
    true,
  );

  const lose = (): void => {
    focused = false;
    flush();
    // Następny `focusin` pola nadaje styl od nowa.
    if (oskOpen) unstyle();
  };

  // Chromium fires no `focusout` for a field blurred or removed while the window has no activation: its one `focusout` came when the window lost it, and
  // the field was still `activeElement` then. So the end of the field is noticed later, when `activeElement` is no field any more: after `osk{false}`
  // (the driver's `blur()`) and when the window gets its activation back. Only `false` comes from here, never `true` (AD-7).
  const reconcile = (): void => {
    if (focused && !isTextInput(win.document.activeElement)) lose();
  };

  win.addEventListener(
    'focusout',
    (event) => {
      const { target, relatedTarget } = event as FocusEvent;
      // Pole na pole to jeden fokus: `focusin` nowego pola zaraz przyjdzie, a `false` otwierałoby i zamykało klawiaturę.
      if (!isTextInput(target) || isTextInput(relatedTarget)) return;
      // Losing the window activation (Home, Alt+Tab) fires `focusout` too, but the field stays `document.activeElement`: that is not a lost field
      // (AD-7, "Utrata aktywacji okna nie jest faktem"). `blur()` clears `activeElement`, so it goes on while the window is active; without activation
      // Chromium fires nothing, which `reconcile` covers.
      if (win.document.activeElement === target) return;
      lose();
    },
    true,
  );

  // The window got its activation back: the `focus` of `window` itself, whose target is no node, unlike the `focus` of an element in the capture phase.
  win.addEventListener(
    'focus',
    (event) => {
      if ((event as { target?: { nodeType?: unknown } | null }).target?.nodeType === undefined) reconcile();
    },
    true,
  );

  return {
    ready() {
      open = true;
      flush();
    },
    pageHidden() {
      sent = false;
    },
    flush,
    osk(active, changed) {
      if (active === oskOpen) return false;
      oskOpen = active;
      if (active) {
        fieldInEpisode = false;
        changed?.(false);
        style();
        return true;
      }
      unstyle();
      try {
        changed?.(fieldInEpisode);
      } finally {
        // The driver's `onOskClosed` may have blurred the field in a window without activation, which gives no `focusout`.
        reconcile();
      }
      return true;
    },
    isOskOpen: () => oskOpen,
    isFieldActive: () => isTextInput(win.document.activeElement),
  };
}
