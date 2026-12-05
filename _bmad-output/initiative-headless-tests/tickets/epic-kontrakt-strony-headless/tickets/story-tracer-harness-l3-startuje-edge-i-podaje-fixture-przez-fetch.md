---
id: 3
type: story
title: "Tracer: harness L3 startuje Edge i podaje fixture przez Fetch"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [2]
hitl: false
risk: high
tracker_id: "MED-75"
remote: "nimbalyst://MED-75"
tracker_status: backlog
---

# Tracer: harness L3 startuje Edge i podaje fixture przez Fetch

## Description

Trzecia część tracera, najmniej pewna (`risk: high`). Dodaje: (a) `web/vitest.edge.config.ts` (własna konfiguracja, pliki `*.edge.test.ts` po kolei, limity testu i hooka wyższe niż 5 s i 10 s) i skrypt `npm run test:edge` w `web/package.json`, który najpierw buduje bundle (`npm run build:page`); `web/vitest.config.ts` wyklucza `**/*.edge.test.ts`, więc `npm test` zostaje bez przeglądarki; (b) pomocnik harnessu (w `web/page/`, plan wybiera miejsce) startujący `msedge.exe` z flagami AD-1 bez `--kiosk`, plus `--headless=new`, na profilu w katalogu tymczasowym biegu i z `--remote-debugging-port=0`; port czyta z pliku `DevToolsActivePort` profilu; brak `msedge.exe` to błąd testu (FAIL), nie pominięcie; (c) funkcję wyboru celu `page` w `tools/cdp.mjs` (reguła DW-409: strona z adresem `about:blank` albo pierwsza `page` spoza `edge://` i `devtools://`; Edge 158 headless ma na świeżym profilu dwa cele, `edge://sync-confirmation-dialog/` i `about:blank`); (d) przed pierwszą nawigacją `Fetch.enable` ze wzorcem `*`; dokument fixture'u `browse.html` z `web/page/drivers/netflix/fixtures/` idzie przez `Fetch.fulfillRequest` pod adresem z originem z `manifest.json` drivera (`https://www.netflix.com/browse`), każde inne żądanie dostaje `Fetch.failRequest`; (e) harness wypisuje do logu linię `EDGE version=<x>` (wersja z `Browser.getVersion`); (f) sprzątanie: proces Edge i profil tymczasowy znikają po teście, także po błędzie.
Pierwszy plik `*.edge.test.ts`: dokument fixture'u jest wyświetlony pod originem serwisu, a żądanie `<img src>` na origin serwisu dostaje `failRequest` (żądanie nie wychodzi). Bez wstrzyknięcia bundla (ticket 4).
Decision (2026-12-03 (auto), Sofia): funkcja wyboru celu powstaje tu, w tracerze, bo harness jej potrzebuje od pierwszego startu. Wersja PowerShell (moduł) i poprawka przypadków `check-checks-module.ps1` to ticket 6 (DW-409); oba używają tej samej reguły, zapisanej w komentarzu nad funkcją.
Harness czeka na zdarzenie albo stan (np. `Page.loadEventFired`, `Fetch.requestPaused`, plik `DevToolsActivePort`), nie na stały czas na zegarze ściany: testy z takim czekaniem rosły 2–3 razy pod obciążeniem równoległej bramki (DW-463, retro epic-mapa-pokrycia).
Nie wstrzykuje bundla i nie wysyła komunikatów hosta (ticket 4). Nie dodaje kroku bramki (ticket 8).

## Requirements

Verify: (1) `npm run test:edge` w `web/` biegnie w headless Edge na ALDER, zielone, w `<LogDir>` albo w wyjściu jest linia `EDGE version=<x>`; Edge nie pokazuje okna ani nie bierze foregroundu (plan opisuje, jak to sprawdzono, np. brak okna najwyższego poziomu procesu). (2) Przypadek `<img src>` na origin serwisu: żądanie dostaje `failRequest` (zdarzenie `Fetch.requestPaused` zarejestrowane, żadne żądanie nie wychodzi). (3) Test jednostkowy wyboru celu (L4, `node --test`, na liście celów z dwiema stronami `edge://sync-confirmation-dialog/` i `about:blank` oraz z celem `devtools://`): wynik to `about:blank`; lista bez żadnej strony daje błąd. (4) Port 0: harness nie używa stałego portu; test pada, gdy `DevToolsActivePort` nie powstał w limicie. (5) Brak `msedge.exe` (ścieżka podmieniona w teście): test pada, nie przechodzi. (6) Po biegu żaden proces `msedge.exe` z profilu harnessu nie żyje. (7) `npm test` nie uruchamia pliku `*.edge.test.ts`; `npm run typecheck` zielone; `dotnet test --filter "Category!=Desktop"` i bramka zielone.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
