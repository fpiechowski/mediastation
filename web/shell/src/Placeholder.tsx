import type { CSSProperties } from 'react';
import type { ClockFormat } from '../../contracts/generated/shell-settings';
import type { ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import { AppMenu } from './AppMenu';
import { CATEGORIES, tabsWithBackground, tilesOf, type ClickTarget, type FocusState } from './focus';
import { Header } from './Header';
import { rowOffset } from './layout';
import { DEFAULT_LANGUAGE, text, type Language } from './text';
import { Tile } from './Tile';
import { NO_UPDATE, type UpdateSnapshot } from './updateButton';

type AppTile = ShellSnapshot['apps'][number];

interface PlaceholderProps {
  /** The name of the greeting (snapshot `userName`); empty means no name. */
  userName: string;
  apps: readonly AppTile[];
  /** The list of the computers of Moonlight cannot be read and none is known (snapshot `computersUnreadable`): a sentence under the Game tiles. */
  computersUnreadable?: boolean;
  focus: FocusState;
  /** Klawiatura ekranowa stoi nad ekranem głównym: Shell nie rysuje żadnego fokusu, ma go tylko klawiatura (jeden fokus). */
  shellOsk: boolean;
  /** The update offer of the snapshot (11.14): the button in the header only when `available`. */
  update?: UpdateSnapshot;
  language?: Language;
  /** The hour format of Windows from the `settings` message. */
  clock?: ClockFormat;
  /** A left click on an element; without it the screen only draws. */
  onClick?: (target: ClickTarget) => void;
}

/**
 * Rząd zakładek i kafelki aktywnej zakładki; jeden widoczny fokus (zakładka, kafelek albo przycisk w nagłówku), bez handlerów klawiatury; a left
 * click goes to `onClick` (AD-26).
 * Przy `shellOsk` żaden element nie ma fokusu, ale `focus` zostaje, więc rząd stoi, gdzie stał (`--row-offset`).
 */
export function Placeholder({ userName, apps, computersUnreadable = false, focus, shellOsk, update = NO_UPDATE, language = DEFAULT_LANGUAGE, clock, onClick }: PlaceholderProps) {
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
      <Header
        userName={userName}
        update={update}
        focused={!shellOsk && focus.zone === 'update'}
        settingsFocused={!shellOsk && focus.zone === 'settings'}
        language={language}
        clock={clock}
        onClick={onClick}
      />
      <ul className="tabs">
        {CATEGORIES.map((category) => {
          const active = category === focus.activeTab;
          const pill = active && focus.zone === 'tabs' && !shellOsk;
          return (
            <li
              key={category}
              className={pill ? 'tab tab--active tab--focused' : active ? 'tab tab--active' : 'tab'}
              onClick={() => onClick?.({ kind: 'tab', category })}
            >
              {text(language, `tab.${category}`)}
              {running.has(category) && <span className="tab-running-dot" aria-hidden="true" />}
            </li>
          );
        })}
      </ul>
      {tiles.length === 0 ? (
        <p className="empty-state">{text(language, `home.empty.${focus.activeTab}`)}</p>
      ) : (
        <ul className="tiles">
          {tiles.map((app) => (
            <Tile
              key={app.appId}
              app={app}
              language={language}
              focused={!shellOsk && focus.zone === 'tiles' && focus.menu === null && app.appId === focus.focusedAppId}
              onClick={() => onClick?.({ kind: 'tile', appId: app.appId })}
            />
          ))}
        </ul>
      )}
      {computersUnreadable && focus.activeTab === 'game' && <p className="tiles-note">{text(language, 'home.computersUnreadable')}</p>}
      {focus.menu !== null && (
        <AppMenu
          title={apps.find((app) => app.appId === focus.menu?.appId)?.title ?? ''}
          index={Math.max(0, tiles.findIndex((app) => app.appId === focus.menu?.appId))}
          item={shellOsk ? -1 : focus.menu.item}
          onItemClick={(item) => onClick?.({ kind: 'menuItem', item })}
          onBackdropClick={() => onClick?.({ kind: 'menuBackdrop' })}
        />
      )}
    </main>
  );
}
