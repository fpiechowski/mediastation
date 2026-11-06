---
id: 2
type: story
title: "`InputHub` i `InputPolicy` są podzielone na części tematyczne bez zmiany zachowania"
parent: epic-osk
covers: [R12]
after: []
hitl: false
risk: medium
---

# `InputHub` i `InputPolicy` są podzielone na części tematyczne bez zmiany zachowania

## Description

Otwierający refactor, DW-25 (decyzja PO 2026-10-30): przed rozszerzeniem przez tę epikę `InputHub` (935 linii) traci polling XInput i pointer z clipem do osobnych klas, a `InputPolicy` (927 linii) mapowanie pada. Te same testy pod tymi samymi nazwami, bez zmiany zachowania i logów. Nie dotyka Orchestratora.

## Requirements

Verify: `dotnet test` przechodzi z tą samą listą testów co przed zmianą (porównanie w planie), Release ma 0 ostrzeżeń, żaden z plików `InputHub*` i `InputPolicy*` nie przekracza 600 linii, a `tools/check-home-s10.ps1 -InjectHome` na bieżącej maszynie kończy się kodem 0 albo ma nie dotyczy z powodem.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md
- deferred-work.md, DW-25
- epic-input/epic-input-retrospective.md, A11
