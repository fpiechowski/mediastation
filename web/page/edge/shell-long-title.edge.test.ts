// L3 case of the long title of a tile in the BUILT Shell (AD-19, ticket 4.18): the bundle of `web/shell/dist` (`npm run build:shell`) in a real
// headless Edge, measured the way `tools/check-shell-long-title.ps1` measures it, with no host, no app, no window and no account.
// The harness serves the files of the build through `Fetch.fulfillRequest` under the helper origin `https://shell.l3.invalid` (`openShell`):
// no HTTP server, no port, no `file://`. The window is the stage of the Shell, 1920x1080 at scale 1.
//
// The Shell needs a host to give it its state, so the transport of the host (WebView2 `postMessage`) is replaced as in the script: a fake
// `window.chrome.webview` answers the `ready` of the Shell with one `snapshot` (two tiles, the one with a synthetic title of 120 characters
// and the one with no title, both in the state `background`). The bridge also passes every message of the Shell to the binding of the harness,
// so the test waits for the event `ready` and not for a clock (DW-463). After it, one `Runtime.evaluate` waits for the state: two tiles, the
// fonts `loaded` and no running animation (the script waits 500 ms for the focus transition; L3 waits for its end).
//
// The measures are the ones of `Get-LayoutProblems` (the same texts, the same tolerance of 0.5 px). They compare the two tiles with each other
// and do not hold a pixel value: a number depends on the font and on the version of Edge. What the case does not check: the real transport,
// DRM, the focus of the Windows window, the Shell at another size of the window (all live checks, not run here).
// The file is checked by `tsc -p tsconfig.edge.json` (see harness.ts). Run by `npm run test:edge`; the cases do not skip: a missing build fails with its command.
import { cpSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { afterEach, describe, expect, it } from 'vitest';
import { STAGE_HEIGHT, STAGE_WIDTH } from '../../shell/src/stage';
import { BINDING_NAME, SHELL_DIR, SHELL_ORIGIN, SHELL_TYPES, launchEdge, readShellIndex, shellFileFor, type EdgeRun } from './harness';

/** Layout pixels at scale 1: a difference below this is rounding (`$ToleranceP` of the script). */
const TOLERANCE = 0.5;
/** The upper limit, in the page, for the tiles, the fonts and the animations. */
const READY_LIMIT_MS = 15_000;

let run: EdgeRun | null = null;
const roots: string[] = [];

function newRoot(): string {
  const root = mkdtempSync(join(tmpdir(), 'ms-l3-shell-'));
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

// --- the state of the Shell -----------------------------------------------------------------------------------------------------------------

// 120 ASCII characters; the bridge of the Shell rejects a snapshot with a wrong field, and then no tile appears.
const LONG_TITLE = ('Long synthetic title ' + 'x'.repeat(120)).slice(0, 120);
const SNAPSHOT = {
  rev: 1,
  screen: 'placeholder',
  configErrors: [],
  focusRequest: { target: 'default', seq: 1 },
  shellOsk: false,
  update: { available: false, version: null, phase: 'idle' },
  userName: 'Ola',
  computersUnreadable: false,
  configRecovery: null,
  apps: [
    { appId: 'titled', category: 'video', state: 'background', title: 'Titled', icon: null, type: 'web', contentTitle: LONG_TITLE, unavailableReason: null, computer: null, otherGameTitle: null, pinnedGame: null },
    { appId: 'untitled', category: 'video', state: 'background', title: 'Untitled', icon: null, type: 'web', contentTitle: null, unavailableReason: null, computer: null, otherGameTitle: null, pinnedGame: null },
  ],
};

/** The fake `window.chrome.webview`: every message of the Shell goes to the binding of the harness, and `ready` gets the snapshot. */
function bridgeScript(snapshot: unknown): string {
  return `(() => {
  const listeners = [];
  window.chrome = { webview: {
    addEventListener: (_type, listener) => listeners.push(listener),
    removeEventListener: () => {},
    postMessage: (message) => {
      window.${BINDING_NAME}(JSON.stringify(message));
      if (message.type !== 'ready') return;
      setTimeout(() => listeners.forEach((listener) => listener({ data: { v: 1, type: 'snapshot', payload: ${JSON.stringify(snapshot)} } })), 0);
    },
  } };
})();`;
}

/** The measures of the script (`$measure`): the same reads of the DOM, the result as an object. */
const MEASURE = `(() => {
  const box = (e) => { const r = e.getBoundingClientRect(); return { left: r.left, right: r.right, top: r.top, bottom: r.bottom, width: r.width }; };
  const tile = (t) => {
    const line = t.querySelector('.tile__line');
    const title = t.querySelector('.tile__title');
    const edges = t.querySelectorAll('.tile__titled-edge');
    const read = { metaHeight: t.querySelector('.tile__meta').getBoundingClientRect().height, lineHeight: line.getBoundingClientRect().height, line: box(line), text: line.textContent, spans: (title ? 1 : 0) + edges.length };
    if (title) Object.assign(read, { titleLength: title.textContent.length, scrollWidth: title.scrollWidth, clientWidth: title.clientWidth, overflow: getComputedStyle(title).textOverflow });
    if (edges.length === 2) Object.assign(read, { lead: box(edges[0]), tail: box(edges[1]), tailText: edges[1].textContent });
    return read;
  };
  const tiles = [...document.querySelectorAll('.tile')];
  const named = (name) => tiles.find((t) => t.querySelector('.tile__name').textContent === name);
  return tiles.length === 2 && named('Titled') && named('Untitled') ? { tiles: 2, titled: tile(named('Titled')), untitled: tile(named('Untitled')) } : { tiles: tiles.length };
})()`;

/**
 * Two tiles, the fonts `loaded` and no running animation (the transition of the focus), each waited for as a state: a frame, then the promise
 * of the fonts and the `finished` of the animations, again until the three hold together or the limit of the page ends the wait.
 * A line measured in the fallback font says nothing about the real one, so the fonts count.
 */
const READY = `(async () => {
  const deadline = Date.now() + ${READY_LIMIT_MS};
  const within = (promise) => Promise.race([promise, new Promise((done) => setTimeout(done, Math.max(1, deadline - Date.now())))]);
  const frame = () => new Promise((done) => requestAnimationFrame(() => done()));
  const state = () => ({ tiles: document.querySelectorAll('.tile').length, fonts: document.fonts.status, animations: document.getAnimations().filter((a) => a.playState !== 'finished').length });
  while (Date.now() < deadline) {
    await within(frame());
    if (state().tiles !== 2) continue;
    await within(document.fonts.ready);
    await within(Promise.all(document.getAnimations().map((a) => a.finished.catch(() => undefined))));
    await within(frame());
    const now = state();
    if (now.tiles === 2 && now.fonts === 'loaded' && now.animations === 0) return { ok: true, state: now };
  }
  return { ok: false, state: state() };
})()`;

async function evaluate(current: EdgeRun, expression: string): Promise<any> {
  const reply = await current.cdp.send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true }, { timeoutMs: READY_LIMIT_MS + 10_000 });
  if (reply.exceptionDetails) throw new Error(`Runtime.evaluate threw in the page: ${reply.exceptionDetails.exception?.description?.slice(0, 300) ?? reply.exceptionDetails.text}`);
  return reply.result.value;
}

/** Waits for the `ready` of the Shell (an event), then for the state of the page (one evaluate with a limit). A page that does not get there fails with its state. */
async function waitShellReady(current: EdgeRun): Promise<void> {
  await current.waitMessage((message) => message.type === 'ready');
  const ready = await evaluate(current, READY);
  if (!ready.ok) throw new Error(`the Shell did not get ready within ${READY_LIMIT_MS} ms: ${JSON.stringify(ready.state)}`);
}

/** Starts Edge, opens the Shell from `dir` and returns the layout of the two tiles. `run` stays set, so `afterEach` closes it. */
async function measureShell(dir: string): Promise<{ current: EdgeRun; layout: Layout }> {
  const current = await launchEdge({ tempRoot: newRoot() });
  run = current;
  await current.openShell({ dir, bridge: bridgeScript(SNAPSHOT) });
  await waitShellReady(current);
  return { current, layout: (await evaluate(current, MEASURE)) as Layout };
}

// --- the layout rules -----------------------------------------------------------------------------------------------------------------------

interface Box {
  left: number;
  right: number;
  top: number;
  bottom: number;
  width: number;
}

interface TileRead {
  metaHeight: number;
  lineHeight: number;
  line: Box;
  text: string;
  spans: number;
  titleLength?: number;
  scrollWidth?: number;
  clientWidth?: number;
  overflow?: string;
  lead?: Box;
  tail?: Box;
  tailText?: string;
}

interface Layout {
  tiles: number;
  titled?: TileRead;
  untitled?: TileRead;
}

/** The port of `Get-LayoutProblems`: the same checks in the same order, the same texts. An empty list is a good layout. */
function layoutProblems(layout: Layout): string[] {
  const found: string[] = [];
  if (layout.tiles !== 2) return [`tiles: ${layout.tiles}, expected 2`];
  // Two tiles with other names: `MEASURE` gives no read of them, and the text says so instead of a TypeError.
  if (layout.titled === undefined || layout.untitled === undefined) return ['the tiles are not named Titled and Untitled'];
  const titled = layout.titled as TileRead;
  const plain = layout.untitled as TileRead;
  if (Math.abs(titled.metaHeight - plain.metaHeight) > TOLERANCE) found.push(`tile__meta height: ${titled.metaHeight} with the title, ${plain.metaHeight} without`);
  if (Math.abs(titled.lineHeight - plain.lineHeight) > TOLERANCE) found.push(`tile__line height: ${titled.lineHeight} with the title, ${plain.lineHeight} without`);
  if (plain.spans !== 0) found.push('the untitled line has title spans');
  if (!plain.text.endsWith('wstrzymane') || plain.text.includes(',')) found.push(`the untitled line: ${plain.text}`);
  if (titled.spans !== 3) {
    found.push(`the titled line has ${titled.spans} spans, expected 3`);
    return found;
  }
  if (titled.titleLength !== 120) found.push(`the title has ${titled.titleLength} characters, expected 120`);
  if ((titled.scrollWidth as number) <= (titled.clientWidth as number)) found.push(`the title is not cut: scrollWidth ${titled.scrollWidth}, clientWidth ${titled.clientWidth}`);
  if ((titled.clientWidth as number) <= 0) found.push('the title has no width');
  if (titled.overflow !== 'ellipsis') found.push(`text-overflow of the title: ${titled.overflow}`);
  if (titled.tailText !== ', wstrzymane') found.push(`the tail: ${titled.tailText}`);
  for (const name of ['lead', 'tail'] as const) {
    const box = titled[name] as Box;
    const line = titled.line;
    if (box.width <= 0) found.push(`the ${name} has no width`);
    if (box.left < line.left - TOLERANCE || box.right > line.right + TOLERANCE || box.top < line.top - TOLERANCE || box.bottom > line.bottom + TOLERANCE) found.push(`the ${name} is outside tile__line`);
  }
  return found;
}

/** The good layout of `Invoke-SelfTest` of the script. */
function goodLayout(): Layout {
  const line = { left: 100, right: 600, top: 700, bottom: 734, width: 500 };
  return {
    tiles: 2,
    untitled: { metaHeight: 74, lineHeight: 34, spans: 0, text: 'W tle wstrzymane', line },
    titled: {
      metaHeight: 74,
      lineHeight: 34,
      spans: 3,
      text: 'x',
      titleLength: 120,
      scrollWidth: 1400,
      clientWidth: 270,
      overflow: 'ellipsis',
      tailText: ', wstrzymane',
      line,
      lead: { left: 122, right: 200, top: 700, bottom: 734, width: 78 },
      tail: { left: 470, right: 600, top: 700, bottom: 734, width: 130 },
    },
  };
}

// --- the Shell with no ellipsis ---------------------------------------------------------------------------------------------------------------

/**
 * A copy of the built Shell in `root` whose sheet has no `text-overflow:ellipsis` in the block of `.tile__title`: Edge gets the result of the build and
 * nothing builds in the test. The build is checked first (a missing one fails with its command), then exactly one block in the sheets of `assets/`
 * must change; any other count is an error that names the rule, so a change of the format of the build turns the case red and does not pass it.
 */
function copyShellWithoutEllipsis(root: string): string {
  readShellIndex(SHELL_DIR);
  const copy = join(root, 'shell-no-ellipsis');
  cpSync(SHELL_DIR, copy, { recursive: true });
  const assets = join(copy, 'assets');
  const rule = /\.tile__title\{[^}]*text-overflow:ellipsis;?[^}]*\}/g;
  let changed = 0;
  for (const name of readdirSync(assets).filter((file) => file.endsWith('.css'))) {
    const path = join(assets, name);
    const text = readFileSync(path, 'utf8');
    const edited = text.replace(rule, (block) => {
      changed++;
      return block.replace(/text-overflow:ellipsis;?/, '');
    });
    if (edited !== text) writeFileSync(path, edited);
  }
  if (changed !== 1) throw new Error(`the rule .tile__title{...text-overflow:ellipsis...} was found ${changed} times in the sheets of ${assets}, expected once; has the format of the build changed?`);
  return copy;
}

// --- the cases -----------------------------------------------------------------------------------------------------------------------------

describe('L3 Shell: the long title of a tile in the built Shell', () => {
  it('the long title stays in one line, cut by an ellipsis, as high as the tile with no title', async () => {
    const { current, layout } = await measureShell(SHELL_DIR);
    expect(layoutProblems(layout)).toEqual([]);
    // The name goes from the snapshot through `App` to the header of the home screen (ticket 1.1).
    const header = await evaluate(current, `[document.querySelector('.greeting')?.textContent, document.querySelector('.avatar')?.textContent]`);
    expect(header).toEqual([expect.stringMatching(/^Dzień dobry, Ola$|^Dobry wieczór, Ola$/), 'O']);
    // The window is the stage of the Shell at scale 1; the check of the layout above is a statement about this size.
    expect(await evaluate(current, '[innerWidth, innerHeight, devicePixelRatio]')).toEqual([STAGE_WIDTH, STAGE_HEIGHT, 1]);
    expect(current.messages.some((message) => message.type === 'ready')).toBe(true);
    // The Shell came only through `Fetch`, under the helper origin: the document, a script and a sheet.
    const fulfilled = current.requests.filter((request) => request.decision === 'fulfill');
    expect(fulfilled.every((request) => request.url.startsWith(`${SHELL_ORIGIN}/`) && request.sessionId === undefined)).toBe(true);
    expect(fulfilled.some((request) => request.resourceType === 'Document' && request.url === `${SHELL_ORIGIN}/index.html`)).toBe(true);
    expect(fulfilled.some((request) => request.resourceType === 'Script' && request.url.endsWith('.js'))).toBe(true);
    expect(fulfilled.some((request) => request.resourceType === 'Stylesheet' && request.url.endsWith('.css'))).toBe(true);
    // A part of the Shell that failed would be a hole in the page, and a refused font would leave the line in the fallback font: nothing of these types is refused.
    expect(current.requests.filter((request) => request.decision === 'fail' && ['Document', 'Script', 'Stylesheet', 'Font', 'Image'].includes(request.resourceType))).toEqual([]);
    expect(current.errors).toEqual([]);
  });

  it('a copy of the built Shell without the ellipsis of .tile__title gives the problem text-overflow', async () => {
    const { current, layout } = await measureShell(copyShellWithoutEllipsis(newRoot()));
    // Only the measure of the ellipsis sees it: the heights and the position of the edges stay the same (the probe of the plan).
    expect(layoutProblems(layout)).toEqual(['text-overflow of the title: clip']);
    expect(current.errors).toEqual([]);
  });
});

describe('L3 Shell: the rules without Edge', () => {
  it('a missing built Shell fails with the hint npm run build:shell', () => {
    const dir = join(newRoot(), 'no-build');
    mkdirSync(dir);
    writeFileSync(join(dir, 'other.html'), '<html></html>');
    expect(() => readShellIndex(dir)).toThrow(join(dir, 'index.html'));
    expect(() => readShellIndex(dir)).toThrow('npm run build:shell');
    // The default folder is the one of the build: the hint names that file.
    expect(() => readShellIndex(join(dir, 'missing'))).toThrow(/index\.html of the built Shell not found/);
  });

  it('the files of the built Shell are served only from its folder, under the helper origin', () => {
    const root = newRoot();
    const dir = join(root, 'shell');
    mkdirSync(join(dir, 'assets'), { recursive: true });
    for (const file of ['index.html', 'assets/app.js', 'assets/app.css', 'assets/font.woff2', 'assets/font.woff', 'assets/icon.svg', 'assets/data.bin']) writeFileSync(join(dir, file), 'x');
    // A file next to the folder, with a known type: no address may reach it.
    writeFileSync(join(root, 'outside.js'), 'x');
    // A folder next to it whose name starts with the name of the folder: a check of the prefix alone would serve it.
    mkdirSync(join(root, 'shell-evil'));
    writeFileSync(join(root, 'shell-evil', 'x.js'), 'x');
    const at = (path: string): string | null => shellFileFor(`${SHELL_ORIGIN}${path}`, dir);

    expect(at('/')).toBe(join(dir, 'index.html'));
    expect(at('/index.html')).toBe(join(dir, 'index.html'));
    expect(at('/index.html?v=1#top')).toBe(join(dir, 'index.html'));
    expect(at('/assets/app.js')).toBe(join(dir, 'assets', 'app.js'));
    expect(at('/assets/font.woff2')).toBe(join(dir, 'assets', 'font.woff2'));
    // Every type of the list is served; the type of a file is the one of its extension.
    for (const extension of Object.keys(SHELL_TYPES)) expect(SHELL_TYPES[extension]).toMatch(/^[a-z]+\/[a-z0-9.+-]+/);
    expect(Object.keys(SHELL_TYPES).sort()).toEqual(['.css', '.html', '.js', '.svg', '.woff', '.woff2']);
    for (const path of ['/assets/app.css', '/assets/font.woff', '/assets/icon.svg']) expect(at(path)).not.toBeNull();

    // Outside the helper origin, or outside the folder, or with no file, or with a type that is not on the list: no file, the request fails.
    expect(shellFileFor('https://other.invalid/index.html', dir)).toBeNull();
    expect(shellFileFor('http://shell.l3.invalid/index.html', dir)).toBeNull();
    expect(shellFileFor('https://shell.l3.invalid:8443/index.html', dir)).toBeNull();
    expect(shellFileFor('not a url', dir)).toBeNull();
    for (const path of ['/../outside.js', '/%2e%2e/outside.js', '/..%5coutside.js', '/assets/..%5c..%5coutside.js', '/assets/%2e%2e%2f%2e%2e%2foutside.js', '/C:/outside.js', '/..%5cshell-evil%5cx.js', '/../shell-evil/x.js']) expect(at(path)).toBeNull();
    expect(at('/assets/missing.js')).toBeNull();
    expect(at('/favicon.ico')).toBeNull();
    expect(at('/assets/data.bin')).toBeNull();
    expect(at('/assets')).toBeNull();
    expect(at('/assets/')).toBeNull();
  });

  it('the layout rules of check-shell-long-title.ps1 pass the good layout and fail each changed one', () => {
    expect(layoutProblems(goodLayout())).toEqual([]);
    const changed = (change: (layout: Layout & { titled: TileRead; untitled: TileRead }) => void): string[] => {
      const layout = goodLayout() as Layout & { titled: TileRead; untitled: TileRead };
      change(layout);
      return layoutProblems(layout);
    };
    // The cases of `Invoke-SelfTest`: [name, whether the change must give at least one problem (false: none), change].
    const cases: Array<[string, boolean, (layout: Layout & { titled: TileRead; untitled: TileRead }) => void]> = [
      ['rounding in the height', false, (l) => void (l.titled.metaHeight = 74.4)],
      ['a second line', true, (l) => void (l.titled.metaHeight = 108)],
      ['a taller line alone', true, (l) => void (l.titled.lineHeight = 68)],
      ['the title not cut', true, (l) => void (l.titled.scrollWidth = 270)],
      ['cut with no ellipsis', true, (l) => void (l.titled.overflow = 'clip')],
      ['a shorter title', true, (l) => void (l.titled.titleLength = 40)],
      ['the tail past the line', true, (l) => void ((l.titled.tail as Box).right = 900)],
      ['the tail below the line', true, (l) => void ((l.titled.tail as Box).bottom = 768)],
      ['the tail squeezed to nothing', true, (l) => void ((l.titled.tail as Box).width = 0)],
      ['the lead past the line', true, (l) => void ((l.titled.lead as Box).left = 40)],
      ['other tail text', true, (l) => void (l.titled.tailText = 'wstrzymane')],
      ['no title spans', true, (l) => void (l.titled.spans = 0)],
      ['title spans with no title', true, (l) => void (l.untitled.spans = 3)],
      ['a comma with no title', true, (l) => void (l.untitled.text = 'W tle , wstrzymane')],
    ];
    for (const [name, mustFail, change] of cases) {
      const problems = changed(change);
      if (mustFail) expect(problems.length, name).toBeGreaterThanOrEqual(1);
      else expect(problems, name).toEqual([]);
    }
    expect(layoutProblems({ tiles: 0 }).length, 'tiles missing').toBeGreaterThanOrEqual(1);
  });
});
