---
id: 58
type: bug
title: "Noc sondy: ukryte okno konsoli, ponowiony alarm i config z BOM"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
severity: P2
risk: low
tracker_id: "MED-170"
remote: "nimbalyst://MED-170"
tracker_status: in-progress
---

# Noc sondy: ukryte okno konsoli, ponowiony alarm i config z BOM

## Description

Źródło: DW-558, DW-571, DW-568 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`). Ticket zamyka DW-558, DW-571, DW-568.

Trzy wady przeszkodzą w pierwszych nocach sondy i w pomiarze:

- DW-558: akcja zadania `MediaStation-DriftProbe` nie ma `-WindowStyle`, więc Task Scheduler otwiera okno konsoli na pulpicie tuż przed decyzją o bezczynności i pierwszym planie.
- DW-571: `writeSummary` zapisuje `last-alert.txt` przed wywołaniem toastu. Po `failed` albo `no-desktop` następne wywołanie daje `alert: same` i alarm nie wraca.
- DW-568: `readMeasureConfig` nie zdejmuje BOM. Config zapisany przez Windows PowerShell 5.1 daje `fail error`, a `measure.done` zużywa jedyny pomiar (krok użytkownika 4).

Priorytet średni (P2). Kolejność: bez zależności; może biec obok innych ticketów.

Pliki, które ticket zmienia: `tools/register-drift-probe-task.ps1`, `tools/drift-probe-summary.mjs`, `tools/drift-probe-summary.test.mjs`, `tools/drift-probe-capture.mjs`, `tools/drift-probe-capture.test.mjs`; `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wspólny).

## Reproduction

1. Przeczytaj `Get-DriftProbeActionArguments`: brak `-WindowStyle`.
2. Zawołaj `writeSummary` dwa razy dla tej samej nocy z sinkiem, który pierwszy raz zwraca `no-desktop`: drugi raz sink nie biegnie.
3. Zawołaj `readMeasureConfig` na pliku z BOM: `JSON.parse` rzuca.

## Cause Hypothesis

Brak argumentu w akcji; znacznik alarmu przed wynikiem toastu; brak zdjęcia BOM w jednym z czterech czytników configu.

## Acceptance Criteria

1. **BUG-01: Ukryte okno**
   **Given** definicja zadania ze skryptu rejestrującego
   **When** self-test czyta argumenty akcji
   **Then** argumenty mają `-WindowStyle Hidden`, a reszta akcji jest bez zmian; pomoc skryptu mówi to samo

2. **BUG-02: Stara definicja jest wykryta**
   **Given** zadanie zarejestrowane bez `-WindowStyle Hidden`
   **When** skrypt sprawdza definicję
   **Then** zgłasza różnicę

3. **BUG-03: Niepokazany alarm wraca**
   **Given** noc z alarmem, której toast dał `failed`, `no-desktop` albo wyjątek
   **When** następne wywołanie `writeSummary` widzi tę samą noc
   **Then** sink biegnie jeszcze raz

4. **BUG-04: Pokazany alarm nie wraca**
   **Given** noc z toastem `shown` albo `file`
   **When** następne wywołanie widzi tę samą noc
   **Then** sink nie biegnie i wynik to `alert: same`

5. **BUG-05: Alarm zostaje w pliku**
   **Given** toast, który się nie pokazał
   **When** bieg się kończy
   **Then** `last-alert.txt` ma tekst alarmu

6. **BUG-06: Config z BOM działa**
   **Given** poprawny config pomiaru zapisany jako UTF-8 z BOM
   **When** czyta go `readMeasureConfig`
   **Then** wynik jest taki sam jak bez BOM

7. **BUG-07: Wpisy są zamknięte**
   **Given** wpisy DW-558, DW-571, DW-568
   **When** ticket się kończy
   **Then** każdy z nich ma `status: done` z datą, linię `Update` z dowodem i odnośnik do backlog-58

## Verification

Na bieżącej maszynie (zapisz jej nazwę w planie) nowe testy są czerwone na starej logice; `node --test tools/drift-probe-summary.test.mjs tools/drift-probe-capture.test.mjs` zielony; `tools/register-drift-probe-task.ps1 -SelfTest` zielony w PowerShell 5.1 i 7, bez rejestracji zadania; `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`. Żywe punkty: `not-applicable`, powód `live checks off`.

## Boundaries

- Poza ticketem: rejestracja zadania na maszynie (krok użytkownika), reguła znacznika `measure.done`, treść toastu, tekst architektury.
- Must not change: harmonogram, konto, limity i wyzwalacz zadania; `tools/live-run.ps1`.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-558, DW-571, DW-568 (źródło)
- context — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-23 (zadanie sondy, „Czytelnik raportu”)
- context — _bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/epic-nocna-sonda-dryfu-retrospective.md

## Notes

- Decision: `-WindowStyle Hidden`; krótki błysk okna przy starcie jest przyjęty. `conhost --headless` odpada, bo zmienia program akcji (2026-12-23 (auto), Sofia).
- Decision: ponowienie alarmu zmienia decyzję planu 7.6 i testy `R6-A3` i `R6-A4`. Zdanie AD-23 o braku ponowienia opisuje stan z DW-571; po scaleniu poprawia je Winston (2026-12-23 (auto)).
- Decision: DW-568 (low) idzie tu, bo musi być przed krokiem użytkownika 4 (2026-12-23 (auto)).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-23 (auto)).
