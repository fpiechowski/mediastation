// The settings screens (AD-26): the section list with the tile list (also in the move mode) or the general rows, and the page of one tile.
// They only draw: the navigation is in settingsNav.ts, and each value comes from the `settings` message. An open text field (AD-27) is the
// one exception: it shows the text that the user types.
import { Fragment, type CSSProperties } from 'react';
import type { ShellSettings, SettingsTile, SettingsTileKind, UiLanguage } from '../../contracts/generated/shell-settings';
import { Dialog } from './Dialog';
import type { ClickTarget } from './focus';
import { useNow } from './Header';
import { formatClock } from './headerInfo';
import { fieldShift, listOffset, NOTE_HEIGHT, PANE_HEIGHT, PANE_TOP, ROW_GAP, ROW_HEIGHT } from './layout';
import { SettingRow } from './SettingRow';
import {
  autostartActive,
  GENERAL_ROWS,
  LANGUAGE_OPTIONS,
  PAGE_ROWS,
  SECTIONS,
  shownAutostart,
  shownHidden,
  shownLanguage,
  tileRows,
  type GeneralRow,
  type Section,
  type SettingsNav,
  type TextEdit,
} from './settingsNav';
import { Switch } from './Switch';
import { text, type Language } from './text';
import type { FieldText } from './textField';
import { TextRow } from './TextRow';

const SECTION_ICONS: Record<Section, string> = { tiles: 'grid_view', general: 'tune', home: 'arrow_back' };

const KIND_ICONS: Record<SettingsTileKind, string> = {
  service: 'web_asset',
  program: 'web_asset',
  moonlightApp: 'sports_esports',
  moonlightGame: 'push_pin',
  website: 'language',
};

export interface SettingsScreenProps {
  language: Language;
  /** `null` until the first `settings` message. */
  values: ShellSettings | null;
  nav: SettingsNav;
  shellOsk: boolean;
  onClick?: (target: ClickTarget) => void;
  /** A physical keyboard changed the open text field. */
  onTextInput?: (text: FieldText, inserted: boolean) => void;
  /** The caret moved in the open text field. */
  onTextSelect?: (text: FieldText) => void;
  now?: Date;
}

export function SettingsScreen({ language, values, nav, shellOsk, onClick, onTextInput, onTextSelect, now }: SettingsScreenProps) {
  const clock = useNow();
  const rows = tileRows(values, nav);
  // The same fallback as the navigation: a remembered row that is gone gives the first row.
  const current = rows.find((tile) => tile.appId === nav.row) ?? rows[0];
  const page = nav.view === 'tile' ? current : undefined;
  const pageTab = page ? rows.filter((tile) => tile.category === page.category) : [];
  const hide = nav.dialog?.kind === 'hide' ? nav.dialog : null;
  const asked = rows.find((tile) => tile.appId === hide?.appId);
  const choice = nav.dialog?.kind === 'language' ? nav.dialog : null;
  // With the on-screen keyboard over the Shell no focus is drawn: the keyboard has the only one. So has an open text field.
  const focus = !shellOsk && nav.dialog === null && nav.edit === null;

  const field = (edit: TextEdit, label: string) => (
    <TextRow
      label={label}
      text={edit.text}
      showId={edit.showId}
      error={edit.error && text(language, edit.error === 'tooLong' ? 'settings.text.tooLong' : 'settings.saveFailed')}
      onInput={(next, inserted) => onTextInput?.(next, inserted)}
      onSelect={(next) => onTextSelect?.(next)}
    />
  );
  const focused = (row: GeneralRow) => focus && nav.view === 'pane' && nav.generalRow === row;
  // The row of an open field stays above the keyboard: the pane moves up when the row is too low for it.
  const editRow = page ? PAGE_ROWS.indexOf('name') : GENERAL_ROWS.indexOf('userName');
  const shift = nav.edit ? fieldShift(PANE_TOP + editRow * (ROW_HEIGHT + ROW_GAP)) : 0;
  const shiftStyle = shift < 0 ? ({ '--field-shift': `${shift}px` } as CSSProperties) : undefined;

  return (
    <main className="screen settings">
      <header className="header">
        <h1 className="settings__title">{page ? page.title : text(language, 'settings.title')}</h1>
        <div className="header__right">
          <time className="clock">{formatClock(now ?? clock, values?.clock)}</time>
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
        <ul className="pane pane--wide" style={shiftStyle}>
          <SettingRow
            label={text(language, 'settings.tile.showOnHome')}
            value={text(language, shownHidden(nav, page) ? 'settings.switch.off' : 'settings.switch.on')}
            focused={focus && nav.pageRow === 'switch'}
            onClick={() => onClick?.({ kind: 'switch' })}
          >
            <Switch on={!shownHidden(nav, page)} />
          </SettingRow>
          {nav.edit?.field === 'tileTitle' && nav.edit.appId === page.appId ? (
            field(nav.edit, text(language, 'settings.tile.name'))
          ) : (
            <SettingRow
              label={text(language, 'settings.tile.name')}
              value={page.title}
              focused={focus && nav.pageRow === 'name'}
              onClick={() => onClick?.({ kind: 'name' })}
            >
              <Chevron />
            </SettingRow>
          )}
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
          {nav.section === 'general' && values && (
            <ul className="pane pane--rows" style={shiftStyle}>
              <SettingRow
                label={text(language, 'settings.general.language')}
                value={languageName(language, shownLanguage(nav, values), values)}
                focused={focused('language')}
                onClick={() => onClick?.({ kind: 'language' })}
              >
                <Chevron />
              </SettingRow>
              {nav.edit?.field === 'userName' ? (
                field(nav.edit, text(language, 'settings.general.userName'))
              ) : (
                <SettingRow
                  label={text(language, 'settings.general.userName')}
                  value={values.userName || text(language, 'settings.general.noName')}
                  focused={focused('userName')}
                  onClick={() => onClick?.({ kind: 'userName' })}
                >
                  <Chevron />
                </SettingRow>
              )}
              <AutostartRow
                language={language}
                values={values}
                enabled={shownAutostart(nav, values)}
                focused={focused('autostart')}
                onClick={() => onClick?.({ kind: 'autostart' })}
              />
            </ul>
          )}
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

      {hide && asked && (
        <Dialog
          title={text(language, 'dialog.hide.title')}
          body={text(language, 'dialog.hide.body', { name: asked.title })}
          options={(['cancel', 'confirm'] as const).map((id) => ({ id, label: text(language, `dialog.hide.${id}`) }))}
          focused={shellOsk ? null : hide.button}
          onClick={(button) => onClick?.({ kind: 'dialogButton', button })}
        />
      )}
      {choice && values && (
        <Dialog
          title={text(language, 'settings.general.language')}
          options={LANGUAGE_OPTIONS.map((id) => ({ id, label: languageName(language, id, values), checked: id === shownLanguage(nav, values) }))}
          focused={shellOsk ? null : choice.option}
          onClick={(option) => onClick?.({ kind: 'languageOption', option })}
        />
      )}
    </main>
  );
}

/** A language names itself; `auto` names the language that Windows gives. */
function languageName(language: Language, choice: UiLanguage, values: ShellSettings): string {
  if (choice !== 'auto') return text(language, `settings.language.${choice}`);
  const windows = text(language, values.windowsLanguage === 'pl' ? 'settings.language.windowsPl' : 'settings.language.windowsEn');
  return text(language, 'settings.language.auto', { language: windows });
}

interface AutostartRowProps {
  language: Language;
  values: ShellSettings;
  /** The value that the screen shows; `null` before the first read and for a task that cannot be read. */
  enabled: boolean | null;
  focused: boolean;
  onClick: () => void;
}

/** "Start with Windows": a switch with its word, or the reason why it cannot be changed. */
function AutostartRow({ language, values, enabled, focused, onClick }: AutostartRowProps) {
  const { problem } = values.autostart;
  const word = enabled === null ? (problem ? 'settings.switch.unknown' : null) : enabled ? 'settings.switch.on' : 'settings.switch.off';
  return (
    <SettingRow
      label={text(language, 'settings.general.autostart')}
      value={word ? text(language, word) : ''}
      disabled={problem !== null && !autostartActive(values.autostart)}
      reason={problem ? text(language, `settings.autostart.${problem}`) : undefined}
      focused={focused}
      onClick={onClick}
    >
      {enabled !== null && <Switch on={enabled} />}
    </SettingRow>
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
