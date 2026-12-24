// The navigation of the settings screens (AD-26) with no DOM and no React: where the focus stands, the dialog, the changes that wait for
// their `settingResult` and the line "saved". The values themselves come only from the `settings` message.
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
  changeId: string;
  hidden: boolean;
  /** The settings were closed after the change: its result gives no line. */
  quiet: boolean;
}

export interface SettingsNav {
  open: boolean;
  /** `list`: the section list; `pane`: the rows of the section; `tile`: the page of one tile. */
  view: 'list' | 'pane' | 'tile';
  section: Section;
  /** `appId` of the focused (and remembered) row of the tile list; the tile page shows this tile. */
  row: string | null;
  dialog: { appId: string; button: DialogButton } | null;
  /** By `appId`. */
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
  | { kind: 'dialogButton'; button: DialogButton };

/** The rows of the tile list: by tab, then in the order of the message. */
export function tileRows(values: ShellSettings | null): SettingsTile[] {
  return GROUPS.flatMap((category) => values?.tiles.filter((tile) => tile.category === category) ?? []);
}

/** The value that the screen shows: the change that waits, else the value of the message. */
export function shownHidden(nav: SettingsNav, tile: Pick<SettingsTile, 'appId' | 'hidden'>): boolean {
  return nav.pending[tile.appId]?.hidden ?? tile.hidden;
}

/** The settings always open on the tile section with the focus on the section list. */
export function openSettings(nav: SettingsNav): SettingsNav {
  return { ...initialSettingsNav, open: true, pending: nav.pending, lastChange: nav.lastChange };
}

export function closeSettings(nav: SettingsNav): SettingsNav {
  const pending = Object.fromEntries(Object.entries(nav.pending).map(([appId, change]) => [appId, { ...change, quiet: true }]));
  return { ...initialSettingsNav, pending, lastChange: nav.lastChange };
}

function send(nav: SettingsNav, appId: string, hidden: boolean): SettingsStep {
  const lastChange = nav.lastChange + 1;
  const changeId = `s${lastChange}`;
  return {
    nav: { ...nav, dialog: null, notice: null, lastChange, pending: { ...nav.pending, [appId]: { changeId, hidden, quiet: false } } },
    intent: { type: 'changeSetting', changeId, change: { kind: 'setTileHidden', appId, hidden } },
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
      return dialog.button === 'confirm' ? send(nav, dialog.appId, true) : { nav: { ...nav, dialog: null } };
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
  const rows = tileRows(values);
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
        return { nav: press && tile ? { ...nav, view: 'tile', row: tile.appId } : nav };
      default:
        return { nav };
    }
  }

  // The tile page has one row, the switch. A change that waits blocks it.
  if (action.kind !== 'ok' || !press || !tile || nav.pending[tile.appId] !== undefined) return { nav };
  if (tile.hidden) return send(nav, tile.appId, false);
  const background = apps.some((app) => app.appId === tile.appId && app.state === 'background');
  return background ? { nav: { ...nav, dialog: { appId: tile.appId, button: 'cancel' }, notice: null } } : send(nav, tile.appId, true);
}

/** A click: the focus goes to the element, and then it is OK. An element under the dialog gets nothing. */
export function applySettingsClick(nav: SettingsNav, target: SettingsTarget, values: ShellSettings | null, apps: ShellSnapshot['apps']): SettingsStep {
  if (!nav.open || (nav.dialog !== null) !== (target.kind === 'dialogButton')) return { nav };
  const focused = ((): SettingsNav => {
    switch (target.kind) {
      case 'section':
        return { ...nav, view: 'list', section: target.section };
      case 'row':
        return { ...nav, view: 'pane', section: 'tiles', row: target.appId };
      case 'switch':
        return nav;
      case 'dialogButton':
        return { ...nav, dialog: { ...nav.dialog!, button: target.button } };
    }
  })();
  return applySettingsAction(focused, { kind: 'ok', phase: 'press', source: 'keyboard', tsMono: 0 }, values, apps);
}

/** The answer of the host. An answer to a change that a newer one replaced does nothing. */
export function applySettingResult(nav: SettingsNav, result: SettingResult): SettingsNav {
  const entry = Object.entries(nav.pending).find(([, change]) => change.changeId === result.changeId);
  if (!entry) return nav;
  const [appId, change] = entry;
  const pending = Object.fromEntries(Object.entries(nav.pending).filter(([id]) => id !== appId));
  if (!nav.open || change.quiet) return { ...nav, pending };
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
