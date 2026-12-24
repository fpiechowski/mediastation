---
id: 56
type: bug
title: "Kopia zalogowanego profilu nie zostaje w %TEMP%, a sonda OSK odmawia bez skryptu biegu"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
severity: P2
risk: medium
tracker_id: "MED-169"
remote: "nimbalyst://MED-169"
tracker_status: in-progress
---

# Kopia zalogowanego profilu nie zostaje w %TEMP%, a sonda OSK odmawia bez skryptu biegu

## Description

Źródło: DW-545, DW-516, DW-475 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`). Ticket zamyka DW-545, DW-516, DW-475.

`openServiceProfile` w `tools/cdp.mjs` robi kopię zalogowanego profilu w `%TEMP%\ms-service-profile-*`. Usuwa ją tylko `close()`. Gdy skrypt biegu zabija proces sondy, `close()` nie biegnie i kopia z ciasteczkami sesji zostaje. Nic jej potem nie usuwa (DW-545).

Dwie małe sprawy idą razem, bo dotyczą tych samych plików i tego samego profilu:

- DW-516: `tools/osk-overlay-probe/run.mjs` kopiuje profil Netflix i otwiera serwis bez odmowy `runnerRefusal` (AD-21). Ma też stary filtr celu strony (część DW-468).
- DW-475: `delete env.__COMPAT_LAYER` w `cdp.mjs` rozróżnia wielkość liter, a harness L3 ma własną kopię reguły.

Priorytet średni (P2). Kolejność: bez zależności; może biec obok innych ticketów.

Pliki, które ticket zmienia: `tools/cdp.mjs`, `tools/cdp.d.mts`, `tools/cdp.test.mjs`, `tools/osk-overlay-probe/run.mjs`, `web/page/edge/harness.ts`; `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wspólny).

## Reproduction

1. Utwórz w tymczasowym katalogu starą kopię `ms-service-profile-*` i zawołaj `openServiceProfile`: stara kopia zostaje.
2. Przeczytaj warunki wejścia `tools/osk-overlay-probe/run.mjs`: nie ma `runnerRefusal`.

## Cause Hypothesis

Sprzątanie jest tylko w `close()`; sonda OSK nie importuje `netflix-probe-common.mjs`.

## Acceptance Criteria

1. **BUG-01: Stara kopia znika**
   **Given** nieużywana kopia `ms-service-profile-*` po zabitym biegu
   **When** startuje następne `openServiceProfile`
   **Then** kopia jest usunięta przed startem Edge

2. **BUG-02: Używana kopia zostaje**
   **Given** kopia, której używa inny żywy bieg, oraz kopia w trakcie tworzenia
   **When** biegnie sprzątanie
   **Then** obie zostają bez zmian

3. **BUG-03: Sprzątanie ma wąski zakres**
   **Given** inne foldery i pliki w `%TEMP%` oraz dowiązanie o nazwie `ms-service-profile-*`
   **When** biegnie sprzątanie
   **Then** nic poza własnymi kopiami nie jest usunięte, a cel dowiązania zostaje

4. **BUG-04: Błąd sprzątania nie zatrzymuje sondy**
   **Given** kopia, której system nie pozwala usunąć
   **When** startuje `openServiceProfile`
   **Then** sonda startuje dalej, a wynik albo log nazywa liczbę kopii, które zostały, bez danych z profilu

5. **BUG-05: Sonda OSK odmawia**
   **Given** `tools/osk-overlay-probe/run.mjs` bez skryptu biegu i bez `--manual`
   **When** sonda startuje
   **Then** kończy się jako could-not-run `not-under-runner`, przed kopią profilu i przed startem Edge; test L4 to sprawdza

6. **BUG-06: Jedna reguła celu i środowiska w Node**
   **Given** sonda OSK, `cdp.mjs` i `harness.ts`
   **When** wybierają cel strony albo budują środowisko Edge
   **Then** sonda OSK używa `selectPageTarget`, a `cdp.mjs` i harness używają jednej funkcji, która usuwa `__COMPAT_LAYER` w każdej wielkości liter

7. **BUG-07: Wpisy są zamknięte**
   **Given** wpisy DW-545, DW-516, DW-475
   **When** ticket się kończy
   **Then** każdy z nich ma `status: done` z datą, linię `Update` z dowodem i odnośnik do backlog-56

## Verification

Na bieżącej maszynie (zapisz jej nazwę w planie) nowe testy Node są czerwone na starej logice i zielone po zmianie, tylko na katalogach tymczasowych i fałszywych launcherach; `node --test tools/cdp.test.mjs` zielony; `npm run test:edge` w `web/` zielony (po `npm run contracts` i `npm run build:shell`); `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`. Żywe punkty: `not-applicable`, powód `live checks off`.

## Boundaries

- Poza ticketem: kopie reguły `__COMPAT_LAYER` w PowerShell, stary filtr w checkach PowerShell (backlog-59), limity skryptu biegu, każdy bieg na koncie.
- Must not change: tryby i listy dozwolonych ścieżek `account-read` i `account-manual` (AD-19).

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-545, DW-516, DW-475 (źródło)
- context — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-19 i AD-21
- context — tools/netflix-probe-common.mjs (`runnerRefusal`)
- context — tools/service-profile.mjs, tools/drift-probe-capture.mjs (wywołujący)

## Notes

- Decision: sprzątanie przy starcie, nie obsługa sygnałów: `taskkill /F` nie daje procesowi sygnału (2026-12-23 (auto), Sofia).
- Decision: sonda OSK zostaje i dostaje odmowę, bo architektura dalej ją cytuje (2026-12-23 (auto)).
- Decision: ryzyko `medium`: zły zakres sprzątania usuwa profil w użyciu (2026-12-23 (auto)).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-23 (auto)).
