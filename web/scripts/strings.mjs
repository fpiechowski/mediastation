// The texts of the Shell (AD-26): checks src/MediaStation.Core/Strings/strings.{pl,en}.json and generates contracts/generated/strings.ts
// with the typed keys and parameters. `npm run contracts:generate` runs it, so `dotnet build` fails on a bad dictionary.
import { existsSync } from 'node:fs';
import { mkdir, readFile, writeFile } from 'node:fs/promises';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

export const LANGUAGES = ['pl', 'en'];

/** The names of the `{param}` places of one text, sorted, each once. */
export function paramsOf(text) {
  return [...new Set([...text.matchAll(/\{([A-Za-z]+)\}/g)].map((match) => match[1]))].sort();
}

/** The problems of the dictionaries, one sentence with the key for each; empty when they are good. */
export function validate(dictionaries) {
  const errors = [];
  const keys = [...new Set(LANGUAGES.flatMap((language) => Object.keys(dictionaries[language])))].sort();
  for (const key of keys) {
    const texts = LANGUAGES.map((language) => [language, dictionaries[language][key]]);
    const bad = texts.filter(([, text]) => typeof text !== 'string' || text === '');
    for (const [language] of bad) {
      errors.push(`strings.${language}.json: no text for the key "${key}"`);
    }
    if (bad.length === 0 && new Set(texts.map(([, text]) => paramsOf(text).join(','))).size > 1) {
      errors.push(`the key "${key}" has different parameters: ${texts.map(([language, text]) => `${language} {${paramsOf(text).join(', ')}}`).join('; ')}`);
    }
  }
  return errors;
}

/** The content of `strings.ts` for valid dictionaries. */
export function generate(dictionaries) {
  const keys = Object.keys(dictionaries[LANGUAGES[0]]);
  const withParams = keys.filter((key) => paramsOf(dictionaries[LANGUAGES[0]][key]).length > 0);
  const params = withParams.map((key) => {
    const fields = paramsOf(dictionaries[LANGUAGES[0]][key]).map((name) => `${name}: string`);
    return `  '${key}': { ${fields.join('; ')} };`;
  });
  const tables = LANGUAGES.map((language) => {
    const lines = keys.map((key) => `    '${key}': ${JSON.stringify(dictionaries[language][key])},`);
    return `  ${language}: {\n${lines.join('\n')}\n  },`;
  });
  return `/* eslint-disable */
/**
 * GENERATED from src/MediaStation.Core/Strings by web/scripts/strings.mjs. Do not edit it by hand.
 */
export type Language = ${LANGUAGES.map((language) => `'${language}'`).join(' | ')};

export type StringKey =
${keys.map((key) => `  | '${key}'`).join('\n')};

/** The keys that need values for their places. */
export interface StringParams {
${params.join('\n')}
}

export const STRINGS: Record<Language, Record<StringKey, string>> = {
${tables.join('\n')}
};
`;
}

export async function loadDictionaries(folder) {
  const entries = await Promise.all(LANGUAGES.map(async (language) => [language, JSON.parse(await readFile(join(folder, `strings.${language}.json`), 'utf8'))]));
  return Object.fromEntries(entries);
}

const web = join(dirname(fileURLToPath(import.meta.url)), '..');
export const STRINGS_DIR = join(web, '..', 'src', 'MediaStation.Core', 'Strings');

if (process.argv[1] !== undefined && import.meta.url === pathToFileURL(resolve(process.argv[1])).href) {
  const dictionaries = await loadDictionaries(STRINGS_DIR);
  const errors = validate(dictionaries);
  if (errors.length > 0) {
    console.error(`strings: ${errors.join('\nstrings: ')}`);
    process.exit(1);
  }
  const out = join(web, 'contracts', 'generated', 'strings.ts');
  const ts = generate(dictionaries);
  await mkdir(dirname(out), { recursive: true });
  if (!existsSync(out) || (await readFile(out, 'utf8')) !== ts) {
    await writeFile(out, ts, 'utf8');
  }
  console.log(`strings: ${out}`);
}
