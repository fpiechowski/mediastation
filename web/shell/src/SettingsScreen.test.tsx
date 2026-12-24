import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import type { ShellSettings } from '../../contracts/generated/shell-settings';
import { SettingsScreen } from './SettingsScreen';
import { initialSettingsNav, openSettings, type SettingsNav, type TextEdit } from './settingsNav';
import { textAtEnd } from './textField';

const values: ShellSettings = {
  rev: 1,
  language: 'pl',
  tiles: [
    { appId: 'netflix', category: 'video', kind: 'service', title: 'Netflix', hidden: false },
    { appId: 'plex', category: 'video', kind: 'program', title: 'Plex', hidden: true },
    { appId: 'moonlight', category: 'game', kind: 'moonlightApp', title: 'Moonlight', hidden: false },
  ],
  userName: '',
};

const open = openSettings(initialSettingsNav);
const nav = (extra: Partial<SettingsNav>): SettingsNav => ({ ...open, ...extra });

const render = (state: SettingsNav, options: { language?: 'pl' | 'en'; shellOsk?: boolean; values?: ShellSettings } = {}) =>
  renderToStaticMarkup(
    <SettingsScreen
      language={options.language ?? 'pl'}
      values={options.values ?? values}
      nav={state}
      shellOsk={options.shellOsk ?? false}
      now={new Date(2026, 9, 26, 21, 7)}
    />,
  );

/** The text of the elements of one class, in order. */
const texts = (html: string, className: string): string[] =>
  [...html.matchAll(new RegExp(`class="${className}"[^>]*>([^<]+)<`, 'g'))].map((match) => match[1]!);

describe('section list with the tile list (E01-REQ-09)', () => {
  const html = render(open);

  it('shows the title, the clock, the sections and the tiles by tab', () => {
    expect(html).toContain('<h1 class="settings__title">Ustawienia</h1>');
    expect(html).toContain('>21:07<');
    expect(html).toContain('section section--active section--focused');
    expect(html).toContain('Kafelki');
    expect(html).toContain('Ekran główny');
    expect(texts(html, 'setting-group')).toEqual(['Video', 'Game']);
    expect(texts(html, 'setting-row__label')).toEqual(['Netflix', 'Plex', 'Moonlight']);
    expect(texts(html, 'setting-row__sub')).toEqual(['Serwis sterowany strzałkami', 'Program Windows', 'Cała aplikacja Moonlight']);
    expect(texts(html, 'setting-row__value')).toEqual(['Widoczny', 'Ukryty', 'Widoczny']);
    expect(html).not.toContain('setting-row--focused');
    expect(html).not.toMatch(/tabindex|<button|<a /);
  });

  it('draws one focus: on the row in the pane, with the section still active', () => {
    const inPane = render(nav({ view: 'pane', row: 'plex' }));
    expect(inPane).not.toContain('section--focused');
    expect(inPane).toContain('section section--active');
    expect(inPane.match(/setting-row--focused/g)).toHaveLength(1);
    expect(inPane).toMatch(/setting-row--focused">.*?setting-row__label">Plex</);
  });

  it('the section "Home screen" has no pane', () => {
    expect(render(nav({ section: 'home' }))).not.toContain('class="pane');
  });
});

describe('tile page and dialog (E01-REQ-10)', () => {
  it('shows the tile title, three rows, a switch that is on and the place of the tile in its tab', () => {
    const html = render(nav({ view: 'tile', row: 'netflix' }));
    expect(html).toContain('<h1 class="settings__title">Netflix</h1>');
    expect(html).toContain('class="pane pane--wide"');
    expect(html).not.toContain('class="sections"');
    expect(texts(html, 'setting-row__label')).toEqual(['Pokazuj na ekranie głównym', 'Nazwa', 'Zmień kolejność']);
    expect(texts(html, 'setting-row__value')).toEqual(['Włączone', 'Netflix', '1 z 2 w zakładce Video']);
    expect(html).toContain('class="switch switch--on"');
    expect(html).toContain('chevron_right');
    expect(html.match(/setting-row--focused/g)).toHaveLength(1);
    expect(html).toMatch(/setting-row--focused">.*?setting-row__label">Pokazuj na ekranie głównym</);
  });

  it('draws the focus on the row "Change the order", with the place of the second tile', () => {
    const html = render(nav({ view: 'tile', row: 'plex', pageRow: 'order' }));
    expect(texts(html, 'setting-row__value')).toEqual(['Wyłączone', 'Plex', '2 z 2 w zakładce Video']);
    expect(html.match(/setting-row--focused/g)).toHaveLength(1);
    expect(html).toMatch(/setting-row--focused">.*?setting-row__label">Zmień kolejność</);
  });

  it('shows the value of the change that waits', () => {
    const hide = { change: { kind: 'setTileHidden' as const, appId: 'netflix', hidden: true }, quiet: false };
    const html = render(nav({ view: 'tile', row: 'netflix', pending: { s1: hide } }));
    expect(texts(html, 'setting-row__value')).toEqual(['Wyłączone', 'Netflix', '1 z 2 w zakładce Video']);
    expect(html).toContain('class="switch"');
  });

  it('shows the dialog with the name, "Cancel" first, and no focus under it', () => {
    const html = render(nav({ view: 'tile', row: 'netflix', dialog: { appId: 'netflix', button: 'cancel' } }));
    expect(html).toContain('role="dialog"');
    expect(html).toContain('Ukryć kafelek?');
    expect(html).toContain('Netflix działa w tle. Ukrycie ją zamknie.');
    expect(html).toMatch(/dialog__button dialog__button--focused">Anuluj<\/li><li class="dialog__button">Ukryj kafelek</);
    expect(html).not.toContain('setting-row--focused');
  });

  it('draws no focus while the on-screen keyboard has it', () => {
    for (const state of [open, nav({ view: 'tile', row: 'netflix', dialog: { appId: 'netflix', button: 'confirm' } })]) {
      expect(render(state, { shellOsk: true })).not.toContain('--focused');
    }
  });
});

describe('the move mode (E01-REQ-10)', () => {
  const moving = nav({ view: 'pane', row: 'netflix', move: { category: 'video', appIds: ['plex', 'netflix'] } });

  it('shows the hint, only the tab of the tile and the lifted row with its place', () => {
    const html = render(moving);
    expect(html).toContain('<p class="pane-note">Góra i Dół przesuwają. OK odkłada. Wstecz cofa.</p>');
    expect(html).toContain('section section--active');
    expect(html).not.toContain('section--focused');
    expect(texts(html, 'setting-group')).toEqual(['Video']);
    expect(texts(html, 'setting-row__label')).toEqual(['Plex', 'Netflix']);
    expect(texts(html, 'setting-row__value')).toEqual(['Ukryty', 'Miejsce 2 z 2']);
    expect(html.match(/setting-row--focused/g)).toHaveLength(1);
    expect(html).toMatch(/setting-row setting-row--focused setting-row--moving"><span class="material-symbols" aria-hidden="true">swap_vert</);
    expect(html).not.toContain('chevron_right');
  });

  it('draws no focus while the on-screen keyboard has it', () => {
    const html = render(moving, { shellOsk: true });
    expect(html).not.toContain('--focused');
    expect(html).not.toContain('--moving');
  });

  it('keeps the order that waits for its result in the list and on the tile page', () => {
    const change = { kind: 'setTileOrder' as const, category: 'video' as const, appIds: ['plex', 'netflix'] };
    const pending = { s1: { change, quiet: false } };
    expect(texts(render(nav({ view: 'pane', row: 'netflix', pending })), 'setting-row__label')).toEqual(['Plex', 'Netflix', 'Moonlight']);
    expect(texts(render(nav({ view: 'tile', row: 'netflix', pageRow: 'order', pending })), 'setting-row__value')).toEqual([
      'Włączone',
      'Netflix',
      '2 z 2 w zakładce Video',
    ]);
  });
});

describe('the line of the save (E01-REQ-18)', () => {
  it('says saved, the failed write and the failed close', () => {
    expect(render(open)).not.toContain('settings-status');
    expect(texts(render(nav({ notice: { changeId: 's1', kind: 'saved' } })), 'update-status settings-status')).toEqual(['Zapisano']);
    expect(texts(render(nav({ notice: { changeId: 's1', kind: 'saveFailed' } })), 'update-status settings-status')).toEqual([
      'Nie udało się zapisać. Spróbuj jeszcze raz.',
    ]);
    expect(render(nav({ notice: { changeId: 's1', kind: 'closeFailed', name: 'Netflix' } }))).toContain('Netflix');
  });
});

describe('language (E01-REQ-13)', () => {
  it('takes every text from the English dictionary', () => {
    const screens = [
      render(open, { language: 'en' }),
      render(nav({ view: 'tile', row: 'netflix', dialog: { appId: 'netflix', button: 'cancel' }, notice: { changeId: 's1', kind: 'saved' } }), {
        language: 'en',
      }),
      render(nav({ view: 'pane', row: 'netflix', move: { category: 'video', appIds: ['netflix', 'plex'] } }), { language: 'en' }),
    ].join('');
    for (const expected of [
      'Settings',
      'Tiles',
      'Home screen',
      'Shown',
      'Hidden',
      'Show on the home screen',
      'Hide the tile?',
      'Cancel',
      'Saved',
      'Change the order',
      '1 of 2 in the Video tab',
      'Up and Down move the tile. OK puts it down. Back cancels.',
      'Position 1 of 2',
    ]) {
      expect(screens).toContain(expected);
    }
    expect(screens).not.toMatch(/[ąćęłńóśźż]/i);
  });
});

describe('the general section and the text field (E01-REQ-09, E01-REQ-12, INV-2)', () => {
  const general = (extra: Partial<SettingsNav> = {}) => nav({ section: 'general', view: 'pane', ...extra });
  const edit = (field: 'userName' | 'tileTitle', value: string, error: TextEdit['error'] = null): TextEdit => ({
    field,
    appId: field === 'tileTitle' ? 'netflix' : null,
    showId: 4,
    text: textAtEnd(value),
    error,
    changeId: null,
    typed: false,
  });
  const screens = (language: 'pl' | 'en') => ({
    noName: render(general(), { language }),
    named: render(general(), { language, values: { ...values, userName: 'Ala' } }),
    field: render(general({ edit: edit('userName', 'Ala') }), { language }),
    tooLong: render(general({ edit: edit('userName', 'Ala', 'tooLong') }), { language }),
    failed: render(nav({ view: 'tile', row: 'netflix', pageRow: 'name', edit: edit('tileTitle', 'Kino', 'saveFailed') }), { language }),
  });

  it('lists "General" between the tiles and the home screen, with one row for the name', () => {
    const { noName, named } = screens('pl');
    expect(noName.indexOf('>grid_view<')).toBeLessThan(noName.indexOf('>tune<'));
    expect(noName.indexOf('>tune<')).toBeLessThan(noName.indexOf('>arrow_back<'));
    expect(noName).toContain('Ogólne');
    expect(texts(noName, 'setting-row__label')).toEqual(['Imię w powitaniu']);
    expect(texts(noName, 'setting-row__value')).toEqual(['Bez imienia']);
    expect(noName.match(/setting-row--focused/g)).toHaveLength(1);
    expect(texts(named, 'setting-row__value')).toEqual(['Ala']);
  });

  it('turns the row into a field, with no other focus', () => {
    const { field } = screens('pl');
    expect(field).toContain('class="setting-row text-field"');
    expect(field).toMatch(/<input class="text-field__input" aria-label="Imię w powitaniu"[^>]*value="Ala"/);
    expect(field).not.toContain('--focused');
  });

  it('shows the errors in both languages, also on the name row of the tile page', () => {
    expect(screens('pl').tooLong).toContain('role="alert">Tekst jest za długi. Usuń kilka znaków.<');
    expect(screens('en').tooLong).toContain('role="alert">The text is too long. Delete some characters.<');
    expect(screens('pl').failed).toContain('role="alert">Nie udało się zapisać. Spróbuj jeszcze raz.<');
    expect(screens('en').failed).toContain('role="alert">Could not save. Try again.<');
    expect(screens('pl').failed).toContain('value="Kino"');
    expect(texts(screens('pl').failed, 'setting-row__label')).toEqual(['Pokazuj na ekranie głównym', 'Zmień kolejność']);
    expect(screens('pl').failed).not.toContain('--focused');
  });

  it('takes the texts of the general section from the English dictionary', () => {
    const { noName, field } = screens('en');
    for (const expected of ['General', 'Name in the greeting', 'No name']) expect(noName + field).toContain(expected);
    expect(noName + field).not.toMatch(/[ąćęłńóśźż]/i);
  });
});
