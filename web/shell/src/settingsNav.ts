// The navigation of the settings screens (AD-26) with no DOM and no React: where the focus stands, the dialog, the move of a tile, the text
// field (AD-27), the form of a new website (AD-31), the changes that wait for their result and the line "saved". The values themselves come
// only from the `settings` message, and those of the Moonlight section from the `moonlight` message (AD-29); its rows are in moonlightRows.ts.
// The rows of the section "Remote" are in learningNav.ts (AD-28).
import type { Action } from '../../contracts/generated/action';
import type { OskTextField } from '../../contracts/generated/open-text-field';
import type { ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import type { ShellProgram, ShellPrograms } from '../../contracts/generated/shell-programs';
import type { SettingResult } from '../../contracts/generated/setting-result';
import type { ShellSettings, SettingsTile } from '../../contracts/generated/shell-settings';
import type { SettingChange, UiLanguage } from '../../contracts/generated/change-setting';
import type { ShellMoonlight } from '../../contracts/generated/shell-moonlight';
import type { TextClose } from '../../contracts/generated/text-close';
import type { TextDelete } from '../../contracts/generated/text-delete';
import type { TextFinish } from '../../contracts/generated/text-finish';
import type { TextInsert } from '../../contracts/generated/text-insert';
import type { TextOpen } from '../../contracts/generated/text-open';
import type { TextResult } from '../../contracts/generated/text-result';
import { BLOCK_MS } from './computerNav';
import { failureSeq, focusedRow, hostOfRow, isMissing, moonlightRows, neighbourRow, type MoonlightRow, type OpenedWindow } from './moonlightRows';
import { remoteRows, type LearningEnd, type RemoteFunction, type RemoteRow } from './learningNav';
import { deleteBackward, insertText, TEXT_LIMITS, textAtEnd, textElements, withinLimit, type FieldText } from './textField';

/** The entries of the section list, in order. `home` is not a section with content: OK on it leaves the settings. */
export const SECTIONS = ['tiles', 'moonlight', 'remote', 'general', 'home'] as const;
export type Section = (typeof SECTIONS)[number];

/** The groups of the tile list, in the order of the tabs of the home screen; also the options of the tab of a new website. */
export const TABS: readonly SettingsTile['category'][] = ['video', 'audio', 'game'];

export type DialogButton = 'cancel' | 'confirm';

/** The rows of the general section, in order. */
export const GENERAL_ROWS = ['language', 'userName', 'autostart'] as const;
export type GeneralRow = (typeof GENERAL_ROWS)[number];

/** The options of the language dialog, in order. */
export const LANGUAGE_OPTIONS: readonly UiLanguage[] = ['auto', 'pl', 'en'];

/** The answers to the question about a website of a service that has a built-in tile, in order (UX-29). */
export const KNOWN_OPTIONS = ['show', 'add', 'cancel'] as const;
export type KnownOption = (typeof KNOWN_OPTIONS)[number];

/**
 * The question before the close of a tile that runs in the background, the question before the removal of a tile or of the learned buttons, the choice of the language,
 * the choice of the tab of a new website or of an own tile (`appId`), or the question about the built-in tile of its service.
 */
export type SettingsDialog =
  | { kind: 'hide'; appId: string; button: DialogButton }
  | { kind: 'remove'; appId: string; button: DialogButton }
  | { kind: 'resetRemote'; button: DialogButton }
  | { kind: 'language'; option: UiLanguage }
  | { kind: 'tab'; option: SettingsTile['category']; appId?: string }
  | { kind: 'knownService'; appId: string; option: KnownOption };

export type Notice =
  | { changeId: string; kind: 'saved' | 'saveFailed' | 'notMoonlight' }
  | { changeId: string; kind: 'closeFailed'; name: string }
  | { changeId: string; kind: 'learning'; result: 'alreadyWorks' | 'unchanged' | 'reverted' };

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

/** A row of the tile page. */
export type PageRow = 'switch' | 'name' | 'tab' | 'order' | 'address' | 'program' | 'remove' | 'unpin';

/**
 * The rows of the tile page, in the order of the mockup: an own tile also changes its tab and is removed; a tile with an address or a program has that
 * row. A computer keeps the name that Moonlight gives it, so it has no name row (AD-29). A pinned game is unpinned from its page.
 */
export function pageRows(tile: Pick<SettingsTile, 'kind' | 'own' | 'url' | 'programName'>): readonly PageRow[] {
  const rows: PageRow[] = tile.kind === 'computer' ? ['switch'] : ['switch', 'name'];
  if (tile.own) rows.push('tab');
  rows.push('order');
  if (tile.url !== null) rows.push('address');
  if (tile.programName !== null) rows.push('program');
  if (tile.own) rows.push('remove');
  if (tile.kind === 'pinnedGame') rows.push('unpin');
  return rows;
}

export type FormRow = 'address' | 'name' | 'tab' | 'add';

/** The form of a new website (AD-31). It lives until the user leaves it; Core writes nothing before `addWebsite`. */
export interface WebsiteForm {
  /** The accepted address; `null` until the first one. */
  url: string | null;
  /** The name that the user typed; `null` takes the suggested one. */
  ownName: string | null;
  suggestedName: string | null;
  category: SettingsTile['category'];
  row: FormRow;
  /** The built-in tile of the service of the address, or `null`. */
  knownService: string | null;
  /** The built-in tiles for which the user chose the website anyway (UX-30). */
  consents: readonly string[];
  /** The `addWebsite` that waits for its result. */
  changeId: string | null;
}

export const NEW_WEBSITE_FORM: WebsiteForm = {
  url: null,
  ownName: null,
  suggestedName: null,
  category: 'video',
  row: 'address',
  knownService: null,
  consents: [],
  changeId: null,
};

export function formName(form: WebsiteForm): string | null {
  return form.ownName ?? form.suggestedName;
}

/** The rows of the form, in order. "Add a tile" is always there: without an address it opens the address field. */
export const FORM_ROWS: readonly FormRow[] = ['address', 'name', 'tab', 'add'];

/** The rows of the subpage of a new tile, in the order of the UX. */
export const KIND_ROWS = ['program', 'website', 'moonlightGame'] as const;
export type KindRow = (typeof KIND_ROWS)[number];

/** Why "Game from Moonlight" takes no OK, or `null` when it does. Before the first `moonlight` message there is no reason to show. */
export function gameKind(moonlight: ShellMoonlight | null): { active: boolean; reason: 'moonlight.missing' | 'settings.moonlight.noComputers' | null } {
  if (moonlight === null) return { active: false, reason: null };
  if (isMissing(moonlight)) return { active: false, reason: 'moonlight.missing' };
  if (moonlight.computers.length === 0) return { active: false, reason: 'settings.moonlight.noComputers' };
  return { active: true, reason: null };
}

/** The game that "Game from Moonlight" pins: the computer, the focused game (`null` for the first) and the `pinGame` that waits for its result. */
export interface GamePick {
  hostId: string;
  gameId: number | null;
  changeId: string | null;
}

/** The program list (AD-26): the same view for "Add a tile" and for the row "App" of a tile page. */
export interface ProgramPicker {
  /** The tile whose row "App" opened the list; `null` for "Add a tile". */
  appId: string | null;
  /** From `programs`; `null` while Core reads. */
  list: readonly ShellProgram[] | null;
  /** `programKey` of the focused row; `null` for the last row, which says where to add a missing program. */
  key: string | null;
  /** The `addProgram`, `setProgram` or `setMoonlightProgram` that waits for its result. */
  changeId: string | null;
  /** The list of the Moonlight program: the row of the current one, from `programs`, and the row of the section that opened the list. */
  moonlight?: { current: string | null; from: MoonlightRow };
}

/** A row that turned into a text field (AD-27). */
export interface TextEdit {
  field: OskTextField;
  /** The tile of a `tileTitle` or `siteAddress` field; `null` for the fields of the form of a new website. */
  appId: string | null;
  /** From `textOpen`; until then the Shell takes only Back and Home, so a refused `openTextField` does not lock the screen. */
  showId: number | null;
  text: FieldText;
  error: 'tooLong' | 'saveFailed' | 'invalidAddress' | null;
  /** The `changeId` of the `commitText` that waits for its result. */
  changeId: string | null;
  /** A physical keyboard typed or deleted a character, or the full field refused one: `textTyped` goes once for the show. */
  typed: boolean;
  /** The address as Core accepted it, from `textResult`; `textClose` sends it for a website tile. */
  accepted: string | null;
}

export interface TileMove {
  /** The tab of the moved tile. */
  category: SettingsTile['category'];
  /** The order of the whole tab that the user builds. The moved tile is `row`. */
  appIds: readonly string[];
}

export interface SettingsNav {
  open: boolean;
  /**
   * `list`: the section list; `pane`: the rows of the section; `tile`: the page of one tile; `addKind` and `website`: a new tile; `programs`: the
   * program list; `gameComputers` and `games`: the choice of a game to pin; `addComputer`: the subpage of a new computer.
   */
  view: 'list' | 'pane' | 'tile' | 'addKind' | 'website' | 'programs' | 'gameComputers' | 'games' | 'addComputer';
  /** The focused (and remembered) computer of the view `gameComputers`; `null` for the first. */
  gameHost: string | null;
  /** The choice of the game while `view` is `games`. */
  gamePick: GamePick | null;
  /** The focused (and remembered) row of the subpage of a new tile. */
  kindRow: KindRow;
  /** The program list while `view` is `programs`. */
  picker: ProgramPicker | null;
  section: Section;
  /** `appId` of the focused (and remembered) row of the tile list, `null` for "Add a tile", its first row; the tile page shows this tile. */
  row: string | null;
  dialog: SettingsDialog | null;
  /** The focused (and remembered) row of the general section. */
  generalRow: GeneralRow;
  /** The focused (and remembered) row of the section "Remote". */
  remoteRow: RemoteRow;
  /** The focused row of the tile page. The page always opens on the switch. */
  pageRow: PageRow;
  /** The move mode of the pane: the list shows only the tab of the moved tile. */
  move: TileMove | null;
  /** The text field that is open; its row has the only focus of the Shell. */
  edit: TextEdit | null;
  /** The form of the new website while `view` is `website`. */
  form: WebsiteForm | null;
  /** By `changeId`. */
  pending: Readonly<Record<string, PendingChange>>;
  notice: Notice | null;
  /** The number of the last `changeId`. */
  lastChange: number;
  /** The focused (and remembered) row of the Moonlight section; `null` for its first row. */
  moonlightRow: MoonlightRow | null;
  /** OK and click in the Moonlight section do nothing before this time: a row left under the focus (AD-29). */
  blockedUntil: number;
  /** The window that the settings opened last. */
  opened: OpenedWindow;
  /** The failure that was there at the OK on "Open Moonlight"; a newer one shows its line. `null` without such an OK on this page. */
  failedAfter: number | null;
}

export const initialSettingsNav: SettingsNav = {
  open: false,
  view: 'list',
  kindRow: 'program',
  picker: null,
  gameHost: null,
  gamePick: null,
  section: 'tiles',
  row: null,
  dialog: null,
  generalRow: 'language',
  remoteRow: 'reset',
  pageRow: 'switch',
  move: null,
  edit: null,
  form: null,
  pending: {},
  notice: null,
  lastChange: 0,
  moonlightRow: null,
  blockedUntil: 0,
  opened: null,
  failedAfter: null,
};

export type SettingIntent =
  | { type: 'changeSetting'; changeId: string; change: SettingChange }
  | { type: 'openTextField'; field: OskTextField; appId: string | null; length?: number }
  | { type: 'commitText'; showId: number; changeId: string; field: OskTextField; appId: string | null; value: string }
  | { type: 'cancelText'; showId: number }
  | { type: 'textTyped'; showId: number }
  | { type: 'requestPrograms' }
  | { type: 'refreshHosts'; hostId?: undefined }
  | { type: 'openMoonlight' }
  | { type: 'openLink' }
  | { type: 'startLearning'; function: RemoteFunction };

export interface SettingsStep {
  nav: SettingsNav;
  intent?: SettingIntent;
}

/** An element of the settings screens that a click can hit. */
export type SettingsTarget =
  | { kind: 'section'; section: Section }
  | { kind: 'row'; appId: string }
  | { kind: 'addTile' }
  | { kind: 'programKind' }
  | { kind: 'websiteKind' }
  | { kind: 'moonlightGameKind' }
  | { kind: 'gameComputerRow'; hostId: string }
  | { kind: 'gameRow'; gameId: number }
  | { kind: 'unpin' }
  | { kind: 'programRow'; key: string | null }
  | { kind: 'program' }
  | { kind: 'formRow'; row: FormRow }
  | { kind: 'address' }
  | { kind: 'knownOption'; option: KnownOption }
  | { kind: 'tabOption'; option: SettingsTile['category'] }
  | { kind: 'switch' }
  | { kind: 'name' }
  | { kind: 'order' }
  | { kind: 'tileTab' }
  | { kind: 'remove' }
  | { kind: 'language' }
  | { kind: 'userName' }
  | { kind: 'autostart' }
  | { kind: 'remoteRow'; row: RemoteRow }
  | { kind: 'dialogButton'; button: DialogButton }
  | { kind: 'languageOption'; option: UiLanguage }
  | { kind: 'moonlightRow'; row: MoonlightRow }
  | { kind: 'moonlightOpen' };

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

/** The tab of the tile that waits for its result, or `undefined`. */
function waitingCategory(nav: Pick<SettingsNav, 'pending'>, appId: string): SettingsTile['category'] | undefined {
  let category: SettingsTile['category'] | undefined;
  for (const { change } of Object.values(nav.pending)) {
    if (change.kind === 'setTileCategory' && change.appId === appId) category = change.category;
  }
  return category;
}

/** Whether a removal or an unpinning of the tile waits for its result. */
function waitingRemove(nav: Pick<SettingsNav, 'pending'>, appId: string): boolean {
  return Object.values(nav.pending).some(({ change }) => (change.kind === 'removeTile' || change.kind === 'unpinGame') && change.appId === appId);
}

/** The tab that the page of the tile shows: the change that waits, else the value of the message. */
export function shownCategory(nav: SettingsNav, tile: Pick<SettingsTile, 'appId' | 'category'>): SettingsTile['category'] {
  return waitingCategory(nav, tile.appId) ?? tile.category;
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
  return TABS.flatMap((category) => {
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

/** The removal or unpinning replaces a hide of the tile that waits, and the host answers only it, so the hide no longer waits. */
function removeTile(nav: SettingsNav, appId: string, kind: 'removeTile' | 'unpinGame' = 'removeTile'): SettingsStep {
  const pending = Object.fromEntries(Object.entries(nav.pending).filter(([, { change }]) => !(change.kind === 'setTileHidden' && change.appId === appId)));
  return send({ ...nav, pending }, { kind, appId });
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

/** The question before a hide or a removal: "Cancel" has the focus at the start, and Back is "Cancel". */
function confirmStep(nav: SettingsNav, dialog: Extract<SettingsDialog, { kind: 'hide' | 'remove' | 'resetRemote' }>, action: Action): SettingsStep {
  switch (action.kind) {
    case 'up':
      return { nav: { ...nav, dialog: { ...dialog, button: 'cancel' } } };
    case 'down':
      return { nav: { ...nav, dialog: { ...dialog, button: 'confirm' } } };
    case 'back':
      return action.phase === 'press' ? { nav: { ...nav, dialog: null } } : { nav };
    case 'ok':
      if (action.phase !== 'press') return { nav };
      if (dialog.button !== 'confirm') return { nav: { ...nav, dialog: null } };
      return dialog.kind === 'resetRemote'
        ? send(nav, { kind: 'resetRemote' })
        : dialog.kind === 'hide'
          ? send(nav, { kind: 'setTileHidden', appId: dialog.appId, hidden: true })
          : removeTile(nav, dialog.appId);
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
  const edit: TextEdit = { field, appId, showId: null, text: textAtEnd(value), error: null, changeId: null, typed: false, accepted: null };
  // A field of the form of a new website has no tile, so Core takes its length from the Shell (AD-27).
  const length = appId === null && field !== 'userName' ? { length: textElements(value).length } : {};
  return { nav: { ...nav, edit }, intent: { type: 'openTextField', field, appId, ...length } };
}

/** Into the rows of the section: the remembered row, else the first. `home` has none; the first row of the tiles is "Add a tile". */
function enterPane(nav: SettingsNav, rows: readonly SettingsTile[]): SettingsNav {
  if (nav.section === 'general' || nav.section === 'moonlight' || nav.section === 'remote') return { ...nav, view: 'pane' };
  const row = rows.find((tile) => tile.appId === nav.row)?.appId ?? null;
  return nav.section === 'tiles' ? { ...nav, view: 'pane', row } : nav;
}

/**
 * The subpage of a new tile (UX, "Dodawanie kafelka"): the program list, the form of a website with the address field and the keyboard, or the
 * choice of a game of Moonlight.
 */
function addKindStep(nav: SettingsNav, action: Action, moonlight: ShellMoonlight | null): SettingsStep {
  if (action.kind === 'back') return { nav: action.phase === 'press' ? { ...nav, view: 'pane', row: null } : nav };
  if (action.kind === 'up' || action.kind === 'down') return { nav: { ...nav, kindRow: step(KIND_ROWS, KIND_ROWS.indexOf(nav.kindRow), action) } };
  if (action.kind !== 'ok' || action.phase !== 'press') return { nav };
  if (nav.kindRow === 'program') return openPrograms(nav, null);
  if (nav.kindRow === 'website') return openField({ ...nav, view: 'website', form: NEW_WEBSITE_FORM, notice: null }, 'siteAddress', null, '');
  return { nav: gameKind(moonlight).active ? { ...nav, view: 'gameComputers', gameHost: null, notice: null } : nav };
}

/** The computer that the view `gameComputers` shows in focus: the remembered one, else the first. */
export function focusedComputer(nav: Pick<SettingsNav, 'gameHost'>, moonlight: ShellMoonlight | null): ShellMoonlight['computers'][number] | undefined {
  return moonlight?.computers.find((computer) => computer.hostId === nav.gameHost) ?? moonlight?.computers[0];
}

/** The computer of the view `games` and the focused game of it: the chosen one, else the first. */
export function pickedGame(pick: GamePick, moonlight: ShellMoonlight | null) {
  const computer = moonlight?.computers.find((entry) => entry.hostId === pick.hostId);
  const game = computer?.games.find((entry) => entry.gameId === pick.gameId) ?? computer?.games[0];
  return { computer, game };
}

/** The computers of "Game from Moonlight": OK opens the games of one, Back goes to the row of the kinds. */
function gameComputersStep(nav: SettingsNav, action: Action, moonlight: ShellMoonlight | null, now: number): SettingsStep {
  if (action.kind === 'back') return { nav: action.phase === 'press' ? { ...nav, view: 'addKind', kindRow: 'moonlightGame' } : nav };
  const computers = moonlight?.computers ?? [];
  const computer = focusedComputer(nav, moonlight);
  if (computer === undefined) return { nav };
  if (action.kind === 'up' || action.kind === 'down') {
    return { nav: { ...nav, gameHost: step(computers, computers.indexOf(computer), action).hostId } };
  }
  if (action.kind !== 'ok' || action.phase !== 'press' || now < nav.blockedUntil) return { nav };
  return { nav: { ...nav, view: 'games', gameHost: computer.hostId, gamePick: { hostId: computer.hostId, gameId: null, changeId: null } } };
}

/** The games of a computer: OK pins the game, or opens the page of the tile that it already has. */
function gamesStep(nav: SettingsNav, pick: GamePick, action: Action, values: ShellSettings | null, moonlight: ShellMoonlight | null, now: number): SettingsStep {
  if (action.kind === 'back') return { nav: action.phase === 'press' ? { ...nav, view: 'gameComputers', gamePick: null, notice: null } : nav };
  // An outdated Moonlight shows its message in place of the games, so no key acts on the games that are known.
  if (moonlight?.program?.state === 'outdated') return { nav };
  const { computer, game } = pickedGame(pick, moonlight);
  if (computer === undefined || game === undefined) return { nav };
  if (action.kind === 'up' || action.kind === 'down') {
    return { nav: { ...nav, gamePick: { ...pick, gameId: step(computer.games, computer.games.indexOf(game), action).gameId } } };
  }
  if (action.kind !== 'ok' || action.phase !== 'press' || pick.changeId !== null || now < nav.blockedUntil) return { nav };
  if (game.pinnedAppId !== null) {
    const known = values?.tiles.some((tile) => tile.appId === game.pinnedAppId);
    return { nav: known ? { ...nav, view: 'tile', section: 'tiles', row: game.pinnedAppId, pageRow: 'switch', notice: null, gamePick: null } : nav };
  }
  const sent = send(nav, { kind: 'pinGame', hostId: pick.hostId, gameId: game.gameId });
  return { ...sent, nav: { ...sent.nav, gamePick: { ...pick, gameId: game.gameId, changeId: `s${sent.nav.lastChange}` } } };
}

/** A new `moonlight` message while the user chooses a game: what left under the focus gives it to the one at its place, and OK waits. */
function gameChoiceArrived(nav: SettingsNav, previous: ShellMoonlight | null, next: ShellMoonlight, now: number): SettingsNav {
  const blockedUntil = now + BLOCK_MS;
  if (next.computers.length === 0 || isMissing(next)) return { ...nav, view: 'addKind', kindRow: 'moonlightGame', gamePick: null, blockedUntil };
  const pick = nav.view === 'games' ? nav.gamePick : null;
  if (pick !== null) {
    const before = pickedGame(pick, previous);
    const after = pickedGame(pick, next);
    if (after.computer === undefined) return { ...nav, view: 'gameComputers', gameHost: null, gamePick: null, blockedUntil };
    if (before.game === undefined) return after.game === undefined ? nav : { ...nav, blockedUntil };
    // The focus stays on its game, also when it stood on the first one and the list gets another first.
    if (after.computer.games.some((game) => game.gameId === before.game!.gameId)) return { ...nav, gamePick: { ...pick, gameId: before.game.gameId } };
    const at = Math.min(before.computer!.games.indexOf(before.game), after.computer.games.length - 1);
    return { ...nav, gamePick: { ...pick, gameId: after.computer.games[at]?.gameId ?? null }, blockedUntil };
  }
  const computer = focusedComputer(nav, previous);
  if (computer === undefined) return nav;
  if (next.computers.some((entry) => entry.hostId === computer.hostId)) return { ...nav, gameHost: computer.hostId };
  const at = Math.min(previous!.computers.indexOf(computer), next.computers.length - 1);
  return { ...nav, gameHost: next.computers[at]!.hostId, blockedUntil };
}

/** Opens the list and asks Core to read it; "Back" works while it reads. */
function openPrograms(nav: SettingsNav, appId: string | null, moonlight?: ProgramPicker['moonlight']): SettingsStep {
  return {
    nav: { ...nav, view: 'programs', notice: null, picker: { appId, list: null, key: null, changeId: null, ...(moonlight && { moonlight }) } },
    intent: { type: 'requestPrograms' },
  };
}

/** The first row of each group of letters. The names that do not start with a letter form one group. */
export function letterStarts(names: readonly string[], language: ShellSettings['language']): number[] {
  const collator = new Intl.Collator(language, { sensitivity: 'base' });
  const letter = (name: string) => {
    const first = [...name][0] ?? '';
    return /^\p{L}/u.test(first) ? first : '';
  };
  return names.flatMap((name, index) => (index === 0 || collator.compare(letter(name), letter(names[index - 1]!)) !== 0 ? [index] : []));
}

/** The tile of a program, or `undefined`. The list can be older than the settings: a tile that is not in them was removed, so the program has none. */
export function tileOfProgram(program: ShellProgram, tiles: readonly SettingsTile[]): SettingsTile | undefined {
  return program.tileAppId === null ? undefined : tiles.find((tile) => tile.appId === program.tileAppId);
}

/** OK on a program: the page of its tile, the way back to the tile page, or the change (UX-32, UX-33). */
function chooseProgram(nav: SettingsNav, picker: ProgramPicker, program: ShellProgram, values: ShellSettings | null): SettingsStep {
  if (picker.moonlight) {
    // The current program writes nothing (UX-37).
    if (program.programKey === picker.moonlight.current) return { nav: leavePicker(nav, picker) };
    const chosen = send(nav, { kind: 'setMoonlightProgram', programKey: program.programKey });
    return { ...chosen, nav: { ...chosen.nav, picker: { ...picker, changeId: `s${chosen.nav.lastChange}` } } };
  }
  if (program.tileAppId !== null && program.tileAppId === picker.appId) return { nav: { ...nav, view: 'tile', pageRow: 'program', picker: null } };
  const tile = tileOfProgram(program, values?.tiles ?? []);
  if (tile) {
    // In the list of a tile page, the row of another tile is inactive.
    if (picker.appId !== null) return { nav };
    return { nav: { ...nav, view: 'tile', section: 'tiles', row: tile.appId, pageRow: 'switch', notice: null, picker: null } };
  }
  const change: SettingChange =
    picker.appId === null
      ? { kind: 'addProgram', programKey: program.programKey }
      : { kind: 'setProgram', appId: picker.appId, programKey: program.programKey };
  const sent = send(nav, change);
  return { ...sent, nav: { ...sent.nav, picker: { ...picker, changeId: `s${sent.nav.lastChange}` } } };
}

/** Back from the program list, to the row that opened it. */
function leavePicker(nav: SettingsNav, picker: ProgramPicker): SettingsNav {
  if (picker.moonlight) return { ...nav, view: 'pane', moonlightRow: picker.moonlight.from, picker: null, notice: null };
  return picker.appId === null ? { ...nav, view: 'addKind', kindRow: 'program', picker: null } : { ...nav, view: 'tile', pageRow: 'program', picker: null };
}

/**
 * The program list: Up and Down move through the programs and the last row, Left and Right jump to the previous and the next letter, and all stop at
 * the ends. Back closes the list, also while Core reads. While a change waits, OK does nothing.
 */
function programsStep(nav: SettingsNav, picker: ProgramPicker, action: Action, values: ShellSettings | null): SettingsStep {
  if (action.kind === 'back') return { nav: action.phase === 'press' ? leavePicker(nav, picker) : nav };
  const list = picker.list;
  if (list === null) return { nav };
  const found = list.findIndex((program) => program.programKey === picker.key);
  const at = picker.key === null || found < 0 ? list.length : found;
  const focus = (index: number): SettingsStep => ({ nav: { ...nav, picker: { ...picker, key: list[index]?.programKey ?? null } } });
  switch (action.kind) {
    case 'up':
    case 'down':
      return focus(step([...list.keys(), list.length], at, action));
    case 'left':
    case 'right': {
      const starts = letterStarts(
        list.map((program) => program.name),
        values?.language ?? 'pl',
      );
      // From the last row, Left goes to the last letter and Right goes nowhere.
      const group = at === list.length ? starts.length : starts.filter((start) => start <= at).length - 1;
      const next = starts[group + (action.kind === 'left' ? -1 : 1)];
      return next === undefined ? { nav } : focus(next);
    }
    case 'ok':
      return action.phase === 'press' && picker.changeId === null && at < list.length ? chooseProgram(nav, picker, list[at]!, values) : { nav };
    default:
      return { nav };
  }
}

/**
 * A `programs` message: it counts only while the list is open. The focus stays on its program; a new list opens on the program of the tile whose
 * page opened it, else on the first row (UX-35).
 */
export function programsArrived(nav: SettingsNav, programs: ShellPrograms): SettingsNav {
  const picker = nav.picker;
  if (!nav.open || nav.view !== 'programs' || picker === null) return nav;
  const list = programs.programs;
  const kept = picker.list !== null && (picker.key === null || list.some((program) => program.programKey === picker.key));
  const moonlight = picker.moonlight && { ...picker.moonlight, current: programs.moonlightProgramKey };
  const first =
    list.find((program) => (moonlight ? program.programKey === moonlight.current : picker.appId !== null && program.tileAppId === picker.appId)) ?? list[0];
  return { ...nav, picker: { ...picker, ...(moonlight && { moonlight }), list, key: kept ? picker.key : (first?.programKey ?? null) } };
}

function formStep(nav: SettingsNav, form: WebsiteForm, action: Action): SettingsStep {
  if (action.kind === 'back') return { nav: action.phase === 'press' ? { ...nav, view: 'addKind', form: null } : nav };
  if (action.kind === 'up' || action.kind === 'down') {
    return { nav: { ...nav, form: { ...form, row: step(FORM_ROWS, FORM_ROWS.indexOf(form.row), action) } } };
  }
  // While the tile is written, the form takes no other choice.
  if (action.kind !== 'ok' || action.phase !== 'press' || form.changeId !== null) return { nav };
  switch (form.row) {
    case 'address':
      return openField(nav, 'siteAddress', null, form.url ?? '');
    case 'name':
      return openField(nav, 'tileTitle', null, formName(form) ?? '');
    case 'tab':
      return { nav: { ...nav, dialog: { kind: 'tab', option: form.category } } };
    case 'add':
      return addWebsite(nav, form);
  }
}

/** "Add a tile" of the form; a service with a built-in tile asks first, unless the user chose the website anyway. */
function addWebsite(nav: SettingsNav, form: WebsiteForm): SettingsStep {
  if (form.url === null) return openField(nav, 'siteAddress', null, '');
  if (form.knownService !== null && !form.consents.includes(form.knownService)) {
    return { nav: { ...nav, dialog: { kind: 'knownService', appId: form.knownService, option: 'show' } } };
  }
  const sent = send(nav, { kind: 'addWebsite', url: form.url, title: formName(form) ?? '', category: form.category });
  return { ...sent, nav: { ...sent.nav, form: { ...form, changeId: `s${sent.nav.lastChange}` } } };
}

/** The list of the tabs: as the list of the languages. For the form it changes the form; for an own tile OK sends a tab that differs. */
function tabStep(nav: SettingsNav, dialog: Extract<SettingsDialog, { kind: 'tab' }>, action: Action, values: ShellSettings | null): SettingsStep {
  switch (action.kind) {
    case 'up':
    case 'down':
      return { nav: { ...nav, dialog: { ...dialog, option: step(TABS, TABS.indexOf(dialog.option), action) } } };
    case 'back':
      return { nav: action.phase === 'press' ? { ...nav, dialog: null } : nav };
    case 'ok': {
      if (action.phase !== 'press') return { nav };
      const { appId, option } = dialog;
      if (appId === undefined) return { nav: { ...nav, dialog: null, form: nav.form && { ...nav.form, category: option } } };
      const tile = values?.tiles.find((candidate) => candidate.appId === appId);
      return tile && shownCategory(nav, tile) !== option
        ? send(nav, { kind: 'setTileCategory', appId, category: option })
        : { nav: { ...nav, dialog: null } };
    }
    default:
      return { nav };
  }
}

/**
 * The question about a built-in tile (UX-29, UX-30): "Show the built-in tile" opens its page and shows it; "Add the website anyway" goes back to
 * the form on "Add a tile" and does not ask about this service again; "Cancel" and Back go back to the address.
 */
function knownStep(nav: SettingsNav, dialog: Extract<SettingsDialog, { kind: 'knownService' }>, action: Action, values: ShellSettings | null): SettingsStep {
  if (action.kind === 'up' || action.kind === 'down') {
    return { nav: { ...nav, dialog: { ...dialog, option: step(KNOWN_OPTIONS, KNOWN_OPTIONS.indexOf(dialog.option), action) } } };
  }
  if ((action.kind !== 'back' && action.kind !== 'ok') || action.phase !== 'press') return { nav };
  const option = action.kind === 'back' ? 'cancel' : dialog.option;
  const form = nav.form;
  if (!form) return { nav: { ...nav, dialog: null } };
  switch (option) {
    case 'cancel':
      return { nav: { ...nav, dialog: null, form: { ...form, row: 'address' } } };
    case 'add':
      return { nav: { ...nav, dialog: null, form: { ...form, consents: [...form.consents, dialog.appId], row: 'add' } } };
    case 'show': {
      const tile = values?.tiles.find((candidate) => candidate.appId === dialog.appId);
      if (!tile) return { nav: { ...nav, dialog: null } };
      const page: SettingsNav = { ...nav, dialog: null, form: null, view: 'tile', section: 'tiles', row: tile.appId, pageRow: 'switch' };
      return shownHidden(nav, tile) ? send(page, { kind: 'setTileHidden', appId: tile.appId, hidden: false }) : { nav: page };
    }
  }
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

/**
 * The rows of the section "Remote": OK asks before it gives the standard buttons back, or starts the learning of one function. The line of the
 * learning comes from its end.
 */
function remoteStep(nav: SettingsNav, action: Action, values: ShellSettings | null): SettingsStep {
  if (action.kind === 'left') return { nav: { ...nav, view: 'list' } };
  if (!values) return { nav };
  const rows = remoteRows(values.remote);
  if (action.kind === 'up' || action.kind === 'down') return { nav: { ...nav, remoteRow: step(rows, rows.indexOf(nav.remoteRow), action) } };
  if (action.kind !== 'ok' || action.phase !== 'press') return { nav };
  return nav.remoteRow === 'reset'
    ? { nav: { ...nav, dialog: { kind: 'resetRemote', button: 'cancel' } } }
    : { nav: { ...nav, notice: null }, intent: { type: 'startLearning', function: nav.remoteRow } };
}

/** The end of a learning that the screen showed: its line in the header, when the settings are open. */
export function learningEnded(nav: SettingsNav, { learnId, result }: LearningEnd): SettingsNav {
  if (!nav.open) return nav;
  const changeId = `l${learnId}`;
  const notice: Notice = result === 'saved' || result === 'saveFailed' ? { changeId, kind: result } : { changeId, kind: 'learning', result };
  return { ...nav, notice };
}

/** The OK that opens a window of another application. A line of an earlier failure goes. */
function openWindow(nav: SettingsNav, opened: 'moonlight' | 'link', moonlight: ShellMoonlight | null): SettingsStep {
  return {
    nav: { ...nav, notice: null, opened, failedAfter: opened === 'moonlight' ? failureSeq(moonlight) : null },
    intent: { type: opened === 'moonlight' ? 'openMoonlight' : 'openLink' },
  };
}

/** The rows of the Moonlight section (AD-29). A computer opens the page of its tile. */
function moonlightStep(nav: SettingsNav, action: Action, values: ShellSettings | null, moonlight: ShellMoonlight | null, now: number): SettingsStep {
  if (action.kind === 'left') return { nav: { ...nav, view: 'list' } };
  const rows = moonlightRows(moonlight);
  const row = focusedRow(moonlight, nav.moonlightRow);
  if (action.kind === 'up' || action.kind === 'down') return { nav: { ...nav, moonlightRow: step(rows, rows.indexOf(row), action) } };
  if (action.kind !== 'ok' || action.phase !== 'press' || now < nav.blockedUntil) return { nav };
  const at: SettingsNav = { ...nav, moonlightRow: row };
  const hostId = hostOfRow(row);
  if (hostId !== null) {
    // The `settings` message has the tile of the computer; before it does, there is no page to show.
    return values?.tiles.some((tile) => tile.appId === hostId) ? { nav: { ...at, view: 'tile', row: hostId, pageRow: 'switch', notice: null } } : { nav };
  }
  switch (row) {
    case 'program':
    case 'locate':
      return openPrograms(at, null, { current: null, from: row });
    case 'add':
      return { nav: { ...at, view: 'addComputer', notice: null, opened: null, failedAfter: null } };
    case 'refresh':
      return moonlight?.refreshing ? { nav: at } : { nav: at, intent: { type: 'refreshHosts' } };
    default:
      return openWindow(at, 'link', moonlight);
  }
}

/** The subpage of a new computer: its one button opens the Moonlight window, and Back goes to its row. */
function addComputerStep(nav: SettingsNav, action: Action, moonlight: ShellMoonlight | null): SettingsStep {
  if (action.kind === 'back') return { nav: action.phase === 'press' ? { ...nav, view: 'pane', opened: null, failedAfter: null } : nav };
  return action.kind === 'ok' && action.phase === 'press' ? openWindow(nav, 'moonlight', moonlight) : { nav };
}

/** A new `moonlight` message: a row that left under the focus gives it to its neighbour, and OK waits (AD-29). */
export function moonlightArrived(nav: SettingsNav, previous: ShellMoonlight | null, next: ShellMoonlight, now: number): SettingsNav {
  if (nav.open && (nav.view === 'gameComputers' || nav.view === 'games')) return gameChoiceArrived(nav, previous, next, now);
  if (!nav.open || nav.section !== 'moonlight') return nav;
  const row = focusedRow(previous, nav.moonlightRow);
  const to = neighbourRow(previous, next, row);
  return to === row ? nav : { ...nav, moonlightRow: to, blockedUntil: now + BLOCK_MS };
}

/**
 * One Action while the settings are open. `apps` are the tiles of the snapshot: a tile that runs in the background asks before it is hidden.
 * `moonlight` is the last message of the Moonlight section, and `now` the clock of its 500 ms rule.
 */
export function applySettingsAction(
  nav: SettingsNav,
  action: Action,
  values: ShellSettings | null,
  apps: ShellSnapshot['apps'],
  moonlight: ShellMoonlight | null = null,
  now = 0,
): SettingsStep {
  if (action.kind === 'home') return action.phase === 'press' ? { nav: closeSettings(nav) } : { nav };
  // The keyboard of an open field takes every other Action; before it opens, Back closes the field.
  if (nav.edit !== null) {
    return { nav: nav.edit.showId === null && action.kind === 'back' && action.phase === 'press' ? { ...nav, edit: null } : nav };
  }
  if (nav.dialog !== null) {
    switch (nav.dialog.kind) {
      case 'language':
        return languageStep(nav, nav.dialog, action, values);
      case 'hide':
      case 'remove':
      case 'resetRemote':
        return confirmStep(nav, nav.dialog, action);
      case 'tab':
        return tabStep(nav, nav.dialog, action, values);
      case 'knownService':
        return knownStep(nav, nav.dialog, action, values);
    }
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

  if (nav.view === 'addKind') return addKindStep(nav, action, moonlight);
  if (nav.view === 'gameComputers') return gameComputersStep(nav, action, moonlight, now);
  if (nav.view === 'games') return nav.gamePick ? gamesStep(nav, nav.gamePick, action, values, moonlight, now) : { nav };
  if (nav.view === 'website') return nav.form ? formStep(nav, nav.form, action) : { nav };
  if (nav.view === 'programs') return nav.picker ? programsStep(nav, nav.picker, action, values) : { nav };
  if (nav.view === 'addComputer') return addComputerStep(nav, action, moonlight);

  const tile = rows.find((row) => row.appId === nav.row) ?? rows[0];
  if (action.kind === 'back') {
    return { nav: press ? { ...nav, view: nav.view === 'tile' ? 'pane' : 'list' } : nav };
  }

  if (nav.view === 'pane' && nav.section === 'general') return generalStep(nav, action, values);
  if (nav.view === 'pane' && nav.section === 'moonlight') return moonlightStep(nav, action, values, moonlight, now);
  if (nav.view === 'pane' && nav.section === 'remote') return remoteStep(nav, action, values);

  if (nav.view === 'pane') {
    // "Add a tile" is the first row; a remembered tile that is gone gives it.
    const ids = [null, ...rows.map((row) => row.appId)];
    const at = Math.max(0, ids.indexOf(nav.row));
    const row = ids[at] ?? null;
    switch (action.kind) {
      case 'up':
      case 'down':
        return { nav: { ...nav, row: step(ids, at, action) } };
      case 'left':
        return { nav: { ...nav, view: 'list' } };
      case 'ok':
        if (!press) return { nav };
        return { nav: row === null ? { ...nav, view: 'addKind', row: null, kindRow: 'program' } : { ...nav, view: 'tile', row, pageRow: 'switch' } };
      default:
        return { nav };
    }
  }

  // The tile page (pageRows). A change that waits blocks its own row and the move, not the name; a removal that waits blocks OK on the page.
  if (action.kind === 'up' || action.kind === 'down') {
    if (!tile) return { nav };
    const onPage = pageRows(tile);
    return { nav: { ...nav, pageRow: step(onPage, onPage.indexOf(nav.pageRow), action) } };
  }
  if (action.kind !== 'ok' || !press || !tile || waitingRemove(nav, tile.appId)) return { nav };
  if (nav.pageRow === 'name') return openField(nav, 'tileTitle', tile.appId, tile.title);
  if (nav.pageRow === 'address') return openField(nav, 'siteAddress', tile.appId, tile.url ?? '');
  if (nav.pageRow === 'program') return openPrograms(nav, tile.appId);
  if (nav.pageRow === 'remove') return { nav: { ...nav, dialog: { kind: 'remove', appId: tile.appId, button: 'cancel' } } };
  // Unpinning asks no question: the game keeps running on its computer.
  if (nav.pageRow === 'unpin') return removeTile(nav, tile.appId, 'unpinGame');
  if (nav.pageRow === 'tab') {
    return waitingCategory(nav, tile.appId) === undefined
      ? { nav: { ...nav, dialog: { kind: 'tab', option: tile.category, appId: tile.appId } } }
      : { nav };
  }
  if (nav.pageRow === 'order') {
    if (waitingOrder(nav, tile.category) !== undefined || waitingCategory(nav, tile.appId) !== undefined) return { nav };
    const move: TileMove = { category: tile.category, appIds: tabIds(values, nav, tile.category) };
    // The move goes on in the tile list, also from a page that the Moonlight section opened.
    return { nav: { ...nav, view: 'pane', section: 'tiles', row: tile.appId, move } };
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
export function applySettingsClick(
  nav: SettingsNav,
  target: SettingsTarget,
  values: ShellSettings | null,
  apps: ShellSnapshot['apps'],
  moonlight: ShellMoonlight | null = null,
  now = 0,
): SettingsStep {
  // A click beside an open field does nothing: the field keeps the focus. A dialog takes only the clicks on its own elements.
  const dialogKind: SettingsDialog['kind'] | null =
    target.kind === 'dialogButton'
      ? nav.dialog?.kind === 'remove' || nav.dialog?.kind === 'resetRemote'
        ? nav.dialog.kind
        : 'hide'
      : target.kind === 'languageOption'
        ? 'language'
        : target.kind === 'tabOption'
          ? 'tab'
          : target.kind === 'knownOption'
            ? 'knownService'
            : null;
  if (!nav.open || nav.edit !== null || (nav.dialog?.kind ?? null) !== dialogKind) return { nav };
  if (nav.move !== null && !(target.kind === 'row' && target.appId === nav.row)) return { nav };
  // An inactive row takes no click.
  if (target.kind === 'moonlightGameKind' && !gameKind(moonlight).active) return { nav };
  const focused = ((): SettingsNav => {
    switch (target.kind) {
      case 'section':
        return { ...nav, view: 'list', section: target.section };
      case 'row':
        return { ...nav, view: 'pane', section: 'tiles', row: target.appId };
      case 'addTile':
        return { ...nav, view: 'pane', section: 'tiles', row: null };
      case 'programKind':
        return { ...nav, view: 'addKind', kindRow: 'program' };
      case 'websiteKind':
        return { ...nav, view: 'addKind', kindRow: 'website' };
      case 'moonlightGameKind':
        return { ...nav, view: 'addKind', kindRow: 'moonlightGame' };
      case 'gameComputerRow':
        return { ...nav, view: 'gameComputers', gameHost: target.hostId };
      case 'gameRow':
        return { ...nav, gamePick: nav.gamePick && { ...nav.gamePick, gameId: target.gameId } };
      case 'unpin':
        return { ...nav, pageRow: 'unpin' };
      case 'programRow':
        return { ...nav, picker: nav.picker && { ...nav.picker, key: target.key } };
      case 'program':
        return { ...nav, pageRow: 'program' };
      case 'formRow':
        return { ...nav, form: nav.form && { ...nav.form, row: target.row } };
      case 'address':
        return { ...nav, pageRow: 'address' };
      case 'tabOption':
        return { ...nav, dialog: { ...(nav.dialog as Extract<SettingsDialog, { kind: 'tab' }>), option: target.option } };
      case 'knownOption':
        return { ...nav, dialog: { ...(nav.dialog as Extract<SettingsDialog, { kind: 'knownService' }>), option: target.option } };
      case 'switch':
      case 'name':
      case 'order':
      case 'remove':
        return { ...nav, pageRow: target.kind };
      case 'tileTab':
        return { ...nav, pageRow: 'tab' };
      case 'language':
      case 'userName':
      case 'autostart':
        return { ...nav, view: 'pane', section: 'general', generalRow: target.kind };
      case 'remoteRow':
        return { ...nav, view: 'pane', section: 'remote', remoteRow: target.row };
      case 'dialogButton':
        return { ...nav, dialog: { ...(nav.dialog as Extract<SettingsDialog, { kind: 'hide' | 'remove' | 'resetRemote' }>), button: target.button } };
      case 'languageOption':
        return { ...nav, dialog: { kind: 'language', option: target.option } };
      case 'moonlightRow':
        return { ...nav, view: 'pane', section: 'moonlight', moonlightRow: target.row };
      case 'moonlightOpen':
        return nav;
    }
  })();
  return applySettingsAction(focused, { kind: 'ok', phase: 'press', source: 'keyboard', tsMono: 0 }, values, apps, moonlight, now);
}

/**
 * A new `settings` message. When the tile of the remembered row is gone (a removal), its dialog, its move and its field go, its page becomes the
 * list, and the focus goes to the row at the same place in ["Add a tile", …tiles], or to the last row past the end (E02-REQ-13).
 */
export function settingsArrived(nav: SettingsNav, previous: ShellSettings | null, next: ShellSettings): SettingsNav {
  const gone = nav.row;
  if (!nav.open || gone === null || next.tiles.some((tile) => tile.appId === gone)) return nav;
  const at = tileRows(previous, nav).findIndex((tile) => tile.appId === gone) + 1;
  if (at === 0) return nav;
  // The list of the Moonlight program belongs to no tile, so a computer that leaves does not close it.
  if (nav.picker?.moonlight) return { ...nav, row: null };
  const rows = [null, ...tileRows(next, nav).map((tile) => tile.appId)];
  return {
    ...nav,
    view: nav.view === 'tile' || nav.view === 'programs' ? 'pane' : nav.view,
    picker: null,
    row: rows[Math.min(at, rows.length - 1)] ?? null,
    dialog: nav.dialog && 'appId' in nav.dialog && nav.dialog.appId === gone ? null : nav.dialog,
    move: null,
    edit: nav.edit?.appId === gone ? null : nav.edit,
  };
}

/** The answer of the host. It takes only its own change; an answer to a change that does not wait does nothing. */
export function applySettingResult(nav: SettingsNav, result: SettingResult, values: ShellSettings | null = null): SettingsNav {
  const entry = Object.entries(nav.pending).find(([changeId]) => changeId === result.changeId);
  if (!entry) return nav;
  const pending = Object.fromEntries(Object.entries(nav.pending).filter(([changeId]) => changeId !== result.changeId));
  if (!nav.open || entry[1].quiet) return { ...nav, pending };
  if (nav.form?.changeId === result.changeId) {
    const appId = result.args?.appId;
    // The new tile opens its page with the line "saved"; Back goes to its row of the tile list (UX-34). The `settings` with the tile come before
    // this result (AD-26); without the tile in them the list of the tiles is the place.
    if (result.ok && appId) {
      const notice: Notice = { changeId: result.changeId, kind: 'saved' };
      const added = { ...nav, pending, notice, section: 'tiles', form: null, dialog: null } as const;
      return values?.tiles.some((tile) => tile.appId === appId)
        ? { ...added, view: 'tile', row: appId, pageRow: 'switch' }
        : { ...added, view: 'pane', row: null };
    }
    nav = { ...nav, form: { ...nav.form, changeId: null } };
  }
  const pick = nav.gamePick;
  if (pick !== null && pick.changeId === result.changeId) {
    const appId = result.args?.appId;
    // The new tile opens its page with the line "saved", as a new program does.
    if (result.ok && appId) {
      const notice: Notice = { changeId: result.changeId, kind: 'saved' };
      const done = { ...nav, pending, notice, section: 'tiles', gamePick: null, dialog: null } as const;
      return values?.tiles.some((tile) => tile.appId === appId)
        ? { ...done, view: 'tile', row: appId, pageRow: 'switch' }
        : { ...done, view: 'pane', row: null };
    }
    nav = { ...nav, gamePick: { ...pick, changeId: null } };
  }
  const picker = nav.picker;
  if (picker?.moonlight && picker.changeId === result.changeId) {
    // The new program returns to the row of the program; a refused one keeps the list and says why.
    if (result.ok) return { ...nav, pending, view: 'pane', picker: null, moonlightRow: 'program', notice: { changeId: result.changeId, kind: 'saved' } };
    const kind = result.errorCode === 'notMoonlight' ? 'notMoonlight' : 'saveFailed';
    return { ...nav, pending, picker: { ...picker, changeId: null }, notice: { changeId: result.changeId, kind } };
  }
  if (picker !== null && picker.changeId === result.changeId) {
    const appId = picker.appId ?? result.args?.appId;
    // A new tile opens its page on the switch (UX-34); a new program of a tile goes back to the row "App" with the new name.
    if (result.ok && appId) {
      const notice: Notice = { changeId: result.changeId, kind: 'saved' };
      const done = { ...nav, pending, notice, section: 'tiles', picker: null, dialog: null } as const;
      return values?.tiles.some((tile) => tile.appId === appId)
        ? { ...done, view: 'tile', row: appId, pageRow: picker.appId === null ? 'switch' : 'program' }
        : { ...done, view: 'pane', row: null };
    }
    nav = { ...nav, picker: { ...picker, changeId: null } };
  }
  const notice: Notice = result.ok
    ? { changeId: result.changeId, kind: 'saved' }
    : result.errorCode === 'appCloseFailed'
      ? { changeId: result.changeId, kind: 'closeFailed', name: result.args?.name ?? '' }
      : { changeId: result.changeId, kind: result.errorCode === 'notMoonlight' ? 'notMoonlight' : 'saveFailed' };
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

/** What an accepted value of a field of the form changes. A new address leaves a name of the user. */
function formAnswer(form: WebsiteForm, edit: TextEdit, result: TextResult): WebsiteForm {
  if (edit.field !== 'siteAddress') {
    // The suggested name, taken as it is, is no name of the user.
    const typed = edit.text.value.trim();
    return { ...form, ownName: typed && typed !== form.suggestedName ? typed : null };
  }
  return {
    ...form,
    url: result.url ?? form.url,
    suggestedName: result.suggestedTitle ?? null,
    knownService: result.knownService ?? null,
    row: 'add',
  };
}

/**
 * The result of the `commitText` of the open keyboard: saved gives the line "saved" (`textClose` follows), and a failure keeps the field
 * with the error in place of its name. The address field and the name of a new website only check the value, so they give no line.
 */
function textAnswer(nav: SettingsNav, edit: TextEdit, result: TextResult): SettingsNav {
  const pending = Object.fromEntries(Object.entries(nav.pending).filter(([changeId]) => changeId !== edit.changeId));
  const answered = { ...edit, changeId: null };
  if (result.ok) {
    const checkOnly = edit.field === 'siteAddress' || (edit.field === 'tileTitle' && edit.appId === null);
    const notice: Notice | null = checkOnly || edit.changeId === null ? nav.notice : { changeId: edit.changeId, kind: 'saved' };
    const form = checkOnly && edit.appId === null && nav.form ? formAnswer(nav.form, edit, result) : nav.form;
    return { ...nav, pending, notice, form, edit: { ...answered, accepted: result.url ?? null } };
  }
  const error = result.errorCode === 'textTooLong' ? 'tooLong' : result.errorCode === 'invalidAddress' ? 'invalidAddress' : 'saveFailed';
  return { ...nav, pending, edit: { ...answered, error } };
}

/**
 * The keyboard closed. The address of a website tile goes to Core now; in the form of a new website a service with a built-in tile asks about
 * it here, after the keyboard, so there are never two layers over the screen.
 */
function textClosed(nav: SettingsNav, edit: TextEdit, reason: TextClose['reason']): SettingsStep {
  // The row shows the value of `settings` again: the new one after `accepted`, the previous one after `cancelled`.
  const closed: SettingsNav = { ...nav, edit: null };
  if (reason !== 'accepted' || edit.field !== 'siteAddress' || edit.accepted === null) return { nav: closed };
  if (edit.appId !== null) return send(closed, { kind: 'setWebsiteUrl', appId: edit.appId, url: edit.accepted });
  const form = closed.form;
  return form?.knownService && !form.consents.includes(form.knownService)
    ? { nav: { ...closed, dialog: { kind: 'knownService', appId: form.knownService, option: 'show' } } }
    : { nav: closed };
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
      return textClosed(nav, edit, message.reason);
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
