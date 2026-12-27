// L3 (AD-19, "jedno kliknięcie na bramie profili"; backlog-65): `clickFirstProfile` of `tools/cdp.mjs` in a real headless Edge on the
// fixture of the profile gate, at the scales 1 and 1.5. Only the engine shows that the boxes of `DOM.getContentQuads`, the point of
// `DOM.getNodeForLocation` and the mouse use the same scale. The method runs in the mode `fixture` here, after its `Fetch.enable`;
// the real account is never touched. The file is checked by `tsc -p tsconfig.edge.json` (see harness.ts). Run by `npm run test:edge`.
//
// The page of the probe runs no page bundle. The harness injects one, and its idle cursor holds `pointer-events: none` on the whole page
// (`runtime/idle-cursor.ts`), so no point hits a tile. The case drops the sheets of the bundle and checks the hit before the click.
//
// Each scale has its own Edge and its own client from a fresh instance of the module: the right to the click is a state of the module,
// and the harness holds one instance for the whole file.
import { afterEach, expect, vi } from 'vitest';
import { selectPageTarget, type Cdp } from '../../../tools/cdp.mjs';
import { fixtureCase } from './fixture-cases';
import { launchEdge, type EdgeRun } from './harness';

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

    vi.resetModules();
    const fresh = await import('../../../tools/cdp.mjs');
    const targets = await (await fetch(`http://127.0.0.1:${run.port}/json/list`)).json();
    second = await fresh.Cdp.open(selectPageTarget(targets).webSocketDebuggerUrl!, 'fixture', {}, { timeoutMs: 15_000 });
    await second.send('Fetch.enable', { patterns: [{ urlPattern: '*' }] }, { timeoutMs: 15_000 });
    // On a client without the method the case fails here, on an assertion.
    expect(typeof second.clickFirstProfile, 'the client has the method clickFirstProfile').toBe('function');
    await second.clickFirstProfile();

    expect(await run.cdp.evaluate('window.__clicks'), `scale ${scale}`).toEqual([{ trusted: true, tile: 0 }]);
    await closeRun();
  }
});
