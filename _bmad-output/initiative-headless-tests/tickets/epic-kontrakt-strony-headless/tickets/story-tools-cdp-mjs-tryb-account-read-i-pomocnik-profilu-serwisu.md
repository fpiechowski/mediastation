---
id: 12
type: story
title: "tools/cdp.mjs: tryb account-read i pomocnik profilu serwisu"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [8]
hitl: false
risk: medium
tracker_id: "MED-84"
remote: "nimbalyst://MED-84"
tracker_status: backlog
---

# tools/cdp.mjs: tryb account-read i pomocnik profilu serwisu

## Description

Done when 3 (AD-19). Dodaje do klienta tryb `account-read` (sonda dryfu, pomiar ekranów): bez `Input.*`; `Page.navigate` tylko na ścieżki z listy dozwolonej trybu; klient słucha `Page.frameNavigated` i `Page.navigatedWithinDocument` głównej ramki, adres spoza listy zamyka Edge, a wynik to `error` (to łapie też nawigację z kliknięcia i przez `location.href`). Pomocnik, który startuje Edge na kopii profilu serwisu, zwraca tylko klienta w trybie `account-read` albo `account-manual` (nigdy `fixture`); kopia profilu to kod z `tools/netflix-probe-common.mjs` (`sourceProfile`, `EXCLUDED_DIRS`), przeniesiony do wspólnego miejsca bez zmiany zachowania. Port to `--remote-debugging-port=0` i `DevToolsActivePort` (ta sama reguła wiąże sondę dryfu, pomiar ekranów i ręczny zrzut). Lista dozwolonych ścieżek jest argumentem trybu; jej wartość dla Netflixa ustala epic-nocna-sonda-dryfu.
`tools/cdp.test.mjs` dostaje przypadki trybu `account-read`: `Input.*` odrzucone, `Page.navigate` na ścieżkę spoza listy odrzucony, nawigacja przez `location.href` na adres spoza listy zamyka klienta z wynikiem `error`, adres z listy przechodzi. Pomocnik nie otwiera przeglądarki w teście (fałszywy serwer CDP).
Nie uruchamia Edge na koncie ani na kopii profilu użytkownika.

## Requirements

Verify: (1) `node --test tools/cdp.test.mjs` zielone: wszystkie przypadki trybu `account-read` (w tym nawigacja przez `location.href`, `Page.navigatedWithinDocument` i adres spoza listy). (2) Pomocnik nie zwraca klienta w trybie `fixture` (przypadek ujemny). (3) `node --test tools/*.test.mjs` zielone. (4) `dotnet test --filter "Category!=Desktop"` i bramka zielone. Start Edge na kopii profilu serwisu i konto: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
