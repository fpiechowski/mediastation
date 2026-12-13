---
title: 'Limit joba CI i wydania: `timeout-minutes` z 60 na 90 min'
type: chore
ticket: '38'
created: '2026-12-13'
status: built
baseline_revision: '8286dd55ae38be2f617ef96cba28c4f90f71f07d'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Job bramki w `ci.yml` (`gate`) i `release.yml` (`release`) ma `timeout-minutes: 60`. Bramka z dwoma zawieszonymi krokami (`selftests` i `dotnet-test`) trwa na runnerze GitHub ok. 3725 s (62,1 min), więc GitHub anuluje job bez raportu bramki i bez `GATE FAIL` (DW-493, DW-410).

**Approach:** Decyzja użytkownika 2026-12-13 (user): oba limity joba rosną do 90 min. Testy, które czytają limit, czytają go z workflowów (nie ze stałej 3600 s) i przypinają 90; nowy test pilnuje przypadku dwóch zawieszonych kroków na liczbach DW-493. Komentarze i dokumenty, które opisują limit joba 60 min, mówią 90; DW-493 jest `done`, DW-410 dostaje linię `Update`.

## Boundaries & Constraints

**Always:**
- Obie wartości `timeout-minutes` to 90. W workflowach zmienia się tylko ta linia i komentarz o limicie.
- Limity kroków w `tools/run-gates.ps1` są takie jak przed ticketem: kolumna `LimitMinutes` (5 do 25 min, wiersze `$stepTable` i `$pureCheckTable`), `-StepTimeoutMinutes` domyślnie 30. Obowiązuje 30; reguła backlog-37 („limit kroku najwyżej `timeout-minutes` minus 30”) dopuszcza teraz do 60 (DW-410).
- Test reguły „minus 30” dalej sprawdza oba workflowy; przypadek `no-timeout` w `CiWorkflowTests` dalej usuwa linię limitu i dalej daje czerwoną asercję (`("Job", "timeout-minutes")`).
- `.NET`: `dotnet test --filter "Category!=Desktop"`, nigdy testy `Category=Desktop` (live checks off).

**Never:**
- Nie zmieniać limitów kroków, nie dodawać parametru ani limitu do `tools/run-gates.ps1`, nie dodawać budżetu bramki (`-GateBudgetMinutes`, DW-410: osobna decyzja Program Lead).
- Nie zmieniać wywołania bramki (tylko `-Ref`), kroku artefaktu (`if: failure() || cancelled()`), listy kroków ani przypadków.
- Nie usuwać ani nie pomijać żadnego testu, przypadku ani strażnika. Istniejące testy zostają pod swoimi nazwami.
- Nie edytować architektury (AD-20 robi Winston później, Open handoffu).
- Nie dotykać plików poza listą: oba workflowy, testy z Code Map, komentarze `tools/run-gates.ps1`, `tools/adr-release-tests-in-default-configuration.md`, `deferred-work.md`, pliki ticketu.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Limit 90 w obu workflowach | `ci.yml` i `release.yml` z `timeout-minutes: 90` | testy limitu, reguły „minus 30”, jednego i dwóch zawieszonych kroków zielone | brak błędu |
| Jeden workflow wraca do 60 | mutacja: `release.yml` (albo `ci.yml`) z `timeout-minutes: 60` | test limitu czerwony z nazwą workflowu i wartością 60; test dwóch zawieszonych kroków czerwony (3725 s ≥ 3600 s) | czerwona asercja z liczbami |
| Brak linii limitu w `ci.yml` | przypadek `no-timeout` (anchor `    timeout-minutes: 90\n`) | `JobProblems` zwraca problem `("Job", "timeout-minutes")` | czerwona asercja przypadku, jak dziś |
| Dwa zawieszone kroki | tabele kroków bez zmian, czasy z biegu 48989339342 | najgorsze dwa kroki: 54 + 2206 + (1500 − 706,9 + 15) + (1200 − 558,3 + 15) = 3724,8 s ≈ 3725 s < 5400 s | brak błędu |

</intent-contract>

## Code Map

- `.github/workflows/ci.yml:17-19` -- job `gate`: komentarz (l. 17 czas bramki, l. 18 „about 51 minutes on a runner, before this limit (backlog-37)”) i `timeout-minutes: 60` (l. 19). Zmienić l. 19 na 90; l. 18 dopisać przypadek dwóch kroków (ok. 62 min, DW-493) i limit 90 min (backlog-38). Reszty pliku nie ruszać.
- `.github/workflows/release.yml:16-18` -- job `release`: `timeout-minutes: 60` (l. 18), bez komentarza o limicie. Zmienić na 90 i dodać nad nim jedną linię komentarza o limicie (ten sam limit co `ci.yml`, dwa zawieszone kroki ok. 62 min, DW-493, backlog-38).
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs:462-475` -- `RunnerSeconds` (czasy kroków z biegu 48989339342). Użyć ponownie, nie zmieniać.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs:477-505` -- `Every_step_has_its_own_time_limit_and_the_default_upper_bound_keeps_the_timeout_of_the_job_minus_30_minutes`: l. 501 `Assert.Equal(60, timeout)` przypina 60. Zastąpić asercją 90 z komunikatem z nazwą workflowu; l. 485 i 494 komentarze. Asercja wierszy `(0, 30]` (l. 491) zostaje: limity kroków się nie zmieniają.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs:507-524` -- `A_gate_with_one_hung_step_ends_before_the_timeout_of_the_job_on_the_runner_of_the_CI_run_48989339342`: stała 3600 s (l. 522-523). Czas joba czytać z obu workflowów (mniejsza wartość × 60). Nazwa testu zostaje.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` (nowy test obok l. 524) -- przypadek dwóch zawieszonych kroków. Logikę wierszy i `extra` z l. 512-520 wynieść do wspólnej metody pomocniczej (np. `WorstGateSecondsOnTheRunner(int hungSteps)`: suma `hungSteps` największych `limit*60 - RunnerSeconds + 15`) i metody czytającej `timeout-minutes` z workflowu (regex z l. 499).
- `tests/MediaStation.Core.Tests/CiWorkflowTests.cs:204` -- przypadek `no-timeout`: anchor `"    timeout-minutes: 60\n"` → `"    timeout-minutes: 90\n"` (`Replace` przez `IndexOfAnchor` pada, gdy anchora nie ma). L. 255 (oczekiwany problem) i l. 367-369 (zakres 30–120) bez zmian.
- `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- nie czyta `timeout-minutes` (tylko `-StepTimeoutMinutes` w przypadku `gate-extra-switch`, l. 635, 759). Bez zmian; biegnie w pełnym `dotnet test`.
- `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` -- brak trafień `timeout-minutes`, `3600`, `60 min`. Bez zmian.
- `tools/run-gates.ps1:126` -- pomoc `-StepTimeoutMinutes`: „default 30, the rule of AD-20: the `timeout-minutes` of the job minus 30”. Przepisać: domyślnie 30; reguła AD-20 to górna granica (`timeout-minutes` minus 30, czyli 60 przy 90 min).
- `tools/run-gates.ps1:188-190` -- komentarz przy `$stepTable`: „about 51 min on that runner, before the 60 min of the job (DW-410)”. Przepisać na 90 min i liczby DW-493 (jeden krok ok. 51 min, dwa ok. 62 min). Wartości `LimitMinutes` (l. 192-201, 222-228) i `param` (l. 163) bez zmian.
- `tools/adr-release-tests-in-default-configuration.md:18` -- „podwaja czas joba, który ma limit 60 min, DW-410” → 90 min (tekst po polsku, język pliku zostaje).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:4472-4481` (DW-410) i `:5330-5338` (DW-493) -- aktualizacje z kryterium 7 (zob. Design Notes).

## Tasks & Acceptance

**Execution:**
- [x] `.github/workflows/ci.yml` -- `timeout-minutes: 90`; l. 18 komentarza: jeden zawieszony krok ok. 51 min, dwa ok. 62 min (DW-493), oba przed limitem 90 min (backlog-38) -- kryterium 1 i 3.
- [x] `.github/workflows/release.yml` -- `timeout-minutes: 90` i jedna linia komentarza o limicie nad nią -- kryterium 1.
- [x] `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- metody pomocnicze (czytanie `timeout-minutes` z workflowu; najgorszy czas bramki dla `k` zawieszonych kroków); test limitów: `Assert.Equal(60, timeout)` → asercja 90 dla obu workflowów, komunikat z nazwą pliku; test jednego kroku: czas joba z workflowów zamiast 3600; nowy test `A_gate_with_two_hung_steps_ends_before_the_timeout_of_the_job_on_the_runner_of_the_CI_run_48989339342`: `Assert.Equal(3725, Math.Round(worst))` (liczby DW-493) i `worst < jobSeconds` z workflowów; komentarze l. 485, 494, 522 -- kryterium 2.
- [x] `tests/MediaStation.Core.Tests/CiWorkflowTests.cs` -- anchor przypadku `no-timeout` na 90 -- kryterium 2.
- [x] `tools/run-gates.ps1` -- tylko komentarze l. 126 i l. 188-190; zero zmian w kodzie -- kryterium 3 i 4.
- [x] `tools/adr-release-tests-in-default-configuration.md` -- l. 18: 60 min → 90 min -- kryterium 6.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-493 `status: done 2026-12-13` i linia `Update` z odnośnikiem do backlog-38; DW-410 linia `Update 2026-12-13` (decyzja użytkownika 90 min, 6 zawieszonych kroków mieści się, 7 nie), status `open` -- kryterium 7.
- [x] Wykonać komendy z `## Verification` i zapisać w planie (komenda, kod wyjścia, commit, ścieżka logu, czerwone testy).

**Acceptance Criteria:**
- Given gałąź ticketu, when czytamy `.github/workflows/ci.yml` i `release.yml`, then `timeout-minutes` joba `gate` i joba `release` to 90, a `git diff 8286dd55ae38be2f617ef96cba28c4f90f71f07d -- .github` pokazuje tylko te dwie linie i linie komentarza o limicie.
- Given gałąź ticketu, when biegnie `dotnet test --filter "Category!=Desktop"`, then wszystkie testy są zielone, w tym test limitów, test jednego zawieszonego kroku, nowy test dwóch zawieszonych kroków i przypadek `no-timeout`.
- Given mutacja `timeout-minutes: 60` w `release.yml` (cofnięta po próbie), when biegną testy `RunGatesScriptTests`, then test limitów i test dwóch zawieszonych kroków są czerwone z liczbami w komunikacie.
- Given `git diff 8286dd55ae38be2f617ef96cba28c4f90f71f07d -- tools/run-gates.ps1`, when go czytamy, then zmieniły się tylko linie komentarzy i pomocy; `LimitMinutes`, `param` i ciało skryptu są bez zmian.
- Given diff ticketu, when go przeglądamy, then żaden test, przypadek, krok ani strażnik nie jest usunięty ani pominięty (liczba `[Fact]`/`[InlineData]` w zmienionych plikach testów nie maleje).
- Given gałąź ticketu na ALDER, when `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-38` biegnie raz w tle (limit ≥ 45 min), then ostatnia linia to `GATE PASS`.
- Given grep z kryterium 6 po zmianie, when przechodzimy listę trafień, then żadne trafienie nie opisuje limitu joba 60 min.
- Given `deferred-work.md`, when ticket się kończy, then DW-493 ma `status: done 2026-12-13` z odnośnikiem do backlog-38, a DW-410 ma linię `Update 2026-12-13` z decyzją 90 min i liczbą 6 i zostaje `open`.

## Implementation Notes

Dev backlog-38 (bmad-build-auto `38 full`), 2026-12-13, ran on ALDER (B760 Pro RS/D4, Windows 11 Home). Base 8286dd55 is an ancestor of HEAD (checked).

- `.github/workflows/ci.yml`: `timeout-minutes: 90`; comment line 18 now says one hung step about 51 min, two about 62 min (DW-493), both before 90 min (backlog-37, backlog-38).
- `.github/workflows/release.yml`: `timeout-minutes: 90` and one new comment line above it.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs`: new helpers `TimeoutMinutesOf`, `JobTimeoutSeconds` (smaller of both workflows, in seconds) and `WorstGateSecondsOnTheRunner(int hungSteps)`; the rule test pins 90 per workflow with the workflow name in the message; the one-step test reads the job time from the workflows; new `[Fact]` `A_gate_with_two_hung_steps_ends_before_the_timeout_of_the_job_on_the_runner_of_the_CI_run_48989339342` (`Math.Round(worst) == 3725` and `worst < jobSeconds`). No test removed or renamed.
- `tests/MediaStation.Core.Tests/CiWorkflowTests.cs:204`: `no-timeout` anchor 60 -> 90 (the case still removes the line and still expects `("Job", "timeout-minutes")`).
- `tools/run-gates.ps1`: comments only (help of `-StepTimeoutMinutes`, comment above `$stepTable`). `LimitMinutes`, `param` and body unchanged.
- `tools/adr-release-tests-in-default-configuration.md:18`: 60 min -> 90 min.
- `deferred-work.md`: DW-493 `status: done 2026-12-13` with an `Update` line; DW-410 `Update 2026-12-13` (6 hung steps fit, 7 do not), stays `open`. No new DW entry, so no `DW-NEW-backlog-38-<k>`.
- `docs/release.md` unchanged: it states no job limit number.
- Decision (auto) 2026-12-13: edits to CRLF files were made with a .NET string replace, so line endings stay; `git diff --stat` shows only the intended lines.
- Step limits: 30 (`-StepTimeoutMinutes`) and 5 to 25 min (`LimitMinutes`) stay; the backlog-37 rule now allows up to 60 (DW-410).
## Plan Change Log

## Review Triage Log

### 2026-12-13 — Review pass
- verdicts: 15 findings — high 0, medium 0, low 11, false 4, maybe-false 0
- findings:
  - `[low]` `[reject]` (blind-hunter 1) The two-hung-step test checks the gate alone against 90 min; release.yml also packs and publishes — The ticket decides 90 for both jobs and the plan keeps 1675 s of room for the steps after the gate; no package time is measured, so a test would pin an invented number. Fix adds a constant and an assertion, harm unlikely in everyday use.
  - `[false]` `[reject]` (blind-hunter 2) `Assert.Equal(3725, ...)` pins one number — Criterion 2 asks for a case on the DW-493 numbers (3725 s); the pin is meant, and it fails only on a deliberate change of step limits, where the test must change on purpose (Design Notes).
  - `[low]` `[reject]` (blind-hunter 3) Only 1 and 2 hung steps are tested while DW-410 says 6 fit — The 6/7 figure is a documented margin, not behaviour the change relies on; a test for it adds code for no named harm.
  - `[false]` `[reject]` (blind-hunter 4) AD-20 text not updated or tracked — The ticket's Boundaries put AD-20 outside the ticket and the DW-410 update names Winston; the follow-up goes under `Open` in the handoff.
  - `[low]` `[reject]` (blind-hunter 5) `Assert.True(timeout == 90, ...)` instead of `Assert.Equal` — Same pin; xUnit's `Assert.Equal` has no message overload, and the message names the workflow and value, which the plan asks for. Not worth a change.
  - `[low]` `[reject]` (blind-hunter 6) The value 90 appears in many places — Each place is a test pin or a comment the ticket asks for (criteria 1, 2, 3, 6); one owner would need a new shared source, which is more code than the harm.
  - `[low]` `[reject]` (blind-hunter 7) No `no-timeout` row for release.yml — Not caused by this change; the pin in `RunGatesScriptTests` fails (FormatException on a missing line) if the line is gone. A new row adds test surface outside the ticket's file list.
  - `[low]` `[reject]` (blind-hunter 8) DW-493 `reason` line still says 60 min — The entry keeps its history; `status: done 2026-12-13` and the `Update` line say how it was closed.
  - `[low]` `[reject]` (edge-case-hunter 1) Release job: gate plus package and publish not checked — same as blind-hunter 1.
  - `[low]` `[reject]` (edge-case-hunter 2) `TimeoutMinutesOf` throws FormatException without the workflow name when the line is missing — The regex and `int.Parse` are the ones the earlier test used; the test goes red either way, and a guard adds a branch for a case nobody met.
  - `[false]` `[reject]` (edge-case-hunter 3) The 3725 pin fails on an unrelated limit change — same as blind-hunter 2.
  - `[low]` `[reject]` (edge-case-hunter 4) ReleaseWorkflowTests does not read `timeout-minutes` — same as blind-hunter 7.
  - `[false]` `[reject]` (edge-case-hunter 5) AD-20 and the DW-410 rule "budget plus 10" stay stale — same as blind-hunter 4.
  - `[low]` `[reject]` (verification-gap, other findings) 6/7 hung steps claim of DW-410 has no test — same as blind-hunter 3.
  - `[low]` `[reject]` (intent-alignment, divergence D) Step-limit test and `no-timeout` row pin the literal 90, so a later limit change edits two test files — Criterion 2 forbids pinning 60 and a derived time for the job test; the 90 pin follows criterion 1 and the user's decision, and the number is the decision. No named harm beyond a deliberate change.
## Design Notes

**Maszyna:** plan powstał na ALDER (`ALDER`, board `B760 Pro RS/D4`, Windows 11 Home), 2026-12-13.

**Decyzje (auto), 2026-12-13:**
- Test limitów przypina 90 (z nazwą workflowu w komunikacie), nie 60: kryterium 1 wymaga 90 w obu plikach, a przypięcie łapie cichą zmianę (2026-12-13 (auto)).
- Istniejące testy zostają pod swoimi nazwami; przypadek dwóch kroków to nowy `[Fact]`, nie `[Theory]` w miejsce starego testu (kryterium 4: żaden test nie znika) (2026-12-13 (auto)).
- Test dwóch kroków przypina `Math.Round(worst) == 3725` (liczby DW-493) i `worst < jobSeconds` czytane z obu workflowów (mniejsza wartość). Zmiana limitów kroków (poza ticketem) musi wtedy świadomie zmienić ten test (2026-12-13 (auto)).
- `release.yml` dostaje jedną linię komentarza o limicie, bo dziś nie mówi, skąd 90; kryterium 1 dopuszcza komentarz o limicie (2026-12-13 (auto)).
- `docs/release.md` bez zmian: nie podaje liczby limitu joba (l. 211-212 mówią tylko o limicie kroku 5–25 min i o limicie joba bez liczby) (2026-12-13 (auto)).
- Plan nie uruchamia testów: nie zmienia kodu; pełny bieg robi Dev (2026-12-13 (auto)).

**Limity kroków (kryterium 3):** obowiązuje `-StepTimeoutMinutes` 30 i `LimitMinutes` 5 do 25 min, bez zmian (decyzja Program Lead, 2026-12-13). Reguła backlog-37 przy 90 min dopuszcza górną granicę do 60; 30 ją spełnia (DW-410).

**Ile zawieszonych kroków mieści się w 90 min (wzór DW-493):** podstawa 54 s (przed bramką) + 2206 s (bramka) = 2260 s; każdy zawieszony krok dodaje `LimitMinutes*60 − czas na runnerze + 15 s`. Czyste checki biegną w 5.1 i 7 jako 14 osobnych kroków po 5 min, bez czasu w `RunnerSeconds` (0, najgorszy przypadek). Najgorsza kolejność:

| k | krok | dodaje (s) | razem (s) | min | < 5400 s |
|---|------|-----------|-----------|-----|----------|
| 1 | `selftests` | 808,1 | 3068,1 | 51,1 | tak |
| 2 | `dotnet-test` | 656,7 | 3724,8 | 62,1 | tak |
| 3 | `npm-test-edge` | 432,8 | 4157,6 | 69,3 | tak |
| 4 | czysty check | 315 | 4472,6 | 74,5 | tak |
| 5 | czysty check | 315 | 4787,6 | 79,8 | tak |
| 6 | czysty check | 315 | 5102,6 | 85,0 | tak |
| 7 | czysty check | 315 | 5417,6 | 90,3 | nie |

Wynik: 6 zawieszonych kroków mieści się w 90 min w najgorszej kolejności, 7 nie. Bez budżetu całej bramki bramka z 7 zawieszonymi krokami dalej nie da raportu, więc DW-410 zostaje `open` dla budżetu (`-GateBudgetMinutes`). W `release.yml` po bramce biegną paczka i publikacja; przy dwóch zawieszonych krokach zostaje na nie 5400 − 3725 = 1675 s.

**Teksty DW (kryterium 7), do wpisania przez Dev:**
- DW-493: `status: done 2026-12-13` oraz `Update 2026-12-13 (auto), Dev backlog-38, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): zamknięte w backlog-38 (MED-150), decyzja użytkownika 2026-12-13 (user): `timeout-minutes` w `ci.yml` i `release.yml` = 90. Dwa zawieszone kroki (3725 s, 62,1 min) mieszczą się przed limitem joba (5400 s); pilnuje tego test `A_gate_with_two_hung_steps_ends_before_the_timeout_of_the_job_on_the_runner_of_the_CI_run_48989339342` w `RunGatesScriptTests`.`
- DW-410: `Update 2026-12-13 (auto), Dev backlog-38, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): decyzja użytkownika 2026-12-13 (user): `timeout-minutes` = 90 w obu workflowach; `-StepTimeoutMinutes` zostaje 30 (reguła dopuszcza teraz do 60). Wzorem DW-493 mieści się 6 zawieszonych kroków w najgorszej kolejności (5102,6 s), 7 nie (5417,6 s). Wpis zostaje `open` dla budżetu całej bramki (`-GateBudgetMinutes`); tekst AD-20 (60 min) aktualizuje Winston.` Status bez zmian.

**Grep kryterium 6** (`60 min`, `60-min`, `60 minutes`, `timeout-minutes`, bez rozróżniania wielkości liter; w `docs/`, `tools/`, `tests/`, `.github/`; baza 8286dd55):

| Trafienie | Dotyczy limitu joba? | Decyzja |
|-----------|---------------------|---------|
| `.github/workflows/ci.yml:19` `timeout-minutes: 60` | tak | → 90 |
| `.github/workflows/release.yml:18` `timeout-minutes: 60` | tak | → 90 |
| `tests/.../CiWorkflowTests.cs:24` `AllowedJobKeys` | nazwa klucza | zostaje |
| `tests/.../CiWorkflowTests.cs:204` anchor `no-timeout` z 60 | tak (tekst workflowu) | → 90 |
| `tests/.../CiWorkflowTests.cs:255` problem `("Job", "timeout-minutes")` | nazwa klucza | zostaje |
| `tests/.../CiWorkflowTests.cs:367-369` zakres 30–120 | zakres, 90 w środku | zostaje |
| `tests/.../RunGatesScriptTests.cs:499-500` regex i reguła „minus 30” | czyta wartość | zostaje (logika), l. 501 `Assert.Equal(60, timeout)` → 90 |
| `tests/.../RunGatesScriptTests.cs:522` komentarz „60 min” | tak | → 90, czas z workflowów |
| `tools/adr-release-tests-in-default-configuration.md:18` „limit 60 min” | tak | → 90 min |
| `tools/run-gates.ps1:126` pomoc „`timeout-minutes` of the job minus 30” | reguła, bez liczby | przepisać: 30 domyślnie, reguła do 60 przy 90 |
| `tools/run-gates.ps1:190` „the 60 min of the job” | tak | → 90 min, liczby DW-493 |

Brak trafień w `docs/` (`docs/release.md` nie podaje liczby), w `web/` i w `RunGatesSelfTestTests.cs`/`ReleaseWorkflowTests.cs`. Wartości 60 s (np. `tools/check-supervise.ps1`) nie pasują do wzorca i nie dotyczą limitu joba: zostają. `3600` w `tools/pause-measure.ps1:72` (`PlaySeconds`) i `tools/sdl-app-standin/Program.cs:193` (`tone --seconds 3600`) nie dotyczą limitu joba: zostają.

## Verification

**Commands:**
- `dotnet test tests/MediaStation.Core.Tests --filter "Category!=Desktop&(FullyQualifiedName~RunGatesScriptTests|FullyQualifiedName~CiWorkflowTests|FullyQualifiedName~ReleaseWorkflowTests)"` -- expected: zielone, w tym nowy test dwóch zawieszonych kroków.
- Mutacja (cofnąć po próbie, `git diff --stat` czysty po cofnięciu): `release.yml` z `timeout-minutes: 60`, ta sama komenda -- expected: czerwone `Every_step_has_its_own_time_limit_and_the_default_upper_bound_keeps_the_timeout_of_the_job_minus_30_minutes` i `A_gate_with_two_hung_steps_ends_before_the_timeout_of_the_job_on_the_runner_of_the_CI_run_48989339342`, komunikaty z wartością 60 / 3600.
- `dotnet test --filter "Category!=Desktop"` (raz, pełny log do pliku z briefu Dev) -- expected: exit 0, 0 czerwonych.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-38` w tle, limit ≥ 45 min, czekać na ostatnią linię logu -- expected: `GATE PASS` (ok. 19–23 min na ALDER).
- Grep kryterium 6 (`(?i)\b60[ -]?min|60 minut|timeout-minutes` w `docs/`, `tools/`, `tests/`, `.github/`) -- expected: żadne trafienie nie opisuje limitu joba 60.
- `git diff 8286dd55ae38be2f617ef96cba28c4f90f71f07d --stat` i `git diff 8286dd55ae38be2f617ef96cba28c4f90f71f07d -- tools/run-gates.ps1 .github` -- expected: tylko pliki z Code Map; w `run-gates.ps1` tylko komentarze; w workflowach tylko `timeout-minutes` i komentarz o limicie.

**Manual checks (if no CLI):**
- `deferred-work.md`: DW-493 `status: done 2026-12-13` z odnośnikiem do backlog-38; DW-410 nowa linia `Update 2026-12-13` z liczbą 6, `status: open`.

**Live (not-applicable: live checks off):**
- Bieg `ci.yml` i `release.yml` na runnerze GitHub z limitem 90 min -- `not-applicable`, powód `live checks off` (workflow nie może biec lokalnie; dowód to następny bieg CI po pushu Program Lead, nie kryterium ticketu).

**Record of runs (Dev backlog-38, ALDER B760 Pro RS/D4, Windows 11 Home, 2026-12-13).** Code commit `80175f3328a138827556dd9878a4a3400a151176`; runs 1 and the mutation ran on the same tree before that commit (base `cda4a8f2`, edits uncommitted), runs 2 and the gate on `80175f33`.
- `dotnet test tests/MediaStation.Core.Tests --filter "Category!=Desktop&(FullyQualifiedName~RunGatesScriptTests|FullyQualifiedName~CiWorkflowTests|FullyQualifiedName~ReleaseWorkflowTests)"` -- exit 0, 169 passed, 0 failed. Log `%TEMP%\mediastation-briefs\backlog-38-dev-test-1.log`. Red tests: none.
- Mutation `release.yml` `timeout-minutes: 60` (reverted; `git diff --stat -- .github` shows only the two intended edits), `dotnet test tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~RunGatesScriptTests"` -- exit 2, 2 red as expected: `Every_step_has_its_own_time_limit_and_the_default_upper_bound_keeps_the_timeout_of_the_job_minus_30_minutes` ("release.yml has timeout-minutes 60; the user decision ... is 90") and `A_gate_with_two_hung_steps_ends_before_the_timeout_of_the_job_on_the_runner_of_the_CI_run_48989339342` ("two hung steps would end the gate after 3725 s on the runner; the job has 3600 s"). Log `%TEMP%\mediastation-briefs\backlog-38-dev-mutation-1.log`. The one-step test stays green at 60 (3068 s < 3600 s), as the matrix expects.
- `dotnet test --filter "Category!=Desktop"` -- exit 0, total 6440, passed 6440, failed 0, skipped 0. Log `%TEMP%\mediastation-briefs\backlog-38-dev-test-2.log`. Red tests: none.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-38` (background, limit 60 min) -- exit 0, last line `GATE PASS`. Log `%TEMP%\mediastation-briefs\backlog-38-dev-gate.log`. No red step, no flaky test hit.
- Grep criterion 6 (`(?i)\b60[ -]?min|60 minut|timeout-minutes` in `docs/`, `tools/`, `tests/`, `.github/`) -- the remaining hits are the key name, the 30–120 range, the new 90 values and comments that name the old 60 min as history or as the rule's upper bound; none describes the job limit as 60.
- `git diff 8286dd55ae38be2f617ef96cba28c4f90f71f07d`: `tools/run-gates.ps1` has comment and help lines only; `.github` has the two `timeout-minutes` lines and comment lines only; test files add one `[Fact]` and remove none.
- Matrix audit: row 1 (90 in both) -- rule test, one-step and two-step tests, ran green; row 2 (mutation to 60) -- run above, red with the numbers; row 3 (`no-timeout`) -- `CiWorkflowTests` case, ran green in the 169; row 4 (two hung steps 3725 s < 5400 s) -- new test, green.
- Manual check: `deferred-work.md` DW-493 `status: done 2026-12-13` with the backlog-38 line; DW-410 `Update 2026-12-13` with the number 6, `status: open`.

**Live (not-applicable: live checks off):**
- A run of `ci.yml` and `release.yml` on a GitHub runner with the 90 min limit -- `not-applicable`, reason `live checks off` (a workflow cannot run here; the evidence is the next CI run after the push by the Program Lead).
## Auto Run Result

Result of the dev stage (bmad-build-auto, `38 full`, review thorough), 2026-12-13, ran on ALDER (B760 Pro RS/D4, Windows 11 Home). Status `built`; no blocking condition. This block replaces the plan stage's `ready-for-dev` block.

- **Change:** `timeout-minutes` of job `gate` (`ci.yml`) and job `release` (`release.yml`) 60 -> 90; the tests read the job limit from both workflows and pin 90; new test for two hung steps on the numbers of DW-493 (3725 s < 5400 s); comments and the ADR note say 90; DW-493 `done`, DW-410 `Update` (6 hung steps fit, 7 do not), `open`.
- **Files:** `.github/workflows/ci.yml` (limit, comment); `.github/workflows/release.yml` (limit, comment); `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` (helpers, pin 90, one-step test from workflows, new two-step test); `tests/MediaStation.Core.Tests/CiWorkflowTests.cs` (`no-timeout` anchor 90); `tools/run-gates.ps1` (comments only); `tools/adr-release-tests-in-default-configuration.md` (90 min); `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-493, DW-410); this plan.
- **Review (thorough, 4 lenses):** 15 findings, none `high` or `medium`; patches applied 0; items deferred 0; rejected 15: 11 `low` (release job package time not tested, 6/7 steps claim has no test, `Assert.True` instead of `Assert.Equal`, 90 repeated in places, no release.yml `no-timeout` row, `TimeoutMinutesOf` message, DW-493 reason text, the 90 pin in two test files) and 4 `false` (the 3725 pin is the case the ticket asks for; AD-20 is outside the ticket). Reasons are in the triage log.
- **Follow-up review recommended:** `false` (0 patched entries).
- **Verification:** see `## Verification`, "Record of runs": focused tests 169 green; mutation red as expected; full `dotnet test --filter "Category!=Desktop"` 6440 green; `tools/run-gates.ps1 -Ref backlog-38` `GATE PASS`. Live items `not-applicable`, reason `live checks off`.
- **Residual risks:** no run on a GitHub runner yet (the Program Lead's push gives it); without `-GateBudgetMinutes` 7 hung steps still end in a cancelled job (DW-410, open). AD-20 text (60 min, "budget plus 10") is stale until Winston updates it (Open for the Program Lead).