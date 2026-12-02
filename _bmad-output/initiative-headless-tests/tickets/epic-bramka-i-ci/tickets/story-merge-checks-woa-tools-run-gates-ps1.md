---
id: 7
type: story
title: "merge_checks woła tools/run-gates.ps1"
parent: epic-bramka-i-ci
covers: [R10]
after: [4, 5, 6]
hitl: false
risk: medium
tracker_id: "MED-32"
remote: "nimbalyst://MED-32"
tracker_status: backlog
---

# merge_checks woła tools/run-gates.ps1

## Description

Zastępuje listę kroków `merge_checks` w `_bmad/custom/fp-lead-core.toml` jednym wywołaniem `tools/run-gates.ps1` (AD-20: żadne z `merge_checks`, `ci.yml`, `release.yml` nie ma własnej listy). Zostaje reguła „każdy check biegnie raz” i zapis pełnego wyniku do `%TEMP%\mediastation-briefs\<ref>-merge-gate.log` (`*>`); przy kodzie różnym od 0 wpis każe nazwać czerwone kroki z linii `FAIL <krok>` i testy z `Failed <test>` w DW albo handoffie. Przy `live_checks = true` pełny `dotnet test` z testami `Desktop` dopisuje się osobno (testy `Desktop` biegną w żywym biegu, AD-21; do czasu epik żywego biegu zostaje dzisiejsze zachowanie). Komentarze w pliku zostają.
Przed edycją: `git status --short _bmad/custom/fp-lead-core.toml` i `git diff _bmad/custom/fp-lead-core.toml`. Na 2026-12-02 plik nie ma niezacommitowanych zmian; jeśli ma je w chwili budowy, a agent biegu ich nie stworzył, są sprawą użytkownika: ticket ich nie nadpisuje ani nie miesza z commitem i zgłasza je w handoffie (`Open`). Commit tylko po ścieżce.
Decision (2026-12-02 (auto), Sofia): ticket czeka na tickety 4–6, bo `merge_checks` ma wołać skrypt kompletny; bez nich zawężone `merge_checks` zgubiłyby dziś pokryte kroki (DW-217, `check-checks-module`).

## Requirements

Verify: (1) `python -c "import tomllib; tomllib.load(open('_bmad/custom/fp-lead-core.toml','rb'))"` ładuje plik bez błędu. (2) `grep -n "run-gates" _bmad/custom/fp-lead-core.toml` pokazuje wywołanie; żaden wpis `merge_checks` nie wymienia już osobno `dotnet test --filter`, `npm`, `run-all-check-selftests.ps1` ani pojedynczych `check-*`. (3) Wpis zachowuje zapis do pliku logu i nazwanie czerwonych kroków. (4) `git diff --stat` pokazuje tylko ten plik; wynik `git status` sprzed edycji w planie. (5) Polecenie z wpisu kończy się `GATE PASS` na tej maszynie. Punkty żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci.md
