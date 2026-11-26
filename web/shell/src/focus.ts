// Czysta logika fokusu kafelków (AD-16): bez DOM i Reacta, żeby dała się testować w Vitest.
// Fokus kluczujemy `appId`, nigdy indeksem; stan jest efemeryczny i nie wraca do hosta.
import type { Action } from '../../contracts/generated/action';
import type { ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import { NO_UPDATE, type UpdateSnapshot } from './updateButton';

type AppTile = ShellSnapshot['apps'][number];
type AppCategory = AppTile['category'];

/** Zakładki zawsze w tej kolejności i zawsze trzy (kategorie to zamknięty enum, AD-11). */
export const CATEGORIES: readonly AppCategory[] = ['video', 'audio', 'game'];

/** Kafelki kategorii w kolejności snapshotu. */
export function tilesOf(apps: readonly AppTile[], category: AppCategory): AppTile[] {
  return apps.filter((app) => app.category === category);
}

/** Zakładki z aplikacją w `Background` (kropka „w tle”); wyliczane ze snapshotu po `category`, bez własnego stanu. */
export function tabsWithBackground(apps: readonly AppTile[]): ReadonlySet<AppCategory> {
  return new Set(apps.filter((app) => app.state === 'background').map((app) => app.category));
}

export interface FocusState {
  /**
   * Where the focus stands: in the tab row, on the tiles of the active tab, or on the update button in the header (`update`).
   * Only Up from `tabs` with an offer leads to `update`; an offer, a phase or a snapshot never moves the focus there by itself.
   */
  zone: 'tabs' | 'tiles' | 'update';
  /** Aktywna zakładka (aktywuje się, gdy dostaje fokus). */
  activeTab: AppCategory;
  /** `appId` kafelka w fokusie; tylko w strefie `tiles`, w `tabs` (i do pierwszego `focusRequest`) `null`. */
  focusedAppId: string | null;
  /** `appId` ostatnio sfokusowanego kafelka każdej zakładki (nigdy indeks). */
  memory: Partial<Record<AppCategory, string>>;
  /** `seq` ostatnio zastosowanego `focusRequest`; każdy `seq` stosujemy dokładnie raz. */
  appliedSeq: number | null;
  /**
   * Otwarte AppMenu (efemeryczny stan nawigacji Shella, nie Intent): `appId` kafelka i indeks pozycji w fokusie.
   * Gdy menu jest otwarte, fokus ma pozycja menu, a nie kafelek.
   */
  menu: { appId: string; item: number } | null;
}

/** Pozycje AppMenu w kolejności: indeks 0 „Uruchom ponownie”, 1 „Zamknij”. */
export const MENU_ITEMS = [
  { label: 'Uruchom ponownie', icon: 'restart_alt', intent: 'restartApp' },
  { label: 'Zamknij', icon: 'close', intent: 'closeApp' },
] as const;

export const initialFocusState: FocusState = {
  zone: 'tiles',
  activeTab: 'video',
  focusedAppId: null,
  memory: {},
  appliedSeq: null,
  menu: null,
};

/** Cel `focusRequest.target` oznaczający fokus startowy (FocusRequest.DefaultTarget w Core). */
const DEFAULT_TARGET = 'default';

/** Ustawia fokus na kafelku: strefa `tiles`, zakładka kafelka i pamięć tej zakładki. */
function focusTile(state: FocusState, tile: AppTile): FocusState {
  return {
    ...state,
    zone: 'tiles',
    activeTab: tile.category,
    focusedAppId: tile.appId,
    memory: { ...state.memory, [tile.category]: tile.appId },
  };
}

/**
 * Stosuje `focusRequest` ze snapshotu raz na `seq`: `default` → pierwszy kafelek Video, a bez kafelków Video pierwszy
 * kafelek pierwszej niepustej zakładki (inaczej ekran nie ma fokusu i OK nic nie uruchamia), `<appId>` → ten kafelek
 * i jego zakładka. Nieznany `appId` zostawia fokus bez zmian (a `seq` i tak jest zużyty).
 */
export function applyFocusRequest(state: FocusState, snapshot: ShellSnapshot): FocusState {
  const request = snapshot.focusRequest;
  if (request === null || request.seq === state.appliedSeq) return state;

  const target =
    request.target === DEFAULT_TARGET
      ? CATEGORIES.flatMap((category) => tilesOf(snapshot.apps, category))[0]
      : snapshot.apps.find((app) => app.appId === request.target);

  // Nowy `seq` najpierw zamyka menu, potem stosuje fokus.
  return { ...(target ? focusTile({ ...state, menu: null }, target) : { ...state, menu: null }), appliedSeq: request.seq };
}

/**
 * Samozamknięcie AppMenu: menu żyje tylko dla aplikacji w `background`/`failed`, więc znika, gdy jej stan jest inny
 * (albo aplikacji nie ma), gdy jakakolwiek aplikacja jest na pierwszym planie oraz gdy nad ekranem głównym stoi
 * klawiatura ekranowa (`shellOsk`): jedyny fokus ma wtedy klawiatura (AD-8, „Klawiatura bez pola”).
 */
export function reconcileMenu(state: FocusState, apps: readonly AppTile[], shellOsk: boolean): FocusState {
  if (state.menu === null) return state;
  const menuApp = apps.find((app) => app.appId === state.menu?.appId);
  const open =
    !shellOsk &&
    menuApp !== undefined &&
    (menuApp.state === 'background' || menuApp.state === 'failed') &&
    !apps.some((app) => app.state === 'foreground');
  return open ? state : { ...state, menu: null };
}

/**
 * Snapshot → fokus: najpierw samozamknięcie menu, potem `focusRequest`. Przy `shellOsk` stan fokusu (strefa, zakładka,
 * kafelek, pamięć) zostaje nietknięty: Shell tylko go nie rysuje, więc po zamknięciu klawiatury fokus stoi na tym samym elemencie.
 */
export function applySnapshot(state: FocusState, snapshot: ShellSnapshot): FocusState {
  return applyFocusRequest(reconcileUpdate(reconcileMenu(state, snapshot.apps, snapshot.shellOsk), snapshot.update), snapshot);
}

/** The offer is gone (`available: false`) while the focus stood on the button: the focus goes back to the tab row (the active tab). */
export function reconcileUpdate(state: FocusState, update: UpdateSnapshot): FocusState {
  return state.zone === 'update' && !update.available ? { ...state, zone: 'tabs' } : state;
}

/** Intent do wysłania przez most. */
export type FocusIntent = { type: 'launchApp' | 'restartApp' | 'closeApp'; appId: string } | { type: 'installUpdate' };

export interface ActionResult {
  state: FocusState;
  intent?: FocusIntent;
}

/**
 * Obsługa Action z mostu. Strefa `tiles`: Left/Right po `appId` w obrębie aktywnej zakładki (na krańcu zostaje),
 * Up → `tabs`, OK (`press`) na kafelku `notRunning`/`background` daje Intent `launchApp`, a na `failed` otwiera AppMenu;
 * długie OK na `background`/`failed` też otwiera AppMenu (fokus na pozycji 0).
 * Strefa `tabs`: Left/Right zmieniają aktywną zakładkę (na krańcu zostaje), Down → zapamiętany kafelek
 * zakładki (pierwszy, gdy brak pamięci; nic, gdy zakładka pusta). Pozostałe Actions są bez skutku.
 * Update button (ticket 11.14): Up in `tabs` with an offer goes to the zone `update` (without an offer nothing happens); in `update`,
 * Down goes to `tabs` and OK (`press`) in `idle` and `failed` gives the Intent `installUpdate`; everything else does nothing.
 */
export function applyAction(
  state: FocusState,
  apps: readonly AppTile[],
  action: Action,
  update: UpdateSnapshot = NO_UPDATE,
): ActionResult {
  if (state.menu !== null) return applyMenuAction(state, state.menu, action);
  if (state.zone === 'update') return applyUpdateAction(state, action, update);
  const tiles = tilesOf(apps, state.activeTab);
  switch (action.kind) {
    case 'left':
    case 'right': {
      const step = action.kind === 'left' ? -1 : 1;
      if (state.zone === 'tabs') {
        const next = CATEGORIES[CATEGORIES.indexOf(state.activeTab) + step];
        return next ? { state: { ...state, activeTab: next } } : { state };
      }
      const index = tiles.findIndex((app) => app.appId === state.focusedAppId);
      const next = index < 0 ? tiles[0] : tiles[index + step];
      return next ? { state: focusTile(state, next) } : { state };
    }
    case 'up': {
      if (state.zone === 'tabs') return update.available ? { state: { ...state, zone: 'update' } } : { state };
      if (state.zone !== 'tiles') return { state };
      return { state: { ...state, zone: 'tabs', focusedAppId: null } };
    }
    case 'down': {
      if (state.zone !== 'tabs') return { state };
      const target = tiles.find((app) => app.appId === state.memory[state.activeTab]) ?? tiles[0];
      return target ? { state: focusTile(state, target) } : { state };
    }
    case 'ok': {
      if (state.zone !== 'tiles') return { state };
      const focused = tiles.find((app) => app.appId === state.focusedAppId);
      if (!focused) return { state };
      const openMenu = { state: { ...state, menu: { appId: focused.appId, item: 0 } } };
      if (action.phase === 'long') {
        return focused.state === 'background' || focused.state === 'failed' ? openMenu : { state };
      }
      if (action.phase !== 'press') return { state };
      if (focused.state === 'failed') return openMenu;
      if (focused.state === 'notRunning' || focused.state === 'background') {
        return { state, intent: { type: 'launchApp', appId: focused.appId } };
      }
      return { state };
    }
    default:
      return { state };
  }
}

/**
 * Focus on the update button: Down → `tabs` (the active tab), OK `press` in `idle` and `failed` → Intent `installUpdate`
 * (in `downloading` and `applying` OK is ignored, `long` does nothing). Left, Right, Back, Home and the rest: no change and no Intent.
 * An offer that went away is already `tabs` (`reconcileUpdate`), but without an offer OK sends nothing anyway.
 */
function applyUpdateAction(state: FocusState, action: Action, update: UpdateSnapshot): ActionResult {
  switch (action.kind) {
    case 'down':
      return { state: { ...state, zone: 'tabs' } };
    case 'ok':
      if (action.phase === 'press' && update.available && (update.phase === 'idle' || update.phase === 'failed')) {
        return { state, intent: { type: 'installUpdate' } };
      }
      return { state };
    default:
      return { state };
  }
}

/** Nawigacja w otwartym AppMenu: Up/Down między pozycjami (na krańcu zostaje), OK wykonuje, Back/Home zamykają. */
function applyMenuAction(state: FocusState, menu: NonNullable<FocusState['menu']>, action: Action): ActionResult {
  switch (action.kind) {
    case 'up':
    case 'down': {
      const item = Math.min(MENU_ITEMS.length - 1, Math.max(0, menu.item + (action.kind === 'up' ? -1 : 1)));
      return { state: { ...state, menu: { ...menu, item } } };
    }
    case 'ok': {
      if (action.phase !== 'press') return { state };
      return {
        state: { ...state, menu: null },
        intent: { type: MENU_ITEMS[menu.item]!.intent, appId: menu.appId },
      };
    }
    case 'back':
    case 'home':
      return action.phase === 'press' ? { state: { ...state, menu: null } } : { state };
    default:
      return { state };
  }
}
