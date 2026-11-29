// Tests of `netflix-probe-common.mjs` without a browser or an account. The rule for the position to come back to (DW-180) and the id of
// the video (DW-364), the lock rule (DW-213) and the CDP client with sessions, events and a time limit (DW-186, DW-213):
// `resumeRule`, `resumeFromModel` on a stub of the page model, `readResumeBefore` and `seekBackAndVerify` on a stub of the CDP client.
//   node --test tools/netflix-probe-common.test.mjs
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { Cdp, GATE_CLICKS, NotApplicable, ON_WATCH_WITH_VIDEO, RESUME_END_TOLERANCE_S, RESUME_SNAP_S, RESUME_TOLERANCE_S, dispatch, lockHeld, lockHolder, openBrowse, playingVideoId, readResumeBefore, redactVideoId, resumeFromModel, resumeRule, seekBackAndVerify } from './netflix-probe-common.mjs';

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

// ── DW-186, DW-213: the CDP client ─────────────────────────────────────────

// A WebSocket stub: `sent` holds the frames, `emit` delivers a message, `shut` closes it.
function fakeSocket() {
  const handlers = { message: [], close: [], open: [], error: [] };
  const ws = {
    readyState: 1,
    sent: [],
    addEventListener: (type, fn) => handlers[type].push(fn),
    send: (text) => ws.sent.push(JSON.parse(text)),
    close: () => ws.shut(),
    emit: (message) => handlers.message.forEach((fn) => fn({ data: JSON.stringify(message) })),
    shut: () => {
      ws.readyState = 3;
      handlers.close.forEach((fn) => fn({}));
    },
  };
  return ws;
}

test('Cdp.send: the guard of AD-1 stops Runtime.enable and Input.* with and without a session', () => {
  const cdp = new Cdp(fakeSocket());
  for (const options of [undefined, { sessionId: 'S1' }]) {
    assert.throws(() => cdp.send('Runtime.enable', {}, options), /AD-1/);
    assert.throws(() => cdp.send('Input.dispatchKeyEvent', {}, options), /AD-1/);
  }
  assert.equal(cdp.ws.sent.length, 0);
});

test('Cdp.send: the frame carries the sessionId only when one is given, and the answer settles the call', async () => {
  const ws = fakeSocket();
  const cdp = new Cdp(ws);
  const plain = cdp.send('Page.enable');
  const child = cdp.send('Fetch.enable', { patterns: [] }, { sessionId: 'S1' });
  assert.equal('sessionId' in ws.sent[0], false);
  assert.equal(ws.sent[1].sessionId, 'S1');
  ws.emit({ id: ws.sent[1].id, sessionId: 'S1', result: { ok: 2 } });
  ws.emit({ id: ws.sent[0].id, result: { ok: 1 } });
  assert.deepEqual(await plain, { ok: 1 });
  assert.deepEqual(await child, { ok: 2 });
  const failing = cdp.send('Fetch.enable', {}, { sessionId: 'S1' });
  ws.emit({ id: ws.sent[2].id, sessionId: 'S1', error: { message: 'no such domain' } });
  await assert.rejects(failing, /no such domain/);
});

test('Cdp.on: an event reaches its listeners with the params and the sessionId; a frame with an id is no event', () => {
  const ws = fakeSocket();
  const cdp = new Cdp(ws);
  const seen = [];
  cdp.on('Target.attachedToTarget', (params, sessionId) => seen.push(['a', params.sessionId, sessionId]));
  cdp.on('Target.attachedToTarget', () => seen.push(['b']));
  cdp.on('Fetch.requestPaused', (params, sessionId) => seen.push(['p', params.requestId, sessionId]));
  ws.emit({ method: 'Target.attachedToTarget', params: { sessionId: 'S9' } });
  ws.emit({ method: 'Fetch.requestPaused', params: { requestId: 'R1' }, sessionId: 'S9' });
  ws.emit({ method: 'Other.event' });
  assert.deepEqual(seen, [['a', 'S9', undefined], ['b'], ['p', 'R1', 'S9']]);
});

test('Cdp.send: timeoutMs rejects a call that is never answered, and the late answer does nothing', async () => {
  const ws = fakeSocket();
  const cdp = new Cdp(ws);
  await assert.rejects(cdp.send('Fetch.enable', {}, { sessionId: 'S1', timeoutMs: 20 }), /cdp timeout: Fetch.enable/);
  assert.equal(cdp.pending.size, 0);
  ws.emit({ id: ws.sent[0].id, result: {} });
  const answered = cdp.send('Page.enable', {}, { timeoutMs: 1000 });
  ws.emit({ id: ws.sent[1].id, result: { fine: true } });
  assert.deepEqual(await answered, { fine: true });
});

test('Cdp: a close rejects the calls in flight, settles `closed`, and a send after it is rejected', async () => {
  const ws = fakeSocket();
  const cdp = new Cdp(ws);
  const inFlight = cdp.send('Page.enable', {}, { timeoutMs: 1000 });
  ws.shut();
  await assert.rejects(inFlight, /cdp closed/);
  await cdp.closed;
  await assert.rejects(cdp.send('Page.enable'), /cdp closed/);
});
