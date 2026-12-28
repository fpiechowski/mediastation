// L3 case of the pinned games in the BUILT Shell (ticket 3.9, AD-19, AD-29): the bundle of `web/shell/dist` (`npm run build:shell`) in a real headless Edge,
// with no host, no app, no window and no account. A fake `window.chrome.webview` gives the Shell snapshots with pinned games in every state of their tile.
// All names are fakes.
//
// The case saves screenshots in `pl` and `en` at three scales to `artifacts/l3-pinned/`: a TV of 1080p at 100%, and a TV of 4K at 150% and 300% of Windows.
// It checks the texts, that no chip, line, name or menu is cut or leaves the screen (E03-REQ-23), one focus with a menu or a dialog (E03-REQ-18), and the
// menu of a cover with its hint (E03-REQ-17).
import { mkdirSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';
import { STRINGS } from '../../contracts/generated/strings';
import type { EdgeRun } from './harness';
import { SCALES, app, clickScript, evaluate, host, open, png, press, sentOf, settle, shoot, snapshot, textsOf, type Language } from './shell-steps';

const SHOTS_DIR = fileURLToPath(new URL('../../../artifacts/l3-pinned/', import.meta.url));
const IMAGES = 'https://images.mediastation.example';
const HOST = 'host-00000000-0000-4000-8000-000000000001';
const LONG_TITLE = 'TEST-GAME-3 with a very long title that does not fit on the line of one tile';

const IMAGE_FILES = { [`${IMAGES}/cover.png`]: png(600, 800, (x, y) => [40, 90, (x + y) % 256]) };
const COVER = { host: 'images', file: 'cover.png' };

type Extra = { state?: string; title?: string; icon?: object | null; reason?: string | null; other?: string | null; computer?: string; running?: boolean; gameEnded?: boolean };

const pinned = (number: number, extra: Extra = {}) => ({
  ...app(`game-0000000${number}`, 'game', extra.state ?? 'notRunning', 'moonlight', extra.title ?? `TEST-GAME-${number}`),
  icon: extra.icon === undefined ? COVER : extra.icon,
  unavailableReason: extra.reason ?? null,
  otherGameTitle: extra.other ?? null,
  pinnedGame: { hostId: HOST, gameId: number, computer: extra.computer ?? 'on', running: extra.running ?? false, gameEnded: extra.gameEnded ?? false },
});

type Words = (typeof STRINGS)['pl'];

/** Three tiles for each page, because a row of 1080p has the space of three. Each tile with its chip (the icon and the label) and its line. */
const pages = (words: Words) => {
  const otherGame = String(words['computer.bar.otherGame']).replace('{game}', LONG_TITLE);
  const muted = `volume_off${words['tile.chip.muted']}`;
  return [
    {
      name: 'ready',
      tiles: [
        { tile: pinned(1), chip: null, line: '', menu: ['unpin'] },
        { tile: pinned(2, { running: true }), chip: `play_arrow${words['tile.chip.gameRunning']}`, line: '', menu: ['endGame', 'unpin'] },
        { tile: pinned(3, { state: 'background' }), chip: muted, line: String(words['tile.line.backgroundMuted']), menu: ['disconnect', 'endGame', 'unpin'] },
      ],
    },
    {
      name: 'busy',
      tiles: [
        { tile: pinned(1, { state: 'failed', other: LONG_TITLE, title: LONG_TITLE }), chip: `error${words['tile.chip.notResponding']}`, line: otherGame, menu: ['restart', 'unpin'] },
        { tile: pinned(2, { state: 'starting' }), chip: `progress_activity${words['computer.starting']}`, line: String(words['tile.line.starting']), menu: ['unpin'] },
        { tile: pinned(3, { computer: 'off' }), chip: `power_settings_new${words['tile.chip.computerOff']}`, line: String(words['tile.line.computerOff']), menu: ['unpin'] },
      ],
    },
    {
      name: 'missing',
      tiles: [
        { tile: pinned(1, { computer: 'unpaired', icon: { host: 'images', file: 'gone.png' } }), chip: `link_off${words['tile.chip.unpaired']}`, line: String(words['tile.line.unpaired']), menu: ['unpin'] },
        { tile: pinned(2, { state: 'unavailable', reason: 'hostMissing', icon: null }), chip: `block${words['tile.chip.unavailable']}`, line: String(words['tile.line.hostMissing']), menu: ['unpin'] },
        { tile: pinned(3, { state: 'failed', icon: null, title: LONG_TITLE }), chip: `error${words['tile.chip.notResponding']}`, line: String(words['tile.line.stuck']), menu: ['restart', 'unpin'] },
      ],
    },
  ];
};

const MENU_LABELS = {
  restart: ['restart_alt', 'menu.restart'],
  disconnect: ['link_off', 'computer.bar.disconnect'],
  endGame: ['close', 'computer.bar.endGame'],
  unpin: ['keep_off', 'menu.unpin'],
  start: ['play_arrow', 'menu.start'],
  pin: ['push_pin', 'menu.pin'],
} as const;

const menuTexts = (words: Words, items: string[]) => items.map((item) => `${MENU_LABELS[item as keyof typeof MENU_LABELS][0]}${String(words[MENU_LABELS[item as keyof typeof MENU_LABELS][1]])}`);

/** Each chip, line, name, menu and dialog whose text does not fit its box, or whose box is not whole on the screen. A long name has its ellipsis. */
const CUT = `[...document.querySelectorAll('.tile__line, .tile .chip, .tile__name, .tile__titled-edge, .appmenu, .appmenu__item, .dialog, .session-hint')]
  .filter((element) => {
    const r = element.getBoundingClientRect();
    const fits = (element.scrollWidth <= element.clientWidth + 1 || getComputedStyle(element).textOverflow === 'ellipsis')
      && element.scrollHeight <= element.clientHeight + 1;
    return !fits || r.left < -0.5 || r.top < -0.5 || r.right > innerWidth + 0.5 || r.bottom > innerHeight + 0.5;
  })
  .map((element) => element.className + ': ' + element.textContent)`;

/** Each part of a pinned tile with a cover that leaves its card. */
const OUT_OF_CARD = `[...document.querySelectorAll('.tile--pinned .tile__card')].flatMap((card) => {
  const box = card.getBoundingClientRect();
  return [...card.querySelectorAll('.tile__cover, .tile__pinned-title, .chip')]
    .filter((part) => {
      const r = part.getBoundingClientRect();
      return r.left < box.left - 0.5 || r.top < box.top - 0.5 || r.right > box.right + 0.5 || r.bottom > box.bottom + 0.5;
    })
    .map((part) => part.className);
})`;

const resize = (current: EdgeRun, size: (typeof SCALES)[number]) =>
  current.cdp.send('Emulation.setDeviceMetricsOverride', { width: size.width, height: size.height, deviceScaleFactor: size.scale, mobile: false });

const action = (current: EdgeRun, kind: string, phase = 'press') =>
  evaluate(current, `window.__host('action', { kind: ${JSON.stringify(kind)}, phase: ${JSON.stringify(phase)}, source: 'keyboard', tsMono: 1 })`);

/** The menu and the dialog block OK for a short time after something moves under the focus. */
const wait = (current: EdgeRun) => evaluate(current, 'new Promise((done) => setTimeout(done, 600))');

describe('L3 Shell: the pinned games in the built Shell', () => {
  it.each(['pl', 'en'] as const)('shows each state of a pinned tile and its menu in %s at the three scales (E03-REQ-18, E03-REQ-23)', async (language: Language) => {
    mkdirSync(SHOTS_DIR, { recursive: true });
    const words = STRINGS[language] as Words;
    const current = await open(language, undefined, undefined, IMAGE_FILES);
    let rev = 1;
    let seq = 1;

    for (const size of SCALES) {
      await resize(current, size);
      for (const page of pages(words)) {
        const name = `${language}-${page.name}-${size.scale}`;
        const apps = page.tiles.map((entry) => entry.tile);
        await host(current, 'snapshot', snapshot(++rev, { apps, focusRequest: { target: apps[0]!.appId, seq: ++seq } }));
        await settle(current, '.tile--focused');

        expect(await textsOf(current, '.tile__name'), name).toEqual(apps.map((tile) => tile.title));
        expect(await textsOf(current, '.tile .chip'), name).toEqual(page.tiles.flatMap((entry) => (entry.chip === null ? [] : [entry.chip])));
        expect(await textsOf(current, '.tile__line'), name).toEqual(page.tiles.map((entry) => entry.line));
        expect(await evaluate(current, CUT), name).toEqual([]);
        expect(await evaluate(current, OUT_OF_CARD), name).toEqual([]);
        // A cover file that is not there gives the title on the gradient, as no cover does.
        if (page.name === 'missing') expect(await textsOf(current, '.tile__mark'), name).toContain(apps[0]!.title);
        await shoot(current, name, size, SHOTS_DIR);

        // The focus request gave the focus to a pinned game, so OK waits.
        await wait(current);
        for (const [index, entry] of page.tiles.entries()) {
          if (index > 0) await press(current, 'right', '.tile--focused');
          await action(current, 'ok', 'long');
          await settle(current, '.appmenu');
          const at = `${name} menu ${index}`;
          expect(await textsOf(current, '.appmenu__item'), at).toEqual(menuTexts(words, entry.menu));
          expect(await textsOf(current, '.appmenu__item--focus'), at).toEqual(menuTexts(words, entry.menu.slice(0, 1)));
          expect(await textsOf(current, '.tile--focused'), at).toEqual([]);
          expect(await evaluate(current, CUT), at).toEqual([]);
          if (index === 2) await shoot(current, `${name}-menu`, size, SHOTS_DIR);
          await press(current, 'back', '.tile--focused');
        }
      }

      // The question before the end of a game, from the menu of a game that runs.
      const apps = pages(words)[0]!.tiles.map((entry) => entry.tile);
      await host(current, 'snapshot', snapshot(++rev, { apps, focusRequest: { target: apps[1]!.appId, seq: ++seq } }));
      await settle(current, '.tile--focused');
      await wait(current);
      await action(current, 'ok', 'long');
      await settle(current, '.appmenu');
      await wait(current);
      await press(current, 'ok', '.dialog');
      expect(await textsOf(current, '.tile--focused'), `${language} dialog at ${size.scale}`).toEqual([]);
      expect(await evaluate(current, CUT), `${language} dialog at ${size.scale}`).toEqual([]);
      await shoot(current, `${language}-dialog-${size.scale}`, size, SHOTS_DIR);
      await press(current, 'back', '.tile--focused');

      // A left click beside the menu closes it; nothing under it happens and the focus stays.
      await action(current, 'ok', 'long');
      await settle(current, '.appmenu');
      expect(await evaluate(current, clickScript('.tile:nth-child(3)'))).toMatchObject({ top: 'scrim' });
      await settle(current, '.tile--focused');
      expect(await textsOf(current, '.appmenu')).toEqual([]);
      expect(await textsOf(current, '.tile--focused .tile__name')).toEqual(['TEST-GAME-2']);
    }

    expect(sentOf(current)).toEqual([]);
    expect(current.errors).toEqual([]);
  });

  it.each(['pl', 'en'] as const)('shows the hint and the menu of a cover in %s at the three scales (E03-REQ-17, E03-REQ-23)', async (language: Language) => {
    mkdirSync(SHOTS_DIR, { recursive: true });
    const words = STRINGS[language] as Words;
    const current = await open(language, undefined, undefined, IMAGE_FILES);
    let rev = 1;
    let seq = 1;
    const games = Array.from({ length: 14 }, (_, index) => ({ gameId: index + 1, title: `TEST-GAME-${index + 1}`, cover: COVER, pinnedAppId: index === 13 ? 'game-0000000e' : null }));
    const pcTile = { ...app(HOST, 'game', 'notRunning', 'moonlight', 'TEST-PC-1'), computer: { state: 'on', game: null } };
    const moonlight = (at: number) => ({
      rev: at, moonlightAppId: 'moonlight', linkAppId: null, refreshing: false, program: null, openFailure: null,
      computers: [{ hostId: HOST, name: 'TEST-PC-1', state: 'on', listState: 'ready', games }],
    });

    for (const size of SCALES) {
      await resize(current, size);
      await host(current, 'snapshot', snapshot(++rev, { apps: [pcTile], focusRequest: { target: HOST, seq: ++seq } }));
      await settle(current, '.tile--focused .tile__computer');
      await host(current, 'moonlight', moonlight(++rev));
      await press(current, 'ok', '.cover--focused');
      // The screen opens on the game that had the focus: back to the first cover, where the hint stands.
      for (const key of ['up', 'up', 'left']) await press(current, key, '.cover--focused');
      const name = `${language}-cover-${size.scale}`;
      expect(await textsOf(current, '.session-hint'), name).toEqual([String(words['computer.hint.pin'])]);
      expect(await evaluate(current, CUT), name).toEqual([]);

      // The first cover, the last column of the first row, and the pinned game at the end of the last row, where the grid has moved.
      for (const [keys, items] of [[[], ['start', 'pin']], [['right', 'right', 'right', 'right', 'right'], ['start', 'pin']], [['down', 'down'], ['start', 'unpin']]] as const) {
        for (const key of keys) await press(current, key, '.cover--focused');
        await action(current, 'ok', 'long');
        await settle(current, '.appmenu--cover');
        expect(await textsOf(current, '.appmenu__item'), name).toEqual(menuTexts(words, [...items]));
        expect(await textsOf(current, '.appmenu__item--focus'), name).toEqual(menuTexts(words, ['start']));
        expect(await textsOf(current, '.cover--focused'), name).toEqual([]);
        // Below the first row the hint scrolls away with the grid, as the session bar does: only the menu is checked there.
        expect(await evaluate(current, CUT.replace(', .session-hint', '')), `${name} ${keys.length}`).toEqual([]);
        await shoot(current, `${name}-${keys.length}`, size, SHOTS_DIR);
        await press(current, 'back', '.cover--focused');
      }
    }

    expect(sentOf(current)).toEqual([]);
    expect(current.errors).toEqual([]);
  });
});
