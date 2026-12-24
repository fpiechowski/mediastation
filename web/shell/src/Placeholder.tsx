import type { CSSProperties } from 'react';
import type { ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import { AppMenu } from './AppMenu';
import { CATEGORIES, tabsWithBackground, tilesOf, type FocusState } from './focus';
import { Header } from './Header';
import { rowOffset } from './layout';
import { Tile } from './Tile';
import { NO_UPDATE, type UpdateSnapshot } from './updateButton';

type AppTile = ShellSnapshot['apps'][number];

/** Etykiety zakładek (kolejność z `CATEGORIES`). */
const TAB_LABELS: Record<AppTile['category'], string> = { video: 'Video', audio: 'Audio', game: 'Game' };

interface PlaceholderProps {
  /** The name of the greeting (snapshot `userName`); empty means no name. */
  userName: string;
  apps: readonly AppTile[];
  focus: FocusState;
  /** Klawiatura ekranowa stoi nad ekranem głównym: Shell nie rysuje żadnego fokusu, ma go tylko klawiatura (jeden fokus). */
  shellOsk: boolean;
  /** The update offer of the snapshot (11.14): the button in the header only when `available`. */
  update?: UpdateSnapshot;
}

/**
 * Rząd zakładek i kafelki aktywnej zakładki; jeden widoczny fokus (zakładka, kafelek albo przycisk aktualizacji), bez handlerów myszy i klawiatury.
 * Przy `shellOsk` żaden element nie ma fokusu, ale `focus` zostaje, więc rząd stoi, gdzie stał (`--row-offset`).
 */
export function Placeholder({ userName, apps, focus, shellOsk, update = NO_UPDATE }: PlaceholderProps) {
  const tiles = tilesOf(apps, focus.activeTab);
  const running = tabsWithBackground(apps);
  // Kafelek w fokusie (także pod otwartym menu) po skali musi mieścić się w title-safe; w strefie zakładek rząd stoi w spoczynku.
  const anchorId = focus.menu?.appId ?? (focus.zone === 'tiles' ? focus.focusedAppId : null);
  const anchorIndex = tiles.findIndex((app) => app.appId === anchorId);
  const offset = anchorIndex < 0 ? 0 : rowOffset(anchorIndex, tiles.length);
  return (
    <main
      className="screen placeholder"
      aria-label="MediaStation"
      style={{ '--row-offset': `${offset}px` } as CSSProperties}
    >
      <Header userName={userName} update={update} focused={!shellOsk && focus.zone === 'update'} />
      <ul className="tabs">
        {CATEGORIES.map((category) => {
          const active = category === focus.activeTab;
          const pill = active && focus.zone === 'tabs' && !shellOsk;
          return (
            <li
              key={category}
              className={pill ? 'tab tab--active tab--focused' : active ? 'tab tab--active' : 'tab'}
            >
              {TAB_LABELS[category]}
              {running.has(category) && <span className="tab-running-dot" aria-hidden="true" />}
            </li>
          );
        })}
      </ul>
      {tiles.length === 0 ? (
        <p className="empty-state">Tu jeszcze cisza. Muzyka dojdzie wkrótce.</p>
      ) : (
        <ul className="tiles">
          {tiles.map((app) => (
            <Tile key={app.appId} app={app} focused={!shellOsk && focus.zone === 'tiles' && focus.menu === null && app.appId === focus.focusedAppId} />
          ))}
        </ul>
      )}
      {focus.menu !== null && (
        <AppMenu
          title={apps.find((app) => app.appId === focus.menu?.appId)?.title ?? ''}
          index={Math.max(0, tiles.findIndex((app) => app.appId === focus.menu?.appId))}
          item={shellOsk ? -1 : focus.menu.item}
        />
      )}
    </main>
  );
}
