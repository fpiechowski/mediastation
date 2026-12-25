// Type of web/contracts/host/host-literals.json (AD-19), the host transport literals for the L3 harness.
//
// Source: the SchemaExport test ExportHostLiterals_* in tests/MediaStation.Core.Tests, run by `npm run contracts`. The file is not in git
// (web/contracts/host/ is ignored, like the schemas), so `npm run contracts` has to run before `npm run typecheck` and `npm test`.
// The values come from the host (BrowserHost.DeliverPrefix, DeliverSuffix, TrustedKeys and the key parameter functions,
// CdpMethods.Website, BrowserLaunch.InitialUrl and BrowserHost.WebsiteWorldName): this type is the
// only hand-written part. host-literals.test.ts checks that the file and this type agree.
//
// The host sends `prefix + <JS string literal of the envelope text> + suffix`. The host writes the literal with System.Text.Json;
// `JSON.stringify(text)` on the page side gives the same string after parsing (the escapes differ, the value does not).

/** Parameters of one CDP `Input.dispatchKeyEvent` call, as the host sends them. */
export interface DispatchKeyParams {
  type: string;
  key: string;
  code: string;
  windowsVirtualKeyCode: number;
  nativeVirtualKeyCode: number;
  modifiers: number;
  /** Only a key that gives a character (Space). */
  text?: string;
  unmodifiedText?: string;
}

/** The pair the host sends for one trusted key. */
export interface TrustedKeyDispatch {
  keyDown: DispatchKeyParams;
  keyUp: DispatchKeyParams;
}

export interface HostLiterals {
  deliver: { prefix: string; suffix: string };
  /** Page part of the trusted key list by key name. The on-screen keyboard keys (`OskKeys`) are not here. */
  trustedPageKeys: Record<string, TrustedKeyDispatch>;
  /** A website tile (AD-31): the closed list of its CDP methods, the page the browser starts on and the name of its isolated world. */
  website: { methods: string[]; initialUrl: string; worldName: string };
}
