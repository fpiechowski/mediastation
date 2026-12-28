// Czysta logika fokusu kafelków (AD-16): bez DOM i Reacta, żeby dała się testować w Vitest.
// Fokus kluczujemy `appId`, nigdy indeksem; stan jest efemeryczny i nie wraca do hosta.
import type { Action } from '../../contracts/generated/action';
import type { ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import type { ShellMoonlight } from '../../contracts/generated/shell-moonlight';
import type { GameResult } from '../../contracts/generated/game-result';
import type { ShellSettings } from '../../contracts/generated/shell-settings';
import type { ViewChanged } from '../../contracts/generated/view-changed';
import { failureSeq, isMissing } from './moonlightRows';
import { applyLearningAction, applyLearningClick, initialLearningNav, type LearningIntent, type LearningNav, type TrialButton } from './learningNav';
import {
  BLOCK_MS,
  computerAction,
  computerClick,
  openComputer,
  showState,
  updateComputer,
  type ComputerIntent,
  type ComputerNav,
  type ComputerTarget,
  type MenuItem,
} from './computerNav';
import {
  followHome,
  homeDialogChoice,
  homeDialogStep,
  initialHomeNav,
  isPinned,
  launchTile,
  movedItem,
  pinnedChoice,
  pinnedMenu,
  pinnedOk,
  type HomeIntent,
  type HomeNav,
  type PinnedTile,
} from './pinnedGame';
import { sessionBar } from './sessionBarRules';
import {
  applySettingsAction,
  applySettingsClick,
  closeSettings,
  initialSettingsNav,
  moonlightArrived,
  openSettings,
  type SettingIntent,
  type SettingsNav,
  type SettingsTarget,
} from './settingsNav';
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
   * Where the focus stands: in the tab row, on the tiles of the active tab, on the settings button in the header (`settings`, also while the
   * settings are open) or on the update button left of it (`update`). Only Left from `settings` with an offer leads to `update`; an offer,
   * a phase or a snapshot never moves the focus there by itself.
   */
  zone: 'tabs' | 'tiles' | 'update' | 'settings';
  /** The settings screens (AD-26); closed on the home screen. */
  settings: SettingsNav;
  /** The screen of the learning of the remote (AD-28); while it is on, it covers every screen and takes every Action. */
  learning: LearningNav;
  /** Aktywna zakładka (aktywuje się, gdy dostaje fokus). */
  activeTab: AppCategory;
  /** `appId` kafelka w fokusie; tylko w strefie `tiles`, w `tabs` (i do pierwszego `focusRequest`) `null`. */
  focusedAppId: string | null;
  /** `appId` ostatnio sfokusowanego kafelka każdej zakładki (nigdy indeks). */
  memory: Partial<Record<AppCategory, string>>;
  /** `seq` ostatnio zastosowanego `focusRequest`; każdy `seq` stosujemy dokładnie raz. */
  appliedSeq: number | null;
  /**
   * Otwarte AppMenu (efemeryczny stan nawigacji Shella, nie Intent): `appId` kafelka i pozycja w fokusie.
   * Gdy menu jest otwarte, fokus ma pozycja menu, a nie kafelek.
   */
  menu: { appId: string; item: MenuItem } | null;
  /** The request, the dialog and the error line of the tiles of pinned games. */
  home: HomeNav;
  /** The last `moonlight` message (AD-29): the computers and their games. */
  moonlight: ShellMoonlight | null;
  /** The open screen of a computer, or `null`. The home screen under it keeps its focus. */
  computer: ComputerNav | null;
  /** The game that the user chose last on the screen of each computer, by `hostId`; lives until the page reloads. */
  lastGames: Partial<Record<string, number>>;
  /** The number of the last request of a game (`launchGame`, `endGame`, `disconnectGame`), for its `requestId`, and of a pin (`changeId`). */
  lastRequest: number;
  /** The name of the game of the last session, for the line of a client that does not close. */
  sessionTitle: string | null;
}

/** The items of the menu of an app of the MVP, in order: „Uruchom ponownie”, „Zamknij”. */
export const MENU_ITEMS = [
  { id: 'restart', label: 'Uruchom ponownie', icon: 'restart_alt', intent: 'restartApp' },
  { id: 'close', label: 'Zamknij', icon: 'close', intent: 'closeApp' },
] as const;

/** The items of the menu of the tile, in order. */
export function tileMenu(app: AppTile): readonly MenuItem[] {
  return isPinned(app) ? pinnedMenu(app) : MENU_ITEMS.map((entry) => entry.id);
}

export const initialFocusState: FocusState = {
  zone: 'tiles',
  settings: initialSettingsNav,
  learning: initialLearningNav,
  activeTab: 'video',
  focusedAppId: null,
  memory: {},
  appliedSeq: null,
  menu: null,
  home: initialHomeNav,
  moonlight: null,
  computer: null,
  lastGames: {},
  lastRequest: 0,
  sessionTitle: null,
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
 * i jego zakładka. Nieznany `appId` zostawia fokus bez zmian (a `seq` i tak jest zużyty). With no tile at all, `default`
 * goes to the settings button. A new `seq` closes the menu, the settings and the screen of a computer; the end of the window that the screen or
 * the settings opened keeps them (AD-26). A request with `gameId` is the end of a game that ran in the foreground: the screen of its computer
 * opens again at that game, and the `moonlight` message of the same step sets its start focus (AD-30). OK waits 500 ms when the request takes
 * the focus from an open menu or dialog, or gives it to a pinned game.
 */
export function applyFocusRequest(state: FocusState, snapshot: ShellSnapshot, now = 0): FocusState {
  const request = snapshot.focusRequest;
  if (request === null || request.seq === state.appliedSeq) return state;
  if (keepsScreen(state, request.target)) return { ...state, menu: null, appliedSeq: request.seq };
  const interrupted = state.menu !== null || state.home.dialog !== null;
  // The dialog of the home screen goes with its menu; the request stays, so its late answer still counts on the home screen.
  state = { ...state, home: { ...state.home, dialog: null } };

  const target =
    request.target === DEFAULT_TARGET
      ? CATEGORIES.flatMap((category) => tilesOf(snapshot.apps, category))[0]
      : snapshot.apps.find((app) => app.appId === request.target);
  if (interrupted || (target !== undefined && isPinned(target))) state = blockHome(state, now);

  const closed: FocusState = { ...state, menu: null, computer: null, settings: closeSettings(state.settings) };
  const noTiles: FocusState = request.target === DEFAULT_TARGET ? { ...closed, zone: 'settings', focusedAppId: null } : closed;
  const next: FocusState = { ...(target ? focusTile(closed, target) : noTiles), appliedSeq: request.seq };
  const gameId = request.gameId ?? null;
  const computer = gameId === null ? undefined : next.moonlight?.computers.find((entry) => entry.hostId === request.target);
  if (gameId === null || computer === undefined) return next;
  const nav = openComputer(computer, gameId, isOutdated(next.moonlight), sessionBar(next.moonlight, computer.hostId));
  return { ...leaveHome(next), computer: { ...nav, entry: true }, lastGames: { ...next.lastGames, [computer.hostId]: gameId } };
}

/** The focus of the home screen moved without the user: OK and click wait 500 ms (AD-29). */
function blockHome(state: FocusState, now: number): FocusState {
  return { ...state, home: { ...state.home, blockedUntil: now + BLOCK_MS } };
}

/** The Home or the focus request that comes from the window that the open screen opened: `appId` is its entry. */
function keepsScreen(state: FocusState, appId: string | null | undefined): boolean {
  const opened = state.computer !== null ? state.computer.opened : state.settings.open ? state.settings.opened : null;
  if (opened === null || appId == null) return false;
  return appId === (opened === 'moonlight' ? state.moonlight?.moonlightAppId : state.moonlight?.linkAppId);
}

/** The computer of the open screen in the last `moonlight` message. */
export function shownComputer(state: FocusState): ShellMoonlight['computers'][number] | undefined {
  return state.moonlight?.computers.find((computer) => computer.hostId === state.computer?.hostId);
}

/** Whether the Moonlight program is older than the version that lists the games. */
const isOutdated = (moonlight: ShellMoonlight | null) => moonlight?.program?.state === 'outdated';

/** A `moonlight` message: the open screen follows its computer, and the Moonlight section its rows. A computer that is gone leaves the Game tab (AD-29). */
export function applyMoonlight(state: FocusState, moonlight: ShellMoonlight, apps: readonly AppTile[], now: number): FocusState {
  const next: FocusState = {
    ...state,
    moonlight,
    settings: moonlightArrived(state.settings, state.moonlight, moonlight, now),
    sessionTitle: moonlight.session ? (moonlight.session.title ?? null) : state.sessionTitle,
  };
  if (next.computer === null) return next;
  const computer = shownComputer(next);
  if (computer === undefined) return reconcileTiles({ ...next, computer: null, activeTab: 'game' }, apps, now);
  return { ...next, computer: updateComputer(next.computer, computer, now, isOutdated(moonlight), sessionBar(moonlight, computer.hostId)) };
}

/**
 * The answer to a request of the open screen (AD-30): a computer that is off or unpaired turns the grid into its message, a client or a game
 * that does not close gives the line under the name, and another game on the computer opens its dialog. Every other answer shows through the
 * `moonlight` message. On the home screen the same answers concern the tile of a pinned game (`homeResult`).
 */
export function applyGameResult(state: FocusState, result: GameResult, now: number): FocusState {
  const nav = state.computer;
  if (nav === null) return homeResult(state, result, now);
  const clientFailed: ComputerNav['closeFailed'] = { kind: 'client', title: state.sessionTitle };
  if (nav.disconnecting === result.requestId) {
    const closeFailed = result.errorCode === 'appCloseFailed' ? clientFailed : nav.closeFailed;
    return { ...state, computer: { ...nav, disconnecting: null, closeFailed } };
  }
  if (nav.requested !== result.requestId) return state;
  const done: ComputerNav = { ...nav, requested: null, requestedGame: null };
  const computer = shownComputer(state);
  if ((result.errorCode === 'computerOff' || result.errorCode === 'computerUnpaired') && computer !== undefined) {
    return { ...state, computer: showState(done, computer, now, isOutdated(state.moonlight)) };
  }
  if (result.errorCode === 'appCloseFailed') return { ...state, computer: { ...done, closeFailed: clientFailed } };
  if (result.errorCode === 'endFailed') return { ...state, computer: { ...done, closeFailed: { kind: 'game' } } };
  // The dialog opens without an OK of the user, so OK and click wait 500 ms.
  if (result.conflict && nav.requestedGame !== null) {
    const dialog: ComputerNav['dialog'] = { kind: 'otherGame', running: result.conflict, gameId: nav.requestedGame, focus: 'back' };
    return { ...state, computer: { ...done, menu: null, dialog, blockedUntil: now + BLOCK_MS } };
  }
  return { ...state, computer: done };
}

/**
 * The answer to the request of a tile: a computer that is off or unpaired opens its screen with the message, a client or a game that does not
 * close gives the line under the tile, and another game on the computer opens its dialog. Every other answer shows through the snapshot.
 */
function homeResult(state: FocusState, result: GameResult, now: number): FocusState {
  const { requested } = state.home;
  if (requested?.requestId !== result.requestId || state.settings.open || state.learning.screen !== null) return state;
  const done: FocusState = { ...state, home: { ...state.home, requested: null } };
  const { appId, hostId, gameId } = requested;
  if (result.errorCode === 'computerOff' || result.errorCode === 'computerUnpaired') {
    const computer = done.moonlight?.computers.find((entry) => entry.hostId === hostId);
    if (computer === undefined) return done;
    const bar = sessionBar(done.moonlight, hostId);
    const nav = showState(openComputer(computer, gameId ?? undefined, isOutdated(done.moonlight), bar), computer, now, isOutdated(done.moonlight));
    // The screen opens without an OK of the user, so OK and click wait 500 ms.
    return { ...leaveHome(done), computer: { ...nav, blockedUntil: now + BLOCK_MS } };
  }
  if (result.errorCode === 'appCloseFailed' || result.errorCode === 'endFailed') {
    const kind = result.errorCode === 'endFailed' ? 'game' : 'client';
    return { ...done, home: { ...done.home, error: { appId, hostId, kind } } };
  }
  if (result.conflict && gameId !== null) {
    const dialog: HomeNav['dialog'] = { kind: 'otherGame', running: result.conflict, gameId, focus: 'back', appId, hostId };
    return { ...done, menu: null, home: { ...done.home, dialog, blockedUntil: now + BLOCK_MS } };
  }
  return done;
}

/** Another screen opens over the home screen: a later answer to a tile opens no dialog and no screen. */
function leaveHome(state: FocusState): FocusState {
  return { ...state, menu: null, home: { ...state.home, requested: null, dialog: null } };
}

/**
 * The Intent of a tile gets its `requestId` or `changeId`. Core refuses every request while a start or an end waits, and a second disconnect, as
 * busy, so the answer that counts stays the earlier one. It takes a start or an end while a disconnect waits, so that one replaces the disconnect.
 */
function atHome(state: FocusState, intent: HomeIntent, appId: string): ActionResult {
  const lastRequest = state.lastRequest + 1;
  if (intent.type === 'changeSetting') {
    return { state: { ...state, lastRequest }, intent: { ...intent, changeId: `m${lastRequest}` } };
  }
  const requestId = `g${lastRequest}`;
  const gameId = intent.type === 'disconnectGame' ? null : intent.gameId;
  // Only a disconnect has no game.
  const keep = state.home.requested !== null && (state.home.requested.gameId !== null || intent.type === 'disconnectGame');
  const requested = keep ? state.home.requested : { requestId, appId, hostId: intent.hostId, gameId };
  const error = state.home.error?.appId === appId ? null : state.home.error;
  return { state: { ...state, lastRequest, home: { ...state.home, requested, error } }, intent: { ...intent, requestId } };
}

/** An Action on the screen of a computer: Back and Home leave it, except the Back of a dialog and the Home from the window that this screen opened. */
function applyScreenAction(state: FocusState, nav: ComputerNav, apps: readonly AppTile[], action: Action, now: number): ActionResult {
  if ((action.kind === 'back' && nav.dialog === null && nav.menu === null) || action.kind === 'home') {
    if (action.phase !== 'press' || (action.kind === 'home' && keepsScreen(state, action.fromAppId))) return { state };
    return { state: reconcileTiles({ ...state, computer: null }, apps, now) };
  }
  const computer = shownComputer(state);
  if (computer === undefined) return { state };
  const step = computerAction(nav, computer, action, now, sessionBar(state.moonlight, nav.hostId));
  return atComputer(state, step.nav, step.intent);
}

/**
 * The new state of the screen; a cover that the user moved to is the last chosen game of the computer. An OK that opens the Moonlight window,
 * starts a game, ends it or disconnects it remembers the last failure, so only a newer one shows its line. A request of a game gets its `requestId` here.
 */
function atComputer(state: FocusState, next: ComputerNav, intent: ComputerIntent | undefined): ActionResult {
  let lastRequest = state.lastRequest;
  let sent: FocusIntent | undefined;
  let nav = next;
  switch (intent?.type) {
    case 'launchGame':
    case 'endGame':
      sent = { ...intent, requestId: `g${++lastRequest}` };
      nav = { ...nav, failedAfter: failureSeq(state.moonlight) };
      // A second OK before the answer is refused as busy; the answer that counts stays the one of the first request.
      if (nav.requested === null) nav = { ...nav, requested: sent.requestId, requestedGame: intent.gameId };
      break;
    case 'disconnectGame':
      sent = { ...intent, requestId: `g${++lastRequest}` };
      // As for a launch: a second press gets "busy", so the failure that counts is the one of the first request.
      if (nav.disconnecting === null) nav = { ...nav, disconnecting: sent.requestId };
      nav = { ...nav, failedAfter: failureSeq(state.moonlight) };
      break;
    case 'openMoonlight':
      sent = intent;
      nav = { ...nav, failedAfter: failureSeq(state.moonlight) };
      break;
    case 'changeSetting':
      sent = { ...intent, changeId: `m${++lastRequest}` };
      break;
    default:
      sent = intent;
  }
  const moved = nav.gameId !== null && nav.gameId !== state.computer?.gameId;
  const lastGames = moved ? { ...state.lastGames, [nav.hostId]: nav.gameId! } : state.lastGames;
  return { state: { ...state, computer: nav, lastGames, lastRequest }, intent: sent };
}

/** The focused tile left the snapshot (hidden or unpinned): the first tile of the tab, and OK waits, or the tab row when the tab is empty. */
function reconcileTiles(state: FocusState, apps: readonly AppTile[], now: number): FocusState {
  if (state.zone !== 'tiles' || state.focusedAppId === null || apps.some((app) => app.appId === state.focusedAppId)) return state;
  const first = tilesOf(apps, state.activeTab)[0];
  return first ? blockHome(focusTile(state, first), now) : { ...state, zone: 'tabs', focusedAppId: null };
}

/**
 * Samozamknięcie AppMenu: menu aplikacji z MVP żyje tylko w `background`/`failed`, menu przypiętej gry w każdym stanie. Menu znika, gdy kafelka
 * nie ma, gdy jakakolwiek aplikacja jest na pierwszym planie oraz gdy nad ekranem głównym stoi klawiatura ekranowa (`shellOsk`): jedyny fokus
 * ma wtedy klawiatura (AD-8, „Klawiatura bez pola”). A focused item of a pinned game that left the menu gives the focus to "Disconnect", else to
 * the first one, and OK waits.
 */
export function reconcileMenu(state: FocusState, apps: readonly AppTile[], shellOsk: boolean, now = 0): FocusState {
  const { menu } = state;
  if (menu === null) return state;
  const menuApp = apps.find((app) => app.appId === menu.appId);
  const open =
    !shellOsk &&
    menuApp !== undefined &&
    (isPinned(menuApp) || menuApp.state === 'background' || menuApp.state === 'failed') &&
    !apps.some((app) => app.state === 'foreground');
  if (!open) return { ...state, menu: null };
  const item = movedItem(tileMenu(menuApp), menu.item);
  return item === null ? state : { ...state, menu: { ...menu, item }, home: { ...state.home, blockedUntil: now + BLOCK_MS } };
}

/**
 * Snapshot → fokus: najpierw samozamknięcie menu i znikający kafelek, potem `focusRequest`. Przy `shellOsk` stan fokusu (strefa, zakładka,
 * kafelek, pamięć) zostaje nietknięty: Shell tylko go nie rysuje, więc po zamknięciu klawiatury fokus stoi na tym samym elemencie.
 */
export function applySnapshot(state: FocusState, snapshot: ShellSnapshot, now = 0): FocusState {
  const menu = reconcileMenu(state, snapshot.apps, snapshot.shellOsk, now);
  const home = followHome(menu.home, snapshot.apps, now);
  const reconciled = reconcileTiles(home === menu.home ? menu : { ...menu, home }, snapshot.apps, now);
  return applyFocusRequest(reconcileUpdate(reconciled, snapshot.update), snapshot, now);
}

/** The offer is gone (`available: false`) while the focus stood on the button: the focus goes to the settings button. */
export function reconcileUpdate(state: FocusState, update: UpdateSnapshot): FocusState {
  return state.zone === 'update' && !update.available ? { ...state, zone: 'settings' } : state;
}

/**
 * What the Shell draws now, for `viewChanged` (AD-26): the screen of a computer, the settings, or the home screen with its tab. The Moonlight
 * section with its list of computers has its own view (AD-29, "Widok sekcji"), and the games of a computer in "Add a tile" are the view of its
 * screen, so Core reads them.
 */
export function viewOf(state: FocusState): ViewChanged {
  if (state.computer !== null) return { view: 'computer', hostId: state.computer.hostId };
  const { open, section, view } = state.settings;
  if (!open) return { view: 'home', tab: state.activeTab };
  if (view === 'games' && state.settings.gamePick !== null) return { view: 'computer', hostId: state.settings.gamePick.hostId };
  return section === 'moonlight' && (view === 'list' || view === 'pane') && !isMissing(state.moonlight) ? { view: 'moonlightSection' } : { view: 'settings' };
}

/** Intent do wysłania przez most. */
export type FocusIntent =
  | { type: 'launchApp' | 'restartApp' | 'closeApp'; appId: string }
  | { type: 'installUpdate' }
  | Exclude<ComputerIntent, { type: 'launchGame' | 'endGame' | 'disconnectGame' | 'changeSetting' }>
  | (Extract<ComputerIntent, { type: 'launchGame' | 'endGame' | 'disconnectGame' }> & { requestId: string })
  | SettingIntent
  | LearningIntent;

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
 * Header: Up in `tabs` goes to the settings button. On it, OK (`press`) opens the settings, Down goes to `tabs` and Left goes to the
 * update button when there is an offer. On the update button (ticket 11.14), Right goes to the settings button, Down goes to `tabs` and
 * OK (`press`) in `idle` and `failed` gives the Intent `installUpdate`. While the settings are open, `settingsNav` takes every Action.
 * While the learning screen is on, `learningNav` takes every Action.
 * OK (`press`) on the tile of a computer opens its screen, when `moonlight` has it; while it is open, `computerNav` takes every Action but Back
 * and Home. The tile of a pinned game follows `pinnedGame.ts`: its OK depends on its state, long OK always opens its menu, and its dialog takes
 * every Action. Home from a game puts the focus on the tile that Core names in `fromAppId` (AD-26). `now` is the clock of the 500 ms rule.
 */
export function applyAction(
  state: FocusState,
  apps: readonly AppTile[],
  action: Action,
  update: UpdateSnapshot = NO_UPDATE,
  values: ShellSettings | null = null,
  now = 0,
): ActionResult {
  const step = screenAction(state, apps, action, update, values, now);
  // The user moved the focus of the home screen, so OK no longer waits.
  const moved = step.state.zone !== state.zone || step.state.focusedAppId !== state.focusedAppId;
  if (moved && (action.kind === 'left' || action.kind === 'right' || action.kind === 'up' || action.kind === 'down')) {
    return { ...step, state: { ...step.state, home: { ...step.state.home, blockedUntil: 0 } } };
  }
  if (action.kind !== 'home' || action.phase !== 'press') return step;
  const { computer, settings, learning } = step.state;
  if (computer !== null || settings.open || learning.screen !== null) return step;
  const tile = apps.find((app) => app.appId === action.fromAppId && (isPinned(app) || app.computer !== null));
  return tile === undefined ? step : { ...step, state: focusTile(step.state, tile) };
}

/** An Action on the screen that is open now. */
function screenAction(
  state: FocusState,
  apps: readonly AppTile[],
  action: Action,
  update: UpdateSnapshot,
  values: ShellSettings | null,
  now: number,
): ActionResult {
  if (state.learning.screen !== null) {
    const step = applyLearningAction(state.learning, action);
    return { state: { ...state, learning: step.nav }, intent: step.intent };
  }
  if (state.computer !== null) return applyScreenAction(state, state.computer, apps, action, now);
  if (state.settings.open) {
    if (action.kind === 'home' && keepsScreen(state, action.fromAppId)) return { state };
    const step = applySettingsAction(state.settings, action, values, [...apps], state.moonlight, now);
    return { state: { ...state, settings: step.nav }, intent: step.intent };
  }
  if (state.home.dialog !== null) return applyDialogAction(state, state.home.dialog, apps, action, now);
  if (state.menu !== null) return applyMenuAction(state, state.menu, apps, action, now);
  // Something moved under the focus: a tile, a menu or a dialog left the screen without an OK of the user (AD-29).
  if (action.kind === 'ok' && now < state.home.blockedUntil) return { state };
  if (state.zone === 'update') return applyUpdateAction(state, action, update);
  if (state.zone === 'settings') return applyHeaderAction(state, action, update);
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
      if (state.zone === 'tabs') return { state: { ...state, zone: 'settings' } };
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
      // The tile of a computer opens its screen; long OK has no menu (AD-29).
      if (focused.computer !== null) {
        const computer = state.moonlight?.computers.find((entry) => entry.hostId === focused.appId);
        // With no Moonlight the tile of a computer does nothing.
        if (action.phase !== 'press' || computer === undefined || focused.state === 'unavailable') return { state };
        const bar = sessionBar(state.moonlight, computer.hostId);
        const nav = openComputer(computer, state.lastGames[computer.hostId], isOutdated(state.moonlight), bar);
        return { state: { ...leaveHome(state), computer: nav } };
      }
      if (isPinned(focused)) return applyPinnedOk(state, focused, action);
      const openMenu: ActionResult = { state: { ...state, menu: { appId: focused.appId, item: 'restart' } } };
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
 * OK on the tile of a pinned game: long OK opens its menu; OK starts the game or returns to it, opens the screen of a computer that is off or
 * unpaired, or opens the menu of a failed game. The line of an earlier failure goes.
 */
function applyPinnedOk(state: FocusState, app: PinnedTile, action: Action): ActionResult {
  if (action.phase !== 'press' && action.phase !== 'long') return { state };
  const error = state.home.error?.appId === app.appId ? null : state.home.error;
  const cleared: FocusState = { ...state, home: { ...state.home, error } };
  const openMenu: ActionResult = { state: { ...cleared, menu: { appId: app.appId, item: pinnedMenu(app)[0]! } } };
  if (action.phase === 'long') return openMenu;
  switch (pinnedOk(app)) {
    case 'menu':
      return openMenu;
    case 'start':
      return atHome(cleared, launchTile(app), app.appId);
    case 'computer': {
      const { hostId, gameId } = app.pinnedGame;
      const computer = cleared.moonlight?.computers.find((entry) => entry.hostId === hostId);
      if (computer === undefined) return { state: cleared };
      const nav = openComputer(computer, gameId, isOutdated(cleared.moonlight), sessionBar(cleared.moonlight, hostId));
      return { state: { ...leaveHome(cleared), computer: nav } };
    }
    default:
      return { state: cleared };
  }
}

/** An Action under the dialog of the home screen. */
function applyDialogAction(state: FocusState, dialog: NonNullable<HomeNav['dialog']>, apps: readonly AppTile[], action: Action, now: number): ActionResult {
  if (action.kind === 'ok' && now < state.home.blockedUntil) return { state };
  const step = homeDialogStep(dialog, action);
  const next: FocusState = { ...state, home: { ...state.home, dialog: step.dialog } };
  const intent = step.choice === undefined ? null : homeDialogChoice(dialog, step.choice, apps);
  // "Back to the running game" is a request of the tile of that game, when it has one.
  const appId = (intent?.type === 'launchGame' ? intent.appId : undefined) ?? dialog.appId;
  return intent === null ? { state: next } : atHome(next, intent, appId);
}

/** Focus on the settings button: see `applyAction`. */
function applyHeaderAction(state: FocusState, action: Action, update: UpdateSnapshot): ActionResult {
  switch (action.kind) {
    case 'down':
      return { state: { ...state, zone: 'tabs' } };
    case 'left':
      return { state: update.available ? { ...state, zone: 'update' } : state };
    case 'ok':
      return { state: action.phase === 'press' ? { ...leaveHome(state), settings: openSettings(state.settings) } : state };
    default:
      return { state };
  }
}

/** An element that a click can hit, on the home screen or in the settings. */
export type ClickTarget =
  | { kind: 'settingsButton' }
  | { kind: 'update' }
  | { kind: 'tab'; category: AppCategory }
  | { kind: 'tile'; appId: string }
  | { kind: 'trialButton'; button: TrialButton }
  | ComputerTarget
  | SettingsTarget;

const PRESS: Action = { kind: 'ok', phase: 'press', source: 'keyboard', tsMono: 0 };

const SETTINGS_TARGETS: Record<SettingsTarget['kind'], true> = {
  section: true,
  row: true,
  switch: true,
  name: true,
  order: true,
  tileTab: true,
  remove: true,
  userName: true,
  dialogButton: true,
  language: true,
  autostart: true,
  languageOption: true,
  addTile: true,
  moonlightRow: true,
  moonlightOpen: true,
  websiteKind: true,
  programKind: true,
  moonlightGameKind: true,
  gameComputerRow: true,
  gameRow: true,
  unpin: true,
  programRow: true,
  program: true,
  formRow: true,
  address: true,
  knownOption: true,
  tabOption: true,
  remoteRow: true,
};

function isSettingsTarget(target: ClickTarget): target is SettingsTarget {
  return Object.hasOwn(SETTINGS_TARGETS, target.kind);
}

/**
 * A left click (AD-26): the focus goes to the element, and then the same OK `press` as from the remote. An element under the menu or the
 * dialog gets nothing. A click beside the open menu closes it as Back does (UX-24). With the on-screen keyboard over the Shell nothing gets a
 * click: the keyboard has the only focus.
 */
export function applyClick(
  state: FocusState,
  apps: readonly AppTile[],
  target: ClickTarget,
  update: UpdateSnapshot = NO_UPDATE,
  values: ShellSettings | null = null,
  shellOsk = false,
  now = 0,
): ActionResult {
  if (shellOsk) return { state };
  if (target.kind === 'trialButton') {
    const step = applyLearningClick(state.learning, target.button);
    return { state: { ...state, learning: step.nav }, intent: step.intent };
  }
  // A click of a screen under the learning screen is late.
  if (state.learning.screen !== null) return { state };
  // The dialog of the home screen takes only the clicks on its options.
  const dialog = state.computer === null && !state.settings.open ? state.home.dialog : null;
  if (dialog !== null) {
    if (target.kind !== 'gameDialog' || now < state.home.blockedUntil) return { state };
    return applyDialogAction(state, { ...dialog, focus: target.option }, apps, PRESS, now);
  }
  const computerTarget =
    target.kind === 'game' ||
    target.kind === 'computerButton' ||
    target.kind === 'barButton' ||
    target.kind === 'gameDialog' ||
    (state.computer !== null && (target.kind === 'menuItem' || target.kind === 'menuBackdrop'));
  if (computerTarget) {
    // Without the screen these targets are late and do nothing.
    const computer = shownComputer(state);
    if (state.computer === null || computer === undefined) return { state };
    const step = computerClick(state.computer, computer, target, now, sessionBar(state.moonlight, computer.hostId));
    return atComputer(state, step.nav, step.intent);
  }
  if (state.computer !== null) return { state };
  if (isSettingsTarget(target)) {
    const step = applySettingsClick(state.settings, target, values, [...apps], state.moonlight, now);
    return { state: { ...state, settings: step.nav }, intent: step.intent };
  }
  // The open menu takes only its items and the area beside it; without the menu these two targets are late and do nothing.
  if (state.settings.open || (state.menu !== null) !== (target.kind === 'menuItem' || target.kind === 'menuBackdrop')) return { state };
  switch (target.kind) {
    case 'menuBackdrop':
      return { state: { ...state, menu: null } };
    case 'menuItem': {
      const app = apps.find((entry) => entry.appId === state.menu!.appId);
      if (now < state.home.blockedUntil || app === undefined || !tileMenu(app).includes(target.item)) return { state };
      return applyAction({ ...state, menu: { ...state.menu!, item: target.item } }, apps, PRESS, update, values, now);
    }
    case 'settingsButton':
      return applyAction({ ...state, zone: 'settings', focusedAppId: null }, apps, PRESS, update, values, now);
    case 'update':
      return update.available ? applyAction({ ...state, zone: 'update', focusedAppId: null }, apps, PRESS, update, values, now) : { state };
    case 'tab':
      return { state: { ...state, zone: 'tabs', activeTab: target.category, focusedAppId: null } };
    case 'tile': {
      const tile = apps.find((app) => app.appId === target.appId);
      return tile ? applyAction(focusTile(state, tile), apps, PRESS, update, values, now) : { state };
    }
  }
}

/**
 * Focus on the update button: Down → `tabs` (the active tab), Right → the settings button, OK `press` in `idle` and `failed` → Intent
 * `installUpdate` (in `downloading` and `applying` OK is ignored, `long` does nothing). Left, Back, Home and the rest: no change and no Intent.
 * An offer that went away is already `settings` (`reconcileUpdate`), but without an offer OK sends nothing anyway.
 */
function applyUpdateAction(state: FocusState, action: Action, update: UpdateSnapshot): ActionResult {
  switch (action.kind) {
    case 'down':
      return { state: { ...state, zone: 'tabs' } };
    case 'right':
      return { state: { ...state, zone: 'settings' } };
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
function applyMenuAction(
  state: FocusState,
  menu: NonNullable<FocusState['menu']>,
  apps: readonly AppTile[],
  action: Action,
  now: number,
): ActionResult {
  const app = apps.find((entry) => entry.appId === menu.appId);
  switch (action.kind) {
    case 'up':
    case 'down': {
      const items = app === undefined ? [] : tileMenu(app);
      const item = items[items.indexOf(menu.item) + (action.kind === 'up' ? -1 : 1)];
      return { state: item === undefined ? state : { ...state, menu: { ...menu, item } } };
    }
    case 'ok': {
      if (action.phase !== 'press' || now < state.home.blockedUntil) return { state };
      const closed: FocusState = { ...state, menu: null };
      if (app !== undefined && isPinned(app)) {
        const choice = pinnedChoice(app, menu.item);
        if (choice === null) return { state: closed };
        if ('dialog' in choice) return { state: { ...closed, home: { ...closed.home, dialog: choice.dialog } } };
        return atHome(closed, choice.intent, app.appId);
      }
      const entry = MENU_ITEMS.find((candidate) => candidate.id === menu.item);
      return { state: closed, intent: entry && { type: entry.intent, appId: menu.appId } };
    }
    case 'back':
    case 'home':
      return action.phase === 'press' ? { state: { ...state, menu: null } } : { state };
    default:
      return { state };
  }
}
