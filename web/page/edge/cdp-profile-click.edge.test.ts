// L3 (AD-19, "jedno kliknięcie na bramie profili"; backlog-65): `clickFirstProfile` of `tools/cdp.mjs` in a real headless Edge on the
// fixture of the profile gate, at the scales 1 and 1.5. Only the engine shows that the boxes of `DOM.getContentQuads`, the point of
// `DOM.getNodeForLocation` and the mouse use the same scale. The method runs in the mode `fixture` here, after its `Fetch.enable`;
// the real account is never touched. Two more cases: a scrolled gate, and the step `browse` of the capture through the gate. The file is checked by `tsc -p tsconfig.edge.json` (see harness.ts). Run by `npm run test:edge`.
//
// The page of the probe runs no page bundle. The harness injects one, and its idle cursor holds `pointer-events: none` on the whole page
// (`runtime/idle-cursor.ts`), so no point hits a tile. The case drops the sheets of the bundle and checks the hit before the click.
//
// Each scale has its own Edge and its own client from a fresh instance of the module: the right to the click is a state of the module,
// and the harness holds one instance for the whole file.
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { afterEach, expect, vi } from 'vitest';
import { selectPageTarget, type Cdp } from '../../../tools/cdp.mjs';
import { fixtureCase } from './fixture-cases';
import { fixtureSource, launchEdge, type EdgeRun } from './harness';

const TILE = '[data-uia^="profile-selector+tile-"]';

let run: EdgeRun | null = null;
let second: Cdp | null = null;

async function closeRun(): Promise<void> {
  const client = second;
  const current = run;
  second = null;
  run = null;
  client?.close();
  if (current !== null) await current.close();
}

afterEach(closeRun);

// Drops the sheets of the bundle, then records every `click` of the document before the page sees it: whether the browser made it, and the
// tile it hit (-1: no tile). `at` is the tile at the centre of the first one (-1: no tile).
const LISTEN = `(() => {
  document.adoptedStyleSheets = [];
  window.__clicks = [];
  document.addEventListener('click', (event) => {
    const tile = event.target.closest(${JSON.stringify(TILE)});
    window.__clicks.push({ trusted: event.isTrusted, tile: [...document.querySelectorAll(${JSON.stringify(TILE)})].indexOf(tile) });
  }, true);
  const box = document.querySelector(${JSON.stringify(TILE)}).getBoundingClientRect();
  const x = (box.left + box.right) / 2;
  const y = (box.top + box.bottom) / 2;
  const at = [...document.querySelectorAll(${JSON.stringify(TILE)})].indexOf(document.elementFromPoint(x, y)?.closest(${JSON.stringify(TILE)}));
  return { ratio: window.devicePixelRatio, at, y, top: box.top, bottom: box.bottom };
})()`;

// The client of the tools on the page of the run, from a fresh instance of the module, in the mode `fixture` after its gate.
async function openSecond(current: EdgeRun): Promise<Cdp> {
  vi.resetModules();
  const fresh = await import('../../../tools/cdp.mjs');
  const targets = await (await fetch(`http://127.0.0.1:${current.port}/json/list`)).json();
  const client = await fresh.Cdp.open(selectPageTarget(targets).webSocketDebuggerUrl!, 'fixture', {}, { timeoutMs: 15_000 });
  second = client;
  await client.send('Fetch.enable', { patterns: [{ urlPattern: '*' }] }, { timeoutMs: 15_000 });
  // On a client without the method the case fails here, on an assertion.
  expect(typeof client.clickFirstProfile, 'the client has the method clickFirstProfile').toBe('function');
  return client;
}

fixtureCase(['profiles.html'], 'clickFirstProfile clicks the first profile tile of the gate once, at the scales 1 and 1.5', async () => {
  for (const scale of [1, 1.5]) {
    run = await launchEdge();
    await run.cdp.send('Emulation.setDeviceMetricsOverride', { width: 0, height: 0, deviceScaleFactor: scale, mobile: false });
    await run.openFixture({ driver: 'netflix', file: 'profiles.html' });
    const page = await run.cdp.evaluate(LISTEN);
    expect(page.ratio).toBe(scale);
    expect(page.at, 'the first tile is at its own centre').toBe(0);
    // The case can tell a wrong scale: a point 1.5 times too far or too near is outside the row of the tiles.
    expect(page.y * 1.5).toBeGreaterThan(page.bottom);
    expect(page.y / 1.5).toBeLessThan(page.top);

    const client = await openSecond(run);
    await client.clickFirstProfile();

    expect(await run.cdp.evaluate('window.__clicks'), `scale ${scale}`).toEqual([{ trusted: true, tile: 0 }]);
    await closeRun();
  }
});

// `DOM.getNodeForLocation` counts its point from the start of the document, while the boxes and the mouse count from the window. On a gate
// that is scrolled by more than a tile, point 5 of AD-19 therefore reads another place, and the method refuses (`no-target` when no node is
// there, `moved` when another one is, or when the page scrolls between the two reads). A smaller scroll is DW-NEW-backlog-65-3.
fixtureCase(['profiles.html'], 'clickFirstProfile refuses a gate that is scrolled by more than a tile, with no click', async () => {
  run = await launchEdge();
  const spacer = '<div style="height: 3000px"></div>';
  await run.openFixture({ driver: 'netflix', file: 'profiles.html', edit: (html) => html.replace('<body>', `<body>${spacer}`).replace('</body>', `${spacer}</body>`) });
  const scrolled = await run.cdp.evaluate(`(() => { document.querySelector(${JSON.stringify(TILE)}).scrollIntoView({ block: 'center' }); return window.scrollY; })()`);
  expect(scrolled).toBeGreaterThan(1000);
  const page = await run.cdp.evaluate(LISTEN);
  expect(page.at, 'the first tile is at its own centre in the window').toBe(0);

  const client = await openSecond(run);
  await expect(client.clickFirstProfile()).rejects.toMatchObject({ word: expect.stringMatching(/^(no-target|moved)$/), clicks: 0 });
  expect(await run.cdp.evaluate('window.__clicks')).toEqual([]);
});

// The whole step `browse` of the capture on a real page: the reads before the click, the click, and the reads of the page that the click
// makes. The page changes its address and its content with no load, as a page application does. The seam `open` gives the client in the
// mode `fixture` (`account-read` does not run in headless Edge) and answers `Page.navigate` with the load event of the page that is open.
fixtureCase(
  ['profiles.html'],
  'the capture goes through the gate in a real Edge: one click, profiles.html is the gate and browse.html the page after it',
  async () => {
    run = await launchEdge();
    await run.openFixture({ driver: 'netflix', file: 'profiles.html', url: 'https://www.netflix.com/ProfilesGate' });
    await run.cdp.evaluate(LISTEN);
    const browse = readFileSync(join(fixtureSource('netflix').dir, 'browse.html'), 'utf8');
    await run.cdp.evaluate(`document.querySelector(${JSON.stringify(TILE)}).addEventListener('click', () => setTimeout(() => {
      history.replaceState(null, '', '/browse');
      document.body.innerHTML = new DOMParser().parseFromString(${JSON.stringify(browse)}, 'text/html').body.innerHTML;
    }, 300))`);

    const client = await openSecond(run);
    const { capture } = await import('../../../tools/drift-probe-capture.mjs');
    const loaded: Array<(params: object) => void> = [];
    const navigated: string[] = [];
    const cdp = {
      get violation() {
        return client.violation;
      },
      get closeCode() {
        return client.closeCode;
      },
      on(method: string, fn: (params: any, sessionId?: string) => void) {
        if (method === 'Page.loadEventFired') loaded.push(fn);
        client.on(method, fn);
      },
      async send(method: string, params?: { url?: string }, options?: object) {
        if (method !== 'Page.navigate') return client.send(method, params, options);
        navigated.push(params!.url!);
        for (const fn of loaded) fn({});
        return {};
      },
      clickFirstProfile: () => client.clickFirstProfile(),
    };
    const result = await capture({
      plan: { steps: [{ screen: 'browse', file: 'browse.html', path: '/browse' }], allowedPaths: ['/browse', '/ProfilesGate'], dropped: [] },
      source: run.runDir,
      root: join(run.runDir, 'dump'),
      open: async () => ({ cdp, profileDir: run!.profileDir, port: run!.port, close: async () => true }),
      limits: { screen: 10_000, poll: 100, gate: 200 },
    });

    expect(result).toMatchObject({ result: 'captured', reason: null, gate: { seen: true, clicks: 1, word: null } });
    expect(result.screens).toMatchObject([{ screen: 'browse', page: 'ok', settled: true }]);
    expect(navigated).toEqual(['https://www.netflix.com/browse']);
    expect(await run.cdp.evaluate('window.__clicks')).toEqual([{ trusted: true, tile: 0 }]);
    const saved = (name: string): string => readFileSync(join(result.dumpDir!, name), 'utf8');
    expect(saved('profiles.html')).toContain('profile-gate-screen');
    expect(saved('browse.html')).toContain('nav-home');
    expect(saved('browse.html')).not.toContain('profile-gate-screen');
  },
  { reads: ['browse.html'] },
);
