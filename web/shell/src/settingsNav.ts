// The navigation of the settings screens (AD-26) with no DOM and no React: where the focus stands, the dialog, the move of a tile, the text
// field (AD-27), the changes that wait for their result and the line "saved". The values themselves come only from the `settings` message.
import type { Action } from '../../contracts/generated/action';
import type { OskTextField } from '../../contracts/generated/open-text-field';
import type { ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import type { SettingResult } from '../../contracts/generated/setting-result';
import type { ShellSettings, SettingsTile } from '../../contracts/generated/shell-settings';
import type { SettingChange, UiLanguage } from '../../contracts/generated/change-setting';
import type { TextClose } from '../../contracts/generated/text-close';
import type { TextDelete } from '../../contracts/generated/text-delete';
import type { TextFinish } from '../../contracts/generated/text-finish';
import type { TextInsert } from '../../contracts/generated/text-insert';
import type { TextOpen } from '../../contracts/generated/text-open';
import type { TextResult } from '../../contracts/generated/text-result';
import { deleteBackward, insertText, TEXT_LIMITS, textAtEnd, withinLimit, type FieldText } from './textField';

/** The entries of the section list, in order. `home` is not a section with content: OK on it leaves the settings. */
export const SECTIONS = ['tiles', 'general', 'home'] as const;
export type Section = (typeof SECTIONS)[number];

/** The groups of the tile list, in the order of the tabs of the home screen. */
const GROUPS: readonly SettingsTile['category'][] = ['video', 'audio', 'game'];

export type DialogButton = 'cancel' | 'confirm';

/** The rows of the general section, in order. */
export const GENERAL_ROWS = ['language', 'userName', 'autostart'] as const;
export type GeneralRow = (typeof GENERAL_ROWS)[number];

/** The options of the language dialog, in order. */
export const LANGUAGE_OPTIONS: readonly UiLanguage[] = ['auto', 'pl', 'en'];

/** The question before the close of a tile that runs in the background, or the choice of the language. */
export type SettingsDialog = { kind: 'hide'; appId: string; button: DialogButton } | { kind: 'language'; option: UiLanguage };

export type Notice =
  | { changeId: string; kind: 'saved' | 'saveFailed' }
  | { changeId: string; kind: 'closeFailed'; name: string };

/** The value of a text field that waits for its result: the answer to `commitText`. */
export interface TextChange {
  kind: 'text';
  field: OskTextField;
  appId: string | null;
}

export interface PendingChange {
  change: SettingChange | TextChange;
  /** The settings were closed after the change: its result gives no line. */
  quiet: boolean;
}

/** The rows of the tile page, in order. */
export const PAGE_ROWS = ['switch', 'name', 'order'] as const;
export type PageRow = (typeof PAGE_ROWS)[number];

/** A row that turned into a text field (AD-27). */
export interface TextEdit {
  field: OskTextField;
  /** The tile of a `tileTitle` field. */
  appId: string | null;
  /** From `textOpen`; until then the Shell takes only Back and Home, so a refused `openTextField` does not lock the screen. */
  showId: number | null;
  text: FieldText;
  error: 'tooLong' | 'saveFailed' | null;
  /** The `changeId` of the `commitText` that waits for its result. */
  changeId: string | null;
  /** A physical keyboard typed or deleted a character, or the full field refused one: `textTyped` goes once for the show. */
  typed: boolean;
}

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
  dialog: SettingsDialog | null;
  /** The focused (and remembered) row of the general section. */
  generalRow: GeneralRow;
  /** The focused row of the tile page. The page always opens on the switch. */
  pageRow: PageRow;
  /** The move mode of the pane: the list shows only the tab of the moved tile. */
  move: TileMove | null;
  /** The text field that is open; its row has the only focus of the Shell. */
  edit: TextEdit | null;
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
  generalRow: 'language',
  pageRow: 'switch',
  move: null,
  edit: null,
  pending: {},
  notice: null,
  lastChange: 0,
};

export type SettingIntent =
  | { type: 'changeSetting'; changeId: string; change: SettingChange }
  | { type: 'openTextField'; field: OskTextField; appId: string | null }
  | { type: 'commitText'; showId: number; changeId: string; field: OskTextField; appId: string | null; value: string }
  | { type: 'cancelText'; showId: number }
  | { type: 'textTyped'; showId: number };

export interface SettingsStep {
  nav: SettingsNav;
  intent?: SettingIntent;
}

/** An element of the settings screens that a click can hit. */
export type SettingsTarget =
  | { kind: 'section'; section: Section }
  | { kind: 'row'; appId: string }
  | { kind: 'switch' }
  | { kind: 'name' }
  | { kind: 'order' }
  | { kind: 'language' }
  | { kind: 'userName' }
  | { kind: 'autostart' }
  | { kind: 'dialogButton'; button: DialogButton }
  | { kind: 'languageOption'; option: UiLanguage };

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

/** The language choice that waits for its result, or `undefined`. */
function waitingLanguage(nav: Pick<SettingsNav, 'pending'>): UiLanguage | undefined {
  let language: UiLanguage | undefined;
  for (const { change } of Object.values(nav.pending)) {
    if (change.kind === 'setLanguage') language = change.language;
  }
  return language;
}

/** The start with Windows that waits for its result, or `undefined`. */
function waitingAutostart(nav: Pick<SettingsNav, 'pending'>): boolean | undefined {
  let enabled: boolean | undefined;
  for (const { change } of Object.values(nav.pending)) {
    if (change.kind === 'setAutostart') enabled = change.enabled;
  }
  return enabled;
}

/** The language choice that the screen shows: the change that waits, else the value of the message. */
export function shownLanguage(nav: SettingsNav, values: ShellSettings): UiLanguage {
  return waitingLanguage(nav) ?? values.languageChoice;
}

/** The start with Windows that the screen shows; `null` before the first read and for a task that cannot be read. */
export function shownAutostart(nav: SettingsNav, values: ShellSettings): boolean | null {
  return waitingAutostart(nav) ?? values.autostart.enabled;
}

/** The row takes OK only with a value from the task. A refused change leaves it active, so the user can try again. */
export function autostartActive({ enabled, problem }: ShellSettings['autostart']): boolean {
  return enabled !== null && (problem === null || problem === 'changeRefused');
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

/** The list of the languages: Up and Down stop at the ends, OK takes the choice and closes, Back closes without a change. */
function languageStep(nav: SettingsNav, dialog: Extract<SettingsDialog, { kind: 'language' }>, action: Action, values: ShellSettings | null): SettingsStep {
  switch (action.kind) {
    case 'up':
    case 'down':
      return { nav: { ...nav, dialog: { ...dialog, option: step(LANGUAGE_OPTIONS, LANGUAGE_OPTIONS.indexOf(dialog.option), action) } } };
    case 'back':
      return action.phase === 'press' ? { nav: { ...nav, dialog: null } } : { nav };
    case 'ok':
      if (action.phase !== 'press') return { nav };
      return values && dialog.option !== shownLanguage(nav, values)
        ? send(nav, { kind: 'setLanguage', language: dialog.option })
        : { nav: { ...nav, dialog: null } };
    default:
      return { nav };
  }
}

function hideStep(nav: SettingsNav, dialog: Extract<SettingsDialog, { kind: 'hide' }>, action: Action): SettingsStep {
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

/** The row turns into a field with the caret at the end; Core opens the keyboard over it. */
function openField(nav: SettingsNav, field: OskTextField, appId: string | null, value: string): SettingsStep {
  const edit: TextEdit = { field, appId, showId: null, text: textAtEnd(value), error: null, changeId: null, typed: false };
  return { nav: { ...nav, edit }, intent: { type: 'openTextField', field, appId } };
}

/** Into the rows of the section: the remembered row, else the first. `home` and an empty tile list have none. */
function enterPane(nav: SettingsNav, rows: readonly SettingsTile[]): SettingsNav {
  if (nav.section === 'general') return { ...nav, view: 'pane' };
  const row = rows.find((tile) => tile.appId === nav.row) ?? rows[0];
  return nav.section === 'tiles' && row ? { ...nav, view: 'pane', row: row.appId } : nav;
}

function step<T>(list: readonly T[], index: number, action: Action): T {
  return list[Math.min(list.length - 1, Math.max(0, index + (action.kind === 'up' ? -1 : 1)))]!;
}

/** The rows of the general section. A change that waits blocks its own row. */
function generalStep(nav: SettingsNav, action: Action, values: ShellSettings | null): SettingsStep {
  if (action.kind === 'left') return { nav: { ...nav, view: 'list' } };
  if (action.kind === 'up' || action.kind === 'down') {
    return { nav: { ...nav, generalRow: step(GENERAL_ROWS, GENERAL_ROWS.indexOf(nav.generalRow), action) } };
  }
  if (action.kind !== 'ok' || action.phase !== 'press' || !values) return { nav };
  switch (nav.generalRow) {
    case 'language':
      return waitingLanguage(nav) === undefined ? { nav: { ...nav, dialog: { kind: 'language', option: values.languageChoice } } } : { nav };
    case 'userName':
      return openField(nav, 'userName', null, values.userName);
    case 'autostart':
      return waitingAutostart(nav) === undefined && autostartActive(values.autostart)
        ? send(nav, { kind: 'setAutostart', enabled: !values.autostart.enabled })
        : { nav };
  }
}

/** One Action while the settings are open. `apps` are the tiles of the snapshot: a tile that runs in the background asks before it is hidden. */
export function applySettingsAction(nav: SettingsNav, action: Action, values: ShellSettings | null, apps: ShellSnapshot['apps']): SettingsStep {
  if (action.kind === 'home') return action.phase === 'press' ? { nav: closeSettings(nav) } : { nav };
  // The keyboard of an open field takes every other Action; before it opens, Back closes the field.
  if (nav.edit !== null) {
    return { nav: nav.edit.showId === null && action.kind === 'back' && action.phase === 'press' ? { ...nav, edit: null } : nav };
  }
  if (nav.dialog !== null) {
    return nav.dialog.kind === 'language' ? languageStep(nav, nav.dialog, action, values) : hideStep(nav, nav.dialog, action);
  }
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

  if (nav.view === 'pane' && nav.section === 'general') return generalStep(nav, action, values);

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

  // The tile page has three rows: the switch, the name and the move of the tile. A change that waits blocks the switch and the move, not the name.
  if (action.kind === 'up' || action.kind === 'down') return { nav: { ...nav, pageRow: step(PAGE_ROWS, PAGE_ROWS.indexOf(nav.pageRow), action) } };
  if (action.kind !== 'ok' || !press || !tile) return { nav };
  if (nav.pageRow === 'name') return openField(nav, 'tileTitle', tile.appId, tile.title);
  if (nav.pageRow === 'order') {
    if (waitingOrder(nav, tile.category) !== undefined) return { nav };
    const move: TileMove = { category: tile.category, appIds: tabIds(values, nav, tile.category) };
    return { nav: { ...nav, view: 'pane', row: tile.appId, move } };
  }
  if (waitingHidden(nav, tile.appId) !== undefined) return { nav };
  if (tile.hidden) return send(nav, { kind: 'setTileHidden', appId: tile.appId, hidden: false });
  const background = apps.some((app) => app.appId === tile.appId && app.state === 'background');
  return background
    ? { nav: { ...nav, dialog: { kind: 'hide', appId: tile.appId, button: 'cancel' } } }
    : send(nav, { kind: 'setTileHidden', appId: tile.appId, hidden: true });
}

/**
 * A click: the focus goes to the element, and then it is OK. An element under the dialog gets nothing, and in the move mode only the moved row
 * gets a click, because the focus cannot leave it.
 */
export function applySettingsClick(nav: SettingsNav, target: SettingsTarget, values: ShellSettings | null, apps: ShellSnapshot['apps']): SettingsStep {
  // A click beside an open field does nothing: the field keeps the focus. A dialog takes only the clicks on its own elements.
  const dialogKind = target.kind === 'dialogButton' ? 'hide' : target.kind === 'languageOption' ? 'language' : null;
  if (!nav.open || nav.edit !== null || (nav.dialog?.kind ?? null) !== dialogKind) return { nav };
  if (nav.move !== null && !(target.kind === 'row' && target.appId === nav.row)) return { nav };
  const focused = ((): SettingsNav => {
    switch (target.kind) {
      case 'section':
        return { ...nav, view: 'list', section: target.section };
      case 'row':
        return { ...nav, view: 'pane', section: 'tiles', row: target.appId };
      case 'switch':
      case 'name':
      case 'order':
        return { ...nav, pageRow: target.kind };
      case 'language':
      case 'userName':
      case 'autostart':
        return { ...nav, view: 'pane', section: 'general', generalRow: target.kind };
      case 'dialogButton':
        return { ...nav, dialog: { ...(nav.dialog as Extract<SettingsDialog, { kind: 'hide' }>), button: target.button } };
      case 'languageOption':
        return { ...nav, dialog: { kind: 'language', option: target.option } };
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

/** A message of a text field from Core (AD-27). */
export type TextMessage =
  | ({ type: 'textOpen' } & TextOpen)
  | ({ type: 'textInsert' } & TextInsert)
  | ({ type: 'textDelete' } & TextDelete)
  | ({ type: 'textFinish' } & TextFinish)
  | ({ type: 'textResult' } & TextResult)
  | ({ type: 'textClose' } & TextClose);

/** The field with a new text; a change of the value removes the error. */
function withText(nav: SettingsNav, edit: TextEdit, text: FieldText): SettingsNav {
  return { ...nav, edit: { ...edit, text, error: text.value === edit.text.value ? edit.error : null } };
}

/** "Gotowe": the whole value goes once, with a `changeId` of its own, so a result after the close finds it. */
function commit(nav: SettingsNav, edit: TextEdit, showId: number): SettingsStep {
  const lastChange = nav.lastChange + 1;
  const changeId = `s${lastChange}`;
  const { field, appId } = edit;
  return {
    nav: {
      ...nav,
      notice: null,
      lastChange,
      edit: { ...edit, changeId },
      pending: { ...nav.pending, [changeId]: { change: { kind: 'text', field, appId }, quiet: false } },
    },
    intent: { type: 'commitText', showId, changeId, field, appId, value: edit.text.value },
  };
}

/**
 * The result of the `commitText` of the open keyboard: saved gives the line "saved" (`textClose` follows), and a failure keeps the field
 * with the error in place of its name.
 */
function textAnswer(nav: SettingsNav, edit: TextEdit, result: TextResult): SettingsNav {
  const pending = Object.fromEntries(Object.entries(nav.pending).filter(([changeId]) => changeId !== edit.changeId));
  const answered = { ...edit, changeId: null };
  if (result.ok) {
    const notice: Notice | null = edit.changeId === null ? nav.notice : { changeId: edit.changeId, kind: 'saved' };
    return { ...nav, pending, notice, edit: answered };
  }
  return { ...nav, pending, edit: { ...answered, error: result.errorCode === 'textTooLong' ? 'tooLong' : 'saveFailed' } };
}

/** One message of a text field. A message of another show does nothing; a show that no field waits for is cancelled. */
export function applyTextMessage(nav: SettingsNav, message: TextMessage): SettingsStep {
  const edit = nav.edit;
  if (message.type === 'textOpen') {
    if (!edit || edit.showId !== null || edit.field !== message.field) return { nav, intent: { type: 'cancelText', showId: message.showId } };
    const opened = { ...nav, edit: { ...edit, showId: message.showId } };
    // The first change from a physical keyboard came before the keyboard opened: Core hears of it now.
    return edit.typed ? { nav: opened, intent: { type: 'textTyped', showId: message.showId } } : { nav: opened };
  }
  if (!edit || edit.showId !== message.showId) return { nav };
  switch (message.type) {
    case 'textInsert':
      return { nav: withText(nav, edit, insertText(edit.text, message.text, TEXT_LIMITS[edit.field])) };
    case 'textDelete':
      return { nav: withText(nav, edit, deleteBackward(edit.text)) };
    case 'textFinish':
      return commit(nav, edit, message.showId);
    case 'textResult':
      return { nav: textAnswer(nav, edit, message) };
    case 'textClose':
      // The row shows the value of `settings` again: the new one after `accepted`, the previous one after `cancelled`.
      return { nav: { ...nav, edit: null } };
  }
}

/**
 * A physical keyboard changed the <input>. A text past the limit is refused. The first change of a show (a typed, a deleted or a refused
 * character) goes to Core as `textTyped`, without its content (UX-25). A delete in an empty field changes nothing.
 */
export function applyTextInput(nav: SettingsNav, text: FieldText): SettingsStep {
  const edit = nav.edit;
  if (!edit) return { nav };
  // A refused text is longer than the limit, so it always differs from the old one.
  const changed = text.value !== edit.text.value;
  const first = changed && !edit.typed;
  const marked = { ...edit, typed: edit.typed || changed };
  // A refused text keeps the old one; the new object makes the row draw again and put the caret back.
  const next = withinLimit(edit.text, text, TEXT_LIMITS[edit.field])
    ? withText(nav, marked, text)
    : { ...nav, edit: { ...marked, text: { ...edit.text } } };
  return first && edit.showId !== null ? { nav: next, intent: { type: 'textTyped', showId: edit.showId } } : { nav: next };
}

/** The caret moved in the <input> (a click in the field). A selection of another value than the field has is late and does nothing. */
export function applyTextSelect(nav: SettingsNav, selection: FieldText): SettingsNav {
  const edit = nav.edit;
  if (!edit || edit.text.value !== selection.value || (edit.text.start === selection.start && edit.text.end === selection.end)) return nav;
  return { ...nav, edit: { ...edit, text: selection } };
}

/** The end of the 3 s of the line "saved" of one change; a newer line stays. */
export function expireSaved(nav: SettingsNav, changeId: string): SettingsNav {
  return nav.notice?.kind === 'saved' && nav.notice.changeId === changeId ? { ...nav, notice: null } : nav;
}
