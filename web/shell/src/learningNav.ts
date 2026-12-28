// The navigation of the learning of the remote (AD-28) with no DOM and no React: the screen of the step or of the trial and the focus between
// the two buttons of the trial. The values come only from the `learning` message: Core counts the time and decides. It knows no screen, so the
// settings and the first-run wizard use it the same way (INV-2).
import type { Action } from '../../contracts/generated/action';
import type { ShellLearning } from '../../contracts/generated/shell-learning';
import type { ShellSettings } from '../../contracts/generated/shell-settings';

export type RemoteFunction = ShellSettings['remote'][number]['function'];

/** A row of the pane "Remote": "Restore the standard buttons", or one function. */
export type RemoteRow = 'reset' | RemoteFunction;

/** The rows of the pane, in order. */
export function remoteRows(buttons: ShellSettings['remote']): readonly RemoteRow[] {
  return ['reset', ...buttons.map((button) => button.function)];
}

export type TrialButton = 'undo' | 'keep';

/** The buttons of the trial, in their order on the screen. */
export const TRIAL_BUTTONS: readonly TrialButton[] = ['undo', 'keep'];

export interface LearningNav {
  /** The message of the learning screen that is on; `null` without one. */
  screen: ShellLearning | null;
  /** The focused button of the trial. */
  button: TrialButton;
}

export const initialLearningNav: LearningNav = { screen: null, button: 'undo' };

export type LearningIntent = { type: 'decideLearning'; learnId: number; keep: boolean };

export interface LearningNavStep {
  nav: LearningNav;
  intent?: LearningIntent;
}

/** How a learning that this page saw on the screen ended. */
export interface LearningEnd {
  learnId: number;
  result: NonNullable<ShellLearning['result']>;
}

/**
 * A `learning` message: it replaces the screen or closes it. A new trial starts on "Undo". The result of a learning goes on only when this page
 * had its screen: after a reload an old result says nothing to the user.
 */
export function learningArrived(nav: LearningNav, message: ShellLearning): { nav: LearningNav; ended?: LearningEnd } {
  if (message.stage === 'none') {
    const saw = nav.screen?.learnId === message.learnId;
    return { nav: initialLearningNav, ...(saw && message.result && { ended: { learnId: message.learnId, result: message.result } }) };
  }

  const sameTrial = nav.screen?.stage === 'trial' && message.stage === 'trial' && nav.screen.learnId === message.learnId;
  return { nav: { screen: message, button: sameTrial ? nav.button : 'undo' } };
}

/**
 * One Action while the learning screen is on. The step takes none: the remote answers it in the host. In the trial Left and Right move between
 * the two buttons and stop at the ends, and a press of OK decides.
 */
export function applyLearningAction(nav: LearningNav, action: Action): LearningNavStep {
  if (nav.screen?.stage !== 'trial') return { nav };
  if ((action.kind === 'left' || action.kind === 'right') && action.phase !== 'long') {
    return { nav: { ...nav, button: action.kind === 'left' ? 'undo' : 'keep' } };
  }

  return action.kind === 'ok' && action.phase === 'press' ? applyLearningClick(nav, nav.button) : { nav };
}

/** A click on a button of the trial: the focus goes to it, and then it is OK. */
export function applyLearningClick(nav: LearningNav, button: TrialButton): LearningNavStep {
  if (nav.screen?.stage !== 'trial') return { nav };
  return { nav: { ...nav, button }, intent: { type: 'decideLearning', learnId: nav.screen.learnId, keep: button === 'keep' } };
}
