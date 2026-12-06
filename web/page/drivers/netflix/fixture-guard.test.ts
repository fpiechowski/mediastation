// @vitest-environment jsdom
// Plik jest poza `tsc` (tsconfig.json: exclude), bo potrzebuje API Node bez @types/node. Lista plików idzie z dysku, a nie
// z `import.meta.glob`, więc obejmuje podkatalogi, inne rozszerzenia i fixture'y innych usług, a nowego pliku nie ukryje pamięć Vitesta.
import { readdirSync, readFileSync } from 'node:fs';
import { basename, join, relative, sep } from 'node:path';
import { describe, expect, it } from 'vitest';
import { findForbidden } from './fixture-guard';

const root = join(process.cwd(), 'page/drivers');

// The two files of the L3 harness (AD-19, 4.4): the layout sheet and the list of the fixtures. Only these two names, only directly in `<driver>/fixtures/`.
const HARNESS_FILES = ['layout.css', 'screens.json'];
const isHarnessFile = (path: string): boolean => {
  const parts = path.split(sep);
  return parts.length === 3 && parts[1] === 'fixtures' && HARNESS_FILES.includes(parts[2]!);
};

// Every layout.css under drivers/: the sheet holds only size and place, so no address, no import and no `//`.
const layoutSheets = readdirSync(root, { recursive: true, withFileTypes: true })
  .filter((entry) => entry.isFile() && entry.name === 'layout.css')
  .map((entry) => relative(root, join(entry.parentPath, entry.name)));
/** What a sheet must not hold: a load from the network and a way to hide an element (AD-19). */
function findLayoutProblems(css: string): string[] {
  const problems: string[] = [];
  if (/url\(/i.test(css)) problems.push('url(');
  if (/@import/i.test(css)) problems.push('@import');
  if (css.includes('//')) problems.push('//');
  if (/display\s*:\s*none/i.test(css)) problems.push('display: none');
  if (/visibility/i.test(css)) problems.push('visibility');
  return problems;
}

const fixtures = readdirSync(root, { recursive: true, withFileTypes: true })
  .filter((entry) => entry.isFile())
  .map((entry) => relative(root, join(entry.parentPath, entry.name)))
  // Każdy HTML pod drivers/ może być zrzutem strony, także poza fixtures/, a w fixtures/ liczy się każdy plik.
  // Exception of AD-19: two files of the L3 harness lie directly in `fixtures/` (a closed list of names); any other file is still an error.
  .filter((path) => !isHarnessFile(path))
  .filter((path) => {
    const lower = path.toLowerCase();
    return lower.endsWith('.html') || lower.split(sep).slice(0, -1).includes('fixtures');
  });

const page = (body: string) => `<!doctype html><html lang="pl"><body>${body}</body></html>`;

const HAND_MADE = 'Odtworzone ręcznie ze struktury /watch, 2026-10-31; treść to zastępniki.';
const CLEANED = 'Zrzut oczyszczony: browse, 2026-10-31.';
// Zmyślone: tytuł i identyfikatory w kształcie prawdziwych.
const TITLE = 'Prawdziwy Film';
const SLUG = 'prawdziwy-film';

describe('fixture-guard: każdy HTML pod drivers/ i każdy plik w fixtures/', () => {
  it('lista plików nie jest pusta', () => {
    expect(fixtures).not.toHaveLength(0);
  });

  it('każdy plik to .html', () => {
    expect(fixtures.filter((path) => !path.endsWith('.html'))).toEqual([]);
  });

  it.each(fixtures)('%s jest czysty', (path) => {
    expect(findForbidden(readFileSync(join(root, path), 'utf8'))).toEqual([]);
  });

  // Ticket: `limit` i `error` są odtworzone ręcznie i oznaczone w pliku, a reszta to wynik oczyszczania z nazwą swojego ekranu.
  // Nazwa pliku to ekran, a po myślniku jego stan (`watch-skip-intro`), bo sanitizer przyjmuje jako ekran tylko litery.
  // Ekranów przerywających odtwarzanie nikt nie zmierzył (7.28), więc te dwa `watch-*` są ręczne z nazwy, a reszta `watch` dalej jest zrzutem.
  const handMadeFiles = ['watch-still-watching.html', 'watch-series-end.html'];
  it.each(fixtures)('%s ma w pierwszej linii znacznik pochodzenia', (path) => {
    const screen = basename(path, '.html').split('-')[0]!;
    const handMade = ['limit', 'error'].includes(screen) || handMadeFiles.includes(basename(path));
    const marker = handMade ? /^<!-- Odtworzone ręcznie ze struktury / : new RegExp(`^<!-- Zrzut oczyszczony: ${screen}, `);
    expect(readFileSync(join(root, path), 'utf8')).toMatch(marker);
  });
});

describe('fixture-guard: the layout.css sheet and the screens.json list (AD-19, 4.4)', () => {
  it('the list of the fixture files holds neither of the two harness files', () => {
    expect(fixtures.filter((path) => HARNESS_FILES.includes(basename(path)))).toEqual([]);
  });

  it('the exception is exactly two names directly in <driver>/fixtures/', () => {
    const at = (...parts: string[]) => parts.join(sep);
    expect(isHarnessFile(at('netflix', 'fixtures', 'layout.css'))).toBe(true);
    expect(isHarnessFile(at('netflix', 'fixtures', 'screens.json'))).toBe(true);
    for (const other of [at('netflix', 'fixtures', 'notes.json'), at('netflix', 'fixtures', 'Layout.css'), at('netflix', 'fixtures', 'sub', 'layout.css'), at('netflix', 'layout.css'), at('netflix', 'fixtures', 'layout.css.bak')]) {
      expect(isHarnessFile(other), other).toBe(false);
    }
  });

  it('there is at least one layout.css sheet', () => {
    expect(layoutSheets).not.toHaveLength(0);
  });

  it.each(layoutSheets)('%s holds only size and place', (path) => {
    expect(findLayoutProblems(readFileSync(join(root, path), 'utf8'))).toEqual([]);
  });

  it.each([
    ['url(', 'a { background: url(x.png); }'],
    ['@import', '@import "x.css";'],
    ['//', 'a { width: 1px; } // x'],
    ['display: none', 'a { display: none; }'],
    ['visibility', 'a { visibility: hidden; }'],
  ])('a sheet with %s does not pass', (problem, css) => {
    expect(findLayoutProblems(css)).toContain(problem);
  });
});

describe('findForbidden', () => {
  it('czysty dokument daje pustą listę', () => {
    expect(findForbidden(page(`<!-- ${HAND_MADE} --><section aria-label="Wiersz 1"><a href="/browse?jbv=1" aria-label="Tytuł 1">Akcja 2</a></section>`))).toEqual([]);
  });

  it.each(['script', 'style', 'noscript', 'iframe', 'object', 'embed', 'link', 'meta', 'base', 'template'])('element %s', (tag) => {
    expect(findForbidden(page(`<${tag}></${tag}>`))).toContain(`element: ${tag}`);
  });

  it.each(['onclick="x"', 'onload="x"', 'style="color: red"', 'src="a.png"', 'srcset="a.png 1x"', 'poster="a.png"'])('atrybut %s', (attribute) => {
    const name = attribute.split('=')[0]!;
    expect(findForbidden(page(`<div ${attribute}></div>`))).toContain(`atrybut: ${name} w div`);
  });

  it.each([
    ['authurl', 'AUTHURL'],
    ['reactcontext', 'reactContext'],
    ['falcorcache', 'falcorCache'],
    ['esn', 'x ESN y'],
    ['nfcdie', 'nfcdie'],
    ['memberguid', 'memberGuid'],
    ['userguid', 'userGuid'],
    ['ownerguid', 'ownerGuid'],
    ['id profilu', 'profile-selector+tile-a1'],
    ['switch-profile', 'switch-profile-x'],
    ['adres http', 'HTTPS://example.test'],
    ['data:', 'data:text/plain,x'],
    ['javascript:', 'JavaScript:x'],
    ['adres e-mail', 'osoba@example.test'],
    ['nflxso', 'nflxso'],
    ['nflxext', 'nflxext'],
    ['JSON w tekście', '{"a":1}'],
  ])('wzorzec %s także w komentarzu', (name, text) => {
    expect(findForbidden(page(`<!-- ${text} -->`))).toContain(`tekst: ${name}`);
  });

  it('`//` w href', () => {
    expect(findForbidden(page('<a href="//cdn.test/x"></a>'))).toContain('tekst: // w href');
  });

  it('atrybuty budowy strony z list nie są naruszeniami', () => {
    const attributes = 'data-uia="profile-selector" tabindex="-1" role="dialog" aria-hidden="true" aria-modal="true" type="button" lang="pl" class="error-page not-found" id="appMountPoint"';
    expect(findForbidden(page(`<!-- ${HAND_MADE} --><div ${attributes}></div>`))).toEqual([]);
  });

  it.each(['true', 'false'])('episode panel (13.7): role option and aria-selected %s pass the guard', (selected) => {
    expect(findForbidden(page(`<!-- ${CLEANED} --><div data-uia="episode-pane-item" role="option" aria-selected="${selected}"></div>`))).toEqual([]);
  });

  it.each([
    ['role', 'listbox'],
    ['aria-selected', 'yes'],
    ['aria-selected', TITLE],
  ])('episode panel (13.7): %s with the value %s is out of the list', (attribute, value) => {
    expect(findForbidden(page(`<div ${attribute}="${value}"></div>`))).toEqual([`wartość spoza listy: atrybut ${attribute} w div`]);
  });

  it.each([HAND_MADE, CLEANED])('komentarz ze znacznikiem: %s', (comment) => {
    expect(findForbidden(page(`<!-- ${comment} -->`))).toEqual([]);
  });

  it.each([
    'Odtworzone ręcznie',
    'Odtworzone ręcznie, zastępniki',
    `${HAND_MADE} ${TITLE}`,
    `${TITLE} ${HAND_MADE}`,
    `${CLEANED} ${TITLE}`,
    `Odtworzone ręcznie ze struktury ${TITLE}, 2026-10-31; treść to zastępniki.`,
    `Zrzut oczyszczony: ${TITLE}, 2026-10-31.`,
    'Zrzut oczyszczony: tajnyfilm, 2026-10-31.',
    'Odtworzone ręcznie ze struktury /tajny-film, 2026-10-31; treść to zastępniki.',
    'Zrzut oczyszczony: browse, wczoraj.',
    'Zrzut oczyszczony: limit, 2026-10-31.',
    'Zrzut oczyszczony: error, 2026-10-31.',
  ])('komentarz spoza wzorca: %s', (comment) => {
    expect(findForbidden(page(`<!-- ${comment} -->`))).toEqual(['komentarz spoza listy']);
  });

  // Znacznik każdego fixture'a stoi przed doctype, czyli poza `html`.
  it.each(['Zrzut oczyszczony: tajnyfilm, 2026-10-31.', TITLE])('komentarz przed doctype spoza wzorca: %s', (comment) => {
    expect(findForbidden(`<!-- ${comment} -->\n<!doctype html><html lang="pl"><body></body></html>`)).toEqual(['komentarz spoza listy']);
  });

  it('komentarz przed doctype ze znacznikiem', () => {
    expect(findForbidden(`<!-- ${CLEANED} -->\n<!doctype html><html lang="pl"><body></body></html>`)).toEqual([]);
  });

  it.each([
    ['class', TITLE],
    ['class', SLUG],
    ['class', 'error-page prawdziwy'],
    ['id', TITLE],
    ['id', ':r9:'],
    ['id', SLUG],
    ['data-uia', TITLE],
    ['data-uia', 'Centrum pomocy-footer-link'],
    ['data-uia', 'https-adres.test/x'],
    ['data-uia', 'QWERTYUIOPASDFGH'],
    ['data-uia', 'navigation+menu+A1B2C3D4E5F6G7'],
    ['data-uia', 'x'.repeat(65)],
    ['data-uia', 'prawdziwy-film-card'],
    ['data-uia', 'title-81234567'],
    ['data-uia', 'control-tajny-film'],
    ['data-uia', 'carousel-row-section-tajny'],
    ['role', TITLE],
    ['role', 'alert'],
    ['type', TITLE],
    ['type', 'email'],
    ['lang', TITLE],
    ['lang', 'en-PL'],
    ['tabindex', '1'],
    ['aria-hidden', TITLE],
    ['aria-modal', 'yes'],
  ])('%s: wartość spoza listy %s', (attribute, value) => {
    expect(findForbidden(page(`<div ${attribute}="${value}"></div>`))).toEqual([`wartość spoza listy: atrybut ${attribute} w div`]);
  });

  it.each(['subtitle-item-Polski', 'audio-item-selected-English [Original]', 'subtitle-item-123', 'subtitle-item-', 'audio-item-off', 'video-item-1', 'subtitle-item-selected-Off ', 'subtitle-item-1-card'])('data-uia: a panel item with a language or out of shape: %s', (value) => {
    expect(findForbidden(page(`<li data-uia="${value}"></li>`))).toEqual(['wartość spoza listy: atrybut data-uia w li']);
  });

  it.each(['season-pane-item-81234567', 'season-pane-item-Tajny', 'season-pane-item-123', 'season-pane-item-', 'season-pane-item-1-card'])('data-uia: a season item with an id or a name does not pass: %s', (value) => {
    expect(findForbidden(page(`<div data-uia="${value}"></div>`))).toEqual(['wartość spoza listy: atrybut data-uia w div']);
  });

  it.each(['season-pane-item-1', 'season-pane-item-12', 'episode-pane-item', 'scrubber'])('data-uia of the bar and panels in the norm: %s', (value) => {
    expect(findForbidden(page(`<div data-uia="${value}"></div>`))).toEqual([]);
  });

  it.each(['selector-audio-subtitle', 'audio-item-1', 'audio-item-selected-12', 'subtitle-item-Off', 'subtitle-item-selected-Off', 'subtitle-item-99'])('data-uia of the panel in the norm: %s', (value) => {
    expect(findForbidden(page(`<li data-uia="${value}"></li>`))).toEqual([]);
  });

  it.each(['profile-selector', 'profile-selector+tile-', 'modal-motion-container-DETAIL_MODAL', 'control-play-pause-pause', 'carousel-row-section-1', 'navigation+actions+search+input+container'])('data-uia w normie: %s', (value) => {
    expect(findForbidden(page(`<div data-uia="${value}"></div>`))).toEqual([]);
  });

  it.each(['error-page', 'not-found', 'player', 'watch-video', 'watch-video--error-view', 'watch-video--loading-view', 'nfp-fatal-error-view', 'error-page--content', 'error-page--content--body', 'error-page--content--buttons'])('class w normie: %s', (token) => {
    expect(findForbidden(page(`<div class="${token}"></div>`))).toEqual([]);
  });

  it.each([TITLE, 'r9'])('aria-labelledby wypadł z listy budowy: %s', (value) => {
    expect(findForbidden(page(`<div aria-labelledby="${value}"></div>`))).toEqual(['treść spoza listy: atrybut aria-labelledby w div']);
  });

  it.each(['Zbyt wiele osób korzysta teraz z Twojego konta.', 'Too many people are using your account right now.'])('zdanie limitu w tekście: %s', (text) => {
    expect(findForbidden(page(`<h1>${text}</h1>`))).toEqual([]);
  });

  it('zdanie limitu w atrybucie nie przechodzi', () => {
    expect(findForbidden(page('<div aria-label="Too many people are using your account right now."></div>'))).toEqual(['treść spoza listy: atrybut aria-label w div']);
  });

  it.each(['Zbyt wiele osób korzysta teraz z konta.', 'Zbyt wiele osób korzysta teraz z Twojego konta. Prawdziwy Film'])('inne zdanie pada: %s', (text) => {
    expect(findForbidden(page(`<h1>${text}</h1>`))).toEqual(['treść spoza listy: tekst w h1']);
  });

  it.each(['Prawdziwy film', 'Tytuł', 'Tytuł 1 x', 'Profil Ania', 'tytuł 1', 'Tytuł 81234567'])('tekst spoza listy: %s', (text) => {
    expect(findForbidden(page(`<div>${text}</div>`))).toEqual(['treść spoza listy: tekst w div']);
  });

  it('tekst w head też podlega liście', () => {
    expect(findForbidden('<!doctype html><html><head><title>Prawdziwy film</title></head><body></body></html>')).toEqual(['treść spoza listy: tekst w title']);
  });

  it.each(['aria-label', 'alt', 'title', 'placeholder', 'value', 'data-title', 'aria-description', 'data-x'])('atrybut %s spoza listy', (attribute) => {
    expect(findForbidden(page(`<div ${attribute}="Ania"></div>`))).toEqual([`treść spoza listy: atrybut ${attribute} w div`]);
  });

  it.each(['Prawdziwy film', 'Ania'])('komentarz bez znacznika: %s', (text) => {
    expect(findForbidden(page(`<!-- ${text} -->`))).toEqual(['komentarz spoza listy']);
  });

  it.each(['/watch/81234567', '/title/81234567', '/browse?jbv=81234567', '/browse?jbv=1&x=2', 'browse', '/Browse', '/prawdziwy-film', '/browse/my-list', '/browse/prawdziwy-film', '/account/profile/transfer/abc', '/search?q=prawdziwy', '/watch', '/title'])('href spoza wzorca: %s', (href) => {
    expect(findForbidden(page(`<a href="${href}"></a>`))).toEqual(['href spoza wzorca w a']);
  });

  it.each(['/', '/browse', '/latest', '/games', '/search', '/login', '/title/1', '/watch/1234', '/browse?jbv=1', '/browse?jbv=1234', '/search?q=1'])('href w normie: %s', (href) => {
    expect(findForbidden(page(`<a href="${href}"></a>`))).toEqual([]);
  });
});
