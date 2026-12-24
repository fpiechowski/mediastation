// The navigation of the settings screens (AD-26) with no DOM and no React: where the focus stands, the dialog, the move of a tile, the
// changes that wait for their `settingResult` and the line "saved". The values themselves come only from the `settings` message.
import type { Action } from '../../contracts/generated/action';
import type { ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import type { SettingResult } from '../../contracts/generated/setting-result';
import type { ShellSettings, SettingsTile } from '../../contracts/generated/shell-settings';
import type { SettingChange } from '../../contracts/generated/change-setting';

/** The entries of the section list, in order. `home` is not a section with content: OK on it leaves the settings. */
export const SECTIONS = ['tiles', 'home'] as const;
export type Section = (typeof SECTIONS)[number];

/** The groups of the tile list, in the order of the tabs of the home screen. */
const GROUPS: readonly SettingsTile['category'][] = ['video', 'audio', 'game'];

export type DialogButton = 'cancel' | 'confirm';

export type Notice =
  | { changeId: string; kind: 'saved' | 'saveFailed' }
  | { changeId: string; kind: 'closeFailed'; name: string };

export interface PendingChange {
  change: SettingChange;
  /** The settings were closed after the change: its result gives no line. */
  quiet: boolean;
}

/** The rows of the tile page, in order. */
export type PageRow = 'switch' | 'order';

export interface TileMove {
  /** The tab of the moved tile. */
  category: SettingsTile['category'];
  /** The order of the whole tab that the user builds. The moved tile is `row`. */
  appIds: readonly string[];
}

export interface SettingsNav {
  open: boolean;
  /** `list`: the section list; `pane`: the rows of the section; `tile`: the page of one tile. */
  view: 'list' | 'pane' | 'tile';
  section: Section;
  /** `appId` of the focused (and remembered) row of the tile list; the tile page shows this tile. */
  row: string | null;
  dialog: { appId: string; button: DialogButton } | null;
  /** The focused row of the tile page. The page always opens on the switch. */
  pageRow: PageRow;
  /** The move mode of the pane: the list shows only the tab of the moved tile. */
  move: TileMove | null;
  /** By `changeId`. */
  pending: Readonly<Record<string, PendingChange>>;
  notice: Notice | null;
  /** The number of the last `changeId`. */
  lastChange: number;
}

export const initialSettingsNav: SettingsNav = {
  open: false,
  view: 'list',
  section: 'tiles',
  row: null,
  dialog: null,
  pageRow: 'switch',
  move: null,
  pending: {},
  notice: null,
  lastChange: 0,
};

export type SettingIntent = { type: 'changeSetting'; changeId: string; change: SettingChange };

export interface SettingsStep {
  nav: SettingsNav;
  intent?: SettingIntent;
}

/** An element of the settings screens that a click can hit. */
export type SettingsTarget =
  | { kind: 'section'; section: Section }
  | { kind: 'row'; appId: string }
  | { kind: 'switch' }
  | { kind: 'order' }
  | { kind: 'dialogButton'; button: DialogButton };

/** The hidden value of the tile that waits for its result, or `undefined`. */
function waitingHidden(nav: Pick<SettingsNav, 'pending'>, appId: string): boolean | undefined {
  let hidden: boolean | undefined;
  for (const { change } of Object.values(nav.pending)) {
    if (change.kind === 'setTileHidden' && change.appId === appId) hidden = change.hidden;
  }
  return hidden;
}

/** The order of the tab that waits for its result, or `undefined`. */
function waitingOrder(nav: Pick<SettingsNav, 'pending'>, category: SettingsTile['category']): readonly string[] | undefined {
  let appIds: readonly string[] | undefined;
  for (const { change } of Object.values(nav.pending)) {
    if (change.kind === 'setTileOrder' && change.category === category) appIds = change.appIds;
  }
  return appIds;
}

/** A stable sort as in Core: a tile that the list does not have goes to the end. */
function inOrder(tiles: readonly SettingsTile[], appIds: readonly string[]): SettingsTile[] {
  const place = (tile: SettingsTile) => (appIds.includes(tile.appId) ? appIds.indexOf(tile.appId) : appIds.length);
  return [...tiles].sort((a, b) => place(a) - place(b));
}

/**
 * The rows of the tile list: by tab, then in the order of the message. The order that the user builds in the move mode, or else the one that
 * waits for its result, covers the order of the message.
 */
export function tileRows(values: ShellSettings | null, nav: Pick<SettingsNav, 'move' | 'pending'> = initialSettingsNav): SettingsTile[] {
  return GROUPS.flatMap((category) => {
    const tiles = values?.tiles.filter((tile) => tile.category === category) ?? [];
    const order = nav.move?.category === category ? nav.move.appIds : waitingOrder(nav, category);
    return order ? inOrder(tiles, order) : tiles;
  });
}

/** The `appId` list of one tab, as the screen shows it. */
function tabIds(values: ShellSettings | null, nav: SettingsNav, category: SettingsTile['category']): string[] {
  return tileRows(values, nav)
    .filter((tile) => tile.category === category)
    .map((tile) => tile.appId);
}

/** The value that the screen shows: the change that waits, else the value of the message. */
export function shownHidden(nav: SettingsNav, tile: Pick<SettingsTile, 'appId' | 'hidden'>): boolean {
  return waitingHidden(nav, tile.appId) ?? tile.hidden;
}

/** The settings always open on the tile section with the focus on the section list. */
export function openSettings(nav: SettingsNav): SettingsNav {
  return { ...initialSettingsNav, open: true, pending: nav.pending, lastChange: nav.lastChange };
}

export function closeSettings(nav: SettingsNav): SettingsNav {
  const pending = Object.fromEntries(Object.entries(nav.pending).map(([changeId, waiting]) => [changeId, { ...waiting, quiet: true }]));
  return { ...initialSettingsNav, pending, lastChange: nav.lastChange };
}

function send(nav: SettingsNav, change: SettingChange): SettingsStep {
  const lastChange = nav.lastChange + 1;
  const changeId = `s${lastChange}`;
  return {
    nav: { ...nav, dialog: null, notice: null, lastChange, pending: { ...nav.pending, [changeId]: { change, quiet: false } } },
    intent: { type: 'changeSetting', changeId, change },
  };
}

function dialogStep(nav: SettingsNav, dialog: NonNullable<SettingsNav['dialog']>, action: Action): SettingsStep {
  switch (action.kind) {
    case 'up':
      return { nav: { ...nav, dialog: { ...dialog, button: 'cancel' } } };
    case 'down':
      return { nav: { ...nav, dialog: { ...dialog, button: 'confirm' } } };
    case 'back':
      return action.phase === 'press' ? { nav: { ...nav, dialog: null } } : { nav };
    case 'ok':
      if (action.phase !== 'press') return { nav };
      return dialog.button === 'confirm' ? send(nav, { kind: 'setTileHidden', appId: dialog.appId, hidden: true }) : { nav: { ...nav, dialog: null } };
    default:
      return { nav };
  }
}

/**
 * The move mode: every Action but Home. Up and Down move the tile in its tab and stop at the ends; OK puts it down and sends the order of the
 * whole tab, unless the order did not change; Back puts it back. Both leave the focus on the row in the list.
 */
function moveStep(nav: SettingsNav, move: TileMove, action: Action, values: ShellSettings | null): SettingsStep {
  const appIds = tabIds(values, nav, move.category);
  const from = appIds.indexOf(nav.row ?? '');
  const left: SettingsNav = { ...nav, move: null };
  // The moved tile left the message: there is nothing to move.
  if (from < 0) return { nav: left };

  switch (action.kind) {
    case 'up':
    case 'down': {
      const to = from + (action.kind === 'up' ? -1 : 1);
      if (to < 0 || to >= appIds.length) return { nav };
      [appIds[from], appIds[to]] = [appIds[to]!, appIds[from]!];
      return { nav: { ...nav, move: { ...move, appIds } } };
    }
    case 'back':
      return { nav: action.phase === 'press' ? left : nav };
    case 'ok': {
      if (action.phase !== 'press') return { nav };
      const before = tabIds(values, left, move.category);
      const same = appIds.every((appId, index) => appId === before[index]);
      return same ? { nav: left } : send(left, { kind: 'setTileOrder', category: move.category, appIds });
    }
    default:
      return { nav };
  }
}

/** Into the rows of the section: the remembered row, else the first. `home` and an empty list have no rows. */
function enterPane(nav: SettingsNav, rows: readonly SettingsTile[]): SettingsNav {
  const row = rows.find((tile) => tile.appId === nav.row) ?? rows[0];
  return nav.section === 'tiles' && row ? { ...nav, view: 'pane', row: row.appId } : nav;
}

function step<T>(list: readonly T[], index: number, action: Action): T {
  return list[Math.min(list.length - 1, Math.max(0, index + (action.kind === 'up' ? -1 : 1)))]!;
}

/** One Action while the settings are open. `apps` are the tiles of the snapshot: a tile that runs in the background asks before it is hidden. */
export function applySettingsAction(nav: SettingsNav, action: Action, values: ShellSettings | null, apps: ShellSnapshot['apps']): SettingsStep {
  if (action.kind === 'home') return action.phase === 'press' ? { nav: closeSettings(nav) } : { nav };
  if (nav.dialog !== null) return dialogStep(nav, nav.dialog, action);
  if (nav.move !== null) return moveStep(nav, nav.move, action, values);
  const rows = tileRows(values, nav);
  const press = action.phase === 'press';

  if (nav.view === 'list') {
    switch (action.kind) {
      case 'up':
      case 'down':
        return { nav: { ...nav, section: step(SECTIONS, SECTIONS.indexOf(nav.section), action) } };
      case 'right':
        return { nav: enterPane(nav, rows) };
      case 'ok':
        if (!press) return { nav };
        return { nav: nav.section === 'home' ? closeSettings(nav) : enterPane(nav, rows) };
      case 'back':
        return { nav: press ? closeSettings(nav) : nav };
      default:
        return { nav };
    }
  }

  const tile = rows.find((row) => row.appId === nav.row) ?? rows[0];
  if (action.kind === 'back') {
    return { nav: press ? { ...nav, view: nav.view === 'tile' ? 'pane' : 'list' } : nav };
  }

  if (nav.view === 'pane') {
    switch (action.kind) {
      case 'up':
      case 'down':
        return { nav: tile ? { ...nav, row: step(rows, rows.indexOf(tile), action).appId } : nav };
      case 'left':
        return { nav: { ...nav, view: 'list' } };
      case 'ok':
        return { nav: press && tile ? { ...nav, view: 'tile', row: tile.appId, pageRow: 'switch' } : nav };
      default:
        return { nav };
    }
  }

  // The tile page has two rows: the switch and the move of the tile. A change that waits blocks its row.
  if (action.kind === 'up' || action.kind === 'down') return { nav: { ...nav, pageRow: action.kind === 'up' ? 'switch' : 'order' } };
  if (action.kind !== 'ok' || !press || !tile) return { nav };
  if (nav.pageRow === 'order') {
    if (waitingOrder(nav, tile.category) !== undefined) return { nav };
    const move: TileMove = { category: tile.category, appIds: tabIds(values, nav, tile.category) };
    return { nav: { ...nav, view: 'pane', row: tile.appId, move } };
  }
  if (waitingHidden(nav, tile.appId) !== undefined) return { nav };
  if (tile.hidden) return send(nav, { kind: 'setTileHidden', appId: tile.appId, hidden: false });
  const background = apps.some((app) => app.appId === tile.appId && app.state === 'background');
  return background
    ? { nav: { ...nav, dialog: { appId: tile.appId, button: 'cancel' } } }
    : send(nav, { kind: 'setTileHidden', appId: tile.appId, hidden: true });
}

/**
 * A click: the focus goes to the element, and then it is OK. An element under the dialog gets nothing, and in the move mode only the moved row
 * gets a click, because the focus cannot leave it.
 */
export function applySettingsClick(nav: SettingsNav, target: SettingsTarget, values: ShellSettings | null, apps: ShellSnapshot['apps']): SettingsStep {
  if (!nav.open || (nav.dialog !== null) !== (target.kind === 'dialogButton')) return { nav };
  if (nav.move !== null && !(target.kind === 'row' && target.appId === nav.row)) return { nav };
  const focused = ((): SettingsNav => {
    switch (target.kind) {
      case 'section':
        return { ...nav, view: 'list', section: target.section };
      case 'row':
        return { ...nav, view: 'pane', section: 'tiles', row: target.appId };
      case 'switch':
      case 'order':
        return { ...nav, pageRow: target.kind };
      case 'dialogButton':
        return { ...nav, dialog: { ...nav.dialog!, button: target.button } };
    }
  })();
  return applySettingsAction(focused, { kind: 'ok', phase: 'press', source: 'keyboard', tsMono: 0 }, values, apps);
}

/** The answer of the host. It takes only its own change; an answer to a change that does not wait does nothing. */
export function applySettingResult(nav: SettingsNav, result: SettingResult): SettingsNav {
  const entry = Object.entries(nav.pending).find(([changeId]) => changeId === result.changeId);
  if (!entry) return nav;
  const pending = Object.fromEntries(Object.entries(nav.pending).filter(([changeId]) => changeId !== result.changeId));
  if (!nav.open || entry[1].quiet) return { ...nav, pending };
  const notice: Notice = result.ok
    ? { changeId: result.changeId, kind: 'saved' }
    : result.errorCode === 'appCloseFailed'
      ? { changeId: result.changeId, kind: 'closeFailed', name: result.args?.name ?? '' }
      : { changeId: result.changeId, kind: 'saveFailed' };
  return { ...nav, pending, notice };
}

/** The end of the 3 s of the line "saved" of one change; a newer line stays. */
export function expireSaved(nav: SettingsNav, changeId: string): SettingsNav {
  return nav.notice?.kind === 'saved' && nav.notice.changeId === changeId ? { ...nav, notice: null } : nav;
}
