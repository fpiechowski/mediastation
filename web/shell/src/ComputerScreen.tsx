import type { CSSProperties } from 'react';
import type { ClockFormat } from '../../contracts/generated/shell-settings';
import type { ShellComputer, ShellGame, ShellMoonlight } from '../../contracts/generated/shell-moonlight';
import {
  BODY_BUTTONS,
  COLUMNS,
  coverMenu,
  DIALOG_OPTIONS,
  type ComputerBody,
  type ComputerButton,
  type ComputerNav,
  type GameDialog,
  type GameDialogOption,
} from './computerNav';
import { AppMenu, menuEntries } from './AppMenu';
import { Dialog } from './Dialog';
import type { ClickTarget } from './focus';
import { useNow } from './Header';
import { formatClock } from './headerInfo';
import { gridOffset } from './layout';
import { openFailureOf } from './moonlightRows';
import { SessionBar } from './SessionBar';
import { sessionBar } from './sessionBarRules';
import type { StringParams } from '../../contracts/generated/strings';
import { text, type Language, type StringKey } from './text';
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
export const MESSAGES = {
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

/** The label of each option of each dialog: texts with no places. */
const DIALOG_LABELS: Record<GameDialog['kind'], Partial<Record<GameDialogOption, Exclude<StringKey, keyof StringParams>>>> = {
  endGame: { cancel: 'dialog.endGame.cancel', confirm: 'dialog.endGame.confirm' },
  otherGame: { back: 'dialog.otherGame.back', replace: 'dialog.otherGame.replace', cancel: 'dialog.otherGame.cancel' },
};

/** The question before the end of a game (AD-30). The title of the other game is the sentence of the bar, or "In game" without a name. */
export function GameQuestion({
  language,
  dialog,
  focused,
  onClick,
}: {
  language: Language;
  dialog: GameDialog;
  focused: GameDialogOption | null;
  onClick: (option: GameDialogOption) => void;
}) {
  const options = DIALOG_OPTIONS[dialog.kind].map((id) => ({ id, label: text(language, DIALOG_LABELS[dialog.kind][id]!) }));
  const title =
    dialog.kind === 'endGame'
      ? text(language, 'dialog.endGame.title')
      : dialog.running.title === null
        ? text(language, 'tile.chip.gameRunning')
        : text(language, 'computer.bar.otherGame', { game: dialog.running.title });
  const body = dialog.kind === 'endGame' ? text(language, 'dialog.endGame.body') : undefined;
  return <Dialog title={title} body={body} options={options} focused={focused} onClick={onClick} />;
}

/** A cover with the name of the game under it; with no image, the title on a gradient (DESIGN.md → cover-tile). `starting` is its chip. */
function Cover({ game, focused, starting, onClick }: { game: ShellGame; focused: boolean; starting: string | null; onClick: () => void }) {
  const [url, fail] = useImage(game.cover);
  return (
    <li className={focused ? 'cover cover--focused' : 'cover'} onClick={onClick}>
      <div className="cover__art">
        {url !== null ? <img className="cover__image" src={url} alt="" onError={fail} /> : <span className="cover__title">{game.title}</span>}
        {starting !== null && (
          <span className="chip cover__chip">
            <span className="material-symbols" aria-hidden="true">
              progress_activity
            </span>
            {starting}
          </span>
        )}
      </div>
      <div className="cover__name">{game.title}</div>
    </li>
  );
}

/**
 * The screen of a computer (AD-29): its name and the clock, the line of its state, the session bar (AD-30), and the grid of covers or a message
 * with buttons. With `shellOsk` nothing has the focus. A left click goes to `onClick`.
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
  /** The `moonlight` message, for the session bar, the game that starts and the failure of the last "Open Moonlight". */
  moonlight?: ShellMoonlight | null;
  onClick?: (target: ClickTarget) => void;
}) {
  const live = useNow();
  // With the focus on the bar the bar is in view; below the first row the bar scrolls away with the grid.
  const offset = nav.bar !== null ? 0 : gridOffset(Math.floor(nav.gameIndex / COLUMNS));
  const bar = sessionBar(moonlight, computer.hostId);
  const starting = moonlight?.startingGame?.hostId === computer.hostId ? moonlight.startingGame.gameId : null;
  // Under a dialog or a menu only its option has the focus.
  const noFocus = shellOsk || nav.dialog !== null || nav.menu !== null;
  const menuGame = nav.menu === null ? undefined : computer.games.find((game) => game.gameId === nav.menu?.gameId);
  const bodyFocus = !noFocus && nav.bar === null;
  const message = nav.body === 'grid' ? null : MESSAGES[nav.body];
  // Why the Moonlight window did not open takes the place of the state of the computer.
  const failure = openFailureOf(moonlight, nav.failedAfter);
  return (
    <main className="screen computer" aria-label={computer.name} style={{ '--grid-offset': `${offset}px` } as CSSProperties}>
      <header className="computer__bar">
        <h1 className="computer__name">{computer.name}</h1>
        <time className="clock">{formatClock(now ?? live, clock)}</time>
      </header>
      <p className="page-status" role={failure || nav.closeFailed ? 'status' : undefined}>
        {failure
          ? text(language, failure === 'moonlightMissing' ? 'moonlight.missing' : 'computer.openMoonlightFailed')
          : nav.closeFailed
            ? nav.closeFailed.kind === 'game'
              ? text(language, 'computer.endFailed', { name: computer.name })
              : text(language, 'settings.closeFailed', { name: nav.closeFailed.title ?? 'Moonlight' })
            : computerLine(computer, nav.body, language)}
      </p>
      <SessionBar
        language={language}
        bar={bar}
        hint={nav.body === 'grid' ? text(language, 'computer.hint.pin') : null}
        focused={noFocus ? null : nav.bar}
        onClick={(button) => onClick?.({ kind: 'barButton', button })}
      />
      {message === null ? (
        <div className="cover-grid">
          <ul className="cover-grid__list">
            {computer.games.map((game) => (
              <Cover
                key={game.gameId}
                game={game}
                focused={bodyFocus && game.gameId === nav.gameId}
                starting={game.gameId === starting ? text(language, 'computer.starting') : null}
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
                  className={bodyFocus && button === nav.button ? 'computer__button computer__button--focused' : 'computer__button'}
                  onClick={() => onClick?.({ kind: 'computerButton', button })}
                >
                  {text(language, BUTTON_LABELS[button])}
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
      {nav.menu !== null && menuGame !== undefined && (
        <AppMenu
          title={menuGame.title}
          entries={menuEntries(coverMenu(menuGame), language)}
          focused={shellOsk ? null : nav.menu.item}
          className="appmenu--cover"
          style={
            {
              '--cover-column': nav.gameIndex % COLUMNS,
              '--cover-row': Math.floor(nav.gameIndex / COLUMNS),
            } as CSSProperties
          }
          onItemClick={(item) => onClick?.({ kind: 'menuItem', item })}
          onBackdropClick={() => onClick?.({ kind: 'menuBackdrop' })}
        />
      )}
      {nav.dialog !== null && (
        <GameQuestion
          language={language}
          dialog={nav.dialog}
          focused={shellOsk ? null : nav.dialog.focus}
          onClick={(option) => onClick?.({ kind: 'gameDialog', option })}
        />
      )}
    </main>
  );
}
