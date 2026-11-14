// Slow-Netflix probe (DW-164, AC 2 of ticket 12.1): makes Netflix slow for a `--smoke netflix` run, so a change of the driver
// or of the OK budget can be checked against a slow network from the repo and not only on a fast one. A second, raw CDP client
// attaches to the page of the kiosk on `--port` (the `cdpPort` of the `netflix` tile, 9224), pauses every request that matches
// `--pattern` (default `*://www.netflix.com/graphql*`; `--scripts`: every script instead) with `Fetch.enable`, and lets each one
// go after `--hold-ms` with `Fetch.continueRequest`. Every 250 ms it reads the state of the page with `Runtime.evaluate` and logs
// what changed. It reattaches when the browser restarts (each live run of check-smoke.ps1 starts its own), until `--seconds`.
//
// The account: nothing on it changes. The probe only delays requests and reads the page: no `Runtime.enable`, no input, no
// navigation, no click, no request body or header changed. The log has no titles, no addresses beyond the path with every run of
// 4 or more digits masked (`/watch/#`), and no account data. AD-1 limits the CDP methods of the host, not of a tool in `tools/`,
// so `Fetch.*` is allowed here; `Fetch.disable` runs on every attached page at the end, also after an error or Ctrl+C.
//
// AC 2 of 12.1: start the probe, then the check, in a second terminal, within a few seconds:
//   node tools/probe-slow-netflix.mjs --hold-ms 8000 --seconds 600
//   powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1
// In 12.1, with the probe this file ports (outside the repo), check-smoke.ps1 passed with every `/graphql` answer 8 s late
// (before 12.1: `navigationStuck`); read `paused` and `continued` in the summary line to see that a run held anything. The probe
// holds the page only while it runs, so stop it (Ctrl+C) or let `--seconds` run out before a run that has to be fast.
// Limits: it attaches once the page is on `/json/list`, so the first requests of a new browser go out before the hold, and
// `Fetch.enable` on the page session does not pause requests of dedicated or service workers.
//
// Arguments: --port <n> (9224), --pattern <url pattern> (repeatable; default `*://www.netflix.com/graphql*`), --scripts (every
// script instead of the patterns), --hold-ms <n> (8000), --seconds <n> (120), --out <file.jsonl> (default
// `%LOCALAPPDATA%\MediaStation\logs\slow-netflix-probe-<ts>.jsonl`, outside the repo). Output: one summary line of JSON on stdout.
// Exit code 0 when at least one request was held and let go after `--hold-ms`; 1 (with a line on stderr) on bad arguments,
// when no page was attached within `--seconds`, when `Fetch.enable` failed on every attached page, when no request matched
// the pattern, or when every paused request was released early (a detach, a navigation, `Fetch.disable` at the end).
import { appendFileSync, mkdirSync } from 'node:fs';
import { dirname, join } from 'node:path';

const DEFAULT_PATTERN = '*://www.netflix.com/graphql*';

function parseArguments(argv) {
  const options = { port: 9224, patterns: [], scripts: false, holdMs: 8000, seconds: 120, out: '' };
  for (let i = 0; i < argv.length; i++) {
    const name = argv[i];
    const value = () => {
      const next = argv[++i];
      if (next === undefined) throw new Error(`${name} needs a value`);
      return next;
    };
    const number = () => {
      const parsed = Number(value());
      if (!Number.isFinite(parsed) || parsed < 0) throw new Error(`${name} needs a number >= 0`);
      return parsed;
    };
    if (name === '--port') options.port = number();
    else if (name === '--pattern') options.patterns.push(value());
    else if (name === '--scripts') options.scripts = true;
    else if (name === '--hold-ms') options.holdMs = number();
    else if (name === '--seconds') options.seconds = number();
    else if (name === '--out') options.out = value();
    else throw new Error(`unknown argument ${name}`);
  }
  if (options.patterns.length === 0) options.patterns.push(DEFAULT_PATTERN);
  if (options.out === '') {
    const stamp = new Date().toISOString().replace(/[-:]/g, '').replace('T', '-').slice(0, 15);
    options.out = join(process.env.LOCALAPPDATA ?? '.', 'MediaStation', 'logs', `slow-netflix-probe-${stamp}.jsonl`);
  }
  return options;
}

let options;
try {
  options = parseArguments(process.argv.slice(2));
} catch (error) {
  console.error(`probe-slow-netflix: ${error.message}`);
  process.exit(1);
}

const sleep = (ms) => new Promise((done) => setTimeout(done, ms));
/** Every run of 4 or more digits in a path is an id (a title, an episode): masked. */
const mask = (path) => path.replace(/[0-9]{4,}/g, '#');
mkdirSync(dirname(options.out), { recursive: true });
const log = (entry) => appendFileSync(options.out, JSON.stringify({ t: new Date().toISOString(), ...entry }) + '\n');

// Read-only: the shape of the page, never its text. Paths are masked inside the page too.
const STATE = `(() => {
  const d = document;
  const uia = (e) => e ? (e.getAttribute('data-uia') || '').replace(/[0-9]{4,}/g, '#') : null;
  const cards = Array.from(d.querySelectorAll('a[data-uia$="-card"]'));
  const ring = Array.from(d.querySelectorAll('*')).filter((e) => ((e.style && e.style.boxShadow) || '').includes('rgb(15, 16, 18)'));
  return JSON.stringify({
    path: location.pathname.replace(/[0-9]{4,}/g, '#'), search: location.search ? 'yes' : '', ready: d.readyState, vis: d.visibilityState,
    rows: d.querySelectorAll('[data-uia^="carousel-row-section"]').length, cards: cards.length,
    modal: !!d.querySelector('[data-uia="modal-motion-container-DETAIL_MODAL"]'),
    gate: !!d.querySelector('[data-uia="profile-gate-screen"], [data-uia="profile-selector"]'),
    video: d.querySelectorAll('video').length,
    active: d.activeElement ? { tag: d.activeElement.tagName.toLowerCase(), uia: uia(d.activeElement) } : null,
    ring: ring.map((e) => ({ tag: e.tagName.toLowerCase(), uia: uia(e) })),
  });
})()`;

/** The page of the kiosk: a Netflix page first, else the first page that is not DevTools. */
async function findPage() {
  try {
    const list = await (await fetch(`http://127.0.0.1:${options.port}/json/list`, { signal: AbortSignal.timeout(2000) })).json();
    const pages = list.filter((target) => target.type === 'page' && !String(target.url).startsWith('devtools://'));
    return (pages.find((target) => /netflix\.com/.test(target.url)) ?? pages[0])?.webSocketDebuggerUrl ?? null;
  } catch {
    return null;
  }
}

const until = Date.now() + options.seconds * 1000;
const summary = { out: options.out, port: options.port, holdMs: options.holdMs, attaches: 0, fetchEnableFailed: 0, paused: 0, continued: 0, minHeldMs: null, maxHeldMs: null };
const sessions = new Set();
let stopping = false;
process.on('SIGINT', () => {
  stopping = true;
});

/** One attach: Fetch on, the state every 250 ms, until the page goes away, the time runs out or Ctrl+C. */
async function attach(url) {
  const socket = new WebSocket(url);
  let nextId = 0;
  const pending = new Map();
  const call = (method, params = {}) =>
    new Promise((done) => {
      // AD-1 (DW-186): the probe never sends `Runtime.enable`; this stops a later edit from adding it.
      if (method === 'Runtime.enable') throw new Error('AD-1');
      if (socket.readyState !== WebSocket.OPEN) return done(null);
      const id = ++nextId;
      pending.set(id, done);
      socket.send(JSON.stringify({ id, method, params }));
      setTimeout(() => {
        if (pending.delete(id)) done(null);
      }, 2000);
    });
  socket.onmessage = (message) => {
    const data = JSON.parse(message.data);
    if (data.method === 'Fetch.requestPaused') {
      const { requestId, request } = data.params;
      // A URL that does not parse still goes on after the hold; only its path stays out of the log.
      let path = 'unparsed';
      try {
        path = mask(new URL(request.url).pathname);
      } catch {
        // `unparsed` stays.
      }
      const pausedAt = Date.now();
      summary.paused++;
      log({ ev: 'paused', path });
      setTimeout(async () => {
        const answer = await call('Fetch.continueRequest', { requestId });
        const heldMs = Date.now() - pausedAt;
        if (answer !== null && answer.error === undefined) {
          summary.continued++;
          summary.minHeldMs = summary.minHeldMs === null ? heldMs : Math.min(summary.minHeldMs, heldMs);
          summary.maxHeldMs = summary.maxHeldMs === null ? heldMs : Math.max(summary.maxHeldMs, heldMs);
        }
        // No answer: the page or the probe went away first, and `Fetch.disable` (or the closed page) let the request go.
        log({ ev: 'continued', path, heldMs, error: answer === null ? 'no answer: released by the detach' : (answer.error?.message ?? null) });
      }, options.holdMs);
      return;
    }
    if (data.id !== undefined && pending.has(data.id)) {
      const done = pending.get(data.id);
      pending.delete(data.id);
      done(data);
    }
  };
  const closed = new Promise((done) => {
    socket.onclose = done;
    socket.onerror = done;
  });
  await Promise.race([new Promise((done) => (socket.onopen = done)), closed, sleep(3000)]);
  if (socket.readyState !== WebSocket.OPEN) return;
  let alive = true;
  closed.then(() => (alive = false));
  const session = { call };
  sessions.add(session);
  summary.attaches++;
  try {
    const patterns = options.scripts ? [{ urlPattern: '*', resourceType: 'Script' }] : options.patterns.map((urlPattern) => ({ urlPattern }));
    const enabled = await call('Fetch.enable', { patterns });
    const fetchOn = enabled !== null && enabled.error === undefined;
    if (!fetchOn) summary.fetchEnableFailed++;
    log({ ev: 'attach', holdMs: options.holdMs, patterns: patterns.map((pattern) => pattern.resourceType ?? pattern.urlPattern), fetch: fetchOn, error: enabled?.error?.message ?? null });
    let last = '';
    while (alive && !stopping && Date.now() < until) {
      const answer = await call('Runtime.evaluate', { expression: STATE, returnByValue: true });
      const value = answer?.result?.result?.value;
      if (typeof value === 'string' && value !== last) {
        last = value;
        log({ ev: 'state', s: JSON.parse(value) });
      } else if (answer?.result?.exceptionDetails) log({ ev: 'exception', text: answer.result.exceptionDetails.text });
      await sleep(250);
    }
  } finally {
    // Requests still held go on with the disable; a closed page needs nothing.
    if (alive) await call('Fetch.disable');
    sessions.delete(session);
    log({ ev: 'detach' });
    try {
      socket.close();
    } catch {
      // Already closed.
    }
  }
}

try {
  while (!stopping && Date.now() < until) {
    const url = await findPage();
    if (url === null) {
      await sleep(200);
      continue;
    }
    await attach(url);
    await sleep(200);
  }
} finally {
  for (const session of sessions) await session.call('Fetch.disable');
  // The holds still running answer within --hold-ms; their result belongs to the summary.
  if (summary.paused > summary.continued) await sleep(Math.min(options.holdMs + 500, 30_000));
  console.log(JSON.stringify(summary));
}
// A run that held nothing did not make Netflix slow, so a check that passed beside it proves nothing (DW-164).
let failure = null;
if (summary.attaches === 0) failure = `no page on port ${options.port} within ${options.seconds} s`;
else if (summary.fetchEnableFailed === summary.attaches) failure = 'Fetch.enable failed on every attached page';
else if (summary.paused === 0) failure = 'no request matched the pattern, so nothing was held';
else if (summary.continued === 0) failure = 'no request was held for --hold-ms: each one was released by a detach, a navigation or Fetch.disable';
if (failure !== null) console.error(`probe-slow-netflix: ${failure}`);
process.exit(failure === null ? 0 : 1);
