---
id: 19
type: story
title: "Kroki i mapa: check-home-s10 (needsPerson)"
parent: epic-mapa-pokrycia
covers: [R1]
after: [18]
hitl: false
risk: low
tracker_id: "MED-63"
remote: "nimbalyst://MED-63"
tracker_status: backlog
---

# Kroki i mapa: check-home-s10 (needsPerson)

## Description

Protokół kroków, `Write-CaseResult` i pozycje mapy dla `tools/check-home-s10.ps1` (1806 linii). Krok Home czeka na człowieka: pozycja ma `needsPerson = true` i w żywym biegu dostaje `NOT-APPLICABLE` z powodem `needs-person`; należy do odbioru (L8). Zakres wspólny: komentarz nad tabelą wpisów 7–19.

## Requirements

Verify: Wspólny `verify` ticketów 7–19 dla tego checku oraz: test mapy akceptuje `needsPerson` tylko jako `true` i pozycja z tym polem ma status.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
