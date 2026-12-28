// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import rawDesign from '../../../_bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md?raw';
import { INPUT_ACTIVE_CARET, INPUT_ACTIVE_UNDERLINE, watchTextFocus, type TextFocusWindow } from './text-focus';

// Checkout na Windows ma CRLF.
const design = rawDesign.replaceAll('\r\n', '\n');

const added: Array<[string, (event: object) => void, unknown]> = [];
const win: TextFocusWindow = {
  document,
  addEventListener(type, listener, options) {
    added.push([type, listener, options]);
    window.addEventListener(type, listener as EventListener, options as boolean);
  },
};

function add(html: string): HTMLElement {
  const holder = document.createElement('div');
  holder.innerHTML = html;
  document.body.append(holder);
  return holder.firstElementChild as HTMLElement;
}

function watch(hold = false) {
  const send = vi.fn<(active: boolean) => void>();
  return { send, watcher: watchTextFocus(win, send, hold) };
}

const style = (element: HTMLElement, name: string) => element.style.getPropertyValue(name);

function expectInputActive(element: HTMLElement): void {
  for (const name of ['caret-color', 'box-shadow', 'outline-style']) expect(element.style.getPropertyPriority(name)).toBe('important');
  const probe = document.createElement('div');
  probe.style.setProperty('caret-color', INPUT_ACTIVE_CARET);
  probe.style.setProperty('box-shadow', INPUT_ACTIVE_UNDERLINE);
  expect(style(element, 'caret-color')).toBe(probe.style.getPropertyValue('caret-color'));
  expect(style(element, 'box-shadow')).toBe(probe.style.getPropertyValue('box-shadow'));
  expect(style(element, 'outline-style')).toBe('none');
}

function expectPlain(element: HTMLElement): void {
  for (const name of ['caret-color', 'box-shadow', 'outline-style']) expect(style(element, name)).toBe('');
}

beforeEach(() => {
  document.body.replaceChildren();
});

afterEach(() => {
  for (const [type, listener, options] of added.splice(0)) window.removeEventListener(type, listener as EventListener, options as boolean);
});

describe('wartości input-active zgodne z DESIGN.md', () => {
  const color = (name: string) => new RegExp(`^ +${name}: '?([^'\\n]+?)'?$`, 'm').exec(design)?.[1];
  const block = /\n {2}input-active:\n([\s\S]*?)\n {2}\S/.exec(design)?.[1] ?? '';
  const field = (name: string) => new RegExp(`^ +${name}: '?([^'\\n]+?)'?$`, 'm').exec(block)?.[1];

  it('kursor to token caret po podstawieniu koloru', () => {
    expect(field('caret')).toBe('{colors.text}');
    expect(INPUT_ACTIVE_CARET).toBe(color('text'));
  });

  it('linia to 2 px koloru tokenu underline, narysowane cieniem wewnętrznym', () => {
    expect(field('underline')).toBe('2px solid {colors.text-2}');
    expect(INPUT_ACTIVE_UNDERLINE).toBe(`inset 0 -2px 0 ${color('text-2')}`);
  });

  it('token mówi outline none', () => {
    expect(field('outline')).toBe('none');
  });
});

describe('watchTextFocus: fakt', () => {
  it('nic nie czyta przy starcie i słucha w capture na window', () => {
    const read = vi.fn();
    const addEventListener = vi.fn();
    watchTextFocus(new Proxy({ addEventListener }, { get: (target, key) => (key === 'addEventListener' ? target.addEventListener : read()) }) as unknown as TextFocusWindow, () => {}, false);

    expect(read).not.toHaveBeenCalled();
    expect(addEventListener.mock.calls.map(([type, , options]) => [type, options])).toEqual([
      ['focusin', true],
      ['focusout', true],
      ['focus', true],
    ]);
  });

  it('wejście i wyjście z pola to po jednym komunikacie', () => {
    const { send } = watch();
    const input = add('<input type="text">');

    input.focus();
    expect(send.mock.calls).toEqual([[true]]);

    input.blur();
    expect(send.mock.calls).toEqual([[true], [false]]);
  });

  it('propagacja zatrzymana przez stronę nie ukrywa fokusu', () => {
    const { send } = watch();
    const input = add('<input type="text">');
    input.addEventListener('focusin', (event) => event.stopImmediatePropagation());

    input.focus();

    expect(send).toHaveBeenCalledExactlyOnceWith(true);
  });

  it('pole na pole: bez false i bez drugiego true', () => {
    const { send } = watch();
    const first = add('<input type="search">');
    const second = add('<textarea></textarea>');

    first.focus();
    second.focus();

    expect(send.mock.calls).toEqual([[true]]);

    second.blur();
    expect(send.mock.calls).toEqual([[true], [false]]);
  });

  it('z pola na przycisk: false, a przycisk nic nie dokłada', () => {
    const { send } = watch();
    const input = add('<input type="text">');
    const button = add('<button></button>');

    input.focus();
    button.focus();

    expect(send.mock.calls).toEqual([[true], [false]]);
  });

  it('window deactivation: focusout while the field stays activeElement sends nothing to the host', () => {
    const { send } = watch();
    const input = add('<input type="text">');
    input.focus();
    send.mockClear();

    // Home and Alt+Tab: the browser fires `focusout` with a null `relatedTarget`, but `document.activeElement` stays the field.
    input.dispatchEvent(new FocusEvent('focusout', { bubbles: true, relatedTarget: null }));

    expect(document.activeElement).toBe(input);
    expect(send).not.toHaveBeenCalled();
  });

  it('window deactivation with the keyboard open keeps the input-active style', () => {
    const { send, watcher } = watch();
    const input = add('<input type="text">');
    input.focus();
    watcher.osk(true);
    send.mockClear();

    input.dispatchEvent(new FocusEvent('focusout', { bubbles: true, relatedTarget: null }));

    expectInputActive(input);
    expect(send).not.toHaveBeenCalled();
  });

  it('regained window activation repeats nothing, and blur() after it sends false', () => {
    const { send } = watch();
    const input = add('<input type="text">');
    input.focus();
    input.dispatchEvent(new FocusEvent('focusout', { bubbles: true, relatedTarget: null }));
    input.dispatchEvent(new FocusEvent('focusin', { bubbles: true }));
    expect(send.mock.calls).toEqual([[true]]);

    input.blur();

    expect(send.mock.calls).toEqual([[true], [false]]);
  });

  // Chromium fires no `focusout` for a field that leaves `activeElement` while the window has no activation; removing the field does the same here.
  const loseWithoutFocusout = (input: HTMLElement): void => {
    const seen = vi.fn();
    window.addEventListener('focusout', seen, true);
    input.remove();
    window.removeEventListener('focusout', seen, true);
    expect(seen).not.toHaveBeenCalled();
    expect(document.activeElement).not.toBe(input);
  };

  it('a field lost without focusout while the window is inactive sends false when the window gets its activation back', () => {
    const { send } = watch();
    const input = add('<input type="text">');
    input.focus();
    input.dispatchEvent(new FocusEvent('focusout', { bubbles: true, relatedTarget: null }));
    loseWithoutFocusout(input);
    expect(send.mock.calls).toEqual([[true]]);

    window.dispatchEvent(new FocusEvent('focus'));
    expect(send.mock.calls).toEqual([[true], [false]]);

    // The next field is a new fact again, not swallowed as a repeat of the old `true`.
    add('<input type="search">').focus();
    expect(send.mock.calls).toEqual([[true], [false], [true]]);
  });

  it('regained activation with the field still activeElement sends nothing', () => {
    const { send } = watch();
    const input = add('<input type="text">');
    input.focus();
    input.dispatchEvent(new FocusEvent('focusout', { bubbles: true, relatedTarget: null }));

    window.dispatchEvent(new FocusEvent('focus'));
    input.dispatchEvent(new FocusEvent('focus'));

    expect(send.mock.calls).toEqual([[true]]);
  });

  it('osk(false) whose driver drops the field without focusout sends false at once', () => {
    const { send, watcher } = watch();
    const input = add('<input type="text">');
    input.focus();
    watcher.osk(true);
    input.dispatchEvent(new FocusEvent('focusout', { bubbles: true, relatedTarget: null }));

    watcher.osk(false, () => loseWithoutFocusout(input));

    expect(send.mock.calls).toEqual([[true], [false]]);
  });

  it('osk(false) whose driver throws still notices the lost field, and the error goes on', () => {
    const { send, watcher } = watch();
    const input = add('<input type="text">');
    input.focus();
    watcher.osk(true);

    expect(() =>
      watcher.osk(false, () => {
        input.remove();
        throw new Error('driver');
      }),
    ).toThrow('driver');

    expect(send.mock.calls).toEqual([[true], [false]]);
  });

  it.each([
    ['text', '<input type="text">'],
    ['bez type', '<input>'],
    ['search', '<input type="search">'],
    ['email', '<input type="email">'],
    ['url', '<input type="url">'],
    ['tel', '<input type="tel">'],
    ['password', '<input type="password">'],
    ['number', '<input type="number">'],
    ['textarea', '<textarea></textarea>'],
  ])('pole tekstowe: %s', (_name, html) => {
    const { send } = watch();

    add(html).focus();

    expect(send).toHaveBeenCalledExactlyOnceWith(true);
  });

  it('isContentEditable liczy się jak pole', () => {
    const { send } = watch();
    const editable = add('<div tabindex="0"></div>');
    // jsdom nie ma `isContentEditable`.
    Object.defineProperty(editable, 'isContentEditable', { value: true });

    editable.focus();

    expect(send).toHaveBeenCalledExactlyOnceWith(true);
  });

  it.each([
    ['checkbox', '<input type="checkbox">'],
    ['button', '<button></button>'],
    ['input button', '<input type="button">'],
    ['select', '<select></select>'],
    ['input readOnly', '<input type="text" readonly>'],
    ['textarea readOnly', '<textarea readonly></textarea>'],
    ['link', '<a href="#x"></a>'],
    ['range', '<input type="range">'],
  ])('nie pole: %s', (_name, html) => {
    const { send } = watch();
    const element = add(html);

    element.focus();
    expect(document.activeElement).toBe(element);
    element.blur();

    expect(send).not.toHaveBeenCalled();
  });

  it('wartości pola nie czytamy', () => {
    const { send, watcher } = watch();
    const input = add('<input type="text">') as HTMLInputElement;
    const value = vi.fn(() => 'tajne');
    Object.defineProperty(input, 'value', { get: value });

    input.focus();
    watcher.osk(true);
    watcher.osk(false);
    input.blur();

    expect(value).not.toHaveBeenCalled();
    expect(send.mock.calls).toEqual([[true], [false]]);
  });

  it('hold: nic do ready(), a ready wysyła stan z tej chwili', () => {
    const { send, watcher } = watch(true);
    const input = add('<input type="text">');

    input.focus();
    expect(send).not.toHaveBeenCalled();

    watcher.ready();
    expect(send).toHaveBeenCalledExactlyOnceWith(true);
  });

  it('hold: fokus zdjęty przed ready() nie daje niczego', () => {
    const { send, watcher } = watch(true);
    const input = add('<input type="text">');

    input.focus();
    input.blur();
    watcher.ready();

    expect(send).not.toHaveBeenCalled();
  });

  // DW-109: a `focusin` before the first `screen` and another one after it are one fact, sent once and after the `screen` (`ready`).
  it('hold: focusin before and after ready() is one true, sent at ready()', () => {
    const { send, watcher } = watch(true);
    const first = add('<input type="search">');
    const second = add('<input type="text">');

    first.focus();
    expect(send).not.toHaveBeenCalled();
    watcher.ready();
    expect(send.mock.calls).toEqual([[true]]);

    second.focus();
    expect(send.mock.calls).toEqual([[true]]);
  });

  it('hold: focusin after ready() sends true at once, and never before it', () => {
    const { send, watcher } = watch(true);
    const input = add('<input type="search">');

    watcher.ready();
    expect(send).not.toHaveBeenCalled();
    input.focus();

    expect(send.mock.calls).toEqual([[true]]);
  });

  it('window activation lost and regained after the fact was sent repeats nothing, in any order of the events', () => {
    const { send } = watch();
    const input = add('<input type="text">');
    input.focus();
    send.mockClear();

    // Home, then a return by the tile or by a switch from outside: `focusout`, `blur` of the window, then `focus` of the window and `focusin` of the field.
    input.dispatchEvent(new FocusEvent('focusout', { bubbles: true, relatedTarget: null }));
    window.dispatchEvent(new FocusEvent('blur'));
    window.dispatchEvent(new FocusEvent('focus'));
    input.dispatchEvent(new FocusEvent('focusin', { bubbles: true }));
    // The reverse order: the field gets `focusin` before the window reports its `focus`.
    input.dispatchEvent(new FocusEvent('focusout', { bubbles: true, relatedTarget: null }));
    input.dispatchEvent(new FocusEvent('focusin', { bubbles: true }));
    window.dispatchEvent(new FocusEvent('focus'));

    expect(send).not.toHaveBeenCalled();
    expect(document.activeElement).toBe(input);
  });

  it('ready() drugi raz niczego nie powtarza', () => {
    const { send, watcher } = watch(true);
    const input = add('<input type="text">');

    input.focus();
    watcher.ready();
    watcher.ready();

    expect(send).toHaveBeenCalledTimes(1);
  });

  it('bfcache: pageHidden nic nie wysyła, a flush wysyła true jeszcze raz', () => {
    const { send, watcher } = watch();
    const input = add('<input type="text">');
    input.focus();
    send.mockClear();

    watcher.pageHidden();
    expect(send).not.toHaveBeenCalled();

    watcher.flush();
    expect(send).toHaveBeenCalledExactlyOnceWith(true);

    watcher.flush();
    expect(send).toHaveBeenCalledTimes(1);
  });

  it('bfcache bez fokusu: flush nic nie wysyła', () => {
    const { send, watcher } = watch();

    watcher.pageHidden();
    watcher.flush();

    expect(send).not.toHaveBeenCalled();
  });
});

/** A new host in `parent` with a shadow root that holds `html`. */
function shadow(html: string, parent: ParentNode = document.body, mode: ShadowRootMode = 'open'): ShadowRoot {
  const host = document.createElement('div');
  parent.append(host);
  const root = host.attachShadow({ mode });
  root.innerHTML = html;
  return root;
}

const inRoot = (root: ShadowRoot, selector: string): HTMLElement => root.querySelector<HTMLElement>(selector)!;

/** A plain field and button, the same in an open shadow root, and the same again in a root inside it. */
function shadowTree() {
  const html = '<input type="text"><input type="search"><button></button>';
  const outer = shadow(html);
  const nested = shadow(html, outer);
  const trio = (root: ShadowRoot) => ({ first: inRoot(root, 'input'), second: inRoot(root, 'input[type="search"]'), button: inRoot(root, 'button') });
  return { plain: add('<input type="text">'), outside: add('<button></button>'), outer: trio(outer), nested: trio(nested) };
}

// Ticket 2.13 (DW-600): `window` sees the host of a shadow root instead of the field, and nothing of a focus change inside one root.
describe('watchTextFocus: open shadow DOM', () => {
  describe.each(['outer', 'nested'] as const)('%s root', (depth) => {
    const tree = () => {
      const all = shadowTree();
      return { ...all[depth], plain: all.plain, outside: all.outside };
    };

    it('entry from the empty page is one true, and isFieldActive sees the field', () => {
      const { send, watcher } = watch();
      const { first } = tree();

      first.focus();

      expect(send.mock.calls).toEqual([[true]]);
      expect(watcher.isFieldActive()).toBe(true);
    });

    it('field to field is one fact: plain and back, and inside the root', () => {
      const { send } = watch();
      const { first, second, plain } = tree();

      for (const field of [plain, first, plain, first, second, first]) field.focus();

      expect(send.mock.calls).toEqual([[true]]);
    });

    it('from a field to a button inside the root and back', () => {
      const { send, watcher } = watch();
      const { first, button } = tree();

      first.focus();
      button.focus();
      expect(send.mock.calls).toEqual([[true], [false]]);
      expect(watcher.isFieldActive()).toBe(false);

      first.focus();
      expect(send.mock.calls).toEqual([[true], [false], [true]]);
    });

    it('from a field of the root to a button of the page, and blur()', () => {
      const { send } = watch();
      const { first, outside } = tree();

      first.focus();
      outside.focus();
      first.focus();
      first.blur();

      expect(send.mock.calls).toEqual([[true], [false], [true], [false]]);
    });

    it('from a plain field to a button of the root is one false', () => {
      const { send } = watch();
      const { button, plain } = tree();

      plain.focus();
      button.focus();

      expect(send.mock.calls).toEqual([[true], [false]]);
    });

    it('a first focus on a button of the root, then a field', () => {
      const { send } = watch();
      const { first, button } = tree();

      button.focus();
      first.focus();

      expect(send.mock.calls).toEqual([[true]]);
    });

    it('input-active goes to the field of the root, keeps its own style, and comes off on each way out', () => {
      const { send, watcher } = watch();
      const { first, second, button, plain } = tree();
      first.setAttribute('style', 'box-shadow: 1px 1px red; color: red');
      const own = () => {
        expect(first.getAttribute('style')).toContain('color: red');
        expect(style(first, 'box-shadow')).toBe('1px 1px red');
        expect(style(first, 'caret-color')).toBe('');
        expect(style(first, 'outline-style')).toBe('');
      };
      plain.focus();
      watcher.osk(true);

      first.focus();
      expectInputActive(first);
      expectPlain(plain);

      second.focus();
      expectInputActive(second);
      own();

      first.focus();
      button.focus();
      own();
      expectPlain(second);

      first.focus();
      watcher.osk(false);
      own();
      expect(send.mock.calls).toEqual([[true], [false], [true]]);
    });

    it('osk(true) over a focused field of the root styles it', () => {
      const { watcher } = watch();
      const { first } = tree();
      first.focus();

      watcher.osk(true);

      expectInputActive(first);
    });

    it('window deactivation sends nothing and keeps the style, and blur() after it sends false', () => {
      const { send, watcher } = watch();
      const { first } = tree();
      first.focus();
      watcher.osk(true);

      first.dispatchEvent(new FocusEvent('focusout', { bubbles: true, composed: true }));
      expectInputActive(first);
      first.dispatchEvent(new FocusEvent('focusin', { bubbles: true, composed: true }));
      expect(send.mock.calls).toEqual([[true]]);

      first.blur();
      expect(send.mock.calls).toEqual([[true], [false]]);
    });

    it('a field lost without focusout while the window is inactive sends false when the window gets its activation back', () => {
      const { send } = watch();
      const { first } = tree();
      first.focus();
      first.dispatchEvent(new FocusEvent('focusout', { bubbles: true, composed: true }));
      first.remove();
      expect(send.mock.calls).toEqual([[true]]);

      window.dispatchEvent(new FocusEvent('focus'));

      expect(send.mock.calls).toEqual([[true], [false]]);
    });
  });

  // An element with a shadow root can get the focus itself (`tabindex`). `window` hears neither the move from it into its root nor the way back.
  it.each(['outer', 'nested'] as const)('%s root: from the focusable host to a field of its root and back', (depth) => {
    const { send, watcher } = watch();
    const { first } = shadowTree()[depth];
    const host = (first.getRootNode() as ShadowRoot).host as HTMLElement;
    host.tabIndex = 0;

    host.focus();
    first.focus();
    expect(send.mock.calls).toEqual([[true]]);
    watcher.osk(true);
    expectInputActive(first);

    host.focus();
    expect(send.mock.calls).toEqual([[true], [false]]);
    expectPlain(first);
  });

  it('from a field of the inner root to the focusable host of the outer one', () => {
    const { send } = watch();
    const { outer, nested } = shadowTree();
    const host = (outer.first.getRootNode() as ShadowRoot).host as HTMLElement;
    host.tabIndex = 0;

    host.focus();
    nested.first.focus();
    host.focus();

    expect(send.mock.calls).toEqual([[true], [false]]);
  });

  // The `focusout` cannot tell where the focus goes, so the `focusin` after it takes the style off.
  it('input-active comes off when the next focusin settles the loss: plain to a root, outer to inner root', () => {
    const { watcher } = watch();
    const { plain, outer, nested } = shadowTree();
    plain.focus();
    watcher.osk(true);

    outer.button.focus();
    expectPlain(plain);

    outer.first.focus();
    nested.button.focus();
    expectPlain(outer.first);
  });

  // A focus trap of a page moves the focus while one `focusin` is still on its way down to the shadow root.
  it('a page that moves the focus during a focusin leaves no stale fact', () => {
    const { send } = watch();
    const { outer, plain, outside } = shadowTree();
    // The root gets its listeners, and the focus leaves it: the next `focusin` reaches `window`, the page and then the root.
    outer.second.focus();
    plain.focus();
    send.mockClear();
    document.addEventListener('focusin', () => outside.focus(), { capture: true, once: true });

    outer.first.focus();

    expect(document.activeElement).toBe(outside);
    expect(send.mock.calls).toEqual([[false]]);
  });

  it('a page that moves the focus during a focusout leaves no stale fact', () => {
    const { send, watcher } = watch();
    const { outer, plain, outside } = shadowTree();
    outer.first.focus();
    document.addEventListener('focusout', () => plain.focus(), { capture: true, once: true });

    outside.focus();

    expect(document.activeElement).toBe(plain);
    expect(watcher.isFieldActive()).toBe(true);
    expect(send.mock.calls).toEqual([[true], [false], [true]]);
  });

  // The component adds its listener to its root before the first focus, so it goes before the one of the watcher.
  it.each<['focusin' | 'focusout', 'button' | 'second', boolean[]]>([
    ['focusin', 'button', [true, false]],
    ['focusout', 'second', [true]],
  ])('a component that moves the focus in its own root during a %s, to the %s, leaves no stale fact', (type, goal, facts) => {
    const { outer } = shadowTree();
    const root = outer.first.getRootNode() as ShadowRoot;
    let armed = false;
    root.addEventListener(
      type,
      () => {
        if (!armed) return;
        armed = false;
        outer[goal].focus();
      },
      true,
    );
    const { send, watcher } = watch();
    outer.first.focus();
    armed = true;

    (type === 'focusin' ? outer.second : outer.button).focus();

    expect(root.activeElement).toBe(outer[goal]);
    expect(send.mock.calls).toEqual(facts.map((fact) => [fact]));
    expect(watcher.isFieldActive()).toBe(facts.at(-1));
  });

  // On a click of the user, microtasks run between `focusout` and `focusin`, unlike in `focus()` of a script.
  it('a microtask between the focusout and the focusin of a move into a root sends nothing', async () => {
    const { send } = watch();
    const { plain, outer } = shadowTree();
    plain.focus();
    const active = vi.spyOn(document, 'activeElement', 'get').mockReturnValue(document.body);
    plain.dispatchEvent(new FocusEvent('focusout', { bubbles: true, composed: true, relatedTarget: (outer.first.getRootNode() as ShadowRoot).host }));
    await Promise.resolve();
    active.mockRestore();
    outer.first.focus();
    await new Promise((resolve) => setTimeout(resolve, 0));

    expect(send.mock.calls).toEqual([[true]]);
  });

  it('a move into a root that the page breaks off, so no focusin follows, is still a loss', async () => {
    const { send, watcher } = watch();
    const { plain, outer } = shadowTree();
    plain.focus();
    watcher.osk(true);
    const active = vi.spyOn(document, 'activeElement', 'get').mockReturnValue(document.body);
    plain.dispatchEvent(new FocusEvent('focusout', { bubbles: true, composed: true, relatedTarget: (outer.first.getRootNode() as ShadowRoot).host }));
    await new Promise((resolve) => setTimeout(resolve, 0));
    active.mockRestore();

    expect(send.mock.calls).toEqual([[true], [false]]);
    expectPlain(plain);
  });

  // jsdom has no `isContentEditable`.
  it('an editable element with a root: a button inside the root is no field', () => {
    const { send } = watch();
    const { plain, outer } = shadowTree();
    const host = (outer.first.getRootNode() as ShadowRoot).host as HTMLElement;
    host.tabIndex = 0;
    Object.defineProperty(host, 'isContentEditable', { value: true });

    plain.focus();
    outer.button.focus();
    expect(send.mock.calls).toEqual([[true], [false]]);

    plain.focus();
    host.focus();
    expect(send.mock.calls).toEqual([[true], [false], [true]]);
    outer.button.focus();
    expect(send.mock.calls).toEqual([[true], [false], [true], [false]]);
  });

  // `<form name="host">` shadows `document.host`; a walk past the document would not end. The error replaces the endless loop.
  it('a page element with the name `host` does not extend the walk through the roots', () => {
    const { send } = watch();
    const { plain, outer } = shadowTree();
    const named = add('<form name="host"></form>');
    named.getRootNode = () => {
      throw new Error('walked past the document');
    };
    expect((document as unknown as { host: unknown }).host).toBe(named);

    plain.focus();
    outer.button.focus();

    expect(send.mock.calls).toEqual([[true], [false]]);
  });

  it('between the outer and the inner root: one fact for fields, false for a button', () => {
    const { send } = watch();
    const { outer, nested } = shadowTree();

    outer.first.focus();
    nested.first.focus();
    outer.first.focus();
    expect(send.mock.calls).toEqual([[true]]);

    nested.button.focus();
    nested.first.focus();
    outer.button.focus();
    expect(send.mock.calls).toEqual([[true], [false], [true], [false]]);
  });

  it('a closed shadow root stays as before: its field is no field', () => {
    const { send, watcher } = watch();
    const plain = add('<input type="text">');
    const closed = inRoot(shadow('<input type="text">', document.body, 'closed'), 'input');

    plain.focus();
    closed.focus();

    expect(send.mock.calls).toEqual([[true], [false]]);
    expect(watcher.isFieldActive()).toBe(false);
  });
});

describe('watchTextFocus: osk', () => {
  it('pole z fokusem dostaje input-active, fokus zostaje i nie idzie textFocus', () => {
    const { send, watcher } = watch();
    const input = add('<input type="text">');
    input.focus();
    send.mockClear();

    watcher.osk(true);

    expectInputActive(input);
    expect(document.activeElement).toBe(input);
    expect(watcher.isOskOpen()).toBe(true);
    expect(send).not.toHaveBeenCalled();
  });

  it('zamknięcie przywraca styl co do wartości i priorytetu, bez ruszania innych właściwości', () => {
    const { watcher } = watch();
    const input = add('<input type="text" style="box-shadow: 1px 1px red !important; caret-color: blue; outline-color: green; color: red">');
    input.focus();

    watcher.osk(true);
    expectInputActive(input);
    watcher.osk(false);

    expect(input.getAttribute('style')).toContain('color: red');
    expect(style(input, 'box-shadow')).toBe('1px 1px red');
    expect(input.style.getPropertyPriority('box-shadow')).toBe('important');
    expect(style(input, 'caret-color')).toBe('blue');
    expect(input.style.getPropertyPriority('caret-color')).toBe('');
    expect(style(input, 'outline-color')).toBe('green');
    expect(style(input, 'outline-style')).toBe('');
    expect(watcher.isOskOpen()).toBe(false);
  });

  it('zamknięcie nie zdejmuje fokusu z pola', () => {
    const { send, watcher } = watch();
    const input = add('<input type="text">');
    input.focus();
    send.mockClear();

    watcher.osk(true);
    watcher.osk(false);

    expect(document.activeElement).toBe(input);
    expect(send).not.toHaveBeenCalled();
  });

  it('bez pola z fokusem: bez stylu, ale OSK liczy się jako otwarta', () => {
    const { watcher } = watch();
    const input = add('<input type="text">');
    const button = add('<button></button>');
    button.focus();

    watcher.osk(true);

    expect(watcher.isOskOpen()).toBe(true);
    expectPlain(input);
    expectPlain(button);
  });

  it('pole dostaje fokus przy otwartej OSK: styl staje na nim', () => {
    const { watcher } = watch();
    const input = add('<input type="text">');

    watcher.osk(true);
    input.focus();

    expectInputActive(input);
  });

  it('nowe pole przy otwartej OSK: styl przechodzi, stare pole wraca do stylu sprzed OSK', () => {
    const { send, watcher } = watch();
    const first = add('<input type="text" style="box-shadow: 1px 1px red">');
    const second = add('<input type="search">');
    first.focus();
    watcher.osk(true);
    send.mockClear();

    second.focus();

    expectInputActive(second);
    expect(style(first, 'box-shadow')).toBe('1px 1px red');
    expect(style(first, 'caret-color')).toBe('');
    expect(style(first, 'outline-style')).toBe('');
    expect(send).not.toHaveBeenCalled();

    watcher.osk(false);
    expectPlain(second);
  });

  it('pole traci fokus przy otwartej OSK: styl schodzi, a następny `focusin` pola nadaje go od nowa', () => {
    const { watcher } = watch();
    const input = add('<input type="text" style="box-shadow: 1px 1px red">');
    const button = add('<button></button>');
    input.focus();
    watcher.osk(true);
    expectInputActive(input);

    button.focus();

    expect(style(input, 'box-shadow')).toBe('1px 1px red');
    expect(style(input, 'caret-color')).toBe('');
    expect(style(input, 'outline-style')).toBe('');
    expect(watcher.isOskOpen()).toBe(true);

    input.focus();

    expectInputActive(input);
  });

  it('powtórzenie niczego nie zmienia i nie woła changed', () => {
    const { watcher } = watch();
    const input = add('<input type="text">');
    input.focus();
    const changed = vi.fn();

    watcher.osk(false, changed);
    expect(changed).not.toHaveBeenCalled();

    watcher.osk(true, changed);
    watcher.osk(true, changed);
    expect(changed).toHaveBeenCalledTimes(1);
    expectInputActive(input);

    watcher.osk(false, changed);
    watcher.osk(false, changed);
    expect(changed).toHaveBeenCalledTimes(2);
    expectPlain(input);
  });

  it('otwarcie woła changed przed zapisem stylu: ring zdjęty w changed nie wraca przy zamknięciu', () => {
    const { watcher } = watch();
    const input = add('<input type="text">');
    input.focus();
    input.style.setProperty('box-shadow', 'ring', 'important');

    watcher.osk(true, () => input.style.removeProperty('box-shadow'));
    watcher.osk(false);

    expect(style(input, 'box-shadow')).toBe('');
  });

  it('wyjątek w changed przy zamknięciu idzie dalej, a styl jest już przywrócony', () => {
    const { watcher } = watch();
    const input = add('<input type="text">');
    input.focus();
    watcher.osk(true);

    expect(() =>
      watcher.osk(false, () => {
        expectPlain(input);
        throw new Error('driver');
      }),
    ).toThrow('driver');

    expectPlain(input);
    expect(watcher.isOskOpen()).toBe(false);
  });

  it('osk returns whether the state changed, and `changed` gets `withField` for the episode (ticket 13.13)', () => {
    const { watcher } = watch();
    const input = add('<input type="text">');
    const changed = vi.fn<(withField: boolean) => void>();

    expect(watcher.isFieldActive()).toBe(false);
    expect(watcher.osk(true, changed)).toBe(true);
    expect(watcher.osk(true, changed)).toBe(false);
    expect(changed).toHaveBeenLastCalledWith(false);
    input.focus();
    expect(watcher.isFieldActive()).toBe(true);
    expect(watcher.osk(false, changed)).toBe(true);
    expect(watcher.osk(false, changed)).toBe(false);
    expect(changed).toHaveBeenLastCalledWith(true);

    // The next episode starts with no field again, even though the first one had one.
    input.blur();
    expect(watcher.osk(true, changed)).toBe(true);
    expect(watcher.osk(false, changed)).toBe(true);
    expect(changed).toHaveBeenLastCalledWith(false);
  });

  it('a field that lost its focus after it got `input-active` still counts for the episode', () => {
    const { watcher } = watch();
    const input = add('<input type="text">');
    const changed = vi.fn<(withField: boolean) => void>();
    input.focus();
    watcher.osk(true, changed);

    input.blur();
    watcher.osk(false, changed);

    expect(changed).toHaveBeenLastCalledWith(true);
  });
});
