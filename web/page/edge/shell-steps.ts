// The steps of the L3 cases of the built Shell that the settings screens and the program list share: the state that the fake host gives, the
// Actions of the remote, the clicks and the screenshots. Importing the module closes the Edge of a case after it.
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { crc32, deflateSync } from 'node:zlib';
import { afterEach, expect } from 'vitest';
import { BINDING_NAME, SHELL_DIR, launchEdge, type EdgeRun } from './harness';

export const SHOTS_DIR = fileURLToPath(new URL('../../../artifacts/l3-settings/', import.meta.url));
/** The upper limit, in the page, for the fonts and the animations. */
const SETTLE_LIMIT_MS = 15_000;

/** The window in CSS pixels and its scale: the two last ones are a 4K screen at 150% and at 300%. */
export const SCALES = [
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

export type Language = 'pl' | 'en';

export const app = (appId: string, category: string, state: string, type: string, title: string) => ({
  appId,
  category,
  state,
  title,
  icon: null,
  type,
  contentTitle: null,
  unavailableReason: null,
  computer: null,
  otherGameTitle: null,
  pinnedGame: null,
});

export const APPS = [
  app('netflix', 'video', 'background', 'web', 'Netflix'),
  app('plex', 'video', 'notRunning', 'native', 'Plex'),
  app('moonlight', 'game', 'failed', 'moonlight', 'Moonlight'),
];

export const snapshot = (rev: number, extra: object = {}) => ({
  rev,
  screen: 'placeholder',
  configErrors: [],
  focusRequest: { target: 'default', seq: 1 },
  shellOsk: false,
  update: { available: true, version: '1.4.0', phase: 'idle' },
  userName: 'Ola',
  computersUnreadable: false,
  configRecovery: null,
  apps: APPS,
  ...extra,
});

export const tile = (appId: string, category: string, kind: string, title: string, hidden = false) => ({ appId, category, kind, title, hidden, url: null, own: false, programName: null, elevated: false });

export const TILES = [
  tile('netflix', 'video', 'service', 'Netflix'),
  tile('plex', 'video', 'program', 'Plex'),
  tile('radio', 'audio', 'program', 'Radio', true),
  tile('moonlight', 'game', 'moonlightApp', 'Moonlight'),
  tile('pc', 'game', 'moonlightGame', 'SALON-PC'),
];

/** The eight functions of the remote; Home and Keyboard are learned. */
export const REMOTE = ['ok', 'back', 'home', 'keyboard', 'up', 'down', 'left', 'right'].map((fn) => ({ function: fn, learned: fn === 'home' || fn === 'keyboard' }));

export const settings = (rev: number, language: Language, tiles: object[] = TILES, userName = 'Ola', extra: object = {}) => ({
  rev,
  language,
  languageChoice: language,
  windowsLanguage: 'pl',
  clock: 'h24',
  autostart: { enabled: true, problem: null },
  tiles,
  userName,
  remote: REMOTE,
  ...extra,
});

/** The fake `window.chrome.webview`: `ready` gets the snapshot and the settings; `window.__host` sends one more message of the host. */
export function bridgeScript(language: Language, tiles?: object[], extra?: object): string {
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

// --- the images -----------------------------------------------------------------------------------------------------------------------------

/** A PNG of `width`×`height`; `colorAt` gives the opaque colour of a pixel, or `null` for a clear one. */
export function png(width: number, height: number, colorAt: (x: number, y: number) => readonly [number, number, number] | null): Buffer {
  const rows = Buffer.alloc(height * (width * 4 + 1));
  for (let y = 0; y < height; y++) {
    for (let x = 0; x < width; x++) {
      const colour = colorAt(x, y);
      if (colour !== null) rows.set([...colour, 255], y * (width * 4 + 1) + 1 + x * 4);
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
  header.writeUInt32BE(width, 0);
  header.writeUInt32BE(height, 4);
  header.set([8, 6, 0, 0, 0], 8);
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', header), chunk('IDAT', deflateSync(rows)), chunk('IEND', Buffer.alloc(0))]);
}

// --- the page -------------------------------------------------------------------------------------------------------------------------------

export async function evaluate<T = any>(current: EdgeRun, expression: string): Promise<T> {
  const reply = await current.cdp.send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true }, { timeoutMs: SETTLE_LIMIT_MS + 10_000 });
  if (reply.exceptionDetails) throw new Error(`Runtime.evaluate threw in the page: ${reply.exceptionDetails.exception?.description?.slice(0, 300) ?? reply.exceptionDetails.text}`);
  return reply.result.value as T;
}

/** Waits until the selector gives an element, the fonts are `loaded` and no animation runs (the transitions of the focus and of the list). */
export async function settle(current: EdgeRun, selector: string): Promise<void> {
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

export async function open(language: Language, tiles?: object[], extra?: object, images?: Readonly<Record<string, Buffer>>): Promise<EdgeRun> {
  const root = mkdtempSync(join(tmpdir(), 'ms-l3-settings-'));
  roots.push(root);
  const current = await launchEdge({ tempRoot: root });
  run = current;
  await current.openShell({ dir: SHELL_DIR, bridge: bridgeScript(language, tiles, extra), images });
  await current.waitMessage((message) => message.type === 'ready');
  await settle(current, '.tile--focused');
  return current;
}

/** One Action of the remote, then the state that must follow. */
export async function press(current: EdgeRun, kind: string, expected: string): Promise<void> {
  await evaluate(current, `window.__host('action', { kind: ${JSON.stringify(kind)}, phase: 'press', source: 'keyboard', tsMono: 1 })`);
  await settle(current, expected);
}

/** A left click at the centre of the element: a DOM event on the element that is on top at that point. */
export function clickScript(selector: string, event = 'click'): string {
  return `(() => {
  const found = document.querySelector(${JSON.stringify(selector)});
  if (!found) return null;
  const box = found.getBoundingClientRect();
  const top = document.elementFromPoint(box.left + box.width / 2, box.top + box.height / 2);
  top.dispatchEvent(new MouseEvent(${JSON.stringify(event)}, { bubbles: true, cancelable: true, button: ${event === 'click' ? 0 : 2} }));
  return { onElement: found.contains(top), top: top.className };
})()`;
}

export async function click(current: EdgeRun, selector: string, expected: string): Promise<void> {
  expect(await evaluate(current, clickScript(selector)), selector).toMatchObject({ onElement: true });
  await settle(current, expected);
}

/** The elements that must lie whole on the screen, as `selector: box` for each one that does not. */
export const OUTSIDE = `[...document.querySelectorAll('.header, .clock, .settings-button, .update-button, .tab, .section, .pane, .setting-row--focused, .text-field, .form-button, .pane-note, .page-status, .dialog, .settings-status')]
  .filter((element) => { const r = element.getBoundingClientRect(); return r.left < -0.5 || r.top < -0.5 || r.right > innerWidth + 0.5 || r.bottom > innerHeight + 0.5; })
  .map((element) => element.className + ': ' + JSON.stringify(element.getBoundingClientRect()))`;

/** Saves the screenshot of the page and checks its size: the window times the scale. */
export async function shoot(current: EdgeRun, name: string, size: (typeof SCALES)[number], dir: string = SHOTS_DIR): Promise<void> {
  expect(await evaluate(current, OUTSIDE), name).toEqual([]);
  const reply = await current.cdp.send('Page.captureScreenshot', { format: 'png' }, { timeoutMs: SETTLE_LIMIT_MS });
  const png = Buffer.from(reply.data as string, 'base64');
  writeFileSync(join(dir, `${name}.png`), png);
  // The header chunk of a PNG: the width and the height are at bytes 16 and 20.
  expect([png.readUInt32BE(16), png.readUInt32BE(20)], name).toEqual([size.width * size.scale, size.height * size.scale]);
}

/** One more message of the host. */
export const host = (current: EdgeRun, type: string, payload: object) => evaluate(current, `window.__host(${JSON.stringify(type)}, ${JSON.stringify(payload)})`);

/** The messages of the Shell after `ready`, without their envelope. `viewChanged` is no Intent of the user: shell-computers.edge.test.ts checks it. */
export const sentOf = (current: EdgeRun) => current.messages.filter((message) => message.type !== 'ready' && message.type !== 'viewChanged').map((message) => ({ type: message.type, payload: message.payload }));

export const textsOf = (current: EdgeRun, selector: string) =>
  evaluate<string[]>(current, `[...document.querySelectorAll(${JSON.stringify(selector)})].map((element) => element.textContent)`);
