---
id: 2
type: story
title: "Testy z wyczekiwaniem na zegarze ściany: limit czasu testowego (DW-463)"
parent: epic-luki-mapy
covers: [R2]
after: []
hitl: false
risk: medium
tracker_id: "MED-95"
remote: "nimbalyst://MED-95"
tracker_status: in-progress
---

# Testy z wyczekiwaniem na zegarze ściany: limit czasu testowego (DW-463)

## Description

Zamyka DW-463, DW-466, DW-470 i DW-434: testy, które pod obciążeniem bramki dają przypadkową czerwień i zatrzymują scalenie niezwiązanego ticketu. (a) `Eventually` w `tests/MediaStation.Core.Tests/BrowserHostTests.cs` (limit `Wait` 10 s; helper używany w plikach `BrowserHostTests.*.cs`) i `WaitStopInProgress` w `HostSessionRaceTests.cs` (10 s). (b) `WaitFor` (10 s) i `AdvanceUntil` (20 s) w `MoonlightAppModeLoopTests.cs`, gdzie raz padł test „second window fact” (DW-466); te same pomocniki w `MoonlightFailedStartLoopTests.cs`, `MoonlightQuitLoopTests.cs`, `NativeAppLoopTests.cs` i innych klasach z DW-434. Zamiana: limit w czasie testowym (jak `Rig.AdvanceUntil` z DW-420) albo, gdzie to niemożliwe, limit zegara ściany nie krótszy niż 30 s, który działa tylko jako strażnik zawieszenia. (c) DW-470: przypadek `fetch-interceptor-live-lets-another-origin-through` w `tools/check-checks-module.ps1` ma granicę `otherMs -lt 1000`; ma porównywać z opóźnieniem interceptora albo czekać na zdarzenie tak, żeby wolny NXDOMAIN nie dawał czerwieni, a żądanie wstrzymane nadal ją dawało. Plan ma listę przejrzanych miejsc (zmienione, zostawione z powodem). Nazwy testów i przypadków się nie zmieniają (mapa je wskazuje). Bez zmiany kodu produktu. Nie zamyka luki mapy i nie zmienia `tools/coverage-map.json`.
Pliki: `tests/MediaStation.Core.Tests/BrowserHostTests.cs`, `HostSessionRaceTests.cs`, `Moonlight*Tests.cs`, `NativeApp*Tests.cs`, inne klasy z DW-434, `tools/check-checks-module.ps1`, `deferred-work.md`.
Decision (2026-12-11 (auto), Sofia): ticket idzie pierwszy (przed tracerem), bo jedna czerwień bramki scalającej zatrzymuje cudzy ticket, a ta epika scala osiem razy po około 23 min. Zastępuje decyzję z 2026-12-06 o miejscu po tickecie 1.

## Requirements

Verify: (1) Zmienione klasy testów zielone; w zmienionych miejscach nie ma limitu zegara ściany krótszego niż 30 s (grep w planie). (2) Czerwień nadal działa: dla każdego zmienionego pomocnika warunek, który nigdy się nie spełni, kończy test błędem w skończonym czasie (przypadek ujemny w teście albo w planie). (3) Dowód pod obciążeniem: zmienione klasy zielone w co najmniej 5 biegach z obciążeniem CPU (np. 2 × liczba rdzeni logicznych), wynik i czasy w planie. (4) DW-470: `tools/check-checks-module.ps1 -NoDesktop` zielone w obu edycjach PowerShella; przypadek jest czerwony, gdy żądanie innego originu zostaje wstrzymane. (5) `dotnet test --filter "Category!=Desktop"` zielone, bramka zielona, `GATE PASS`. DW-463, DW-466, DW-470 i DW-434 dostają `status` i wpis wyniku w `deferred-work.md`. Pozycje żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/epic-luki-mapy.md
