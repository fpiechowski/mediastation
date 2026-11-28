// The slider of the volume panel of the Netflix player on `watch` (EXPERIENCE W3; AD-6 "Suwak", ticket 13.8, D3): one step of ↑ or ↓ is one press of the
// pointer on the slider at the point of the value the step reaches. No drag (AD-6, DW-366). A leaf module: it imports only `watch-dom.ts`.
import { pressPointerAt, WATCH_VIEW, type ActionTarget } from './watch-dom';

// One step of the key on the scale of 0–1 (decision 13.2: 10 %), and the distance below which the value counts as already there.
const STEP = 0.1;
const SAME = 0.005;
const SLIDER = '[data-uia="scrubber"]';
const RAIL = '[data-uia="scrubber-rail"]';

/**
 * ↑ or ↓ on the slider: the value of the player now (`video.volume`, never a copy in the driver) goes 10 % up or down within 0–100 %, and the
 * pointer presses the slider at the point of that value on its rail (the bottom is 0, the top is 100 %; measurement 13.1: 25 % and 75 % of the
 * height gave 0.207 and 0.796). `panel` when it pressed; `none` at the limit, without the `video` or without the slider. The press takes the mute
 * off, as the press of a user does: the key never mutes.
 */
export function volumeStep(document: Document, root: HTMLElement, key: 'up' | 'down'): ActionTarget {
  const video = document.querySelector<HTMLVideoElement>(`${WATCH_VIEW} video`);
  const slider = root.querySelector<HTMLElement>(SLIDER);
  if (video === null || slider === null) return 'none';
  const now = video.volume;
  const target = Math.min(1, Math.max(0, now + (key === 'up' ? STEP : -STEP)));
  if (Math.abs(target - now) < SAME) return 'none';
  const { left, top, bottom, width, height } = (slider.querySelector<HTMLElement>(RAIL) ?? slider).getBoundingClientRect();
  pressPointerAt(slider, { x: left + width / 2, y: Math.min(bottom, Math.max(top, bottom - target * height)) });
  return 'panel';
}
