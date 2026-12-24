import { describe, expect, it } from 'vitest';
import { text } from './text';

describe('text (E01-REQ-13)', () => {
  it('takes the text of the language and fills its places', () => {
    expect(text('pl', 'header.settings')).toBe('Ustawienia');
    expect(text('en', 'header.settings')).toBe('Settings');
    expect(text('en', 'settings.closeFailed', { name: 'Netflix' })).toBe('Could not close Netflix. Try again.');
  });

  // The directives below are the test: `npm run typecheck` fails when one of these lines gets no error.
  it('does not compile with a key that the dictionaries do not have, or with a missing value', () => {
    const wrong = () => {
      // @ts-expect-error: no such key.
      text('pl', 'header.noSuchKey');
      // @ts-expect-error: the value of {name} is missing.
      text('pl', 'settings.closeFailed');
    };
    expect(wrong).toBeTypeOf('function');
  });
});
