// PageRuntime (AD-6, AD-7): start mostu w głównej ramce i `hello` po każdym nowym dokumencie.
// Skrypt inicjalizujący hosta wykonuje się w każdym dokumencie, więc każdy dokument ma własny runtime,
// własną kolejkę i własne `hello`. Przywrócenie z bfcache (`pageshow` z `persisted: true`) nie uruchamia skryptu
// ponownie, dlatego ten sam runtime wysyła wtedy `hello` jeszcze raz.
// Transport host → page (AD-7): listener zdarzenia o nazwie z configu, w domknięciu bundla, bez nowego globala.
import type { PageAction } from '../../contracts/generated/page-action';
import type { PageHello } from '../../contracts/generated/page-hello';
import { createBridge, type PageBridge } from './bridge';
import type { DeliverResult } from './envelope';

/** Config od hosta (`BrowserLaunch.BuildInitScript`): binding, zdarzenie transportu, serwis i wersja drivera z manifestu. */
export interface PageConfig {
  binding: string;
  deliverEvent: string;
  service: string;
  driverVersion: string | null;
}

/** Część `window`, której używa runtime; testy podstawiają fałszywe okno. */
export interface PageWindow {
  readonly top: unknown;
  readonly navigator: { readonly webdriver?: boolean };
  readonly console: { info(message: string): void };
  addEventListener(type: 'pageshow', listener: (event: { readonly persisted: boolean }) => void): void;
  addEventListener(type: string, listener: (event: object) => void): void;
}

export interface PageRuntime {
  bridge: PageBridge;
  deliver(json: unknown): DeliverResult;
}

// Record, a nie zbiór: `PageActionKey` dodany w C# bez wpisu tutaj nie przejdzie typecheck.
const ACTION_KEYS: Record<PageAction['key'], true> = { up: true, down: true, left: true, right: true, ok: true };

/** Uruchamia runtime w głównej ramce; w iframe zwraca `null` i nie wysyła niczego. */
export function start(config: PageConfig, win: PageWindow): PageRuntime | null {
  if (win !== win.top) return null;

  const { bridge, deliver, restartWaiting } = createBridge(win, config.binding);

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
  });

  // Wynik wraca w `detail`, a host czyta go jako wartość `Runtime.evaluate`. Zdarzenie bez `detail` to nie transport.
  win.addEventListener(config.deliverEvent, (event) => {
    const { detail } = event as { readonly detail?: unknown };
    if (typeof detail !== 'object' || detail === null) return;
    const message = detail as { json?: unknown; result?: DeliverResult };
    message.result = deliver(message.json);
  });

  // Handler wpisu 6 tylko loguje na stronie. Zły payload rzuca, więc `deliver` odpowiada `error`.
  bridge.receive('action', (payload) => {
    const key = (payload as Partial<PageAction> | null)?.key;
    // `typeof`, bo `hasOwn` zamienia klucz na string, a `['up']` nie jest klawiszem; `hasOwn`, bo `constructor` też nie.
    if (typeof key !== 'string' || !Object.hasOwn(ACTION_KEYS, key)) throw new Error('action: zły payload');
    win.console.info(`[MediaStation] action ${key}`);
  });

  hello();
  return { bridge, deliver };
}
