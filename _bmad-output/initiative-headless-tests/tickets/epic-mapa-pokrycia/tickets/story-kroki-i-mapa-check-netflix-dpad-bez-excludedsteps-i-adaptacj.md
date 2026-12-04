---
id: 16
type: story
title: "Kroki i mapa: check-netflix-dpad (bez $ExcludedSteps i adaptacja check-dpad-verdict)"
parent: epic-mapa-pokrycia
covers: [R1]
after: [15]
hitl: false
risk: medium
tracker_id: "MED-60"
remote: "nimbalyst://MED-60"
tracker_status: backlog
---

# Kroki i mapa: check-netflix-dpad (bez $ExcludedSteps i adaptacja check-dpad-verdict)

## Description

Protokół kroków, `Write-CaseResult` i pozycje mapy dla `tools/check-netflix-dpad.ps1` i jego plików `tools/check-netflix-dpad/steps-*.ps1` (kroki numerowane 1–14 z podkrokami, np. `13e`; podkrok należy do kroku z deklaracji). Check ma dziś `$ExcludedSteps = @()` (linia 241) i woła `Get-DpadVerdict -Excluded`. `tools/check-dpad-verdict.ps1` (czysty check w bramce) czyta tę zmienną z AST i wymaga dokładnie jednego przypisania; zmiana tej reguły i jego przypadków należy do tego ticketu: po zmianie sprawdza, że `$ExcludedSteps` nie istnieje w skrypcie ani w plikach kroków, a wykluczenie bierze z pola `excluded` mapy. Znany czerwony krok (DW-96) dostaje `excluded` w mapie. Zakres wspólny: komentarz nad tabelą wpisów 7–19.
Decision (2026-12-03 (auto), Sofia): ticket stoi osobno, bo zmienia dwa pliki w bramce (`check-dpad-verdict` i check), a nie jeden.

## Requirements

Verify: Wspólny `verify` ticketów 7–19 dla tego checku oraz: (1) `check-dpad-verdict.ps1` w 5.1 i w pwsh zielony, jego przypadki na `$ExcludedSteps` przerobione na przypadki pola `excluded`; (2) `grep -rn ExcludedSteps tools` trafia tylko w komentarze historyczne albo wcale; (3) kody wyjścia i kryteria PASS kroków bez zmiany: lista sprawdzeń sprzed i po jest w planie.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
