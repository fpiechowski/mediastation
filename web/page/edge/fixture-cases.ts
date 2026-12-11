// L3 (AD-19, ticket 4.5): the one way to make a test case that stands on files of the fixture folder. The file is checked by `tsc -p tsconfig.edge.json` (see harness.ts).
// The case declares its files in `meta.fixtures` when it is declared (the `meta` option of `it`), so the JSON report of Vitest says which file
// each executed case stood on (`tools/l3-fixture-cases.mjs` counts them), and the collector (`collect-fixture-cases.mjs`) knows them for a case
// that did not run. Without `MS_FIXTURE_DIR` the case is always made: a file missing in the repo is red
// (`ENOENT`), never skipped. With the variable the case is made only when every one of its files is in that folder; a fresh dump that has no
// such file gets no case at all, which is 0 executed cases for the file and not a `skip` (AD-20 counts every `skip` as a failure).
// A case covers a file only when the harness served its document (ticket 4.23): a case whose body ends without that is red and names the
// file. A file that the body only reads from the folder goes in `reads`: it must be in the folder too, but it is not in `meta.fixtures`.
import { existsSync } from 'node:fs';
import { join } from 'node:path';
import { describe, it } from 'vitest';
import { fixtureEnvDir, takeServedFixtures } from './harness';

// The `fixtures` field of `meta` is ours: `tools/l3-fixture-cases.mjs` and `collect-fixture-cases.mjs` read it from the report of Vitest.
declare module 'vitest' {
  interface TaskMeta {
    fixtures?: string[];
  }
}

/** Whether a run makes a case or a suite that stands on `files`: always without the variable; with it, only when the folder holds every file. */
function hasFiles(files: readonly string[]): boolean {
  const dir = fixtureEnvDir();
  return dir === null || files.every((file) => existsSync(join(dir, file)));
}

/** A suite whose cases all stand on `files`. Vitest fails a suite with no case (`No test found in suite`), so for a dump that lacks a file the suite is not made. */
export function fixtureSuite(files: readonly string[], title: string, body: () => void): void {
  if (hasFiles(files)) describe(title, body);
}

/** Runs the body of a case and fails when the harness did not serve the document of a file of `files` (compared by file name). An error of the body stays as it is. */
export async function runFixtureCase<Context>(files: readonly string[], fn: (context: Context) => Promise<void> | void, context: Context): Promise<void> {
  // What an earlier case of the process served does not count.
  takeServedFixtures();
  await fn(context);
  const served = takeServedFixtures();
  const missing = files.filter((file) => !served.includes(file));
  if (missing.length > 0) throw new Error(`fixture case declares files that the harness did not serve: ${missing.join(', ')} (served: ${served.join(', ') || 'none'})`);
}

/**
 * Makes the case `title` for the fixture files `files`, the ones that its body opens; `fn` gets the context of the test. `reads` are files
 * that the body reads from the folder and does not open. Call it while the suite is collected.
 */
export function fixtureCase(files: readonly string[], title: string, fn: (context: any) => Promise<void> | void, { reads = [] }: { reads?: readonly string[] } = {}): void {
  if (!hasFiles([...files, ...reads])) return;
  // The files are in `meta` from the declaration: a case that fails, or that does not run, still has them in the report and in the collector.
  it(title, { meta: { fixtures: [...files] } }, async (context: any) => {
    await runFixtureCase(files, fn, context);
  });
}
