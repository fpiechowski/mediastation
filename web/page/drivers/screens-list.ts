// The list of the fixture files of a driver (AD-19): `fixtures/screens.json` says, for each HTML fixture, which screen the driver reports
// on it (`screen`) and whether the drift probe of AD-23 records that screen on the real account (`probe`). This is the check of the list;
// the test that reads the files is `netflix/screens-json.test.ts`. A pure function: the caller gives the list and the names.

const KEYS = ['file', 'screen', 'probe'];

/**
 * The problems of the list, empty when it is valid. A valid list is an array with one entry for each file of `htmlFiles` and nothing
 * else: each entry has exactly `file`, `screen` and `probe`, `screen` is one of `screenNames`, `probe` is a boolean, no file twice.
 */
export function screensListProblems(list: unknown, htmlFiles: readonly string[], screenNames: readonly string[]): string[] {
  if (!Array.isArray(list)) return ['the list is not an array'];
  const problems: string[] = [];
  const seen = new Set<string>();
  list.forEach((entry: unknown, index) => {
    const where = `entry ${index}`;
    if (typeof entry !== 'object' || entry === null || Array.isArray(entry)) {
      problems.push(`${where}: not an object`);
      return;
    }
    const record = entry as Record<string, unknown>;
    for (const key of Object.keys(record)) {
      if (!KEYS.includes(key)) problems.push(`${where}: extra field ${key}`);
    }
    const { file, screen, probe } = record;
    if (typeof file !== 'string') {
      problems.push(`${where}: file is not a string`);
    } else {
      if (seen.has(file)) problems.push(`${where}: duplicate file ${file}`);
      seen.add(file);
      if (!htmlFiles.includes(file)) problems.push(`${where}: no file ${file} in the folder`);
    }
    if (typeof screen !== 'string' || !screenNames.includes(screen)) problems.push(`${where}: screen ${JSON.stringify(screen)} is not a page screen`);
    if (typeof probe !== 'boolean') problems.push(`${where}: probe is not a boolean`);
  });
  for (const file of htmlFiles) {
    if (!seen.has(file)) problems.push(`no entry for file ${file}`);
  }
  return problems;
}
