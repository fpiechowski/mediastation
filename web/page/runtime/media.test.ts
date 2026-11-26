// Łatka `createMediaKeys` i fakty `media` na fałszywym oknie: test sam decyduje, co zwraca driver, jaki obraz ma `<video>` i jak kończy się EME.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { PageMedia } from '../../contracts/generated/page-media';
import type { PlaybackInfo, ServiceDriver } from './driver';
import { trackKeySystems, watchMedia, type KeySystemOf, type MediaKeysWindow, type MediaWindow } from './media';
import { PLAYBACK_CHECK_MS } from './playback';
import { start, type PageConfig, type PageWindow } from './runtime';

const PLAYREADY = 'com.microsoft.playready.recommendation';
const WIDEVINE = 'com.widevine.alpha';
const FILM: PlaybackInfo = { title: 'Film', kind: 'film', videoId: '11', seriesId: null, season: null, episode: null, lastInSeason: null, failed: false };

/** `MediaKeySystemAccess` z prototypem jak w przeglądarce: `createMediaKeys` zwraca obietnicę, którą test rozstrzyga. */
function fakeEme(keySystem: string | (() => string) = PLAYREADY) {
  const pending: Array<{ resolve(keys: MediaKeys): void; reject(error: unknown): void; promise: Promise<MediaKeys> }> = [];
  class FakeAccess {
    get keySystem(): string {
      return typeof keySystem === 'function' ? keySystem() : keySystem;
    }

    createMediaKeys(): Promise<MediaKeys> {
      let resolve!: (keys: MediaKeys) => void;
      let reject!: (error: unknown) => void;
      const promise = new Promise<MediaKeys>((ok, fail) => {
        resolve = ok;
        reject = fail;
      });
      pending.push({ resolve, reject, promise });
      return promise;
    }
  }
  const original = FakeAccess.prototype.createMediaKeys;
  const win = { MediaKeySystemAccess: FakeAccess as unknown as { prototype: MediaKeySystemAccess } } satisfies MediaKeysWindow;
  const access = () => new FakeAccess() as unknown as MediaKeySystemAccess;
  return { win, pending, original, access, prototype: FakeAccess.prototype };
}

const flush = () => new Promise<void>((resolve) => setTimeout(resolve, 0));

describe('trackKeySystems: łatka `createMediaKeys`', () => {
  it('zwraca ten sam `Promise` i te same `MediaKeys`, a system kluczy zna po rozstrzygnięciu', async () => {
    const eme = fakeEme();
    const keySystemOf = trackKeySystems(eme.win);
    const keys = {} as MediaKeys;

    expect(eme.prototype.createMediaKeys).not.toBe(eme.original);
    const created = eme.access().createMediaKeys();
    expect(created).toBe(eme.pending[0]!.promise);
    expect(keySystemOf(keys)).toBeNull();

    eme.pending[0]!.resolve(keys);
    await expect(created).resolves.toBe(keys);
    await flush();

    expect(keySystemOf(keys)).toBe(PLAYREADY);
    expect(keySystemOf({} as MediaKeys)).toBeNull();
    expect(keySystemOf(null)).toBeNull();
    expect(keySystemOf(undefined)).toBeNull();
  });

  it('każde `MediaKeys` pamięta swój system kluczy', async () => {
    let current = PLAYREADY;
    const eme = fakeEme(() => current);
    const keySystemOf = trackKeySystems(eme.win);
    const first = {} as MediaKeys;
    const second = {} as MediaKeys;

    eme.access().createMediaKeys();
    current = WIDEVINE;
    eme.access().createMediaKeys();
    eme.pending[0]!.resolve(first);
    eme.pending[1]!.resolve(second);
    await flush();

    expect(keySystemOf(first)).toBe(PLAYREADY);
    expect(keySystemOf(second)).toBe(WIDEVINE);
  });

  // Vitest kończy przebieg błędem przy każdym nieobsłużonym odrzuceniu, więc gałąź łatki musi je połykać.
  it('odrzucenie przechodzi do strony bez zmian i bez nieobsłużonego odrzucenia z łatki', async () => {
    const eme = fakeEme();
    const keySystemOf = trackKeySystems(eme.win);

    const created = eme.access().createMediaKeys();
    const error = new DOMException('nope', 'NotSupportedError');
    eme.pending[0]!.reject(error);

    await expect(created).rejects.toBe(error);
    await flush();
    expect(keySystemOf({} as MediaKeys)).toBeNull();
  });

  it('wyjątek synchroniczny oryginału wychodzi do strony bez zmian', () => {
    const eme = fakeEme();
    const error = new TypeError('Illegal invocation');
    eme.prototype.createMediaKeys = () => {
      throw error;
    };
    trackKeySystems(eme.win);

    expect(() => eme.access().createMediaKeys()).toThrow(error);
  });

  it('nieczytelny `keySystem` nie psuje tworzenia kluczy, a system zostaje nieznany', async () => {
    const eme = fakeEme(() => {
      throw new Error('getter');
    });
    const keySystemOf = trackKeySystems(eme.win);
    const keys = {} as MediaKeys;

    const created = eme.access().createMediaKeys();
    eme.pending[0]!.resolve(keys);

    await expect(created).resolves.toBe(keys);
    expect(keySystemOf(keys)).toBeNull();
  });

  it('bez `MediaKeySystemAccess` nie rzuca i nic nie zna', () => {
    const keySystemOf = trackKeySystems({});

    expect(keySystemOf({} as MediaKeys)).toBeNull();
  });

  it('prototyp tylko do odczytu nie rzuca', () => {
    const eme = fakeEme();
    Object.defineProperty(eme.prototype, 'createMediaKeys', { value: eme.original, writable: false });

    expect(() => trackKeySystems(eme.win)).not.toThrow();
    expect(eme.prototype.createMediaKeys).toBe(eme.original);
  });

  it('łatka ma nazwę i długość metody, bez podrabiania `toString`', () => {
    const eme = fakeEme();
    trackKeySystems(eme.win);

    expect(eme.prototype.createMediaKeys.name).toBe('createMediaKeys');
    expect(eme.prototype.createMediaKeys.length).toBe(0);
    expect(Object.hasOwn(eme.prototype.createMediaKeys, 'toString')).toBe(false);
  });
});

interface FakeVideo {
  videoHeight: number;
  videoWidth: number;
  mediaKeys: MediaKeys | null;
}

function setUp(options: { info?: PlaybackInfo | null | Error; video?: Partial<FakeVideo> | null; keySystemOf?: KeySystemOf } = {}) {
  let info: PlaybackInfo | null | Error = options.info === undefined ? FILM : options.info;
  let element: FakeVideo | null = options.video === null ? null : { videoHeight: 1080, videoWidth: 1920, mediaKeys: null, ...options.video };
  const listeners = new Map<string, Array<() => void>>();
  const videoListeners = new Map<string, Array<() => void>>();
  const sent: PageMedia[] = [];
  const keys = new Map<MediaKeys, string>();
  const win: MediaWindow = {
    document: {
      querySelector: (selector: string) => (selector === 'video' ? element : null),
      addEventListener(type: string, listener: () => void, capture?: boolean) {
        if (capture !== true) throw new Error('zdarzenia mediów nie bąbelkują: nasłuch tylko w capture');
        videoListeners.set(type, [...(videoListeners.get(type) ?? []), listener]);
      },
    } as unknown as Document,
    location: { pathname: '/watch/11' },
    addEventListener(type, listener) {
      listeners.set(type, [...(listeners.get(type) ?? []), () => listener({})]);
    },
  };
  const driver: ServiceDriver = {
    onAction: () => 'none',
    onBack: () => true,
    recognizeScreen: () => null,
    onScreen: () => {},
    passesRawKeys: () => false,
    playbackInfo: () => {
      if (info instanceof Error) throw info;
      return info;
    },
  };
  let sendError: Error | null = null;
  watchMedia(win, driver, options.keySystemOf ?? ((mediaKeys) => (mediaKeys ? (keys.get(mediaKeys) ?? null) : null)), (media) => {
    if (sendError !== null) throw sendError;
    sent.push(media);
  });
  return {
    sent,
    keys,
    video: () => element!,
    setVideo(next: Partial<FakeVideo> | null) {
      element = next === null ? null : { videoHeight: 1080, videoWidth: 1920, mediaKeys: null, ...next };
    },
    setInfo(next: PlaybackInfo | null | Error) {
      info = next;
    },
    failSend(error: Error | null) {
      sendError = error;
    },
    pagehide: () => listeners.get('pagehide')!.forEach((listener) => listener()),
    videoEvent: (type: string) => (videoListeners.get(type) ?? []).forEach((listener) => listener()),
  };
}

const tick = (ms = PLAYBACK_CHECK_MS) => vi.advanceTimersByTime(ms);

describe('watchMedia: fakty `media`', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('idzie z timera z wysokością i systemem kluczy z `video.mediaKeys`', () => {
    const page = setUp();
    const mediaKeys = {} as MediaKeys;
    page.keys.set(mediaKeys, PLAYREADY);
    page.video().mediaKeys = mediaKeys;
    expect(page.sent).toEqual([]);

    tick();

    expect(page.sent).toStrictEqual([{ height: 1080, width: 1920, keySystem: PLAYREADY }]);
  });

  it('bez `MediaKeys` albo z nieznanymi idzie `keySystem: null`', () => {
    const page = setUp();

    tick();
    page.video().mediaKeys = {} as MediaKeys;
    tick();

    expect(page.sent).toStrictEqual([{ height: 1080, width: 1920, keySystem: null }]);
  });

  it('nowy fakt tylko przy zmianie pary', () => {
    const page = setUp({ video: { videoHeight: 720 } });
    const mediaKeys = {} as MediaKeys;
    page.keys.set(mediaKeys, WIDEVINE);

    tick(3 * PLAYBACK_CHECK_MS);
    page.video().videoHeight = 1080;
    tick(3 * PLAYBACK_CHECK_MS);
    page.video().mediaKeys = mediaKeys;
    tick(3 * PLAYBACK_CHECK_MS);
    page.video().videoHeight = 720;
    tick();

    expect(page.sent).toStrictEqual([
      { height: 720, width: 1920, keySystem: null },
      { height: 1080, width: 1920, keySystem: null },
      { height: 1080, width: 1920, keySystem: WIDEVINE },
      { height: 720, width: 1920, keySystem: WIDEVINE },
    ]);
  });

  it.each([
    ['`playbackInfo` daje `null`', { info: null }],
    ['`videoHeight` 0', { video: { videoHeight: 0 } }],
    ['bez `<video>`', { video: null }],
  ])('bez faktu: %s', (_name, options) => {
    const page = setUp(options as Parameters<typeof setUp>[0]);

    tick(5 * PLAYBACK_CHECK_MS);

    expect(page.sent).toEqual([]);
  });

  it('`videoHeight` 0 ze znanym systemem kluczy daje fakt `height: 0`, a potem obraz daje nowy', () => {
    const page = setUp({ video: { videoHeight: 0 } });
    const mediaKeys = {} as MediaKeys;
    page.keys.set(mediaKeys, PLAYREADY);

    tick(2 * PLAYBACK_CHECK_MS);
    expect(page.sent).toEqual([]);

    page.video().mediaKeys = mediaKeys;
    tick(2 * PLAYBACK_CHECK_MS);
    page.video().videoHeight = 1080;
    tick();

    expect(page.sent).toStrictEqual([
      { height: 0, width: 1920, keySystem: PLAYREADY },
      { height: 1080, width: 1920, keySystem: PLAYREADY },
    ]);
  });

  it('`videoHeight` 0 z nieznanymi `MediaKeys` nie daje faktu', () => {
    const page = setUp({ video: { videoHeight: 0, mediaKeys: {} as MediaKeys } });

    tick(3 * PLAYBACK_CHECK_MS);

    expect(page.sent).toEqual([]);
  });

  it.each([
    ['ujemne', -1],
    ['niecałkowite', 1080.5],
    ['nie liczba', Number.NaN],
  ])('`videoHeight` %s nie daje faktu nawet ze znanym systemem kluczy', (_name, videoHeight) => {
    const mediaKeys = {} as MediaKeys;
    const page = setUp({ video: { videoHeight, mediaKeys } });
    page.keys.set(mediaKeys, PLAYREADY);

    tick(3 * PLAYBACK_CHECK_MS);

    expect(page.sent).toEqual([]);
  });

  it.each(['error', 'playing', 'pause'])('zdarzenie `%s` w capture daje fakt przed timerem', (type) => {
    const mediaKeys = {} as MediaKeys;
    const page = setUp({ video: { videoHeight: 0, mediaKeys } });
    page.keys.set(mediaKeys, PLAYREADY);

    page.videoEvent(type);

    expect(page.sent).toStrictEqual([{ height: 0, width: 1920, keySystem: PLAYREADY }]);
    tick();
    expect(page.sent).toHaveLength(1);
  });

  it('wyjątek w sprawdzeniu ze zdarzenia nie wychodzi do strony', () => {
    const page = setUp({ info: new Error('driver') });

    expect(() => page.videoEvent('error')).not.toThrow();
    expect(page.sent).toEqual([]);
  });

  it('`playbackInfo` `null` zapomina ostatnią parę, więc następny tytuł w tym samym dokumencie daje fakt', () => {
    const page = setUp();
    tick();

    page.setInfo(null);
    tick();
    page.setInfo({ ...FILM, videoId: '12' });
    tick();

    expect(page.sent).toStrictEqual([
      { height: 1080, width: 1920, keySystem: null },
      { height: 1080, width: 1920, keySystem: null },
    ]);
  });

  it('wyjątek drivera to brak faktu, a timer działa dalej', () => {
    const page = setUp({ info: new Error('driver') });

    tick(2 * PLAYBACK_CHECK_MS);
    expect(page.sent).toEqual([]);

    page.setInfo(FILM);
    tick();
    expect(page.sent).toStrictEqual([{ height: 1080, width: 1920, keySystem: null }]);
  });

  it('nieudana wysyłka idzie jeszcze raz przy następnym sprawdzeniu', () => {
    const page = setUp();
    page.failSend(new Error('binding'));

    tick();
    page.failSend(null);
    tick();

    expect(page.sent).toStrictEqual([{ height: 1080, width: 1920, keySystem: null }]);
  });

  it('`pagehide` zapomina ostatnią parę, więc ta sama para idzie jeszcze raz', () => {
    const page = setUp();
    tick();

    page.pagehide();
    tick();

    expect(page.sent).toStrictEqual([
      { height: 1080, width: 1920, keySystem: null },
      { height: 1080, width: 1920, keySystem: null },
    ]);
  });

  it('obraz znika i wraca: bez faktu w przerwie, a powrót tej samej pary nic nie daje', () => {
    const page = setUp();
    tick();

    page.setVideo(null);
    tick(2 * PLAYBACK_CHECK_MS);
    page.setVideo({});
    tick();

    expect(page.sent).toHaveLength(1);
  });

  it('panorama: fakt niesie szerokość obok wysokości (1920x800)', () => {
    const page = setUp({ video: { videoHeight: 800, videoWidth: 1920 } });

    tick();

    expect(page.sent).toStrictEqual([{ height: 800, width: 1920, keySystem: null }]);
  });

  it('zmiana samej szerokości daje nowy fakt', () => {
    const page = setUp({ video: { videoHeight: 800, videoWidth: 1280 } });

    tick(2 * PLAYBACK_CHECK_MS);
    page.video().videoWidth = 1920;
    tick();

    expect(page.sent).toStrictEqual([
      { height: 800, width: 1280, keySystem: null },
      { height: 800, width: 1920, keySystem: null },
    ]);
  });

  it.each([
    ['ujemna', -1],
    ['niecałkowita', 1920.5],
    ['nie liczba', Number.NaN],
  ])('`videoWidth` %s nie daje faktu, tak samo jak zła wysokość', (_name, videoWidth) => {
    const mediaKeys = {} as MediaKeys;
    const page = setUp({ video: { videoWidth, mediaKeys } });
    page.keys.set(mediaKeys, PLAYREADY);

    tick(3 * PLAYBACK_CHECK_MS);

    expect(page.sent).toEqual([]);
  });
});

describe('start: łatka i obserwator `media`', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };

  function pageWindow(eme: MediaKeysWindow, video: FakeVideo | null) {
    const sent: Array<{ type: string; payload: unknown }> = [];
    const win = {
      ...eme,
      top: null as unknown,
      navigator: { webdriver: false },
      console: { info: () => {} },
      document: { querySelector: (selector: string) => (selector === 'video' ? video : null), addEventListener: () => {} } as unknown as Document,
      location: { pathname: '/watch/11', assign: () => {}, replace: () => {} },
      history: { length: 1, back: () => {} },
      MutationObserver: class {
        observe() {}
      } as unknown as typeof MutationObserver,
      innerWidth: 1920,
      performance: { now: () => 0 },
      getComputedStyle: () => ({}) as CSSStyleDeclaration,
      addEventListener: () => {},
      __msBridge: (json: string) => sent.push(JSON.parse(json) as { type: string; payload: unknown }),
    };
    win.top = win;
    return { win: win as unknown as PageWindow, sent };
  }

  const driver = (playbackInfo?: ServiceDriver['playbackInfo']): ServiceDriver => ({
    onAction: () => 'none',
    onBack: () => true,
    recognizeScreen: () => null,
    onScreen: () => {},
    passesRawKeys: () => false,
    ...(playbackInfo ? { playbackInfo } : {}),
  });

  it('driver z `playbackInfo`: `media` z systemem kluczy z łatki zainstalowanej przed stroną', async () => {
    const eme = fakeEme();
    const video: FakeVideo = { videoHeight: 2160, videoWidth: 3840, mediaKeys: null };
    const { win, sent } = pageWindow(eme.win, video);

    start(config, win, { netflix: driver(() => FILM) });
    expect(eme.prototype.createMediaKeys).not.toBe(eme.original);

    // Strona tworzy klucze po starcie runtime i podpina je pod `<video>`.
    const created = eme.access().createMediaKeys();
    const mediaKeys = {} as MediaKeys;
    eme.pending[0]!.resolve(mediaKeys);
    await created;
    video.mediaKeys = mediaKeys;
    vi.advanceTimersByTime(PLAYBACK_CHECK_MS + 100);

    expect(sent.filter((message) => message.type === 'media').map((message) => message.payload)).toStrictEqual([{ height: 2160, width: 3840, keySystem: PLAYREADY }]);
  });

  it('driver bez `playbackInfo` ma łatkę, ale nie ma faktu `media`', () => {
    const eme = fakeEme();
    const { win, sent } = pageWindow(eme.win, { videoHeight: 1080, videoWidth: 1920, mediaKeys: null });

    start(config, win, { netflix: driver() });
    vi.advanceTimersByTime(5 * PLAYBACK_CHECK_MS);

    expect(eme.prototype.createMediaKeys).not.toBe(eme.original);
    expect(sent.filter((message) => message.type === 'media')).toEqual([]);
  });

  it('usługa bez drivera ma łatkę, ale nie ma obserwatora', () => {
    const eme = fakeEme();
    const { win, sent } = pageWindow(eme.win, { videoHeight: 1080, videoWidth: 1920, mediaKeys: null });

    start({ ...config, service: 'plex' }, win, { netflix: driver(() => FILM) });
    vi.advanceTimersByTime(5 * PLAYBACK_CHECK_MS);

    expect(eme.prototype.createMediaKeys).not.toBe(eme.original);
    expect(sent.filter((message) => message.type === 'media')).toEqual([]);
  });

  it('iframe nie dostaje łatki', () => {
    const eme = fakeEme();
    const { win } = pageWindow(eme.win, null);
    (win as { top: unknown }).top = {};

    expect(start(config, win, { netflix: driver(() => FILM) })).toBeNull();
    expect(eme.prototype.createMediaKeys).toBe(eme.original);
  });
});
