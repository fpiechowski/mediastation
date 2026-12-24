import { configDefaults, defineConfig } from 'vitest/config';

// Testy logiki shella bez DOM i Reacta (focus.ts, tileView.ts), renderToStaticMarkup (Tile.tsx) i PageRuntime
// (moduły TS z fałszywym window, a bundle.test.ts buduje IIFE esbuildem i wykonuje go jak host): środowisko node.
// Testy page na fixture'ach DOM wybierają jsdom komentarzem `// @vitest-environment jsdom`; bundle.dom.test.ts tworzy
// własne okno jsdom. Shell zostaje bez DOM (AD-13).
export default defineConfig({
  // focus.test.ts czyta token ringu z DESIGN.md (`?raw`), a check-watch-prompt.test.ts wyrażenia kontroli D-pada z page-expressions.ps1;
  // host-literals.test.ts czyta wyrażenie hosta z tools/fixtures/page-deliver-expression.txt (`?raw`).
  // Vite domyślnie odmawia plików spoza `web/`.
  server: { fs: { allow: ['.', '../_bmad-output/initiative-mediastation-mvp/ux-mediastation', '../tools/check-netflix-dpad', '../tools/fixtures', '../tests/fixtures'] } },
  test: {
    environment: 'node',
    // Tile.test.tsx czyta reguły linii kafelka z tokens.css (`?raw`), a Vitest domyślnie podaje każdy CSS jako pusty.
    css: { include: [/tokens\.css/] },
    include: ['shell/src/**/*.test.{ts,tsx}', 'page/**/*.test.ts', 'contracts/*.test.ts'],
    // L3 (AD-19) starts a headless Edge: its `*.edge.test.ts` files run only through `npm run test:edge` (vitest.edge.config.ts).
    exclude: [...configDefaults.exclude, '**/*.edge.test.ts'],
  },
});
