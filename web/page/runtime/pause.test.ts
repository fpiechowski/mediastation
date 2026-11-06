import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { createPause, PAUSE_CHECK_MS, PAUSE_HOLD_MS, type PauseWindow } from './pause';

type Listener = (event: object) => void;
type FakeVideo = ReturnType<typeof fakeVideo>;

function fakeVideo(init: { paused?: boolean; readyState?: number; currentTime?: number } = {}) {
  const video = {
    paused: init.paused ?? false,
    readyState: init.readyState ?? 4,
    currentTime: init.currentTime ?? 42,
    pause: vi.fn(() => {
      video.paused = true;
    }),
    play: vi.fn(async () => {
      video.paused = false;
    }),
  };
  return video;
}

function fakeWindow(pathname = '/watch/1') {
  const documentListeners = new Map<string, Set<Listener>>();
  const windowListeners = new Map<string, Listener>();
  const location = { pathname };
  let videos: FakeVideo[] = [];
  const document = {
    querySelector: (selector: string) => (selector === 'video' ? (videos[0] ?? null) : null),
    querySelectorAll: (selector: string) => (selector === 'video' ? videos : []),
    addEventListener(type: string, listener: Listener, capture: boolean) {
      expect(capture).toBe(true);
      if (!documentListeners.has(type)) documentListeners.set(type, new Set());
      documentListeners.get(type)!.add(listener);
    },
    removeEventListener(type: string, listener: Listener) {
      documentListeners.get(type)?.delete(listener);
    },
  };
  const win = {
    document,
    location,
    addEventListener: (type: string, listener: Listener) => windowListeners.set(type, listener),
  } as unknown as PauseWindow;
  return {
    win,
    setVideos: (...next: FakeVideo[]) => {
      videos = next;
    },
    go: (path: string) => {
      location.pathname = path;
    },
    fire: (type: string) => {
      for (const listener of documentListeners.get(type) ?? []) listener({});
    },
    pagehide: () => windowListeners.get('pagehide')!({}),
    listening: () => [...documentListeners.values()].reduce((sum, set) => sum + set.size, 0),
  };
}

// Jak driver Netflixa: adres odtwarzania to `/watch`.
const holds = { holdsPause: ({ location }: { location: { pathname: string } }) => location.pathname.startsWith('/watch') };

const assertReleased = (page: ReturnType<typeof fakeWindow>) => {
  expect(page.listening()).toBe(0);
  expect(vi.getTimerCount()).toBe(0);
};

beforeEach(() => vi.useFakeTimers());
afterEach(() => vi.useRealTimers());

describe('pause', () => {
  it('grające wideo: `pause()` i `paused: true` z pozycją', () => {
    const page = fakeWindow();
    const video = fakeVideo({ currentTime: 12.5 });
    page.setVideos(video);

    expect(createPause(page.win, holds).pause()).toEqual({ paused: true, position: 12.5 });

    expect(video.pause).toHaveBeenCalledTimes(1);
  });

  it('wideo stoi po pauzie: drugie `pause()` niczego nie woła', () => {
    const page = fakeWindow();
    const video = fakeVideo({ paused: true });
    page.setVideos(video);

    expect(createPause(page.win, holds).pause().paused).toBe(true);

    expect(video.pause).not.toHaveBeenCalled();
  });

  it('`pause()` nie zatrzymało: `paused: false`', () => {
    const page = fakeWindow();
    const video = fakeVideo();
    video.pause.mockImplementation(() => {});
    page.setVideos(video);

    expect(createPause(page.win, holds).pause().paused).toBe(false);
  });

  it.each([[Number.NaN], [Number.POSITIVE_INFINITY], [-1]])('pozycja %s: `null`, bo host taką odrzuca', (currentTime) => {
    const page = fakeWindow();
    page.setVideos(fakeVideo({ currentTime }));

    expect(createPause(page.win, holds).pause().position).toBeNull();
  });

  it('bez `<video>`: `paused: true`, `position: null`', () => {
    const page = fakeWindow('/browse');

    expect(createPause(page.win, holds).pause()).toEqual({ paused: true, position: null });
  });

  it('dwa wideo: oba zatrzymane, a pozycja z pierwszego', () => {
    const page = fakeWindow();
    const first = fakeVideo({ currentTime: 7 });
    const second = fakeVideo({ currentTime: 99 });
    page.setVideos(first, second);

    expect(createPause(page.win, holds).pause()).toEqual({ paused: true, position: 7 });

    expect(first.pause).toHaveBeenCalledTimes(1);
    expect(second.pause).toHaveBeenCalledTimes(1);
  });

  it('dwa wideo, drugie się nie zatrzymało: `paused: false`', () => {
    const page = fakeWindow();
    const second = fakeVideo();
    second.pause.mockImplementation(() => {});
    page.setVideos(fakeVideo(), second);

    expect(createPause(page.win, holds).pause().paused).toBe(false);
  });

  it('usługa bez drivera albo bez `holdsPause`: bez trzymania', () => {
    const first = fakeWindow();
    createPause(first.win, undefined).pause();
    const second = fakeWindow();
    createPause(second.win, {}).pause();

    expect(first.listening() + second.listening()).toBe(0);
    expect(vi.getTimerCount()).toBe(0);
  });

  it('wyjątek `<video>` rzuca dalej, a trzymanie jest uzbrojone i sprawdzenie próbuje od nowa', () => {
    const page = fakeWindow();
    const video = fakeVideo();
    video.pause.mockImplementationOnce(() => {
      throw new Error('video');
    });
    page.setVideos(video);

    expect(() => createPause(page.win, holds).pause()).toThrow('video');
    expect(video.pause).toHaveBeenCalledTimes(1);

    vi.advanceTimersByTime(PAUSE_CHECK_MS);

    expect(video.pause).toHaveBeenCalledTimes(2);
  });

  it('`holdsPause` dostaje `document` i `location`', () => {
    const page = fakeWindow();
    const holdsPause = vi.fn(() => false);

    createPause(page.win, { holdsPause }).pause();
    vi.advanceTimersByTime(PAUSE_CHECK_MS);

    expect(holdsPause).toHaveBeenCalledWith({ document: page.win.document, location: page.win.location });
  });

  it('poza adresem odtwarzania: podgląd stoi, ale `position: null`, bo to nie treść, i trzymanie go potem nie rusza', () => {
    const page = fakeWindow('/browse');
    const preview = fakeVideo({ currentTime: 12.5 });
    page.setVideos(preview);

    expect(createPause(page.win, holds).pause()).toEqual({ paused: true, position: null });
    expect(preview.pause).toHaveBeenCalledTimes(1);

    preview.paused = false;
    page.fire('playing');
    vi.advanceTimersByTime(PAUSE_CHECK_MS);
    expect(preview.pause).toHaveBeenCalledTimes(1);
  });

  it('poza adresem odtwarzania, podgląd się nie zatrzymał: `paused: false`, `position: null`', () => {
    const page = fakeWindow('/browse');
    const preview = fakeVideo({ currentTime: 12.5 });
    preview.pause.mockImplementation(() => {});
    page.setVideos(preview);

    expect(createPause(page.win, holds).pause()).toEqual({ paused: false, position: null });
  });

  it.each([
    ['bez drivera', undefined],
    ['bez `holdsPause`', {}],
  ])('%s: pozycja wideo także poza `/watch`, jak dotąd', (_name, driver) => {
    const page = fakeWindow('/browse');
    page.setVideos(fakeVideo({ currentTime: 12.5 }));

    expect(createPause(page.win, driver).pause()).toEqual({ paused: true, position: 12.5 });
  });

  it('`holdsPause` raz na `pause()`: ta sama odpowiedź uzbraja trzymanie i daje pozycję', () => {
    const page = fakeWindow();
    page.setVideos(fakeVideo({ currentTime: 12.5 }));
    const holdsPause = vi.fn(() => true);

    expect(createPause(page.win, { holdsPause }).pause()).toEqual({ paused: true, position: 12.5 });

    expect(holdsPause).toHaveBeenCalledTimes(1);
  });

  it('`holdsPause` rzuca przy wideo: wyjątek idzie dalej, więc `deliver` odpowiada `error`', () => {
    const page = fakeWindow();
    page.setVideos(fakeVideo());
    const holdsPause = vi.fn(() => {
      throw new Error('driver');
    });

    expect(() => createPause(page.win, { holdsPause }).pause()).toThrow('driver');
  });
});

describe('trzymanie na adresie odtwarzania', () => {
  it('brak `<video>`: odpowiedź od razu, a wideo, które pojawi się grające, zatrzymuje sprawdzenie z timera', () => {
    const page = fakeWindow();
    expect(createPause(page.win, holds).pause()).toEqual({ paused: true, position: null });

    const video = fakeVideo();
    page.setVideos(video);
    vi.advanceTimersByTime(PAUSE_CHECK_MS);

    expect(video.pause).toHaveBeenCalledTimes(1);
  });

  it.each(['play', 'playing'])('zdarzenie `%s` zatrzymuje wideo od razu, bez czekania na timer', (type) => {
    const page = fakeWindow();
    createPause(page.win, holds).pause();
    const video = fakeVideo();
    page.setVideos(video);

    page.fire(type);

    expect(video.pause).toHaveBeenCalledTimes(1);
  });

  it('gotowe wideo, które odtwarzacz uruchomi później', () => {
    const page = fakeWindow();
    const video = fakeVideo({ paused: true, readyState: 4 });
    page.setVideos(video);
    createPause(page.win, holds).pause();
    expect(video.pause).not.toHaveBeenCalled();

    video.paused = false;
    page.fire('playing');

    expect(video.pause).toHaveBeenCalledTimes(1);
  });

  it('następne wideo, które rusza po `pause` grającego: odliczanie następnego odcinka', () => {
    const page = fakeWindow();
    const current = fakeVideo();
    page.setVideos(current);
    createPause(page.win, holds).pause();

    vi.advanceTimersByTime(8000);
    const next = fakeVideo();
    page.setVideos(next);
    page.fire('playing');

    expect(current.pause).toHaveBeenCalledTimes(1);
    expect(next.pause).toHaveBeenCalledTimes(1);
  });

  it('odtwarzacz pierwszy raz widziany po 30 s, a termin liczy się od niego', () => {
    const page = fakeWindow();
    createPause(page.win, holds).pause();
    vi.advanceTimersByTime(PAUSE_HOLD_MS + 60_000);
    expect(vi.getTimerCount()).toBe(1);

    const video = fakeVideo();
    page.setVideos(video);
    vi.advanceTimersByTime(PAUSE_CHECK_MS);
    expect(video.pause).toHaveBeenCalledTimes(1);

    vi.advanceTimersByTime(PAUSE_HOLD_MS - 2 * PAUSE_CHECK_MS);
    video.paused = false;
    page.fire('playing');
    expect(video.pause).toHaveBeenCalledTimes(2);

    vi.advanceTimersByTime(2 * PAUSE_CHECK_MS);
    assertReleased(page);
    video.paused = false;
    page.fire('playing');
    expect(video.pause).toHaveBeenCalledTimes(2);
  });

  it('wideo obecne przy `pause`: koniec 30 s później', () => {
    const page = fakeWindow();
    const video = fakeVideo();
    page.setVideos(video);
    createPause(page.win, holds).pause();

    vi.advanceTimersByTime(PAUSE_HOLD_MS);

    assertReleased(page);
  });

  it('dławiony timer: termin liczy zegar, więc pierwsze sprawdzenie po terminie tylko kończy', () => {
    const page = fakeWindow();
    const video = fakeVideo();
    page.setVideos(video);
    createPause(page.win, holds).pause();
    video.pause.mockClear();

    vi.setSystemTime(Date.now() + PAUSE_HOLD_MS);
    video.paused = false;
    page.fire('playing');

    expect(video.pause).not.toHaveBeenCalled();
    expect(page.listening()).toBe(0);
  });

  it('dwa wideo: zatrzymuje każde, które gra', () => {
    const page = fakeWindow();
    createPause(page.win, holds).pause();
    const first = fakeVideo({ paused: true });
    const second = fakeVideo();
    page.setVideos(first, second);

    page.fire('playing');

    expect(first.pause).not.toHaveBeenCalled();
    expect(second.pause).toHaveBeenCalledTimes(1);
  });

  it('drugie `pause` liczy termin od nowa i nie dokłada nasłuchu ani timera', () => {
    const page = fakeWindow();
    const control = createPause(page.win, holds);
    page.setVideos(fakeVideo({ paused: true }));
    control.pause();
    const listening = page.listening();
    vi.advanceTimersByTime(PAUSE_HOLD_MS - 1000);

    control.pause();
    expect(page.listening()).toBe(listening);
    expect(vi.getTimerCount()).toBe(1);

    vi.advanceTimersByTime(2000);
    const video = fakeVideo();
    page.setVideos(video);
    vi.advanceTimersByTime(PAUSE_CHECK_MS);
    expect(video.pause).toHaveBeenCalledTimes(1);
  });

  it('wyjątek `<video>` w sprawdzeniu nie wychodzi na stronę, a następne działa', () => {
    const page = fakeWindow();
    createPause(page.win, holds).pause();
    const video = fakeVideo();
    video.pause.mockImplementationOnce(() => {
      throw new Error('video');
    });
    page.setVideos(video);

    expect(() => page.fire('playing')).not.toThrow();
    vi.advanceTimersByTime(PAUSE_CHECK_MS);

    expect(video.pause).toHaveBeenCalledTimes(2);
  });
});

describe('trzymanie poza adresem odtwarzania', () => {
  it('podgląd na `/browse` gra przez cały termin, a 30 s po `pause` koniec', () => {
    const page = fakeWindow('/browse');
    createPause(page.win, holds).pause();
    const preview = fakeVideo();
    page.setVideos(preview);

    vi.advanceTimersByTime(PAUSE_HOLD_MS - PAUSE_CHECK_MS);
    page.fire('playing');
    expect(preview.pause).not.toHaveBeenCalled();
    expect(vi.getTimerCount()).toBe(1);

    vi.advanceTimersByTime(PAUSE_CHECK_MS);
    assertReleased(page);
    expect(preview.pause).not.toHaveBeenCalled();
  });

  it('przejście z `/browse` na `/watch` w jednym dokumencie w terminie: wideo stoi', () => {
    const page = fakeWindow('/browse');
    createPause(page.win, holds).pause();
    vi.advanceTimersByTime(5000);

    page.go('/watch/1');
    const video = fakeVideo();
    page.setVideos(video);
    vi.advanceTimersByTime(PAUSE_CHECK_MS);

    expect(video.pause).toHaveBeenCalledTimes(1);
  });

  it('podgląd przy `pause` nie jest pierwszym wideo: wideo po trasie na `/watch` stoi także po 30 s od `pause`', () => {
    const page = fakeWindow('/browse');
    page.setVideos(fakeVideo());
    createPause(page.win, holds).pause();
    vi.advanceTimersByTime(PAUSE_HOLD_MS - 1000);

    page.go('/watch/1');
    page.setVideos();
    vi.advanceTimersByTime(5000);
    const video = fakeVideo();
    page.setVideos(video);
    vi.advanceTimersByTime(PAUSE_CHECK_MS);

    expect(video.pause).toHaveBeenCalledTimes(1);
  });

  it('przejście po terminie: trzymanie już nie działa', () => {
    const page = fakeWindow('/browse');
    createPause(page.win, holds).pause();
    vi.advanceTimersByTime(PAUSE_HOLD_MS);
    assertReleased(page);

    page.go('/watch/1');
    const video = fakeVideo();
    page.setVideos(video);
    page.fire('playing');
    vi.advanceTimersByTime(PAUSE_CHECK_MS);

    expect(video.pause).not.toHaveBeenCalled();
  });

  it('wyjście z `/watch` w jednym dokumencie: podgląd zostaje w spokoju, a trzymanie kończy się 30 s po `pause`', () => {
    const page = fakeWindow();
    const watched = fakeVideo();
    page.setVideos(watched);
    createPause(page.win, holds).pause();
    vi.advanceTimersByTime(3000);

    page.go('/browse');
    const preview = fakeVideo();
    page.setVideos(preview);
    page.fire('playing');
    vi.advanceTimersByTime(PAUSE_HOLD_MS - 3000 - PAUSE_CHECK_MS);
    expect(preview.pause).not.toHaveBeenCalled();
    expect(vi.getTimerCount()).toBe(1);

    vi.advanceTimersByTime(PAUSE_CHECK_MS);
    assertReleased(page);
    expect(preview.pause).not.toHaveBeenCalled();
  });
});

describe('`hold`: dokument po przeładowaniu, bez `pause`', () => {
  it('usługa bez drivera albo bez `holdsPause`: bez trzymania', () => {
    const first = fakeWindow();
    createPause(first.win, undefined).hold();
    const second = fakeWindow();
    createPause(second.win, {}).hold();

    expect(first.listening() + second.listening()).toBe(0);
    expect(vi.getTimerCount()).toBe(0);
  });

  it('bez `<video>`: czeka dalej, a wideo, które ruszy później, stoi', () => {
    const page = fakeWindow();
    createPause(page.win, holds).hold();
    vi.advanceTimersByTime(PAUSE_HOLD_MS + 60_000);
    expect(vi.getTimerCount()).toBe(1);

    const video = fakeVideo();
    page.setVideos(video);
    page.fire('playing');

    expect(video.pause).toHaveBeenCalledTimes(1);
  });

  it('30 s liczy się od pierwszego wideo, także wideo obecnego od razu', () => {
    const page = fakeWindow();
    const video = fakeVideo();
    page.setVideos(video);
    createPause(page.win, holds).hold();
    // Pierwsze sprawdzenie widzi wideo po `PAUSE_CHECK_MS`, więc od niego liczy się termin.
    vi.advanceTimersByTime(PAUSE_CHECK_MS);
    expect(video.pause).toHaveBeenCalledTimes(1);

    vi.advanceTimersByTime(PAUSE_HOLD_MS - PAUSE_CHECK_MS);
    video.paused = false;
    page.fire('play');
    expect(video.pause).toHaveBeenCalledTimes(2);

    vi.advanceTimersByTime(PAUSE_CHECK_MS);
    assertReleased(page);
  });

  it('poza adresem odtwarzania niczego nie zatrzymuje i kończy się po 30 s', () => {
    const page = fakeWindow('/browse');
    const preview = fakeVideo();
    page.setVideos(preview);
    createPause(page.win, holds).hold();

    page.fire('playing');
    vi.advanceTimersByTime(PAUSE_HOLD_MS);

    expect(preview.pause).not.toHaveBeenCalled();
    assertReleased(page);
  });

  it('`release` i `pagehide` kończą je jak po `pause`, a `pause` w trakcie nie dokłada nasłuchu', () => {
    const first = fakeWindow();
    const control = createPause(first.win, holds);
    control.hold();
    const listening = first.listening();
    control.pause();
    expect(first.listening()).toBe(listening);
    expect(vi.getTimerCount()).toBe(1);
    control.release();
    assertReleased(first);

    const second = fakeWindow();
    createPause(second.win, holds).hold();
    second.pagehide();
    assertReleased(second);
  });
});

describe('koniec trzymania', () => {
  it.each([
    ['release', (control: ReturnType<typeof createPause>) => control.release()],
    ['resume', (control: ReturnType<typeof createPause>) => control.resume()],
  ])('`%s` kończy trzymanie', (_name, end) => {
    const page = fakeWindow();
    const control = createPause(page.win, holds);
    control.pause();

    end(control);
    const video = fakeVideo();
    page.setVideos(video);
    vi.advanceTimersByTime(PAUSE_CHECK_MS);
    page.fire('playing');

    expect(video.pause).not.toHaveBeenCalled();
    assertReleased(page);
  });

  it('`pagehide` kończy trzymanie', () => {
    const page = fakeWindow();
    createPause(page.win, holds).pause();

    page.pagehide();

    assertReleased(page);
  });

  it('`release` bez trzymania nic nie robi', () => {
    const page = fakeWindow();

    expect(() => createPause(page.win, holds).release()).not.toThrow();
  });
});

describe('resume', () => {
  it('`play()` na wideo', () => {
    const page = fakeWindow();
    const video = fakeVideo({ paused: true });
    page.setVideos(video);

    createPause(page.win, holds).resume();

    expect(video.play).toHaveBeenCalledTimes(1);
  });

  it('bez `<video>`: nic', () => {
    expect(() => createPause(fakeWindow().win, holds).resume()).not.toThrow();
  });

  it('odrzucona obietnica ma obsługę, więc nie wychodzi na stronę', () => {
    const page = fakeWindow();
    const video = fakeVideo({ paused: true });
    const rejection = Promise.reject(new Error('NotAllowedError'));
    const handled = vi.spyOn(rejection, 'catch');
    video.play.mockReturnValue(rejection);
    page.setVideos(video);

    createPause(page.win, holds).resume();

    expect(handled).toHaveBeenCalledTimes(1);
  });
});
