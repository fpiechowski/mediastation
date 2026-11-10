// Guard of the TypeScript fixtures under page/drivers (DW-173): `*.fixture.ts` files hold models in the shape of a probe's
// result, outside `fixtures/` and its HTML guard (fixture-guard.test.ts), so a pasted probe result with a real title, session
// id or account key would otherwise pass CI. Outside `tsc` (tsconfig.json: exclude), because it needs the Node API without
// @types/node; the file list comes from the disk, so a new fixture in any driver folder is covered.
import { readdirSync, readFileSync } from 'node:fs';
import { join, relative } from 'node:path';
import { describe, expect, it } from 'vitest';

const root = join(process.cwd(), 'page/drivers');

const fixtures = readdirSync(root, { recursive: true, withFileTypes: true })
  .filter((entry) => entry.isFile() && entry.name.toLowerCase().endsWith('.fixture.ts'))
  .map((entry) => relative(root, join(entry.parentPath, entry.name)));

/** The made-up titles a fixture may use; a real one has to be replaced by one of these (or the list grows in review). */
const PLACEHOLDER_TITLES = ['Film z modelu', 'Serial z modelu', 'Odcinek jeden', 'Odcinek dwa', 'Odcinek trzy', 'Odcinek cztery'];

const UUID = /[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/gi;
/** Session ids made of zeros with a two-digit counter, as in player-model.fixture.ts. */
const ALLOWED_UUID = /^00000000-0000-4000-8000-0000000000\d{2}$/;
/**
 * A key ending in `title`, `name`, `synopsis` or `description` (any case: `episodeTitle`, `seriesName`), bare or quoted as in a
 * pasted JSON result, with a string value: the text of a real title lives under such keys, so the value has to be a placeholder.
 */
const TITLE = /(['"]?)\b\w*(?:title|name|synopsis|description)\1\s*:\s*(['"`])(.*?)\2/gi;
/** Keys of the account and the device that no model of a title needs. */
const ACCOUNT_KEY = /profile|guid|\besn\b/i;
const EIGHT_DIGITS = /(?<!\d)\d{8}(?!\d)/g;
/** Made-up Netflix ids: 81000xxx for films, 82000xxx for series and their episodes. */
const ALLOWED_ID = /^8[12]000\d{3}$/;

/** What makes a fixture's text unsafe to publish; empty when it is clean. */
function findProblems(text: string): string[] {
  const problems: string[] = [];
  for (const uuid of text.match(UUID) ?? []) {
    if (!ALLOWED_UUID.test(uuid)) problems.push(`uuid ${uuid}`);
  }
  for (const [, , , title] of text.matchAll(TITLE)) {
    if (title === undefined || !PLACEHOLDER_TITLES.includes(title)) problems.push(`title ${JSON.stringify(title)}`);
  }
  const key = ACCOUNT_KEY.exec(text);
  if (key !== null) problems.push(`account key ${key[0]}`);
  // The zeros of an allowed session id are no id.
  for (const id of text.replace(UUID, '').match(EIGHT_DIGITS) ?? []) {
    if (!ALLOWED_ID.test(id)) problems.push(`id ${id}`);
  }
  return problems;
}

describe('fixture-ts-guard: every *.fixture.ts under page/drivers', () => {
  it('finds at least one fixture', () => {
    expect(fixtures).not.toHaveLength(0);
  });

  it.each(fixtures)('%s is clean', (path) => {
    expect(findProblems(readFileSync(join(root, path), 'utf8'))).toEqual([]);
  });
});

describe('fixture-ts-guard: the rules themselves', () => {
  it('passes the shapes of the model fixture', () => {
    const clean = [
      "export const FILM_ID = '81000001';",
      "export const WATCH_SESSION = 'watch-00000000-0000-4000-8000-000000000001';",
      "export const show = { type: 'show', title: 'Serial z modelu', id: 82000000, seasons: [{ episodes: [{ id: 82000201, title: 'Odcinek cztery' }] }] };",
    ].join('\n');
    expect(findProblems(clean)).toEqual([]);
  });

  it('rejects a session id that is not made of zeros', () => {
    expect(findProblems("const s = 'watch-3f2a9c1e-7b4d-4e8a-9c21-5d6e7f809a1b';")).toEqual(['uuid 3f2a9c1e-7b4d-4e8a-9c21-5d6e7f809a1b']);
  });

  it('rejects a title outside the placeholder list', () => {
    expect(findProblems("const movie = { title: 'Prawdziwy Film' };")).toEqual(['title "Prawdziwy Film"']);
  });

  it('rejects such a title under a quoted key, as in a pasted probe result, and under a camelCase key', () => {
    expect(findProblems('const movie = {"title": "Prawdziwy Film"};')).toEqual(['title "Prawdziwy Film"']);
    expect(findProblems("const movie = {'title': 'Prawdziwy Film'};")).toEqual(['title "Prawdziwy Film"']);
    expect(findProblems("const episode = { episodeTitle: 'Prawdziwy Film' };")).toEqual(['title "Prawdziwy Film"']);
  });

  it('rejects real text under a name, synopsis or description key', () => {
    expect(findProblems("const show = { seriesName: 'Prawdziwy Serial' };")).toEqual(['title "Prawdziwy Serial"']);
    expect(findProblems('const show = {"synopsis": "Prawdziwy opis odcinka"};')).toEqual(['title "Prawdziwy opis odcinka"']);
    expect(findProblems("const show = { description: 'Prawdziwy opis' };")).toEqual(['title "Prawdziwy opis"']);
    expect(findProblems("const episode = { episodeName: 'Odcinek jeden' };")).toEqual([]);
  });

  it('rejects the keys of the account and the device', () => {
    expect(findProblems("const a = { profileName: 'x' };")).toEqual(['title "x"', 'account key profile']);
    expect(findProblems("const a = { guid: 'x' };")).toEqual(['account key guid']);
    expect(findProblems("const a = { esn: 'x' };")).toEqual(['account key esn']);
  });

  it('rejects an eight-digit id outside the made-up ranges', () => {
    expect(findProblems('const id = 80117401;')).toEqual(['id 80117401']);
    expect(findProblems("const id = '81999999';")).toEqual(['id 81999999']);
  });
});
