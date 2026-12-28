// L3 case of the session bar of the screen of a computer in the BUILT Shell (ticket 3.6, AD-19, AD-30): the bundle of `web/shell/dist`
// (`npm run build:shell`) in a real headless Edge with the CSP of the Shell, with no host, no app, no window and no account. A fake
// `window.chrome.webview` gives the Shell the `moonlight` message. All names and titles are fakes.
//
// The case saves screenshots in `pl` and `en` at three scales (E03-REQ-23) to `artifacts/l3-session-bar/`, one for each content of the bar. It checks
// the texts, that only the name of a game is cut, that the bar is in title-safe, that the grid stands at the same place with and without a bar, the
// name of the running game that comes and goes, the chip of the game that starts, and the messages of the buttons to the host.
import { mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';
import type { EdgeRun } from './harness';
import { SCALES, app, evaluate, host, open, press, sentOf, settle, snapshot, textsOf, type Language } from './shell-steps';

const SHOTS_DIR = fileURLToPath(new URL('../../../artifacts/l3-session-bar/', import.meta.url));
const HOST = 'host-00000000-0000-4000-8000-000000000001';
const LONG_TITLE = 'TEST-GAME-1 with a very long title that does not fit on the line of the session bar of a computer, neither on the first line nor on the smaller second line under the message';
const GAMES = Array.from({ length: 14 }, (_, index) => ({ gameId: index + 1, title: `TEST-GAME-${index + 1}`, cover: null }));
const BAR_FOCUS = '.session-bar .computer__button--focused';

interface BarState {
  running?: { gameId: number; title: string | null };
  startingGame?: { hostId: string; gameId: number };
  session?: { hostId: string; gameId: number; title: string | null; background: boolean; gameEnded: boolean };
  lastOutcome?: { hostId: string; gameId: number; outcome: string; otherGameTitle: string | null };
}

const moonlight = (rev: number, { running, startingGame, session, lastOutcome }: BarState) => ({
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
  },
};

/** Each content of the bar: the message, its lines, its buttons and whether a name in it is too long for the bar. */
const bars = (words: Words) => [
  { name: 'running', state: { running: { gameId: 2, title: LONG_TITLE } }, lines: [words.running(LONG_TITLE)], buttons: [words.backToGame], cut: true },
  { name: 'running-unnamed', state: { running: { gameId: 2, title: null } }, lines: [words.unnamed], buttons: [words.backToGame], cut: false },
  { name: 'session', state: { session: session('TEST-GAME-1', false) }, lines: [words.running('TEST-GAME-1')], buttons: [words.backToGame], cut: false },
  { name: 'picture', state: { session: session('TEST-GAME-1', true) }, lines: [words.picture], buttons: [words.backToPicture], cut: false },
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

async function shot(current: EdgeRun, name: string, size: (typeof SCALES)[number]): Promise<void> {
  const reply = await current.cdp.send('Page.captureScreenshot', { format: 'png' }, { timeoutMs: 15_000 });
  const data = Buffer.from(reply.data as string, 'base64');
  writeFileSync(join(SHOTS_DIR, `${name}.png`), data);
  // The header chunk of a PNG: the width and the height are at bytes 16 and 20.
  expect([data.readUInt32BE(16), data.readUInt32BE(20)], name).toEqual([size.width * size.scale, size.height * size.scale]);
}

describe('L3 Shell: the session bar of the screen of a computer in the built Shell', () => {
  it.each(['pl', 'en'] as const)('shows each content of the bar in %s at the three scales and sends its buttons (E03-REQ-14, E03-REQ-23)', async (language) => {
    mkdirSync(SHOTS_DIR, { recursive: true });
    const words = WORDS[language];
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

    for (const size of SCALES) {
      await resize(current, size);

      // With no bar the place is empty and the first cover has the focus.
      await openScreen({}, '.cover--focused');
      expect(await textsOf(current, '.session-bar')).toEqual([]);
      const top = await evaluate<number>(current, COVER_TOP);

      for (const bar of bars(words)) {
        const name = `${language}-${bar.name}-${size.scale}`;
        await openScreen(bar.state, BAR_FOCUS);
        expect(await textsOf(current, '.session-bar__line, .session-bar__other'), name).toEqual(bar.lines);
        expect(await textsOf(current, '.session-bar .computer__button'), name).toEqual(bar.buttons);
        expect(await textsOf(current, BAR_FOCUS), name).toEqual(bar.buttons.slice(0, 1));
        expect(await textsOf(current, '.cover--focused'), name).toEqual([]);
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
});
