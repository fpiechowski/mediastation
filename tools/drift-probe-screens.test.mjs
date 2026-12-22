// Tests of `drift-probe-screens.mjs` (AD-23, ticket 7.4) without a browser or an account: the plan of the probe from `screens.json` (rows
// R4-P1..R4-P6 of the matrix of the plan) and the class of a captured page (rows R6-C1..R6-C7). The copies of `screens.json` live in
// a temp folder and the changed HTML only in memory: no test writes into the repo.
//   node --test tools/drift-probe-screens.test.mjs
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { accountReadAllows } from './cdp.mjs';
import { ACCOUNT_IN_USE_PATTERN, ROUTES, SCREENS_JSON, buildProbePlan, cardIdFromBrowse, classifyPage, loadProbePlan, pageText, resolveStepUrl, screenMarkers } from './drift-probe-screens.mjs';
import { LIMIT_PATTERN } from './netflix-probe-common.mjs';

const FIXTURES = dirname(SCREENS_JSON);
const SYNTHETIC = join(dirname(fileURLToPath(import.meta.url)), 'fixtures', 'drift-probe-account-in-use.synthetic.html');
const ORIGIN = 'https://www.netflix.com';
const fixture = (name) => readFileSync(join(FIXTURES, name), 'utf8');
const entries = () => JSON.parse(readFileSync(SCREENS_JSON, 'utf8'));
const withEntries = (change) => entries().map((entry) => ({ ...entry, ...(change[entry.file] ?? {}) }));

// A copy of `screens.json` in a temp folder, loaded by `loadProbePlan` and removed at once.
function planOfCopy(copy) {
  const dir = mkdtempSync(join(tmpdir(), 'drift-probe-screens-'));
  try {
    const path = join(dir, 'screens.json');
    writeFileSync(path, JSON.stringify(copy));
    return loadProbePlan(path);
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
}

test('R4-P1: the plan of the repo has the five browse screens in the order of the file and no watch path', () => {
  const plan = loadProbePlan();
  assert.deepEqual(plan.steps.map((step) => step.screen), ['browse', 'modal', 'profiles', 'search', 'title']);
  assert.deepEqual(plan.steps.map((step) => step.file), ['browse.html', 'modal.html', 'profiles.html', 'search.html', 'title.html']);
  assert.deepEqual(plan.dropped, []);
  assert.deepEqual(plan.allowedPaths, ['/browse', '/ProfilesGate', '/search', '/title/*']);
  assert.ok(plan.allowedPaths.every((path) => !path.startsWith('/watch')));
});

test('R4-P1: the module reads the file only when it is asked to (the plan of entries equals the plan of the file)', () => {
  assert.deepEqual(buildProbePlan(entries()), loadProbePlan());
});

test('R4-P2: only the entries with probe: true count, each on its own place in the file', () => {
  const plan = planOfCopy(withEntries({ 'search.html': { probe: false }, 'browse-progress-row.html': { probe: true } }));
  assert.deepEqual(plan.steps.map((step) => step.file), ['browse-progress-row.html', 'browse.html', 'modal.html', 'profiles.html', 'title.html']);
  assert.deepEqual(plan.steps.slice(0, 2).map((step) => step.screen), ['browse', 'browse']);
  assert.ok(!plan.steps.some((step) => step.screen === 'search'));
  assert.deepEqual(plan.allowedPaths, ['/browse', '/ProfilesGate', '/title/*']);
});

test('R4-P3: a watch screen with probe: true is an error that names watch, not a silent skip', () => {
  assert.throws(() => planOfCopy(withEntries({ 'watch.html': { probe: true } })), /watch/);
  assert.throws(() => buildProbePlan(withEntries({ 'watch-bar.html': { probe: true } })), /watch/);
});

test('R4-P4: a route that is a /watch path is an error, also with a language prefix or a query', () => {
  assert.throws(() => buildProbePlan(entries(), { routes: { ...ROUTES, browse: '/watch/1' } }), /\/watch/);
  assert.throws(() => buildProbePlan(entries(), { routes: { ...ROUTES, browse: '/pl/watch/1' } }), /\/watch/);
  assert.throws(() => buildProbePlan(entries(), { routes: { ...ROUTES, profiles: '/watch?x=1' } }), /\/watch/);
  // The route of a screen that is not in the plan does not count.
  assert.doesNotThrow(() => buildProbePlan(withEntries({ 'search.html': { probe: false } }), { routes: { ...ROUTES, search: '/watch/1' } }));
});

test('R4-P5: a screen with probe: true and no address route is dropped with its reason', () => {
  const plan = planOfCopy(withEntries({ 'error.html': { probe: true } }));
  assert.deepEqual(plan.dropped, [{ file: 'error.html', screen: 'error', reason: 'no-address-route' }]);
  assert.ok(!plan.steps.some((step) => step.screen === 'error'));
  assert.deepEqual(plan.allowedPaths, ['/browse', '/ProfilesGate', '/search', '/title/*']);
});

test('R4-P5: an entry that is no { file, screen, probe } is an error', () => {
  assert.throws(() => buildProbePlan({}), /array/);
  assert.throws(() => buildProbePlan([{ file: 'x.html', screen: 'browse' }]), /file, screen, probe/);
  assert.throws(() => buildProbePlan([null]), /file, screen, probe/);
});

test('R4-P6: the address of a step comes from the card of the captured browse page and passes the list of account-read', () => {
  const plan = loadProbePlan();
  const browseHtml = fixture('browse.html');
  const urls = Object.fromEntries(plan.steps.map((step) => [step.screen, resolveStepUrl(step, { origin: ORIGIN, browseHtml })]));
  assert.deepEqual(urls, {
    browse: 'https://www.netflix.com/browse',
    modal: 'https://www.netflix.com/browse?jbv=1',
    profiles: 'https://www.netflix.com/ProfilesGate',
    search: 'https://www.netflix.com/search?q=1',
    title: 'https://www.netflix.com/title/1',
  });
  const list = { origin: ORIGIN, allowedPaths: plan.allowedPaths };
  for (const [screen, url] of Object.entries(urls)) assert.equal(accountReadAllows(url, list), true, `${screen}: ${url}`);
  assert.equal(accountReadAllows('https://www.netflix.com/watch/1', list), false);
  assert.equal(accountReadAllows('https://www.netflix.com/title/', list), false);
});

test('R4-P6: a step with a card and a page with no card is an error, never a guessed address', () => {
  const plan = loadProbePlan();
  const modal = plan.steps.find((step) => step.screen === 'modal');
  assert.throws(() => resolveStepUrl(modal, { origin: ORIGIN, browseHtml: fixture('profiles.html') }), /card/);
  assert.throws(() => resolveStepUrl(modal, { origin: ORIGIN }), /card/);
  assert.throws(() => resolveStepUrl(plan.steps[0], {}), /origin/);
});

test('R4-P6: a step with a card before any browse step has no page to take the id from', () => {
  assert.throws(() => buildProbePlan(withEntries({ 'browse.html': { probe: false } })), /browse step/);
  const reordered = [entries().find((entry) => entry.file === 'title.html'), ...entries().filter((entry) => entry.file !== 'title.html')];
  assert.throws(() => buildProbePlan(reordered), /browse step/);
});

test('R4-P6: cardIdFromBrowse takes the first card in document order and only a card with a jbv id', () => {
  assert.equal(cardIdFromBrowse(fixture('browse.html')), '1');
  assert.equal(cardIdFromBrowse('<a data-uia="x-card" href="/title/9">a</a><a data-uia="standard-card" href="/browse?foo=1&jbv=77" aria-label="a > b">b</a>'), '77');
  assert.equal(cardIdFromBrowse('<a data-uia="progress-card" href="/browse?jbv=abc">a</a><div data-uia="standard-card" href="/browse?jbv=5"></div>'), null);
  assert.equal(cardIdFromBrowse(''), null);
  // The outer HTML of the DOM escapes the `&` of an attribute; an id with trailing characters is no id.
  assert.equal(cardIdFromBrowse('<a data-uia="standard-card" href="/browse?foo=1&amp;jbv=88">a</a>'), '88');
  assert.equal(cardIdFromBrowse('<a data-uia="standard-card" href="/browse?jbv=12abc">a</a><a data-uia="standard-card" href="/browse?jbv=13&amp;x=1">b</a>'), '13');
  // A card inside a comment or a script is not on the page.
  assert.equal(cardIdFromBrowse('<!-- <a data-uia="standard-card" href="/browse?jbv=5">x</a> --><script>var c = \'<a data-uia="standard-card" href="/browse?jbv=6">\';</script><a data-uia="standard-card" href="/browse?jbv=7">y</a>'), '7');
});

test('R4-P6: cardIdFromBrowse gives the jbv that the live checks read, for each known shape of a card href', () => {
  // The fixtures have only the `/browse?jbv=` href that the sanitizer writes; a live card links to `/watch/<id>?...jbv=` too
  // (`netflix-probe-common.test.mjs`). The live checks read the id with `URL.searchParams` (`netflix-probe-common.mjs`).
  const hrefs = [
    '/watch/1?jbv=81234567',
    '/watch/1?tctx=0%2C0%2C&amp;jbv=81234567',
    '/browse?jbv=81234567',
    '/browse?a=1&amp;jbv=81234567&amp;b=2',
    '/title/81234567?jbv=81234567&amp;s=a',
  ];
  for (const href of hrefs) {
    const expected = new URL(href.replaceAll('&amp;', '&'), ORIGIN).searchParams.get('jbv');
    assert.equal(cardIdFromBrowse(`<a class="x" data-uia="progress-card" href="${href}">a</a>`), expected, href);
  }
});

test('R6-C1: the healthy screens of the repo are ok, with no reason', () => {
  const routes = { 'browse.html': '/browse', 'modal.html': '/browse?jbv=1', 'profiles.html': '/ProfilesGate', 'search.html': '/search?q=1', 'title.html': '/title/1' };
  for (const [file, path] of Object.entries(routes)) {
    assert.deepEqual(classifyPage({ url: `${ORIGIN}${path}`, html: fixture(file) }), { page: 'ok', reason: null }, file);
  }
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/pl/browse`, html: fixture('browse.html') }), { page: 'ok', reason: null });
});

test('R6-C2: the limit page is a limit with the reason limit', () => {
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/watch/1`, html: fixture('limit.html') }), { page: 'limit', reason: 'limit' });
});

test('R6-C3: the login page is no-session with the reason no-session', () => {
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/login`, html: fixture('login.html') }), { page: 'no-session', reason: 'no-session' });
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/pl/login`, html: '<html><body></body></html>' }), { page: 'no-session', reason: 'no-session' });
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/browse`, html: fixture('login.html') }), { page: 'no-session', reason: 'no-session' });
});

test('R6-C4: the page "account in use" is account-in-use with the reason limit, in Polish and in English', () => {
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/browse`, html: readFileSync(SYNTHETIC, 'utf8') }), { page: 'account-in-use', reason: 'limit' });
  const english = fixture('limit.html').replace('Zbyt wiele osób korzysta teraz z Twojego konta.', 'Your account is in use on another device.');
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/watch/1`, html: english }), { page: 'account-in-use', reason: 'limit' });
  assert.ok(LIMIT_PATTERN.test('Your account is in use on another device'), 'the English text matches both, so the class is checked first');
  assert.ok(ACCOUNT_IN_USE_PATTERN.test('Konto jest w użyciu'));
});

test('R6-C5: a page with no known marker and no limit text is other, with no reason', () => {
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/something`, html: '<html><body><p>Hello</p></body></html>' }), { page: 'other', reason: null });
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/something`, html: '' }), { page: 'other', reason: null });
  assert.throws(() => new URL('https://'), 'the address of this case is one that URL cannot parse');
  assert.deepEqual(classifyPage({ url: 'https://', html: '<div class="error-page"><h1>Oops</h1></div>' }), { page: 'other', reason: null });
});

test('R6-C6: the limit page with an empty heading is no limit', () => {
  const empty = fixture('limit.html').replace(/<h1>.*<\/h1>/, '<h1></h1>');
  assert.notEqual(empty, fixture('limit.html'));
  const result = classifyPage({ url: `${ORIGIN}/watch/1`, html: empty });
  assert.notEqual(result.page, 'limit');
  assert.deepEqual(result, { page: 'other', reason: null });
});

test('R6-C7: the text of a limit in the content of a member page is no limit', () => {
  const html = fixture('browse.html').replace('Tytuł 1', 'Zbyt wiele osób, Your account is in use on another device');
  assert.notEqual(html, fixture('browse.html'));
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/browse`, html }), { page: 'ok', reason: null });
  // The fixture has no text node: the wording in the visible text of a card is what the row means.
  const inText = fixture('browse.html').replace('</body>', '<p>Zbyt wiele osób</p><p>Your account is in use on another device</p><p>Too many people</p></body>');
  assert.notEqual(inText, fixture('browse.html'));
  assert.ok(LIMIT_PATTERN.test(pageText(inText)), 'the visible text holds the wording');
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/browse`, html: inText }), { page: 'ok', reason: null });
  const gateText = fixture('profiles.html').replace('</body>', '<p>Too many people</p></body>');
  assert.notEqual(gateText, fixture('profiles.html'));
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/ProfilesGate`, html: gateText }), { page: 'ok', reason: null });
  const inLabel = fixture('browse.html').replace('<a data-uia="progress-card"', '<a data-uia="progress-card" title="too many people"');
  assert.notEqual(inLabel, fixture('browse.html'));
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/browse`, html: inLabel }), { page: 'ok', reason: null });
});

test('a member page with an error marker and no limit text is other, for each marker class', () => {
  for (const name of ['error-page', 'nfp-fatal-error-view', 'watch-video--error-view']) {
    const html = fixture('browse.html').replace('</body>', `<div class="x ${name}"><h1>Coś poszło nie tak</h1></div></body>`);
    assert.notEqual(html, fixture('browse.html'));
    assert.deepEqual(classifyPage({ url: `${ORIGIN}/browse`, html }), { page: 'other', reason: null }, name);
  }
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/browse`, html: fixture('browse.html').replace('</body>', '<div class="my-error-page-x"></div></body>') }), { page: 'ok', reason: null }, 'a class name that only contains the marker is no marker');
});

test('the member marker is the link nav-home, not any element with that value', () => {
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/browse`, html: '<html><body><div data-uia="nav-home"></div></body></html>' }), { page: 'other', reason: null });
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/browse`, html: '<html><body><a data-uia="nav-home" href="/browse"></a></body></html>' }), { page: 'ok', reason: null });
});

test('a marker inside a comment, a script or a style is no marker', () => {
  const inert = '<!-- <a data-uia="nav-home"> --><script>var t = \'<div class="error-page"></div>\'; var m = "data-uia=\\"field-userLoginId\\"";</script><style>.error-page { color: red }</style>';
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/browse`, html: fixture('browse.html').replace('</body>', `${inert}</body>`) }), { page: 'ok', reason: null });
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/x`, html: `<html><body>${inert}</body></html>` }), { page: 'other', reason: null });
});

test('a <!-- inside a script opens no comment, and the inert tags are found in one pass', () => {
  // React writes `<!-- -->` between text nodes; a script that holds the text `<!--` must not eat the page up to the next `-->`.
  const member = '<html><body><script>var s="<!--";</script><nav><a data-uia="nav-home" href="/browse">Home</a></nav><!-- -->x</body></html>';
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/browse`, html: member }), { page: 'ok', reason: null });
  const upper = '<html><body><SCRIPT type="x">var a = \'<a data-uia="nav-home">\';</SCRIPT ><template><a data-uia="nav-home"></a></template><p>Hello</p></body></html>';
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/x`, html: upper }), { page: 'other', reason: null });
  // A custom element whose name starts with an inert tag name is visible markup.
  const custom = '<html><body><style-x></style-x><nav><a data-uia="nav-home" href="/browse">Home</a></nav><style>a{}</style></body></html>';
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/browse`, html: custom }), { page: 'ok', reason: null });
  assert.equal(pageText('<script-loader>a</script-loader><template>too many people</template>b'), 'a b');
});

test('a marker in the visible text is no marker: the outer HTML does not escape a quote in a text node', () => {
  const html = fixture('browse.html').replace('</body>', '<p> class="error-page" data-uia="field-userLoginId"</p></body>');
  assert.notEqual(html, fixture('browse.html'));
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/browse`, html }), { page: 'ok', reason: null });
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/x`, html: '<html><body><p> data-uia="nav-home"</p></body></html>' }), { page: 'other', reason: null });
});

test('the login page with the plan text of a logged-out page is no-session, not limit', () => {
  const html = fixture('login.html').replace('</body>', '<p>Watch on more screens. Oglądaj na więcej urządzeń, limit ekranów zależy od planu.</p></body>');
  assert.notEqual(html, fixture('login.html'));
  assert.ok(LIMIT_PATTERN.test(pageText(html)), 'the plan text matches LIMIT_PATTERN');
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/login`, html }), { page: 'no-session', reason: 'no-session' });
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/pl/login`, html: '<html><body><p>Too many people</p></body></html>' }), { page: 'no-session', reason: 'no-session' });
  // With an error marker the limit text still wins: the limit page can sit on a login address.
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/login`, html: fixture('limit.html') }), { page: 'limit', reason: 'limit' });
});

test('the limit on a member page counts when the page has an error marker', () => {
  const html = fixture('browse.html').replace('</body>', '<div class="error-page"><h1>Too many people are using your account</h1></div></body>');
  assert.deepEqual(classifyPage({ url: `${ORIGIN}/browse`, html }), { page: 'limit', reason: 'limit' });
});

test('pageText drops comments, scripts, styles and tags, decodes the basic entities and collapses white space', () => {
  const html = '<!-- hidden --><style>a { b: c }</style><script>var limit = "too many people";</script><noscript>no</noscript><div>A &amp; B&nbsp;&#67;&#x44;\n <b>  e</b>&unknown;</div>';
  assert.equal(pageText(html), 'A & B CD e &unknown;');
  assert.equal(LIMIT_PATTERN.test(pageText(html)), false);
  assert.equal(pageText('<a aria-label="a > b" href="/x">c</a>'), 'c', 'a > in an attribute value does not end the tag');
});

test('screenMarkers (DW-528): the markers of each fixture, the rule that classifyPage uses', () => {
  assert.deepEqual(screenMarkers(fixture('browse.html')), { member: true, gate: false, login: false, error: false });
  assert.deepEqual(screenMarkers(fixture('profiles.html')), { member: false, gate: true, login: false, error: false });
  assert.deepEqual(screenMarkers(fixture('login.html')), { member: false, gate: false, login: true, error: false });
  assert.equal(screenMarkers(fixture('limit.html')).error, true);
  assert.equal(screenMarkers(fixture('limit.html')).member, false);
  assert.deepEqual(screenMarkers('<html><body><p>Hello</p></body></html>'), { member: false, gate: false, login: false, error: false });
  assert.deepEqual(screenMarkers(''), { member: false, gate: false, login: false, error: false });
});

test('screenMarkers: a marker in a comment, a script or the visible text does not count (negative)', () => {
  const inert = '<!-- <a data-uia="nav-home"> --><script>var t = \'<div data-uia="profile-gate-screen"></div>\';</script><p> data-uia="field-userLoginId" class="error-page"</p>';
  assert.deepEqual(screenMarkers(`<html><body>${inert}</body></html>`), { member: false, gate: false, login: false, error: false });
  assert.deepEqual(screenMarkers('<html><body><div data-uia="nav-home"></div></body></html>').member, false, 'only the link counts');
  assert.deepEqual(screenMarkers(fixture('browse.html').replace('</body>', `${inert}</body>`)), { member: true, gate: false, login: false, error: false });
});