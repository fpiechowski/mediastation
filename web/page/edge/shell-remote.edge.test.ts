// L3 cases of the learning of the remote in the BUILT Shell (ticket 4.1, AD-19, AD-28): the bundle of `web/shell/dist` (`npm run build:shell`) in a
// real headless Edge, with no host, no app, no window and no account. The fake host gives the `settings` with the list of the remote and sends
// the `learning` messages that the Orchestrator sends.
//
// The first case saves a screenshot of the list, the dialog, the step with each of its notes, the trial and each result in the header to
// `artifacts/l3-remote/`, in `pl` and `en` at three scales: a TV of 1080p at 100%, and a TV of 4K at 150% and 300% of Windows.
import { mkdirSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';
import { SCALES, type Language, click, evaluate, host, open, press, sentOf, settle, shoot, textsOf } from './shell-steps';
import type { EdgeRun } from './harness';

const DIR = fileURLToPath(new URL('../../../artifacts/l3-remote/', import.meta.url));

const EXPECTED: Record<
  Language,
  {
    functions: string[];
    dialog: string;
    step: string[];
    other: string;
    windows: string;
    trial: string;
    works: string;
    buttons: string[];
    saved: string;
    reverted: string;
    unchanged: string;
  }
> = {
  pl: {
    functions: ['OK', 'Wstecz', 'Home', 'Klawiatura', 'Góra', 'Dół', 'Lewo', 'Prawo'],
    dialog: 'Przywrócić standardowe przyciski?',
    step: ['jeszcze 10 s', 'Nie masz takiego przycisku? Poczekaj, zostawię go bez zmiany.', 'Przytrzymaj Wstecz, żeby przerwać.'],
    other: 'Ten przycisk ma już funkcję: Wstecz. Naciśnij inny.',
    windows: 'Tego przycisku używa Windows. Naciśnij inny.',
    trial: 'Wypróbuj nowe przyciski',
    works: 'Działa: Wstecz',
    buttons: ['Cofnij', 'Zostaw'],
    saved: 'Zapisano',
    reverted: 'Wróciły poprzednie przyciski',
    unchanged: 'Przyciski bez zmian',
  },
  en: {
    functions: ['OK', 'Back', 'Home', 'Keyboard', 'Up', 'Down', 'Left', 'Right'],
    dialog: 'Restore the standard buttons?',
    step: ['10 s left', 'No such button? Wait, and it stays as it is.', 'Hold Back to stop.'],
    other: 'This button already has a function: Back. Press another one.',
    windows: 'Windows uses this button. Press another one.',
    trial: 'Try the new buttons',
    works: 'Works: Back',
    buttons: ['Undo', 'Keep'],
    saved: 'Saved',
    reverted: 'The previous buttons are back',
    unchanged: 'Buttons not changed',
  },
};

/** The elements of the step and of the trial that do not lie whole on the screen. */
const LEARNING_OUTSIDE = `[...document.querySelectorAll('.learn > *, .trial, .trial > *, .trial .form-button')]
  .filter((element) => { const r = element.getBoundingClientRect(); return r.left < -0.5 || r.top < -0.5 || r.right > innerWidth + 0.5 || r.bottom > innerHeight + 0.5; })
  .map((element) => element.className + ': ' + JSON.stringify(element.getBoundingClientRect()))`;

let rev = 0;
const learning = (current: EdgeRun, extra: object) =>
  host(current, 'learning', { rev: ++rev, learnId: 1, stage: 'none', function: 'ok', secondsLeft: null, note: null, result: null, ...extra });

/** From the home screen to the list of the remote: the header, the settings, the third section, under "Moonlight". */
async function openRemote(current: EdgeRun): Promise<void> {
  await press(current, 'up', '.tab--focused');
  await press(current, 'up', '.settings-button--focused');
  await press(current, 'ok', '.section--focused');
  await press(current, 'down', '.section--focused:nth-child(2)');
  await press(current, 'down', '.section--focused:nth-child(3)');
  await press(current, 'ok', '.setting-row--focused');
}

describe('L3 Shell: the learning of the remote in the built Shell', () => {
  it.each(['pl', 'en'] as const)('draws the list, the step and the trial in %s at the three scales', async (language) => {
    mkdirSync(DIR, { recursive: true });
    const current = await open(language);
    const expected = EXPECTED[language];
    await openRemote(current);

    for (const size of SCALES) {
      await current.cdp.send('Emulation.setDeviceMetricsOverride', { width: size.width, height: size.height, deviceScaleFactor: size.scale, mobile: false });
      const name = (page: string) => `${language}-${page}-${size.scale}`;
      await settle(current, '.setting-row--focused');
      expect((await textsOf(current, '.pane__list .setting-row__label')).slice(1)).toEqual(expected.functions);
      await shoot(current, name('list'), size, DIR);

      await press(current, 'ok', '.dialog__button--focused');
      expect(await textsOf(current, '.dialog__title')).toEqual([expected.dialog]);
      await shoot(current, name('reset-dialog'), size, DIR);
      await press(current, 'back', '.setting-row--focused');

      // The last row of the list: it stands whole on the screen.
      for (let index = 0; index < expected.functions.length; index++) await press(current, 'down', '.setting-row--focused');
      await shoot(current, name('list-end'), size, DIR);
      for (let index = 0; index < expected.functions.length; index++) await press(current, 'up', '.setting-row--focused');

      await learning(current, { stage: 'step', secondsLeft: 10 });
      await settle(current, '.learn');
      expect(await textsOf(current, '.learn__function')).toEqual([expected.functions[0]]);
      expect(await textsOf(current, '.learn__line')).toEqual(expected.step);
      expect(await evaluate(current, LEARNING_OUTSIDE), name('step')).toEqual([]);
      await shoot(current, name('step'), size, DIR);

      await learning(current, { stage: 'step', secondsLeft: 10, note: { kind: 'otherFunction', function: 'back' } });
      await settle(current, '.learn');
      expect((await textsOf(current, '.learn__line'))[1]).toBe(expected.other);
      expect(await evaluate(current, LEARNING_OUTSIDE), name('step-other')).toEqual([]);
      await shoot(current, name('step-other'), size, DIR);

      await learning(current, { stage: 'step', secondsLeft: 10, note: { kind: 'usedByWindows', function: null } });
      await settle(current, '.learn');
      expect((await textsOf(current, '.learn__line'))[1]).toBe(expected.windows);
      await shoot(current, name('step-windows'), size, DIR);

      await learning(current, { stage: 'trial', secondsLeft: 20 });
      await settle(current, '.trial .form-button--focused:nth-child(1)');
      expect(await textsOf(current, '.trial__title')).toEqual([expected.trial]);
      expect(await textsOf(current, '.trial .form-button')).toEqual(expected.buttons);
      await learning(current, { stage: 'trial', secondsLeft: 14, note: { kind: 'works', function: 'back' } });
      await press(current, 'right', '.trial .form-button--focused:nth-child(2)');
      expect(await textsOf(current, '.trial__line[role="status"]')).toEqual([expected.works]);
      expect(await evaluate(current, LEARNING_OUTSIDE), name('trial')).toEqual([]);
      await shoot(current, name('trial'), size, DIR);

      // Each result comes back to the list with its words in the header.
      for (const result of ['saved', 'reverted', 'unchanged'] as const) {
        await learning(current, { stage: 'step', secondsLeft: 10 });
        await settle(current, '.learn');
        await learning(current, { result });
        await settle(current, '.settings-status');
        expect((await textsOf(current, '.settings-status'))[0]).toContain(expected[result]);
        await shoot(current, name(result), size, DIR);
      }
    }
  });

  it.each(['pl', 'en'] as const)('sends the start of the learning and the decision of the trial in %s, also by a click (E01-REQ-14)', async (language) => {
    const current = await open(language);
    await openRemote(current);
    await press(current, 'down', '.setting-row--focused:nth-child(3)');
    await press(current, 'ok', '.setting-row--focused');
    expect(sentOf(current)).toEqual([{ type: 'startLearning', payload: { function: 'ok' } }]);

    await learning(current, { stage: 'step', secondsLeft: 10 });
    await settle(current, '.learn');
    await learning(current, { stage: 'trial', secondsLeft: 20 });
    await settle(current, '.trial .form-button--focused');
    await click(current, '.trial .form-button:nth-child(2)', '.trial');
    expect(sentOf(current).at(-1)).toEqual({ type: 'decideLearning', payload: { learnId: 1, keep: true } });

    await learning(current, { result: 'saved' });
    await settle(current, '.settings-status');

    // "Undo" by the remote.
    await press(current, 'ok', '.setting-row--focused');
    await learning(current, { learnId: 2, stage: 'trial', secondsLeft: 20 });
    await settle(current, '.trial .form-button--focused:nth-child(1)');
    await press(current, 'ok', '.trial');
    expect(sentOf(current).at(-1)).toEqual({ type: 'decideLearning', payload: { learnId: 2, keep: false } });
    await learning(current, { learnId: 2, result: 'reverted' });
    await settle(current, '.settings-status');

    // A trial that nobody confirms: the Shell sends nothing, and the end of the host brings the list back.
    await press(current, 'ok', '.setting-row--focused');
    await learning(current, { learnId: 3, stage: 'trial', secondsLeft: 20 });
    await settle(current, '.trial .form-button--focused');
    const sent = sentOf(current).length;
    await learning(current, { learnId: 3, stage: 'trial', secondsLeft: 1 });
    await learning(current, { learnId: 3, result: 'reverted' });
    await settle(current, '.settings-status');
    expect((await textsOf(current, '.settings-status'))[0]).toContain(EXPECTED[language].reverted);
    expect(await textsOf(current, '.trial__title')).toEqual([]);
    expect(sentOf(current)).toHaveLength(sent);
  });
});
