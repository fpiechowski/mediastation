// Steps of the L3 cases that are not the business of one screen (AD-19, ticket 4.9): the state of the ring, an `action` and a `back` like the
// host sends them, the clock of the page and the rest of its animations. The file is checked by `tsc -p tsconfig.edge.json` (see harness.ts). Every step waits for an
// event or for a state with an upper limit, never for a fixed time as the condition (DW-463).
import type { EdgeRun, PageMessage } from './harness';

const ANSWER_LIMIT_MS = 15_000;
const REST_LIMIT_MS = 15_000;

/** What `ringState` reads: the selectors are those of the driver, the names are the names of the case. */
export interface RingProbe {
  /** Selectors by name: `matches[name]` is true when the ringed element matches the selector. */
  selectors?: Record<string, string>;
  /**
   * The row of the ringed element: `container` is the closest ancestor that matches it, `item` the elements that count in that row.
   * `index` is the place of the ringed element among the items of the row in the order of the DOM, `rowIndex` the place of the row among the
   * containers of the document, `rowSize` the number of the items.
   */
  row?: { container: string; item: string };
  /** Selectors looked up inside the row of the ringed element: `rowWidths[name]` is the width of the first match, -1 for no match. */
  inRow?: Record<string, string>;
}

export interface RingState {
  /** The number of elements with an inline `box-shadow`: the ring of the focus (`focus.ts`) is an inline style on the element, with no new node. */
  count: number;
  /** Stays the same for the same element during the life of the document; -1 without a ring. */
  id: number;
  matches: Record<string, boolean>;
  width: number;
  height: number;
  left: number;
  right: number;
  top: number;
  bottom: number;
  centerX: number;
  innerWidth: number;
  innerHeight: number;
  scrollX: number;
  visibility: string;
  /** The `data-uia` of the ringed element, for a message of a failure; no case compares it with a literal of a snapshot. */
  dataUia: string;
  index: number;
  rowIndex: number;
  rowSize: number;
  rowWidths: Record<string, number>;
}

/** The ring is in the window: it has a box and lies between the left and the right edge. The vertical place is not checked, as in `isInView`. */
export function ringInWindow(ring: RingState): boolean {
  return ring.count === 1 && ring.width > 0 && ring.height > 0 && ring.left >= 0 && ring.right <= ring.innerWidth && ring.visibility !== 'hidden';
}

/** Reads the ring in the page: the only element with an inline `box-shadow`, with the place that the case compares. */
export async function ringState(run: EdgeRun, probe: RingProbe = {}): Promise<RingState> {
  const expression = `((probe) => {
    const rings = [...document.querySelectorAll('*')].filter((element) => element.style.getPropertyValue('box-shadow') !== '');
    const element = rings.length === 1 ? rings[0] : null;
    const box = element === null ? { width: 0, height: 0, left: 0, right: 0, top: 0, bottom: 0 } : element.getBoundingClientRect();
    const matches = {};
    for (const [name, selector] of Object.entries(probe.selectors || {})) matches[name] = element !== null && element.matches(selector);
    let index = -1;
    let rowIndex = -1;
    let rowSize = 0;
    const rowWidths = {};
    if (element !== null && probe.row) {
      const container = element.closest(probe.row.container);
      if (container !== null) {
        const items = [...container.querySelectorAll(probe.row.item)];
        index = items.indexOf(element);
        rowSize = items.length;
        rowIndex = [...document.querySelectorAll(probe.row.container)].indexOf(container);
        for (const [name, selector] of Object.entries(probe.inRow || {})) {
          const found = container.querySelector(selector);
          rowWidths[name] = found === null ? -1 : found.getBoundingClientRect().width;
        }
      }
    }
    if (element !== null && element.__l3Id === undefined) element.__l3Id = (window.__l3Seq = (window.__l3Seq || 0) + 1);
    return {
      count: rings.length,
      id: element === null ? -1 : element.__l3Id,
      matches,
      width: box.width,
      height: box.height,
      left: box.left,
      right: box.right,
      top: box.top,
      bottom: box.bottom,
      centerX: box.left + box.width / 2,
      innerWidth: window.innerWidth,
      innerHeight: window.innerHeight,
      scrollX: window.scrollX,
      visibility: element === null ? '' : getComputedStyle(element).visibility,
      dataUia: element === null ? '' : element.getAttribute('data-uia') || '',
      index,
      rowIndex,
      rowSize,
      rowWidths,
    };
  })(${JSON.stringify({ selectors: probe.selectors ?? {}, row: probe.row ?? null, inRow: probe.inRow ?? {} })})`;
  return (await run.cdp.evaluate(expression)) as RingState;
}

export interface ActionStep {
  /** The result of `deliver`: `handled` for a key that the page took. */
  result: unknown;
  /** The `target` of the `actionResult` with the id of the action; undefined when the page did not take the key. */
  target: string | undefined;
  id: string;
  /** The ring right after the answer (read with `probe`; an animation of the row may still run, see `waitAnimationsAtRest`). */
  ring: RingState;
}

/**
 * Sends the key like the host, waits for the `actionResult` with the same id and for the calls of the harness (the input of a key), then
 * reads the ring. A key that the page does not take (`deliver` is not `handled`) gets no `actionResult`, so the step returns at once and the
 * case fails on `result` and not on a time limit.
 */
export async function act(run: EdgeRun, key: string, probe: RingProbe = {}): Promise<ActionStep> {
  const { id, result } = await run.sendAction(key);
  let target: string | undefined;
  if (result === 'handled') {
    const answer = await run.waitMessage((message) => message.type === 'actionResult' && message.id === id, ANSWER_LIMIT_MS);
    target = answer.payload?.target;
  }
  await run.settle();
  return { result, target, id, ring: await ringState(run, probe) };
}

let backCount = 0;

/** The envelope `back` of the host (`{ v: 1, type: 'back', id, payload: null }`) and the `backResult` with the same id. */
export async function back(run: EdgeRun): Promise<{ result: unknown; handled: boolean | undefined; id: string }> {
  const id = `l3-b${++backCount}`;
  const result = await run.deliver({ v: 1, type: 'back', id, payload: null });
  const answer = await run.waitMessage((message) => message.type === 'backResult' && message.id === id, ANSWER_LIMIT_MS);
  await run.settle();
  return { result, handled: answer.payload?.handled, id };
}

/** The messages of the type `type` that the page has sent so far. */
export function messagesOf(run: EdgeRun, type: string): PageMessage[] {
  return run.messages.filter((message) => message.type === type);
}

/** The clock of the page (`performance.now()`) in ms. */
export async function pageClock(run: EdgeRun): Promise<number> {
  return (await run.cdp.evaluate('performance.now()')) as number;
}

/**
 * Stops the clock of the page and returns its value. From now on the clock stands until the next `advancePageClock`: a timer that the page
 * set before stands at its own term. A case that moves the clock by a target relative to this value does not depend on how late the page
 * started its timers on a slow machine.
 */
export async function holdPageClock(run: EdgeRun): Promise<number> {
  await run.cdp.send('Emulation.setVirtualTimePolicy', { policy: 'pause' });
  return pageClock(run);
}

/**
 * Moves the clock of the page to `untilMs` (a value of `performance.now()`) without waiting for the clock of the wall: the virtual time policy
 * `advance` with a budget, and the wait for `Emulation.virtualTimeBudgetExpired`. The timers of the page then run as if the time had passed;
 * after the budget the time of the page stands. A clock that is at `untilMs` or past it is an error: the case would assert on a moment that is gone.
 */
export async function advancePageClock(run: EdgeRun, untilMs: number): Promise<number> {
  const now = await pageClock(run);
  if (untilMs - now <= 0) throw await run.explain(new Error(`the page clock is at ${now} ms, past ${untilMs} ms`));
  // Rounded up: a gap under 1 ms is still a budget of 1 ms, never 0.
  const budget = Math.ceil(untilMs - now);
  let wake: (() => void) | null = null;
  let timer: ReturnType<typeof setTimeout> | undefined;
  // The listener goes before the command, so an event that comes at once is not lost. The client has no way to remove it: it ignores a late event.
  const expired = new Promise<void>((done, fail) => {
    wake = done;
    timer = setTimeout(() => fail(new Error(`Emulation.virtualTimeBudgetExpired did not come in ${ANSWER_LIMIT_MS} ms`)), ANSWER_LIMIT_MS);
    void run.cdp.closed.then(() => fail(new Error('the CDP socket closed before Emulation.virtualTimeBudgetExpired')));
  });
  expired.catch(() => {});
  run.cdp.on('Emulation.virtualTimeBudgetExpired', (_params: unknown, sessionId?: string) => {
    if (sessionId === undefined) (wake as (() => void) | null)?.();
  });
  await run.cdp.send('Emulation.setVirtualTimePolicy', { policy: 'advance', budget });
  try {
    await expired;
  } catch (error) {
    throw await run.explain(error);
  } finally {
    clearTimeout(timer);
  }
  return pageClock(run);
}

/**
 * Waits in the page until no animation or transition runs, then two frames. The wait is a promise of the page with an upper limit of the
 * page, so a case with no animation returns at once and a case with one returns at its end.
 */
export async function waitAnimationsAtRest(run: EdgeRun): Promise<void> {
  const reply = await run.cdp.send(
    'Runtime.evaluate',
    {
      expression: `(async () => {
        const frame = () => new Promise((done) => requestAnimationFrame(() => done()));
        const running = () => document.getAnimations().filter((animation) => animation.playState === 'running');
        const limit = new Promise((_done, fail) => setTimeout(() => fail(new Error('an animation still runs after ${REST_LIMIT_MS} ms')), ${REST_LIMIT_MS}));
        const rest = (async () => {
          for (let left = running(); left.length > 0; left = running()) await Promise.allSettled(left.map((animation) => animation.finished));
          await frame();
          await frame();
        })();
        await Promise.race([rest, limit]);
        return true;
      })()`,
      awaitPromise: true,
      returnByValue: true,
    },
    { timeoutMs: REST_LIMIT_MS + 5_000 },
  );
  if (reply.exceptionDetails) throw await run.explain(new Error(`waitAnimationsAtRest failed: ${reply.exceptionDetails.exception?.description?.slice(0, 200) ?? reply.exceptionDetails.text}`));
}
