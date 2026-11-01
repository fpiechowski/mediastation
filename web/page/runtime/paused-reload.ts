// Przeładowanie bez samodzielnego wznowienia (AD-5, AD-6): runtime żyje jeden dokument, a host nie zna przyczyny nawigacji, więc nowy dokument dowiaduje się od poprzedniego.
// Przeglądarka działa z autoplay bez gestu, więc bez znacznika odcinek ruszyłby sam, a bez zapisu znacznika nie ma też przeładowania.
// `sessionStorage`, bo karta przeżywa nawigację, a nowy proces przeglądarki zaczyna bez znacznika, czyli bez trzymania i bez blokady.
// Skrypt startowy może biec na `about:blank`, gdzie dostęp rzuca: to brak znacznika. Runtime nie wie, kiedy przeładować: to decyzja drivera.
// `location.replace`, bo `assign` z adresu z parametrami dodałby wpis historii, a Back wróciłby na adres błędu, którego dokument nie ma znacznika i może ruszyć bez OK.

/** Tyle ms ten sam adres nie przeładowuje się drugi raz z rzędu: trwały błąd nie może kręcić się w kółko na prawdziwym koncie. Znacznik ma jedno miejsce, więc A, B, A w tym czasie znów przeładowuje A. */
export const PAUSED_RELOAD_GUARD_MS = 600_000;

const KEY = 'ms-paused-reload';

interface PausedReloadMark {
  readonly path: string;
  readonly at: number;
  /** Prawda do startu następnego dokumentu, który ma stać do OK. */
  readonly pending: boolean;
}

/** Część okna, której używa przeładowanie. */
export interface PausedReloadWindow {
  readonly sessionStorage?: Pick<Storage, 'getItem' | 'setItem'>;
  readonly location: { replace(path: string): void };
}

/** Zły JSON, zły kształt i niedostępny `sessionStorage` to brak znacznika. */
function readMark(win: PausedReloadWindow): PausedReloadMark | null {
  try {
    const mark = JSON.parse(win.sessionStorage!.getItem(KEY) ?? 'null') as Partial<PausedReloadMark> | null;
    return typeof mark?.path === 'string' && Number.isFinite(mark.at) && typeof mark.pending === 'boolean' ? (mark as PausedReloadMark) : null;
  } catch {
    return null;
  }
}

/** `false` bez przejścia, gdy ten adres przeładował się przed chwilą albo zapis się nie udał, bo bez znacznika odcinek ruszyłby sam. */
export function reloadPaused(win: PausedReloadWindow, path: string): boolean {
  const mark = readMark(win);
  const at = Date.now();
  if (mark !== null && mark.path === path && at - mark.at < PAUSED_RELOAD_GUARD_MS) return false;
  try {
    win.sessionStorage!.setItem(KEY, JSON.stringify({ path, at, pending: true } satisfies PausedReloadMark));
  } catch {
    return false;
  }
  win.location.replace(path);
  return true;
}

/** Przy starcie dokumentu: `true`, gdy ten dokument powstał z przeładowania. Zużywa znacznik bez względu na adres, a `path` i `at` zostają dla blokady. */
export function takePausedReload(win: PausedReloadWindow): boolean {
  const mark = readMark(win);
  if (mark === null || !mark.pending) return false;
  try {
    win.sessionStorage!.setItem(KEY, JSON.stringify({ ...mark, pending: false }));
  } catch {
    // Następny dokument też postoi do OK, a to bezpieczna strona.
  }
  return true;
}
