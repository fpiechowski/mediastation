---
id: 10
type: story
title: "Dowód: zepsuty test daje GATE FAIL, a CI czerwony"
parent: epic-bramka-i-ci
covers: [R7, R8]
after: [8, 9]
hitl: false
risk: low
tracker_id: "MED-35"
remote: "nimbalyst://MED-35"
tracker_status: backlog
---

# Dowód: zepsuty test daje GATE FAIL, a CI czerwony

## Description

Zamyka Done when 4: dowód, że bramka nie przepuszcza zepsutego testu. Na gałęzi próbnej (`trial/gate-fail-proof`, bez pushu, usuwana po dowodzie, nigdy nie scalana) ticket psuje celowo jeden test xUnit (fałszywa asercja) i uruchamia `tools/run-gates.ps1`: oczekiwane `FAIL dotnet`, `failed=1`, `GATE FAIL` i kod wyjścia różny od 0. Potem to samo dla `Assert.Skip` w klasie bez cechy `Desktop` (łapie strażnik L0, ticket 2) i dla checku bez wpisu (test L4, ticket 6). Wyniki trafiają do planu z nazwami czerwonych testów i komunikatami. Czerwony workflow wymaga pushu: `ci.yml` woła ten sam skrypt, a `CiWorkflowTests` (ticket 8) pilnuje wywołania, więc kod wyjścia skryptu przenosi się na status joba; czerwony bieg na GitHubie jest `not-applicable` w buildzie i zostaje użytkownikowi po scaleniu.
Po dowodzie `git status --short` nie pokazuje zmian testów, gałąź próbna jest usunięta (`git branch -D`), nic nie jest zacommitowane na gałęzi ticketu poza planem.
Decision (2026-12-02 (auto), Sofia): dowód biegnie lokalnie; to najsilniejszy dowód bez pushu i bez konta.

## Requirements

Verify: (1) Plan zawiera wynik trzech biegów na gałęzi próbnej: każdy drukuje `GATE FAIL`, `FAIL <krok>` z nazwą kroku i exit różny od 0; nazwy czerwonych testów i komunikaty asercji zapisane. (2) Bieg kontrolny na gałęzi ticketu bez zepsucia drukuje `GATE PASS`. (3) `git branch --list "trial/*"` puste po dowodzie, `git status --short` bez zmian testów. (4) Czerwony workflow na GitHubie: `not-applicable`, powód `brak pushu w buildzie`; sprawdza go użytkownik. Punkty żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci.md
