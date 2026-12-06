---
id: 19
type: story
title: "Strażnik konfiguracji zna siódmy rodzaj: tryb Vite w pliku konfiguracji Vite (devCsp, DW-447)"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [12]
hitl: false
risk: low
tracker_id: "MED-105"
remote: "nimbalyst://MED-105"
tracker_status: backlog
---

# Strażnik konfiguracji zna siódmy rodzaj: tryb Vite w pliku konfiguracji Vite (devCsp, DW-447)

## Description

Zamyka DW-447 (AD-20, „Konfiguracja”, decyzja Winstona 2026-12-06 (auto): siódmy rodzaj „tryb Vite w pliku konfiguracji Vite”). Test `ConfigurationPlaceGuardTests` (`tests/MediaStation.Core.Tests/`) czyta dziś sześć rodzajów. Ticket dodaje siódmy: w `web/shell/vite.config.ts` szuka `apply: 'serve'|'build'`, `command` albo `mode` w funkcji konfiguracji i `import.meta.hot`. Jedyne miejsce dziś to wtyczka `devCsp` (`apply: 'serve'`, dev server ma inny CSP niż bundle: różnica „źródło shella”). Wpis `devCsp` trafia na listę `ConfigurationPlaces` z uzasadnieniem tej różnicy; nowe miejsce tego rodzaju bez wpisu na liście jest porażką testu. Formy z DW-447 spoza tego rodzaju (`import.meta['env']`, destrukturyzacja `import.meta`, `process.env['NODE_ENV']`, `define`, `%MODE%` w HTML) to luki kontraktu strażnika w rodzajach z listy, nie nowe rodzaje: ticket ich nie dodaje, a ich stan zostaje w DW-447.
Decision (2026-12-06 (auto), Sofia): ten sam plik testowy dotyka DW-445 i DW-446 (luki kontraktu strażnika C# i MSBuild, ten sam właściciel od dziś). Ticket ich nie zamyka; jeśli plan potrzebuje zmiany tego samego pliku, może domknąć mały przypadek i zapisać to w DW. Nie zmienia architektury ani `vite.config.ts`.

## Requirements

Verify: (1) Przypadki ujemne na źródle w pamięci: `vite.config.ts` z nową wtyczką `apply: 'build'` bez wpisu na liście daje porażkę z nazwą pliku i formy; `import.meta.hot` w pliku konfiguracji bez wpisu daje porażkę. (2) Na repo test zielony; lista ma wpis `devCsp` z uzasadnieniem; usunięcie wpisu daje porażkę. (3) DW-447 dostaje linię `Update` z datą i odsyłaczem do wyniku; DW-445 i DW-446 bez zmiany statusu. (4) `dotnet test --filter "Category!=Desktop"` zielone, test wśród wykonanych (nazwa w planie); bramka zielona. Pozycje żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
