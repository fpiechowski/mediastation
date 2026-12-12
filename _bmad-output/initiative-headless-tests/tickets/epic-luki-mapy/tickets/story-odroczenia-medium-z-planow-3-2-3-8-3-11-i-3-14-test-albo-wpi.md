---
id: 7
type: story
title: "Odroczenia medium z planów 3.2, 3.8, 3.11 i 3.14: test albo wpis DW (DW-455)"
parent: epic-luki-mapy
covers: [R2]
after: [6]
hitl: false
risk: low
tracker_id: "MED-100"
remote: "nimbalyst://MED-100"
tracker_status: in-progress
---

# Odroczenia medium z planów 3.2, 3.8, 3.11 i 3.14: test albo wpis DW (DW-455)

## Description

Zamyka DW-455. Dla każdego z czterech odroczeń `medium` z planów epic-mapa-pokrycia (3.2: brak przypadków FAIL kroków 4-6 `check-release-package`, `-Pids`, `-Since`; 3.8: dwie ścieżki bez testu; 3.11: żywe okablowanie sprawdzone tylko skryptem AST spoza repo; 3.14: okablowanie bez testu) ticket decyduje: test bez pulpitu (i pozycja mapy, gdy jej dotyczy) albo wpis DW z powodem i właścicielem. Odrzucenie testu ma powód w planie i w `deferred-work.md`; samo odroczenie bez wpisu jest błędem (to było źródło DW-455). Front matter `deferred` planów 3.2, 3.8, 3.11, 3.14 nie jest zmieniany (plany ukończonych ticketów).
Pliki: self-testy i checki z czterech planów, testy w `tests/`, `tools/coverage-map.json`, `deferred-work.md`.
Decision (2026-12-06 (auto), Sofia): ticket po ticketach 1-6, bo część odroczeń (3.8) dotyczy checków browserhosta, których nowe testy mogą już je pokryć; ticket najpierw to sprawdza.

## Requirements

Verify: (1) Plan ma tabelę: odroczenie, decyzja (test: nazwa albo DW: numer), powód. (2) Każdy nowy test zielony w bramce; każdy nowy wpis DW ma numer (następny po najwyższym `DW-<n>` na HEAD), `origin`, `location`, `severity`, `owner`. (3) DW-455 dostaje `status: closed` z odnośnikiem do wyniku. (4) Wspólny `verify` ticketów 1 i 3-6 dla zmienionych pozycji mapy.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/epic-luki-mapy.md
