// `pause` i `resume` PageRuntime (AD-5, AD-7): host każe zatrzymać odtwarzanie przy opuszczeniu aplikacji, a runtime działa na każdym `<video>`, więc nie zna Netflixa.
// Odpowiedź idzie od razu, a każde `pause` w usłudze z `holdsPause` uzbraja trzymanie: odtwarzacz może ruszyć później, po cichym reloadzie, po wolnym starcie albo jako następny odcinek po odliczaniu.
// `holdsPause` jest czytane przy każdym sprawdzeniu. Gdy daje `false`, nic nie jest zatrzymywane, więc podgląd na `/browse` gra, a trzymanie kończy się 30 s po `pause`.
// Na adresie odtwarzania bez wideo trzymanie czeka dalej, a 30 s liczy się od pierwszego wideo. Trzymanie kończy też OK, `resume` i `pagehide`.
// Trzymanie uzbraja też dokument po przeładowaniu ze znacznikiem (paused-reload.ts), bez `pause` i bez odpowiedzi.
// `position` to pozycja treści: `currentTime` pierwszego wideo, gdy usługa nie ma `holdsPause` albo `holdsPause` daje `true`; inaczej `null`, bo poza adresem odtwarzania gra podgląd.
import type { PagePauseResult } from '../../contracts/generated/page-pause-result';
import type { ScreenContext, ServiceDriver } from './driver';

/** Tyle ms trwa trzymanie: od pierwszego wideo na adresie odtwarzania, a poza nim od `pause`. Zegar, bo timer ukrytego okna bywa dławiony. */
export const PAUSE_HOLD_MS = 30_000;

/** Co tyle ms sprawdzenie w trakcie trzymania, obok zdarzeń, których `document` może nie zobaczyć, gdy `<video>` jest poza dokumentem. */
export const PAUSE_CHECK_MS = 250;

// Zdarzenia mediów nie bąbelkują, więc nasłuch jest w fazie capture.
const PLAY_EVENTS = ['play', 'playing'] as const;

/** Część okna, której używa pauza. */
export interface PauseWindow extends ScreenContext {
  addEventListener(type: string, listener: (event: object) => void): void;
}

export interface PauseControl {
  /** Zatrzymuje każde wideo; poza adresem odtwarzania usługi z `holdsPause` odpowiedź ma `position: null` (pozycja treści tylko na tym adresie). Wyjątek `<video>` rzuca dalej, więc `deliver` odpowiada `error`, bez `pauseResult`. */
  pause(): PagePauseResult;
  /** Uzbraja trzymanie bez `pause`: 30 s liczy się od pierwszego wideo. Usługa bez `holdsPause` nie trzyma. */
  hold(): void;
  /** Kończy trzymanie i wznawia wideo; bez `<video>` nic. */
  resume(): void;
  /** Kończy trzymanie bez ruszania wideo: OK ma działać na tym, co widać. */
  release(): void;
}

/** Odrzucona obietnica, np. autoplay bez gestu, nie wychodzi na stronę. */
function playQuietly(video: HTMLVideoElement): void {
  Promise.resolve(video.play()).catch(() => {});
}

export function createPause(win: PauseWindow, driver: Pick<ServiceDriver, 'holdsPause'> | undefined): PauseControl {
  let armedAt: number | null = null;
  let videoSeenAt: number | null = null;
  let timer: ReturnType<typeof setInterval> | null = null;

  const videos = (): HTMLVideoElement[] => Array.from(win.document.querySelectorAll('video'));
  const onHoldAddress = (): boolean => driver?.holdsPause?.({ document: win.document, location: win.location }) === true;

  const stopAll = (found: readonly HTMLVideoElement[]): void => {
    for (const video of found) if (!video.paused) video.pause();
  };

  const release = (): void => {
    if (armedAt === null) return;
    armedAt = null;
    videoSeenAt = null;
    if (timer !== null) clearInterval(timer);
    timer = null;
    for (const type of PLAY_EVENTS) win.document.removeEventListener(type, enforce, true);
  };

  // Wyjątek nie wychodzi na stronę; następne sprawdzenie próbuje od nowa.
  function enforce(): void {
    try {
      if (armedAt === null) return;
      const now = Date.now();
      if (!onHoldAddress()) {
        if (now - armedAt >= PAUSE_HOLD_MS) release();
        return;
      }
      if (videoSeenAt !== null && now - videoSeenAt >= PAUSE_HOLD_MS) {
        release();
        return;
      }
      const found = videos();
      if (found.length === 0) return;
      videoSeenAt ??= now;
      stopAll(found);
    } catch {
      // Następne sprawdzenie.
    }
  }

  const arm = (seen: boolean): void => {
    if (armedAt === null) {
      for (const type of PLAY_EVENTS) win.document.addEventListener(type, enforce, true);
      timer = setInterval(enforce, PAUSE_CHECK_MS);
    }
    armedAt = Date.now();
    videoSeenAt = seen ? armedAt : null;
  };

  win.addEventListener('pagehide', release);

  return {
    pause() {
      const found = videos();
      const holding = driver?.holdsPause !== undefined;
      // `holdsPause` raz: ta sama odpowiedź uzbraja trzymanie i mówi, czy pierwsze wideo to treść.
      const onAddress = holding && found.length > 0 && onHoldAddress();
      // Najpierw trzymanie: wyjątek `<video>` idzie dalej jako `error`, a sprawdzenie spróbuje od nowa.
      if (holding) arm(onAddress);
      stopAll(found);
      const first = found[0];
      if (first === undefined) return { paused: true, position: null };
      const paused = found.every((video) => video.paused);
      // Poza adresem odtwarzania pierwsze wideo to podgląd, np. na `/browse`, więc bez pozycji: host zapomina wtedy tytuł.
      if (holding && !onAddress) return { paused, position: null };
      const position = first.currentTime;
      return { paused, position: Number.isFinite(position) && position >= 0 ? position : null };
    },
    hold() {
      if (driver?.holdsPause !== undefined) arm(false);
    },
    resume() {
      release();
      const video = win.document.querySelector('video');
      if (video !== null) playQuietly(video);
    },
    release,
  };
}
