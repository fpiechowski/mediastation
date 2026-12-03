---
id: 16
type: story
title: "Strażnik L0 widzi API Win32 z DW-411"
parent: epic-bramka-i-ci
covers: [R8]
after: []
hitl: false
risk: medium
tracker_id: "MED-41"
remote: "nimbalyst://MED-41"
tracker_status: backlog
---

# Strażnik L0 widzi API Win32 z DW-411

## Description

Zamyka D3 retro (T3), DW-411 i część DW-407. Od ticketu 2.9 (`94dfe47`) także `release.yml` woła bramkę, więc testy `MediaStation.App.Tests` bez cechy `Desktop`, które tworzą obiekty Win32, biegną i przy wydaniu, i w `ci.yml`; wpis DW-411 nadal mówi, że `release.yml` uruchamia tylko testy Core. Strażnik L0 (`DesktopTraitGuardTests.cs:18-32`) tych API nie zna (0 trafień `SystemEvents`). Zakres: lista API strażnika dostaje `SystemEvents`, `RegisterPowerSettingNotification` i okno message-only (`CreateWindowEx`/`HWND_MESSAGE`). Każda klasa, którą to złapie (`PowerNotificationsHarnessTests`, `SessionEndSignalSourceTests`, `SystemEventsDisplayChangeSourceTests`, `Win32MonitorLookupTests`; plan zapisuje wynik strażnika co do jednej), ma cechę `Desktop` albo stoi na jawnej liście wyjątków strażnika z powodem `(auto)`. Plan wybiera wariant z dowodu (czy klasa potrzebuje sesji interaktywnej) i go zapisuje; ostateczny wynik na runnerze (czy te klasy biegną na `windows-latest`) daje odbiór U1 retro. Wpis DW-411 dostaje aktualny powód: od 2.9 `release.yml` też je uruchamia (i status, jeśli plan go zamyka).
Pliki, które ticket edytuje: `tests/MediaStation.Core.Tests/DesktopTraitGuardTests.cs`, cztery pliki w `tests/MediaStation.App.Tests/` (tylko cecha `Desktop`, jeśli plan wybierze cechę) i wpis DW-411 (oraz uwaga przy DW-407) w `_bmad-output/initiative-mediastation-mvp/deferred-work.md`. Nie edytuje `tools/run-gates.ps1` ani workflowów.
Decision (2026-12-03 (auto), Sofia): wariant (cecha albo lista wyjątków) zostaje planowi, bo zależy od tego, czy klasa naprawdę potrzebuje pulpitu; cecha `Desktop` usuwa test z `desktopExcluded=110`, więc plan zapisuje nową liczbę. Niezależny od 13–15 (inne pliki).

## Requirements

Verify: (1) Test strażnika L0 ma czerwone asercje na łańcuchu w pamięci dla każdego nowego API (`SystemEvents`, `RegisterPowerSettingNotification`, okno message-only) w klasie bez cechy `Desktop`; zielone dla klasy z cechą albo z wpisem na liście wyjątków. (2) Strażnik na repo przechodzi: każda z czterech klas (plan podaje wynik co do jednej) ma cechę `Desktop` albo wpis na liście wyjątków z powodem `(auto)`. (3) `dotnet test --filter "Category!=Desktop"` zielone raz; `desktopExcluded` w linii `DOTNET` w planie z nową liczbą wobec 110; pełna bramka `GATE PASS`. (4) DW-411 ma aktualny powód z `release.yml` (od 2.9) i datę `Update`. (5) `git diff --stat`: tylko pliki z opisu i plan. (6) Wynik na runnerze: `not-applicable`, powód `brak pushu w buildzie`; sprawdza go odbiór U1. Punkty żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci.md
