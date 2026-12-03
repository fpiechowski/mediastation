---
id: 14
type: story
title: "Self-test bramki biegnie w CI i ma brakujące przypadki"
parent: epic-bramka-i-ci
covers: [R10]
after: [13]
hitl: false
risk: medium
tracker_id: "MED-39"
remote: "nimbalyst://MED-39"
tracker_status: backlog
---

# Self-test bramki biegnie w CI i ma brakujące przypadki

## Description

Zamyka D1 i D2 retro (T1). Dziś żaden test automatyczny nie uruchamia `tools/run-gates.ps1 -SelfTest`: `ci.yml` woła tylko `-Ref ci`, a `CiWorkflowTests` zabrania innych przełączników; self-test biegnie tylko z ręcznego wpisu `merge_checks`, więc regresja w parsowaniu TRX albo w werdykcie przejdzie przez CI. Ticket dodaje test xUnit w `MediaStation.Core.Tests` bez cechy `Desktop`, który uruchamia `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` (wzór: `CheckInventoryTests.cs:145-180`) i wymaga wyjścia 0 oraz linii `SELFTEST PASS`. Self-test (dziś 17 przypadków) dostaje przypadki: limit czasu kroku (`Invoke-TimedChild`, `Stop-OwnTree`), brak hosta PowerShell, TRX niepoprawny jako XML, wynik TRX `Error`, `Timeout`, `Aborted`. Plan wybiera miejsce testu (nowa klasa albo `RunGatesScriptTests`) i zapisuje wybór; `-SelfTest` bramki nie woła `run-all-check-selftests.ps1` ani żywego checku (AD-20), nie uruchamia aplikacji ani Edge.
Pliki, które ticket edytuje: `tools/run-gates.ps1` (tylko przypadki `-SelfTest`, ewentualnie funkcje, które trzeba oddzielić do testu), `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` albo nowy plik w tym folderze. Nie edytuje `ci.yml`, `CiWorkflowTests.cs` ani `deferred-work.md`.
Decision (2026-12-03 (auto), Sofia): ticket po tickecie 13 (`after`), bo jego dowód (pełna bramka `GATE PASS` i pomiar czasu kroku `dotnet-test`) wymaga zielonego `master`. Wybór między testem xUnit a osobnym krokiem bramki zostaje planowi (otwarte pytanie 3 retro); oba dają self-test w CI. Zmierzony przyrost czasu kroku `dotnet-test` idzie do planu jako wejście do DW-410.

## Requirements

Verify: (1) Nowy test w `MediaStation.Core.Tests` bez cechy `Desktop` zielony: uruchamia `run-gates.ps1 -SelfTest` i wymaga wyjścia 0 i `SELFTEST PASS`; wśród wykonanych w `dotnet test --filter "Category!=Desktop"`. (2) Test jest czerwony, gdy jeden przypadek self-testu jest zepsuty: kopia skryptu w pamięci albo w folderze tymczasowym z odwróconą asercją jednego przypadku daje wyjście różne od 0 i test pada (nazwa testu i komunikat w planie, nie błąd kompilacji). (3) Self-test ma nowe przypadki: limit czasu kroku, brak hosta PowerShell, TRX niepoprawny XML, wyniki `Error`, `Timeout`, `Aborted`; każdy daje `FAIL` i `GATE FAIL` (liczba przypadków w planie wobec 17 dziś). (4) `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` i to samo w Windows PowerShell 5.1: exit 0. (5) Pełna bramka kończy się `GATE PASS`; zmierzony przyrost czasu kroku `dotnet-test` w planie (DW-410). (6) `git diff --stat`: tylko pliki z opisu i plan. Punkty żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci.md
