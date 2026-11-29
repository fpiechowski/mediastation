// PageRuntime (AD-6, AD-7): start mostu w głównej ramce i `hello` po każdym nowym dokumencie.
// Skrypt inicjalizujący hosta wykonuje się w każdym dokumencie, więc każdy dokument ma własny runtime,
// własną kolejkę i własne `hello`. Przywrócenie z bfcache (`pageshow` z `persisted: true`) nie uruchamia skryptu
// ponownie, dlatego ten sam runtime wysyła wtedy `hello` jeszcze raz.
// Transport host → page (AD-7): listener zdarzenia o nazwie z configu, w domknięciu bundla, bez nowego globala.
// `action` i `back` idą do ServiceDrivera wybranego po `config.service`. Przy starcie idzie tylko referencja `document` z przekazanego
// okna, a treść DOM i `innerWidth` czyta akcja albo sprawdzenie ekranu, bo skrypt startowy biegnie przed `documentElement`.
// Ekran (AD-7): po `hello` usługa z driverem dostaje obserwator (screen.ts), a powrót z bfcache wysyła bieżący ekran jeszcze raz.
// Odtwarzanie (AD-7): driver z `playbackInfo` dostaje obserwator (playback.ts), który wysyła fakty `playback`.
// Obraz i DRM (AD-7, story 7.23): łatka `createMediaKeys` stoi przed stroną w każdej głównej ramce, a fakty `media` wysyła tylko driver z `playbackInfo` (media.ts).
// `pause` i `resume` (AD-5, AD-7) działają w każdej usłudze, a trzymanie w ładowaniu należy do pause.ts; OK kończy je przed driverem.
// Dokument po `reloadPaused` drivera uzbraja trzymanie przed `hello` (paused-reload.ts).
// `prepareClose` (AD-7): driver mówi, dokąd przejść, a `closeReady` z `id` żądania wysyła następny dokument przy pierwszym `screen` (close.ts). Bez przejścia odpowiada ten dokument.
// Usługa z driverem połyka surowe klawisze nawigacji (raw-keys.ts). Kursor w bezruchu chowa każda usługa poza `pointer: allowed` (idle-cursor.ts).
// `textFocus` (AD-7) idzie po pierwszym `screen` usługi z driverem, a od razu bez drivera (text-focus.ts). `osk` zawiesza ring i nadaje polu `input-active`, a zamknięcie prosi driver o przejście na wyniki.
// Ticket 13.13: a keyboard that opens with no field asks the driver to give the focus to the field (`onOskOpened`); a keyboard that closes with no field gives the ring back to its own element, with no driver call.
// `ringRecovered` (AD-7): the focus engine reports a successful ring recovery after a redraw, and the runtime sends the fact only from an action (`action`) or from the tick (`tick`).
import type { PageAction } from '../../contracts/generated/page-action';
import type { PageActionResult } from '../../contracts/generated/page-action-result';
import type { PageBackResult } from '../../contracts/generated/page-back-result';
import type { PageHello } from '../../contracts/generated/page-hello';
import type { PageOsk } from '../../contracts/generated/page-osk';
import type { PageRingRecovered } from '../../contracts/generated/page-ring-recovered';
import type { PageTextFocus } from '../../contracts/generated/page-text-focus';
import type { PageTrustedKey } from '../../contracts/generated/page-trusted-key';
import { ACTION_TARGETS } from './action-targets';
import { createBridge, type PageBridge } from './bridge';
import { markClose, takeClose } from './close';
import type { DriverApi, ServiceDriver } from './driver';
import type { DeliverResult } from './envelope';
import { createFocusEngine, type FocusWindow } from './focus';
import { hideIdleCursor, NO_IDLE_CURSOR, type IdleCursor, type IdleCursorWindow } from './idle-cursor';
import { trackKeySystems, watchMedia, type MediaKeysWindow } from './media';
import { createPause } from './pause';
import { reloadPaused, takePausedReload } from './paused-reload';
import { watchPlayback } from './playback';
import { ignoreRawKeys } from './raw-keys';
import { watchScreens, type ScreenWatch, type ScreenWindow } from './screen';
import { watchTextFocus } from './text-focus';

/** Config od hosta (`BrowserLaunch.BuildInitScript`): binding, zdarzenie transportu, serwis i wersja drivera z manifestu. */
export interface PageConfig {
  binding: string;
  deliverEvent: string;
  service: string;
  driverVersion: string | null;
  /** AD-8, z `apps.json`; każda wartość poza `allowed` chowa kursor w bezruchu. */
  pointer?: 'blocked' | 'allowed';
}

/** Część `window`, której używa runtime; testy podstawiają fałszywe okno. */
export interface PageWindow extends ScreenWindow, FocusWindow, IdleCursorWindow, MediaKeysWindow {
  readonly document: Document;
  readonly history: DriverApi['history'];
  readonly location: ScreenWindow['location'] & { assign(path: string): void; replace(path: string): void };
  readonly sessionStorage?: Pick<Storage, 'getItem' | 'setItem'>;
  readonly top: unknown;
  readonly navigator: { readonly webdriver?: boolean };
  readonly console: { info(message: string): void; warn?(message: string): void };
  addEventListener(type: 'pageshow', listener: (event: { readonly persisted: boolean }) => void): void;
  addEventListener(type: string, listener: (event: object) => void, options?: boolean | AddEventListenerOptions): void;
}

export interface PageRuntime {
  bridge: PageBridge;
  deliver(json: unknown): DeliverResult;
}

// Record, a nie zbiór: `PageActionKey` dodany w C# bez wpisu tutaj nie przejdzie typecheck.
const ACTION_KEYS: Record<PageAction['key'], true> = { up: true, down: true, left: true, right: true, ok: true };

/** Uruchamia runtime w głównej ramce; w iframe zwraca `null` i nie wysyła niczego. */
export function start(config: PageConfig, win: PageWindow, drivers: Readonly<Record<string, ServiceDriver>> = {}): PageRuntime | null {
  if (win !== win.top) return null;

  // Pierwsza, przed stroną: odtwarzacz tworzy `MediaKeys` zaraz po starcie, a bez łatki ich systemu kluczy już nie poznamy.
  const keySystemOf = trackKeySystems(win);
  const { bridge, deliver, restartWaiting } = createBridge(win, config.binding);
  // `hasOwn`, bo `constructor` w `config.service` to nie driver.
  const driver = Object.hasOwn(drivers, config.service) ? drivers[config.service] : undefined;
  // AD-7 `ringRecovered`: `action` from the driver's `onAction`, `tick` from the screen tick; a recover at any other moment (D4, ticket 13.13) sends nothing.
  let during: PageRingRecovered['during'] | null = null;
  const focus = createFocusEngine(win, () => {
    if (during !== null) bridge.send('ringRecovered', { during } satisfies PageRingRecovered);
  });
  // Gettery, bo skrypt startowy biegnie przed stroną, a DOM czyta dopiero akcja albo sprawdzenie ekranu.
  const api: DriverApi = {
    get document() {
      return win.document;
    },
    focus,
    get history() {
      return win.history;
    },
    navigate(path) {
      win.location.assign(path);
    },
    reloadPaused(path) {
      return reloadPaused(win, path);
    },
    trustedKey(key) {
      bridge.send('trustedKey', { key } satisfies PageTrustedKey);
    },
  };
  let screens: ScreenWatch | null = null;
  const pause = createPause(win, driver);
  // Przed `hello` i przed stroną: odtwarzacz nie może ruszyć bez OK także wtedy, gdy host jeszcze nie wie o tym dokumencie.
  if (takePausedReload(win)) pause.hold();
  // Przed `hello`: znacznik zużywa pierwszy dokument, także gdy ekran nigdy nie zostanie rozpoznany, a zamknięcie da wtedy termin w Core.
  let closeId = takeClose(win);
  const textFocus = watchTextFocus(win, (active) => bridge.send('textFocus', { active } satisfies PageTextFocus), driver !== undefined);
  // Ticket 8.23: the idle cursor holds the hover sheet while the keyboard is open and hides the cursor again when it closes; empty for `pointer: allowed`.
  let idle: IdleCursor = NO_IDLE_CURSOR;
  // Zgubione `osk{false}`: `action` i `back` nie idą w trybie `osk` (AD-8), a dokument z bfcache nie może wrócić zawieszony, więc OSK już nie ma. Bez przejścia na wyniki.
  // Without a field (ticket 13.13, D5): the ring returns to its own element, as after `osk{false}`.
  const dropOsk = (): void => {
    textFocus.osk(false, (withField) => {
      idle.osk(false);
      focus.suspend(false, !withField);
    });
  };

  const hello = (): void => {
    const payload: PageHello = {
      service: config.service,
      driverVersion: config.driverVersion,
      webdriver: win.navigator.webdriver === true,
    };
    bridge.send('hello', payload);
  };

  win.addEventListener('pageshow', (event) => {
    if (event.persisted !== true) return;
    restartWaiting();
    hello();
    screens?.resend();
    textFocus.flush();
  });

  win.addEventListener('pagehide', () => {
    dropOsk();
    textFocus.pageHidden();
  });

  // Wynik wraca w `detail`, a host czyta go jako wartość `Runtime.evaluate`. Zdarzenie bez `detail` to nie transport.
  win.addEventListener(config.deliverEvent, (event) => {
    const { detail } = event as { readonly detail?: unknown };
    if (typeof detail !== 'object' || detail === null) return;
    const message = detail as { json?: unknown; result?: DeliverResult };
    message.result = deliver(message.json);
  });

  // A bad payload and a driver exception throw, so `deliver` answers `error`. A service without a driver only logs on the page.
  // After the driver the page replies `actionResult` with the kind of target; a driver exception and a service without a driver send no reply.
  bridge.receive('action', (payload, reply) => {
    const key = (payload as Partial<PageAction> | null)?.key;
    const repeat = (payload as Partial<PageAction> | null)?.repeat;
    // `typeof`, bo `hasOwn` zamienia klucz na string, a `['up']` nie jest klawiszem; `hasOwn`, bo `constructor` też nie.
    if (typeof key !== 'string' || !Object.hasOwn(ACTION_KEYS, key)) throw new Error('action: zły payload');
    // AD-7 `repeat`: required, a boolean. Core and the runtime come in one release, so a payload without it is a bug of the sender.
    if (typeof repeat !== 'boolean') throw new Error('action: zły payload');
    dropOsk();
    if (driver === undefined) {
      win.console.info(`[MediaStation] action ${key}`);
      return;
    }
    // Przed driverem: OK ma wznowić, a trzymanie zatrzymałoby wideo zaraz po `play()`.
    if (key === 'ok') pause.release();
    during = 'action';
    let target: PageActionResult['target'];
    try {
      target = driver.onAction(key as PageAction['key'], api, repeat);
    } finally {
      during = null;
    }
    // AD-13, DW-207: a hotfixed driver cannot add a target. The reply stays as it is, so the host logs one diagnosis, and the author of the hotfix sees the cause here.
    if (!Object.hasOwn(ACTION_TARGETS, target)) {
      win.console.warn?.("[MediaStation] actionResult: target outside the Core list; a driver hotfix returns 'other'");
    }
    reply('actionResult', { target } satisfies PageActionResult);
  });

  // Wyjątek drivera rzuca dalej, więc `deliver` odpowiada `error` bez `backResult`, a wyjście daje termin w Core. Usługa bez drivera nie ma czego cofać.
  bridge.receive('back', (_payload, reply) => {
    dropOsk();
    if (driver === undefined) {
      win.console.info('[MediaStation] back');
      reply('backResult', { handled: false } satisfies PageBackResult);
      return;
    }
    reply('backResult', { handled: driver.onBack(api) } satisfies PageBackResult);
  });

  // Wyjątek `<video>` rzuca dalej, więc `deliver` odpowiada `error` bez `pauseResult`, a resztę opuszczenia daje wynik dostarczenia.
  // The driver goes first (W8: the audio and subtitle panel closes on leaving), and its exception must not cost the host its answer.
  bridge.receive('pause', (_payload, reply) => {
    try {
      driver?.onPause?.(api);
    } catch (error) {
      win.console.info(`[MediaStation] onPause: ${(error as { name?: unknown } | null)?.name ?? 'error'}`);
    }
    reply('pauseResult', pause.pause());
  });

  // Zły payload i wyjątek drivera rzucają, więc `deliver` odpowiada `error`, a styl i ring są już przywrócone. Powtórzenie nic nie zmienia i nie woła drivera.
  bridge.receive('osk', (payload) => {
    const active = (payload as Partial<PageOsk> | null)?.active;
    if (typeof active !== 'boolean') throw new Error('osk: zły payload');
    const changed = textFocus.osk(active, (withField) => {
      idle.osk(active);
      if (active) {
        focus.suspend(true);
        return;
      }
      // With no field there is nowhere to go: the ring returns to the element it left when the keyboard opened, and the driver does not hear of the keyboard.
      focus.suspend(false, !withField);
      if (withField) driver?.onOskClosed?.(api);
    });
    if (!changed || !active || driver?.onOskOpened === undefined || textFocus.isFieldActive()) return;
    // Like `onScreen`: an exception of the driver does not leave the handler, and the keyboard stays open without a field.
    try {
      driver.onOskOpened(api);
    } catch {
      // The user types with the panel as before, or closes the keyboard.
    }
  });

  // Bez odpowiedzi: Orchestrator nie czeka na wznowienie i go nie wysyła, a komunikat należy do kontroli i kolejnych wpisów.
  bridge.receive('resume', () => {
    pause.resume();
  });

  // Wyjątek `closePath` rzuca dalej, więc `deliver` odpowiada `error` bez `closeReady`, a stop daje wynik dostarczenia. Usługa bez drivera nie ma dokąd przejść.
  bridge.receive('prepareClose', (_payload, reply, id) => {
    const path = driver?.closePath?.({ document: win.document, location: win.location }) ?? null;
    if (path === null) {
      reply('closeReady');
      return;
    }
    markClose(win, id);
    api.navigate(path);
  });

  if (driver !== undefined) ignoreRawKeys(win, () => driver.passesRawKeys({ document: win.document, location: win.location }));
  if (config.pointer !== 'allowed') idle = hideIdleCursor(win);

  hello();
  if (driver !== undefined) {
    screens = watchScreens(
      win,
      driver,
      api,
      (screen) => {
        bridge.send('screen', screen);
        if (closeId === null) return;
        bridge.answer('closeReady', closeId);
        closeId = null;
      },
      () => closeId !== null,
      () => textFocus.ready(),
      (run) => {
        during = 'tick';
        try {
          run();
        } finally {
          during = null;
        }
      },
    );
  }
  if (driver?.playbackInfo !== undefined) {
    // `media` przed `playback`: przy tym samym zdarzeniu i tiku system kluczy wyprzedza `playback{error}` (błąd DRM w raporcie smoke).
    watchMedia(win, driver, keySystemOf, (media) => bridge.send('media', media));
    watchPlayback(win, driver, (playback) => bridge.send('playback', playback));
  }
  return { bridge, deliver };
}
