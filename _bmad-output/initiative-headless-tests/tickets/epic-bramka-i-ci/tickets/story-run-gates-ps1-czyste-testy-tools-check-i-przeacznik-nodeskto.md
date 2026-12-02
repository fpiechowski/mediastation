---
id: 6
type: story
title: "run-gates.ps1: czyste testy tools/check-* i przełącznik -NoDesktop"
parent: epic-bramka-i-ci
covers: [R8, R10]
after: [4]
hitl: false
risk: medium
tracker_id: "MED-31"
remote: "nimbalyst://MED-31"
tracker_status: backlog
---

# run-gates.ps1: czyste testy tools/check-* i przełącznik -NoDesktop

## Description

Dodaje do `tools/run-gates.ps1` krok czystych testów `tools/check-*` bez części żywej, z listy w skrypcie, każdy w 5.1 i w 7: `check-checks-module.ps1`, `check-run-entries.ps1`, `check-dpad-verdict.ps1`, `check-watch-keys-prompt.ps1`, `check-dpad-title-steps.ps1`, `check-dpad-login-step.ps1`, `check-log-append.ps1`. `check-checks-module.ps1` dostaje przełącznik `-NoDesktop` (pomija przypadki okna WinForms i zrzutu ekranu); bramka zawsze go przekazuje i dolicza pominięte przypadki do `desktopExcluded` (w linii `DOTNET …` albo w osobnej linii `CHECKS … desktopExcluded=<n>`; plan wybiera i zapisuje). Bez `-NoDesktop` check zachowuje się jak dziś (biegnie w L5).
Test L4 w `MediaStation.Core.Tests`: każdy `tools/check-*.ps1` (bez podfolderów) jest dokładnie jednym z dwóch: ma `[switch]$SelfTest` (AST) albo stoi na liście czystych testów w `tools/run-gates.ps1`; check w obu miejscach albo w żadnym daje porażkę z nazwą pliku. Żywe checki bez self-testu idą na jawną trzecią listę `LiveOnly` w tym samym teście, z komentarzem; ticket buduje ją z `grep`, a nie z domysłu, i zapisuje w planie.
Decision (2026-12-02 (auto), Sofia): lista `LiveOnly` jest ceną dokładnego inwentarza; jej pokrycie należy do epic-mapa-pokrycia, więc ticket ją tylko nazywa.

## Requirements

Verify: (1) `tools/run-gates.ps1` (pełny bieg) drukuje `PASS` dla każdego z siedmiu czystych testów w 5.1 i w 7 oraz `GATE PASS`; `desktopExcluded` uwzględnia przypadki pulpitu `check-checks-module.ps1`. (2) `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` exit 0 i nie otwiera okna (czytanie skryptu; bez Edge z oknem). (3) Test L4 zielony; na łańcuchach: nowy `tools/check-x.ps1` bez self-testu i bez wpisu na liście daje porażkę z nazwą pliku. (4) Lista `LiveOnly` w planie z poleceniem, z którego powstała. Punkty żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci.md
