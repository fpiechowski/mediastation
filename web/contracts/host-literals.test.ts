import { describe, expect, it } from 'vitest';
// Needs `npm run contracts` first: the file is exported from the host by a SchemaExport test and is not in git.
import hostLiterals from './host/host-literals.json';
import expression from '../../tools/fixtures/page-deliver-expression.txt?raw';
import type { HostLiterals } from './host-literals';

// tsc checks that the exported file fits the hand-written type.
const literals: HostLiterals = hostLiterals;

describe('host literals (AD-19)', () => {
  it('the deliver expression of the host fixture is prefix + envelope literal + suffix', () => {
    const text = expression.trim();
    expect(text.startsWith(literals.deliver.prefix)).toBe(true);
    expect(text.endsWith(literals.deliver.suffix)).toBe(true);

    const literal = text.slice(literals.deliver.prefix.length, text.length - literals.deliver.suffix.length);
    const envelope = JSON.parse(JSON.parse(literal) as string) as { v: number; type: string; id: string; payload: { key: string } };
    expect(envelope.type).toBe('action');
    expect(envelope.id).toBe('t-1');
    expect(envelope.payload.key).toBe('up');
  });

  it('trusted page keys are the page part of the host list and never an on-screen keyboard key', () => {
    expect(Object.keys(literals.trustedPageKeys).sort()).toEqual(['ArrowLeft', 'ArrowRight', 'Space']);
    expect(literals.trustedPageKeys).not.toHaveProperty('Backspace');
  });

  it('a website tile gets the ten methods of AD-31, starts on the blank page and has its own world', () => {
    expect([...literals.website.methods].sort()).toEqual([
      'Browser.getVersion',
      'Browser.getWindowForTarget',
      'Browser.setWindowBounds',
      'Page.addScriptToEvaluateOnNewDocument',
      'Page.close',
      'Page.enable',
      'Page.getNavigationHistory',
      'Page.navigate',
      'Page.navigateToHistoryEntry',
      'Runtime.addBinding',
    ]);
    expect(literals.website.initialUrl).toBe('about:blank');
    expect(literals.website.worldName).toBe('__msWebsite');
  });

  it('a key that gives a character carries text, a key without one is a rawKeyDown', () => {
    const space = literals.trustedPageKeys.Space;
    expect(space?.keyDown.text).toBe(' ');
    expect(space?.keyDown.type).toBe('keyDown');
    const left = literals.trustedPageKeys.ArrowLeft;
    expect(left?.keyDown.type).toBe('rawKeyDown');
    expect(left?.keyDown.text).toBeUndefined();
    expect(left?.keyUp.type).toBe('keyUp');
  });

  // tsc does not flag an extra field in a JSON module, so the exact parameter sets are pinned here: a parameter added to the host
  // has to be added to DispatchKeyParams in host-literals.d.ts too.
  it('the key parameter sets are exactly the fields of DispatchKeyParams that the host sends', () => {
    const base = ['code', 'key', 'modifiers', 'nativeVirtualKeyCode', 'type', 'windowsVirtualKeyCode'];
    const space = literals.trustedPageKeys.Space;
    expect(Object.keys(space?.keyDown ?? {}).sort()).toEqual([...base, 'text', 'unmodifiedText'].sort());
    expect(Object.keys(space?.keyUp ?? {}).sort()).toEqual(base);
    for (const name of ['ArrowLeft', 'ArrowRight']) {
      expect(Object.keys(literals.trustedPageKeys[name]?.keyDown ?? {}).sort()).toEqual(base);
      expect(Object.keys(literals.trustedPageKeys[name]?.keyUp ?? {}).sort()).toEqual(base);
    }
  });
});
