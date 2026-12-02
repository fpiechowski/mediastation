/** The stage the shell is drawn on, in CSS pixels (AD-8): the same 1920×1080 as the keyboard window's stage. */
export const STAGE_WIDTH = 1920;
export const STAGE_HEIGHT = 1080;

/** Where the stage sits in the viewport: `scale` is the factor, `x` and `y` the offset of its top-left corner, in CSS pixels. */
export interface StageFit {
  scale: number;
  x: number;
  y: number;
}

/**
 * Fits the stage into a viewport of the given size in CSS pixels: the largest scale that keeps the whole stage, centered.
 * Pure arithmetic of what `fitStage` in `main.tsx` does with `window.innerWidth` and `window.innerHeight` (AD-8, "Przestrzeń współrzędnych").
 * App is PerMonitorV2, so WebView2 draws at the scale of the monitor and the viewport is the screen in physical pixels divided by
 * `devicePixelRatio` (3840×2160 at 300% is 1280×720); the stage then covers the same physical pixels at every scale.
 */
export function stageFit(viewportWidth: number, viewportHeight: number): StageFit {
  const scale = Math.min(viewportWidth / STAGE_WIDTH, viewportHeight / STAGE_HEIGHT);
  return {
    scale,
    x: (viewportWidth - STAGE_WIDTH * scale) / 2,
    y: (viewportHeight - STAGE_HEIGHT * scale) / 2,
  };
}
