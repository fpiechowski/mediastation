---
title: 'Pozycje M3 i install#6 sprawdzają produkt, nie kopię (retro R1)'
type: chore
ticket: '9'
created: '2026-12-12'
status: ready-for-dev
baseline_revision: '7afac182c7b2de5dbbbe77b5f06adb685998bfb8'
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

**Problem:** Dwie pozycje mapy (`check-moonlight-host#M3`, `check-install#6`) mają status `covered`, ale ich testy sprawdzają kopię, nie produkt (retro epic-luki-mapy, D1, D2, D5). M3: test woła `MoonlightCli.HostEnabledFields` wprost, a wywołania w `CompositionRoot.cs:684` nic nie sprawdza. install#6: `SupervisorStandIn` kopiuje prywatny `SuperviseMode.ProcessChildLauncher`; test czyta procesy raz po oknie ciszy; sprzątanie przerywa się na `Win32Exception` i `FailException` i nie sprawdza tożsamości pid.

**Approach:** M3: reguła źródłowa w teście, który mapa już wskazuje: test czyta `CompositionRoot.cs` i wymaga dokładnego wywołania `HostEnabledFields` z `config.Settings.MoonlightExe`. install#6: `ProcessChildLauncher` staje się `internal`, `SupervisorStandIn` używa go zamiast kopii; test czyta procesy co 250 ms przez całe okno ciszy; sprzątanie idzie dalej po tych wyjątkach i otwiera pid tylko z właściwym obrazem i czasem startu. Mapa: tylko nowe `reason` obu pozycji.

## Boundaries & Constraints

**Always:**
- Zmieniane pliki: `src/MediaStation.App/Supervise/SuperviseMode.cs` (tylko `private` → `internal` przy `ProcessChildLauncher`, plus opcjonalnie jedna linia `<summary>`), `tests/MediaStation.App.Tests/SupervisorStandIn.cs`, `tests/MediaStation.App.Tests/SupervisorKillTests.cs`, `tests/MediaStation.Core.Tests/MoonlightHostTests.cs`, `tools/coverage-map.json` (tylko `reason` dwóch pozycji), ten plan. Przy odroczeniu `medium`/`high` także `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (nagłówek `### DW-NEW-5.9-<k>: <title>`, k od 1).
- Nazwy testów, które mapa wskazuje, zostają bez zmian (`tests` w mapie bez zmian). Nowe testy pomocnicze (d) mają nowe nazwy i nie idą do mapy.
- Każde czekanie na warunek przez `TestWait` (`UntilAsync`, `HangGuard` 30 s). Okno ciszy (`QuietWindow`, 5 s) to czas obserwacji, nie limit czekania; odczyty co 250 ms (`Task.Delay` z tokenem testu).
- Wszystkie procesy testu bez okna (`CreateNoWindow = true`, `UseShellExecute = false`), zakończone w `finally`.
- Pliki: UTF-8 bez BOM, CRLF (wszystkie sześć plików ma dziś CRLF), wcięcie jak w pliku. Mapa: ASCII, kolejność pól `id`, `status`, `tests`, `reason`. Po każdej edycji `git diff --stat` (tylko twoje linie; AGENTS.md, „Known pitfalls”: edycje przez PowerShell albo narzędzie Edit, bez `sed -i` i heredoc).
- Mutacje M1–M3 tylko w kopii roboczej; `git restore` przed commitem.

**Never:**
- Nie zmieniać `src/MediaStation.App/CompositionRoot.cs` (decyzja niżej) ani innego pliku `src/` poza `SuperviseMode.cs`; bez zmiany działania produktu.
- Nie zmieniać `tools/check-*.ps1`, `tools/run-gates.ps1`, `tools/test-coverage-map.ps1`, architektury, statusów ani listy `tests` w mapie. Nic dla DW-410. Bez `ProjectReference` do `MediaStation.App` i bez nowego projektu.
- Nie uruchamiać `MediaStation.exe`, żywych checków, Edge z oknem ani testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| M3: reguła źródłowa | `src/MediaStation.App/CompositionRoot.cs` z repo (bez linii `//`, białe znaki zwinięte do jednej spacji) | ciało `CreateMoonlightHost` (od `IAppHostPort CreateMoonlightHost(` do następnego `private static`) ma dokładnie raz `log.Info(Src, "moonlightHostEnabled", MoonlightCli.HostEnabledFields(apps.Count, config.Settings.MoonlightExe, programFiles, File.Exists));`, ma `var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);` i przekazuje `MoonlightHost` ciąg `() => config.Settings.MoonlightExe, programFiles, File.Exists,`; plik ma `private const string Src = "app";`; literał `"moonlightHostEnabled"` występuje w plikach `*.cs` pod `src/MediaStation.App` dokładnie raz | komunikat asercji nazywa plik, metodę i oczekiwane wywołanie |
| M3: reszta testu | jak dziś (brakujący plik, kontrola, `Rig`) | bez zmian | bez zmian |
| install#6: okno ciszy | nadzorca zabity bez drzewa, koniec nadzorcy | odczyt co 250 ms od końca nadzorcy, ostatni przy `elapsed >= QuietWindow`; w każdym odczycie: dziecko żyje, procesy obrazu exe = {C}, jeden `superviseChildStarted`; liczba odczytów >= 2 | komunikat podaje numer odczytu i czas od zabicia |
| install#6: tożsamość pid | pid z logu nadzorcy | `Process` otwarty tylko, gdy `Win32ProcessIdentity.TryGet(pid)` daje obraz = ścieżka exe (bez wielkości liter) i `StartTime >= ` czas startu nadzorcy; w ciele testu brak → `Assert.Fail`, w sprzątaniu brak → pomiń pid | `ArgumentException` z `GetProcessById` → brak |
| Sprzątanie | krok kończy się `Win32Exception` albo `FailException` | następne kroki biegną (nadzorca, każde dziecko, folder); błąd zapisany; `InvalidOperationException` = proces już skończony, bez błędu; gdy ciało testu przeszło, a sprzątanie ma błędy → `Assert.Fail` z ich listą | błąd sprzątania nigdy nie zastępuje błędu ciała |
| Mutacja M1 | `CompositionRoot.cs:684`: `null` zamiast `config.Settings.MoonlightExe` | test M3 czerwony | po przywróceniu zielony |
| Mutacja M2 | `SuperviseMode.ProcessChildLauncher.Start`: dziecko w job object z `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`, uchwyt w polu statycznym | test install#6 czerwony („The child of the killed supervisor ended”) | po przywróceniu zielony |
| Mutacja M3 | kopia robocza testu: w oknie ciszy, przy `elapsed >= 1 s`, test startuje proces exe w roli dziecka (zmienne `FolderVariable`, `DOTNET_STARTUP_HOOKS`, `MEDIASTATION_SUPERVISOR_PID` = pid martwego nadzorcy) i zabija go przy `elapsed >= 2 s` | test install#6 czerwony na zbiorze procesów (odczyt w środku okna) | proces mutacji zabity w `finally` |

</intent-contract>

## Code Map

Maszyna planu: ALDER (host `ALDER`, płyta `B760 Pro RS/D4`), baza `7afac182c7b2de5dbbbe77b5f06adb685998bfb8`.

- `src/MediaStation.App/CompositionRoot.cs:680-703` -- tylko do odczytu. `CreateMoonlightHost`: `:682` `apps`, `:683` `programFiles`, `:684` wpis `moonlightHostEnabled`, `:691-693` getter, `programFiles`, `File.Exists` dla `MoonlightHost`. `:44` `private const string Src = "app";`. Plik nie jest linkowany w żadnym projekcie testów (WPF, ok. 100 zależności).
- `src/MediaStation.App/Supervise/SuperviseMode.cs:79` -- `private sealed class ProcessChildLauncher(int supervisorPid)` → `internal`. `ProcessChild` (`:89`) już `internal`. Plik linkowany w `MediaStation.App.Tests` (`App\SuperviseMode.cs`).
- `tests/MediaStation.App.Tests/SupervisorStandIn.cs` -- `:62` `new ProcessChildLauncher(supervisorPid)` → `new SuperviseMode.ProcessChildLauncher(supervisorPid)`; usunąć kopię `:94-103` i nieużywane `using` (`System.ComponentModel`, `System.Diagnostics`, jeśli nic ich nie używa); poprawić `<summary>` `:16-17` (launcher produktu, nie kopia).
- `tests/MediaStation.App.Tests/SupervisorKillTests.cs` -- `:61` `GetProcessById` → pomocnik tożsamości; `:69-74` jeden odczyt → pętla odczytów; `:98-154` `EndChildrenAsync`, `EndAsync` → sprzątanie, które idzie dalej i zbiera błędy; `:76-94` zagnieżdżone `finally` zostaje w tej samej kolejności (nadzorca, dzieci, folder).
- `src/MediaStation.App/Platform/System/Win32ProcessIdentity.cs` i `src/MediaStation.App/Platform/Audio/ProcessIdentity.cs` -- tylko do odczytu, już linkowane w `MediaStation.App.Tests`; `TryGet(pid)` → `ProcessIdentity(StartTime UTC, Exe)` albo `null`, nie rzuca. Użyć do sprawdzenia obrazu i czasu startu.
- `tests/MediaStation.Core.Tests/TestWait.cs` -- tylko do odczytu; `UntilAsync` rzuca `Xunit.Sdk.FailException` (`Assert.Fail`) po `HangGuard`.
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` -- test `A_missing_client_file_logs_moonlightHostEnabled_with_clientExe_null_and_fails_the_start_with_that_path` (ok. `:727`): na początku wywołać nowy prywatny pomocnik reguły źródłowej; pomocnik i `FindRepositoryRoot` (szuka `MediaStation.slnx` w górę od `AppContext.BaseDirectory`) w tej samej klasie. Wzór reguły: `tests/MediaStation.App.Tests/WindowGhostingStartupTests.cs:72-118` (`App_startup_calls_the_seam...`, `CountOf`, `FindRepositoryRoot`).
- `tools/coverage-map.json` -- `check-install#6` (ok. `:529`) i `check-moonlight-host#M3` (ok. `:827`): tylko `reason` (tekst w Design Notes). Dziś `covered=33 live-only=252 gap=0`; po zmianie to samo.
- `tools/run-gates.ps1` -- tylko do odczytu; `-Ref`, `-LogDir`; krok `dotnet-test` = `dotnet test MediaStation.slnx --filter "Category!=Desktop"`; inwentarz `<LogDir>\inventory\dotnet.jsonl`.

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.App/Supervise/SuperviseMode.cs` -- `ProcessChildLauncher` z `private` na `internal`; opcjonalnie `<summary>`: „internal for the test of check-install#6 (ticket 5.9)” -- test używa launchera produktu (b).
- [ ] `tests/MediaStation.App.Tests/SupervisorStandIn.cs` -- użyć `SuperviseMode.ProcessChildLauncher`, usunąć kopię i nieużywane `using`, poprawić `<summary>` -- koniec kopii (D2).
- [ ] `tests/MediaStation.App.Tests/SupervisorKillTests.cs` -- (c) pętla odczytów z macierzy (stała `SampleInterval = 250 ms`, `Stopwatch` od końca nadzorcy, ostatni odczyt przy `elapsed >= QuietWindow`, `Assert.True(samples >= 2)`); (d) pomocnik `internal static Process? OpenOwnProcess(int pid, string exe, DateTimeOffset notBefore)` (najpierw `GetProcessById`, potem `Win32ProcessIdentity.TryGet` przy otwartym uchwycie; `notBefore` = `StartTime` nadzorcy z `TryGet(supervisor.Id)`), użyty w ciele (`:61`) i w sprzątaniu; sprzątanie jako `internal static Task<List<string>> EndAllAsync(IEnumerable<Func<Task>> steps)`: każdy krok biegnie, `InvalidOperationException` = bez błędu, `Win32Exception` i `FailException` = zapis błędu i dalej; flaga `bodyPassed` na końcu `try`, a po sprzątaniu `Assert.Fail` z listą błędów tylko przy `bodyPassed`. Dwa nowe `[Fact]`: `The_cleanup_runs_every_step_after_a_Win32Exception_or_a_FailException` (kroki-zaślepki: `Win32Exception`, `FailException`, `InvalidOperationException`, krok zapisujący wykonanie → wszystkie 4 wykonane, 2 błędy) i `A_pid_is_opened_only_with_the_image_and_a_start_time_not_before_the_given_time` (własny proces: `Environment.ProcessPath` i czas w przeszłości → proces; inna ścieżka → `null`; `notBefore` = teraz + 1 h → `null`; pid `-1` → `null`) -- (c), (d), D5.
- [ ] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` -- reguła źródłowa z macierzy w teście M3 (bez zmiany nazwy) -- (a), D1.
- [ ] `tools/coverage-map.json` -- nowe `reason` obu pozycji (Design Notes) -- (e).
- [ ] Mutacje M1, M2, M3 -- w kopii roboczej, każda z filtrem z AC 1; zapis w `## Verification` (komenda, kod, nazwa czerwonego testu, komunikat asercji); potem `git restore` i `git diff --stat` bez mutacji.
- [ ] ten plan, `## Verification` -- zapis każdej komendy: komenda, kod wyjścia, commit, ścieżka logu, nazwy czerwonych testów; czas bramki.

**Acceptance Criteria:**
- Given gałąź, when `dotnet test --project tests/MediaStation.App.Tests --filter "FullyQualifiedName~SupervisorKillTests&Category!=Desktop"` i `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~MoonlightHostTests.A_missing_client_file_logs&Category!=Desktop"`, then oba kody 0: 3 passed i 1 passed, 0 skipped.
- Given mutacja M1, when drugi filtr z AC 1, then kod różny od 0 i czerwony `MoonlightHostTests.A_missing_client_file_logs_moonlightHostEnabled_with_clientExe_null_and_fails_the_start_with_that_path`; given M2 albo M3, when pierwszy filtr, then kod różny od 0 i czerwony `SupervisorKillTests.Killing_the_supervisor_leaves_its_child_running_and_starts_nothing_new`; po przywróceniu oba kody 0.
- Given liczba procesów `MediaStation.App.Tests.exe` z folderu wyjścia tej gałęzi (`Get-CimInstance Win32_Process`, `ExecutablePath`) przed biegiem z AC 1 i przed każdą mutacją M2, M3, when bieg się kończy, then liczba jest taka sama.
- Given gałąź, when `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.9 -LogDir %TEMP%\mediastation-briefs\5.9-gate` biegnie w tle (limit ≥ 45 min), then `GATE PASS`, kod 0, `DOTNET ... failed=0`, `MAP covered=33 live-only=252 gap=0`, `MAPTEST PASS`, `dotnet.jsonl` ma rekord `PASS` dla obu nazw z mapy; plan zapisuje czas bramki (ścienny i suma kroków) i różnicę od 1208 s.
- Given gałąź, when `git diff 7afac182c7b2de5dbbbe77b5f06adb685998bfb8 -- tools/coverage-map.json`, then zmienione są tylko dwie linie `reason`; when `git diff --stat 7afac182c7b2de5dbbbe77b5f06adb685998bfb8 -- src`, then tylko `SuperviseMode.cs`; when `git diff --stat 7afac182c7b2de5dbbbe77b5f06adb685998bfb8 -- tools/check-*.ps1 tools/run-gates.ps1 tools/test-coverage-map.ps1`, then wynik pusty.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Decyzja (2026-12-12 (auto), plan 5.9): M3 dostaje regułę źródłową, nie szew w `CompositionRoot`. Powody: `CompositionRoot.cs` nie kompiluje się w projekcie testów (WPF, ok. 100 typów App; projekty testów linkują pliki, `MediaStation.App` to WinExe z buildem web, bez `ProjectReference`). Szew `internal` w osobnym pliku `partial` przesuwa tylko problem: wywołanie szwu w `CreateMoonlightHost` dalej nie ma testu, a mutacja z verify (1) w `CompositionRoot.cs` zostaje zielona. Reguła źródłowa przypina właśnie to wywołanie i ma wzór w repo (`WindowGhostingStartupTests`, `AppManifestSourceTests`). Zmiana `src/` w tym tickecie to więc tylko widoczność `ProcessChildLauncher`. Ticket wymienia `CompositionRoot.cs` w „Pliki”; zostaje bez zmian.

Decyzja (2026-12-12 (auto), plan 5.9): reguła jest w teście, który mapa już wskazuje (nazwa bez zmian, `tests` w mapie bez zmian), bo verify (1) wymaga czerwieni „testu M3”. Kolejność w teście: najpierw reguła, potem dzisiejsze asercje.

Decyzja (2026-12-12 (auto), plan 5.9): mutacja M3 pokazuje, że odczyty są w środku okna (proces żyje od 1 s do 2 s okna i znika przed końcem; jeden odczyt na końcu by go nie widział). Rola dziecka z pidem martwego nadzorcy pisze `readySignalFailed` i śpi (`ReadinessSignal.cs`), więc żyje do zabicia.

Szkic M2 (tylko kopia robocza `SuperviseMode.cs`): `CreateJobObjectW(0, null)`, `SetInformationJobObject(job, 9 /* JobObjectExtendedLimitInformation */, ref info, size)` z `info.BasicLimitInformation.LimitFlags = 0x2000`, `AssignProcessToJobObject(job, process.Handle)`; uchwyt `job` w polu `static`, nigdy nie zamknięty (system zamyka go ze śmiercią nadzorcy i kończy dziecko). Struktury i `DllImport` w tej samej kopii.

Szkic sprzątania (5–10 linii):
```csharp
var errors = await EndAllAsync([() => EndAsync(supervisor), () => EndAsync(child), .. otherChildren, () => { DeleteFolder(folder); return Task.CompletedTask; }]);
if (bodyPassed && errors.Count > 0) Assert.Fail("Cleanup failed: " + string.Join("; ", errors));
```
`otherChildren` to kroki dla pidów z logu (bez `child`) przez `OpenOwnProcess`; pid, który nie przejdzie tożsamości, nie dostaje kroku.

Nowe `reason` w mapie (angielski, ASCII):
- `check-install#6`: `the test starts a real windowless supervisor (a stand-in exe of the test project that runs the real SupervisorRun with the product's child launcher of SuperviseMode, linked from its source, so a change of how the product starts the child, such as a kill-on-close job, fails the test) and its child (the same exe, which signals readiness like the real child and then sleeps), waits for superviseChildStarted and superviseChildReady, kills the supervisor without its tree (like Stop-Process) and reads the processes every 250 ms for 5 s (at least two reads): each read sees the same child alive, no other process of the exe and one superviseChildStarted; the real MediaStation child with its home screen and the scheduled task with its job stay in the live check (AD-18)`.
- `check-moonlight-host#M3`: `the test reads src/MediaStation.App/CompositionRoot.cs and requires that CreateMoonlightHost logs moonlightHostEnabled once, as MoonlightCli.HostEnabledFields(apps.Count, config.Settings.MoonlightExe, programFiles, File.Exists), with the same exe getter, programFiles and File.Exists that it gives MoonlightHost, and that no other source file of the app logs that entry; it then builds those fields with a real missing file (clientExe null, written as null in the JSON line; an existing file gives its path), and the real MoonlightHost with the same missing file fails the start with clientNotFound and that path and starts nothing; the composition root does not run in the test, and the real settings.json, the installed client and the failed tile on screen stay in the live check (AD-18)`.

## Verification

Każdy pełny bieg testów: całe wyjście do `%TEMP%\mediastation-briefs\5.9-<etap>-test-<k>.log` (albo ścieżki z briefu etapu); w planie ścieżka, kod wyjścia, commit i nazwa każdego czerwonego testu.

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez nowych ostrzeżeń w zmienionych plikach.
- Dwa filtry z AC 1 -- expected: kody 0, 3 passed i 1 passed, 0 skipped; liczba procesów exe przed i po bez zmian (AC 3).
- Mutacje M1, M2, M3 z filtrami z AC 2 -- expected: jak AC 2, z komunikatem asercji w planie; po `git restore` `git diff --stat` bez mutacji.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~MoonlightHostTests&Category!=Desktop"` -- expected: kod 0.
- `dotnet test --project tests/MediaStation.App.Tests --filter "Category!=Desktop"` -- expected: kod 0 (launcher `internal` nie zmienia innych testów).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.9 -LogDir %TEMP%\mediastation-briefs\5.9-gate` w tle, limit ≥ 45 min (ok. 20 min), czekać w tej samej turze do `GATE PASS`/`GATE FAIL` -- expected: AC 4. Krok `dotnet-test` bramki to pełny `dotnet test --filter "Category!=Desktop"`; jego log skopiować do pliku logu testów etapu. Czas: ścienny i suma kroków, różnica od 1208 s (Notes epiki 2026-12-12). `FAIL gate-mutex` = could-not-run, nie czerwień.
- `Select-String` na `<LogDir>\inventory\dotnet.jsonl` dla dwóch nazw z mapy -- expected: 2 rekordy `PASS`.
- Trzy `git diff` z AC 5 -- expected: jak AC 5.

**Live (not-applicable: live checks off):**
- `tools/check-install.ps1` krok 6 (prawdziwy `MediaStation.exe --supervise` z zadania, `Stop-Process` nadzorcy, 10 s bez nowego procesu) i `tools/check-moonlight-host.ps1` krok M3 (prawdziwy `settings.json` z brakującym klientem, kafel `starting>failed`): `not-applicable`, powód `live checks off`; etap weryfikacji też wyłączony.

**Record (plan, ALDER `B760 Pro RS/D4`, 2026-12-12, baza `7afac182c7b2de5dbbbe77b5f06adb685998bfb8`):**
- Maszyna: `ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`.
- `git merge-base --is-ancestor 7afac182c7b2de5dbbbe77b5f06adb685998bfb8 HEAD`: kod 0; gałąź `ticket/5.9-pozycje-m3-i-install-6-sprawdzaja-produkt-nie-kopie`; `git add --refresh -- .` kod 0, `git status --short` pusty; HEAD `7afac182c7b2de5dbbbe77b5f06adb685998bfb8`.
- `git grep -n moonlightHostEnabled -- src`: kod `.cs` z literałem tylko w `CompositionRoot.cs:684` (drugi wynik to komentarz `<summary>` w `MoonlightCli.cs:67`, bez cudzysłowów, więc reguła liczy literał z cudzysłowami).
- Pliki docelowe: CRLF, bez BOM (sprawdzone bajtowo).
- Pełnych biegów testów w etapie planu nie było (brak logów `5.9-plan-test-<k>.log`).

## Auto Run Result

Etap planu (2026-12-12, ALDER `B760 Pro RS/D4`, route `full` pinned, risk `medium`), zatrzymanie po planie (`Halt after planning.`). Status jest we front matter.

**Wynik:** plan napisany. Decyzje `(auto)`: M3 przez regułę źródłową w teście, który mapa wskazuje (bez zmiany `CompositionRoot.cs`; jedyna zmiana `src/` to `internal` przy `SuperviseMode.ProcessChildLauncher`); mutacja M3 (proces w środku okna ciszy) jako dowód odczytów przez całe okno. Nazwy testów w mapie i statusy bez zmian; zmieniają się tylko dwa `reason`.

**Open:** brak. Żadne wyrażenie AD nie wymaga zmiany.
