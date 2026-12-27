// Surowe klawisze nawigacji (AD-6): nawigację steruje wyłącznie `action`, a klawisz, który dojdzie do strony, przewija ją,
// przenosi jej fokus, otwiera link albo zamyka modal (pomiar). Skrypt startowy biegnie przed stroną, więc ten listener capture
// na `window` jest pierwszy. Klawisz z Ctrl, Alt albo Meta, klawisz spoza listy i klawisz nad polem tekstowym przechodzą.

export const SWALLOWED_KEYS: ReadonlySet<string> = new Set(['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', 'Enter', 'Escape', 'Tab', ' ', 'Backspace', 'PageUp', 'PageDown', 'Home', 'End']);

const TEXT_FIELDS = new Set(['input', 'textarea', 'select']);

export interface RawKeysWindow {
  addEventListener(type: string, listener: (event: object) => void, options?: boolean | AddEventListenerOptions): void;
}

function isTextField(target: EventTarget | null): boolean {
  const element = target as Partial<HTMLElement> | null;
  return element?.isContentEditable === true || TEXT_FIELDS.has(element?.localName ?? '');
}

/** `passes`: `true`, gdy bieżący ekran sam obsługuje te klawisze. */
export function ignoreRawKeys(win: RawKeysWindow, passes: () => boolean): void {
  const handler = (event: object): void => {
    const key = event as KeyboardEvent;
    if (!SWALLOWED_KEYS.has(key.key) || key.ctrlKey || key.altKey || key.metaKey) return;
    // For a field in an open shadow root, `target` on `window` is only the element with the root (ticket 2.13).
    if (isTextField(key.composedPath?.()[0] ?? key.target) || passes()) return;
    key.preventDefault();
    key.stopImmediatePropagation();
  };

  for (const type of ['keydown', 'keypress', 'keyup']) win.addEventListener(type, handler, true);
}
