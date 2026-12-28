// The computer screen (AD-29) with no DOM and no React: what it shows, where the focus stands and when OK waits. The games and the state come only
// from the `moonlight` message, and the one clock of the 500 ms rule is a parameter.
import type { Action } from '../../contracts/generated/action';
import type { ShellComputer } from '../../contracts/generated/shell-moonlight';
import type { OpenedWindow } from './moonlightRows';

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
  /** The failure that was there at the OK on "Open Moonlight"; a newer one shows its line. `null` without such an OK. */
  failedAfter: number | null;
}

export type ComputerIntent = { type: 'refreshHosts'; hostId: string } | { type: 'openMoonlight' } | { type: 'openLink' };

export interface ComputerStep {
  nav: ComputerNav;
  intent?: ComputerIntent;
}

/** An element of the screen that a click can hit. */
export type ComputerTarget = { kind: 'game'; gameId: number } | { kind: 'computerButton'; button: ComputerButton };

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

/** A new screen of `computer`: the focus on the last chosen game, else on the first cover or button. */
export function openComputer(computer: ShellComputer, lastGame: number | undefined, outdated = false): ComputerNav {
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
  };
  return body === 'grid' ? atGame(nav, computer, lastGame ?? null) : nav;
}

/** A new `moonlight` message. A move of the focus here is not the move of the user: OK and click wait 500 ms (AD-29). */
export function updateComputer(nav: ComputerNav, computer: ShellComputer, now: number, outdated = false): ComputerNav {
  const body = bodyOf(computer, nav.body, outdated);
  const blockedUntil = now + BLOCK_MS;
  if (body !== nav.body) {
    const next: ComputerNav = { ...nav, body, gameId: null, gameIndex: 0, button: BODY_BUTTONS[body][0] ?? null, blockedUntil };
    return body === 'grid' ? atGame(next, computer, null) : next;
  }
  if (body !== 'grid') return nav;
  const found = computer.games.findIndex((game) => game.gameId === nav.gameId);
  if (found >= 0) return found === nav.gameIndex ? nav : { ...nav, gameIndex: found };
  // The game left the list: the cover that now stands at its place, or the last one.
  const index = Math.min(nav.gameIndex, computer.games.length - 1);
  return { ...nav, gameId: computer.games[index]!.gameId, gameIndex: index, blockedUntil };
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

function press(nav: ComputerNav, button: ComputerButton): ComputerStep {
  if (button === 'openMoonlight') return { nav: { ...nav, opened: 'moonlight' }, intent: { type: 'openMoonlight' } };
  if (button === 'openDownload') return { nav: { ...nav, opened: 'link', failedAfter: null }, intent: { type: 'openLink' } };
  // "Try again" is the same question: Core reads the games again (AD-29).
  return { nav: { ...nav, failedAfter: null }, intent: { type: 'refreshHosts', hostId: nav.hostId } };
}

/** An Action on the open screen; Back and Home are not here (`focus.ts`). OK and long OK on a cover do nothing (ticket 3.6 starts a game). */
export function computerAction(nav: ComputerNav, computer: ShellComputer, action: Action, now: number): ComputerStep {
  if (action.kind === 'ok') {
    if (action.phase !== 'press' || nav.button === null || now < nav.blockedUntil) return { nav };
    return press(nav, nav.button);
  }
  if (nav.body === 'grid') {
    const index = gridStep(nav.gameIndex, computer.games.length, action.kind);
    return { nav: index === nav.gameIndex ? nav : { ...nav, gameId: computer.games[index]!.gameId, gameIndex: index } };
  }
  if (action.kind !== 'left' && action.kind !== 'right') return { nav };
  const buttons = BODY_BUTTONS[nav.body];
  const next = buttons[buttons.indexOf(nav.button!) + (action.kind === 'left' ? -1 : 1)];
  return { nav: next === undefined ? nav : { ...nav, button: next } };
}

/** A click: the focus goes to the element and then OK. An element that the body does not have gets nothing. */
export function computerClick(nav: ComputerNav, computer: ShellComputer, target: ComputerTarget, now: number): ComputerStep {
  if (now < nav.blockedUntil) return { nav };
  if (target.kind === 'game') {
    const found = computer.games.findIndex((game) => game.gameId === target.gameId);
    return { nav: nav.body === 'grid' && found >= 0 ? { ...nav, gameId: target.gameId, gameIndex: found } : nav };
  }
  return BODY_BUTTONS[nav.body].includes(target.button) ? press({ ...nav, button: target.button }, target.button) : { nav };
}
