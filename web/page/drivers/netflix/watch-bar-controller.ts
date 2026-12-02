// The control bar of the Netflix player on `watch` (EXPERIENCE W1, W5, W7, W10, W11; AD-6 "Pasek kontrolek na `watch`", tickets 13.6–13.8): showing it,
// holding it, the ring on its two levels (the timeline above the row of buttons), the keys on that ring and hiding it, with the state they share. The
// bar sends untrusted pointer events and clicks only; the timeline keys are the trusted player keys of the driver (AD-1: no new trusted key), which the
// driver hands in as `player`. The ring is the state of the bar: the bar "has a ring" when the PageRuntime ring stands on a shown button of the row
// or on the timeline (AD-6, "Stan to ring"). The bar also remembers the control used last for the title on the screen (W1, 13.9): the memory lives in this module, so a
// reload of the page drops it, it is never written anywhere and never logged (AD-13). It imports `watch-dom.ts` and the panel controller, never `driver.ts`.
import type { PageAction } from '../../../contracts/generated/page-action';
import type { FocusEngine } from '../../runtime/focus';
import { dispatchMouse, PLAYER, shownOnWatch, WATCH_VIEW, withoutScroll, type ActionTarget } from './watch-dom';
import { openPanel, openPanelFromBar } from './watch-panel-controller';

// The row of buttons with a ring in the order of W10, from the left. Without a ring stay `control-nav-back`, `control-flag` and
// `control-fullscreen-enter`. Netflix changes the `data-uia` of play/pause on a click, so the slot is a kind, not an id.
const SLOTS = [
  { slot: 'play-pause', selector: '[data-uia^="control-play-pause-"]' },
  { slot: 'back10', selector: '[data-uia="control-back10"]' },
  { slot: 'forward10', selector: '[data-uia="control-forward10"]' },
  { slot: 'volume', selector: '[data-uia^="control-volume-"]' },
  { slot: 'next', selector: '[data-uia="control-next"]' },
  { slot: 'episodes', selector: '[data-uia="control-episodes"]' },
  { slot: 'audio-subtitle', selector: '[data-uia="control-audio-subtitle"]' },
  { slot: 'speed', selector: '[data-uia="control-speed"]' },
] as const;
export type BarSlot = (typeof SLOTS)[number]['slot'];
// The timeline above the row (W1, W11): the second level of the bar, never a button of the row.
const TIMELINE = '[data-uia="timeline"]';
type Ring = { element: HTMLElement; slot: BarSlot | 'timeline' };
/** The keys of the player the timeline takes (AD-6 "Oś czasu"): the driver sends them through the one way the keys of `watch` go. */
export type PlayerKey = (key: 'ok' | 'left' | 'right') => ActionTarget;

// The move that wakes the bar: no `over`, `enter` or leave events, so it opens and closes no panel (AD-6, "Pokazanie i trzymanie").
const WAKE_EVENTS = ['pointermove', 'mousemove'];
// A few pixels around the middle of the player: the same point a second time did not wake the bar (measurement 13.1).
const NUDGE = [
  [-3, 0],
  [3, 0],
  [0, -3],
  [0, 3],
] as const;
// A move from the tick once the last one is this old; the tick runs every 250 ms, so the gap stays at most 1 s (Netflix hides the bar 2.5 s after a move).
export const BAR_NUDGE_MS = 750;
// The last move goes at most this long after the last key, and ↓ waits this long for the buttons: with the 2.5 s of Netflix the bar is gone about
// 5 s after the last key (W11).
export const BAR_HOLD_MS = 2500;
// The ring leaves at the latest this long after the last key, also while Netflix still shows the bar: then it is a bar Netflix shows (W1, W11).
export const BAR_RING_MS = 6000;

// The element the driver put the ring on (a button of the row or the timeline), and its slot: after a redraw (play/pause) the ring comes back to the button of the same slot (W10).
let ring: Ring | null = null;
// The button of the row the ring left for the timeline (↑): ↓ brings the ring back to it (D1).
let rowSlot: BarSlot = 'play-pause';
// The control used last and the key of its title (13.9, W1): OK on a button of the row that did something, ←/→ and OK on the timeline. ↓ puts the ring there
// for the same title; another title, leaving `watch` and a new document forget it. Hiding the bar, Back and an overlay do not.
let memory: { title: string; slot: BarSlot | 'timeline' } | null = null;
// ↓ sent the move, and the buttons are not in the DOM yet: the first tick (or key) with the button shown puts the ring on it. Past `until` it lapses.
// `fallback`: the slot comes from the memory, so a bar that shows buttons but not that control puts the ring on play/pause instead (D3).
let pending: { slot: BarSlot | 'timeline'; until: number; fallback: boolean } | null = null;
// The time of the last key on the bar and of the last move, and the count of moves (it picks the point of the next one).
let keyAt = 0;
let nudgedAt = 0;
let nudges = 0;

/** Shown buttons of the row, in the order of W10 (`shownOnWatch`: Netflix keeps the hidden ones in the DOM with `visibility: hidden`). */
function rowButtons(document: Document, focus: FocusEngine): Array<{ slot: BarSlot; element: HTMLElement }> {
  const view = document.querySelector(WATCH_VIEW);
  if (view === null) return [];
  const row: Array<{ slot: BarSlot; element: HTMLElement }> = [];
  for (const { slot, selector } of SLOTS) {
    const element = Array.from(view.querySelectorAll<HTMLElement>(selector)).find((candidate) => shownOnWatch(document, focus, candidate));
    if (element !== undefined) row.push({ slot, element });
  }
  return row;
}

/** The timeline when the bar shows it (Netflix keeps it in the DOM with `visibility: hidden` like the buttons). */
function timelineShown(document: Document, focus: FocusEngine): HTMLElement | null {
  const view = document.querySelector(WATCH_VIEW);
  if (view === null) return null;
  return Array.from(view.querySelectorAll<HTMLElement>(TIMELINE)).find((candidate) => shownOnWatch(document, focus, candidate)) ?? null;
}

/** Without the scroll of the player (W9): `set` scrolls to the middle, and that moved the whole player (measurement). The outer ring of the whole `timeline` too. */
function ringOn(focus: FocusEngine, element: HTMLElement, slot: BarSlot | 'timeline'): void {
  withoutScroll([element], () => focus.set(element));
  ring = { element, slot };
}

function nudge(document: Document): void {
  const player = document.querySelector<HTMLElement>(`${WATCH_VIEW} ${PLAYER}`);
  if (player === null) return;
  const [dx, dy] = NUDGE[nudges++ % NUDGE.length]!;
  dispatchMouse(player, WAKE_EVENTS, { dx, dy });
  nudgedAt = Date.now();
}

/** The ring leaves only from a button this driver ringed; a ring placed elsewhere since then (an overlay, a panel) stays. */
function dropRing(focus: FocusEngine): void {
  if (ring === null) return;
  const ringed = focus.current();
  // `current` is `null` for a button that left the DOM, and the engine still holds its styles until `set(null)`.
  if (ringed === null || ringed === ring.element) focus.set(null);
  ring = null;
}

/**
 * The button of the row the ring stands on, or `null` when the bar has no ring. A button that left the DOM (play/pause redrawn under a new
 * `data-uia`) gets the ring back on the button of its slot; a ring that left the row, or a button Netflix hid, ends the bar (W7).
 */
function liveRing(document: Document, focus: FocusEngine): Ring | null {
  if (ring === null) return null;
  if (ring.element.isConnected) {
    if (focus.current() === ring.element && shownOnWatch(document, focus, ring.element)) return ring;
    dropRing(focus);
    return null;
  }
  // The timeline redrawn (W7): the ring goes to the new one in the same tick; a bar with no timeline has no ring.
  const same = ring.slot === 'timeline' ? timelineShown(document, focus) : rowButtons(document, focus).find((button) => button.slot === ring!.slot)?.element;
  if (same === undefined || same === null) {
    dropRing(focus);
    return null;
  }
  ringOn(focus, same, ring.slot);
  return ring;
}

/** The bar has a ring (W1). Without a ring the bar Netflix shows by itself leaves the keys as they are. */
export function barHasRing(document: Document, focus: FocusEngine): boolean {
  return liveRing(document, focus) !== null;
}

/** ↓ sent the move and waits for the buttons (a key in that time belongs to the bar). */
export function barPending(): boolean {
  return pending !== null;
}

/**
 * The control ↓ puts the ring on for the title `title` (W1, D3): the one used last, and play/pause without it. Another title forgets the memory.
 * A `null` key (no player model) has no memory.
 */
export function rememberedSlot(title: string | null): BarSlot | 'timeline' {
  // No key (the model is missing for a moment) neither uses nor erases the memory: the same title may come back.
  if (title === null) return 'play-pause';
  if (memory !== null && memory.title !== title) memory = null;
  return memory?.slot ?? 'play-pause';
}

/** The control of `wanted` on the bar as it is shown now, or `null` while the bar shows nothing to ring (the caller waits). */
function barTarget(document: Document, focus: FocusEngine, wanted: BarSlot | 'timeline', fallback: boolean): Ring | null {
  const row = rowButtons(document, focus);
  const timeline = wanted === 'timeline' ? timelineShown(document, focus) : null;
  if (timeline !== null) return { element: timeline, slot: 'timeline' };
  const button = wanted === 'timeline' ? undefined : row.find((candidate) => candidate.slot === wanted);
  if (button !== undefined) return button;
  // D3: the bar shows buttons but not the remembered control: play/pause, and without it the first button.
  if (!fallback) return null;
  return row.find((candidate) => candidate.slot === 'play-pause') ?? row[0] ?? null;
}

/**
 * ↓ (W1) and Back in a panel (W5): the move wakes the bar, and the ring goes on the control of `slot` at once when it is shown, otherwise in
 * the first tick or key that finds it shown. `fallback` (↓ with a memory only, D3) lets another button take the ring when the bar shows the buttons
 * but not `slot`. The count for hiding starts again (W11).
 */
export function showBar(document: Document, focus: FocusEngine, slot: BarSlot | 'timeline' = 'play-pause', fallback = false): ActionTarget {
  keyAt = Date.now();
  nudge(document);
  // ↓ from the timeline of the memory goes to play/pause (D1: the row slot is the default again).
  rowSlot = 'play-pause';
  const target = barTarget(document, focus, slot, fallback);
  if (target === null) {
    pending = { slot, until: keyAt + BAR_HOLD_MS, fallback };
    return 'ring';
  }
  pending = null;
  ringOn(focus, target.element, target.slot);
  return 'ring';
}

/**
 * A key while the bar has a ring or waits for its buttons (W1, W10, W11). On the row: ←/→ walk it without wrapping, OK clicks the button (the
 * panels open through `openPanelFromBar`), ↑ puts the ring on the timeline, ↓ does nothing. On the timeline: ←/→ and OK are the player keys (`player`,
 * AD-6 "Oś czasu"; ←/→ also with `repeat`, one key per action), ↑ does nothing and ↓ brings the ring back to the button it left. ↑ and ↓ do nothing with
 * `repeat`. Every key but a repeat sends the move at once; every key starts the count for hiding again.
 */
export function barAction(
  key: PageAction['key'],
  repeat: boolean,
  document: Document,
  focus: FocusEngine,
  player: PlayerKey,
  title: string | null,
): ActionTarget {
  const current = liveRing(document, focus);
  if (current === null) {
    if (pending === null) return 'none';
    // The buttons were not shown yet when ↓ came: the key places the ring where ↓ wanted it, when they are shown now.
    const wanted = barTarget(document, focus, pending.slot, pending.fallback);
    keyAt = Date.now();
    nudge(document);
    if (wanted === null) return 'none';
    pending = null;
    ringOn(focus, wanted.element, wanted.slot);
    return 'ring';
  }
  keyAt = Date.now();
  // A held key repeats at the speed of the remote; the tick holds the bar every 750 ms, so a repeat only starts the count again.
  if (!repeat) nudge(document);
  if (current.slot === 'timeline') return timelineKey(key, repeat, document, focus, player, title);
  if (key === 'up') {
    // The ring goes up once per press, never along with a held key (W11), and only to a timeline the bar shows.
    const timeline = repeat ? null : timelineShown(document, focus);
    if (timeline === null) return 'none';
    rowSlot = current.slot;
    ringOn(focus, timeline, 'timeline');
    return 'ring';
  }
  if (key === 'down') return 'none';
  if (key === 'left' || key === 'right') {
    if (repeat) return 'none';
    const row = rowButtons(document, focus);
    const index = row.findIndex((button) => button.element === current.element);
    const next = index < 0 ? undefined : row[index + (key === 'right' ? 1 : -1)];
    if (next === undefined) return 'none';
    ringOn(focus, next.element, next.slot);
    return 'ring';
  }
  // OK is a click (W1), except on the volume, where a click toggles the mute (W3). The seek buttons (−10 s, +10 s) are an untrusted click too: the ring
  // stays on the button, and Netflix does the seek. The buttons of the panels open their panels (13.6–13.8), each its own way (`openPanelFromBar`).
  if (current.slot === 'play-pause' || current.slot === 'back10' || current.slot === 'forward10' || current.slot === 'next') {
    current.element.click();
    remember(title, current.slot);
    return 'player';
  }
  const target = openPanelFromBar(document, focus, current.slot);
  // A button that did something is a use (D1); an opening that gave `none` is not.
  if (target === 'panel' || target === 'player') remember(title, current.slot);
  // The ring moved into the panel: it is not the ring of the bar any more (the panel closes through Back, and Back brings the bar again).
  if (openPanel(document) !== null) clearState();
  return target;
}

/** The use of a control (D1): the memory of the title, never written anywhere. A `null` key writes nothing and erases nothing. */
function remember(title: string | null, slot: BarSlot | 'timeline'): void {
  if (title !== null) memory = { title, slot };
}

/** The keys on the timeline (W11, AD-6 "Oś czasu"): the player keys for ←/→ and OK, and ↓ back to the row. */
function timelineKey(
  key: PageAction['key'],
  repeat: boolean,
  document: Document,
  focus: FocusEngine,
  player: PlayerKey,
  title: string | null,
): ActionTarget {
  if (key === 'left' || key === 'right' || key === 'ok') {
    const target = player(key);
    // The player keys on the timeline are a use of it (D1); a key the player did not take is not.
    if (target === 'player') remember(title, 'timeline');
    return target;
  }
  if (key === 'up' || repeat) return 'none';
  // ↓: the button the ring left, and when that one is gone play/pause, and without it the first button of the row.
  const row = rowButtons(document, focus);
  const back = row.find((button) => button.slot === rowSlot) ?? row.find((button) => button.slot === 'play-pause') ?? row[0];
  if (back === undefined) return 'none';
  ringOn(focus, back.element, back.slot);
  return 'ring';
}

/**
 * W7: Netflix closed a panel that had the ring, so the ring goes on the button of that panel when the bar shows it, and the count for hiding
 * starts again (as after Back, W5). Without the button on the screen the bar is gone and the ring with it: `false`.
 */
export function ringBarButton(document: Document, focus: FocusEngine, slot: BarSlot): boolean {
  const button = rowButtons(document, focus).find((candidate) => candidate.slot === slot);
  if (button === undefined) return false;
  keyAt = Date.now();
  nudge(document);
  pending = null;
  ringOn(focus, button.element, button.slot);
  return true;
}

/**
 * The tick (W1, W7, W11): puts the ring on the button ↓ waited for, follows a redraw, drops the ring that left the row or reached 6 s without a
 * key, and holds the bar with a move every 750 ms until 2.5 s after the last key. An open panel holds the bar for as long as it is open (W11).
 */
export function syncBar(document: Document, focus: FocusEngine): void {
  const now = Date.now();
  // W6, W11: a panel opened from the bar took the ring, and the bar state is its own no more; the bar stays while the panel is open, so the panel
  // is not left with no controls behind it.
  if (openPanel(document) !== null) {
    clearState();
    if (now - nudgedAt >= BAR_NUDGE_MS) nudge(document);
    return;
  }
  if (ring === null && pending === null) return;
  if (pending !== null) {
    if (now >= pending.until) pending = null;
    else {
      const wanted = barTarget(document, focus, pending.slot, pending.fallback);
      if (wanted !== null) {
        pending = null;
        ringOn(focus, wanted.element, wanted.slot);
      }
    }
  }
  if (liveRing(document, focus) !== null && now - keyAt >= BAR_RING_MS) {
    dropBar(focus);
    return;
  }
  if (ring === null && pending === null) return;
  if (now - keyAt <= BAR_HOLD_MS && now - nudgedAt >= BAR_NUDGE_MS) nudge(document);
}

function clearState(): void {
  ring = null;
  pending = null;
  rowSlot = 'play-pause';
}

/** Back on the bar (W5), an overlay (W6) and the end of the 6 s: the ring leaves, the moves stop, and the bar Netflix still shows goes away by itself. */
export function dropBar(focus: FocusEngine): void {
  dropRing(focus);
  pending = null;
}

/** Leaving `watch`: no ring, wait, count or memory of a control survives it. */
export function resetBar(focus: FocusEngine): void {
  dropBar(focus);
  memory = null;
  keyAt = 0;
  nudgedAt = 0;
  nudges = 0;
  rowSlot = 'play-pause';
}
