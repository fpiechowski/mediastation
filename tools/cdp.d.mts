// Types of `cdp.mjs` (AD-19). The name is `.d.mts` because TypeScript with `moduleResolution: bundler` does not read `cdp.d.ts` for
// a `.mjs` module. No DOM types and no `@types/node`: the socket is the smallest interface the client uses.

export type CdpMode = 'fixture' | 'account-manual';

export const CDP_MODES: readonly CdpMode[];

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
  static open(url: string, mode: CdpMode, options?: CdpOptions): Promise<Cdp>;
  constructor(ws: CdpSocket, mode: CdpMode, options?: CdpOptions);
  readonly mode: CdpMode;
  readonly closed: Promise<void>;
  on(method: string, fn: (params: any, sessionId?: string) => void): void;
  send(method: string, params?: object, options?: CdpSendOptions): Promise<any>;
  evaluate(expression: string): Promise<any>;
  close(): void;
}
