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
import barFixture from './fixtures/watch-bar.html?raw';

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
    expect(netflixDriver.onAction('down', api, false)).toBe('ring');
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

  it.each(['subtitle', 'audio'] as const)('the walk ring on a %s item that is not selected: `selected` false, its language not named either', (column) => {
    const api = driverApi();
    netflixDriver.onAction('down', api, false);
    if (column === 'audio') netflixDriver.onAction('left', api, false);
    expect(netflixDriver.onAction('down', api, false)).toBe('ring');
    const ringed = api.focus.current()!;
    expect(ringed.getAttribute('data-uia')).toMatch(new RegExp(`^${column}-item-(?!selected-)`));
    ringed.setAttribute('data-uia', `${column}-item-Polish`);

    const probeJson = evaluate(probeExpression);
    const domJson = evaluate(domExpression);

    expect(JSON.parse(probeJson)).toMatchObject({ insetRings: 1, panelRing: { column, selected: false, last: false } });
    expect((JSON.parse(domJson) as { ring: string }).ring).toBe(`${column}-item-*`);
    for (const json of [probeJson, domJson]) expect(json).not.toContain('Polish');

    netflixDriver.onPause!(api);
  });

  it('`last` is true only on the last item of the ringed column, which the walk of 14c turns at', () => {
    const api = driverApi();
    netflixDriver.onAction('down', api, false);
    const items = [...document.querySelectorAll<HTMLElement>('[data-uia="selector-audio-subtitle"] li[data-uia^="subtitle-item-"]')];
    // The ring as the engine paints it, without its scroll (jsdom has no `scrollIntoView`).
    api.focus.set(null);
    items.at(-1)!.style.setProperty('box-shadow', FOCUS_RING_INSET, 'important');

    expect(JSON.parse(evaluate(probeExpression))).toMatchObject({ panelRing: { column: 'subtitle', last: true } });

    netflixDriver.onPause!(api);
  });

  it('`controlsInDom` is the driver`s test for hidden controls: any `control-*` in the view, shown or not', () => {
    expect(JSON.parse(evaluate(domExpression))).toMatchObject({ controlsInDom: true });

    for (const control of document.querySelectorAll('[data-uia="watch-video"] [data-uia^="control-"]')) control.remove();

    expect(JSON.parse(evaluate(domExpression))).toMatchObject({ controlsInDom: false });
  });

  it('the panel gone and the ring dropped: `panel` false, no inset ring', () => {
    const api = driverApi();
    netflixDriver.onAction('down', api, false);
    document.querySelector('[data-uia="selector-audio-subtitle"]')!.remove();
    api.focus.set(null);

    expect(JSON.parse(evaluate(probeExpression))).toMatchObject({ insetRings: 0, rings: 0, panel: false, panelRing: null });
    expect(JSON.parse(evaluate(domExpression))).toMatchObject({ panel: false, ring: null });

    netflixDriver.onPause!(api);
  });
});

describe('step 14 probes on the control bar (ticket 13.6)', () => {
  it('`ringUia` names the control of the bar the driver put the ring on, and `barShown` says the bar is shown', () => {
    document.documentElement.innerHTML = new DOMParser().parseFromString(barFixture, 'text/html').documentElement.innerHTML;
    [...document.querySelectorAll<HTMLElement>('button')].forEach((button, index) => {
      button.getBoundingClientRect = () => ({ left: 20 + index * 100, right: 120 + index * 100, top: 900, bottom: 940, width: 100, height: 40, x: 20 + index * 100, y: 900 }) as DOMRect;
    });
    const api = driverApi();

    expect(JSON.parse(evaluate(probeExpression))).toMatchObject({ rings: 0, ringUia: null, barShown: true });
    expect(netflixDriver.onAction('down', api, false)).toBe('ring');
    expect(JSON.parse(evaluate(probeExpression))).toMatchObject({ rings: 1, ringUia: 'control-play-pause-play', insetRings: 0, barShown: true });
    expect(netflixDriver.onAction('right', api, false)).toBe('ring');
    expect(JSON.parse(evaluate(probeExpression))).toMatchObject({ rings: 1, ringUia: 'control-volume-high' });

    // A ring on a button outside the bar is no `ringUia`, and a bar with no control in the DOM is not shown.
    const knob = document.querySelector<HTMLElement>('[data-uia="timeline-knob"]')!;
    knob.scrollIntoView = () => {};
    api.focus.set(knob);
    expect(JSON.parse(evaluate(probeExpression))).toMatchObject({ rings: 1, ringUia: null });
    api.focus.set(null);
    document.querySelectorAll('[data-uia^="control-"]').forEach((control) => control.remove());
    expect(JSON.parse(evaluate(probeExpression))).toMatchObject({ rings: 0, ringUia: null, barShown: false });
    netflixDriver.onPause!(api);
  });
});