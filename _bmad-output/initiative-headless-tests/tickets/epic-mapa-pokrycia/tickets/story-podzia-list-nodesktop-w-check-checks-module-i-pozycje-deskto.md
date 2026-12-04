---
id: 21
type: story
title: "Podział list -NoDesktop w check-checks-module i pozycje desktop: przypadków (DW-419)"
parent: epic-mapa-pokrycia
covers: [R1]
after: [20]
hitl: false
risk: medium
tracker_id: "MED-65"
remote: "nimbalyst://MED-65"
tracker_status: backlog
---

# Podział list -NoDesktop w check-checks-module i pozycje desktop: przypadków (DW-419)

## Description

Zamyka DW-419 i ADR `tools/adr-gate-nodesktop-skips-headless-edge-cases.md`. `tools/check-checks-module.ps1` ma dziś jedną listę 15 nazw (`$desktopCases`). Ticket dzieli ją na `$desktopCases` (8 przypadków pulpitu: okno WinForms, zrzut ekranu) i `$deferredEdgeCases` (7 przypadków Edge headless do DW-409: `fetch-interceptor-live-holds-its-origin`, `fetch-interceptor-live-lets-another-origin-through`, `fetch-interceptor-live-holds-file`, `fetch-interceptor-live-stopped`, `fetch-interceptor-live-body-file-answers`, `fetch-interceptor-body-file-is-an-optional-parameter`, `fetch-interceptor-live-cleanup`). Pod `-NoDesktop` przypadek pulpitu daje `SKIP <przypadek>: -NoDesktop` i linię końcową `NODESKTOP excluded=<n>`, a przypadek odroczony `SKIP <przypadek>: deferred DW-409` i `DEFERRED excluded=<n>`; brak linii końcowej to FAIL kroku. Linia `CHECKS` w raporcie bramki dostaje pole `deferred=<n>` z linii `DEFERRED`, a `desktopExcluded` liczy tylko pulpit (z 30 do 16 po obu edycjach). Każde wywołanie przypadku z obu list leży w gałęzi, którą `-NoDesktop` omija. Test mapy czyta pulpit tylko z literału `$desktopCases` (AST) i wymaga pozycji `desktop:check-checks-module#<przypadek>` dla każdego z 8 przypadków (bijekcja); przypadki Edge headless nie mają pozycji `desktop:`. Test tekstu bramki pada, gdy krok L3 jest w tabeli, a lista odroczona ma nazwę. `check-checks-module.ps1` przechodzi też na `Write-CaseResult` (ticket 4 zrobił to dla jego przypadków czystych; tu dla linii `SKIP`).
Nie zmienia tego, co przypadki sprawdzają; nie przywraca przypadków Edge do bramki (epic-kontrakt-strony-headless).

## Requirements

Verify: (1) `tools/check-checks-module.ps1 -NoDesktop` w 5.1 i w pwsh: linie `NODESKTOP excluded=8` i `DEFERRED excluded=7`, 15 linii `SKIP` z właściwymi powodami. (2) Linia `CHECKS` bramki: `desktopExcluded=16 deferred=14` (suma obu edycji; wartości potwierdza plan). (3) Przypadki ujemne: brak linii `DEFERRED` daje FAIL kroku; przypadek pulpitu na liście odroczonej albo odwrotnie daje FAIL testu mapy; wywołanie przypadku poza gałęzią `-NoDesktop` daje FAIL testu AST. (4) `RunGatesScriptTests` i `RunGatesSelfTestTests` zielone. (5) `dotnet test --filter "Category!=Desktop"` i bramka zielone. Przypadków pulpitu (bez `-NoDesktop`) nie uruchamia się: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
