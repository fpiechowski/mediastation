import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import type { ShellSettings } from '../../contracts/generated/shell-settings';
import { SettingsScreen } from './SettingsScreen';
import { initialSettingsNav, openSettings, type SettingsNav, type TextEdit } from './settingsNav';
import { textAtEnd } from './textField';

const values: ShellSettings = {
  rev: 1,
  language: 'pl',
  languageChoice: 'pl', windowsLanguage: 'pl', clock: 'h24', autostart: { enabled: true, problem: null },
  tiles: [
    { appId: 'netflix', category: 'video', kind: 'service', title: 'Netflix', hidden: false, url: null, own: false, programName: null, elevated: false },
    { appId: 'plex', category: 'video', kind: 'program', title: 'Plex', hidden: true, url: null, own: false, programName: null, elevated: false },
    { appId: 'moonlight', category: 'game', kind: 'moonlightApp', title: 'Moonlight', hidden: false, url: null, own: false, programName: null, elevated: false },
  ],
  userName: '',
  remote: [],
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
    expect(texts(html, 'setting-row__label')).toEqual(['Dodaj kafelek', 'Netflix', 'Plex', 'Moonlight']);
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

describe('a website tile (ticket 2.1)', () => {
  const site: ShellSettings = { ...values, tiles: [{ appId: 'site-0a1b2c3d', category: 'video', kind: 'website', title: 'Kino', hidden: false, url: null, own: true, programName: null, elevated: false }] };

  it.each([
    ['pl', 'Strona WWW'],
    ['en', 'Website'],
  ] as const)('has its own word in %s and the icon "language"', (language, word) => {
    const html = render(open, { language, values: site });

    expect(texts(html, 'setting-row__sub')).toEqual([word]);
    expect(html).toContain('>language</span>');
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
    const html = render(nav({ view: 'tile', row: 'netflix', dialog: { kind: 'hide', appId: 'netflix', button: 'cancel' } }));
    expect(html).toContain('role="dialog"');
    expect(html).toContain('Ukryć kafelek?');
    expect(html).toContain('Netflix działa w tle. Ukrycie ją zamknie.');
    expect(html).toMatch(/dialog__button dialog__button--focused">Anuluj<\/li><li class="dialog__button">Ukryj kafelek</);
    expect(html).not.toContain('setting-row--focused');
  });

  it('draws no focus while the on-screen keyboard has it', () => {
    for (const state of [open, nav({ view: 'tile', row: 'netflix', dialog: { kind: 'hide', appId: 'netflix', button: 'confirm' } })]) {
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
    expect(texts(render(nav({ view: 'pane', row: 'netflix', pending })), 'setting-row__label')).toEqual(['Dodaj kafelek', 'Plex', 'Netflix', 'Moonlight']);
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
      render(nav({ view: 'tile', row: 'netflix', dialog: { kind: 'hide', appId: 'netflix', button: 'cancel' }, notice: { changeId: 's1', kind: 'saved' } }), {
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

describe('the subpage of a new tile and the form of a website (E02-REQ-01, E02-REQ-02, E02-REQ-12)', () => {
  const form = { url: null, ownName: null, suggestedName: null, category: 'video', row: 'address', knownService: null, consents: [], changeId: null } as const;
  const filled = { ...form, url: 'https://example.com', suggestedName: 'example.com', row: 'add' } as const;

  it('offers "Windows app" and "Website" on the subpage of a new tile, with one focus', () => {
    const html = render(nav({ view: 'addKind' }));
    expect(html).toContain('<h1 class="settings__title">Dodaj kafelek</h1>');
    expect(texts(html, 'setting-row__label')).toEqual(['Program Windows', 'Strona WWW', 'Gra z Moonlight']);
    expect(html.match(/--focused/g)).toHaveLength(1);
    expect(html).toMatch(/setting-row--focused">.*?Program Windows/);
    expect(render(nav({ view: 'addKind', kindRow: 'website' }))).toMatch(/setting-row--focused">.*?Strona WWW/);
  });

  it('draws the empty form with the cursor note and "Add a tile", but not under its open address field', () => {
    const edit: TextEdit = { field: 'siteAddress', appId: null, showId: 4, text: textAtEnd(''), error: null, changeId: null, typed: false, accepted: null };
    const closed = render(nav({ view: 'website', form }));
    expect(closed).toContain('Stronę obsługujesz kursorem');
    expect(closed).toContain('class="form-button"');
    expect(texts(closed, 'setting-row__value')).toEqual(['—', 'Video']);

    const html = render(nav({ view: 'website', form, edit }));
    expect(html).toContain('<h1 class="settings__title">Nowa strona WWW</h1>');
    expect(texts(html, 'setting-row__value')).toEqual(['—', 'Video']);
    expect(html).not.toContain('form-button');
    expect(html).not.toContain('pane-note');
  });

  it('draws the address, the suggested name, the cursor note and "Add a tile" after the first address', () => {
    const html = render(nav({ view: 'website', form: filled }));
    expect(texts(html, 'setting-row__value')).toEqual(['https://example.com', 'example.com', 'Video']);
    expect(html).toContain('Stronę obsługujesz kursorem');
    expect(html).toContain('form-button form-button--focused');
    expect(html.match(/--focused/g)).toHaveLength(1);
  });

  it('shows the error of a refused address in place of its name', () => {
    const edit: TextEdit = { field: 'siteAddress', appId: null, showId: 4, text: textAtEnd('example com'), error: 'invalidAddress', changeId: null, typed: false, accepted: null };
    expect(render(nav({ view: 'website', form, edit }))).toContain('To nie wygląda na adres. Przykład: przyklad.pl');
    expect(render(nav({ view: 'website', form, edit }), { language: 'en' })).toContain('This does not look like an address. Example: example.com');
  });

  it('asks about a built-in tile with the three answers, and offers the tabs', () => {
    const known = render(nav({ view: 'website', form: filled, dialog: { kind: 'knownService', appId: 'netflix', option: 'show' } }));
    expect(known).toContain('Ten serwis ma już wbudowany kafelek');
    expect(known).toContain('Pokaż wbudowany kafelek');
    expect(known).toContain('Dodaj stronę mimo to');
    expect(known).toContain('Anuluj');
    const tabs = render(nav({ view: 'website', form: filled, dialog: { kind: 'tab', option: 'audio' } }), { language: 'en' });
    expect(tabs).toContain('>Tab</h2>');
    expect(tabs).not.toMatch(/[ąćęłńóśźż]/i);
  });

  it('gives a website its address on its page', () => {
    const site = { appId: 'site-0a1b2c3d', category: 'video', kind: 'website', title: 'Kino', hidden: false, url: 'https://example.com', own: true, programName: null, elevated: false } as const;
    const html = render(nav({ view: 'tile', row: site.appId, pageRow: 'address' }), { values: { ...values, tiles: [site] } });
    expect(texts(html, 'setting-row__label')).toEqual(['Pokazuj na ekranie głównym', 'Nazwa', 'Zakładka', 'Zmień kolejność', 'Adres strony', 'Usuń kafelek']);
    expect(texts(html, 'setting-row__value')).toContain('https://example.com');
    expect(html).toMatch(/setting-row--focused">.*?Adres strony/);
  });

  it('turns the address row of a website page into its field', () => {
    const site = { appId: 'site-0a1b2c3d', category: 'video', kind: 'website', title: 'Kino', hidden: false, url: 'https://example.com', own: true, programName: null, elevated: false } as const;
    const edit: TextEdit = { field: 'siteAddress', appId: site.appId, showId: 4, text: textAtEnd(site.url), error: null, changeId: null, typed: false, accepted: null };
    const html = render(nav({ view: 'tile', row: site.appId, pageRow: 'address', edit }), { values: { ...values, tiles: [site] } });
    expect(html).toContain('text-field__input');
    expect(html).toContain('https://example.com');
    expect(texts(html, 'setting-row__label')).toEqual(['Pokazuj na ekranie głównym', 'Nazwa', 'Zakładka', 'Zmień kolejność', 'Usuń kafelek']);
  });
});

describe('the tab and the removal of an own tile (E02-REQ-12, E02-REQ-13)', () => {
  const site = { appId: 'site-0a1b2c3d', category: 'video', kind: 'website', title: 'Kino', hidden: false, url: 'https://example.com', own: true, programName: null, elevated: false } as const;
  const program = { appId: 'program-0a1b2c3d', category: 'audio', kind: 'program', title: 'Radio', hidden: false, url: null, own: true, programName: 'Radio', elevated: false } as const;
  const own: ShellSettings = { ...values, tiles: [...values.tiles, site, program] };
  const page = (row: string, extra: Partial<SettingsNav> = {}) => render(nav({ view: 'tile', row, ...extra }), { values: own });

  it('a tile from apps.json has neither row', () => {
    const labels = texts(page('netflix'), 'setting-row__label');
    expect(labels).toEqual(['Pokazuj na ekranie głównym', 'Nazwa', 'Zmień kolejność']);
  });

  it('the row of the tab shows the choice that waits for its result', () => {
    const pending = { s1: { change: { kind: 'setTileCategory', appId: site.appId, category: 'audio' }, quiet: false } } as const;
    expect(texts(page(site.appId), 'setting-row__value')).not.toContain('Audio');
    expect(texts(page(site.appId, { pending }), 'setting-row__value')).toContain('Audio');
  });

  it('an own program has both rows, the row of its program and no address', () => {
    expect(texts(page(program.appId), 'setting-row__label')).toEqual(['Pokazuj na ekranie głównym', 'Nazwa', 'Zakładka', 'Zmień kolejność', 'Program', 'Usuń kafelek']);
    expect(texts(page(program.appId), 'setting-row__value')).toContain('Audio');
  });

  it.each([
    ['pl', 'Usunąć kafelek?', 'Zniknie też zalogowanie na tej stronie.', ['Anuluj', 'Usuń kafelek']],
    ['en', 'Remove the tile?', 'You will also be signed out of this website.', ['Cancel', 'Remove the tile']],
  ] as const)('asks before the removal in %s, with the focus on the first answer', (language, title, body, options) => {
    const html = render(nav({ view: 'tile', row: site.appId, pageRow: 'remove', dialog: { kind: 'remove', appId: site.appId, button: 'cancel' } }), { language, values: own });
    expect(texts(html, 'dialog__title')).toEqual([title]);
    expect(texts(html, 'dialog__body')).toEqual([body]);
    expect(texts(html, 'dialog__button dialog__button--focused')).toEqual([options[0]]);
    expect(texts(html, 'dialog__button')).toEqual([options[1]]);
  });

  it('says nothing about a sign-in for a program', () => {
    const html = page(program.appId, { dialog: { kind: 'remove', appId: program.appId, button: 'cancel' } });
    expect(texts(html, 'dialog__title')).toEqual(['Usunąć kafelek?']);
    expect(html).not.toContain('dialog__body');
  });

  it('marks the tab of the tile in the list of the tabs', () => {
    const html = page(program.appId, { pageRow: 'tab', dialog: { kind: 'tab', option: 'game', appId: program.appId } });
    expect(texts(html, 'dialog__title')).toEqual(['Zakładka']);
    expect(html).toMatch(/aria-current="true"[^>]*>Audio<span/);
    expect(texts(html, 'dialog__button dialog__button--focused')).toEqual(['Game']);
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
    accepted: null,
  });
  const screens = (language: 'pl' | 'en') => ({
    noName: render(general(), { language }),
    named: render(general(), { language, values: { ...values, userName: 'Ala' } }),
    field: render(general({ edit: edit('userName', 'Ala') }), { language }),
    tooLong: render(general({ edit: edit('userName', 'Ala', 'tooLong') }), { language }),
    failed: render(nav({ view: 'tile', row: 'netflix', pageRow: 'name', edit: edit('tileTitle', 'Kino', 'saveFailed') }), { language }),
  });

  it('lists "General" between the tiles and the home screen, with three rows', () => {
    const { noName, named } = screens('pl');
    expect(noName.indexOf('>grid_view<')).toBeLessThan(noName.indexOf('>tune<'));
    expect(noName.indexOf('>tune<')).toBeLessThan(noName.indexOf('>arrow_back<'));
    expect(noName).toContain('Ogólne');
    expect(texts(noName, 'setting-row__label')).toEqual(['Język', 'Imię w powitaniu', 'Uruchamiaj razem z Windows']);
    expect(texts(noName, 'setting-row__value')).toEqual(['Polski', 'Bez imienia', 'Włączone']);
    expect(noName.match(/setting-row--focused/g)).toHaveLength(1);
    expect(texts(named, 'setting-row__value')).toEqual(['Polski', 'Ala', 'Włączone']);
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

describe('the language and the start with Windows (E01-REQ-11, E01-REQ-13)', () => {
  const general = (extra: Partial<SettingsNav> = {}) => nav({ section: 'general', view: 'pane', ...extra });
  const autostart = (enabled: boolean | null, problem: ShellSettings['autostart']['problem']): ShellSettings => ({
    ...values,
    autostart: { enabled, problem },
  });

  it('names the choice "as Windows" with the language of Windows', () => {
    const auto: ShellSettings = { ...values, languageChoice: 'auto' };
    expect(texts(render(general(), { values: auto }), 'setting-row__value')[0]).toBe('Jak w Windows (polski)');
    expect(texts(render(general(), { values: { ...auto, language: 'en', windowsLanguage: 'en' }, language: 'en' }), 'setting-row__value')[0]).toBe(
      'Same as Windows (English)',
    );
  });

  it('shows the list of the languages with the focus, the mark on the current choice and no focus under it', () => {
    const html = render(general({ dialog: { kind: 'language', option: 'en' } }));
    expect(html).toContain('role="dialog"');
    expect(html).toContain('class="dialog__title">Język<');
    expect(html).not.toContain('dialog__body');
    expect(html).toContain('>Jak w Windows (polski)</li>');
    expect(html).toMatch(/aria-current="true">Polski<span class="material-symbols dialog__check" aria-hidden="true">check<\/span><\/li>/);
    expect(html).toContain('<li class="dialog__button dialog__button--focused">English</li>');
    expect(html.match(/dialog__check/g)).toHaveLength(1);
    expect(html).not.toContain('setting-row--focused');
    expect(render(general({ dialog: { kind: 'language', option: 'en' } }), { shellOsk: true })).not.toContain('--focused');
  });

  it('shows the value that waits for its result', () => {
    const pending = {
      s1: { change: { kind: 'setLanguage', language: 'en' }, quiet: false },
      s2: { change: { kind: 'setAutostart', enabled: false }, quiet: false },
    } as const;
    const html = render(general({ pending }));
    expect(texts(html, 'setting-row__value')).toEqual(['English', 'Bez imienia', 'Wyłączone']);
    expect(html).toContain('class="switch"');
  });

  it('draws the start with Windows as a switch with its word', () => {
    const html = render(general({ generalRow: 'autostart' }));
    expect(html).toContain('class="switch switch--on"');
    expect(html).toMatch(/setting-row--focused">.*?setting-row__label">Uruchamiaj razem z Windows</);
    expect(html).not.toContain('setting-row--disabled');
  });

  it.each([
    [false, 'taskUnavailable', 'Wyłączone', true],
    [null, 'unreadable', 'Nieznane', true],
    [true, 'changeRefused', 'Włączone', false],
  ] as const)('gives the reason in the second line for %s %s', (enabled, problem, word, inactive) => {
    for (const language of ['pl', 'en'] as const) {
      const html = render(general({ generalRow: 'autostart' }), { values: autostart(enabled, problem), language });
      expect(texts(html, 'setting-row__sub')).toHaveLength(1);
      expect(html.includes('setting-row--disabled')).toBe(inactive);
      // The inactive row takes the focus.
      expect(html.match(/setting-row--focused/g)).toHaveLength(1);
    }
    expect(texts(render(general(), { values: autostart(enabled, problem) }), 'setting-row__value').at(-1)).toBe(word);
  });

  it('shows no value and no switch before the first read', () => {
    const html = render(general(), { values: autostart(null, null) });
    expect(texts(html, 'setting-row__label')).toHaveLength(3);
    expect(html).not.toContain('class="switch');
    expect(html).not.toContain('setting-row__sub');
    expect(html).not.toContain('setting-row--disabled');
  });

  it('shows the clock in the hour format of Windows', () => {
    expect(render(general(), { values: { ...values, clock: 'h12' } })).toContain('>9:07 PM<');
  });

  it('takes every text of the section and of the list from the English dictionary', () => {
    const english: ShellSettings = { ...values, language: 'en', languageChoice: 'auto', windowsLanguage: 'en' };
    const html = [
      render(general({ notice: { changeId: 's1', kind: 'saved' } }), { values: english, language: 'en' }),
      render(general({ dialog: { kind: 'language', option: 'auto' } }), { values: english, language: 'en' }),
      render(general(), { values: { ...english, autostart: { enabled: false, problem: 'taskUnavailable' } }, language: 'en' }),
      render(general(), { values: { ...english, autostart: { enabled: null, problem: 'unreadable' } }, language: 'en' }),
      render(general(), { values: { ...english, autostart: { enabled: true, problem: 'changeRefused' } }, language: 'en' }),
    ].join('');
    for (const expected of ['Language', 'Name in the greeting', 'Start with Windows', 'Same as Windows (English)', 'Unknown', 'Saved', 'On', 'Off']) {
      expect(html).toContain(expected);
    }
    // The name of the Polish language is in Polish in both dictionaries.
    expect(html.replaceAll('>Polski<', '><')).not.toMatch(/[ąćęłńóśźż]/i);
  });
});

describe('the program list and the row "App" (E02-REQ-15, E02-REQ-16, E02-REQ-12)', () => {
  const radio = { appId: 'program-0a1b2c3d', category: 'video', kind: 'program', title: 'My radio', hidden: false, url: null, own: true, programName: 'Radio', elevated: false } as const;
  const player = { appId: 'program-11111111', category: 'video', kind: 'program', title: 'Player', hidden: true, url: null, own: true, programName: 'Player', elevated: false } as const;
  const own: ShellSettings = { ...values, tiles: [...values.tiles, radio, player] };
  const programs = [
    { programKey: 'a', name: 'Amp', icon: { host: 'images', file: 'abc.png' }, tileAppId: null },
    { programKey: 'p', name: 'Player', icon: null, tileAppId: player.appId },
    { programKey: 'r', name: 'Radio', icon: null, tileAppId: radio.appId },
  ] as const;
  const picker = { appId: null, list: programs, key: 'a', changeId: null } as const;
  const list = (extra: Partial<NonNullable<SettingsNav['picker']>> = {}, options: { language?: 'pl' | 'en' } = {}) =>
    render(nav({ view: 'programs', picker: { ...picker, ...extra } }), { values: own, ...options });

  it.each([
    ['pl', 'Program Windows', 'Szukam programów…'],
    ['en', 'Windows app', 'Looking for apps…'],
  ] as const)('says in %s that Core reads, with no row', (language, title, line) => {
    const html = list({ list: null, key: null }, { language });
    expect(html).toContain(`<h1 class="settings__title">${title}</h1>`);
    expect(html).toContain(line);
    expect(html).not.toContain('setting-row');
  });

  it('draws the programs with their picture or the symbol, then the row that says where to add one', () => {
    const html = list();
    expect(texts(html, 'setting-row__label')).toEqual(['Amp', 'Player', 'Radio', 'Nie widzisz programu? Dodaj go do menu Start w Windows.']);
    expect(html).toContain('src="https://images.mediastation.example/abc.png"');
    expect(html.match(/<img[^>]*loading="lazy"[^>]*>/g)).toHaveLength(1);
    expect(html.match(/>web_asset</g)).toHaveLength(2);
    expect(texts(html, 'setting-row__sub')).toEqual(['Ma już ukryty kafelek', 'Jest już na ekranie głównym']);
    expect(html).not.toContain('setting-row--disabled');
    expect(html.match(/--focused/g)).toHaveLength(1);
    expect(html).not.toMatch(/tabindex|<button|<a /);
  });

  it('in the list of a tile page, names its program and dims the program of another tile', () => {
    const html = list({ appId: radio.appId, key: 'r' });
    expect(texts(html, 'setting-row__sub')).toEqual(['Ma już ukryty kafelek', 'Program tego kafelka']);
    expect(html.match(/setting-row--disabled/g)).toHaveLength(1);
    expect(html).toMatch(/setting-row--focused">.*?Radio/);
  });

  it('focuses the last row without a program, and moves the list to keep it in the pane', () => {
    const many = Array.from({ length: 30 }, (_, index) => ({ programKey: `k${index}`, name: `App ${index}`, icon: null, tileAppId: null }));
    const html = list({ list: many, key: null });
    expect(html).toMatch(/setting-row--focused">(?:(?!<\/li>).)*Nie widzisz/);
    expect(html).toContain('--list-offset:-2482px');
  });

  it.each([
    ['pl', 'Nie dodawaj programu, który działa jako administrator. Home nad nim nie działa.'],
    ['en', 'Do not add an app that runs as administrator. Home does not work over it.'],
  ] as const)('says in %s above both lists that Home does not work over an administrator program (UX-22)', (language, sentence) => {
    for (const extra of [{}, { appId: radio.appId, key: 'r' }, { list: null, key: null }, { list: [], key: null }]) {
      const html = list(extra, { language });
      expect(texts(html, 'page-status')).toEqual([sentence]);
      // Outside the pane, so the scroll of the list does not move it.
      expect(html.indexOf('class="page-status"')).toBeLessThan(html.indexOf('class="pane '));
    }
    expect(render(nav({ view: 'tile', row: radio.appId }), { language, values: own })).not.toContain('page-status');
  });

  it.each([
    ['pl', 'Ten program działa jako administrator, więc Home nad nim nie działa. Żeby wrócić, zamknij program.'],
    ['en', 'This app runs as administrator, so Home does not work over it. To go back, close the app.'],
  ] as const)('warns in %s on the page of a program only when it runs as administrator (E02-REQ-20)', (language, sentence) => {
    const page = (elevated: boolean) =>
      render(nav({ view: 'tile', row: radio.appId, pageRow: 'remove' }), { language, values: { ...values, tiles: [{ ...radio, elevated }] } });
    expect(texts(page(true), 'pane-note pane-note--long')).toEqual([sentence]);
    // Below the last row, and no focus target.
    expect(page(true).indexOf('pane-note--long')).toBeGreaterThan(page(true).lastIndexOf('setting-row__label'));
    expect(page(true).match(/--focused/g)).toHaveLength(1);
    expect(page(false)).not.toContain('pane-note');
    // A program tile of apps.json (`own: false`) warns too.
    const builtIn = values.tiles.map((tile) => (tile.appId === 'plex' ? { ...tile, elevated: true } : tile));
    expect(texts(render(nav({ view: 'tile', row: 'plex' }), { language, values: { ...values, tiles: builtIn } }), 'pane-note pane-note--long')).toEqual([sentence]);
  });

  it('gives an own program the row "App" on its page, with the name of the program', () => {
    const html = render(nav({ view: 'tile', row: radio.appId, pageRow: 'program' }), { values: own });
    expect(texts(html, 'setting-row__label')).toEqual(['Pokazuj na ekranie głównym', 'Nazwa', 'Zakładka', 'Zmień kolejność', 'Program', 'Usuń kafelek']);
    expect(html).toMatch(/setting-row--focused">(?:(?!<\/li>).)*Program(?:(?!<\/li>).)*Radio/);
    expect(texts(render(nav({ view: 'tile', row: radio.appId }), { language: 'en', values: own }), 'setting-row__label')).toContain('App');
  });
});

describe('a computer of Moonlight in the settings (AD-29)', () => {
  const withPc: ShellSettings = {
    ...values,
    tiles: [...values.tiles, { appId: 'host-1', category: 'game', kind: 'computer', title: 'TEST-PC-1', hidden: false, url: null, own: false, programName: null, elevated: false }],
  };

  it('has its own kind in the list and no name row on its page', () => {
    expect(texts(render(open, { values: withPc }), 'setting-row__sub')).toContain('Komputer');

    const page = render(nav({ view: 'tile', row: 'host-1' }), { values: withPc });
    expect(page).toContain('TEST-PC-1');
    expect(texts(page, 'setting-row__label')).toEqual(['Pokazuj na ekranie głównym', 'Zmień kolejność']);
  });

  it('says before it hides the computer that the game disconnects and stays on the computer', () => {
    const html = render(nav({ view: 'tile', row: 'host-1', dialog: { kind: 'hide', appId: 'host-1', button: 'cancel' } }), { values: withPc });

    expect(texts(html, 'dialog__body')).toEqual(['Gra zostanie rozłączona i będzie działać dalej na komputerze.']);
  });
});

describe('"Game from Moonlight" and the page of a pinned game (E03-REQ-17)', () => {
  const games = [
    { gameId: 1, title: 'TEST-GAME-1', cover: null, pinnedAppId: 'game-0000000a' },
    { gameId: 2, title: 'TEST-GAME-2', cover: null, pinnedAppId: 'game-0000000b' },
    { gameId: 3, title: 'TEST-GAME-3', cover: null, pinnedAppId: null },
  ];
  const moonlight = {
    rev: 1,
    moonlightAppId: null,
    linkAppId: null,
    refreshing: false,
    program: null,
    openFailure: null,
    computers: [{ hostId: 'host-1', name: 'TEST-PC-1', state: 'on' as const, listState: 'ready' as const, games }],
  };
  const pinnedTile = (appId: string, hidden: boolean) =>
    ({ appId, category: 'game', kind: 'pinnedGame', title: 'TEST-GAME-1', hidden, url: null, own: false, programName: null, elevated: false }) as const;
  const withPins: ShellSettings = { ...values, tiles: [...values.tiles, pinnedTile('game-0000000a', false), pinnedTile('game-0000000b', true)] };
  const draw = (state: SettingsNav, message: typeof moonlight | null = moonlight) =>
    renderToStaticMarkup(
      <SettingsScreen language="pl" values={withPins} nav={state} moonlight={message} shellOsk={false} now={new Date(2026, 9, 26, 21, 7)} />,
    );

  it('says on the inactive row why it takes no OK', () => {
    const html = draw(nav({ view: 'addKind' }), { ...moonlight, computers: [] });
    expect(html).toContain('Dodaj komputer w sekcji Moonlight.');
    expect(draw(nav({ view: 'addKind' }))).not.toContain('Dodaj komputer w sekcji Moonlight.');
  });

  it('lists the computers, and the games with what each already has', () => {
    expect(texts(draw(nav({ view: 'gameComputers' })), 'setting-row__label')).toEqual(['TEST-PC-1']);
    const html = draw(nav({ view: 'games', gamePick: { hostId: 'host-1', gameId: null, changeId: null } }));
    expect(texts(html, 'setting-row__label')).toEqual(['TEST-GAME-1', 'TEST-GAME-2', 'TEST-GAME-3']);
    expect(texts(html, 'setting-row__sub')).toEqual(['Jest już na ekranie głównym', 'Ma już ukryty kafelek']);
    expect(html.match(/setting-row--focused/g)).toHaveLength(1);
  });

  it('shows the message of the computer in place of the games: an outdated Moonlight, or a computer that is off with no known game', () => {
    const view = nav({ view: 'games', gamePick: { hostId: 'host-1', gameId: null, changeId: null } });
    const outdated = { ...moonlight, program: { state: 'outdated' as const, version: '5.0.0' } };
    const off = { ...moonlight, computers: [{ ...moonlight.computers[0]!, state: 'off' as const, listState: 'none' as const, games: [] }] };
    for (const [message, note] of [[outdated, 'Zaktualizuj Moonlight, żeby zobaczyć gry'], [off, 'Ten komputer nie odpowiada']] as const) {
      const html = draw(view, message as unknown as typeof moonlight);
      expect(texts(html, 'setting-row__label')).toEqual([]);
      expect(html).toContain(note);
    }
  });

  it('has "Unpin" on the page of the tile, and its hide dialog says that the game goes on', () => {
    const page = { view: 'tile', section: 'tiles', row: 'game-0000000a', pageRow: 'switch' } as const;
    const html = draw(nav(page));
    expect(texts(html, 'setting-row__label')).toContain('Odepnij');
    const asked = draw(nav({ ...page, dialog: { kind: 'hide', appId: 'game-0000000a', button: 'cancel' } }));
    expect(asked).toContain('Gra zostanie rozłączona i będzie działać dalej na komputerze.');
  });
});
