// L3 case of the unavailable tiles of the BUILT Shell (ticket 2.5, AD-19, AD-31): the bundle of `web/shell/dist` (`npm run build:shell`) in a real headless
// Edge, with no host, no app, no window and no account. A fake `window.chrome.webview` gives the Shell a `snapshot` with three unavailable tiles: a program
// that is missing, a missing Edge and an app type without a host (no reason).
//
// The case saves a screenshot in `pl` and `en` at three scales to `artifacts/l3-tiles/` (E02-REQ-22): a TV of 1080p at 100%, and a TV of 4K at 150% and 300%
// of Windows. It checks the texts, that no chip or line is cut, and that OK sends nothing to the host (E02-REQ-19).
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { afterEach, describe, expect, it } from 'vitest';
import { BINDING_NAME, SHELL_DIR, launchEdge, type EdgeRun } from './harness';

const SHOTS_DIR = fileURLToPath(new URL('../../../artifacts/l3-tiles/', import.meta.url));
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

const app = (appId: string, type: string, title: string, unavailableReason: string | null) => ({
  appId,
  category: 'video',
  state: 'unavailable',
  title,
  icon: null,
  type,
  contentTitle: null,
  unavailableReason,
  computer: null,
  otherGameTitle: null,
  pinnedGame: null,
});

const APPS = [app('plex', 'native', 'Plex', 'programMissing'), app('netflix', 'web', 'Netflix', 'edgeMissing'), app('moonlight', 'moonlight', 'Moonlight', null)];

const SNAPSHOT = {
  rev: 1,
  screen: 'placeholder',
  configErrors: [],
  apps: APPS,
  focusRequest: { target: 'default', seq: 1 },
  shellOsk: false,
  update: { available: false, version: null, phase: 'idle' },
  userName: 'Ola',
  computersUnreadable: false,
  configRecovery: null,
};

const EXPECTED: Record<Language, { chip: string; lines: string[] }> = {
  pl: { chip: 'Niedostępne', lines: ['Nie ma tego programu', 'Zainstaluj Microsoft Edge', 'Jeszcze nie w tej wersji'] },
  en: { chip: 'Unavailable', lines: ['This app is not installed', 'Install Microsoft Edge', 'Jeszcze nie w tej wersji'] },
};

/** The fake `window.chrome.webview`: `ready` gets the snapshot and the settings; `window.__host` sends one more message of the host. */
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
        window.__host('snapshot', ${JSON.stringify(SNAPSHOT)});
        window.__host('settings', ${JSON.stringify(settings)});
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

/** Each chip, line and name whose text does not fit its box, or whose box is not whole on the screen. */
const CUT = `[...document.querySelectorAll('.tile .chip, .tile__line, .tile__name')]
  .filter((element) => {
    const r = element.getBoundingClientRect();
    return element.scrollWidth > element.clientWidth + 1 || element.scrollHeight > element.clientHeight + 1
      || r.left < -0.5 || r.top < -0.5 || r.right > innerWidth + 0.5 || r.bottom > innerHeight + 0.5;
  })
  .map((element) => element.className + ': ' + element.textContent)`;

describe('L3 Shell: the unavailable tiles in the built Shell', () => {
  it.each(['pl', 'en'] as const)('says what each tile misses in %s at the three scales, and OK sends nothing (E02-REQ-19, E02-REQ-22)', async (language) => {
    mkdirSync(SHOTS_DIR, { recursive: true });
    const root = mkdtempSync(join(tmpdir(), 'ms-l3-tiles-'));
    roots.push(root);
    const current = await launchEdge({ tempRoot: root });
    run = current;
    await current.openShell({ dir: SHELL_DIR, bridge: bridgeScript(language) });
    await current.waitMessage((message) => message.type === 'ready');
    await settle(current, '.tile--focused');

    const expected = EXPECTED[language];
    for (const size of SCALES) {
      await current.cdp.send('Emulation.setDeviceMetricsOverride', { width: size.width, height: size.height, deviceScaleFactor: size.scale, mobile: false });
      await settle(current, '.tile--focused');
      expect(await evaluate(current, '[innerWidth, innerHeight, devicePixelRatio]')).toEqual([size.width, size.height, size.scale]);
      expect(await textsOf(current, '.tile__line')).toEqual(expected.lines);
      expect(await textsOf(current, '.tile .chip')).toEqual(APPS.map(() => `block${expected.chip}`));
      expect(await evaluate(current, CUT), `${language} at ${size.scale}`).toEqual([]);

      const name = `${language}-unavailable-${size.scale}`;
      const reply = await current.cdp.send('Page.captureScreenshot', { format: 'png' }, { timeoutMs: SETTLE_LIMIT_MS });
      const png = Buffer.from(reply.data as string, 'base64');
      writeFileSync(join(SHOTS_DIR, `${name}.png`), png);
      // The header chunk of a PNG: the width and the height are at bytes 16 and 20.
      expect([png.readUInt32BE(16), png.readUInt32BE(20)], name).toEqual([size.width * size.scale, size.height * size.scale]);
    }

    // OK and a long OK on each of the three tiles: no Intent leaves the Shell and no menu opens.
    for (const [index, tile] of APPS.entries()) {
      if (index > 0) await press(current, 'right');
      await settle(current, '.tile--focused');
      expect(await textsOf(current, '.tile--focused .tile__name')).toEqual([tile.title]);
      await press(current, 'ok');
      await press(current, 'ok', 'long');
      await settle(current, '.tile--focused');
      expect(await textsOf(current, '.appmenu')).toEqual([]);
    }

    expect(current.messages.filter((message) => message.type !== 'ready' && message.type !== 'viewChanged')).toEqual([]);
  });
});
