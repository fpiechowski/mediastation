// The raw CDP client of the tools (AD-19, DW-213): a thin client over the built-in `WebSocket` of Node, with no npm dependency.
// Its types are in `cdp.d.mts` beside it. Not product code. `osk-overlay-probe/run.mjs` still has a client of its own (DW-213, DW-225),
// but takes `selectPageTarget` and `envWithoutCompatLayer` from here; the PowerShell checks have their clients (DW-404). This module is
// the one for the Node probes and for the L3 harness.
//
// Every client has a mode and there is no default: a missing mode or one outside `CDP_MODES` is an error before the socket opens.
// The mode is the rule of the client, so a probe cannot do by accident what its mode forbids. A refused command throws in `send`
// before any frame leaves, so the server never sees it.
//
//   all modes       `Runtime.enable` is never sent, with a session or without one (AD-1: it leaves a trace the page can see).
//   account-manual  The rule of the probes on the real account (`netflix-*`, `netflix-dump-screens.mjs`, `probe-slow-netflix.mjs`):
//                   no `Input.*`; every other command goes through. `probe-tiles.mjs` uses it too, on an empty profile.
//   fixture         The page under test (L3, AD-19). The client takes only `Fetch.enable` until its own `Fetch.enable` has been answered
//                   without an error. That call must have a pattern `{ urlPattern: '*' }` for every resource type and the request stage,
//                   so no request of the page is free before it. What the harness does with each paused request (`fulfillRequest` or
//                   `failRequest`), which new targets it closes and the `Fetch` of the child targets are its own work
//                   (`web/page/edge/harness.ts`); the client only holds the gate and the keys. It is sent without a `sessionId`
//                   (the target of the client is the page); one with a `sessionId` goes out, but it does not open the gate.
//                   `Fetch.disable` is refused. After the gate, `Input.dispatchKeyEvent` goes through only with a `params.code` in
//                   `options.trustedKeys` (the names of the keys of the page: `Space`, `ArrowLeft`, `ArrowRight`); other `Input.*` is refused.
//                   `send` never sends the mouse; only `clickFirstProfile` does (below), for its L3 test.
//
//   account-read   The rule of the drift probe and of the measure of the screens on the real account (AD-19, Done when 3 of epic-kontrakt-
//                   strony-headless). The options `origin` (`https://...`) and `allowedPaths` (paths from `/`; an entry that ends in `/*`
//                   takes the paths below it) are required and are the list of the mode; `accountReadAllows` is its one rule for an
//                   address. `send` refuses every `Input.*`; the one input of the mode is the click of `clickFirstProfile` (below).
//                   `Page.disable` and `Target.createTarget` are refused. The client takes only `Page.enable`
//                   until its own `Page.enable` has been answered without an error (without it the browser sends no `Page.frameNavigated`
//                   and the guard below would be blind). `Page.navigate` goes out only without a `sessionId` and only to an address of the
//                   list. A guard, registered in the constructor before the listeners of the caller, watches the events without a
//                   `sessionId`: `Page.frameNavigated` of the main frame, `Page.navigatedWithinDocument` of the main frame (or of any
//                   frame while the main one is not known) and `Page.windowOpen`. An address outside the list (a click, `location.href`,
//                   `history.pushState`, a window the page opened) sets `cdp.violation` (`result: 'error'`), rejects the calls in flight
//                   and every later `send`, and sends `Browser.close` past the rule of the mode; the socket closes on the answer or
//                   after 2000 ms. The guard detects and closes; it does not prevent: an event comes after the navigation has started, and
//                   `Browser.close` on the socket of the page is not proven against a real Edge (live checks are off), so a caller that
//                   opens a client with `Cdp.open` alone must end the process itself when `violation` is set (`openServiceProfile` does).
//                   What happens in a window of the list that the page opened is outside the sight of the client (the limit of the mode).
//                   The command filter is an allow-list (DW-469): `send` throws, before it sends a frame, for every method outside
//                   `ACCOUNT_READ_COMMANDS`, with or without a `sessionId` (`Runtime.*`, `Fetch.*`, `Page.reload`,
//                   `Page.navigateToHistoryEntry` and every new method are outside it). So `evaluate()` rejects in this mode. Outside
//                   this mode `cdp.violation` is always `null`.
//
// `clickFirstProfile()` is the one click on the profile gate (AD-19, "jedno kliknięcie na bramie profili"). The caller gives no target, no
// point and no selector: the client reads the page twice, checks the gate and clicks the first profile tile, or refuses with no input. It
// works in `account-read` and, for its L3 test, in `fixture`, each after its gate; `account-manual` refuses it. The right to the click is a
// state of the module: the first call uses it up, also when it refuses, and nothing gives it back. Its commands go past the rule of the
// mode, as `Browser.close` does after a violation; `send` and `ACCOUNT_READ_COMMANDS` do not change. It rejects with an error that has the
// fields `word` (`no-target`, `moved`, `click-failed`) and `clicks` (0 or 1) and a fixed text, never a text of the page or of the server.
//
// `cdp.closeCode` is `null` while the socket is open and then the code of its `close` event, set before the calls in flight fail
// (backlog-57: the harness of L3 names it). The texts `cdp closed` and `cdp timeout: <method>` do not change: the probes read them.
//
// `openServiceProfile` (below) starts Edge on a copy of the service profile on port 0 and gives a client of `account-read` or `account-manual`
// only, never of `fixture` (AD-19, AD-23). The copy is `service-profile.mjs`; before it makes one, it removes the old copies that a killed
// run left in the temp folder (DW-545). The probes `netflix-*` and `netflix-dump-screens.mjs` still start
// Edge themselves, on a fixed port, with a flag list of their own that holds the same flags as `SERVICE_EDGE_FLAGS`; they have not moved to the
// helper, and their copies do not get this clean-up.
import { spawn, spawnSync } from 'node:child_process';
import { closeSync, existsSync, mkdtempSync, openSync, readFileSync, readdirSync, rmSync, statSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { EDGE, copyServiceProfile, sourceProfile } from './service-profile.mjs';

export const CDP_MODES = Object.freeze(['fixture', 'account-read', 'account-manual']);

// The closed list of commands of `account-read` (AD-19, W4; DW-469): the seed of AD-19, in its order. The list is fixed: no option of
// `Cdp.open`, `new Cdp` or `openServiceProfile` changes or widens it. A command outside the seed is a change of AD-19, not of this file.
export const ACCOUNT_READ_COMMANDS = Object.freeze(['Page.enable', 'Page.navigate', 'Page.captureScreenshot', 'DOM.getDocument', 'DOM.getOuterHTML', 'DOMSnapshot.captureSnapshot', 'Browser.getVersion', 'Browser.close']);

// The rule of the click on the profile gate (AD-19), for `clickFirstProfile`. No option changes it. The markers are a copy of the ones of
// `drift-probe-screens.mjs` (an import would be a cycle); a test checks that each marker of the copy works there too.
export const PROFILE_GATE = Object.freeze({
  origin: 'https://www.netflix.com',
  paths: Object.freeze(['/browse', '/ProfilesGate']),
  gateUia: Object.freeze(['profile-gate-screen', 'profile-selector']),
  tilePrefix: 'profile-selector+tile-',
  memberUia: 'nav-home',
  loginFieldUia: 'field-userLoginId',
  errorClasses: Object.freeze(['error-page', 'nfp-fatal-error-view', 'watch-video--error-view']),
  readGapMs: 500,
  movePx: 1,
  commandTimeoutMs: 15_000,
});

// The right to the one click of this process (AD-19, "Licznik"). Only `clickFirstProfile` writes it, once.
let profileClickUsed = false;

// The error of `clickFirstProfile`: the word, the count of clicks and a fixed text. No `cause`, nothing of the page or of the server.
function clickError(word, text, clicks = 0) {
  return Object.assign(new Error(`AD-19: ${text}`), { word, clicks });
}

const attributesOf = (node) => {
  const list = node.attributes ?? [];
  const map = new Map();
  for (let index = 0; index + 1 < list.length; index += 2) map.set(list[index], list[index + 1]);
  return map;
};

// Every node below `node`, itself included, in document order. `deep` adds the pseudo elements (the target of the click and what is in it).
function nodesOf(node, deep = false, out = []) {
  out.push(node);
  for (const child of node.children ?? []) nodesOf(child, deep, out);
  if (deep) for (const pseudo of node.pseudoElements ?? []) nodesOf(pseudo, deep, out);
  return out;
}

// The points 1 to 3 of AD-19 on one `DOM.getDocument` answer, without the positions. Returns the profile tiles in document order.
function profileTiles(root) {
  let address;
  try {
    address = new URL(root?.documentURL);
  } catch {
    address = null;
  }
  if (address === null || address.origin !== PROFILE_GATE.origin || !PROFILE_GATE.paths.includes(address.pathname)) throw clickError('no-target', 'point 1, the address is not the profile gate');

  const elements = nodesOf(root).filter((node) => node.nodeType === 1).map((node) => ({ node, name: String(node.nodeName).toUpperCase(), attributes: attributesOf(node) }));
  const uia = (element) => element.attributes.get('data-uia');
  const gate = elements.some((element) => PROFILE_GATE.gateUia.includes(uia(element)));
  const member = elements.some((element) => element.name === 'A' && uia(element) === PROFILE_GATE.memberUia);
  const login = elements.some((element) => uia(element) === PROFILE_GATE.loginFieldUia);
  const failed = elements.some((element) => (element.attributes.get('class') ?? '').split(/\s+/).some((name) => PROFILE_GATE.errorClasses.includes(name)));
  if (!gate || member || login || failed) throw clickError('no-target', 'point 2, the page is not the profile gate');

  const tiles = elements.filter((element) => element.name === 'BUTTON' && (uia(element) ?? '').startsWith(PROFILE_GATE.tilePrefix));
  const first = tiles[0];
  if (first === undefined || first.attributes.has('disabled') || first.attributes.get('aria-disabled') === 'true') throw clickError('no-target', 'point 3, there is no active first profile tile');
  return tiles.map((tile) => tile.node);
}

// The one box of a tile as `{ quad, x, y }` (the centre), or null when it has no quad, more than one, or a box with no size.
function tileBox(quads) {
  if (!Array.isArray(quads) || quads.length !== 1) return null;
  const quad = quads[0];
  if (!Array.isArray(quad) || quad.length !== 8 || !quad.every(Number.isFinite)) return null;
  const xs = [quad[0], quad[2], quad[4], quad[6]];
  const ys = [quad[1], quad[3], quad[5], quad[7]];
  if (!(Math.max(...xs) > Math.min(...xs) && Math.max(...ys) > Math.min(...ys))) return null;
  return { quad, x: (xs[0] + xs[1] + xs[2] + xs[3]) / 4, y: (ys[0] + ys[1] + ys[2] + ys[3]) / 4 };
}

// The choice of the page target (DW-409), the one rule for the tools. `targets` is the list of `/json/list` (or of `Target.getTargets`).
// Only a target of `type: 'page'` counts. The target at `about:blank` wins. Without one, the first page whose URL is neither
// `edge://` (such as `edge://sync-confirmation-dialog/` on a fresh profile of some Edge versions) nor `devtools://` wins. A `targets`
// of null (or undefined) is an empty list, and a null item is no target and does not count. No such page, or another `targets` that is
// no array, is an error: the caller must not guess a target. `Select-CdpPageTarget` of the PowerShell module of the checks
// (`MediaStation.Checks.psm1`) has the same rule since ticket 4.6. The cases of both functions are one table,
// `tools/fixtures/cdp-targets.json`: change the table and both functions together.
export function selectPageTarget(targets) {
  const list = targets ?? [];
  if (!Array.isArray(list)) throw new Error(`cdp: the list of targets must be an array (got ${typeof list})`);
  const all = list.filter((target) => target !== null && target !== undefined);
  const pages = all.filter((target) => target.type === 'page');
  const found = pages.find((target) => target.url === 'about:blank') ?? pages.find((target) => typeof target.url === 'string' && !target.url.startsWith('edge://') && !target.url.startsWith('devtools://'));
  if (found === undefined) throw new Error(`cdp: no page target among ${all.length} targets (${pages.length} of type page)`);
  return found;
}

// The rule of `account-read` for an address (AD-19). `about:blank` always passes. Another address passes when its origin is `origin`
// and its `pathname` is an entry of `allowedPaths`, or, for an entry that ends in `/*`, starts with the part before the `*` and has
// at least one character after it. The query and the hash do not count. An address that `URL` cannot parse does not pass.
export function accountReadAllows(url, { origin, allowedPaths }) {
  if (url === 'about:blank') return true;
  let parsed;
  try {
    parsed = new URL(url);
  } catch {
    return false;
  }
  if (parsed.origin !== origin) return false;
  return allowedPaths.some((entry) => (entry.endsWith('/*') ? parsed.pathname.length > entry.length - 1 && parsed.pathname.startsWith(entry.slice(0, -1)) : parsed.pathname === entry));
}

function checkAccountReadOptions({ origin, allowedPaths }) {
  let parsed = null;
  try {
    parsed = typeof origin === 'string' ? new URL(origin) : null;
  } catch {
    // Not a URL: reported below.
  }
  if (parsed === null || parsed.protocol !== 'https:' || parsed.origin !== origin) throw new Error(`cdp: origin of the mode account-read must be an https origin without a path, such as https://www.netflix.com (got ${JSON.stringify(origin)})`);
  const valid = (entry) => typeof entry === 'string' && entry.startsWith('/') && !/[?#]/.test(entry) && !entry.slice(0, -1).includes('*') && (!entry.endsWith('*') || entry.endsWith('/*'));
  if (!Array.isArray(allowedPaths) || allowedPaths.length === 0 || !allowedPaths.every(valid)) throw new Error('cdp: allowedPaths of the mode account-read must be a non-empty array of paths that start with / (an entry may end in /*)');
}

// Checks the mode and the options before anything else. Returns the trusted keys (empty outside `fixture`) and the list of `account-read`
// (`null` in the other modes).
function checkModeAndOptions(mode, options) {
  if (!CDP_MODES.includes(mode)) throw new Error(`cdp: mode is required and must be one of ${CDP_MODES.join(', ')} (got ${JSON.stringify(mode)})`);
  if (options === null || typeof options !== 'object') throw new Error('cdp: options must be an object');
  const { trustedKeys, origin, allowedPaths } = options;
  let keys = new Set();
  if (trustedKeys !== undefined) {
    if (mode !== 'fixture') throw new Error(`cdp: trustedKeys is an option of the mode fixture, not of ${mode}`);
    if (!Array.isArray(trustedKeys) || trustedKeys.some((key) => typeof key !== 'string')) throw new Error('cdp: trustedKeys must be an array of key names');
    keys = new Set(trustedKeys);
  }
  if (mode !== 'account-read') {
    if (origin !== undefined || allowedPaths !== undefined) throw new Error(`cdp: origin and allowedPaths are options of the mode account-read, not of ${mode}`);
    return { trustedKeys: keys, allow: null };
  }
  checkAccountReadOptions(options);
  return { trustedKeys: keys, allow: Object.freeze({ origin, allowedPaths: Object.freeze([...allowedPaths]) }) };
}

// The address as a violation records it: the origin and the path only, never the query or the hash (they may hold an identifier of the
// account), and the scheme only for an address without an origin (`data:` carries its body in the path).
function describeUrl(url) {
  try {
    const parsed = new URL(url);
    return parsed.origin === 'null' ? parsed.protocol : `${parsed.origin}${parsed.pathname}`;
  } catch {
    return typeof url === 'string' ? `${url.slice(0, 60)}${url.length > 60 ? '...' : ''}` : String(url);
  }
}

// The pattern of the gate (AD-19): every URL, every resource type, paused at the request stage.
function isGatePattern(entry) {
  return entry !== null && typeof entry === 'object' && entry.urlPattern === '*' && entry.resourceType === undefined && (entry.requestStage === undefined || entry.requestStage === '' || entry.requestStage === 'Request');
}

export class Cdp {
  // `timeoutMs` rejects an open whose handshake does not end in time and asks the socket to close, so no late client opens.
  // A socket that closes before `open` rejects too; without a limit the open waits for `open`, `error` or `close`.
  static open(url, mode, options = {}, { timeoutMs } = {}) {
    try {
      checkModeAndOptions(mode, options);
    } catch (error) {
      return Promise.reject(error);
    }
    return new Promise((done, fail) => {
      const ws = new WebSocket(url);
      const cdp = new Cdp(ws, mode, options);
      let timer = null;
      const settle = (run) => (value) => {
        if (timer !== null) clearTimeout(timer);
        run(value);
      };
      ws.addEventListener('open', () => settle(done)(cdp));
      ws.addEventListener('error', () => settle(fail)(new Error('ws error')));
      ws.addEventListener('close', () => settle(fail)(new Error('ws closed before open')));
      if (typeof timeoutMs === 'number') {
        timer = setTimeout(() => {
          timer = null;
          fail(new Error(`cdp: the socket did not open in ${timeoutMs} ms`));
          ws.close();
        }, timeoutMs);
      }
    });
  }

  constructor(ws, mode, options = {}) {
    const checked = checkModeAndOptions(mode, options);
    this.trustedKeys = checked.trustedKeys;
    this.mode = mode;
    this.allow = checked.allow;
    // `fixture` (its `Fetch.enable`) and `account-read` (its `Page.enable`) have a gate: 'closed', then 'waiting' for the answer to the
    // call that opens it, then 'open'.
    this.gate = mode === 'fixture' || mode === 'account-read' ? 'closed' : 'open';
    // The first address that `account-read` refused (see `#violate`); always `null` in the other modes.
    this.violation = null;
    this.mainFrameId = undefined;
    this.ws = ws;
    this.nextId = 0;
    this.pending = new Map();
    this.listeners = new Map();
    ws.addEventListener('message', (event) => {
      const message = JSON.parse(event.data);
      if (message.id && this.pending.has(message.id)) {
        const { done, fail } = this.pending.get(message.id);
        this.pending.delete(message.id);
        if (message.error) fail(new Error(message.error.message));
        else done(message.result);
      } else if (typeof message.method === 'string') {
        // An event: with `flatten` the frame of a child target carries its `sessionId`.
        for (const listener of this.listeners.get(message.method) ?? []) listener(message.params ?? {}, message.sessionId);
      }
    });
    // Settles when the socket closes, so a long-running client can tell that the browser went away.
    this.closeCode = null;
    this.closed = new Promise((done) => {
      ws.addEventListener('close', (event) => {
        this.closeCode = typeof event?.code === 'number' ? event.code : null;
        for (const { fail } of [...this.pending.values()]) fail(new Error('cdp closed'));
        this.pending.clear();
        done();
      });
    });
    // The guard of `account-read` goes first, so it sees every event before the listeners of the caller do.
    if (mode === 'account-read') this.#installGuard();
  }

  // `fn(params, sessionId)` runs for every event `method`; a throw in it is not the client's to handle.
  on(method, fn) {
    if (!this.listeners.has(method)) this.listeners.set(method, []);
    this.listeners.get(method).push(fn);
  }

  // The events of the page that `account-read` watches: only those without a `sessionId` (the target of the client is the page). A frame
  // below the main one and an event of a child target do nothing.
  #installGuard() {
    this.on('Page.frameNavigated', ({ frame }, sessionId) => {
      if (sessionId !== undefined || frame === undefined || frame === null || frame.parentId !== undefined) return;
      this.mainFrameId = frame.id;
      this.#watch('Page.frameNavigated', frame.url);
    });
    this.on('Page.navigatedWithinDocument', ({ frameId, url }, sessionId) => {
      if (sessionId !== undefined || (this.mainFrameId !== undefined && frameId !== this.mainFrameId)) return;
      this.#watch('Page.navigatedWithinDocument', url);
    });
    this.on('Page.windowOpen', ({ url }, sessionId) => {
      if (sessionId === undefined) this.#watch('Page.windowOpen', url);
    });
  }

  #watch(event, url) {
    if (!accountReadAllows(url, this.allow)) this.#violate(event, url);
  }

  // The page left the list: the first time only, `violation` is set, the calls in flight fail with its message, and `Browser.close` goes
  // out past `#check` (the later `send` is refused). The socket closes on the answer, or after 2000 ms when no answer comes.
  #violate(event, url) {
    if (this.violation !== null) return;
    const shown = describeUrl(url);
    const message = `AD-19: account-read left its allowed paths: ${event} ${shown}`;
    this.violation = { result: 'error', event, url: shown, message };
    const calls = [...this.pending.values()];
    this.pending.clear();
    for (const { fail } of calls) fail(new Error(message));
    const shut = () => {
      if (this.ws.readyState === 1) this.ws.close();
    };
    if (this.ws.readyState !== 1) return;
    const id = ++this.nextId;
    this.pending.set(id, { done: shut, fail: shut });
    try {
      this.ws.send(JSON.stringify({ id, method: 'Browser.close', params: {} }));
    } catch {
      this.pending.delete(id);
      shut();
      return;
    }
    const timer = setTimeout(shut, 2000);
    this.ws.addEventListener('close', () => clearTimeout(timer));
  }

  // Throws for a command that the mode refuses; nothing was sent. Returns true when this command is the one that opens the gate.
  #check(method, params, sessionId) {
    if (this.violation !== null) throw new Error(this.violation.message);
    if (method === 'Runtime.enable') throw new Error('AD-1: Runtime.enable is never sent');
    if (this.mode === 'account-manual') {
      if (method.startsWith('Input.')) throw new Error('AD-19: account-manual sends no Input.*');
      return false;
    }
    if (this.mode === 'account-read') {
      if (method.startsWith('Input.')) throw new Error('AD-19: account-read sends no Input.*');
      if (method === 'Page.disable' || method === 'Target.createTarget') throw new Error(`AD-19: account-read never sends ${method}`);
      // The list comes before the gate: a command outside it gets its true reason also before the gate, and it holds for every session.
      if (!ACCOUNT_READ_COMMANDS.includes(method)) throw new Error(`AD-19: account-read sends only the commands of its list (${method})`);
      if (method === 'Page.enable') return sessionId === undefined && this.gate === 'closed';
      if (this.gate !== 'open') throw new Error(`AD-19: account-read sends nothing before its Page.enable is answered (${method})`);
      if (method === 'Page.navigate') {
        if (sessionId !== undefined) throw new Error('AD-19: account-read navigates only the page, not a child target');
        if (!accountReadAllows(params?.url, this.allow)) throw new Error(`AD-19: account-read navigates only to its allowed paths (${describeUrl(params?.url)})`);
      }
      return false;
    }
    // A mode added to `CDP_MODES` gets its own rule here, never the one of `fixture` by default.
    if (this.mode !== 'fixture') throw new Error(`cdp: no rule for the mode ${this.mode}`);
    if (method === 'Fetch.disable') throw new Error('AD-19: fixture never sends Fetch.disable');
    if (method === 'Fetch.enable') {
      if (!Array.isArray(params?.patterns) || !params.patterns.some(isGatePattern)) throw new Error("AD-19: fixture sends Fetch.enable only with a pattern { urlPattern: '*' } for every resource type at the request stage");
      return sessionId === undefined && this.gate === 'closed';
    }
    if (this.gate !== 'open') throw new Error(`AD-19: fixture sends nothing before its Fetch.enable is answered (${method})`);
    if (method.startsWith('Input.') && !(method === 'Input.dispatchKeyEvent' && this.trustedKeys.has(params?.code))) throw new Error(`AD-19: fixture sends only trusted keys as input (${method})`);
    return false;
  }

  // `sessionId` addresses a child target (DW-186: workers of the page); the rule of the mode is for every session. `timeoutMs` rejects a
  // call whose answer never comes (a page that went away); without it the call waits for the answer or for the close.
  send(method, params = {}, { sessionId, timeoutMs } = {}) {
    const opensGate = this.#check(method, params, sessionId);
    // A send on a closed socket is dropped without an error, so its promise would never settle.
    if (this.ws.readyState !== 1) return Promise.reject(new Error('cdp closed'));
    const { reply, sent } = this.#post(method, params, { sessionId, timeoutMs });
    if (opensGate && sent) {
      // Registered before the caller's handlers, so the gate is open when the caller continues.
      this.gate = 'waiting';
      reply.then(
        () => {
          this.gate = 'open';
        },
        () => {
          this.gate = 'closed';
        },
      );
    }
    return reply;
  }

  // The frame, the time limit and the entry in `pending`, past the rule of the mode: for `send` after its check, and for the commands of
  // `clickFirstProfile`. `sent` is false when the socket refused the frame.
  #post(method, params, { sessionId, timeoutMs } = {}) {
    const id = ++this.nextId;
    let sent = false;
    const reply = new Promise((done, fail) => {
      let timer = null;
      const settle = (run) => (value) => {
        if (timer !== null) clearTimeout(timer);
        run(value);
      };
      this.pending.set(id, { done: settle(done), fail: settle(fail) });
      if (typeof timeoutMs === 'number') {
        timer = setTimeout(() => {
          if (this.pending.delete(id)) fail(new Error(`cdp timeout: ${method}`));
        }, timeoutMs);
      }
      const frame = sessionId === undefined ? { id, method, params } : { id, method, params, sessionId };
      try {
        this.ws.send(JSON.stringify(frame));
        sent = true;
      } catch (error) {
        // The socket closed between the check above and the send: no entry and no timer stay behind.
        this.pending.delete(id);
        if (timer !== null) clearTimeout(timer);
        fail(error);
      }
    });
    return { reply, sent };
  }

  // Null when the client may send a command of the click now, else why not.
  #clickBlocked() {
    if (this.mode !== 'account-read' && this.mode !== 'fixture') return `${this.mode} sends no click`;
    if (this.gate !== 'open') return 'no click before the gate of the mode is open';
    if (this.violation !== null) return 'no click after a violation';
    if (this.ws.readyState !== 1) return 'no click on a closed socket';
    return null;
  }

  // One read command of the click: checked again each time (the page may leave the list between two commands), without a `sessionId`. A
  // failure is `no-target` with a fixed text.
  async #clickCommand(method, params) {
    const blocked = this.#clickBlocked();
    if (blocked !== null) throw clickError('no-target', blocked);
    try {
      return await this.#post(method, params, { timeoutMs: PROFILE_GATE.commandTimeoutMs }).reply;
    } catch {
      throw clickError('no-target', 'the page could not be read');
    }
  }

  // One read of the gate: the document and the box of every tile. Returns the first tile, its box and its subtree, or throws.
  async #readGate() {
    const reply = await this.#clickCommand('DOM.getDocument', { depth: -1 });
    const tiles = profileTiles(reply?.root);
    const boxes = [];
    for (const tile of tiles) boxes.push(tileBox((await this.#clickCommand('DOM.getContentQuads', { backendNodeId: tile.backendNodeId }))?.quads));
    if (boxes.includes(null)) throw clickError('no-target', 'point 4, a profile tile has no single box with a size');
    const [target] = boxes;
    if (boxes.some((box) => box.x < target.x)) throw clickError('no-target', 'point 3, another profile tile is left of the first one');
    return { backendNodeId: tiles[0].backendNodeId, box: target, inside: new Set(nodesOf(tiles[0], true).map((node) => node.backendNodeId)) };
  }

  // The one click of the process on the first profile tile of the profile gate (AD-19; the head of the file). Resolves when both mouse
  // commands are answered.
  async clickFirstProfile() {
    // Used up before anything is read, so a refusal or an error spends it too.
    const used = profileClickUsed;
    profileClickUsed = true;
    if (used) throw clickError('no-target', 'the one click of this process is used up');
    const blocked = this.#clickBlocked();
    if (blocked !== null) throw clickError('no-target', blocked);

    const first = await this.#readGate();
    await pause(PROFILE_GATE.readGapMs);
    const second = await this.#readGate();
    if (second.backendNodeId !== first.backendNodeId) throw clickError('moved', 'point 4, the first profile tile is another one at the second read');
    if (second.box.quad.some((value, index) => Math.abs(value - first.box.quad[index]) > PROFILE_GATE.movePx)) throw clickError('moved', 'point 4, the first profile tile moved between the two reads');

    const x = Math.round(second.box.x);
    const y = Math.round(second.box.y);
    const hit = await this.#clickCommand('DOM.getNodeForLocation', { x, y });
    if (!second.inside.has(hit?.backendNodeId)) throw clickError('moved', 'point 5, another element is at the point of the click');

    // Both frames go out before either answer: the release does not wait for the press.
    const again = this.#clickBlocked();
    if (again !== null) throw clickError('no-target', again);
    const mouse = (type, buttons) => this.#post('Input.dispatchMouseEvent', { type, x, y, button: 'left', buttons, clickCount: 1 }, { timeoutMs: PROFILE_GATE.commandTimeoutMs }).reply;
    const answers = await Promise.allSettled([mouse('mousePressed', 1), mouse('mouseReleased', 0)]);
    if (answers.some((answer) => answer.status === 'rejected')) throw clickError('click-failed', 'a mouse command failed', 1);
  }

  async evaluate(expression) {
    const reply = await this.send('Runtime.evaluate', { expression, returnByValue: true });
    if (reply.exceptionDetails) throw new Error(`page evaluate failed: ${reply.exceptionDetails.exception?.description?.slice(0, 200) ?? ''}`);
    return reply.result.value;
  }

  close() {
    this.ws.close();
  }
}

// ── The service profile: Edge on a copy of it (AD-19, AD-23) ────────────────

// The flags of Edge on the service profile for the helper, under the guard of the L4 test (AD-23): AD-1 with `--kiosk`, no sound, and no
// occlusion detection (a covered window would report `hidden` and the player would stay in its loading view). The probes that start Edge
// themselves keep an inline copy of this list until they use the helper; change the copies together.
export const SERVICE_EDGE_FLAGS = Object.freeze(['--no-first-run', '--no-default-browser-check', '--autoplay-policy=no-user-gesture-required', '--kiosk', '--mute-audio', '--disable-features=CalculateNativeWinOcclusion']);

// The arguments of Edge on the copy `dir`. Port 0: Edge picks a free one and writes it to `DevToolsActivePort` in `dir`.
export function serviceEdgeArguments(dir) {
  return [`--user-data-dir=${dir}`, '--remote-debugging-port=0', ...SERVICE_EDGE_FLAGS, 'about:blank'];
}

const pause = (ms) => new Promise((done) => setTimeout(done, ms));

function killProcessTree(pid) {
  if (pid === undefined || pid === null) return;
  spawnSync('taskkill', ['/PID', String(pid), '/T', '/F'], { stdio: 'ignore', windowsHide: true });
}

// The environment of Edge: a copy of `env` without `__COMPAT_LAYER` (with it Edge starts itself again and the first process ends with
// code 0; 4.25). Names of variables have no case in Windows, and a copy of `process.env` keeps the case of each name (DW-475).
export function envWithoutCompatLayer(env = process.env) {
  return Object.fromEntries(Object.entries(env).filter(([name]) => name.toUpperCase() !== '__COMPAT_LAYER'));
}

// The name of a copy of the service profile is `ms-service-profile-<pid of its owner>-<6 characters>`, so the owner is known from the
// moment the folder exists. A copy of the code before backlog-56 has no pid.
const COPY_PREFIX = 'ms-service-profile-';
const COPY_NAME = new RegExp(`^${COPY_PREFIX}(?:([1-9][0-9]{0,9})-)?[A-Za-z0-9]{6}$`);
const NAMELESS_COPY_AGE_MS = 60 * 60 * 1000;

// Edge keeps `lockfile` open for the whole life of the profile. Every error of the open but "no such file" counts as held.
function lockfileHeld(dir) {
  try {
    closeSync(openSync(join(dir, 'lockfile'), 'r+'));
    return false;
  } catch (error) {
    return error.code !== 'ENOENT';
  }
}

function processLives(pid) {
  try {
    process.kill(pid, 0);
    return true;
  } catch (error) {
    return error.code !== 'ESRCH';
  }
}

// Removes the old copies of the service profile in `root` (DW-545): a killed run never reaches `close()`, and its copy holds the session
// cookies. It takes only real folders with the name of a copy, directly in `root`; a link is none. A copy is in use, and stays, while
// Edge holds its `lockfile`, while the process in its name lives or, with no pid in the name, for one hour after its last change. In doubt
// a copy stays. It never throws, and it says numbers only: no path, no name and nothing of a profile.
function removeStaleCopies(root) {
  let removed = 0;
  let left = 0;
  let entries;
  try {
    entries = readdirSync(root, { withFileTypes: true });
  } catch {
    console.error('cdp: the temp folder could not be listed, so no old copy of the service profile was removed');
    return { removed, left };
  }
  for (const entry of entries) {
    const name = COPY_NAME.exec(entry.name);
    if (name === null || !entry.isDirectory()) continue;
    const dir = join(root, entry.name);
    const owner = name[1] === undefined ? null : Number(name[1]);
    try {
      if (lockfileHeld(dir)) continue;
      if (owner === null ? Date.now() - statSync(dir).mtimeMs < NAMELESS_COPY_AGE_MS : processLives(owner)) continue;
    } catch {
      continue; // It went away or cannot be read.
    }
    try {
      rmSync(dir, { recursive: true, force: true, maxRetries: 2, retryDelay: 100 });
    } catch {
      // The check below counts what stays.
    }
    if (existsSync(dir)) left++;
    else removed++;
  }
  if (left > 0) console.error(`cdp: ${left} old ${left === 1 ? 'copy' : 'copies'} of the service profile could not be removed from the temp folder`);
  return { removed, left };
}

// Starts Edge on a copy of the service profile and returns `{ cdp, profileDir, port, close, staleCopies }`. The client is of `account-read`
// or `account-manual` only: any other mode, also `fixture`, and a bad option of the client are an error before the copy exists and before a
// process starts. Before the copy it removes the old copies in the folder of the copies; `staleCopies` is `{ removed, left }`, the number
// of those that went and of those that could not go. A missing `edgePath` or `source` is an error before the copy. Every wait has a limit (`limits.portFileTimeoutMs`,
// `limits.targetTimeoutMs`, 30 000 ms each) and ends when the process exits; a failure after the start ends the process and removes the copy
// before it throws. `close()` ends the client, kills the tree of the process, removes the copy and returns `true` when it is gone. When the
// client has a violation, the helper kills the tree itself once the socket closes (a spare for `Browser.close`).
// `launcher` (`{ copy, spawn, killTree }`) is for the tests; the defaults are `copyServiceProfile`, `spawn` and `taskkill`.
export async function openServiceProfile({ mode, options = {}, source = sourceProfile, edgePath = EDGE, tempRoot = tmpdir(), limits = {}, launcher = {} } = {}) {
  if (mode !== 'account-read' && mode !== 'account-manual') throw new Error(`cdp: openServiceProfile gives a client of account-read or account-manual only (got ${JSON.stringify(mode)})`);
  checkModeAndOptions(mode, options);
  if (typeof edgePath !== 'string' || !existsSync(edgePath)) throw new Error(`cdp: the Edge to start does not exist: ${edgePath}`);
  if (typeof source !== 'string' || !existsSync(source)) throw new Error(`cdp: the service profile to copy does not exist: ${source}`);
  const { copy = copyServiceProfile, spawn: start = spawn, killTree = killProcessTree } = launcher;
  const { portFileTimeoutMs = 30_000, targetTimeoutMs = 30_000 } = limits;

  const staleCopies = removeStaleCopies(tempRoot);
  const profileDir = mkdtempSync(join(tempRoot, `${COPY_PREFIX}${process.pid}-`));
  let child = null;
  let cdp = null;
  let exitInfo = null;
  let closing = null;
  let killed = false;
  // The tree is ended once, whoever asks first (the violation or `close()`): a second `taskkill` could meet a reused pid.
  const kill = () => {
    if (child === null || killed) return;
    killed = true;
    killTree(child.pid);
  };
  const shutdown = async () => {
    if (cdp !== null) cdp.close();
    kill();
    try {
      rmSync(profileDir, { recursive: true, force: true, maxRetries: 20, retryDelay: 250 });
    } catch {
      // The check below tells the caller that the copy stays.
    }
    return !existsSync(profileDir);
  };
  const close = () => (closing ??= shutdown());

  try {
    copy(source, profileDir);
    // A stale port file of the source would pass for the port of this start.
    rmSync(join(profileDir, 'DevToolsActivePort'), { force: true });
    child = start(edgePath, serviceEdgeArguments(profileDir), { env: envWithoutCompatLayer(), stdio: 'ignore' });
    child.on('exit', (code) => {
      exitInfo ??= { code };
    });
    // Without a listener a failed start is an uncaught exception, and the cleanup below does not run.
    child.on('error', (error) => {
      exitInfo ??= { error };
    });

    // The port is only in the file of the profile (line 1; line 2 is the path of the browser socket). Wait for it, for the exit, or for the limit.
    const portFile = join(profileDir, 'DevToolsActivePort');
    const fileDeadline = Date.now() + portFileTimeoutMs;
    let port = 0;
    for (;;) {
      if (exitInfo !== null) throw new Error(`Edge exited (${exitInfo.error === undefined ? `code ${exitInfo.code}` : exitInfo.error.message}) before DevToolsActivePort appeared: ${edgePath}`);
      if (existsSync(portFile)) {
        let text = '';
        try {
          text = readFileSync(portFile, 'utf8');
        } catch {
          // Edge may still hold the file while it writes it: read it again on the next pass.
        }
        const lines = text.split(/\r?\n/);
        if (lines.length >= 2 && /^\d+$/.test(lines[0]) && Number(lines[0]) > 0) {
          port = Number(lines[0]);
          break;
        }
      }
      if (Date.now() >= fileDeadline) throw new Error(`DevToolsActivePort did not appear in ${portFileTimeoutMs} ms: ${portFile}`);
      await pause(Math.min(50, Math.max(1, fileDeadline - Date.now())));
    }

    // The page target by the rule of DW-409, waited for until `/json/list` has one.
    const targetDeadline = Date.now() + targetTimeoutMs;
    let target;
    for (;;) {
      if (exitInfo !== null) throw new Error(`Edge exited (code ${exitInfo.code ?? exitInfo.error?.message}) before a page target appeared in /json/list`);
      try {
        // One request may use only the time left, so the whole wait stays within its limit.
        const signal = AbortSignal.timeout(Math.max(1, targetDeadline - Date.now()));
        const list = await (await fetch(`http://127.0.0.1:${port}/json/list`, { signal })).json();
        target = selectPageTarget(list);
        if (typeof target.webSocketDebuggerUrl !== 'string') throw new Error('the page target has no webSocketDebuggerUrl');
        break;
      } catch (error) {
        if (Date.now() >= targetDeadline) throw new Error(`no page target in ${targetTimeoutMs} ms: ${error instanceof Error ? error.message : String(error)}`);
        await pause(100);
      }
    }

    // The guard sees only what happens after it is set: a page that already stands outside the list (a restored one) is refused here.
    if (mode === 'account-read' && !accountReadAllows(target.url, options)) throw new Error(`AD-19: the page target of account-read is outside its allowed paths (${describeUrl(target.url)})`);
    cdp = await Cdp.open(target.webSocketDebuggerUrl, mode, options, { timeoutMs: targetTimeoutMs });
    const client = cdp;
    void client.closed.then(() => {
      if (client.violation !== null) kill();
    });
    return { cdp, profileDir, port, close, staleCopies };
  } catch (error) {
    await close();
    throw error;
  }
}
