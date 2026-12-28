// The screen of the learning of the remote (DESIGN.md: `learn-prompt` and `trial-countdown`): the step that waits for a button, or the trial of
// the new buttons. It only draws the `learning` message and knows no other screen (INV-2). The step has no element with the focus.
import { useNow } from './Header';
import { formatClock } from './headerInfo';
import { TRIAL_BUTTONS, type TrialButton } from './learningNav';
import { text, type Language } from './text';
import type { ShellLearning } from '../../contracts/generated/shell-learning';
import type { ClockFormat } from '../../contracts/generated/shell-settings';

export interface LearningScreenProps {
  language: Language;
  learning: ShellLearning;
  /** The focused button of the trial; `null` while the on-screen keyboard has the focus. */
  focused: TrialButton | null;
  clock?: ClockFormat;
  onClick?: (button: TrialButton) => void;
  now?: Date;
}

export function LearningScreen({ language, learning, focused, clock, onClick, now }: LearningScreenProps) {
  const time = useNow();
  const { stage, note } = learning;
  const seconds = String(learning.secondsLeft ?? 0);
  const name = (fn: NonNullable<ShellLearning['function']>) => text(language, `settings.remote.function.${fn}`);

  if (stage === 'step') {
    return (
      <main className="screen learn">
        <span className="material-symbols learn__icon" aria-hidden="true">
          remote_gen
        </span>
        <h1 className="learn__title">{text(language, 'learning.title')}</h1>
        {learning.function && <p className="learn__function">{name(learning.function)}</p>}
        <p className="learn__line">{text(language, 'learning.secondsLeft', { seconds })}</p>
        {/* The answer to the last button stands in place of the line about a missing button; the way out stays. */}
        <p className="learn__line" role="status">
          {note?.kind === 'otherFunction' && note.function
            ? text(language, 'learning.note.otherFunction', { function: name(note.function) })
            : note?.kind === 'usedByWindows'
              ? text(language, 'learning.note.usedByWindows')
              : text(language, 'learning.noButton')}
        </p>
        <p className="learn__line">{text(language, 'learning.holdBack')}</p>
      </main>
    );
  }

  return (
    <main className="screen">
      <header className="header">
        <h1 className="settings__title">{text(language, 'settings.section.remote')}</h1>
        <div className="header__right">
          <time className="clock">{formatClock(now ?? time, clock)}</time>
        </div>
      </header>
      <div className="trial">
        <h2 className="trial__title">{text(language, 'learning.trial.title')}</h2>
        <p className="trial__line">{text(language, 'learning.trial.body')}</p>
        <p className="trial__count">{text(language, 'learning.trial.seconds', { seconds })}</p>
        <p className="trial__line">{text(language, 'learning.trial.after')}</p>
        <ul className="trial__buttons">
          {TRIAL_BUTTONS.map((button) => (
            <li
              key={button}
              className={button === focused ? 'form-button form-button--focused' : 'form-button'}
              onClick={() => onClick?.(button)}
            >
              {text(language, `learning.trial.${button}`)}
            </li>
          ))}
        </ul>
        {note?.kind === 'works' && note.function && (
          <p className="trial__line" role="status">
            {text(language, 'learning.trial.works', { function: name(note.function) })}
          </p>
        )}
      </div>
    </main>
  );
}
