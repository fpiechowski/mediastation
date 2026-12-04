---
id: 3
type: story
title: "Tracer: test mapy jako ostatni wiersz tabeli kroków bramki"
parent: epic-mapa-pokrycia
covers: [R1]
after: [2]
hitl: false
risk: medium
tracker_id: "MED-47"
remote: "nimbalyst://MED-47"
tracker_status: done
---

# Tracer: test mapy jako ostatni wiersz tabeli kroków bramki

## Description

Druga połowa tracera (AD-20, AD-22). Test mapy (skrypt w `tools/`, nazwę wybiera plan) czyta `tools/coverage-map.json` i sprawdza: każda pozycja ma `status`; `live-only` i `gap` mają `reason`; `gap` ma `owner`; pole `excluded`, gdy jest, ma wpis `DW-<n>` (Done when 7: pole jest w schemacie i w teście); każdy krok z literału `$Steps` (AST) checków, które go mają, ma jedną pozycję, a każda pozycja checku ma krok w deklaracji (bijekcja). Pozycje `desktop:` i brak `$Steps` w checku dochodzą w późniejszych ticketach (20, 22); do tego czasu test sprawdza tylko checki, które `$Steps` deklarują. Skrypt bramki dostaje wiersz tabeli kroków `coverage-map` jako ostatni, z limitem, logiem, linią `PASS|FAIL`, udziałem w `GATE` i zaślepką self-testu jak inne kroki; `Invoke-MapStep` znika. Raport ma linię `MAP covered=<n> live-only=<n> gap=<n>` przed werdyktem. Testy tekstu bramki (`RunGatesScriptTests`, `RunGatesSelfTestTests`) i opis skryptu są dopasowane.
Wiersz `coverage-map` jest nowym krokiem bramki: według AD-20 („Czas bramki”) o jego czasie decyduje Epic Lead w `Notes` epiki, nie ticket.
Nie zmienia `check-release-package.ps1` ani samej mapy poza przypadkami testowymi.

## Requirements

Verify: (1) Przypadki ujemne testu na kopii mapy w folderze tymczasowym (nie na pliku repo): usunięta pozycja kroku daje FAIL z id kroku; dodana pozycja bez kroku daje FAIL z id; `gap` bez `owner`, `live-only` bez `reason` i `excluded` bez `DW-` dają FAIL. (2) Na mapie repo test jest zielony i drukuje `MAP covered=<n> live-only=<n> gap=<n>`. (3) `tools/run-gates.ps1 -SelfTest` w 5.1 i w pwsh: wiersz `coverage-map` ma przypadek zaślepki (PASS i FAIL), `Invoke-MapStep` nie istnieje, linia `MAP` stoi przed `GATE`. (4) `dotnet test --filter "Category!=Desktop"` zielone; pełna bramka `GATE PASS`. Żywe pozycje: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
