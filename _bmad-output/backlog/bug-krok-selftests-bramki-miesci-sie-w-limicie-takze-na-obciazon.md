---
id: 61
type: bug
title: "Krok `selftests` bramki mieści się w limicie także na obciążonej maszynie"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
severity: P1
risk: low
tracker_id: "MED-176"
remote: "nimbalyst://MED-176"
tracker_status: in-progress
---

# Krok `selftests` bramki mieści się w limicie także na obciążonej maszynie

## Description

Źródło: DW-535 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`). Ticket zamyka DW-535. DW-526 (runner GitHub) zostaje otwarty.

Krok `selftests` w `tools/run-gates.ps1` ma limit 25 min. Na obciążonej ALDER zielony krok przekracza ten limit i bramka daje `GATE FAIL` bez regresji. To blokuje każde scalenie.

Priorytet wysoki (P1), zgoda Program Leada 2026-12-23 23:32 (auto). Kolejność: bez zależności.

Pliki, które ticket zmienia: `tools/run-gates.ps1`, `tools/drift-probe-assess.test.mjs`, `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` (i inne `RunGates*Tests.cs`, gdy czytają limit); `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wspólny).

## Reproduction

1. Uruchom `tools/run-gates.ps1` na ALDER obok innych sesji, które budują.
2. Bramka na `master` `a62edf04` (`-Ref backlog-run2-base2`, log `%TEMP%\mediastation-briefs\backlog-run2-base2-gate.log`): `FAIL selftests 1500.4 s`, `timed out after 25 min, the process tree was stopped`. 27 checków w obu edycjach dało `PASS`. Limit przerwał `node --test`.
3. Wcześniejszy bieg na `6437203c` (folder `backlog-run2-base-gate`): `selftests` 1228,2 s, w tym `node --test` 265,6 s. `tools/drift-probe-assess.test.mjs` trwał ok. 264 s; drugi najdłuższy plik, `l3-mutation.test.mjs`, ok. 33 s, biegnie obok.

Oczekiwane: zielony krok kończy się przed limitem także na obciążonej maszynie.

## Cause Hypothesis

Limit 25 min ma za mały zapas. Czas `node --test` wyznacza jeden plik, `tools/drift-probe-assess.test.mjs`. Jego blok `(d)` uruchamia L3 w Edge bez okna kolejno; przypadek zmienionego selektora trwa 119,9 s, a pozostałe przebiegi L3 po 33-39 s. Przypuszczenie (unverified): czerwone przypadki L3 czekają w nim do swoich terminów.

## Acceptance Criteria

1. **BUG-01: Większy limit**
   **Given** wiersz `selftests` w `$stepTable`
   **When** builder czyta `tools/run-gates.ps1`
   **Then** `LimitMinutes` to 30, a pomoc skryptu, komentarz reguły limitu i testy `RunGates*` zgadzają się z tą liczbą (także czas bramki z dwoma zawieszonymi krokami, który zostaje poniżej limitu joba)

2. **BUG-02: Test limitu**
   **Given** asercja w `RunGatesScriptTests`, że limit kroku `selftests` to 30 min
   **When** biegnie na skrypcie sprzed zmiany
   **Then** jest czerwona jako asercja, a po zmianie zielona

3. **BUG-03: Krótszy plik testów**
   **Given** ALDER bez innego biegu testów
   **When** biegnie `node --test tools/drift-probe-assess.test.mjs`
   **Then** czas ściany wynosi najwyżej 180 s (przed zmianą ok. 264 s w kroku bramki; plan mierzy go osobno)

4. **BUG-04: Bez utraty przypadku**
   **Given** testy pliku przed i po zmianie
   **When** plan porównuje ich nazwy i asercje
   **Then** każda gałąź wyniku (`pass`, `drift`, `error` i każdy `reason` oraz `kind`, który plik sprawdza dzisiaj) dalej ma test, a integracja na prawdziwym Edge dalej pokazuje zmieniony selektor, utraconą wartość `KEPT_UIA`, brak pliku i limit L3

5. **BUG-05: Gdy skrócić się nie da**
   **IF** pomiary pokazują, że 180 s nie da się osiągnąć bez utraty przypadku i bez zmiany plików spoza listy
   **THEN** plan zapisuje powód z czasami, a DW-535 dostaje go w linii `Update`; sam większy limit jest wtedy wynikiem ticketu (zastępuje BUG-03)

6. **BUG-06: Wpisy**
   **Given** DW-535 i DW-526
   **When** ticket się kończy
   **Then** DW-535 ma `status: done` z datą, linię `Update` z dowodem i odnośnik do backlog-61, a DW-526 dalej ma `status: open` i linię `Update` z nowym limitem

## Verification

Na bieżącej maszynie (zapisz jej nazwę w planie): testy `RunGates*` zielone w `dotnet test MediaStation.slnx --filter "Category!=Desktop"`; `tools/run-gates.ps1 -SelfTest` zielony w Windows PowerShell 5.1 i pwsh 7; `node --test tools/drift-probe-assess.test.mjs` z czasem ściany i liczbą testów przed i po, bez innego biegu testów na maszynie. Pełną bramkę uruchamia Backlog Lead. Żywe punkty: `not-applicable`, powód `live checks off`.

## Boundaries

- Poza ticketem: podział kroku `selftests`, budżet czasu bramki (DW-410), wybór kroków po ścieżkach, zmiana AD, `-StepTimeoutMinutes`, pliki `drift-probe-capture` i `drift-probe-summary` (backlog-58).
- Must not change: zachowanie `tools/drift-probe-assess.mjs`; limity pozostałych kroków.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-535 (źródło), DW-526
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-20 „Czas bramki”, punkt „limit `selftests`”

## Notes

- Decision: limit 30 min i krótszy plik testów, bez podziału kroku i bez zmiany AD; AD-20 pozwala na 30 min (2026-12-23 (auto), Sofia).
- Decision: cel 180 s, nie 150 s: samo skrócenie przypadku zmienionego selektora do poziomu pozostałych daje ok. 180 s (2026-12-24 (auto), Sofia).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-23 (auto)).
