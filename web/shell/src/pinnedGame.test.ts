// The tile of a pinned game on the home screen (E03-REQ-18, INV-1): its menu and OK by state, the one request with its dialog and error line,
// and the menu of a cover on the screen of a computer (E03-REQ-17).
import { describe, expect, it } from 'vitest';
import type { Action } from '../../contracts/generated/action';
import type { GameResult } from '../../contracts/generated/game-result';
import type { ShellComputer, ShellMoonlight } from '../../contracts/generated/shell-moonlight';
import type { PinnedGameSnapshot, ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import { BLOCK_MS } from './computerNav';
import {
  applyAction,
  applyClick,
  applyGameResult,
  applyMoonlight,
  applySnapshot,
  initialFocusState,
  viewOf,
  type FocusState,
} from './focus';
import { pinnedMenu, pinnedOk, type PinnedTile } from './pinnedGame';

type AppTile = ShellSnapshot['apps'][number];

const HOST = 'host-1';
const PIN = 'game-0000000a';
const OTHER = 'game-0000000b';

const action = (kind: Action['kind'], phase: Action['phase'] = 'press'): Action => ({ kind, phase, source: 'keyboard', tsMono: 0 });

const pinned = (game: Partial<NonNullable<PinnedGameSnapshot>> = {}, part: Partial<Omit<AppTile, 'pinnedGame'>> = {}, appId = PIN): PinnedTile => ({
  appId,
  category: 'game',
  state: 'notRunning',
  title: 'TEST-GAME-1',
  icon: null,
  type: 'moonlight',
  contentTitle: null,
  unavailableReason: null,
  computer: null,
  otherGameTitle: null,
  pinnedGame: { hostId: HOST, gameId: 1, computer: 'on', running: false, gameEnded: false, ...game },
  ...part,
});

const computer = (part: Partial<ShellComputer> = {}): ShellComputer => ({
  hostId: HOST,
  name: 'TEST-PC-1',
  state: 'on',
  listState: 'ready',
  games: [
    { gameId: 1, title: 'TEST-GAME-1', cover: null, pinnedAppId: PIN },
    { gameId: 2, title: 'TEST-GAME-2', cover: null, pinnedAppId: null },
  ],
  ...part,
});

const moonlight = (part: Partial<ShellComputer> = {}): ShellMoonlight => ({
  rev: 1,
  moonlightAppId: 'moonlight',
  linkAppId: null,
  refreshing: false,
  program: null,
  openFailure: null,
  computers: [computer(part)],
});

/** The home screen with the focus on the first of `apps`, and `message` from Core. */
const home = (apps: AppTile[], message: ShellMoonlight = moonlight()): FocusState =>
  applyMoonlight(
    { ...initialFocusState, activeTab: 'game', focusedAppId: apps[0]!.appId, memory: { game: apps[0]!.appId } },
    message,
    apps,
    0,
  );

const ok = (state: FocusState, apps: AppTile[], phase: Action['phase'] = 'press', now = 0) =>
  applyAction(state, apps, action('ok', phase), undefined, null, now);
const press = (state: FocusState, apps: AppTile[], kind: Action['kind'], now = 0) =>
  applyAction(state, apps, action(kind), undefined, null, now);

const result = (requestId: string, part: Partial<GameResult> = {}): GameResult => ({ requestId, action: 'launch', ok: false, errorCode: null, conflict: null, ...part });

describe('the menu and OK of a pinned tile by its state (E03-REQ-18)', () => {
  const rows: [string, PinnedTile, readonly string[], ReturnType<typeof pinnedOk>][] = [
    ['not running', pinned(), ['unpin'], 'start'],
    ['checking, like not running', pinned({ computer: 'checking', running: true }), ['unpin'], 'start'],
    ['running on the computer', pinned({ running: true }), ['endGame', 'unpin'], 'start'],
    ['in the background', pinned({ running: true }, { state: 'background' }), ['disconnect', 'endGame', 'unpin'], 'start'],
    ['in the background, the game ended', pinned({ gameEnded: true }, { state: 'background' }), ['disconnect', 'unpin'], 'start'],
    ['failed', pinned({ computer: 'off' }, { state: 'failed' }), ['restart', 'unpin'], 'menu'],
    ['computer off', pinned({ computer: 'off' }), ['unpin'], 'computer'],
    ['computer unpaired', pinned({ computer: 'unpaired' }), ['unpin'], 'computer'],
    ['starting', pinned({}, { state: 'starting' }), ['unpin'], 'none'],
    ['stopping', pinned({}, { state: 'stopping' }), ['unpin'], 'none'],
    ['unavailable', pinned({}, { state: 'unavailable', unavailableReason: 'hostMissing' }), ['unpin'], 'none'],
  ];

  it.each(rows)('%s', (_name, app, menu, okAction) => {
    expect(pinnedMenu(app)).toEqual(menu);
    expect(pinnedOk(app)).toBe(okAction);
    const long = ok(home([app]), [app], 'long');
    expect(long.state.menu).toEqual({ appId: PIN, item: menu[0] });
    expect(long.intent).toBeUndefined();
  });

  it.each([
    ['not running', pinned()],
    ['checking', pinned({ computer: 'checking' })],
    ['running on the computer', pinned({ running: true })],
    ['in the background', pinned({}, { state: 'background' })],
    ['in the background, the game ended', pinned({ gameEnded: true }, { state: 'background' })],
  ])('OK on a tile that is %s starts the game from the tile', (_name, app) => {
    expect(ok(home([app]), [app]).intent).toEqual({ type: 'launchGame', requestId: 'g1', hostId: HOST, gameId: 1, appId: PIN });
  });

  it('OK on a failed tile opens the menu with "Start again", which starts the game', () => {
    const app = pinned({}, { state: 'failed' });
    const menu = ok(home([app]), [app]).state;
    expect(menu.menu).toEqual({ appId: PIN, item: 'restart' });
    expect(ok(menu, [app]).intent).toEqual({ type: 'launchGame', requestId: 'g1', hostId: HOST, gameId: 1, appId: PIN });
  });

  it('OK on a tile whose computer is off opens its screen with the message and sends no start', () => {
    const app = pinned({ computer: 'off' });
    const step = ok(home([app], moonlight({ state: 'off', games: [] })), [app]);
    expect(step.intent).toBeUndefined();
    expect(step.state.computer).toMatchObject({ hostId: HOST, body: 'off' });
    expect(viewOf(step.state)).toEqual({ view: 'computer', hostId: HOST });
  });

  it('OK does nothing on an unavailable tile', () => {
    const app = pinned({}, { state: 'unavailable', unavailableReason: 'moonlightMissing' });
    const state = home([app]);
    expect(ok(state, [app])).toEqual({ state });
  });
});

describe('the items of the menu (E03-REQ-18)', () => {
  const background = pinned({ running: true }, { state: 'background' });
  const open = (app: PinnedTile) => ok(home([app]), [app], 'long').state;

  it('"Unpin" asks no question and sends unpinGame', () => {
    const app = pinned();
    const step = ok(open(app), [app]);
    expect(step.intent).toEqual({ type: 'changeSetting', changeId: 'm1', change: { kind: 'unpinGame', appId: PIN } });
    expect(step.state.menu).toBeNull();
  });

  it('"Disconnect" sends disconnectGame, and a client that does not close gives the line until the next OK on the tile', () => {
    const apps = [background];
    const step = ok(open(background), apps);
    expect(step.intent).toEqual({ type: 'disconnectGame', requestId: 'g1', hostId: HOST });
    const failed = applyGameResult(step.state, result('g1', { action: 'disconnect', errorCode: 'appCloseFailed' }), 0);
    expect(failed.home.error).toEqual({ appId: PIN, hostId: HOST, kind: 'client' });
    expect(ok(failed, apps).state.home.error).toBeNull();
  });

  it('"End the game" asks first, with the focus on "Cancel", and only the confirmation sends endGame', () => {
    const apps = [background];
    const menu = press(open(background), apps, 'down').state;
    expect(menu.menu).toEqual({ appId: PIN, item: 'endGame' });
    const dialog = ok(menu, apps);
    expect(dialog.intent).toBeUndefined();
    expect(dialog.state.home.dialog).toMatchObject({ kind: 'endGame', gameId: 1, focus: 'cancel' });
    expect(ok(dialog.state, apps)).toEqual({ state: { ...dialog.state, home: { ...dialog.state.home, dialog: null } } });
    const confirmed = ok(press(dialog.state, apps, 'down').state, apps);
    expect(confirmed.intent).toEqual({ type: 'endGame', requestId: 'g1', hostId: HOST, gameId: 1 });
    const failed = applyGameResult(confirmed.state, result('g1', { action: 'end', errorCode: 'endFailed' }), 0);
    expect(failed.home.error).toEqual({ appId: PIN, hostId: HOST, kind: 'game' });
  });

  it('Back closes the menu and the dialog, and Down stops at the last item', () => {
    const apps = [background];
    const menu = press(press(press(open(background), apps, 'down').state, apps, 'down').state, apps, 'down').state;
    expect(menu.menu?.item).toBe('unpin');
    expect(press(menu, apps, 'back').state.menu).toBeNull();
    const dialog = ok(press(menu, apps, 'up').state, apps).state;
    expect(press(dialog, apps, 'back').state.home.dialog).toBeNull();
  });

  it('a click beside the menu closes it, sends nothing and keeps the focus on the tile', () => {
    const app = pinned();
    const step = applyClick(open(app), [app], { kind: 'menuBackdrop' });
    expect(step.intent).toBeUndefined();
    expect(step.state).toMatchObject({ menu: null, focusedAppId: PIN });
  });

  it('a focused item that leaves the menu gives the focus to "Disconnect", and OK and click wait', () => {
    const menu = press(open(background), [background], 'down').state;
    const ended = [pinned({ gameEnded: true }, { state: 'background' })];
    const next = applySnapshot(menu, snapshot(ended), 1000);
    expect(next.menu).toEqual({ appId: PIN, item: 'disconnect' });
    expect(ok(next, ended, 'press', 1000 + BLOCK_MS - 1)).toEqual({ state: next });
    expect(applyClick(next, ended, { kind: 'menuItem', item: 'unpin' }, undefined, null, false, 1000)).toEqual({ state: next });
    expect(ok(next, ended, 'press', 1000 + BLOCK_MS).intent).toEqual({ type: 'disconnectGame', requestId: 'g1', hostId: HOST });
  });

  it.each([pinned(), pinned({ running: true }), pinned({ computer: 'off' }), pinned({}, { state: 'starting' })])(
    'a new snapshot keeps the open menu',
    (app) => {
      const menu = open(app);
      expect(applySnapshot(menu, snapshot([app]), 1000).menu).toEqual(menu.menu);
    },
  );

  it('a click on an item that the menu does not have does nothing', () => {
    const app = pinned();
    const state = open(app);
    expect(applyClick(state, [app], { kind: 'menuItem', item: 'disconnect' })).toEqual({ state });
  });

  it('the dialog of the end closes when the menu cannot end the game any more', () => {
    const dialog = ok(press(open(background), [background], 'down').state, [background]).state;
    const ended = [pinned({ gameEnded: true }, { state: 'background' })];
    expect(applySnapshot(dialog, snapshot(ended), 1000).home).toMatchObject({ dialog: null, blockedUntil: 1000 + BLOCK_MS });
    expect(applySnapshot(dialog, snapshot([background]), 1000).home.dialog).not.toBeNull();
  });
});

const snapshot = (apps: AppTile[]): ShellSnapshot => ({
  rev: 2,
  screen: 'placeholder',
  configErrors: [],
  apps,
  focusRequest: null,
  shellOsk: false,
  update: { available: false, version: null, phase: 'idle' },
  userName: '',
  computersUnreadable: false,
  configRecovery: null,
});

describe('what moves or waits under the focus on the home screen (E03-REQ-18, AD-29)', () => {
  const background = pinned({}, { state: 'background' });
  const other = pinned({ gameId: 2 }, { title: 'TEST-GAME-2' }, OTHER);

  it('a start made while a disconnect waits takes its place, so its answer counts', () => {
    const apps = [background, other];
    const menu = ok(home(apps), apps, 'long').state;
    const left = ok(menu, apps).state;
    expect(left.home.requested).toMatchObject({ requestId: 'g1', gameId: null });
    const started = ok(press(left, apps, 'right').state, apps);
    expect(started.intent).toMatchObject({ type: 'launchGame', requestId: 'g2' });
    expect(started.state.home.requested).toMatchObject({ requestId: 'g2', appId: OTHER });
  });

  it.each(['disconnect', 'endGame'] as const)('%s of another tile while a start waits keeps the start, so its conflict still asks', (item) => {
    const idle = pinned({ gameId: 2 }, { title: 'TEST-GAME-2' }, OTHER);
    const apps = [idle, background];
    const menu = ok(press(ok(home(apps), apps).state, apps, 'right').state, apps, 'long').state;
    const chosen = applyClick(menu, apps, { kind: 'menuItem', item });
    const sent = item === 'disconnect' ? chosen : applyClick(chosen.state, apps, { kind: 'gameDialog', option: 'confirm' });
    expect(sent.intent).toMatchObject({ requestId: 'g2' });
    const busy = applyGameResult(sent.state, result('g2', { errorCode: 'busy' }), 0);
    expect(applyGameResult(busy, result('g1', { conflict: { gameId: 1, title: null } }), 0).home.dialog).toMatchObject({ kind: 'otherGame', appId: OTHER });
  });

  it('a tile that leaves under the focus gives it to the first tile, and OK and click wait on every kind of tile', () => {
    const netflix: AppTile = { ...pinned(), appId: 'netflix', type: 'web', pinnedGame: null };
    const menu = ok(press(home([netflix, other]), [netflix, other], 'right').state, [netflix, other], 'long').state;
    const next = applySnapshot(ok(menu, [netflix, other]).state, snapshot([netflix]), 1000);
    expect(next).toMatchObject({ focusedAppId: 'netflix', menu: null });
    expect(ok(next, [netflix], 'press', 1000 + BLOCK_MS - 1)).toEqual({ state: next });
    const click = (now: number) => applyClick(next, [netflix], { kind: 'tile', appId: 'netflix' }, undefined, null, false, now).intent;
    expect(click(1000 + BLOCK_MS - 1)).toBeUndefined();
    expect(click(1000 + BLOCK_MS)).toEqual({ type: 'launchApp', appId: 'netflix' });
    // An arrow that moves the focus ends the wait; one that stops at the edge does not.
    expect(ok(press(next, [netflix], 'left', 1001).state, [netflix], 'press', 1002).intent).toBeUndefined();
    const header = press(press(next, [netflix], 'up', 1001).state, [netflix], 'up', 1002).state;
    expect(ok(header, [netflix], 'press', 1003).state.settings.open).toBe(true);
    const settings = applyClick(next, [netflix], { kind: 'settingsButton' }, undefined, null, false, 1000 + BLOCK_MS);
    expect(settings.state.settings.open).toBe(true);
  });

  it('a focus request closes the menu and the dialog, moves the focus, and OK waits; the request still counts', () => {
    const apps = [background, other];
    const asks = { ...snapshot(apps), focusRequest: { target: OTHER, seq: 9, gameId: null } };
    const menu = ok(home(apps), apps, 'long').state;
    const dialog = ok(press(menu, apps, 'down').state, apps).state;
    for (const state of [menu, dialog]) {
      const next = applySnapshot(state, asks, 1000);
      expect(next).toMatchObject({ focusedAppId: OTHER, menu: null, home: { dialog: null, blockedUntil: 1000 + BLOCK_MS } });
      expect(ok(next, apps, 'press', 1000 + BLOCK_MS - 1)).toEqual({ state: next });
    }
    const late = applyGameResult(applySnapshot(ok(home(apps), apps).state, asks, 0), result('g1', { conflict: { gameId: 2, title: null } }), 0);
    expect(late.home.dialog).not.toBeNull();
  });

  it('the answer to a tile that is gone opens nothing', () => {
    const started = ok(home([other, background]), [other, background]).state;
    const gone = applySnapshot(started, snapshot([background]), 0);
    expect(applyGameResult(gone, result('g1', { conflict: { gameId: 1, title: null } }), 0).home.dialog).toBeNull();
  });

  it('Home from a game puts the focus on its tile, and Home from an app of the MVP moves nothing', () => {
    const apps = [background, other];
    const from = (fromAppId: string | null) => applyAction(home(apps), apps, { ...action('home'), fromAppId }).state;
    expect(from(OTHER)).toMatchObject({ focusedAppId: OTHER, activeTab: 'game', zone: 'tiles' });
    expect(from('netflix').focusedAppId).toBe(PIN);
    expect(from(null).focusedAppId).toBe(PIN);
    const settings = applyClick(home(apps), apps, { kind: 'settingsButton' }).state;
    expect(applyAction(settings, apps, { ...action('home'), fromAppId: OTHER }).state).toMatchObject({ focusedAppId: OTHER, settings: { open: false } });
  });

  it('a late "computer off" on the screen of a computer closes the menu of a cover', () => {
    const host: AppTile = { ...pinned(), appId: HOST, computer: { state: 'on', game: null }, pinnedGame: null };
    const started = ok(ok(home([host]), [host]).state, [host]).state;
    const menu = ok(started, [host], 'long').state;
    const off = applyMoonlight(menu, moonlight({ state: 'off' }), [host], 0);
    expect(off.computer?.menu).not.toBeNull();
    const next = applyGameResult(off, result(off.computer!.requested!, { errorCode: 'computerOff' }), 2000);
    expect(next.computer).toMatchObject({ body: 'off', menu: null, dialog: null, blockedUntil: 2000 + BLOCK_MS });
  });

  it('OK on the tile waits after its dialog closed by itself', () => {
    const dialog = ok(press(ok(home([background]), [background], 'long').state, [background], 'down').state, [background]).state;
    const ended = [pinned({ gameEnded: true }, { state: 'background' })];
    const next = applySnapshot(dialog, snapshot(ended), 1000);
    expect(ok(next, ended, 'press', 1000 + BLOCK_MS - 1)).toEqual({ state: next });
    expect(ok(next, ended, 'long', 1000 + BLOCK_MS - 1)).toEqual({ state: next });
    expect(ok(next, ended, 'press', 1000 + BLOCK_MS).intent).toMatchObject({ type: 'launchGame' });
  });

  it('the question of a conflict closes when the tile becomes unavailable', () => {
    const started = ok(home([other]), [other]).state;
    const asked = applyGameResult(started, result('g1', { conflict: { gameId: 1, title: null } }), 0);
    const gone = [pinned({ gameId: 2 }, { state: 'unavailable', unavailableReason: 'hostMissing' }, OTHER)];
    expect(applySnapshot(asked, snapshot(gone), 1000).home.dialog).toBeNull();
  });

  it('the conflict of the screen of a computer closes the menu of a cover', () => {
    const host: AppTile = { ...pinned(), appId: HOST, computer: { state: 'on', game: null }, pinnedGame: null };
    const screen = ok(home([host]), [host]).state;
    const second = press(screen, [host], 'right').state;
    const started = ok(second, [host]).state;
    const menu = ok(started, [host], 'long').state;
    expect(menu.computer?.menu).not.toBeNull();
    const asked = applyGameResult(menu, result(menu.computer!.requested!, { conflict: { gameId: 1, title: null } }), 0);
    expect(asked.computer).toMatchObject({ menu: null, dialog: { kind: 'otherGame' } });
  });
});

describe('the answer to a start from a tile (E03-REQ-18)', () => {
  const app = pinned();
  const other = pinned({ gameId: 2 }, { title: 'TEST-GAME-2' }, OTHER);
  const apps = [app, other];
  const started = () => ok(home(apps), apps).state;

  it.each(['computerOff', 'computerUnpaired'] as const)('%s opens the screen of the computer with its message, and OK waits', (errorCode) => {
    const off = applyMoonlight(started(), moonlight({ state: errorCode === 'computerOff' ? 'off' : 'unpaired', games: [] }), apps, 0);
    const next = applyGameResult(off, result('g1', { errorCode }), 2000);
    expect(next.computer).toMatchObject({ hostId: HOST, body: errorCode === 'computerOff' ? 'off' : 'unpaired', blockedUntil: 2000 + BLOCK_MS });
  });

  it('a conflict asks: back to the running game from its tile, end it and start this one, or cancel', () => {
    const conflict = applyGameResult(started(), result('g1', { conflict: { gameId: 2, title: 'TEST-GAME-2' } }), 2000);
    expect(conflict.home.dialog).toMatchObject({ kind: 'otherGame', focus: 'back', gameId: 1, appId: PIN });
    expect(ok(conflict, apps, 'press', 2000)).toEqual({ state: conflict });
    const after = 2000 + BLOCK_MS;
    expect(ok(conflict, apps, 'press', after).intent).toEqual({ type: 'launchGame', requestId: 'g2', hostId: HOST, gameId: 2, appId: OTHER });
    const replace = press(conflict, apps, 'down', after).state;
    expect(ok(replace, apps, 'press', after).intent).toEqual({
      type: 'launchGame',
      requestId: 'g2',
      hostId: HOST,
      gameId: 1,
      appId: PIN,
      replaceRunning: true,
    });
    // "Back to the running game" is a request of the tile of that game, so its line stands there.
    const back = ok(conflict, apps, 'press', after).state;
    expect(applyGameResult(back, result('g2', { errorCode: 'appCloseFailed' }), 0).home.error).toMatchObject({ appId: OTHER });
    const cancel = ok(press(replace, apps, 'down', after).state, apps, 'press', after);
    expect(cancel.intent).toBeUndefined();
    expect(cancel.state.home.dialog).toBeNull();
    const click = applyClick(conflict, apps, { kind: 'gameDialog', option: 'replace' }, undefined, null, false, after);
    expect(click.intent).toMatchObject({ type: 'launchGame', replaceRunning: true });
  });

  it('a conflict after the user opened another screen opens no dialog', () => {
    const state = started();
    const settings = applyClick(state, apps, { kind: 'settingsButton' }).state;
    const next = applyGameResult(settings, result('g1', { conflict: { gameId: 2, title: null } }), 0);
    expect(next.home.dialog).toBeNull();
    expect(next.computer).toBeNull();
    // Also when that screen is closed again before the answer.
    const back = press(settings, apps, 'home').state;
    for (const part of [{ conflict: { gameId: 2, title: null } }, { errorCode: 'computerOff' as const }]) {
      const late = applyGameResult(back, result('g1', part), 0);
      expect(late.home.dialog).toBeNull();
      expect(late.computer).toBeNull();
    }
  });

  it('a second start before the answer keeps the first request, so its answer counts', () => {
    const state = press(started(), apps, 'right').state;
    const second = ok(state, apps);
    expect(second.intent).toMatchObject({ type: 'launchGame', requestId: 'g2', appId: OTHER });
    expect(second.state.home.requested).toMatchObject({ requestId: 'g1', appId: PIN });
  });

  it.each(['busy', 'unknownGame', 'cancelled'] as const)('%s shows nothing', (errorCode) => {
    const next = applyGameResult(started(), result('g1', { errorCode }), 0);
    expect(next.home).toMatchObject({ requested: null, dialog: null, error: null });
    expect(next.computer).toBeNull();
  });
});

describe('the view of the games in "Add a tile" (E03-REQ-17)', () => {
  it('is the view of the screen of the computer, so Core reads its games', () => {
    const settings = { ...initialFocusState.settings, open: true, view: 'games' as const, gamePick: { hostId: HOST, gameId: null, changeId: null } };
    expect(viewOf({ ...initialFocusState, settings })).toEqual({ view: 'computer', hostId: HOST });
    expect(viewOf({ ...initialFocusState, settings: { ...settings, view: 'gameComputers', gamePick: null } })).toEqual({ view: 'settings' });
  });
});

describe('the menu of a cover (E03-REQ-17)', () => {
  const apps = [pinned()];
  const host: AppTile = { ...pinned(), appId: HOST, computer: { state: 'on', game: null }, pinnedGame: null };
  const screen = () => ok(home([host]), [host]).state;
  const onCover = (state: FocusState, phase: Action['phase'], now = 0) => applyAction(state, apps, action('ok', phase), undefined, null, now);

  it('long OK opens "Start" with the focus and "Pin to the Game tab"; OK on "Pin" sends pinGame', () => {
    const second = applyAction(screen(), apps, action('right')).state;
    const menu = onCover(second, 'long');
    expect(menu.intent).toBeUndefined();
    expect(menu.state.computer?.menu).toEqual({ gameId: 2, item: 'start' });
    const pin = onCover(applyAction(menu.state, apps, action('down')).state, 'press');
    expect(pin.intent).toEqual({ type: 'changeSetting', changeId: 'm1', change: { kind: 'pinGame', hostId: HOST, gameId: 2 } });
    expect(pin.state.computer?.menu).toBeNull();
  });

  it('a pinned game has "Unpin"; "Start" starts the game from the screen', () => {
    const menu = onCover(screen(), 'long').state;
    const unpin = onCover(applyAction(menu, apps, action('down')).state, 'press');
    expect(unpin.intent).toEqual({ type: 'changeSetting', changeId: 'm1', change: { kind: 'unpinGame', appId: PIN } });
    expect(onCover(menu, 'press').intent).toEqual({ type: 'launchGame', requestId: 'g1', hostId: HOST, gameId: 1 });
  });

  it('Back and a click beside the menu close it, send nothing and keep the focus on the cover', () => {
    const menu = onCover(screen(), 'long').state;
    for (const step of [applyAction(menu, apps, action('back')), applyClick(menu, apps, { kind: 'menuBackdrop' })]) {
      expect(step.intent).toBeUndefined();
      expect(step.state.computer).toMatchObject({ menu: null, gameId: 1 });
    }
    expect(applyClick(menu, apps, { kind: 'game', gameId: 2 }).state.computer?.menu).toEqual({ gameId: 1, item: 'start' });
  });

  it('a click on an item runs it', () => {
    const menu = onCover(screen(), 'long').state;
    expect(applyClick(menu, apps, { kind: 'menuItem', item: 'unpin' }).intent).toMatchObject({ change: { kind: 'unpinGame', appId: PIN } });
  });

  it('a pin that changes under the open menu moves the focus to "Start" and blocks OK', () => {
    const menu = applyAction(onCover(applyAction(screen(), apps, action('right')).state, 'long').state, apps, action('down')).state;
    const message = moonlight({ games: computer().games.map((game) => ({ ...game, pinnedAppId: PIN })) });
    const next = applyMoonlight(menu, message, apps, 1000);
    expect(next.computer?.menu).toEqual({ gameId: 2, item: 'start' });
    expect(onCover(next, 'press', 1000).intent).toBeUndefined();
    const gone = applyMoonlight(menu, moonlight({ games: [computer().games[0]!] }), apps, 1000);
    expect(gone.computer?.menu).toBeNull();
  });
});
