// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from 'vitest';
import rawDesign from '../../../_bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md?raw';
import { createFocusEngine, FOCUS_RADIUS_FALLBACK, FOCUS_RING } from './focus';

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

  it('fallback promienia to rounded.injected-fallback', () => {
    expect(FOCUS_RADIUS_FALLBACK).toBe(value('injected-fallback'));
  });
});

describe('createFocusEngine', () => {
  it('nic nie czyta przy tworzeniu', () => {
    const getComputedStyle = vi.fn();
    createFocusEngine({ getComputedStyle });

    expect(getComputedStyle).not.toHaveBeenCalled();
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
    const engine = createFocusEngine({ getComputedStyle: () => ({ borderRadius: '7px 0px 0px' }) as CSSStyleDeclaration });
    const element = card('border-top-left-radius: 7px');
    // jsdom nie kasuje dłuższej właściwości przy usuwaniu skrótu, a przeglądarka tak, więc test pilnuje samego usunięcia.
    const remove = vi.spyOn(element.style, 'removeProperty');

    engine.set(element);
    engine.set(null);

    expect(remove).not.toHaveBeenCalledWith('border-radius');
    expect(element.style.getPropertyValue('border-top-left-radius')).toBe('7px');
  });

  it('zerowy tylko pierwszy róg: bez fallbacku, a zejście nie rusza inline border-top-right-radius', () => {
    const engine = createFocusEngine({ getComputedStyle: () => ({ borderRadius: '0px 7px 0px 0px' }) as CSSStyleDeclaration });
    const element = card('border-top-right-radius: 7px');
    const remove = vi.spyOn(element.style, 'removeProperty');

    engine.set(element);
    expect(element.style.getPropertyValue('border-radius')).toBe('');
    engine.set(null);

    expect(remove).not.toHaveBeenCalledWith('border-radius');
    expect(element.style.getPropertyValue('border-top-right-radius')).toBe('7px');
  });

  it('wszystkie rogi zerowe w zapisie wieloczłonowym: fallback', () => {
    const engine = createFocusEngine({ getComputedStyle: () => ({ borderRadius: '0px 0% / 0px' }) as CSSStyleDeclaration });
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
    const engine = createFocusEngine({ getComputedStyle: () => ({ borderRadius: '12px' }) as CSSStyleDeclaration });
    const element = card();

    engine.set(element);

    expect(element.style.borderRadius).toBe('');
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

  describe('step', () => {
    it('bez bieżącego stawia pierwszy cel bez przesunięcia', () => {
      const engine = createFocusEngine(window);
      const targets = [card(), card()];

      engine.step(targets, 1);

      expect(engine.current()).toBe(targets[0]);
    });

    it('bieżący spoza listy: pierwszy cel', () => {
      const engine = createFocusEngine(window);
      const targets = [card(), card()];

      engine.set(card());
      engine.step(targets, -1);

      expect(engine.current()).toBe(targets[0]);
    });

    it('chodzi o delta i staje na krawędziach bez przewijania', () => {
      const engine = createFocusEngine(window);
      const targets = [card(), card()];

      engine.step(targets, 0);
      engine.step(targets, -1);
      expect(engine.current()).toBe(targets[0]);
      engine.step(targets, 1);
      expect(engine.current()).toBe(targets[1]);
      scroll.mockClear();
      engine.step(targets, 1);

      expect(engine.current()).toBe(targets[1]);
      expect(scroll).not.toHaveBeenCalled();
    });

    it('delta 0 z bieżącym na liście nic nie zmienia', () => {
      const engine = createFocusEngine(window);
      const targets = [card(), card()];

      engine.set(targets[1]!);
      scroll.mockClear();
      engine.step(targets, 0);

      expect(engine.current()).toBe(targets[1]);
      expect(scroll).not.toHaveBeenCalled();
    });

    it('pusta lista zdejmuje ring i nie rzuca', () => {
      const engine = createFocusEngine(window);
      const element = card();

      engine.set(element);
      engine.step([], 1);

      expect(engine.current()).toBeNull();
      expect(ring(element)).toBe('');
    });
  });
});
