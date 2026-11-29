// Oczyszcza zrzut strony Netflixa na fixture DOM (AD-13, CAP-8): repo jest publiczne, a zrzut ma dane konta.
// Lista dozwolona, a nie usuwanie: nowy dokument buduje się z elementów wybranych ze zrzutu, a dzieci wybranych elementów
// przechodzą do najbliższego wybranego przodka. Tekst, klasy, identyfikatory i adresy nie przechodzą nigdy.
// Wynik musi przejść strażnika `web/page/drivers/netflix/fixture-guard.ts` (`npm test`).
//   node scripts/sanitize-fixture.mjs --in <zrzut.html> --out <fixture.html> --screen <ekran> [--date RRRR-MM-DD]
import { readFileSync, writeFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const HTML_NAMESPACE = 'http://www.w3.org/1999/xhtml';

export const KEPT_UIA = new Set([
  'navigation',
  'navigation+group+items',
  'nav-home',
  'nav-series',
  'nav-movies',
  'nav-games',
  'nav-latest',
  'nav-myProfile',
  'nav-audioSubtitles',
  'navigation+actions+search+icon',
  'navigation+actions+search+input+container',
  'navigation+actions+search+input',
  'home-page',
  'browse-page-sections',
  'carousel-scroller',
  'carousel-hawkins-left-button',
  'carousel-hawkins-right-button',
  'modal-motion-container-DETAIL_MODAL',
  'previewModal-closebtn',
  'play-button',
  'add-to-my-list',
  'thumbs-rate-button',
  'audio-toggle-muted',
  'audio-toggle-unmuted',
  'dropdown-toggle',
  'dropdown-menu',
  'dropdown-menu-item',
  'titleCard--container',
  'section-expand',
  'profile-gate-screen',
  'profile-selector',
  'profile-selector+add',
  'profile-gate-screen+manage',
  'search-page',
  'suggestion-list-section',
  'search-suggestion-item-link',
  'gallery',
  'watch-video',
  'watch-video-loading-view',
  'nfplayer-exit',
  'player',
  'video-canvas',
  'timeline',
  'controls-standard',
  'timeline-bar',
  'timeline-knob',
  'player-skip-intro',
  'next-episode-seamless-button',
  'next-episode-seamless-button-draining',
  'watch-credits-seamless-button',
  'watch-video-player-view-minimized',
  // Audio and subtitle panel of the player (measurement of ticket 12.9, 2026-11-10).
  'selector-audio-subtitle',
  // Control bar and the panels of episodes, speed and volume (measurement of ticket 13.1, 2026-11-27). The text of these elements never passes.
  'controls-time-remaining',
  'selector-episode',
  'season-pane',
  'season-pane-title',
  'episode-pane',
  'episode-pane-back',
  'selector-episode-header',
  'episode-pane-item',
  'episode-pane-item-number',
  'episode-pane-item-preview-closed',
  'episode-pane-item-preview-open',
  'episode-pane-item-now-playing',
  'watch-video-speed-controls',
  'playback-speed',
  'playback-speed-item',
  'playback-speed-item-active',
  'playback-speed-indicator',
  'playback-speed-label',
  'watch-video-volume-content',
  'scrubber',
  'scrubber-rail',
  'scrubber-rail-filled',
  'scrubber-knob',
  // Niezmierzone: z ręcznego fixture'a `watch-still-watching.html` (7.28); prawdziwy zrzut musi ją potwierdzić albo usunąć.
  'interrupt-autoplay-continue',
  'field-userLoginId',
  'field-password',
  'continue-button',
]);

const ROW = /^carousel-row-section-\d{1,4}$/;
// Przyciski odtwarzacza z pomiaru; inny sufiks mógłby nieść nazwę, więc wypada.
export const CONTROLS = new Set(['control-nav-back', 'control-flag', 'control-play-pause-pause', 'control-play-pause-play', 'control-back10', 'control-forward10', 'control-volume-medium', 'control-volume-high', 'control-volume-low', 'control-volume-off', 'control-audio-subtitle', 'control-speed', 'control-fullscreen-enter', 'control-next', 'control-episodes']);
const TILE_PREFIX = 'profile-selector+tile-';

// Rodzaje kart z pomiaru. Nieznany sufiks `-card` mógłby nieść nazwę, więc karta zostaje, a jej rodzaj nie.
export const CARD_KINDS = new Set(['progress-card', 'standard-card', 'episodic-card', 'ranked-card', 'cloud-game-card']);
const DEFAULT_CARD = 'standard-card';

const MAX_ROWS = 3;
const MAX_CARDS = 8;
const MAX_TILES = 4;

// A panel item's name ends in the language of the account's title (`subtitle-item-<language>`), so the language becomes a number per column;
// only `Off` (subtitles off) stays. `ul` and `h3` have no `data-uia`, so they are kept only inside the panel, without their text.
const PANEL = '[data-uia="selector-audio-subtitle"]';
const PANEL_ITEM = /^(audio|subtitle)-item(-selected)?-(.+)$/;
const PANEL_TAGS = new Set(['ul', 'h3']);
// A season item of the episode panel ends in the id of the season, which names the show, so it becomes a number per list.
const SEASON_ITEM = /^season-pane-item-\d+$/;
const EPISODE_ITEM = 'episode-pane-item';
// Items per column besides the selected one, which is always kept: enough to scroll a column, not the account's whole list.
export const MAX_PANEL_ITEMS = 12;
// Items of a season or episode list, and the position of the current one among them (DW-367).
export const PANEL_LIST_ITEMS = 5;
export const PANEL_LIST_CURRENT = 3;

// Te same zamknięte zbiory co w strażniku; `sanitize-fixture.test.ts` pilnuje, że wynik i każda wartość z list tego pliku go przechodzą.
const CLOSED_ATTRIBUTES = {
  role: new Set(['button', 'dialog', 'link', 'menu', 'menuitem', 'option', 'slider']),
  type: new Set(['button', 'text', 'password', 'submit']),
  tabindex: new Set(['-1', '0']),
  'aria-hidden': new Set(['true', 'false']),
  'aria-modal': new Set(['true', 'false']),
  // Driver po nim poznaje otwarte menu sezonów.
  'aria-expanded': new Set(['true', 'false']),
  // The driver tells the current season and the episode that plays from it in the episode panel (W3, ticket 13.7).
  'aria-selected': new Set(['true', 'false']),
};

function keptKind(uia) {
  if (KEPT_UIA.has(uia)) return 'plain';
  if (ROW.test(uia)) return 'row';
  // Before `-card`: the language at the end of the name is the account's text and decides nothing.
  if (PANEL_ITEM.test(uia)) return 'panelItem';
  if (SEASON_ITEM.test(uia)) return 'seasonItem';
  if (uia.endsWith('-card')) return 'card';
  if (uia.startsWith(TILE_PREFIX)) return 'tile';
  if (CONTROLS.has(uia)) return 'plain';
  return null;
}

/** Zrzut na tekst fixture'a; `window` daje tylko parser (jsdom w CLI i w teście). */
export function sanitizeFixture(window, html, { screen, date }) {
  if (!/^[a-z]+$/.test(screen)) throw new Error(`sanitize-fixture: zły ekran ${screen}`);
  if (!/^\d{4}-\d{2}-\d{2}$/.test(date)) throw new Error(`sanitize-fixture: zła data ${date}`);

  const source = new window.DOMParser().parseFromString(html, 'text/html');
  const counts = { row: 0, tile: 0, title: 0, button: 0, watch: 0 };
  // Karty liczone osobno w każdym wierszu, galerii i modalu; karta poza nimi liczy się do wspólnego kubełka dokumentu.
  const cardsIn = new Map();

  const cardKept = (element) => {
    const home = element.closest('[data-uia^="carousel-row-section-"], [data-uia="gallery"], [data-uia="modal-motion-container-DETAIL_MODAL"]') ?? source;
    const seen = cardsIn.get(home) ?? 0;
    cardsIn.set(home, seen + 1);
    return seen < MAX_CARDS;
  };

  // Per column (`ul`, without one the panel): items kept besides the selected one, and the last number given.
  const panelColumns = new Map();
  const panelItemUia = (element, uia) => {
    const [, column, selected = '', language] = PANEL_ITEM.exec(uia);
    const home = element.closest('ul') ?? element.closest(PANEL) ?? source;
    const seen = panelColumns.get(home) ?? { kept: 0, number: 0 };
    panelColumns.set(home, seen);
    if (selected === '' && ++seen.kept > MAX_PANEL_ITEMS) return null;
    const name = language === 'Off' ? 'Off' : String(++seen.number);
    return `${column}-item${selected}-${name}`;
  };

  // Season and episode items of the episode panel (DW-367, ticket 13.15): a list keeps its current item and the first PANEL_LIST_ITEMS - 1
  // other items in DOM order, and the current item stands at position PANEL_LIST_CURRENT (the last one in a shorter list), so a key
  // moves both ways from it and the list does not tell how long the show is. The current season is `aria-selected="true"`; the current
  // episode is the one that plays now, else the one with its preview open, else the selected one. A list can wrap each item.
  const listKeep = new Map();
  const planLists = () => {
    const groups = new Map();
    for (const element of source.querySelectorAll('[data-uia]')) {
      const uia = element.getAttribute('data-uia');
      const season = SEASON_ITEM.test(uia);
      if (!season && uia !== EPISODE_ITEM) continue;
      const container = element.closest(season ? '[data-uia="season-pane"]' : '[data-uia="episode-pane"]') ?? element.parentElement;
      const key = season ? 'season' : 'episode';
      const lists = groups.get(key) ?? new Map();
      groups.set(key, lists);
      lists.set(container, [...(lists.get(container) ?? []), element]);
    }
    for (const [kind, lists] of groups) {
      for (const items of lists.values()) {
        const marked = (uia) => (item) => item.querySelector(`[data-uia="episode-pane-item-${uia}"]`) !== null;
        const selected = (item) => item.getAttribute('aria-selected') === 'true' || item.querySelector('[aria-selected="true"]') !== null;
        const current = (kind === 'episode' ? items.find(marked('now-playing')) ?? items.find(marked('preview-open')) : undefined) ?? items.find(selected);
        const others = items.filter((item) => item !== current).slice(0, current ? PANEL_LIST_ITEMS - 1 : PANEL_LIST_ITEMS);
        const order = [...others];
        if (current) order.splice(Math.min(PANEL_LIST_CURRENT - 1, others.length), 0, current);
        // The kept items take the DOM slots of the kept items, in the new order.
        const slots = items.filter((item) => order.includes(item)).map((item) => {
          const marker = source.createComment('');
          item.before(marker);
          return marker;
        });
        slots.forEach((marker, index) => marker.replaceWith(order[index]));
        order.forEach((item, index) => listKeep.set(item, index + 1));
      }
    }
  };
  planLists();
  const listItem = (element) => listKeep.get(element) ?? null;

  const copyOf = (element, uia, kind) => {
    const copy = source.createElement(element.localName);
    if (uia !== null) {
      let finalUia = uia;
      if (kind === 'tile') finalUia = TILE_PREFIX;
      if (kind === 'card' && !CARD_KINDS.has(uia)) finalUia = DEFAULT_CARD;
      copy.setAttribute('data-uia', finalUia);
    }

    for (const [name, allowed] of Object.entries(CLOSED_ATTRIBUTES)) {
      const value = element.getAttribute(name);
      if (value !== null && allowed.has(value)) copy.setAttribute(name, value);
    }

    if (kind === 'card') {
      counts.title += 1;
      copy.setAttribute('href', `/browse?jbv=${counts.title}`);
      copy.setAttribute('aria-label', `Tytuł ${counts.title}`);
    } else if (kind === 'row') {
      copy.setAttribute('aria-label', `Wiersz ${counts.row}`);
    } else if (kind === 'tile') {
      copy.setAttribute('aria-label', `Profil ${counts.tile}`);
    } else {
      if (uia === 'play-button') {
        counts.watch += 1;
        copy.setAttribute('href', `/watch/${counts.watch}`);
      }
      if (element.hasAttribute('aria-label')) {
        counts.button += 1;
        copy.setAttribute('aria-label', `Przycisk ${counts.button}`);
      }
    }
    return copy;
  };

  const walk = (element, parent) => {
    let target = parent;
    if (element.namespaceURI === HTML_NAMESPACE) {
      let uia = element.getAttribute('data-uia');
      let kind = uia === null ? null : keptKind(uia);
      if (kind === null && uia === null && PANEL_TAGS.has(element.localName) && element.closest(PANEL) !== null) kind = 'panelTag';
      if (kind === 'row' && ++counts.row > MAX_ROWS) return;
      if (kind === 'tile' && ++counts.tile > MAX_TILES) return;
      if ((kind === 'card' || uia === 'titleCard--container') && !cardKept(element)) return;
      if (kind === 'panelItem') {
        uia = panelItemUia(element, uia);
        if (uia === null) return;
      }
      if (kind === 'seasonItem' || uia === EPISODE_ITEM) {
        const number = listItem(element);
        if (number === null) return;
        if (kind === 'seasonItem') uia = `season-pane-item-${number}`;
      }
      if (kind !== null) {
        target = copyOf(element, uia, kind);
        parent.append(target);
      } else if (element.localName === 'video') {
        target = source.createElement('video');
        parent.append(target);
      }
    }
    for (const child of element.children) walk(child, target);
  };

  const root = source.createElement('body');
  for (const child of source.documentElement.children) walk(child, root);

  const body = [...root.children].map((child) => render(child, 1)).join('\n');
  return `<!-- Zrzut oczyszczony: ${screen}, ${date}. -->\n<!doctype html>\n<html lang="pl">\n<body>\n${body}\n</body>\n</html>\n`;
}

/** Jeden element w wierszu, z wcięciem, żeby wynik dało się przejrzeć przed wpisaniem do repo. */
function render(element, depth) {
  const pad = '  '.repeat(depth);
  const shell = element.cloneNode(false).outerHTML;
  if (element.children.length === 0) return pad + shell;

  const close = `</${element.localName}>`;
  const open = shell.slice(0, -close.length);
  return `${pad}${open}\n${[...element.children].map((child) => render(child, depth + 1)).join('\n')}\n${pad}${close}`;
}

function parseArgs(argv) {
  const known = new Set(['--in', '--out', '--screen', '--date']);
  const args = {};
  for (let i = 0; i < argv.length; i += 2) {
    if (!known.has(argv[i]) || argv[i + 1] === undefined) {
      console.error(`sanitize-fixture: zły argument ${argv[i]} (dozwolone: --in, --out, --screen, --date)`);
      process.exit(2);
    }
    args[argv[i].slice(2)] = argv[i + 1];
  }
  if (!args.in || !args.out || !args.screen) {
    console.error('sanitize-fixture: wymagane --in, --out i --screen');
    process.exit(2);
  }
  return args;
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const args = parseArgs(process.argv.slice(2));
  const { JSDOM } = await import('jsdom');
  const date = args.date ?? new Date().toISOString().slice(0, 10);
  const fixture = sanitizeFixture(new JSDOM('').window, readFileSync(args.in, 'utf8'), { screen: args.screen, date });
  writeFileSync(args.out, fixture, 'utf8');
  console.log(`sanitize-fixture: ${args.screen} -> ${args.out}`);
}
