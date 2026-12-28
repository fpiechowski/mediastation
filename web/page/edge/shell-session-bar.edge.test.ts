// L3 cases of the session bar of the screen of a computer and of its dialogs in the BUILT Shell (tickets 3.6 and 3.7, AD-19, AD-30): the bundle of `web/shell/dist`
// (`npm run build:shell`) in a real headless Edge with the CSP of the Shell, with no host, no app, no window and no account. A fake
// `window.chrome.webview` gives the Shell the `moonlight` message. All names and titles are fakes.
//
// The cases save screenshots in `pl` and `en` at three scales (E03-REQ-23) to `artifacts/l3-session-bar/`, one for each content of the bar and one for
// each dialog. They check the texts, that only the name of a game is cut, that the bar and the dialog are in title-safe, that the grid stands at the
// same place with and without a bar, the name of the running game that comes and goes, the chip of the game that starts, the safe focus of each
// dialog, and the messages of the buttons to the host.
import { mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';
import type { EdgeRun } from './harness';
import { SCALES, app, evaluate, host, open, press, sentOf, settle, snapshot, textsOf, type Language } from './shell-steps';

const SHOTS_DIR = fileURLToPath(new URL('../../../artifacts/l3-session-bar/', import.meta.url));
const HOST = 'host-00000000-0000-4000-8000-000000000001';
const LONG_TITLE = 'TEST-GAME-1 with a very long title that does not fit on the line of the session bar of a computer, neither on the first line nor on the smaller second line under the message';
const GAMES = Array.from({ length: 14 }, (_, index) => ({ gameId: index + 1, title: `TEST-GAME-${index + 1}`, cover: null, pinnedAppId: null }));
const BAR_FOCUS = '.session-bar .computer__button--focused';

interface BarState {
  running?: { gameId: number; title: string | null };
  startingGame?: { hostId: string; gameId: number };
  session?: { hostId: string; gameId: number; title: string | null; background: boolean; gameEnded: boolean };
  lastOutcome?: { hostId: string; gameId: number; outcome: string; otherGameTitle: string | null };
  endingGame?: { hostId: string; gameId: number };
}

const moonlight = (rev: number, { running, startingGame, session, lastOutcome, endingGame }: BarState) => ({
  rev,
  moonlightAppId: 'moonlight',
  linkAppId: null,
  refreshing: false,
  program: null,
  openFailure: null,
  computers: [{ hostId: HOST, name: 'TEST-PC-1', state: 'on', listState: 'ready', games: GAMES, running: running ?? null }],
  startingGame: startingGame ?? null,
  session: session ?? null,
  lastOutcome: lastOutcome ?? null,
  endingGame: endingGame ?? null,
});

const session = (title: string | null, gameEnded: boolean) => ({ hostId: HOST, gameId: 1, title, background: true, gameEnded });
const outcome = (kind: string, otherGameTitle: string | null) => ({ hostId: HOST, gameId: 1, outcome: kind, otherGameTitle });

interface Words {
  running: (game: string) => string;
  unnamed: string;
  picture: string;
  lost: string;
  startFailed: string;
  otherGame: (game: string) => string;
  starting: string;
  tryAgain: string;
  openMoonlight: string;
  backToGame: string;
  backToPicture: string;
  disconnect: string;
  endGame: string;
  ending: string;
  endFailed: string;
  endTitle: string;
  endBody: string;
  endOptions: readonly string[];
  otherOptions: readonly string[];
}

const WORDS: Record<Language, Words> = {
  pl: {
    running: (game) => `Działa: ${game}`,
    unnamed: 'W grze',
    picture: 'Obraz z tego komputera jest w tle',
    lost: 'Połączenie z grą zostało przerwane',
    startFailed: 'Nie udało się połączyć z grą',
    otherGame: (game) => `Na tym komputerze działa ${game}.`,
    starting: 'Uruchamiam…',
    tryAgain: 'Spróbuj ponownie',
    openMoonlight: 'Otwórz Moonlight',
    backToGame: 'Wróć do gry',
    backToPicture: 'Wróć do obrazu',
    disconnect: 'Rozłącz',
    endGame: 'Zakończ grę',
    ending: 'Zamykam…',
    endFailed: 'Nie udało się zakończyć gry. Zakończ ją na komputerze TEST-PC-1.',
    endTitle: 'Zakończyć grę?',
    endBody: 'Niezapisany postęp przepadnie.',
    endOptions: ['Anuluj', 'Zakończ grę'],
    otherOptions: ['Wróć do działającej gry', 'Zakończ i uruchom nową', 'Anuluj'],
  },
  en: {
    running: (game) => `Running: ${game}`,
    unnamed: 'In game',
    picture: 'The picture from this computer is in the background',
    lost: 'The connection to the game was lost',
    startFailed: 'Could not connect to the game',
    otherGame: (game) => `${game} is running on this computer.`,
    starting: 'Starting…',
    tryAgain: 'Try again',
    openMoonlight: 'Open Moonlight',
    backToGame: 'Back to the game',
    backToPicture: 'Back to the picture',
    disconnect: 'Disconnect',
    endGame: 'End the game',
    ending: 'Closing…',
    endFailed: 'Could not end the game. End it on TEST-PC-1.',
    endTitle: 'End the game?',
    endBody: 'Unsaved progress will be lost.',
    endOptions: ['Cancel', 'End the game'],
    otherOptions: ['Back to the running game', 'End it and start the new one', 'Cancel'],
  },
};

/** Each content of the bar: the message, its lines, its buttons and whether a name in it is too long for the bar. */
const bars = (words: Words) => [
  { name: 'running', state: { running: { gameId: 2, title: LONG_TITLE } }, lines: [words.running(LONG_TITLE)], buttons: [words.backToGame, words.endGame], cut: true },
  { name: 'running-unnamed', state: { running: { gameId: 2, title: null } }, lines: [words.unnamed], buttons: [words.backToGame, words.endGame], cut: false },
  { name: 'session', state: { session: session('TEST-GAME-1', false) }, lines: [words.running('TEST-GAME-1')], buttons: [words.backToGame, words.disconnect, words.endGame], cut: false },
  { name: 'session-long', state: { session: session(LONG_TITLE, false) }, lines: [words.running(LONG_TITLE)], buttons: [words.backToGame, words.disconnect, words.endGame], cut: true },
  { name: 'picture', state: { session: session('TEST-GAME-1', true) }, lines: [words.picture], buttons: [words.backToPicture, words.disconnect], cut: false },
  { name: 'ending', state: { endingGame: { hostId: HOST, gameId: 1 } }, lines: [words.ending], buttons: [], cut: false },
  { name: 'lost', state: { lastOutcome: outcome('lost', null) }, lines: [words.lost], buttons: [words.backToGame], cut: false },
  { name: 'start-failed', state: { lastOutcome: outcome('startFailed', null) }, lines: [words.startFailed], buttons: [words.tryAgain, words.openMoonlight], cut: false },
  {
    name: 'start-failed-other',
    state: { lastOutcome: outcome('startFailed', LONG_TITLE) },
    lines: [words.startFailed, words.otherGame(LONG_TITLE)],
    buttons: [words.tryAgain, words.openMoonlight],
    cut: true,
  },
];

const resize = (current: EdgeRun, size: (typeof SCALES)[number]) =>
  current.cdp.send('Emulation.setDeviceMetricsOverride', { width: size.width, height: size.height, deviceScaleFactor: size.scale, mobile: false });

/** Each text whose box it does not fit, or that is not whole on the screen. In the bar only the name of a game is cut. */
const CUT = `[...document.querySelectorAll('.computer__name, .clock, .page-status, .session-bar__line, .session-bar__other, .session-bar__edge, .computer__button')]
  .filter((element) => {
    const r = element.getBoundingClientRect();
    return element.scrollWidth > element.clientWidth + 1 || element.scrollHeight > element.clientHeight + 1
      || r.left < -0.5 || r.top < -0.5 || r.right > innerWidth + 0.5 || r.bottom > innerHeight + 0.5;
  })
  .map((element) => element.className + ': ' + element.textContent)`;

/** The boxes of the bar and of its buttons, in the pixels of the 1920×1080 scene. */
const BAR_BOXES = `(() => {
  const stage = document.querySelector('.stage').getBoundingClientRect();
  const scale = stage.width / 1920;
  return [...document.querySelectorAll('.session-bar, .session-bar .computer__button')].map((element) => {
    const r = element.getBoundingClientRect();
    return { left: (r.left - stage.left) / scale, top: (r.top - stage.top) / scale, right: (r.right - stage.left) / scale, bottom: (r.bottom - stage.top) / scale };
  });
})()`;

// The focused cover is scaled up, so the place of the grid is read from a cover that never has the focus here.
const COVER_TOP = `document.querySelector('.cover:nth-child(2) .cover__art').getBoundingClientRect().top`;
const NAME_CUT = `[...document.querySelectorAll('.session-bar__name')].some((element) => element.scrollWidth > element.clientWidth)`;

/** The open dialog: its texts that do not fit, and its box in the pixels of the scene. */
const DIALOG_CUT = `[...document.querySelectorAll('.dialog, .dialog__title, .dialog__body, .dialog__button')]
  .filter((element) => element.scrollWidth > element.clientWidth + 1 || element.scrollHeight > element.clientHeight + 1)
  .map((element) => element.className + ': ' + element.textContent)`;
const DIALOG_BOX = `(() => {
  const stage = document.querySelector('.stage').getBoundingClientRect();
  const scale = stage.width / 1920;
  const r = document.querySelector('.dialog').getBoundingClientRect();
  return { left: (r.left - stage.left) / scale, top: (r.top - stage.top) / scale, right: (r.right - stage.left) / scale, bottom: (r.bottom - stage.top) / scale };
})()`;
const DIALOG_FOCUS = '.dialog__button--focused';

/** The dialog whole in title-safe, with its texts, and the focus on its first option only: the safe answer. */
async function expectDialog(current: EdgeRun, name: string, title: string, body: string | null, options: readonly string[]): Promise<void> {
  expect(await textsOf(current, '.dialog__title'), name).toEqual([title]);
  expect(await textsOf(current, '.dialog__body'), name).toEqual(body === null ? [] : [body]);
  expect(await textsOf(current, '.dialog__button'), name).toEqual(options);
  expect(await textsOf(current, DIALOG_FOCUS), name).toEqual(options.slice(0, 1));
  expect(await textsOf(current, '.session-bar .computer__button--focused, .cover--focused'), name).toEqual([]);
  expect(await evaluate(current, DIALOG_CUT), name).toEqual([]);
  const box = await evaluate<{ left: number; top: number; right: number; bottom: number }>(current, DIALOG_BOX);
  expect(box.left, name).toBeGreaterThanOrEqual(96 - 0.5);
  expect(box.right, name).toBeLessThanOrEqual(1920 - 96 + 0.5);
  expect(box.top, name).toBeGreaterThanOrEqual(54 - 0.5);
  expect(box.bottom, name).toBeLessThanOrEqual(1080 - 54 + 0.5);
}

/** The `requestId` of the last message of `type` to the host. */
const requestIdOf = (current: EdgeRun, type: string) => (sentOf(current).filter((message) => message.type === type).at(-1)!.payload as { requestId: string }).requestId;

const result = (requestId: string, action: string, errorCode: string | null, conflict: object | null) => ({ requestId, action, ok: false, errorCode, conflict });

/** The dialog opens 500 ms of no OK and no click: a little more than that. */
const afterBlock = () => new Promise((done) => setTimeout(done, 600));

async function shot(current: EdgeRun, name: string, size: (typeof SCALES)[number]): Promise<void> {
  const reply = await current.cdp.send('Page.captureScreenshot', { format: 'png' }, { timeoutMs: 15_000 });
  const data = Buffer.from(reply.data as string, 'base64');
  writeFileSync(join(SHOTS_DIR, `${name}.png`), data);
  // The header chunk of a PNG: the width and the height are at bytes 16 and 20.
  expect([data.readUInt32BE(16), data.readUInt32BE(20)], name).toEqual([size.width * size.scale, size.height * size.scale]);
}

describe('L3 Shell: the session bar of the screen of a computer in the built Shell', () => {
  /** The open screen of the computer in the built Shell, and how the host changes what it shows. */
  async function screenIn(language: Language) {
    mkdirSync(SHOTS_DIR, { recursive: true });
    const current = await open(language);
    let rev = 1;
    let seq = 1;
    const pcTile = { ...app(HOST, 'game', 'notRunning', 'moonlight', 'TEST-PC-1'), computer: { state: 'on', game: null, session: null } };
    // A new focus request closes the screen; OK opens it again with the last message.
    const openScreen = async (state: BarState, expected: string) => {
      await host(current, 'snapshot', snapshot(++rev, { apps: [pcTile], focusRequest: { target: HOST, seq: ++seq } }));
      await settle(current, '.tile--focused .tile__computer');
      await host(current, 'moonlight', moonlight(++rev, state));
      await press(current, 'ok', expected);
    };
    const send = async (state: BarState, expected: string) => {
      await host(current, 'moonlight', moonlight(++rev, state));
      await settle(current, expected);
    };
    return { current, openScreen, send };
  }

  it.each(['pl', 'en'] as const)('shows each content of the bar in %s at the three scales and sends its buttons (E03-REQ-14, E03-REQ-23)', async (language) => {
    const words = WORDS[language];
    const { current, openScreen, send } = await screenIn(language);

    for (const size of SCALES) {
      await resize(current, size);

      // With no bar the place is empty and the first cover has the focus.
      await openScreen({}, '.cover--focused');
      expect(await textsOf(current, '.session-bar')).toEqual([]);
      const top = await evaluate<number>(current, COVER_TOP);

      for (const bar of bars(words)) {
        const name = `${language}-${bar.name}-${size.scale}`;
        // Without buttons the focus is in the grid.
        const onBar = bar.buttons.length > 0;
        await openScreen(bar.state, onBar ? BAR_FOCUS : '.cover--focused');
        expect(await textsOf(current, '.session-bar__line, .session-bar__other'), name).toEqual(bar.lines);
        expect(await textsOf(current, '.session-bar .computer__button'), name).toEqual(bar.buttons);
        expect(await textsOf(current, BAR_FOCUS), name).toEqual(bar.buttons.slice(0, 1));
        expect((await textsOf(current, '.cover--focused')).length, name).toBe(onBar ? 0 : 1);
        expect(await evaluate(current, CUT), name).toEqual([]);
        expect(await evaluate(current, NAME_CUT), name).toBe(bar.cut);
        expect(await evaluate<number>(current, COVER_TOP), name).toBe(top);
        for (const box of await evaluate<{ left: number; top: number; right: number; bottom: number }[]>(current, BAR_BOXES)) {
          expect(box.left, name).toBeGreaterThanOrEqual(96 - 0.5);
          expect(box.right, name).toBeLessThanOrEqual(1920 - 96 + 0.5);
          expect(box.top, name).toBeGreaterThanOrEqual(54);
          expect(box.bottom, name).toBeLessThanOrEqual(1080 - 54);
        }
        await shot(current, name, size);
      }

      // The name of the running game goes and comes back: the bar, its button and the grid stay.
      const named = { running: { gameId: 2, title: 'TEST-GAME-2' } };
      await openScreen(named, BAR_FOCUS);
      for (const [state, line] of [
        [{ running: { gameId: 2, title: null } }, words.unnamed],
        [named, words.running('TEST-GAME-2')],
      ] as const) {
        await send(state, BAR_FOCUS);
        expect(await textsOf(current, '.session-bar__line'), language).toEqual([line]);
        expect(await textsOf(current, BAR_FOCUS), language).toEqual([words.backToGame]);
        expect(await evaluate<number>(current, COVER_TOP), language).toBe(top);
      }

      // The game that starts has its chip on its cover.
      await openScreen({ startingGame: { hostId: HOST, gameId: 2 } }, '.cover--focused');
      await settle(current, '.cover:nth-child(2) .cover__chip');
      expect(await textsOf(current, '.cover__chip')).toEqual([`progress_activity${words.starting}`]);
      await shot(current, `${language}-starting-${size.scale}`, size);
    }

    // The buttons of the bar: "Try again" sends the game of the failed start, the next button opens Moonlight, and "Back to the picture" sends no game.
    const before = sentOf(current).length;
    await openScreen({ lastOutcome: outcome('startFailed', null) }, BAR_FOCUS);
    await press(current, 'ok', BAR_FOCUS);
    await press(current, 'right', '.session-bar .computer__button--focused:nth-child(2)');
    await press(current, 'ok', BAR_FOCUS);
    await openScreen({ session: session('TEST-GAME-1', true) }, BAR_FOCUS);
    await press(current, 'ok', BAR_FOCUS);

    expect(sentOf(current).slice(before)).toEqual([
      { type: 'launchGame', payload: { requestId: expect.any(String), hostId: HOST, gameId: 1 } },
      { type: 'openMoonlight', payload: {} },
      { type: 'launchGame', payload: { requestId: expect.any(String), hostId: HOST } },
    ]);
  });

  it.each(['pl', 'en'] as const)('asks before the end of a game in %s at the three scales, with the focus on the safe answer (E03-REQ-16, E03-REQ-23)', async (language) => {
    const words = WORDS[language];
    const { current, openScreen, send } = await screenIn(language);
    const running = { gameId: 2, title: LONG_TITLE };
    const inBackground = { running, session: { ...session(LONG_TITLE, false), gameId: 2 } };

    for (const size of SCALES) {
      await resize(current, size);
      const before = sentOf(current).length;

      // "End the game" asks first; Back is "Cancel" and sends nothing.
      await openScreen(inBackground, BAR_FOCUS);
      await press(current, 'right', BAR_FOCUS);
      await press(current, 'right', BAR_FOCUS);
      await press(current, 'ok', DIALOG_FOCUS);
      await expectDialog(current, `${language}-end-${size.scale}`, words.endTitle, words.endBody, words.endOptions);
      await shot(current, `${language}-dialog-end-${size.scale}`, size);
      await press(current, 'back', BAR_FOCUS);
      expect(await textsOf(current, '.dialog')).toEqual([]);
      expect(sentOf(current).slice(before)).toEqual([]);

      // "Disconnect", and then the confirmed end: "Closing…", and the line when the game does not close.
      await press(current, 'left', BAR_FOCUS);
      await press(current, 'ok', BAR_FOCUS);
      await press(current, 'right', BAR_FOCUS);
      await press(current, 'ok', DIALOG_FOCUS);
      await press(current, 'down', DIALOG_FOCUS);
      await press(current, 'ok', BAR_FOCUS);
      expect(sentOf(current).slice(before)).toEqual([
        { type: 'disconnectGame', payload: { requestId: expect.any(String), hostId: HOST } },
        { type: 'endGame', payload: { requestId: expect.any(String), hostId: HOST, gameId: 2 } },
      ]);
      await send({ ...inBackground, endingGame: { hostId: HOST, gameId: 2 } }, '.cover--focused');
      expect(await textsOf(current, '.session-bar__line')).toEqual([words.ending]);
      await host(current, 'gameResult', result(requestIdOf(current, 'endGame'), 'end', 'endFailed', null));
      await send(inBackground, '.page-status[role="status"]');
      expect(await textsOf(current, '.page-status')).toEqual([words.endFailed]);
      expect(await evaluate(current, CUT)).toEqual([]);
      await shot(current, `${language}-end-failed-${size.scale}`, size);

      // Another game on the computer after "Try again" of a failed start: "Cancel" keeps the bar with the name of that game.
      await openScreen({ running, lastOutcome: outcome('startFailed', LONG_TITLE) }, BAR_FOCUS);
      await press(current, 'ok', BAR_FOCUS);
      await host(current, 'gameResult', result(requestIdOf(current, 'launchGame'), 'launch', null, running));
      await settle(current, DIALOG_FOCUS);
      await expectDialog(current, `${language}-other-${size.scale}`, words.otherGame(LONG_TITLE), null, words.otherOptions);
      await shot(current, `${language}-dialog-other-${size.scale}`, size);
      await press(current, 'down', DIALOG_FOCUS);
      await press(current, 'down', DIALOG_FOCUS);
      await afterBlock();
      const asked = sentOf(current).length;
      await press(current, 'ok', BAR_FOCUS);
      expect(await textsOf(current, '.dialog')).toEqual([]);
      expect(await textsOf(current, '.session-bar__line, .session-bar__other')).toEqual([words.startFailed, words.otherGame(LONG_TITLE)]);
      expect(sentOf(current).length).toBe(asked);
    }
  });
});
