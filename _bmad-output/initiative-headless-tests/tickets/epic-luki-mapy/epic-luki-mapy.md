---
type: epic
tracker_id: "MED-21"
remote: "nimbalyst://MED-21"
tracker_status: done
title: "Luki mapy: test bez pulpitu albo wpis live-only"
parent: initiative-headless-tests
covers: [R2]
after: [epic-mapa-pokrycia, epic-kontrakt-strony-headless]
assignee: ""
refined: true
risk: medium
status: done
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
- Decision (2026-12-11 (auto), Sofia, odświeżenie po epic-kontrakt-strony-headless; maszyna ALDER; master `dd45020c`): zakres 15 luk bez zmian (`MAP covered=18 live-only=252 gap=15`; wszystkie mają `owner: epic-luki-mapy`, więc koniec epiki to `gap=0`; zdanie o 21 lukach innej epiki z 2026-12-06 jest nieaktualne). 8 ticketów, bez nowych. Nowa kolejność: 2 i 5 obok siebie (bez wspólnego pliku), potem 1, 3, 4, 6, 7, 8. Ticket 2 obejmuje wszystkie flaki zegara ściany (DW-463, DW-466, DW-470, DW-434) i idzie pierwszy; ticket 1 zostaje tracerem luk. Poprawione fakty w opisach: zaślepka zadań w `install.ps1` bez zmiany skryptu i z `LOCALAPPDATA` w folderze tymczasowym; testy linkują źródła aplikacji; pozycja `covered` może mieć `reason` o części żywej.
- Decision (2026-12-11 (auto), Sofia, wpisy DW z właścicielem tej epiki): w epice DW-455 (ticket 7), DW-463, DW-466, DW-470 i DW-434 (ticket 2). Poza epikę, właściciel `backlog` (poza Boundaries: to nie są testy luk mapy): DW-445, DW-446, DW-447, DW-471 (luki strażników L0, dziś bez przypadku), DW-464, DW-465, DW-472, DW-477 (harness L3; ta epika nie dodaje testów L3). DW-473 wymaga żywego konta: właściciel to odbiór użytkownika na UM760 (U6 retro epiki 4), nie powstaje ticket.
- Decision (2026-12-11 (auto), Sofia, czas bramki; follow-up z Notes epic-kontrakt-strony-headless): żaden ticket tej epiki nie skraca bramki. Powody: skrócenie to zmiana harnessu i bramki, poza Boundaries; epika nie planuje nowych testów L3, przed którymi follow-up miał być zrobiony; znany wariant „jeden Edge na suitę” daje około 14 s przy 44 testach (plan 4.9) z 1357 s i osłabia izolację przypadków. Zamiast tego ticket 8 zapisuje czas bramki z kroków i porównuje z 1357 s; przyrost ponad 2 min od tej wartości wymaga osobnej decyzji Epic Leada (AD-20, „Czas bramki”). DW-410 czeka na użytkownika.
- Decision (2026-12-12 (auto), Epic Lead, czas bramki): bramka na drzewie końcowym (5.8, `-Ref 5.8b`, ALDER) trwała 1208 s (suma kroków 1204,7 s), więc 6,3 s mniej niż 1211 s (to bramka dev ticketu 5.7 tej epiki, plan 5.7:183, nie koniec epiki 4) i znacznie poniżej progu 1477 s (1357 s + 2 min). Pomiaru bazowego bez `__COMPAT_LAYER` z początku epiki nie ma (1357 s z `597990ad` było ze zmienną), więc „brak przyrostu” nie jest pokazany; zostaje wniosek „1208 s poniżej progu 1477 s”. Epika nie dodała testów L3 (DOTNET 6406 passed na drzewie końcowym). Decyzja: czas bramki zostaje, bez follow-upu. Wszystkie 8 ticketów zmergowanych (5.2 `9f137a22`, 5.5 `b7730814`, 5.1 `5aaf7d5c`, 5.3 `ab2e97e3`, 5.4 `ab252f17`, 5.6 `72302135`, 5.7 `2ad2e5ce`, 5.8 `2cac4f77`); `MAP covered=33 live-only=252 gap=0`. Zasada ścieżek bez nowej bramki użyta tylko tam, gdzie `master` nie zmienił się od bazy gałęzi albo zmienił tylko pliki, których bramka nie czyta (5.2).
- Decision (2026-12-12 (auto), Sofia, retro A1/E2): 5.6 zmienił dwa pliki `src/` (`CompositionRoot.cs`, `MoonlightCli.cs`: `HostEnabledFields`, 17 linii, bez zmiany działania), co dozwolił ticket 5.6; zdanie z 2026-12-06 „epika to testy bez zmiany kodu produkcyjnego” ma ten wyjątek.
- Decision (2026-12-12 (auto), Epic Lead, Sofia, retro R1/R2): remediacja przed odbiorem użytkownika, jako tickety 5.9 (R1: pozycje M3 i install#6 sprawdzają produkt, nie kopię; D1, D2, D5) i 5.10 (R2: `InstallScriptTests` bez dotykania prawdziwych danych i zadań; D3), jeden po drugim (oba zmieniają `tools/coverage-map.json`). Tickety wzmacniają dowód pozycji, które są już `covered`; mapa zmienia się tylko w `reason` albo `tests`, a zmiana `src/` w 5.9 to szew i widoczność bez zmiany działania. Cztery wpisy retro `low` to DW-484 do DW-487 (owner `backlog`).
- Decision (2026-12-26, decyzja użytkownika; wykonanie Sofia, ran on ALDER): epika zamknięta, `status: done`. Payload: odbiór zbiorczy na UM760, `_bmad-output/releases/acceptance-0.4.0-dev.4-um760.md` (werdykt `accepted`, merge `95c9aa76`). Słowa użytkownika: „Odbiór zakończony.” Retro ma werdykt maszynowy `accepted-with-open-items`; zastępuje go odbiór użytkownika. Decyzje „(auto)” D1–D12 zostają.
