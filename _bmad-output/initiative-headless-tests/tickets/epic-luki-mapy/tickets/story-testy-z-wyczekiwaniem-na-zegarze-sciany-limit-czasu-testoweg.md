---
id: 2
type: story
title: "Testy z wyczekiwaniem na zegarze ściany: limit czasu testowego (DW-463)"
parent: epic-luki-mapy
covers: [R2]
after: [1]
hitl: false
risk: medium
tracker_id: "MED-95"
remote: "nimbalyst://MED-95"
tracker_status: backlog
---

# Testy z wyczekiwaniem na zegarze ściany: limit czasu testowego (DW-463)

## Description

Zamyka DW-463 (właściciel: ta epika). Zamienia zegar ściany w `BrowserHostTests.Eventually` (limit 10 s, `BrowserHostTests.cs`) i w `HostSessionRaceTests` (`WaitStopInProgress`, limit 10 s) na limit czasu testowego (jak `Rig.AdvanceUntil` w DW-420) albo, gdzie to niemożliwe, na limit nie krótszy niż 30 s; przegląda inne klasy z `Eventually` albo wyczekiwaniem krótszym niż 30 s (DW-434) i wpisuje wynik do planu (zmienione, zostawione z powodem). Test nie mierzy zegara ściany, więc nie wydłuża się pod obciążeniem CPU z równoległych części self-testu bramki (`MaxParallelParts`).
Decision (2026-12-06 (auto), Sofia): ticket stoi zaraz po tracerze i przed ticketami 3-4, bo te dodają testy do `BrowserHostTests.cs` i mają używać już poprawionego `Eventually`; jeden plik, więc łańcuch.

## Requirements

Verify: (1) Test `BrowserHostTests` i `HostSessionRaceTests` zielone; żaden z nich nie czeka na zegar ściany dłużej niż jego limit testowy (grep w planie: `Eventually` i `WaitStopInProgress` bez `TimeSpan.FromSeconds(10)`). (2) Dowód pod obciążeniem: test biegnie zielony razem z drugim `dotnet test` tej samej klasy (albo z obciążeniem CPU) w jednym biegu, czas z planu. (3) `dotnet test --filter "Category!=Desktop"` zielone, bramka zielona. DW-463 i DW-434 dostają `status` i wpis wyniku w `deferred-work.md`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/epic-luki-mapy.md
