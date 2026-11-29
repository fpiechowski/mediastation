// Obserwator ekranów PageRuntime (AD-6, AD-7): pyta ServiceDriver, jaki to ekran, wysyła `screen` przy zmianie pary
// `name` + `root` i wtedy woła `onScreen` drivera. Runtime nie zna nazw ekranów poza fallbackiem: selektory ma driver.
// Bez `attributes` i `characterData`, żeby napisy i pasek postępu nie budziły sprawdzenia częściej, niż muszą.
// Zmianę samego adresu, klasy albo tekstu w miejscu łapie tik runtime (TICK_MS): to samo sprawdzenie co po mutacji, dla każdego drivera,
// bo interwał ma stały koszt, a obserwator z `attributes` budziłby się z każdą klatką paska postępu (R13, DW-84).
import type { PageScreen } from '../../contracts/generated/page-screen';
import type { DriverApi, ScreenContext, ServiceDriver } from './driver';

/** Mutacje z tego okna dają jedno sprawdzenie. */
export const SCREEN_CHECK_MS = 100;

/** Po tylu ms nierozpoznany ekran zgłasza się jak `error`; zimny start `/browse` musi zdążyć narysować bramkę. */
export const UNRECOGNIZED_AFTER_MS = 10_000;

/** Co tyle ms tik runtime: sprawdzenie ekranu, potem `onTick` drivera, który go ma. */
export const TICK_MS = 250;

const UNRECOGNIZED: PageScreen = { name: 'error', root: true };

/** Część okna, której używa obserwator. `document` istnieje przed `documentElement`, a skrypt startowy biegnie przed stroną. */
export interface ScreenWindow extends ScreenContext {
  readonly MutationObserver: typeof MutationObserver;
}

export interface ScreenWatch {
  /** Bfcache: zapomina ostatnią parę i wysyła bieżący ekran jeszcze raz. */
  resend(): void;
}

/**
 * @param urgent Czytane przy każdej mutacji: `true`, dopóki dokument czeka z odpowiedzią na pierwszy `screen` (`prepareClose`). Mutacja sprawdza wtedy od razu, bez timera, bo w ukrytym oknie
 * timery budzą się raz na sekundę (pomiar: `hello` i `screen` razem, 0,7-2,5 s po `domInteractive`), a obserwatora to nie dotyczy. Bez tego zamknięcie z `/watch` stale kończyłoby się terminem.
 * @param after Po `onScreen`, także gdy rzucił: `send` idzie przed `onScreen`, a `blur` z autofokusu musi być przed decyzją o `textFocus`.
 * @param tick Wrapper of one tick (the screen check and `onTick`): the runtime marks the moment for the `ringRecovered` fact (AD-7) inside it.
 */
export function watchScreens(
  win: ScreenWindow,
  driver: ServiceDriver,
  api: DriverApi,
  send: (screen: PageScreen) => void,
  urgent: () => boolean = () => false,
  after: () => void = () => {},
  tick: (run: () => void) => void = (run) => run(),
): ScreenWatch {
  let last: PageScreen | null = null;
  let checkTimer: ReturnType<typeof setTimeout> | null = null;
  let deadlineTimer: ReturnType<typeof setTimeout> | null = null;

  // Wyjątek drivera to brak rozpoznania, a nie koniec obserwatora: runtime i `action` mają działać dalej.
  const recognize = (): PageScreen | null => {
    try {
      return driver.recognizeScreen({ document: win.document, location: win.location });
    } catch {
      return null;
    }
  };

  const report = (screen: PageScreen): void => {
    if (last !== null && last.name === screen.name && last.root === screen.root) return;
    last = screen;
    send(screen);
    // Wyjątek drivera nie może zatrzymać obserwatora.
    try {
      driver.onScreen(screen, api);
    } catch {
      // Następna zmiana ekranu albo klawisz próbuje od nowa.
    }
    after();
  };

  const check = (): void => {
    const screen = recognize();
    if (screen !== null) {
      if (deadlineTimer !== null) clearTimeout(deadlineTimer);
      deadlineTimer = null;
      report(screen);
      return;
    }

    if (deadlineTimer !== null) return;
    deadlineTimer = setTimeout(() => {
      deadlineTimer = null;
      report(recognize() ?? UNRECOGNIZED);
    }, UNRECOGNIZED_AFTER_MS);
  };

  const schedule = (): void => {
    if (checkTimer !== null) return;
    checkTimer = setTimeout(() => {
      checkTimer = null;
      check();
    }, SCREEN_CHECK_MS);
  };

  new win.MutationObserver(() => {
    if (urgent()) check();
    else schedule();
  }).observe(win.document, { childList: true, subtree: true });
  schedule();

  const tickDriver = (): void => {
    if (driver.onTick === undefined) return;
    // A driver exception must not stop the timer or the observer.
    try {
      driver.onTick(api);
    } catch {
      // The next tick tries again.
    }
  };

  // The tick catches a screen that changed with no `childList` mutation (only the address, a class or text in place): the same check as after a mutation.
  // It sends nothing unless the `name` + `root` pair changed, and it never moves the unrecognized-screen deadline. It goes before `onTick`, which reads the driver's last screen.
  setInterval(() => {
    tick(() => {
      try {
        check();
      } finally {
        // A failing `send` or `after` is not the driver's tick: `onTick` runs regardless, as it did before the check joined the tick.
        tickDriver();
      }
    });
  }, TICK_MS);

  return {
    resend() {
      last = null;
      check();
    },
  };
}
