// The session bar of the screen of a computer (AD-30, `session-bar` of EXPERIENCE.md) with no DOM and no React. It comes only from the `moonlight`
// message: the first row that matches this computer.
import type { ShellMoonlight } from '../../contracts/generated/shell-moonlight';

export type BarButton = 'tryAgain' | 'openMoonlight' | 'backToGame' | 'backToPicture' | 'disconnect' | 'endGame';

export interface SessionBar {
  /** `ending` is the end of a game that runs now ("Closing…"). */
  kind: 'ending' | 'startFailed' | 'lost' | 'picture' | 'running';
  /** The name of the running game, or `null` when MediaStation does not know it. Only for `running`. */
  title: string | null;
  /** The name of the other game that the computer runs after a failed start (UX-47), or `null`. */
  otherGame: string | null;
  /** What "Try again" and "Back to the game" send: a game, or `null` for the return to the window of the live session. */
  gameId: number | null;
  /** The game that "End the game" ends, also with a live session; `null` without that button. */
  endGameId: number | null;
  /** In the order on the screen; the first takes the start focus. */
  buttons: readonly BarButton[];
}

/** The bar of the computer `hostId`, or `null` for the empty place. */
export function sessionBar(moonlight: ShellMoonlight | null, hostId: string): SessionBar | null {
  if (moonlight === null) return null;
  // The end of a game stands before the outcome: "End it and start the new one" can start from the bar of a failed start.
  if (moonlight.endingGame?.hostId === hostId) {
    return { kind: 'ending', title: null, otherGame: null, gameId: null, endGameId: null, buttons: [] };
  }
  const last = moonlight.lastOutcome?.hostId === hostId ? moonlight.lastOutcome : null;
  if (last?.outcome === 'startFailed') {
    const otherGame = last.otherGameTitle ?? null;
    return { kind: 'startFailed', title: null, otherGame, gameId: last.gameId, endGameId: null, buttons: ['tryAgain', 'openMoonlight'] };
  }
  if (last?.outcome === 'lost') return { kind: 'lost', title: null, otherGame: null, gameId: last.gameId, endGameId: null, buttons: ['backToGame'] };

  const session = moonlight.session?.hostId === hostId && moonlight.session.background ? moonlight.session : null;
  if (session?.gameEnded) {
    return { kind: 'picture', title: null, otherGame: null, gameId: null, endGameId: null, buttons: ['backToPicture', 'disconnect'] };
  }

  const running = moonlight.computers.find((computer) => computer.hostId === hostId)?.running ?? null;
  if (session !== null) {
    const title = session.title ?? null;
    return { kind: 'running', title, otherGame: null, gameId: null, endGameId: session.gameId, buttons: ['backToGame', 'disconnect', 'endGame'] };
  }
  if (running === null) return null;
  const title = running.title ?? null;
  return { kind: 'running', title, otherGame: null, gameId: running.gameId, endGameId: running.gameId, buttons: ['backToGame', 'endGame'] };
}
