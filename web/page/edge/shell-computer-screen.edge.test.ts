// L3 case of the screen of a Moonlight computer in the BUILT Shell (ticket 3.4, AD-19, AD-29): the bundle of `web/shell/dist` (`npm run build:shell`)
// in a real headless Edge with the CSP of the Shell, with no host, no app, no window and no account. A fake `window.chrome.webview` gives the Shell
// the `moonlight` message, and the test serves made-up covers under the images host. All names and titles are fakes.
//
// The case saves screenshots in `pl` and `en` at three scales (E03-REQ-23) to `artifacts/l3-computer-screen/`: the grid, the first read, a computer
// that does not answer, a failed read, a denied read, an unpaired computer and an empty list. It checks the texts, that only the name of a game and
// the title on a gradient are cut, that the focused cover with its name is in title-safe, that no cover is drawn larger than its image, that each
// image is asked once, and the messages to the host.
import { mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';
import type { EdgeRun } from './harness';
import { SCALES, app, evaluate, host, open, png, press, sentOf, settle, snapshot, textsOf, type Language } from './shell-steps';

const SHOTS_DIR = fileURLToPath(new URL('../../../artifacts/l3-computer-screen/', import.meta.url));
const IMAGES = 'https://images.mediastation.example';
const HOST = 'host-00000000-0000-4000-8000-000000000001';
const LONG_TITLE = 'Test Game with a very long title that does not fit under one cover';

const cover = (red: number, green: number, blue: number) => png(600, 800, (x, y) => [red, green, (blue + x + y) % 256]);
const IMAGE_FILES = { [`${IMAGES}/one.png`]: cover(120, 60, 20), [`${IMAGES}/two.png`]: cover(20, 90, 60) };

/** 14 games: covers that load, one with no file, and games with no cover, one with a long title and one with an empty title. */
const GAMES = Array.from({ length: 14 }, (_, index) => {
  const file = index === 2 ? 'gone.png' : index % 3 === 0 ? 'one.png' : index % 3 === 1 ? 'two.png' : null;
  const title = index === 1 ? LONG_TITLE : index === 5 ? '' : `TEST-GAME-${index + 1}`;
  return { gameId: index + 1, title, cover: file === null ? null : { host: 'images', file }, pinnedAppId: null };
});

const computer = (state: string, listState: string, games: object[] = []) => ({ hostId: HOST, name: 'TEST-PC-1', state, listState, games });
const moonlight = (rev: number, state: string, listState: string, games?: object[]) => ({ rev, moonlightAppId: 'moonlight', linkAppId: null, refreshing: false, program: null, openFailure: null, computers: [computer(state, listState, games)] });

/** Each body with the message that gives it; each one opens the screen again. */
const BODIES = [
  { body: 'grid', computer: ['on', 'ready', GAMES] },
  { body: 'loading', computer: ['on', 'reading', []] },
  { body: 'off', computer: ['off', 'none', []] },
  { body: 'failed', computer: ['on', 'failed', []] },
  { body: 'denied', computer: ['on', 'listDenied', []] },
  { body: 'unpaired', computer: ['unpaired', 'none', []] },
  { body: 'empty', computer: ['on', 'ready', []] },
] as const;

type Words = { line: Record<(typeof BODIES)[number]['body'], string>; heading: Partial<Record<(typeof BODIES)[number]['body'], string>>; buttons: Partial<Record<(typeof BODIES)[number]['body'], string[]>>; denied: string };

const WORDS: Record<Language, Words> = {
  pl: {
    line: { grid: 'Włączony · gry i aplikacje: 14', loading: 'Włączony', off: 'Wyłączony', failed: 'Włączony', denied: 'Włączony', unpaired: 'Niesparowany', empty: 'Włączony' },
    heading: { loading: 'Czytam listę gier z komputera', off: 'Ten komputer nie odpowiada', failed: 'Nie udało się wczytać gier', denied: 'Ten komputer nie pozwala wczytać listy gier', unpaired: 'Sparuj w oknie Moonlight', empty: 'Ten komputer nie udostępnia żadnej gry' },
    buttons: { off: ['Sprawdź ponownie', 'Otwórz Moonlight'], failed: ['Spróbuj ponownie', 'Otwórz Moonlight'], denied: ['Spróbuj ponownie', 'Otwórz Moonlight'], unpaired: ['Otwórz Moonlight'] },
    denied: 'Ten komputer nie pozwala wczytać listy gier. Zmień uprawnienia w Vibepollo na tamtym komputerze.',
  },
  en: {
    line: { grid: 'On · games and apps: 14', loading: 'On', off: 'Off', failed: 'On', denied: 'On', unpaired: 'Not paired', empty: 'On' },
    heading: { loading: 'Reading the list of games', off: 'This computer is not answering', failed: 'Could not load the games', denied: 'This computer does not let me read its list of games', unpaired: 'Pair it in the Moonlight window', empty: 'This computer shares no games' },
    buttons: { off: ['Check again', 'Open Moonlight'], failed: ['Try again', 'Open Moonlight'], denied: ['Try again', 'Open Moonlight'], unpaired: ['Open Moonlight'] },
    denied: 'This computer does not let me read its list of games. Change the permissions in Vibepollo on that computer.',
  },
};

const resize = (current: EdgeRun, size: (typeof SCALES)[number]) =>
  current.cdp.send('Emulation.setDeviceMetricsOverride', { width: size.width, height: size.height, deviceScaleFactor: size.scale, mobile: false });

/** Each text whose box it does not fit, or that is not whole on the screen. Only the name of a game and the title on a gradient are cut. */
const CUT = `[...document.querySelectorAll('.computer__name, .clock, .page-status, .computer__heading, .computer__text, .computer__button')]
  .filter((element) => {
    const r = element.getBoundingClientRect();
    return element.scrollWidth > element.clientWidth + 1 || element.scrollHeight > element.clientHeight + 1
      || r.left < -0.5 || r.top < -0.5 || r.right > innerWidth + 0.5 || r.bottom > innerHeight + 0.5;
  })
  .map((element) => element.className + ': ' + element.textContent)`;

/** The focused cover with its ring and its name, in the pixels of the 1920×1080 scene. */
const FOCUS_BOX = `(() => {
  const stage = document.querySelector('.stage').getBoundingClientRect();
  const scale = stage.width / 1920;
  const art = document.querySelector('.cover--focused .cover__art').getBoundingClientRect();
  const name = document.querySelector('.cover--focused .cover__name').getBoundingClientRect();
  const ring = 5 * 1.08 * scale;
  return {
    left: (art.left - ring - stage.left) / scale,
    top: (art.top - ring - stage.top) / scale,
    right: (art.right + ring - stage.left) / scale,
    bottom: (name.bottom - stage.top) / scale,
  };
})()`;

/** The width in device pixels of the widest cover as drawn, the width of its image, and whether the images load. */
const COVER_PIXELS = `[...document.querySelectorAll('.cover__image')].map((image) => [image.naturalWidth, image.getBoundingClientRect().width * devicePixelRatio])`;

async function shot(current: EdgeRun, name: string, size: (typeof SCALES)[number]): Promise<void> {
  const reply = await current.cdp.send('Page.captureScreenshot', { format: 'png' }, { timeoutMs: 15_000 });
  const data = Buffer.from(reply.data as string, 'base64');
  writeFileSync(join(SHOTS_DIR, `${name}.png`), data);
  // The header chunk of a PNG: the width and the height are at bytes 16 and 20.
  expect([data.readUInt32BE(16), data.readUInt32BE(20)], name).toEqual([size.width * size.scale, size.height * size.scale]);
}

describe('L3 Shell: the screen of a computer in the built Shell', () => {
  it.each(['pl', 'en'] as const)('shows each body of the screen in %s at the three scales and reads each cover once (E03-REQ-07, E03-REQ-08, E03-REQ-23)', async (language) => {
    mkdirSync(SHOTS_DIR, { recursive: true });
    const words = WORDS[language];
    const current = await open(language, undefined, undefined, IMAGE_FILES);
    let rev = 1;
    let seq = 1;
    const pcTile = { ...app(HOST, 'game', 'notRunning', 'moonlight', 'TEST-PC-1'), computer: { state: 'on', game: null } };
    const show = () => host(current, 'snapshot', snapshot(++rev, { apps: [pcTile], focusRequest: { target: HOST, seq: ++seq } }));

    for (const size of SCALES) {
      await resize(current, size);
      for (const page of BODIES) {
        const [state, listState, games] = page.computer;
        const name = `${language}-${page.body}-${size.scale}`;
        // A new focus request closes the screen; OK opens it again with the new message.
        await show();
        await settle(current, '.tile--focused .tile__computer');
        await host(current, 'moonlight', moonlight(++rev, state, listState, games as readonly object[] as object[]));
        await press(current, 'ok', page.body === 'grid' ? '.cover--focused' : '.computer__heading');

        expect(await textsOf(current, '.computer__name'), name).toEqual(['TEST-PC-1']);
        expect(await textsOf(current, '.page-status'), name).toEqual([words.line[page.body]]);
        expect(await textsOf(current, '.computer__heading'), name).toEqual(page.body === 'grid' ? [] : [words.heading[page.body]]);
        expect(await textsOf(current, '.computer__button'), name).toEqual(words.buttons[page.body] ?? []);
        expect(await textsOf(current, '.computer__button--focused'), name).toEqual(words.buttons[page.body]?.slice(0, 1) ?? []);
        expect(await evaluate(current, CUT), name).toEqual([]);

        if (page.body === 'grid') {
          // The images that are there load, the missing file gives its title on the gradient, and no cover is drawn larger than its image.
          await settle(current, '.cover:nth-child(3) .cover__title');
          await settle(current, '.cover--focused .cover__image');
          await evaluate(current, `Promise.all([...document.images].map((image) => image.decode()))`);
          const covers = await evaluate<[number, number][]>(current, COVER_PIXELS);
          expect(covers.length, name).toBeGreaterThan(0);
          for (const [natural, drawn] of covers) {
            expect(natural, name).toBe(600);
            expect(drawn, name).toBeLessThanOrEqual(600);
          }
          expect(await evaluate(current, `((e) => e.scrollWidth > e.clientWidth)(document.querySelector('.cover:nth-child(2) .cover__name'))`)).toBe(true);
          await shot(current, name, size);

          // Down to the last row: the grid moves, and the focused cover with its name stays in title-safe.
          for (const [kind, count] of [['right', 5], ['down', 2]] as const) {
            for (let step = 0; step < count; step++) await press(current, kind, '.cover--focused');
            const box = await evaluate(current, FOCUS_BOX);
            expect(box.left, `${name} ${kind}`).toBeGreaterThanOrEqual(96);
            expect(box.right, `${name} ${kind}`).toBeLessThanOrEqual(1920 - 96);
            expect(box.top, `${name} ${kind}`).toBeGreaterThanOrEqual(54);
            expect(box.bottom, `${name} ${kind}`).toBeLessThanOrEqual(1080 - 54 + 0.5);
          }
          await shot(current, `${language}-grid-end-${size.scale}`, size);
        } else {
          await shot(current, name, size);
        }
      }

      // With games on the screen a denied list stands in the line.
      await show();
      await settle(current, '.tile--focused .tile__computer');
      await host(current, 'moonlight', moonlight(++rev, 'on', 'listDenied', GAMES));
      await press(current, 'ok', '.cover--focused');
      expect(await textsOf(current, '.page-status')).toEqual([words.denied]);
      expect(await evaluate(current, CUT), `${language} denied line at ${size.scale}`).toEqual([]);
    }

    // Each image address is asked once, also the file that is not there.
    const asked = current.requests.map((request) => request.url).filter((url) => url.startsWith(IMAGES));
    expect(asked.sort()).toEqual([`${IMAGES}/gone.png`, `${IMAGES}/one.png`, `${IMAGES}/two.png`]);

    // The messages of the screen: the view with its computer, the buttons, and Back to the Game tab.
    await show();
    await settle(current, '.tile--focused .tile__computer');
    await host(current, 'moonlight', moonlight(++rev, 'off', 'none', []));
    await press(current, 'ok', '.computer__button--focused');
    await press(current, 'ok', '.computer__button--focused');
    await press(current, 'right', '.computer__button--focused:nth-child(2)');
    await press(current, 'ok', '.computer__button--focused');
    await press(current, 'back', '.tile--focused .tile__computer');

    expect(sentOf(current)).toEqual([
      { type: 'refreshHosts', payload: { hostId: HOST } },
      { type: 'openMoonlight', payload: {} },
    ]);
    const views = current.messages.filter((message) => message.type === 'viewChanged').map((message) => message.payload);
    expect(views.slice(-2)).toEqual([
      { view: 'computer', hostId: HOST },
      { view: 'home', tab: 'game' },
    ]);
  });
});
