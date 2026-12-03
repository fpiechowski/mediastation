---
title: 'Dowód: zepsuty test daje GATE FAIL, a CI czerwony'
type: chore
ticket: '10'
created: '2026-12-03'
status: built
baseline_revision: '487472b1baea9005c1c8d7ff8b2a4c3045e1ca42'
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
deferred:
  - summary: >-
      The L0 guard sees only Assert.Skip; the four DW-411 files in MediaStation.App.Tests use Win32 or SystemEvents without the Desktop trait.
    evidence: |-
      The four files (PowerNotificationsHarnessTests.cs, MessageOnlyWindow.cs, SessionEndSignalSourceTests.cs, SystemEventsDisplayChangeSourceTests.cs) have no [Trait("Category", "Desktop")] and their tests pass on ALDER (15, 9, 2). Green on ALDER does not show they are safe on a headless CI runner.
    location: >-
      tests/MediaStation.App.Tests/ (DW-411)
    severity: low
---

<intent-contract>

## Intent

**Problem:** Done when 4 epiki nie ma jeszcze dowodu: nikt nie pokazał, że bramka `tools/run-gates.ps1` (AD-20) daje `GATE FAIL` i exit różny od 0, gdy test jest zepsuty, gdy `Assert.Skip` stoi w klasie bez cechy `Desktop` (strażnik L0, ticket 2.2) i gdy `tools/check-*.ps1` nie ma self-testu ani wpisu (test L4, ticket 2.6).

**Approach:** Na lokalnej gałęzi próbnej `trial/gate-fail-proof` trzy biegi bramki, każdy z jednym celowym zepsuciem, potem bieg kontrolny na gałęzi ticketu bez zepsucia. Plan zapisuje linie raportu, nazwy czerwonych testów, komunikaty asercji i kody wyjścia. Czerwony workflow na GitHubie dowodzi się statycznie (`ci.yml` woła ten sam skrypt i przenosi jego kod wyjścia, `CiWorkflowTests`) i biegiem bloku `run` kroku bramki z `ci.yml` w próbie 1.

## Boundaries & Constraints

**Always:**
- Maszyna: identyfikuj ją przed pierwszym biegiem (AGENTS.md, „Current machine”) i zapisz w planie.
- Gałąź próbna `trial/gate-fail-proof` tylko w tym worktree, od HEAD gałęzi ticketu. Każde zepsucie to jeden commit na tej gałęzi; po biegu `git revert --no-edit HEAD` przywraca drzewo przed następną próbą. Zapisz pełny SHA każdego commitu próby.
- Próba 1 (L1, fałszywa asercja): w `tests/MediaStation.Core.Tests/ExitCodeTests.cs` krotka `("Ok", 0)` zmienia się na `("Ok", 1)`. Enum `ExitCode` bez zmian.
- Próba 2 (L0): w `tests/MediaStation.App.Tests/DataPathsTests.cs` (klasa bez cechy `Desktop`) nowa metoda `[Fact] public void Trial_skip_in_a_class_without_the_Desktop_trait()` z jedną linią `Assert.Skip("trial/gate-fail-proof: Assert.Skip in a class without the Desktop trait");`. Bez innych zmian w pliku.
- Próba 3 (L4): nowy plik `tools/check-x.ps1`, czyste ASCII, bez bloku `param` i bez `-SelfTest`, treść: `Write-Output 'trial/gate-fail-proof: a check with no -SelfTest and no list entry'` i `exit 0`. Bez wpisu w `$pureCheckTable` i w `LiveOnly`.
- Bieg próby 1 to blok `run` kroku „Run the gate” z `.github/workflows/ci.yml` (dwie linie, bez zmian) zapisany do `%TEMP%\mediastation-briefs\2.10-ci-gate-step.ps1` i uruchomiony `pwsh -NoProfile -File` z katalogiem roboczym w korzeniu worktree: kod wyjścia `pwsh` to status kroku joba. Biegi prób 2 i 3: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.10-trial-<n>`. Bieg kontrolny: `-Ref 2.10`.
- Pełny wynik każdego biegu do `%TEMP%\mediastation-briefs\2.10-dev-test-<k>.log` (k liczy biegi, także powtórzone); w planie: polecenie, exit, pełny SHA HEAD, linie `FAIL|PASS dotnet-test`, `failed: <test>`, `DOTNET`, `CHECKS`, `GATE`, komunikat asercji czerwonego testu (z TRX w `<LogDir>\trx`), ścieżka logu.
- Bramka trwa ok. 11–15 min i bierze mutex `Local\MediaStation.Gate` (czeka do 120 min, gdy inna sesja go trzyma): każdy bieg w tle albo z limitem co najmniej 30 min; nie przerywaj biegu, który czeka na mutex.
- Commity próby zmieniają tylko plik próby; zapis w planie może czekać niezacommitowany podczas prób i idzie do commitu dopiero na gałęzi ticketu.
- Po dowodzie: `git switch` na gałąź ticketu, `git branch -D trial/gate-fail-proof`.
- Dowód DW-411 tylko jako zapis: cztery pliki `MediaStation.App.Tests` z API Win32 bez cechy `Desktop` i wynik ich testów w TRX biegu kontrolnego.

**Never:**
- Push, tag, scalenie gałęzi próbnej, bieg na GitHubie (Decision 2026-12-02 (auto), Sofia: dowód lokalny).
- Commit zmian testów albo `tools/` na gałęzi ticketu; na gałęzi ticketu commit tylko tego planu.
- Zmiany w `tools/run-gates.ps1`, `.github/workflows/*`, `CiWorkflowTests.cs`, `DesktopTraitGuardTests.cs`, `CheckInventoryTests.cs`, w czterech plikach DW-411, w `_bmad/custom/fp-lead-core.toml`, `deferred-work.md`, `AGENTS.md`.
- Dotykanie cudzych niezacommitowanych zmian (`.nimbalyst/trackers/*`, `topology.excalidraw`, `brief-headless-tests/.template.md`, `_bmad-output/backlog/*`, `.agents/skills/*`).
- Testy `Category=Desktop`, aplikacja, Edge z oknem, konto Netflix, żywy `tools/check-*` (live checks off). Testy .NET tylko przez krok `dotnet-test` bramki (`--filter "Category!=Desktop"`).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Próba 1: fałszywa asercja | commit próby 1, blok `run` kroku bramki z `ci.yml` | `FAIL dotnet-test`, `failed:` z `ExitCodeTests.Exit_codes_have_exactly_the_pinned_names_and_values`, `DOTNET … failed=1 skipped=0`, `GATE FAIL`, exit `pwsh` ≠ 0 | czerwony test i komunikat `Assert.Equal` do planu |
| Próba 2: `Assert.Skip` bez cechy | commit próby 2 | `FAIL dotnet-test`, `failed:` z `DesktopTraitGuardTests.Assert_Skip_is_called_only_in_a_class_with_the_Desktop_trait`, komunikat z `DataPathsTests.cs`, `DataPathsTests` i numerem linii, `DOTNET … failed=1 skipped=1`, `GATE FAIL`, exit ≠ 0 | inne liczby zapisz dosłownie; `GATE FAIL` i exit ≠ 0 są warunkiem |
| Próba 3: check bez self-testu i wpisu | commit próby 3 | `FAIL dotnet-test`, `failed:` z `CheckInventoryTests.Every_check_script_of_the_tools_folder_…`, komunikat `check-x.ps1: has no -SelfTest, …`, `DOTNET … failed=1 skipped=0`, `CHECKS runs=14 failed=0`, `GATE FAIL`, exit ≠ 0 | jak wyżej |
| Kontrola | gałąź ticketu, drzewo bez zmian | `GATE PASS`, exit 0, `failed=0 skipped=0`, wszystkie `CiWorkflowTests` `Passed` | czerwony bieg kontrolny blokuje ticket |

</intent-contract>

## Code Map

- `tools/run-gates.ps1` -- bramka (tylko do odczytu). Krok `dotnet-test` (linia 104), liczniki z TRX (`Get-TrxCounts`, 194-218: `NotExecuted` = skipped), linia `failed: <testName>` dla FAIL (436-438), `DOTNET`/`CHECKS`/`GATE` (594-602), `exit $gateExit` (609). `-Ref` nazywa folder logów `%TEMP%\mediastation-briefs\<Ref>-gate\` (TRX w `trx\`, log kroku w `dotnet-test.log`).
- `.github/workflows/ci.yml:55-59` -- krok „Run the gate”: `./tools/run-gates.ps1 -Ref ci` i `if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }`. Folder logów próby 1: `ci-gate`.
- `tests/MediaStation.Core.Tests/CiWorkflowTests.cs` -- pilnuje dokładnego wywołania bramki i linii kodu wyjścia w `ci.yml`; jego wynik w TRX biegu kontrolnego to statyczny dowód, że kod wyjścia skryptu przechodzi na status joba.
- `tests/MediaStation.Core.Tests/ExitCodeTests.cs:12` -- `("Ok", 0)`, cel próby 1; jedyny test w pliku.
- `tests/MediaStation.App.Tests/DataPathsTests.cs` -- klasa bez cechy `Desktop`, 4 testy czystej logiki; cel próby 2 (nowa metoda na końcu klasy). Pliki są w CRLF.
- `tests/MediaStation.Core.Tests/DesktopTraitGuardTests.cs:72-85` -- `Assert_Skip_is_called_only_in_a_class_with_the_Desktop_trait`, komunikat „Assert.Skip* (the gate does not see skips, DW-347) is allowed only in a class with [Trait("Category", "Desktop")]:” i lista naruszeń (plik, klasa, linia).
- `tests/MediaStation.Core.Tests/CheckInventoryTests.cs:19-35, 111` -- test inwentarza na prawdziwym `tools/` i komunikat `<plik>: has no -SelfTest, is not in the pure-check table of tools/run-gates.ps1 and is not live-only; …`. Inne miejsca, które czytają `tools/check-*.ps1`: `run-all-check-selftests.ps1 -List` (tylko pliki z `[switch]$SelfTest`, więc `check-x` nie biegnie) i przypadek `selftest-runner-real-tools` w `check-checks-module.ps1:655-660` (sprawdza tylko nazwane checki); `RunGatesScriptTests.cs:94` czyta tylko tekst bramki. Próba 3 nie powinna więc czerwienić innych kroków; każdy inny FAIL zapisz.
- DW-411 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md:4474`), cztery pliki bez cechy `Desktop` w `tests/MediaStation.App.Tests/`: `PowerNotificationsHarnessTests.cs` (`RegisterPowerSettingNotification`, `SystemEvents.PowerModeChanged`, `MessageOnlyWindow`), `MessageOnlyWindow.cs` (pomocnik bez testów: `HWND_MESSAGE`, `PInvoke.PeekMessage`/`DispatchMessage`/`SendMessage`), `SessionEndSignalSourceTests.cs` (`SystemEvents.SessionEnding`), `SystemEventsDisplayChangeSourceTests.cs` (`SystemEvents.DisplaySettingsChanged`). Tylko do odczytu.

## Tasks & Acceptance

**Execution:**
- [x] `refs/heads/trial/gate-fail-proof` -- `git switch -c trial/gate-fail-proof` od HEAD gałęzi ticketu (po commicie planu); zapisz SHA bazy próby.
- [x] `tests/MediaStation.Core.Tests/ExitCodeTests.cs` (gałąź próbna) -- zepsucie próby 1, commit `trial: break ExitCodeTests`, bieg bloku `run` z `ci.yml`, zapis, `git revert --no-edit HEAD`.
- [x] `tests/MediaStation.App.Tests/DataPathsTests.cs` (gałąź próbna) -- zepsucie próby 2, commit `trial: Assert.Skip without the Desktop trait`, bieg `-Ref 2.10-trial-2`, zapis, revert.
- [x] `tools/check-x.ps1` (gałąź próbna) -- zepsucie próby 3, commit `trial: check without a self-test`, bieg `-Ref 2.10-trial-3`, zapis, revert.
- [x] `refs/heads/trial/gate-fail-proof` -- `git switch ticket/2.10-dowod-zepsuty-test-daje-gate-fail-a-ci`, `git branch -D trial/gate-fail-proof`.
- [x] `tools/run-gates.ps1` (tylko bieg) -- bieg kontrolny `-Ref 2.10` na gałęzi ticketu; zapis, w tym `CiWorkflowTests` i wyniki testów czterech plików DW-411 z TRX.
- [x] ten plan -- `## Verification record` z wynikami i commit planu na gałęzi ticketu.

**Acceptance Criteria:**
- Given każda z trzech prób, when biegnie bramka (próba 1 przez blok `run` kroku z `ci.yml`), then raport ma `FAIL dotnet-test`, linię `failed:` z nazwą czerwonego testu z macierzy, ostatnią linię `GATE FAIL` i exit ≠ 0, a plan ma komunikat asercji tego testu (Verify 1).
- Given gałąź ticketu bez zepsucia, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.10`, then ostatnia linia to `GATE PASS`, exit 0, `failed=0 skipped=0`, a w TRX wszystkie testy `CiWorkflowTests` są `Passed` (Verify 2).
- Given koniec dowodu, when biegną `git branch --list "trial/*"`, `git status --short` i `git diff --stat 487472b1baea9005c1c8d7ff8b2a4c3045e1ca42 HEAD -- tests tools .github`, then pierwsze i trzecie są puste, a drugie nie pokazuje plików testów ani `tools/` (Verify 3).
- Given plan, when czyta go Lead, then czerwony workflow na GitHubie ma `not-applicable`, powód `brak pushu w buildzie`, a punkty żywe `not-applicable`, powód `live checks off` (Verify 4).
- Given TRX biegu kontrolnego, when Dev szuka testów `PowerNotificationsHarnessTests`, `SessionEndSignalSourceTests` i `SystemEventsDisplayChangeSourceTests`, then plan wymienia cztery pliki DW-411, ich API Win32, brak cechy `Desktop` (`grep -c 'Trait("Category", "Desktop")'` = 0) i liczbę `Passed` każdej klasy na tej maszynie.

## Implementation Notes

- Dev 2.10 (2026-12-03, ALDER, `B760 Pro RS/D4`). Baza `487472b1baea9005c1c8d7ff8b2a4c3045e1ca42` jest przodkiem HEAD (`git merge-base --is-ancestor`, exit 0). Bez zmian w kodzie ani w planie intencji; dowód to cztery biegi bramki.
- Gałąź próbna `trial/gate-fail-proof` od `73611ef304f743fe4d1c08e7951fefc2305072f7` (HEAD gałęzi ticketu). Commity prób i cofnięcia (`git revert --no-edit HEAD`) są opisane w `## Verification record`. Po dowodzie: `git switch` na gałąź ticketu, `git branch -D trial/gate-fail-proof` (był `bb567fe62c8c29b68ffdee15b143163fad6d49e8`).
- Próba 2: komunikat strażnika L0 wskazuje `DataPathsTests.cs` i linię 49; licznik pominięć dał `skipped=1` (test `DataPathsTests.Trial_skip_in_a_class_without_the_Desktop_trait` ma wynik `NotExecuted` w TRX).
- Próba 1 biegła przez plik `2.10-ci-gate-step.ps1` z dwoma liniami bloku `run` z `ci.yml`: `./tools/run-gates.ps1 -Ref ci` i `if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }`. Jej folder logów to `%TEMP%\mediastation-briefs\ci-gate` (`-Ref ci`; każdy późniejszy bieg `-Ref ci` go nadpisze).
- Granica próby 1: plik biegł przez `pwsh -NoProfile -File`. Runner GitHub z `shell: pwsh` uruchamia krok inaczej (`-command`, `ErrorActionPreference=Stop`, własne `exit $LASTEXITCODE` na końcu). Próba 1 mierzy więc kod wyjścia dwóch linii kroku (1), nie status joba na runnerze. Status joba sprawdza użytkownik po scaleniu.
- Liczby `passed` na bieg: kontrola 5886 testów. Próba 1: 5885 passed + 1 failed = 5886. Próba 2: 5885 passed + 1 failed + 1 skipped = 5887 (nowa metoda). Próba 3: 5885 passed + 1 failed = 5886.
- Próba 2 nie izoluje samego pominięcia, bo ten bieg ma też `failed=1`. Że `skipped>0` samo daje `GATE FAIL` i exit 1, pokazuje przypadek `skipped` w self-teście `tools/run-gates.ps1` (opis w nagłówku skryptu: exit 0 tylko przy `failed=0` i `skipped=0`); ten przypadek biegł w kroku `selftests` biegu kontrolnego (`PASS selftests`).

## Plan Change Log

## Review Triage Log

### 2026-12-03 — Review pass
- verdicts: 12 findings — high 0, medium 0, low 10, false 2, maybe-false 0 (the same finding from two lenses shares one row; lenses reported blind-hunter 8, edge-case-hunter 5, verification-gap 0, intent-alignment a descriptive report)
- findings:
  - `[low]` `[patch]` blind: Auto Run Result stale (`ready-for-dev`, plan stage) — rewritten for the Dev stage in Finalize. Edge-case and intent-alignment reported the same defect (same root cause).
  - `[low]` `[patch]` blind: task checkboxes `- [ ]` while the record shows them done; same finding from edge-case and intent-alignment — all seven marked `- [x]`.
  - `[low]` `[patch]` blind: `lenses_ran` set while the triage log is empty (also intent-alignment) — this log is the triage; no action beyond it.
  - `[low]` `[patch]` blind: skip-only claim not isolated by trial 2 — Implementation Notes now say that the `skipped` self-test case of `run-gates.ps1` shows skip-only red, not trial 2.
  - `[low]` `[patch]` blind and edge-case: trial 1 differs from the GitHub `shell: pwsh` runner; gate-step file content not quoted — both added to Implementation Notes (two lines quoted, boundary named). Intent-alignment noted the same proxy.
  - `[low]` `[patch]` blind: `passed` arithmetic unclear for run 2 — formula per run written in Implementation Notes.
  - `[low]` `[defer]` blind: DW-411 record has no conclusion (L0 guard sees only `Assert.Skip`, not Win32 or `SystemEvents` use; green on ALDER does not show headless safety) — pre-existing gap of the repo, not caused by this change; the plan may not edit `deferred-work.md`; goes to `deferred` in the frontmatter and `Open` in the handoff.
  - `[low]` `[reject]` blind: logs and TRX only in `%TEMP%`, not durable (add SHA-256 or excerpts) — the brief fixes the log place and the record carries paths, SHAs and the key lines; hashing adds work nobody reads.
  - `[false]` `[reject]` blind and edge-case: machine line repeats `B760 Pro RS/D4` — the identification command prints board `B760 Pro RS/D4` and model `B760 Pro RS/D4`; both values are the same on ALDER.
  - `[low]` `[reject]` blind: `ticket: '10'` differs from ref `2.10`, and long sentences against ASD-STE100 — the `ticket` value is the template's id form (`id` 10 in `tickets.py find`), and the sentences come from the plan stage, outside this change.
  - `[low]` `[reject]` intent-alignment: step name `FAIL dotnet-test` versus ticket's `FAIL dotnet`; trial 3 red in `dotnet-test`, not in `CHECKS` — descriptive; both were decided in Design Notes (auto, 2026-12-03) and shown in the record.
  - `[false]` `[reject]` intent-alignment: evidence sits outside the diff (logs, trial commits) — descriptive; the plan lists full SHAs, revert SHAs and log paths, and the trial commits stay in the reflog.

## Design Notes

- Decyzje (auto, 2026-12-03, Plan 2.10): „`FAIL dotnet`” z ticketu to linia `FAIL dotnet-test <s> s` (nazwa kroku w `$stepTable`). Fałszywa asercja w istniejącym teście (`ExitCodeTests`), nie nowy test, bo ticket mówi „psuje jeden test”. `Assert.Skip` w nowej metodzie `DataPathsTests` (klasa App.Tests, którą czyta strażnik L0; jedna metoda daje dokładnie jedno pominięcie). Nazwa `check-x.ps1` z briefu. Próba 1 biegnie przez blok `run` z `ci.yml`, by kod wyjścia kroku joba był zmierzony, nie wywnioskowany. Commit i revert na gałęzi próbnej zamiast `reset --hard`: każda próba ma SHA, a drzewo wraca bez kroku destrukcyjnego.
- Próba 2 łapie wadę dwa razy: strażnik L0 (`failed=1`) i licznik pominięć (`skipped=1`); oba to `GATE FAIL`.
- Budżet: cztery biegi po ok. 15 min, razem ok. 1 h, plus czekanie na mutex przy biegu innej sesji. Biegi idą po kolei (jeden mutex).
- Czerwony workflow na GitHubie: `ci.yml` woła `./tools/run-gates.ps1 -Ref ci` i kończy krok kodem wyjścia skryptu; `CiWorkflowTests` pilnuje obu linii. Bieg na runnerze sprawdza użytkownik po scaleniu (Decision 2026-12-02 (auto), Sofia).
- Stan bazy: 2.7 (`merge_checks`) niescalony, więc dowód nie mówi nic o `merge_checks`.

## Verification

Maszyna planu: ALDER (`B760 Pro RS/D4`, `B760 Pro RS/D4`). Baza `487472b1baea9005c1c8d7ff8b2a4c3045e1ca42`: `git merge-base --is-ancestor` exit 0. Etap plan nie uruchomił pełnego biegu testów (brak logów `2.10-plan-test-<k>.log`).

**Commands:**
- `pwsh -NoProfile -File "$env:TEMP\mediastation-briefs\2.10-ci-gate-step.ps1"` (katalog roboczy: korzeń worktree; plik = dwie linie bloku `run` kroku „Run the gate” z `ci.yml`), na commicie próby 1, wynik do `2.10-dev-test-<k>.log` -- expected: exit ≠ 0, `FAIL dotnet-test`, `failed:` z `ExitCodeTests`, `GATE FAIL`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.10-trial-2` na commicie próby 2, wynik do `2.10-dev-test-<k>.log` -- expected: exit ≠ 0, `failed:` z `DesktopTraitGuardTests.Assert_Skip_is_called_only_in_a_class_with_the_Desktop_trait`, `skipped=1`, `GATE FAIL`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.10-trial-3` na commicie próby 3, wynik do `2.10-dev-test-<k>.log` -- expected: exit ≠ 0, `failed:` z `CheckInventoryTests`, komunikat z `check-x.ps1`, `GATE FAIL`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.10` na gałęzi ticketu, wynik do `2.10-dev-test-<k>.log` -- expected: exit 0, `DOTNET … failed=0 skipped=0`, `CHECKS runs=14 failed=0`, `GATE PASS`; `CiWorkflowTests` i testy trzech klas DW-411 `Passed` w `%TEMP%\mediastation-briefs\2.10-gate\trx`.
- `git branch --list "trial/*"`; `git status --short`; `git diff --stat 487472b1baea9005c1c8d7ff8b2a4c3045e1ca42 HEAD -- tests tools .github` -- expected: puste, bez plików testów i `tools/`, puste.
- `grep -c 'Trait("Category", "Desktop")'` na czterech plikach DW-411 -- expected: 0 w każdym.

**Manual checks (if no CLI):**
- Czerwony bieg `ci.yml` na GitHubie: `not-applicable`, powód `brak pushu w buildzie`; sprawdza go użytkownik po scaleniu.

**Live (not-applicable: live checks off):**
- Brak pozycji żywych; ticket nie uruchamia aplikacji, Edge ani konta. Każda taka pozycja: `not-applicable`, powód `live checks off`.

## Verification record

Maszyna: ALDER (płyta `B760 Pro RS/D4`). Wszystkie biegi z katalogu roboczego w korzeniu worktree. Logi: `%TEMP%\mediastation-briefs\2.10-dev-test-<k>.log` (pierwsza linia to `HEAD=<pełny SHA>`, ostatnia `PWSH_EXIT=<kod>`).

| k | Próba | Polecenie | Commit (pełny SHA HEAD) | Exit | Wynik |
|---|-------|-----------|-------------------------|------|-------|
| 1 | L1: `("Ok", 0)` → `("Ok", 1)` w `ExitCodeTests.cs` | `pwsh -NoProfile -File "$env:TEMP\mediastation-briefs\2.10-ci-gate-step.ps1"` (blok `run` kroku „Run the gate” z `ci.yml`) | `f12e05c7427b62bba95a6ef514faa3e05a83d276` | 1 | `FAIL dotnet-test 101.4 s`; `failed: MediaStation.Core.Tests.ExitCodeTests.Exit_codes_have_exactly_the_pinned_names_and_values`; `DOTNET passed=5885 failed=1 skipped=0 desktopExcluded=110`; `CHECKS runs=14 failed=0 desktopExcluded=30`; `GATE FAIL` |
| 2 | L0: `Assert.Skip` w `DataPathsTests` bez cechy `Desktop` | `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.10-trial-2` | `8e823328e43aa4c78e20fd0ea85fe2db7a7f5cb9` | 1 | `FAIL dotnet-test 100.3 s`; `failed: MediaStation.Core.Tests.DesktopTraitGuardTests.Assert_Skip_is_called_only_in_a_class_with_the_Desktop_trait`; `DOTNET passed=5885 failed=1 skipped=1 desktopExcluded=110`; `CHECKS runs=14 failed=0 desktopExcluded=30`; `GATE FAIL` |
| 3 | L4: `tools/check-x.ps1` bez `-SelfTest` i bez wpisu | `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.10-trial-3` | `ffae1284476080986b7d704127eb874e41b1d506` | 1 | `FAIL dotnet-test 100.4 s`; `failed: MediaStation.Core.Tests.CheckInventoryTests.Every_check_script_of_the_tools_folder_has_a_self_test_or_is_in_the_gate_table_or_is_live_only_and_no_list_keeps_a_check_that_is_gone`; `DOTNET passed=5885 failed=1 skipped=0 desktopExcluded=110`; `CHECKS runs=14 failed=0 desktopExcluded=30`; `GATE FAIL` |
| 4 | Kontrola, gałąź ticketu bez zepsucia | `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.10` | `73611ef304f743fe4d1c08e7951fefc2305072f7` | 0 | `DOTNET passed=5886 failed=0 skipped=0 desktopExcluded=110`; `CHECKS runs=14 failed=0 desktopExcluded=30`; `GATE PASS` |

Komunikaty asercji czerwonych testów (z TRX: `%TEMP%\mediastation-briefs\ci-gate\trx`, `...\2.10-trial-2-gate\trx`, `...\2.10-trial-3-gate\trx`):

- Próba 1: `Assert.Equal() Failure: Collections differ` / `Expected: [Tuple ("Ok", 1), Tuple ("InvalidArguments", 2), Tuple ("AlreadyRunning", 3), Tuple ("ShellStartFailed", 5), Tuple ("ConfigInvalid", 6), ···]` / `Actual:   [Tuple ("Ok", 0), Tuple ("InvalidArguments", 2), ...]` (różnica na pozycji 0).
- Próba 2: `Assert.Skip* (the gate does not see skips, DW-347) is allowed only in a class with [Trait("Category", "Desktop")]:` / `DataPathsTests.cs: class DataPathsTests calls Assert.Skip at line 49 but has no [Trait("Category", "Desktop")]`. Test `DataPathsTests.Trial_skip_in_a_class_without_the_Desktop_trait` ma wynik `NotExecuted` (to `skipped=1`).
- Próba 3: `the tools/check-*.ps1 files and the three sets do not agree:` / `check-x.ps1: has no -SelfTest, is not in the pure-check table of tools/run-gates.ps1 and is not live-only; add a -SelfTest, put it in the table or (by a decision that names it) in the live-only list.` Inne kroki bramki były `PASS` (`CHECKS runs=14 failed=0`).

Cofnięcia prób na gałęzi próbnej (`git revert --no-edit HEAD`): próba 1 `fbb38cb13c75d5e138ddb951280a8f07005e4698`, próba 2 `14d6aa82b8784692a0e5625b5b05698bfd5080c6`, próba 3 `bb567fe62c8c29b68ffdee15b143163fad6d49e8`. Po każdym `git diff --stat 73611ef HEAD -- tests tools` był pusty.

Kontrola (k=4), TRX `%TEMP%\mediastation-briefs\2.10-gate\trx`: wszystkie 48 testów `CiWorkflowTests` `Passed`; to statyczny dowód, że `ci.yml` woła `./tools/run-gates.ps1 -Ref ci` i kończy krok kodem wyjścia skryptu (próba 1 zmierzyła ten kod: 1).

DW-411 (zapis, bez zmian w kodzie), cztery pliki w `tests/MediaStation.App.Tests/`, `grep -c 'Trait("Category", "Desktop")'` = 0 w każdym:

| Plik | API Win32 / systemowe | Cecha `Desktop` | `Passed` w TRX (k=4, ALDER) |
|------|-----------------------|-----------------|------------------------------|
| `PowerNotificationsHarnessTests.cs` | `RegisterPowerSettingNotification`, `SystemEvents.PowerModeChanged`, `MessageOnlyWindow` | 0 | 15 |
| `MessageOnlyWindow.cs` | `HWND_MESSAGE`, `PInvoke.PeekMessage`/`DispatchMessage`/`SendMessage` (pomocnik, bez testów) | 0 | brak testów |
| `SessionEndSignalSourceTests.cs` | `SystemEvents.SessionEnding` | 0 | 9 |
| `SystemEventsDisplayChangeSourceTests.cs` | `SystemEvents.DisplaySettingsChanged` | 0 | 2 |

Stan po dowodzie (HEAD `73611ef304f743fe4d1c08e7951fefc2305072f7`, gałąź `ticket/2.10-dowod-zepsuty-test-daje-gate-fail-a-ci`):

- `git branch --list "trial/*"` → puste (exit 0).
- `git status --short` → tylko ten plan (` M …-plan.md`); brak zmian testów i `tools/`.
- `git diff --stat 487472b1baea9005c1c8d7ff8b2a4c3045e1ca42 HEAD -- tests tools .github` → puste.

Weryfikacja wg AC:

- Verify 1 (trzy próby): `pass`, k=1–3.
- Verify 2 (kontrola `GATE PASS`): `pass`, k=4.
- Verify 3 (gałąź próbna usunięta, drzewo bez zmian testów): `pass`.
- Verify 4: czerwony workflow na GitHubie `not-applicable`, powód `brak pushu w buildzie` (sprawdza użytkownik po scaleniu). Punkty żywe `not-applicable`, powód `live checks off`.
- Komendy `dotnet test` poza bramką nie biegły; test .NET biegły tylko przez krok `dotnet-test` bramki (`--filter "Category!=Desktop"`).

## Auto Run Result

Status: built (Dev 2.10, ALDER, 2026-12-03; baza `487472b1baea9005c1c8d7ff8b2a4c3045e1ca42`).

- Summary: dowód lokalny bez zmian w kodzie. Trzy próby na `trial/gate-fail-proof` dały `GATE FAIL` i exit 1 (L1 fałszywa asercja przez blok `run` z `ci.yml`; L0 `Assert.Skip` bez cechy `Desktop`; L4 `tools/check-x.ps1` bez self-testu i wpisu). Bieg kontrolny na gałęzi ticketu dał `GATE PASS`, exit 0, `DOTNET passed=5886 failed=0 skipped=0`, 48 testów `CiWorkflowTests` `Passed`. Gałąź próbna usunięta, `git branch --list "trial/*"` puste. Szczegóły w `## Verification record`.
- Files changed: tylko ten plan (`## Implementation Notes`, `## Review Triage Log`, `## Verification record`, ten wynik). Zero zmian w `tests/`, `tools/`, `.github/`.
- Review (thorough; 4 soczewki: blind-hunter, edge-case-hunter, verification-gap, intent-alignment): 12 findings — low 10, false 2. Patches applied (6): ten wynik odświeżony, pola wyboru zadań, wzór liczb `passed` na bieg, granica próby 1 wobec runnera GitHub (`shell: pwsh`), dwie linie pliku kroku, wyjaśnienie, że samo pominięcie czerwieni bramkę przez self-test `skipped`. Deferred (1): DW-411 bez wniosku (strażnik L0 widzi tylko `Assert.Skip`; testy Win32/`SystemEvents` bez cechy `Desktop` przechodzą na ALDER, co nie dowodzi, że są bezpieczne na runnerze bez interfejsu). Rejected (5): trwałość logów w `%TEMP%` (low, brak kosztu-zysku), `ticket: '10'` i styl zdań planu (poza zmianą), nazwa kroku `dotnet-test` (decyzja auto), powtórzony `B760 Pro RS/D4` (false: płyta i model mają tę samą wartość), dowody poza diffem (false: SHA i ścieżki w planie).
- Follow-up review recommended: `false` (żaden patch `high`; patche: 6 `low`).
- Verification performed: cztery biegi bramki z `## Verification record` (exit 1, 1, 1, 0); `git branch --list "trial/*"` puste; `git diff --stat 487472b… HEAD -- tests tools .github` puste przed commitem planu; czerwony workflow na GitHubie `not-applicable` (`brak pushu w buildzie`); punkty żywe `not-applicable` (`live checks off`). Etap bez delegatów implementacji; 4 subagenci review.
- Residual risks: próba 1 mierzy kod wyjścia dwóch linii kroku przez `pwsh -File`, nie status joba na runnerze GitHub (sprawdza użytkownik po scaleniu). Dowód biegł na ALDER.
