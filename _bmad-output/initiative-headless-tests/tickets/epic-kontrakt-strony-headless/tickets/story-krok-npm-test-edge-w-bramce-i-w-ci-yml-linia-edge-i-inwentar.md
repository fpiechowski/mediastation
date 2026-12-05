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

Done when 1 i 5. Dodaje do tabeli kroków `tools/run-gates.ps1` wiersz `npm-test-edge`: `npm run test:edge` w `web/`, z tym samym szablonem raportu co `npm-test` (`--reporter=default --reporter=json "--outputFile.json={vitestreport}"`). Miejsce w tabeli: po `npm-test`, przed `selftests` i `coverage-map`, bo test mapy jest ostatnim krokiem bramki i czyta inwentarz `vitest-edge.jsonl`. Krok ma ten sam limit, log, linię `PASS|FAIL`, udział w `GATE` i zaślepkę self-testu co inne kroki. Ticket 3.6 już dał mapę `$vitestStepRunners` z `'npm-test-edge' = 'vitest-edge'` i `vitest-edge` w `$runnerOrder`; po dodaniu kroku mają się pojawić plik `<LogDir>\inventory\vitest-edge.jsonl` (`-LogDir` należy do bramki, 3.1) i linia `RUNNER vitest-edge passed=… failed=… skipped=…` po linii `vitest`. `Invoke-EdgeStep` (pusta funkcja, jej wywołanie i komentarz „L3 dodaje tu `npm run test:edge`”) znika razem z miejscem (to część (b) DW-454). Raport bramki ma linię `EDGE version=<x>`, którą skrypt przepisuje z logu kroku (linię wypisuje harness z ticketu 3); skrypt sam nie nazywa Edge (`RunGatesScriptTests`). Brak linii `EDGE` w logu przy zielonym kroku to FAIL kroku (strażnik, który nic nie znajduje, pada). Test `vitest-edge` o statusie `skipped`, `pending` albo `todo` to FAIL kroku (każdy `SKIP` L3 to FAIL, Done when 5; krok `npm-test` ma już tę regułę). `.github/workflows/ci.yml`: krok „Show the Edge version” zostaje (brak `msedge.exe` daje czerwony job), a jego komentarz „The gate has no Edge step yet” jest poprawiony; bramka loguje wersję Edge, z którą biegł L3. `ci.yml` nadal przekazuje tylko `-Ref`.
Testy, które dziś zakładają stan sprzed L3 (`tests/MediaStation.Core.Tests/RunGatesScriptTests.cs`): test `Invoke-EdgeStep` (jedna funkcja i jedno wywołanie przed linią DOTNET) i test „krok `npm-test-edge` nie istnieje” (jego komunikat sam każe go zmienić); w self-teście bramki zaślepka `all-pass` ma `Absent = inventory\vitest-edge.jsonl` i `Not = RUNNER vitest-edge`. Ticket odwraca te asercje i dodaje przypadki self-testu dla kroku L3 (zaślepka kroku, plik inwentarza, linia `RUNNER vitest-edge`, linia `EDGE`).
Decision (2026-12-03 (auto), Sofia): ticket stoi po 7, bo bramka nie może mieć kroku L3 i niepustej listy odroczonej naraz; po 7 lista jest pusta. Przyrost czasu bramki (nowy krok, jedna konfiguracja Vitest, start Edge) mierzy plan na ALDER względem bazy z 2026-12-05: 1026 s (17,1 min) na master `ef3c2d2`, w tym `dotnet-test` 133 s. O przyjęciu przyrostu decyduje Epic Lead w Notes epiki (AD-20, „Czas bramki”). Budżet i limity (DW-410) są poza tym ticketem i poza tą epiką do decyzji użytkownika.

## Requirements

Verify: (1) Pełna bramka na ALDER: wiersz `PASS npm-test-edge <s> s`, linia `RUNNER vitest-edge passed=<n> failed=0 skipped=0`, linia `EDGE version=<x>` zgodna z wersją w logu kroku, `GATE PASS`, test mapy (`coverage-map`) nadal ostatnim krokiem; czas kroku i czas całej bramki w planie. (2) Self-test bramki (5.1 i pwsh): zaślepka kroku L3 z logiem bez linii `EDGE` daje FAIL; zaślepka z jednym `skipped` w raporcie JSON daje `GATE FAIL`; zaślepka z linią `EDGE` i zielonym raportem daje PASS i plik `inventory\vitest-edge.jsonl`. (3) `RunGatesScriptTests`: skrypt nie zawiera słowa `msedge` ani `Edge` poza opisem; `Invoke-EdgeStep` nie istnieje; krok L3 jest po `npm-test` i przed `coverage-map`; test „krok `npm-test-edge` nie istnieje” jest odwrócony. (4) Test `CiWorkflowTests` zielony i pilnuje, że workflow nie dostaje nowych parametrów bramki; komentarz „no Edge step yet” zniknął. (5) Plik inwentarza `vitest-edge` ma wpis przypadku z ticketu 4. (6) `dotnet test --filter "Category!=Desktop"` zielone. Bieg `ci.yml` na GitHubie: `not-applicable`, powód `live checks off` (odbiór U1 i U2 jest decyzją użytkownika w epic-bramka-i-ci).

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
