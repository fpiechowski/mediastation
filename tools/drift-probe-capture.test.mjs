// Tests of `drift-probe-capture.mjs` (AD-23, ticket 7.5) without Edge and without an account (L4): a fake CDP server on 127.0.0.1 (a small copy of the one in
// `cdp.test.mjs`, with answers that depend on the address) behind the real `openServiceProfile` and `Cdp` in the mode `account-read`, and a fake launcher
// that copies nothing and starts nothing. Rows R6-K1..R4-K15 of the matrix of the plan. The folders live in a temp folder: no test writes into the repo.
//   node --test tools/drift-probe-capture.test.mjs
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { EventEmitter } from 'node:events';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { spawnSync } from 'node:child_process';
import { createServer } from 'node:http';
import { createRequire } from 'node:module';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { ACCOUNT_READ_COMMANDS, openServiceProfile } from './cdp.mjs';
import { GATE_CLICK_MS } from './netflix-probe-common.mjs';
import { LIMITS_MS, RETENTION, STAMP, billboardVideo, buildMeasurePlan, capture, captureOrder, checkMeasureConfig, checkPlan, devicesFacts, entryRefusal, main, occupiesScreen, pruneDumps, readFacts, readMeasureConfig, stepVerdict } from './drift-probe-capture.mjs';
import { SCREENS_JSON, buildProbePlan, classifyPage, loadProbePlan, screenMarkers } from './drift-probe-screens.mjs';

const TOOLS = dirname(fileURLToPath(import.meta.url));
const WEB = join(TOOLS, '..', 'web');
const FIXTURES = dirname(SCREENS_JSON);
const SYNTHETIC = join(TOOLS, 'fixtures', 'drift-probe-account-in-use.synthetic.html');
const fixture = (name) => readFileSync(join(FIXTURES, name), 'utf8');
const NOW = () => new Date(Date.UTC(2026, 11, 22, 2, 0, 0));
const STAMP_OF_NOW = '20261222T020000Z';
const LIMITS = { screen: 2000, poll: 10, call: 5000 };
const GREEN = { runnerRefusal: null, lockHolder: null, mediaStationRunning: false, profileExists: true, profileHeld: false };
const readdirNames = (dir) => readdirSync(dir).sort();

// ── The fake server ─────────────────────────────────────────────────────────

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

// An unmasked text frame (7-bit, 16-bit or 64-bit length: a page is bigger than 64 KB).
function textFrame(text) {
  const payload = Buffer.from(text, 'utf8');
  let head;
  if (payload.length < 126) head = Buffer.from([0x81, payload.length]);
  else if (payload.length < 65536) head = Buffer.from([0x81, 126, payload.length >> 8, payload.length & 0xff]);
  else {
    head = Buffer.alloc(10);
    head[0] = 0x81;
    head[1] = 127;
    head.writeBigUInt64BE(BigInt(payload.length), 2);
  }
  return Buffer.concat([head, payload]);
}

// The page that a healthy Netflix gives for an address (the fixtures of the repo).
function healthyHtml(url) {
  const address = new URL(url);
  if (address.pathname === '/ProfilesGate') return fixture('profiles.html');
  if (address.pathname === '/search') return fixture('search.html');
  if (address.pathname.startsWith('/title/')) return fixture('title.html');
  if (address.pathname === '/browse') return address.searchParams.has('jbv') ? fixture('modal.html') : fixture('browse.html');
  return '<html><body></body></html>';
}

// `state` is what a test changes: `htmlFor(url, read)` is the outer HTML (`read` counts the reads since the start), `frameUrl(url)` the address of the main frame
// after a navigation, `sendLoad` whether `Page.loadEventFired` follows, `fail` the methods that get an error. For the click on the profile gate: `failIf(command)`
// gives an error answer, `gateAddress` is the `documentURL` of the tree of `depth: -1`, `hit` the node at the point, `clicks` counts the released mouse and
// `onInput(command, send)` runs after the answer to a mouse command and `beforeInput(command, send)` before it; `beforeQuads(command, send)` runs before the answer to `DOM.getContentQuads`. `documentAddress` is the `documentURL` of the reads of the page (default: the address of the frame).
async function startServer() {
  const state = { htmlFor: (url) => healthyHtml(url), frameUrl: (url) => url, sendLoad: true, loadDelayMs: 0, loadSent: false, fail: new Set(), current: null, reads: 0, served: [] };
  Object.assign(state, { failIf: () => false, gateAddress: null, hit: TILE_IDS[0], quads: tileQuads, clicks: 0, onInput: null, beforeInput: null, beforeQuads: null, documentAddress: null, loadedAt: null, gateReadAt: null });
  const received = [];
  const sockets = new Set();
  let url = '';
  const server = createServer((req, res) => {
    const body = req.url === '/json/list' ? [{ id: 'T1', type: 'page', url: 'about:blank', webSocketDebuggerUrl: url }] : null;
    res.writeHead(body === null ? 404 : 200, { 'content-type': 'application/json' });
    res.end(JSON.stringify(body));
  });
  server.on('upgrade', (req, socket) => {
    sockets.add(socket);
    const accept = createHash('sha1').update(req.headers['sec-websocket-key'] + WS_GUID).digest('base64');
    socket.write(`HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: ${accept}\r\n\r\n`);
    const buffer = { buffer: Buffer.alloc(0) };
    const send = (message) => socket.write(textFrame(JSON.stringify(message)));
    socket.on('data', (chunk) =>
      readFrames(buffer, chunk, (opcode, payload) => {
        if (opcode === 8) {
          socket.end(Buffer.from([0x88, 0x00]));
          return;
        }
        if (opcode !== 1) return;
        const command = JSON.parse(payload.toString('utf8'));
        received.push(command);
        if (state.fail.has(command.method) || state.failIf(command)) {
          send({ id: command.id, error: { message: `refused ${command.method} ${PRIVATE_NAME} ${PRIVATE_ID}` } });
          return;
        }
        if (command.method === 'Page.navigate') {
          state.current = command.params.url;
          send({ id: command.id, result: { frameId: 'F1' } });
          send({ method: 'Page.frameNavigated', params: { frame: { id: 'F1', url: state.frameUrl(state.current) } } });
          state.loadSent = false;
          if (state.sendLoad) {
            const load = () => {
              state.loadSent = true;
              state.loadedAt = Date.now();
              if (!socket.destroyed) send({ method: 'Page.loadEventFired', params: { timestamp: 1 } });
            };
            if (state.loadDelayMs > 0) setTimeout(load, state.loadDelayMs);
            else load();
          }
        } else if (command.method === 'DOM.getDocument' && command.params.depth === -1) {
          state.gateReadAt ??= Date.now();
          send({ id: command.id, result: { root: gateDocument(state.gateAddress ?? state.frameUrl(state.current)) } });
        } else if (command.method === 'DOM.getDocument') {
          send({ id: command.id, result: { root: { nodeId: 1, nodeName: '#document', documentURL: state.documentAddress?.() ?? state.frameUrl(state.current), children: [{ nodeId: 2, nodeName: 'HTML' }] } } });
        } else if (command.method === 'DOM.getContentQuads') {
          state.beforeQuads?.(command, send);
          send({ id: command.id, result: { quads: state.quads(command.params.backendNodeId) } });
        } else if (command.method === 'DOM.getNodeForLocation') {
          send({ id: command.id, result: { backendNodeId: state.hit } });
        } else if (command.method === 'Input.dispatchMouseEvent') {
          if (command.params.type === 'mouseReleased') state.clicks++;
          state.beforeInput?.(command, send);
          send({ id: command.id, result: {} });
          state.onInput?.(command, send);
        } else if (command.method === 'DOM.getOuterHTML') {
          const html = state.htmlFor(state.current, state.reads++);
          state.served.push(html);
          send({ id: command.id, result: { outerHTML: html } });
        } else {
          send({ id: command.id, result: {} });
        }
      }),
    );
    socket.on('error', () => {});
    socket.on('close', () => sockets.delete(socket));
  });
  await new Promise((done) => server.listen(0, '127.0.0.1', done));
  url = `ws://127.0.0.1:${server.address().port}/`;
  return {
    state,
    port: server.address().port,
    received,
    methods: () => received.map((command) => command.method),
    navigations: () => received.filter((command) => command.method === 'Page.navigate').map((command) => new URL(command.params.url)),
    dropSockets() {
      for (const socket of sockets) socket.destroy();
    },
    async close() {
      for (const socket of sockets) socket.destroy();
      server.closeAllConnections();
      await new Promise((done) => server.close(done));
    },
  };
}

// A launcher for the tests: it copies nothing, starts nothing and records every call.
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
      behavior?.(args.find((argument) => argument.startsWith('--user-data-dir=')).slice('--user-data-dir='.length));
      return child;
    },
    killTree: (pid) => {
      calls.killTree.push(pid);
    },
  };
}

// A source folder, the folder of the copies and the dump root (not created: the tool makes it); all removed at the end. `go` runs the CLI with the fake server.
async function withRun(run) {
  const base = mkdtempSync(join(tmpdir(), 'drift-probe-capture-test-'));
  const source = join(base, 'source');
  const tempRoot = join(base, 'copies');
  const root = join(base, 'dump');
  mkdirSync(source);
  mkdirSync(tempRoot);
  const server = await startServer();
  try {
    const launcher = fakeLauncher((profile) => writeFileSync(join(profile, 'DevToolsActivePort'), `${server.port}\n/devtools/browser/fake`));
    const outputs = [];
    const go = async (overrides = {}, argv = ['--manual']) => {
      const done = await main(argv, { facts: GREEN, source, root, tempRoot, edgePath: process.execPath, launcher, limits: LIMITS, now: NOW, out: (text) => outputs.push(text), ...overrides });
      return { ...done, outputs };
    };
    await run({ server, launcher, source, tempRoot, root, go, outputs });
  } finally {
    await server.close();
    rmSync(base, { recursive: true, force: true });
  }
}

const jbv = (url) => new URL(url).searchParams.has('jbv');
const rawOf = (result) => readdirNames(result.dumpDir);
const stampDirs = (root) => readdirNames(root).filter((name) => STAMP.test(name));
const probeSteps = (...files) => buildProbePlan(JSON.parse(readFileSync(SCREENS_JSON, 'utf8')).filter((entry) => files.includes(entry.file)));

// ── R6-K1: five healthy screens ─────────────────────────────────────────────

test('R6-K1: five healthy screens: five files under the names of screens.json, captured, code 0, only commands of the list, the profile gate last', async () => {
  await withRun(async ({ server, launcher, tempRoot, root, go, outputs }) => {
    const { code, result } = await go();
    assert.equal(code, 0);
    assert.equal(outputs.length, 1, 'one JSON object on stdout');
    assert.deepEqual(JSON.parse(outputs[0]), result);
    assert.equal(result.result, 'captured');
    assert.equal(result.reason, null);
    assert.equal(result.detail, null);
    assert.equal(result.browseCaptured, true);
    assert.deepEqual(result.counts, { planned: 5, captured: 5 });
    assert.deepEqual(result.dropped, []);
    assert.equal(result.dumpDir, join(root, STAMP_OF_NOW, 'raw'));
    assert.deepEqual(rawOf(result), ['browse.html', 'modal.html', 'profiles.html', 'search.html', 'title.html']);
    for (const name of rawOf(result)) assert.equal(readFileSync(join(result.dumpDir, name), 'utf8'), fixture(name), `${name} holds the outer HTML of the server`);
    assert.deepEqual(result.screens.map((screen) => screen.screen), ['browse', 'modal', 'search', 'title', 'profiles']);
    assert.ok(result.screens.every((screen) => screen.page === 'ok' && screen.settled === true && screen.bytes > 0));
    // C1: nothing outside the list, the first command is Page.enable, no /watch address.
    assert.ok(server.methods().every((method) => ACCOUNT_READ_COMMANDS.includes(method)), server.methods().join());
    assert.equal(server.methods()[0], 'Page.enable');
    const paths = server.navigations().map((address) => address.pathname);
    assert.equal(paths.length, 5);
    assert.equal(paths.at(-1), '/ProfilesGate', 'DW-528: the profile gate is the last step');
    assert.ok(paths.every((path) => !path.startsWith('/watch')));
    assert.ok(server.navigations().every((address) => address.origin === 'https://www.netflix.com'));
    // R4: Edge ended and the copy is gone.
    assert.deepEqual(launcher.calls.killTree, [4242]);
    assert.deepEqual(readdirNames(tempRoot), []);
    assert.deepEqual(launcher.calls.copy.length, 1);
    // The tool does not print an address, a title or a profile name.
    assert.ok(!/netflix\.com|https?:/i.test(outputs[0]), outputs[0]);
  });
});

test('R6-K1 (negative): the plan has the step order of the file, the capture order moves only the profile gate', () => {
  const plan = loadProbePlan();
  assert.deepEqual(plan.steps.map((step) => step.screen), ['browse', 'modal', 'profiles', 'search', 'title']);
  assert.deepEqual(captureOrder(plan.steps).map((step) => step.screen), ['browse', 'modal', 'search', 'title', 'profiles']);
  assert.deepEqual(captureOrder([]), []);
  assert.deepEqual(captureOrder(plan.steps.slice(0, 2)).map((step) => step.screen), ['browse', 'modal']);
});

// ── R6-K2: /watch in the plan ───────────────────────────────────────────────

test('R6-K2: a /watch step or a /watch allowed path is error bad-plan, before the copy, before Edge and before the folder', async () => {
  await withRun(async ({ launcher, root, go }) => {
    const base = loadProbePlan();
    const plans = [
      { ...base, steps: [{ screen: 'browse', file: 'browse.html', path: '/watch/1' }, ...base.steps.slice(1)] },
      { ...base, steps: [{ screen: 'browse', file: 'browse.html', path: '/pl/watch/1?x=1' }] },
      { ...base, allowedPaths: [...base.allowedPaths, '/watch/*'] },
      { ...base, steps: [{ screen: 'browse', file: '../browse.html', path: '/browse' }] },
      { ...base, steps: [] },
    ];
    for (const plan of plans) {
      const { code, result } = await go({ plan });
      assert.equal(code, 1);
      assert.equal(result.result, 'error');
      assert.equal(result.reason, 'bad-plan');
    }
    assert.deepEqual(launcher.calls.copy, []);
    assert.deepEqual(launcher.calls.spawn, []);
    assert.equal(existsSync(root), false, 'no folder of a stamp');
    assert.equal(checkPlan(base), null, 'negative: the plan of the repo has no problem');
    assert.match(checkPlan({ ...base, allowedPaths: ['/watch'] }), /watch/);
    assert.equal(checkPlan(null) !== null, true);
  });
});

// ── R6-K3, K4, K5: the page that stops the run ──────────────────────────────

test('R6-K3: the limit page on step 2 is could-not-run limit, code 2: step 1 is saved, no step after step 2 is visited, the page is saved as stop-<file>', async () => {
  await withRun(async ({ server, launcher, tempRoot, go }) => {
    server.state.htmlFor = (url) => (jbv(url) ? fixture('limit.html') : healthyHtml(url));
    const { code, result } = await go();
    assert.equal(code, 2);
    assert.equal(result.result, 'could-not-run');
    assert.equal(result.reason, 'limit');
    assert.equal(result.browseCaptured, true);
    assert.deepEqual(result.counts, { planned: 5, captured: 1 });
    assert.deepEqual(rawOf(result), ['browse.html', 'stop-modal.html']);
    assert.equal(readFileSync(join(result.dumpDir, 'stop-modal.html'), 'utf8'), fixture('limit.html'));
    assert.equal(server.navigations().length, 2, 'no navigation after the stop');
    assert.match(result.detail, /stop-modal\.html/);
    assert.deepEqual(launcher.calls.killTree, [4242]);
    assert.deepEqual(readdirNames(tempRoot), []);
  });
});

test('R6-K4: the page "account in use" on step 1 is could-not-run limit with one navigation', async () => {
  await withRun(async ({ server, go }) => {
    server.state.htmlFor = () => readFileSync(SYNTHETIC, 'utf8');
    const { code, result } = await go();
    assert.equal(code, 2);
    assert.equal(result.reason, 'limit');
    assert.equal(result.browseCaptured, false);
    assert.deepEqual(rawOf(result), ['stop-browse.html']);
    assert.equal(server.navigations().length, 1);
    assert.deepEqual(result.counts, { planned: 5, captured: 0 });
  });
});

test('R6-K5: a page that goes to /login (also with a language prefix) is could-not-run no-session, code 2, browseCaptured false', async () => {
  for (const login of ['https://www.netflix.com/login', 'https://www.netflix.com/pl/login']) {
    await withRun(async ({ server, launcher, tempRoot, go }) => {
      server.state.frameUrl = () => login;
      server.state.htmlFor = () => fixture('login.html');
      const { code, result } = await go();
      assert.equal(code, 2, login);
      assert.equal(result.result, 'could-not-run');
      assert.equal(result.reason, 'no-session');
      assert.equal(result.browseCaptured, false);
      assert.equal(server.navigations().length, 1);
      assert.deepEqual(launcher.calls.killTree, [4242]);
      assert.deepEqual(readdirNames(tempRoot), []);
    });
  }
});

test('R6-K5: a login page on an allowed path is no-session too, and its HTML is saved as stop-<file> (negative: not under the name of the screen)', async () => {
  await withRun(async ({ server, go }) => {
    server.state.htmlFor = () => fixture('login.html');
    const { code, result } = await go();
    assert.equal(code, 2);
    assert.equal(result.reason, 'no-session');
    assert.deepEqual(rawOf(result), ['stop-browse.html']);
    assert.ok(!rawOf(result).includes('browse.html'));
  });
});

// ── R6-K6, R4-K7: refusals ──────────────────────────────────────────────────

test('R6-K6: no profile folder is could-not-run no-profile, without the copy and without Edge, and with no folder of a stamp', async () => {
  await withRun(async ({ launcher, source, root, go }) => {
    const missing = join(source, 'none');
    const { code, result } = await go({ source: missing });
    assert.equal(code, 2);
    assert.equal(result.reason, 'no-profile');
    assert.deepEqual(launcher.calls.copy, []);
    assert.deepEqual(launcher.calls.spawn, []);
    assert.equal(existsSync(root), false);
    // The same through the fact of the entry refusals.
    const refused = await go({ facts: { ...GREEN, profileExists: false } });
    assert.equal(refused.result.reason, 'no-profile');
    assert.deepEqual(launcher.calls.copy, []);
    // Negative: with the folder the run goes on.
    assert.equal((await go()).result.result, 'captured');
  });
});

test('R4-K7: the refusals come in the order not-under-runner, lock, busy, no-profile, busy, and none of them opens Edge', async () => {
  let opened = 0;
  const open = async () => {
    opened++;
    throw new Error('must not be called');
  };
  await withRun(async ({ launcher, root, go }) => {
    const allBad = { runnerRefusal: 'not-under-runner', lockHolder: '123', mediaStationRunning: true, profileExists: false, profileHeld: true };
    const cases = [
      [allBad, 'not-under-runner'],
      [{ ...allBad, runnerRefusal: null }, 'lock'],
      [{ ...allBad, runnerRefusal: null, lockHolder: null }, 'busy'],
      [{ ...allBad, runnerRefusal: null, lockHolder: null, mediaStationRunning: false }, 'no-profile'],
      [{ ...allBad, runnerRefusal: null, lockHolder: null, mediaStationRunning: false, profileExists: true }, 'busy'],
    ];
    const details = [];
    for (const [facts, reason] of cases) {
      const { code, result } = await go({ facts, open });
      assert.equal(code, 2, reason);
      assert.equal(result.result, 'could-not-run');
      assert.equal(result.reason, reason);
      assert.equal(result.dumpDir, null);
      details.push(result.detail);
    }
    assert.equal(opened, 0);
    assert.deepEqual(launcher.calls.copy, []);
    assert.equal(existsSync(root), false);
    assert.equal(new Set(details).size, 5, 'each refusal says what it is');
    // Negative: with no fact against it the run goes on.
    assert.equal(entryRefusal(GREEN), null);
    assert.equal((await go()).result.result, 'captured');
  });
});

test('R4-K7: the facts are read one by one: a refusal stops the checks after it, and with no switch of the runner the real facts are not touched', async () => {
  const asked = [];
  const lazy = {
    runnerRefusal: () => (asked.push('runner'), null),
    lockHolder: () => (asked.push('lock'), '77'),
    mediaStationRunning: () => (asked.push('app'), false),
    profileExists: () => (asked.push('exists'), true),
    profileHeld: () => (asked.push('held'), false),
  };
  assert.equal(entryRefusal(lazy).reason, 'lock');
  assert.deepEqual(asked, ['runner', 'lock']);
  // Without the facts seam: an empty environment and no `--manual` is `not-under-runner`, found before any other check (no process starts, no file is read).
  const output = [];
  const refused = await main([], { env: {}, out: (text) => output.push(text), open: async () => assert.fail('no Edge') });
  assert.equal(refused.code, 2);
  assert.equal(refused.result.reason, 'not-under-runner');
  assert.equal(output.length, 1);
  // A bad argument is an error, not a switch that is ignored.
  const bad = await main(['--kiosk'], { env: {}, out: () => {} });
  assert.equal(bad.code, 1);
  assert.equal(bad.result.reason, 'bad-arguments');
});

test('R4-K7: readFacts connects each fact to its check, with the profile of the repo, and the switch --manual reaches the runner check', () => {
  const calls = [];
  const deps = {
    runnerRefusal: (options) => (calls.push(['runner', options]), 'not-under-runner'),
    lockHolder: () => (calls.push(['lock']), '55'),
    powershell: (script) => (calls.push(['ps', script]), { stdout: '2\r\n' }),
    existsSync: (path) => (calls.push(['exists', path]), true),
    profileHeld: (path) => (calls.push(['held', path]), true),
    sourceProfile: 'P:\\profile',
  };
  const env = { MS_FOREGROUND_LOCK_OWNER: '9' };
  const facts = readFacts({ argv: ['--manual'], env }, deps);
  assert.equal(facts.runnerRefusal(), 'not-under-runner');
  assert.equal(facts.lockHolder(), '55');
  assert.equal(facts.mediaStationRunning(), true);
  assert.equal(facts.profileExists(), true);
  assert.equal(facts.profileHeld(), true);
  assert.deepEqual(calls[0], ['runner', { env, argv: ['--manual'] }]);
  assert.match(calls.find((call) => call[0] === 'ps')[1], /Get-Process -Name 'MediaStation'/);
  assert.deepEqual(calls.filter((call) => call[0] === 'exists' || call[0] === 'held'), [['exists', 'P:\\profile'], ['held', 'P:\\profile']]);
  // Negative: a count of 0 is no MediaStation, and an unset check keeps the real one.
  assert.equal(readFacts({ argv: [], env }, { ...deps, powershell: () => ({ stdout: '0\r\n' }) }).mediaStationRunning(), false);
  assert.equal(entryRefusal(readFacts({ argv: [], env }, { ...deps, runnerRefusal: () => null, lockHolder: () => null, powershell: () => ({ stdout: '0' }), profileHeld: () => false })), null);
  assert.equal(typeof readFacts({ argv: [], env: {} }).profileExists, 'function');
});
// ── R6-K8, K9: a page that is not the expected screen ───────────────────────

test('R6-K8 (DW-528): the profile gate on a step that does not expect it is error profile-gate, never captured under the name of that step', async () => {
  for (const [wrong, name, word] of [['/search', 'search', 'gate-again; clicks 0'], ['/browse', 'browse', 'still-gate; clicks 1']]) {
    await withRun(async ({ server, go }) => {
      server.state.htmlFor = (url) => (new URL(url).pathname === wrong && !jbv(url) ? GATE_HTML : healthyHtml(url));
      const { code, result } = await goGate(go);
      assert.equal(code, 1, wrong);
      assert.equal(result.result, 'error');
      assert.equal(result.reason, 'profile-gate');
      assert.ok(result.detail.startsWith(word), result.detail);
      assert.ok(rawOf(result).includes(`unexpected-${name}.html`), rawOf(result).join());
      assert.ok(!rawOf(result).includes(`${name}.html`), 'not under the name of the screen');
      assert.equal(result.browseCaptured, name === 'search');
      assertNoGateUnderScreenName(result);
    });
  }
});

test('R6-K8: a member page on the profile step is unexpected-screen too (the profile step needs the gate); a member page on a member step is captured', async () => {
  await withRun(async ({ server, go }) => {
    server.state.htmlFor = (url) => (new URL(url).pathname === '/ProfilesGate' ? fixture('browse.html') : healthyHtml(url));
    const { code, result } = await go();
    assert.equal(code, 1);
    assert.equal(result.reason, 'unexpected-screen');
    assert.deepEqual(rawOf(result), ['browse.html', 'modal.html', 'search.html', 'title.html', 'unexpected-profiles.html']);
    assert.deepEqual(result.counts, { planned: 5, captured: 4 });
  });
});

test('R6-K8: stepVerdict is one table for the page and the markers', () => {
  const step = (screen) => ({ screen });
  const table = [
    [step('browse'), { page: 'ok' }, { member: true, gate: false }, ['ok', 'screen']],
    [step('browse'), { page: 'ok' }, { member: true, gate: true }, ['error', 'unexpected']],
    [step('browse'), { page: 'ok' }, { member: false, gate: true }, ['error', 'unexpected']],
    [step('profiles'), { page: 'ok' }, { member: false, gate: true }, ['ok', 'screen']],
    [step('profiles'), { page: 'ok' }, { member: true, gate: false }, ['error', 'unexpected']],
    [step('modal'), { page: 'limit' }, { member: false, gate: false }, ['could-not-run', 'stop']],
    [step('modal'), { page: 'account-in-use' }, { member: false, gate: false }, ['could-not-run', 'stop']],
    [step('modal'), { page: 'no-session' }, { member: false, gate: false }, ['could-not-run', 'stop']],
    [step('modal'), { page: 'other' }, { member: false, gate: false }, ['error', 'unexpected']],
  ];
  for (const [planStep, classification, markers, [outcome, save]] of table) {
    const verdict = stepVerdict(planStep, classification, markers);
    assert.equal(verdict.outcome, outcome, JSON.stringify([planStep, classification, markers]));
    assert.equal(verdict.save, save);
  }
  assert.equal(stepVerdict(step('x'), { page: 'limit' }, {}).reason, 'limit');
  assert.equal(stepVerdict(step('x'), { page: 'account-in-use' }, {}).reason, 'limit');
  assert.equal(stepVerdict(step('x'), { page: 'no-session' }, {}).reason, 'no-session');
  assert.equal(stepVerdict(step('x'), { page: 'other' }, {}).reason, 'unexpected-page');
  // The fixtures give the verdicts through the real classification and markers.
  for (const [file, screen, outcome] of [['browse.html', 'browse', 'ok'], ['profiles.html', 'profiles', 'ok'], ['profiles.html', 'browse', 'error'], ['limit.html', 'browse', 'could-not-run'], ['login.html', 'browse', 'could-not-run']]) {
    const html = fixture(file);
    assert.equal(stepVerdict(step(screen), classifyPage({ url: 'https://www.netflix.com/browse', html }), screenMarkers(html)).outcome, outcome, `${file} on ${screen}`);
  }
});

test('R6-K9: a page with no known marker is error unexpected-page, code 1, saved as unexpected-<file>', async () => {
  await withRun(async ({ server, go }) => {
    server.state.htmlFor = () => '<html><body><p>Hello</p></body></html>';
    const { code, result } = await go();
    assert.equal(code, 1);
    assert.equal(result.reason, 'unexpected-page');
    assert.deepEqual(rawOf(result), ['unexpected-browse.html']);
    assert.equal(server.navigations().length, 1);
  });
});

// ── R6-K10: a page that does not settle ─────────────────────────────────────

test('R6-K10: a page with no load event and a changing page: the file holds the last read, settled false (negative: a stable page is settled, in K1)', async () => {
  for (const sendLoad of [false, true]) {
    await withRun(async ({ server, go }) => {
      server.state.sendLoad = sendLoad;
      server.state.htmlFor = (_url, read) => `${fixture('browse.html')}<!-- read ${read} -->`;
      const { code, result } = await go({ plan: probeSteps('browse.html'), limits: { ...LIMITS, screen: 300 } });
      assert.equal(code, 0, `sendLoad ${sendLoad}`);
      assert.equal(result.result, 'captured');
      assert.equal(result.screens[0].settled, false);
      assert.equal(readFileSync(join(result.dumpDir, 'browse.html'), 'utf8'), server.state.served.at(-1), 'the last read is the dump');
      assert.ok(server.state.served.length >= 1);
    });
  }
});

test('R6-K1: the first read comes after Page.loadEventFired (a page that loads late is not read as its shell)', async () => {
  await withRun(async ({ server, go }) => {
    server.state.loadDelayMs = 150;
    server.state.htmlFor = (url) => (server.state.loadSent ? healthyHtml(url) : '<html><body></body></html>');
    const { code, result } = await go({ plan: probeSteps('browse.html') });
    assert.equal(code, 0);
    assert.equal(server.state.served[0], fixture('browse.html'), 'the first read is the loaded page');
    assert.equal(readFileSync(join(result.dumpDir, 'browse.html'), 'utf8'), fixture('browse.html'));
    assert.equal(result.screens[0].settled, true);
    // Negative: with no load event the wait ends at the time of the screen and the shell is what was read.
    server.state.sendLoad = false;
    server.state.served.length = 0;
    const early = await go({ plan: probeSteps('browse.html'), limits: { ...LIMITS, screen: 150 }, now: () => new Date(Date.UTC(2026, 11, 22, 2, 0, 1)) });
    assert.equal(early.result.reason, 'unexpected-page');
    assert.equal(server.state.served[0], '<html><body></body></html>');
  });
});

test('R4-K12: the detail of an error has no address and no local path, also when the drive letter ends a word (https:/)', async () => {
  await withRun(async ({ go }) => {
    const open = async () => {
      throw new Error('failed https://www.netflix.com/browse?x=1 at C:\\Users\\someone\\copy and D:/x/y');
    };
    const { result } = await go({ open });
    assert.equal(result.reason, 'open-failed');
    assert.equal(result.detail, 'failed <url> at <path> and <path>');
  });
});
// ── R6-K11, R4-K12: a violation and an exception ────────────────────────────

test('R6-K11: a main frame that goes to /watch is error left-allowed-paths, code 1; the client ends, close() runs, the tree is killed once', async () => {
  await withRun(async ({ server, launcher, tempRoot, go }) => {
    server.state.frameUrl = () => 'https://www.netflix.com/watch/1';
    const { code, result } = await go();
    assert.equal(code, 1);
    assert.equal(result.result, 'error');
    assert.equal(result.reason, 'left-allowed-paths');
    assert.deepEqual(launcher.calls.killTree, [4242]);
    assert.deepEqual(readdirNames(tempRoot), []);
    assert.equal(server.navigations().length, 1);
    assert.deepEqual(rawOf(result), []);
    // The detail names the path and no origin.
    assert.match(result.detail, /allowed paths: \/watch\/<id>$/);
    assert.ok(!/netflix|https?:/i.test(result.detail), result.detail);
  });
});

test('R6-K11: the detail of a page that left its paths has no query, and a long number in the path is <id> (negative: the other parts stay)', async () => {
  await withRun(async ({ server, go }) => {
    server.state.frameUrl = () => 'https://www.netflix.com/signup/1234567?email=a%40b.c#x';
    const { result } = await go();
    assert.equal(result.reason, 'left-allowed-paths');
    assert.equal(result.detail, 'the page left its allowed paths: /signup/<id>');
  });
});

test('R4-K12: a server that refuses DOM.getOuterHTML is an error, code 1; close() runs, the copy is gone, the tree is killed', async () => {
  await withRun(async ({ server, launcher, tempRoot, go }) => {
    server.state.fail.add('DOM.getOuterHTML');
    const { code, result } = await go();
    assert.equal(code, 1);
    assert.equal(result.result, 'error');
    assert.equal(result.reason, 'read-failed');
    assert.deepEqual(launcher.calls.killTree, [4242]);
    assert.deepEqual(readdirNames(tempRoot), []);
    assert.deepEqual(result.counts, { planned: 5, captured: 0 });
  });
});

test('R4-K12: Page.enable and Page.navigate that fail, a navigation with an error text and a copy that stays are errors with their own reasons', async () => {
  await withRun(async ({ server, launcher, tempRoot, go }) => {
    server.state.fail.add('Page.enable');
    assert.equal((await go()).result.reason, 'open-failed');
    server.state.fail.clear();
    server.state.fail.add('Page.navigate');
    assert.equal((await go({ now: () => new Date(Date.UTC(2026, 11, 22, 2, 0, 1)) })).result.reason, 'navigate-failed');
    server.state.fail.clear();
    assert.deepEqual(readdirNames(tempRoot), []);
    assert.deepEqual(launcher.calls.killTree, [4242, 4242]);
    // A copy that close() could not remove turns `captured` into an error; an error keeps its reason.
    const stubborn = async (options) => {
      const session = await openServiceProfile(options);
      return { ...session, close: async () => (await session.close(), false) };
    };
    const left = await go({ open: stubborn, now: () => new Date(Date.UTC(2026, 11, 22, 2, 0, 2)) });
    assert.equal(left.code, 1);
    assert.equal(left.result.reason, 'copy-left');
    server.state.fail.add('DOM.getOuterHTML');
    const both = await go({ open: stubborn, now: () => new Date(Date.UTC(2026, 11, 22, 2, 0, 3)) });
    assert.equal(both.result.reason, 'read-failed');
    assert.match(both.result.detail, /not removed/);
  });
});

test('R4-K12: an Edge that does not start is error open-failed, with no run folder left half way and no address or path in the detail', async () => {
  await withRun(async ({ root, source, go }) => {
    const { code, result } = await go({ edgePath: join(source, 'no-edge.exe') });
    assert.equal(code, 1);
    assert.equal(result.reason, 'open-failed');
    assert.ok(!result.detail.includes(source), result.detail);
    assert.deepEqual(stampDirs(root), [STAMP_OF_NOW], 'the folder of the run exists: the dump root had no other');
  });
});

// ── R4-K13: retention ───────────────────────────────────────────────────────

test('R4-K13: pruneDumps keeps the 7 newest folders of a stamp and nothing else is touched', () => {
  const base = mkdtempSync(join(tmpdir(), 'drift-probe-prune-'));
  try {
    const stamps = Array.from({ length: 8 }, (_, index) => `2026120${index + 1}T020000Z`);
    for (const stamp of stamps) mkdirSync(join(base, stamp, 'raw'), { recursive: true });
    writeFileSync(join(base, 'summary.json'), '{}');
    writeFileSync(join(base, 'last-alert.txt'), 'x');
    mkdirSync(join(base, 'other-folder'));
    writeFileSync(join(base, '20261209T020000Z'), 'a file with the name of a stamp stays');
    const removed = pruneDumps(base, RETENTION);
    assert.deepEqual(removed, ['20261201T020000Z']);
    assert.deepEqual(stampDirs(base).filter((name) => statSync(join(base, name)).isDirectory()), stamps.slice(1));
    for (const kept of ['summary.json', 'last-alert.txt', 'other-folder', '20261209T020000Z']) assert.ok(existsSync(join(base, kept)), kept);
    // Negative: with 7 or fewer nothing goes; a root that does not exist is no error.
    assert.deepEqual(pruneDumps(base, RETENTION), []);
    assert.deepEqual(pruneDumps(join(base, 'none'), RETENTION), []);
    // The protected folder stays and takes a place: the count stays at 7.
    mkdirSync(join(base, '20250101T000000Z'));
    assert.deepEqual(pruneDumps(base, RETENTION, '20250101T000000Z'), ['20261202T020000Z']);
    assert.ok(existsSync(join(base, '20250101T000000Z')));
    assert.equal(RETENTION, 7);
  } finally {
    rmSync(base, { recursive: true, force: true });
  }
});

test('R4-K13: a run on 7 old folders leaves 7: the oldest goes, the folder of the run is there, other names stay', async () => {
  await withRun(async ({ root, go }) => {
    const old = Array.from({ length: RETENTION }, (_, index) => `2026120${index + 1}T020000Z`);
    for (const stamp of old) mkdirSync(join(root, stamp, 'raw'), { recursive: true });
    writeFileSync(join(root, 'summary.json'), '{}');
    mkdirSync(join(root, 'foreign'));
    const { result } = await go();
    assert.equal(result.result, 'captured');
    assert.deepEqual(stampDirs(root), [...old.slice(1), STAMP_OF_NOW]);
    assert.equal(stampDirs(root).length, RETENTION);
    assert.ok(existsSync(join(root, 'summary.json')) && existsSync(join(root, 'foreign')));
    // Negative: 3 old folders and a run give 4.
    rmSync(root, { recursive: true, force: true });
    for (const stamp of old.slice(0, 3)) mkdirSync(join(root, stamp, 'raw'), { recursive: true });
    await go();
    assert.equal(stampDirs(root).length, 4);
  });
});

test('R4-K13: a run of the same second as a folder that exists is an error, and the folder is not written into', async () => {
  await withRun(async ({ root, launcher, go }) => {
    mkdirSync(join(root, STAMP_OF_NOW, 'raw'), { recursive: true });
    writeFileSync(join(root, STAMP_OF_NOW, 'raw', 'keep.html'), 'x');
    const { code, result } = await go();
    assert.equal(code, 1);
    assert.equal(result.reason, 'dump-dir');
    assert.deepEqual(readdirNames(join(root, STAMP_OF_NOW, 'raw')), ['keep.html']);
    assert.deepEqual(launcher.calls.copy, []);
  });
});

// ── R6-K14: the dump has no script ──────────────────────────────────────────

test('R6-K14: the sanitizer of the repo takes script and noscript out of a raw dump', async () => {
  const { JSDOM } = createRequire(join(WEB, 'package.json'))('jsdom');
  const { sanitizeFixture } = await import('../web/scripts/sanitize-fixture.mjs');
  const window = new JSDOM('').window;
  try {
    const raw = fixture('browse.html').replace('</body>', '<script>var token = "secret";</script><noscript><p>no js</p></noscript></body>');
    assert.ok(raw.includes('<script') && raw.includes('<noscript'), 'the raw page has both');
    const sanitized = sanitizeFixture(window, raw, { screen: 'browse', date: '2026-12-22' });
    assert.ok(!sanitized.includes('<script'), 'no script');
    assert.ok(!sanitized.includes('<noscript'), 'no noscript');
    assert.ok(!sanitized.includes('secret'));
    assert.ok(sanitized.includes('nav-home'), 'the kept markers stay');
  } finally {
    window.close();
  }
});

// ── R4-K15: the guard of the source ─────────────────────────────────────────

const FORBIDDEN = ['--kiosk', '--mute-audio', '--remote-debugging-port', '--user-data-dir', '--disable-features', '--no-first-run', 'WebSocket', 'new Cdp', 'Cdp.open', 'spawn(', 'Runtime.', 'Input.', 'child_process', 'execFile', 'spawnSync', 'fetch('];

// The text without comments: a string with `//` in it is not met in this file, so the plain pattern is enough.
const withoutComments = (text) => text.replace(/\/\*[\s\S]*?\*\//g, '').replace(/(^|[^:'"\\])\/\/.*$/gm, '$1');

function sourceViolations(text) {
  const code = withoutComments(text);
  const found = FORBIDDEN.filter((pattern) => code.includes(pattern));
  if (!/import\s*\{[^}]*\bopenServiceProfile\b[^}]*\}\s*from\s*'\.\/cdp\.mjs'/.test(code)) found.push('no import of openServiceProfile from ./cdp.mjs');
  if (!/mode:\s*'account-read'/.test(code)) found.push("no mode: 'account-read'");
  return found;
}

test('R4-K15: the source has no flag of Edge, no client of its own, no process start, no Runtime and no Input; a copy with one of them is caught', () => {
  const text = readFileSync(join(TOOLS, 'drift-probe-capture.mjs'), 'utf8');
  assert.deepEqual(sourceViolations(text), []);
  for (const addition of ["const flag = '--kiosk';", 'const socket = new WebSocket(url);', 'const cdp = new Cdp(ws);', 'await Cdp.open(url);', "const c = spawn('x');", "await cdp.send('Input.dispatchMouseEvent');", "await cdp.send('Runtime.evaluate');", "const f = '--remote-debugging-port=9222';", "import { execFileSync } from 'node:child_process';", "await fetch('http://127.0.0.1:9222/json');"]) {
    assert.notDeepEqual(sourceViolations(`${text}\n${addition}\n`), [], addition);
  }
  // A comment may name them.
  assert.deepEqual(sourceViolations(`${text}\n// the old probe used --kiosk and new WebSocket(\n/* Input. and Runtime. */\n`), []);
  assert.notDeepEqual(sourceViolations(text.replace("from './cdp.mjs'", "from './other.mjs'")), []);
  assert.notDeepEqual(sourceViolations(text.replace("mode: 'account-read'", "mode: 'account-manual'")), []);
});

test('R4-K15: the tool imports only a fixed list from netflix-probe-common.mjs (a new helper that starts a process is caught)', () => {
  const code = withoutComments(readFileSync(join(TOOLS, 'drift-probe-capture.mjs'), 'utf8'));
  const imports = [...code.matchAll(/import\s*\{([^}]*)\}\s*from\s*'\.\/netflix-probe-common\.mjs'/g)];
  assert.equal(imports.length, 1);
  const names = imports[0][1].split(',').map((name) => name.trim()).filter(Boolean).sort();
  assert.deepEqual(names, ['BASE', 'dataRoot', 'lockHolder', 'powershell', 'profileHeld', 'runnerRefusal', 'sourceProfile']);
  // `powershell` is in the list for one fixed script only: the count of MediaStation processes.
  assert.deepEqual([...code.matchAll(/powershell\(/g)].length, 1);
  assert.match(code, /checks\.powershell\("@\(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue\)\.Count"\)/);
});

// ── Independent review of 7.5 ───────────────────────────────────────────────

test('review: the wait for the load event starts again on each step (step 2 is not read before its own load event)', async () => {
  await withRun(async ({ server, go }) => {
    server.state.loadDelayMs = 150;
    server.state.htmlFor = (url) => (server.state.loadSent ? healthyHtml(url) : '<html><body></body></html>');
    const { code, result } = await go({ plan: probeSteps('browse.html', 'search.html') });
    assert.equal(code, 0, JSON.stringify(result));
    assert.deepEqual(rawOf(result), ['browse.html', 'search.html']);
    assert.ok(!server.state.served.includes('<html><body></body></html>'), 'no read of a page before its load event');
    assert.equal(readFileSync(join(result.dumpDir, 'search.html'), 'utf8'), fixture('search.html'));
  });
});

test('review: a captured /browse page with no card is error no-card, code 1, with browse captured, one navigation and close() run', async () => {
  await withRun(async ({ server, launcher, tempRoot, go }) => {
    server.state.htmlFor = (url) => (new URL(url).pathname === '/browse' && !jbv(url) ? fixture('browse.html').replace(/jbv=\d+/g, 'jbv=x') : healthyHtml(url));
    const { code, result } = await go();
    assert.equal(code, 1);
    assert.equal(result.reason, 'no-card');
    assert.equal(result.browseCaptured, true);
    assert.equal(server.navigations().length, 1);
    assert.deepEqual(launcher.calls.killTree, [4242]);
    assert.deepEqual(readdirNames(tempRoot), []);
  });
});

test('review: started as a script outside the live-run script, the tool prints one JSON line and exits 2 not-under-runner', () => {
  const env = { ...process.env };
  delete env.MS_FOREGROUND_LOCK_OWNER;
  const run = spawnSync(process.execPath, [join(TOOLS, 'drift-probe-capture.mjs')], { env, encoding: 'utf8', windowsHide: true });
  assert.equal(run.status, 2, run.stderr);
  const lines = run.stdout.trim().split(/\r?\n/);
  assert.equal(lines.length, 1);
  const result = JSON.parse(lines[0]);
  assert.equal(result.result, 'could-not-run');
  assert.equal(result.reason, 'not-under-runner');
  // Negative: a bad argument is code 1.
  assert.equal(spawnSync(process.execPath, [join(TOOLS, 'drift-probe-capture.mjs'), '--kiosk'], { env, encoding: 'utf8', windowsHide: true }).status, 1);
});

test('review: a wildcard allowed path that covers /watch is bad-plan (C1); a wildcard of another path is not', () => {
  const base = loadProbePlan();
  for (const entry of ['/*', '/pl/*', '/en-gb/*']) assert.match(checkPlan({ ...base, allowedPaths: [...base.allowedPaths, entry] }) ?? '', /covers \/watch/, entry);
  for (const entry of ['/title/*', '/browse']) assert.equal(checkPlan({ ...base, allowedPaths: [...base.allowedPaths, entry] }), null, entry);
});

test('review: the error page of Edge is error navigate-failed; another address without a path shows only its scheme', async () => {
  await withRun(async ({ server, go }) => {
    server.state.frameUrl = () => 'chrome-error://chromewebdata/';
    const failed = await go();
    assert.equal(failed.code, 1);
    assert.equal(failed.result.reason, 'navigate-failed');
    server.state.frameUrl = () => 'data:text/html,secret';
    const data = await go({ now: () => new Date(Date.UTC(2026, 11, 22, 2, 0, 1)) });
    assert.equal(data.result.reason, 'left-allowed-paths');
    assert.equal(data.result.detail, 'the page left its allowed paths: data:');
  });
});

test('review: a violation after a could-not-run step keeps the reason limit; after a capture it is still an error', async () => {
  await withRun(async ({ server, root, go }) => {
    // The client reports a violation once the file of the last step is written (the page went on to `/`): the step itself saw no violation.
    const lateViolation = (lastFile) => async (options) => {
      const session = await openServiceProfile(options);
      const cdp = new Proxy(session.cdp, {
        get(target, property) {
          if (property === 'violation') return existsSync(join(root, STAMP_OF_NOW, 'raw', lastFile)) ? { url: 'https://www.netflix.com/', message: 'left' } : target.violation;
          const value = Reflect.get(target, property, target);
          return typeof value === 'function' ? value.bind(target) : value;
        },
      });
      return { ...session, cdp };
    };
    server.state.htmlFor = (url) => (jbv(url) ? fixture('limit.html') : healthyHtml(url));
    const stopped = await go({ open: lateViolation('stop-modal.html') });
    assert.equal(stopped.code, 2, JSON.stringify(stopped.result));
    assert.equal(stopped.result.reason, 'limit');
    // Negative: after a full capture the same violation is still an error.
    rmSync(root, { recursive: true, force: true });
    server.state.htmlFor = (url) => healthyHtml(url);
    const captured = await go({ open: lateViolation('profiles.html') });
    assert.equal(captured.code, 1);
    assert.equal(captured.result.reason, 'left-allowed-paths');
  });
});

test('review: a copy that stays after a could-not-run run is error copy-left, and the detail keeps the reason of the stop', async () => {
  await withRun(async ({ server, go }) => {
    server.state.htmlFor = (url) => (jbv(url) ? fixture('limit.html') : healthyHtml(url));
    const stubborn = async (options) => {
      const session = await openServiceProfile(options);
      return { ...session, close: async () => (await session.close(), false) };
    };
    const { code, result } = await go({ open: stubborn });
    assert.equal(code, 1);
    assert.equal(result.reason, 'copy-left');
    assert.match(result.detail, /could-not-run limit/);
    assert.match(result.detail, /stop-modal\.html/);
  });
});

test('review: a process check that could not run is an error of the tool, not a MediaStation that runs', async () => {
  for (const reply of [{ status: 1, stdout: '' }, { status: 0, stdout: null }, { status: 0, stdout: 'Get-Process : error' }, null]) {
    assert.throws(() => readFacts({ argv: [], env: {} }, { powershell: () => reply }).mediaStationRunning(), /MediaStation/, JSON.stringify(reply));
  }
  const output = [];
  const facts = { ...GREEN, mediaStationRunning: () => readFacts({ argv: [], env: {} }, { powershell: () => ({ status: 1, stdout: '' }) }).mediaStationRunning() };
  const { code, result } = await main(['--manual'], { facts, plan: loadProbePlan(), out: (text) => output.push(text), open: async () => assert.fail('no Edge') });
  assert.equal(code, 1);
  assert.equal(result.reason, 'internal');
  // Negative: a count is read as before.
  assert.equal(readFacts({ argv: [], env: {} }, { powershell: () => ({ status: 0, stdout: '1\r\n' }) }).mediaStationRunning(), true);
});

test('the limits are positive integers and STAMP matches the name of a dump folder', () => {
  for (const value of Object.values(LIMITS_MS)) assert.ok(Number.isInteger(value) && value > 0);
  assert.equal(STAMP.test('20261222T020000Z'), true);
  assert.equal(STAMP.test('20261222-020000'), false);
});

// ── Ticket 7.9: the measurement of the screens (R11, AD-23 "Pomiar ekranów") ─────────────────────────────────────────────────────────────────────────────────

const MEASURE_CONFIG = { devicesPath: '/accountaccess', devicesMarkers: { item: 'device-item', current: 'current-device', active: 'device-streaming' } };
const MARKERS = MEASURE_CONFIG.devicesMarkers;
// The fake devices page: a row per device, with the name of the device in its text (the result must never hold it).
const devicesPage = (rows, extra = '') => `<html><body><a data-uia="nav-home" href="/browse">Home</a><ul>${rows.map((row) => `<li data-uia="device-item${row.current ? ' current-device' : ''}"><span>${row.name}</span>${row.active ? '<span data-uia="device-streaming">now</span>' : ''}</li>`).join('')}</ul>${extra}</body></html>`;
const TWO_ROWS = [{ name: 'Jan TV', current: true, active: true }, { name: 'Salon Sypialnia', current: false, active: false }];
const measureHtml = (rows = TWO_ROWS, browse = fixture('browse.html')) => (url) => (new URL(url).pathname === MEASURE_CONFIG.devicesPath ? devicesPage(rows) : new URL(url).pathname === '/browse' && !jbv(url) ? browse : healthyHtml(url));
const goMeasure = (go, overrides = {}) => go({ config: MEASURE_CONFIG, ...overrides }, ['--measure']);

test('R11-N1: the measure plan has the devices step right after browse and its path in allowedPaths; the probe plan has neither; a probe run does not visit the path', async () => {
  const probe = loadProbePlan();
  const plan = buildMeasurePlan(probe, MEASURE_CONFIG);
  assert.deepEqual(plan.steps.map((step) => step.screen), ['browse', 'devices', 'modal', 'profiles', 'search', 'title']);
  assert.deepEqual(plan.steps[1], { screen: 'devices', path: '/accountaccess', file: 'devices.html' });
  assert.ok(plan.allowedPaths.includes('/accountaccess'));
  assert.equal(checkPlan(plan), null);
  // The plan of the probe is not changed and has no devices path.
  assert.ok(!probe.steps.some((step) => step.screen === 'devices' || step.path === '/accountaccess'));
  assert.ok(!probe.allowedPaths.includes('/accountaccess'));
  assert.ok(!loadProbePlan().allowedPaths.includes('/accountaccess'));
  // Negative: the run of the probe on a fake server that has the page does not navigate to it.
  await withRun(async ({ server, go }) => {
    server.state.htmlFor = measureHtml();
    const { code, result } = await go();
    assert.equal(code, 0, JSON.stringify(result));
    assert.ok(server.navigations().every((address) => address.pathname !== '/accountaccess'));
    assert.equal('measure' in result, false, 'no block measure without --measure');
  });
});

test('R11-N2: --measure reads the devices page only with the commands of the list (no Runtime, no Input), one navigation to it, numbers in the block and no name in the output', async () => {
  await withRun(async ({ server, root, launcher, tempRoot, go, outputs }) => {
    const browse = fixture('browse.html').replace('</body>', '<video src="x"></video></body>');
    server.state.htmlFor = measureHtml(TWO_ROWS, browse);
    const { code, result } = await goMeasure(go);
    assert.equal(code, 0, JSON.stringify(result));
    assert.equal(result.result, 'captured');
    assert.deepEqual(result.measure, { devicesPath: '/accountaccess', devicesKnown: true, devices: 2, activeDevices: 1, currentRows: 1, occupiesScreen: 'yes', billboardVideo: true, domOk: true });
    assert.deepEqual(result.counts, { planned: 6, captured: 5 });
    assert.deepEqual(result.screens.map((screen) => screen.screen), ['browse', 'modal', 'search', 'title', 'profiles']);
    assert.deepEqual(rawOf(result), ['browse.html', 'devices.html', 'modal.html', 'profiles.html', 'search.html', 'title.html']);
    assert.equal(readFileSync(join(result.dumpDir, 'devices.html'), 'utf8'), devicesPage(TWO_ROWS));
    assert.ok(server.methods().every((method) => ACCOUNT_READ_COMMANDS.includes(method)), server.methods().join());
    assert.ok(server.methods().every((method) => !method.startsWith('Runtime.') && !method.startsWith('Input.')));
    assert.equal(server.navigations().filter((address) => address.pathname === '/accountaccess').length, 1);
    assert.equal(server.navigations().findIndex((address) => address.pathname === '/accountaccess'), 1, 'right after browse');
    // R11: no name of a device in anything the tool prints.
    assert.equal(outputs.length, 1);
    assert.ok(!/Jan TV|Salon|Sypialnia/.test(outputs[0]), outputs[0]);
    assert.deepEqual(launcher.calls.killTree, [4242]);
    assert.deepEqual(readdirNames(tempRoot), []);
    assert.ok(existsSync(root));
  });
  // Negative: a devices page of the limit is could-not-run limit, saved as stop-devices.html, and the steps after it are not visited.
  await withRun(async ({ server, go }) => {
    server.state.htmlFor = (url) => (new URL(url).pathname === '/accountaccess' ? fixture('limit.html') : healthyHtml(url));
    const { code, result } = await goMeasure(go);
    assert.equal(code, 2);
    assert.equal(result.reason, 'limit');
    assert.deepEqual(rawOf(result), ['browse.html', 'stop-devices.html']);
    assert.equal(server.navigations().length, 2);
    assert.equal(result.measure.devicesKnown, false);
    assert.equal(result.measure.occupiesScreen, 'unknown');
    assert.equal(result.measure.domOk, false);
  });
});

test('R11-N3: occupiesScreen is yes only for the row of this session that is active, no only with proof, unknown otherwise (a row that is not active and no row that is gives unknown, not no)', () => {
  const rows = (...specs) => devicesPage(specs.map((spec, index) => ({ name: `d${index}`, current: spec.includes('c'), active: spec.includes('a') })));
  const occupies = (html) => occupiesScreen(devicesFacts(html, MARKERS));
  assert.equal(occupies(rows('ca', '')), 'yes');
  assert.equal(occupies(rows('ca')), 'yes');
  assert.equal(occupies(rows('c', 'a')), 'no');
  assert.equal(occupies(rows('c', 'a', 'a')), 'no');
  // unknown: no current row, two current rows, no row at all.
  assert.equal(occupies(rows('a', 'a')), 'unknown');
  assert.equal(occupies(rows('ca', 'ca')), 'unknown');
  assert.equal(occupies(rows('c', 'c', 'a')), 'unknown');
  assert.equal(occupies('<html><body><p>x</p></body></html>'), 'unknown');
  // Negative: a current row with no activity and no row with activity is unknown, never no.
  assert.equal(occupies(rows('c')), 'unknown');
  assert.equal(occupies(rows('c', '')), 'unknown');
  // A long row is read to its end: the marker of activity far in the row still counts (no cut, so no false no).
  const longRow = devicesPage([{ name: 'd0', current: true, active: false }]).replace('</li>', `<div>${'x'.repeat(30000)}</div><span data-uia="device-streaming"></span></li>`);
  assert.equal(occupies(longRow), 'yes');
  assert.deepEqual(devicesFacts(rows('ca', 'a', ''), MARKERS), { known: true, devices: 3, activeDevices: 2, currentRows: 1, currentActive: true });
  assert.deepEqual(devicesFacts('<html></html>', MARKERS), { known: false, devices: 0, activeDevices: 0, currentRows: 0, currentActive: false });
  // A marker in a comment, a script or a template is not on the page.
  const inert = '<html><body><!-- <li data-uia="device-item"> --><script>var a = \'<li data-uia="device-item">\';</script><template><li data-uia="device-item"></li></template></body></html>';
  assert.equal(devicesFacts(inert, MARKERS).known, false);
  // The rows do not need the text of the page: the facts have only numbers and booleans.
  assert.ok(Object.values(devicesFacts(rows('ca', ''), MARKERS)).every((value) => typeof value === 'number' || typeof value === 'boolean'));
});

test('R11-N4: a devices page with no row is error devices-page-unknown, saved as unexpected-devices.html, with the other screens captured', async () => {
  await withRun(async ({ server, go }) => {
    const unknown = '<html><body><a data-uia="nav-home" href="/browse">Home</a><h1>Account</h1><p>Jan Kowalski, plan Premium</p></body></html>';
    server.state.htmlFor = (url) => (new URL(url).pathname === '/accountaccess' ? unknown : healthyHtml(url));
    const { code, result, outputs } = await goMeasure(go);
    assert.equal(code, 1, JSON.stringify(result));
    assert.equal(result.result, 'error');
    assert.equal(result.reason, 'devices-page-unknown');
    assert.deepEqual(rawOf(result), ['browse.html', 'modal.html', 'profiles.html', 'search.html', 'title.html', 'unexpected-devices.html']);
    assert.equal(readFileSync(join(result.dumpDir, 'unexpected-devices.html'), 'utf8'), unknown);
    assert.equal(result.measure.devicesKnown, false);
    assert.equal(result.measure.occupiesScreen, 'unknown');
    assert.equal(result.measure.domOk, true);
    assert.ok(!/Kowalski|Premium/.test(outputs[0]));
  });
  // Negative: a step that ends the run early keeps its own reason (the profile gate is not the expected page).
  await withRun(async ({ server, go }) => {
    server.state.htmlFor = (url) => (new URL(url).pathname === '/accountaccess' ? '<html><body></body></html>' : new URL(url).pathname === '/ProfilesGate' ? fixture('browse.html') : healthyHtml(url));
    const { result } = await goMeasure(go);
    assert.equal(result.reason, 'unexpected-screen');
  });
});

test('R11-N5: billboardVideo is true for a video element on /browse and false for none, or for one only in a comment, a script or a template', () => {
  assert.equal(billboardVideo('<html><body><div><VIDEO src="a"></VIDEO></div></body></html>'), true);
  assert.equal(billboardVideo('<html><body><video></video></body></html>'), true);
  assert.equal(billboardVideo(fixture('browse.html')), false);
  assert.equal(billboardVideo('<html><body><!-- <video src="a"> --></body></html>'), false);
  assert.equal(billboardVideo('<html><body><script>var v = "<video src=a>";</script></body></html>'), false);
  assert.equal(billboardVideo('<html><body><template><video></video></template></body></html>'), false);
  assert.equal(billboardVideo('<html><body><videos-x></videos-x></body></html>'), false);
});

test('R11-N6: a config that is not valid is error bad-config before Edge starts; the config of the repo is valid', async () => {
  assert.equal(checkMeasureConfig(readMeasureConfig()), null);
  const repoConfig = readMeasureConfig();
  assert.equal(repoConfig.devicesPath, '/manageaccountaccess');
  assert.equal(repoConfig.allowLocked, false);
  const bad = [
    { devicesMarkers: MARKERS },
    { ...MEASURE_CONFIG, devicesPath: '/account*' },
    { ...MEASURE_CONFIG, devicesPath: '/watch' },
    { ...MEASURE_CONFIG, devicesPath: '/watch/80100172' },
    { ...MEASURE_CONFIG, devicesPath: 'accountaccess' },
    { ...MEASURE_CONFIG, devicesPath: '/a?b=1' },
    { ...MEASURE_CONFIG, devicesPath: 7 },
    { devicesPath: '/accountaccess' },
    { ...MEASURE_CONFIG, devicesMarkers: { ...MARKERS, item: '' } },
    { ...MEASURE_CONFIG, devicesMarkers: { ...MARKERS, current: 'cur"rent' } },
    { ...MEASURE_CONFIG, devicesMarkers: { ...MARKERS, active: 'two words' } },
    { ...MEASURE_CONFIG, devicesMarkers: { item: 'device-item', current: 'current-device' } },
    { ...MEASURE_CONFIG, devicesMarkers: { item: 'device-item', current: 'current-device', active: 'device-item' } },
    { ...MEASURE_CONFIG, devicesMarkers: { item: 'same', current: 'same', active: 'same' } },
    null,
    [],
  ];
  for (const config of bad) {
    assert.notEqual(checkMeasureConfig(config), null, JSON.stringify(config));
    await withRun(async ({ launcher, root, go }) => {
      const { code, result } = await goMeasure(go, { config });
      assert.equal(code, 1);
      assert.equal(result.result, 'error');
      assert.equal(result.reason, 'bad-config');
      assert.equal(launcher.calls.spawn.length, 0, 'Edge did not start');
      assert.equal(existsSync(root), false, 'no dump folder');
    });
  }
  assert.equal(checkMeasureConfig({ ...MEASURE_CONFIG, devicesPath: '/pl/accountaccess' }), null);
});

test('R11-N6 (BUG-06): a valid config with a UTF-8 BOM reads as the same value as without the BOM', () => {
  const dir = mkdtempSync(join(tmpdir(), 'drift-probe-bom-'));
  try {
    const plain = join(dir, 'plain.json');
    const bom = join(dir, 'bom.json');
    writeFileSync(plain, JSON.stringify(MEASURE_CONFIG), 'utf8');
    writeFileSync(bom, `\uFEFF${JSON.stringify(MEASURE_CONFIG)}`, 'utf8');
    assert.deepEqual([...readFileSync(bom).subarray(0, 3)], [0xef, 0xbb, 0xbf]);
    assert.deepEqual(readMeasureConfig(bom), readMeasureConfig(plain));
    assert.equal(checkMeasureConfig(readMeasureConfig(bom)), null);
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('R11-N6 (BUG-06): a config with a BOM and text that is not JSON still throws (negative)', () => {
  const dir = mkdtempSync(join(tmpdir(), 'drift-probe-bom-'));
  try {
    const bom = join(dir, 'bom.json');
    writeFileSync(bom, '\uFEFF{ not json', 'utf8');
    assert.throws(() => readMeasureConfig(bom), SyntaxError);
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('R11-N7: --measure outside the live-run script is code 2 not-under-runner (the argument is accepted); --measure with another argument is bad-arguments, code 1', async () => {
  const env = { ...process.env };
  delete env.MS_FOREGROUND_LOCK_OWNER;
  const run = spawnSync(process.execPath, [join(TOOLS, 'drift-probe-capture.mjs'), '--measure'], { env, encoding: 'utf8', windowsHide: true });
  assert.equal(run.status, 2, run.stderr);
  const result = JSON.parse(run.stdout.trim());
  assert.equal(result.result, 'could-not-run');
  assert.equal(result.reason, 'not-under-runner');
  assert.equal(spawnSync(process.execPath, [join(TOOLS, 'drift-probe-capture.mjs'), '--measure', '--foo'], { env, encoding: 'utf8', windowsHide: true }).status, 1);
  await withRun(async ({ go }) => {
    const { code, result: bad } = await go({ config: MEASURE_CONFIG }, ['--measure', '--foo']);
    assert.equal(code, 1);
    assert.equal(bad.reason, 'bad-arguments');
  });
});

// ── The profile gate (AD-19, AD-23 "Brama profili"; backlog-65) ─────────────
// A run with a click takes the client from a fresh instance of `cdp.mjs` (`open`): the right to the click is a state of the module. The name
// and the id of the profile are written by hand and stand in the gate, in its tree, in the errors of the server and in a path: nothing the
// tool prints may hold them.

const PRIVATE_NAME = 'Jan Testowy';
const PRIVATE_ID = 'ZZQ9X8W7';
const GATE_HTML = fixture('profiles.html').replaceAll('profile-selector+tile-', `profile-selector+tile-${PRIVATE_ID}`).replaceAll('Profil 1', PRIVATE_NAME).replace('</body>', `<p>${PRIVATE_NAME}</p></body>`);
const TILE_IDS = [10, 11, 12, 13];
const ADD_ID = 14;
const element = (id, name, attributes = {}, children = []) => ({ nodeId: id, backendNodeId: id, nodeType: 1, nodeName: name.toUpperCase(), attributes: Object.entries(attributes).flat(), children });
function gateDocument(documentURL) {
  const tiles = TILE_IDS.map((id, index) => element(id, 'button', { 'data-uia': `profile-selector+tile-${PRIVATE_ID}${index}`, 'aria-label': PRIVATE_NAME }));
  const selector = element(5, 'div', { 'data-uia': 'profile-selector' }, [...tiles, element(ADD_ID, 'button', { 'data-uia': 'profile-selector+add' })]);
  return { nodeId: 1, backendNodeId: 1, nodeType: 9, nodeName: '#document', documentURL, children: [element(2, 'html', {}, [element(3, 'body', {}, [element(4, 'div', { 'data-uia': 'profile-gate-screen' }, [selector])])])] };
}
function tileQuads(backendNodeId) {
  const x = 100 + 50 * TILE_IDS.indexOf(backendNodeId);
  return [[x, 100, x + 40, 100, x + 40, 140, x, 140]];
}

let instance = 0;
const freshOpen = async () => (await import(`./cdp.mjs?click=${++instance}`)).openServiceProfile;
const GATE_LIMITS = { screen: 1200, poll: 10, call: 5000, gate: 30 };
const goGate = async (go, overrides = {}, argv = undefined) => go({ open: await freshOpen(), limits: GATE_LIMITS, ...overrides }, argv);

// The gate on `/browse` until the click, then the healthy pages; `after(url, read)` is the page of `/browse` after the click.
const gateThen = (server, after = () => fixture('browse.html')) => (url, read) => {
  if (new URL(url).pathname !== '/browse' || jbv(url)) return healthyHtml(url);
  return server.state.clicks === 0 ? GATE_HTML : after(url, read);
};
const inputsOf = (server) => server.received.filter((command) => command.method.startsWith('Input.'));
const SCREEN_FILES = JSON.parse(readFileSync(SCREENS_JSON, 'utf8')).map((entry) => entry.file).concat('devices.html');
// REQ-10: no file with the name of another screen holds the gate.
function assertNoGateUnderScreenName(result) {
  for (const name of rawOf(result).filter((file) => SCREEN_FILES.includes(file) && file !== 'profiles.html')) {
    assert.equal(screenMarkers(readFileSync(join(result.dumpDir, name), 'utf8')).gate, false, `${name} holds the gate`);
  }
}
// REQ-13: no name, no id and no `data-uia` of a tile in what the tool prints.
function assertPrivate(text) {
  for (const secret of [PRIVATE_NAME, PRIVATE_ID, 'Testowy', 'profile-selector']) assert.ok(!text.toLowerCase().includes(secret.toLowerCase()), text);
}
function assertGateError(done, word, clicks) {
  const { code, result, outputs } = done;
  assert.equal(code, 1, JSON.stringify(result));
  assert.equal(result.result, 'error');
  assert.equal(result.reason, 'profile-gate', JSON.stringify(result));
  assert.ok(result.detail.startsWith(`${word}; clicks ${clicks}`), result.detail);
  assert.equal(result.gate.word, word);
  assert.equal(result.gate.clicks, clicks);
  assertNoGateUnderScreenName(result);
  assertPrivate(outputs.at(-1));
}

test('gate REQ-01, REQ-02, REQ-09: a gate on browse gets one click and the run is captured: profiles.html is the gate, no /ProfilesGate, 5 of 5', async (context) => {
  const stderr = [];
  context.mock.method(console, 'error', (...parts) => stderr.push(parts.join(' ')));
  await withRun(async ({ server, launcher, tempRoot, go }) => {
    server.state.htmlFor = gateThen(server);
    const { code, result, outputs } = await goGate(go);
    assert.equal(code, 0, JSON.stringify(result));
    assert.equal(result.result, 'captured');
    assert.deepEqual(result.gate, { seen: true, clicks: 1, word: null });
    assert.deepEqual(result.counts, { planned: 5, captured: 5 });
    assert.equal(result.browseCaptured, true);
    assert.deepEqual(result.screens.map((screen) => screen.screen), ['profiles', 'browse', 'modal', 'search', 'title']);
    assert.equal(readFileSync(join(result.dumpDir, 'profiles.html'), 'utf8'), GATE_HTML);
    assert.equal(readFileSync(join(result.dumpDir, 'browse.html'), 'utf8'), fixture('browse.html'));
    assert.deepEqual(rawOf(result), ['browse.html', 'modal.html', 'profiles.html', 'search.html', 'title.html']);
    assert.ok(server.navigations().every((address) => address.pathname !== '/ProfilesGate'), 'the gate is not opened again');
    assert.equal(server.navigations().length, 4, 'the browse step goes on with no new navigation');
    assert.deepEqual(inputsOf(server).map((command) => command.params.type), ['mousePressed', 'mouseReleased']);
    const click = ['DOM.getContentQuads', 'DOM.getNodeForLocation', 'Input.dispatchMouseEvent'];
    assert.ok(server.methods().every((method) => ACCOUNT_READ_COMMANDS.includes(method) || click.includes(method)), server.methods().join());
    assertPrivate(outputs[0]);
    assertPrivate(stderr.join('\n'));
    assert.deepEqual(launcher.calls.killTree, [4242]);
    assert.deepEqual(readdirNames(tempRoot), []);
  });
});

test('gate REQ-01: the click waits for the time of the gate since the load event; with no load event there is no click and the error is no-target', async () => {
  assert.equal(LIMITS_MS.gate, GATE_CLICK_MS);
  await withRun(async ({ server, go }) => {
    server.state.htmlFor = gateThen(server);
    server.state.loadDelayMs = 60;
    const { code, result } = await goGate(go, { plan: probeSteps('browse.html'), limits: { ...GATE_LIMITS, gate: 700 } });
    assert.equal(code, 0, JSON.stringify(result));
    // The first read of the method, not the mouse: the method waits 500 ms itself, so the mouse would hide a missing wait.
    assert.ok(server.state.gateReadAt - server.state.loadedAt >= 695, `${server.state.gateReadAt - server.state.loadedAt} ms`);
    // A plan with no step `profiles` writes the file only.
    assert.deepEqual(rawOf(result), ['browse.html', 'profiles.html']);
    assert.deepEqual(result.screens.map((screen) => screen.screen), ['browse']);
  });
  await withRun(async ({ server, go }) => {
    server.state.htmlFor = gateThen(server);
    server.state.sendLoad = false;
    const done = await goGate(go, { limits: { ...GATE_LIMITS, screen: 200 } });
    assertGateError(done, 'no-target', 0);
    assert.equal(done.result.gate.seen, true);
    assert.equal(server.state.gateReadAt, null, 'the method is not called');
    assert.deepEqual(inputsOf(server), []);
    assert.equal(done.result.browseCaptured, false);
  });
});

test('gate REQ-01 (AD-23, "ustalona strona"): a gate that never gives two equal reads gets no click and is no-target', async () => {
  await withRun(async ({ server, go }) => {
    server.state.htmlFor = (_url, read) => `${GATE_HTML}<!-- read ${read} -->`;
    const done = await goGate(go, { limits: { ...GATE_LIMITS, screen: 200 } });
    assertGateError(done, 'no-target', 0);
    assert.match(done.result.detail, /the gate did not settle/);
    assert.equal(done.result.gate.seen, true);
    assert.equal(done.result.screens[0].settled, false);
    assert.equal(server.state.gateReadAt, null, 'the method is not called');
    assert.deepEqual(inputsOf(server), []);
    assert.deepEqual(rawOf(done.result), ['profiles.html']);
  });
});

test('gate REQ-08: a connection that closes after the click ends the wait at once and is other-page, never still-gate of an older read', async () => {
  await withRun(async ({ server, go }) => {
    server.state.htmlFor = gateThen(server, () => GATE_HTML);
    server.state.onInput = (command) => {
      if (command.params.type === 'mouseReleased') setTimeout(() => server.dropSockets(), 100);
    };
    const started = Date.now();
    const done = await goGate(go, { limits: { ...GATE_LIMITS, screen: 60_000 } });
    assertGateError(done, 'other-page', 1);
    assert.equal(done.result.detail, 'other-page; clicks 1; the connection to Edge closed after the click');
    assert.ok(Date.now() - started < 30_000, 'the run does not wait for the time of the screen');
  });
});

test('gate REQ-03, REQ-09: with no gate on browse there is no input, also with a gate on /ProfilesGate', async () => {
  await withRun(async ({ server, go }) => {
    const { code, result } = await goGate(go);
    assert.equal(code, 0, JSON.stringify(result));
    assert.deepEqual(result.gate, { seen: false, clicks: 0, word: null });
    assert.deepEqual(inputsOf(server), []);
    assert.equal(server.state.gateReadAt, null);
    assert.equal(server.navigations().at(-1).pathname, '/ProfilesGate');
  });
});

test('gate REQ-04, REQ-05: a gate with no target or with something over the tile is no-target or moved with no input; the gate is saved as profiles.html only', async () => {
  const cases = [
    ['no-target', /point 1/, (state) => (state.gateAddress = 'https://www.netflix.com/title/1')],
    ['no-target', /point 4/, (state) => (state.quads = () => [])],
    ['no-target', /could not be read/, (state) => (state.failIf = (command) => command.method === 'DOM.getContentQuads')],
    ['moved', /point 5/, (state) => (state.hit = ADD_ID)],
  ];
  for (const [word, point, change] of cases) {
    await withRun(async ({ server, go }) => {
      server.state.htmlFor = gateThen(server);
      change(server.state);
      const done = await goGate(go);
      assertGateError(done, word, 0);
      assert.match(done.result.detail, point);
      assert.deepEqual(inputsOf(server), []);
      assert.deepEqual(rawOf(done.result), ['profiles.html']);
      assert.equal(done.result.browseCaptured, false);
      assert.deepEqual(done.result.counts, { planned: 5, captured: 1 });
      assert.equal(server.navigations().length, 1);
    });
  }
});

test('gate REQ-06, REQ-16: a mouse command that fails is click-failed with one click and no second try', async () => {
  await withRun(async ({ server, go }) => {
    server.state.htmlFor = gateThen(server);
    server.state.failIf = (command) => command.method === 'Input.dispatchMouseEvent' && command.params.type === 'mouseReleased';
    const done = await goGate(go);
    assertGateError(done, 'click-failed', 1);
    assert.equal(inputsOf(server).length, 2);
    assert.deepEqual(rawOf(done.result), ['profiles.html']);
  });
});

test('gate REQ-06: a gate that stays after the click is still-gate with one click; a gate that stands for a while does not end the wait', async () => {
  await withRun(async ({ server, go }) => {
    server.state.htmlFor = gateThen(server, () => GATE_HTML);
    const done = await goGate(go, { limits: { ...GATE_LIMITS, screen: 150 } });
    assertGateError(done, 'still-gate', 1);
    assert.equal(done.result.detail, 'still-gate; clicks 1; the page is saved as unexpected-browse.html');
    assert.equal(inputsOf(server).length, 2, 'no second click');
    assert.deepEqual(rawOf(done.result), ['profiles.html', 'unexpected-browse.html']);
    assert.equal(server.navigations().length, 1);
  });
  await withRun(async ({ server, go }) => {
    let reads = 0;
    server.state.htmlFor = gateThen(server, () => (reads++ < 5 ? GATE_HTML : fixture('browse.html')));
    const { code, result } = await goGate(go, { plan: probeSteps('browse.html') });
    assert.equal(code, 0, JSON.stringify(result));
    assert.equal(result.screens[0].settled, true);
    assert.equal(readFileSync(join(result.dumpDir, 'browse.html'), 'utf8'), fixture('browse.html'));
  });
});

test('gate REQ-07: a gate that comes back on a later step is gate-again with no new click, with and without a gate on browse', async () => {
  const gateOn = { modal: (url) => jbv(url), search: (url) => new URL(url).pathname === '/search', title: (url) => new URL(url).pathname.startsWith('/title/'), devices: (url) => new URL(url).pathname === '/accountaccess' };
  for (const [screen, matches] of Object.entries(gateOn)) {
    for (const clicked of [false, true]) {
      await withRun(async ({ server, go }) => {
        const browse = clicked ? gateThen(server) : measureHtml();
        server.state.htmlFor = (url, read) => (matches(url) ? GATE_HTML : browse(url, read));
        const done = await goGate(go, screen === 'devices' ? { config: MEASURE_CONFIG } : {}, screen === 'devices' ? ['--measure'] : undefined);
        assertGateError(done, 'gate-again', clicked ? 1 : 0);
        assert.equal(done.result.gate.seen, clicked);
        assert.match(done.result.detail, new RegExp(`screen ${screen}\\b.*unexpected-${screen}\\.html`));
        assert.ok(rawOf(done.result).includes(`unexpected-${screen}.html`));
        assert.equal(inputsOf(server).length, clicked ? 2 : 0);
      });
    }
  }
});

test('gate REQ-08: after the click a PIN screen, an unknown page, another address or a browse screen that does not settle is other-page, with one click and no text', async () => {
  const pin = '<html><body><div data-uia="pin-entry"><input type="tel"></div></body></html>';
  const cases = [
    ['pin', (server) => (server.state.htmlFor = gateThen(server, () => pin)), /not the expected screen/],
    ['unknown', (server) => (server.state.htmlFor = gateThen(server, () => '<html><body><p>Hello</p></body></html>')), /not the expected screen/],
    ['not /browse', (server) => ((server.state.htmlFor = gateThen(server)), (server.state.documentAddress = () => (server.state.clicks === 0 ? null : 'https://www.netflix.com/ProfilesGate'))), /not the expected screen/],
    ['not settled', (server) => (server.state.htmlFor = gateThen(server, (_url, read) => `${fixture('browse.html')}<!-- read ${read} -->`)), /did not settle/],
  ];
  for (const [name, arrange, said] of cases) {
    await withRun(async ({ server, go }) => {
      arrange(server);
      const done = await goGate(go, { limits: { ...GATE_LIMITS, screen: 150 } });
      assertGateError(done, 'other-page', 1);
      assert.match(done.result.detail, said, name);
      assert.ok(rawOf(done.result).includes('unexpected-browse.html'), name);
      assert.equal(inputsOf(server).length, 2, name);
      assert.ok(server.methods().every((method) => method !== 'Input.insertText' && method !== 'Input.dispatchKeyEvent'), name);
      assert.equal(server.navigations().length, 1, name);
    });
  }
  // A read that fails while the document changes does not end the run; no read at all until the deadline is other-page.
  await withRun(async ({ server, go }) => {
    let failures = 0;
    server.state.htmlFor = gateThen(server);
    server.state.failIf = (command) => command.method === 'DOM.getOuterHTML' && server.state.clicks === 1 && failures++ < 3;
    const { code, result } = await goGate(go);
    assert.equal(code, 0, JSON.stringify(result));
    assert.ok(failures >= 3);
  });
  await withRun(async ({ server, go }) => {
    server.state.htmlFor = gateThen(server);
    server.state.failIf = (command) => command.method === 'DOM.getOuterHTML' && server.state.clicks === 1;
    const done = await goGate(go, { limits: { ...GATE_LIMITS, screen: 150 } });
    assertGateError(done, 'other-page', 1);
    assert.deepEqual(rawOf(done.result), ['profiles.html']);
  });
});

test('gate REQ-08: a limit, an account in use and a login page after the click keep their own result, with one click and no word', async () => {
  const cases = [
    ['limit', () => fixture('limit.html')],
    ['limit', () => readFileSync(SYNTHETIC, 'utf8')],
    ['no-session', () => fixture('login.html')],
  ];
  for (const [reason, after] of cases) {
    await withRun(async ({ server, go }) => {
      server.state.htmlFor = gateThen(server, after);
      const { code, result, outputs } = await goGate(go, { limits: { ...GATE_LIMITS, screen: 150 } });
      assert.equal(code, 2, JSON.stringify(result));
      assert.equal(result.result, 'could-not-run');
      assert.equal(result.reason, reason);
      assert.deepEqual(result.gate, { seen: true, clicks: 1, word: null });
      assert.deepEqual(rawOf(result), ['profiles.html', 'stop-browse.html']);
      assertPrivate(outputs[0]);
    });
  }
});

test('gate REQ-17: after the click an address outside the list is profile-gate left-paths with the path, never left-allowed-paths; the login is no-session', async () => {
  const navigate = (url) => (command, send) => {
    if (command.params.type === 'mouseReleased') send({ method: 'Page.frameNavigated', params: { frame: { id: 'F1', url } } });
  };
  const cases = [
    ['https://www.netflix.com/', '/'],
    ['https://www.netflix.com/account/abc123', '/account/<id>'],
    [`https://www.netflix.com/es-419/account/abc123?profile=${PRIVATE_ID}`, '/es-419/account/<id>'],
    [`https://www.netflix.com/profiles/${PRIVATE_ID}`, '/profiles/<id>'],
    ['https://www.netflix.com/a/abcdefghijklmnopqrstuvwxy', '/a/<id>'],
    ['https://www.netflix.com/pl', '/pl'],
    ['https://evil.test/login', '/login'],
    ['chrome-error://chromewebdata/', 'chrome-error:'],
  ];
  for (const [url, shown] of cases) {
    await withRun(async ({ server, launcher, tempRoot, go }) => {
      server.state.htmlFor = gateThen(server);
      server.state.onInput = navigate(url);
      const done = await goGate(go);
      assertGateError(done, 'left-paths', 1);
      assert.equal(done.result.detail, `left-paths; clicks 1; the page left its allowed paths: ${shown}`);
      assert.deepEqual(launcher.calls.killTree, [4242]);
      assert.deepEqual(readdirNames(tempRoot), []);
    });
  }
  await withRun(async ({ server, go }) => {
    server.state.htmlFor = gateThen(server);
    server.state.onInput = navigate('https://www.netflix.com/pl/login');
    const { code, result } = await goGate(go);
    assert.equal(code, 2, JSON.stringify(result));
    assert.equal(result.reason, 'no-session');
    assert.deepEqual(result.gate, { seen: true, clicks: 1, word: null });
  });
});

test('gate REQ-17: an address outside the list while the mouse is unanswered is the rule of the violation, not click-failed', async () => {
  const navigate = (url) => (command, send) => {
    if (command.params.type === 'mousePressed') send({ method: 'Page.frameNavigated', params: { frame: { id: 'F1', url } } });
  };
  await withRun(async ({ server, go }) => {
    server.state.htmlFor = gateThen(server);
    server.state.beforeInput = navigate('https://www.netflix.com/account/abc123');
    const done = await goGate(go);
    assertGateError(done, 'left-paths', 1);
    assert.equal(done.result.detail, 'left-paths; clicks 1; the page left its allowed paths: /account/<id>');
  });
  await withRun(async ({ server, go }) => {
    server.state.htmlFor = gateThen(server);
    server.state.beforeInput = navigate('https://www.netflix.com/pl/login');
    const { code, result } = await goGate(go);
    assert.equal(code, 2, JSON.stringify(result));
    assert.equal(result.reason, 'no-session');
    assert.deepEqual(result.gate, { seen: true, clicks: 1, word: null });
  });
});

test('gate REQ-03: a browse page of a member that also has a marker of the gate is not the gate: no input, unexpected-screen', async () => {
  await withRun(async ({ server, go }) => {
    const member = fixture('browse.html').replace('</body>', '<div data-uia="profile-selector"></div></body>');
    server.state.htmlFor = (url) => (new URL(url).pathname === '/browse' && !jbv(url) ? member : healthyHtml(url));
    const { code, result } = await goGate(go);
    assert.equal(code, 1, JSON.stringify(result));
    assert.equal(result.reason, 'unexpected-screen', JSON.stringify(result));
    assert.deepEqual(result.gate, { seen: false, clicks: 0, word: null });
    assert.deepEqual(rawOf(result), ['unexpected-browse.html']);
    assert.deepEqual(inputsOf(server), []);
  });
});

test('gate REQ-17: an address outside the list before the click or on a later step is left-allowed-paths as before', async () => {
  // Before the click: the page leaves while the run waits for the time of the gate (the client reports it once the dump of the gate is written).
  await withRun(async ({ server, root, go }) => {
    server.state.htmlFor = gateThen(server);
    const open = await freshOpen();
    const wandering = async (options) => {
      const session = await open(options);
      const cdp = new Proxy(session.cdp, {
        get(target, property) {
          if (property === 'violation') return existsSync(join(root, STAMP_OF_NOW, 'raw', 'profiles.html')) ? { url: 'https://www.netflix.com/account/abc123', message: 'left' } : target.violation;
          const value = Reflect.get(target, property, target);
          return typeof value === 'function' ? value.bind(target) : value;
        },
      });
      return { ...session, cdp };
    };
    const { result } = await go({ open: wandering, limits: GATE_LIMITS });
    assert.equal(result.reason, 'left-allowed-paths', JSON.stringify(result));
    assert.equal(result.detail, 'the page left its allowed paths: /account/<id>');
    assert.deepEqual(result.gate, { seen: true, clicks: 0, word: null });
    assert.equal(server.state.gateReadAt, null, 'the method is not called');
    assert.deepEqual(inputsOf(server), []);
  });
  // While the method reads the gate, before any mouse frame: the same rule, with no click.
  for (const [url, shown] of [['https://www.netflix.com/', '/'], ['https://www.netflix.com/account/abc123', '/account/<id>']]) {
    await withRun(async ({ server, go }) => {
      server.state.htmlFor = gateThen(server);
      server.state.beforeQuads = (_command, send) => send({ method: 'Page.frameNavigated', params: { frame: { id: 'F1', url } } });
      const { code, result } = await goGate(go);
      assert.equal(code, 1);
      assert.equal(result.reason, 'left-allowed-paths', JSON.stringify(result));
      assert.equal(result.detail, `the page left its allowed paths: ${shown}`);
      assert.deepEqual(result.gate, { seen: true, clicks: 0, word: null });
      assert.deepEqual(inputsOf(server), []);
    });
  }
  // After the browse screen: the rule of today.
  await withRun(async ({ server, go }) => {
    server.state.htmlFor = gateThen(server);
    server.state.frameUrl = (url) => (jbv(url) ? 'https://www.netflix.com/account/abc123' : url);
    const { code, result } = await goGate(go);
    assert.equal(code, 1);
    assert.equal(result.reason, 'left-allowed-paths');
    assert.deepEqual(result.gate, { seen: true, clicks: 1, word: null });
  });
});

test('gate REQ-02, REQ-11: --measure through the gate clicks once and finds the row of this session by its badge, with a model that has a space', async () => {
  const rows = `<li data-uia="device-item"><span data-uia="device-list+Smart TV+current-device-badge+ANNOUNCE">this</span></li><li data-uia="device-item"><span>other</span></li>`;
  await withRun(async ({ server, go }) => {
    const gate = gateThen(server);
    server.state.htmlFor = (url, read) => (new URL(url).pathname === '/accountaccess' ? `<html><body><a data-uia="nav-home" href="/browse">Home</a><ul>${rows}</ul></body></html>` : gate(url, read));
    const { code, result } = await goGate(go, { config: MEASURE_CONFIG }, ['--measure']);
    assert.equal(code, 0, JSON.stringify(result));
    assert.deepEqual(result.gate, { seen: true, clicks: 1, word: null });
    assert.equal(result.measure.currentRows, 1);
    assert.equal(result.measure.occupiesScreen, 'unknown');
    assert.equal(result.measure.domOk, true);
    assert.deepEqual(result.counts, { planned: 6, captured: 5 });
  });
});

test('gate REQ-11: the badge of the whole value marks the row of this session; the word of the config still does; a value that is not the badge does not', () => {
  const page = (badge) => `<html><body><ul><li data-uia="device-item"><i data-uia="${badge}"></i></li><li data-uia="device-item"></li></ul></body></html>`;
  for (const badge of ['device-list+Smart TV+current-device-badge+ANNOUNCE', 'device-list+Chrome+current-device-badge+ANNOUNCE', 'device-list+Telewizor w salonie (1)+current-device-badge+ANNOUNCE', 'current-device']) {
    assert.equal(devicesFacts(page(badge), MARKERS).currentRows, 1, badge);
  }
  for (const badge of ['device-list++current-device-badge+ANNOUNCE', 'device-list+TV+current-device-badge', 'device-list+TV+current-device-badge+ANNOUNCE+x', 'x device-list+TV+current-device-badge+ANNOUNCE', 'device-list+TV+other-badge+ANNOUNCE']) {
    assert.equal(devicesFacts(page(badge), MARKERS).currentRows, 0, badge);
  }
});

test('gate REQ-12: no row with the marker of activity is unknown, never no (a guard: green on the old code too)', () => {
  const html = '<html><body><ul><li data-uia="device-item current-device"></li><li data-uia="device-item"></li></ul></body></html>';
  assert.equal(occupiesScreen(devicesFacts(html, MARKERS)), 'unknown');
});

test('gate REQ-13: every result has the field gate, also a refusal, bad arguments, a bad plan and a bad config', async () => {
  const none = { seen: false, clicks: 0, word: null };
  await withRun(async ({ go }) => {
    for (const [overrides, argv] of [[{ facts: { ...GREEN, profileExists: false } }], [{}, ['--kiosk']], [{ plan: { steps: [], allowedPaths: [] } }], [{ config: null }, ['--measure']]]) {
      const { result } = await go(overrides, argv);
      assert.deepEqual(result.gate, none, result.reason);
    }
  });
});
