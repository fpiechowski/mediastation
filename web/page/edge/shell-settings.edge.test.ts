// L3 cases of the settings screens of the BUILT Shell (tickets 1.5, 1.6, 1.7, 1.8, 2.1, 2.2, 2.4 and 2.9, AD-19, AD-26, AD-27): the bundle of `web/shell/dist` (`npm run build:shell`)
// in a real headless Edge, with no host, no app, no window and no account. A fake `window.chrome.webview` gives the Shell the `snapshot`
// and the `settings` (as in shell-long-title.edge.test.ts) and lets the test send more messages of the host.
//
// The first case saves a screenshot of each settings page, also with an open text field and with its error, in `pl` and `en` at three scales to `artifacts/l3-settings/` (E01-REQ-17): a TV
// of 1080p at 100%, and a TV of 4K at 150% and 300% of Windows. The clicks of the second case are DOM events on the element that
// `elementFromPoint` gives (E01-REQ-14): the client of this mode refuses `Input.dispatchMouseEvent` (AD-19), so what Windows does with a
// real mouse is not checked here.
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { afterEach, describe, expect, it } from 'vitest';
import { BINDING_NAME, SHELL_DIR, launchEdge, type EdgeRun } from './harness';

const SHOTS_DIR = fileURLToPath(new URL('../../../artifacts/l3-settings/', import.meta.url));
/** The upper limit, in the page, for the fonts and the animations. */
const SETTLE_LIMIT_MS = 15_000;

/** The window in CSS pixels and its scale: the two last ones are a 4K screen at 150% and at 300%. */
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

// --- the state of the Shell -----------------------------------------------------------------------------------------------------------------

type Language = 'pl' | 'en';

const app = (appId: string, category: string, state: string, type: string, title: string) => ({
  appId,
  category,
  state,
  title,
  icon: null,
  type,
  contentTitle: null,
  unavailableReason: null,
});

const APPS = [
  app('netflix', 'video', 'background', 'web', 'Netflix'),
  app('plex', 'video', 'notRunning', 'native', 'Plex'),
  app('moonlight', 'game', 'failed', 'moonlight', 'Moonlight'),
];

const snapshot = (rev: number, extra: object = {}) => ({
  rev,
  screen: 'placeholder',
  configErrors: [],
  focusRequest: { target: 'default', seq: 1 },
  shellOsk: false,
  update: { available: true, version: '1.4.0', phase: 'idle' },
  userName: 'Ola',
  apps: APPS,
  ...extra,
});

const tile = (appId: string, category: string, kind: string, title: string, hidden = false) => ({ appId, category, kind, title, hidden, url: null, own: false });

const TILES = [
  tile('netflix', 'video', 'service', 'Netflix'),
  tile('plex', 'video', 'program', 'Plex'),
  tile('radio', 'audio', 'program', 'Radio', true),
  tile('moonlight', 'game', 'moonlightApp', 'Moonlight'),
  tile('pc', 'game', 'moonlightGame', 'SALON-PC'),
];

const settings = (rev: number, language: Language, tiles: object[] = TILES, userName = 'Ola', extra: object = {}) => ({
  rev,
  language,
  languageChoice: language,
  windowsLanguage: 'pl',
  clock: 'h24',
  autostart: { enabled: true, problem: null },
  tiles,
  userName,
  ...extra,
});

/** The fake `window.chrome.webview`: `ready` gets the snapshot and the settings; `window.__host` sends one more message of the host. */
function bridgeScript(language: Language, tiles?: object[], extra?: object): string {
  return `(() => {
  const listeners = [];
  window.__host = (type, payload) => listeners.forEach((listener) => listener({ data: { v: 1, type, payload } }));
  window.chrome = { webview: {
    addEventListener: (_type, listener) => listeners.push(listener),
    removeEventListener: () => {},
    postMessage: (message) => {
      window.${BINDING_NAME}(JSON.stringify(message));
      if (message.type !== 'ready') return;
      setTimeout(() => {
        window.__host('snapshot', ${JSON.stringify(snapshot(1))});
        window.__host('settings', ${JSON.stringify(settings(1, language, tiles, 'Ola', extra))});
      }, 0);
    },
  } };
})();`;
}

// --- the page -------------------------------------------------------------------------------------------------------------------------------

async function evaluate<T = any>(current: EdgeRun, expression: string): Promise<T> {
  const reply = await current.cdp.send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true }, { timeoutMs: SETTLE_LIMIT_MS + 10_000 });
  if (reply.exceptionDetails) throw new Error(`Runtime.evaluate threw in the page: ${reply.exceptionDetails.exception?.description?.slice(0, 300) ?? reply.exceptionDetails.text}`);
  return reply.result.value as T;
}

/** Waits until the selector gives an element, the fonts are `loaded` and no animation runs (the transitions of the focus and of the list). */
async function settle(current: EdgeRun, selector: string): Promise<void> {
  const state = await evaluate(
    current,
    `(async () => {
  const deadline = Date.now() + ${SETTLE_LIMIT_MS};
  const frame = () => new Promise((done) => requestAnimationFrame(() => done()));
  const read = () => ({ found: !!document.querySelector(${JSON.stringify(selector)}), fonts: document.fonts.status, animations: document.getAnimations().filter((a) => a.playState !== 'finished').length });
  while (Date.now() < deadline) {
    await frame();
    await frame();
    if (!read().found) continue;
    await document.fonts.ready;
    await Promise.all(document.getAnimations().map((a) => a.finished.catch(() => undefined)));
    await frame();
    const now = read();
    if (now.found && now.fonts === 'loaded' && now.animations === 0) return { ok: true, now };
  }
  return { ok: false, now: read() };
})()`,
  );
  if (!state.ok) throw new Error(`the page did not settle on ${selector}: ${JSON.stringify(state.now)}`);
}

async function open(language: Language, tiles?: object[], extra?: object): Promise<EdgeRun> {
  const root = mkdtempSync(join(tmpdir(), 'ms-l3-settings-'));
  roots.push(root);
  const current = await launchEdge({ tempRoot: root });
  run = current;
  await current.openShell({ dir: SHELL_DIR, bridge: bridgeScript(language, tiles, extra) });
  await current.waitMessage((message) => message.type === 'ready');
  await settle(current, '.tile--focused');
  return current;
}

/** One Action of the remote, then the state that must follow. */
async function press(current: EdgeRun, kind: string, expected: string): Promise<void> {
  await evaluate(current, `window.__host('action', { kind: ${JSON.stringify(kind)}, phase: 'press', source: 'keyboard', tsMono: 1 })`);
  await settle(current, expected);
}

/** A left click at the centre of the element: a DOM event on the element that is on top at that point. */
function clickScript(selector: string, event = 'click'): string {
  return `(() => {
  const found = document.querySelector(${JSON.stringify(selector)});
  if (!found) return null;
  const box = found.getBoundingClientRect();
  const top = document.elementFromPoint(box.left + box.width / 2, box.top + box.height / 2);
  top.dispatchEvent(new MouseEvent(${JSON.stringify(event)}, { bubbles: true, cancelable: true, button: ${event === 'click' ? 0 : 2} }));
  return { onElement: found.contains(top), top: top.className };
})()`;
}

async function click(current: EdgeRun, selector: string, expected: string): Promise<void> {
  expect(await evaluate(current, clickScript(selector)), selector).toMatchObject({ onElement: true });
  await settle(current, expected);
}

/** The elements that must lie whole on the screen, as `selector: box` for each one that does not. */
const OUTSIDE = `[...document.querySelectorAll('.header, .clock, .settings-button, .update-button, .tab, .section, .pane, .setting-row--focused, .text-field, .form-button, .pane-note, .dialog, .settings-status')]
  .filter((element) => { const r = element.getBoundingClientRect(); return r.left < -0.5 || r.top < -0.5 || r.right > innerWidth + 0.5 || r.bottom > innerHeight + 0.5; })
  .map((element) => element.className + ': ' + JSON.stringify(element.getBoundingClientRect()))`;

/** Saves the screenshot of the page and checks its size: the window times the scale. */
async function shoot(current: EdgeRun, name: string, size: (typeof SCALES)[number]): Promise<void> {
  expect(await evaluate(current, OUTSIDE), name).toEqual([]);
  const reply = await current.cdp.send('Page.captureScreenshot', { format: 'png' }, { timeoutMs: SETTLE_LIMIT_MS });
  const png = Buffer.from(reply.data as string, 'base64');
  writeFileSync(join(SHOTS_DIR, `${name}.png`), png);
  // The header chunk of a PNG: the width and the height are at bytes 16 and 20.
  expect([png.readUInt32BE(16), png.readUInt32BE(20)], name).toEqual([size.width * size.scale, size.height * size.scale]);
}

/** One more message of the host. */
const host = (current: EdgeRun, type: string, payload: object) => evaluate(current, `window.__host(${JSON.stringify(type)}, ${JSON.stringify(payload)})`);

/** The messages of the Shell after `ready`, without their envelope. */
const sentOf = (current: EdgeRun) => current.messages.filter((message) => message.type !== 'ready').map((message) => ({ type: message.type, payload: message.payload }));

const textsOf = (current: EdgeRun, selector: string) =>
  evaluate<string[]>(current, `[...document.querySelectorAll(${JSON.stringify(selector)})].map((element) => element.textContent)`);

// --- the cases -----------------------------------------------------------------------------------------------------------------------------

const EXPECTED: Record<Language, { button: string; title: string; dialog: string; place: string; general: string[]; options: string[]; reason: string; tooLong: string }> = {
  pl: {
    button: 'Ustawienia',
    title: 'Ustawienia',
    dialog: 'Ukryć kafelek?',
    place: 'Miejsce 2 z 2',
    general: ['Język', 'Imię w powitaniu', 'Uruchamiaj razem z Windows'],
    options: ['Jak w Windows (polski)', 'Polskicheck', 'English'],
    reason: 'Zadania startowego nie ma albo jest wyłączone. Zainstaluj MediaStation ponownie.',
    tooLong: 'Tekst jest za długi. Usuń kilka znaków.',
  },
  en: {
    button: 'Settings',
    title: 'Settings',
    dialog: 'Hide the tile?',
    place: 'Position 2 of 2',
    general: ['Language', 'Name in the greeting', 'Start with Windows'],
    options: ['Same as Windows (Polish)', 'Polski', 'Englishcheck'],
    reason: '',
    tooLong: 'The text is too long. Delete some characters.',
  },
};

const WEBSITE: Record<Language, { addKind: string; title: string; invalid: string; known: string }> = {
  pl: {
    addKind: 'Dodaj kafelek',
    title: 'Nowa strona WWW',
    invalid: 'To nie wygląda na adres. Przykład: przyklad.pl',
    known: 'Ten serwis ma już wbudowany kafelek',
  },
  en: {
    addKind: 'Add a tile',
    title: 'New website',
    invalid: 'This does not look like an address. Example: example.com',
    known: 'This service already has a built-in tile',
  },
};

const OWN: Record<Language, { tab: string; remove: string; title: string; body: string; cancel: string; closeFailed: string }> = {
  pl: {
    tab: 'Zakładka',
    remove: 'Usuń kafelek',
    title: 'Usunąć kafelek?',
    body: 'Zniknie też zalogowanie na tej stronie.',
    cancel: 'Anuluj',
    closeFailed: 'Nie udało się zamknąć aplikacji example.com. Spróbuj jeszcze raz.',
  },
  en: {
    tab: 'Tab',
    remove: 'Remove the tile',
    title: 'Remove the tile?',
    body: 'You will also be signed out of this website.',
    cancel: 'Cancel',
    closeFailed: 'Could not close example.com. Try again.',
  },
};

/** The rows of the page of a tile that are not whole on the screen. */
const ROWS_OUTSIDE = `[...document.querySelectorAll('.pane--wide .setting-row')]
  .filter((row) => { const r = row.getBoundingClientRect(); return r.left < -0.5 || r.top < -0.5 || r.right > innerWidth + 0.5 || r.bottom > innerHeight + 0.5; })
  .map((row) => row.textContent)`;

/** The whole field stands above the on-screen keyboard: its bottom edge is 12 px or more above the line at 610 px of the 1080 px screen. */
const ABOVE_KEYBOARD = `(() => {
  const screen = document.querySelector('.screen').getBoundingClientRect();
  const row = document.querySelector('.text-field').getBoundingClientRect();
  return row.top >= screen.top && row.bottom - screen.top <= (610 - 12) / 1080 * screen.height + 0.5;
})()`;

/** The move mode: the lifted row stands whole in the list under the hint. */
const LIFTED_WHOLE = `(() => {
  const row = document.querySelector('.setting-row--moving').getBoundingClientRect();
  const view = document.querySelector('.pane__view').getBoundingClientRect();
  return row.top >= view.top - 0.5 && row.bottom <= view.bottom + 0.5;
})()`;

describe('L3 Shell: the settings screens in the built Shell', () => {
  it.each(['pl', 'en'] as const)('draws each page in %s at the three scales (E01-REQ-17)', async (language) => {
    mkdirSync(SHOTS_DIR, { recursive: true });
    const current = await open(language);
    const expected = EXPECTED[language];
    await press(current, 'up', '.tab--focused');
    await press(current, 'up', '.settings-button--focused');

    for (const [index, size] of SCALES.entries()) {
      await current.cdp.send('Emulation.setDeviceMetricsOverride', { width: size.width, height: size.height, deviceScaleFactor: size.scale, mobile: false });
      const name = (page: string) => `${language}-${page}-${size.scale}`;
      await settle(current, '.settings-button--focused');
      expect(await evaluate(current, '[innerWidth, innerHeight, devicePixelRatio]')).toEqual([size.width, size.height, size.scale]);
      expect(await textsOf(current, '.settings-button__label')).toEqual([expected.button]);
      await shoot(current, name('header'), size);

      await press(current, 'ok', '.section--focused');
      expect(await textsOf(current, '.settings__title')).toEqual([expected.title]);
      await shoot(current, name('sections'), size);

      await press(current, 'ok', '.setting-row--focused');
      await shoot(current, name('pane'), size);

      // The first row adds a tile; the row of Netflix is under it.
      await press(current, 'down', '.setting-row--focused:nth-child(3)');
      await press(current, 'ok', '.pane--wide .setting-row--focused');
      await shoot(current, name('tile'), size);

      // Netflix runs in the background, so the switch asks first.
      await press(current, 'ok', '.dialog__button--focused');
      expect(await textsOf(current, '.dialog__title')).toEqual([expected.dialog]);
      await shoot(current, name('dialog'), size);

      await press(current, 'back', '.pane--wide .setting-row--focused');

      // The third row of the page lifts the tile; one step down, for the picture of the mockup.
      await press(current, 'down', '.pane--wide .setting-row--focused:nth-child(2)');

      // The second row is the name of the tile: its field, too, stands above the keyboard.
      await press(current, 'ok', '.text-field__input');
      await host(current, 'textOpen', { showId: 10 + index, field: 'tileTitle' });
      await settle(current, '.text-field__input');
      expect(await evaluate(current, ABOVE_KEYBOARD)).toBe(true);
      await shoot(current, name('tile-name'), size);
      await host(current, 'textClose', { showId: 10 + index, reason: 'cancelled' });
      await settle(current, '.pane--wide .setting-row--focused:nth-child(2)');

      await press(current, 'down', '.pane--wide .setting-row--focused:nth-child(3)');
      await press(current, 'ok', '.setting-row--moving');
      await press(current, 'down', '.setting-row--moving');
      expect(await textsOf(current, '.setting-row--moving .setting-row__value')).toEqual([expected.place]);
      expect(await evaluate(current, LIFTED_WHOLE)).toBe(true);
      // The ligature is one glyph, not the word "swap_vert".
      expect(await evaluate(current, `document.querySelector('.setting-row--moving .material-symbols').getBoundingClientRect().width`)).toBeLessThan(48);
      await shoot(current, name('move'), size);
      await press(current, 'back', '.pane:not(.pane--move) .setting-row--focused');
      await press(current, 'back', '.section--focused');

      // The general section, the list of the languages, the row without its task, then the name field and the field with an error.
      await press(current, 'down', '.section--focused');
      await press(current, 'ok', '.setting-row--focused:nth-child(1)');
      expect(await textsOf(current, '.setting-row__label')).toEqual(expected.general);
      // DESIGN.md → spacing.row-gap: 12 px between the rows of 96 px. The stage is scaled to the window, so the row is the unit.
      expect(await evaluate(current, `(() => { const rows = [...document.querySelectorAll('.pane .setting-row')].map((row) => row.getBoundingClientRect()); return rows.slice(1).map((row, i) => Math.round((row.top - rows[i].bottom) * 96 / row.height)); })()`)).toEqual([12, 12]);
      await shoot(current, name('general'), size);
      await press(current, 'ok', '.dialog__button--focused');
      // The text of the current option ends with the ligature of its mark.
      expect(await textsOf(current, '.dialog__button')).toEqual(expected.options);
      expect(await evaluate(current, `document.querySelector('.dialog__check').getBoundingClientRect().width`)).toBeLessThan(48);
      await shoot(current, name('language'), size);
      await press(current, 'back', '.pane .setting-row--focused:nth-child(1)');

      await press(current, 'down', '.pane .setting-row--focused:nth-child(2)');
      await press(current, 'down', '.pane .setting-row--focused:nth-child(3)');
      await host(current, 'settings', settings(2, language, TILES, 'Ola', { autostart: { enabled: false, problem: 'taskUnavailable' } }));
      await settle(current, '.setting-row--disabled.setting-row--focused');
      const reasons = await textsOf(current, '.setting-row--disabled .setting-row__sub');
      expect(reasons).toHaveLength(1);
      if (expected.reason !== '') expect(reasons).toEqual([expected.reason]);
      // The reason is whole in its line.
      expect(await evaluate(current, `(() => { const sub = document.querySelector('.setting-row--disabled .setting-row__sub'); return sub.scrollWidth <= sub.clientWidth; })()`)).toBe(true);
      await shoot(current, name('autostart-missing'), size);
      await host(current, 'settings', settings(2, language));
      await press(current, 'up', '.pane .setting-row--focused:nth-child(2)');

      await press(current, 'ok', '.text-field__input');
      const showId = index + 1;
      await host(current, 'textOpen', { showId, field: 'userName' });
      await settle(current, '.text-field__input');
      expect(await evaluate(current, ABOVE_KEYBOARD)).toBe(true);
      await shoot(current, name('text'), size);
      await host(current, 'textFinish', { showId });
      await host(current, 'textResult', { showId, ok: false, errorCode: 'textTooLong' });
      await settle(current, '.text-field--error');
      expect(await textsOf(current, '.text-field .setting-row__sub')).toEqual([expected.tooLong]);
      await shoot(current, name('text-error'), size);
      await host(current, 'textClose', { showId, reason: 'cancelled' });
      await settle(current, '.pane .setting-row--focused');
      await press(current, 'back', '.section--focused');
      await press(current, 'back', '.settings-button--focused');
    }

    expect(sentOf(current).map((message) => message.type)).toEqual(SCALES.flatMap(() => ['openTextField', 'openTextField', 'commitText']));
    expect(current.requests.filter((request) => request.decision === 'fail' && ['Document', 'Script', 'Stylesheet', 'Font'].includes(request.resourceType))).toEqual([]);
    expect(current.errors).toEqual([]);
  });

  it.each(['pl', 'en'] as const)('draws the screens of a new website tile in %s at the three scales (E02-REQ-01..03, E02-REQ-12)', async (language) => {
    mkdirSync(SHOTS_DIR, { recursive: true });
    const current = await open(language);
    const words = WEBSITE[language];
    const site = { ...tile('site-0a1b2c3d', 'video', 'website', 'example.com'), url: 'https://example.com', own: true };
    let rev = 1;
    let showId = 0;
    let changes = 0;
    await press(current, 'up', '.tab--focused');
    await press(current, 'up', '.settings-button--focused');

    /** OK in the keyboard: the Shell sends `commitText` with the next changeId, and the host answers. */
    const answer = async (result: object, expected: string) => {
      await host(current, 'textFinish', { showId });
      const changeId = `s${++changes}`;
      await current.waitMessage((message) => message.type === 'commitText' && (message.payload as { changeId: string }).changeId === changeId);
      await host(current, 'textResult', { showId, ...result });
      await settle(current, expected);
    };
    const accept = async (url: string, knownService: string | null, expected: string) => {
      await answer({ ok: true, errorCode: null, url, suggestedTitle: new URL(url).host, knownService }, '.text-field__input');
      await host(current, 'textClose', { showId, reason: 'accepted' });
      await settle(current, expected);
    };
    const openAddress = async () => {
      await settle(current, '.text-field__input');
      await host(current, 'textOpen', { showId: ++showId, field: 'siteAddress' });
      await settle(current, '.text-field__input');
    };
    const type = async (text: string) => {
      for (const character of text) await host(current, 'textInsert', { showId, text: character });
      await settle(current, '.text-field__input');
    };

    for (const size of SCALES) {
      await current.cdp.send('Emulation.setDeviceMetricsOverride', { width: size.width, height: size.height, deviceScaleFactor: size.scale, mobile: false });
      const name = (page: string) => `${language}-${page}-${size.scale}`;
      await settle(current, '.settings-button--focused');
      await press(current, 'ok', '.section--focused');
      await press(current, 'ok', '.setting-row--focused');
      await press(current, 'ok', '.pane .setting-row--focused');
      expect(await textsOf(current, '.settings__title')).toEqual([words.addKind]);
      await shoot(current, name('add-kind'), size);

      // The form opens with the keyboard on the address.
      await press(current, 'ok', '.text-field__input');
      await openAddress();
      await type('example com');
      expect(await evaluate(current, ABOVE_KEYBOARD)).toBe(true);
      await shoot(current, name('website-address'), size);

      await answer({ ok: false, errorCode: 'invalidAddress', url: null, suggestedTitle: null, knownService: null }, '.text-field--error');
      expect(await textsOf(current, '.text-field .setting-row__sub')).toEqual([words.invalid]);
      await shoot(current, name('website-error'), size);

      await accept('https://example.com', null, '.form-button--focused');
      expect(await textsOf(current, '.settings__title')).toEqual([words.title]);
      expect(await textsOf(current, '.setting-row__value')).toEqual(['https://example.com', 'example.com', 'Video']);
      await shoot(current, name('website-form'), size);

      // The same address, now for a service with a built-in tile: the question comes after the keyboard.
      await press(current, 'up', '.setting-row--focused');
      await press(current, 'up', '.setting-row--focused');
      await press(current, 'up', '.setting-row--focused');
      await press(current, 'ok', '.text-field__input');
      await openAddress();
      await accept('https://example.com', 'netflix', '.dialog__button--focused');
      expect(await textsOf(current, '.dialog__title')).toEqual([words.known]);
      await shoot(current, name('website-known'), size);
      await press(current, 'down', '.dialog__button--focused:nth-child(2)');
      await press(current, 'ok', '.form-button--focused');

      await press(current, 'up', '.setting-row--focused');
      await press(current, 'ok', '.dialog__button--focused');
      await shoot(current, name('website-tab'), size);
      await press(current, 'back', '.setting-row--focused');
      await press(current, 'down', '.form-button--focused');

      await evaluate(current, `window.__host('action', { kind: 'ok', phase: 'press', source: 'keyboard', tsMono: 1 })`);
      const changeId = `s${++changes}`;
      const added = await current.waitMessage((message) => message.type === 'changeSetting' && (message.payload as { changeId: string }).changeId === changeId);
      expect(added.payload).toEqual({ changeId, change: { kind: 'addWebsite', url: 'https://example.com', title: 'example.com', category: 'video' } });
      await host(current, 'settings', settings(++rev, language, [...TILES, site]));
      await host(current, 'settingResult', { changeId, ok: true, errorCode: null, args: { appId: site.appId } });
      await settle(current, '.settings-status');
      expect(await textsOf(current, '.settings__title')).toEqual(['example.com']);
      expect(await textsOf(current, '.setting-row__value')).toContain('https://example.com');
      await shoot(current, name('website-tile'), size);

      // Back from the new page is its row of the tile list (UX-34).
      await press(current, 'back', '.pane:not(.pane--wide) .setting-row--focused');
      expect(await textsOf(current, '.setting-row--focused .setting-row__label')).toEqual(['example.com']);
      await press(current, 'home', '.settings-button--focused');
      await host(current, 'settings', settings(++rev, language));
    }

    expect(current.errors).toEqual([]);
  });

  it.each(['pl', 'en'] as const)('moves an own tile to another tab and removes it in %s at the three scales (E02-REQ-12, E02-REQ-13, E02-REQ-22)', async (language) => {
    mkdirSync(SHOTS_DIR, { recursive: true });
    const words = OWN[language];
    const [netflix, plex, radio, moonlight, pc] = TILES as [object, object, object, object, object];
    const site = { ...tile('site-0a1b2c3d', 'video', 'website', 'example.com'), url: 'https://example.com', own: true };
    const inVideo = [netflix, plex, site, radio, moonlight, pc];
    // The host puts a moved tile at the end of its new tab.
    const inAudio = [netflix, plex, radio, { ...site, category: 'audio' }, moonlight, pc];
    const current = await open(language, inVideo);
    let rev = 1;
    const focusedLabel = () => textsOf(current, '.setting-row--focused .setting-row__label');
    const changes = () => sentOf(current).filter((message) => message.type === 'changeSetting').map((message) => (message.payload as { change: unknown }).change);
    const lastChange = async (count: number) => {
      await current.waitMessage((message) => message.type === 'changeSetting' && (message.payload as { changeId: string }).changeId === `s${count}`);
      return changes().at(-1);
    };

    /** From the list of the tiles down to the row of the own tile, then its page. */
    const openSite = async () => {
      for (let step = 0; step < inAudio.length + 1; step++) {
        if ((await focusedLabel())[0] === 'example.com') break;
        await press(current, 'down', '.setting-row--focused');
      }
      expect(await focusedLabel()).toEqual(['example.com']);
      await press(current, 'ok', '.pane--wide .setting-row--focused');
    };

    await press(current, 'up', '.tab--focused');
    await press(current, 'up', '.settings-button--focused');

    for (const size of SCALES) {
      await current.cdp.send('Emulation.setDeviceMetricsOverride', { width: size.width, height: size.height, deviceScaleFactor: size.scale, mobile: false });
      const name = (page: string) => `${language}-${page}-${size.scale}`;
      await host(current, 'settings', settings(++rev, language, inVideo));
      await settle(current, '.settings-button--focused');
      await press(current, 'ok', '.section--focused');
      await press(current, 'ok', '.setting-row--focused');
      await openSite();

      // Six rows, all of them whole on the screen.
      const labels = await textsOf(current, '.pane--wide .setting-row__label');
      expect(labels).toHaveLength(6);
      expect([labels[2], labels[5]]).toEqual([words.tab, words.remove]);
      expect(await evaluate(current, ROWS_OUTSIDE)).toEqual([]);
      await shoot(current, name('own-tile'), size);

      // The tab by the remote: the dialog has the mark at the current tab, and a choice sends one change.
      await press(current, 'down', '.pane--wide .setting-row--focused:nth-child(2)');
      await press(current, 'down', '.pane--wide .setting-row--focused:nth-child(3)');
      await press(current, 'ok', '.dialog__button--focused');
      expect(await textsOf(current, '.dialog__button[aria-current="true"]')).toEqual(['Videocheck']);
      await shoot(current, name('own-tab'), size);
      const before = changes().length;
      await press(current, 'down', '.dialog__button--focused:nth-child(2)');
      await press(current, 'ok', '.pane--wide .setting-row--focused:nth-child(3)');
      expect(await lastChange(before + 1)).toEqual({ kind: 'setTileCategory', appId: 'site-0a1b2c3d', category: 'audio' });
      await host(current, 'settings', settings(++rev, language, inAudio));
      await host(current, 'settingResult', { changeId: `s${before + 1}`, ok: true, errorCode: null, args: null });
      await settle(current, '.settings-status');
      expect(await textsOf(current, '.setting-row--focused .setting-row__value')).toEqual(['Audio']);

      // "Cancel" sends nothing and gives the focus back to the row.
      for (const row of [4, 5, 6]) await press(current, 'down', `.pane--wide .setting-row--focused:nth-child(${row})`);
      await press(current, 'ok', '.dialog__button--focused:nth-child(1)');
      expect(await textsOf(current, '.dialog__title')).toEqual([words.title]);
      expect(await textsOf(current, '.dialog__body')).toEqual([words.body]);
      expect(await textsOf(current, '.dialog__button')).toEqual([words.cancel, words.remove]);
      await shoot(current, name('own-remove'), size);
      await press(current, 'ok', '.pane--wide .setting-row--focused:nth-child(6)');
      expect(await evaluate(current, `!!document.querySelector('.dialog')`)).toBe(false);
      expect(changes()).toHaveLength(before + 1);

      // By click: the app does not close, so the tile stays and the line says it.
      await click(current, '.pane--wide .setting-row:nth-child(6)', '.dialog__button--focused');
      await click(current, '.dialog__button:last-child', '.pane--wide .setting-row--focused:nth-child(6)');
      expect(await lastChange(before + 2)).toEqual({ kind: 'removeTile', appId: 'site-0a1b2c3d' });
      await host(current, 'settingResult', { changeId: `s${before + 2}`, ok: false, errorCode: 'appCloseFailed', args: { name: 'example.com' } });
      await settle(current, '.settings-status');
      expect(await textsOf(current, '.settings-status')).toEqual([words.closeFailed]);
      expect(await textsOf(current, '.settings__title')).toEqual(['example.com']);
      expect(await evaluate(current, OUTSIDE)).toEqual([]);

      // The second try: the tile goes, and the focus is on the row that took its place (E02-REQ-13).
      await click(current, '.pane--wide .setting-row:nth-child(6)', '.dialog__button--focused');
      await click(current, '.dialog__button:last-child', '.pane--wide .setting-row--focused:nth-child(6)');
      expect(await lastChange(before + 3)).toEqual({ kind: 'removeTile', appId: 'site-0a1b2c3d' });
      await host(current, 'settings', settings(++rev, language, [netflix, plex, radio, moonlight, pc]));
      await host(current, 'settingResult', { changeId: `s${before + 3}`, ok: true, errorCode: null, args: null });
      await settle(current, '.pane:not(.pane--wide) .setting-row--focused');
      expect(await focusedLabel()).toEqual(['Moonlight']);
      await press(current, 'home', '.settings-button--focused');
    }

    expect(current.errors).toEqual([]);
  });

  it('cuts a long address with an ellipsis, on the page of the tile, beside its whole label (E02-REQ-12)', async () => {
    const url = `https://example.com/${'a'.repeat(2000)}`;
    const current = await open('pl', [{ ...tile('site-0a1b2c3d', 'video', 'website', 'Kino'), url, own: true }]);
    await press(current, 'up', '.tab--focused');
    await press(current, 'up', '.settings-button--focused');
    await press(current, 'ok', '.section--focused');
    await press(current, 'ok', '.setting-row--focused');
    await press(current, 'down', '.setting-row--focused:nth-child(3)');
    await press(current, 'ok', '.pane--wide .setting-row--focused');
    for (const row of [2, 3, 4, 5]) await press(current, 'down', `.pane--wide .setting-row--focused:nth-child(${row})`);

    const drawn = await evaluate(
      current,
      `(() => {
  const row = document.querySelector('.setting-row--focused');
  const label = row.querySelector('.setting-row__label');
  const value = row.querySelector('.setting-row__value');
  const chevron = row.querySelector('.material-symbols');
  const box = (element) => element.getBoundingClientRect();
  return {
    label: label.textContent,
    labelWhole: label.scrollWidth <= label.clientWidth,
    cut: value.scrollWidth > value.clientWidth && getComputedStyle(value).textOverflow,
    inOrder: box(label).right <= box(value).left + 0.5 && box(value).right <= box(chevron).left + 0.5 && box(chevron).right <= box(row).right,
  };
})()`,
    );
    expect(drawn).toEqual({ label: 'Adres strony', labelWhole: true, cut: 'ellipsis', inOrder: true });
    expect(current.errors).toEqual([]);
  });

  it('answers the question about a built-in tile with "Cancel", Back and "Show the built-in tile" (E02-REQ-03)', async () => {
    const current = await open('pl', [{ ...TILES[0]!, hidden: true }, ...TILES.slice(1)]);
    let showId = 0;
    let changes = 0;
    await press(current, 'up', '.tab--focused');
    await press(current, 'up', '.settings-button--focused');
    await press(current, 'ok', '.section--focused');
    await press(current, 'ok', '.setting-row--focused');
    await press(current, 'ok', '.pane .setting-row--focused');
    await press(current, 'ok', '.text-field__input');

    /** The open address field takes an address of Netflix, and the question follows the keyboard. */
    const askNetflix = async () => {
      await host(current, 'textOpen', { showId: ++showId, field: 'siteAddress' });
      await host(current, 'textFinish', { showId });
      const changeId = `s${++changes}`;
      await current.waitMessage((message) => message.type === 'commitText' && (message.payload as { changeId: string }).changeId === changeId);
      await host(current, 'textResult', { showId, ok: true, errorCode: null, url: 'https://netflix.com', suggestedTitle: 'netflix.com', knownService: 'netflix' });
      await host(current, 'textClose', { showId, reason: 'accepted' });
      await settle(current, '.dialog__button--focused:nth-child(1)');
    };
    const sentBefore = () => sentOf(current).filter((message) => message.type === 'changeSetting');

    // Back is "Cancel": the focus is on the address, and nothing is sent.
    await askNetflix();
    await press(current, 'back', '.setting-row--focused');
    expect(await textsOf(current, '.setting-row--focused .setting-row__label')).toEqual(['Adres strony']);
    await press(current, 'ok', '.text-field__input');
    await askNetflix();
    await press(current, 'down', '.dialog__button--focused:nth-child(2)');
    await press(current, 'down', '.dialog__button--focused:nth-child(3)');
    await press(current, 'ok', '.setting-row--focused');
    expect(await textsOf(current, '.setting-row--focused .setting-row__label')).toEqual(['Adres strony']);
    expect(sentBefore()).toEqual([]);

    // "Show the built-in tile" shows the hidden tile and opens its page; Back goes to its row.
    await press(current, 'ok', '.text-field__input');
    await askNetflix();
    await press(current, 'ok', '.pane--wide .setting-row--focused');
    expect(await textsOf(current, '.settings__title')).toEqual(['Netflix']);
    await current.waitMessage((message) => message.type === 'changeSetting');
    expect(sentBefore().map((message) => (message.payload as { change: unknown }).change)).toEqual([{ kind: 'setTileHidden', appId: 'netflix', hidden: false }]);
    await press(current, 'back', '.pane:not(.pane--wide) .setting-row--focused');
    expect(await textsOf(current, '.setting-row--focused .setting-row__label')).toEqual(['Netflix']);
    expect(current.errors).toEqual([]);
  });

  it('a left click does what OK does, and nothing under the dialog or with the on-screen keyboard (E01-REQ-14, E01-REQ-18)', async () => {
    const current = await open('pl');
    const sent = () => sentOf(current);
    // The first row of the list adds a tile, then the label of the group.
    const netflixRow = '.pane:not(.pane--wide) .setting-row:nth-child(3)';
    const switchRow = '.pane--wide .setting-row';

    await click(current, '.settings-button', '.section--focused');
    await click(current, '.section', '.setting-row--focused');
    await click(current, netflixRow, '.pane--wide');
    await click(current, switchRow, '.dialog');

    // Under the dialog the scrim is on top: the click there changes nothing.
    expect(await evaluate(current, clickScript(switchRow))).toMatchObject({ onElement: false, top: 'scrim' });
    await settle(current, '.dialog__button--focused');
    expect(sent()).toEqual([]);

    await click(current, '.dialog__button', '.setting-row--focused');
    expect(await evaluate(current, `!!document.querySelector('.dialog')`)).toBe(false);
    await click(current, switchRow, '.dialog');
    await click(current, '.dialog__button:last-child', '.setting-row--focused');
    await current.waitMessage((message) => message.type === 'changeSetting');
    expect(sent()).toEqual([{ type: 'changeSetting', payload: { changeId: 's1', change: { kind: 'setTileHidden', appId: 'netflix', hidden: true } } }]);
    expect(await textsOf(current, '.setting-row__value')).toEqual(['Wyłączone', 'Netflix', '1 z 2 w zakładce Video']);

    // The answer of the host: the line "saved" comes and goes after 3 s. The page measures the time itself.
    await evaluate(
      current,
      `window.__savedFor = new Promise((done) => {
  const started = performance.now();
  let seen = false;
  new MutationObserver((_records, observer) => {
    if (document.querySelector('.settings-status')) seen = true;
    else if (seen) { observer.disconnect(); done(performance.now() - started); }
  }).observe(document.body, { childList: true, subtree: true });
  setTimeout(() => done(-1), 8000);
  window.__host('settingResult', { changeId: 's1', ok: true, errorCode: null, args: null });
}); void 0`,
    );
    await settle(current, '.settings-status');
    expect(await textsOf(current, '.settings-status')).toEqual(['Zapisano']);
    expect(await evaluate(current, OUTSIDE)).toEqual([]);
    const savedFor = await evaluate(current, 'window.__savedFor');
    expect(savedFor).toBeGreaterThan(2900);
    expect(savedFor).toBeLessThan(5000);

    // The pointer and the other buttons do nothing.
    for (const event of ['mousemove', 'mouseover', 'contextmenu', 'auxclick']) await evaluate(current, clickScript(switchRow, event));
    await settle(current, switchRow);
    expect(await evaluate(current, `!!document.querySelector('.dialog')`)).toBe(false);
    expect(sent()).toHaveLength(1);

    await press(current, 'home', '.settings-button--focused');

    // With the on-screen keyboard over the Shell a click does nothing.
    await evaluate(current, `window.__host('snapshot', ${JSON.stringify(snapshot(2, { shellOsk: true }))})`);
    await settle(current, '.tile');
    await evaluate(current, clickScript('.tile'));
    await evaluate(current, clickScript('.settings-button'));
    await settle(current, '.tile');
    expect(await evaluate(current, `!!document.querySelector('.settings')`)).toBe(false);
    expect(sent()).toHaveLength(1);
    await evaluate(current, `window.__host('snapshot', ${JSON.stringify(snapshot(3))})`);

    // The offer of an update does not move the settings button (E01-REQ-09).
    const buttonAt = `Math.round(document.querySelector('.settings-button').getBoundingClientRect().left)`;
    const withOffer = await evaluate(current, buttonAt);
    await evaluate(current, `window.__host('snapshot', ${JSON.stringify(snapshot(4, { update: { available: false, version: null, phase: 'idle' } }))})`);
    await settle(current, '.tile');
    expect(await evaluate(current, `!!document.querySelector('.update-button')`)).toBe(false);
    expect(await evaluate(current, buttonAt)).toBe(withOffer);
    await evaluate(current, `window.__host('snapshot', ${JSON.stringify(snapshot(5))})`);
    await settle(current, '.update-button');

    // The home screen: a tile, a tab, a failed tile and an item of its menu, the update button.
    await click(current, '.tile', '.tile--focused');
    await current.waitMessage((message) => message.type === 'launchApp');
    await click(current, '.tab:nth-child(3)', '.tab--focused');
    await click(current, '.tile', '.appmenu');
    await click(current, '.appmenu__item:last-child', '.tile--focused');
    await current.waitMessage((message) => message.type === 'closeApp');
    await click(current, '.update-button', '.update-button--focused');
    await current.waitMessage((message) => message.type === 'installUpdate');
    expect(sent().slice(1)).toEqual([
      { type: 'launchApp', payload: { appId: 'netflix' } },
      { type: 'closeApp', payload: { appId: 'moonlight' } },
      { type: 'installUpdate', payload: {} },
    ]);
    expect(current.errors).toEqual([]);
  });

  it.each([
    ['pl', 'Strona WWW'],
    ['en', 'Website'],
  ] as const)('draws the row of an own website tile in %s with its kind and one icon (ticket 2.1)', async (language, kind) => {
    const current = await open(language, [tile('site-0a1b2c3d', 'video', 'website', 'Kino')]);
    // The tile of the home screen has no icon (ticket 2.6) and shows the name.
    await host(current, 'snapshot', snapshot(2, { apps: [app('site-0a1b2c3d', 'video', 'notRunning', 'website', 'Kino')] }));
    await settle(current, '.tile--focused:only-child');
    expect(await textsOf(current, '.tile__name')).toEqual(['Kino']);
    expect(await textsOf(current, '.tile__mark')).toEqual(['Kino']);
    expect(await textsOf(current, '.tile__icon')).toEqual([]);
    await press(current, 'up', '.tab--focused');
    await press(current, 'up', '.settings-button--focused');
    await press(current, 'ok', '.section--focused');
    await press(current, 'ok', '.setting-row--focused');

    expect(await textsOf(current, '.setting-row__label')).toEqual([language === 'pl' ? 'Dodaj kafelek' : 'Add a tile', 'Kino']);
    expect(await textsOf(current, '.setting-row__sub')).toEqual([kind]);
    await press(current, 'down', '.setting-row--focused:nth-child(3)');
    expect(await textsOf(current, '.setting-row--focused .material-symbols')).toEqual(['language', 'chevron_right']);
    // The ligature is one glyph, not the word "language".
    const iconWidth = await evaluate<number>(current, `document.querySelector('.setting-row--focused .material-symbols').getBoundingClientRect().width`);
    expect(iconWidth).toBeGreaterThan(0);
    expect(iconWidth).toBeLessThan(48);
    expect(current.errors).toEqual([]);
  });

  it('a left click beside the open menu closes it and does nothing under it (E02-REQ-23)', async () => {
    const current = await open('pl');
    const failed = [{ ...APPS[0]!, state: 'failed' }, ...APPS.slice(1)];
    await host(current, 'snapshot', snapshot(2, { apps: failed }));
    const menu = `!!document.querySelector('.appmenu')`;

    for (const beside of ['.tile:nth-child(2)', '.settings-button', '.tab:nth-child(3)', '.update-button']) {
      await click(current, '.tile', '.appmenu');
      expect(await evaluate(current, clickScript(beside)), beside).toMatchObject({ onElement: false, top: 'scrim' });
      await settle(current, '.tile');
      expect(await evaluate(current, menu), beside).toBe(false);
      expect(await textsOf(current, '.tile--focused .tile__name'), beside).toEqual(['Netflix']);
      expect(await textsOf(current, '.tab--active'), beside).toEqual(['Video']);
      expect(await evaluate(current, `!!document.querySelector('.settings')`), beside).toBe(false);
      expect(sentOf(current), beside).toEqual([]);
    }

    // The gap of the menu panel is not beside the menu: the menu stays.
    await click(current, '.tile', '.appmenu');
    expect(
      await evaluate(
        current,
        `(() => {
  const box = document.querySelector('.appmenu').getBoundingClientRect();
  const top = document.elementFromPoint(box.left + box.width / 2, box.top + 2);
  top.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true, button: 0 }));
  return top.className;
})()`,
      ),
    ).toBe('appmenu');
    await settle(current, '.appmenu__item--focus:nth-child(1)');
    expect(sentOf(current)).toEqual([]);

    // With the on-screen keyboard over the Shell the menu closes by itself, and a click there does nothing.
    await host(current, 'snapshot', snapshot(3, { apps: failed, shellOsk: true }));
    await settle(current, '.tile');
    expect(await evaluate(current, menu)).toBe(false);
    expect(await evaluate(current, clickScript('.tile'))).toMatchObject({ onElement: true });
    await settle(current, '.tile');
    expect(await evaluate(current, menu)).toBe(false);
    expect(sentOf(current)).toEqual([]);
    expect(current.errors).toEqual([]);
  });

  it('a physical keyboard that deletes, or types into a full field, sends textTyped once (E02-REQ-23)', async () => {
    const current = await open('pl');
    await click(current, '.settings-button', '.section--focused');
    await click(current, '.section:nth-child(2)', '.pane .setting-row--focused:nth-child(1)');
    const field = `document.querySelector('.text-field__input')`;
    const physical = (value: string, inputType: string) =>
      evaluate(
        current,
        `Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(${field}, ${JSON.stringify(value)});
${field}.dispatchEvent(new InputEvent('input', { bubbles: true, inputType: ${JSON.stringify(inputType)} })); void 0`,
      );
    const typed = () => sentOf(current).filter((message) => message.type === 'textTyped');
    const openName = async (showId: number) => {
      await click(current, '.pane .setting-row:nth-child(2)', '.text-field__input');
      await host(current, 'textOpen', { showId, field: 'userName' });
      await settle(current, '.text-field__input');
    };
    const closeName = async (showId: number) => {
      await host(current, 'textClose', { showId, reason: 'cancelled' });
      await settle(current, '.pane .setting-row--focused');
    };

    // A delete, then one more: one textTyped.
    await openName(1);
    await physical('Ol', 'deleteContentBackward');
    await physical('O', 'deleteContentBackward');
    await settle(current, '.text-field__input');
    expect(await evaluate(current, `${field}.value`)).toBe('O');
    expect(typed()).toEqual([{ type: 'textTyped', payload: { showId: 1 } }]);
    await closeName(1);

    // The panel fills the name to its 20 characters; the 21st of the physical keyboard is refused.
    await openName(2);
    await host(current, 'textInsert', { showId: 2, text: 'a'.repeat(17) });
    await settle(current, '.text-field__input');
    const full = `Ola${'a'.repeat(17)}`;
    await physical(`${full}a`, 'insertText');
    await physical(`${full}b`, 'insertText');
    await settle(current, '.text-field__input');
    expect(await evaluate(current, `${field}.value`)).toBe(full);
    expect(typed()).toEqual([1, 2].map((showId) => ({ type: 'textTyped', payload: { showId } })));
    await closeName(2);
    expect(current.errors).toEqual([]);
  });

  it('a left click opens the list of the languages, takes a language and switches the start with Windows (E01-REQ-11)', async () => {
    const current = await open('pl');
    const changes = () => sentOf(current).map((message) => (message.payload as { change?: unknown }).change);
    const changed = (kind: string) =>
      current.waitMessage((message) => message.type === 'changeSetting' && (message.payload as { change: { kind: string } }).change.kind === kind);

    await click(current, '.settings-button', '.section--focused');
    await click(current, '.section:nth-child(2)', '.pane .setting-row--focused:nth-child(1)');
    await click(current, '.pane .setting-row:nth-child(1)', '.dialog__button--focused');
    await click(current, '.dialog__button:last-child', '.pane .setting-row--focused:nth-child(1)');
    await changed('setLanguage');
    await click(current, '.pane .setting-row:nth-child(3)', '.pane .setting-row--focused:nth-child(3)');
    await changed('setAutostart');

    expect(changes()).toEqual([
      { kind: 'setLanguage', language: 'en' },
      { kind: 'setAutostart', enabled: false },
    ]);
    expect(current.errors).toEqual([]);
  });

  it('a move of a tile: OK sends the order of the tab, and after the answer the home screen has it (E01-REQ-10)', async () => {
    const current = await open('pl');
    const sent = () => sentOf(current);
    const rows = '.pane .setting-row__label';
    const videoNames = '.tile__name';

    await press(current, 'up', '.tab--focused');
    await press(current, 'up', '.settings-button--focused');
    await press(current, 'ok', '.section--focused');
    await press(current, 'ok', '.setting-row--focused');
    await press(current, 'down', '.setting-row--focused:nth-child(3)');
    await press(current, 'ok', '.pane--wide .setting-row--focused');
    expect(await textsOf(current, '.setting-row__value')).toEqual(['Włączone', 'Netflix', '1 z 2 w zakładce Video']);

    // A click on the row of the page lifts the tile; then only the lifted row takes a click.
    await click(current, '.pane--wide .setting-row:nth-child(3)', '.setting-row--moving');
    expect(await textsOf(current, '.pane-note')).toEqual(['Góra i Dół przesuwają. OK odkłada. Wstecz cofa.']);
    await press(current, 'down', '.setting-row--moving');
    expect(await textsOf(current, rows)).toEqual(['Plex', 'Netflix']);
    await evaluate(current, clickScript('.setting-row:not(.setting-row--moving)'));
    await evaluate(current, clickScript('.section'));
    await settle(current, '.setting-row--moving');
    expect(sent()).toEqual([]);

    await click(current, '.setting-row--moving', '.pane:not(.pane--move) .setting-row--focused');
    await current.waitMessage((message) => message.type === 'changeSetting');
    const change = { kind: 'setTileOrder', category: 'video', appIds: ['plex', 'netflix'] };
    expect(sent()).toEqual([{ type: 'changeSetting', payload: { changeId: 's1', change } }]);
    // The new order waits in the list, with the focus on the moved tile.
    expect((await textsOf(current, rows)).slice(1, 3)).toEqual(['Plex', 'Netflix']);
    expect(await textsOf(current, '.setting-row--focused .setting-row__label')).toEqual(['Netflix']);

    // The host answers as the Orchestrator loop does: the snapshot, the settings, then the result.
    const ordered = [APPS[1]!, APPS[0]!, APPS[2]!];
    const orderedTiles = [TILES[1]!, TILES[0]!, ...TILES.slice(2)];
    await evaluate(current, `window.__host('snapshot', ${JSON.stringify(snapshot(2, { apps: ordered }))})`);
    await evaluate(current, `window.__host('settings', ${JSON.stringify(settings(2, 'pl', orderedTiles))})`);
    await evaluate(current, `window.__host('settingResult', { changeId: 's1', ok: true, errorCode: null, args: null })`);
    await settle(current, '.settings-status');
    expect(await textsOf(current, '.settings-status')).toEqual(['Zapisano']);
    expect((await textsOf(current, rows)).slice(1, 3)).toEqual(['Plex', 'Netflix']);

    await press(current, 'home', '.settings-button--focused');
    expect(await textsOf(current, videoNames)).toEqual(['Plex', 'Netflix']);
    expect(sent()).toHaveLength(1);
    expect(current.errors).toEqual([]);
  });

  it('keeps the focused row in the pane in a long list', async () => {
    const tiles = Array.from({ length: 14 }, (_, index) => tile(`app${index}`, 'video', 'program', `App ${index + 1}`));
    const current = await open('en', tiles);
    await press(current, 'up', '.tab--focused');
    await press(current, 'up', '.settings-button--focused');
    await press(current, 'ok', '.section--focused');
    await press(current, 'ok', '.setting-row--focused');
    const whole = `(() => {
  const row = document.querySelector('.setting-row--focused').getBoundingClientRect();
  const pane = document.querySelector('.pane').getBoundingClientRect();
  return row.top >= pane.top - 0.5 && row.bottom <= pane.bottom + 0.5;
})()`;
    // 15 rows: "Add a tile" and the 14 tiles.
    for (const kind of ['down', 'up']) {
      for (let step = 0; step < 14; step++) {
        await press(current, kind, '.setting-row--focused');
        expect(await evaluate(current, whole), `${kind} ${step}`).toBe(true);
      }
    }

    // The same list in the move mode: the lifted row goes to the last place and back, whole under the hint all the way.
    await press(current, 'down', '.setting-row--focused:nth-child(3)');
    await press(current, 'ok', '.pane--wide .setting-row--focused');
    await press(current, 'down', '.pane--wide .setting-row--focused:nth-child(2)');
    await press(current, 'down', '.pane--wide .setting-row--focused:nth-child(3)');
    await press(current, 'ok', '.setting-row--moving');
    for (const kind of ['down', 'up']) {
      for (let step = 0; step < 13; step++) {
        await press(current, kind, '.setting-row--moving');
        expect(await evaluate(current, LIFTED_WHOLE), `move ${kind} ${step}`).toBe(true);
      }
      expect(await textsOf(current, '.setting-row--moving .setting-row__value')).toEqual([`Position ${kind === 'down' ? 14 : 1} of 14`]);
    }
    expect(current.errors).toEqual([]);
  });

  it('walks with the remote to the name field, and the new name is in the greeting (E01-REQ-12, E01-REQ-14, INV-8)', async () => {
    const current = await open('pl');
    await press(current, 'up', '.tab--focused');
    await press(current, 'up', '.settings-button--focused');
    await press(current, 'ok', '.section--focused');
    await press(current, 'down', '.section--focused');
    await press(current, 'ok', '.pane .setting-row--focused:nth-child(1)');
    await press(current, 'down', '.pane .setting-row--focused:nth-child(2)');
    await press(current, 'ok', '.text-field__input');
    await current.waitMessage((message) => message.type === 'openTextField');
    expect(sentOf(current)).toEqual([{ type: 'openTextField', payload: { field: 'userName' } }]);

    await host(current, 'textOpen', { showId: 1, field: 'userName' });
    // With textOpen the App gives the WebView2 the keyboard focus. A headless page has none until the focus is emulated, and without it the page
    // gets no focus event, so React reports no move of the caret.
    await current.cdp.send('Emulation.setFocusEmulationEnabled', { enabled: true });
    await host(current, 'snapshot', snapshot(2, { shellOsk: true }));
    await settle(current, '.text-field__input');
    // A press beside the field leaves the DOM focus in it, and the next character changes its text.
    const press1 = `(() => {
  const event = new MouseEvent('mousedown', { bubbles: true, cancelable: true });
  document.querySelector('.settings__title').dispatchEvent(event);
  // The press ends, as a real one does: React holds back the select events while a button is down.
  document.querySelector('.settings__title').dispatchEvent(new MouseEvent('mouseup', { bubbles: true }));
  return [event.defaultPrevented, document.activeElement.className];
})()`;
    expect(await evaluate(current, press1)).toEqual([true, 'text-field__input']);
    for (let step = 0; step < 3; step++) await host(current, 'textDelete', { showId: 1 });
    for (const character of ['E', 'l', 'a']) await host(current, 'textInsert', { showId: 1, text: character });
    await settle(current, '.text-field__input');
    expect(await evaluate(current, `[document.querySelector('.text-field__input').value, document.querySelector('.text-field__input').selectionStart]`)).toEqual(['Ela', 3]);
    // The drawn caret stands at the end of the text.
    expect(await evaluate(current, `(() => {
  const mirror = document.querySelector('.text-field__mirror').getBoundingClientRect();
  const input = document.querySelector('.text-field__input').getBoundingClientRect();
  return mirror.left === input.left && mirror.right > input.left && mirror.right < input.right;
})()`)).toBe(true);

    // A physical keyboard writes into the <input> and the Shell says so once; a caret that it moved is the place of the next character of the panel.
    const field = `document.querySelector('.text-field__input')`;
    const caretTo = (at: number) => evaluate(current, `${field}.setSelectionRange(${at}, ${at}); ${field}.dispatchEvent(new KeyboardEvent('keyup', { bubbles: true }))`);
    await evaluate(
      current,
      `Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(${field}, 'Elas');
${field}.dispatchEvent(new InputEvent('input', { bubbles: true, inputType: 'insertText', data: 's' }))`,
    );
    await current.waitMessage((message) => message.type === 'textTyped');
    expect(sentOf(current)[1]).toEqual({ type: 'textTyped', payload: { showId: 1 } });
    await caretTo(0);
    await host(current, 'textInsert', { showId: 1, text: 'Q' });
    await settle(current, '.text-field__input');
    expect(await evaluate(current, `${field}.value`)).toBe('QElas');
    await host(current, 'textDelete', { showId: 1 });
    await caretTo(4);
    await host(current, 'textDelete', { showId: 1 });
    await settle(current, '.text-field__input');
    expect(await evaluate(current, `${field}.value`)).toBe('Ela');

    await host(current, 'textFinish', { showId: 1 });
    await current.waitMessage((message) => message.type === 'commitText');
    expect(sentOf(current)[2]).toEqual({ type: 'commitText', payload: { showId: 1, changeId: 's1', field: 'userName', value: 'Ela' } });
    // The host answers as the Orchestrator loop does, then the keyboard closes.
    await host(current, 'snapshot', snapshot(3, { shellOsk: true, userName: 'Ela' }));
    await host(current, 'settings', settings(2, 'pl', TILES, 'Ela'));
    await host(current, 'textResult', { showId: 1, ok: true, errorCode: null });
    await host(current, 'textClose', { showId: 1, reason: 'accepted' });
    await host(current, 'snapshot', snapshot(4, { userName: 'Ela' }));
    await settle(current, '.pane .setting-row--focused');
    expect(await textsOf(current, '.setting-row__value')).toEqual(['Polski', 'Ela', 'Włączone']);
    expect(await textsOf(current, '.settings-status')).toEqual(['Zapisano']);

    await press(current, 'home', '.settings-button--focused');
    expect((await textsOf(current, '.greeting'))[0]).toContain('Ela');
    expect(sentOf(current)).toHaveLength(3);
    expect(current.errors).toEqual([]);
  });

  it('changes the language and the start with Windows with the remote alone, with the 12-hour clock of Windows (E01-REQ-11, E01-REQ-13, INV-8)', async () => {
    const h12 = { clock: 'h12' };
    const current = await open('pl', undefined, h12);
    const clock = /^(1[0-2]|[1-9]):[0-5][0-9] (AM|PM)$/;
    expect((await textsOf(current, '.clock'))[0]).toMatch(clock);
    expect(await evaluate(current, OUTSIDE)).toEqual([]);

    await press(current, 'up', '.tab--focused');
    await press(current, 'up', '.settings-button--focused');
    await press(current, 'ok', '.section--focused');
    await press(current, 'down', '.section--focused');
    await press(current, 'ok', '.pane .setting-row--focused:nth-child(1)');
    expect((await textsOf(current, '.clock'))[0]).toMatch(clock);
    await press(current, 'ok', '.dialog__button--focused:nth-child(2)');
    await press(current, 'down', '.dialog__button--focused:nth-child(3)');
    await press(current, 'ok', '.pane .setting-row--focused:nth-child(1)');
    await current.waitMessage((message) => message.type === 'changeSetting');
    expect(sentOf(current)).toEqual([{ type: 'changeSetting', payload: { changeId: 's1', change: { kind: 'setLanguage', language: 'en' } } }]);

    // The host answers as the Orchestrator loop does: the settings in the new language, then the result.
    await host(current, 'settings', settings(2, 'en', TILES, 'Ola', h12));
    await host(current, 'settingResult', { changeId: 's1', ok: true, errorCode: null, args: null });
    await settle(current, '.settings-status');
    expect(await textsOf(current, '.settings__title')).toEqual(['Settings']);
    expect(await textsOf(current, '.section')).toEqual(['grid_viewTiles', 'tuneGeneral', 'arrow_backHome screen']);
    expect(await textsOf(current, '.setting-row__label')).toEqual(EXPECTED.en.general);
    expect(await textsOf(current, '.setting-row--focused .setting-row__label')).toEqual(['Language']);
    expect(await textsOf(current, '.settings-status')).toEqual(['Saved']);
    expect(await evaluate(current, OUTSIDE)).toEqual([]);

    await press(current, 'down', '.pane .setting-row--focused:nth-child(2)');
    await press(current, 'down', '.pane .setting-row--focused:nth-child(3)');
    await press(current, 'ok', '.pane .setting-row--focused:nth-child(3)');
    expect(sentOf(current)[1]).toEqual({ type: 'changeSetting', payload: { changeId: 's2', change: { kind: 'setAutostart', enabled: false } } });
    await host(current, 'settings', settings(3, 'en', TILES, 'Ola', { ...h12, autostart: { enabled: false, problem: null } }));
    await host(current, 'settingResult', { changeId: 's2', ok: true, errorCode: null, args: null });
    await settle(current, '.settings-status');
    expect(await textsOf(current, '.setting-row--focused .setting-row__value')).toEqual(['Off']);
    expect(sentOf(current)).toHaveLength(2);
    expect(current.errors).toEqual([]);
  });

  it('ends a name of 40 characters with an ellipsis on the card and under it, and keeps the next tile in place (E01-REQ-10)', async () => {
    const current = await open('pl');
    const places = `[...document.querySelectorAll('.tile')].map((element) => Math.round(element.getBoundingClientRect().left))`;
    const before = await evaluate(current, places);
    await host(current, 'snapshot', snapshot(2, { apps: [{ ...APPS[0]!, title: 'W'.repeat(40) }, ...APPS.slice(1)] }));
    await settle(current, '.tile--focused');
    expect(
      await evaluate(
        current,
        `(() => {
  const mark = document.querySelector('.tile__mark');
  const name = document.querySelector('.tile__name');
  return {
    markCut: mark.scrollHeight > mark.clientHeight,
    twoLines: mark.clientHeight <= 2 * parseFloat(getComputedStyle(mark).lineHeight) + 1,
    inCard: mark.offsetWidth <= document.querySelector('.tile__card').offsetWidth,
    nameCut: name.scrollWidth > name.clientWidth && getComputedStyle(name).textOverflow === 'ellipsis',
  };
})()`,
      ),
    ).toEqual({ markCut: true, twoLines: true, inCard: true, nameCut: true });
    expect(await evaluate(current, places)).toEqual(before);
    expect(current.errors).toEqual([]);
  });
});
