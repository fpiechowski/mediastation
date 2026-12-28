// The pane of the section "Remote" (E04-REQ-07): the row that gives the standard buttons back, then the eight functions, each with "Standard"
// or "Learned". It only draws the `remote` list of the `settings` message and knows no other screen (INV-2).
import type { CSSProperties } from 'react';
import { listOffset } from './layout';
import { remoteRows, type RemoteRow } from './learningNav';
import { Chevron, SettingRow } from './SettingRow';
import { text, type Language } from './text';
import type { ShellSettings } from '../../contracts/generated/shell-settings';

export interface RemotePaneProps {
  language: Language;
  buttons: ShellSettings['remote'];
  /** The remembered row; the list keeps it in the pane also while the focus is in the section list. */
  row: RemoteRow;
  focused: boolean;
  onClick?: (row: RemoteRow) => void;
}

export function RemotePane({ language, buttons, row, focused, onClick }: RemotePaneProps) {
  const rows = remoteRows(buttons);
  // The row "reset" stands above the group, so it counts as -1 and gives no offset.
  const offset = listOffset([buttons.length], rows.indexOf(row) - 1, undefined, 1);
  return (
    <div className="pane">
      <ul className="pane__list" style={{ '--list-offset': `${offset}px` } as CSSProperties}>
        <SettingRow
          label={text(language, 'settings.remote.reset')}
          sub={text(language, 'settings.remote.resetHint')}
          icon="arrow_back"
          value=""
          focused={focused && row === 'reset'}
          onClick={() => onClick?.('reset')}
        >
          <Chevron />
        </SettingRow>
        <li className="setting-group">{text(language, 'settings.remote.buttons')}</li>
        {buttons.map((button) => (
          <SettingRow
            key={button.function}
            label={text(language, `settings.remote.function.${button.function}`)}
            value={text(language, button.learned ? 'settings.remote.learned' : 'settings.remote.standard')}
            focused={focused && row === button.function}
            onClick={() => onClick?.(button.function)}
          >
            <Chevron />
          </SettingRow>
        ))}
      </ul>
    </div>
  );
}
