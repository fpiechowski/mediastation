---
id: 14
type: story
title: "Luki mapy pokrycia z właścicielem tej epiki: test L3 albo zmieniony status"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [11, 13]
hitl: false
risk: medium
tracker_id: "MED-86"
remote: "nimbalyst://MED-86"
tracker_status: backlog
---

# Luki mapy pokrycia z właścicielem tej epiki: test L3 albo zmieniony status

## Description

Done when 6. Po epic-mapa-pokrycia istnieje `tools/coverage-map.json`. Ticket czyta mapę i wybiera pozycje, których `owner` to `epic-kontrakt-strony-headless` (AD-22 przypisuje tej epice luki stron Netflixa; tickety 3.15 i 3.10 tej epiki mapy je wskazują, np. kroki checków `check-netflix-screens`, `check-netflix-dpad` i `check-shell-long-title`, o ile mają status `gap`). Dla każdej takiej pozycji plan wybiera jedno z dwóch: (a) dopisuje przypadek L3 albo L4 i zmienia status na `covered` z nazwą z inwentarza (`vitest-edge:<ścieżka>#<przypadek>`), albo (b) zmienia status na `live-only` z powodem (DRM, dźwięk, układ prawdziwego serwisu, foreground) i zapisuje powód także w Notes epiki. Plan zaczyna od listy pozycji z mapy i podaje ją w pierwszej sekcji; gdyby lista była pusta, ticket kończy się wpisem „brak luk tej epiki” z datą (test mapy zielony) i nie zmienia nic poza Notes.
Nie zmienia pozycji innych właścicieli ani schematu mapy. Nie dopisuje kroków do żadnego checku.

## Requirements

Verify: (1) Przed zmianą: `grep` albo `tools/coverage-map.json` pokazuje listę pozycji z `owner = epic-kontrakt-strony-headless` (zapisana w planie). (2) Po zmianie: żadna pozycja z tym właścicielem nie ma statusu `gap`; każda `covered` ma nazwę z inwentarza, a każda `live-only` ma `reason`. (3) Test mapy w bramce zielony z linią `MAP`; przypadek ujemny na kopii mapy: nazwa nieistniejącego testu `vitest-edge:` daje FAIL. (4) `npm run test:edge`, `dotnet test --filter "Category!=Desktop"` i bramka zielone. Pozycje żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
