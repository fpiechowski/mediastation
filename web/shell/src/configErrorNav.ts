// The focus and the choice of the two buttons of the config error screen (E04-REQ-13): pure, without DOM and React.
import type { Action } from '../../contracts/generated/action';
import type { ConfigRecoveryAction, ConfigRecoverySnapshot, ShellSnapshot } from '../../contracts/generated/shell-snapshot';

/** The focus after a step and the action to send, or `null`. 0 is the first button, 1 is „Try again”. */
export interface ConfigErrorStep {
  focus: number;
  intent: ConfigRecoveryAction | null;
}

/** The two buttons, in their order on the screen. */
export function configErrorButtons(recovery: NonNullable<ConfigRecoverySnapshot>): readonly [ConfigRecoveryAction, ConfigRecoveryAction] {
  return [recovery.firstAction, 'retry'];
}

/** Left and Up go to the first button, Right and Down to the second; a press of OK chooses. Nothing else does anything, and nothing while restarting. */
export function applyConfigErrorAction(focus: number, recovery: ConfigRecoverySnapshot, action: Action): ConfigErrorStep {
  const unchanged: ConfigErrorStep = { focus, intent: null };
  if (recovery === null || recovery.restarting) return unchanged;
  const moves = action.phase === 'press' || action.phase === 'repeat';
  if (moves && (action.kind === 'left' || action.kind === 'up')) return { focus: 0, intent: null };
  if (moves && (action.kind === 'right' || action.kind === 'down')) return { focus: 1, intent: null };
  if (action.kind === 'ok' && action.phase === 'press') return { focus, intent: configErrorButtons(recovery)[focus] ?? null };
  return unchanged;
}

/** A click on a button. With the on-screen keyboard open the screen shows no focus, and a click does nothing. */
export function applyConfigErrorClick(focus: number, snapshot: ShellSnapshot | null, action: ConfigRecoveryAction): ConfigErrorStep {
  const recovery = snapshot?.configRecovery ?? null;
  if (snapshot === null || recovery === null || recovery.restarting || snapshot.shellOsk) return { focus, intent: null };
  const index = configErrorButtons(recovery).indexOf(action);
  return index < 0 ? { focus, intent: null } : { focus: index, intent: action };
}
