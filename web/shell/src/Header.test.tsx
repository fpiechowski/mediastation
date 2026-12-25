import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import { Header } from './Header';
import before from '../../../tests/fixtures/home-before-1.1/header.html?raw';
import type { UpdateSnapshot } from './updateButton';

describe('Header', () => {
  const html = renderToStaticMarkup(<Header userName="Ola" now={new Date(2026, 9, 26, 21, 7)} />);

  it('pokazuje logo, powitanie, inicjał i zegar', () => {
    expect(html).toContain('MediaStation');
    expect(html).toContain('Dobry wieczór, Ola');
    expect(html).toContain('>O<');
    expect(html).toContain('>21:07<');
    expect(html).toContain('header__update-slot');
  });

  it('jest dekoracją bez fokusu', () => {
    expect(html).not.toMatch(/tabindex|<button|<a /);
    expect(html).not.toContain('focus');
  });
});

describe('Header with the hour format of Windows (E01-REQ-13)', () => {
  it.each([
    [undefined, '21:07'],
    ['h24', '21:07'],
    ['h12', '9:07 PM'],
  ] as const)('shows the clock of %s, in each language', (clock, expected) => {
    for (const language of ['pl', 'en'] as const) {
      const html = renderToStaticMarkup(<Header userName="Ola" now={new Date(2026, 9, 26, 21, 7)} clock={clock} language={language} />);
      expect(html).toContain(`<time class="clock">${expected}</time>`);
    }
  });
});

describe('Header without a name (AD-24)', () => {
  it('shows only the time of day, with no comma and no avatar', () => {
    const html = renderToStaticMarkup(<Header userName="" now={new Date(2026, 9, 26, 21, 7)} />);
    expect(html).toContain('<span class="greeting">Dobry wieczór</span>');
    expect(html).not.toContain('avatar');
  });
});

describe('Header of the home from before the change (E01-REQ-02, OKR-5)', () => {
  // The fixture was captured on the code before the change. The test of the migration (ConfigLoader) checks that the name in it is the migrated name.
  // Ticket 1.5 adds the settings button; the rest of the header stays as it was.
  it('is the same HTML, but for the settings button, when the name comes as a property', () => {
    const userName = /Dobry wieczór, ([^<]+)</.exec(before)?.[1] ?? '';
    expect(userName).not.toBe('');
    const html = renderToStaticMarkup(<Header userName={userName} now={new Date(2026, 9, 26, 21, 7)} />);
    const button = /<span class="settings-button">.*<\/span><\/span>(?=<time)/;
    expect(html).toMatch(button);
    expect(html.replace(button, '')).toBe(before.trim());
  });
});

describe('Header with an update offer', () => {
  const now = new Date(2026, 9, 26, 21, 7);
  const offer = (phase: UpdateSnapshot['phase'], version = '1.4.0'): UpdateSnapshot => ({ available: true, version, phase });
  const render = (update: UpdateSnapshot, focused = false) => renderToStaticMarkup(<Header userName="Ola" now={now} update={update} focused={focused} />);

  it('has no button and no status line without an offer', () => {
    const html = render({ available: false, version: null, phase: 'idle' });
    expect(html).not.toContain('update-button');
    expect(html).not.toContain('update-status');
    expect(html).toContain('<span class="header__update-slot"></span>');
  });

  it('an offer: the button in the slot with an icon and a label, the version line, no focus', () => {
    const html = render(offer('idle'));
    expect(html).toMatch(/<span class="header__update-slot"><span class="update-button update-button--idle">/);
    expect(html).toContain('>download<');
    expect(html).toContain('>Zaktualizuj<');
    expect(html).toContain('<p class="update-status">Nowa wersja 1.4.0</p>');
    expect(html).not.toContain('update-button--focused');
    expect(html).not.toMatch(/tabindex|<button|<a /);
  });

  it('the focus draws the focus-pill (update-button--focused)', () => {
    expect(render(offer('idle'), true)).toContain('class="update-button update-button--idle update-button--focused"');
  });

  it('downloading and applying: the progress_activity icon and the labels of DESIGN.md', () => {
    const downloading = render(offer('downloading'));
    expect(downloading).toContain('>progress_activity<');
    expect(downloading).toContain('>Pobieram aktualizację…<');
    const applying = render(offer('applying'));
    expect(applying).toContain('>Uruchamiam nową wersję…<');
    expect(applying).toContain('Nowa wersja 1.4.0');
  });

  it('failed: the error icon, the retry label and the error line', () => {
    const html = render(offer('failed'));
    expect(html).toContain('update-button--failed');
    expect(html).toContain('>error<');
    expect(html).toContain('>Zaktualizuj<');
    expect(html).toContain('Nie udało się pobrać aktualizacji. Wciśnij OK, żeby spróbować jeszcze raz.');
  });
});
