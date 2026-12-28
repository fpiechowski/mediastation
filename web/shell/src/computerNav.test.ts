import { describe, expect, it } from 'vitest';
import type { Action } from '../../contracts/generated/action';
import type { ShellComputer, ShellMoonlight } from '../../contracts/generated/shell-moonlight';
import type { ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import { BLOCK_MS, bodyOf, type ComputerBody } from './computerNav';
import { sessionBar } from './sessionBarRules';
import { applyAction, applyClick, applyFocusRequest, applyGameResult, applyMoonlight, initialFocusState, shownComputer, viewOf, type ClickTarget, type FocusState } from './focus';

// The screen of a computer of Moonlight (AD-29). All names, ids and titles are made up.

type AppTile = ShellSnapshot['apps'][number];

const HOST = 'host-1';
const WHOLE = 'moonlight';

const tile = (appId: string, category: AppTile['category'] = 'game', computer: AppTile['computer'] = null): AppTile => ({
  appId,
  category,
  state: 'notRunning',
  title: appId,
  icon: null,
  type: 'moonlight',
  contentTitle: null,
  unavailableReason: null,
  computer,
  otherGameTitle: null,
  pinnedGame: null,
});
const apps = [tile(HOST, 'game', { state: 'on', game: null }), tile('other')];

const games = (count: number) => Array.from({ length: count }, (_, index) => ({ gameId: index + 1, title: `TEST-GAME-${index + 1}`, cover: null, pinnedAppId: null }));
const computer = (part: Partial<ShellComputer> = {}): ShellComputer => ({ hostId: HOST, name: 'TEST-PC-1', state: 'on', listState: 'ready', games: games(14), ...part });
const moonlight = (...computers: ShellComputer[]): ShellMoonlight => ({ rev: 1, moonlightAppId: WHOLE, linkAppId: null, refreshing: false, program: null, openFailure: null, computers });

const action = (kind: Action['kind'], phase: Action['phase'] = 'press', fromAppId: string | null = null): Action => ({
  kind,
  phase,
  source: 'keyboard',
  tsMono: 1,
  fromAppId,
});

/** The Game tab with the focus on the tile of the computer. */
const home: FocusState = { ...initialFocusState, activeTab: 'game', zone: 'tiles', focusedAppId: HOST, memory: { game: HOST }, appliedSeq: 1 };

const key = (state: FocusState, kind: Action['kind'], now = 0, phase: Action['phase'] = 'press') => applyAction(state, apps, action(kind, phase), undefined, null, now);
const open = (part: Partial<ShellComputer> = {}) => key(applyMoonlight(home, moonlight(computer(part)), apps, 0), 'ok').state;
const update = (state: FocusState, part: Partial<ShellComputer>, now = 1000) => applyMoonlight(state, moonlight(computer(part)), apps, now);
const press = (state: FocusState, ...kinds: Action['kind'][]) => kinds.reduce((next, kind) => key(next, kind).state, state);
const focus = (state: FocusState) => state.computer?.gameId ?? state.computer?.button ?? null;

describe('opening and leaving (E03-REQ-07)', () => {
  it('OK on the tile of a computer opens its screen, and the view names it', () => {
    const state = open();

    expect(state.computer).toMatchObject({ hostId: HOST, body: 'grid', gameId: 1 });
    expect(viewOf(state)).toEqual({ view: 'computer', hostId: HOST });
  });

  it('a click on the tile opens it too', () => {
    const state = applyMoonlight(home, moonlight(computer()), apps, 0);

    expect(applyClick(state, apps, { kind: 'tile', appId: HOST }).state.computer?.hostId).toBe(HOST);
  });

  it.each(['long', 'repeat'] as const)('OK (%s) opens nothing', (phase) => {
    const state = applyMoonlight(home, moonlight(computer()), apps, 0);

    expect(key(state, 'ok', 0, phase)).toEqual({ state });
  });

  it('OK does nothing for a computer that moonlight does not have', () => {
    expect(key(home, 'ok')).toEqual({ state: home });
    const other = applyMoonlight(home, moonlight(computer({ hostId: 'host-2' })), apps, 0);
    expect(key(other, 'ok')).toEqual({ state: other });
  });

  it('Back returns to the same tile, and the view is the Game tab', () => {
    const state = press(open(), 'right', 'back');

    expect(state).toMatchObject({ computer: null, focusedAppId: HOST, zone: 'tiles', activeTab: 'game' });
    expect(viewOf(state)).toEqual({ view: 'home', tab: 'game' });
  });

  it('a computer that leaves moonlight leaves the Game tab', () => {
    const state = applyMoonlight(open(), moonlight(), [tile('other')], 0);

    expect(state).toMatchObject({ computer: null, activeTab: 'game', focusedAppId: 'other' });
  });
});

describe('the grid (E03-REQ-07)', () => {
  it('the arrows stop at the edges, and Down to a shorter row goes to its last cover', () => {
    const at = (...kinds: Action['kind'][]) => focus(press(open(), ...kinds));

    expect(at('left')).toBe(1);
    expect(at('up')).toBe(1);
    expect(at('right', 'right', 'right', 'right', 'right', 'right', 'right')).toBe(6);
    expect(at('down')).toBe(7);
    expect(at('right', 'right', 'right', 'down', 'down')).toBe(14);
    expect(at('down', 'down', 'down')).toBe(13);
    expect(at('down', 'right', 'up')).toBe(2);
    expect(focus(key(open(), 'right', 0, 'repeat').state)).toBe(2);
  });

  it('OK on a cover starts the game, and long OK opens its menu and sends nothing', () => {
    const state = press(open(), 'right');

    expect(key(state, 'ok').intent).toEqual({ type: 'launchGame', requestId: 'g1', hostId: HOST, gameId: 2 });
    const long = key(state, 'ok', 0, 'long');
    expect(long.intent).toBeUndefined();
    expect(long.state.computer?.menu).toEqual({ gameId: 2, item: 'start' });
  });

  it('a click moves the focus to the cover and starts the game', () => {
    const step = applyClick(open(), apps, { kind: 'game', gameId: 9 });

    expect(focus(step.state)).toBe(9);
    expect(step.intent).toEqual({ type: 'launchGame', requestId: 'g1', hostId: HOST, gameId: 9 });
  });

  it('keeps the last chosen game of the computer for the next opening', () => {
    const state = press(open(), 'right', 'right', 'back', 'ok');

    expect(focus(state)).toBe(3);
  });

  it('a game that leaves the list leaves the focus on its neighbour, and OK and click wait 500 ms', () => {
    const state = press(open({ state: 'on' }), 'right');
    const next = update(state, { games: games(14).filter((game) => game.gameId !== 2) });

    expect(focus(next)).toBe(3);
    expect(next.computer!.blockedUntil).toBe(1000 + BLOCK_MS);
    expect(applyClick(next, apps, { kind: 'game', gameId: 7 }, undefined, null, false, 1499).state.computer!.gameId).toBe(3);
    expect(applyClick(next, apps, { kind: 'game', gameId: 7 }, undefined, null, false, 1500).state.computer!.gameId).toBe(7);
  });

  it('the last cover that goes leaves the focus on the new last one', () => {
    const state = press(open({ games: games(3) }), 'right', 'right');

    expect(focus(update(state, { games: games(2) }))).toBe(2);
  });

  it('a new list that keeps the focused game keeps it and does not block', () => {
    const state = press(open(), 'right');
    const next = update(state, { games: games(20).reverse() });

    expect(focus(next)).toBe(2);
    expect(next.computer!.blockedUntil).toBe(0);
    // The arrows go on from the new place of the game.
    expect(next.computer!.gameIndex).toBe(18);
    expect(focus(press(next, 'right'))).toBe(1);
  });

  it('an empty list turns the grid into the message with no focus', () => {
    const next = update(open(), { games: [] });

    expect(next.computer).toMatchObject({ body: 'empty', gameId: null, button: null });
  });
});

describe('the messages (E03-REQ-08)', () => {
  const body = (part: Partial<ShellComputer>, previous: ComputerBody | null = null) => bodyOf(computer(part), previous);

  it.each<[Partial<ShellComputer>, ComputerBody]>([
    [{ games: [], listState: 'none' }, 'loading'],
    [{ games: [], listState: 'reading' }, 'loading'],
    [{ games: [], listState: 'failed' }, 'failed'],
    [{ games: [], listState: 'listDenied' }, 'denied'],
    [{ games: [] }, 'empty'],
    [{ state: 'off' }, 'off'],
    [{ state: 'unpaired' }, 'unpaired'],
    [{ state: 'off', games: [], listState: 'failed' }, 'off'],
    [{ state: 'checking' }, 'grid'],
    [{ listState: 'failed' }, 'grid'],
    [{ listState: 'listDenied' }, 'grid'],
  ])('%j opens as %s', (part, expected) => {
    expect(body(part)).toBe(expected);
  });

  it('an open grid stays when the computer stops answering; only the line changes', () => {
    const state = press(open(), 'right');
    const next = update(state, { state: 'off' });

    expect(next.computer).toEqual(state.computer);
    expect(shownComputer(next)!.state).toBe('off');
  });

  it('the message of the state stays while the computer is checked, and the buttons stay', () => {
    const off = press(open({ state: 'off' }), 'right');
    const checking = update(off, { state: 'checking' });

    expect(off.computer).toMatchObject({ body: 'off', button: 'openMoonlight' });
    expect(checking.computer).toEqual(off.computer);
  });

  it('a computer that answers gives the grid with the focus on the first cover, and OK waits 500 ms', () => {
    const next = update(open({ state: 'off' }), {});

    expect(next.computer).toMatchObject({ body: 'grid', gameId: 1, blockedUntil: 1000 + BLOCK_MS });
  });

  it('a computer that answers with no known game reads them first', () => {
    const next = update(open({ state: 'off', games: [], listState: 'none' }), { games: [], listState: 'reading' });

    expect(next.computer).toMatchObject({ body: 'loading', button: null });
  });

  it('the first read gives no focus and then the first cover', () => {
    const loading = open({ games: [], listState: 'reading' });
    const grid = update(loading, {});

    expect(focus(loading)).toBeNull();
    expect(focus(grid)).toBe(1);
  });

  it('a failed first read gives two buttons with the focus on the first', () => {
    const next = update(open({ games: [], listState: 'reading' }), { games: [], listState: 'failed' });

    expect(next.computer).toMatchObject({ body: 'failed', button: 'tryAgain' });
    expect(focus(press(next, 'right'))).toBe('openMoonlight');
    expect(focus(press(next, 'right', 'right'))).toBe('openMoonlight');
    expect(focus(press(next, 'right', 'left'))).toBe('tryAgain');
    expect(focus(press(next, 'down'))).toBe('tryAgain');
  });

  it.each<Partial<ShellComputer>>([{ state: 'off' }, { games: [], listState: 'failed' }, { games: [], listState: 'listDenied' }])('the first button of %j asks this computer again', (part) => {
    expect(key(open(part), 'ok').intent).toEqual({ type: 'refreshHosts', hostId: HOST });
  });

  it.each(['long', 'repeat'] as const)('OK (%s) on a button sends nothing', (phase) => {
    expect(key(open({ state: 'off' }), 'ok', 0, phase).intent).toBeUndefined();
  });

  it('Open Moonlight sends openMoonlight from the second button and from the only one', () => {
    expect(key(press(open({ state: 'off' }), 'right'), 'ok').intent).toEqual({ type: 'openMoonlight' });
    expect(key(open({ state: 'unpaired' }), 'ok').intent).toEqual({ type: 'openMoonlight' });
  });

  it('OK and click do nothing for 500 ms after the message changes', () => {
    const next = update(open(), { games: [], listState: 'ready' });
    const off = update(next, { games: [], state: 'off' }, 2000);

    expect(key(off, 'ok', 2499).intent).toBeUndefined();
    expect(applyClick(off, apps, { kind: 'computerButton', button: 'checkAgain' }, undefined, null, false, 2499).intent).toBeUndefined();
    expect(key(off, 'ok', 2500).intent).toEqual({ type: 'refreshHosts', hostId: HOST });
  });

  it('a click on a button presses it; a target of the home screen does nothing', () => {
    const off = open({ state: 'off' });

    expect(applyClick(off, apps, { kind: 'computerButton', button: 'openMoonlight' }).intent).toEqual({ type: 'openMoonlight' });
    expect(applyClick(off, apps, { kind: 'computerButton', button: 'tryAgain' })).toMatchObject({ state: off });
    expect(applyClick(off, apps, { kind: 'tile', appId: 'other' })).toEqual({ state: off });
    expect(applyClick(off, apps, { kind: 'computerButton', button: 'checkAgain' }, undefined, null, true)).toEqual({ state: off });
  });

  it('a late click on a target of the screen after it closed does nothing', () => {
    expect(applyClick(home, apps, { kind: 'game', gameId: 1 })).toEqual({ state: home });
  });
});

describe('the Moonlight window (E03-REQ-09)', () => {
  const opened = () => key(press(open({ state: 'off' }), 'right'), 'ok').state;
  const home_ = (state: FocusState, fromAppId: string | null) => applyAction(state, apps, action('home', 'press', fromAppId)).state;
  const request = (state: FocusState, target: string) =>
    applyFocusRequest(state, { rev: 2, screen: 'placeholder', configErrors: [], apps, focusRequest: { target, seq: 2 }, shellOsk: false, update: { available: false, version: null, phase: 'idle' }, userName: '', computersUnreadable: false, configRecovery: null });

  it('its Home and its end keep the screen that opened it', () => {
    expect(home_(opened(), WHOLE).computer).not.toBeNull();
    const after = request(opened(), WHOLE);
    expect(after).toMatchObject({ focusedAppId: HOST, appliedSeq: 2 });
    expect(after.computer).not.toBeNull();
  });

  it('its Home and its end keep the screen also when the computer answered in the meantime', () => {
    const changed = update(opened(), {});

    expect(changed.computer!.body).toBe('grid');
    expect(home_(changed, WHOLE).computer).not.toBeNull();
    expect(request(changed, WHOLE).computer).not.toBeNull();
  });

  it('any other Home closes the screen and focuses the tile of the computer', () => {
    expect(home_(opened(), 'other')).toMatchObject({ computer: null, focusedAppId: HOST });
    expect(home_(opened(), null).computer).toBeNull();
    expect(home_(open({ state: 'off' }), WHOLE).computer).toBeNull();
  });

  it('a focus request of another app, or of the window that this screen did not open, closes it', () => {
    expect(request(opened(), 'other')).toMatchObject({ computer: null, focusedAppId: 'other' });
    expect(request(open(), WHOLE).computer).toBeNull();
    expect(request(open(), 'default').computer).toBeNull();
  });
});

describe('the session bar (E03-REQ-13, E03-REQ-14)', () => {
  const running = { gameId: 2, title: 'TEST-GAME-2' };
  const session = (part: Partial<NonNullable<ShellMoonlight['session']>> = {}) => ({ hostId: HOST, gameId: 2, title: 'TEST-GAME-2', background: true, gameEnded: false, ...part });
  const lost = { hostId: HOST, gameId: 3, outcome: 'lost' as const, otherGameTitle: null };
  const failed = { hostId: HOST, gameId: 3, outcome: 'startFailed' as const, otherGameTitle: null };

  const message = (part: Partial<ShellComputer> = {}, extra: Partial<ShellMoonlight> = {}): ShellMoonlight => ({ ...moonlight(computer(part)), ...extra });
  const enter = (part: Partial<ShellComputer> = {}, extra: Partial<ShellMoonlight> = {}) => key(applyMoonlight(home, message(part, extra), apps, 0), 'ok').state;
  const next = (state: FocusState, part: Partial<ShellComputer> = {}, extra: Partial<ShellMoonlight> = {}, now = 1000) =>
    applyMoonlight(state, message(part, extra), apps, now);
  const bar = (state: FocusState) => state.computer?.bar ?? null;
  const sent = (state: FocusState, now = 0) => key(state, 'ok', now).intent;

  it.each<[string, Partial<ShellComputer>, Partial<ShellMoonlight>, string, number | null]>([
    ['a running game', { running }, {}, 'backToGame', 2],
    ['the live session', { running }, { session: session() }, 'backToGame', null],
    ['the picture of an ended game', {}, { session: session({ gameEnded: true }) }, 'backToPicture', null],
    ['a lost connection', {}, { lastOutcome: lost }, 'backToGame', 3],
    ['a failed start before the running game', { running }, { lastOutcome: failed }, 'tryAgain', 3],
  ])('the screen opens on the bar of %s', (_, part, extra, button, gameId) => {
    const state = enter(part, extra);

    expect(bar(state)).toBe(button);
    expect(sent(state)).toEqual({ type: 'launchGame', requestId: 'g1', hostId: HOST, gameId });
  });

  it('a computer with no session and no outcome has no bar, and Up stays on the first row', () => {
    const state = enter({}, { lastOutcome: { ...lost, hostId: 'host-2' }, session: session({ hostId: 'host-2' }) });

    expect(bar(state)).toBeNull();
    expect(bar(press(state, 'up'))).toBeNull();
  });

  it('the arrows go between the buttons of the bar, down to the last chosen game and up from the first row', () => {
    const state = enter({}, { lastOutcome: failed });

    expect(bar(press(state, 'right'))).toBe('openMoonlight');
    expect(sent(press(state, 'right'))).toEqual({ type: 'openMoonlight' });
    expect(bar(press(state, 'right', 'right'))).toBe('openMoonlight');
    expect(bar(press(state, 'right', 'left'))).toBe('tryAgain');
    expect(press(state, 'down', 'right').computer).toMatchObject({ bar: null, gameId: 2 });
    expect(bar(press(state, 'down', 'right', 'up'))).toBe('tryAgain');
    expect(bar(press(state, 'down', 'down', 'up'))).toBeNull();
  });

  it('Up from the buttons of a message goes to the bar, and Down comes back', () => {
    const state = enter({ state: 'off', games: [] }, { lastOutcome: lost });

    expect(bar(state)).toBe('backToGame');
    expect(press(state, 'down').computer).toMatchObject({ bar: null, button: 'checkAgain' });
    expect(bar(press(state, 'down', 'up'))).toBe('backToGame');
  });

  it('a click on a button of the bar presses it', () => {
    const state = enter({}, { lastOutcome: failed });

    expect(applyClick(state, apps, { kind: 'barButton', button: 'openMoonlight' }).intent).toEqual({ type: 'openMoonlight' });
    expect(applyClick(state, apps, { kind: 'barButton', button: 'backToGame' }).intent).toBeUndefined();
  });

  it('a click on a cover takes the focus from the bar and starts that game', () => {
    const step = applyClick(enter({}, { lastOutcome: failed }), apps, { kind: 'game', gameId: 2 });

    expect(step.state.computer).toMatchObject({ bar: null, gameId: 2 });
    expect(step.intent).toMatchObject({ type: 'launchGame', gameId: 2 });
  });

  it('a bar that appears or goes does not move the focus of the grid', () => {
    const state = press(enter(), 'right');
    const shown = next(state, { running });

    expect(shown.computer).toEqual(state.computer);
    expect(next(shown).computer).toEqual(state.computer);
  });

  it('a focused button that goes leaves the focus on the first button or on the game, and OK waits 500 ms', () => {
    const state = enter({}, { lastOutcome: failed });
    const other = next(press(state, 'right'), {}, { lastOutcome: lost });
    const gone = next(state);

    expect(other.computer).toMatchObject({ bar: 'backToGame', blockedUntil: 1000 + BLOCK_MS });
    expect(gone.computer).toMatchObject({ bar: null, gameId: 1, blockedUntil: 1000 + BLOCK_MS });
    expect(sent(gone, 1499)).toBeUndefined();
  });

  it('the second sentence that goes leaves the focus and does not block', () => {
    const state = press(enter({}, { lastOutcome: { ...failed, otherGameTitle: 'TEST-GAME-2' } }), 'right');

    expect(next(state, {}, { lastOutcome: failed }).computer).toEqual(state.computer);
  });

  it('a screen that opens while the computer is checked takes the start focus with the first state, and blocks OK', () => {
    const checking = enter({ state: 'checking' });
    const known = next(checking, { running });

    expect(bar(checking)).toBeNull();
    expect(known.computer).toMatchObject({ bar: 'backToGame', entry: false, blockedUntil: 1000 + BLOCK_MS });
  });

  it('an Action of the user ends the wait for the start focus', () => {
    const checking = press(enter({ state: 'checking' }), 'right');

    expect(next(checking, { running }).computer).toMatchObject({ bar: null, gameId: 2 });
  });

  const request = (state: FocusState, gameId: number | null) =>
    applyFocusRequest(state, { rev: 3, screen: 'placeholder', configErrors: [], apps, focusRequest: { target: HOST, seq: 2, gameId }, shellOsk: false, update: { available: false, version: null, phase: 'idle' }, userName: '', computersUnreadable: false, configRecovery: null });

  it.each([true, false])('the end of a game in the foreground brings the screen back at that game (screen open: %s)', (opened) => {
    const start = opened ? enter() : applyMoonlight(home, message(), apps, 0);
    const back = next(request(start, 5), {}, { lastOutcome: lost });

    expect(back.computer).toMatchObject({ hostId: HOST, gameId: 5, bar: 'backToGame', entry: false, blockedUntil: 1000 + BLOCK_MS });
    expect(viewOf(back)).toEqual({ view: 'computer', hostId: HOST });
  });

  it('a focus request with no game closes the screen', () => {
    expect(request(enter(), null).computer).toBeNull();
  });

  it.each(['computerOff', 'computerUnpaired'] as const)('a launch that finds the computer %s turns the grid into the message', (errorCode) => {
    const launched = key(enter(), 'ok').state;
    const state = errorCode === 'computerOff' ? 'off' : 'unpaired';
    const changed = next(launched, { state });
    const result = applyGameResult(changed, { requestId: 'g1', action: 'launch', ok: false, errorCode, conflict: null }, 3000);

    expect(changed.computer!.body).toBe('grid');
    expect(result.computer).toMatchObject({ body: state, button: errorCode === 'computerOff' ? 'checkAgain' : 'openMoonlight', blockedUntil: 3000 + BLOCK_MS });
  });

  it('a client that does not close gives its game in the line; a result of another request changes nothing', () => {
    const launched = key(press(next(enter(), {}, { session: session() }, 0), 'down', 'right'), 'ok').state;
    const failure = { action: 'launch' as const, ok: false, errorCode: 'appCloseFailed' as const, conflict: null };

    expect(applyGameResult(launched, { ...failure, requestId: 'g9' }, 0)).toEqual(launched);
    expect(applyGameResult(launched, { ...failure, requestId: 'g1' }, 0).computer).toMatchObject({ closeFailed: { kind: 'client', title: 'TEST-GAME-2' }, requested: null });
    // Core can drop the session before the answer arrives: the line keeps the title.
    const ended = next(launched, {}, { session: null }, 0);
    expect(applyGameResult(ended, { ...failure, requestId: 'g1' }, 0).computer).toMatchObject({ closeFailed: { title: 'TEST-GAME-2' } });
  });

  it('a second OK before the answer does not replace the request that the screen waits for', () => {
    const once = key(enter(), 'ok').state;
    const twice = key(once, 'ok');

    expect(twice.intent).toMatchObject({ type: 'launchGame', requestId: 'g2' });
    expect(twice.state.computer!.requested).toBe('g1');
  });

  it('the Home of the window that "Open Moonlight" of the bar opened keeps the screen', () => {
    const opened = key(press(enter({}, { lastOutcome: failed }), 'right'), 'ok').state;
    const after = applyAction(opened, apps, action('home', 'press', WHOLE), undefined, null, 0).state;

    expect(after.computer?.hostId).toBe(HOST);
  });

  it('a new launch forgets the earlier failures of the line', () => {
    const state = key(enter(), 'ok').state;
    const failure = applyGameResult(state, { requestId: 'g1', action: 'launch', ok: false, errorCode: 'appCloseFailed', conflict: null }, 0);

    expect(key(failure, 'ok').state.computer).toMatchObject({ closeFailed: null, requested: 'g2' });
  });

  it('"Check again" forgets the line of a client that did not close', () => {
    const state = key(enter({ state: 'off' }, { lastOutcome: lost }), 'ok').state;
    const failure = applyGameResult(state, { requestId: 'g1', action: 'launch', ok: false, errorCode: 'appCloseFailed', conflict: null }, 0);
    const again = key(press(failure, 'down'), 'ok');

    expect(failure.computer!.closeFailed).not.toBeNull();
    expect(again.intent).toEqual({ type: 'refreshHosts', hostId: HOST });
    expect(again.state.computer!.closeFailed).toBeNull();
  });

  describe('the disconnect and the end of a game (E03-REQ-16)', () => {
    const asleep = session();
    /** The bar of a game that runs in the background: [Back to the game], [Disconnect], [End the game], with the focus on the first. */
    const inBackground = () => enter({ running }, { session: asleep });
    /** The same screen with the question before the end of the game. */
    const asked = () => key(press(inBackground(), 'right', 'right'), 'ok').state;
    const ending = { hostId: HOST, gameId: 2 };

    it.each<[string, Partial<ShellComputer>, Partial<ShellMoonlight>, string[], number | null]>([
      ['a running game with no picture', { running }, {}, ['backToGame', 'endGame'], 2],
      ['a game in the background', { running }, { session: asleep }, ['backToGame', 'disconnect', 'endGame'], 2],
      ['a session before the computer names its game', {}, { session: asleep }, ['backToGame', 'disconnect', 'endGame'], 2],
      ['the picture of an ended game', {}, { session: session({ gameEnded: true }) }, ['backToPicture', 'disconnect'], null],
      ['a game that closes, before a failed start', { running }, { endingGame: ending, lastOutcome: failed }, [], null],
      ['the game of another computer that closes', { running }, { endingGame: { ...ending, hostId: 'host-2' } }, ['backToGame', 'endGame'], 2],
    ])('the bar of %s has its buttons', (_, part, extra, buttons, endGameId) => {
      expect(sessionBar(message(part, extra), HOST)).toMatchObject({ buttons, endGameId });
    });

    it('"Disconnect" sends disconnectGame, and only a client that does not close gives a line', () => {
      const step = key(press(inBackground(), 'right'), 'ok');
      const result = { requestId: 'g1', action: 'disconnect' as const, ok: false, errorCode: 'appCloseFailed' as const, conflict: null };

      expect(step.intent).toEqual({ type: 'disconnectGame', requestId: 'g1', hostId: HOST });
      expect(applyGameResult(step.state, result, 0).computer).toMatchObject({ disconnecting: null, closeFailed: { kind: 'client', title: 'TEST-GAME-2' } });
      expect(applyGameResult(step.state, { ...result, ok: true, errorCode: null }, 0).computer).toMatchObject({ disconnecting: null, closeFailed: null });
      expect(applyGameResult(step.state, { ...result, requestId: 'g9' }, 0)).toEqual(step.state);
      // The disconnect does not take the place of a request that the screen waits for.
      expect(step.state.computer!.requested).toBeNull();
    });

    it('a second "Disconnect" before the answer keeps the request whose failure counts', () => {
      const first = key(press(inBackground(), 'right'), 'ok');
      const second = key(first.state, 'ok');

      expect(second.intent).toEqual({ type: 'disconnectGame', requestId: 'g2', hostId: HOST });
      expect(second.state.computer!.disconnecting).toBe('g1');
    });

    it('"End the game" asks first, with the focus on "Cancel"', () => {
      const state = asked();

      expect(state.computer).toMatchObject({ dialog: { kind: 'endGame', gameId: 2, focus: 'cancel' }, bar: 'endGame' });
      expect(key(state, 'ok').intent).toBeUndefined();
      expect(key(state, 'ok').state.computer!.dialog).toBeNull();
      expect(key(state, 'back').state.computer).toMatchObject({ dialog: null, bar: 'endGame' });
      expect(press(state, 'up', 'left', 'right').computer).toMatchObject({ dialog: { focus: 'cancel' }, bar: 'endGame' });
      expect(press(state, 'down', 'down').computer!.dialog!.focus).toBe('confirm');
      expect(key(state, 'home').state.computer).toBeNull();
    });

    it('a confirmed end sends endGame, and "Closing…" takes the buttons and gives the focus to the grid', () => {
      const step = key(press(asked(), 'down'), 'ok');
      const closing = next(step.state, { running }, { session: asleep, endingGame: ending });

      expect(step.intent).toEqual({ type: 'endGame', requestId: 'g1', hostId: HOST, gameId: 2 });
      expect(step.state.computer).toMatchObject({ dialog: null, requested: 'g1' });
      expect(closing.computer).toMatchObject({ bar: null, gameId: 1, blockedUntil: 1000 + BLOCK_MS });
    });

    it('an end that fails says under the name to end the game on the computer, until the next request', () => {
      const step = key(press(asked(), 'down'), 'ok');
      const failure = applyGameResult(step.state, { requestId: 'g1', action: 'end', ok: false, errorCode: 'endFailed', conflict: null }, 0);

      expect(failure.computer).toMatchObject({ closeFailed: { kind: 'game' }, requested: null });
      expect(key(failure, 'ok').state.computer!.dialog).not.toBeNull();
      expect(key(press(failure, 'left', 'left'), 'ok').state.computer!.closeFailed).toBeNull();
    });

    it('the focus of "End the game" that goes stands on "Disconnect"', () => {
      const state = press(inBackground(), 'right', 'right');
      const picture = next(state, {}, { session: session({ gameEnded: true }) });

      expect(picture.computer).toMatchObject({ bar: 'disconnect', blockedUntil: 1000 + BLOCK_MS });
    });

    it.each<[string, Partial<ShellComputer>, Partial<ShellMoonlight>]>([
      ['the game ends on the computer', {}, { session: session({ gameEnded: true }) }],
      ['the computer runs another game', { running: { gameId: 3, title: 'TEST-GAME-3' } }, {}],
      ['another end closes it', { running }, { session: asleep, endingGame: ending }],
      ['the grid turns into a message', { state: 'off', games: [] }, { session: asleep }],
    ])('the question of the end closes when %s, and OK waits 500 ms', (_, part, extra) => {
      const changed = next(asked(), part, extra);

      expect(changed.computer).toMatchObject({ dialog: null, blockedUntil: 1000 + BLOCK_MS });
    });

    it('the question that opened above a message stays with the next message', () => {
      const program = { state: 'outdated' } as ShellMoonlight['program'];
      const state = key(press(enter({ running }, { session: asleep, program }), 'right', 'right'), 'ok').state;

      expect(state.computer).toMatchObject({ body: 'outdated', dialog: { kind: 'endGame', gameId: 2 } });
      expect(next(state, { running }, { session: asleep, program }).computer!.dialog).toEqual(state.computer!.dialog);
      expect(next(state, {}, { session: session({ gameEnded: true }), program }).computer!.dialog).toBeNull();
    });

    it('"Disconnect" forgets an earlier failure of Moonlight, so the line of its own failure shows', () => {
      const openFailure = { seq: 4, reason: 'startFailed' } as unknown as ShellMoonlight['openFailure'];
      const state = press(enter({ running }, { session: asleep, openFailure }), 'right');
      const shown = { ...state, computer: { ...state.computer!, failedAfter: 3 } };

      expect(key(shown, 'ok').state.computer!.failedAfter).toBe(4);
    });

    it('a new message with the same game keeps the question', () => {
      expect(next(asked(), { running }, { session: asleep }).computer!.dialog).toEqual(asked().computer!.dialog);
    });
  });

  describe('another game on the computer (E03-REQ-16)', () => {
    const conflict = { requestId: 'g1', action: 'launch' as const, ok: false, errorCode: null, conflict: { gameId: 2, title: 'TEST-GAME-2' } };
    /** OK on the first cover while the computer runs game 2, and the answer at 1000. */
    const asked = () => applyGameResult(key(press(enter({ running }), 'down'), 'ok').state, conflict, 1000);
    const at = 1000 + BLOCK_MS;

    it('opens its dialog with the focus on "Back to the running game", and OK and click wait 500 ms', () => {
      const state = asked();

      expect(state.computer!.dialog).toEqual({ kind: 'otherGame', running: conflict.conflict, gameId: 1, focus: 'back' });
      expect(sent(state, at - 1)).toBeUndefined();
      expect(applyClick(state, apps, { kind: 'gameDialog', option: 'replace' }, undefined, null, false, at - 1).intent).toBeUndefined();
      expect(sent(state, at)).toEqual({ type: 'launchGame', requestId: 'g2', hostId: HOST, gameId: 2 });
    });

    it('"End it and start the new one" sends the asked game with replaceRunning', () => {
      const step = key(press(asked(), 'down'), 'ok', at);
      const click = applyClick(asked(), apps, { kind: 'gameDialog', option: 'replace' }, undefined, null, false, at);

      expect(step.intent).toEqual({ type: 'launchGame', requestId: 'g2', hostId: HOST, gameId: 1, replaceRunning: true });
      expect(click.intent).toEqual(step.intent);
      expect(step.state.computer).toMatchObject({ dialog: null, requested: 'g2', requestedGame: 1 });
    });

    it('"Cancel" and Back close it and send nothing', () => {
      for (const step of [key(press(asked(), 'down', 'down'), 'ok', at), key(asked(), 'back', at)]) {
        expect(step.intent).toBeUndefined();
        expect(step.state.computer).toMatchObject({ dialog: null, hostId: HOST });
      }
    });

    it('opens only for the request of this screen, and closes when the grid turns into a message', () => {
      const launched = key(press(enter({ running }), 'down'), 'ok').state;

      expect(applyGameResult(launched, { ...conflict, requestId: 'g9' }, 0)).toEqual(launched);
      expect(next(asked(), { state: 'off', games: [] }).computer!.dialog).toBeNull();
      // The game of the other computer can go while the question stands: the answer of Core decides then.
      expect(next(asked()).computer!.dialog).not.toBeNull();
    });

    it('opens above a message too, and stays there', () => {
      const program = { state: 'outdated' } as ShellMoonlight['program'];
      const refused = applyGameResult(key(enter({ running }, { program }), 'ok').state, { ...conflict, conflict: { gameId: 3, title: null } }, 0);

      expect(refused.computer).toMatchObject({ body: 'outdated', dialog: { kind: 'otherGame', gameId: 2 } });
      expect(next(refused, { running }, { program }).computer!.dialog).toEqual(refused.computer!.dialog);
    });

    it('after "Try again" of a failed start, "Cancel" keeps the bar with the name of the other game', () => {
      const bar = { ...failed, otherGameTitle: 'TEST-GAME-2' };
      const retried = key(enter({}, { lastOutcome: bar }), 'ok').state;
      const refused = applyGameResult(retried, conflict, 0);
      const cancelled = key(press(refused, 'down', 'down'), 'ok', BLOCK_MS).state;

      expect(refused.computer!.dialog).toMatchObject({ gameId: 3 });
      expect(cancelled.computer).toMatchObject({ dialog: null, bar: 'tryAgain' });
      expect(sessionBar(cancelled.moonlight, HOST)).toMatchObject({ kind: 'startFailed', otherGame: 'TEST-GAME-2' });
    });
  });

  it('nothing sends endGame or replaceRunning before the confirmation (E03-REQ-16)', () => {
    const conflict = { requestId: 'g1', action: 'launch' as const, ok: false, errorCode: null, conflict: { gameId: 2, title: 'TEST-GAME-2' } };
    const onBar = press(enter({ running }, { session: session() }), 'right', 'right');
    const endQuestion = key(onBar, 'ok').state;
    const otherQuestion = applyGameResult(key(press(enter({ running }), 'down'), 'ok').state, conflict, 0);
    const targets: ClickTarget[] = [
      { kind: 'game', gameId: 1 },
      { kind: 'barButton', button: 'endGame' },
      { kind: 'barButton', button: 'backToGame' },
      { kind: 'barButton', button: 'disconnect' },
      { kind: 'computerButton', button: 'checkAgain' },
      { kind: 'gameDialog', option: 'cancel' },
      { kind: 'gameDialog', option: 'back' },
      { kind: 'menuBackdrop' },
    ];
    const kinds: Action['kind'][] = ['left', 'right', 'up', 'down', 'back', 'home', 'ok'];
    const phases: Action['phase'][] = ['press', 'long', 'repeat'];

    for (const state of [onBar, endQuestion, otherQuestion]) {
      const steps = [
        ...targets.map((target) => applyClick(state, apps, target, undefined, null, false, 1000)),
        ...kinds.flatMap((kind) => phases.map((phase) => key(state, kind, 1000, phase))),
      ];
      for (const step of steps) {
        expect(step.intent).not.toMatchObject({ type: 'endGame' });
        expect(step.intent).not.toMatchObject({ replaceRunning: true });
      }
    }
    // A click on an option that the open dialog does not have does nothing.
    expect(applyClick(endQuestion, apps, { kind: 'gameDialog', option: 'replace' }, undefined, null, false, 1000).state).toEqual(endQuestion);
    expect(applyClick(onBar, apps, { kind: 'gameDialog', option: 'confirm' }, undefined, null, false, 1000).intent).toBeUndefined();
  });
});
