import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { ServiceDriver } from './driver';
import { start, type PageConfig, type PageWindow } from './runtime';

type Binding = (json: string) => void;
type PageShow = (event: { readonly persisted: boolean }) => void;
type Deliver = (event: object) => void;

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };

interface FakeWindow extends PageWindow {
  [key: string]: unknown;
  pageshow: PageShow[];
  delivers: Deliver[];
  info: string[];
  assigned: string[];
  replaced: string[];
  listening: Array<{ type: string; options: unknown; listener: (event: object) => void }>;
}

function fakeWindow(webdriver: unknown = false, inFrame = false): FakeWindow {
  const pageshow: PageShow[] = [];
  const delivers: Deliver[] = [];
  const info: string[] = [];
  const listening: FakeWindow['listening'] = [];
  const assigned: string[] = [];
  const replaced: string[] = [];
  const win: FakeWindow = {
    top: null,
    navigator: { webdriver } as { webdriver?: boolean },
    console: { info: (message: string) => info.push(message) },
    document: {} as Document,
    location: { pathname: '/browse', assign: (path: string) => assigned.push(path), replace: (path: string) => replaced.push(path) },
    history: { length: 1, back: () => {} },
    MutationObserver: class {
      observe() {}
    } as unknown as typeof MutationObserver,
    innerWidth: 1920,
    performance: { now: () => 0 },
    getComputedStyle: () => ({}) as CSSStyleDeclaration,
    pageshow,
    delivers,
    info,
    listening,
    assigned,
    replaced,
    addEventListener(type: string, listener: (event: never) => void, options?: unknown) {
      if (type === 'pageshow') pageshow.push(listener as PageShow);
      if (type === config.deliverEvent) delivers.push(listener as Deliver);
      listening.push({ type, options, listener: listener as (event: object) => void });
    },
  };
  (win as { top: unknown }).top = inFrame ? {} : win;
  return win;
}

function attach(win: FakeWindow) {
  const binding = vi.fn<Binding>();
  win[config.binding] = binding;
  return binding;
}

const parsed = (binding: ReturnType<typeof vi.fn<Binding>>) =>
  binding.mock.calls.map(([json]) => JSON.parse(json) as Record<string, unknown>);

const hello = { v: 1, type: 'hello', id: null, payload: { service: 'netflix', driverVersion: '0.0.0', webdriver: false } };

beforeEach(() => vi.useFakeTimers());
afterEach(() => vi.useRealTimers());

describe('PageRuntime.start', () => {
  it('buforuje hello do pojawienia się bindingu i wysyła dokładnie jedną kopertę v1 na najbliższym takcie', () => {
    const win = fakeWindow();
    expect(start(config, win)).not.toBeNull();

    vi.advanceTimersByTime(500);
    const binding = attach(win);
    expect(binding).not.toHaveBeenCalled();

    vi.advanceTimersByTime(50);
    expect(parsed(binding)).toEqual([hello]);

    vi.advanceTimersByTime(1000);
    expect(binding).toHaveBeenCalledTimes(1);
  });

  it('wysyła od razu, gdy binding już istnieje, i mierzy navigator.webdriver', () => {
    const win = fakeWindow(true);
    const binding = attach(win);
    start(config, win);

    expect(binding).toHaveBeenCalledTimes(1);
    expect(parsed(binding)[0]!.payload).toEqual({ service: 'netflix', driverVersion: '0.0.0', webdriver: true });
  });

  it.each([undefined, 'true', 1])('webdriver %s to false', (webdriver) => {
    const win = fakeWindow(webdriver);
    const binding = attach(win);
    start(config, win);

    expect((parsed(binding)[0]!.payload as { webdriver: unknown }).webdriver).toBe(false);
  });

  it('przekazuje null driverVersion', () => {
    const win = fakeWindow();
    const binding = attach(win);
    start({ ...config, driverVersion: null }, win);

    expect((parsed(binding)[0]!.payload as { driverVersion: unknown }).driverVersion).toBeNull();
  });

  it('w iframe zwraca null i nic nie wysyła ani nie nasłuchuje', () => {
    const win = fakeWindow(false, true);
    const binding = attach(win);

    expect(start(config, win)).toBeNull();
    vi.advanceTimersByTime(60_000);

    expect(binding).not.toHaveBeenCalled();
    expect(win.pageshow).toHaveLength(0);
    expect(win.delivers).toHaveLength(0);
    expect(vi.getTimerCount()).toBe(0);
  });

  it('przestaje czekać na binding po 30 s, a hello zostaje w kolejce do kolejnego send', () => {
    const win = fakeWindow();
    const runtime = start(config, win)!;

    vi.advanceTimersByTime(30_100);
    const binding = attach(win);
    vi.advanceTimersByTime(10_000);
    expect(binding).not.toHaveBeenCalled();

    runtime.bridge.send('screen', { name: 'browse', root: true });
    expect(parsed(binding).map((e) => e.type)).toEqual(['hello', 'screen']);
  });

  it('nowy dokument ma własny runtime: własne hello i własną kolejkę', () => {
    const first = fakeWindow();
    start(config, first);
    const second = fakeWindow();
    const secondBinding = attach(second);

    start(config, second);
    expect(parsed(secondBinding)).toEqual([hello]);

    const firstBinding = attach(first);
    vi.advanceTimersByTime(50);
    expect(parsed(firstBinding)).toEqual([hello]);
    expect(secondBinding).toHaveBeenCalledTimes(1);
  });

  it('pageshow z persisted:true wysyła hello jeszcze raz; bez persisted nic', () => {
    const win = fakeWindow();
    const binding = attach(win);
    start(config, win);
    expect(win.pageshow).toHaveLength(1);

    win.pageshow[0]!({ persisted: false });
    expect(binding).toHaveBeenCalledTimes(1);

    win.pageshow[0]!({ persisted: true });
    expect(parsed(binding)).toEqual([hello, hello]);
  });

  it('pageshow z persisted:true zaczyna nowy epizod czekania na binding', () => {
    const win = fakeWindow();
    start(config, win);
    vi.advanceTimersByTime(25_000);

    win.pageshow[0]!({ persisted: true });
    vi.advanceTimersByTime(20_000);
    expect(vi.getTimerCount()).toBe(1);
    const binding = attach(win);
    vi.advanceTimersByTime(50);

    expect(parsed(binding)).toEqual([hello, hello]);
  });

  it('deliver z runtime trafia do handlera bridge.receive', () => {
    const win = fakeWindow();
    const binding = attach(win);
    const runtime = start(config, win)!;
    runtime.bridge.receive('back', (_payload, reply) => {
      reply('backResult', { handled: true });
    });

    expect(runtime.deliver('{"v":1,"type":"back","id":"7","payload":null}')).toBe('handled');
    expect(parsed(binding)[1]).toEqual({ v: 1, type: 'backResult', id: '7', payload: { handled: true } });
  });
});

describe('PageRuntime: transport i handler action', () => {
  // Usługa bez drivera: handler tylko loguje na stronie.
  const logConfig: PageConfig = { ...config, service: 'browserhost-sample' };

  const action = (id: string, payload: unknown) => JSON.stringify({ v: 1, type: 'action', id, payload });

  it.each(['up', 'down', 'left', 'right', 'ok'])('usługa bez drivera: action %s daje handled i wpis w konsoli', (key) => {
    const win = fakeWindow();
    const runtime = start(logConfig, win)!;

    expect(runtime.deliver(action('a', { key, repeat: false }))).toBe('handled');
    expect(win.info).toEqual([`[MediaStation] action ${key}`]);
  });

  it.each([[null], [{}], [{ key: 'back' }], [{ key: 1 }], ['up'], [[]], [{ key: 'constructor' }], [{ key: 'toString' }], [{ key: '__proto__' }], [{ key: ['up'] }], [{ key: 'up' }], [{ key: 'up', repeat: 'true' }], [{ key: 'up', repeat: 1 }], [{ key: 'up', repeat: null }], [{ repeat: true }]])('zły payload %j daje error i brak wpisu (też bez `repeat` albo z `repeat` nie-bool, AD-7)', (payload) => {
    const win = fakeWindow();
    const runtime = start(logConfig, win)!;

    expect(runtime.deliver(action('a', payload))).toBe('error');
    expect(win.info).toEqual([]);
  });

  it('console.info jest czytane w chwili wywołania, więc podmiana na stronie działa', () => {
    const win = fakeWindow();
    const runtime = start(logConfig, win)!;
    const late: string[] = [];
    (win as { console: unknown }).console = { info: (message: string) => late.push(message) };

    expect(runtime.deliver(action('a', { key: 'ok', repeat: false }))).toBe('handled');
    expect(late).toEqual(['[MediaStation] action ok']);
    expect(win.info).toEqual([]);
  });

  it('listener zapisuje wynik deliver w detail', () => {
    const win = fakeWindow();
    start(logConfig, win);
    const detail = { json: action('a', { key: 'up', repeat: false }), result: null as unknown };

    win.delivers[0]!({ detail });

    expect(detail.result).toBe('handled');
    expect(win.info).toEqual(['[MediaStation] action up']);
  });

  it('listener przekazuje też wynik odrzucenia', () => {
    const win = fakeWindow();
    start(logConfig, win);
    const detail = { json: action('a', { key: 'up', repeat: false }), result: null as unknown };
    const again = { json: detail.json, result: null as unknown };
    const invalid = { json: { v: 1 }, result: null as unknown };

    win.delivers[0]!({ detail });
    win.delivers[0]!({ detail: again });
    win.delivers[0]!({ detail: invalid });

    expect(again.result).toBe('duplicate');
    expect(invalid.result).toBe('invalid');
    expect(win.info).toHaveLength(1);
  });

  it.each([[{}], [{ detail: undefined }], [{ detail: null }], [{ detail: 5 }], [{ detail: 'x' }]])(
    'zdarzenie %j nic nie robi i nie rzuca',
    (event) => {
      const win = fakeWindow();
      start(logConfig, win);

      expect(() => win.delivers[0]!(event)).not.toThrow();
      expect(win.info).toEqual([]);
    },
  );

  it('nazwa zdarzenia pochodzi z configu', () => {
    const win = fakeWindow();
    start({ ...logConfig, deliverEvent: 'inne' }, win);

    expect(win.delivers).toHaveLength(0);
  });
});

describe('PageRuntime: wybór drivera', () => {
  const action = (id: string, payload: unknown) => JSON.stringify({ v: 1, type: 'action', id, payload });
  const driverWith = (onAction: ServiceDriver['onAction']): ServiceDriver => ({ onAction, onBack: () => true, recognizeScreen: () => null, onScreen: () => {}, passesRawKeys: () => false });

  it.each(['up', 'down', 'left', 'right', 'ok'])('action %s idzie do drivera usługi, a console.info milczy', (key) => {
    const win = fakeWindow();
    const onAction = vi.fn<ServiceDriver['onAction']>();
    const runtime = start(config, win, { netflix: driverWith(onAction) })!;

    expect(runtime.deliver(action('a', { key, repeat: false }))).toBe('handled');

    expect(onAction).toHaveBeenCalledTimes(1);
    expect(onAction.mock.calls[0]![0]).toBe(key);
    expect(win.info).toEqual([]);
  });

  it.each([[null], [{ key: 'back' }], [{ key: 'constructor' }], [{ key: 'up' }], [{ key: 'up', repeat: 'false' }], [{ key: 'ok', repeat: 0 }], [{ key: 'ok', repeat: undefined }]])('zły payload %j daje error, driver niewywołany', (payload) => {
    const win = fakeWindow();
    const onAction = vi.fn<ServiceDriver['onAction']>();
    const runtime = start(config, win, { netflix: driverWith(onAction) })!;

    expect(runtime.deliver(action('a', payload))).toBe('error');

    expect(onAction).not.toHaveBeenCalled();
  });

  it.each([true, false])('driver dostaje fazę klawisza jako trzeci argument: repeat %s (AD-7)', (repeat) => {
    const win = fakeWindow();
    const onAction = vi.fn<ServiceDriver['onAction']>();
    const runtime = start(config, win, { netflix: driverWith(onAction) })!;

    expect(runtime.deliver(action('a', { key: 'right', repeat }))).toBe('handled');

    expect(onAction).toHaveBeenCalledTimes(1);
    expect(onAction.mock.calls[0]![0]).toBe('right');
    expect(onAction.mock.calls[0]![2]).toBe(repeat);
  });

  it('wyjątek drivera daje error, a następna akcja działa', () => {
    const win = fakeWindow();
    const onAction = vi.fn<ServiceDriver['onAction']>().mockImplementationOnce(() => {
      throw new Error('driver');
    });
    const runtime = start(config, win, { netflix: driverWith(onAction) })!;

    expect(runtime.deliver(action('a', { key: 'up', repeat: false }))).toBe('error');
    expect(runtime.deliver(action('b', { key: 'up', repeat: false }))).toBe('handled');
    expect(onAction).toHaveBeenCalledTimes(2);
    expect(win.info).toEqual([]);
  });

  it.each(['browserhost-sample', 'constructor', 'toString', '__proto__'])('usługa %s bez drivera loguje i daje handled', (service) => {
    const win = fakeWindow();
    const onAction = vi.fn<ServiceDriver['onAction']>();
    const runtime = start({ ...config, service }, win, { netflix: driverWith(onAction) })!;

    expect(runtime.deliver(action('a', { key: 'up', repeat: false }))).toBe('handled');

    expect(win.info).toEqual(['[MediaStation] action up']);
    expect(onAction).not.toHaveBeenCalled();
  });

  it('przy starcie podaje tylko referencję document, a treść DOM czyta akcja albo sprawdzenie ekranu, z przekazanego okna', () => {
    const win = fakeWindow();
    const reads: string[] = [];
    const document = {} as Document;
    Object.defineProperty(win, 'document', {
      get: () => {
        reads.push('document');
        return document;
      },
    });
    Object.defineProperty(win, 'innerWidth', {
      get: () => {
        reads.push('innerWidth');
        return 1280;
      },
    });
    const seen: unknown[] = [];
    const runtime = start(config, win, {
      netflix: driverWith((_key, api) => {
        seen.push(api.document, 'viewportWidth' in api);
        return 'none';
      }),
    })!;

    expect(reads).toEqual(['document']);
    runtime.deliver(action('a', { key: 'up', repeat: false }));

    expect(seen).toEqual([document, false]);
    expect(reads).not.toContain('innerWidth');
  });
});

describe('PageRuntime: `trustedKey` w API drivera', () => {
  const pressing = (key: string): ServiceDriver => ({
    onAction: (_key, api) => (api.trustedKey(key), 'player'),
    onBack: () => true,
    recognizeScreen: () => null,
    onScreen: () => {},
    passesRawKeys: () => false,
  });
  const action = JSON.stringify({ v: 1, type: 'action', id: 'a-1', payload: { key: 'ok', repeat: false } });

  it('jedna koperta z `id: null`, a wartość bez sprawdzania, bo listę trzyma host', () => {
    const win = fakeWindow();
    const binding = attach(win);
    const runtime = start(config, win, { netflix: pressing('Escape') })!;

    expect(runtime.deliver(action)).toBe('handled');

    expect(parsed(binding)).toEqual([hello, { v: 1, type: 'trustedKey', id: null, payload: { key: 'Escape' } }, { v: 1, type: 'actionResult', id: 'a-1', payload: { target: 'player' } }]);
  });

  it('nie używa `this`, więc driver może je wyjąć z API', () => {
    const win = fakeWindow();
    const binding = attach(win);
    const runtime = start(config, win, {
      netflix: {
        ...pressing('Space'),
        onAction: (_key, { trustedKey }) => (trustedKey('Space'), 'player'),
      },
    })!;

    runtime.deliver(action);

    expect(parsed(binding)[1]).toEqual({ v: 1, type: 'trustedKey', id: null, payload: { key: 'Space' } });
  });
});

describe('PageRuntime: handler back', () => {
  const back = (id: string, payload: unknown = null) => JSON.stringify({ v: 1, type: 'back', id, payload });
  const driverWith = (onBack: ServiceDriver['onBack']): ServiceDriver => ({ onAction: () => 'none', onBack, recognizeScreen: () => null, onScreen: () => {}, passesRawKeys: () => false });

  it.each([true, false])('driver odpowiada %s: jedno backResult z tym samym id, a w konsoli nic', (handled) => {
    const win = fakeWindow();
    const binding = attach(win);
    const onBack = vi.fn<ServiceDriver['onBack']>(() => handled);
    const runtime = start(config, win, { netflix: driverWith(onBack) })!;

    expect(runtime.deliver(back('b-1'))).toBe('handled');

    expect(onBack).toHaveBeenCalledTimes(1);
    expect(parsed(binding)[1]).toEqual({ v: 1, type: 'backResult', id: 'b-1', payload: { handled } });
    expect(binding).toHaveBeenCalledTimes(2);
    expect(win.info).toEqual([]);
  });

  it.each(['browserhost-sample', 'constructor', '__proto__'])('usługa %s bez drivera: wpis w konsoli i handled:false', (service) => {
    const win = fakeWindow();
    const binding = attach(win);
    const runtime = start({ ...config, service }, win)!;

    expect(runtime.deliver(back('b-1'))).toBe('handled');

    expect(win.info).toEqual(['[MediaStation] back']);
    expect(parsed(binding)[1]).toEqual({ v: 1, type: 'backResult', id: 'b-1', payload: { handled: false } });
  });

  it('wyjątek drivera daje error bez backResult, a następny Back działa', () => {
    const win = fakeWindow();
    const binding = attach(win);
    const onBack = vi.fn<ServiceDriver['onBack']>(() => true).mockImplementationOnce(() => {
      throw new Error('driver');
    });
    const runtime = start(config, win, { netflix: driverWith(onBack) })!;

    expect(runtime.deliver(back('b-1'))).toBe('error');
    expect(parsed(binding).map((message) => message.type)).toEqual(['hello']);

    expect(runtime.deliver(back('b-2'))).toBe('handled');
    expect(parsed(binding)[1]).toEqual({ v: 1, type: 'backResult', id: 'b-2', payload: { handled: true } });
  });

  it('ten sam id drugi raz: duplicate i bez drugiej odpowiedzi', () => {
    const win = fakeWindow();
    const binding = attach(win);
    const runtime = start(config, win, { netflix: driverWith(() => true) })!;

    runtime.deliver(back('b-1'));
    expect(runtime.deliver(back('b-1'))).toBe('duplicate');

    expect(binding).toHaveBeenCalledTimes(2);
  });

  it('API drivera: `navigate` idzie do location.assign okna, `history` to historia okna, a `document` jest czytany w chwili użycia', () => {
    const win = fakeWindow();
    const document = {} as Document;
    const seen: unknown[] = [];
    const runtime = start(config, win, {
      netflix: driverWith((api) => {
        api.navigate('/browse');
        seen.push(api.history, api.document);
        return true;
      }),
    })!;
    (win as { document: Document }).document = document;

    runtime.deliver(back('b-1'));

    expect(win.assigned).toEqual(['/browse']);
    expect(seen[0]).toBe(win.history);
    expect(seen[1]).toBe(document);
  });

  it('API drivera: `reloadPaused` zapisuje w `sessionStorage` okna i idzie do location.replace, a drugi raz odmawia', () => {
    const win = fakeWindow();
    const items = new Map<string, string>();
    (win as { sessionStorage?: unknown }).sessionStorage = { getItem: (key: string) => items.get(key) ?? null, setItem: (key: string, value: string) => items.set(key, value) };
    const answers: boolean[] = [];
    const runtime = start(config, win, {
      netflix: driverWith((api) => {
        answers.push(api.reloadPaused('/watch/1'));
        return true;
      }),
    })!;

    runtime.deliver(back('b-1'));
    runtime.deliver(back('b-2'));

    expect(answers).toEqual([true, false]);
    expect(win.replaced).toEqual(['/watch/1']);
    expect(win.assigned).toEqual([]);
  });

  describe('znacznik przeładowania przy starcie', () => {
    const PENDING = JSON.stringify({ path: '/watch/1', at: 0, pending: true });
    const holding: ServiceDriver = { onAction: () => 'none', onBack: () => true, recognizeScreen: () => null, onScreen: () => {}, passesRawKeys: () => false, holdsPause: () => true };

    function withMark(inFrame = false) {
      const win = fakeWindow(false, inFrame);
      const items = new Map([['ms-paused-reload', PENDING]]);
      (win as { sessionStorage?: unknown }).sessionStorage = { getItem: (key: string) => items.get(key) ?? null, setItem: (key: string, value: string) => items.set(key, value) };
      const order: string[] = [];
      (win as { document: unknown }).document = { addEventListener: (type: string) => order.push(type), querySelectorAll: () => [] };
      win[config.binding] = (json: string) => order.push((JSON.parse(json) as { type: string }).type);
      return { win, order, mark: () => items.get('ms-paused-reload') };
    }

    it('trzymanie uzbrojone przed `hello`, a znacznik zużyty', () => {
      const { win, order, mark } = withMark();

      start(config, win, { netflix: holding });

      expect(order.slice(0, 3)).toEqual(['play', 'playing', 'hello']);
      expect(JSON.parse(mark()!)).toEqual({ path: '/watch/1', at: 0, pending: false });
    });

    it('usługa bez drivera: znacznik zużyty, bez trzymania', () => {
      const { win, order, mark } = withMark();

      start({ ...config, service: 'plex' }, win, { netflix: holding });

      expect(order).toEqual(['hello']);
      expect(JSON.parse(mark()!)).toEqual({ path: '/watch/1', at: 0, pending: false });
    });

    it('iframe nie zużywa znacznika', () => {
      const { win, mark } = withMark(true);

      expect(start(config, win, { netflix: holding })).toBeNull();

      expect(mark()).toBe(PENDING);
    });
  });

  it('Back dostaje to samo API co `action`', () => {
    const win = fakeWindow();
    const apis: unknown[] = [];
    const runtime = start(config, win, {
      netflix: {
        onAction: (_key, api) => (apis.push(api), 'none'),
        onBack: (api) => {
          apis.push(api);
          return true;
        },
        recognizeScreen: () => null,
        onScreen: () => {},
        passesRawKeys: () => false,
      },
    })!;

    runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: 'a', payload: { key: 'up', repeat: false } }));
    runtime.deliver(back('b-1'));

    expect(apis[0]).toBe(apis[1]);
  });
});

describe('PageRuntime: handlery `pause` i `resume`', () => {
  const deliver = (type: string, id: string) => JSON.stringify({ v: 1, type, id, payload: null });
  const action = (id: string, key: string) => JSON.stringify({ v: 1, type: 'action', id, payload: { key, repeat: false } });

  function withVideo(win: FakeWindow, video: Partial<HTMLVideoElement> | null) {
    (win as { document: unknown }).document = {
      querySelector: (selector: string) => (selector === 'video' ? video : null),
      querySelectorAll: (selector: string) => (selector === 'video' && video !== null ? [video] : []),
      addEventListener: () => {},
      removeEventListener: () => {},
    };
    return win;
  }

  it('usługa bez drivera: `pauseResult` z tym samym `id`, wideo zatrzymane', () => {
    const video = { paused: false, currentTime: 12.5, readyState: 4, pause: vi.fn(() => void ((video as { paused: boolean }).paused = true)) };
    const win = withVideo(fakeWindow(), video as unknown as HTMLVideoElement);
    const binding = attach(win);
    const runtime = start({ ...config, service: 'browserhost-sample' }, win)!;

    expect(runtime.deliver(deliver('pause', 'p-1'))).toBe('handled');

    expect(video.pause).toHaveBeenCalledTimes(1);
    expect(parsed(binding)[1]).toEqual({ v: 1, type: 'pauseResult', id: 'p-1', payload: { paused: true, position: 12.5 } });
  });

  it('wyjątek `<video>`: `error` bez `pauseResult`', () => {
    const video = {
      paused: false,
      currentTime: 1,
      readyState: 4,
      pause: () => {
        throw new Error('video');
      },
    };
    const win = withVideo(fakeWindow(), video as unknown as HTMLVideoElement);
    const binding = attach(win);
    const runtime = start(config, win, { netflix: { onAction: () => 'none', onBack: () => true, recognizeScreen: () => null, onScreen: () => {}, passesRawKeys: () => false } })!;

    expect(runtime.deliver(deliver('pause', 'p-1'))).toBe('error');

    expect(parsed(binding).map((message) => message.type)).toEqual(['hello']);
  });

  it('`onPause` runs with the driver API before the video stops, and `pauseResult` follows', () => {
    const order: string[] = [];
    const video = { paused: false, currentTime: 3, readyState: 4, pause: vi.fn(() => void (order.push('video'), ((video as { paused: boolean }).paused = true))) };
    const win = withVideo(fakeWindow(), video as unknown as HTMLVideoElement);
    const binding = attach(win);
    const onPause = vi.fn<NonNullable<ServiceDriver['onPause']>>(() => void order.push('driver'));
    const runtime = start(config, win, {
      netflix: { onAction: () => 'none', onBack: () => true, recognizeScreen: () => null, onScreen: () => {}, holdsPause: () => true, passesRawKeys: () => false, onPause },
    })!;

    expect(runtime.deliver(deliver('pause', 'p-1'))).toBe('handled');

    expect(order).toEqual(['driver', 'video']);
    expect(onPause.mock.calls[0]![0].document).toBe(win.document);
    expect(parsed(binding)[1]).toEqual({ v: 1, type: 'pauseResult', id: 'p-1', payload: { paused: true, position: 3 } });
  });

  it('an `onPause` exception does not block `pauseResult`: the video still stops', () => {
    const video = { paused: false, currentTime: 3, readyState: 4, pause: vi.fn(() => void ((video as { paused: boolean }).paused = true)) };
    const win = withVideo(fakeWindow(), video as unknown as HTMLVideoElement);
    const binding = attach(win);
    const onPause = () => {
      throw new TypeError('driver');
    };
    const runtime = start(config, win, {
      netflix: { onAction: () => 'none', onBack: () => true, recognizeScreen: () => null, onScreen: () => {}, holdsPause: () => true, passesRawKeys: () => false, onPause },
    })!;

    expect(runtime.deliver(deliver('pause', 'p-1'))).toBe('handled');

    expect(video.pause).toHaveBeenCalledTimes(1);
    expect(parsed(binding)[1]).toEqual({ v: 1, type: 'pauseResult', id: 'p-1', payload: { paused: true, position: 3 } });
    expect(win.info).toEqual(['[MediaStation] onPause: TypeError']);
  });

  it('`resume`: `play()`, bez odpowiedzi; bez `<video>` nic', () => {
    const video = { play: vi.fn(async () => {}) };
    const win = withVideo(fakeWindow(), video as unknown as HTMLVideoElement);
    const binding = attach(win);
    const runtime = start(config, win)!;

    expect(runtime.deliver(deliver('resume', 'r-1'))).toBe('handled');
    expect(video.play).toHaveBeenCalledTimes(1);
    expect(parsed(binding).map((message) => message.type)).toEqual(['hello']);

    const empty = withVideo(fakeWindow(), null);
    const noVideo = start(config, empty)!;
    expect(noVideo.deliver(deliver('resume', 'r-1'))).toBe('handled');
  });

  it('OK kończy trzymanie przed driverem, a inny klawisz nie', () => {
    const order: string[] = [];
    const win = withVideo(fakeWindow(), null);
    const removed: string[] = [];
    (win.document as unknown as { removeEventListener: (type: string) => void }).removeEventListener = (type) => {
      removed.push(type);
      order.push('release');
    };
    const runtime = start(config, win, {
      netflix: {
        onAction: (key) => (order.push(`driver ${key}`), 'none'),
        onBack: () => true,
        recognizeScreen: () => null,
        onScreen: () => {},
        holdsPause: () => true,
        passesRawKeys: () => false,
      },
    })!;
    runtime.deliver(deliver('pause', 'p-1'));

    runtime.deliver(action('a-1', 'left'));
    expect(removed).toEqual([]);

    runtime.deliver(action('a-2', 'ok'));

    expect(order).toEqual(['driver left', 'release', 'release', 'driver ok']);
  });
});

describe('PageRuntime: `prepareClose`', () => {
  const MARK = 'ms-close-ready';
  const deliverClose = (id: string) => JSON.stringify({ v: 1, type: 'prepareClose', id, payload: null });
  const driver = (closePath?: ServiceDriver['closePath'], recognize: ServiceDriver['recognizeScreen'] = () => ({ name: 'browse', root: true })): ServiceDriver => ({
    onAction: () => 'none',
    onBack: () => true,
    recognizeScreen: recognize,
    onScreen: () => {},
    passesRawKeys: () => false,
    ...(closePath === undefined ? {} : { closePath }),
  });
  /** Dwa okna tej samej karty: każde `start` to osobny dokument ze wspólnym `sessionStorage`. */
  function tab() {
    const items = new Map<string, string>();
    const storage = {
      getItem: (key: string) => items.get(key) ?? null,
      setItem: (key: string, value: string) => void items.set(key, value),
    };
    return { items, open: () => Object.assign(fakeWindow(), { sessionStorage: storage }) };
  }

  it('usługa bez drivera: `closeReady` od razu, bez przejścia', () => {
    const page = tab();
    const win = page.open();
    const binding = attach(win);
    const runtime = start({ ...config, service: 'browserhost-sample' }, win)!;

    expect(runtime.deliver(deliverClose('c-1'))).toBe('handled');

    expect(parsed(binding)[1]).toEqual({ v: 1, type: 'closeReady', id: 'c-1', payload: null });
    expect(win.assigned).toEqual([]);
    expect(page.items.size).toBe(0);
  });

  it.each([
    ['driver bez `closePath`', undefined],
    ['`closePath` daje `null`', () => null],
  ])('%s: `closeReady` od razu z tego dokumentu', (_name, closePath) => {
    const page = tab();
    const win = page.open();
    const binding = attach(win);
    const runtime = start(config, win, { netflix: driver(closePath) })!;

    expect(runtime.deliver(deliverClose('c-1'))).toBe('handled');

    expect(parsed(binding).at(-1)).toEqual({ v: 1, type: 'closeReady', id: 'c-1', payload: null });
    expect(win.assigned).toEqual([]);
    expect(page.items.size).toBe(0);
  });

  it('wyjątek `closePath`: `error` bez `closeReady` i bez przejścia', () => {
    const win = tab().open();
    const binding = attach(win);
    const runtime = start(config, win, {
      netflix: driver(() => {
        throw new Error('driver');
      }),
    })!;

    expect(runtime.deliver(deliverClose('c-1'))).toBe('error');

    expect(parsed(binding).map((message) => message.type)).toEqual(['hello']);
    expect(win.assigned).toEqual([]);
  });

  it('`closePath` dostaje dokument i adres okna', () => {
    const win = tab().open();
    attach(win);
    const closePath = vi.fn<NonNullable<ServiceDriver['closePath']>>(() => null);
    const runtime = start(config, win, { netflix: driver(closePath) })!;

    runtime.deliver(deliverClose('c-1'));

    expect(closePath.mock.calls[0]![0].document).toBe(win.document);
    expect(closePath.mock.calls[0]![0].location).toBe(win.location);
  });

  it('przejście: znacznik przed `assign`, a stary dokument nic nie wysyła', () => {
    const page = tab();
    const win = page.open();
    const binding = attach(win);
    const seenAtAssign: unknown[] = [];
    win.location.assign = (path: string) => void seenAtAssign.push(path, page.items.get(MARK));
    const runtime = start(config, win, { netflix: driver(() => '/browse', () => null) })!;

    expect(runtime.deliver(deliverClose('c-1'))).toBe('handled');
    vi.advanceTimersByTime(5_000);

    expect(seenAtAssign).toEqual(['/browse', JSON.stringify({ id: 'c-1' })]);
    expect(parsed(binding).map((message) => message.type)).toEqual(['hello']);
  });

  it('nowy dokument: pierwszy `screen`, po nim `closeReady` raz; następny dokument już nie', () => {
    const page = tab();
    const first = start(config, page.open(), { netflix: driver(() => '/browse', () => null) })!;
    first.deliver(deliverClose('c-1'));

    const second = page.open();
    const secondBinding = attach(second);
    start(config, second, { netflix: driver() });

    expect(parsed(secondBinding).map((message) => message.type)).toEqual(['hello']);
    vi.advanceTimersByTime(100);
    expect(parsed(secondBinding).slice(1)).toEqual([
      { v: 1, type: 'screen', id: null, payload: { name: 'browse', root: true } },
      { v: 1, type: 'closeReady', id: 'c-1', payload: null },
    ]);

    const third = page.open();
    const thirdBinding = attach(third);
    start(config, third, { netflix: driver() });
    vi.advanceTimersByTime(100);
    expect(parsed(thirdBinding).map((message) => message.type)).toEqual(['hello', 'screen']);
  });

  it('znacznik czytany przed `hello`, więc dokument bez `screen` też go zużywa', () => {
    const page = tab();
    page.items.set(MARK, JSON.stringify({ id: 'c-1' }));
    const win = page.open();
    const seen: Array<{ type: unknown; mark: unknown }> = [];
    win[config.binding] = (json: string) => void seen.push({ type: (JSON.parse(json) as { type: unknown }).type, mark: page.items.get(MARK) });

    start(config, win, { netflix: driver(undefined, () => null) });
    vi.advanceTimersByTime(500);

    expect(seen).toEqual([{ type: 'hello', mark: 'null' }]);
  });

  it.each(['{nie json', 'null', '[]', '7', JSON.stringify({ id: 1 })])('zły znacznik %s: nowy dokument nie odpowiada', (raw) => {
    const page = tab();
    page.items.set(MARK, raw);
    const win = page.open();
    const binding = attach(win);

    start(config, win, { netflix: driver() });
    vi.advanceTimersByTime(100);

    expect(parsed(binding).map((message) => message.type)).toEqual(['hello', 'screen']);
  });

  it('`setItem` rzuca: przejście i tak, bez odpowiedzi', () => {
    const win = Object.assign(fakeWindow(), {
      sessionStorage: {
        getItem: () => null,
        setItem: () => {
          throw new Error('QuotaExceededError');
        },
      },
    });
    const binding = attach(win);
    const runtime = start(config, win, { netflix: driver(() => '/browse', () => null) })!;

    expect(runtime.deliver(deliverClose('c-1'))).toBe('handled');

    expect(win.assigned).toEqual(['/browse']);
    expect(parsed(binding).map((message) => message.type)).toEqual(['hello']);
  });

  it('powrót z bfcache nie odpowiada drugi raz', () => {
    const page = tab();
    page.items.set(MARK, JSON.stringify({ id: 'c-1' }));
    const win = page.open();
    const binding = attach(win);
    start(config, win, { netflix: driver() });
    vi.advanceTimersByTime(100);

    win.pageshow[0]!({ persisted: true });
    vi.advanceTimersByTime(100);

    expect(parsed(binding).filter((message) => message.type === 'closeReady')).toHaveLength(1);
  });
});

describe('PageRuntime: `textFocus` i `osk`', () => {
  const FIELD = { localName: 'input', type: 'text' };
  const BROWSE = { name: 'browse', root: true } as const;

  function driver(overrides: Partial<ServiceDriver> = {}): ServiceDriver {
    return { onAction: () => 'none', onBack: () => true, recognizeScreen: () => BROWSE, onScreen: () => {}, passesRawKeys: () => false, ...overrides };
  }

  const fire = (win: FakeWindow, type: string, event: object) => {
    for (const entry of win.listening) if (entry.type === type) entry.listener(event);
  };
  const focusIn = (win: FakeWindow) => fire(win, 'focusin', { target: FIELD });
  const focusOut = (win: FakeWindow) => fire(win, 'focusout', { target: FIELD, relatedTarget: null });
  const facts = (binding: ReturnType<typeof attach>) => parsed(binding).filter((message) => message.type === 'textFocus');
  const osk = (id: string, payload: unknown) => JSON.stringify({ v: 1, type: 'osk', id, payload });
  const action = (id: string, key = 'up') => JSON.stringify({ v: 1, type: 'action', id, payload: { key, repeat: false } });

  /** Element z prawdziwie zapamiętywanym stylem inline; to okno nie ma DOM. */
  function fakeElement(extra: object = {}): HTMLElement {
    const values = new Map<string, string>();
    const style = {
      getPropertyValue: (name: string) => values.get(name) ?? '',
      getPropertyPriority: () => '',
      setProperty: (name: string, value: string) => values.set(name, value),
      removeProperty: (name: string) => values.delete(name),
    };
    return { ...extra, isConnected: true, scrollIntoView: () => {}, style } as unknown as HTMLElement;
  }

  /** Okno z polem z fokusem; `getComputedStyle` z promieniem, bo silnik czyta go przy rysowaniu. */
  function windowWithField() {
    const win = fakeWindow();
    const field = fakeElement(FIELD);
    win.getComputedStyle = () => ({ borderRadius: '4px' }) as CSSStyleDeclaration;
    (win.document as unknown as { activeElement: unknown }).activeElement = field;
    return { win, field };
  }

  const caret = (element: HTMLElement) => element.style.getPropertyValue('caret-color');
  const shadow = (element: HTMLElement) => element.style.getPropertyValue('box-shadow');

  it('`back` przy otwartej OSK: styl schodzi, `focus.set` w `onBack` rysuje, bez `onOskClosed`', () => {
    const { win, field } = windowWithField();
    const ring = fakeElement();
    const onOskClosed = vi.fn();
    const onBack = vi.fn<ServiceDriver['onBack']>(({ focus }) => {
      focus.set(ring);
      return true;
    });
    const runtime = start(config, win, { netflix: driver({ onBack, onOskClosed }) })!;
    runtime.deliver(osk('a', { active: true }));
    expect(caret(field)).not.toBe('');

    expect(runtime.deliver(JSON.stringify({ v: 1, type: 'back', id: 'b', payload: null }))).toBe('handled');

    expect(onBack).toHaveBeenCalledTimes(1);
    expect(caret(field)).toBe('');
    expect(shadow(field)).toBe('');
    expect(shadow(ring)).not.toBe('');
    expect(onOskClosed).not.toHaveBeenCalled();
  });

  it('`pagehide` i `pageshow` z `persisted` przy otwartej OSK: styl zszedł, a ring da się postawić', () => {
    const { win, field } = windowWithField();
    const ring = fakeElement();
    const onOskClosed = vi.fn();
    const onScreen = vi.fn<ServiceDriver['onScreen']>();
    const runtime = start(config, win, { netflix: driver({ onScreen, onOskClosed }) })!;
    vi.advanceTimersByTime(100);
    const { focus } = onScreen.mock.calls[0]![1];
    runtime.deliver(osk('a', { active: true }));
    expect(caret(field)).not.toBe('');

    fire(win, 'pagehide', {});
    fire(win, 'pageshow', { persisted: true });

    expect(caret(field)).toBe('');
    expect(shadow(field)).toBe('');
    focus.set(ring);
    expect(focus.current()).toBe(ring);
    expect(shadow(ring)).not.toBe('');
    expect(onOskClosed).not.toHaveBeenCalled();
  });

  it('usługa bez drivera: `textFocus` od razu po `hello`, w kopercie z `id: null` i samym `active`', () => {
    const win = fakeWindow();
    const binding = attach(win);
    start({ ...config, service: 'browserhost-sample' }, win);

    focusIn(win);
    focusOut(win);

    expect(parsed(binding).map((message) => message.type)).toEqual(['hello', 'textFocus', 'textFocus']);
    expect(facts(binding)).toEqual([
      { v: 1, type: 'textFocus', id: null, payload: { active: true } },
      { v: 1, type: 'textFocus', id: null, payload: { active: false } },
    ]);
  });

  it('usługa z driverem: wstrzymane do pierwszego `screen`, a `true` idzie po nim', () => {
    const win = fakeWindow();
    const binding = attach(win);
    start(config, win, { netflix: driver() });

    focusIn(win);
    expect(facts(binding)).toEqual([]);

    vi.advanceTimersByTime(100);
    expect(parsed(binding).map((message) => message.type)).toEqual(['hello', 'screen', 'textFocus']);
  });

  it('`blur` z `onScreen` jest przed decyzją: nie idzie nic', () => {
    const win = fakeWindow();
    const binding = attach(win);
    start(config, win, { netflix: driver({ onScreen: () => focusOut(win) }) });

    focusIn(win);
    vi.advanceTimersByTime(100);

    expect(facts(binding)).toEqual([]);
  });

  it('rzucające `onScreen` nie trzyma faktu', () => {
    const win = fakeWindow();
    const binding = attach(win);
    const onScreen = () => {
      throw new Error('driver');
    };
    start(config, win, { netflix: driver({ onScreen }) });

    focusIn(win);
    vi.advanceTimersByTime(100);

    expect(facts(binding).map((message) => message.payload)).toEqual([{ active: true }]);
  });

  it('bez rozpoznania: `true` po fallbacku `error`', () => {
    const win = fakeWindow();
    const binding = attach(win);
    start(config, win, { netflix: driver({ recognizeScreen: () => null }) });

    focusIn(win);
    vi.advanceTimersByTime(100);
    expect(facts(binding)).toEqual([]);

    vi.advanceTimersByTime(10_000);
    expect(parsed(binding).map((message) => message.type)).toEqual(['hello', 'screen', 'textFocus']);
  });

  it('bfcache: `pagehide` nic nie wysyła, a `pageshow` daje `hello`, ekran i `true` jeszcze raz', () => {
    const win = fakeWindow();
    const binding = attach(win);
    start(config, win, { netflix: driver() });
    vi.advanceTimersByTime(100);
    focusIn(win);
    binding.mockClear();

    fire(win, 'pagehide', {});
    expect(binding).not.toHaveBeenCalled();

    fire(win, 'pageshow', { persisted: true });
    expect(parsed(binding).map((message) => message.type)).toEqual(['hello', 'screen', 'textFocus']);
    expect(facts(binding)[0]!.payload).toEqual({ active: true });
  });

  it('bfcache w usłudze bez drivera: `hello`, potem `true`', () => {
    const win = fakeWindow();
    const binding = attach(win);
    start({ ...config, service: 'browserhost-sample' }, win);
    focusIn(win);
    binding.mockClear();

    fire(win, 'pagehide', {});
    fire(win, 'pageshow', { persisted: true });

    expect(parsed(binding).map((message) => message.type)).toEqual(['hello', 'textFocus']);
  });

  it('`pageshow` bez `persisted` nic nie powtarza', () => {
    const win = fakeWindow();
    const binding = attach(win);
    start({ ...config, service: 'browserhost-sample' }, win);
    focusIn(win);
    binding.mockClear();

    fire(win, 'pagehide', {});
    fire(win, 'pageshow', { persisted: false });

    expect(binding).not.toHaveBeenCalled();
  });

  it.each([
    ['bez `active`', {}],
    ['null', null],
    ['`active` null', { active: null }],
    ['nie bool', { active: 'true' }],
    ['liczba', { active: 1 }],
    ['napis', 'x'],
  ])('zły `osk`: %s to `error` bez zmiany stanu', (_name, payload) => {
    const onOskClosed = vi.fn();
    const runtime = start(config, windowWithField().win, { netflix: driver({ onOskClosed }) })!;

    expect(runtime.deliver(osk('a', { active: true }))).toBe('handled');
    expect(runtime.deliver(osk('b', payload))).toBe('error');
    expect(onOskClosed).not.toHaveBeenCalled();
    expect(runtime.deliver(osk('c', { active: false }))).toBe('handled');
    expect(onOskClosed).toHaveBeenCalledTimes(1);
  });

  it('powtórzenie: drugi komunikat nic nie zmienia, a driver nie dostaje wywołania', () => {
    const onOskClosed = vi.fn();
    const runtime = start(config, windowWithField().win, { netflix: driver({ onOskClosed }) })!;

    expect(runtime.deliver(osk('a', { active: false }))).toBe('handled');
    expect(onOskClosed).not.toHaveBeenCalled();

    expect(runtime.deliver(osk('b', { active: true }))).toBe('handled');
    expect(runtime.deliver(osk('c', { active: true }))).toBe('handled');
    expect(runtime.deliver(osk('d', { active: false }))).toBe('handled');
    expect(runtime.deliver(osk('e', { active: false }))).toBe('handled');
    expect(onOskClosed).toHaveBeenCalledTimes(1);
  });

  it('`osk` nic nie wysyła', () => {
    const win = fakeWindow();
    const binding = attach(win);
    const runtime = start({ ...config, service: 'browserhost-sample' }, win)!;
    binding.mockClear();

    runtime.deliver(osk('a', { active: true }));
    runtime.deliver(osk('b', { active: false }));

    expect(binding).not.toHaveBeenCalled();
  });

  it('driver dostaje przy zamknięciu to samo API, a ring działa już w `onOskClosed`', () => {
    const element = fakeElement();
    const onOskClosed = vi.fn<NonNullable<ServiceDriver['onOskClosed']>>(({ focus }) => focus.set(element));
    const { win } = windowWithField();
    const runtime = start(config, win, { netflix: driver({ onOskClosed }) })!;

    runtime.deliver(osk('a', { active: true }));
    expect(runtime.deliver(osk('b', { active: false }))).toBe('handled');

    expect(onOskClosed.mock.calls[0]![0].document).toBe(win.document);
    expect(shadow(element)).not.toBe('');
  });

  it('wyjątek `onOskClosed`: wynik `error`, OSK zamknięta, a powtórka nie woła drivera drugi raz', () => {
    const onOskClosed = vi.fn(() => {
      throw new Error('driver');
    });
    const runtime = start(config, windowWithField().win, { netflix: driver({ onOskClosed }) })!;

    runtime.deliver(osk('a', { active: true }));
    expect(runtime.deliver(osk('b', { active: false }))).toBe('error');
    expect(runtime.deliver(osk('c', { active: false }))).toBe('handled');
    expect(onOskClosed).toHaveBeenCalledTimes(1);
  });

  it('driver bez `onOskClosed` i usługa bez drivera: zamknięcie to `handled`', () => {
    const withDriver = start(config, fakeWindow(), { netflix: driver() })!;
    const without = start({ ...config, service: 'browserhost-sample' }, fakeWindow())!;

    for (const runtime of [withDriver, without]) {
      expect(runtime.deliver(osk('a', { active: true }))).toBe('handled');
      expect(runtime.deliver(osk('b', { active: false }))).toBe('handled');
    }
  });

  it('zgubione `osk{false}`: `action` zamyka bez `onOskClosed` i idzie do drivera', () => {
    const onOskClosed = vi.fn();
    const onAction = vi.fn();
    const runtime = start(config, fakeWindow(), { netflix: driver({ onOskClosed, onAction }) })!;
    runtime.deliver(osk('a', { active: true }));

    expect(runtime.deliver(action('b'))).toBe('handled');

    expect(onAction).toHaveBeenCalledTimes(1);
    expect(onOskClosed).not.toHaveBeenCalled();
    // OSK już nie ma, więc spóźnione zamknięcie nic nie robi.
    expect(runtime.deliver(osk('c', { active: false }))).toBe('handled');
    expect(onOskClosed).not.toHaveBeenCalled();
  });

  it('zły `action` przy otwartej OSK nie zamyka jej', () => {
    const onOskClosed = vi.fn();
    const runtime = start(config, windowWithField().win, { netflix: driver({ onOskClosed }) })!;
    runtime.deliver(osk('a', { active: true }));

    expect(runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: 'b', payload: { key: 'x', repeat: false } }))).toBe('error');
    expect(runtime.deliver(osk('c', { active: false }))).toBe('handled');

    expect(onOskClosed).toHaveBeenCalledTimes(1);
  });

  describe('keyboard without a field (ticket 13.13, DW-299)', () => {
    const VISIBLE = { getBoundingClientRect: () => ({ left: 10, right: 110, width: 100 }) };

    /** A driver whose `onScreen` puts the ring on `element` and hands over `api`; a window with no field. */
    function ringed(element: HTMLElement, overrides: Partial<ServiceDriver> = {}, win = fakeWindow()) {
      win.getComputedStyle = () => ({ borderRadius: '4px' }) as CSSStyleDeclaration;
      const onScreen = vi.fn<ServiceDriver['onScreen']>();
      const runtime = start(config, win, { netflix: driver({ onScreen, ...overrides }) })!;
      vi.advanceTimersByTime(100);
      const { focus } = onScreen.mock.calls[0]![1];
      focus.set(element);
      return { win, runtime, focus };
    }

    it('`onOskOpened` runs after the ring is suspended: a `set` inside it draws nothing, and the hook gets the same API', () => {
      const element = fakeElement(VISIBLE);
      const other = fakeElement(VISIBLE);
      const onOskOpened = vi.fn<NonNullable<ServiceDriver['onOskOpened']>>(({ focus }) => focus.set(other));
      const { win, runtime } = ringed(element, { onOskOpened });

      expect(runtime.deliver(osk('a', { active: true }))).toBe('handled');

      expect(onOskOpened).toHaveBeenCalledTimes(1);
      expect(onOskOpened.mock.calls[0]![0].document).toBe(win.document);
      expect(shadow(element)).toBe('');
      expect(shadow(other)).toBe('');
    });

    it('a field already in `activeElement`: `onOskOpened` is not called', () => {
      const { win } = windowWithField();
      const onOskOpened = vi.fn();
      const runtime = start(config, win, { netflix: driver({ onOskOpened }) })!;

      runtime.deliver(osk('a', { active: true }));

      expect(onOskOpened).not.toHaveBeenCalled();
    });

    it('a repeated `osk{true}` and a service with no driver do not call the hook a second time', () => {
      const onOskOpened = vi.fn();
      const runtime = start(config, fakeWindow(), { netflix: driver({ onOskOpened }) })!;
      const bare = start({ ...config, service: 'browserhost-sample' }, fakeWindow())!;

      runtime.deliver(osk('a', { active: true }));
      runtime.deliver(osk('b', { active: true }));
      expect(bare.deliver(osk('c', { active: true }))).toBe('handled');

      expect(onOskOpened).toHaveBeenCalledTimes(1);
    });

    it('an `onOskOpened` exception: `handled`, and a close with no field restores the ring, with no `onOskClosed`', () => {
      const element = fakeElement(VISIBLE);
      const onOskClosed = vi.fn();
      const onOskOpened = vi.fn(() => {
        throw new Error('driver');
      });
      const { runtime } = ringed(element, { onOskOpened, onOskClosed });

      expect(runtime.deliver(osk('a', { active: true }))).toBe('handled');
      expect(shadow(element)).toBe('');
      expect(runtime.deliver(osk('b', { active: false }))).toBe('handled');

      expect(shadow(element)).not.toBe('');
      expect(onOskClosed).not.toHaveBeenCalled();
    });

    it('close with no field: the same element and variant, no `scrollIntoView`, no `onOskClosed`', () => {
      const scroll = vi.fn();
      const element = fakeElement({ ...VISIBLE, scrollIntoView: scroll });
      const onOskClosed = vi.fn();
      const { runtime, focus } = ringed(element, { onOskClosed });
      focus.set(element, undefined, 'inset');
      const ring = shadow(element);
      scroll.mockClear();

      runtime.deliver(osk('a', { active: true }));
      expect(shadow(element)).toBe('');
      runtime.deliver(osk('b', { active: false }));

      expect(shadow(element)).toBe(ring);
      expect(ring).toContain('inset');
      expect(focus.current()).toBe(element);
      expect(scroll).not.toHaveBeenCalled();
      expect(onOskClosed).not.toHaveBeenCalled();
    });

    it('close with a field: `onOskClosed`, and the ring does not return by itself', () => {
      const element = fakeElement(VISIBLE);
      const onOskClosed = vi.fn();
      const { win, runtime, focus } = ringed(element, { onOskClosed });
      (win.document as unknown as { activeElement: unknown }).activeElement = fakeElement(FIELD);
      runtime.deliver(osk('a', { active: true }));

      runtime.deliver(osk('b', { active: false }));

      expect(onOskClosed).toHaveBeenCalledTimes(1);
      expect(focus.current()).toBeNull();
    });

    it('an `action` with no field: the ring returns before the driver, which sees it in `focus.current()`', () => {
      const element = fakeElement(VISIBLE);
      let seen: HTMLElement | null = null;
      const onAction = vi.fn<ServiceDriver['onAction']>((_key, { focus }) => {
        seen = focus.current();
        return 'none';
      });
      const { runtime } = ringed(element, { onAction });
      runtime.deliver(osk('a', { active: true }));

      runtime.deliver(action('b'));

      expect(seen).toBe(element);
    });

    it('a `back` with no field restores the ring before the driver, and a `pagehide` with the keyboard open does the same', () => {
      const element = fakeElement(VISIBLE);
      let seen: HTMLElement | null = null;
      const onBack = vi.fn<ServiceDriver['onBack']>(({ focus }) => {
        seen = focus.current();
        return true;
      });
      const { win, runtime } = ringed(element, { onBack });
      runtime.deliver(osk('a', { active: true }));
      expect(shadow(element)).toBe('');

      runtime.deliver(JSON.stringify({ v: 1, type: 'back', id: 'b', payload: null }));
      expect(seen).toBe(element);

      runtime.deliver(osk('c', { active: true }));
      expect(shadow(element)).toBe('');
      fire(win, 'pagehide', {});

      expect(shadow(element)).not.toBe('');
    });

    it.each(['action', 'back', 'pagehide'])('lost close of a keyboard with a field (%s): the ring stays off and `onOskClosed` stays silent', (lost) => {
      const element = fakeElement(VISIBLE);
      const onOskClosed = vi.fn();
      const field = windowWithField();
      const { runtime, focus } = ringed(element, { onOskClosed }, field.win);
      runtime.deliver(osk('a', { active: true }));
      expect(caret(field.field)).not.toBe('');

      if (lost === 'action') runtime.deliver(action('b'));
      else if (lost === 'back') runtime.deliver(JSON.stringify({ v: 1, type: 'back', id: 'b', payload: null }));
      else fire(field.win, 'pagehide', {});

      expect(focus.current()).toBeNull();
      expect(shadow(element)).toBe('');
      expect(onOskClosed).not.toHaveBeenCalled();
    });

    it('two episodes: a keyboard with a field and then one without: the second close restores the ring and skips `onOskClosed`', () => {
      const element = fakeElement(VISIBLE);
      const onOskClosed = vi.fn();
      const { win, runtime, focus } = ringed(element, { onOskClosed });
      const field = fakeElement(FIELD);
      (win.document as unknown as { activeElement: unknown }).activeElement = field;

      runtime.deliver(osk('a', { active: true }));
      runtime.deliver(osk('b', { active: false }));
      expect(onOskClosed).toHaveBeenCalledTimes(1);
      expect(focus.current()).toBeNull();

      (win.document as unknown as { activeElement: unknown }).activeElement = null;
      focus.set(element);
      runtime.deliver(osk('c', { active: true }));
      runtime.deliver(osk('d', { active: false }));

      expect(onOskClosed).toHaveBeenCalledTimes(1);
      expect(focus.current()).toBe(element);
    });
  });
});

describe('PageRuntime: surowe klawisze i kursor', () => {
  const KEY_EVENTS = ['keydown', 'keypress', 'keyup'];
  const POINTER_EVENTS = ['mousemove', 'mousedown', 'wheel'];
  const listening = (win: FakeWindow, types: string[]) => win.listening.filter(({ type }) => types.includes(type)).map(({ type }) => type);
  const driver = (passesRawKeys: ServiceDriver['passesRawKeys'] = () => false): ServiceDriver => ({ onAction: () => 'none', onBack: () => true, recognizeScreen: () => null, onScreen: () => {}, passesRawKeys });

  class FakeSheet {
    static instances: FakeSheet[] = [];
    disabled = false;
    css = '';

    constructor() {
      FakeSheet.instances.push(this);
    }

    replaceSync(css: string) {
      this.css = css;
    }
  }

  function withSheets(win: FakeWindow): FakeWindow {
    FakeSheet.instances = [];
    (win as { CSSStyleSheet: unknown }).CSSStyleSheet = FakeSheet;
    win.document.adoptedStyleSheets = [];
    return win;
  }

  /** Whether the constructed sheet with this rule is adopted by the document and not disabled. */
  const sheetOn = (win: FakeWindow, rule: string): boolean =>
    FakeSheet.instances.some((sheet) => sheet.css.includes(rule) && win.document.adoptedStyleSheets.includes(sheet as unknown as CSSStyleSheet) && !sheet.disabled);
  const cursorHidden = (win: FakeWindow) => sheetOn(win, 'cursor: none');
  const hoverHeld = (win: FakeWindow) => sheetOn(win, 'pointer-events: none');
  const moveBy = (win: FakeWindow, screenX: number) => win.listening.find(({ type }) => type === 'mousemove')!.listener({ screenX, screenY: 0 });
  const oskMessage = (id: string, active: boolean) => JSON.stringify({ v: 1, type: 'osk', id, payload: { active } });

  it('usługa z driverem połyka klawisze w capture i pyta driver o bieżący ekran', () => {
    const win = fakeWindow();
    const passesRawKeys = vi.fn<ServiceDriver['passesRawKeys']>(() => false);
    start(config, win, { netflix: driver(passesRawKeys) });

    expect(listening(win, KEY_EVENTS)).toEqual(KEY_EVENTS);
    const handler = win.listening.find(({ type }) => type === 'keydown')!;
    expect(handler.options).toBe(true);
    const preventDefault = vi.fn();
    handler.listener({ key: 'ArrowDown', target: null, preventDefault, stopImmediatePropagation: () => {} });

    expect(preventDefault).toHaveBeenCalledTimes(1);
    expect(passesRawKeys).toHaveBeenCalledExactlyOnceWith({ document: win.document, location: win.location });
  });

  it('usługa bez drivera: klawisze bez nasłuchu', () => {
    const win = fakeWindow();
    start({ ...config, service: 'browserhost-sample' }, win, { netflix: driver() });

    expect(listening(win, KEY_EVENTS)).toEqual([]);
  });

  it.each([
    ['z driverem', 'netflix'],
    ['bez drivera', 'browserhost-sample'],
  ])('pointer blocked %s: kursor schowany', (_name, service) => {
    const win = withSheets(fakeWindow());
    start({ ...config, service, pointer: 'blocked' }, win, { netflix: driver() });

    expect(listening(win, POINTER_EVENTS)).toEqual(POINTER_EVENTS);
    expect(win.document.adoptedStyleSheets).toHaveLength(2);
  });

  it('pointer brak w configu: jak blocked', () => {
    const win = withSheets(fakeWindow());
    start(config, win, { netflix: driver() });

    expect(win.document.adoptedStyleSheets).toHaveLength(2);
  });

  it('pointer blocked: the cursor sheet and the hover sheet are on from the start', () => {
    const win = withSheets(fakeWindow());
    start({ ...config, pointer: 'blocked' }, win, { netflix: driver() });

    expect(cursorHidden(win)).toBe(true);
    expect(hoverHeld(win)).toBe(true);
  });

  it('opening the keyboard holds the hover sheet through a move, and the cursor may show (ticket 8.23)', () => {
    const win = withSheets(fakeWindow());
    const runtime = start({ ...config, pointer: 'blocked' }, win, { netflix: driver() })!;
    moveBy(win, 1);

    expect(runtime.deliver(oskMessage('a', true))).toBe('handled');
    moveBy(win, 2);

    expect(cursorHidden(win)).toBe(false);
    expect(hoverHeld(win)).toBe(true);
  });

  it.each(['osk', 'action', 'back', 'pagehide'])('osk{false} (%s) after the open: the cursor is hidden, the hover held off, the first trusted move only sets the reference point', (how) => {
    const win = withSheets(fakeWindow());
    const runtime = start({ ...config, pointer: 'blocked' }, win, { netflix: driver() })!;
    moveBy(win, 1);
    runtime.deliver(oskMessage('a', true));
    moveBy(win, 2);
    expect(cursorHidden(win)).toBe(false);

    if (how === 'osk') runtime.deliver(oskMessage('b', false));
    else if (how === 'action') runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: 'b', payload: { key: 'up', repeat: false } }));
    else if (how === 'back') runtime.deliver(JSON.stringify({ v: 1, type: 'back', id: 'b', payload: null }));
    else for (const entry of win.listening) if (entry.type === 'pagehide') entry.listener({});

    expect(cursorHidden(win)).toBe(true);
    expect(hoverHeld(win)).toBe(true);

    moveBy(win, 500);
    expect(cursorHidden(win)).toBe(true);
    expect(hoverHeld(win)).toBe(true);
    moveBy(win, 501);
    expect(cursorHidden(win)).toBe(false);
    expect(hoverHeld(win)).toBe(false);
  });

  it('action and back without an open keyboard leave the sheets alone', () => {
    const win = withSheets(fakeWindow());
    const runtime = start({ ...config, pointer: 'blocked' }, win, { netflix: driver() })!;
    moveBy(win, 1);
    moveBy(win, 2);
    expect(cursorHidden(win)).toBe(false);

    runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: 'a', payload: { key: 'up', repeat: false } }));
    runtime.deliver(JSON.stringify({ v: 1, type: 'back', id: 'b', payload: null }));

    expect(cursorHidden(win)).toBe(false);
    expect(hoverHeld(win)).toBe(false);
  });

  it('pointer allowed: osk{true} and osk{false} create no sheets and are safe', () => {
    const win = withSheets(fakeWindow());
    const runtime = start({ ...config, pointer: 'allowed' }, win, { netflix: driver() })!;

    expect(runtime.deliver(oskMessage('a', true))).toBe('handled');
    expect(runtime.deliver(oskMessage('b', false))).toBe('handled');

    expect(FakeSheet.instances).toEqual([]);
    expect(win.document.adoptedStyleSheets).toEqual([]);
  });

  it('no CSSStyleSheet: osk{true} and osk{false} are safe', () => {
    const win = fakeWindow();
    const runtime = start({ ...config, pointer: 'blocked' }, win, { netflix: driver() })!;

    expect(runtime.deliver(oskMessage('a', true))).toBe('handled');
    expect(runtime.deliver(oskMessage('b', false))).toBe('handled');
  });

  it('pointer allowed: bez arkusza i bez nasłuchu', () => {
    const win = withSheets(fakeWindow());
    start({ ...config, pointer: 'allowed' }, win, { netflix: driver() });

    expect(listening(win, POINTER_EVENTS)).toEqual([]);
    expect(win.document.adoptedStyleSheets).toEqual([]);
  });

  it('brak CSSStyleSheet: runtime i action działają dalej', () => {
    const win = fakeWindow();
    const runtime = start({ ...config, service: 'browserhost-sample' }, win)!;

    expect(runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: 'a', payload: { key: 'up', repeat: false } }))).toBe('handled');
    expect(win.info).toEqual(['[MediaStation] action up']);
  });

  it('iframe: bez nasłuchu klawiszy i wskaźnika', () => {
    const win = withSheets(fakeWindow(false, true));
    start(config, win, { netflix: driver() });

    expect(win.listening).toEqual([]);
  });
});
