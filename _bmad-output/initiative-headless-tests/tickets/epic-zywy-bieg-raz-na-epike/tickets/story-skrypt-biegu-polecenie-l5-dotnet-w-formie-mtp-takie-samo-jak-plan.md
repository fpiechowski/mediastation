---
title: 'Skrypt biegu: polecenie L5 dotnet w formie MTP, takie samo jak krok dotnet-test bramki'
type: bugfix
ticket: '24'
created: '2026-12-22'
status: built
baseline_revision: '210d95766bb89c158abb257b2791b18dc36a393d'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

Maszyna planu: **ALDER** (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Worktree `C:\Users\fpiec\mediastation_worktrees\resting-willow`, gałąź `ticket/6.24-skrypt-biegu-polecenie-l5-dotnet-w-formie-mtp-takie-samo`, baza `210d9576` (master po 6.1-6.23). Tickets ref `epic-zywy-bieg-raz-na-epike/6.24` (`tickets.py find 6.24`), tracker MED-151.

<intent-contract>

## Intent

**Traces:** R5

**Problem:** Prawdziwe polecenie L5 `dotnet` (`tools/live-run/l5.ps1:60`) używa `--logger trx`. Runner z `global.json` to Microsoft.Testing.Platform (MTP) i nie zna tej opcji: kod wyjścia 5, „Handshake failure”, 0 plików TRX. Pierwszy żywy bieg da więc każdej z 10 pozycji `desktop:<klasa>` wynik `could-not-run no-test`, a Done when 5 epiki nie jest spełniony.

**Approach:** Polecenie L5 bierze formę MTP kroku `dotnet-test` bramki (`--report-xunit-trx --results-directory <dir> --results-directory-layout per-module`). Self-test skryptu biegu dostaje regułę synchronizacji obu poleceń (c), prawdziwy bieg kształtu polecenia na pustym filtrze (d) i przypięte nowe polecenie z fałszywym TRX w układzie `per-module` (e).

## Boundaries & Constraints

**Always:**
- Filtr L5 zostaje `Category=Desktop`. Tekst `run` pozycji mapy (`$script:LiveRunL5DotnetRun`, `dotnet test MediaStation.slnx --filter "Category=Desktop"`) zostaje bez zmian: to polecenie dla osoby, działa pod MTP.
- Kod wyjścia polecenia L5 dalej nie ocenia pozycji (AD-22): ocenia tylko TRX. Kierunek bezpieczny: stan bez pełnego dowodu to `could-not-run` albo `fail`, nigdy `pass`.
- Przypadek (d) to nie test `Desktop` i nie żywy check: `--no-build`, filtr bez testów, żaden test nie biegnie, żadne okno się nie otwiera. Brak buildu daje czerwień z czytelnym powodem, nigdy PASS.
- Każdy nowy przypadek ma przypadek ujemny (wspólny `verify` epiki).
- Testy .NET tylko `dotnet test --filter "Category!=Desktop"`.

**Never:**
- Żadnej zmiany `tools/run-gates.ps1` (decyzja Sofii 2026-12-22 (auto)); reguła (c) tylko czyta go przez AST. Jeśli builder mimo to musi go zmienić, zamyka DW-448 i resztę DW-519.
- Żadnej zmiany `tools/coverage-map.json`, architektury (zdanie AD-22 o poleceniu L5 idzie do Winstona przez Initiative Leada), `AGENTS.md`, `.agents/skills/**`, `_bmad/custom/**`, `src/`, `tests/`.
- Żadnego nowego `-BreakRule` (self-test i tak jest długi, retro R2); przypadki ujemne biegną w przypadku, na danych w pamięci albo na kopii pliku w folderze tymczasowym.
- Żadnego żywego checku, aplikacji, Edge z oknem, konta Netflix, testów `Category=Desktop`, `live_run`.
- Inne wpisy epiki są poza zakresem.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| R5-a | Polecenie L5 | `Get-LiveRunL5Command -Kind dotnet -Root C:\repo -OutDir "C:\out dir\l5\dotnet"` | Arguments `test`, `C:\repo\MediaStation.slnx`, `--filter`, `Category=Desktop`, `--report-xunit-trx`, `--results-directory`, `C:\out dir\l5\dotnet`, `--results-directory-layout`, `per-module`; brak `--logger` | brak |
| R5-b | TRX `per-module` | 2 pliki TRX w `<dir>\<moduł>\<tfm>_x64\*.trx` (klasa A w module 1, klasa B w module 2), nic w korzeniu | obie klasy `pass`, `Files` = 2 | brak |
| R5-b- | Brak modułu | tylko plik modułu 1 | klasa B `could-not-run no-test` | brak |
| R5-c | Reguła synchronizacji | prawdziwy `run-gates.ps1` (krok `dotnet-test`) i prawdziwe polecenie L5 | 0 problemów | brak |
| R5-c- | Mutacja L5 | argumenty L5 z `--logger trx` w miejsce `--report-xunit-trx` | problemy: brak `--report-xunit-trx` po stronie L5 i `--logger` nie jest opcją MTP | przypadek czerwony |
| R5-c- | Mutacja bramki | kopia `run-gates.ps1` z `--report-trx` w miejsce `--report-xunit-trx`; druga kopia bez `--results-directory-layout per-module`; trzecia bez kroku `dotnet-test` | każda kopia daje co najmniej 1 problem | przypadek czerwony |
| R5-d | Prawdziwy kształt | zbudowane projekty testów; polecenie L5 z `--no-build` i filtrem `Category=Desktop&FullyQualifiedName=No.Such.Test` | kod 8 albo 0; brak „Handshake failure”; `Read-LiveRunTrx` na folderze: `Problems` 0, `Rows` 0, każdy plik na głębokości 2 (`<moduł>\<tfm>_<arch>\`) | czerwień z kodem i ostatnimi liniami |
| R5-d- | Brak buildu | korzeń z `tests\X.Tests\X.Tests.csproj` bez `bin\Debug\*\X.Tests.dll` | problem `no build: ...`, żaden proces nie startuje | przypadek czerwony z powodem |
| R5-d- | Ocena wyjścia | fałszywe (kod, linie): (8, []) (0, []) (5, `Handshake failures:`) (8, `Handshake failures:`) (1, []) (-1, `live-run: the process could not be started ...`) | 0 problemów tylko dla dwóch pierwszych | brak |
| R5-e | Zdarzenie potoku | potok z fałszywym szwem L5 (`pipeline-l5-results-in-report`) | `command` jak `dotnet test *--filter Category=Desktop --report-xunit-trx --results-directory * --results-directory-layout per-module`; `trx` = 1 ścieżka `*\l5\dotnet\<moduł>\<tfm>_x64\*.trx` | brak |

</intent-contract>

## Code Map

- `tools/live-run/l5.ps1:54-69` -- `Get-LiveRunL5Command`: linia 60 to błąd. Komentarze w nagłówku (:3-6) i w funkcji mówią o „TRX logger”; poprawić.
- `tools/live-run/l5.ps1:90-129` -- `Read-LiveRunTrx`: już czyta `*.trx` rekurencyjnie (`-Recurse`, kolejność ordinalna), więc układ `per-module` czyta bez zmiany kodu. Zmienić tylko komentarz (układ). Sprawdzone na ALDER: na prawdziwych TRX bramki 6.21 (`%TEMP%\mediastation-briefs\6.21-gate\trx`) daje `Files` 2, `Rows` 6441 (wszystkie `Passed`), `Problems` 0; to równa się `DOTNET passed=6441` tej bramki.
- `tools/live-run/report.ps1:464-487` -- tylko odczyt: folder wyjścia L5 to `<runDir>\l5\dotnet`, `Read-LiveRunTrx` na nim, zdarzenie `trx` to lista rekurencyjna. Bez zmiany.
- `tools/live-run/start.ps1:179` (`Invoke-LiveRunProcess`: zwraca `Lines`, `ExitCode`, `TimedOut`, `Stopped`, `Error`) i `:287-299` (`Invoke-LiveRunL5Call`: ścieżka `dotnet` przez `Get-Command dotnet -CommandType Application`) -- użyć w przypadku (d) tego samego runnera i tej samej ścieżki `dotnet`.
- `tools/live-run/mutex.ps1:44-54` (`Get-LiveRunFunctionAst`, `Parser.ParseFile`) -- wzór odczytu `run-gates.ps1` przez AST.
- `tools/run-gates.ps1:192` -- tylko odczyt: wiersz `$stepTable` z `Name = 'dotnet-test'`, `Args = 'test MediaStation.slnx --filter "Category!=Desktop" --report-xunit-trx --results-directory "{trx}" --results-directory-layout per-module'`. `Get-TrxCounts` (:300-344) czyta `*.trx` rekurencyjnie. Krok `dotnet-test` (Debug, bez `-c`) buduje projekty testów przed krokiem `selftests` (:200); kroki biegną po kolei.
- `tools/run-all-check-selftests.ps1` -- tylko odczyt: self-testy biegną po kolei, `live-run.ps1` w 5.1 i w 7 (wpis 6).
- `tools/live-run.ps1:419-432` -- fałszywy szew L5: pisze `fake-<n>.trx` w korzeniu `OutDir`; ma pisać w układzie `per-module`.
- `tools/live-run.ps1:1070-1105` -- przypadek `pipeline-l5-results-in-report`; linia 1099 przypina `--logger trx` i `*\l5\dotnet\fake-1.trx`.
- `tools/live-run.ps1:2671-2688` -- `Get-FakeDesktop`: pisze `fake-<n>.trx` w korzeniu folderu; ma pisać w układzie `per-module`. Przypadki :2805-2810 (`broken.trx`, `sub\good.trx`, `no-method.trx`) zostają: sprawdzają rekurencję i problemy.
- `tools/live-run.ps1:2690-2715` -- `Invoke-L5Cases` i przypadek `l5-command-lines` (:2709-2710 przypinają `--logger trx`).
- `tools/live-run.ps1:3565-3594` -- przypadek `gate-mutex-rule-is-the-gate-one`: wzór reguły synchronizacji z AST i tabelą złych wariantów.
- `tools/live-run.ps1:3776-3799` -- `Invoke-LiveRunSelfTest`: blok `if ($BreakRule -eq '')` z `$temp` to miejsce przypadku (d).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:5501-5509` -- DW-517 (owner ta epika, open, medium): dopisać linię Update.

## Tasks & Acceptance

**Execution:**
- [x] `tools/live-run/l5.ps1` -- (a) `Get-LiveRunL5Command -Kind dotnet`: argumenty `test`, `<Root>\MediaStation.slnx`, `--filter`, `Category=Desktop`, `--report-xunit-trx`, `--results-directory`, `<OutDir>`, `--results-directory-layout`, `per-module`; komentarze nagłówka, funkcji i `Read-LiveRunTrx` mówią o formie MTP i układzie `per-module` (`<dir>\<moduł>\<tfm>_<arch>\<user>_<host>_<czas>.trx`). (c) Trzy nowe funkcje, każda czysta poza odczytem pliku: `Get-LiveRunGateDotnetTestArguments -Path` (AST `run-gates.ps1`: `HashtableAst` z `Name = 'dotnet-test'`, wartość `Args` podzielona na argumenty z cudzysłowami; `$null`, gdy nie ma kroku), `Get-LiveRunTrxReportOptions -Arguments` (opcje raportu: `--report-*`, `--logger` z wartością, `--results-directory` z wartością zastąpioną przez `<dir>`, `--results-directory-layout` z wartością) i `Get-LiveRunL5TrxOptionProblems -GateArguments -L5Arguments` (lista problemów, Design Notes 2). (d) Czysta `Get-LiveRunL5ProbeProblems -ExitCode -Lines` (Design Notes 3) -- naprawa D1 i reguły do przypadków.
- [x] `tools/live-run.ps1` -- (e) `l5-command-lines` (:2709-2710) i zdarzenie `dotnet` (:1099) przypinają formę MTP; fałszywy szew (:428) i `Get-FakeDesktop` (:2681) piszą plik n do `<folder>\Fake<n>.Tests\net10.0_x64\fake-<n>.trx` przez jedną funkcję pomocniczą; asercja `trx` z :1099 ma `*\l5\dotnet\Fake1.Tests\net10.0_x64\fake-1.trx`. (b) Nowy przypadek `l5-reads-per-module-layout` (wiersze R5-b i R5-b- matrycy). (c) Nowy przypadek `l5-dotnet-trx-options-are-the-gate-ones` w `Invoke-L5Cases`, tylko gdy `$BreakRule -eq ''` (wiersze R5-c i R5-c-; kopie `run-gates.ps1` w folderze tymczasowym przypadku). (d) Nowy przypadek czysty `l5-probe-verdict-on-fake-output` (R5-d- „Ocena wyjścia”) w `Invoke-L5Cases`; nowa funkcja `Invoke-L5RealCommandCases -Temp` z przypadkami `l5-real-command-needs-a-build` (R5-d- „Brak buildu”, korzeń tymczasowy) i `l5-dotnet-real-command-runs-under-mtp` (R5-d), wywołana w `Invoke-LiveRunSelfTest` w bloku `if ($BreakRule -eq '')` przed `Invoke-ProcessCases`; przypadek (d) drukuje jedną linię `L5-PROBE exit=<n> seconds=<s> trx=<n>` -- testy D1, Done when 5.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- linia `Update 2026-12-22 (auto), Dev (ticket 6.24), ran on ALDER (B760 Pro RS/D4, Windows 11 Home)` pod DW-517 (inna maszyna, gdy dev ustali inną według AGENTS.md): układ `per-module` prawdziwego TRX (ścieżki z polecenia 5), `Read-LiveRunTrx` na prawdziwych TRX bramki 6.24 (liczby z polecenia 7), przypadek (d) w bramce; reszta (wiersze prawdziwego biegu `Category=Desktop`, np. pominięcia DW-310/DW-311) czeka na pierwszy żywy bieg; status `open` bez zmiany -- ticket, pole Pliki.
- [x] `<plan>` -- zapisać w `## Implementation Notes` polecenia z `## Verification` z kodem wyjścia, czasem i SHA, w tym wynik obu mutacji -- verify (1)-(7).

**Acceptance Criteria:**
- R5: WHEN the live run builds its L5 `dotnet` command, the command shall have `--report-xunit-trx`, `--results-directory <dir>` and `--results-directory-layout per-module`, and shall not have `--logger`.
- R5: WHEN `tools/live-run.ps1 -SelfTest` runs on the true sources, the cases `l5-dotnet-trx-options-are-the-gate-ones`, `l5-dotnet-real-command-runs-under-mtp`, `l5-real-command-needs-a-build`, `l5-probe-verdict-on-fake-output`, `l5-reads-per-module-layout`, `l5-command-lines` and `pipeline-l5-results-in-report` shall print `CASE PASS`, in PowerShell 5.1 and 7.
- R5: WHEN `tools/live-run/l5.ps1` has `--logger trx` in place of `--report-xunit-trx` (one-off mutation), the self-test shall print `CASE FAIL l5-dotnet-trx-options-are-the-gate-ones` and `CASE FAIL l5-dotnet-real-command-runs-under-mtp` (detail with exit code 5 or `Handshake failure`) and end with exit 1.
- R5: WHEN the gate runs on the branch, it shall end with `GATE PASS` and `MAP covered=<a> live-only=<b> gap=0` with `<a>` ≥ 33, and `selftests.log` shall have `PASS live-run [5.1]` and `PASS live-run [7]`.

## Implementation Notes

Maszyna: **ALDER** (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`; AGENTS.md, "Current machine"). Dev 6.24, 2026-12-22. Baza `210d95766bb89c158abb257b2791b18dc36a393d`; kod w commicie `14fee043e8f1b9fe222bb47a1fce64bd86bb26b2` (HEAD przy wszystkich poleceniach poniżej; self-testy 2 i 3 biegły na tym samym drzewie tuż przed commitem).

**Co zrobiono.**
- `tools/live-run/l5.ps1`: `Get-LiveRunL5Command -Kind dotnet` ma `--report-xunit-trx --results-directory <OutDir> --results-directory-layout per-module` i nie ma `--logger`; komentarze (nagłówek, funkcja, `Read-LiveRunTrx`) mówią o formie MTP i układzie `per-module`. Nowe funkcje: `Split-LiveRunCommandText` (pomocnicza, czysta), `Get-LiveRunGateDotnetTestArguments`, `Get-LiveRunTrxReportOptions`, `Get-LiveRunL5TrxOptionProblems` (reguła (c)) i `Get-LiveRunL5ProbeProblems` (ocena (d)). `Read-LiveRunTrx` bez zmiany kodu (czyta rekurencyjnie).
- `tools/live-run.ps1`: `Write-FakeTrxFile` (jedno miejsce układu `per-module`, używa go szew L5 potoku i `Get-FakeDesktop`); `Get-FakeDesktop` ma parametr `-TrxFolder`; `l5-command-lines` i `pipeline-l5-results-in-report` przypięte do formy MTP; nowe przypadki `l5-dotnet-trx-options-are-the-gate-ones` (tylko bez `-BreakRule`), `l5-probe-verdict-on-fake-output`, `l5-reads-per-module-layout`, `l5-real-command-needs-a-build`, `l5-dotnet-real-command-runs-under-mtp`; pomocnik testowy `Get-L5BuildProblems` i funkcja `Invoke-L5RealCommandCases`, wywołana w bloku `if ($BreakRule -eq '')` przed `Invoke-ProcessCases`.
- `tools/run-gates.ps1`: bez zmiany (reguła (c) czyta go przez AST). Nie zamykam DW-448 ani reszty DW-519.
- `deferred-work.md`: linia `Update 2026-12-22 (auto), Dev (ticket 6.24)` pod DW-517; status `open` bez zmiany. Nowy wpis DW: żaden (żaden finding `defer` do tej pory; patrz `## Review Triage Log`).
- Decyzja (auto) 2026-12-22: do `l5.ps1` doszła piąta funkcja pomocnicza (`Split-LiveRunCommandText`), bo podział tekstu `Args` na argumenty z cudzysłowami jest osobną regułą; plan wymieniał cztery funkcje.
- Zaskoczenie: pierwszy bieg self-testu dał `CASE FAIL l5-dotnet-trx-options-are-the-gate-ones` ("the TRX options [] have no ..."): `@(f)` wokół funkcji, która zwraca `,$tablica`, daje tablicę w tablicy. Naprawa: przypisanie bez `@()` w `Get-LiveRunGateDotnetTestArguments` i `Get-LiveRunL5TrxOptionProblems` (ten sam commit `14fee043`; bieg 1 jest w logu `6.24-dev-selftest-7-1.log`).
- Uwaga o procesie: self-testy (polecenia 2, 3, mutacja 1) biegły bez mutexu bramki (`Local\MediaStation.Gate`); mutex trzymał dopiero bieg `dotnet test` (polecenie 6). Bramka (polecenie 8) bierze mutex sama.

**Polecenia z `## Verification`** (ALDER, kod 14fee043, logi w `%TEMP%\mediastation-briefs\`):
1. `dotnet build MediaStation.slnx`: kod 0, 10 s, 0 błędów (16 ostrzeżeń CA1416, bez związku).
2. `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` (log `6.24-dev-selftest-7-2.log`): kod 0, 277 s, `SELFTEST PASS: 232 cases`; `CASE PASS` dla `l5-dotnet-trx-options-are-the-gate-ones`, `l5-dotnet-real-command-runs-under-mtp`, `l5-real-command-needs-a-build`, `l5-probe-verdict-on-fake-output`, `l5-reads-per-module-layout`, `l5-command-lines`, `pipeline-l5-results-in-report`; linia `L5-PROBE exit=8 seconds=1.5 trx=2` (przypadek (d): 1,5 s na bieg).
3. `powershell -NoProfile -File tools/live-run.ps1 -SelfTest` (log `6.24-dev-selftest-51-1.log`): kod 0, 287 s, `SELFTEST PASS: 232 cases`, tych siedem przypadków `CASE PASS`, `L5-PROBE exit=8 seconds=1.5 trx=2`.
4. Mutacja (1): w `tools/live-run/l5.ps1` argumenty `'--report-xunit-trx', '--results-directory', $OutDir, '--results-directory-layout', 'per-module'` zamienione na `'--logger', 'trx', '--results-directory', $OutDir`, potem `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` (log `6.24-dev-mutation-1.log`): kod 1, 276 s, `SELFTEST FAIL: 4 of 232 cases`. Czerwone: `l5-command-lines` ("dotnet: dotnet [test|C:\repo\MediaStation.slnx|--filter|Category=Desktop|--logger|trx|--results-directory|C:\out dir\l5\dotnet]"), `l5-dotnet-trx-options-are-the-gate-ones` ("true sources: L5 dotnet: the TRX options [--logger trx, --results-directory <dir>] have no '--report-xunit-trx'"; "...have no '--results-directory-layout per-module'"; "L5 dotnet: --logger is not an option of Microsoft.Testing.Platform (global.json test.runner)"; "the TRX options differ: gate [...], L5 [--logger trx, --results-directory <dir>]"), `l5-dotnet-real-command-runs-under-mtp` ("exit code 5, expected 8 (zero tests) or 0"; "the runner reports a handshake failure: Handshake failures:"; linia `L5-PROBE exit=5 seconds=0.7 trx=0`) i `pipeline-l5-results-in-report` (zdarzenie `dotnet` bez formy MTP). Cofnięte przez `git checkout -- tools/live-run/l5.ps1`; `git diff --stat -- tools` puste.
5. Mutacja (2): przypadek ujemny w `l5-dotnet-trx-options-are-the-gate-ones` jest zielony w 2 i 3 (kopie `run-gates.ps1` w folderze tymczasowym dają problemy). Teksty z jednorazowego wywołania funkcji (`6.24-mutation-2.log`): kopia z `--report-trx`: "gate dotnet-test: the TRX options [--report-trx, --results-directory <dir>, --results-directory-layout per-module] have no '--report-xunit-trx'" i "the TRX options differ: gate [...], L5 [...]" (2 problemy); kopia bez `--results-directory-layout per-module`: "gate dotnet-test: the TRX options [--report-xunit-trx, --results-directory <dir>] have no '--results-directory-layout per-module'" i "the TRX options differ ..." (2 problemy); kopia bez kroku `dotnet-test`: "gate dotnet-test: the step dotnet-test is not in tools/run-gates.ps1" (1 problem).
6. `dotnet test --filter "Category!=Desktop"` (raz, log `6.24-dev-test-1.log`, pod mutexem bramki): kod 0, 145 s, `total: 6441`, `failed: 0`, `succeeded: 6441`, `skipped: 0`. Czerwonych testów brak.
7. Po bramce: `Read-LiveRunTrx -Folder "%TEMP%\mediastation-briefs\6.24-gate\trx"`: `Files` 2, `Rows` 6441, `Problems` 0, 0 wierszy innych niż `Passed`; `Rows` = `DOTNET passed=6441` bramki. Pliki (do DW-517): `...\trx\MediaStation.App.Tests\net10.0-windows_x64\<user>_ALDER_2026-12-22_01_06_49.030522.trx` i `...\trx\MediaStation.Core.Tests\net10.0_x64\<user>_ALDER_2026-12-22_01_06_49.023714.trx`.
8. `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.24` (tło, log `6.24-dev-gate-stdout.log`, logi kroków w `6.24-gate\`): ostatnia linia `GATE PASS`; `DOTNET passed=6441 failed=0 skipped=0 desktopExcluded=110`; `RUNNER dotnet passed=3813 failed=0 skipped=0`, `RUNNER vitest passed=2476 ...`, `RUNNER vitest-edge passed=112 ...`, `RUNNER node passed=175 ...`, `RUNNER selftest passed=5334 failed=0 skipped=0`, `RUNNER check passed=1836 failed=0 skipped=16`; `MAP covered=33 live-only=252 gap=0`; `selftests.log`: `PASS live-run [5.1] 286.7 s` i `PASS live-run [7] 276.3 s`, linia `L5-PROBE exit=8 seconds=1.5 trx=2` w obu. Czas bramki: 1838 s (02:06:47-02:37:25), baza ok. 1840 s; kroki: `dotnet-test` 135.3 s, `selftests` 1053.1 s, `npm-test-edge` 110.9 s. Bez czerwonego kroku, więc bez wpisu DW z przyczyny spoza kodu.

**Live (not-applicable: live checks off).** Pierwszy prawdziwy bieg L5 z testami `Category=Desktop` pod `tools/live-run.ps1`: `not-applicable`, powód `live checks off`.

**Macierz I/O.** R5-a: `l5-command-lines`. R5-b i R5-b-: `l5-reads-per-module-layout`. R5-c i R5-c-: `l5-dotnet-trx-options-are-the-gate-ones` (mutacja L5 `--logger trx`, trzy kopie bramki). R5-d: `l5-dotnet-real-command-runs-under-mtp`. R5-d- "Brak buildu": `l5-real-command-needs-a-build`. R5-d- "Ocena wyjścia": `l5-probe-verdict-on-fake-output` (7 przypadków, dwa dobre: (8, []) i (0, [])). R5-e: `pipeline-l5-results-in-report`. Każdy przypadek biegł i przeszedł w poleceniach 2, 3 i 8.

## Plan Change Log

## Review Triage Log

### 2026-12-22 — Review pass
- verdicts: 30 findings — high 0, medium 0, low 18, false 12, maybe-false 0
- lenses: blind-hunter (12), edge-case-hunter (11), verification-gap (1, in `Other findings`; 0 gaps), intent-alignment (6 divergences, descriptive)
- findings:
  - `[low]` `[reject]` blind-hunter 1: the real-command case passes when the call writes no TRX file — the story says "0 plików TRX przy zero testów to wynik poprawny" (item (d)); a guard for at least one file would contradict the intent. The option text is pinned on both sides by the rule (c), and each real run wrote 2 files (`trx=2`).
  - `[false]` `[reject]` blind-hunter 2: the old form `--logger trx` is only synthetic — mutation (1) ran the real command with `--logger trx`: exit 5, "Handshake failures:", `trx=0` (`6.24-dev-mutation-1.log`).
  - `[low]` `[reject]` blind-hunter 3: the self-test needs built test projects and starts `dotnet` — required by item (d) of the story; a missing build gives the red case `l5-real-command-needs-a-build` with the reason, and the gate runs `selftests` after `dotnet-test`. The comments that say "no process starts" are in `Invoke-L5Cases` and the seam, which still start none.
  - `[low]` `[reject]` blind-hunter 4: `Get-L5BuildProblems` accepts a stale `bin\Debug` dll — the probe judges the command shape and the exit code of the runner, not the tests; a stale dll gives the same exit 8. Unlikely, and a fix adds a timestamp rule.
  - `[low]` `[reject]` blind-hunter 5: `Get-LiveRunGateDotnetTestArguments` ignores parse errors and reads the first string constant — a gate with a syntax error fails its own run; a concatenated `Args` gives a short list, and the rule (c) turns red (loud, not a false green).
  - `[low]` `[reject]` blind-hunter 6: only the form `--opt value` is read — the gate and L5 use it; the form `--opt=value` would make the rule red (a false alarm, not a false green).
  - `[low]` `[reject]` blind-hunter 7: the L5 mutant `$noLayout` removes the last two arguments — the order is fixed by `Get-LiveRunL5Command` and pinned by `l5-command-lines`; a change of the order turns that case red first.
  - `[false]` `[reject]` blind-hunter 8: a `live-run:` line can be a false alarm — `Invoke-LiveRunProcess` reserves that prefix for its own stop notes; the output of `dotnet test` has no such line.
  - `[false]` `[reject]` blind-hunter 9: the probe adds `--no-build` and swaps the filter — the story item (d) asks for exactly this (`--no-build`, a filter with no test).
  - `[low]` `[reject]` blind-hunter 10: more layout cases (two files in a module, a legacy flat layout) — they test `Read-LiveRunTrx`, which this ticket does not change; the code reads `*.trx` recursively, and the real TRX of the gate (6441 rows, 2 files) read with `Problems` 0.
  - `[low]` `[reject]` blind-hunter 11: `Get-FakeDesktop` prefers `-TrxFolder` over `-TrxTexts` — a test helper; no caller passes both.
  - `[low]` `[patch]` blind-hunter 12: the DW-517 update and the notes carry the user name of the TRX file names and cite a temp folder — fixed: `fpiec_` replaced by `<user>_` in `deferred-work.md` and in `## Implementation Notes`; the temp path stays, because the same text says it is the gate folder of this run, and the measured numbers are in the plan.
  - `[low]` `[reject]` edge-case-hunter 1: no check of at least one TRX file — same claim as blind-hunter 1.
  - `[low]` `[reject]` edge-case-hunter 2: the depth check holds vacuously when no file exists — same claim as blind-hunter 1.
  - `[low]` `[reject]` edge-case-hunter 3: `Args` as a concatenation gives a partial list — same claim as blind-hunter 5; the result is red, not green.
  - `[low]` `[reject]` edge-case-hunter 4: `$errors` of `ParseFile` is not read — same claim as blind-hunter 5.
  - `[low]` `[reject]` edge-case-hunter 5: the form `--results-directory=<dir>` — same claim as blind-hunter 6.
  - `[low]` `[reject]` edge-case-hunter 6: a `--report-*` flag followed by a positional argument takes it as a value — in the gate and in L5 each `--report-*` flag is followed by `--results-directory`; a drift would make the lists differ (red).
  - `[false]` `[reject]` edge-case-hunter 7: a null exit code binds to 0 — `Invoke-LiveRunProcess` returns -1 when the code cannot be read, and the case passes `$run.ExitCode`.
  - `[low]` `[reject]` edge-case-hunter 8: a stale or Release-only build — same claim as blind-hunter 4.
  - `[low]` `[reject]` edge-case-hunter 9: a test project outside `tests\<folder>\` — the layout of the repository is fixed (2 projects); a new one outside it would fail the dll check loudly only if present, not silently wrong.
  - `[false]` `[reject]` edge-case-hunter 10: `Substring` of the full name against `$outDir` — `Get-ChildItem -LiteralPath $outDir` returns names with the prefix of the path it was given, so the length is the same.
  - `[false]` `[reject]` edge-case-hunter 11: the filter that is not exactly `Category=Desktop` — the hunter itself states that the case reports a problem (red), not a silent pass.
  - `[low]` `[reject]` verification-gap other 1: the depth check runs only over existing files — same claim as blind-hunter 1; the lens filed it as a note, not a gap.
  - `[false]` `[reject]` intent-alignment 1: (d) does not use `Get-LiveRunDefaultL5Invoker` — the invoker passes `command.Arguments` unchanged to the same runner `Invoke-LiveRunProcess`; the story asks for the command, not for the invoker; mutation (1) shows that a wrong command from `Get-LiveRunL5Command` reaches the real `dotnet`.
  - `[false]` `[reject]` intent-alignment 2: only a zero-test real call, and rows from fake TRX — the story item (d) asks for a filter with no test; the real rows were measured on the gate TRX (`Read-LiveRunTrx`: 6441 rows, `Problems` 0) and recorded under DW-517.
  - `[false]` `[reject]` intent-alignment 3: (b) has no change in `Read-LiveRunTrx` — the story lets the builder take the layout from the real run or the gate; the reader is recursive and the real per-module files read correctly.
  - `[false]` `[reject]` intent-alignment 4: the case (c) is in `Invoke-L5Cases`, not near the mutex case — the story says "tak jak reguła mutexu" (the pattern, with approximate lines).
  - `[false]` `[reject]` intent-alignment 5: extra checks in (d) (`live-run:` line, rows, depth) — they only make the case stricter; the intent does not exclude them.
  - `[false]` `[reject]` intent-alignment 6: mutation (2) works on text copies of the gate — the Decision of Sofia forbids a change of `tools/run-gates.ps1`; a copy is the way the story's verify (2) says ("na kopii źródła").

## Design Notes

1. **Miejsce przypadku (d).** W `tools/live-run.ps1 -SelfTest`, w bloku bez `-BreakRule`. W bramce ten self-test biegnie w kroku `selftests` (`run-gates.ps1:200`), czyli po kroku `dotnet-test` (:192), który buduje projekty testów (Debug). Kroki biegną po kolei, więc nic nie buduje w tym czasie. Przypadek biegnie 2 razy na bramkę (`live-run [5.1]` i `[7]`). Czas na ALDER (plan, ręcznie, po `dotnet build MediaStation.slnx`, 11 s): 1,5 s na bieg, czyli ok. 3 s czasu bramki. Bez buildu (np. sam `tools/live-run.ps1 -SelfTest` w świeżym worktree) przypadek jest czerwony z powodem `no build: <projekt> has no bin\Debug\*\<projekt>.dll; build the test projects first (dotnet build MediaStation.slnx, or the gate step dotnet-test)`. Sprawdzenie buildu: każdy `tests\*\*.Tests.csproj` ma `bin\Debug\*\<nazwa>.dll`. Nowy krok bramki odrzucony: zmienia `run-gates.ps1` (Never).
2. **Reguła (c).** `Get-LiveRunTrxReportOptions` daje posortowaną ordinalnie listę tekstów, np. `--report-xunit-trx`, `--results-directory <dir>`, `--results-directory-layout per-module`. Problemy dla każdej strony (`gate dotnet-test`, `L5 dotnet`): brak jednej z tych trzech opcji; `--logger` jest (tekst: `--logger is not an option of Microsoft.Testing.Platform (global.json test.runner)`). Potem: listy stron są różne (tekst: `the TRX options differ: gate [...], L5 [...]`). Brak kroku `dotnet-test` w pliku to też problem. Podział `Args`: spacje poza cudzysłowami, cudzysłowy zdjęte (`"{trx}"` → `{trx}`).
3. **Ocena wyjścia (d).** `Get-LiveRunL5ProbeProblems`: kod inny niż 8 i 0 to problem `exit code <n>, expected 8 (zero tests) or 0`; linia z `Handshake failure` to problem; linia, która zaczyna się od `live-run:` (stop, limit, brak startu), to problem. Pochodna polecenia w przypadku: wynik `Get-LiveRunL5Command` (prawdziwa funkcja), `--no-build` wstawione po ścieżce `.slnx`, jedyna wartość `Category=Desktop` po `--filter` zastąpiona przez `Category=Desktop&FullyQualifiedName=No.Such.Test` (inna liczba takich wartości to problem przypadku). Runner `Invoke-LiveRunProcess`, folder roboczy = korzeń repo, limit 5 min. Potem `Read-LiveRunTrx` na `OutDir`: `Problems` 0 i `Rows` 0; liczba plików dowolna (0 też poprawne).
4. **Fakty z planu (ALDER, 2026-12-22, `210d9576`).**
   - `dotnet test --help` (wyjście całe w `%TEMP%\mediastation-briefs\6.24-plan-dotnet-test-help.txt`, kod 0): pierwsza linia `.NET Test Command for Microsoft.Testing.Platform (opted-in via 'global.json' file). This only supports Microsoft.Testing.Platform and doesn't support VSTest.`; są `--results-directory <RESULTS_DIR>`, `--results-directory-layout <LAYOUT>`, `--report-xunit-trx`, `--report-xunit-trx-filename`; `--logger` nie ma.
   - Forma MTP (`dotnet test MediaStation.slnx --no-build --filter "Category=Desktop&FullyQualifiedName=No.Such.Test" --report-xunit-trx --results-directory <d> --results-directory-layout per-module`): kod 8, 1,5 s, „Zero tests ran” w obu modułach, 0 „Handshake failure”, 2 pliki TRX po 966 B: `<d>\MediaStation.App.Tests\net10.0-windows_x64\fpiec_ALDER_2026-12-22_00_34_44.986759.trx` i `<d>\MediaStation.Core.Tests\net10.0_x64\fpiec_ALDER_2026-12-22_00_34_44.987834.trx`; `Read-LiveRunTrx`: `Files` 2, `Rows` 0, `Problems` 0. Log `%TEMP%\mediastation-briefs\6.24-plan-d-mtp.log`.
   - Forma `--logger trx` (to samo, `--logger trx --results-directory <d>`): kod 5, 0,6 s, `Handshake failures:` dla obu DLL, 0 plików TRX. Log `%TEMP%\mediastation-briefs\6.24-plan-d-logger.log`.
   - Układ `per-module` bramki: `%TEMP%\mediastation-briefs\6.21-gate\trx\MediaStation.App.Tests\net10.0-windows_x64\*.trx` i `...\MediaStation.Core.Tests\net10.0_x64\*.trx`. Bramka 6.21: `DOTNET passed=6441`, `MAP covered=33 live-only=252 gap=0`, `PASS live-run [5.1] 282.7 s`, `PASS live-run [7] 271.9 s`, `GATE PASS`.
   - W planie nie biegł żaden pełny bieg testów (`dotnet test`, `npm test`).
5. **Powtórzenia.** Fałszywe pliki TRX powstają dziś w dwóch miejscach (szew :428 i `Get-FakeDesktop` :2681). Jedna funkcja pomocnicza ścieżki pliku dla obu: ten sam układ, jedno miejsce do zmiany.

## Verification

**Commands:** (zapisać każde z kodem wyjścia, czasem i SHA; pełne wyjście biegu testów do `%TEMP%\mediastation-briefs\6.24-dev-test-<k>.log`)
1. `dotnet build MediaStation.slnx` -- expected: kod 0 (przypadek (d) potrzebuje buildu poza bramką).
2. `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` -- expected: `SELFTEST PASS`, `CASE PASS` dla siedmiu przypadków z AC, linia `L5-PROBE exit=8 ...` (albo `exit=0`); zapisać czas przypadku (d) z linii `L5-PROBE`.
3. `powershell -NoProfile -File tools/live-run.ps1 -SelfTest` -- expected: jak 2, w 5.1.
4. Mutacja (1), jednorazowa: w `tools/live-run/l5.ps1` `'--report-xunit-trx'` → `'--logger', 'trx'` (bez `--results-directory-layout per-module`), potem `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest`, potem `git checkout -- tools/live-run/l5.ps1` i `git diff --stat` puste -- expected: exit 1; `CASE FAIL l5-dotnet-trx-options-are-the-gate-ones` (szczegół z `--logger is not an option`), `CASE FAIL l5-dotnet-real-command-runs-under-mtp` (szczegół z `exit code 5` albo `Handshake failure`), `CASE FAIL l5-command-lines`; zapisać nazwy i komunikaty.
5. Mutacja (2): dowód to przypadek ujemny w `l5-dotnet-trx-options-are-the-gate-ones` (kopie `run-gates.ps1` w folderze tymczasowym, R5-c-) zielony w 2 i 3; zapisać teksty problemów kopii (np. z wydruku w przypadku przy błędzie albo z jednorazowego wywołania funkcji).
6. `dotnet test --filter "Category!=Desktop"` (raz, log `6.24-dev-test-1.log`) -- expected: kod 0, 0 failed.
7. Po bramce: `. ./tools/live-run/l5.ps1; Read-LiveRunTrx -Folder "$env:TEMP\mediastation-briefs\6.24-gate\trx"` -- expected: `Problems` 0, `Rows` = `DOTNET passed` bramki; ścieżki plików do DW-517.
8. `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.24` w tle, limit ≥ 45 min, czekać w tej samej turze na `GATE PASS` albo `GATE FAIL` -- expected: `GATE PASS`; `MAP covered=<a> live-only=<b> gap=0`, `<a>` ≥ 33; `PASS live-run [5.1]` i `[7]` w `selftests.log`; linia `L5-PROBE` w wyjściu self-testu; czas bramki (suma kroków) porównany z bazą ok. 1840 s.

**Live (not-applicable: live checks off):**
- Pierwszy prawdziwy bieg L5 `dotnet test MediaStation.slnx --filter "Category=Desktop" --report-xunit-trx ...` z testami pulpitu pod `tools/live-run.ps1` (10 pozycji `desktop:<klasa>` z wynikiem z TRX) -- `not-applicable`, powód `live checks off`; biegnie w żywym biegu epiki, gdy użytkownik włączy `live_run`.

## Auto Run Result

Status: built
Stage: dev (bmad-build-auto, route `full`, review `thorough`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), base `210d95766bb89c158abb257b2791b18dc36a393d`, 2026-12-22.

**Summary of the change.** The L5 `dotnet` command of the live-run script now has the MTP form of the step `dotnet-test` of the gate: `--report-xunit-trx --results-directory <dir> --results-directory-layout per-module` (no `--logger`). The self-test got the sync rule with the gate (c, read from the syntax tree), a real run of the command shape on an empty filter (d: exit 8, 2 TRX files, 1.5 s), the per-module layout of the fake TRX (b, e) and the pinned command text (e). `tools/run-gates.ps1` is not changed.

**Files changed.**
- `tools/live-run/l5.ps1`: the command, the comments, and 5 new functions (`Split-LiveRunCommandText`, `Get-LiveRunGateDotnetTestArguments`, `Get-LiveRunTrxReportOptions`, `Get-LiveRunL5TrxOptionProblems`, `Get-LiveRunL5ProbeProblems`).
- `tools/live-run.ps1`: `Write-FakeTrxFile`, `-TrxFolder` of `Get-FakeDesktop`, the pinned texts, 5 new cases, `Get-L5BuildProblems`, `Invoke-L5RealCommandCases` (called in `Invoke-LiveRunSelfTest`).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: an Update line under DW-517.
- this plan: `## Implementation Notes`, `## Review Triage Log`, status.

**Review.** 4 lenses (blind-hunter, edge-case-hunter, verification-gap, intent-alignment), 30 findings: high 0, medium 0, low 18, false 12. Patches applied: 1 (the user name of the TRX file names in `deferred-work.md` and in the notes). Deferred: 0 (no new DW entry). Rejected: 29, each with its reason in `## Review Triage Log` (main reasons: the story accepts 0 TRX files at zero tests; the gate and L5 use only the form `--option value`, and any other form makes the rule red, not green; `Read-LiveRunTrx` is not changed). Follow-up review recommendation: `false` (no patched `high`, fewer than two patched `medium`; patched by verdict: high 0, medium 0, low 1).

**Verification.** On ALDER, commit `14fee043`: `dotnet build` exit 0; `live-run.ps1 -SelfTest` in 7 and in 5.1: exit 0, 232 cases, the 7 cases of the acceptance criteria `CASE PASS`; mutation (1): exit 1 with `CASE FAIL l5-command-lines`, `l5-dotnet-trx-options-are-the-gate-ones`, `l5-dotnet-real-command-runs-under-mtp` (exit code 5, "Handshake failures:") and `pipeline-l5-results-in-report`; mutation (2): 3 gate copies give 1-2 problems each; `dotnet test --filter "Category!=Desktop"`: exit 0, 6441 passed, 0 failed; `Read-LiveRunTrx` on the gate TRX: `Files` 2, `Rows` 6441, `Problems` 0; `tools/run-gates.ps1 -Ref 6.24`: `GATE PASS`, `MAP covered=33 live-only=252 gap=0`, `PASS live-run [5.1]` and `[7]`, gate time 1838 s (base about 1840 s). The review patch changed only text of `deferred-work.md` and of this plan. Details: `## Implementation Notes`. Live checks: `not-applicable`, reason `live checks off`.

**Residual risks.** The rows of a real `Category=Desktop` run (skips of DW-310 and DW-311, `NotRunnable` rows) are not measured; they wait for the first live run (DW-517 stays `open`). The sentence of AD-22 about the L5 command (`dotnet test --filter "Category=Desktop"`) is for Winston through the Initiative Lead; this ticket does not change the architecture. The self-tests (commands 2, 3 and mutation 1) ran without the gate mutex; only command 6 held it.
