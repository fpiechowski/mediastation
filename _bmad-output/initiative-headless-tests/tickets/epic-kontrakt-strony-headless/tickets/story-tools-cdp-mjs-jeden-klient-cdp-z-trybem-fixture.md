---
id: 2
type: story
title: "tools/cdp.mjs: jeden klient CDP z trybem fixture"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: []
hitl: false
risk: medium
tracker_id: "MED-74"
remote: "nimbalyst://MED-74"
tracker_status: in-progress
---

# tools/cdp.mjs: jeden klient CDP z trybem fixture

## Description

Druga część tracera (AD-19, „Klient CDP w Node”). Klient `Cdp` stoi dziś w `tools/netflix-probe-common.mjs` (od linii 149). Ticket przenosi go do `tools/cdp.mjs` (główny folder `tools/`, żeby `node --test` widział testy) z plikiem `tools/cdp.d.ts` obok. `netflix-probe-common.mjs`, `netflix-dump-screens.mjs` i sondy `netflix-*` importują go stamtąd i działają jak dziś (tryb `account-manual`, bez `Input.*`).
Zmiany klienta: (a) `Runtime.enable` zawsze odrzucone; (b) tryb to obowiązkowy argument, bez wartości domyślnej: brak trybu albo tryb spoza listy to błąd; (c) tryb `fixture` przyjmuje polecenia dopiero po własnym `Fetch.enable` ze wzorcem `*`, przed pierwszą nawigacją; `Input.dispatchKeyEvent` tylko z części strony listy zaufanych klawiszy (z `host-literals.json` po tickecie 1; do tego czasu lista jest argumentem klienta); (d) tryb `account-manual` zachowuje dzisiejsze reguły sond. Tryb `account-read` dochodzi w tickecie 12.
Nowy test L4 `tools/cdp.test.mjs` (`node --test`, bez przeglądarki: fałszywy serwer WebSocket): każdy z dwóch trybów, `Runtime.enable` odrzucone, brak trybu odrzucony, `Input.*` w `account-manual` odrzucone, w `fixture` przed `Fetch.enable` odrzucone.
Nie zmienia tego, co sondy robią na koncie.

## Requirements

Verify: (1) `node --test tools/cdp.test.mjs` zielone, w tym przypadki ujemne: brak trybu, `Runtime.enable`, `Input.dispatchKeyEvent` w trybie `account-manual`, polecenie w `fixture` przed `Fetch.enable`. (2) `node --test tools/*.test.mjs` zielone (istniejące testy sond po zmianie importu). (3) `grep -n "class Cdp" tools/netflix-probe-common.mjs` bez trafień; moduł eksportuje klienta z `tools/cdp.mjs`. (4) `dotnet test --filter "Category!=Desktop"` i bramka zielone. Sondy `netflix-*` na koncie: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
