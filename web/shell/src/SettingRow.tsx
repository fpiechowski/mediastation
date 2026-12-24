import type { ReactNode } from 'react';

export interface SettingRowProps {
  label: string;
  /** The second line under the label. */
  sub?: string;
  /** A Material Symbols ligature at the start of the row. */
  icon?: string;
  value: string;
  /** At the end of the row: the switch or the chevron. */
  children?: ReactNode;
  focused: boolean;
  /** components.setting-row-moving: the focused row that the move mode lifts. */
  moving?: boolean;
  onClick: () => void;
}

/** components.setting-row of DESIGN.md: an inverted fill marks the focus, with no scale and no shadow. */
export function SettingRow({ label, sub, icon, value, children, focused, moving, onClick }: SettingRowProps) {
  const className = ['setting-row', focused && 'setting-row--focused', focused && moving && 'setting-row--moving'].filter(Boolean).join(' ');
  return (
    <li className={className} onClick={onClick}>
      {icon && (
        <span className="material-symbols" aria-hidden="true">
          {icon}
        </span>
      )}
      <span className="setting-row__text">
        <span className="setting-row__label">{label}</span>
        {sub && <span className="setting-row__sub">{sub}</span>}
      </span>
      <span className="setting-row__value">{value}</span>
      {children}
    </li>
  );
}
