---
id: 5
type: story
title: "run-gates.ps1: self-testy wszystkich żywych checków w bramce"
parent: epic-bramka-i-ci
covers: [R10]
after: [4]
hitl: false
risk: medium
tracker_id: "MED-30"
remote: "nimbalyst://MED-30"
tracker_status: backlog
---

# run-gates.ps1: self-testy wszystkich żywych checków w bramce

## Description

Dodaje do `tools/run-gates.ps1` krok self-testów (R10): wywołuje `tools/run-all-check-selftests.ps1` (jedyne wejście self-testów: każdy check z `[switch]$SelfTest` w 5.1 i w 7, reguła AST, więc nowy check wchodzi sam) i `node --test` dla `tools/*.test.mjs`. Dodaje asercję DW-217: wynik `check-netflix-pause.ps1 -SelfTest` nie zawiera linii `info: title id not applicable: node is not available`; asercja czyta zapis kroku w `-LogDir`, nie uruchamia self-testu drugi raz. Krok drukuje `PASS|FAIL selftests <s> s` i wchodzi do `GATE`. `run-all-check-selftests.ps1` nie zmienia się, chyba że asercji DW-217 nie da się zrobić z jego wyniku (wtedy minimalne wyjście do pliku). Self-testy nie uruchamiają aplikacji, Edge z oknem ani konta (AD-20).
Decision (2026-12-02 (auto), Sofia): osobny ticket, bo `run-all-check-selftests.ps1` biegnie ok. 7 min (11.18) i ma własny limit czasu.

## Requirements

Verify: (1) `tools/run-gates.ps1` (pełny bieg) drukuje `PASS selftests` i `GATE PASS`; w `-LogDir` leży wynik kroku z wierszami `PASS|FAIL <check> [5.1|7]`. (2) Nowy check z `[switch]$SelfTest` (kopia na gałęzi próbnej, bez commitu) wchodzi do biegu bez edycji skryptu bramki. (3) Asercja DW-217: wynik z linią `info: title id not applicable: node is not available` daje `FAIL`; test na łańcuchu w `run-gates.ps1 -SelfTest`. (4) `node --test tools/*.test.mjs` jest krokiem lub częścią kroku, wynik w `-LogDir`. (5) `-SelfTest` bramki nie woła `run-all-check-selftests.ps1`. Punkty żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci.md
