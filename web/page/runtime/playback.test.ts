// Rytm i stany faktów `playback` na fałszywym oknie: test sam decyduje, co zwraca driver i w jakim stanie jest `<video>`.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { PagePlayback } from '../../contracts/generated/page-playback';
import type { PlaybackInfo, ServiceDriver } from './driver';
import { PLAYBACK_CHECK_MS, PLAYBACK_HEARTBEAT_MS, watchPlayback, type PlaybackWindow } from './playback';
import { start, type PageConfig, type PageWindow } from './runtime';

const FILM: PlaybackInfo = { title: 'Film', kind: 'film', videoId: '11', seriesId: null, season: null, episode: null, lastInSeason: null, failed: false };
const NEXT: PlaybackInfo = { title: 'Serial', kind: 'episode', videoId: '22', seriesId: '20', season: 1, episode: 2, lastInSeason: false, failed: false };

const META = { title: 'Film', kind: 'film', videoId: '11', seriesId: null, season: null, episode: null, lastInSeason: null };

interface FakeVideo {
  currentTime: number;
  duration: number;
  paused: boolean;
  ended: boolean;
  readyState: number;
  error: unknown;
}

function setUp(initial: PlaybackInfo | null = FILM, video: Partial<FakeVideo> | null = {}) {
  let info: PlaybackInfo | null | Error = initial;
  let element: FakeVideo | null = video === null ? null : { currentTime: 10, duration: 100, paused: false, ended: false, readyState: 4, error: null, ...video };
  const listeners = new Map<string, Array<() => void>>();
  const capture: boolean[] = [];
  const documentListeners = new Map<string, () => void>();
  const sent: PagePlayback[] = [];
  const document = {
    querySelector: (selector: string) => (selector === 'video' ? element : null),
    addEventListener(type: string, listener: () => void, options: boolean) {
      documentListeners.set(type, listener);
      capture.push(options);
    },
  } as unknown as Document;
  const win: PlaybackWindow = {
    document,
    location: { pathname: '/watch/11' },
    addEventListener(type, listener) {
      listeners.set(type, [...(listeners.get(type) ?? []), () => listener({})]);
    },
  };
  const playbackInfo = vi.fn<NonNullable<ServiceDriver['playbackInfo']>>(() => {
    if (info instanceof Error) throw info;
    return info;
  });
  const driver: ServiceDriver = { onAction: () => 'none', onBack: () => true, recognizeScreen: () => null, onScreen: () => {}, passesRawKeys: () => false, playbackInfo };
  let sendError: Error | null = null;
  watchPlayback(win, driver, (playback) => {
    if (sendError !== null) throw sendError;
    sent.push(playback);
  });
  return {
    sent,
    failSend(error: Error) {
      sendError = error;
    },
    capture,
    playbackInfo,
    video: () => element!,
    setVideo(next: Partial<FakeVideo> | null) {
      element = next === null ? null : { currentTime: 10, duration: 100, paused: false, ended: false, readyState: 4, error: null, ...next };
    },
    setInfo(next: PlaybackInfo | null | Error) {
      info = next;
    },
    fire: (type: string) => documentListeners.get(type)!(),
    documentListeners,
    pagehide: () => listeners.get('pagehide')!.forEach((listener) => listener()),
  };
}

const tick = (ms = PLAYBACK_CHECK_MS) => vi.advanceTimersByTime(ms);

beforeEach(() => {
  vi.useFakeTimers();
});
afterEach(() => {
  vi.useRealTimers();
});

describe('watchPlayback: pierwszy fakt', () => {
  it('idzie z timera i ma 10 pól, z `position` i `duration` z `<video>`', () => {
    const { sent } = setUp();
    expect(sent).toEqual([]);

    tick();

    expect(sent).toStrictEqual([{ state: 'playing', position: 10, duration: 100, ...META }]);
  });

  it.each([
    ['paused', { paused: true }],
    ['ended', { ended: true, paused: true }],
  ])('`%s` też', (state, video) => {
    const { sent } = setUp(FILM, video);

    tick();

    expect(sent.map((fact) => fact.state)).toEqual([state]);
  });

  it.each([
    ['NaN', Number.NaN],
    ['Infinity', Number.POSITIVE_INFINITY],
    ['0', 0],
    ['ujemne', -5],
  ])('`duration` %s wychodzi jako 0', (_name, duration) => {
    const { sent } = setUp(FILM, { duration });

    tick();

    expect(sent[0]!.duration).toBe(0);
    expect(JSON.parse(JSON.stringify(sent[0]))).toMatchObject({ duration: 0 });
  });

  it.each([Number.NaN, -1])('`position` %s wychodzi jako 0', (currentTime) => {
    const { sent } = setUp(FILM, { currentTime });

    tick();

    expect(sent[0]!.position).toBe(0);
  });

  it('bez `<video>`: bez faktu, a po pojawieniu się `<video>` fakt', () => {
    const { sent, setVideo } = setUp(FILM, null);

    tick(5 * PLAYBACK_CHECK_MS);
    expect(sent).toEqual([]);

    setVideo({});
    tick();
    expect(sent.map((fact) => fact.state)).toEqual(['playing']);
  });

  it('`paused` przy `readyState < 2` to ładowanie: bez faktu, a po starcie `playing`', () => {
    const { sent, setVideo } = setUp(FILM, { paused: true, readyState: 1 });

    tick(5 * PLAYBACK_CHECK_MS);
    expect(sent).toEqual([]);

    setVideo({ paused: false, readyState: 4 });
    tick();
    expect(sent.map((fact) => fact.state)).toEqual(['playing']);
  });

  it('`paused` przy `readyState >= 2` to pauza: fakt', () => {
    const { sent } = setUp(FILM, { paused: true, readyState: 2 });

    tick();

    expect(sent.map((fact) => fact.state)).toEqual(['paused']);
  });

  it('po pierwszym fakcie `paused` przy `readyState < 2` też jest pauzą', () => {
    const { sent, setVideo } = setUp();
    tick();

    setVideo({ paused: true, readyState: 1 });
    tick();

    expect(sent.map((fact) => fact.state)).toEqual(['playing', 'paused']);
  });
});

describe('watchPlayback: metadane', () => {
  it('bez metadanych: bez faktu, a po ich pojawieniu się fakt z bieżącym stanem', () => {
    const { sent, setInfo, setVideo } = setUp(null);

    tick(5 * PLAYBACK_CHECK_MS);
    expect(sent).toEqual([]);

    setVideo({ paused: true, currentTime: 33 });
    setInfo(FILM);
    tick();
    expect(sent).toStrictEqual([{ state: 'paused', position: 33, duration: 100, ...META }]);
  });

  it('wyjątek drivera liczy się jak brak metadanych i nie zatrzymuje timera', () => {
    const { sent, setInfo, playbackInfo } = setUp(new Error('getter') as never);

    expect(() => tick(3 * PLAYBACK_CHECK_MS)).not.toThrow();
    expect(sent).toEqual([]);
    expect(playbackInfo).toHaveBeenCalledTimes(3);

    setInfo(FILM);
    tick();
    expect(sent.map((fact) => fact.state)).toEqual(['playing']);
  });

  it('wyjątek drivera w `playing`: jeden końcowy `paused`, a potem nowy fakt', () => {
    const { sent, setInfo } = setUp();
    tick();

    setInfo(new Error('getter'));
    tick(3 * PLAYBACK_CHECK_MS);
    expect(sent.map((fact) => fact.state)).toEqual(['playing', 'paused']);

    setInfo(FILM);
    tick();
    expect(sent.map((fact) => fact.state)).toEqual(['playing', 'paused', 'playing']);
  });

  it('wyjątek przy sprawdzeniu ze zdarzenia nie wychodzi na stronę', () => {
    const { fire, video } = setUp();
    Object.defineProperty(video(), 'currentTime', {
      configurable: true,
      get() {
        throw new Error('video');
      },
    });

    expect(() => fire('pause')).not.toThrow();
  });

  // `finish` nie czyta `<video>`, więc do osłony dochodzi tylko wyjątek z wysyłki.
  it('wyjątek przy końcowym fakcie z `pagehide` nie wychodzi na stronę', () => {
    const { pagehide, failSend } = setUp();
    tick();
    failSend(new Error('binding'));

    expect(() => pagehide()).not.toThrow();
  });

  it('wyjątek przy czytaniu `<video>` nie zatrzymuje timera', () => {
    const { sent, video } = setUp();
    tick();
    Object.defineProperty(video(), 'currentTime', {
      configurable: true,
      get() {
        throw new Error('video');
      },
    });

    expect(() => tick(2 * PLAYBACK_CHECK_MS)).not.toThrow();
    Object.defineProperty(video(), 'currentTime', { configurable: true, value: 12 });
    video().paused = true;
    tick();

    expect(sent.map((fact) => fact.state)).toEqual(['playing', 'paused']);
  });
});

describe('watchPlayback: zmiany stanu i rytm', () => {
  it('`playing`, `paused`, `playing`, `ended`: po jednym fakcie na zmianę, bez duplikatów', () => {
    const { sent, video } = setUp();
    tick();
    tick(3 * PLAYBACK_CHECK_MS);

    video().paused = true;
    tick(3 * PLAYBACK_CHECK_MS);
    video().paused = false;
    tick(3 * PLAYBACK_CHECK_MS);
    video().ended = true;
    tick(3 * PLAYBACK_CHECK_MS);

    expect(sent.map((fact) => fact.state)).toEqual(['playing', 'paused', 'playing', 'ended']);
  });

  it.each(['play', 'playing', 'pause', 'ended', 'error'])('`%s` daje sprawdzenie od razu, w fazie capture na `document`', (type) => {
    const { documentListeners, capture, playbackInfo, fire } = setUp();

    expect([...documentListeners.keys()]).toEqual(['play', 'playing', 'pause', 'ended', 'error']);
    expect(capture).toEqual([true, true, true, true, true]);
    fire(type);
    expect(playbackInfo).toHaveBeenCalledTimes(1);
  });

  it('zdarzenie z tym samym stanem nie dokłada faktu, a timer po zdarzeniu też nie', () => {
    const { sent, video, fire } = setUp();
    tick();

    video().paused = true;
    fire('pause');
    expect(sent.map((fact) => fact.state)).toEqual(['playing', 'paused']);

    fire('pause');
    tick(3 * PLAYBACK_CHECK_MS);
    expect(sent.map((fact) => fact.state)).toEqual(['playing', 'paused']);
  });

  it('95 s w `playing`: pierwszy fakt i po jednym przy 30, 60, 90 s, z aktualną pozycją', () => {
    const { sent, video } = setUp();
    tick();

    for (let second = 1; second <= 95; second++) {
      video().currentTime = 10 + second;
      tick();
    }

    expect(sent.map((fact) => fact.position)).toEqual([10, 40, 70, 100]);
    expect(sent.every((fact) => fact.state === 'playing')).toBe(true);
    expect(PLAYBACK_HEARTBEAT_MS).toBe(30_000);
  });

  it('95 s w `paused`: tylko jeden fakt', () => {
    const { sent } = setUp(FILM, { paused: true });

    tick(95 * PLAYBACK_CHECK_MS);

    expect(sent).toHaveLength(1);
  });

  it('95 s w `ended`: tylko jeden fakt', () => {
    const { sent } = setUp(FILM, { ended: true });

    tick(95 * PLAYBACK_CHECK_MS);

    expect(sent).toHaveLength(1);
  });

  it('zmiana stanu zeruje rytm: następny `playing` dopiero 30 s po wznowieniu', () => {
    const { sent, video } = setUp();
    tick();
    tick(20 * PLAYBACK_CHECK_MS);
    video().paused = true;
    tick();
    video().paused = false;
    tick();
    const afterResume = sent.length;

    tick(29 * PLAYBACK_CHECK_MS);
    expect(sent).toHaveLength(afterResume);

    tick();
    expect(sent).toHaveLength(afterResume + 1);
  });

  it('timer przydławiony w ukrytym oknie: rytm liczy zegar, więc fakt idzie przy pierwszym sprawdzeniu po terminie', () => {
    const { sent, fire } = setUp();
    tick();

    vi.setSystemTime(Date.now() + PLAYBACK_HEARTBEAT_MS);
    fire('playing');

    expect(sent).toHaveLength(2);
  });
});

describe('watchPlayback: błąd', () => {
  it('`video.error`: jeden fakt `error`', () => {
    const { sent, video } = setUp();
    tick();

    video().error = { code: 3 };
    tick(5 * PLAYBACK_CHECK_MS);

    expect(sent.map((fact) => fact.state)).toEqual(['playing', 'error']);
  });

  it('ekran błędu usługi: jeden fakt `error`, a bez `<video>` z ostatnią pozycją', () => {
    const { sent, video, setVideo, setInfo } = setUp();
    video().currentTime = 44;
    tick();

    setVideo(null);
    setInfo({ ...FILM, failed: true });
    tick(5 * PLAYBACK_CHECK_MS);

    expect(sent).toStrictEqual([
      { state: 'playing', position: 44, duration: 100, ...META },
      { state: 'error', position: 44, duration: 100, ...META },
    ]);
  });

  it('błąd bez `<video>` od początku: `position` i `duration` 0', () => {
    const { sent } = setUp({ ...FILM, failed: true }, null);

    tick();

    expect(sent).toStrictEqual([{ state: 'error', position: 0, duration: 0, ...META }]);
  });

  it('`error` nie daje końcowego `paused`', () => {
    const { sent, video, pagehide } = setUp();
    tick();
    video().error = { code: 3 };
    tick();

    pagehide();

    expect(sent.map((fact) => fact.state)).toEqual(['playing', 'error']);
  });
});

describe('watchPlayback: wyjście i następny odcinek', () => {
  it('następny odcinek w tym samym dokumencie: `paused` poprzedniego z jego pozycją, potem `playing` nowego', () => {
    const { sent, video, setInfo, setVideo } = setUp();
    tick();
    video().currentTime = 90;
    tick();

    setVideo({ currentTime: 0.5, duration: 200 });
    setInfo(NEXT);
    tick();

    const { failed: _failed, ...next } = NEXT;
    expect(sent).toStrictEqual([
      { state: 'playing', position: 10, duration: 100, ...META },
      { state: 'paused', position: 90, duration: 100, ...META },
      { state: 'playing', position: 0.5, duration: 200, ...next },
    ]);
  });

  it('inny `videoId` po pauzie: bez drugiego `paused`', () => {
    const { sent, video, setInfo } = setUp();
    video().paused = true;
    tick();

    setInfo({ ...NEXT });
    tick();

    expect(sent.map((fact) => [fact.state, fact.videoId])).toEqual([
      ['paused', '11'],
      ['paused', '22'],
    ]);
  });

  it('nowy tytuł bez `<video>` nie dziedziczy pozycji poprzedniego', () => {
    const { sent, setInfo, setVideo } = setUp();
    tick();

    setVideo(null);
    setInfo({ ...NEXT, failed: true });
    tick();

    expect(sent.at(-1)).toMatchObject({ state: 'error', videoId: '22', position: 0, duration: 0 });
  });

  it('`pagehide` w `playing`: jeden `paused` z ostatnią pozycją', () => {
    const { sent, video, pagehide } = setUp();
    tick();
    video().currentTime = 21;
    tick();

    pagehide();
    pagehide();

    expect(sent).toStrictEqual([
      { state: 'playing', position: 10, duration: 100, ...META },
      { state: 'paused', position: 21, duration: 100, ...META },
    ]);
  });

  it.each([
    ['paused', { paused: true }],
    ['ended', { ended: true }],
  ])('`pagehide` po `%s`: bez drugiego faktu', (_state, video) => {
    const { sent, pagehide } = setUp(FILM, video);
    tick();

    pagehide();

    expect(sent).toHaveLength(1);
  });

  it('adres inny niż `/watch` (driver bez metadanych) w `playing`: jeden `paused` z ostatnią pozycją', () => {
    const { sent, video, setInfo } = setUp();
    tick();
    video().currentTime = 21;
    tick();

    setInfo(null);
    tick(5 * PLAYBACK_CHECK_MS);

    expect(sent).toStrictEqual([
      { state: 'playing', position: 10, duration: 100, ...META },
      { state: 'paused', position: 21, duration: 100, ...META },
    ]);
  });

  it('`<video>` znika w `playing`, a metadane zostają: bez faktu, pozycja zostaje na wyjście', () => {
    const { sent, video, setVideo, setInfo } = setUp();
    tick();
    video().currentTime = 21;
    tick();

    setVideo(null);
    tick(5 * PLAYBACK_CHECK_MS);
    expect(sent).toHaveLength(1);

    setInfo(null);
    tick();
    expect(sent.at(-1)).toMatchObject({ state: 'paused', position: 21 });
  });

  it('bfcache: po `pagehide` następne sprawdzenie daje nowy fakt przy bieżącym stanie', () => {
    const { sent, pagehide } = setUp();
    tick();
    pagehide();

    tick();

    expect(sent.map((fact) => fact.state)).toEqual(['playing', 'paused', 'playing']);
  });
});

describe('runtime: start obserwatora', () => {
  const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'svc', driverVersion: '1' };

  function page(): { win: PageWindow; document: { addEventListener: ReturnType<typeof vi.fn> }; sent: string[] } {
    const sent: string[] = [];
    const document = { addEventListener: vi.fn(), querySelector: () => null };
    const win = {
      top: null as unknown,
      document,
      history: { length: 1, back: () => {} },
      location: { pathname: '/watch/1', assign: () => {} },
      navigator: {},
      console: { info: () => {} },
      addEventListener: () => {},
      MutationObserver: class {
        observe(): void {}
      },
      __msBridge: (json: string) => sent.push(json),
    };
    win.top = win;
    return { win: win as unknown as PageWindow, document, sent };
  }

  // Rozpoznany ekran: termin nierozpoznanego ekranu nie zostaje jako timer.
  const baseDriver: ServiceDriver = { onAction: () => 'none', onBack: () => true, recognizeScreen: () => ({ name: 'watch', root: false }), onScreen: () => {}, passesRawKeys: () => false };
  const playbackEvents = (document: { addEventListener: ReturnType<typeof vi.fn> }) => document.addEventListener.mock.calls.filter(([type]) => type === 'playing');

  it('driver bez `playbackInfo`: bez własnego timera i nasłuchu', () => {
    const { win, document } = page();

    start(config, win, { svc: baseDriver });
    tick(5 * PLAYBACK_CHECK_MS);

    expect(playbackEvents(document)).toEqual([]);
    // Only the screen tick of the runtime (R13); the playback observer has no timer of its own.
    expect(vi.getTimerCount()).toBe(1);
  });

  it('usługa bez drivera: bez timera i faktu', () => {
    const { win, document, sent } = page();

    start(config, win, {});
    tick(5 * PLAYBACK_CHECK_MS);

    expect(playbackEvents(document)).toEqual([]);
    expect(vi.getTimerCount()).toBe(0);
    expect(sent.filter((json) => json.includes('"playback"'))).toEqual([]);
  });

  it('driver z `playbackInfo`: fakt przez binding z kopertą v1 i `id: null`, po `hello`', () => {
    const { win, sent } = page();
    (win.document as unknown as { querySelector: () => unknown }).querySelector = () => ({ currentTime: 1, duration: 2, paused: false, ended: false, readyState: 4, error: null });

    start(config, win, { svc: { ...baseDriver, playbackInfo: () => FILM } });
    tick();

    const messages = sent.map((json) => JSON.parse(json) as { type: string });
    expect(messages[0]!.type).toBe('hello');
    expect(messages.at(-1)).toStrictEqual({ v: 1, type: 'playback', id: null, payload: { state: 'playing', position: 1, duration: 2, ...META } });
  });
});
