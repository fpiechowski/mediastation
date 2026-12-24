// Tests of `tools/drift-probe-assess.mjs` (AD-23 "Ocena offline", AD-19, ticket 7.1, R6): a dump of raw screens gives `pass`, `drift` or `error`.
// (a) `decide` for each row of the matrix of the ticket, each with a negative pair (the same state without the change gives `pass`);
// (b) `missingKeptUia`; (c) the CLI as a child process that needs no Edge (bad arguments, no `web/node_modules`, a work folder that is not empty or lies
// in the repo, an empty dump); (d) integration on headless Edge (no window, no account: AD-18, AD-19) with copies of the repo fixtures as the dump;
// (e) after each CLI case of (c) and (d) on the real repo, `git status` of the repo and the bytes of the probe fixtures are as before; after each case on a
// stub repo, the files of the stub repo and their bytes are as before.
// The integration cases need `npm ci` and `npm run contracts` in `web/` and Edge. The dumps, the work folders and the reports are in its own temp
// folder; the only write in the repo is `web/page/dist/runtime.js` of `build-page.mjs` (git-ignored).
//   node --test tools/drift-probe-assess.test.mjs
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, rmdirSync, rmSync, statSync, symlinkSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { after, before, describe, test } from 'node:test';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { classifyL3, decide, edgeCandidates, main, missingKeptUia, parseArgs, runNode, safeText } from './drift-probe-assess.mjs';

const REPO = fileURLToPath(new URL('../', import.meta.url));
const WEB = join(REPO, 'web');
const FIXTURES = join(WEB, 'page', 'drivers', 'netflix', 'fixtures');
const TOOL = fileURLToPath(new URL('./drift-probe-assess.mjs', import.meta.url));
const LIST = JSON.parse(readFileSync(join(FIXTURES, 'screens.json'), 'utf8'));
const PROBE = LIST.filter((entry) => entry.probe === true).map(({ file, screen }) => ({ file, screen }));
const PROBE_FILES = PROBE.map((entry) => entry.file);
const CHILD_LIMIT_MS = 600_000;
// The value that the lost-value case of (d) uses: a `KEPT_UIA` value of `browse.html` that `driver.ts` does not name.
const UNREAD_UIA = 'nav-latest';
// The renamed selector of (d), on `title.html` (backlog-61): the screen stays `title` and the ring is on another button, so the red L3 cases fail at once on the ring assertion.
// A rename of `nav-home` on `browse.html` loses the screen: each of its cases waits 15 s for the `screen` message (`tools/l3-mutation.test.mjs` covers that rename).
const SELECTOR = 'data-uia="play-button"';
const MUTATED = 'data-uia="play-button-renamed"';

let root;
let counter = 0;

before(() => {
  root = mkdtempSync(join(tmpdir(), 'ms-drift-probe-'));
});

after(() => {
  if (root !== undefined) rmSync(root, { recursive: true, force: true });
});

const dir = (name) => {
  const path = join(root, `${name}-${++counter}`);
  mkdirSync(path);
  return path;
};

/** A dump folder with a copy of each probe fixture of the repo; `change` may edit the text of one file. */
function makeDump(name, change = {}) {
  const path = dir(name);
  for (const file of PROBE_FILES) {
    const text = readFileSync(join(FIXTURES, file), 'utf8');
    writeFileSync(join(path, file), change[file] === undefined ? text : change[file](text));
  }
  return path;
}

function git(args) {
  const child = spawnSync('git', ['-C', REPO, ...args], { encoding: 'utf8', timeout: 60_000 });
  assert.equal(child.status, 0, child.stderr);
  return child.stdout;
}

/** What a run of the tool must not change: the state of the repo and the bytes of the probe fixtures. */
function snapshot() {
  return { status: git(['status', '--porcelain', '-uall']), fixtures: PROBE_FILES.map((file) => readFileSync(join(FIXTURES, file), 'utf8')) };
}

/** (e): the repo is as it was before the case. */
function assertUntouched(before) {
  const now = snapshot();
  assert.equal(now.status, before.status, 'git status --porcelain of the repo changed during the case');
  assert.deepEqual(now.fixtures, before.fixtures, 'a probe fixture of the repo changed during the case');
}

/** Runs the CLI as a child (no shell, a time limit); returns the exit code and the one JSON object of stdout. */
function runCli(args, env = process.env) {
  const child = spawnSync(process.execPath, [TOOL, ...args], { cwd: REPO, env, encoding: 'utf8', timeout: CHILD_LIMIT_MS, maxBuffer: 64 * 1024 * 1024 });
  const lines = child.stdout.split(/\r?\n/).filter((line) => line !== '');
  assert.equal(lines.length, 1, `stdout must be one line of JSON\nexit ${child.status}\n${child.stdout}\n${child.stderr}`);
  return { code: child.status, result: JSON.parse(lines[0]), raw: child.stdout };
}

const readdirSyncSorted = (path) => readdirSync(path).sort();

const cliArgs = ({ dump, work, repo = REPO, captured = 'yes' }) => ['--dump', dump, '--work', work, '--repo', repo, '--browse-captured', captured];

// The state of a run that the dump is complete and green: every probe file present, with cases.
const GREEN = {
  probe: PROBE,
  browseCaptured: true,
  present: PROBE_FILES,
  executed: Object.fromEntries(PROBE_FILES.map((file) => [file, 3])),
};

describe('(a) decide: the rule of the result of AD-23', () => {
  test('a complete dump with cases, no red case and no lost value gives pass (the negative pair of every row below)', () => {
    assert.deepEqual(decide(GREEN), { result: 'pass', reason: null, findings: [] });
    assert.deepEqual(decide({ ...GREEN, browseCaptured: false }).result, 'pass');
  });

  test('a changed selector: a red case on a probe file gives drift with the case and the file', () => {
    const red = { 'browse.html': ['L3 netflix > reports the screen browse'] };
    const result = decide({ ...GREEN, red, keptMissing: { 'browse.html': ['nav-home'] } });
    assert.equal(result.result, 'drift');
    assert.deepEqual(result.findings, [
      { kind: 'l3-red', file: 'browse.html', screen: 'browse', cases: ['L3 netflix > reports the screen browse'] },
      { kind: 'kept-uia-missing', file: 'browse.html', screen: 'browse', uia: ['nav-home'] },
    ]);
  });

  test('a lost KEPT_UIA value with green L3 gives drift with no l3-red', () => {
    const result = decide({ ...GREEN, keptMissing: { 'browse.html': ['nav-latest'] } });
    assert.equal(result.result, 'drift');
    assert.deepEqual(result.findings, [{ kind: 'kept-uia-missing', file: 'browse.html', screen: 'browse', uia: ['nav-latest'] }]);
  });

  test('a missing probe file: drift when /browse was captured, error when not', () => {
    const present = PROBE_FILES.filter((file) => file !== 'search.html');
    const yes = decide({ ...GREEN, present, executed: { ...GREEN.executed, 'search.html': undefined } });
    assert.equal(yes.result, 'drift');
    assert.deepEqual(yes.findings, [{ kind: 'missing', file: 'search.html', screen: 'search' }]);
    const no = decide({ ...GREEN, present, browseCaptured: false });
    assert.equal(no.result, 'error');
    assert.equal(no.reason, 'probe-files-missing');
    assert.deepEqual(no.findings, [{ kind: 'missing', file: 'search.html', screen: 'search' }]);
  });

  test('an empty dump: every probe file is missing; drift with /browse, error without it', () => {
    const yes = decide({ ...GREEN, present: [], executed: {} });
    assert.equal(yes.result, 'drift');
    assert.deepEqual(yes.findings.map((item) => [item.kind, item.file]), PROBE_FILES.map((file) => ['missing', file]));
    assert.equal(decide({ ...GREEN, present: [], executed: {}, browseCaptured: false }).reason, 'probe-files-missing');
  });

  test('zero cases on a present file: drift with /browse, error without it; the same file with cases is pass', () => {
    const executed = { ...GREEN.executed, 'title.html': 0 };
    const yes = decide({ ...GREEN, executed });
    assert.equal(yes.result, 'drift');
    assert.deepEqual(yes.findings, [{ kind: 'zero-cases', file: 'title.html', screen: 'title' }]);
    const no = decide({ ...GREEN, executed, browseCaptured: false });
    assert.equal(no.result, 'error');
    assert.equal(no.reason, 'probe-files-missing');
    // A file that the run did not count at all is zero, too.
    assert.equal(decide({ ...GREEN, executed: { ...GREEN.executed, 'title.html': undefined } }).findings[0].kind, 'zero-cases');
  });

  test('a red case outside the probe files gives error, never drift or pass', () => {
    const result = decide({ ...GREEN, redOutside: ['L3 shell > a case'] });
    assert.equal(result.result, 'error');
    assert.equal(result.reason, 'l3-red-outside-dump');
    assert.deepEqual(result.findings, [{ kind: 'l3-red-outside', cases: ['L3 shell > a case'] }]);
    // Also when the run found drift too: error goes before drift.
    const both = decide({ ...GREEN, redOutside: ['x'], red: { 'browse.html': ['y'] } });
    assert.equal(both.result, 'error');
    assert.equal(both.findings.length, 2);
  });

  test('error goes before drift, drift before pass', () => {
    assert.equal(decide({ ...GREEN, present: [], executed: {}, browseCaptured: false, red: { 'browse.html': ['x'] } }).result, 'error');
    assert.equal(decide({ ...GREEN, red: { 'browse.html': ['x'] } }).result, 'drift');
  });

  test('L3 that did not run is no proof: no pass, and no zero-cases for the files it never saw', () => {
    const result = decide({ probe: PROBE, browseCaptured: false, present: PROBE_FILES.slice(1), executed: null });
    assert.equal(result.result, 'error');
    assert.deepEqual(result.findings, [{ kind: 'missing', file: PROBE_FILES[0], screen: PROBE[0].screen }]);
    const none = decide({ probe: PROBE, browseCaptured: true, present: PROBE_FILES, executed: null });
    assert.deepEqual([none.result, none.reason, none.findings], ['error', 'internal', []]);
  });

  test('no probe entry is no proof: error, never pass', () => {
    for (const probe of [[], undefined, null]) {
      const result = decide({ ...GREEN, probe });
      assert.equal(result.result, 'error');
      assert.equal(result.reason, 'internal');
    }
  });
});

describe('(b) missingKeptUia: the values of KEPT_UIA that the repo fixture has and the dump has not', () => {
  const { JSDOM } = createRequire(join(WEB, 'package.json'))('jsdom');
  const window = new JSDOM('').window;
  after(() => window.close());
  const kept = new Set(['nav-home', 'nav-series', 'player']);
  const repoHtml = '<body><a data-uia="nav-home"></a><a data-uia="nav-series"></a><a data-uia="other-1"></a></body>';

  test('a value that the dump lost is named; sorted, and only values of KEPT_UIA', () => {
    const raw = '<body><a data-uia="nav-home-renamed"></a><a data-uia="nav-series"></a></body>';
    assert.deepEqual(missingKeptUia(window, repoHtml, raw, kept), ['nav-home']);
    // `other-1` is lost too, but it is not in KEPT_UIA; `player` is in KEPT_UIA, but the repo fixture does not have it.
    assert.deepEqual(missingKeptUia(window, repoHtml, '<body></body>', kept), ['nav-home', 'nav-series']);
  });

  test('a dump that keeps every value gives an empty list, also when it has more', () => {
    assert.deepEqual(missingKeptUia(window, repoHtml, repoHtml, kept), []);
    assert.deepEqual(missingKeptUia(window, repoHtml, `${repoHtml}<p data-uia="player"></p>`, kept), []);
  });

  test('the real fixtures: each repo fixture keeps all its values against itself, and a removed attribute is found', async () => {
    const { KEPT_UIA } = await import(pathToFileURL(join(WEB, 'scripts', 'sanitize-fixture.mjs')).href);
    const text = readFileSync(join(FIXTURES, 'browse.html'), 'utf8');
    assert.deepEqual(missingKeptUia(window, text, text, KEPT_UIA), []);
    assert.deepEqual(missingKeptUia(window, text, text.replace(`data-uia="${UNREAD_UIA}"`, ''), KEPT_UIA), [UNREAD_UIA]);
  });
});

describe('helpers of the tool', () => {
  test('safeText turns addresses into <url> and cuts the text to 500 characters', () => {
    assert.equal(safeText('failed at https://www.netflix.com/browse?x=1 now'), 'failed at <url> now');
    assert.equal(safeText('no address here'), 'no address here');
    assert.equal(safeText('a'.repeat(900)).length, 500);
  });

  test('safeText also hides addresses with no scheme, and keeps file names and paths of the repo', () => {
    assert.equal(safeText('at www.netflix.com/title/81234567 then'), 'at <url> then');
    assert.equal(safeText('at netflix.com/watch/1?x=2 then'), 'at <url> then');
    assert.equal(safeText('src "//assets.nflxext.com/a.css" end'), 'src "<url> end');
    // The negative pair: names of files and paths of the repo stay.
    const plain = 'failed: web/page/edge/netflix.edge.test.ts and tools/drift-probe-assess.mjs:12 in C:\\repo\\web';
    assert.equal(safeText(plain), plain);
  });

  test('safeText with tail keeps the end of a long text, where a process writes its cause', () => {
    const text = `${'banner '.repeat(200)}Error: the cause`;
    const cut = safeText(text, { tail: true });
    assert.equal(cut.length, 500);
    assert.ok(cut.startsWith('...') && cut.endsWith('Error: the cause'));
    assert.ok(safeText(text).endsWith('...'));
  });

  test('parseArgs takes the four options and refuses the rest', () => {
    const good = ['--dump', 'd', '--work', 'w', '--repo', 'r', '--browse-captured', 'no'];
    assert.equal(parseArgs(good).browseCaptured, false);
    assert.equal(parseArgs(good.slice(0, 7).concat('yes')).browseCaptured, true);
    for (const bad of [[], good.slice(2), ['--dump', 'd'], [...good, '--x', '1'], [...good, '--dump', 'e'], good.slice(0, 7).concat('maybe'), good.slice(0, 7), ['--dump', ' ', ...good.slice(2)]]) {
      assert.throws(() => parseArgs(bad), (error) => error.reason === 'bad-arguments', JSON.stringify(bad));
    }
  });

  test('runNode stops a child at the time limit and reports it; a child that ends is not timed out', async () => {
    const slow = await runNode(['-e', 'setTimeout(() => {}, 20000)'], { cwd: REPO, timeout: 400 });
    assert.equal(slow.timedOut, true);
    assert.equal(slow.status, null);
    const fast = await runNode(['-e', 'process.stdout.write("out"); process.stderr.write("err"); process.exit(3)'], { cwd: REPO, timeout: 20000 });
    assert.deepEqual([fast.timedOut, fast.status, fast.stdout, fast.stderr], [false, 3, 'out', 'err']);
  });

  test('runNode kills the children of a child that passed the limit, not only the child', async () => {
    // The child starts a grandchild that appends to a file every 50 ms, then waits. After the limit the file must stop growing.
    const beat = join(dir('beat'), 'beat.txt');
    const grandchild = `setInterval(() => require('node:fs').appendFileSync(${JSON.stringify(beat)}, 'x'), 50)`;
    const parent = `require('node:child_process').spawn(process.execPath, ['-e', ${JSON.stringify(grandchild)}], { stdio: 'ignore' }); setTimeout(() => {}, 60000)`;
    // 5 s: two starts of Node and the first beat on a loaded gate machine (the same class of failure as DW-531).
    const run = await runNode(['-e', parent], { cwd: REPO, timeout: 5000 });
    assert.equal(run.timedOut, true);
    assert.ok(existsSync(beat) && statSync(beat).size > 0, 'the grandchild did not start');
    const size = statSync(beat).size;
    await new Promise((done) => setTimeout(done, 600));
    assert.equal(statSync(beat).size, size, 'the grandchild is still alive after the limit');
  });

  test('edgeCandidates names the three places, and skips a root that is not set', () => {
    assert.deepEqual(
      edgeCandidates({ 'ProgramFiles(x86)': 'A', ProgramFiles: 'B', LOCALAPPDATA: 'C' }).map((path) => path.replace(/\\/g, '/')),
      ['A/Microsoft/Edge/Application/msedge.exe', 'B/Microsoft/Edge/Application/msedge.exe', 'C/Microsoft/Edge/Application/msedge.exe'],
    );
    assert.deepEqual(edgeCandidates({ ProgramFiles: 'B', LOCALAPPDATA: '' }).length, 1);
  });
});

describe('(c) the CLI with no Edge: the failures of the tool are an error with code 2, never pass', () => {
  before(() => {
    assert.ok(existsSync(join(WEB, 'node_modules', 'vitest', 'vitest.mjs')), 'vitest not found; run `npm ci` in web/');
  });

  const expectError = (run, reason) => {
    assert.equal(run.code, 2, run.raw);
    assert.equal(run.result.result, 'error');
    assert.equal(run.result.reason, reason, run.raw);
    assert.equal(typeof run.result.detail === 'string' || run.result.detail === null, true);
  };

  test('a bad argument, a missing argument and a value that is not yes or no', () => {
    const state = snapshot();
    expectError(runCli(['--dump', 'x', '--bogus', 'y']), 'bad-arguments');
    expectError(runCli(['--dump', dir('d'), '--work', join(root, 'never'), '--repo', REPO]), 'bad-arguments');
    expectError(runCli([]), 'bad-arguments');
    expectError(runCli(cliArgs({ dump: dir('d'), work: join(root, 'never'), captured: 'maybe' })), 'bad-arguments');
    // The dump must be a folder.
    expectError(runCli(cliArgs({ dump: join(root, 'no-such-dump'), work: join(root, 'never') })), 'bad-arguments');
    assert.equal(existsSync(join(root, 'never')), false, 'a failure before the steps must not make the work folder');
    assertUntouched(state);
  });

  test('a repo with no web/node_modules', () => {
    const state = snapshot();
    const repo = dir('repo-empty');
    expectError(runCli(cliArgs({ dump: dir('d'), work: join(root, 'w-nm'), repo })), 'no-node-modules');
    assertUntouched(state);
  });

  test('a work folder that is not empty, or that lies in the repo', () => {
    const state = snapshot();
    const full = dir('work-full');
    writeFileSync(join(full, 'old.html'), '<p>an old dump</p>');
    expectError(runCli(cliArgs({ dump: dir('d'), work: full })), 'work-not-empty');
    assert.equal(readFileSync(join(full, 'old.html'), 'utf8'), '<p>an old dump</p>', 'the tool must not touch a work folder that is not empty');
    expectError(runCli(cliArgs({ dump: dir('d'), work: join(REPO, 'drift-probe-work-folder') })), 'work-in-repo');
    expectError(runCli(cliArgs({ dump: dir('d'), work: REPO })), 'work-in-repo');
    expectError(runCli(cliArgs({ dump: dir('d'), work: join(FIXTURES, 'out') })), 'work-in-repo');
    // The fixtures of the repo as the dump would compare them with themselves and give pass: a dump in the repo is an error, and no work folder is made.
    const notMade = join(root, 'w-dump-in-repo');
    expectError(runCli(cliArgs({ dump: FIXTURES, work: notMade })), 'dump-in-repo');
    expectError(runCli(cliArgs({ dump: REPO, work: notMade })), 'dump-in-repo');
    assert.equal(existsSync(notMade), false);
    // The negative pair: an empty folder outside the repo is accepted, and the run goes on to the dump.
    const fine = runCli(cliArgs({ dump: dir('d'), work: dir('work-empty') }));
    assert.equal(fine.result.reason === 'work-not-empty' || fine.result.reason === 'work-in-repo', false, fine.raw);
    assertUntouched(state);
  });

  test('an empty dump: drift with code 1 when /browse was captured; error with code 2 when not; L3 does not run', () => {
    const state = snapshot();
    const yes = runCli(cliArgs({ dump: dir('empty'), work: join(root, 'w-yes'), captured: 'yes' }));
    assert.equal(yes.code, 1, yes.raw);
    assert.equal(yes.result.result, 'drift');
    assert.deepEqual(yes.result.findings, PROBE.map(({ file, screen }) => ({ kind: 'missing', file, screen })));
    assert.deepEqual(yes.result.executed, {});
    const no = runCli(cliArgs({ dump: dir('empty'), work: join(root, 'w-no'), captured: 'no' }));
    assert.equal(no.code, 2, no.raw);
    expectError(no, 'probe-files-missing');
    assert.deepEqual(no.result.findings, yes.result.findings);
    // Only files with probe: false in the dump are not files of the probe: same result.
    const other = dir('other');
    writeFileSync(join(other, 'browse-progress-row.html'), readFileSync(join(FIXTURES, 'browse-progress-row.html')));
    assert.equal(runCli(cliArgs({ dump: other, work: join(root, 'w-other') })).result.findings.length, PROBE.length);
    assertUntouched(state);
  });

  test('the output holds no address and no more than the fields of the result', () => {
    const run = runCli(cliArgs({ dump: dir('empty'), work: join(root, 'w-out') }));
    assert.deepEqual(Object.keys(run.result), ['result', 'reason', 'detail', 'findings', 'executed']);
    assert.equal(/https?:\/\//.test(run.raw), false);
  });
});

describe('(c) work folder in the repo: a folder named like ..x, and a junction into the repo', () => {
  test('a folder `..x` of the repo is in the repo; a sibling folder of the repo is not', () => {
    const state = snapshot();
    const run = runCli(cliArgs({ dump: dir('d'), work: join(REPO, '..drift-probe-work') }));
    assert.equal(run.result.reason, 'work-in-repo', run.raw);
    assert.equal(existsSync(join(REPO, '..drift-probe-work')), false);
    // The negative pair: a folder next to the repo (not in it) is accepted, and the run goes on to the dump.
    const sibling = join(REPO, '..', `drift-probe-sibling-${process.pid}`);
    try {
      const next = runCli(cliArgs({ dump: dir('d'), work: sibling }));
      assert.notEqual(next.result.reason, 'work-in-repo', next.raw);
      // The empty dump ends the run before the first write, so the folder next to the repo is not made.
      assert.equal(existsSync(sibling), false, 'the tool made the work folder next to the repo for an empty dump');
    } finally {
      rmSync(sibling, { recursive: true, force: true });
    }
    assertUntouched(state);
  });

  test('a work folder that is not made yet, under a junction that points into the repo, is in the repo', () => {
    const state = snapshot();
    const link = join(dir('junction'), 'link');
    symlinkSync(REPO, link, 'junction');
    try {
      const run = runCli(cliArgs({ dump: dir('d'), work: join(link, 'not-made-yet') }));
      assert.equal(run.result.reason, 'work-in-repo', run.raw);
      assert.equal(existsSync(join(REPO, 'not-made-yet')), false, 'the tool made a folder in the repo through the junction');
      // A dump through the junction into the repo is in the repo too.
      const dumpRun = runCli(cliArgs({ dump: join(link, 'web', 'page', 'drivers', 'netflix', 'fixtures'), work: join(dir('w'), 'not-made-yet') }));
      assert.equal(dumpRun.result.reason, 'dump-in-repo', dumpRun.raw);
      // The negative pair: the same junction folder name under a plain temp folder is accepted.
      assert.notEqual(runCli(cliArgs({ dump: dir('d'), work: join(dir('plain'), 'not-made-yet') })).result.reason, 'work-in-repo');
    } finally {
      // The junction goes before the cleanup of the temp root, so no recursive removal can go through it into the repo.
      rmdirSync(link);
    }
    assert.equal(existsSync(join(REPO, 'tools', 'drift-probe-assess.mjs')), true, 'the removal of the junction removed files of the repo');
    assertUntouched(state);
  });
});

describe('classifyL3: the red cases of the report of Vitest', () => {
  const probeFiles = new Set(['browse.html', 'modal.html']);
  const passed = (fixtures) => ({ status: 'passed', fullName: 'ok', meta: { fixtures } });
  const failed = (fullName, fixtures) => ({ status: 'failed', fullName, meta: fixtures === undefined ? {} : { fixtures } });

  test('a green report has no red case (the negative pair of the rows below)', () => {
    const result = classifyL3({ testResults: [{ name: 'a.edge.test.ts', status: 'passed', assertionResults: [passed(['browse.html'])] }] }, probeFiles);
    assert.deepEqual(result, { red: {}, redOutside: [], anyRed: false });
  });

  test('a red case stands on the probe files of its meta.fixtures; one case on two files counts for both', () => {
    const report = { testResults: [{ status: 'failed', assertionResults: [failed('on one', ['browse.html']), failed('on two', ['browse.html', 'modal.html']), failed('on two', ['browse.html', 'modal.html'])] }] };
    assert.deepEqual(classifyL3(report, probeFiles), { red: { 'browse.html': ['on one', 'on two'], 'modal.html': ['on two'] }, redOutside: [], anyRed: true });
  });

  test('a red case with no probe file in meta.fixtures is outside; so is a red case with no meta at all', () => {
    const report = { testResults: [{ status: 'failed', assertionResults: [failed('other file', ['watch.html']), failed('no meta', undefined), { status: 'failed', title: 'bare' }] }] };
    const result = classifyL3(report, probeFiles);
    assert.deepEqual(result.red, {});
    assert.deepEqual(result.redOutside, ['bare', 'no meta', 'other file']);
    assert.equal(result.anyRed, true);
  });

  test('a file of tests that failed with no case is a suite outside; a failed case in a file that failed is not counted twice', () => {
    const none = classifyL3({ testResults: [{ name: 'C:\\repo\\web\\page\\edge\\netflix-x.edge.test.ts', status: 'failed', assertionResults: [] }] }, probeFiles);
    assert.deepEqual(none, { red: {}, redOutside: ['suite netflix-x.edge.test.ts'], anyRed: true });
    const both = classifyL3({ testResults: [{ name: 'a.test.ts', status: 'failed', assertionResults: [failed('x', ['modal.html'])] }] }, probeFiles);
    assert.deepEqual(both, { red: { 'modal.html': ['x'] }, redOutside: [], anyRed: true });
  });

  test('a file of tests with an error of its own (a hook, the start of Edge) is a suite outside, also next to red cases', () => {
    const withError = { name: 'C:\\w\\netflix.edge.test.ts', status: 'failed', message: 'Edge did not start', assertionResults: [failed('x', ['modal.html'])] };
    assert.deepEqual(classifyL3({ testResults: [withError] }, probeFiles), { red: { 'modal.html': ['x'] }, redOutside: ['suite netflix.edge.test.ts'], anyRed: true });
    // The negative pair: an empty or blank message is no error of the file.
    for (const message of ['', '  ']) {
      assert.deepEqual(classifyL3({ testResults: [{ ...withError, message }] }, probeFiles).redOutside, []);
    }
  });

  test('a skipped or pending case is not red; a report with no list is not red either', () => {
    const report = { testResults: [{ status: 'passed', assertionResults: [{ status: 'skipped', meta: { fixtures: ['browse.html'] } }, { status: 'pending' }] }] };
    assert.deepEqual(classifyL3(report, probeFiles), { red: {}, redOutside: [], anyRed: false });
    assert.deepEqual(classifyL3({}, probeFiles), { red: {}, redOutside: [], anyRed: false });
  });
});

describe('(c) the CLI on a stub repo: each failure of a step is an error with code 2, never pass or drift', () => {
  const STUB_HTML = '<body><a data-uia="nav-home"></a></body>';
  const jsdomPath = join(WEB, 'node_modules', 'jsdom');
  let fakeEdge;

  before(() => {
    // A file named like msedge.exe is enough: the stub Vitest never starts it, and the tool only looks for it.
    fakeEdge = dir('fake-edge');
    mkdirSync(join(fakeEdge, 'Microsoft', 'Edge', 'Application'), { recursive: true });
    writeFileSync(join(fakeEdge, 'Microsoft', 'Edge', 'Application', 'msedge.exe'), '');
  });

  /** A repo with the files the tool reads, and stubs for the sanitizer, `build-page.mjs` and Vitest; `mode` of the stub Vitest is the env `STUB_MODE`. */
  function makeStubRepo(name, { hostLiterals = true } = {}) {
    const repo = dir(name);
    const web = join(repo, 'web');
    const put = (path, text) => {
      mkdirSync(join(path, '..'), { recursive: true });
      writeFileSync(path, text);
    };
    put(join(web, 'page', 'drivers', 'netflix', 'fixtures', 'screens.json'), JSON.stringify([{ file: 'a.html', screen: 'browse', probe: true }, { file: 'b.html', screen: 'error', probe: false }]));
    put(join(web, 'page', 'drivers', 'netflix', 'fixtures', 'a.html'), STUB_HTML);
    put(join(web, 'node_modules', 'jsdom', 'index.js'), `module.exports = require(${JSON.stringify(jsdomPath)});\n`);
    if (hostLiterals) put(join(web, 'contracts', 'host', 'host-literals.json'), '{}');
    put(
      join(web, 'scripts', 'sanitize-fixture.mjs'),
      [
        "import { copyFileSync } from 'node:fs';",
        "import { resolve } from 'node:path';",
        "import { fileURLToPath } from 'node:url';",
        "export const KEPT_UIA = new Set(['nav-home']);",
        '// The same guard as `web/scripts/sanitize-fixture.mjs`: the CLI runs only when argv[1] is the real path of the module.',
        'if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {',
        "  if (process.env.STUB_SANITIZE === 'fail') { console.error('sanitize-fixture: stub failure'); process.exit(1); }",
        "  const at = (flag) => process.argv[process.argv.indexOf(flag) + 1];",
        "  copyFileSync(at('--in'), at('--out'));",
        '}',
      ].join('\n'),
    );
    put(join(web, 'scripts', 'build-page.mjs'), "if (process.env.STUB_BUILD === 'fail') { console.error('build-page: stub failure'); process.exit(1); }\n");
    put(
      join(web, 'node_modules', 'vitest', 'vitest.mjs'),
      [
        "import { writeFileSync } from 'node:fs';",
        "const mode = process.env.STUB_MODE ?? 'green';",
        "const file = process.argv.find((arg) => arg.startsWith('--outputFile.json=')).slice('--outputFile.json='.length);",
        "const passed = { status: 'passed', fullName: 'a case', meta: { fixtures: ['a.html'] } };",
        "const write = (testResults) => writeFileSync(file, JSON.stringify({ testResults }));",
        "if (mode === 'no-report') process.exit(1);",
        "if (mode === 'bad-json') { writeFileSync(file, 'not json'); process.exit(0); }",
        "if (mode === 'silent') { write([{ status: 'passed', assertionResults: [passed] }]); process.exit(1); }",
        "if (mode === 'suite-failed') { write([{ name: 'x.edge.test.ts', status: 'failed', assertionResults: [] }]); process.exit(1); }",
        "if (mode === 'red-outside') { write([{ status: 'failed', assertionResults: [passed, { status: 'failed', fullName: 'a shell case', meta: { fixtures: [] } }] }]); process.exit(1); }",
        "if (mode === 'red-probe') { write([{ status: 'failed', assertionResults: [{ status: 'failed', fullName: 'a red case', meta: { fixtures: ['a.html'] } }] }]); process.exit(1); }",
        "if (mode === 'zero-cases') { write([{ status: 'passed', assertionResults: [] }]); process.exit(0); }",
        "if (mode === 'no-list') { writeFileSync(file, JSON.stringify({ success: false })); process.exit(1); }",
        "if (mode === 'file-error') { write([{ name: 'n.edge.test.ts', status: 'failed', message: 'Edge did not start', assertionResults: [{ status: 'failed', fullName: 'a red case', meta: { fixtures: ['a.html'] } }] }]); process.exit(1); }",
        "write([{ status: 'passed', assertionResults: [passed] }]);",
      ].join('\n'),
    );
    return repo;
  }

  const stubDump = (name, html = STUB_HTML) => {
    const path = dir(name);
    writeFileSync(join(path, 'a.html'), html);
    return path;
  };
  const edgeEnv = (extra = {}) => ({ ...process.env, 'ProgramFiles(x86)': fakeEdge, ProgramFiles: '', LOCALAPPDATA: '', ...extra });
  /** The files of a stub repo (not node_modules) and their text. */
  const stubState = (repo) =>
    readdirSync(repo, { recursive: true })
      .map((name) => String(name))
      .filter((name) => !name.split(/[\\/]/).includes('node_modules') && isFileAt(join(repo, name)))
      .sort()
      .map((name) => [name, readFileSync(join(repo, name), 'utf8')]);
  const isFileAt = (path) => statSync(path).isFile();

  /** Runs the CLI on a stub repo; (e): the stub repo is as before the run, with any result. */
  const runStub = (repo, extra = {}, captured = 'yes', dump = stubDump('dump')) => {
    const work = join(root, `stub-work-${++counter}`);
    const state = stubState(repo);
    const run = runCli(cliArgs({ dump, work, repo, captured }), edgeEnv(extra));
    assert.deepEqual(stubState(repo), state, `the run changed the stub repo: ${run.raw}`);
    return { ...run, work };
  };

  test('the stub repo with a green L3 gives pass: the negative pair of every failure below', () => {
    const run = runStub(makeStubRepo('stub-green'));
    assert.equal(run.code, 0, run.raw);
    assert.deepEqual(run.result, { result: 'pass', reason: null, detail: null, findings: [], executed: { 'a.html': 1 } });
    assert.ok(existsSync(join(run.work, 'fixtures', 'a.html')) && existsSync(join(run.work, 'l3-report.json')));
  });

  test('a --repo through a junction runs the sanitizer by its real path: pass, as on the real path', () => {
    const repo = makeStubRepo('stub-real');
    const link = join(dir('stub-junction'), 'link');
    symlinkSync(repo, link, 'junction');
    try {
      const run = runStub(link);
      assert.equal(run.code, 0, run.raw);
      assert.equal(run.result.result, 'pass', run.raw);
    } finally {
      rmdirSync(link);
    }
  });

  test('a sanitizer that exits with a code other than 0 is sanitize-failed', () => {
    const run = runStub(makeStubRepo('stub-sanitize'), { STUB_SANITIZE: 'fail' });
    assert.equal(run.code, 2, run.raw);
    assert.equal(run.result.reason, 'sanitize-failed');
    assert.match(run.result.detail, /a\.html/);
  });

  test('a build-page that exits with a code other than 0 is build-page-failed', () => {
    const run = runStub(makeStubRepo('stub-build'), { STUB_BUILD: 'fail' });
    assert.equal(run.code, 2, run.raw);
    assert.equal(run.result.reason, 'build-page-failed');
  });

  test('no host-literals.json and no msedge.exe are errors found before the first write: the work folder is not made', () => {
    const noLiterals = runStub(makeStubRepo('stub-no-literals', { hostLiterals: false }));
    assert.equal(noLiterals.code, 2, noLiterals.raw);
    assert.equal(noLiterals.result.reason, 'no-host-literals');
    assert.equal(existsSync(noLiterals.work), false);
    const noEdge = runStub(makeStubRepo('stub-no-edge'), { 'ProgramFiles(x86)': '' });
    assert.equal(noEdge.code, 2, noEdge.raw);
    assert.equal(noEdge.result.reason, 'no-edge');
    assert.equal(existsSync(noEdge.work), false);
  });

  test('a report that is missing, not JSON, with no list of test files, or silent about a failed run is l3-no-report', () => {
    for (const mode of ['no-report', 'bad-json', 'no-list', 'silent']) {
      const run = runStub(makeStubRepo(`stub-${mode}`), { STUB_MODE: mode });
      assert.equal(run.code, 2, `${mode}: ${run.raw}`);
      assert.equal(run.result.reason, 'l3-no-report', `${mode}: ${run.raw}`);
    }
  });

  test('a suite that did not run and a red case outside the probe files are errors, never drift', () => {
    for (const mode of ['suite-failed', 'red-outside', 'file-error']) {
      const run = runStub(makeStubRepo(`stub-${mode}`), { STUB_MODE: mode });
      assert.equal(run.code, 2, `${mode}: ${run.raw}`);
      assert.equal(run.result.reason, 'l3-red-outside-dump', `${mode}: ${run.raw}`);
      assert.equal(run.result.findings.at(-1).kind, 'l3-red-outside');
    }
  });

  test('a red case on a probe file is drift with the case; zero cases is drift with /browse and error without it', () => {
    const red = runStub(makeStubRepo('stub-red'), { STUB_MODE: 'red-probe' });
    assert.equal(red.code, 1, red.raw);
    assert.deepEqual(red.result.findings, [{ kind: 'l3-red', file: 'a.html', screen: 'browse', cases: ['a red case'] }]);
    const zeroYes = runStub(makeStubRepo('stub-zero-yes'), { STUB_MODE: 'zero-cases' });
    assert.equal(zeroYes.code, 1, zeroYes.raw);
    assert.deepEqual(zeroYes.result.findings, [{ kind: 'zero-cases', file: 'a.html', screen: 'browse' }]);
    const zeroNo = runStub(makeStubRepo('stub-zero-no'), { STUB_MODE: 'zero-cases' }, 'no');
    assert.equal(zeroNo.code, 2, zeroNo.raw);
    assert.equal(zeroNo.result.reason, 'probe-files-missing');
  });

  test('a lost KEPT_UIA value is drift on the stub repo, and the same dump with the value is pass', () => {
    const lost = runStub(makeStubRepo('stub-lost'), {}, 'yes', stubDump('dump-lost', '<body><a data-uia="nav-home-renamed"></a></body>'));
    assert.equal(lost.code, 1, lost.raw);
    assert.deepEqual(lost.result.findings, [{ kind: 'kept-uia-missing', file: 'a.html', screen: 'browse', uia: ['nav-home'] }]);
    assert.equal(runStub(makeStubRepo('stub-kept'), {}, 'yes', stubDump('dump-kept')).code, 0);
  });

  test('a file of the dump that the list does not name as a probe file is not read', () => {
    const dump = stubDump('dump-extra');
    writeFileSync(join(dump, 'b.html'), '<body>not a probe file</body>');
    writeFileSync(join(dump, 'c.html'), '<body>not in the list</body>');
    const run = runStub(makeStubRepo('stub-extra'), {}, 'yes', dump);
    assert.equal(run.code, 0, run.raw);
    assert.deepEqual(readdirSyncSorted(join(run.work, 'fixtures')), ['a.html']);
  });
});

describe('(d) integration on headless Edge: copies of the repo fixtures as the dump', () => {
  before(() => {
    assert.ok(existsSync(join(WEB, 'node_modules', 'vitest', 'vitest.mjs')), 'vitest not found; run `npm ci` in web/');
    assert.ok(existsSync(join(WEB, 'contracts', 'host', 'host-literals.json')), 'web/contracts/host/host-literals.json not found; run `npm run contracts` in web/');
    assert.ok(edgeCandidates().some((path) => existsSync(path)), 'msedge.exe not found');
  });

  /** Runs the CLI, writes the time to the diagnostic (the plan records it) and checks the repo afterwards (e). */
  function assess(t, name, dump, captured = 'yes') {
    const state = snapshot();
    const started = Date.now();
    const run = runCli(cliArgs({ dump, work: join(root, `work-${name}`), captured }));
    t.diagnostic(`${name}: ${Math.round((Date.now() - started) / 1000)} s; exit ${run.code}; result ${run.result.result}; executed ${JSON.stringify(run.result.executed)}`);
    t.diagnostic(`${name}: findings ${JSON.stringify(run.result.findings).slice(0, 600)}`);
    assertUntouched(state);
    return run;
  }

  test('copies of the 5 probe fixtures: pass, code 0, cases on every file, no finding', { timeout: 900_000 }, (t) => {
    const run = assess(t, 'control', makeDump('control'));
    assert.equal(run.code, 0, run.raw);
    assert.equal(run.result.result, 'pass');
    assert.deepEqual(run.result.findings, []);
    assert.deepEqual(Object.keys(run.result.executed).sort(), [...PROBE_FILES].sort());
    for (const file of PROBE_FILES) assert.ok(run.result.executed[file] > 0, `${file} has no executed case: ${run.raw}`);
    // The tool left the sanitized files and the report in the work folder, outside the repo.
    assert.ok(existsSync(join(root, 'work-control', 'l3-report.json')));
  });

  test('a renamed selector that the driver reads gives drift: a red case and the lost value, for title.html', { timeout: 900_000 }, (t) => {
    const dump = makeDump('renamed', {
      'title.html': (text) => {
        assert.equal(text.split(SELECTOR).length - 1, 1, `title.html must hold exactly one ${SELECTOR}`);
        return text.replace(SELECTOR, MUTATED);
      },
    });
    const run = assess(t, 'renamed', dump);
    assert.equal(run.code, 1, run.raw);
    assert.equal(run.result.result, 'drift');
    const red = run.result.findings.find((item) => item.kind === 'l3-red' && item.file === 'title.html');
    assert.ok(red, run.raw);
    assert.equal(red.screen, 'title');
    assert.ok(red.cases.length > 0 && red.cases.every((name) => typeof name === 'string' && name !== ''));
    assert.ok(run.result.findings.some((item) => item.kind === 'kept-uia-missing' && item.file === 'title.html' && item.uia.includes('play-button')), run.raw);
    // A case that stands on two files (the gate and browse in one document) is named at the file of its meta.fixtures, so another probe file may be red too.
  });

  test('a lost KEPT_UIA value that the driver does not read gives drift with the value and no red case on that file', { timeout: 900_000 }, (t) => {
    const driver = readFileSync(join(WEB, 'page', 'drivers', 'netflix', 'driver.ts'), 'utf8');
    assert.equal(driver.includes(UNREAD_UIA), false, `driver.ts names ${UNREAD_UIA}: pick another value for this case`);
    const dump = makeDump('lost', {
      'browse.html': (text) => {
        const attribute = `data-uia="${UNREAD_UIA}"`;
        assert.equal(text.split(attribute).length - 1, 1, `browse.html must hold exactly one ${attribute}`);
        return text.replace(attribute, '');
      },
    });
    const run = assess(t, 'lost', dump);
    assert.equal(run.code, 1, run.raw);
    assert.equal(run.result.result, 'drift');
    assert.deepEqual(run.result.findings, [{ kind: 'kept-uia-missing', file: 'browse.html', screen: 'browse', uia: [UNREAD_UIA] }], run.raw);
    assert.ok(run.result.executed['browse.html'] > 0);
  });

  test('a dump with part of the files: drift with the missing files when /browse was captured, error when not; the present files still ran', { timeout: 900_000 }, (t) => {
    const partial = () => {
      const path = makeDump('partial');
      rmSync(join(path, 'search.html'));
      return path;
    };
    const yes = assess(t, 'partial-yes', partial(), 'yes');
    assert.equal(yes.code, 1, yes.raw);
    assert.deepEqual(yes.result.findings, [{ kind: 'missing', file: 'search.html', screen: 'search' }]);
    assert.equal('search.html' in yes.result.executed, false);
    assert.ok(yes.result.executed['browse.html'] > 0);
    const no = assess(t, 'partial-no', partial(), 'no');
    assert.equal(no.code, 2, no.raw);
    assert.equal(no.result.reason, 'probe-files-missing');
    assert.deepEqual(no.result.findings, [{ kind: 'missing', file: 'search.html', screen: 'search' }]);
    assert.deepEqual(no.result.executed, {});
  });

  test('the time limit of L3 is an error with code 2, never pass', { timeout: 900_000 }, async (t) => {
    // The time limit of L3: the run ends with `l3-timeout`, an error with code 2 (the limit is given to `main`, not by a flag of the CLI).
    const state = snapshot();
    const lines = [];
    const outcome = await main(cliArgs({ dump: makeDump('limit'), work: join(root, 'work-limit') }), (line) => lines.push(line), { sanitize: 60_000, build: 180_000, l3: 1 });
    t.diagnostic(`limit: exit ${outcome.code}; ${lines.join('').slice(0, 300)}`);
    assert.equal(outcome.code, 2);
    assert.equal(outcome.result.reason, 'l3-timeout');
    assert.equal(lines.length, 1);
    assertUntouched(state);
    // The negative pair is the first case of this block: the same dump with the normal limit gives pass.
  });
});
