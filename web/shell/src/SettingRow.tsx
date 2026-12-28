import type { ReactNode } from 'react';
import type { ImageRef } from '../../contracts/generated/shell-snapshot';
import { useImage } from './useImage';

export interface SettingRowProps {
  label: string;
  /** The second line under the label. */
  sub?: string;
  /** A Material Symbols ligature at the start of the row. */
  icon?: string;
  /** A picture at the start of the row, in place of `icon`; `icon` stands there when the picture does not load. */
  image?: ImageRef;
  value: string;
  /** components.setting-row-disabled: the row takes the focus and OK does nothing; it has no chevron. */
  disabled?: boolean;
  /** Why the value cannot be changed, or why the last change did not happen; it stands in the second line. */
  reason?: string;
  /** At the end of the row: the switch or the chevron. */
  children?: ReactNode;
  focused: boolean;
  /** components.setting-row-moving: the focused row that the move mode lifts. */
  moving?: boolean;
  onClick: () => void;
}

/** The arrow of a row that OK opens. */
export function Chevron() {
  return (
    <span className="material-symbols setting-row__chevron" aria-hidden="true">
      chevron_right
    </span>
  );
}

/** components.setting-row of DESIGN.md: an inverted fill marks the focus, with no scale and no shadow. */
export function SettingRow({ label, sub, icon, image, value, disabled, reason, children, focused, moving, onClick }: SettingRowProps) {
  const [src, onImageError] = useImage(image ?? null);
  const className = ['setting-row', focused && 'setting-row--focused', focused && moving && 'setting-row--moving', disabled && 'setting-row--disabled']
    .filter(Boolean)
    .join(' ');
  const second = reason ?? sub;
  return (
    <li className={className} aria-disabled={disabled || undefined} onClick={onClick}>
      {src !== null ? (
        <img className="setting-row__image" src={src} alt="" loading="lazy" decoding="async" onError={onImageError} />
      ) : (
        icon && (
          <span className="material-symbols" aria-hidden="true">
            {icon}
          </span>
        )
      )}
      <span className="setting-row__text">
        <span className="setting-row__label">{label}</span>
        {second && <span className="setting-row__sub">{second}</span>}
      </span>
      <span className="setting-row__value">{value}</span>
      {children}
    </li>
  );
}
