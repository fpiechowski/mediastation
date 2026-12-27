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
    const computers = [{ hostId: 'host-1', name: 'TEST-PC-1', state: 'on', listState: 'ready', games: [{ gameId: 1, title: 'TEST-GAME-1', cover: null }] }];
    const first = snapshot(1);
    emit({ ...first, payload: { ...first.payload, apps: [host] } });
    clickTab(2);
    emit({ v: 1, type: 'moonlight', payload: { rev: 1, moonlightAppId: 'moonlight', computers } });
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

  it('keeps OK and click of the open screen waiting 500 ms after its message changes (AD-29)', () => {
    const clock = vi.spyOn(performance, 'now').mockReturnValue(1000);
    const host = { ...app('host-1', 'game'), type: 'moonlight', computer: { state: 'on', game: null } };
    const message = (rev: number, state: string, games: unknown[]) => ({
      v: 1,
      type: 'moonlight',
      payload: { rev, moonlightAppId: 'moonlight', computers: [{ hostId: 'host-1', name: 'TEST-PC-1', state, listState: 'ready', games }] },
    });
    const ok = () => emit({ v: 1, type: 'action', payload: { kind: 'ok', phase: 'press', source: 'keyboard', tsMono: 2 } });
    const click = () => act(() => container.querySelector<HTMLElement>('.computer__button')!.click());
    const first = snapshot(1);
    emit({ ...first, payload: { ...first.payload, apps: [host] } });
    clickTab(2);
    emit(message(1, 'on', [{ gameId: 1, title: 'TEST-GAME-1', cover: null }]));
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
