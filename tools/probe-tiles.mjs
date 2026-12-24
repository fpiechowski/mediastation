// Ticket 1.3 (E01-REQ-16, AD-31): the CDP helper of tools/probe-tiles.ps1. One run does one action on the Edge that the probe started and
// prints one JSON line. It keeps no state: an interrupted probe leaves only Edge, and PowerShell knows it.
//
//   node tools/probe-tiles.mjs [--manual] --port <n> <action> [--page <marker>]
//
// The client is `Cdp` of `cdp.mjs` in the mode `account-manual` (no `Input.*`, no `Runtime.enable`, AD-19). The profile of the probe is new
// and empty, so no account is in it. It opens the `webSocketDebuggerUrl` of a page, as the product does.
//
// The line holds no title, no address and no path: a page is its marker (start, second, new-tab, new-window, blank, edge, other), and an
// error text of CDP stays only when it can hold none of them. The target id of CDP is passed on; the probe turns it into `<target-n>`.
//
// An action that found no page to work on says `noPage: true`: no command went to Edge, so the probe measured nothing.
// `noAnswer: true` says that the command went out and Edge never answered it (`cdp timeout: ...`, `cdp closed`): that is no fact either.
//
// Exit code: 0 the action gave a result (also `ok: false` with an error of CDP), 1 no connection or bad arguments, 2 refused outside
// tools/live-run.ps1 without --manual (AD-21).
import { realpathSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { Cdp, selectPageTarget } from './cdp.mjs';
import { runnerRefusal } from './netflix-probe-common.mjs';

export const PAGE_FILE = 'probe-tiles.html';
const PAGE_URL = pathToFileURL(join(dirname(fileURLToPath(import.meta.url)), 'fixtures', PAGE_FILE)).href;
export const DOCUMENTS = Object.freeze(['start', 'second', 'new-tab', 'new-window']);
export const ACTIONS = Object.freeze(['targets', 'open-start', 'go-second', 'back', 'open-tab', 'open-window', 'bounds', 'close']);
const CALL_TIMEOUT_MS = 5000;

export const pageUrl = (name) => `${PAGE_URL}?p=${name}`;

export function pageMarker(url) {
  if (url === 'about:blank') return 'blank';
  if (typeof url !== 'string') return 'other';
  if (url.startsWith('edge://')) return 'edge';
  try {
    const parsed = new URL(url);
    const name = parsed.searchParams.get('p');
    if (parsed.protocol === 'file:' && parsed.pathname.endsWith(`/${PAGE_FILE}`) && DOCUMENTS.includes(name)) return name;
  } catch {
    // Not a URL.
  }
  return 'other';
}

// An error text stays when it has no character of a path or an address; else only its length.
export function safeText(text) {
  const value = String(text ?? '');
  return /^[A-Za-z0-9 .,:;'"()_<>=-]{0,200}$/.test(value) && !/file:|https?:/i.test(value) ? value : `<other:len=${value.length}>`;
}

export function parseArguments(argv) {
  const options = { port: 0, action: '', page: '' };
  for (let i = 0; i < argv.length; i++) {
    const argument = argv[i];
    if (argument === '--manual') continue;
    if (argument === '--port') options.port = Number(argv[++i]);
    else if (argument === '--page') options.page = argv[++i] ?? '';
    else if (options.action === '' && ACTIONS.includes(argument)) options.action = argument;
    else throw new Error('bad arguments');
  }
  if (options.action === '' || !Number.isInteger(options.port) || options.port < 1 || options.port > 65535) throw new Error('bad arguments');
  if ((options.action === 'bounds' || options.action === 'close') && !DOCUMENTS.includes(options.page)) throw new Error('bad arguments');
  return options;
}

class NoConnection extends Error {}

async function listTargets(port) {
  try {
    const answer = await fetch(`http://127.0.0.1:${port}/json/list`, { signal: AbortSignal.timeout(CALL_TIMEOUT_MS) });
    const list = await answer.json();
    if (!Array.isArray(list)) throw new Error('no list');
    return list;
  } catch {
    throw new NoConnection('no connection');
  }
}

const findPage = (list, ...markers) => {
  for (const marker of markers) {
    const found = list.find((target) => target?.type === 'page' && pageMarker(target.url) === marker);
    if (found) return found;
  }
  return null;
};

async function withPage(target, run) {
  let cdp;
  try {
    cdp = await Cdp.open(target.webSocketDebuggerUrl, 'account-manual', {}, { timeoutMs: CALL_TIMEOUT_MS });
  } catch {
    throw new NoConnection('no connection');
  }
  try {
    return await run((method, params = {}) => cdp.send(method, params, { timeoutMs: CALL_TIMEOUT_MS }));
  } finally {
    cdp.close();
  }
}

const readBounds = (bounds) => ({
  windowState: safeText(bounds?.windowState),
  left: Number(bounds?.left),
  top: Number(bounds?.top),
  width: Number(bounds?.width),
  height: Number(bounds?.height),
});

const readHistory = (history) => ({
  count: history.entries.length,
  index: Number(history.currentIndex),
  entries: history.entries.map((entry) => pageMarker(entry.url)),
});

// Every target; for a page also its window, its bounds and its history. A page that does not answer keeps its error.
async function describeTargets(list) {
  // The pages side by side: one page that hangs must not use up the time limit that the probe gives this helper.
  return Promise.all(list.map(async (target) => {
    const record = { targetId: String(target.id), type: safeText(target.type), page: pageMarker(target.url) };
    if (target.type !== 'page') return record;
    try {
      await withPage(target, async (send) => {
        try {
          const found = await send('Browser.getWindowForTarget', { targetId: target.id });
          record.windowId = Number(found.windowId);
          record.bounds = readBounds(found.bounds);
        } catch (error) {
          record.windowError = safeText(error.message);
        }
        try {
          record.history = readHistory(await send('Page.getNavigationHistory'));
        } catch (error) {
          record.historyError = safeText(error.message);
        }
      });
    } catch (error) {
      record.windowError = safeText(error.message);
    }
    return record;
  }));
}

// `window.open` with a user gesture, as a click of the user on a link of the page.
const openExpression = (marker, features) => `window.open(${JSON.stringify(pageUrl(marker))}, '_blank'${features ? `, ${JSON.stringify(features)}` : ''}) !== null`;

async function evaluate(send, expression) {
  const reply = await send('Runtime.evaluate', { expression, userGesture: true, returnByValue: true });
  if (reply.exceptionDetails) throw new Error(reply.exceptionDetails.text ?? 'evaluate failed');
  return reply.result?.value;
}

// The page of each action. `back` works on `second` only: from `start` it would leave the test page. `open-tab` and `open-window` open
// from the document `start`; when the way back failed, `second` is that page.
function targetOf(list, action, page) {
  switch (action) {
    case 'open-start': {
      try {
        return selectPageTarget(list);
      } catch {
        return null;
      }
    }
    case 'go-second':
      return findPage(list, 'start');
    case 'back':
      return findPage(list, 'second');
    case 'open-tab':
    case 'open-window':
      return findPage(list, 'start', 'second');
    default:
      return findPage(list, page);
  }
}

async function act(send, action, target) {
  switch (action) {
    case 'open-start': {
      const reply = await send('Page.navigate', { url: pageUrl('start') });
      return reply.errorText ? { ok: false, error: safeText(reply.errorText) } : {};
    }
    case 'go-second':
      await evaluate(send, `location.assign(${JSON.stringify(pageUrl('second'))})`);
      return {};
    case 'back': {
      const history = await send('Page.getNavigationHistory');
      const before = readHistory(history);
      if (history.currentIndex < 1) return { before, atFirstPage: true };
      await send('Page.navigateToHistoryEntry', { entryId: history.entries[history.currentIndex - 1].id });
      return { before, atFirstPage: false };
    }
    case 'open-tab':
      return { returnedWindow: (await evaluate(send, openExpression('new-tab'))) === true };
    case 'open-window':
      return { returnedWindow: (await evaluate(send, openExpression('new-window', 'popup,width=800,height=600'))) === true };
    case 'bounds': {
      const found = await send('Browser.getWindowForTarget', { targetId: target.id });
      await send('Browser.setWindowBounds', { windowId: found.windowId, bounds: { windowState: 'fullscreen' } });
      return {};
    }
    default:
      try {
        await send('Page.close');
      } catch (error) {
        // The page can close its socket before the answer arrives.
        if (error.message !== 'cdp closed') throw error;
      }
      return {};
  }
}

// One action. Returns the exit code and the object of the line.
export async function runAction({ port, action, page = '' }) {
  try {
    const list = await listTargets(port);
    if (action === 'targets') return { code: 0, output: { action, ok: true, targets: await describeTargets(list) } };
    const target = targetOf(list, action, page);
    if (!target) return { code: 0, output: { action, ok: false, noPage: true, error: 'no page for this action' } };
    const facts = await withPage(target, async (send) => {
      try {
        return await act(send, action, target);
      } catch (error) {
        const noAnswer = /^cdp (timeout|closed)/.test(error.message);
        return { ok: false, ...(noAnswer && { noAnswer }), error: safeText(error.message) };
      }
    });
    return { code: 0, output: { action, ok: true, ...facts } };
  } catch (error) {
    if (!(error instanceof NoConnection)) return { code: 1, output: { action, ok: false, error: safeText(error.message) } };
    return { code: 1, output: { action, ok: false, error: 'no connection' } };
  }
}

export async function main(argv, env = process.env) {
  const refusal = runnerRefusal({ env, argv });
  if (refusal) return { code: 2, output: { ok: false, error: refusal } };
  let options;
  try {
    options = parseArguments(argv);
  } catch (error) {
    return { code: 1, output: { ok: false, error: safeText(error.message) } };
  }
  return runAction(options);
}

if (process.argv[1] && realpathSync(process.argv[1]) === realpathSync(fileURLToPath(import.meta.url))) {
  const { code, output } = await main(process.argv.slice(2));
  console.log(JSON.stringify(output));
  process.exitCode = code;
}
