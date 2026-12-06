// L4 mutation test of the L3 layer (AD-19, AD-20, ticket 4.5, Done when 2, R9): a changed selector in a fixture gives a red result.
// The test copies `browse.html` to a temp folder and renames the `data-uia` that the Netflix driver uses to pick the screen `browse`
// (`MEMBER_PAGE = 'a[data-uia="nav-home"]'` in `web/page/drivers/netflix/driver.ts`). It runs the tracer case of 4.4 as a child process
// with `MS_FIXTURE_DIR` on that folder: the copy with the renamed selector must be red, the same copy without the change must be green, and a
// folder without a file with `probe: true` must give 0 executed cases for that file. It needs `npm ci` and `npm run contracts` in `web/`
// and Edge (headless, no window, no account: AD-18, AD-19). The copies and the reports are in its own temp folder; the only other write is
// `web/page/dist/runtime.js`, which `build-page.mjs` makes (git-ignored).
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

/** A folder for a run with the files of the fixtures that the case names; `change` may edit the text of `browse.html`. */
function makeFolder(name, files, change = (text) => text) {
  const dir = join(work, name);
  mkdirSync(dir);
  for (const file of files) {
    const text = readFileSync(join(FIXTURES, file), 'utf8');
    writeFileSync(join(dir, file), file === 'browse.html' ? change(text) : text);
  }
  return dir;
}

/** Runs the file of the L3 tracer in a child (no shell, a time limit), with `MS_FIXTURE_DIR` on `dir`; returns the exit code, the output and the report. */
function runTracer(name, dir, pattern) {
  const report = join(work, `${name}.json`);
  const args = [VITEST, 'run', '--config', 'vitest.edge.config.ts', TEST_FILE, ...(pattern === undefined ? [] : ['-t', pattern]), '--reporter=json', `--outputFile.json=${report}`];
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
