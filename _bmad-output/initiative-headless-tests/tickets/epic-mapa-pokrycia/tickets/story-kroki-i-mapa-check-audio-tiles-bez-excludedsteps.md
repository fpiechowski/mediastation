---
id: 14
type: story
title: "Kroki i mapa: check-audio-tiles (bez $ExcludedSteps)"
parent: epic-mapa-pokrycia
covers: [R1]
after: [13]
hitl: false
risk: medium
tracker_id: "MED-58"
remote: "nimbalyst://MED-58"
tracker_status: backlog
---

# Kroki i mapa: check-audio-tiles (bez $ExcludedSteps)

## Description

Protokół kroków, `Write-CaseResult` i pozycje mapy dla `tools/check-audio-tiles.ps1` (1509 linii; sprawdzenia dźwięku to `live-only` z powodem „dźwięk”). Check ma dziś `$ExcludedSteps = @()` i woła `Get-VerdictProblems -Excluded $ExcludedSteps`; zmienna znika, a wywołanie dostaje pustą listę wykluczeń z mapy albo wersję bez parametru. Zakres wspólny: komentarz nad tabelą wpisów 7–19.

## Requirements

Verify: Wspólny `verify` ticketów 7–19 dla tego checku oraz: `grep -rn ExcludedSteps tools/check-audio-tiles.ps1` bez trafień.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
