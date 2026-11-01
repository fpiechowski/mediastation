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

    expect(runtime.deliver(action('a', { key }))).toBe('handled');
    expect(win.info).toEqual([`[MediaStation] action ${key}`]);
  });

  it.each([[null], [{}], [{ key: 'back' }], [{ key: 1 }], ['up'], [[]], [{ key: 'constructor' }], [{ key: 'toString' }], [{ key: '__proto__' }], [{ key: ['up'] }]])('zły payload %j daje error i brak wpisu', (payload) => {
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

    expect(runtime.deliver(action('a', { key: 'ok' }))).toBe('handled');
    expect(late).toEqual(['[MediaStation] action ok']);
    expect(win.info).toEqual([]);
  });

  it('listener zapisuje wynik deliver w detail', () => {
    const win = fakeWindow();
    start(logConfig, win);
    const detail = { json: action('a', { key: 'up' }), result: null as unknown };

    win.delivers[0]!({ detail });

    expect(detail.result).toBe('handled');
    expect(win.info).toEqual(['[MediaStation] action up']);
  });

  it('listener przekazuje też wynik odrzucenia', () => {
    const win = fakeWindow();
    start(logConfig, win);
    const detail = { json: action('a', { key: 'up' }), result: null as unknown };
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

    expect(runtime.deliver(action('a', { key }))).toBe('handled');

    expect(onAction).toHaveBeenCalledTimes(1);
    expect(onAction.mock.calls[0]![0]).toBe(key);
    expect(win.info).toEqual([]);
  });

  it.each([[null], [{ key: 'back' }], [{ key: 'constructor' }]])('zły payload %j daje error, driver niewywołany', (payload) => {
    const win = fakeWindow();
    const onAction = vi.fn<ServiceDriver['onAction']>();
    const runtime = start(config, win, { netflix: driverWith(onAction) })!;

    expect(runtime.deliver(action('a', payload))).toBe('error');

    expect(onAction).not.toHaveBeenCalled();
  });

  it('wyjątek drivera daje error, a następna akcja działa', () => {
    const win = fakeWindow();
    const onAction = vi.fn<ServiceDriver['onAction']>().mockImplementationOnce(() => {
      throw new Error('driver');
    });
    const runtime = start(config, win, { netflix: driverWith(onAction) })!;

    expect(runtime.deliver(action('a', { key: 'up' }))).toBe('error');
    expect(runtime.deliver(action('b', { key: 'up' }))).toBe('handled');
    expect(onAction).toHaveBeenCalledTimes(2);
    expect(win.info).toEqual([]);
  });

  it.each(['browserhost-sample', 'constructor', 'toString', '__proto__'])('usługa %s bez drivera loguje i daje handled', (service) => {
    const win = fakeWindow();
    const onAction = vi.fn<ServiceDriver['onAction']>();
    const runtime = start({ ...config, service }, win, { netflix: driverWith(onAction) })!;

    expect(runtime.deliver(action('a', { key: 'up' }))).toBe('handled');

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
      }),
    })!;

    expect(reads).toEqual(['document']);
    runtime.deliver(action('a', { key: 'up' }));

    expect(seen).toEqual([document, false]);
    expect(reads).not.toContain('innerWidth');
  });
});

describe('PageRuntime: `trustedKey` w API drivera', () => {
  const pressing = (key: string): ServiceDriver => ({
    onAction: (_key, api) => api.trustedKey(key),
    onBack: () => true,
    recognizeScreen: () => null,
    onScreen: () => {},
    passesRawKeys: () => false,
  });
  const action = JSON.stringify({ v: 1, type: 'action', id: 'a-1', payload: { key: 'ok' } });

  it('jedna koperta z `id: null`, a wartość bez sprawdzania, bo listę trzyma host', () => {
    const win = fakeWindow();
    const binding = attach(win);
    const runtime = start(config, win, { netflix: pressing('Escape') })!;

    expect(runtime.deliver(action)).toBe('handled');

    expect(parsed(binding)).toEqual([hello, { v: 1, type: 'trustedKey', id: null, payload: { key: 'Escape' } }]);
  });

  it('nie używa `this`, więc driver może je wyjąć z API', () => {
    const win = fakeWindow();
    const binding = attach(win);
    const runtime = start(config, win, {
      netflix: {
        ...pressing('Space'),
        onAction: (_key, { trustedKey }) => trustedKey('Space'),
      },
    })!;

    runtime.deliver(action);

    expect(parsed(binding)[1]).toEqual({ v: 1, type: 'trustedKey', id: null, payload: { key: 'Space' } });
  });
});

describe('PageRuntime: handler back', () => {
  const back = (id: string, payload: unknown = null) => JSON.stringify({ v: 1, type: 'back', id, payload });
  const driverWith = (onBack: ServiceDriver['onBack']): ServiceDriver => ({ onAction: () => {}, onBack, recognizeScreen: () => null, onScreen: () => {}, passesRawKeys: () => false });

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
    const holding: ServiceDriver = { onAction: () => {}, onBack: () => true, recognizeScreen: () => null, onScreen: () => {}, passesRawKeys: () => false, holdsPause: () => true };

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
        onAction: (_key, api) => apis.push(api),
        onBack: (api) => {
          apis.push(api);
          return true;
        },
        recognizeScreen: () => null,
        onScreen: () => {},
        passesRawKeys: () => false,
      },
    })!;

    runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: 'a', payload: { key: 'up' } }));
    runtime.deliver(back('b-1'));

    expect(apis[0]).toBe(apis[1]);
  });
});

describe('PageRuntime: handlery `pause` i `resume`', () => {
  const deliver = (type: string, id: string) => JSON.stringify({ v: 1, type, id, payload: null });
  const action = (id: string, key: string) => JSON.stringify({ v: 1, type: 'action', id, payload: { key } });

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
    const runtime = start(config, win, { netflix: { onAction: () => {}, onBack: () => true, recognizeScreen: () => null, onScreen: () => {}, passesRawKeys: () => false } })!;

    expect(runtime.deliver(deliver('pause', 'p-1'))).toBe('error');

    expect(parsed(binding).map((message) => message.type)).toEqual(['hello']);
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
        onAction: (key) => order.push(`driver ${key}`),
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
    onAction: () => {},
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

describe('PageRuntime: surowe klawisze i kursor', () => {
  const KEY_EVENTS = ['keydown', 'keypress', 'keyup'];
  const POINTER_EVENTS = ['mousemove', 'mousedown', 'wheel'];
  const listening = (win: FakeWindow, types: string[]) => win.listening.filter(({ type }) => types.includes(type)).map(({ type }) => type);
  const driver = (passesRawKeys: ServiceDriver['passesRawKeys'] = () => false): ServiceDriver => ({ onAction: () => {}, onBack: () => true, recognizeScreen: () => null, onScreen: () => {}, passesRawKeys });

  class FakeSheet {
    disabled = false;
    replaceSync() {}
  }

  function withSheets(win: FakeWindow): FakeWindow {
    (win as { CSSStyleSheet: unknown }).CSSStyleSheet = FakeSheet;
    win.document.adoptedStyleSheets = [];
    return win;
  }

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
    expect(win.document.adoptedStyleSheets).toHaveLength(1);
  });

  it('pointer brak w configu: jak blocked', () => {
    const win = withSheets(fakeWindow());
    start(config, win, { netflix: driver() });

    expect(win.document.adoptedStyleSheets).toHaveLength(1);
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

    expect(runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: 'a', payload: { key: 'up' } }))).toBe('handled');
    expect(win.info).toEqual(['[MediaStation] action up']);
  });

  it('iframe: bez nasłuchu klawiszy i wskaźnika', () => {
    const win = withSheets(fakeWindow(false, true));
    start(config, win, { netflix: driver() });

    expect(win.listening).toEqual([]);
  });
});
