import { describe, expect, it } from 'vitest';
import shellOrigin from '../../../src/MediaStation.App/Shell/ShellOrigin.cs?raw';
import indexHtml from '../index.html?raw';
import viteConfig from '../vite.config.ts?raw';
import { IMAGE_ORIGINS } from './tileView';

// The host maps two virtual hosts for images (AD-11, AD-26). The Shell and both CSPs name the same two, so that no one of the four drifts.
describe('the hosts of the images', () => {
  const host = (name: string): string => new RegExp(`const string ${name} = "([^"]+)";`).exec(shellOrigin)?.[1] ?? '';
  const origins = [`https://${host('IconsHost')}`, `https://${host('ImagesHost')}`];

  it('the Shell builds its addresses from the hosts of the host', () => {
    expect([IMAGE_ORIGINS.icons, IMAGE_ORIGINS.images]).toEqual(origins);
  });

  it.each([
    ['index.html', indexHtml],
    ['vite.config.ts', viteConfig],
  ])('the CSP of %s lets them through in img-src only', (_name, source) => {
    const policy = /(?:content="|")(script-src [^"]*)"/.exec(source)?.[1] ?? '';
    const directives = policy.split(';').map((directive) => directive.trim().split(' '));
    expect(directives.find(([name]) => name === 'img-src')?.slice(1)).toEqual(["'self'", ...origins]);
    for (const origin of origins) expect(directives.filter((directive) => directive.includes(origin))).toHaveLength(1);
  });
});
