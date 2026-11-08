// @vitest-environment jsdom
// The recorder of the check `tools/check-netflix-dpad.ps1` (entry 35, story 7.39): `Install-Recorder` and `Get-PageFacts` from
// `tools/check-netflix-dpad/helpers.ps1`, read from the file, so the test checks the same text the check sends to the page.
// Each counted `keydown` goes to `msKeys` as the name of a navigation key or `other`, `isTrusted`, a target in a text field,
// the modifiers held (`m`) and `repeat` (`r`); the facts' `keys` are only the entries behind the `msKeydown` counter, because
// steps 14 and 15 zero the counter alone.
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import helpers from '../../../../tools/check-netflix-dpad/helpers.ps1?raw';
import { SWALLOWED_KEYS } from '../../runtime/raw-keys';

const TILE_SELECTOR = 'button[data-uia^="profile-selector+tile-"]';

/** The `-Expression "..."` of a PowerShell function body, with `$TileSelector` put in as the script does. */
function expressionOf(name: string): string {
  const body = new RegExp(String.raw`^function ${name} \{\r?\n([\s\S]*?)\r?\n\}`, 'm').exec(helpers)?.[1];
  const expression = body === undefined ? undefined : /-Expression "([^"]*)"/.exec(body)?.[1];
  if (expression === undefined) throw new Error(`no -Expression in ${name} of tools/check-netflix-dpad/helpers.ps1`);
  return expression.replaceAll('$TileSelector', TILE_SELECTOR);
}

const installExpression = expressionOf('Install-Recorder');
const factsExpression = expressionOf('Get-PageFacts');

// Indirect `eval`: the expression runs in the global scope, as with `Runtime.evaluate`.
const evaluate = (expression: string): unknown => (0, eval)(expression);

interface Key {
  k: string;
  t: boolean;
  f: boolean;
  m: string;
  r: boolean;
}

interface Facts {
  keydown: number;
  keys: Key[];
  control: number;
  recorder: boolean;
}

const facts = () => JSON.parse(evaluate(factsExpression) as string) as Facts;
const recorder = () => console.info as unknown as { msKeys: Key[]; msKeydown: number };
const press = (target: EventTarget, key: string, init: KeyboardEventInit = {}) =>
  target.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, ...init }));

const original = console.info;

beforeEach(() => {
  document.body.innerHTML = '<input id="field"><div id="editable" contenteditable="true"></div>';
  // jsdom does not compute `isContentEditable`, while the browser gives `true` for an element with `contenteditable`.
  Object.defineProperty(document.getElementById('editable')!, 'isContentEditable', { configurable: true, value: true });
  expect(evaluate(installExpression)).toBe('installed');
});

afterEach(() => {
  console.info = original;
});

describe('check recorder: `msKeys` and `keys`', () => {
  it('names navigation keys, the space as `Space` and a letter as `other`', () => {
    for (const key of ['ArrowRight', ' ', 'q', 'PageUp', 'PageDown', 'Home', 'End', 'Backspace']) press(window, key);

    expect(recorder().msKeys.map((entry) => entry.k)).toEqual(['ArrowRight', 'Space', 'other', 'PageUp', 'PageDown', 'Home', 'End', 'Backspace']);
    expect(facts()).toMatchObject({ keydown: 8, recorder: true });
  });

  it('gives every key of `SWALLOWED_KEYS` in `raw-keys.ts` its own name, not `other`', () => {
    for (const key of SWALLOWED_KEYS) press(window, key);

    expect(recorder().msKeys.map((entry) => entry.k)).toEqual([...SWALLOWED_KEYS].map((key) => (key === ' ' ? 'Space' : key)));
  });

  it('`f` is true over a field and over a `contentEditable` element, false on `window`; synthetic events have `t` false', () => {
    press(document.getElementById('field')!, 'a');
    press(document.getElementById('editable')!, 'ArrowLeft');
    press(window, 'ArrowLeft');

    expect(facts().keys).toEqual([
      { k: 'other', t: false, f: true, m: '', r: false },
      { k: 'ArrowLeft', t: false, f: true, m: '', r: false },
      { k: 'ArrowLeft', t: false, f: false, m: '', r: false },
    ]);
  });

  it('keeps `Shift` and `Alt` out of `msKeys` and the counter, and counts `Shift` as the control key', () => {
    press(window, 'Shift');
    press(window, 'Alt');
    press(window, 'Enter');

    expect(recorder().msKeys).toEqual([{ k: 'Enter', t: false, f: false, m: '', r: false }]);
    expect(facts()).toMatchObject({ keydown: 1, control: 1 });
  });

  it('after `console.info.msKeydown = 0` and two keys, `keys` holds only those two', () => {
    for (let i = 0; i < 3; i++) press(window, 'ArrowRight');
    expect(evaluate('console.info.msKeydown=0;true')).toBe(true);
    expect(facts()).toMatchObject({ keydown: 0, keys: [] });

    press(window, 'Escape');
    press(window, 'Tab');

    expect(facts()).toMatchObject({ keydown: 2, keys: [{ k: 'Escape' }, { k: 'Tab' }] });
    expect(recorder().msKeys).toHaveLength(5);
  });
});

describe('check recorder: modifiers and `repeat` (story 7.39, DW-153)', () => {
  it('records `altKey` as `alt`, the way an arrow with the Alt of Set-Front still down would come', () => {
    press(window, 'ArrowRight', { altKey: true });

    expect(recorder().msKeys).toEqual([{ k: 'ArrowRight', t: false, f: false, m: 'alt', r: false }]);
  });

  it('joins `ctrlKey` and `shiftKey` as `ctrl+shift`, and records `metaKey` as `meta`', () => {
    press(window, 'ArrowDown', { ctrlKey: true, shiftKey: true });
    press(window, 'Enter', { metaKey: true });

    expect(recorder().msKeys.map((entry) => entry.m)).toEqual(['ctrl+shift', 'meta']);
  });

  it('records `repeat: true` as `r` true, and a key without it as false', () => {
    press(window, 'ArrowRight');
    press(window, 'ArrowRight', { repeat: true });

    expect(recorder().msKeys.map((entry) => entry.r)).toEqual([false, true]);
  });

  it('the facts\' `keys` carry `m` and `r`', () => {
    press(window, 'ArrowLeft', { altKey: true, repeat: true });

    expect(facts()).toMatchObject({ keydown: 1, keys: [{ k: 'ArrowLeft', t: false, f: false, m: 'alt', r: true }] });
  });
});
