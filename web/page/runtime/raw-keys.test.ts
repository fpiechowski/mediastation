// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ignoreRawKeys } from './raw-keys';

const SWALLOWED = ['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', 'Enter', 'Escape', 'Tab', ' ', 'Backspace', 'PageUp', 'PageDown', 'Home', 'End'];
const PHASES = ['keydown', 'keypress', 'keyup'];

// Listener strony: rejestrowany po runtime, jak prawdziwy skrypt strony, więc widzi tylko to, co runtime przepuścił.
let seen: string[];
const page = (event: Event): void => {
  seen.push(event.type);
};

const removers: Array<() => void> = [];

function install(passes: () => boolean = () => false): void {
  const added: Array<[string, EventListener]> = [];
  ignoreRawKeys(
    {
      addEventListener(type, listener, options) {
        window.addEventListener(type, listener as EventListener, options);
        added.push([type, listener as EventListener]);
      },
    },
    passes,
  );
  removers.push(() => {
    for (const [type, listener] of added) window.removeEventListener(type, listener, true);
  });
  for (const type of PHASES) {
    window.addEventListener(type, page, true);
    removers.push(() => window.removeEventListener(type, page, true));
  }
}

function press(target: EventTarget, type: string, key: string, init: KeyboardEventInit = {}): KeyboardEvent {
  const event = new KeyboardEvent(type, { key, bubbles: true, cancelable: true, ...init });
  target.dispatchEvent(event);
  return event;
}

beforeEach(() => {
  document.body.replaceChildren();
  seen = [];
});

afterEach(() => {
  for (const remove of removers.splice(0)) remove();
});

describe('ignoreRawKeys', () => {
  it('nasłuchuje w fazie capture na window: keydown, keypress, keyup', () => {
    const addEventListener = vi.fn();

    ignoreRawKeys({ addEventListener }, () => false);

    expect(addEventListener.mock.calls.map(([type, , options]) => [type, options])).toEqual(PHASES.map((type) => [type, true]));
  });

  describe.each(SWALLOWED)('klawisz %j', (key) => {
    it.each(PHASES)('%s: preventDefault i strona go nie widzi', (type) => {
      install();

      const event = press(document.body, type, key);

      expect(event.defaultPrevented).toBe(true);
      expect(seen).toEqual([]);
    });
  });

  // `window` sees only the element with the shadow root as the target (ticket 2.13).
  it('a key over a text field in an open shadow root passes', () => {
    install();
    const host = document.createElement('div');
    document.body.append(host);
    const root = host.attachShadow({ mode: 'open' });
    root.innerHTML = '<input type="text">';

    const event = press(root.querySelector('input')!, 'keydown', 'Backspace', { composed: true });

    expect(event.defaultPrevented).toBe(false);
    expect(seen).toEqual(['keydown']);
  });

  it('in an open shadow root, a key over a button is swallowed, and over a field of a nested root it passes', () => {
    install();
    const attach = (parent: ParentNode, html: string): ShadowRoot => {
      const host = document.createElement('div');
      parent.append(host);
      const root = host.attachShadow({ mode: 'open' });
      root.innerHTML = html;
      return root;
    };
    const outer = attach(document.body, '<button>b</button>');
    const nested = attach(outer, '<input type="text">');

    expect(press(outer.querySelector('button')!, 'keydown', 'ArrowDown', { composed: true }).defaultPrevented).toBe(true);
    expect(seen).toEqual([]);
    expect(press(nested.querySelector('input')!, 'keydown', 'ArrowDown', { composed: true }).defaultPrevented).toBe(false);
    expect(seen).toEqual(['keydown']);
  });

  it('listener na elemencie też nic nie widzi', () => {
    install();
    const button = document.createElement('button');
    document.body.append(button);
    const onButton = vi.fn();
    button.addEventListener('keydown', onButton);

    press(button, 'keydown', 'Enter');

    expect(onButton).not.toHaveBeenCalled();
  });

  it.each([[{ ctrlKey: true }], [{ altKey: true }], [{ metaKey: true }]])('z modyfikatorem %j przechodzi', (init) => {
    install();

    const event = press(document.body, 'keydown', 'ArrowDown', init);

    expect(event.defaultPrevented).toBe(false);
    expect(seen).toEqual(['keydown']);
  });

  it('Shift nie jest wyjątkiem: Shift+Tab też przenosiłby fokus strony', () => {
    install();

    expect(press(document.body, 'keydown', 'Tab', { shiftKey: true }).defaultPrevented).toBe(true);
  });

  it.each(['a', 'F5', 'Shift', 'Alt', 'MediaPlayPause'])('inny klawisz %s przechodzi', (key) => {
    install();

    expect(press(document.body, 'keydown', key).defaultPrevented).toBe(false);
    expect(seen).toEqual(['keydown']);
  });

  it.each(['input', 'textarea', 'select'])('nad polem %s przechodzi', (tag) => {
    install();
    const field = document.createElement(tag);
    document.body.append(field);

    for (const type of PHASES) expect(press(field, type, 'ArrowLeft').defaultPrevented).toBe(false);

    expect(seen).toEqual(PHASES);
  });

  it('nad contenteditable przechodzi', () => {
    install();
    const field = document.createElement('div');
    // jsdom nie liczy `isContentEditable`.
    Object.defineProperty(field, 'isContentEditable', { value: true });
    document.body.append(field);

    expect(press(field, 'keydown', 'Enter').defaultPrevented).toBe(false);
    expect(seen).toEqual(['keydown']);
  });

  it('passes() true przechodzi, a odpowiedź jest czytana przy każdym klawiszu', () => {
    let watch = true;
    install(() => watch);

    expect(press(document.body, 'keydown', 'ArrowDown').defaultPrevented).toBe(false);
    expect(seen).toEqual(['keydown']);

    watch = false;
    expect(press(document.body, 'keydown', 'ArrowDown').defaultPrevented).toBe(true);
    expect(seen).toEqual(['keydown']);
  });

  it('cel to samo window: bez wyjątku, klawisz połknięty', () => {
    install();

    expect(() => press(window, 'keydown', 'Escape')).not.toThrow();
    expect(seen).toEqual([]);
  });

  it('nie czyta nic przy instalacji', () => {
    const passes = vi.fn(() => false);

    ignoreRawKeys({ addEventListener: () => {} }, passes);

    expect(passes).not.toHaveBeenCalled();
  });
});
