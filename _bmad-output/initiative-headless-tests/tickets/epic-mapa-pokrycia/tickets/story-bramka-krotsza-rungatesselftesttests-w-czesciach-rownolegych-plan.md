---
title: 'Bramka krótsza: RunGatesSelfTestTests w częściach równoległych'
type: refactor
ticket: 30
created: '2026-12-05'
status: ready-for-dev
baseline_revision: '4bf6d132ebe0372f3e5c27bfa732ae8c7241e202'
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

## Plan Change Log

## Review Triage Log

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
