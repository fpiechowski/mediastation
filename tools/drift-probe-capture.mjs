// Capture of the drift probe (AD-23, "Przeglądarka", "Zakres", "Wynik"; ticket 7.5; R6, R4): the live part of the probe. It opens Edge on a COPY of the
// signed-in Netflix profile, visits each step of the probe plan (`loadProbePlan`, 7.4), reads the HTML of the page and writes it, raw, outside the repo.
// The offline assessment of 7.1 (`drift-probe-assess.mjs`) takes the dump from there.
//   node tools/drift-probe-capture.mjs [--manual] [--measure]
// Only under `tools/live-run.ps1` (AD-21): without `MS_FOREGROUND_LOCK_OWNER` it ends with `could-not-run` and the reason `not-under-runner`. A person passes
// `--manual`; an agent never does.
// `--measure` (ticket 7.9, AD-23 "Pomiar ekranów", R11) is the one measurement of the screens: the same run, with one more step, `devices`, after `browse`: the
// devices page of the account (`devicesPath` and `devicesMarkers` of `tools/drift-probe.config.json`). The path is in `allowedPaths` of this plan only (`buildMeasurePlan`);
// the plan of the probe has none. The page is read like every other page, only through `DOM.getDocument` and `DOM.getOuterHTML`. The result has one more field, `measure`
// (`devicesPath`, `devicesKnown`, `devices`, `activeDevices`, `currentRows`, `occupiesScreen`, `billboardVideo`, `domOk`): numbers and the words `yes`, `no`, `unknown`,
// `true`, `false`, never a name of a device, a profile or the account. A devices page with no device row is `error` with the reason `devices-page-unknown`; the page is
// saved as `unexpected-devices.html`. A config that is not valid is `error` with the reason `bad-config`, before Edge starts.
// What it does, in this order (the first refusal ends the run, no Edge, no folder):
//   1. refusals: `not-under-runner`, `lock` (foreground.lock held), `busy` (MediaStation runs), `no-profile` (no `profiles\netflix`), `busy` (the profile is in use);
//   2. the folder `<root>\<stamp>\raw\` (stamp = UTC time of the start), then the retention: at most 7 folders `<stamp>`, this run's folder among them;
//   3. Edge only through `openServiceProfile` of `cdp.mjs` in the mode `account-read`: a client that sends only the commands of `ACCOUNT_READ_COMMANDS`
//      and that ends the run when the page leaves its allowed paths. This tool has no flag list, no start of Edge and no CDP client of its own;
//   4. for each step (the step `profiles` last, DW-528): `Page.navigate` to the address of the step, wait for the load event, read the whole HTML until two reads in a
//      row are equal (`settled`) or the time of the screen ends, classify the page (`classifyPage`) and check that it is the screen the step expects (`screenMarkers`);
//   5. `close()` of the helper, always: Edge ends and the copy is removed.
// A step never opens `/watch`, types text, logs in or out, or clears cookies (C1). The page of a step that stops the run (`limit`, an account in use, no session) is
// written as `stop-<file>`, and a page that is not the expected screen as `unexpected-<file>`, never under the name of the screen: the assessment reads only the names of
// `screens.json`. The two kinds of file are the evidence for DW-529 and DW-530.
// Prints one JSON object on stdout and nothing else (no titles, no profile names, no addresses; `detail` has addresses as `<url>`):
//   { result: 'captured'|'could-not-run'|'error', reason, detail, browseCaptured, dumpDir, screens: [{ screen, file, page, settled, bytes }],
//     counts: { planned, captured }, dropped }
// Exit code: 0 `captured`, 2 `could-not-run`, 1 `error`. `could-not-run` reasons are words of AD-22: `not-under-runner`, `lock`, `busy`, `no-profile`, `limit`, `no-session`.
// The tool does not commit and writes no file of the repo.
import { existsSync, mkdirSync, readdirSync, readFileSync, realpathSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { openServiceProfile } from './cdp.mjs';
import { safeText } from './drift-probe-assess.mjs';
import { classifyPage, loadProbePlan, resolveStepUrl, screenMarkers } from './drift-probe-screens.mjs';
import { BASE, dataRoot, lockHolder, powershell, profileHeld, runnerRefusal, sourceProfile } from './netflix-probe-common.mjs';

/** How many folders `<stamp>` stay in the dump root, the folder of the run included (AD-23: "7 ostatnich surowych zrzutów"). */
export const RETENTION = 7;
/** `screen`: time for one screen (load and settling); `poll`: time between two reads; `call`: time limit of one CDP command. */
export const LIMITS_MS = { screen: 30_000, poll: 500, call: 15_000 };
/** The name of a dump folder: the UTC time of the start, `YYYYMMDDTHHMMSSZ`. Sorting by name is sorting by time. */
export const STAMP = /^\d{8}T\d{6}Z$/;

const FILE_NAME = /^[A-Za-z0-9][A-Za-z0-9._-]*\.html$/;
const LANGUAGE_PREFIX = /^\/[a-z]{2}(-[a-z]{2})?(?=\/|$)/i;
const WATCH_PATH = /^\/watch(\/|$)/i;
const LOGIN_PATH = /^\/login(\/|$)/i;
const CODES = { captured: 0, 'could-not-run': 2, error: 1 };
const sleep = (ms) => new Promise((done) => setTimeout(done, Math.max(0, ms)));

const withoutLanguage = (path) => path.replace(LANGUAGE_PREFIX, '');
const isWatchPath = (path) => WATCH_PATH.test(withoutLanguage(String(path).split(/[?#]/)[0]));

/** A text for `detail`: local paths as `<path>`, addresses as `<url>`, at most 500 characters. The drive letter must not end a longer word (`https:/`). */
const safeDetail = (value) => safeText(String(value ?? '').replace(/(?<![A-Za-z])[A-Za-z]:[\\/][^\s"'<>|]*/g, '<path>'));

// The path of an address for `detail`: no origin, no query, a long number (an id) as `<id>`. The run ends there, so the path is what tells where the page went.
function shownPath(url) {
  try {
    const parsed = new URL(url);
    // An address that is not a web page (`about:`, `data:`, `chrome-error:`) has no path to show; its scheme tells where the page went.
    if (parsed.protocol !== 'https:' && parsed.protocol !== 'http:') return parsed.protocol;
    return parsed.pathname.split('/').map((part) => (/^\d{3,}$/.test(part) ? '<id>' : part)).join('/');
  } catch {
    return 'unknown';
  }
}

/** An error that carries the `reason` of the result. */
class ToolError extends Error {
  constructor(reason, detail) {
    super(detail ?? reason);
    this.reason = reason;
  }
}

const stampOf = (date) => date.toISOString().replace(/[-:]/g, '').replace(/\.\d+Z$/, 'Z');

/**
 * The refusal before the start, or null. The first rule that hits wins: `not-under-runner`, `lock`, `busy` (MediaStation runs), `no-profile`, `busy` (the profile is
 * in use). A fact is a value or a function that gives it (so a refusal does not run the checks that come after it).
 * @param {{ runnerRefusal?: unknown, lockHolder?: unknown, mediaStationRunning?: unknown, profileExists?: unknown, profileHeld?: unknown }} facts
 * @returns {{ reason: string, detail: string } | null}
 */
export function entryRefusal(facts) {
  const fact = (name) => (typeof facts?.[name] === 'function' ? facts[name]() : facts?.[name]);
  if (fact('runnerRefusal')) return { reason: 'not-under-runner', detail: 'the probe runs only under the live-run script' };
  if (fact('lockHolder')) return { reason: 'lock', detail: 'foreground.lock is held' };
  if (fact('mediaStationRunning')) return { reason: 'busy', detail: 'MediaStation is running' };
  if (!fact('profileExists')) return { reason: 'no-profile', detail: 'no profile to copy' };
  if (fact('profileHeld')) return { reason: 'busy', detail: 'the profile is in use' };
  return null;
}

/** Null when the plan is safe to run, else the text of the problem. No path of a step or of `allowedPaths` is a `/watch` path (C1); the file names are plain. */
export function checkPlan(plan) {
  if (plan === null || typeof plan !== 'object' || !Array.isArray(plan.steps) || plan.steps.length === 0) return 'the plan has no steps';
  if (!Array.isArray(plan.allowedPaths) || plan.allowedPaths.length === 0) return 'the plan has no allowed paths';
  for (const step of plan.steps) {
    const name = JSON.stringify(step?.screen);
    if (typeof step?.screen !== 'string' || step.screen === '') return `a step has no screen (${name})`;
    if (typeof step.path !== 'string' || !step.path.startsWith('/')) return `step ${name} has no path`;
    if (isWatchPath(step.path)) return `step ${name} is a /watch path (C1)`;
    if (typeof step.file !== 'string' || !FILE_NAME.test(step.file)) return `step ${name} has a file name that is not plain`;
  }
  for (const entry of plan.allowedPaths) {
    if (typeof entry !== 'string' || !entry.startsWith('/')) return 'an allowed path does not start with /';
    if (isWatchPath(entry)) return 'an allowed path is a /watch path (C1)';
    // A wildcard whose prefix also starts a /watch path (`/*`, `/pl/*`) lets a redirect to /watch pass the client (C1).
    if (entry.endsWith('*') && '/watch/'.startsWith(withoutLanguage(entry.slice(0, -1)))) return 'an allowed path is a wildcard that covers /watch (C1)';
  }
  return null;
}

/** The steps in the order of the capture: the order of the plan, the steps `profiles` last (DW-528: the profile gate does not touch the steps before it). */
export function captureOrder(steps) {
  return [...steps.filter((step) => step.screen !== 'profiles'), ...steps.filter((step) => step.screen === 'profiles')];
}

/**
 * What a captured page means for its step. `outcome`: `ok` (the page is the screen of the step), `could-not-run` (the account has a limit, is in use or has no session)
 * or `error` (a page nobody knows, or a screen that is not the expected one). `save` says under which name the HTML is written: `screen` (the name of the plan),
 * `stop` or `unexpected`.
 * @param {{ screen: string }} step
 * @param {{ page: string }} classification  the result of `classifyPage`
 * @param {{ member: boolean, gate: boolean }} markers  the result of `screenMarkers`
 */
export function stepVerdict(step, classification, markers) {
  const { page } = classification;
  if (page === 'limit' || page === 'account-in-use') return { outcome: 'could-not-run', reason: 'limit', save: 'stop', detail: `screen ${step.screen}: the account is at its limit or in use` };
  if (page === 'no-session') return { outcome: 'could-not-run', reason: 'no-session', save: 'stop', detail: `screen ${step.screen}: the profile has no session` };
  if (page !== 'ok') return { outcome: 'error', reason: 'unexpected-page', save: 'unexpected', detail: `screen ${step.screen}: the page is none of the known screens` };
  const expected = step.screen === 'profiles' ? markers.gate : markers.member && !markers.gate;
  if (expected) return { outcome: 'ok', reason: null, save: 'screen', detail: null };
  return { outcome: 'error', reason: 'unexpected-screen', save: 'unexpected', detail: `screen ${step.screen}: the page is ${markers.gate ? 'the profile gate' : 'not the expected screen'}` };
}

// ── The measurement of the screens (ticket 7.9, AD-23 "Pomiar ekranów", R11) ────────────────────────────────────────────────────────────────────────────────
// A small copy of `INERT` of `drift-probe-screens.mjs`: comments, `script`, `style`, `noscript` and `template` are not on the page, so a marker inside them does not count.
const INERT = /<!--[\s\S]*?-->|<(script|style|noscript|template)(?=[\s>/])[\s\S]*?<\/\1\s*>/gi;
const TAG = /<(?:[^>"']|"[^"]*"|'[^']*')*>/g;
const UIA = /\sdata-uia\s*=\s*(["'])(.*?)\1/gis;
const DEVICES_PATH = /^\/[A-Za-z0-9/_-]+$/;
const MARKER_WORD = /^[A-Za-z0-9_-]+$/;
const MEASURE_FILE = 'devices.html';

const withoutInert = (html) => String(html).replace(INERT, ' ');

// The words of the `data-uia` attributes of one tag.
function uiaWords(tag) {
  const words = [];
  for (const match of tag.matchAll(UIA)) words.push(...match[2].split(/\s+/).filter(Boolean));
  return words;
}

/** The part of `drift-probe.config.json` that the measurement reads, or throws. `path` is the file (default: the file beside this module, so the one of the tree of the run). A UTF-8 BOM (Windows PowerShell 5.1 writes one with `-Encoding UTF8`) is dropped. */
export function readMeasureConfig(path = join(dirname(fileURLToPath(import.meta.url)), 'drift-probe.config.json')) {
  return JSON.parse(readFileSync(path, 'utf8').replace(/^\uFEFF/, ''));
}

/** Null when the config can run the measurement, else the text of the problem. The path is a plain path, never a `/watch` path or a wildcard; each marker is one plain word. */
export function checkMeasureConfig(config) {
  if (config === null || typeof config !== 'object' || Array.isArray(config)) return 'the config is not an object';
  if (typeof config.devicesPath !== 'string' || !DEVICES_PATH.test(config.devicesPath)) return 'devicesPath is missing or is not a plain path that starts with /';
  if (isWatchPath(config.devicesPath)) return 'devicesPath is a /watch path (C1)';
  const markers = config.devicesMarkers;
  if (markers === null || typeof markers !== 'object' || Array.isArray(markers)) return 'devicesMarkers is missing';
  for (const name of ['item', 'current', 'active']) {
    if (typeof markers[name] !== 'string' || !MARKER_WORD.test(markers[name])) return `devicesMarkers.${name} is missing or is not one plain word`;
  }
  if (new Set([markers.item, markers.current, markers.active]).size !== 3) return 'devicesMarkers.item, current and active are not three different words';
  return null;
}

/** The plan of the measurement: the plan of the probe with the step `devices` after the step `browse` and its path in `allowedPaths`. The input is not changed. */
export function buildMeasurePlan(plan, config) {
  const step = { screen: 'devices', path: config.devicesPath, file: MEASURE_FILE };
  const steps = [...plan.steps];
  const browse = steps.findIndex((candidate) => candidate.screen === 'browse');
  steps.splice(browse < 0 ? steps.length : browse + 1, 0, step);
  const allowedPaths = plan.allowedPaths.includes(config.devicesPath) ? [...plan.allowedPaths] : [...plan.allowedPaths, config.devicesPath];
  return { ...plan, steps, allowedPaths };
}

/**
 * The facts of a devices page: the rows (a tag with `data-uia` that has the word `markers.item`), how many are active and how many are the row of this session. The text of the page is
 * never kept.
 * @returns {{ known: boolean, devices: number, activeDevices: number, currentRows: number, currentActive: boolean }}
 */
export function devicesFacts(html, markers) {
  const source = withoutInert(html);
  const starts = [];
  for (const match of source.matchAll(TAG)) {
    if (uiaWords(match[0]).includes(markers.item)) starts.push(match.index);
  }
  let activeDevices = 0;
  let currentRows = 0;
  let currentActive = false;
  starts.forEach((start, index) => {
    const content = source.slice(start, starts[index + 1] ?? source.length);
    const words = (content.match(TAG) ?? []).flatMap(uiaWords);
    const active = words.includes(markers.active);
    if (active) activeDevices += 1;
    if (words.includes(markers.current)) {
      currentRows += 1;
      currentActive = active;
    }
  });
  return { known: starts.length >= 1, devices: starts.length, activeDevices, currentRows, currentActive };
}

/**
 * Whether the session of the measurement holds a screen: `yes`, `no` or `unknown`. `no` needs proof: the row of this session is there, it is not active, and another row is (the
 * marker of activity works on this page and this session does not have it). A page with no proof gives `unknown`, never `no`.
 */
export function occupiesScreen(facts) {
  if (facts?.known !== true || facts.currentRows !== 1) return 'unknown';
  if (facts.currentActive === true) return 'yes';
  return facts.activeDevices >= 1 ? 'no' : 'unknown';
}

/** Whether the HTML of `/browse` has a `video` element that the page shows (the billboard trailer). */
export const billboardVideo = (html) => /<video(?=[\s>/])/i.test(withoutInert(html));

// The step `devices` of the measurement: what the page means for the run. `could-not-run` for a limit or a missing session (the page is saved as `stop-devices.html`); else the facts.
function devicesVerdict(classification, facts) {
  const { page } = classification;
  if (page === 'limit' || page === 'account-in-use') return { outcome: 'could-not-run', reason: 'limit', save: 'stop', detail: 'screen devices: the account is at its limit or in use' };
  if (page === 'no-session') return { outcome: 'could-not-run', reason: 'no-session', save: 'stop', detail: 'screen devices: the profile has no session' };
  return { outcome: 'ok', reason: null, save: facts.known ? 'screen' : 'unexpected', detail: null };
}

// The block `measure` of the result: numbers and words of a closed list. `devices` is the facts of the step `devices` (null when the run ended before it).
function measureBlock(state, config, plan) {
  const facts = state.devices;
  const expected = Array.isArray(plan?.steps) ? plan.steps.filter((step) => step.screen !== 'devices').length : 0;
  return {
    devicesPath: typeof config?.devicesPath === 'string' ? config.devicesPath : '',
    devicesKnown: facts?.known === true,
    devices: facts?.devices ?? 0,
    activeDevices: facts?.activeDevices ?? 0,
    currentRows: facts?.currentRows ?? 0,
    occupiesScreen: facts === null ? 'unknown' : occupiesScreen(facts),
    billboardVideo: state.browseHtml !== null && billboardVideo(state.browseHtml),
    domOk: expected > 0 && state.screens.length === expected && state.browseHtml !== null,
  };
}

/**
 * Removes the folders `<stamp>` of `root` beyond the `keep` newest. Only a folder whose name is a stamp counts: `summary.json`, `last-alert.txt` and any other file or
 * folder stay. The folder `protect` is never removed. Returns the names removed.
 */
export function pruneDumps(root, keep = RETENTION, protect = null) {
  if (!existsSync(root)) return [];
  const names = readdirSync(root, { withFileTypes: true })
    .filter((entry) => entry.isDirectory() && STAMP.test(entry.name))
    .map((entry) => entry.name)
    .sort()
    .reverse();
  // The protected folder takes one place of `keep`, so the count stays at `keep` also when the clock of the run is older than the folders that exist.
  const protectedHere = protect !== null && names.includes(protect);
  const room = Math.max(0, protectedHere ? keep - 1 : keep);
  const removed = [];
  for (const name of names.filter((candidate) => candidate !== protect).slice(room)) {
    rmSync(join(root, name), { recursive: true, force: true });
    removed.push(name);
  }
  return removed;
}

// The verdict of a violation of the client: the page left its allowed paths. A page of the login (`/login`, also with a language prefix) is a missing session.
function violationVerdict(cdp) {
  const { url } = cdp.violation;
  try {
    const parsed = new URL(url);
    if (parsed.origin === BASE && LOGIN_PATH.test(withoutLanguage(parsed.pathname))) return { result: 'could-not-run', reason: 'no-session', detail: 'the profile has no session: the page went to the login' };
    // The error page of Edge (no network, no name resolution) is a navigation that failed, not a page of Netflix.
    if (parsed.protocol === 'chrome-error:') return { result: 'error', reason: 'navigate-failed', detail: 'the page did not load: Edge shows its error page' };
  } catch {
    // An address that cannot be parsed is not the login.
  }
  return { result: 'error', reason: 'left-allowed-paths', detail: `the page left its allowed paths: ${shownPath(url)}` };
}

function errorVerdict(cdp, error) {
  if (cdp.violation !== null) return violationVerdict(cdp);
  if (error instanceof ToolError) return { result: 'error', reason: error.reason, detail: error.message };
  return { result: 'error', reason: 'internal', detail: error instanceof Error ? error.message : String(error) };
}

async function command(cdp, reason, method, params, timeoutMs) {
  try {
    return await cdp.send(method, params, { timeoutMs });
  } catch (error) {
    if (cdp.violation !== null) throw error;
    throw new ToolError(reason, `${method}: ${error instanceof Error ? error.message : String(error)}`);
  }
}

// The whole HTML of the page: the node `HTML` of the document, else its root.
async function readHtml(cdp, call) {
  const document = await command(cdp, 'read-failed', 'DOM.getDocument', { depth: 1 }, call);
  const root = document?.root;
  const node = root?.children?.find((child) => child?.nodeName === 'HTML') ?? root;
  if (typeof node?.nodeId !== 'number') throw new ToolError('read-failed', 'DOM.getDocument gave no document node');
  const reply = await command(cdp, 'read-failed', 'DOM.getOuterHTML', { nodeId: node.nodeId }, call);
  if (typeof reply?.outerHTML !== 'string') throw new ToolError('read-failed', 'DOM.getOuterHTML gave no HTML');
  return reply.outerHTML;
}

const assertInside = (cdp) => {
  if (cdp.violation !== null) throw new Error(cdp.violation.message);
};

// The steps of the plan on an open client. Returns the verdict; throws on an error of the tool or on a violation of the client.
async function runSteps({ cdp, plan, state, limits, rawDir }) {
  const page = { url: null, loaded: false };
  // The client has no `off`: the handlers stay for the whole run and work on `page`.
  cdp.on('Page.frameNavigated', ({ frame }, sessionId) => {
    if (sessionId === undefined && frame !== undefined && frame !== null && frame.parentId === undefined) page.url = frame.url;
  });
  cdp.on('Page.loadEventFired', (_params, sessionId) => {
    if (sessionId === undefined) page.loaded = true;
  });
  await command(cdp, 'open-failed', 'Page.enable', {}, limits.call);

  let browseHtml = null;
  for (const step of captureOrder(plan.steps)) {
    let url;
    try {
      url = resolveStepUrl(step, { origin: BASE, browseHtml });
    } catch (error) {
      throw new ToolError('no-card', error instanceof Error ? error.message : String(error));
    }
    page.url = null;
    page.loaded = false;
    const deadline = Date.now() + limits.screen;
    const reply = await command(cdp, 'navigate-failed', 'Page.navigate', { url }, limits.call);
    if (typeof reply?.errorText === 'string' && reply.errorText !== '') throw new ToolError('navigate-failed', `Page.navigate: ${reply.errorText}`);
    while (!page.loaded && cdp.violation === null && Date.now() < deadline) await sleep(Math.min(10, deadline - Date.now()));
    assertInside(cdp);

    // Two equal reads in a row are a page that has settled. The time of the screen ends the wait: the last read is the dump, `settled: false`.
    let html = await readHtml(cdp, limits.call);
    let settled = false;
    while (cdp.violation === null && Date.now() < deadline) {
      await sleep(Math.min(limits.poll, deadline - Date.now()));
      const next = await readHtml(cdp, limits.call);
      if (next === html) {
        settled = true;
        break;
      }
      html = next;
    }
    assertInside(cdp);

    const classification = classifyPage({ url: page.url ?? url, html });
    if (step.screen === 'devices' && state.markers !== null) {
      // The measurement (ticket 7.9): the devices page is judged by its own rule. It is no screen of `screens.json`, so it is not in `screens` and it is not the `browse` page.
      const facts = devicesFacts(html, state.markers);
      const stop = devicesVerdict(classification, facts);
      const savedAs = stop.save === 'screen' ? step.file : `${stop.save}-${step.file}`;
      writeFileSync(join(rawDir, savedAs), html);
      if (stop.outcome !== 'ok') return { result: stop.outcome, reason: stop.reason, detail: `${stop.detail}; the page is saved as ${savedAs}` };
      state.devices = facts;
      continue;
    }
    const verdict = stepVerdict(step, classification, screenMarkers(html));
    const name = verdict.save === 'screen' ? step.file : `${verdict.save}-${step.file}`;
    writeFileSync(join(rawDir, name), html);
    if (verdict.outcome !== 'ok') return { result: verdict.outcome, reason: verdict.reason, detail: `${verdict.detail}; the page is saved as ${name}` };
    state.screens.push({ screen: step.screen, file: step.file, page: classification.page, settled, bytes: Buffer.byteLength(html) });
    if (step.path === '/browse') {
      browseHtml = html;
      state.browseHtml = html;
    }
  }
  // A devices page with no device row ends the run only after the other steps: the screens are captured and the page is saved for the user to look at.
  if (state.markers !== null && state.devices !== null && !state.devices.known) {
    return { result: 'error', reason: 'devices-page-unknown', detail: 'the devices page is unknown (no device row); the page is saved as unexpected-devices.html' };
  }
  return { result: 'captured', reason: null, detail: null };
}

/**
 * The capture of the plan on a copy of the profile. Never throws: an error is a result. The seams are for the tests: `open` (default `openServiceProfile`),
 * `launcher`, `edgePath` and `tempRoot` go to it unchanged; `source` is the profile to copy; `root` the dump root; `now` the clock; `limits` the times of `LIMITS_MS`.
 */
export async function capture({ plan, measure = null, source = sourceProfile, root = join(dataRoot, 'drift-probe'), open = openServiceProfile, launcher, edgePath, tempRoot, now = () => new Date(), limits = {} } = {}) {
  const lim = { ...LIMITS_MS, ...limits };
  // `measure` is the config of the measurement (`--measure`): with it the result has the block `measure`, and the step `devices` of the plan is judged.
  const state = { dumpDir: null, screens: [], markers: measure === null ? null : measure.devicesMarkers, devices: null, browseHtml: null };
  const finish = (result, reason, detail) => ({
    result,
    reason,
    detail: detail === null || detail === undefined ? null : safeDetail(detail),
    browseCaptured: state.screens.some((screen) => screen.screen === 'browse'),
    dumpDir: state.dumpDir,
    screens: state.screens,
    counts: { planned: Array.isArray(plan?.steps) ? plan.steps.length : 0, captured: state.screens.length },
    dropped: Array.isArray(plan?.dropped) ? plan.dropped : [],
    ...(measure === null ? {} : { measure: measureBlock(state, measure, plan) }),
  });

  if (typeof source !== 'string' || !existsSync(source)) return finish('could-not-run', 'no-profile', 'no profile to copy');
  const problem = checkPlan(plan);
  if (problem !== null) return finish('error', 'bad-plan', problem);

  let rawDir;
  let stamp;
  let madeStamp = false;
  try {
    mkdirSync(root, { recursive: true });
    stamp = stampOf(now());
    // Without `recursive`: a folder of this stamp that exists is an error, not a place to write into.
    mkdirSync(join(root, stamp));
    madeStamp = true;
    rawDir = join(root, stamp, 'raw');
    mkdirSync(rawDir);
    state.dumpDir = rawDir;
  } catch (error) {
    // A folder of this run that has no `raw` is removed, so it takes no place of the retention. A folder that was there before is never touched.
    if (madeStamp) rmSync(join(root, stamp), { recursive: true, force: true });
    return finish('error', 'dump-dir', error instanceof Error ? error.message : String(error));
  }
  try {
    pruneDumps(root, RETENTION, stamp);
  } catch {
    // The retention is best effort: an old folder that a person holds open (EBUSY) must not stop the night's capture.
  }

  let session;
  try {
    session = await open({ mode: 'account-read', options: { origin: BASE, allowedPaths: plan.allowedPaths }, source, edgePath, tempRoot, launcher });
  } catch (error) {
    return finish('error', 'open-failed', error instanceof Error ? error.message : String(error));
  }

  let verdict;
  try {
    verdict = await runSteps({ cdp: session.cdp, plan, state, limits: lim, rawDir });
    // A violation after the last step spoils only a capture: a `could-not-run` or an `error` of a step keeps its own reason (a limit page that Netflix then
    // sends to `/` is still `limit`).
    if (verdict.result === 'captured' && session.cdp.violation !== null) verdict = violationVerdict(session.cdp);
  } catch (error) {
    verdict = errorVerdict(session.cdp, error);
  } finally {
    // The client ends, Edge ends and the copy is removed after every run that opened Edge.
    let gone = false;
    try {
      gone = (await session.close()) === true;
    } catch {
      gone = false;
    }
    if (!gone) {
      if (verdict?.result === 'error') verdict = { ...verdict, detail: `${verdict.detail ?? ''} The copy of the profile was not removed.` };
      else if (verdict?.result === 'could-not-run') verdict = { result: 'error', reason: 'copy-left', detail: `the copy of the profile was not removed; the run had stopped as could-not-run ${verdict.reason}: ${verdict.detail ?? ''}` };
      else verdict = { result: 'error', reason: 'copy-left', detail: 'the copy of the profile was not removed' };
    }
  }
  return finish(verdict.result, verdict.reason, verdict.detail);
}

// The facts of the entry refusals, each read only when `entryRefusal` asks for it. The checks of `refuseOnBlocks` of `netflix-probe-common.mjs`, without a wait
// and without the check for `msedge.exe`: a missing Edge is a fault of the machine, so it is `error open-failed`, not a refusal.
// `deps` is a seam for the test of the wiring; the defaults are the real checks.
const REAL_CHECKS = { runnerRefusal, lockHolder, powershell, existsSync, profileHeld, sourceProfile };

export function readFacts({ argv, env }, deps = REAL_CHECKS) {
  const checks = { ...REAL_CHECKS, ...deps };
  return {
    runnerRefusal: () => checks.runnerRefusal({ env, argv }),
    lockHolder: () => checks.lockHolder(),
    mediaStationRunning: () => {
      // A check that could not run is an error of the tool (`internal`), not a MediaStation that runs: a false `busy` every night hides the fault.
      const reply = checks.powershell("@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count");
      const count = typeof reply?.stdout === 'string' ? reply.stdout.trim() : '';
      if ((reply?.status ?? 0) !== 0 || !/^\d+$/.test(count)) throw new Error('the check for a running MediaStation failed');
      return count !== '0';
    },
    profileExists: () => checks.existsSync(checks.sourceProfile),
    profileHeld: () => checks.profileHeld(checks.sourceProfile),
  };
}

function blank(result, reason, detail, planned = 0) {
  return { result, reason, detail: safeDetail(detail), browseCaptured: false, dumpDir: null, screens: [], counts: { planned, captured: 0 }, dropped: [] };
}

// The run of `--measure`: the config (the seam `config`, else the file beside this module), then the plan with the step `devices`. A config that is not valid is `bad-config`, before Edge.
async function measureRun(plan, given, seams) {
  let config;
  try {
    // A config that was given (also a null) is the one that is checked; only no config at all reads the file.
    config = given === undefined ? readMeasureConfig() : given;
  } catch (error) {
    return blank('error', 'bad-config', `the config cannot be read: ${error instanceof Error ? error.message : String(error)}`);
  }
  const problem = checkMeasureConfig(config);
  if (problem !== null) return blank('error', 'bad-config', problem);
  return capture({ plan: buildMeasurePlan(plan, config), measure: config, ...seams });
}

/**
 * Runs the CLI; prints one JSON object. The seams of `deps` are for the tests: `facts` (the facts of the refusals), `plan`, `out`, `env`, and those of `capture`.
 * @returns {Promise<{ code: 0|1|2, result: object }>}
 */
export async function main(argv, deps = {}) {
  const { out = console.log, env = process.env, facts, plan: given, config, ...seams } = deps;
  let result;
  try {
    const unknown = argv.filter((argument) => argument !== '--manual' && argument !== '--measure');
    const measuring = argv.includes('--measure');
    if (unknown.length > 0) {
      result = blank('error', 'bad-arguments', `unknown arguments: ${unknown.join(' ')}`);
    } else {
      let plan = null;
      let planProblem = null;
      try {
        plan = given ?? loadProbePlan();
      } catch (error) {
        planProblem = error instanceof Error ? error.message : String(error);
      }
      const planned = Array.isArray(plan?.steps) ? plan.steps.length : 0;
      const refusal = entryRefusal(facts ?? readFacts({ argv, env }));
      if (refusal !== null) result = blank('could-not-run', refusal.reason, refusal.detail, planned);
      else if (planProblem !== null) result = blank('error', 'bad-plan', planProblem);
      else if (measuring) result = await measureRun(plan, config, seams);
      else result = await capture({ plan, ...seams });
    }
  } catch (error) {
    result = blank('error', 'internal', error instanceof Error ? error.message : String(error));
  }
  out(JSON.stringify(result));
  return { code: CODES[result.result], result };
}

// Started as a script; a test imports the functions without starting it. Compared by real path, so a junction or a drive letter in another case still starts it.
const sameFile = (a, b) => {
  try {
    return realpathSync(a).toLowerCase() === realpathSync(b).toLowerCase();
  } catch {
    // `argv[1]` that is no file (a REPL, `node -e`): the module was imported, not started.
    return false;
  }
};
if (process.argv[1] && sameFile(fileURLToPath(import.meta.url), resolve(process.argv[1]))) process.exitCode = (await main(process.argv.slice(2))).code;
