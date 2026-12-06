// L3 (AD-19, ticket 4.5): the one way to make a test case that stands on files of the fixture folder. The file is outside `tsc` (see harness.ts).
// The case declares its files in `task.meta.fixtures` as its first instruction, so the JSON report of Vitest says which file each executed case
// stood on (`tools/l3-fixture-cases.mjs` counts them). Without `MS_FIXTURE_DIR` the case is always made: a file missing in the repo is red
// (`ENOENT`), never skipped. With the variable the case is made only when every one of its files is in that folder; a fresh dump that has no
// such file gets no case at all, which is 0 executed cases for the file and not a `skip` (AD-20 counts every `skip` as a failure).
import { existsSync } from 'node:fs';
import { join } from 'node:path';
import { describe, it } from 'vitest';
import { fixtureEnvDir } from './harness';

/** Whether a run makes a case or a suite that stands on `files`: always without the variable; with it, only when the folder holds every file. */
function hasFiles(files: readonly string[]): boolean {
  const dir = fixtureEnvDir();
  return dir === null || files.every((file) => existsSync(join(dir, file)));
}

/** A suite whose cases all stand on `files`. Vitest fails a suite with no case (`No test found in suite`), so for a dump that lacks a file the suite is not made. */
export function fixtureSuite(files: readonly string[], title: string, body: () => void): void {
  if (hasFiles(files)) describe(title, body);
}

/** Makes the case `title` for the fixture files `files`; `fn` gets the context of the test. Call it while the suite is collected. */
export function fixtureCase(files: readonly string[], title: string, fn: (context: any) => Promise<void> | void): void {
  if (!hasFiles(files)) return;
  it(title, async (context: any) => {
    // The first instruction: a case that fails later still has its files in the report.
    context.task.meta.fixtures = [...files];
    await fn(context);
  });
}
