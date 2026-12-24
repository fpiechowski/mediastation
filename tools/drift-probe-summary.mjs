// The summary of the drift probe (AD-23, ticket 7.6): one probe run per night, a night with no probe report is `missed`, and a local
// alert for `drift` or `error`. Pure functions on facts (the reports of the runs, a clock, the hours window) and a thin layer of files.
// The tool only reads the folder of the runs. It writes `summary.json` and `last-alert.txt` in the output folder (default
// `%LOCALAPPDATA%\MediaStation\drift-probe\`, outside the repo) and nothing else. It does not commit, it starts no Edge, it opens no
// account and it makes no network call (C1; `NETWORK_PATTERNS` and `findNetworkCalls` let a test check that on the text of this file).
//
//   parseWindow(window)                         the hours window of the config; `WindowError` when it is empty or wrong
//   nightAt(instant, window)                    the night (`date`, `start`, `end`) that holds the instant, or null
//   tonightReport(reports, now, window)         the first probe report of the current night, or null
//   alreadyRanTonight(reports, now, window)     true when the current night has a probe report (7.7 asks this before a run)
//   probeOutcome(report)                        `pass`, `drift`, `error` or `could-not-run`, with the reason (the mapping 7.7 writes)
//   summarize(reports, now, window, nights)     the list of the last finished nights, oldest first, with `missed` for a night with no report
//   alertText(night)                            the one sentence of an alert
//   readProbeReports(runsDir)                   the probe reports of the folder of the runs, and the folders it could not read
//   writeSummary(out, summary, { sink })        `summary.json`, then `last-alert.txt`, then the sink (again for the same night until its toast shows)
//   toastSink(alert, deps)                      the default sink: a Windows toast from Windows PowerShell 5.1
//   fileSink(path)                              the test sink: appends the alert as one JSON line to a file and shows no toast (ticket 7.11)
//   sinkFromEnv(env)                            `fileSink` of the file in `MS_DRIFT_PROBE_TOAST_FILE` when it is set and not empty, else `toastSink`
//   main({ argv, env, now, sink })              the CLI: `summary` and `tonight`; returns `{ code, output }`
//
//   node tools/drift-probe-summary.mjs summary [--config <file>] [--runs <dir>] [--out <dir>]
//   node tools/drift-probe-summary.mjs tonight [--config <file>] [--runs <dir>]
// Prints one JSON object on stdout. Exit code: 0 `done`, 2 `refused` (`no-window`), 1 `error` (a bad argument, `bad-window`, `bad-config`, ...).
// Times in `summary.json` are UTC (`toISOString()`). The window is local time of the machine, `HH:mm`, like the trigger of Task Scheduler.
// The seam of the toast (ticket 7.11): with `MS_DRIFT_PROBE_TOAST_FILE` set to a file, the CLI writes the alert to that file and starts no
// toast process (`toast: file`). A real run never sets it; the self-test of tools/live-run.ps1 does, so that no test shows a real toast.
import { spawnSync } from 'node:child_process';
import { appendFileSync, mkdirSync, readFileSync, readdirSync, realpathSync, renameSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, isAbsolute, join, relative, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';

export const CONFIG_PATH = join(dirname(fileURLToPath(import.meta.url)), 'drift-probe.config.json');
export const DEFAULT_NIGHTS = 7;
export const MAX_NIGHTS = 90;
export const PROBE_ITEM_ID = 'drift-probe';
export const TOAST_FILE_ENV = 'MS_DRIFT_PROBE_TOAST_FILE';

const CODES = { done: 0, error: 1, refused: 2 };
const RUN_ID = /^\d{8}T\d{6}Z-[0-9a-f]{6}$/;
const HHMM = /^([01]\d|2[0-3]):([0-5]\d)$/;
const DETAIL_MAX = 500;
const TOAST_TIMEOUT_MS = 30_000;
const NO_DESKTOP_CODE = 3;

/** An error that carries the `reason` of the CLI result. */
export class ToolError extends Error {
  constructor(reason, detail = null) {
    super(detail ?? reason);
    this.reason = reason;
    this.detail = detail;
  }
}

/** The hours window is empty (`no-window`) or wrong (`bad-window`). */
export class WindowError extends ToolError {}

// ---- The network check (C1) ---------------------------------------------------------------------------------------------------------
// Each pattern has one character in a bracket, so the text of this file never matches its own patterns.
export const NETWORK_PATTERNS = Object.freeze([
  { name: 'fetch', pattern: /\bf[e]tch\s*\(/ },
  { name: 'node-module', pattern: /\bnode:(?:h[t]tps?|h[t]tp2|n[e]t|t[l]s|d[g]ram)\b/ },
  { name: 'module-name', pattern: /['"](?:h[t]tps?|h[t]tp2|n[e]t|t[l]s|d[g]ram)['"]/ },
  { name: 'web-socket', pattern: /\bWebS[o]cket\b/ },
  { name: 'address', pattern: /\bhtt[p]s?:\/\//i },
  { name: 'ps-web-request', pattern: /Invoke-W[e]bRequest/i },
  { name: 'ps-rest-method', pattern: /Invoke-R[e]stMethod/i },
  { name: 'ps-web-client', pattern: /Net\.W[e]bClient/i },
]);

/** The names of the network patterns that the text matches (empty for a text with no network call). */
export function findNetworkCalls(text) {
  return NETWORK_PATTERNS.filter(({ pattern }) => pattern.test(String(text))).map(({ name }) => name);
}

// ---- The window and the night -------------------------------------------------------------------------------------------------------
const pad = (n) => String(n).padStart(2, '0');
const localDate = (d) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
const isEmpty = (value) => value === undefined || value === null || (typeof value === 'string' && value.trim() === '');

function parseTime(value, key) {
  if (typeof value !== 'string') throw new WindowError('bad-window', `${key} must be a string HH:mm`);
  const m = HHMM.exec(value.trim());
  if (!m) throw new WindowError('bad-window', `${key} is not HH:mm: ${JSON.stringify(value).slice(0, 40)}`);
  return { hour: Number(m[1]), minute: Number(m[2]) };
}

/**
 * The window of the config as numbers. A missing, null or empty `windowStart` or `windowEnd` throws `WindowError('no-window')`;
 * a wrong format or `start == end` throws `WindowError('bad-window')`. An unknown key of the config is ignored.
 */
export function parseWindow(window) {
  if (isEmpty(window) || typeof window !== 'object') throw new WindowError('no-window', 'the hours window is not set');
  if (isEmpty(window.windowStart) || isEmpty(window.windowEnd)) throw new WindowError('no-window', 'windowStart or windowEnd is not set');
  const start = parseTime(window.windowStart, 'windowStart');
  const end = parseTime(window.windowEnd, 'windowEnd');
  const startMinutes = start.hour * 60 + start.minute;
  const endMinutes = end.hour * 60 + end.minute;
  if (startMinutes === endMinutes) throw new WindowError('bad-window', 'windowStart equals windowEnd');
  return {
    start: `${pad(start.hour)}:${pad(start.minute)}`,
    end: `${pad(end.hour)}:${pad(end.minute)}`,
    startHour: start.hour,
    startMinute: start.minute,
    endHour: end.hour,
    endMinute: end.minute,
    overnight: endMinutes < startMinutes,
  };
}

/** The night that starts on the local date of `day`. */
function nightStartingOn(day, w) {
  const y = day.getFullYear();
  const m = day.getMonth();
  const d = day.getDate();
  return {
    date: localDate(day),
    start: new Date(y, m, d, w.startHour, w.startMinute),
    end: new Date(y, m, d + (w.overnight ? 1 : 0), w.endHour, w.endMinute),
  };
}

const nightHolds = (night, ms) => night.start.getTime() <= ms && ms < night.end.getTime();

function validDate(value, name) {
  if (!(value instanceof Date) || Number.isNaN(value.getTime())) throw new ToolError('internal', `${name} is not a valid date`);
  return value;
}

/** The night, `{ date, start, end }` with Dates, that holds the instant, or null when the instant is outside the window. */
export function nightAt(instant, window) {
  const w = parseWindow(window);
  const ms = validDate(instant, 'instant').getTime();
  for (const back of [0, -1]) {
    const night = nightStartingOn(new Date(instant.getFullYear(), instant.getMonth(), instant.getDate() + back), w);
    if (nightHolds(night, ms)) return night;
  }
  return null;
}

// ---- The reports --------------------------------------------------------------------------------------------------------------------
const startedMs = (report) => (typeof report?.startedAt === 'string' ? Date.parse(report.startedAt) : Number.NaN);
const isProbeReport = (report) => report !== null && typeof report === 'object' && report.trigger === 'probe' && !Number.isNaN(startedMs(report));
const byStart = (a, b) => startedMs(a) - startedMs(b) || String(a.runId).localeCompare(String(b.runId));

/** The probe reports whose start lies in the night, the first run first. */
function reportsOfNight(reports, night) {
  return reports.filter((r) => isProbeReport(r) && nightHolds(night, startedMs(r))).sort(byStart);
}

/** The first probe report of the current night (a later one is the refusal of a second run, 7.7), or null: no night, no report. */
export function tonightReport(reports, now, window) {
  const night = nightAt(now, window);
  return night === null ? null : (reportsOfNight(reports, night)[0] ?? null);
}

/** True when the current night has a probe report of any result. Outside the window there is no current night: false. */
export function alreadyRanTonight(reports, now, window) {
  return tonightReport(reports, now, window) !== null;
}

/**
 * What a report says about the probe (AD-23, "Wynik"). Only an item `drift-probe` with `result: pass` gives `pass`.
 * `fail` with the reason `drift` is `drift`; `fail` with another reason is `error`; `could-not-run` keeps its reason;
 * any other result is `error`. With no item the report is `could-not-run` when its verdict is, else `error`.
 */
export function probeOutcome(report) {
  if (report === null || typeof report !== 'object') return { outcome: 'error', reason: 'bad-report' };
  const item = Array.isArray(report.items) ? report.items.find((i) => i?.id === PROBE_ITEM_ID) : undefined;
  if (!item) {
    return report.verdict === 'could-not-run' ? { outcome: 'could-not-run', reason: null } : { outcome: 'error', reason: 'no-probe-item' };
  }
  const reason = typeof item.reason === 'string' && item.reason !== '' ? item.reason : null;
  switch (item.result) {
    case 'pass':
      return { outcome: 'pass', reason: null };
    case 'fail':
      return reason === 'drift' ? { outcome: 'drift', reason: null } : { outcome: 'error', reason: reason ?? 'fail' };
    case 'could-not-run':
      return { outcome: 'could-not-run', reason };
    default:
      return { outcome: 'error', reason: 'unknown-result' };
  }
}

/** `nights` of the config as a whole number from 1 to 90; empty gives 7. */
export function normalizeNights(nights) {
  if (isEmpty(nights)) return DEFAULT_NIGHTS;
  if (!Number.isInteger(nights) || nights < 1 || nights > MAX_NIGHTS) throw new ToolError('bad-config', `nights must be a whole number from 1 to ${MAX_NIGHTS}`);
  return nights;
}

/**
 * The last `nights` finished nights, oldest first: `{ date, start, end, outcome, reason, runId }` with `start` and `end` in UTC.
 * A night with no probe report is `missed` with `runId: null`. The outcome is that of the first report of the night. The night in
 * progress has no entry until it has a report. A probe report outside every night belongs to none.
 */
export function summarize(reports, now, window, nights = DEFAULT_NIGHTS) {
  const w = parseWindow(window);
  const count = normalizeNights(nights);
  const nowMs = validDate(now, 'now').getTime();
  const list = [];
  for (let back = 0; list.length < count && back <= count + 2; back += 1) {
    const night = nightStartingOn(new Date(now.getFullYear(), now.getMonth(), now.getDate() - back), w);
    if (night.start.getTime() > nowMs) continue;
    const found = reportsOfNight(reports, night);
    if (found.length === 0 && nowMs < night.end.getTime()) continue;
    const first = found[0];
    const result = first ? probeOutcome(first) : { outcome: 'missed', reason: null };
    list.push({
      date: night.date,
      start: night.start.toISOString(),
      end: night.end.toISOString(),
      outcome: result.outcome,
      reason: result.reason,
      runId: first ? runIdOf(first) : null,
    });
  }
  return list.reverse();
}

/** The run id of a report, or null when it has none. */
const runIdOf = (report) => (typeof report.runId === 'string' && report.runId !== '' ? report.runId : null);

/** The one sentence of the alert for a night with `drift` or `error` (English: output of a script). No titles, profiles or addresses. */
export function alertText(night) {
  return `MediaStation drift probe: ${night.outcome} in run ${night.runId} (night ${night.date}).`;
}

const ALERT_OUTCOMES = new Set(['drift', 'error']);

// ---- Files --------------------------------------------------------------------------------------------------------------------------
const stripBom = (text) => (text.charCodeAt(0) === 0xfeff ? text.slice(1) : text);

/**
 * The probe reports of the folder of the runs. Only folders named like a run id count (not `tree`). A folder with no `report.json`
 * or with a report that is not a JSON object is listed in `unreadable` by name. A report of another trigger or with a bad `startedAt` is
 * skipped. A missing folder of the runs gives no reports. The tool reads files and changes none.
 */
export function readProbeReports(runsDir) {
  const reports = [];
  const unreadable = [];
  let entries;
  try {
    entries = readdirSync(runsDir, { withFileTypes: true });
  } catch {
    return { reports, unreadable };
  }
  for (const entry of entries.sort((a, b) => a.name.localeCompare(b.name))) {
    if (!entry.isDirectory() || !RUN_ID.test(entry.name)) continue;
    let report;
    try {
      report = JSON.parse(stripBom(readFileSync(join(runsDir, entry.name, 'report.json'), 'utf8')));
    } catch {
      unreadable.push(entry.name);
      continue;
    }
    if (report === null || typeof report !== 'object' || Array.isArray(report)) {
      unreadable.push(entry.name);
      continue;
    }
    if (!isProbeReport(report)) continue;
    reports.push(typeof report.runId === 'string' && report.runId !== '' ? report : { ...report, runId: entry.name });
  }
  return { reports, unreadable };
}

/** The second line of `last-alert.txt` while the toast of its alert did not show: the next call for that night calls the sink again. */
const TOAST_PENDING = 'The toast was not shown yet.';

/**
 * Writes `summary.json` (a temp file, then a rename), then `last-alert.txt` and calls `sink` for an alert of the last night whose toast
 * did not show yet. `alert`: `new` (the sink is called), `same` (`last-alert.txt` has the same text and no second line: it was shown) or
 * `none`. `toast`: what the sink returned (`shown`, `no-desktop`, `failed`, `file`), `failed` when it threw, `none` with no call. A sink
 * that returns nothing counts as `shown`. Only `shown` and `file` count as shown: then `last-alert.txt` is the text alone.
 */
export function writeSummary(outDir, summary, { sink = toastSink } = {}) {
  mkdirSync(outDir, { recursive: true });
  const summaryPath = join(outDir, 'summary.json');
  const temp = join(outDir, `summary.json.${process.pid}.tmp`);
  try {
    writeFileSync(temp, `${JSON.stringify(summary, null, 2)}\n`, 'utf8');
    renameSync(temp, summaryPath);
  } finally {
    rmSync(temp, { force: true });
  }
  const result = { summaryPath, alert: 'none', toast: 'none' };
  const last = summary.nights[summary.nights.length - 1];
  if (!last || !ALERT_OUTCOMES.has(last.outcome)) return result;
  const text = alertText(last);
  const alertPath = join(outDir, 'last-alert.txt');
  let previous = null;
  try {
    previous = readFileSync(alertPath, 'utf8').trim();
  } catch {
    previous = null;
  }
  if (previous === text) return { ...result, alert: 'same' };
  // The state goes first: a process that ends during the toast leaves the alert as not shown.
  writeFileSync(alertPath, `${text}\n${TOAST_PENDING}\n`, 'utf8');
  result.alert = 'new';
  try {
    const shown = sink({ outcome: last.outcome, runId: last.runId, date: last.date, text });
    result.toast = ['shown', 'no-desktop', 'failed', 'file'].includes(shown) ? shown : 'shown';
  } catch {
    result.toast = 'failed';
  }
  if (result.toast === 'shown' || result.toast === 'file') writeFileSync(alertPath, `${text}\n`, 'utf8');
  return result;
}

// ---- The toast ----------------------------------------------------------------------------------------------------------------------
// The text goes in the environment (`MS_DRIFT_ALERT`), not in the command line: no injection into the script. Windows PowerShell 5.1,
// because the WinRT projection of `Windows.UI.Notifications` does not load in pwsh 7. Exit 0 `shown`, 3 `no-desktop`, other `failed`.
export const TOAST_SCRIPT = [
  "$ErrorActionPreference = 'Stop'",
  `if (-not [Environment]::UserInteractive) { exit ${NO_DESKTOP_CODE} }`,
  'try {',
  '  $null = [Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime]',
  '  $null = [Windows.Data.Xml.Dom.XmlDocument, Windows.Data.Xml.Dom.XmlDocument, ContentType = WindowsRuntime]',
  '  $xml = [Windows.UI.Notifications.ToastNotificationManager]::GetTemplateContent([Windows.UI.Notifications.ToastTemplateType]::ToastText02)',
  "  $nodes = $xml.GetElementsByTagName('text')",
  "  $null = $nodes.Item(0).AppendChild($xml.CreateTextNode('MediaStation'))",
  '  $null = $nodes.Item(1).AppendChild($xml.CreateTextNode($env:MS_DRIFT_ALERT))',
  '  $toast = New-Object Windows.UI.Notifications.ToastNotification $xml',
  "  $aumid = '{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\\WindowsPowerShell\\v1.0\\powershell.exe'",
  '  [Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier($aumid).Show($toast)',
  '} catch { exit 1 }',
].join('\n');

/**
 * The default sink: a Windows toast. `deps` is for tests (`spawn`, `platform`, `env`): the real process starts only with the defaults.
 * Returns `shown`, `no-desktop` (no desktop session, or not Windows, with no process) or `failed`.
 */
export function toastSink(alert, { spawn = spawnSync, platform = process.platform, env = process.env } = {}) {
  if (platform !== 'win32') return 'no-desktop';
  const run = spawn('powershell.exe', ['-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-Command', TOAST_SCRIPT], {
    env: { ...env, MS_DRIFT_ALERT: alert.text },
    windowsHide: true,
    timeout: TOAST_TIMEOUT_MS,
  });
  if (run.error || run.status === null) return 'failed';
  if (run.status === 0) return 'shown';
  return run.status === NO_DESKTOP_CODE ? 'no-desktop' : 'failed';
}

/**
 * The sink of a test (ticket 7.11): appends `JSON.stringify(alert)` and a line break to the file `path` and returns `file`. It starts no process,
 * so `toastSink` does not run. A write that fails throws; `writeSummary` then reports `toast: failed`.
 */
export function fileSink(path) {
  return (alert) => {
    appendFileSync(path, `${JSON.stringify(alert)}\n`, 'utf8');
    return 'file';
  };
}

/** The default sink of the CLI: `fileSink` of `env.MS_DRIFT_PROBE_TOAST_FILE` when it has a value that is not empty after `trim()`, else `toastSink`. */
export function sinkFromEnv(env = process.env) {
  const path = env?.[TOAST_FILE_ENV];
  return typeof path === 'string' && path.trim() !== '' ? fileSink(path.trim()) : toastSink;
}

// ---- The CLI ------------------------------------------------------------------------------------------------------------------------
const FLAGS = { summary: ['--config', '--runs', '--out'], tonight: ['--config', '--runs'] };

function parseArgs(argv) {
  const [command, ...rest] = argv;
  if (!Object.hasOwn(FLAGS, command ?? '')) throw new ToolError('bad-argument', 'the command is `summary` or `tonight`');
  const options = {};
  for (let i = 0; i < rest.length; i += 2) {
    const flag = rest[i];
    if (!FLAGS[command].includes(flag)) throw new ToolError('bad-argument', `unknown argument for ${command}: ${String(flag).slice(0, 40)}`);
    const value = rest[i + 1];
    if (value === undefined || value.startsWith('--') || value === '') throw new ToolError('bad-argument', `${flag} needs a value`);
    if (Object.hasOwn(options, flag)) throw new ToolError('bad-argument', `${flag} given twice`);
    options[flag] = value;
  }
  return { command, config: options['--config'], runs: options['--runs'], out: options['--out'] };
}

function loadConfig(path) {
  let config;
  try {
    config = JSON.parse(stripBom(readFileSync(path, 'utf8')));
  } catch (error) {
    throw new ToolError('bad-config', `the config cannot be read: ${error instanceof Error ? error.message : error}`);
  }
  if (config === null || typeof config !== 'object' || Array.isArray(config)) throw new ToolError('bad-config', 'the config is not a JSON object');
  return config;
}

function localAppData(env) {
  const base = env.LOCALAPPDATA;
  if (typeof base !== 'string' || base === '') throw new ToolError('no-localappdata', 'LOCALAPPDATA is not set: give --runs and --out');
  return base;
}

const realOrSelf = (path) => {
  try {
    return realpathSync(path);
  } catch {
    return resolve(path);
  }
};

function inside(parent, child) {
  const rel = relative(realOrSelf(parent), realOrSelf(child));
  return rel === '' || (rel !== '..' && !rel.startsWith(`..${sep}`) && !isAbsolute(rel));
}

function run({ command, config, runs, out }, env, now, sink) {
  const settings = loadConfig(config ?? CONFIG_PATH);
  const window = { windowStart: settings.windowStart, windowEnd: settings.windowEnd };
  const w = parseWindow(window);
  const runsDir = runs ?? join(localAppData(env), 'MediaStation', 'live-runs');
  if (command === 'tonight') {
    const { reports } = readProbeReports(runsDir);
    const first = tonightReport(reports, now, window);
    return { code: CODES.done, output: { result: 'done', ranTonight: first !== null, runId: first ? runIdOf(first) : null } };
  }
  const nights = normalizeNights(settings.nights);
  const outDir = out ?? join(localAppData(env), 'MediaStation', 'drift-probe');
  if (inside(runsDir, outDir)) throw new ToolError('bad-argument', '--out must not lie in the folder of the runs');
  const { reports, unreadable } = readProbeReports(runsDir);
  const summary = {
    schemaVersion: 1,
    generatedAt: now.toISOString(),
    window: { start: w.start, end: w.end },
    unreadable,
    nights: summarize(reports, now, window, nights),
  };
  const written = writeSummary(outDir, summary, { sink });
  return {
    code: CODES.done,
    output: { result: 'done', nights: summary.nights.length, alert: written.alert, toast: written.toast, summaryPath: written.summaryPath, unreadable },
  };
}

/** The CLI as a function: `{ code, output }`, where `output` is the object the CLI prints as JSON. */
export function main({ argv, env = process.env, now = new Date(), sink } = {}) {
  try {
    return run(parseArgs(argv ?? []), env, now, sink ?? sinkFromEnv(env));
  } catch (error) {
    if (error instanceof WindowError && error.reason === 'no-window') return { code: CODES.refused, output: { result: 'refused', reason: 'no-window' } };
    if (error instanceof ToolError) return { code: CODES.error, output: { result: 'error', reason: error.reason, detail: error.detail === null ? null : error.detail.slice(0, DETAIL_MAX) } };
    const detail = String(error instanceof Error ? error.message : error).slice(0, DETAIL_MAX);
    return { code: CODES.error, output: { result: 'error', reason: 'internal', detail } };
  }
}

// Started as a script; a test imports the functions without starting it. Compared by real path.
const sameFile = (a, b) => {
  try {
    return realpathSync(a).toLowerCase() === realpathSync(b).toLowerCase();
  } catch {
    return false;
  }
};
if (process.argv[1] && sameFile(fileURLToPath(import.meta.url), resolve(process.argv[1]))) {
  const { code, output } = main({ argv: process.argv.slice(2) });
  console.log(JSON.stringify(output));
  process.exitCode = code;
}
