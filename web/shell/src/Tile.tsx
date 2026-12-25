import { useState } from 'react';
import type { AppSnapshot } from '../../contracts/generated/shell-snapshot';
import type { Language } from './text';
import { iconUrl, tileStatus } from './tileView';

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
  // Ikona, która nie załadowała się; inna ikona w kolejnym snapshocie dostaje nową szansę.
  const [failedIcon, setFailedIcon] = useState<string | null>(null);
  const { chip, line } = tileStatus(app, language);
  const showIcon = app.icon !== null && app.icon !== failedIcon;

  return (
    <li className={focused ? 'tile tile--focused' : 'tile'} onClick={onClick}>
      <div className="tile__card">
        {showIcon && app.icon !== null ? (
          <img className="tile__icon" src={iconUrl(app.icon)} alt="" onError={() => setFailedIcon(app.icon)} />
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
