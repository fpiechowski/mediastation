// ServiceDriver Netflixa (AD-6): selektory, mapa klawiszy `/browse` i rozpoznawanie ekranów; ring rysuje silnik PageRuntime.
// Lewo i prawo chodzą po widocznych kartach jednego rzędu, a OK klika kartę z fokusem. Reszta należy do kolejnych wpisów.
import type { PageScreen } from '../../../contracts/generated/page-screen';
import type { ServiceDriver } from '../../runtime/driver';

const ROW = '[data-uia^="carousel-row-section"]';
const CARD = 'a[data-uia$="-card"]';
const MODAL = '[data-uia="modal-motion-container-DETAIL_MODAL"]';

// Pomiar z 2026-10-31 (plan wpisu 8): `.error-page` i widoki błędu nie występują na zdrowych ekranach, a `[class*="error"]`
// złapałby `grecaptcha-error` na logowaniu. `navigation` jest też na bramce, więc stronę członka odróżnia tylko `nav-home`.
const ERROR = '.error-page, .nfp-fatal-error-view, .watch-video--error-view';
const GATE = '[data-uia="profile-gate-screen"], [data-uia="profile-selector"]';
const WATCH_VIEW = '[data-uia="watch-video"]';
const MEMBER_PAGE = 'a[data-uia="nav-home"]';
const LANGUAGE_PREFIX = /^\/[a-z]{2}(-[a-z]{2})?(?=\/|$)/i;
const WATCH_PATH = /^\/watch(\/|$)/i;
const TITLE_PATH = /^\/title(\/|$)/i;
const SEARCH_PATH = /^\/search(\/|$)/i;
const BROWSE_PATH = /^\/(browse|latest|games)(\/|$)/i;
const LIMIT = /too many (people|devices|screens)|more (devices|screens)|in use on (too many|another)|zbyt wiel\p{L}* (os|urządz|ekran)|zbyt dużo (os|urządz|ekran)|limit (ekran|urządze)/iu;

const SCREENS = {
  profiles: { name: 'profiles', root: true },
  browse: { name: 'browse', root: true },
  modal: { name: 'modal', root: false },
  title: { name: 'title', root: false },
  search: { name: 'search', root: false },
  watch: { name: 'watch', root: false },
  limit: { name: 'limit', root: true },
  error: { name: 'error', root: true },
} as const satisfies Record<PageScreen['name'], PageScreen>;

// Bez `textContent`: `body` Netflixa ma elementy `script`, a ich tekst nie jest treścią ekranu.
const NOT_PAGE_TEXT = new Set(['script', 'style', 'noscript']);

function pageText(node: Node): string {
  if (node.nodeType === 3) return node.nodeValue ?? '';
  if (NOT_PAGE_TEXT.has((node as Element).localName)) return '';
  return Array.from(node.childNodes, (child) => pageText(child)).join('');
}

/** Karta w całości w poziomie na ekranie; pionu nie sprawdzamy, bo `set` przewija wiersz do środka. */
function visibleCards(row: Element, viewportWidth: number): HTMLElement[] {
  return Array.from(row.querySelectorAll<HTMLElement>(CARD)).filter((card) => {
    const { left, right, width } = card.getBoundingClientRect();
    return width > 0 && left >= 0 && right <= viewportWidth;
  });
}

function firstRowWithCards(document: Document, viewportWidth: number): HTMLElement[] {
  for (const row of document.querySelectorAll(ROW)) {
    const cards = visibleCards(row, viewportWidth);
    if (cards.length > 0) return cards;
  }
  return [];
}

// Karta kliknięta przez OK: pierwszy klawisz po zamknięciu modalu wraca na nią, a nie na początek strony.
let clicked: HTMLElement | null = null;

export const netflixDriver: ServiceDriver = {
  // Pierwsze dopasowanie wygrywa. Tekst `body` czytamy tylko na `/watch` bez `video`, czyli w ładowaniu i na ekranie, którego
  // struktury nie znamy: tytuł ze zdaniem limitu może dać chwilowe `limit`, które znika po starcie `video`.
  recognizeScreen({ document, location }) {
    const path = location.pathname.replace(LANGUAGE_PREFIX, '') || '/';
    const onWatch = WATCH_PATH.test(path);

    const error = document.querySelector(ERROR);
    if (error) return LIMIT.test(pageText(error)) ? SCREENS.limit : SCREENS.error;
    if (onWatch && !document.querySelector('video') && document.body && LIMIT.test(pageText(document.body))) return SCREENS.limit;
    if (document.querySelector(GATE)) return SCREENS.profiles;
    if (onWatch && document.querySelector(WATCH_VIEW)) return SCREENS.watch;

    const modal = document.querySelector(MODAL) !== null;
    const member = document.querySelector(MEMBER_PAGE) !== null;
    if (TITLE_PATH.test(path) && (modal || member)) return SCREENS.title;
    if (modal) return SCREENS.modal;
    if (!member) return null;
    if (SEARCH_PATH.test(path)) return SCREENS.search;
    if (BROWSE_PATH.test(path)) return SCREENS.browse;
    return null;
  },

  onAction(key, { document, viewportWidth, focus }) {
    if (document.querySelector(MODAL)) {
      focus.set(null);
      return;
    }

    const focused = focus.current();
    if (key === 'ok' && focused !== null) {
      focused.click();
      clicked = focused;
      // Modal pojawia się później i przykrywa kartę, a ring nie może zostać pod nim do następnego klawisza.
      focus.set(null);
      return;
    }

    const remembered = clicked;
    clicked = null;
    if (focused === null && remembered?.isConnected) {
      const home = remembered.closest(ROW);
      if (home && visibleCards(home, viewportWidth()).includes(remembered)) {
        focus.set(remembered);
        return;
      }
    }

    const row = focused?.closest(ROW);
    const targets = row ? visibleCards(row, viewportWidth()) : firstRowWithCards(document, viewportWidth());
    focus.step(targets, key === 'right' ? 1 : key === 'left' ? -1 : 0);
  },
};
