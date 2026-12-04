---
id: 2
type: story
title: "Tracer: schemat mapy, Write-StepResult i krok check-release-package"
parent: epic-mapa-pokrycia
covers: [R1]
after: [1]
hitl: false
risk: medium
tracker_id: "MED-46"
remote: "nimbalyst://MED-46"
tracker_status: done
---

# Tracer: schemat mapy, Write-StepResult i krok check-release-package

## Description

Pierwsza połowa tracera (AD-22): najcieńsza ścieżka od checku do mapy. Dodaje: (a) `tools/coverage-map.json` ze schematem (pola: `id`, `status`, `tests`, `reason`, `owner`, `excluded`, `needsPerson`, `run`) i opisem w nagłówku testu mapy albo w osobnym pliku schematu; (b) funkcję `Write-StepResult` w `tools/MediaStation.Checks.psm1`, która wypisuje `STEP <id> PASS|FAIL|NOT-APPLICABLE|COULD-NOT-RUN [<powód>]` i zna zamkniętą listę powodów (`no-hardware:<rodzaj>`, `limit`, `no-session`, `no-profile`, `lock`, `busy`, `locked`, `user-returned`, `needs-person`); (c) w `tools/check-release-package.ps1` deklarację `$Steps = @(...)` (kroki 1–6 z nagłówka), wywołanie `Write-StepResult` na każdy krok i przypadek self-testu: bieg na fałszywych faktach daje dokładnie jedną linię `STEP` na krok i żadnej innej; (d) jedna pozycja mapy na każdy krok tego checku (`check-release-package#<krok>`) ze statusem `covered` (z nazwą `selftest:`), `live-only` albo `gap` i z powodem.
Wybór checku (2026-12-03 (auto), Sofia): `check-release-package` jest tracerem, bo ma 6 numerowanych kroków, self-test (7 przypadków), nie ma `$ExcludedSteps` i nie dotyka aplikacji ani konta. `check-netflix-dpad` odpada: jego `$ExcludedSteps` czyta `check-dpad-verdict` z AST (ticket 16).
Nie zmienia tego, co kroki checku robią i sprawdzają (kod wyjścia, kryteria PASS). Nie dodaje testu mapy ani kroku bramki (ticket 3).

## Requirements

Verify: (1) `pwsh` i Windows PowerShell 5.1: `tools/check-release-package.ps1 -SelfTest` zielone; przypadek nowego self-testu liczy linie `STEP` i pada przy brakującej albo podwójnej linii (przypadek ujemny na fałszywych faktach). (2) `Write-StepResult` ma przypadki w self-teście modułu (`tools/check-checks-module.ps1`): każda forma linii, powód spoza listy daje błąd. (3) `tools/coverage-map.json` parsuje się w 5.1, w pwsh i w Node (`JSON.parse`); każda pozycja ma `status`, `live-only` i `gap` mają `reason`, `gap` ma `owner`. (4) `dotnet test --filter "Category!=Desktop"` i bramka zielone. Żywy bieg checku: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
