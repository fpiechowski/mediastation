---
id: 15
type: story
title: "Kroki i mapa: check-netflix-preflight, -screens i -playback"
parent: epic-mapa-pokrycia
covers: [R1]
after: [14]
hitl: false
risk: medium
tracker_id: "MED-59"
remote: "nimbalyst://MED-59"
tracker_status: backlog
---

# Kroki i mapa: check-netflix-preflight, -screens i -playback

## Description

Protokół kroków, `Write-CaseResult` i pozycje mapy dla `tools/check-netflix-preflight.ps1`, `tools/check-netflix-screens.ps1` i `tools/check-netflix-playback.ps1` (ten ostatni bez `-SelfTest`, lista `LiveOnly`). Luki stron Netflixa dostają właściciela `epic-kontrakt-strony-headless` (AD-22), pozostałe `epic-luki-mapy`; krok „operator potwierdza dźwięk” ma `needsPerson`. Zakres wspólny: komentarz nad tabelą wpisów 7–19.

## Requirements

Verify: Wspólny `verify` ticketów 7–19 dla tych trzech checków.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
