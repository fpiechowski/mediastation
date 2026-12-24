// Ticket 1.3, matrix rows 14 to 16: the helper of the tiles probe on a fake CDP server. No Edge, no account, only 127.0.0.1.
import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, readFileSync } from 'node:fs';
import { createServer } from 'node:http';
import { dirname, join } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { ACTIONS, main, pageMarker, pageUrl, parseArguments, safeText } from './probe-tiles.mjs';

const helper = join(dirname(fileURLToPath(import.meta.url)), 'probe-tiles.mjs');
const WS_GUID = '258EAFA5-E914-47DA-95CA-C5AB0DC85B11';
const USER_PATH = 'C:\\Users\\zenon.testowy\\AppData';
const SECRET_URL = 'file:///C:/Users/zenon.testowy/private.html';

// The frames of the client: masked text with a 7-bit or a 16-bit length.
function readFrames(state, chunk, on) {
  state.buffer = Buffer.concat([state.buffer, chunk]);
  for (;;) {
    const b = state.buffer;
    if (b.length < 2) return;
    const opcode = b[0] & 0x0f;
    let length = b[1] & 0x7f;
    let offset = 2;
    if (length === 126) {
      if (b.length < 4) return;
      length = b.readUInt16BE(2);
      offset = 4;
    }
    const mask = b.subarray(offset, offset + 4);
    offset += 4;
    if (b.length < offset + length) return;
    const payload = Buffer.from(b.subarray(offset, offset + length));
    for (let i = 0; i < payload.length; i++) payload[i] ^= mask[i % 4];
    state.buffer = b.subarray(offset + length);
    on(opcode, payload);
  }
}

function textFrame(text) {
  const payload = Buffer.from(text, 'utf8');
  const head = payload.length < 126 ? Buffer.from([0x81, payload.length]) : Buffer.from([0x81, 126, payload.length >> 8, payload.length & 0xff]);
  return Buffer.concat([head, payload]);
}

// A browser with the pages of `pages` (id, url). `received` holds every command with the id of its page. `errors` maps a method to the
// text of its error; `drop` closes the socket in place of an answer.
async function withBrowser(pages, run) {
  const received = [];
  const errors = new Map();
  const drop = new Set();
  const results = new Map([
    ['Browser.getWindowForTarget', { windowId: 7, bounds: { left: 0, top: 0, width: 800, height: 600, windowState: 'normal' } }],
    ['Page.getNavigationHistory', { currentIndex: 1, entries: [{ id: 10, url: 'about:blank', title: USER_PATH }, { id: 11, url: pageUrl('start'), title: 'secret title' }] }],
    ['Runtime.evaluate', { result: { value: true } }],
  ]);
  let connections = 0;
  let port = 0;
  const sockets = new Set();
  const server = createServer((req, res) => {
    const list = pages.map(({ id, url, type = 'page' }) => ({ id, type, url, title: `${USER_PATH}\\title`, webSocketDebuggerUrl: `ws://127.0.0.1:${port}/${id}` }));
    res.writeHead(req.url === '/json/list' ? 200 : 404, { 'content-type': 'application/json' });
    res.end(JSON.stringify(list));
  });
  server.on('connection', (socket) => {
    connections++;
    sockets.add(socket);
    socket.on('close', () => sockets.delete(socket));
  });
  server.on('upgrade', (req, socket) => {
    const accept = createHash('sha1').update(req.headers['sec-websocket-key'] + WS_GUID).digest('base64');
    socket.write(`HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: ${accept}\r\n\r\n`);
    const state = { buffer: Buffer.alloc(0) };
    socket.on('data', (chunk) =>
      readFrames(state, chunk, (opcode, payload) => {
        if (opcode === 8) return void socket.end(Buffer.from([0x88, 0x00]));
        if (opcode !== 1) return;
        const command = JSON.parse(payload.toString('utf8'));
        received.push({ page: req.url.slice(1), method: command.method, params: command.params });
        if (drop.has(command.method)) return void socket.destroy();
        const answer = errors.has(command.method) ? { id: command.id, error: { message: errors.get(command.method) } } : { id: command.id, result: results.get(command.method) ?? {} };
        socket.write(textFrame(JSON.stringify(answer)));
      }),
    );
    socket.on('error', () => {});
  });
  await new Promise((done) => server.listen(0, '127.0.0.1', done));
  port = server.address().port;
  try {
    await run({ port, received, errors, drop, results, connections: () => connections });
  } finally {
    for (const socket of sockets) socket.destroy();
    server.closeAllConnections();
    await new Promise((done) => server.close(done));
  }
}

// The real command line of the helper, with an environment without the variable of the live run unless `owner` is given.
function runHelper(args, { owner } = {}) {
  const env = { ...process.env };
  delete env.MS_FOREGROUND_LOCK_OWNER;
  if (owner !== undefined) env.MS_FOREGROUND_LOCK_OWNER = owner;
  return new Promise((done, fail) => {
    const child = spawn(process.execPath, [helper, ...args], { env, windowsHide: true });
    let stdout = '';
    child.stdout.on('data', (data) => (stdout += data));
    child.on('error', fail);
    child.on('close', (code) => done({ code, stdout }));
  });
}

const PAGES = [
  { id: 'T-start', url: pageUrl('start') },
  { id: 'T-second', url: pageUrl('second') },
  { id: 'T-tab', url: pageUrl('new-tab') },
  { id: 'T-window', url: pageUrl('new-window') },
  { id: 'T-blank', url: 'about:blank' },
  { id: 'T-edge', url: 'edge://sync-confirmation-dialog/' },
  { id: 'T-other', url: SECRET_URL },
  { id: 'T-worker', url: 'https://secret.example/worker.js', type: 'service_worker' },
];

const lineOf = (stdout) => {
  const lines = stdout.split('\n').filter((line) => line !== '');
  assert.equal(lines.length, 1, stdout);
  return lines[0];
};

test('E01-REQ-16 row 14: every line holds markers only, no title, address or path', async () => {
  await withBrowser(PAGES, async (browser) => {
    browser.errors.set('Browser.setWindowBounds', `cannot write ${USER_PATH} for ${SECRET_URL}`);
    const calls = [['targets'], ['back'], ['bounds', '--page', 'new-window'], ['open-tab']];
    for (const call of calls) {
      const run = await runHelper(['--manual', '--port', String(browser.port), ...call]);
      assert.equal(run.code, 0, run.stdout);
      const line = lineOf(run.stdout);
      assert.doesNotMatch(line, /zenon|Users|file:|https?:|edge:|secret|title|probe-tiles\.html/i);
    }
    const targets = JSON.parse(lineOf((await runHelper(['--manual', '--port', String(browser.port), 'targets'])).stdout)).targets;
    assert.deepEqual(targets.map((target) => target.page), ['start', 'second', 'new-tab', 'new-window', 'blank', 'edge', 'other', 'other']);
    assert.deepEqual(targets[0], { targetId: 'T-start', type: 'page', page: 'start', windowId: 7, bounds: { windowState: 'normal', left: 0, top: 0, width: 800, height: 600 }, history: { count: 2, index: 1, entries: ['blank', 'start'] } });
    assert.equal(targets[7].windowId, undefined);
    const bounds = JSON.parse(lineOf((await runHelper(['--manual', '--port', String(browser.port), 'bounds', '--page', 'new-window'])).stdout));
    assert.equal(bounds.ok, false);
    assert.match(bounds.error, /^<other:len=\d+>$/);
  });
});

test('E01-REQ-16 row 15: without --manual and the variable of the live run the helper refuses and does not connect', async () => {
  await withBrowser(PAGES, async (browser) => {
    const refused = await runHelper(['--port', String(browser.port), 'targets']);
    assert.equal(refused.code, 2);
    assert.equal(JSON.parse(lineOf(refused.stdout)).error, 'not-under-runner');
    assert.equal(browser.connections(), 0);
    const under = await runHelper(['--port', String(browser.port), 'targets'], { owner: String(process.pid) });
    assert.equal(under.code, 0, under.stdout);
    assert.ok(browser.connections() > 0);
  });
});

test('E01-REQ-16 row 16: each action sends only the commands of the helper, never Input.* or Runtime.enable', async () => {
  const methods = {
    targets: ['Browser.getWindowForTarget', 'Page.getNavigationHistory'],
    'open-start': ['Page.navigate'],
    'go-second': ['Runtime.evaluate'],
    back: ['Page.getNavigationHistory', 'Page.navigateToHistoryEntry'],
    'open-tab': ['Runtime.evaluate'],
    'open-window': ['Runtime.evaluate'],
    bounds: ['Browser.getWindowForTarget', 'Browser.setWindowBounds'],
    close: ['Page.close'],
  };
  const pageOf = { 'open-start': 'T-blank', 'go-second': 'T-start', back: 'T-second', 'open-tab': 'T-start', 'open-window': 'T-start', bounds: 'T-window', close: 'T-tab' };
  assert.deepEqual(Object.keys(methods), [...ACTIONS]);
  await withBrowser(PAGES, async (browser) => {
    for (const action of ACTIONS) {
      browser.received.length = 0;
      const page = action === 'bounds' ? ['--page', 'new-window'] : action === 'close' ? ['--page', 'new-tab'] : [];
      const { code, output } = await main(['--manual', '--port', String(browser.port), action, ...page]);
      assert.equal(code, 0, action);
      assert.equal(output.ok, true, action);
      assert.deepEqual([...new Set(browser.received.map((command) => command.method))], methods[action], action);
      assert.ok(browser.received.every((command) => !command.method.startsWith('Input.') && command.method !== 'Runtime.enable'));
      if (action !== 'targets') assert.ok(browser.received.every((command) => command.page === pageOf[action]), action);
    }
  });
});

test('E01-REQ-16 row 16: the parameters of the actions', async () => {
  await withBrowser(PAGES, async (browser) => {
    const act = async (...args) => {
      browser.received.length = 0;
      return (await main(['--manual', '--port', String(browser.port), ...args])).output;
    };
    await act('open-start');
    assert.equal(browser.received[0].params.url, pageUrl('start'));
    await act('go-second');
    assert.equal(browser.received[0].params.userGesture, true);
    assert.ok(browser.received[0].params.expression.includes('p=second'));
    const back = await act('back');
    assert.deepEqual([back.atFirstPage, back.before.index], [false, 1]);
    assert.equal(browser.received[1].params.entryId, 10);
    const tab = await act('open-tab');
    assert.equal(tab.returnedWindow, true);
    assert.ok(!browser.received[0].params.expression.includes('popup'));
    await act('open-window');
    assert.ok(browser.received[0].params.expression.includes('popup,width=800,height=600'));
    await act('bounds', '--page', 'new-window');
    assert.deepEqual(browser.received[1].params, { windowId: 7, bounds: { windowState: 'fullscreen' } });
    browser.results.set('Page.getNavigationHistory', { currentIndex: 0, entries: [{ id: 10, url: 'about:blank' }] });
    const first = await act('back');
    assert.equal(first.atFirstPage, true);
    assert.deepEqual(browser.received.map((command) => command.method), ['Page.getNavigationHistory']);
  });
});

test('E01-REQ-16 row 16: a command that fails gives ok false and code 0; a port that does not answer gives code 1', async () => {
  let port = 0;
  await withBrowser(PAGES, async (browser) => {
    port = browser.port;
    const run = (...args) => main(['--manual', '--port', String(browser.port), ...args]);
    browser.errors.set('Page.navigateToHistoryEntry', 'No entry with passed id');
    assert.deepEqual(await run('back'), { code: 0, output: { action: 'back', ok: false, error: 'No entry with passed id' } });
    browser.drop.add('Page.close');
    assert.deepEqual(await run('close', '--page', 'new-window'), { code: 0, output: { action: 'close', ok: true } });
    browser.results.set('Runtime.evaluate', { result: {}, exceptionDetails: { text: 'Uncaught' } });
    assert.deepEqual((await run('open-tab')).output, { action: 'open-tab', ok: false, error: 'Uncaught' });
  });
  const dead = await main(['--manual', '--port', String(port), 'targets']);
  assert.deepEqual(dead, { code: 1, output: { action: 'targets', ok: false, error: 'no connection' } });
});

test('E01-REQ-16 row 16: a command that Edge never answers says noAnswer, so the probe does not take it for a fact', async () => {
  await withBrowser(PAGES, async (browser) => {
    browser.drop.add('Browser.setWindowBounds');
    const { code, output } = await main(['--manual', '--port', String(browser.port), 'bounds', '--page', 'new-window']);
    assert.deepEqual([code, output], [0, { action: 'bounds', ok: false, noAnswer: true, error: 'cdp closed' }]);
  });
});

test('E01-REQ-16 row 16: a page that refuses one read keeps the other one and the error', async () => {
  await withBrowser(PAGES, async (browser) => {
    const first = async () => (await main(['--manual', '--port', String(browser.port), 'targets'])).output.targets[0];
    browser.errors.set('Browser.getWindowForTarget', 'Browser window not found');
    const noWindow = await first();
    assert.deepEqual([noWindow.windowError, noWindow.windowId, noWindow.history.count], ['Browser window not found', undefined, 2]);
    browser.errors.clear();
    browser.errors.set('Page.getNavigationHistory', 'Not attached');
    const noHistory = await first();
    assert.deepEqual([noHistory.historyError, noHistory.history, noHistory.windowId], ['Not attached', undefined, 7]);
  });
});

test('E01-REQ-16 row 16: a missing page is a fact, not a failure', async () => {
  await withBrowser([{ id: 'T-blank', url: 'about:blank' }], async (browser) => {
    const { code, output } = await main(['--manual', '--port', String(browser.port), 'go-second']);
    assert.deepEqual([code, output.ok, output.noPage, output.error], [0, false, true, 'no page for this action']);
    assert.equal(browser.received.length, 0);
  });
});

test('E01-REQ-16 row 16: back does not work on the start page, which would leave the test page', async () => {
  await withBrowser([{ id: 'T-start', url: pageUrl('start') }], async (browser) => {
    const { output } = await main(['--manual', '--port', String(browser.port), 'back']);
    assert.equal(output.noPage, true);
    assert.equal(browser.received.length, 0);
  });
});

test('E01-REQ-16: the test page is where the helper navigates', () => {
  const url = new URL(pageUrl('start'));
  url.search = '';
  assert.ok(existsSync(fileURLToPath(url)), url.href);
});

// The self-test of probe-tiles.ps1 reads answers from the fixture. They must have the fields of the answers of the real helper.
test('E01-REQ-16: the fixture of the PowerShell self-test has the fields of the helper', async () => {
  const fixture = JSON.parse(readFileSync(join(dirname(helper), 'fixtures', 'probe-tiles.fixture.json'), 'utf8'));
  const keys = (value) => Object.keys(value).sort();
  await withBrowser(PAGES, async (browser) => {
    const act = async (...args) => (await main(['--manual', '--port', String(browser.port), ...args])).output;
    const [target] = (await act('targets')).targets;
    const recorded = fixture.states.start.targets[0];
    assert.deepEqual(keys(target), keys(recorded));
    assert.deepEqual(keys(target.bounds), keys(recorded.bounds));
    assert.deepEqual(keys(target.history), keys(recorded.history));
    const back = await act('back');
    assert.deepEqual(keys(back), keys(fixture.actions.back.answer));
    assert.deepEqual(keys(back.before), keys(fixture.actions.back.answer.before));
    assert.deepEqual(keys(await act('open-tab')), keys(fixture.actions['open-tab'].answer));
    assert.deepEqual(keys(await act('bounds', '--page', 'new-window')), keys(fixture.actions.bounds.answer));
  });
});

test('markers, error texts and arguments', () => {
  assert.equal(pageMarker(pageUrl('second')), 'second');
  assert.equal(pageMarker('file:///C:/x/probe-tiles.html?p=nope'), 'other');
  assert.equal(pageMarker('https://a.test/probe-tiles.html?p=start'), 'other');
  assert.equal(pageMarker(undefined), 'other');
  assert.equal(safeText("'Browser.setWindowBounds' wasn't found"), "'Browser.setWindowBounds' wasn't found");
  for (const text of ['a/b', 'a\\b', 'see http:x', 'file:x', 'x'.repeat(201)]) assert.equal(safeText(text), `<other:len=${text.length}>`);
  assert.deepEqual(parseArguments(['--manual', '--port', '9222', 'close', '--page', 'new-tab']), { port: 9222, action: 'close', page: 'new-tab' });
  for (const args of [['--port', '0', 'targets'], ['--port', '1', 'bounds'], ['--port', '1', 'Input'], ['targets']]) assert.throws(() => parseArguments(args), /bad arguments/);
});
