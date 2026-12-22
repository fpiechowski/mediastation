// Tests of `netflix-probe-common.mjs` without a browser or an account. The rule for the position to come back to (DW-180) and the id of
// the video (DW-364) and the lock rule (DW-213): `resumeRule`, `resumeFromModel` on a stub of the page model, `readResumeBefore` and `seekBackAndVerify` on a stub of the CDP client.
//   node --test tools/netflix-probe-common.test.mjs
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { spawnSync } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync, utimesSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { GATE_CLICKS, NotApplicable, ON_WATCH_WITH_VIDEO, RESUME_END_TOLERANCE_S, RESUME_SNAP_S, RESUME_TOLERANCE_S, dispatch, lockHeld, lockHolder, lockOwnerEnv, openBrowse, playingVideoId, readResumeBefore, redactVideoId, resumeFromModel, resumeRule, runnerRefusal, seekBackAndVerify, pageTargetReason, waitForPageTarget, waitForSessionTarget } from './netflix-probe-common.mjs';
import { selectPageTarget } from './cdp.mjs';

const MODEL = {
  'Movie:{"videoId":1001}': { runtimeSec: 5000, bookmark: { position: 300 } },
  'Movie:{"videoId":10010}': { runtimeSec: 1000, bookmark: { position: 5 } },
  'Movie:{"videoId":7007}': { runtimeSec: 5000, bookmark: { position: 0 } },
  'Movie:{"videoId":8008}': { runtimeSec: 5000, bookmark: { position: 4900 } },
  'Movie:{"videoId":9009}': { bookmark: { position: 4900 } },
  'Episode:{"videoId":2002}': { runtimeSec: 2500, bookmark: null },
  'Episode:{"videoId":3003}': { runtimeSec: 3000, bookmark: { position: 120 } },
  'Show:{"videoId":4004}': { currentEpisode: { __ref: 'Episode:{"videoId":3003}' } },
  'Show:{"videoId":5005}': { currentEpisode: { __ref: 'Episode:{"videoId":2002}' } },
  'Movie:{"videoId":6006}': { runtimeSec: 100, bookmark: { position: 'x' } },
};

// `resumeFromModel` is a page function: it reads `window`, so the test gives it one.
function withModel(model, run) {
  const before = globalThis.window;
  globalThis.window = { netflix: { appContext: { state: { model: { models: { graphql: { data: model } } } } } } };
  try {
    return run();
  } finally {
    globalThis.window = before;
  }
}

test('resumeFromModel: a movie and an episode give their bookmark, a show goes through its current episode', () => {
  withModel(MODEL, () => {
    assert.deepEqual(resumeFromModel('1001'), { source: 'model', beforeNavS: 300, durationS: 5000, viaShow: false, videoId: '1001' });
    assert.equal(resumeFromModel('3003').beforeNavS, 120);
    assert.deepEqual(resumeFromModel('4004'), { source: 'model', beforeNavS: 120, durationS: 3000, viaShow: true, videoId: '3003' });
  });
});

test('resumeFromModel: no bookmark, a bookmark that is not a number, no entry and no model give null', () => {
  withModel(MODEL, () => {
    for (const jbv of ['2002', '5005', '6006', '9999']) assert.equal(resumeFromModel(jbv), null, jbv);
  });
  const before = globalThis.window;
  globalThis.window = {};
  try {
    assert.equal(resumeFromModel('1001'), null);
  } finally {
    globalThis.window = before;
  }
});

test('resumeFromModel: an id that is the start of a longer id does not match it', () => {
  withModel(MODEL, () => {
    assert.equal(resumeFromModel('100'), null);
    assert.equal(resumeFromModel('1001').beforeNavS, 300);
    assert.equal(resumeFromModel('10010').beforeNavS, 5);
  });
});

test('resumeRule: the start up to the tolerance from the bookmark is not a mismatch, more is, and no position is', () => {
  const before = { source: 'model', beforeNavS: 294 };
  assert.equal(resumeRule(before, 288.29).mismatch, false);
  assert.equal(resumeRule(before, 288.29).offsetS, -5.71);
  assert.equal(resumeRule(before, 294 + RESUME_TOLERANCE_S).mismatch, false);
  assert.equal(resumeRule(before, 294 + RESUME_TOLERANCE_S + 0.5).mismatch, true);
  assert.equal(resumeRule(before, 0).mismatch, true);
  assert.equal(resumeRule(before, null).mismatch, true);
  assert.equal(resumeRule(before, 288.29).targetS, 294);
});

test('readResumeBefore: takes the first title with a bookmark and refuses when none has one', async () => {
  const cdp = (model) => ({ evaluate: async (expression) => withModel(model, () => eval(expression)) });
  const found = await readResumeBefore(cdp(MODEL), ['2002', '5005', '3003', '1001']);
  assert.equal(found.jbv, '3003');
  assert.equal(found.beforeNavS, 120);
  await assert.rejects(readResumeBefore(cdp(MODEL), ['2002', '5005']), NotApplicable);
});

// A CDP stub: the page reports `watch` or not, and the position it ends at after the seek.
function pageStub({ onWatch = true, endS, seekResult = true }) {
  const calls = [];
  return {
    calls,
    evaluate: async (expression) => {
      calls.push(expression);
      if (expression.includes('location.pathname')) return onWatch;
      if (expression.includes('currentTime')) return endS;
      if (expression.includes('.seek(')) return seekResult;
      return true;
    },
  };
}

test('seekBackAndVerify: ends ok within the tolerance of the start of the player', async () => {
  const resume = { targetS: 294, atLoadS: 288.29, mismatch: false };
  assert.equal(await seekBackAndVerify(pageStub({ endS: 288.29 + RESUME_END_TOLERANCE_S }), resume, 0), true);
  assert.equal(resume.endOk, true);
  const far = { targetS: 294, atLoadS: 288.29, mismatch: false };
  await seekBackAndVerify(pageStub({ endS: 291 }), far, 0);
  assert.equal(far.endOk, false);
});

test('seekBackAndVerify: after a mismatch the check is against the target, and without a target or off `watch` it does nothing', async () => {
  const mismatch = { targetS: 294, atLoadS: 40, mismatch: true };
  await seekBackAndVerify(pageStub({ endS: 293 }), mismatch, 0);
  assert.equal(mismatch.endOk, true);
  assert.equal(await seekBackAndVerify(pageStub({ endS: 1 }), {}, 0), false);
  const stub = pageStub({ onWatch: false, endS: 1 });
  assert.equal(await seekBackAndVerify(stub, { targetS: 294, atLoadS: 288 }, 0), false);
  assert.equal(stub.calls.length, 1);
});

test('resumeFromModel: a bookmark below 1 s or within 120 s of the end is no bookmark; without a length only the start counts', () => {
  withModel(MODEL, () => {
    assert.equal(resumeFromModel('7007'), null);
    assert.equal(resumeFromModel('8008'), null);
    assert.equal(resumeFromModel('9009').beforeNavS, 4900);
  });
});

test('seekBackAndVerify: the seek goes to the target in milliseconds', async () => {
  for (const [targetS, ms] of [[294, 294000], [294.4, 294400]]) {
    const stub = pageStub({ endS: 288.29 });
    await seekBackAndVerify(stub, { targetS, atLoadS: 288.29, mismatch: false }, 0);
    const seek = stub.calls.find((expression) => expression.includes('.seek('));
    assert.match(seek, new RegExp(`\\)\\(${ms}\\)$`));
  }
});

test('seekBackAndVerify: the guard of `watch` is true only on /watch/ with a video', () => {
  const evaluate = (pathname, video) => {
    const saved = [globalThis.location, globalThis.document];
    globalThis.location = { pathname };
    globalThis.document = { querySelector: () => (video ? {} : null) };
    try {
      return eval(ON_WATCH_WITH_VIDEO);
    } finally {
      [globalThis.location, globalThis.document] = saved;
    }
  };
  assert.equal(evaluate('/watch/81234567', true), true);
  assert.equal(evaluate('/watch/81234567', false), false);
  assert.equal(evaluate('/browse', true), false);
  assert.equal(evaluate('/title/81234567', true), false);
});

test('seekBackAndVerify: a title that never played is only paused, and a seek that was not sent is never ok', async () => {
  const never = pageStub({ endS: 294 });
  const resume = { targetS: 294, atLoadS: null };
  assert.equal(await seekBackAndVerify(never, resume, 0), false);
  assert.equal(never.calls.some((expression) => expression.includes('.seek(')), false);
  assert.ok(resume.seekSkipped);
  const failed = pageStub({ endS: 288.29, seekResult: false });
  const notSent = { targetS: 294, atLoadS: 288.29, mismatch: false };
  await seekBackAndVerify(failed, notSent, 0);
  assert.equal(notSent.seekSent, false);
  assert.equal(notSent.endOk, false);
});

test('seekBackAndVerify: after a mismatch or a start after the target, the end must be in the snap window of the target', async () => {
  for (const [atLoadS, mismatch, endS, ok] of [
    [40, true, 294 - RESUME_SNAP_S, true],
    [40, true, 294 - RESUME_SNAP_S - 0.5, false],
    [40, true, 294 + RESUME_END_TOLERANCE_S + 0.5, false],
    [300, false, 290, true],
    [300, false, 300, false],
  ]) {
    const resume = { targetS: 294, atLoadS, mismatch };
    await seekBackAndVerify(pageStub({ endS }), resume, 0);
    assert.equal(resume.endOk, ok, `${atLoadS} ${mismatch} ${endS}`);
  }
});

// `dispatch` is a page function: the test gives it a document, an element and event classes that keep their init.
test('dispatch: the moves have the button down only when held, the press always, the release never', () => {
  const seen = [];
  const element = { getBoundingClientRect: () => ({ x: 10, y: 20, width: 100, height: 10 }), dispatchEvent: (event) => seen.push(event), click() {}, focus() {} };
  const Event = class {
    constructor(type, init) {
      Object.assign(this, init, { type });
    }
  };
  const saved = [globalThis.document, globalThis.window, globalThis.PointerEvent, globalThis.MouseEvent];
  Object.assign(globalThis, { document: { querySelector: () => element }, window: {}, PointerEvent: Event, MouseEvent: Event });
  try {
    const run = (options) => {
      seen.length = 0;
      dispatch({ selector: 'x', ...options });
      return seen.map((event) => [event.type, event.buttons]);
    };
    assert.deepEqual(run({ kinds: ['pointermove', 'mousemove'], held: true }), [['pointermove', 1], ['mousemove', 1]]);
    assert.deepEqual(run({ kinds: ['pointermove', 'mousemove'] }), [['pointermove', 0], ['mousemove', 0]]);
    assert.deepEqual(run({ kinds: ['pointerdown', 'mousedown', 'pointerup', 'mouseup'], held: true }), [['pointerdown', 1], ['mousedown', 1], ['pointerup', 0], ['mouseup', 0]]);
    run({ kinds: ['pointermove'], at: { x: 33.4, y: 44.6 } });
    assert.deepEqual([seen[0].clientX, seen[0].clientY], [33, 45]);
    run({ kinds: ['pointermove'] });
    assert.deepEqual([seen[0].clientX, seen[0].clientY], [60, 25]);
  } finally {
    [globalThis.document, globalThis.window, globalThis.PointerEvent, globalThis.MouseEvent] = saved;
  }
});

// A CDP client on a fake /browse page: the expressions of `openBrowse` run against a document whose gate, tiles and cards follow a script.
function browseStub({ gate = false, tilesAfterReads = 0, tiles = 2, clearsAfterClicks = 1, cards = ['/watch/1?jbv=81234567'], text = '' } = {}) {
  const state = { gate, tileReads: 0, clicks: 0 };
  const shownTiles = () => (state.tileReads >= tilesAfterReads ? tiles : 0);
  const document = {
    body: { innerText: text },
    querySelector: (selector) => {
      if (selector.includes('profile-gate-screen')) return state.gate ? {} : null;
      if (selector.includes('nav-home')) return !state.gate && cards.length > 0 ? {} : null;
      if (selector.includes('progress-card')) return !state.gate && cards.length > 0 ? {} : null;
      return null;
    },
    querySelectorAll: (selector) => {
      if (selector.includes('profile-selector+tile-')) {
        state.tileReads++;
        if (!state.gate) return [];
        return Array.from({ length: shownTiles() }, () => ({
          click: () => {
            state.clicks++;
            if (state.clicks >= clearsAfterClicks) state.gate = false;
          },
        }));
      }
      if (selector.includes('progress-card')) return cards.map((href) => ({ href: `https://www.netflix.com${href}` }));
      return [];
    },
  };
  return {
    state,
    send: async () => ({}),
    evaluate: async (expression) => {
      const saved = globalThis.document;
      globalThis.document = document;
      try {
        return eval(expression);
      } finally {
        globalThis.document = saved;
      }
    },
  };
}

const fast = { waitMs: 300, clickMs: 1, stepMs: 1 };

test('openBrowse: waits for the tiles of the gate, clicks the second one and returns the card', async () => {
  const cdp = browseStub({ gate: true, tilesAfterReads: 3 });
  assert.deepEqual(await openBrowse(cdp, { passGate: true, ...fast }), { jbv: '81234567', jbvs: ['81234567'], gateClicks: 1 });
});

test('openBrowse: refuses the gate without passGate, with too few tiles, with no tiles and after the last click', async () => {
  await assert.rejects(openBrowse(browseStub({ gate: true }), fast), (error) => error instanceof NotApplicable && error.message === 'profile gate');
  await assert.rejects(openBrowse(browseStub({ gate: true, tiles: 1 }), { passGate: true, ...fast }), (error) => error instanceof NotApplicable && /1 tiles/.test(error.message));
  await assert.rejects(openBrowse(browseStub({ gate: true, tilesAfterReads: Infinity }), { passGate: true, ...fast }), (error) => error instanceof NotApplicable && /0 tiles/.test(error.message));
  const stuck = browseStub({ gate: true, clearsAfterClicks: Infinity });
  await assert.rejects(openBrowse(stuck, { passGate: true, ...fast }), (error) => error instanceof NotApplicable && /still showing/.test(error.message));
  assert.equal(stuck.state.clicks, GATE_CLICKS);
});

test('openBrowse: a limit screen without the page markers is `limit`, other text is `page-unreadable`', async () => {
  await assert.rejects(openBrowse(browseStub({ cards: [], text: 'Too many people are using your account right now.' }), fast), (error) => error instanceof NotApplicable && error.message === 'limit');
  await assert.rejects(openBrowse(browseStub({ cards: [] }), fast), (error) => error instanceof NotApplicable && error.message === 'page-unreadable');
});

// ── DW-364: the id of the video that plays ─────────────────────────────────

test('resumeRule: the id of the player against the id of the bookmark entry gives same, other or unknown', () => {
  const before = { source: 'model', beforeNavS: 294, videoId: '3003' };
  const same = resumeRule(before, 288.29, '3003');
  assert.deepEqual(same.videoId, { expected: '3003', playing: '3003', check: 'same' });
  assert.equal(same.mismatch, false);
  assert.equal(same.otherVideo, false);
  const other = resumeRule(before, 288.29, '9999');
  assert.equal(other.videoId.check, 'other');
  assert.equal(other.otherVideo, true);
  assert.equal(other.mismatch, true, 'a start inside the tolerance is still a mismatch when it is another video');
  for (const playing of [null, undefined, '']) {
    const unknown = resumeRule(before, 288.29, playing);
    assert.equal(unknown.videoId.check, 'unknown', String(playing));
    assert.equal(unknown.mismatch, false);
  }
  const noExpected = resumeRule({ source: 'model', beforeNavS: 294, videoId: null }, 288.29, '3003');
  assert.equal(noExpected.videoId.check, 'unknown');
  assert.equal(resumeRule(before, 40, null).mismatch, true, 'unknown ids leave the ±tolerance rule as it was');
});

test('redactVideoId: only the check stays, the ids never reach a result file', () => {
  const rule = redactVideoId(resumeRule({ source: 'model', beforeNavS: 294, videoId: '3003' }, 288.29, '9999'));
  assert.deepEqual(rule.videoId, { check: 'other' });
  assert.equal(JSON.stringify(rule).includes('3003'), false);
  assert.equal(JSON.stringify(rule).includes('9999'), false);
});

// `playingVideoId` is a page function: it reads `window`.
function withPlayer(sessions, run) {
  const before = globalThis.window;
  globalThis.window = { netflix: { appContext: { state: { playerApp: { getAPI: () => ({ videoPlayer: { getAllPlayerSessionIds: () => Object.keys(sessions), getVideoPlayerBySessionId: (id) => sessions[id] } }) } } } } };
  try {
    return run();
  } finally {
    globalThis.window = before;
  }
}

test('playingVideoId: the id of the watch session as a string; two different ids, an empty id and no API are null', () => {
  assert.equal(withPlayer({ 'watch-1': { getMovieId: () => 81234567 } }, playingVideoId), '81234567');
  assert.equal(withPlayer({ 'watch-1': { getMovieId: () => '70012345' }, 'watch-2': { getMovieId: () => '70012345' } }, playingVideoId), '70012345');
  assert.equal(withPlayer({ 'watch-1': { getMovieId: () => 1 }, 'watch-2': { getMovieId: () => 2 } }, playingVideoId), null);
  assert.equal(withPlayer({ 'watch-1': { getMovieId: () => '  ' } }, playingVideoId), null);
  assert.equal(withPlayer({ 'preview-1': { getMovieId: () => 5 } }, playingVideoId), null);
  assert.equal(withPlayer({ 'watch-1': {} }, playingVideoId), null);
  const before = globalThis.window;
  globalThis.window = {};
  try {
    assert.equal(playingVideoId(), null);
  } finally {
    globalThis.window = before;
  }
});

test('resumeFromModel: the id is the one of the entry with the bookmark, for a show the episode', () => {
  withModel(MODEL, () => {
    assert.equal(resumeFromModel('1001').videoId, '1001');
    assert.equal(resumeFromModel('4004').videoId, '3003');
  });
});

test('seekBackAndVerify: another video is only paused, with no seek and no end check', async () => {
  const stub = pageStub({ endS: 1 });
  const resume = { targetS: 294, atLoadS: 288.29, mismatch: true, otherVideo: true };
  assert.equal(await seekBackAndVerify(stub, resume, 0), false);
  assert.equal(stub.calls.some((expression) => expression.includes('.seek(')), false);
  assert.equal(stub.calls.some((expression) => expression.includes('.pause()')), true);
  assert.match(resume.seekSkipped, /only paused/);
  assert.equal(resume.endOk, undefined);
});

// ── DW-213: the lock rule ──────────────────────────────────────────────────

test('lockHolder: no file and a dead pid are free; a live pid, an unreadable file and a file without a pid are held', () => {
  const dir = mkdtempSync(join(tmpdir(), 'probe-lock-test-'));
  try {
    const path = join(dir, 'foreground.lock');
    assert.equal(lockHolder(path), null);
    assert.equal(lockHeld(path), false);
    writeFileSync(path, JSON.stringify({ pid: process.pid }));
    assert.equal(lockHolder(path), String(process.pid));
    assert.equal(lockHeld(path), true);
    writeFileSync(path, '\uFEFF' + JSON.stringify({ pid: process.pid }));
    assert.equal(lockHolder(path), String(process.pid), 'a BOM is skipped');
    writeFileSync(path, JSON.stringify({ pid: 2_000_000_000 }));
    assert.equal(lockHolder(path), null);
    assert.equal(lockHeld(path), false);
    writeFileSync(path, '{"pid":');
    assert.equal(lockHolder(path), 'unreadable');
    assert.equal(lockHeld(path), true);
    writeFileSync(path, JSON.stringify({ startedAt: 'x' }));
    assert.equal(lockHolder(path), 'unreadable');
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

// ── 6.12 (AD-21): the foreground.lock reader on the table `fixtures/foreground-lock-cases.json` ──────────────────
// The same table runs on `Get-ForegroundLockState` in `check-checks-module.ps1`. Each row writes its lock file into a temporary folder and sets
// MS_FOREGROUND_LOCK_OWNER for the row only (restored in `finally`); no row touches the real foreground.lock (guard 5.10). Node answers
// `free` (null), `unreadable` or `held` (a pid); a row goes on only when this is `free`.
const LOCK_TABLE = new URL('./fixtures/foreground-lock-cases.json', import.meta.url);
const LOCK_KINDS = ['no-file', 'unreadable-young', 'unreadable-old', 'live', 'dead', 'reused', 'env'];
const readLockCases = () => JSON.parse(readFileSync(LOCK_TABLE, 'utf8')).cases;
const lockCases = (() => {
  try {
    return readLockCases();
  } catch {
    return [];
  }
})();

function setLockOwnerEnv(value) {
  if (value === undefined || value === null) delete process.env.MS_FOREGROUND_LOCK_OWNER;
  else process.env.MS_FOREGROUND_LOCK_OWNER = value;
}

function lockRowResult(row) {
  const before = process.env.MS_FOREGROUND_LOCK_OWNER;
  const dir = mkdtempSync(join(tmpdir(), 'probe-lock-table-'));
  try {
    const path = join(dir, 'foreground.lock');
    if (row.file !== null) {
      writeFileSync(path, (row.file.bom ? '\uFEFF' : '') + row.file.text.replaceAll('{live}', String(process.pid)), 'utf8');
      const at = new Date(Date.now() - row.file.ageS * 1000);
      utimesSync(path, at, at);
    }
    setLockOwnerEnv(row.env === null ? null : row.env.replaceAll('{live}', String(process.pid)));
    const holder = lockHolder(path);
    return holder === null ? 'free' : holder === 'unreadable' ? 'unreadable' : 'held';
  } finally {
    setLockOwnerEnv(before);
    rmSync(dir, { recursive: true, force: true });
  }
}

test('lockHolder table: the shape', () => {
  const cases = readLockCases();
  assert.ok(Array.isArray(cases) && cases.length >= 1, 'the table has no case');
  assert.equal(JSON.parse(readFileSync(LOCK_TABLE, 'utf8')).schemaVersion, 1);
  const names = cases.map((row) => row.name);
  assert.equal(new Set(names).size, names.length, 'a name is twice in the table');
  for (const row of cases) {
    assert.match(row.name, /^[a-z0-9-]+$/);
    assert.ok(LOCK_KINDS.includes(row.kind), `${row.name}: unknown kind '${row.kind}'`);
    assert.ok(['free', 'own', 'dead', 'held'].includes(row.expect?.ps), `${row.name}: expect.ps is not free|own|dead|held`);
    assert.ok(['free', 'held', 'unreadable'].includes(row.expect?.node), `${row.name}: expect.node is not free|held|unreadable`);
    const differ = ['free', 'own', 'dead'].includes(row.expect.ps) !== (row.expect.node === 'free');
    if (differ) assert.ok(typeof row.differs === 'string' && row.differs !== '', `${row.name}: the sides do not go on alike and 'differs' is not text`);
    else assert.ok(!('differs' in row), `${row.name}: the sides go on alike and 'differs' is set`);
  }
  for (const kind of LOCK_KINDS) assert.ok(cases.some((row) => row.kind === kind), `no row of the kind '${kind}'`);
});

for (const row of lockCases) {
  test(`lockHolder table: ${row.name}`, () => {
    assert.equal(lockRowResult(row), row.expect.node);
  });
}

test('lockHolder table: a changed expectation of this side is red for that row and for no other', () => {
  const rows = readLockCases().map((row) => (row.name === 'live' ? { ...row, expect: { ...row.expect, node: 'unreadable' } } : row));
  const red = rows.filter((row) => lockRowResult(row) !== row.expect.node).map((row) => row.name);
  assert.deepEqual(red, ['live']);
});

test('lockHolder table: the variable is put back after a row, set or not', () => {
  const before = process.env.MS_FOREGROUND_LOCK_OWNER;
  try {
    setLockOwnerEnv('12345');
    lockRowResult(readLockCases().find((row) => row.env !== null));
    assert.equal(process.env.MS_FOREGROUND_LOCK_OWNER, '12345');
    setLockOwnerEnv(null);
    lockRowResult(readLockCases().find((row) => row.env !== null));
    assert.equal('MS_FOREGROUND_LOCK_OWNER' in process.env, false);
  } finally {
    setLockOwnerEnv(before);
  }
});

// ── 6.13 (AD-21): the refusal outside tools/live-run.ps1 on the table `fixtures/runner-refusal-cases.json` ─────────
// The same table runs on `Get-RunnerRefusal` in `check-checks-module.ps1`. A row gives `runnerRefusal` its own `env` and `argv`, so no row
// touches the real environment. A probe has no self-test mode, so the rows with `selfTest: true` do not run here. `expect` is `go` (null) or
// `not-under-runner`.
const REFUSAL_TABLE = new URL('./fixtures/runner-refusal-cases.json', import.meta.url);
const REFUSAL_KINDS = ['no-variable', 'variable', 'manual', 'self-test', 'bad-variable', 'bad-variable-and-exception'];
const readRefusalCases = () => JSON.parse(readFileSync(REFUSAL_TABLE, 'utf8')).cases;
const refusalCases = (() => {
  try {
    return readRefusalCases();
  } catch {
    return [];
  }
})();

function refusalRowResult(row) {
  const env = row.env === null ? {} : { MS_FOREGROUND_LOCK_OWNER: row.env };
  const argv = ['node', 'probe.mjs', ...(row.manual ? ['--manual'] : [])];
  return runnerRefusal({ env, argv }) ?? 'go';
}

test('runnerRefusal table: the shape', () => {
  const table = JSON.parse(readFileSync(REFUSAL_TABLE, 'utf8'));
  assert.equal(table.schemaVersion, 1);
  const cases = table.cases;
  assert.ok(Array.isArray(cases) && cases.length >= 1, 'the table has no case');
  const names = cases.map((row) => row.name);
  assert.equal(new Set(names).size, names.length, 'a name is twice in the table');
  for (const row of cases) {
    assert.match(row.name, /^[a-z0-9-]+$/);
    assert.ok(REFUSAL_KINDS.includes(row.kind), `${row.name}: unknown kind '${row.kind}'`);
    assert.ok(['go', 'not-under-runner'].includes(row.expect), `${row.name}: expect is not go|not-under-runner`);
    assert.equal(typeof row.manual, 'boolean', `${row.name}: manual is not a boolean`);
    assert.equal(typeof row.selfTest, 'boolean', `${row.name}: selfTest is not a boolean`);
    assert.ok(row.env === null || typeof row.env === 'string', `${row.name}: env is not null or text`);
  }
  for (const kind of REFUSAL_KINDS) assert.ok(cases.some((row) => row.kind === kind), `no row of the kind '${kind}'`);
});

for (const row of refusalCases.filter((entry) => !entry.selfTest)) {
  test(`runnerRefusal table: ${row.name}`, () => {
    assert.equal(refusalRowResult(row), row.expect);
  });
}

test('runnerRefusal table: a changed expectation is red for that row and for no other', () => {
  const rows = readRefusalCases().map((row) => (row.name === 'no-variable' ? { ...row, expect: 'go' } : row));
  const red = rows.filter((row) => !row.selfTest && refusalRowResult(row) !== row.expect).map((row) => row.name);
  assert.deepEqual(red, ['no-variable']);
});

test('runnerRefusal: the defaults are process.env and process.argv, put back after the test', () => {
  const before = process.env.MS_FOREGROUND_LOCK_OWNER;
  const argvBefore = process.argv;
  try {
    setLockOwnerEnv(null);
    assert.equal(runnerRefusal(), 'not-under-runner');
    setLockOwnerEnv('4242');
    assert.equal(runnerRefusal(), null);
    setLockOwnerEnv('abc');
    assert.equal(runnerRefusal(), 'not-under-runner');
    process.argv = [...argvBefore, '--manual'];
    assert.equal(runnerRefusal(), null);
  } finally {
    process.argv = argvBefore;
    setLockOwnerEnv(before);
  }
  assert.equal(process.argv, argvBefore);
  assert.equal(process.env.MS_FOREGROUND_LOCK_OWNER, before);
});

test('lockOwnerEnv: reads the env it is given, and process.env without one', () => {
  assert.equal(lockOwnerEnv({ MS_FOREGROUND_LOCK_OWNER: '4242' }), 4242);
  assert.equal(lockOwnerEnv({ MS_FOREGROUND_LOCK_OWNER: '2147483648' }), 0);
  assert.equal(lockOwnerEnv({}), 0);
  const before = process.env.MS_FOREGROUND_LOCK_OWNER;
  try {
    setLockOwnerEnv('77');
    assert.equal(lockOwnerEnv(), 77);
  } finally {
    setLockOwnerEnv(before);
  }
});

test('refuseOnBlocks: a probe with no variable and no --manual refuses first, with code 2 and the reason', () => {
  const dir = mkdtempSync(join(tmpdir(), 'probe-refusal-'));
  try {
    const env = { ...process.env, LOCALAPPDATA: dir };
    delete env.MS_FOREGROUND_LOCK_OWNER;
    const code = `import { refuseOnBlocks } from ${JSON.stringify(new URL('./netflix-probe-common.mjs', import.meta.url).href)}; await refuseOnBlocks(9);`;
    const child = spawnSync(process.execPath, ['--input-type=module', '-e', code], { env, encoding: 'utf8', timeout: 60_000 });
    assert.equal(child.status, 2, child.stderr);
    assert.deepEqual(JSON.parse(child.stdout), { refused: true, reason: 'not-under-runner' });
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('netflix-dump-screens.mjs: a run with no variable and no --manual refuses first, with code 2 and the reason', () => {
  // LOCALAPPDATA is a temp folder, so a refusal that is missing stops on the next block (no profile to copy) and never reaches the account.
  const dir = mkdtempSync(join(tmpdir(), 'probe-refusal-dump-'));
  try {
    const env = { ...process.env, LOCALAPPDATA: dir };
    delete env.MS_FOREGROUND_LOCK_OWNER;
    const script = fileURLToPath(new URL('./netflix-dump-screens.mjs', import.meta.url));
    const child = spawnSync(process.execPath, [script], { env, encoding: 'utf8', timeout: 60_000 });
    assert.equal(child.status, 2, child.stderr);
    assert.deepEqual(JSON.parse(child.stdout), { refused: true, reason: 'not-under-runner' });
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

// ── 7.3 (DW-468): the page target of the probes on the table `fixtures/cdp-targets.json` ─────────────────────────
// The wait of both probe places (`startSession` and `netflix-dump-screens.mjs`) is `waitForPageTarget`, and its choice is `selectPageTarget` of
// `cdp.mjs`: the third reader of the table that `cdp.test.mjs` and `check-checks-module.ps1` read (AD-19). The table is read inside the tests: a
// file that is absent or no JSON makes the first test red, not the whole file of tests. `stepMs: 0` and few tries keep the rows quick.
const PAGE_TARGET_TABLE = new URL('./fixtures/cdp-targets.json', import.meta.url);
const readPageTargetCases = () => JSON.parse(readFileSync(PAGE_TARGET_TABLE, 'utf8')).cases;
const pageTargetCases = (() => {
  try {
    const cases = readPageTargetCases();
    return Array.isArray(cases) ? cases : [];
  } catch {
    return [];
  }
})();

test('waitForPageTarget table: the table is readable and has rows with expect and with error', () => {
  const cases = readPageTargetCases();
  assert.ok(Array.isArray(cases) && cases.length >= 1, 'the table has no case');
  assert.ok(cases.some((row) => 'expect' in row), "no row with 'expect'");
  assert.ok(cases.some((row) => 'error' in row), "no row with 'error'");
});

for (const row of pageTargetCases) {
  test(`waitForPageTarget table: ${row.name}`, async () => {
    let asked = 0;
    const fetchList = async () => {
      asked++;
      return row.targets;
    };
    if ('expect' in row) {
      const found = await waitForPageTarget(9, { tries: 3, stepMs: 0, fetchList });
      assert.equal(found, selectPageTarget(row.targets));
      assert.equal(found, row.targets.find((target) => target?.id === row.expect));
      assert.equal(asked, 1);
    } else {
      await assert.rejects(waitForPageTarget(9, { tries: 2, stepMs: 0, fetchList }), (error) => error.message.startsWith('no page target') && error.message.includes(row.error));
      assert.equal(asked, 2);
    }
  });
}

test('waitForPageTarget: an Edge that does not answer yet is the next try, not an error (R6-c)', async () => {
  const answers = [() => Promise.reject(new Error('fetch failed')), () => [], () => [{ id: 'a', type: 'page', url: 'about:blank' }]];
  let asked = 0;
  const found = await waitForPageTarget(9, { tries: 5, stepMs: 0, fetchList: async () => answers[asked++]() });
  assert.equal(found.id, 'a');
  assert.equal(asked, 3);
});

test('waitForPageTarget: stopped() true before a try gives null with no further fetch (R6-d)', async () => {
  let asked = 0;
  const found = await waitForPageTarget(9, { tries: 5, stepMs: 0, fetchList: async () => { asked++; return []; }, stopped: () => true });
  assert.equal(found, null);
  assert.equal(asked, 0);
  let stoppedNow = false;
  const later = await waitForPageTarget(9, { tries: 5, stepMs: 0, fetchList: async () => { asked++; stoppedNow = true; return []; }, stopped: () => stoppedNow });
  assert.equal(later, null);
  assert.equal(asked, 1);
});

test('waitForPageTarget: the error holds no address of a page', async () => {
  const targets = [{ id: 'x', type: 'page', url: 'edge://sync-confirmation-dialog/' }, { id: 'y', type: 'page', url: 'https://www.netflix.com/browse' }];
  const found = await waitForPageTarget(9, { tries: 1, stepMs: 0, fetchList: async () => targets });
  assert.equal(found.id, 'y');
  await assert.rejects(waitForPageTarget(9, { tries: 1, stepMs: 0, fetchList: async () => [targets[0]] }), (error) => error.message.startsWith('no page target') && !/https?:|edge:\/\//.test(error.message));
});

// 7.3 review: the error of a failed fetch or of a reply that is no JSON holds no text of the reply and no address either.
test('waitForPageTarget: a reply that is no JSON and an address in a fetch error give no address in the error', async () => {
  let body = null;
  try {
    JSON.parse('<html><a href="https://www.netflix.com/watch/1001">x</a></html>');
  } catch (error) {
    body = error;
  }
  assert.ok(body instanceof SyntaxError);
  await assert.rejects(waitForPageTarget(9, { tries: 1, stepMs: 0, fetchList: async () => { throw body; } }), (error) => error.message === 'no page target after 1 tries: the reply of /json/list is no JSON');
  const refused = Object.assign(new TypeError('fetch failed'), { cause: { code: 'ECONNREFUSED' } });
  assert.equal(pageTargetReason(refused), 'fetch failed (ECONNREFUSED)');
  assert.equal(pageTargetReason(new Error('bad reply from https://www.netflix.com/browse and edge://sync-confirmation-dialog/')), 'bad reply from <address> and <address>');
  assert.equal(pageTargetReason('plain'), 'plain');
});

// 7.3 review: the wiring of `startSession` (the stop on a start error of Edge, the order of the two errors) runs in
// `waitForSessionTarget`, so it is tested on behaviour here, with a fake session and no Edge.
test('waitForSessionTarget: a start error before the first try ends the wait with the start error and no fetch', async () => {
  const session = { spawnError: Object.assign(new Error('spawn msedge.exe ENOENT'), { code: 'ENOENT' }) };
  let asked = 0;
  await assert.rejects(waitForSessionTarget(9, session, { tries: 5, stepMs: 0, fetchList: async () => { asked++; return []; } }), (error) => error.message === 'msedge.exe did not start: ENOENT');
  assert.equal(asked, 0);
});

test('waitForSessionTarget: a start error during a try stops the next try and comes before no page target', async () => {
  for (const tries of [1, 5]) {
    const session = {};
    let asked = 0;
    const fetchList = async () => {
      asked++;
      session.spawnError = new Error('spawn EACCES');
      throw new TypeError('fetch failed');
    };
    await assert.rejects(waitForSessionTarget(9, session, { tries, stepMs: 0, fetchList }), (error) => error.message === 'msedge.exe did not start: spawn EACCES' && !error.message.includes('no page target'));
    assert.equal(asked, 1, `tries ${tries}`);
  }
});

test('waitForSessionTarget: with no start error the target or the error of the wait comes out', async () => {
  const blank = { id: 'a', type: 'page', url: 'about:blank', webSocketDebuggerUrl: 'ws://127.0.0.1:9/devtools/page/a' };
  assert.equal(await waitForSessionTarget(9, {}, { tries: 2, stepMs: 0, fetchList: async () => [blank] }), blank);
  await assert.rejects(waitForSessionTarget(9, {}, { tries: 1, stepMs: 0, fetchList: async () => [] }), (error) => /^no page target after 1 tries: /.test(error.message));
});

// The two probe places have no filter of their own (R6-e). `netflix-dump-screens.mjs` has code at the top level (the refusal, the start of
// Edge), so it is not imported: its text is read. The old filter of DW-409 was `.type === 'page'`.
// The call is looked for in the place that needs the target (the body of `startSession`, the top level of the script), not in the file: the
// definition of `waitForPageTarget` would satisfy a search of the whole file. The filter is looked for in the whole file in its spellings
// (`.type === 'page'`, `!== 'page'`, `['type']`, `startsWith('devtools://')`); only the body of `selectPageTarget` in `cdp.mjs` has them.
// 7.3 review: `startSession` calls `waitForSessionTarget` (tested on behaviour above); lines that are only a comment do not count as a
// call, and the body of `startSession` must have both ends, or the test is red.
const OWN_PAGE_FILTER = /\btype\b['"\]]?\s*[!=]==?\s*['"]page['"]|\[\s*['"]type['"]\s*\]|startsWith\(\s*['"](devtools|edge):/;
const withoutCommentLines = (source) => source.replace(/\/\*[\s\S]*?\*\//g, '').replace(/^\s*\/\/.*$/gm, '');
const bodyOf = (source, start, end) => {
  const from = source.indexOf(start);
  const to = source.indexOf(end);
  return from >= 0 && to > from ? source.slice(from, to) : '';
};
const SOURCE_PLACES = [
  { name: 'netflix-probe-common.mjs', place: (source) => bodyOf(source, 'export async function startSession', 'export async function stopSession'), call: /const target = await waitForSessionTarget\(port, session\);/ },
  { name: 'netflix-dump-screens.mjs', place: (source) => source, call: /const target = await waitForPageTarget\(CDP_PORT\);/ },
];
for (const { name, place, call } of SOURCE_PLACES) {
  test(`${name}: the page target comes from the shared wait and the file has no filter of its own`, () => {
    const source = readFileSync(new URL(`./${name}`, import.meta.url), 'utf8');
    const where = withoutCommentLines(place(source));
    assert.ok(where.length > 0, 'the place of the call was not found in the file');
    assert.match(where, call);
    assert.match(where, /Cdp\.open\(target\.webSocketDebuggerUrl, 'account-manual'\)/);
    assert.doesNotMatch(source, OWN_PAGE_FILTER);
  });
}
