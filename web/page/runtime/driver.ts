// Kontrakt ServiceDrivera (AD-6): driver widzi tylko to API, bez CDP, bez `__ms*` i bez bindingu.
import type { PageAction } from '../../contracts/generated/page-action';
import type { PageActionResult } from '../../contracts/generated/page-action-result';
import type { PagePlayback } from '../../contracts/generated/page-playback';
import type { PageScreen } from '../../contracts/generated/page-screen';
import type { FocusEngine } from './focus';

/** Jedyne API drivera; `document` i `history` są czytane dopiero przy akcji, zmianie ekranu albo tiku. */
export interface DriverApi {
  readonly document: Document;
  readonly focus: FocusEngine;
  readonly history: Pick<History, 'length' | 'back'>;
  /** Nowy dokument pod ścieżką z tej samej strony. */
  navigate(path: string): void;
  /** Nowy dokument pod ścieżką. Stoi do OK na pozycji pamiętanej przez usługę tylko w driverze z `holdsPause`, bo bez tej metody runtime nie trzyma. `false` bez przejścia: ten adres przeładował się przed chwilą albo nie ma gdzie zapisać znacznika. */
  reloadPaused(path: string): boolean;
  /** Prośba o zaufany klawisz; host wykona tylko klawisz z zamkniętej listy (AD-7). */
  trustedKey(key: string): void;
}

/** Co driver widzi przy rozpoznawaniu ekranu. */
export interface ScreenContext {
  readonly document: Document;
  readonly location: { readonly pathname: string };
}

/** Co o bieżącym tytule wie driver. `failed`: ekran błędu usługi, którego nie widać w `<video>`. */
export type PlaybackInfo = Pick<PagePlayback, 'title' | 'kind' | 'videoId' | 'seriesId' | 'season' | 'episode' | 'lastInSeason'> & { failed: boolean };

export interface ServiceDriver {
  /**
   * Handles the key and says what it hit, as a kind of element only (AD-6); the runtime sends it back in `actionResult`. `repeat` is the phase of the
   * key (AD-7): `true` for a held arrow after the first press. A driver reads it only where the rule of a screen tells the phases apart (W11).
   */
  onAction(key: PageAction['key'], api: DriverApi, repeat: boolean): PageActionResult['target'];
  /** `true`, gdy ekran obsłużył Back; `false` tylko na ekranie `root`. */
  onBack(api: DriverApi): boolean;
  /** Bieżący ekran albo `null`, gdy strona jeszcze się ładuje albo ekranu nie znamy. */
  recognizeScreen(context: ScreenContext): PageScreen | null;
  /** Po wysłaniu `screen`: przy zmianie pary `name` + `root` i przy powrocie z bfcache, także z tą samą parą. */
  onScreen(screen: PageScreen, api: DriverApi): void;
  /** Okresowe sprawdzenie zmian bez mutacji `childList`, np. przycisku pokazanego klasą. Bez tej metody runtime nie ma timera. */
  onTick?(api: DriverApi): void;
  /** Metadane odtwarzanego tytułu albo `null`, gdy nic nie gra albo ich nie znamy: wtedy nie ma faktu `playback`. Bez tej metody runtime nie ma timera. */
  playbackInfo?(context: ScreenContext): PlaybackInfo | null;
  /** `true`: to adres odtwarzania, gdzie wideo rusza samo, więc po `pause` runtime je zatrzymuje. Czytane przy każdym sprawdzeniu; poza takim adresem żadne wideo nie jest zatrzymywane, a `pauseResult` ma `position: null` (pozycja treści tylko na tym adresie). Bez tej metody runtime nie trzyma pauzy. */
  holdsPause?(context: ScreenContext): boolean;
  /** Dokąd przejść przed zamknięciem aplikacji (`prepareClose`), albo `null`, gdy ten adres już jest bezpieczny i strona odpowiada od razu. Bez tej metody runtime odpowiada od razu. */
  closePath?(context: ScreenContext): string | null;
  /** `true`: surowe klawisze nawigacji mają dojść do strony, bo ten ekran obsługuje je sam. */
  passesRawKeys(context: ScreenContext): boolean;
  /**
   * The keyboard opened (`osk{active:true}`) and no field is `activeElement` (ticket 13.13, AD-8 "Kierunek strony"): the driver may give the DOM focus to the field the service has on this screen.
   * Called after the ring is suspended and the style is applied, so a field that takes the focus gets `input-active` and `textFocus{true}` before the call returns. An exception does not leave the `osk` handler.
   */
  onOskOpened?(api: DriverApi): void;
  /**
   * The keyboard with a field closed (`osk{active:false}`; some field got `input-active` in this episode): the DOM focus leaves the field and the ring goes where the service has its results.
   * The style and the ring are already restored. Without this method the field keeps the focus. A lost close and a keyboard without a field do not call it: the ring then returns to its own element (focus engine).
   */
  onOskClosed?(api: DriverApi): void;
  /** The host is leaving the app (`pause`): called before the runtime stops the video, so the driver can close what it opened (EXPERIENCE W8). An exception does not block `pauseResult`. */
  onPause?(api: DriverApi): void;
}
