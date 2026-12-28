import { afterEach, expect, test, vi } from 'vitest';

// Backlog-67 (REQ-04): the test files of L3 that run at once follow the processors: a third of them, 1 to 6. This file starts no Edge and runs in `npm test`.
afterEach(() => {
  vi.doUnmock('node:os');
  vi.resetModules();
});

test.each([
  [32, 6],
  [20, 6],
  [12, 4],
  [4, 1],
  [2, 1],
  [1, 1],
])('L3 on %i processors runs at most %i files at once', async (processors, files) => {
  vi.resetModules();
  vi.doMock('node:os', () => ({ availableParallelism: () => processors }));
  const config = (await import('../../vitest.edge.config')).default;

  expect(config.test?.maxWorkers).toBe(files);
});
