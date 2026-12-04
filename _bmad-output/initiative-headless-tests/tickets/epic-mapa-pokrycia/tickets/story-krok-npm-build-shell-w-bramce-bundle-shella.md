---
id: 23
type: story
title: "Krok npm-build-shell w bramce (bundle shella)"
parent: epic-mapa-pokrycia
after: [22]
hitl: false
risk: low
tracker_id: "MED-67"
remote: "nimbalyst://MED-67"
tracker_status: backlog
---

# Krok npm-build-shell w bramce (bundle shella)

## Description

AD-20, „Bundle shella w bramce”: Debug (`BuildWeb`) robi tylko `typecheck`, a `vite build shell` (`npm run build:shell`) biegnie dziś tylko przy wydaniu (`tools/package.ps1`), więc błąd bundla shella wychodzi dopiero w kroku Package po tagu. Ticket dodaje do tabeli kroków `tools/run-gates.ps1` wiersz `npm-build-shell` (`npm run build:shell` w `web/`, po `npm-contracts`) z tym samym limitem, logiem, linią `PASS|FAIL`, udziałem w `GATE` i zaślepką self-testu co inne kroki. Testy tekstu bramki i jej opis są dopasowane. Przyrost czasu kroku jest decyzją Epic Leada w `Notes` epiki (AD-20, „Czas bramki”); plan podaje czas kroku z jednego biegu na ALDER.
Decision (2026-12-03 (auto), Sofia): ticket stoi po wszystkich ticketach mapy, bo zmienia ten sam skrypt bramki; strażnik konfiguracji (ticket 24) jest osobnym ticketem po nim.

## Requirements

Verify: (1) `tools/run-gates.ps1 -SelfTest` w 5.1 i w pwsh: nowy wiersz ma przypadek PASS i FAIL zaślepki; `RunGatesScriptTests` pilnuje kolejności (`npm-build-shell` po `npm-contracts`). (2) Pełna bramka: wiersz `PASS npm-build-shell <s> s` w raporcie, czas w planie. (3) Przypadek ujemny: zepsuty import w kopii shella (folder tymczasowy, nie repo) daje `FAIL npm-build-shell` z 20 ostatnimi liniami logu. (4) `dotnet test --filter "Category!=Desktop"` zielone.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
