---
id: 1
type: story
title: "Bramka jest właścicielem folderu -LogDir (DW-418)"
parent: epic-mapa-pokrycia
covers: [R1]
after: []
hitl: false
risk: medium
tracker_id: "MED-45"
remote: "nimbalyst://MED-45"
tracker_status: done
---

# Bramka jest właścicielem folderu -LogDir (DW-418)

## Description

Zamyka DW-418 i stoi przed każdym nowym plikiem inwentarza (AD-20, „Folder `-LogDir`”). Dziś `tools/run-gates.ps1` czyści tylko podfoldery `trx` i `selftests` i nie daje FAIL, gdy nie może. Po tickecie skrypt jest właścicielem całego folderu `-LogDir`: pod mutexem `Local\MediaStation.Gate` usuwa go na starcie, ale tylko folder, który ma jego plik znacznika `.gate-logdir`; potem zapisuje znacznik i tworzy folder na nowo. Folder bez znacznika, który nie jest pusty, nie jest usuwany: bieg kończy się `FAIL gate-logdir` z powodem, a żaden krok nie biegnie. To samo, gdy usunięcie się nie udaje (plik zajęty). `FAIL gate-logdir` pojawia się w raporcie i w `GATE FAIL`. Zaślepki self-testu skryptu (`-StubCase`) dostają przypadki: stary folder z plikami innego biegu jest czyszczony, folder bez znacznika nie jest ruszany, usunięcie niemożliwe daje FAIL. Testy tekstu bramki (`RunGatesScriptTests`, `RunGatesSelfTestTests`) są dopasowane. Nie dodaje plików inwentarza ani nowych kroków.
Decision (2026-12-03 (auto), Sofia): ticket jest pierwszy, bo wszystkie następne wpisują do `<LogDir>\inventory\` i liczby mają pochodzić tylko z plików tego biegu.

## Requirements

Verify: (1) `dotnet test --filter "Category!=Desktop"` zielone, w tym przypadki self-testu bramki dla folderu `-LogDir`. (2) `tools/run-gates.ps1 -SelfTest` w 5.1 i w pwsh: przypadek „stary plik z poprzedniego biegu znika”, przypadek „folder bez `.gate-logdir` zostaje nietknięty i daje `FAIL gate-logdir`”, przypadek „plik zajęty daje `FAIL gate-logdir` i żaden krok nie biegnie”. (3) Test tekstu bramki pilnuje, że skrypt nie czyści folderu bez znacznika. (4) Jedna bramka na gałęzi zielona, `GATE PASS`. Pozycje żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
