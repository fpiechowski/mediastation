---
id: 57
type: story
title: "Czerwony test L3 nazywa etap nawigacji i przyczynę zamknięcia CDP"
parent: backlog
covers: []
after: ["MED-169"]
assignee: ""
refined: true
hitl: false
risk: low
tracker_id: "MED-173"
remote: "nimbalyst://MED-173"
tracker_status: in-progress
---

# Czerwony test L3 nazywa etap nawigacji i przyczynę zamknięcia CDP

## Description

Źródło: DW-492, DW-566 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`). Ticket zamyka DW-492, DW-566.

Dwie rzadkie czerwienie testów L3 nie mają przyczyny w logu:

- DW-492: `cdp timeout: Page.navigate` na runnerze CI. Część z artefaktem jest zrobiona w backlog-37: `ci.yml` i `release.yml` zapisują logi bramki. Komunikat dalej nie nazywa etapu.
- DW-566: `cdp closed` w bramce backlog-47. Osobno ten sam test przeszedł 9 z 9 razy.

Bez przyczyny nie da się wybrać poprawki. Ten ticket daje diagnozę: następna czerwień sama mówi, na którym etapie stanęła i czy proces Edge żył.

Priorytet średni (P2). Kolejność: po backlog-56 (wspólne pliki).

Pliki, które ticket zmienia: `web/page/edge/harness.ts`, `tools/cdp.mjs`, `tools/cdp.test.mjs`, testy harnessu w web/page/edge/; `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wspólny).

## Requirements

Verify: na bieżącej maszynie (zapisz jej nazwę w planie) nowe testy komunikatów są czerwone na starej logice; w `web/` po `npm run contracts` i `npm run build:shell` zielone `npm test` i `npm run test:edge`; `node --test tools/cdp.test.mjs` zielony; `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`. Żywe punkty: `not-applicable`, powód `live checks off`.

1. **REQ-01: Etap nawigacji w błędzie**
   **Given** stand-in, który zatrzymuje nawigację kolejno: przed `Fetch.requestPaused` dokumentu, przed odpowiedzią na `Fetch.fulfillRequest` i przed commitem
   **When** mija limit `Page.navigate`
   **Then** błąd nazywa etap, inny dla każdego z trzech przypadków, i czas od startu

2. **REQ-02: Przyczyna zamknięcia w błędzie**
   **Given** gniazdo CDP zamknięte przy końcu procesu Edge oraz przy żywym procesie
   **When** oczekujące wywołanie kończy się błędem
   **Then** błąd dalej zaczyna się od `cdp closed` i podaje kod zamknięcia gniazda oraz stan procesu Edge (kod wyjścia albo „żyje”)

3. **REQ-03: Wersja Edge w diagnozie**
   **Given** czerwony test L3
   **When** log bramki go pokazuje
   **Then** komunikat ma pid i wersję Edge tego testu, bez adresów i treści strony

4. **REQ-04: Bez ukrywania czerwieni**
   **Given** zmiana ticketu
   **When** review czyta różnicę
   **Then** nie ma ponawiania testu ani nawigacji, a limity czasu są bez zmian

5. **REQ-05: Wpisy są zamknięte**
   **Given** wpisy DW-492, DW-566
   **When** ticket się kończy
   **Then** każdy z nich ma `status: done` z datą, linię `Update` z dowodem i odnośnik do backlog-57

## Boundaries

- Poza ticketem: naprawa samej przyczyny, workflow CI, wybór wersji Edge.
- Must not change: zielone testy L3 i ich czas; format błędów, którego używają sondy.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-492, DW-566 (źródło)
- context — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-19
- context — _bmad-output/backlog/bug-testy-l3-edge-login-html-sa-czerwone-na-runnerze-ci-plan.md (Design Notes, „Przyczyna 2”)

## Notes

- Decision: DW-492 i DW-566 kończy diagnoza; nowa czerwień z nazwaną przyczyną dostaje nowy wpis DW (2026-12-23 (auto), Sofia).
- Decision: ponawianie jest zabronione, jak w backlog-36; propozycja ponowienia z DW-566 odpada (2026-12-23 (auto)).
- Decision: `after` 56: wspólne `harness.ts` i `cdp.mjs` (2026-12-23 (auto)).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-23 (auto)).
