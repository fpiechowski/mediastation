---
title: 'release.yml woła bramkę zamiast własnych kroków testów'
type: chore
ticket: '9'
created: '2026-12-03'
status: ready-for-dev
baseline_revision: 'a374e0ab0b6d31c64543834b544875bbbf11d37e'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** `release.yml` ma własną listę testów (krok „Test Core” tylko z `MediaStation.Core.Tests` i krok „Test web”), inną niż bramka `tools/run-gates.ps1` w `ci.yml` (AD-20, R10). Testy App bez cechy `Desktop` nie biegną przed publikacją (DW-381), a tekst „The only CI of the project” jest nieaktualny po `ci.yml` (DW-412).

**Approach:** Kroki „Test Core” i „Test web” zastępuje jeden krok bramki `./tools/run-gates.ps1 -Ref release` z linią kodu wyjścia, w tym samym miejscu (po setup Node, przed package). Dwa testy `ReleaseWorkflowTests` stają się funkcjami reguł na tekście (wzór `CiWorkflowTests`) z teorią na zepsutych kopiach; komentarze i `docs/release.md` mówią, że publikację robi `release.yml`, a bramkę przy pushu `ci.yml`.

## Boundaries & Constraints

**Always:**
- Krok bramki w `release.yml`: klucze tylko `name` i `run`; `run` to dokładnie dwie linie: `./tools/run-gates.ps1 -Ref release` i `if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }`. Bez innych parametrów bramki (ten sam zestaw co lokalnie i w `ci.yml`, AD-20).
- Kolejność kroków: checkout, wersja z tagu (`id: version`), setup .NET, setup Node, bramka, package, check package, publish (ostatni). Setup Node stoi przed bramką (cel `BuildWeb` woła `npm`; self-testy wołają `node`, DW-217).
- Żaden `run` w `release.yml` nie ma `dotnet test`, słowa `npm`, `MediaStation.Core.Tests` ani `MediaStation.App.Tests`; żaden krok nie ma `working-directory`.
- Komentarze w `release.yml` po angielsku (STE) i bez tekstów `run-gates`, `dotnet test` i `npm`, bo Verify (2) to `grep` całego pliku (komentarz mówi „the gate”, AD-20).
- Reszta `release.yml` bez zmian: wyzwalacz `v*`, `permissions: contents: write`, `timeout-minutes: 60`, `defaults.run.shell: pwsh`, wersje akcji (`CiWorkflowTests` czyta je z `release.yml`), kroki wersji, package, check (z `-SelfTest` przed `-Zip`) i publish.
- Każda nowa reguła testu to funkcja na tekście, która zwraca listę problemów; ta sama funkcja sprawdza plik i zepsute kopie. Mutacja, która nic nie zmieniła, to FAIL testu (`Assert.NotEqual`).
- Nagłówek `release.yml`, `docs/release.md:3-4` i `<summary>` `ReleaseWorkflowTests`: `release.yml` to workflow publikacji na tagu; bramka przy każdym pushu i PR to `ci.yml` (AD-20). `tools/run-gates.ps1:4` w czasie teraźniejszym dla `ci.yml` i `release.yml` (DW-412).
- `docs/release.md`, sekcja „What the workflow does”: kroki 3 i 4 zastępuje jeden krok bramki z jednym zdaniem, że to `tools/run-gates.ps1` i że to samo polecenie powtarza ten krok na PC; numery dalszych kroków i odwołanie „step 7” w akapicie pod listą idą za nową numeracją.

**Never:**
- Tag `v<semver>`, push, bieg `release.yml` lub `ci.yml` na GitHubie (tag publikuje GitHub Release, decyzja użytkownika).
- Zmiany w `ci.yml`, `CiWorkflowTests.cs`, w kodzie `tools/run-gates.ps1` (tylko linia 4 komentarza `.SYNOPSIS`), w `_bmad/custom/fp-lead-core.toml`, `AGENTS.md`, `.agents/skills/*`.
- Zależność od treści ticketu 2.7 (`merge_checks`, niescalony): tekst nie mówi, że `merge_checks` już woła bramkę.
- Krok wersji Edge w `release.yml` (bramka nie ma jeszcze kroku Edge), zmiana `timeout-minutes`, nowe akcje, `concurrency`, artefakty.
- Zmiana statusu DW-381 i DW-412 w `deferred-work.md`: zamyka je Lead po scaleniu (wzór `ff333bc`).

## I/O & Edge-Case Matrix

Wiersze teorii `A_broken_copy_of_release_yml_is_reported_by_the_rule_for_it` w `ReleaseWorkflowTests` (zepsuta kopia tekstu w pamięci; reguła `Gate` = `GateProblems(workflow, gateScript)`, reguła `Order` = `OrderProblems(workflow)`):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Plik zgodny | `release.yml` i `tools/run-gates.ps1` z repo | `Gate` i `Order`: zero problemów | No error expected |
| `no-gate` | krok bramki usunięty | `Gate` zgłasza brak `./tools/run-gates.ps1` | test oczekuje problemu |
| `own-dotnet-test` | dodany krok `run: dotnet test --project tests/MediaStation.App.Tests/...` | `Gate` zgłasza własny krok testów | test oczekuje problemu |
| `own-npm` | dodany krok z `working-directory: web` i `run: npm test` | `Gate` zgłasza `npm` i `working-directory` | test oczekuje problemu |
| `gate-extra-switch` | `-Ref release` → `-Ref release -StepTimeoutMinutes 5` | `Gate` zgłasza inne wywołanie bramki | test oczekuje problemu |
| `gate-no-exit-code` | linia `if ($LASTEXITCODE ...` kroku bramki usunięta | `Gate` zgłasza brak kodu wyjścia | test oczekuje problemu |
| `gate-continue-on-error` | `continue-on-error: true` w kroku bramki | `Gate` zgłasza klucz spoza `name`, `run` | test oczekuje problemu |
| `gate-after-package` | krok bramki przeniesiony za krok package | `Order` zgłasza bramkę po package | test oczekuje problemu |
| `gate-before-node` | krok bramki przeniesiony przed setup Node | `Order` zgłasza bramkę przed setup Node | test oczekuje problemu |
| `publish-not-last` | dodany krok `run: Write-Host done` za publish | `Order` zgłasza publish nie na końcu | test oczekuje problemu |
| `script-without-desktop-filter` | w tekście `run-gates.ps1` `--filter "Category!=Desktop"` zmienione na `--filter "Category!=None"` | `Gate` zgłasza bramkę bez wykluczenia `Desktop` | test oczekuje problemu |

</intent-contract>

## Code Map

- `.github/workflows/release.yml:48-62` -- kroki „Test Core” (z komentarzem w linii 48) i „Test web” do zastąpienia jednym krokiem bramki; linie 1-3 nagłówek („The only CI of the project” w linii 2). Reszta pliku bez zmian.
- `.github/workflows/ci.yml:55-59` -- wzór kroku bramki (`./tools/run-gates.ps1 -Ref ci` + linia kodu wyjścia, komentarz „no parameter besides -Ref”). Tylko do odczytu.
- `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- zmieniają się `The_steps_run_in_the_order_version_tests_package_check_publish` (66-91) i `The_core_tests_run_and_the_app_tests_do_not` (109-116) oraz `<summary>` (7-11, „the only CI” w linii 8). Pomocniki `Get`, `Keys`, `Scalar`, `Run`, `Steps`, `FindRepoRoot` czytają plik; nowe reguły potrzebują wersji na tekście (np. `Load(string text)` przez `YamlStream` na `StringReader`). Pozostałe testy klasy bez zmian.
- `tests/MediaStation.Core.Tests/CiWorkflowTests.cs` -- wzór: słownik reguł, `AssertClean`, `Break(row, text)` z zamianą tekstu z kotwicą (`Replace` rzuca, gdy kotwicy brak), `Expect(row)`, `A_mutation_that_changes_nothing_is_a_test_failure`, normalizacja do LF przed kotwicami, `StepProblems` (dokładne wywołanie bramki, lista kluczy kroku). Kopiuj potrzebne pomocniki jako prywatne metody `ReleaseWorkflowTests`; nie zmieniaj `CiWorkflowTests`. Jego `ActionProblems` czyta wersje akcji z `release.yml`, więc te wersje zostają.
- `tools/run-gates.ps1:4` -- zdanie „The merge check, ci.yml and release.yml will call it (tickets 7 to 10).” → czas teraźniejszy dla `ci.yml` i `release.yml` (tickety 8 i 9); o `merge_checks` bez twierdzenia, że już woła (ticket 7 niescalony). Linia 104 (`$stepTable`, krok `dotnet-test`: `test MediaStation.slnx --filter "Category!=Desktop"`) to tekst, który reguła `Gate` sprawdza w skrypcie. Kodu nie zmieniaj.
- `docs/release.md:3-4` (zdanie „It is the only CI of the project.”) i `:17-30` (lista kroków 1-7, akapit „step 7 fails”) -- do zmiany według Always.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:4188` (DW-381) i `:4482` (DW-412) -- tylko do odczytu; plan podaje je jako zamknięte przez ten ticket po scaleniu.

## Tasks & Acceptance

**Execution:**
- [ ] `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- dodaj reguły `GateProblems(string workflowText, string gateScriptText)` i `OrderProblems(string workflowText)` według Always; dwa zmienione `[Fact]` wołają je na plikach z repo pod nowymi nazwami `The_gate_runs_the_tests_and_the_desktop_tests_stay_out` i `The_steps_run_in_the_order_version_gate_package_check_publish` (reguła `Order` zachowuje sprawdzenie `-SelfTest` przed `-Zip` i publish na końcu); dodaj `[Theory]` na wierszach macierzy I/O i `[Fact]` na mutację bez zmiany; popraw `<summary>` -- napisz najpierw, czerwone na obecnym `release.yml`.
- [ ] `.github/workflows/release.yml` -- kroki „Test Core” i „Test web” z komentarzem zastąp krokiem „Run the gate” według Always, z komentarzem (AD-20: ten sam zestaw co `ci.yml` i PC, testy z cechą `Desktop` zostają poza nim); popraw nagłówek (linia 2).
- [ ] `docs/release.md` -- linie 3-4 i lista kroków według Always (angielski, STE).
- [ ] `tools/run-gates.ps1` -- tylko linia 4 `.SYNOPSIS` (DW-412).

**Acceptance Criteria:**
- Given drzewo z tym ticketem, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.9` (jego krok `dotnet-test` to jedyny pełny bieg `dotnet test MediaStation.slnx --filter "Category!=Desktop"`), then ostatnia linia to `GATE PASS`, exit 0, `skipped=0`, a w TRX są jako `Passed` wszystkie testy `ReleaseWorkflowTests`, w tym dwa zmienione i każdy wiersz teorii (Verify 1 i 5).
- Given `release.yml`, when biegnie `grep -n -E "run-gates|dotnet test|npm" .github/workflows/release.yml`, then trafienia to tylko linia `./tools/run-gates.ps1 -Ref release` i linia `cache: npm` kroku setup Node; brak `dotnet test`, `npm ci`, `npm run`, `npm test` (Verify 2).
- Given drzewo z tym ticketem, when biegnie `grep -rn -i -E "only CI|will call it" .github/workflows/release.yml docs/release.md tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs tools/run-gates.ps1`, then brak trafień, exit 1 (Verify 3, DW-412).
- Given `docs/release.md`, when biegnie `grep -n "tools/run-gates.ps1" docs/release.md`, then jest trafienie w sekcji „What the workflow does”, a lista kroków nie wymienia `npm` ani `MediaStation.Core.Tests` (Verify 4).
- Given `ci.yml` bez zmian, when biegnie ten sam bieg bramki, then wszystkie testy `CiWorkflowTests` są `Passed` (wersje akcji w `release.yml` bez zmian).

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

- Decyzje (auto, 2026-12-03, Plan 2.9): `-Ref release` (folder logów `release-gate`, wzór `-Ref ci`); dwa zmienione testy dostają nowe nazwy, bo stare mówią o krokach, których już nie ma; nowe reguły i teoria na zepsutych kopiach według wzoru `CiWorkflowTests` (brief: `ci.yml` i `CiWorkflowTests` to wzór); `timeout-minutes: 60` bez zmian (ticket: „reszta bez zmian”, ryzyko w DW-410); DW-381 i DW-412 zamyka Lead po scaleniu; zdanie w `run-gates.ps1:4` nie twierdzi, że `merge_checks` już woła bramkę (2.7 niescalony).
- `release.yml` traci sprawdzenie, że testy Core budują się w `-c Release`; build Release robi i tak `tools/package.ps1` (publish), więc błąd kompilacji Release nadal zatrzymuje publikację przed `gh release`.
- Ryzyka resztkowe (sprawdza dopiero bieg na GitHubie): czas bramki na runnerze nieznany (bramka ok. 15 min na ALDER; job ma 60 min razem z package; DW-410); testy App bez cechy `Desktop` z API Win32 biegną teraz także przed publikacją (DW-411); pierwszy bieg `ci.yml` po pushu pokaże oba przed pierwszym tagiem.

## Verification

Maszyna planu: ALDER (`B760 Pro RS/D4`, `B760 Pro RS/D4`). Baza `a374e0ab0b6d31c64543834b544875bbbf11d37e`: `git merge-base --is-ancestor` exit 0. Etap plan nie uruchomił pełnego biegu testów (brak logów `2.9-plan-test-<k>.log`).

**Commands:**
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~ReleaseWorkflowTests|FullyQualifiedName~CiWorkflowTests"` -- expected: exit 0; tylko pętla TDD (czerwone na starym `release.yml`, potem zielone), nie zapis dowodu.
- `grep -n -E "run-gates|dotnet test|npm" .github/workflows/release.yml` -- expected: dwa trafienia (linia bramki i `cache: npm`).
- `grep -rn -i -E "only CI|will call it" .github/workflows/release.yml docs/release.md tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs tools/run-gates.ps1` -- expected: brak trafień, exit 1.
- `grep -n "tools/run-gates.ps1" docs/release.md` -- expected: co najmniej jedno trafienie, exit 0.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.9 *> "$env:TEMP\mediastation-briefs\2.9-dev-test-<k>.log"` -- expected: exit 0, `DOTNET … failed=0 skipped=0`, `CHECKS … failed=0`, `GATE PASS`. Zapisz polecenie, exit, pełny SHA commitu, linie `DOTNET`/`CHECKS`/`GATE`, ścieżkę logu, liczbę testów `ReleaseWorkflowTests` i `CiWorkflowTests` w TRX (`%TEMP%\mediastation-briefs\2.9-gate\trx`) i nazwę każdego czerwonego testu.

**Manual checks (if no CLI):**
- Bieg `release.yml` na tagu: `not-applicable`, powód `tag publikuje GitHub Release (decyzja użytkownika)`.

**Live (not-applicable: live checks off):**
- Brak pozycji żywych w tym tickecie; ticket nie uruchamia aplikacji, Edge ani konta. Każda taka pozycja: `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: ready-for-dev (Plan 2.9, ALDER, 2026-12-03; baza `a374e0ab0b6d31c64543834b544875bbbf11d37e`). Halt po planowaniu (brief: `Halt after planning.`).

- Plan: `release.yml` woła `./tools/run-gates.ps1 -Ref release` zamiast kroków „Test Core” i „Test web” (zamyka DW-381); dwa testy `ReleaseWorkflowTests` jako reguły na tekście z teorią na 10 zepsutych kopiach (wzór `CiWorkflowTests`); DW-412 w zakresie (`release.yml:2`, `docs/release.md:4`, `ReleaseWorkflowTests.cs:8`, `run-gates.ps1:4`).
- Decyzje (auto) w Design Notes: `-Ref release`, nowe nazwy dwóch testów, `timeout-minutes` bez zmian, DW-381 i DW-412 zamyka Lead po scaleniu, brak zależności od ticketu 2.7.
- Render skilla dał `[WinError 5]`; ponowiony przez `tools/render-skill-retry.py` (AGENTS.md). Etap plan nie uruchomił pełnego biegu testów. Delegaci: brak.
