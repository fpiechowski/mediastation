---
id: 40
type: story
title: "Mapa: znane czerwone kroki osk F5 i dpad 17 mają pole `excluded` z otwartym wpisem DW"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
risk: medium
tracker_id: "MED-153"
remote: "nimbalyst://MED-153"
tracker_status: done
---

# Mapa: znane czerwone kroki osk F5 i dpad 17 mają pole `excluded` z otwartym wpisem DW

## Description

Źródło: DW-503 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`, wpis „Znane czerwone kroki po 6.23 bez pola `excluded`…”). Ticket zamyka DW-503.

Ticket 6.23 zmienił `NOT-APPLICABLE busy` dwóch części na `FAIL` (AD-22: fakt biegu bez przyczyny z listy):

- część F5 `check-osk-netflix` (`-Target foreground`): bramka foreground trzyma okno „Zapisz jako” Notatnika jako `managed=false`. To zachowanie z projektu (AD-8, ticket 10.10), więc scenariusz F5 nie może przejść;
- krok 17 `check-netflix-dpad`: po wyczyszczeniu ciasteczek Netflix pokazuje bramkę profili zamiast logowania. To zachowanie serwisu (DW-113, dziś `done`).

Po `live_run = true` każdy taki bieg daje `FAIL` i ticket naprawczy, którego produkt nie może zrobić. AGENTS.md („Acceptance and verification”) wymaga, aby znany czerwony krok wykluczało tylko pole `excluded` pozycji w `tools/coverage-map.json`.

AD-22 („który wynik staje się `excluded`”, Winston, 2026-12-22 (auto), DW-522 zamknięty) pozwala na to pole na warunkach: pozycja `live-only` albo `gap`; wpis DW pola jest otwarty i nazywa przyczynę; ticket, który zamyka ten wpis, usuwa pole w tym samym commicie. Obie pozycje są dziś `live-only`.

Priorytet wysoki (P1): ta zmiana jest przed `live_run = true` (retro epic-zywy-bieg-raz-na-epike, E3). Kolejność: dowolna wobec innych ticketów backlogu. Ticket 41 i 46 też zmieniają `tools/coverage-map.json`, więc Backlog Lead nie buduje ich naraz albo scala je po kolei.

## Requirements

Verify: na bieżącej maszynie (zapisz jej nazwę w planie) `pwsh -NoProfile -File tools/test-coverage-map.ps1` zielony; `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` na prawdziwej mapie bez wywołań `bad`; ocena dwóch prawdziwych pozycji regułą `ConvertTo-LiveRunExcluded` (`tools/live-run/plan.ps1`) przez polecenie zapisane w planie, nie w repo; `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`. Żywe punkty: `not-applicable`, powód `live checks off`.

1. **REQ-01: Nowe wpisy DW nazywają przyczynę**
   **Given** `_bmad-output/initiative-mediastation-mvp/deferred-work.md`
   **When** ticket dodaje wykluczenia
   **Then** są dwa nowe wpisy DW (numer: następny po najwyższym `DW-<n>` na HEAD), każdy `status: open`, z `origin`, `location`, `severity`, `owner` i przyczyną: jeden dla F5 (AD-8, `managed=false` z projektu; co zamknie wpis: nowy scenariusz F5 albo decyzja architektury), jeden dla kroku 17 (zachowanie serwisu z DW-113; co zamknie wpis: krok 17 rozpoznaje bramkę profili)

2. **REQ-02: Pozycje mają pole `excluded`**
   **Given** `tools/coverage-map.json`
   **When** ticket zmienia mapę
   **Then** pozycja `check-osk-netflix#F5` ma `excluded` z numerem wpisu F5, a pozycja `check-netflix-dpad#17` ma `excluded` z numerem wpisu kroku 17, w formie z `tools/coverage-map.schema.md`; żadna inna pozycja nie dostaje `excluded`

3. **REQ-03: Reguła daje `excluded` tylko czystemu `FAIL`**
   **Given** reguła `ConvertTo-LiveRunExcluded` i dwie prawdziwe pozycje z REQ-02
   **When** wywołanie z `run` pozycji daje czystą linię `STEP <krok> FAIL`, linię `FAIL` z powodem, `COULD-NOT-RUN` z powodem albo `NOT-APPLICABLE` z powodem
   **Then** tylko czysta linia `FAIL` daje `excluded` z nazwą wpisu (`(excluded DW-<n>)` w dowodzie); pozostałe zostają bez zmiany; plan zapisuje polecenie i wynik dla obu pozycji

4. **REQ-04: Mapa i plan biegu są dobre**
   **Given** zmieniona mapa
   **When** biegną `tools/test-coverage-map.ps1` i `tools/live-run.ps1 -ShowPlan`
   **Then** test mapy jest zielony, a plan biegu nie ma wywołań `bad`; `check-netflix-dpad` czyta pole przy starcie (`Get-MapExclusions`) bez błędu mapy

5. **REQ-05: DW-503 jest zamknięty**
   **Given** wpis DW-503
   **When** ticket się kończy
   **Then** DW-503 ma `status: done` z datą, odnośnikiem do backlog-40 i numerami dwóch nowych wpisów

## Boundaries

- Poza ticketem: `tools/live-run.ps1` i `tools/live-run/` (bez zmian; ticket tylko czyta regułę), checki `check-osk-netflix` i `check-netflix-dpad` (scenariusz F5 i krok 17 bez zmian), tekst AD-8 i AD-22, AGENTS.md.
- Poza ticketem: węższe wykluczenie (podkrok, prefiks problemu): DW-439, DW-453.
- Poza ticketem: przełącznik `live_run` i każdy żywy bieg.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-503 (źródło), DW-522 (reguła `excluded`, zamknięty), DW-113 (krok 17, przyczyna serwisu)
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-22 „który wynik staje się `excluded`”, AD-8
- retro — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike-retrospective.md, `### Akcje dla Epic Leada`, E3
- schema — tools/coverage-map.schema.md, pole `excluded`
- source plan — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/tickets/story-powody-od-6-22-no-content-foreground-refused-i-no-build-w-mo-plan.md, `## Independent review`

## Notes

- Decision: DW-503 to ticket backlogu; epic-zywy-bieg-raz-na-epike jest zbudowana i czeka na odbiór; zmiana jest przed `live_run = true` (2026-12-22 (auto), Sofia, brief Initiative Leada initiative-headless-tests).
- Decision: oba kroki dostają `excluded`, a nie zmianę scenariusza. F5 opisuje zachowanie z projektu, więc jego nowy scenariusz to decyzja architektury; krok 17 zależy od serwisu. Nowy wpis DW każdego pola trzyma tę pracę otwartą (2026-12-22 (auto)).
- Decision: nowe wpisy DW, a nie DW-503 ani DW-113: DW-503 zamyka ten ticket, a DW-113 jest `done`; AD-22 wymaga otwartego wpisu z przyczyną (2026-12-22 (auto)).
- Decision: priorytet wysoki (P1), ryzyko `medium`: zły zakres pola ukrywa regresję w kroku albo zostawia fałszywy `fail` w pierwszym żywym biegu (2026-12-22 (auto)).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-22 (auto)).
- 2026-12-22 (auto): zmergowany razem z backlog-39, 40, 42 i 44 pod jedną bramką integracyjną (`GATE PASS` na ALDER); merge na master `33361e58`.
