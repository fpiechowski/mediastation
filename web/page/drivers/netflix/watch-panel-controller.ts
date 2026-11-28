// The panels of the control bar of the Netflix player on `watch` (EXPERIENCE W1–W10, tickets 12.9, 13.7 and 13.8): audio and subtitles, speed,
// episodes and volume. Opening, ring, keys, closing and the tick, with the state they share. Page events only, an inset ring through `focus.set` (AD-6).
// The kinds of panel are in `watch-panel-kinds.ts`. It imports `watch-dom.ts` and never `driver.ts`.
import type { PageAction } from '../../../contracts/generated/page-action';
import type { FocusEngine } from '../../runtime/focus';
import { dispatchMouse, HOVER_EVENTS, overlayButtons, PANELS, PLAYER, pressPointer, WATCH_VIEW, withoutScroll, type ActionTarget } from './watch-dom';
import { neighbour, PANEL_KINDS, panelItems, panelKindOf, scrollContainer, startItem, type PanelKind } from './watch-panel-kinds';
import { volumeStep } from './watch-volume';

// Columns of the audio and subtitle panel in document order; the ring opens on subtitles, the ones changed most often (W1).
const PANEL_COLUMNS = ['audio', 'subtitle'] as const;
type PanelColumn = (typeof PANEL_COLUMNS)[number];
// The item of the episode panel that starts another episode (D6): the panel and the bar end with it, as they do when the user leaves.
const EPISODE_ITEM = '[data-uia="episode-pane-item"]';
// How long OK on the button waits for the panel Netflix draws after the click (measured: 1.5 s).
export const PANEL_WAIT_MS = 2000;
// How long a given-up opening (`panelDismiss`) still closes the panel Netflix draws for it: the draw after the click was measured at 1.5 s, and
// the 12.9 test draws it 3 s after `pause`. The clock stops while the page is hidden and starts the full 5000 ms again each time the page is
// shown, as a hidden window draws only after it is shown again (review of 12.9, adv 2); a panel the mouse opens after that is the user's own.
export const PANEL_DISMISS_MS = 5000;
const LEAVE_EVENTS = ['pointerout', 'pointerleave', 'mouseout', 'mouseleave'];

// Opening asked by OK on the button and not finished: the panel is due. Past `until` it lapses.
let panelOpening: { kind: PanelKind; until: number } | null = null;
// The panel this driver asked to close: while it is in the DOM it does not count as open, with no deadline, so neither a key nor the tick rings
// it again. Past `until` with the page visible the tick repeats the leave events once (`retried`); from then on a panel still in the DOM is a
// failed close: keys and Back act as outside the panel, and only OK on its button takes it back (W5, W8).
let panelClosing: { panel: HTMLElement; kind: PanelKind; until: number; retried: boolean } | null = null;
// Panel item the driver put the ring on, and the kind of its panel: after a redraw (OK) the ring comes back to the selection of that panel.
let panelRing: { item: HTMLElement; kind: PanelKind } | null = null;
// Set when an opening sent is given up (`pause`, W8, or another key): the next panel Netflix draws is closed by the tick, without a ring.
// It lapses `PANEL_DISMISS_MS` of visible page after it was set: `until` is `null` while the page is hidden, and the full time starts again
// when it is shown. The next OK on the button and leaving `watch` clear it too.
let panelDismiss: { until: number | null } | null = null;
// The `visibilitychange` listener of this document is in place: a hidden window may not tick, so the dismiss clock stops on the event too.
let watchingVisibility = false;

/** The open panel of the player (any kind), or `null`; a panel this driver is closing does not count while it is in the DOM (`panelClosing`). */
export function openPanel(document: Document): HTMLElement | null {
  const view = document.querySelector(WATCH_VIEW);
  if (view === null) return null;
  return Array.from(view.querySelectorAll<HTMLElement>(PANELS)).find((panel) => panel !== panelClosing?.panel) ?? null;
}

function pageHidden(document: Document): boolean {
  return document.visibilityState === 'hidden';
}

/**
 * A panel still in the DOM once the one repeat of the leave events went: Netflix did not close it in `PANEL_WAIT_MS` (W5, W8), so only OK on its
 * button takes it back, and the window where OK does nothing stays the 2 s of 12.9.
 */
function failedClose(): { panel: HTMLElement; kind: PanelKind } | null {
  if (panelClosing === null || !panelClosing.retried || !panelClosing.panel.isConnected) return null;
  return panelClosing;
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

/** Where the ring lands in a freshly opened panel of audio and subtitles: the subtitles (W1), and in a panel without them the audio. */
function audioHome(panel: HTMLElement): HTMLElement | null {
  return columnHome(panel, 'subtitle') ?? columnHome(panel, 'audio');
}

/** The ring of the panel left its items: a redraw took the item from the DOM, or the list that shows changed (the seasons instead of the episodes). */
function ringLost(kind: PanelKind, root: HTMLElement): boolean {
  return panelRing !== null && panelRing.kind === kind && !panelItems(kind, root).includes(panelRing.item);
}

/**
 * Where the ring lands in a panel with no ring on its items (W3, W4): after a redraw (OK) the selection of the column it was in, in a fresh
 * audio and subtitle panel the subtitle selection, in the speed panel the speed that is on, in the episode panel the episode that plays.
 */
function homeItem(kind: PanelKind, root: HTMLElement): HTMLElement | null {
  if (kind !== 'audio-subtitle') return startItem(kind, root);
  const lost = ringLost(kind, root) ? columnOf(panelRing!.item) : null;
  return (lost === null ? null : columnHome(root, lost)) ?? audioHome(root);
}

/**
 * Inset ring (W9): the list clips an outer ring. `set` must not scroll the document or the video, so only the list of the item scrolls, by the
 * difference of the rectangles, until the whole item is in view.
 */
function ringPanelItem(focus: FocusEngine, kind: PanelKind, root: HTMLElement, item: HTMLElement): void {
  withoutScroll([item], () => focus.set(item, undefined, 'inset'));
  panelRing = { item, kind };
  const list = scrollContainer(kind, root, item);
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

/** After the panel closes Netflix leaves the DOM focus on `body` (measurement), so it goes back to the player without a scroll. */
function restorePlayerFocus(document: Document): void {
  const active = document.activeElement;
  if (active !== null && active !== document.body && active.isConnected) return;
  document.querySelector<HTMLElement>(`${WATCH_VIEW} ${PLAYER}`)?.focus({ preventScroll: true });
}

/** The buttons of the control bar that open a panel of this kind (Netflix keeps hidden ones in the DOM too). */
function kindButtons(document: Document, kind: PanelKind): HTMLElement[] {
  const view = document.querySelector(WATCH_VIEW);
  return view === null ? [] : Array.from(view.querySelectorAll<HTMLElement>(PANEL_KINDS[kind].button));
}

/** The leave events of the mouse on the root of the panel and on its button (AD-6): the pointer that came by the button leaves by it, the one that clicked leaves by the root. */
function sendLeave(document: Document, root: HTMLElement, kind: PanelKind): void {
  dispatchMouse(root, LEAVE_EVENTS);
  for (const button of kindButtons(document, kind)) dispatchMouse(button, LEAVE_EVENTS);
}

/**
 * Closes the panel as the mouse leaving it does (W5, W6, W8): the ring leaves with it, and the closing panel no longer counts as open. The DOM
 * focus leaves the panel at once, so a trusted key in the second Netflix takes to remove it reaches the player, not the panel.
 */
export function closePanel(document: Document, focus: FocusEngine, panel: HTMLElement): void {
  const kind = panelKindOf(panel);
  panelOpening = null;
  panelClosing = { panel, kind, until: Date.now() + PANEL_WAIT_MS, retried: false };
  sendLeave(document, panel, kind);
  dropPanelRing(focus);
  const active = document.activeElement;
  if (active !== null && panel.contains(active)) document.querySelector<HTMLElement>(`${WATCH_VIEW} ${PLAYER}`)?.focus({ preventScroll: true });
  else restorePlayerFocus(document);
}

/** Every panel in the DOM, also one this driver is closing already: leaving the app closes them all (W8). */
export function closeOpenPanels(document: Document, focus: FocusEngine): void {
  const view = document.querySelector(WATCH_VIEW);
  if (view === null) return;
  for (const panel of Array.from(view.querySelectorAll<HTMLElement>(PANELS))) closePanel(document, focus, panel);
}

/**
 * An open panel always has the ring on one of its items (table of contexts, W9), also one drawn after its opening lapsed: after a redraw (OK)
 * it comes back to the selection of its column or list, otherwise it lands on the start item of the kind. The opening is then done.
 */
function ringPanel(focus: FocusEngine, kind: PanelKind, root: HTMLElement): void {
  panelOpening = null;
  const ringed = focus.current();
  if (ringed !== null && root.contains(ringed) && (kind === 'audio-subtitle' || panelItems(kind, root).includes(ringed))) return;
  const home = homeItem(kind, root);
  if (home !== null) ringPanelItem(focus, kind, root, home);
}

/** An opening sent and given up: the panel Netflix still draws for it is closed when it shows (W8, and another key before it shows). */
export function giveUpOpening(document: Document): void {
  if (panelOpening !== null) {
    panelDismiss = { until: null };
    watchVisibility(document);
    runDismissClock(document);
  }
  panelOpening = null;
}

/**
 * The opening of the panel of this kind (AD-6 "OK na kontrolce"): a `click()` for the audio and subtitle panel, the pointer arriving for the
 * speed, the episodes and the volume (a click on the speed button, and still more on the episodes, closes the panel with something else than
 * leaving, 13.1; a click on the volume button toggles the mute).
 * `false` without the button on the screen.
 */
function openByButton(document: Document, focus: FocusEngine, kind: PanelKind): boolean {
  const buttons = kindButtons(document, kind);
  // The ring of the bar stands on the button the user sees; Netflix may keep a hidden twin in the DOM.
  const ringed = focus.current();
  const button = buttons.find((candidate) => candidate === ringed) ?? buttons[0];
  if (button === undefined) return false;
  panelOpening = { kind, until: Date.now() + PANEL_WAIT_MS };
  if (PANEL_KINDS[kind].open === 'click') button.click();
  else dispatchMouse(button, HOVER_EVENTS);
  // Netflix draws the panel later (measured 1.5 s), so usually the tick rings it.
  const panel = openPanel(document);
  if (panel !== null) ringPanel(focus, panelKindOf(panel), panel);
  return true;
}

/**
 * OK on the button of a panel in the control bar (W1, tickets 13.6 and 13.7): the button is on the screen, because the ring stands on it, so it
 * is opened right away. The panel Netflix did not close and the user asks for again comes back with the ring and without a new opening, as a
 * second click on an open panel does nothing (measurement of 12.9). A second OK while the first one is still opening, or while Netflix still
 * draws the panel this driver closed, does nothing: another opening would draw the panel again. The panel of another kind that Netflix did
 * not close does not stand in the way of this one.
 */
export function openPanelFromBar(document: Document, focus: FocusEngine, kind: PanelKind): ActionTarget {
  const failed = failedClose();
  if (failed !== null && failed.kind === kind) {
    panelClosing = null;
    panelDismiss = null;
    ringPanel(focus, kind, failed.panel);
    return 'panel';
  }
  // The tick runs only after `screen` `watch`, so the deadline is read here too.
  if (panelOpening !== null && Date.now() < panelOpening.until) return 'none';
  if (panelClosing !== null && panelClosing.panel.isConnected && failed === null) return 'none';
  panelOpening = null;
  // The user asks again after leaving: the panel of this OK stays.
  panelDismiss = null;
  return openByButton(document, focus, kind) ? 'panel' : 'none';
}

/** The pick of OK on an item (W4): a click for the audio, subtitle and speed items; the whole pointer sequence for the episode panel, whose items only know the pointer going down. */
function selectItem(document: Document, focus: FocusEngine, kind: PanelKind, root: HTMLElement, item: HTMLElement): ActionTarget {
  if (kind !== 'episodes') {
    item.click();
    return 'panel';
  }
  pressPointer(item);
  // D6: another episode takes the title, and the panel and the bar go with it, so the panel is closed as a user leaving it, with no ring left to W7.
  if (item.matches(EPISODE_ITEM)) closePanel(document, focus, root);
  return 'panel';
}

/** The neighbour in the columns of the audio and subtitle panel: ↑/↓ within a column, ←/→ onto the selection of the next one. */
function audioNeighbour(key: 'up' | 'down' | 'left' | 'right', panel: HTMLElement, item: HTMLElement): HTMLElement | null {
  const column = columnOf(item);
  if (key === 'up' || key === 'down') {
    const items = columnItems(panel, column);
    return items[items.indexOf(item) + (key === 'down' ? 1 : -1)] ?? null;
  }
  const other = PANEL_COLUMNS[PANEL_COLUMNS.indexOf(column) + (key === 'right' ? 1 : -1)];
  return other === undefined ? null : columnHome(panel, other);
}

/**
 * Keys with the panel open (W3, W4): the ring moves within the panel without wrapping (the audio and subtitle panel by columns, the speeds by
 * ←/→, the episodes and the seasons by ↑/↓), and OK picks. In the volume panel the ring stays on the slider and ↑/↓ change the value (`volumeStep`).
 */
function panelKey(key: PageAction['key'], document: Document, kind: PanelKind, root: HTMLElement, focus: FocusEngine): ActionTarget {
  const ringed = focus.current();
  let item = ringed !== null && panelItems(kind, root).includes(ringed) ? ringed : null;
  let restored = false;
  if (item === null) {
    // A ring that left the DOM with a redraw comes back to its selection, and the key moves on from there, as on a carousel row.
    // A ring anywhere else (or none) only lands on the start item: the user has not seen it in the panel yet.
    const lost = ringLost(kind, root);
    const home = homeItem(kind, root);
    if (home === null) return 'none';
    ringPanelItem(focus, kind, root, home);
    if (!lost || key === 'ok') return 'ring';
    item = home;
    restored = true;
  }
  // The slider (W3): ↑/↓ press it one step; ←/→ and OK do nothing, as OK there would only toggle the mute.
  if (kind === 'volume') {
    if (key === 'up' || key === 'down') return volumeStep(document, root, key);
    return restored ? 'ring' : 'none';
  }
  if (key === 'ok') return selectItem(document, focus, kind, root, item);
  const next = kind === 'audio-subtitle' ? audioNeighbour(key, root, item) : neighbour(kind, root, item, key);
  if (next === null) return restored ? 'ring' : 'none';
  ringPanelItem(focus, kind, root, next);
  return 'ring';
}

/**
 * The panel before the rest of `watch`, in the order of W6: an overlay closes it and the key goes on as today; an open panel takes every key.
 * `null`: the key is not the panel's. Opening it is OK on its button in the control bar (`openPanelFromBar`), not a key of this function.
 */
export function panelAction(key: PageAction['key'], document: Document, focus: FocusEngine): ActionTarget | null {
  const panel = openPanel(document);
  const overlay = overlayButtons(document, focus).length > 0;
  if (panel !== null && overlay) {
    closePanel(document, focus, panel);
    return null;
  }
  if (panel !== null) return panelKey(key, document, panelKindOf(panel), panel, focus);
  // A key that moves on changes the user's mind: a panel already asked for closes when it shows. OK and ↓ belong to the bar (13.6): OK on the
  // button is the opening itself, and a second one must not cancel it.
  if (key !== 'down' && key !== 'ok') giveUpOpening(document);
  return null;
}

/**
 * The tick on `watch` (W1, W6, W7, W8): finishes the opening, follows a redraw, drops the ring with a panel that is gone, and repeats the leave
 * events once on a panel that outlived its close. It returns the kind of a panel that had the ring and that Netflix closed (W7): the control bar
 * takes the ring back to its button.
 */
export function syncPanel(document: Document, focus: FocusEngine): PanelKind | null {
  const now = Date.now();
  if (panelOpening !== null && now >= panelOpening.until) panelOpening = null;
  if (panelClosing !== null) {
    if (!panelClosing.panel.isConnected) {
      restorePlayerFocus(document);
      panelClosing = null;
    } else if (!panelClosing.retried && now >= panelClosing.until && !pageHidden(document)) {
      // A hidden window may not handle the events (W8), a visible one usually does: the one repeat goes on the first visible tick past `until`.
      sendLeave(document, panelClosing.panel, panelClosing.kind);
      panelClosing.retried = true;
    }
  }
  runDismissClock(document);
  const panel = openPanel(document);
  const overlay = overlayButtons(document, focus).length > 0;
  // W8: the opening cut short by leaving the app draws its panel late; it closes as on leaving, and the overlay closes it too (W6).
  if (panel !== null && (panelDismiss !== null || overlay)) {
    panelDismiss = null;
    closePanel(document, focus, panel);
    return null;
  }
  if (panel === null) {
    // W7: Netflix closed it (or it is closing), and the ring never stays on an item nobody sees. Netflix leaves the DOM focus on `body`. A panel
    // this driver closed has no ring any more, so the ring that is left belongs to a panel Netflix closed.
    if (panelRing !== null) {
      const kind = panelRing.kind;
      dropPanelRing(focus);
      restorePlayerFocus(document);
      return kind;
    }
    return null;
  }
  ringPanel(focus, panelKindOf(panel), panel);
  return null;
}

/** Leaving `watch` or the app: no opening, closing or panel ring survives it. */
export function resetPanel(focus: FocusEngine): void {
  panelOpening = null;
  panelClosing = null;
  panelDismiss = null;
  if (panelRing !== null) dropPanelRing(focus);
}
