// L3 tracer (AD-19, ticket 4.4): the bundle of the page and the Netflix driver in a real headless Edge, on a cleaned fixture, through the
// transport of the host. The file is outside `tsc` (see harness.ts). Run by `npm run test:edge`. A missing `msedge.exe`, `runtime.js` or
// `host-literals.json` fails these tests; none of them skips.
//
// What the tracer asserts is the contract of the page and not the content of a fixture (AD-19, "what L3 does not check"): the screen that the
// driver reports, the result of `deliver`, the ring on a visible card of a row. No title, no count of cards, no `navigator.webdriver`.
// Every suite and case that stands on fixture files is made by `fixtureSuite` and `fixtureCase` (ticket 4.5): a case names its files in the
// report, and with `MS_FIXTURE_DIR` a suite or a case is made only for a folder that holds all of its files.
import { cpSync, existsSync, mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { basename, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { afterEach, describe, expect, it } from 'vitest';
import { fixtureCase, fixtureSuite } from './fixture-cases';
import { fixtureSource, launchEdge, readHostLiterals, type EdgeRun } from './harness';

const FIXTURES_DIR = fileURLToPath(new URL('../drivers/netflix/fixtures/', import.meta.url));
const CARD = '[data-uia^="carousel-row-section"] a[data-uia$="-card"]';

let run: EdgeRun | null = null;
const roots: string[] = [];

function newRoot(): string {
  const root = mkdtempSync(join(tmpdir(), 'ms-l3-root-'));
  roots.push(root);
  return root;
}

afterEach(async () => {
  const current = run;
  run = null;
  try {
    if (current !== null) await current.close();
  } finally {
    for (const root of roots.splice(0)) rmSync(root, { recursive: true, force: true });
  }
});

interface RingElement {
  count: number;
  matchesCard: boolean;
  width: number;
  height: number;
  left: number;
  right: number;
  innerWidth: number;
  visibility: string;
}

// The elements whose inline `box-shadow` is not empty: the ring of the focus (`focus.ts`) is an inline style, with no new node.
const RING_PROBE = `(() => {
  const rings = [...document.querySelectorAll('*')].filter((element) => element.style.getPropertyValue('box-shadow') !== '');
  const element = rings.length === 1 ? rings[0] : null;
  const box = element === null ? { width: 0, height: 0, left: 0, right: 0 } : element.getBoundingClientRect();
  return {
    count: rings.length,
    matchesCard: element !== null && element.matches(${JSON.stringify(CARD)}),
    width: box.width,
    height: box.height,
    left: box.left,
    right: box.right,
    innerWidth: window.innerWidth,
    visibility: element === null ? '' : getComputedStyle(element).visibility,
  };
})()`;

/** The rule of the tracer: one ring, on a card of a row, in the window and not hidden. */
function ringIsOnVisibleCard(ring: RingElement): boolean {
  return ring.count === 1 && ring.matchesCard && ring.width > 0 && ring.height > 0 && ring.left >= 0 && ring.right <= ring.innerWidth && ring.visibility !== 'hidden';
}

/** Opens `browse.html`, waits for the screen, sends `right` like the host and reads the ring after the answer of the page. */
async function observeBrowseRing(current: EdgeRun, fixturesDir?: string) {
  await current.openFixture({ driver: 'netflix', file: 'browse.html', fixturesDir });
  const hello = await current.waitMessage((message) => message.type === 'hello');
  const screen = await current.waitMessage((message) => message.type === 'screen');
  const { id, result } = await current.sendAction('right');
  const answer = await current.waitMessage((message) => message.type === 'actionResult' && message.id === id);
  await current.settle();
  const ring = (await current.cdp.evaluate(RING_PROBE)) as RingElement;
  return { hello, screen: screen.payload, deliverResult: result, actionId: id, answerId: answer.id, target: answer.payload?.target, ring, visible: ringIsOnVisibleCard(ring) };
}

// The screen that the list `fixtures/screens.json` gives for `browse.html`: the driver has to report the same.
function listedScreen(file: string): string {
  const list = JSON.parse(readFileSync(join(FIXTURES_DIR, 'screens.json'), 'utf8')) as Array<{ file: string; screen: string }>;
  const entry = list.find((item) => item.file === file);
  if (entry === undefined) throw new Error(`no entry for ${file} in screens.json`);
  return entry.screen;
}

fixtureSuite(['browse.html'], 'L3 tracer: the bundle and the Netflix driver on browse.html', () => {
  fixtureCase(['browse.html'], 'reports the screen browse, answers the action and puts the ring on a visible card', async () => {
    run = await launchEdge({ tempRoot: newRoot() });
    const seen = await observeBrowseRing(run);

    const manifest = JSON.parse(readFileSync(join(FIXTURES_DIR, '..', 'manifest.json'), 'utf8')) as { service: string; driverVersion: string };
    expect(seen.hello.payload).toMatchObject({ service: manifest.service, driverVersion: manifest.driverVersion });
    expect(seen.screen).toMatchObject({ name: listedScreen('browse.html') });
    expect(seen.screen.name).toBe('browse');
    expect(seen.deliverResult).toBe('handled');
    expect(seen.answerId).toBe(seen.actionId);
    expect(seen.ring.count).toBe(1);
    expect(seen.ring, JSON.stringify(seen.ring)).toMatchObject({ matchesCard: true });
    expect(seen.visible, JSON.stringify(seen.ring)).toBe(true);

    // The sheet came through `Fetch` from the folder of the fixtures, and nothing went wrong in the handlers of the harness.
    const sheet = run.requests.filter((request) => request.url === 'https://www.netflix.com/__ms-l3/layout.css');
    expect(sheet.map((request) => [request.resourceType, request.decision])).toEqual([['Stylesheet', 'fulfill']]);
    expect(run.errors).toEqual([]);
  });

  fixtureCase(['browse.html'], 'is red without the sheet: the cards have no width, so the same rule finds no ring on a visible card', async () => {
    const root = newRoot();
    const withoutSheet = join(root, 'fixtures');
    cpSync(fixtureSource('netflix').dir, withoutSheet, { recursive: true, filter: (source) => basename(source) !== 'layout.css' });
    run = await launchEdge({ tempRoot: newRoot() });
    const seen = await observeBrowseRing(run, withoutSheet);

    // The driver still works on the structure: the screen and the answer do not depend on the size of anything.
    expect(seen.screen).toMatchObject({ name: 'browse' });
    expect(seen.deliverResult).toBe('handled');
    expect(seen.visible, JSON.stringify(seen.ring)).toBe(false);
    const sheet = run.requests.filter((request) => request.url === 'https://www.netflix.com/__ms-l3/layout.css');
    expect(sheet.map((request) => [request.resourceType, request.decision])).toEqual([['Stylesheet', 'fail']]);
    expect(run.errors).toEqual([]);
  });
});

fixtureSuite(['browse.html', 'browse-progress-row.html'], 'L3 tracer: a second fixture in one run', () => {
  fixtureCase(['browse.html', 'browse-progress-row.html'], 'starts the runtime once in the second document: one handler answers, and the answer is `handled`', async () => {
    run = await launchEdge({ tempRoot: newRoot() });
    await run.openFixture({ driver: 'netflix', file: 'browse.html' });
    await run.waitMessage((message) => message.type === 'hello');
    // The second document is another fixture. The script of the first open is removed, so the bundle is not injected twice.
    await run.openFixture({ driver: 'netflix', file: 'browse-progress-row.html' });
    await run.waitMessage((message) => message.type === 'hello' && run!.messages.filter((other) => other.type === 'hello').length === 2);
    // A doubled runtime would have two listeners of the transport; the second one would answer `duplicate` for the id of the first.
    const { id, result } = await run.sendAction('right');
    expect(result).toBe('handled');
    const answers = await run.waitMessage((message) => message.type === 'actionResult' && message.id === id);
    await run.settle();
    expect(answers.payload).toMatchObject({ target: expect.any(String) });
    expect(run.messages.filter((message) => message.type === 'actionResult' && message.id === id)).toHaveLength(1);
    expect(run.errors).toEqual([]);
  });
});

fixtureSuite(['browse.html'], 'L3 tracer: the trusted keys of the page', () => {
  fixtureCase(['browse.html'], 'sends input only for the keys of the host list', async () => {
    const { trustedPageKeys } = readHostLiterals();
    run = await launchEdge({ tempRoot: newRoot() });
    await run.openFixture({ driver: 'netflix' });
    await run.waitMessage((message) => message.type === 'hello');
    // The page records the `code` of every key event it gets. The runtime swallows the navigation keys on the body (`raw-keys.ts`) and lets
    // them pass over a text field, so the search field has the focus: a key that reaches the page then shows in the list.
    await run.cdp.evaluate(`(() => { window.__l3Keys = []; window.__l3Ups = []; window.addEventListener('keydown', (event) => window.__l3Keys.push(event.code), true); window.addEventListener('keyup', (event) => window.__l3Ups.push(event.code), true); document.querySelector('input').focus(); return true; })()`);
    // The stimulus is the call of the binding that the page makes: the page never asks for a key outside its list, so a test has to.
    const press = (key: string) => run!.cdp.evaluate(`window.__msBridge(${JSON.stringify(JSON.stringify({ v: 1, type: 'trustedKey', id: null, payload: { key } }))}), true`);

    await press('Backspace');
    await press('constructor');
    await run.waitMessage((message) => message.type === 'trustedKey' && message.payload?.key === 'constructor');
    await run.settle();
    expect(run.rejectedKeys).toEqual(['Backspace', 'constructor']);
    expect(run.dispatchedKeys).toEqual([]);
    expect(await run.cdp.evaluate('window.__l3Keys')).toEqual([]);

    await press('Space');
    await run.waitMessage((message) => message.type === 'trustedKey' && message.payload?.key === 'Space');
    await run.settle();
    expect(run.dispatchedKeys).toEqual([trustedPageKeys['Space']!.keyDown, trustedPageKeys['Space']!.keyUp]);
    expect(run.rejectedKeys).toEqual(['Backspace', 'constructor']);
    // The key event reaches the page: wait for it in the page, with a limit, not for a clock.
    const reply = await run.cdp.send('Runtime.evaluate', {
      expression: `new Promise((done, fail) => {
        const check = () => { if (window.__l3Keys.includes('Space')) { done(window.__l3Keys); return true; } return false; };
        if (check()) return;
        const timer = setTimeout(() => fail(new Error('no keydown in 15 s')), 15000);
        window.addEventListener('keydown', () => { if (check()) clearTimeout(timer); });
      })`,
      awaitPromise: true,
      returnByValue: true,
    });
    expect(reply.exceptionDetails).toBeUndefined();
    expect(reply.result.value).toEqual(['Space']);
    // The `keyUp` goes after the `keyDown` (settled above), so the page has both events of the pair.
    expect(await run.cdp.evaluate('window.__l3Ups')).toEqual(['Space']);
    expect(run.errors).toEqual([]);
  });
});

// No Edge and no `meta`: it keeps the file from ending with no case at all when a fresh dump holds none of the files above (a file with no
// case fails in Vitest), and it checks that the folder of the run is the one that the variable names.
describe('L3 fixtures: the folder of the run', () => {
  it('has a folder, and it is the folder of MS_FIXTURE_DIR when the variable is set', () => {
    const source = fixtureSource('netflix');
    const variable = (process.env['MS_FIXTURE_DIR'] ?? '').trim();
    expect(existsSync(source.dir), source.dir).toBe(true);
    expect(source.fromEnv).toBe(variable !== '');
    expect(source.dir).toBe(variable === '' ? resolve(FIXTURES_DIR) : resolve(variable));
  });
});
