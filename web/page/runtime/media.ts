// Fakty `media` PageRuntime (AD-7, story 7.23): wysokość i szerokość obrazu pierwszego `<video>` (szerokość od ticketu 11.8) i system kluczy EME, który
// utworzył jego `MediaKeys`. Czyta je tryb `--smoke` (AD-13), który sprawdza ≥ 1080p (albo szerokość ≥ 1920) bez błędu DRM i loguje system kluczy
// przy każdym przebiegu; Orchestrator je ignoruje.
// `MediaKeys` nie zna swojego systemu kluczy, więc łatka `MediaKeySystemAccess.prototype.createMediaKeys` stoi przed stroną (skrypt startowy)
// i zapamiętuje go w `WeakMap` domknięcia, bez globala. Łatka zwraca ten sam `Promise`, więc odtwarzacz dostaje te same `MediaKeys` i to samo
// odrzucenie. Strona może ją wykryć (`toString` nie jest natywny); ukrywania nie ma z wyboru (AD-7). Obserwator tylko czyta: bez `currentTime`,
// bez `pause()` i bez `play()`.
import type { PageMedia } from '../../contracts/generated/page-media';
import type { ScreenContext, ServiceDriver } from './driver';
import { PLAYBACK_CHECK_MS, VIDEO_EVENTS } from './playback';

/** Część okna z EME; jej brak (np. jsdom albo przeglądarka bez EME) wyłącza tylko łatkę. */
export interface MediaKeysWindow {
  readonly MediaKeySystemAccess?: { readonly prototype: MediaKeySystemAccess };
}

/** System kluczy, który utworzył dane `MediaKeys`, albo `null`, gdy go nie znamy. */
export type KeySystemOf = (keys: MediaKeys | null | undefined) => string | null;

/**
 * Łatka `createMediaKeys` przed stroną. Wyjątek synchroniczny i odrzucenie przechodzą do strony bez zmian, a nasza gałąź `then` połyka swoje
 * odrzucenie, żeby nie dawać `unhandledrejection`. Bez `MediaKeySystemAccess` nic nie zmienia i nie rzuca.
 */
export function trackKeySystems(win: MediaKeysWindow): KeySystemOf {
  const systems = new WeakMap<MediaKeys, string>();
  const keySystemOf: KeySystemOf = (keys) => (keys ? (systems.get(keys) ?? null) : null);

  try {
    const proto = win.MediaKeySystemAccess?.prototype;
    const original = proto?.createMediaKeys;
    if (proto === undefined || typeof original !== 'function') return keySystemOf;

    proto.createMediaKeys = {
      createMediaKeys(this: MediaKeySystemAccess): Promise<MediaKeys> {
        const created = original.call(this);
        try {
          const keySystem = this.keySystem;
          if (typeof keySystem === 'string' && keySystem.trim() !== '' && typeof created?.then === 'function') {
            created.then(
              (keys) => {
                if (typeof keys === 'object' && keys !== null) systems.set(keys, keySystem);
              },
              () => {},
            );
          }
        } catch {
          // Nieznany system kluczy: fakt idzie z `keySystem: null`.
        }
        return created;
      },
    }.createMediaKeys;
  } catch {
    // Prototyp tylko do odczytu: bez łatki, a fakt idzie z `keySystem: null`.
  }
  return keySystemOf;
}

/** Część okna, której używa obserwator `media`. */
export interface MediaWindow extends ScreenContext {
  addEventListener(type: string, listener: (event: object) => void): void;
}

/**
 * Obserwator co {@link PLAYBACK_CHECK_MS} i na zdarzeniach `<video>` z {@link VIDEO_EVENTS} (capture, bo nie bąbelkują): gdy driver zna odtwarzany
 * tytuł (`playbackInfo` nie daje `null`), wysyła trójkę `height` + `width` + `keySystem` pierwszego `<video>` przy każdej jej zmianie. Fakt idzie, gdy obraz
 * ma wysokość (`videoHeight > 0`) albo `<video>` ma już `MediaKeys` ze znanym systemem kluczy, więc błąd DRM przed pierwszą klatką też loguje
 * system kluczy (`height: 0`). `runtime.ts` rejestruje ten obserwator przed `watchPlayback`, więc przy tym samym zdarzeniu `media` wyprzedza
 * `playback{error}`. Brak tytułu i `pagehide` zapominają ostatnią parę, więc następny tytuł albo powrót z bfcache daje nowy fakt. Wyjątek drivera,
 * `<video>` albo wysyłki nie wychodzi na stronę ani nie zatrzymuje timera.
 */
export function watchMedia(win: MediaWindow, driver: ServiceDriver, keySystemOf: KeySystemOf, send: (media: PageMedia) => void): void {
  let last: PageMedia | null = null;

  const check = (): void => {
    if (driver.playbackInfo?.({ document: win.document, location: win.location }) == null) {
      last = null;
      return;
    }

    const video = win.document.querySelector('video');
    const height = video?.videoHeight;
    const width = video?.videoWidth;
    if (video === null || typeof height !== 'number' || !Number.isInteger(height) || height < 0) return;
    // The width lets `--smoke` pass a panorama title (a picture cropped to about 1920x800, DW-121); a wrong width is no fact, like a wrong height.
    if (typeof width !== 'number' || !Number.isInteger(width) || width < 0) return;

    const media: PageMedia = { height, width, keySystem: keySystemOf(video.mediaKeys) };
    if (media.height === 0 && media.keySystem === null) return;
    if (last !== null && last.height === media.height && last.width === media.width && last.keySystem === media.keySystem) return;
    send(media);
    last = media;
  };

  const safely = (step: () => void) => () => {
    try {
      step();
    } catch {
      // Następne sprawdzenie.
    }
  };

  const safeCheck = safely(check);
  for (const type of VIDEO_EVENTS) win.document.addEventListener(type, safeCheck, true);
  win.addEventListener(
    'pagehide',
    safely(() => {
      last = null;
    }),
  );
  setInterval(safeCheck, PLAYBACK_CHECK_MS);
}
