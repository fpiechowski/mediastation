// L3 (AD-19): the harness on the fixture of the Netflix driver, in a real headless Edge. The file is outside `tsc` (see harness.ts).
// Run by `npm run test:edge`. A missing `msedge.exe` fails these tests; none of them skips.
import { existsSync, mkdtempSync, readdirSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { afterEach, describe, expect, it } from 'vitest';
import { BINDING_NAME, buildInitScript, DELIVER_EVENT, edgeProcessesOf, findEdge, launchEdge, readHostLiterals, readRuntimeSource, withLayoutLink, type EdgeRun } from './harness';

const SERVICE_IMAGE = 'https://www.netflix.com/l3-probe-image.png';
const SERVICE_FRAME = 'https://www.netflix.com/l3-probe-frame';
const FOREIGN_FRAME = 'https://other-origin.l3-probe.invalid/frame';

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

// The fixture with one image and two frames added: one on the origin of the service, one on another origin.
function withResources(html: string): string {
  const extra = `<img id="probe-image" src="${SERVICE_IMAGE}"><iframe id="probe-frame-a" src="${SERVICE_FRAME}"></iframe><iframe id="probe-frame-b" src="${FOREIGN_FRAME}"></iframe>`;
  return html.includes('</body>') ? html.replace('</body>', `${extra}</body>`) : html + extra;
}

describe('L3 harness: the fixture under the origin of the service', () => {
  it('shows the fixture at the address of the service and fails every other request', async () => {
    run = await launchEdge({ tempRoot: newRoot() });
    const body = await run.openFixture({ driver: 'netflix', edit: withResources });

    expect(await run.cdp.evaluate('location.href')).toBe('https://www.netflix.com/browse');
    const expectedCount = (body.match(/data-uia=/g) ?? []).length;
    expect(expectedCount).toBeGreaterThan(0);
    expect(await run.cdp.evaluate("document.querySelectorAll('[data-uia]').length")).toBe(expectedCount);

    const fulfilled = run.requests.filter((request) => request.decision === 'fulfill');
    // The document of the fixture and its sheet (4.4); nothing else is fulfilled.
    expect(fulfilled).toHaveLength(2);
    expect(fulfilled[0]).toMatchObject({ url: 'https://www.netflix.com/browse', resourceType: 'Document', sessionId: undefined });
    expect(fulfilled[1]).toMatchObject({ url: 'https://www.netflix.com/__ms-l3/layout.css', resourceType: 'Stylesheet', sessionId: undefined });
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
    await run.openFixture({ driver: 'netflix' });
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

  it('puts the link of the sheet before the first body, in any case, or at the start', () => {
    const link = '<link rel="stylesheet" href="https://x.test/__ms-l3/layout.css">';
    expect(withLayoutLink('<html><BODY a>x</BODY>', 'https://x.test/__ms-l3/layout.css')).toBe(`<html>${link}<BODY a>x</BODY>`);
    expect(withLayoutLink('<p>x</p>', 'https://x.test/__ms-l3/layout.css')).toBe(`${link}<p>x</p>`);
  });
});
