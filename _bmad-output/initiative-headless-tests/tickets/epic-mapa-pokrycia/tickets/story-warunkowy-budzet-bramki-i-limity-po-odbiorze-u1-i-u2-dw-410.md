---
id: 25
type: story
title: "Warunkowy: budżet bramki i limity po odbiorze U1 i U2 (DW-410)"
parent: epic-mapa-pokrycia
after: [24]
hitl: false
risk: medium
tracker_id: "MED-69"
remote: "nimbalyst://MED-69"
tracker_status: backlog
---

# Warunkowy: budżet bramki i limity po odbiorze U1 i U2 (DW-410)

## Description

Zaczyna się dopiero po odbiorze U1 i U2 (pierwszy zielony bieg `ci.yml`, patrz Notes `epic-bramka-i-ci`); dziś ticket zostaje `planned` i nie jest gotowy (pole `unknown`). Zamyka DW-410 i zmiany CI z AD-20 („Zmiany CI po pierwszym biegu na GitHubie”): (a) `tools/run-gates.ps1` dostaje `-GateBudgetMinutes` (po budżecie każdy następny krok to `FAIL <krok>` z powodem `gate budget`, raport i `GATE FAIL` zawsze); (b) `-StepTimeoutMinutes` najwyżej `timeout-minutes` minus 30; (c) `timeout-minutes` w `ci.yml` to budżet plus 10 min, w `release.yml` budżet plus paczka i publikacja plus 10 min, a testy workflowów (`CiWorkflowTests`, `ReleaseWorkflowTests`) czytają budżet ze skryptu; (d) `concurrency` w `ci.yml` (grupa `ci-${{ github.event_name == 'pull_request' && github.ref || github.sha }}`, `cancel-in-progress: true`; DW-413), `push` tylko na `master` plus `pull_request` (DW-417), krok artefaktu z `if: failure()` (DW-416). Gdy epika ma się zamknąć bez tego ticketu, Epic Lead przekazuje go Initiative Leadowi do `epic-kontrakt-strony-headless` (Notes epiki).
Decision (2026-12-03 (auto), Sofia): odbiór U1 i U2 nie nastąpił przy cięciu (epic-bramka-i-ci czeka na odbiór użytkownika), więc ticket stoi na końcu głównej ścieżki, jest warunkowy i nie blokuje kolejnych.

## Requirements

Verify: (1) Self-test bramki: zaślepka, która przekracza budżet, daje `FAIL <krok>` z powodem `gate budget` i `GATE FAIL` z raportem; `-StepTimeoutMinutes` powyżej `timeout-minutes` minus 30 jest odrzucone. (2) `CiWorkflowTests` i `ReleaseWorkflowTests` czytają budżet ze skryptu i pilnują obu wartości `timeout-minutes`, wyrażenia `concurrency`, listy wyzwalaczy i kroku artefaktu (przypadki ujemne). (3) `dotnet test --filter "Category!=Desktop"` i bramka zielone. Bieg `ci.yml` na GitHubie nie jest dowodem tego ticketu, jeśli nie ma odbioru U1.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md

## Notes

- Unknown: Czy użytkownik odebrał już U1 i U2 z epic-bramka-i-ci (pierwszy zielony bieg ci.yml)? Do tego czasu ticket zostaje planned.
