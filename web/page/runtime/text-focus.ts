// Fokus pola tekstowego i OSK w PageRuntime (AD-6, AD-7, AD-9). Listener capture na `window`, więc strona go nie zatrzyma, a skrypt startowy biegnie przed nią.
// Host dostaje sam fakt `active`: wartości pola tu nie czytamy. Stan pochodzi z samych zdarzeń, bo DOM nie istnieje przy starcie.
// Usługa z driverem wstrzymuje fakt do pierwszego `screen`: pierwszy `onScreen` może zdjąć autofokus usługi, a `true` przed tym `blur` otworzyłoby klawiaturę na ułamek sekundy.
// Przy otwartej OSK pole ma styl `input-active` z DESIGN.md, też inline i bez zmiany układu, a fokus DOM zostaje w polu. Runtime nie zna selektorów, więc pole to każdy `activeElement` z tej listy.
// A field in an open shadow root counts too (ticket 2.13): the field is the element inside the root, not the element with the root. A closed root and an `iframe` stay out.
// Only the listeners on `window` go before the ones of the page. A shadow root gets its listeners when a focus first passes through it, so the page can stop an event
// inside that root, and a root attached to an element that already has the focus is not heard until the next `focusin` that `window` sees (DW-NEW-2.13-2).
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

/** The element where the event started. For an element in an open shadow root, `target` on `window` is only the element with the root. */
function targetOf(event: FocusEvent): unknown {
  // The fallback is for an event object with no `composedPath`, as the fake ones of runtime.test.ts.
  return event.composedPath?.()[0] ?? event.target;
}

/** `activeElement` down through open shadow roots. A closed root has `shadowRoot === null`, so the walk stops at the element with the root. */
function activeElementOf(document: Document): Element | null {
  let element = document.activeElement;
  while (element?.shadowRoot?.activeElement) element = element.shadowRoot.activeElement;
  return element;
}

/** `true` when `node` is in the shadow tree of `host`, at any depth. */
function isInShadowTreeOf(node: unknown, host: unknown): boolean {
  // 11 is a document fragment: here a shadow root. The check of the type also stops the walk at a document whose `host` a page element shadows.
  for (let root = (node as Partial<Node> | null)?.getRootNode?.(); root?.nodeType === 11; root = (root as ShadowRoot).host.getRootNode()) {
    if ((root as ShadowRoot).host === host) return true;
  }
  return false;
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

/**
 * @param hold `true`: nic nie idzie do `ready()`.
 * @param eachField `true`: each field that gets the focus is a fact of its own. A website tile needs it: the user can close the keyboard over one field
 *   and then click the next one, and no message of the host tells the script that the keyboard is closed (AD-31). The same element again is no new
 *   field: the window gives the focus back to it when the user returns from Home.
 */
export function watchTextFocus(win: TextFocusWindow, send: (active: boolean) => void, hold: boolean, eachField = false): TextFocusWatch {
  let focused = false;
  let sent = false;
  let open = !hold;
  let oskOpen = false;
  let styled: { element: HTMLElement; saved: InlineValue[] } | null = null;
  // Some field got `input-active` since the keyboard opened. A field that lost its focus later still counts (AD-8: "jakieś pole dostało `input-active`").
  let fieldInEpisode = false;
  // The target of the latest `focusin`, for `eachField`.
  let last: unknown = null;
  // A `focusout` could not tell where the focus goes, so the next `focusin` decides, or a timer when no `focusin` comes.
  let undecided = false;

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
    const target = activeElementOf(win.document);
    if (!isTextInput(target)) return;
    fieldInEpisode = true;
    if (styled?.element === target) return;
    unstyle();
    styled = { element: target, saved: INPUT_ACTIVE_STYLE.map(([name]) => saveInline(target, name)) };
    for (const [name, value] of INPUT_ACTIVE_STYLE) target.style.setProperty(name, value, 'important');
  };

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
    if (focused && !isTextInput(activeElementOf(win.document))) lose();
  };

  // A focus change inside one shadow root never reaches `window`, so each root that a `focusin` passes through gets the same two listeners.
  // `addEventListener` adds one function once, so no list of roots is needed.
  const listen = (root: Partial<ShadowRoot> | null | undefined): void => {
    root?.addEventListener?.('focusin', onFocusIn, true);
    root?.addEventListener?.('focusout', onFocusOut, true);
  };

  // One event can reach the listeners of `window` and of some roots. Only the first of them handles it: a page can move the focus between them
  // (a focus trap), and then a later one would act on an old target.
  const handled = new WeakSet<object>();
  const isHandled = (event: object): boolean => {
    if (handled.has(event)) return true;
    handled.add(event);
    return false;
  };

  // A listener of the page in a shadow root goes before ours when it was there first, and it can move the focus. The events of that move are then already
  // handled, and this one is old. On `window` no listener of the page goes first, so a plain element does not need the check.
  const isInShadowRoot = (target: unknown): boolean => (target as Partial<Node> | null)?.getRootNode?.().nodeType === 11;

  const onFocusIn = (event: object): void => {
    if (isHandled(event)) return;
    const target = targetOf(event as FocusEvent);
    // 11 is a document fragment, and in the path of a focus event only a shadow root is one.
    for (const node of ((event as FocusEvent).composedPath?.() ?? []) as Array<Partial<ShadowRoot>>) if (node.nodeType === 11) listen(node);
    // An element with a shadow root can get the focus itself. Its root is not in the path, and `window` hears no move from the element into it.
    listen((target as Partial<Element> | null)?.shadowRoot);
    if (isInShadowRoot(target) && activeElementOf(win.document) !== target) return;
    // The focus goes from an editable element into its own root: that `focusout` reaches no listener.
    const fromHost = isInShadowTreeOf(target, last);
    if (eachField && target !== last && isTextInput(activeElementOf(win.document))) sent = false;
    last = target;
    const decide = undecided;
    undecided = false;
    if (!isTextInput(target)) {
      if (decide || fromHost) reconcile();
      return;
    }
    focused = true;
    flush();
    if (oskOpen) style();
  };

  const onFocusOut = (event: object): void => {
    if (isHandled(event)) return;
    const target = targetOf(event as FocusEvent);
    const { relatedTarget } = event as FocusEvent;
    if (!isTextInput(target)) return;
    // The focus goes to an element with an open shadow root, so perhaps to an element inside it: `relatedTarget` names only the element with the root.
    // When the field is inside that root, the focus goes to the element itself, and no `focusin` follows.
    const intoRoot = Boolean((relatedTarget as Partial<Element> | null | undefined)?.shadowRoot) && !isInShadowTreeOf(target, relatedTarget);
    // Pole na pole to jeden fokus: `focusin` nowego pola zaraz przyjdzie, a `false` otwierałoby i zamykało klawiaturę.
    // An editable element with a root is a field too, but the focus can go to a button inside it.
    if (!intoRoot && isTextInput(relatedTarget)) return;
    // Losing the window activation (Home, Alt+Tab) fires `focusout` too, but the field stays `document.activeElement`: that is not a lost field
    // (AD-7, "Utrata aktywacji okna nie jest faktem"). `blur()` clears `activeElement`, so it goes on while the window is active; without activation
    // Chromium fires nothing, which `reconcile` covers.
    const active = activeElementOf(win.document);
    if (active === target) return;
    // The page already moved the focus from a field of a shadow root to another field. A plain field keeps its `false` here (DW-NEW-2.13-3).
    if (isInShadowRoot(target) && isTextInput(active)) return;
    // The next `focusin` knows the real target. None comes when the page hides or removes that target in its own `blur`, so a timer ends the wait.
    // Do not use a microtask here: on a click of the user it runs before that `focusin` and sends a wrong `false`.
    if (intoRoot) {
      undecided = true;
      setTimeout(() => {
        if (!undecided) return;
        undecided = false;
        reconcile();
      }, 0);
      return;
    }
    lose();
  };

  win.addEventListener('focusin', onFocusIn, true);
  win.addEventListener('focusout', onFocusOut, true);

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
    isFieldActive: () => isTextInput(activeElementOf(win.document)),
  };
}
