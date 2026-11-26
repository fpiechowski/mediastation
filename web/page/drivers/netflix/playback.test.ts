// @vitest-environment jsdom
// Metadane faktu `playback` przez cały runtime, na fixture'ach: prawdziwy driver, `<video>` z `watch.html` i koperta z bindingu, a model odtwarzacza to obiekt na `window`.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { PLAYBACK_CHECK_MS } from '../../runtime/playback';
import { start, type PageConfig, type PageWindow } from '../../runtime/runtime';
import browseFixture from './fixtures/browse.html?raw';
import errorFixture from './fixtures/error.html?raw';
import modalFixture from './fixtures/modal.html?raw';
import watchFixture from './fixtures/watch.html?raw';
import {
  EPISODE_ID,
  FILM_ID,
  movie,
  netflixModel,
  OTHER_WATCH_SESSION,
  playingModel,
  PREVIEW_SESSION,
  SERIES_ID,
  show,
  WATCH_SESSION,
  type PlayerModel,
} from './player-model.fixture';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };

type Globals = Record<string, unknown>;

/** Player model as measured: the entry under `key` and one `watch…` session whose `getMovieId()` is `movieId` (by default the key). */
function setModel(key: string, video: unknown, movieId: unknown = key): void {
  (window as unknown as Globals).netflix = playingModel(key, video, movieId);
}

function setPlayer(model: PlayerModel): void {
  (window as unknown as Globals).netflix = netflixModel(model);
}

/** The measured model with one `playerApp` method replaced, e.g. by one that throws. */
function patchPlayerApp(model: unknown, patch: Record<string, unknown>): void {
  const playerApp = (model as { appContext: { state: { playerApp: Record<string, unknown> } } }).appContext.state.playerApp;
  Object.assign(playerApp, patch);
  (window as unknown as Globals).netflix = model;
}

const fail = () => {
  throw new Error('player api');
};

function load(html: string, path: string): void {
  document.documentElement.innerHTML = new DOMParser().parseFromString(html, 'text/html').documentElement.innerHTML;
  window.history.replaceState(null, '', path);
}

function videoElement(props: Partial<Record<'currentTime' | 'duration' | 'paused' | 'ended' | 'readyState' | 'error', unknown>> = {}): HTMLVideoElement {
  const video = document.querySelector('video')!;
  const state = { currentTime: 120.5, duration: 1500, paused: false, ended: false, readyState: 4, error: null, ...props };
  for (const [key, value] of Object.entries(state)) Object.defineProperty(video, key, { configurable: true, writable: true, value });
  return video;
}

const observers: MutationObserver[] = [];
const RealObserver = window.MutationObserver;
window.MutationObserver = class extends RealObserver {
  constructor(callback: MutationCallback) {
    super(callback);
    observers.push(this);
  }
};

type Listening = { addEventListener: (...args: never[]) => void; removeEventListener: (...args: never[]) => void };
const spies: Array<{ target: Listening; spy: { mock: { calls: unknown[][] } } }> = [];

let sent: Array<{ v: number; type: string; id: unknown; payload: unknown }> = [];

function testWindow(): PageWindow {
  const page: PageWindow = new Proxy(window as unknown as PageWindow, {
    get(target, key) {
      if (key === 'top') return page;
      const value = Reflect.get(target, key) as unknown;
      // `MediaKeySystemAccess` stays unbound: a bound function has no `prototype`, and the `media` patch replaces `createMediaKeys` on it.
      return typeof value === 'function' && key !== 'MutationObserver' && key !== 'MediaKeySystemAccess' ? (value as (...args: unknown[]) => unknown).bind(target) : value;
    },
  });
  return page;
}

async function startRuntime(): Promise<void> {
  vi.resetModules();
  const { netflixDriver } = await import('./driver');
  (window as unknown as Globals).__msBridge = (json: string) => sent.push(JSON.parse(json) as (typeof sent)[number]);
  start(config, testWindow(), { netflix: netflixDriver });
}

const facts = () => sent.filter((message) => message.type === 'playback');
const check = async () => {
  await vi.advanceTimersByTimeAsync(PLAYBACK_CHECK_MS);
};

beforeEach(() => {
  vi.useFakeTimers();
  // jsdom nie nawiguje, więc znacznik przeładowania przeżyłby do następnego testu i uzbroił trzymanie.
  window.sessionStorage.clear();
  sent = [];
  delete (window as unknown as Globals).netflix;
  for (const target of [window, document] as unknown as Listening[]) spies.push({ target, spy: vi.spyOn(target, 'addEventListener') as never });
});

afterEach(() => {
  for (const { target, spy } of spies.splice(0)) {
    for (const call of spy.mock.calls) (target.removeEventListener as (...args: unknown[]) => void)(...call);
  }
  for (const observer of observers.splice(0)) observer.disconnect();
  vi.clearAllTimers();
  vi.useRealTimers();
  vi.restoreAllMocks();
});

describe('film', () => {
  it('`kind: film`, `videoId` from the session and four `null` fields', async () => {
    load(watchFixture, `/watch/${FILM_ID}`);
    videoElement();
    setModel(FILM_ID, movie);
    await startRuntime();

    await check();

    expect(facts()).toStrictEqual([
      {
        v: 1,
        type: 'playback',
        id: null,
        payload: { state: 'playing', position: 120.5, duration: 1500, title: 'Film z modelu', kind: 'film', videoId: FILM_ID, seriesId: null, season: null, episode: null, lastInSeason: null },
      },
    ]);
  });

  it('adres z prefiksem języka i z zapytaniem: tak samo', async () => {
    load(watchFixture, `/pl-pl/watch/${FILM_ID}?trackId=1`);
    videoElement();
    setModel(FILM_ID, movie);
    await startRuntime();

    await check();

    expect(facts()[0]!.payload).toMatchObject({ kind: 'film', videoId: FILM_ID });
  });
});

describe('odcinek', () => {
  it('`title` serialu, `seriesId` z `video.id`, `videoId` z `currentEpisode`, numery z `seq` i `lastInSeason: false`', async () => {
    load(watchFixture, `/watch/${EPISODE_ID}`);
    videoElement();
    setModel(EPISODE_ID, show);
    await startRuntime();

    await check();

    expect(facts()[0]!.payload).toStrictEqual({
      state: 'playing',
      position: 120.5,
      duration: 1500,
      title: 'Serial z modelu',
      kind: 'episode',
      videoId: EPISODE_ID,
      seriesId: SERIES_ID,
      season: 1,
      episode: 2,
      lastInSeason: false,
    });
  });

  it('największe `seq` w sezonie: `lastInSeason: true`', async () => {
    load(watchFixture, '/watch/82000103');
    videoElement();
    setModel('82000103', { ...show, currentEpisode: 82000103 });
    await startRuntime();

    await check();

    expect(facts()[0]!.payload).toMatchObject({ season: 1, episode: 3, lastInSeason: true });
  });

  it('sezon z jednym odcinkiem: numery tego sezonu i `lastInSeason: true`', async () => {
    load(watchFixture, '/watch/82000201');
    videoElement();
    setModel('82000201', { ...show, currentEpisode: 82000201 });
    await startRuntime();

    await check();

    expect(facts()[0]!.payload).toMatchObject({ season: 2, episode: 1, lastInSeason: true });
  });

  it.each([
    ['największe `seq` nie jest ostatnie na liście', 82000103, true],
    ['ostatni na liście nie ma największego `seq`', 82000102, false],
  ])('kolejność listy nie decyduje: %s', async (_name, current, expected) => {
    const seasons = [{ seq: 1, episodes: [{ id: 82000103, seq: 3 }, { id: 82000101, seq: 1 }, { id: 82000102, seq: 2 }] }];
    load(watchFixture, `/watch/${current}`);
    videoElement();
    setModel(String(current), { ...show, currentEpisode: current, seasons });
    await startRuntime();

    await check();

    expect(facts()[0]!.payload).toMatchObject({ lastInSeason: expected });
  });

  it('sąsiad ze złym `seq` obok największego dobrego nie zmienia `lastInSeason: true`', async () => {
    const seasons = [{ seq: 1, episodes: [{ id: Number(EPISODE_ID), seq: 2 }, { id: 82000103, seq: '9' }, { id: 82000104, seq: null }] }];
    load(watchFixture, `/watch/${EPISODE_ID}`);
    videoElement();
    setModel(EPISODE_ID, { ...show, seasons });
    await startRuntime();

    await check();

    expect(facts()[0]!.payload).toMatchObject({ season: 1, episode: 2, lastInSeason: true });
  });

  it.each([
    ['bez `id`: `seriesId: null`', { id: undefined }, null],
    ['`id` i `currentEpisode` jako tekst: to samo co liczby', { id: SERIES_ID, currentEpisode: EPISODE_ID, seasons: [{ seq: 1, episodes: [{ id: EPISODE_ID, seq: 2 }, { id: '82000103', seq: 3 }] }] }, SERIES_ID],
  ])('%s', async (_name, change, seriesId) => {
    load(watchFixture, `/watch/${EPISODE_ID}`);
    videoElement();
    setModel(EPISODE_ID, { ...show, ...change });
    await startRuntime();

    await check();

    expect(facts()[0]!.payload).toStrictEqual({
      state: 'playing',
      position: 120.5,
      duration: 1500,
      title: 'Serial z modelu',
      kind: 'episode',
      videoId: EPISODE_ID,
      seriesId,
      season: 1,
      episode: 2,
      lastInSeason: false,
    });
  });

  it('without `currentEpisode`: `videoId` from the session, not from the address', async () => {
    load(watchFixture, `/watch/${SERIES_ID}`);
    videoElement();
    const { currentEpisode: _currentEpisode, ...noCurrent } = show;
    setModel(EPISODE_ID, noCurrent);
    await startRuntime();

    await check();

    expect(facts()[0]!.payload).toMatchObject({ videoId: EPISODE_ID, seriesId: SERIES_ID, season: 1, episode: 2 });
  });

  it.each([
    ['puste `seasons`', { seasons: [] }],
    ['bez `seasons`', { seasons: undefined }],
    ['`seasons` nie są listą', { seasons: 'x' }],
    ['brak wpisu odcinka', { seasons: [{ seq: 1, episodes: [{ id: 1, seq: 1 }] }] }],
    ['sezon bez listy odcinków', { seasons: [{ seq: 1 }] }],
    ['`seq` odcinka nie jest liczbą', { seasons: [{ seq: 1, episodes: [{ id: Number(EPISODE_ID), seq: '2' }] }] }],
    ['`seq` odcinka 0', { seasons: [{ seq: 1, episodes: [{ id: Number(EPISODE_ID), seq: 0 }] }] }],
    ['`seq` odcinka ułamkowe', { seasons: [{ seq: 1, episodes: [{ id: Number(EPISODE_ID), seq: 1.5 }] }] }],
    ['`seq` sezonu nie jest liczbą', { seasons: [{ episodes: [{ id: Number(EPISODE_ID), seq: 2 }] }] }],
  ])('%s: `season`, `episode`, `lastInSeason` to `null`, reszta jak przy odcinku', async (_name, change) => {
    load(watchFixture, `/watch/${EPISODE_ID}`);
    videoElement();
    setModel(EPISODE_ID, { ...show, ...change });
    await startRuntime();

    await check();

    expect(facts()[0]!.payload).toStrictEqual({
      state: 'playing',
      position: 120.5,
      duration: 1500,
      title: 'Serial z modelu',
      kind: 'episode',
      videoId: EPISODE_ID,
      seriesId: SERIES_ID,
      season: null,
      episode: null,
      lastInSeason: null,
    });
  });
});

// DW-135, measurement 2026-11-09: `/watch` loaded from an address (`location.assign`, reload, adoption, `page-error`, a link) keeps the series id
// in the address, while the model keys its only entry by the episode, which the `watch…` session plays.
describe('the `watch…` player session picks the entry, not the address', () => {
  const episodeFact = {
    state: 'playing',
    position: 120.5,
    duration: 1500,
    title: 'Serial z modelu',
    kind: 'episode',
    videoId: EPISODE_ID,
    seriesId: SERIES_ID,
    season: 1,
    episode: 2,
    lastInSeason: false,
  };

  it('route from an address: the address has the series id, the entry and the session the episode', async () => {
    load(watchFixture, `/watch/${SERIES_ID}`);
    videoElement();
    setModel(EPISODE_ID, show);
    await startRuntime();

    await check();

    expect(facts().map((message) => message.payload)).toStrictEqual([episodeFact]);
  });

  it.each([
    ['text', EPISODE_ID],
    ['a number', Number(EPISODE_ID)],
  ])('`getMovieId()` as %s: the same episode fact', async (_name, movieId) => {
    load(watchFixture, `/watch/${SERIES_ID}`);
    videoElement();
    setModel(EPISODE_ID, show, movieId);
    await startRuntime();

    await check();

    expect(facts()[0]!.payload).toStrictEqual(episodeFact);
  });

  it.each([
    ['text', FILM_ID],
    ['a number', Number(FILM_ID)],
  ])('`getMovieId()` as %s: the same film fact', async (_name, movieId) => {
    load(watchFixture, `/watch/${FILM_ID}`);
    videoElement();
    setModel(FILM_ID, movie, movieId);
    await startRuntime();

    await check();

    expect(facts()[0]!.payload).toMatchObject({ title: 'Film z modelu', kind: 'film', videoId: FILM_ID, seriesId: null });
  });

  it('film with an address id other than the session title: `videoId` from the session', async () => {
    load(watchFixture, '/watch/81000009');
    videoElement();
    setModel(FILM_ID, movie);
    await startRuntime();

    await check();

    expect(facts()[0]!.payload).toMatchObject({ kind: 'film', videoId: FILM_ID });
  });

  it('a `watch…` session without a title next to one with a title: the titled one', async () => {
    load(watchFixture, `/watch/${SERIES_ID}`);
    videoElement();
    setPlayer({
      entries: { [EPISODE_ID]: show },
      sessions: [
        { id: OTHER_WATCH_SESSION, movieId: undefined },
        { id: WATCH_SESSION, movieId: EPISODE_ID },
      ],
    });
    await startRuntime();

    await check();

    expect(facts()[0]!.payload).toStrictEqual(episodeFact);
  });

  it('a non-`watch` session (preview) next to the `watch…` one: the entry of the `watch…` session', async () => {
    load(watchFixture, `/watch/${SERIES_ID}`);
    videoElement();
    setPlayer({
      entries: { [FILM_ID]: movie, [EPISODE_ID]: show },
      sessions: [
        { id: PREVIEW_SESSION, movieId: Number(FILM_ID) },
        { id: WATCH_SESSION, movieId: Number(EPISODE_ID) },
      ],
    });
    await startRuntime();

    await check();

    expect(facts()[0]!.payload).toStrictEqual(episodeFact);
  });

  it('two `watch…` sessions with the same title: that title', async () => {
    load(watchFixture, `/watch/${SERIES_ID}`);
    videoElement();
    setPlayer({
      entries: { [EPISODE_ID]: show },
      sessions: [
        { id: WATCH_SESSION, movieId: EPISODE_ID },
        { id: OTHER_WATCH_SESSION, movieId: Number(EPISODE_ID) },
      ],
    });
    await startRuntime();

    await check();

    expect(facts()[0]!.payload).toStrictEqual(episodeFact);
  });

  it('the session learns its title after the start, as before the `<video>` in the measurement: the fact comes then', async () => {
    load(watchFixture, `/watch/${SERIES_ID}`);
    videoElement();
    setPlayer({ entries: {}, sessions: [{ id: WATCH_SESSION, movieId: undefined }] });
    await startRuntime();
    await vi.advanceTimersByTimeAsync(5 * PLAYBACK_CHECK_MS);
    expect(facts()).toEqual([]);

    setModel(EPISODE_ID, show);
    await check();

    expect(facts().map((message) => message.payload)).toStrictEqual([episodeFact]);
  });

  it('the session moves on to the next episode in the same document: a final `paused` of the first one, then a fact of the next one', async () => {
    const nextEpisode = '82000103';
    load(watchFixture, `/watch/${SERIES_ID}`);
    videoElement();
    setModel(EPISODE_ID, show);
    await startRuntime();
    await check();

    setModel(nextEpisode, { ...show, currentEpisode: Number(nextEpisode) });
    await check();

    expect(facts().map((message) => message.payload)).toStrictEqual([
      episodeFact,
      { ...episodeFact, state: 'paused' },
      { ...episodeFact, videoId: nextEpisode, episode: 3, lastInSeason: true },
    ]);
  });

  it('route from an address: `media` with the `height` and `keySystem` pair', async () => {
    const mediaKeys = {};
    class FakeAccess {
      get keySystem() {
        return 'com.microsoft.playready.recommendation';
      }

      createMediaKeys() {
        return Promise.resolve(mediaKeys);
      }
    }
    (window as unknown as Globals).MediaKeySystemAccess = FakeAccess;
    try {
      load(watchFixture, `/watch/${SERIES_ID}`);
      const video = videoElement();
      Object.defineProperty(video, 'videoHeight', { configurable: true, value: 1080 });
      Object.defineProperty(video, 'videoWidth', { configurable: true, value: 1920 });
      setModel(EPISODE_ID, show);
      await startRuntime();
      Object.defineProperty(video, 'mediaKeys', { configurable: true, value: await new FakeAccess().createMediaKeys() });

      await check();

      expect(sent.filter((message) => message.type === 'media').map((message) => message.payload)).toStrictEqual([{ height: 1080, width: 1920, keySystem: 'com.microsoft.playready.recommendation' }]);
      expect(facts()[0]!.payload).toStrictEqual(episodeFact);
    } finally {
      delete (window as unknown as Globals).MediaKeySystemAccess;
    }
  });
});

describe('tytuł', () => {
  it.each([
    ['pusty', ''],
    ['biały', '   '],
    ['liczba', 5],
    ['brak', undefined],
  ])('%s: `title: null`, fakt idzie', async (_name, title) => {
    load(watchFixture, `/watch/${FILM_ID}`);
    videoElement();
    setModel(FILM_ID, { ...movie, title });
    await startRuntime();

    await check();

    expect(facts()[0]!.payload).toMatchObject({ title: null, kind: 'film' });
  });
});

describe('brak faktu', () => {
  it.each([
    ['inny `type`, np. zwiastun', () => setModel(FILM_ID, { ...movie, type: 'supplemental' })],
    ['brak `type`', () => setModel(FILM_ID, { title: 'x' })],
    ['brak `window.netflix`', () => {}],
    ['no entry for the session title: the entry is under another id', () => setModel(FILM_ID, movie, '81000009')],
    ['no `watch…` session', () => setPlayer({ entries: { [FILM_ID]: movie }, sessions: [] })],
    ['no `getAPI`', () => setPlayer({ entries: { [FILM_ID]: movie } })],
    ['only a non-`watch` session plays the entry', () => setPlayer({ entries: { [FILM_ID]: movie }, sessions: [{ id: PREVIEW_SESSION, movieId: FILM_ID }] })],
    ['the `watch…` session does not know its title yet', () => setPlayer({ entries: { [FILM_ID]: movie }, sessions: [{ id: WATCH_SESSION, movieId: undefined }] })],
    [
      'two `watch…` sessions with different titles, both with entries',
      () =>
        setPlayer({
          entries: { [FILM_ID]: movie, [EPISODE_ID]: show },
          sessions: [
            { id: WATCH_SESSION, movieId: FILM_ID },
            { id: OTHER_WATCH_SESSION, movieId: Number(EPISODE_ID) },
          ],
        }),
    ],
    ['`getState` throws', () => patchPlayerApp(playingModel(FILM_ID, movie), { getState: fail })],
    ['`getAPI` throws', () => patchPlayerApp(playingModel(FILM_ID, movie), { getAPI: fail })],
    ['`getAllPlayerSessionIds` throws', () => patchPlayerApp(playingModel(FILM_ID, movie), { getAPI: () => ({ videoPlayer: { getAllPlayerSessionIds: fail } }) })],
    ['`getAllPlayerSessionIds` is not a list', () => patchPlayerApp(playingModel(FILM_ID, movie), { getAPI: () => ({ videoPlayer: { getAllPlayerSessionIds: () => WATCH_SESSION } }) })],
    [
      '`getMovieId` throws',
      () =>
        patchPlayerApp(playingModel(FILM_ID, movie), {
          getAPI: () => ({ videoPlayer: { getAllPlayerSessionIds: () => [WATCH_SESSION], getVideoPlayerBySessionId: () => ({ getMovieId: fail }) } }),
        }),
    ],
  ])('%s', async (_name, arrange) => {
    load(watchFixture, `/watch/${FILM_ID}`);
    videoElement();
    arrange();
    await startRuntime();

    await vi.advanceTimersByTimeAsync(5 * PLAYBACK_CHECK_MS);

    expect(facts()).toEqual([]);
  });

  it('metadane pojawiają się później: fakt z bieżącym stanem', async () => {
    load(watchFixture, `/watch/${FILM_ID}`);
    videoElement({ paused: true, currentTime: 7 });
    await startRuntime();
    await vi.advanceTimersByTimeAsync(5 * PLAYBACK_CHECK_MS);
    expect(facts()).toEqual([]);

    setModel(FILM_ID, movie);
    await check();

    expect(facts()[0]!.payload).toMatchObject({ state: 'paused', position: 7, kind: 'film' });
  });

  it.each([
    ['`/browse` z `<video>` podglądu', browseFixture, '/browse'],
    ['modal z `<video>` podglądu', modalFixture, `/browse?jbv=${FILM_ID}`],
    ['`/watch` bez id', watchFixture, '/watch'],
    ['`/title` z id', modalFixture, `/title/${FILM_ID}`],
  ])('%s: no fact, even with a `watch…` session and its entry', async (_name, html, path) => {
    load(html, path);
    if (document.querySelector('video') === null) document.body.append(document.createElement('video'));
    videoElement();
    setModel(FILM_ID, movie);
    await startRuntime();

    await vi.advanceTimersByTimeAsync(5 * PLAYBACK_CHECK_MS);

    expect(facts()).toEqual([]);
  });
});

describe('stan przez prawdziwe `<video>` i driver', () => {
  it('ekran błędu Netflixa na `/watch`: `state: error`, bez `<video>` z ostatnią pozycją', async () => {
    load(watchFixture, `/watch/${FILM_ID}`);
    videoElement();
    setModel(FILM_ID, movie);
    await startRuntime();
    await check();

    load(errorFixture, `/watch/${FILM_ID}`);
    await vi.advanceTimersByTimeAsync(3 * PLAYBACK_CHECK_MS);

    expect(facts().map((message) => message.payload)).toMatchObject([
      { state: 'playing', position: 120.5 },
      { state: 'error', position: 120.5, duration: 1500, kind: 'film', videoId: FILM_ID },
    ]);
  });

  it('`limit` z tekstu `body` na `/watch` bez `<video>`: jeden fakt `error` z ostatnią pozycją', async () => {
    load(watchFixture, `/watch/${FILM_ID}`);
    videoElement();
    setModel(FILM_ID, movie);
    await startRuntime();
    await check();

    document.querySelector('video')!.remove();
    document.body.append('Too many people are using your account right now.');
    await vi.advanceTimersByTimeAsync(3 * PLAYBACK_CHECK_MS);

    expect(facts().map((message) => message.payload)).toMatchObject([
      { state: 'playing', position: 120.5 },
      { state: 'error', position: 120.5, duration: 1500, kind: 'film', videoId: FILM_ID },
    ]);
    expect(facts()).toHaveLength(2);
  });

  it('`/watch` zmienia się w `/browse` w tym samym dokumencie: jeden `paused` z ostatnią pozycją', async () => {
    load(watchFixture, `/watch/${FILM_ID}`);
    const video = videoElement();
    setModel(FILM_ID, movie);
    await startRuntime();
    await check();
    video.currentTime = 200;
    await check();

    window.history.replaceState(null, '', '/browse');
    await vi.advanceTimersByTimeAsync(3 * PLAYBACK_CHECK_MS);

    expect(facts().map((message) => message.payload)).toMatchObject([
      { state: 'playing', position: 120.5 },
      { state: 'paused', position: 200, videoId: FILM_ID },
    ]);
  });

  it('`pause` z `<video>` nie bąbelkuje, a fakt idzie od razu, bez czekania na timer', async () => {
    load(watchFixture, `/watch/${FILM_ID}`);
    const video = videoElement();
    setModel(FILM_ID, movie);
    await startRuntime();
    await check();

    Object.defineProperty(video, 'paused', { configurable: true, writable: true, value: true });
    video.dispatchEvent(new Event('pause'));

    expect(facts().map((message) => (message.payload as { state: string }).state)).toEqual(['playing', 'paused']);
  });

  it('`pagehide` w `playing`: końcowy `paused`, a `pageshow` z `persisted` i następne sprawdzenie dają nowy fakt', async () => {
    load(watchFixture, `/watch/${FILM_ID}`);
    videoElement();
    setModel(FILM_ID, movie);
    await startRuntime();
    await check();

    window.dispatchEvent(new Event('pagehide'));
    expect(facts().map((message) => (message.payload as { state: string }).state)).toEqual(['playing', 'paused']);

    window.dispatchEvent(Object.assign(new Event('pageshow'), { persisted: true }));
    await check();
    expect(facts().map((message) => (message.payload as { state: string }).state)).toEqual(['playing', 'paused', 'playing']);
  });

  it('obserwator `playback` nie steruje odtwarzaniem: bez `play`, `pause` i zapisu `currentTime`', async () => {
    load(watchFixture, `/watch/${FILM_ID}`);
    const video = videoElement();
    const play = vi.fn();
    const pause = vi.fn();
    let writes = 0;
    Object.defineProperty(video, 'play', { configurable: true, value: play });
    Object.defineProperty(video, 'pause', { configurable: true, value: pause });
    Object.defineProperty(video, 'currentTime', {
      configurable: true,
      get: () => 5,
      set: () => {
        writes += 1;
      },
    });
    setModel(FILM_ID, movie);
    await startRuntime();

    await vi.advanceTimersByTimeAsync(35 * PLAYBACK_CHECK_MS);

    expect(facts().length).toBeGreaterThan(1);
    expect(play).not.toHaveBeenCalled();
    expect(pause).not.toHaveBeenCalled();
    expect(writes).toBe(0);
  });
});
