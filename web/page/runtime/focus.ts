// Silnik fokusu PageRuntime (AD-6): jeden element z podświetleniem według tokenu `focus-ring-injected`.
// Zna tylko listę celów od drivera, a selektorów nie zna. Podświetlenie to inline `box-shadow`, bez nowego węzła,
// bez `transform` i bez `el.focus()`, więc układ strony się nie zmienia. Zejście z elementu przywraca styl inline.

/** `focus-ring-injected.css` z DESIGN.md: `{colors.focus}` i `{colors.focus-halo}`; zgodność pilnuje focus.test.ts. */
export const FOCUS_RING = '0 0 0 5px #FFFFFF, 0 0 0 8px #0F1012';

/** `{rounded.injected-fallback}` z DESIGN.md: promień, gdy element nie ma własnego. */
export const FOCUS_RADIUS_FALLBACK = '4px';

export interface FocusEngine {
  /** Element z podświetleniem; `null`, gdy go nie ma albo element wypadł z DOM. */
  current(): HTMLElement | null;
  /** Przenosi podświetlenie; `null` je zdejmuje. Przewija tylko przy zmianie elementu. */
  set(element: HTMLElement | null): void;
  /** Przesuwa o `delta` po `targets` i staje na krawędzi. Bez bieżącego na liście: pierwszy cel. Pusta lista: zdejmuje. */
  step(targets: readonly HTMLElement[], delta: number): void;
}

/** Część `window`, której używa silnik; czytana dopiero przy akcji, bo skrypt startowy biegnie przed `documentElement`. */
export type FocusWindow = Pick<Window, 'getComputedStyle'>;

interface InlineValue {
  name: string;
  value: string;
  priority: string;
}

export function createFocusEngine(win: FocusWindow): FocusEngine {
  let active: { element: HTMLElement; saved: InlineValue[] } | null = null;

  const save = (element: HTMLElement, name: string): InlineValue => ({
    name,
    value: element.style.getPropertyValue(name),
    priority: element.style.getPropertyPriority(name),
  });

  const release = (): void => {
    if (active === null) return;
    const { element, saved } = active;
    active = null;
    for (const { name, value, priority } of saved) {
      if (value === '') element.style.removeProperty(name);
      else element.style.setProperty(name, value, priority);
    }
  };

  const current = (): HTMLElement | null => (active !== null && active.element.isConnected ? active.element : null);

  const set = (element: HTMLElement | null): void => {
    if (element !== null && active?.element === element) return;
    release();
    if (element === null) return;

    const saved = [save(element, 'box-shadow')];
    const radius = win.getComputedStyle(element).borderRadius;
    element.style.setProperty('box-shadow', FOCUS_RING, 'important');
    // Zapis tylko przy fallbacku: usunięcie skrótu `border-radius` przy zejściu skasowałoby inline `border-top-left-radius`.
    // Wszystkie rogi, bo `parseFloat` czyta tylko pierwszy, a element może mieć `0px 12px 12px 0px`.
    if (radius === '' || radius.split(/[\s/]+/).every((corner) => parseFloat(corner) === 0)) {
      saved.push(save(element, 'border-radius'));
      element.style.setProperty('border-radius', FOCUS_RADIUS_FALLBACK);
    }
    active = { element, saved };
    element.scrollIntoView({ block: 'center', inline: 'nearest' });
  };

  const step = (targets: readonly HTMLElement[], delta: number): void => {
    const focused = current();
    const index = focused === null ? -1 : targets.indexOf(focused);
    const next = index < 0 ? 0 : Math.min(Math.max(index + delta, 0), targets.length - 1);
    set(targets[next] ?? null);
  };

  return { current, set, step };
}
