export type Dictionaries = Record<'pl' | 'en', Record<string, unknown>>;
export const LANGUAGES: readonly ('pl' | 'en')[];
export const STRINGS_DIR: string;
export function paramsOf(text: string): string[];
export function validate(dictionaries: Dictionaries): string[];
export function generate(dictionaries: Dictionaries): string;
export function loadDictionaries(folder: string): Promise<Dictionaries>;
