---
id: 16
type: story
title: "L3 Netflix: ekran odtwarzania (watch, pasek, panele, podpowiedzi, głośność)"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [10]
hitl: false
risk: medium
tracker_id: "MED-102"
remote: "nimbalyst://MED-102"
tracker_status: backlog
---

# L3 Netflix: ekran odtwarzania (watch, pasek, panele, podpowiedzi, głośność)

## Description

Kontrakt drivera Netflixa, część 3: ekran odtwarzania. Cięcie z 2026-12-03 liczyło 10 fixture'ów HTML; w `fixtures/` jest 19, bo tickety 13.x (2026-11-28/29) dodały 9 plików `watch*`. Ten ticket obejmuje te 9: `watch.html`, `watch-bar.html`, `watch-episodes.html`, `watch-next-episode.html`, `watch-series-end.html`, `watch-skip-intro.html`, `watch-speed.html`, `watch-still-watching.html` i `watch-volume.html` (`watch-audio-subtitle.html` jest w tickecie 10). Przypadki sprawdzają zachowanie wspólne dla każdego oczyszczonego zrzutu tego ekranu: nazwę ekranu `watch`, pasek sterowania i ring na jego przyciskach, kierunek ruchu, otwarcie i zamknięcie panelu (odcinki, prędkość; OK na przycisku, Back), podpowiedzi (`skip-intro`, `next-episode`, `series-end`, `still-watching`: widoczna podpowiedź i ring na jej przycisku) i głośność. Fixture'y `watch` biegną bez strumienia wideo (AD-19, „Czego L3 nie sprawdza”: DRM, foreground, dźwięk). Ticket dokłada do `layout.css` reguły dla tych ekranów i uzupełnia `screens.json`, jeśli wpis brakuje.
Przypadki wyprowadza plan z testów L2 `watch-bar*.test.ts`, `watch-panel*.test.ts`, `watch-prompts.test.ts`, `watch-volume.test.ts`, `watch-timeline.test.ts` i `check-watch-*.test.ts` w `web/page/drivers/netflix/`. Plan zapisuje, których zachowań L2 nie da się powtórzyć w L3 (np. timery, dźwięk), z powodem. Zasady jak w 9: zachowanie wspólne dla każdego zrzutu, bez treści jednego zrzutu.
Ticket zamyka część `watch` pozycji mapy `check-netflix-screens#6`. Plan zapisuje, którą pozycję zamknął który przypadek. Mapę zmienia tylko ticket 14.
Nie zmienia drivera ani fixture'ów HTML.

## Requirements

Verify: (1) `npm run test:edge` zielone: dla każdego z 9 fixture'ów co najmniej przypadek nazwy ekranu i jednego zachowania z opisu (ring, panel albo podpowiedź); liczby na plik w planie z raportu JSON. (2) Przypadek ujemny na kopii fixture'u (folder tymczasowy, `MS_FIXTURE_DIR`): usunięcie przycisku, na którym driver stawia ring paska, daje czerwony przypadek. (3) Przegląd w planie: brak treści jednego zrzutu w asercjach; lista zachowań L2 niepowtórzonych w L3 z powodami. (4) `npm test`, `npm run typecheck`, `dotnet test --filter "Category!=Desktop"` zielone; bramka `GATE PASS`, `vitest-edge` z `skipped=0`. Żywe pozycje: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
