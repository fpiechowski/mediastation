// @vitest-environment jsdom
import { act } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { App } from './App';

// The view message of the Shell (AD-26): the host asks the computers of Moonlight only while they are on the screen (AD-29).

type Listener = (event: { data: unknown }) => void;

const app = (appId: string, category: string) => ({
  appId,
  category,
  state: 'notRunning',
  title: appId,
  icon: null,
  type: 'web',
  contentTitle: null,
  unavailableReason: null,
  computer: null,
  otherGameTitle: null,
  pinnedGame: null,
});

const snapshot = (rev: number) => ({
  v: 1,
  type: 'snapshot',
  payload: {
    rev,
    screen: 'placeholder',
    configErrors: [],
    apps: [app('netflix', 'video'), app('moonlight-pc', 'game')],
    focusRequest: null,
    shellOsk: false,
    update: { available: false, version: null, phase: 'idle' },
    userName: 'Ola',
    computersUnreadable: false,
    configRecovery: null,
  },
});

describe('the view that the Shell draws', () => {
  let listener: Listener | undefined;
  const postMessage = vi.fn();
  let container: HTMLDivElement;
  let root: Root;

  const emit = (data: unknown) => act(() => listener?.({ data }));
  const sent = () => postMessage.mock.calls.map(([envelope]) => [envelope.type, envelope.payload]);
  const clickTab = (index: number) => act(() => container.querySelectorAll<HTMLElement>('.tab')[index]!.click());

  beforeEach(() => {
    vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true);
    postMessage.mockClear();
    Object.assign(window, {
      chrome: { webview: { postMessage, addEventListener: (_: string, l: Listener) => (listener = l), removeEventListener: () => {} } },
    });
    container = document.createElement('div');
    document.body.appendChild(container);
    root = createRoot(container);
    act(() => root.render(<App />));
  });

  afterEach(() => {
    act(() => root.unmount());
    container.remove();
    vi.unstubAllGlobals();
  });

  it('goes exactly once after ready, when the first snapshot is on the screen', () => {
    expect(sent()).toEqual([['ready', null]]);

    emit(snapshot(1));
    emit(snapshot(2));

    expect(sent()).toEqual([
      ['ready', null],
      ['viewChanged', { view: 'home', tab: 'video' }],
    ]);
  });

  it('goes again only when the screen or the tab changes', () => {
    emit(snapshot(1));
    postMessage.mockClear();

    clickTab(0);
    expect(sent()).toEqual([]);

    // The third tab is Game.
    clickTab(2);
    emit(snapshot(2));
    clickTab(2);

    expect(sent()).toEqual([['viewChanged', { view: 'home', tab: 'game' }]]);
  });

  it('names the computer of the open screen, and goes back to the Game tab', () => {
    const host = { ...app('host-1', 'game'), type: 'moonlight', computer: { state: 'on', game: null } };
    const computers = [{ hostId: 'host-1', name: 'TEST-PC-1', state: 'on', listState: 'ready', games: [{ gameId: 1, title: 'TEST-GAME-1', cover: null, pinnedAppId: null }] }];
    const first = snapshot(1);
    emit({ ...first, payload: { ...first.payload, apps: [host] } });
    clickTab(2);
    emit({ v: 1, type: 'moonlight', payload: { rev: 1, moonlightAppId: 'moonlight', linkAppId: null, refreshing: false, program: null, openFailure: null, computers } });
    postMessage.mockClear();

    emit({ v: 1, type: 'action', payload: { kind: 'down', phase: 'press', source: 'keyboard', tsMono: 1 } });
    emit({ v: 1, type: 'action', payload: { kind: 'ok', phase: 'press', source: 'keyboard', tsMono: 2 } });
    expect(container.querySelector('.computer__name')!.textContent).toBe('TEST-PC-1');
    emit({ v: 1, type: 'action', payload: { kind: 'back', phase: 'press', source: 'keyboard', tsMono: 3 } });

    expect(container.querySelector('.computer')).toBeNull();
    expect(sent()).toEqual([
      ['viewChanged', { view: 'computer', hostId: 'host-1' }],
      ['viewChanged', { view: 'home', tab: 'game' }],
    ]);
  });

  it('sends only configRecovery while the config error screen covers an open computer screen', () => {
    const host = { ...app('host-1', 'game'), type: 'moonlight', computer: { state: 'on', game: null } };
    const computers = [{ hostId: 'host-1', name: 'TEST-PC-1', state: 'on', listState: 'ready', games: [{ gameId: 1, title: 'TEST-GAME-1', cover: null, pinnedAppId: null }] }];
    const moonlight = (rev: number) => emit({ v: 1, type: 'moonlight', payload: { rev, moonlightAppId: 'moonlight', linkAppId: null, refreshing: false, program: null, openFailure: null, computers } });
    const press = (kind: string) => emit({ v: 1, type: 'action', payload: { kind, phase: 'press', source: 'keyboard', tsMono: 1 } });
    const first = snapshot(1);
    emit({ ...first, payload: { ...first.payload, apps: [host] } });
    clickTab(2);
    moonlight(1);
    press('down');
    press('ok');
    expect(container.querySelector('.computer')).not.toBeNull();

    const recovery = { language: 'en', folder: 'C:/data/config', firstAction: 'restore', restarting: false };
    const error = snapshot(2);
    emit({ ...error, payload: { ...error.payload, screen: 'configError', apps: [], configRecovery: recovery } });
    moonlight(2);
    postMessage.mockClear();
    press('ok');

    expect(container.querySelector('.computer')).toBeNull();
    expect(container.querySelector('.config-error')).not.toBeNull();
    expect(sent()).toEqual([['configRecovery', { action: 'restore' }]]);
  });

  it.each([
    ['failed', 'Nie udało się otworzyć Moonlight. Spróbuj jeszcze raz.'],
    ['moonlightMissing', 'Nie ma tu Moonlight. Zainstaluj go, a MediaStation znajdzie go sama.'],
  ])('says under the name of the computer why the window did not open (%s), until the next OK (UX-49)', (reason, words) => {
    const host = { ...app('host-1', 'game'), type: 'moonlight', computer: { state: 'unpaired', game: null } };
    const computers = [{ hostId: 'host-1', name: 'TEST-PC-1', state: 'unpaired', listState: 'ready', games: [] }];
    const message = (rev: number, openFailure: object | null) =>
      emit({ v: 1, type: 'moonlight', payload: { rev, moonlightAppId: 'moonlight', linkAppId: null, refreshing: false, program: { state: 'found', version: '6.2.0' }, openFailure, computers } });
    const press = (kind: string) => emit({ v: 1, type: 'action', payload: { kind, phase: 'press', source: 'keyboard', tsMono: 1 } });
    const line = () => container.querySelector('.computer .page-status')!.textContent;
    const first = snapshot(1);
    emit({ ...first, payload: { ...first.payload, apps: [host] } });
    clickTab(2);
    message(1, null);
    press('down');
    press('ok');
    const before = line();
    press('ok');

    message(2, { seq: 1, reason });

    expect(line()).toBe(words);
    expect(container.querySelector('.computer__button--focused')!.textContent).toBe('Otwórz Moonlight');

    press('ok');
    expect(line()).toBe(before);
  });

  it('brings the answer about a game and the failure of Moonlight to the open screen (AD-30)', () => {
    const host = { ...app('host-1', 'game'), type: 'moonlight', computer: { state: 'on', game: null } };
    const message = (rev: number, state: string, openFailure: object | null = null) =>
      emit({
        v: 1,
        type: 'moonlight',
        payload: { rev, moonlightAppId: 'moonlight', linkAppId: null, refreshing: false, program: null, openFailure, computers: [{ hostId: 'host-1', name: 'TEST-PC-1', state, listState: 'ready', games: [{ gameId: 1, title: 'TEST-GAME-1', cover: null, pinnedAppId: null }] }] },
      });
    const press = (kind: string) => emit({ v: 1, type: 'action', payload: { kind, phase: 'press', source: 'keyboard', tsMono: 1 } });
    const first = snapshot(1);
    emit({ ...first, payload: { ...first.payload, apps: [host] } });
    clickTab(2);
    message(1, 'on');
    press('down');
    press('ok');
    press('ok');
    expect(sent()).toContainEqual(['launchGame', { requestId: 'g1', hostId: 'host-1', gameId: 1 }]);

    message(2, 'on', { seq: 1, reason: 'moonlightMissing' });
    expect(container.querySelector('.computer .page-status')!.textContent).toBe('Nie ma tu Moonlight. Zainstaluj go, a MediaStation znajdzie go sama.');

    message(3, 'off', { seq: 1, reason: 'moonlightMissing' });
    emit({ v: 1, type: 'gameResult', payload: { requestId: 'g1', action: 'launch', ok: false, errorCode: 'computerOff', conflict: null } });
    expect(container.querySelector('.computer__heading')!.textContent).toBe('Ten komputer nie odpowiada');
  });

  it('keeps OK and click of the open screen waiting 500 ms after its message changes (AD-29)', () => {
    const clock = vi.spyOn(performance, 'now').mockReturnValue(1000);
    const host = { ...app('host-1', 'game'), type: 'moonlight', computer: { state: 'on', game: null } };
    const message = (rev: number, state: string, games: unknown[]) => ({
      v: 1,
      type: 'moonlight',
      payload: { rev, moonlightAppId: 'moonlight', linkAppId: null, refreshing: false, program: null, openFailure: null, computers: [{ hostId: 'host-1', name: 'TEST-PC-1', state, listState: 'ready', games }] },
    });
    const ok = () => emit({ v: 1, type: 'action', payload: { kind: 'ok', phase: 'press', source: 'keyboard', tsMono: 2 } });
    const click = () => act(() => container.querySelector<HTMLElement>('.computer__button')!.click());
    const first = snapshot(1);
    emit({ ...first, payload: { ...first.payload, apps: [host] } });
    clickTab(2);
    emit(message(1, 'on', [{ gameId: 1, title: 'TEST-GAME-1', cover: null, pinnedAppId: null }]));
    emit({ v: 1, type: 'action', payload: { kind: 'down', phase: 'press', source: 'keyboard', tsMono: 1 } });
    ok();
    emit(message(2, 'off', []));
    postMessage.mockClear();

    clock.mockReturnValue(1499);
    ok();
    click();
    expect(sent()).toEqual([]);

    clock.mockReturnValue(1500);
    ok();
    click();
    expect(sent()).toEqual([
      ['refreshHosts', { hostId: 'host-1' }],
      ['refreshHosts', { hostId: 'host-1' }],
    ]);
    clock.mockRestore();
  });
});

describe('the menu of a pinned tile (E03-REQ-18)', () => {
  let listener: Listener | undefined;
  const postMessage = vi.fn();
  let container: HTMLDivElement;
  let root: Root;

  const emit = (data: unknown) => act(() => listener?.({ data }));
  const press = (kind: string, phase = 'press') => emit({ v: 1, type: 'action', payload: { kind, phase, source: 'keyboard', tsMono: 1 } });

  beforeEach(() => {
    vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true);
    postMessage.mockClear();
    Object.assign(window, {
      chrome: { webview: { postMessage, addEventListener: (_: string, l: Listener) => (listener = l), removeEventListener: () => {} } },
    });
    container = document.createElement('div');
    document.body.appendChild(container);
    root = createRoot(container);
    act(() => root.render(<App />));
  });

  afterEach(() => {
    act(() => root.unmount());
    container.remove();
    vi.unstubAllGlobals();
  });

  it('waits 500 ms after a snapshot moves the focus of the open menu', () => {
    const clock = vi.spyOn(performance, 'now').mockReturnValue(1000);
    const tile = (gameEnded: boolean) => ({
      ...app('game-0000000a', 'game'),
      type: 'moonlight',
      state: 'background',
      pinnedGame: { hostId: 'host-1', gameId: 1, computer: 'on', running: false, gameEnded },
    });
    const show = (rev: number, gameEnded: boolean) => {
      const next = snapshot(rev);
      emit({ ...next, payload: { ...next.payload, apps: [tile(gameEnded)] } });
    };
    const asked = () => postMessage.mock.calls.map(([envelope]) => envelope.type).filter((type) => type === 'disconnectGame' || type === 'endGame');
    show(1, false);
    act(() => container.querySelectorAll<HTMLElement>('.tab')[2]!.click());
    press('down');
    press('ok', 'long');
    press('down');
    show(2, true);
    postMessage.mockClear();

    clock.mockReturnValue(1499);
    press('ok');
    expect(asked()).toEqual([]);

    clock.mockReturnValue(1500);
    press('ok');
    expect(asked()).toEqual(['disconnectGame']);
    clock.mockRestore();
  });
});

describe('the config error screen (E04-REQ-13)', () => {
  let listener: Listener | undefined;
  const postMessage = vi.fn();
  let container: HTMLDivElement;
  let root: Root;

  const emit = (data: unknown) => act(() => listener?.({ data }));
  const press = (kind: string, phase = 'press') => emit({ v: 1, type: 'action', payload: { kind, phase, source: 'remote', tsMono: 1 } });
  const chosen = () => postMessage.mock.calls.map(([envelope]) => envelope).filter((envelope) => envelope.type === 'configRecovery');
  const focused = () => container.querySelector('.form-button--focused')?.getAttribute('data-action') ?? null;
  const click = (action: string) => act(() => container.querySelector<HTMLElement>(`[data-action="${action}"]`)!.click());
  const errorScreen = (rev: number, extra: object = {}, recovery: object = {}) => {
    const base = snapshot(rev);
    return {
      ...base,
      payload: {
        ...base.payload,
        screen: 'configError',
        apps: [],
        configErrors: [{ file: 'apps.json', path: null, reason: 'x' }],
        configRecovery: { language: 'en', folder: 'C:/data/config', firstAction: 'restore', restarting: false, ...recovery },
        ...extra,
      },
    };
  };

  beforeEach(() => {
    vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true);
    postMessage.mockClear();
    Object.assign(window, {
      chrome: { webview: { postMessage, addEventListener: (_: string, l: Listener) => (listener = l), removeEventListener: () => {} } },
    });
    container = document.createElement('div');
    document.body.appendChild(container);
    root = createRoot(container);
    act(() => root.render(<App />));
  });

  afterEach(() => {
    act(() => root.unmount());
    container.remove();
    vi.unstubAllGlobals();
  });

  it('moves the focus with the arrows and sends the focused action on a press of OK', () => {
    emit(errorScreen(1));
    expect(focused()).toBe('restore');

    press('right');
    press('right', 'repeat');
    expect(focused()).toBe('retry');
    press('up');
    expect(focused()).toBe('restore');
    press('down');
    press('ok', 'long');
    press('ok', 'repeat');
    press('back');
    press('home');
    expect(chosen()).toEqual([]);

    press('ok');
    expect(chosen()).toEqual([{ v: 1, type: 'configRecovery', payload: { action: 'retry' } }]);
  });

  it('sends the action of a clicked button, and nothing with the on-screen keyboard open', () => {
    emit(errorScreen(1, { shellOsk: true }));
    expect(focused()).toBeNull();
    click('restore');
    expect(chosen()).toEqual([]);

    emit(errorScreen(2));
    click('retry');
    expect(chosen()).toEqual([{ v: 1, type: 'configRecovery', payload: { action: 'retry' } }]);
  });

  it('sends nothing for any Action when the snapshot has no recovery part (E01-REQ-15)', () => {
    emit(errorScreen(1, { configRecovery: null }));
    postMessage.mockClear();

    for (const kind of ['up', 'down', 'left', 'right', 'ok', 'back', 'home', 'keyboard']) {
      for (const phase of ['press', 'repeat', 'long']) press(kind, phase);
    }

    expect(postMessage).not.toHaveBeenCalled();
    expect(container.querySelector('.config-error')).not.toBeNull();
  });

  it('reads nothing while the screen says that it restarts', () => {
    emit(errorScreen(1, {}, { restarting: true }));

    press('ok');

    expect(chosen()).toEqual([]);
    expect(container.querySelector('.config-error__restarting')).not.toBeNull();
  });
});

describe('the learning of the remote over the App (AD-28)', () => {
  let listener: Listener | undefined;
  const postMessage = vi.fn();
  let container: HTMLDivElement;
  let root: Root;

  const emit = (data: unknown) => act(() => listener?.({ data }));
  const press = (kind: string) => emit({ v: 1, type: 'action', payload: { kind, phase: 'press', source: 'remote', tsMono: 1 } });
  const host = (type: string, payload: object) => emit({ v: 1, type, payload });
  const sent = () => postMessage.mock.calls.map(([envelope]) => [envelope.type, envelope.payload]).filter(([type]) => type !== 'viewChanged');
  const remote = (learned: boolean) => ['ok', 'back', 'home', 'keyboard', 'up', 'down', 'left', 'right'].map((fn) => ({ function: fn, learned: learned && fn === 'ok' }));
  const settings = (rev: number, learned = false) => ({
    rev, language: 'pl', languageChoice: 'pl', windowsLanguage: 'pl', clock: 'h24', autostart: { enabled: true, problem: null }, tiles: [], userName: '', remote: remote(learned),
  });
  const focusedRow = () => container.querySelector('.setting-row--focused .setting-row__label')?.textContent;
  const status = () => container.querySelector('.settings-status')?.textContent;

  beforeEach(() => {
    vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true);
    postMessage.mockClear();
    Object.assign(window, {
      chrome: { webview: { postMessage, addEventListener: (_: string, l: Listener) => (listener = l), removeEventListener: () => {} } },
    });
    container = document.createElement('div');
    document.body.appendChild(container);
    root = createRoot(container);
    act(() => root.render(<App />));
    emit(snapshot(1));
    host('settings', settings(1));
    // The settings button, the section "Remote", then the row of OK.
    press('up');
    press('up');
    press('ok');
    // "Moonlight" stands between the tiles and "Remote".
    press('down');
    press('down');
    press('ok');
    press('down');
    postMessage.mockClear();
  });

  afterEach(() => {
    act(() => root.unmount());
    container.remove();
    vi.unstubAllGlobals();
  });

  it('teaches one button: the step, the trial with "Keep", then the row and "Saved"', () => {
    press('ok');
    expect(sent()).toEqual([['startLearning', { function: 'ok' }]]);

    host('learning', { rev: 1, learnId: 1, stage: 'step', function: 'ok', secondsLeft: 10 });
    expect(container.querySelector('.learn__function')?.textContent).toBe('OK');
    press('ok');
    host('learning', { rev: 2, learnId: 1, stage: 'trial', function: 'ok', secondsLeft: 20 });
    expect(container.querySelector('.form-button--focused')?.textContent).toBe('Cofnij');
    press('right');
    postMessage.mockClear();
    press('ok');
    expect(sent()).toEqual([['decideLearning', { learnId: 1, keep: true }]]);

    host('settings', settings(2, true));
    host('learning', { rev: 3, learnId: 1, stage: 'none', result: 'saved' });
    expect(focusedRow()).toBe('OK');
    expect(container.querySelector('.setting-row--focused .setting-row__value')?.textContent).toBe('Nauczony');
    expect(status()).toBe('Zapisano');
  });

  it('a click on "Undo" decides, and the line says that the previous buttons are back', () => {
    host('learning', { rev: 1, learnId: 7, stage: 'trial', function: 'ok', secondsLeft: 3 });
    act(() => container.querySelector<HTMLElement>('.form-button--focused')!.click());
    expect(sent()).toEqual([['decideLearning', { learnId: 7, keep: false }]]);

    host('learning', { rev: 2, learnId: 7, stage: 'none', result: 'reverted' });
    expect(status()).toBe('Wróciły poprzednie przyciski');
    expect(focusedRow()).toBe('OK');
  });

  it('shows no line for the result of a learning that this page did not see', () => {
    host('learning', { rev: 1, learnId: 2, stage: 'none', result: 'unchanged' });
    expect(status()).toBeUndefined();
  });
});