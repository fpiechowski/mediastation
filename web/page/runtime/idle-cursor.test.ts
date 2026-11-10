// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { hideIdleCursor, IDLE_CURSOR_MS, type IdleCursorWindow } from './idle-cursor';

/** Atrapa konstruowanego arkusza: jsdom nie ma `replaceSync` ani `adoptedStyleSheets`. */
class FakeSheet {
  static instances: FakeSheet[] = [];
  disabled = false;
  css = '';

  constructor() {
    FakeSheet.instances.push(this);
  }

  replaceSync(css: string): void {
    this.css = css;
  }
}

type Listener = (event: object) => void;

function fakeWindow() {
  const listeners = new Map<string, Listener>();
  const options = new Map<string, unknown>();
  const win = {
    document: { adoptedStyleSheets: [] as CSSStyleSheet[] },
    CSSStyleSheet: FakeSheet as unknown as new () => CSSStyleSheet,
    addEventListener(type: string, listener: Listener, option?: unknown) {
      listeners.set(type, listener);
      options.set(type, option);
    },
  };
  const sheet = () => FakeSheet.instances.at(-1)!;
  const hidden = () => win.document.adoptedStyleSheets.includes(sheet() as unknown as CSSStyleSheet) && !sheet().disabled;
  const fire = (type: string, event: object = {}) => listeners.get(type)!(event);
  const move = (screenX: number, screenY: number) => fire('mousemove', { screenX, screenY });
  return { win: win as unknown as IdleCursorWindow, raw: win, listeners, options, sheet, hidden, fire, move };
}

beforeEach(() => {
  FakeSheet.instances = [];
  vi.useFakeTimers();
});
afterEach(() => vi.useRealTimers());

describe('hideIdleCursor', () => {
  it('start: ukryty od razu, arkusz chowa kursor na wszystkim, bez nowego węzła', () => {
    const before = document.documentElement.outerHTML;
    const { win, hidden, sheet } = fakeWindow();

    hideIdleCursor(win);

    expect(hidden()).toBe(true);
    expect(sheet().css).toBe('* { cursor: none !important; }');
    expect(document.documentElement.outerHTML).toBe(before);
  });

  it('dopisuje arkusz do cudzych, a ich nie rusza', () => {
    const { win, raw, sheet } = fakeWindow();
    const foreign = {} as CSSStyleSheet;
    raw.document.adoptedStyleSheets = [foreign];

    hideIdleCursor(win);

    expect(raw.document.adoptedStyleSheets).toEqual([foreign, sheet()]);
  });

  it.each([
    ['brak CSSStyleSheet', { CSSStyleSheet: undefined }],
    ['konstruktor rzuca', { CSSStyleSheet: class { constructor() { throw new Error('x'); } } }],
    ['brak replaceSync', { CSSStyleSheet: class {} }],
    ['brak document', { document: undefined }],
  ])('%s: nie rzuca, bez nasłuchu i bez timera', (_name, patch) => {
    const { win, raw, listeners } = fakeWindow();
    Object.assign(raw, patch);

    expect(() => hideIdleCursor(win)).not.toThrow();

    expect(listeners.size).toBe(0);
    expect(vi.getTimerCount()).toBe(0);
  });

  it('nasłuch tylko obserwuje: capture i passive, na mousemove, mousedown, wheel', () => {
    const { win, options } = fakeWindow();

    hideIdleCursor(win);

    expect([...options.keys()]).toEqual(['mousemove', 'mousedown', 'wheel']);
    for (const option of options.values()) expect(option).toEqual({ capture: true, passive: true });
  });

  it('ruch pokazuje kursor, a po IDLE_CURSOR_MS znów go chowa', () => {
    const { win, hidden, move } = fakeWindow();
    hideIdleCursor(win);
    move(10, 10);
    expect(hidden()).toBe(true);

    move(11, 10);
    expect(hidden()).toBe(false);

    vi.advanceTimersByTime(IDLE_CURSOR_MS - 1);
    expect(hidden()).toBe(false);
    vi.advanceTimersByTime(1);
    expect(hidden()).toBe(true);
    expect(IDLE_CURSOR_MS).toBe(3000);
  });

  it('kolejny ruch liczy bezruch od nowa', () => {
    const { win, hidden, move } = fakeWindow();
    hideIdleCursor(win);
    move(0, 0);
    move(1, 0);
    vi.advanceTimersByTime(IDLE_CURSOR_MS - 1);
    move(2, 0);
    vi.advanceTimersByTime(IDLE_CURSOR_MS - 1);

    expect(hidden()).toBe(false);
    expect(vi.getTimerCount()).toBe(1);
  });

  it.each(['mousedown', 'wheel'])('%s pokazuje kursor bez punktu odniesienia', (type) => {
    const { win, hidden, fire } = fakeWindow();
    hideIdleCursor(win);

    fire(type);
    expect(hidden()).toBe(false);

    vi.advanceTimersByTime(IDLE_CURSOR_MS);
    expect(hidden()).toBe(true);
  });

  it('pierwszy mousemove po starcie to punkt odniesienia: bez zmiany i bez timera', () => {
    const { win, hidden, move } = fakeWindow();
    hideIdleCursor(win);

    move(500, 500);

    expect(hidden()).toBe(true);
    expect(vi.getTimerCount()).toBe(0);
  });

  it('sztuczny mousemove z tymi samymi współrzędnymi nie pokazuje kursora', () => {
    const { win, hidden, move } = fakeWindow();
    hideIdleCursor(win);
    move(500, 500);

    move(500, 500);

    expect(hidden()).toBe(true);
    expect(vi.getTimerCount()).toBe(0);
  });

  it('sztuczny mousemove nie startuje licznika bezruchu od nowa', () => {
    const { win, hidden, move } = fakeWindow();
    hideIdleCursor(win);
    move(1, 1);
    move(2, 1);
    vi.advanceTimersByTime(IDLE_CURSOR_MS - 1);

    move(2, 1);
    vi.advanceTimersByTime(1);

    expect(hidden()).toBe(true);
  });

  it.each(['mousedown', 'wheel'])('untrusted %s does not show the cursor', (type) => {
    const { win, hidden, fire } = fakeWindow();
    hideIdleCursor(win);

    fire(type, { isTrusted: false });

    expect(hidden()).toBe(true);
    expect(vi.getTimerCount()).toBe(0);
  });

  it('untrusted mousemove (waking the player controls) neither shows the cursor nor moves the reference point', () => {
    const { win, hidden, fire, move } = fakeWindow();
    hideIdleCursor(win);
    move(10, 10);

    fire('mousemove', { isTrusted: false, screenX: 900, screenY: 500 });
    expect(hidden()).toBe(true);
    expect(vi.getTimerCount()).toBe(0);

    // The next real event at the old place is not movement: the synthetic one did not become the reference point.
    fire('mousemove', { isTrusted: true, screenX: 10, screenY: 10 });
    expect(hidden()).toBe(true);
    fire('mousemove', { isTrusted: true, screenX: 11, screenY: 10 });
    expect(hidden()).toBe(false);
  });

  it('ruch tylko w pionie też się liczy', () => {
    const { win, hidden, move } = fakeWindow();
    hideIdleCursor(win);
    move(5, 5);

    move(5, 6);

    expect(hidden()).toBe(false);
  });

  it('strona nadpisała adoptedStyleSheets: następne ukrycie dokłada arkusz, a nie tworzy nowego', () => {
    const { win, raw, hidden, sheet, fire } = fakeWindow();
    hideIdleCursor(win);
    const foreign = {} as CSSStyleSheet;

    raw.document.adoptedStyleSheets = [foreign];
    expect(hidden()).toBe(false);
    fire('mousedown');
    vi.advanceTimersByTime(IDLE_CURSOR_MS);

    expect(hidden()).toBe(true);
    expect(raw.document.adoptedStyleSheets).toEqual([foreign, sheet()]);
    expect(FakeSheet.instances).toHaveLength(1);
  });

  it('kolejne ukrycia nie dokładają arkusza drugi raz', () => {
    const { win, raw, fire } = fakeWindow();
    hideIdleCursor(win);

    for (let i = 0; i < 3; i++) {
      fire('mousedown');
      vi.advanceTimersByTime(IDLE_CURSOR_MS);
    }

    expect(raw.document.adoptedStyleSheets).toHaveLength(1);
  });

  it('zdarzenia myszy dochodzą do strony: bez preventDefault i bez stopPropagation', () => {
    const { win, fire, move } = fakeWindow();
    hideIdleCursor(win);
    const event = () => ({ screenX: 1, screenY: 2, preventDefault: vi.fn(), stopPropagation: vi.fn(), stopImmediatePropagation: vi.fn() });
    const events = [event(), event(), event()];

    move(0, 0);
    fire('mousemove', events[0]!);
    fire('mousedown', events[1]!);
    fire('wheel', events[2]!);

    for (const one of events) {
      expect(one.preventDefault).not.toHaveBeenCalled();
      expect(one.stopPropagation).not.toHaveBeenCalled();
      expect(one.stopImmediatePropagation).not.toHaveBeenCalled();
    }
  });
});
