---
title: 'Pozycje M3 i install#6 sprawdzają produkt, nie kopię (retro R1)'
type: chore
ticket: '9'
created: '2026-12-12'
status: built
baseline_revision: '7afac182c7b2de5dbbbe77b5f06adb685998bfb8'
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
      DW-NEW-5.9-1: test check-install#6 uruchamia ProcessChildLauncher, ale nie przypina jego użycia w SuperviseMode.Start.
    evidence: |-
      SupervisorStandIn buduje własne SupervisorPorts i woła new SuperviseMode.ProcessChildLauncher(supervisorPid); SuperviseMode.Start nie biegnie w teście. Zmiana w Start (opakowanie launchera, inny pid) zostawia test zielony; SuperviseModeSourceTests nie sprawdza pierwszego portu.
    location: >-
      src/MediaStation.App/Supervise/SuperviseMode.cs:38-39
    severity: medium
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
- [x] `src/MediaStation.App/Supervise/SuperviseMode.cs` -- `ProcessChildLauncher` z `private` na `internal`; opcjonalnie `<summary>`: „internal for the test of check-install#6 (ticket 5.9)” -- test używa launchera produktu (b).
- [x] `tests/MediaStation.App.Tests/SupervisorStandIn.cs` -- użyć `SuperviseMode.ProcessChildLauncher`, usunąć kopię i nieużywane `using`, poprawić `<summary>` -- koniec kopii (D2).
- [x] `tests/MediaStation.App.Tests/SupervisorKillTests.cs` -- (c) pętla odczytów z macierzy (stała `SampleInterval = 250 ms`, `Stopwatch` od końca nadzorcy, ostatni odczyt przy `elapsed >= QuietWindow`, `Assert.True(samples >= 2)`); (d) pomocnik `internal static Process? OpenOwnProcess(int pid, string exe, DateTimeOffset notBefore)` (najpierw `GetProcessById`, potem `Win32ProcessIdentity.TryGet` przy otwartym uchwycie; `notBefore` = `StartTime` nadzorcy z `TryGet(supervisor.Id)`), użyty w ciele (`:61`) i w sprzątaniu; sprzątanie jako `internal static Task<List<string>> EndAllAsync(IEnumerable<Func<Task>> steps)`: każdy krok biegnie, `InvalidOperationException` = bez błędu, `Win32Exception` i `FailException` = zapis błędu i dalej; flaga `bodyPassed` na końcu `try`, a po sprzątaniu `Assert.Fail` z listą błędów tylko przy `bodyPassed`. Dwa nowe `[Fact]`: `The_cleanup_runs_every_step_after_a_Win32Exception_or_a_FailException` (kroki-zaślepki: `Win32Exception`, `FailException`, `InvalidOperationException`, krok zapisujący wykonanie → wszystkie 4 wykonane, 2 błędy) i `A_pid_is_opened_only_with_the_image_and_a_start_time_not_before_the_given_time` (własny proces: `Environment.ProcessPath` i czas w przeszłości → proces; inna ścieżka → `null`; `notBefore` = teraz + 1 h → `null`; pid `-1` → `null`) -- (c), (d), D5.
- [x] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` -- reguła źródłowa z macierzy w teście M3 (bez zmiany nazwy) -- (a), D1.
- [x] `tools/coverage-map.json` -- nowe `reason` obu pozycji (Design Notes) -- (e).
- [x] Mutacje M1, M2, M3 -- w kopii roboczej, każda z filtrem z AC 1; zapis w `## Verification` (komenda, kod, nazwa czerwonego testu, komunikat asercji); potem `git restore` i `git diff --stat` bez mutacji.
- [x] ten plan, `## Verification` -- zapis każdej komendy: komenda, kod wyjścia, commit, ścieżka logu, nazwy czerwonych testów; czas bramki.

**Acceptance Criteria:**
- Given gałąź, when `dotnet test --project tests/MediaStation.App.Tests --filter "FullyQualifiedName~SupervisorKillTests&Category!=Desktop"` i `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~MoonlightHostTests.A_missing_client_file_logs&Category!=Desktop"`, then oba kody 0: 3 passed i 1 passed, 0 skipped.
- Given mutacja M1, when drugi filtr z AC 1, then kod różny od 0 i czerwony `MoonlightHostTests.A_missing_client_file_logs_moonlightHostEnabled_with_clientExe_null_and_fails_the_start_with_that_path`; given M2 albo M3, when pierwszy filtr, then kod różny od 0 i czerwony `SupervisorKillTests.Killing_the_supervisor_leaves_its_child_running_and_starts_nothing_new`; po przywróceniu oba kody 0.
- Given liczba procesów `MediaStation.App.Tests.exe` z folderu wyjścia tej gałęzi (`Get-CimInstance Win32_Process`, `ExecutablePath`) przed biegiem z AC 1 i przed każdą mutacją M2, M3, when bieg się kończy, then liczba jest taka sama.
- Given gałąź, when `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.9 -LogDir %TEMP%\mediastation-briefs\5.9-gate` biegnie w tle (limit ≥ 45 min), then `GATE PASS`, kod 0, `DOTNET ... failed=0`, `MAP covered=33 live-only=252 gap=0`, `MAPTEST PASS`, `dotnet.jsonl` ma rekord `PASS` dla obu nazw z mapy; plan zapisuje czas bramki (ścienny i suma kroków) i różnicę od 1208 s.
- Given gałąź, when `git diff 7afac182c7b2de5dbbbe77b5f06adb685998bfb8 -- tools/coverage-map.json`, then zmienione są tylko dwie linie `reason`; when `git diff --stat 7afac182c7b2de5dbbbe77b5f06adb685998bfb8 -- src`, then tylko `SuperviseMode.cs`; when `git diff --stat 7afac182c7b2de5dbbbe77b5f06adb685998bfb8 -- tools/check-*.ps1 tools/run-gates.ps1 tools/test-coverage-map.ps1`, then wynik pusty.

## Implementation Notes

Etap dev (2026-12-12, ALDER `B760 Pro RS/D4`, baza `7afac182c7b2de5dbbbe77b5f06adb685998bfb8`), kod w `683e12d9`, poprawki przeglądu w `70d16630`.

- `SuperviseMode.cs`: `ProcessChildLauncher` `private` → `internal` plus jedna linia `<summary>`. Żadna inna zmiana `src/`. `CompositionRoot.cs` bez zmian (decyzja planu: reguła źródłowa).
- `SupervisorStandIn.cs`: używa `SuperviseMode.ProcessChildLauncher`; kopia i dwa nieużywane `using` usunięte; `<summary>` poprawiony.
- `SupervisorKillTests.cs`: pętla odczytów co `SampleInterval` (250 ms) przez całe `QuietWindow`, w każdym odczycie dziecko żyje, zbiór procesów obrazu = {C}, jeden `superviseChildStarted`, na końcu `samples >= 2`; `OpenOwnProcess` (obraz bez wielkości liter, `StartTime >= notBefore`, `pid <= 0` i `ArgumentException` → `null`); `EndAllAsync` (idzie dalej po `Win32Exception` i `FailException`, `InvalidOperationException` = proces skończony); `bodyPassed` gate: błąd sprzątania nie zastępuje błędu ciała; dwa nowe `[Fact]` (bez wpisu w mapie).
- `MoonlightHostTests.cs`: `AssertCompositionRootLogsHostEnabledFromTheConfiguredExe` na początku testu M3 (nazwa testu bez zmian), z `CountOf` i `FindRepositoryRoot`.
- `coverage-map.json`: tylko `reason` obu pozycji; `tests` i `status` bez zmian.
- Pierwszy bieg testu install#6 (`5.9-dev-test-1.log`) był czerwony: `child.Id` czytane po `Dispose` w sprzątaniu (`InvalidOperationException`). Poprawka: `childId` czytane przed `EndAsync`. Po niej zielono (`5.9-dev-test-3.log`).
- Mutacja M3 wymaga procesu w roli dziecka z pidem martwego nadzorcy; zadziałała jak w Design Notes (czerwień na zbiorze procesów w środku okna).

## Plan Change Log

## Review Triage Log

### 2026-12-12 — Review pass
- verdicts: 31 findings — high 0, medium 1, low 29, false 1, maybe-false 0
- lenses: blind-hunter 8, edge-case-hunter 18, verification-gap 3, intent-alignment 2 (opis, dwa rozejścia); razem 31 wierszy.
- findings:
  - `[low]` `[reject]` blind: sprzątanie łapie tylko trzy typy wyjątków, inny typ przerwie pętlę — zestaw wyjątków wyznacza macierz planu; `TestWait` rzuca `FailException`, `ReadLog` łapie `JsonException`; inny typ jest mało prawdopodobny, a poprawka to szerszy `catch`.
  - `[low]` `[reject]` blind: niepowodzenie sprawdzenia tożsamości zostawia proces — `TryGet` na własnym procesie tego użytkownika czyta czytelnie, a ta sama równość ścieżki działa już w `ImageProcesses`; dziecko kończy się samo po `Guard` (10 min); poprawka dodaje gałęzie (DW-487 prowadzi sprzątanie).
  - `[low]` `[patch]` blind: pętla odczytów słabsza niż opis (okres to 250 ms plus odczyt, nie stałe 20 odczytów) — `reason` poprawione: „about every 250 ms (the wait plus the time of one read; at least two reads)”; `samples >= 2` zostaje, bo tego wymaga macierz planu.
  - `[low]` `[reject]` blind: reguła źródłowa M3 krucha i schowana w teście behawioralnym — nazwa testu i lista `tests` mapy są przypięte przez plan (verify 1 wymaga czerwieni „testu M3”); krucha wobec zmiany tekstu to zamierzony koszt reguły źródłowej (jak `WindowGhostingStartupTests`).
  - `[low]` `[reject]` blind: brak testów kolejności sprzątania i granicy `notBefore` — kolejność pilnuje kod `finally`, `EndAllAsync` i `OpenOwnProcess` mają testy; granica `>=` używa tego samego API po obu stronach.
  - `[low]` `[reject]` blind: `notBefore` z `Win32ProcessIdentity` zakłada ten sam zegar — ten sam interfejs czyta czas nadzorcy i dziecka; nic do zmiany.
  - `[low]` `[patch]` blind: brak pustej linii przed `DeleteFolder` i `Time0`, helpery w jednej klasie — puste linie dodane (`70d16630`); duplikat `FindRepositoryRoot` jest w osobnym projekcie testów (wzór `WindowGhostingStartupTests`), bez wspólnej biblioteki, więc bez zmiany.
  - `[low]` `[patch]` blind: `reason` twierdzi „linked from its source” i „no other source file of the app logs that entry” — pierwsze prawdziwe (`MediaStation.App.Tests.csproj:85` linkuje `SuperviseMode.cs`); drugie przesadzone (test liczy cudzysłowowy literał), `reason` M3 poprawione na „the quoted name moonlightHostEnabled is in no other source file of the app”.
  - `[low]` `[reject]` edge: `TryGet` nadzorcy zwraca `null` po `Process.Start`, `notBefore` pusty — nadzorca jest zabijany pierwszym krokiem i nic jeszcze nie logował; test pada głośno.
  - `[low]` `[reject]` edge: `notBefore == null` czytane jako „nie uruchomiono” — jak wyżej; nadzorca zabity przed dzieckiem.
  - `[low]` `[reject]` edge: błędy sprzątania są gubione, gdy ciało padło — wymaga tego macierz („błąd sprzątania nigdy nie zastępuje błędu ciała”).
  - `[low]` `[reject]` edge: wyjątek inny niż trzy typy ucieka z `EndAllAsync` — jak pierwszy wiersz blind.
  - `[low]` `[reject]` edge: `UnauthorizedAccessException` z logu w `OtherChildSteps` — log w folderze testu, otwarty z `FileShare.ReadWrite|Delete`; nierealne.
  - `[low]` `[reject]` edge: pid użyty ponownie między sprawdzeniem a `Kill` — okno mikrosekund; poprawka (dotknąć `Handle`) zmienia plan (wiersz `przy otwartym uchwycie`), który nie podlega edycji z przeglądu.
  - `[low]` `[reject]` edge: proces krótszy niż okres odczytu wymyka się — nieodłączne od próbkowania; mutacja M3 (1 s) jest łapana; `reason` mówi teraz „about every 250 ms”.
  - `[low]` `[reject]` edge: przejściowy `ManagementException` w jednym z ok. 20 odczytów — to samo WMI było użyte w teście wcześniej (3 razy); powtórka dodaje gałąź; bieg w bramce zielony.
  - `[low]` `[reject]` edge: `/* */`, `#if false` i końcowy `//` omijają regułę M3 — wymaga złośliwego refaktoru; macierz opisuje zwijanie tylko linii `//`.
  - `[low]` `[reject]` edge: wywołanie pod `if` albo po `return` przechodzi regułę — jak wyżej; reguła przypina tekst wywołania, nie przepływ (verify 1 spełnione).
  - `[low]` `[reject]` edge: koniec ciała po „private static” — macierz tak wyznacza koniec; dziś następny członek to `private static`.
  - `[low]` `[reject]` edge: ścieżka repo z folderem `bin` albo `obj` wyklucza pliki — ścieżka tego repo nie ma takiego folderu; teoretyczne.
  - `[false]` `[reject]` edge: literał w komentarzu daje liczbę 2 i mylący komunikat — dziś jedyny komentarz (`MoonlightCli.cs:67`) nie ma cudzysłowów, a test padłby głośno z liczbą w komunikacie; to nie błąd.
  - `[low]` `[reject]` edge: `Environment.ProcessPath` w innej formie niż `QueryFullProcessImageName` — test przeszedł na ALDER i w bramce; nierealne bez 8.3.
  - `[low]` `[reject]` edge (claim): plan mówi „przy otwartym uchwycie”, a `GetProcessById` nie trzyma uchwytu — poprawka to edycja planu; okno wyścigu pomijalne.
  - `[low]` `[patch]` edge (claim): `reason` install#6 mówi „every 250 ms” — poprawione jak wyżej (ten sam pierwiastek co trzeci wiersz).
  - `[low]` `[patch]` edge (claim): `reason` M3 mówi „no other source file logs that entry” — poprawione jak wyżej.
  - `[low]` `[patch]` edge (claim): brak pustych linii przed `DeleteFolder` i `Time0` — poprawione (`70d16630`).
  - `[medium]` `[defer]` verification-gap: nic nie przypina użycia `ProcessChildLauncher` w `SuperviseMode.Start`; test biegnie przez stand-in z własnymi portami — luka istniała przed ticketem (test nigdy nie wołał `Start`), intencja żąda launchera produktu w stand-inie (spełnione), a mutacja M2 wewnątrz launchera jest czerwona; wpis `DW-NEW-5.9-1` i pozycja `deferred`.
  - `[low]` `[reject]` verification-gap (inne): `OpenOwnProcess` zwraca `null` dla prawdziwego dziecka, więc zostaje żywe — jak drugi wiersz blind.
  - `[low]` `[patch]` verification-gap (inne): brak pustej linii przed `DeleteFolder` — poprawione.
  - `[low]` `[reject]` intent-alignment: M3 testuje tekst `CompositionRoot.cs`, nie zachowanie — druga z dwóch dróg, które intencja wymienia („albo regułę źródłową”); decyzja `(auto)` planu.
  - `[low]` `[reject]` intent-alignment: reguła M3 nie ma własnej nazwy testu — nazwa pozostaje przypięta przez plan i mapę.
- patches (low, bez wpływu na kod produktu): puste linie w dwóch plikach testów, dwa `reason` w mapie (`70d16630`). Po patchu: `SupervisorKillTests` 3 passed (`5.9-dev-test-9.log`), `A_missing_client_file_logs` 1 passed (`5.9-dev-test-10.log`), `tools/test-coverage-map.ps1 -InventoryDir <5.9-gate\inventory>` `MAP covered=33 live-only=252 gap=0`, `MAPTEST PASS`, kod 0. Pełna bramka nie biegła po tych patchach (zmienione tylko puste linie i tekst `reason`; bramka przeszła na `683e12d9`).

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

**Record dev (ALDER `B760 Pro RS/D4`, 2026-12-12; `Remove-Item Env:\__COMPAT_LAYER` przed biegiem; logi w `%TEMP%\mediastation-briefs\`):**

- `git merge-base --is-ancestor 7afac182c7b2de5dbbbe77b5f06adb685998bfb8 HEAD`: kod 0; drzewo czyste.
- `dotnet build MediaStation.slnx` (`683e12d9`): kod 0, 0 błędów; brak ostrzeżeń w czterech zmienionych plikach `.cs` (`--no-incremental`).
- `dotnet test --project tests/MediaStation.App.Tests --filter "FullyQualifiedName~SupervisorKillTests&Category!=Desktop"`:
  - bieg 1 (`5.9-dev-test-1.log`, kod 2, przed poprawką `childId`): czerwony `SupervisorKillTests.Killing_the_supervisor_leaves_its_child_running_and_starts_nothing_new` (`InvalidOperationException` z `Process.Id` po `Dispose`); 2 passed, 1 failed;
  - bieg 3 (`5.9-dev-test-3.log`, `683e12d9`): kod 0, 3 passed, 0 skipped;
  - po patchach przeglądu (`5.9-dev-test-9.log`, `70d16630`): kod 0, 3 passed, 0 skipped; bieg 6 (`5.9-dev-test-6.log`): kod 0, 3 passed.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~MoonlightHostTests.A_missing_client_file_logs&Category!=Desktop"`: `5.9-dev-test-2.log` kod 0, 1 passed; `5.9-dev-test-7.log` kod 0, 1 passed; po patchach `5.9-dev-test-10.log` (`70d16630`) kod 0, 1 passed.
- AC 3, procesy `MediaStation.App.Tests.exe` z folderu wyjścia (`Get-CimInstance Win32_Process`, `ExecutablePath`): 0 przed i 0 po biegu 1, biegu 3, mutacji M2, mutacji M3.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~MoonlightHostTests&Category!=Desktop"` (`5.9-dev-test-4.log`, `683e12d9`): kod 0, 129 passed.
- `dotnet test --project tests/MediaStation.App.Tests --filter "Category!=Desktop"` (`5.9-dev-test-5.log`, `683e12d9`): kod 0, 353 passed.
- Mutacja M1 (`5.9-dev-test-m1.log`, kopia robocza `CompositionRoot.cs`: `null` zamiast `config.Settings.MoonlightExe` w `HostEnabledFields`): kod 2, czerwony `MoonlightHostTests.A_missing_client_file_logs_moonlightHostEnabled_with_clientExe_null_and_fails_the_start_with_that_path`; komunikat: `src\MediaStation.App\CompositionRoot.cs: CompositionRoot.CreateMoonlightHost must log moonlightHostEnabled exactly once as: log.Info(Src, "moonlightHostEnabled", MoonlightCli.HostEnabledFields(apps.Count, config.Settings.MoonlightExe, programFiles, File.Exists));`. `git restore`, `git diff --stat` bez mutacji.
- Mutacja M2 (`5.9-dev-test-m2.log`, kopia robocza `SuperviseMode.cs`: job object `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE` w `ProcessChildLauncher.Start`, uchwyt w polu statycznym): kod 2, czerwony `SupervisorKillTests.Killing_the_supervisor_leaves_its_child_running_and_starts_nothing_new`; komunikat: `The child of the killed supervisor ended (read 1, 0,26 s after the kill)`. Przywrócone, `git diff --stat` bez mutacji.
- Mutacja M3 (`5.9-dev-test-m3.log`, kopia robocza `SupervisorKillTests.cs`: proces w roli dziecka z pidem martwego nadzorcy od 1 s do 2 s okna): kod 2, czerwony `SupervisorKillTests.Killing_the_supervisor_leaves_its_child_running_and_starts_nothing_new`; komunikat: `Assert.Equal() Failure: Collections differ; Expected: [29864]; Actual: [29864, 17516]`. Przywrócone, `git diff --stat` bez mutacji.
- Bramka `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.9 -LogDir %TEMP%\mediastation-briefs\5.9-gate` w tle (`683e12d9`, `Remove-Item Env:\__COMPAT_LAYER` przed startem): kod 0 (ostatnia linia `GATE PASS`), bez czekania na mutex. Czas ścienny 1197 s (start 07:47:54, koniec wg ostatniego zapisu logu), suma kroków 1194.1 s; baza 1208 s, różnica −11 s (−0,9 %). Linie: `DOTNET passed=6408 failed=0 skipped=0 desktopExcluded=110`; `RUNNER dotnet passed=3805 failed=0 skipped=0`; `RUNNER vitest passed=2476 failed=0 skipped=0`; `RUNNER vitest-edge passed=111 failed=0 skipped=0`; `RUNNER node passed=131 failed=0 skipped=0`; `RUNNER selftest passed=5138 failed=0 skipped=0`; `RUNNER check passed=1454 failed=0 skipped=16`; `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`; `MAP covered=33 live-only=252 gap=0`; `MAPTEST PASS` (w `coverage-map.log`). Krok `dotnet-test` (130.9 s) skopiowany do `5.9-dev-test-8.log`; czerwonych testów brak. Stdout: `5.9-gate-stdout.log`.
- `<LogDir>\inventory\dotnet.jsonl`: dwa rekordy `PASS` (`SupervisorKillTests.Killing_the_supervisor_leaves_its_child_running_and_starts_nothing_new` i `MoonlightHostTests.A_missing_client_file_logs_moonlightHostEnabled_with_clientExe_null_and_fails_the_start_with_that_path`), `rows: 1`.
- AC 5: `git diff 7afac182c7b2de5dbbbe77b5f06adb685998bfb8 -- tools/coverage-map.json` zmienia tylko dwie linie `reason`; `git diff --stat ... -- src` to tylko `SuperviseMode.cs` (2 insertions, 1 deletion); `git diff --stat ... -- tools/check-*.ps1 tools/run-gates.ps1 tools/test-coverage-map.ps1` puste.
- `tools/test-coverage-map.ps1` bez `-InventoryDir` kończy `MAPTEST FAIL: 58 problems` (brak inwentarza biegu bramki; nie czerwień kodu); z `-InventoryDir <5.9-gate\inventory>` po patchach (`70d16630`) `MAPTEST PASS`, kod 0.
- Pozycje żywe: `tools/check-install.ps1` krok 6 i `tools/check-moonlight-host.ps1` krok M3: `not-applicable`, powód `live checks off`.

## Auto Run Result

Etap dev (2026-12-12, ALDER `B760 Pro RS/D4`, route `full` pinned, risk `medium`, przegląd `thorough`), status `built`. Ten blok zastępuje blok etapu planu.

**Podsumowanie:** M3 sprawdza źródło `CreateMoonlightHost` regułą w teście, który mapa już wskazuje. Test install#6 uruchamia launchera produktu (`SuperviseMode.ProcessChildLauncher`, `internal`) zamiast kopii, czyta procesy co ok. 250 ms przez całe okno ciszy, otwiera pid tylko z właściwym obrazem i czasem startu, a sprzątanie idzie dalej po `Win32Exception` i `FailException`. Mapa: tylko dwa `reason`.

**Pliki:**
- `src/MediaStation.App/Supervise/SuperviseMode.cs` — `ProcessChildLauncher` `internal` (jedyna zmiana `src/`).
- `tests/MediaStation.App.Tests/SupervisorStandIn.cs` — launcher produktu zamiast kopii.
- `tests/MediaStation.App.Tests/SupervisorKillTests.cs` — pętla odczytów, `OpenOwnProcess`, `EndAllAsync`, dwa nowe testy pomocnicze.
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` — reguła źródłowa M3.
- `tools/coverage-map.json` — `reason` pozycji `check-install#6` i `check-moonlight-host#M3`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` — wpis `DW-NEW-5.9-1`.

**Commity:** `683e12d9` (kod), `70d16630` (poprawki przeglądu i `DW-NEW-5.9-1`), plus commit planu.

**Przegląd (4 soczewki, 31 ustaleń):** high 0, medium 1, low 29, false 1. Patche: 0 high, 0 medium, 7 wierszy low (4 pierwiastki: puste linie w dwóch plikach, `reason` pętli odczytów, `reason` M3). Odroczone: 1 (`DW-NEW-5.9-1`, medium: użycie launchera w `SuperviseMode.Start` bez testu). Odrzucone: 22 low i 1 false, każde z powodem w `## Review Triage Log`.

**Weryfikacja:** budowa, filtry AC 1, mutacje M1–M3 (czerwone z komunikatami), bramka `GATE PASS` w 1197 s (baza 1208 s, −11 s), `MAP covered=33 live-only=252 gap=0`, `MAPTEST PASS`; pozycje żywe `not-applicable`, powód `live checks off`. Szczegóły w `## Verification`.

**Rekomendacja przeglądu następczego:** `false` (patche: 0 high, 0 medium).

**Ryzyka resztkowe:** reguła źródłowa M3 przypina tekst wywołania, nie przepływ (wywołanie pod `if` albo w komentarzu blokowym przeszłoby); `SuperviseMode.Start` bez testu użycia launchera (`DW-NEW-5.9-1`); pełna bramka nie biegła po patchach przeglądu (tylko puste linie i tekst `reason`; test mapy i oba filtry zielone po nich).

**Open:** brak. Żadne wyrażenie AD nie wymaga zmiany.