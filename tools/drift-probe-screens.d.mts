// Types of `drift-probe-screens.mjs` (AD-23, ticket 7.4). The name is `.d.mts` because TypeScript with `moduleResolution: bundler` does not
// read `drift-probe-screens.d.ts` for a `.mjs` module, as for `cdp.mjs`.

/** The `screens.json` of the repo. */
export const SCREENS_JSON: string;

/** The query value of the search address: a constant of the code, never typed text. */
export const SEARCH_QUERY: string;

/** Screen -> address; `{id}` is the `jbv` of the first card of the captured `/browse` page. */
export const ROUTES: Readonly<Record<string, string>>;

/** The messages of an account in use on another device (English and Polish). */
export const ACCOUNT_IN_USE_PATTERN: RegExp;

/** One entry of `screens.json`. */
export interface ScreenEntry {
  file: string;
  screen: string;
  probe: boolean;
}

export interface ProbeStep {
  screen: string;
  file: string;
  /** The path with its query; `{id}` is replaced by the id of a card. */
  path: string;
  /** True when the path has `{id}`: the step needs a captured `/browse` page. */
  needsCard?: true;
}

export interface DroppedScreen {
  file: string;
  screen: string;
  reason: 'no-address-route';
}

export interface ProbePlan {
  /** The steps in the order of the file. */
  steps: ProbeStep[];
  /** Screens with `probe: true` that no address reaches. */
  dropped: DroppedScreen[];
  /** The paths of the steps without query and repeats; `/title/{id}` is `/title/*`. Never starts with `/watch`. */
  allowedPaths: string[];
}

/** The plan of the entries with `probe: true`. Throws on a `watch` screen, on a `/watch` route and on a step with a card before any browse step. */
export function buildProbePlan(entries: readonly ScreenEntry[], options?: { routes?: Readonly<Record<string, string>> }): ProbePlan;

/** The plan of the file `path`; default the `screens.json` of the repo. */
export function loadProbePlan(path?: string): ProbePlan;

/** The `jbv` of the first card of the HTML of a `/browse` page, or null. */
export function cardIdFromBrowse(html: string): string | null;

/** The address of a step on `origin`. Throws when a step with a card finds none in `browseHtml`. */
export function resolveStepUrl(step: ProbeStep, options: { origin: string; browseHtml?: string }): string;

/** The text of the HTML: no comments, scripts, styles and tags, the basic entities decoded, white space collapsed. */
export function pageText(html: string): string;

export type ProbePage = 'ok' | 'limit' | 'account-in-use' | 'no-session' | 'other';

/** The reason of the report (AD-22): `limit` or `no-session`, null for `ok` and `other`. */
export type ProbeReason = 'limit' | 'no-session' | null;

/** The markers of a page: a member link, the profile gate, the login field and an error class. Markers in inert content do not count. */
export interface ScreenMarkers {
  member: boolean;
  gate: boolean;
  login: boolean;
  error: boolean;
}

/** The markers of the HTML of a page, the same rule that `classifyPage` uses. */
export function screenMarkers(html: string): ScreenMarkers;

/** What the captured page is, with the reason for the report. */
export function classifyPage(page: { url: string; html: string }): { page: ProbePage; reason: ProbeReason };
