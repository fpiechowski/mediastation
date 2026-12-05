---
id: 10
type: story
title: "L3 Netflix: tytuł, okno modalne i ekran odtwarzania (title, modal, watch-audio-subtitle)"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [9]
hitl: false
risk: medium
tracker_id: "MED-82"
remote: "nimbalyst://MED-82"
tracker_status: backlog
---

# L3 Netflix: tytuł, okno modalne i ekran odtwarzania (title, modal, watch-audio-subtitle)

## Description

Kontrakt drivera Netflixa, część 2. Te same rodzaje przypadków co w tickecie 9, dla `title.html`, `modal.html` i `watch-audio-subtitle.html`: nazwa ekranu, ring na widocznym elemencie, kierunek ruchu, Back (dla `modal` zamknięcie okna; dla ekranu odtwarzania zachowanie paska i panelu audio i napisów z drivera). Fixture'y `watch` biegną bez strumienia wideo (AD-19, „Czego L3 nie sprawdza”: DRM, foreground, dźwięk). Ticket dokłada do `layout.css` reguły dla tych ekranów. Zasady jak w 9: zachowanie wspólne dla każdego oczyszczonego zrzutu, bez treści jednego zrzutu.
Ticket zamyka te pozycje mapy: `check-netflix-screens#3` (modal), `#4` (title), część `modal` pozycji `#6` i `check-netflix-dpad#7` (OK otwiera modal, ring zostaje w modalu i wraca na kartę). Plan zapisuje, którą pozycję zamknął który przypadek. Mapę zmienia tylko ticket 14.
Nie zmienia drivera ani fixture'ów HTML.

## Requirements

Verify: (1) `npm run test:edge` zielone: dla każdego z trzech fixture'ów przypadki nazwy ekranu, ringu, kierunku i Back (lub zamknięcia okna), liczby w planie. (2) Przypadek ujemny na kopii fixture'u: usunięcie elementu docelowego ringu na `modal.html` daje czerwony przypadek. (3) Przegląd w planie: brak treści jednego zrzutu w asercjach. (4) `npm test`, `npm run typecheck`, `dotnet test --filter "Category!=Desktop"` zielone; bramka `GATE PASS`, `vitest-edge` z `skipped=0`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
