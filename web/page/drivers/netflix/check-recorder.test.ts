// @vitest-environment jsdom
// Rejestrator kontroli `tools/check-netflix-dpad.ps1` (wpis 35): `Install-Recorder` i `Get-PageFacts` z
// `tools/check-netflix-dpad/helpers.ps1`, czytane z pliku, więc test sprawdza ten sam tekst, który kontrola wysyła na stronę.
// Każdy liczony `keydown` idzie do `msKeys` jako nazwa klawisza nawigacji albo `other`, `isTrusted` i cel w polu tekstowym,
// a `keys` faktów to tylko wpisy za licznikiem `msKeydown`, bo kroki 14 i 15 zerują sam licznik.
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import helpers from '../../../../tools/check-netflix-dpad/helpers.ps1?raw';
import { SWALLOWED_KEYS } from '../../runtime/raw-keys';

const TILE_SELECTOR = 'button[data-uia^="profile-selector+tile-"]';

/** Wyrażenie `-Expression "..."` z ciała funkcji PowerShella, z podstawionym `$TileSelector` jak w skrypcie. */
function expressionOf(name: string): string {
  const body = new RegExp(String.raw`^function ${name} \{\r?\n([\s\S]*?)\r?\n\}`, 'm').exec(helpers)?.[1];
  const expression = body === undefined ? undefined : /-Expression "([^"]*)"/.exec(body)?.[1];
  if (expression === undefined) throw new Error(`no -Expression in ${name} of tools/check-netflix-dpad/helpers.ps1`);
  return expression.replaceAll('$TileSelector', TILE_SELECTOR);
}

const installExpression = expressionOf('Install-Recorder');
const factsExpression = expressionOf('Get-PageFacts');

// Pośredni `eval`: wyrażenie biegnie w zasięgu globalnym jak `Runtime.evaluate`.
const evaluate = (expression: string): unknown => (0, eval)(expression);

interface Key {
  k: string;
  t: boolean;
  f: boolean;
}

interface Facts {
  keydown: number;
  keys: Key[];
  control: number;
  recorder: boolean;
}

const facts = () => JSON.parse(evaluate(factsExpression) as string) as Facts;
const recorder = () => console.info as unknown as { msKeys: Key[]; msKeydown: number };
const press = (target: EventTarget, key: string) => target.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true }));

const original = console.info;

beforeEach(() => {
  document.body.innerHTML = '<input id="field"><div id="editable" contenteditable="true"></div>';
  // jsdom nie liczy `isContentEditable`, a przeglądarka daje `true` dla elementu z `contenteditable`.
  Object.defineProperty(document.getElementById('editable')!, 'isContentEditable', { configurable: true, value: true });
  expect(evaluate(installExpression)).toBe('installed');
});

afterEach(() => {
  console.info = original;
});

describe('rejestrator kontroli: `msKeys` i `keys`', () => {
  it('klawisze nawigacji po nazwie, spacja jako `Space`, litera jako `other`', () => {
    for (const key of ['ArrowRight', ' ', 'q', 'PageUp', 'PageDown', 'Home', 'End', 'Backspace']) press(window, key);

    expect(recorder().msKeys.map((entry) => entry.k)).toEqual(['ArrowRight', 'Space', 'other', 'PageUp', 'PageDown', 'Home', 'End', 'Backspace']);
    expect(facts()).toMatchObject({ keydown: 8, recorder: true });
  });

  it('każdy klawisz `SWALLOWED_KEYS` z `raw-keys.ts` ma w rejestratorze swoją nazwę, a nie `other`', () => {
    for (const key of SWALLOWED_KEYS) press(window, key);

    expect(recorder().msKeys.map((entry) => entry.k)).toEqual([...SWALLOWED_KEYS].map((key) => (key === ' ' ? 'Space' : key)));
  });

  it('`f` true nad polem i nad elementem `contentEditable`, false na `window`; syntetyczne zdarzenia mają `t` false', () => {
    press(document.getElementById('field')!, 'a');
    press(document.getElementById('editable')!, 'ArrowLeft');
    press(window, 'ArrowLeft');

    expect(facts().keys).toEqual([
      { k: 'other', t: false, f: true },
      { k: 'ArrowLeft', t: false, f: true },
      { k: 'ArrowLeft', t: false, f: false },
    ]);
  });

  it('`Shift` i `Alt` nie trafiają do `msKeys` ani do licznika, a `Shift` liczy się jako klawisz kontrolny', () => {
    press(window, 'Shift');
    press(window, 'Alt');
    press(window, 'Enter');

    expect(recorder().msKeys).toEqual([{ k: 'Enter', t: false, f: false }]);
    expect(facts()).toMatchObject({ keydown: 1, control: 1 });
  });

  it('po `console.info.msKeydown = 0` i dwóch klawiszach `keys` ma tylko te dwa', () => {
    for (let i = 0; i < 3; i++) press(window, 'ArrowRight');
    expect(evaluate('console.info.msKeydown=0;true')).toBe(true);
    expect(facts()).toMatchObject({ keydown: 0, keys: [] });

    press(window, 'Escape');
    press(window, 'Tab');

    expect(facts()).toMatchObject({ keydown: 2, keys: [{ k: 'Escape' }, { k: 'Tab' }] });
    expect(recorder().msKeys).toHaveLength(5);
  });
});
