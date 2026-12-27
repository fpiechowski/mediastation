// Harness L3 (AD-19): headless Edge on a fixture, with no account, no window and no foreground. It starts `msedge.exe` with the flags of
// AD-1 (no `--kiosk`, plus `--headless=new`) on a profile in a temp folder and with `--remote-debugging-port=0`, reads the port from
// `DevToolsActivePort`, connects the CDP client of the tools in the mode `fixture` and holds every request of the page: only the
// document of the fixture is fulfilled (under the origin of the service), everything else fails with `BlockedByClient`.
// Edge gets the environment of the caller without `__COMPAT_LAYER`: with it Edge starts itself again and the first process ends with code 0 (4.25).
// The file is checked by `tsc -p tsconfig.edge.json` (part of `npm run typecheck`): it needs the API of Node, so it has its own project with `@types/node`; `tsconfig.json` excludes it. The client is typed by `tools/cdp.d.mts`.
// Vitest transpiles it. Only `*.edge.test.ts` files import it (run by `npm run test:edge`); `npm test` does not touch them.
//
// The injection and the transport are those of the host (AD-7, AD-19): `openFixture` registers the bundle `web/page/dist/runtime.js`
// in the wrapper of `BrowserLaunch.BuildInitScript`, the binding `__msBridge` is added after the gate and again after every navigation
// of the main frame (`BrowserHost.Cdp.cs`, `BrowserHost.PageMessages.cs`), `deliver` sends an envelope with `Runtime.evaluate`, and a
// `trustedKey` message of the page gets a `keyDown` and a `keyUp` only for a key of the list of the host. The expression of `deliver` and the
// parameters of the keys are not written here: they come from `web/contracts/host/host-literals.json` (made by `npm run contracts`).
// The page gets the sheet `fixtures/layout.css` of the driver through `Fetch` at `<origin>/__ms-l3/layout.css`: only size and place.
// A script after the link makes the parser wait for that sheet, so a sheet that loads applies before the `body` is there (4.26).
// The HTML files come from `fixtures/` of the driver, or from the folder in `MS_FIXTURE_DIR` when the variable is set (AD-19, "fresh dump", ticket 4.5);
// the sheet stays the one of the repo, so one sheet works for the fixtures of the repo and for a fresh dump.
// `openShell` (ticket 4.18) gives the page the BUILT Shell (`web/shell/dist`) through the same `Fetch` gate, under the helper origin
// `https://shell.l3.invalid`, at 1920x1080 and scale 1; the test brings its own bridge script and no page bundle runs in that document.
// `openFixture` drops the script of an earlier open of the run and, after an `openShell`, the override of the window (ticket 4.23).
// A run with `website: true` (tickets 2.1 and 2.3, AD-31) is the browser of an own website tile: no bundle, and `openWebsite`
// registers the small script `web/page/dist/website.js` in the isolated world `website.worldName`, with the binding in that world
// (`executionContextName`), as the host does, and serves the pages that the test gives as text under `https://site.l3.invalid`.
// With `registerAfterLoad` the script comes after the first load, without the binding, as at the adoption of a running tile.
// A website run also turns on the focus emulation of the page: a headless page has no window focus, so `focus()` gives no focus events,
// while the window of a tile is in the foreground. It is a step of the harness, not a command of the host.
// The harness records the file of every fixture whose document it fulfilled (`servedFixtures`, `takeServedFixtures`); `fixtureCase`
// compares that record with the files that a case declares (ticket 4.23).
//
// The harness waits for an event or for a state (the port file, `/json/list`, `Page.loadEventFired`, the `exit` of the process, the list
// of the processes of the profile), each with an upper limit, never for a fixed time as the condition (DW-463).
//
// An error of the harness says what was true when it failed (`explain`, backlog-57). It starts with the old text and adds the pid and
// the version of Edge, whether the process lives or how it ended, the time since its start and, after the socket closed, its close code.
// A failed `Page.navigate` also names the stage that the navigation reached. The added text has no address, title or content of a page.
// Only the path of an error waits for something new: after the close of the socket, `explain` waits for the `exit` of the process.
import { execFileSync, spawn } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, statSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { extname, join, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import { Cdp, envWithoutCompatLayer, selectPageTarget } from '../../../tools/cdp.mjs';
import type { DispatchKeyParams, HostLiterals } from '../../contracts/host-literals';
import { STAGE_HEIGHT, STAGE_WIDTH } from '../../shell/src/stage';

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
  /** The browser of a website tile (AD-31): the binding of the run is the one of the isolated world. Only such a run has `openWebsite`. */
  website?: boolean;
  /** Leaves the pages that the page opens (the harness closes them otherwise), so that `attachOpened` can connect to one. */
  keepOpenedPages?: boolean;
}

export interface OpenWebsiteOptions {
  /** The HTML of each page by its path (`/a`), served under `SITE_ORIGIN`; any other request fails. */
  pages: Readonly<Record<string, string>>;
  /** The page to open first. */
  path: string;
  /** As the adoption of the host: the script is registered only after the first load, and the binding only after the next navigation. */
  registerAfterLoad?: boolean;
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
  /** The folder with the fixture files and `layout.css`. Default: the HTML from `fixtureSource(driver)`, the sheet from `fixtures/` of the driver. */
  fixturesDir?: string;
}

export interface OpenShellOptions {
  /** The folder of the built Shell. Default: `web/shell/dist` (`npm run build:shell`). */
  dir?: string;
  /** The script that runs in the document before the Shell: it gives the Shell its `window.chrome.webview` (the transport of the host is not part of L3). */
  bridge: string;
  /** PNG images by their full address (the image hosts of the Shell); every other address outside the Shell still fails. */
  images?: Readonly<Record<string, Buffer>>;
}

/** An envelope that the page sent through the binding, as the page wrote it (parsed). */
export interface PageMessage {
  v: number;
  type: string;
  id: string | null;
  payload: any;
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

// How the process of Edge ended: `exit` gives `code` and `signal`, `error` (a failed spawn) gives `error`.
interface ExitInfo {
  code: number | null;
  signal: string | null;
  error?: unknown;
}

/** The channel to a page that the page of a website run opened: a connection of its own, as the host has one for each window. */
export interface OpenedPage {
  targetId: string;
  /** Sends one command; its method goes to `sentMethods` of the run. */
  send(method: string, params?: object): Promise<any>;
  /** Every message of this page (the binding), parsed, in order of arrival. */
  messages: PageMessage[];
}

export interface EdgeRun {
  cdp: Cdp;
  args: string[];
  port: number;
  profileDir: string;
  runDir: string;
  /** The number after the last `/` of `product` of `Browser.getVersion`. */
  version: string;
  pid: number;
  /** Every paused request with the decision of the harness. */
  requests: RequestRecord[];
  /** The `file` of every fixture whose document the harness fulfilled, in order; a reload adds the name again. */
  servedFixtures: string[];
  /** The `targetId` of every target that the harness closed. */
  closedTargets: string[];
  /** Every child target that was attached, with the steps that the harness did in its session. */
  children: ChildRecord[];
  /** Every error of a send in the handlers of the harness (a failed `Fetch` of a child target, a failed decision). */
  errors: string[];
  /** Every message of the page (the binding), parsed, in order of arrival. A payload that is no JSON goes to `errors`. */
  messages: PageMessage[];
  /** The parameters of every `Input.dispatchKeyEvent` that the harness sent for a `trustedKey` message: a `keyDown`, then a `keyUp`. */
  dispatchedKeys: DispatchKeyParams[];
  /** The key of every `trustedKey` message that is not on the list of the host. No input is sent for it. */
  rejectedKeys: string[];
  /**
   * Opens a fixture of a driver under the address of the service, with the page bundle. The script and the override of the window of an
   * earlier `openShell` of the run are dropped first. Returns the text of the served document.
   */
  openFixture(options: OpenFixtureOptions): Promise<string>;
  /**
   * Opens the built Shell: its files come through `Fetch.fulfillRequest` under `SHELL_ORIGIN` (any other request fails), the window is
   * `STAGE_WIDTH` x `STAGE_HEIGHT` at scale 1, `bridge` runs before the Shell, and the page bundle is not registered. A folder with no
   * `index.html` is an error before any CDP command. Returns the address of the document.
   */
  openShell(options: OpenShellOptions): Promise<string>;
  /** Opens a page of a website tile with one `Page.navigate`, as the host does. Returns the address. An error outside a `website` run. */
  openWebsite(options: OpenWebsiteOptions): Promise<string>;
  /** The method of every CDP command that the run sent, in order. */
  sentMethods: string[];
  /** The first message (also one that came before the call) for which `predicate` is true. Wakes on a message; fails at the limit. */
  waitMessage(predicate: (message: PageMessage) => boolean, timeoutMs?: number): Promise<PageMessage>;
  /** Sends an envelope like the host: one `Runtime.evaluate`. Returns the value of the expression (the result of the page: `handled`, ...). */
  deliver(envelope: unknown): Promise<unknown>;
  /** Sends an `action` envelope (`{ key, repeat }`) with a new id. Returns the id and the result of `deliver`. */
  sendAction(key: string, repeat?: boolean): Promise<{ id: string; result: unknown }>;
  /** Waits until every call that the harness did not await has an answer (a decision of `Fetch`, a key, the binding). */
  settle(): Promise<void>;
  /** Waits for `Target.targetDestroyed` of this target. */
  waitTargetClosed(targetId: string, timeoutMs?: number): Promise<void>;
  /**
   * Connects to the first page that the page opened (a run with `keepOpenedPages`). The channel has its own `Fetch` gate, which serves the
   * pages of `openWebsite` and fails every other request. As the host does, it adds the binding again after every navigation of the main
   * frame. A call of this channel whose answer the harness does not await gives no error when it ends with `cdp closed` and the window
   * itself went away (`Target.targetDestroyed`); every other error of it goes to `errors`.
   */
  attachOpened(timeoutMs?: number): Promise<OpenedPage>;
  /** The error with the facts of the run after its old text; an error that has them already comes back as it is. */
  explain(error: unknown): Promise<Error>;
  /** Idempotent. Closes Edge and removes the folder of the run; throws when a process or the folder stays. */
  close(): Promise<void>;
}

const DEFAULTS = { portFileTimeoutMs: 30_000, targetTimeoutMs: 15_000, loadTimeoutMs: 15_000, exitTimeoutMs: 10_000, processesTimeoutMs: 15_000 };
const FIXTURE_PATTERNS = [{ urlPattern: '*' }];
const AUTO_ATTACH = { autoAttach: true, waitForDebuggerOnStart: true, flatten: true };
const DRIVERS_DIR = fileURLToPath(new URL('../drivers/', import.meta.url));
const HOST_LITERALS_FILE = fileURLToPath(new URL('../../contracts/host/host-literals.json', import.meta.url));
const RUNTIME_FILE = fileURLToPath(new URL('../dist/runtime.js', import.meta.url));
const WEBSITE_FILE = fileURLToPath(new URL('../dist/website.js', import.meta.url));

/** `PageProtocol.BindingName` of the host (`PageMessages.cs`). A test of the sources checks that the two agree. */
export const BINDING_NAME = '__msBridge';
/** The event of the transport (AD-7): the host writes it in the suffix of `deliver` and in the config of the bundle. */
export const DELIVER_EVENT = '__msDeliver';
/** `BrowserLaunch.PageConfigParameter`: the name of the parameter of the wrapper that the bundle reads. */
export const PAGE_CONFIG_PARAMETER = '__msPageConfig';
/** The sheet of the fixtures: the page asks for it at this path under the origin of the fixture (AD-19). */
export const LAYOUT_PATH = '/__ms-l3/layout.css';
/** The helper origin of the built Shell (`.invalid`, RFC 6761: it never resolves, so a request that skipped `Fetch` would reach no network). */
export const SHELL_ORIGIN = 'https://shell.l3.invalid';
/** The helper origin of the pages of `openWebsite`, as `SHELL_ORIGIN`. */
export const SITE_ORIGIN = 'https://site.l3.invalid';
/**
 * How long `explain` waits, after the close of the socket, for the `exit` of the process: the `exit` of an Edge that ended comes after
 * the close (measured 17 to 164 ms), and without the wait it would read as `alive`.
 */
export const EXIT_AFTER_CLOSE_MS = 2_000;
/**
 * How long a call of the channel of an opened window that ended with `cdp closed` waits for `Target.targetDestroyed` of that window
 * (backlog-66). Under the default limit of `settle` (`loadTimeoutMs`): with a smaller one, `settle` ends first. Only a real error pays
 * the whole wait. The value is not measured: it has room for a loaded runner.
 */
const GONE_AFTER_CLOSE_MS = 5_000;
// The stages of a navigation before the commit (the others name the command of the answer to the document).
const NO_REQUEST = 'no Fetch.requestPaused of the document';
const NO_COMMIT = 'no commit (Page.frameNavigated)';
const COMMITTED = 'committed, no answer to Page.navigate';
/** The folder of the built Shell, as `npm run build:shell` writes it. */
export const SHELL_DIR = fileURLToPath(new URL('../../shell/dist/', import.meta.url));
/** The files of the built Shell that are served, by extension, with their types (the list of `tools/check-shell-long-title.ps1`). */
export const SHELL_TYPES: Readonly<Record<string, string>> = {
  '.html': 'text/html; charset=utf-8',
  '.js': 'text/javascript; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.woff2': 'font/woff2',
  '.woff': 'font/woff',
  '.svg': 'image/svg+xml',
};

/** The folder in `MS_FIXTURE_DIR`, resolved from the working folder; `null` when the variable is unset, empty or only spaces. Read at each call, never at import. */
export function fixtureEnvDir(): string | null {
  const value = process.env['MS_FIXTURE_DIR'];
  if (value === undefined || value.trim() === '') return null;
  const dir = resolve(value.trim());
  // A variable that names no folder is a failure and not a way to run the repo fixtures: the run would say nothing about the fresh dump.
  if (!existsSync(dir) || !statSync(dir).isDirectory()) throw new Error(`MS_FIXTURE_DIR is not a folder: ${dir}`);
  return dir;
}

/** The folder of the HTML fixtures of a run: `MS_FIXTURE_DIR` when it is set (`fromEnv`), else `fixtures/` of the driver. */
export function fixtureSource(driver: string): { dir: string; fromEnv: boolean } {
  const dir = fixtureEnvDir();
  return dir === null ? { dir: join(DRIVERS_DIR, driver, 'fixtures'), fromEnv: false } : { dir, fromEnv: true };
}

// The record of every run of this module. `fixtureCase` has no run (the body of a case starts it), so it reads the record here.
const servedLog: string[] = [];

/** The files of the fixtures whose documents the runs served since the last call, in order. The call empties the record. */
export function takeServedFixtures(): string[] {
  return servedLog.splice(0);
}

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

// An error that has the facts of its run already. It has no name of its own: the log reads it as an `Error`.
class ExplainedError extends Error {}

/** The literals of the host transport (AD-19). A missing file is an error that names the file and the command, never a skip. */
export function readHostLiterals(path: string = HOST_LITERALS_FILE): HostLiterals {
  if (!existsSync(path)) throw new Error(`host-literals.json not found: ${path}; run \`npm run contracts\` in web/`);
  return JSON.parse(readFileSync(path, 'utf8')) as HostLiterals;
}

/** The bundle of the page, as `npm run build:page` writes it. A missing file is an error that names the file and the command. */
export function readRuntimeSource(path: string = RUNTIME_FILE): string {
  if (!existsSync(path)) throw new Error(`runtime.js not found: ${path}; run \`npm run build:page\` in web/`);
  return readFileSync(path, 'utf8');
}

/** The script of a website tile, as `npm run build:page` writes it. A missing file is an error that names the file and the command. */
export function readWebsiteSource(path: string = WEBSITE_FILE): string {
  if (!existsSync(path)) throw new Error(`website.js not found: ${path}; run \`npm run build:page\` in web/`);
  return readFileSync(path, 'utf8');
}

/** The source of `Page.addScriptToEvaluateOnNewDocument` of a website tile: the same text as `BrowserLaunch.BuildWebsiteScript`. */
export function buildWebsiteScript(source: string): string {
  return `(function (${PAGE_CONFIG_PARAMETER}) {\n${source}\n})(${JSON.stringify({ binding: BINDING_NAME })});`;
}

/** `index.html` of the built Shell. A missing file is an error that names the file and the command, never a skip. */
export function readShellIndex(dir: string = SHELL_DIR): string {
  const path = join(dir, 'index.html');
  if (!existsSync(path)) throw new Error(`index.html of the built Shell not found: ${path}; run \`npm run build:shell\` in web/`);
  return readFileSync(path, 'utf8');
}

/**
 * The file of the folder that answers a request of the main session, or `null` (the request then fails). Only the origin `SHELL_ORIGIN`
 * is served; `/` is `index.html`; the file must lie in the folder, exist and have an extension of `SHELL_TYPES`.
 */
export function shellFileFor(url: string, dir: string = SHELL_DIR): string | null {
  let parsed: URL;
  let relative: string;
  try {
    parsed = new URL(url);
    relative = decodeURIComponent(parsed.pathname);
  } catch {
    return null;
  }
  if (parsed.origin !== SHELL_ORIGIN) return null;
  relative = relative.replace(/^\/+/, '');
  if (relative === '') relative = 'index.html';
  const root = resolve(dir);
  const file = resolve(root, relative);
  // Windows paths do not care about case; a file outside the folder (`..`, a backslash, a drive) never matches.
  if (!file.toLowerCase().startsWith(root.toLowerCase() + (root.endsWith(sep) ? '' : sep))) return null;
  if (!Object.hasOwn(SHELL_TYPES, extname(file).toLowerCase())) return null;
  try {
    return statSync(file).isFile() ? file : null;
  } catch {
    return null;
  }
}

/** The script of `Page.addScriptToEvaluateOnNewDocument`: the same text as `BrowserLaunch.BuildInitScript`, with the pointer policy `blocked`. */
export function buildInitScript(runtimeSource: string, { service, driverVersion }: { service: string; driverVersion: string | null }): string {
  const config = JSON.stringify({ binding: BINDING_NAME, deliverEvent: DELIVER_EVENT, service, driverVersion, pointer: 'blocked' });
  return `(function (${PAGE_CONFIG_PARAMETER}) {\n${runtimeSource}\n})(${config});`;
}

/**
 * Adds the link to the sheet and a script before the first `<body` (case does not matter), or at the start when the text has none.
 * The sheet comes late (through `Fetch`) and the parser does not wait for a link. It does wait before it runs an inline script, so the
 * `body` of the fixture comes into the document only after the sheet (4.26). The script must have text: an empty one does not block.
 * A sheet that fails releases the parser too: the page loads with no layout.
 */
export function withLayoutLink(html: string, sheetUrl: string): string {
  const head = `<link rel="stylesheet" href="${sheetUrl}"><script>/* L3: the parser waits here for the sheet */</script>`;
  const at = html.search(/<body/i);
  return at < 0 ? head + html : html.slice(0, at) + head + html.slice(at);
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
  // The files of the host and of the bundle are read before Edge starts: a missing one fails here, with nothing to clean up.
  const { deliver: deliverLiterals, trustedPageKeys, website: websiteLiterals } = readHostLiterals();
  const { prefix: deliverPrefix, suffix: deliverSuffix } = deliverLiterals;
  const runtimeSource = readRuntimeSource();
  const websiteSource = options.website === true ? readWebsiteSource() : '';

  const runDir = mkdtempSync(join(options.tempRoot ?? tmpdir(), 'ms-l3-edge-'));
  const profileDir = join(runDir, 'profile');
  mkdirSync(profileDir);
  const args = edgeArguments(profileDir);

  const requests: RequestRecord[] = [];
  const servedFixtures: string[] = [];
  const closedTargets: string[] = [];
  const openedTargets: string[] = [];
  const openedChannels: Cdp[] = [];
  const children: ChildRecord[] = [];
  const errors: string[] = [];
  const messages: PageMessage[] = [];
  const dispatchedKeys: DispatchKeyParams[] = [];
  const rejectedKeys: string[] = [];
  const messageWaiters = new Set<() => void>();
  const pendingCalls = new Set<Promise<unknown>>();
  const destroyed = new Set<string>();
  const destroyedWaiters = new Map<string, Array<() => void>>();
  const loadWaiters: Array<() => void> = [];
  // `sheetUrl` and `css`: the sheet of the fixture; `css` is null when the folder has no `layout.css` (the request then fails).
  let fixture: { file: string; url: string; body: string; sheetUrl: string; css: string | null } | null = null;
  // The built Shell of `openShell`: its folder; `fixture` and `shell` are never both set.
  let shell: { dir: string; images: Readonly<Record<string, Buffer>> } | null = null;
  // The pages of `openWebsite`; never set together with `fixture` or `shell`.
  let site: Readonly<Record<string, string>> | null = null;
  const website = options.website === true;
  // Whether the binding of a website tile goes to every new document: `false` until `openWebsite` adds it or, after
  // `registerAfterLoad`, until the script is registered (the host adds no binding before the first navigation of an adopted tile).
  let websiteBinding = false;
  const sentMethods: string[] = [];
  let initScriptId: string | null = null;
  // Whether `openShell` set the override of the window and no `openFixture` cleared it since.
  let metricsOverride = false;
  let cdp: Cdp | null = null;
  let gateOpen = false;
  let exitInfo: ExitInfo | null = null;
  // `exitInfo` is set only in the callbacks of the child. `tsc` does not see that and narrows it to `null` after the first read, so the loops read it through this function.
  const exitState = (): ExitInfo | null => exitInfo;
  let closing: Promise<void> | null = null;

  // The version is unknown until Edge answered `Browser.getVersion`.
  let edgeVersion: string | null = null;
  // The navigation in flight or the last one, with the stage that it reached.
  let navigation: { url: string; stage: string; startedAt: number } | null = null;
  const startedAt = Date.now();

  // The rule of the environment is the one of the tools (see the head of the file).
  const child = spawn(edgePath, args, { env: envWithoutCompatLayer(), stdio: 'ignore', windowsHide: true });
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

  // The wait for the `exit` after the close of the socket: one for the whole run.
  let exitAfterClose: Promise<boolean> | null = null;
  const explain = async (error: unknown): Promise<Error> => {
    if (error instanceof ExplainedError) return error;
    const text = message(error);
    // The time is the one of the failure, without the wait below.
    const failedAfter = Date.now() - startedAt;
    const closed = (cdp !== null && cdp.closeCode !== null) || text.startsWith('cdp closed');
    if (closed && exitState() === null) await (exitAfterClose ??= waitExit(EXIT_AFTER_CLOSE_MS));
    const info = exitState();
    const state =
      info === null ? 'alive' : info.error !== undefined ? 'failed to start' : info.code !== null ? `exited with code ${info.code}` : `exited with signal ${info.signal}`;
    const socket = closed ? `socket code ${cdp?.closeCode ?? 'unknown'}; ` : '';
    const facts = `${socket}Edge pid ${child.pid ?? 'unknown'}, version ${edgeVersion ?? 'unknown'}, ${state}, ${failedAfter} ms after its start`;
    return new ExplainedError(`${text}; ${facts}`, { cause: error });
  };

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
      if (left <= 0) throw await explain(new Error(`${pendingCalls.size} calls of the harness still wait for an answer after ${limits.loadTimeoutMs} ms`));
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
    for (const channel of openedChannels) channel.close();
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
    if (problems.length > 0) throw await explain(new Error(`Edge cleanup failed: ${problems.join('; ')}`));
  };
  const close = (): Promise<void> => (closing ??= shutdown());

  try {
    // The port is only in the file of the profile. Wait for it, for the exit of the process, or for the limit.
    const portFile = join(profileDir, 'DevToolsActivePort');
    const fileDeadline = Date.now() + limits.portFileTimeoutMs;
    let port = 0;
    for (;;) {
      const info = exitState();
      if (info !== null) {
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
      const info = exitState();
      if (info !== null) {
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
    // The keys that the client lets through as input are the keys of the host (`trustedPageKeys`): the list is not written here.
    const client = await Cdp.open(selected.webSocketDebuggerUrl, 'fixture', { trustedKeys: Object.keys(trustedPageKeys) }, { timeoutMs: limits.targetTimeoutMs });
    cdp = client;
    // A lost call (`cdp closed`, `cdp timeout: ...`) gets the facts of the run; an error of Edge and a refusal of the mode (thrown by
    // `send` itself) pass as they are. `Browser.close` is the call of the cleanup, which ignores its error: it gets no wait.
    const send = client.send.bind(client);
    client.send = (method, params, options) => {
      sentMethods.push(method);
      const reply = send(method, params, options);
      if (method === 'Browser.close') return reply;
      return reply.catch(async (error: unknown) => {
        const text = message(error);
        if (!text.startsWith('cdp closed') && !text.startsWith('cdp timeout:')) throw error;
        // The stage and its time are those of the failure: read before `explain` may wait for the `exit`.
        const reached = method === 'Page.navigate' && navigation !== null ? `; navigation: ${navigation.stage}, ${Date.now() - navigation.startedAt} ms after its start` : '';
        const failure = await explain(error);
        throw reached === '' ? failure : new ExplainedError(`${failure.message}${reached}`, { cause: error });
      });
    };

    // The binding of a website tile: only in the isolated world of its script (AD-31).
    const websiteBindingParams = { name: BINDING_NAME, executionContextName: websiteLiterals.worldName };

    /** The text of the page of `openWebsite` that the paused request asks for, or `null`. */
    const siteDocument = (params: any): string | null => {
      if (site === null || params.resourceType !== 'Document') return null;
      const address = new URL(params.request.url);
      return address.origin === SITE_ORIGIN && Object.hasOwn(site, address.pathname) ? site[address.pathname]! : null;
    };

    // Listeners first, before the command that the events answer.
    client.on('Fetch.requestPaused', (params: any, sessionId?: string) => {
      // Two requests of the page get an answer: the document of the fixture and, when the folder has one, its sheet.
      let served: { type: string; text: string } | { type: string; bytes: Buffer } | null =
        sessionId !== undefined || fixture === null
          ? null
          : params.resourceType === 'Document' && params.request.url === fixture.url
            ? { type: 'text/html; charset=utf-8', text: fixture.body }
            : params.resourceType === 'Stylesheet' && params.request.url === fixture.sheetUrl && fixture.css !== null
              ? { type: 'text/css; charset=utf-8', text: fixture.css }
              : null;
      // The built Shell: a file of its folder under the helper origin, for the main session only; any other request fails.
      if (sessionId === undefined && shell !== null) {
        const file = shellFileFor(params.request.url, shell.dir);
        if (Object.hasOwn(shell.images, params.request.url)) served = { type: 'image/png', bytes: shell.images[params.request.url]! };
        if (file !== null) {
          try {
            served = { type: SHELL_TYPES[extname(file).toLowerCase()]!, bytes: readFileSync(file) };
          } catch (error) {
            errors.push(`read ${file}: ${message(error)}`);
          }
        }
      }
      // A page of a website run: only the documents that the test gave, for the main session only.
      const page = sessionId === undefined ? siteDocument(params) : null;
      if (page !== null) served = { type: 'text/html; charset=utf-8', text: page };
      requests.push({ url: params.request.url, resourceType: params.resourceType, sessionId, decision: served !== null ? 'fulfill' : 'fail' });
      // Only the document of a fixture counts as its file, not the sheet (a Shell has no fixture: `fixture` is null then).
      if (served !== null && fixture !== null && params.resourceType === 'Document') {
        servedFixtures.push(fixture.file);
        servedLog.push(fixture.file);
      }
      const call =
        served !== null
          ? client.send(
              'Fetch.fulfillRequest',
              {
                requestId: params.requestId,
                responseCode: 200,
                responseHeaders: [{ name: 'Content-Type', value: served.type }],
                body: ('bytes' in served ? served.bytes : Buffer.from(served.text, 'utf8')).toString('base64'),
              },
              callLimit,
            )
          : client.send('Fetch.failRequest', { requestId: params.requestId, errorReason: 'BlockedByClient' }, { sessionId, ...callLimit });
      track(call, `${served !== null ? 'fulfill' : 'fail'} ${params.request.url}`);
      // The document of the navigation: its stage moves with the answer, but never back from a commit that came first.
      const current = navigation;
      if (current !== null && current.stage === NO_REQUEST && sessionId === undefined && params.resourceType === 'Document' && params.request.url === current.url) {
        const command = served !== null ? 'Fetch.fulfillRequest' : 'Fetch.failRequest';
        const waiting = `no answer to ${command}`;
        current.stage = waiting;
        const move = (stage: string) => (): void => {
          if (current.stage === waiting) current.stage = stage;
        };
        void call.then(move(NO_COMMIT), move(`the answer to ${command} was an error`));
      }
    });
    // The binding does not pass to a new document without `Runtime.enable` (AD-1): the host adds it again after every navigation of the
    // main frame (a frame without a session and without `parentId`), and so does the harness. A failure goes to `errors`.
    client.on('Page.frameNavigated', (params: any, sessionId?: string) => {
      if (sessionId !== undefined || params.frame?.parentId !== undefined) return;
      if (navigation !== null && navigation.stage !== NO_REQUEST && params.frame?.url === navigation.url) navigation.stage = COMMITTED;
      if (!website) track(client.send('Runtime.addBinding', { name: BINDING_NAME }, callLimit), 'addBinding after navigation');
      else if (websiteBinding) track(client.send('Runtime.addBinding', websiteBindingParams, callLimit), 'addBinding after navigation');
    });
    // A message of the page. The record of a `trustedKey` (the key sent or rejected) is made here, in the listener, before the keys
    // are sent, so a test that waits for the message finds the record. A key of the list gets its `keyDown` and `keyUp` one after the other.
    client.on('Runtime.bindingCalled', (params: any, sessionId?: string) => {
      if (sessionId !== undefined || params.name !== BINDING_NAME) return;
      let parsed: PageMessage;
      try {
        parsed = JSON.parse(params.payload) as PageMessage;
      } catch (error) {
        errors.push(`binding payload is no JSON: ${message(error)}`);
        return;
      }
      // `null` or a number is JSON, but no envelope: it goes to the errors, so a wait on `message.type` never reads a hole.
      if (parsed === null || typeof parsed !== 'object') {
        errors.push(`binding payload is no envelope: ${String(params.payload).slice(0, 80)}`);
        return;
      }
      messages.push(parsed);
      // The host sends no key for a website tile (AD-31), whatever its script says.
      if (parsed.type === 'trustedKey' && !website) {
        const key = parsed.payload?.key;
        if (typeof key === 'string' && Object.hasOwn(trustedPageKeys, key)) {
          const { keyDown, keyUp } = trustedPageKeys[key]!;
          dispatchedKeys.push(keyDown, keyUp);
          track(client.send('Input.dispatchKeyEvent', keyDown, callLimit), `key down ${key}`);
          track(client.send('Input.dispatchKeyEvent', keyUp, callLimit), `key up ${key}`);
        } else {
          rejectedKeys.push(String(key));
        }
      }
      for (const wake of [...messageWaiters]) wake();
    });
    client.on('Target.targetCreated', (params: any) => {
      const info = params.targetInfo;
      // A page that was not in the list when the page target was chosen, and is not that target, is closed (AD-19).
      if (info.type !== 'page' || knownPages.includes(info.targetId) || info.targetId === selected.id) return;
      if (options.keepOpenedPages === true) {
        openedTargets.push(info.targetId);
        return;
      }
      // Recorded before the answer: `Target.targetDestroyed` may come first, and a test that waited for it reads this list.
      closedTargets.push(info.targetId);
      track(client.send('Target.closeTarget', { targetId: info.targetId }, callLimit), `closeTarget ${info.targetId}`);
    });
    client.on('Target.targetDestroyed', (params: any) => {
      destroyed.add(params.targetId);
      for (const wake of destroyedWaiters.get(params.targetId) ?? []) wake();
    });
    // A child target (a frame of another origin, a worker) waits for the debugger. It gets `Fetch` and auto-attach in its own
    // session first, then it runs. When that fails, it is not resumed and the error is on the list of the harness.
    client.on('Target.attachedToTarget', (params: any) => {
      const childSession = params.sessionId as string;
      const record: ChildRecord = { type: params.targetInfo?.type ?? '', url: params.targetInfo?.url ?? '', waitingForDebugger: params.waitingForDebugger === true, steps: [] };
      children.push(record);
      const step = async (method: string, stepParams: object): Promise<void> => {
        await client.send(method, stepParams, { sessionId: childSession, ...callLimit });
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
    client.on('Page.loadEventFired', (_params: unknown, sessionId?: string) => {
      if (sessionId !== undefined) return;
      for (const wake of loadWaiters.splice(0)) wake();
    });

    // The gate: `Fetch.enable` with the pattern `*` is the first command and it goes before any navigation.
    await client.send('Fetch.enable', { patterns: FIXTURE_PATTERNS }, startLimit);
    gateOpen = true;
    await client.send('Target.setDiscoverTargets', { discover: true }, startLimit);
    await client.send('Target.setAutoAttach', AUTO_ATTACH, startLimit);
    // The order of the host (`BrowserHost.Cdp.cs`): the binding, then `Page.enable`, then the script (in `openFixture`).
    // The browser of a website tile gets its binding in `openWebsite` (AD-31).
    if (!website) await client.send('Runtime.addBinding', { name: BINDING_NAME }, startLimit);
    await client.send('Page.enable', {}, startLimit);
    const product = (await client.send('Browser.getVersion', {}, startLimit)).product as string;
    const version = product.slice(product.lastIndexOf('/') + 1);
    edgeVersion = version;
    console.log(`EDGE version=${version}`);
    // A line of its own: the gate reads the version from a line with nothing after it.
    console.log(`EDGE pid=${child.pid}`);

    const openFixture = async ({ driver, file = 'browse.html', url, edit, fixturesDir }: OpenFixtureOptions): Promise<string> => {
      const driverDir = join(DRIVERS_DIR, driver);
      const manifest = JSON.parse(readFileSync(join(driverDir, 'manifest.json'), 'utf8')) as { service: string; startUrl: string; driverVersion: string };
      // The option `fixturesDir` takes the HTML and the sheet from one folder; else the HTML comes from the source of the run and the sheet from the repo.
      const folder = fixturesDir ?? fixtureSource(driver).dir;
      const sheetFolder = fixturesDir ?? join(driverDir, 'fixtures');
      const original = readFileSync(join(folder, file), 'utf8');
      const fixtureUrl = url ?? manifest.startUrl;
      const sheetUrl = new URL(LAYOUT_PATH, fixtureUrl).href;
      const sheetFile = join(sheetFolder, 'layout.css');
      const edited = edit === undefined ? original : edit(original);
      const body = withLayoutLink(edited, sheetUrl);
      fixture = { file, url: fixtureUrl, body, sheetUrl, css: existsSync(sheetFile) ? readFileSync(sheetFile, 'utf8') : null };
      shell = null;
      site = null;
      // The script of the page runs in every new document, as in the host; the one of an earlier open of this run goes first,
      // so the runtime is never started twice in a document.
      await dropInitScript();
      // The override of an earlier `openShell` goes too: the fixture has the window of the browser, not the stage of the Shell.
      if (metricsOverride) {
        await client.send('Emulation.clearDeviceMetricsOverride', {}, callLimit);
        metricsOverride = false;
      }
      const source = buildInitScript(runtimeSource, { service: manifest.service, driverVersion: manifest.driverVersion });
      initScriptId = (await client.send('Page.addScriptToEvaluateOnNewDocument', { source }, callLimit)).identifier as string;
      await navigateAndLoad(fixture.url);
      return body;
    };

    // The script of an earlier open (the bundle of a fixture or the bridge of a Shell) goes first, so no document gets two of them.
    const dropInitScript = async (): Promise<void> => {
      if (initScriptId === null) return;
      await client.send('Page.removeScriptToEvaluateOnNewDocument', { identifier: initScriptId }, callLimit);
      initScriptId = null;
    };

    // `Page.navigate`, then the wait for `Page.loadEventFired` of the main frame (an event, with a limit) and for the calls of the harness.
    const navigateAndLoad = async (url: string): Promise<void> => {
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
        void client.closed.then(() => {
          clearTimeout(timer);
          fail(new Error('the CDP socket closed before Page.loadEventFired'));
        });
      });
      loaded.catch(() => {});
      // As the address of a paused request and of a committed frame: normalised, with no fragment.
      navigation = { url: new URL(url).href.split('#')[0]!, stage: NO_REQUEST, startedAt: Date.now() };
      try {
        const answer = await client.send('Page.navigate', { url }, callLimit);
        if (answer.errorText) throw new Error(`Page.navigate failed: ${answer.errorText}`);
        await loaded;
        await settle();
      } catch (error) {
        // No load comes for a failed navigation: drop the waiter and its timer, so a later load does not wake it.
        clearTimeout(timer);
        const at = loadWaiters.indexOf(wake);
        if (at >= 0) loadWaiters.splice(at, 1);
        throw await explain(error);
      }
    };

    const openShell = async ({ dir = SHELL_DIR, bridge, images = {} }: OpenShellOptions): Promise<string> => {
      // The folder is checked before any CDP command: a missing build is a failure that names the command, never a skip.
      readShellIndex(dir);
      fixture = null;
      site = null;
      shell = { dir, images };
      // The bundle of an earlier `openFixture` (or the bridge of an earlier `openShell`) is dropped: the Shell has no page bundle in the product.
      await dropInitScript();
      // The stage of the Shell at scale 1, so `.stage` does not scale what the test measures.
      await client.send('Emulation.setDeviceMetricsOverride', { width: STAGE_WIDTH, height: STAGE_HEIGHT, deviceScaleFactor: 1, mobile: false }, callLimit);
      metricsOverride = true;
      initScriptId = (await client.send('Page.addScriptToEvaluateOnNewDocument', { source: bridge }, callLimit)).identifier as string;
      const url = `${SHELL_ORIGIN}/index.html`;
      await navigateAndLoad(url);
      return url;
    };

    const openWebsite = async ({ pages, path, registerAfterLoad = false }: OpenWebsiteOptions): Promise<string> => {
      if (!website) throw new Error('openWebsite needs a run with website: true; this run has the binding of the bundle');
      fixture = null;
      shell = null;
      site = pages;
      // The script of an earlier `openFixture` or `openWebsite` goes first, so no document gets two of them.
      await dropInitScript();
      websiteBinding = false;
      await client.send('Emulation.setFocusEmulationEnabled', { enabled: true }, callLimit);
      const url = new URL(path, SITE_ORIGIN).href;
      const register = async (): Promise<void> => {
        const params = { source: buildWebsiteScript(websiteSource), worldName: websiteLiterals.worldName };
        initScriptId = (await client.send('Page.addScriptToEvaluateOnNewDocument', params, callLimit)).identifier as string;
      };
      if (registerAfterLoad) {
        await navigateAndLoad(url);
        await register();
        websiteBinding = true;
      } else {
        await client.send('Runtime.addBinding', websiteBindingParams, callLimit);
        await register();
        // As the host: every navigation of the main frame adds the binding again, the first one too.
        websiteBinding = true;
        await navigateAndLoad(url);
      }
      return url;
    };

    const waitTargetClosed = (targetId: string, timeoutMs = limits.targetTimeoutMs): Promise<void> =>
      new Promise((done, fail) => {
        if (destroyed.has(targetId)) return done();
        const waiters = destroyedWaiters.get(targetId) ?? [];
        // A wait that ended explains nothing when the socket closes later.
        let ended = false;
        const drop = (): void => {
          ended = true;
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
          void explain(new Error(`Target.targetDestroyed of ${targetId} did not come in ${timeoutMs} ms`)).then(fail);
        }, timeoutMs);
        waiters.push(wake);
        destroyedWaiters.set(targetId, waiters);
        // A browser that went away sends no event: fail at once, not at the limit.
        void client.closed.then(() => {
          if (ended) return;
          drop();
          void explain(new Error(`the CDP socket closed before Target.targetDestroyed of ${targetId}`)).then(fail);
        });
      });

    const attachOpened = async (timeoutMs = limits.targetTimeoutMs): Promise<OpenedPage> => {
      // The event of the target and its entry in `/json/list` come on their own: wait for both, with one limit.
      const deadline = Date.now() + timeoutMs;
      let targetId = '';
      let address: string | undefined;
      for (;;) {
        targetId = openedTargets[0] ?? '';
        if (targetId !== '') {
          const signal = AbortSignal.timeout(Math.max(1, deadline - Date.now()));
          const list = (await (await fetch(`http://127.0.0.1:${port}/json/list`, { signal })).json()) as Array<{ id: string; webSocketDebuggerUrl?: string }>;
          address = list.find((target) => target.id === targetId)?.webSocketDebuggerUrl;
          if (address !== undefined) break;
        }
        if (Date.now() >= deadline) throw await explain(new Error(`no opened page in ${timeoutMs} ms (a run with keepOpenedPages)`));
        await pause(50);
      }
      const channel = await Cdp.open(address, 'fixture', {}, { timeoutMs });
      openedChannels.push(channel);
      const pageMessages: PageMessage[] = [];
      let binding: object | null = null;
      const sendOpened = (method: string, params: object = {}): Promise<any> => {
        sentMethods.push(method);
        if (method === 'Runtime.addBinding') binding = params;
        return channel.send(method, params, callLimit);
      };
      // A call on the channel of the window: `cdp closed` is no error when the window itself went away (either event may come first).
      const trackOpened = (call: Promise<unknown>, what: string): void =>
        track(
          call.catch(async (error: unknown) => {
            if (message(error) !== 'cdp closed') throw error;
            await waitTargetClosed(targetId, GONE_AFTER_CLOSE_MS).catch(() => {
              throw error;
            });
          }),
          what,
        );
      channel.on('Fetch.requestPaused', (params: any) => {
        const page = siteDocument(params);
        requests.push({ url: params.request.url, resourceType: params.resourceType, sessionId: undefined, decision: page !== null ? 'fulfill' : 'fail' });
        const call =
          page !== null
            ? channel.send('Fetch.fulfillRequest', { requestId: params.requestId, responseCode: 200, responseHeaders: [{ name: 'Content-Type', value: 'text/html; charset=utf-8' }], body: Buffer.from(page, 'utf8').toString('base64') }, callLimit)
            : channel.send('Fetch.failRequest', { requestId: params.requestId, errorReason: 'BlockedByClient' }, callLimit);
        trackOpened(call, `opened page ${params.request.url}`);
      });
      channel.on('Page.frameNavigated', (params: any) => {
        if (params.frame?.parentId === undefined && binding !== null) trackOpened(sendOpened('Runtime.addBinding', binding), 'addBinding after navigation of the opened page');
      });
      channel.on('Runtime.bindingCalled', (params: any) => {
        if (params.name === BINDING_NAME) pageMessages.push(JSON.parse(params.payload) as PageMessage);
      });
      await sendOpened('Fetch.enable', { patterns: FIXTURE_PATTERNS });
      return { targetId, send: sendOpened, messages: pageMessages };
    };

    // Wakes on a message, not on a clock; the limit only ends a wait that no message answers (DW-463).
    const waitMessage = (predicate: (message: PageMessage) => boolean, timeoutMs = limits.loadTimeoutMs): Promise<PageMessage> =>
      new Promise((done, fail) => {
        const check = (): boolean => {
          const found = messages.find(predicate);
          if (found === undefined) return false;
          drop();
          done(found);
          return true;
        };
        // A wait that ended explains nothing when the socket closes later.
        let ended = false;
        const drop = (): void => {
          ended = true;
          clearTimeout(timer);
          messageWaiters.delete(wake);
        };
        const wake = (): void => {
          check();
        };
        const timer = setTimeout(() => {
          drop();
          void explain(new Error(`no page message for the predicate in ${timeoutMs} ms; got: ${messages.map((m) => m.type).join(', ') || '(none)'}`)).then(fail);
        }, timeoutMs);
        if (check()) return;
        messageWaiters.add(wake);
        void client.closed.then(() => {
          if (ended) return;
          drop();
          void explain(new Error('the CDP socket closed before the page message')).then(fail);
        });
      });

    // The same call as the host: the prefix, the envelope as a JS string literal, the suffix. The value is the result of the page.
    const deliver = async (envelope: unknown): Promise<unknown> => {
      const reply = await client.send('Runtime.evaluate', { expression: deliverPrefix + JSON.stringify(JSON.stringify(envelope)) + deliverSuffix, returnByValue: true, silent: true }, callLimit);
      if (reply.exceptionDetails) throw await explain(new Error(`deliver failed: ${reply.exceptionDetails.exception?.description?.slice(0, 200) ?? reply.exceptionDetails.text}`));
      return reply.result.value;
    };
    let actionCount = 0;
    const sendAction = async (key: string, repeat = false): Promise<{ id: string; result: unknown }> => {
      const id = `l3-a${++actionCount}`;
      return { id, result: await deliver({ v: 1, type: 'action', id, payload: { key, repeat } }) };
    };

    return { cdp: client, args, port, profileDir, runDir, version, pid: child.pid as number, requests, servedFixtures, closedTargets, children, errors, messages, dispatchedKeys, rejectedKeys, openFixture, openShell, openWebsite, sentMethods, waitMessage, deliver, sendAction, settle, waitTargetClosed, attachOpened, explain, close };
  } catch (error) {
    // Explained before the cleanup, which ends the process: the facts are those of the failure.
    const failure = await explain(error);
    try {
      await close();
    } catch (cleanupError) {
      throw new Error(`${failure.message} (and ${message(cleanupError)})`, { cause: error });
    }
    throw failure;
  }
}
