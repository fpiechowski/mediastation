import type { CSSProperties } from 'react';
import type { ClockFormat } from '../../contracts/generated/shell-settings';
import type { ShellComputer, ShellGame, ShellMoonlight } from '../../contracts/generated/shell-moonlight';
import { BODY_BUTTONS, COLUMNS, type ComputerBody, type ComputerButton, type ComputerNav } from './computerNav';
import type { ClickTarget } from './focus';
import { useNow } from './Header';
import { formatClock } from './headerInfo';
import { gridOffset } from './layout';
import { openFailureOf } from './moonlightRows';
import { text, type Language } from './text';
import { useImage } from './useImage';

/** The line under the name (AD-29): with a grid the first row that matches, with a message "checking" or the state of the computer. */
export function computerLine(computer: ShellComputer, body: ComputerBody, language: Language): string {
  const down = computer.state === 'off' || computer.state === 'unpaired';
  if (body === 'grid' && computer.listState === 'reading' && !down) return text(language, 'computer.line.refreshing');
  if (computer.state === 'checking') return text(language, 'tile.line.checking');
  if (computer.state === 'off') return text(language, 'tile.chip.computerOff');
  if (computer.state === 'unpaired') return text(language, 'tile.chip.unpaired');
  if (body !== 'grid') return text(language, 'tile.line.computerOn');
  if (computer.listState === 'failed') return text(language, 'computer.failed.title');
  if (computer.listState === 'listDenied') return text(language, 'computer.line.denied');
  return text(language, 'computer.line.on', { count: String(computer.games.length) });
}

/** The heading and the text of each message; `failed` has no text. */
const MESSAGES = {
  off: ['computer.off.title', 'computer.off.body'],
  unpaired: ['tile.line.unpaired', 'computer.unpaired.body'],
  loading: ['computer.loading.title', 'computer.loading.body'],
  failed: ['computer.failed.title', null],
  denied: ['computer.denied.title', 'computer.denied.body'],
  empty: ['computer.empty.title', 'computer.empty.body'],
  outdated: ['computer.outdated.title', 'computer.outdated.body'],
} as const;

const BUTTON_LABELS = {
  checkAgain: 'computer.checkAgain',
  tryAgain: 'computer.tryAgain',
  openMoonlight: 'computer.openMoonlight',
  openDownload: 'moonlight.openDownload',
} as const satisfies Record<ComputerButton, string>;

/** A cover with the name of the game under it; with no image, the title on a gradient (DESIGN.md → cover-tile). */
function Cover({ game, focused, onClick }: { game: ShellGame; focused: boolean; onClick: () => void }) {
  const [url, fail] = useImage(game.cover);
  return (
    <li className={focused ? 'cover cover--focused' : 'cover'} onClick={onClick}>
      <div className="cover__art">
        {url !== null ? <img className="cover__image" src={url} alt="" onError={fail} /> : <span className="cover__title">{game.title}</span>}
      </div>
      <div className="cover__name">{game.title}</div>
    </li>
  );
}

/**
 * The screen of a computer (AD-29): its name and the clock, the line of its state, and the grid of covers or a message with buttons. The place of
 * the session bar stays empty (ticket 3.6). With `shellOsk` nothing has the focus. A left click goes to `onClick`.
 */
export function ComputerScreen({
  language,
  clock,
  now,
  computer,
  nav,
  shellOsk,
  moonlight = null,
  onClick,
}: {
  language: Language;
  /** The hour format of Windows from the `settings` message. */
  clock?: ClockFormat;
  now?: Date;
  computer: ShellComputer;
  nav: ComputerNav;
  shellOsk: boolean;
  /** The `moonlight` message, for the failure of the last "Open Moonlight". */
  moonlight?: ShellMoonlight | null;
  onClick?: (target: ClickTarget) => void;
}) {
  const live = useNow();
  const offset = gridOffset(Math.floor(nav.gameIndex / COLUMNS));
  const message = nav.body === 'grid' ? null : MESSAGES[nav.body];
  // Why the Moonlight window did not open takes the place of the state of the computer.
  const failure = openFailureOf(moonlight, nav.failedAfter);
  return (
    <main className="screen computer" aria-label={computer.name}>
      <header className="computer__bar">
        <h1 className="computer__name">{computer.name}</h1>
        <time className="clock">{formatClock(now ?? live, clock)}</time>
      </header>
      <p className="page-status" role={failure ? 'status' : undefined}>
        {failure ? text(language, failure === 'moonlightMissing' ? 'moonlight.missing' : 'computer.openMoonlightFailed') : computerLine(computer, nav.body, language)}
      </p>
      {message === null ? (
        <div className="cover-grid">
          <ul className="cover-grid__list" style={{ '--grid-offset': `${offset}px` } as CSSProperties}>
            {computer.games.map((game) => (
              <Cover
                key={game.gameId}
                game={game}
                focused={!shellOsk && game.gameId === nav.gameId}
                onClick={() => onClick?.({ kind: 'game', gameId: game.gameId })}
              />
            ))}
          </ul>
        </div>
      ) : (
        <div className="computer__message">
          <h2 className="computer__heading">{text(language, message[0])}</h2>
          {message[1] !== null && <p className="computer__text">{text(language, message[1])}</p>}
          {BODY_BUTTONS[nav.body].length > 0 && (
            <ul className="computer__buttons">
              {BODY_BUTTONS[nav.body].map((button) => (
                <li
                  key={button}
                  className={!shellOsk && button === nav.button ? 'computer__button computer__button--focused' : 'computer__button'}
                  onClick={() => onClick?.({ kind: 'computerButton', button })}
                >
                  {text(language, BUTTON_LABELS[button])}
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
    </main>
  );
}
