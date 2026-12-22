---
id: 42
type: story
title: "Wczesne wyjścia `check-netflix-dpad`, `check-browserhost-e2e` i `check-native-tracer` drukują linie `STEP`"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
risk: medium
tracker_id: "MED-155"
remote: "nimbalyst://MED-155"
tracker_status: done
---

# Wczesne wyjścia `check-netflix-dpad`, `check-browserhost-e2e` i `check-native-tracer` drukują linie `STEP`

## Description

Źródło: DW-451 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`, wpis „Wczesne wyjścia bez linii `STEP` poza DW-435 i DW-440”). Ticket zamyka DW-451.

Te wyjścia kończą bieg checku bez linii `STEP`:

- `check-netflix-dpad`: brak albo błąd pliku podziału i zła mapa (`exit 1`; pole `excluded` mapy check czyta przy starcie);
- `check-browserhost-e2e`: wyjątek przed pierwszym krokiem;
- `check-native-tracer`: wyjątek na najwyższym poziomie.

AD-22 ocenia wyjście bez linii `STEP` jako `could-not-run no-step-line`, a Lead ponawia `could-not-run`. Zła mapa albo zepsuty plik to jednak błąd, który ponowienie nie naprawi. Po zmianie każde z tych wyjść drukuje jedną linię `STEP` na każdy zadeklarowany krok przez moduł checków (`tools/MediaStation.Checks.psm1`), z wynikiem według AD-22 („Powód obowiązkowy”), a kod wyjścia checku się nie zmienia.

Priorytet wysoki (P1): ta zmiana jest przed `live_run = true` (retro epic-zywy-bieg-raz-na-epike, E3). Kolejność: dowolna wobec innych ticketów backlogu; ticket 40 dodaje pierwsze pole `excluded`, które `check-netflix-dpad` czyta przy starcie, więc ten ticket zabezpiecza błąd tego odczytu. Ticket 47 zmienia te same checki i idzie po tym tickecie.

## Requirements

Verify: na bieżącej maszynie (zapisz jej nazwę w planie) self-testy trzech checków z nowymi przypadkami, czerwonymi na starej logice na asercji z nazwą przypadku (nie na błędzie składni); `pwsh -NoProfile -File tools/run-all-check-selftests.ps1`, potem `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`; liczba przypadków self-testów nie spada; `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`. Żywe punkty: `not-applicable`, powód `live checks off`.

1. **REQ-01: dpad: zły plik podziału i zła mapa dają linie `STEP`**
   **Given** `check-netflix-dpad` w self-teście z brakującym plikiem podziału, z błędnym plikiem podziału i ze złą mapą (np. złe pole `excluded`)
   **When** check kończy bieg na tym wyjściu
   **Then** check drukuje jedną linię `STEP` na każdy zadeklarowany krok, a kod wyjścia jest taki sam jak przed ticketem

2. **REQ-02: browserhost-e2e: wyjątek przed krokiem daje linie `STEP`**
   **Given** `check-browserhost-e2e` w self-teście z wyjątkiem przed pierwszym krokiem
   **When** check kończy bieg
   **Then** check drukuje jedną linię `STEP` na każdy zadeklarowany krok, a kod wyjścia jest taki sam jak przed ticketem

3. **REQ-03: native-tracer: wyjątek na najwyższym poziomie daje linie `STEP`**
   **Given** `check-native-tracer` w self-teście z wyjątkiem na najwyższym poziomie
   **When** check kończy bieg
   **Then** check drukuje jedną linię `STEP` na każdy zadeklarowany krok, a kod wyjścia jest taki sam jak przed ticketem

4. **REQ-04: Wynik linii według AD-22**
   **Given** linie z REQ-01 do REQ-03
   **When** skrypt biegu je ocenia
   **Then** każda linia jest poprawna dla modułu (`Write-StepResult`, tryb „powód obowiązkowy”); błąd mapy, błąd pliku i wyjątek checku dają `FAIL`, a nie `NOT-APPLICABLE` ani `COULD-NOT-RUN` bez powodu z listy; lista powodów modułu się nie zmienia

5. **REQ-05: Linie pochodzą z modułu**
   **Given** zmienione checki
   **When** reguły AST `check-checks-module.ps1` biegną
   **Then** linie tych wyjść drukuje funkcja modułu (`Write-UnfinishedSteps` albo jej odpowiednik), a nie nowa lokalna kopia reguły

6. **REQ-06: DW-451 jest zamknięty**
   **Given** wpis DW-451
   **When** ticket się kończy
   **Then** DW-451 ma `status: done` z datą i odnośnikiem do backlog-42; plan podaje listę wyjść (plik, miejsce, kod) przed i po

## Boundaries

- Poza ticketem: DW-431, DW-433, DW-435, DW-440 i DW-444 (właściciel: pierwszy żywy bieg pokaże, decyzja z 2026-12-11, retro E3). Gdy builder je widzi w tym samym miejscu, zapisuje to pod `Open`.
- Poza ticketem: `tools/live-run.ps1`, `tools/live-run/`, `tools/coverage-map.json`, lista powodów `$script:StepReasons`, tekst AD-22.
- Must not change: kody wyjścia checków i to, co kroki sprawdzają.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-451 (źródło); DW-431, DW-433, DW-435, DW-440, DW-444 (poza ticketem)
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-22 „Powód obowiązkowy” i pole `excluded` mapy
- retro — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia-retrospective.md, D4; _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike-retrospective.md, E3
- tool — tools/MediaStation.Checks.psm1 (`Write-StepResult`, `Write-UnfinishedSteps`), tools/check-checks-module.ps1 (reguły AST), tools/run-all-check-selftests.ps1

## Notes

- Decision: DW-451 to ticket backlogu; zmiana jest przed `live_run = true` (2026-12-22 (auto), Sofia, brief Initiative Leada initiative-headless-tests).
- Decision: kod wyjścia bez zmiany, jak w DW-435: zmiana kodu zmienia to, co check sprawdza dla człowieka; AD-22 czyta tylko linie `STEP` (2026-12-22 (auto)).
- Decision: priorytet wysoki (P1), ryzyko `medium`: zły wynik linii daje fałszywe ponowienie albo fałszywy `fail` w pierwszym żywym biegu (2026-12-22 (auto)).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-22 (auto)).
- 2026-12-22 (auto): zmergowany razem z backlog-39, 40, 42 i 44 pod jedną bramką integracyjną (`GATE PASS` na ALDER); merge na master `33361e58`.
