// Types of `cdp.mjs` (AD-19). The name is `.d.mts` because TypeScript with `moduleResolution: bundler` does not read `cdp.d.ts` for
// a `.mjs` module. No DOM types and no `@types/node`: the socket is the smallest interface the client uses.

export type CdpMode = 'fixture' | 'account-manual';

export const CDP_MODES: readonly CdpMode[];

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
}

export interface CdpSendOptions {
  sessionId?: string;
  timeoutMs?: number;
}

export interface CdpSocket {
  readyState: number;
  send(data: string): void;
  close(): void;
  addEventListener(type: string, listener: (event: { data?: any }) => void): void;
}

export class Cdp {
  /** `timeoutMs` rejects an open whose handshake does not end in time and asks its socket to close. */
  static open(url: string, mode: CdpMode, options?: CdpOptions, limits?: { timeoutMs?: number }): Promise<Cdp>;
  constructor(ws: CdpSocket, mode: CdpMode, options?: CdpOptions);
  readonly mode: CdpMode;
  readonly closed: Promise<void>;
  on(method: string, fn: (params: any, sessionId?: string) => void): void;
  send(method: string, params?: object, options?: CdpSendOptions): Promise<any>;
  evaluate(expression: string): Promise<any>;
  close(): void;
}
