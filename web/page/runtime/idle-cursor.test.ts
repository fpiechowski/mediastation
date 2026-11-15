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
  const find = (css: string) => FakeSheet.instances.find((one) => one.css === css)!;
  const sheet = () => find('* { cursor: none !important; }');
  const hoverSheet = () => find(':not(:root) { pointer-events: none !important; }');
  const on = (one: FakeSheet) => win.document.adoptedStyleSheets.includes(one as unknown as CSSStyleSheet) && !one.disabled;
  const hidden = () => on(sheet());
  const held = () => on(hoverSheet());
  const fire = (type: string, event: object = {}) => listeners.get(type)!(event);
  const move = (screenX: number, screenY: number) => fire('mousemove', { screenX, screenY });
  return { win: win as unknown as IdleCursorWindow, raw: win, listeners, options, sheet, hoverSheet, hidden, held, fire, move };
}

beforeEach(() => {
  FakeSheet.instances = [];
  vi.useFakeTimers();
});
afterEach(() => vi.useRealTimers());

describe('hideIdleCursor', () => {
  it('start: ukryty od razu, arkusz chowa kursor na wszystkim, a drugi arkusz gasi najechanie, bez nowego węzła', () => {
    const before = document.documentElement.outerHTML;
    const { win, hidden, held, sheet, hoverSheet } = fakeWindow();

    hideIdleCursor(win);

    expect(hidden()).toBe(true);
    expect(held()).toBe(true);
    expect(sheet().css).toBe('* { cursor: none !important; }');
    expect(hoverSheet().css).toBe(':not(:root) { pointer-events: none !important; }');
    expect(document.documentElement.outerHTML).toBe(before);
  });

  it('dopisuje oba arkusze do cudzych, a ich nie rusza', () => {
    const { win, raw, sheet, hoverSheet } = fakeWindow();
    const foreign = {} as CSSStyleSheet;
    raw.document.adoptedStyleSheets = [foreign];

    hideIdleCursor(win);

    expect(raw.document.adoptedStyleSheets).toEqual([foreign, sheet(), hoverSheet()]);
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

  it('ruch pokazuje kursor i włącza najechanie, a po IDLE_CURSOR_MS znów je chowa i gasi', () => {
    const { win, hidden, held, move } = fakeWindow();
    hideIdleCursor(win);
    move(10, 10);
    expect(hidden()).toBe(true);
    expect(held()).toBe(true);

    move(11, 10);
    expect(hidden()).toBe(false);
    expect(held()).toBe(false);

    vi.advanceTimersByTime(IDLE_CURSOR_MS - 1);
    expect(hidden()).toBe(false);
    expect(held()).toBe(false);
    vi.advanceTimersByTime(1);
    expect(hidden()).toBe(true);
    expect(held()).toBe(true);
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

  it('strona nadpisała adoptedStyleSheets: następne ukrycie dokłada oba arkusze, a nie tworzy nowych', () => {
    const { win, raw, hidden, held, sheet, hoverSheet, fire } = fakeWindow();
    hideIdleCursor(win);
    const foreign = {} as CSSStyleSheet;

    raw.document.adoptedStyleSheets = [foreign];
    expect(hidden()).toBe(false);
    expect(held()).toBe(false);
    fire('mousedown');
    vi.advanceTimersByTime(IDLE_CURSOR_MS);

    expect(hidden()).toBe(true);
    expect(held()).toBe(true);
    expect(raw.document.adoptedStyleSheets).toEqual([foreign, sheet(), hoverSheet()]);
    expect(FakeSheet.instances).toHaveLength(2);
  });

  it('strona nadpisała adoptedStyleSheets przy otwartej OSK: arkusz najechania wraca, a kursor zostaje pokazany', () => {
    const { win, raw, hidden, held, hoverSheet, fire, move } = fakeWindow();
    const idle = hideIdleCursor(win);
    move(1, 1);
    move(2, 1);
    idle.osk(true);
    const foreign = {} as CSSStyleSheet;

    raw.document.adoptedStyleSheets = [foreign];
    idle.osk(true);
    expect(held()).toBe(false);
    fire('mousedown');

    expect(hidden()).toBe(false);
    expect(held()).toBe(true);
    expect(raw.document.adoptedStyleSheets).toEqual([foreign, hoverSheet()]);
  });

  it('kolejne ukrycia nie dokładają arkuszy drugi raz', () => {
    const { win, raw, fire } = fakeWindow();
    hideIdleCursor(win);

    for (let i = 0; i < 3; i++) {
      fire('mousedown');
      vi.advanceTimersByTime(IDLE_CURSOR_MS);
    }

    expect(raw.document.adoptedStyleSheets).toHaveLength(2);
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

  describe('osk (ticket 8.23)', () => {
    it('osk{true}: arkusz najechania trzyma się mimo ruchu i kliku, a kursor może się pokazać', () => {
      const { win, hidden, held, fire, move } = fakeWindow();
      const idle = hideIdleCursor(win);
      move(1, 1);

      idle.osk(true);
      move(2, 1);
      expect(hidden()).toBe(false);
      expect(held()).toBe(true);

      fire('mousedown');
      fire('wheel');
      vi.advanceTimersByTime(IDLE_CURSOR_MS - 1);
      expect(hidden()).toBe(false);
      expect(held()).toBe(true);

      // The idle clock hides the cursor again, and the hover stays held.
      vi.advanceTimersByTime(1);
      expect(hidden()).toBe(true);
      expect(held()).toBe(true);
    });

    it('osk{false} po true: kursor ukryty, najechanie gaszone, zegar zatrzymany, a pierwszy zaufany ruch tylko ustawia punkt odniesienia', () => {
      const { win, hidden, held, move } = fakeWindow();
      const idle = hideIdleCursor(win);
      move(1, 1);
      idle.osk(true);
      move(2, 1);
      expect(hidden()).toBe(false);
      expect(vi.getTimerCount()).toBe(1);

      idle.osk(false);

      expect(hidden()).toBe(true);
      expect(held()).toBe(true);
      expect(vi.getTimerCount()).toBe(0);

      // A move far from the old reference point is only the new one; the second one wakes both sheets.
      move(900, 500);
      expect(hidden()).toBe(true);
      expect(held()).toBe(true);
      expect(vi.getTimerCount()).toBe(0);
      move(901, 500);
      expect(hidden()).toBe(false);
      expect(held()).toBe(false);
      expect(vi.getTimerCount()).toBe(1);
    });

    it('osk{false} bez wcześniejszego true i powtórzone osk{true} nic nie zmieniają', () => {
      const { win, hidden, held, move } = fakeWindow();
      const idle = hideIdleCursor(win);
      move(1, 1);
      move(2, 1);
      expect(hidden()).toBe(false);

      idle.osk(false);
      expect(hidden()).toBe(false);
      expect(held()).toBe(false);

      idle.osk(true);
      idle.osk(true);
      expect(hidden()).toBe(false);
      expect(held()).toBe(true);
    });

    it('osk{true} przy ukrytym kursorze: najechanie dalej gaszone, kursor dalej ukryty', () => {
      const { win, hidden, held } = fakeWindow();
      const idle = hideIdleCursor(win);

      idle.osk(true);

      expect(hidden()).toBe(true);
      expect(held()).toBe(true);
    });

    it('zdarzenie niezaufane nie zmienia niczego także przy otwartej OSK', () => {
      const { win, hidden, held, fire } = fakeWindow();
      const idle = hideIdleCursor(win);
      idle.osk(true);

      fire('mousedown', { isTrusted: false });
      fire('wheel', { isTrusted: false });
      fire('mousemove', { isTrusted: false, screenX: 5, screenY: 5 });

      expect(hidden()).toBe(true);
      expect(held()).toBe(true);
      expect(vi.getTimerCount()).toBe(0);
    });

    it('bez API uchwyt jest pusty: osk jest bezpieczne i nic nie dopisuje', () => {
      const { win, raw } = fakeWindow();
      Object.assign(raw, { CSSStyleSheet: undefined });

      const idle = hideIdleCursor(win);

      expect(() => {
        idle.osk(true);
        idle.osk(false);
      }).not.toThrow();
      expect(raw.document.adoptedStyleSheets).toEqual([]);
      expect(vi.getTimerCount()).toBe(0);
    });

    it('dokument się nie zmienia: ani węzła, ani atrybutu przy osk', () => {
      const before = document.documentElement.outerHTML;
      const { win } = fakeWindow();
      const idle = hideIdleCursor(win);

      idle.osk(true);
      idle.osk(false);

      expect(document.documentElement.outerHTML).toBe(before);
    });
  });});
