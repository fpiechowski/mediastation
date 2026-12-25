// L4 mutation test of the L3 layer (AD-19, AD-20, tickets 4.5, 4.9, 4.10 and 4.16, Done when 2, R9): a changed selector in a fixture gives a red result.
// The test copies `browse.html` to a temp folder and renames the `data-uia` that the Netflix driver uses to pick the screen `browse`
// (`MEMBER_PAGE = 'a[data-uia="nav-home"]'` in `web/page/drivers/netflix/driver.ts`). It runs the tracer case of 4.4 as a child process
// with `MS_FIXTURE_DIR` on that folder: the copy with the renamed selector must be red, the same copy without the change must be green, and a
// folder without a file with `probe: true` must give 0 executed cases for that file. The test of 4.9 removes the elements that the driver
// rings on `profiles.html` (the tiles of the gate) and runs the suite of that file in `netflix-browsing.edge.test.ts`: the case of the ring
// must be red with a message about the ring, and the case of the screen must stay green. The test of 4.10 does the same on `modal.html`: it removes the
// play button that the driver rings in the modal (`PLAY` in `driver.ts`) and runs the suite of that file in `netflix-detail.edge.test.ts`. The test of 4.16 removes the play/pause button of the control bar from a copy of `watch-bar.html` (`SLOTS` in `watch-bar-controller.ts`) and runs the suite of that file in `netflix-watch.edge.test.ts`. It needs `npm ci` and `npm run contracts` in `web/`
// and Edge (headless, no window, no account: AD-18, AD-19). The copies and the reports are in its own temp folder; the only other writes are
// `web/page/dist/runtime.js` and `website.js`, which `build-page.mjs` makes (git-ignored).
//   node --test tools/l3-mutation.test.mjs
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { after, before, test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { fixtureCaseCounts, formatCounts } from './l3-fixture-cases.mjs';

const REPO = fileURLToPath(new URL('../', import.meta.url));
const WEB = join(REPO, 'web');
const FIXTURES = join(WEB, 'page', 'drivers', 'netflix', 'fixtures');
const VITEST = join(WEB, 'node_modules', 'vitest', 'vitest.mjs');
const TEST_FILE = 'page/edge/netflix.edge.test.ts';
const BROWSING_FILE = 'page/edge/netflix-browsing.edge.test.ts';
const DETAIL_FILE = 'page/edge/netflix-detail.edge.test.ts';
// The pattern of `-t` is a regular expression on the full name of a case: the suite of `profiles.html` of the file of 4.9.
const BROWSING_PROFILES_SUITE = 'L3 browsing: profiles\\.html';
const RING_CASE = 'puts the ring on the first visible tile with no key';
const SCREEN_CASE = 'reports the screen profiles as a root screen';
const DETAIL_MODAL_SUITE = 'L3 detail: modal\\.html';
const DETAIL_RING_CASE = 'puts the ring on the play button in the modal with no key';
const DETAIL_SCREEN_CASE = 'reports the screen modal as a screen that is not a root screen';
const WATCH_FILE = 'page/edge/netflix-watch.edge.test.ts';
const WATCH_BAR_SUITE = 'L3 watch: watch-bar\\.html';
const WATCH_RING_CASE = 'puts the ring on the play/pause button of the bar on down';
const WATCH_SCREEN_CASE = 'reports the screen watch under the watch address and not as a root screen';
const TRACER = 'reports the screen browse, answers the action and puts the ring on a visible card';
const SELECTOR = 'data-uia="nav-home"';
const MUTATED = 'data-uia="nav-home-renamed"';
const CHILD_LIMIT_MS = 180_000;
// The one case that a folder without `browse.html` still makes: the suites of the fixtures are not made, so only this one stays.
const FOLDER_CASE = 'has a folder, and it is the folder of MS_FIXTURE_DIR when the variable is set';

let work;
let listBefore;

before(() => {
  assert.ok(existsSync(VITEST), `vitest not found: ${VITEST}; run \`npm ci\` in web/`);
  assert.ok(existsSync(join(WEB, 'contracts', 'host', 'host-literals.json')), 'web/contracts/host/host-literals.json not found; run `npm run contracts` in web/');
  const build = spawnSync(process.execPath, [join(WEB, 'scripts', 'build-page.mjs')], { cwd: REPO, encoding: 'utf8', timeout: CHILD_LIMIT_MS });
  assert.equal(build.status, 0, `build-page.mjs exit ${build.status}\n${build.stdout}\n${build.stderr}`);
  work = mkdtempSync(join(tmpdir(), 'ms-l3-mutation-'));
  listBefore = readFileSync(join(FIXTURES, 'browse.html'), 'utf8');
});

after(() => {
  if (work !== undefined) rmSync(work, { recursive: true, force: true });
});

/** A folder for a run with the files of the fixtures that the case names; `change` may edit the text of the file `changed` (default `browse.html`). */
function makeFolder(name, files, change = (text) => text, changed = 'browse.html') {
  const dir = join(work, name);
  mkdirSync(dir);
  for (const file of files) {
    const text = readFileSync(join(FIXTURES, file), 'utf8');
    writeFileSync(join(dir, file), file === changed ? change(text) : text);
  }
  return dir;
}

/** Runs a file of L3 cases (default: the tracer) in a child (no shell, a time limit), with `MS_FIXTURE_DIR` on `dir`; returns the exit code, the output and the report. */
function runTracer(name, dir, pattern, testFile = TEST_FILE) {
  const report = join(work, `${name}.json`);
  const args = [VITEST, 'run', '--config', 'vitest.edge.config.ts', testFile, ...(pattern === undefined ? [] : ['-t', pattern]), '--reporter=json', `--outputFile.json=${report}`];
  const child = spawnSync(process.execPath, args, { cwd: WEB, env: { ...process.env, MS_FIXTURE_DIR: dir }, encoding: 'utf8', timeout: CHILD_LIMIT_MS, maxBuffer: 64 * 1024 * 1024 });
  const output = `exit ${child.status}${child.error ? ` (${child.error.message})` : ''}\n${child.stdout}\n${child.stderr}`;
  assert.ok(existsSync(report), `the child wrote no report\n${output}`);
  const parsed = JSON.parse(readFileSync(report, 'utf8'));
  return { code: child.status, output, report: parsed };
}

function assertion(report, title, output) {
  const found = report.testResults.flatMap((result) => result.assertionResults).find((item) => item.title === title);
  assert.ok(found, `the report has no case "${title}"\n${output}`);
  return found;
}

function counts(report) {
  return fixtureCaseCounts(report, JSON.parse(readFileSync(join(FIXTURES, 'screens.json'), 'utf8')));
}

function assertRepoFixtureUnchanged() {
  assert.equal(readFileSync(join(FIXTURES, 'browse.html'), 'utf8'), listBefore, 'browse.html of the repo changed during the test');
}

test('a renamed selector in a fixture gives a red result: the tracer case fails on the screen', { timeout: 300_000 }, (t) => {
  const dir = makeFolder('mutated', ['browse.html'], (text) => {
    assert.equal(text.split(SELECTOR).length - 1, 1, `browse.html must hold exactly one ${SELECTOR}`);
    return text.replace(SELECTOR, MUTATED);
  });
  const run = runTracer('mutated', dir, TRACER);
  const tracer = assertion(run.report, TRACER, run.output);
  const message = (tracer.failureMessages ?? []).join('\n');
  const result = counts(run.report);
  t.diagnostic(`selector ${SELECTOR} -> ${MUTATED}; child exit ${run.code}; case status ${tracer.status}`);
  t.diagnostic(`case message: ${message.split('\n')[0]}`);
  for (const line of formatCounts(result)) if (/browse\.html/.test(line)) t.diagnostic(line);

  assert.notEqual(run.code, 0, `the child must fail\n${run.output}`);
  assert.equal(tracer.status, 'failed', run.output);
  // The red is the assertion on the screen of the driver, not a time limit or a crash of the harness.
  assert.match(message, /name: 'browse'/, message);
  assert.deepEqual(result.rows.find((row) => row.file === 'browse.html'), { file: 'browse.html', probe: true, executed: 1 });
  assert.deepEqual(result.unknown, []);
  assertRepoFixtureUnchanged();
});

test('the same copy without the change is green', { timeout: 300_000 }, (t) => {
  const dir = makeFolder('control', ['browse.html']);
  const run = runTracer('control', dir, TRACER);
  const tracer = assertion(run.report, TRACER, run.output);
  const result = counts(run.report);
  t.diagnostic(`selector ${SELECTOR} kept; child exit ${run.code}; case status ${tracer.status}`);
  for (const line of formatCounts(result)) if (/browse\.html/.test(line)) t.diagnostic(line);

  assert.equal(run.code, 0, run.output);
  assert.equal(tracer.status, 'passed', run.output);
  assert.deepEqual(result.rows.find((row) => row.file === 'browse.html'), { file: 'browse.html', probe: true, executed: 1 });
  assert.deepEqual(result.unknown, []);
  assertRepoFixtureUnchanged();
});

test('a folder without a file with probe: true gives 0 executed cases on every probe file', { timeout: 300_000 }, (t) => {
  const dir = makeFolder('no-probe', ['browse-progress-row.html']);
  const run = runTracer('no-probe', dir);
  const cases = run.report.testResults.flatMap((result) => result.assertionResults);
  const result = counts(run.report);
  t.diagnostic(`folder with browse-progress-row.html only (probe=false); child exit ${run.code}; ${cases.length} case(s) in the report: ${cases.map((item) => item.status).join(', ')}`);
  for (const line of formatCounts(result)) if (/probe=true|UNKNOWN/.test(line)) t.diagnostic(line);

  assert.equal(run.code, 0, run.output);
  // Exactly the case of the folder of the run, and it passed: a suite of a fixture that was made would show here as a second case.
  assert.deepEqual(
    cases.map((item) => [item.title, item.status]),
    [[FOLDER_CASE, 'passed']],
    run.output,
  );
  // No case of the file was made for a file that the folder does not have: 0 executed, and no skipped case in its place.
  for (const row of result.rows) assert.equal(row.executed, 0, `${row.file} has ${row.executed} executed case(s)`);
  assert.deepEqual(result.unknown, []);
  assertRepoFixtureUnchanged();
});

test('removing the element that the driver rings gives a red ring case', { timeout: 300_000 }, (t) => {
  // The tiles of the gate: the driver rings the first of them (`TILE` in `driver.ts`). The gate stays, so the screen is still `profiles`.
  const tile = /<button data-uia="profile-selector\+tile-[^"]*"[^>]*><\/button>\s*/g;
  const repoText = readFileSync(join(FIXTURES, 'profiles.html'), 'utf8');
  const dir = makeFolder(
    'no-tiles',
    ['profiles.html'],
    (text) => {
      const removed = text.match(tile)?.length ?? 0;
      assert.ok(removed >= 1, 'profiles.html must hold at least one tile of the gate');
      t.diagnostic(`removed ${removed} tile(s) from profiles.html`);
      return text.replace(tile, '');
    },
    'profiles.html',
  );
  assert.ok(readFileSync(join(dir, 'profiles.html'), 'utf8').includes('data-uia="profile-selector"'), 'the copy keeps the gate');
  const run = runTracer('no-tiles', dir, BROWSING_PROFILES_SUITE, BROWSING_FILE);
  const ring = assertion(run.report, RING_CASE, run.output);
  const screen = assertion(run.report, SCREEN_CASE, run.output);
  const message = (ring.failureMessages ?? []).join('\n');
  const result = counts(run.report);
  t.diagnostic(`tiles removed; child exit ${run.code}; ring case ${ring.status}; screen case ${screen.status}`);
  t.diagnostic(`ring case message: ${message.split('\n')[0]}`);
  for (const line of formatCounts(result)) if (/profiles\.html/.test(line)) t.diagnostic(line);

  assert.notEqual(run.code, 0, `the child must fail\n${run.output}`);
  assert.equal(ring.status, 'failed', run.output);
  // The red is the assertion on the ring, not a time limit or a crash of the harness.
  assert.match(message, /the ring is not on one element/, message);
  // The same run shows that the harness works: the case of the screen is green on the copy.
  assert.equal(screen.status, 'passed', run.output);
  const row = result.rows.find((item) => item.file === 'profiles.html');
  assert.ok(row !== undefined && row.executed > 0, `profiles.html has no executed case: ${JSON.stringify(row)}`);
  assert.deepEqual(result.unknown, []);
  assert.equal(readFileSync(join(FIXTURES, 'profiles.html'), 'utf8'), repoText, 'profiles.html of the repo changed during the test');
});
test('removing the play button of the modal gives a red ring case', { timeout: 300_000 }, (t) => {
  // The driver rings the play button of the modal first (`PLAY` in `driver.ts`). The modal stays, so the screen is still `modal`.
  const button = /<a data-uia="play-button"[^>]*><\/a>\s*/g;
  const repoText = readFileSync(join(FIXTURES, 'modal.html'), 'utf8');
  const dir = makeFolder(
    'no-play-button',
    ['modal.html'],
    (text) => {
      const removed = text.match(button)?.length ?? 0;
      assert.ok(removed >= 1, 'modal.html must hold at least one play button');
      t.diagnostic(`removed ${removed} play button(s) from modal.html`);
      return text.replace(button, '');
    },
    'modal.html',
  );
  assert.ok(readFileSync(join(dir, 'modal.html'), 'utf8').includes('data-uia="modal-motion-container-DETAIL_MODAL"'), 'the copy keeps the modal');
  const run = runTracer('no-play-button', dir, DETAIL_MODAL_SUITE, DETAIL_FILE);
  const ring = assertion(run.report, DETAIL_RING_CASE, run.output);
  const screen = assertion(run.report, DETAIL_SCREEN_CASE, run.output);
  const message = (ring.failureMessages ?? []).join('\n');
  const result = counts(run.report);
  t.diagnostic(`play button removed; child exit ${run.code}; ring case ${ring.status}; screen case ${screen.status}`);
  t.diagnostic(`ring case message: ${message.split('\n')[0]}`);
  for (const line of formatCounts(result)) if (/modal\.html/.test(line)) t.diagnostic(line);

  assert.notEqual(run.code, 0, `the child must fail\n${run.output}`);
  assert.equal(ring.status, 'failed', run.output);
  // The red is the assertion on the kind of the ringed element (the ring went to another action), not a time limit or a crash of the harness.
  assert.match(message, /the ring is not on a play/, message);
  // The same run shows that the harness works: the case of the screen is green on the copy.
  assert.equal(screen.status, 'passed', run.output);
  const row = result.rows.find((item) => item.file === 'modal.html');
  assert.ok(row !== undefined && row.executed > 0, `modal.html has no executed case: ${JSON.stringify(row)}`);
  assert.deepEqual(result.unknown, []);
  assert.equal(readFileSync(join(FIXTURES, 'modal.html'), 'utf8'), repoText, 'modal.html of the repo changed during the test');
});
test('removing the play/pause button of the bar gives a red ring case', { timeout: 300_000 }, (t) => {
  // The driver rings the play/pause button first when the bar shows (`SLOTS` in `watch-bar-controller.ts`). The player stays, so the screen is still `watch`.
  const button = /<button data-uia="control-play-pause-[^"]*"[^>]*><\/button>\s*/g;
  const repoText = readFileSync(join(FIXTURES, 'watch-bar.html'), 'utf8');
  const dir = makeFolder(
    'no-play-pause',
    ['watch-bar.html'],
    (text) => {
      const removed = text.match(button)?.length ?? 0;
      assert.ok(removed >= 1, 'watch-bar.html must hold at least one play/pause button');
      t.diagnostic(`removed ${removed} play/pause button(s) from watch-bar.html`);
      return text.replace(button, '');
    },
    'watch-bar.html',
  );
  assert.ok(readFileSync(join(dir, 'watch-bar.html'), 'utf8').includes('data-uia="watch-video"'), 'the copy keeps the player');
  const run = runTracer('no-play-pause', dir, WATCH_BAR_SUITE, WATCH_FILE);
  const ring = assertion(run.report, WATCH_RING_CASE, run.output);
  const screen = assertion(run.report, WATCH_SCREEN_CASE, run.output);
  const message = (ring.failureMessages ?? []).join('\n');
  const result = counts(run.report);
  t.diagnostic(`play/pause button removed; child exit ${run.code}; ring case ${ring.status}; screen case ${screen.status}`);
  t.diagnostic(`ring case message: ${message.split('\n')[0]}`);
  for (const line of formatCounts(result)) if (/watch-bar\.html/.test(line)) t.diagnostic(line);

  assert.notEqual(run.code, 0, `the child must fail\n${run.output}`);
  assert.equal(ring.status, 'failed', run.output);
  // The red is the assertion on the kind of the ringed element (the ring went to another button), not a time limit or a crash of the harness.
  assert.match(message, /the ring is not on a playPause/, message);
  // The same run shows that the harness works: the case of the screen is green on the copy.
  assert.equal(screen.status, 'passed', run.output);
  const row = result.rows.find((item) => item.file === 'watch-bar.html');
  assert.ok(row !== undefined && row.executed > 0, `watch-bar.html has no executed case: ${JSON.stringify(row)}`);
  assert.deepEqual(result.unknown, []);
  assert.equal(readFileSync(join(FIXTURES, 'watch-bar.html'), 'utf8'), repoText, 'watch-bar.html of the repo changed during the test');
});