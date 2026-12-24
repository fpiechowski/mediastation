import { describe, expect, it } from 'vitest';
import type { Action } from '../../contracts/generated/action';
import type { ShellSettings, SettingsTile } from '../../contracts/generated/shell-settings';
import type { ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import {
  applySettingResult,
  applySettingsAction,
  applySettingsClick,
  closeSettings,
  expireSaved,
  initialSettingsNav,
  openSettings,
  shownHidden,
  tileRows,
  type SettingsNav,
  type SettingsStep,
} from './settingsNav';

const row = (appId: string, category: SettingsTile['category'], hidden = false): SettingsTile => ({
  appId,
  category,
  kind: 'program',
  title: appId.toUpperCase(),
  hidden,
});

// The message order is not the tab order: the list groups by tab.
const values: ShellSettings = { rev: 1, language: 'pl', tiles: [row('netflix', 'video'), row('pc', 'game'), row('plex', 'video')] };

const app = (appId: string, state: ShellSnapshot['apps'][number]['state']): ShellSnapshot['apps'][number] => ({
  appId,
  category: 'video',
  state,
  title: appId.toUpperCase(),
  icon: null,
  type: 'native',
  contentTitle: null,
});
const stopped = [app('netflix', 'notRunning'), app('plex', 'notRunning')];
const background = [app('netflix', 'background'), app('plex', 'notRunning')];

const action = (kind: Action['kind'], phase: Action['phase'] = 'press'): Action => ({ kind, phase, source: 'keyboard', tsMono: 1 });

const act = (nav: SettingsNav, kind: Action['kind'], apps = stopped, settings: ShellSettings | null = values): SettingsStep =>
  applySettingsAction(nav, action(kind), settings, apps);

const walk = (nav: SettingsNav, ...kinds: Action['kind'][]): SettingsNav => kinds.reduce((state, kind) => act(state, kind).nav, nav);

const list = (): SettingsNav => openSettings(initialSettingsNav);
const pane = (): SettingsNav => walk(list(), 'ok');
const tilePage = (): SettingsNav => walk(pane(), 'ok');

describe('entry and list of sections (E01-REQ-09)', () => {
  it('opens on the tile section with the focus on the section list', () => {
    expect(list()).toMatchObject({ open: true, view: 'list', section: 'tiles', row: null, dialog: null, notice: null });
  });

  it('Up and Down stop at the ends of the section list', () => {
    expect(walk(list(), 'up').section).toBe('tiles');
    expect(walk(list(), 'down').section).toBe('home');
    expect(walk(list(), 'down', 'down').section).toBe('home');
  });

  it('orders the rows by tab, then as in the message', () => {
    expect(tileRows(values).map((tile) => tile.appId)).toEqual(['netflix', 'plex', 'pc']);
    expect(tileRows(null)).toEqual([]);
  });
});

describe('pane, exit, tile page and Home (E01-REQ-09)', () => {
  it('Right or OK enters the pane on the first row, and then on the remembered row', () => {
    for (const kind of ['right', 'ok'] as const) {
      expect(walk(list(), kind)).toMatchObject({ view: 'pane', row: 'netflix' });
    }
    for (const kind of ['left', 'back'] as const) {
      const back = walk(pane(), 'down', kind);
      expect(back).toMatchObject({ view: 'list', row: 'plex' });
      expect(walk(back, 'right')).toMatchObject({ view: 'pane', row: 'plex' });
    }
  });

  it('a pane without rows leaves the focus on the list', () => {
    const empty: ShellSettings = { ...values, tiles: [] };
    expect(act(list(), 'right', stopped, empty).nav.view).toBe('list');
    expect(act(list(), 'ok', stopped, empty).nav.view).toBe('list');
    expect(act(list(), 'ok', stopped, null).nav.view).toBe('list');
  });

  it('Back on the list and OK on "Home screen" close the settings', () => {
    expect(walk(list(), 'back').open).toBe(false);
    expect(walk(list(), 'down', 'ok').open).toBe(false);
    expect(walk(list(), 'down', 'right')).toMatchObject({ open: true, view: 'list' });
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
    expect(step.intent?.change).toEqual({ kind: 'setTileHidden', appId: 'netflix', hidden: false });
    expect(step.nav.dialog).toBeNull();
  });

  it('a tile in the background asks first, with the focus on "Cancel" and no Intent', () => {
    const step = act(tilePage(), 'ok', background);
    expect(step.intent).toBeUndefined();
    expect(step.nav.dialog).toEqual({ appId: 'netflix', button: 'cancel' });
  });

  it('the dialog keeps the error line until the next change (E01-REQ-10)', () => {
    const sent = act(tilePage(), 'ok');
    const failed = applySettingResult(sent.nav, { changeId: 's1', ok: false, errorCode: 'preferencesWriteFailed', args: null });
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
    expect(dialog.dialog?.button).toBe('confirm');
    const step = act(dialog, 'ok', background);
    expect(step.intent?.change).toEqual({ kind: 'setTileHidden', appId: 'netflix', hidden: true });
    expect(step.nav.dialog).toBeNull();
    expect(walk(dialog, 'up').dialog?.button).toBe('cancel');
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
  const tab: ShellSettings = { rev: 1, language: 'pl', tiles: [row('netflix', 'video'), row('pc', 'game'), row('radio', 'video', true), row('plex', 'video')] };
  const move = (nav: SettingsNav, ...kinds: Action['kind'][]): SettingsStep =>
    kinds.reduce<SettingsStep>((step, kind) => act(step.nav, kind, stopped, tab), { nav });
  /** The tile page of netflix, the first tile of Video. */
  const page = (): SettingsNav => move(list(), 'ok', 'ok').nav;
  const lifted = (): SettingsNav => move(page(), 'down', 'ok').nav;
  const order = (nav: SettingsNav, values = tab) => tileRows(values, nav).map((tile) => tile.appId);
  const sentOrder = (appIds: string[], changeId = 's1') => ({
    type: 'changeSetting',
    changeId,
    change: { kind: 'setTileOrder', category: 'video', appIds },
  });

  it('opens on the switch, and Up and Down stop at the two rows', () => {
    expect(page()).toMatchObject({ view: 'tile', row: 'netflix', pageRow: 'switch' });
    expect(move(page(), 'up').nav.pageRow).toBe('switch');
    expect(move(page(), 'down').nav.pageRow).toBe('order');
    expect(move(page(), 'down', 'down').nav.pageRow).toBe('order');
    expect(move(page(), 'down', 'up').nav.pageRow).toBe('switch');
    expect(move(page(), 'down', 'back', 'ok').nav).toMatchObject({ view: 'tile', pageRow: 'switch' });
  });

  it('OK on "Change the order" lifts the row in the list of its tab, with no Intent', () => {
    const step = move(page(), 'down', 'ok');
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

    const saved = applySettingResult(step.nav, { changeId: 's1', ok: true, errorCode: null, args: null });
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
      const onOrder = move(page(), 'down').nav;
      expect(applySettingsAction(onOrder, action('ok', phase), tab, stopped)).toEqual({ nav: onOrder });
      const moved = move(lifted(), 'down').nav;
      expect(applySettingsAction(moved, action('ok', phase), tab, stopped)).toEqual({ nav: moved });
    }
  });

  it('OK does nothing while the order of this tab waits for its result, also after the settings open again', () => {
    const sent = move(lifted(), 'down', 'ok').nav;
    for (const from of [sent, openSettings(closeSettings(sent))]) {
      const onOrder = move(from.view === 'list' ? move(from, 'ok').nav : from, 'ok', 'down').nav;
      expect(onOrder).toMatchObject({ view: 'tile', pageRow: 'order' });
      expect(move(onOrder, 'ok')).toEqual({ nav: onOrder });
      // The switch of the tile does not wait for the order.
      expect(move(onOrder, 'up', 'ok').intent?.change.kind).toBe('setTileHidden');
    }
    // The other tab is free.
    const game = move(move(sent, 'down', 'down', 'ok').nav, 'down', 'ok').nav;
    expect(game).toMatchObject({ row: 'pc', move: { category: 'game', appIds: ['pc'] } });
  });

  it('a tab with one tile opens the mode, and Up and Down do nothing', () => {
    const one = move(list(), 'ok', 'down', 'down', 'down', 'ok', 'down', 'ok').nav;
    expect(one).toMatchObject({ row: 'pc', move: { category: 'game', appIds: ['pc'] } });
    expect(move(one, 'up').nav).toEqual(one);
    expect(move(one, 'down').nav).toEqual(one);
    expect(move(one, 'ok').intent).toBeUndefined();
  });

  it('a failed write brings back the old order, keeps the focus on the tile and says so', () => {
    for (const errorCode of ['preferencesWriteFailed', 'unknownTile'] as const) {
      const failed = applySettingResult(move(lifted(), 'down', 'ok').nav, { changeId: 's1', ok: false, errorCode, args: null });
      expect(failed).toMatchObject({ view: 'pane', row: 'netflix', pending: {}, notice: { changeId: 's1', kind: 'saveFailed' } });
      expect(order(failed)).toEqual(['netflix', 'radio', 'plex', 'pc']);
    }
  });

  it('a hide and an order wait together, and each answer takes only its own change', () => {
    const both = move(move(lifted(), 'down', 'ok').nav, 'ok', 'ok').nav;
    expect(Object.keys(both.pending)).toEqual(['s1', 's2']);
    expect(order(both)).toEqual(['radio', 'netflix', 'plex', 'pc']);

    const hidden = applySettingResult(both, { changeId: 's2', ok: true, errorCode: null, args: null });
    expect(Object.keys(hidden.pending)).toEqual(['s1']);
    expect(order(hidden)).toEqual(['radio', 'netflix', 'plex', 'pc']);
    // OK on "Change the order" still waits for the order.
    const onOrder = move(hidden, 'down').nav;
    expect(move(onOrder, 'ok')).toEqual({ nav: onOrder });

    const failed = applySettingResult(hidden, { changeId: 's1', ok: false, errorCode: 'preferencesWriteFailed', args: null });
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
    expect(act(act(lifted(), 'down', stopped, grown).nav, 'ok', stopped, grown).intent?.change).toEqual(
      sentOrder(['radio', 'netflix', 'plex', 'tv']).change,
    );
  });

  it('a click on the row of the page lifts it; in the mode only the lifted row takes a click', () => {
    const click = (nav: SettingsNav, target: Parameters<typeof applySettingsClick>[1]) => applySettingsClick(nav, target, tab, stopped);
    expect(click(page(), { kind: 'order' }).nav).toMatchObject({ view: 'pane', row: 'netflix', pageRow: 'order', move: { category: 'video' } });
    expect(click(move(page(), 'down').nav, { kind: 'switch' }).intent?.change).toEqual({ kind: 'setTileHidden', appId: 'netflix', hidden: true });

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
    expect(click(list(), { kind: 'section', section: 'tiles' }).nav).toMatchObject({ view: 'pane', row: 'netflix' });
    expect(click(list(), { kind: 'section', section: 'home' }).nav.open).toBe(false);
    expect(click(list(), { kind: 'row', appId: 'pc' }).nav).toMatchObject({ view: 'tile', row: 'pc' });
    expect(click(tilePage(), { kind: 'switch' }).intent).toEqual(act(tilePage(), 'ok').intent);
    const dialog = act(tilePage(), 'ok', background).nav;
    expect(click(dialog, { kind: 'dialogButton', button: 'confirm' }, background).intent?.change).toEqual({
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
