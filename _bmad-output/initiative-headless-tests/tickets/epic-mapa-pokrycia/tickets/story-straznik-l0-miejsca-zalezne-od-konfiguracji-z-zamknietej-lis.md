---
id: 24
type: story
title: "Strażnik L0: miejsca zależne od konfiguracji z zamkniętej listy"
parent: epic-mapa-pokrycia
after: [23]
hitl: false
risk: low
tracker_id: "MED-68"
remote: "nimbalyst://MED-68"
tracker_status: backlog
---

# Strażnik L0: miejsca zależne od konfiguracji z zamkniętej listy

## Description

AD-20, „Konfiguracja”, i ADR `tools/adr-release-tests-in-default-configuration.md`: bramka buduje i testuje w Debug, a wydanie publikuje Release. Strażnik L0 (test w `tests/MediaStation.Core.Tests`, wzór: `DesktopTraitGuardTests`, bez cechy `Desktop`) przegląda źródła i pada, gdy znajdzie miejsce zależne od konfiguracji poza zamkniętą listą dzisiejszych miejsc: `#if` na symbolu zależnym od `Configuration` (`DEBUG`, `SHELL_DEV_SERVER`), `[Conditional]`, `Debug.*`, warunek MSBuild na `Configuration` albo na właściwości od niej zależnej (`MediaStationShellFromDevServer`), `import.meta.env.*`, `process.env.NODE_ENV`. Lista dzisiejszych miejsc powstaje w planie z przeszukania `src/`, `web/` i plików `.csproj`; każde ma powód. Nowe miejsce idzie przez architekturę (komunikat strażnika to mówi). Strażnik sam nie zmienia kodu produkcyjnego.
Decision (2026-12-03 (auto), Sofia): lista dzisiejszych miejsc jest częścią testu; luki kontraktu (pomocnik w innym pliku, `#if` w nietypowej formie) zapisuje plan jako wpis DW, jak przy `DesktopTraitGuardTests` (DW-407).

## Requirements

Verify: (1) Przypadki na źródle w pamięci: `#if DEBUG` w nowym pliku daje porażkę z nazwą pliku; to samo miejsce na liście dzisiejszych przechodzi; `import.meta.env.MODE` w pliku `.ts` poza listą daje porażkę; `[Conditional("DEBUG")]` daje porażkę. (2) Na repo strażnik jest zielony, a plan wylicza dzisiejsze miejsca. (3) `dotnet test --filter "Category!=Desktop"` zielone, strażnik wśród wykonanych testów (nazwa w planie); bramka zielona.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
