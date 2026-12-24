---
id: 55
type: story
title: "Test xUnit buduje plan żywego biegu z prawdziwej mapy"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
risk: low
tracker_id: "MED-168"
remote: "nimbalyst://MED-168"
tracker_status: in-progress
---

# Test xUnit buduje plan żywego biegu z prawdziwej mapy

## Description

Źródło: DW-542 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`). Ticket zamyka DW-542.

Self-test `tools/live-run.ps1` używa fałszywej mapy. Test mapy (`tools/test-coverage-map.ps1`) nie zna parsera wywołań z `tools/live-run/plan.ps1`. Zmiana mapy może więc dać `run`, który parser odrzuca (`bad-run`), albo powtórzony tekst wywołania, i bramka tego nie złapie.

`pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` nic nie uruchamia. Na `3cc7ab80` (ran on ALDER (B760 Pro RS/D4, Windows 11 Home)) kończy się kodem 0 i linią `PLAN invocations=35 run=33 skip=2 bad=0 l5=2`.

Priorytet średni (P2). Kolejność: bez zależności; może biec obok innych ticketów.

Pliki, które ticket zmienia: tests/MediaStation.Core.Tests/LiveRunPlanScriptTests.cs (nowy); `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wspólny).

## Requirements

Verify: na bieżącej maszynie (zapisz jej nazwę w planie) `dotnet test MediaStation.slnx --filter "Category!=Desktop"` zielony z nowym testem; plan ma czerwony wynik na złej mapie; `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`. Żywe punkty: `not-applicable`, powód `live checks off`.

1. **REQ-01: Plan z mapy repo**
   **Given** `tools/coverage-map.json` z repo
   **When** test xUnit uruchamia `tools/live-run.ps1 -ShowPlan`
   **Then** kod wyjścia to 0, linia podsumowania ma `bad=0`, a liczba wywołań `run` jest większa od 0

2. **REQ-02: Bez powtórzonych wywołań**
   **Given** linie `PLAN RUN` planu
   **When** test je porównuje
   **Then** żaden tekst wywołania się nie powtarza

3. **REQ-03: Zły run jest czerwony**
   **Given** kopia mapy z `run`, który parser odrzuca
   **When** ta sama ocena czyta jej plan
   **Then** ocena jest czerwona i podaje problem

4. **REQ-04: Test niczego nie zmienia**
   **Given** wyłączony przełącznik `live_run`
   **When** test biegnie
   **Then** nie powstaje blokada pierwszego planu ani raport biegu, a test nie ma cechy `Desktop`

5. **REQ-05: Wpis jest zamknięty**
   **Given** wpis DW-542
   **When** ticket się kończy
   **Then** wpis ma `status: done` z datą, linię `Update` z dowodem i odnośnik do backlog-55

## Boundaries

- Poza ticketem: `tools/live-run.ps1`, `tools/live-run/`, `tools/run-gates.ps1`, treść mapy.
- Must not change: przełącznik `live_run`.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-542 (źródło)
- context — tools/live-run.ps1 (`-ShowPlan`), tools/live-run/plan.ps1 (`Get-LiveRunPlan`)
- context — tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs (wzór testu skryptu)
- context — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-21

## Notes

- Decision: test xUnit, a nie krok bramki: krok `dotnet-test` już go uruchamia (2026-12-23 (auto), Sofia).
- Decision: liczby planu nie są przypięte, bo mapa rośnie (2026-12-23 (auto)).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-23 (auto)).
