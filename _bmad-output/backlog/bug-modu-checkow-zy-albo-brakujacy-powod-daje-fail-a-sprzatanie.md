---
id: 50
type: bug
title: "Moduł checków: zły albo brakujący powód daje FAIL, a sprzątanie i ponowny zapis kroku nie gubią faktów"
parent: backlog
covers: []
after: ["MED-164"]
assignee: ""
refined: true
hitl: false
severity: P1
risk: medium
tracker_id: "MED-172"
remote: "nimbalyst://MED-172"
tracker_status: in-progress
---

# Moduł checków: zły albo brakujący powód daje FAIL, a sprzątanie i ponowny zapis kroku nie gubią faktów

## Description

Źródło: DW-497, DW-564, DW-565 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`). Ticket zamyka DW-497, DW-564, DW-565.

Moduł `tools/MediaStation.Checks.psm1` ma trzy luki w zapisie kroków:

- DW-497: w trybie ścisłym `Write-StepResult` rzuca, gdy dynamiczny `NOT-APPLICABLE` albo `COULD-NOT-RUN` nie ma powodu albo ma powód o innym wyniku. Linie `STEP` urywają się, nie ma `VERDICT`, kod to 1. Opis w module mówi „pisze FAIL”.
- DW-564: `Invoke-RunCleanup` bez `-OnProblem` dopisuje `cleanup: ...` wprost do listy, więc log dowodów nie ma linii `PROBLEM:`. Zapas po wyjątku handlera w dpad wpisuje zwykły tekst do listy rekordów, z której `Get-DpadVerdict` czyta `.step` i `.message`.
- DW-565: drugi zapis tego samego kroku bez powodu zostawia powód z pierwszego zapisu, a AD-22 wiąże powód z jego wynikiem.

Pierwszy żywy bieg może przez nie stracić wyniki kroków, które przeszły.

Priorytet wysoki (P1). Kolejność: po backlog-49 (wspólne pliki).

Pliki, które ticket zmienia: `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1`, `tools/check-audio-tiles.ps1`, `tools/check-moonlight-host.ps1`, `tools/check-moonlight-return.ps1`, `tools/check-browserhost-cdp-reset.ps1`, `tools/check-netflix-pause.ps1`, `tools/check-netflix-playback.ps1`, `tools/check-netflix-screens.ps1`, `tools/check-netflix-dpad.ps1`; `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wspólny).

## Reproduction

1. Zawołaj `Write-StepResult` z wynikiem ze słownika `NOT-APPLICABLE` i pustym powodem: wyjątek w miejsce linii `STEP`.
2. Zawołaj `Invoke-RunCleanup` bez `-OnProblem` z akcją, która rzuca: log dowodów nie ma linii `PROBLEM:`.
3. Zapisz krok jako `NOT-APPLICABLE` z powodem, potem jako `FAIL` bez powodu: stary powód zostaje.

## Cause Hypothesis

Tryb ścisły rzuca w miejscu druku; rama nie zna funkcji `Problem` checku; `Save-StepResult` pisze `Reasons[Id]` tylko z niepustym powodem.

## Acceptance Criteria

1. **BUG-01: Zły powód daje FAIL, a linie idą dalej**
   **Given** wynik `NOT-APPLICABLE` albo `COULD-NOT-RUN` bez powodu albo ze złą parą
   **When** `Write-StepResult` drukuje krok
   **Then** powstaje jedna poprawna linia `STEP <id> FAIL`, komunikat nazywa krok i przyczynę, a następne kroki mają swoje linie

2. **BUG-02: Problem sprzątania jest w logu dowodów**
   **Given** każdy check z listy DW-564 i akcja sprzątania, która rzuca
   **When** rama kończy pracę
   **Then** problem jest w liście problemów i w logu dowodów, raz w każdym z nich

3. **BUG-03: Zapas w dpad ma kształt rekordu**
   **Given** handler problemu dpad, który rzuca
   **When** rama używa zapasu
   **Then** lista problemów ma rekord z `step` i `message`, a `Get-DpadVerdict` czyta go bez błędu

4. **BUG-04: Powód należy do ostatniego zapisu**
   **Given** krok zapisany drugi raz bez powodu
   **When** check drukuje linie
   **Then** stary powód znika

5. **BUG-05: Linie STEP bez zmian w innych biegach**
   **Given** wyjście self-testów checków przed i po zmianie
   **When** plan je porównuje
   **Then** istniejące linie `STEP` i `CASE` są takie same; liczba przypadków nie spada

6. **BUG-06: Wpisy są zamknięte**
   **Given** wpisy DW-497, DW-564, DW-565
   **When** ticket się kończy
   **Then** każdy z nich ma `status: done` z datą, linię `Update` z dowodem i odnośnik do backlog-50

## Verification

Na bieżącej maszynie (zapisz jej nazwę w planie) nowe przypadki modułu są czerwone na starej logice i zielone po zmianie, w PowerShell 5.1 i 7; `pwsh -NoProfile -File tools/run-all-check-selftests.ps1`, potem `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`, oba zielone; `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`. Żywe punkty: `not-applicable`, powód `live checks off`.

## Boundaries

- Poza ticketem: lista powodów i tabela `Get-StopReason` (AD-22), teksty producentów (backlog-54).
- Must not change: reguła AST `stop-reason-copies` dalej łapie stałe złe wyniki.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-497, DW-564, DW-565 (źródło)
- context — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-22 „Powód obowiązkowy”
- context — _bmad-output/backlog/story-modu-checkow-jeden-szew-wyniku-kroku-i-jeden-porzadek-po-bie.md (backlog-47, źródło ram)

## Notes

- Decision: DW-497 naprawia sam moduł, nie każdy `Write-RunSteps`: jedno miejsce, bez zmian w checkach (2026-12-23 (auto), Sofia).
- Decision: `after` 49: oba zmieniają `check-checks-module.ps1` i `check-moonlight-host.ps1` (2026-12-23 (auto)).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-23 (auto)).
