// tokens.css against the frontmatter of DESIGN.md (DW-117): DESIGN.md is the source of truth, and tokens.css only mirrors it
// for the shell, so every custom property that names a token has to hold the token's value. The pairs are listed by hand,
// because the names differ (`--space-2` is `spacing.2`, `--tile-name-size` is `typography.tile-name.fontSize`); a property
// of tokens.css with no token (e.g. `--focus-duration`) is not listed. The frontmatter is read with a small reader of the
// subset DESIGN.md uses (nested `key: value` by indentation, quoted or plain scalars), not a YAML library.
import { describe, expect, it } from 'vitest';
import rawDesign from '../../../_bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md?raw';
import tokensCss from './tokens.css?raw';

type Tree = { [key: string]: Tree | string };

/** The frontmatter between the first two `---` lines as a tree; list items (`- x`) are skipped. */
function readFrontmatter(markdown: string): Tree {
  // The Windows checkout has CRLF.
  const text = markdown.replaceAll('\r\n', '\n');
  const block = /^---\n([\s\S]*?)\n---\n/.exec(text);
  if (block === null) throw new Error('DESIGN.md has no frontmatter');
  const root: Tree = {};
  const stack: { indent: number; node: Tree }[] = [{ indent: -1, node: root }];
  for (const line of (block[1] ?? '').split('\n')) {
    // List items and comments are no keys.
    if (/^\s*(-|#)/.test(line)) continue;
    const match = /^( *)('[^']*'|[^\s:'][^:]*):(?: (.*))?$/.exec(line);
    if (match === null) continue;
    const indent = (match[1] ?? '').length;
    const key = (match[2] ?? '').replace(/^'(.*)'$/, '$1');
    const value = match[3];
    while ((stack.at(-1)?.indent ?? -1) >= indent) stack.pop();
    const parent = stack.at(-1)?.node ?? root;
    if (value === undefined || value.trim() === '') {
      const child: Tree = {};
      parent[key] = child;
      stack.push({ indent, node: child });
    } else {
      parent[key] = value.trim().replace(/^'(.*)'$/, '$1');
    }
  }
  return root;
}

const design = readFrontmatter(rawDesign);

/** The value at a dotted path of the frontmatter, with `{a.b}` references resolved. */
function token(path: string): string {
  let node: Tree | string | undefined = design;
  for (const part of path.split('.')) node = typeof node === 'object' ? node[part] : undefined;
  if (typeof node !== 'string') throw new Error(`DESIGN.md has no scalar token ${path}`);
  return node.replace(/\{([^}]+)\}/g, (_, reference: string) => token(reference));
}

/** The value of a custom property in the `:root` block of tokens.css. */
function property(name: string): string {
  const root = /:root\s*\{([\s\S]*?)\n\}/.exec(tokensCss.replaceAll('\r\n', '\n'))?.[1] ?? '';
  const match = new RegExp(`(?:^|\\n)\\s*${name}:\\s*([^;]+);`).exec(root);
  if (match === null) throw new Error(`tokens.css :root has no ${name}`);
  return (match[1] ?? '').trim();
}

/** One spelling for both files: lower-case hex, no spaces after commas, `0.35` for `.35`, single spaces. */
const normalize = (value: string): string =>
  value
    .toLowerCase()
    .replace(/\s*,\s*/g, ',')
    .replace(/(^|[^\d.])\.(\d)/g, (_, before: string, digit: string) => `${before}0.${digit}`)
    .replace(/\s+/g, ' ')
    .trim();

const colors = [
  'ground', 'ground-glow', 'text', 'text-2', 'text-3', 'accent', 'accent-halo', 'tile-mark', 'tile-gradient-top', 'scrim',
  'surface-dim', 'surface', 'surface-2', 'line', 'avatar-from', 'avatar-to', 'avatar-ink', 'focus', 'focus-ink',
].map((name) => [`--${name}`, `colors.${name}`] as const);

const typography = [
  ['--wordmark-size', 'typography.wordmark.fontSize'],
  ['--wordmark-weight', 'typography.wordmark.fontWeight'],
  ['--wordmark-tracking', 'typography.wordmark.letterSpacing'],
  ['--clock-size', 'typography.clock.fontSize'],
  ['--clock-weight', 'typography.clock.fontWeight'],
  ['--greeting-size', 'typography.greeting.fontSize'],
  ['--greeting-weight', 'typography.greeting.fontWeight'],
  ['--card-title-size', 'typography.card-title.fontSize'],
  ['--card-title-weight', 'typography.card-title.fontWeight'],
  ['--card-title-line', 'typography.card-title.lineHeight'],
  ['--card-title-tracking', 'typography.card-title.letterSpacing'],
  ['--body-size', 'typography.body.fontSize'],
  ['--body-weight', 'typography.body.fontWeight'],
  ['--body-line', 'typography.body.lineHeight'],
  ['--tile-mark-size', 'typography.tile-mark.fontSize'],
  ['--tile-mark-weight', 'typography.tile-mark.fontWeight'],
  ['--tile-mark-tracking', 'typography.tile-mark.letterSpacing'],
  ['--tile-name-size', 'typography.tile-name.fontSize'],
  ['--chip-size', 'typography.chip.fontSize'],
  ['--chip-weight', 'typography.chip.fontWeight'],
  ['--button-size', 'typography.button.fontSize'],
  ['--button-weight', 'typography.button.fontWeight'],
  ['--tab-size', 'typography.tab.fontSize'],
  ['--tab-weight', 'typography.tab.fontWeight'],
] as const;

const spacing = [
  ['--space-2', 'spacing.2'],
  ['--space-4', 'spacing.4'],
  ['--space-5', 'spacing.5'],
  ['--space-6', 'spacing.6'],
  ['--gutter', 'spacing.gutter'],
  ['--title-safe-y', 'spacing.title-safe-y'],
  ['--bar-top', 'spacing.bar-top'],
  ['--tabs-top', 'spacing.tabs-top'],
  ['--apps-top', 'spacing.apps-top'],
  ['--tile-gap', 'spacing.tile-gap'],
  ['--meta-gap', 'spacing.meta-gap'],
  ['--meta-gap-focused', 'spacing.meta-gap-focused'],
  ['--header-separator-gap', 'spacing.7'],
] as const;

const components = [
  ['--tile-radius', 'rounded.tile'],
  ['--tile-width', 'components.tile.width'],
  ['--tile-height', 'components.tile.height'],
  ['--elevation-rest', 'components.elevation-rest.shadow'],
  ['--elevation-lift', 'components.elevation-lift.shadow'],
  ['--tab-height', 'components.tab.height'],
  ['--tab-gap', 'components.tab.gap'],
  ['--logo-size', 'components.logo.size'],
  ['--logo-gap', 'components.logo.gap'],
  ['--avatar-size', 'components.avatar.size'],
  ['--update-button-height', 'components.update-button.height'],
  ['--update-button-padding', 'components.update-button.padding'],
  ['--update-button-icon-size', 'components.update-button.iconSize'],
  ['--update-button-icon-gap', 'components.update-button.iconGap'],
  ['--update-status-top', 'components.update-status.top'],
] as const;

describe('tokens.css mirrors the frontmatter of DESIGN.md', () => {
  it.each([...colors, ...typography, ...spacing, ...components])('%s = %s', (name, path) => {
    expect(normalize(property(name))).toBe(normalize(token(path)));
  });

  it('--tab-padding-right and --tab-padding-left are the right and left padding of components.tab', () => {
    // CSS shorthand order: top right bottom left.
    const [top, right, bottom, left] = token('components.tab.padding').split(/\s+/);
    expect(top).toBe('0');
    expect(bottom).toBe('0');
    expect(property('--tab-padding-right')).toBe(right);
    expect(property('--tab-padding-left')).toBe(left);
  });

  it('the left and right padding of components.tab are equal, so the label is centred (DW-400)', () => {
    const [, right, , left] = token('components.tab.padding').split(/\s+/);
    expect(left).toBe(right);
    expect(property('--tab-padding-left')).toBe(property('--tab-padding-right'));
  });

  it('--font-family starts from Roboto Flex, the family of every typography token', () => {
    expect(property('--font-family')).toContain("'Roboto Flex'");
    expect(token('typography.body.fontFamily')).toBe('Roboto Flex');
  });
});

describe('the frontmatter reader and the normalization', () => {
  it('reads nested, quoted and referenced tokens', () => {
    expect(token('spacing.7')).toBe('56px');
    expect(token('typography.card-title.lineHeight')).toBe('1.15');
    expect(token('components.tab.gap')).toBe('12px');
  });

  it('spells a shadow and a hex colour the same way in both files', () => {
    expect(normalize('0 2px 6px rgba(0,0,0,.35)')).toBe(normalize('0 2px 6px rgba(0, 0, 0, 0.35)'));
    expect(normalize('#8AB4F82E')).toBe(normalize('#8ab4f82e'));
    expect(normalize('#8AB4F82E')).not.toBe(normalize('#8ab4f82f'));
  });
});
