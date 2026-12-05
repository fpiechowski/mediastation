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
tracker_status: backlog
---

# Zamknięcie epiki: mapa bez luk tej epiki, nowe testy w bramce i w ci.yml

## Description

Dowód warunku „Done when” epiki, bez nowego harnessu. Sprawdza i dopisuje, co brakuje: (a) w `tools/coverage-map.json` nie ma pozycji `status: gap` z `owner: epic-luki-mapy` (pozostałe 21 luk ma właściciela `epic-kontrakt-strony-headless`; ticket ich nie rusza); (b) każda pozycja `live-only` zmieniona w tej epice ma `reason` zgodny z AD-18; (c) każdy nowy test z tej epiki jest w inwentarzu bramki jako wykonany i zaliczony i biegnie w `ci.yml` (przez bramkę; brak drugiego runnera); (d) test mapy jest zielony; (e) `deferred-work.md` ma DW-455 i DW-463 zamknięte. Jeśli jakaś luka ma właściciela epiki, której nie ma w mapie (`gap` z `owner` pustym albo innym niż w mapie), ticket wpisuje ją do planu jako wynik, nie zmienia właściciela po cichu. Ticket pełni też rolę przeglądu porządkowego epiki (bez osobnego „Refactor sweep”): sprząta tylko to, co plany ticketów 1-7 odroczyły jako `deferred` w tej epice.
Decision (2026-12-06 (auto), Sofia): propozycja osobnego „Refactor sweep” odrzucona, bo epika to testy bez zmiany kodu produkcyjnego i nic do sprzątania poza odroczeniami; ten ticket je zbiera.

## Requirements

Verify: (1) Skrypt albo test mapy: liczba pozycji `gap` z `owner: epic-luki-mapy` równa 0; wynik w planie z poleceniem. (2) Lista nowych testów epiki (nazwy z planów 1-7) znaleziona w inwentarzu bramki z `passed`, `skipped` równe 0. (3) `dotnet test --filter "Category!=Desktop"` i bramka zielone; `GATE PASS` w planie. (4) Pozycje żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/epic-luki-mapy.md
