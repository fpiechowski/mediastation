import { useEffect, useState } from 'react';
import { formatClock, greeting, initial, msToNextMinute } from './headerInfo';
import { NO_UPDATE, updateButtonView, type UpdateSnapshot } from './updateButton';

/** Logo placeholder (DESIGN.md → components.logo): zaokrąglony ekran + play w currentColor, wordmark obok. */
export function Brand() {
  return (
    <div className="brand">
      <svg viewBox="0 0 48 48" aria-hidden="true">
        <rect x="2" y="8" width="44" height="32" rx="9" fill="none" stroke="currentColor" strokeWidth="3.2" />
        <path d="M20 17.5v13l11-6.5z" fill="currentColor" />
      </svg>
      <b>MediaStation</b>
    </div>
  );
}

/** Bieżący czas odświeżany równo ze zmianą minuty; timer sprzątany przy odmontowaniu. */
function useNow(): Date {
  const [now, setNow] = useState(() => new Date());
  useEffect(() => {
    let timer: ReturnType<typeof setTimeout>;
    const tick = () => {
      const current = new Date();
      setNow(current);
      timer = setTimeout(tick, msToNextMinute(current));
    };
    timer = setTimeout(tick, msToNextMinute(new Date()));
    return () => clearTimeout(timer);
  }, []);
  return now;
}

/**
 * Nagłówek Home (DESIGN.md → Layout & Spacing, avatar, clock, greeting): logo, separator, avatar + powitanie, przycisk
 * aktualizacji i zegar na gutterze.
 * The update button (ticket 11.14) is in the slot only when `update.available`. It is a `<span>`, not a `<button>`: the focus is a state
 * of the reducer (`focused` = the zone `update`), and the DOM focus never lands on it. The rest of the header is decoration with no focus.
 * `userName` comes from the snapshot (AD-24); empty means no name and no avatar. `now` pozwala testom podać stały czas.
 */
export function Header({ userName, now, update = NO_UPDATE, focused = false }: { userName: string; now?: Date; update?: UpdateSnapshot; focused?: boolean }) {
  const live = useNow();
  const time = now ?? live;
  const view = updateButtonView(update);
  return (
    <header className="header">
      <Brand />
      <span className="header__separator" aria-hidden="true" />
      <div className="header__welcome">
        {userName !== '' && (
          <span className="avatar" aria-hidden="true">
            {initial(userName)}
          </span>
        )}
        <span className="greeting">{greeting(time, userName)}</span>
      </div>
      <div className="header__right">
        <span className="header__update-slot">
          {view !== null && (
            <span className={`update-button update-button--${view.phase}${focused ? ' update-button--focused' : ''}`}>
              <span className="material-symbols" aria-hidden="true">
                {view.icon}
              </span>
              <span className="update-button__label">{view.label}</span>
            </span>
          )}
        </span>
        <time className="clock">{formatClock(time)}</time>
      </div>
      {view !== null && <p className="update-status">{view.status}</p>}
    </header>
  );
}
