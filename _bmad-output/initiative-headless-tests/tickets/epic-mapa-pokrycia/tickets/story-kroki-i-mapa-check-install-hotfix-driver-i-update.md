---
id: 11
type: story
title: "Kroki i mapa: check-install, -hotfix-driver i -update"
parent: epic-mapa-pokrycia
covers: [R1]
after: [10]
hitl: false
risk: medium
tracker_id: "MED-55"
remote: "nimbalyst://MED-55"
tracker_status: backlog
---

# Kroki i mapa: check-install, -hotfix-driver i -update

## Description

Protokół kroków, `Write-CaseResult` i pozycje mapy dla `tools/check-install.ps1`, `tools/check-hotfix-driver.ps1` i `tools/check-update.ps1`. Każdy ma krok 0 (preflight) i kroki od 1; krok 0 z powodem `lock`, `busy` albo `no-session` to `COULD-NOT-RUN`, nie FAIL. Zakres wspólny: komentarz nad tabelą wpisów 7–19.

## Requirements

Verify: Wspólny `verify` ticketów 7–19 dla tych trzech checków. Dowód w planie: lista kroków z nagłówka każdego checku i ich nazwy w `$Steps`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
