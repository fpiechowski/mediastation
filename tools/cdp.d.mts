// Types of `cdp.mjs` (AD-19). The name is `.d.mts` because TypeScript with `moduleResolution: bundler` does not read `cdp.d.ts` for
// a `.mjs` module. No DOM types and no `@types/node`: the socket is the smallest interface the client uses.

export type CdpMode = 'fixture' | 'account-read' | 'account-manual';

export const CDP_MODES: readonly CdpMode[];

/** The closed list of commands of the mode `account-read` (AD-19, W4): the seed of AD-19, frozen. No option changes it. A method outside it makes `send` throw. */
export const ACCOUNT_READ_COMMANDS: readonly string[];

/** The rule of the click on the profile gate (AD-19), frozen. No option changes it. */
export const PROFILE_GATE: Readonly<{
  origin: string;
  paths: readonly string[];
  gateUia: readonly string[];
  tilePrefix: string;
  memberUia: string;
  loginFieldUia: string;
  errorClasses: readonly string[];
  /** The least time between the two reads of the page. */
  readGapMs: number;
  /** How far the tile may move between the two reads. */
  movePx: number;
  commandTimeoutMs: number;
}>;

/** What `clickFirstProfile` rejects with: a fixed text, never a text of the page or of the server. */
export interface ProfileClickError extends Error {
  word: 'no-target' | 'moved' | 'click-failed';
  clicks: 0 | 1;
}

/** One entry of the list of targets (`/json/list`). */
export interface CdpTarget {
  id: string;
  type: string;
  url: string;
  webSocketDebuggerUrl?: string;
}

/** The page target by the rule of DW-409: `about:blank`, else the first page outside `edge://` and `devtools://`. Throws when there is none. */
export function selectPageTarget(targets: readonly CdpTarget[]): CdpTarget;

export interface CdpOptions {
  /** Only for the mode `fixture`: the key names (the `code` of `Input.dispatchKeyEvent`) that the client may send. */
  trustedKeys?: readonly string[];
  /** Only for the mode `account-read` (required there): the origin of the list, `https://` and no path, such as `https://www.netflix.com`. */
  origin?: string;
  /** Only for the mode `account-read` (required there): the paths the page may be at, each from `/`; an entry that ends in `/*` takes the paths below it. */
  allowedPaths?: readonly string[];
}

/** The rule of `account-read` for an address: `about:blank`, or the origin and a path of the list. Query and hash do not count. */
export function accountReadAllows(url: string, list: { origin: string; allowedPaths: readonly string[] }): boolean;

/** What `account-read` records when the page leaves its list (the first time only). */
export interface CdpViolation {
  result: 'error';
  event: 'Page.frameNavigated' | 'Page.navigatedWithinDocument' | 'Page.windowOpen';
  /** The address without its query and hash (the scheme only when it has no origin), at most 60 characters when it is no URL. */
  url: string;
  message: string;
}

export interface CdpSendOptions {
  sessionId?: string;
  timeoutMs?: number;
}

export interface CdpSocket {
  readyState: number;
  send(data: string): void;
  close(): void;
  addEventListener(type: string, listener: (event: { data?: any; code?: number }) => void): void;
}

export class Cdp {
  /** `timeoutMs` rejects an open whose handshake does not end in time and asks its socket to close. */
  static open(url: string, mode: CdpMode, options?: CdpOptions, limits?: { timeoutMs?: number }): Promise<Cdp>;
  constructor(ws: CdpSocket, mode: CdpMode, options?: CdpOptions);
  readonly mode: CdpMode;
  readonly closed: Promise<void>;
  /** The code of the `close` event of the socket; `null` while it is open. */
  readonly closeCode: number | null;
  /** The violation of the mode `account-read`; always `null` in the other modes. */
  readonly violation: CdpViolation | null;
  on(method: string, fn: (params: any, sessionId?: string) => void): void;
  send(method: string, params?: object, options?: CdpSendOptions): Promise<any>;
  evaluate(expression: string): Promise<any>;
  /**
   * The one click of the process on the first profile tile of the profile gate (AD-19), in `account-read` and `fixture` after their gate.
   * It takes no argument. Rejects with a `ProfileClickError`; a second call of the process rejects and sends nothing.
   */
  clickFirstProfile(): Promise<void>;
  close(): void;
}

/** The flags of Edge on the service profile (AD-23). */
export const SERVICE_EDGE_FLAGS: readonly string[];

/** The arguments of Edge on the copy `dir`: its profile, port 0, the flags, `about:blank`. */
export function serviceEdgeArguments(dir: string): string[];

/** A copy of `env` (default `process.env`) without `__COMPAT_LAYER`, in every case of its name: the environment of Edge (DW-475). */
export function envWithoutCompatLayer(env?: Record<string, string | undefined>): Record<string, string | undefined>;

/** The part of a child process that `openServiceProfile` uses. */
export interface ServiceProcess {
  pid?: number;
  on(event: 'exit' | 'error', listener: (value: any) => void): unknown;
}

export interface OpenServiceProfileArguments {
  /** Only `account-read` and `account-manual`; `fixture` and any other value reject before a copy exists. */
  mode: 'account-read' | 'account-manual';
  options?: CdpOptions;
  /** The profile to copy; default `profiles\netflix` of the data root. */
  source?: string;
  /** The Edge to start; default the one of `service-profile.mjs`. */
  edgePath?: string;
  /** The folder of the copy; default the temp folder. */
  tempRoot?: string;
  limits?: { portFileTimeoutMs?: number; targetTimeoutMs?: number };
  /** For the tests only. */
  launcher?: {
    copy?: (source: string, destination: string) => void;
    spawn?: (command: string, args: string[], options: object) => ServiceProcess;
    killTree?: (pid: number | undefined) => void;
  };
}

export interface ServiceProfile {
  cdp: Cdp;
  profileDir: string;
  port: number;
  /** Ends the client and the process tree and removes the copy; true when the copy is gone. */
  close(): Promise<boolean>;
  /** The old copies of killed runs that this open removed, and those it could not remove (DW-545). Numbers only. */
  staleCopies: { removed: number; left: number };
}

/** Starts Edge on a copy of the service profile (port 0, `DevToolsActivePort`) and gives a client of `account-read` or `account-manual`. */
export function openServiceProfile(args: OpenServiceProfileArguments): Promise<ServiceProfile>;
