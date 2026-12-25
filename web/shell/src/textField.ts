// The text of a field of the Shell (AD-27) with no DOM and no React: the value of the <input>, its selection and the edits of the keyboard.
import type { OskTextField } from '../../contracts/generated/open-text-field';

/** The most text elements that a field takes; Core checks the same limits (`TextFieldRules`). */
export const TEXT_LIMITS: Record<OskTextField, number> = { userName: 20, tileTitle: 40, siteAddress: 2048 };

const segmenter = new Intl.Segmenter();

/** The text elements (grapheme clusters) of `value`: the unit of the limit and of "delete". */
export function textElements(value: string): string[] {
  return Array.from(segmenter.segment(value), (part) => part.segment);
}

export interface FieldText {
  value: string;
  /** The selection as the <input> has it, in UTF-16 units; `start === end` is the caret. */
  start: number;
  end: number;
}

/** A field as it opens: the caret stands at the end. */
export function textAtEnd(value: string): FieldText {
  return { value, start: value.length, end: value.length };
}

/** Whether `next` may replace `field`: it is within the limit, or it does not make a text that is past it longer. */
export function withinLimit(field: FieldText, next: FieldText, limit: number): boolean {
  const length = textElements(next.value).length;
  return length <= limit || length <= textElements(field.value).length;
}

/** `text` in place of the selection; the field as it was when the result is past the limit. */
export function insertText(field: FieldText, text: string, limit: number): FieldText {
  const caret = field.start + text.length;
  const next = { value: field.value.slice(0, field.start) + text + field.value.slice(field.end), start: caret, end: caret };
  return withinLimit(field, next, limit) ? next : field;
}

/** "Delete": the selection, or else the text element before the caret. */
export function deleteBackward(field: FieldText): FieldText {
  if (field.start !== field.end) {
    return { value: field.value.slice(0, field.start) + field.value.slice(field.end), start: field.start, end: field.start };
  }
  const last = textElements(field.value.slice(0, field.start)).pop();
  if (last === undefined) return field;
  const start = field.start - last.length;
  return { value: field.value.slice(0, start) + field.value.slice(field.end), start, end: start };
}
