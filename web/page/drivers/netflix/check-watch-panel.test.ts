// @vitest-environment jsdom
// Ticket 12.9: the probes of step 14 of `tools/check-netflix-dpad.ps1` on the audio and subtitle panel. The expressions are read from
// `tools/check-netflix-dpad/page-expressions.ps1` with the ring tokens put in as the check does, so this tests the very text the check
// sends to the page: the inset ring is counted, and the language in the ringed item's `data-uia` never leaves the page.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import pageExpressions from '../../../../tools/check-netflix-dpad/page-expressions.ps1?raw';
import type { DriverApi } from '../../runtime/driver';
import { createFocusEngine, FOCUS_RING, FOCUS_RING_INSET } from '../../runtime/focus';
import { netflixDriver } from './driver';
import panelFixture from './fixtures/watch-audio-subtitle.html?raw';

/** Content of the here-string `$Name = @' ... '@` of the PowerShell file. */
function hereString(source: string, name: string): string {
  const match = new RegExp(String.raw`^\$${name} = @'\r?\n([\s\S]*?)\r?\n'@`, 'm').exec(source);
  if (match === null) throw new Error(`no here-string $${name} in tools/check-netflix-dpad/page-expressions.ps1`);
  return match[1]!;
}

const withRings = (template: string) => template.replaceAll('__RING_INSET__', FOCUS_RING_INSET).replaceAll('__RING__', FOCUS_RING);
const probeExpression = withRings(hereString(pageExpressions, 'WatchProbeTemplate'));
const domExpression = withRings(hereString(pageExpressions, 'WatchDomTemplate'));

// Indirect `eval`: the expression runs in the global scope as with `Runtime.evaluate`.
const evaluate = (expression: string): string => (0, eval)(expression) as string;

function driverApi(): DriverApi {
  return { document, focus: createFocusEngine(window), history: window.history, navigate: () => {}, reloadPaused: () => false, trustedKey: () => {} };
}

beforeEach(() => {
  vi.useFakeTimers();
  window.innerWidth = 1899;
  document.documentElement.innerHTML = new DOMParser().parseFromString(panelFixture, 'text/html').documentElement.innerHTML;
  window.history.replaceState(null, '', '/watch/1');
});

afterEach(() => {
  vi.useRealTimers();
});

describe('step 14 probes on the audio and subtitle panel', () => {
  it('the inset ring the driver put on the subtitle selection: counted, its column and `selected` named, its language not', () => {
    const api = driverApi();
    expect(netflixDriver.onAction('down', api)).toBe('ring');
    const ringed = api.focus.current()!;
    ringed.setAttribute('data-uia', 'subtitle-item-selected-Polish');

    const probeJson = evaluate(probeExpression);
    const domJson = evaluate(domExpression);

    expect(JSON.parse(probeJson)).toMatchObject({ insetRings: 1, rings: 0, panel: true, panelRing: { column: 'subtitle', selected: true } });
    const dom = JSON.parse(domJson) as { ring: string | null; panel: boolean };
    expect(dom.ring).toBe('subtitle-item-selected-*');
    expect(dom.panel).toBe(true);
    for (const json of [probeJson, domJson]) expect(json).not.toContain('Polish');

    netflixDriver.onPause!(api);
  });

  it('the panel gone and the ring dropped: `panel` false, no inset ring', () => {
    const api = driverApi();
    netflixDriver.onAction('down', api);
    document.querySelector('[data-uia="selector-audio-subtitle"]')!.remove();
    api.focus.set(null);

    expect(JSON.parse(evaluate(probeExpression))).toMatchObject({ insetRings: 0, rings: 0, panel: false, panelRing: null });
    expect(JSON.parse(evaluate(domExpression))).toMatchObject({ panel: false, ring: null });

    netflixDriver.onPause!(api);
  });
});
