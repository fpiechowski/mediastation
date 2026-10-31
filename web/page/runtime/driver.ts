// Kontrakt ServiceDrivera (AD-6): driver widzi tylko to API, bez CDP, bez `__ms*` i bez bindingu.
import type { PageAction } from '../../contracts/generated/page-action';
import type { FocusEngine } from './focus';

/** Jedyne API drivera; `document` i szerokość okna są czytane dopiero przy akcji. */
export interface DriverApi {
  readonly document: Document;
  viewportWidth(): number;
  readonly focus: FocusEngine;
}

export interface ServiceDriver {
  onAction(key: PageAction['key'], api: DriverApi): void;
}
