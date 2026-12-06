// Count of the L3 cases that ran on each fixture file (AD-19, "fresh dump", ticket 4.5). L3 cases name their files in `task.meta.fixtures`
// (`web/page/edge/fixture-cases.ts`); the JSON report of Vitest keeps that `meta` on every case. A case counts for a file when its status is
// `passed` or `failed`. `skipped`, `pending`, `todo` and a case with no `meta.fixtures` do not count. The counts are numbers only: this tool
// gives no verdict of "not applicable" or "drift" (that is the job of the nightly probe, AD-23).
//   node tools/l3-fixture-cases.mjs <report.json> [<screens.json>]
// Prints one line per entry of the list, in the order of the list: `L3 FIXTURE file=<file> probe=<true|false> executed=<n>`, then
// `L3 FIXTURE-UNKNOWN file=<file>` for a file in `meta.fixtures` that the list does not have.
// Exit code: 0 ok; 1 a file that the list does not have, or a report (or list) that is not readable JSON of the expected shape; 2 bad arguments.
import { readFileSync, realpathSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const COUNTED = new Set(['passed', 'failed']);
const DEFAULT_LIST = join(dirname(fileURLToPath(import.meta.url)), '..', 'web', 'page', 'drivers', 'netflix', 'fixtures', 'screens.json');

/**
 * The executed cases per file of the list.
 * @param {{ testResults: Array<{ assertionResults?: Array<{ status?: string, meta?: { fixtures?: unknown } }> }> }} report JSON report of Vitest.
 * @param {Array<{ file: string, probe?: boolean }>} entries The list of the fixture files (`screens.json`).
 * @returns {{ rows: Array<{ file: string, probe: boolean, executed: number }>, unknown: string[] }}
 */
export function fixtureCaseCounts(report, entries) {
  if (report === null || typeof report !== 'object' || !Array.isArray(report.testResults)) throw new Error('the report has no testResults list');
  const counts = new Map();
  for (const result of report.testResults) {
    for (const assertion of result?.assertionResults ?? []) {
      if (!COUNTED.has(assertion?.status)) continue;
      const files = assertion?.meta?.fixtures;
      if (!Array.isArray(files)) continue;
      // One case counts once for each file, also when the file is named twice.
      for (const file of new Set(files.filter((name) => typeof name === 'string'))) counts.set(file, (counts.get(file) ?? 0) + 1);
    }
  }
  const listed = new Set(entries.map((entry) => entry.file));
  return {
    rows: entries.map((entry) => ({ file: entry.file, probe: entry.probe === true, executed: counts.get(entry.file) ?? 0 })),
    unknown: [...counts.keys()].filter((file) => !listed.has(file)),
  };
}

/** The lines of the CLI for a result of `fixtureCaseCounts`. */
export function formatCounts({ rows, unknown }) {
  return [...rows.map((row) => `L3 FIXTURE file=${row.file} probe=${row.probe} executed=${row.executed}`), ...unknown.map((file) => `L3 FIXTURE-UNKNOWN file=${file}`)];
}

function readJson(path, what) {
  try {
    return JSON.parse(readFileSync(path, 'utf8'));
  } catch (error) {
    throw new Error(`${what} is not readable JSON: ${path} (${error instanceof Error ? error.message : String(error)})`);
  }
}

/** Runs the CLI; returns the exit code. */
export function main(argv, out = console.log, err = console.error) {
  if (argv.length < 1 || argv.length > 2 || argv.some((arg) => arg.trim() === '')) {
    err('usage: node tools/l3-fixture-cases.mjs <report.json> [<screens.json>]');
    return 2;
  }
  try {
    const report = readJson(argv[0], 'the report');
    const entries = readJson(argv[1] ?? DEFAULT_LIST, 'the list of the fixtures');
    if (!Array.isArray(entries) || entries.some((entry) => typeof entry?.file !== 'string')) throw new Error('the list of the fixtures is not a list of entries with a file');
    const result = fixtureCaseCounts(report, entries);
    for (const line of formatCounts(result)) out(line);
    return result.unknown.length > 0 ? 1 : 0;
  } catch (error) {
    err(error instanceof Error ? error.message : String(error));
    return 1;
  }
}

// Started as a script; a test imports the functions without starting it. Compared by real path, so a junction or a drive letter in another case still starts it.
const sameFile = (a, b) => realpathSync(a).toLowerCase() === realpathSync(b).toLowerCase();
if (process.argv[1] && sameFile(fileURLToPath(import.meta.url), resolve(process.argv[1]))) process.exitCode = main(process.argv.slice(2));
