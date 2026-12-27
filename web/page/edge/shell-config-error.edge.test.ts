// L3 case of the config error screen in the BUILT Shell (ticket 4.4, AD-19, AD-24): the bundle of `web/shell/dist` (`npm run build:shell`) in a real headless
// Edge, with no host, no app, no window and no account. A fake `window.chrome.webview` gives the Shell the screen with `restore`, with `startOver` and with the
// sentence about the restart, each with five errors with long reasons and a long folder path.
//
// The case saves screenshots in `pl` and `en` at three scales to `artifacts/l3-config-error/`. It checks the texts, that all of the screen lies in the
// title-safe box, and that OK and a click send `configRecovery`.
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { afterEach, describe, expect, it } from 'vitest';
import { BINDING_NAME, SHELL_DIR, launchEdge, type EdgeRun } from './harness';
import { click, evaluate, host, settle, textsOf } from './shell-steps';

const SHOTS_DIR = fileURLToPath(new URL('../../../artifacts/l3-config-error/', import.meta.url));

/** The window in CSS pixels and its scale: the two last ones are a 4K screen at 150% and at 300% (as in shell-settings.edge.test.ts). */
const SCALES = [
  { width: 1920, height: 1080, scale: 1 },
  { width: 2560, height: 1440, scale: 1.5 },
  { width: 1280, height: 720, scale: 3 },
] as const;

let run: EdgeRun | null = null;
const roots: string[] = [];

afterEach(async () => {
  const current = run;
  run = null;
  try {
    if (current !== null) await current.close();
  } finally {
    for (const root of roots.splice(0)) rmSync(root, { recursive: true, force: true });
  }
});

type Language = 'pl' | 'en';

const FOLDER = 'C:\\Users\\TestUserWithAVeryLongAccountNameForTheFolder\\AppData\\Local\\MediaStation\\a-long-data-root-on-a-second-drive\\with-one-more-folder-of-the-user\\config';
const REASON = 'The JSON cannot be read: an unexpected character at line 12, position 40, after the value of the property that the reader was reading, and the rest of the file was not checked because of this first error';

const ERRORS = [1, 2, 3, 4, 5].map((number) => ({ file: 'apps.json', path: `$.apps[${number}].iconFileWithAVeryLongName`, reason: `${REASON} (${number})` }));

const snapshot = (rev: number, language: Language, firstAction: 'restore' | 'startOver', restarting = false) => ({
  rev,
  screen: 'configError',
  configErrors: ERRORS,
  apps: [],
  focusRequest: null,
  shellOsk: false,
  update: { available: false, version: null, phase: 'idle' },
  userName: '',
  computersUnreadable: false,
  configRecovery: { language, folder: FOLDER, firstAction, restarting },
});

const TEXTS: Record<Language, { title: string; buttons: Record<'restore' | 'startOver', string[]>; restarting: string; more: string }> = {
  pl: {
    title: 'Coś nie gra w konfiguracji',
    buttons: { restore: ['Przywróć poprzednie ustawienia', 'Spróbuj jeszcze raz'], startOver: ['Zacznij od nowa', 'Spróbuj jeszcze raz'] },
    restarting: 'Uruchamiam się od nowa. Przez chwilę zobaczysz pulpit. Nic nie naciskaj.',
    more: '…i jeszcze 1 błąd',
  },
  en: {
    title: 'Something is off in the configuration',
    buttons: { restore: ['Restore the previous settings', 'Try again'], startOver: ['Start over', 'Try again'] },
    restarting: 'I am restarting. You will see the desktop for a moment. Do not press anything.',
    // The line of the hidden errors stays Polish: it is out of the scope of the ticket.
    more: '…i jeszcze 1 błąd',
  },
};

function bridgeScript(language: Language): string {
  return `(() => {
  const listeners = [];
  window.__host = (type, payload) => listeners.forEach((listener) => listener({ data: { v: 1, type, payload } }));
  window.chrome = { webview: {
    addEventListener: (_type, listener) => listeners.push(listener),
    removeEventListener: () => {},
    postMessage: (message) => {
      window.${BINDING_NAME}(JSON.stringify(message));
      if (message.type !== 'ready') return;
      setTimeout(() => window.__host('snapshot', ${JSON.stringify(snapshot(1, language, 'restore'))}), 0);
    },
  } };
})();`;
}

/** Each element of the screen whose box is not whole in the title-safe box of the content, or whose text is wider than its box. */
const OUTSIDE = `(() => {
  const box = document.querySelector('.config-error__content').getBoundingClientRect();
  return [...document.querySelectorAll('.config-error__content > *, .form-button')]
    .filter((element) => {
      const r = element.getBoundingClientRect();
      return r.left < box.left - 0.5 || r.right > box.right + 0.5 || r.top < box.top - 0.5 || r.bottom > box.bottom + 0.5
        || element.scrollWidth > element.clientWidth + 1;
    })
    .map((element) => element.className + ' ' + element.tagName + ': ' + JSON.stringify(element.getBoundingClientRect()) + ' in ' + JSON.stringify(box));
})()`;

const REASON_LINES = `[...document.querySelectorAll('.config-error__reason')].map((element) => Math.round(element.clientHeight / parseFloat(getComputedStyle(element).lineHeight)))`;

const sent = (current: EdgeRun) => current.messages.filter((message) => message.type === 'configRecovery').map((message) => message.payload);

async function shoot(current: EdgeRun, name: string, size: (typeof SCALES)[number]): Promise<void> {
  expect(await evaluate(current, OUTSIDE), name).toEqual([]);
  const reply = await current.cdp.send('Page.captureScreenshot', { format: 'png' }, { timeoutMs: 15_000 });
  const png = Buffer.from(reply.data as string, 'base64');
  writeFileSync(join(SHOTS_DIR, `${name}.png`), png);
  // The header chunk of a PNG: the width and the height are at bytes 16 and 20.
  expect([png.readUInt32BE(16), png.readUInt32BE(20)], name).toEqual([size.width * size.scale, size.height * size.scale]);
}

describe('L3 Shell: the config error screen in the built Shell', () => {
  it.each(['pl', 'en'] as const)('shows the buttons and the sentence about the restart in %s at the three scales (E04-REQ-13, E04-REQ-20)', async (language) => {
    mkdirSync(SHOTS_DIR, { recursive: true });
    const root = mkdtempSync(join(tmpdir(), 'ms-l3-config-error-'));
    roots.push(root);
    const current = await launchEdge({ tempRoot: root });
    run = current;
    await current.openShell({ dir: SHELL_DIR, bridge: bridgeScript(language) });
    await current.waitMessage((message) => message.type === 'ready');
    await settle(current, '.form-button--focused');

    const texts = TEXTS[language];
    const pages = [
      { name: 'restore', snapshot: snapshot(2, language, 'restore'), ready: '[data-action="restore"].form-button--focused', buttons: texts.buttons.restore },
      { name: 'startOver', snapshot: snapshot(3, language, 'startOver'), ready: '[data-action="startOver"].form-button--focused', buttons: texts.buttons.startOver },
      { name: 'restarting', snapshot: snapshot(4, language, 'restore', true), ready: '.config-error__restarting', buttons: [] },
    ] as const;

    for (const page of pages) {
      await host(current, 'snapshot', page.snapshot);
      for (const size of SCALES) {
        await current.cdp.send('Emulation.setDeviceMetricsOverride', { width: size.width, height: size.height, deviceScaleFactor: size.scale, mobile: false });
        await settle(current, page.ready);
        expect(await textsOf(current, '.config-error h1'), page.name).toEqual([texts.title]);
        expect((await textsOf(current, '.config-error__hint'))[0], page.name).toContain(FOLDER);
        expect(await textsOf(current, '.config-error__reason'), page.name).toHaveLength(4);
        // Each reason takes the two lines that the list allows: the worst case for the room of the buttons.
        expect(await evaluate(current, REASON_LINES), page.name).toEqual([2, 2, 2, 2]);
        expect(await textsOf(current, '.config-error__more'), page.name).toEqual([texts.more]);
        expect(await textsOf(current, '.form-button'), page.name).toEqual(page.buttons);
        expect(await textsOf(current, '.config-error__restarting'), page.name).toEqual(page.name === 'restarting' ? [texts.restarting] : []);
        await shoot(current, `${language}-${page.name}-${size.scale}`, size);
      }
    }

    // Nothing was sent so far; a press of OK sends the focused action, and a click sends the clicked one.
    expect(sent(current)).toEqual([]);
    await host(current, 'snapshot', snapshot(5, language, 'restore'));
    await settle(current, '[data-action="restore"].form-button--focused');
    await host(current, 'action', { kind: 'right', phase: 'press', source: 'remote', tsMono: 1 });
    await settle(current, '[data-action="retry"].form-button--focused');
    await host(current, 'action', { kind: 'ok', phase: 'press', source: 'remote', tsMono: 2 });
    await current.waitMessage((message) => message.type === 'configRecovery');
    await click(current, '[data-action="restore"]', '[data-action="restore"].form-button--focused');
    await evaluate(current, 'new Promise((done) => setTimeout(done, 100))');
    expect(sent(current)).toEqual([{ action: 'retry' }, { action: 'restore' }]);
  });
});
