// @vitest-environment jsdom
// The recorder of the check `tools/check-netflix-dpad.ps1` (entry 35, story 7.39): `Install-Recorder` and `Get-PageFacts` from
// `tools/check-netflix-dpad/helpers.ps1`, read from the file, so the test checks the same text the check sends to the page.
// Each counted `keydown` goes to `msKeys` as the name of a navigation key or `other`, `isTrusted`, a target in a text field,
// the modifiers held (`m`) and `repeat` (`r`); the facts' `keys` are only the entries behind the `msKeydown` counter, because
// steps 14 and 15 zero the counter alone. Since ticket 8.19 (DW-267) `k` is also the UI Events name of a key of a device, and the lists
// `msKeyTimes` and `msKeyCodes` (0 for `other`) run beside `msKeys`; the cases of DW-270 pin that part of the recorder.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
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
  keyTimes: number[];
  keyCodes: number[];
  control: number;
  recorder: boolean;
}

interface Recorder {
  msKeys: Key[];
  msKeyTimes: number[];
  msKeyCodes: number[];
  msKeydown: number;
}

const facts = () => JSON.parse(evaluate(factsExpression) as string) as Facts;
const recorder = () => console.info as unknown as Recorder;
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
  vi.restoreAllMocks();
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

describe('check recorder: the name, the time and the code of a key (ticket 8.19, DW-270)', () => {
  it('names a key of a device by its UI Events name and records its `keyCode`', () => {
    press(window, 'AudioVolumeUp', { keyCode: 175 });
    press(window, 'F5', { keyCode: 116 });
    press(window, 'Unidentified', { keyCode: 229 });

    expect(recorder().msKeys.map((entry) => entry.k)).toEqual(['AudioVolumeUp', 'F5', 'Unidentified']);
    expect(recorder().msKeyCodes).toEqual([175, 116, 229]);
    expect(facts()).toMatchObject({ keydown: 3, keyCodes: [175, 116, 229] });
  });

  it('names a navigation key with its `keyCode`', () => {
    press(window, 'ArrowRight', { keyCode: 39 });
    press(window, ' ', { keyCode: 32 });

    expect(recorder().msKeys.map((entry) => entry.k)).toEqual(['ArrowRight', 'Space']);
    expect(recorder().msKeyCodes).toEqual([39, 32]);
  });

  it('records `other` with the code 0, whatever the `keyCode` of the event: no text of a typed key leaves the page', () => {
    // A letter (also with a `keyCode`), a Polish letter, a digit, the keys of typing, and a lower-case ligature of a layout.
    for (const [key, keyCode] of [['q', 81], ['ą', 0], ['1', 49], ['Dead', 229], ['Process', 229], ['Compose', 229], ['ch', 0]] as const) press(window, key, { keyCode });

    expect(recorder().msKeys.map((entry) => entry.k)).toEqual(['other', 'other', 'other', 'other', 'other', 'other', 'other']);
    expect(recorder().msKeyCodes).toEqual([0, 0, 0, 0, 0, 0, 0]);
    expect(facts()).toMatchObject({ keydown: 7, keyCodes: [0, 0, 0, 0, 0, 0, 0] });
  });

  it('names a capitalised ligature as it is: a known gap, no list of the UI Events names (DW-270)', () => {
    press(window, 'Ch', { keyCode: 67 });

    expect(recorder().msKeys.map((entry) => entry.k)).toEqual(['Ch']);
    expect(recorder().msKeyCodes).toEqual([67]);
  });

  it('puts `Date.now()` into `msKeyTimes` for every counted key, and nothing for `Shift` and `Alt`', () => {
    // The listeners of the earlier cases stay on `window` and call `Date.now()` too, so the clock is a value that is set before each key.
    let clock = 0;
    vi.spyOn(Date, 'now').mockImplementation(() => clock);
    clock = 1_700_000_000_001;
    press(window, 'ArrowLeft', { keyCode: 37 });
    clock = 1_700_000_000_100;
    press(window, 'Shift');
    press(window, 'Alt');
    clock = 1_700_000_000_250;
    press(window, 'q', { keyCode: 81 });
    clock = 1_700_000_000_900;
    press(window, 'Enter', { keyCode: 13 });

    expect(recorder().msKeyTimes).toEqual([1_700_000_000_001, 1_700_000_000_250, 1_700_000_000_900]);
    expect(recorder().msKeyCodes).toEqual([37, 0, 13]);
    expect(facts()).toMatchObject({ keydown: 3, keyTimes: [1_700_000_000_001, 1_700_000_000_250, 1_700_000_000_900], keyCodes: [37, 0, 13] });
  });

  it('keeps the three lists in step and 500 long: the first key falls out of all of them together', () => {
    let clock = 0;
    vi.spyOn(Date, 'now').mockImplementation(() => clock);
    for (let i = 1; i <= 501; i++) {
      clock = 1_000 + i;
      press(window, 'ArrowRight', { keyCode: i });
    }

    const lists = recorder();
    expect(lists.msKeydown).toBe(501);
    expect(lists.msKeys).toHaveLength(500);
    expect(lists.msKeyTimes).toHaveLength(500);
    expect(lists.msKeyCodes).toHaveLength(500);
    expect(lists.msKeyTimes[0]).toBe(1_002);
    expect(lists.msKeyCodes[0]).toBe(2);
    expect(lists.msKeyCodes[499]).toBe(501);
    // The facts give the entries behind the counter, at most the 500 that are kept.
    const seen = facts();
    expect(seen.keydown).toBe(501);
    expect(seen.keys).toHaveLength(500);
    expect(seen.keyTimes).toHaveLength(500);
    expect(seen.keyCodes).toHaveLength(500);
    expect(seen.keyCodes[0]).toBe(2);
  });

  it('after `console.info.msKeydown = 0` the facts give no time and no code, and then only those of the next two keys', () => {
    for (let i = 0; i < 3; i++) press(window, 'ArrowRight', { keyCode: 39 });
    expect(evaluate('console.info.msKeydown=0;true')).toBe(true);
    expect(facts()).toMatchObject({ keydown: 0, keys: [], keyTimes: [], keyCodes: [] });

    press(window, 'Escape', { keyCode: 27 });
    press(window, 'q', { keyCode: 81 });

    const seen = facts();
    expect(seen.keydown).toBe(2);
    expect(seen.keys.map((entry) => entry.k)).toEqual(['Escape', 'other']);
    expect(seen.keyTimes).toHaveLength(2);
    expect(seen.keyCodes).toEqual([27, 0]);
    expect(recorder().msKeyTimes).toHaveLength(5);
    expect(recorder().msKeyCodes).toHaveLength(5);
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
