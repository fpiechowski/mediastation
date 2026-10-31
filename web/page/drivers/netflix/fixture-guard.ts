// Strażnik fixture'ów DOM: repo jest publiczne, a zrzut strony Netflixa ma dane konta (CAP-8).
// Lista dozwolona tekstu odrzuca prawdziwy tytuł i nazwę profilu bez znajomości tych nazw.
// Tylko dla testów: nie wchodzi do bundla, bo main.ts go nie importuje.

const FORBIDDEN_ELEMENTS = ['script', 'style', 'noscript', 'iframe', 'object', 'embed', 'link', 'meta', 'base', 'template'];

const FORBIDDEN_ATTRIBUTES = ['style', 'src', 'srcset', 'poster'];

// Atrybuty budowy strony; każdy inny niesie tekst, więc musi przejść ALLOWED_TEXT. `href` ma własny wzorzec.
const STRUCTURAL_ATTRIBUTES = ['data-uia', 'tabindex', 'role', 'aria-hidden', 'aria-modal', 'aria-labelledby', 'type', 'lang', 'class', 'id'];

// Numer i `jbv` do 4 cyfr: prawdziwy identyfikator wideo jest dłuższy.
const ALLOWED_TEXT = /^(Tytuł|Wiersz|Przycisk|Profil|Akcja) \d{1,4}$/;

const ALLOWED_HREF = /^\/[a-z/-]*(\?jbv=\d{1,4})?$/;

const ALLOWED_COMMENT_START = 'Odtworzone ręcznie';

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
      } else if (!STRUCTURAL_ATTRIBUTES.includes(name) && !ALLOWED_TEXT.test(value)) violations.push(`treść spoza listy: atrybut ${name} w ${tag}`);
    }
  }

  const walker = document.createTreeWalker(document, NodeFilter.SHOW_TEXT | NodeFilter.SHOW_COMMENT);
  for (let node = walker.nextNode(); node !== null; node = walker.nextNode()) {
    const text = (node.nodeValue ?? '').trim();
    if (node.nodeType === Node.COMMENT_NODE) {
      if (!text.startsWith(ALLOWED_COMMENT_START)) violations.push('komentarz spoza listy');
    } else if (text !== '' && !ALLOWED_TEXT.test(text)) {
      violations.push(`treść spoza listy: tekst w ${node.parentElement?.localName ?? '?'}`);
    }
  }

  return violations;
}
