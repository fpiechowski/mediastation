---
id: 47
type: story
title: "Moduł checków: jeden szew wyniku kroku i jeden porządek po biegu w miejsce kopii w checkach"
parent: backlog
covers: []
after: ["MED-155", "MED-158"]
assignee: ""
refined: true
hitl: false
risk: medium
tracker_id: "MED-160"
remote: "nimbalyst://MED-160"
tracker_status: done
---

# Moduł checków: jeden szew wyniku kroku i jeden porządek po biegu w miejsce kopii w checkach

## Description

Źródło: DW-452 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`, wpis „Szew wyniku kroku, mapowanie tekstu zatrzymania na powód i porządek po biegu żyją w checkach, nie w module”). Ticket zamyka resztę DW-452.

Część DW-452 jest już zrobiona: `Get-StopReason` w miejsce siedmiu kopii reguły „tekst zatrzymania na powód” (6.2, 6.3), `Write-UnfinishedSteps` w miejsce kopii `Write-MissingSteps` (6.22), wynik według powodu (6.23). Zostają dwie sprawy:

- szew „wynik kroku” (jak check zapisuje wynik kroku, zanim drukuje linię `STEP`) ma 6 wzorów w checkach (tickety 3.10-3.19);
- porządek po biegu (sprzątanie procesów, okien, plików i stanu po checku) ma 3 wzory.

AD-22 chce reguł kroku w module. Lekcja retro epic-mapa-pokrycia: wzór, który się powtarza, idzie do modułu. Po zmianie `tools/MediaStation.Checks.psm1` ma jedną funkcję (albo jeden zestaw funkcji) na każdą z tych spraw, checki ją wołają, a reguła AST w `tools/check-checks-module.ps1` pilnuje, że lokalna kopia nie wróci. Linie `STEP` i `CASE` checków się nie zmieniają.

Priorytet średni (P2). Kolejność: po backlog-42 i backlog-46 (zmieniają te same checki). Ticket nie zmienia `tools/live-run.ps1` ani `tools/live-run/`.

## Requirements

Verify: na bieżącej maszynie (zapisz jej nazwę w planie) `pwsh -NoProfile -File tools/run-all-check-selftests.ps1`, potem `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`, oba zielone; nowa reguła AST ma przypadek ujemny, czerwony na kopii; wyjście linii `STEP` i `CASE` self-testów checków jest takie samo przed i po; `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`. Żywe punkty: `not-applicable`, powód `live checks off`.

1. **REQ-01: Spis wzorów**
   **Given** checki `tools/check-*.ps1` na bazie ticketu
   **When** builder je czyta
   **Then** plan ma spis wzorów szwu wyniku kroku i wzorów porządku po biegu (check, plik, miejsce, wzór); gdy liczba różni się od 6 i 3 z DW-452, plan podaje powód

2. **REQ-02: Szew wyniku kroku w module**
   **Given** spis z REQ-01
   **When** ticket zmienia checki
   **Then** każdy check ze spisu zapisuje wynik kroku przez funkcję modułu, a nie przez własną kopię wzoru

3. **REQ-03: Porządek po biegu w module**
   **Given** spis z REQ-01
   **When** ticket zmienia checki
   **Then** każdy check ze spisu sprząta po biegu przez funkcję modułu, a nie przez własną kopię wzoru; sprzątanie biegnie także po wyjątku i po wczesnym wyjściu

4. **REQ-04: Reguła AST pilnuje kopii**
   **Given** `tools/check-checks-module.ps1`
   **When** biegnie nowa reguła AST (wzór reguły `stop-reason-copies`)
   **Then** reguła jest zielona na checkach po zmianie i czerwona na przypadku ujemnym z lokalną kopią szwu albo porządku

5. **REQ-05: Zachowanie bez zmian**
   **Given** wyjście self-testów checków przed i po zmianie
   **When** plan je porównuje
   **Then** linie `STEP` i `CASE` są takie same (poza czasem i ścieżkami tymczasowymi); liczba przypadków nie spada; kody wyjścia checków są takie same

6. **REQ-06: DW-452 jest zamknięty**
   **Given** wpis DW-452
   **When** ticket się kończy
   **Then** DW-452 ma `status: done` z datą i odnośnikiem do backlog-47

## Boundaries

- Poza ticketem: lista powodów `$script:StepReasons`, `Get-StopReason`, `Write-UnfinishedSteps` (bez zmiany zachowania), `tools/live-run.ps1`, `tools/live-run/`, `tools/coverage-map.json`, tekst AD-22.
- Poza ticketem: podział modułu i inne duplikaty wokół skryptu biegu (DW-524).
- Must not change: to, co kroki checków sprawdzają, ich linie `STEP` i kody wyjścia.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-452 (źródło), DW-524 (poza ticketem)
- retro — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia-retrospective.md, D3, G3 (a)-(d); _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike-retrospective.md, E3
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-22 „Powód obowiązkowy”
- tool — tools/MediaStation.Checks.psm1, tools/check-checks-module.ps1 (reguła `stop-reason-copies`), tools/run-all-check-selftests.ps1

## Notes

- Decision: DW-452 to ticket backlogu (właściciel `backlog`, retro E3) (2026-12-22 (auto), Sofia, brief Initiative Leada initiative-headless-tests).
- Decision: `after` 42 i 46: oba zmieniają checki z tego spisu; po nich ten ticket nie ma konfliktu scalania (2026-12-22 (auto)).
- Decision: priorytet średni (P2), ryzyko `medium`: zmiana w wielu checkach naraz; błąd daje zły wynik kroku albo proces, który zostaje po checku (2026-12-22 (auto)).
- Decision: kryteria jako spis i minimum, bez stałej liczby wzorów, bo stan mógł się zmienić od 2026-12-13 (2026-12-22 (auto)).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-22 (auto)).
- Decision: bramka backlog-47 (2026-12-23 (auto), ALDER, `%TEMP%\mediastation-briefs\gate47.log`, ostatnia linia `GATE FAIL`, EXIT=1) padła tylko na teście L3 Edge `netflix-errors.edge.test.ts` (reloads once on a page of a title, `Error: cdp closed`); `coverage-map` padł na tym samym teście. Zasada "znany flaky test" (`ticket-builds.md`, "A red the ticket did not cause"): wpis DW o niestabilności testu to `DW-566`; test osobno `npx vitest run --config vitest.edge.config.ts page/edge/netflix-errors.edge.test.ts` w worktree ticketu: 9 z 9 biegów exit 0 (Edge 159.0.4402.78); `git diff --name-only 2bd9fc6d <gałąź> -- src tests web` pusty (ticket zmienia tylko `tools/`). Reszta bramki zielona (dotnet 6441, vitest 2476, node 347, selftest 5364, check 1896; `selftests` 1054,7 s). Merge bez drugiej bramki, bo czerwień nie pochodzi z kodu ticketu (Initiative lead poinformowany 06:11).
- Decision: backlog-47 zmergowany 2026-12-23 (auto): merge `11aecb9e` (`--no-ff`, `HEAD^1` = `43799a10`), numeracja DW `96ff8528` (DW-560..565 z gałęzi, DW-566 po bramce), bramka `GATE FAIL` tylko na znanym flaky teście L3 Edge (zob. wyżej); kroki bramki: `selftests` 1054,7 s, `check-checks-module` 123,5 s i 98,9 s.
