// The screens of the drift probe (AD-23, ticket 7.4): which pages the probe visits and how it reads the page it got. Pure functions for
// ticket 7.5 (the capture) and 7.7 (the report). The module writes no file, starts no process and reads no network: no Edge, no CDP
// client, no account. It reads `screens.json` only through `loadProbePlan`, and works on the text of the HTML like
// `web/scripts/sanitize-fixture.mjs` (no DOM library).
//
//   buildProbePlan(entries)      the steps of the probe from the entries of `screens.json` with `probe: true` (C1: never `/watch`)
//   loadProbePlan(path)          the same for the file; default the `screens.json` of the repo
//   cardIdFromBrowse(html)       the `jbv` of the first card of a captured `/browse` page
//   resolveStepUrl(step, ...)    the address of a step (a route is an address: `account-read` sends no `Input.*`)
//   classifyPage({ url, html })  `ok`, `limit`, `account-in-use`, `no-session` or `other`, with the reason of the report (AD-22)
//   screenMarkers(html)          `{ member, gate, login, error }`: the markers that `classifyPage` reads (ticket 7.5, DW-528)
import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { LIMIT_PATTERN } from './netflix-probe-common.mjs';

export const SCREENS_JSON = join(dirname(fileURLToPath(import.meta.url)), '..', 'web', 'page', 'drivers', 'netflix', 'fixtures', 'screens.json');

// The query of the search page is a constant of the code, never typed text (`account-read` sends no `Input.*`). `/search?q=1` is the
// address that the fixtures of the repo treat as normal (`fixture-guard.test.ts`).
export const SEARCH_QUERY = '1';

// Screen -> address. `{id}` is the `jbv` of the first card of the captured `/browse` page (`cardIdFromBrowse`). A screen of the
// file with `probe: true` and no entry here is dropped with the reason `no-address-route`. The sources of the routes are the
// constants of `driver.ts`: `BROWSE_PATH`, `PROFILES_GATE_PATH`, `SEARCH_PATH`, `TITLE_PATH`.
export const ROUTES = Object.freeze({
  browse: '/browse',
  modal: '/browse?jbv={id}',
  profiles: '/ProfilesGate',
  search: `/search?q=${SEARCH_QUERY}`,
  title: '/title/{id}',
});

// The messages of Netflix for an account that is in use on another device (survey [30]) and their Polish forms. It is checked before
// `LIMIT_PATTERN`, because the English text matches both. There is no real capture of the Polish message: the fixture is synthetic.
export const ACCOUNT_IN_USE_PATTERN = /in use on another|używan\p{L}* na innym|konto[^.]{0,40}w użyciu/iu;

const LANGUAGE_PREFIX = /^\/[a-z]{2}(-[a-z]{2})?(?=\/|$)/i;
const WATCH_PATH = /^\/watch(\/|$)/i;
const LOGIN_PATH = /^\/login(\/|$)/i;
const ERROR_CLASSES = ['error-page', 'nfp-fatal-error-view', 'watch-video--error-view'];
const GATE_UIA = ['profile-gate-screen', 'profile-selector'];
const MEMBER_UIA = 'nav-home';
const LOGIN_FIELD_UIA = 'field-userLoginId';
const ANCHOR = /<a\b(?:[^>"']|"[^"]*"|'[^']*')*>/gi;
// A tag whose attribute values may hold a `>` (`aria-label="a > b"`).
const TAG = /<(?:[^>"']|"[^"]*"|'[^']*')*>/g;
const NAMED_ENTITIES ={ amp: '&', lt: '<', gt: '>', quot: '"', apos: "'", nbsp: ' ' };

function withoutLanguage(path) {
  return path.replace(LANGUAGE_PREFIX, '');
}

function isWatchPath(path) {
  return WATCH_PATH.test(withoutLanguage(path.split('?')[0]));
}

// The HTML without comments, `script`, `style`, `noscript` and `template`: what the page shows is not in them, and a marker string
// inside them (a template, a JSON blob) must not count as a marker. One pass from left to right: whichever starts first wins, so a
// `<!--` inside a script does not open a comment that eats the page up to the next `-->`. The tag name must end at a space, `>` or
// `/`, so a custom element such as `<style-x>` is not inert.
const INERT = /<!--[\s\S]*?-->|<(script|style|noscript|template)(?=[\s>/])[\s\S]*?<\/\1\s*>/gi;

function withoutInertContent(html) {
  return String(html).replace(INERT, ' ');
}

function describeEntry(entry) {
  return `${JSON.stringify(entry?.file)} (screen ${JSON.stringify(entry?.screen)})`;
}

// The plan of the probe. `entries` is the array of `screens.json`: `{ file, screen, probe }`. Only the entries with `probe: true` count, in
// the order of the file. `routes` is a seam for the tests; the default is `ROUTES`. Throws on a `watch` screen with `probe: true`, on
// a route that is a `/watch` path and on a step that needs a card before any `browse` step has been captured.
export function buildProbePlan(entries, { routes = ROUTES } = {}) {
  if (!Array.isArray(entries)) throw new Error('drift-probe-screens: the entries of screens.json must be an array');
  const steps = [];
  const dropped = [];
  for (const entry of entries) {
    if (entry === null || typeof entry !== 'object' || typeof entry.file !== 'string' || typeof entry.screen !== 'string' || typeof entry.probe !== 'boolean') {
      throw new Error(`drift-probe-screens: an entry of screens.json must be { file, screen, probe } (got ${JSON.stringify(entry)})`);
    }
    if (!entry.probe) continue;
    if (entry.screen === 'watch') throw new Error(`drift-probe-screens: ${describeEntry(entry)} has probe: true, but the probe never opens /watch (AD-23, C1)`);
    const route = routes[entry.screen];
    if (typeof route !== 'string') {
      dropped.push({ file: entry.file, screen: entry.screen, reason: 'no-address-route' });
      continue;
    }
    if (isWatchPath(route)) throw new Error(`drift-probe-screens: the route ${JSON.stringify(route)} of screen ${JSON.stringify(entry.screen)} is a /watch path (AD-23, C1)`);
    const needsCard = route.includes('{id}');
    if (needsCard && !steps.some((step) => step.screen === 'browse')) {
      throw new Error(`drift-probe-screens: ${describeEntry(entry)} needs the id of a card, but no browse step comes before it in screens.json`);
    }
    steps.push(needsCard ? { screen: entry.screen, file: entry.file, path: route, needsCard: true } : { screen: entry.screen, file: entry.file, path: route });
  }
  const allowedPaths = [];
  for (const step of steps) {
    const allowed = step.path.split('?')[0].replace('{id}', '*');
    if (!allowedPaths.includes(allowed)) allowedPaths.push(allowed);
  }
  return { steps, dropped, allowedPaths };
}

// The plan of the file `path` (default: the `screens.json` of the repo).
export function loadProbePlan(path = SCREENS_JSON) {
  return buildProbePlan(JSON.parse(readFileSync(path, 'utf8')));
}

// The `jbv` of the first card (`a[data-uia$="-card"]` with `href` `...jbv=<digits>`, in document order) of the HTML of a `/browse` page,
// or null when the page has none.
export function cardIdFromBrowse(html) {
  // A card inside a comment, a script or a template is not on the page.
  for (const tag of withoutInertContent(html).match(ANCHOR) ?? []) {
    if (!/\sdata-uia\s*=\s*(["'])[^"']*-card\1/i.test(tag)) continue;
    // `&amp;` too: the outer HTML of the DOM escapes the `&` of an attribute. The id ends at a non-word character (no `jbv=12abc`).
    const href = /\shref\s*=\s*(["'])[^"']*?(?:[?&]|&amp;)jbv=(\d+)(?!\w)/i.exec(tag);
    if (href) return href[2];
  }
  return null;
}

// The address of a step on `origin`. A step with a card takes the id from `browseHtml`, the HTML of the captured `/browse` page; with no
// card there, it throws (the probe must not guess an address).
export function resolveStepUrl(step, { origin, browseHtml } = {}) {
  if (typeof origin !== 'string' || origin === '') throw new Error('drift-probe-screens: resolveStepUrl needs an origin');
  if (!step.needsCard) return `${origin}${step.path}`;
  const id = cardIdFromBrowse(browseHtml ?? '');
  if (id === null) throw new Error(`drift-probe-screens: no card with a jbv id on the captured browse page for screen ${JSON.stringify(step.screen)}`);
  return `${origin}${step.path.replace('{id}', id)}`;
}

// The text of the page: no comments, `script`, `style`, `noscript` and tags; the basic entities decoded; white space collapsed.
export function pageText(html) {
  return withoutInertContent(html)
    .replace(TAG, ' ')
    .replace(/&(#x[0-9a-f]+|#\d+|[a-z]+);/gi, (whole, name) => {
      if (name[0] === '#') {
        const code = name[1] === 'x' || name[1] === 'X' ? Number.parseInt(name.slice(2), 16) : Number.parseInt(name.slice(1), 10);
        return Number.isInteger(code) && code > 0 && code <= 0x10ffff ? String.fromCodePoint(code) : ' ';
      }
      return NAMED_ENTITIES[name.toLowerCase()] ?? whole;
    })
    .replace(/\s+/g, ' ')
    .trim();
}

// The tags of the HTML. The markers are attributes, so they are looked for only inside tags: the outer HTML of the DOM does not escape
// a quote in a text node, so the visible text `class="error-page"` must not count as a marker.
function tagsOf(html) {
  return html.match(TAG) ?? [];
}

function uiaPattern(values) {
  return new RegExp(`\\sdata-uia\\s*=\\s*(["'])(?:${values.map((value) => value.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')).join('|')})\\1`, 'i');
}

const GATE_UIA_PATTERN = uiaPattern(GATE_UIA);
const MEMBER_UIA_PATTERN = uiaPattern([MEMBER_UIA]);
const LOGIN_FIELD_UIA_PATTERN = uiaPattern([LOGIN_FIELD_UIA]);

function hasUia(html, pattern) {
  return tagsOf(html).some((tag) => pattern.test(tag));
}

function hasErrorMarker(html) {
  for (const tag of tagsOf(html)) {
    for (const match of tag.matchAll(/\sclass\s*=\s*(["'])(.*?)\1/gis)) {
      if (match[2].split(/\s+/).some((name) => ERROR_CLASSES.includes(name))) return true;
    }
  }
  return false;
}

// The markers of the page, found in HTML that has no inert content already (`withoutInertContent`).
function markersOfSource(source) {
  return {
    member: hasMemberLink(source),
    gate: hasUia(source, GATE_UIA_PATTERN),
    login: hasUia(source, LOGIN_FIELD_UIA_PATTERN),
    error: hasErrorMarker(source),
  };
}

// The markers of the HTML of a page, the same rule that `classifyPage` uses (DW-528: the capture checks that the page of a step is the
// screen the step expects, not only that it is `ok`):
//   `member`  `a[data-uia="nav-home"]`, the link of a signed-in profile;
//   `gate`    `profile-gate-screen` or `profile-selector`, the profile gate;
//   `login`   the login field `field-userLoginId`;
//   `error`   one of the error classes of Netflix.
// A marker in a comment, `script`, `style`, `noscript` or `template` does not count. The address of the page is not read here.
export function screenMarkers(html) {
  return markersOfSource(withoutInertContent(html));
}

// What the captured page is (the first rule that hits wins, the same markers as `recognizeScreen` of `driver.ts`):
//   `ok`              a member page (`nav-home`) or the profile gate, with no limit text;
//   `no-session`      `/login` or the login field with no error marker, reason `no-session` (before the limit text: the plan text of a
//                     logged-out page, such as "Watch on more screens", matches `LIMIT_PATTERN`);
//   `limit`           the text of `LIMIT_PATTERN`, reason `limit`;
//   `account-in-use`  the text of `ACCOUNT_IN_USE_PATTERN`, reason `limit`;
//   `no-session`      `/login` or the login field with an error marker and no limit text, reason `no-session`;
//   `other`           anything else, reason null (the offline evaluation of 7.1 and 7.7 turns it into `error`).
// The text of a limit counts only with an error marker or outside a member page: a title with such a sentence on `/browse` is no limit.
export function classifyPage({ url, html }) {
  const source = withoutInertContent(html);
  let path = '';
  try {
    path = withoutLanguage(new URL(url, 'https://www.netflix.com').pathname);
  } catch {
    // An address that `URL` cannot parse has no path; the markup decides.
  }
  const markers = markersOfSource(source);
  const errorMarker = markers.error;
  const memberPage = markers.member || markers.gate;
  const loginPage = LOGIN_PATH.test(path) || markers.login;
  if (loginPage && !errorMarker) return { page: 'no-session', reason: 'no-session' };
  if (errorMarker || !memberPage) {
    const text = pageText(source);
    if (ACCOUNT_IN_USE_PATTERN.test(text)) return { page: 'account-in-use', reason: 'limit' };
    if (LIMIT_PATTERN.test(text)) return { page: 'limit', reason: 'limit' };
  }
  if (loginPage) return { page: 'no-session', reason: 'no-session' };
  if (errorMarker) return { page: 'other', reason: null };
  if (memberPage) return { page: 'ok', reason: null };
  return { page: 'other', reason: null };
}

// `a[data-uia="nav-home"]`: the link itself, not any element with that value.
function hasMemberLink(html) {
  return (html.match(ANCHOR) ?? []).some((tag) => MEMBER_UIA_PATTERN.test(tag));
}
