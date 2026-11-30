// Geometry of the "running in the background" dot on a tab (ticket 14.12). The shell tests run without a DOM (AD-13), so the
// test computes the gaps from the rules of tokens.css: the halo has to keep 24px from the right edge of the pill and 24px from
// the end of the label, and the dot must not move or resize with the tab state.
import { describe, expect, it } from 'vitest';
import rawDesign from '../../../_bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md?raw';
import tokensCss from './tokens.css?raw';

// Minimum gap from the halo to the label and to the pill edge: the spacing scale step 24px of DESIGN.md (ticket 14.12).
const MIN_GAP = 24;
const css = tokensCss.replaceAll('\r\n', '\n');

/** The block of a rule in tokens.css, from the selector to the closing brace. */
function rule(selector: string): string {
  const start = css.indexOf(`\n${selector} {`);
  expect(start, selector).toBeGreaterThanOrEqual(0);
  return css.slice(start, css.indexOf('}', start));
}

/** The custom properties of the `:root` block. */
function rootProperty(name: string): string {
  const root = /:root\s*\{([\s\S]*?)\n\}/.exec(css)?.[1] ?? '';
  const match = new RegExp(`(?:^|\\n)\\s*${name}:\\s*([^;]+);`).exec(root);
  if (match === null) throw new Error(`tokens.css :root has no ${name}`);
  return (match[1] ?? '').trim();
}

/** The value of a declaration in a rule block, with `var(--x)` resolved from `:root`; undefined when the rule has none. */
function declaration(block: string, property: string): string | undefined {
  const match = new RegExp(`(?:^|[\\n;{\\s])${property}:\\s*([^;]+);`).exec(block);
  if (match === null) return undefined;
  return (match[1] ?? '').trim().replace(/var\((--[\w-]+)\)/g, (_, name: string) => rootProperty(name));
}

const px = (value: string | undefined, what: string): number => {
  const match = /^(-?\d+(?:\.\d+)?)px$/.exec(value ?? '');
  if (match === null) throw new Error(`${what} is not a px length: ${String(value)}`);
  return Number(match[1]);
};

const tab = rule('.tab');
const dot = rule('.tab-running-dot');

// padding: top right bottom left; the geometry needs the right and the left one.
const paddingParts = (declaration(tab, 'padding') ?? '').split(/\s+/);
const paddingRight = px(paddingParts[1], '.tab padding-right');
const paddingLeft = px(paddingParts[3], '.tab padding-left');
const right = px(declaration(dot, 'right'), '.tab-running-dot right');
const width = px(declaration(dot, 'width'), '.tab-running-dot width');
// box-shadow: 0 0 0 <spread> <colour>; the halo is the spread.
const halo = px(/^0 0 0 (\d+px)\b/.exec(declaration(dot, 'box-shadow') ?? '')?.[1], '.tab-running-dot halo');

describe('the running dot on a tab', () => {
  it('keeps the halo 24px or more from the right edge of the pill', () => {
    expect(right - halo).toBeGreaterThanOrEqual(MIN_GAP);
  });

  it('keeps the halo 24px or more from the end of the label', () => {
    // The label ends at the padding-right of the pill; the dot is out of the flow, so it does not move the label.
    expect(paddingRight - (right + width + halo)).toBeGreaterThanOrEqual(MIN_GAP);
  });

  it('centres the label in the pill: the left and right padding are equal, with or without the dot (DW-400)', () => {
    expect(paddingLeft).toBe(paddingRight);
    // The dot is out of the flow, so a tab without the dot has the same symmetric padding and no empty space on the right.
    expect(declaration(dot, 'position')).toBe('absolute');
    // The halo keeps 24px to the label end (at padding-right) and to the right edge of the pill.
    expect(paddingRight - (right + width + halo)).toBe(MIN_GAP);
    expect(right - halo).toBe(MIN_GAP);
  });

  it('takes the dot out of the flow and gives .tab the padding, so the dot does not change the pill width', () => {
    expect(paddingRight).toBeGreaterThan(0);
    expect(declaration(dot, 'position')).toBe('absolute');
    expect(declaration(dot, 'margin')).toBeUndefined();
  });

  it('centres the dot on the half height of the 64px pill', () => {
    expect(declaration(tab, 'position')).toBe('relative');
    expect(declaration(tab, 'height')).toBe('64px');
    expect(declaration(dot, 'top')).toBe('50%');
    expect(declaration(dot, 'transform')).toBe('translateY(-50%)');
    expect(declaration(dot, 'height')).toBe(`${width}px`);
    expect(width).toBe(12);
  });

  it('takes its right offset from components.tab-running-dot of DESIGN.md', () => {
    const design = rawDesign.replaceAll('\r\n', '\n');
    const block = /\n {2}tab-running-dot:\n([\s\S]*?)\n {2}\S/.exec(design)?.[1] ?? '';
    const designRight = /\n {4}right: '?(\d+px)'?(?:\n|$)/.exec(`\n${block}\n`)?.[1];
    expect(designRight).toBe(`${right}px`);
  });

  it.each(['.tab--active', '.tab--focused'])('%s does not change the geometry of the tab or the dot', (selector) => {
    const block = rule(selector);
    for (const property of ['padding', 'right', 'top', 'transform', 'width', 'height', 'box-shadow']) {
      expect(declaration(block, property), `${selector} ${property}`).toBeUndefined();
    }
  });
});
