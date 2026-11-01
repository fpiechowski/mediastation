import { describe, expect, it } from 'vitest';
import { markClose, takeClose, type CloseWindow } from './close';

const KEY = 'ms-close-ready';

function fakeWindow(initial?: string) {
  const items = new Map<string, string>(initial === undefined ? [] : [[KEY, initial]]);
  const win = {
    sessionStorage: {
      getItem: (key: string) => items.get(key) ?? null,
      setItem: (key: string, value: string) => void items.set(key, value),
    },
  } satisfies CloseWindow;
  return { win, raw: () => items.get(KEY) };
}

describe('znacznik zamknięcia', () => {
  it('`id` przechodzi do następnego dokumentu', () => {
    const page = fakeWindow();

    markClose(page.win, 'abc-c20');

    expect(takeClose(page.win)).toBe('abc-c20');
  });

  it('znacznik zużywa pierwszy dokument: następny nic nie dostaje', () => {
    const page = fakeWindow();
    markClose(page.win, 'abc-c20');
    takeClose(page.win);

    expect(takeClose(page.win)).toBeNull();
  });

  it('bez znacznika: `null` i nic nie zapisuje', () => {
    const page = fakeWindow();

    expect(takeClose(page.win)).toBeNull();

    expect(page.raw()).toBeUndefined();
  });

  it('nowszy znacznik zastępuje stary', () => {
    const page = fakeWindow();
    markClose(page.win, 'abc-c20');
    markClose(page.win, 'abc-c30');

    expect(takeClose(page.win)).toBe('abc-c30');
  });

  it.each([
    ['niepoprawny JSON', '{nie json'],
    ['`null`', 'null'],
    ['tablica', '[]'],
    ['liczba', '7'],
    ['tekst', '"abc-c20"'],
    ['`id` nie tekst', JSON.stringify({ id: 20 })],
    ['puste `id`', JSON.stringify({ id: '' })],
    ['bez `id`', JSON.stringify({})],
  ])('%s to brak znacznika', (_name, raw) => {
    expect(takeClose(fakeWindow(raw).win)).toBeNull();
  });

  it('zły znacznik też się zużywa', () => {
    const page = fakeWindow('{nie json');

    takeClose(page.win);

    expect(page.raw()).toBe('null');
  });

  it('`setItem` rzuca: wyjątek nie wychodzi', () => {
    const page = fakeWindow();
    page.win.sessionStorage.setItem = () => {
      throw new Error('QuotaExceededError');
    };

    expect(() => markClose(page.win, 'abc-c20')).not.toThrow();
    expect(takeClose(page.win)).toBeNull();
  });

  it('dostęp rzuca, jak na `about:blank`, albo okno bez `sessionStorage`: brak znacznika i bez wyjątku', () => {
    const throwing: CloseWindow = {
      get sessionStorage(): Storage {
        throw new Error('SecurityError');
      },
    };

    expect(() => markClose(throwing, 'abc-c20')).not.toThrow();
    expect(takeClose(throwing)).toBeNull();
    expect(() => markClose({}, 'abc-c20')).not.toThrow();
    expect(takeClose({})).toBeNull();
  });
});
