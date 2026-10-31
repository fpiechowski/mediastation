// @vitest-environment jsdom
// Plik jest poza `tsc` (tsconfig.json: exclude), bo potrzebuje API Node bez @types/node. Lista plików idzie z dysku, a nie
// z `import.meta.glob`, więc obejmuje podkatalogi, inne rozszerzenia i fixture'y innych usług, a nowego pliku nie ukryje pamięć Vitesta.
import { readdirSync, readFileSync } from 'node:fs';
import { join, relative, sep } from 'node:path';
import { describe, expect, it } from 'vitest';
import { findForbidden } from './fixture-guard';

const root = join(process.cwd(), 'page/drivers');

const fixtures = readdirSync(root, { recursive: true, withFileTypes: true })
  .filter((entry) => entry.isFile())
  .map((entry) => relative(root, join(entry.parentPath, entry.name)))
  // Każdy HTML pod drivers/ może być zrzutem strony, także poza fixtures/, a w fixtures/ liczy się każdy plik.
  .filter((path) => {
    const lower = path.toLowerCase();
    return lower.endsWith('.html') || lower.split(sep).slice(0, -1).includes('fixtures');
  });

const page = (body: string) => `<!doctype html><html lang="pl"><body>${body}</body></html>`;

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
});

describe('findForbidden', () => {
  it('czysty dokument daje pustą listę', () => {
    expect(findForbidden(page('<!-- Odtworzone ręcznie, zastępniki --><section aria-label="Wiersz 1"><a href="/browse?jbv=1" aria-label="Tytuł 1">Akcja 2</a></section>'))).toEqual([]);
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
  ])('wzorzec %s także w dozwolonym komentarzu', (name, text) => {
    expect(findForbidden(page(`<!-- Odtworzone ręcznie ${text} -->`))).toEqual([`tekst: ${name}`]);
  });

  it('`//` w href', () => {
    expect(findForbidden(page('<a href="//cdn.test/x"></a>'))).toContain('tekst: // w href');
  });

  it('`/browse` w dozwolonym komentarzu i atrybuty budowy strony nie są naruszeniami', () => {
    const attributes = 'data-uia="profile-selector" tabindex="-1" role="dialog" aria-hidden="true" aria-modal="true" aria-labelledby="a" type="button" lang="pl" class="b" id="c"';
    expect(findForbidden(page(`<!-- Odtworzone ręcznie /browse --><div ${attributes}></div>`))).toEqual([]);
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

  it.each(['/watch/81234567', '/title/81234567', '/browse?jbv=81234567', '/browse?jbv=1&x=2', 'browse', '/Browse'])('href spoza wzorca: %s', (href) => {
    expect(findForbidden(page(`<a href="${href}"></a>`))).toEqual(['href spoza wzorca w a']);
  });

  it.each(['/', '/browse', '/browse/my-list', '/browse?jbv=1', '/browse?jbv=1234'])('href w normie: %s', (href) => {
    expect(findForbidden(page(`<a href="${href}"></a>`))).toEqual([]);
  });
});
