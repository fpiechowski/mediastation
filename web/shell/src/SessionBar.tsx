import type { BarButton, SessionBar as Bar } from './sessionBarRules';
import { text, type Language } from './text';

const ICONS: Record<Bar['kind'], string> = {
  ending: 'sports_esports',
  startFailed: 'error',
  lost: 'error',
  picture: 'computer',
  running: 'sports_esports',
};

const BUTTON_LABELS = {
  tryAgain: 'computer.tryAgain',
  openMoonlight: 'computer.openMoonlight',
  backToGame: 'computer.bar.backToGame',
  backToPicture: 'computer.bar.backToPicture',
  disconnect: 'computer.bar.disconnect',
  endGame: 'computer.bar.endGame',
} as const satisfies Record<BarButton, string>;

/** A sentence with the name of a game in it: a long name ends with an ellipsis and the words around it stay whole. */
function Named({ className, language, sentence, game }: { className: string; language: Language; sentence: 'tile.line.running' | 'computer.bar.otherGame'; game: string }) {
  const [lead = '', tail = ''] = text(language, sentence, { game: '\0' }).split('\0');
  return (
    <span className={className}>
      <span className="session-bar__edge">{lead}</span>
      <span className="session-bar__name">{game}</span>
      <span className="session-bar__edge">{tail}</span>
    </span>
  );
}

function Message({ language, bar }: { language: Language; bar: Bar }) {
  switch (bar.kind) {
    case 'ending':
      return <span className="session-bar__line">{text(language, 'computer.bar.ending')}</span>;
    case 'running':
      return bar.title === null ? (
        <span className="session-bar__line">{text(language, 'tile.chip.gameRunning')}</span>
      ) : (
        <Named className="session-bar__line" language={language} sentence="tile.line.running" game={bar.title} />
      );
    case 'picture':
      return <span className="session-bar__line">{text(language, 'computer.bar.picture')}</span>;
    case 'lost':
      return <span className="session-bar__line">{text(language, 'computer.bar.lost')}</span>;
    case 'startFailed':
      return (
        <>
          <span className="session-bar__line">{text(language, 'computer.bar.startFailed')}</span>
          {bar.otherGame !== null && <Named className="session-bar__other" language={language} sentence="computer.bar.otherGame" game={bar.otherGame} />}
        </>
      );
  }
}

/**
 * The place of the session bar above the grid (`session-bar` of DESIGN.md): without a bar it holds the hint about pinning or stays empty, so the
 * grid never moves. It scrolls away with the grid.
 */
export function SessionBar({
  language,
  bar,
  focused,
  hint = null,
  onClick,
}: {
  language: Language;
  bar: Bar | null;
  focused: BarButton | null;
  hint?: string | null;
  onClick: (button: BarButton) => void;
}) {
  return (
    <div className="session-slot">
      {bar === null && hint !== null && <p className="session-hint">{hint}</p>}
      {bar !== null && (
        <div className="session-bar">
          <span className="material-symbols session-bar__icon" aria-hidden="true">
            {ICONS[bar.kind]}
          </span>
          <div className="session-bar__text" role="status">
            <Message language={language} bar={bar} />
          </div>
          {bar.buttons.length > 0 && (
            <ul className="session-bar__buttons">
              {bar.buttons.map((button, index) => (
                <li
                  key={button}
                  className={
                    'computer__button' + (button === focused ? ' computer__button--focused' : index > 0 ? ' computer__button--ghost' : '')
                  }
                  onClick={() => onClick(button)}
                >
                  {text(language, BUTTON_LABELS[button])}
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
    </div>
  );
}
