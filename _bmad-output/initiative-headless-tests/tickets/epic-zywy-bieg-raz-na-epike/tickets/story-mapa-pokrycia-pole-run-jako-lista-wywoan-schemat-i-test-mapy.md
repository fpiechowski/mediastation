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
tracker_status: in-progress
---

# Mapa pokrycia: pole run jako lista wywołań (schemat i test mapy)

## Description

Praca (2), część schematu; AD-22 („Pole `run`”, „Jeden bieg na wywołanie”); DW-449. Pole `run` pozycji mapy może być tekstem (dziś) albo niepustą listą tekstów (pozycja kroku wspólnego dla kilku wywołań; wynik pozycji to najgorszy z nich). W `tools/coverage-map.schema.md` i w teście mapy (`tools/test-coverage-map.ps1`): lista nie jest pusta, elementy są tekstami bez duplikatów, każdy element ma tę samą postać co dziś pojedyncze `run` (zaczyna się od `tools/<check>.ps1` dla pozycji `<check>#<krok>`, potem koniec tekstu albo spacja). `run` zostaje wymagane przy `live-only` i `gap`. Schemat podnosi wersję tylko jeśli stary czytnik nie czyta nowej postaci; builder rozstrzyga, czy `schemaVersion` rośnie, i zapisuje powód (czytelnicy: PowerShell 5.1, Node i C#). Wszyscy czytelnicy `run` w repo (grep w planie) przyjmują oba kształty. Ten wpis nie zmienia pozycji mapy: robi to wpis 5. Druga praca tego wpisu (2026-12-12 (auto), AD-22 po epic 5, retro epic-luki-mapy W2): wiersz `reason` w `tools/coverage-map.schema.md` (ok. l.27) dostaje zdanie z AD-22 bez zmiany `schemaVersion`: „Optional for `covered`; there it names the live rest, the part that no L0-L4 test sees, and a `covered` item with such a reason meets R2 (gap=0).” Bramka czyta ten plik, więc builder sprawdza (grep w `tools/` i `tests/`), który test go czyta, i zapisuje to w planie.
Pliki: `tools/coverage-map.schema.md`, `tools/test-coverage-map.ps1`, czytelnicy `run` (grep), testy mapy.
Recheck (epic 5 scalona): `schemaVersion` mapy to 1, a `run` jest dziś tekstem w każdej pozycji (żadna nie ma listy). `reason` przy `covered` jest opcjonalne, a 31 z 33 pozycji `covered` je ma; AD-22 ma już zdanie o `reason` (Winston, 2026-12-12), a schemat jeszcze nie (praca wyżej). Test mapy nie czyta `reason` przy `covered`; nie dodawaj tej reguły. Nie dotykaj pozycji poza kopią testową.

## Requirements

Verify: (1) Przypadki testu mapy na kopii mapy: `run` jako lista z dwoma poprawnymi wywołaniami przechodzi; lista pusta, lista z duplikatem, element nie-tekst i element z innego checku niż pozycja dają `FAIL`. (2) Dotychczasowa mapa przechodzi bez zmian (`MAP` bez zmiany liczb). (2b) Wiersz `reason` w `coverage-map.schema.md` zawiera zdanie z AD-22 dosłownie (grep w planie); `schemaVersion` zostaje 1; plik zostaje ASCII bez BOM, a test mapy i test, który czyta schemat (jeśli jest), są zielone. (3) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
