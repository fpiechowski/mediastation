---
type: epic
tracker_id: "MED-21"
remote: "nimbalyst://MED-21"
tracker_status: backlog
title: "Luki mapy: test bez pulpitu albo wpis live-only"
parent: initiative-headless-tests
covers: [R2]
after: [epic-mapa-pokrycia, epic-kontrakt-strony-headless]
assignee: ""
refined: true
risk: medium
---

# Luki mapy: test bez pulpitu albo wpis live-only

## Description

Po mapie (epic-mapa-pokrycia) i harnessie (epic-kontrakt-strony-headless) zostają pozycje o statusie `gap`. Każda dostaje test bez pulpitu (L1, L2, L3) i status `covered` z nazwą testu, albo wpis `live-only` z powodem (DRM, dźwięk, Moonlight, wejście natywne), albo `needsPerson` do odbioru. Liczba i rozmiar luk wyjdą z mapy, więc Epic Lead tnie tickety po niej, najlepiej według powierzchni (Netflix, shell, host).

## Outcome

Nie ma pozycji żywych checków bez rozstrzygnięcia; sygnałem jest R2 inicjatywy.

## Done when

1. Mapa nie ma pozycji `gap` bez testu bez pulpitu ani wpisu `live-only` z powodem (R2).
2. Każdy nowy test z tej epiki jest w bramce i w `ci.yml`, a test mapy jest zielony.
3. Pozycje `live-only` mają powód zgodny z AD-18 (zasób, którego CI i headless nie mają).

## Boundaries

Testy dla luk z mapy i zmiana statusów w mapie. Nie: zmiana samych checków (ich kroki nazwała epic-mapa-pokrycia i tu zostają bez zmian), nowy harness, żywy bieg.

## References

- parent — `_bmad-output/initiative-headless-tests/initiative-headless-tests.md`, R2
- architecture — `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, AD-18, AD-22

## Notes

- Decision (2026-12-02 (auto), Sofia): zakres zależy od listy luk, której jeszcze nie ma; cięcie na tickety jest po mapie. Epika ma `refined: false`, więc Epic Lead refinuje ją przy inception.
- Decision (2026-12-03 (auto), Sofia, po aktualizacji AD-22 przez Winstona, commit 0f2e4f2): wpisy `tests` mapy używają zamkniętej listy runnerów AD-22 (`dotnet`, `vitest`, `vitest-edge`, `node`, `selftest`, `check`), a nazwa musi być w inwentarzu bramki jako wykonana i zaliczona. Nowy test luki ma więc nazwę, którą inwentarz umie odczytać (np. czysty check z linią `CASE`).
- Decision (2026-12-06 (auto), Sofia, ALDER): epika zamyka 15 luk z właścicielem `epic-luki-mapy` (21 luk `epic-kontrakt-strony-headless` zostaje poza epiką) i DW-455 oraz DW-463. Cięcie po powierzchni: 8 ticketów w jednym łańcuchu `after` (wszystkie zmieniają `tools/coverage-map.json`): 1 prawdziwy transport CDP na gnieździe loopback, 2 DW-463, 3 zamknięcie kafla i restart J4, 4 prawdziwy proces potomny, 5 `install.ps1` na małym zip, 6 nadzorca i Moonlight M3, 7 DW-455, 8 zamknięcie epiki.
- Decision (2026-12-06 (auto), Sofia): tracer bullet to ticket 1 (najgłębsza warstwa, buduje pomocnika loopback dla ticketów 3 i 4). Osobny „Refactor sweep” odrzucony: epika to testy bez zmiany kodu produkcyjnego; ticket 8 zbiera odroczenia. Luka, której żaden test bez pulpitu nie zamknie, dostaje `live-only` z powodem AD-18 w tickecie, który ją rozstrzyga, zmianą w mapie, nie po cichu.
