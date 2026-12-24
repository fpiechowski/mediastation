// The settings screens (AD-26): the section list with the tile list (also in the move mode), and the page of one tile. They only draw: the
// navigation is in settingsNav.ts, and each value comes from the `settings` message.
import { Fragment, type CSSProperties } from 'react';
import type { ShellSettings, SettingsTile, SettingsTileKind } from '../../contracts/generated/shell-settings';
import { Dialog } from './Dialog';
import type { ClickTarget } from './focus';
import { useNow } from './Header';
import { formatClock } from './headerInfo';
import { listOffset, NOTE_HEIGHT, PANE_HEIGHT, ROW_GAP } from './layout';
import { SettingRow } from './SettingRow';
import { SECTIONS, shownHidden, tileRows, type Section, type SettingsNav } from './settingsNav';
import { Switch } from './Switch';
import { text, type Language } from './text';

const SECTION_ICONS: Record<Section, string> = { tiles: 'grid_view', home: 'arrow_back' };

const KIND_ICONS: Record<SettingsTileKind, string> = {
  service: 'web_asset',
  program: 'web_asset',
  moonlightApp: 'sports_esports',
  moonlightGame: 'push_pin',
};

export interface SettingsScreenProps {
  language: Language;
  /** `null` until the first `settings` message. */
  values: ShellSettings | null;
  nav: SettingsNav;
  shellOsk: boolean;
  onClick?: (target: ClickTarget) => void;
  now?: Date;
}

export function SettingsScreen({ language, values, nav, shellOsk, onClick, now }: SettingsScreenProps) {
  const clock = useNow();
  const rows = tileRows(values, nav);
  // The same fallback as the navigation: a remembered row that is gone gives the first row.
  const current = rows.find((tile) => tile.appId === nav.row) ?? rows[0];
  const page = nav.view === 'tile' ? current : undefined;
  const pageTab = page ? rows.filter((tile) => tile.category === page.category) : [];
  const asked = rows.find((tile) => tile.appId === nav.dialog?.appId);
  // With the on-screen keyboard over the Shell no focus is drawn: the keyboard has the only one.
  const focus = !shellOsk && nav.dialog === null;

  return (
    <main className="screen settings">
      <header className="header">
        <h1 className="settings__title">{page ? page.title : text(language, 'settings.title')}</h1>
        <div className="header__right">
          <time className="clock">{formatClock(now ?? clock)}</time>
          {nav.notice && (
            <span className="update-status settings-status" role="status">
              {nav.notice.kind === 'closeFailed'
                ? text(language, 'settings.closeFailed', { name: nav.notice.name })
                : text(language, `settings.${nav.notice.kind}`)}
            </span>
          )}
        </div>
      </header>

      {page ? (
        <ul className="pane pane--wide">
          <SettingRow
            label={text(language, 'settings.tile.showOnHome')}
            value={text(language, shownHidden(nav, page) ? 'settings.switch.off' : 'settings.switch.on')}
            focused={focus && nav.pageRow === 'switch'}
            onClick={() => onClick?.({ kind: 'switch' })}
          >
            <Switch on={!shownHidden(nav, page)} />
          </SettingRow>
          <SettingRow
            label={text(language, 'settings.tile.order')}
            value={text(language, 'settings.tile.place', {
              place: String(pageTab.indexOf(page) + 1),
              count: String(pageTab.length),
              tab: text(language, `tab.${page.category}`),
            })}
            focused={focus && nav.pageRow === 'order'}
            onClick={() => onClick?.({ kind: 'order' })}
          >
            <Chevron />
          </SettingRow>
        </ul>
      ) : (
        <>
          <ul className="sections">
            {SECTIONS.map((section) => {
              const active = section === nav.section;
              const pill = active && focus && nav.view === 'list';
              return (
                <li
                  key={section}
                  className={pill ? 'section section--active section--focused' : active ? 'section section--active' : 'section'}
                  onClick={() => onClick?.({ kind: 'section', section })}
                >
                  <span className="material-symbols" aria-hidden="true">
                    {SECTION_ICONS[section]}
                  </span>
                  {text(language, `settings.section.${section}`)}
                </li>
              );
            })}
          </ul>
          {nav.section === 'tiles' && (
            <TileList
              language={language}
              rows={rows}
              nav={nav}
              focusedAppId={focus && nav.view === 'pane' ? (current?.appId ?? null) : null}
              onClick={onClick}
            />
          )}
        </>
      )}

      {nav.dialog && asked && (
        <Dialog
          language={language}
          name={asked.title}
          button={shellOsk ? null : nav.dialog.button}
          onClick={(button) => onClick?.({ kind: 'dialogButton', button })}
        />
      )}
    </main>
  );
}

interface TileListProps {
  language: Language;
  rows: readonly SettingsTile[];
  nav: SettingsNav;
  focusedAppId: string | null;
  onClick?: (target: ClickTarget) => void;
}

/** The tiles by tab. The list moves up so that the remembered row stays whole in the pane, also while the focus is in the section list. */
function TileList({ language, rows, nav, focusedAppId, onClick }: TileListProps) {
  const move = nav.move;
  // The move mode shows only the tab of the moved tile, with the hint above it (mockup key-settings-tiles.html, screen 5).
  const shown = move ? rows.filter((tile) => tile.category === move.category) : rows;
  const groups = [...new Set(shown.map((tile) => tile.category))].map((category) => ({
    category,
    tiles: shown.filter((tile) => tile.category === category),
  }));
  const index = Math.max(0, shown.findIndex((tile) => tile.appId === nav.row));
  const offset = listOffset(
    groups.map((group) => group.tiles.length),
    index,
    move ? PANE_HEIGHT - NOTE_HEIGHT - ROW_GAP : PANE_HEIGHT,
  );
  const list = (
    <ul className="pane__list" style={{ '--list-offset': `${offset}px` } as CSSProperties}>
      {groups.map((group) => (
        <Fragment key={group.category}>
          <li className="setting-group">{text(language, `tab.${group.category}`)}</li>
          {group.tiles.map((tile, place) => {
            const moved = move !== null && tile.appId === nav.row;
            return (
              <SettingRow
                key={tile.appId}
                label={tile.title}
                sub={text(language, `settings.kind.${tile.kind}`)}
                icon={moved ? 'swap_vert' : KIND_ICONS[tile.kind]}
                value={
                  moved
                    ? text(language, 'settings.move.place', { place: String(place + 1), count: String(group.tiles.length) })
                    : text(language, shownHidden(nav, tile) ? 'settings.tile.hidden' : 'settings.tile.shown')
                }
                focused={tile.appId === focusedAppId}
                moving={moved}
                onClick={() => onClick?.({ kind: 'row', appId: tile.appId })}
              >
                {move === null && <Chevron />}
              </SettingRow>
            );
          })}
        </Fragment>
      ))}
    </ul>
  );

  return move ? (
    <div className="pane pane--move">
      <p className="pane-note">{text(language, 'settings.move.hint')}</p>
      <div className="pane__view">{list}</div>
    </div>
  ) : (
    <div className="pane">{list}</div>
  );
}

/** The arrow of a row that OK opens. */
function Chevron() {
  return (
    <span className="material-symbols setting-row__chevron" aria-hidden="true">
      chevron_right
    </span>
  );
}
