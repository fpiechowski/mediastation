// L3 case of the Moonlight section of the settings in the BUILT Shell (ticket 3.8, AD-19, AD-29): the bundle of `web/shell/dist`
// (`npm run build:shell`) in a real headless Edge with the CSP of the Shell, with no host, no app, no window and no account. A fake
// `window.chrome.webview` gives the Shell the `moonlight` and `programs` messages. All names and titles are fakes.
//
// The case saves screenshots in `pl` and `en` at three scales (E03-REQ-23) to `artifacts/l3-moonlight-section/`: the section with a found, an unknown,
// an outdated and a missing program, the subpage of a new computer (also with a window that did not open), the list of the programs and the screen of
// a computer with an outdated program. It checks the texts, that no text is cut or off the screen, and the messages to the host.
import { mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';
import type { EdgeRun } from './harness';
import { OUTSIDE, SCALES, TILES, app, evaluate, host, open, press, sentOf, settle, snapshot, textsOf, tile, type Language } from './shell-steps';

const SHOTS_DIR = fileURLToPath(new URL('../../../artifacts/l3-moonlight-section/', import.meta.url));
const HOST = 'host-00000000-0000-4000-8000-000000000001';
const OTHER = 'host-00000000-0000-4000-8000-000000000002';

const computer = (hostId: string, name: string, state: string) => ({ hostId, name, state, listState: 'ready', games: [] });
const COMPUTERS = [computer(HOST, 'TEST-PC-1', 'on'), computer(OTHER, 'TEST-PC-2', 'off')];
const moonlight = (rev: number, state: string | null, extra: object = {}) => ({
  rev,
  moonlightAppId: 'moonlight',
  linkAppId: 'moonlight-link',
  refreshing: false,
  program: state === null ? null : { state, version: state === 'missing' ? null : state === 'outdated' ? '6.1.0' : '6.2.0' },
  openFailure: null,
  computers: state === 'missing' ? [] : COMPUTERS,
  ...extra,
});
const program = (programKey: string, name: string) => ({ programKey, name, icon: null, tileAppId: null });
const PROGRAMS = [program('k-moonlight', 'Moonlight'), program('k-portable', 'Moonlight Portable')];

const WORDS: Record<Language, { found: string[]; values: string[]; checking: string[]; update: string; missing: string[]; info: string; add: string; failed: string; picker: string; current: string; outdated: string; buttons: string[] }> = {
  pl: {
    found: ['Program Moonlight', 'TEST-PC-1', 'TEST-PC-2', 'Dodaj komputer', 'Odśwież listę'],
    values: ['6.2.0', 'Włączony', 'Wyłączony', '', ''],
    checking: ['Sprawdzam…', 'Włączony', 'Wyłączony', '', 'Sprawdzam…'],
    update: 'Moonlight wymaga aktualizacji',
    missing: ['Otwórz stronę Moonlight', 'Wskaż program Moonlight'],
    info: 'Nie ma tu Moonlight. Zainstaluj go, a MediaStation znajdzie go sama.',
    add: 'Dodaj komputer',
    failed: 'Nie udało się otworzyć Moonlight. Spróbuj jeszcze raz.',
    picker: 'Program Moonlight',
    current: 'Obecny program',
    outdated: 'Zaktualizuj Moonlight, żeby zobaczyć gry',
    buttons: ['Otwórz stronę Moonlight', 'Otwórz Moonlight'],
  },
  en: {
    found: ['Moonlight app', 'TEST-PC-1', 'TEST-PC-2', 'Add a computer', 'Refresh the list'],
    values: ['6.2.0', 'On', 'Off', '', ''],
    checking: ['Checking…', 'On', 'Off', '', 'Checking…'],
    update: 'Moonlight needs an update',
    missing: ['Open the Moonlight website', 'Locate Moonlight'],
    info: 'Moonlight is not installed here. Install it and MediaStation finds it by itself.',
    add: 'Add a computer',
    failed: 'Could not open Moonlight. Try again.',
    picker: 'Moonlight app',
    current: 'Current app',
    outdated: 'Update Moonlight to see the games',
    buttons: ['Open the Moonlight website', 'Open Moonlight'],
  },
};

const resize = (current: EdgeRun, size: (typeof SCALES)[number]) =>
  current.cdp.send('Emulation.setDeviceMetricsOverride', { width: size.width, height: size.height, deviceScaleFactor: size.scale, mobile: false });

/** Each text whose box it does not fit. */
const CUT = `[...document.querySelectorAll('.settings__title, .section, .setting-row__label, .setting-row__sub, .setting-row__value, .pane-note, .form-button, .settings-status, .page-status, .computer__name, .computer__heading, .computer__text, .computer__button')]
  .filter((element) => element.scrollWidth > element.clientWidth + 1 || element.scrollHeight > element.clientHeight + 1)
  .map((element) => element.className + ': ' + element.textContent)`;

async function shot(current: EdgeRun, name: string, size: (typeof SCALES)[number]): Promise<void> {
  expect(await evaluate(current, CUT), name).toEqual([]);
  expect(await evaluate(current, OUTSIDE), name).toEqual([]);
  const reply = await current.cdp.send('Page.captureScreenshot', { format: 'png' }, { timeoutMs: 15_000 });
  const data = Buffer.from(reply.data as string, 'base64');
  writeFileSync(join(SHOTS_DIR, `${name}.png`), data);
  // The header chunk of a PNG: the width and the height are at bytes 16 and 20.
  expect([data.readUInt32BE(16), data.readUInt32BE(20)], name).toEqual([size.width * size.scale, size.height * size.scale]);
}

describe('L3 Shell: the Moonlight section in the built Shell', () => {
  it.each(['pl', 'en'] as const)('shows the section, its subpage and its list in %s at the three scales (E03-REQ-09..11, E03-REQ-23)', async (language) => {
    mkdirSync(SHOTS_DIR, { recursive: true });
    const words = WORDS[language];
    const tiles = [...TILES, tile(HOST, 'game', 'computer', 'TEST-PC-1'), tile(OTHER, 'game', 'computer', 'TEST-PC-2')];
    const current = await open(language, tiles);
    let rev = 1;
    let seq = 1;
    let change = 0;
    let failure = 0;
    const send = (state: string | null, extra: object = {}) => host(current, 'moonlight', moonlight(++rev, state, extra));
    const pcTile = { ...app(HOST, 'game', 'notRunning', 'moonlight', 'TEST-PC-1'), computer: { state: 'on', game: null } };

    await press(current, 'up', '.tab--focused');
    await press(current, 'up', '.settings-button--focused');

    for (const size of SCALES) {
      await resize(current, size);
      const name = (screen: string) => `${language}-${screen}-${size.scale}`;

      await press(current, 'ok', '.section--focused');
      await press(current, 'down', '.section--focused');
      await send('found');
      await press(current, 'ok', '.setting-row--focused');
      expect(await textsOf(current, '.setting-row__label')).toEqual(words.found);
      expect(await textsOf(current, '.setting-row__value')).toEqual(words.values);
      await shot(current, name('found'), size);

      await send(null, { refreshing: true });
      await settle(current, '.setting-row--focused');
      expect(await textsOf(current, '.setting-row__value')).toEqual(words.checking);
      await shot(current, name('checking'), size);

      await send('outdated');
      await settle(current, '.setting-row:nth-child(6)');
      expect((await textsOf(current, '.setting-row__label'))[1]).toBe(words.update);
      await shot(current, name('outdated'), size);

      // "Add a computer": the three steps, the button, and the line of a window that did not open.
      await send('found');
      await settle(current, '.setting-row:nth-child(5):last-child');
      for (const row of [2, 3, 4]) await press(current, 'down', `.setting-row--focused:nth-child(${row})`);
      await press(current, 'ok', '.form-button--focused');
      expect(await textsOf(current, '.settings__title')).toEqual([words.add]);
      expect(await textsOf(current, '.pane-note')).toHaveLength(3);
      await shot(current, name('add'), size);
      await press(current, 'ok', '.form-button--focused');
      await send('found', { openFailure: { seq: ++failure, reason: 'failed' } });
      await settle(current, '.settings-status');
      expect(await textsOf(current, '.settings-status')).toEqual([words.failed]);
      await shot(current, name('add-failed'), size);
      // Home from the window of Moonlight keeps "Add a computer".
      await host(current, 'action', { kind: 'home', phase: 'press', source: 'keyboard', tsMono: 1, fromAppId: 'moonlight' });
      await settle(current, '.form-button--focused');
      expect(await textsOf(current, '.settings__title')).toEqual([words.add]);
      await press(current, 'back', '.setting-row--focused:nth-child(4)');

      // "Refresh the list", then the list of the programs from the program row.
      await press(current, 'down', '.setting-row--focused:nth-child(5)');
      await press(current, 'ok', '.setting-row--focused');
      for (const row of [4, 3, 2, 1]) await press(current, 'up', `.setting-row--focused:nth-child(${row})`);
      await press(current, 'ok', '.pane--wide .pane-note');
      await host(current, 'programs', { programs: PROGRAMS, moonlightProgramKey: 'k-moonlight' });
      await settle(current, '.setting-row--focused');
      expect(await textsOf(current, '.settings__title')).toEqual([words.picker]);
      expect(await textsOf(current, '.setting-row__sub')).toEqual([words.current]);
      // A program without an icon shows the symbol of a window (UX-40).
      expect(await textsOf(current, '.setting-row > .material-symbols:first-child')).toEqual(['web_asset', 'web_asset']);
      expect(await textsOf(current, '.page-status')).toEqual([]);
      await shot(current, name('programs'), size);
      await press(current, 'down', '.setting-row--focused:nth-child(2)');
      await press(current, 'ok', '.setting-row--focused:nth-child(2)');
      await host(current, 'settingResult', { changeId: `s${++change}`, ok: true, errorCode: null, args: null });
      await settle(current, '.settings-status');
      await shot(current, name('saved'), size);

      // Without Moonlight: the way to it. The focused row left, so OK waits 500 ms.
      await send('missing');
      await settle(current, '.pane-note');
      expect(await textsOf(current, '.pane-note')).toEqual([words.info]);
      expect(await textsOf(current, '.setting-row__label')).toEqual(words.missing);
      expect(await textsOf(current, '.setting-row--focused .setting-row__label')).toEqual(words.missing.slice(0, 1));
      await shot(current, name('missing'), size);
      await new Promise((done) => setTimeout(done, 600));
      await press(current, 'ok', '.setting-row--focused');
      await press(current, 'back', '.section--focused');
      await press(current, 'back', '.settings-button--focused');

      // The screen of a computer with an outdated program.
      await host(current, 'snapshot', snapshot(++rev, { apps: [pcTile], focusRequest: { target: HOST, seq: ++seq } }));
      await settle(current, '.tile--focused .tile__computer');
      await send('outdated');
      await press(current, 'ok', '.computer__button--focused');
      expect(await textsOf(current, '.computer__heading')).toEqual([words.outdated]);
      expect(await textsOf(current, '.computer__button')).toEqual(words.buttons);
      await shot(current, name('computer-outdated'), size);
      await press(current, 'back', '.tile--focused .tile__computer');
      await press(current, 'up', '.tab--focused');
      await press(current, 'up', '.settings-button--focused');
    }

    const sent = sentOf(current);
    expect(sent.slice(0, 5)).toEqual([
      { type: 'openMoonlight', payload: {} },
      { type: 'refreshHosts', payload: {} },
      { type: 'requestPrograms', payload: {} },
      { type: 'changeSetting', payload: { changeId: 's1', change: { kind: 'setMoonlightProgram', programKey: 'k-portable' } } },
      { type: 'openLink', payload: { link: 'moonlightDownload' } },
    ]);
    expect(sent).toHaveLength(5 * SCALES.length);
    expect(current.messages.filter((message) => message.type === 'viewChanged').map((message) => message.payload)).toContainEqual({ view: 'moonlightSection' });
    expect(current.errors).toEqual([]);
  });
});
