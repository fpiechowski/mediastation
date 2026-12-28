// Tests of `cdp.mjs`, the CDP client of the tools (AD-19, DW-186, DW-213), without a browser or an account (L4). Two kinds of case:
// a stub socket for the mechanics of the client (ids, sessions, events, time limit, close), and a fake WebSocket server on 127.0.0.1
// (`node:http` and `node:crypto`, no dependency) for the rule of each mode through the real `Cdp.open`: a refused command throws, and
// the server never sees its frame.
//   node --test tools/cdp.test.mjs
import assert from 'node:assert/strict';
import { spawn, spawnSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { EventEmitter } from 'node:events';
import { existsSync, lstatSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, rmSync, symlinkSync, utimesSync, writeFileSync } from 'node:fs';
import { createServer } from 'node:http';
import { tmpdir } from 'node:os';
import { basename, dirname, join } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import * as cdpModule from './cdp.mjs';
import { ACCOUNT_READ_COMMANDS, CDP_MODES, Cdp, SERVICE_EDGE_FLAGS, accountReadAllows, openServiceProfile, selectPageTarget, serviceEdgeArguments } from './cdp.mjs';
import { screenMarkers } from './drift-probe-screens.mjs';
import { EXCLUDED_DIRS, EXCLUDED_FILES, copyServiceProfile, robocopyArguments } from './service-profile.mjs';

const GATE = { patterns: [{ urlPattern: '*' }] };
// The list of the mode `account-read` in the tests (the shape of the Netflix one; its real value is for epic-nocna-sonda-dryfu).
const READ = { origin: 'https://www.netflix.com', allowedPaths: ['/browse', '/title/*'] };
const optionsOf = (mode) => (mode === 'account-read' ? READ : {});

// ── The stub socket ─────────────────────────────────────────────────────────

// A WebSocket stub: `sent` holds the frames, `emit` delivers a message, `shut` closes it.
function fakeSocket() {
  const handlers = { message: [], close: [], open: [], error: [] };
  const ws = {
    readyState: 1,
    sent: [],
    addEventListener: (type, fn) => handlers[type].push(fn),
    send: (text) => ws.sent.push(JSON.parse(text)),
    close: () => ws.shut(),
    emit: (message) => handlers.message.forEach((fn) => fn({ data: JSON.stringify(message) })),
    shut: (event = {}) => {
      ws.readyState = 3;
      handlers.close.forEach((fn) => fn(event));
    },
  };
  return ws;
}

test('Cdp.send: the guard of AD-1 stops Runtime.enable in every mode, with and without a session; account-manual also stops Input.*', () => {
  for (const mode of CDP_MODES) {
    const ws = fakeSocket();
    const cdp = new Cdp(ws, mode, optionsOf(mode));
    for (const options of [undefined, { sessionId: 'S1' }]) assert.throws(() => cdp.send('Runtime.enable', {}, options), /AD-1/);
    assert.equal(ws.sent.length, 0, mode);
  }
  const ws = fakeSocket();
  const cdp = new Cdp(ws, 'account-manual');
  for (const options of [undefined, { sessionId: 'S1' }]) {
    assert.throws(() => cdp.send('Input.dispatchKeyEvent', {}, options), /AD-19/);
    assert.throws(() => cdp.send('Input.insertText', { text: 'x' }, options), /AD-19/);
  }
  assert.equal(ws.sent.length, 0);
});

test('Cdp.send: the frame carries the sessionId only when one is given, and the answer settles the call', async () => {
  const ws = fakeSocket();
  const cdp = new Cdp(ws, 'account-manual');
  const plain = cdp.send('Page.enable');
  const child = cdp.send('Fetch.enable', { patterns: [] }, { sessionId: 'S1' });
  assert.equal('sessionId' in ws.sent[0], false);
  assert.equal(ws.sent[1].sessionId, 'S1');
  ws.emit({ id: ws.sent[1].id, sessionId: 'S1', result: { ok: 2 } });
  ws.emit({ id: ws.sent[0].id, result: { ok: 1 } });
  assert.deepEqual(await plain, { ok: 1 });
  assert.deepEqual(await child, { ok: 2 });
  const failing = cdp.send('Fetch.enable', {}, { sessionId: 'S1' });
  ws.emit({ id: ws.sent[2].id, sessionId: 'S1', error: { message: 'no such domain' } });
  await assert.rejects(failing, /no such domain/);
});

test('Cdp.on: an event reaches its listeners with the params and the sessionId; a frame with an id is no event', () => {
  const ws = fakeSocket();
  const cdp = new Cdp(ws, 'account-manual');
  const seen = [];
  cdp.on('Target.attachedToTarget', (params, sessionId) => seen.push(['a', params.sessionId, sessionId]));
  cdp.on('Target.attachedToTarget', () => seen.push(['b']));
  cdp.on('Fetch.requestPaused', (params, sessionId) => seen.push(['p', params.requestId, sessionId]));
  ws.emit({ method: 'Target.attachedToTarget', params: { sessionId: 'S9' } });
  ws.emit({ method: 'Fetch.requestPaused', params: { requestId: 'R1' }, sessionId: 'S9' });
  ws.emit({ method: 'Other.event' });
  assert.deepEqual(seen, [['a', 'S9', undefined], ['b'], ['p', 'R1', 'S9']]);
});

test('Cdp.send: timeoutMs rejects a call that is never answered, and the late answer does nothing', async () => {
  const ws = fakeSocket();
  const cdp = new Cdp(ws, 'account-manual');
  await assert.rejects(cdp.send('Fetch.enable', {}, { sessionId: 'S1', timeoutMs: 20 }), /cdp timeout: Fetch.enable/);
  assert.equal(cdp.pending.size, 0);
  ws.emit({ id: ws.sent[0].id, result: {} });
  const answered = cdp.send('Page.enable', {}, { timeoutMs: 1000 });
  ws.emit({ id: ws.sent[1].id, result: { fine: true } });
  assert.deepEqual(await answered, { fine: true });
});

test('Cdp: a close rejects the calls in flight, settles `closed`, and a send after it is rejected', async () => {
  const ws = fakeSocket();
  const cdp = new Cdp(ws, 'account-manual');
  const inFlight = cdp.send('Page.enable', {}, { timeoutMs: 1000 });
  ws.shut();
  await assert.rejects(inFlight, /cdp closed/);
  await cdp.closed;
  await assert.rejects(cdp.send('Page.enable'), /cdp closed/);
});

test('Cdp.closeCode: null before the close, the code of the close event after it, set before the calls in flight fail', async () => {
  const ws = fakeSocket();
  const cdp = new Cdp(ws, 'account-manual');
  assert.equal(cdp.closeCode, null);
  let atFailure;
  const inFlight = cdp.send('Page.enable');
  // Read inside the rejection itself: a handler of the promise would run after the whole listener of `close`.
  const [call] = cdp.pending.values();
  const { fail } = call;
  call.fail = (error) => {
    atFailure = cdp.closeCode;
    fail(error);
  };
  ws.shut({ code: 1006 });
  await assert.rejects(inFlight, { message: 'cdp closed' });
  assert.equal(atFailure, 1006);
  assert.equal(cdp.closeCode, 1006);
});

// The probes read these two texts (backlog-57): they stay as they are, character for character, in every mode.
test('Cdp.send: the text of a lost call is exactly `cdp closed` or `cdp timeout: <method>` in every mode', async () => {
  for (const mode of CDP_MODES) {
    const ws = fakeSocket();
    const cdp = new Cdp(ws, mode, optionsOf(mode));
    // The first command of each mode: the one that opens its gate.
    const [method, params] = mode === 'fixture' ? ['Fetch.enable', GATE] : ['Page.enable', {}];
    await assert.rejects(cdp.send(method, params, { timeoutMs: 20 }), { message: `cdp timeout: ${method}` }, mode);
    const inFlight = cdp.send(method, params);
    ws.shut({ code: 1006 });
    await assert.rejects(inFlight, { message: 'cdp closed' }, mode);
    await assert.rejects(cdp.send(method, params), { message: 'cdp closed' }, mode);
  }
});

test('Cdp: a refused command is refused before the socket state, so it throws even on a closed socket', () => {
  const ws = fakeSocket();
  const cdp = new Cdp(ws, 'account-manual');
  ws.shut();
  assert.throws(() => cdp.send('Runtime.enable'), /AD-1/);
  assert.throws(() => cdp.send('Input.insertText'), /AD-19/);
});

// ── The mode and the options ────────────────────────────────────────────────

test('new Cdp: a missing mode, a mode outside the list and bad options throw before anything else', () => {
  for (const mode of [undefined, null, 'bogus', 'account_read', '', 'Fixture']) {
    const ws = fakeSocket();
    assert.throws(() => new Cdp(ws, mode), /fixture, account-read, account-manual/, String(mode));
  }
  assert.deepEqual([...CDP_MODES], ['fixture', 'account-read', 'account-manual']);
  assert.throws(() => new Cdp(fakeSocket(), 'account-manual', { trustedKeys: ['Space'] }), /trustedKeys/);
  assert.throws(() => new Cdp(fakeSocket(), 'fixture', { trustedKeys: 'Space' }), /array of key names/);
  assert.throws(() => new Cdp(fakeSocket(), 'fixture', { trustedKeys: [1] }), /array of key names/);
  assert.throws(() => new Cdp(fakeSocket(), 'fixture', null), /options/);
  assert.doesNotThrow(() => new Cdp(fakeSocket(), 'fixture', { trustedKeys: [] }));
  assert.doesNotThrow(() => new Cdp(fakeSocket(), 'fixture'));
});

test('fixture on a stub: nothing but a Fetch.enable with the pattern of the gate goes out first', () => {
  const ws = fakeSocket();
  const cdp = new Cdp(ws, 'fixture');
  assert.throws(() => cdp.send('Page.navigate', { url: 'https://x/' }), /AD-19/);
  assert.throws(() => cdp.send('Page.enable'), /AD-19/);
  assert.throws(() => cdp.send('Runtime.evaluate', { expression: '1' }), /AD-19/);
  assert.equal(ws.sent.length, 0);
  const gate = cdp.send('Fetch.enable', GATE);
  assert.equal(ws.sent.length, 1);
  assert.equal(cdp.gate, 'waiting');
  assert.throws(() => cdp.send('Page.navigate', { url: 'https://x/' }), /AD-19/);
  ws.emit({ id: ws.sent[0].id, result: {} });
  return gate.then(() => {
    assert.equal(cdp.gate, 'open');
    cdp.send('Page.navigate', { url: 'https://x/' });
    assert.equal(ws.sent.length, 2);
  });
});

test('fixture on a stub: a Fetch.enable that times out, loses the socket or fails to send leaves the gate shut', async () => {
  const slow = fakeSocket();
  const timed = new Cdp(slow, 'fixture');
  await assert.rejects(timed.send('Fetch.enable', GATE, { timeoutMs: 20 }), /cdp timeout: Fetch.enable/);
  assert.equal(timed.gate, 'closed');
  assert.throws(() => timed.send('Page.navigate', { url: 'https://x/' }), /AD-19/);

  const dropped = fakeSocket();
  const lost = new Cdp(dropped, 'fixture');
  const pending = lost.send('Fetch.enable', GATE);
  assert.equal(lost.gate, 'waiting');
  dropped.shut();
  await assert.rejects(pending, /cdp closed/);
  assert.equal(lost.gate, 'closed');

  const broken = fakeSocket();
  broken.send = () => {
    throw new Error('socket went away');
  };
  const unsent = new Cdp(broken, 'fixture');
  await assert.rejects(unsent.send('Fetch.enable', GATE), /socket went away/);
  assert.equal(unsent.gate, 'closed');
});

test('fixture on a stub: an empty requestStage is the request stage, and one pattern of the gate in a list is enough', () => {
  const ws = fakeSocket();
  const cdp = new Cdp(ws, 'fixture');
  cdp.send('Fetch.enable', { patterns: [{ urlPattern: '*', requestStage: '' }] });
  cdp.send('Fetch.enable', { patterns: [{ urlPattern: 'https://a.test/*' }, { urlPattern: '*' }] });
  assert.equal(ws.sent.length, 2);
  assert.throws(() => cdp.send('Fetch.enable', { patterns: [null, { urlPattern: '*', resourceType: 'Script' }] }), /AD-19/);
});

// ── The fake WebSocket server ───────────────────────────────────────────────

const WS_GUID = '258EAFA5-E914-47DA-95CA-C5AB0DC85B11';

// Decodes the frames of the client in `state.buffer` (masked text, 7-bit and 16-bit lengths) and hands each to `on`.
function readFrames(state, chunk, on) {
  state.buffer = Buffer.concat([state.buffer, chunk]);
  for (;;) {
    const b = state.buffer;
    if (b.length < 2) return;
    const opcode = b[0] & 0x0f;
    const masked = (b[1] & 0x80) !== 0;
    let length = b[1] & 0x7f;
    let offset = 2;
    if (length === 126) {
      if (b.length < 4) return;
      length = b.readUInt16BE(2);
      offset = 4;
    } else if (length === 127) {
      throw new Error('fake server: 64-bit lengths are not supported');
    }
    const maskAt = offset;
    if (masked) offset += 4;
    if (b.length < offset + length) return;
    const payload = Buffer.from(b.subarray(offset, offset + length));
    if (masked) for (let i = 0; i < payload.length; i++) payload[i] ^= b[maskAt + (i % 4)];
    state.buffer = b.subarray(offset + length);
    on(opcode, payload);
  }
}

// An unmasked text frame (7-bit or 16-bit length).
function textFrame(text) {
  const payload = Buffer.from(text, 'utf8');
  const head = payload.length < 126 ? Buffer.from([0x81, payload.length]) : Buffer.from([0x81, 126, payload.length >> 8, payload.length & 0xff]);
  return Buffer.concat([head, payload]);
}

// Starts the server. `received` holds every command in order; `connections` counts the TCP connections. By default it answers
// `{ id, result: {} }`; `fail` (a Set of methods) answers `{ id, error }`, `answers` (method -> result) answers a given result, and
// `hold(method)` keeps the answer until the returned `release()` runs. `flush(cdp)` returns when every frame sent before it has arrived.
// `emit(message)` sends an event (a frame without an id) to the client; `onCommand(method, fn)` runs `fn(command)` after the answer to each
// `method` (an event that follows a command, such as `Page.frameNavigated` after a `Runtime.evaluate`). `targets` is the answer of the
// HTTP `/json/list` (one page at `about:blank` that points back to this server by default); `/json/version` answers too.
async function startServer() {
  const received = [];
  const sockets = new Set();
  const fail = new Set();
  const answers = new Map();
  const held = new Map();
  const waiters = [];
  const reactions = new Map();
  const live = new Set();
  let connections = 0;
  let url = '';
  let targets = null;
  const server = createServer((req, res) => {
    const body = req.url === '/json/list' ? (targets ?? [{ id: 'T1', type: 'page', url: 'about:blank', webSocketDebuggerUrl: url }]) : req.url === '/json/version' ? { Browser: 'Fake/1.0' } : null;
    res.writeHead(body === null ? 404 : 200, { 'content-type': 'application/json' });
    res.end(JSON.stringify(body));
  });
  server.on('connection', () => {
    connections++;
  });
  server.on('upgrade', (req, socket) => {
    sockets.add(socket);
    live.add(socket);
    const accept = createHash('sha1').update(req.headers['sec-websocket-key'] + WS_GUID).digest('base64');
    socket.write(`HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: ${accept}\r\n\r\n`);
    const state = { buffer: Buffer.alloc(0) };
    socket.on('data', (chunk) =>
      readFrames(state, chunk, (opcode, payload) => {
        if (opcode === 8) {
          socket.end(Buffer.from([0x88, 0x00]));
          return;
        }
        if (opcode !== 1) return;
        const command = JSON.parse(payload.toString('utf8'));
        received.push(command);
        for (const waiter of [...waiters]) {
          if (waiter.method === command.method) {
            waiters.splice(waiters.indexOf(waiter), 1);
            waiter.done();
          }
        }
        if (command.method === 'Test.barrier') return;
        const reply = () => socket.write(textFrame(JSON.stringify(fail.has(command.method) ? { id: command.id, error: { message: `refused ${command.method}` } } : { id: command.id, result: answers.get(command.method) ?? {} })));
        if (held.has(command.method)) held.get(command.method).push(reply);
        else reply();
        for (const react of reactions.get(command.method) ?? []) react(command);
      }),
    );
    socket.on('error', () => {});
    socket.on('close', () => {
      sockets.delete(socket);
      live.delete(socket);
    });
  });
  await new Promise((done) => server.listen(0, '127.0.0.1', done));
  url = `ws://127.0.0.1:${server.address().port}/`;
  return {
    url,
    port: server.address().port,
    get targets() {
      return targets;
    },
    set targets(list) {
      targets = list;
    },
    received,
    emit(message) {
      for (const socket of live) socket.write(textFrame(JSON.stringify(message)));
    },
    // Sends a close frame with `code` to the client.
    shut(code) {
      for (const socket of live) socket.write(Buffer.from([0x88, 0x02, code >> 8, code & 0xff]));
    },
    onCommand(method, fn) {
      if (!reactions.has(method)) reactions.set(method, []);
      reactions.get(method).push(fn);
    },
    get open() {
      return live.size;
    },
    fail,
    answers,
    get connections() {
      return connections;
    },
    methods: () => received.filter((command) => command.method !== 'Test.barrier').map((command) => command.method),
    hold(method) {
      const replies = [];
      held.set(method, replies);
      return () => {
        held.delete(method);
        for (const reply of replies) reply();
      };
    },
    // TCP keeps the order: when the barrier has arrived, a frame sent before it would have arrived too.
    async flush(cdp) {
      const arrived = new Promise((done) => waiters.push({ method: 'Test.barrier', done }));
      cdp.ws.send(JSON.stringify({ id: 1_000_000, method: 'Test.barrier', params: {} }));
      await arrived;
    },
    async close() {
      for (const socket of sockets) socket.destroy();
      server.closeAllConnections();
      await new Promise((done) => server.close(done));
    },
  };
}

async function withServer(run) {
  const server = await startServer();
  try {
    await run(server);
  } finally {
    await server.close();
  }
}

test('Cdp.open: a missing mode and a mode outside the list reject before a socket is opened', async () => {
  await withServer(async (server) => {
    await assert.rejects(Cdp.open(server.url), /fixture, account-read, account-manual/);
    for (const mode of ['bogus', 'account_read', '']) await assert.rejects(Cdp.open(server.url, mode), /fixture, account-read, account-manual/, mode);
    await assert.rejects(Cdp.open(server.url, 'account-manual', { trustedKeys: ['Space'] }), /trustedKeys/);
    await assert.rejects(Cdp.open(server.url, 'fixture', { trustedKeys: 'Space' }), /array of key names/);
    assert.equal(server.connections, 0);
    const cdp = await Cdp.open(server.url, 'account-manual');
    assert.equal(server.connections, 1);
    cdp.close();
    await cdp.closed;
  });
});

test('Cdp.open: closeCode is the code of the close frame of the server', async () => {
  await withServer(async (server) => {
    const cdp = await Cdp.open(server.url, 'account-manual');
    assert.equal(cdp.closeCode, null);
    server.shut(4001);
    await cdp.closed;
    assert.equal(cdp.closeCode, 4001);
  });
});

// A server that takes the upgrade request and then either stays silent (`silent`) or drops the connection (`drop`).
async function withStalledServer(behavior, run) {
  const sockets = new Set();
  const server = createServer();
  server.on('upgrade', (_req, socket) => {
    sockets.add(socket);
    socket.on('error', () => {});
    if (behavior === 'drop') socket.destroy();
  });
  await new Promise((done) => server.listen(0, '127.0.0.1', done));
  try {
    await run(`ws://127.0.0.1:${server.address().port}/`);
  } finally {
    for (const socket of sockets) socket.destroy();
    server.closeAllConnections();
    await new Promise((done) => server.close(done));
  }
}

test('Cdp.open: timeoutMs rejects a handshake that never ends', async () => {
  await withStalledServer('silent', async (url) => {
    const started = Date.now();
    await assert.rejects(Cdp.open(url, 'fixture', {}, { timeoutMs: 200 }), /did not open in 200 ms/);
    assert.ok(Date.now() - started < 5_000);
  });
});

test('Cdp.open: a connection that closes before the handshake ends rejects the open', async () => {
  await withStalledServer('drop', async (url) => {
    await assert.rejects(Cdp.open(url, 'fixture'), /ws (error|closed before open)/);
  });
});

test('Cdp.open, account-manual: an ordinary command goes through and is answered; Runtime.enable and Input.* never reach the server', async () => {
  await withServer(async (server) => {
    server.answers.set('Page.navigate', { frameId: 'F1' });
    const cdp = await Cdp.open(server.url, 'account-manual');
    assert.deepEqual(await cdp.send('Page.navigate', { url: 'https://example.test/' }), { frameId: 'F1' });
    assert.deepEqual(await cdp.send('Network.clearBrowserCookies'), {});
    assert.throws(() => cdp.send('Runtime.enable'), /AD-1/);
    assert.throws(() => cdp.send('Runtime.enable', {}, { sessionId: 'S1' }), /AD-1/);
    assert.throws(() => cdp.send('Input.dispatchKeyEvent', { code: 'Space' }), /AD-19/);
    assert.throws(() => cdp.send('Input.insertText', { text: 'x' }), /AD-19/);
    await server.flush(cdp);
    assert.deepEqual(server.methods(), ['Page.navigate', 'Network.clearBrowserCookies']);
    cdp.close();
    await cdp.closed;
  });
});

test('Cdp.open, fixture: nothing but Fetch.enable goes out before the gate; after the answer the page commands go through', async () => {
  await withServer(async (server) => {
    const cdp = await Cdp.open(server.url, 'fixture');
    assert.throws(() => cdp.send('Page.navigate', { url: 'https://example.test/' }), /AD-19/);
    assert.throws(() => cdp.send('Page.enable'), /AD-19/);
    assert.throws(() => cdp.send('Runtime.evaluate', { expression: '1' }), /AD-19/);
    await server.flush(cdp);
    assert.deepEqual(server.methods(), []);
    await cdp.send('Fetch.enable', GATE);
    assert.deepEqual(await cdp.send('Page.navigate', { url: 'https://example.test/' }), {});
    assert.deepEqual(server.methods(), ['Fetch.enable', 'Page.navigate']);
    assert.deepEqual(server.received.find((command) => command.method === 'Fetch.enable').params, GATE);
    cdp.close();
    await cdp.closed;
  });
});

test('Cdp.open, fixture: a command sent while the Fetch.enable is not yet answered is refused', async () => {
  await withServer(async (server) => {
    const release = server.hold('Fetch.enable');
    const cdp = await Cdp.open(server.url, 'fixture');
    const gate = cdp.send('Fetch.enable', GATE);
    assert.throws(() => cdp.send('Page.navigate', { url: 'https://example.test/' }), /AD-19/);
    await server.flush(cdp);
    assert.deepEqual(server.methods(), ['Fetch.enable']);
    release();
    await gate;
    await cdp.send('Page.navigate', { url: 'https://example.test/' });
    assert.deepEqual(server.methods(), ['Fetch.enable', 'Page.navigate']);
    cdp.close();
    await cdp.closed;
  });
});

test('Cdp.open, fixture: a Fetch.enable without the pattern of the gate sends no frame, before and after the gate; Fetch.disable never goes out', async () => {
  await withServer(async (server) => {
    const cdp = await Cdp.open(server.url, 'fixture');
    const wrong = [
      {},
      { patterns: [] },
      { patterns: [{ urlPattern: 'https://example.test/*' }] },
      { patterns: [{ urlPattern: '*', resourceType: 'Document' }] },
      { patterns: [{ urlPattern: '*', requestStage: 'Response' }] },
      { patterns: 'all' },
    ];
    const bad = () => {
      for (const params of wrong) assert.throws(() => cdp.send('Fetch.enable', params), /AD-19/, JSON.stringify(params));
      assert.throws(() => cdp.send('Fetch.enable'), /AD-19/);
      assert.throws(() => cdp.send('Fetch.disable'), /AD-19/);
      assert.throws(() => cdp.send('Fetch.disable', {}, { sessionId: 'S1' }), /AD-19/);
    };
    bad();
    await server.flush(cdp);
    assert.deepEqual(server.methods(), []);
    await cdp.send('Fetch.enable', GATE);
    await cdp.send('Fetch.enable', { patterns: [{ urlPattern: '*', requestStage: 'Request' }] });
    bad();
    await server.flush(cdp);
    assert.deepEqual(server.methods(), ['Fetch.enable', 'Fetch.enable']);
    cdp.close();
    await cdp.closed;
  });
});

test('Cdp.open, fixture: an error answer to Fetch.enable rejects the call and keeps the gate shut until a Fetch.enable is answered', async () => {
  await withServer(async (server) => {
    server.fail.add('Fetch.enable');
    const cdp = await Cdp.open(server.url, 'fixture');
    await assert.rejects(cdp.send('Fetch.enable', GATE), /refused Fetch.enable/);
    assert.throws(() => cdp.send('Page.navigate', { url: 'https://example.test/' }), /AD-19/);
    server.fail.delete('Fetch.enable');
    await cdp.send('Fetch.enable', GATE);
    await cdp.send('Page.navigate', { url: 'https://example.test/' });
    assert.deepEqual(server.methods(), ['Fetch.enable', 'Fetch.enable', 'Page.navigate']);
    cdp.close();
    await cdp.closed;
  });
});

test('Cdp.open, fixture: a Fetch.enable with a sessionId goes out but does not open the gate', async () => {
  await withServer(async (server) => {
    const cdp = await Cdp.open(server.url, 'fixture');
    await cdp.send('Fetch.enable', GATE, { sessionId: 'S1' });
    assert.throws(() => cdp.send('Page.navigate', { url: 'https://example.test/' }), /AD-19/);
    assert.throws(() => cdp.send('Page.navigate', { url: 'https://example.test/' }, { sessionId: 'S1' }), /AD-19/);
    await server.flush(cdp);
    assert.deepEqual(server.methods(), ['Fetch.enable']);
    assert.equal(server.received.find((command) => command.method === 'Fetch.enable').sessionId, 'S1');
    cdp.close();
    await cdp.closed;
  });
});

test('Cdp.open, fixture: Runtime.enable is refused also after the gate, with and without a session', async () => {
  await withServer(async (server) => {
    const cdp = await Cdp.open(server.url, 'fixture');
    await cdp.send('Fetch.enable', GATE);
    assert.throws(() => cdp.send('Runtime.enable'), /AD-1/);
    assert.throws(() => cdp.send('Runtime.enable', {}, { sessionId: 'S1' }), /AD-1/);
    await server.flush(cdp);
    assert.deepEqual(server.methods(), ['Fetch.enable']);
    cdp.close();
    await cdp.closed;
  });
});

test('Cdp.open, fixture: a key goes out only after the gate and only when its code is in trustedKeys; every other Input.* is refused', async () => {
  await withServer(async (server) => {
    const cdp = await Cdp.open(server.url, 'fixture', { trustedKeys: ['Space', 'ArrowLeft'] });
    assert.throws(() => cdp.send('Input.dispatchKeyEvent', { type: 'keyDown', code: 'Space' }), /AD-19/);
    await cdp.send('Fetch.enable', GATE);
    await cdp.send('Input.dispatchKeyEvent', { type: 'keyDown', code: 'Space' });
    await cdp.send('Input.dispatchKeyEvent', { type: 'keyUp', code: 'ArrowLeft' }, { sessionId: 'S1' });
    assert.throws(() => cdp.send('Input.dispatchKeyEvent', { type: 'keyDown', code: 'Backspace' }), /AD-19/);
    assert.throws(() => cdp.send('Input.dispatchKeyEvent', { type: 'keyDown' }), /AD-19/);
    assert.throws(() => cdp.send('Input.dispatchKeyEvent'), /AD-19/);
    assert.throws(() => cdp.send('Input.dispatchMouseEvent', { type: 'mousePressed', code: 'Space' }), /AD-19/);
    assert.throws(() => cdp.send('Input.insertText', { text: 'x', code: 'Space' }), /AD-19/);
    await server.flush(cdp);
    assert.deepEqual(server.methods(), ['Fetch.enable', 'Input.dispatchKeyEvent', 'Input.dispatchKeyEvent']);
    cdp.close();
    await cdp.closed;
  });
});

test('Cdp.open, fixture: without trustedKeys no key goes out', async () => {
  await withServer(async (server) => {
    const cdp = await Cdp.open(server.url, 'fixture');
    await cdp.send('Fetch.enable', GATE);
    assert.throws(() => cdp.send('Input.dispatchKeyEvent', { type: 'keyDown', code: 'Space' }), /AD-19/);
    await server.flush(cdp);
    assert.deepEqual(server.methods(), ['Fetch.enable']);
    cdp.close();
    await cdp.closed;
  });
});

test('Cdp.evaluate: the frames of both lengths cross the fake server, and an exception of the page is an error', async () => {
  await withServer(async (server) => {
    const cdp = await Cdp.open(server.url, 'fixture');
    await cdp.send('Fetch.enable', GATE);
    const longExpression = `"${'a'.repeat(300)}"`;
    server.answers.set('Runtime.evaluate', { result: { value: 'v'.repeat(300) } });
    assert.equal(await cdp.evaluate(longExpression), 'v'.repeat(300));
    assert.equal(server.received.at(-1).params.expression, longExpression);
    server.answers.set('Runtime.evaluate', { exceptionDetails: { exception: { description: 'ReferenceError: x' } } });
    await assert.rejects(cdp.evaluate('x'), /page evaluate failed: ReferenceError: x/);
    cdp.close();
    await cdp.closed;
  });
});

// ── The choice of the page target (DW-409) ─────────────────────────────────

// The cases are the table `fixtures/cdp-targets.json`, the same one that `check-checks-module.ps1` runs on `Select-CdpPageTarget`.
// The table is read inside the tests: a file that is absent or no JSON makes `the shape` red, not the whole file of tests.
const TARGET_TABLE = new URL('./fixtures/cdp-targets.json', import.meta.url);
const readTargetCases = () => JSON.parse(readFileSync(TARGET_TABLE, 'utf8')).cases;
const targetCases = (() => {
  try {
    return readTargetCases();
  } catch {
    return [];
  }
})();

test('selectPageTarget table: the shape', () => {
  const cases = readTargetCases();
  assert.ok(Array.isArray(cases) && cases.length >= 1, 'the table has no case');
  const names = cases.map((row) => row.name);
  assert.equal(new Set(names).size, names.length, 'a name is twice in the table');
  for (const row of cases) {
    assert.match(row.name, /^[a-z0-9-]+$/);
    assert.ok(row.targets === null || Array.isArray(row.targets), `${row.name}: 'targets' is neither null nor a list`);
    assert.equal(Number('expect' in row) + Number('error' in row), 1, `${row.name}: exactly one of 'expect' and 'error'`);
    if ('expect' in row) assert.equal((row.targets ?? []).filter((target) => target?.id === row.expect).length, 1, `${row.name}: 'expect' is not the id of one target`);
    else assert.ok(typeof row.error === 'string' && row.error !== '', `${row.name}: 'error' is no text`);
  }
  assert.ok(cases.some((row) => row.targets === null), "no row with 'targets': null");
});

for (const row of targetCases) {
  test(`selectPageTarget table: ${row.name}`, () => {
    if ('expect' in row) assert.equal(selectPageTarget(row.targets), row.targets.find((target) => target?.id === row.expect));
    else assert.throws(() => selectPageTarget(row.targets), (error) => error.message.includes(row.error));
  });
}

// Only here, not in the table: PowerShell cannot say these inputs. It has no `undefined`, and its `[object[]]` parameter makes a list of
// one item of a string, a number or one object.
test('selectPageTarget: undefined is an empty list, and another value that is no array is an error', () => {
  assert.throws(() => selectPageTarget(undefined), /no page target among 0 targets \(0 of type page\)/);
  for (const list of ['about:blank', { type: 'page', url: 'about:blank' }, 1]) assert.throws(() => selectPageTarget(list), /must be an array/);
});

// ── The mode account-read (AD-19, ticket 12 of epic-kontrakt-strony-headless) ──

const until = async (check, what, ms = 3000) => {
  const end = Date.now() + ms;
  while (!check()) {
    if (Date.now() > end) throw new Error(`timeout: ${what}`);
    await new Promise((done) => setTimeout(done, 5));
  }
};

// A client of `account-read` on the fake server, past its gate.
async function openRead(server, options = READ) {
  const cdp = await Cdp.open(server.url, 'account-read', options);
  await cdp.send('Page.enable');
  return cdp;
}

test('accountReadAllows: about:blank, the origin and the paths of the list; query and hash do not count; an address that does not parse does not pass', () => {
  const rows = [
    ['about:blank', true],
    ['https://www.netflix.com/browse', true],
    ['https://www.netflix.com/browse?jbv=1#top', true],
    ['https://www.netflix.com/title/80100172', true],
    ['https://www.netflix.com/title/80100172/extra', true],
    ['https://WWW.NETFLIX.COM/browse', true],
    ['https://www.netflix.com/browse/', false],
    ['https://www.netflix.com/browser', false],
    ['https://www.netflix.com/title/', false],
    ['https://www.netflix.com/title', false],
    ['https://www.netflix.com/watch/1', false],
    ['https://www.netflix.com/', false],
    ['https://evil.test/browse', false],
    ['https://www.netflix.com.evil.test/browse', false],
    ['http://www.netflix.com/browse', false],
    ['https://www.netflix.com:8443/browse', false],
    ['https://user@www.netflix.com/browse', true],
    ['about:blank#x', false],
    ['data:text/html,<p>x</p>', false],
    ['chrome-error://chromewebdata/', false],
    ['nie-url', false],
    ['', false],
    [undefined, false],
    [null, false],
    [42, false],
  ];
  for (const [url, allowed] of rows) assert.equal(accountReadAllows(url, READ), allowed, String(url));
  assert.equal(accountReadAllows('https://www.netflix.com/anything', { origin: READ.origin, allowedPaths: ['/*'] }), true);
  assert.equal(accountReadAllows('https://www.netflix.com/', { origin: READ.origin, allowedPaths: ['/*'] }), false);
});

test('account-read options: origin and allowedPaths are required, checked and allowed in no other mode; each error comes before a socket', async () => {
  const bad = [
    {},
    { origin: READ.origin },
    { allowedPaths: READ.allowedPaths },
    { ...READ, origin: 'http://www.netflix.com' },
    { ...READ, origin: 'https://www.netflix.com/' },
    { ...READ, origin: 'https://www.netflix.com/browse' },
    { ...READ, origin: 'netflix.com' },
    { ...READ, origin: 7 },
    { ...READ, allowedPaths: [] },
    { ...READ, allowedPaths: '/browse' },
    { ...READ, allowedPaths: ['browse'] },
    { ...READ, allowedPaths: ['/browse', 3] },
    { ...READ, allowedPaths: ['/browse?x=1'] },
    { ...READ, allowedPaths: ['/br*wse'] },
    { ...READ, allowedPaths: ['/title*'] },
    { ...READ, trustedKeys: ['Space'] },
  ];
  for (const options of bad) assert.throws(() => new Cdp(fakeSocket(), 'account-read', options), /cdp: (origin|allowedPaths|trustedKeys)/, JSON.stringify(options));
  assert.throws(() => new Cdp(fakeSocket(), 'account-read'), /origin/);
  for (const mode of ['fixture', 'account-manual']) {
    assert.throws(() => new Cdp(fakeSocket(), mode, { origin: READ.origin }), /account-read, not of/, mode);
    assert.throws(() => new Cdp(fakeSocket(), mode, { allowedPaths: ['/browse'] }), /account-read, not of/, mode);
  }
  assert.doesNotThrow(() => new Cdp(fakeSocket(), 'account-read', READ));
  await withServer(async (server) => {
    for (const options of [undefined, {}, { origin: READ.origin }, { ...READ, allowedPaths: [] }]) await assert.rejects(Cdp.open(server.url, 'account-read', options), /cdp:/);
    await assert.rejects(Cdp.open(server.url, 'fixture', { origin: READ.origin }), /account-read, not of/);
    assert.equal(server.connections, 0);
  });
});

test('account-read on a stub: nothing but Page.enable goes out before its answer; it is no Page.enable of a child target that opens the gate', async () => {
  const ws = fakeSocket();
  const cdp = new Cdp(ws, 'account-read', READ);
  for (const [method, params] of [
    ['Page.navigate', { url: 'https://www.netflix.com/browse' }],
    ['DOM.getDocument', {}],
    ['Page.captureScreenshot', {}],
    ['Browser.getVersion', {}],
  ]) assert.throws(() => cdp.send(method, params), /AD-19: account-read sends nothing before its Page.enable/, method);
  // The list comes before the gate (R6-d): a command outside it gets the reason of the list, also before the gate.
  for (const [method, params] of [
    ['Runtime.evaluate', { expression: '1' }],
    ['Network.enable', {}],
    ['Page.getFrameTree', {}],
  ]) assert.throws(() => cdp.send(method, params), /AD-19: account-read sends only the commands of its list \(/, method);
  assert.equal(ws.sent.length, 0);
  const child = cdp.send('Page.enable', {}, { sessionId: 'S1' });
  assert.equal(cdp.gate, 'closed');
  assert.throws(() => cdp.send('Page.navigate', { url: 'about:blank' }), /AD-19/);
  const gate = cdp.send('Page.enable');
  assert.equal(cdp.gate, 'waiting');
  assert.throws(() => cdp.send('Page.navigate', { url: 'about:blank' }), /AD-19/);
  assert.equal(ws.sent.length, 2);
  ws.emit({ id: ws.sent[0].id, sessionId: 'S1', result: {} });
  await child;
  assert.equal(cdp.gate, 'waiting');
  ws.emit({ id: ws.sent[1].id, result: {} });
  await gate;
  assert.equal(cdp.gate, 'open');
  cdp.send('Page.navigate', { url: 'about:blank' });
  assert.equal(ws.sent.length, 3);
});

test('account-read on a stub: a Page.enable that fails, times out or loses the socket leaves the gate shut', async () => {
  const failing = fakeSocket();
  const refused = new Cdp(failing, 'account-read', READ);
  const first = refused.send('Page.enable');
  failing.emit({ id: failing.sent[0].id, error: { message: 'no such domain' } });
  await assert.rejects(first, /no such domain/);
  assert.equal(refused.gate, 'closed');
  assert.throws(() => refused.send('Page.navigate', { url: 'about:blank' }), /AD-19/);
  const second = refused.send('Page.enable');
  failing.emit({ id: failing.sent[1].id, result: {} });
  await second;
  assert.equal(refused.gate, 'open');

  const slow = new Cdp(fakeSocket(), 'account-read', READ);
  await assert.rejects(slow.send('Page.enable', {}, { timeoutMs: 20 }), /cdp timeout: Page.enable/);
  assert.equal(slow.gate, 'closed');

  const dropped = fakeSocket();
  const lost = new Cdp(dropped, 'account-read', READ);
  const pending = lost.send('Page.enable');
  dropped.shut();
  await assert.rejects(pending, /cdp closed/);
  assert.equal(lost.gate, 'closed');
});

test('account-read on a stub: Input.*, Page.disable, Target.createTarget and Runtime.enable are refused after the gate, with and without a session', async () => {
  const ws = fakeSocket();
  const cdp = new Cdp(ws, 'account-read', READ);
  const gate = cdp.send('Page.enable');
  ws.emit({ id: ws.sent[0].id, result: {} });
  await gate;
  for (const options of [undefined, { sessionId: 'S1' }]) {
    for (const [method, pattern] of [
      ['Input.dispatchKeyEvent', /AD-19: account-read sends no Input/],
      ['Input.dispatchMouseEvent', /AD-19: account-read sends no Input/],
      ['Input.insertText', /AD-19: account-read sends no Input/],
      ['Page.disable', /AD-19: account-read never sends Page.disable/],
      ['Target.createTarget', /AD-19: account-read never sends Target.createTarget/],
      ['Runtime.enable', /AD-1/],
    ]) assert.throws(() => cdp.send(method, { code: 'Space', url: 'about:blank' }, options), pattern, method);
  }
  assert.throws(() => cdp.send('Page.disable'), /AD-19/);
  assert.equal(ws.sent.length, 1);
  assert.equal(cdp.violation, null);
});

test('account-read on a stub: Page.navigate goes out only without a sessionId and only to an address of the list', async () => {
  const ws = fakeSocket();
  const cdp = new Cdp(ws, 'account-read', READ);
  const gate = cdp.send('Page.enable');
  ws.emit({ id: ws.sent[0].id, result: {} });
  await gate;
  for (const url of ['https://www.netflix.com/watch/1', 'https://www.netflix.com/title/', 'https://evil.test/browse', 'nie-url', undefined]) {
    assert.throws(() => cdp.send('Page.navigate', { url }), /AD-19: account-read navigates only to its allowed paths/, String(url));
  }
  assert.throws(() => cdp.send('Page.navigate'), /AD-19/);
  assert.throws(() => cdp.send('Page.navigate', { url: 'https://www.netflix.com/browse' }, { sessionId: 'S1' }), /child target/);
  assert.equal(ws.sent.length, 1);
  cdp.send('Page.navigate', { url: 'https://www.netflix.com/browse?jbv=1' });
  cdp.send('Page.navigate', { url: 'about:blank' });
  assert.equal(ws.sent.length, 3);
  assert.equal(cdp.violation, null);
});

// ── The list of commands of account-read (AD-19, W4; DW-469; ticket 7.2) ──

test('ACCOUNT_READ_COMMANDS (R6-f): the seed of AD-19 in its order, frozen; no option of the client widens it', async () => {
  assert.deepEqual([...ACCOUNT_READ_COMMANDS], ['Page.enable', 'Page.navigate', 'Page.captureScreenshot', 'DOM.getDocument', 'DOM.getOuterHTML', 'DOMSnapshot.captureSnapshot', 'Browser.getVersion', 'Browser.close']);
  assert.ok(Object.isFrozen(ACCOUNT_READ_COMMANDS));
  assert.throws(() => ACCOUNT_READ_COMMANDS.push('Runtime.evaluate'), TypeError);
  assert.ok(!ACCOUNT_READ_COMMANDS.includes('Runtime.evaluate'));
  // The list is no option: another key does not change it, and `commands` is not an option of the mode.
  for (const extra of [{ commands: ['Runtime.evaluate'] }, { allowedCommands: ['Runtime.evaluate'] }]) {
    const ws = fakeSocket();
    const cdp = new Cdp(ws, 'account-read', { ...READ, ...extra });
    const gate = cdp.send('Page.enable');
    ws.emit({ id: ws.sent[0].id, result: {} });
    await gate;
    assert.throws(() => cdp.send('Runtime.evaluate', { expression: '1' }), /AD-19: account-read sends only the commands of its list \(Runtime.evaluate\)/);
    assert.equal(ws.sent.length, 1);
  }
});

test('account-read on a stub: a command outside the list is refused before the gate with the reason of the list, and no frame goes out (R6-d)', () => {
  const ws = fakeSocket();
  const cdp = new Cdp(ws, 'account-read', READ);
  for (const options of [undefined, { sessionId: 'S1' }]) {
    assert.throws(() => cdp.send('Runtime.evaluate', { expression: '1' }, options), /^Error: AD-19: account-read sends only the commands of its list \(Runtime.evaluate\)$/);
  }
  assert.equal(ws.sent.length, 0);
  assert.equal(cdp.gate, 'closed');
});

test('Cdp.open, account-read: each command of the list goes through after the gate; the server sees them in order (R6-a)', async () => {
  await withServer(async (server) => {
    const cdp = await Cdp.open(server.url, 'account-read', READ);
    await cdp.send('Page.enable');
    for (const [method, params] of [
      ['Page.navigate', { url: 'https://www.netflix.com/browse' }],
      ['Page.captureScreenshot', { format: 'png' }],
      ['DOM.getDocument', {}],
      ['DOM.getOuterHTML', { nodeId: 1 }],
      ['DOMSnapshot.captureSnapshot', { computedStyles: [] }],
      ['Browser.getVersion', {}],
      ['Browser.close', {}],
    ]) assert.deepEqual(await cdp.send(method, params), {}, method);
    assert.deepEqual(server.methods(), ACCOUNT_READ_COMMANDS);
    assert.equal(cdp.violation, null);
    cdp.close();
    await cdp.closed;
  });
});

test('Cdp.open, account-read: a command outside the list never reaches the server, with and without a sessionId (R6-b); the frames and the violation stay as they were', async () => {
  await withServer(async (server) => {
    const cdp = await openRead(server);
    await server.flush(cdp);
    const before = server.methods().length;
    assert.equal(before, 1);
    const outside = [
      'Runtime.evaluate', 'Runtime.callFunctionOn', 'Page.reload', 'Page.navigateToHistoryEntry', 'Fetch.enable', 'Input.dispatchMouseEvent', 'Target.setAutoAttach',
      'Network.enable', 'DOM.querySelector', 'Page.getFrameTree', 'Fetch.disable', 'Target.attachToTarget', 'Foo.bar',
    ];
    for (const method of outside) {
      for (const options of [undefined, { sessionId: 'S1' }]) {
        // The reason is pinned: only `Input.*` keeps its older message; every other method is refused by the list.
        const reason = method.startsWith('Input.') ? /AD-19: account-read sends no Input/ : /AD-19: account-read sends only the commands of its list \(/;
        assert.throws(() => cdp.send(method, { expression: '1', url: 'https://www.netflix.com/browse' }, options), reason, `${method} ${JSON.stringify(options)}`);
      }
    }
    await server.flush(cdp);
    assert.equal(server.methods().length, before);
    assert.equal(cdp.violation, null);
    await assert.rejects(cdp.evaluate('1'), /AD-19: account-read sends only the commands of its list \(Runtime.evaluate\)/);
    cdp.close();
    await cdp.closed;
  });
});

// A stub client of `account-read` past its gate.
async function stubRead() {
  const ws = fakeSocket();
  const cdp = new Cdp(ws, 'account-read', READ);
  const gate = cdp.send('Page.enable');
  ws.emit({ id: ws.sent[0].id, result: {} });
  await gate;
  ws.sent.length = 0;
  return { ws, cdp };
}

const MAIN = { id: 'MAIN', url: 'https://www.netflix.com/browse' };
const frameNavigated = (frame, sessionId) => ({ method: 'Page.frameNavigated', params: { frame }, ...(sessionId === undefined ? {} : { sessionId }) });

test('account-read guard on a stub: events inside the list, below the main frame or of a child target leave the client open', async () => {
  const { ws, cdp } = await stubRead();
  ws.emit(frameNavigated(MAIN));
  ws.emit(frameNavigated({ id: 'MAIN', url: 'https://www.netflix.com/title/80100172?x=1' }));
  ws.emit(frameNavigated({ id: 'CHILD', parentId: 'MAIN', url: 'https://ads.evil.test/frame' }));
  ws.emit(frameNavigated({ id: 'MAIN', url: 'https://evil.test/' }, 'S1'));
  ws.emit({ method: 'Page.navigatedWithinDocument', params: { frameId: 'CHILD', url: 'https://evil.test/inner' } });
  ws.emit({ method: 'Page.navigatedWithinDocument', params: { frameId: 'MAIN', url: 'https://evil.test/inner' }, sessionId: 'S1' });
  ws.emit({ method: 'Page.navigatedWithinDocument', params: { frameId: 'MAIN', url: 'https://www.netflix.com/title/1#a' } });
  ws.emit({ method: 'Page.windowOpen', params: { url: 'https://evil.test/' }, sessionId: 'S1' });
  ws.emit({ method: 'Page.windowOpen', params: { url: 'https://www.netflix.com/browse' } });
  ws.emit({ method: 'Page.frameNavigated', params: {} });
  assert.equal(cdp.violation, null);
  assert.equal(ws.sent.length, 0);
  assert.equal(ws.readyState, 1);
});

test('account-read guard on a stub: each of the three events outside the list is a violation that sends Browser.close past the rule of the mode', async () => {
  const cases = [
    ['Page.frameNavigated', frameNavigated({ id: 'MAIN', url: 'https://evil.test/' }), 'https://evil.test/'],
    ['Page.navigatedWithinDocument', { method: 'Page.navigatedWithinDocument', params: { frameId: 'MAIN', url: 'https://www.netflix.com/watch/1' } }, 'https://www.netflix.com/watch/1'],
    ['Page.windowOpen', { method: 'Page.windowOpen', params: { url: 'https://www.netflix.com/watch/2?token=secret#frag' } }, 'https://www.netflix.com/watch/2'],
  ];
  for (const [event, message, url] of cases) {
    const { ws, cdp } = await stubRead();
    ws.emit(frameNavigated(MAIN));
    ws.emit(message);
    assert.deepEqual({ ...cdp.violation, message: undefined }, { result: 'error', event, url, message: undefined }, event);
    assert.match(cdp.violation.message, /^AD-19: account-read left its allowed paths: /);
    assert.ok(!JSON.stringify(cdp.violation).includes('secret'), 'the query stays out of the record and the message');
    assert.ok(!JSON.stringify(cdp.violation).includes('frag'), 'the hash stays out too');
    assert.deepEqual(ws.sent.map((frame) => frame.method), ['Browser.close'], event);
    for (const [method, params] of [['Page.navigate', { url: 'about:blank' }], ['Runtime.evaluate', { expression: '1' }], ['Page.enable', {}]]) assert.throws(() => cdp.send(method, params), /AD-19: account-read left its allowed paths/, `${event} ${method}`);
    assert.equal(ws.sent.length, 1);
    ws.emit({ id: ws.sent[0].id, result: {} });
    await cdp.closed;
    assert.equal(ws.readyState, 3);
  }
});

test('account-read guard on a stub: the record of an address without an origin holds its scheme only, never the body', async () => {
  for (const [url, shown] of [['data:text/html,<p>account secret</p>', 'data:'], ['nie-url', 'nie-url'], [undefined, 'undefined'], ['x'.repeat(100), `${'x'.repeat(60)}...`]]) {
    const { ws, cdp } = await stubRead();
    ws.emit({ method: 'Page.windowOpen', params: { url } });
    assert.equal(cdp.violation.url, shown);
    assert.ok(!cdp.violation.message.includes('secret'));
  }
});

test('account-read guard on a stub: a navigatedWithinDocument before the main frame is known counts; the first violation stays; the calls in flight fail with its message', async () => {
  const { ws, cdp } = await stubRead();
  const running = cdp.send('DOM.getDocument');
  ws.emit({ method: 'Page.navigatedWithinDocument', params: { frameId: 'ANY', url: 'https://evil.test/a' } });
  const first = cdp.violation;
  assert.equal(first.event, 'Page.navigatedWithinDocument');
  await assert.rejects(running, /AD-19: account-read left its allowed paths/);
  ws.emit(frameNavigated({ id: 'MAIN', url: 'https://other.test/' }));
  ws.emit({ method: 'Page.windowOpen', params: { url: 'https://third.test/' } });
  assert.equal(cdp.violation, first);
  assert.deepEqual(ws.sent.map((frame) => frame.method), ['DOM.getDocument', 'Browser.close']);
  assert.equal(cdp.pending.size, 1);
});

test('account-read guard on a stub: the guard runs before the listeners of the caller; the socket closes after 2000 ms when Browser.close is not answered', async (context) => {
  context.mock.timers.enable({ apis: ['setTimeout'] });
  const ws = fakeSocket();
  const cdp = new Cdp(ws, 'account-read', READ);
  const seen = [];
  cdp.on('Page.frameNavigated', () => seen.push(cdp.violation === null ? 'open' : 'violated'));
  const gate = cdp.send('Page.enable');
  ws.emit({ id: ws.sent[0].id, result: {} });
  await gate;
  ws.emit(frameNavigated({ id: 'MAIN', url: 'https://evil.test/' }));
  assert.deepEqual(seen, ['violated']);
  context.mock.timers.tick(1999);
  assert.equal(ws.readyState, 1);
  context.mock.timers.tick(1);
  assert.equal(ws.readyState, 3);
  await cdp.closed;
});

test('account-read guard on a stub: a socket that is already shut, or that fails to send Browser.close, still ends in a closed client', async () => {
  const { ws, cdp } = await stubRead();
  ws.send = () => {
    throw new Error('socket went away');
  };
  ws.emit(frameNavigated({ id: 'MAIN', url: 'https://evil.test/' }));
  assert.ok(cdp.violation !== null);
  await cdp.closed;
  assert.equal(ws.readyState, 3);
  assert.equal(cdp.pending.size, 0);
});

test('violation is always null outside account-read, whatever the page does', async () => {
  for (const mode of ['fixture', 'account-manual']) {
    const ws = fakeSocket();
    const cdp = new Cdp(ws, mode);
    assert.equal(cdp.violation, null);
    ws.emit(frameNavigated({ id: 'MAIN', url: 'https://evil.test/' }));
    ws.emit({ method: 'Page.windowOpen', params: { url: 'https://evil.test/' } });
    assert.equal(cdp.violation, null);
    assert.equal(ws.sent.length, 0);
  }
});

test('Cdp.open, account-read: an address of the list goes through; nothing is sent before the gate; an address outside it never reaches the server', async () => {
  await withServer(async (server) => {
    const cdp = await Cdp.open(server.url, 'account-read', READ);
    assert.throws(() => cdp.send('Page.navigate', { url: 'https://www.netflix.com/browse' }), /AD-19/);
    await server.flush(cdp);
    assert.deepEqual(server.methods(), []);
    await cdp.send('Page.enable');
    assert.deepEqual(await cdp.send('Page.navigate', { url: 'https://www.netflix.com/browse?jbv=1' }), {});
    assert.deepEqual(await cdp.send('Page.navigate', { url: 'https://www.netflix.com/title/80100172' }), {});
    for (const url of ['https://www.netflix.com/watch/1', 'https://www.netflix.com/title/', 'https://evil.test/browse', 'nie-url']) assert.throws(() => cdp.send('Page.navigate', { url }), /AD-19/, url);
    assert.throws(() => cdp.send('Input.dispatchKeyEvent', { code: 'Space' }), /AD-19/);
    assert.throws(() => cdp.send('Runtime.enable'), /AD-1/);
    await server.flush(cdp);
    assert.deepEqual(server.methods(), ['Page.enable', 'Page.navigate', 'Page.navigate']);
    assert.equal(cdp.violation, null);
    cdp.close();
    await cdp.closed;
  });
});

test('Cdp.open, account-read: a navigation of the page outside the list (a redirect or a script after DOM.getDocument) closes the browser; Browser.close reaches the server, the socket closes, send is refused', async () => {
  await withServer(async (server) => {
    // The page navigates by itself: a command of the list is only the moment at which the event comes.
    server.onCommand('DOM.getDocument', () => server.emit(frameNavigated({ id: 'MAIN', url: 'https://evil.test/' })));
    const cdp = await openRead(server);
    server.emit(frameNavigated(MAIN));
    await cdp.send('DOM.getDocument');
    await cdp.closed;
    assert.equal(cdp.violation.result, 'error');
    assert.equal(cdp.violation.event, 'Page.frameNavigated');
    assert.equal(cdp.violation.url, 'https://evil.test/');
    assert.deepEqual(server.methods(), ['Page.enable', 'DOM.getDocument', 'Browser.close']);
    assert.throws(() => cdp.send('Page.navigate', { url: 'about:blank' }), /AD-19: account-read left its allowed paths/);
    await until(() => server.open === 0, 'the server sees the socket close');
  });
});

test('Cdp.open, account-read: a pushState of the page outside the list (navigatedWithinDocument of the main frame) closes the browser', async () => {
  await withServer(async (server) => {
    server.onCommand('DOM.getOuterHTML', () => server.emit({ method: 'Page.navigatedWithinDocument', params: { frameId: 'MAIN', url: 'https://www.netflix.com/watch/1' } }));
    const cdp = await openRead(server);
    server.emit(frameNavigated(MAIN));
    await cdp.send('DOM.getOuterHTML', { nodeId: 1 });
    await cdp.closed;
    assert.equal(cdp.violation.event, 'Page.navigatedWithinDocument');
    assert.deepEqual(server.methods(), ['Page.enable', 'DOM.getOuterHTML', 'Browser.close']);
  });
});

test('Cdp.open, account-read: a window outside the list closes the browser; a window of the list, a child frame and a child target do not', async () => {
  await withServer(async (server) => {
    const cdp = await openRead(server);
    server.emit(frameNavigated(MAIN));
    server.emit(frameNavigated({ id: 'CHILD', parentId: 'MAIN', url: 'https://ads.evil.test/' }));
    server.emit(frameNavigated({ id: 'MAIN', url: 'https://evil.test/' }, 'S1'));
    server.emit({ method: 'Page.windowOpen', params: { url: 'https://www.netflix.com/title/5' } });
    await server.flush(cdp);
    assert.equal(cdp.violation, null);
    server.emit({ method: 'Page.windowOpen', params: { url: 'https://evil.test/pop' } });
    await cdp.closed;
    assert.equal(cdp.violation.event, 'Page.windowOpen');
    assert.deepEqual(server.methods(), ['Page.enable', 'Browser.close']);
  });
});

test('Cdp.open, account-read: a call in flight when the page leaves the list is rejected with the message of the violation', async () => {
  await withServer(async (server) => {
    const cdp = await openRead(server);
    server.emit(frameNavigated(MAIN));
    const release = server.hold('DOM.getOuterHTML');
    const running = cdp.send('DOM.getOuterHTML', { nodeId: 1 });
    await server.flush(cdp);
    server.emit(frameNavigated({ id: 'MAIN', url: 'https://evil.test/' }));
    await assert.rejects(running, /AD-19: account-read left its allowed paths: Page.frameNavigated https:\/\/evil.test\//);
    release();
    await cdp.closed;
  });
});

// ── The helper of the service profile ───────────────────────────────────────

test('SERVICE_EDGE_FLAGS and serviceEdgeArguments: the list of AD-23, port 0, the copy as the profile, about:blank last', () => {
  assert.deepEqual([...SERVICE_EDGE_FLAGS], ['--no-first-run', '--no-default-browser-check', '--autoplay-policy=no-user-gesture-required', '--kiosk', '--mute-audio', '--disable-features=CalculateNativeWinOcclusion']);
  assert.ok(Object.isFrozen(SERVICE_EDGE_FLAGS));
  assert.deepEqual(serviceEdgeArguments('C:\\Temp\\copy'), ['--user-data-dir=C:\\Temp\\copy', '--remote-debugging-port=0', ...SERVICE_EDGE_FLAGS, 'about:blank']);
  assert.ok(!serviceEdgeArguments('x').some((argument) => argument.startsWith('--remote-debugging-port=') && argument !== '--remote-debugging-port=0'));
});

// A launcher for the tests: it copies nothing, starts nothing and records every call. `behavior(args, child, profile)` runs at the start.
function fakeLauncher(behavior) {
  const calls = { copy: [], spawn: [], killTree: [] };
  return {
    calls,
    copy: (source, destination) => {
      calls.copy.push([source, destination]);
    },
    spawn: (command, args, options) => {
      const child = new EventEmitter();
      child.pid = 4242;
      calls.spawn.push({ command, args, options, child });
      const profile = args.find((argument) => argument.startsWith('--user-data-dir=')).slice('--user-data-dir='.length);
      behavior?.(args, child, profile);
      return child;
    },
    killTree: (pid) => {
      calls.killTree.push(pid);
    },
  };
}

const writePort = (profile, port) => writeFileSync(join(profile, 'DevToolsActivePort'), `${port}\n/devtools/browser/fake`);

// A folder that stands for the source profile and one for the copies; both are removed at the end.
async function withFolders(run) {
  const root = mkdtempSync(join(tmpdir(), 'cdp-helper-test-'));
  const source = join(root, 'source');
  const tempRoot = join(root, 'copies');
  mkdirSync(source);
  mkdirSync(tempRoot);
  try {
    await run({ source, tempRoot });
  } finally {
    rmSync(root, { recursive: true, force: true });
  }
}

test('openServiceProfile: fixture, an unknown mode and bad client options reject before a copy exists and before a process starts', async () => {
  await withFolders(async ({ source, tempRoot }) => {
    const launcher = fakeLauncher();
    const base = { source, edgePath: process.execPath, tempRoot, launcher };
    await assert.rejects(openServiceProfile({ ...base, mode: 'fixture' }), /account-read or account-manual only/);
    for (const mode of ['bogus', undefined, '', 'Account-Read']) await assert.rejects(openServiceProfile({ ...base, mode }), /account-read or account-manual only/, String(mode));
    await assert.rejects(openServiceProfile({ ...base, mode: 'account-read' }), /origin/);
    await assert.rejects(openServiceProfile({ ...base, mode: 'account-read', options: { ...READ, allowedPaths: [] } }), /allowedPaths/);
    await assert.rejects(openServiceProfile({ ...base, mode: 'account-manual', options: READ }), /account-read, not of/);
    await assert.rejects(openServiceProfile({ ...base, mode: 'account-manual', options: { trustedKeys: ['Space'] } }), /trustedKeys/);
    await assert.rejects(openServiceProfile(), /account-read or account-manual only/);
    assert.deepEqual(launcher.calls.copy, []);
    assert.deepEqual(launcher.calls.spawn, []);
    assert.deepEqual(readdirNames(tempRoot), []);
  });
});

const readdirNames = (folder) => existsSync(folder) ? readdirSync(folder) : [];

test('openServiceProfile: a missing Edge or a missing source is an error before the copy', async () => {
  await withFolders(async ({ source, tempRoot }) => {
    const launcher = fakeLauncher();
    const options = { mode: 'account-manual', tempRoot, launcher };
    await assert.rejects(openServiceProfile({ ...options, source, edgePath: join(tempRoot, 'no-edge.exe') }), /Edge to start does not exist/);
    await assert.rejects(openServiceProfile({ ...options, source: join(tempRoot, 'no-source'), edgePath: process.execPath }), /service profile to copy does not exist/);
    assert.deepEqual(launcher.calls.copy, []);
    assert.deepEqual(launcher.calls.spawn, []);
    assert.deepEqual(readdirNames(tempRoot), []);
  });
});

test('openServiceProfile, the good path: a copy, Edge on serviceEdgeArguments, the port of the file, a client of the asked mode; close ends the tree and removes the copy', async () => {
  await withFolders(async ({ source, tempRoot }) => {
    for (const mode of ['account-read', 'account-manual']) {
      await withServer(async (server) => {
        let stale = null;
        const launcher = fakeLauncher((args, _child, profile) => {
          stale = existsSync(join(profile, 'DevToolsActivePort'));
          writePort(profile, server.port);
        });
        const copy = launcher.copy;
        launcher.copy = (from, to) => {
          copy(from, to);
          // The source had a port file of its own (the app runs with a fixed port): it must not pass for this start.
          writeFileSync(join(to, 'DevToolsActivePort'), '1\n/devtools/browser/stale');
        };
        const result = await openServiceProfile({ mode, options: optionsOf(mode), source, edgePath: process.execPath, tempRoot, launcher });
        assert.equal(stale, false, `${mode}: the stale port file is gone before the start`);
        assert.equal(result.port, server.port);
        assert.equal(result.cdp.mode, mode);
        assert.ok(result.profileDir.startsWith(join(tempRoot, 'ms-service-profile-')), result.profileDir);
        assert.deepEqual(launcher.calls.copy, [[source, result.profileDir]]);
        assert.equal(launcher.calls.spawn.length, 1);
        const started = launcher.calls.spawn[0];
        assert.equal(started.command, process.execPath);
        assert.deepEqual(started.args, serviceEdgeArguments(result.profileDir));
        assert.equal(started.options.stdio, 'ignore');
        assert.equal('__COMPAT_LAYER' in started.options.env, false);
        assert.equal(existsSync(result.profileDir), true);
        // The client is the one of the mode: account-read refuses a key, and takes its gate.
        assert.throws(() => result.cdp.send('Input.dispatchKeyEvent', { code: 'Space' }), /AD-19/);
        if (mode === 'account-read') await result.cdp.send('Page.enable');
        const closing = result.close();
        assert.equal(result.close(), closing, 'a second close is the first one');
        assert.equal(await closing, true);
        assert.deepEqual(launcher.calls.killTree, [4242]);
        assert.equal(existsSync(result.profileDir), false);
        await result.cdp.closed;
      });
    }
  });
});

test('openServiceProfile: a violation of account-read kills the process tree of Edge once the socket is closed', async () => {
  await withFolders(async ({ source, tempRoot }) => {
    await withServer(async (server) => {
      const launcher = fakeLauncher((_args, _child, profile) => writePort(profile, server.port));
      const result = await openServiceProfile({ mode: 'account-read', options: READ, source, edgePath: process.execPath, tempRoot, launcher });
      await result.cdp.send('Page.enable');
      assert.deepEqual(launcher.calls.killTree, []);
      server.emit(frameNavigated({ id: 'MAIN', url: 'https://evil.test/' }));
      await result.cdp.closed;
      await until(() => launcher.calls.killTree.length === 1, 'the spare kill');
      assert.deepEqual(launcher.calls.killTree, [4242]);
      assert.equal(result.cdp.violation.result, 'error');
      assert.equal(await result.close(), true);
      assert.equal(existsSync(result.profileDir), false);
      assert.deepEqual(launcher.calls.killTree, [4242], 'the tree is ended once, by the violation or by close(), not twice');
    });
  });
});

test('openServiceProfile: a page target of account-read that already stands outside the list is refused, and the cleanup runs; account-manual has no list', async () => {
  await withFolders(async ({ source, tempRoot }) => {
    await withServer(async (server) => {
      for (const url of ['https://www.netflix.com/watch/1', 'https://evil.test/browse', 'https://www.netflix.com/title/']) {
        server.targets = [{ id: 'T1', type: 'page', url, webSocketDebuggerUrl: server.url }];
        const launcher = fakeLauncher((_args, _child, profile) => writePort(profile, server.port));
        await assert.rejects(openServiceProfile({ mode: 'account-read', options: READ, source, edgePath: process.execPath, tempRoot, launcher }), /page target of account-read is outside its allowed paths/, url);
        assert.deepEqual(launcher.calls.killTree, [4242]);
        assert.deepEqual(readdirNames(tempRoot), []);
      }
      server.targets = [{ id: 'T1', type: 'page', url: 'https://www.netflix.com/browse?jbv=1', webSocketDebuggerUrl: server.url }];
      const inList = fakeLauncher((_args, _child, profile) => writePort(profile, server.port));
      const open = await openServiceProfile({ mode: 'account-read', options: READ, source, edgePath: process.execPath, tempRoot, launcher: inList });
      assert.equal(await open.close(), true);
      server.targets = [{ id: 'T1', type: 'page', url: 'https://www.netflix.com/watch/1', webSocketDebuggerUrl: server.url }];
      const manual = fakeLauncher((_args, _child, profile) => writePort(profile, server.port));
      const result = await openServiceProfile({ mode: 'account-manual', source, edgePath: process.execPath, tempRoot, launcher: manual });
      assert.equal(await result.close(), true);
    });
  });
});

test('openServiceProfile: Edge that exits before the port file rejects with "exited", ends the tree and leaves no copy', async () => {
  await withFolders(async ({ source, tempRoot }) => {
    const launcher = fakeLauncher((_args, child) => setTimeout(() => child.emit('exit', 7), 20));
    await assert.rejects(openServiceProfile({ mode: 'account-manual', source, edgePath: process.execPath, tempRoot, launcher }), /Edge exited \(code 7\) before DevToolsActivePort appeared/);
    assert.deepEqual(readdirNames(tempRoot), []);
    assert.deepEqual(launcher.calls.killTree, [4242]);
  });
});

test('openServiceProfile: a process that fails to start rejects with the reason and leaves no copy', async () => {
  await withFolders(async ({ source, tempRoot }) => {
    const launcher = fakeLauncher((_args, child) => setTimeout(() => child.emit('error', new Error('spawn EPERM')), 20));
    await assert.rejects(openServiceProfile({ mode: 'account-manual', source, edgePath: process.execPath, tempRoot, launcher }), /Edge exited \(spawn EPERM\)/);
    assert.deepEqual(readdirNames(tempRoot), []);
  });
});

test('openServiceProfile: a copy that fails starts no process and leaves no folder', async () => {
  await withFolders(async ({ source, tempRoot }) => {
    const launcher = fakeLauncher();
    launcher.copy = () => {
      throw new Error('robocopy exit code 16');
    };
    await assert.rejects(openServiceProfile({ mode: 'account-manual', source, edgePath: process.execPath, tempRoot, launcher }), /robocopy exit code 16/);
    assert.deepEqual(launcher.calls.spawn, []);
    assert.deepEqual(readdirNames(tempRoot), []);
  });
});

test('openServiceProfile: the waits have limits: no port file, a port file with one line, and no page target end in an error and a clean-up', async () => {
  await withFolders(async ({ source, tempRoot }) => {
    const none = fakeLauncher();
    const started = Date.now();
    await assert.rejects(openServiceProfile({ mode: 'account-manual', source, edgePath: process.execPath, tempRoot, launcher: none, limits: { portFileTimeoutMs: 150 } }), /DevToolsActivePort did not appear in 150 ms/);
    assert.ok(Date.now() - started < 5000);
    assert.deepEqual(none.calls.killTree, [4242]);

    const half = fakeLauncher((_args, _child, profile) => writeFileSync(join(profile, 'DevToolsActivePort'), '9222'));
    await assert.rejects(openServiceProfile({ mode: 'account-manual', source, edgePath: process.execPath, tempRoot, launcher: half, limits: { portFileTimeoutMs: 150 } }), /did not appear in 150 ms/);

    for (const text of ['0\nx', 'abc\nx', '-5\nx']) {
      const bad = fakeLauncher((_args, _child, profile) => writeFileSync(join(profile, 'DevToolsActivePort'), text));
      await assert.rejects(openServiceProfile({ mode: 'account-manual', source, edgePath: process.execPath, tempRoot, launcher: bad, limits: { portFileTimeoutMs: 100 } }), /did not appear/, text);
    }

    await withServer(async (server) => {
      server.targets = [{ id: 'bg', type: 'background_page', url: 'about:blank' }];
      const noPage = fakeLauncher((_args, _child, profile) => writePort(profile, server.port));
      await assert.rejects(openServiceProfile({ mode: 'account-manual', source, edgePath: process.execPath, tempRoot, launcher: noPage, limits: { targetTimeoutMs: 250 } }), /no page target in 250 ms/);
      assert.deepEqual(noPage.calls.killTree, [4242]);
      server.targets = [{ id: 'T1', type: 'page', url: 'about:blank' }];
      const noSocket = fakeLauncher((_args, _child, profile) => writePort(profile, server.port));
      await assert.rejects(openServiceProfile({ mode: 'account-manual', source, edgePath: process.execPath, tempRoot, launcher: noSocket, limits: { targetTimeoutMs: 250 } }), /no page target in 250 ms/);
    });
    assert.deepEqual(readdirNames(tempRoot), []);
  });
});

test('openServiceProfile: a socket that does not open rejects, ends the tree and removes the copy', async () => {
  await withFolders(async ({ source, tempRoot }) => {
    await withStalledServer('silent', async (url) => {
      const port = Number(new URL(url).port);
      await withServer(async (server) => {
        server.targets = [{ id: 'T1', type: 'page', url: 'about:blank', webSocketDebuggerUrl: url }];
        const launcher = fakeLauncher((_args, _child, profile) => writePort(profile, server.port));
        await assert.rejects(openServiceProfile({ mode: 'account-manual', source, edgePath: process.execPath, tempRoot, launcher, limits: { targetTimeoutMs: 200 } }), /did not open in 200 ms/);
        assert.ok(port > 0);
        assert.deepEqual(launcher.calls.killTree, [4242]);
        assert.deepEqual(readdirNames(tempRoot), []);
      });
    });
  });
});

// ── The old copies of the service profile (DW-545) ──────────────────────────
// Every case works on stand-in folders in a `tempRoot` of its own: none lists or cleans the real temp folder.

const onlyWindows = process.platform !== 'win32' && 'the rule is about files and processes of Windows';

// A pid with no process: a Node that has ended.
const deadPid = () => spawnSync(process.execPath, ['-e', ''], { windowsHide: true }).pid;

const cookies = (copy) => join(copy, 'Default', 'Network', 'Cookies');

// A copy as a killed run leaves it. `old`: its last change was two hours ago (set after its files are in).
function makeCopy(tempRoot, name, { old = false } = {}) {
  const copy = join(tempRoot, name);
  mkdirSync(dirname(cookies(copy)), { recursive: true });
  writeFileSync(cookies(copy), 'session');
  if (old) {
    const before = new Date(Date.now() - 2 * 60 * 60 * 1000);
    utimesSync(copy, before, before);
  }
  return copy;
}

const deadCopy = (tempRoot, suffix = 'dead01') => makeCopy(tempRoot, `ms-service-profile-${deadPid()}-${suffix}`);

async function withStandIns(run) {
  await withFolders(async (folders) => {
    await withServer((server) => run({ ...folders, server }));
  });
}

// One open of the helper with a fake Edge. `atSpawn()` runs when Edge would start; `copy` replaces the fake copy.
function openOnce({ server, source, tempRoot }, { atSpawn, copy } = {}) {
  const launcher = fakeLauncher((_args, _child, profile) => {
    atSpawn?.();
    writePort(profile, server.port);
  });
  if (copy !== undefined) launcher.copy = copy;
  return openServiceProfile({ mode: 'account-manual', source, edgePath: process.execPath, tempRoot, launcher });
}

// A process that lives until `stop()`, at most one minute, so a holder that hangs does not hang the test. It writes to stdout when it is
// ready.
async function startHolder(command, args, options = {}) {
  const child = spawn(command, args, { stdio: ['pipe', 'pipe', 'inherit'], windowsHide: true, timeout: 60_000, ...options });
  const exited = new Promise((done) => child.once('exit', done));
  await new Promise((done, fail) => {
    child.stdout.once('data', done);
    child.once('error', fail);
    child.once('exit', (code) => fail(new Error(`the holder exited with ${code} before it was ready`)));
  });
  return {
    pid: child.pid,
    stop: async () => {
      child.stdin.end();
      await exited;
    },
  };
}

const NODE_HOLDER = "console.log('ready'); process.stdin.resume();";

test('openServiceProfile, BUG-01: the copy of a killed run is gone before Edge starts, and the new copy carries the pid of its owner', async () => {
  await withStandIns(async (stand) => {
    const stale = deadCopy(stand.tempRoot);
    let atSpawn = null;
    const result = await openOnce(stand, { atSpawn: () => (atSpawn = existsSync(stale)) });
    assert.equal(atSpawn, false, 'the old copy at the call of spawn');
    assert.deepEqual(result.staleCopies, { removed: 1, left: 0 });
    assert.match(basename(result.profileDir), new RegExp(`^ms-service-profile-${process.pid}-[A-Za-z0-9]{6}$`));
    assert.equal(await result.close(), true);
    assert.deepEqual(readdirNames(stand.tempRoot), []);
  });
});

test('openServiceProfile, BUG-01: a copy with the old name (no pid) goes when its last change is more than one hour old', async () => {
  await withStandIns(async (stand) => {
    const stale = makeCopy(stand.tempRoot, 'ms-service-profile-Ab3dE9', { old: true });
    let atSpawn = null;
    const result = await openOnce(stand, { atSpawn: () => (atSpawn = existsSync(stale)) });
    assert.equal(atSpawn, false, 'the old copy at the call of spawn');
    assert.deepEqual(result.staleCopies, { removed: 1, left: 0 });
    await result.close();
  });
});

test('openServiceProfile, BUG-02: a copy with the old name that changed less than one hour ago stays', async () => {
  await withStandIns(async (stand) => {
    const fresh = makeCopy(stand.tempRoot, 'ms-service-profile-Fr3sh0');
    const stale = deadCopy(stand.tempRoot);
    const result = await openOnce(stand);
    assert.equal(existsSync(stale), false, 'the dead copy goes');
    assert.equal(readFileSync(cookies(fresh), 'utf8'), 'session');
    assert.deepEqual(result.staleCopies, { removed: 1, left: 0 });
    await result.close();
  });
});

test('openServiceProfile, BUG-02: the copy of another run that still lives stays, also without a lockfile and also when it is old', async () => {
  await withStandIns(async (stand) => {
    const other = await startHolder(process.execPath, ['-e', NODE_HOLDER]);
    try {
      const used = makeCopy(stand.tempRoot, `ms-service-profile-${other.pid}-liv001`, { old: true });
      const stale = deadCopy(stand.tempRoot);
      const result = await openOnce(stand);
      assert.equal(existsSync(stale), false, 'the dead copy goes');
      assert.equal(readFileSync(cookies(used), 'utf8'), 'session');
      assert.deepEqual(result.staleCopies, { removed: 1, left: 0 });
      await result.close();
    } finally {
      await other.stop();
    }
  });
});

test('openServiceProfile, BUG-02: a copy that another open is still making stays, and both opens succeed', async () => {
  await withStandIns(async (stand) => {
    const stale = deadCopy(stand.tempRoot);
    let first = null;
    let second = null;
    let firstAfterSecond = null;
    const result = await openOnce(stand, {
      copy: (_source, destination) => {
        first = destination;
        // The second open cleans the folder before its first await, so while the first copy is being made.
        second = openOnce(stand);
        firstAfterSecond = existsSync(destination);
      },
    });
    const other = await second;
    assert.equal(existsSync(stale), false, 'the dead copy goes');
    assert.equal(firstAfterSecond, true);
    assert.equal(existsSync(first), true);
    assert.equal(result.profileDir, first);
    assert.deepEqual([result.staleCopies, other.staleCopies], [{ removed: 1, left: 0 }, { removed: 0, left: 0 }]);
    assert.equal(await result.close(), true);
    assert.equal(await other.close(), true);
  });
});

test('openServiceProfile, BUG-02: a copy whose lockfile Edge holds stays, also with a dead owner; a lockfile that nobody holds keeps nothing', { skip: onlyWindows }, async () => {
  await withStandIns(async (stand) => {
    const held = deadCopy(stand.tempRoot, 'held01');
    const leftOver = deadCopy(stand.tempRoot, 'left01');
    writeFileSync(join(leftOver, 'lockfile'), '');
    // As Edge holds it: open for writing, and no other process may open it for writing.
    const script = `$f = [IO.File]::Open('${join(held, 'lockfile').replaceAll("'", "''")}', 'OpenOrCreate', 'ReadWrite', 'Read'); Write-Output ready; [void][Console]::In.ReadLine(); $f.Dispose()`;
    const edge = await startHolder('powershell.exe', ['-NoProfile', '-NonInteractive', '-EncodedCommand', Buffer.from(script, 'utf16le').toString('base64')]);
    try {
      const result = await openOnce(stand);
      assert.equal(existsSync(leftOver), false, 'the dead copy with a lockfile of nobody goes');
      assert.equal(readFileSync(cookies(held), 'utf8'), 'session');
      assert.deepEqual(result.staleCopies, { removed: 1, left: 0 });
      await result.close();
    } finally {
      await edge.stop();
    }
  });
});

test('openServiceProfile, BUG-03: only a folder with the name of a copy goes; other folders and a file with such a name stay', async () => {
  await withStandIns(async (stand) => {
    const foreign = ['ms-service-profile-old', 'ms-service-profile-1-abcdef-x', 'inne-ms-service-profile-abcdef', 'osk-overlay-probe-abcdef'];
    for (const name of foreign) makeCopy(stand.tempRoot, name, { old: true });
    const files = [`ms-service-profile-${deadPid()}-fil001`, 'ms-service-profile-Fil002'];
    const before = new Date(Date.now() - 2 * 60 * 60 * 1000);
    for (const name of files) {
      writeFileSync(join(stand.tempRoot, name), 'a file');
      utimesSync(join(stand.tempRoot, name), before, before);
    }
    const stale = deadCopy(stand.tempRoot);
    const result = await openOnce(stand);
    assert.equal(existsSync(stale), false, 'the dead copy goes');
    assert.deepEqual(result.staleCopies, { removed: 1, left: 0 });
    await result.close();
    assert.deepEqual(readdirNames(stand.tempRoot).sort(), [...foreign, ...files].sort());
    for (const name of foreign) assert.equal(readFileSync(cookies(join(stand.tempRoot, name)), 'utf8'), 'session', name);
  });
});

test('openServiceProfile, BUG-03: a link with the name of a copy stays with its target, and a link inside an old copy goes without its target', { skip: onlyWindows }, async () => {
  await withStandIns(async (stand) => {
    const targets = ['linked-a', 'linked-b'].map((name) => makeCopy(dirname(stand.tempRoot), name));
    const link = join(stand.tempRoot, `ms-service-profile-${deadPid()}-lnk001`);
    symlinkSync(targets[0], link, 'junction');
    const stale = deadCopy(stand.tempRoot);
    symlinkSync(targets[1], join(stale, 'Default', 'out'), 'junction');
    const result = await openOnce(stand);
    assert.equal(existsSync(stale), false, 'the dead copy goes');
    assert.equal(lstatSync(link).isSymbolicLink(), true);
    for (const target of targets) assert.equal(readFileSync(cookies(target), 'utf8'), 'session', target);
    assert.deepEqual(result.staleCopies, { removed: 1, left: 0 });
    await result.close();
  });
});

test('openServiceProfile, BUG-04: a copy that the system does not let go stays, the open goes on, and only the number is said', { skip: onlyWindows }, async (t) => {
  await withStandIns(async (stand) => {
    const stuck = deadCopy(stand.tempRoot, 'stuck1');
    const stale = deadCopy(stand.tempRoot);
    // Windows does not remove the working folder of a living process.
    const holder = await startHolder(process.execPath, ['-e', NODE_HOLDER], { cwd: join(stuck, 'Default') });
    const said = t.mock.method(console, 'error', () => {});
    try {
      const result = await openOnce(stand);
      assert.equal(existsSync(stale), false, 'the other dead copy goes');
      assert.equal(existsSync(stuck), true);
      assert.deepEqual(result.staleCopies, { removed: 1, left: 1 });
      assert.deepEqual(said.mock.calls.map((call) => call.arguments), [['cdp: 1 old copy of the service profile could not be removed from the temp folder']]);
      await result.close();
    } finally {
      await holder.stop();
    }
  });
});

test('openServiceProfile, BUG-04: a temp folder that cannot be listed ends the clean-up with a line, and the error is the one of the copy folder', async (t) => {
  await withFolders(async ({ source, tempRoot }) => {
    const said = t.mock.method(console, 'error', () => {});
    const launcher = fakeLauncher();
    await assert.rejects(openServiceProfile({ mode: 'account-manual', source, edgePath: process.execPath, tempRoot: join(tempRoot, 'no-such'), launcher }), (error) => error.code === 'ENOENT' && error.syscall === 'mkdtemp');
    assert.deepEqual(said.mock.calls.map((call) => call.arguments), [['cdp: the temp folder could not be listed, so no old copy of the service profile was removed']]);
    assert.deepEqual(launcher.calls.spawn, []);
  });
});

// ── One environment of Edge and one choice of the page target (DW-475, DW-516) ──

// Only the names are compared: a diff of an environment would print every variable of the machine.
const compatNames = (env) => Object.keys(env).filter((name) => name.toUpperCase() === '__COMPAT_LAYER');

test('envWithoutCompatLayer, BUG-06: the variable goes in every case of its name, other names stay, and the input is not changed', () => {
  assert.equal(typeof cdpModule.envWithoutCompatLayer, 'function');
  const input = { __COMPAT_LAYER: 'a', __Compat_Layer: 'b', __COMPAT_LAYER_X: 'c', X__COMPAT_LAYER: 'd', Path: 'e' };
  const before = { ...input };
  assert.deepEqual(cdpModule.envWithoutCompatLayer(input), { __COMPAT_LAYER_X: 'c', X__COMPAT_LAYER: 'd', Path: 'e' });
  assert.deepEqual(input, before);
});

test('openServiceProfile, BUG-06: Edge gets no __COMPAT_LAYER, in whatever case the caller has it', { skip: onlyWindows }, async () => {
  const saved = process.env.__COMPAT_LAYER;
  delete process.env.__COMPAT_LAYER;
  process.env.__Compat_Layer = 'DetectorsAppHealth';
  try {
    await withStandIns(async ({ server, source, tempRoot }) => {
      const launcher = fakeLauncher((_args, _child, profile) => writePort(profile, server.port));
      const result = await openServiceProfile({ mode: 'account-manual', source, edgePath: process.execPath, tempRoot, launcher });
      await result.close();
      assert.deepEqual(compatNames(launcher.calls.spawn[0].options.env), []);
      assert.equal(process.env.__COMPAT_LAYER, 'DetectorsAppHealth');
    });
  } finally {
    delete process.env.__COMPAT_LAYER;
    if (saved !== undefined) process.env.__COMPAT_LAYER = saved;
  }
});

// `osk-overlay-probe/run.mjs` has code at the top level, so it is not imported: its text is read, as `netflix-probe-common.test.mjs` does.
const OWN_PAGE_FILTER = /\btype\b['"\]]?\s*[!=]==?\s*['"]page['"]|\[\s*['"]type['"]\s*\]|startsWith\(\s*['"](devtools|edge):/;
const codeOf = (path) => readFileSync(new URL(path, import.meta.url), 'utf8').replace(/^\s*\/\*[\s\S]*?\*\//gm, '').replace(/^\s*\/\/.*$/gm, '');

test('osk-overlay-probe/run.mjs and web/page/edge/harness.ts, BUG-06: the shared choice of the page target and the shared environment of Edge', () => {
  const probe = codeOf('./osk-overlay-probe/run.mjs');
  const harness = codeOf('../web/page/edge/harness.ts');
  assert.ok(/\bselectPageTarget\(/.test(probe), 'run.mjs calls selectPageTarget');
  assert.ok(!OWN_PAGE_FILTER.test(probe), 'run.mjs has no filter of page targets of its own');
  for (const [name, text] of [['run.mjs', probe], ['harness.ts', harness]]) {
    assert.ok(/\benvWithoutCompatLayer\(/.test(text), `${name} calls envWithoutCompatLayer`);
    assert.ok(!/__COMPAT_LAYER/i.test(text), `${name} has no rule of __COMPAT_LAYER of its own`);
  }
});

// ── The refusal of the OSK probe (DW-516, AD-21) ────────────────────────────

const OSK_PROBE = fileURLToPath(new URL('./osk-overlay-probe/run.mjs', import.meta.url));
// The probe starts PowerShell, its prototype and Edge. This stub ends the process at the first of them, so a probe that does not refuse
// starts nothing.
const NO_PROCESS = `data:text/javascript,${encodeURIComponent("import cp from 'node:child_process'; import { syncBuiltinESMExports } from 'node:module'; cp.spawn = cp.spawnSync = (command) => { process.stderr.write(`SPAWN ${command}\\n`); process.exit(99); }; syncBuiltinESMExports();")}`;

// The probe in a child process, with its data root and its temp folder in `dir`.
function runOskProbe(dir, args, extra = {}) {
  const env = Object.fromEntries(Object.entries(process.env).filter(([name]) => !['MS_FOREGROUND_LOCK_OWNER', 'LOCALAPPDATA', 'TEMP', 'TMP'].includes(name.toUpperCase())));
  return spawnSync(process.execPath, ['--import', NO_PROCESS, OSK_PROBE, ...args], { env: { ...env, LOCALAPPDATA: dir, TEMP: dir, TMP: dir, ...extra }, encoding: 'utf8', timeout: 60_000, windowsHide: true });
}

function withDir(run) {
  const dir = mkdtempSync(join(tmpdir(), 'osk-refusal-test-'));
  try {
    run(dir);
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
}

test('osk-overlay-probe/run.mjs, BUG-05: with no live-run script and no --manual it refuses first, with no process and no folder', () => {
  for (const args of [[], ['--skip-netflix']]) {
    withDir((dir) => {
      const child = runOskProbe(dir, args);
      assert.equal(child.status, 2, child.stderr);
      assert.deepEqual(JSON.parse(child.stdout), { refused: true, reason: 'not-under-runner' });
      assert.ok(!child.stderr.includes('SPAWN'), child.stderr);
      assert.deepEqual(readdirSync(dir), []);
    });
  }
});

test('osk-overlay-probe/run.mjs, BUG-05: under the live-run script or with --manual it passes the refusal and the lock and reaches its first process', () => {
  withDir((dir) => {
    const reachesProcess = (child) => {
      assert.equal(child.status, 99, child.stdout + child.stderr);
      assert.match(child.stderr, /SPAWN powershell\.exe/);
    };
    reachesProcess(runOskProbe(dir, ['--manual']));
    // The live run holds the lock with its own pid and names that pid in the variable.
    mkdirSync(join(dir, 'MediaStation', 'pause-measure'), { recursive: true });
    writeFileSync(join(dir, 'MediaStation', 'pause-measure', 'foreground.lock'), JSON.stringify({ pid: process.pid }));
    reachesProcess(runOskProbe(dir, [], { MS_FOREGROUND_LOCK_OWNER: String(process.pid) }));
    // The lock of another owner still stops the probe.
    const held = runOskProbe(dir, ['--manual']);
    assert.equal(held.status, 2, held.stderr);
    assert.deepEqual(JSON.parse(held.stdout), { refused: true, reason: `foreground.lock is held (${process.pid})` });
  });
});

// ── The copy of the service profile ─────────────────────────────────────────

test('robocopyArguments: the list is the one that netflix-probe-common.mjs and netflix-dump-screens.mjs had before the move', () => {
  assert.deepEqual(robocopyArguments('S', 'D'), [
    'S', 'D', '/E', '/XJ', '/R:1', '/W:1', '/NFL', '/NDL', '/NJH', '/NJS', '/NP', '/XD',
    'Cache', 'Code Cache', 'GPUCache', 'CacheStorage', 'DawnCache', 'DawnGraphiteCache', 'DawnWebGPUCache', 'GraphiteDawnCache', 'ShaderCache', 'GrShaderCache', 'GPUPersistentCache', 'component_crx_cache', 'extensions_crx_cache',
    '/XF', 'lockfile', 'SingletonLock', 'SingletonCookie', 'SingletonSocket',
  ]);
  assert.equal(EXCLUDED_DIRS.length, 13);
  assert.deepEqual([...EXCLUDED_FILES], ['lockfile', 'SingletonLock', 'SingletonCookie', 'SingletonSocket']);
});

test('copyServiceProfile: the settings are copied, the caches and the lock files are not (a real robocopy on temp folders, no browser)', { skip: process.platform !== 'win32' && 'robocopy is a Windows tool' }, () => {
  const root = mkdtempSync(join(tmpdir(), 'service-profile-test-'));
  try {
    const source = join(root, 'source');
    const destination = join(root, 'destination');
    for (const folder of ['Default', join('Default', 'Cache'), 'Cache', join('Default', 'Network')]) mkdirSync(join(source, folder), { recursive: true });
    const files = ['Default/Preferences', 'Default/Network/Cookies', 'Local State', 'Default/Cache/x', 'Cache/y', 'lockfile', 'SingletonLock'];
    for (const file of files) writeFileSync(join(source, ...file.split('/')), file);
    copyServiceProfile(source, destination);
    const has = (file) => existsSync(join(destination, ...file.split('/')));
    for (const file of ['Default/Preferences', 'Default/Network/Cookies', 'Local State']) assert.equal(has(file), true, file);
    for (const file of ['Default/Cache/x', 'Cache/y', 'lockfile', 'SingletonLock']) assert.equal(has(file), false, file);
    assert.equal(readFileSync(join(destination, 'Default', 'Preferences'), 'utf8'), 'Default/Preferences');
    assert.throws(() => copyServiceProfile(join(root, 'no-such-source'), join(root, 'other')), /robocopy exit code (8|1[0-9])/);
  } finally {
    rmSync(root, { recursive: true, force: true });
  }
});

// ── The one click on the profile gate (AD-19, backlog-65) ───────────────────
// The client is a fresh instance of the module for each case with a click: the right to the click is a state of the module. The server is
// a stub socket whose answers a scenario gives: the tree of `DOM.getDocument`, the quads of each tile and the node at the point. The names
// and the ids are written by hand; nothing comes from an account.

let instance = 0;
const freshCdp = () => import(`./cdp.mjs?click=${++instance}`);
const tick = () => new Promise((done) => setImmediate(done));

const PRIVATE_NAME = 'Jan Testowy';
const PRIVATE_ID = 'ZZQ9X8W7';
const GATE_URL = 'https://www.netflix.com/browse';
const TILE_IDS = [10, 11, 12, 13];
const ADD = 14;
const MANAGE = 15;
const CHILD = 16;
const PSEUDO = 17;
const BODY = 3;

const element = (id, name, attributes = {}, children = [], extra = {}) => ({ nodeId: id, backendNodeId: id, nodeType: 1, nodeName: name.toUpperCase(), attributes: Object.entries(attributes).flat(), children, ...extra });
const text = (id, value) => ({ nodeId: id, backendNodeId: id, nodeType: 3, nodeName: '#text', nodeValue: value, attributes: [], children: [] });
const tile = (id, index, more = {}) => element(id, 'button', { 'data-uia': `profile-selector+tile-${PRIVATE_ID}${index}`, 'aria-label': PRIVATE_NAME, ...more }, index === 0 ? [element(CHILD, 'span', {}, [text(18, PRIVATE_NAME)])] : [], index === 0 ? { pseudoElements: [element(PSEUDO, '::after')] } : {});
const gateTiles = () => TILE_IDS.map((id, index) => tile(id, index));
const addButton = () => element(ADD, 'button', { 'data-uia': 'profile-selector+add' });
const manageButton = () => element(MANAGE, 'button', { 'data-uia': 'profile-gate-screen+manage' });
const gateScreen = (tiles = gateTiles(), extra = []) => [element(4, 'div', { 'data-uia': 'profile-gate-screen' }, [element(5, 'div', { 'data-uia': 'profile-selector' }, [...tiles, addButton()]), manageButton()]), ...extra];
const documentOf = (body = gateScreen(), url = GATE_URL) => ({ nodeId: 1, backendNodeId: 1, nodeType: 9, nodeName: '#document', documentURL: url, children: [element(2, 'html', {}, [element(BODY, 'body', {}, body)])] });
// The box of a tile: 40 x 40, the tile `index` at x = 100.4 + 50 * index, so the centre of the first one is (120.4, 120.4).
const boxAt = (x, y, width = 40, height = 40) => [x, y, x + width, y, x + width, y + height, x, y + height];
const defaultQuads = (backendNodeId) => [boxAt(100.4 + 50 * TILE_IDS.indexOf(backendNodeId), 100.4)];

// A client past its gate on a stub. `scenario`: `document(read)`, `quads(backendNodeId, read)`, `hit` (the node at the point), `fail(frame,
// read)` (an error answer), `silent(frame)` (no answer). `read` counts the `DOM.getDocument` calls, from 1.
async function gateClient(scenario = {}, { mode = 'account-read', options = READ, module = null } = {}) {
  const fresh = module ?? (await freshCdp());
  const ws = fakeSocket();
  const times = [];
  let read = 0;
  const answer = (frame) => {
    if (frame.method === 'DOM.getDocument') read++;
    if (scenario.silent?.(frame)) return;
    if (scenario.fail?.(frame, read)) {
      ws.emit({ id: frame.id, error: { message: `${PRIVATE_NAME} ${PRIVATE_ID} no node` } });
      return;
    }
    let result = {};
    if (frame.method === 'DOM.getDocument') result = { root: (scenario.document ?? (() => documentOf()))(read) };
    if (frame.method === 'DOM.getContentQuads') result = { quads: (scenario.quads ?? defaultQuads)(frame.params.backendNodeId, read) };
    if (frame.method === 'DOM.getNodeForLocation') result = { backendNodeId: scenario.hit ?? TILE_IDS[0] };
    scenario.after?.(frame, read, ws);
    ws.emit({ id: frame.id, result });
  };
  ws.send = (data) => {
    const frame = JSON.parse(data);
    ws.sent.push(frame);
    times.push(Date.now());
    setImmediate(() => answer(frame));
  };
  const cdp = new fresh.Cdp(ws, mode, mode === 'account-read' ? options : {});
  if (mode === 'account-read') await cdp.send('Page.enable');
  if (mode === 'fixture') await cdp.send('Fetch.enable', GATE);
  ws.sent.length = 0;
  times.length = 0;
  assert.equal(typeof cdp.clickFirstProfile, 'function', 'the client has the method clickFirstProfile');
  return { ws, cdp, times, fresh };
}

const inputs = (ws) => ws.sent.filter((frame) => frame.method.startsWith('Input.'));
const framesOf = (ws) => ws.sent.map(({ id, ...rest }) => rest);
const refusal = (word, clicks, point) => (error) => {
  assert.equal(error.word, word, error.message);
  assert.equal(error.clicks, clicks, error.message);
  if (point !== undefined) assert.match(error.message, point);
  assert.equal(error.cause, undefined);
  for (const secret of [PRIVATE_NAME, PRIVATE_ID]) assert.ok(!`${error.message} ${JSON.stringify(error)}`.includes(secret), error.message);
  return true;
};
const PRESS = { method: 'Input.dispatchMouseEvent', params: { type: 'mousePressed', x: 120, y: 120, button: 'left', buttons: 1, clickCount: 1 } };
const RELEASE = { method: 'Input.dispatchMouseEvent', params: { type: 'mouseReleased', x: 120, y: 120, button: 'left', buttons: 0, clickCount: 1 } };
const READ_FRAMES = [{ method: 'DOM.getDocument', params: { depth: -1 } }, ...TILE_IDS.map((backendNodeId) => ({ method: 'DOM.getContentQuads', params: { backendNodeId } }))];
const CLICK_FRAMES = [...READ_FRAMES, ...READ_FRAMES, { method: 'DOM.getNodeForLocation', params: { x: 120, y: 120 } }, PRESS, RELEASE];

test('PROFILE_GATE (AD-19): the frozen rule of the click; its markers and error classes are the ones of screenMarkers', () => {
  const gate = cdpModule.PROFILE_GATE;
  assert.ok(gate, 'cdp.mjs exports PROFILE_GATE');
  assert.deepEqual(JSON.parse(JSON.stringify(gate)), {
    origin: 'https://www.netflix.com',
    paths: ['/browse', '/ProfilesGate'],
    gateUia: ['profile-gate-screen', 'profile-selector'],
    tilePrefix: 'profile-selector+tile-',
    memberUia: 'nav-home',
    loginFieldUia: 'field-userLoginId',
    errorClasses: ['error-page', 'nfp-fatal-error-view', 'watch-video--error-view'],
    readGapMs: 500,
    movePx: 1,
    commandTimeoutMs: 15_000,
  });
  for (const value of [gate, gate.paths, gate.gateUia, gate.errorClasses]) assert.ok(Object.isFrozen(value));
  for (const uia of gate.gateUia) assert.equal(screenMarkers(`<div data-uia="${uia}"></div>`).gate, true, uia);
  assert.equal(screenMarkers(`<a data-uia="${gate.memberUia}" href="/browse"></a>`).member, true);
  assert.equal(screenMarkers(`<input data-uia="${gate.loginFieldUia}">`).login, true);
  for (const name of gate.errorClasses) assert.equal(screenMarkers(`<div class="x ${name}"></div>`).error, true, name);
  const profiles = readFileSync(new URL('../web/page/drivers/netflix/fixtures/profiles.html', import.meta.url), 'utf8');
  assert.ok(profiles.includes(`data-uia="${gate.tilePrefix}`), 'the fixture of the gate has tiles with the prefix');
});

test('clickFirstProfile (REQ-14): the whole frames of one click are the table of AD-19, with no sessionId; the two reads are 500 ms apart; the release does not wait for the press', async () => {
  let held = [];
  const { ws, cdp, times } = await gateClient({ silent: (frame) => (frame.method === 'Input.dispatchMouseEvent' ? (held.push(frame), true) : false) });
  let settled = false;
  const click = cdp.clickFirstProfile().then(() => (settled = true));
  await until(() => held.length === 2, 'both mouse frames before any answer', 5000);
  assert.deepEqual(framesOf(ws), CLICK_FRAMES);
  assert.equal(settled, false, 'the method waits for both answers');
  ws.emit({ id: held[1].id, result: {} });
  await tick();
  assert.equal(settled, false);
  ws.emit({ id: held[0].id, result: {} });
  await click;
  // The gap runs from the end of the first read (its last quads) to the second read.
  const second = ws.sent.findIndex((frame, index) => index > 0 && frame.method === 'DOM.getDocument');
  assert.ok(times[second] - times[second - 1] >= 495, `${times[second] - times[second - 1]} ms`);
});

test('clickFirstProfile: it clicks in fixture too, after its Fetch.enable, and on /ProfilesGate with a query', async () => {
  const fixture = await gateClient({}, { mode: 'fixture' });
  await fixture.cdp.clickFirstProfile();
  assert.deepEqual(inputs(fixture.ws).map((frame) => frame.params.type), ['mousePressed', 'mouseReleased']);
  const gatePath = await gateClient({ document: () => documentOf(undefined, 'https://www.netflix.com/ProfilesGate?x=1#y') });
  await gatePath.cdp.clickFirstProfile();
  assert.equal(inputs(gatePath.ws).length, 2);
});

test('clickFirstProfile (REQ-04, REQ-05): every broken point of AD-19 is no-target with no input', async () => {
  const body = (nodes) => () => documentOf(nodes);
  const gateWith = (extra) => body(gateScreen(gateTiles(), extra));
  const tilesWith = (first) => body(gateScreen([tile(TILE_IDS[0], 0, first), ...gateTiles().slice(1)]));
  const quadsOf = (node, quads) => (backendNodeId) => (backendNodeId === node ? quads : defaultQuads(backendNodeId));
  const cases = [
    // Point 1: the address.
    ['another path', { document: () => documentOf(undefined, 'https://www.netflix.com/title/1') }, /point 1/],
    ['a language path', { document: () => documentOf(undefined, 'https://www.netflix.com/pl/browse') }, /point 1/],
    ['another origin', { document: () => documentOf(undefined, 'https://netflix.com/browse') }, /point 1/],
    ['about:blank', { document: () => documentOf(undefined, 'about:blank') }, /point 1/],
    ['no documentURL', { document: () => ({ ...documentOf(), documentURL: undefined }) }, /point 1/],
    // Point 2: the page.
    ['no gate marker', { document: body(gateTiles()) }, /point 2/],
    ['a member link', { document: gateWith([element(20, 'a', { 'data-uia': 'nav-home' })]) }, /point 2/],
    ['the login field', { document: gateWith([element(20, 'input', { 'data-uia': 'field-userLoginId' })]) }, /point 2/],
    ...['error-page', 'nfp-fatal-error-view', 'watch-video--error-view'].map((name) => [name, { document: gateWith([element(20, 'div', { class: `a ${name}` })]) }, /point 2/]),
    // Point 3: the first tile.
    ['no tile', { document: body(gateScreen([])) }, /point 3/],
    ['only add and manage', { document: body(gateScreen([element(20, 'div', { 'data-uia': 'profile-selector+tile-x' })])) }, /point 3/],
    ['disabled', { document: tilesWith({ disabled: '' }) }, /point 3/],
    ['aria-disabled', { document: tilesWith({ 'aria-disabled': 'true' }) }, /point 3/],
    ['a tile left of the first one', { quads: quadsOf(TILE_IDS[2], [boxAt(20, 100.4)]) }, /point 3/],
    // Point 4: the box of every tile.
    ['no quad', { quads: quadsOf(TILE_IDS[0], []) }, /point 4/],
    ['two quads', { quads: quadsOf(TILE_IDS[0], [boxAt(100, 100), boxAt(100, 160)]) }, /point 4/],
    ['no width', { quads: quadsOf(TILE_IDS[0], [boxAt(100, 100, 0, 40)]) }, /point 4/],
    ['no height', { quads: quadsOf(TILE_IDS[0], [boxAt(100, 100, 40, 0)]) }, /point 4/],
    ['no box of another tile', { quads: quadsOf(TILE_IDS[3], []) }, /point 4/],
    // A read that fails.
    ['DOM.getDocument fails', { fail: (frame) => frame.method === 'DOM.getDocument' }, /could not be read/],
    ['DOM.getContentQuads fails', { fail: (frame) => frame.method === 'DOM.getContentQuads' }, /could not be read/],
    ['the second read fails', { fail: (frame, read) => frame.method === 'DOM.getDocument' && read === 2 }, /could not be read/],
    ['DOM.getNodeForLocation fails', { fail: (frame) => frame.method === 'DOM.getNodeForLocation' }, /could not be read/],
    ['no gate at the second read', { document: (read) => documentOf(read === 1 ? undefined : []) }, /point 2/],
  ];
  await Promise.all(
    cases.map(async ([name, scenario, point]) => {
      const { ws, cdp } = await gateClient(scenario);
      await assert.rejects(cdp.clickFirstProfile(), refusal('no-target', 0, point), name);
      assert.deepEqual(inputs(ws), [], name);
    }),
  );
});

test('clickFirstProfile (REQ-05, point 4): a tile that moved by 1 px is clicked; by 2 px, or another first tile at the second read, is moved with no input', async () => {
  // `axis` 0 moves the x of every corner, 1 the y.
  const shifted = (by, axis = 0) => (backendNodeId, read) => (read === 1 ? defaultQuads(backendNodeId) : [defaultQuads(backendNodeId)[0].map((value, index) => (index % 2 === axis ? value + by : value))]);
  for (const [by, axis] of [[-2, 0], [2, 1], [-2, 1]]) {
    const { ws, cdp } = await gateClient({ quads: shifted(by, axis) });
    await assert.rejects(cdp.clickFirstProfile(), refusal('moved', 0, /point 4/), `${by} on the axis ${axis}`);
    assert.deepEqual(inputs(ws), [], `${by} on the axis ${axis}`);
  }
  const near = await gateClient({ quads: shifted(1) });
  await near.cdp.clickFirstProfile();
  assert.equal(inputs(near.ws).length, 2);
  // The point is the centre of the second read.
  assert.equal(inputs(near.ws)[0].params.x, 121);
  const far = await gateClient({ quads: shifted(2) });
  await assert.rejects(far.cdp.clickFirstProfile(), refusal('moved', 0, /point 4/));
  assert.deepEqual(inputs(far.ws), []);
  // Another first tile at the same place and under the point: only its identity tells the two reads apart.
  const another = await gateClient({ document: (read) => documentOf(read === 1 ? undefined : gateScreen([tile(30, 0), ...gateTiles()])), quads: (backendNodeId) => defaultQuads(backendNodeId === 30 ? TILE_IDS[0] : backendNodeId), hit: 30 });
  await assert.rejects(another.cdp.clickFirstProfile(), refusal('moved', 0, /point 4/));
  assert.deepEqual(inputs(another.ws), []);
});

test('clickFirstProfile (REQ-04, point 5): add, manage, another tile or the body at the point is moved with no input; a node in the tile is clicked', async () => {
  await Promise.all(
    [ADD, MANAGE, TILE_IDS[1], BODY, undefined].map(async (hit) => {
      const { ws, cdp } = await gateClient({ hit: hit ?? 999 });
      await assert.rejects(cdp.clickFirstProfile(), refusal('moved', 0, /point 5/), String(hit));
      assert.deepEqual(inputs(ws), [], String(hit));
    }),
  );
  await Promise.all(
    [CHILD, 18, PSEUDO].map(async (hit) => {
      const { ws, cdp } = await gateClient({ hit });
      await cdp.clickFirstProfile();
      assert.equal(inputs(ws).length, 2, String(hit));
    }),
  );
});

test('clickFirstProfile (REQ-06): an error answer to a mouse command is click-failed with one click and no second try', async () => {
  await Promise.all(
    ['mousePressed', 'mouseReleased'].map(async (type) => {
      const { ws, cdp } = await gateClient({ fail: (frame) => frame.params?.type === type });
      await assert.rejects(cdp.clickFirstProfile(), refusal('click-failed', 1, /mouse/));
      assert.deepEqual(inputs(ws).map((frame) => frame.params.type), ['mousePressed', 'mouseReleased'], type);
    }),
  );
});

test('clickFirstProfile (REQ-04): a read command with no answer in 15 000 ms is no-target with no input', async (context) => {
  for (const method of ['DOM.getDocument', 'DOM.getContentQuads', 'DOM.getNodeForLocation']) {
    const { ws, cdp } = await gateClient({ silent: (frame) => frame.method === method });
    context.mock.timers.enable({ apis: ['setTimeout'] });
    let outcome = null;
    const click = cdp.clickFirstProfile().then(
      () => (outcome = 'clicked'),
      (error) => (outcome = error),
    );
    const asked = () => ws.sent.some((frame) => frame.method === method);
    for (let step = 0; step < 100 && !asked(); step++) {
      await tick();
      context.mock.timers.tick(100);
    }
    assert.ok(asked(), method);
    context.mock.timers.tick(14_000);
    await tick();
    assert.equal(outcome, null, `${method}: before the limit`);
    context.mock.timers.tick(1000);
    await tick();
    assert.notEqual(outcome, null, `${method}: refused at the limit`);
    await click;
    assert.ok(refusal('no-target', 0)(outcome), method);
    assert.deepEqual(inputs(ws), [], method);
    context.mock.timers.reset();
  }
});

test('clickFirstProfile (REQ-06): a mouse command with no answer in 15 000 ms is click-failed', async (context) => {
  for (const type of ['mousePressed', 'mouseReleased']) {
    const { ws, cdp } = await gateClient({ silent: (frame) => frame.params?.type === type });
    context.mock.timers.enable({ apis: ['setTimeout'] });
    let outcome = null;
    const click = cdp.clickFirstProfile().then(
      () => (outcome = 'clicked'),
      (error) => (outcome = error),
    );
    for (let step = 0; step < 100 && inputs(ws).length < 2; step++) {
      await tick();
      context.mock.timers.tick(100);
    }
    await tick();
    assert.equal(inputs(ws).length, 2, type);
    context.mock.timers.tick(14_000);
    await tick();
    assert.equal(outcome, null, 'before the limit');
    context.mock.timers.tick(1000);
    await tick();
    assert.notEqual(outcome, null, `${type}: refused at the limit`);
    await click;
    assert.ok(refusal('click-failed', 1)(outcome), type);
    assert.equal(inputs(ws).length, 2);
    context.mock.timers.reset();
  }
});

test('clickFirstProfile (REQ-16): a second call is refused with no frame: the same client, a new client, a new openServiceProfile, after a refusal and after an error', async () => {
  const scenarios = [['after a click', {}], ['after a refusal', { document: () => documentOf([]) }], ['after an error', { fail: (frame) => frame.method === 'DOM.getDocument' }]];
  for (const [name, scenario] of scenarios) {
    const first = await gateClient(scenario);
    await first.cdp.clickFirstProfile().catch(() => {});
    const before = first.ws.sent.length;
    await assert.rejects(first.cdp.clickFirstProfile(), refusal('no-target', 0, /used up/), name);
    assert.equal(first.ws.sent.length, before, name);
    const next = await gateClient({}, { module: first.fresh });
    await assert.rejects(next.cdp.clickFirstProfile(), refusal('no-target', 0, /used up/), name);
    assert.deepEqual(next.ws.sent, [], name);
  }
  const used = await gateClient();
  await used.cdp.clickFirstProfile();
  await withServer(async (server) => {
    await withFolders(async ({ source, tempRoot }) => {
      const launcher = fakeLauncher((_args, _child, profile) => writePort(profile, server.port));
      const session = await used.fresh.openServiceProfile({ mode: 'account-read', options: READ, source, tempRoot, edgePath: process.execPath, launcher });
      await session.cdp.send('Page.enable');
      await assert.rejects(session.cdp.clickFirstProfile(), refusal('no-target', 0, /used up/));
      await server.flush(session.cdp);
      assert.deepEqual(server.methods(), ['Page.enable']);
      await session.close();
    });
  });
});

test('clickFirstProfile (REQ-14): account-manual, a closed gate, a violation and a closed socket refuse it with no frame', async () => {
  const manual = await gateClient({}, { mode: 'account-manual' });
  await assert.rejects(manual.cdp.clickFirstProfile(), refusal('no-target', 0, /account-manual/));
  assert.deepEqual(manual.ws.sent, []);
  // The refusal used the right too.
  const next = await gateClient({}, { module: manual.fresh });
  await assert.rejects(next.cdp.clickFirstProfile(), refusal('no-target', 0, /used up/));
  for (const mode of ['account-read', 'fixture']) {
    const fresh = await freshCdp();
    const ws = fakeSocket();
    const cdp = new fresh.Cdp(ws, mode, optionsOf(mode));
    assert.equal(typeof cdp.clickFirstProfile, 'function');
    await assert.rejects(cdp.clickFirstProfile(), refusal('no-target', 0, /before the gate/), mode);
    assert.deepEqual(ws.sent, [], mode);
  }
  const violated = await gateClient();
  violated.ws.emit(frameNavigated({ id: 'MAIN', url: 'https://evil.test/' }));
  violated.ws.sent.length = 0;
  await assert.rejects(violated.cdp.clickFirstProfile(), refusal('no-target', 0, /violation/));
  assert.deepEqual(violated.ws.sent, []);
  const closed = await gateClient();
  closed.ws.shut();
  await assert.rejects(closed.cdp.clickFirstProfile(), refusal('no-target', 0, /closed socket/));
});

test('clickFirstProfile: a page that leaves the list during the method sends no input', async () => {
  for (const at of ['DOM.getContentQuads', 'DOM.getNodeForLocation']) {
    const { ws, cdp } = await gateClient({
      after: (frame, _read, socket) => {
        if (frame.method === at) socket.emit(frameNavigated({ id: 'MAIN', url: `https://www.netflix.com/account/${PRIVATE_ID}` }));
      },
    });
    await assert.rejects(cdp.clickFirstProfile(), refusal('no-target', 0));
    assert.ok(cdp.violation !== null, at);
    assert.deepEqual(inputs(ws), [], at);
  }
});

test('clickFirstProfile (REQ-14): send refuses every Input.* before the method and after it, in account-read and in fixture', async () => {
  for (const mode of ['account-read', 'fixture']) {
    const { ws, cdp } = await gateClient({}, { mode });
    const refused = () => {
      for (const options of [undefined, { sessionId: 'S1' }]) assert.throws(() => cdp.send('Input.dispatchMouseEvent', PRESS.params, options), /AD-19/, mode);
    };
    refused();
    assert.deepEqual(ws.sent, []);
    await cdp.clickFirstProfile();
    const before = ws.sent.length;
    refused();
    assert.equal(ws.sent.length, before);
  }
  assert.equal(ACCOUNT_READ_COMMANDS.length, 8);
});

test('clickFirstProfile (AD-19): the only call in tools/ outside the tests is in drift-probe-capture.mjs, and no tool imports cdp.mjs with a query', () => {
  const tools = new URL('./', import.meta.url);
  const files = readdirSync(tools, { recursive: true })
    .map((name) => String(name).split('\\').join('/'))
    .filter((name) => /\.([cm]?[jt]s|ps1|psm1)$/.test(name) && !name.endsWith('.test.mjs') && name !== 'cdp.d.mts' && !name.includes('node_modules'));
  assert.ok(files.includes('cdp.mjs') && files.includes('drift-probe-capture.mjs'));
  const calls = [];
  for (const name of files) {
    const code = codeOf(`./${name}`);
    // The bare name: a call through brackets, an alias or `.call` counts too.
    const found = code.replace('async clickFirstProfile() {', '').match(/clickFirstProfile/g) ?? [];
    for (let index = 0; index < found.length; index++) calls.push(name);
    assert.ok(!/cdp\.mjs\?/.test(code), `${name} imports a second instance of cdp.mjs`);
  }
  assert.deepEqual(calls, ['drift-probe-capture.mjs']);
});
