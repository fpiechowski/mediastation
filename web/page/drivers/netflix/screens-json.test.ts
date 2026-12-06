// The list `fixtures/screens.json` (AD-19, ticket 4.4): one entry for each HTML fixture of the driver, with the screen the driver reports on it
// and the flag `probe` of the drift probe (AD-23). The file is outside `tsc` (tsconfig.json: exclude): it reads the disk with the API of Node.
// The files and the screen names come from the disk, so a new fixture without an entry, or an entry without a file, fails here.
import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';
import { screensListProblems } from '../screens-list';

const fixturesDir = join(process.cwd(), 'page/drivers/netflix/fixtures');
const htmlFiles = readdirSync(fixturesDir)
  .filter((name) => name.toLowerCase().endsWith('.html'))
  .sort();
const list = JSON.parse(readFileSync(join(fixturesDir, 'screens.json'), 'utf8')) as Array<{ file: string; screen: string; probe: boolean }>;
const schema = JSON.parse(readFileSync(join(process.cwd(), 'contracts/schema/page-screen.schema.json'), 'utf8')) as { properties: { name: { enum: string[] } } };
const screenNames = schema.properties.name.enum;

describe('fixtures/screens.json', () => {
  it('has one entry for each HTML fixture and no problem', () => {
    expect(screensListProblems(list, htmlFiles, screenNames)).toEqual([]);
    expect(list).toHaveLength(htmlFiles.length);
    expect(list).toHaveLength(19);
  });

  it('is in the order of the file names', () => {
    expect(list.map((entry) => entry.file)).toEqual(htmlFiles);
  });

  it('marks `browse.html` for the drift probe', () => {
    expect(list.find((entry) => entry.file === 'browse.html')?.probe).toBe(true);
  });
});

describe('screensListProblems: the negative cases', () => {
  const copy = (): Array<Record<string, unknown>> => list.map((entry) => ({ ...entry }));
  const first = list[0]!.file;

  it('a list that is no array', () => {
    for (const bad of [null, undefined, {}, 'x', 1]) expect(screensListProblems(bad, htmlFiles, screenNames), String(bad)).not.toEqual([]);
  });

  it('an entry that is no object', () => {
    const broken: unknown[] = copy();
    broken[0] = 'browse.html';
    expect(screensListProblems(broken, htmlFiles, screenNames)).not.toEqual([]);
  });

  it('a file without an entry', () => {
    expect(screensListProblems(copy().slice(1), htmlFiles, screenNames)).toEqual([`no entry for file ${first}`]);
  });

  it('an entry without a file', () => {
    const broken = [...copy(), { file: 'missing.html', screen: 'browse', probe: false }];
    expect(screensListProblems(broken, htmlFiles, screenNames)).toEqual([`entry ${list.length}: no file missing.html in the folder`]);
  });

  it('a duplicate', () => {
    const broken = [...copy(), { ...list[0] }];
    expect(screensListProblems(broken, htmlFiles, screenNames)).toEqual([`entry ${list.length}: duplicate file ${first}`]);
  });

  it('a screen that is not on the enum', () => {
    const broken = copy();
    broken[0]!['screen'] = 'home';
    expect(screensListProblems(broken, htmlFiles, screenNames)).toEqual(['entry 0: screen "home" is not a page screen']);
  });

  it('a probe that is not a boolean', () => {
    for (const bad of ['true', 1, null]) {
      const broken = copy();
      broken[0]!['probe'] = bad;
      expect(screensListProblems(broken, htmlFiles, screenNames), String(bad)).toEqual(['entry 0: probe is not a boolean']);
    }
  });

  it('an extra field', () => {
    const broken = copy();
    broken[0]!['title'] = 'x';
    expect(screensListProblems(broken, htmlFiles, screenNames)).toEqual(['entry 0: extra field title']);
  });
});
