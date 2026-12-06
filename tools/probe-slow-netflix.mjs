// Slow-Netflix probe (DW-164, AC 2 of ticket 12.1; attach rewritten for DW-186 in ticket 13.12): makes Netflix slow for a
// `--smoke netflix` run, so a change of the driver or of the OK budget can be checked against a slow network from the repo and not
// only on a fast one. A raw CDP client (`Cdp` of `cdp.mjs`, DW-213) attaches to the BROWSER of the kiosk on `--port`
// (the `cdpPort` of the `netflix` tile, 9224) through `/json/version`, and sets `Target.setAutoAttach` with `flatten` and
// `waitForDebuggerOnStart`. Every target it attaches to (pages, iframes, dedicated, service and shared workers) gets `Fetch.enable`
// with the patterns BEFORE it runs (`Runtime.runIfWaitingForDebugger` comes after), so the first requests of a new page are held
// too. Each request that matches `--pattern` (default `*://www.netflix.com/graphql*`; `--scripts`: every script instead) is held
// for `--hold-ms` and let go with `Fetch.continueRequest` on the session it came from. Pages are read every 250 ms with
// `Runtime.evaluate` (state only; workers never get an evaluate) and what changed is logged. When the browser restarts (each live
// run of check-smoke.ps1 starts its own) it reconnects through `/json/version`, until `--seconds`.
//
// The account: nothing on it changes. The probe only delays requests and reads the page: no `Runtime.enable`, no input, no
// navigation, no click, no request body or header changed. The log has no titles, no addresses beyond the path with every run of
// 4 or more digits masked (`/watch/#`), and no account data. AD-1 limits the CDP methods of the host, not of a tool in `tools/`,
// so `Fetch.*` is allowed here; `Fetch.disable` runs on every attached session at the end, also after an error or Ctrl+C.
//
// AC 2 of 12.1: start the probe, then the check, in a second terminal, within a few seconds:
//   node tools/probe-slow-netflix.mjs --hold-ms 8000 --seconds 600
//   powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1
// In 12.1, with the probe this file ports (outside the repo), check-smoke.ps1 passed with every `/graphql` answer 8 s late
// (before 12.1: `navigationStuck`); read `paused` and `continued` in the summary line to see that a run held anything. The probe
// holds the page only while it runs, so stop it (Ctrl+C) or let `--seconds` run out before a run that has to be fast.
//
// Not proven yet (13.12 ran with live checks off, by the user's decision of 2026-11-29; the first live run belongs to the batch
// acceptance on UM760): (1) that browser-level auto-attach reaches the targets that exist before the probe starts (the probe asks
// `Target.getTargets` after 300 ms and attaches to the ones it did not get); (2) that the default pattern still matches the requests
// of today's Netflix: look for the paths with
//   node tools/probe-slow-netflix.mjs --pattern "*://www.netflix.com/*" --hold-ms 0 --seconds 60
// (`--hold-ms 0` logs every path and holds nothing) and put the one that carries the page data in the default; (3) that a held
// request of a worker is let go on its own session. Limit: a target that exists before the probe starts has already sent its first
// requests, so those go out before the hold.
//
// Arguments: --port <n> (9224), --pattern <url pattern> (repeatable; default `*://www.netflix.com/graphql*`), --scripts (every
// script instead of the patterns), --hold-ms <n> (8000), --seconds <n> (120), --out <file.jsonl> (default
// `%LOCALAPPDATA%\MediaStation\logs\slow-netflix-probe-<ts>.jsonl`, outside the repo). Output: one summary line of JSON on stdout.
// Exit code 0 when at least one request was held and let go after `--hold-ms`; 2 (with a line on stderr, nothing attached) when
// `foreground.lock` is held, as for the other probes; 1 (with a line on stderr) on bad arguments, when no target was attached
// within `--seconds`, when `Fetch.enable` failed on every attached target, when no request matched the pattern, or when every
// paused request was released early (a detach, a navigation, `Fetch.disable` at the end).
import { appendFileSync, mkdirSync, realpathSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { Cdp } from './cdp.mjs';
import { dataRoot, lockHolder as readLockHolder, sleep, stampNow } from './netflix-probe-common.mjs';

export const DEFAULT_PATTERN = '*://www.netflix.com/graphql*';
// The targets that can send requests; the others (browser, tab strips, extensions) are left alone.
const ATTACHABLE = new Set(['page', 'iframe', 'worker', 'service_worker', 'shared_worker']);
const AUTO_ATTACH = { autoAttach: true, waitForDebuggerOnStart: true, flatten: true };
const CALL_TIMEOUT_MS = 2000;

export function parseArguments(argv) {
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
  if (options.out === '') options.out = join(dataRoot, 'logs', `slow-netflix-probe-${stampNow()}.jsonl`);
  return options;
}

/** Every run of 4 or more digits in a path is an id (a title, an episode): masked. */
export const mask = (path) => path.replace(/[0-9]{4,}/g, '#');

// Read-only: the shape of the page, never its text. Paths are masked inside the page too.
export const STATE = `(() => {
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

/**
 * The whole probe, with its world in `deps` so a test can run it on stubs:
 *   fetchJson(url) -> object | null          (`/json/version`)
 *   openCdp(wsUrl) -> Cdp-like               (send(method, params, { sessionId, timeoutMs }), on(method, fn), close(), closed)
 *   lockHolder() -> null | 'unreadable' | pid (the rule of `foreground.lock`)
 *   log(entry)                               (one JSON line of the log file)
 *   shouldStop() -> boolean                  (Ctrl+C)
 *   settleMs                                 (the wait before the `Target.getTargets` fallback)
 * Returns { summary, failure, exitCode }: failure is null on exit code 0.
 */
export async function runProbe(options, deps) {
  const { fetchJson, openCdp, lockHolder, log, shouldStop = () => false, settleMs = 300 } = deps;
  const until = Date.now() + options.seconds * 1000;
  const summary = { out: options.out, port: options.port, holdMs: options.holdMs, attaches: 0, targets: {}, fetchEnableFailed: 0, paused: 0, continued: 0, minHeldMs: null, maxHeldMs: null };
  if (lockHolder() !== null) return { summary, failure: 'foreground.lock is held, so nothing was attached', exitCode: 2 };
  const patterns = options.scripts ? [{ urlPattern: '*', resourceType: 'Script' }] : options.patterns.map((urlPattern) => ({ urlPattern }));

  /** One browser connection: auto-attach, Fetch on every target, until the browser goes away, the time runs out or Ctrl+C. */
  async function connect(url) {
    let cdp;
    try {
      cdp = await openCdp(url);
    } catch {
      return;
    }
    let alive = true;
    cdp.closed.then(() => {
      alive = false;
    });
    const sessions = new Map(); // sessionId -> { type, targetId }
    const pollers = [];
    // A failed call is an answer with `error`; an AD-1 refusal is a bug of an edit, so it is thrown.
    const call = async (method, params = {}, sessionId = undefined) => {
      try {
        return { result: await cdp.send(method, params, { sessionId, timeoutMs: CALL_TIMEOUT_MS }) };
      } catch (error) {
        const message = String(error?.message ?? error);
        if (message.startsWith('AD-1')) throw error;
        return { error: message };
      }
    };

    cdp.on('Fetch.requestPaused', (params, sessionId) => {
      const { requestId, request } = params;
      // A URL that does not parse still goes on after the hold; only its path stays out of the log.
      let path = 'unparsed';
      try {
        path = mask(new URL(request.url).pathname);
      } catch {
        // `unparsed` stays.
      }
      const pausedAt = Date.now();
      summary.paused++;
      log({ ev: 'paused', type: sessions.get(sessionId)?.type ?? null, path });
      setTimeout(async () => {
        const answer = await call('Fetch.continueRequest', { requestId }, sessionId);
        const heldMs = Date.now() - pausedAt;
        if (answer.error === undefined) {
          summary.continued++;
          summary.minHeldMs = summary.minHeldMs === null ? heldMs : Math.min(summary.minHeldMs, heldMs);
          summary.maxHeldMs = summary.maxHeldMs === null ? heldMs : Math.max(summary.maxHeldMs, heldMs);
        }
        // No answer: the target or the probe went away first, and `Fetch.disable` (or the closed target) let the request go.
        log({ ev: 'continued', path, heldMs, error: answer.error === undefined ? null : /^cdp (closed|timeout)/.test(answer.error) ? 'no answer: released by the detach' : answer.error });
      }, options.holdMs);
    });

    cdp.on('Target.detachedFromTarget', ({ sessionId }) => {
      const gone = sessions.get(sessionId);
      if (gone && sessions.delete(sessionId)) log({ ev: 'detach', type: gone.type });
    });

    /** The order matters: the hold is on (`Fetch.enable`) before the target runs, so its first requests are held. */
    cdp.on('Target.attachedToTarget', (params) => {
      onAttached(params).catch((error) => {
        if (String(error?.message ?? error).startsWith('AD-1')) throw error;
        log({ ev: 'attach-error', error: String(error?.message ?? error) });
      });
    });

    async function onAttached({ sessionId, targetInfo, waitingForDebugger }) {
      if (sessions.has(sessionId)) return;
      const type = targetInfo?.type ?? 'unknown';
      const targetId = targetInfo?.targetId ?? null;
      // Targets that send no requests of their own (tab, browser, extension pages) only pass their children on, and a target that is
      // already held under another session (auto-attach and the fallback both delivered it) is only resumed: neither is counted.
      const held = targetId !== null && [...sessions.values()].some((entry) => entry.targetId === targetId);
      if (!ATTACHABLE.has(type) || held) {
        if (!held) await call('Target.setAutoAttach', AUTO_ATTACH, sessionId);
        if (waitingForDebugger) await call('Runtime.runIfWaitingForDebugger', {}, sessionId);
        return;
      }
      sessions.set(sessionId, { type, targetId });
      summary.attaches++;
      summary.targets[type] = (summary.targets[type] ?? 0) + 1;
      const enabled = await call('Fetch.enable', { patterns }, sessionId);
      const fetchOn = enabled.error === undefined;
      if (!fetchOn) summary.fetchEnableFailed++;
      log({ ev: 'attach', type, holdMs: options.holdMs, patterns: patterns.map((pattern) => pattern.resourceType ?? pattern.urlPattern), fetch: fetchOn, error: enabled.error ?? null });
      // Children of this target (a worker of a page) come with their own `attachedToTarget`.
      await call('Target.setAutoAttach', AUTO_ATTACH, sessionId);
      // A target that failed `Fetch.enable` is still let go: the page must not hang because of the probe.
      if (waitingForDebugger) await call('Runtime.runIfWaitingForDebugger', {}, sessionId);
      if (type === 'page') pollers.push(poll(sessionId));
    }

    /** The state of one page every 250 ms; only pages are evaluated. */
    async function poll(sessionId) {
      let last = '';
      while (alive && sessions.has(sessionId) && !shouldStop() && Date.now() < until) {
        const answer = await call('Runtime.evaluate', { expression: STATE, returnByValue: true }, sessionId);
        const value = answer.result?.result?.value;
        if (typeof value === 'string' && value !== last) {
          last = value;
          log({ ev: 'state', s: JSON.parse(value) });
        } else if (answer.result?.exceptionDetails) log({ ev: 'exception', text: answer.result.exceptionDetails.text });
        await sleep(250);
      }
    }

    try {
      const auto = await call('Target.setAutoAttach', AUTO_ATTACH);
      if (auto.error !== undefined) {
        log({ ev: 'autoattach-failed', error: auto.error });
        return;
      }
      // The targets that were there before: auto-attach should deliver them, and the ones it did not are attached here.
      await sleep(settleMs);
      const targets = await call('Target.getTargets');
      const seen = new Set([...sessions.values()].map((entry) => entry.targetId));
      for (const info of targets.result?.targetInfos ?? []) {
        if (ATTACHABLE.has(info.type) && !seen.has(info.targetId)) await call('Target.attachToTarget', { targetId: info.targetId, flatten: true });
      }
      while (alive && !shouldStop() && Date.now() < until) await sleep(100);
    } finally {
      // Requests still held go on with the disable; a closed browser needs nothing.
      if (alive) for (const sessionId of [...sessions.keys()]) await call('Fetch.disable', {}, sessionId);
      sessions.clear();
      await Promise.allSettled(pollers);
      try {
        cdp.close();
      } catch {
        // Already closed.
      }
      log({ ev: 'disconnect' });
    }
  }

  while (!shouldStop() && Date.now() < until) {
    // Checked again at each connection: a measurement that took the lock after the probe started must not be held back either.
    if (lockHolder() !== null) return { summary, failure: 'foreground.lock is held, so nothing was attached', exitCode: 2 };
    const version = await fetchJson(`http://127.0.0.1:${options.port}/json/version`);
    const url = version?.webSocketDebuggerUrl ?? null;
    if (url === null) {
      await sleep(200);
      continue;
    }
    await connect(url);
    await sleep(200);
  }
  // The holds still running answer within --hold-ms; their result belongs to the summary.
  if (summary.paused > summary.continued) await sleep(Math.min(options.holdMs + 500, 30_000));
  // A run that held nothing did not make Netflix slow, so a check that passed beside it proves nothing (DW-164).
  let failure = null;
  if (summary.attaches === 0) failure = `no target on port ${options.port} within ${options.seconds} s`;
  else if (summary.fetchEnableFailed === summary.attaches) failure = 'Fetch.enable failed on every attached target';
  else if (summary.paused === 0) failure = 'no request matched the pattern, so nothing was held';
  else if (summary.continued === 0) failure = 'no request was held for --hold-ms: each one was released by a detach, a navigation or Fetch.disable';
  return { summary, failure, exitCode: failure === null ? 0 : 1 };
}

async function main() {
  let options;
  try {
    options = parseArguments(process.argv.slice(2));
  } catch (error) {
    console.error(`probe-slow-netflix: ${error.message}`);
    process.exit(1);
  }
  mkdirSync(dirname(options.out), { recursive: true });
  let stopping = false;
  process.on('SIGINT', () => {
    stopping = true;
  });
  const deps = {
    fetchJson: (url) => fetch(url, { signal: AbortSignal.timeout(2000) }).then((reply) => reply.json(), () => null),
    openCdp: (url) => Promise.race([Cdp.open(url, 'account-manual'), sleep(3000).then(() => Promise.reject(new Error('open timeout')))]),
    lockHolder: () => readLockHolder(),
    log: (entry) => appendFileSync(options.out, JSON.stringify({ t: new Date().toISOString(), ...entry }) + '\n'),
    shouldStop: () => stopping,
  };
  const { summary, failure, exitCode } = await runProbe(options, deps);
  console.log(JSON.stringify(summary));
  if (failure !== null) console.error(`probe-slow-netflix: ${failure}`);
  process.exit(exitCode);
}

// Started as a script; a test imports `runProbe` without starting it.
// Compared by real path and without case, so a junction or a drive letter in another case still starts it; a run that did nothing and exited 0 would read as a slow Netflix (DW-164).
const sameFile = (a, b) => realpathSync(a).toLowerCase() === realpathSync(b).toLowerCase();
if (process.argv[1] && sameFile(fileURLToPath(import.meta.url), resolve(process.argv[1]))) await main();
