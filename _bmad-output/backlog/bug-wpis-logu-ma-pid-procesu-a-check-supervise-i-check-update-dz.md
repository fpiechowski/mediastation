---
id: 52
type: bug
title: "Wpis logu ma pid procesu, a check-supervise i check-update dzielą log na przebiegi po tym polu"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
severity: P1
risk: medium
tracker_id: "MED-166"
remote: "nimbalyst://MED-166"
tracker_status: in-progress
---

# Wpis logu ma pid procesu, a check-supervise i check-update dzielą log na przebiegi po tym polu

## Description

Źródło: DW-402, DW-488 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`). Ticket zamyka DW-402, DW-488.

Od ticketu 14.2 stary supervisor pisze `superviseHandoff` dopiero po dowodzie życia nowego, czyli po wpisie `start` nowego. `Split-SupervisorRuns` i `Split-UpdateSupervisorRuns` dzielą log po kolejności wpisów, więc przypisują ten wpis złemu przebiegowi. Checki nie znają też drogi odmowy breakaway, którą idzie supervisor z zadania testowego. Biegi H i X dadzą fałszywy `FAIL`. Fikstura ma kolejność sprzed 14.2, więc `-SelfTest` jest zielony.

Kierunek jest już w architekturze: AD-13 „Logi” (addytywne pole `pid` piszącego procesu w kopercie) i AD-17 „Kontrole i odbiór” (oczekiwany log drogi odmowy, N + 1 procesów `--supervise`).

Ten sam ticket przypina w teście źródłowym użycie `ProcessChildLauncher` w `SuperviseMode.Start` (DW-488): dziś test stand-inu buduje własne porty, więc zmiana w `Start` go nie czerwieni.

Priorytet wysoki (P1). Kolejność: bez zależności; może biec obok innych ticketów.

Pliki, które ticket zmienia: `src/MediaStation.Core/Logging/JsonLinesLog.cs`, `tests/MediaStation.Core.Tests/JsonLinesLogTests.cs`, `tests/MediaStation.Core.Tests/SuperviseModeSourceTests.cs`, `tools/check-supervise.ps1`, `tools/check-update.ps1`, `tools/fixtures/check-supervise.fixture.jsonl`; `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wspólny).

## Reproduction

1. Ułóż log w kolejności z 14.2: `start` nowego supervisora, potem `superviseHandoff` starego.
2. Puść go przez `Split-SupervisorRuns`: `superviseHandoff` trafia do przebiegu nowego supervisora.

## Cause Hypothesis

Tylko wpis `start` niesie `pid` piszącego, więc podział używa kolejności wpisów.

## Acceptance Criteria

1. **BUG-01: Koperta ma pid**
   **Given** wpis zapisany przez `JsonLinesLog`
   **When** test czyta linię JSON
   **Then** koperta ma pole `pid` z pidem procesu, który pisze; pola w `data` (także `data.pid`) są bez zmian

2. **BUG-02: Zapasowy zapis też ma pid**
   **Given** `data`, których nie da się zserializować
   **When** log pisze wpis zastępczy
   **Then** wpis ma `pid`

3. **BUG-03: Podział po pid**
   **Given** fikstura w kolejności z 14.2, z przeplotem dwóch supervisorów
   **When** biegnie `Split-SupervisorRuns` i `Split-UpdateSupervisorRuns`
   **Then** każdy wpis należy do przebiegu swojego procesu

4. **BUG-04: Droga udanego breakaway**
   **Given** fikstura z `superviseHandoff {breakaway: true}`
   **When** biegną reguły H i X
   **Then** nie ma problemów

5. **BUG-05: Droga odmowy breakaway**
   **Given** fikstura z `superviseBreakawayRefused`, `superviseHandoff {breakaway: false}`, `superviseHandoffWaiting` i końcem starego supervisora po końcu nowego, jego kodem
   **When** biegną reguły H i X
   **Then** nie ma problemów, a oczekiwana liczba procesów `--supervise` to N + 1

6. **BUG-06: Prawdziwa wada jest dalej czerwona**
   **Given** fikstury bez `superviseHandoff` albo ze złym kodem końca starego supervisora
   **When** biegną reguły
   **Then** każda daje problem

7. **BUG-07: Launcher w Start jest przypięty**
   **Given** `SuperviseMode.cs`
   **When** biegnie `SuperviseModeSourceTests`
   **Then** test wymaga `var supervisorPid = Environment.ProcessId;` i `new ProcessChildLauncher(supervisorPid)` jako pierwszego portu, a mutacja każdego z nich go czerwieni

8. **BUG-08: Wpisy są zamknięte**
   **Given** wpisy DW-402, DW-488
   **When** ticket się kończy
   **Then** każdy z nich ma `status: done` z datą, linię `Update` z dowodem i odnośnik do backlog-52

## Verification

Na bieżącej maszynie (zapisz jej nazwę w planie) `dotnet test MediaStation.slnx --filter "Category!=Desktop"` zielony; nowe testy i przypadki fikstur są czerwone na starej logice; `check-supervise.ps1 -SelfTest` i `check-update.ps1 -SelfTest` zielone w PowerShell 5.1 i 7; `pwsh -NoProfile -File tools/run-all-check-selftests.ps1`, potem `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`, oba zielone; `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`. Żywe punkty: `not-applicable`, powód `live checks off`.

## Boundaries

- Poza ticketem: wybór `$h2Code` (DW-498), filtr celu strony w `check-supervise.ps1` (backlog-59), pomiar czasu handoffu (DW-401), tekst architektury.
- Must not change: istniejące pola koperty `ts`, `level`, `src`, `msg`, `data`, `err`; zachowanie supervisora.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-402, DW-488 (źródło)
- context — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-13 „Logi” i AD-17 „Łańcuch czekających supervisorów”
- context — src/MediaStation.App/Supervise/SuperviseMode.cs
- context — tests/MediaStation.App.Tests/SupervisorStandIn.cs

## Notes

- Decision: DW-488 idzie z DW-402: ten sam moduł supervisora i mała praca w jednym pliku testu (2026-12-23 (auto), Sofia).
- Decision: ryzyko `medium`: pole trafia do każdego wpisu logu produktu; czytniki muszą przyjąć log bez `pid` ze starszej wersji (2026-12-23 (auto)).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-23 (auto)).
