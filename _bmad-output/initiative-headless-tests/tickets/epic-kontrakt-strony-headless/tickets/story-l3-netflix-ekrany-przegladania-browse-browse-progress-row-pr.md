---
id: 9
type: story
title: "L3 Netflix: ekrany przeglądania (browse, browse-progress-row, profiles, login, search)"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [8]
hitl: false
risk: medium
tracker_id: "MED-81"
remote: "nimbalyst://MED-81"
tracker_status: backlog
---

# L3 Netflix: ekrany przeglądania (browse, browse-progress-row, profiles, login, search)

## Description

Kontrakt drivera Netflixa na istniejących fixture'ach, część 1 (Done when 2 i 6; AD-19, „Przypadek L3 nie zależy od treści zrzutu”). Dla pięciu fixture'ów (`browse.html`, `browse-progress-row.html`, `profiles.html`, `login.html`, `search.html`) pliki `*.edge.test.ts` sprawdzają zachowanie, które zachodzi na każdym oczyszczonym zrzucie tego ekranu: nazwę ekranu, ring na widocznym elemencie, kierunek ruchu ringu na klawisze kierunku (przez koperty `action`) i odpowiedź na Back. Nie sprawdzają tytułów, liczby kart ani identyfikatorów jednego zrzutu (to L2). Ticket dokłada do `layout.css` reguły dla elementów tych ekranów i uzupełnia `screens.json`, jeśli któryś wpis brakuje. Przypadek dla fixture'u z `probe: true` jest wykonywany w bramce; liczba przypadków na plik jest w raporcie JSON.
Ticket zamyka te pozycje mapy (`tools/coverage-map.json`): `check-netflix-screens#1` (profiles), `#2` (browse), `#5` (search), `#8` (login: ekran `error` ok. 10 s po `pageHello`; plan wybiera sposób, który nie czeka 10 s na zegarze ściany, DW-463), `check-netflix-dpad#3`, `#4` (browse) i `#5` (browse-progress-row, ruch o tytuły z prawdziwą transycją CSS). Plan zapisuje, którą pozycję zamknął który przypadek. Mapę zmienia tylko ticket 14.
Przypadki wyprowadza plan z istniejących testów L2 tych ekranów w `web/page/drivers/netflix/*.test.ts` (te same zachowania, ale w prawdziwym układzie Edge). Plan zapisuje, których zachowań L2 nie da się powtórzyć w L3, z powodem.
Nie zmienia drivera ani fixture'ów HTML; błąd drivera odkryty przez przypadek to wpis DW albo ticket naprawczy w epice (plan decyduje, bo zmiana drivera jest poza tą epiką).

## Requirements

Verify: (1) `npm run test:edge` zielone: dla każdego z pięciu fixture'ów co najmniej przypadek nazwy ekranu, ringu na widocznym elemencie, kierunku ruchu i Back (liczby w planie z raportu JSON na plik). (2) Przypadek ujemny na kopii fixture'u (folder tymczasowy, `MS_FIXTURE_DIR`): usunięcie elementu, na którym driver stawia ring, daje czerwony przypadek ringu. (3) Żaden przypadek nie zawiera tytułu, nazwy profilu ani liczby kart z jednego zrzutu (przegląd w planie). (4) `npm test`, `npm run typecheck`, `dotnet test --filter "Category!=Desktop"` zielone; bramka `GATE PASS`, `vitest-edge` w raporcie z `skipped=0`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
