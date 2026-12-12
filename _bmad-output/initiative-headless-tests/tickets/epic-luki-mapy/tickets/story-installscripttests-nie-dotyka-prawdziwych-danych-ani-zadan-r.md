---
id: 10
type: story
title: "InstallScriptTests nie dotyka prawdziwych danych ani zadań (retro R2)"
parent: epic-luki-mapy
covers: [R2]
after: [9]
hitl: false
risk: medium
tracker_id: "MED-135"
remote: "nimbalyst://MED-135"
tracker_status: in-progress
---

# InstallScriptTests nie dotyka prawdziwych danych ani zadań (retro R2)

## Description

Remediacja retro epic-luki-mapy (R2; ustalenie D3). Strażnik prawdziwego korzenia danych w `tests/MediaStation.Core.Tests/InstallScriptTests.cs` (`SnapshotRealDataRoot`, wiersze ok. 209-222) sprawdza tylko, czy folder istnieje; na ALDER i UM760 foldery `%LOCALAPPDATA%\MediaStation\{config,data,profiles,logs}` już są, więc wyciek `LOCALAPPDATA` do prawdziwych danych przejdzie test. Domyślny korzeń instalacji `%LOCALAPPDATA%\Programs\MediaStation` nie jest sprawdzany. Zaślepki obejmują tylko pięć poleceń zadania; nowe `Unregister-/Start-ScheduledTask` albo `schtasks.exe` w `tools/install.ps1` dotknęłyby prawdziwego Task Scheduler z testu jednostkowego. Zakres: (a) migawka prawdziwego `%LOCALAPPDATA%\MediaStation` i `%LOCALAPPDATA%\Programs\MediaStation` (lista plików i czasy zapisu), porównana po biegu; (b) sterownik testu definiuje zaślepki rzucające dla każdego polecenia modułu `ScheduledTasks` i dla funkcji `schtasks`, a pozwala tylko na pięć zapisanych. Bez zmiany `tools/install.ps1` i bez zmiany nazw testów, które mapa wskazuje.
Pliki: `tests/MediaStation.Core.Tests/InstallScriptTests.cs`; `tools/coverage-map.json` tylko gdy zmienia się `reason` pozycji `check-install#2` i jej odpowiedników.
Decision (2026-12-12 (auto), Epic Lead, Sofia): R2 idzie jako ticket 5.10 przed odbiorem użytkownika, po 5.9 (obaj zmieniają `tools/coverage-map.json`, więc biegną jeden po drugim). Ticket wzmacnia dowód pozycji `covered`; granice epiki bez zmian.

## Requirements

Verify: (1) Mutacja wycieku `LOCALAPPDATA` (dziecko pisze do prawdziwego korzenia) daje czerwony test (nazwa testu i komunikat asercji w planie). (2) Mutacja z `Start-ScheduledTask` w kopii `install.ps1` daje kod 99 strażnika (kopia robocza, nie plik w repo). (3) Test nie zmienia prawdziwego `%LOCALAPPDATA%` ani rejestru zadań; migawka po biegu równa migawce przed. (4) `dotnet test --filter "Category!=Desktop"` zielone; `GATE PASS`, `MAP ... gap=0`; test mapy zielony. Pozycje żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/epic-luki-mapy.md
