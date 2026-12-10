// L3 (AD-19, ticket 4.11): lists the cases of the Edge test files and the fixture files that each case stands on, without running a case.
// Run it in `web/`: `node page/edge/collect-fixture-cases.mjs`. It prints one JSON line on stdout:
//   { "cases": [{ "module": "page/edge/x.edge.test.ts", "name": "suite > case", "fixtures": ["a.html"] | null }], "errors": ["..."] }
// `fixtures` is the `meta.fixtures` of the case (`fixture-cases.ts` sets it when the case is declared) and `null` for a case that has none.
// Exit code: 0 ok; 1 an error of the collection or an exception (the text is in `errors`, or on stderr).
//
// Why Vitest collects, and with `staticParse: false`: the default collection parses the sources and does not run them, so it never sees a
// `fixtureCase` call (it is a function, not an `it`) and gives no `meta` (probe of the plan: 21 cases, 0 with `meta`). Without `staticParse` the
// test files are imported (not run), so every `fixtureCase` of every file is made, also the ones that declare their files through a variable.
// `MS_FIXTURE_DIR` is removed first: the list is the contract of the repo (every file of `screens.json` stands in a case), not of a fresh dump.
import { relative } from 'node:path';
import { fileURLToPath } from 'node:url';
import { createVitest } from 'vitest/node';

const WEB_DIR = fileURLToPath(new URL('../../', import.meta.url));

function describeError(error) {
  if (error === null || error === undefined) return String(error);
  if (typeof error === 'string') return error;
  return String(error.stack ?? error.message ?? JSON.stringify(error)).slice(0, 2000);
}

async function main() {
  delete process.env.MS_FIXTURE_DIR;
  const vitest = await createVitest('test', { config: 'vitest.edge.config.ts', watch: false, reporters: [] });
  const cases = [];
  const errors = [];
  try {
    const result = await vitest.collect(undefined, { staticParse: false });
    for (const error of result.unhandledErrors) errors.push(`unhandled: ${describeError(error)}`);
    for (const module of result.testModules) {
      const name = relative(WEB_DIR, module.moduleId).split('\\').join('/');
      for (const error of module.errors()) errors.push(`${name}: ${describeError(error)}`);
      for (const test of module.children.allTests()) {
        const fixtures = test.meta().fixtures;
        cases.push({ module: name, name: test.fullName, fixtures: Array.isArray(fixtures) ? fixtures : null });
      }
    }
  } finally {
    await vitest.close();
  }
  // The exit waits for the write: a pipe may still hold part of a long line when the process ends.
  await new Promise((done) => process.stdout.write(`${JSON.stringify({ cases, errors })}\n`, () => done()));
  return errors.length === 0 ? 0 : 1;
}

main().then(
  (code) => process.exit(code),
  (error) => {
    process.stderr.write(`collect-fixture-cases: ${describeError(error)}\n`);
    process.exit(1);
  },
);
