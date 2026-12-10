// L3 cases of the screens `error` and `limit` of the Netflix driver and of the rule of the harness for a request under the origin of the service
// (AD-19, ticket 4.11): the cleaned fixtures `error.html` and `limit.html` in a real headless Edge, through the transport of the host. The file is
// outside `tsc` (see harness.ts). Run by `npm run test:edge`; none of the cases skips.
//
// Every case asserts the behaviour that holds on every cleaned dump of its screen (AD-19, "an L3 case does not depend on the content of a
// dump"): the name and the `root` of the screen (the entry of `screens.json`), the driver selector that the ring stands on, the place of the ring
// in the window, the `id` of the ringed element, the `target` of the `actionResult`, the `handled` of the `backResult`, the count of the clicks on
// the action, the count of the `hello` messages and of the `Document` requests of the address, and the mark `ms-paused-reload` of the session
// (`path`, `pending`). No heading text, no label and no fixed count of elements. What the L2 tests of the error screen check and L3 cannot
// repeat (the prefix of the language, an error in the middle of playback, the lock of 10 minutes, a bad mark) is in the plan of the ticket.
// The one reload of `error` on `/watch/<id>` is the behaviour of the driver: the cases wait for the second `hello` and the second `screen`, and a
// case that expects no reload reads the mark (the driver writes it before the reload), never a time that has passed.
//
// The two cases of the `<img src>` look at the commands of CDP, not at the record of the harness: every paused request of the image under the
// origin of the service has to end in `Fetch.failRequest` and in nothing else. The second one runs the same check on a wrong rule that exists
// only in the memory of the case (a wrapper of `run.cdp.send` of that one run): it sends the `failRequest` of a request under the origin as a
// `continueRequest` to `l3-probe.invalid`, so nothing reaches the service, and the check has to fail and to name `Fetch.continueRequest`.
// Every case stands on its fixture file by `fixtureSuite` and `fixtureCase`, starts its own Edge, and ends with `expect(run.errors).toEqual([])`.
import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { afterEach, describe, expect, it } from 'vitest';
import { fixtureCase, fixtureSuite } from './fixture-cases';
import { launchEdge, type EdgeRun, type PageMessage } from './harness';
import { act, back, messagesOf, ringInWindow, ringState, type RingProbe, type RingState } from './page-steps';

const FIXTURES_DIR = fileURLToPath(new URL('../drivers/netflix/fixtures/', import.meta.url));
const MANIFEST_FILE = join(FIXTURES_DIR, '..', 'manifest.json');

// The selector of the driver that a case stands on (`web/page/drivers/netflix/driver.ts`): the main action of the error view.
const ERROR_ACTION = '.error-page--content--buttons button';
const MARK_KEY = 'ms-paused-reload';
// The limit of the waits in the page for a state that the runtime or the page sets (ms of the page).
const STATE_LIMIT_MS = 10_000;
// An address that the driver does not read as a page of a title: no reload.
const UNKNOWN_PATH = '/l3-unknown-path';
const WATCH_PATH = '/watch/1';
const PROBE_IMAGE_PATH = '/l3-probe-image.png';
// The address that the wrong rule lets through: it does not exist, so no request reaches the service.
const PROBE_HOST = 'https://l3-probe.invalid';

const PROBE: RingProbe = { selectors: { main: ERROR_ACTION } };
const ARROWS = ['left', 'right', 'up', 'down'];

let run: EdgeRun | null = null;
const roots: string[] = [];

function newRoot(): string {
  const root = mkdtempSync(join(tmpdir(), 'ms-l3-root-'));
  roots.push(root);
  return root;
}

afterEach(async () => {
  const current = run;
  run = null;
  try {
    if (current !== null) await current.close();
  } finally {
    for (const root of roots.splice(0)) rmSync(root, { recursive: true, force: true });
  }
});

// The screen that the list `fixtures/screens.json` gives for the file: the driver has to report the same.
function listedScreen(file: string): string {
  const list = JSON.parse(readFileSync(join(FIXTURES_DIR, 'screens.json'), 'utf8')) as Array<{ file: string; screen: string }>;
  const entry = list.find((item) => item.file === file);
  if (entry === undefined) throw new Error(`no entry for ${file} in screens.json`);
  return entry.screen;
}

function startUrl(): string {
  return (JSON.parse(readFileSync(MANIFEST_FILE, 'utf8')) as { startUrl: string }).startUrl;
}

/** The address of a page of the service under the origin of the fixtures. */
function pageUrl(path: string): string {
  return new URL(path, startUrl()).href;
}

interface StartOptions {
  /** Changes the text of the fixture before it is served. */
  edit?: (html: string) => string;
  /** Runs after the start of Edge and before the open: the place to put a listener or a wrapper of the CDP client. */
  before?: (current: EdgeRun) => void;
}

/** Starts Edge, opens the fixture and waits for the first `hello` of the page. */
async function start(file: string, url: string, options: StartOptions = {}): Promise<EdgeRun> {
  run = await launchEdge({ tempRoot: newRoot() });
  options.before?.(run);
  await run.openFixture({ driver: 'netflix', file, url, edit: options.edit });
  await run.waitMessage((message) => message.type === 'hello');
  return run;
}

/** The `hello` message that comes after the first `seen` ones (a new document of the page). */
async function nextHello(current: EdgeRun, seen: number): Promise<PageMessage> {
  return current.waitMessage((candidate) => candidate.type === 'hello' && messagesOf(current, 'hello').indexOf(candidate) >= seen);
}

/** The payload of the first `screen` message that the page sent after `hello`: the screen of the new document, never one of the old document. */
async function screenAfter(current: EdgeRun, hello: PageMessage): Promise<{ name: string; root: boolean }> {
  const message = await current.waitMessage((candidate) => candidate.type === 'screen' && current.messages.indexOf(candidate) > current.messages.indexOf(hello));
  return message.payload as { name: string; root: boolean };
}

function describeRing(ring: RingState): string {
  return JSON.stringify(ring);
}

/** The rule of every case: one ring, on the main action, in the window, with no sideways scroll. */
function expectRing(ring: RingState): void {
  expect(ring.count, `the ring is not on one element: ${describeRing(ring)}`).toBe(1);
  expect(ring.matches['main'], `the ring is not on the main action: ${describeRing(ring)}`).toBe(true);
  expect(ringInWindow(ring), `the ring is not in the window: ${describeRing(ring)}`).toBe(true);
  expect(ring.scrollX, `the document scrolled sideways: ${describeRing(ring)}`).toBe(0);
}

/** `expect` on a key: the page answers `handled` and reports the target. */
async function key(current: EdgeRun, name: string): Promise<{ target: string | undefined; ring: RingState }> {
  const step = await act(current, name, PROBE);
  expect(step.result, `deliver of ${name}`).toBe('handled');
  return { target: step.target, ring: step.ring };
}

/**
 * The ring appears on a tick of the runtime after the screen, not at the `screen` message: waits in the page until an element has the inline ring
 * or the limit of the page is over, then reads it. The wait is for a state, never for a fixed time (DW-463).
 */
async function ringWhenSet(current: EdgeRun): Promise<RingState> {
  await waitInPage(
    current,
    `(() => {
      const rings = [...document.querySelectorAll('*')].filter((element) => element.style.getPropertyValue('box-shadow') !== '');
      return rings.length > 0;
    })`,
    'the ring',
  );
  return ringState(current, PROBE);
}

/** Waits in the page until `condition` (the source of a function) is true on a frame, or the limit of the page is over; a limit is an error. */
async function waitInPage(current: EdgeRun, condition: string, what: string): Promise<void> {
  const reply = await current.cdp.send(
    'Runtime.evaluate',
    {
      expression: `new Promise((done, fail) => {
        const check = ${condition};
        const limit = performance.now() + ${STATE_LIMIT_MS};
        const look = () => {
          if (check()) done(true);
          else if (performance.now() > limit) fail(new Error('not set in ${STATE_LIMIT_MS} ms: ${what}'));
          else requestAnimationFrame(look);
        };
        look();
      })`,
      awaitPromise: true,
      returnByValue: true,
    },
    { timeoutMs: STATE_LIMIT_MS + 5_000 },
  );
  if (reply.exceptionDetails) throw new Error(`the wait for ${what} failed: ${reply.exceptionDetails.exception?.description?.slice(0, 200) ?? reply.exceptionDetails.text}`);
}

/** The mark of the paused reload as the page stored it: the parsed value, or null for no mark. */
async function pausedMark(current: EdgeRun): Promise<{ path: string; pending: boolean } | null> {
  const text = (await current.cdp.evaluate(`sessionStorage.getItem(${JSON.stringify(MARK_KEY)})`)) as string | null;
  if (text === null) return null;
  // The mark also holds the time of the write (t); a case does not compare a time.
  const { path, pending } = JSON.parse(text) as { path: string; pending: boolean };
  return { path, pending };
}

/** The mark once the new document has taken it (`pending` is false): a wait for the state of the page, not for a time. */
async function pausedMarkTaken(current: EdgeRun): Promise<{ path: string; pending: boolean } | null> {
  await waitInPage(
    current,
    `(() => {
      const text = sessionStorage.getItem(${JSON.stringify(MARK_KEY)});
      return text !== null && JSON.parse(text).pending === false;
    })`,
    'the mark of the reload to be taken',
  );
  return pausedMark(current);
}

/** The `Document` requests of the page for the address, with the decision of the harness. */
function documentRequests(current: EdgeRun, url: string): Array<{ url: string; decision: string }> {
  return current.requests.filter((request) => request.resourceType === 'Document' && request.sessionId === undefined && request.url === url).map((request) => ({ url: request.url, decision: request.decision }));
}

/** The count of the clicks on the target of the stand-in (`window.__l3Clicks[name]`). */
async function clicksOn(current: EdgeRun, name: string): Promise<number> {
  return (await current.cdp.evaluate(`(window.__l3Clicks || {})[${JSON.stringify(name)}] || 0`)) as number;
}

/**
 * Counts the clicks on `selector` as `name` and cancels them: the main action sits in a link to `/`, and a click that is not cancelled would leave
 * the document (the harness fails every request but the fixture). The stand-in runs in the capture phase, before the handler of the driver.
 */
function countClicks(name: string, selector: string): string {
  return `(() => {
    const clicks = (window.__l3Clicks = window.__l3Clicks || {});
    document.addEventListener('click', (event) => {
      if (event.target.closest(${JSON.stringify(selector)}) === null) return;
      clicks[${JSON.stringify(name)}] = (clicks[${JSON.stringify(name)}] || 0) + 1;
      event.preventDefault();
    }, true);
    return true;
  })()`;
}

/**
 * The behaviour of the main action that `error` and `limit` share, in the document that is the current one: the ring stands on it, an arrow has
 * nowhere to go (`none`, the same element), OK takes it (`screenAction`, one click), and Back is not taken (`handled` false).
 */
async function expectMainAction(current: EdgeRun): Promise<void> {
  await current.cdp.evaluate(countClicks('main', ERROR_ACTION));
  const ring = await ringWhenSet(current);
  expectRing(ring);

  for (const name of ARROWS) {
    const moved = await key(current, name);
    expect(moved.target, name).toBe('none');
    expectRing(moved.ring);
    expect(moved.ring.id, `${name} moved the ring: ${describeRing(moved.ring)}`).toBe(ring.id);
  }

  const ok = await key(current, 'ok');
  expect(ok.target).toBe('screenAction');
  expect(await clicksOn(current, 'main'), 'OK clicks the main action once').toBe(1);
  expectRing(ok.ring);
  expect(ok.ring.id, `OK moved the ring: ${describeRing(ok.ring)}`).toBe(ring.id);

  const leave = await back(current);
  expect(leave.handled, 'Back on a root screen').toBe(false);
  const after = await ringState(current, PROBE);
  expectRing(after);
  expect(after.id, `Back moved the ring: ${describeRing(after)}`).toBe(ring.id);
}

// --- the request under the origin of the service ---------------------------------------------------------------------------------------------

interface CommandLog {
  /** The paused request: `requestId` -> the url of the event (the page, no child session). */
  paused: Map<string, string>;
  /** Every `Fetch.*` command with a `requestId` that went to the page (no child session), in order, with the method that was sent. */
  commands: Array<{ method: string; requestId: string; params: any }>;
}

/**
 * Logs the `Fetch.*` commands of the harness for the requests of the page. The wrapper shadows `Cdp.prototype.send` on this one object, so the
 * calls of the harness go through it (the harness holds the same object). With `wrongRule`, a `Fetch.failRequest` for a request under the origin
 * of the service is sent as a `Fetch.continueRequest` to `PROBE_HOST`: the rule of a harness that lets a request through.
 */
function logCommands(current: EdgeRun, wrongRule: boolean): CommandLog {
  const log: CommandLog = { paused: new Map(), commands: [] };
  const origin = new URL(startUrl()).origin;
  // The listener of the harness is first in the order, and it calls `send` in the same turn; this one runs after it. The wrong rule decides a
  // microtask later, when the map already has the address of the request.
  current.cdp.on('Fetch.requestPaused', (params: any, sessionId?: string) => {
    if (sessionId === undefined) log.paused.set(params.requestId, params.request.url);
  });
  const send = current.cdp.send.bind(current.cdp);
  current.cdp.send = (method: string, params: any = {}, options: any = {}): Promise<any> => {
    const ofPage = typeof method === 'string' && method.startsWith('Fetch.') && params.requestId !== undefined && options?.sessionId === undefined;
    if (!ofPage) return send(method, params, options);
    if (!wrongRule || method !== 'Fetch.failRequest') {
      log.commands.push({ method, requestId: params.requestId, params });
      return send(method, params, options);
    }
    return Promise.resolve().then(() => {
      const url = log.paused.get(params.requestId);
      if (url !== undefined && url.startsWith(origin)) {
        const changed = { requestId: params.requestId, url: `${PROBE_HOST}${new URL(url).pathname}` };
        log.commands.push({ method: 'Fetch.continueRequest', requestId: params.requestId, params: changed });
        return send('Fetch.continueRequest', changed, options);
      }
      log.commands.push({ method, requestId: params.requestId, params });
      return send(method, params, options);
    });
  };
  return log;
}

/** The state of the probe image once the page is done with it (loaded or failed): `complete` and the natural width. */
async function imageWhenDone(current: EdgeRun): Promise<{ complete: boolean; naturalWidth: number }> {
  await waitInPage(current, `(() => { const image = document.querySelector('img[src*="l3-probe-image"]'); return image !== null && image.complete; })`, 'the probe image to finish');
  await current.settle();
  return (await current.cdp.evaluate(`(() => { const image = document.querySelector('img[src*="l3-probe-image"]'); return { complete: image.complete, naturalWidth: image.naturalWidth }; })()`)) as {
    complete: boolean;
    naturalWidth: number;
  };
}

/**
 * The rule: every request of the page for the image under the origin ends in `Fetch.failRequest` with `BlockedByClient` and in no other command.
 * It throws, and the message names the methods, so a wrong rule gives a red check with `Fetch.continueRequest` in it.
 */
function expectOnlyFailRequest(log: CommandLog, imageUrl: string): void {
  const ids = [...log.paused].filter(([, url]) => url === imageUrl).map(([requestId]) => requestId);
  expect(ids.length, `no paused request for ${imageUrl}`).toBeGreaterThanOrEqual(1);
  for (const requestId of ids) {
    const sent = log.commands.filter((command) => command.requestId === requestId);
    expect(
      sent.map((command) => command.method),
      `the request for the image under the origin of the service went as ${sent.map((command) => command.method).join(', ') || '(no command)'}`,
    ).toEqual(['Fetch.failRequest']);
    expect(sent[0]!.params.errorReason, 'the reason of the failure').toBe('BlockedByClient');
  }
}

/** Puts an `<img src>` under the origin of the service before the end of the body. */
function withProbeImage(imageUrl: string): (html: string) => string {
  return (html) => {
    if (!/<\/body>/i.test(html)) throw new Error('the fixture has no end of body for the image');
    return html.replace(/<\/body>/i, `<img id="l3-probe-image" src="${imageUrl}"></body>`);
  };
}

// --- error ---------------------------------------------------------------------------------------------------------------------------------

fixtureSuite(['error.html'], 'L3 errors: error.html', () => {
  fixtureCase(['error.html'], 'reloads once on a page of a title: a new document with the same screen, the mark taken, the address unchanged', async () => {
    const url = pageUrl(WATCH_PATH);
    const current = await start('error.html', url);
    const first = (await current.waitMessage((message) => message.type === 'screen')).payload;
    expect(first).toEqual({ name: listedScreen('error.html'), root: true });

    // The reload is a new document of the same address: a second `hello` and a second `screen`.
    const second = await screenAfter(current, await nextHello(current, 1));
    expect(second).toEqual({ name: listedScreen('error.html'), root: true });
    expect(await pausedMarkTaken(current)).toEqual({ path: WATCH_PATH, pending: false });
    await current.settle();

    expect(documentRequests(current, url)).toEqual([
      { url, decision: 'fulfill' },
      { url, decision: 'fulfill' },
    ]);
    expect(await current.cdp.evaluate('location.href')).toBe(url);
    expect(messagesOf(current, 'hello')).toHaveLength(2);
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['error.html'], 'after the reload keeps the ring on the main action, takes OK as a click, does not take Back, and does not reload again', async () => {
    const url = pageUrl(WATCH_PATH);
    const current = await start('error.html', url);
    expect(await screenAfter(current, await nextHello(current, 1))).toEqual({ name: listedScreen('error.html'), root: true });
    await pausedMarkTaken(current);

    await expectMainAction(current);

    // The lock holds after the reload: the keys did not cause a third document.
    await current.settle();
    expect(messagesOf(current, 'hello')).toHaveLength(2);
    expect(documentRequests(current, url)).toHaveLength(2);
    expect(await pausedMark(current)).toEqual({ path: WATCH_PATH, pending: false });
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['error.html'], 'does not reload on an address that is no page of a title, and keeps the ring on the main action', async () => {
    const url = pageUrl(UNKNOWN_PATH);
    const current = await start('error.html', url);
    const screen = (await current.waitMessage((message) => message.type === 'screen')).payload;
    expect(screen).toEqual({ name: listedScreen('error.html'), root: true });

    // The driver writes the mark before it reloads, so no mark after the screen means that no reload was asked.
    await current.settle();
    expect(await pausedMark(current)).toBeNull();
    expect(documentRequests(current, url)).toHaveLength(1);
    expect(messagesOf(current, 'hello')).toHaveLength(1);

    await expectMainAction(current);
    expect(messagesOf(current, 'hello')).toHaveLength(1);
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['error.html'], 'fails every request of an <img src> under the origin of the service with Fetch.failRequest and with nothing else', async () => {
    const imageUrl = pageUrl(PROBE_IMAGE_PATH);
    let log: CommandLog | null = null;
    const current = await start('error.html', pageUrl(UNKNOWN_PATH), {
      edit: withProbeImage(imageUrl),
      before: (started) => {
        log = logCommands(started, false);
      },
    });
    const image = await imageWhenDone(current);

    expect(image).toEqual({ complete: true, naturalWidth: 0 });
    expectOnlyFailRequest(log!, imageUrl);
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['error.html'], 'a harness that lets the request through is caught: the same check is red and names Fetch.continueRequest', async () => {
    const imageUrl = pageUrl(PROBE_IMAGE_PATH);
    let log: CommandLog | null = null;
    const current = await start('error.html', pageUrl(UNKNOWN_PATH), {
      edit: withProbeImage(imageUrl),
      before: (started) => {
        log = logCommands(started, true);
      },
    });
    await imageWhenDone(current);

    // The wrong rule sent the request to a host that does not exist: the command is `continueRequest`, and the check of the case above fails on it.
    expect(log!.commands.some((command) => command.method === 'Fetch.continueRequest' && command.params.url.startsWith(PROBE_HOST))).toBe(true);
    expect(() => expectOnlyFailRequest(log!, imageUrl)).toThrow(/Fetch\.continueRequest/);
    expect(current.errors).toEqual([]);
  });
});

// --- limit ---------------------------------------------------------------------------------------------------------------------------------

fixtureSuite(['limit.html'], 'L3 errors: limit.html', () => {
  fixtureCase(['limit.html'], 'reports the screen limit as a root screen and does not reload', async () => {
    const url = pageUrl(WATCH_PATH);
    const current = await start('limit.html', url);
    const screen = (await current.waitMessage((message) => message.type === 'screen')).payload;
    expect(screen).toEqual({ name: listedScreen('limit.html'), root: true });

    // `limit` is not `error`: the driver asks for no reload, so there is no mark, one document and one `hello`.
    await current.settle();
    expect(await pausedMark(current)).toBeNull();
    expect(documentRequests(current, url)).toHaveLength(1);
    expect(messagesOf(current, 'hello')).toHaveLength(1);
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['limit.html'], 'keeps the ring on the main action, takes OK as a click, and does not take Back', async () => {
    const current = await start('limit.html', pageUrl(WATCH_PATH));
    expect((await current.waitMessage((message) => message.type === 'screen')).payload).toEqual({ name: listedScreen('limit.html'), root: true });

    await expectMainAction(current);
    expect(messagesOf(current, 'hello')).toHaveLength(1);
    expect(current.errors).toEqual([]);
  });
});

// No Edge: the screens that the cases of this file expect are the ones that `screens.json` lists. It also keeps the file from ending with no
// case at all when a fresh dump holds none of the files above (a file with no case fails in Vitest).
describe('L3 errors: the list of the screens', () => {
  it('screens.json gives each fixture of this file the screen that its cases expect', () => {
    const expected = { 'error.html': 'error', 'limit.html': 'limit' };
    expect(Object.fromEntries(Object.keys(expected).map((file) => [file, listedScreen(file)]))).toEqual(expected);
  });
});
