---
id: 17
type: story
title: "L3 Netflix: fakty odtwarzania z modelu odtwarzacza (pagePlayback, film i odcinek)"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [11]
hitl: false
risk: medium
tracker_id: "MED-103"
remote: "nimbalyst://MED-103"
tracker_status: backlog
---

# L3 Netflix: fakty odtwarzania z modelu odtwarzacza (pagePlayback, film i odcinek)

## Description

Zamyka dwie luki mapy, których nie pokrywają tickety 9–11 i 16 (żaden z nich nie wstrzykuje modelu odtwarzacza): `check-netflix-playback#2` (pierwszy `pagePlayback` odcinka, pola AD-7 zgodne z modelem sesji `watch`, DW-170) i `#5` (film: rodzaj `film` i cztery pola `null`). Dziś `playback.test.ts` sprawdza te fakty w jsdom na `player-model.fixture.ts` (`web/page/drivers/netflix/`, plik testowy poza `fixtures/`, poza bundlem). Ticket powtarza je w headless Edge: na fixture'ze `watch` z elementem `<video>` harness dostarcza stronie model odtwarzacza (plan wybiera sposób: skrypt zbudowany z `player-model.fixture.ts` i wstrzyknięty przed bundlem przez `Page.addScriptToEvaluateOnNewDocument`; ten sam model, bez drugiej kopii) i sprawdza pierwszy `pagePlayback` w kopercie, którą host odebrałby od strony (kanał AD-7 przez `Runtime.addBinding` z ticketu 4). Dwa przypadki: odcinek (tytuł serialu, sezon, odcinek, id) i film. Pola `state`, `position` i `duration` czyta runtime z `<video>`; plan podaje, które z nich L3 sprawdza (bez strumienia wideo i bez DRM, które zostają żywe).
Ticket zamyka te dwie pozycje mapy; plan zapisuje, który przypadek zamknął którą. Mapę zmienia tylko ticket 14.
Nie zmienia drivera ani modelu testowego.

## Requirements

Verify: (1) `npm run test:edge` zielone: przypadek odcinka i przypadek filmu; porównanie pól z modelem (`FILM_ID`, `EPISODE_ID`, serial z modelu). (2) Przypadek ujemny: model z innym id odcinka (kopia w pamięci) daje czerwony przypadek z nazwą pola. (3) Model w L3 pochodzi z `player-model.fixture.ts` (test: brak drugiej kopii wartości `82000102` poza fixture'em i testami L2). (4) `npm test`, `npm run typecheck`, `dotnet test --filter "Category!=Desktop"` zielone; bramka `GATE PASS`, `vitest-edge` z `skipped=0`. Odtwarzanie DRM i żywy odtwarzacz: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
