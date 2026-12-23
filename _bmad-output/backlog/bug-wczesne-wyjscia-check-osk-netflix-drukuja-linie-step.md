---
id: 51
type: bug
title: "Wczesne wyjścia check-osk-netflix drukują linie STEP"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
severity: P2
risk: low
tracker_id: "MED-165"
remote: "nimbalyst://MED-165"
tracker_status: in-progress
---

# Wczesne wyjścia check-osk-netflix drukują linie STEP

## Description

Źródło: DW-440 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`). Ticket zamyka DW-440.

AD-22 chce linii `STEP` w każdym wyjściu żywego checku. `tools/check-osk-netflix.ps1` ma dwa wyjścia bez nich:

- bramka `-ForegroundApp` z `-Target web`: `VERDICT not applicable` i kod 2, przed `Import-Module` i przed `$Steps`;
- brak pliku pomocniczego z `check-netflix-dpad/` w pętli dot-source: kod 1.

Backlog-42 naprawił ten sam kształt w trzech innych checkach i zostawił ten poza zakresem.

Priorytet średni (P2). Kolejność: bez zależności; może biec obok innych ticketów.

Pliki, które ticket zmienia: `tools/check-osk-netflix.ps1`, `tools/check-run-entries.ps1`; `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wspólny).

## Reproduction

1. Uruchom przypadek `osk-entry-<powłoka>-web-foregroundapp-gate` w `tools/check-run-entries.ps1`: pinuje `steps=[]`.
2. Usuń w kopii drzewa plik `check-netflix-dpad/helpers.ps1` i uruchom check: kod 1 bez linii `STEP`.

## Cause Hypothesis

Bramka stoi przed importem modułu, a pętla dot-source kończy się przez `exit 1` bez `Write-UnfinishedSteps`.

## Acceptance Criteria

1. **BUG-01: Bramka -ForegroundApp drukuje kroki**
   **Given** `-Target web -ForegroundApp moonlight`
   **When** check się kończy
   **Then** każdy krok z `$Steps` ma jedną linię `STEP <id> NOT-APPLICABLE not-selected`, linie stoją przed `VERDICT`, a kod wyjścia to 2

2. **BUG-02: Brak pliku pomocniczego drukuje kroki**
   **Given** drzewo bez jednego pliku z pętli dot-source
   **When** check się kończy
   **Then** każdy krok ma jedną linię `STEP <id> FAIL`, a kod wyjścia to 1 z tym samym komunikatem

3. **BUG-03: Inne wejścia bez zmian**
   **Given** przypadki `osk-entry-*`
   **When** biegnie self-test
   **Then** wszystkie poza przypadkiem bramki mają ten sam oczekiwany wynik co przed zmianą

4. **BUG-04: Wpis jest zamknięty**
   **Given** wpis DW-440
   **When** ticket się kończy
   **Then** wpis ma `status: done` z datą, linię `Update` z dowodem i odnośnik do backlog-51

## Verification

Na bieżącej maszynie (zapisz jej nazwę w planie) przypadek bramki i przypadek brakującego pliku są czerwone na starej logice i zielone po zmianie; `pwsh -NoProfile -File tools/check-osk-netflix.ps1 -SelfTest` zielony w PowerShell 5.1 i 7; `pwsh -NoProfile -File tools/run-all-check-selftests.ps1`, potem `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`, oba zielone; `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`. Żywe punkty: `not-applicable`, powód `live checks off`.

## Boundaries

- Poza ticketem: `tools/check-checks-module.ps1` i moduł checków (backlog-49, backlog-50), kroki scenariuszy OSK.
- Must not change: kody wyjścia i teksty `VERDICT`; odmowa `not-under-runner`.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-440 (źródło)
- context — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-22 „Protokół kroków”
- context — _bmad-output/backlog/story-wczesne-wyjscia-check-netflix-dpad-check-browserhost-e2e-i-c.md (backlog-42, wzór)

## Notes

- Decision: ticket zamiast „pokaże pierwszy żywy bieg” (Program Lead, brief fali 1) (2026-12-23 (auto), Sofia).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-23 (auto)).
