// Przejście przed zamknięciem (AD-7): handler `prepareClose` ginie razem z dokumentem, a odpowiedź przed przejściem zamknęłaby przeglądarkę, zanim odtwarzacz zejdzie,
// więc `closeReady` wysyła następny dokument, a `id` dostaje od poprzedniego przez znacznik. Runtime żyje jeden dokument, a host nie zna przyczyny nawigacji.
// `sessionStorage`, bo karta przeżywa nawigację. Skrypt startowy może biec na `about:blank`, gdzie dostęp rzuca: to brak znacznika. Bez zapisu przejście i tak idzie, a zamknięcie daje termin w Core.

const KEY = 'ms-close-ready';

/** Część okna, której używa znacznik. */
export interface CloseWindow {
  readonly sessionStorage?: Pick<Storage, 'getItem' | 'setItem'>;
}

/** Przed przejściem. Wyjątek nie wychodzi na stronę: bez znacznika zamknięcie daje termin. */
export function markClose(win: CloseWindow, id: string): void {
  try {
    win.sessionStorage!.setItem(KEY, JSON.stringify({ id }));
  } catch {
    // Brak zapisu to brak `closeReady`, a nie brak przejścia.
  }
}

/** Przy starcie dokumentu: `id` żądania albo `null`. Zużywa znacznik, więc następny dokument już nie odpowiada; zły JSON i niedostępny `sessionStorage` to brak znacznika. */
export function takeClose(win: CloseWindow): string | null {
  try {
    const raw = win.sessionStorage!.getItem(KEY);
    if (raw === null || raw === 'null') return null;
    win.sessionStorage!.setItem(KEY, 'null');
    const id = (JSON.parse(raw) as { id?: unknown } | null)?.id;
    return typeof id === 'string' && id.length > 0 ? id : null;
  } catch {
    return null;
  }
}
