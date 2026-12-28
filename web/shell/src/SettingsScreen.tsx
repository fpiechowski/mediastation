// The settings screens (AD-26): the section list with the tile list (also in the move mode), the Moonlight section, the section "Remote" or the general rows, the page of
// one tile, the subpage of a new tile or a new computer, the program list and the form of a new website. They only draw: the navigation is in
// settingsNav.ts, and each value comes from the `settings` message, or from the `moonlight` message in the Moonlight section (AD-29). An open text
// field (AD-27) is the one exception, with the values of the form: they show what the user types.
import { Fragment, memo, type CSSProperties } from 'react';
import type { ShellSettings, SettingsTile, SettingsTileKind, UiLanguage } from '../../contracts/generated/shell-settings';
import type { ShellProgram } from '../../contracts/generated/shell-programs';
import type { ShellMoonlight } from '../../contracts/generated/shell-moonlight';
import { Dialog } from './Dialog';
import type { ClickTarget } from './focus';
import { useNow } from './Header';
import { formatClock } from './headerInfo';
import { focusedRow as focusedMoonlightRow, openFailureOf } from './moonlightRows';
import { MESSAGES } from './ComputerScreen';
import { bodyOf } from './computerNav';
import { MoonlightSection } from './MoonlightSection';
import { fieldShift, listOffset, NOTE_HEIGHT, PANE_HEIGHT, PANE_TOP, ROW_GAP, ROW_HEIGHT, rowsOffset } from './layout';
import { RemotePane } from './RemotePane';
import { Chevron, SettingRow } from './SettingRow';
import {
  autostartActive,
  focusedComputer,
  formName,
  gameKind,
  GENERAL_ROWS,
  KIND_ROWS,
  KNOWN_OPTIONS,
  LANGUAGE_OPTIONS,
  pageRows,
  pickedGame,
  SECTIONS,
  shownAutostart,
  shownCategory,
  shownHidden,
  shownLanguage,
  TABS,
  tileOfProgram,
  tileRows,
  type FormRow,
  type GamePick,
  type GeneralRow,
  type ProgramPicker,
  type Section,
  type SettingsNav,
  type TextEdit,
} from './settingsNav';
import { Switch } from './Switch';
import { text, type Language } from './text';
import type { FieldText } from './textField';
import { TextRow } from './TextRow';

const SECTION_ICONS: Record<Section, string> = { tiles: 'grid_view', moonlight: 'sports_esports', remote: 'remote_gen', general: 'tune', home: 'arrow_back' };

const KIND_ICONS: Record<SettingsTileKind, string> = {
  service: 'web_asset',
  program: 'web_asset',
  moonlightApp: 'sports_esports',
  moonlightGame: 'push_pin',
  website: 'language',
  computer: 'computer',
  pinnedGame: 'push_pin',
};

export interface SettingsScreenProps {
  language: Language;
  /** `null` until the first `settings` message. */
  values: ShellSettings | null;
  nav: SettingsNav;
  /** The `moonlight` message, or `null` until the first one. */
  moonlight?: ShellMoonlight | null;
  shellOsk: boolean;
  onClick?: (target: ClickTarget) => void;
  /** A physical keyboard changed the open text field. */
  onTextInput?: (text: FieldText) => void;
  /** The caret moved in the open text field. */
  onTextSelect?: (text: FieldText) => void;
  now?: Date;
}

export function SettingsScreen({ language, values, nav, moonlight = null, shellOsk, onClick, onTextInput, onTextSelect, now }: SettingsScreenProps) {
  const clock = useNow();
  const rows = tileRows(values, nav);
  // The same fallback as the navigation: a remembered row that is gone gives the first row.
  const current = rows.find((tile) => tile.appId === nav.row) ?? rows[0];
  const page = nav.view === 'tile' ? current : undefined;
  const pageTab = page ? rows.filter((tile) => tile.category === page.category) : [];
  const hide = nav.dialog?.kind === 'hide' ? nav.dialog : null;
  const asked = rows.find((tile) => tile.appId === hide?.appId);
  const remove = nav.dialog?.kind === 'remove' ? nav.dialog : null;
  const removed = rows.find((tile) => tile.appId === remove?.appId);
  const choice = nav.dialog?.kind === 'language' ? nav.dialog : null;
  const tabChoice = nav.dialog?.kind === 'tab' ? nav.dialog : null;
  const known = nav.dialog?.kind === 'knownService' ? nav.dialog : null;
  const reset = nav.dialog?.kind === 'resetRemote' ? nav.dialog : null;
  const form = nav.view === 'website' ? nav.form : null;
  const pick = nav.view === 'games' ? nav.gamePick : null;
  const games = pick ? pickedGame(pick, moonlight) : null;
  const addGame = gameKind(moonlight);
  const picker = nav.view === 'programs' ? nav.picker : null;
  // The tab that the dialog marks: of the form, or of the own tile of the page.
  const tabValue = tabChoice?.appId === undefined ? form?.category : page && shownCategory(nav, page);
  // With the on-screen keyboard over the Shell no focus is drawn: the keyboard has the only one. So has an open text field.
  const focus = !shellOsk && nav.dialog === null && nav.edit === null;

  const field = (edit: TextEdit, label: string) => (
    <TextRow
      label={label}
      text={edit.text}
      showId={edit.showId}
      error={edit.error && text(language, FIELD_ERRORS[edit.error])}
      onInput={(next) => onTextInput?.(next)}
      onSelect={(next) => onTextSelect?.(next)}
    />
  );
  const focused = (row: GeneralRow) => focus && nav.view === 'pane' && nav.generalRow === row;
  const formFocused = (row: FormRow) => focus && form?.row === row;
  // The row of an open field stays above the keyboard: the pane moves up when the row is too low for it.
  const editRow = page
    ? pageRows(page).indexOf(nav.edit?.field === 'siteAddress' ? 'address' : 'name')
    : form
      ? nav.edit?.field === 'siteAddress'
        ? 0
        : 1
      : GENERAL_ROWS.indexOf('userName');
  const shift = nav.edit ? fieldShift(PANE_TOP + editRow * (ROW_HEIGHT + ROW_GAP)) : 0;
  const shiftStyle = shift < 0 ? ({ '--field-shift': `${shift}px` } as CSSProperties) : undefined;
  // On "Add a computer" the header says why the window did not open, in the place of "Saved" (UX-49).
  const openFailure = nav.view === 'addComputer' ? openFailureOf(moonlight, nav.failedAfter) : null;

  return (
    <main className="screen settings">
      <header className="header">
        <h1 className="settings__title">
          {page
            ? page.title
            : games
              ? (games.computer?.name ?? text(language, 'settings.add.moonlightGame'))
              : text(language, titleOf(nav))}
        </h1>
        <div className="header__right">
          <time className="clock">{formatClock(now ?? clock, values?.clock)}</time>
          {openFailure ? (
            <span className="update-status settings-status" role="status">
              {text(language, openFailure === 'moonlightMissing' ? 'moonlight.missing' : 'computer.openMoonlightFailed')}
            </span>
          ) : nav.notice && (
            <span className="update-status settings-status" role="status">
              {nav.notice.kind === 'closeFailed'
                ? text(language, 'settings.closeFailed', { name: nav.notice.name })
                : nav.notice.kind === 'learning'
                  ? text(language, `learning.result.${nav.notice.result}`)
                  : text(language, nav.notice.kind === 'notMoonlight' ? 'moonlight.program.notMoonlight' : `settings.${nav.notice.kind}`)}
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
          {page.kind === 'computer' ? null : nav.edit?.field === 'tileTitle' && nav.edit.appId === page.appId ? (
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
          {page.own && (
            <SettingRow
              label={text(language, 'settings.website.tab')}
              value={text(language, `tab.${shownCategory(nav, page)}`)}
              focused={focus && nav.pageRow === 'tab'}
              onClick={() => onClick?.({ kind: 'tileTab' })}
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
          {page.url !== null &&
            (nav.edit?.field === 'siteAddress' && nav.edit.appId === page.appId ? (
              field(nav.edit, text(language, 'settings.website.address'))
            ) : (
              <SettingRow
                label={text(language, 'settings.website.address')}
                value={page.url ?? ''}
                focused={focus && nav.pageRow === 'address'}
                onClick={() => onClick?.({ kind: 'address' })}
              >
                <Chevron />
              </SettingRow>
            ))}
          {page.programName !== null && (
            <SettingRow
              label={text(language, 'settings.tile.program')}
              value={page.programName}
              focused={focus && nav.pageRow === 'program'}
              onClick={() => onClick?.({ kind: 'program' })}
            >
              <Chevron />
            </SettingRow>
          )}
          {page.kind === 'pinnedGame' && (
            <SettingRow
              label={text(language, 'menu.unpin')}
              value=""
              focused={focus && nav.pageRow === 'unpin'}
              onClick={() => onClick?.({ kind: 'unpin' })}
            >
              <Chevron />
            </SettingRow>
          )}
          {page.own && (
            <SettingRow
              label={text(language, 'settings.tile.remove')}
              value=""
              focused={focus && nav.pageRow === 'remove'}
              onClick={() => onClick?.({ kind: 'remove' })}
            >
              <Chevron />
            </SettingRow>
          )}
          {/* A program that runs as administrator (UX-22): Home does not work over it. No focus target. */}
          {page.elevated && <li className="pane-note pane-note--long">{text(language, 'settings.tile.adminNote')}</li>}
        </ul>
      ) : nav.view === 'addKind' ? (
        <ul className="pane pane--wide">
          {KIND_ROWS.map((row) => {
            const game = row === 'moonlightGame';
            return (
              <SettingRow
                key={row}
                label={text(language, game ? 'settings.add.moonlightGame' : `settings.kind.${row}`)}
                icon={KIND_ICONS[row]}
                value=""
                disabled={game && !addGame.active}
                reason={game && addGame.reason ? text(language, addGame.reason) : undefined}
                focused={focus && nav.kindRow === row}
                onClick={() => onClick?.({ kind: `${row}Kind` })}
              >
                {(!game || addGame.active) && <Chevron />}
              </SettingRow>
            );
          })}
        </ul>
      ) : nav.view === 'gameComputers' ? (
        <GameComputers nav={nav} moonlight={moonlight} focus={focus} onClick={onClick} />
      ) : pick ? (
        <GameList language={language} nav={nav} pick={pick} moonlight={moonlight} tiles={values?.tiles ?? []} focus={focus} onClick={onClick} />
      ) : nav.view === 'addComputer' ? (
        <AddComputer
          language={language}
          focused={focus}
          onClick={() => onClick?.({ kind: 'moonlightOpen' })}
        />
      ) : picker ? (
        <>
          {/* Beside the pane, so it stays in its place while the list scrolls and also while Core reads it (UX-22). The Moonlight program has no tile. */}
          {!picker.moonlight && <p className="page-status">{text(language, 'settings.programs.adminNote')}</p>}
          <ProgramList language={language} nav={nav} picker={picker} tiles={values?.tiles ?? []} focus={focus} onClick={onClick} />
        </>
      ) : form ? (
        <ul className="pane pane--wide" style={shiftStyle}>
          {nav.edit?.field === 'siteAddress' ? (
            field(nav.edit, text(language, 'settings.website.address'))
          ) : (
            <SettingRow
              label={text(language, 'settings.website.address')}
              value={form.url ?? ''}
              focused={formFocused('address')}
              onClick={() => onClick?.({ kind: 'formRow', row: 'address' })}
            >
              <Chevron />
            </SettingRow>
          )}
          {nav.edit?.field === 'tileTitle' ? (
            field(nav.edit, text(language, 'settings.tile.name'))
          ) : (
            <SettingRow
              label={text(language, 'settings.tile.name')}
              value={formName(form) ?? '—'}
              focused={formFocused('name')}
              onClick={() => onClick?.({ kind: 'formRow', row: 'name' })}
            >
              <Chevron />
            </SettingRow>
          )}
          <SettingRow
            label={text(language, 'settings.website.tab')}
            value={text(language, `tab.${form.category}`)}
            focused={formFocused('tab')}
            onClick={() => onClick?.({ kind: 'formRow', row: 'tab' })}
          >
            <Chevron />
          </SettingRow>
          {/* Not under the first address field: there the mockup shows only the three rows over the keyboard. */}
          {(form.url !== null || nav.edit === null) && (
            <>
              <li className="pane-note pane-note--long">{text(language, 'settings.website.cursorNote')}</li>
              <li
                className={formFocused('add') ? 'form-button form-button--focused' : 'form-button'}
                onClick={() => onClick?.({ kind: 'formRow', row: 'add' })}
              >
                <span className="material-symbols" aria-hidden="true">
                  add
                </span>
                {text(language, 'settings.tile.add')}
              </li>
            </>
          )}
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
          {nav.section === 'moonlight' && (
            <MoonlightSection
              language={language}
              moonlight={moonlight}
              focused={{ row: focusedMoonlightRow(moonlight, nav.moonlightRow), drawn: focus && nav.view === 'pane' }}
              onRow={(row) => onClick?.({ kind: 'moonlightRow', row })}
            />
          )}
          {nav.section === 'remote' && values && (
            <RemotePane
              language={language}
              buttons={values.remote}
              row={nav.remoteRow}
              focused={focus && nav.view === 'pane'}
              onClick={(row) => onClick?.({ kind: 'remoteRow', row })}
            />
          )}
          {nav.section === 'tiles' && (
            <TileList
              language={language}
              rows={rows}
              nav={nav}
              // The same fallback as the navigation: without a remembered tile the focus stands on "Add a tile".
              focusedRow={focus && nav.view === 'pane' ? { appId: rows.some((tile) => tile.appId === nav.row) ? nav.row : null } : null}
              onClick={onClick}
            />
          )}
        </>
      )}

      {reset && (
        <Dialog
          title={text(language, 'dialog.resetRemote.title')}
          body={text(language, 'dialog.resetRemote.body')}
          options={(['cancel', 'confirm'] as const).map((id) => ({ id, label: text(language, `dialog.resetRemote.${id}`) }))}
          focused={shellOsk ? null : reset.button}
          onClick={(button) => onClick?.({ kind: 'dialogButton', button })}
        />
      )}
      {hide && asked && (
        <Dialog
          title={text(language, 'dialog.hide.title')}
          body={asked.kind === 'computer' || asked.kind === 'pinnedGame' ? text(language, 'dialog.hide.computer') : text(language, 'dialog.hide.body', { name: asked.title })}
          options={(['cancel', 'confirm'] as const).map((id) => ({ id, label: text(language, `dialog.hide.${id}`) }))}
          focused={shellOsk ? null : hide.button}
          onClick={(button) => onClick?.({ kind: 'dialogButton', button })}
        />
      )}
      {remove && removed && (
        <Dialog
          title={text(language, 'dialog.remove.title')}
          body={removed.kind === 'website' ? text(language, 'dialog.remove.website') : undefined}
          options={(['cancel', 'confirm'] as const).map((id) => ({ id, label: text(language, `dialog.remove.${id}`) }))}
          focused={shellOsk ? null : remove.button}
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
      {tabChoice && tabValue && (
        <Dialog
          title={text(language, 'settings.website.tab')}
          options={TABS.map((id) => ({ id, label: text(language, `tab.${id}`), checked: id === tabValue }))}
          focused={shellOsk ? null : tabChoice.option}
          onClick={(option) => onClick?.({ kind: 'tabOption', option })}
        />
      )}
      {known && (
        <Dialog
          title={text(language, 'dialog.knownService.title')}
          body={text(language, 'dialog.knownService.body')}
          options={KNOWN_OPTIONS.map((id) => ({ id, label: text(language, `dialog.knownService.${id}`) }))}
          focused={shellOsk ? null : known.option}
          onClick={(option) => onClick?.({ kind: 'knownOption', option })}
        />
      )}
    </main>
  );
}

/** The title of each view but the page of a tile. */
function titleOf(nav: SettingsNav) {
  if (nav.view === 'website') return 'settings.website.title';
  if (nav.view === 'gameComputers') return 'settings.add.moonlightGame';
  if (nav.view === 'programs') return nav.picker?.moonlight ? 'moonlight.program' : 'settings.kind.program';
  if (nav.view === 'addComputer') return 'moonlight.add';
  return nav.view === 'addKind' ? 'settings.tile.add' : 'settings.title';
}

/** The computers of "Game from Moonlight", by their names in Moonlight. */
function GameComputers({
  nav,
  moonlight,
  focus,
  onClick,
}: {
  nav: SettingsNav;
  moonlight: ShellMoonlight | null;
  focus: boolean;
  onClick?: (target: ClickTarget) => void;
}) {
  const computers = moonlight?.computers ?? [];
  const current = focusedComputer(nav, moonlight);
  const at = current ? computers.indexOf(current) : 0;
  return (
    <div className="pane pane--wide">
      <ul className="pane__list" style={{ '--list-offset': `${rowsOffset(at)}px` } as CSSProperties}>
        {computers.map((computer) => (
          <SettingRow
            key={computer.hostId}
            label={computer.name}
            icon={KIND_ICONS.computer}
            value=""
            focused={focus && computer === current}
            onClick={() => onClick?.({ kind: 'gameComputerRow', hostId: computer.hostId })}
          >
            <Chevron />
          </SettingRow>
        ))}
      </ul>
    </div>
  );
}

/** The games of the chosen computer with their covers; while it has none, the message of its screen. */
function GameList({
  language,
  nav,
  pick,
  moonlight,
  tiles,
  focus,
  onClick,
}: {
  language: Language;
  nav: SettingsNav;
  pick: GamePick;
  moonlight: ShellMoonlight | null;
  tiles: readonly SettingsTile[];
  focus: boolean;
  onClick?: (target: ClickTarget) => void;
}) {
  const { computer, game: current } = pickedGame(pick, moonlight);
  const outdated = moonlight?.program?.state === 'outdated';
  const body = computer ? bodyOf(computer, null, outdated) : 'loading';
  // Known games show at once, whatever the state of the computer.
  if (body === 'outdated' || !computer || current === undefined) {
    const message = MESSAGES[body === 'grid' ? 'loading' : body];
    return (
      <ul className="pane pane--wide">
        <li className="pane-note" role="status">
          {text(language, message[0])}
        </li>
        {message[1] !== null && <li className="pane-note pane-note--long">{text(language, message[1])}</li>}
      </ul>
    );
  }

  const caption = (appId: string | null) => {
    if (appId === null) return undefined;
    const tile = tiles.find((candidate) => candidate.appId === appId);
    return text(language, tile && shownHidden(nav, tile) ? 'settings.programs.hiddenTile' : 'settings.programs.onHome');
  };

  return (
    <div className="pane pane--wide">
      <ul className="pane__list" style={{ '--list-offset': `${rowsOffset(computer.games.indexOf(current))}px` } as CSSProperties}>
        {computer.games.map((game) => (
          <SettingRow
            key={game.gameId}
            label={game.title}
            sub={caption(game.pinnedAppId)}
            icon={KIND_ICONS.moonlightGame}
            image={game.cover}
            value=""
            focused={focus && game === current}
            onClick={() => onClick?.({ kind: 'gameRow', gameId: game.gameId })}
          >
            <Chevron />
          </SettingRow>
        ))}
      </ul>
    </div>
  );
}

/** How to add a computer in the Moonlight window, and the button that opens it (AD-29). */
function AddComputer({
  language,
  focused,
  onClick,
}: {
  language: Language;
  focused: boolean;
  onClick: () => void;
}) {
  return (
    <ul className="pane pane--wide">
      {(['moonlight.add.step1', 'moonlight.add.step2', 'moonlight.add.step3'] as const).map((step, index) => (
        <li key={step} className="pane-note pane-note--long">
          {index + 1}. {text(language, step)}
        </li>
      ))}
      <li className={focused ? 'form-button form-button--focused' : 'form-button'} onClick={onClick}>
        {text(language, 'computer.openMoonlight')}
      </li>
    </ul>
  );
}

/** The line of a field that did not take its value. */
const FIELD_ERRORS = {
  tooLong: 'settings.text.tooLong',
  saveFailed: 'settings.saveFailed',
  invalidAddress: 'settings.address.invalid',
} as const;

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
  /** The row with the focus: a tile, or `appId: null` for "Add a tile"; `null` without focus. */
  focusedRow: { appId: string | null } | null;
  onClick?: (target: ClickTarget) => void;
}

/**
 * "Add a tile", then the tiles by tab. The list moves up so that the remembered row stays whole in the pane, also while the focus is in the
 * section list.
 */
function TileList({ language, rows, nav, focusedRow, onClick }: TileListProps) {
  const move = nav.move;
  // The move mode shows only the tab of the moved tile, with the hint above it (mockup key-settings-tiles.html, screen 5).
  const shown = move ? rows.filter((tile) => tile.category === move.category) : rows;
  const groups = [...new Set(shown.map((tile) => tile.category))].map((category) => ({
    category,
    tiles: shown.filter((tile) => tile.category === category),
  }));
  const index = shown.findIndex((tile) => tile.appId === nav.row);
  const offset = listOffset(
    groups.map((group) => group.tiles.length),
    index,
    move ? PANE_HEIGHT - NOTE_HEIGHT - ROW_GAP : PANE_HEIGHT,
    move ? 0 : 1,
  );
  const list = (
    <ul className="pane__list" style={{ '--list-offset': `${offset}px` } as CSSProperties}>
      {move === null && (
        <SettingRow
          label={text(language, 'settings.tile.add')}
          icon="add"
          value=""
          focused={focusedRow !== null && focusedRow.appId === null}
          onClick={() => onClick?.({ kind: 'addTile' })}
        >
          <Chevron />
        </SettingRow>
      )}
      {groups.map((group) => (
        <Fragment key={group.category}>
          <li className="setting-group">{text(language, `tab.${group.category}`)}</li>
          {group.tiles.map((tile, place) => {
            const moved = move !== null && tile.appId === nav.row;
            return (
              <SettingRow
                key={tile.appId}
                label={tile.title}
                sub={text(language, `settings.kind.${tile.kind === 'pinnedGame' ? 'moonlightGame' : tile.kind}`)}
                icon={moved ? 'swap_vert' : KIND_ICONS[tile.kind]}
                value={
                  moved
                    ? text(language, 'settings.move.place', { place: String(place + 1), count: String(group.tiles.length) })
                    : text(language, shownHidden(nav, tile) ? 'settings.tile.hidden' : 'settings.tile.shown')
                }
                focused={tile.appId === focusedRow?.appId}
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

interface ProgramListProps {
  language: Language;
  nav: SettingsNav;
  picker: ProgramPicker;
  tiles: readonly SettingsTile[];
  focus: boolean;
  onClick?: (target: ClickTarget) => void;
}

/** The installed programs, then the row that says where to add a missing one. While Core reads, only the line that says so. */
function ProgramList({ language, nav, picker, tiles, focus, onClick }: ProgramListProps) {
  const { list, appId, key } = picker;
  if (list === null) {
    return (
      <ul className="pane pane--wide">
        <li className="pane-note" role="status">
          {text(language, 'settings.programs.loading')}
        </li>
      </ul>
    );
  }

  // The same fallback as the navigation: the last row without a program, and for a program that is not in the list.
  const found = list.findIndex((program) => program.programKey === key);
  const at = key === null || found < 0 ? list.length : found;
  const { moonlight } = picker;
  const caption = (program: ShellProgram) => {
    // The Moonlight program has no tile: only the current one says so (UX-37).
    if (moonlight) return program.programKey === moonlight.current ? text(language, 'moonlight.program.current') : undefined;
    const tile = tileOfProgram(program, tiles);
    if (!tile) return undefined;
    if (tile.appId === appId) return text(language, 'settings.programs.thisTile');
    return text(language, shownHidden(nav, tile) ? 'settings.programs.hiddenTile' : 'settings.programs.onHome');
  };

  return (
    <div className="pane pane--wide">
      <ul className="pane__list" style={{ '--list-offset': `${rowsOffset(at)}px` } as CSSProperties}>
        {list.map((program, index) => (
          <ProgramRow
            key={program.programKey}
            program={program}
            sub={caption(program)}
            // In the list of a tile page, the program of another tile is inactive, and the caption is the reason (UX-33).
            disabled={!moonlight && appId !== null && program.tileAppId !== appId && tileOfProgram(program, tiles) !== undefined}
            focused={focus && index === at}
            onClick={onClick}
          />
        ))}
        <SettingRow
          label={text(language, 'settings.programs.missing')}
          value=""
          focused={focus && at === list.length}
          onClick={() => onClick?.({ kind: 'programRow', key: null })}
        />
      </ul>
    </div>
  );
}

interface ProgramRowProps {
  program: ShellProgram;
  sub: string | undefined;
  disabled: boolean;
  focused: boolean;
  onClick?: (target: ClickTarget) => void;
}

/** One program. A list has some hundreds of rows, so a step of the focus draws only the two rows that change. */
const ProgramRow = memo(function ProgramRow({ program, sub, disabled, focused, onClick }: ProgramRowProps) {
  return (
    <SettingRow
      label={program.name}
      sub={sub}
      icon={KIND_ICONS.program}
      image={program.icon}
      value=""
      disabled={disabled}
      focused={focused}
      onClick={() => onClick?.({ kind: 'programRow', key: program.programKey })}
    >
      {!disabled && <Chevron />}
    </SettingRow>
  );
});
