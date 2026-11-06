---
id: 11
type: story
title: "Refactor sweep"
parent: epic-osk
after: [1, 2, 3, 4, 5, 6, 7, 8, 9, 10]
hitl: false
risk: medium
---

# Refactor sweep

## Description

Cleanup po wpisach 1–10, wyłącznie z odroczonych pozycji i findings review, z zamkniętą listą ID ustaloną na początku pracy; do listy wchodzą też odroczenia remediacji epic-netflix-dpad: DW-137, DW-138, DW-139, DW-141 i DW-143 (retro tamtej epiki, A14). Do listy należy też decyzja o wspólnym helperze pompy w tle (DW-25), gdy wpis 7 dał trzecią pompę. Scope wypchnięty z innej story staje się nowym wpisem.

## Requirements

Verify: Każda pozycja listy ma dowód wykonania albo uzasadnienie odrzucenia; `dotnet test`, `dotnet build` i `npm test` przechodzą bez zmiany zachowania, a `tools/check-osk-netflix.ps1` kończy się kodem 0 na bieżącej maszynie albo ma nie dotyczy z powodem.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md
- epic-osk/epic-osk.md, Notes
- epic-netflix-dpad/epic-netflix-dpad-retrospective.md, A14
- deferred-work.md, wpisy z `source_spec` tej epiki oraz DW-137, DW-138, DW-139, DW-141, DW-143
