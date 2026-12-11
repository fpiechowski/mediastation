---
id: 4
type: story
title: "Mapa pokrycia: pole run jako lista wywołań (schemat i test mapy)"
parent: epic-zywy-bieg-raz-na-epike
covers: [R5]
after: []
hitl: false
risk: medium
tracker_id: "MED-114"
remote: "nimbalyst://MED-114"
tracker_status: backlog
---

# Mapa pokrycia: pole run jako lista wywołań (schemat i test mapy)

## Description

Praca (2), część schematu; AD-22 („Pole `run`”, „Jeden bieg na wywołanie”); DW-449. Pole `run` pozycji mapy może być tekstem (dziś) albo niepustą listą tekstów (pozycja kroku wspólnego dla kilku wywołań; wynik pozycji to najgorszy z nich). W `tools/coverage-map.schema.md` i w teście mapy (`tools/test-coverage-map.ps1`): lista nie jest pusta, elementy są tekstami bez duplikatów, każdy element ma tę samą postać co dziś pojedyncze `run` (zaczyna się od `tools/<check>.ps1` dla pozycji `<check>#<krok>`, potem koniec tekstu albo spacja). `run` zostaje wymagane przy `live-only` i `gap`. Schemat podnosi wersję tylko jeśli stary czytnik nie czyta nowej postaci; builder rozstrzyga, czy `schemaVersion` rośnie, i zapisuje powód (czytelnicy: PowerShell 5.1, Node i C#). Wszyscy czytelnicy `run` w repo (grep w planie) przyjmują oba kształty. Ten wpis nie zmienia pozycji mapy: robi to wpis 5.
Pliki: `tools/coverage-map.schema.md`, `tools/test-coverage-map.ps1`, czytelnicy `run` (grep), testy mapy.
Recheck przy epic 5: epic 5 zmienia pozycje w `tools/coverage-map.json` (nie schemat); nie dotykaj pozycji poza kopią testową.

## Requirements

Verify: (1) Przypadki testu mapy na kopii mapy: `run` jako lista z dwoma poprawnymi wywołaniami przechodzi; lista pusta, lista z duplikatem, element nie-tekst i element z innego checku niż pozycja dają `FAIL`. (2) Dotychczasowa mapa przechodzi bez zmian (`MAP` bez zmiany liczb). (3) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
