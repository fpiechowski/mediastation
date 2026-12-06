// Tests of `cdp.mjs`, the CDP client of the tools (AD-19, DW-186, DW-213), without a browser or an account (L4). Two kinds of case:
// a stub socket for the mechanics of the client (ids, sessions, events, time limit, close), and a fake WebSocket server on 127.0.0.1
// (`node:http` and `node:crypto`, no dependency) for the rule of each mode through the real `Cdp.open`: a refused command throws, and
// the server never sees its frame.
//   node --test tools/cdp.test.mjs
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { createServer } from 'node:http';
import { test } from 'node:test';
import { CDP_MODES, Cdp, selectPageTarget } from './cdp.mjs';

const GATE = { patterns: [{ urlPattern: '*' }] };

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
    shut: () => {
      ws.readyState = 3;
      handlers.close.forEach((fn) => fn({}));
    },
  };
  return ws;
}

test('Cdp.send: the guard of AD-1 stops Runtime.enable in every mode, with and without a session; account-manual also stops Input.*', () => {
  for (const mode of CDP_MODES) {
    const ws = fakeSocket();
    const cdp = new Cdp(ws, mode);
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

test('Cdp: a refused command is refused before the socket state, so it throws even on a closed socket', () => {
  const ws = fakeSocket();
  const cdp = new Cdp(ws, 'account-manual');
  ws.shut();
  assert.throws(() => cdp.send('Runtime.enable'), /AD-1/);
  assert.throws(() => cdp.send('Input.insertText'), /AD-19/);
});

// ── The mode and the options ────────────────────────────────────────────────

test('new Cdp: a missing mode, a mode outside the list (also account-read) and bad options throw before anything else', () => {
  for (const mode of [undefined, null, 'bogus', 'account-read', '', 'Fixture']) {
    const ws = fakeSocket();
    assert.throws(() => new Cdp(ws, mode), /fixture, account-manual/, String(mode));
  }
  assert.deepEqual([...CDP_MODES], ['fixture', 'account-manual']);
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
async function startServer() {
  const received = [];
  const sockets = new Set();
  const fail = new Set();
  const answers = new Map();
  const held = new Map();
  const waiters = [];
  let connections = 0;
  const server = createServer();
  server.on('connection', () => {
    connections++;
  });
  server.on('upgrade', (req, socket) => {
    sockets.add(socket);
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
      }),
    );
    socket.on('error', () => {});
    socket.on('close', () => sockets.delete(socket));
  });
  await new Promise((done) => server.listen(0, '127.0.0.1', done));
  return {
    url: `ws://127.0.0.1:${server.address().port}/`,
    received,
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
    await assert.rejects(Cdp.open(server.url), /fixture, account-manual/);
    for (const mode of ['bogus', 'account-read', '']) await assert.rejects(Cdp.open(server.url, mode), /fixture, account-manual/, mode);
    await assert.rejects(Cdp.open(server.url, 'account-manual', { trustedKeys: ['Space'] }), /trustedKeys/);
    await assert.rejects(Cdp.open(server.url, 'fixture', { trustedKeys: 'Space' }), /array of key names/);
    assert.equal(server.connections, 0);
    const cdp = await Cdp.open(server.url, 'account-manual');
    assert.equal(server.connections, 1);
    cdp.close();
    await cdp.closed;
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

const page = (url, id = url) => ({ id, type: 'page', url });

test('selectPageTarget: about:blank wins over edge://, devtools:// and https:// pages, in any order', () => {
  const blank = page('about:blank');
  const lists = [
    [page('edge://sync-confirmation-dialog/'), blank, page('devtools://devtools/bundled/inspector.html'), { id: 'bg', type: 'background_page', url: 'chrome-extension://x/bg.html' }, { id: 'sw', type: 'service_worker', url: 'about:blank' }],
    [page('https://www.netflix.com/browse'), blank],
    [blank, page('https://www.netflix.com/browse')],
  ];
  for (const list of lists) assert.equal(selectPageTarget(list), blank);
});

test('selectPageTarget: without about:blank the first page outside edge:// and devtools:// wins', () => {
  const wanted = page('https://example.test/a');
  const list = [page('edge://sync-confirmation-dialog/'), page('devtools://devtools/x'), wanted, page('https://example.test/b')];
  assert.equal(selectPageTarget(list), wanted);
});

test('selectPageTarget: no page target, or a list that is no array, is an error that names the count', () => {
  const nonPages = [{ id: 'bg', type: 'background_page', url: 'about:blank' }, { id: 'sw', type: 'service_worker', url: 'https://x.test/' }];
  for (const list of [[], nonPages, [page('edge://sync-confirmation-dialog/'), page('devtools://devtools/x')]]) assert.throws(() => selectPageTarget(list), new RegExp(`among ${list.length} targets`));
  for (const list of [undefined, null, 'about:blank', { type: 'page', url: 'about:blank' }]) assert.throws(() => selectPageTarget(list), /must be an array/);
});
