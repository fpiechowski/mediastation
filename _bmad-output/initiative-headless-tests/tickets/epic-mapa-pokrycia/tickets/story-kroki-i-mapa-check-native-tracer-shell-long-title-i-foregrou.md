---
id: 10
type: story
title: "Kroki i mapa: check-native-tracer, -shell-long-title i -foreground-report"
parent: epic-mapa-pokrycia
covers: [R1]
after: [9]
hitl: false
risk: low
tracker_id: "MED-54"
remote: "nimbalyst://MED-54"
tracker_status: backlog
---

# Kroki i mapa: check-native-tracer, -shell-long-title i -foreground-report

## Description

Protokół kroków, `Write-CaseResult` i pozycje mapy dla `tools/check-native-tracer.ps1` (kroki N1–N4 i R1–R3), `tools/check-shell-long-title.ps1` (headless Edge na zbudowanym shellu; pozycja może być `covered` testem L3/L4 dopiero po epic-kontrakt-strony-headless, teraz `live-only` albo `gap` z właścicielem) i `tools/check-foreground-report.ps1`. Zakres wspólny: komentarz nad tabelą wpisów 7–19.

## Requirements

Verify: Wspólny `verify` ticketów 7–19 dla tych trzech checków.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
