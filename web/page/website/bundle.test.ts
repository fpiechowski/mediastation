// The script of a website tile (AD-31): the real esbuild build, run in a jsdom window as the host runs it (BrowserLaunch.BuildWebsiteScript).
// The file is outside `tsc` (tsconfig.json: exclude), as `runtime/bundle.test.ts`: it needs the API of Node and `jsdom` without types.
import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { JSDOM } from 'jsdom';
import { afterEach, beforeAll, describe, expect, it, vi } from 'vitest';

const script = fileURLToPath(new URL('../../scripts/build-page.mjs', import.meta.url));

let bundle = '';

beforeAll(() => {
  // The build with no argument writes both files of the page into `page/dist`; `--outfile` builds only PageRuntime.
  execFileSync(process.execPath, [script], { stdio: 'pipe' });
  bundle = readFileSync(fileURLToPath(new URL('../dist/website.js', import.meta.url)), 'utf8');
}, 60_000);

const windows: Array<{ close(): void }> = [];

afterEach(() => {
  vi.useRealTimers();
  for (const win of windows.splice(0)) win.close();
});

interface Sent {
  v: number;
  type: string;
  id: unknown;
  payload: unknown;
}

const PAGE = `<!doctype html><title>site</title><body>
<input id="text" type="text"><input id="search" type="search"><textarea id="area"></textarea>
<input id="readonly" type="text" readonly><input id="box" type="checkbox"><button id="button">b</button><iframe></iframe></body>`;

function loadPage({ webdriver = false, binding = true }: { webdriver?: boolean; binding?: boolean } = {}) {
  const dom = new JSDOM(PAGE, { url: 'https://site.example/', runScripts: 'outside-only' });
  const win = dom.window;
  windows.push(win);
  Object.defineProperty(win.navigator, 'webdriver', { value: webdriver, configurable: true });
  const sent: Sent[] = [];
  if (binding) win.__msBridge = (json: string) => sent.push(JSON.parse(json) as Sent);
  return { win, sent };
}

/** The wrapper of the host, run in the window: `window` is the one of the page. */
function run(win: { eval(code: string): unknown }): void {
  win.eval(`(function (__msPageConfig) {\n${bundle}\n})(${JSON.stringify({ binding: '__msBridge' })});`);
}

const hello = (webdriver = false) => ({ v: 1, type: 'hello', id: null, payload: { service: 'website', driverVersion: null, webdriver } });
const textFocus = (active: boolean) => ({ v: 1, type: 'textFocus', id: null, payload: { active } });

/** Adds an open shadow root with another one inside it, and returns their elements and the two of the page by id. */
function shadowFields(document: Document): Record<string, HTMLElement> {
  const elements: Record<string, HTMLElement> = {};
  const attach = (parent: ParentNode, html: string): ShadowRoot => {
    const host = document.createElement('div');
    parent.append(host);
    const root = host.attachShadow({ mode: 'open' });
    root.innerHTML = html;
    for (const element of root.querySelectorAll<HTMLElement>('[id]')) elements[element.id] = element;
    return root;
  };
  attach(attach(document.body, '<input id="a"><input id="b" type="search"><button id="btn">b</button>'), '<input id="c"><input id="d" type="email"><button id="deep">b</button>');
  const add = (id: string, html: string): void => {
    document.body.insertAdjacentHTML('beforeend', html);
    elements[id] = document.body.lastElementChild as HTMLElement;
  };
  add('plain', '<input>');
  add('outside', '<button>b</button>');
  return elements;
}

describe('script of a website tile (esbuild IIFE, AD-31)', () => {
  it('sends hello at the start and adds no name to the window', () => {
    const { win, sent } = loadPage({ webdriver: true });
    const keys = Object.getOwnPropertyNames(win).sort();

    run(win);

    expect(sent).toEqual([hello(true)]);
    expect(Object.getOwnPropertyNames(win).sort()).toEqual(keys);
  });

  it('sends textFocus for each text field that gets the focus, and false when the focus leaves', () => {
    const { win, sent } = loadPage();
    run(win);
    const $ = (id: string) => win.document.getElementById(id);

    $('text').focus();
    $('search').focus();
    $('area').focus();
    $('button').focus();
    $('readonly').focus();
    $('box').focus();
    $('text').focus();
    $('text').blur();

    // `text`, `search` and `area` are three fields: the user can close the keyboard before each move, and the script does not know it.
    expect(sent).toEqual([hello(), textFocus(true), textFocus(true), textFocus(true), textFocus(false), textFocus(true), textFocus(false)]);
  });

  // Ticket 2.13: `plain` and `outside` are in the page, `a`, `b` and `btn` in an open shadow root, `c`, `d` and `deep` in a root inside it.
  it.each<[string[], boolean[]]>([
    [['a'], [true]],
    [['plain', 'a'], [true, true]],
    [['a', 'plain'], [true, true]],
    [['a', 'b'], [true, true]],
    [['a', 'btn'], [true, false]],
    [['a', 'outside'], [true, false]],
    [['plain', 'btn'], [true, false]],
    [['a', 'btn', 'a'], [true, false, true]],
    [['btn', 'a'], [true]],
    [['c'], [true]],
    [['plain', 'c'], [true, true]],
    [['c', 'plain'], [true, true]],
    [['c', 'd'], [true, true]],
    [['c', 'deep'], [true, false]],
    [['c', 'outside'], [true, false]],
    [['plain', 'deep'], [true, false]],
    [['c', 'deep', 'c'], [true, false, true]],
    [['deep', 'c'], [true]],
    [['a', 'c'], [true, true]],
    [['c', 'a'], [true, true]],
    [['a', 'deep'], [true, false]],
    [['c', 'btn'], [true, false]],
  ])('open shadow roots: the focus on %j sends %j', (steps, facts) => {
    const { win, sent } = loadPage();
    run(win);
    const fields = shadowFields(win.document);
    sent.splice(0);

    for (const id of steps) fields[id].focus();

    expect(sent).toEqual(facts.map(textFocus));
  });

  it('a field in a shadow root that gets the focus back with the window sends nothing', () => {
    const { win, sent } = loadPage();
    run(win);
    const { a, b } = shadowFields(win.document);
    a.focus();
    // Only the listener in the root hears this move.
    b.focus();
    sent.splice(0);

    const { FocusEvent } = win as unknown as { FocusEvent: typeof globalThis.FocusEvent };
    b.dispatchEvent(new FocusEvent('focusout', { bubbles: true, composed: true }));
    win.dispatchEvent(new FocusEvent('focus'));
    b.dispatchEvent(new FocusEvent('focusin', { bubbles: true, composed: true }));

    expect(sent).toEqual([]);
  });

  it('a field that became read-only does not silence the fields after it', () => {
    const { win, sent } = loadPage();
    run(win);
    const $ = (id: string) => win.document.getElementById(id);
    $('text').focus();
    $('text').readOnly = true;
    $('button').focus();
    sent.splice(0);

    $('text').readOnly = false;
    $('text').focus();

    expect(sent).toEqual([textFocus(true)]);
  });

  it('the same field that gets the focus back with the window sends nothing', () => {
    const { win, sent } = loadPage();
    run(win);
    const field = win.document.getElementById('text');
    field.focus();
    sent.splice(0);

    field.dispatchEvent(new win.FocusEvent('focusout', { bubbles: true, composed: true }));
    field.dispatchEvent(new win.FocusEvent('focusin', { bubbles: true, composed: true }));

    expect(sent).toEqual([]);
  });

  it('sends only hello and textFocus, whatever the page does', () => {
    const { win, sent } = loadPage();
    run(win);

    for (const element of win.document.querySelectorAll('input, textarea, button')) {
      element.focus();
      element.click();
      element.dispatchEvent(new win.KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
    }
    win.document.dispatchEvent(new win.Event('visibilitychange'));
    win.dispatchEvent(new win.Event('beforeunload'));
    win.dispatchEvent(new win.Event('popstate'));

    expect([...new Set(sent.map((message) => message.type))].sort()).toEqual(['hello', 'textFocus']);
  });

  it('a frame of the page sends nothing', () => {
    const { win } = loadPage({ binding: false });
    const frame = win.document.querySelector('iframe').contentWindow;
    const sent: Sent[] = [];
    frame.__msBridge = (json: string) => sent.push(JSON.parse(json) as Sent);
    frame.document.body.innerHTML = '<input id="inner">';

    run(frame);
    frame.document.getElementById('inner').focus();

    expect(sent).toEqual([]);
  });

  it('waits for the binding and then sends the queue in order', () => {
    const { win } = loadPage({ binding: false });
    vi.useFakeTimers();
    // The bundle takes the timers of its own window, so the fake ones go there.
    win.setTimeout = setTimeout;
    win.clearTimeout = clearTimeout;
    run(win);
    win.document.getElementById('text').focus();

    const sent: Sent[] = [];
    win.__msBridge = (json: string) => sent.push(JSON.parse(json) as Sent);
    vi.advanceTimersByTime(100);

    expect(sent).toEqual([hello(), textFocus(true)]);
  });

  it('after a return from the back/forward cache it sends hello and the fact of the field again, a moment later', () => {
    const { win, sent } = loadPage();
    vi.useFakeTimers();
    // The bundle takes the timers of its own window, so the fake ones go there.
    win.setTimeout = setTimeout;
    run(win);
    win.document.getElementById('text').focus();
    sent.splice(0);

    win.dispatchEvent(new win.PageTransitionEvent('pagehide', { persisted: true }));
    expect(sent).toEqual([]);
    win.dispatchEvent(new win.PageTransitionEvent('pageshow', { persisted: false }));
    vi.advanceTimersByTime(1_000);
    expect(sent).toEqual([]);
    win.dispatchEvent(new win.PageTransitionEvent('pageshow', { persisted: true }));
    // A call at once would be lost: the host has not yet added the binding again.
    expect(sent).toEqual([]);
    vi.advanceTimersByTime(499);
    expect(sent).toEqual([]);
    vi.advanceTimersByTime(1);

    expect(sent).toEqual([hello(), textFocus(true)]);
  });

  it('a field that gets the focus during the wait after the back/forward cache is told again after it', () => {
    const { win, sent } = loadPage();
    vi.useFakeTimers();
    win.setTimeout = setTimeout;
    run(win);
    win.dispatchEvent(new win.PageTransitionEvent('pagehide', { persisted: true }));
    win.dispatchEvent(new win.PageTransitionEvent('pageshow', { persisted: true }));
    win.document.getElementById('text').focus();
    // In the browser this call is lost: the host has not yet added the binding again.
    sent.splice(0);

    vi.advanceTimersByTime(500);

    expect(sent).toEqual([hello(), textFocus(true)]);
  });

  it('a lost activation of the window is no lost field', () => {
    const { win, sent } = loadPage();
    run(win);
    const field = win.document.getElementById('text');
    field.focus();
    sent.splice(0);

    field.dispatchEvent(new win.FocusEvent('focusout', { bubbles: true, composed: true }));

    expect(sent).toEqual([]);
  });
});
