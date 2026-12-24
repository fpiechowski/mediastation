// components.text-field and text-field-error of DESIGN.md: a setting row that turned into a field (AD-27). It is a real <input> with the DOM
// focus, so a physical keyboard writes into it; the state of the field is in settingsNav.ts. The row only draws.
import { useEffect, useLayoutEffect, useRef, type ChangeEvent, type SyntheticEvent } from 'react';
import type { FieldText } from './textField';

export interface TextRowProps {
  /** The name of the field, under the text. */
  label: string;
  text: FieldText;
  /** The line of an error, in place of the name. */
  error: string | null;
  /** The show of the keyboard: a new one puts the DOM focus on the field again. */
  showId: number | null;
  /** A physical keyboard changed the value; `inserted` says that it typed a character. */
  onInput: (text: FieldText, inserted: boolean) => void;
  /** The caret moved: a click in the field, or a key of a physical keyboard. */
  onSelect: (text: FieldText) => void;
}

function textOf(input: HTMLInputElement): FieldText {
  return { value: input.value, start: input.selectionStart ?? input.value.length, end: input.selectionEnd ?? input.value.length };
}

export function TextRow({ label, text, error, showId, onInput, onSelect }: TextRowProps) {
  const field = useRef<HTMLInputElement>(null);

  // A press beside the field would take the DOM focus from it: the field keeps the focus until the keyboard closes.
  useEffect(() => {
    const keepFocus = (event: MouseEvent) => {
      if (event.target !== field.current) event.preventDefault();
    };
    window.addEventListener('mousedown', keepFocus);
    return () => window.removeEventListener('mousedown', keepFocus);
  }, []);

  useEffect(() => field.current?.focus(), [showId]);

  // The text of the keyboard and a refused character set the value by code, which moves the caret: put it back.
  useLayoutEffect(() => {
    const input = field.current;
    if (input && (input.selectionStart !== text.start || input.selectionEnd !== text.end)) input.setSelectionRange(text.start, text.end);
  }, [text]);

  const change = (event: ChangeEvent<HTMLInputElement>) => {
    const next = textOf(event.target);
    const inputType = (event.nativeEvent as InputEvent).inputType;
    onInput(next, inputType ? inputType.startsWith('insert') : next.value.length > text.value.length);
  };

  return (
    <li className={error ? 'setting-row text-field text-field--error' : 'setting-row text-field'}>
      {error && (
        <span className="material-symbols" aria-hidden="true">
          error
        </span>
      )}
      <span className="setting-row__text">
        <span className="setting-row__label text-field__line">
          <input
            ref={field}
            className="text-field__input"
            aria-label={label}
            aria-invalid={error !== null}
            autoFocus
            autoComplete="off"
            spellCheck={false}
            value={text.value}
            onChange={change}
            onSelect={(event: SyntheticEvent<HTMLInputElement>) => onSelect(textOf(event.currentTarget))}
            onKeyDown={(event) => {
              // Tab would move the DOM focus out of the field.
              if (event.key === 'Tab') event.preventDefault();
            }}
          />
          {/* The caret of DESIGN.md is 3 px: the text before it, not drawn, gives it its place. */}
          <span className="text-field__mirror" aria-hidden="true">
            {text.value.slice(0, text.end)}
            <span className="text-field__caret" />
          </span>
        </span>
        <span className="setting-row__sub" role={error ? 'alert' : undefined}>
          {error ?? label}
        </span>
      </span>
    </li>
  );
}
