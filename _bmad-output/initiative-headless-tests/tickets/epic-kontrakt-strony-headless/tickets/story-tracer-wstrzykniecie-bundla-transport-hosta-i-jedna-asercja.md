---
id: 4
type: story
title: "Tracer: wstrzyknięcie bundla, transport hosta i jedna asercja na fixture'ze Netflixa"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [1, 3]
hitl: false
risk: high
tracker_id: "MED-76"
remote: "nimbalyst://MED-76"
tracker_status: backlog
---

# Tracer: wstrzyknięcie bundla, transport hosta i jedna asercja na fixture'ze Netflixa

## Description

Zamyka tracer: jeden fixture Netflixa przez cały harness (start Edge, `Fetch`, wstrzyknięcie, jedna asercja). Dodaje: (a) `web/page/drivers/netflix/fixtures/layout.css` (stałe rozmiary kart, rzędów, przycisków i pól; oczyszczony fixture nie ma tekstu, klas ani stylów, więc jego elementy mają w Edge szerokość 0, a driver uznaje je za niewidoczne; arkusz podaje harness przez `Fetch` i dokleja jego `<link>` do dokumentu fixture'u; `sanitize-fixture.mjs` go nie zmienia); (b) `web/page/drivers/netflix/fixtures/screens.json` z wpisami `{ file, screen, probe }` dla wszystkich 19 plików HTML w `fixtures/` (stan z 2026-12-06; cięcie z 2026-12-03 liczyło 10 i pominęło 9 plików `watch*` z ticketów 13.x): `browse`, `browse-progress-row`, `error`, `limit`, `login`, `modal`, `profiles`, `search`, `title`, `watch-audio-subtitle`, `watch`, `watch-bar`, `watch-episodes`, `watch-next-episode`, `watch-series-end`, `watch-skip-intro`, `watch-speed`, `watch-still-watching`, `watch-volume`; wartość `probe` plan ustala na podstawie `tools/netflix-dump-screens.mjs` i opisuje w planie; (c) wstrzyknięcie bundla z `npm run build:page` przez `Page.addScriptToEvaluateOnNewDocument` owiniętego jak w hoście (`BrowserLaunch.BuildInitScript`), `Runtime.addBinding` po każdej nawigacji głównej ramki; (d) komunikaty host → page przez `deliver.prefix + JSON(koperta) + deliver.suffix` z `host-literals.json` (ticket 1), bez własnej kopii wyrażenia; (e) na prośbę strony `trustedKey` harness wysyła `Input.dispatchKeyEvent` tylko z `trustedPageKeys`; (f) jedna asercja: po dostarczeniu koperty `action` driver na fixture'ze `browse` zgłasza ekran `browse` i stawia ring na widocznym elemencie (nazwa ekranu i ring, bez tytułów i liczby kart; zasada AD-19 „Przypadek L3 nie zależy od treści zrzutu”).
Pozostałe `Runtime.evaluate` harnessu służą tylko do asercji na DOM.
Nie dodaje przypadków dla pozostałych ekranów (tickety 9–11) ani kroku bramki (ticket 8).

## Requirements

Verify: (1) `npm run test:edge` zielone w headless Edge: asercja ekranu i ringu na fixture'ze `browse`; w kodzie harnessu nie ma literału wyrażenia `deliver` ani listy klawiszy (`grep` w teście L0 albo w teście harnessu). (2) Bez `layout.css` ten sam przypadek jest czerwony (element o szerokości 0): przypadek ujemny na kopii fixture'ów w folderze tymczasowym pokazuje, że arkusz jest potrzebny. (3) `screens.json` ma 19 wpisów (tyle plików HTML ma `fixtures/`), każdy plik z `fixtures/` ma wpis, każdy wpis ma plik (test; przypadki ujemne). (4) `trustedKey` z klawiszem spoza `trustedPageKeys` nie daje `Input.dispatchKeyEvent`. (5) `npm test`, `npm run typecheck` i `dotnet test --filter "Category!=Desktop"` zielone; bramka `GATE PASS`. Żywe pozycje: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
