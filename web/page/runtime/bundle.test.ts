// Artefakt AD-6: prawdziwy build esbuild (proces potomny) i wykonanie pliku tak, jak robi to host
// (BrowserLaunch.BuildInitScript). Plik jest poza `tsc` (tsconfig.json: exclude), bo potrzebuje API Node bez @types/node;
// Vitest i tak go transpiluje i uruchamia.
import { execFileSync } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { afterAll, beforeAll, describe, expect, it, vi } from 'vitest';

const BANNER = '// MediaStation PageRuntime (esbuild IIFE, AD-6)';
const script = fileURLToPath(new URL('../../scripts/build-page.mjs', import.meta.url));

let dir = '';
let bundle = '';

beforeAll(() => {
  dir = mkdtempSync(join(tmpdir(), 'ms-page-bundle-'));
  const outfile = join(dir, 'runtime.js');
  execFileSync(process.execPath, [script, '--outfile', outfile], { stdio: 'pipe' });
  bundle = readFileSync(outfile, 'utf8');
}, 60_000);

afterAll(() => {
  if (dir) rmSync(dir, { recursive: true, force: true });
});

// Ten sam kształt co BrowserLaunch.BuildInitScript w C#.
function initScript(file: string, config: unknown): string {
  return `(function (__msPageConfig) {\n${file}\n})(${JSON.stringify(config)});`;
}

function run(file: string, win: Record<string, unknown>, config: unknown) {
  new Function('window', initScript(file, config))(win);
}

function fakeWindow(): Record<string, unknown> {
  const win: Record<string, unknown> = {
    navigator: { webdriver: false },
    addEventListener: () => {},
    // `service: netflix` ma driver, więc runtime startuje obserwatory ekranów i odtwarzania; rozpoznawanie sprawdza bundle.dom.test.ts.
    document: { addEventListener: () => {} },
    location: { pathname: '/browse' },
    MutationObserver: class {
      observe() {}
    },
  };
  win.top = win;
  return win;
}

const config = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };

// Wyrażenie hosta dla `id: t-1`, `key: up`; ten sam plik czyta BrowserHostTests.Transport.cs.
const fixture = fileURLToPath(new URL('../../../tools/fixtures/page-deliver-expression.txt', import.meta.url));

// Okno z prawdziwym EventTarget, żeby wyrażenie przeszło przez dispatchEvent i CustomEvent jak w przeglądarce.
function eventWindow() {
  const info: string[] = [];
  const win = Object.assign(new EventTarget(), {
    navigator: { webdriver: false },
    console: { info: (message: string) => info.push(message) },
    __msBridge: () => {},
    document: { addEventListener: () => {} },
    location: { pathname: '/browse' },
    MutationObserver: class {
      observe() {}
    },
  }) as EventTarget & Record<string, unknown>;
  win.top = win;
  return { win, info };
}

describe('page bundle (esbuild IIFE)', () => {
  it('wyrażenie hosta z fixture’u na usłudze bez drivera daje handled i wpis, nie dodaje kluczy do window, a drugi raz daje duplicate', () => {
    const { win, info } = eventWindow();
    const expression = readFileSync(fixture, 'utf8').trim();
    const evaluate = new Function('window', `return ${expression};`) as (w: unknown) => unknown;

    expect(evaluate(win)).toBeNull();

    run(bundle, win, { ...config, service: 'browserhost-sample' });
    const keys = Object.keys(win).sort();

    expect(evaluate(win)).toBe('handled');
    expect(info).toEqual(['[MediaStation] action up']);
    expect(Object.keys(win).sort()).toEqual(keys);
    expect(keys).not.toContain('__msDeliver');

    expect(evaluate(win)).toBe('duplicate');
    expect(info).toHaveLength(1);
  });

  it('zdarzenie bez detail nic nie robi na prawdziwym EventTarget', () => {
    const { win, info } = eventWindow();
    run(bundle, win, config);

    expect(() => win.dispatchEvent(new Event('__msDeliver'))).not.toThrow();
    expect(() => win.dispatchEvent(new CustomEvent('__msDeliver'))).not.toThrow();
    expect(info).toEqual([]);
  });

  it('zaczyna się od bannera i nie ma importów ani eksportów na najwyższym poziomie', () => {
    expect(bundle.split(/\r?\n/)[0]).toBe(BANNER);
    expect(bundle).not.toMatch(/^\s*(import|export)\b/m);
    expect(bundle).not.toMatch(/^\s*var\s+\w+\s*=\s*\(\(\)\s*=>/m);
    // AD-7: nazwa zdarzenia dochodzi w configu hosta.
    expect(bundle).not.toContain('__msDeliver');
  });

  it('owinięty jak w hoście wysyła hello do bindingu i nie dodaje kluczy do window', () => {
    const win = fakeWindow();
    const binding = vi.fn<(json: string) => void>();
    win.__msBridge = binding;
    const keys = Object.keys(win).sort();

    run(bundle, win, config);

    expect(binding).toHaveBeenCalledTimes(1);
    expect(JSON.parse(binding.mock.calls[0]![0])).toEqual({
      v: 1,
      type: 'hello',
      id: null,
      payload: { service: 'netflix', driverVersion: '0.0.0', webdriver: false },
    });
    expect(Object.keys(win).sort()).toEqual(keys);
  });

  it.each([';', '// x'])('plik zakończony %s nadal jest poprawnym skryptem', (tail) => {
    const win = fakeWindow();
    const binding = vi.fn<(json: string) => void>();
    win.__msBridge = binding;

    run(`${bundle}\n${tail}`, win, { ...config, driverVersion: null });

    expect(binding).toHaveBeenCalledTimes(1);
    expect(JSON.parse(binding.mock.calls[0]![0]).payload.driverVersion).toBeNull();
  });
});
