// Kontrakt ServiceDrivera (AD-6): driver widzi tylko to API, bez CDP, bez `__ms*` i bez bindingu.
import type { PageAction } from '../../contracts/generated/page-action';
import type { PageScreen } from '../../contracts/generated/page-screen';
import type { FocusEngine } from './focus';

/** Jedyne API drivera; `document` i szerokość okna są czytane dopiero przy akcji. */
export interface DriverApi {
  readonly document: Document;
  viewportWidth(): number;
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
}
