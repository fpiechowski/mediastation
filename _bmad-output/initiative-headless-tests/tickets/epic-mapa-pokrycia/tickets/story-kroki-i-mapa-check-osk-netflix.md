---
id: 18
type: story
title: "Kroki i mapa: check-osk-netflix"
parent: epic-mapa-pokrycia
covers: [R1]
after: [17]
hitl: false
risk: medium
tracker_id: "MED-62"
remote: "nimbalyst://MED-62"
tracker_status: backlog
---

# Kroki i mapa: check-osk-netflix

## Description

Protokół kroków, `Write-CaseResult` i pozycje mapy dla `tools/check-osk-netflix.ps1` (2808 linii, 18 miejsc z numerami kroków) i folderu `tools/check-osk-netflix/`. Kroki, które wstrzykują wejście albo biorą foreground, to `live-only` z powodem. Zakres wspólny: komentarz nad tabelą wpisów 7–19.

## Requirements

Verify: Wspólny `verify` ticketów 7–19 dla tego checku.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
