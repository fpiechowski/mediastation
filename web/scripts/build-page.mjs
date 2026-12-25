// Builds the two scripts of the page (AD-6, AD-13, AD-31), one IIFE file each: PageRuntime from web/page/runtime/main.ts to
// web/page/dist/runtime.js, and the script of a website tile from web/page/website/main.ts to web/page/dist/website.js.
// No `globalName` (the page gets no global name) and no minification (a hotfix replaces a readable file).
// The host wraps a file in `(function (__msPageConfig) {\n<file>\n})(<config>);`. `--outfile <path>` builds only PageRuntime, to that path.
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { build } from 'esbuild';

const BANNER = '// MediaStation PageRuntime (esbuild IIFE, AD-6)';
const WEBSITE_BANNER = '// MediaStation script of a website tile (esbuild IIFE, AD-31)';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');

let outfile = null;
const args = process.argv.slice(2);
for (let i = 0; i < args.length; i++) {
  if (args[i] === '--outfile' && args[i + 1]) {
    outfile = resolve(args[i + 1]);
    i++;
  } else {
    console.error(`build-page: nieznany argument ${args[i]} (dozwolone: --outfile <ścieżka>)`);
    process.exit(2);
  }
}

const bundles = [{ entry: 'runtime', banner: BANNER, file: outfile ?? join(root, 'page', 'dist', 'runtime.js') }];
if (outfile === null) bundles.push({ entry: 'website', banner: WEBSITE_BANNER, file: join(root, 'page', 'dist', 'website.js') });

for (const { entry, banner, file } of bundles) {
  await build({
    entryPoints: [join(root, 'page', entry, 'main.ts')],
    outfile: file,
    bundle: true,
    format: 'iife',
    platform: 'browser',
    target: 'es2022',
    minify: false,
    legalComments: 'none',
    banner: { js: banner },
    logLevel: 'warning',
  });
  console.log(`build-page: ${file}`);
}
