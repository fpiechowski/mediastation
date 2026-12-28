import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import type { Action } from '../../contracts/generated/action';
import type { ShellComputer, ShellMoonlight } from '../../contracts/generated/shell-moonlight';
import type { ShellProgram } from '../../contracts/generated/shell-programs';
import type { ShellSettings } from '../../contracts/generated/shell-settings';
import type { ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import { BLOCK_MS } from './computerNav';
import { ComputerScreen } from './ComputerScreen';
import { applyAction, applyClick, applyFocusRequest, applyMoonlight, initialFocusState, viewOf, type ActionResult, type FocusState } from './focus';
import { moonlightRows, neighbourRow } from './moonlightRows';
import { SettingsScreen } from './SettingsScreen';
import { applySettingResult, initialSettingsNav, openSettings, programsArrived, settingsArrived } from './settingsNav';
import { tileStatus } from './tileView';

// The Moonlight section of the settings and the screen of a computer with a missing or outdated program (AD-29). All names and ids are made up.

type AppTile = ShellSnapshot['apps'][number];

const HOST = 'host-1';
const OTHER = 'host-2';
const WHOLE = 'moonlight-app';
const LINK = 'moonlight-link';

const computer = (hostId: string, part: Partial<ShellComputer> = {}): ShellComputer => ({
  hostId,
  name: hostId === HOST ? 'TEST-PC-1' : 'TEST-PC-2',
  state: 'on',
  listState: 'ready',
  games: [],
  ...part,
});

const moonlight = (part: Partial<ShellMoonlight> = {}): ShellMoonlight => ({
  rev: 1,
  moonlightAppId: WHOLE,
  linkAppId: LINK,
  refreshing: false,
  program: { state: 'found', version: '6.2.0' },
  openFailure: null,
  computers: [computer(HOST), computer(OTHER, { state: 'off' })],
  ...part,
});

const missing = moonlight({ program: { state: 'missing', version: null }, computers: [] });

const values: ShellSettings = {
  rev: 1,
  language: 'pl',
  languageChoice: 'pl',
  windowsLanguage: 'pl',
  clock: 'h24',
  autostart: { enabled: true, problem: null },
  userName: '',
  remote: [],
  tiles: [HOST, OTHER].map((appId) => ({ appId, category: 'game', kind: 'computer', title: appId, hidden: false, url: null, own: false, programName: null, elevated: false })),
};

const apps: AppTile[] = [];

const action = (kind: Action['kind'], fromAppId: string | null = null): Action => ({ kind, phase: 'press', source: 'keyboard', tsMono: 1, fromAppId });

/** The settings open on the section list, with the `moonlight` message. */
const start = (message: ShellMoonlight | null = moonlight()): FocusState => {
  const state: FocusState = { ...initialFocusState, settings: openSettings(initialSettingsNav), appliedSeq: 1 };
  return message === null ? state : applyMoonlight(state, message, apps, 0);
};

const act = (state: FocusState, kind: Action['kind'], now = 0, fromAppId: string | null = null): ActionResult =>
  applyAction(state, apps, action(kind, fromAppId), undefined, values, now);

const walk = (state: FocusState, ...kinds: Action['kind'][]): FocusState => kinds.reduce((next, kind) => act(next, kind).state, state);

/** The focus on the first row of the Moonlight pane. */
const pane = (message: ShellMoonlight | null = moonlight()) => walk(start(message), 'down', 'ok');

const request = (state: FocusState, target: string, seq: number) =>
  applyFocusRequest(state, {
    rev: seq,
    screen: 'placeholder',
    configErrors: [],
    apps,
    focusRequest: { target, seq },
    shellOsk: false,
    update: { available: false, version: null, phase: 'idle' },
    userName: '',
    computersUnreadable: false,
    configRecovery: null,
  });

const render = (state: FocusState) =>
  renderToStaticMarkup(
    <SettingsScreen language="pl" values={values} nav={state.settings} moonlight={state.moonlight} shellOsk={false} now={new Date(2026, 9, 26, 21, 7)} />,
  );

const texts = (html: string, className: string): string[] =>
  [...html.matchAll(new RegExp(`class="${className}"[^>]*>([^<]+)<`, 'g'))].map((match) => match[1]!);

const program = (programKey: string): ShellProgram => ({ programKey, name: programKey, icon: null, tileAppId: programKey === 'taken' ? 'program-1' : null });

describe('the rows of the section', () => {
  it('has the program, the computers, "Add a computer" and "Refresh the list"', () => {
    expect(moonlightRows(null)).toEqual(['program', 'add', 'refresh']);
    expect(moonlightRows(moonlight())).toEqual(['program', `pc:${HOST}`, `pc:${OTHER}`, 'add', 'refresh']);
    expect(moonlightRows(moonlight({ program: { state: 'outdated', version: '6.1.0' } }))[1]).toBe('update');
    expect(moonlightRows(missing)).toEqual(['website', 'locate']);
  });

  it('gives the focus of a row that left to its neighbour, else to "Add a computer"', () => {
    expect(neighbourRow(moonlight(), moonlight({ computers: [computer(OTHER)] }), `pc:${HOST}`)).toBe(`pc:${OTHER}`);
    expect(neighbourRow(moonlight(), moonlight({ computers: [computer(HOST)] }), `pc:${OTHER}`)).toBe(`pc:${HOST}`);
    expect(neighbourRow(moonlight(), moonlight({ computers: [] }), `pc:${HOST}`)).toBe('add');
    expect(neighbourRow(moonlight(), missing, `pc:${HOST}`)).toBe('website');
  });

  it('draws the program with its version and each computer with its state', () => {
    const html = render(pane());

    expect(texts(html, 'setting-row__label')).toEqual(['Program Moonlight', 'TEST-PC-1', 'TEST-PC-2', 'Dodaj komputer', 'Odśwież listę']);
    expect(texts(html, 'setting-row__value')).toEqual(['6.2.0', 'Włączony', 'Wyłączony']);
    expect(html).toContain('>sports_esports<');
    expect(html).toMatch(/setting-row--focused.*?Program Moonlight/);
  });

  it('says that a computer is checked or not paired', () => {
    const html = render(pane(moonlight({ computers: [computer(HOST, { state: 'checking' }), computer(OTHER, { state: 'unpaired' })] })));

    expect(texts(html, 'setting-row__value')).toEqual(['6.2.0', 'Sprawdzam…', 'Niesparowany']);
  });

  it('says that it checks while the program is unknown', () => {
    const html = render(pane(moonlight({ program: null, computers: [], refreshing: true })));

    expect(texts(html, 'setting-row__value')).toEqual(['Sprawdzam…', 'Sprawdzam…']);
  });

  it('draws only the way to Moonlight while it is missing, with the focus on the website', () => {
    const html = render(pane(missing));

    expect(texts(html, 'setting-row__label')).toEqual(['Otwórz stronę Moonlight', 'Wskaż program Moonlight']);
    expect(html).toContain('pane-note--long');
    expect(html).toMatch(/setting-row--focused.*?Otwórz stronę Moonlight/);
  });
});

describe('the view of the section (AD-29)', () => {
  it('is its own view while the list of computers can be seen', () => {
    expect(viewOf(walk(start(), 'down'))).toEqual({ view: 'moonlightSection' });
    expect(viewOf(pane())).toEqual({ view: 'moonlightSection' });
    expect(viewOf(start())).toEqual({ view: 'settings' });
    expect(viewOf(pane(missing))).toEqual({ view: 'settings' });
    expect(viewOf(walk(pane(), 'down', 'down', 'down', 'ok'))).toEqual({ view: 'settings' });
  });
});

describe('the rows that open something', () => {
  it('opens the list of the programs from "Locate Moonlight", and the website from the row of the update', () => {
    const locate = act(walk(pane(missing), 'down'), 'ok');
    expect(locate.intent).toEqual({ type: 'requestPrograms' });
    const list = { ...locate.state, settings: programsArrived(locate.state.settings, { programs: [program('now')], moonlightProgramKey: null }) };
    expect(walk(list, 'back').settings).toMatchObject({ view: 'pane', moonlightRow: 'locate' });

    const update = walk(pane(moonlight({ program: { state: 'outdated', version: '6.1.0' } })), 'down');
    expect(act(update, 'ok').intent).toEqual({ type: 'openLink' });
  });

  it('does the action of a clicked row and of the clicked button', () => {
    const click = (state: FocusState, target: Parameters<typeof applyClick>[2]) => applyClick(state, apps, target, undefined, values, false, 0);

    const added = click(pane(), { kind: 'moonlightRow', row: 'add' });
    expect(added.state.settings.view).toBe('addComputer');
    expect(click(added.state, { kind: 'moonlightOpen' }).intent).toEqual({ type: 'openMoonlight' });
  });

  it('starts the move of a tile from its page in the list of the tiles', () => {
    let page = walk(pane(), 'down', 'ok');
    for (let step = 0; step < 4 && page.settings.pageRow !== 'order'; step++) page = walk(page, 'down');

    expect(walk(page, 'ok').settings).toMatchObject({ view: 'pane', section: 'tiles', move: { category: 'game' } });
  });

  it('refreshes the list once', () => {
    const onRefresh = walk(pane(), 'down', 'down', 'down', 'down');

    expect(act(onRefresh, 'ok').intent).toEqual({ type: 'refreshHosts' });
    expect(act(applyMoonlight(onRefresh, moonlight({ refreshing: true }), apps, 0), 'ok').intent).toBeUndefined();
  });

  it('opens the page of the tile of a computer, and Back returns to its row', () => {
    const page = walk(pane(), 'down', 'down', 'ok');

    expect(page.settings).toMatchObject({ view: 'tile', section: 'moonlight', row: OTHER });
    expect(walk(page, 'back').settings).toMatchObject({ view: 'pane', section: 'moonlight', moonlightRow: `pc:${OTHER}` });
  });

  it('keeps the subpage of a new computer for the window of Moonlight that it opened', () => {
    const page = walk(pane(), 'down', 'down', 'down', 'ok');
    expect(page.settings.view).toBe('addComputer');
    expect(render(page)).toContain('form-button--focused');

    const opened = act(page, 'ok');
    expect(opened.intent).toEqual({ type: 'openMoonlight' });

    expect(act(opened.state, 'home', 0, WHOLE).state.settings).toMatchObject({ open: true, view: 'addComputer' });
    expect(request(opened.state, WHOLE, 2).settings).toMatchObject({ open: true, view: 'addComputer' });
    expect(walk(opened.state, 'back').settings).toMatchObject({ view: 'pane', moonlightRow: 'add' });
    expect(act(opened.state, 'home', 0, LINK).state.settings.open).toBe(false);
  });

  it('says why the window did not open until the next OK', () => {
    const opened = act(walk(pane(), 'down', 'down', 'down', 'ok'), 'ok').state;

    const failed = applyMoonlight(opened, moonlight({ openFailure: { seq: 1, reason: 'failed' } }), apps, 0);
    expect(render(failed)).toContain('Nie udało się otworzyć Moonlight. Spróbuj jeszcze raz.');
    expect(render(act(failed, 'ok').state)).not.toContain('Nie udało się otworzyć');
  });

  it('opens the website, and the Home from the website returns to the row', () => {
    const opened = act(pane(missing), 'ok');

    expect(opened.intent).toEqual({ type: 'openLink' });
    expect(act(opened.state, 'home', 0, LINK).state.settings).toMatchObject({ open: true, moonlightRow: 'website' });
    expect(request(opened.state, LINK, 2).settings.open).toBe(true);
  });

  it('ignores OK for 500 ms after a row left under the focus', () => {
    const onPc = walk(pane(), 'down');
    const changed = applyMoonlight(onPc, moonlight({ computers: [computer(OTHER)] }), apps, 1000);

    expect(changed.settings.moonlightRow).toBe(`pc:${OTHER}`);
    expect(act(changed, 'ok', 1000 + BLOCK_MS - 1).state.settings.view).toBe('pane');
    expect(applyClick(changed, apps, { kind: 'moonlightRow', row: 'add' }, undefined, values, false, 1000 + BLOCK_MS - 1).state.settings.view).toBe('pane');
    expect(act(changed, 'ok', 1000 + BLOCK_MS).state.settings.view).toBe('tile');
  });
});

describe('the list of the Moonlight program (UX-37)', () => {
  const list = () => {
    const opened = act(pane(), 'ok');
    expect(opened.intent).toEqual({ type: 'requestPrograms' });
    return { ...opened.state, settings: programsArrived(opened.state.settings, { programs: [program('taken'), program('now')], moonlightProgramKey: 'now' }) };
  };

  it('starts on the current program, with its caption, without the note about administrators', () => {
    const state = list();
    const html = render(state);

    expect(state.settings.picker?.key).toBe('now');
    expect(texts(html, 'setting-row__sub')).toEqual(['Obecny program']);
    expect(html).toContain('<h1 class="settings__title">Program Moonlight</h1>');
    expect(html).not.toContain('page-status');
    expect(html).not.toContain('setting-row--disabled');
  });

  it('returns from OK on the current program without a change', () => {
    const chosen = act(list(), 'ok');

    expect(chosen.intent).toBeUndefined();
    expect(chosen.state.settings).toMatchObject({ view: 'pane', moonlightRow: 'program' });
  });

  it('stays open when the computer whose page was open before leaves the list', () => {
    const back = walk(pane(), 'down', 'ok', 'back', 'up', 'ok');
    expect(back.settings).toMatchObject({ view: 'programs', row: HOST });

    const left = settingsArrived(back.settings, values, { ...values, tiles: values.tiles.filter((tile) => tile.appId !== HOST) });
    expect(left.view).toBe('programs');
    expect(left.picker?.moonlight).toBeDefined();
  });

  it('saves another program, also one that has a tile, and returns to the program row', () => {
    const chosen = act(walk(list(), 'up'), 'ok');

    expect(chosen.intent).toEqual({ type: 'changeSetting', changeId: 's1', change: { kind: 'setMoonlightProgram', programKey: 'taken' } });
    const saved = applySettingResult(chosen.state.settings, { changeId: 's1', ok: true, errorCode: null, args: null }, values);
    expect(saved).toMatchObject({ view: 'pane', section: 'moonlight', moonlightRow: 'program', notice: { kind: 'saved' } });
    const refused = applySettingResult(chosen.state.settings, { changeId: 's1', ok: false, errorCode: 'notMoonlight', args: null }, values);
    expect(refused).toMatchObject({ view: 'programs', notice: { kind: 'notMoonlight' } });
  });
});

describe('the screen of a computer and its tile (AD-29)', () => {
  const outdated = moonlight({ program: { state: 'outdated', version: '6.1.0' } });
  const tile: AppTile = {
    appId: HOST,
    category: 'game',
    state: 'notRunning',
    title: 'TEST-PC-1',
    icon: null,
    type: 'moonlight',
    contentTitle: null,
    unavailableReason: null,
    computer: { state: 'on', game: null },
    otherGameTitle: null,
    pinnedGame: null,
  };
  const home: FocusState = { ...initialFocusState, activeTab: 'game', zone: 'tiles', focusedAppId: HOST, memory: { game: HOST }, appliedSeq: 1 };
  const open = (app: AppTile, message: ShellMoonlight) =>
    applyAction(applyMoonlight(home, message, [app], 0), [app], action('ok')).state;

  it('asks to update an outdated Moonlight, with the website and the window', () => {
    const state = open(tile, outdated);

    expect(state.computer).toMatchObject({ body: 'outdated', button: 'openDownload' });
    expect(applyAction(state, [tile], action('ok')).intent).toEqual({ type: 'openLink' });
    const html = renderToStaticMarkup(
      <ComputerScreen language="pl" computer={outdated.computers[0]!} nav={state.computer!} moonlight={outdated} shellOsk={false} now={new Date(2026, 9, 26, 21, 7)} />,
    );
    expect(texts(html, 'computer__heading')).toEqual(['Zaktualizuj Moonlight, żeby zobaczyć gry']);
    expect(html).toContain('Otwórz Moonlight');
  });

  it('stays on the request to update while the program is outdated', () => {
    const state = open(tile, outdated);

    expect(applyMoonlight(state, { ...outdated, rev: 2 }, [tile], 0).computer?.body).toBe('outdated');
    expect(applyMoonlight(state, moonlight({ rev: 3 }), [tile], 0).computer?.body).toBe('empty');
  });

  it('keeps the screen of a computer for the website that it opened', () => {
    const opened = applyAction(open(tile, outdated), [tile], action('ok')).state;

    expect(applyAction(opened, [tile], action('home', LINK)).state.computer).not.toBeNull();
    const asked = applyFocusRequest(opened, {
      rev: 2,
      screen: 'placeholder',
      configErrors: [],
      apps: [tile],
      focusRequest: { target: LINK, seq: 2 },
      shellOsk: false,
      update: { available: false, version: null, phase: 'idle' },
      userName: '',
      computersUnreadable: false,
      configRecovery: null,
    });
    expect(asked.computer).not.toBeNull();
  });

  it('opens no screen for a tile without Moonlight, and the tile says so', () => {
    const gone: AppTile = { ...tile, state: 'unavailable', unavailableReason: 'moonlightMissing' };

    expect(open(gone, missing).computer).toBeNull();
    expect(open(gone, moonlight()).computer).toBeNull();
    expect(tileStatus(gone, 'pl').line?.text).toBe('Zainstaluj Moonlight');
  });
});
