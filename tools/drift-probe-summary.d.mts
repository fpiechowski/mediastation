// Types of `drift-probe-summary.mjs` (AD-23, ticket 7.6). The name is `.d.mts` because TypeScript with `moduleResolution: bundler` does not
// read `drift-probe-summary.d.ts` for a `.mjs` module, as for `cdp.mjs`.

/** The `tools/drift-probe.config.json` of the repo. */
export const CONFIG_PATH: string;
export const DEFAULT_NIGHTS: number;
export const MAX_NIGHTS: number;
/** The `id` of the item of the probe in a report of a run. */
export const PROBE_ITEM_ID: string;

/** An error with the `reason` of the CLI result. */
export class ToolError extends Error {
  reason: string;
  detail: string | null;
  constructor(reason: string, detail?: string | null);
}

/** The hours window is empty (`reason: 'no-window'`) or wrong (`reason: 'bad-window'`). */
export class WindowError extends ToolError {}

export interface NetworkPattern {
  name: string;
  pattern: RegExp;
}

/** The patterns of a network call (C1). */
export const NETWORK_PATTERNS: readonly NetworkPattern[];

/** The names of the network patterns that the text matches. */
export function findNetworkCalls(text: string): string[];

/** The window of the config: `HH:mm` in local time. Other keys of the config are ignored. */
export interface WindowConfig {
  windowStart?: string | null;
  windowEnd?: string | null;
}

export interface ParsedWindow {
  start: string;
  end: string;
  startHour: number;
  startMinute: number;
  endHour: number;
  endMinute: number;
  /** True when the end is earlier than the start: the night ends on the next date. */
  overnight: boolean;
}

/** Throws `WindowError` (`no-window` or `bad-window`). */
export function parseWindow(window: WindowConfig | null | undefined): ParsedWindow;

export interface Night {
  /** The local date on which the night starts, `YYYY-MM-DD`. */
  date: string;
  start: Date;
  end: Date;
}

/** The night that holds the instant, or null outside the window. */
export function nightAt(instant: Date, window: WindowConfig): Night | null;

/** One report of a run (`report.json`, AD-22); only the fields the tool reads are typed. */
export interface RunReport {
  runId?: string;
  trigger?: string;
  startedAt?: string;
  verdict?: string;
  items?: Array<{ id?: string; result?: string; reason?: string | null }>;
  [key: string]: unknown;
}

/** The first probe report of the current night, or null. */
export function tonightReport(reports: readonly RunReport[], now: Date, window: WindowConfig): RunReport | null;

/** True when the current night has a probe report of any result. */
export function alreadyRanTonight(reports: readonly RunReport[], now: Date, window: WindowConfig): boolean;

export type ProbeOutcome = 'pass' | 'drift' | 'error' | 'could-not-run';
export type NightOutcome = ProbeOutcome | 'missed';

export function probeOutcome(report: RunReport | null): { outcome: ProbeOutcome; reason: string | null };

/** A whole number from 1 to 90; empty gives 7. Throws `ToolError('bad-config')`. */
export function normalizeNights(nights: unknown): number;

export interface NightSummary {
  date: string;
  /** UTC, `toISOString()`. */
  start: string;
  end: string;
  outcome: NightOutcome;
  reason: string | null;
  /** Null for a `missed` night. */
  runId: string | null;
}

/** The last finished nights, oldest first. */
export function summarize(reports: readonly RunReport[], now: Date, window: WindowConfig, nights?: number | null): NightSummary[];

/** The one sentence of the alert for a night with `drift` or `error`. */
export function alertText(night: Pick<NightSummary, 'outcome' | 'runId' | 'date'>): string;

/** The probe reports of the folder of the runs, and the folders (by name) with a report that cannot be read. */
export function readProbeReports(runsDir: string): { reports: RunReport[]; unreadable: string[] };

export interface Alert {
  outcome: 'drift' | 'error';
  runId: string | null;
  date: string;
  text: string;
}

export type ToastResult = 'shown' | 'no-desktop' | 'failed' | 'file';
export type Sink = (alert: Alert) => ToastResult | void;

export interface SummaryFile {
  schemaVersion: 1;
  generatedAt: string;
  window: { start: string; end: string };
  unreadable: string[];
  nights: NightSummary[];
}

/** Writes `summary.json`, then `last-alert.txt` and calls the sink for an alert whose toast did not show yet. */
export function writeSummary(
  outDir: string,
  summary: SummaryFile,
  options?: { sink?: Sink },
): { summaryPath: string; alert: 'new' | 'same' | 'none'; toast: ToastResult | 'none' };

/** The script of the toast (Windows PowerShell 5.1); the text of the alert is in `MS_DRIFT_ALERT`. */
export const TOAST_SCRIPT: string;

export interface ToastDeps {
  spawn?: (command: string, args: string[], options: object) => { error?: Error; status: number | null };
  platform?: string;
  env?: Record<string, string | undefined>;
}

/** The default sink: a Windows toast. */
export function toastSink(alert: Alert, deps?: ToastDeps): ToastResult;

/** The environment variable of the toast seam of a test (ticket 7.11): a file that gets the alert instead of a toast. */
export const TOAST_FILE_ENV: 'MS_DRIFT_PROBE_TOAST_FILE';

/** The sink of a test: appends the alert as one JSON line to `path`, starts no process and returns `file`. */
export function fileSink(path: string): Sink;

/** `fileSink` of the file in `env.MS_DRIFT_PROBE_TOAST_FILE` when it is not empty, else `toastSink`. */
export function sinkFromEnv(env?: Record<string, string | undefined>): Sink;

export interface MainResult {
  code: 0 | 1 | 2;
  output: Record<string, unknown>;
}

export function main(options: { argv: string[]; env?: Record<string, string | undefined>; now?: Date; sink?: Sink }): MainResult;
