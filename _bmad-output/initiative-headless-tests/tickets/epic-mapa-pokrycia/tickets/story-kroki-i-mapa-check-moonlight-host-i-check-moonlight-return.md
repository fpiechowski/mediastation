---
id: 13
type: story
title: "Kroki i mapa: check-moonlight-host i check-moonlight-return"
parent: epic-mapa-pokrycia
covers: [R1]
after: [12]
hitl: false
risk: medium
tracker_id: "MED-57"
remote: "nimbalyst://MED-57"
tracker_status: backlog
---

# Kroki i mapa: check-moonlight-host i check-moonlight-return

## Description

Protokół kroków, `Write-CaseResult` i pozycje mapy dla `tools/check-moonlight-host.ps1` (1588 linii) i `tools/check-moonlight-return.ps1` (924 linie). Kroki, które potrzebują hosta Moonlight albo wyświetlacza z HDCP, mają status `live-only` z powodem (Moonlight) i w żywym biegu dostają `NOT-APPLICABLE` z powodem `no-hardware:<rodzaj>`. Zakres wspólny: komentarz nad tabelą wpisów 7–19.

## Requirements

Verify: Wspólny `verify` ticketów 7–19 dla tych dwóch checków.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
