// The computer screen (AD-29) with no DOM and no React: what it shows, where the focus stands and when OK waits. The games, the state and the
// session bar (`sessionBarRules.ts`, AD-30) come only from the `moonlight` message, and the one clock of the 500 ms rule is a parameter.
import type { Action } from '../../contracts/generated/action';
import type { SettingChange } from '../../contracts/generated/change-setting';
import type { ShellComputer, ShellGame } from '../../contracts/generated/shell-moonlight';
import type { OpenedWindow } from './moonlightRows';
import type { BarButton, SessionBar } from './sessionBarRules';

export const COLUMNS = 6;
/** How long OK and a click do nothing after a move of the focus that the user did not make (AD-29). */
export const BLOCK_MS = 500;

/** The grid of covers, or the message in its place. */
export type ComputerBody = 'grid' | 'loading' | 'off' | 'unpaired' | 'failed' | 'denied' | 'empty' | 'outdated';
export type ComputerButton = 'checkAgain' | 'tryAgain' | 'openMoonlight' | 'openDownload';

/** The buttons of each body, in order; the first has the focus. */
export const BODY_BUTTONS: Record<ComputerBody, readonly ComputerButton[]> = {
  grid: [],
  loading: [],
  off: ['checkAgain', 'openMoonlight'],
  unpaired: ['openMoonlight'],
  failed: ['tryAgain', 'openMoonlight'],
  denied: ['tryAgain', 'openMoonlight'],
  empty: [],
  outdated: ['openDownload', 'openMoonlight'],
};

export type GameDialogOption = 'cancel' | 'confirm' | 'back' | 'replace';

/** An item of a menu over a tile or a cover: of an app of the MVP, of a pinned game, or of a cover (`pinned-tile` and `appmenu` of DESIGN.md). */
export type MenuItem = 'restart' | 'close' | 'disconnect' | 'endGame' | 'unpin' | 'start' | 'pin';

/** The menu of a cover: the game starts, or it goes to or leaves the Game tab. */
export function coverMenu(game: ShellGame): readonly MenuItem[] {
  return game.pinnedAppId === null ? ['start', 'pin'] : ['start', 'unpin'];
}

/** The question of the screen before the end of a game (AD-30). `focus` is the focused option. */
export type GameDialog =
  | { kind: 'endGame'; gameId: number; focus: GameDialogOption }
  /** The computer runs `running`; `gameId` is the game that the user asked for. */
  | { kind: 'otherGame'; running: { gameId: number; title: string | null }; gameId: number; focus: GameDialogOption };

/** The options of each dialog, one under the other; the first is the safe answer and has the start focus. */
export const DIALOG_OPTIONS: Record<GameDialog['kind'], readonly GameDialogOption[]> = {
  endGame: ['cancel', 'confirm'],
  otherGame: ['back', 'replace', 'cancel'],
};

export interface ComputerNav {
  hostId: string;
  body: ComputerBody;
  /** The focused cover of the grid; `null` in a message. */
  gameId: number | null;
  /** The place of the focused cover: the focus goes to it when the game leaves the list. */
  gameIndex: number;
  /** The focused button of a message; `null` in the grid and in a message with no button. */
  button: ComputerButton | null;
  /** OK and click do nothing before this time. */
  blockedUntil: number;
  /** The window that this screen opened last. */
  opened: OpenedWindow;
  /** The failure that was there at the OK on "Open Moonlight" or on a game; a newer one shows its line. `null` without such an OK. */
  failedAfter: number | null;
  /** The focused button of the session bar; `null` while the focus is in the grid or in the message. */
  bar: BarButton | null;
  /** The screen was entered before the state of the computer was known: the first message with it sets the start focus. */
  entry: boolean;
  /** The `requestId` of the launch or the end that this screen asked for last, so only its `gameResult` counts. */
  requested: string | null;
  /** The game of that request, for the dialog of a conflict: the `gameResult` does not have it. */
  requestedGame: number | null;
  /** The `requestId` of the last "Disconnect"; only the failure of the close of the client counts for it. */
  disconnecting: string | null;
  /** The open dialog, or `null`. While it is open, it takes every Action and click. */
  dialog: GameDialog | null;
  /** The open menu of a cover (long OK), or `null`. While it is open, it takes every Action and click. */
  menu: { gameId: number; item: MenuItem } | null;
  /** What did not close, for the line under the name: the client of a game, or the game on the computer; `null` without such a failure. */
  closeFailed: { kind: 'client'; title: string | null } | { kind: 'game' } | null;
}

export type ComputerIntent =
  | { type: 'refreshHosts'; hostId: string }
  | { type: 'openMoonlight' }
  | { type: 'openLink' }
  /** `gameId` `null` is the return to the window of the live session; `appId` is the tile of a pinned game that starts it. `focus.ts` adds the `requestId`. */
  | { type: 'launchGame'; hostId: string; gameId: number | null; appId?: string; replaceRunning?: true }
  /** Pinning and unpinning from the menu of a cover; `focus.ts` adds the `changeId`. */
  | { type: 'changeSetting'; change: SettingChange }
  | { type: 'endGame'; hostId: string; gameId: number }
  | { type: 'disconnectGame'; hostId: string };

export interface ComputerStep {
  nav: ComputerNav;
  intent?: ComputerIntent;
}

/** An element of the screen that a click can hit. */
export type ComputerTarget =
  | { kind: 'game'; gameId: number }
  | { kind: 'computerButton'; button: ComputerButton }
  | { kind: 'barButton'; button: BarButton }
  | { kind: 'gameDialog'; option: GameDialogOption }
  | { kind: 'menuItem'; item: MenuItem }
  | { kind: 'menuBackdrop' };

/**
 * What the screen shows for `computer`; `previous` is what it shows now, or `null` when it opens. An open grid does not turn into a message of
 * the state, and such a message stays while the computer is checked. With an `outdated` Moonlight the screen only asks to update it (AD-29).
 */
export function bodyOf(computer: ShellComputer, previous: ComputerBody | null, outdated = false): ComputerBody {
  if (outdated) return 'outdated';
  const games = computer.games.length > 0;
  if (previous === 'grid' && games) return 'grid';
  if (computer.state === 'off' || computer.state === 'unpaired') return computer.state;
  if (computer.state === 'checking' && (previous === 'off' || previous === 'unpaired')) return previous;
  if (games) return 'grid';
  switch (computer.listState) {
    case 'failed':
      return 'failed';
    case 'listDenied':
      return 'denied';
    case 'ready':
      return 'empty';
    default:
      return 'loading';
  }
}

/** The screen with `gameId` in focus, or with the first cover when the list does not have it. */
function atGame(nav: ComputerNav, computer: ShellComputer, gameId: number | null): ComputerNav {
  const found = computer.games.findIndex((game) => game.gameId === gameId);
  const index = Math.max(0, found);
  return { ...nav, gameId: computer.games[index]?.gameId ?? null, gameIndex: index };
}

/**
 * A new screen of `computer`: the focus on the first button of the session bar, else on the last chosen game, else on the first cover or
 * button. While the computer is checked the start focus comes with the first message that knows its state.
 */
export function openComputer(computer: ShellComputer, lastGame: number | undefined, outdated = false, bar: SessionBar | null = null): ComputerNav {
  const body = bodyOf(computer, null, outdated);
  const nav: ComputerNav = {
    hostId: computer.hostId,
    body,
    gameId: null,
    gameIndex: 0,
    button: BODY_BUTTONS[body][0] ?? null,
    blockedUntil: 0,
    opened: null,
    failedAfter: null,
    bar: bar?.buttons[0] ?? null,
    entry: computer.state === 'checking',
    requested: null,
    requestedGame: null,
    disconnecting: null,
    dialog: null,
    menu: null,
    closeFailed: null,
  };
  return body === 'grid' ? atGame(nav, computer, lastGame ?? null) : nav;
}

/**
 * The focus of a button of the bar that is gone goes to the first button of the bar, or back to the body (AD-30). From "End the game" it goes to
 * "Disconnect" when the bar has it.
 */
function keepBar(nav: ComputerNav, bar: SessionBar | null, now: number): ComputerNav {
  if (nav.bar === null || bar?.buttons.includes(nav.bar)) return nav;
  const next = nav.bar === 'endGame' && bar?.buttons.includes('disconnect') ? 'disconnect' : (bar?.buttons[0] ?? null);
  return { ...nav, bar: next, blockedUntil: now + BLOCK_MS };
}

/** A dialog closes when the grid turns into a message, and the question of the end also when the bar cannot end its game any more. */
function keepDialog(nav: ComputerNav, previous: ComputerBody, bar: SessionBar | null, now: number): ComputerNav {
  const { dialog } = nav;
  // The bar stands above a message too, so a dialog that opened there stays.
  const gridGone = previous === 'grid' && nav.body !== 'grid';
  if (dialog === null || (!gridGone && (dialog.kind === 'otherGame' || bar?.endGameId === dialog.gameId))) return nav;
  return { ...nav, dialog: null, blockedUntil: now + BLOCK_MS };
}

/** A new `moonlight` message. A move of the focus here is not the move of the user: OK and click wait 500 ms (AD-29). */
export function updateComputer(
  nav: ComputerNav,
  computer: ShellComputer,
  now: number,
  outdated = false,
  bar: SessionBar | null = null,
): ComputerNav {
  return keepMenu(keepDialog(followComputer(nav, computer, now, outdated, bar), nav.body, bar, now), computer, now);
}

/** The menu of a cover closes when its game or the grid is gone; an item that left it gives the focus to the first one, and OK waits. */
function keepMenu(nav: ComputerNav, computer: ShellComputer, now: number): ComputerNav {
  const { menu } = nav;
  if (menu === null) return nav;
  const game = computer.games.find((candidate) => candidate.gameId === menu.gameId);
  const blockedUntil = now + BLOCK_MS;
  if (nav.body !== 'grid' || game === undefined) return { ...nav, menu: null, blockedUntil };
  const items = coverMenu(game);
  return items.includes(menu.item) ? nav : { ...nav, menu: { ...menu, item: items[0]! }, blockedUntil };
}

/** The focus of the screen after a new `moonlight` message. */
function followComputer(nav: ComputerNav, computer: ShellComputer, now: number, outdated: boolean, bar: SessionBar | null): ComputerNav {
  if (nav.entry && computer.state !== 'checking') {
    const { opened, failedAfter, requested, requestedGame, disconnecting, dialog, closeFailed } = nav;
    const start = openComputer(computer, nav.gameId ?? undefined, outdated, bar);
    return { ...start, opened, failedAfter, requested, requestedGame, disconnecting, dialog, closeFailed, blockedUntil: now + BLOCK_MS };
  }
  const body = bodyOf(computer, nav.body, outdated);
  const blockedUntil = now + BLOCK_MS;
  if (body !== nav.body) {
    const next: ComputerNav = { ...nav, body, gameId: null, gameIndex: 0, button: BODY_BUTTONS[body][0] ?? null, blockedUntil };
    return keepBar(body === 'grid' ? atGame(next, computer, null) : next, bar, now);
  }
  if (body !== 'grid') return keepBar(nav, bar, now);
  const found = computer.games.findIndex((game) => game.gameId === nav.gameId);
  if (found >= 0) return keepBar(found === nav.gameIndex ? nav : { ...nav, gameIndex: found }, bar, now);
  // The game left the list: the cover that now stands at its place, or the last one. With the focus on the bar nothing moves on the screen.
  const index = Math.min(nav.gameIndex, computer.games.length - 1);
  const moved = { ...nav, gameId: computer.games[index]!.gameId, gameIndex: index };
  return keepBar(nav.bar === null ? { ...moved, blockedUntil } : moved, bar, now);
}

/** A launch found the computer off or unpaired: the grid turns into the message, with the focus on its first button (AD-30). */
export function showState(nav: ComputerNav, computer: ShellComputer, now: number, outdated = false): ComputerNav {
  const body = bodyOf(computer, null, outdated);
  if (body === nav.body || body === 'grid') return nav;
  const blockedUntil = now + BLOCK_MS;
  return { ...nav, body, gameId: null, gameIndex: 0, button: BODY_BUTTONS[body][0] ?? null, bar: null, dialog: null, menu: null, blockedUntil };
}

/** The place after one step of an arrow. The arrows stop at the edges; Down from a full row to a shorter one goes to the last cover. */
function gridStep(index: number, count: number, kind: Action['kind']): number {
  const column = index % COLUMNS;
  switch (kind) {
    case 'left':
      return column > 0 ? index - 1 : index;
    case 'right':
      return column < COLUMNS - 1 && index + 1 < count ? index + 1 : index;
    case 'up':
      return index >= COLUMNS ? index - COLUMNS : index;
    case 'down':
      return Math.floor(index / COLUMNS) < Math.floor((count - 1) / COLUMNS) ? Math.min(index + COLUMNS, count - 1) : index;
    default:
      return index;
  }
}

/** A button of a message. The line of a client that did not close goes, so the line of the state shows again. */
function press(from: ComputerNav, button: ComputerButton): ComputerStep {
  const nav: ComputerNav = { ...from, closeFailed: null };
  if (button === 'openMoonlight') return { nav: { ...nav, opened: 'moonlight' }, intent: { type: 'openMoonlight' } };
  if (button === 'openDownload') return { nav: { ...nav, opened: 'link', failedAfter: null }, intent: { type: 'openLink' } };
  // "Try again" is the same question: Core reads the games again (AD-29).
  return { nav: { ...nav, failedAfter: null }, intent: { type: 'refreshHosts', hostId: nav.hostId } };
}

/** A game starts, or the window of the live session comes back. The line of an earlier failure goes. */
function launch(nav: ComputerNav, gameId: number | null, replaceRunning = false): ComputerStep {
  const intent: ComputerIntent = { type: 'launchGame', hostId: nav.hostId, gameId, ...(replaceRunning && { replaceRunning }) };
  return { nav: { ...nav, closeFailed: null, failedAfter: null }, intent };
}

/** OK on an option of the open dialog. Only "End the game" and "End it and start the new one" end a game (AD-30). */
function choose(nav: ComputerNav, dialog: GameDialog, option: GameDialogOption): ComputerStep {
  const closed: ComputerNav = { ...nav, dialog: null };
  if (dialog.kind === 'endGame') {
    if (option !== 'confirm') return { nav: closed };
    return { nav: { ...closed, closeFailed: null, failedAfter: null }, intent: { type: 'endGame', hostId: nav.hostId, gameId: dialog.gameId } };
  }
  if (option === 'back') return launch(closed, dialog.running.gameId);
  if (option === 'replace') return launch(closed, dialog.gameId, true);
  return { nav: closed };
}

/** An Action under the open dialog: Up and Down between its options, Back is "Cancel". */
function dialogStep(nav: ComputerNav, dialog: GameDialog, action: Action, now: number): ComputerStep {
  if (action.kind === 'ok') return action.phase !== 'press' || now < nav.blockedUntil ? { nav } : choose(nav, dialog, dialog.focus);
  if (action.kind === 'back') return action.phase === 'press' ? { nav: { ...nav, dialog: null } } : { nav };
  if (action.kind !== 'up' && action.kind !== 'down') return { nav };
  const options = DIALOG_OPTIONS[dialog.kind];
  const next = options[options.indexOf(dialog.focus) + (action.kind === 'up' ? -1 : 1)];
  return next === undefined ? { nav } : { nav: { ...nav, dialog: { ...dialog, focus: next } } };
}

/** OK on an item of the menu of a cover; the menu closes. */
function chooseCover(nav: ComputerNav, computer: ShellComputer, gameId: number, item: MenuItem): ComputerStep {
  const closed: ComputerNav = { ...nav, menu: null };
  const game = computer.games.find((candidate) => candidate.gameId === gameId);
  if (game === undefined || !coverMenu(game).includes(item)) return { nav: closed };
  if (item === 'start') return launch(closed, gameId);
  const change: SettingChange =
    item === 'pin' ? { kind: 'pinGame', hostId: nav.hostId, gameId } : { kind: 'unpinGame', appId: game.pinnedAppId! };
  return { nav: closed, intent: { type: 'changeSetting', change } };
}

/** An Action under the open menu of a cover: Up and Down between its items, Back closes it. */
function menuStep(nav: ComputerNav, computer: ShellComputer, menu: NonNullable<ComputerNav['menu']>, action: Action, now: number): ComputerStep {
  if (action.kind === 'ok') {
    return action.phase !== 'press' || now < nav.blockedUntil ? { nav } : chooseCover(nav, computer, menu.gameId, menu.item);
  }
  if (action.kind === 'back') return action.phase === 'press' ? { nav: { ...nav, menu: null } } : { nav };
  const game = computer.games.find((candidate) => candidate.gameId === menu.gameId);
  if (game === undefined || (action.kind !== 'up' && action.kind !== 'down')) return { nav };
  const items = coverMenu(game);
  const next = items[items.indexOf(menu.item) + (action.kind === 'up' ? -1 : 1)];
  return next === undefined ? { nav } : { nav: { ...nav, menu: { ...menu, item: next } } };
}

function pressBar(nav: ComputerNav, bar: SessionBar, button: BarButton): ComputerStep {
  switch (button) {
    case 'openMoonlight':
      return { nav: { ...nav, opened: 'moonlight' }, intent: { type: 'openMoonlight' } };
    case 'disconnect':
      return { nav: { ...nav, closeFailed: null }, intent: { type: 'disconnectGame', hostId: nav.hostId } };
    case 'endGame':
      // Only the dialog sends the end of the game.
      return { nav: bar.endGameId === null ? nav : { ...nav, dialog: { kind: 'endGame', gameId: bar.endGameId, focus: 'cancel' } } };
    default:
      return launch(nav, bar.gameId);
  }
}

/** An arrow with the focus on the bar: Left and Right between its buttons, Down to the grid or the message. */
function barStep(nav: ComputerNav, buttons: readonly BarButton[], kind: Action['kind']): ComputerNav {
  if (kind === 'down') return nav.body === 'grid' || nav.button !== null ? { ...nav, bar: null } : nav;
  if (kind !== 'left' && kind !== 'right') return nav;
  const next = buttons[buttons.indexOf(nav.bar!) + (kind === 'left' ? -1 : 1)];
  return next === undefined ? nav : { ...nav, bar: next };
}

/**
 * An Action on the open screen; Home and the Back without a dialog or menu are not here (`focus.ts`). OK on a cover starts the game, long OK
 * opens its menu. Up from the first row and from the buttons of a message goes to the session bar. Every Action of the user ends the wait for the start
 * focus.
 */
export function computerAction(
  nav: ComputerNav,
  computer: ShellComputer,
  action: Action,
  now: number,
  bar: SessionBar | null = null,
): ComputerStep {
  const current = nav.entry ? { ...nav, entry: false } : nav;
  if (current.dialog !== null) return dialogStep(current, current.dialog, action, now);
  if (current.menu !== null) return menuStep(current, computer, current.menu, action, now);
  if (action.kind === 'ok') {
    if (action.phase === 'long' && current.bar === null && current.body === 'grid' && current.gameId !== null && now >= current.blockedUntil) {
      return { nav: { ...current, menu: { gameId: current.gameId, item: 'start' } } };
    }
    if (action.phase !== 'press' || now < current.blockedUntil) return { nav: current };
    if (current.bar !== null) return bar === null ? { nav: current } : pressBar(current, bar, current.bar);
    if (current.body === 'grid') return current.gameId === null ? { nav: current } : launch(current, current.gameId);
    return current.button === null ? { nav: current } : press(current, current.button);
  }
  if (current.bar !== null) return { nav: barStep(current, bar?.buttons ?? [], action.kind) };
  const first = bar?.buttons[0];
  if (action.kind === 'up' && first !== undefined && (current.body !== 'grid' || current.gameIndex < COLUMNS)) {
    return { nav: { ...current, bar: first } };
  }
  if (current.body === 'grid') {
    const index = gridStep(current.gameIndex, computer.games.length, action.kind);
    return { nav: index === current.gameIndex ? current : { ...current, gameId: computer.games[index]!.gameId, gameIndex: index } };
  }
  if (action.kind !== 'left' && action.kind !== 'right') return { nav: current };
  const buttons = BODY_BUTTONS[current.body];
  const next = buttons[buttons.indexOf(current.button!) + (action.kind === 'left' ? -1 : 1)];
  return { nav: next === undefined ? current : { ...current, button: next } };
}

/** A click: the focus goes to the element and then OK. An element that the body and the bar do not have gets nothing. */
export function computerClick(
  nav: ComputerNav,
  computer: ShellComputer,
  target: ComputerTarget,
  now: number,
  bar: SessionBar | null = null,
): ComputerStep {
  const current = nav.entry ? { ...nav, entry: false } : nav;
  if (now < current.blockedUntil) return { nav: current };
  const { dialog, menu } = current;
  // Under an open menu only its items and the area beside it get a click.
  if (menu !== null || target.kind === 'menuItem' || target.kind === 'menuBackdrop') {
    if (menu === null) return { nav: current };
    if (target.kind === 'menuBackdrop') return { nav: { ...current, menu: null } };
    return target.kind === 'menuItem' ? chooseCover(current, computer, menu.gameId, target.item) : { nav: current };
  }
  // Under an open dialog only its options get a click; without it such a click is late.
  if (dialog !== null || target.kind === 'gameDialog') {
    if (dialog === null || target.kind !== 'gameDialog' || !DIALOG_OPTIONS[dialog.kind].includes(target.option)) return { nav: current };
    return choose(current, dialog, target.option);
  }
  if (target.kind === 'barButton') {
    return bar?.buttons.includes(target.button) ? pressBar({ ...current, bar: target.button }, bar, target.button) : { nav: current };
  }
  if (target.kind === 'game') {
    const found = computer.games.findIndex((game) => game.gameId === target.gameId);
    if (current.body !== 'grid' || found < 0) return { nav: current };
    return launch({ ...current, bar: null, gameId: target.gameId, gameIndex: found }, target.gameId);
  }
  return BODY_BUTTONS[current.body].includes(target.button)
    ? press({ ...current, bar: null, button: target.button }, target.button)
    : { nav: current };
}
