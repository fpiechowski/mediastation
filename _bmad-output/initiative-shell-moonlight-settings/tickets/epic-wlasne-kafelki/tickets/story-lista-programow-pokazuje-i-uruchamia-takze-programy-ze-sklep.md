---
id: 7
type: story
title: "Lista programów pokazuje i uruchamia także programy ze Sklepu"
parent: epic-wlasne-kafelki
covers: [E02-REQ-17]
okrs: [OKR-1]
invariants: [INV-8]
after: [6, '1.3']
refined: false
hitl: false
risk: medium
tracker_id: "MED-201"
remote: "nimbalyst://MED-201"
tracker_status: backlog
---

# Lista programów pokazuje i uruchamia także programy ze Sklepu

## Description

Program ze Sklepu jest na liście, ma kafelek i jego okno MediaStation rozpoznaje tak jak okno zwykłego programu.

## Requirements

Verify: Testy listy i WindowManagera na danych z raportu sondy kafelków.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-wlasne-kafelki/epic-wlasne-kafelki.md

## Notes

- Unknown: Czy raport tools/probe-tiles.ps1 z UM760 potwierdza, że okno programu ze Sklepu da się rozpoznać po AppUserModel.ID?
- Decision (2026-12-24 (auto), Sofia): gdy raport tego nie potwierdza, bilet jest do porzucenia, a lista pokazuje tylko programy z `exe` (AD-31).
