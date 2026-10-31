// PageRuntime (AD-6, AD-7): start mostu w głównej ramce i `hello` po każdym nowym dokumencie.
// Skrypt inicjalizujący hosta wykonuje się w każdym dokumencie, więc każdy dokument ma własny runtime,
// własną kolejkę i własne `hello`. Przywrócenie z bfcache (`pageshow` z `persisted: true`) nie uruchamia skryptu
// ponownie, dlatego ten sam runtime wysyła wtedy `hello` jeszcze raz.
// Transport host → page (AD-7): listener zdarzenia o nazwie z configu, w domknięciu bundla, bez nowego globala.
// `action` idzie do ServiceDrivera wybranego po `config.service`. Przy starcie idzie tylko referencja `document` z przekazanego
// okna, a treść DOM i `innerWidth` czyta akcja albo sprawdzenie ekranu, bo skrypt startowy biegnie przed `documentElement`.
// Ekran (AD-7): po `hello` usługa z driverem dostaje obserwator (screen.ts), a powrót z bfcache wysyła bieżący ekran jeszcze raz.
// Usługa z driverem połyka surowe klawisze nawigacji (raw-keys.ts). Kursor w bezruchu chowa każda usługa poza `pointer: allowed` (idle-cursor.ts).
import type { PageAction } from '../../contracts/generated/page-action';
import type { PageHello } from '../../contracts/generated/page-hello';
import { createBridge, type PageBridge } from './bridge';
import type { ServiceDriver } from './driver';
import type { DeliverResult } from './envelope';
import { createFocusEngine, type FocusWindow } from './focus';
import { hideIdleCursor, type IdleCursorWindow } from './idle-cursor';
import { ignoreRawKeys } from './raw-keys';
import { watchScreens, type ScreenWatch, type ScreenWindow } from './screen';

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
export interface PageWindow extends ScreenWindow, FocusWindow, IdleCursorWindow {
  readonly document: Document;
  readonly top: unknown;
  readonly navigator: { readonly webdriver?: boolean };
  readonly console: { info(message: string): void };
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

  const { bridge, deliver, restartWaiting } = createBridge(win, config.binding);
  // `hasOwn`, bo `constructor` w `config.service` to nie driver.
  const driver = Object.hasOwn(drivers, config.service) ? drivers[config.service] : undefined;
  const focus = createFocusEngine(win);
  let screens: ScreenWatch | null = null;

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
  });

  // Wynik wraca w `detail`, a host czyta go jako wartość `Runtime.evaluate`. Zdarzenie bez `detail` to nie transport.
  win.addEventListener(config.deliverEvent, (event) => {
    const { detail } = event as { readonly detail?: unknown };
    if (typeof detail !== 'object' || detail === null) return;
    const message = detail as { json?: unknown; result?: DeliverResult };
    message.result = deliver(message.json);
  });

  // Zły payload i wyjątek drivera rzucają, więc `deliver` odpowiada `error`. Usługa bez drivera tylko loguje na stronie.
  bridge.receive('action', (payload) => {
    const key = (payload as Partial<PageAction> | null)?.key;
    // `typeof`, bo `hasOwn` zamienia klucz na string, a `['up']` nie jest klawiszem; `hasOwn`, bo `constructor` też nie.
    if (typeof key !== 'string' || !Object.hasOwn(ACTION_KEYS, key)) throw new Error('action: zły payload');
    if (driver === undefined) {
      win.console.info(`[MediaStation] action ${key}`);
      return;
    }
    driver.onAction(key as PageAction['key'], { document: win.document, focus });
  });

  if (driver !== undefined) ignoreRawKeys(win, () => driver.passesRawKeys({ document: win.document, location: win.location }));
  if (config.pointer !== 'allowed') hideIdleCursor(win);

  hello();
  if (driver !== undefined) screens = watchScreens(win, driver, focus, (screen) => bridge.send('screen', screen));
  return { bridge, deliver };
}
