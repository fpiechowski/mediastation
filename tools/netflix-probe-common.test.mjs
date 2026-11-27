// Tests of the rule for the position to come back to (DW-180) in `netflix-probe-common.mjs`, without a browser or an account:
// `resumeRule`, `resumeFromModel` on a stub of the page model, `readResumeBefore` and `seekBackAndVerify` on a stub of the CDP client.
//   node --test tools/netflix-probe-common.test.mjs
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { NotApplicable, RESUME_END_TOLERANCE_S, RESUME_TOLERANCE_S, readResumeBefore, resumeFromModel, resumeRule, seekBackAndVerify } from './netflix-probe-common.mjs';

const MODEL = {
  'Movie:{"videoId":1001}': { runtimeSec: 5000, bookmark: { position: 300 } },
  'Movie:{"videoId":10010}': { runtimeSec: 100, bookmark: { position: 5 } },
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
    assert.deepEqual(resumeFromModel('1001'), { source: 'model', beforeNavS: 300, durationS: 5000, viaShow: false });
    assert.equal(resumeFromModel('3003').beforeNavS, 120);
    assert.deepEqual(resumeFromModel('4004'), { source: 'model', beforeNavS: 120, durationS: 3000, viaShow: true });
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
function pageStub({ onWatch = true, endS }) {
  const calls = [];
  return {
    calls,
    evaluate: async (expression) => {
      calls.push(expression);
      if (expression.includes('location.pathname')) return onWatch;
      if (expression.includes('currentTime')) return endS;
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
