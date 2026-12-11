// The helpers that the L3 cases of the Netflix driver share (AD-19, ticket 4.15): the folder of the fixtures, the list of their screens, the
// address of a page and of the sheet, the checks of the ring, one key and the wait for the ring. Each helper has the same body in every
// case file that took it; a helper that differs in one file (a stand-in of the service, a start with other options) stays in that file.
// The file is not a test file (`vitest.edge.config.ts` takes `**/*.edge.test.ts`) and is checked by `tsc -p tsconfig.edge.json`, like the whole folder (see harness.ts).
// It holds no state of a run: the run, its roots and the `afterEach` stay in each case file.
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { expect } from 'vitest';
import { LAYOUT_PATH, type EdgeRun } from './harness';
import { act, ringInWindow, ringState, type RingProbe, type RingState } from './page-steps';

export const FIXTURES_DIR = fileURLToPath(new URL('../drivers/netflix/fixtures/', import.meta.url));
const MANIFEST_FILE = join(FIXTURES_DIR, '..', 'manifest.json');

// The selector of a card in a row (`web/page/drivers/netflix/driver.ts`).
export const CARD = 'a[data-uia$="-card"]';
// The limit of the wait for a ring that the runtime sets on a tick (ms of the page).
const RING_LIMIT_MS = 10_000;

// The screen that the list `fixtures/screens.json` gives for the file: the driver has to report the same.
export function listedScreen(file: string): string {
  const list = JSON.parse(readFileSync(join(FIXTURES_DIR, 'screens.json'), 'utf8')) as Array<{ file: string; screen: string }>;
  const entry = list.find((item) => item.file === file);
  if (entry === undefined) throw new Error(`no entry for ${file} in screens.json`);
  return entry.screen;
}

export function startUrl(): string {
  return (JSON.parse(readFileSync(MANIFEST_FILE, 'utf8')) as { startUrl: string }).startUrl;
}

/** The address of a page of the service under the origin of the fixtures. */
export function pageUrl(path: string): string {
  return new URL(path, startUrl()).href;
}

/** The address of the sheet `fixtures/layout.css` under the origin of the fixtures (a function: the manifest is read when a case asks). */
export function layoutUrl(): string {
  return pageUrl(LAYOUT_PATH);
}

/** The first `screen` message of the document: its payload. */
export async function screenOf(current: EdgeRun): Promise<{ name: string; root: boolean }> {
  return (await current.waitMessage((message) => message.type === 'screen')).payload as { name: string; root: boolean };
}

export function describeRing(ring: RingState): string {
  return JSON.stringify(ring);
}

/** The rule of every case: one ring, on the kind of element the case names, in the window, with no sideways scroll. */
export function expectRing(ring: RingState, kind: string): void {
  expect(ring.count, `the ring is not on one element: ${describeRing(ring)}`).toBe(1);
  expect(ring.matches[kind], `the ring is not on a ${kind}: ${describeRing(ring)}`).toBe(true);
  expect(ringInWindow(ring), `the ring is not in the window: ${describeRing(ring)}`).toBe(true);
  // The rows clip their track (layout.css), so putting the ring in view never scrolls the document sideways.
  expect(ring.scrollX, `the document scrolled sideways: ${describeRing(ring)}`).toBe(0);
}

/** `expect` on a key: the page answers `handled` and reports the target. */
export async function key(current: EdgeRun, name: string, probe: RingProbe): Promise<{ target: string | undefined; ring: RingState }> {
  const step = await act(current, name, probe);
  expect(step.result, `deliver of ${name}`).toBe('handled');
  return { target: step.target, ring: step.ring };
}

/**
 * The ring of a prompt, an overlay or a panel appears on a tick of the runtime after the screen, not at the `screen` message: waits in the page until an element has the
 * inline ring or the limit of the page is over, then reads it. The wait is for a state, never for a fixed time (DW-463).
 */
export async function ringWhenSet(current: EdgeRun, probe: RingProbe): Promise<RingState> {
  const reply = await current.cdp.send(
    'Runtime.evaluate',
    {
      expression: `new Promise((done) => {
        const limit = performance.now() + ${RING_LIMIT_MS};
        const look = () => {
          const rings = [...document.querySelectorAll('*')].filter((element) => element.style.getPropertyValue('box-shadow') !== '');
          if (rings.length > 0 || performance.now() > limit) done(rings.length);
          else requestAnimationFrame(look);
        };
        look();
      })`,
      awaitPromise: true,
      returnByValue: true,
    },
    { timeoutMs: RING_LIMIT_MS + 5_000 },
  );
  if (reply.exceptionDetails) throw new Error(`the wait for the ring failed: ${reply.exceptionDetails.exception?.description?.slice(0, 200) ?? reply.exceptionDetails.text}`);
  return ringState(current, probe);
}

/** The number of the elements of the document that match `selector`: the upper limit of a walk. */
export async function countOf(current: EdgeRun, selector: string): Promise<number> {
  return (await current.cdp.evaluate(`document.querySelectorAll(${JSON.stringify(selector)}).length`)) as number;
}

/** The count of the clicks on the target of the stand-in (`window.__l3Clicks[name]`). */
export async function clicksOn(current: EdgeRun, name: string): Promise<number> {
  return (await current.cdp.evaluate(`(window.__l3Clicks || {})[${JSON.stringify(name)}] || 0`)) as number;
}
