---
id: 29
type: story
title: "Bramka: FAIL kroku przy rekordzie CASE FAIL i nagłówek zgodny z raportem"
parent: epic-mapa-pokrycia
after: [28]
hitl: false
risk: medium
tracker_id: "MED-92"
remote: "nimbalyst://MED-92"
tracker_status: backlog
---

# Bramka: FAIL kroku przy rekordzie CASE FAIL i nagłówek zgodny z raportem

## Description

Retro R1 (D1, D6). Dziś linia `CASE FAIL` nie daje porażki kroku bramki; daje ją tylko kod wyjścia. Bloki `selftests` i czystych checków (`tools/run-gates.ps1`, ok. linii 896-911 i 936-956) dają FAIL tylko za złą linię, powtórzoną linię albo pominięcie, a werdykt pomija liczby `RUNNER`. Self-test, który zgubi licznik porażek i wyjdzie z kodem 0, daje więc `RUNNER selftest failed=1` i `GATE PASS`. Ticket: krok `selftests` i krok czystego checku dają FAIL, gdy plik `cases.jsonl` tego kroku ma rekord `FAIL`, także przy kodzie wyjścia 0 (jak Vitest i node, `run-gates.ps1` ok. linii 874 i 889). Self-test bramki dostaje przypadek: zaślepka drukuje `CASE FAIL x` i wychodzi z kodem 0, a krok ma wynik FAIL. Nagłówek `run-gates.ps1` (ok. linii 9 i 102) mówi dziś „exit 0 tylko, gdy żaden test nie był pominięty” i „`skipped=0`”; ma mówić o dozwolonych pominięciach (`-NoDesktop`, DW-409), bo zielony bieg drukuje `RUNNER check ... skipped=30`. Testy tekstu bramki (`RunGatesScriptTests`, `RunGatesSelfTestTests`) są dopasowane. Nie zmienia kodów wyjścia checków ani liczby przypadków self-testu poza nowym przypadkiem.
Decision (2026-12-05 (auto), Sofia, retro R1): ticket idzie przed 3.30, bo oba zmieniają `tools/run-gates.ps1` albo jego testy i tworzą łańcuch `after`.

## Requirements

Verify: (1) Nowy przypadek self-testu bramki jest czerwony na kodzie sprzed zmiany (zaślepka z `CASE FAIL x` i kodem 0 daje dziś wynik PASS kroku; plan zapisuje nazwę przypadku i komunikat asercji) i zielony po zmianie. (2) `tools/run-gates.ps1 -SelfTest` w 5.1 i w pwsh zielone. (3) Nagłówek nie zawiera już zdania „żaden test nie był pominięty” ani `skipped=0` jako warunku i wymienia dozwolone pominięcia; test tekstu bramki pilnuje nowego brzmienia. (4) `dotnet test --filter "Category!=Desktop"` zielone; pełna bramka `GATE PASS`. Żywe pozycje: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
