// The audio and subtitle panel of the Netflix player on `watch` (EXPERIENCE W1–W10, ticket 12.9): opening, ring, keys, closing and the tick,
// with the state they share. Page events only, an inset ring through `focus.set` (AD-6). It imports `watch-dom.ts` and never `driver.ts`.
import type { PageAction } from '../../../contracts/generated/page-action';
import type { FocusEngine } from '../../runtime/focus';
import { overlayButtons, PANEL, WATCH_VIEW, withoutScroll, type ActionTarget } from './watch-dom';

// Audio and subtitle panel (EXPERIENCE W1–W10, measurement of ticket 12.9): its button opens it on an untrusted `click()`, leave events on it
// close it, and Netflix takes the controls out of the DOM when idle, so an untrusted move on the player brings the button back first.
const PANEL_BUTTON = '[data-uia="control-audio-subtitle"]';
const PLAYER = '[data-uia="player"]';
const CONTROL = '[data-uia^="control-"]';
const PANEL_ITEM = 'li[data-uia^="audio-item-"], li[data-uia^="subtitle-item-"]';
// Columns in document order; the ring opens on subtitles, the ones changed most often (W1).
const PANEL_COLUMNS = ['audio', 'subtitle'] as const;
type PanelColumn = (typeof PANEL_COLUMNS)[number];
// How long ↓ waits for the button after the wake, and then for the panel after the click (measured: 1.5 s each).
export const PANEL_WAIT_MS = 2000;
// How long a given-up opening (`panelDismiss`) still closes the panel Netflix draws for it: the draw after the click was measured at 1.5 s, and
// the 12.9 test draws it 3 s after `pause`. The clock stops while the page is hidden and starts the full 5000 ms again each time the page is
// shown, as a hidden window draws only after it is shown again (review of 12.9, adv 2); a panel the mouse opens after that is the user's own.
export const PANEL_DISMISS_MS = 5000;
const WAKE_EVENTS = ['pointermove', 'mousemove'];
const LEAVE_EVENTS = ['pointerout', 'pointerleave', 'mouseout', 'mouseleave'];

// Opening asked by ↓ and not finished: before `clicked` the controls are waking up, after it the panel is due. Past `until` it lapses.
let panelOpening: { clicked: boolean; until: number } | null = null;
// The panel this driver asked to close: while it is in the DOM it does not count as open, with no deadline, so neither a key nor the tick rings
// it again. Past `until` with the page visible the tick repeats the leave events once (`retried`); from then on a panel still in the DOM is a
// failed close: keys and Back act as outside the panel, and only ↓ takes it back (W5, W8).
let panelClosing: { panel: HTMLElement; until: number; retried: boolean } | null = null;
// Panel item the driver put the ring on, and its column: after a redraw (OK) the ring comes back to that column's selection.
let panelRing: { item: HTMLElement; column: PanelColumn } | null = null;
// Set when a clicked opening is given up (`pause`, W8, or another key): the next panel Netflix draws is closed by the tick, without a ring.
// It lapses `PANEL_DISMISS_MS` of visible page after it was set: `until` is `null` while the page is hidden, and the full time starts again
// when it is shown. The next ↓ and leaving `watch` clear it too.
let panelDismiss: { until: number | null } | null = null;
// The `visibilitychange` listener of this document is in place: a hidden window may not tick, so the dismiss clock stops on the event too.
let watchingVisibility = false;

/** The open audio and subtitle panel of the player, or `null`; a panel this driver is closing does not count while it is in the DOM (`panelClosing`). */
export function openPanel(document: Document): HTMLElement | null {
  const panel = document.querySelector<HTMLElement>(`${WATCH_VIEW} ${PANEL}`);
  if (panel === null || panel === panelClosing?.panel) return null;
  return panel;
}

function pageHidden(document: Document): boolean {
  return document.visibilityState === 'hidden';
}

/**
 * A panel still in the DOM once the one repeat of the leave events went: Netflix did not close it in `PANEL_WAIT_MS` (W5, W8), so only ↓ takes
 * it back, and the window where ↓ does nothing stays the 2 s of 12.9.
 */
function failedClose(): HTMLElement | null {
  if (panelClosing === null || !panelClosing.retried || !panelClosing.panel.isConnected) return null;
  return panelClosing.panel;
}

/** Runs the dismiss deadline on visible time only (`PANEL_DISMISS_MS`): hidden it has none, shown again it starts in full, and past it the dismiss lapses. */
function runDismissClock(document: Document): void {
  if (panelDismiss === null) return;
  if (pageHidden(document)) panelDismiss.until = null;
  else if (panelDismiss.until === null) panelDismiss.until = Date.now() + PANEL_DISMISS_MS;
  else if (Date.now() >= panelDismiss.until) panelDismiss = null;
}

/** Once per document: the clock stops when the window hides, even if no tick runs while it is hidden. */
function watchVisibility(document: Document): void {
  if (watchingVisibility) return;
  watchingVisibility = true;
  document.addEventListener('visibilitychange', () => runDismissClock(document));
}

function columnOf(item: HTMLElement): PanelColumn {
  return item.getAttribute('data-uia')!.startsWith('audio-item-') ? 'audio' : 'subtitle';
}

function columnItems(panel: HTMLElement, column: PanelColumn): HTMLElement[] {
  return Array.from(panel.querySelectorAll<HTMLElement>(`li[data-uia^="${column}-item-"]`));
}

/** Where the ring lands in a column: its current selection, and without one its first item. */
function columnHome(panel: HTMLElement, column: PanelColumn): HTMLElement | null {
  return panel.querySelector<HTMLElement>(`li[data-uia^="${column}-item-selected-"]`) ?? columnItems(panel, column)[0] ?? null;
}

/** Where the ring lands in a freshly opened panel: the subtitles (W1), and in a panel without them the audio. */
function panelHome(panel: HTMLElement): HTMLElement | null {
  return columnHome(panel, 'subtitle') ?? columnHome(panel, 'audio');
}

/**
 * Inset ring (W9): the list clips an outer ring. `set` must not scroll the document or the video, so only the item's own list scrolls, by the
 * difference of the rectangles, until the whole item is in view.
 */
function ringPanelItem(focus: FocusEngine, item: HTMLElement): void {
  withoutScroll([item], () => focus.set(item, undefined, 'inset'));
  panelRing = { item, column: columnOf(item) };
  const list = item.closest('ul');
  if (list === null) return;
  const box = list.getBoundingClientRect();
  const rect = item.getBoundingClientRect();
  if (rect.top < box.top) list.scrollTop -= box.top - rect.top;
  else if (rect.bottom > box.bottom) list.scrollTop += rect.bottom - box.bottom;
}

/** The ring leaves the panel only from an item this driver ringed; a ring placed elsewhere since then stays. */
export function dropPanelRing(focus: FocusEngine): void {
  const ringed = focus.current();
  // `current` is `null` for an item that left the DOM with the panel, and the engine still holds its styles until `set(null)`.
  if (panelRing !== null && (ringed === null || ringed === panelRing.item)) focus.set(null);
  panelRing = null;
}

/** Untrusted mouse events at the middle of `element`, as the measurement sent them (`enter`/`leave` do not bubble). */
function dispatchMouse(element: HTMLElement, types: readonly string[]): void {
  const view = element.ownerDocument.defaultView;
  if (view === null) return;
  const { left, top, width, height } = element.getBoundingClientRect();
  // Without `view`: React finds the window from the target, and jsdom rejects a window of another realm.
  const at = { clientX: Math.round(left + width / 2), clientY: Math.round(top + height / 2), cancelable: true, composed: true };
  // jsdom may lack `PointerEvent`: a mouse event of the same type is the fallback.
  const Pointer = (view as { PointerEvent?: typeof PointerEvent }).PointerEvent;
  for (const type of types) {
    const bubbles = !type.endsWith('enter') && !type.endsWith('leave');
    const event = type.startsWith('pointer') && Pointer !== undefined ? new Pointer(type, { ...at, bubbles, pointerType: 'mouse', isPrimary: true }) : new view.MouseEvent(type, { ...at, bubbles });
    element.dispatchEvent(event);
  }
}

/** After the panel closes Netflix leaves the DOM focus on `body` (measurement), so it goes back to the player without a scroll. */
function restorePlayerFocus(document: Document): void {
  const active = document.activeElement;
  if (active !== null && active !== document.body && active.isConnected) return;
  document.querySelector<HTMLElement>(`${WATCH_VIEW} ${PLAYER}`)?.focus({ preventScroll: true });
}

/**
 * Closes the panel as the mouse leaving it does (W5, W6, W8): the ring leaves with it, and the closing panel no longer counts as open. The DOM
 * focus leaves the panel at once, so a trusted key in the second Netflix takes to remove it reaches the player, not the panel.
 */
export function closePanel(document: Document, focus: FocusEngine, panel: HTMLElement): void {
  panelOpening = null;
  panelClosing = { panel, until: Date.now() + PANEL_WAIT_MS, retried: false };
  dispatchMouse(panel, LEAVE_EVENTS);
  dropPanelRing(focus);
  const active = document.activeElement;
  if (active !== null && panel.contains(active)) document.querySelector<HTMLElement>(`${WATCH_VIEW} ${PLAYER}`)?.focus({ preventScroll: true });
  else restorePlayerFocus(document);
}

/**
 * An open panel always has the ring on one of its items (table of contexts, W9), also one drawn after its opening lapsed: after a redraw (OK)
 * it comes back to that column's selection, otherwise it lands on the subtitle selection. The opening is then done.
 */
function ringPanel(focus: FocusEngine, panel: HTMLElement): void {
  panelOpening = null;
  const ringed = focus.current();
  if (ringed !== null && panel.contains(ringed)) return;
  const lost = panelRing !== null && !panelRing.item.isConnected ? panelRing.column : null;
  const home = (lost === null ? null : columnHome(panel, lost)) ?? panelHome(panel);
  if (home !== null) ringPanelItem(focus, home);
}

/** A clicked opening given up: the panel Netflix still draws for it is closed when it shows (W8, and another key before it shows). */
export function giveUpOpening(document: Document): void {
  if (panelOpening?.clicked === true) {
    panelDismiss = { until: null };
    watchVisibility(document);
    runDismissClock(document);
  }
  panelOpening = null;
}

/** The opening click; `false` without the button on the screen. */
function clickPanelButton(document: Document, focus: FocusEngine): boolean {
  const button = document.querySelector<HTMLElement>(`${WATCH_VIEW} ${PANEL_BUTTON}`);
  if (button === null) return false;
  panelOpening = { clicked: true, until: Date.now() + PANEL_WAIT_MS };
  button.click();
  // Netflix draws the panel later (measured 1.5 s), so usually the tick rings it.
  const panel = openPanel(document);
  if (panel !== null) ringPanel(focus, panel);
  return true;
}

/**
 * ↓ outside the panel and the overlay (W1). With the button on the screen it is clicked right away. Without any `control-*` the controls are
 * hidden, so an untrusted move on the player brings them back and the tick clicks the button when it shows. Controls without the button: nothing.
 */
function requestPanel(document: Document, focus: FocusEngine): ActionTarget {
  // The user sees the panel Netflix did not close and asks for it: the ring comes back without a click, as a second click on an open panel
  // does nothing (measurement of 12.9).
  const failed = failedClose();
  if (failed !== null) {
    panelClosing = null;
    panelDismiss = null;
    ringPanel(focus, failed);
    return 'panel';
  }
  // A second ↓ while the first one is still opening would click the button again. The tick runs only after `screen` `watch`, so the
  // deadline is read here too.
  if (panelOpening !== null && Date.now() < panelOpening.until) return 'none';
  panelOpening = null;
  // The user asks again after leaving: the panel of this ↓ stays.
  panelDismiss = null;
  if (clickPanelButton(document, focus)) return 'panel';
  const view = document.querySelector(WATCH_VIEW)!;
  const player = view.querySelector<HTMLElement>(PLAYER);
  if (player === null || view.querySelector(CONTROL) !== null) return 'none';
  panelOpening = { clicked: false, until: Date.now() + PANEL_WAIT_MS };
  dispatchMouse(player, WAKE_EVENTS);
  return 'panel';
}

/** Keys with the panel open (W3, W4): the ring moves within a column without wrapping, across columns onto their selection, and OK clicks. */
function panelKey(key: PageAction['key'], panel: HTMLElement, focus: FocusEngine): ActionTarget {
  const ringed = focus.current();
  let item = ringed !== null && panel.contains(ringed) && ringed.matches(PANEL_ITEM) ? ringed : null;
  let restored = false;
  if (item === null) {
    // A ring that left the DOM with a redraw comes back to its column's selection, and the key moves on from there, as on a carousel row.
    // A ring anywhere else (or none) only lands on the subtitle selection: the user has not seen it in the panel yet.
    const lost = panelRing !== null && !panelRing.item.isConnected ? panelRing.column : null;
    const home = lost === null ? panelHome(panel) : columnHome(panel, lost);
    if (home === null) return 'none';
    ringPanelItem(focus, home);
    if (lost === null || key === 'ok') return 'ring';
    item = home;
    restored = true;
  }
  if (key === 'ok') {
    item.click();
    return 'panel';
  }
  const column = columnOf(item);
  let next: HTMLElement | null | undefined;
  if (key === 'up' || key === 'down') {
    const items = columnItems(panel, column);
    next = items[items.indexOf(item) + (key === 'down' ? 1 : -1)];
  } else {
    const other = PANEL_COLUMNS[PANEL_COLUMNS.indexOf(column) + (key === 'right' ? 1 : -1)];
    next = other === undefined ? null : columnHome(panel, other);
  }
  if (next === null || next === undefined) return restored ? 'ring' : 'none';
  ringPanelItem(focus, next);
  return 'ring';
}

/**
 * The panel before the rest of `watch`, in the order of W6: an overlay closes it and the key goes on as today; an open panel takes every key;
 * ↓ opens it. `null`: the key is not the panel's.
 */
export function panelAction(key: PageAction['key'], document: Document, focus: FocusEngine): ActionTarget | null {
  const panel = openPanel(document);
  const overlay = overlayButtons(document, focus).length > 0;
  if (panel !== null && overlay) {
    closePanel(document, focus, panel);
    return null;
  }
  if (panel !== null) return panelKey(key, panel, focus);
  if (key !== 'down') {
    // Another key changes the user's mind: a pending opening must not click the button later, and a panel already clicked closes when it shows.
    giveUpOpening(document);
    return null;
  }
  if (overlay) return null;
  return requestPanel(document, focus);
}

/**
 * The tick on `watch` (W1, W6, W7, W8): finishes the opening, follows a redraw, drops the ring with a panel that is gone, and repeats the leave
 * events once on a panel that outlived its close.
 */
export function syncPanel(document: Document, focus: FocusEngine): void {
  const now = Date.now();
  if (panelOpening !== null && now >= panelOpening.until) panelOpening = null;
  if (panelClosing !== null) {
    if (!panelClosing.panel.isConnected) {
      restorePlayerFocus(document);
      panelClosing = null;
    } else if (!panelClosing.retried && now >= panelClosing.until && !pageHidden(document)) {
      // A hidden window may not handle the events (W8), a visible one usually does: the one repeat goes on the first visible tick past `until`.
      dispatchMouse(panelClosing.panel, LEAVE_EVENTS);
      panelClosing.retried = true;
    }
  }
  runDismissClock(document);
  let panel = openPanel(document);
  const overlay = overlayButtons(document, focus).length > 0;
  // W8: the opening cut short by leaving the app draws its panel late; it closes as on leaving, and the overlay closes it too (W6).
  if (panel !== null && (panelDismiss !== null || overlay)) {
    panelDismiss = null;
    closePanel(document, focus, panel);
    return;
  }
  if (panel === null && panelOpening !== null && !panelOpening.clicked) {
    // W6: an overlay that shows while the controls wake up takes the keys, so the button is not clicked behind it.
    if (overlay) panelOpening = null;
    else {
      clickPanelButton(document, focus);
      panel = openPanel(document);
    }
  }
  if (panel === null) {
    // W7: Netflix closed it (or it is closing), and the ring never stays on an item nobody sees. Netflix leaves the DOM focus on `body`.
    if (panelRing !== null) {
      dropPanelRing(focus);
      restorePlayerFocus(document);
    }
    return;
  }
  ringPanel(focus, panel);
}

/** Leaving `watch` or the app: no opening, closing or panel ring survives it. */
export function resetPanel(focus: FocusEngine): void {
  panelOpening = null;
  panelClosing = null;
  panelDismiss = null;
  if (panelRing !== null) dropPanelRing(focus);
}
