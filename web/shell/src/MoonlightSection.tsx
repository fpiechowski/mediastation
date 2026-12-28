// The rows of the Moonlight section (AD-29). It only draws: the rows and the focus are in moonlightRows.ts, and each value comes from the
// `moonlight` message. It does not know the section list of the settings, so the wizard can use it too.
import type { CSSProperties } from 'react';
import type { ShellComputer, ShellMoonlight } from '../../contracts/generated/shell-moonlight';
import { rowsOffset } from './layout';
import { computerRow, isMissing, moonlightRows, type MoonlightRow } from './moonlightRows';
import { SettingRow } from './SettingRow';
import { text, type Language, type StringKey } from './text';

/** The state of a computer in its row. */
function computerState(computer: ShellComputer): StringKey {
  if (computer.state === 'checking') return 'tile.line.checking';
  if (computer.state === 'off') return 'tile.chip.computerOff';
  return computer.state === 'unpaired' ? 'tile.chip.unpaired' : 'tile.line.computerOn';
}

export function MoonlightSection({
  language,
  moonlight,
  focused,
  onRow,
}: {
  language: Language;
  /** `null` until the first `moonlight` message. */
  moonlight: ShellMoonlight | null;
  /** The row with the focus, or the remembered one while the focus is elsewhere; `null` for none. */
  focused: { row: MoonlightRow; drawn: boolean };
  onRow: (row: MoonlightRow) => void;
}) {
  const program = moonlight?.program ?? null;
  const row = (id: MoonlightRow) => ({ focused: focused.drawn && focused.row === id, onClick: () => onRow(id) });

  if (isMissing(moonlight)) {
    return (
      <div className="pane">
        <ul className="pane__list">
          {/* No focus target. */}
          <li className="pane-note pane-note--long">{text(language, 'moonlight.missing')}</li>
          <SettingRow
            label={text(language, 'moonlight.openDownload')}
            sub={text(language, 'moonlight.openDownload.sub')}
            icon="open_in_browser"
            value=""
            {...row('website')}
          >
            <Chevron />
          </SettingRow>
          <SettingRow label={text(language, 'moonlight.locate')} sub={text(language, 'moonlight.locate.sub')} icon="folder_open" value="" {...row('locate')}>
            <Chevron />
          </SettingRow>
        </ul>
      </div>
    );
  }

  const offset = rowsOffset(moonlightRows(moonlight).indexOf(focused.row));
  const value = program === null ? text(language, 'tile.line.checking') : (program.version ?? text(language, 'moonlight.program.found'));
  return (
    <div className="pane">
      <ul className="pane__list" style={{ '--list-offset': `${offset}px` } as CSSProperties}>
        <SettingRow
          label={text(language, 'moonlight.program')}
          sub={program?.version ? text(language, 'moonlight.program.found') : undefined}
          icon="web_asset"
          value={value}
          {...row('program')}
        >
          <Chevron />
        </SettingRow>
        {program?.state === 'outdated' && (
          <SettingRow label={text(language, 'moonlight.update')} sub={text(language, 'moonlight.update.sub')} icon="update" value="" {...row('update')}>
            <Chevron />
          </SettingRow>
        )}
        {moonlight?.computers.map((computer) => (
          <SettingRow
            key={computer.hostId}
            label={computer.name}
            icon="computer"
            value={text(language, computerState(computer))}
            {...row(computerRow(computer.hostId))}
          >
            <Chevron />
          </SettingRow>
        ))}
        <SettingRow label={text(language, 'moonlight.add')} icon="add" value="" {...row('add')}>
          <Chevron />
        </SettingRow>
        <SettingRow
          label={text(language, 'moonlight.refresh')}
          icon="refresh"
          value={moonlight?.refreshing ? text(language, 'tile.line.checking') : ''}
          {...row('refresh')}
        />
      </ul>
    </div>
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
