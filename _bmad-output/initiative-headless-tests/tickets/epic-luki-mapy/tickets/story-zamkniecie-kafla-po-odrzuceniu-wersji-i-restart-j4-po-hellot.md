---
id: 3
type: story
title: "Zamknięcie kafla po odrzuceniu wersji i restart J4 po helloTimeout (bez Edge)"
parent: epic-luki-mapy
covers: [R2]
after: [1]
hitl: false
risk: medium
tracker_id: "MED-96"
remote: "nimbalyst://MED-96"
tracker_status: in-progress
---

# Zamknięcie kafla po odrzuceniu wersji i restart J4 po helloTimeout (bez Edge)

## Description

Zamyka luki `check-browserhost-restart#P3` i `check-browserhost-reload#3` testami `BrowserHostTests` na transporcie fałszywym albo loopback z ticketu 1: (a) `CloseApp` kafla w stanie `Failed` po odrzuceniu wersji (porzucone `prepareClose`, powód `version`); (b) restart J4 po `cdpLost` z `helloTimeout` ze ścieżką `prepareClose` (`closeResolved` i `pagePrepareCloseDropped` z powodem `noChannel`). Brak procesu profilu po zamknięciu wymaga prawdziwego Edge: ta część jest `live-only` z powodem AD-18 (zasób, którego CI i headless nie mają), jeśli pozycja ją obejmuje; reszta jest `covered`.
Pliki: `tests/MediaStation.Core.Tests/BrowserHostTests.Restart.cs` i `.DocumentReload.cs` (albo nowy plik częściowy), `tools/coverage-map.json`.

## Requirements

Verify: (1) Dwa nowe testy zielone, każdy czerwony na starej logice (zmiana ręczna w planie albo przypadek ujemny asercji). (2) Wspólny `verify` ticketów 1 i 3-6.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/epic-luki-mapy.md
