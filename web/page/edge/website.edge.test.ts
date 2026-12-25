// L3 (AD-19, AD-31): the browser of an own website tile in a real headless Edge. No binding and no script; the pages are
// text of this file under https://site.l3.invalid. The test sends only the CDP methods of a website tile (`website.methods`
// of host-literals.json), besides the request gate of the harness and its reads with `Runtime.evaluate`.
import { afterEach, describe, expect, it, vi } from 'vitest';
import { launchEdge, readHostLiterals, SITE_ORIGIN, type EdgeRun } from './harness';

// The page tries everything that a driver page could send to the host, at load.
const HOSTILE = `<script>
window.__attempts = [];
for (const [type, payload] of [['trustedKey', { key: 'Space' }], ['playback', { playing: true }], ['action', { key: 'ok' }], ['hello', {}]]) {
  try {
    window.__msBridge(JSON.stringify({ v: 1, type, id: null, payload }));
    window.__attempts.push('sent ' + type);
  } catch (error) {
    window.__attempts.push('failed ' + type);
  }
}
</script>`;

const PAGES = {
  '/a': `<!doctype html><title>A</title><body><h1>first</h1>${HOSTILE}</body>`,
  '/b': `<!doctype html><title>B</title><body><h1>second</h1>${HOSTILE}</body>`,
};

interface History {
  currentIndex: number;
  entries: Array<{ id: number; url: string }>;
}

let run: EdgeRun | null = null;

afterEach(async () => {
  const current = run;
  run = null;
  if (current !== null) await current.close();
});

const history = async (edge: EdgeRun): Promise<History> => (await edge.cdp.send('Page.getNavigationHistory', {})) as History;

const read = async (edge: EdgeRun, expression: string): Promise<unknown> => (await edge.cdp.send('Runtime.evaluate', { expression, returnByValue: true })).result.value;

/** Goes to the entry before the current one, as `NavigateBack` of the host does, and waits for its document. */
async function back(edge: EdgeRun): Promise<void> {
  const before = await history(edge);
  const target = before.entries[before.currentIndex - 1]!;
  await edge.cdp.send('Page.navigateToHistoryEntry', { entryId: target.id });
  await vi.waitFor(async () => {
    expect((await history(edge)).currentIndex).toBe(before.currentIndex - 1);
    expect(await read(edge, 'location.href + " " + document.readyState')).toBe(`${target.url} complete`);
  }, { timeout: 15_000 });
}

describe('L3: a website tile (AD-31)', () => {
  const { website } = readHostLiterals();

  // One step only: on the first page the host sends no CDP command (the second Back of the user leaves the tile).
  it('Back goes from the second page to the first one, which the history shows as the first page', async () => {
    run = await launchEdge({ website: true });
    const first = await run.openWebsite({ pages: PAGES, path: '/a' });
    await run.cdp.send('Page.navigate', { url: `${SITE_ORIGIN}/b` });
    await vi.waitFor(async () => expect(await read(run!, 'document.title')).toBe('B'), { timeout: 15_000 });

    // The shape that the first-page rule of the host reads: the blank start page is entry 0.
    let now = await history(run);
    expect(now.entries.map((entry) => entry.url)).toEqual([website.initialUrl, first, `${SITE_ORIGIN}/b`]);
    expect(now.currentIndex).toBe(2);

    await back(run);
    now = await history(run);
    expect(now.currentIndex).toBe(1);
    expect(now.entries[0]!.url).toBe(website.initialUrl);
    expect(await read(run, 'document.title')).toBe('A');
  });

  it('a page has no bridge to the host: trustedKey, playback and action never leave it', async () => {
    run = await launchEdge({ website: true });
    await run.openWebsite({ pages: PAGES, path: '/a' });

    expect(await read(run, 'typeof window.__msBridge')).toBe('undefined');
    expect(await read(run, 'window.__attempts.join()')).toBe('failed trustedKey,failed playback,failed action,failed hello');

    await run.cdp.send('Page.navigate', { url: `${SITE_ORIGIN}/b` });
    await vi.waitFor(async () => expect(await read(run!, 'document.title')).toBe('B'), { timeout: 15_000 });
    await run.settle();
    expect(await read(run, 'typeof window.__msBridge')).toBe('undefined');

    expect(run.messages).toEqual([]);
    expect(run.dispatchedKeys).toEqual([]);
    expect(run.errors).toEqual([]);
    // Besides the list of a website tile: the gate of the requests and of the targets, and the reads of this test.
    const others = new Set(run.sentMethods.filter((method) => !website.methods.includes(method)));
    expect([...others].filter((method) => !method.startsWith('Fetch.') && !method.startsWith('Target.') && method !== 'Runtime.evaluate')).toEqual([]);
  });
});
