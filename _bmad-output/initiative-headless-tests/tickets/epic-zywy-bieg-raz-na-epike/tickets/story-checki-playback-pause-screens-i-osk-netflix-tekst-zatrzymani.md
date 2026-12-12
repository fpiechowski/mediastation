---
id: 3
type: story
title: "Checki playback, pause, screens i osk-netflix: tekst zatrzymania na powód przez Get-StopReason (DW-450, DW-452)"
parent: epic-zywy-bieg-raz-na-epike
covers: [R5]
after: ["MED-115"]
hitl: false
risk: medium
tracker_id: "MED-117"
remote: "nimbalyst://MED-117"
tracker_status: in-progress
---

# Checki playback, pause, screens i osk-netflix: tekst zatrzymania na powód przez Get-StopReason (DW-450, DW-452)

## Description

Praca (1), reszta checków. Tak samo jak wpis 2, dla `tools/check-netflix-playback.ps1`, `tools/check-netflix-pause.ps1`, `tools/check-netflix-screens.ps1` i `tools/check-osk-netflix.ps1` (DW-450 podaje wyjścia: playback ok. :398, pause ok. :2032, screens ok. :367, osk ok. :1498; DW-452: kopie reguły w pause, playback, screens i osk). Po tym wpisie żaden check nie ma własnej kopii reguły: dodaj do `check-checks-module.ps1` regułę AST, która tego pilnuje (np. brak funkcji lokalnej o znanych nazwach kopii i brak ręcznego `NOT-APPLICABLE` z pustym powodem w `Write-StepResult`), z przypadkiem ujemnym. Zapisz linię Update w DW-452 z tym, co zostaje (szew wyniku kroku, porządek po biegu), i zamknij DW-450 (po wpisach 2 i 3).
Pliki: cztery checki, `tools/check-checks-module.ps1`, `deferred-work.md` (Update w DW-450 i DW-452).
Recheck (epic 5 scalona): `check-checks-module.ps1` zmieniły 5.2, 5.5, 5.7 i 5.10; regułę AST dopisz obok nich. Wpis 5 tej epiki zmienia mapę pozycji `check-osk-netflix`, nie skrypt.

## Requirements

Verify: (1) Self-testy czterech checków zielone w obu edycjach, każdy z przypadkiem „stary tekst zatrzymania daje `FAIL` albo `COULD-NOT-RUN` z powodem, nie `NOT-APPLICABLE` bez powodu”. (2) Reguła AST w `check-checks-module.ps1` czerwona na kopii z dawną kopią reguły (przypadek ujemny) i zielona na `master` po wpisie. (3) DW-450 `status` zamknięty z wynikiem; DW-452 ma Update. (4) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
