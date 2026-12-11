// L3 (AD-19, ticket 4.11): every file of `fixtures/screens.json` stands in at least one L3 case. No Edge starts here. The file is checked by `tsc -p tsconfig.edge.json`
// (see harness.ts). Run by `npm run test:edge`.
//
// The cases of the Edge test files are collected, not run: `collect-fixture-cases.mjs` (a child of Node in `web/`) lists them with the files in
// their `meta.fixtures` (`fixture-cases.ts`). A scan of the sources cannot do this: `netflix-watch.edge.test.ts` declares its files through a
// variable. The check is on the repo and not on a fresh dump, so the child runs without `MS_FIXTURE_DIR`. The second case removes the cases of
// one file in memory, for each file of the list in turn, and wants the failure to name that file: a check that never fails would pass the first.
import { execFile } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { beforeAll, describe, expect, it } from 'vitest';

const WEB_DIR = fileURLToPath(new URL('../../', import.meta.url));
const COLLECTOR = join(WEB_DIR, 'page', 'edge', 'collect-fixture-cases.mjs');
const SCREENS_FILE = join(WEB_DIR, 'page', 'drivers', 'netflix', 'fixtures', 'screens.json');
// The collection imports about 20 test files: well under a second on ALDER; the limit is for a loaded machine.
const COLLECT_LIMIT_MS = 120_000;
// The cases wait for the child, so their limit is longer than the limit of the child (the 60 s of the config would end a wait that the child may still win).
const CASE_TIMEOUT_MS = COLLECT_LIMIT_MS + 15_000;

interface CollectedCase {
  module: string;
  name: string;
  fixtures: string[] | null;
}

interface Collected {
  code: number | string;
  stdout: string;
  stderr: string;
}

/** The files of `list` that no case of `cases` stands on, in the order of the list. */
export function missingFixtureFiles(list: readonly string[], cases: readonly Pick<CollectedCase, 'fixtures'>[]): string[] {
  const standing = new Set(cases.flatMap((collected) => collected.fixtures ?? []));
  return list.filter((file) => !standing.has(file));
}

/** Throws when a file of `list` has no case; the message names every such file. */
export function expectEveryFileHasCase(list: readonly string[], cases: readonly Pick<CollectedCase, 'fixtures'>[]): void {
  const missing = missingFixtureFiles(list, cases);
  if (missing.length > 0) throw new Error(`the L3 cases do not stand on: ${missing.join(', ')}`);
}

function listedFiles(): string[] {
  return (JSON.parse(readFileSync(SCREENS_FILE, 'utf8')) as Array<{ file: string }>).map((entry) => entry.file);
}

/** Runs the collector in a child of Node with no shell; resolves with the exit code and the output, also for a code that is not 0. */
function runCollector(): Promise<Collected> {
  return new Promise((done) => {
    execFile(process.execPath, [COLLECTOR], { cwd: WEB_DIR, timeout: COLLECT_LIMIT_MS, maxBuffer: 64 * 1024 * 1024, windowsHide: true }, (error, stdout, stderr) => {
      const code = error === null ? 0 : ((error as NodeJS.ErrnoException).code ?? 'error');
      done({ code, stdout, stderr });
    });
  });
}

describe('L3 coverage: the fixture files stand in cases', () => {
  let collected: Promise<Collected> | null = null;

  /** The collector runs once for the file; every case reads its result. */
  function collectOnce(): Promise<Collected> {
    collected ??= runCollector();
    return collected;
  }

  /** The cases of the collector. A child that failed, or an error of the collection, is a failure with the output of the child. */
  async function casesOfRepo(): Promise<CollectedCase[]> {
    const result = await collectOnce();
    const output = `exit code ${String(result.code)}\nstdout: ${result.stdout.slice(0, 2000)}\nstderr: ${result.stderr.slice(0, 2000)}`;
    expect(result.code, `the collector did not end with 0:\n${output}`).toBe(0);
    const parsed = JSON.parse(result.stdout) as { cases: CollectedCase[]; errors: string[] };
    expect(parsed.errors, `the collection has errors:\n${output}`).toEqual([]);
    expect(parsed.cases.length, 'the collection found no case').toBeGreaterThan(0);
    return parsed.cases;
  }

  beforeAll(() => {
    void collectOnce();
  });

  it('every fixture file of screens.json stands in at least one L3 case', { timeout: CASE_TIMEOUT_MS }, async () => {
    const list = listedFiles();
    expect(list.length, 'screens.json lists no file').toBeGreaterThan(0);
    const cases = await casesOfRepo();

    // Throws with the message that names the files that have no case.
    expectEveryFileHasCase(list, cases);
  });

  it('removing the cases of any one fixture file gives a failure that names that file', { timeout: CASE_TIMEOUT_MS }, async () => {
    const list = listedFiles();
    const cases = await casesOfRepo();

    for (const file of list) {
      const kept = cases.filter((collectedCase) => !(collectedCase.fixtures ?? []).includes(file));
      expect(() => expectEveryFileHasCase(list, kept), `no failure after the cases of ${file} are removed`).toThrow(file);
      // A case that stands on two files takes the other file with it: that other file may be missing too, but only when all its cases stand on this file.
      for (const other of missingFixtureFiles(list, kept)) {
        if (other === file) continue;
        const ofOther = cases.filter((collectedCase) => (collectedCase.fixtures ?? []).includes(other));
        expect(
          ofOther.every((collectedCase) => (collectedCase.fixtures ?? []).includes(file)),
          `${other} is named as missing after the cases of ${file} are removed, but it has a case that does not stand on ${file}`,
        ).toBe(true);
      }
    }
  });
});
