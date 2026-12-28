// The WebView2 postMessage bridge with the envelope { v, type, payload } (AD-16).
// UI → host: `ready` after the start and the Intents (`launchApp` …, `changeSetting`, `openTextField` …). Host → UI: `snapshot` with the full
// state (an older `rev` is dropped), `learning` with the screen of the learning of the remote (an older `rev` is dropped, AD-28),
// `action` (a logical key of the remote or the keyboard, in the shell mode only), `settings` with the values
// of the settings (an older `rev` is dropped), `settingResult`, the program list (`programs`, AD-26), the computers of Moonlight with their games
// (`moonlight`, an older `rev` is dropped, AD-29), the answer to `launchGame` (`gameResult`, AD-30) and the messages of a text field
// (`textOpen` …, AD-27).
// The guard also checks `apps[]` and `focusRequest`, because the UI keys the focus by `appId`, not by index.
import type { Action } from '../../contracts/generated/action';
import type { ChangeSetting } from '../../contracts/generated/change-setting';
import type { SettingErrorCode, SettingResult } from '../../contracts/generated/setting-result';
import type { AutostartProblem, ClockFormat, SettingsLanguage, SettingsTileKind, ShellSettings, UiLanguage } from '../../contracts/generated/shell-settings';
import type { CloseApp } from '../../contracts/generated/close-app';
import type { InstallUpdate } from '../../contracts/generated/install-update';
import type { CancelText } from '../../contracts/generated/cancel-text';
import type { CommitText } from '../../contracts/generated/commit-text';
import type { OpenTextField, OskTextField } from '../../contracts/generated/open-text-field';
import type { TextCloseReason } from '../../contracts/generated/text-close';
import type { TextTyped } from '../../contracts/generated/text-typed';
import type { FocusIntent } from './focus';
import type { LaunchApp } from '../../contracts/generated/launch-app';
import type { RestartApp } from '../../contracts/generated/restart-app';
import type { ConfigRecovery } from '../../contracts/generated/config-recovery';
import type {
  AppType,
  ComputerState,
  ConfigRecoveryAction,
  ImageHost,
  ShellSnapshot,
  UnavailableReason,
  UpdatePhase,
} from '../../contracts/generated/shell-snapshot';
import type { ViewChanged } from '../../contracts/generated/view-changed';
import type { ShellPrograms } from '../../contracts/generated/shell-programs';
import type { RequestPrograms } from '../../contracts/generated/request-programs';
import type { ComputerListState, MoonlightProgramState, OpenFailureReason, SessionOutcome, ShellMoonlight } from '../../contracts/generated/shell-moonlight';
import type { GameAction, GameErrorCode, GameResult } from '../../contracts/generated/game-result';
import type { LaunchGame } from '../../contracts/generated/launch-game';
import type { EndGame } from '../../contracts/generated/end-game';
import type { DisconnectGame } from '../../contracts/generated/disconnect-game';
import type { LearningNoteKind, LearningResult, LearningStage, ShellLearning } from '../../contracts/generated/shell-learning';
import type { StartLearning } from '../../contracts/generated/start-learning';
import type { DecideLearning } from '../../contracts/generated/decide-learning';
import type { RefreshHosts } from '../../contracts/generated/refresh-hosts';
import type { OpenLink } from '../../contracts/generated/open-link';
import type { OpenMoonlight } from '../../contracts/generated/open-moonlight';
import type { TextMessage } from './settingsNav';

export const PROTOCOL_VERSION = 1;

export interface Envelope<TPayload> {
  v: number;
  type: string;
  payload: TPayload;
}

type MessageListener = (event: MessageEvent<unknown>) => void;

interface WebViewBridge {
  postMessage(message: unknown): void;
  addEventListener(type: 'message', listener: MessageListener): void;
  removeEventListener(type: 'message', listener: MessageListener): void;
}

declare global {
  interface Window {
    chrome?: { webview?: WebViewBridge };
  }
}

function isEnvelope(value: unknown): value is Envelope<unknown> {
  if (typeof value !== 'object' || value === null) return false;
  const e = value as Record<string, unknown>;
  return typeof e.v === 'number' && typeof e.type === 'string' && 'payload' in e;
}

// Rekord po kluczach typu z generated: nowy `AppType` bez wpisu tutaj nie przejdzie typechecku.
const APP_TYPES: Record<AppType, true> = { web: true, moonlight: true, native: true, website: true };
const UNAVAILABLE_REASONS: Record<UnavailableReason, true> = { programMissing: true, edgeMissing: true, moonlightMissing: true, hostMissing: true };

const IMAGE_HOSTS: Record<ImageHost, true> = { icons: true, images: true };
const COMPUTER_STATES: Record<ComputerState, true> = { checking: true, on: true, off: true, unpaired: true };

function isImageRef(value: unknown): boolean {
  if (value === null) return true;
  if (typeof value !== 'object') return false;
  const image = value as Record<string, unknown>;
  return typeof image.host === 'string' && Object.hasOwn(IMAGE_HOSTS, image.host) && typeof image.file === 'string';
}

function isComputer(value: unknown): boolean {
  if (value === null) return true;
  if (typeof value !== 'object') return false;
  const computer = value as Record<string, unknown>;
  if (typeof computer.state !== 'string' || !Object.hasOwn(COMPUTER_STATES, computer.state)) return false;
  const game = computer.game as Record<string, unknown> | null;
  if (game !== null && !(typeof game === 'object' && (game.title === null || typeof game.title === 'string'))) return false;
  const session = computer.session as Record<string, unknown> | null | undefined;
  return session == null || (typeof session === 'object' && isOptionalString(session.title) && typeof session.gameEnded === 'boolean');
}

function isPinnedGame(value: unknown): boolean {
  if (value === null) return true;
  if (typeof value !== 'object') return false;
  const game = value as Record<string, unknown>;
  return (
    typeof game.hostId === 'string' &&
    typeof game.gameId === 'number' &&
    typeof game.computer === 'string' &&
    Object.hasOwn(COMPUTER_STATES, game.computer) &&
    typeof game.running === 'boolean' &&
    typeof game.gameEnded === 'boolean'
  );
}

function isAppSnapshot(value: unknown): boolean {
  if (typeof value !== 'object' || value === null) return false;
  const app = value as Record<string, unknown>;
  return (
    typeof app.appId === 'string' &&
    typeof app.category === 'string' &&
    typeof app.state === 'string' &&
    typeof app.title === 'string' &&
    isImageRef(app.icon) &&
    typeof app.type === 'string' &&
    Object.hasOwn(APP_TYPES, app.type) &&
    (app.contentTitle === null || typeof app.contentTitle === 'string') &&
    (app.unavailableReason === null ||
      (typeof app.unavailableReason === 'string' && Object.hasOwn(UNAVAILABLE_REASONS, app.unavailableReason))) &&
    isComputer(app.computer) &&
    (app.otherGameTitle === null || typeof app.otherGameTitle === 'string') &&
    isPinnedGame(app.pinnedGame)
  );
}

function isFocusRequest(value: unknown): boolean {
  if (typeof value !== 'object' || value === null) return false;
  const focus = value as Record<string, unknown>;
  return typeof focus.target === 'string' && typeof focus.seq === 'number' && (focus.gameId == null || typeof focus.gameId === 'number');
}

// Rekord po kluczach typu z generated, jak ACTION_KINDS: nowa faza w C# nie przejdzie typechecku, zamiast po cichu odrzucać każdy snapshot.
const UPDATE_PHASES: Record<UpdatePhase, true> = { idle: true, downloading: true, applying: true, failed: true };

function isUpdateSnapshot(value: unknown): boolean {
  if (typeof value !== 'object' || value === null) return false;
  const update = value as Record<string, unknown>;
  return (
    typeof update.available === 'boolean' &&
    (update.version === null || typeof update.version === 'string') &&
    typeof update.phase === 'string' &&
    Object.hasOwn(UPDATE_PHASES, update.phase)
  );
}

const LANGUAGE_IDS: Record<SettingsLanguage, true> = { pl: true, en: true };
const RECOVERY_ACTIONS: Record<ConfigRecoveryAction, true> = { restore: true, startOver: true, retry: true };

function isConfigRecovery(value: unknown): boolean {
  if (value === null) return true;
  if (typeof value !== 'object') return false;
  const recovery = value as Record<string, unknown>;
  return (
    typeof recovery.language === 'string' &&
    Object.hasOwn(LANGUAGE_IDS, recovery.language) &&
    typeof recovery.folder === 'string' &&
    typeof recovery.firstAction === 'string' &&
    Object.hasOwn(RECOVERY_ACTIONS, recovery.firstAction) &&
    typeof recovery.restarting === 'boolean'
  );
}

function isSnapshot(value: unknown): value is ShellSnapshot {
  if (typeof value !== 'object' || value === null) return false;
  const s = value as Record<string, unknown>;
  return (
    typeof s.rev === 'number' &&
    typeof s.screen === 'string' &&
    Array.isArray(s.configErrors) &&
    Array.isArray(s.apps) &&
    s.apps.every(isAppSnapshot) &&
    (s.focusRequest === null || isFocusRequest(s.focusRequest)) &&
    typeof s.shellOsk === 'boolean' &&
    typeof s.userName === 'string' &&
    typeof s.computersUnreadable === 'boolean' &&
    isUpdateSnapshot(s.update) &&
    isConfigRecovery(s.configRecovery)
  );
}

// Rekordy po kluczach typu z generated: rozjazd z kontraktem nie przejdzie typechecku.
const ACTION_KINDS: Record<Action['kind'], true> = {
  up: true,
  down: true,
  left: true,
  right: true,
  ok: true,
  back: true,
  home: true,
  keyboard: true,
};
const ACTION_PHASES: Record<Action['phase'], true> = { press: true, repeat: true, long: true };

function isAction(value: unknown): value is Action {
  if (typeof value !== 'object' || value === null) return false;
  const a = value as Record<string, unknown>;
  return (
    typeof a.kind === 'string' &&
    Object.hasOwn(ACTION_KINDS, a.kind) &&
    typeof a.phase === 'string' &&
    Object.hasOwn(ACTION_PHASES, a.phase) &&
    typeof a.source === 'string' &&
    typeof a.tsMono === 'number' &&
    isOptionalString(a.fromAppId)
  );
}

const LANGUAGES: Record<SettingsLanguage, true> = { pl: true, en: true };
const LANGUAGE_CHOICES: Record<UiLanguage, true> = { auto: true, pl: true, en: true };
const CLOCK_FORMATS: Record<ClockFormat, true> = { h24: true, h12: true };
const AUTOSTART_PROBLEMS: Record<AutostartProblem, true> = { taskUnavailable: true, unreadable: true, changeRefused: true };
const TILE_KINDS: Record<SettingsTileKind, true> = { service: true, program: true, moonlightApp: true, moonlightGame: true, website: true, computer: true, pinnedGame: true };
const ERROR_CODES: Record<SettingErrorCode, true> = {
  preferencesWriteFailed: true,
  appCloseFailed: true,
  unknownTile: true,
  textTooLong: true,
  autostartFailed: true,
  invalidAddress: true,
  unknownProgram: true,
  notMoonlight: true,
};
const TEXT_FIELDS: Record<OskTextField, true> = { userName: true, tileTitle: true, siteAddress: true };
const CLOSE_REASONS: Record<TextCloseReason, true> = { accepted: true, cancelled: true };

function isSettingsTile(value: unknown): boolean {
  if (typeof value !== 'object' || value === null) return false;
  const tile = value as Record<string, unknown>;
  return (
    typeof tile.appId === 'string' &&
    typeof tile.category === 'string' &&
    typeof tile.kind === 'string' &&
    Object.hasOwn(TILE_KINDS, tile.kind) &&
    typeof tile.title === 'string' &&
    typeof tile.hidden === 'boolean' &&
    (tile.url === null || typeof tile.url === 'string') &&
    (tile.programName === null || typeof tile.programName === 'string') &&
    typeof tile.own === 'boolean' &&
    typeof tile.elevated === 'boolean'
  );
}

function isOptionalString(value: unknown): boolean {
  return value === undefined || value === null || typeof value === 'string';
}

function isAutostart(value: unknown): boolean {
  if (typeof value !== 'object' || value === null) return false;
  const { enabled, problem } = value as Record<string, unknown>;
  return (
    (enabled === null || typeof enabled === 'boolean') &&
    (problem === null || (typeof problem === 'string' && Object.hasOwn(AUTOSTART_PROBLEMS, problem)))
  );
}

function isSettings(value: unknown): value is ShellSettings {
  if (typeof value !== 'object' || value === null) return false;
  const s = value as Record<string, unknown>;
  return (
    typeof s.rev === 'number' &&
    typeof s.language === 'string' &&
    Object.hasOwn(LANGUAGES, s.language) &&
    typeof s.languageChoice === 'string' &&
    Object.hasOwn(LANGUAGE_CHOICES, s.languageChoice) &&
    typeof s.windowsLanguage === 'string' &&
    Object.hasOwn(LANGUAGES, s.windowsLanguage) &&
    typeof s.clock === 'string' &&
    Object.hasOwn(CLOCK_FORMATS, s.clock) &&
    isAutostart(s.autostart) &&
    Array.isArray(s.tiles) &&
    s.tiles.every(isSettingsTile) &&
    typeof s.userName === 'string' &&
    Array.isArray(s.remote) &&
    s.remote.every(isRemoteButton)
  );
}

function isRemoteButton(value: unknown): boolean {
  if (typeof value !== 'object' || value === null) return false;
  const button = value as Record<string, unknown>;
  return isRemoteFunction(button.function) && typeof button.learned === 'boolean';
}

// The functions of the remote are every Action.
function isRemoteFunction(value: unknown): boolean {
  return typeof value === 'string' && Object.hasOwn(ACTION_KINDS, value);
}

const LEARNING_STAGES: Record<LearningStage, true> = { none: true, step: true, trial: true };
const NOTE_KINDS: Record<LearningNoteKind, true> = { otherFunction: true, usedByWindows: true, works: true };
const LEARNING_RESULTS: Record<LearningResult, true> = { alreadyWorks: true, unchanged: true, reverted: true, saved: true, saveFailed: true };

function isOneOf(value: unknown, names: Record<string, true>): boolean {
  return typeof value === 'string' && Object.hasOwn(names, value);
}

function isNote(value: unknown): boolean {
  if (value === undefined || value === null) return true;
  if (typeof value !== 'object') return false;
  const note = value as Record<string, unknown>;
  return isOneOf(note.kind, NOTE_KINDS) && (note.function === undefined || note.function === null || isRemoteFunction(note.function));
}

function isLearning(value: unknown): value is ShellLearning {
  if (typeof value !== 'object' || value === null) return false;
  const l = value as Record<string, unknown>;
  return (
    typeof l.rev === 'number' &&
    typeof l.learnId === 'number' &&
    isOneOf(l.stage, LEARNING_STAGES) &&
    (l.function === undefined || l.function === null || isRemoteFunction(l.function)) &&
    (l.secondsLeft === undefined || l.secondsLeft === null || typeof l.secondsLeft === 'number') &&
    isNote(l.note) &&
    (l.result === undefined || l.result === null || isOneOf(l.result, LEARNING_RESULTS))
  );
}

function isErrorCode(value: unknown): boolean {
  return value === null || (typeof value === 'string' && Object.hasOwn(ERROR_CODES, value));
}

// One guard for each message of a text field; `showId` is in all of them.
const TEXT_GUARDS: Record<TextMessage['type'], (payload: Record<string, unknown>) => boolean> = {
  textOpen: (p) => typeof p.field === 'string' && Object.hasOwn(TEXT_FIELDS, p.field),
  textInsert: (p) => typeof p.text === 'string',
  textDelete: () => true,
  textFinish: () => true,
  textResult: (p) =>
    typeof p.ok === 'boolean' &&
    isErrorCode(p.errorCode) &&
    isOptionalString(p.url) &&
    isOptionalString(p.suggestedTitle) &&
    isOptionalString(p.knownService),
  textClose: (p) => typeof p.reason === 'string' && Object.hasOwn(CLOSE_REASONS, p.reason),
};

function isTextType(type: string): type is TextMessage['type'] {
  return Object.hasOwn(TEXT_GUARDS, type);
}

/** The message of a text field, or `null` for a payload that does not match its type. */
function textMessage(type: TextMessage['type'], payload: unknown): TextMessage | null {
  if (typeof payload !== 'object' || payload === null) return null;
  const p = payload as Record<string, unknown>;
  return typeof p.showId === 'number' && TEXT_GUARDS[type](p) ? ({ ...p, type } as unknown as TextMessage) : null;
}

function isSettingResult(value: unknown): value is SettingResult {
  if (typeof value !== 'object' || value === null) return false;
  const r = value as Record<string, unknown>;
  return (
    typeof r.changeId === 'string' &&
    typeof r.ok === 'boolean' &&
    isErrorCode(r.errorCode) &&
    (r.args === null || typeof r.args === 'object')
  );
}

function isProgram(value: unknown): boolean {
  if (typeof value !== 'object' || value === null) return false;
  const program = value as Record<string, unknown>;
  return (
    typeof program.programKey === 'string' &&
    typeof program.name === 'string' &&
    isImageRef(program.icon) &&
    (program.tileAppId === null || typeof program.tileAppId === 'string')
  );
}

function isPrograms(value: unknown): value is ShellPrograms {
  if (typeof value !== 'object' || value === null) return false;
  const { programs, moonlightProgramKey } = value as Record<string, unknown>;
  return Array.isArray(programs) && programs.every(isProgram) && (moonlightProgramKey === null || typeof moonlightProgramKey === 'string');
}

const LIST_STATES: Record<ComputerListState, true> = { none: true, reading: true, ready: true, failed: true, listDenied: true };

function isGame(value: unknown): boolean {
  if (typeof value !== 'object' || value === null) return false;
  const game = value as Record<string, unknown>;
  return (
    typeof game.gameId === 'number' &&
    typeof game.title === 'string' &&
    isImageRef(game.cover) &&
    (game.pinnedAppId === null || typeof game.pinnedAppId === 'string')
  );
}

function isMoonlightComputer(value: unknown): boolean {
  if (typeof value !== 'object' || value === null) return false;
  const computer = value as Record<string, unknown>;
  return (
    typeof computer.hostId === 'string' &&
    typeof computer.name === 'string' &&
    typeof computer.state === 'string' &&
    Object.hasOwn(COMPUTER_STATES, computer.state) &&
    typeof computer.listState === 'string' &&
    Object.hasOwn(LIST_STATES, computer.listState) &&
    Array.isArray(computer.games) &&
    computer.games.every(isGame) &&
    (computer.running == null || isRunningGame(computer.running))
  );
}

const SESSION_OUTCOMES: Record<SessionOutcome, true> = { startFailed: true, disconnected: true, lost: true, ended: true };

/** A host and a game in one object. */
function isGameRef(value: unknown): value is Record<string, unknown> {
  if (typeof value !== 'object' || value === null) return false;
  const ref = value as Record<string, unknown>;
  return typeof ref.hostId === 'string' && typeof ref.gameId === 'number';
}

/** The end of a game that runs now; `gameId` is `null` when MediaStation does not know the game. */
function isEndingGame(value: unknown): boolean {
  if (typeof value !== 'object' || value === null) return false;
  const ending = value as Record<string, unknown>;
  return typeof ending.hostId === 'string' && (ending.gameId == null || typeof ending.gameId === 'number');
}

function isRunningGame(value: unknown): boolean {
  if (typeof value !== 'object' || value === null) return false;
  const running = value as Record<string, unknown>;
  return typeof running.gameId === 'number' && isOptionalString(running.title);
}

function isSession(value: unknown): boolean {
  return isGameRef(value) && isOptionalString(value.title) && typeof value.background === 'boolean' && typeof value.gameEnded === 'boolean';
}

function isLastOutcome(value: unknown): boolean {
  return (
    isGameRef(value) &&
    typeof value.outcome === 'string' &&
    Object.hasOwn(SESSION_OUTCOMES, value.outcome) &&
    isOptionalString(value.otherGameTitle)
  );
}

const GAME_ACTIONS: Record<GameAction, true> = { launch: true, end: true, disconnect: true };
const GAME_ERRORS: Record<GameErrorCode, true> = {
  computerOff: true,
  computerUnpaired: true,
  appCloseFailed: true,
  cancelled: true,
  busy: true,
  unknownGame: true,
  moonlightMissing: true,
  endFailed: true,
};

function isGameResult(value: unknown): value is GameResult {
  if (typeof value !== 'object' || value === null) return false;
  const r = value as Record<string, unknown>;
  const conflict = r.conflict as Record<string, unknown> | null | undefined;
  return (
    typeof r.requestId === 'string' &&
    typeof r.action === 'string' &&
    Object.hasOwn(GAME_ACTIONS, r.action) &&
    typeof r.ok === 'boolean' &&
    (r.errorCode == null || (typeof r.errorCode === 'string' && Object.hasOwn(GAME_ERRORS, r.errorCode))) &&
    (conflict == null || (typeof conflict === 'object' && typeof conflict.gameId === 'number' && isOptionalString(conflict.title)))
  );
}

const PROGRAM_STATES: Record<MoonlightProgramState, true> = { found: true, outdated: true, missing: true };
const FAILURE_REASONS: Record<OpenFailureReason, true> = { failed: true, moonlightMissing: true };

function isMoonlightProgram(value: unknown): boolean {
  if (value === null) return true;
  if (typeof value !== 'object') return false;
  const { state, version } = value as Record<string, unknown>;
  return typeof state === 'string' && Object.hasOwn(PROGRAM_STATES, state) && (version === null || typeof version === 'string');
}

function isOpenFailure(value: unknown): boolean {
  if (value === null) return true;
  if (typeof value !== 'object') return false;
  const { seq, reason } = value as Record<string, unknown>;
  return typeof seq === 'number' && typeof reason === 'string' && Object.hasOwn(FAILURE_REASONS, reason);
}

function isMoonlight(value: unknown): value is ShellMoonlight {
  if (typeof value !== 'object' || value === null) return false;
  const m = value as Record<string, unknown>;
  return (
    typeof m.rev === 'number' &&
    (m.moonlightAppId === null || typeof m.moonlightAppId === 'string') &&
    (m.linkAppId === null || typeof m.linkAppId === 'string') &&
    typeof m.refreshing === 'boolean' &&
    isMoonlightProgram(m.program) &&
    isOpenFailure(m.openFailure) &&
    (m.startingGame == null || isGameRef(m.startingGame)) &&
    (m.session == null || isSession(m.session)) &&
    (m.lastOutcome == null || isLastOutcome(m.lastOutcome)) &&
    (m.endingGame == null || isEndingGame(m.endingGame)) &&
    Array.isArray(m.computers) &&
    m.computers.every(isMoonlightComputer)
  );
}

type IntentPayloads = {
  requestPrograms: RequestPrograms;
  launchApp: LaunchApp;
  launchGame: LaunchGame;
  endGame: EndGame;
  disconnectGame: DisconnectGame;
  restartApp: RestartApp;
  closeApp: CloseApp;
  installUpdate: InstallUpdate;
  changeSetting: ChangeSetting;
  openTextField: OpenTextField;
  commitText: CommitText;
  cancelText: CancelText;
  textTyped: TextTyped;
  viewChanged: ViewChanged;
  refreshHosts: RefreshHosts;
  openMoonlight: OpenMoonlight;
  openLink: OpenLink;
  configRecovery: ConfigRecovery;
  startLearning: StartLearning;
  decideLearning: DecideLearning;
};

/** Wysyła Intent do hosta (UI → host); poza WebView2 tylko ostrzega. */
export function sendIntent<TType extends keyof IntentPayloads>(type: TType, payload: IntentPayloads[TType]): void {
  const webview = window.chrome?.webview;
  if (!webview) {
    console.warn('bridge: brak window.chrome.webview — intent nie zostal wyslany.', type);
    return;
  }
  const envelope: Envelope<IntentPayloads[TType]> = { v: PROTOCOL_VERSION, type, payload };
  webview.postMessage(envelope);
}

/** Sends the Intent of the focus model. A field of the user name has no `appId`. */
export function sendFocusIntent(intent: FocusIntent): void {
  switch (intent.type) {
    case 'installUpdate':
    case 'requestPrograms':
    case 'openMoonlight':
      sendIntent(intent.type, {});
      break;
    case 'refreshHosts':
      // Without `hostId` it is "Refresh the list" of the Moonlight section (AD-29).
      sendIntent('refreshHosts', intent.hostId === undefined ? {} : { hostId: intent.hostId });
      break;
    case 'openLink':
      sendIntent('openLink', { link: 'moonlightDownload' });
      break;
    case 'launchGame': {
      // Without `gameId` it is "Back to game" or "Back to picture" of the live session (AD-30).
      const { requestId, hostId, gameId, appId, replaceRunning } = intent;
      sendIntent('launchGame', {
        requestId,
        hostId,
        ...(gameId !== null && { gameId }),
        ...(replaceRunning && { replaceRunning }),
        ...(appId !== undefined && { appId }),
      });
      break;
    }
    case 'endGame':
      sendIntent('endGame', { requestId: intent.requestId, hostId: intent.hostId, gameId: intent.gameId });
      break;
    case 'disconnectGame':
      sendIntent('disconnectGame', { requestId: intent.requestId, hostId: intent.hostId });
      break;
    case 'changeSetting':
      sendIntent('changeSetting', { changeId: intent.changeId, change: intent.change });
      break;
    case 'openTextField':
      sendIntent('openTextField', {
        field: intent.field,
        ...(intent.appId !== null && { appId: intent.appId }),
        ...(intent.length !== undefined && { length: intent.length }),
      });
      break;
    case 'commitText': {
      const { showId, changeId, field, appId, value } = intent;
      sendIntent('commitText', { showId, changeId, field, value, ...(appId !== null && { appId }) });
      break;
    }
    case 'cancelText':
    case 'textTyped':
      sendIntent(intent.type, { showId: intent.showId });
      break;
    case 'startLearning':
      sendIntent('startLearning', { function: intent.function });
      break;
    case 'decideLearning':
      sendIntent('decideLearning', { learnId: intent.learnId, keep: intent.keep });
      break;
    default:
      sendIntent(intent.type, { appId: intent.appId });
  }
}

/**
 * Connects to the host: sends `ready` and passes on, in order, the snapshots to `onSnapshot`, the Actions to `onAction`, the values of the
 * settings to `onSettings`, the results of changes to `onSettingResult`, once each, the messages of a text field to `onText`, the
 * program lists to `onPrograms`, the computers of Moonlight to `onMoonlight`, the answers to `launchGame` to `onGameResult` and the screen of the learning of the remote to `onLearning`.
 * Returns the function that disconnects (the cleanup of the React effect).
 */
export function connectBridge(
  onSnapshot: (snapshot: ShellSnapshot) => void,
  onAction: (action: Action) => void,
  onSettings: (settings: ShellSettings) => void = () => {},
  onSettingResult: (result: SettingResult) => void = () => {},
  onText: (message: TextMessage) => void = () => {},
  onPrograms: (programs: ShellPrograms) => void = () => {},
  onMoonlight: (moonlight: ShellMoonlight) => void = () => {},
  onGameResult: (result: GameResult) => void = () => {},
  onLearning: (learning: ShellLearning) => void = () => {},
): () => void {
  const webview = window.chrome?.webview;
  if (!webview) {
    console.warn('bridge: brak window.chrome.webview — shell działa poza WebView2, snapshot nie przyjdzie.');
    return () => {};
  }

  let lastRev = Number.NEGATIVE_INFINITY;
  let lastSettingsRev = Number.NEGATIVE_INFINITY;
  let lastMoonlightRev = Number.NEGATIVE_INFINITY;
  let lastLearningRev = Number.NEGATIVE_INFINITY;

  const listener: MessageListener = (event) => {
    const message = event.data;
    if (!isEnvelope(message) || message.v !== PROTOCOL_VERSION) {
      console.warn('bridge: odrzucona koperta', message);
      return;
    }
    if (message.type === 'action') {
      if (!isAction(message.payload)) {
        console.warn('bridge: niepoprawna action', message.payload);
        return;
      }
      onAction(message.payload);
      return;
    }
    if (message.type === 'settings') {
      if (!isSettings(message.payload)) {
        // The values hold the addresses of the websites of the user, which are in no log (E02-REQ-10).
        console.warn('bridge: niepoprawne settings');
        return;
      }
      if (message.payload.rev < lastSettingsRev) return;
      lastSettingsRev = message.payload.rev;
      onSettings(message.payload);
      return;
    }
    if (message.type === 'learning') {
      if (!isLearning(message.payload)) {
        console.warn('bridge: invalid learning');
        return;
      }
      if (message.payload.rev < lastLearningRev) return;
      lastLearningRev = message.payload.rev;
      onLearning(message.payload);
      return;
    }
    if (message.type === 'settingResult') {
      if (!isSettingResult(message.payload)) {
        console.warn('bridge: niepoprawny settingResult', message.payload);
        return;
      }
      onSettingResult(message.payload);
      return;
    }
    if (message.type === 'gameResult') {
      // The title of a conflict is in no log (AD-29).
      if (!isGameResult(message.payload)) console.warn('bridge: invalid gameResult');
      else onGameResult(message.payload);
      return;
    }
    if (message.type === 'programs') {
      // The names of the programs are in no log (AD-26).
      if (!isPrograms(message.payload)) console.warn('bridge: invalid programs');
      else onPrograms(message.payload);
      return;
    }
    if (message.type === 'moonlight') {
      if (!isMoonlight(message.payload)) {
        // The names of the computers and the titles of the games are in no log (AD-29).
        console.warn('bridge: invalid moonlight');
        return;
      }
      if (message.payload.rev < lastMoonlightRev) return;
      lastMoonlightRev = message.payload.rev;
      onMoonlight(message.payload);
      return;
    }
    if (isTextType(message.type)) {
      const parsed = textMessage(message.type, message.payload);
      // The text of the field is in no log (E01-REQ-12).
      if (parsed === null) console.warn('bridge: invalid message of a text field', message.type);
      else onText(parsed);
      return;
    }
    if (message.type !== 'snapshot') return;
    if (!isSnapshot(message.payload)) {
      // The names of the computers and the titles of the games are in no log (AD-29).
      console.warn('bridge: niepoprawny snapshot');
      return;
    }
    if (message.payload.rev < lastRev) return;
    lastRev = message.payload.rev;
    onSnapshot(message.payload);
  };

  webview.addEventListener('message', listener);
  const ready: Envelope<null> = { v: PROTOCOL_VERSION, type: 'ready', payload: null };
  webview.postMessage(ready);

  return () => webview.removeEventListener('message', listener);
}
