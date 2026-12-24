// The texts of the Shell in the language of the `settings` message (AD-26), from the generated dictionaries.
import { STRINGS, type Language, type StringKey, type StringParams } from '../../contracts/generated/strings';

export type { Language, StringKey };

/** The language until the first `settings` message. */
export const DEFAULT_LANGUAGE: Language = 'pl';

/** The text of `key`; a key with places needs their values. */
export function text<K extends StringKey>(language: Language, key: K, ...values: K extends keyof StringParams ? [StringParams[K]] : []): string {
  const template = STRINGS[language][key];
  const params = values[0] as Record<string, string> | undefined;
  return params === undefined ? template : template.replace(/\{([A-Za-z]+)\}/g, (place, name: string) => params[name] ?? place);
}
