import type { CSSProperties } from 'react';
import type { MenuItem } from './computerNav';
import { MENU_ITEMS } from './focus';
import { text, type Language, type StringKey } from './text';
import type { StringParams } from '../../contracts/generated/strings';

export interface MenuEntry {
  id: MenuItem;
  icon: string;
  label: string;
}

/** The items of the menu of a pinned game and of a cover, from the dictionaries. */
const ENTRIES: Record<Exclude<MenuItem, 'close'>, { icon: string; label: Exclude<StringKey, keyof StringParams> }> = {
  restart: { icon: 'restart_alt', label: 'menu.restart' },
  disconnect: { icon: 'link_off', label: 'computer.bar.disconnect' },
  endGame: { icon: 'close', label: 'computer.bar.endGame' },
  unpin: { icon: 'keep_off', label: 'menu.unpin' },
  start: { icon: 'play_arrow', label: 'menu.start' },
  pin: { icon: 'push_pin', label: 'menu.pin' },
};

export function menuEntries(items: readonly MenuItem[], language: Language): MenuEntry[] {
  return items.flatMap((id) => (id === 'close' ? [] : [{ id, icon: ENTRIES[id].icon, label: text(language, ENTRIES[id].label) }]));
}

/** The items of the menu of an app of the MVP. */
export const APP_ENTRIES: readonly MenuEntry[] = MENU_ITEMS;

interface AppMenuProps {
  /** Nazwa aplikacji (etykieta menu dla czytników). */
  title: string;
  entries: readonly MenuEntry[];
  /** Pozycja menu w fokusie (pigułka); `null`, gdy fokus ma klawiatura ekranowa (`shellOsk`) albo dialog. */
  focused: MenuItem | null;
  /** The place of the menu: over a tile (`--appmenu-index`) or over a cover (`appmenu--cover`). */
  className?: string;
  style?: CSSProperties;
  onItemClick?: (item: MenuItem) => void;
  /** A left click beside the menu: it lands on the scrim, not in the panel. */
  onBackdropClick?: () => void;
}

/** AppMenu (DESIGN.md → appmenu): scrim na cały ekran i panel nad kafelkiem; jedyny fokus to pozycja menu (focus-pill). */
export function AppMenu({ title, entries, focused, className, style, onItemClick, onBackdropClick }: AppMenuProps) {
  return (
    <>
      <div className="scrim" aria-hidden="true" onClick={onBackdropClick} />
      <ul className={className ? `appmenu ${className}` : 'appmenu'} role="menu" aria-label={title} style={style}>
        {entries.map((entry) => (
          <li
            key={entry.id}
            className={entry.id === focused ? 'appmenu__item appmenu__item--focus' : 'appmenu__item'}
            role="menuitem"
            onClick={() => onItemClick?.(entry.id)}
          >
            <span className="material-symbols" aria-hidden="true">
              {entry.icon}
            </span>
            {entry.label}
          </li>
        ))}
      </ul>
    </>
  );
}
