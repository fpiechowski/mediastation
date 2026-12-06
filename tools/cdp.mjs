// The raw CDP client of the tools (AD-19, DW-213): a thin client over the built-in `WebSocket` of Node, with no npm dependency.
// Its types are in `cdp.d.mts` beside it. Not product code. `osk-overlay-probe/run.mjs` still has a client of its own (DW-213, DW-225);
// the PowerShell checks have theirs (DW-404). This module is the one for the Node probes and for the L3 harness.
//
// Every client has a mode and there is no default: a missing mode or one outside `CDP_MODES` is an error before the socket opens.
// The mode is the rule of the client, so a probe cannot do by accident what its mode forbids. A refused command throws in `send`
// before any frame leaves, so the server never sees it.
//
//   all modes       `Runtime.enable` is never sent, with a session or without one (AD-1: it leaves a trace the page can see).
//   account-manual  The rule of the probes on the real account (`netflix-*`, `netflix-dump-screens.mjs`, `probe-slow-netflix.mjs`):
//                   no `Input.*`; every other command goes through.
//   fixture         The page under test (L3, AD-19). The client takes only `Fetch.enable` until its own `Fetch.enable` has been answered
//                   without an error. That call must have a pattern `{ urlPattern: '*' }` for every resource type and the request stage,
//                   so no request of the page is free before it. What the harness does with each paused request (`fulfillRequest` or
//                   `failRequest`), which new targets it closes and the `Fetch` of the child targets are its own work
//                   (`web/page/edge/harness.ts`); the client only holds the gate and the keys. It is sent without a `sessionId`
//                   (the target of the client is the page); one with a `sessionId` goes out, but it does not open the gate.
//                   `Fetch.disable` is refused. After the gate, `Input.dispatchKeyEvent` goes through only with a `params.code` in
//                   `options.trustedKeys` (the names of the keys of the page: `Space`, `ArrowLeft`, `ArrowRight`); other `Input.*` is refused.
//
// The mode `account-read` (the list of paths, `Page.frameNavigated`) comes with ticket 12 of epic-kontrakt-strony-headless; until then
// it is outside the list and refused.
export const CDP_MODES = Object.freeze(['fixture', 'account-manual']);

// The choice of the page target (DW-409), the one rule for the tools. `targets` is the list of `/json/list` (or of `Target.getTargets`).
// Only a target of `type: 'page'` counts. The target at `about:blank` wins. Without one, the first page whose URL is neither
// `edge://` (such as `edge://sync-confirmation-dialog/` on a fresh profile of some Edge versions) nor `devtools://` wins. No such
// page, or a `targets` that is no array, is an error: the caller must not guess a target. The PowerShell module of the checks
// (`MediaStation.Checks.psm1`) gets the same rule in ticket 6 of epic-kontrakt-strony-headless; change both together.
export function selectPageTarget(targets) {
  if (!Array.isArray(targets)) throw new Error(`cdp: the list of targets must be an array (got ${typeof targets})`);
  const pages = targets.filter((target) => target?.type === 'page');
  const found = pages.find((target) => target.url === 'about:blank') ?? pages.find((target) => typeof target.url === 'string' && !target.url.startsWith('edge://') && !target.url.startsWith('devtools://'));
  if (found === undefined) throw new Error(`cdp: no page target among ${targets.length} targets (${pages.length} of type page)`);
  return found;
}

// Checks the mode and the options before anything else. Returns the set of trusted keys (empty outside `fixture`).
function checkModeAndOptions(mode, options) {
  if (!CDP_MODES.includes(mode)) throw new Error(`cdp: mode is required and must be one of ${CDP_MODES.join(', ')} (got ${JSON.stringify(mode)})`);
  if (options === null || typeof options !== 'object') throw new Error('cdp: options must be an object');
  const { trustedKeys } = options;
  if (trustedKeys === undefined) return new Set();
  if (mode !== 'fixture') throw new Error(`cdp: trustedKeys is an option of the mode fixture, not of ${mode}`);
  if (!Array.isArray(trustedKeys) || trustedKeys.some((key) => typeof key !== 'string')) throw new Error('cdp: trustedKeys must be an array of key names');
  return new Set(trustedKeys);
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
    this.trustedKeys = checkModeAndOptions(mode, options);
    this.mode = mode;
    // Only `fixture` has a gate: 'closed', then 'waiting' for the answer to its `Fetch.enable`, then 'open'.
    this.gate = mode === 'fixture' ? 'closed' : 'open';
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
    this.closed = new Promise((done) => {
      ws.addEventListener('close', () => {
        for (const { fail } of [...this.pending.values()]) fail(new Error('cdp closed'));
        this.pending.clear();
        done();
      });
    });
  }

  // `fn(params, sessionId)` runs for every event `method`; a throw in it is not the client's to handle.
  on(method, fn) {
    if (!this.listeners.has(method)) this.listeners.set(method, []);
    this.listeners.get(method).push(fn);
  }

  // Throws for a command that the mode refuses; nothing was sent. Returns true when this command is the one that opens the gate.
  #check(method, params, sessionId) {
    if (method === 'Runtime.enable') throw new Error('AD-1: Runtime.enable is never sent');
    if (this.mode === 'account-manual') {
      if (method.startsWith('Input.')) throw new Error('AD-19: account-manual sends no Input.*');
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

  async evaluate(expression) {
    const reply = await this.send('Runtime.evaluate', { expression, returnByValue: true });
    if (reply.exceptionDetails) throw new Error(`page evaluate failed: ${reply.exceptionDetails.exception?.description?.slice(0, 200) ?? ''}`);
    return reply.result.value;
  }

  close() {
    this.ws.close();
  }
}
