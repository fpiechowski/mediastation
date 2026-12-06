// Tests of `l3-fixture-cases.mjs` (AD-19, ticket 4.5), without a browser or an account (L4): the pure count on synthetic reports and the CLI
// as a child process on a report in a temp folder.
//   node --test tools/l3-fixture-cases.test.mjs
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { after, before, test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { fixtureCaseCounts, formatCounts } from './l3-fixture-cases.mjs';

const SCRIPT = fileURLToPath(new URL('./l3-fixture-cases.mjs', import.meta.url));
const LIST = [
  { file: 'a.html', screen: 'browse', probe: true },
  { file: 'b.html', screen: 'browse', probe: false },
  { file: 'c.html', screen: 'error', probe: false },
];
const kase = (status, fixtures) => (fixtures === undefined ? { status } : { status, meta: { fixtures } });
const report = (...cases) => ({ testResults: [{ assertionResults: cases }] });

let dir;
before(() => {
  dir = mkdtempSync(join(tmpdir(), 'ms-l3-counts-'));
});
after(() => {
  rmSync(dir, { recursive: true, force: true });
});

const cli = (...args) => spawnSync(process.execPath, [SCRIPT, ...args], { encoding: 'utf8', timeout: 30_000 });
const write = (name, value) => {
  const path = join(dir, name);
  writeFileSync(path, typeof value === 'string' ? value : JSON.stringify(value));
  return path;
};

test('counts passed and failed cases per file and keeps the order of the list', () => {
  const result = fixtureCaseCounts(report(kase('passed', ['b.html']), kase('failed', ['b.html']), kase('passed', ['a.html'])), LIST);
  assert.deepEqual(result.rows, [
    { file: 'a.html', probe: true, executed: 1 },
    { file: 'b.html', probe: false, executed: 2 },
    { file: 'c.html', probe: false, executed: 0 },
  ]);
  assert.deepEqual(result.unknown, []);
});

test('does not count skipped, pending and todo cases, and a case with no meta', () => {
  const result = fixtureCaseCounts(report(kase('skipped', ['a.html']), kase('pending', ['a.html']), kase('todo', ['a.html']), kase('passed'), kase('passed', 'a.html'), { status: 'passed', meta: {} }), LIST);
  assert.deepEqual(
    result.rows.map((row) => row.executed),
    [0, 0, 0],
  );
});

test('counts a case with two files for both files, and once for a file named twice', () => {
  const result = fixtureCaseCounts(report(kase('passed', ['a.html', 'b.html']), kase('passed', ['c.html', 'c.html'])), LIST);
  assert.deepEqual(
    result.rows.map((row) => row.executed),
    [1, 1, 1],
  );
});

test('adds the cases of every test file of the report', () => {
  const result = fixtureCaseCounts({ testResults: [{ assertionResults: [kase('passed', ['a.html'])] }, { assertionResults: [kase('failed', ['a.html'])] }, {}] }, LIST);
  assert.equal(result.rows[0].executed, 2);
});

test('puts a file that is not on the list in unknown, once, in the order of appearance', () => {
  const result = fixtureCaseCounts(report(kase('passed', ['z.html']), kase('passed', ['y.html', 'a.html']), kase('failed', ['z.html'])), LIST);
  assert.deepEqual(result.unknown, ['z.html', 'y.html']);
  assert.equal(result.rows[0].executed, 1);
});

test('gives 0 for every file of the list when the report has no case with files', () => {
  const result = fixtureCaseCounts(report(kase('passed')), LIST);
  assert.deepEqual(
    result.rows.map((row) => row.executed),
    [0, 0, 0],
  );
});

test('refuses a report without a testResults list', () => {
  for (const bad of [null, 5, {}, { testResults: 'x' }]) assert.throws(() => fixtureCaseCounts(bad, LIST), /testResults/);
});

test('formats the lines as the gate reads them', () => {
  const lines = formatCounts(fixtureCaseCounts(report(kase('passed', ['a.html']), kase('passed', ['z.html'])), LIST));
  assert.deepEqual(lines, ['L3 FIXTURE file=a.html probe=true executed=1', 'L3 FIXTURE file=b.html probe=false executed=0', 'L3 FIXTURE file=c.html probe=false executed=0', 'L3 FIXTURE-UNKNOWN file=z.html']);
});

test('CLI: prints the lines and exits 0', () => {
  const run = cli(write('ok-report.json', report(kase('passed', ['a.html']))), write('ok-list.json', LIST));
  assert.equal(run.status, 0, run.stderr);
  assert.equal(run.stdout.trim().split(/\r?\n/).join('|'), 'L3 FIXTURE file=a.html probe=true executed=1|L3 FIXTURE file=b.html probe=false executed=0|L3 FIXTURE file=c.html probe=false executed=0');
});

test('CLI: reads screens.json of the Netflix driver when no list is given', () => {
  const list = JSON.parse(readFileSync(fileURLToPath(new URL('../web/page/drivers/netflix/fixtures/screens.json', import.meta.url)), 'utf8'));
  const first = list[0];
  const run = cli(write('default-report.json', report(kase('passed', [first.file]))));
  assert.equal(run.status, 0, run.stderr);
  // One line per entry of the list, in its order, and the case counted for the file that it names.
  const lines = run.stdout.trim().split(/\r?\n/);
  assert.equal(lines.length, list.length);
  assert.equal(lines[0], `L3 FIXTURE file=${first.file} probe=${first.probe === true} executed=1`);
  assert.deepEqual(
    lines.map((line) => line.split(' ')[2]),
    list.map((entry) => `file=${entry.file}`),
  );
});

test('CLI: exits 1 for a file that the list does not have, after the lines of the list', () => {
  const run = cli(write('unknown-report.json', report(kase('passed', ['z.html']))), write('unknown-list.json', LIST));
  assert.equal(run.status, 1);
  assert.match(run.stdout, /^L3 FIXTURE-UNKNOWN file=z\.html$/m);
  assert.match(run.stdout, /^L3 FIXTURE file=a\.html probe=true executed=0$/m);
});

test('CLI: exits 1 for a report that is not JSON, has no testResults, or is missing, and for a list that is not a list', () => {
  assert.equal(cli(write('not-json.json', 'not json'), write('l1.json', LIST)).status, 1);
  assert.equal(cli(write('no-results.json', { numTotalTests: 1 }), write('l2.json', LIST)).status, 1);
  assert.equal(cli(join(dir, 'no-such-report.json'), write('l3.json', LIST)).status, 1);
  assert.equal(cli(write('r4.json', report()), write('bad-list.json', { file: 'a.html' })).status, 1);
});

test('CLI: exits 2 for no argument, too many arguments and an empty argument', () => {
  assert.equal(cli().status, 2);
  assert.equal(cli('a', 'b', 'c').status, 2);
  assert.equal(cli(' ').status, 2);
});
