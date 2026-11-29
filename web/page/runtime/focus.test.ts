// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from 'vitest';
import rawDesign from '../../../_bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md?raw';
import { createFocusEngine, FOCUS_RADIUS_FALLBACK, FOCUS_RING, FOCUS_RING_INSET, PAGE_MS, type FocusRow, type FocusWindow } from './focus';

// Checkout na Windows ma CRLF.
const design = rawDesign.replaceAll('\r\n', '\n');

const scroll = vi.fn();

function card(style = ''): HTMLElement {
  const element = document.createElement('a');
  element.setAttribute('style', style);
  element.scrollIntoView = scroll;
  document.body.append(element);
  return element;
}

const ring = (element: HTMLElement) => element.style.getPropertyValue('box-shadow');

/** Okno z podanym promieniem; reszta jak w przeglądarce, ale bez czytania czegokolwiek przy tworzeniu silnika. */
const withRadius = (borderRadius: string): FocusWindow => ({
  getComputedStyle: () => ({ borderRadius }) as CSSStyleDeclaration,
  innerWidth: 1920,
  performance: { now: () => 0 },
});

beforeEach(() => {
  document.body.replaceChildren();
  scroll.mockClear();
});

describe('wartości ringu zgodne z DESIGN.md', () => {
  const value = (name: string) => new RegExp(`^ +${name}: '?([^'\\n]+?)'?$`, 'm').exec(design)?.[1];

  it('box-shadow to token focus-ring-injected po podstawieniu kolorów', () => {
    const block = /focus-ring-injected:\n([\s\S]*?)\n {2}\S/.exec(design)?.[1] ?? '';
    const css = /css: 'box-shadow: ([^']+)'/.exec(block)?.[1];

    expect(css).toBeDefined();
    expect(FOCUS_RING).toBe(css!.replace('{colors.focus}', value('focus')!).replace('{colors.focus-halo}', value('focus-halo')!));
  });

  it('the inset box-shadow is the focus-ring-injected-inset token with the colors substituted', () => {
    const block = /focus-ring-injected-inset:\n([\s\S]*?)\n {2}\S/.exec(design)?.[1] ?? '';
    const css = /css: 'box-shadow: ([^']+)'/.exec(block)?.[1];

    expect(css).toBeDefined();
    expect(FOCUS_RING_INSET).toBe(css!.replace('{colors.focus}', value('focus')!).replace('{colors.focus-halo}', value('focus-halo')!));
  });

  it('fallback promienia to rounded.injected-fallback', () => {
    expect(FOCUS_RADIUS_FALLBACK).toBe(value('injected-fallback'));
  });
});

describe('createFocusEngine', () => {
  it('nic nie czyta przy tworzeniu', () => {
    const read = vi.fn();
    const win = new Proxy({}, { get: read }) as FocusWindow;
    createFocusEngine(win);

    expect(read).not.toHaveBeenCalled();
  });

  it('set rysuje ring z important i przewija do środka', () => {
    const engine = createFocusEngine(window);
    const element = card();

    engine.set(element);

    expect(engine.current()).toBe(element);
    const probe = document.createElement('div');
    probe.style.setProperty('box-shadow', FOCUS_RING);
    expect(ring(element)).not.toBe('');
    expect(ring(element)).toBe(probe.style.getPropertyValue('box-shadow'));
    expect(element.style.getPropertyPriority('box-shadow')).toBe('important');
    expect(scroll).toHaveBeenCalledExactlyOnceWith({ block: 'center', inline: 'nearest' });
  });

  it('set with `inset` paints the inset variant, with important and the radius fallback, and scrolls once', () => {
    const engine = createFocusEngine(withRadius('0px'));
    const element = card();
    const probe = document.createElement('div');
    probe.style.setProperty('box-shadow', FOCUS_RING_INSET);

    engine.set(element, undefined, 'inset');

    expect(engine.current()).toBe(element);
    expect(ring(element)).toBe(probe.style.getPropertyValue('box-shadow'));
    expect(element.style.getPropertyPriority('box-shadow')).toBe('important');
    expect(element.style.borderRadius).toBe(FOCUS_RADIUS_FALLBACK);
    expect(scroll).toHaveBeenCalledTimes(1);
  });

  it('the same element with another variant is repainted without a scroll, and leaving it restores the inline values', () => {
    const engine = createFocusEngine(withRadius('0px'));
    const element = card('box-shadow: 1px 1px red; border-radius: 0px');
    const before = ring(element);
    const outset = document.createElement('div');
    outset.style.setProperty('box-shadow', FOCUS_RING);

    engine.set(element, undefined, 'inset');
    engine.set(element);

    expect(ring(element)).toBe(outset.style.getPropertyValue('box-shadow'));
    expect(scroll).toHaveBeenCalledTimes(1);
    engine.set(element);
    expect(scroll).toHaveBeenCalledTimes(1);

    engine.set(null);
    expect(ring(element)).toBe(before);
    expect(element.style.borderRadius).toBe('0px');
  });

  it('set tego samego elementu nie przewija drugi raz', () => {
    const engine = createFocusEngine(window);
    const element = card();

    engine.set(element);
    engine.set(element);

    expect(scroll).toHaveBeenCalledTimes(1);
  });

  it('zejście przywraca poprzednie wartości inline, także z priorytetem', () => {
    const engine = createFocusEngine(window);
    const element = card('box-shadow: 1px 1px red !important; border-radius: 12px; color: red');
    const before = ring(element);

    engine.set(element);
    expect(ring(element)).not.toBe(before);
    engine.set(card());

    expect(ring(element)).toBe(before);
    expect(element.style.getPropertyPriority('box-shadow')).toBe('important');
    expect(element.style.borderRadius).toBe('12px');
    expect(element.style.color).toBe('red');
  });

  it('tylko jeden element ma ring', () => {
    const engine = createFocusEngine(window);
    const [first, second] = [card(), card()];

    engine.set(first);
    engine.set(second);

    expect(ring(first)).toBe('');
    expect(ring(second)).not.toBe('');
  });

  it('set(null) zdejmuje ring', () => {
    const engine = createFocusEngine(window);
    const element = card();

    engine.set(element);
    engine.set(null);

    expect(engine.current()).toBeNull();
    expect(ring(element)).toBe('');
  });

  it('promień 12px zostaje', () => {
    const engine = createFocusEngine(window);
    const element = card('border-radius: 12px');

    engine.set(element);

    expect(element.style.borderRadius).toBe('12px');
  });

  it('bez fallbacku zejście nie rusza inline border-top-left-radius', () => {
    const engine = createFocusEngine(withRadius('7px 0px 0px'));
    const element = card('border-top-left-radius: 7px');
    // jsdom nie kasuje dłuższej właściwości przy usuwaniu skrótu, a przeglądarka tak, więc test pilnuje samego usunięcia.
    const remove = vi.spyOn(element.style, 'removeProperty');

    engine.set(element);
    engine.set(null);

    expect(remove).not.toHaveBeenCalledWith('border-radius');
    expect(element.style.getPropertyValue('border-top-left-radius')).toBe('7px');
  });

  it('zerowy tylko pierwszy róg: bez fallbacku, a zejście nie rusza inline border-top-right-radius', () => {
    const engine = createFocusEngine(withRadius('0px 7px 0px 0px'));
    const element = card('border-top-right-radius: 7px');
    const remove = vi.spyOn(element.style, 'removeProperty');

    engine.set(element);
    expect(element.style.getPropertyValue('border-radius')).toBe('');
    engine.set(null);

    expect(remove).not.toHaveBeenCalledWith('border-radius');
    expect(element.style.getPropertyValue('border-top-right-radius')).toBe('7px');
  });

  it('wszystkie rogi zerowe w zapisie wieloczłonowym: fallback', () => {
    const engine = createFocusEngine(withRadius('0px 0% / 0px'));
    const element = card();

    engine.set(element);

    expect(element.style.borderRadius).toBe('4px');
  });

  it.each([['0px', 'border-radius: 0px', '0px'], ['0%', 'border-radius: 0%', '0%'], ['brak', '', '']])('promień %s dostaje fallback i wraca po zejściu', (_name, style, restored) => {
    const engine = createFocusEngine(window);
    const element = card(style);

    engine.set(element);
    expect(element.style.borderRadius).toBe('4px');
    engine.set(null);

    expect(element.style.borderRadius).toBe(restored);
  });

  it('promień bierze z getComputedStyle, a nie ze stylu inline', () => {
    const engine = createFocusEngine(withRadius('12px'));
    const element = card();

    engine.set(element);

    expect(element.style.borderRadius).toBe('');
  });

  it('ring zmienia tylko box-shadow i promień: bez skali i bez zmiany rozmiaru', () => {
    const engine = createFocusEngine(window);
    const element = card();

    engine.set(element);

    expect([...element.style].filter((name) => name !== 'box-shadow' && !name.includes('radius'))).toEqual([]);
    expect(ring(element)).not.toContain('scale');
  });

  it('układ: te same węzły, brak transform, brak fokusu DOM', () => {
    const engine = createFocusEngine(window);
    const element = card();
    element.append(document.createElement('div'));
    const nodes = [...document.body.querySelectorAll('*')];
    const focus = vi.spyOn(element, 'focus');

    engine.set(element);
    expect(element.style.transform).toBe('');
    expect([...document.body.querySelectorAll('*')]).toEqual(nodes);
    engine.set(null);

    expect([...document.body.querySelectorAll('*')]).toEqual(nodes);
    expect(focus).not.toHaveBeenCalled();
    expect(document.activeElement).toBe(document.body);
  });

  it('current zwraca null po usunięciu elementu, a kolejny set nie rzuca', () => {
    const engine = createFocusEngine(window);
    const [removed, next] = [card(), card()];

    engine.set(removed);
    removed.remove();
    expect(engine.current()).toBeNull();

    expect(() => engine.set(next)).not.toThrow();
    expect(engine.current()).toBe(next);
  });

  describe('move', () => {
    const WIDTH = 248;
    const STEP = 256;
    let now = 0;
    const win: FocusWindow = { getComputedStyle: () => ({ borderRadius: '4px' }) as CSSStyleDeclaration, innerWidth: 1920, performance: { now: () => now } };

    /** Element o stałej pozycji; `left` zmienia się w teście przez `at`. */
    function item(left: number): HTMLElement {
      const element = card();
      at(element, left);
      return element;
    }

    function at(element: HTMLElement, left: number, width = WIDTH): void {
      element.getBoundingClientRect = () => ({ left, right: left + width, width }) as DOMRect;
    }

    function row(lefts: number[], page?: FocusRow['page']): FocusRow {
      const key = document.createElement('section');
      document.body.append(key);
      return page ? { key, items: lefts.map(item), page } : { key, items: lefts.map(item) };
    }

    const lefts = (count: number, from = 60) => Array.from({ length: count }, (_, index) => from + index * STEP);

    beforeEach(() => {
      now = 0;
    });

    describe('recover (wpis 35)', () => {
      /** Rząd z tożsamością z atrybutu `id-of`: `names[i]` dla elementu `i`. */
      function named(names: string[], from = 60): FocusRow {
        const base = row(lefts(names.length, from));
        base.items.forEach((element, index) => element.setAttribute('id-of', names[index]!));
        return { ...base, identity: (element) => element.getAttribute('id-of') };
      }

      /** Ten sam rząd narysowany od nowa: nowy klucz i nowe elementy z tymi samymi tożsamościami i miejscami. */
      function redraw(old: FocusRow): FocusRow {
        const fresh = named(old.items.map((element) => element.getAttribute('id-of')!));
        old.key.remove();
        for (const element of old.items) element.remove();
        return fresh;
      }

      it('element z ringiem wypadł z DOM: ring na nowym elemencie tej samej tożsamości, `true`', () => {
        const engine = createFocusEngine(win);
        const old = named(['a', 'b', 'c']);
        engine.move([old], 'up');
        engine.move([old], 'right');
        const fresh = redraw(old);

        expect(engine.current()).toBeNull();
        expect(engine.recover([fresh])).toBe(true);

        expect(engine.current()).toBe(fresh.items[1]);
        expect(ring(old.items[1]!)).toBe('');
      });

      it('klawisz bez ringu po przerysowaniu rusza od elementu tej tożsamości', () => {
        const engine = createFocusEngine(win);
        const old = named(['a', 'b', 'c']);
        engine.move([old], 'up');
        const fresh = redraw(old);

        engine.move([row(lefts(3)), fresh], 'right');

        expect(engine.current()).toBe(fresh.items[1]);
      });

      it('ta sama tożsamość tylko w innym rzędzie (Top 10 i „Kontynuuj”): `false`, ring nie skacze do innego rzędu', () => {
        const engine = createFocusEngine(win);
        const old = named(['a', 'b']);
        engine.move([old], 'up');
        old.key.remove();
        old.items.forEach((element) => element.remove());
        // Kopia rzędu z ringiem jest poza ekranem, a ten sam tytuł widać w drugim rzędzie.
        const own = named(['a', 'b'], 2000);
        const other = named(['a', 'q']);

        expect(engine.recover([own, other])).toBe(false);
        expect(engine.current()).toBeNull();
        expect(ring(other.items[0]!)).toBe('');
      });

      it('rząd w ruchu: kandydat w geometrii spoczynku, więc klawisz rusza od niego, a nie od pierwszej karty rzędu', () => {
        const engine = createFocusEngine(win);
        const old = named(['a', 'b', 'c', 'd']);
        engine.move([old], 'up');
        engine.move([old], 'right');
        engine.move([old], 'right');
        const fresh = redraw(old);
        // Teraz `c` jest poza ekranem (x 2100), a po animacji (travel −1600) stanie na 500.
        fresh.items.forEach((element, index) => at(element, 1588 + index * STEP));
        const moving: FocusRow = { ...fresh, travel: () => -1600 };

        engine.move([moving], 'right');

        expect(engine.current()).toBe(fresh.items[3]);
      });

      it('dwa elementy tej tożsamości na ekranie: ten w rzędzie o tym samym indeksie wśród rzędów z `identity`', () => {
        const engine = createFocusEngine(win);
        const rows = [named(['x', 'y']), named(['a', 'b'])];
        engine.move(rows, 'up');
        engine.move(rows, 'down');
        expect(engine.current()).toBe(rows[1]!.items[0]);
        const first = named(['a', 'q']);
        const second = redraw(rows[1]!);
        rows[0]!.key.remove();
        rows[0]!.items.forEach((element) => element.remove());

        // Rząd bez `identity` na początku nie zmienia indeksu.
        expect(engine.recover([row(lefts(2)), first, second])).toBe(true);

        expect(engine.current()).toBe(second.items[0]);
      });

      it('dwa elementy w tym samym rzędzie albo żaden na ekranie: `false`, ring zostaje odłączony', () => {
        const engine = createFocusEngine(win);
        const old = named(['a', 'b']);
        engine.move([old], 'up');
        old.items[0]!.remove();

        expect(engine.recover([named(['a', 'a'])])).toBe(false);
        expect(engine.recover([named(['a'], 2000)])).toBe(false);
        expect(engine.recover([{ ...named(['a']), identity: undefined }])).toBe(false);
        expect(engine.current()).toBeNull();
      });

      it('`set(null)` albo `set` na inny element kasuje pamięć: ring nie wraca', () => {
        const engine = createFocusEngine(win);
        const old = named(['a', 'b']);
        engine.move([old], 'up');
        engine.set(null);
        expect(engine.recover([redraw(old)])).toBe(false);
        expect(engine.current()).toBeNull();

        const again = named(['a', 'b']);
        engine.move([again], 'up');
        const other = card();
        other.setAttribute('id-of', 'a');
        engine.set(other);
        other.remove();
        expect(engine.recover([named(['a'])])).toBe(false);
      });

      it('`set` z `rows` zapamiętuje jak `move`: ring wraca; element spoza rzędów z `identity` nie wraca', () => {
        const engine = createFocusEngine(win);
        const old = named(['a', 'b']);
        engine.set(old.items[1]!, [row(lefts(2)), old]);
        expect(engine.recover([row(lefts(2)), redraw(old)])).toBe(true);
        expect(engine.current()?.getAttribute('id-of')).toBe('b');

        const plain = row(lefts(2));
        engine.set(plain.items[0]!, [plain]);
        plain.items[0]!.remove();
        expect(engine.recover([plain])).toBe(false);
      });

      it('ring wciąż w DOM: `false`, bez zmiany', () => {
        const engine = createFocusEngine(win);
        const old = named(['a', 'b']);
        engine.move([old], 'up');

        expect(engine.recover([named(['a'])])).toBe(false);
        expect(engine.current()).toBe(old.items[0]);
      });

      it('zawieszony silnik: `false`', () => {
        const engine = createFocusEngine(win);
        const old = named(['a']);
        engine.move([old], 'up');
        const fresh = redraw(old);
        engine.suspend(true);

        expect(engine.recover([fresh])).toBe(false);
      });
    });

    it('bez ringu: pierwszy widoczny w pierwszym rzędzie, który go ma, bez przesunięcia', () => {
      const engine = createFocusEngine(win);
      const rows = [row([2000]), row(lefts(2))];

      engine.move(rows, 'right');

      expect(engine.current()).toBe(rows[1]!.items[0]);
    });

    it('wszystkie rzędy puste: zdejmuje ring i nie rzuca', () => {
      const engine = createFocusEngine(win);
      const element = card();
      engine.set(element);

      engine.move([row([2000])], 'down');
      expect(engine.current()).toBeNull();
      expect(ring(element)).toBe('');

      expect(() => engine.move([], 'down')).not.toThrow();
    });

    it.each([
      ['down', 1],
      ['up', 0],
    ] as const)('%s z pierwszego rzędu: sąsiedni rząd albo stoi na skraju', (key, expected) => {
      const engine = createFocusEngine(win);
      const rows = [row(lefts(2)), row(lefts(2))];
      engine.move(rows, 'up');

      engine.move(rows, key);

      expect(engine.current()).toBe(rows[expected]!.items[0]);
    });

    it('dół w ostatnim rzędzie: stoi, a przewijania nie ma', () => {
      const engine = createFocusEngine(win);
      const rows = [row(lefts(2))];
      engine.move(rows, 'up');
      scroll.mockClear();

      engine.move(rows, 'down');

      expect(engine.current()).toBe(rows[0]!.items[0]);
      expect(scroll).not.toHaveBeenCalled();
    });

    it('sąsiedni rząd: najbliższy środek x, nie ten sam indeks', () => {
      const engine = createFocusEngine(win);
      const rows = [row(lefts(7)), row([300, 800, 1500])];
      engine.move(rows, 'up');
      engine.set(rows[0]!.items[3]!);

      engine.move(rows, 'down');

      expect(engine.current()).toBe(rows[1]!.items[1]);
    });

    it.each(['down', 'up'] as const)('%s pomija rząd bez widocznej karty', (key) => {
      const engine = createFocusEngine(win);
      const rows = [row(lefts(2)), row([2000, 2300]), row(lefts(2))];
      engine.set(rows[key === 'down' ? 0 : 2]!.items[0]!);

      engine.move(rows, key);

      expect(engine.current()).toBe(rows[key === 'down' ? 2 : 0]!.items[0]);
    });

    it('wszystkie dalsze rzędy bez widocznej karty: stoi', () => {
      const engine = createFocusEngine(win);
      const rows = [row(lefts(2)), row([2000]), row([2300])];
      engine.set(rows[0]!.items[0]!);

      engine.move(rows, 'down');

      expect(engine.current()).toBe(rows[0]!.items[0]);
    });

    it('prawo na karcie widocznej: ring na niej, bez przycisku', () => {
      const engine = createFocusEngine(win);
      const page = vi.fn(() => true);
      const rows = [row(lefts(8), page)];
      engine.set(rows[0]!.items[0]!);

      engine.move(rows, 'right');

      expect(engine.current()).toBe(rows[0]!.items[1]);
      expect(page).not.toHaveBeenCalled();
    });

    it.each([
      ['right', 6, 7, 1],
      ['left', 1, 0, -1],
    ] as const)('%s za krawędź: jeden klik przycisku i ring od razu na następnej karcie', (key, from, to, delta) => {
      const engine = createFocusEngine(win);
      const page = vi.fn(() => true);
      const rows = [row(lefts(8, key === 'left' ? -196 : 60), page)];
      engine.set(rows[0]!.items[from]!);

      engine.move(rows, key);

      expect(engine.current()).toBe(rows[0]!.items[to]);
      expect(page).toHaveBeenCalledExactlyOnceWith(delta);
    });

    it('przycisk odmawia: ring stoi', () => {
      const engine = createFocusEngine(win);
      const page = vi.fn(() => false);
      const rows = [row(lefts(8), page)];
      engine.set(rows[0]!.items[6]!);

      engine.move(rows, 'right');

      expect(engine.current()).toBe(rows[0]!.items[6]);
      expect(page).toHaveBeenCalledTimes(1);
    });

    it('brak następnej karty: stoi, bez kliku', () => {
      const engine = createFocusEngine(win);
      const page = vi.fn(() => true);
      const rows = [row(lefts(2), page)];
      engine.set(rows[0]!.items[1]!);

      engine.move(rows, 'right');
      engine.set(rows[0]!.items[0]!);
      engine.move(rows, 'left');

      expect(engine.current()).toBe(rows[0]!.items[0]);
      expect(page).not.toHaveBeenCalled();
    });

    it('rząd bez page: krawędź stoi', () => {
      const engine = createFocusEngine(win);
      const rows = [row(lefts(8))];
      engine.set(rows[0]!.items[6]!);

      engine.move(rows, 'right');

      expect(engine.current()).toBe(rows[0]!.items[6]);
    });

    describe('w trakcie przewijania', () => {
      function paged(count = 16) {
        const engine = createFocusEngine(win);
        const page = vi.fn(() => true);
        const rows = [row(lefts(count), page)];
        engine.set(rows[0]!.items[6]!);
        engine.move(rows, 'right');
        return { engine, page, rows, items: rows[0]!.items };
      }

      it('ruch po oknie docelowym, bez drugiego kliku, a na końcu okna ring stoi', () => {
        const { engine, page, rows, items } = paged();
        scroll.mockClear();

        // Okno to 7 kart od ósmej, choć żadna z nich nie jest jeszcze na ekranie.
        for (let index = 8; index <= 13; index++) {
          now += 100;
          engine.move(rows, 'right');
          expect(engine.current()).toBe(items[index]);
        }
        now += 100;
        engine.move(rows, 'right');

        expect(engine.current()).toBe(items[13]);
        expect(page).toHaveBeenCalledTimes(1);
      });

      it('lewo z początku okna: stoi, bez kliku', () => {
        const { engine, page, rows, items } = paged();

        engine.move(rows, 'left');

        expect(engine.current()).toBe(items[7]);
        expect(page).toHaveBeenCalledTimes(1);
      });

      it('po terminie liczy się geometria: karta poza ekranem daje następny klik', () => {
        const { engine, page, rows, items } = paged();
        items.forEach((element, index) => at(element, 60 + (index - 7) * STEP));
        now += PAGE_MS - 1;
        engine.move(rows, 'right');
        expect(engine.current()).toBe(items[8]);

        now += 1;
        engine.set(items[13]!);
        engine.move(rows, 'right');

        expect(engine.current()).toBe(items[14]);
        expect(page).toHaveBeenCalledTimes(2);
      });

      it('okno z odłączonym elementem wypada', () => {
        const { engine, page, rows, items } = paged();
        items.forEach((element, index) => at(element, 60 + (index - 7) * STEP));
        const [gone, successor] = [items[13]!, items[14]!];
        gone.remove();
        at(successor, 60 + 6 * STEP);
        engine.set(items[12]!);

        // Karta spoza okna, a ring na nią idzie, bo liczy się już geometria.
        engine.move([{ ...rows[0]!, items: items.filter((element) => element !== gone) }], 'right');

        expect(engine.current()).toBe(successor);
        expect(page).toHaveBeenCalledTimes(1);
      });

      it('okno w lewo ma karty przed bieżącą, nawet gdy jest ich mniej', () => {
        const engine = createFocusEngine(win);
        const page = vi.fn(() => true);
        // Siedem kart na ekranie od czwartej, a przed bieżącą tylko trzy.
        const rows = [row(lefts(10, 60 - 3 * STEP), page)];
        const { items } = rows[0]!;
        engine.set(items[3]!);

        for (const index of [2, 1, 0, 0]) {
          engine.move(rows, 'left');
          expect(engine.current()).toBe(items[index]);
        }
        expect(page).toHaveBeenCalledExactlyOnceWith(-1);
      });

      describe.each([-119, -861, -1720])('karuzela w połowie animacji, przesunięcie %i', (shift) => {
        function animating() {
          const engine = createFocusEngine(win);
          const rows = [row(lefts(16), vi.fn(() => true)), row(lefts(7))];
          const { items } = rows[0]!;
          engine.set(items[6]!);
          engine.move(rows, 'right');
          engine.move(rows, 'right');
          items.forEach((element, index) => at(element, 60 + index * STEP + shift));
          return { engine, rows, items, other: rows[1]!.items };
        }

        it('dół z karty w ruchu: kolumna, na której ta karta stanie', () => {
          const { engine, rows, items, other } = animating();
          expect(engine.current()).toBe(items[8]);

          engine.move(rows, 'down');

          expect(engine.current()).toBe(other[1]);
        });

        it('góra do rzędu w ruchu: karta okna, która stanie w tej kolumnie', () => {
          const { engine, rows, items, other } = animating();
          engine.set(other[3]!);

          engine.move(rows, 'up');

          expect(engine.current()).toBe(items[10]);
        });

        it('kotwica ma miejsce spoczynkowe karty: po jej zniknięciu ta sama kolumna', () => {
          const { engine, rows, items } = animating();
          const gone = items[8]!;
          gone.remove();
          items.forEach((element, index) => at(element, 60 + (index - 7) * STEP));
          at(items[9]!, 60 + STEP);

          engine.move([{ ...rows[0]!, items: items.filter((element) => element !== gone) }], 'left');

          expect(engine.current()).toBe(items[9]);
        });
      });

      it('okno w lewo: ostatnia karta okna stoi w ostatniej kolumnie, także gdy okno jest krótsze', () => {
        const engine = createFocusEngine(win);
        const rows = [row(lefts(10, 60 - 3 * STEP), vi.fn(() => true)), row(lefts(7))];
        const { items } = rows[0]!;
        engine.set(items[3]!);

        engine.move(rows, 'left');
        items.forEach((element, index) => at(element, index * STEP - 500));
        engine.move(rows, 'down');

        expect(engine.current()).toBe(rows[1]!.items[6]);
      });

      it('góra i dół działają, a rząd w trakcie przewijania daje karty z okna', () => {
        const engine = createFocusEngine(win);
        const page = vi.fn(() => true);
        const rows = [row(lefts(16), page), row(lefts(2))];
        engine.set(rows[0]!.items[6]!);
        engine.move(rows, 'right');
        const target = rows[0]!.items[7]!;

        engine.move(rows, 'down');
        expect(rows[1]!.items).toContain(engine.current());

        engine.move(rows, 'up');
        expect(engine.current()).toBe(target);
      });
    });

    describe('rząd z travel (DW-94)', () => {
      const DURATION = 750;
      const COMMIT_MS = 20;

      /**
       * Karuzela jak Netflix: klik przesuwa tor o najwyżej `perPage` kart, ale nie dalej niż do końca rzędu, a przejście 750 ms
       * z wygaszeniem rusza dopiero `commitMs` po kliku (React). `travel` to reszta drogi trwającego przejścia, a bez niego `0` (rząd stoi).
       * `appendOnFirst` kart dochodzi na końcu rzędu przy pierwszym przesunięciu, jak na żywo 2026-11-01 (303 → 311 kart).
       */
      function carousel(count: number, perPage: number, { commitMs = COMMIT_MS, appendOnFirst = 0 } = {}) {
        let from = 0;
        let to = 0;
        let start = -Infinity;
        let appended = false;
        const pending: Array<{ at: number; to: number }> = [];
        const items: HTMLElement[] = [];
        const ease = (progress: number) => 1 - (1 - progress) ** 3;
        const offsetAt = (time: number) => (time >= start + DURATION ? to : from + (to - from) * ease((time - start) / DURATION));
        const sync = () => {
          while (pending[0] !== undefined && pending[0].at <= now) {
            const commit = pending.shift()!;
            from = offsetAt(commit.at);
            to = commit.to;
            start = commit.at;
            if (!appended && appendOnFirst > 0) {
              appended = true;
              for (let i = 0; i < appendOnFirst; i++) add();
            }
          }
        };
        const goal = () => pending.at(-1)?.to ?? to;
        function add(): void {
          const index = items.length;
          const element = card();
          element.getBoundingClientRect = () => {
            sync();
            const left = 60 + index * STEP + offsetAt(now);
            return { left, right: left + WIDTH, width: WIDTH } as DOMRect;
          };
          items.push(element);
        }
        for (let i = 0; i < count; i++) add();

        const key = document.createElement('section');
        document.body.append(key);
        const page = vi.fn((delta: -1 | 1) => {
          sync();
          const first = Math.round(-goal() / STEP);
          const cards = Math.min(perPage, delta > 0 ? items.length - (first + 7) : first);
          if (cards <= 0) return false;
          pending.push({ at: now + commitMs, to: goal() - delta * cards * STEP });
          return true;
        });
        const travel = vi.fn(() => {
          sync();
          return now < start + DURATION ? to - offsetAt(now) : 0;
        });
        const row: FocusRow = { key, items, page, travel };
        /** Na ekranie w miejscu, w którym stanie po wszystkich klikach. */
        const restsOnScreen = (element: HTMLElement) => {
          sync();
          const left = 60 + items.indexOf(element) * STEP + goal();
          return element.isConnected && left >= 0 && left + WIDTH <= win.innerWidth;
        };
        return { row, items, page, travel, restsOnScreen };
      }

      /** Ruch o jedną kartę w kolejności DOM albo postój na krawędzi, nigdy skok. */
      function step(engine: ReturnType<typeof createFocusEngine>, rows: FocusRow[], key: 'left' | 'right', items: readonly HTMLElement[]): number {
        const before = items.indexOf(engine.current()!);
        engine.move(rows, key);
        const moved = items.indexOf(engine.current()!) - before;
        expect([0, key === 'right' ? 1 : -1]).toContain(moved);
        return moved;
      }

      it('pełna strona: ta sama ścieżka co dziś, 8 × prawo po jednej karcie, a w spoczynku ring na ekranie', () => {
        const engine = createFocusEngine(win);
        const { row, items, page } = carousel(16, 7);
        engine.set(items[0]!);

        for (let index = 1; index <= 8; index++) {
          now += 500;
          engine.move([row], 'right');
          expect(engine.current()).toBe(items[index]);
        }
        now += 1200;

        expect(page).toHaveBeenCalledExactlyOnceWith(1);
        expect(engine.isInView(items[8]!)).toBe(true);
      });

      it('rząd DW-94: 8 kart, klik przesuwa o 1, potem dochodzi 8; prawo-8 klika jeszcze raz, a 8 × lewo wraca na pierwszą stronę', () => {
        const engine = createFocusEngine(win);
        const { row, items, page } = carousel(8, 7, { appendOnFirst: 8 });
        engine.set(items[0]!);

        for (let index = 1; index <= 7; index++) {
          now += 500;
          engine.move([row], 'right');
          expect(engine.current()).toBe(items[index]);
        }
        expect(page).toHaveBeenCalledTimes(1);
        now += 500;
        engine.move([row], 'right');
        expect(engine.current()).toBe(items[8]);
        expect(page).toHaveBeenCalledTimes(2);
        now += 1200;
        expect(engine.isInView(items[8]!)).toBe(true);

        for (let index = 7; index >= 0; index--) {
          now += 500;
          engine.move([row], 'left');
          expect(engine.current()).toBe(items[index]);
        }
        now += 1200;

        expect(engine.isInView(items[0]!)).toBe(true);
        expect(page.mock.calls.map(([delta]) => delta)).toEqual([1, 1, -1, -1]);
      });

      it.each([4, 6])('niepełna strona o %i karty, trzymane prawo: ring zawsze na karcie, która stanie na ekranie', (perPage) => {
        const engine = createFocusEngine(win);
        const { row, items, restsOnScreen } = carousel(24, perPage);
        engine.set(items[0]!);

        for (let i = 0; i < 24; i++) {
          now += 130;
          step(engine, [row], 'right', items);
          expect(restsOnScreen(engine.current()!)).toBe(true);
        }
        const released = engine.current()!;
        now += 1200;

        expect(engine.isInView(released)).toBe(true);
        expect(items.indexOf(released)).toBeGreaterThanOrEqual(8);
        expect(engine.current()).toBe(released);
      });

      it('przed startem animacji: travel 0, rząd stoi, liczy się przewidziane okno', () => {
        const engine = createFocusEngine(win);
        const { row, items, page, travel } = carousel(16, 7, { commitMs: 100 });
        engine.set(items[6]!);
        engine.move([row], 'right');

        now += 10;
        engine.move([row], 'right');

        expect(travel).toHaveLastReturnedWith(0);
        expect(engine.current()).toBe(items[8]);
        expect(page).toHaveBeenCalledTimes(1);
      });

      it('przed startem animacji: koniec przewidzianego okna stoi, bez drugiego kliku', () => {
        const engine = createFocusEngine(win);
        const { row, items, page } = carousel(16, 7, { commitMs: 100 });
        engine.set(items[6]!);
        engine.move([row], 'right');

        for (let i = 0; i < 7; i++) {
          now += 10;
          engine.move([row], 'right');
        }

        expect(engine.current()).toBe(items[13]);
        expect(page).toHaveBeenCalledTimes(1);
      });

      it('po animacji: travel 0, rząd przesunięty, liczy się zwykła geometria, także przed terminem okna', () => {
        const engine = createFocusEngine(win);
        const { row, items, travel } = carousel(8, 7);
        const other = [row, { key: document.createElement('section'), items: lefts(7).map(item) }] as FocusRow[];
        document.body.append(other[1]!.key);
        engine.set(items[6]!);
        engine.move(other, 'right');
        expect(engine.current()).toBe(items[7]);

        now += COMMIT_MS + DURATION + 10;
        expect(now).toBeLessThan(PAGE_MS);
        engine.move(other, 'down');

        expect(travel).toHaveLastReturnedWith(0);
        // Ósma karta stoi w siódmej kolumnie, a nie w pierwszej, jak przewidziało okno.
        expect(engine.current()).toBe(other[1]!.items[6]);
      });

      it('w trakcie animacji: następna karta poza spoczynkiem daje jeszcze jeden klik, a ring na niej', () => {
        const engine = createFocusEngine(win);
        const { row, items, page, travel, restsOnScreen } = carousel(9, 1);
        engine.set(items[6]!);
        engine.move([row], 'right');
        expect(engine.current()).toBe(items[7]);

        now += 300;
        engine.move([row], 'right');

        expect(travel.mock.results.at(-1)?.value).toBeTypeOf('number');
        expect(engine.current()).toBe(items[8]);
        expect(page).toHaveBeenCalledTimes(2);
        now += 1200;
        expect(restsOnScreen(items[8]!)).toBe(true);
        expect(engine.isInView(items[8]!)).toBe(true);
      });

      it('w trakcie animacji: klik odmówiony, ring stoi', () => {
        const engine = createFocusEngine(win);
        const { row, items, page } = carousel(9, 1);
        engine.set(items[6]!);
        engine.move([row], 'right');
        const refused = vi.fn(() => false);

        now += 300;
        engine.move([{ ...row, page: refused }], 'right');

        expect(engine.current()).toBe(items[7]);
        expect(page).toHaveBeenCalledTimes(1);
        expect(refused).toHaveBeenCalledExactlyOnceWith(1);
      });

      it('travel czytany dokładnie raz na move, który klika', () => {
        const engine = createFocusEngine(win);
        const { row, items, page, travel } = carousel(16, 7);
        engine.set(items[6]!);
        travel.mockClear();

        engine.move([row], 'right');

        expect(page).toHaveBeenCalledExactlyOnceWith(1);
        expect(travel).toHaveBeenCalledTimes(1);
        expect(engine.current()).toBe(items[7]);
      });

      describe('góra i dół z rzędem w trakcie animacji', () => {
        function midway() {
          const engine = createFocusEngine(win);
          const moving = carousel(16, 7);
          const other: FocusRow = { key: document.createElement('section'), items: lefts(7).map(item) };
          document.body.append(other.key);
          const rows = [moving.row, other];
          engine.set(moving.items[6]!);
          engine.move(rows, 'right');
          now += COMMIT_MS + 200;
          return { engine, rows, moving, other };
        }

        it('dół z karty w ruchu: kolumna, w której ta karta stanie', () => {
          const { engine, rows, moving, other } = midway();
          expect(engine.current()).toBe(moving.items[7]);

          engine.move(rows, 'down');

          expect(moving.travel.mock.results.at(-1)?.value).toBeTypeOf('number');
          expect(moving.travel.mock.results.at(-1)?.value).not.toBe(0);
          expect(engine.current()).toBe(other.items[0]);
        });

        it('góra do rzędu w ruchu: karta, która stanie w tej kolumnie', () => {
          const { engine, rows, moving, other } = midway();
          engine.set(other.items[0]!);

          engine.move(rows, 'up');

          expect(moving.travel.mock.results.at(-1)?.value).not.toBe(0);
          expect(engine.current()).toBe(moving.items[7]);
        });
      });

      const unknownTravels: ReadonlyArray<readonly [string, FocusRow['travel']]> = [
        ['bez travel', undefined],
        ['travel null', () => null],
        ['travel NaN', () => Number.NaN],
        ['travel Infinity', () => Number.POSITIVE_INFINITY],
        ['travel nie liczba', () => 'x' as unknown as number],
      ];
      describe.each(unknownTravels)('nieznany ruch (%s): jak rząd bez travel', (_name, travel) => {
        it('karty w ruchu przed terminem: przewidziane okno zostaje, bez drugiego kliku', () => {
          const engine = createFocusEngine(win);
          const page = vi.fn(() => true);
          const base = row(lefts(16), page);
          const rows: FocusRow[] = [travel === undefined ? base : { ...base, travel }];
          const { items } = base;
          engine.set(items[6]!);
          engine.move(rows, 'right');

          // Rząd w połowie drogi, a okno dalej mówi, gdzie karty staną.
          items.forEach((element, index) => at(element, 60 + index * STEP - 861));
          for (let index = 8; index <= 13; index++) {
            now += 100;
            engine.move(rows, 'right');
            expect(engine.current()).toBe(items[index]);
          }
          now += 100;
          engine.move(rows, 'right');

          expect(engine.current()).toBe(items[13]);
          expect(page).toHaveBeenCalledTimes(1);
        });
      });
    });

    describe('kotwica', () => {
      it('karta wypadła z DOM: najbliżej starego x w tym samym rzędzie, bez przesunięcia', () => {
        const engine = createFocusEngine(win);
        const rows = [row(lefts(2)), row(lefts(7))];
        const { items } = rows[1]!;
        engine.set(items[2]!);
        engine.move(rows, 'right');
        const [gone, successor] = [items[3]!, items[4]!];
        gone.remove();
        at(successor, 60 + 3 * STEP);

        engine.move([rows[0]!, { ...rows[1]!, items: items.filter((element) => element !== gone) }], 'left');

        expect(engine.current()).toBe(successor);
      });

      it('rząd też znikł: pierwszy rząd', () => {
        const engine = createFocusEngine(win);
        const rows = [row(lefts(2)), row(lefts(3))];
        engine.set(rows[1]!.items[1]!);
        engine.move(rows, 'right');
        rows[1]!.items[2]!.remove();

        engine.move([rows[0]!], 'down');

        expect(engine.current()).toBe(rows[0]!.items[0]);
      });

      it('kotwica innego rzędu nie gubi pozycji: po zniknięciu rzędu z ringiem wraca najnowsza wśród podanych', () => {
        const engine = createFocusEngine(win);
        const page = [row(lefts(2)), row(lefts(3))];
        const modal = [row(lefts(2))];
        engine.set(page[1]!.items[0]!);
        engine.move(page, 'right');
        engine.move(modal, 'up');
        expect(engine.current()).toBe(modal[0]!.items[0]);
        modal[0]!.items[0]!.remove();
        modal[0]!.key.remove();

        engine.move(page, 'up');

        expect(engine.current()).toBe(page[1]!.items[1]);
      });

      it('powrót do wcześniejszego rzędu czyni go najnowszym: po zniknięciu modalu ring wraca do niego, a nie do rzędu odwiedzonego po drodze', () => {
        const engine = createFocusEngine(win);
        const page = [row(lefts(3)), row(lefts(3))];
        const modal = [row(lefts(2))];
        engine.set(page[0]!.items[0]!);
        engine.move(page, 'right');
        engine.move(page, 'down');
        expect(engine.current()).toBe(page[1]!.items[1]);
        engine.move(page, 'up');
        expect(engine.current()).toBe(page[0]!.items[1]);
        engine.move(modal, 'up');
        modal[0]!.items[0]!.remove();
        modal[0]!.key.remove();

        engine.move(page, 'up');

        expect(engine.current()).toBe(page[0]!.items[1]);
      });

      it('rząd kotwicy bez widocznych kart: pierwszy rząd z widoczną', () => {
        const engine = createFocusEngine(win);
        const rows = [row(lefts(2)), row(lefts(3))];
        const { items } = rows[1]!;
        engine.set(items[0]!);
        engine.move(rows, 'right');
        items.forEach((element) => at(element, 3000));
        items[1]!.remove();

        engine.move(rows, 'right');

        expect(engine.current()).toBe(rows[0]!.items[0]);
      });

      it('set nie rusza kotwicy', () => {
        const engine = createFocusEngine(win);
        const rows = [row(lefts(2)), row(lefts(3))];
        engine.set(rows[1]!.items[0]!);
        engine.move(rows, 'right');
        const placed = rows[1]!.items[1]!;
        engine.set(rows[1]!.items[0]!);
        engine.set(null);

        engine.move(rows, 'down');

        expect(engine.current()).toBe(placed);
      });
    });

    describe('ring poza ekranem', () => {
      it('pierwsza widoczna w jego rzędzie, bez przesunięcia', () => {
        const engine = createFocusEngine(win);
        const rows = [row(lefts(2)), row(lefts(8, -1732))];
        const items = rows[1]!.items;
        at(items[7]!, 60);
        engine.set(items[0]!);

        engine.move(rows, 'right');

        expect(engine.current()).toBe(items[7]);
      });

      it('rząd bez widocznych: pierwszy rząd z widoczną', () => {
        const engine = createFocusEngine(win);
        const rows = [row([2000]), row(lefts(2)), row([2000])];
        engine.set(rows[2]!.items[0]!);

        engine.move(rows, 'up');

        expect(engine.current()).toBe(rows[1]!.items[0]);
      });

      it('ring spoza listy: pierwszy widoczny, bez kliku', () => {
        const engine = createFocusEngine(win);
        const page = vi.fn(() => true);
        const rows = [row(lefts(2), page)];
        engine.set(card());

        engine.move(rows, 'right');

        expect(engine.current()).toBe(rows[0]!.items[0]);
        expect(page).not.toHaveBeenCalled();
      });
    });

    it('dokładnie jeden ring po całej serii ruchów', () => {
      const engine = createFocusEngine(win);
      const rows = [row(lefts(3)), row(lefts(3))];
      const all = rows.flatMap((one) => one.items);

      for (const key of ['down', 'right', 'down', 'up', 'left', 'right', 'right', 'right'] as const) {
        engine.move(rows, key);
        expect(all.filter((element) => ring(element) !== '')).toEqual([engine.current()]);
      }
    });
  });

  describe('suspend', () => {
    const rect = (left: number, width = 100) => ({ left, right: left + width, width, top: 0, bottom: 10 }) as DOMRect;
    const placed = (left: number): HTMLElement => {
      const element = card();
      element.getBoundingClientRect = () => rect(left);
      return element;
    };
    const win: FocusWindow = { getComputedStyle: () => ({ borderRadius: '4px' }) as CSSStyleDeclaration, innerWidth: 1000, performance: { now: () => 0 } };

    it('zdejmuje ring i przywraca styl sprzed niego', () => {
      const engine = createFocusEngine(win);
      const element = card('box-shadow: 1px 1px red !important');
      const before = ring(element);

      engine.set(element);
      engine.suspend(true);

      expect(ring(element)).toBe(before);
      expect(element.style.getPropertyPriority('box-shadow')).toBe('important');
      expect(engine.current()).toBeNull();
    });

    it('set i move przy zawieszeniu nic nie rysują, nie przewijają i dają current() null', () => {
      const engine = createFocusEngine(win);
      const element = placed(10);
      const page = vi.fn(() => true);
      engine.suspend(true);

      engine.set(element);
      engine.move([{ key: element, items: [element], page }], 'right');

      expect(ring(element)).toBe('');
      expect(engine.current()).toBeNull();
      expect(scroll).not.toHaveBeenCalled();
      expect(page).not.toHaveBeenCalled();
    });

    it('move przy zawieszeniu nie zmienia kotwicy, do której ring wraca', () => {
      const engine = createFocusEngine(win);
      const near = placed(10);
      const far = placed(800);
      const row = { key: document.createElement('div'), items: [near, far] };
      const other = placed(10);
      const otherRow = { key: document.createElement('div'), items: [other] };
      engine.set(near);
      engine.move([row], 'right');
      expect(engine.current()).toBe(far);
      engine.set(null);

      engine.suspend(true);
      engine.move([otherRow], 'up');
      engine.suspend(false);

      // Najnowsza kotwica to dalej `row` na `x` dalekiej karty.
      engine.move([otherRow, row], 'up');
      expect(engine.current()).toBe(far);
    });

    it('po wznowieniu ring działa, a sam nie wraca', () => {
      const engine = createFocusEngine(win);
      const element = placed(10);
      engine.set(element);
      engine.suspend(true);

      engine.suspend(false);
      expect(ring(element)).toBe('');
      expect(engine.current()).toBeNull();

      engine.set(element);
      expect(engine.current()).toBe(element);
      expect(ring(element)).not.toBe('');
    });

    it('drugie zawieszenie nic nie zmienia', () => {
      const engine = createFocusEngine(win);
      engine.suspend(true);
      engine.suspend(true);
      engine.suspend(false);
      const element = placed(10);

      engine.set(element);

      expect(engine.current()).toBe(element);
    });

    describe('ring restore (ticket 13.13)', () => {
      const parked = (left = 10): HTMLElement => {
        const element = placed(left);
        element.scrollIntoView = scroll;
        return element;
      };

      it('`suspend(false, true)` restores the same element with the same variant, with no scroll', () => {
        const engine = createFocusEngine(win);
        const element = parked();
        engine.set(element, undefined, 'inset');
        const before = ring(element);
        scroll.mockClear();
        engine.suspend(true);

        engine.suspend(false, true);

        expect(engine.current()).toBe(element);
        expect(ring(element)).toBe(before);
        expect(ring(element)).toContain('inset');
        expect(element.style.getPropertyPriority('box-shadow')).toBe('important');
        expect(scroll).not.toHaveBeenCalled();
      });

      it('the `outset` variant returns as `outset`', () => {
        const engine = createFocusEngine(win);
        const element = parked();
        engine.set(element);
        const before = ring(element);
        engine.suspend(true);

        engine.suspend(false, true);

        expect(ring(element)).toBe(before);
        expect(ring(element)).not.toContain('inset');
      });

      it('taking the ring off restores the style from before the ring, also after a restore', () => {
        const engine = createFocusEngine(win);
        const element = card('box-shadow: 1px 1px red');
        element.getBoundingClientRect = () => rect(10);
        engine.set(element);
        engine.suspend(true);
        engine.suspend(false, true);

        engine.set(null);

        expect(ring(element)).toBe('1px 1px red');
      });

      it('without `restore` the ring does not return', () => {
        const engine = createFocusEngine(win);
        const element = parked();
        engine.set(element);
        engine.suspend(true);

        engine.suspend(false);

        expect(engine.current()).toBeNull();
        expect(ring(element)).toBe('');
      });

      it('a parked ring restores once: the next suspend with no ring restores nothing', () => {
        const engine = createFocusEngine(win);
        const element = parked();
        engine.set(element);
        engine.suspend(true);
        engine.suspend(false, true);
        engine.set(null);

        engine.suspend(true);
        engine.suspend(false, true);

        expect(engine.current()).toBeNull();
      });

      it('the element left the DOM or is off screen: no ring', () => {
        const engine = createFocusEngine(win);
        const gone = parked();
        engine.set(gone);
        engine.suspend(true);
        gone.remove();
        engine.suspend(false, true);
        expect(engine.current()).toBeNull();

        const away = parked();
        engine.set(away);
        engine.suspend(true);
        away.getBoundingClientRect = () => rect(950);
        engine.suspend(false, true);

        expect(engine.current()).toBeNull();
        expect(ring(away)).toBe('');
      });

      it('`set(null)` while suspended forgets the ring (D3)', () => {
        const engine = createFocusEngine(win);
        const element = parked();
        engine.set(element);
        engine.suspend(true);

        engine.set(null);
        engine.suspend(false, true);

        expect(engine.current()).toBeNull();
        expect(ring(element)).toBe('');
      });

      it('`set` on another element while suspended forgets the ring, and `set` on the same one keeps it (D3)', () => {
        const engine = createFocusEngine(win);
        const element = parked();
        const other = parked(300);
        engine.set(element);
        engine.suspend(true);
        engine.set(element);
        engine.suspend(false, true);
        expect(engine.current()).toBe(element);

        engine.suspend(true);
        engine.set(other);
        engine.suspend(false, true);

        expect(engine.current()).toBeNull();
        expect(ring(other)).toBe('');
        expect(ring(element)).toBe('');
      });

      it('a repeated `suspend(true)` does not lose the parked ring', () => {
        const engine = createFocusEngine(win);
        const element = parked();
        engine.set(element);
        engine.suspend(true);
        engine.suspend(true);

        engine.suspend(false, true);

        expect(engine.current()).toBe(element);
      });

      it('with no ring before the suspend, `restore` draws nothing', () => {
        const engine = createFocusEngine(win);
        engine.suspend(true);

        engine.suspend(false, true);

        expect(engine.current()).toBeNull();
      });

      it('a restored ring is still recovered after a redraw (the remembered identity survives the suspend)', () => {
        const engine = createFocusEngine(win);
        const row = (names: string[]): FocusRow => {
          const items = names.map((name, index) => {
            const element = parked(60 + index * 150);
            element.setAttribute('id-of', name);
            return element;
          });
          return { key: document.createElement('div'), items, identity: (element) => element.getAttribute('id-of') };
        };
        const old = row(['a', 'b']);
        engine.move([old], 'up');
        engine.move([old], 'right');
        engine.suspend(true);
        engine.suspend(false, true);
        for (const element of old.items) element.remove();
        const fresh = row(['a', 'b']);

        expect(engine.recover([fresh])).toBe(true);

        expect(engine.current()).toBe(fresh.items[1]);
      });
    });

    describe('callback after a ring recovery (AD-7 `ringRecovered`)', () => {
      const named = (names: string[]): FocusRow => {
        const items = names.map((name, index) => {
          const element = placed(60 + index * 150);
          element.setAttribute('id-of', name);
          return element;
        });
        return { key: document.createElement('div'), items, identity: (element) => element.getAttribute('id-of') };
      };
      const redrawn = (old: FocusRow): FocusRow => {
        for (const element of old.items) element.remove();
        return named(old.items.map((element) => element.getAttribute('id-of')!));
      };

      it('once after a successful `recover`, and never after a failed one', () => {
        const recovered = vi.fn();
        const engine = createFocusEngine(win, recovered);
        const old = named(['a', 'b']);
        engine.move([old], 'up');
        const fresh = redrawn(old);

        expect(engine.recover([named(['x'])])).toBe(false);
        expect(recovered).not.toHaveBeenCalled();
        expect(engine.recover([fresh])).toBe(true);

        expect(recovered).toHaveBeenCalledTimes(1);
        expect(engine.recover([fresh])).toBe(false);
        expect(recovered).toHaveBeenCalledTimes(1);
      });

      it('once also for the `recoverOnce` inside `move`', () => {
        const recovered = vi.fn();
        const engine = createFocusEngine(win, recovered);
        const old = named(['a', 'b', 'c']);
        engine.move([old], 'up');
        const fresh = redrawn(old);

        engine.move([fresh], 'right');

        expect(recovered).toHaveBeenCalledTimes(1);
        expect(engine.current()).toBe(fresh.items[1]);
      });

      it('a plain move, `set` and a suspend do not call it', () => {
        const recovered = vi.fn();
        const engine = createFocusEngine(win, recovered);
        const row = named(['a', 'b']);

        engine.move([row], 'up');
        engine.move([row], 'right');
        engine.suspend(true);
        engine.suspend(false, true);
        engine.set(null);

        expect(recovered).not.toHaveBeenCalled();
      });
    });
  });

  describe('isInView', () => {
    const win: FocusWindow = { getComputedStyle: () => ({}) as CSSStyleDeclaration, innerWidth: 1000, performance: { now: () => 0 } };
    const rect = (left: number, width: number) => ({ left, right: left + width, width }) as DOMRect;

    it.each([
      ['w całości', 0, 1000, true],
      ['left < 0', -1, 100, false],
      ['right > innerWidth', 901, 100, false],
      ['szerokość 0', 10, 0, false],
    ])('%s', (_name, left, width, expected) => {
      const element = card();
      element.getBoundingClientRect = () => rect(left, width);

      expect(createFocusEngine(win).isInView(element)).toBe(expected);
    });

    it('element odłączony nie jest w widoku', () => {
      const element = card();
      element.getBoundingClientRect = () => rect(10, 100);
      element.remove();

      expect(createFocusEngine(win).isInView(element)).toBe(false);
    });
  });
});
