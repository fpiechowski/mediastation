import { defineConfig } from 'vitest/config';

// L3 (AD-19): the tests that start a headless Edge on a fixture. `npm run test:edge` builds the bundle and runs only the
// `*.edge.test.ts` files, one file after another (each file starts its own Edge); `npm test` leaves them out.
// A start of Edge, a load and a cleanup take longer than the 5 s of a test and the 10 s of a hook in the default config.
export default defineConfig({
  // The harness imports `tools/cdp.mjs`; Vite refuses files outside `web/` by default.
  server: { fs: { allow: ['.', '../tools'] } },
  test: {
    environment: 'node',
    include: ['**/*.edge.test.ts'],
    fileParallelism: false,
    testTimeout: 60_000,
    hookTimeout: 60_000,
    // `verbose` is the reporter of a plain `npm run test:edge`; the gate passes its own reporters (`--reporter=default --reporter=json`). The line `EDGE version=<x>` of the harness is in the log with each of them.
    reporters: ['verbose'],
  },
});
