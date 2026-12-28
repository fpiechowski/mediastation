import { describe, expect, it } from 'vitest';
import type { Action } from '../../contracts/generated/action';
import type { ConfigRecoverySnapshot, ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import { applyConfigErrorAction, applyConfigErrorClick, configErrorButtons } from './configErrorNav';

const recovery = (changed: Partial<NonNullable<ConfigRecoverySnapshot>> = {}): NonNullable<ConfigRecoverySnapshot> => ({
  language: 'pl',
  folder: 'C:/data/config',
  firstAction: 'restore',
  restarting: false,
  ...changed,
});

const action = (kind: Action['kind'], phase: Action['phase'] = 'press'): Action => ({ kind, phase, source: 'remote', tsMono: 1 });

const snapshot = (changed: Partial<ShellSnapshot> = {}): ShellSnapshot => ({
  rev: 1,
  screen: 'configError',
  configErrors: [],
  apps: [],
  focusRequest: null,
  shellOsk: false,
  update: { available: false, version: null, phase: 'idle' },
  userName: '',
  computersUnreadable: false,
  configRecovery: recovery(),
  ...changed,
});

describe('the buttons of the config error screen', () => {
  it('are the first action of the host and „try again”', () => {
    expect(configErrorButtons(recovery())).toEqual(['restore', 'retry']);
    expect(configErrorButtons(recovery({ firstAction: 'startOver' }))).toEqual(['startOver', 'retry']);
  });

  it.each(['left', 'up', 'right', 'down'] as const)('take %s on a press and a repeat, and stop at the edge', (kind) => {
    const target = kind === 'left' || kind === 'up' ? 0 : 1;
    for (const focus of [0, 1]) {
      expect(applyConfigErrorAction(focus, recovery(), action(kind))).toEqual({ focus: target, intent: null });
      expect(applyConfigErrorAction(focus, recovery(), action(kind, 'repeat'))).toEqual({ focus: target, intent: null });
      expect(applyConfigErrorAction(focus, recovery(), action(kind, 'long'))).toEqual({ focus, intent: null });
    }
  });

  it('send the focused action on a press of OK only', () => {
    expect(applyConfigErrorAction(0, recovery(), action('ok'))).toEqual({ focus: 0, intent: 'restore' });
    expect(applyConfigErrorAction(0, recovery({ firstAction: 'startOver' }), action('ok'))).toEqual({ focus: 0, intent: 'startOver' });
    expect(applyConfigErrorAction(1, recovery(), action('ok'))).toEqual({ focus: 1, intent: 'retry' });
    expect(applyConfigErrorAction(1, recovery(), action('ok', 'long'))).toEqual({ focus: 1, intent: null });
    expect(applyConfigErrorAction(1, recovery(), action('ok', 'repeat'))).toEqual({ focus: 1, intent: null });
  });

  it.each(['back', 'home', 'keyboard'] as const)('do nothing on %s', (kind) => {
    for (const phase of ['press', 'repeat', 'long'] as const) {
      expect(applyConfigErrorAction(1, recovery(), action(kind, phase))).toEqual({ focus: 1, intent: null });
    }
  });

  it('do nothing while restarting or without the recovery part', () => {
    for (const none of [null, recovery({ restarting: true })]) {
      expect(applyConfigErrorAction(0, none, action('ok'))).toEqual({ focus: 0, intent: null });
      expect(applyConfigErrorAction(0, none, action('right'))).toEqual({ focus: 0, intent: null });
    }
  });

  it('take a click on a button that the screen shows', () => {
    expect(applyConfigErrorClick(0, snapshot(), 'retry')).toEqual({ focus: 1, intent: 'retry' });
    expect(applyConfigErrorClick(1, snapshot(), 'restore')).toEqual({ focus: 0, intent: 'restore' });
    expect(applyConfigErrorClick(1, snapshot(), 'startOver')).toEqual({ focus: 1, intent: null });
  });

  it('take no click with the on-screen keyboard open, while restarting or without the screen', () => {
    for (const none of [null, snapshot({ shellOsk: true }), snapshot({ configRecovery: recovery({ restarting: true }) }), snapshot({ configRecovery: null })]) {
      expect(applyConfigErrorClick(0, none, 'restore')).toEqual({ focus: 0, intent: null });
    }
  });
});
