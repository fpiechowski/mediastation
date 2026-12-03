---
title: 'release.yml woła bramkę zamiast własnych kroków testów'
type: chore
ticket: '9'
created: '2026-12-03'
status: built
baseline_revision: 'a374e0ab0b6d31c64543834b544875bbbf11d37e'
route: full
route_source: pinned
risk: medium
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

- Dev 2.9 (ALDER, 2026-12-03, baza `a374e0ab0b6d31c64543834b544875bbbf11d37e`). Kolejność: najpierw testy (TDD), czerwone na starym `release.yml` (`dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~ReleaseWorkflowTests|FullyQualifiedName~CiWorkflowTests"`: 78 testów, 11 czerwonych), potem `release.yml`, `docs/release.md` i `tools/run-gates.ps1:4`, potem zielone (78 z 78).
- `ReleaseWorkflowTests.cs`: reguły `GateProblems(workflowText, gateScriptText)` i `OrderProblems(workflowText)` w słowniku `Rules`; dwa `[Fact]` pod nowymi nazwami `The_gate_runs_the_tests_and_the_desktop_tests_stay_out` i `The_steps_run_in_the_order_version_gate_package_check_publish`; `[Theory]` na 10 wierszach macierzy; `[Fact]` na mutację bez zmiany (`Replace` rzuca, gdy kotwicy brak; `Assert.NotEqual` na parze tekst workflow i tekst skryptu); `[Theory]` na dziwnych plikach (bez wyjątku). Pomocniki na tekście: `StepsOf`, `Parse`, `Child`, `ScalarOf`, `RunOf`. Pozostałe testy klasy bez zmian; stary pomocnik `IndexOf` usunięty, bo nikt go już nie woła.
- `release.yml`: kroki „Test Core” i „Test web” zastąpił krok „Run the gate” (`./tools/run-gates.ps1 -Ref release` i linia kodu wyjścia), w tym samym miejscu (po setup Node, przed package); komentarz nad krokiem i nagłówek bez tekstów `run-gates`, `dotnet test`, `npm` (komentarz mówi „the gate”). Reszta pliku bez zmian.
- `docs/release.md`: intro (ci.yml robi bramkę przy pushu, release.yml publikuje na tagu); kroki 3 i 4 zastąpił jeden krok bramki; dalsze kroki i „step 7” zmienione na numerację 4-6 i „step 6”.
- `tools/run-gates.ps1`: tylko linia 4 `.SYNOPSIS` („ci.yml and release.yml call it (tickets 8 and 9).”, bez słowa o `merge_checks`).
- Zaskoczenia: pliki są w CRLF, więc edycje szły przez skrypt z konwersją CRLF-LF-CRLF (`python` z aliasu nie działa, użyto `uv run --no-project python -I`). Pierwsza próba biegu bramki z limitem 10 min byłaby za krótka (bramka ok. 11 min na ALDER); zatrzymana i uruchomiona od nowa z limitem 1 h.
- Commity (bez pushu, bez tagu): `94dfe479fb815707f06d070d6207c6803a000cf8` (zmiana) i `a1bd1852c5f1be98ddc5302ff745e4e8a040a19b` (łatki przeglądu).

## Plan Change Log

## Review Triage Log

### 2026-12-03 — Review pass
- verdicts: 18 findings — high 0, medium 0, low 13, false 5, maybe-false 0 (2 zgrupowane wpisy po łatce: filtr `Desktop` — 6 członków, martwy `IndexOf` — 2 członków; 5 odrzuconych `low`, 5 odrzuconych `false`)
- findings:
  - `[false]` `[reject]` Blind 1: tylko pierwsze zadanie jest sprawdzane przez `StepsOf` — istniejący test `One_job_runs_on_a_windows_runner` (`Assert.Single(Keys(jobs))`) wymaga jednego zadania; klucze zadania są w tym tickecie bez zmian (Always).
  - `[low]` `[reject]` Blind 2: macierz nie ma wierszy na wszystkie gałęzie reguł (package po check, brak `-SelfTest`, dwa kroki bramki itd.) — 10 wierszy to kontrakt planu; dodatkowe wiersze to złożoność bez nazwanej szkody dla dzisiejszego pliku.
  - `[low]` `[patch]` Blind 3: kontrola filtra `Desktop` to podciąg całego skryptu, a ten sam tekst stoi w komentarzu `.SYNOPSIS` (`run-gates.ps1:11`) — poprawione w commicie `a1bd185`: reguła czyta wiersz `Name = 'dotnet-test'` tabeli kroków; grupa A.
  - `[low]` `[patch]` Blind 4: martwy pomocnik `IndexOf` obok nowych — usunięty w commicie `a1bd185` (`Steps` i `Run` zostają, woła je reszta klasy; `Keys` istnieje w klasie); grupa B.
  - `[false]` `[reject]` Blind 5: „ci.yml nie jest w diffie, ticket 7 zniknął z listy, nagłówek skryptu zaczyna od 2.4-2.6” — `ci.yml` jest na bazie (`git ls-files .github/workflows/ci.yml`); ticket 7 jest niescalony i plan zakazuje twierdzić, że `merge_checks` już woła bramkę (Never); inna zmiana nagłówka skryptu jest zakazana.
  - `[low]` `[reject]` Blind 6: `docs/release.md` nie opisuje zawartości bramki, mutexu ani czasu — ticket każe jedno zdanie o skrypcie i o powtórzeniu kroku na PC; resztę opisuje nagłówek `run-gates.ps1`.
  - `[false]` `[reject]` Blind 7: krok bramki bez `timeout-minutes` — zadanie ma `timeout-minutes: 60` (bez zmian; ryzyko w DW-410); klucze kroku poza `name` i `run` są zakazane (AD-20).
  - `[low]` `[reject]` Blind 8: podciąg `npm` łapie też komentarz; `.NET` przed Node; `ThrowsAny<Exception>`; grube podłańcuchy w `Expect` — kolejność `.NET`, Node, bramka to Always planu; reszta to ten sam wzór co `CiWorkflowTests`; brak nazwanej szkody.
  - `[low]` `[reject]` Blind 9: teoria „dziwny plik” nie zmienia drugiego argumentu — brak wymagania; wiersz `script-without-desktop-filter` pokrywa błędny skrypt.
  - `[low]` `[patch]` Edge 1: filtr `Desktop` sprawdzany w całym skrypcie, nie w wierszu kroku — grupa A, poprawione.
  - `[low]` `[patch]` Edge 2: wiersz macierzy zamienia wszystkie wystąpienia filtra, więc ukrywa, że reguła przepuszcza komentarz — grupa A: mutacja `BreakDotnetTestFilter` zmienia tylko wiersz `dotnet-test` (komentarz zostaje), test jest czerwony bez nowej reguły.
  - `[low]` `[reject]` Edge 3: `OwnTestText` nie łapie `npx`, `pnpm`, `yarn`, `NPM` — domysł o przyszłej zmianie; lista słów to kontrakt planu, a regex dodaje złożoność.
  - `[low]` `[patch]` Edge 4: `IndexOf` jest martwy po usunięciu starego testu kolejności — grupa B, usunięty.
  - `[low]` `[patch]` Edge 5: plan mówi, że reguła sprawdza linię 104, a sprawdza cały plik — grupa A, reguła czyta teraz wiersz `dotnet-test`.
  - `[low]` `[patch]` Verification Gap: filtr w komentarzu `.SYNOPSIS` spełnia regułę, mimo że `RunGatesScriptTests` pilnuje filtra w kroku — grupa A (reguła po łatce czyta ten sam wiersz co `RunGatesScriptTests`).
  - `[false]` `[reject]` Intent 1: zakres testów większy niż „dwa testy” — plan (Always i Design Notes) ustala reguły i teorię na zepsutych kopiach według `CiWorkflowTests`; to decyzja planu, nie rozbieżność.
  - `[false]` `[reject]` Intent 2: `docs/release.md` zmienione szerzej niż „jedno zdanie” — Always każe zastąpić kroki 3 i 4 jednym krokiem i przenumerować; bez tego dokument by kłamał.
  - `[low]` `[patch]` Intent 3: oczekiwanie „skrypt wyklucza `Desktop`” testowane tekstem, który może spełnić komentarz — grupa A; że test nie biegnie na runnerze (DW-381), jest poza zakresem (zakaz biegu na GitHubie, Never), a lokalny `GATE PASS` pokazuje bieg testów App bez `Desktop`.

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

**Zapis biegu (Dev 2.9, ALDER, 2026-12-03):**
- Pętla TDD: `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~ReleaseWorkflowTests|FullyQualifiedName~CiWorkflowTests"` — przed zmianą `release.yml`: exit 2, 11 czerwonych z 78 (wiersze teorii i oba zmienione `[Fact]`); po zmianie: exit 0, 78 z 78. Po łatce przeglądu (z `RunGatesScriptTests`): exit 0, 88 z 88.
- `grep -n -E "run-gates|dotnet test|npm" .github/workflows/release.yml` — exit 0, dwa trafienia: linia 53 `./tools/run-gates.ps1 -Ref release` i linia 46 `cache: npm`.
- `grep -rn -i -E "only CI|will call it" .github/workflows/release.yml docs/release.md tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs tools/run-gates.ps1` — exit 1, brak trafień.
- `grep -n "tools/run-gates.ps1" docs/release.md` — exit 0, trafienie w kroku 3 sekcji „What the workflow does”; lista kroków nie ma `npm` ani `MediaStation.Core.Tests`.
- Bieg 1 (przed przeglądem): `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.9 *> C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\2.9-dev-test-1.log` — exit 0 na commicie `94dfe479fb815707f06d070d6207c6803a000cf8`; `DOTNET passed=5886 failed=0 skipped=0 desktopExcluded=110`, `CHECKS runs=14 failed=0 desktopExcluded=30`, `GATE PASS`; w TRX (`%TEMP%\mediastation-briefs\2.9-gate\trx`) `ReleaseWorkflowTests` 30 z 30 `Passed` (w tym 10 wierszy teorii), `CiWorkflowTests` 48 z 48 `Passed`.
- Bieg 2 (po łatkach przeglądu, wersja końcowa): to samo polecenie, log `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\2.9-dev-test-2.log` — exit 0 na commicie `a1bd1852c5f1be98ddc5302ff745e4e8a040a19b`; `DOTNET passed=5886 failed=0 skipped=0 desktopExcluded=110`, `CHECKS runs=14 failed=0 desktopExcluded=30`, `GATE PASS`; `ReleaseWorkflowTests` 30 z 30 i `CiWorkflowTests` 48 z 48 `Passed`. Czerwone testy: brak w obu biegach.
- Audyt macierzy I/O: każdy z 10 wierszy teorii `A_broken_copy_of_release_yml_is_reported_by_the_rule_for_it` ma wynik `Passed` w TRX; wiersz „Plik zgodny” pokrywają dwa zmienione `[Fact]`.
- Punkty żywe i bieg `release.yml` na tagu: `not-applicable` (powody jak wyżej: `live checks off`, `tag publikuje GitHub Release (decyzja użytkownika)`). Verify 5 (lokalny `GATE PASS`) spełniony biegiem 2.

## Auto Run Result

Status: built (Dev 2.9, ALDER, 2026-12-03; baza `a374e0ab0b6d31c64543834b544875bbbf11d37e`; commity `94dfe479fb815707f06d070d6207c6803a000cf8` i `a1bd1852c5f1be98ddc5302ff745e4e8a040a19b`).

- Zmiana: `release.yml` woła `./tools/run-gates.ps1 -Ref release` zamiast kroków „Test Core” i „Test web” (treść DW-381); dwa testy `ReleaseWorkflowTests` to reguły na tekście z teorią na 10 zepsutych kopiach; stary tekst „only CI” poprawiony w `release.yml`, `docs/release.md`, `ReleaseWorkflowTests.cs` i `run-gates.ps1:4` (treść DW-412). Statusu DW-381 i DW-412 w `deferred-work.md` nie zmieniono: zamyka je Lead po scaleniu.
- Pliki: `.github/workflows/release.yml` (krok bramki, nagłówek); `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` (reguły, teoria, summary); `docs/release.md` (intro i lista kroków 1-6); `tools/run-gates.ps1` (tylko linia 4); ten plan.
- Przegląd (thorough, 4 soczewki: blind-hunter, edge-case-hunter, verification-gap, intent-alignment): 18 ustaleń — 2 zgrupowane patche, oba `low` (A: reguła filtra `Desktop` czyta wiersz `dotnet-test`, 6 ustaleń; B: usunięty martwy `IndexOf`, 2 ustalenia), odroczone 0, odrzucone 10 (5 `false`, 5 `low`) z powodami w `## Review Triage Log`.
- Weryfikacja: patrz `## Verification` (zapis biegu): bramka `GATE PASS` dwa razy, drugi bieg na końcowym commicie kodu; wszystkie testy `ReleaseWorkflowTests` i `CiWorkflowTests` `Passed`.
- `followup_review_recommended`: false (patche tego przebiegu: 2 `low`, 0 `high`, 0 `medium`).
- Ryzyka resztkowe (sprawdza dopiero bieg na GitHubie, bez zmian względem planu): czas bramki na runnerze (ok. 11-15 min na ALDER; zadanie ma 60 min z package; DW-410); testy App bez cechy `Desktop` z API Win32 biegną teraz też przed publikacją (DW-411); pierwszy bieg `ci.yml` po pushu pokaże oba przed pierwszym tagiem. `release.yml` nie sprawdza już, że testy Core budują się w `-c Release`; build Release robi `tools/package.ps1`.
- Delegaci: cztery sesje przeglądu (blokujące, wg kroku 4): Blind Hunter, Edge Case Hunter, Verification Gap, Intent Alignment. Implementacja i łatki: ta sesja.
