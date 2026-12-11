---
id: 26
type: story
title: "Dwa przypadki L3 netflix-detail są czerwone na ALDER po restarcie"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [15]
hitl: false
risk: medium
tracker_id: "MED-112"
remote: "nimbalyst://MED-112"
tracker_status: backlog
---

# Dwa przypadki L3 netflix-detail są czerwone na ALDER po restarcie

## Description

Źródło: Epic Lead, 2026-12-11, maszyna ALDER. Pilne: błąd blokuje każdą bramkę przed merge. Po restarcie ALDER o 07:30 (Windows 10.0.26300.10248 -> .10251) `npm run test:edge` na `master` 7b9e4541 daje 104 `passed` i 2 `failed`, także bez `__COMPAT_LAYER`. Przed restartem ten sam kod dał 106/106 (bramka przed merge 4.22, 07:26). Czerwone przypadki w `web/page/edge/netflix-detail.edge.test.ts`: „L3 detail: modal.html > puts the ring on the play button in the modal with no key” i „L3 detail: title.html > moves the ring from an action to the next action, down to the content and up to the actions”. Asercja: „the ring is not on a play” (play=false, action=true, inModal=true, 40×40). Dowód: `%TEMP%/mediastation-briefs/4.20m2-gate/npm-test-edge.log`.
Zakres: znaleźć przyczynę (zmiana maszyny albo ukryty wyścig lub zależność od układu w teście, harnessie, fixture albo driverze Netflix) i naprawić ją u źródła, tak aby przypadki od niej nie zależały. Asercji nie wolno osłabić ani pominąć. Gdy przyczyną jest błąd drivera, naprawić driver i powiedzieć to w planie i w handoffie.

## Requirements

Verify: (1) `npm run test:edge` na ALDER trzy razy z rzędu: co najmniej 106 `passed`, `failed=0`, `skipped=0`; `__COMPAT_LAYER` usunięte w tej samej komendzie. (2) Bramka `GATE PASS`. (3) Plan zapisuje przyczynę i jej dowód. Asercje obu przypadków nie są słabsze i żaden przypadek nie jest pominięty. Żywe pozycje: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
