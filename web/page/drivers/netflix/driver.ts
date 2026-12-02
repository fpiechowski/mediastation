// ServiceDriver Netflixa (AD-6): selektory, budowa rzędów i rozpoznawanie ekranów; ruch i ring należą do silnika PageRuntime.
// Rzędy to nagłówek, propozycje, rzędy karuzeli i wiersze wyników albo, przy otwartym modalu, wyłącznie rzędy modalu z przyciskami akcji na pierwszym miejscu.
// OK klika element z fokusem, a na polu wyszukiwania daje mu fokus DOM. Na bramce celem są tylko kafelki profili, a na `limit` i `error` tylko główna akcja.
// OK on the profile icon of the header does not click: it goes to the profile gate by address (`navigate`, AD-6).
// An OK without a ring on `browse` before any card is on the screen does nothing. Every key returns the kind of element it hit (`actionResult`).
// Back: `root` odpowiada `false` i wychodzi na Home, a reszta sama wraca: modal i `title` zamyka przycisk karty, `search` link `nav-home`, a `watch` historia.
// On `watch` without a prompt and without an overlay, OK and the side arrows are the trusted player keys and every other key does nothing.
// Any other shown button in `WATCH_VIEW` besides the player's own buttons is an overlay that interrupts playback: the ring goes to its main action,
// the arrows walk its buttons and OK clicks the ringed button. The overlay goes before the skip or next-episode prompt (W6, DW-219).
// A visible prompt without an overlay gets a ring with no key, and OK clicks it instead of pausing. OK on a stopped video calls `play()` with no key, and OK on a playing one pauses with a key.
// On `watch` ↓ shows Netflix's control bar with untrusted pointer events and puts the ring on play/pause; ←/→ walk the row of buttons with a ring,
// OK clicks the ringed button and Back hides the bar (EXPERIENCE W1, W5, W10, W11). OK on the button of the audio and subtitle, episodes or speed
// panel opens Netflix's panel (a click, or the pointer arriving for the episodes and the speed), an inset ring walks its items, OK picks one, and
// Back closes the panel and brings the ring back to its button; a panel Netflix closes gives the ring back to its button too (W3–W5, W7). ↑ on the row
// puts the ring on the timeline, ←/→ and OK there are the player keys, and ↓ brings the ring back to its button (W1, W11); OK on the volume opens its
// slider, whose ↑/↓ press it one step (W3, 13.8). ↑ outside the bar and the panel does nothing, so the trusted keys stay `Space` and the side arrows
// (W2). ↓ puts the ring on the control used last for the same title (a series or a film, by its id), and on play/pause without it (W1, 13.9); the page
// remembers it for the life of the document only. Leaving the app (`onPause`, W8) hides the bar with its ring as it closes a panel.
// The order is overlay > panel > bar > prompt > player (W6).
// Zatrzymanie przy opuszczeniu należy do PageRuntime, a driver mówi tylko, gdzie wideo ruszy samo (`holdsPause`). Na `search` otwarcie OSK bez pola oddaje fokus polu wyszukiwania (`onOskOpened`, DW-299). Po zamknięciu OSK z polem driver zdejmuje fokus z pola i stawia ring na wynikach (`onOskClosed`); zamknięcie bez pola przywraca ring w silniku fokusu. Fakt `textFocus`, styl pola i zawieszenie ringu należą do PageRuntime. Samo wpisywanie należy do epic-osk.
// Ekran błędu na `/watch/<id>` przeładowuje ten adres przez `reloadPaused`: ponowne wejście odzyskuje odcinek (pomiar S8), a nowy dokument stoi do OK. Ring na głównej akcji zostaje, bo reload może odmówić.
// Metadane faktu `playback` czyta z modelu odtwarzacza na `window`, bo tytułu w DOM nie ma przy ukrytych kontrolkach (pomiar); stan i pozycja należą do PageRuntime.
// Przed zamknięciem driver mówi tylko, dokąd przejść (`closePath`): zejście z `/watch` trzyma ekran planu krócej (S2, S4), a znacznik i `closeReady` należą do PageRuntime.
// Under the address `/watch` (also while it loads) `onScreen` and `onTick` keep one constructed sheet that hides the document scrollbar,
// and disable it elsewhere (`watch-scrollbar.ts`).
import type { PageScreen } from '../../../contracts/generated/page-screen';
import type { PlaybackInfo, ServiceDriver } from '../../runtime/driver';
import type { FocusEngine, FocusRow } from '../../runtime/focus';
import { BUTTON, overlayButtons, overlayMain, PROMPTS, shownOnWatch, WATCH_VIEW, withoutScroll, type ActionTarget } from './watch-dom';
import { barAction, barHasRing, barPending, dropBar, rememberedSlot, resetBar, ringBarButton, showBar, syncBar } from './watch-bar-controller';
import { closeOpenPanels, closePanel, dropPanelRing, giveUpOpening, openPanel, panelAction, resetPanel, syncPanel } from './watch-panel-controller';
import { panelKindOf } from './watch-panel-kinds';
import { syncScrollbar } from './watch-scrollbar';

const ROW = '[data-uia^="carousel-row-section"]';
const CARD = 'a[data-uia$="-card"]';
const MODAL = '[data-uia="modal-motion-container-DETAIL_MODAL"]';
const CLOSE = '[data-uia="previewModal-closebtn"]';
const ACTIONS = `[data-uia="play-button"], [data-uia="add-to-my-list"], [data-uia="thumbs-rate-button"], [data-uia^="audio-toggle"], ${CLOSE}`;
const CONTENT = '[data-uia="dropdown-toggle"], [data-uia="titleCard--container"]:not([tabindex="-1"]), [data-uia="section-expand"]';
const CARD_ITEM = '[data-uia="titleCard--container"]';
const OPEN_TOGGLE = '[data-uia="dropdown-toggle"][aria-expanded="true"]';
const MENU_ITEM = 'ul[data-uia="dropdown-menu"] li[data-uia="dropdown-menu-item"]';
const NAV = '[data-uia="navigation"]';
const ICON = '[data-uia="navigation+actions+search+icon"]';
const FIELD = 'input[data-uia="navigation+actions+search+input"]';
// The profile icon is the last target of the header row (document order). Netflix opens its menu, a popup without targets, on a click and on a hover
// (measured 2026-10-31), so OK on it never clicks: it goes to the profile gate by address (AD-6, "Zmiana profilu").
const PROFILE = '[data-uia="navigation+profile-menu+trigger"]';
const PROFILES_GATE_PATH = '/ProfilesGate';
// Allow list: the logo, the bell, the kids profile and `submit` open popups without targets or duplicate other targets (measured).
const HEADER_ITEMS = `a[data-uia^="nav-"], ${ICON}, ${FIELD}, ${PROFILE}`;
const SUGGESTION = 'a[data-uia="search-suggestion-item-link"]';
const GALLERY = '[data-uia="gallery"]';
// Elementy treści modalu i karty wyników w jednym wierszu różnią się w pionie o mniej niż to.
const SAME_LINE_PX = 8;

const TILE = 'button[data-uia^="profile-selector+tile-"]';
const ERROR_ACTION = '.error-page--content--buttons button';
const LOGIN_ACTION = 'button[data-uia="continue-button"]';
// `data-uia` kafelka zawiera identyfikator profilu, więc wartość zostaje w `localStorage` strony, a nie idzie do logów ani fixture'ów.
const LAST_PROFILE_KEY = 'ms-netflix-last-profile';

// Pomiar z 2026-10-31 (plan wpisu 8): `.error-page` i widoki błędu nie występują na zdrowych ekranach, a `[class*="error"]`
// złapałby `grecaptcha-error` na logowaniu. `navigation` jest też na bramce, więc stronę członka odróżnia tylko `nav-home`.
const ERROR = '.error-page, .nfp-fatal-error-view, .watch-video--error-view';
const GATE = '[data-uia="profile-gate-screen"], [data-uia="profile-selector"]';
const MEMBER_PAGE = 'a[data-uia="nav-home"]';
const LANGUAGE_PREFIX = /^\/[a-z]{2}(-[a-z]{2})?(?=\/|$)/i;
const WATCH_PATH = /^\/watch(\/|$)/i;
const WATCH_ID = /^\/watch\/(\d+)/i;
const TITLE_PATH = /^\/title(\/|$)/i;
const SEARCH_PATH = /^\/search(\/|$)/i;
const BROWSE_PATH = /^\/(browse|latest|games)(\/|$)/i;

const LIMIT = /too many (people|devices|screens)|more (devices|screens)|in use on (too many|another)|zbyt wiel\p{L}* (os|urządz|ekran)|zbyt dużo (os|urządz|ekran)|limit (ekran|urządze)/iu;
// Klawisze przepuszczone do odtwarzacza. `Space`, a nie `video.pause()`: ten sam kanał co strzałki.
const WATCH_KEYS = { ok: 'Space', left: 'ArrowLeft', right: 'ArrowRight' } as const;

/**
 * The player keys on `watch`: OK plays a stopped video with no key and pauses a playing one, ←/→ seek. The one way these keys go, for watching and
 * for the timeline of the control bar (AD-6 "Oś czasu": "jak przy oglądaniu"), so the two cannot differ.
 */
function playerAction(key: 'ok' | 'left' | 'right', document: Document, trustedKey: (key: string) => void): ActionTarget {
  const video = document.querySelector('video');
  if (key === 'ok' && video !== null && video.paused && !video.ended) {
    // Odrzucone `play()`, np. autoplay bez gestu, nie wychodzi na stronę, a OK idzie klawiszem, bo kolejne OK trafiłoby w tę samą gałąź.
    // `AbortError` to `play()` przerwane przez `pause()`: drugie OK albo wyjście z aplikacji już zdecydowało, a klawisz cofnąłby tę decyzję.
    Promise.resolve(video.play()).catch((error: unknown) => {
      if ((error as { name?: unknown } | null)?.name !== 'AbortError') trustedKey('Space');
    });
    return 'player';
  }
  trustedKey(WATCH_KEYS[key]);
  return 'player';
}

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

function pathOf(location: { readonly pathname: string }): string {
  return location.pathname.replace(LANGUAGE_PREFIX, '') || '/';
}

/** Elementy o tym samym `top` z tolerancją `SAME_LINE_PX`, po jednym rzędzie na wiersz, od góry. */
function lineRows(elements: Iterable<HTMLElement>): FocusRow[] {
  const lines: Array<{ top: number; items: HTMLElement[] }> = [];
  for (const item of elements) {
    const { top } = item.getBoundingClientRect();
    const line = lines.find((candidate) => Math.abs(candidate.top - top) <= SAME_LINE_PX);
    if (line) line.items.push(item);
    else lines.push({ top, items: [item] });
  }
  lines.sort((a, b) => a.top - b.top);
  return lines.map(({ items }) => ({ key: items[0]!, items }));
}

const NUMBER = String.raw`[+-]?(?:\d+\.?\d*|\.\d+)(?:e[+-]?\d+)?`;
const LENGTH = new RegExp(`^(${NUMBER})(px|%)?$`, 'i');
const CALC_TERM = new RegExp(String.raw`^\s*([+-])?\s*(${NUMBER})(px|%)\s*`, 'i');
const TRANSFORM = /^([a-z0-9]+)\((.*)\)$/i;

/** Długość w px: `px`, `%` szerokości elementu albo `calc()` z samych takich składników; `0` bez jednostki też. Reszta to `null`. */
function lengthPx(value: string, width: number): number | null {
  const plain = LENGTH.exec(value);
  if (plain !== null) {
    const amount = Number(plain[1]);
    if (plain[2] === undefined) return amount === 0 ? 0 : null;
    return plain[2] === '%' ? (amount * width) / 100 : amount;
  }
  const calc = /^calc\((.*)\)$/i.exec(value);
  if (calc === null) return null;
  let rest = calc[1]!;
  let total = 0;
  for (let first = true; rest.trim() !== ''; first = false) {
    const term = CALC_TERM.exec(rest);
    // Po pierwszym składniku znak jest działaniem i musi go mieć każdy kolejny.
    if (term === null || (!first && term[1] === undefined)) return null;
    const amount = Number(term[2]) * (term[1] === '-' ? -1 : 1);
    total += term[3] === '%' ? (amount * width) / 100 : amount;
    rest = rest.slice(term[0].length);
  }
  return total;
}

/**
 * Przesunięcie w poziomie zapisu `transform` w px, a `width` to szerokość elementu dla `%`. `none` i pusty zapis to 0, `matrix` i
 * `matrix3d` dają swoje przesunięcie, a `translate`, `translateX` i `translate3d` pierwszy argument. Każdy inny zapis to `null`.
 */
export function translateXPx(value: string, width: number): number | null {
  const text = value.trim();
  if (text === '' || text === 'none') return 0;
  const call = TRANSFORM.exec(text);
  // Nawias w argumentach wolno tylko jako `calc()`: dwie funkcje obok siebie to złożenie, którego nie liczymy.
  if (call === null || /\)\s*[a-z]/i.test(call[2]!)) return null;
  const name = call[1]!.toLowerCase();
  const args = call[2]!.split(',').map((arg) => arg.trim());
  if (name === 'matrix' || name === 'matrix3d') {
    const numbers = args.map(Number);
    if (numbers.length !== (name === 'matrix' ? 6 : 16) || args.some((arg) => arg === '') || numbers.some((number) => !Number.isFinite(number))) return null;
    return numbers[name === 'matrix' ? 4 : 12]!;
  }
  const counts: Record<string, readonly number[]> = { translatex: [1], translate: [1, 2], translate3d: [3] };
  if (!counts[name]?.includes(args.length)) return null;
  return lengthPx(args[0]!, width);
}

// Bez typu `CSSTransition`, bo jsdom go nie ma: animacja przejścia to ta z `transitionProperty`.
interface MaybeTransition {
  readonly playState?: unknown;
  readonly transitionProperty?: unknown;
  readonly effect?: { readonly target?: unknown } | null;
}

/** Tor karuzeli: element z kartami w środku; przejście `transform` samej karty (np. powiększenie) nie jest przewijaniem. */
function isTrack(target: unknown): target is HTMLElement {
  const element = target as Partial<HTMLElement> | null | undefined;
  return typeof element?.querySelector === 'function' && typeof element.style?.transform === 'string' && element.querySelector(CARD) !== null;
}

/**
 * Reszta drogi przewijania rzędu w px: Netflix przesuwa tor kart przejściem CSS na `transform`, a inline `style.transform`
 * toru to już wartość końcowa (pomiar z 2026-11-06, zgodność do 0,03 px od pierwszej klatki). `0`, gdy `getAnimations` jest,
 * a żaden tor z kartami się nie przesuwa (rząd stoi). `null`, gdy nie wiadomo: bez `getAnimations`, z więcej niż jednym
 * przesuwanym torem, z pustą wartością końcową albo z zapisem, którego nie da się przeliczyć.
 */
function carouselTravel(section: Element): number | null {
  try {
    const getAnimations = (section as Partial<Pick<Element, 'getAnimations'>>).getAnimations;
    if (typeof getAnimations !== 'function') return null;
    const animations: unknown = getAnimations.call(section, { subtree: true });
    const view = section.ownerDocument.defaultView;
    if (!Array.isArray(animations) || view === null) return null;
    const scrolls = (animations as readonly MaybeTransition[]).filter(
      (animation) => animation.playState === 'running' && animation.transitionProperty === 'transform' && isTrack(animation.effect?.target),
    );
    if (scrolls.length === 0) return 0;
    if (scrolls.length !== 1) return null;
    const target = scrolls[0]!.effect!.target as HTMLElement;
    // Pusty zapis inline w trakcie przejścia to nie koniec w 0, tylko koniec, którego nie znamy.
    if (target.style.transform.trim() === '') return null;
    const width = target.offsetWidth;
    const end = translateXPx(target.style.transform, width);
    const now = translateXPx(view.getComputedStyle(target).transform, width);
    return end === null || now === null ? null : end - now;
  } catch {
    return null;
  }
}

/**
 * Rząd kołowy (np. 8 tytułów `progress-card`) Netflix po końcu przejścia przestawia bez animacji o cały cykl: element z ringiem
 * wylatuje poza ekran, a ten sam tytuł (`href`) stoi teraz w innym elemencie (dowody 20261106-004233). Ring idzie za tytułem tylko
 * w spoczynku (`travel` dokładnie 0) i tylko do jedynej innej karty tego rzędu z tym `href` na ekranie. `set` nie rusza kotwicy.
 */
function followTwin(document: Document, focus: FocusEngine): void {
  const ringed = focus.current();
  if (ringed === null || !ringed.matches(CARD) || focus.isInView(ringed)) return;
  const section = ringed.closest(ROW);
  const href = ringed.getAttribute('href');
  if (section === null || href === null || carouselTravel(section) !== 0) return;
  const twins = Array.from(section.querySelectorAll<HTMLElement>(CARD)).filter((card) => card !== ringed && card.getAttribute('href') === href && focus.isInView(card));
  // Z rzędami, żeby ring na bliźniaku też wrócił po przerysowaniu (`recover`).
  if (twins.length === 1) focus.set(twins[0]!, carouselRows(document));
}

function carouselRows(document: Document): FocusRow[] {
  return Array.from(document.querySelectorAll(ROW), (section) => ({
    key: section,
    items: Array.from(section.querySelectorAll<HTMLElement>(CARD)),
    // Karuzela to `transform` na przodku, więc działa tylko klik przycisku, także przy `opacity: 0` (pomiar).
    page(delta: -1 | 1) {
      const button = section.querySelector<HTMLElement>(`[data-uia="carousel-hawkins-${delta > 0 ? 'right' : 'left'}-button"]`);
      if (button === null || button.getBoundingClientRect().width <= 0) return false;
      button.click();
      return true;
    },
    // Krótki rząd Netflix przesuwa o mniej niż stronę, bo staje na końcu rzędu (DW-94), więc silnik bierze miejsce spoczynku z animacji.
    travel: () => carouselTravel(section),
    // Netflix przerysowuje rząd nowymi elementami z tymi samymi `href` (dowody 20261106-222235): po nim ring wraca na tytuł.
    identity: (card: HTMLElement) => card.getAttribute('href'),
  }));
}

function headerRows(document: Document): FocusRow[] {
  const nav = document.querySelector(NAV);
  if (nav === null) return [];
  // Ukryte pole albo ukryta ikona zachowują rozmiar, więc `isInView` silnika ich nie odsieje (pomiar).
  const items = Array.from(nav.querySelectorAll<HTMLElement>(HEADER_ITEMS)).filter((item) => document.defaultView?.getComputedStyle(item).visibility !== 'hidden');
  return [{ key: nav, items }];
}

/** Bez ringu na liście silnik bierze najnowszą kotwicę albo pierwszy widoczny cel, więc pierwszy klawisz trafia w karty, a bez nich w propozycje i nagłówek. */
function pageRows(document: Document, ringed: HTMLElement | null): FocusRow[] {
  const header = headerRows(document);
  const suggestions = lineRows(document.querySelectorAll<HTMLElement>(SUGGESTION));
  const carousels = carouselRows(document);
  const results = lineRows(document.querySelectorAll<HTMLElement>(`${GALLERY} ${CARD}`));
  const rows = [...header, ...suggestions, ...carousels, ...results];
  return ringed !== null && rows.some((row) => row.items.includes(ringed)) ? rows : [...carousels, ...results, ...suggestions, ...header];
}

/**
 * A card of a row or of the results, or a suggestion, in view as `focus.isInView` sees it (width > 0 and within the horizontal bounds of the
 * window; the vertical position is not checked, as in `enter`): the targets an OK without a ring enters before the header.
 */
function contentInView(document: Document, focus: FocusEngine): boolean {
  const items = document.querySelectorAll<HTMLElement>(`${ROW} ${CARD}, ${GALLERY} ${CARD}, ${SUGGESTION}`);
  return Array.from(items).some((item) => focus.isInView(item));
}

/** `ring` when the key placed, moved or restored the ring on an element, `none` when it stayed where it was. */
function ringResult(focus: FocusEngine, before: HTMLElement | null): ActionTarget {
  const now = focus.current();
  return now !== null && now !== before ? 'ring' : 'none';
}

/** Kind of the element an OK clicks outside `watch` and the sole-target screens; only the kind leaves the page (AD-6). */
function clickTarget(element: HTMLElement, modal: Element | null): ActionTarget {
  if (modal !== null) return element.matches(ACTIONS) && element.closest(CARD_ITEM) === null ? 'modalAction' : 'modalContent';
  if (element.matches(CARD)) return 'card';
  return element.closest(NAV) !== null ? 'header' : 'other';
}

/** Ring opuścił pole z fokusem DOM, więc pole ma go oddać; ring stojący na polu zostawia go w spokoju. */
function releaseField(document: Document, focus: FocusEngine): void {
  const active = document.activeElement as HTMLElement | null;
  if (active?.matches(FIELD) && focus.current() !== active) active.blur();
}

function modalRows(modal: Element): FocusRow[] {
  // Otwarte menu sezonów: toggle i pod nim pozycje, po jednej w rzędzie. Toggle to wyjście bez wyboru, bo OK na nim zamyka menu.
  // `set` przewija listę, gdy się nie mieści.
  const toggle = modal.querySelector<HTMLElement>(OPEN_TOGGLE);
  if (toggle) return [toggle, ...modal.querySelectorAll<HTMLElement>(MENU_ITEM)].map((item) => ({ key: item, items: [item] }));

  const actions = Array.from(modal.querySelectorAll<HTMLElement>(ACTIONS)).filter((action) => action.closest(CARD_ITEM) === null);

  return [{ key: modal, items: actions }, ...lineRows(modal.querySelectorAll<HTMLElement>(CONTENT))];
}

// Karta kliknięta przez OK: po zamknięciu modalu ring wraca na nią, a nie na początek strony.
let clicked: HTMLElement | null = null;
// Każdy dokument ma własny bundle, więc to pierwszy `screen` tego dokumentu.
let firstScreen = true;
// Ostatni `screen`: nierozpoznana strona po terminie to `error`, a `recognizeScreen` dalej daje na niej `null`.
let reported: PageScreen['name'] | null = null;
let remembering = false;
// Przycisk `watch`, na którym ring postawił ten driver: tylko z niego ring schodzi sam.
let promptRing: HTMLElement | null = null;
// Przyciski nakładki `watch` z ostatniego odczytu: ring schodzi sam tylko z nich.
let overlaySeen: readonly HTMLElement[] = [];
function lastProfile(document: Document): string | null {
  try {
    return document.defaultView?.localStorage.getItem(LAST_PROFILE_KEY) ?? null;
  } catch {
    return null;
  }
}

/** Capture na `document`, przed handlerem Netflixa: OK i fizyczna mysz idą tą samą ścieżką. */
function rememberProfiles(document: Document): void {
  if (remembering) return;
  remembering = true;
  document.addEventListener(
    'click',
    (event) => {
      const tile = (event.target as Partial<Element> | null)?.closest?.(TILE);
      if (!tile) return;
      try {
        document.defaultView?.localStorage.setItem(LAST_PROFILE_KEY, tile.getAttribute('data-uia')!);
      } catch {
        // Bez zapisu bramka startuje od pierwszego kafelka.
      }
    },
    true,
  );
}

/** Linki nie są główną akcją: logo jest pierwszym `a` w dokumencie. */
function mainAction(document: Document, focus: FocusEngine): HTMLElement | null {
  const firstInView = (root: ParentNode, selector: string) => Array.from(root.querySelectorAll<HTMLElement>(selector)).find((item) => focus.isInView(item)) ?? null;
  const error = document.querySelector(ERROR);
  if (error) {
    // Tylko pierwszy: drugi przycisk `--buttons` prowadzi na zewnętrzny adres, więc nie zastępuje głównej akcji poza ekranem.
    const main = error.querySelector<HTMLElement>(ERROR_ACTION);
    if (main) return focus.isInView(main) ? main : null;
    return firstInView(error, BUTTON);
  }
  // Strona członka ma w treści `play-video-button`, a klik nie może go trafić.
  if (document.querySelector(MEMBER_PAGE)) return null;
  return firstInView(document, LOGIN_ACTION) ?? firstInView(document, BUTTON);
}

/** Jedyne cele fokusu na tym ekranie albo `null`, gdy ekran ich nie zawęża i działają zwykłe rzędy. */
function soleTargets(document: Document, focus: FocusEngine): HTMLElement[] | null {
  const screen = netflixDriver.recognizeScreen({ document, location: document.location })?.name ?? reported;
  if (screen === 'profiles') {
    const tiles = Array.from(document.querySelectorAll<HTMLElement>(TILE));
    return tiles.length > 0 ? tiles : null;
  }
  if (screen === 'limit' || screen === 'error') {
    const main = mainAction(document, focus);
    return main ? [main] : null;
  }
  return null;
}

/** Ekran to `recognizeScreen`, potem ostatni `screen`, a bez obu `error`. */
function screenName(document: Document): PageScreen['name'] {
  const name = netflixDriver.recognizeScreen({ document, location: document.location })?.name;
  // `/watch` przed `WATCH_VIEW`: tytuł się ładuje, a `root` zostawiłby go za shellem. Zgłoszony `error` albo `limit` dalej wychodzi.
  if (name === undefined && WATCH_PATH.test(pathOf(document.location)) && reported !== 'error' && reported !== 'limit') return 'watch';
  return name ?? reported ?? 'error';
}

function preferred(document: Document, targets: readonly HTMLElement[]): HTMLElement {
  const remembered = lastProfile(document);
  return targets.find((target) => target.getAttribute('data-uia') === remembered) ?? targets[0]!;
}

/** Ring opuszcza pole z fokusem DOM także tutaj, bo inaczej pole zostaje z fokusem i bez ringu. */
function ringTarget(document: Document, focus: FocusEngine, targets: readonly HTMLElement[]): void {
  focus.set(preferred(document, targets));
  releaseField(document, focus);
}

function visiblePrompt(document: Document, focus: FocusEngine): HTMLElement | null {
  const view = document.querySelector(WATCH_VIEW);
  if (view === null) return null;
  return Array.from(view.querySelectorAll<HTMLElement>(PROMPTS)).find((prompt) => shownOnWatch(document, focus, prompt)) ?? null;
}

function ringInPlace(focus: FocusEngine, prompt: HTMLElement): void {
  if (focus.current() === prompt) return;
  withoutScroll([prompt], () => focus.set(prompt));
}

/**
 * Ring idzie za widocznym przyciskiem; bez przycisku schodzi tylko z tego, który postawił driver. With the panel open or the ring on the control
 * bar the ring stays there (W6): the prompt is only remembered, so closing the panel or hiding the bar puts the ring on it.
 */
function syncPrompt(document: Document, focus: FocusEngine): HTMLElement | null {
  const prompt = visiblePrompt(document, focus);
  if (openPanel(document) === null && !barHasRing(document, focus)) {
    if (prompt !== null) ringInPlace(focus, prompt);
    else if (promptRing !== null && focus.current() === promptRing) focus.set(null);
  }
  promptRing = prompt;
  return prompt;
}

/**
 * Ring na nakładce stoi na jednym z jej przycisków: spoza nich idzie na główną akcję. Bez nakładki schodzi tylko z przycisku,
 * który był w niej przy ostatnim odczycie, więc ring z innego źródła zostaje.
 */
function syncOverlay(document: Document, focus: FocusEngine): readonly HTMLElement[] {
  const buttons = overlayButtons(document, focus);
  const ringed = focus.current();
  if (buttons.length > 0) {
    if (ringed === null || !buttons.includes(ringed)) ringInPlace(focus, overlayMain(buttons));
  } else if (ringed !== null && overlaySeen.includes(ringed)) focus.set(null);
  overlaySeen = buttons;
  return buttons;
}

function dropOverlay(focus: FocusEngine): void {
  const ringed = focus.current();
  if (ringed !== null && overlaySeen.includes(ringed)) focus.set(null);
  overlaySeen = [];
}

// Nieudokumentowane API, więc wszystkie pola są niepewne: typy lokalne, bez założeń o kształcie.
interface PlayerEpisode {
  readonly id?: unknown;
  readonly seq?: unknown;
}

interface PlayerSeason {
  readonly seq?: unknown;
  readonly episodes?: readonly PlayerEpisode[];
}

interface PlayerVideo {
  readonly type?: unknown;
  readonly title?: unknown;
  readonly id?: unknown;
  readonly currentEpisode?: unknown;
  readonly seasons?: readonly PlayerSeason[];
}

// The player API of the same model: a session's player knows which title it plays (measurement 2026-11-09, ticket 12.4).
interface PlayerApi {
  readonly videoPlayer?: {
    getAllPlayerSessionIds?(): unknown;
    getVideoPlayerBySessionId?(sessionId: string): { getMovieId?(): unknown } | null | undefined;
  };
}

interface PlayerApp {
  getState?(): { readonly videoPlayer?: { readonly videoMetadata?: Readonly<Record<string, { readonly _metadataObject?: { readonly video?: PlayerVideo } }>> } };
  getAPI?(): PlayerApi | null | undefined;
}

interface NetflixWindow {
  readonly netflix?: {
    readonly appContext?: {
      readonly state?: {
        readonly playerApp?: PlayerApp;
      };
    };
  };
}

function textOrNull(value: unknown): string | null {
  return typeof value === 'string' && value.trim() !== '' ? value : null;
}

/** Identyfikator z modelu to liczba albo tekst; host dostaje tekst. */
function idOrNull(value: unknown): string | null {
  return typeof value === 'number' ? String(value) : textOrNull(value);
}

function seqOrNull(value: unknown): number | null {
  return typeof value === 'number' && Number.isInteger(value) && value >= 1 ? value : null;
}

function listOf<T>(value: readonly T[] | undefined): readonly T[] {
  return Array.isArray(value) ? (value as readonly T[]) : [];
}

/** Numery odcinka albo `null`, gdy odcinka nie ma w `seasons` albo jego `seq` jest zły. Model nie mówi o niewyemitowanych, więc `lastInSeason` to ostatni znany. */
function episodePlace(video: PlayerVideo, videoId: string): Pick<PlaybackInfo, 'season' | 'episode' | 'lastInSeason'> {
  for (const season of listOf(video.seasons)) {
    const episodes = listOf(season.episodes);
    const found = episodes.find((candidate) => String(candidate.id) === videoId);
    if (found === undefined) continue;
    const seasonNumber = seqOrNull(season.seq);
    const episodeNumber = seqOrNull(found.seq);
    if (seasonNumber === null || episodeNumber === null) break;
    return { season: seasonNumber, episode: episodeNumber, lastInSeason: episodes.every((other) => (seqOrNull(other.seq) ?? 0) <= episodeNumber) };
  }
  return { season: null, episode: null, lastInSeason: null };
}

/**
 * Id of the title the `watch…` player session plays, or `null` when no such session knows its title yet or two of them name different titles.
 * Other sessions (e.g. a preview) are not playback. Same session convention as the live checks (`ids.find((i) => i.indexOf('watch') === 0)`).
 */
function playingTitleId(playerApp: PlayerApp): string | null {
  const player = playerApp.getAPI?.()?.videoPlayer;
  const sessions: unknown = player?.getAllPlayerSessionIds?.();
  if (player === undefined || !Array.isArray(sessions)) return null;
  let found: string | null = null;
  for (const session of sessions as readonly unknown[]) {
    if (typeof session !== 'string' || session.indexOf('watch') !== 0) continue;
    const id = idOrNull(player.getVideoPlayerBySessionId?.(session)?.getMovieId?.());
    if (id === null) continue;
    if (found !== null && found !== id) return null;
    found = id;
  }
  return found;
}

/**
 * The key of the title on the screen for the memory of the bar (W1, 13.9): the id of the series, or of the film. A text of the title is content (AD-13),
 * and the next episode of a series keeps the id. `null` without a player model: the bar then neither keeps nor uses a memory.
 */
function titleKey(document: Document): string | null {
  const info = netflixDriver.playbackInfo?.({ document, location: document.location });
  if (info === null || info === undefined) return null;
  return info.seriesId ?? info.videoId ?? null;
}

export const netflixDriver: ServiceDriver = {
  // Pierwsze dopasowanie wygrywa. Tekst `body` czytamy tylko na `/watch` bez `video`, czyli w ładowaniu i na ekranie, którego
  // struktury nie znamy: tytuł ze zdaniem limitu może dać chwilowe `limit`, które znika po starcie `video`.
  recognizeScreen({ document, location }) {
    const path = pathOf(location);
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

  onAction(key, { document, focus, trustedKey, navigate }, repeat) {
    const targets = soleTargets(document, focus);
    if (targets !== null) {
      const onTarget = focus.current();
      // Ring spoza listy tylko wraca na listę: OK nie kliknie elementu, którego użytkownik już nie widzi.
      if (onTarget === null || !targets.includes(onTarget)) {
        ringTarget(document, focus, targets);
        return 'ring';
      }
      if (key === 'ok') {
        onTarget.click();
        return onTarget.matches(TILE) ? 'tile' : 'screenAction';
      }
      focus.move([{ key: targets[0]!.parentElement!, items: targets }], key);
      return ringResult(focus, onTarget);
    }

    // Poza przyciskiem ring zostaje nietknięty: odtwarzacz nie ma fokusu wstrzykniętego.
    if (screenName(document) === 'watch') {
      // Bez widoku odtwarzacza nie ma czego pauzować, a klawisz trafiłby w ładującą się stronę.
      if (!document.querySelector(WATCH_VIEW)) return 'none';
      // W6 chain: the interrupting overlay, the panel, the control bar, the skip prompt, then the player keys. Only the player keys at the end are
      // trusted keys (W2); the bar and the panel talk with page events and clicks.
      const panelTarget = panelAction(key, document, focus);
      if (panelTarget !== null) return panelTarget;
      // Before `syncOverlay` and `syncPrompt`: a key without a player channel that only rang an overlay or a prompt the tick had not reached yet is `ring`.
      const before = focus.current();
      // Stan czytany przy klawiszu, a nie z tiku: OK nie kliknie przycisku, który właśnie zniknął, ani nie zapauzuje przy tym, który właśnie się pokazał.
      const overlay = syncOverlay(document, focus);
      if (overlay.length > 0) {
        // W6: the overlay took the ring from the bar, and the bar does not come back after it.
        dropBar(focus);
        // Nakładka może mieć kilka przycisków, więc klawisz spoza nich tylko stawia ring na głównej akcji, a klika dopiero OK z ringiem.
        if (before === null || !overlay.includes(before)) return 'ring';
        if (key === 'ok') {
          before.click();
          return 'overlay';
        }
        withoutScroll(overlay, () => focus.move(lineRows(overlay), key));
        return ringResult(focus, before);
      }
      // The bar before the prompt (W6): with the ring in its row (or waiting for its buttons after ↓) the keys are the bar's, and a prompt
      // that shows meanwhile does not take the ring. ↓ without a ring shows the bar, also over a prompt (W1).
      if (barHasRing(document, focus) || barPending()) {
        return barAction(key, repeat, document, focus, (playerKey) => playerAction(playerKey, document, trustedKey), titleKey(document));
      }
      if (key === 'down') return showBar(document, focus, rememberedSlot(titleKey(document)), true);
      // OK outside the bar: an opening clicked before is given up, as for the keys that move on.
      if (key === 'ok') giveUpOpening(document);
      const prompt = syncPrompt(document, focus);
      if (key === 'ok' && prompt !== null) {
        prompt.click();
        return 'prompt';
      }
      if (key !== 'ok' && key !== 'left' && key !== 'right') return ringResult(focus, before);
      return playerAction(key, document, trustedKey);
    }

    const modal = document.querySelector(MODAL);
    // Before `followTwin` and `recover`: a ring they moved counts as `ring` even when the key then stops at the row edge.
    const before = focus.current();
    // Klawisz po przestawieniu rzędu kołowego rusza od karty z tym samym tytułem na ekranie, a nie od tej, która wyleciała.
    if (!modal && key !== 'ok') followTwin(document, focus);
    // Ring wypadł z DOM z przerysowanym rzędem, a tik jeszcze go nie przywrócił: wraca na kartę tego `href`, zanim klawisz coś zrobi,
    // więc rzędy mają kolejność z ringiem na liście. OK tylko go przywraca, bez kliku: użytkownik nie widział ringu na tej karcie.
    if (!modal && focus.current() === null && focus.recover(carouselRows(document)) && key === 'ok') return 'ring';
    const ringed = focus.current();
    // Ring pod modalem się nie liczy: OK nie kliknie karty, której użytkownik już nie widzi.
    const focused = modal && ringed && !modal.contains(ringed) ? null : ringed;

    if (key === 'ok' && focused !== null) {
      if (focused.matches(FIELD)) {
        if (document.activeElement !== focused) focused.focus();
        return 'field';
      }
      if (focused.matches(PROFILE)) {
        // A click or a hover opens the profile menu, a popup without targets (AD-6), so the driver goes to the profile gate by address.
        navigate(PROFILES_GATE_PATH);
        return 'header';
      }
      const toggle = focused.matches(MENU_ITEM) ? modal?.querySelector<HTMLElement>(OPEN_TOGGLE) : null;
      const field = focused.matches(ICON) ? document.querySelector<HTMLElement>(FIELD) : null;
      const target = clickTarget(focused, modal);
      focused.click();
      // Klik zamyka menu, a ring ma zostać przy nim, a nie zacząć od początku modalu.
      if (toggle) focus.set(toggle);
      // Po kliku ikony Netflix sam odsłania pole i daje mu fokus (pomiar), a gdy nie da, kolejne OK wchodzi w pole.
      if (field) focus.set(field);
      if (modal || !focused.matches(CARD)) return target;
      clicked = focused;
      // Modal pojawia się później i przykrywa kartę, a ring nie może zostać pod nim do czasu `onScreen`.
      focus.set(null);
      return target;
    }

    if (!modal) {
      const remembered = clicked;
      clicked = null;
      if (focused === null && remembered !== null && focus.isInView(remembered)) {
        focus.set(remembered, carouselRows(document));
        releaseField(document, focus);
        return 'ring';
      }
    }

    // On `browse` the first OK without a ring waits for the content: before the cards are drawn it would ring the header, and the next OK
    // would click "Home" (ticket 12.1, slow Netflix). An arrow still enters the header, so the user can reach it on a page without rows.
    if (!modal && key === 'ok' && focused === null && screenName(document) === 'browse' && !contentInView(document, focus)) return 'none';

    // OK bez fokusu to wejście jak strzałka, bez kliku: `move` bez ringu na liście tylko stawia ring.
    focus.move(modal ? modalRows(modal) : pageRows(document, focused), key === 'ok' ? 'up' : key);
    releaseField(document, focus);
    return ringResult(focus, before);
  },

  onScreen({ name }, { document, focus, reloadPaused }) {
    syncScrollbar(document, WATCH_PATH.test(pathOf(document.location)));
    // Świeży dokument `/search` Netflix sam fokusuje pole (pomiar), a pilot ma wtedy wejść klawiszem. Zmiana z `browse` na `search`
    // w trakcie wpisywania nie jest pierwszym ekranem, więc pole tam zostaje. Fokus, który Netflix da polu dopiero po tym `screen`,
    // też zostaje (AD-6: prawdziwe `textFocus{active:true}`, a w epic-osk R1 otwiera OSK bez OK); schodzi z pierwszą strzałką.
    if (firstScreen && name === 'search') {
      const active = document.activeElement as HTMLElement | null;
      if (active?.matches(FIELD)) active.blur();
    }
    firstScreen = false;
    const previous = reported;
    reported = name;

    // `error` z terminu nie ma elementu `ERROR` i nie jest ekranem błędu: odtwarzacz może się jeszcze ładować. Ścieżka z prefiksem języka, bo to adres tej strony.
    if (name === 'error' && WATCH_ID.test(pathOf(document.location)) && netflixDriver.recognizeScreen({ document, location: document.location })?.name === 'error') {
      reloadPaused(document.location.pathname);
    }

    // Tik działa tylko na `watch`, więc po wyjściu nikt inny nie zdejmie ringu z przycisku.
    if (previous === 'watch' && name !== 'watch') {
      if (promptRing !== null && focus.current() === promptRing) focus.set(null);
      promptRing = null;
      resetPanel(focus);
      resetBar(focus);
    }
    // Bez warunku na `previous`: klawisz na `/watch` przed pierwszym `screen` `watch` też stawia ring na nakładce (`screenName`).
    if (name !== 'watch') dropOverlay(focus);

    if (name === 'profiles') {
      rememberProfiles(document);
      // Karta sprzed bramki należy do strony, której już nie ma, a po wyborze profilu nie ma wracać ring.
      clicked = null;
    }
    const targets = soleTargets(document, focus);
    if (targets !== null) {
      const onTarget = focus.current();
      // Bfcache wysyła `screen` jeszcze raz, a ring przesunięty przez użytkownika ma zostać.
      if (onTarget === null || !targets.includes(onTarget)) ringTarget(document, focus, targets);
      return;
    }
    // Ring z bramki albo ekranu błędu nie może przejść na następny ekran: OK kliknąłby przycisk odtwarzacza albo treści.
    if (previous === 'profiles' || previous === 'limit' || previous === 'error') focus.set(null);

    const modal = document.querySelector(MODAL);
    if (modal) {
      const ringed = focus.current();
      if ((name === 'modal' || name === 'title') && !(ringed && modal.contains(ringed))) focus.move(modalRows(modal), 'up');
      return;
    }

    if ((name === 'browse' || name === 'search') && focus.current() === null && clicked !== null && focus.isInView(clicked)) {
      focus.set(clicked, carouselRows(document));
      clicked = null;
    }
  },

  // Pokazanie przycisku to zmiana klasy kontenera, bez mutacji `childList` (pomiar). Poza `watch` i modalem tik sprawdza, czy ring
  // nie został na karcie, którą rząd kołowy wyrzucił poza ekran (`followTwin`), i czy nie wypadł z DOM z przerysowanym rzędem
  // (`recover`: ring wraca na kartę tego samego `href`).
  onTick({ document, focus }) {
    syncScrollbar(document, WATCH_PATH.test(pathOf(document.location)));
    // Nakładka po przycisku i po `limit`/`error`: widok błędu w `WATCH_VIEW` przed swoim `screen` to też przyciski spoza odtwarzacza.
    if (reported === 'watch') {
      // W6 chain: an overlay closes the panel, ends the bar and takes the ring from the prompt; an open panel and the ring on the bar keep the
      // ring from the prompt, and the bar that is gone gives the ring to a shown prompt in the same tick (W5, W7).
      const closedByNetflix = syncPanel(document, focus);
      const overlay = soleTargets(document, focus) === null ? syncOverlay(document, focus) : [];
      if (overlay.length > 0) {
        dropBar(focus);
        return;
      }
      // W7: Netflix closed a panel that had the ring, and the ring goes to the button of that panel while the bar shows it.
      if (closedByNetflix !== null) ringBarButton(document, focus, closedByNetflix);
      syncBar(document, focus);
      syncPrompt(document, focus);
      return;
    }
    if (document.querySelector(MODAL) !== null) return;
    followTwin(document, focus);
    if (focus.current() === null) focus.recover(carouselRows(document));
  },

  // Nierozpoznany dokument przed pierwszym `screen` też wychodzi, poza adresem `/watch`: ekran bez nazwy nie ma czego cofać.
  // Modal znika z DOM ok. 1 s po kliku (pomiar), więc ring schodzi z niego od razu: OK nie kliknie `play-button` znikającej karty, a `onScreen` `browse` wraca na kartę.
  // `title` przechodzi przez `modal`, a `onScreen` stawia tam ring z powrotem; `/title` otwiera tylko adres, nie pilot.
  onBack({ document, focus, history, navigate }) {
    const name = screenName(document);
    if (SCREENS[name].root) return false;
    if (name === 'watch') {
      // W5: Back in the panel only closes it and stays on `watch`; the ring goes to its button in the bar (D2). With an overlay Back leaves as
      // before (W6). Back on the bar hides it with its ring, and the ring goes to a shown prompt; only then does Back leave `watch`.
      const panel = openPanel(document);
      if (panel !== null) {
        const overlay = overlayButtons(document, focus).length > 0;
        closePanel(document, focus, panel);
        if (!overlay) {
          showBar(document, focus, panelKindOf(panel));
          return true;
        }
      }
      // With an overlay that showed since the last tick Back leaves as before (W6): the tick would drop the bar, and the overlay is not the bar's.
      if ((barHasRing(document, focus) || barPending()) && overlayButtons(document, focus).length === 0) {
        dropBar(focus);
        syncPrompt(document, focus);
        return true;
      }
      // Bez historii `back()` nic by nie zrobił, a strona i tak odpowiedziałaby `handled`.
      if (history.length <= 1) navigate('/browse');
      else history.back();
      return true;
    }
    if (name === 'search') {
      const active = document.activeElement as HTMLElement | null;
      if (active?.matches(FIELD)) active.blur();
      focus.set(null);
      clicked = null;
      const home = document.querySelector<HTMLElement>(MEMBER_PAGE);
      if (home) home.click();
      else navigate('/browse');
      return true;
    }
    focus.set(null);
    const close = document.querySelector<HTMLElement>(CLOSE);
    if (close) close.click();
    else navigate('/browse');
    return true;
  },

  // W8: leaving the app with the panel or the bar open ends as without them, so the panel closes before the runtime stops the video, and the ring
  // and the bar go (AD-6 "Schowanie"). Nothing moves the bar after this: the bar Netflix still shows goes away by itself, and OK resumes the video.
  onPause({ document, focus }) {
    // First: `closePanel` forgets the opening, and a clicked one would draw its panel after the user left; the tick closes it then.
    giveUpOpening(document);
    closeOpenPanels(document, focus);
    dropPanelRing(focus);
    dropBar(focus);
  },

  // `/watch` startuje odtwarzanie sam, także po cichym reloadzie w tle, a podgląd na `/browse` nie jest odtwarzaniem do trzymania.
  holdsPause({ location }) {
    return WATCH_PATH.test(pathOf(location));
  },

  // Tylko po adresie: ekran na `/watch` z `error` czy `limit`, `/title`, `/search` i logowanie też wychodzą na `/browse`, a strona z rzędami niczego nie trzyma.
  closePath({ location }) {
    return BROWSE_PATH.test(pathOf(location)) ? null : '/browse';
  },

  // DW-299, AD-8 "Kierunek strony": the keyboard opened with no field (the ring on a result after "Gotowe") gives the focus to the search field, caret at the end, so
  // the field gets `input-active` and `textFocus{true}`, and the host then takes the keyboard to the field ("Pole, które się pojawi"). Nowhere else: no other screen opens the keyboard for a field.
  onOskOpened({ document }) {
    if (screenName(document) !== 'search') return;
    const field = document.querySelector<HTMLInputElement>(FIELD);
    if (field === null || field.getBoundingClientRect().width <= 0) return;
    field.focus();
    const end = field.value.length;
    field.setSelectionRange(end, end);
  },

  // EXPERIENCE J3: po wpisaniu ring stoi na pierwszym wyniku. `set`, a nie `move`, bo najnowsza kotwica rzędu po ponownym wyszukiwaniu z tą samą kartą trafiłaby w stare `x`.
  // `blur`, bo inaczej pole zostaje z fokusem, a OK na nim nic nie robi, więc OSK nie otworzy się ponownie. Wyników może jeszcze nie być: ring wraca wtedy zwykłymi rzędami.
  onOskClosed({ document, focus }) {
    const targets = soleTargets(document, focus);
    if (targets !== null) {
      ringTarget(document, focus, targets);
      return;
    }
    releaseField(document, focus);
    clicked = null;

    const modal = document.querySelector(MODAL);
    if (modal) {
      focus.move(modalRows(modal), 'up');
      return;
    }
    const first = Array.from(document.querySelectorAll<HTMLElement>(`${GALLERY} ${CARD}`)).find((card) => focus.isInView(card));
    if (first !== undefined) focus.set(first);
    else focus.move(pageRows(document, null), 'up');
  },

  // Zaufany klawisz drogi `trustedKey` ma dojść do odtwarzacza, a tutaj nie da się go odróżnić od surowego, więc `/watch` przepuszcza oba.
  passesRawKeys({ location }) {
    return WATCH_PATH.test(pathOf(location));
  },

  // Only `/watch/<id>` is playback: the preview on `/browse` and in the modal has a `<video>` but is not. The address id only gates: a `/watch`
  // loaded from an address carries the series id while the model keys the episode (measurement 2026-11-09, DW-135), so the entry and `videoId`
  // come from the `watch…` player session. Another `type`, e.g. a trailer, has no known `kind`, and a `film` guessed for a series would give a false key.
  playbackInfo({ document, location }) {
    if (!WATCH_ID.test(pathOf(location))) return null;
    try {
      const playerApp = (document.defaultView as NetflixWindow | null)?.netflix?.appContext?.state?.playerApp;
      if (playerApp === undefined) return null;
      const id = playingTitleId(playerApp);
      if (id === null) return null;
      const video = playerApp.getState?.()?.videoPlayer?.videoMetadata?.[id]?._metadataObject?.video;
      if (video === undefined) return null;
      // Ten sam wynik co `screen`: `limit` z tekstu `body` na `/watch` bez `<video>` nie ma elementu `ERROR`, a fakt nie może zostać na `playing`.
      const screen = netflixDriver.recognizeScreen({ document, location })?.name;
      const failed = screen === 'error' || screen === 'limit';
      const title = textOrNull(video.title);
      if (video.type === 'movie') return { title, kind: 'film', videoId: id, seriesId: null, season: null, episode: null, lastInSeason: null, failed };
      if (video.type !== 'show') return null;
      // The fact carries the episode id: `currentEpisode` of the entry, which matches the session's title in the measurement.
      const videoId = idOrNull(video.currentEpisode) ?? id;
      return { title, kind: 'episode', videoId, seriesId: idOrNull(video.id), ...episodePlace(video, videoId), failed };
    } catch {
      return null;
    }
  },
};
