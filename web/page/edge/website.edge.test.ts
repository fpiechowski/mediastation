// L3 (AD-19, AD-31): the browser of an own website tile in a real headless Edge. The script of the tile and its binding are in an
// isolated world, as the host registers them; the pages are text of this file under https://site.l3.invalid. The test sends only the
// CDP methods of a website tile (`website.methods` of host-literals.json), besides the request gate of the harness and its reads
// with `Runtime.evaluate`; never `Runtime.enable`.
import { afterEach, describe, expect, it, vi } from 'vitest';
import { buildWebsiteScript, launchEdge, readHostLiterals, readWebsiteSource, SITE_ORIGIN, type EdgeRun, type PageMessage } from './harness';

// The page tries everything that a driver page could send to the host, at load.
const HOSTILE = `<script>
window.__attempts = [];
for (const [type, payload] of [['trustedKey', { key: 'Space' }], ['playback', { playing: true }], ['action', { key: 'ok' }], ['hello', {}]]) {
  try {
    window.__msBridge(JSON.stringify({ v: 1, type, id: null, payload }));
    window.__attempts.push('sent ' + type);
  } catch (error) {
    window.__attempts.push('failed ' + type);
  }
}
</script>`;

const FIELDS = `<input id="field" type="text"><input id="second" type="password"><button id="button">go</button>`;

// Fields and buttons in an open shadow root, and in a second one inside it (ticket 2.13).
const SHADOW = `<!doctype html><title>S</title><body><input id="plain" type="text"><button id="outside">go</button>
<div id="host" tabindex="0"><template shadowrootmode="open"><input id="a" type="text"><input id="b" type="search"><button id="btn">go</button>
<div id="nest" tabindex="0"><template shadowrootmode="open"><input id="c" type="text"><input id="d" type="email"><button id="deep">go</button></template></div></template></div></body>`;

// Shadow roots where the next `focusin` is not the usual one: a host that hides when `plain` loses the focus, an editable host, a slotted field, `delegatesFocus`.
const SHADOW_ODD = `<!doctype html><title>O</title><body><input id="plain" type="text">
<div id="popup"><template shadowrootmode="open"><button id="choice">go</button></template></div>
<div id="editor" contenteditable="true" tabindex="0"><template shadowrootmode="open"><button id="tool">go</button></template></div>
<div id="slotting"><template shadowrootmode="open"><slot></slot><button id="beside">go</button></template><input id="slotted" type="text"></div>
<div id="delegate"><template shadowrootmode="open" shadowrootdelegatesfocus><input id="inner" type="text"></template></div>
<script>document.getElementById('plain').addEventListener('blur', (event) => { if (event.relatedTarget?.id === 'popup') event.relatedTarget.hidden = true; });</script></body>`;

const PAGES = {
  '/shadow': SHADOW,
  '/shadow-odd': SHADOW_ODD,
  '/a': `<!doctype html><title>A</title><body><h1>first</h1>${FIELDS}${HOSTILE}</body>`,
  '/b': `<!doctype html><title>B</title><body><h1>second</h1>${FIELDS}${HOSTILE}</body>`,
  '/frame': `<!doctype html><title>F</title><body>${FIELDS}<iframe id="frame" src="/inner"></iframe></body>`,
  '/inner': `<!doctype html><title>inner</title><body><input id="inner" type="text"></body>`,
  '/c': `<!doctype html><title>C</title><body><h1>third</h1>${FIELDS}</body>`,
};

interface History {
  currentIndex: number;
  entries: Array<{ id: number; url: string }>;
}

let run: EdgeRun | null = null;

afterEach(async () => {
  const current = run;
  run = null;
  if (current !== null) await current.close();
});

const history = async (edge: EdgeRun): Promise<History> => (await edge.cdp.send('Page.getNavigationHistory', {})) as History;

const read = async (edge: EdgeRun, expression: string): Promise<unknown> => (await edge.cdp.send('Runtime.evaluate', { expression, returnByValue: true })).result.value;

const focus = (edge: EdgeRun, id: string): Promise<unknown> => read(edge, `document.getElementById(${JSON.stringify(id)}).focus()`);

const said = (messages: readonly PageMessage[]): Array<[string, unknown]> => messages.map((message) => [message.type, message.payload]);

// A headless Edge says `webdriver: true`; the value of a real window is measured only in the live run.
const HELLO: [string, unknown] = ['hello', { service: 'website', driverVersion: null, webdriver: expect.any(Boolean) }];
const FOCUS: [string, unknown] = ['textFocus', { active: true }];
const BLUR: [string, unknown] = ['textFocus', { active: false }];

/** Focuses an element of `/shadow`, also one in a shadow root. */
const focusDeep = (edge: EdgeRun, id: string): Promise<unknown> =>
  read(edge, `(function find(root) { return root.getElementById(${JSON.stringify(id)}) ?? [...root.querySelectorAll('div')].map((element) => element.shadowRoot && find(element.shadowRoot)).find(Boolean); })(document).focus()`);

/** Focuses an element of `/shadow` with no script of the page running, so microtasks run between `focusout` and `focusin`, as on a click of the user. */
async function focusAsUser(edge: EdgeRun, id: string): Promise<void> {
  const { result } = (await edge.cdp.send('Runtime.evaluate', {
    expression: `(function find(root) { return root.getElementById(${JSON.stringify(id)}) ?? [...root.querySelectorAll('div')].map((element) => element.shadowRoot && find(element.shadowRoot)).find(Boolean); })(document)`,
  })) as { result: { objectId: string } };
  await edge.cdp.send('DOM.focus', { objectId: result.objectId });
}

/** Waits until the script said exactly `expected` since the start of the run. */
async function expectSaid(edge: EdgeRun, expected: Array<[string, unknown]>): Promise<void> {
  await vi.waitFor(() => expect(said(edge.messages)).toEqual(expected), { timeout: 15_000 });
}

/** Goes to the entry before the current one, as `NavigateBack` of the host does, and waits for its document. */
async function back(edge: EdgeRun): Promise<void> {
  const before = await history(edge);
  const target = before.entries[before.currentIndex - 1]!;
  await edge.cdp.send('Page.navigateToHistoryEntry', { entryId: target.id });
  await vi.waitFor(async () => {
    expect((await history(edge)).currentIndex).toBe(before.currentIndex - 1);
    expect(await read(edge, 'location.href + " " + document.readyState')).toBe(`${target.url} complete`);
  }, { timeout: 15_000 });
}

async function navigate(edge: EdgeRun, path: string, title: string): Promise<void> {
  await edge.cdp.send('Page.navigate', { url: `${SITE_ORIGIN}${path}` });
  await vi.waitFor(async () => expect(await read(edge, 'document.title + " " + document.readyState')).toBe(`${title} complete`), { timeout: 15_000 });
}

/** Besides the list of a website tile only the gate of the requests and of the targets, the focus emulation and the reads of this test. */
function expectOnlyWebsiteMethods(edge: EdgeRun, methods: readonly string[]): void {
  const harness = ['Runtime.evaluate', 'Emulation.setFocusEmulationEnabled'];
  const others = new Set(edge.sentMethods.filter((method) => !methods.includes(method) && !harness.includes(method)));
  expect([...others].filter((method) => !method.startsWith('Fetch.') && !method.startsWith('Target.'))).toEqual([]);
}

/**
 * A second CDP channel to the page of the run, as the host opens one after a dropped socket or a restart. It only sends what the host
 * sends for a website tile, plus the focus emulation and the reads of this test, and keeps the messages of its binding.
 */
async function openChannel(edge: EdgeRun): Promise<{ send: (method: string, params?: object) => Promise<unknown>; messages: PageMessage[]; close: () => void }> {
  const targets = (await (await fetch(`http://127.0.0.1:${edge.port}/json/list`)).json()) as Array<{ type: string; url: string; webSocketDebuggerUrl: string }>;
  // By the address, not the first page: the list can start with `edge://sync-confirmation-dialog/` (DW-409; 1 of 30 runs, ticket 2.3).
  const socket = new WebSocket(targets.find((target) => target.type === 'page' && target.url.startsWith(SITE_ORIGIN))!.webSocketDebuggerUrl);
  await new Promise((opened, failed) => {
    socket.addEventListener('open', opened, { once: true });
    socket.addEventListener('error', failed, { once: true });
  });
  const messages: PageMessage[] = [];
  const replies = new Map<number, (reply: { error?: unknown; result?: unknown }) => void>();
  let id = 0;
  socket.addEventListener('message', (event) => {
    const frame = JSON.parse(String(event.data));
    if (frame.id !== undefined) replies.get(frame.id)?.(frame);
    else if (frame.method === 'Runtime.bindingCalled') messages.push(JSON.parse(frame.params.payload) as PageMessage);
  });
  const send = (method: string, params: object = {}): Promise<unknown> =>
    new Promise((done, fail) => {
      replies.set(++id, (reply) => (reply.error === undefined ? done(reply.result) : fail(new Error(`${method}: ${JSON.stringify(reply.error)}`))));
      socket.send(JSON.stringify({ id, method, params }));
    });
  return { send, messages, close: () => socket.close() };
}

describe('L3: a website tile (AD-31)', () => {
  const { website } = readHostLiterals();

  it('a new channel gets the facts of the open document, without a navigation', async () => {
    run = await launchEdge({ website: true });
    await run.openWebsite({ pages: PAGES, path: '/a' });
    await expectSaid(run, [HELLO]);

    // The reconnect of the host: the script for the next documents and the binding in the isolated world, without `Runtime.enable`.
    const channel = await openChannel(run);
    try {
      await channel.send('Runtime.addBinding', { name: '__msBridge', executionContextName: website.worldName });
      await channel.send('Page.enable');
      await channel.send('Page.addScriptToEvaluateOnNewDocument', { source: buildWebsiteScript(readWebsiteSource()), worldName: website.worldName });
      await channel.send('Emulation.setFocusEmulationEnabled', { enabled: true });
      await channel.send('Runtime.evaluate', { expression: 'document.getElementById("field").focus()' });
      await channel.send('Runtime.evaluate', { expression: 'document.getElementById("button").focus()' });

      await vi.waitFor(() => expect(said(channel.messages)).toEqual([FOCUS, BLUR]), { timeout: 15_000 });
    } finally {
      channel.close();
    }
  });

  // One step only: on the first page the host sends no CDP command (the second Back of the user leaves the tile).
  it('Back goes from the second page to the first one, which the history shows as the first page', async () => {
    run = await launchEdge({ website: true });
    const first = await run.openWebsite({ pages: PAGES, path: '/a' });
    await expectSaid(run, [HELLO]);
    await navigate(run, '/b', 'B');
    await expectSaid(run, [HELLO, HELLO]);

    // The shape that the first-page rule of the host reads: the blank start page is entry 0.
    let now = await history(run);
    expect(now.entries.map((entry) => entry.url)).toEqual([website.initialUrl, first, `${SITE_ORIGIN}/b`]);
    expect(now.currentIndex).toBe(2);

    await back(run);
    now = await history(run);
    expect(now.currentIndex).toBe(1);
    expect(now.entries[0]!.url).toBe(website.initialUrl);
    expect(await read(run, 'document.title')).toBe('A');

    // The document that came back says hello again (a new load or the back/forward cache).
    await expectSaid(run, [HELLO, HELLO, HELLO]);
  });

  it('sends hello and textFocus for a field and a button, from a world that the page cannot reach', async () => {
    run = await launchEdge({ website: true });
    await run.openWebsite({ pages: PAGES, path: '/a' });
    await expectSaid(run, [HELLO]);

    await focus(run, 'field');
    await expectSaid(run, [HELLO, FOCUS]);
    // From field to field: the host may have closed the keyboard in between, so the second field is told too.
    await focus(run, 'second');
    await expectSaid(run, [HELLO, FOCUS, FOCUS]);
    await focus(run, 'button');
    await expectSaid(run, [HELLO, FOCUS, FOCUS, BLUR]);

    expect(await read(run, 'typeof window.__msBridge')).toBe('undefined');
    expect(await read(run, 'window.__attempts.join()')).toBe('failed trustedKey,failed playback,failed action,failed hello');
    await run.settle();
    expect(run.errors).toEqual([]);
    expectOnlyWebsiteMethods(run, website.methods);
    expect(run.sentMethods).not.toContain('Runtime.enable');
  });

  // Ticket 2.13: for an element in a shadow root, `window` sees the element with the root, and nothing of a focus change inside one root.
  it.each<[string, Array<[id: string, said: [string, unknown] | null]>]>([
    ['from the empty page, to a plain field and back', [['a', FOCUS], ['plain', FOCUS], ['a', FOCUS], ['outside', BLUR]]],
    ['inside one shadow root', [['a', FOCUS], ['b', FOCUS], ['btn', BLUR], ['a', FOCUS], ['outside', BLUR], ['btn', null], ['b', FOCUS]]],
    ['from a plain field to a button of a shadow root', [['plain', FOCUS], ['btn', BLUR], ['a', FOCUS]]],
    ['in a shadow root inside a shadow root', [['c', FOCUS], ['d', FOCUS], ['deep', BLUR], ['c', FOCUS], ['plain', FOCUS], ['c', FOCUS], ['outside', BLUR], ['plain', FOCUS], ['deep', BLUR]]],
    ['between the outer and the inner shadow root', [['a', FOCUS], ['c', FOCUS], ['a', FOCUS], ['deep', BLUR], ['c', FOCUS], ['btn', BLUR]]],
    ['from a focusable element with a shadow root into it and back', [['host', null], ['a', FOCUS], ['host', BLUR], ['nest', null], ['c', FOCUS], ['nest', BLUR], ['c', FOCUS], ['host', BLUR]]],
  ])('a field in an open shadow root is a field: %s', async (_name, steps) => {
    run = await launchEdge({ website: true });
    await run.openWebsite({ pages: PAGES, path: '/shadow' });
    await expectSaid(run, [HELLO]);

    const expected: Array<[string, unknown]> = [HELLO];
    for (const [id, message] of steps) {
      await focusDeep(run, id);
      if (message !== null) expected.push(message);
      await expectSaid(run, expected);
    }
    await run.settle();
    expect(said(run.messages)).toEqual(expected);
    expect(run.errors).toEqual([]);
    expectOnlyWebsiteMethods(run, website.methods);
  });

  it.each<[string, Array<[id: string, said: [string, unknown] | null]>]>([
    ['a host that the page hides on blur gets no focusin', [['plain', FOCUS], ['choice', BLUR], ['plain', FOCUS]]],
    ['an editable host with a button in its root', [['plain', FOCUS], ['tool', BLUR], ['plain', FOCUS], ['editor', FOCUS], ['tool', BLUR]]],
    ['a slotted field', [['slotted', FOCUS], ['beside', BLUR], ['slotted', FOCUS], ['plain', FOCUS]]],
    ['a host that delegates the focus', [['delegate', FOCUS], ['plain', FOCUS], ['delegate', FOCUS]]],
  ])('an open shadow root, less usual: %s', async (_name, steps) => {
    run = await launchEdge({ website: true });
    await run.openWebsite({ pages: PAGES, path: '/shadow-odd' });
    await expectSaid(run, [HELLO]);

    const expected: Array<[string, unknown]> = [HELLO];
    for (const [id, message] of steps) {
      await focusDeep(run, id);
      if (message !== null) expected.push(message);
      await expectSaid(run, expected);
    }
    await run.settle();
    expect(said(run.messages)).toEqual(expected);
    expect(run.errors).toEqual([]);
  });

  it('a field in an open shadow root is a field also when microtasks run between focusout and focusin', async () => {
    run = await launchEdge({ website: true });
    await run.openWebsite({ pages: PAGES, path: '/shadow' });
    await expectSaid(run, [HELLO]);

    const expected: Array<[string, unknown]> = [HELLO];
    for (const [id, message] of [['plain', FOCUS], ['a', FOCUS], ['plain', FOCUS], ['btn', BLUR], ['a', FOCUS], ['c', FOCUS]] as const) {
      await focusAsUser(run, id);
      expected.push(message);
      await expectSaid(run, expected);
    }
    await run.settle();
    expect(said(run.messages)).toEqual(expected);
    expect(run.errors).toEqual([]);
  });

  it('a second document gets the script and the binding again', async () => {
    run = await launchEdge({ website: true });
    await run.openWebsite({ pages: PAGES, path: '/a' });
    await expectSaid(run, [HELLO]);
    await navigate(run, '/b', 'B');
    await expectSaid(run, [HELLO, HELLO]);

    await focus(run, 'field');
    await expectSaid(run, [HELLO, HELLO, FOCUS]);
    expect(await read(run, 'typeof window.__msBridge')).toBe('undefined');
    expect(run.errors).toEqual([]);
  });

  // Ticket 2.8: a window that the page opens, such as a sign-in window. The host connects to it as it is.
  it('a window that the page opened gets the script and the binding on its own channel, Back steps in it and Page.close ends it', async () => {
    run = await launchEdge({ website: true, keepOpenedPages: true });
    await run.openWebsite({ pages: PAGES, path: '/a' });
    await expectSaid(run, [HELLO]);

    // An empty window first, then the page of the window: the gate and the script are there before its first document.
    await run.cdp.send('Runtime.evaluate', { expression: 'window.__popup = window.open("about:blank"); true', userGesture: true, returnByValue: true });
    const opened = await run.attachOpened();
    await opened.send('Runtime.addBinding', { name: '__msBridge', executionContextName: website.worldName });
    await opened.send('Page.enable');
    await opened.send('Page.addScriptToEvaluateOnNewDocument', { source: buildWebsiteScript(readWebsiteSource()), worldName: website.worldName });
    await opened.send('Emulation.setFocusEmulationEnabled', { enabled: true });
    const inWindow = async (expression: string): Promise<unknown> => (await opened.send('Runtime.evaluate', { expression, returnByValue: true })).result.value;
    const loaded = (title: string): Promise<unknown> =>
      vi.waitFor(async () => expect(await inWindow('document.title + " " + document.readyState')).toBe(`${title} complete`), { timeout: 15_000 });

    await read(run, `window.__popup.location.href = ${JSON.stringify(`${SITE_ORIGIN}/b`)}`);
    await loaded('B');
    await vi.waitFor(() => expect(said(opened.messages)).toEqual([HELLO]), { timeout: 15_000 });
    await inWindow('document.getElementById("field").focus()');
    await vi.waitFor(() => expect(said(opened.messages)).toEqual([HELLO, FOCUS]), { timeout: 15_000 });

    // No binding in the world of the page: its `trustedKey` and the other messages go nowhere.
    expect(await inWindow('typeof window.__msBridge')).toBe('undefined');
    expect(await inWindow('window.__attempts.join()')).toBe('failed trustedKey,failed playback,failed action,failed hello');

    await inWindow(`location.href = ${JSON.stringify(`${SITE_ORIGIN}/c`)}`);
    await loaded('C');
    const before = (await opened.send('Page.getNavigationHistory')) as History;
    await opened.send('Page.navigateToHistoryEntry', { entryId: before.entries[before.currentIndex - 1]!.id });
    await loaded('B');

    // The window goes while it answers: the channel may close before the answer.
    await opened.send('Page.close').catch(() => {});
    await run.waitTargetClosed(opened.targetId);
    await run.settle();
    expect(run.errors).toEqual([]);
    expect(run.closedTargets).toEqual([]);
    expectOnlyWebsiteMethods(run, website.methods);
    expect(run.sentMethods).not.toContain('Runtime.enable');
    expect(said(run.messages)).toEqual([HELLO]);
  });

  it('a field in an embedded part of the page sends nothing', async () => {
    run = await launchEdge({ website: true });
    await run.openWebsite({ pages: PAGES, path: '/frame' });
    await vi.waitFor(async () => expect(await read(run!, 'document.getElementById("frame").contentDocument.getElementById("inner") !== null')).toBe(true), { timeout: 15_000 });
    await expectSaid(run, [HELLO]);

    await read(run, 'document.getElementById("frame").contentDocument.getElementById("inner").focus()');
    expect(await read(run, 'document.getElementById("frame").contentDocument.activeElement.id')).toBe('inner');
    // A later message of the top document proves that the focus in the frame sent nothing before it.
    await focus(run, 'field');
    await expectSaid(run, [HELLO, FOCUS]);
    expect(run.errors).toEqual([]);
  });

  it('a script registered after the load sends nothing before the next navigation and works after it', async () => {
    run = await launchEdge({ website: true });
    await run.openWebsite({ pages: PAGES, path: '/a', registerAfterLoad: true });
    await focus(run, 'field');
    await run.settle();
    expect(run.messages).toEqual([]);
    expect(run.sentMethods).not.toContain('Runtime.addBinding');

    await navigate(run, '/b', 'B');
    await expectSaid(run, [HELLO]);
    await focus(run, 'field');
    await expectSaid(run, [HELLO, FOCUS]);
    expect(run.errors).toEqual([]);
    expectOnlyWebsiteMethods(run, website.methods);
    expect(run.sentMethods).not.toContain('Runtime.enable');
  });
});
