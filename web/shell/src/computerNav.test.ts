import { describe, expect, it } from 'vitest';
import type { Action } from '../../contracts/generated/action';
import type { ShellComputer, ShellMoonlight } from '../../contracts/generated/shell-moonlight';
import type { ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import { BLOCK_MS, bodyOf, type ComputerBody } from './computerNav';
import { applyAction, applyClick, applyFocusRequest, applyMoonlight, initialFocusState, shownComputer, viewOf, type FocusState } from './focus';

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
});
const apps = [tile(HOST, 'game', { state: 'on', game: null }), tile('other')];

const games = (count: number) => Array.from({ length: count }, (_, index) => ({ gameId: index + 1, title: `TEST-GAME-${index + 1}`, cover: null }));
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

  it.each(['press', 'long'] as const)('OK (%s) on a cover sends nothing', (phase) => {
    const state = open();

    expect(key(state, 'ok', 0, phase)).toEqual({ state, intent: undefined });
  });

  it('a click moves the focus to the cover and sends nothing', () => {
    const step = applyClick(open(), apps, { kind: 'game', gameId: 9 });

    expect(focus(step.state)).toBe(9);
    expect(step.intent).toBeUndefined();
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
