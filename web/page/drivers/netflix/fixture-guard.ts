// Strażnik fixture'ów DOM: repo jest publiczne, a zrzut strony Netflixa ma dane konta (CAP-8).
// Lista dozwolona tekstu odrzuca prawdziwy tytuł i nazwę profilu bez znajomości tych nazw.
// Tylko dla testów: nie wchodzi do bundla, bo main.ts go nie importuje.

const FORBIDDEN_ELEMENTS = ['script', 'style', 'noscript', 'iframe', 'object', 'embed', 'link', 'meta', 'base', 'template'];

const FORBIDDEN_ATTRIBUTES = ['style', 'src', 'srcset', 'poster'];

// Przegląd zrzutów z 2026-10-31 (DW-82, DW-83): prawdziwy zrzut ma w atrybutach budowy identyfikatory, zdania i adresy, więc
// każdy z tych atrybutów ma zamknięty zbiór wartości. Atrybut spoza listy niesie tekst, więc musi przejść ALLOWED_TEXT.
const VALUES = (...values: string[]) => (value: string): boolean => values.includes(value);

const CLASS_TOKENS = [
  'error-page',
  'not-found',
  'player',
  'watch-video',
  'watch-video--error-view',
  'watch-video--loading-view',
  'nfp-fatal-error-view',
  'error-page--header',
  'error-page--logo',
  'error-page--content',
  'error-page--content--body',
  'error-page--content--buttons',
  'error-page--content--errorCode',
  'error-page--imageSource',
  'error-page--requestInfo',
];

// Zamknięta lista, bo kształt przepuściłby slug tytułu (`prawdziwy-film-card`) i identyfikator (`title-81234567`).
// To te same wartości, które zostawia `web/scripts/sanitize-fixture.mjs`.
const UIA_VALUES = [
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
  'progress-card',
  'standard-card',
  'episodic-card',
  'ranked-card',
  'cloud-game-card',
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
  'profile-selector+tile-',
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
  'control-nav-back',
  'control-flag',
  'control-play-pause-pause',
  'control-play-pause-play',
  'control-back10',
  'control-forward10',
  'control-volume-medium',
  'control-volume-high',
  'control-volume-low',
  'control-volume-off',
  'control-audio-subtitle',
  'control-speed',
  'control-fullscreen-enter',
  'control-next',
  'control-episodes',
  'player-skip-intro',
  'next-episode-seamless-button',
  'next-episode-seamless-button-draining',
  'watch-credits-seamless-button',
  'watch-video-player-view-minimized',
  'selector-audio-subtitle',
  // Control bar and the panels of episodes, speed and volume (measurement of ticket 13.1, 2026-11-27).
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
];
const UIA_ROW = /^carousel-row-section-\d{1,4}$/;
// A panel item names its language in a real dump, so only a number or `Off` passes (the sanitizer gives these).
// A season item of the episode panel: the sanitizer gives a number, a real dump has the id of the season.
const UIA_SEASON_ITEM = /^season-pane-item-\d{1,2}$/;
const UIA_PANEL_ITEM = /^(audio|subtitle)-item(-selected)?-(Off|\d{1,2})$/;

const ATTRIBUTE_VALUES: Readonly<Record<string, (value: string) => boolean>> = {
  'data-uia': (value) => UIA_VALUES.includes(value) || UIA_ROW.test(value) || UIA_PANEL_ITEM.test(value) || UIA_SEASON_ITEM.test(value),
  class: (value) => value.trim().split(/\s+/).every((token) => CLASS_TOKENS.includes(token)),
  id: VALUES('appMountPoint'),
  role: VALUES('button', 'dialog', 'link', 'menu', 'menuitem', 'option', 'slider'),
  type: VALUES('button', 'text', 'password', 'submit'),
  lang: VALUES('pl', 'en'),
  tabindex: VALUES('-1', '0'),
  'aria-hidden': VALUES('true', 'false'),
  'aria-modal': VALUES('true', 'false'),
  'aria-expanded': VALUES('true', 'false'),
  // The current season and the episode that plays in the episode panel (W3, ticket 13.7): the driver reads them.
  'aria-selected': VALUES('true', 'false'),
};

// Numer i `jbv` do 4 cyfr: prawdziwy identyfikator wideo jest dłuższy.
const ALLOWED_TEXT = /^(Tytuł|Wiersz|Przycisk|Profil|Akcja) \d{1,4}$/;

// Zdania limitu to odtworzenie z S2, S4 i wzorca runnera, nie zmierzony tekst Netflixa. Strażnik przyjmuje je jako tekst w każdym fixture'ze; używa ich `limit.html`.
const LIMIT_SENTENCES = ['Zbyt wiele osób korzysta teraz z Twojego konta.', 'Too many people are using your account right now.'];

const ALLOWED_HREF = /^\/(browse|latest|games|search|login|title\/\d{1,4}|watch\/\d{1,4})?(\?(jbv|q)=\d{1,4})?$/;

// `limit` i `error` są tylko ręczne: oczyszczanie usuwa klasy, po których driver rozpoznaje widok błędu.
const ALLOWED_COMMENTS = [/^Odtworzone ręcznie ze struktury \/(browse|watch|title|search), \d{4}-\d{2}-\d{2}; treść to zastępniki\.$/, /^Zrzut oczyszczony: (profiles|browse|modal|title|search|watch|login), \d{4}-\d{2}-\d{2}\.$/];

// Skan surowego pliku obejmuje też komentarze HTML.
const FORBIDDEN_RAW: ReadonlyArray<readonly [string, RegExp]> = [
  ['authurl', /authurl/i],
  ['reactcontext', /reactcontext/i],
  ['falcorcache', /falcorcache/i],
  ['esn', /\besn\b/i],
  ['nfcdie', /nfcdie/i],
  ['memberguid', /memberguid/i],
  ['userguid', /userguid/i],
  ['ownerguid', /ownerguid/i],
  ['id profilu', /profile-selector\+tile-[a-z0-9]/i],
  ['switch-profile', /switch-profile-/i],
  ['adres http', /https?:\/\//i],
  ['// w href', /href\s*=\s*["']?[^"'\s>]*\/\//i],
  ['data:', /data:/i],
  ['javascript:', /javascript:/i],
  ['adres e-mail', /[a-z0-9._%+-]+@[a-z0-9-]+(\.[a-z0-9-]+)+/i],
  ['nflxso', /nflxso/i],
  ['nflxext', /nflxext/i],
  ['JSON w tekście', /\{"/],
];

/** Nazwane naruszenia; pusta lista to czysty fixture. */
export function findForbidden(html: string): string[] {
  const violations = FORBIDDEN_RAW.filter(([, pattern]) => pattern.test(html)).map(([name]) => `tekst: ${name}`);

  const document = new DOMParser().parseFromString(html, 'text/html');
  for (const element of document.querySelectorAll('*')) {
    const tag = element.localName;
    if (FORBIDDEN_ELEMENTS.includes(tag)) violations.push(`element: ${tag}`);

    for (const { name, value } of element.attributes) {
      if (name.startsWith('on') || FORBIDDEN_ATTRIBUTES.includes(name)) violations.push(`atrybut: ${name} w ${tag}`);
      else if (name === 'href') {
        if (!ALLOWED_HREF.test(value)) violations.push(`href spoza wzorca w ${tag}`);
      } else if (Object.hasOwn(ATTRIBUTE_VALUES, name)) {
        if (!ATTRIBUTE_VALUES[name]!(value)) violations.push(`wartość spoza listy: atrybut ${name} w ${tag}`);
      } else if (!ALLOWED_TEXT.test(value)) violations.push(`treść spoza listy: atrybut ${name} w ${tag}`);
    }
  }

  const walker = document.createTreeWalker(document, NodeFilter.SHOW_TEXT | NodeFilter.SHOW_COMMENT);
  for (let node = walker.nextNode(); node !== null; node = walker.nextNode()) {
    const text = (node.nodeValue ?? '').trim();
    if (node.nodeType === Node.COMMENT_NODE) {
      if (!ALLOWED_COMMENTS.some((pattern) => pattern.test(text))) violations.push('komentarz spoza listy');
    } else if (text !== '' && !ALLOWED_TEXT.test(text) && !LIMIT_SENTENCES.includes(text)) {
      violations.push(`treść spoza listy: tekst w ${node.parentElement?.localName ?? '?'}`);
    }
  }

  return violations;
}
