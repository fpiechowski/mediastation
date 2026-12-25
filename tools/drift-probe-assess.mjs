// Offline assessment of the drift probe (AD-23, "Ocena offline"; AD-19, "fresh dump"; ticket 7.1, R6): a dump of raw Netflix screens gives `pass`,
// `drift` or `error`. The live part of the probe ends with a dump and the close of Edge; this tool takes it from there, in the worktree of the run (AD-21).
// Steps, for the entries of `screens.json` of `--repo` with `probe: true` only (`probe: false` files and any other file of the dump are not read):
//   1. `web/scripts/sanitize-fixture.mjs` (the CLI of the repo) writes each file of the dump under its name in `<work>/fixtures`;
//   2. L3 of the Netflix driver runs on headless Edge with `MS_FIXTURE_DIR=<work>/fixtures` (AD-19): `build-page.mjs`, then the Vitest files `page/edge/netflix*`.
//      The cases that ran on each file are counted from the JSON report of Vitest (`l3-fixture-cases.mjs`, `fixtureCaseCounts`);
//   3. signal of structure: a `data-uia` value of `KEPT_UIA` (the module of the repo sanitizer) that the repo fixture of a screen has and the raw dump of
//      that screen has not gives `drift`.
//   node tools/drift-probe-assess.mjs --dump <dir> --work <dir> --repo <dir> --browse-captured yes|no
// `--work` must not exist or be an empty folder, and must lie outside `--repo`; `--dump` must lie outside `--repo` too. `--browse-captured` says whether the live part reached `/browse`.
// Prints one JSON object on stdout and nothing else:
//   { result: 'pass'|'drift'|'error', reason: <string|null>, detail: <string|null>, findings: [...], executed: { <file>: <n> } }
// `findings`: `missing` and `zero-cases` (file, screen), `l3-red` (file, screen, cases), `kept-uia-missing` (file, screen, uia), `l3-red-outside` (cases).
// The output holds file names, screen names, case names of L3 and `data-uia` values: no titles, no profile names, no addresses. `detail` has addresses
// as `<url>` and at most 500 characters.
// Exit code: 0 `pass`, 1 `drift`, 2 `error`. A state without full proof never gives `pass` (AD-23); `error` goes before `drift`, `drift` before `pass`.
// The tool does not commit and writes no tracked file of the repo. The writes outside `--work` are `web/page/dist/runtime.js` and `website.js` of `build-page.mjs` (git-ignored),
// the cache of Vitest, and the temp profile folder that the L3 harness makes in the system temp folder for each headless Edge.
// A child that passes its time limit is killed with its whole process tree (`taskkill /T`, Windows only), so no Edge of a hung run stays.
// It runs no live check: no CDP, no Edge with a window, no account (AD-18, AD-19, AD-21). `could-not-run` is not its result: the capture ends the run early (7.5).
import { spawn, spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, readdirSync, realpathSync, statSync } from 'node:fs';
import { createRequire } from 'node:module';
import { basename, dirname, isAbsolute, join, relative, resolve, sep } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { fixtureCaseCounts } from './l3-fixture-cases.mjs';

export const LIMITS_MS = { sanitize: 60_000, build: 180_000, l3: 15 * 60_000 };
const DETAIL_MAX = 500;
const FILE_NAME = /^[A-Za-z0-9][A-Za-z0-9._-]*\.html$/;
const L3_FILTER = 'page/edge/netflix';
const CODES = { pass: 0, drift: 1, error: 2 };

/**
 * A text for the output: addresses as `<url>`, at most 500 characters. An address is a scheme address (`https://...`), a `//host/...` address,
 * a `www.` host, or a host with a dot and a path (`netflix.com/title/1`). With `tail`, the cut keeps the end: the cause of a failed process is at the end of its output.
 */
export function safeText(value, { tail = false } = {}) {
  const text = String(value ?? '')
    .replace(/[a-z][a-z0-9+.-]*:\/\/\S+/gi, '<url>')
    .replace(/(^|[\s"'(=])\/\/[^\s/]+\S*/g, '$1<url>')
    .replace(/\bwww\.\S+/gi, '<url>')
    .replace(/\b[a-z0-9-]+(?:\.[a-z0-9-]+)*\.[a-z]{2,}\/\S*/gi, '<url>')
    .replace(/\s+/g, ' ')
    .trim();
  if (text.length <= DETAIL_MAX) return text;
  return tail ? `...${text.slice(text.length - (DETAIL_MAX - 3))}` : `${text.slice(0, DETAIL_MAX - 3)}...`;
}

/** The output of a failed child for `detail`: the error of the spawn, or the end of stderr (else stdout). */
const childText = (run) => safeText(run.error ?? (run.stderr || run.stdout), { tail: true });

/** An error that carries the `reason` of the result. */
class ToolError extends Error {
  constructor(reason, detail = null) {
    super(detail ?? reason);
    this.reason = reason;
    this.detail = detail;
  }
}

/**
 * The rule of the result (AD-23), in one place. Pure: no file, no process.
 * @param {object} input
 * @param {Array<{ file: string, screen: string }>} input.probe The entries of the list with `probe: true`.
 * @param {boolean} input.browseCaptured Whether the live part reached `/browse`.
 * @param {Iterable<string>} input.present The probe files that the dump has.
 * @param {Record<string, number>|null} [input.executed] The L3 cases that ran on each file; `null` when L3 did not run (then the result is never `pass`).
 * @param {Record<string, string[]>} [input.red] The red L3 cases that stand on each probe file.
 * @param {string[]} [input.redOutside] The red L3 cases that stand on no probe file.
 * @param {Record<string, string[]>} [input.keptMissing] The `KEPT_UIA` values that each file of the dump lacks.
 * @returns {{ result: 'pass'|'drift'|'error', reason: string|null, findings: object[] }}
 */
export function decide({ probe, browseCaptured, present, executed = null, red = {}, redOutside = [], keptMissing = {} }) {
  // No entry to assess is no proof: never `pass`.
  if (!Array.isArray(probe) || probe.length === 0) return { result: 'error', reason: 'internal', findings: [] };
  const have = new Set(present);
  const findings = [];
  for (const { file, screen } of probe) {
    if (!have.has(file)) {
      findings.push({ kind: 'missing', file, screen });
      continue;
    }
    if (executed !== null && (executed[file] ?? 0) === 0) findings.push({ kind: 'zero-cases', file, screen });
    if ((red[file] ?? []).length > 0) findings.push({ kind: 'l3-red', file, screen, cases: [...red[file]] });
    if ((keptMissing[file] ?? []).length > 0) findings.push({ kind: 'kept-uia-missing', file, screen, uia: [...keptMissing[file]] });
  }
  if (redOutside.length > 0) findings.push({ kind: 'l3-red-outside', cases: [...redOutside] });

  const noFile = findings.some((item) => item.kind === 'missing' || item.kind === 'zero-cases');
  // A file that is not in the dump says "drift" only when the live part reached `/browse`; else the run says nothing about the site.
  if (noFile && !browseCaptured) return { result: 'error', reason: 'probe-files-missing', findings };
  if (redOutside.length > 0) return { result: 'error', reason: 'l3-red-outside-dump', findings };
  if (findings.length > 0) return { result: 'drift', reason: null, findings };
  // No L3 run is no proof of the screens: never pass.
  if (executed === null) return { result: 'error', reason: 'internal', findings };
  return { result: 'pass', reason: null, findings };
}

/**
 * The `data-uia` values of `kept` that the repo fixture has and the raw dump has not.
 * @param {{ DOMParser: new () => { parseFromString(text: string, type: string): any } }} window Gives the parser only (jsdom).
 * @returns {string[]} Sorted.
 */
export function missingKeptUia(window, repoHtml, rawHtml, kept) {
  const values = (html) => {
    const document = new window.DOMParser().parseFromString(html, 'text/html');
    return new Set([...document.querySelectorAll('[data-uia]')].map((element) => element.getAttribute('data-uia')));
  };
  const raw = values(rawHtml);
  return [...values(repoHtml)].filter((value) => kept.has(value) && !raw.has(value)).sort();
}

/** The places of `msedge.exe`, as `web/page/edge/harness.ts` looks for it (that file is TypeScript, so it is not imported here). */
export function edgeCandidates(env = process.env) {
  return [env['ProgramFiles(x86)'], env['ProgramFiles'], env['LOCALAPPDATA']]
    .filter((root) => typeof root === 'string' && root !== '')
    .map((root) => join(root, 'Microsoft', 'Edge', 'Application', 'msedge.exe'));
}

const OUTPUT_MAX = 1_000_000;
const KILL_GRACE_MS = 5_000;

/**
 * Kills a process and its children with `taskkill /T` on Windows (a plain kill leaves the workers of Vitest and the Edge of L3); `taskkill` has its own limit of 30 s.
 * On other systems it kills the child only: the tool runs on Windows (ALDER, UM760), and its children there are killed with their tree.
 */
function killTree(child) {
  if (child.pid === undefined) return;
  if (process.platform === 'win32') spawnSync('taskkill', ['/PID', String(child.pid), '/T', '/F'], { windowsHide: true, timeout: 30_000 });
  child.kill('SIGKILL');
}

/**
 * Runs `node <args>` as a child: no shell, a time limit; a child that passes the limit is killed with its tree.
 * Resolves with the exit code (`null` when it did not end), the texts (cut at 1 MB each) and whether the limit stopped it.
 */
export function runNode(args, { cwd, env = process.env, timeout }) {
  return new Promise((done) => {
    const child = spawn(process.execPath, args, { cwd, env, windowsHide: true, stdio: ['ignore', 'pipe', 'pipe'] });
    let stdout = '';
    let stderr = '';
    let timedOut = false;
    let error = null;
    let settled = false;
    const finish = (status) => {
      if (settled) return;
      settled = true;
      clearTimeout(timer);
      done({ status, timedOut, error: timedOut ? null : error, stdout, stderr });
    };
    child.stdout.setEncoding('utf8').on('data', (chunk) => { stdout = (stdout + chunk).slice(0, OUTPUT_MAX); });
    child.stderr.setEncoding('utf8').on('data', (chunk) => { stderr = (stderr + chunk).slice(0, OUTPUT_MAX); });
    child.on('error', (failure) => {
      error = failure.message;
      finish(null);
    });
    child.on('close', (status) => finish(timedOut ? null : status));
    const timer = setTimeout(() => {
      timedOut = true;
      killTree(child);
      // The pipes close with the tree; when a grandchild keeps them, the result does not wait for it, and the pipes do not keep the tool alive.
      setTimeout(() => {
        child.stdout.destroy();
        child.stderr.destroy();
        child.unref();
        finish(null);
      }, KILL_GRACE_MS).unref();
    }, timeout);
  });
}

/** The arguments of the CLI; a bad one is an `error` with the reason `bad-arguments`. */
export function parseArgs(argv) {
  const known = new Map([['--dump', 'dump'], ['--work', 'work'], ['--repo', 'repo'], ['--browse-captured', 'browseCaptured']]);
  const args = {};
  if (argv.length % 2 !== 0) throw new ToolError('bad-arguments', 'every option needs a value');
  for (let i = 0; i < argv.length; i += 2) {
    const key = known.get(argv[i]);
    if (key === undefined) throw new ToolError('bad-arguments', `unknown option ${safeText(argv[i])}`);
    if (args[key] !== undefined) throw new ToolError('bad-arguments', `option ${argv[i]} is given twice`);
    if (argv[i + 1].trim() === '') throw new ToolError('bad-arguments', `option ${argv[i]} has an empty value`);
    args[key] = argv[i + 1];
  }
  for (const [option, key] of known) if (args[key] === undefined) throw new ToolError('bad-arguments', `option ${option} is required`);
  if (args.browseCaptured !== 'yes' && args.browseCaptured !== 'no') throw new ToolError('bad-arguments', '--browse-captured is yes or no');
  return { dump: resolve(args.dump), work: resolve(args.work), repo: resolve(args.repo), browseCaptured: args.browseCaptured === 'yes' };
}

const isFolder = (path) => existsSync(path) && statSync(path).isDirectory();
const isFile = (path) => existsSync(path) && statSync(path).isFile();

/** The real path of the nearest folder that exists, with the names below it appended: a junction in the path of a folder that is not made yet still counts. */
function realOrSame(path) {
  let head = path;
  const tail = [];
  while (!existsSync(head)) {
    const parent = dirname(head);
    if (parent === head) return path;
    tail.unshift(basename(head));
    head = parent;
  }
  // `.native` also gives the long names of 8.3 short names (`FPIEC~1`), so a short path into the repo is seen as in the repo.
  return join(realpathSync.native(head), ...tail);
}

/** Whether `path` is `repo` or lies in it, by real paths. `..x` is a folder of the repo; only `..` and `..\` lead out of it. */
function isInRepo(path, repo) {
  const rel = relative(realOrSame(repo), realOrSame(path));
  return rel === '' || (rel !== '..' && !rel.startsWith(`..${sep}`) && !isAbsolute(rel));
}

function checkWork(work, repo) {
  if (isInRepo(work, repo)) throw new ToolError('work-in-repo', 'the work folder is inside the repo');
  if (existsSync(work) && (!statSync(work).isDirectory() || readdirSync(work).length > 0)) throw new ToolError('work-not-empty', 'the work folder is not empty');
}

/** The steps up to the dump files; every failure of the tool is a `ToolError`. */
function readList(repo) {
  const fixtures = join(repo, 'web', 'page', 'drivers', 'netflix', 'fixtures');
  const listFile = join(fixtures, 'screens.json');
  let entries;
  try {
    entries = JSON.parse(readFileSync(listFile, 'utf8'));
  } catch (error) {
    throw new ToolError('bad-arguments', `the list of the fixtures is not readable: ${safeText(error instanceof Error ? error.message : error)}`);
  }
  if (!Array.isArray(entries) || entries.some((entry) => typeof entry?.file !== 'string' || !FILE_NAME.test(entry.file) || typeof entry?.screen !== 'string')) {
    throw new ToolError('bad-arguments', 'the list of the fixtures is not a list of entries with a file and a screen');
  }
  return { fixtures, entries, probe: entries.filter((entry) => entry.probe === true).map(({ file, screen }) => ({ file, screen })) };
}

/**
 * Sorts the red cases of the JSON report of Vitest. A red case stands on the probe files of its `meta.fixtures`; a red case with none, a file of tests that
 * Vitest could not run (it has no case), or a file of tests with an error of its own (`message`), stands on no probe file (`redOutside`, an `error`: it says nothing of the site).
 * @param {{ testResults?: Array<object> }} l3Report
 * @param {Set<string>} probeFiles
 * @returns {{ red: Record<string, string[]>, redOutside: string[], anyRed: boolean }} Names sorted and unique.
 */
export function classifyL3(l3Report, probeFiles) {
  const red = {};
  const redOutside = [];
  let anyRed = false;
  for (const result of l3Report?.testResults ?? []) {
    const cases = (result?.assertionResults ?? []).filter((item) => item?.status === 'failed');
    for (const item of cases) {
      anyRed = true;
      const name = String(item.fullName ?? item.title ?? 'case');
      const files = (Array.isArray(item.meta?.fixtures) ? item.meta.fixtures : []).filter((file) => probeFiles.has(file));
      if (files.length === 0) redOutside.push(name);
      for (const file of new Set(files)) (red[file] ??= []).push(name);
    }
    // A file of tests that failed with no red case, or with an error of its own (`message`: a hook of the file, the start of Edge, the collection),
    // is a failure of the run, not of a screen; red cases next to it do not make it drift.
    if (result?.status === 'failed' && (cases.length === 0 || (typeof result.message === 'string' && result.message.trim() !== ''))) {
      anyRed = true;
      redOutside.push(`suite ${String(result.name ?? '').split(/[\\/]/).pop()}`);
    }
  }
  for (const file of Object.keys(red)) red[file] = [...new Set(red[file])].sort();
  return { red, redOutside: [...new Set(redOutside)].sort(), anyRed };
}

function report(result) {
  return { result: result.result, reason: result.reason ?? null, detail: result.detail ?? null, findings: result.findings ?? [], executed: result.executed ?? {} };
}

/**
 * Assesses a dump. Returns the object of the result; throws a `ToolError` for a failure of the tool.
 * @param {{ dump: string, work: string, repo: string, browseCaptured: boolean }} args
 */
async function assess({ dump, work, repo: given, browseCaptured }, limits) {
  // The real path of the repo: the sanitizer runs its CLI only when `argv[1]` is its real path, so a `--repo` through a junction must not reach it.
  const repo = realOrSame(given);
  const web = join(repo, 'web');
  const vitest = join(web, 'node_modules', 'vitest', 'vitest.mjs');
  if (!isFile(vitest) || !isFolder(join(web, 'node_modules', 'jsdom'))) throw new ToolError('no-node-modules', 'web/node_modules of the repo has no vitest or jsdom; run `npm ci` in web/');
  checkWork(work, repo);
  if (!isFolder(dump)) throw new ToolError('bad-arguments', 'the dump is not a folder');
  // A dump in the repo (the fixtures themselves, or an old copy) is no fresh capture: it would compare the fixtures with themselves and give pass (AD-23).
  if (isInRepo(dump, repo)) throw new ToolError('dump-in-repo', 'the dump folder is inside the repo');
  const { fixtures, entries, probe } = readList(repo);

  const present = probe.filter(({ file }) => isFile(join(dump, file))).map(({ file }) => file);
  const missing = probe.filter(({ file }) => !present.includes(file));
  // Without the live part on `/browse` a missing file is an error at once: the run would say nothing about the site, so L3 does not run.
  if (missing.length > 0 && !browseCaptured) return { ...decide({ probe, browseCaptured, present, executed: null }), detail: null, executed: {} };
  if (present.length === 0) return { ...decide({ probe, browseCaptured, present, executed: null }), detail: null, executed: {} };

  // The conditions of L3 are checked before the first write, so a failed run leaves the work folder as it found it.
  if (!isFile(join(web, 'contracts', 'host', 'host-literals.json'))) throw new ToolError('no-host-literals', 'web/contracts/host/host-literals.json is missing; run `npm run contracts` in web/');
  if (!edgeCandidates().some((path) => existsSync(path))) throw new ToolError('no-edge', 'msedge.exe not found');

  // Step 1: the sanitizer of the repo, one process per file, into <work>/fixtures.
  const out = join(work, 'fixtures');
  mkdirSync(out, { recursive: true });
  const date = new Date().toISOString().slice(0, 10);
  const sanitizer = join(web, 'scripts', 'sanitize-fixture.mjs');
  for (const { file, screen } of probe.filter((entry) => present.includes(entry.file))) {
    const run = await runNode([sanitizer, '--in', join(dump, file), '--out', join(out, file), '--screen', screen, '--date', date], { cwd: repo, timeout: limits.sanitize });
    if (run.status !== 0 || !isFile(join(out, file))) {
      throw new ToolError('sanitize-failed', `${file}: ${run.timedOut ? 'time limit' : `exit ${run.status}`} ${childText(run)}`);
    }
  }

  // Step 3 (before the long step 2): the `data-uia` values of `KEPT_UIA` that the repo fixture has and the raw dump has not.
  const { KEPT_UIA } = await import(pathToFileURL(sanitizer).href);
  const { JSDOM } = createRequire(join(web, 'package.json'))('jsdom');
  const dom = new JSDOM('');
  const keptMissing = {};
  try {
    for (const file of present) {
      keptMissing[file] = missingKeptUia(dom.window, readFileSync(join(fixtures, file), 'utf8'), readFileSync(join(dump, file), 'utf8'), KEPT_UIA);
    }
  } finally {
    dom.window.close();
  }

  // Step 2: L3 on the sanitized dump, headless Edge (AD-19).
  const build = await runNode([join(web, 'scripts', 'build-page.mjs')], { cwd: repo, timeout: limits.build });
  if (build.status !== 0) throw new ToolError('build-page-failed', `${build.timedOut ? 'time limit' : `exit ${build.status}`} ${childText(build)}`);
  const reportFile = join(work, 'l3-report.json');
  const l3 = await runNode([vitest, 'run', '--config', 'vitest.edge.config.ts', L3_FILTER, '--reporter=json', `--outputFile.json=${reportFile}`], {
    cwd: web,
    env: { ...process.env, MS_FIXTURE_DIR: out },
    timeout: limits.l3,
  });
  if (l3.timedOut) throw new ToolError('l3-timeout', `L3 did not end in ${Math.round(limits.l3 / 1000)} s`);
  let l3Report;
  try {
    l3Report = JSON.parse(readFileSync(reportFile, 'utf8'));
  } catch {
    throw new ToolError('l3-no-report', `L3 wrote no report (exit ${l3.status}) ${childText(l3)}`);
  }
  if (!Array.isArray(l3Report?.testResults)) throw new ToolError('l3-no-report', `the report of L3 has no list of test files (exit ${l3.status}) ${childText(l3)}`);

  const counts = fixtureCaseCounts(l3Report, entries);
  const executed = {};
  for (const row of counts.rows) if (row.probe && present.includes(row.file)) executed[row.file] = row.executed;

  const { red, redOutside, anyRed } = classifyL3(l3Report, new Set(probe.map((entry) => entry.file)));
  // Vitest says red, the report does not say where: not a proof of anything.
  if (l3.status !== 0 && !anyRed) throw new ToolError('l3-no-report', `L3 exit ${l3.status} with no red case in the report ${childText(l3)}`);

  return { ...decide({ probe, browseCaptured, present, executed, red, redOutside, keptMissing }), detail: null, executed };
}

/**
 * Runs the CLI; prints one JSON object. Returns the exit code and the object.
 * @returns {Promise<{ code: 0|1|2, result: object }>}
 */
export async function main(argv, out = console.log, limits = LIMITS_MS) {
  let result;
  try {
    result = report(await assess(parseArgs(argv), limits));
  } catch (error) {
    if (error instanceof ToolError) result = report({ result: 'error', reason: error.reason, detail: error.detail === null ? null : safeText(error.detail) });
    else result = report({ result: 'error', reason: 'internal', detail: safeText(error instanceof Error ? error.message : error) });
  }
  out(JSON.stringify(result));
  return { code: CODES[result.result], result };
}

// Started as a script; a test imports the functions without starting it. Compared by real path, so a junction or a drive letter in another case still starts it.
const sameFile = (a, b) => {
  try {
    return realpathSync(a).toLowerCase() === realpathSync(b).toLowerCase();
  } catch {
    // `argv[1]` that is no file (a REPL, `node -e`): the module was imported, not started.
    return false;
  }
};
if (process.argv[1] && sameFile(fileURLToPath(import.meta.url), resolve(process.argv[1]))) process.exitCode = (await main(process.argv.slice(2))).code;
