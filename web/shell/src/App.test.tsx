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
});
