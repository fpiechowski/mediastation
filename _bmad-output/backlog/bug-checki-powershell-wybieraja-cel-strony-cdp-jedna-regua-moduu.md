---
id: 59
type: bug
title: "Checki PowerShell wybierają cel strony CDP jedną regułą modułu"
parent: backlog
covers: []
after: ["MED-166", "MED-174", "MED-169"]
assignee: ""
refined: true
hitl: false
severity: P2
risk: medium
tracker_id: "MED-175"
remote: "nimbalyst://MED-175"
tracker_status: done
---

# Checki PowerShell wybierają cel strony CDP jedną regułą modułu

## Description

Źródło: DW-468 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`). Ticket zamyka DW-468.

Edge 158 i nowszy na świeżym profilu ma drugą stronę `edge://sync-confirmation-dialog/` (DW-409). Stary filtr (`type` równy `page`, adres bez `devtools://`) widzi wtedy dwie strony. Moduł ma już dobre reguły: `Select-CdpPageTarget` i `Select-SinglePageTarget`.

Sondy Node są zmigrowane (7.3), a `osk-overlay-probe` bierze backlog-56. Stary filtr zostaje w `Start-CheckBrowser` (moduł), w pięciu checkach browserhosta (`action`, `adopt`, `cdp-reset`, `reconnect`, `reload`), a poza listą wpisu także w `check-netflix-dpad/helpers.ps1`, `check-netflix-pause`, `-playback`, `-screens` i `check-supervise.ps1` (dwa miejsca).

Priorytet średni (P2). Kolejność: po backlog-52, backlog-54, backlog-56 (wspólne pliki).

Pliki, które ticket zmienia: `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1`, `tools/check-browserhost-action.ps1`, `tools/check-browserhost-adopt.ps1`, `tools/check-browserhost-cdp-reset.ps1`, `tools/check-browserhost-reconnect.ps1`, `tools/check-browserhost-reload.ps1`, `tools/check-netflix-dpad/helpers.ps1`, `tools/check-netflix-pause.ps1`, `tools/check-netflix-playback.ps1`, `tools/check-netflix-screens.ps1`, `tools/check-supervise.ps1`; `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wspólny).

## Reproduction

1. Weź listę CDP z `edge://sync-confirmation-dialog/` i `about:blank`.
2. Puść ją przez warunek z `Start-CheckBrowser`: liczba stron to 2, więc start kończy się wyjątkiem po 20 s.

## Cause Hypothesis

Każde miejsce ma własną kopię filtru sprzed DW-409.

## Acceptance Criteria

1. **BUG-01: Start-CheckBrowser zna okno edge://**
   **Given** lista celów z `edge://sync-confirmation-dialog/` i `about:blank`
   **When** `Start-CheckBrowser` ocenia gotowość
   **Then** przeglądarka jest gotowa na `about:blank`

2. **BUG-02: Checki używają reguły modułu**
   **Given** każde miejsce z listy opisu
   **When** check szuka strony
   **Then** woła funkcję modułu; dwie zwykłe strony dalej są błędem tam, gdzie były nim przed zmianą

3. **BUG-03: Oczekiwanie na stronę bez zmian**
   **Given** lista bez strony na początku
   **When** check czeka
   **Then** ponawia odczyt do swojego dotychczasowego limitu, a wyjątek reguły nie kończy czekania

4. **BUG-04: Reguła AST pilnuje kopii**
   **Given** wszystkie `tools/check-*.ps1`, ich pliki pomocnicze i moduł
   **When** biegnie `check-checks-module.ps1 -NoDesktop`
   **Then** własny filtr celu `page` jest czerwony, a przypadek ujemny to dowodzi

5. **BUG-05: Wpis jest zamknięty**
   **Given** wpis DW-468
   **When** ticket się kończy
   **Then** wpis ma `status: done` z datą, linię `Update` z dowodem i odnośnik do backlog-59

## Verification

Na bieżącej maszynie (zapisz jej nazwę w planie) nowe przypadki i reguła są czerwone na starej logice; plan ma spis miejsc przed i po; `pwsh -NoProfile -File tools/run-all-check-selftests.ps1`, potem `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`, oba zielone; `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`. Żywe punkty: `not-applicable`, powód `live checks off`.

## Boundaries

- Poza ticketem: własne klienty CDP w checkach (DW-404), `tools/*.mjs`, tabela `tools/fixtures/cdp-targets.json`.
- Must not change: zachowanie `Select-CdpPageTarget` i `Select-SinglePageTarget`; kroki i linie `STEP`.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-468 (źródło)
- context — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-19 „CDP w PowerShell”
- context — tools/fixtures/cdp-targets.json

## Notes

- Decision: jeden ticket na wszystkie miejsca, także spoza wpisu, bo reguła AST wymaga czystego drzewa (2026-12-23 (auto), Sofia).
- Decision: `after` 52 (`check-supervise.ps1`), 54 (przez 50 i 49: moduł i checki browserhosta) i 56 (reszta DW-468 w sondzie OSK) (2026-12-23 (auto)).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-23 (auto)).
- Decision (Backlog Lead, bieg 2): wzrost czasu bramki o ok. 194 s zostaje, bez ticketu naprawczego (2026-12-24 (auto)). Oba pomiary na ALDER, `DOTNET-SDK version=10.0.402`, Edge 159.0.4402.78, `__COMPAT_LAYER` puste. Baza: 1986,7 s sumy kroków na `605dc75c` (`-Ref backlog-run2-base3`). Koniec: 2180,9 s na `361c49ce`, czyli na drzewie merge'u `5a953485` (`-Ref backlog-59-merge`). Główne kroki: `npm-test-edge` +92 s, `check-checks-module` +63 s w obu edycjach, `selftests` +18 s. Bramka 1.6 z tego samego dnia miała 2076,5 s. Ten ticket nie zmienia kodu `web/`, a `npm-test-edge` urósł od niej o 38 s, więc część wzrostu to prawdopodobnie obciążenie maszyny (nie zmierzone osobno). Resztę dają nowe testy epiki epic-ustawienia-w-aplikacji i backlogu. Gdy następna bramka na spokojnej maszynie dalej ma ponad 2110 s, potrzebny jest ticket, który skraca bramkę.
