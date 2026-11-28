// The four kinds of panel of the control bar of the Netflix player on `watch` (EXPERIENCE W3, W4, W9; AD-6 "OK na kontrolce", tickets 13.7 and 13.8):
// the root, the button, the way OK opens it, the items the ring walks, the item it starts on and the list that scrolls. A leaf module: it imports
// only `watch-dom.ts`. The name of a kind is the slot of its button in the control bar (`BarSlot`), so the bar and the panel speak of it alike.
import { EPISODES_PANEL, PANEL, SPEED_PANEL, VOLUME_PANEL } from './watch-dom';

export type PanelKind = 'audio-subtitle' | 'speed' | 'episodes' | 'volume';

export interface PanelSpec {
  readonly root: string;
  /** The button in the control bar that opens the panel. */
  readonly button: string;
  /** `click`: an untrusted `click()` (audio and subtitles, 12.9); `hover`: the pointer arriving, no click (decision 13.3 D2, the episodes, the speed and the volume: a click on the volume toggles the mute). */
  readonly open: 'click' | 'hover';
}

export const PANEL_KINDS: Readonly<Record<PanelKind, PanelSpec>> = {
  'audio-subtitle': { root: PANEL, button: '[data-uia="control-audio-subtitle"]', open: 'click' },
  speed: { root: SPEED_PANEL, button: '[data-uia="control-speed"]', open: 'hover' },
  episodes: { root: EPISODES_PANEL, button: '[data-uia="control-episodes"]', open: 'hover' },
  // Netflix renames the button with the value (`-high`, `-low`, `-off`).
  volume: { root: VOLUME_PANEL, button: '[data-uia^="control-volume-"]', open: 'hover' },
};

export const PANEL_KIND_LIST = Object.keys(PANEL_KINDS) as PanelKind[];

/** The item of the audio and subtitle panel: a language of one of its two columns (12.9). */
export const AUDIO_ITEM = 'li[data-uia^="audio-item-"], li[data-uia^="subtitle-item-"]';
const SPEED_ITEM = '[data-uia^="playback-speed-item"]';
const SPEED_ACTIVE = '[data-uia="playback-speed-item-active"]';
const EPISODE_LIST_ITEMS = '[data-uia="episode-pane-back"], [data-uia="episode-pane-item"]';
const SEASON_ITEMS = '[data-uia^="season-pane-item-"]';
const VOLUME_SLIDER = '[data-uia="scrubber"]';

/** The kind of the panel with this root; the root is one of `PANEL_KINDS`. */
export function panelKindOf(root: Element): PanelKind {
  return PANEL_KIND_LIST.find((kind) => root.matches(PANEL_KINDS[kind].root)) ?? 'audio-subtitle';
}

/** A pane of the episode panel counts as shown when its middle lies in the rectangle of the root and it is not `visibility: hidden` (D4). */
function paneShown(root: HTMLElement, pane: HTMLElement): boolean {
  const box = root.getBoundingClientRect();
  const rect = pane.getBoundingClientRect();
  const x = rect.left + rect.width / 2;
  const y = rect.top + rect.height / 2;
  const inside = x >= box.left && x <= box.right && y >= box.top && y <= box.bottom;
  return inside && pane.ownerDocument.defaultView?.getComputedStyle(pane).visibility !== 'hidden';
}

/**
 * The list the user sees in the episode panel (D4): the episodes, or the seasons once `episode-pane-back` took the user to them. Netflix keeps
 * both in the DOM; when both pass the test, the episodes win. Neither passes (a panel still drawing): the episodes.
 */
export function visibleEpisodeList(root: HTMLElement): { readonly list: 'episodes' | 'seasons'; readonly pane: HTMLElement } | null {
  const episodes = root.querySelector<HTMLElement>('[data-uia="episode-pane"]');
  const seasons = root.querySelector<HTMLElement>('[data-uia="season-pane"]');
  if (episodes !== null && paneShown(root, episodes)) return { list: 'episodes', pane: episodes };
  if (seasons !== null && paneShown(root, seasons)) return { list: 'seasons', pane: seasons };
  return episodes !== null ? { list: 'episodes', pane: episodes } : seasons !== null ? { list: 'seasons', pane: seasons } : null;
}

/** The items the ring walks in a panel, in document order: all the languages, the speeds, the slider, or the items of the list that shows (also those scrolled out of view). */
export function panelItems(kind: PanelKind, root: HTMLElement): HTMLElement[] {
  if (kind === 'audio-subtitle') return Array.from(root.querySelectorAll<HTMLElement>(AUDIO_ITEM));
  if (kind === 'speed') return Array.from(root.querySelectorAll<HTMLElement>(SPEED_ITEM));
  if (kind === 'volume') return Array.from(root.querySelectorAll<HTMLElement>(VOLUME_SLIDER));
  const shown = visibleEpisodeList(root);
  if (shown === null) return [];
  return Array.from(shown.pane.querySelectorAll<HTMLElement>(shown.list === 'episodes' ? EPISODE_LIST_ITEMS : SEASON_ITEMS));
}

/**
 * Where the ring lands in a freshly drawn panel of the speed, volume and episode kinds (W3, W4): the speed that is on, the slider, the episode that
 * plays (the current season in the list of seasons), and without them the first item. `null` for an empty panel.
 */
export function startItem(kind: Exclude<PanelKind, 'audio-subtitle'>, root: HTMLElement): HTMLElement | null {
  if (kind === 'volume') return root.querySelector<HTMLElement>(VOLUME_SLIDER);
  if (kind === 'speed') return root.querySelector<HTMLElement>(SPEED_ACTIVE) ?? root.querySelector<HTMLElement>(SPEED_ITEM);
  const shown = visibleEpisodeList(root);
  if (shown === null) return null;
  if (shown.list === 'seasons') return shown.pane.querySelector<HTMLElement>(`${SEASON_ITEMS}[aria-selected="true"]`) ?? shown.pane.querySelector<HTMLElement>(SEASON_ITEMS);
  const episodes = Array.from(shown.pane.querySelectorAll<HTMLElement>('[data-uia="episode-pane-item"]'));
  return episodes.find((episode) => episode.querySelector('[data-uia="episode-pane-item-now-playing"]') !== null) ?? episodes[0] ?? shown.pane.querySelector<HTMLElement>(EPISODE_LIST_ITEMS);
}

/** The neighbour a key reaches in the speed and episode kinds, without wrapping: the speeds walk by ←/→, the lists of episodes and seasons by ↑/↓. `null`: the end, or a key of the other axis. */
export function neighbour(kind: Exclude<PanelKind, 'audio-subtitle' | 'volume'>, root: HTMLElement, item: HTMLElement, key: 'up' | 'down' | 'left' | 'right'): HTMLElement | null {
  const [back, forward] = kind === 'speed' ? (['left', 'right'] as const) : (['up', 'down'] as const);
  if (key !== back && key !== forward) return null;
  const items = panelItems(kind, root);
  return items[items.indexOf(item) + (key === forward ? 1 : -1)] ?? null;
}

/** The element that scrolls the items of a panel: the list of languages, or the nearest ancestor of an episode or a season that scrolls up and down; the speeds do not scroll. */
export function scrollContainer(kind: PanelKind, root: HTMLElement, item: HTMLElement): HTMLElement | null {
  if (kind === 'audio-subtitle') return item.closest('ul');
  if (kind === 'speed' || kind === 'volume') return null;
  const view = item.ownerDocument.defaultView;
  for (let element = item.parentElement; element !== null && root.contains(element); element = element.parentElement) {
    const overflow = view?.getComputedStyle(element).getPropertyValue('overflow-y');
    if (overflow === 'auto' || overflow === 'scroll') return element;
  }
  return null;
}
