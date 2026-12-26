import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import type { ConfigError, ConfigRecoverySnapshot, ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import { ConfigErrorScreen } from './ConfigErrorScreen';
import { applyAction, applySnapshot, initialFocusState } from './focus';

const errors = (n: number): ConfigError[] =>
  Array.from({ length: n }, (_, i) => ({ file: `apps${i}.json`, path: `$.apps[${i}]`, reason: `powód ${i}` }));

const recovery = (changed: Partial<NonNullable<ConfigRecoverySnapshot>> = {}): NonNullable<ConfigRecoverySnapshot> => ({
  language: 'pl',
  folder: 'C:\\data\\config',
  firstAction: 'restore',
  restarting: false,
  ...changed,
});

describe('ConfigErrorScreen', () => {
  it('10 errors: 4 items and the line „…i jeszcze 6 błędów”', () => {
    const html = renderToStaticMarkup(<ConfigErrorScreen errors={errors(10)} recovery={recovery()} />);
    expect(html.match(/config-error__reason/g)).toHaveLength(4);
    expect(html).toContain('apps3.json');
    expect(html).not.toContain('apps4.json');
    expect(html).toContain('…i jeszcze 6 błędów');
  });

  it('4 errors: no line for hidden ones', () => {
    const html = renderToStaticMarkup(<ConfigErrorScreen errors={errors(4)} recovery={recovery()} />);
    expect(html.match(/config-error__reason/g)).toHaveLength(4);
    expect(html).not.toContain('…i jeszcze');
  });

  const buttons = (html: string) => [...html.matchAll(/<div class="(form-button[^"]*)" data-action="(\w+)">([^<]*)<\/div>/g)].map(([, classes, action, label]) => [action, label, classes!.includes('--focused')]);

  it('shows the folder and the two buttons, with the focus on the first', () => {
    const html = renderToStaticMarkup(<ConfigErrorScreen errors={errors(1)} recovery={recovery({ language: 'en' })} />);

    expect(html).toContain('<h1>Something is off in the configuration</h1>');
    expect(html).toContain('C:\\data\\config');
    expect(buttons(html)).toEqual([
      ['restore', 'Restore the previous settings', true],
      ['retry', 'Try again', false],
    ]);
  });

  it('shows start over as the first button and the focus where the Shell has it', () => {
    const html = renderToStaticMarkup(<ConfigErrorScreen errors={errors(1)} recovery={recovery({ firstAction: 'startOver' })} focus={1} />);

    expect(buttons(html)).toEqual([
      ['startOver', 'Zacznij od nowa', false],
      ['retry', 'Spróbuj jeszcze raz', true],
    ]);
  });

  it('shows no focus while the on-screen keyboard is open', () => {
    const html = renderToStaticMarkup(<ConfigErrorScreen errors={errors(1)} recovery={recovery()} shellOsk />);

    expect(buttons(html).map(([, , focused]) => focused)).toEqual([false, false]);
  });

  it('shows the sentence about the restart in place of the buttons and keeps the rest', () => {
    const html = renderToStaticMarkup(<ConfigErrorScreen errors={errors(1)} recovery={recovery({ restarting: true })} />);

    expect(html).toContain('config-error__restarting');
    expect(html).not.toContain('form-button');
    expect(html).toContain('<h1>');
    expect(html).toContain('config-error__hint');
    expect(html).toContain('apps0.json');
  });

  it('without the recovery part shows the errors with no buttons', () => {
    const html = renderToStaticMarkup(<ConfigErrorScreen errors={errors(1)} recovery={null} />);

    expect(html).toContain('apps0.json');
    expect(html).not.toContain('form-button');
    expect(html).not.toContain('config-error__hint');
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
      configRecovery: null,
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
