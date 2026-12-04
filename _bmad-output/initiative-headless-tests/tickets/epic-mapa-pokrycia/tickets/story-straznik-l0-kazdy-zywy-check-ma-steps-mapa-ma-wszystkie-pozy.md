---
id: 22
type: story
title: "Strażnik L0: każdy żywy check ma $Steps, mapa ma wszystkie pozycje"
parent: epic-mapa-pokrycia
covers: [R1]
after: [21]
hitl: false
risk: medium
tracker_id: "MED-66"
remote: "nimbalyst://MED-66"
tracker_status: backlog
---

# Strażnik L0: każdy żywy check ma $Steps, mapa ma wszystkie pozycje

## Description

Zamyka Done when 1, 3, 4 i 7. Strażnik L0 (AST; w teście mapy albo w teście xUnit w `tests/MediaStation.Core.Tests`, wybiera plan) sprawdza: każdy z 28 żywych `tools/check-*.ps1` (wszystkie poza 7 czystymi z tabeli bramki, z `check-checks-module` włącznie) ma literał `$Steps`, a każdy krok ma wywołanie `Write-StepResult`; `$ExcludedSteps` nie istnieje w żadnym checku; check z `-SelfTest` ma przypadek „jedna linia `STEP` na krok”. Test mapy przechodzi z trybu „tylko checki, które mają `$Steps`” na tryb ścisły: check bez `$Steps` to FAIL. Liczy `gap` (linia `MAP`); każdy `gap` ma `owner` i `reason`; wartość `gap` większa od 0 jest dozwolona do epic-luki-mapy (jej Done when 1 inicjatywy wymaga `gap=0`). Pole `excluded` z wpisem DW jest w schemacie i w teście od ticketu 3; reguła „znany czerwony krok” w `AGENTS.md` zmienia się w epic-zywy-bieg-raz-na-epike (Boundaries), więc ten ticket jej nie edytuje.
Decision (2026-12-03 (auto), Sofia): Done when 7 epiki czytam tak: pole `excluded` jest w schemacie i w teście mapy (ticket 3 i ten); tekst reguły w `AGENTS.md` zmienia epic-zywy-bieg-raz-na-epike, jak mówi nawias w Done when 7 i Boundaries.

## Requirements

Verify: (1) Przypadki ujemne na źródle w pamięci i na kopii mapy: check bez `$Steps` daje FAIL z nazwą pliku; `$ExcludedSteps` w checku daje FAIL; krok z `$Steps` bez `Write-StepResult` daje FAIL; `gap` bez właściciela daje FAIL. (2) Na repo wszystkie 28 checków przechodzi, `MAP` drukuje liczby, a lista pozycji bez statusu jest pusta. (3) `grep -rn ExcludedSteps tools` bez trafień w kodzie. (4) `dotnet test --filter "Category!=Desktop"` i bramka zielone. Plan zapisuje końcowe `MAP covered=… live-only=… gap=…` i listę `gap` z właścicielami.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
