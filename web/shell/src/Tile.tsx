import type { AppSnapshot } from '../../contracts/generated/shell-snapshot';
import type { Language } from './text';
import { tileStatus } from './tileView';
import { useImage } from './useImage';

interface TileProps {
  app: AppSnapshot;
  focused: boolean;
  language: Language;
  /** What did not close after a request of this tile; it takes the place of the line. */
  error?: string;
  onClick?: () => void;
}

/**
 * Kafelek aplikacji (DESIGN.md → Tile): 544×306 z ikoną albo samym tytułem jako znakiem, chip stanu w lewym dolnym rogu,
 * pod spodem nazwa i linia stanu. Brak ikony (`icon: null`) i błąd ładowania `<img>` dają ten sam fallback.
 * A computer of Moonlight (`host-tile`) has the icon of a computer over its name; a computer that is off is dim (`host-tile-off`).
 * A pinned game with a cover (`pinned-tile`) has the cover on the left and its title on the right.
 */
export function Tile({ app, focused, language, error, onClick }: TileProps) {
  const [icon, onIconError] = useImage(app.icon);
  const { chip, line } = tileStatus(app, language);
  const computer = app.computer;
  const pinned = app.pinnedGame !== null && icon !== null;
  const state = computer === null ? (pinned ? ' tile--pinned' : '') : computer.state === 'off' ? ' tile--computer tile--off' : ' tile--computer';

  return (
    <li className={(focused ? 'tile tile--focused' : 'tile') + state} onClick={onClick}>
      <div className="tile__card">
        {computer !== null ? (
          <>
            <span className="material-symbols tile__computer" aria-hidden="true">
              computer
            </span>
            <span className="tile__host">{app.title}</span>
          </>
        ) : pinned ? (
          <>
            <img className="tile__cover" src={icon} alt="" onError={onIconError} />
            <span className="tile__pinned-title">{app.title}</span>
          </>
        ) : icon !== null ? (
          // The icon of a program is a small picture of Windows: it is not stretched over the card.
          <img className={app.icon?.host === 'images' ? 'tile__icon tile__icon--program' : 'tile__icon'} src={icon} alt="" onError={onIconError} />
        ) : (
          <span className="tile__mark">{app.title}</span>
        )}
        {chip && (
          <span className="chip">
            <span className="material-symbols" aria-hidden="true">
              {chip.icon}
            </span>
            {chip.label}
          </span>
        )}
      </div>
      <div className="tile__meta">
        <span className="tile__name">{app.title}</span>
        {error !== undefined ? (
          <span className="tile__line" role="status">
            {error}
          </span>
        ) : (
          <span className="tile__line">
            {line?.dot && <span className="state-dot" aria-hidden="true" />}
            {line?.titled ? (
              <span className="tile__titled">
                <span className="tile__titled-edge">{line.titled.lead}</span>
                <span className="tile__title">{line.titled.title}</span>
                <span className="tile__titled-edge">{line.titled.tail}</span>
              </span>
            ) : (
              line?.text
            )}
          </span>
        )}
      </div>
    </li>
  );
}
