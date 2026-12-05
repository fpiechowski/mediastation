---
id: 1
type: story
title: "Literały transportu hosta w npm run contracts"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: []
hitl: false
risk: medium
tracker_id: "MED-73"
remote: "nimbalyst://MED-73"
tracker_status: in-progress
---

# Literały transportu hosta w npm run contracts

## Description

Pierwsza część tracera (AD-19, „Wstrzyknięcie i transport jak w hoście”). Harness L3 nie ma własnej kopii wyrażenia transportu ani listy zaufanych klawiszy. `npm run contracts` eksportuje je do `web/contracts/host/host-literals.json` (poza git, jak schematy AD-16): `deliver.prefix`, `deliver.suffix` i `trustedPageKeys` (część strony listy `BrowserHost.TrustedKeys.cs`, bez `OskKeys`). Eksport to test w kategorii `SchemaExport` w `tests/MediaStation.Core.Tests` albo `MediaStation.App.Tests`, bo `BrowserHost.Transport.cs` i `BrowserHost.TrustedKeys.cs` są w `MediaStation.App` (plan wybiera projekt i opisuje, jak literały wychodzą z klasy `internal`). Dziś wyrażenie `deliver` jest zlepione w kodzie hosta; ticket wyciąga prefiks i sufiks do stałych, z których korzystają host i eksport, bez zmiany wartości wysyłanego tekstu.
Nowy test L1: host daje `prefix + Serialize(koperta) + suffix` dla każdego rodzaju koperty z `DeliverActionAsync` (action, back, pause, prepareClose, osk). Typy dla `web/` (plik `.d.ts` albo typ z generatora) są w `web/contracts/`.
Nie zmienia listy flag hosta (AD-1), listy zaufanych klawiszy ani protokołu AD-7. Nie dodaje harnessu (ticket 3).

## Requirements

Verify: (1) `npm run contracts` w `web/` zapisuje `web/contracts/host/host-literals.json` z polami `deliver.prefix`, `deliver.suffix` i `trustedPageKeys`; `git status` nie pokazuje tego pliku (poza git). (2) Test L1: zmiana prefiksu w kodzie hosta bez zmiany eksportu nie jest możliwa (jedna stała) i test pada, gdy host wysyła tekst inny niż `prefix + Serialize(koperta) + suffix`; przypadek ujemny na kopii stałej w teście. (3) `trustedPageKeys` nie zawiera kluczy `OskKeys` (przypadek). (4) `dotnet test --filter "Category!=Desktop"` zielone, `npm run typecheck` i `npm test` zielone; bramka `GATE PASS`. Pozycje żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
