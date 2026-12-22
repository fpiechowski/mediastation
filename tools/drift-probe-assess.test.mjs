// Tests of `tools/drift-probe-assess.mjs` (AD-23 "Ocena offline", AD-19, ticket 7.1, R6): a dump of raw screens gives `pass`, `drift` or `error`.
// (a) `decide` for each row of the matrix of the ticket, each with a negative pair (the same state without the change gives `pass`);
// (b) `missingKeptUia`; (c) the CLI as a child process that needs no Edge (bad arguments, no `web/node_modules`, a work folder that is not empty or lies
// in the repo, an empty dump); (d) integration on headless Edge (no window, no account: AD-18, AD-19) with copies of the repo fixtures as the dump;
// (e) after each CLI case of (c) and (d), `git status` of the repo and the bytes of the probe fixtures are as before.
// The integration cases need `npm ci` and `npm run contracts` in `web/` and Edge. The dumps, the work folders and the reports are in its own temp
// folder; the only write in the repo is `web/page/dist/runtime.js` of `build-page.mjs` (git-ignored).
//   node --test tools/drift-probe-assess.test.mjs
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { after, before, describe, test } from 'node:test';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { decide, edgeCandidates, main, missingKeptUia, parseArgs, runNode, safeText } from './drift-probe-assess.mjs';

const REPO = fileURLToPath(new URL('../', import.meta.url));
const WEB = join(REPO, 'web');
const FIXTURES = join(WEB, 'page', 'drivers', 'netflix', 'fixtures');
const TOOL = fileURLToPath(new URL('./drift-probe-assess.mjs', import.meta.url));
const LIST = JSON.parse(readFileSync(join(FIXTURES, 'screens.json'), 'utf8'));
const PROBE = LIST.filter((entry) => entry.probe === true).map(({ file, screen }) => ({ file, screen }));
const PROBE_FILES = PROBE.map((entry) => entry.file);
const CHILD_LIMIT_MS = 600_000;
// The value that the mutations of (d) use: a `KEPT_UIA` value of `browse.html` that `driver.ts` does not name.
const UNREAD_UIA = 'nav-latest';
const SELECTOR = 'data-uia="nav-home"';
const MUTATED = 'data-uia="nav-home-renamed"';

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
function runCli(args) {
  const child = spawnSync(process.execPath, [TOOL, ...args], { cwd: REPO, encoding: 'utf8', timeout: CHILD_LIMIT_MS, maxBuffer: 64 * 1024 * 1024 });
  const lines = child.stdout.split(/\r?\n/).filter((line) => line !== '');
  assert.equal(lines.length, 1, `stdout must be one line of JSON\nexit ${child.status}\n${child.stdout}\n${child.stderr}`);
  return { code: child.status, result: JSON.parse(lines[0]), raw: child.stdout };
}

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

  test('parseArgs takes the four options and refuses the rest', () => {
    const good = ['--dump', 'd', '--work', 'w', '--repo', 'r', '--browse-captured', 'no'];
    assert.equal(parseArgs(good).browseCaptured, false);
    assert.equal(parseArgs(good.slice(0, 7).concat('yes')).browseCaptured, true);
    for (const bad of [[], good.slice(2), ['--dump', 'd'], [...good, '--x', '1'], [...good, '--dump', 'e'], good.slice(0, 7).concat('maybe'), good.slice(0, 7), ['--dump', ' ', ...good.slice(2)]]) {
      assert.throws(() => parseArgs(bad), (error) => error.reason === 'bad-arguments', JSON.stringify(bad));
    }
  });

  test('runNode stops a child at the time limit and reports it; a child that ends is not timed out', () => {
    const slow = runNode(['-e', 'setTimeout(() => {}, 20000)'], { cwd: REPO, timeout: 400 });
    assert.equal(slow.timedOut, true);
    assert.equal(slow.status, null);
    const fast = runNode(['-e', 'process.exit(3)'], { cwd: REPO, timeout: 20000 });
    assert.deepEqual([fast.timedOut, fast.status], [false, 3]);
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

  test('a renamed selector that the driver reads gives drift: a red case and the lost value, for browse.html', { timeout: 900_000 }, (t) => {
    const dump = makeDump('renamed', {
      'browse.html': (text) => {
        assert.equal(text.split(SELECTOR).length - 1, 1, `browse.html must hold exactly one ${SELECTOR}`);
        return text.replace(SELECTOR, MUTATED);
      },
    });
    const run = assess(t, 'renamed', dump);
    assert.equal(run.code, 1, run.raw);
    assert.equal(run.result.result, 'drift');
    const red = run.result.findings.find((item) => item.kind === 'l3-red' && item.file === 'browse.html');
    assert.ok(red, run.raw);
    assert.equal(red.screen, 'browse');
    assert.ok(red.cases.length > 0 && red.cases.every((name) => typeof name === 'string' && name !== ''));
    assert.ok(run.result.findings.some((item) => item.kind === 'kept-uia-missing' && item.file === 'browse.html' && item.uia.includes('nav-home')), run.raw);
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
