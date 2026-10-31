// Kontrakt ServiceDrivera (AD-6): driver widzi tylko to API, bez CDP, bez `__ms*` i bez bindingu.
import type { PageAction } from '../../contracts/generated/page-action';
import type { PageScreen } from '../../contracts/generated/page-screen';
import type { FocusEngine } from './focus';

/** Jedyne API drivera; `document` jest czytany dopiero przy akcji albo zmianie ekranu. */
export interface DriverApi {
  readonly document: Document;
  readonly focus: FocusEngine;
}

/** Co driver widzi przy rozpoznawaniu ekranu. */
export interface ScreenContext {
  readonly document: Document;
  readonly location: { readonly pathname: string };
}

export interface ServiceDriver {
  onAction(key: PageAction['key'], api: DriverApi): void;
  /** Bieżący ekran albo `null`, gdy strona jeszcze się ładuje albo ekranu nie znamy. */
  recognizeScreen(context: ScreenContext): PageScreen | null;
  /** Po wysłaniu `screen`: przy zmianie pary `name` + `root` i przy powrocie z bfcache, także z tą samą parą. */
  onScreen(screen: PageScreen, api: DriverApi): void;
  /** `true`: surowe klawisze nawigacji mają dojść do strony, bo ten ekran obsługuje je sam. */
  passesRawKeys(context: ScreenContext): boolean;
}
