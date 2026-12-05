---
id: 6
type: story
title: "DW-409: jedna funkcja wyboru celu w module i poprawka 7 przypadków Edge (port 0)"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [3]
hitl: false
risk: medium
tracker_id: "MED-78"
remote: "nimbalyst://MED-78"
tracker_status: backlog
---

# DW-409: jedna funkcja wyboru celu w module i poprawka 7 przypadków Edge (port 0)

## Description

Pierwsza połowa powrotu 7 przypadków Edge headless do bramki (AD-19, AD-20, ADR `tools/adr-gate-nodesktop-skips-headless-edge-cases.md`; Decision 2026-12-03 w Notes epiki: ticket stoi przed krokiem L3 w tabeli bramki). Dodaje do `tools/MediaStation.Checks.psm1` jedną funkcję wyboru celu `page` (ta sama reguła co funkcja z `tools/cdp.mjs` z ticketu 3: strona z adresem `about:blank` albo pierwsza `page` spoza `edge://` i `devtools://`) i w `tools/check-checks-module.ps1` używa jej w przypadkach `fetch-interceptor-live-*` zamiast filtra `type -eq 'page' -and -not url.StartsWith('devtools://')` (dziś `$livePages` w bloku `fetch-interceptor-live`, linia ~1641; `$livePort = 9228` i sprawdzenie „port zajęty” przy ~1622–1626). Te przypadki biorą `--remote-debugging-port=0` i plik `DevToolsActivePort` zamiast stałego portu 9228; sprawdzenie „port zajęty” znika, bo port 0 go nie ma. Skrypty z listy DW-404, które mają ten sam filtr, zostają: przechodzą na funkcję przy własnej zmianie (wiersz Deferred „15 plików”).
Po tym tickecie siedem przypadków (`fetch-interceptor-live-holds-its-origin`, `-lets-another-origin-through`, `-holds-file`, `-stopped`, `-body-file-answers`, `fetch-interceptor-body-file-is-an-optional-parameter`, `fetch-interceptor-live-cleanup`) jest zielonych w headless Edge 158, ale bramka dalej je pomija (lista odroczona `$deferredEdgeCases` z epic-mapa-pokrycia, ticket 3.21, jest na master; ticket 7 ją opróżnia). Ticket dodaje do `check-checks-module.ps1` sposób uruchomienia tylko tych siedmiu przypadków bez przypadków pulpitu (okno, zrzut ekranu; parametr albo inna nazwa wybrana w planie), bo bez niego nie da się ich sprawdzić, nie uruchamiając pulpitu.
Nie usuwa listy odroczonej i nie zmienia raportu bramki (ticket 7).

## Requirements

Verify: (1) Funkcja wyboru celu w module, przypadki w self-teście modułu (5.1 i pwsh): lista z `edge://sync-confirmation-dialog/` i `about:blank` daje `about:blank`; lista z `devtools://` pomija ten cel; lista bez strony daje błąd. (2) Sposób uruchomienia samych 7 przypadków Edge na ALDER (Edge 158 headless, `--headless=new`, profil tymczasowy, bez konta i bez foregroundu): wszystkie 7 `ok`, w 5.1 i w pwsh; linii `SKIP fetch-interceptor-live: …` nie ma. Przypadków pulpitu ten bieg nie uruchamia. (3) `grep -n "9228" tools/check-checks-module.ps1` trafia tylko w przypadki, które nie dotyczą Edge headless (parametry przeglądarki kontroli), nie w `fetch-interceptor-live-*`. (4) Bramka dalej zielona; lista odroczona i linie `SKIP … deferred DW-409` bez zmian. Przypadki pulpitu: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
