// The session bar of the screen of a computer (AD-30, `session-bar` of EXPERIENCE.md) with no DOM and no React. It comes only from the `moonlight`
// message: the first row that matches this computer.
import type { ShellMoonlight } from '../../contracts/generated/shell-moonlight';

export type BarButton = 'tryAgain' | 'openMoonlight' | 'backToGame' | 'backToPicture';

export interface SessionBar {
  kind: 'startFailed' | 'lost' | 'picture' | 'running';
  /** The name of the running game, or `null` when MediaStation does not know it. Only for `running`. */
  title: string | null;
  /** The name of the other game that the computer runs after a failed start (UX-47), or `null`. */
  otherGame: string | null;
  /** What "Try again" and "Back to the game" send: a game, or `null` for the return to the window of the live session. */
  gameId: number | null;
  /** In the order on the screen; the first takes the start focus. */
  buttons: readonly BarButton[];
}

/** The bar of the computer `hostId`, or `null` for the empty place. */
export function sessionBar(moonlight: ShellMoonlight | null, hostId: string): SessionBar | null {
  if (moonlight === null) return null;
  const last = moonlight.lastOutcome?.hostId === hostId ? moonlight.lastOutcome : null;
  if (last?.outcome === 'startFailed') {
    return { kind: 'startFailed', title: null, otherGame: last.otherGameTitle ?? null, gameId: last.gameId, buttons: ['tryAgain', 'openMoonlight'] };
  }
  if (last?.outcome === 'lost') return { kind: 'lost', title: null, otherGame: null, gameId: last.gameId, buttons: ['backToGame'] };

  const session = moonlight.session?.hostId === hostId && moonlight.session.background ? moonlight.session : null;
  if (session?.gameEnded) return { kind: 'picture', title: null, otherGame: null, gameId: null, buttons: ['backToPicture'] };

  const running = moonlight.computers.find((computer) => computer.hostId === hostId)?.running ?? null;
  if (session !== null) return { kind: 'running', title: session.title ?? null, otherGame: null, gameId: null, buttons: ['backToGame'] };
  if (running === null) return null;
  return { kind: 'running', title: running.title ?? null, otherGame: null, gameId: running.gameId, buttons: ['backToGame'] };
}
