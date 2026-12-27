// L3 (AD-19): the harness on the fixture of the Netflix driver, in a real headless Edge. The file is checked by `tsc -p tsconfig.edge.json` (see harness.ts).
// Run by `npm run test:edge`. A missing `msedge.exe` fails these tests; none of them skips.
import type { SpawnOptions } from 'node:child_process';
import { EventEmitter } from 'node:events';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { basename, isAbsolute, join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { STAGE_HEIGHT, STAGE_WIDTH } from '../../shell/src/stage';
import { runFixtureCase } from './fixture-cases';
import { BINDING_NAME, buildInitScript, buildWebsiteScript, DELIVER_EVENT, EXIT_AFTER_CLOSE_MS, edgeProcessesOf, findEdge, fixtureEnvDir, fixtureSource, launchEdge, readHostLiterals, readRuntimeSource, takeServedFixtures, withLayoutLink, type EdgeRun } from './harness';
import { layoutUrl } from './netflix-cases';

const SERVICE_IMAGE = 'https://www.netflix.com/l3-probe-image.png';
const SERVICE_FRAME = 'https://www.netflix.com/l3-probe-frame';
const FOREIGN_FRAME = 'https://other-origin.l3-probe.invalid/frame';
// The tests of the harness are not the contract of the page: they take the fixtures of the repo, so a run on a fresh dump does not turn them red.
const REPO_FIXTURES = fileURLToPath(new URL('../drivers/netflix/fixtures/', import.meta.url));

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

/** Runs `body` with `MS_FIXTURE_DIR` set to `value` (unset for `undefined`) and restores the variable. */
async function withVariable<T>(value: string | undefined, body: () => Promise<T> | T): Promise<T> {
  const before = process.env['MS_FIXTURE_DIR'];
  if (value === undefined) delete process.env['MS_FIXTURE_DIR'];
  else process.env['MS_FIXTURE_DIR'] = value;
  try {
    return await body();
  } finally {
    if (before === undefined) delete process.env['MS_FIXTURE_DIR'];
    else process.env['MS_FIXTURE_DIR'] = before;
  }
}

// Notes the state of the sheet at the first node that the parser puts into the body, and the width of the play button when it is there.
const SHEET_AT_BODY_PROBE = `(() => {
  new MutationObserver((_records, observer) => {
    if (document.body === null || !document.body.hasChildNodes()) return;
    observer.disconnect();
    const link = document.querySelector('link[href$="/__ms-l3/layout.css"]');
    const play = document.querySelector('[data-uia="play-button"]');
    window.__l3SheetAtBody = { sheet: link !== null && link.sheet !== null, playWidth: play === null ? null : play.getBoundingClientRect().width };
  }).observe(document, { childList: true, subtree: true });
})()`;

// Holds back the answer for the sheet, so the sheet always comes after the HTML. It adds latency; the test does not wait on this time.
function delaySheet(cdp: EdgeRun['cdp'], delayMs: number): void {
  const send = cdp.send.bind(cdp);
  cdp.send = async (method, params, options) => {
    const headers = (params as { responseHeaders?: Array<{ value: string }> } | undefined)?.responseHeaders;
    if (method === 'Fetch.fulfillRequest' && headers?.[0]?.value.startsWith('text/css')) await new Promise((done) => setTimeout(done, delayMs));
    return send(method, params, options);
  };
}

// The fixture with one image and two frames added: one on the origin of the service, one on another origin.
function withResources(html: string): string {
  const extra = `<img id="probe-image" src="${SERVICE_IMAGE}"><iframe id="probe-frame-a" src="${SERVICE_FRAME}"></iframe><iframe id="probe-frame-b" src="${FOREIGN_FRAME}"></iframe>`;
  return html.includes('</body>') ? html.replace('</body>', `${extra}</body>`) : html + extra;
}

describe('L3 harness: the fixture under the origin of the service', () => {
  it('shows the fixture at the address of the service and fails every other request', async () => {
    run = await launchEdge({ tempRoot: newRoot() });
    const body = await run.openFixture({ driver: 'netflix', edit: withResources, fixturesDir: REPO_FIXTURES });

    expect(await run.cdp.evaluate('location.href')).toBe('https://www.netflix.com/browse');
    const expectedCount = (body.match(/data-uia=/g) ?? []).length;
    expect(expectedCount).toBeGreaterThan(0);
    expect(await run.cdp.evaluate("document.querySelectorAll('[data-uia]').length")).toBe(expectedCount);

    const fulfilled = run.requests.filter((request) => request.decision === 'fulfill');
    // The document of the fixture and its sheet (4.4); nothing else is fulfilled.
    expect(fulfilled).toHaveLength(2);
    expect(fulfilled[0]).toMatchObject({ url: 'https://www.netflix.com/browse', resourceType: 'Document', sessionId: undefined });
    expect(fulfilled[1]).toMatchObject({ url: layoutUrl(), resourceType: 'Stylesheet', sessionId: undefined });
    for (const url of [SERVICE_IMAGE, SERVICE_FRAME, FOREIGN_FRAME]) expect(run.requests.find((request) => request.url === url)?.decision, url).toBe('fail');
    expect(run.requests.find((request) => request.url === SERVICE_IMAGE)?.resourceType).toBe('Image');
    expect(run.errors).toEqual([]);

    // A frame of another process attaches as a child target that waits for the debugger. It gets `Fetch` and auto-attach in its own
    // session first, and only then it runs.
    const frames = run.children.filter((child) => child.type === 'iframe');
    expect(frames.length).toBeGreaterThanOrEqual(1);
    for (const frame of frames) expect(frame.steps, frame.url).toEqual(['Fetch.enable', 'Target.setAutoAttach', 'Runtime.runIfWaitingForDebugger']);

    // The request of `<img src>` on the origin of the service did not leave the browser: the image is complete and empty.
    expect(await run.cdp.evaluate("(() => { const img = document.getElementById('probe-image'); return img.complete && img.naturalWidth === 0; })()")).toBe(true);

    expect(run.version).toMatch(/^\d+(\.\d+)+$/);

    // No window: every Edge process of the run has no top-level window, so none can take the foreground.
    const processes = edgeProcessesOf(run.runDir);
    expect(processes.length).toBeGreaterThanOrEqual(1);
    for (const edgeProcess of processes) expect(edgeProcess.window, `pid ${edgeProcess.pid}`).toBe(0);

    const { runDir } = run;
    await run.close();
    await run.close();
    expect(edgeProcessesOf(runDir)).toEqual([]);
    expect(existsSync(runDir)).toBe(false);
  });

  // 4.26: the sheet comes through `Fetch`, later than the HTML. A body without the layout gives the runtime a play button of width 0.
  it('parses the body of the fixture only after its sheet applies', async () => {
    run = await launchEdge({ tempRoot: newRoot() });
    delaySheet(run.cdp, 500);
    await run.cdp.send('Page.addScriptToEvaluateOnNewDocument', { source: SHEET_AT_BODY_PROBE });
    await run.openFixture({ driver: 'netflix', file: 'modal.html', fixturesDir: REPO_FIXTURES });

    const atBody = await run.cdp.evaluate('window.__l3SheetAtBody');
    expect(atBody).toMatchObject({ sheet: true });
    // `null`: the parser did not reach the button yet. Else the sheet already gives it its width.
    expect([null, 120]).toContain(atBody.playWidth);
    expect(run.errors).toEqual([]);
  });

  it('starts every Edge with port 0 and the flags of AD-1 without a kiosk', async () => {
    run = await launchEdge({ tempRoot: newRoot() });
    expect(run.args).toContain('--remote-debugging-port=0');
    expect(run.args.filter((arg) => arg.startsWith('--remote-debugging-port='))).toEqual(['--remote-debugging-port=0']);
    expect(run.args).toContain('--headless=new');
    expect(run.args.some((arg) => arg.includes('--kiosk') || arg.includes('--remote-allow-origins'))).toBe(false);
    expect(run.port).toBeGreaterThan(0);
  });

  it('does not resume a child target whose Fetch.enable fails, and puts the error on the list', async () => {
    run = await launchEdge({ tempRoot: newRoot() });
    await run.openFixture({ driver: 'netflix', fixturesDir: REPO_FIXTURES });
    // On Edge 158 a dedicated worker has no Fetch domain in its own session: the case that a fake could only imitate.
    await run.cdp.evaluate(`(() => { new Worker(URL.createObjectURL(new Blob(["postMessage('started');"], { type: 'text/javascript' }))); return true; })()`);
    const until = Date.now() + 15_000;
    while (run.errors.length === 0 && Date.now() < until) await new Promise((done) => setTimeout(done, 50));
    const worker = run.children.find((child) => child.type === 'worker');
    expect(worker).toBeDefined();
    expect(worker?.waitingForDebugger).toBe(true);
    expect(worker?.steps).not.toContain('Runtime.runIfWaitingForDebugger');
    expect(run.errors).toHaveLength(1);
    expect(run.errors[0]).toMatch(/child target blob:.*Fetch\.enable/);
  });

  it('closes a page that a test opens', async () => {
    run = await launchEdge({ tempRoot: newRoot() });
    const created = await run.cdp.send('Target.createTarget', { url: 'about:blank' });
    await run.waitTargetClosed(created.targetId);
    expect(run.closedTargets).toContain(created.targetId);
    const list = (await (await fetch(`http://127.0.0.1:${run.port}/json/list`)).json()) as Array<{ id: string }>;
    expect(list.map((target) => target.id)).not.toContain(created.targetId);
    expect(run.errors).toEqual([]);
  });
});

// The folder of the fixtures (AD-19, "fresh dump", ticket 4.5): `MS_FIXTURE_DIR` gives the HTML, the sheet stays the one of the repo.
// The variable is set and restored inside each case; the other cases of this file give `fixturesDir` and never read it.
describe('L3 harness: the folder of the fixtures (MS_FIXTURE_DIR)', () => {
  it('takes the folder of the driver without the variable, and with it a folder that exists, resolved from the working folder', async () => {
    const root = newRoot();
    const repo = join(REPO_FIXTURES);
    await withVariable(undefined, () => {
      const source = fixtureSource('netflix');
      expect(source.fromEnv).toBe(false);
      expect(resolve(source.dir)).toBe(resolve(repo));
    });
    // Empty and only spaces are no variable.
    for (const blank of ['', '   ']) {
      await withVariable(blank, () => {
        expect(fixtureSource('netflix').fromEnv, JSON.stringify(blank)).toBe(false);
        expect(fixtureEnvDir()).toBeNull();
      });
    }
    await withVariable(root, () => {
      expect(fixtureSource('netflix')).toEqual({ dir: resolve(root), fromEnv: true });
    });
    // A relative path is resolved from the working folder (`npm run test:edge` runs in `web/`). The folder is in the repo, as the working folder is:
    // a folder on another drive would give an absolute path from `relative`, and the case would not test what it says.
    const relativeRepo = relative(process.cwd(), REPO_FIXTURES);
    expect(isAbsolute(relativeRepo), relativeRepo).toBe(false);
    await withVariable(relativeRepo, () => {
      expect(fixtureSource('netflix')).toEqual({ dir: resolve(REPO_FIXTURES), fromEnv: true });
    });
  });

  it('fails for a variable that is not a folder, a path that does not exist or a file, and does not fall back to the repo', async () => {
    const root = newRoot();
    const missing = join(root, 'no-such-folder');
    await withVariable(missing, () => {
      expect(() => fixtureSource('netflix')).toThrow(`MS_FIXTURE_DIR is not a folder: ${resolve(missing)}`);
      expect(() => fixtureEnvDir()).toThrow('MS_FIXTURE_DIR is not a folder');
    });
    const file = join(root, 'a-file.html');
    writeFileSync(file, '<html></html>');
    await withVariable(file, () => {
      expect(() => fixtureSource('netflix')).toThrow(`MS_FIXTURE_DIR is not a folder: ${resolve(file)}`);
    });
  });

  it('serves the HTML of the folder of the variable and the sheet of the repo, and the option fixturesDir goes before the variable', async () => {
    const root = newRoot();
    const dump = join(root, 'dump');
    mkdirSync(dump);
    const marker = '<!-- l3-dump-marker -->';
    writeFileSync(join(dump, 'browse.html'), readFileSync(join(REPO_FIXTURES, 'browse.html'), 'utf8') + marker);
    run = await launchEdge({ tempRoot: newRoot() });
    const body = await withVariable(dump, () => run!.openFixture({ driver: 'netflix' }));
    expect(body).toContain(marker);
    // The folder of the variable has no layout.css: the page still gets the sheet of the repo.
    const sheet = run.requests.filter((request) => request.url === layoutUrl());
    expect(sheet.map((request) => [request.resourceType, request.decision])).toEqual([['Stylesheet', 'fulfill']]);
    expect(run.errors).toEqual([]);

    // The option fixturesDir keeps the behaviour of 4.4: HTML and sheet from that folder, whatever the variable says.
    const explicit = await withVariable(dump, () => run!.openFixture({ driver: 'netflix', fixturesDir: REPO_FIXTURES }));
    expect(explicit).not.toContain(marker);
    // A folder of the variable without the file asked for is an error with the path, not a fall back to the repo.
    await expect(withVariable(dump, () => run!.openFixture({ driver: 'netflix', file: 'title.html' }))).rejects.toThrow('title.html');
  });
});

describe('L3 harness: a start that cannot work is a failure, and it cleans up', () => {
  it('rejects a missing msedge.exe by path and by the list of candidates, and leaves no folder', async () => {
    const root = newRoot();
    const missing = join(root, 'no-such-dir', 'msedge.exe');
    await expect(launchEdge({ edgePath: missing, tempRoot: root })).rejects.toThrow(missing);
    expect(readdirSync(root)).toEqual([]);
    const candidates = [join(root, 'a', 'msedge.exe'), join(root, 'b', 'msedge.exe')];
    expect(() => findEdge(candidates)).toThrow(candidates[0]!);
    expect(() => findEdge([])).toThrow(/not found/);
  });

  it('rejects a start whose DevToolsActivePort does not appear in the limit, and leaves no process and no folder', async () => {
    const root = newRoot();
    const failure = await launchEdge({ tempRoot: root, portFileTimeoutMs: 1 }).then(
      () => null,
      (error: Error) => error,
    );
    expect(failure?.message).toMatch(/DevToolsActivePort/);
    // A cleanup that failed is appended to the message; a clean one is not.
    expect(failure?.message).not.toMatch(/cleanup failed/);
    expect(edgeProcessesOf(root)).toEqual([]);
    expect(readdirSync(root)).toEqual([]);
  });

  it('refuses a limit that is not a positive number, and a process list without a folder, before Edge starts', async () => {
    const root = newRoot();
    for (const bad of [Number.NaN, -1, 0, Number.POSITIVE_INFINITY]) {
      await expect(launchEdge({ tempRoot: root, processesTimeoutMs: bad }), String(bad)).rejects.toThrow(/processesTimeoutMs must be a positive number/);
    }
    expect(readdirSync(root)).toEqual([]);
    expect(() => edgeProcessesOf('')).toThrow(/folder is required/);
    expect(() => edgeProcessesOf('  ')).toThrow(/folder is required/);
  });

  it('rejects a process that exits before DevToolsActivePort, with its exit code', async () => {
    const root = newRoot();
    await expect(launchEdge({ edgePath: process.execPath, tempRoot: root })).rejects.toThrow(/exited \(code \d+.*DevToolsActivePort/);
    expect(readdirSync(root)).toEqual([]);
  });

  it('rejects a missing host-literals.json or runtime.js with the file and the command, and does not skip', () => {
    const root = newRoot();
    const literals = join(root, 'no-such', 'host-literals.json');
    expect(() => readHostLiterals(literals)).toThrow(literals);
    expect(() => readHostLiterals(literals)).toThrow('npm run contracts');
    const runtime = join(root, 'no-such', 'runtime.js');
    expect(() => readRuntimeSource(runtime)).toThrow(runtime);
    expect(() => readRuntimeSource(runtime)).toThrow('npm run build:page');
  });
});

// Ticket 4.25: with `__COMPAT_LAYER` in its environment `msedge.exe` starts itself again and the first process ends with code 0, so the
// harness gives Edge the environment of the caller without that variable. The case records what `spawn` gets and then calls the real one.
describe('L3 harness: the environment of Edge (ticket 4.25)', () => {
  it('starts Edge without __COMPAT_LAYER, with every other variable, and leaves the environment of the caller as it was', async () => {
    const isCompat = (name: string): boolean => name.toUpperCase() === '__COMPAT_LAYER';
    // The environments are compared as a whole and only the result is asserted: a diff would print every variable of the machine.
    const asText = (env: NodeJS.ProcessEnv): string => JSON.stringify(Object.entries(env).sort(([a], [b]) => (a < b ? -1 : 1)));
    const before = process.env['__COMPAT_LAYER'];
    // `env` is what the child gets: `options.env`, or the environment of the caller at the time of the call when there is none. `caller` is the
    // environment of the caller at the time of the call, so a change of `process.env` after the call does not change the comparison.
    const spawned: Array<{ command: string; env: NodeJS.ProcessEnv; caller: NodeJS.ProcessEnv }> = [];
    vi.doMock('node:child_process', async (importOriginal) => {
      const original = await importOriginal<typeof import('node:child_process')>();
      return {
        ...original,
        spawn: (command: string, args: readonly string[], options?: SpawnOptions) => {
          spawned.push({ command, env: { ...(options?.env ?? process.env) }, caller: { ...process.env } });
          return original.spawn(command, args, options ?? {});
        },
      };
    });
    vi.resetModules();
    try {
      // A name in mixed case: names of variables have no case in Windows, and a copy of the environment keeps the case of the name.
      delete process.env['__COMPAT_LAYER'];
      process.env['__Compat_Layer'] = 'DetectorsAppHealth';
      const { launchEdge: launch } = await import('./harness');
      // The handlers are on the promise at once, so a start that fails (without the fix Edge exits with code 0) is no unhandled rejection.
      // The case waits for the end of the start before it asserts, so a red assertion leaves no start behind.
      const failure = await launch({ tempRoot: newRoot() }).then(
        (started) => {
          run = started;
          return null;
        },
        (error: Error) => error,
      );

      expect(spawned).toHaveLength(1);
      expect(basename(spawned[0]!.command).toLowerCase()).toBe('msedge.exe');
      expect(Object.keys(spawned[0]!.env).filter(isCompat), 'the variables of Edge named __COMPAT_LAYER').toEqual([]);
      expect(process.env['__COMPAT_LAYER']).toBe('DetectorsAppHealth');
      const others = Object.fromEntries(Object.entries(spawned[0]!.caller).filter(([name]) => !isCompat(name)));
      expect(asText(spawned[0]!.env) === asText(others), 'Edge gets every other variable of the caller').toBe(true);

      expect(failure).toBeNull();
      await run!.openFixture({ driver: 'netflix', file: 'browse.html', fixturesDir: REPO_FIXTURES });
      expect(run!.errors).toEqual([]);

      // With no such variable the child gets the environment of the caller. Node stands in for Edge: it refuses the flags and ends.
      delete process.env['__COMPAT_LAYER'];
      spawned.length = 0;
      await expect(launch({ edgePath: process.execPath, tempRoot: newRoot() })).rejects.toThrow(/exited \(code \d+.*DevToolsActivePort/);
      expect(spawned).toHaveLength(1);
      expect(asText(spawned[0]!.env) === asText(spawned[0]!.caller), 'the child gets the environment of the caller').toBe(true);
    } finally {
      delete process.env['__COMPAT_LAYER'];
      if (before !== undefined) process.env['__COMPAT_LAYER'] = before;
      vi.doUnmock('node:child_process');
      vi.resetModules();
    }
  });
});

// Ticket 4.23: the record of the served fixtures, which `fixtureCase` reads (D8), and the window of a fixture after `openShell` (D9).
describe('L3 harness: the served fixtures and the window of a fixture', () => {
  it('records the file of every fixture document that it served, in order, until the record is taken', async () => {
    run = await launchEdge({ tempRoot: newRoot() });
    // The cases before this one in the file served fixtures too.
    takeServedFixtures();
    for (const file of ['browse.html', 'modal.html']) await run.openFixture({ driver: 'netflix', file, fixturesDir: REPO_FIXTURES });

    expect(run.servedFixtures).toEqual(['browse.html', 'modal.html']);
    expect(takeServedFixtures()).toEqual(['browse.html', 'modal.html']);
    expect(takeServedFixtures()).toEqual([]);
    expect(run.errors).toEqual([]);
  });

  it('fails a fixture case that declares a file which its body does not open, with the name of the file', async () => {
    const current = (run = await launchEdge({ tempRoot: newRoot() }));
    const openWatch = async (): Promise<void> => {
      await current.openFixture({ driver: 'netflix', file: 'watch.html', fixturesDir: REPO_FIXTURES });
    };

    // A copy of a case in memory: it declares `watch-volume.html` and opens `watch.html`.
    await expect(runFixtureCase(['watch-volume.html'], openWatch, undefined)).rejects.toThrow('the harness did not serve: watch-volume.html (served: watch.html)');
    await runFixtureCase(['watch.html'], openWatch, undefined);
    // The error of a body stays the result, also when the body served nothing.
    await expect(
      runFixtureCase(
        ['watch.html'],
        () => {
          throw new Error('the body failed');
        },
        undefined,
      ),
    ).rejects.toThrow(/^the body failed$/);
    // A file that was served before the case does not count for it.
    await openWatch();
    await expect(runFixtureCase(['watch.html'], () => {}, undefined)).rejects.toThrow('the harness did not serve: watch.html (served: none)');
    expect(current.errors).toEqual([]);

    // `fixtureCase` itself, with a stand-in for `it` of Vitest that records what a call registers.
    const registered: Array<{ fixtures: string[]; body: (context: unknown) => Promise<void> }> = [];
    vi.doMock('vitest', async (importOriginal) => ({
      ...(await importOriginal<typeof import('vitest')>()),
      it: (_title: string, options: { meta: { fixtures: string[] } }, body: (context: unknown) => Promise<void>) => registered.push({ fixtures: options.meta.fixtures, body }),
    }));
    vi.resetModules();
    try {
      const { fixtureCase } = await import('./fixture-cases');
      // A file of `reads` is not in `meta.fixtures`, and the registered body is checked: one that opens nothing is red.
      await withVariable(undefined, () => fixtureCase(['watch.html'], 'made', () => {}, { reads: ['browse.html'] }));
      expect(registered.map((made) => made.fixtures)).toEqual([['watch.html']]);
      await expect(registered[0]!.body(undefined)).rejects.toThrow('the harness did not serve: watch.html (served: none)');

      // With `MS_FIXTURE_DIR` a case is not made when the folder lacks a file of `reads`.
      const dir = newRoot();
      writeFileSync(join(dir, 'modal.html'), '<html></html>');
      await withVariable(dir, () => fixtureCase(['modal.html'], 'not made', () => {}, { reads: ['watch-audio-subtitle.html'] }));
      expect(registered).toHaveLength(1);
      await withVariable(dir, () => fixtureCase(['modal.html'], 'made', () => {}));
      expect(registered).toHaveLength(2);
    } finally {
      vi.doUnmock('vitest');
      vi.resetModules();
    }
  });

  it('gives a fixture its own window after openShell, and clears the override of the window only then', async () => {
    const current = (run = await launchEdge({ tempRoot: newRoot() }));
    const send = vi.spyOn(current.cdp, 'send');
    const clears = (): number => send.mock.calls.filter(([method]) => method === 'Emulation.clearDeviceMetricsOverride').length;
    const open = (): Promise<string> => current.openFixture({ driver: 'netflix', fixturesDir: REPO_FIXTURES });
    const size = async (): Promise<number[]> => (await current.cdp.evaluate('[innerWidth, innerHeight, devicePixelRatio]')) as number[];

    await open();
    const first = await size();
    // A fixture window of the size of the stage would make the measure after `openShell` say nothing.
    expect(first.slice(0, 2)).not.toEqual([STAGE_WIDTH, STAGE_HEIGHT]);
    expect(clears()).toBe(0);

    // A Shell with a transport that says nothing: only its window counts here.
    await current.openShell({ bridge: 'window.chrome = { webview: { addEventListener() {}, removeEventListener() {}, postMessage() {} } };' });
    expect(await size()).toEqual([STAGE_WIDTH, STAGE_HEIGHT, 1]);

    await open();
    expect(await size()).toEqual(first);
    expect(clears()).toBe(1);
    await open();
    expect(clears()).toBe(1);
    // The Shell is no fixture: only the three opens of the fixture are in the record.
    expect(current.servedFixtures).toEqual(['browse.html', 'browse.html', 'browse.html']);
    expect(current.errors).toEqual([]);
  });
});

// backlog-57: an error of the harness says at which stage a navigation stood, why the socket closed and which Edge it was. The stand-in is
// no process and no server: `spawn` writes the port file, `fetch` gives `/json/list` and `WebSocket` answers each command but the silent one.
type Reached = 'nothing' | 'request' | 'answered' | 'committed' | 'navigated';

interface StandInPlan {
  /** A command that gets no answer. `Page.navigate` never gets one. */
  silent?: string;
  /** How far `Page.navigate` goes: no event, the request of the document (with its answer or not), also the commit, or its own answer with no load. */
  navigation?: Reached;
  /** `Fetch.fulfillRequest` is answered with an error. */
  refuse?: boolean;
  /** A command that is answered with an error, on each channel. */
  errorOn?: string;
  /** `spawn` gives no pid and no port file, and the child emits `error`. */
  noProcess?: boolean;
  /** `Page.navigate` is answered with this `errorText`. */
  errorText?: string;
  /** `Runtime.evaluate` gives an exception of the page with this text. */
  exception?: string;
  /** The process does not end, neither on `Browser.close` nor on the kill. */
  stays?: boolean;
}

interface StandIn {
  launch(options?: Parameters<typeof launchEdge>[0]): Promise<EdgeRun>;
  steps: typeof import('./page-steps');
  /** Closes the socket with this code, as a browser that goes away does. */
  shut(code: number): void;
  /** The `exit` of the process. */
  exit(code: number): void;
  /** A request of a resource that the harness fails: one call of the harness that it does not await. */
  pausedRequest(requestId: string): void;
  /** A window that the page opens: its target, its entry in `/json/list` and, on `attachOpened`, its own channel. */
  openWindow(): void;
  /** An event on the channel of the window. */
  windowEvent(method: string, params: object): void;
  /** Closes only the channel of the window. */
  shutWindow(): void;
  /** `Target.targetDestroyed` of this target on the main channel. */
  targetDestroyed(targetId: string): void;
  /** The methods of the commands that arrived, in order. */
  sent: string[];
  /** The lines of `console.log`. */
  log: string[];
  /** The runs that the stand-in closes at the end; a test that has closed one itself takes it out. */
  runs: EdgeRun[];
}

const STAND_IN_PID = 999_999_996;
const STAND_IN_VERSION = '159.0.0.0-stand-in';
const STAND_IN_FACTS = String.raw`Edge pid 999999996, version 159\.0\.0\.0-stand-in`;
const STAND_IN_PAGE = { id: 'T1', type: 'page', url: 'about:blank', webSocketDebuggerUrl: 'ws://stand-in.invalid/' };
const STAND_IN_WINDOW = { id: 'W1', type: 'page', url: 'about:blank', webSocketDebuggerUrl: 'ws://stand-in.invalid/window' };
const AFTER = String.raw`\d+ ms after its start`;

const literal = (text: string): string => text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');

/** The message of the failure of `call`; a call that does not fail is an error. */
const failureOf = (call: Promise<unknown>): Promise<string> =>
  call.then(
    () => {
      throw new Error('the call did not fail');
    },
    (error: Error) => error.message,
  );

async function withStandIn(plan: StandInPlan, body: (standIn: StandIn) => Promise<void>): Promise<void> {
  let child: (EventEmitter & { pid?: number }) | null = null;
  let socket: StandInSocket | null = null;
  let windowSocket: StandInSocket | null = null;
  const targets = [STAND_IN_PAGE];
  const sent: string[] = [];
  const log: string[] = [];
  const runs: EdgeRun[] = [];
  const exit = (code: number): void => void child!.emit('exit', code, null);

  class StandInSocket extends EventTarget {
    readyState = 0;
    url = '';
    constructor(address: string) {
      super();
      if (address === STAND_IN_WINDOW.webSocketDebuggerUrl) windowSocket = this;
      else socket = this;
      queueMicrotask(() => {
        this.readyState = 1;
        this.dispatchEvent(new Event('open'));
      });
    }
    receive(message: object): void {
      queueMicrotask(() => void this.dispatchEvent(Object.assign(new Event('message'), { data: JSON.stringify(message) })));
    }
    send(text: string): void {
      const { id, method, params } = JSON.parse(text);
      sent.push(method);
      if (method === plan.silent) return;
      if (method === plan.errorOn) return this.receive({ id, error: { message: 'refused by the stand-in' } });
      if (method === 'Page.navigate') {
        this.url = params.url;
        if (plan.errorText !== undefined) return this.receive({ id, result: { errorText: plan.errorText } });
        if (plan.navigation === 'navigated') return this.receive({ id, result: {} });
        if (plan.navigation !== undefined && plan.navigation !== 'nothing') this.receive({ method: 'Fetch.requestPaused', params: { requestId: 'document', resourceType: 'Document', request: { url: params.url } } });
        return;
      }
      if (method === 'Fetch.fulfillRequest' && plan.refuse === true) return this.receive({ id, error: { message: 'refused by the stand-in' } });
      const results: Record<string, object> = {
        'Browser.getVersion': { product: `Edg/${STAND_IN_VERSION}` },
        'Page.addScriptToEvaluateOnNewDocument': { identifier: '1' },
        'Runtime.evaluate': plan.exception === undefined ? { result: { value: 0 } } : { result: {}, exceptionDetails: { text: plan.exception } },
      };
      this.receive({ id, result: results[method] ?? {} });
      if (method === 'Fetch.fulfillRequest' && plan.navigation === 'committed') this.receive({ method: 'Page.frameNavigated', params: { frame: { id: 'main', url: this.url } } });
      if (method === 'Browser.close') {
        this.shut(1006);
        if (plan.stays !== true) exit(0);
      }
    }
    shut(code: number): void {
      if (this.readyState === 3) return;
      this.readyState = 3;
      this.dispatchEvent(Object.assign(new Event('close'), { code }));
    }
    close(): void {
      this.shut(1000);
    }
  }

  vi.doMock('node:child_process', async (importOriginal) => {
    const original = await importOriginal<typeof import('node:child_process')>();
    return {
      ...original,
      spawn: (_command: string, args: readonly string[]) => {
        const started: EventEmitter & { pid?: number } = new EventEmitter();
        child = started;
        if (plan.noProcess === true) {
          setImmediate(() => started.emit('error', new Error('spawn stand-in')));
          return started;
        }
        started.pid = STAND_IN_PID;
        const profile = args.find((arg) => arg.startsWith('--user-data-dir='))!.slice('--user-data-dir='.length);
        writeFileSync(join(profile, 'DevToolsActivePort'), '9\n/devtools/browser/stand-in\n');
        return started;
      },
      // The tree of the stand-in is no process of the system: its "kill" is its exit, and no `taskkill` runs.
      execFileSync: (command: string, args: readonly string[], options: object) => {
        if (command !== 'taskkill' || args[1] !== String(STAND_IN_PID)) return original.execFileSync(command, args, options);
        if (plan.stays !== true) exit(1);
        return '';
      },
    };
  });
  vi.stubGlobal('fetch', async () => ({ json: async () => [...targets] }));
  vi.stubGlobal('WebSocket', StandInSocket);
  // Silent: the version of the stand-in must not be the last line `EDGE version=` of the log, which the gate reads.
  const silenced = vi.spyOn(console, 'log').mockImplementation((line: unknown) => void log.push(String(line)));
  vi.resetModules();
  try {
    const harness = await import('./harness');
    const steps = await import('./page-steps');
    await body({
      launch: async (options = {}) => {
        const started = await harness.launchEdge({ tempRoot: newRoot(), loadTimeoutMs: 500, ...options });
        runs.push(started);
        return started;
      },
      steps,
      shut: (code) => socket!.shut(code),
      exit,
      pausedRequest: (requestId) => socket!.receive({ method: 'Fetch.requestPaused', params: { requestId, resourceType: 'Image', request: { url: 'https://stand-in.invalid/image' } } }),
      openWindow: () => {
        targets.push(STAND_IN_WINDOW);
        socket!.receive({ method: 'Target.targetCreated', params: { targetInfo: { targetId: STAND_IN_WINDOW.id, type: 'page' } } });
      },
      windowEvent: (method, params) => windowSocket!.receive({ method, params }),
      shutWindow: () => windowSocket!.shut(1006),
      targetDestroyed: (targetId) => socket!.receive({ method: 'Target.targetDestroyed', params: { targetId } }),
      sent,
      log,
      runs,
    });
  } finally {
    try {
      for (const started of runs) await started.close();
    } finally {
      vi.doUnmock('node:child_process');
      vi.resetModules();
      vi.unstubAllGlobals();
      silenced.mockRestore();
    }
  }
}

const STOPS: Array<[string, StandInPlan, string]> = [
  ['before Fetch.requestPaused of the document', { navigation: 'nothing' }, 'no Fetch.requestPaused of the document'],
  ['before the answer to Fetch.fulfillRequest', { navigation: 'request', silent: 'Fetch.fulfillRequest' }, 'no answer to Fetch.fulfillRequest'],
  ['before the commit', { navigation: 'answered' }, 'no commit (Page.frameNavigated)'],
  ['after the commit', { navigation: 'committed' }, 'committed, no answer to Page.navigate'],
  ['at an error answer to Fetch.fulfillRequest', { navigation: 'request', refuse: true }, 'the answer to Fetch.fulfillRequest was an error'],
];

const lostNavigation = (stage: string): RegExp => new RegExp(`^cdp timeout: Page\\.navigate; ${STAND_IN_FACTS}, alive, ${AFTER}; navigation: ${literal(stage)}, ${AFTER}$`);

describe('L3 harness: the diagnosis of a red test (backlog-57)', () => {
  it.each(STOPS)('names the stage of a Page.navigate of openFixture that stops %s', async (_title, plan, stage) => {
    await withStandIn(plan, async ({ launch }) => {
      const current = await launch();
      const failure = await failureOf(current.openFixture({ driver: 'netflix', fixturesDir: REPO_FIXTURES }));
      expect(failure).toMatch(lostNavigation(stage));
      expect(failure).not.toMatch(/https?:|netflix/i);
    });
  });

  it('names the stage of a Page.navigate of openShell', async () => {
    await withStandIn({ navigation: 'answered' }, async ({ launch }) => {
      const dir = newRoot();
      writeFileSync(join(dir, 'index.html'), '<html><body></body></html>');
      const current = await launch();
      expect(await failureOf(current.openShell({ dir, bridge: '' }))).toMatch(lostNavigation('no commit (Page.frameNavigated)'));
    });
  });

  it('names the close code and the exit code of a process that ends after the close of its socket', async () => {
    await withStandIn({ silent: 'Runtime.evaluate' }, async ({ launch, shut, exit }) => {
      const current = await launch();
      const failure = failureOf(current.cdp.send('Runtime.evaluate', { expression: '1' }));
      shut(1006);
      setTimeout(() => exit(7), 100);
      expect(await failure).toMatch(new RegExp(`^cdp closed; socket code 1006; ${STAND_IN_FACTS}, exited with code 7, ${AFTER}$`));
    });
  });

  it('says alive for a socket that closes while the process lives, after a wait with a limit, for every wait that the close ends', async () => {
    await withStandIn({ silent: 'Runtime.evaluate' }, async ({ launch, shut, exit }) => {
      const current = await launch();
      const call = failureOf(current.cdp.send('Runtime.evaluate', { expression: '1' }));
      const message = failureOf(current.waitMessage(() => false));
      const target = failureOf(current.waitTargetClosed('none'));
      const closedAt = Date.now();
      shut(1006);
      const facts = `; socket code 1006; ${STAND_IN_FACTS}, alive, ${AFTER}$`;
      expect(await call).toMatch(new RegExp(`^cdp closed${facts}`));
      expect(await message).toMatch(new RegExp(`^the CDP socket closed before the page message${facts}`));
      expect(await target).toMatch(new RegExp(`^the CDP socket closed before Target\\.targetDestroyed of none${facts}`));
      expect(Date.now() - closedAt).toBeLessThan(EXIT_AFTER_CLOSE_MS + 2_000);
      // A call after the close has the same text.
      expect(await failureOf(current.cdp.send('Runtime.evaluate', { expression: '1' }))).toMatch(new RegExp(`^cdp closed${facts}`));
      // Before the cleanup, which would report a process that stays.
      exit(0);
    });
  });

  it('adds the facts to the wait of advancePageClock that the close ends', async () => {
    await withStandIn({}, async ({ launch, shut, exit, sent, steps }) => {
      const current = await launch();
      const failure = failureOf(steps.advancePageClock(current, 1_000));
      await vi.waitFor(() => expect(sent).toContain('Emulation.setVirtualTimePolicy'));
      shut(1006);
      exit(3);
      expect(await failure).toMatch(new RegExp(`^the CDP socket closed before Emulation\\.virtualTimeBudgetExpired; socket code 1006; ${STAND_IN_FACTS}, exited with code 3, ${AFTER}$`));
    });
  });

  it('adds the facts to the limits of its own waits, with no socket code for an open socket', async () => {
    await withStandIn({ silent: 'Fetch.failRequest' }, async ({ launch, pausedRequest }) => {
      const current = await launch();
      const facts = `; ${STAND_IN_FACTS}, alive, ${AFTER}$`;
      expect(await failureOf(current.waitMessage(() => false, 20))).toMatch(new RegExp(`^no page message for the predicate in 20 ms; got: \\(none\\)${facts}`));
      expect(await failureOf(current.waitTargetClosed('none', 20))).toMatch(new RegExp(`^Target\\.targetDestroyed of none did not come in 20 ms${facts}`));
      // A second call starts while `settle` waits for the first, so it is still in flight at the limit of `settle`.
      pausedRequest('first');
      await Promise.resolve();
      setTimeout(() => pausedRequest('second'), 300);
      expect(await failureOf(current.settle())).toMatch(new RegExp(`^\\d calls of the harness still wait for an answer after 500 ms${facts}`));
    });
  });

  it('says version unknown for a failure before Browser.getVersion', async () => {
    await withStandIn({ silent: 'Fetch.enable' }, async ({ launch }) => {
      expect(await failureOf(launch({ targetTimeoutMs: 300 }))).toMatch(new RegExp(`^cdp timeout: Fetch\\.enable; Edge pid 999999996, version unknown, alive, ${AFTER}$`));
    });
  });

  it('says pid unknown for a spawn that gave no process', async () => {
    await withStandIn({ noProcess: true }, async ({ launch }) => {
      expect(await failureOf(launch())).toMatch(new RegExp(`^Edge exited \\(code null, spawn stand-in\\) before DevToolsActivePort appeared: .*; Edge pid unknown, version unknown, failed to start, ${AFTER}$`));
    });
  });

  it('logs the version and the pid of its Edge, so a red assertion has them too, and leaves a refusal of the mode as it is', async () => {
    await withStandIn({}, async ({ launch, log }) => {
      const current = await launch();
      expect(log).toEqual([`EDGE version=${STAND_IN_VERSION}`, `EDGE pid=${STAND_IN_PID}`]);
      expect(() => current.cdp.send('Runtime.enable')).toThrow(/^AD-1: Runtime\.enable is never sent$/);
    });
  });

  it('reads the stage and the times at the failure, not after the wait for the exit', async () => {
    await withStandIn({ navigation: 'request', silent: 'Fetch.fulfillRequest' }, async ({ launch, shut, exit, sent }) => {
      const current = await launch({ loadTimeoutMs: 5_000 });
      const failure = failureOf(current.openFixture({ driver: 'netflix', fixturesDir: REPO_FIXTURES }));
      await vi.waitFor(() => expect(sent).toContain('Fetch.fulfillRequest'));
      shut(1006);
      // Within EXIT_AFTER_CLOSE_MS: the failure waits for it, and no time of the message holds this wait.
      setTimeout(() => exit(7), 1_500);
      const text = await failure;
      expect(text).toMatch(new RegExp(`^cdp closed; socket code 1006; ${STAND_IN_FACTS}, exited with code 7, ${AFTER}; navigation: no answer to Fetch\\.fulfillRequest, ${AFTER}$`));
      expect(Number(/(\d+) ms after its start$/.exec(text)![1])).toBeLessThan(1_400);
    });
  });

  it('counts the time of the navigation from the start of the navigation, apart from the age of Edge', async () => {
    await withStandIn({ navigation: 'nothing' }, async ({ launch }) => {
      const current = await launch();
      // Only to make the run older than the navigation; nothing waits for this time as a condition.
      await new Promise((done) => setTimeout(done, 1_000));
      const text = await failureOf(current.openFixture({ driver: 'netflix', fixturesDir: REPO_FIXTURES }));
      const [ofRun, ofNavigation] = [...text.matchAll(/(\d+) ms after its start/g)].map((found) => Number(found[1]));
      expect(ofNavigation).toBeGreaterThanOrEqual(450);
      expect(ofRun! - ofNavigation!).toBeGreaterThanOrEqual(900);
    });
  });

  it('adds the facts to a load that the close of the socket ends', async () => {
    await withStandIn({ navigation: 'navigated' }, async ({ launch, shut, exit, sent }) => {
      const current = await launch({ loadTimeoutMs: 5_000 });
      const failure = failureOf(current.openFixture({ driver: 'netflix', fixturesDir: REPO_FIXTURES }));
      await vi.waitFor(() => expect(sent).toContain('Page.navigate'));
      shut(1006);
      exit(5);
      expect(await failure).toMatch(new RegExp(`^the CDP socket closed before Page\\.loadEventFired; socket code 1006; ${STAND_IN_FACTS}, exited with code 5, ${AFTER}$`));
    });
  });

  it.each<[string, StandInPlan, string]>([
    ['a load event that does not come', { navigation: 'navigated' }, 'Page.loadEventFired did not come in 500 ms'],
    ['an errorText of Page.navigate', { errorText: 'net::ERR_FAILED' }, 'Page.navigate failed: net::ERR_FAILED'],
  ])('adds the facts to %s', async (_title, plan, start) => {
    await withStandIn(plan, async ({ launch }) => {
      const current = await launch();
      const failure = await failureOf(current.openFixture({ driver: 'netflix', fixturesDir: REPO_FIXTURES }));
      expect(failure).toMatch(new RegExp(`^${literal(start)}; ${STAND_IN_FACTS}, alive, ${AFTER}$`));
    });
  });

  it('adds the facts to an exception of the page at deliver and at waitAnimationsAtRest, and to a clock that is past', async () => {
    await withStandIn({ exception: 'boom' }, async ({ launch, steps }) => {
      const current = await launch();
      const facts = `; ${STAND_IN_FACTS}, alive, ${AFTER}$`;
      expect(await failureOf(current.deliver({}))).toMatch(new RegExp(`^deliver failed: boom${facts}`));
      expect(await failureOf(steps.waitAnimationsAtRest(current))).toMatch(new RegExp(`^waitAnimationsAtRest failed: boom${facts}`));
    });
    await withStandIn({}, async ({ launch, steps }) => {
      const current = await launch();
      expect(await failureOf(steps.advancePageClock(current, -1))).toMatch(new RegExp(`^the page clock is at 0 ms, past -1 ms; ${STAND_IN_FACTS}, alive, ${AFTER}$`));
    });
  });

  it('adds the facts to a cleanup that fails', async () => {
    await withStandIn({ stays: true }, async ({ launch, runs }) => {
      const current = await launch({ exitTimeoutMs: 200 });
      runs.length = 0;
      expect(await failureOf(current.close())).toMatch(new RegExp(`^Edge cleanup failed: the Edge process 999999996 did not exit; socket code 1006; ${STAND_IN_FACTS}, alive, ${AFTER}$`));
    });
  });

  it('names the stage of a real Edge whose request of the document gets no answer', async () => {
    run = await launchEdge({ tempRoot: newRoot(), loadTimeoutMs: 5_000 });
    const send = run.cdp.send.bind(run.cdp);
    // The answer for the document never leaves, so the request of the real Edge stays paused.
    run.cdp.send = (method, params, options) => (method === 'Fetch.fulfillRequest' ? new Promise(() => {}) : send(method, params, options));
    const failure = await failureOf(run.openFixture({ driver: 'netflix', fixturesDir: REPO_FIXTURES }));
    expect(failure).toMatch(new RegExp(`^cdp timeout: Page\\.navigate; Edge pid ${run.pid}, version ${literal(run.version)}, alive, ${AFTER}; navigation: no answer to Fetch\\.fulfillRequest, ${AFTER}$`));
  });

  it('names the exit code of a real Edge that is killed with a call in flight', async () => {
    run = await launchEdge({ tempRoot: newRoot() });
    const failure = failureOf(run.cdp.send('Runtime.evaluate', { expression: 'new Promise(() => {})', awaitPromise: true }));
    process.kill(run.pid);
    expect(await failure).toMatch(new RegExp(`^cdp closed; socket code 1006; Edge pid ${run.pid}, version ${literal(run.version)}, exited with code \\d+, ${AFTER}$`));
  });

  it('says alive for a real Edge whose socket the client closes with a call in flight', async () => {
    // The cleanup has no socket left to ask Edge to close: it waits this long and then kills the process.
    run = await launchEdge({ tempRoot: newRoot(), exitTimeoutMs: 1_000 });
    const failure = failureOf(run.cdp.send('Runtime.evaluate', { expression: 'new Promise(() => {})', awaitPromise: true }));
    run.cdp.close();
    // The subject of this case is `alive`, not the code. The DevTools server of Edge only queues its close frame and then drops the
    // connection, so the code is 1006 and not 1000 when that frame does not arrive (seen once in a gate run).
    expect(await failure).toMatch(new RegExp(`^cdp closed; socket code (?:1000|1006); Edge pid ${run.pid}, version ${literal(run.version)}, alive, ${AFTER}$`));
  });
});

// backlog-66: the page closes a window of its own while a call of the harness on the channel of that window has no answer yet. Only the
// stand-in gives both orders of the close of the channel and of `Target.targetDestroyed`.
describe('L3 harness: a window that went away (backlog-66)', () => {
  const FAVICON = 'https://site.l3.invalid/favicon.ico';
  const REQUEST = `opened page ${FAVICON}`;
  // Longer than the wait for `Target.targetDestroyed`, so `settle` sees its end.
  const PATIENT = { keepOpenedPages: true, loadTimeoutMs: 15_000 };

  /** A run with an attached window of the page. */
  async function openedRun({ launch, openWindow }: StandIn, options: Parameters<StandIn['launch']>[0]) {
    const current = await launch(options);
    openWindow();
    const opened = await current.attachOpened();
    return { current, opened };
  }

  /** A request of the window whose answer the harness has sent. */
  async function requested({ windowEvent, sent }: StandIn): Promise<void> {
    windowEvent('Fetch.requestPaused', { requestId: 'icon', resourceType: 'Other', request: { url: FAVICON } });
    await vi.waitFor(() => expect(sent).toContain('Fetch.failRequest'));
  }

  const handled = (): Promise<void> => new Promise((done) => setImmediate(done));

  it('has no error for a request when the channel closes before Target.targetDestroyed', async () => {
    await withStandIn({ silent: 'Fetch.failRequest' }, async (standIn) => {
      const { current, opened } = await openedRun(standIn, PATIENT);
      await requested(standIn);
      standIn.shutWindow();
      await handled();
      standIn.targetDestroyed(opened.targetId);
      await current.settle();
      expect(current.errors).toEqual([]);
    });
  });

  it('has no error for a request when Target.targetDestroyed comes before the close of the channel', async () => {
    await withStandIn({ silent: 'Fetch.failRequest' }, async (standIn) => {
      const { current, opened } = await openedRun(standIn, PATIENT);
      await requested(standIn);
      standIn.targetDestroyed(opened.targetId);
      await current.waitTargetClosed(opened.targetId);
      standIn.shutWindow();
      await current.settle();
      expect(current.errors).toEqual([]);
    });
  });

  it('has no error for the binding after a navigation of a window that goes away', async () => {
    const plan: StandInPlan = {};
    await withStandIn(plan, async (standIn) => {
      const { current, opened } = await openedRun(standIn, PATIENT);
      // The harness adds the binding again only when the window has one; from then on the stand-in does not answer it.
      await opened.send('Runtime.addBinding', { name: BINDING_NAME });
      plan.silent = 'Runtime.addBinding';
      const before = standIn.sent.length;
      standIn.windowEvent('Page.frameNavigated', { frame: { id: 'window', url: 'https://site.l3.invalid/window' } });
      await vi.waitFor(() => expect(standIn.sent.slice(before)).toContain('Runtime.addBinding'));
      standIn.shutWindow();
      await handled();
      standIn.targetDestroyed(opened.targetId);
      await current.settle();
      expect(current.errors).toEqual([]);
    });
  });

  it('keeps the error of a channel that closes while its window lives', async () => {
    await withStandIn({ silent: 'Fetch.failRequest' }, async (standIn) => {
      const { current } = await openedRun(standIn, PATIENT);
      await requested(standIn);
      standIn.shutWindow();
      await handled();
      standIn.targetDestroyed('another-window');
      await current.settle();
      expect(current.errors).toEqual([`${REQUEST}: cdp closed`]);
    });
  });

  it.each<[string, StandInPlan, string]>([
    ['a call past its limit', { silent: 'Fetch.failRequest' }, 'cdp timeout: Fetch.failRequest'],
    ['an error of Edge', { errorOn: 'Fetch.failRequest' }, 'refused by the stand-in'],
  ])('keeps the error of %s when the window goes away afterwards', async (_title, plan, text) => {
    await withStandIn(plan, async (standIn) => {
      const { current, opened } = await openedRun(standIn, { keepOpenedPages: true });
      await requested(standIn);
      await vi.waitFor(() => expect(current.errors).toEqual([`${REQUEST}: ${text}`]));
      standIn.targetDestroyed(opened.targetId);
      standIn.shutWindow();
      await current.waitTargetClosed(opened.targetId);
      await current.settle();
      expect(current.errors).toEqual([`${REQUEST}: ${text}`]);
    });
  });
});

// The sources: no Edge. The harness has no copy of what the host owns (AD-19): the expression of `deliver` and the parameters of the keys are
// read from the file `host-literals.json`. The wrapper of the script is the one thing that the file does not hold, so it is copied, and these
// checks read the C# sources and the golden text of the host: a change on one side only fails here.
describe('L3 harness: the sources agree with the host', () => {
  const repoRoot = fileURLToPath(new URL('../../../', import.meta.url));
  const read = (path: string): string => readFileSync(join(repoRoot, path), 'utf8');
  const harness = read('web/page/edge/harness.ts');
  const literals = readHostLiterals();

  it('has no own copy of the expression of deliver or of the key parameters', () => {
    // Written as pieces: this file must not hold the texts either.
    for (const text of ['deliver.' + 'prefix', 'deliver.' + 'suffix', 'dispatch' + 'Event(', 'windowsVirtual' + 'KeyCode', 'nativeVirtual' + 'KeyCode', 'const d={' + 'json:']) {
      expect(harness.includes(text), text).toBe(false);
    }
    for (const name of Object.keys(literals.trustedPageKeys)) {
      for (const quote of ["'", '"', '`']) expect(harness.includes(`${quote}${name}${quote}`), `${quote}${name}${quote}`).toBe(false);
    }
  });

  it('reads the transport from the file: the suffix has the event, the keys are the three of the page', () => {
    expect(literals.deliver.suffix).toContain(`'${DELIVER_EVENT}'`);
    expect(Object.keys(literals.trustedPageKeys).sort()).toEqual(['ArrowLeft', 'ArrowRight', 'Space']);
  });

  it('has the wrapper of BrowserLaunch.BuildInitScript and the binding name of the host', () => {
    const launch = read('src/MediaStation.App/Hosts/Browser/BrowserLaunch.cs');
    expect(launch).toContain('PageConfigParameter = "__msPageConfig"');
    expect(launch).toContain('$"(function ({PageConfigParameter}) {{\\n{runtimeSource}\\n}})({config});"');
    const keys = ['["binding"]', '["deliverEvent"]', '["service"]', '["driverVersion"]', '["pointer"]'].map((key) => launch.indexOf(key));
    expect(keys.every((at) => at >= 0), 'every config key is in BrowserLaunch.cs').toBe(true);
    expect([...keys].sort((a, b) => a - b)).toEqual(keys);
    expect(read('src/MediaStation.Core/Contracts/PageMessages.cs')).toContain(`BindingName = "${BINDING_NAME}"`);
    expect(BINDING_NAME).toBe('__msBridge');
    expect(DELIVER_EVENT).toBe('__msDeliver');
  });

  it('builds the same script as the golden text of the host test', () => {
    const golden = read('tests/MediaStation.Core.Tests/BrowserHostTests.Launch.cs');
    expect(golden).toContain('"(function (__msPageConfig) {\\n// banner\\n(() => { go(__msPageConfig); })();\\n\\n})({\\"binding\\":\\"__msBridge\\",\\"deliverEvent\\":\\"__msDeliver\\",\\"service\\":\\"netflix\\",\\"driverVersion\\":\\"0.0.0\\",\\"pointer\\":\\"blocked\\"});"');
    expect(buildInitScript('// banner\n(() => { go(__msPageConfig); })();\n', { service: 'netflix', driverVersion: '0.0.0' })).toBe(
      '(function (__msPageConfig) {\n// banner\n(() => { go(__msPageConfig); })();\n\n})({"binding":"__msBridge","deliverEvent":"__msDeliver","service":"netflix","driverVersion":"0.0.0","pointer":"blocked"});',
    );
  });

  it('builds the same script of a website tile as the golden text of the host test', () => {
    const golden = read('tests/MediaStation.Core.Tests/BrowserHostTests.Website.cs');
    expect(golden).toContain('"(function (__msPageConfig) {\\n(config) => {}\\n})({\\"binding\\":\\"__msBridge\\"});"');
    expect(buildWebsiteScript('(config) => {}')).toBe('(function (__msPageConfig) {\n(config) => {}\n})({"binding":"__msBridge"});');
  });

  it('puts the link of the sheet and the script that waits for it before the first body, in any case, or at the start', () => {
    const head = '<link rel="stylesheet" href="https://x.test/__ms-l3/layout.css"><script>/* L3: the parser waits here for the sheet */</script>';
    expect(withLayoutLink('<html><BODY a>x</BODY>', 'https://x.test/__ms-l3/layout.css')).toBe(`<html>${head}<BODY a>x</BODY>`);
    expect(withLayoutLink('<p>x</p>', 'https://x.test/__ms-l3/layout.css')).toBe(`${head}<p>x</p>`);
  });
});
