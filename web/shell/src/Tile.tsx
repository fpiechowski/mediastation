import type { AppSnapshot } from '../../contracts/generated/shell-snapshot';
import type { Language } from './text';
import { tileStatus } from './tileView';
import { useImage } from './useImage';

interface TileProps {
  app: AppSnapshot;
  focused: boolean;
  language: Language;
  onClick?: () => void;
}

/**
 * Kafelek aplikacji (DESIGN.md → Tile): 544×306 z ikoną albo samym tytułem jako znakiem, chip stanu w lewym dolnym rogu,
 * pod spodem nazwa i linia stanu. Brak ikony (`icon: null`) i błąd ładowania `<img>` dają ten sam fallback.
 */
export function Tile({ app, focused, language, onClick }: TileProps) {
  const [icon, onIconError] = useImage(app.icon);
  const { chip, line } = tileStatus(app, language);

  return (
    <li className={focused ? 'tile tile--focused' : 'tile'} onClick={onClick}>
      <div className="tile__card">
        {icon !== null ? (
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
      </div>
    </li>
  );
}
