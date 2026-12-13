---
id: 38
type: story
title: "Limit joba CI i wydania: `timeout-minutes` z 60 na 90 min"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
risk: low
tracker_id: "MED-150"
remote: "nimbalyst://MED-150"
tracker_status: in-progress
---

# Limit joba CI i wydania: `timeout-minutes` z 60 na 90 min

## Description

Decyzja użytkownika (2026-12-13) (user), DW-493: `timeout-minutes` joba bramki w `.github/workflows/ci.yml` i `.github/workflows/release.yml` rośnie z 60 do 90. Powód: bramka na runnerze GitHub trwa 36,8 min normalnie, 51,1 min z jednym zawieszonym krokiem i 62,1 min z dwoma. Dwa zawieszone kroki (`selftests` i `dotnet-test`) nie mieszczą się dziś w 60 min, więc job jest anulowany bez raportu bramki i bez `GATE FAIL` (DW-493, DW-410).

Limity kroków w `tools/run-gates.ps1` się nie zmieniają: kolumna `LimitMinutes` (5 do 25 min) i `-StepTimeoutMinutes` (domyślnie 30). Reguła z backlog-37 (limit kroku najwyżej `timeout-minutes` minus 30) dopuszcza przy 90 min limit do 60, więc 30 dalej ją spełnia. Ticket tylko sprawdza spójność i zapisuje, która wartość obowiązuje.

Ticket jest gotowy przy merge do `master`. Dowód na runnerze to następny bieg CI po pushu, który robi Program Lead; ten bieg nie jest warunkiem zamknięcia ticketu.

## Requirements

Verify: na bieżącej maszynie (zapisz jej nazwę w planie) `dotnet test --filter "Category!=Desktop"` raz i `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`; testy workflowów i testy limitów kroków czytają nową wartość 90; żywe punkty `not-applicable`, powód `live checks off`.

1. **Oba workflowy mają limit 90 min**
   **Given** `ci.yml` i `release.yml`
   **When** czytamy `timeout-minutes` joba bramki (`gate` w `ci.yml`, `release` w `release.yml`)
   **Then** obie wartości to 90; żadna inna linia workflowów się nie zmienia poza komentarzem o limicie

2. **Testy, które czytają wartość, przechodzą z 90**
   **Given** testy, które czytają albo przypinają `timeout-minutes` lub czas joba (grep `timeout-minutes` i `3600` w `tools/`, `tests/` i `web/`; na dziś `CiWorkflowTests.cs`, `RunGatesScriptTests.cs`)
   **When** biegnie `dotnet test --filter "Category!=Desktop"`
   **Then** testy są zielone; test limitu kroków czyta wartość z obu workflowów i nie przypina liczby 60; test jednego zawieszonego kroku liczy czas joba z workflowów (nie stała 3600 s); regułę „limit kroku najwyżej `timeout-minutes` minus 30” test dalej sprawdza dla obu workflowów, a przypadek `no-timeout` dalej usuwa linię limitu i dalej daje czerwoną asercję; dla dwóch zawieszonych kroków jest co najmniej jeden przypadek na liczbach DW-493 (3725 s, czyli 62,1 min, mieści się przed limitem joba)

3. **Limity kroków są spójne z regułą i nie zmieniają się**
   **Given** każdy limit kroku w `tools/run-gates.ps1` (kolumna `LimitMinutes` obu tabel, `-StepTimeoutMinutes`) i każdy opis limitów w obu workflowach
   **When** porównujemy je z regułą backlog-37 przy 90 min
   **Then** wartości limitów kroków są takie jak przed ticketem (5 do 25 min, `-StepTimeoutMinutes` 30); plan zapisuje, że obowiązuje 30 (reguła dopuszcza teraz do 60), z odnośnikiem do DW-410; komentarze, które liczą „około 51 min, przed 60 min joba” (`tools/run-gates.ps1`, `ci.yml`), mówią o 90 min i o liczbach DW-493

4. **Bramka nie jest słabsza**
   **Given** diff ticketu
   **When** go przeglądamy
   **Then** żaden krok, przypadek, strażnik ani test nie jest usunięty ani pominięty; krok artefaktu (`failure() || cancelled()`) i wywołanie bramki (tylko `-Ref`) w obu workflowach są bez zmian; `tools/run-gates.ps1` nie dostaje nowego parametru ani nowego limitu

5. **Bramka przechodzi na ALDER**
   **Given** gałąź ticketu
   **When** `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` biegnie raz na ALDER (self-testy bramki w wersjach 5.1 i 7 w środku)
   **Then** wynik to `GATE PASS`

6. **Dokumenty z limitem 60 min są poprawione**
   **Given** grep `60 min`, `60-min`, `60 minutes` i `timeout-minutes` w `docs/`, `tools/`, `tests/` i `.github/`
   **When** plan przechodzi listę trafień
   **Then** każde trafienie, które opisuje limit joba CI lub wydania, mówi 90 (na dziś `tools/adr-release-tests-in-default-configuration.md:18`; `docs/release.md` nie nazywa liczby); trafienia, które nie dotyczą limitu joba (np. 60 s w `tools/check-supervise.ps1`), zostają; plan podaje listę trafień i decyzję dla każdego

7. **Wpisy DW są aktualne**
   **Given** `_bmad-output/initiative-mediastation-mvp/deferred-work.md`
   **When** ticket się kończy
   **Then** DW-493 ma status `done` z datą i odnośnikiem do tego ticketu; DW-410 ma linię `Update` z datą, decyzją użytkownika (90 min) i liczbą zawieszonych kroków, które mieszczą się w 90 min (liczona wzorem z DW-493); DW-410 zostaje `open` dla budżetu całej bramki, chyba że ta liczba pokazuje, że budżet nie jest już potrzebny, i wtedy plan zapisuje powód

## Boundaries

- Poza ticketem: budżet całej bramki (`-GateBudgetMinutes`, DW-410) i każda zmiana limitów kroków; osobna decyzja Program Lead.
- Poza ticketem: tekst AD-20 w architekturze („Czas bramki”, „Zmiany CI po pierwszym biegu na GitHubie”). Mówi on `timeout-minutes` = budżet plus 10 i dziś opisuje 60 min. Aktualizację robi Winston na polecenie Program Lead (Open handoffu); build nie czeka na nią.
- Must not change: wywołanie bramki w workflowach (tylko `-Ref`), krok artefaktu i jego warunek, lista kroków i przypadków bramki.

## References

- parent — brak (backlog)
- decision — brief Program Lead, decyzja użytkownika 2026-12-13 (user)
- ticket — _bmad-output/backlog/bug-bramka-ci-pada-na-strazniku-edge-version-i-nie-zostawia-logu-po-limicie-60-min.md (backlog-37, MED-148: reguła limit kroku najwyżej `timeout-minutes` minus 30, limity kroków, test jednego zawieszonego kroku)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-410 (limit joba), DW-416 (artefakt, zamknięty), DW-493 (dwa zawieszone kroki, 62,1 min)
- workflow — .github/workflows/ci.yml:19, .github/workflows/release.yml:18
- tool — tools/run-gates.ps1 (`-StepTimeoutMinutes`, kolumna `LimitMinutes`, komentarze przy `$stepTable`)
- test — tests/MediaStation.Core.Tests/CiWorkflowTests.cs (`JobProblems`, przypadek `no-timeout`), tests/MediaStation.Core.Tests/RunGatesScriptTests.cs (`Assert.Equal(60, timeout)`, test jednego zawieszonego kroku, 3600 s)
- doc — tools/adr-release-tests-in-default-configuration.md
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-20 („Czas bramki”, „Zmiany CI po pierwszym biegu na GitHubie”)

## Notes

- Decision: numer `backlog-38` i nowy element trackera MED-150, nie `backlog-37 / MED-148` z briefu: backlog-37 / MED-148 to już zrobiony ticket (`tracker_status: done`) i brief wskazuje go jako wzór i lekturę (2026-12-13 (auto)).
- Decision: limit joba bramki w `ci.yml` i `release.yml` rośnie z 60 do 90 min; liczby: bramka na runnerze GitHub 36,8 min normalnie, 51,1 min z jednym zawieszonym krokiem, 62,1 min z dwoma (2026-12-13 (user)).
- Decision: limity kroków w `tools/run-gates.ps1` zostają bez zmian (5 do 25 min, `-StepTimeoutMinutes` 30); ticket tylko pilnuje spójności z regułą i zapisuje, że obowiązuje 30 (2026-12-13 (auto), polecenie Program Lead).
- Decision: typ `story` w BMad (typ `task` trackera, „Ticket”), rozmiar mały, ryzyko `low`, priorytet normalny (`medium`): zmiana jednej liczby w dwóch workflowach plus testy i komentarze, bez zmiany logiki bramki (2026-12-13 (auto)).
- Decision: kryterium 2 wymaga przypadku dla dwóch zawieszonych kroków, bo to właśnie ten przypadek (DW-493) uzasadnia zmianę, a test pilnuje, żeby kolejna zmiana limitów go nie cofnęła (2026-12-13 (auto)).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-13 (auto)).
- Decision: ticket jest gotowy przy merge; bieg CI po pushu robi Program Lead i nie jest kryterium (2026-12-13 (auto), polecenie Program Lead).
