import { describe, expect, it } from 'vitest';
import type { Action } from '../../contracts/generated/action';
import type { ShellLearning } from '../../contracts/generated/shell-learning';
import type { ShellSettings } from '../../contracts/generated/shell-settings';
import type { ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import { applyAction, applyClick, initialFocusState, type FocusState } from './focus';
import { applyLearningAction, applyLearningClick, initialLearningNav, learningArrived, remoteRows, type LearningNav } from './learningNav';
import { applySettingsAction, applySettingsClick, initialSettingsNav, learningEnded, openSettings, type SettingsNav } from './settingsNav';

const FUNCTIONS = ['ok', 'back', 'home', 'keyboard', 'up', 'down', 'left', 'right'] as const;

const values: ShellSettings = {
  rev: 1,
  language: 'pl',
  languageChoice: 'pl', windowsLanguage: 'pl', clock: 'h24', autostart: { enabled: true, problem: null },
  tiles: [],
  userName: '',
  remote: FUNCTIONS.map((fn) => ({ function: fn, learned: fn === 'home' })),
};

const apps: ShellSnapshot['apps'] = [];

const action = (kind: Action['kind'], phase: Action['phase'] = 'press'): Action => ({ kind, phase, source: 'remote', tsMono: 1 });

const message = (extra: Partial<ShellLearning>): ShellLearning => ({ rev: 1, learnId: 1, stage: 'step', function: 'ok', secondsLeft: 10, note: null, result: null, ...extra });

const trial = (extra: Partial<ShellLearning> = {}): LearningNav => learningArrived(initialLearningNav, message({ stage: 'trial', secondsLeft: 20, ...extra })).nav;

/** The section "Remote" with the focus on its rows. */
const pane = (): SettingsNav => ({ ...openSettings(initialSettingsNav), section: 'remote', view: 'pane' });

const walk = (nav: SettingsNav, ...kinds: Action['kind'][]): SettingsNav => kinds.reduce((state, kind) => applySettingsAction(state, action(kind), values, apps).nav, nav);

describe('the section "Remote" (E04-REQ-07)', () => {
  it('stands between the Moonlight section and the general section, and the pane opens on "Restore the standard buttons"', () => {
    const opened = walk(openSettings(initialSettingsNav), 'down', 'down', 'ok');
    expect(opened).toMatchObject({ section: 'remote', view: 'pane', remoteRow: 'reset' });
  });

  it('has the reset row and the eight functions in order, and Up and Down stop at the ends', () => {
    expect(remoteRows(values.remote)).toEqual(['reset', ...FUNCTIONS]);
    expect(walk(pane(), 'up').remoteRow).toBe('reset');
    expect(walk(pane(), 'down', 'down', 'down').remoteRow).toBe('home');
    expect(walk(pane(), ...Array<Action['kind']>(12).fill('down')).remoteRow).toBe('right');
    expect(walk(pane(), 'down', 'left')).toMatchObject({ view: 'list', section: 'remote', remoteRow: 'ok' });
    expect(walk(pane(), 'down', 'back')).toMatchObject({ view: 'list', section: 'remote' });
  });

  it('OK press on a function starts its learning; a long OK and a repeat do nothing', () => {
    const on = walk(pane(), 'down', 'down', 'down');
    expect(applySettingsAction({ ...on, notice: { changeId: 's1', kind: 'saved' } }, action('ok'), values, apps)).toEqual({
      nav: { ...on, notice: null },
      intent: { type: 'startLearning', function: 'home' },
    });
    expect(applySettingsAction(on, action('ok', 'long'), values, apps).intent).toBeUndefined();
  });

  it('a click on a function starts its learning', () => {
    const step = applySettingsClick(openSettings(initialSettingsNav), { kind: 'remoteRow', row: 'keyboard' }, values, apps);
    expect(step.intent).toEqual({ type: 'startLearning', function: 'keyboard' });
    expect(step.nav).toMatchObject({ section: 'remote', view: 'pane', remoteRow: 'keyboard' });
  });
});

describe('the dialog of "Restore the standard buttons" (UX-41)', () => {
  const asked = () => walk(pane(), 'ok');

  it('opens on "Cancel" after each OK, and "Cancel" and Back change nothing', () => {
    expect(asked().dialog).toEqual({ kind: 'resetRemote', button: 'cancel' });
    for (const kinds of [['ok'], ['back']] as const) {
      const closed = walk(asked(), ...kinds);
      expect(closed).toMatchObject({ dialog: null, remoteRow: 'reset', pending: {} });
      expect(walk(closed, 'ok').dialog).toEqual({ kind: 'resetRemote', button: 'cancel' });
    }
  });

  it('"Restore" sends the change and the focus stays on the row', () => {
    const step = applySettingsAction(walk(asked(), 'down'), action('ok'), values, apps);
    expect(step.intent).toEqual({ type: 'changeSetting', changeId: 's1', change: { kind: 'resetRemote' } });
    expect(step.nav).toMatchObject({ dialog: null, view: 'pane', section: 'remote', remoteRow: 'reset' });
  });

  it('takes a click on its button, and no click on a row under it', () => {
    expect(applySettingsClick(asked(), { kind: 'remoteRow', row: 'ok' }, values, apps)).toEqual({ nav: asked() });
    expect(applySettingsClick(asked(), { kind: 'dialogButton', button: 'confirm' }, values, apps).intent).toEqual({
      type: 'changeSetting',
      changeId: 's1',
      change: { kind: 'resetRemote' },
    });
  });
});

describe('the learning screen (AD-28)', () => {
  it('takes no Action and no click in the step, and has no focus', () => {
    const step = learningArrived(initialLearningNav, message({})).nav;
    for (const kind of ['ok', 'back', 'left', 'right', 'up', 'down', 'keyboard'] as const) expect(applyLearningAction(step, action(kind))).toEqual({ nav: step });
    expect(applyLearningClick(step, 'keep')).toEqual({ nav: step });
  });

  it('the trial starts on "Undo"; Left and Right move and stop at the ends; OK press decides', () => {
    const open = trial();
    expect(open.button).toBe('undo');
    expect(applyLearningAction(open, action('left')).nav.button).toBe('undo');
    const keep = applyLearningAction(open, action('right', 'repeat')).nav;
    expect(keep.button).toBe('keep');
    expect(applyLearningAction(keep, action('right')).nav.button).toBe('keep');
    expect(applyLearningAction(keep, action('ok'))).toEqual({ nav: keep, intent: { type: 'decideLearning', learnId: 1, keep: true } });
    expect(applyLearningAction(open, action('ok')).intent).toEqual({ type: 'decideLearning', learnId: 1, keep: false });
    expect(applyLearningAction(keep, action('ok', 'long')).intent).toBeUndefined();
    expect(applyLearningClick(open, 'keep').intent).toEqual({ type: 'decideLearning', learnId: 1, keep: true });
  });

  it('keeps the button through the next messages of the same trial, and a new trial starts on "Undo"', () => {
    const keep = applyLearningAction(trial(), action('right')).nav;
    expect(learningArrived(keep, message({ rev: 2, stage: 'trial', secondsLeft: 19 })).nav.button).toBe('keep');
    expect(learningArrived(keep, message({ rev: 2, learnId: 2, stage: 'trial' })).nav.button).toBe('undo');
  });

  it('gives the result only when this page had the screen of that learning', () => {
    const end = message({ rev: 3, stage: 'none', function: 'ok', secondsLeft: undefined, result: 'saved' });
    expect(learningArrived(trial(), end)).toEqual({ nav: initialLearningNav, ended: { learnId: 1, result: 'saved' } });
    expect(learningArrived(initialLearningNav, end)).toEqual({ nav: initialLearningNav });
    expect(learningArrived(trial(), { ...end, learnId: 2 })).toEqual({ nav: initialLearningNav });
  });

  it('the end of a learning gives the header its line; saved and saveFailed are the lines of the other changes', () => {
    const open = pane();
    expect(learningEnded(open, { learnId: 4, result: 'saved' }).notice).toEqual({ changeId: 'l4', kind: 'saved' });
    expect(learningEnded(open, { learnId: 4, result: 'saveFailed' }).notice).toEqual({ changeId: 'l4', kind: 'saveFailed' });
    for (const result of ['alreadyWorks', 'unchanged', 'reverted'] as const) {
      expect(learningEnded(open, { learnId: 4, result }).notice).toEqual({ changeId: 'l4', kind: 'learning', result });
    }

    expect(learningEnded(initialSettingsNav, { learnId: 4, result: 'saved' })).toBe(initialSettingsNav);
  });
});

describe('the learning screen over the Shell', () => {
  const settings = walk(pane(), 'down', 'down');
  const state: FocusState = { ...initialFocusState, zone: 'settings', settings, learning: trial() };

  it('takes every Action and click, and the focus under it stays on its row', () => {
    const moved = applyAction(state, apps, action('down'), undefined, values);
    expect(moved.state.settings).toBe(settings);
    expect(applyAction(state, apps, action('ok'), undefined, values).intent).toEqual({ type: 'decideLearning', learnId: 1, keep: false });
    expect(applyClick(state, apps, { kind: 'remoteRow', row: 'ok' }, undefined, values)).toEqual({ state });
    expect(applyClick(state, apps, { kind: 'trialButton', button: 'keep' }, undefined, values).intent).toEqual({
      type: 'decideLearning',
      learnId: 1,
      keep: true,
    });
  });

  it('gets no click while the on-screen keyboard is over the Shell', () => {
    expect(applyClick(state, apps, { kind: 'trialButton', button: 'keep' }, undefined, values, true)).toEqual({ state });
  });
});
