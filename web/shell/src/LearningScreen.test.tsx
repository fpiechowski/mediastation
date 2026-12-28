import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import type { ShellLearning } from '../../contracts/generated/shell-learning';
import { LearningScreen } from './LearningScreen';
import type { TrialButton } from './learningNav';
import { RemotePane } from './RemotePane';

// The pane "Remote", the step and the trial without the settings screens (INV-2): the first-run wizard shows the same components.

const step = (extra: Partial<ShellLearning> = {}): ShellLearning => ({ rev: 1, learnId: 1, stage: 'step', function: 'home', secondsLeft: 8, note: null, result: null, ...extra });

const render = (learning: ShellLearning, options: { language?: 'pl' | 'en'; focused?: TrialButton | null } = {}) =>
  renderToStaticMarkup(
    <LearningScreen
      language={options.language ?? 'pl'}
      learning={learning}
      focused={options.focused === undefined ? 'undo' : options.focused}
      clock="h24"
      now={new Date(2026, 9, 26, 21, 47)}
    />,
  );

const texts = (html: string, className: string): string[] =>
  [...html.matchAll(new RegExp(`class="${className}"[^>]*>([^<]+)<`, 'g'))].map((match) => match[1]!);

describe('the step (E04-REQ-01)', () => {
  it('shows the function, the seconds and the help with the way out, and has no element with the focus', () => {
    const html = render(step());
    expect(texts(html, 'learn__title')).toEqual(['Naciśnij na pilocie']);
    expect(texts(html, 'learn__function')).toEqual(['Home']);
    expect(texts(html, 'learn__line')).toEqual(['jeszcze 8 s', 'Nie masz takiego przycisku? Poczekaj, zostawię go bez zmiany.', 'Przytrzymaj Wstecz, żeby przerwać.']);
    expect(html).not.toMatch(/--focused|tabindex|<button|<a |form-button/);
  });

  it.each([
    ['pl', { kind: 'otherFunction', function: 'back' }, 'Ten przycisk ma już funkcję: Wstecz. Naciśnij inny.'],
    ['en', { kind: 'otherFunction', function: 'back' }, 'This button already has a function: Back. Press another one.'],
    ['pl', { kind: 'usedByWindows', function: null }, 'Tego przycisku używa Windows. Naciśnij inny.'],
    ['en', { kind: 'usedByWindows', function: null }, 'Windows uses this button. Press another one.'],
  ] as const)('says in %s why the last button was not taken (%o), and keeps the way out', (language, note, line) => {
    const lines = texts(render(step({ note }), { language }), 'learn__line');
    expect(lines).toContain(line);
    expect(lines).toHaveLength(3);
  });
});

describe('the trial (E04-REQ-04)', () => {
  const trial = (extra: Partial<ShellLearning> = {}) => step({ stage: 'trial', function: 'ok', secondsLeft: 17, ...extra });

  it('shows the title, the seconds and the two buttons with the focus on "Undo"', () => {
    const html = render(trial());
    expect(html).toContain('<h1 class="settings__title">Pilot</h1>');
    expect(html).toContain('>21:47<');
    expect(texts(html, 'trial__title')).toEqual(['Wypróbuj nowe przyciski']);
    expect(texts(html, 'trial__count')).toEqual(['17 s']);
    expect(texts(html, 'form-button form-button--focused')).toEqual(['Cofnij']);
    expect(texts(html, 'form-button')).toEqual(['Zostaw']);
  });

  it('marks "Keep" after a move, and nothing while the on-screen keyboard has the focus', () => {
    expect(texts(render(trial(), { focused: 'keep' }), 'form-button form-button--focused')).toEqual(['Zostaw']);
    expect(render(trial(), { focused: null })).not.toContain('--focused');
  });

  it('confirms an exit button with "Works"', () => {
    const html = render(trial({ note: { kind: 'works', function: 'keyboard' } }), { language: 'en' });
    expect(texts(html, 'trial__line')).toContain('Works: Keyboard');
  });
});

describe('the pane "Remote" (E04-REQ-07)', () => {
  const buttons = (['ok', 'back', 'home', 'keyboard', 'up', 'down', 'left', 'right'] as const).map((fn) => ({ function: fn, learned: fn === 'ok' }));

  it('has the reset row, the group and the eight functions with their state', () => {
    const html = renderToStaticMarkup(<RemotePane language="pl" buttons={buttons} row="back" focused />);
    expect(texts(html, 'setting-row__label')).toEqual(['Przywróć standardowe przyciski', 'OK', 'Wstecz', 'Home', 'Klawiatura', 'Góra', 'Dół', 'Lewo', 'Prawo']);
    expect(texts(html, 'setting-row__sub')).toEqual(['Usuwa wszystkie nauczone przyciski']);
    expect(texts(html, 'setting-group')).toEqual(['Przyciski']);
    // The reset row has no value.
    expect(texts(html, 'setting-row__value')).toEqual(['Nauczony', ...Array<string>(7).fill('Standardowy')]);
    expect(html).toMatch(/setting-row--focused">.*?setting-row__label">Wstecz</);
    expect(html.match(/setting-row--focused/g)).toHaveLength(1);
  });

  it('moves the list up so that the last row stays in the pane', () => {
    expect(renderToStaticMarkup(<RemotePane language="en" buttons={buttons} row="right" focused={false} />)).toMatch(/--list-offset:-\d+px/);
  });
});
