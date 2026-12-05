---
id: 18
type: story
title: "L3: długi tytuł kafla w zbudowanym Shellu (check-shell-long-title)"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [17]
hitl: false
risk: high
tracker_id: "MED-104"
remote: "nimbalyst://MED-104"
tracker_status: backlog
---

# L3: długi tytuł kafla w zbudowanym Shellu (check-shell-long-title)

## Description

Pozycja mapy `check-shell-long-title#all` (owner: ta epika): żaden test nie mierzy układu zbudowanego Shella w przeglądarce (jedna linia, wielokropek, wysokość kafla, początek i koniec w linii); `Tile.test.tsx` czyta tylko reguły w `tokens.css`. Ticket mierzy to w headless Edge: harness podaje zbudowany Shell (`web/shell`, wynik `npm run build:shell`; plan znajduje katalog wyjściowy) przez `Fetch.fulfillRequest` pod adresem pomocniczym (ta sama zasada co dla fixture'ów: reszta idzie do `failRequest`), ustawia rozmiar okna jak ekran produktu (`Emulation.setDeviceMetricsOverride`) i mierzy kafel z długim tytułem tak, jak mierzy to `tools/check-shell-long-title.ps1` (plan podaje listę pomiarów z tego skryptu). Brak katalogu Shella to FAIL z podpowiedzią `npm run build:shell`; w bramce krok `npm-build-shell` biegnie przed `npm-test-edge`, więc dodatkowego budowania nie ma (plan sprawdza i podaje czas). Plik `*.edge.test.ts` Shella leży tam, gdzie plan go umieści; `web/vitest.config.ts` wyklucza `**/*.edge.test.ts` w obu miejscach, a `web/vitest.edge.config.ts` obejmuje oba.
Ticket nie zmienia Shella. AD-19 nie opisuje L3 na zbudowanym Shellu (tylko na stronach serwisów); ticket wpisuje to do planu jako brakujące stwierdzenie AD (Winston), bez zmiany architektury. Gdyby plan wykazał, że Shella nie da się zmierzyć bez hosta (transport, stan podawany przez host), ticket kończy się decyzją `(auto)` w Notes epiki i pozycja trafia do ticketu 14 jako `live-only` z powodem; to nie jest porażka ticketu.
Mapę zmienia tylko ticket 14.

## Requirements

Verify: (1) `npm run test:edge` zielone: kafel z długim tytułem ma jedną linię, wielokropek i wysokość kafla jak w pomiarach `check-shell-long-title.ps1`; liczby i listę pomiarów podaje plan. (2) Przypadek ujemny: kopia `tokens.css` bez reguły wielokropka w folderze tymczasowym daje czerwony przypadek (pomiar jest potrzebny). (3) `web/shell` nieobecny daje FAIL z podpowiedzią. (4) `npm test` nie uruchamia nowego pliku; `npm run typecheck`, `dotnet test --filter "Category!=Desktop"` zielone; bramka `GATE PASS`, `vitest-edge` z `skipped=0`. Żywy check `tools/check-shell-long-title.ps1`: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
