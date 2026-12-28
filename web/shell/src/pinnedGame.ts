// The tile of a pinned game on the home screen (AD-29, AD-30, "Zakładka Game" of EXPERIENCE.md) with no DOM and no React: the items of its menu,
// what OK does, and the one request of the home screen with its dialog and its error line.
import type { Action } from '../../contracts/generated/action';
import type { SettingChange } from '../../contracts/generated/change-setting';
import type { ComputerState, ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import { BLOCK_MS, DIALOG_OPTIONS, type GameDialog, type GameDialogOption, type MenuItem } from './computerNav';

type AppTile = ShellSnapshot['apps'][number];
export type PinnedTile = AppTile & { pinnedGame: NonNullable<AppTile['pinnedGame']> };

export function isPinned(app: AppTile): app is PinnedTile {
  return app.pinnedGame !== null;
}

export function computerDown(state: ComputerState): boolean {
  return state === 'off' || state === 'unpaired';
}

/** The game runs on the computer, and MediaStation has no window of it: the chip "In game". A computer that is checked counts as not running. */
export function runsOnComputer(app: PinnedTile): boolean {
  return app.state === 'notRunning' && app.pinnedGame.computer === 'on' && app.pinnedGame.running;
}

/** The items of the menu of the tile, in order; the first has the focus at the start. */
export function pinnedMenu(app: PinnedTile): readonly MenuItem[] {
  if (app.state === 'failed') return ['restart', 'unpin'];
  if (app.state === 'background') return app.pinnedGame.gameEnded ? ['disconnect', 'unpin'] : ['disconnect', 'endGame', 'unpin'];
  return runsOnComputer(app) ? ['endGame', 'unpin'] : ['unpin'];
}

/** What OK does on the tile (long OK always opens the menu): start or return, the screen of its computer, the menu, or nothing. */
export function pinnedOk(app: PinnedTile): 'start' | 'computer' | 'menu' | 'none' {
  if (app.state === 'failed') return 'menu';
  if (app.state === 'background') return 'start';
  if (app.state !== 'notRunning') return 'none';
  return computerDown(app.pinnedGame.computer) ? 'computer' : 'start';
}

/** The item that takes the focus when the focused one left the menu, or `null` while it is there: "Disconnect", else the first. */
export function movedItem(items: readonly MenuItem[], item: MenuItem): MenuItem | null {
  if (items.includes(item)) return null;
  return items.includes('disconnect') ? 'disconnect' : items[0]!;
}

/** The one request of a tile whose `gameResult` counts. */
export interface HomeRequest {
  requestId: string;
  appId: string;
  hostId: string;
  /** The game of the request, for the dialog of a conflict and the computer screen; `null` for "Disconnect". */
  gameId: number | null;
}

export type HomeDialog = GameDialog & { appId: string; hostId: string };

/** What did not close: the line under the tile until the next OK on it. */
export interface HomeError {
  appId: string;
  hostId: string;
  kind: 'client' | 'game';
}

export interface HomeNav {
  requested: HomeRequest | null;
  /** While it is open, it takes every Action and click of the home screen. */
  dialog: HomeDialog | null;
  error: HomeError | null;
  /** OK and click on the menu and the dialog do nothing before this time: something moved under the focus (AD-29). */
  blockedUntil: number;
}

export const initialHomeNav: HomeNav = { requested: null, dialog: null, error: null, blockedUntil: 0 };

/** An Intent of the home screen; `focus.ts` adds its `requestId` or `changeId`. */
export type HomeIntent =
  | { type: 'launchGame'; hostId: string; gameId: number; appId?: string; replaceRunning?: true }
  | { type: 'endGame'; hostId: string; gameId: number }
  | { type: 'disconnectGame'; hostId: string }
  | { type: 'changeSetting'; change: SettingChange };

/** The start of the game of the tile, or the return to its window. */
export function launchTile(app: PinnedTile): HomeIntent {
  const { hostId, gameId } = app.pinnedGame;
  return { type: 'launchGame', hostId, gameId, appId: app.appId };
}

/** An item of the menu of a pinned tile: its Intent, or the question before the end of the game. */
export function pinnedChoice(app: PinnedTile, item: MenuItem): { dialog: HomeDialog } | { intent: HomeIntent } | null {
  const { hostId, gameId } = app.pinnedGame;
  switch (item) {
    case 'restart':
      return { intent: launchTile(app) };
    case 'disconnect':
      return { intent: { type: 'disconnectGame', hostId } };
    case 'endGame':
      return { dialog: { kind: 'endGame', gameId, focus: 'cancel', appId: app.appId, hostId } };
    case 'unpin':
      return { intent: { type: 'changeSetting', change: { kind: 'unpinGame', appId: app.appId } } };
    default:
      return null;
  }
}

/** OK on an option of the open dialog. "Back to the running game" starts that game from its own tile, when it has one. */
export function homeDialogChoice(dialog: HomeDialog, option: GameDialogOption, apps: readonly AppTile[]): HomeIntent | null {
  const { hostId } = dialog;
  if (dialog.kind === 'endGame') return option === 'confirm' ? { type: 'endGame', hostId, gameId: dialog.gameId } : null;
  if (option === 'replace') return { type: 'launchGame', hostId, gameId: dialog.gameId, appId: dialog.appId, replaceRunning: true };
  if (option !== 'back') return null;
  const { gameId } = dialog.running;
  const tile = apps.find((app) => app.pinnedGame?.hostId === hostId && app.pinnedGame.gameId === gameId);
  return { type: 'launchGame', hostId, gameId, ...(tile && { appId: tile.appId }) };
}

/** Up and Down between the options of the open dialog; Back and Home are "Cancel". `choice` is the option that OK took. */
export function homeDialogStep(dialog: HomeDialog, action: Action): { dialog: HomeDialog | null; choice?: GameDialogOption } {
  if (action.kind === 'ok') return action.phase === 'press' ? { dialog: null, choice: dialog.focus } : { dialog };
  if (action.kind === 'back' || action.kind === 'home') return { dialog: action.phase === 'press' ? null : dialog };
  if (action.kind !== 'up' && action.kind !== 'down') return { dialog };
  const options = DIALOG_OPTIONS[dialog.kind];
  const next = options[options.indexOf(dialog.focus) + (action.kind === 'up' ? -1 : 1)];
  return { dialog: next === undefined ? dialog : { ...dialog, focus: next } };
}

/**
 * A new snapshot: the line, the request and the dialog of a tile that is gone go, and the question of the end also when the menu of the tile
 * cannot end its game any more.
 */
export function followHome(home: HomeNav, apps: readonly AppTile[], now: number): HomeNav {
  const tileOf = (appId: string) => apps.filter(isPinned).find((app) => app.appId === appId);
  let next = home;
  if (next.error !== null && tileOf(next.error.appId) === undefined) next = { ...next, error: null };
  if (next.requested !== null && tileOf(next.requested.appId) === undefined) next = { ...next, requested: null };
  const { dialog } = next;
  if (dialog === null) return next;
  const tile = tileOf(dialog.appId);
  if (tile !== undefined && tile.state !== 'unavailable' && (dialog.kind !== 'endGame' || pinnedMenu(tile).includes('endGame'))) return next;
  return { ...next, dialog: null, blockedUntil: now + BLOCK_MS };
}
