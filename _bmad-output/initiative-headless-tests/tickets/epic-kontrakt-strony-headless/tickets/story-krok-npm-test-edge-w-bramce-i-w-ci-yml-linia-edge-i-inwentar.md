---
id: 8
type: story
title: "Krok npm-test-edge w bramce i w ci.yml, linia EDGE i inwentarz vitest-edge"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [4, 7]
hitl: false
risk: medium
tracker_id: "MED-80"
remote: "nimbalyst://MED-80"
tracker_status: backlog
---

# Krok npm-test-edge w bramce i w ci.yml, linia EDGE i inwentarz vitest-edge

## Description

Done when 1 i 5. Dodaje do tabeli kroków `tools/run-gates.ps1` wiersz `npm-test-edge` (`npm run test:edge` w `web/`, po `npm-contracts`; kolejność zależności danych jak w AD-20) z tym samym limitem, logiem, linią `PASS|FAIL`, udziałem w `GATE` i zaślepką self-testu co inne kroki. `Invoke-EdgeStep` znika razem z miejscem. Raport bramki ma linię `EDGE version=<x>`, którą skrypt przepisuje z logu kroku (linię wypisuje harness z ticketu 3); skrypt sam nie nazywa Edge (`RunGatesScriptTests`). Brak linii `EDGE` w logu przy zielonym kroku to FAIL kroku (strażnik, który nic nie znajduje, pada). Reporter JSON Vitest daje inwentarz `vitest-edge` (nazwa `<ścieżka od web/>#<describe > it>`, miejsce z epic-mapa-pokrycia, ticket 3.6) i linię `passed/failed/skipped` dla runnera; `skipped`, `pending` i `todo` większe od 0 to FAIL (każdy `SKIP` L3 to FAIL, Done when 5). `.github/workflows/ci.yml`: krok „Show the Edge version” zostaje (brak `msedge.exe` daje czerwony job), jego komentarz o „no Edge step yet” jest poprawiony; bramka loguje wersję Edge, z którą biegł L3. `ci.yml` nadal przekazuje tylko `-Ref`.
Decision (2026-12-03 (auto), Sofia): ticket stoi po 7, bo bramka nie może mieć kroku L3 i niepustej listy odroczonej naraz; po 7 lista jest pusta. Przyrost czasu bramki (nowy krok, jedna konfiguracja Vitest, start Edge) mierzy plan na ALDER; o jego przyjęciu decyduje Epic Lead w Notes epiki (AD-20, „Czas bramki”). Budżet i limity (DW-410) są poza tym ticketem (epic-mapa-pokrycia, ticket 3.25).

## Requirements

Verify: (1) Pełna bramka na ALDER: wiersz `PASS npm-test-edge <s> s`, linia `EDGE version=<x>` zgodna z wersją w logu kroku, `GATE PASS`; czas kroku i czas całej bramki w planie. (2) Self-test bramki (5.1 i pwsh): zaślepka kroku L3 z logiem bez linii `EDGE` daje FAIL; zaślepka z jednym `skipped` w raporcie JSON daje `GATE FAIL`; zaślepka z linią `EDGE` i zielonym raportem daje PASS. (3) `RunGatesScriptTests`: skrypt nie zawiera słowa `msedge` ani `Edge` poza opisem; `Invoke-EdgeStep` nie istnieje; krok L3 jest po `npm-contracts`. (4) Test `CiWorkflowTests` zielony i pilnuje, że workflow nie dostaje nowych parametrów bramki. (5) Plik inwentarza `vitest-edge` ma wpis przypadku z ticketu 4. (6) `dotnet test --filter "Category!=Desktop"` zielone. Bieg `ci.yml` na GitHubie: `not-applicable`, powód `live checks off` (odbiór U1 i U2 jest decyzją użytkownika w epic-bramka-i-ci).

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
