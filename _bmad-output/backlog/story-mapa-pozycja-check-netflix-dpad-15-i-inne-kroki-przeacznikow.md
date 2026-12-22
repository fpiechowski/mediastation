---
id: 41
type: story
title: "Mapa: pozycja `check-netflix-dpad#15` i inne kroki przełączników mają `run`, które je wybiera"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
risk: medium
tracker_id: "MED-154"
remote: "nimbalyst://MED-154"
tracker_status: done
---

# Mapa: pozycja `check-netflix-dpad#15` i inne kroki przełączników mają `run`, które je wybiera

## Description

Źródło: DW-505 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`, wpis „Pozycja `check-netflix-dpad#15` ma `run` bez `-EpisodePrompts`…”). Ticket zamyka DW-505.

Krok 15 `check-netflix-dpad.ps1` biegnie tylko z `-EpisodePrompts` (każdy bieg przesuwa pozycję odtwarzania o ok. 22 s). Bez tego przełącznika check drukuje `STEP 15 NOT-APPLICABLE not-selected`. Pozycja `check-netflix-dpad#15` ma `run` `tools/check-netflix-dpad.ps1` bez przełącznika. Według AD-22 („Krok trybu, który nie biegnie”) skrypt biegu ocenia ją jako `fail not-selected` (błąd mapy, bez ponowienia). Pierwszy żywy bieg z `live_run = true` da więc czerwoną pozycję.

Ten sam typ ryzyka mają inne przełączniki z listy AD-22: `-SkipShellTop` i `-Targets` w `check-home-s10`, `-Phases` w `check-browserhost-e2e`, `-NetflixStandIn` i `-MoonlightStandIn` w `check-audio-tiles`. Ticket sprawdza każdą pozycję tych kroków, poprawia mapę i dodaje strażnika, który pada na pozycji, której `run` nie wybiera jej kroku.

Priorytet wysoki (P1): ta zmiana jest przed `live_run = true` (retro epic-zywy-bieg-raz-na-epike, E3). Kolejność: dowolna wobec innych ticketów backlogu. Ticket 40 i 46 też zmieniają `tools/coverage-map.json`, więc Backlog Lead nie buduje ich naraz albo scala je po kolei.

## Requirements

Verify: na bieżącej maszynie (zapisz jej nazwę w planie) nowy strażnik jest czerwony na starej mapie na asercji z nazwą pozycji `check-netflix-dpad#15` (nie na błędzie składni) i zielony po zmianie; `pwsh -NoProfile -File tools/test-coverage-map.ps1` zielony; `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` na prawdziwej mapie bez wywołań `bad`; `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`. Żywe punkty: `not-applicable`, powód `live checks off`.

1. **REQ-01: Krok 15 dpad ma `run`, które go wybiera**
   **Given** pozycja `check-netflix-dpad#15` w `tools/coverage-map.json`
   **When** skrypt biegu buduje plan wywołań z mapy
   **Then** pozycja ma wywołanie z `-EpisodePrompts` (z `-IntroEpisodeId`, gdy check go wymaga) albo `needsPerson: true`, według decyzji w Notes; jej wynik w biegu nie może być `fail not-selected`

2. **REQ-02: Tabela przełączników**
   **Given** lista przełączników AD-22 („Krok trybu, który nie biegnie”): `-EpisodePrompts`, `-SkipShellTop`, `-Targets`, `-Phases`, `-NetflixStandIn`, `-MoonlightStandIn`
   **When** builder czyta checki i mapę
   **Then** plan ma tabelę: przełącznik, check, kroki albo części, które od niego zależą, pozycje mapy, ich `run`, decyzja (bez zmiany, nowe `run`, `needsPerson`) i powód

3. **REQ-03: Każda pozycja przełącznika jest wybrana**
   **Given** tabela z REQ-02
   **When** ticket zmienia mapę
   **Then** żadna pozycja `live-only` albo `gap` nie ma `run`, w którym jej krok albo część daje `not-selected`

4. **REQ-04: Strażnik mapy**
   **Given** reguła, która wie, które kroki zależą od których przełączników (lista w strażniku, z odnośnikiem do AD-22)
   **When** pozycja takiego kroku ma `run` bez jego przełącznika i nie ma `needsPerson: true`
   **Then** strażnik daje czerwień z nazwą pozycji i przełącznika; na starej mapie czerwień ma co najmniej pozycja `check-netflix-dpad#15`; strażnik biegnie w bramce

5. **REQ-05: Plan biegu jest dobry**
   **Given** zmieniona mapa
   **When** biegnie `tools/live-run.ps1 -ShowPlan`
   **Then** plan nie ma wywołań `bad`, ma wywołanie, które wybiera krok 15 (albo `needs-person` dla niego), a każdy check dalej biegnie najwyżej raz na wywołanie (AD-22, „Jeden bieg na wywołanie”); plan zapisuje linie `PLAN` przed i po

6. **REQ-06: DW-505 jest zamknięty**
   **Given** wpis DW-505
   **When** ticket się kończy
   **Then** DW-505 ma `status: done` z datą, odnośnikiem do backlog-41 i decyzją dla kroku 15

## Boundaries

- Poza ticketem: `tools/live-run.ps1` i `tools/live-run/` (bez zmian; ticket tylko czyta plan wywołań przez `-ShowPlan`), kroki i parametry checków (co krok sprawdza zostaje), tekst AD-22.
- Poza ticketem: przełącznik `live_run` i każdy żywy bieg. Ticket nie uruchamia checku z `-EpisodePrompts`.
- Must not change: reguła „Jeden bieg na wywołanie” i ocena `not-selected` w skrypcie biegu.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-505 (źródło)
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-22 „Krok trybu, który nie biegnie”, „Jeden bieg na wywołanie”
- retro — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike-retrospective.md, `### Akcje dla Epic Leada`, E3
- source plan — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/tickets/story-skrypt-biegu-plan-wywoan-run-i-ocena-pozycji-z-linii-step-je-plan.md, I/O Matrix, wiersz „Krok 15 dpad bez `-EpisodePrompts`”
- schema — tools/coverage-map.schema.md, pola `run` i `needsPerson`
- check — tools/check-netflix-dpad.ps1, pomoc `-EpisodePrompts` i `-IntroEpisodeId`
- tool — tools/test-coverage-map.ps1 (miejsce strażnika do decyzji buildera), tools/live-run.ps1 `-ShowPlan`

## Notes

- Decision: DW-505 to ticket backlogu; zmiana jest przed `live_run = true` (2026-12-22 (auto), Sofia, brief Initiative Leada initiative-headless-tests).
- Decision: kolejność wyboru dla kroku 15: (1) `-EpisodePrompts` w `run`, gdy check daje krokowi wynik z powodem bez `-IntroEpisodeId` albo gdy numer odcinka już jest w configu maszyny; (2) inaczej `needsPerson: true`, bo numer odcinka z czołówką to fakt treści konta, którego mapa nie zna. Builder nie wpisuje do repo numeru odcinka z konta (2026-12-22 (auto)).
- Decision: strażnik obejmuje wszystkie przełączniki z listy AD-22, nie tylko `-EpisodePrompts`: ten sam błąd mapy daje ten sam fałszywy `fail` (2026-12-22 (auto)).
- Decision: priorytet wysoki (P1), ryzyko `medium`: zła decyzja daje fałszywy `fail` w pierwszym żywym biegu albo dodatkowy ruch na koncie (2026-12-22 (auto)).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-22 (auto)).
- 2026-12-22 (auto): bramka osobno po merge'u master do gałęzi (`GATE PASS` na ALDER); merge na master `69f01a1d`; DW-542 i DW-543 ponumerowane przed bramką.
