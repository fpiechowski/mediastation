// L3 cases of the first playback fact of the Netflix driver (AD-19, ticket 4.17): `watch.html` in a real headless Edge, with a player model in the page,
// through the transport of the host. The model is the one of the L2 tests (`player-model.fixture.ts`): the test builds that module with esbuild into a
// script and registers it with `Page.addScriptToEvaluateOnNewDocument` before `openFixture`, so it runs before the bundle and sets `window.netflix`.
// Only the code comes from that script; the data of the call (`show`, `movie` and the ids) come from the import of the same module in this file, so
// no second copy of a value exists. The file is outside `tsc` (see harness.ts). Run by `npm run test:edge`; none of the cases skips.
//
// The page has no video stream (AD-19: the fixtures of `watch` run with no stream, and DRM stays a live check). The `<video>` of the fixture reports
// `paused`, `readyState 0` and `NaN` as the duration, so the runtime sends no fact. The stimulus is the state of the element and the `playing` event,
// put in the page by `Runtime.evaluate`, as the other L3 cases do: `state`, `position` and `duration` are what the runtime reads from the element.
// A case waits for the fact of the binding, never for a fixed time (DW-463).
//
// What the L2 tests (`playback.test.ts`) check and L3 does not repeat: the variants of the model (a prefix of the language, a query in the address, an id
// as a number or as text, a session with no title, a preview session, two `watch` sessions, no `currentEpisode`, a bad `seasons`), the change of the state
// (`pause`, `pagehide`, a move to `/browse`, the `error` and `limit` screens), the heartbeat, the next episode in one document and the `media` fact.
import { mkdtempSync, readdirSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { build } from 'esbuild';
import { afterEach, describe, expect, it } from 'vitest';
import { EPISODE_ID, FILM_ID, SERIES_ID, movie, show } from '../drivers/netflix/player-model.fixture';
import { fixtureCase, fixtureSuite } from './fixture-cases';
import { launchEdge, type EdgeRun, type PageMessage } from './harness';
import { messagesOf } from './page-steps';

const FIXTURES_DIR = fileURLToPath(new URL('../drivers/netflix/fixtures/', import.meta.url));
const MANIFEST_FILE = join(FIXTURES_DIR, '..', 'manifest.json');
const MODEL_FILE = fileURLToPath(new URL('../drivers/netflix/player-model.fixture.ts', import.meta.url));
const REPO_ROOT = fileURLToPath(new URL('../../../', import.meta.url));

// The state that the stimulus gives the element: the values differ from the ones of the L2 tests.
const POSITION = 42.5;
const DURATION = 3000;

let run: EdgeRun | null = null;
const roots: string[] = [];

function newRoot(): string {
  const root = mkdtempSync(join(tmpdir(), 'ms-l3-root-'));
  roots.push(root);
  return root;
}

afterEach(async () => {
  const current = run;
  run = null;
  try {
    if (current !== null) await current.close();
  } finally {
    for (const root of roots.splice(0)) rmSync(root, { recursive: true, force: true });
  }
});

/** The screen that the list `fixtures/screens.json` gives for the file: the driver has to report the same. */
function listedScreen(file: string): string {
  const list = JSON.parse(readFileSync(join(FIXTURES_DIR, 'screens.json'), 'utf8')) as Array<{ file: string; screen: string }>;
  const entry = list.find((item) => item.file === file);
  if (entry === undefined) throw new Error(`no entry for ${file} in screens.json`);
  return entry.screen;
}

function startUrl(): string {
  return (JSON.parse(readFileSync(MANIFEST_FILE, 'utf8')) as { startUrl: string }).startUrl;
}

// --- the model of the page ------------------------------------------------------------------------------------------------------------------

let modelCode: Promise<string> | null = null; // one esbuild run per file

/**
 * The script of the page: the code of `player-model.fixture.ts` as an IIFE inside an arrow function (so the page keeps no global name but
 * `window.netflix`), then `window.netflix = playingModel(...)` with the data of the call as JSON.
 */
async function modelScript(key: string, video: unknown): Promise<string> {
  modelCode ??= build({
    entryPoints: [MODEL_FILE],
    bundle: true,
    format: 'iife',
    globalName: 'playerModel',
    platform: 'browser',
    target: 'es2022',
    write: false,
    logLevel: 'silent',
  }).then((out) => out.outputFiles[0]!.text);
  return `(() => {\n${await modelCode}\nwindow.netflix = playerModel.playingModel(${JSON.stringify(key)}, ${JSON.stringify(video)});\n})();`;
}

/** Starts Edge, gives the page the model (before the bundle), opens `watch.html` under `path` and waits for the `hello` of the page. */
async function start(path: string, key: string, video: unknown): Promise<EdgeRun> {
  run = await launchEdge({ tempRoot: newRoot() });
  await run.cdp.send('Page.addScriptToEvaluateOnNewDocument', { source: await modelScript(key, video) });
  await run.openFixture({ driver: 'netflix', file: 'watch.html', url: new URL(path, startUrl()).href });
  await run.waitMessage((message) => message.type === 'hello');
  return run;
}

/** The state of the `<video>` of a player that plays, with no stream, then the `playing` event: what the runtime reads for the first fact. */
const STIMULUS = `(() => {
  const video = document.querySelector('video');
  const own = (name, value) => Object.defineProperty(video, name, { configurable: true, get: () => value });
  own('paused', false);
  own('ended', false);
  own('readyState', 4);
  own('currentTime', ${POSITION});
  own('duration', ${DURATION});
  video.dispatchEvent(new Event('playing'));
  return true;
})()`;

/**
 * Opens the page with the model, checks the screen, checks that no fact comes before the stimulus, gives the stimulus and waits for the fact.
 * Exactly one `playback` envelope has to come.
 */
async function firstFact(path: string, key: string, video: unknown): Promise<{ current: EdgeRun; fact: PageMessage }> {
  const current = await start(path, key, video);
  const screen = await current.waitMessage((message) => message.type === 'screen');
  expect(screen.payload).toEqual({ name: listedScreen('watch.html'), root: false });
  expect(screen.payload.name).toBe('watch');
  await current.settle();
  expect(messagesOf(current, 'playback'), 'a fact came before the stimulus').toEqual([]);

  await current.cdp.evaluate(STIMULUS);
  const fact = await current.waitMessage((message) => message.type === 'playback');
  await current.settle();
  expect(messagesOf(current, 'playback'), 'the stimulus gave more than one fact').toHaveLength(1);
  return { current, fact };
}

// --- the expected fact ----------------------------------------------------------------------------------------------------------------------

type Fields = Record<string, unknown>;

/** The fields of the stimulus: the same for an episode and a film. */
function playingFields(): Fields {
  return { state: 'playing', position: POSITION, duration: DURATION };
}

/** The fields of an episode from the model: `season`, `episode` and `lastInSeason` come from `seasons` for the id of the playing episode. */
function expectedEpisode(video: typeof show, id: string): Fields {
  for (const season of video.seasons) {
    const episode = season.episodes.find((item) => String(item.id) === id);
    if (episode === undefined) continue;
    return {
      ...playingFields(),
      title: video.title,
      kind: 'episode',
      videoId: id,
      seriesId: String(video.id),
      season: season.seq,
      episode: episode.seq,
      lastInSeason: !season.episodes.some((item) => item.seq > episode.seq),
    };
  }
  throw new Error(`no episode ${id} in the model`);
}

/** The fields of a film from the model: the kind and four `null` fields. */
function expectedFilm(video: typeof movie, id: string): Fields {
  return { ...playingFields(), title: video.title, kind: 'film', videoId: id, seriesId: null, season: null, episode: null, lastInSeason: null };
}

/** One line for each field that differs, is missing or is more than expected; each line starts with the name of the field. */
function factMismatches(actual: Fields, expected: Fields): string[] {
  const lines: string[] = [];
  for (const name of new Set([...Object.keys(expected), ...Object.keys(actual)])) {
    if (!(name in actual)) lines.push(`${name}: missing, expected ${JSON.stringify(expected[name])}`);
    else if (!(name in expected)) lines.push(`${name}: not expected, got ${JSON.stringify(actual[name])}`);
    else if (JSON.stringify(actual[name]) !== JSON.stringify(expected[name])) lines.push(`${name}: expected ${JSON.stringify(expected[name])}, got ${JSON.stringify(actual[name])}`);
  }
  return lines;
}

/** The envelope is a `playback` message of the version 1 with no id, and every field of its payload is the one of the model. The failure names each bad field. */
function expectFactOfModel(message: PageMessage, expected: Fields): void {
  expect({ v: message.v, type: message.type, id: message.id }).toEqual({ v: 1, type: 'playback', id: null });
  const lines = factMismatches(message.payload as Fields, expected);
  if (lines.length > 0) throw new Error(`the playback fact differs from the model in ${lines.length} field(s):\n${lines.join('\n')}`);
}

// --- the cases ------------------------------------------------------------------------------------------------------------------------------

fixtureSuite(['watch.html'], 'watch.html: the first pagePlayback from the injected player model', () => {
  fixtureCase(['watch.html'], 'an episode at the address of the series: the AD-7 fields of the entry of the watch session', async () => {
    const { current, fact } = await firstFact(`/watch/${SERIES_ID}`, EPISODE_ID, show);
    expectFactOfModel(fact, expectedEpisode(show, EPISODE_ID));
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['watch.html'], 'a film: kind film and four null fields', async () => {
    const { current, fact } = await firstFact(`/watch/${FILM_ID}`, FILM_ID, movie);
    expectFactOfModel(fact, expectedFilm(movie, FILM_ID));
    expect(current.errors).toEqual([]);
  });

  fixtureCase(['watch.html'], 'a copy of the model with another episode id gives a failure that names the field', async () => {
    // The first episode of the model that is not the one of the case; the copy is made in memory.
    const other = show.seasons.flatMap((season) => season.episodes).find((episode) => String(episode.id) !== EPISODE_ID);
    if (other === undefined) throw new Error('the model has no second episode');
    const copy = { ...show, currentEpisode: other.id };
    const { current, fact } = await firstFact(`/watch/${SERIES_ID}`, String(other.id), copy);

    // The page took the id from the session of the injected model, not from the address (the address names the series in both cases).
    expect((fact.payload as Fields).videoId).toBe(String(other.id));

    // The same check as the episode case: it is red for the other id, and its message names exactly the fields that differ.
    const expected = expectedEpisode(show, EPISODE_ID);
    expect(factMismatches(fact.payload as Fields, expected).map((line) => line.split(':')[0])).toEqual(['videoId', 'episode']);
    let failure = '';
    try {
      expectFactOfModel(fact, expected);
    } catch (error) {
      failure = error instanceof Error ? error.message : String(error);
    }
    expect(failure, 'the check of the episode case passed for a model of another episode').toMatch(/^the playback fact differs from the model in 2 field\(s\):/);
    expect(failure).toMatch(/^videoId: /m);
    expect(failure).toMatch(/^episode: /m);
    expect(current.errors).toEqual([]);
  });
});

// --- one model: no second copy of a value of it ---------------------------------------------------------------------------------------------

interface TextFile {
  /** From the root of the repo, with `/`. */
  path: string;
  text: string;
}

const SCAN_DIRS = ['web', 'tools'];
const SKIPPED_DIRS = new Set(['node_modules', 'dist']);
const TEXT_FILE = /\.(ts|tsx|mjs|js|json|html)$/;
const MODEL_PATH = 'web/page/drivers/netflix/player-model.fixture.ts';

/** The text files of `web/` and `tools/`, except the folders of installed and built files. */
function repoTextFiles(): TextFile[] {
  const files: TextFile[] = [];
  const walk = (path: string): void => {
    for (const entry of readdirSync(join(REPO_ROOT, path), { withFileTypes: true })) {
      if (entry.isDirectory()) {
        if (!SKIPPED_DIRS.has(entry.name)) walk(`${path}/${entry.name}`);
      } else if (entry.isFile() && TEXT_FILE.test(entry.name)) {
        files.push({ path: `${path}/${entry.name}`, text: readFileSync(join(REPO_ROOT, path, entry.name), 'utf8') });
      }
    }
  };
  for (const dir of SCAN_DIRS) walk(dir);
  return files;
}

/** The files that may hold the value: the model, and the L2 tests (`*.test.ts` under `web/page/`, not `*.edge.test.ts`). */
function mayHoldModelValues(path: string): boolean {
  return path === MODEL_PATH || (/^web\/page\/.*\.test\.ts$/.test(path) && !path.endsWith('.edge.test.ts'));
}

/** The paths of the files that hold `value` and are not allowed to. */
function copiesOutsideTheModel(value: string, files: readonly TextFile[]): string[] {
  return files.filter((file) => file.text.includes(value) && !mayHoldModelValues(file.path)).map((file) => file.path);
}

describe('the player model of L3', () => {
  it('comes from player-model.fixture.ts: no second copy of the episode id', () => {
    const copies = copiesOutsideTheModel(EPISODE_ID, repoTextFiles());
    expect(copies, `a second copy of the episode id is in: ${copies.join(', ')}`).toEqual([]);
  });

  it('a second copy of the episode id in another file is found', () => {
    const copy: TextFile = { path: 'web/page/edge/copy.edge.test.ts', text: `const episode = '${EPISODE_ID}';\n` };
    expect(copiesOutsideTheModel(EPISODE_ID, [...repoTextFiles(), copy])).toEqual([copy.path]);
  });
});
