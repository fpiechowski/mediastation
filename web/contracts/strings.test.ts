import { describe, expect, it } from 'vitest';
import { generate, loadDictionaries, STRINGS_DIR, validate, type Dictionaries } from '../scripts/strings.mjs';

const real = await loadDictionaries(STRINGS_DIR);

function copy(): Dictionaries {
  return structuredClone(real);
}

describe('the dictionaries of the Shell (E01-REQ-13)', () => {
  it('have the same keys and parameters', () => {
    expect(validate(real)).toEqual([]);
    expect(Object.keys(real.pl)).not.toEqual([]);
  });

  it('fail with the key when en has no text for it', () => {
    const broken = copy();
    delete broken.en['settings.saved'];

    expect(validate(broken)).toEqual(['strings.en.json: no text for the key "settings.saved"']);
  });

  it('fail with the key when the parameters differ', () => {
    const broken = copy();
    broken.en['dialog.hide.body'] = '{title} runs in the background.';

    expect(validate(broken)).toEqual(['the key "dialog.hide.body" has different parameters: pl {name}; en {title}']);
  });

  it('give types for the keys and their parameters', () => {
    const ts = generate(real);

    expect(ts).toContain("| 'header.settings'");
    expect(ts).toContain("'settings.closeFailed': { name: string };");
    expect(ts).toContain(`'header.settings': "Settings",`);
  });
});
