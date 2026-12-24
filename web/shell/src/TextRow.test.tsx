// @vitest-environment jsdom
// The row of a text field alone, with no settings screen (INV-2): it draws from its properties.
import { act } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { renderToStaticMarkup } from 'react-dom/server';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { textAtEnd, type FieldText } from './textField';
import { TextRow, type TextRowProps } from './TextRow';

const props = (extra: Partial<TextRowProps> = {}): TextRowProps => ({
  label: 'Imię w powitaniu',
  text: textAtEnd('Ala'),
  error: null,
  showId: null,
  onInput: () => {},
  onSelect: () => {},
  ...extra,
});

describe('TextRow markup (DESIGN text-field)', () => {
  it('shows the value in an <input>, the caret after the text and the name under it', () => {
    const html = renderToStaticMarkup(<TextRow {...props()} />);
    expect(html).toContain('class="setting-row text-field"');
    expect(html).toContain('value="Ala"');
    expect(html).toContain('aria-label="Imię w powitaniu"');
    expect(html).toContain('<span class="text-field__mirror" aria-hidden="true">Ala<span class="text-field__caret"></span></span>');
    expect(html).toContain('<span class="setting-row__sub">Imię w powitaniu</span>');
    expect(html).not.toContain('material-symbols');
    expect(html).not.toContain('setting-row--focused');
  });

  it('shows the icon and the error in place of the name', () => {
    const html = renderToStaticMarkup(<TextRow {...props({ error: 'The text is too long. Delete some characters.' })} />);
    expect(html).toContain('class="setting-row text-field text-field--error"');
    expect(html).toContain('<span class="material-symbols" aria-hidden="true">error</span>');
    expect(html).toContain('<span class="setting-row__sub" role="alert">The text is too long. Delete some characters.</span>');
  });
});

describe('TextRow in the DOM', () => {
  let container: HTMLDivElement;
  let root: Root;

  beforeEach(() => {
    vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true);
    container = document.createElement('div');
    document.body.append(container);
    root = createRoot(container);
  });

  afterEach(() => {
    act(() => root.unmount());
    container.remove();
    vi.unstubAllGlobals();
  });

  const draw = (extra: Partial<TextRowProps> = {}) => {
    act(() => root.render(<TextRow {...props(extra)} />));
    return container.querySelector('input')!;
  };

  const type = (input: HTMLInputElement, value: string, inputType: string) =>
    act(() => {
      Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')!.set!.call(input, value);
      input.dispatchEvent(new InputEvent('input', { bubbles: true, inputType }));
    });

  it('takes the DOM focus with the caret at the end, and again for a new show', () => {
    const input = draw();
    expect(document.activeElement).toBe(input);
    expect(input.selectionStart).toBe(3);
    input.blur();
    draw({ showId: 7 });
    expect(document.activeElement).toBe(input);
  });

  it('puts the caret where the text says', () => {
    const input = draw();
    draw({ text: { value: 'Ala', start: 1, end: 1 } });
    expect(input.selectionStart).toBe(1);
    expect(container.querySelector('.text-field__mirror')!.textContent).toBe('A');
  });

  it('reports a typed and a deleted character of a physical keyboard', () => {
    const onInput = vi.fn<(text: FieldText, inserted: boolean) => void>();
    const input = draw({ onInput });
    type(input, 'Alan', 'insertText');
    expect(onInput).toHaveBeenLastCalledWith({ value: 'Alan', start: 4, end: 4 }, true);
    type(input, 'Al', 'deleteContentBackward');
    expect(onInput).toHaveBeenLastCalledWith({ value: 'Al', start: 2, end: 2 }, false);
  });

  it('keeps the focus on a press beside the field, not on a press in it, and Tab does not move it', () => {
    const input = draw();
    const press = (target: EventTarget) => {
      const event = new MouseEvent('mousedown', { bubbles: true, cancelable: true });
      target.dispatchEvent(event);
      return event.defaultPrevented;
    };
    expect(press(document.body)).toBe(true);
    expect(press(container.querySelector('.setting-row__sub')!)).toBe(true);
    expect(press(input)).toBe(false);
    const tab = new KeyboardEvent('keydown', { key: 'Tab', bubbles: true, cancelable: true });
    input.dispatchEvent(tab);
    expect(tab.defaultPrevented).toBe(true);

    act(() => root.render(<ul />));
    expect(press(document.body)).toBe(false);
  });
});
