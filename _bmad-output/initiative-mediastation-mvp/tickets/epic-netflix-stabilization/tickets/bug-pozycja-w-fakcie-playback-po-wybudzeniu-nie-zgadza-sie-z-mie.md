---
id: 5
type: bug
title: "Pozycja w fakcie `playback` po wybudzeniu nie zgadza się z miejscem odcinka na ekranie"
parent: epic-netflix-stabilization
covers: [R3]
after: [4]
refined: true
hitl: false
risk: medium
severity: P2
---

# Pozycja w fakcie `playback` po wybudzeniu nie zgadza się z miejscem odcinka na ekranie

## Description

Po uśpieniu i wybudzeniu odcinek wznowił się w tym samym miejscu, ale fakt `playback` podał pozycję o ok. 12,7 min dalej niż przed uśpieniem. `position` i `duration` decydują pod AD-12, czy odcinek liczy się jako obejrzany, więc zła pozycja może dać przedwczesną kartę do oceny. Pozycja w fakcie ma odpowiadać temu, co gra.

## Reproduction

1. UM760, build z `8a33bf6`, Netflix gra odcinek serialu.
2. Home (pauza), uśpienie, wybudzenie pilotem, OK na kafelku, OK.
3. Actual (odbiór epiki 7, S26–S27, 2026-11-08): `pagePlayback paused` z `position` 461,7 s o 21:40:50Z, po wybudzeniu `pagePlayback playing` z `position` 1225,1 s o 21:42:36Z; użytkownik: odcinek ruszył w tym samym miejscu. Między nimi drugi cykl wybudzenia (21:40:38Z, `renewSession renewing`, `pauseResolved sessionPending`).
4. Expected: pierwsza pozycja po wznowieniu bliska ostatniej pozycji przed uśpieniem.

## Cause Hypothesis

Fakt czyta `currentTime` innego `<video>` albo innego odcinka niż ten na ekranie: po wybudzeniu w dokumencie może stać drugi element wideo (np. podgląd albo następny odcinek ładowany w tle), a obserwator bierze pierwszy (por. DW-100, DW-101). Możliwe też, że 461,7 s było pozycją sprzed wcześniejszego przewinięcia. Odczyt logu S26–S27 i przebieg z syntetycznym wybudzeniem to rozstrzygną.

## Acceptance Criteria

1. **Pozycja po wznowieniu to pozycja odtwarzanego wideo**
   **Given** odcinek wstrzymany przed uśpieniem
   **When** po wybudzeniu OK wznawia odtwarzanie
   **Then** pierwszy fakt `playing` ma `position` odtwarzanego `<video>`, w odległości najwyżej 15 s od ostatniego faktu `paused`, gdy odtwarzacz nie przewinął
2. **Kilka elementów wideo nie myli faktu**
   **Given** dokument `/watch` z więcej niż jednym `<video>`
   **When** strona wysyła `playback`
   **Then** `position` i `duration` pochodzą z elementu, który gra albo jest pokazany, a nie z pierwszego w drzewie
3. **Tests cover the condition found and fixed**
   **Given** the test suite
   **When** it runs
   **Then** a test that fails on the defect and passes on the fix covers the reproduction, and one covers each related case the fix touched
4. **Or: no change is needed, with proof**
   **Given** the S26–S27 log and a new run with a synthetic wake
   **When** they are read against the picture
   **Then** the logged position matches what played (np. odcinek przewinął się przed uśpieniem), recorded in Notes — this supersedes 1–3

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/epic-netflix-stabilization.md, Requirements R3
- acceptance — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md, „Wyniki: przebieg 2”, S26, S27
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-100, DW-101
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-7, AD-12
