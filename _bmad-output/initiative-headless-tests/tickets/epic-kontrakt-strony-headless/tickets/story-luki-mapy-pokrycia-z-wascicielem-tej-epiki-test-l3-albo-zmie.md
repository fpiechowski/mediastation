---
id: 14
type: story
title: "Luki mapy pokrycia z właścicielem tej epiki: test L3 albo zmieniony status"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [11, 13, 17, 18]
hitl: false
risk: medium
tracker_id: "MED-86"
remote: "nimbalyst://MED-86"
tracker_status: backlog
---

# Luki mapy pokrycia z właścicielem tej epiki: test L3 albo zmieniony status

## Description

Done when 6. Po epic-mapa-pokrycia istnieje `tools/coverage-map.json` (stan 2026-12-06 na master `ef3c2d2`: `gap=31`, w tym 16 pozycji z `owner` równym `epic-kontrakt-strony-headless`; pozostałe 15 ma `epic-luki-mapy`). Te 16 pozycji to: `check-shell-long-title#all`; `check-netflix-screens#1`–`#8`; `check-netflix-playback#2` i `#5`; `check-netflix-dpad#3`, `#4`, `#5`, `#7` i `#12`. Tickety 9, 10, 11, 16, 17 i 18 dopisują przypadki L3, które je pokrywają (każdy zapisuje w planie, którą pozycję zamknął), ale tylko ten ticket zmienia `tools/coverage-map.json` (jeden autor, bez konfliktów). Dla każdej z pozycji ticket robi jedno z dwóch: (a) zmienia status na `covered` z nazwami z inwentarza ostatniego biegu bramki (`vitest-edge:<ścieżka od web/>#<describe > it>`; pole `owner` znika, bo dotyczy tylko `gap`) albo (b) zmienia status na `live-only` z powodem (DRM, dźwięk, układ prawdziwego serwisu, foreground, brak hosta w Shellu) i zapisuje powód także w Notes epiki. Plan zaczyna od listy pozycji z mapy w chwili budowy i podaje ją w pierwszej sekcji; gdyby lista różniła się od powyższej, bierze listę z mapy. Gdyby była pusta, ticket kończy się wpisem „brak luk tej epiki” z datą (test mapy zielony) i nie zmienia nic poza Notes.
Nie zmienia pozycji innych właścicieli ani schematu mapy. Nie dopisuje kroków do żadnego checku.

## Requirements

Verify: (1) Przed zmianą: `grep` albo `tools/coverage-map.json` pokazuje listę pozycji z `owner = epic-kontrakt-strony-headless` (zapisana w planie). (2) Po zmianie: żadna pozycja z tym właścicielem nie ma statusu `gap`; każda `covered` ma nazwę z inwentarza, a każda `live-only` ma `reason`. (3) Test mapy w bramce zielony z linią `MAP covered=<n> live-only=<n> gap=<n>`, gdzie `gap` to tylko pozycje innych właścicieli (dziś 15 z `epic-luki-mapy`); przypadek ujemny na kopii mapy: nazwa nieistniejącego testu `vitest-edge:` daje FAIL. (4) `npm run test:edge`, `dotnet test --filter "Category!=Desktop"` i bramka zielone. Pozycje żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
