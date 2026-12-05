---
id: 11
type: story
title: "L3 Netflix: ekrany error i limit, żądanie do originu serwisu"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [16]
hitl: false
risk: medium
tracker_id: "MED-83"
remote: "nimbalyst://MED-83"
tracker_status: backlog
---

# L3 Netflix: ekrany error i limit, żądanie do originu serwisu

## Description

Kontrakt drivera Netflixa, część 3. Dla `error.html` i `limit.html`: nazwa ekranu `error` i `limit`, odpowiedź drivera na `limit` i `error` (to, co driver zgłasza hostowi; zachowanie wspólne dla każdego zrzutu), ring na widocznym elemencie (tam, gdzie ekran ma elementy do wybrania), Back. Do tego przypadek `<img src>` na origin serwisu w dokumencie fixture'u: harness daje mu `failRequest` i żadne żądanie nie wychodzi (AD-19, „Bez ruchu do serwisu”); przypadek sprawdza, że zdarzenie `Fetch.requestPaused` dla tego adresu zakończyło się `failRequest`, a nie `fulfillRequest` ani `continueRequest`. Ticket kończy kontrakt: po nim każdy z 19 plików `fixtures/*.html` (10 z cięcia i 9 `watch*`, patrz ticket 16) jest użyty w co najmniej jednym przypadku L3 (test w harnessie porównuje listę z `screens.json`).
Ticket zamyka te pozycje mapy: `check-netflix-screens#7` (error i przeładowanie) i `check-netflix-dpad#12` (ring na głównej akcji ekranu `error`). Plan zapisuje, którą pozycję zamknął który przypadek. Mapę zmienia tylko ticket 14.
Nie zmienia drivera ani fixture'ów HTML.

## Requirements

Verify: (1) `npm run test:edge` zielone: przypadki `error` i `limit`, przypadek `failRequest` dla `<img src>`. (2) Przypadek ujemny: harness w teście z błędną regułą (`continueRequest` dla origin serwisu, kopia w pamięci) daje czerwony przypadek `failRequest`. (3) Test pokrycia plików: usunięcie przypadków jednego fixture'u daje FAIL z nazwą pliku; na repo wszystkie 19 plików ma przypadek. (4) `npm test`, `npm run typecheck`, `dotnet test --filter "Category!=Desktop"` zielone; bramka `GATE PASS`, `vitest-edge` z `skipped=0`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
