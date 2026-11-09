import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { PageScreen } from '../../contracts/generated/page-screen';
import type { DriverApi, ServiceDriver } from './driver';
import type { FocusEngine } from './focus';
import { start, type PageConfig, type PageWindow } from './runtime';
import { SCREEN_CHECK_MS, TICK_MS, UNRECOGNIZED_AFTER_MS, watchScreens, type ScreenWindow } from './screen';

const BROWSE: PageScreen = { name: 'browse', root: true };
const WATCH: PageScreen = { name: 'watch', root: false };
const ERROR: PageScreen = { name: 'error', root: true };

/** Atrapa MutationObserver: test sam decyduje, kiedy strona się zmienia. */
class FakeObserver {
  static instances: FakeObserver[] = [];
  observed: Array<{ target: unknown; options: unknown }> = [];

  constructor(readonly callback: () => void) {
    FakeObserver.instances.push(this);
  }

  observe(target: unknown, options: unknown): void {
    this.observed.push({ target, options });
  }
}

const mutate = () => FakeObserver.instances.at(-1)!.callback();

function fakeWindow(): ScreenWindow {
  return {
    document: {} as Document,
    location: { pathname: '/browse' },
    MutationObserver: FakeObserver as unknown as typeof MutationObserver,
  };
}

const focus = {} as FocusEngine;

function setUp(initial: PageScreen | null = null, onTick?: ServiceDriver['onTick']) {
  const recognize = vi.fn<ServiceDriver['recognizeScreen']>(() => initial);
  const onScreen = vi.fn<ServiceDriver['onScreen']>();
  const sent: PageScreen[] = [];
  const win = fakeWindow();
  const api: DriverApi = { document: win.document, focus, history: { length: 1, back: () => {} }, navigate: () => {}, reloadPaused: () => false, trustedKey: () => {} };
  const driver: ServiceDriver = { onAction: () => 'none', onBack: () => true, recognizeScreen: recognize, onScreen, passesRawKeys: () => false };
  if (onTick !== undefined) driver.onTick = onTick;
  const watch = watchScreens(win, driver, api, (screen) => sent.push(screen));
  return { api, recognize, onScreen, sent, watch, win };
}

beforeEach(() => {
  FakeObserver.instances = [];
  vi.useFakeTimers();
});
afterEach(() => vi.useRealTimers());

describe('watchScreens', () => {
  it('obserwuje dokument: childList i subtree, bez attributes i characterData', () => {
    const { win } = setUp();

    expect(FakeObserver.instances).toHaveLength(1);
    expect(FakeObserver.instances[0]!.observed).toEqual([{ target: win.document, options: { childList: true, subtree: true } }]);
  });

  it('pierwsze sprawdzenie po SCREEN_CHECK_MS od startu, także bez mutacji', () => {
    const { recognize, sent } = setUp(BROWSE);

    vi.advanceTimersByTime(SCREEN_CHECK_MS - 1);
    expect(recognize).not.toHaveBeenCalled();

    vi.advanceTimersByTime(1);
    expect(recognize).toHaveBeenCalledTimes(1);
    expect(sent).toEqual([BROWSE]);
  });

  it('onScreen po wysyłce, tylko przy zmianie pary, z dokumentem i silnikiem fokusu', () => {
    const { recognize, onScreen, sent, win } = setUp(BROWSE);
    const order: string[] = [];
    onScreen.mockImplementation((screen) => {
      order.push(`onScreen ${screen.name}, wysłane ${sent.length}`);
    });

    vi.advanceTimersByTime(SCREEN_CHECK_MS);
    mutate();
    vi.advanceTimersByTime(SCREEN_CHECK_MS);
    recognize.mockReturnValue(WATCH);
    mutate();
    vi.advanceTimersByTime(SCREEN_CHECK_MS);

    expect(order).toEqual(['onScreen browse, wysłane 1', 'onScreen watch, wysłane 2']);
    expect(onScreen.mock.calls[0]![1].document).toBe(win.document);
    expect(onScreen.mock.calls[0]![1].focus).toBe(focus);
  });

  it('wyjątek onScreen nie zatrzymuje obserwatora, a kolejna zmiana ekranu idzie', () => {
    const { recognize, onScreen, sent } = setUp(BROWSE);
    onScreen.mockImplementationOnce(() => {
      throw new Error('driver');
    });

    expect(() => vi.advanceTimersByTime(SCREEN_CHECK_MS)).not.toThrow();
    recognize.mockReturnValue(WATCH);
    mutate();
    vi.advanceTimersByTime(SCREEN_CHECK_MS);

    expect(sent).toEqual([BROWSE, WATCH]);
    expect(onScreen).toHaveBeenCalledTimes(2);
  });

  describe('`after`', () => {
    function withAfter(initial: PageScreen | null) {
      const order: string[] = [];
      const recognize = vi.fn<ServiceDriver['recognizeScreen']>(() => initial);
      const onScreen = vi.fn<ServiceDriver['onScreen']>((screen) => {
        order.push(`onScreen ${screen.name}`);
      });
      const win = fakeWindow();
      const api: DriverApi = { document: win.document, focus, history: { length: 1, back: () => {} }, navigate: () => {}, reloadPaused: () => false, trustedKey: () => {} };
      const driver: ServiceDriver = { onAction: () => 'none', onBack: () => true, recognizeScreen: recognize, onScreen, passesRawKeys: () => false };
      const watch = watchScreens(
        win,
        driver,
        api,
        (screen) => order.push(`send ${screen.name}`),
        () => false,
        () => order.push('after'),
      );
      return { order, recognize, onScreen, watch };
    }

    it('po `send` i `onScreen`, po jednym na zmianę pary', () => {
      const { order, recognize } = withAfter(BROWSE);

      vi.advanceTimersByTime(SCREEN_CHECK_MS);
      mutate();
      vi.advanceTimersByTime(SCREEN_CHECK_MS);
      expect(order).toEqual(['send browse', 'onScreen browse', 'after']);

      recognize.mockReturnValue(WATCH);
      mutate();
      vi.advanceTimersByTime(SCREEN_CHECK_MS);
      expect(order).toEqual(['send browse', 'onScreen browse', 'after', 'send watch', 'onScreen watch', 'after']);
    });

    it('także gdy `onScreen` rzucił', () => {
      const { order, onScreen } = withAfter(BROWSE);
      onScreen.mockImplementationOnce(() => {
        throw new Error('driver');
      });

      vi.advanceTimersByTime(SCREEN_CHECK_MS);

      expect(order).toEqual(['send browse', 'after']);
    });

    it('bez rozpoznania nic, a po terminie fallback `error`', () => {
      const { order } = withAfter(null);

      vi.advanceTimersByTime(SCREEN_CHECK_MS + UNRECOGNIZED_AFTER_MS - 1);
      expect(order).toEqual([]);

      vi.advanceTimersByTime(1);
      expect(order).toEqual(['send error', 'onScreen error', 'after']);
    });

    it('`resend` też', () => {
      const { order, watch } = withAfter(BROWSE);
      vi.advanceTimersByTime(SCREEN_CHECK_MS);
      order.length = 0;

      watch.resend();

      expect(order).toEqual(['send browse', 'onScreen browse', 'after']);
    });
  });

  it('driver dostaje dokument i location z okna', () => {
    const { recognize, win } = setUp(BROWSE);

    vi.advanceTimersByTime(SCREEN_CHECK_MS);

    expect(recognize.mock.calls[0]![0].document).toBe(win.document);
    expect(recognize.mock.calls[0]![0].location).toBe(win.location);
  });

  it('seria mutacji w 100 ms to jedno sprawdzenie i jeden komunikat', () => {
    const { recognize, sent } = setUp(BROWSE);
    vi.advanceTimersByTime(SCREEN_CHECK_MS);
    recognize.mockClear();
    recognize.mockReturnValue(WATCH);

    for (let i = 0; i < 50; i++) {
      mutate();
      vi.advanceTimersByTime(1);
    }
    vi.advanceTimersByTime(SCREEN_CHECK_MS);

    expect(recognize).toHaveBeenCalledTimes(1);
    expect(sent).toEqual([BROWSE, WATCH]);
  });

  // Throttle, nie debounce: strona zmieniana częściej niż co 100 ms inaczej nie dostałaby żadnego sprawdzenia ani terminu 10 s.
  it('mutacje co 50 ms przez 1000 ms: kilka sprawdzeń i zmieniony ekran wysłany w trakcie serii', () => {
    const { recognize, sent } = setUp(BROWSE);
    vi.advanceTimersByTime(SCREEN_CHECK_MS);
    recognize.mockClear();
    recognize.mockReturnValue(WATCH);

    for (let elapsed = 0; elapsed < 1000; elapsed += 50) {
      mutate();
      vi.advanceTimersByTime(50);
    }

    expect(recognize.mock.calls.length).toBeGreaterThanOrEqual(5);
    expect(sent).toEqual([BROWSE, WATCH]);
  });

  it('mutacja bez zmiany ekranu nie wysyła nic', () => {
    const { recognize, sent } = setUp(BROWSE);
    vi.advanceTimersByTime(SCREEN_CHECK_MS);

    mutate();
    vi.advanceTimersByTime(SCREEN_CHECK_MS);
    mutate();
    vi.advanceTimersByTime(SCREEN_CHECK_MS);

    expect(recognize).toHaveBeenCalledTimes(3);
    expect(sent).toEqual([BROWSE]);
  });

  it('nowy obiekt z tą samą parą to ten sam ekran; sama zmiana root to zmiana', () => {
    const { recognize, sent } = setUp(BROWSE);
    vi.advanceTimersByTime(SCREEN_CHECK_MS);

    recognize.mockReturnValue({ name: 'browse', root: true });
    mutate();
    vi.advanceTimersByTime(SCREEN_CHECK_MS);
    expect(sent).toEqual([BROWSE]);

    recognize.mockReturnValue({ name: 'browse', root: false });
    mutate();
    vi.advanceTimersByTime(SCREEN_CHECK_MS);
    expect(sent).toEqual([BROWSE, { name: 'browse', root: false }]);
  });

  it('nierozpoznany ekran: cisza do terminu, a na nim error, root', () => {
    const { sent } = setUp();

    vi.advanceTimersByTime(SCREEN_CHECK_MS + UNRECOGNIZED_AFTER_MS - 1);
    expect(sent).toEqual([]);

    vi.advanceTimersByTime(1);
    expect(sent).toEqual([ERROR]);
    expect(vi.getTimerCount()).toBe(0);
  });

  it('termin to 10 s, a sprawdzenie 100 ms', () => {
    expect(UNRECOGNIZED_AFTER_MS).toBe(10_000);
    expect(SCREEN_CHECK_MS).toBe(100);
  });

  it('kolejne null nie przesuwają terminu', () => {
    const { sent } = setUp();
    vi.advanceTimersByTime(SCREEN_CHECK_MS);

    for (let i = 0; i < 9; i++) {
      vi.advanceTimersByTime(1000);
      mutate();
    }
    vi.advanceTimersByTime(1000);

    expect(sent).toEqual([ERROR]);
  });

  it('rozpoznanie przed terminem kasuje czekanie', () => {
    const { recognize, sent } = setUp();
    vi.advanceTimersByTime(SCREEN_CHECK_MS + 5000);

    recognize.mockReturnValue(BROWSE);
    mutate();
    vi.advanceTimersByTime(SCREEN_CHECK_MS);
    expect(vi.getTimerCount()).toBe(0);

    vi.advanceTimersByTime(60_000);
    expect(sent).toEqual([BROWSE]);
  });

  it('termin sprawdza jeszcze raz: rozpoznany ekran zamiast error', () => {
    const { recognize, sent } = setUp();
    vi.advanceTimersByTime(SCREEN_CHECK_MS);

    recognize.mockReturnValue(BROWSE);
    vi.advanceTimersByTime(UNRECOGNIZED_AFTER_MS);

    expect(sent).toEqual([BROWSE]);
  });

  it('po error następny rozpoznany ekran wysyła się od razu po sprawdzeniu, a kolejne null czeka znów pełny termin', () => {
    const { recognize, sent } = setUp();
    vi.advanceTimersByTime(SCREEN_CHECK_MS + UNRECOGNIZED_AFTER_MS);

    recognize.mockReturnValue(BROWSE);
    mutate();
    vi.advanceTimersByTime(SCREEN_CHECK_MS);
    expect(sent).toEqual([ERROR, BROWSE]);

    recognize.mockReturnValue(null);
    mutate();
    vi.advanceTimersByTime(SCREEN_CHECK_MS + UNRECOGNIZED_AFTER_MS - 1);
    expect(sent).toEqual([ERROR, BROWSE]);

    vi.advanceTimersByTime(1);
    expect(sent).toEqual([ERROR, BROWSE, ERROR]);
  });

  it('dalsze mutacje na nierozpoznanym ekranie nie wysyłają drugiego error', () => {
    const { sent } = setUp();
    vi.advanceTimersByTime(SCREEN_CHECK_MS + UNRECOGNIZED_AFTER_MS);

    mutate();
    vi.advanceTimersByTime(SCREEN_CHECK_MS + UNRECOGNIZED_AFTER_MS);

    expect(sent).toEqual([ERROR]);
  });

  it('wyjątek drivera liczy się jak null, a obserwator żyje', () => {
    const { recognize, sent } = setUp();
    recognize.mockImplementation(() => {
      throw new Error('driver');
    });

    expect(() => vi.advanceTimersByTime(SCREEN_CHECK_MS)).not.toThrow();
    expect(sent).toEqual([]);

    expect(() => vi.advanceTimersByTime(UNRECOGNIZED_AFTER_MS)).not.toThrow();
    expect(sent).toEqual([ERROR]);

    recognize.mockImplementation(() => BROWSE);
    mutate();
    vi.advanceTimersByTime(SCREEN_CHECK_MS);
    expect(sent).toEqual([ERROR, BROWSE]);
  });

  it('resend zapomina parę, od razu wysyła bieżący ekran i woła onScreen z tą samą parą', () => {
    const { onScreen, sent, watch } = setUp(BROWSE);
    vi.advanceTimersByTime(SCREEN_CHECK_MS);

    watch.resend();

    expect(sent).toEqual([BROWSE, BROWSE]);
    expect(onScreen).toHaveBeenCalledTimes(2);
  });

  it('resend bez rozpoznania nie wysyła nic od razu i zaczyna czekanie', () => {
    const { recognize, sent, watch } = setUp(BROWSE);
    vi.advanceTimersByTime(SCREEN_CHECK_MS);
    recognize.mockReturnValue(null);

    watch.resend();
    expect(sent).toEqual([BROWSE]);

    vi.advanceTimersByTime(UNRECOGNIZED_AFTER_MS);
    expect(sent).toEqual([BROWSE, ERROR]);
  });
});

describe('tik drivera', () => {
  it('co TICK_MS, z tym samym api, bez dodatkowego sprawdzenia ekranu', () => {
    const onTick = vi.fn<NonNullable<ServiceDriver['onTick']>>();
    const { api, recognize } = setUp(BROWSE, onTick);

    vi.advanceTimersByTime(TICK_MS - 1);
    expect(onTick).not.toHaveBeenCalled();

    vi.advanceTimersByTime(1);
    expect(onTick).toHaveBeenCalledTimes(1);
    expect(onTick.mock.calls[0]![0]).toBe(api);

    vi.advanceTimersByTime(TICK_MS * 3);
    expect(onTick).toHaveBeenCalledTimes(4);
    expect(recognize).toHaveBeenCalledTimes(1);
  });

  it('TICK_MS to 250', () => {
    expect(TICK_MS).toBe(250);
  });

  it('obserwator z onTick ma te same opcje: bez attributes', () => {
    const { win } = setUp(BROWSE, () => {});

    expect(FakeObserver.instances[0]!.observed).toEqual([{ target: win.document, options: { childList: true, subtree: true } }]);
  });

  it('wyjątek onTick: kolejny tik biegnie, a `screen` działa', () => {
    const onTick = vi.fn<NonNullable<ServiceDriver['onTick']>>(() => {
      throw new Error('driver');
    });
    const { recognize, sent } = setUp(BROWSE, onTick);

    expect(() => vi.advanceTimersByTime(TICK_MS * 2)).not.toThrow();
    expect(onTick).toHaveBeenCalledTimes(2);

    recognize.mockReturnValue(WATCH);
    mutate();
    expect(() => vi.advanceTimersByTime(SCREEN_CHECK_MS)).not.toThrow();

    expect(sent).toEqual([BROWSE, WATCH]);

    const calls = onTick.mock.calls.length;
    vi.advanceTimersByTime(TICK_MS);
    expect(onTick.mock.calls.length).toBeGreaterThan(calls);
  });

  it('driver bez onTick: brak timera', () => {
    const { sent } = setUp(BROWSE);

    vi.advanceTimersByTime(SCREEN_CHECK_MS);

    expect(sent).toEqual([BROWSE]);
    expect(vi.getTimerCount()).toBe(0);
  });

  it('driver z onTick: jeden timer po sprawdzeniu ekranu', () => {
    setUp(BROWSE, () => {});

    vi.advanceTimersByTime(SCREEN_CHECK_MS);

    expect(vi.getTimerCount()).toBe(1);
  });
});

describe('PageRuntime.start z obserwatorem', () => {
  const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };

  type PageShow = (event: { readonly persisted: boolean }) => void;

  function pageWindow() {
    const pageshow: PageShow[] = [];
    const binding = vi.fn<(json: string) => void>();
    const win = {
      ...fakeWindow(),
      navigator: { webdriver: false },
      console: { info: () => {} },
      innerWidth: 1920,
      performance: { now: () => 0 },
      getComputedStyle: () => ({}) as CSSStyleDeclaration,
      __msBridge: binding,
      top: null as unknown,
      addEventListener(type: string, listener: (event: never) => void) {
        if (type === 'pageshow') pageshow.push(listener as PageShow);
      },
    };
    win.top = win;
    return { win: win as unknown as PageWindow, binding, pageshow };
  }

  const messages = (binding: ReturnType<typeof vi.fn<(json: string) => void>>) =>
    binding.mock.calls.map(([json]) => {
      const envelope = JSON.parse(json) as { v: number; type: string; id: unknown; payload: unknown };
      return envelope;
    });

  const driverOf = (screen: PageScreen | null): ServiceDriver => ({ onAction: vi.fn(), onBack: vi.fn(() => true), recognizeScreen: vi.fn(() => screen), onScreen: vi.fn(), passesRawKeys: () => false });

  it('screen idzie po hello tego dokumentu, w kopercie v1 z id null', () => {
    const { win, binding } = pageWindow();
    start(config, win, { netflix: driverOf(BROWSE) });
    expect(messages(binding).map((m) => m.type)).toEqual(['hello']);

    vi.advanceTimersByTime(SCREEN_CHECK_MS);

    expect(messages(binding).map((m) => m.type)).toEqual(['hello', 'screen']);
    expect(messages(binding)[1]).toEqual({ v: 1, type: 'screen', id: null, payload: BROWSE });
  });

  describe('znacznik zamknięcia (AD-7)', () => {
    const withMark = (win: PageWindow) => {
      const items = new Map([['ms-close-ready', JSON.stringify({ id: 'abc-c20' })]]);
      Object.assign(win, { sessionStorage: { getItem: (key: string) => items.get(key) ?? null, setItem: (key: string, value: string) => void items.set(key, value) } });
    };

    it('`closeReady` idzie zaraz po pierwszym `screen` dokumentu, a kolejne zmiany ekranu go nie powtarzają', () => {
      const { win, binding } = pageWindow();
      withMark(win);
      const driver = driverOf(BROWSE);
      start(config, win, { netflix: driver });

      vi.advanceTimersByTime(SCREEN_CHECK_MS);
      expect(messages(binding).map((m) => m.type)).toEqual(['hello', 'screen', 'closeReady']);
      expect(messages(binding)[2]).toEqual({ v: 1, type: 'closeReady', id: 'abc-c20', payload: null });

      (driver.recognizeScreen as ReturnType<typeof vi.fn>).mockReturnValue(WATCH);
      mutate();
      vi.advanceTimersByTime(SCREEN_CHECK_MS);

      expect(messages(binding).map((m) => m.type)).toEqual(['hello', 'screen', 'closeReady', 'screen']);
    });

    it('mutacja sprawdza od razu, bez timera, który w ukrytym oknie budzi się raz na sekundę', () => {
      const { win, binding } = pageWindow();
      withMark(win);
      const driver = driverOf(null);
      start(config, win, { netflix: driver });

      mutate();
      expect(messages(binding).map((m) => m.type)).toEqual(['hello']);

      (driver.recognizeScreen as ReturnType<typeof vi.fn>).mockReturnValue(BROWSE);
      mutate();

      expect(messages(binding).map((m) => m.type)).toEqual(['hello', 'screen', 'closeReady']);
    });

    it('po odpowiedzi mutacje wracają do jednego sprawdzenia na okno, a dokument bez znacznika nigdy z niego nie wychodzi', () => {
      const { win, binding } = pageWindow();
      withMark(win);
      const driver = driverOf(BROWSE);
      start(config, win, { netflix: driver });
      mutate();
      const calls = (driver.recognizeScreen as ReturnType<typeof vi.fn>).mock.calls.length;

      mutate();
      mutate();
      expect(driver.recognizeScreen).toHaveBeenCalledTimes(calls);
      expect(messages(binding).filter((m) => m.type === 'closeReady')).toHaveLength(1);

      FakeObserver.instances = [];
      const plain = pageWindow();
      const plainDriver = driverOf(BROWSE);
      start(config, plain.win, { netflix: plainDriver });
      mutate();
      expect(plainDriver.recognizeScreen).not.toHaveBeenCalled();
      expect(messages(plain.binding).map((m) => m.type)).toEqual(['hello']);
    });

    it('bez rozpoznania nic przed regułą 10 s, a późne `error` to wciąż pierwszy `screen`', () => {
      const { win, binding } = pageWindow();
      withMark(win);
      start(config, win, { netflix: driverOf(null) });

      vi.advanceTimersByTime(SCREEN_CHECK_MS + UNRECOGNIZED_AFTER_MS - 1);
      expect(messages(binding).map((m) => m.type)).toEqual(['hello']);

      vi.advanceTimersByTime(1);
      expect(messages(binding).map((m) => m.type)).toEqual(['hello', 'screen', 'closeReady']);
      expect(messages(binding)[1]!.payload).toEqual(ERROR);
    });
  });

  it('screen przed bindingiem czeka w kolejce za hello', () => {
    const { win, binding } = pageWindow();
    delete (win as unknown as Record<string, unknown>).__msBridge;
    start(config, win, { netflix: driverOf(BROWSE) });
    vi.advanceTimersByTime(SCREEN_CHECK_MS);
    expect(binding).not.toHaveBeenCalled();

    (win as unknown as Record<string, unknown>).__msBridge = binding;
    vi.advanceTimersByTime(50);

    expect(messages(binding).map((m) => m.type)).toEqual(['hello', 'screen']);
  });

  it('usługa bez drivera: bez obserwatora, bez screen i bez timerów', () => {
    const { win, binding } = pageWindow();
    start({ ...config, service: 'browserhost-sample' }, win, { netflix: driverOf(BROWSE) });

    expect(FakeObserver.instances).toHaveLength(0);
    expect(vi.getTimerCount()).toBe(0);
    vi.advanceTimersByTime(60_000);
    expect(messages(binding).map((m) => m.type)).toEqual(['hello']);
  });

  it('iframe: bez obserwatora', () => {
    const { win } = pageWindow();
    (win as { top: unknown }).top = {};

    expect(start(config, win, { netflix: driverOf(BROWSE) })).toBeNull();
    expect(FakeObserver.instances).toHaveLength(0);
  });

  it('bfcache: hello, potem bieżący screen; pageshow bez persisted nic', () => {
    const { win, binding, pageshow } = pageWindow();
    start(config, win, { netflix: driverOf(BROWSE) });
    vi.advanceTimersByTime(SCREEN_CHECK_MS);
    binding.mockClear();

    pageshow[0]!({ persisted: false });
    expect(binding).not.toHaveBeenCalled();

    pageshow[0]!({ persisted: true });
    expect(messages(binding).map((m) => m.type)).toEqual(['hello', 'screen']);
    expect(messages(binding)[1]!.payload).toEqual(BROWSE);
  });

  it('usługa bez drivera na bfcache: samo hello', () => {
    const { win, binding, pageshow } = pageWindow();
    start({ ...config, service: 'browserhost-sample' }, win);
    binding.mockClear();

    pageshow[0]!({ persisted: true });

    expect(messages(binding).map((m) => m.type)).toEqual(['hello']);
  });

  it('wyjątek recognizeScreen nie rusza action', () => {
    const { win } = pageWindow();
    const onAction = vi.fn<ServiceDriver['onAction']>();
    const runtime = start(config, win, {
      netflix: {
        onAction,
        onBack: () => true,
        recognizeScreen: () => {
          throw new Error('driver');
        },
        onScreen: () => {},
        passesRawKeys: () => false,
      },
    })!;

    expect(() => vi.advanceTimersByTime(SCREEN_CHECK_MS)).not.toThrow();

    expect(runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: 'a', payload: { key: 'up' } }))).toBe('handled');
    expect(onAction).toHaveBeenCalledTimes(1);
  });
});
