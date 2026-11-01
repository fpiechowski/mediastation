import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { PAUSED_RELOAD_GUARD_MS, reloadPaused, takePausedReload, type PausedReloadWindow } from './paused-reload';

const KEY = 'ms-paused-reload';

function fakeWindow(initial?: string) {
  const items = new Map<string, string>(initial === undefined ? [] : [[KEY, initial]]);
  const replaced: string[] = [];
  const assigned: string[] = [];
  const win = {
    sessionStorage: {
      getItem: (key: string) => items.get(key) ?? null,
      setItem: (key: string, value: string) => void items.set(key, value),
    },
    location: { replace: (path: string) => void replaced.push(path), assign: (path: string) => void assigned.push(path) },
  } satisfies PausedReloadWindow & { location: { assign(path: string): void } };
  return { win, replaced, assigned, mark: () => JSON.parse(items.get(KEY) ?? 'null') as unknown, raw: () => items.get(KEY) };
}

const NOW = 1_000_000_000_000;

beforeEach(() => {
  vi.useFakeTimers();
  vi.setSystemTime(NOW);
});
afterEach(() => vi.useRealTimers());

describe('reloadPaused', () => {
  it('zapisuje znacznik przed przejściem i przechodzi na podaną ścieżkę', () => {
    const page = fakeWindow();
    const seenAtReplace: unknown[] = [];
    const win = { ...page.win, location: { replace: (path: string) => void seenAtReplace.push(path, page.mark()) } };

    expect(reloadPaused(win, '/pl/watch/1')).toBe(true);

    expect(seenAtReplace).toEqual(['/pl/watch/1', { path: '/pl/watch/1', at: NOW, pending: true }]);
  });

  it('ten sam adres przed końcem blokady: `false`, bez przejścia i bez przedłużania blokady', () => {
    const page = fakeWindow();
    reloadPaused(page.win, '/watch/1');
    vi.advanceTimersByTime(PAUSED_RELOAD_GUARD_MS - 1);

    expect(reloadPaused(page.win, '/watch/1')).toBe(false);

    expect(page.replaced).toEqual(['/watch/1']);
    expect(page.assigned).toEqual([]);
    expect(page.mark()).toEqual({ path: '/watch/1', at: NOW, pending: true });
  });

  it('ten sam adres po blokadzie: znów jedno przejście', () => {
    const page = fakeWindow();
    reloadPaused(page.win, '/watch/1');
    vi.advanceTimersByTime(PAUSED_RELOAD_GUARD_MS);

    expect(reloadPaused(page.win, '/watch/1')).toBe(true);

    expect(page.replaced).toEqual(['/watch/1', '/watch/1']);
    expect(page.assigned).toEqual([]);
  });

  it('inny adres: przejście mimo blokady poprzedniego', () => {
    const page = fakeWindow();
    reloadPaused(page.win, '/watch/1');

    expect(reloadPaused(page.win, '/watch/2')).toBe(true);

    expect(page.replaced).toEqual(['/watch/1', '/watch/2']);
    expect(page.assigned).toEqual([]);
  });

  it('zapis rzuca: `false` bez przejścia, bo bez znacznika odcinek ruszyłby sam', () => {
    const page = fakeWindow();
    page.win.sessionStorage.setItem = () => {
      throw new Error('QuotaExceededError');
    };

    expect(reloadPaused(page.win, '/watch/1')).toBe(false);

    expect(page.replaced).toEqual([]);
    expect(page.assigned).toEqual([]);
  });

  it('dostęp rzuca, jak na `about:blank`: `false` bez przejścia', () => {
    const replaced: string[] = [];
    const win: PausedReloadWindow = {
      get sessionStorage(): Storage {
        throw new Error('SecurityError');
      },
      location: { replace: (path) => void replaced.push(path) },
    };

    expect(reloadPaused(win, '/watch/1')).toBe(false);

    expect(replaced).toEqual([]);
  });

  it('okno bez `sessionStorage`: `false` bez przejścia', () => {
    const replace = vi.fn();

    expect(reloadPaused({ location: { replace } }, '/watch/1')).toBe(false);

    expect(replace).not.toHaveBeenCalled();
  });
});

describe('takePausedReload', () => {
  it('`pending`: `true` raz, a `path` i `at` zostają dla blokady', () => {
    const page = fakeWindow();
    reloadPaused(page.win, '/watch/1');

    expect(takePausedReload(page.win)).toBe(true);
    expect(page.mark()).toEqual({ path: '/watch/1', at: NOW, pending: false });
    expect(takePausedReload(page.win)).toBe(false);

    expect(reloadPaused(page.win, '/watch/1')).toBe(false);
  });

  it('bez znacznika: `false` i nic nie zapisuje', () => {
    const page = fakeWindow();

    expect(takePausedReload(page.win)).toBe(false);

    expect(page.raw()).toBeUndefined();
  });

  it('zużycie, którego nie da się zapisać: ten dokument i tak stoi, a wyjątek nie wychodzi', () => {
    const page = fakeWindow(JSON.stringify({ path: '/watch/1', at: NOW, pending: true }));
    page.win.sessionStorage.setItem = () => {
      throw new Error('QuotaExceededError');
    };

    expect(takePausedReload(page.win)).toBe(true);
  });

  it('dostęp rzuca albo okno bez `sessionStorage`: `false`', () => {
    const throwing: PausedReloadWindow = {
      get sessionStorage(): Storage {
        throw new Error('SecurityError');
      },
      location: { replace: () => {} },
    };

    expect(takePausedReload(throwing)).toBe(false);
    expect(takePausedReload({ location: { replace: () => {} } })).toBe(false);
  });
});

describe('zły znacznik to brak znacznika', () => {
  it.each([
    ['niepoprawny JSON', '{nie json'],
    ['`null`', 'null'],
    ['tablica', '[]'],
    ['liczba', '7'],
    ['tekst', '"/watch/1"'],
    ['`path` nie tekst', JSON.stringify({ path: 1, at: NOW, pending: true })],
    ['`at` tekst', JSON.stringify({ path: '/watch/1', at: String(NOW), pending: true })],
    ['bez `at`', JSON.stringify({ path: '/watch/1', pending: true })],
    ['`pending` nie prawda ani fałsz', JSON.stringify({ path: '/watch/1', at: NOW, pending: 1 })],
  ])('%s: bez trzymania, a przejście działa', (_name, raw) => {
    const page = fakeWindow(raw);

    expect(takePausedReload(page.win)).toBe(false);
    expect(reloadPaused(page.win, '/watch/1')).toBe(true);

    expect(page.replaced).toEqual(['/watch/1']);
    expect(page.assigned).toEqual([]);
  });
});
