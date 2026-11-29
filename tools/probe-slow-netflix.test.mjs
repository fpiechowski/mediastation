// Tests of `probe-slow-netflix.mjs` (DW-186, DW-213) on a stub of the browser: no Edge, no account, no network. `runProbe` takes its
// world in `deps`, so the order of the CDP calls, the sessions of workers, the restart of the browser and the exit codes run here.
//   node --test tools/probe-slow-netflix.test.mjs
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { spawnSync } from 'node:child_process';
import { mkdtempSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { fileURLToPath } from 'node:url';
import { join } from 'node:path';
import { DEFAULT_PATTERN, mask, parseArguments, runProbe } from './probe-slow-netflix.mjs';

const PAGE = { sessionId: 'SP', targetInfo: { type: 'page', targetId: 'TP' }, waitingForDebugger: true };
const WORKER = { sessionId: 'SW', targetInfo: { type: 'worker', targetId: 'TW' }, waitingForDebugger: true };
const STATE_JSON = JSON.stringify({ path: '/browse', ready: 'complete' });

// One browser connection: records every call, answers `{}` (or the state of a page for `Runtime.evaluate`), fails the methods in `fail`,
// and after the browser-level `Target.setAutoAttach` it announces `attach` (the targets that were there or that open) in order.
function fakeBrowser({ attach = [], fail = {}, targets = [] } = {}) {
  const calls = [];
  const listeners = new Map();
  let shut = () => {};
  const closed = new Promise((done) => {
    shut = done;
  });
  const cdp = {
    calls,
    closed,
    on: (method, fn) => listeners.set(method, [...(listeners.get(method) ?? []), fn]),
    emit: (method, params, sessionId) => (listeners.get(method) ?? []).forEach((fn) => fn(params, sessionId)),
    close: () => shut(),
    send: async (method, params = {}, options = {}) => {
      calls.push({ method, sessionId: options.sessionId ?? null, params });
      if (fail[method]) throw new Error(fail[method]);
      if (method === 'Target.setAutoAttach' && options.sessionId === undefined) {
        setTimeout(() => attach.forEach((entry) => cdp.emit('Target.attachedToTarget', entry)), 5);
      }
      if (method === 'Target.getTargets') return { targetInfos: targets };
      if (method === 'Runtime.evaluate') return { result: { value: STATE_JSON } };
      return {};
    },
    methods: () => calls.map((entry) => `${entry.method}@${entry.sessionId ?? '-'}`),
  };
  return cdp;
}

function world(browsers, { lock = null } = {}) {
  const log = [];
  const opened = [];
  const queue = [...browsers];
  return {
    log,
    opened,
    deps: {
      fetchJson: async () => ({ webSocketDebuggerUrl: 'ws://127.0.0.1:1/devtools/browser/x' }),
      openCdp: async () => {
        const next = queue.shift();
        if (!next) throw new Error('no browser left');
        opened.push(next);
        return next;
      },
      lockHolder: () => lock,
      log: (entry) => log.push(entry),
      settleMs: 0,
    },
  };
}

const options = (extra = {}) => ({ port: 9224, patterns: ['*://www.netflix.com/graphql*'], scripts: false, holdMs: 5, seconds: 0.5, out: 'unused', ...extra });
// Emits an event once the browser has been sent call (Method@session), so a test never depends on a fixed time on a slow machine.
function emitAfter(browser, call, method, params, sessionId) {
  const timer = setInterval(() => {
    if (browser.methods().includes(call)) {
      clearInterval(timer);
      browser.emit(method, params, sessionId);
    }
  }, 10);
  timer.unref();
}

const requestPaused = (requestId, url = 'https://www.netflix.com/graphql/12345678?x=1') => ({ requestId, request: { url } });

test('a new page: setAutoAttach, then Fetch.enable on its session, then runIfWaitingForDebugger, and only then its state', async () => {
  const browser = fakeBrowser({ attach: [PAGE] });
  const { deps, log } = world([browser]);
  emitAfter(browser, 'Fetch.enable@SP', 'Fetch.requestPaused', requestPaused('R1'), 'SP');
  const { summary, failure, exitCode } = await runProbe(options(), deps);
  const methods = browser.methods();
  assert.ok(methods.indexOf('Fetch.enable@SP') > methods.indexOf('Target.setAutoAttach@-'));
  assert.ok(methods.indexOf('Target.setAutoAttach@SP') > methods.indexOf('Fetch.enable@SP'));
  assert.ok(methods.indexOf('Runtime.runIfWaitingForDebugger@SP') > methods.indexOf('Target.setAutoAttach@SP'));
  assert.ok(methods.indexOf('Runtime.evaluate@SP') > methods.indexOf('Runtime.runIfWaitingForDebugger@SP'));
  assert.deepEqual(browser.calls.find((entry) => entry.method === 'Target.setAutoAttach').params, { autoAttach: true, waitForDebuggerOnStart: true, flatten: true });
  assert.deepEqual(browser.calls.find((entry) => entry.method === 'Fetch.enable').params, { patterns: [{ urlPattern: '*://www.netflix.com/graphql*' }] });
  assert.equal(methods.includes('Runtime.enable@SP'), false);
  assert.equal(exitCode, 0, failure ?? '');
  assert.equal(failure, null);
  assert.deepEqual({ attaches: summary.attaches, paused: summary.paused, continued: summary.continued, fetchEnableFailed: summary.fetchEnableFailed }, { attaches: 1, paused: 1, continued: 1, fetchEnableFailed: 0 });
  assert.deepEqual(summary.targets, { page: 1 });
  assert.ok(log.some((entry) => entry.ev === 'state' && entry.s.path === '/browse'));
  assert.ok(methods.includes('Fetch.disable@SP'), 'Fetch.disable at the end');
});

test('a worker: Fetch.enable and continueRequest on its own session, and no Runtime.evaluate on it', async () => {
  for (const type of ['worker', 'service_worker', 'shared_worker']) {
    const entry = { ...WORKER, targetInfo: { type, targetId: `T-${type}` } };
    const browser = fakeBrowser({ attach: [PAGE, entry] });
    const { deps, log } = world([browser]);
    emitAfter(browser, 'Fetch.enable@SW', 'Fetch.requestPaused', requestPaused('RW'), 'SW');
    const { summary, exitCode } = await runProbe(options(), deps);
    const methods = browser.methods();
    assert.ok(methods.includes('Fetch.enable@SW'), type);
    assert.ok(methods.includes('Fetch.continueRequest@SW'), `${type}: let go on the session of the worker`);
    assert.equal(methods.includes('Fetch.continueRequest@SP'), false, type);
    assert.equal(methods.some((name) => name.startsWith('Runtime.evaluate@SW')), false, type);
    assert.ok(methods.includes('Runtime.evaluate@SP'), type);
    assert.equal(summary.targets[type], 1);
    assert.equal(exitCode, 0, type);
    assert.ok(log.some((entry2) => entry2.ev === 'paused' && entry2.type === type));
  }
});

test('Fetch.enable fails: the count goes up, the target is resumed anyway, and a run with no good target is exit code 1', async () => {
  const browser = fakeBrowser({ attach: [PAGE], fail: { 'Fetch.enable': 'Fetch domain is not there' } });
  const { deps } = world([browser]);
  const { summary, failure, exitCode } = await runProbe(options({ seconds: 0.3 }), deps);
  assert.equal(summary.fetchEnableFailed, 1);
  assert.ok(browser.methods().includes('Runtime.runIfWaitingForDebugger@SP'));
  assert.match(failure, /Fetch\.enable failed on every attached target/);
  assert.equal(exitCode, 1);
});

test('a target that was there before: attached through getTargets when auto-attach did not deliver it, once', async () => {
  const browser = fakeBrowser({ attach: [], targets: [{ type: 'page', targetId: 'TP' }, { type: 'browser', targetId: 'TB' }, { type: 'other', targetId: 'TO' }] });
  const { deps } = world([browser]);
  await runProbe(options({ seconds: 0.2 }), deps);
  const attaches = browser.calls.filter((entry) => entry.method === 'Target.attachToTarget');
  assert.deepEqual(attaches.map((entry) => entry.params), [{ targetId: 'TP', flatten: true }]);
  const delivered = fakeBrowser({ attach: [PAGE], targets: [{ type: 'page', targetId: 'TP' }] });
  const slow = world([delivered]);
  slow.deps.settleMs = 40;
  await runProbe(options({ seconds: 0.3 }), slow.deps);
  assert.equal(delivered.methods().includes('Target.attachToTarget@-'), false, 'the target auto-attach delivered is not attached twice');
});

test('the browser restarts: the probe connects again through /json/version, and the counts add up', async () => {
  const first = fakeBrowser({ attach: [PAGE] });
  const second = fakeBrowser({ attach: [{ ...PAGE, sessionId: 'SP2', targetInfo: { type: 'page', targetId: 'TP2' } }] });
  const { deps, opened } = world([first, second]);
  let fetches = 0;
  const fetchJson = deps.fetchJson;
  deps.fetchJson = async (url) => {
    fetches++;
    assert.match(url, /\/json\/version$/);
    return fetchJson(url);
  };
  emitAfter(first, 'Fetch.enable@SP', 'Fetch.requestPaused', requestPaused('R1'), 'SP');
  setTimeout(() => first.close(), 200);
  emitAfter(second, 'Fetch.enable@SP2', 'Fetch.requestPaused', requestPaused('R2'), 'SP2');
  const { summary, exitCode } = await runProbe(options({ seconds: 1.1 }), deps);
  assert.equal(opened.length, 2);
  assert.ok(fetches >= 2);
  assert.equal(summary.attaches, 2);
  assert.equal(summary.paused, 2);
  assert.equal(summary.continued, 2);
  assert.equal(exitCode, 0);
  assert.ok(second.methods().includes('Fetch.enable@SP2'));
});

test('the browser is not there yet: the probe polls /json/version until it answers', async () => {
  const browser = fakeBrowser({ attach: [PAGE] });
  const { deps, opened } = world([browser]);
  let answers = 0;
  deps.fetchJson = async () => (++answers < 3 ? null : { webSocketDebuggerUrl: 'ws://x' });
  emitAfter(browser, 'Fetch.enable@SP', 'Fetch.requestPaused', requestPaused('R1'), 'SP');
  const { exitCode } = await runProbe(options({ seconds: 1 }), deps);
  assert.equal(opened.length, 1);
  assert.equal(exitCode, 0);
});

test('foreground.lock held: exit code 2, nothing fetched, nothing attached', async () => {
  for (const holder of ['4242', 'unreadable']) {
    const { deps, opened } = world([fakeBrowser({ attach: [PAGE] })], { lock: holder });
    let fetched = 0;
    deps.fetchJson = async () => {
      fetched++;
      return null;
    };
    const { summary, failure, exitCode } = await runProbe(options(), deps);
    assert.equal(exitCode, 2, holder);
    assert.match(failure, /foreground\.lock is held/);
    assert.equal(fetched, 0);
    assert.equal(opened.length, 0);
    assert.equal(summary.attaches, 0);
  }
});

test('exit code 1: no target, no request that matched, and every request released early', async () => {
  const none = await runProbe(options({ seconds: 0.3 }), world([fakeBrowser({ attach: [] })]).deps);
  assert.equal(none.exitCode, 1);
  assert.match(none.failure, /no target on port 9224/);
  const quiet = await runProbe(options({ seconds: 0.3 }), world([fakeBrowser({ attach: [PAGE] })]).deps);
  assert.equal(quiet.exitCode, 1);
  assert.match(quiet.failure, /no request matched the pattern/);
  const browser = fakeBrowser({ attach: [PAGE], fail: { 'Fetch.continueRequest': 'Invalid InterceptionId' } });
  emitAfter(browser, 'Fetch.enable@SP', 'Fetch.requestPaused', requestPaused('R1'), 'SP');
  const released = await runProbe(options({ seconds: 0.4 }), world([browser]).deps);
  assert.equal(released.exitCode, 1);
  assert.match(released.failure, /released by a detach/);
});

test('the log has the path with the digits masked and no query', async () => {
  const browser = fakeBrowser({ attach: [PAGE] });
  const { deps, log } = world([browser]);
  emitAfter(browser, 'Fetch.enable@SP', 'Fetch.requestPaused', requestPaused('R1', 'https://www.netflix.com/watch/81234567?trackId=999999'), 'SP');
  emitAfter(browser, 'Fetch.enable@SP', 'Fetch.requestPaused', requestPaused('R2', 'not a url'), 'SP');
  await runProbe(options(), deps);
  const paths = log.filter((entry) => entry.ev === 'paused').map((entry) => entry.path);
  assert.deepEqual(paths, ['/watch/#', 'unparsed']);
  assert.equal(JSON.stringify(log).includes('81234567'), false);
  assert.equal(mask('/a/12345/b/123'), '/a/#/b/123');
});

test('--scripts holds every script instead of the patterns', async () => {
  const browser = fakeBrowser({ attach: [PAGE] });
  await runProbe(options({ scripts: true, seconds: 0.2 }), world([browser]).deps);
  assert.deepEqual(browser.calls.find((entry) => entry.method === 'Fetch.enable').params, { patterns: [{ urlPattern: '*', resourceType: 'Script' }] });
});

test('parseArguments: the defaults, the repeatable pattern, and bad arguments', () => {
  const defaults = parseArguments([]);
  assert.deepEqual({ port: defaults.port, patterns: defaults.patterns, scripts: defaults.scripts, holdMs: defaults.holdMs, seconds: defaults.seconds }, { port: 9224, patterns: [DEFAULT_PATTERN], scripts: false, holdMs: 8000, seconds: 120 });
  assert.match(defaults.out, /slow-netflix-probe-\d{8}-\d{6}\.jsonl$/);
  const given = parseArguments(['--port', '9230', '--pattern', 'a', '--pattern', 'b', '--hold-ms', '0', '--seconds', '5', '--scripts', '--out', 'x.jsonl']);
  assert.deepEqual({ port: given.port, patterns: given.patterns, holdMs: given.holdMs, seconds: given.seconds, scripts: given.scripts, out: given.out }, { port: 9230, patterns: ['a', 'b'], holdMs: 0, seconds: 5, scripts: true, out: 'x.jsonl' });
  for (const bad of [['--port'], ['--port', 'x'], ['--hold-ms', '-1'], ['--nope']]) assert.throws(() => parseArguments(bad), Error, bad.join(' '));
});

test('a target that sends no requests of its own is not counted and only passes its children on', async () => {
  const tab = { sessionId: 'ST', targetInfo: { type: 'tab', targetId: 'TT' }, waitingForDebugger: true };
  const browser = fakeBrowser({ attach: [tab, PAGE] });
  const { summary } = await runProbe(options({ seconds: 0.3 }), world([browser]).deps);
  const methods = browser.methods();
  assert.equal(methods.includes('Fetch.enable@ST'), false);
  assert.ok(methods.includes('Target.setAutoAttach@ST'), 'its children attach');
  assert.ok(methods.includes('Runtime.runIfWaitingForDebugger@ST'), 'and it is not left waiting');
  assert.deepEqual(summary.targets, { page: 1 });
  assert.equal(summary.attaches, 1);
});

test('a target that both auto-attach and the fallback delivered is held once', async () => {
  const again = { ...PAGE, sessionId: 'SP2', waitingForDebugger: false };
  const browser = fakeBrowser({ attach: [PAGE, again] });
  const { summary } = await runProbe(options({ seconds: 0.3 }), world([browser]).deps);
  assert.equal(browser.methods().includes('Fetch.enable@SP2'), false);
  assert.equal(summary.attaches, 1);
});

test('a detach ends the polling of that session and the final Fetch.disable skips it', async () => {
  const browser = fakeBrowser({ attach: [PAGE] });
  const { deps, log } = world([browser]);
  let evaluatesAtDetach = -1;
  emitAfter(browser, 'Runtime.evaluate@SP', 'Target.detachedFromTarget', { sessionId: 'SP' });
  const timer = setInterval(() => {
    if (log.some((entry) => entry.ev === 'detach')) {
      evaluatesAtDetach = browser.calls.filter((entry) => entry.method === 'Runtime.evaluate').length;
      clearInterval(timer);
    }
  }, 5);
  timer.unref();
  await runProbe(options({ seconds: 0.8 }), deps);
  const evaluates = browser.calls.filter((entry) => entry.method === 'Runtime.evaluate').length;
  assert.ok(log.some((entry) => entry.ev === 'detach' && entry.type === 'page'));
  assert.ok(evaluatesAtDetach >= 1 && evaluates <= evaluatesAtDetach + 1, `evaluates ${evaluates}, at detach ${evaluatesAtDetach}`);
  assert.equal(browser.methods().includes('Fetch.disable@SP'), false);
});

test('Ctrl+C (shouldStop) ends the run at once, with Fetch.disable on the attached target', async () => {
  const browser = fakeBrowser({ attach: [PAGE] });
  const { deps } = world([browser]);
  deps.shouldStop = () => browser.methods().includes('Fetch.enable@SP');
  const started = Date.now();
  await runProbe(options({ seconds: 20 }), deps);
  assert.ok(Date.now() - started < 3000, 'did not run the 20 s out');
  assert.ok(browser.methods().includes('Fetch.disable@SP'));
});

test('a lock taken after the probe started is found at the next connection: exit code 2', async () => {
  const first = fakeBrowser({ attach: [PAGE] });
  const { deps } = world([first, fakeBrowser({ attach: [PAGE] })]);
  let reads = 0;
  deps.lockHolder = () => (++reads <= 2 ? null : '4242');
  setTimeout(() => first.close(), 150);
  const { summary, failure, exitCode } = await runProbe(options({ seconds: 3 }), deps);
  assert.equal(exitCode, 2);
  assert.match(failure, /foreground\.lock is held/);
  assert.equal(summary.attaches, 1);
});

test('as a script: a bad argument is exit code 1 with the reason, and a port nobody answers on is no target', () => {
  const script = fileURLToPath(new URL('./probe-slow-netflix.mjs', import.meta.url));
  const bad = spawnSync(process.execPath, [script, '--nope'], { encoding: 'utf8' });
  assert.equal(bad.status, 1);
  assert.match(bad.stderr, /unknown argument --nope/);
  const dir = mkdtempSync(join(tmpdir(), 'probe-slow-test-'));
  try {
    const out = join(dir, 'log.jsonl');
    const run = spawnSync(process.execPath, [script, '--port', '59999', '--seconds', '1', '--out', out], { encoding: 'utf8' });
    // 2 when a real foreground.lock is held on the machine running the test: it is a refusal, still not a silent 0.
    assert.ok(run.status === 1 || run.status === 2, `exit ${run.status}`);
    assert.match(run.stdout, /"attaches":0/);
    assert.match(run.stderr, /no target on port 59999|foreground\.lock is held/);
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});
