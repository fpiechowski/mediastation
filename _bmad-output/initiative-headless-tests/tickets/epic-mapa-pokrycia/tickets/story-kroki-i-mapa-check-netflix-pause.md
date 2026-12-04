---
id: 17
type: story
title: "Kroki i mapa: check-netflix-pause"
parent: epic-mapa-pokrycia
covers: [R1]
after: [16]
hitl: false
risk: medium
tracker_id: "MED-61"
remote: "nimbalyst://MED-61"
tracker_status: backlog
---

# Kroki i mapa: check-netflix-pause

## Description

Protokół kroków, `Write-CaseResult` i pozycje mapy dla `tools/check-netflix-pause.ps1` (3060 linii, 38 miejsc z numerami kroków). Check ma krok z asercją DW-217 w kroku bramki `selftests` (brak linii `info: title id not applicable: node is not available`); zmiana formatu linii przypadków jej nie osłabia. Zakres wspólny: komentarz nad tabelą wpisów 7–19.

## Requirements

Verify: Wspólny `verify` ticketów 7–19 dla tego checku oraz asercja DW-217 nadal w kroku `selftests` (jej przypadek przechodzi w obu edycjach).

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
