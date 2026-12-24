// Tests of `drift-probe-summary.mjs` (AD-23, ticket 7.6) without a browser, an account, a network or a real toast: one test for each row
// of the matrix of the plan (the name starts with the ID of the row), with a negative case for each. Every test that can alert passes
// its own `sink`. The folders of the runs and of the output live in `mkdtempSync` folders. Dates are local (`new Date(y, m, d, h, min)`)
// in December 2026, a month with no change of the clock.
//   node --test tools/drift-probe-summary.test.mjs
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, rmSync, statSync, utimesSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { spawnSync } from 'node:child_process';
import { fileURLToPath, pathToFileURL } from 'node:url';
import {
  CONFIG_PATH,
  NETWORK_PATTERNS,
  TOAST_FILE_ENV,
  TOAST_SCRIPT,
  WindowError,
  alertText,
  alreadyRanTonight,
  fileSink,
  findNetworkCalls,
  main,
  nightAt,
  parseWindow,
  probeOutcome,
  readProbeReports,
  sinkFromEnv,
  summarize,
  toastSink,
  tonightReport,
} from './drift-probe-summary.mjs';

const TOOL = join(dirname(fileURLToPath(import.meta.url)), 'drift-probe-summary.mjs');
const WINDOW = { windowStart: '01:00', windowEnd: '04:00' };
const OVERNIGHT = { windowStart: '23:00', windowEnd: '02:00' };
const at = (day, hour, minute = 0) => new Date(2026, 11, day, hour, minute);
const stamp = (d) => d.toISOString().replace(/[-:]/g, '').replace(/\.\d+Z$/, 'Z');

let counter = 0;
/** A report of a run as `New-LiveRunReport` writes it: one item `drift-probe` (or the given items). */
function report(startedAt, { trigger = 'probe', result = 'pass', reason = null, verdict = 'green', items, runId } = {}) {
  counter += 1;
  return {
    schemaVersion: 1,
    runId: runId ?? `${stamp(startedAt)}-${counter.toString(16).padStart(6, '0')}`,
    trigger,
    scope: null,
    startedAt: startedAt.toISOString(),
    endedAt: new Date(startedAt.getTime() + 60_000).toISOString(),
    verdict,
    items: items ?? [{ id: 'drift-probe', mapStatus: null, result, reason, evidence: '' }],
  };
}

const temp = () => mkdtempSync(join(tmpdir(), 'drift-probe-summary-'));
const cleanup = (...dirs) => dirs.forEach((dir) => rmSync(dir, { recursive: true, force: true }));
const writeRuns = (dir, reports) => reports.forEach((r) => {
  mkdirSync(join(dir, r.runId), { recursive: true });
  writeFileSync(join(dir, r.runId, 'report.json'), JSON.stringify(r));
});

/** A temp config, a temp folder of runs and a temp output; `check` gets the paths and `argv(command)`. */
function sandbox(check, { config = { ...WINDOW, nights: 7 }, reports = [] } = {}) {
  const dir = temp();
  try {
    const paths = { dir, runs: join(dir, 'runs'), out: join(dir, 'out'), config: join(dir, 'config.json') };
    mkdirSync(paths.runs);
    writeFileSync(paths.config, JSON.stringify(config));
    writeRuns(paths.runs, reports);
    const argv = (command) => [command, '--config', paths.config, '--runs', paths.runs, ...(command === 'summary' ? ['--out', paths.out] : [])];
    return check({ ...paths, argv });
  } finally {
    cleanup(dir);
  }
}

// ---- The window and the night -------------------------------------------------------------------------------------------------------
test('R4-T1: a probe report of the current night gives ranTonight true', () => {
  assert.equal(alreadyRanTonight([report(at(22, 1, 5))], at(22, 2), WINDOW), true);
});

test('R4-T2: a night across midnight: a report at 23:30 holds at 01:00 of the next day', () => {
  assert.equal(alreadyRanTonight([report(at(21, 23, 30))], at(22, 1), OVERNIGHT), true);
  assert.equal(alreadyRanTonight([report(at(21, 23, 30))], at(21, 23, 45), OVERNIGHT), true);
  // Negative: the report of the night before.
  assert.equal(alreadyRanTonight([report(at(20, 23, 30))], at(22, 1), OVERNIGHT), false);
  const night = nightAt(at(22, 1), OVERNIGHT);
  assert.equal(night.date, '2026-12-21');
  assert.deepEqual([night.start.getTime(), night.end.getTime()], [at(21, 23).getTime(), at(22, 2).getTime()]);
});

test('R4-T3: a report of the previous night is not tonight (negative)', () => {
  assert.equal(alreadyRanTonight([report(at(21, 1, 5))], at(22, 2), WINDOW), false);
});

test('R4-T4: a report of another trigger is not tonight (negative)', () => {
  for (const trigger of ['epic', 'measure', 'backlog']) {
    assert.equal(alreadyRanTonight([report(at(22, 1, 5), { trigger })], at(22, 2), WINDOW), false, trigger);
  }
  assert.equal(alreadyRanTonight([report(at(22, 1, 5), { trigger: 'epic' }), report(at(22, 1, 6))], at(22, 2), WINDOW), true);
});

test('R4-T5: now outside the window: there is no current night (negative)', () => {
  assert.equal(alreadyRanTonight([report(at(22, 1, 5))], at(22, 12), WINDOW), false);
  assert.equal(nightAt(at(22, 12), WINDOW), null);
  assert.equal(tonightReport([report(at(22, 1, 5))], at(22, 4), WINDOW), null);
  assert.equal(nightAt(at(22, 1), WINDOW).date, '2026-12-22');
});

test('R4-T6: no window: the functions throw WindowError no-window, the CLI refuses with code 2 and writes nothing', () => {
  for (const window of [{ windowStart: '', windowEnd: '04:00' }, { windowEnd: '04:00' }, { windowStart: '01:00' }, { windowStart: '01:00', windowEnd: null }, {}, null]) {
    for (const call of [() => alreadyRanTonight([], at(22, 2), window), () => summarize([], at(22, 5), window), () => nightAt(at(22, 2), window), () => parseWindow(window)]) {
      assert.throws(call, (error) => error instanceof WindowError && error.reason === 'no-window');
    }
  }
  sandbox(({ argv, out }) => {
    const result = main({ argv: argv('summary'), now: at(22, 5), sink: () => assert.fail('no alert expected') });
    assert.deepEqual([result.code, result.output], [2, { result: 'refused', reason: 'no-window' }]);
    assert.equal(existsSync(out), false);
  }, { config: { windowStart: '', windowEnd: '' } });
  // The CLI as a process, with its own config of an empty window.
  const dir = temp();
  try {
    writeFileSync(join(dir, 'config.json'), JSON.stringify({ windowStart: '', windowEnd: '', nights: 7 }));
    const run = spawnSync(process.execPath, [TOOL, 'summary', '--config', join(dir, 'config.json'), '--runs', join(dir, 'runs'), '--out', join(dir, 'out')], { encoding: 'utf8' });
    assert.equal(run.status, 2, run.stderr);
    assert.deepEqual(JSON.parse(run.stdout), { result: 'refused', reason: 'no-window' });
    assert.deepEqual(readdirSync(dir), ['config.json']);
    const bad = spawnSync(process.execPath, [TOOL, 'summary', '--bogus', 'x'], { encoding: 'utf8' });
    assert.equal(bad.status, 1);
    assert.equal(JSON.parse(bad.stdout).reason, 'bad-argument');
    // The file of the repo: the keys of the config. The window is empty until the measurement (7.9), so this test does not read its value.
    const shipped = JSON.parse(readFileSync(CONFIG_PATH, 'utf8'));
    assert.deepEqual([typeof shipped.windowStart, typeof shipped.windowEnd, shipped.nights], ['string', 'string', 7]);
  } finally {
    cleanup(dir);
  }
});

test('R4-T6: a wrong window is a bad-window error with code 1 (negative)', () => {
  for (const window of [{ windowStart: '25:00', windowEnd: '04:00' }, { windowStart: '01:00', windowEnd: '01:00' }, { windowStart: '1:00', windowEnd: '04:00' }, { windowStart: '01:00', windowEnd: '04:60' }, { windowStart: 100, windowEnd: '04:00' }]) {
    assert.throws(() => parseWindow(window), (error) => error instanceof WindowError && error.reason === 'bad-window');
    sandbox(({ argv, out }) => {
      const result = main({ argv: argv('summary'), now: at(22, 5) });
      assert.equal(result.code, 1);
      assert.equal(result.output.reason, 'bad-window');
      assert.equal(existsSync(out), false);
    }, { config: window });
  }
});

// ---- The summary ---------------------------------------------------------------------------------------------------------------------
test('R6-S1: three nights, the middle one with no report is missed (and not pass, not could-not-run)', () => {
  const first = report(at(20, 1, 5));
  const last = report(at(22, 1, 5));
  const list = summarize([first, last], at(22, 5), WINDOW, 3);
  assert.deepEqual(list.map((n) => [n.date, n.outcome, n.runId]), [
    ['2026-12-20', 'pass', first.runId],
    ['2026-12-21', 'missed', null],
    ['2026-12-22', 'pass', last.runId],
  ]);
  assert.notEqual(list[1].outcome, 'pass');
  assert.notEqual(list[1].outcome, 'could-not-run');
  assert.equal(list[1].reason, null);
  assert.equal(list[0].start, at(20, 1).toISOString());
  assert.equal(list[0].end, at(20, 4).toISOString());
});

test('R6-S2: the outcome of a report comes from its drift-probe item (a green report with no item is error, negative)', () => {
  const run = (result, reason) => probeOutcome(report(at(22, 1, 5), { result, reason }));
  assert.deepEqual(run('pass', null), { outcome: 'pass', reason: null });
  assert.deepEqual(run('fail', 'drift'), { outcome: 'drift', reason: null });
  assert.deepEqual(run('fail', 'error'), { outcome: 'error', reason: 'error' });
  assert.deepEqual(run('fail', 'other-reason'), { outcome: 'error', reason: 'other-reason' });
  assert.deepEqual(run('fail', null), { outcome: 'error', reason: 'fail' });
  assert.deepEqual(run('could-not-run', 'limit'), { outcome: 'could-not-run', reason: 'limit' });
  assert.deepEqual(run('not-applicable', 'x'), { outcome: 'error', reason: 'unknown-result' });
  // Negative: no proof of `pass` is never `pass`.
  assert.deepEqual(probeOutcome(report(at(22, 1, 5), { items: [], verdict: 'green' })), { outcome: 'error', reason: 'no-probe-item' });
  assert.deepEqual(probeOutcome(report(at(22, 1, 5), { items: [{ id: 'other', result: 'pass' }], verdict: 'green' })), { outcome: 'error', reason: 'no-probe-item' });
  assert.equal(probeOutcome({ trigger: 'probe', startedAt: at(22, 1).toISOString(), verdict: 'green' }).outcome, 'error');
  assert.equal(probeOutcome(null).outcome, 'error');
  const list = summarize([report(at(22, 1, 5), { items: [], verdict: 'green' })], at(22, 5), WINDOW, 1);
  assert.equal(list[0].outcome, 'error');
});

test('R6-S3: a report with no probe item: could-not-run when its verdict is, else error', () => {
  assert.deepEqual(probeOutcome(report(at(22, 1, 5), { verdict: 'could-not-run', items: [] })), { outcome: 'could-not-run', reason: null });
  for (const verdict of ['green', 'red', 'amber']) {
    assert.equal(probeOutcome(report(at(22, 1, 5), { verdict, items: [] })).outcome, 'error', verdict);
  }
});

test('R6-S4: two reports in one night: the earliest gives the outcome', () => {
  const first = report(at(22, 1, 5));
  const second = report(at(22, 2), { result: 'could-not-run', reason: 'busy', verdict: 'could-not-run' });
  for (const reports of [[first, second], [second, first]]) {
    const [night] = summarize(reports, at(22, 5), WINDOW, 1);
    assert.deepEqual([night.outcome, night.runId], ['pass', first.runId]);
  }
  assert.equal(tonightReport([second, first], at(22, 3), WINDOW).runId, first.runId);
});

test('R6-S5: the night in progress is not on the list until it has a report', () => {
  const earlier = report(at(21, 1, 5));
  const none = summarize([earlier], at(22, 2), WINDOW, 3);
  assert.deepEqual(none.map((n) => n.date), ['2026-12-19', '2026-12-20', '2026-12-21']);
  const current = report(at(22, 1, 5));
  const withReport = summarize([earlier, current], at(22, 2), WINDOW, 3);
  assert.deepEqual(withReport.map((n) => n.date), ['2026-12-20', '2026-12-21', '2026-12-22']);
  assert.equal(withReport[2].runId, current.runId);
  // Before the start of today's window: the nights are the finished ones.
  assert.equal(summarize([], at(22, 0, 30), WINDOW, 1)[0].date, '2026-12-21');
  // A night across midnight in progress.
  assert.deepEqual(summarize([], at(22, 1), OVERNIGHT, 2).map((n) => n.date), ['2026-12-19', '2026-12-20']);
  assert.equal(summarize([], at(22, 12), OVERNIGHT, 1)[0].date, '2026-12-21');
});

test('R6-S5: a report outside every night belongs to no night; nights is 7 by default and 1 to 90 only', () => {
  const outside = report(at(21, 12));
  assert.deepEqual(summarize([outside], at(22, 5), WINDOW, 3).map((n) => n.outcome), ['missed', 'missed', 'missed']);
  assert.equal(summarize([], at(22, 5), WINDOW).length, 7);
  assert.equal(summarize([], at(22, 5), WINDOW, null).length, 7);
  for (const nights of [0, 91, 1.5, '7']) {
    assert.throws(() => summarize([], at(22, 5), WINDOW, nights), (error) => error.reason === 'bad-config', String(nights));
  }
});

// ---- The alert -----------------------------------------------------------------------------------------------------------------------
const alertSandbox = (reports, check, now = at(22, 5)) =>
  sandbox(({ argv, out, ...rest }) => {
    const calls = [];
    const sink = (alert) => calls.push(alert);
    check({ argv, out, calls, sink, now, ...rest });
  }, { reports });

test('R6-A1: a drift (and an error) on the last night writes last-alert.txt and calls the sink once', () => {
  for (const [result, reason, outcome] of [['fail', 'drift', 'drift'], ['fail', 'timeout', 'error']]) {
    const probe = report(at(22, 1, 5), { result, reason, verdict: 'red' });
    alertSandbox([probe], ({ argv, out, calls, sink, now }) => {
      const run = main({ argv: argv('summary'), now, sink });
      assert.equal(run.code, 0);
      assert.equal(run.output.alert, 'new');
      assert.equal(run.output.toast, 'shown');
      const text = `MediaStation drift probe: ${outcome} in run ${probe.runId} (night 2026-12-22).`;
      assert.equal(readFileSync(join(out, 'last-alert.txt'), 'utf8'), `${text}\n`);
      assert.deepEqual(calls, [{ outcome, runId: probe.runId, date: '2026-12-22', text }]);
      assert.equal(alertText({ outcome, runId: probe.runId, date: '2026-12-22' }), text);
      assert.equal(JSON.parse(readFileSync(join(out, 'summary.json'), 'utf8')).nights.at(-1).outcome, outcome);
    });
  }
});

test('R6-A2: pass, missed and could-not-run give no alert file and no sink call (negative)', () => {
  for (const reports of [[report(at(22, 1, 5))], [], [report(at(22, 1, 5), { result: 'could-not-run', reason: 'limit', verdict: 'could-not-run' })]]) {
    alertSandbox(reports, ({ argv, out, calls, sink, now }) => {
      const run = main({ argv: argv('summary'), now, sink });
      assert.equal(run.code, 0);
      assert.deepEqual([run.output.alert, run.output.toast], ['none', 'none']);
      assert.equal(existsSync(join(out, 'last-alert.txt')), false);
      assert.equal(existsSync(join(out, 'summary.json')), true);
      assert.deepEqual(calls, []);
    });
  }
  // An alert of an earlier night does not repeat when the last night is fine.
  const drift = report(at(21, 1, 5), { result: 'fail', reason: 'drift', verdict: 'red' });
  alertSandbox([drift, report(at(22, 1, 5))], ({ argv, out, calls, sink, now }) => {
    assert.equal(main({ argv: argv('summary'), now, sink }).output.alert, 'none');
    assert.deepEqual(calls, []);
    assert.equal(existsSync(join(out, 'last-alert.txt')), false);
  });
});

test('R6-A3: the same shown alert a second time leaves last-alert.txt as it is and does not call the sink', () => {
  alertSandbox([report(at(22, 1, 5), { result: 'fail', reason: 'drift', verdict: 'red' })], ({ argv, out, calls, sink, now }) => {
    assert.equal(main({ argv: argv('summary'), now, sink }).output.alert, 'new');
    const alertPath = join(out, 'last-alert.txt');
    const before = [readFileSync(alertPath, 'utf8'), statSync(alertPath).mtimeMs];
    const second = main({ argv: argv('summary'), now: at(22, 6), sink });
    assert.equal(second.code, 0);
    assert.deepEqual([second.output.alert, second.output.toast], ['same', 'none']);
    assert.deepEqual([readFileSync(alertPath, 'utf8'), statSync(alertPath).mtimeMs], before);
    assert.equal(calls.length, 1);
  });
});

test('R6-A3: a different alert over an existing last-alert.txt is new: the file is replaced and the sink is called (negative of same)', () => {
  const first = report(at(21, 1, 5), { result: 'fail', reason: 'drift', verdict: 'red' });
  const second = report(at(22, 1, 5), { result: 'fail', reason: 'timeout', verdict: 'red' });
  alertSandbox([first, second], ({ argv, out, calls, sink }) => {
    assert.equal(main({ argv: argv('summary'), now: at(21, 5), sink }).output.alert, 'new');
    assert.match(readFileSync(join(out, 'last-alert.txt'), 'utf8'), /drift in run .* \(night 2026-12-21\)/);
    const run = main({ argv: argv('summary'), now: at(22, 5), sink });
    assert.deepEqual([run.output.alert, run.output.toast], ['new', 'shown']);
    assert.equal(readFileSync(join(out, 'last-alert.txt'), 'utf8'), `${alertText({ outcome: 'error', runId: second.runId, date: '2026-12-22' })}\n`);
    assert.deepEqual(calls.map((c) => [c.outcome, c.runId, c.date]), [['drift', first.runId, '2026-12-21'], ['error', second.runId, '2026-12-22']]);
  });
});

test('R6-A4: a sink that throws gives toast failed, code 0, and both files are written', () => {
  alertSandbox([report(at(22, 1, 5), { result: 'fail', reason: 'drift', verdict: 'red' })], ({ argv, out, now }) => {
    const run = main({ argv: argv('summary'), now, sink: () => { throw new Error('toast broke'); } });
    assert.equal(run.code, 0);
    assert.deepEqual([run.output.alert, run.output.toast], ['new', 'failed']);
    assert.equal(existsSync(join(out, 'summary.json')), true);
    assert.match(readFileSync(join(out, 'last-alert.txt'), 'utf8'), /drift in run/);
  });
  alertSandbox([report(at(22, 1, 5), { result: 'fail', reason: 'drift', verdict: 'red' })], ({ argv, now }) => {
    assert.equal(main({ argv: argv('summary'), now, sink: () => 'no-desktop' }).output.toast, 'no-desktop');
  });
});

test('R6-A4: the default sink: the text goes in the environment, not in the command line; other systems start no process', () => {
  const alert = { outcome: 'drift', runId: 'r1', date: '2026-12-22', text: 'MediaStation drift probe: drift in run r1 (night 2026-12-22).' };
  const calls = [];
  const fake = (status, error) => (command, args, options) => { calls.push({ command, args, options }); return { status, error }; };
  assert.equal(toastSink(alert, { platform: 'win32', env: { PATH: 'x' }, spawn: fake(0) }), 'shown');
  assert.equal(calls[0].command, 'powershell.exe');
  assert.ok(calls[0].args.includes('-NoProfile') && calls[0].args.includes(TOAST_SCRIPT));
  assert.equal(calls[0].args.some((arg) => arg.includes(alert.text)), false);
  assert.equal(calls[0].options.env.MS_DRIFT_ALERT, alert.text);
  assert.equal(toastSink(alert, { platform: 'win32', spawn: fake(3) }), 'no-desktop');
  assert.equal(toastSink(alert, { platform: 'win32', spawn: fake(1) }), 'failed');
  assert.equal(toastSink(alert, { platform: 'win32', spawn: fake(null, new Error('x')) }), 'failed');
  const before = calls.length;
  assert.equal(toastSink(alert, { platform: 'linux', spawn: fake(0) }), 'no-desktop');
  assert.equal(calls.length, before);
});

// ---- The toast seam of a test (ticket 7.11) ------------------------------------------------------------------------------------------
const driftNow = at(22, 5);
const driftReports = () => [report(at(22, 1, 5), { result: 'fail', reason: 'drift', verdict: 'red' })];

test('R6-A5: with MS_DRIFT_PROBE_TOAST_FILE the alert goes to the file, toast is file and the toast sink does not run', () => {
  const reports = driftReports();
  const probe = reports[0];
  sandbox(({ argv, dir, out }) => {
    const toastFile = join(dir, 'toast.jsonl');
    // `main` with the variable and no `sink`: the file sink is the default, so `toastSink` (a real powershell.exe) never starts.
    const run = main({ argv: argv('summary'), env: { [TOAST_FILE_ENV]: toastFile }, now: driftNow });
    assert.equal(run.code, 0);
    assert.deepEqual([run.output.alert, run.output.toast], ['new', 'file']);
    const lines = readFileSync(toastFile, 'utf8').split('\n').filter(Boolean);
    assert.equal(lines.length, 1);
    const alert = JSON.parse(lines[0]);
    assert.deepEqual([alert.outcome, alert.runId, alert.date], ['drift', probe.runId, '2026-12-22']);
    assert.match(readFileSync(join(out, 'last-alert.txt'), 'utf8'), /drift in run/);
    // The same alert a second time: no new line (alert same, toast none).
    const second = main({ argv: argv('summary'), env: { [TOAST_FILE_ENV]: toastFile }, now: at(22, 6) });
    assert.deepEqual([second.output.alert, second.output.toast], ['same', 'none']);
    assert.equal(readFileSync(toastFile, 'utf8').split('\n').filter(Boolean).length, 1);
    // `fileSink` as a function: one JSON line each call, the value `file`, and no process (the file is the only effect).
    const direct = join(dir, 'direct.jsonl');
    assert.equal(fileSink(direct)({ outcome: 'error', runId: 'r1', date: '2026-12-22', text: 't' }), 'file');
    assert.equal(fileSink(direct)({ outcome: 'error', runId: 'r2', date: '2026-12-22', text: 't' }), 'file');
    assert.deepEqual(readFileSync(direct, 'utf8').trim().split('\n').map((line) => JSON.parse(line).runId), ['r1', 'r2']);
    // The code of the file sink has no network call (C1); the whole text of the tool is checked again in C1-N1.
    assert.deepEqual(findNetworkCalls(`${fileSink}\n${sinkFromEnv}`), []);
  }, { reports });
});

test('R6-A5: the CLI as a process with MS_DRIFT_PROBE_TOAST_FILE writes the alert to the file and prints toast file', () => {
  sandbox(({ config, runs, dir, out }) => {
    const toastFile = join(dir, 'toast.jsonl');
    // The window of the config holds the night of the report; the instant is the real time of the process, so the report is built
    // for the night that has just ended: its start is 90 minutes ago and the window covers the last two hours.
    const now = new Date();
    const hhmm = (d) => `${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}`;
    const start = new Date(now.getTime() - 2 * 3_600_000);
    const end = new Date(now.getTime() - 3_600_000);
    // A change of the clock inside this one hour could move the night: the plan records it as the known limit of this case.
    writeFileSync(config, JSON.stringify({ windowStart: hhmm(start), windowEnd: hhmm(end), nights: 3 }));
    const probe = report(new Date(now.getTime() - 90 * 60_000), { result: 'fail', reason: 'drift', verdict: 'red' });
    writeRuns(runs, [probe]);
    const run = spawnSync(process.execPath, [TOOL, 'summary', '--config', config, '--runs', runs, '--out', out], {
      encoding: 'utf8',
      env: { ...process.env, [TOAST_FILE_ENV]: toastFile },
    });
    assert.equal(run.status, 0, run.stderr);
    const output = JSON.parse(run.stdout.trim().split('\n').at(-1));
    assert.deepEqual([output.result, output.alert, output.toast], ['done', 'new', 'file']);
    assert.equal(JSON.parse(readFileSync(toastFile, 'utf8').trim()).runId, probe.runId);
  });
});

test('R6-A5: an explicit sink wins over MS_DRIFT_PROBE_TOAST_FILE; no variable or an empty one gives toastSink (negative)', () => {
  sandbox(({ argv, dir }) => {
    const toastFile = join(dir, 'toast.jsonl');
    const calls = [];
    const run = main({ argv: argv('summary'), env: { [TOAST_FILE_ENV]: toastFile }, now: driftNow, sink: (alert) => calls.push(alert) });
    assert.deepEqual([run.output.alert, run.output.toast], ['new', 'shown']);
    assert.equal(calls.length, 1);
    assert.equal(existsSync(toastFile), false);
  }, { reports: driftReports() });
  for (const env of [{}, { [TOAST_FILE_ENV]: '' }, { [TOAST_FILE_ENV]: '   ' }, { [TOAST_FILE_ENV]: undefined }]) {
    assert.equal(sinkFromEnv(env), toastSink, JSON.stringify(env));
  }
  assert.equal(sinkFromEnv({ [TOAST_FILE_ENV]: 'x.jsonl' }) === toastSink, false);
  // A file that cannot be written is toast failed (the sink throws), the summary is still written.
  sandbox(({ argv, dir }) => {
    const run = main({ argv: argv('summary'), env: { [TOAST_FILE_ENV]: join(dir, 'no-such-folder', 'toast.jsonl') }, now: driftNow });
    assert.deepEqual([run.code, run.output.alert, run.output.toast], [0, 'new', 'failed']);
  }, { reports: driftReports() });
});

// ---- A toast that did not show (backlog-58, DW-571) ----------------------------------------------------------------------------------
// The second line of last-alert.txt while the toast of the alert did not show.
const TOAST_PENDING = 'The toast was not shown yet.';
const NOT_SHOWN = [
  ['failed', () => 'failed'],
  ['no-desktop', () => 'no-desktop'],
  ['failed', () => { throw new Error('toast broke'); }],
];
const driftText = (probe) => alertText({ outcome: 'drift', runId: probe.runId, date: '2026-12-22' });

test('BUG-03, BUG-05: after failed, no-desktop or an exception last-alert.txt has the alert, and the next run of the night calls the sink again', () => {
  for (const [toast, broken] of NOT_SHOWN) {
    const reports = driftReports();
    const pending = `${driftText(reports[0])}\n${TOAST_PENDING}\n`;
    alertSandbox(reports, ({ argv, out, now }) => {
      let tries = 0;
      const sink = (alert) => { tries += 1; return broken(alert); };
      const first = main({ argv: argv('summary'), now, sink });
      assert.equal(first.code, 0);
      assert.deepEqual([first.output.alert, first.output.toast], ['new', toast]);
      assert.equal(readFileSync(join(out, 'last-alert.txt'), 'utf8'), pending);
      const again = main({ argv: argv('summary'), now: at(22, 6), sink });
      assert.equal(again.code, 0);
      assert.deepEqual([again.output.alert, again.output.toast, tries], ['new', toast, 2]);
      assert.equal(readFileSync(join(out, 'last-alert.txt'), 'utf8'), pending);
      assert.deepEqual(readdirSync(out).sort(), ['last-alert.txt', 'summary.json']);
    });
  }
});

test('BUG-03: when the next run shows the toast, last-alert.txt is the text alone and the third run does not call the sink', () => {
  for (const [, broken] of NOT_SHOWN) {
    const reports = driftReports();
    alertSandbox(reports, ({ argv, out, calls, sink, now }) => {
      main({ argv: argv('summary'), now, sink: broken });
      const second = main({ argv: argv('summary'), now: at(22, 6), sink });
      assert.deepEqual([second.output.alert, second.output.toast], ['new', 'shown']);
      assert.deepEqual(calls.map((call) => call.text), [driftText(reports[0])]);
      assert.equal(readFileSync(join(out, 'last-alert.txt'), 'utf8'), `${driftText(reports[0])}\n`);
      const third = main({ argv: argv('summary'), now: at(22, 7), sink });
      assert.deepEqual([third.output.alert, third.output.toast], ['same', 'none']);
      assert.equal(calls.length, 1);
    });
  }
});

test('BUG-03: a process that ends during the toast has already written the state line, and the next run calls the sink', () => {
  const reports = driftReports();
  alertSandbox(reports, ({ argv, out, calls, sink, now }) => {
    const script = `import { main } from ${JSON.stringify(pathToFileURL(TOOL).href)};
main({ argv: ${JSON.stringify(argv('summary'))}, env: {}, now: new Date(${now.getTime()}), sink: () => process.exit(7) });`;
    const dead = spawnSync(process.execPath, ['--input-type=module', '-e', script], { encoding: 'utf8', windowsHide: true });
    assert.equal(dead.status, 7, dead.stderr);
    assert.equal(readFileSync(join(out, 'last-alert.txt'), 'utf8'), `${driftText(reports[0])}\n${TOAST_PENDING}\n`);
    const next = main({ argv: argv('summary'), now: at(22, 6), sink });
    assert.deepEqual([next.output.alert, next.output.toast], ['new', 'shown']);
    assert.equal(calls.length, 1);
  });
});

test('BUG-04: after shown (also a sink that returns nothing) or file the next run does not call the sink and does not write last-alert.txt', () => {
  for (const [toast, shows] of [['shown', () => 'shown'], ['shown', () => undefined], ['file', () => 'file']]) {
    const reports = driftReports();
    alertSandbox(reports, ({ argv, out, calls, sink, now }) => {
      const first = main({ argv: argv('summary'), now, sink: shows });
      assert.deepEqual([first.output.alert, first.output.toast], ['new', toast]);
      const alertPath = join(out, 'last-alert.txt');
      assert.equal(readFileSync(alertPath, 'utf8'), `${driftText(reports[0])}\n`);
      utimesSync(alertPath, at(22, 5), at(22, 5));
      const before = [readFileSync(alertPath, 'utf8'), statSync(alertPath).mtimeMs];
      const second = main({ argv: argv('summary'), now: at(22, 6), sink });
      assert.deepEqual([second.output.alert, second.output.toast], ['same', 'none']);
      assert.deepEqual([readFileSync(alertPath, 'utf8'), statSync(alertPath).mtimeMs], before);
      assert.deepEqual(calls, []);
    });
  }
});

test('BUG-04: a last-alert.txt from before this change (the text alone) counts as shown', () => {
  const reports = driftReports();
  alertSandbox(reports, ({ argv, out, calls, sink, now }) => {
    mkdirSync(out);
    writeFileSync(join(out, 'last-alert.txt'), `${driftText(reports[0])}\n`);
    const run = main({ argv: argv('summary'), now, sink });
    assert.deepEqual([run.output.alert, run.output.toast], ['same', 'none']);
    assert.deepEqual(calls, []);
  });
});

// ---- The files -----------------------------------------------------------------------------------------------------------------------
/** The content and the `mtime` of every file under a folder. */
function snapshot(dir) {
  const files = {};
  const walk = (current) => {
    for (const entry of readdirSync(current, { withFileTypes: true })) {
      const path = join(current, entry.name);
      if (entry.isDirectory()) walk(path);
      else files[path] = [readFileSync(path, 'utf8'), statSync(path).mtimeMs];
    }
  };
  walk(dir);
  return files;
}

test('R4-F1: the runs folder is only read: a bad report is unreadable by folder name, the output is UTC, no file of the runs changes', () => {
  const good = report(at(21, 1, 5));
  const drift = report(at(22, 1, 5), { result: 'fail', reason: 'drift', verdict: 'red' });
  const epic = report(at(22, 1, 10), { trigger: 'epic' });
  sandbox(({ argv, runs, out }) => {
    mkdirSync(join(runs, 'tree'));
    writeFileSync(join(runs, 'tree', 'report.json'), '{ not json');
    mkdirSync(join(runs, 'not-a-run'));
    writeFileSync(join(runs, 'not-a-run', 'report.json'), '{ not json');
    mkdirSync(join(runs, '20261221T020000Z-bbbbbb'));
    mkdirSync(join(runs, '20261221T030000Z-cccccc'));
    writeFileSync(join(runs, '20261221T030000Z-cccccc', 'report.json'), '{ not json');
    mkdirSync(join(runs, '20261221T040000Z-dddddd'));
    writeFileSync(join(runs, '20261221T040000Z-dddddd', 'report.json'), '[1, 2]');
    writeFileSync(join(runs, 'stray-file.txt'), 'x');
    const old = new Date(2026, 10, 1);
    for (const file of Object.keys(snapshot(runs))) utimesSync(file, old, old);
    const before = snapshot(runs);
    const run = main({ argv: argv('summary'), now: at(22, 5), sink: () => {} });
    assert.equal(run.code, 0);
    assert.deepEqual(run.output.unreadable, ['20261221T030000Z-cccccc', '20261221T040000Z-dddddd', '20261221T020000Z-bbbbbb'].sort());
    assert.deepEqual(snapshot(runs), before);
    const summary = JSON.parse(readFileSync(join(out, 'summary.json'), 'utf8'));
    assert.equal(summary.generatedAt, at(22, 5).toISOString());
    assert.deepEqual(summary.window, { start: '01:00', end: '04:00' });
    assert.deepEqual(summary.unreadable, run.output.unreadable);
    for (const night of summary.nights) assert.match(`${night.start} ${night.end}`, /Z \S+Z$/);
    assert.deepEqual(summary.nights.slice(-2).map((n) => [n.date, n.outcome]), [['2026-12-21', 'pass'], ['2026-12-22', 'drift']]);
    assert.equal(summary.nights.length, 7);
    assert.deepEqual(readdirSync(out).sort(), ['last-alert.txt', 'summary.json']);
  }, { reports: [good, drift, epic] });
});

test('R4-F1: the runs folder is missing: every night is missed and the code is 0', () => {
  sandbox(({ config, out, dir }) => {
    const argv = ['summary', '--config', config, '--runs', join(dir, 'no-such-folder'), '--out', out];
    const run = main({ argv, now: at(22, 5), sink: () => assert.fail('no alert expected') });
    assert.equal(run.code, 0);
    const summary = JSON.parse(readFileSync(join(out, 'summary.json'), 'utf8'));
    assert.equal(summary.nights.length, 7);
    assert.ok(summary.nights.every((n) => n.outcome === 'missed' && n.runId === null));
    assert.equal(existsSync(join(out, 'last-alert.txt')), false);
    assert.deepEqual(readProbeReports(join(dir, 'no-such-folder')), { reports: [], unreadable: [] });
  });
});

test('R4-F1: the output folder may not lie in the runs folder; a bad config and a missing LOCALAPPDATA are errors with code 1 (negative)', () => {
  sandbox(({ config, runs, dir }) => {
    const inside = main({ argv: ['summary', '--config', config, '--runs', runs, '--out', join(runs, 'out')], now: at(22, 5) });
    assert.equal(inside.code, 1);
    assert.equal(existsSync(join(runs, 'out')), false);
    const same = main({ argv: ['summary', '--config', config, '--runs', runs, '--out', runs], now: at(22, 5) });
    assert.equal(same.code, 1);
    const missing = main({ argv: ['summary', '--config', join(dir, 'nope.json'), '--runs', runs, '--out', join(dir, 'o')], now: at(22, 5) });
    assert.deepEqual([missing.code, missing.output.reason], [1, 'bad-config']);
    const noEnv = main({ argv: ['tonight', '--config', config], env: {}, now: at(22, 5) });
    assert.deepEqual([noEnv.code, noEnv.output.reason], [1, 'no-localappdata']);
    for (const argv of [[], ['other'], ['tonight', '--out', 'x'], ['summary', '--runs'], ['summary', '--runs', runs, '--runs', runs]]) {
      assert.deepEqual([argv.join(' '), main({ argv, now: at(22, 5) }).code], [argv.join(' '), 1]);
    }
  });
  for (const nights of [0, 91, 'seven']) {
    sandbox(({ argv }) => assert.equal(main({ argv: argv('summary'), now: at(22, 5) }).output.reason, 'bad-config'), { config: { ...WINDOW, nights } });
  }
  // The default nights: the config key may be empty, and a key this tool does not know (`allowLocked`, 7.7) is ignored.
  sandbox(({ argv, out }) => {
    assert.equal(main({ argv: argv('summary'), now: at(22, 5) }).code, 0);
    assert.equal(JSON.parse(readFileSync(join(out, 'summary.json'), 'utf8')).nights.length, 7);
  }, { config: { ...WINDOW, nights: null, allowLocked: true } });
});

test('R4-T1: the tonight command prints ranTonight true with the runId of the first probe report of the night (and false with none)', () => {
  const first = report(at(22, 1, 5));
  sandbox(({ argv, out }) => {
    assert.deepEqual(main({ argv: argv('tonight'), now: at(22, 2) }), { code: 0, output: { result: 'done', ranTonight: true, runId: first.runId } });
    assert.equal(main({ argv: argv('tonight'), now: at(22, 12) }).output.ranTonight, false);
    assert.deepEqual(main({ argv: argv('tonight'), now: at(23, 2) }).output, { result: 'done', ranTonight: false, runId: null });
    assert.equal(existsSync(out), false);
  }, { reports: [first, report(at(22, 2), { result: 'could-not-run', reason: 'busy', verdict: 'could-not-run' })] });
});

test('R4-T1: the tonight command does not read nights; a report with no runId gives null, not the text null; the CLI runs as a process', () => {
  const bare = report(at(22, 1, 5));
  delete bare.runId;
  assert.equal(summarize([bare], at(22, 5), WINDOW, 1)[0].runId, null);
  assert.equal(summarize([bare], at(22, 5), WINDOW, 1)[0].outcome, 'pass');
  const first = report(at(22, 1, 5));
  sandbox(({ argv }) => {
    const run = main({ argv: argv('tonight'), now: at(22, 2) });
    assert.deepEqual([run.code, run.output.ranTonight, run.output.runId], [0, true, first.runId]);
  }, { config: { ...WINDOW, nights: 0 }, reports: [first] });
  // As a process (the entry of the script): the output is one line of JSON and the code is 0.
  sandbox(({ argv }) => {
    const run = spawnSync(process.execPath, [TOOL, ...argv('tonight')], { encoding: 'utf8' });
    const lines = run.stdout.trim().split('\n');
    assert.equal(lines.length, 1);
    assert.equal(run.status, 0, run.stderr);
    const output = JSON.parse(lines[0]);
    assert.equal(output.result, 'done');
    assert.equal(typeof output.ranTonight, 'boolean');
  });
});

test('R4-F1: a folder whose name starts with two dots is not inside the runs folder', () => {
  sandbox(({ config, runs, dir }) => {
    const run = main({ argv: ['summary', '--config', config, '--runs', runs, '--out', join(dir, '..out')], now: at(22, 5) });
    assert.equal(run.code, 0);
    rmSync(join(dir, '..out'), { recursive: true, force: true });
  });
});

// ---- No network ----------------------------------------------------------------------------------------------------------------------
test('C1-N1: the text of the tool has no network call, and the same check finds one in a sample (negative)', () => {
  const source = readFileSync(TOOL, 'utf8');
  assert.deepEqual(findNetworkCalls(source), []);
  const samples = {
    fetch: "const r = await fetch('x');",
    'node-module': "import h from 'node:http';",
    'module-name': "import net from 'net';",
    'web-socket': 'new WebSocket(u);',
    address: 'const u = "https://example.test/x";',
    'ps-web-request': 'Invoke-WebRequest -Uri $u',
    'ps-rest-method': 'Invoke-RestMethod $u',
    'ps-web-client': 'New-Object Net.WebClient',
  };
  assert.deepEqual(Object.keys(samples).sort(), NETWORK_PATTERNS.map((p) => p.name).sort());
  for (const [name, sample] of Object.entries(samples)) assert.deepEqual(findNetworkCalls(sample), [name], name);
  assert.deepEqual(findNetworkCalls(`${TOAST_SCRIPT}\n${readFileSync(CONFIG_PATH, 'utf8')}`), []);
});
