// @vitest-environment jsdom
// Fixtures of the control bar and of the episode, speed and volume panels (measurement of ticket 13.1, 2026-11-27, UM760). Entries 6-8 of
// epic-netflix-player test against them, so they do not depend on the machine where the spike ran. The text of the fixtures is replaced
// (AD-13), so these tests check structure: which controls, which panel items, and that the guard finds nothing.
import { describe, expect, it } from 'vitest';
import { findForbidden } from './fixture-guard';
import bar from './fixtures/watch-bar.html?raw';
import episodes from './fixtures/watch-episodes.html?raw';
import speed from './fixtures/watch-speed.html?raw';
import volume from './fixtures/watch-volume.html?raw';

const parse = (html: string) => new DOMParser().parseFromString(html, 'text/html');
const uia = (document: Document, value: string) => document.querySelectorAll(`[data-uia="${value}"]`);

const FIXTURES = { 'watch-bar': bar, 'watch-episodes': episodes, 'watch-speed': speed, 'watch-volume': volume };

// The controls of the bar as measured: the volume control is `control-volume-high` while the sound is on.
const BAR_CONTROLS = ['control-nav-back', 'control-flag', 'control-play-pause-play', 'control-back10', 'control-forward10', 'control-volume-high', 'control-next', 'control-episodes', 'control-audio-subtitle', 'control-speed', 'control-fullscreen-enter'];

describe('fixtures of the player bar and panels', () => {
  it.each(Object.entries(FIXTURES))('%s: the guard finds nothing and no id of a video is left', (_name, html) => {
    expect(findForbidden(html)).toEqual([]);
    expect(html).not.toMatch(/\/watch\/\d{5,}/);
    expect(html).not.toMatch(/\d{6,}/);
  });

  it.each(Object.entries(FIXTURES))('%s: it is a `watch` page with the player and the bar', (_name, html) => {
    const document = parse(html);

    expect(uia(document, 'watch-video')).toHaveLength(1);
    expect(document.querySelector('[data-uia="watch-video"] video')).not.toBeNull();
    for (const control of BAR_CONTROLS) expect(uia(document, control).length, control).toBeGreaterThanOrEqual(1);
  });

  it('the bar has the timeline with its bar and knob, and the container of the controls', () => {
    const document = parse(bar);

    for (const name of ['controls-standard', 'timeline', 'timeline-bar', 'timeline-knob', 'controls-time-remaining']) expect(uia(document, name), name).toHaveLength(1);
    expect(uia(document, 'timeline-knob')[0]!.localName).toBe('button');
    expect(uia(document, 'selector-episode')).toHaveLength(0);
  });

  it('the episode panel has the seasons, the episodes and the one that plays now', () => {
    const document = parse(episodes);
    const panel = document.querySelector('[data-uia="selector-episode"]')!;

    expect(panel).not.toBeNull();
    // 11 seasons and 12 episodes in the dump: the list of seasons is whole, the episodes are cut at MAX_PANEL_ITEMS.
    expect(panel.querySelectorAll('[data-uia^="season-pane-item-"]')).toHaveLength(11);
    expect(panel.querySelectorAll('[data-uia="episode-pane-item"]')).toHaveLength(12);
    expect(panel.querySelectorAll('[data-uia="episode-pane-item-now-playing"]')).toHaveLength(1);
    expect(panel.querySelectorAll('[data-uia="episode-pane-item-preview-open"]')).toHaveLength(1);
    expect(panel.querySelector('[data-uia="episode-pane-back"]')).not.toBeNull();
  });

  it('the episode panel tells the current season and the episode that plays by `aria-selected` (ticket 13.7, W3)', () => {
    const panel = parse(episodes).querySelector('[data-uia="selector-episode"]')!;
    const selected = (selector: string) => [...panel.querySelectorAll<HTMLElement>(`${selector}[aria-selected="true"]`)];

    expect(panel.querySelectorAll('[role="option"]')).toHaveLength(24);
    expect(selected('[data-uia^="season-pane-item-"]').map((season) => season.getAttribute('data-uia'))).toEqual(['season-pane-item-11']);
    const playing = selected('[data-uia="episode-pane-item"]');
    expect(playing).toHaveLength(1);
    expect(playing[0]!.querySelector('[data-uia="episode-pane-item-now-playing"]')).not.toBeNull();
    expect(panel.querySelector('[data-uia="episode-pane-back"]')!.getAttribute('role')).toBe('option');
  });

  it('the speed panel has five items, one of them the active one', () => {
    const panel = parse(speed).querySelector('[data-uia="watch-video-speed-controls"]')!;

    expect(panel).not.toBeNull();
    expect(panel.querySelectorAll('[data-uia^="playback-speed-item"]')).toHaveLength(5);
    expect(panel.querySelectorAll('[data-uia="playback-speed-item-active"]')).toHaveLength(1);
    for (const item of panel.querySelectorAll('[data-uia^="playback-speed-item"]')) expect(item.getAttribute('role')).toBe('button');
  });

  it('the volume panel is one slider with its rail, the filled part and the knob', () => {
    const panel = parse(volume).querySelector('[data-uia="watch-video-volume-content"]')!;
    const slider = panel.querySelector('[data-uia="scrubber"]')!;

    expect(slider.getAttribute('role')).toBe('slider');
    for (const part of ['scrubber-rail', 'scrubber-rail-filled', 'scrubber-knob']) expect(slider.querySelector(`[data-uia="${part}"]`), part).not.toBeNull();
  });
});
