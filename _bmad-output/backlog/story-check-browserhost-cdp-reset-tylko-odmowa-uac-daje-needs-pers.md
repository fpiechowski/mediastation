---
id: 46
type: story
title: "`check-browserhost-cdp-reset`: tylko odmowa UAC daje `needs-person`, a kroki po odmowie zgadzają się z mapą"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
risk: low
tracker_id: "MED-158"
remote: "nimbalyst://MED-158"
tracker_status: done
---

# `check-browserhost-cdp-reset`: tylko odmowa UAC daje `needs-person`, a kroki po odmowie zgadzają się z mapą

## Description

Źródło: DW-504 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`). Ticket zamyka DW-504.

Dwa błędy w `tools/check-browserhost-cdp-reset.ps1`:

- `catch` wokół `Start-Elevated` bierze każdy wyjątek `Start-Process -Verb RunAs`, nie tylko odmowę UAC (`Win32Exception`, `NativeErrorCode` 1223). `Start-Process` może opakować ten wyjątek w inny, więc filtr typu musi szukać kodu 1223 także na wyjątku wewnętrznym. Inny wyjątek (np. brak pliku) to dziś też `needs-person`, a powinien dać `FAIL`.
- Po odmowie kroki 4-6 dostają `NOT-APPLICABLE needs-person`, a w mapie tylko pozycja `#3` ma `needsPerson: true`. Skrypt biegu uruchomi więc to wywołanie bez człowieka (AD-22, „Jeden bieg na wywołanie”), monit UAC poczeka na nikogo, a pozycje `#5` i `#6` dostaną `not-applicable`.

Po zmianie tylko odmowa UAC daje `needs-person`, a mapa i wynik kroków po odmowie są zgodne.

Priorytet niski (P3). Kolejność: dowolna. Ticket 40 i 41 też zmieniają `tools/coverage-map.json`, więc Backlog Lead nie buduje ich naraz albo scala je po kolei. Ticket 47 zmienia ten sam check i idzie po tym tickecie.

## Requirements

Verify: na bieżącej maszynie (zapisz jej nazwę w planie) self-test `check-browserhost-cdp-reset` z nowymi przypadkami, czerwonymi na starej logice na asercji z nazwą przypadku (nie na błędzie składni); `pwsh -NoProfile -File tools/run-all-check-selftests.ps1`, potem `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`; `pwsh -NoProfile -File tools/test-coverage-map.ps1` zielony; `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` na prawdziwej mapie, linie tego checku zapisane w planie przed i po; `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`. Prawdziwy monit UAC: `not-applicable`, powód `live checks off`.

1. **REQ-01: Odmowa UAC daje `needs-person`**
   **Given** fałszywy `Start-Elevated`, który rzuca `Win32Exception` z kodem 1223, raz sam, raz opakowany w inny wyjątek (`InvalidOperationException` albo wyjątek `Start-Process`)
   **When** check dochodzi do kroku podniesienia uprawnień
   **Then** krok 3 ma `NOT-APPLICABLE needs-person` w obu przypadkach

2. **REQ-02: Inny wyjątek daje `FAIL`**
   **Given** fałszywy `Start-Elevated`, który rzuca wyjątek bez kodu 1223 w łańcuchu wyjątków
   **When** check dochodzi do kroku podniesienia uprawnień
   **Then** krok 3 ma `FAIL`, a tekst wyjątku jest w wyjściu checku

3. **REQ-03: Mapa i kroki po odmowie są zgodne**
   **Given** pozycje mapy wywołania `tools/check-browserhost-cdp-reset.ps1 -AppId netflix -Port 9224` (dziś `#3` z `needsPerson: true`, `#5` i `#6` bez niego, `#4` `covered`)
   **When** ticket zmienia mapę albo wynik kroków po odmowie
   **Then** każdy krok, który po odmowie ma `needs-person`, ma pozycję z `needsPerson: true` albo pozycję `covered`; plan zapisuje decyzję dla każdej pozycji wywołania

4. **REQ-04: Plan biegu nie czeka na monit UAC bez człowieka**
   **Given** zmieniona mapa
   **When** biegnie `tools/live-run.ps1 -ShowPlan`
   **Then** wywołanie tego checku ma `PLAN SKIP needs-person`, gdy wszystkie jego pozycje żywe mają `needsPerson: true`; inny wynik plan uzasadnia w Design Notes

5. **REQ-05: DW-504 jest zamknięty**
   **Given** wpis DW-504
   **When** ticket się kończy
   **Then** DW-504 ma `status: done` z datą i odnośnikiem do backlog-46; prawdziwy kształt wyjątku z monitem UAC zostaje w linii `Update` jako punkt do sprawdzenia w odbiorze albo w żywym biegu z człowiekiem (L8)

## Boundaries

- Poza ticketem: prawdziwy monit UAC i każdy żywy bieg; przełącznik `live_run`.
- Poza ticketem: `tools/live-run.ps1`, `tools/live-run/`, lista powodów `$script:StepReasons`, tekst AD-22.
- Must not change: kroki 1-6 checku i to, co sprawdzają; nazwa i argumenty wywołania w mapie.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-504 (źródło)
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-22 „Jeden bieg na wywołanie”, „Powód obowiązkowy”
- source plan — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/tickets/story-powody-od-6-22-no-content-foreground-refused-i-no-build-w-mo-plan.md, `## Independent review`
- schema — tools/coverage-map.schema.md, pola `needsPerson` i `status`
- check — tools/check-browserhost-cdp-reset.ps1 (`Start-Elevated`, `Write-UnfinishedSteps`)

## Notes

- Decision: DW-504 to ticket backlogu (właściciel `backlog`, retro E3) (2026-12-22 (auto), Sofia, brief Initiative Leada initiative-headless-tests).
- Decision: filtr szuka kodu 1223 w całym łańcuchu wyjątków (wyjątek i wyjątki wewnętrzne), więc działa dla obu kształtów bez pomiaru z prawdziwym monitem UAC (2026-12-22 (auto)).
- Decision: kierunek domyślny dla REQ-03: `needsPerson: true` dla każdej pozycji żywej tego wywołania, bo bez człowieka krok 3 nie przejdzie, a kroki 5 i 6 zależą od niego; wtedy skrypt biegu nie uruchamia wywołania, a bieg z człowiekiem należy do L8 (2026-12-22 (auto)).
- Decision: priorytet niski (P3), ryzyko `low`: błąd daje fałszywe `not-applicable` dwóch pozycji albo bieg, który czeka na monit; produkt się nie zmienia (2026-12-22 (auto)).
- Decision: `hitl: false`; monit UAC i żywe punkty `not-applicable`, powód `live checks off` (2026-12-22 (auto)).
- 2026-12-22 (auto): zmergowany po osobnej bramce (pierwszy bieg 18:23 przerwany uśpieniem maszyny, drugi `GATE PASS` na ALDER); merge na master `fab46b02`.
