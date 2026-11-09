// Netflix player model for tests, in the shape measured on 2026-11-09 (ticket 12.4, DW-135): `videoMetadata[key]` holds
// `{ _metadataObject: { version, trackIds, video }, _video, _seasons }`, and `playerApp.getAPI().videoPlayer` lists the player sessions,
// each one with `getMovieId()`. The measurement recorded field names and booleans only, so the values of `version`, `trackIds`, `_video`,
// `_seasons` and `playbackStateBySessionId` are placeholders, and the `preview-` prefix of a non-`watch` session was not observed: it stands
// for any session whose id does not start with `watch`. Sanitized: every id, title and session id is made up. Test-only, outside
// `fixtures/` (that folder is HTML snapshots under fixture-guard), and not imported by `main.ts`, so it never reaches the bundle.

export const FILM_ID = '81000001';
export const SERIES_ID = '82000000';
export const EPISODE_ID = '82000102';

/** A `watch-<uuid>` session, as the playing title has on both routes, and a session of another kind (e.g. a preview). */
export const WATCH_SESSION = 'watch-00000000-0000-4000-8000-000000000001';
export const OTHER_WATCH_SESSION = 'watch-00000000-0000-4000-8000-000000000002';
export const PREVIEW_SESSION = 'preview-00000000-0000-4000-8000-000000000003';

export const movie = { type: 'movie', title: 'Film z modelu', id: Number(FILM_ID) };

export const show = {
  type: 'show',
  title: 'Serial z modelu',
  id: Number(SERIES_ID),
  currentEpisode: Number(EPISODE_ID),
  seasons: [
    { seq: 1, episodes: [{ id: 82000101, seq: 1, title: 'Odcinek jeden' }, { id: 82000102, seq: 2, title: 'Odcinek dwa' }, { id: 82000103, seq: 3, title: 'Odcinek trzy' }] },
    { seq: 2, episodes: [{ id: 82000201, seq: 1, title: 'Odcinek cztery' }] },
  ],
};

/** A player session: its id and what its `getMovieId()` returns (a number or text in the model). */
export interface PlayerSession {
  readonly id: string;
  readonly movieId: unknown;
}

export interface PlayerModel {
  /** Entries of `videoMetadata`, keyed like the model: by the id of the title that plays. */
  readonly entries: Readonly<Record<string, unknown>>;
  /** `undefined`: `playerApp` has no `getAPI`. */
  readonly sessions?: readonly PlayerSession[];
}

/** `window.netflix` with the given entries and sessions. */
export function netflixModel({ entries, sessions }: PlayerModel): unknown {
  const videoMetadata = Object.fromEntries(
    Object.entries(entries).map(([key, video]) => [key, { _metadataObject: { version: 1, trackIds: {}, video }, _video: {}, _seasons: [] }]),
  );
  const playerApp: Record<string, unknown> = { getState: () => ({ videoPlayer: { videoMetadata, playbackStateBySessionId: {} } }) };
  if (sessions !== undefined) {
    const players = new Map(sessions.map((session) => [session.id, { getMovieId: () => session.movieId }]));
    playerApp.getAPI = () => ({ videoPlayer: { getAllPlayerSessionIds: () => sessions.map((session) => session.id), getVideoPlayerBySessionId: (id: string) => players.get(id) } });
  }
  return { appContext: { state: { playerApp } } };
}

/** The common case on both routes: one entry and one `watch…` session playing the title under that key. */
export function playingModel(key: string, video: unknown, movieId: unknown = key): unknown {
  return netflixModel({ entries: { [key]: video }, sessions: [{ id: WATCH_SESSION, movieId }] });
}
