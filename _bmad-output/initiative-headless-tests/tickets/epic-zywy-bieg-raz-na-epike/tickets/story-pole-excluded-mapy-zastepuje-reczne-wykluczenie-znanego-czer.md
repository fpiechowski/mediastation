---
id: 7
type: story
title: "Pole excluded mapy zastępuje ręczne wykluczenie znanego czerwonego kroku (DW-439, DW-453)"
parent: epic-zywy-bieg-raz-na-epike
covers: [R5]
after: ["MED-115", "MED-118"]
hitl: false
risk: medium
tracker_id: "MED-119"
remote: "nimbalyst://MED-119"
tracker_status: backlog
---

# Pole excluded mapy zastępuje ręczne wykluczenie znanego czerwonego kroku (DW-439, DW-453)

## Description

Done when 4; AD-22 („mapa jest jedynym właścicielem wykluczenia”). (a) Skrypt biegu: pozycja z polem `excluded` (wpis `DW-<n>`) ma wynik `excluded`, nie `fail`, gdy jej krok ma `FAIL`; check nadal drukuje `PASS` albo `FAIL` w linii `STEP`. (b) Jeden czytnik reguł dla skryptu, `tools/check-netflix-dpad/verdict.ps1` (`Get-MapExclusions`, `Find-StepExclusion`) i `tools/check-dpad-verdict.ps1`: dwa czytniki AST `$Steps` (`check-dpad-verdict` czyta tylko dokładny tekst `$Steps` w EndBlock, test mapy czyta też `[string[]]$Steps`, `$script:Steps`, begin i process) mają jedną regułę, a test jednego i drugiego biegnie na tej samej tabeli przypadków (jak 4.21). (c) Pola `excluded` i `needsPerson` przechodzą dziś przy każdym statusie (DW-453). Decyzja (auto): schemat i test mapy dopuszczają `excluded` i `needsPerson` tylko przy `live-only` i `gap` (nie przy `covered` ani `desktop:`), bo `excluded` przy `covered` ukryłby regresję, którą ma pokazać żywy bieg (AD-22: FAIL `covered` to FAIL biegu). AD-22 tego nie mówi wprost (patrz Open w handoffie). (d) DW-439: wykluczenie obejmuje cały krok; pole podkroku albo prefiksu problemu (DW-373) nie powstaje, bo mapa nie ma dziś żadnego `excluded`, a pole to zmiana schematu (architektura). DW-439 zostaje `open` z Update, który to mówi. Reguła w `AGENTS.md` („A live check with a known red step...”) zmienia się we wpisie 20.
Pliki: `tools/live-run.ps1` (i plik funkcji), `tools/check-netflix-dpad/verdict.ps1`, `tools/check-dpad-verdict.ps1`, `tools/test-coverage-map.ps1`, `tools/coverage-map.schema.md`, `deferred-work.md` (DW-439, DW-453).
Recheck (epic 5 scalona): mapa nie ma żadnego `excluded` na 2026-12-12; `needsPerson` ma pięć pozycji, wszystkie `live-only` (`check-browserhost-cdp-reset#3`, `check-netflix-preflight#sound`, `check-home-s10#s10-edge`, `#s10-moonlight`, `#s10-desktop`), więc reguła „tylko `live-only` i `gap`” ich nie łamie; builder potwierdza to na swoim `master` i zapisuje w planie.

## Requirements

Verify: (1) Przypadki na fałszywej mapie i fałszywych liniach: krok `FAIL` z `excluded` daje wynik `excluded`; ten sam krok bez `excluded` daje `fail`; `excluded` przy `covered` jest `FAIL` testu mapy; `needsPerson` przy `desktop:` jest `FAIL`. (2) Test jednej tabeli przypadków czerwony, gdy jeden z dwóch czytników AST zmieni regułę. (3) DW-453 zamknięty, DW-439 ma Update. (4) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
