---
id: 8
type: story
title: "Kroki i mapa: check-browserhost-restart, -errors, -action i -reload"
parent: epic-mapa-pokrycia
covers: [R1]
after: [7]
hitl: false
risk: low
tracker_id: "MED-52"
remote: "nimbalyst://MED-52"
tracker_status: backlog
---

# Kroki i mapa: check-browserhost-restart, -errors, -action i -reload

## Description

Protokół kroków, `Write-CaseResult` i pozycje mapy dla `tools/check-browserhost-restart.ps1`, `tools/check-browserhost-errors.ps1`, `tools/check-browserhost-action.ps1` i `tools/check-browserhost-reload.ps1`. Dwa ostatnie nie mają `-SelfTest` (lista `LiveOnly`, AD-20); ich kroki pilnuje strażnik AST z ticketu 22, a pozycje mapy mają status `live-only` albo `gap` z powodem. Zakres wspólny: komentarz nad tabelą wpisów 7–19.

## Requirements

Verify: Wspólny `verify` ticketów 7–19 dla tych czterech checków. Dla checków bez `-SelfTest`: test AST (w teście mapy albo w strażniku z ticketu 22) widzi wywołanie `Write-StepResult` dla każdego kroku z `$Steps`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
