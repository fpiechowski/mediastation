---
title: 'Bramka krótsza: RunGatesSelfTestTests w częściach równoległych'
type: refactor
ticket: 30
created: '2026-12-05'
status: built
baseline_revision: '4bf6d132ebe0372f3e5c27bfa732ae8c7241e202'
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
deferred:
  - summary: >-
      Cases with a time limit (step-timeout, mutex-wait, mutex-timeout, logdir-locked) may fail on a slower or more loaded machine than ALDER when six parts run side by side.
    evidence: |-
      Edge Case Hunter: six pwsh process trees run beside the other test classes. On ALDER (20 threads) no case failed in the gate run 3.30-dev-1 (longest part 88 s) nor in two full self-tests run at once. What would settle it: a gate run on the CI runner or on UM760 with the same code.
    location: >-
      tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs (RunGatesSelfTestPart1Tests..Part6Tests)
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** Test xUnit `RunGatesSelfTestTests.The_self_test_of_the_gate_exits_0_and_prints_SELFTEST_PASS` uruchamia `tools/run-gates.ps1 -SelfTest` (49 przypadków) w jednym procesie, szeregowo. Ten jeden test wyznacza czas kroku `dotnet-test` bramki (bramka scalająca 3.29 na ALDER: test 310,7 s, krok 321,0 s, suma kroków ok. 1210 s = 20,2 min; baza 17 min, limit 19 min; retro G1, R2).

**Approach:** Skrypt bramki dostaje przełącznik części self-testu: `-SelfTestPart k -SelfTestParts n` wybiera przypadki, których pozycja (od 0) modulo `n` jest równa `k-1`, a `-SelfTestList` wypisuje wybrane nazwy bez uruchamiania dzieci. Test xUnit dzieli się na 6 klas części (każda klasa xUnit to osobna kolekcja, więc biegną równolegle) i jedną klasę pokrycia, która pada, gdy części gubią albo powtarzają przypadek. Przypadki self-testu i ich asercje zostają bez zmian.

## Boundaries & Constraints

**Always:**
- 49 przypadków `$cases` w `Invoke-SelfTest` zostaje: te same nazwy, ta sama kolejność, te same pola i asercje. Zmienia się tylko wybór przypadków do biegu i linia podsumowania biegu części.
- `-SelfTest` bez nowych parametrów działa jak dziś: wszystkie przypadki, ostatnia linia `SELFTEST PASS (49 cases)` albo `SELFTEST FAIL (49 cases)`, kod 0 albo 1.
- Linia `if ($SelfTest) { exit (Invoke-SelfTest) }` zostaje dosłownie (szukają jej `RunGatesScriptTests` w liniach 92 i 355). `Invoke-SelfTest` czyta nowe parametry ze skryptu, tak jak dziś czyta `$pureCheckTable`.
- Każda część to osobny proces `pwsh` (jak dziś jeden), z własnym folderem `run-gates-selftest-<guid>` i własnymi mutexami przypadków (już dziś unikalne), więc części nie dzielą stanu.
- `tools/run-gates.ps1` i pliki testów C#: ASCII, CRLF, bez BOM. Kod, komentarze, nazwy testów i wyjście skryptu po angielsku, ASD-STE100.
- Testy .NET tylko z `--filter "Category!=Desktop"`, raz (ponownie tylko po zmianie kodu). Całe wyjście każdego pełnego biegu testów do pliku logu (Verification).

**Never:**
- Bez nowego kroku bramki, bez wiersza w `$stepTable`, bez zmiany raportu bramki (`DOTNET`, `RUNNER`, `CHECKS`, `MAP`, `DOTNET-SDK`, `GATE`) i jej werdyktu.
- Bez zmiany tego, co sprawdza self-test: bez zmian w `Get-StubScript`, w polach przypadków, w pętli asercji (linie 1260–1311) i w krokach bramki.
- Bez `[Theory]` po częściach w jednej klasie: xUnit v3 uruchamia wiersze jednej klasy szeregowo.
- Bez `xunit.runner.json`, `[Collection]`, `CollectionBehavior` i zmian w innych projektach testów.
- Bez zmian w architekturze (AD-20, AD-22), ADR, `AGENTS.md`, `_bmad/custom/`, `.github/`, `tools/coverage-map.json`, w opisie ticketu i polach trackera; bez narzędzi trackera. Bez naprawy DW-429..DW-433.
- Bez żywego checku, aplikacji, Edge z oknem i konta Netflix.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| cały self-test (bez zmiany) | `run-gates.ps1 -SelfTest` w 5.1 i w `pwsh` | 49 linii `PASS selftest <case>`, ostatnia linia `SELFTEST PASS (49 cases)`, kod 0 | — |
| lista całości | `-SelfTest -SelfTestList` | 49 linii `SELFTEST-CASE <case>` w kolejności `$cases`, potem `SELFTEST LIST (49 cases)`, kod 0; żadne dziecko nie startuje (bieg w kilka sekund) | — |
| lista części | `-SelfTest -SelfTestList -SelfTestPart 1 -SelfTestParts 6` | linie `SELFTEST-CASE` przypadków o pozycjach 0, 6, 12, …, 48 (9 przypadków, pierwszy `all-pass`), potem `SELFTEST LIST (9 cases, part 1 of 6)`, kod 0; części 2–6 mają po 8 przypadków | — |
| bieg części | `-SelfTest -SelfTestPart k -SelfTestParts 6` | tylko przypadki części `k`, każdy z linią `PASS selftest <case>`; ostatnia linia `SELFTEST PASS (<m> cases, part <k> of 6)`, kod 0 | przypadek czerwony: `FAIL selftest <case>` z problemami (jak dziś), `SELFTEST FAIL (<m> cases, part <k> of 6)`, kod 1 |
| część poza zakresem | `-SelfTest -SelfTestPart 7 -SelfTestParts 6` (także z `-SelfTestList`) | `SELFTEST FAIL (the part 7 is not in 1..6)`, kod 1, żadne dziecko nie startuje | — |
| `-SelfTestPart 0` | domyślna wartość | wszystkie przypadki (wartość `-SelfTestParts` bez znaczenia) | — |
| części gubią albo powtarzają przypadek | sztuczne dane w teście C# (brak przypadku w każdej części; przypadek w dwóch częściach; przypadek dwa razy w jednej części; nazwa spoza listy) | funkcja sprawdzenia podziału zwraca problem z nazwą przypadku; test pokrycia na prawdziwych listach pada z tą samą wiadomością | — |

</intent-contract>

## Code Map

Numery linii na `4bf6d132ebe0372f3e5c27bfa732ae8c7241e202`. Maszyna planu: ALDER (`ALDER`, płyta B760 Pro RS/D4, model B760 Pro RS/D4, Windows 11 Home; i7-12700F, 12 rdzeni, 20 wątków).

- `tools/run-gates.ps1` (1408 linii, ASCII, CRLF, bez BOM):
  - Blok pomocy: akapit `-SelfTest runs this script as a child process ...` 108–109 (dopisać zdanie o częściach); `.PARAMETER SelfTest` 128–129 i `.PARAMETER StubCase` 131–132 (wzór: „For -SelfTest only: ...”); dodać `.PARAMETER SelfTestPart`, `.PARAMETER SelfTestParts`, `.PARAMETER SelfTestList` po `StubCase`; `.EXAMPLE` 137–138 (dodać przykład części).
  - `param(...)` 140–148: po `[string]$StubCase = ''` dodać `[ValidateRange(0, 64)][int]$SelfTestPart = 0`, `[ValidateRange(1, 64)][int]$SelfTestParts = 1`, `[switch]$SelfTestList`.
  - `Invoke-SelfTest` 1129: tablica `$cases` 1133–1210 (49 przypadków, bez zmiany); po niej (przed `$base` w linii 1211) sprawdzenie zakresu, filtr modulo i tryb listy (Design Notes). Pętla 1215–1322 bez zmiany. Linia podsumowania 1327: z częścią dodać `, part <k> of <n>` w nawiasie.
  - `if ($SelfTest) { exit (Invoke-SelfTest) }` 1331: bez zmiany.
- `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` (111 linii): dziś jedna klasa z jednym `[Fact]`, `MinimumCases = 49` (16), `Limit` 15 min (18), start `pwsh` z `ProcessStartInfo` i `ArgumentList` (24–45), odczyt strumieni po `WaitForExit` (47–61), `Describe` (72–97), `FindRepoRoot` (99–110). Kod startu, odczytu, `Describe` i `FindRepoRoot` przenieść do wspólnego pomocnika i użyć ponownie; komentarz z historią liczby przypadków (14–15) zostaje, z nowym wpisem „ticket 3.30”.
- Tylko czytane: `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` (testy tekstu skryptu: `Name = '<case>'` raz w skrypcie, literał `if ($SelfTest) { exit (Invoke-SelfTest) }`, funkcja `Invoke-SelfTest` bez `run-all-check-selftests`); `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` (xUnit v3 `xunit.v3` 4.0.2, Microsoft Testing Platform z `global.json`; brak `xunit.runner.json`, więc kolekcja na klasę i `maxParallelThreads` = liczba wątków).
- Konsumenci (bez zmian): krok `dotnet-test` bramki (`$stepTable`, linia 166) uruchamia cały `MediaStation.slnx` z `--filter "Category!=Desktop"`; `tools/coverage-map.json` i `DesktopTraitGuardTests` nie znają nazwy `RunGatesSelfTestTests` (sprawdzone `grep`).

## Tasks & Acceptance

**Execution:**
- [ ] `tools/run-gates.ps1` (`param`, `Invoke-SelfTest`, blok pomocy) -- trzy nowe parametry; po `$cases`: część poza zakresem → linia `SELFTEST FAIL (the part <k> is not in 1..<n>)` i `return 1`; `-SelfTestPart` > 0 → filtr modulo; `-SelfTestList` → linie `SELFTEST-CASE <case>`, linia `SELFTEST LIST (<m> cases[, part <k> of <n>])`, `return 0`; linia podsumowania z częścią; komentarz (ticket 3.30, retro R2); pomoc i przykład -- wybór części w skrypcie, jedno źródło listy przypadków.
- [ ] `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` -- (a) wspólny pomocnik `RunGatesSelfTest` (internal static): `PartCount = 6`, `MinimumCases = 49`, `Limit` 15 min, `Run(params string[] extraArguments)` (start `pwsh` jak dziś, zwraca kod i linie), `ListCases(int part)` (bieg z `-SelfTestList`, zwraca nazwy z linii `SELFTEST-CASE `), `FindPartitionProblems(IReadOnlyList<string> all, IReadOnlyList<IReadOnlyList<string>> parts)` (czysta funkcja: brak, powtórzenie w dwóch częściach, powtórzenie w jednej części, nazwa spoza listy, pusta część), `Describe`, `FindRepoRoot`. (b) `public abstract class RunGatesSelfTestPartTests` z `public abstract int Part { get; }` i jednym `[Fact] The_part_of_the_self_test_of_the_gate_exits_0_and_runs_each_of_its_cases_once`: lista części, potem bieg części; asercja: kod 0, linia `SELFTEST PASS (<m> cases, part <Part> of 6)` z `m` = liczba nazw listy, zbiór nazw z linii `PASS selftest <case>:` równy liście, każda nazwa raz; wiadomość błędu z `Describe`. (c) sześć klas `public sealed class RunGatesSelfTestPart1Tests` … `RunGatesSelfTestPart6Tests : RunGatesSelfTestPartTests` z `Part => 1` … `6`. (d) `public class RunGatesSelfTestTests` z `[Fact] The_parts_of_the_self_test_run_every_case_of_the_gate_exactly_once` (lista całości ≥ `MinimumCases` i bez powtórzeń; listy części 1..6; `FindPartitionProblems` pusta; klasy części z refleksji, nieabstrakcyjne pochodne `RunGatesSelfTestPartTests`, mają `Part` dokładnie 1..`PartCount`; `-SelfTestPart 7 -SelfTestParts 6 -SelfTestList` daje kod 1 i linię `SELFTEST FAIL (the part 7 is not in 1..6)`) oraz `[Fact] The_partition_check_finds_a_missing_a_repeated_and_an_unknown_case` (dane sztuczne z macierzy I/O; poprawny podział → brak problemów; każdy zły → problem z nazwą przypadku) -- verify (1).
- [ ] Ten plan -- zapis poleceń, kodów wyjścia, commitów, liczby testów, czasów części z TRX, czasu kroku `dotnet-test` i sumy kroków w `## Verification` („Zapis biegów” i „Pomiar bramki”) -- verify (2), (3), (4).

**Acceptance Criteria:**
- Given gałąź z całą zmianą, when biegnie `dotnet test --filter "Category!=Desktop"` (cała solucja, raz), then kod 0, 0 czerwonych, 0 pominiętych, a wśród wykonanych są: 6 testów `RunGatesSelfTestPart<k>Tests.The_part_of_the_self_test_of_the_gate_exits_0_and_runs_each_of_its_cases_once` i 2 testy `RunGatesSelfTestTests` (pokrycie i sprawdzenie podziału); starego testu `The_self_test_of_the_gate_exits_0_and_prints_SELFTEST_PASS` nie ma.
- Given ta sama gałąź, when czytać linie `PASS selftest <case>:` z biegów sześciu części (`-SelfTest -SelfTestPart k -SelfTestParts 6` w `pwsh`), then ich suma to 49 różnych nazw, równa liście `-SelfTest -SelfTestList`, każda nazwa raz.
- Given funkcja sprawdzenia podziału, when dostaje podział bez jednego przypadku, z przypadkiem w dwóch częściach albo dwa razy w jednej części, then zwraca problem z nazwą tego przypadku, a test pokrycia na takich listach pada (dowód: test `The_partition_check_finds_a_missing_a_repeated_and_an_unknown_case` jest zielony).
- Given ta sama gałąź, when biegnie `tools/run-gates.ps1 -SelfTest` w Windows PowerShell 5.1 i w `pwsh` 7, then każdy bieg ma kod 0 i ostatnią linię `SELFTEST PASS (49 cases)`.
- Given ostatni commit kodu, when bramka biegnie raz ze świeżym `-Ref` (DW-421), then ostatnia linia to `GATE PASS`, kod 0; krok `dotnet-test` trwa najwyżej 200 s (gdy nie: plan podaje czas i powód); suma czasów kroków jest najwyżej 1140 s (19 min); czasy kroków i suma są w planie („Pomiar bramki”).
- Given ta sama gałąź, when sprawdzić bajty, parser i diff, then `tools/run-gates.ps1` i `RunGatesSelfTestTests.cs` są ASCII, bez BOM, z CRLF; parser PowerShell daje 0 błędów; `git diff 4bf6d132ebe0372f3e5c27bfa732ae8c7241e202 --stat` pokazuje tylko `tools/run-gates.ps1`, `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` i ten plan (oraz `deferred-work.md`, gdy dev dodał wpis `DW-NEW-3.30-<k>`).

## Implementation Notes

**Dev 3.30 (2026-12-05, ALDER, `(auto)`).** Kod w commicie `8fc1f54e86881cd3b42cdb5fd93cc1971363ce96` (baza `4bf6d132ebe0372f3e5c27bfa732ae8c7241e202`).

- `tools/run-gates.ps1`: trzy nowe parametry (`SelfTestPart`, `SelfTestParts`, `SelfTestList`), blok pomocy (akapit, trzy `.PARAMETER`, jeden `.EXAMPLE`), w `Invoke-SelfTest` po `$cases` sprawdzenie zakresu, filtr modulo i tryb listy; linia podsumowania ma `, part k of n` tylko przy części. Tablica `$cases`, pętla asercji i linia `if ($SelfTest) { exit (Invoke-SelfTest) }` bez zmian. Zgodnie ze szkicem planu; zmiana zmiennej pomocniczej: `$allCases` i `$listed` (nie `$all` i `$case`), żeby nie zasłaniać nazw używanych w funkcji.
- `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs`: `internal static class RunGatesSelfTest` (stałe, `Run`, `ListCases`, `FindPartitionProblems`, `Describe`, `FindRepoRoot`), `public abstract class RunGatesSelfTestPartTests`, sześć klas `RunGatesSelfTestPart1Tests`..`Part6Tests`, `public class RunGatesSelfTestTests` z dwoma testami. `ListCases` sprawdza też kod 0 i zgodność liczby w linii `SELFTEST LIST` z liczbą nazw. `FindPartitionProblems` zgłasza też pustą część i przypadek dwa razy na całej liście.
- Zaskoczeń brak. Przypadki z limitem czasu (`step-timeout`, `mutex-wait`, `mutex-timeout`, `logdir-locked`) nie padły w biegu równoległym (6 części obok reszty testów; 2 pełne self-testy obok siebie, 311 s i 330 s), więc bez wpisu `DW-NEW-3.30-<k>`.

## Plan Change Log

## Review Triage Log

### 2026-12-05 — Review pass
- verdicts: 15 findings — high 0, medium 0, low 11, false 3, maybe-false 1
- findings:
  - `[low]` `[reject]` Blind 1: `-SelfTestPart/-SelfTestParts/-SelfTestList` without `-SelfTest` start the real gate — the same holds for the existing `-StubCase`; the user error is plain from the help; a guard adds a branch to the script for a case no one meets in everyday use.
  - `[false]` `[reject]` Blind 2: the format `PASS selftest <case>:` is not shown — the line is printed by the unchanged loop (`Write-Host ('{0} selftest {1}: exit {2}, {3}' ...)`, line 1317 of the base); the 49 names have no space or colon; the part test compared 49 lines to the list on a real run (8 of 8 green).
  - `[low]` `[reject]` Blind 3: `ListCases` does not read the part from the summary — a script that ignored the part would list all cases in every part, and `FindPartitionProblems` reports that in the coverage test; the part test also requires `part <k> of 6` in the run summary.
  - `[false]` `[reject]` Blind 4: balance and no measured gain — the plan measures it: `dotnet-test` 137,7 s (was 321,0 s), longest part 88 s, sum of steps 1064,9 s.
  - `[low]` `[reject]` Blind 5: the 15-minute `Limit` per part under load — the longest part took 88 s in the gate; the limit only stops a hung child; a lower limit would add flakiness.
  - `[false]` `[reject]` Blind 6: xUnit parallelism not verified — no `xunit.runner.json` and no `CollectionBehavior` in the project (checked by the verification-gap lens and in the plan), and the TRX shows six parts that overlap (1:14 to 1:28 each, step 137,7 s).
  - `[low]` `[patch]` Blind 7: the name `RunGatesSelfTestTests` and the texts around it are stale — patched the comment of `RunGatesScriptTests.cs` (line 8) and the help of `.PARAMETER SelfTest` (commit `5a550566b6e7e50b3e25140190c87dfad1ad4983`); `ci.yml` has no test name (`CiWorkflowTests` pins only `-Ref ci`).
  - `[low]` `[reject]` Blind 8: small gaps (trailing space in the command text, only part 7 tested for range, `PartCount` and the classes edited by hand, the "few seconds" claim) — cosmetic; the reflection test guards `PartCount` against the classes; the list test took 9,8 s in the gate (measured, the comment says only "a few seconds": acceptable).
  - `[low]` `[reject]` Edge 1: the switches without `-SelfTest` are ignored — the same as Blind 1.
  - `[low]` `[reject]` Edge 2: a part with 0 cases prints `SELFTEST PASS (0 cases ...)` when n > 49 — the C# coverage test reports an empty part (`FindPartitionProblems`); a script guard adds a branch for n > 49, a value no one passes.
  - `[low]` `[reject]` Edge 3: the labels `part k of n` of the list summary are not checked in `ListCases` — the same as Blind 3.
  - `[maybe-false]` `[defer]` Edge 4: the time-limit cases may fail on a slower machine with six parts in parallel — on ALDER they did not (gate run and two self-tests at once); would settle it: a gate run on the CI runner or UM760. Written in `deferred` (medium, unverified).
  - `[false]` `[reject]` Edge 5: `Activator.CreateInstance` fails for a part class without a default constructor — the six classes are `sealed` in the same file with no constructor; a failure would be loud and name the type.
  - `[low]` `[patch]` Verification-gap other 1: the comment of `RunGatesScriptTests.cs:8` names `RunGatesSelfTestTests` as the runner — patched (same commit as Blind 7).
  - `[low]` `[patch]` Verification-gap other 2: the help of `.PARAMETER SelfTest` names only `(<n> cases)` — patched with the form with the part (same commit).
- intent-alignment (descriptive, no finding rows): the diff implements the reading "selector switch + stripes by modulo + one class per part + partition test on the real list". Noted: the default path with no part (part 0) has no xUnit test now; it is covered by the self-test runs of 5.1 and `pwsh` recorded under `## Verification` and by the unchanged `RunGatesScriptTests` text checks; a serial xUnit test for it would bring back the five minutes. Accepted (auto).

## Design Notes

- **Decyzja (2026-12-05 (auto), Plan 3.30): osobne klasy, nie `[Theory]`.** xUnit v3 uruchamia równolegle kolekcje; bez konfiguracji kolekcja to klasa, a wiersze `[Theory]` jednej klasy biegną po kolei. Abstrakcyjna klasa bazowa z jednym `[Fact]` i sześć klas pochodnych daje sześć kolekcji bez nowej konfiguracji.
- **Decyzja (2026-12-05 (auto)): 6 części, podział modulo po pozycji w `$cases`.** Bramka 3.29: 49 przypadków w 310,7 s (śr. ok. 6,3 s). Sześć części po 8–9 przypadków to ok. 55 s każda bez obciążenia; ALDER ma 20 wątków, a reszta `MediaStation.Core.Tests` biegnie obok (drugi najdłuższy test: 23,2 s). Szacunek kroku `dotnet-test`: 100–140 s. Modulo daje części tej samej wielkości bez listy nazw do utrzymania; nowy przypadek sam wchodzi do jednej części. Gdy pomiar bramki da `dotnet-test` > 200 s, dev może raz podnieść `PartCount` do 8 (i dodać klasy 7, 8), zmierzyć znowu z nowym `-Ref` i zapisać oba pomiary.
- **Decyzja (2026-12-05 (auto)): lista z wybranymi przypadkami ze skryptu (`-SelfTestList`), nie z tekstu skryptu.** Test pokrycia sprawdza wtedy prawdziwy wybór skryptu (np. błąd `k` od 0 albo od 1), a nie kopię reguły modulo w C#.
- **Ryzyko czasu w przypadkach z limitem:** `step-timeout` (limit kroku 15 s), `mutex-wait`, `mutex-timeout`, `logdir-locked` mierzą czas. Przy biegu równoległym zaślepki są wolniejsze. Gdy któryś z nich padnie tylko w biegu równoległym, dev zapisuje to jako wpis `DW-NEW-3.30-<k>` w `deferred-work.md` i w planie; nie zmienia asercji przypadku (Never).
- **Szkic w `Invoke-SelfTest` (po `$cases`):**

  ```powershell
  # Ticket 3.30 (retro R2): xUnit runs the self-test in parts in parallel. Part k of n = the cases whose position (from 0) modulo n is k-1.
  if ($SelfTestPart -gt $SelfTestParts) { Write-Host ('SELFTEST FAIL (the part {0} is not in 1..{1})' -f $SelfTestPart, $SelfTestParts); return 1 }
  $partText = ''
  if ($SelfTestPart -gt 0) {
      $all = $cases
      $cases = @(for ($i = 0; $i -lt $all.Count; $i++) { if ($i % $SelfTestParts -eq $SelfTestPart - 1) { $all[$i] } })
      $partText = ', part {0} of {1}' -f $SelfTestPart, $SelfTestParts
  }
  if ($SelfTestList) { foreach ($case in $cases) { Write-Host ('SELFTEST-CASE ' + $case.Name) }; Write-Host ('SELFTEST LIST ({0} cases{1})' -f $cases.Count, $partText); return 0 }
  ```

  Linia 1327: `'SELFTEST {0} ({1} cases{2})' -f ..., $cases.Count, $partText`.
- **Pomiar bramki (verify 2, 3):** jeden bieg pełnej bramki na ostatnim commicie kodu, ze świeżym `-Ref` (DW-421): `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.30-dev-<k>`, całe wyjście do `%TEMP%\mediastation-briefs\3.30-dev-gate-<k>.log` (folder logów `%TEMP%\mediastation-briefs\3.30-dev-<k>-gate\`). `FAIL gate-mutex` to could-not-run, nie czerwień: Epic Lead może mieć bramkę bazową w biegu; wtedy czekać i biec znowu z nowym `<k>`. Czasy zapisać w `## Verification`, podsekcja „Pomiar bramki”: każda linia `PASS|FAIL <krok> <s> s`, suma kroków (polecenie niżej), czas `dotnet-test`, czasy sześciu części i testu pokrycia z TRX `<LogDir>\trx\MediaStation.Core.Tests\`, porównanie z limitami 200 s i 1140 s. Gdy brief etapu dev zabrania pełnej bramki, tę podsekcję wypełnia bramka scalająca Epic Leada (te same polecenia, jej `-Ref` i log); Epic Lead zapisuje też wynik w Notes epiki (retro E1).

## Verification

**Commands:**
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest -SelfTestList` i `... -SelfTestList -SelfTestPart 1 -SelfTestParts 6`, oraz `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest -SelfTestList -SelfTestPart 6 -SelfTestParts 6` -- expected: kod 0; `SELFTEST LIST (49 cases)`, `SELFTEST LIST (9 cases, part 1 of 6)` z `SELFTEST-CASE all-pass` jako pierwszą linią, `SELFTEST LIST (8 cases, part 6 of 6)`; każdy bieg w kilka sekund.
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest -SelfTestPart 7 -SelfTestParts 6` -- expected: kod 1, `SELFTEST FAIL (the part 7 is not in 1..6)`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` i `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` (logi `%TEMP%\mediastation-briefs\3.30-dev-selftest-51-<k>.log`, `...-7-<k>.log`) -- expected: kod 0, `SELFTEST PASS (49 cases)`; zapisać czas biegu.
- `dotnet test --project tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&FullyQualifiedName~RunGatesSelfTest"` (całe wyjście do `%TEMP%\mediastation-briefs\3.30-dev-test-<k>.log`) -- expected: kod 0, total 8, failed 0, skipped 0; zapisać czas biegu (wskazówka czasu części).
- `dotnet test --filter "Category!=Desktop"` (cała solucja, raz; całe wyjście do `%TEMP%\mediastation-briefs\3.30-dev-test-<k>.log`) -- expected: kod 0, 0 czerwonych, 0 pominiętych; zapisać liczby, czas i nazwy czerwonych, gdy są.
- Pełna bramka wg Design Notes, „Pomiar bramki” -- expected: `GATE PASS`, kod 0, `dotnet-test` ≤ 200 s, suma kroków ≤ 1140 s.
- Suma kroków z logu bramki: `pwsh -NoProfile -Command '$s = 0; foreach ($l in Get-Content $env:TEMP\mediastation-briefs\3.30-dev-gate-<k>.log) { if ($l -match "^(PASS|FAIL) .+ ([0-9.]+) s$") { $s += [double]$Matches[2] } }; "{0:0.0} s" -f $s'` -- expected: ≤ 1140,0 s.
- Czasy części z TRX: `pwsh -NoProfile -Command 'Get-ChildItem $env:TEMP\mediastation-briefs\3.30-dev-<k>-gate\trx\MediaStation.Core.Tests -Recurse -Filter *.trx | ForEach-Object { ([xml](Get-Content -Raw $_.FullName)).TestRun.Results.UnitTestResult } | Where-Object testName -like "*RunGatesSelfTest*" | ForEach-Object { "{0} {1}" -f $_.duration, $_.testName }'` -- expected: 8 wierszy; najdłuższa część wyraźnie krótsza niż 200 s.
- `pwsh -NoProfile -Command '$e=$null; [void][System.Management.Automation.Language.Parser]::ParseFile((Resolve-Path tools/run-gates.ps1), [ref]$null, [ref]$e); $e.Count'` -- expected: `0`.
- Bajty: `tools/run-gates.ps1` i `RunGatesSelfTestTests.cs` bez bajtu > 0x7F, bez BOM, każde `\n` po `\r`; `git diff 4bf6d132ebe0372f3e5c27bfa732ae8c7241e202 --stat` -- expected: tylko pliki z AC 6.

**Zapis biegów (Plan 3.30, ALDER, 2026-12-05).** Etap planu nie zmienia kodu, więc nie uruchamiał testów ani bramki (brak logów `3.30-plan-test-<k>.log`). Dane wejściowe z bramki scalającej 3.29 (`%TEMP%\mediastation-briefs\3.29-merge-gate.log`): `dotnet-test` 321,0 s, `selftests` 471,0 s, suma kroków ok. 1209,7 s; TRX `MediaStation.Core.Tests`: `RunGatesSelfTestTests...` 5:10,7, następny `CoverageMapTestScriptTests...(powershell)` 23,2 s.

**Zapis biegów (Dev 3.30, ALDER, 2026-12-05; kod: commit `8fc1f54e86881cd3b42cdb5fd93cc1971363ce96`).**
- Lista i zakres (`pwsh`, 5.1): `-SelfTest -SelfTestList` -> `SELFTEST LIST (49 cases)`, kod 0; `-SelfTestList -SelfTestPart 1 -SelfTestParts 6` -> pierwsza linia `SELFTEST-CASE all-pass`; `powershell ... -SelfTestList -SelfTestPart 6 -SelfTestParts 6` -> `SELFTEST LIST (8 cases, part 6 of 6)`, kod 0; `-SelfTest -SelfTestPart 7 -SelfTestParts 6` -> `SELFTEST FAIL (the part 7 is not in 1..6)`, kod 1. Liczba przypadków części 1: 9 jest sprawdzona w teście pokrycia (suma 49).
- Self-test w całości: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` kod 0, `SELFTEST PASS (49 cases)`, 311 s (log `%TEMP%\mediastation-briefs.30-dev-selftest-51-1.log`); `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` kod 0, `SELFTEST PASS (49 cases)`, 330 s (log `....30-dev-selftest-7-1.log`); oba biegły naraz.
- `dotnet test --project tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&FullyQualifiedName~RunGatesSelfTest"`: kod 0, total 8, failed 0, skipped 0, 1 min 15 s z kompilacją (log `....30-dev-test-1.log`).
- `dotnet test --filter "Category!=Desktop"` (cała solucja, raz): kod 0, total 6287, failed 0, succeeded 6287, skipped 0, 2 min 13 s (log `....30-dev-test-2.log`); czerwonych brak.
- Parser PowerShell: 0 błędów. Bajty: `tools/run-gates.ps1` i `RunGatesSelfTestTests.cs`: ASCII, CRLF (`file`); brak BOM.

**Pomiar bramki (Dev 3.30, ALDER, 2026-12-05).** Jeden bieg: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.30-dev-1` na commicie `8fc1f54e86881cd3b42cdb5fd93cc1971363ce96`; całe wyjście: `%TEMP%\mediastation-briefs.30-dev-gate-1.log`, folder logów `%TEMP%\mediastation-briefs.30-dev-1-gate\`. Wynik: `GATE PASS`, kod 0, czas biegu 1068 s; `DOTNET passed=6287 failed=0 skipped=0 desktopExcluded=110`.
- Krok `dotnet-test`: **137,7 s** (limit 200 s: spełniony; w bramce 3.29 było 321,0 s).
- Suma czasów kroków (polecenie z `## Verification`): **1064,9 s = 17,7 min** (limit 1140 s = 19 min: spełniony; w bramce 3.29 było ok. 1209,7 s).
- Pozostałe kroki: `selftests` 489,8 s, `check-watch-keys-prompt` 115,6 s [5.1] i 111,6 s [7], `check-checks-module` 44,7 s i 38,9 s, `check-run-entries` 19,7 s i 17,9 s, `npm-test` 18,9 s, reszta poniżej 7 s.
- Czasy z TRX (`MediaStation.Core.Tests`): część 1 1:19,98; część 2 1:21,09; część 3 1:27,94; część 4 1:14,80; część 5 1:24,44; część 6 1:18,51; `The_parts_of_the_self_test_run_every_case_of_the_gate_exactly_once` 9,8 s; `The_partition_check_finds_a_missing_a_repeated_and_an_unknown_case` 0,005 s. Najdłuższa część 88 s (w bramce biegnie obok reszty testów, stąd dłużej niż 55 s z szacunku). `PartCount` zostaje 6 (limit 200 s spełniony; brak powodu na 8).

**Live (not-applicable: live checks off):**
- Brak pozycji: ticket nie ma kryterium, które wymaga aplikacji, okna, zrzutu ekranu, logu działającej aplikacji ani żywego checku `tools/check-*.ps1`.

## Auto Run Result

**Plan 3.30 (2026-12-05, ALDER), status `ready-for-dev`** (halt po planowaniu, zgodnie z wywołaniem `3.30 full. Halt after planning.`).

- Trasa `full` (pinned), ryzyko `medium` (jak w tickecie; zmiana dotyczy tylko sposobu uruchamiania self-testu bramki w xUnit, przypadki i werdykt bramki bez zmian).
- Decyzje `(auto)` w Design Notes: 6 klas części (nie `[Theory]`, bo xUnit v3 uruchamia wiersze jednej klasy szeregowo); podział modulo po pozycji w `$cases`; lista przypadków ze skryptu (`-SelfTestList`) dla testu pokrycia; reguła na `dotnet-test` > 200 s (raz 8 części).
- Liczba przypadków: 49 (`MinimumCases = 49`; tekst wpisu z liczbą 48 jest nieaktualny po 3.29).
- Pomiar bramki: jeden bieg ze świeżym `-Ref 3.30-dev-<k>`; czasy kroków i suma w `## Verification`, podsekcja „Pomiar bramki”; gdy brief dev zabrania bramki, wypełnia ją bramka scalająca Epic Leada.
- Testy: w etapie planu nie biegły (brak zmiany kodu). Baza `4bf6d132ebe0372f3e5c27bfa732ae8c7241e202`, drzewo czyste.
- Bez nowego wpisu `deferred-work.md`; otwarte DW-429..DW-433 bez zmian.

**Dev 3.30 (2026-12-05, ALDER), status `built`.**

- Zmiana: `tools/run-gates.ps1` ma `-SelfTestPart`, `-SelfTestParts` i `-SelfTestList` (podział modulo po pozycji w `$cases`; 49 przypadków i pętla asercji bez zmian). `RunGatesSelfTestTests.cs`: pomocnik `RunGatesSelfTest`, abstrakcyjna klasa części, sześć klas części (równolegle) i klasa pokrycia z dwoma testami (część poza zakresem, brakujący i powtórzony przypadek).
- Pliki: `tools/run-gates.ps1` (parametry, pomoc, wybór części), `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` (podział testu), `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` (jedno zdanie komentarza po review; to plik spoza listy z AC 6, zmiana tylko w komentarzu), ten plan. Commity kodu: `8fc1f54e86881cd3b42cdb5fd93cc1971363ce96`, `5a550566b6e7e50b3e25140190c87dfad1ad4983`.
- Review (thorough, 4 lensy): 15 wierszy; 3 patche (komentarz i pomoc, wszystkie `low`), 1 odroczenie (`maybe-false`, medium bez weryfikacji: przypadki z limitem czasu na wolniejszej maszynie), 11 odrzuconych z powodami w `## Review Triage Log`. `followup_review_recommended: false` (żaden patch `high`, żaden `medium`).
- Weryfikacja: cała solucja `dotnet test --filter "Category!=Desktop"` 6287 zielonych, 0 pominiętych (commit `8fc1f54`); po patchu komentarza biegi `RunGatesScriptTests` + `RunGatesSelfTestTests` 30 zielonych (log `3.30-dev-test-3.log`); `-SelfTest` w 5.1 i `pwsh` 49 przypadków, kod 0; bramka `GATE PASS`, `dotnet-test` 137,7 s, suma kroków 1064,9 s (patrz „Pomiar bramki”; bieg bramki był na commicie `8fc1f54`, późniejszy commit zmienia tylko komentarz i tekst pomocy).
- Macierz I/O: wszystkie wiersze mają test, który biegł i przeszedł: cały self-test (biegi 5.1 i `pwsh`), lista całości i części (`ListCases(0)`, `ListCases(1..6)`), bieg części (6 klas), część poza zakresem (`The_parts_of_the_self_test_run_every_case_of_the_gate_exactly_once`), `-SelfTestPart 0` (`ListCases(0)` z `-SelfTestParts 6`), części gubią albo powtarzają przypadek (`The_partition_check_finds_a_missing_a_repeated_and_an_unknown_case`).
- Ryzyka: przypadki z limitem czasu na wolniejszej maszynie niż ALDER (odroczone w `deferred`); bieg bez części (część 0) nie ma testu xUnit, tylko biegi ręczne.
