// Types of `drift-probe-capture.mjs` (AD-23, ticket 7.5). The name is `.d.mts` because TypeScript with `moduleResolution: bundler` does not
// read `drift-probe-capture.d.ts` for a `.mjs` module, as for `cdp.mjs`.
import type { ProbePage, ProbePlan, ProbeStep, ScreenMarkers } from './drift-probe-screens.mjs';

/** How many folders `<stamp>` stay in the dump root, the folder of the run included. */
export const RETENTION: 7;

/** Times in ms: one screen (load and settling), the wait between two reads, one CDP command, the load event of the profile gate to the click. */
export interface CaptureLimits {
  screen: number;
  poll: number;
  call: number;
  gate: number;
}
export const LIMITS_MS: Readonly<CaptureLimits>;

/** The name of a dump folder: the UTC time of the start, `YYYYMMDDTHHMMSSZ`. */
export const STAMP: RegExp;

/** The reasons of a `could-not-run` result (the words of AD-22). */
export type CouldNotRunReason = 'not-under-runner' | 'lock' | 'busy' | 'no-profile' | 'limit' | 'no-session';

/** A fact of the entry refusals is a value or a function that gives it. */
type Fact<T> = T | (() => T);

export interface EntryFacts {
  /** The result of `runnerRefusal`: `'not-under-runner'` or null. */
  runnerRefusal?: Fact<string | null | undefined>;
  /** The result of `lockHolder`: a pid, `'unreadable'` or null. */
  lockHolder?: Fact<string | null | undefined>;
  mediaStationRunning?: Fact<boolean | undefined>;
  profileExists?: Fact<boolean | undefined>;
  profileHeld?: Fact<boolean | undefined>;
}

/** The facts of the entry refusals on this machine, each read when `entryRefusal` asks for it. `deps` replaces some checks (a seam for the tests). */
export function readFacts(context: { argv: readonly string[]; env: Record<string, string | undefined> }, deps?: Record<string, unknown>): EntryFacts;

/** The refusal before the start (the first rule that hits wins), or null. */
export function entryRefusal(facts: EntryFacts): { reason: 'not-under-runner' | 'lock' | 'busy' | 'no-profile'; detail: string } | null;

/** Null when the plan is safe to run, else the text of the problem (a `/watch` path, a file name that is not plain, no steps). */
export function checkPlan(plan: unknown): string | null;

/** The steps in the order of the capture: the steps `profiles` last. */
export function captureOrder(steps: readonly ProbeStep[]): ProbeStep[];

export interface StepVerdict {
  outcome: 'ok' | 'could-not-run' | 'error';
  reason: 'limit' | 'no-session' | 'unexpected-page' | 'unexpected-screen' | null;
  /** The name under which the HTML is written: the name of the plan, `stop-<file>` or `unexpected-<file>`. */
  save: 'screen' | 'stop' | 'unexpected';
  detail: string | null;
}

/** What a captured page means for its step. */
export function stepVerdict(step: Pick<ProbeStep, 'screen'>, classification: { page: ProbePage }, markers: Pick<ScreenMarkers, 'member' | 'gate'>): StepVerdict;

/** Removes the folders `<stamp>` beyond the `keep` newest (never `protect`); returns the names removed. Other names stay. */
export function pruneDumps(root: string, keep?: number, protect?: string | null): string[];

export interface CapturedScreen {
  screen: string;
  file: string;
  page: ProbePage;
  settled: boolean;
  bytes: number;
}

/** The part of `drift-probe.config.json` that the measurement reads (ticket 7.9). */
export interface MeasureConfig {
  devicesPath: string;
  devicesMarkers: { item: string; current: string; active: string };
  [key: string]: unknown;
}

/** The facts of a devices page: numbers only, no text of the page. */
export interface DevicesFacts {
  known: boolean;
  devices: number;
  activeDevices: number;
  currentRows: number;
  currentActive: boolean;
}

/** The block `measure` of the result of `--measure`: numbers and words of a closed list, never a name. */
export interface MeasureBlock {
  devicesPath: string;
  devicesKnown: boolean;
  devices: number;
  activeDevices: number;
  currentRows: number;
  occupiesScreen: 'yes' | 'no' | 'unknown';
  billboardVideo: boolean;
  domOk: boolean;
}

/** The config of the measurement: the file beside the module, or `path`. Throws when the file cannot be read or is not JSON. */
export function readMeasureConfig(path?: string): unknown;

/** Null when the config can run the measurement, else the text of the problem. */
export function checkMeasureConfig(config: unknown): string | null;

/** The plan of the probe with the step `devices` after `browse` and its path in `allowedPaths`; the input is not changed. */
export function buildMeasurePlan(plan: ProbePlan, config: MeasureConfig): ProbePlan;

/** The rows of a devices page and how many are active or the row of this session. */
export function devicesFacts(html: string, markers: MeasureConfig['devicesMarkers']): DevicesFacts;

/** `yes`, `no` (only with proof) or `unknown`. */
export function occupiesScreen(facts: DevicesFacts): 'yes' | 'no' | 'unknown';

/** Whether the HTML of `/browse` has a `video` element that the page shows. */
export function billboardVideo(html: string): boolean;

/** The field `gate` of the result. */
export interface GateLog {
  seen: boolean;
  clicks: 0 | 1;
  word: 'no-target' | 'moved' | 'click-failed' | 'still-gate' | 'other-page' | 'gate-again' | 'left-paths' | null;
}

export interface CaptureResult {
  result: 'captured' | 'could-not-run' | 'error';
  reason: string | null;
  detail: string | null;
  browseCaptured: boolean;
  /** The local folder `raw` of the run, or null when the run made none. */
  dumpDir: string | null;
  screens: CapturedScreen[];
  counts: { planned: number; captured: number };
  dropped: ProbePlan['dropped'];
  /** The profile gate (AD-23): whether the step `browse` met it, the clicks, and the word of a gate that could not be passed. */
  gate: GateLog;
  /** Only with `--measure`. */
  measure?: MeasureBlock;
}

export interface CaptureOptions {
  plan?: ProbePlan;
  /** The config of the measurement; with it the result has the block `measure`. */
  measure?: MeasureConfig | null;
  source?: string;
  root?: string;
  open?: (options: Record<string, unknown>) => Promise<{ cdp: any; profileDir: string; port: number; close: () => Promise<boolean> }>;
  launcher?: Record<string, unknown>;
  edgePath?: string;
  tempRoot?: string;
  now?: () => Date;
  limits?: Partial<CaptureLimits>;
}

/** The capture of the plan on a copy of the profile. Never throws: an error is a result. */
export function capture(options?: CaptureOptions): Promise<CaptureResult>;

export interface MainDeps extends Omit<CaptureOptions, 'plan' | 'measure'> {
  facts?: EntryFacts;
  /** The config of `--measure` (default: the file beside the module). */
  config?: unknown;
  plan?: ProbePlan;
  out?: (text: string) => void;
  env?: Record<string, string | undefined>;
}

/** Runs the CLI: prints one JSON object. Code 0 `captured`, 2 `could-not-run`, 1 `error`. */
export function main(argv: readonly string[], deps?: MainDeps): Promise<{ code: 0 | 1 | 2; result: CaptureResult }>;
