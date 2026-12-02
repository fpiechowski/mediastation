import { describe, expect, it } from 'vitest';
import { STAGE_HEIGHT, STAGE_WIDTH, stageFit } from './stage';

/** The stage rectangle in physical pixels for a screen of the given size at a `devicePixelRatio` (the viewport is the screen divided by it). */
const stageInPixels = (screenWidth: number, screenHeight: number, devicePixelRatio: number) => {
  const { scale, x, y } = stageFit(screenWidth / devicePixelRatio, screenHeight / devicePixelRatio);
  return {
    left: x * devicePixelRatio,
    top: y * devicePixelRatio,
    width: STAGE_WIDTH * scale * devicePixelRatio,
    height: STAGE_HEIGHT * scale * devicePixelRatio,
  };
};

describe('stageFit', () => {
  it.each([
    [3840, 2160],
    [2560, 1440],
    [1280, 720],
  ])('a 16:9 viewport of %s×%s CSS pixels gives the scale of its width over 1920 and no offset', (width, height) => {
    const fit = stageFit(width, height);
    expect(fit.scale).toBeCloseTo(width / STAGE_WIDTH, 12);
    expect(fit.x).toBeCloseTo(0, 9);
    expect(fit.y).toBeCloseTo(0, 9);
  });

  it.each([1, 1.5, 3])('a 3840×2160 screen at devicePixelRatio %s: the stage is 0, 0, 3840, 2160 in physical pixels', (ratio) => {
    const rect = stageInPixels(3840, 2160, ratio);
    expect(rect.left).toBeCloseTo(0, 6);
    expect(rect.top).toBeCloseTo(0, 6);
    expect(rect.width).toBeCloseTo(3840, 6);
    expect(rect.height).toBeCloseTo(2160, 6);
  });

  it.each([1, 1.5])('a 2560×1080 screen at devicePixelRatio %s gives the same rectangle in pixels (letterboxed left and right)', (ratio) => {
    const rect = stageInPixels(2560, 1080, ratio);
    expect(rect.left).toBeCloseTo(320, 6);
    expect(rect.top).toBeCloseTo(0, 6);
    expect(rect.width).toBeCloseTo(1920, 6);
    expect(rect.height).toBeCloseTo(1080, 6);
  });

  it('a viewport of 960×540 (200%) gives the scale 0.5 and no offset, as before', () => {
    expect(stageFit(960, 540)).toEqual({ scale: 0.5, x: 0, y: 0 });
  });

  it('a tall viewport is letterboxed above and below', () => {
    const fit = stageFit(1280, 800);
    expect(fit.scale).toBeCloseTo(2 / 3, 12);
    expect(fit.x).toBeCloseTo(0, 9);
    expect(fit.y).toBeCloseTo(40, 9);
  });
});
