---
id: 54
type: story
title: "Prawdziwe teksty producentów przechodzą przez reguły powodów dpad, pause, action i reload"
parent: backlog
covers: []
after: ["MED-172"]
assignee: ""
refined: true
hitl: false
risk: low
tracker_id: "MED-174"
remote: "nimbalyst://MED-174"
tracker_status: in-progress
---

# Prawdziwe teksty producentów przechodzą przez reguły powodów dpad, pause, action i reload

## Description

Źródło: DW-500 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`). Ticket zamyka DW-500.

Powód kroków 14 i 15 dpad oraz części 9c2 i 5b pause wynika z dopasowania wolnego tekstu luki. Self-testy używają tekstów pisanych ręcznie. Gdy producent zmieni słowo, krok dostaje `FAIL` w miejsce `NOT-APPLICABLE no-content`, a konto bez treści wygląda jak regres produktu. Gałęzie „brak trafienia” w action i reload też nie mają testu: powrót do `COULD-NOT-RUN busy` nie czerwieni nic.

Producenci: `$promptGaps.Add` w `steps-15-episode-prompts.ps1`, `watchKeysNotApplicable` i tekst przycisku R5 w `steps-14-watch-keys.ps1`, luki tytułu i `$barHomeStep.reason` w `check-netflix-pause.ps1`. Reguły: `Get-PartialStepReason`, `Get-BrowseTitleResult`, `Get-BarHomeResult`.

Priorytet średni (P2). Kolejność: po backlog-50 (wspólne pliki).

Pliki, które ticket zmienia: `tools/check-dpad-verdict.ps1`, `tools/check-watch-keys-prompt.ps1`, `tools/check-netflix-pause.ps1`, `tools/check-checks-module.ps1`, `tools/check-netflix-dpad/verdict.ps1`, `tools/check-netflix-dpad/steps-14-watch-keys.ps1`, `tools/check-netflix-dpad/steps-15-episode-prompts.ps1`; `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wspólny).

## Requirements

Verify: na bieżącej maszynie (zapisz jej nazwę w planie) mutacje z REQ-03 i REQ-04 są w planie z czerwonym wynikiem; `pwsh -NoProfile -File tools/check-dpad-verdict.ps1` i `tools/check-netflix-pause.ps1 -SelfTest` zielone; `pwsh -NoProfile -File tools/run-all-check-selftests.ps1`, potem `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`, oba zielone; `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`. Żywe punkty: `not-applicable`, powód `live checks off`.

1. **REQ-01: Teksty dpad z kodu**
   **Given** teksty producentów kroków 14 i 15 zebrane z AST albo z jednej wspólnej funkcji, z próbkami za zmienne
   **When** przechodzą przez `Get-PartialStepReason`
   **Then** każdy daje wynik i powód zapisany w tabeli testu; producent spoza tabeli czerwieni test

2. **REQ-02: Teksty pause z kodu**
   **Given** teksty producentów części 9c2 i 5b
   **When** przechodzą przez `Get-BrowseTitleResult` i `Get-BarHomeResult`
   **Then** każdy daje wynik i powód z tabeli testu; producent spoza tabeli czerwieni test

3. **REQ-03: Zmiana słowa jest czerwona**
   **Given** mutacja jednego słowa w tekście każdego z trzech plików producentów
   **When** biegnie self-test
   **Then** co najmniej jeden przypadek jest czerwony

4. **REQ-04: Brak trafienia to FAIL**
   **Given** gałęzie braku trafienia w `check-browserhost-action.ps1` i `-reload.ps1`
   **When** biegnie reguła AST
   **Then** reguła wymaga `FAIL` bez powodu, a mutacja na `COULD-NOT-RUN busy` jest czerwona

5. **REQ-05: Wpis jest zamknięty**
   **Given** wpis DW-500
   **When** ticket się kończy
   **Then** wpis ma `status: done` z datą, linię `Update` z dowodem i odnośnik do backlog-54

## Boundaries

- Poza ticketem: reszta DW-498 (`$h2Code`, catch instalacji audio-tiles, teksty preflightu e2e), kody powodów AD-22 (DW-502).
- Must not change: wyniki i powody kroków dla dzisiejszych tekstów.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-500 (źródło)
- context — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-22 „Powód obowiązkowy”
- context — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-498 (poza ticketem)

## Notes

- Decision: `after` 50: wspólne `check-checks-module.ps1` i `check-netflix-pause.ps1` (2026-12-23 (auto), Sofia).
- Decision: reguła AST wchodzi do istniejącego checku; nie ma nowego kroku bramki (2026-12-23 (auto)).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-23 (auto)).
