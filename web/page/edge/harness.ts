// Harness L3 (AD-19): headless Edge on a fixture, with no account, no window and no foreground. It starts `msedge.exe` with the flags of
// AD-1 (no `--kiosk`, plus `--headless=new`) on a profile in a temp folder and with `--remote-debugging-port=0`, reads the port from
// `DevToolsActivePort`, connects the CDP client of the tools in the mode `fixture` and holds every request of the page: only the
// document of the fixture is fulfilled (under the origin of the service), everything else fails with `BlockedByClient`.
// The file is outside `tsc` (tsconfig.json: exclude): it needs the API of Node and the project has no `@types/node`.
// Vitest transpiles it. Only `*.edge.test.ts` files import it (run by `npm run test:edge`); `npm test` does not touch them.
//
// The harness waits for an event or for a state (the port file, `/json/list`, `Page.loadEventFired`, the `exit` of the process, the list
// of the processes of the profile), each with an upper limit, never for a fixed time as the condition (DW-463).
import { execFileSync, spawn } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { Cdp, selectPageTarget } from '../../../tools/cdp.mjs';

export interface EdgeLaunchOptions {
  /** The path of `msedge.exe`. Without it, the first existing one of `edgeCandidates()`. */
  edgePath?: string;
  /** The folder in which the folder of the run is made. Default: the temp folder of the system. */
  tempRoot?: string;
  portFileTimeoutMs?: number;
  targetTimeoutMs?: number;
  loadTimeoutMs?: number;
  exitTimeoutMs?: number;
  processesTimeoutMs?: number;
}

export interface OpenFixtureOptions {
  /** The driver folder in `web/page/drivers/`, for example `netflix`. */
  driver: string;
  /** The file in `fixtures/` of the driver. Default: `browse.html`. */
  file?: string;
  /** The address of the document. Default: the `startUrl` of the manifest of the driver. */
  url?: string;
  /** Changes the text of the fixture before it is served. */
  edit?: (html: string) => string;
}

export interface RequestRecord {
  url: string;
  resourceType: string;
  /** Empty for the session of the page; the session of a child target otherwise. */
  sessionId: string | undefined;
  decision: 'fulfill' | 'fail';
}

/** A child target that auto-attach gave to the harness (a frame of another process, a worker) and the commands the harness sent in its session, in order. */
export interface ChildRecord {
  type: string;
  url: string;
  waitingForDebugger: boolean;
  steps: string[];
}

export interface EdgeProcess {
  pid: number;
  /** `MainWindowHandle` of the process: 0 when it has no top-level window. */
  window: number;
}

export interface EdgeRun {
  cdp: any;
  args: string[];
  port: number;
  profileDir: string;
  runDir: string;
  /** The number after the last `/` of `product` of `Browser.getVersion`. */
  version: string;
  pid: number;
  /** Every paused request with the decision of the harness. */
  requests: RequestRecord[];
  /** The `targetId` of every target that the harness closed. */
  closedTargets: string[];
  /** Every child target that was attached, with the steps that the harness did in its session. */
  children: ChildRecord[];
  /** Every error of a send in the handlers of the harness (a failed `Fetch` of a child target, a failed decision). */
  errors: string[];
  openFixture(options: OpenFixtureOptions): Promise<string>;
  /** Waits for `Target.targetDestroyed` of this target. */
  waitTargetClosed(targetId: string, timeoutMs?: number): Promise<void>;
  /** Idempotent. Closes Edge and removes the folder of the run; throws when a process or the folder stays. */
  close(): Promise<void>;
}

const DEFAULTS = { portFileTimeoutMs: 30_000, targetTimeoutMs: 15_000, loadTimeoutMs: 15_000, exitTimeoutMs: 10_000, processesTimeoutMs: 15_000 };
const FIXTURE_PATTERNS = [{ urlPattern: '*' }];
const AUTO_ATTACH = { autoAttach: true, waitForDebuggerOnStart: true, flatten: true };
const DRIVERS_DIR = fileURLToPath(new URL('../drivers/', import.meta.url));

function pause(ms: number): Promise<void> {
  return new Promise((done) => setTimeout(done, ms));
}

/** The places of `msedge.exe`, as `tools/check-checks-module.ps1` looks for it. */
export function edgeCandidates(): string[] {
  return [process.env['ProgramFiles(x86)'], process.env['ProgramFiles'], process.env['LOCALAPPDATA']]
    .filter((root): root is string => typeof root === 'string' && root !== '')
    .map((root) => join(root, 'Microsoft', 'Edge', 'Application', 'msedge.exe'));
}

/** The first existing candidate. No file is an error that names every path tried, never a skip. */
export function findEdge(candidates: readonly string[] = edgeCandidates()): string {
  const found = candidates.find((path) => existsSync(path));
  if (found === undefined) throw new Error(`msedge.exe not found; tried: ${candidates.join(', ') || '(no candidate path)'}`);
  return found;
}

/** The flags of AD-1 without `--kiosk`, plus `--headless=new`; the port is always 0 (the real one is in `DevToolsActivePort`). */
export function edgeArguments(profileDir: string): string[] {
  return ['--headless=new', `--user-data-dir=${profileDir}`, '--remote-debugging-port=0', '--no-first-run', '--no-default-browser-check', '--autoplay-policy=no-user-gesture-required', 'about:blank'];
}

/** The `msedge.exe` processes whose command line holds `dir` (case does not matter), each with its `MainWindowHandle`. */
export function edgeProcessesOf(dir: string): EdgeProcess[] {
  // An empty folder would match every msedge.exe of the machine, and the cleanup kills what this list gives.
  if (dir.trim() === '') throw new Error('edgeProcessesOf: the folder is required');
  const script = [
    // A failed query must fail the call: an empty list would read as "no process stays".
    "$ErrorActionPreference = 'Stop'",
    '$d = $env:MS_L3_RUN_DIR',
    "$found = @(Get-CimInstance Win32_Process -Filter \"Name='msedge.exe'\" -ErrorAction Stop | Where-Object { $_.CommandLine -and $_.CommandLine.IndexOf($d, [StringComparison]::OrdinalIgnoreCase) -ge 0 } | ForEach-Object {",
    '  $w = 0; $p = Get-Process -Id $_.ProcessId -ErrorAction SilentlyContinue; if ($p) { $w = [int64]$p.MainWindowHandle }',
    '  [pscustomobject]@{ pid = [int]$_.ProcessId; window = $w } })',
    'ConvertTo-Json -InputObject $found -Compress',
  ].join('\n');
  const text = execFileSync('powershell.exe', ['-NoProfile', '-NonInteractive', '-Command', script], { env: { ...process.env, MS_L3_RUN_DIR: dir }, encoding: 'utf8', windowsHide: true, timeout: 60_000 }).trim();
  const parsed = text === '' ? [] : JSON.parse(text);
  return (Array.isArray(parsed) ? parsed : [parsed]) as EdgeProcess[];
}

function killTree(pid: number): void {
  try {
    execFileSync('taskkill', ['/PID', String(pid), '/T', '/F'], { stdio: 'ignore', windowsHide: true, timeout: 10_000 });
  } catch {
    // The process is gone already, or taskkill could not reach it; the check of the process list after it decides.
  }
}

function message(error: unknown): string {
  return error instanceof Error ? error.message : String(error);
}

/** Starts headless Edge and returns the run. A failure of any step cleans up the process and the folder before it throws. */
export async function launchEdge(options: EdgeLaunchOptions = {}): Promise<EdgeRun> {
  const limits = { ...DEFAULTS, ...Object.fromEntries(Object.entries(options).filter(([key, value]) => key in DEFAULTS && value !== undefined)) } as typeof DEFAULTS;
  // A limit that is not a positive number would never expire (NaN) or skip a wait: refuse it before anything starts.
  for (const [key, value] of Object.entries(limits)) {
    if (typeof value !== 'number' || !Number.isFinite(value) || value <= 0) throw new Error(`launchEdge: ${key} must be a positive number (got ${String(value)})`);
  }
  // The path is checked before the folder of the run exists, so a missing Edge leaves nothing behind.
  const edgePath = options.edgePath === undefined ? findEdge() : options.edgePath;
  if (!existsSync(edgePath)) throw new Error(`msedge.exe not found: ${edgePath}`);

  const runDir = mkdtempSync(join(options.tempRoot ?? tmpdir(), 'ms-l3-edge-'));
  const profileDir = join(runDir, 'profile');
  mkdirSync(profileDir);
  const args = edgeArguments(profileDir);

  const requests: RequestRecord[] = [];
  const closedTargets: string[] = [];
  const children: ChildRecord[] = [];
  const errors: string[] = [];
  const pendingCalls = new Set<Promise<unknown>>();
  const destroyed = new Set<string>();
  const destroyedWaiters = new Map<string, Array<() => void>>();
  const loadWaiters: Array<() => void> = [];
  let fixture: { url: string; body: string } | null = null;
  let cdp: any = null;
  let gateOpen = false;
  let exitInfo: { code: number | null; signal: string | null; error?: unknown } | null = null;
  let closing: Promise<void> | null = null;

  const child = spawn(edgePath, args, { stdio: 'ignore', windowsHide: true });
  const exited = new Promise<void>((done) => {
    child.once('exit', (code, signal) => {
      exitInfo = { code, signal };
      done();
    });
    child.once('error', (error) => {
      exitInfo = { code: null, signal: null, error };
      done();
    });
  });
  const waitExit = (ms: number): Promise<boolean> =>
    new Promise((done) => {
      if (exitInfo !== null) return done(true);
      const timer = setTimeout(() => done(false), ms);
      void exited.then(() => {
        clearTimeout(timer);
        done(true);
      });
    });

  // A call whose answer the harness does not await: its error goes to the list, and `settle` lets a test wait for it.
  const track = (call: Promise<unknown>, what: string): void => {
    const tracked = call.catch((error) => {
      errors.push(`${what}: ${message(error)}`);
    });
    pendingCalls.add(tracked);
    void tracked.then(() => pendingCalls.delete(tracked));
  };
  // Each call has its own limit, but a page that keeps sending requests adds new ones: the wait as a whole has a limit too.
  const settle = async (): Promise<void> => {
    const until = Date.now() + limits.loadTimeoutMs;
    while (pendingCalls.size > 0) {
      const left = until - Date.now();
      if (left <= 0) throw new Error(`${pendingCalls.size} calls of the harness still wait for an answer after ${limits.loadTimeoutMs} ms`);
      let timer: ReturnType<typeof setTimeout> | undefined;
      await Promise.race([Promise.allSettled([...pendingCalls]), new Promise<void>((done) => (timer = setTimeout(done, left)))]);
      clearTimeout(timer);
    }
  };

  const shutdown = async (): Promise<void> => {
    const problems: string[] = [];
    // Without an open gate nothing tells Edge to close, so waiting for its exit would only spend the limit: the tree is killed at once.
    let asked = false;
    if (cdp !== null && gateOpen && exitInfo === null) {
      try {
        asked = true;
        await cdp.send('Browser.close', {}, { timeoutMs: limits.exitTimeoutMs });
      } catch {
        // The socket may close before the answer; the exit of the process is what counts.
      }
    }
    if (!asked || !(await waitExit(limits.exitTimeoutMs))) {
      // A spawn that failed has no pid and nothing to kill.
      if (exitInfo === null && child.pid !== undefined) killTree(child.pid);
      if (!(await waitExit(limits.exitTimeoutMs))) problems.push(`the Edge process ${child.pid} did not exit`);
    }
    if (cdp !== null) cdp.close();
    // The child processes of Edge may outlive the main one for a moment: wait for the list of the processes of this profile.
    // From half of the limit on, every process still on the list is killed on each pass; at the deadline once more.
    let alive: EdgeProcess[] | null = null;
    let listError: unknown = null;
    const halfway = Date.now() + limits.processesTimeoutMs / 2;
    const deadline = Date.now() + limits.processesTimeoutMs;
    for (;;) {
      try {
        alive = edgeProcessesOf(runDir);
        listError = null;
      } catch (error) {
        // A failed list is unknown, not empty: try again until the deadline.
        alive = null;
        listError = error;
      }
      if (alive !== null && alive.length === 0) break;
      const late = Date.now() >= deadline;
      if (alive !== null && (late || Date.now() >= halfway)) for (const stray of alive) killTree(stray.pid);
      if (late) break;
      await pause(200);
    }
    if (alive === null) {
      problems.push(`the list of Edge processes of ${runDir} failed: ${message(listError)}`);
      // The list never answered: kill the tree of the main process again before the folder is removed.
      if (child.pid !== undefined) killTree(child.pid);
    } else if (alive.length > 0) {
      problems.push(`msedge.exe processes of ${runDir} stay: ${alive.map((stray) => stray.pid).join(', ')}`);
    }
    rmSync(runDir, { recursive: true, force: true, maxRetries: 20, retryDelay: 100 });
    if (existsSync(runDir)) problems.push(`the folder of the run stays: ${runDir}`);
    if (problems.length > 0) throw new Error(`Edge cleanup failed: ${problems.join('; ')}`);
  };
  const close = (): Promise<void> => (closing ??= shutdown());

  try {
    // The port is only in the file of the profile. Wait for it, for the exit of the process, or for the limit.
    const portFile = join(profileDir, 'DevToolsActivePort');
    const fileDeadline = Date.now() + limits.portFileTimeoutMs;
    let port = 0;
    for (;;) {
      if (exitInfo !== null) {
        const info = exitInfo as NonNullable<typeof exitInfo>;
        throw new Error(`Edge exited (code ${info.code}${info.error === undefined ? '' : `, ${message(info.error)}`}) before DevToolsActivePort appeared: ${edgePath}`);
      }
      if (existsSync(portFile)) {
        let text = '';
        try {
          text = readFileSync(portFile, 'utf8');
        } catch {
          // Edge may still hold the file while it writes it: read it again on the next pass.
        }
        const lines = text.split(/\r?\n/);
        if (lines.length >= 2 && /^\d+$/.test(lines[0] ?? '') && Number(lines[0]) > 0) {
          port = Number(lines[0]);
          break;
        }
      }
      if (Date.now() >= fileDeadline) throw new Error(`DevToolsActivePort did not appear in ${limits.portFileTimeoutMs} ms: ${portFile}`);
      await pause(Math.min(50, Math.max(1, fileDeadline - Date.now())));
    }

    // The page target: the rule of DW-409 on `/json/list`, waited for until the list has one.
    const targetDeadline = Date.now() + limits.targetTimeoutMs;
    let selected: { id: string; type: string; url: string; webSocketDebuggerUrl?: string };
    let knownPages: string[];
    for (;;) {
      if (exitInfo !== null) {
        const info = exitInfo as NonNullable<typeof exitInfo>;
        throw new Error(`Edge exited (code ${info.code}) before a page target appeared in /json/list`);
      }
      try {
        // One request may use only the time left, so the whole wait stays within its limit.
        const signal = AbortSignal.timeout(Math.max(1, targetDeadline - Date.now()));
        const list = (await (await fetch(`http://127.0.0.1:${port}/json/list`, { signal })).json()) as Array<{ id: string; type: string; url: string; webSocketDebuggerUrl?: string }>;
        selected = selectPageTarget(list);
        knownPages = list.filter((target) => target.type === 'page').map((target) => target.id);
        if (selected.webSocketDebuggerUrl === undefined) throw new Error('the page target has no webSocketDebuggerUrl');
        break;
      } catch (error) {
        if (Date.now() >= targetDeadline) throw new Error(`no page target in ${limits.targetTimeoutMs} ms: ${message(error)}`);
        await pause(100);
      }
    }

    // Every call has a time limit: a stalled Edge must reach the cleanup below, not hang the start.
    const startLimit = { timeoutMs: limits.targetTimeoutMs };
    const callLimit = { timeoutMs: limits.loadTimeoutMs };
    // The limit of the open asks its own socket to close, so no late client opens after the open lost to the limit.
    cdp = await Cdp.open(selected.webSocketDebuggerUrl, 'fixture', {}, { timeoutMs: limits.targetTimeoutMs });

    // Listeners first, before the command that the events answer.
    cdp.on('Fetch.requestPaused', (params: any, sessionId?: string) => {
      const fulfil = sessionId === undefined && params.resourceType === 'Document' && fixture !== null && params.request.url === fixture.url;
      requests.push({ url: params.request.url, resourceType: params.resourceType, sessionId, decision: fulfil ? 'fulfill' : 'fail' });
      const call = fulfil
        ? cdp.send(
            'Fetch.fulfillRequest',
            {
              requestId: params.requestId,
              responseCode: 200,
              responseHeaders: [{ name: 'Content-Type', value: 'text/html; charset=utf-8' }],
              body: Buffer.from(fixture!.body, 'utf8').toString('base64'),
            },
            callLimit,
          )
        : cdp.send('Fetch.failRequest', { requestId: params.requestId, errorReason: 'BlockedByClient' }, { sessionId, ...callLimit });
      track(call, `${fulfil ? 'fulfill' : 'fail'} ${params.request.url}`);
    });
    cdp.on('Target.targetCreated', (params: any) => {
      const info = params.targetInfo;
      // A page that was not in the list when the page target was chosen, and is not that target, is closed (AD-19).
      if (info.type !== 'page' || knownPages.includes(info.targetId) || info.targetId === selected.id) return;
      // Recorded before the answer: `Target.targetDestroyed` may come first, and a test that waited for it reads this list.
      closedTargets.push(info.targetId);
      track(cdp.send('Target.closeTarget', { targetId: info.targetId }, callLimit), `closeTarget ${info.targetId}`);
    });
    cdp.on('Target.targetDestroyed', (params: any) => {
      destroyed.add(params.targetId);
      for (const wake of destroyedWaiters.get(params.targetId) ?? []) wake();
    });
    // A child target (a frame of another origin, a worker) waits for the debugger. It gets `Fetch` and auto-attach in its own
    // session first, then it runs. When that fails, it is not resumed and the error is on the list of the harness.
    cdp.on('Target.attachedToTarget', (params: any) => {
      const childSession = params.sessionId as string;
      const record: ChildRecord = { type: params.targetInfo?.type ?? '', url: params.targetInfo?.url ?? '', waitingForDebugger: params.waitingForDebugger === true, steps: [] };
      children.push(record);
      const step = async (method: string, stepParams: object): Promise<void> => {
        await cdp.send(method, stepParams, { sessionId: childSession, ...callLimit });
        record.steps.push(method);
      };
      track(
        (async () => {
          await step('Fetch.enable', { patterns: FIXTURE_PATTERNS });
          await step('Target.setAutoAttach', AUTO_ATTACH);
          if (record.waitingForDebugger) await step('Runtime.runIfWaitingForDebugger', {});
        })(),
        `child target ${params.targetInfo?.url ?? childSession}`,
      );
    });
    cdp.on('Page.loadEventFired', (_params: unknown, sessionId?: string) => {
      if (sessionId !== undefined) return;
      for (const wake of loadWaiters.splice(0)) wake();
    });

    // The gate: `Fetch.enable` with the pattern `*` is the first command and it goes before any navigation.
    await cdp.send('Fetch.enable', { patterns: FIXTURE_PATTERNS }, startLimit);
    gateOpen = true;
    await cdp.send('Target.setDiscoverTargets', { discover: true }, startLimit);
    await cdp.send('Target.setAutoAttach', AUTO_ATTACH, startLimit);
    await cdp.send('Page.enable', {}, startLimit);
    const product = (await cdp.send('Browser.getVersion', {}, startLimit)).product as string;
    const version = product.slice(product.lastIndexOf('/') + 1);
    console.log(`EDGE version=${version}`);

    const openFixture = async ({ driver, file = 'browse.html', url, edit }: OpenFixtureOptions): Promise<string> => {
      const driverDir = join(DRIVERS_DIR, driver);
      const manifest = JSON.parse(readFileSync(join(driverDir, 'manifest.json'), 'utf8')) as { startUrl: string };
      const original = readFileSync(join(driverDir, 'fixtures', file), 'utf8');
      const body = edit === undefined ? original : edit(original);
      fixture = { url: url ?? manifest.startUrl, body };
      let timer: ReturnType<typeof setTimeout> | undefined;
      const wake = (): void => {
        clearTimeout(timer);
        doneLoad();
      };
      let doneLoad: () => void = () => {};
      const loaded = new Promise<void>((done, fail) => {
        doneLoad = done;
        timer = setTimeout(() => fail(new Error(`Page.loadEventFired did not come in ${limits.loadTimeoutMs} ms`)), limits.loadTimeoutMs);
        loadWaiters.push(wake);
        void cdp.closed.then(() => {
          clearTimeout(timer);
          fail(new Error('the CDP socket closed before Page.loadEventFired'));
        });
      });
      loaded.catch(() => {});
      try {
        const navigation = await cdp.send('Page.navigate', { url: fixture.url }, callLimit);
        if (navigation.errorText) throw new Error(`Page.navigate failed: ${navigation.errorText}`);
      } catch (error) {
        // No load comes for a failed navigation: drop the waiter and its timer, so a later load does not wake it.
        clearTimeout(timer);
        const at = loadWaiters.indexOf(wake);
        if (at >= 0) loadWaiters.splice(at, 1);
        throw error;
      }
      await loaded;
      await settle();
      return body;
    };

    const waitTargetClosed = (targetId: string, timeoutMs = limits.targetTimeoutMs): Promise<void> =>
      new Promise((done, fail) => {
        if (destroyed.has(targetId)) return done();
        const waiters = destroyedWaiters.get(targetId) ?? [];
        const drop = (): void => {
          clearTimeout(timer);
          const at = waiters.indexOf(wake);
          if (at >= 0) waiters.splice(at, 1);
        };
        const wake = (): void => {
          drop();
          done();
        };
        const timer = setTimeout(() => {
          drop();
          fail(new Error(`Target.targetDestroyed of ${targetId} did not come in ${timeoutMs} ms`));
        }, timeoutMs);
        waiters.push(wake);
        destroyedWaiters.set(targetId, waiters);
        // A browser that went away sends no event: fail at once, not at the limit.
        void cdp.closed.then(() => {
          drop();
          fail(new Error(`the CDP socket closed before Target.targetDestroyed of ${targetId}`));
        });
      });

    return { cdp, args, port, profileDir, runDir, version, pid: child.pid as number, requests, closedTargets, children, errors, openFixture, waitTargetClosed, close };
  } catch (error) {
    try {
      await close();
    } catch (cleanupError) {
      throw new Error(`${message(error)} (and ${message(cleanupError)})`, { cause: error });
    }
    throw error;
  }
}
