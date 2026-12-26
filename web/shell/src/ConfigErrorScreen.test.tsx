import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import type { ConfigError, ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import { ConfigErrorScreen } from './ConfigErrorScreen';
import { applyAction, applySnapshot, initialFocusState } from './focus';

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

describe('Actions na ekranie błędu konfiguracji (ticket 1.4, E01-REQ-15)', () => {
  // The screen comes only from the snapshot, so an Action cannot leave it. Here: no Action gives an Intent. No DOM in the Shell (AD-13).
  it('żadna Action nie daje Intent', () => {
    const snapshot: ShellSnapshot = {
      rev: 1,
      screen: 'configError',
      configErrors: errors(1),
      apps: [],
      focusRequest: { target: 'default', seq: 1 },
      shellOsk: false,
      update: { available: false, version: null, phase: 'idle' },
      userName: '',
      computersUnreadable: false,
    };
    let state = applySnapshot(initialFocusState, snapshot);

    for (const kind of ['up', 'down', 'left', 'right', 'ok', 'back', 'home', 'keyboard'] as const) {
      for (const phase of ['press', 'repeat', 'long'] as const) {
        const result = applyAction(state, snapshot.apps, { kind, phase, source: 'keyboard', tsMono: 1 }, snapshot.update);
        expect(result.intent).toBeUndefined();
        state = result.state;
      }
    }
  });
});
