// Fakty `playback` PageRuntime (AD-6, AD-7): stan, pozycję i długość czyta z `<video>`, a metadane bierze od ServiceDrivera, więc nie zna Netflixa.
// Fakt idzie przy pierwszym poznanym stanie, przy zmianie `state`, przy zmianie `videoId` i co 30 s w `playing`. Wyjście w `playing` daje końcowy `paused`.
// Timer obok zdarzeń, bo nasłuch `document` nie widzi `play` ani `playing` przy starcie (pomiar). Wniosek, nie pomiar: `<video>` jest wtedy poza dokumentem.
// Ten obserwator tylko czyta: `pause()` i `play()` należą do pause.ts i ServiceDrivera, a produkt nie zapisuje `currentTime`.
import type { PagePlayback } from '../../contracts/generated/page-playback';
import type { ScreenContext, ServiceDriver } from './driver';

/** Co tyle ms sprawdzenie z timera. */
export const PLAYBACK_CHECK_MS = 1000;

/** Co tyle ms fakt w `playing`, liczone od poprzedniego faktu. Zegar, bo timer ukrytego okna bywa dławiony. */
export const PLAYBACK_HEARTBEAT_MS = 30_000;

// Zdarzenia mediów nie bąbelkują, więc nasłuch jest w fazie capture, a `document` istnieje przed `documentElement`.
export const VIDEO_EVENTS = ['play', 'playing', 'pause', 'ended', 'error'] as const;
// `readyState` poniżej tego to ładowanie: `paused` nic jeszcze nie mówi o użytkowniku.
const HAVE_CURRENT_DATA = 2;

type Seen = Pick<PagePlayback, 'position' | 'duration'>;

const NOTHING_SEEN: Seen = { position: 0, duration: 0 };

/** Część okna, której używa obserwator odtwarzania. */
export interface PlaybackWindow extends ScreenContext {
  addEventListener(type: string, listener: (event: object) => void): void;
}

/** Nieznana wartość to `0`: `JSON.stringify(NaN)` dałby `null`, a host to odrzuca. */
function secondsOrZero(value: number): number {
  return Number.isFinite(value) && value > 0 ? value : 0;
}

export function watchPlayback(win: PlaybackWindow, driver: ServiceDriver, send: (playback: PagePlayback) => void): void {
  let last: PagePlayback | null = null;
  let sentAt = 0;
  // Żyje między sprawdzeniami: końcowy fakt ma pozycję sprzed zniknięcia `<video>`.
  let seen = NOTHING_SEEN;

  // Wyjątek drivera to brak metadanych, a nie koniec obserwatora.
  const readInfo = () => {
    try {
      return driver.playbackInfo?.({ document: win.document, location: win.location }) ?? null;
    } catch {
      return null;
    }
  };

  const finish = (): void => {
    if (last?.state === 'playing') send({ ...last, state: 'paused', ...seen });
    last = null;
    seen = NOTHING_SEEN;
  };

  const check = (): void => {
    const info = readInfo();
    if (info === null) {
      finish();
      return;
    }
    if (last !== null && last.videoId !== info.videoId) finish();

    const video = win.document.querySelector('video');
    if (video !== null) seen = { position: secondsOrZero(video.currentTime), duration: secondsOrZero(video.duration) };

    const failed = info.failed || (video?.error ?? null) !== null;
    const state = failed ? 'error' : video === null ? null : video.ended ? 'ended' : video.paused ? 'paused' : 'playing';
    // Między dokumentem a `<video>`: bez faktu.
    if (state === null) return;
    if (last === null && state === 'paused' && video!.readyState < HAVE_CURRENT_DATA) return;

    const now = Date.now();
    if (last !== null && last.state === state && !(state === 'playing' && now - sentAt >= PLAYBACK_HEARTBEAT_MS)) return;

    const { failed: _failed, ...metadata } = info;
    last = { ...metadata, state, ...seen };
    sentAt = now;
    send(last);
  };

  // Wyjątek nie wychodzi na stronę ani nie zatrzymuje timera; następne sprawdzenie próbuje od nowa.
  const safely = (step: () => void) => () => {
    try {
      step();
    } catch {
      // Następne sprawdzenie.
    }
  };

  const safeCheck = safely(check);
  for (const type of VIDEO_EVENTS) win.document.addEventListener(type, safeCheck, true);
  // `last` to potem `null`, więc powrót z bfcache daje nowy fakt z następnego sprawdzenia.
  win.addEventListener('pagehide', safely(finish));
  setInterval(safeCheck, PLAYBACK_CHECK_MS);
}
