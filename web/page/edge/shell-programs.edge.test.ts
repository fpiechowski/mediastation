// L3 cases of the program list of the BUILT Shell (ticket 2.6 and 2.10, AD-19, AD-26, AD-31): the bundle of `web/shell/dist` (`npm run build:shell`) in a
// real headless Edge, with no host, no app, no window and no account. The test gives the Shell the list of the programs and the settings, and it
// serves the icons under the images host: no program of this computer is read and none is started.
//
// The screenshots go to `artifacts/l3-settings/` (the list while Core reads, the list at its start and at its end, the list from a tile page, the
// page of the new tile, and that page with the warning of a program that runs as administrator) and to `artifacts/l3-tiles/` (the tile of a program with its icon and without it), at the three scales.
import { mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { crc32, deflateSync } from 'node:zlib';
import { describe, expect, it } from 'vitest';
import type { EdgeRun } from './harness';
import { SCALES, SHOTS_DIR, app, click, clickScript, evaluate, host, open, press, sentOf, settings, settle, shoot, snapshot, textsOf, tile, type Language } from './shell-steps';

const TILE_SHOTS_DIR = fileURLToPath(new URL('../../../artifacts/l3-tiles/', import.meta.url));
const IMAGES = 'https://images.mediastation.example';

/** A PNG of one size: a disc of one colour on a clear ground. */
function png(size: number, [red, green, blue]: readonly [number, number, number]): Buffer {
  const rows = Buffer.alloc(size * (size * 4 + 1));
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const at = y * (size * 4 + 1) + 1 + x * 4;
      if (Math.hypot(x - size / 2 + 0.5, y - size / 2 + 0.5) <= size / 2) rows.set([red, green, blue, 255], at);
    }
  }
  const chunk = (type: string, data: Buffer): Buffer => {
    const body = Buffer.concat([Buffer.from(type, 'ascii'), data]);
    const frame = Buffer.alloc(body.length + 8);
    frame.writeUInt32BE(data.length, 0);
    body.copy(frame, 4);
    frame.writeUInt32BE(crc32(body), body.length + 4);
    return frame;
  };
  const header = Buffer.alloc(13);
  header.writeUInt32BE(size, 0);
  header.writeUInt32BE(size, 4);
  header.set([8, 6, 0, 0, 0], 8);
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', header), chunk('IDAT', deflateSync(rows)), chunk('IEND', Buffer.alloc(0))]);
}

const IMAGE_FILES = { [`${IMAGES}/amp.png`]: png(256, [255, 158, 11]), [`${IMAGES}/kino.png`]: png(256, [56, 189, 248]) };
const icon = (file: string) => ({ host: 'images', file });

const ownProgram = (appId: string, title: string, hidden = false) => ({ ...tile(appId, 'video', 'program', title, hidden), own: true, programName: title });
const RADIO = ownProgram('program-0a1b2c3d', 'Radio');
const PLAYER = ownProgram('program-11111111', 'Player', true);
const TILES = [tile('netflix', 'video', 'service', 'Netflix'), RADIO, PLAYER];

const program = (programKey: string, name: string, file: string | null = null, tileAppId: string | null = null) => ({
  programKey,
  name,
  icon: file === null ? null : icon(file),
  tileAppId,
});

// In the order of the list: one icon that loads, one file that is not there, the two tiles, and enough rows to make the list move.
const PROGRAMS = [
  program('k-7zip', '7-Zip File Manager'),
  program('k-amp', 'Amp', 'amp.png'),
  program('k-broken', 'Broken icon', 'gone.png'),
  program('k-kino', 'Kino', 'kino.png'),
  program('k-player', 'Player', null, PLAYER.appId),
  program('k-radio', 'Radio', 'amp.png', RADIO.appId),
  ...Array.from({ length: 12 }, (_, index) => program(`k-tool-${index}`, `Tool ${String(index + 1).padStart(2, '0')}`)),
];

type Words = { title: string; loading: string; missing: string; captions: string[]; thisTile: string; row: string; saved: string; adminList: string; adminTile: string };

const WORDS: Record<Language, Words> = {
  pl: {
    title: 'Program Windows',
    loading: 'Szukam programów…',
    missing: 'Nie widzisz programu? Dodaj go do menu Start w Windows.',
    captions: ['Ma już ukryty kafelek', 'Jest już na ekranie głównym'],
    thisTile: 'Program tego kafelka',
    row: 'Program',
    saved: 'Zapisano',
    adminList: 'Nie dodawaj programu, który działa jako administrator. Home nad nim nie działa.',
    adminTile: 'Ten program działa jako administrator, więc Home nad nim nie działa. Żeby wrócić, zamknij program.',
  },
  en: {
    title: 'Windows app',
    loading: 'Looking for apps…',
    missing: 'Do not see your app? Add it to the Start menu in Windows.',
    captions: ['Already has a hidden tile', 'Already on the home screen'],
    thisTile: 'The app of this tile',
    row: 'App',
    saved: 'Saved',
    adminList: 'Do not add an app that runs as administrator. Home does not work over it.',
    adminTile: 'This app runs as administrator, so Home does not work over it. To go back, close the app.',
  },
};

const resize = (current: EdgeRun, size: (typeof SCALES)[number]) =>
  current.cdp.send('Emulation.setDeviceMetricsOverride', { width: size.width, height: size.height, deviceScaleFactor: size.scale, mobile: false });

const focusedLabel = async (current: EdgeRun) => (await textsOf(current, '.setting-row--focused .setting-row__label'))[0];

/** Each title, label and caption whose text does not fit its box. */
const CUT = `[...document.querySelectorAll('.settings__title, .setting-row__label, .setting-row__sub, .pane-note, .page-status')]
  .filter((element) => element.scrollWidth > element.clientWidth + 1)
  .map((element) => element.textContent)`;

/** Each part of the settings screen that the sentence over the program list covers, also in part. */
const OVER_SENTENCE = `(() => {
  const sentence = document.querySelector('.page-status').getBoundingClientRect();
  return [...document.querySelectorAll('.settings__title, .clock, .pane, .settings-status')]
    .filter((element) => { const r = element.getBoundingClientRect(); return r.left < sentence.right && r.right > sentence.left && r.top < sentence.bottom && r.bottom > sentence.top; })
    .map((element) => element.className);
})()`;

/** The place of the sentence over the program list. */
const sentencePlace = (current: EdgeRun) =>
  evaluate<number[]>(current, `(() => { const r = document.querySelector('.page-status').getBoundingClientRect(); return [r.left, r.top, r.width, r.height]; })()`);

describe('L3 Shell: the program list in the built Shell', () => {
  it.each(['pl', 'en'] as const)('adds a program with the keys of the remote alone, from the tile section to the page of the new tile, in %s (OKR-1-A)', async (language) => {
    mkdirSync(SHOTS_DIR, { recursive: true });
    const words = WORDS[language];
    const current = await open(language, TILES, undefined, IMAGE_FILES);
    let rev = 1;
    let changes = 0;
    let requests = 0;
    const asked = async () => {
      const count = ++requests;
      await current.waitMessage(() => sentOf(current).filter((message) => message.type === 'requestPrograms').length >= count);
    };
    const lastChange = async () => {
      const changeId = `s${++changes}`;
      const message = await current.waitMessage((candidate) => candidate.type === 'changeSetting' && (candidate.payload as { changeId: string }).changeId === changeId);
      return { changeId, change: (message.payload as { change: unknown }).change };
    };

    await press(current, 'up', '.tab--focused');
    await press(current, 'up', '.settings-button--focused');

    for (const size of SCALES) {
      await resize(current, size);
      const name = (page: string) => `${language}-${page}-${size.scale}`;
      await host(current, 'settings', settings(++rev, language, TILES));
      await settle(current, '.settings-button--focused');
      await press(current, 'ok', '.section--focused');
      await press(current, 'ok', '.setting-row--focused');
      await press(current, 'ok', '.pane--wide .setting-row--focused');
      expect(await focusedLabel(current)).toBe(words.title);
      expect(await evaluate(current, CUT), name('add-kind')).toEqual([]);
      await press(current, 'ok', '.pane-note');
      await asked();
      expect(await textsOf(current, '.settings__title')).toEqual([words.title]);
      expect(await textsOf(current, '.pane-note')).toEqual([words.loading]);
      expect(await textsOf(current, '.page-status')).toEqual([words.adminList]);
      expect(await evaluate(current, OVER_SENTENCE), name('programs-loading')).toEqual([]);
      const place = await sentencePlace(current);
      expect(await evaluate(current, CUT), name('programs-loading')).toEqual([]);
      await shoot(current, name('programs-loading'), size);

      await host(current, 'programs', { programs: PROGRAMS });
      await settle(current, '.setting-row--focused .setting-row__chevron');
      expect(await focusedLabel(current)).toBe('7-Zip File Manager');
      expect(await textsOf(current, '.setting-row__sub')).toEqual(words.captions);
      // The icons that are there load; the file that is not there gives the symbol.
      await settle(current, '.setting-row:nth-child(2) .setting-row__image');
      await settle(current, '.setting-row:nth-child(3) .material-symbols');
      expect(await evaluate(current, `document.querySelector('.setting-row:nth-child(2) .setting-row__image').naturalWidth`)).toBe(256);
      expect(await textsOf(current, '.page-status')).toEqual([words.adminList]);
      expect(await sentencePlace(current), name('programs')).toEqual(place);
      expect(await evaluate(current, OVER_SENTENCE), name('programs')).toEqual([]);
      expect(await evaluate(current, CUT), name('programs')).toEqual([]);
      await shoot(current, name('programs'), size);

      // A letter at a time, then the rows to the end.
      await press(current, 'right', '.setting-row--focused');
      expect(await focusedLabel(current)).toBe('Amp');
      for (let step = 0; step < PROGRAMS.length; step++) await press(current, 'down', '.setting-row--focused');
      expect(await focusedLabel(current)).toBe(words.missing);
      // The list moved; the sentence did not.
      expect(await sentencePlace(current), name('programs-end')).toEqual(place);
      expect(await evaluate(current, OVER_SENTENCE), name('programs-end')).toEqual([]);
      expect(await evaluate(current, CUT), name('programs-end')).toEqual([]);
      await shoot(current, name('programs-end'), size);

      for (let step = 0; step < PROGRAMS.length; step++) await press(current, 'up', '.setting-row--focused');
      await press(current, 'down', '.setting-row--focused:nth-child(2)');
      expect(await focusedLabel(current)).toBe('Amp');
      await press(current, 'ok', '.setting-row--focused');
      const added = await lastChange();
      expect(added.change).toEqual({ kind: 'addProgram', programKey: 'k-amp' });

      // As the host: the settings with the new tile, then the result.
      const amp = ownProgram('program-22222222', 'Amp');
      await host(current, 'settings', settings(++rev, language, [...TILES, amp]));
      await host(current, 'settingResult', { changeId: added.changeId, ok: true, errorCode: null, args: { appId: amp.appId } });
      await settle(current, '.settings-status');
      expect(await textsOf(current, '.settings__title')).toEqual(['Amp']);
      expect(await textsOf(current, '.settings-status')).toEqual([words.saved]);
      expect(await textsOf(current, '.pane--wide .setting-row__label')).toContain(words.row);
      expect(await evaluate(current, CUT), name('program-tile')).toEqual([]);
      await shoot(current, name('program-tile'), size);

      // The host saw the program run as administrator: its page warns, whole inside the pane (E02-REQ-20, E02-REQ-22).
      expect(await textsOf(current, '.page-status')).toEqual([]);
      await host(current, 'settings', settings(++rev, language, [...TILES, { ...amp, elevated: true }]));
      await settle(current, '.pane-note--long');
      expect(await textsOf(current, '.pane-note--long')).toEqual([words.adminTile]);
      expect(
        await evaluate(current, `document.querySelector('.pane-note--long').getBoundingClientRect().bottom <= document.querySelector('.pane').getBoundingClientRect().bottom + 0.5`),
        name('program-elevated'),
      ).toBe(true);
      expect(await evaluate(current, CUT), name('program-elevated')).toEqual([]);
      await shoot(current, name('program-elevated'), size);
      await host(current, 'settings', settings(++rev, language, [...TILES, amp]));
      await settle(current, '.setting-row--focused');
      expect(await textsOf(current, '.pane-note')).toEqual([]);

      // The row of the program on the page: the same list, with the program of the tile focused and the other tiles inactive.
      for (let step = 0; step < 4; step++) await press(current, 'down', '.setting-row--focused');
      expect(await focusedLabel(current)).toBe(words.row);
      await press(current, 'ok', '.pane-note');
      await asked();
      await host(current, 'programs', { programs: PROGRAMS.map((item) => (item.programKey === 'k-amp' ? { ...item, tileAppId: amp.appId } : item)) });
      await settle(current, '.setting-row--focused');
      expect(await focusedLabel(current)).toBe('Amp');
      expect(await textsOf(current, '.setting-row--focused .setting-row__sub')).toEqual([words.thisTile]);
      expect(await textsOf(current, '.setting-row--disabled .setting-row__label')).toEqual(['Player', 'Radio']);
      expect(await textsOf(current, '.page-status')).toEqual([words.adminList]);
      expect(await sentencePlace(current), name('program-choice')).toEqual(place);
      expect(await evaluate(current, CUT), name('program-choice')).toEqual([]);
      await shoot(current, name('program-choice'), size);

      // Home leaves the settings from any of them.
      await press(current, 'home', '.settings-button--focused');
    }

    expect(sentOf(current).filter((message) => message.type === 'changeSetting')).toHaveLength(SCALES.length);
    expect(current.errors).toEqual([]);
  });

  it.each(['pl', 'en'] as const)('keeps the sentence over the list clear of the line of a failed save, in %s (UX-22)', async (language) => {
    const words = WORDS[language];
    const current = await open(language, TILES, undefined, IMAGE_FILES);
    await press(current, 'up', '.tab--focused');
    await press(current, 'up', '.settings-button--focused');
    await host(current, 'settings', settings(2, language, TILES));
    await press(current, 'ok', '.section--focused');
    await press(current, 'ok', '.setting-row--focused');
    await press(current, 'ok', '.pane--wide .setting-row--focused');
    await press(current, 'ok', '.pane-note');
    await host(current, 'programs', { programs: PROGRAMS });
    await settle(current, '.setting-row--focused .setting-row__chevron');
    await press(current, 'ok', '.setting-row--focused');
    const sent = await current.waitMessage((message) => message.type === 'changeSetting');
    await host(current, 'settingResult', { changeId: (sent.payload as { changeId: string }).changeId, ok: false, errorCode: 'preferencesWriteFailed', args: null });
    await settle(current, '.settings-status');

    for (const size of SCALES) {
      await resize(current, size);
      await settle(current, '.settings-status');
      expect(await textsOf(current, '.page-status')).toEqual([words.adminList]);
      expect(await evaluate(current, OVER_SENTENCE), `${language}-${size.scale}`).toEqual([]);
    }
    expect(current.errors).toEqual([]);
  });

  // A tile that hides closes its program first. The answer can come when the list is open, and it names the program with up to 40 characters.
  it.each(['pl', 'en'] as const)('keeps the sentence over the list clear of the line of a failed close with a long name, in %s (UX-22)', async (language) => {
    const words = WORDS[language];
    const current = await open(language, TILES, undefined, IMAGE_FILES);
    await press(current, 'up', '.tab--focused');
    await press(current, 'up', '.settings-button--focused');
    await host(current, 'settings', settings(2, language, TILES));
    await press(current, 'ok', '.section--focused');
    for (const kind of ['ok', 'down', 'down', 'ok']) await press(current, kind, '.setting-row--focused');
    expect(await textsOf(current, '.settings__title')).toEqual(['Radio']);
    await press(current, 'ok', '.setting-row--focused');
    const sent = await current.waitMessage((message) => message.type === 'changeSetting');
    for (let step = 0; step < 4; step++) await press(current, 'down', '.setting-row--focused');
    expect(await focusedLabel(current)).toBe(words.row);
    await press(current, 'ok', '.pane-note');
    await host(current, 'programs', { programs: PROGRAMS });
    const name = 'Bardzo długa nazwa programu do telewizji';
    await host(current, 'settingResult', { changeId: (sent.payload as { changeId: string }).changeId, ok: false, errorCode: 'appCloseFailed', args: { name } });
    await settle(current, '.settings-status');
    expect((await textsOf(current, '.settings-status'))[0]).toContain(name);

    for (const size of SCALES) {
      await resize(current, size);
      await settle(current, '.settings-status');
      expect(await textsOf(current, '.page-status')).toEqual([words.adminList]);
      expect(await evaluate(current, OVER_SENTENCE), `${language}-${size.scale}`).toEqual([]);
      await shoot(current, `${language}-programs-close-failed-${size.scale}`, size);
    }
    expect(current.errors).toEqual([]);
  });

  it('takes a program with a click of the mouse on its row', async () => {
    const current = await open('pl', TILES, undefined, IMAGE_FILES);
    await press(current, 'up', '.tab--focused');
    await press(current, 'up', '.settings-button--focused');
    await host(current, 'settings', settings(2, 'pl', TILES));
    await press(current, 'ok', '.section--focused');
    await press(current, 'ok', '.setting-row--focused');
    await press(current, 'ok', '.pane--wide .setting-row--focused');

    await click(current, '.pane--wide .setting-row:nth-child(1)', '.pane-note');
    await host(current, 'programs', { programs: PROGRAMS });
    await settle(current, '.setting-row--focused .setting-row__chevron');
    expect(await evaluate(current, clickScript('.pane__list .setting-row:nth-child(2)'))).toMatchObject({ onElement: true });

    const sent = await current.waitMessage((message) => message.type === 'changeSetting');
    const { changeId, change } = sent.payload as { changeId: string; change: unknown };
    expect(change).toEqual({ kind: 'addProgram', programKey: 'k-amp' });

    // On the page of the new tile, the row of the program opens the list again.
    const amp = ownProgram('program-22222222', 'Amp');
    await host(current, 'settings', settings(3, 'pl', [...TILES, amp]));
    await host(current, 'settingResult', { changeId, ok: true, errorCode: null, args: { appId: amp.appId } });
    await settle(current, '.settings-status');
    expect((await textsOf(current, '.pane--wide .setting-row__label'))[4]).toBe('Program');
    await click(current, '.pane--wide .setting-row:nth-child(5)', '.pane-note');
    await current.waitMessage(() => sentOf(current).filter((message) => message.type === 'requestPrograms').length === 2);
    expect(current.errors).toEqual([]);
  });

  it('draws the tile of a program with its icon of at most 128 px, and with its name without the file (E02-REQ-22)', async () => {
    mkdirSync(TILE_SHOTS_DIR, { recursive: true });
    const current = await open('pl', TILES, undefined, IMAGE_FILES);
    const shot = async (name: string) => {
      const reply = await current.cdp.send('Page.captureScreenshot', { format: 'png' }, { timeoutMs: 15_000 });
      writeFileSync(join(TILE_SHOTS_DIR, `${name}.png`), Buffer.from(reply.data as string, 'base64'));
    };
    const programTile = (file: string) => [{ ...app('program-22222222', 'video', 'notRunning', 'native', 'Amp'), icon: icon(file) }];
    let rev = 1;

    for (const size of SCALES) {
      await resize(current, size);
      await host(current, 'snapshot', snapshot(++rev, { apps: programTile('amp.png') }));
      await settle(current, '.tile--focused .tile__icon--program');
      const image = await evaluate<{ natural: number; width: number; height: number }>(
        current,
        `(async () => { const image = document.querySelector('.tile__icon--program'); await image.decode(); return { natural: image.naturalWidth, width: image.offsetWidth, height: image.offsetHeight }; })()`,
      );
      expect(image).toEqual({ natural: 256, width: 128, height: 128 });
      await shot(`program-icon-${size.scale}`);

      await host(current, 'snapshot', snapshot(++rev, { apps: programTile(`gone-${size.scale}.png`) }));
      await settle(current, '.tile--focused .tile__mark');
      expect(await textsOf(current, '.tile__mark')).toEqual(['Amp']);
      expect(await textsOf(current, '.tile__icon')).toEqual([]);
      await shot(`program-no-icon-${size.scale}`);
    }

    // The images host is the only address outside the Shell that the page asked for, and only the two files that are there got an answer.
    const images = current.requests.filter((request) => request.url.startsWith(IMAGES));
    expect(images.filter((request) => request.decision === 'fulfill').every((request) => request.url in IMAGE_FILES)).toBe(true);
    expect(images.some((request) => request.decision === 'fail')).toBe(true);
    expect(current.errors).toEqual([]);
  });
});
