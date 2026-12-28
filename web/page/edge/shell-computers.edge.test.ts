// L3 case of the tiles of the Moonlight computers in the BUILT Shell (ticket 3.2, AD-19, AD-29): the bundle of `web/shell/dist` (`npm run build:shell`) in a
// real headless Edge, with no host, no app, no window and no account. A fake `window.chrome.webview` gives the Shell snapshots with the five states of a
// computer and then the sentence for a list that cannot be read. All names are fakes.
//
// The case saves screenshots in `pl` and `en` at three scales to `artifacts/l3-computers/`: a TV of 1080p at 100%, and a TV of 4K at 150% and 300% of
// Windows. It checks the texts, also of a session in the background (ticket 3.6), that no chip, line or name is cut (the title of a long game has an
// ellipsis), that OK on a computer sends nothing while
// the Shell has no `moonlight` message (its screen is shell-computer-screen.edge.test.ts), and that the Shell tells the host which screen it draws.
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { afterEach, describe, expect, it } from 'vitest';
import { BINDING_NAME, SHELL_DIR, launchEdge, type EdgeRun } from './harness';

const SHOTS_DIR = fileURLToPath(new URL('../../../artifacts/l3-computers/', import.meta.url));
/** The upper limit, in the page, for the fonts and the animations. */
const SETTLE_LIMIT_MS = 15_000;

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

const LONG_TITLE = 'Test Game with a very long title that does not fit on the line of one tile';

const tile = (appId: string, title: string, computer: { state: string; game: { title: string | null } | null; session?: { title: string | null; gameEnded: boolean } | null } | null) => ({
  appId,
  category: 'game',
  state: 'notRunning',
  title,
  icon: null,
  type: 'moonlight',
  contentTitle: null,
  unavailableReason: null,
  computer,
  otherGameTitle: null,
  pinnedGame: null,
});

const computer = (number: number, state: string, game: { title: string | null } | null = null, session: { title: string | null; gameEnded: boolean } | null = null) =>
  tile(`host-00000000-0000-4000-8000-00000000000${number}`, `TEST-PC-${number}`, { state, game, session });

const snapshot = (rev: number, apps: ReturnType<typeof tile>[], computersUnreadable = false) => ({
  rev,
  screen: 'placeholder',
  configErrors: [],
  apps,
  focusRequest: { target: 'default', seq: 1 },
  shellOsk: false,
  update: { available: false, version: null, phase: 'idle' },
  userName: 'Ola',
  computersUnreadable,
  configRecovery: null,
});

/** Three computers for each snapshot, because a row of 1080p has the space of three tiles. */
const PAGES = [
  { name: 'first', snapshot: snapshot(1, [computer(1, 'checking'), computer(2, 'on'), computer(3, 'on', { title: LONG_TITLE })]) },
  { name: 'second', snapshot: snapshot(2, [computer(4, 'off'), computer(5, 'unpaired'), computer(6, 'on', { title: null })]) },
  // A session of a game in the background (AD-30): a long name of the game, and a game that the computer no longer gives.
  {
    name: 'background',
    snapshot: snapshot(3, [computer(7, 'on', null, { title: LONG_TITLE, gameEnded: false }), computer(8, 'on', null, { title: 'TEST-GAME-1', gameEnded: true }), computer(9, 'off', null, { title: null, gameEnded: false })]),
  },
  { name: 'unreadable', snapshot: snapshot(4, [tile('moonlight-app', 'Moonlight', null)], true) },
] as const;

const EXPECTED: Record<Language, Record<(typeof PAGES)[number]['name'], { chips: string[]; lines: string[]; note: string[] }>> = {
  pl: {
    first: { chips: ['play_arrowW grze'], lines: ['Sprawdzam…', 'Włączony', `Działa: ${LONG_TITLE}`], note: [] },
    second: { chips: ['power_settings_newWyłączony', 'link_offNiesparowany', 'play_arrowW grze'], lines: ['Nie odpowiada w sieci domowej', 'Sparuj w oknie Moonlight', 'Włączony'], note: [] },
    background: { chips: ['volume_offWyciszony', 'volume_offWyciszony', 'volume_offWyciszony'], lines: [`W tle · ${LONG_TITLE}`, 'W tle · wyciszony', 'W tle · wyciszony'], note: [] },
    unreadable: { chips: [], lines: [''], note: ['Nie widzę listy komputerów. Wybierz grę w Moonlight.'] },
  },
  en: {
    first: { chips: ['play_arrowIn game'], lines: ['Checking…', 'On', `Running: ${LONG_TITLE}`], note: [] },
    second: { chips: ['power_settings_newOff', 'link_offNot paired', 'play_arrowIn game'], lines: ['Not answering on the home network', 'Pair it in the Moonlight window', 'On'], note: [] },
    background: { chips: ['volume_offMuted', 'volume_offMuted', 'volume_offMuted'], lines: [`In the background · ${LONG_TITLE}`, 'In the background · muted', 'In the background · muted'], note: [] },
    unreadable: { chips: [], lines: [''], note: ['I cannot read the list of computers. Choose a game in Moonlight.'] },
  },
};

/** The fake `window.chrome.webview`: `ready` gets the first snapshot and the settings; `window.__host` sends one more message of the host. */
function bridgeScript(language: Language): string {
  const settings = { rev: 1, language, languageChoice: language, windowsLanguage: 'pl', clock: 'h24', autostart: { enabled: true, problem: null }, tiles: [], userName: 'Ola', remote: [] };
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
        window.__host('settings', ${JSON.stringify(settings)});
        window.__host('snapshot', ${JSON.stringify(PAGES[0].snapshot)});
      }, 0);
    },
  } };
})();`;
}

async function evaluate<T = any>(current: EdgeRun, expression: string): Promise<T> {
  const reply = await current.cdp.send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true }, { timeoutMs: SETTLE_LIMIT_MS + 10_000 });
  if (reply.exceptionDetails) throw new Error(`Runtime.evaluate threw in the page: ${reply.exceptionDetails.exception?.description?.slice(0, 300) ?? reply.exceptionDetails.text}`);
  return reply.result.value as T;
}

/** Waits until the selector gives an element, the fonts are `loaded` and no animation runs (the transitions of the focus). */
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

const press = (current: EdgeRun, kind: string, phase = 'press') =>
  evaluate(current, `window.__host('action', { kind: ${JSON.stringify(kind)}, phase: ${JSON.stringify(phase)}, source: 'keyboard', tsMono: 1 })`);

const textsOf = (current: EdgeRun, selector: string) =>
  evaluate<string[]>(current, `[...document.querySelectorAll(${JSON.stringify(selector)})].map((element) => element.textContent)`);

/** Each chip, line, name or note whose text does not fit its box, or whose box is not whole on the screen. Only the title of a game has an ellipsis. */
const CUT = `[...document.querySelectorAll('.tile .chip, .tile__line, .tile__titled-edge, .tile__name, .tile__host, .tiles-note')]
  .filter((element) => {
    const r = element.getBoundingClientRect();
    return element.scrollWidth > element.clientWidth + 1 || element.scrollHeight > element.clientHeight + 1
      || r.left < -0.5 || r.top < -0.5 || r.right > innerWidth + 0.5 || r.bottom > innerHeight + 0.5;
  })
  .map((element) => element.className + ': ' + element.textContent)`;

describe('L3 Shell: the tiles of the Moonlight computers in the built Shell', () => {
  it.each(['pl', 'en'] as const)('shows each state of a computer in %s at the three scales, and OK sends nothing (E03-REQ-02)', async (language) => {
    mkdirSync(SHOTS_DIR, { recursive: true });
    const root = mkdtempSync(join(tmpdir(), 'ms-l3-computers-'));
    roots.push(root);
    const current = await launchEdge({ tempRoot: root });
    run = current;
    await current.openShell({ dir: SHELL_DIR, bridge: bridgeScript(language) });
    await current.waitMessage((message) => message.type === 'ready');
    await settle(current, '.tile--focused');

    for (const page of PAGES) {
      const expected = EXPECTED[language][page.name];
      await evaluate(current, `window.__host('snapshot', ${JSON.stringify(page.snapshot)})`);
      for (const size of SCALES) {
        await current.cdp.send('Emulation.setDeviceMetricsOverride', { width: size.width, height: size.height, deviceScaleFactor: size.scale, mobile: false });
        await settle(current, '.tile--focused');
        expect(await evaluate(current, '[innerWidth, innerHeight, devicePixelRatio]')).toEqual([size.width, size.height, size.scale]);
        expect(await textsOf(current, '.tile__line'), page.name).toEqual(expected.lines);
        expect(await textsOf(current, '.tile .chip'), page.name).toEqual(expected.chips);
        expect(await textsOf(current, '.tiles-note'), page.name).toEqual(expected.note);
        expect(await evaluate(current, CUT), `${language} ${page.name} at ${size.scale}`).toEqual([]);
        if (page.name === 'first' || page.name === 'background') {
          expect(await evaluate(current, `((e) => e.scrollWidth > e.clientWidth)(document.querySelector('.tile__title'))`)).toBe(true);
        }

        const name = `${language}-${page.name}-${size.scale}`;
        const reply = await current.cdp.send('Page.captureScreenshot', { format: 'png' }, { timeoutMs: SETTLE_LIMIT_MS });
        const png = Buffer.from(reply.data as string, 'base64');
        writeFileSync(join(SHOTS_DIR, `${name}.png`), png);
        // The header chunk of a PNG: the width and the height are at bytes 16 and 20.
        expect([png.readUInt32BE(16), png.readUInt32BE(20)], name).toEqual([size.width * size.scale, size.height * size.scale]);
      }

      // OK and a long OK on a computer with no `moonlight` message: no Intent leaves the Shell and no menu opens.
      if (page.name !== 'unreadable') {
        await press(current, 'ok');
        await press(current, 'ok', 'long');
        await settle(current, '.tile--focused');
        expect(await textsOf(current, '.appmenu')).toEqual([]);
      }
    }

    // The host hears the screen of the Shell once after the first snapshot, and then only at a change (AD-26).
    const sent = () => current.messages.filter((message) => message.type !== 'ready').map((message) => [message.type, message.payload]);
    expect(sent()).toEqual([['viewChanged', { view: 'home', tab: 'game' }]]);

    await press(current, 'up');
    await press(current, 'up');
    await press(current, 'ok');
    await current.waitMessage((message) => message.type === 'viewChanged' && (message.payload as { view: string }).view === 'settings');
    expect(sent()).toEqual([
      ['viewChanged', { view: 'home', tab: 'game' }],
      ['viewChanged', { view: 'settings' }],
    ]);
  });
});
