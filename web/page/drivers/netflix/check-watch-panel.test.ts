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
import episodesFixture from './fixtures/watch-episodes.html?raw';
import speedFixture from './fixtures/watch-speed.html?raw';
import volumeFixture from './fixtures/watch-volume.html?raw';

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
    // → walks −10 s and +10 s (they have a ring since W10, backlog-28) before the volume.
    for (let step = 0; step < 3; step++) expect(netflixDriver.onAction('right', api, false)).toBe('ring');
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
describe('step 14c probes on the speed and episode panels (ticket 13.7, D7)', () => {
  /** The cleaned dump with every button in view, as the page the check reads. */
  function load(html: string): void {
    document.documentElement.innerHTML = new DOMParser().parseFromString(html, 'text/html').documentElement.innerHTML;
    [...document.querySelectorAll<HTMLElement>('button, [role="button"]')].forEach((button, index) => {
      button.getBoundingClientRect = () => ({ left: 20 + index * 100, right: 120 + index * 100, top: 900, bottom: 940, width: 100, height: 40, x: 20 + index * 100, y: 900 }) as DOMRect;
      button.scrollIntoView = () => {};
    });
    window.history.replaceState(null, '', '/watch/1');
  }
  const probe = () => JSON.parse(evaluate(probeExpression)) as Record<string, unknown>;

  it('the speed panel: `panelKind` speed, the ring on the speed that is on (`active`), `rate` read, a move off it makes `active` false', () => {
    load(speedFixture);
    const video = document.querySelector('video')!;
    Object.defineProperty(video, 'playbackRate', { configurable: true, value: 1.25 });
    const api = driverApi();

    expect(netflixDriver.onAction('down', api, false)).toBe('ring');
    expect(probe()).toMatchObject({ panelKind: 'speed', insetRings: 1, rings: 0, rate: 1.25, panelRing: { kind: 'speed', active: true, uia: null, nowPlaying: null } });
    expect(netflixDriver.onAction('left', api, false)).toBe('ring');
    expect(probe()).toMatchObject({ panelKind: 'speed', insetRings: 1, panelRing: { kind: 'speed', active: false } });
    expect(netflixDriver.onAction('right', api, false)).toBe('ring');
    expect(probe()).toMatchObject({ panelRing: { kind: 'speed', active: true } });

    netflixDriver.onPause!(api);
  });

  it('the episode panel: `panelKind` episodes, the ring on the episode that plays (`nowPlaying`), and one step up it is not', () => {
    load(episodesFixture);
    const api = driverApi();

    expect(netflixDriver.onAction('down', api, false)).toBe('ring');
    expect(probe()).toMatchObject({ panelKind: 'episodes', insetRings: 1, panelRing: { kind: 'episodes', uia: 'episode-pane-item', nowPlaying: true, active: null } });
    expect(netflixDriver.onAction('up', api, false)).toBe('ring');
    expect(probe()).toMatchObject({ panelRing: { kind: 'episodes', uia: 'episode-pane-item', nowPlaying: false } });

    netflixDriver.onPause!(api);
  });

  it('the id of a season never leaves the page: the ring on a season is `season-pane-item-*`', () => {
    load(episodesFixture);
    const api = driverApi();
    netflixDriver.onAction('down', api, false);
    api.focus.current()!.setAttribute('data-uia', 'season-pane-item-81234567');

    const json = evaluate(probeExpression);

    expect(JSON.parse(json)).toMatchObject({ panelKind: 'episodes', panelRing: { kind: 'episodes', uia: 'season-pane-item-*' } });
    expect(json).not.toContain('81234567');

    netflixDriver.onPause!(api);
  });

  it('`seasonShown` and `episodeShown` follow the rule of the driver: the middle in the root and not `visibility: hidden`', () => {
    load(episodesFixture);
    const root = document.querySelector<HTMLElement>('[data-uia="selector-episode"]')!;
    const seasons = document.querySelector<HTMLElement>('[data-uia="season-pane"]')!;
    const episodes = document.querySelector<HTMLElement>('[data-uia="episode-pane"]')!;
    const at = (left: number) => () => ({ left, right: left + 600, top: 100, bottom: 800, width: 600, height: 700, x: left, y: 100 }) as DOMRect;
    root.getBoundingClientRect = at(1200);
    episodes.getBoundingClientRect = at(1200);
    seasons.getBoundingClientRect = at(-2000);

    expect(probe()).toMatchObject({ panelKind: 'episodes', episodeShown: true, seasonShown: false });

    seasons.getBoundingClientRect = at(1200);
    seasons.style.visibility = 'hidden';
    expect(probe()).toMatchObject({ episodeShown: true, seasonShown: false });

    seasons.style.visibility = 'visible';
    episodes.style.visibility = 'hidden';
    expect(probe()).toMatchObject({ episodeShown: false, seasonShown: true });
  });

  it('no episode panel, no speed panel: `panelKind` null, the fields of the episode panel null, `rate` read', () => {
    load(barFixture);

    expect(probe()).toMatchObject({ panelKind: null, panelRing: null, seasonShown: null, episodeShown: null, rate: expect.any(Number) as unknown });
  });

  it('the buttons of the open speed panel are no overlay in the view of the check (it mirrors `CHROME` of the driver)', () => {
    load(speedFixture);

    const dom = JSON.parse(evaluate(domExpression)) as { overlay: string[]; controls: string[]; panels: string[] };

    expect(dom.overlay).toEqual([]);
    expect(dom.panels).toEqual(['watch-video-speed-controls']);
    expect(dom.controls).toContain('control-speed');
    expect(dom.controls).toContain('playback-speed-item');
  });

  it('the buttons of the open episode panel are no overlay either', () => {
    load(episodesFixture);
    const items = document.querySelectorAll<HTMLElement>('[data-uia="episode-pane-item"]');
    const button = document.createElement('button');
    button.getBoundingClientRect = () => ({ left: 20, right: 120, top: 100, bottom: 140, width: 100, height: 40, x: 20, y: 100 }) as DOMRect;
    items[0]!.append(button);

    const dom = JSON.parse(evaluate(domExpression)) as { overlay: string[]; panels: string[] };

    expect(dom.overlay).toEqual([]);
    expect(dom.panels).toEqual(['selector-episode']);
  });
});

describe('step 14c probes on the volume panel and the timeline (ticket 13.8, D4)', () => {
  // A fresh driver module per test: the state of the bar and the panel is module state, and the tests before this block leave it behind.
  let driver: typeof netflixDriver;
  beforeEach(async () => {
    vi.resetModules();
    driver = (await import('./driver')).netflixDriver;
  });

  /** The cleaned dump with every button in view, as the page the check reads. */
  function load(html: string): void {
    document.documentElement.innerHTML = new DOMParser().parseFromString(html, 'text/html').documentElement.innerHTML;
    [...document.querySelectorAll<HTMLElement>('button, [role="button"]')].forEach((button, index) => {
      button.getBoundingClientRect = () => ({ left: 20 + index * 100, right: 120 + index * 100, top: 900, bottom: 940, width: 100, height: 40, x: 20 + index * 100, y: 900 }) as DOMRect;
      button.scrollIntoView = () => {};
    });
    window.history.replaceState(null, '', '/watch/1');
  }
  const probe = () => JSON.parse(evaluate(probeExpression)) as Record<string, unknown>;

  it('the volume panel: `panelKind` volume, the inset ring on the slider (`uia` scrubber), `volume` and `muted` read from the video', () => {
    load(volumeFixture);
    const video = document.querySelector('video')!;
    video.volume = 0.3;
    video.muted = true;
    const api = driverApi();

    expect(driver.onAction('down', api, false)).toBe('ring');

    expect(probe()).toMatchObject({ panelKind: 'volume', insetRings: 1, rings: 0, volume: 0.3, muted: true, panelRing: { kind: 'volume', uia: 'scrubber', active: null, nowPlaying: null } });
    driver.onPause!(api);
  });

  it('`ringUia` names the timeline when the outer ring stands on the whole timeline, and a ring on its knob is none', () => {
    load(barFixture);
    const timeline = document.querySelector<HTMLElement>('[data-uia="timeline"]')!;
    timeline.getBoundingClientRect = () => ({ left: 100, right: 1800, top: 850, bottom: 870, width: 1700, height: 20, x: 100, y: 850 }) as DOMRect;
    timeline.scrollIntoView = () => {};
    const api = driverApi();

    expect(driver.onAction('down', api, false)).toBe('ring');
    expect(driver.onAction('up', api, false)).toBe('ring');

    expect(probe()).toMatchObject({ rings: 1, ringUia: 'timeline', insetRings: 0, barShown: true, panelKind: null });
    const knob = document.querySelector<HTMLElement>('[data-uia="timeline-knob"]')!;
    knob.scrollIntoView = () => {};
    api.focus.set(knob);
    expect(probe()).toMatchObject({ rings: 1, ringUia: null });
    driver.onPause!(api);
  });

  it('the open volume panel is a panel of the view of the check, with no overlay button; no video: `volume` and `muted` are null', () => {
    load(volumeFixture);

    const dom = JSON.parse(evaluate(domExpression)) as { overlay: string[]; panels: string[] };

    expect(dom.panels).toEqual(['watch-video-volume-content']);
    expect(dom.overlay).toEqual([]);
    document.querySelector('video')!.remove();
    expect(probe()).toMatchObject({ volume: null, muted: null });
  });
});
