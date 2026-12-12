---
id: 8
type: story
title: "Zamknięcie epiki: mapa bez luk tej epiki, nowe testy w bramce i w ci.yml"
parent: epic-luki-mapy
covers: [R2]
after: [7]
hitl: false
risk: low
tracker_id: "MED-101"
remote: "nimbalyst://MED-101"
tracker_status: in-progress
---

# Zamknięcie epiki: mapa bez luk tej epiki, nowe testy w bramce i w ci.yml

## Description

Dowód warunku „Done when” epiki, bez nowego harnessu. Sprawdza i dopisuje, co brakuje: (a) w `tools/coverage-map.json` nie ma żadnej pozycji `status: gap` (na starcie epiki było 15 luk, wszystkie jej); (b) każda pozycja `live-only` zmieniona w tej epice ma `reason` zgodny z AD-18; (c) każdy nowy test z tej epiki jest w inwentarzu bramki jako wykonany i zaliczony i biegnie w `ci.yml` (przez bramkę; brak drugiego runnera); (d) test mapy jest zielony; (e) `deferred-work.md` ma DW-434, DW-455, DW-463, DW-466 i DW-470 zamknięte; (f) plan zapisuje czas bramki (suma i kroki z raportu `GATE PASS`) i porównuje go z 1357 s z `597990ad` (Notes epiki, „czas bramki”). Jeśli w mapie jest nowa luka z innym właścicielem (dodana po 2026-12-11), ticket wpisuje ją do planu jako wynik i nie zmienia jej po cichu. Ticket pełni też rolę przeglądu porządkowego epiki (bez osobnego „Refactor sweep”): sprząta tylko to, co plany ticketów 1-7 odroczyły jako `deferred` w tej epice.
Pliki: `tools/coverage-map.json` i pliki z odroczeń ticketów 1-7.
Decision (2026-12-06 (auto), Sofia): propozycja osobnego „Refactor sweep” odrzucona, bo epika to testy bez zmiany kodu produkcyjnego i nic do sprzątania poza odroczeniami; ten ticket je zbiera.

## Requirements

Verify: (1) Skrypt albo test mapy: liczba pozycji `gap` równa 0 (linia `MAP ... gap=0`); wynik w planie z poleceniem. (2) Lista nowych testów epiki (nazwy z planów 1-7) znaleziona w inwentarzu bramki z `passed`, `skipped` równe 0. (3) `dotnet test --filter "Category!=Desktop"` i bramka zielone; `GATE PASS` i czas bramki w planie. (4) Pozycje żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/epic-luki-mapy.md
