import { describe, expect, it } from 'vitest';
import type { Action } from '../../contracts/generated/action';
import type { ShellSettings, SettingsTile } from '../../contracts/generated/shell-settings';
import type { ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import {
  applySettingResult,
  applySettingsAction,
  applySettingsClick,
  applyTextInput,
  applyTextMessage,
  applyTextSelect,
  closeSettings,
  expireSaved,
  formName,
  initialSettingsNav,
  openSettings,
  shownHidden,
  tileRows,
  type SettingsNav,
  type SettingsStep,
  type TextMessage,
  settingsArrived,
  shownAutostart,
  shownCategory,
  shownLanguage,
  pageRows,
  gameKind,
  moonlightArrived,
  NEW_WEBSITE_FORM,
  type PageRow,
  letterStarts,
  programsArrived,
} from './settingsNav';
import type { ShellProgram } from '../../contracts/generated/shell-programs';
import type { ShellMoonlight } from '../../contracts/generated/shell-moonlight';
import { textAtEnd } from './textField';

const row = (appId: string, category: SettingsTile['category'], hidden = false): SettingsTile => ({
  appId,
  category,
  kind: 'program',
  title: appId.toUpperCase(),
  hidden,
  url: null,
  own: false, programName: null, elevated: false,
});

// The message order is not the tab order: the list groups by tab.
const values: ShellSettings = { rev: 1, language: 'pl', languageChoice: 'pl', windowsLanguage: 'pl', clock: 'h24', autostart: { enabled: true, problem: null }, tiles: [row('netflix', 'video'), row('pc', 'game'), row('plex', 'video')], userName: '', remote: [] };

const app = (appId: string, state: ShellSnapshot['apps'][number]['state']): ShellSnapshot['apps'][number] => ({
  appId,
  category: 'video',
  state,
  title: appId.toUpperCase(),
  icon: null,
  type: 'native',
  contentTitle: null,
  unavailableReason: null,
  computer: null,
  otherGameTitle: null,
  pinnedGame: null,
});
const stopped = [app('netflix', 'notRunning'), app('plex', 'notRunning')];
const background = [app('netflix', 'background'), app('plex', 'notRunning')];

const action = (kind: Action['kind'], phase: Action['phase'] = 'press'): Action => ({ kind, phase, source: 'keyboard', tsMono: 1 });

const act = (nav: SettingsNav, kind: Action['kind'], apps = stopped, settings: ShellSettings | null = values): SettingsStep =>
  applySettingsAction(nav, action(kind), settings, apps);

const walk = (nav: SettingsNav, ...kinds: Action['kind'][]): SettingsNav => kinds.reduce((state, kind) => act(state, kind).nav, nav);

const list = (): SettingsNav => openSettings(initialSettingsNav);
// The pane opens on "Add a tile", so one step down gives the first tile.
const pane = (): SettingsNav => walk(list(), 'ok', 'down');
const tilePage = (): SettingsNav => walk(pane(), 'ok');

/** The change of a `changeSetting` Intent; another Intent has none. */
const changeOf = (step: SettingsStep) => (step.intent?.type === 'changeSetting' ? step.intent.change : undefined);

describe('entry and list of sections (E01-REQ-09)', () => {
  it('opens on the tile section with the focus on the section list', () => {
    expect(list()).toMatchObject({ open: true, view: 'list', section: 'tiles', row: null, dialog: null, notice: null });
  });

  it('Up and Down stop at the ends of the section list', () => {
    expect(walk(list(), 'up').section).toBe('tiles');
    expect(walk(list(), 'down').section).toBe('moonlight');
    expect(walk(list(), 'down', 'down').section).toBe('remote');
    expect(walk(list(), 'down', 'down', 'down').section).toBe('general');
    expect(walk(list(), 'down', 'down', 'down', 'down').section).toBe('home');
    expect(walk(list(), 'down', 'down', 'down', 'down', 'down').section).toBe('home');
  });

  it('orders the rows by tab, then as in the message', () => {
    expect(tileRows(values).map((tile) => tile.appId)).toEqual(['netflix', 'plex', 'pc']);
    expect(tileRows(null)).toEqual([]);
  });
});

describe('pane, exit, tile page and Home (E01-REQ-09)', () => {
  it('Right or OK enters the pane on "Add a tile", and then on the remembered row', () => {
    for (const kind of ['right', 'ok'] as const) {
      expect(walk(list(), kind)).toMatchObject({ view: 'pane', row: null });
      expect(walk(list(), kind, 'down')).toMatchObject({ view: 'pane', row: 'netflix' });
    }
    for (const kind of ['left', 'back'] as const) {
      const back = walk(pane(), 'down', kind);
      expect(back).toMatchObject({ view: 'list', row: 'plex' });
      expect(walk(back, 'right')).toMatchObject({ view: 'pane', row: 'plex' });
    }
  });

  it('a pane without tiles has "Add a tile"', () => {
    const empty: ShellSettings = { ...values, tiles: [] };
    expect(act(list(), 'right', stopped, empty).nav).toMatchObject({ view: 'pane', row: null });
    expect(act(list(), 'ok', stopped, empty).nav).toMatchObject({ view: 'pane', row: null });
  });

  it('Back on the list and OK on "Home screen" close the settings', () => {
    expect(walk(list(), 'back').open).toBe(false);
    expect(walk(list(), 'down', 'down', 'down', 'down', 'ok').open).toBe(false);
    expect(walk(list(), 'down', 'down', 'down', 'down', 'right')).toMatchObject({ open: true, view: 'list' });
  });

  it('on the tile page Left does nothing and Back returns to the same row', () => {
    const page = walk(pane(), 'down', 'ok');
    expect(page).toMatchObject({ view: 'tile', row: 'plex' });
    expect(act(page, 'left').nav).toEqual(page);
    expect(walk(page, 'back')).toMatchObject({ view: 'pane', section: 'tiles', row: 'plex' });
  });

  it('Home closes from the list, the pane, the tile page and the dialog, and changes nothing', () => {
    const dialog = act(tilePage(), 'ok', background).nav;
    expect(dialog.dialog).not.toBeNull();
    for (const from of [list(), pane(), tilePage(), dialog]) {
      const step = act(from, 'home');
      expect(step.intent).toBeUndefined();
      expect(step.nav).toMatchObject({ open: false, dialog: null, pending: {} });
    }
  });
});

describe('the switch and the dialog (E01-REQ-10)', () => {
  it('OK on a tile that does not run hides it at once, and the screen shows the new value', () => {
    const step = act(tilePage(), 'ok');
    expect(step.intent).toEqual({ type: 'changeSetting', changeId: 's1', change: { kind: 'setTileHidden', appId: 'netflix', hidden: true } });
    expect(step.nav.dialog).toBeNull();
    expect(shownHidden(step.nav, values.tiles[0]!)).toBe(true);
    // A change that waits blocks the switch.
    expect(act(step.nav, 'ok').intent).toBeUndefined();
  });

  it('OK on a hidden tile shows it without a question', () => {
    const hidden: ShellSettings = { ...values, tiles: [row('netflix', 'video', true)] };
    const step = act(tilePage(), 'ok', background, hidden);
    expect(changeOf(step)).toEqual({ kind: 'setTileHidden', appId: 'netflix', hidden: false });
    expect(step.nav.dialog).toBeNull();
  });

  it('a tile in the background asks first, with the focus on "Cancel" and no Intent', () => {
    const step = act(tilePage(), 'ok', background);
    expect(step.intent).toBeUndefined();
    expect(step.nav.dialog).toEqual({ kind: 'hide', appId: 'netflix', button: 'cancel' });
  });

  it('the dialog keeps the error line until the next change (E01-REQ-10)', () => {
    const sent = act(tilePage(), 'ok');
    const failed = applySettingResult(sent.nav, { changeId: 's1', ok: false, errorCode: 'preferencesWriteFailed', args: null }, values);
    const dialog = act(failed, 'ok', background);
    expect(dialog.nav.dialog).not.toBeNull();
    expect(dialog.nav.notice).toEqual({ changeId: 's1', kind: 'saveFailed' });
    expect(act(dialog.nav, 'back', background).nav.notice).toEqual(failed.notice);
    expect(act(failed, 'ok').nav.notice).toBeNull();
  });

  it('"Cancel" and Back change nothing', () => {
    const dialog = act(tilePage(), 'ok', background).nav;
    for (const kind of ['ok', 'back'] as const) {
      const step = act(dialog, kind, background);
      expect(step.intent).toBeUndefined();
      expect(step.nav).toMatchObject({ view: 'tile', dialog: null, pending: {} });
    }
    expect(act(dialog, 'left', background).nav).toEqual(dialog);
  });

  it('the consent sends the change', () => {
    const dialog = walk(act(tilePage(), 'ok', background).nav, 'down');
    expect(dialog.dialog).toMatchObject({ kind: 'hide', button: 'confirm' });
    const step = act(dialog, 'ok', background);
    expect(changeOf(step)).toEqual({ kind: 'setTileHidden', appId: 'netflix', hidden: true });
    expect(step.nav.dialog).toBeNull();
    expect(walk(dialog, 'up').dialog).toMatchObject({ kind: 'hide', button: 'cancel' });
  });

  it('a long or repeated OK does nothing on the switch and in the dialog', () => {
    for (const phase of ['long', 'repeat'] as const) {
      expect(applySettingsAction(tilePage(), action('ok', phase), values, stopped).intent).toBeUndefined();
      const dialog = walk(act(tilePage(), 'ok', background).nav, 'down');
      expect(applySettingsAction(dialog, action('ok', phase), values, background).nav).toEqual(dialog);
    }
  });
});

describe('the tile page and the move of a tile (E01-REQ-10)', () => {
  // Video holds netflix, the hidden radio and plex; Game holds pc.
  const tab: ShellSettings = {
    rev: 1,
    language: 'pl',
    languageChoice: 'pl', windowsLanguage: 'pl', clock: 'h24', autostart: { enabled: true, problem: null },
    tiles: [row('netflix', 'video'), row('pc', 'game'), row('radio', 'video', true), row('plex', 'video')],
    userName: '',
    remote: [],
  };
  const move = (nav: SettingsNav, ...kinds: Action['kind'][]): SettingsStep =>
    kinds.reduce<SettingsStep>((step, kind) => act(step.nav, kind, stopped, tab), { nav });
  /** The tile page of netflix, the first tile of Video. */
  const page = (): SettingsNav => move(list(), 'ok', 'down', 'ok').nav;
  const lifted = (): SettingsNav => move(page(), 'down', 'down', 'ok').nav;
  const order = (nav: SettingsNav, values = tab) => tileRows(values, nav).map((tile) => tile.appId);
  const sentOrder = (appIds: string[], changeId = 's1') => ({
    type: 'changeSetting',
    changeId,
    change: { kind: 'setTileOrder', category: 'video', appIds },
  });

  it('opens on the switch, and Up and Down go one row and stop at the ends', () => {
    expect(page()).toMatchObject({ view: 'tile', row: 'netflix', pageRow: 'switch' });
    expect(move(page(), 'up').nav.pageRow).toBe('switch');
    expect(move(page(), 'down').nav.pageRow).toBe('name');
    expect(move(page(), 'down', 'down').nav.pageRow).toBe('order');
    expect(move(page(), 'down', 'down', 'down').nav.pageRow).toBe('order');
    expect(move(page(), 'down', 'down', 'up').nav.pageRow).toBe('name');
    expect(move(page(), 'down', 'back', 'ok').nav).toMatchObject({ view: 'tile', pageRow: 'switch' });
  });

  it('OK on "Change the order" lifts the row in the list of its tab, with no Intent', () => {
    const step = move(page(), 'down', 'down', 'ok');
    expect(step.intent).toBeUndefined();
    expect(step.nav).toMatchObject({ view: 'pane', row: 'netflix', move: { category: 'video', appIds: ['netflix', 'radio', 'plex'] } });
  });

  it('Up and Down swap with the neighbour, also a hidden one, and stop at the ends; Left and Right do nothing', () => {
    expect(order(move(lifted(), 'down').nav)).toEqual(['radio', 'netflix', 'plex', 'pc']);
    expect(order(move(lifted(), 'down', 'down', 'down').nav)).toEqual(['radio', 'plex', 'netflix', 'pc']);
    expect(move(lifted(), 'up').nav).toEqual(lifted());
    for (const kind of ['left', 'right'] as const) expect(move(lifted(), kind).nav).toEqual(lifted());
    expect(applySettingsAction(lifted(), action('down', 'repeat'), tab, stopped).nav.move?.appIds).toEqual(['radio', 'netflix', 'plex']);
  });

  it('OK puts the row down: one Intent with the whole tab, the new order in the list and the focus on the row', () => {
    const step = move(lifted(), 'down', 'ok');
    expect(step.intent).toEqual(sentOrder(['radio', 'netflix', 'plex']));
    expect(step.nav).toMatchObject({ view: 'pane', section: 'tiles', row: 'netflix', move: null, notice: null });
    expect(order(step.nav)).toEqual(['radio', 'netflix', 'plex', 'pc']);

    const saved = applySettingResult(step.nav, { changeId: 's1', ok: true, errorCode: null, args: null }, values);
    expect(saved.notice).toEqual({ changeId: 's1', kind: 'saved' });
    expect(saved.pending).toEqual({});
  });

  it('OK at the old place gives no Intent and no line', () => {
    for (const from of [lifted(), move(lifted(), 'down', 'up').nav]) {
      const step = move(from, 'ok');
      expect(step.intent).toBeUndefined();
      expect(step.nav).toMatchObject({ view: 'pane', row: 'netflix', move: null, pending: {}, notice: null });
    }
  });

  it('Back puts the row back and keeps the focus on it; Home leaves the settings; neither sends anything', () => {
    const back = move(lifted(), 'down', 'back');
    expect(back.intent).toBeUndefined();
    expect(back.nav).toMatchObject({ view: 'pane', row: 'netflix', move: null, pending: {} });
    expect(order(back.nav)).toEqual(['netflix', 'radio', 'plex', 'pc']);

    const home = move(lifted(), 'down', 'home');
    expect(home.intent).toBeUndefined();
    expect(home.nav).toMatchObject({ open: false, move: null, pending: {} });
  });

  it('a long or repeated OK neither lifts the row nor puts it down', () => {
    for (const phase of ['long', 'repeat'] as const) {
      const onOrder = move(page(), 'down', 'down').nav;
      expect(applySettingsAction(onOrder, action('ok', phase), tab, stopped)).toEqual({ nav: onOrder });
      const moved = move(lifted(), 'down').nav;
      expect(applySettingsAction(moved, action('ok', phase), tab, stopped)).toEqual({ nav: moved });
    }
  });

  it('OK does nothing while the order of this tab waits for its result, also after the settings open again', () => {
    const sent = move(lifted(), 'down', 'ok').nav;
    for (const from of [sent, openSettings(closeSettings(sent))]) {
      const onOrder = move(from.view === 'list' ? move(from, 'ok', 'down').nav : from, 'ok', 'down', 'down').nav;
      expect(onOrder).toMatchObject({ view: 'tile', pageRow: 'order' });
      expect(move(onOrder, 'ok')).toEqual({ nav: onOrder });
      // The switch of the tile does not wait for the order.
      expect(changeOf(move(onOrder, 'up', 'up', 'ok'))?.kind).toBe('setTileHidden');
    }
    // The other tab is free.
    const game = move(move(sent, 'down', 'down', 'ok').nav, 'down', 'down', 'ok').nav;
    expect(game).toMatchObject({ row: 'pc', move: { category: 'game', appIds: ['pc'] } });
  });

  it('a tab with one tile opens the mode, and Up and Down do nothing', () => {
    const one = move(list(), 'ok', 'down', 'down', 'down', 'down', 'ok', 'down', 'down', 'ok').nav;
    expect(one).toMatchObject({ row: 'pc', move: { category: 'game', appIds: ['pc'] } });
    expect(move(one, 'up').nav).toEqual(one);
    expect(move(one, 'down').nav).toEqual(one);
    expect(move(one, 'ok').intent).toBeUndefined();
  });

  it('a failed write brings back the old order, keeps the focus on the tile and says so', () => {
    for (const errorCode of ['preferencesWriteFailed', 'unknownTile'] as const) {
      const failed = applySettingResult(move(lifted(), 'down', 'ok').nav, { changeId: 's1', ok: false, errorCode, args: null }, values);
      expect(failed).toMatchObject({ view: 'pane', row: 'netflix', pending: {}, notice: { changeId: 's1', kind: 'saveFailed' } });
      expect(order(failed)).toEqual(['netflix', 'radio', 'plex', 'pc']);
    }
  });

  it('a hide and an order wait together, and each answer takes only its own change', () => {
    const both = move(move(lifted(), 'down', 'ok').nav, 'ok', 'ok').nav;
    expect(Object.keys(both.pending)).toEqual(['s1', 's2']);
    expect(order(both)).toEqual(['radio', 'netflix', 'plex', 'pc']);

    const hidden = applySettingResult(both, { changeId: 's2', ok: true, errorCode: null, args: null }, values);
    expect(Object.keys(hidden.pending)).toEqual(['s1']);
    expect(order(hidden)).toEqual(['radio', 'netflix', 'plex', 'pc']);
    // OK on "Change the order" still waits for the order.
    const onOrder = move(hidden, 'down', 'down').nav;
    expect(move(onOrder, 'ok')).toEqual({ nav: onOrder });

    const failed = applySettingResult(hidden, { changeId: 's1', ok: false, errorCode: 'preferencesWriteFailed', args: null }, values);
    expect(failed).toMatchObject({ pending: {}, notice: { changeId: 's1', kind: 'saveFailed' } });
    expect(order(failed)).toEqual(['netflix', 'radio', 'plex', 'pc']);
  });

  it('after the settings close, the answer gives no line', () => {
    const reopened = openSettings(closeSettings(move(lifted(), 'down', 'ok').nav));
    const answered = applySettingResult(reopened, { changeId: 's1', ok: true, errorCode: null, args: null });
    expect(answered).toMatchObject({ notice: null, pending: {} });
  });

  it('a tile that left the message ends the mode, and a new tile of the tab goes to the end', () => {
    const gone: ShellSettings = { ...tab, tiles: tab.tiles.filter((tile) => tile.appId !== 'netflix') };
    expect(act(lifted(), 'down', stopped, gone)).toEqual({ nav: { ...lifted(), move: null } });

    const grown: ShellSettings = { ...tab, tiles: [...tab.tiles, row('tv', 'video')] };
    expect(changeOf(act(act(lifted(), 'down', stopped, grown).nav, 'ok', stopped, grown))).toEqual(
      sentOrder(['radio', 'netflix', 'plex', 'tv']).change,
    );
  });

  it('a click on the row of the page lifts it; in the mode only the lifted row takes a click', () => {
    const click = (nav: SettingsNav, target: Parameters<typeof applySettingsClick>[1]) => applySettingsClick(nav, target, tab, stopped);
    expect(click(page(), { kind: 'order' }).nav).toMatchObject({ view: 'pane', row: 'netflix', pageRow: 'order', move: { category: 'video' } });
    expect(changeOf(click(move(page(), 'down').nav, { kind: 'switch' }))).toEqual({ kind: 'setTileHidden', appId: 'netflix', hidden: true });

    const moved = move(lifted(), 'down').nav;
    expect(click(moved, { kind: 'row', appId: 'netflix' })).toEqual(move(moved, 'ok'));
    for (const target of [{ kind: 'row', appId: 'plex' }, { kind: 'section', section: 'home' }] as const) {
      expect(click(moved, target)).toEqual({ nav: moved });
    }
  });
});

describe('the answer of the host (E01-REQ-18)', () => {
  const sent = (): SettingsNav => act(tilePage(), 'ok').nav;

  it('a good answer gives the line "saved", and only its own timer removes it', () => {
    const saved = applySettingResult(sent(), { changeId: 's1', ok: true, errorCode: null, args: null });
    expect(saved.notice).toEqual({ changeId: 's1', kind: 'saved' });
    expect(saved.pending).toEqual({});
    expect(expireSaved(saved, 's0')).toEqual(saved);
    expect(expireSaved(saved, 's1').notice).toBeNull();

    // A newer change removes the line at once, and its own answer starts a new one.
    const again = act(saved, 'ok').nav;
    expect(again.notice).toBeNull();
    const second = applySettingResult(again, { changeId: 's2', ok: true, errorCode: null, args: null });
    expect(expireSaved(second, 's1')).toEqual(second);
  });

  it('a failed write puts the switch back and says so; the line stays', () => {
    const failed = applySettingResult(sent(), { changeId: 's1', ok: false, errorCode: 'preferencesWriteFailed', args: null });
    expect(failed.notice).toEqual({ changeId: 's1', kind: 'saveFailed' });
    expect(shownHidden(failed, values.tiles[0]!)).toBe(false);
    expect(expireSaved(failed, 's1')).toEqual(failed);
  });

  it('a failed close names the app', () => {
    const failed = applySettingResult(sent(), { changeId: 's1', ok: false, errorCode: 'appCloseFailed', args: { name: 'Netflix' } });
    expect(failed.notice).toEqual({ changeId: 's1', kind: 'closeFailed', name: 'Netflix' });
  });

  it('after the settings close, the answer gives no line, also after they open again', () => {
    const reopened = openSettings(closeSettings(sent()));
    const answered = applySettingResult(reopened, { changeId: 's1', ok: false, errorCode: 'preferencesWriteFailed', args: null });
    expect(answered.notice).toBeNull();
    expect(answered.pending).toEqual({});
  });

  it('an answer to an unknown change does nothing', () => {
    const nav = sent();
    expect(applySettingResult(nav, { changeId: 'x', ok: true, errorCode: null, args: null })).toBe(nav);
  });
});

describe('a click (E01-REQ-14)', () => {
  const click = (nav: SettingsNav, target: Parameters<typeof applySettingsClick>[1], apps = stopped) =>
    applySettingsClick(nav, target, values, apps);

  it('puts the focus on the element and then does what OK does', () => {
    expect(click(list(), { kind: 'section', section: 'tiles' }).nav).toMatchObject({ view: 'pane', row: null });
    expect(click(list(), { kind: 'section', section: 'home' }).nav.open).toBe(false);
    expect(click(list(), { kind: 'row', appId: 'pc' }).nav).toMatchObject({ view: 'tile', row: 'pc' });
    expect(click(tilePage(), { kind: 'switch' }).intent).toEqual(act(tilePage(), 'ok').intent);
    const dialog = act(tilePage(), 'ok', background).nav;
    expect(changeOf(click(dialog, { kind: 'dialogButton', button: 'confirm' }, background))).toEqual({
      kind: 'setTileHidden',
      appId: 'netflix',
      hidden: true,
    });
    expect(click(dialog, { kind: 'dialogButton', button: 'cancel' }, background).nav.dialog).toBeNull();
  });

  it('gives nothing to an element under the dialog or to closed settings', () => {
    const dialog = act(tilePage(), 'ok', background).nav;
    for (const target of [{ kind: 'switch' }, { kind: 'row', appId: 'pc' }, { kind: 'section', section: 'home' }] as const) {
      expect(click(dialog, target, background)).toEqual({ nav: dialog });
    }
    expect(click(initialSettingsNav, { kind: 'switch' })).toEqual({ nav: initialSettingsNav });
  });
});

describe('the general section and the text field (E01-REQ-09, E01-REQ-12, E01-REQ-18)', () => {
  const named: ShellSettings = { ...values, userName: 'Ala' };
  /** The name row of the general section. */
  const general = (): SettingsNav => walk(list(), 'down', 'down', 'down', 'right', 'down');
  /** The name row as a field, after its OK press, before `textOpen`. */
  const asked = (): SettingsNav => act(general(), 'ok', stopped, named).nav;
  const message = (nav: SettingsNav, text: TextMessage): SettingsStep => applyTextMessage(nav, text);
  const opened = (): SettingsNav => message(asked(), { type: 'textOpen', showId: 4, field: 'userName' }).nav;
  const finished = (): SettingsNav => message(opened(), { type: 'textFinish', showId: 4 }).nav;

  it('Right on "General" enters its rows on the language; Up and Down stop at the ends; Left and Back return', () => {
    const first = walk(list(), 'down', 'down', 'down', 'right');
    expect(first).toMatchObject({ view: 'pane', section: 'general', generalRow: 'language', edit: null });
    expect(walk(first, 'up')).toEqual(first);
    expect(walk(first, 'down').generalRow).toBe('userName');
    expect(walk(first, 'down', 'down').generalRow).toBe('autostart');
    expect(walk(first, 'down', 'down', 'down').generalRow).toBe('autostart');
    for (const kind of ['left', 'back'] as const) expect(walk(general(), kind)).toMatchObject({ view: 'list', section: 'general' });
    expect(walk(general(), 'right')).toEqual(general());
    // The row is remembered until the settings close.
    expect(walk(general(), 'left', 'right').generalRow).toBe('userName');
    expect(openSettings(walk(general(), 'home')).generalRow).toBe('language');
    expect(walk(list(), 'down', 'down', 'down', 'ok')).toMatchObject({ view: 'pane', section: 'general' });
    expect(walk(general(), 'home').open).toBe(false);
  });

  it('OK press on the name row makes a field with the caret at the end and asks for the keyboard', () => {
    const step = act(general(), 'ok', stopped, named);
    expect(step.intent).toEqual({ type: 'openTextField', field: 'userName', appId: null });
    expect(step.nav.edit).toMatchObject({ field: 'userName', showId: null, text: textAtEnd('Ala'), error: null, changeId: null });
    for (const phase of ['long', 'repeat'] as const) {
      expect(applySettingsAction(general(), action('ok', phase), named, stopped)).toEqual({ nav: general() });
    }
  });

  it('OK on the name row of the tile page takes the title and the appId of the tile', () => {
    const page = walk(tilePage(), 'down');
    const step = act(page, 'ok');
    expect(step.intent).toEqual({ type: 'openTextField', field: 'tileTitle', appId: 'netflix' });
    expect(step.nav.edit).toMatchObject({ field: 'tileTitle', appId: 'netflix', text: textAtEnd('NETFLIX') });
    // A change of the switch that waits does not block the name.
    const waiting = walk(act(tilePage(), 'ok').nav, 'down');
    expect(act(waiting, 'ok').intent?.type).toBe('openTextField');
  });

  it('before textOpen takes only Back and Home; after it, only Home', () => {
    for (const kind of ['up', 'down', 'left', 'right', 'ok'] as const) expect(act(asked(), kind, stopped, named)).toEqual({ nav: asked() });
    expect(act(asked(), 'back').nav).toMatchObject({ view: 'pane', section: 'general', edit: null });
    expect(act(asked(), 'home').nav).toMatchObject({ open: false, edit: null });
    for (const kind of ['up', 'ok', 'back'] as const) expect(act(opened(), kind, stopped, named)).toEqual({ nav: opened() });
    expect(act(opened(), 'home').nav).toMatchObject({ open: false, edit: null });
    for (const target of [{ kind: 'section', section: 'home' }, { kind: 'userName' }] as const) {
      expect(applySettingsClick(opened(), target, named, stopped)).toEqual({ nav: opened() });
    }
  });

  it('textOpen with no field that waits for it gives cancelText', () => {
    const cancel = { type: 'cancelText', showId: 4 };
    const closedField = act(asked(), 'back').nav;
    expect(message(closedField, { type: 'textOpen', showId: 4, field: 'userName' })).toEqual({ nav: closedField, intent: cancel });
    expect(message(asked(), { type: 'textOpen', showId: 4, field: 'tileTitle' })).toEqual({ nav: asked(), intent: cancel });
    expect(message(opened(), { type: 'textOpen', showId: 5, field: 'userName' }).intent).toEqual({ type: 'cancelText', showId: 5 });
    expect(message(initialSettingsNav, { type: 'textOpen', showId: 4, field: 'userName' }).intent).toEqual(cancel);
  });

  it('writes "a", deletes it and writes "b"; another show does nothing', () => {
    let nav = message(act(general(), 'ok').nav, { type: 'textOpen', showId: 4, field: 'userName' }).nav;
    for (const text of [
      { type: 'textInsert', showId: 4, text: 'a' },
      { type: 'textDelete', showId: 4 },
      { type: 'textInsert', showId: 4, text: 'b' },
    ] as const) {
      nav = message(nav, text).nav;
    }
    expect(nav.edit?.text).toEqual(textAtEnd('b'));
    for (const other of [
      { type: 'textInsert', showId: 3, text: 'x' },
      { type: 'textDelete', showId: 3 },
      { type: 'textFinish', showId: 3 },
      { type: 'textClose', showId: 3, reason: 'cancelled' },
      { type: 'textResult', showId: 3, ok: true, errorCode: null },
    ] as const) {
      expect(message(nav, other)).toEqual({ nav });
    }
  });

  it('writes at the caret that a click set, and keeps a text at the limit', () => {
    const caret = applyTextSelect(opened(), { value: 'Ala', start: 1, end: 1 });
    expect(message(caret, { type: 'textInsert', showId: 4, text: 'x' }).nav.edit?.text).toEqual({ value: 'Axla', start: 2, end: 2 });
    // A late selection of another value does nothing.
    expect(applyTextSelect(opened(), { value: 'Al', start: 1, end: 1 })).toEqual(opened());

    let full = message(act(general(), 'ok').nav, { type: 'textOpen', showId: 4, field: 'userName' }).nav;
    for (let i = 0; i < 25; i++) full = message(full, { type: 'textInsert', showId: 4, text: 'a' }).nav;
    expect(full.edit?.text.value).toBe('a'.repeat(20));
    let title = message(act(walk(tilePage(), 'down'), 'ok').nav, { type: 'textOpen', showId: 5, field: 'tileTitle' }).nav;
    for (let i = 0; i < 45; i++) title = message(title, { type: 'textInsert', showId: 5, text: 'a' }).nav;
    expect(title.edit?.text.value).toHaveLength(40);
  });

  it('textFinish sends commitText once with the value and a new changeId', () => {
    const step = message(opened(), { type: 'textFinish', showId: 4 });
    expect(step.intent).toEqual({ type: 'commitText', showId: 4, changeId: 's1', field: 'userName', appId: null, value: 'Ala' });
    expect(step.nav.pending).toEqual({ s1: { change: { kind: 'text', field: 'userName', appId: null }, quiet: false } });
    expect(step.nav.edit?.changeId).toBe('s1');
  });

  it('a good result gives "saved", and textClose brings the row back', () => {
    const result = message(finished(), { type: 'textResult', showId: 4, ok: true, errorCode: null }).nav;
    expect(result).toMatchObject({ pending: {}, notice: { changeId: 's1', kind: 'saved' } });
    const done = message(result, { type: 'textClose', showId: 4, reason: 'accepted' }).nav;
    expect(done).toMatchObject({ view: 'pane', section: 'general', edit: null, notice: { kind: 'saved' } });
    expect(expireSaved(done, 's1').notice).toBeNull();
  });

  it('a refused text stays in the field with the error; a change removes it and the next "done" works', () => {
    for (const [errorCode, error] of [
      ['textTooLong', 'tooLong'],
      ['preferencesWriteFailed', 'saveFailed'],
    ] as const) {
      const failed = message(finished(), { type: 'textResult', showId: 4, ok: false, errorCode }).nav;
      expect(failed).toMatchObject({ pending: {}, notice: null, edit: { error, text: textAtEnd('Ala') } });
      // A message of another show changes nothing, so the error stays.
      expect(message(failed, { type: 'textDelete', showId: 3 }).nav.edit?.error).toBe(error);
      const changed = message(failed, { type: 'textDelete', showId: 4 }).nav;
      expect(changed.edit).toMatchObject({ error: null, text: textAtEnd('Al') });
      expect(message(changed, { type: 'textFinish', showId: 4 }).intent).toMatchObject({ changeId: 's2', value: 'Al' });
    }
  });

  it('Back during the write restores the row, and the settingResult that follows gives its line', () => {
    const closed = message(finished(), { type: 'textClose', showId: 4, reason: 'cancelled' }).nav;
    expect(closed.edit).toBeNull();
    const saved = applySettingResult(closed, { changeId: 's1', ok: true, errorCode: null, args: null });
    expect(saved).toMatchObject({ pending: {}, notice: { changeId: 's1', kind: 'saved' } });
    const failed = applySettingResult(closed, { changeId: 's1', ok: false, errorCode: 'preferencesWriteFailed', args: null });
    expect(failed.notice).toEqual({ changeId: 's1', kind: 'saveFailed' });
  });

  it('gives no line after the settings closed during the write, also after they open again', () => {
    const reopened = openSettings(closeSettings(finished()));
    expect(applySettingResult(reopened, { changeId: 's1', ok: true, errorCode: null, args: null })).toMatchObject({ notice: null, pending: {} });
  });

  it('a second open of the same field keeps both changes apart', () => {
    const closed = message(finished(), { type: 'textClose', showId: 4, reason: 'cancelled' }).nav;
    const again = message(act(closed, 'ok', stopped, named).nav, { type: 'textOpen', showId: 6, field: 'userName' }).nav;
    const second = message(again, { type: 'textFinish', showId: 6 }).nav;
    expect(Object.keys(second.pending)).toEqual(['s1', 's2']);
    const first = applySettingResult(second, { changeId: 's1', ok: true, errorCode: null, args: null });
    expect(first.edit?.changeId).toBe('s2');
    const answered = message(first, { type: 'textResult', showId: 6, ok: true, errorCode: null }).nav;
    expect(answered).toMatchObject({ pending: {}, notice: { changeId: 's2', kind: 'saved' } });
  });

  it('a physical keyboard writes into the field and sends textTyped once for the show', () => {
    const first = applyTextInput(opened(), textAtEnd('Alan'));
    expect(first.intent).toEqual({ type: 'textTyped', showId: 4 });
    expect(first.nav.edit?.text).toEqual(textAtEnd('Alan'));
    expect(applyTextInput(first.nav, textAtEnd('Alans')).intent).toBeUndefined();
  });

  /** The name field with a name of 20 characters, the most it takes: before `textOpen` and after it. */
  const fullAsked = (): SettingsNav => act(general(), 'ok', stopped, { ...values, userName: 'a'.repeat(20) }).nav;
  /** The name field with no text: before `textOpen` and after it. */
  const emptyAsked = (): SettingsNav => act(general(), 'ok').nav;
  const emptyOpened = (): SettingsNav => message(emptyAsked(), { type: 'textOpen', showId: 4, field: 'userName' }).nav;

  it('a deleted character of a physical keyboard sends textTyped once (E02-REQ-23)', () => {
    const first = applyTextInput(opened(), textAtEnd('Al'));
    expect(first.intent).toEqual({ type: 'textTyped', showId: 4 });
    expect(first.nav.edit?.text).toEqual(textAtEnd('Al'));
    // No second event of the show sends it again.
    expect(applyTextInput(first.nav, textAtEnd('A')).intent).toBeUndefined();
    expect(applyTextInput(first.nav, textAtEnd('Alx')).intent).toBeUndefined();
    expect(applyTextInput(first.nav, textAtEnd('a'.repeat(21))).intent).toBeUndefined();
  });

  it('a character that a full field refuses sends textTyped once (E02-REQ-23)', () => {
    // The panel fills the field: a physical keyboard would send textTyped before the field is full.
    let full = opened();
    for (let i = 0; i < 25; i++) full = message(full, { type: 'textInsert', showId: 4, text: 'a' }).nav;
    const value = full.edit!.text.value;
    expect(value).toHaveLength(20);
    const refused = applyTextInput(full, textAtEnd(`${value}a`));
    expect(refused.intent).toEqual({ type: 'textTyped', showId: 4 });
    expect(refused.nav.edit?.text).toEqual(full.edit?.text);
    expect(applyTextInput(refused.nav, textAtEnd(`${value}a`)).intent).toBeUndefined();
    expect(applyTextInput(refused.nav, textAtEnd(value.slice(0, -1))).intent).toBeUndefined();
  });

  it('a deleted or a refused character before textOpen sends textTyped after it (E02-REQ-23)', () => {
    for (const early of [
      applyTextInput(asked(), textAtEnd('Al')),
      applyTextInput(fullAsked(), textAtEnd('a'.repeat(21))),
    ]) {
      expect(early.intent).toBeUndefined();
      const step = message(early.nav, { type: 'textOpen', showId: 4, field: 'userName' });
      expect(step.intent).toEqual({ type: 'textTyped', showId: 4 });
      expect(step.nav.edit?.text).toEqual(early.nav.edit?.text);
    }
  });

  it('a delete in an empty field and the characters of the panel send no textTyped (E02-REQ-23)', () => {
    const empty = applyTextInput(emptyOpened(), textAtEnd(''));
    expect(empty.intent).toBeUndefined();
    // The next character of the physical keyboard sends it.
    expect(applyTextInput(empty.nav, textAtEnd('a')).intent).toEqual({ type: 'textTyped', showId: 4 });
    const early = applyTextInput(emptyAsked(), textAtEnd(''));
    expect(message(early.nav, { type: 'textOpen', showId: 4, field: 'userName' }).intent).toBeUndefined();
    // The panel: in an empty field, in a field with text and in a full one.
    let nav = emptyOpened();
    expect(message(nav, { type: 'textDelete', showId: 4 }).intent).toBeUndefined();
    for (let i = 0; i < 25; i++) {
      const step = message(nav, { type: 'textInsert', showId: 4, text: 'a' });
      expect(step.intent).toBeUndefined();
      nav = step.nav;
    }
    expect(message(nav, { type: 'textDelete', showId: 4 }).intent).toBeUndefined();
  });

  it('a character before textOpen sends textTyped after it', () => {
    const early = applyTextInput(asked(), textAtEnd('Alan'));
    expect(early.intent).toBeUndefined();
    const step = message(early.nav, { type: 'textOpen', showId: 4, field: 'userName' });
    expect(step.intent).toEqual({ type: 'textTyped', showId: 4 });
    expect(step.nav.edit?.text).toEqual(textAtEnd('Alan'));
  });

  it('a physical keyboard does not pass the limit; the refused text gives a new object to draw again', () => {
    const full = applyTextInput(opened(), textAtEnd('a'.repeat(20))).nav;
    const refused = applyTextInput(full, textAtEnd('a'.repeat(21))).nav;
    expect(refused.edit?.text).toEqual(full.edit?.text);
    expect(refused.edit?.text).not.toBe(full.edit?.text);
    expect(applyTextInput(initialSettingsNav, textAtEnd('a'))).toEqual({ nav: initialSettingsNav });
  });
});

describe('the language and the start with Windows (E01-REQ-11, E01-REQ-13)', () => {
  const onLanguage = (): SettingsNav => walk(list(), 'down', 'down', 'down', 'right');
  const onAutostart = (): SettingsNav => walk(onLanguage(), 'down', 'down');
  const dialog = (): SettingsNav => act(onLanguage(), 'ok').nav;
  const saved = (nav: SettingsNav, ok = true): SettingsNav =>
    applySettingResult(nav, { changeId: 's1', ok, errorCode: ok ? null : 'preferencesWriteFailed', args: null });
  const autostart = (enabled: boolean | null, problem: ShellSettings['autostart']['problem']): ShellSettings => ({
    ...values,
    autostart: { enabled, problem },
  });

  it('OK on "Language" opens the list with the focus on the current choice', () => {
    expect(dialog().dialog).toEqual({ kind: 'language', option: 'pl' });
    expect(act(onLanguage(), 'ok', stopped, { ...values, languageChoice: 'auto' }).nav.dialog).toEqual({ kind: 'language', option: 'auto' });
    for (const phase of ['long', 'repeat'] as const) {
      expect(applySettingsAction(onLanguage(), action('ok', phase), values, stopped)).toEqual({ nav: onLanguage() });
    }
  });

  it('Up and Down stop at the ends of the list, Back closes it and Home closes the settings', () => {
    expect(walk(dialog(), 'up').dialog).toEqual({ kind: 'language', option: 'auto' });
    expect(walk(dialog(), 'up', 'up').dialog).toEqual({ kind: 'language', option: 'auto' });
    expect(walk(dialog(), 'down', 'down').dialog).toEqual({ kind: 'language', option: 'en' });
    expect(walk(dialog(), 'left')).toEqual(dialog());
    expect(walk(dialog(), 'back')).toEqual(onLanguage());
    expect(walk(dialog(), 'home')).toMatchObject({ open: false, dialog: null });
  });

  it('a new choice goes once and the dialog closes; the same choice only closes it', () => {
    const step = act(walk(dialog(), 'down'), 'ok');
    expect(changeOf(step)).toEqual({ kind: 'setLanguage', language: 'en' });
    expect(step.nav).toMatchObject({ dialog: null, view: 'pane', section: 'general', generalRow: 'language' });
    expect(act(dialog(), 'ok')).toEqual({ nav: onLanguage() });
    expect(saved(step.nav).notice).toEqual({ changeId: 's1', kind: 'saved' });
  });

  it('OK does nothing while the change waits, and a failed write lets the next choice go', () => {
    const sent = act(walk(dialog(), 'down'), 'ok').nav;
    expect(shownLanguage(sent, values)).toBe('en');
    expect(act(sent, 'ok')).toEqual({ nav: sent });
    const failed = saved(sent, false);
    expect(failed.notice).toEqual({ changeId: 's1', kind: 'saveFailed' });
    expect(shownLanguage(failed, values)).toBe('pl');
    expect(changeOf(act(walk(act(failed, 'ok').nav, 'down'), 'ok'))).toEqual({ kind: 'setLanguage', language: 'en' });
  });

  it('OK on the start with Windows asks for the other value', () => {
    expect(changeOf(act(onAutostart(), 'ok'))).toEqual({ kind: 'setAutostart', enabled: false });
    expect(changeOf(act(onAutostart(), 'ok', stopped, autostart(false, null)))).toEqual({ kind: 'setAutostart', enabled: true });
    const sent = act(onAutostart(), 'ok').nav;
    expect(shownAutostart(sent, values)).toBe(false);
    expect(act(sent, 'ok')).toEqual({ nav: sent });
    const refused = applySettingResult(sent, { changeId: 's1', ok: false, errorCode: 'autostartFailed', args: null });
    expect(refused.notice).toEqual({ changeId: 's1', kind: 'saveFailed' });
    expect(shownAutostart(refused, values)).toBe(true);
  });

  it('the row without a value or with a task that cannot be used takes the focus and no OK; a refused change leaves it active', () => {
    for (const settings of [autostart(null, null), autostart(false, 'taskUnavailable'), autostart(null, 'unreadable')]) {
      expect(act(onAutostart(), 'ok', stopped, settings)).toEqual({ nav: onAutostart() });
    }
    expect(changeOf(act(onAutostart(), 'ok', stopped, autostart(true, 'changeRefused')))).toEqual({ kind: 'setAutostart', enabled: false });
  });

  it('a click is OK on its element, and a click outside the list does nothing', () => {
    const click = (nav: SettingsNav, target: Parameters<typeof applySettingsClick>[1]) => applySettingsClick(nav, target, values, stopped);
    const general = walk(list(), 'down', 'down', 'down', 'ok');
    expect(click(general, { kind: 'language' }).nav.dialog).toEqual({ kind: 'language', option: 'pl' });
    expect(changeOf(click(general, { kind: 'autostart' }))).toEqual({ kind: 'setAutostart', enabled: false });
    expect(changeOf(click(dialog(), { kind: 'languageOption', option: 'auto' }))).toEqual({ kind: 'setLanguage', language: 'auto' });
    for (const target of [{ kind: 'userName' }, { kind: 'language' }, { kind: 'dialogButton', button: 'confirm' }] as const) {
      expect(click(dialog(), target)).toEqual({ nav: dialog() });
    }
    expect(click(general, { kind: 'languageOption', option: 'en' })).toEqual({ nav: general });
  });

  it('gives no line for a result after the settings closed', () => {
    const closed = walk(act(onAutostart(), 'ok').nav, 'home');
    expect(applySettingResult(closed, { changeId: 's1', ok: false, errorCode: 'autostartFailed', args: null }).notice).toBeNull();
  });
});

describe('a new website tile (E02-REQ-01, E02-REQ-02, E02-REQ-03)', () => {
  const builtIn: SettingsTile = { appId: 'netflix', category: 'video', kind: 'service', title: 'Netflix', hidden: false, url: null, own: false, programName: null, elevated: false };
  const known: ShellSettings = { ...values, tiles: [builtIn] };
  const message = (nav: SettingsNav, text: TextMessage): SettingsStep => applyTextMessage(nav, text);
  /** The subpage of a new tile, from the first row of the tile list. */
  const addKind = (): SettingsNav => walk(list(), 'ok', 'ok');
  /** The form with its address field asked for: "Website" is the row under "Windows app". */
  const asked = (): SettingsStep => act(walk(addKind(), 'down'), 'ok');

  /** The field of `step` takes `value` and Core accepts it with `answer`; the step of `textClose`. */
  const accept = (step: SettingsStep, value: string, answer: Partial<Extract<TextMessage, { type: 'textResult' }>> = {}): SettingsStep => {
    const field = step.nav.edit!.field;
    let nav = message(step.nav, { type: 'textOpen', showId: 4, field }).nav;
    nav = applyTextInput(nav, textAtEnd(value)).nav;
    const commit = message(nav, { type: 'textFinish', showId: 4 });
    expect(commit.intent).toMatchObject({ type: 'commitText', field, value });
    nav = message(commit.nav, { type: 'textResult', showId: 4, ok: true, errorCode: null, ...answer }).nav;
    return message(nav, { type: 'textClose', showId: 4, reason: 'accepted' });
  };
  const site = { url: 'https://example.com', suggestedTitle: 'example.com', knownService: null };
  const netflix = { url: 'https://netflix.com', suggestedTitle: 'netflix.com', knownService: 'netflix' };
  const filled = (answer: { url: string; suggestedTitle: string; knownService: string | null } = site): SettingsStep =>
    accept(asked(), answer.url, answer);
  const added = (step: SettingsStep) => (step.intent?.type === 'changeSetting' ? step.intent.change : undefined);

  it('OK on "Add a tile" opens the kinds; Back returns to that row', () => {
    expect(addKind()).toMatchObject({ view: 'addKind', row: null, form: null });
    expect(walk(addKind(), 'back')).toMatchObject({ view: 'pane', row: null });
    expect(walk(addKind(), 'left', 'up', 'right')).toEqual(addKind());
  });

  it('OK on "Website" opens the form with the address field and asks for its keyboard with the length', () => {
    const step = asked();
    expect(step.intent).toEqual({ type: 'openTextField', field: 'siteAddress', appId: null, length: 0 });
    expect(step.nav).toMatchObject({ view: 'website', form: { url: null, category: 'video', row: 'address' } });
  });

  it('the accepted address gives the suggested name, the tab Video and the focus on "Add a tile", with no line', () => {
    const step = filled();
    expect(step.intent).toBeUndefined();
    expect(step.nav).toMatchObject({ edit: null, dialog: null, notice: null, pending: {} });
    expect(step.nav.form).toMatchObject({ url: 'https://example.com', suggestedName: 'example.com', ownName: null, category: 'video', row: 'add' });
  });

  it('a refused address keeps the field with the error', () => {
    let nav = message(asked().nav, { type: 'textOpen', showId: 4, field: 'siteAddress' }).nav;
    nav = message(nav, { type: 'textFinish', showId: 4 }).nav;
    nav = message(nav, { type: 'textResult', showId: 4, ok: false, errorCode: 'invalidAddress' }).nav;
    expect(nav.edit).toMatchObject({ error: 'invalidAddress' });
    expect(nav.form).toMatchObject({ url: null });
    expect(nav.pending).toEqual({});
  });

  it('after Back before the keyboard, "Add a tile" without an address opens the address field and sends no change', () => {
    const nav = walk(asked().nav, 'back', 'down', 'down', 'down');
    expect(nav).toMatchObject({ view: 'website', edit: null, form: { row: 'add', url: null } });
    const again = act(nav, 'ok');
    expect(again.intent).toEqual({ type: 'openTextField', field: 'siteAddress', appId: null, length: 0 });
    expect(again.nav.pending).toEqual({});
    expect(walk(nav, 'back')).toMatchObject({ view: 'addKind', form: null });
  });

  it('a name of the user stays over a new address; an empty one brings back the suggested name', () => {
    const onName = walk(filled().nav, 'up', 'up');
    const field = act(onName, 'ok');
    expect(field.intent).toEqual({ type: 'openTextField', field: 'tileTitle', appId: null, length: 11 });
    const named = accept(field, 'Cinema').nav;
    expect(named.form).toMatchObject({ ownName: 'Cinema', row: 'name' });
    expect(named.notice).toBeNull();
    const again = accept(act(walk(named, 'up'), 'ok'), 'https://other.example', { url: 'https://other.example', suggestedTitle: 'other.example' }).nav;
    expect(again.form).toMatchObject({ ownName: 'Cinema', suggestedName: 'other.example' });
    expect(accept(act(walk(again, 'up', 'up'), 'ok'), '').nav.form).toMatchObject({ ownName: null });
  });

  it('the suggested name, taken as it is, follows the next address', () => {
    const unchanged = accept(act(walk(filled().nav, 'up', 'up'), 'ok'), 'example.com').nav;
    expect(unchanged.form).toMatchObject({ ownName: null, suggestedName: 'example.com' });
    const again = accept(act(walk(unchanged, 'up'), 'ok'), 'https://other.example', { url: 'https://other.example', suggestedTitle: 'other.example' }).nav;
    expect(formName(again.form!)).toBe('other.example');
  });

  it('the tab list takes a choice with OK and none with Back', () => {
    const open = walk(filled().nav, 'up', 'ok');
    expect(open.dialog).toEqual({ kind: 'tab', option: 'video' });
    expect(walk(open, 'down', 'ok')).toMatchObject({ dialog: null, form: { category: 'audio' } });
    expect(walk(open, 'down', 'back')).toMatchObject({ dialog: null, form: { category: 'video' } });
  });

  it('"Add a tile" sends one addWebsite and takes no second choice; the result opens the page of the new tile with "saved"', () => {
    const step = act(filled().nav, 'ok');
    expect(added(step)).toEqual({ kind: 'addWebsite', url: 'https://example.com', title: 'example.com', category: 'video' });
    expect(act(step.nav, 'ok')).toEqual({ nav: step.nav });
    const changeId = step.nav.form!.changeId!;
    const site: SettingsTile = { appId: 'site-0a1b2c3d', category: 'video', kind: 'website', title: 'example.com', hidden: false, url: 'https://example.com', own: true, programName: null, elevated: false };
    const result = { changeId, ok: true, errorCode: null, args: { appId: site.appId } } as const;
    const opened = applySettingResult(step.nav, result, { ...values, tiles: [site] });
    expect(opened).toMatchObject({ view: 'tile', row: site.appId, pageRow: 'switch', form: null, notice: { changeId, kind: 'saved' } });
    expect(walk(opened, 'back')).toMatchObject({ view: 'pane' });
    // A tile that the last settings do not have: the list of the tiles, with the line.
    expect(applySettingResult(step.nav, result, known)).toMatchObject({ view: 'pane', section: 'tiles', row: null, form: null, notice: { kind: 'saved' } });
    // Back from the form before the answer: only the line.
    const left = walk(step.nav, 'back', 'back');
    expect(applySettingResult(left, result, { ...values, tiles: [site] })).toMatchObject({ view: 'pane', form: null, notice: { kind: 'saved' } });
  });

  it('leaving the form sends nothing, and the next one is empty with the tab Video', () => {
    const audio = walk(filled().nav, 'up', 'ok', 'down', 'ok');
    expect(audio.form).toMatchObject({ category: 'audio' });
    const out = act(audio, 'back');
    expect(out.intent).toBeUndefined();
    expect(act(walk(out.nav, 'back', 'ok', 'down'), 'ok').nav.form).toMatchObject({ url: null, ownName: null, category: 'video', consents: [] });
    // Home closes the settings, and the form goes with them.
    expect(openSettings(closeSettings(audio))).toMatchObject({ view: 'list', form: null, edit: null, dialog: null });
  });

  it('a failed write keeps the form with its values and says so', () => {
    const step = act(filled().nav, 'ok');
    const changeId = step.nav.form!.changeId!;
    const failed = applySettingResult(step.nav, { changeId, ok: false, errorCode: 'preferencesWriteFailed', args: null });
    expect(failed).toMatchObject({ view: 'website', form: { url: 'https://example.com', changeId: null }, notice: { kind: 'saveFailed' } });
  });

  it('a service with a built-in tile asks after the keyboard, with the focus on "Show the built-in tile"', () => {
    expect(filled(netflix).nav.dialog).toEqual({ kind: 'knownService', appId: 'netflix', option: 'show' });
  });

  it('"Show the built-in tile" opens its page, and shows a hidden tile', () => {
    const open = filled(netflix).nav;
    const shown = act(open, 'ok', stopped, known);
    expect(shown.intent).toBeUndefined();
    expect(shown.nav).toMatchObject({ view: 'tile', row: 'netflix', pageRow: 'switch', form: null, dialog: null });
    const hidden = act(open, 'ok', stopped, { ...values, tiles: [{ ...builtIn, hidden: true }] });
    expect(added(hidden)).toEqual({ kind: 'setTileHidden', appId: 'netflix', hidden: false });
    expect(hidden.nav).toMatchObject({ view: 'tile', row: 'netflix' });
  });

  it('"Add the website anyway" goes back to "Add a tile" and does not ask about this service again', () => {
    const kept = walk(filled(netflix).nav, 'down', 'ok');
    expect(kept).toMatchObject({ view: 'website', dialog: null, form: { row: 'add', consents: ['netflix'] } });
    expect(added(act(kept, 'ok'))).toMatchObject({ kind: 'addWebsite', url: 'https://netflix.com' });
    // Another address of the same service asks no more (UX-30).
    expect(accept(act(walk(kept, 'up', 'up', 'up'), 'ok'), netflix.url, netflix).nav.dialog).toBeNull();
    // Another service with a built-in tile still asks.
    const prime = { url: 'https://primevideo.com', suggestedTitle: 'primevideo.com', knownService: 'prime' };
    expect(accept(act(walk(kept, 'up', 'up', 'up'), 'ok'), prime.url, prime).nav.dialog).toEqual({ kind: 'knownService', appId: 'prime', option: 'show' });
  });

  it('"Cancel" and Back go back to the address, and "Add a tile" asks again', () => {
    for (const kinds of [['down', 'down', 'ok'], ['back']] as const) {
      const kept = walk(filled(netflix).nav, ...kinds);
      expect(kept).toMatchObject({ view: 'website', dialog: null, form: { row: 'address', url: 'https://netflix.com', consents: [] } });
      expect(act(walk(kept, 'down', 'down', 'down'), 'ok').nav.dialog).toEqual({ kind: 'knownService', appId: 'netflix', option: 'show' });
    }
  });

  it('clicks do what OK does on the same elements', () => {
    const click = (nav: SettingsNav, target: Parameters<typeof applySettingsClick>[1]) => applySettingsClick(nav, target, known, stopped);
    expect(click(walk(list(), 'ok'), { kind: 'addTile' }).nav).toMatchObject({ view: 'addKind' });
    expect(click(addKind(), { kind: 'websiteKind' }).intent).toMatchObject({ field: 'siteAddress' });
    expect(click(addKind(), { kind: 'programKind' }).intent).toEqual({ type: 'requestPrograms' });
    expect(added(click(filled().nav, { kind: 'formRow', row: 'add' }))).toMatchObject({ kind: 'addWebsite' });
    const dialog = filled(netflix).nav;
    expect(click(dialog, { kind: 'formRow', row: 'add' })).toEqual({ nav: dialog });
    expect(click(dialog, { kind: 'knownOption', option: 'add' }).nav.form).toMatchObject({ consents: ['netflix'] });
    const tabs = walk(filled().nav, 'up', 'ok');
    expect(click(tabs, { kind: 'tabOption', option: 'game' }).nav.form).toMatchObject({ category: 'game' });
  });
});

describe('the address of a website tile (E02-REQ-12)', () => {
  const web: SettingsTile = { appId: 'site-0a1b2c3d', category: 'video', kind: 'website', title: 'Kino', hidden: false, url: 'https://old.example', own: true, programName: null, elevated: false };
  const sites: ShellSettings = { ...values, tiles: [web] };
  const step = (nav: SettingsNav, kind: Action['kind']) => act(nav, kind, stopped, sites);
  const page = (): SettingsNav => (['ok', 'down', 'ok'] as const).reduce((nav, kind) => step(nav, kind).nav, list());
  const onAddress = (): SettingsNav => (['down', 'down', 'down', 'down'] as const).reduce((nav, kind) => step(nav, kind).nav, page());

  it('is the row after "Change the order", only for a website', () => {
    expect(onAddress().pageRow).toBe('address');
    expect(walk(tilePage(), 'down', 'down', 'down').pageRow).toBe('order');
  });

  it('OK opens its field with the address, and the accepted one goes to Core after the keyboard', () => {
    const field = step(onAddress(), 'ok');
    expect(field.intent).toEqual({ type: 'openTextField', field: 'siteAddress', appId: web.appId });
    let nav = applyTextMessage(field.nav, { type: 'textOpen', showId: 4, field: 'siteAddress' }).nav;
    expect(nav.edit?.text.value).toBe('https://old.example');
    nav = applyTextMessage(nav, { type: 'textFinish', showId: 4 }).nav;
    // The address of a service with a built-in tile asks no question on the page of a tile.
    nav = applyTextMessage(nav, { type: 'textResult', showId: 4, ok: true, errorCode: null, url: 'https://new.example', knownService: 'netflix' }).nav;
    const closed = applyTextMessage(nav, { type: 'textClose', showId: 4, reason: 'accepted' });
    expect(closed.intent).toMatchObject({ type: 'changeSetting', change: { kind: 'setWebsiteUrl', appId: web.appId, url: 'https://new.example' } });
    expect(closed.nav).toMatchObject({ view: 'tile', edit: null, dialog: null });
  });

  it('a click on the row asks for its field', () => {
    const clicked = applySettingsClick(page(), { kind: 'address' }, sites, stopped);
    expect(clicked.intent).toEqual({ type: 'openTextField', field: 'siteAddress', appId: web.appId });
    expect(clicked.nav).toMatchObject({ view: 'tile', pageRow: 'address' });
  });

  it('a failed write stays on the page and says so', () => {
    let nav = applyTextMessage(step(onAddress(), 'ok').nav, { type: 'textOpen', showId: 4, field: 'siteAddress' }).nav;
    nav = applyTextMessage(nav, { type: 'textFinish', showId: 4 }).nav;
    nav = applyTextMessage(nav, { type: 'textResult', showId: 4, ok: true, errorCode: null, url: 'https://new.example' }).nav;
    const sent = applyTextMessage(nav, { type: 'textClose', showId: 4, reason: 'accepted' });
    const changeId = sent.intent?.type === 'changeSetting' ? sent.intent.changeId : '';
    const failed = applySettingResult(sent.nav, { changeId, ok: false, errorCode: 'preferencesWriteFailed', args: null }, sites);
    expect(failed).toMatchObject({ view: 'tile', row: web.appId, pageRow: 'address', edit: null, pending: {}, notice: { changeId, kind: 'saveFailed' } });
  });

  it('a cancelled field sends nothing', () => {
    const field = step(onAddress(), 'ok');
    const opened = applyTextMessage(field.nav, { type: 'textOpen', showId: 4, field: 'siteAddress' }).nav;
    const closed = applyTextMessage(opened, { type: 'textClose', showId: 4, reason: 'cancelled' });
    expect(closed.intent).toBeUndefined();
    expect(closed.nav.edit).toBeNull();
  });
});

describe('the tab and the removal of an own tile (E02-REQ-12, E02-REQ-13)', () => {
  const site = (appId: string, category: SettingsTile['category'] = 'video'): SettingsTile => ({ appId, category, kind: 'website', title: appId, hidden: false, url: `https://${appId}.example`, own: true, programName: null, elevated: false });
  const own: ShellSettings = { ...values, tiles: [row('netflix', 'video'), site('site-a'), site('site-b'), site('site-c', 'audio')] };
  const step = (nav: SettingsNav, kind: Action['kind'], settings: ShellSettings = own) => act(nav, kind, stopped, settings);
  const go = (nav: SettingsNav, ...kinds: Action['kind'][]): SettingsNav => kinds.reduce((state, kind) => step(state, kind).nav, nav);
  const pageOf = (appId: string): SettingsNav => ({ ...openSettings(initialSettingsNav), view: 'tile', row: appId });
  const onRow = (appId: string, pageRow: PageRow): SettingsNav => ({ ...pageOf(appId), pageRow });
  const click = (nav: SettingsNav, target: Parameters<typeof applySettingsClick>[1]) => applySettingsClick(nav, target, own, stopped);

  it('the rows of an own tile are in the order of the mockup, and a tile of apps.json has neither of the two', () => {
    expect(pageRows(own.tiles[1]!)).toEqual(['switch', 'name', 'tab', 'order', 'address', 'remove']);
    expect(pageRows(own.tiles[0]!)).toEqual(['switch', 'name', 'order']);
    expect(pageRows({ kind: 'program', own: true, programName: 'Radio', url: null })).toEqual(['switch', 'name', 'tab', 'order', 'program', 'remove']);
    expect(go(pageOf('netflix'), 'down', 'down', 'down', 'down').pageRow).toBe('order');
    expect(go(pageOf('site-a'), 'down', 'down', 'down', 'down', 'down', 'down').pageRow).toBe('remove');
  });

  it('a tab from the list sends setTileCategory only when it differs, and the row shows it while it waits', () => {
    const open = step(onRow('site-a', 'tab'), 'ok').nav;
    expect(open.dialog).toEqual({ kind: 'tab', option: 'video', appId: 'site-a' });
    expect(step(open, 'ok')).toEqual({ nav: { ...open, dialog: null } });
    expect(step(open, 'back')).toEqual({ nav: { ...open, dialog: null } });
    const sent = step(go(open, 'down'), 'ok');
    expect(changeOf(sent)).toEqual({ kind: 'setTileCategory', appId: 'site-a', category: 'audio' });
    expect(sent.nav).toMatchObject({ view: 'tile', row: 'site-a', pageRow: 'tab', dialog: null });
    expect(shownCategory(sent.nav, own.tiles[1]!)).toBe('audio');
    // The change that waits blocks the row of the tab and the move, not the name.
    expect(step(sent.nav, 'ok')).toEqual({ nav: sent.nav });
    expect(step({ ...sent.nav, pageRow: 'order' }, 'ok').nav.move).toBeNull();
    expect(step({ ...sent.nav, pageRow: 'name' }, 'ok').intent).toMatchObject({ type: 'openTextField' });
    // The click chooses the same way.
    const clicked = click(open, { kind: 'tabOption', option: 'game' });
    expect(changeOf(clicked)).toEqual({ kind: 'setTileCategory', appId: 'site-a', category: 'game' });
    expect(click(pageOf('site-a'), { kind: 'tileTab' }).nav.dialog).toEqual({ kind: 'tab', option: 'video', appId: 'site-a' });
  });

  it('the tab of a new website still goes to the form, with no Intent', () => {
    const form: SettingsNav = { ...openSettings(initialSettingsNav), view: 'website', form: { ...NEW_WEBSITE_FORM, url: 'https://x.example' }, dialog: { kind: 'tab', option: 'audio' } };
    const chosen = step(form, 'ok');
    expect(chosen.intent).toBeUndefined();
    expect(chosen.nav.form).toMatchObject({ category: 'audio', url: 'https://x.example' });
  });

  it('"Remove the tile" asks with the focus on "Cancel"; "Cancel" and Back send nothing', () => {
    const open = step(onRow('site-a', 'remove'), 'ok');
    expect(open.intent).toBeUndefined();
    expect(open.nav.dialog).toEqual({ kind: 'remove', appId: 'site-a', button: 'cancel' });
    for (const kind of ['ok', 'back'] as const) {
      const closed = step(open.nav, kind);
      expect(closed.intent).toBeUndefined();
      expect(closed.nav).toMatchObject({ dialog: null, view: 'tile', pageRow: 'remove' });
    }
    const clicked = click(open.nav, { kind: 'dialogButton', button: 'cancel' });
    expect(clicked.intent).toBeUndefined();
    expect(clicked.nav.dialog).toBeNull();
  });

  it('the consent sends one removeTile, and then OK is blocked on the whole page while Back works', () => {
    const open = step(onRow('site-a', 'remove'), 'ok').nav;
    const sent = step(go(open, 'down'), 'ok');
    expect(changeOf(sent)).toEqual({ kind: 'removeTile', appId: 'site-a' });
    expect(sent.nav.dialog).toBeNull();
    for (const pageRow of ['switch', 'name', 'tab', 'order', 'address', 'remove'] as const) {
      const blocked = step({ ...sent.nav, pageRow }, 'ok');
      expect(blocked).toEqual({ nav: { ...sent.nav, pageRow } });
    }
    expect(step(sent.nav, 'back').nav.view).toBe('pane');
    // A click on the confirm button sends the same.
    expect(changeOf(click(open, { kind: 'dialogButton', button: 'confirm' }))).toEqual({ kind: 'removeTile', appId: 'site-a' });
  });

  it('a removal forgets the hide of the tile that waits, so a failed close leaves the switch free', () => {
    const hiding: SettingsNav = { ...onRow('site-a', 'remove'), lastChange: 1, pending: { s1: { change: { kind: 'setTileHidden', appId: 'site-a', hidden: true }, quiet: false } } };
    const sent = step(go(step(hiding, 'ok').nav, 'down'), 'ok').nav;
    expect(Object.keys(sent.pending)).toEqual(['s2']);
    const failed = applySettingResult(sent, { changeId: 's2', ok: false, errorCode: 'appCloseFailed', args: { name: 'site-a' } }, own);
    expect(failed.pending).toEqual({});
    expect(changeOf(step({ ...failed, pageRow: 'switch' }, 'ok'))).toEqual({ kind: 'setTileHidden', appId: 'site-a', hidden: true });
  });

  const without = (appId: string): ShellSettings => ({ ...own, tiles: own.tiles.filter((tile) => tile.appId !== appId) });

  it.each([
    ['site-a', 'site-b'],
    ['site-c', 'site-b'],
  ])('when %s goes, the list shows the focus on the neighbor %s', (gone, neighbor) => {
    expect(settingsArrived(onRow(gone, 'remove'), own, without(gone))).toMatchObject({ view: 'pane', row: neighbor });
  });

  it('when the only tile goes, the focus is on "Add a tile"', () => {
    const only: ShellSettings = { ...own, tiles: [site('site-a')] };
    expect(settingsArrived(onRow('site-a', 'remove'), only, { ...only, tiles: [] })).toMatchObject({ view: 'pane', row: null });
  });

  it('a removal clears its dialog, its move and its field, and another message keeps the screen', () => {
    const nav: SettingsNav = {
      ...onRow('site-a', 'remove'),
      dialog: { kind: 'remove', appId: 'site-a', button: 'cancel' },
      edit: { field: 'tileTitle', appId: 'site-a', showId: 1, text: textAtEnd('x'), error: null, changeId: null, typed: false, accepted: null },
      move: { category: 'video', appIds: ['netflix', 'site-a', 'site-b'] },
    };
    expect(settingsArrived(nav, own, without('site-a'))).toMatchObject({ view: 'pane', row: 'site-b', dialog: null, edit: null, move: null });
    expect(settingsArrived(nav, own, own)).toBe(nav);
    expect(settingsArrived(nav, own, without('site-b'))).toBe(nav);
    const closed = closeSettings(nav);
    expect(settingsArrived(closed, own, without('site-a'))).toBe(closed);
  });
});

describe('the program list (E02-REQ-15, E02-REQ-16, E02-REQ-12)', () => {
  const program = (name: string, tileAppId: string | null = null): ShellProgram => ({ programKey: `key-${name}`, name, icon: null, tileAppId });
  const own = (appId: string, programName: string, hidden = false): SettingsTile => ({ appId, category: 'video', kind: 'program', title: programName, hidden, url: null, own: true, programName, elevated: false });
  const radio = own('program-0a1b2c3d', 'Radio');
  const player = own('program-11111111', 'Player', true);
  const known: ShellSettings = { ...values, tiles: [row('netflix', 'video'), radio, player] };
  const installed = [program('7-Zip'), program('Ala'), program('Amp'), program('Ćma'), program('Player', player.appId), program('Radio', radio.appId), program('Zed')];

  const step = (nav: SettingsNav, kind: Action['kind'], phase: Action['phase'] = 'press', settings: ShellSettings = known) =>
    applySettingsAction(nav, action(kind, phase), settings, stopped);
  const go = (nav: SettingsNav, ...kinds: Action['kind'][]): SettingsNav => kinds.reduce((state, kind) => step(state, kind).nav, nav);
  /** The subpage of a new tile. */
  const addKind = (): SettingsNav => go(list(), 'ok', 'ok');
  /** The list of "Add a tile", while Core reads. */
  const loading = (): SettingsNav => go(addKind(), 'ok');
  const added = (): SettingsNav => programsArrived(loading(), { programs: installed, moonlightProgramKey: null });
  const onPage = (appId: string): SettingsNav => ({ ...openSettings(initialSettingsNav), view: 'tile', row: appId, pageRow: 'program' });
  const changed = (appId: string): SettingsNav => programsArrived(go(onPage(appId), 'ok'), { programs: installed, moonlightProgramKey: null });
  const onKey = (nav: SettingsNav, name: string): SettingsNav => ({ ...nav, picker: { ...nav.picker!, key: `key-${name}` } });
  const focusedName = (nav: SettingsNav): string | null => installed.find((candidate) => candidate.programKey === nav.picker?.key)?.name ?? null;

  it('the subpage of a new tile starts on "Windows app", and Up and Down stop at its three rows', () => {
    expect(addKind().kindRow).toBe('program');
    expect(go(addKind(), 'down').kindRow).toBe('website');
    expect(go(addKind(), 'down', 'down', 'down').kindRow).toBe('moonlightGame');
    expect(go(addKind(), 'down', 'up', 'up').kindRow).toBe('program');
  });

  it('OK on "Windows app" asks Core for the list, and only Back works while Core reads', () => {
    const asked = step(addKind(), 'ok');
    expect(asked.intent).toEqual({ type: 'requestPrograms' });
    expect(asked.nav).toMatchObject({ view: 'programs', picker: { appId: null, list: null, key: null, changeId: null } });
    for (const kind of ['up', 'down', 'left', 'right', 'ok'] as const) expect(step(asked.nav, kind)).toEqual({ nav: asked.nav });
    expect(go(asked.nav, 'back')).toMatchObject({ view: 'addKind', kindRow: 'program', picker: null });
  });

  it('a list opens on its first row; a second list keeps the focus on its program', () => {
    expect(focusedName(added())).toBe('7-Zip');
    const onAmp = go(added(), 'down', 'down');
    expect(focusedName(programsArrived(onAmp, { programs: [program('Aaa'), ...installed], moonlightProgramKey: null }))).toBe('Amp');
    expect(focusedName(programsArrived(onAmp, { programs: [program('Zed')], moonlightProgramKey: null }))).toBe('Zed');
    expect(programsArrived(added(), { programs: [], moonlightProgramKey: null }).picker).toMatchObject({ list: [], key: null });
  });

  it('a list that comes after the list is closed changes nothing', () => {
    const closed = go(loading(), 'back');
    expect(programsArrived(closed, { programs: installed, moonlightProgramKey: null })).toBe(closed);
    const home = closeSettings(loading());
    expect(programsArrived(home, { programs: installed, moonlightProgramKey: null })).toBe(home);
  });

  it('Up and Down move through the programs and the last row, and stop at the ends', () => {
    expect(focusedName(go(added(), 'up'))).toBe('7-Zip');
    const last = go(added(), ...Array<Action['kind']>(20).fill('down'));
    expect(last.picker!.key).toBeNull();
    expect(focusedName(go(last, 'up'))).toBe('Zed');
    expect(step(last, 'ok')).toEqual({ nav: last });
  });

  it('Right and Left jump to the first row of the next and of the previous letter', () => {
    expect(letterStarts(installed.map((candidate) => candidate.name), 'pl')).toEqual([0, 1, 3, 4, 5, 6]);
    // Without case, each Polish letter is its own group, and the names that do not start with a letter are one group.
    expect(letterStarts(['7-Zip', '#tag', 'Ala', 'ananas', 'Ćma', 'Czat'], 'pl')).toEqual([0, 2, 4, 5]);
    // Without the Polish alphabet, the same letter with a mark is the same letter.
    expect(letterStarts(['Cel', 'Çedille', 'dom'], 'en')).toEqual([0, 2]);
    expect(focusedName(go(added(), 'right'))).toBe('Ala');
    expect(focusedName(go(added(), 'right', 'right'))).toBe('Ćma');
    expect(focusedName(go(onKey(added(), 'Amp'), 'right'))).toBe('Ćma');
    expect(focusedName(go(onKey(added(), 'Amp'), 'left'))).toBe('7-Zip');
    expect(focusedName(go(added(), 'left'))).toBe('7-Zip');
    expect(focusedName(go(onKey(added(), 'Zed'), 'right'))).toBe('Zed');
    const last: SettingsNav = { ...added(), picker: { ...added().picker!, key: null } };
    expect(focusedName(go(last, 'left'))).toBe('Zed');
    expect(go(last, 'right').picker!.key).toBeNull();
  });

  it('OK on a program without a tile sends one addProgram, and no second one while it waits', () => {
    const sent = step(onKey(added(), 'Amp'), 'ok');
    expect(changeOf(sent)).toEqual({ kind: 'addProgram', programKey: 'key-Amp' });
    expect(sent.nav.picker!.changeId).toBe(sent.intent?.type === 'changeSetting' ? sent.intent.changeId : '');
    expect(step(sent.nav, 'ok')).toEqual({ nav: sent.nav });
    // A held OK and a late long press add nothing.
    for (const phase of ['repeat', 'long'] as const) expect(step(onKey(added(), 'Amp'), 'ok', phase).intent).toBeUndefined();
  });

  it('the result of addProgram opens the page of the new tile on the switch, with "saved"', () => {
    const sent = step(onKey(added(), 'Amp'), 'ok').nav;
    const changeId = sent.picker!.changeId!;
    const tile = own('program-22222222', 'Amp');
    const result = { changeId, ok: true, errorCode: null, args: { appId: tile.appId } } as const;
    const opened = applySettingResult(sent, result, { ...known, tiles: [...known.tiles, tile] });
    expect(opened).toMatchObject({ view: 'tile', section: 'tiles', row: tile.appId, pageRow: 'switch', picker: null, notice: { changeId, kind: 'saved' } });
    expect(go(opened, 'back')).toMatchObject({ view: 'pane', row: tile.appId });
    // A tile that the last settings do not have: the list of the tiles, with the line.
    expect(applySettingResult(sent, result, known)).toMatchObject({ view: 'pane', row: null, picker: null, notice: { kind: 'saved' } });
  });

  it('a refused change keeps the list and says so', () => {
    const sent = step(onKey(added(), 'Amp'), 'ok').nav;
    const changeId = sent.picker!.changeId!;
    const failed = applySettingResult(sent, { changeId, ok: false, errorCode: 'unknownProgram', args: null }, known);
    expect(failed).toMatchObject({ view: 'programs', picker: { changeId: null, key: 'key-Amp' }, notice: { changeId, kind: 'saveFailed' } });
    expect(changeOf(step(failed, 'ok'))).toEqual({ kind: 'addProgram', programKey: 'key-Amp' });
  });

  it('OK on a program that has a tile opens that tile, and a hidden one stays hidden', () => {
    for (const [name, tile] of [['Radio', radio], ['Player', player]] as const) {
      const opened = step(onKey(added(), name), 'ok');
      expect(opened.intent).toBeUndefined();
      expect(opened.nav).toMatchObject({ view: 'tile', row: tile.appId, pageRow: 'switch', picker: null });
      expect(go(opened.nav, 'back')).toMatchObject({ view: 'pane', row: tile.appId });
    }
  });

  it('a tile removed behind the open list leaves a program without a tile', () => {
    const open = onKey(added(), 'Radio');
    const next: ShellSettings = { ...known, rev: 2, tiles: [row('netflix', 'video'), player] };
    const after = settingsArrived(open, known, next);
    expect(changeOf(step(after, 'ok', 'press', next))).toEqual({ kind: 'addProgram', programKey: 'key-Radio' });
  });

  it('the row "App" of a tile page opens the list on the program of the tile, and Back returns to that row', () => {
    const asked = step(onPage(radio.appId), 'ok');
    expect(asked.intent).toEqual({ type: 'requestPrograms' });
    expect(asked.nav).toMatchObject({ view: 'programs', picker: { appId: radio.appId } });
    expect(go(asked.nav, 'back')).toMatchObject({ view: 'tile', row: radio.appId, pageRow: 'program', picker: null });
    expect(focusedName(changed(radio.appId))).toBe('Radio');
    // Without its program in the list, the first row.
    expect(focusedName(programsArrived(asked.nav, { programs: [program('Ala')], moonlightProgramKey: null }))).toBe('Ala');
  });

  it('in the list of a tile page, its own program returns without a change, and the program of another tile does nothing', () => {
    const same = step(changed(radio.appId), 'ok');
    expect(same.intent).toBeUndefined();
    expect(same.nav).toMatchObject({ view: 'tile', row: radio.appId, pageRow: 'program', picker: null, notice: null });
    const other = onKey(changed(radio.appId), 'Player');
    expect(step(other, 'ok')).toEqual({ nav: other });
  });

  it('another program sends setProgram, and its result returns to the row "App"', () => {
    const sent = step(onKey(changed(radio.appId), 'Zed'), 'ok');
    expect(changeOf(sent)).toEqual({ kind: 'setProgram', appId: radio.appId, programKey: 'key-Zed' });
    const changeId = sent.nav.picker!.changeId!;
    const saved = applySettingResult(sent.nav, { changeId, ok: true, errorCode: null, args: null }, known);
    expect(saved).toMatchObject({ view: 'tile', row: radio.appId, pageRow: 'program', picker: null, notice: { changeId, kind: 'saved' } });
  });

  it('a removed tile closes its list', () => {
    const open = changed(radio.appId);
    const gone = settingsArrived(open, known, { ...known, rev: 2, tiles: [row('netflix', 'video'), player] });
    expect(gone).toMatchObject({ view: 'pane', picker: null });
  });

  it('clicks do what OK does on the same elements', () => {
    const click = (nav: SettingsNav, target: Parameters<typeof applySettingsClick>[1]) => applySettingsClick(nav, target, known, stopped);
    expect(click(onPage(radio.appId), { kind: 'program' }).intent).toEqual({ type: 'requestPrograms' });
    expect(changeOf(click(added(), { kind: 'programRow', key: 'key-Amp' }))).toEqual({ kind: 'addProgram', programKey: 'key-Amp' });
    expect(click(added(), { kind: 'programRow', key: null }).nav.picker).toMatchObject({ key: null, changeId: null });
  });
});

describe('the page of a computer of Moonlight (AD-29)', () => {
  const computer: SettingsTile = { appId: 'host-1', category: 'game', kind: 'computer', title: 'TEST-PC-1', hidden: false, url: null, own: false, programName: null, elevated: false };
  const settings: ShellSettings = { ...values, tiles: [...values.tiles, computer] };
  const page: SettingsNav = { ...openSettings(initialSettingsNav), view: 'tile', row: 'host-1' };
  const go = (...kinds: Action['kind'][]) => kinds.reduce((nav, kind) => act(nav, kind, stopped, settings).nav, page);

  it('has the switch and the order, and no name', () => {
    expect(pageRows(computer)).toEqual(['switch', 'order']);
    expect(go('down').pageRow).toBe('order');
    expect(go('down', 'down').pageRow).toBe('order');
    expect(go('down', 'up').pageRow).toBe('switch');
  });
});

describe('"Game from Moonlight" (E03-REQ-17)', () => {
  const games = (pinned: string | null = null) => [
    { gameId: 1, title: 'TEST-GAME-1', cover: null, pinnedAppId: pinned },
    { gameId: 2, title: 'TEST-GAME-2', cover: null, pinnedAppId: null },
  ];
  const computers = (list = games()): ShellMoonlight => ({
    rev: 1,
    moonlightAppId: null,
    linkAppId: null,
    refreshing: false,
    program: { state: 'found', version: '6.2.0' },
    openFailure: null,
    computers: [
      { hostId: 'host-1', name: 'TEST-PC-1', state: 'on', listState: 'ready', games: list },
      { hostId: 'host-2', name: 'TEST-PC-2', state: 'off', listState: 'none', games: [] },
    ],
  });
  const step = (nav: SettingsNav, kind: Action['kind'], moonlight: ShellMoonlight | null = computers(), settings = values, now = 0) =>
    applySettingsAction(nav, action(kind), settings, stopped, moonlight, now);
  const go = (nav: SettingsNav, ...kinds: Action['kind'][]) => kinds.reduce((state, kind) => step(state, kind).nav, nav);
  // "Add a tile", then down twice to "Game from Moonlight".
  const kinds = (): SettingsNav => go(walk(list(), 'ok'), 'ok', 'down', 'down');

  it('is inactive with its reason without Moonlight or without computers, and takes neither OK nor a click', () => {
    const none = { ...computers(), computers: [] };
    const missing: ShellMoonlight = { ...computers(), program: { state: 'missing', version: null } };
    expect(gameKind(computers())).toEqual({ active: true, reason: null });
    expect(gameKind(missing)).toEqual({ active: false, reason: 'moonlight.missing' });
    expect(gameKind(none)).toEqual({ active: false, reason: 'settings.moonlight.noComputers' });
    expect(gameKind(null)).toEqual({ active: false, reason: null });
    for (const moonlight of [none, missing]) {
      expect(step(kinds(), 'ok', moonlight)).toEqual({ nav: kinds() });
      const nav = go(walk(list(), 'ok'), 'ok');
      expect(applySettingsClick(nav, { kind: 'moonlightGameKind' }, values, stopped, moonlight)).toEqual({ nav });
    }
  });

  it('leads through the computer to its games, and Back goes back the same way', () => {
    const chosen = go(kinds(), 'ok');
    expect(chosen).toMatchObject({ view: 'gameComputers', gameHost: null });
    const open = go(chosen, 'ok');
    expect(open).toMatchObject({ view: 'games', gamePick: { hostId: 'host-1', gameId: null, changeId: null } });
    expect(go(open, 'back')).toMatchObject({ view: 'gameComputers', gamePick: null, gameHost: 'host-1' });
    expect(go(open, 'back', 'back')).toMatchObject({ view: 'addKind', kindRow: 'moonlightGame' });
  });

  it('OK on a game sends pinGame once, and the new tile opens its page with the line "saved"', () => {
    const open = go(kinds(), 'ok', 'ok', 'down');
    const sent = step(open, 'ok');
    expect(changeOf(sent)).toEqual({ kind: 'pinGame', hostId: 'host-1', gameId: 2 });
    expect(step(sent.nav, 'ok')).toEqual({ nav: sent.nav });
    const added: ShellSettings = { ...values, tiles: [...values.tiles, { ...row('game-0000000a', 'game'), kind: 'pinnedGame' }] };
    const done = applySettingResult(sent.nav, { changeId: 's1', ok: true, errorCode: null, args: { appId: 'game-0000000a' } }, added);
    expect(done).toMatchObject({ view: 'tile', section: 'tiles', row: 'game-0000000a', pageRow: 'switch', gamePick: null, notice: { kind: 'saved' } });
    const failed = applySettingResult(sent.nav, { changeId: 's1', ok: false, errorCode: 'preferencesWriteFailed', args: null }, values);
    expect(failed).toMatchObject({ view: 'games', gamePick: { changeId: null }, notice: { kind: 'saveFailed' } });
  });

  it('OK on a game with a tile opens the page of that tile and writes nothing', () => {
    const tiles: ShellSettings = { ...values, tiles: [...values.tiles, { ...row('game-0000000a', 'game', true), kind: 'pinnedGame' }] };
    const moonlight = computers(games('game-0000000a'));
    const open = applySettingsAction(go(kinds(), 'ok', 'ok'), action('ok'), tiles, stopped, moonlight);
    expect(open).toEqual({ nav: expect.objectContaining({ view: 'tile', row: 'game-0000000a', pageRow: 'switch' }) });
  });

  it('a game that leaves the list under the focus gives it to the one at its place, and OK waits', () => {
    const open = go(kinds(), 'ok', 'ok', 'down');
    const fewer = computers([games()[0]!]);
    const next = moonlightArrived(open, computers(), fewer, 1000);
    expect(next).toMatchObject({ gamePick: { gameId: 1 }, blockedUntil: 1000 + 500 });
    expect(step(next, 'ok', fewer, values, 1400)).toEqual({ nav: next });
    expect(step(next, 'ok', fewer, values, 1500).intent).toBeDefined();
    const gone = { ...computers(), computers: computers().computers.slice(1) };
    expect(moonlightArrived(open, computers(), gone, 0)).toMatchObject({ view: 'gameComputers', gamePick: null });
    expect(moonlightArrived(open, computers(), { ...computers(), computers: [] }, 0)).toMatchObject({ view: 'addKind', kindRow: 'moonlightGame' });
  });

  it('a click on a computer opens the games of that computer', () => {
    const clicked = applySettingsClick(go(kinds(), 'ok'), { kind: 'gameComputerRow', hostId: 'host-2' }, values, stopped, computers());
    expect(clicked.nav).toMatchObject({ view: 'games', gameHost: 'host-2', gamePick: { hostId: 'host-2' } });
  });

  it('a click on a game takes that game for the OK', () => {
    const open = go(kinds(), 'ok', 'ok');
    const clicked = applySettingsClick(open, { kind: 'gameRow', gameId: 2 }, values, stopped, computers());
    expect(changeOf(clicked)).toEqual({ kind: 'pinGame', hostId: 'host-1', gameId: 2 });
  });

  it('an outdated Moonlight shows no games, so OK pins none and Back still works', () => {
    const outdated: ShellMoonlight = { ...computers(), program: { state: 'outdated', version: '5.0.0' } };
    const open = go(kinds(), 'ok', 'ok');
    expect(step(open, 'ok', outdated)).toEqual({ nav: open });
    expect(step(open, 'down', outdated)).toEqual({ nav: open });
    expect(step(open, 'back', outdated).nav.view).toBe('gameComputers');
  });

  it('the focus stays on its game and computer when the lists get another first before any arrow', () => {
    const open = go(kinds(), 'ok', 'ok');
    const reordered = computers([games()[1]!, games()[0]!]);
    expect(moonlightArrived(open, computers(), reordered, 0).gamePick).toMatchObject({ gameId: 1 });
    const chosen = go(kinds(), 'ok');
    const swapped = { ...computers(), computers: [...computers().computers].reverse() };
    expect(moonlightArrived(chosen, computers(), swapped, 0).gameHost).toBe('host-1');
  });

  it('the page of a pinned game has "Unpin" last, which asks nothing and replaces a waiting hide', () => {
    const tile: SettingsTile = { ...row('game-0000000a', 'game'), kind: 'pinnedGame' };
    expect(pageRows(tile)).toEqual(['switch', 'name', 'order', 'unpin']);
    const tiles: ShellSettings = { ...values, tiles: [tile] };
    const page: SettingsNav = { ...openSettings(initialSettingsNav), view: 'tile', row: tile.appId, pageRow: 'switch' };
    const hidden = applySettingsAction(page, action('ok'), tiles, stopped);
    const unpin = applySettingsClick(hidden.nav, { kind: 'unpin' }, tiles, stopped);
    expect(changeOf(unpin)).toEqual({ kind: 'unpinGame', appId: 'game-0000000a' });
    expect(Object.values(unpin.nav.pending).map(({ change }) => change.kind)).toEqual(['unpinGame']);
    expect(applySettingsAction(unpin.nav, action('ok'), tiles, stopped)).toEqual({ nav: unpin.nav });
  });
});
