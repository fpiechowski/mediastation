---
id: 2
type: story
title: "Klient account-read: lista dozwolonych poleceń CDP (DW-469, AD-19)"
parent: epic-nocna-sonda-dryfu
covers: [R6]
after: []
hitl: false
risk: high
tracker_id: "MED-137"
remote: "nimbalyst://MED-137"
tracker_status: in-progress
---

# Klient account-read: lista dozwolonych poleceń CDP (DW-469, AD-19)

## Description

AD-19 (aktualizacja 2026-12-11, W4); DW-469; C1. Dziś `account-read` w `tools/cdp.mjs` (`#check`, ~l. 258-272) blokuje tylko `Input.*`, `Page.disable`, `Target.createTarget` i `Page.navigate` spoza listy adresów; `Runtime.evaluate`, `Runtime.callFunctionOn`, `Page.reload` i `Page.navigateToHistoryEntry` przechodzą, a `fetch()` z `Runtime.evaluate` nie nawiguje, więc naruszenia nie widać. Zmiana: lista dozwolonych poleceń zamiast listy zakazów. Seed z AD-19: `Page.enable`, `Page.navigate` (na adresy z listy ścieżek), `Page.captureScreenshot`, `DOM.getDocument`, `DOM.getOuterHTML`, `DOMSnapshot.captureSnapshot`, `Browser.getVersion`, `Browser.close`. Polecenie spoza listy rzuca błąd przed wysłaniem (jak dziś `Input.*`), także z `sessionId`. `Page.reload`, `Page.navigateToHistoryEntry`, `Runtime.*` i `Fetch.*` są poza listą. Wykrycie nawigacji po fakcie (`#installGuard`, `Browser.close`) zostaje jako druga linia. `account-manual` i `fixture` nie zmieniają się. Brama (`Page.enable` przed resztą) zostaje. Decyzja (auto): lista jest stałą w `cdp.mjs`, a nie opcją wywołania, więc sonda i pomiar nie mogą jej poszerzyć; ścieżkę strony urządzeń dla pomiaru dodaje wpis 9 przez `allowedPaths` (AD-23), nie przez polecenie. Zmiana listy poleceń poza seedem to zmiana AD-19 (Open w handoffie). Przechwytywanie (wpis 5) czyta stronę przez `DOM.getOuterHTML` i czeka na nią przez `Page.loadEventFired`/ponowny odczyt, bez `Runtime.evaluate`; gdyby builder wpisu 5 uznał, że potrzebuje czegoś spoza listy (np. `DOM.querySelector`), zgłasza to Winstonowi, nie poszerza listy sam. Test L4 (`tools/cdp.test.mjs`, fałszywy serwer CDP): każde polecenie z listy przechodzi po bramie; każde spoza listy, w tym cztery z DW-469, jest odrzucone przed gniazdem. DW-469 po tym wpisie: `status` zamknięty z wynikiem (część architektury była zamknięta 2026-12-11).
Pliki: `tools/cdp.mjs`, `tools/cdp.d.mts`, `tools/cdp.test.mjs`, `deferred-work.md` (DW-469).
Recheck przy epic 5: brak; sprawdź, czy ticket 5.x nie zmienia `cdp.mjs` (czytaj `master`).

## Requirements

Verify: (1) Tabela przypadków w `cdp.test.mjs`: każde z ośmiu poleceń seedu przechodzi (po `Page.enable` i z adresem z listy przy `Page.navigate`); `Runtime.evaluate`, `Runtime.callFunctionOn`, `Page.reload`, `Page.navigateToHistoryEntry`, `Fetch.enable`, `Input.dispatchMouseEvent` i `Target.setAutoAttach` są odrzucone przed wysłaniem (liczba ramek na fałszywym serwerze się nie zmienia). (2) Przypadek ujemny: lista usunięta z `#check` (powrót do listy zakazów) czerwieni test `Runtime.evaluate`. (3) `Page.navigate` poza `allowedPaths` jest dalej odrzucone; `account-manual` i `fixture` zachowują dotychczasowe testy bez zmiany. (4) DW-469 `status` zamknięty z wynikiem. (5) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/epic-nocna-sonda-dryfu.md
