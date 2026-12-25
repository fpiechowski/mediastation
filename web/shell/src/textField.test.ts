import { describe, expect, it } from 'vitest';
import { deleteBackward, insertText, TEXT_LIMITS, textAtEnd, textElements, withinLimit, type FieldText } from './textField';

const at = (value: string, start: number, end: number = start): FieldText => ({ value, start, end });
// One text element each: a family of four code points joined, and a letter with a combining accent.
const FAMILY = '\u{1F468}‍\u{1F469}‍\u{1F467}‍\u{1F466}';
const ACCENT = 'é';

describe('textField (E01-REQ-12)', () => {
  it('opens with the caret at the end', () => {
    expect(textAtEnd('Ala')).toEqual(at('Ala', 3));
    expect(textAtEnd('')).toEqual(at('', 0));
  });

  it('takes the limits of Core', () => {
    expect(TEXT_LIMITS).toEqual({ userName: 20, tileTitle: 40, siteAddress: 2048 });
  });

  it('inserts at the caret and in place of the selection', () => {
    expect(insertText(at('ac', 1), 'b', 20)).toEqual(at('abc', 2));
    expect(insertText(at('abc', 0, 2), 'x', 20)).toEqual(at('xc', 1));
  });

  it('keeps the text when a character goes past the limit, counted in text elements', () => {
    const full = textAtEnd('a'.repeat(20));
    expect(insertText(full, 'b', 20)).toBe(full);
    const families = textAtEnd(FAMILY.repeat(19));
    expect(textElements(insertText(families, FAMILY, 20).value)).toHaveLength(20);
    const fullFamilies = textAtEnd(FAMILY.repeat(20));
    expect(insertText(fullFamilies, 'a', 20)).toBe(fullFamilies);
  });

  it('lets a text that is already past the limit get shorter, not longer', () => {
    const long = textAtEnd('a'.repeat(25));
    expect(withinLimit(long, textAtEnd('a'.repeat(24)), 20)).toBe(true);
    expect(withinLimit(long, textAtEnd('a'.repeat(26)), 20)).toBe(false);
    expect(insertText(at(long.value, 0, 2), 'b', 20).value).toBe(`b${'a'.repeat(23)}`);
  });

  it('deletes one text element before the caret, or the selection', () => {
    expect(deleteBackward(at('abc', 2))).toEqual(at('ac', 1));
    expect(deleteBackward(textAtEnd(`a${FAMILY}`))).toEqual(at('a', 1));
    expect(deleteBackward(textAtEnd(`a${ACCENT}`))).toEqual(at('a', 1));
    expect(deleteBackward(at('abcd', 1, 3))).toEqual(at('ad', 1));
    const empty = at('abc', 0);
    expect(deleteBackward(empty)).toBe(empty);
  });

  it('writes "b" after "a", a delete and "b" at the caret', () => {
    const typed = insertText(deleteBackward(insertText(textAtEnd(''), 'a', 20)), 'b', 20);
    expect(typed).toEqual(at('b', 1));
  });
});
