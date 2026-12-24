// @vitest-environment jsdom
// The DOM is for the test of the whole App only: the bridge and the focus model live in effects and refs.
import { act } from 'react';
import { createRoot } from 'react-dom/client';
import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it, vi } from 'vitest';
import type { ConfigError } from '../../contracts/generated/shell-snapshot';
import { App } from './App';
import { ConfigErrorScreen } from './ConfigErrorScreen';

const errors = (n: number): ConfigError[] =>
  Array.from({ length: n }, (_, i) => ({ file: `apps${i}.json`, path: `$.apps[${i}]`, reason: `powód ${i}` }));

describe('ConfigErrorScreen', () => {
  it('10 błędów: 5 pozycji i wiersz „…i jeszcze 5 błędów”', () => {
    const html = renderToStaticMarkup(<ConfigErrorScreen errors={errors(10)} />);
    expect(html.match(/config-error__reason/g)).toHaveLength(5);
    expect(html).toContain('apps4.json');
    expect(html).not.toContain('apps5.json');
    expect(html).toContain('…i jeszcze 5 błędów');
  });

  it('5 błędów: bez wskaźnika', () => {
    const html = renderToStaticMarkup(<ConfigErrorScreen errors={errors(5)} />);
    expect(html.match(/config-error__reason/g)).toHaveLength(5);
    expect(html).not.toContain('jeszcze');
  });
});

describe('App na ekranie błędu konfiguracji (ticket 1.4, E01-REQ-15)', () => {
  it('po każdej Action zostaje na ekranie błędu i nie wysyła Intent', async () => {
    (globalThis as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT = true;
    let listener: (event: MessageEvent<unknown>) => void = () => {};
    const postMessage = vi.fn();
    window.chrome = {
      webview: { postMessage, addEventListener: (_, l) => (listener = l), removeEventListener: () => {} },
    };
    const emit = (type: string, payload: unknown) =>
      act(async () => listener({ data: { v: 1, type, payload } } as MessageEvent<unknown>));
    const container = document.body.appendChild(document.createElement('div'));
    const root = createRoot(container);

    await act(async () => root.render(<App />));
    await emit('snapshot', {
      rev: 1,
      screen: 'configError',
      configErrors: errors(1),
      apps: [],
      focusRequest: { target: 'default', seq: 1 },
      shellOsk: false,
      update: { available: false, version: null, phase: 'idle' },
      userName: '',
    });
    const screen = container.innerHTML;
    expect(screen).toContain('config-error');

    for (const kind of ['up', 'down', 'left', 'right', 'ok', 'back', 'home', 'keyboard']) {
      for (const phase of ['press', 'repeat', 'long']) {
        await emit('action', { kind, phase, source: 'keyboard', tsMono: 1 });
      }
    }

    expect(container.innerHTML).toBe(screen);
    // `ready` of the bridge is the only message: no Intent went to the host.
    expect(postMessage.mock.calls.map(([message]) => (message as { type: string }).type)).toEqual(['ready']);
    await act(async () => root.unmount());
    delete window.chrome;
  });
});
