---
title: 'Nadzorca zabity, dziecko żyje dalej (install#6) i klient Moonlight bez pliku (M3)'
type: feature
ticket: '6'
created: '2026-12-12'
status: built
baseline_revision: '3e8f78b6a9ded09d34a3628590cc7814c5f8884f'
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

**Problem:** Dwie ostatnie pozycje mapy pokrycia mają status `gap`. `check-install#6`: żaden test nie zabija prawdziwego nadzorcy i nie widzi, że jego dziecko żyje dalej i nic nowego nie startuje (`SuperviseStartInfoTests` sprawdza tylko, że `Kill` kończy dziecko). `check-moonlight-host#M3`: żaden test nie sprawdza wpisu `moonlightHostEnabled` z `clientExe` null przy brakującym pliku klienta; wpis powstaje w `CompositionRoot.cs`, którego testy nie linkują.

**Approach:** Dwa nowe testy xUnit bez okna i bez cechy `Desktop`: (a) w `MediaStation.App.Tests`: prawdziwy proces nadzorcy (exe projektu testów w roli zastępczej, z prawdziwym `SupervisorRun` i adapterem dziecka z `SuperviseMode`) startuje prawdziwe dziecko; test zabija nadzorcę bez drzewa, a dziecko żyje i nic nowego nie startuje; (b) w `MediaStation.Core.Tests`: pola wpisu `moonlightHostEnabled` przechodzą do małej funkcji w linkowanym `MoonlightCli.cs` (bez zmiany działania); test woła ją z prawdziwym brakującym plikiem i daje ten sam plik prawdziwemu `MoonlightHost`. Dwie pozycje mapy dostają `covered` z nazwą testu i `reason`, który nazywa część żywą (AD-18).

## Boundaries & Constraints

**Always:**
- Zmieniane pliki: `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` (nowa funkcja), `src/MediaStation.App/CompositionRoot.cs` (tylko wywołanie tej funkcji w `CreateMoonlightHost`), `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj` (link `TestWait.cs`), nowe `tests/MediaStation.App.Tests/SupervisorStandIn.cs` i `tests/MediaStation.App.Tests/SupervisorKillTests.cs`, `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` (nowy parametr opcjonalny `Rig` i jeden nowy test), `tools/coverage-map.json`, ten plan. Przy odroczeniu `medium`/`high` także `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (nagłówek `### DW-NEW-5.6-<k>: <title>`, k od 1).
- Każdy proces testu (a) startuje bez okna: nadzorca z `CreateNoWindow = true` i `UseShellExecute = false`; dziecko startuje z `SuperviseMode.CreateStartInfo` (produkt, bez `CreateNoWindow`), więc dzieli ukrytą konsolę nadzorcy. Test (a) kończy oba procesy w `finally` i czeka na ich koniec.
- Rola zastępcza exe testów działa tylko, gdy zmienna `MEDIASTATION_TEST_SUPERVISOR_STANDIN` (folder roboczy testu) jest ustawiona; bez niej inicjalizator modułu nic nie robi. Test ustawia ją tylko w `ProcessStartInfo.Environment` nadzorcy, nigdy we własnym procesie, i usuwa tam `MEDIASTATION_SUPERVISOR_PID`.
- Czekanie tylko przez `TestWait` (`UntilAsync`, limit `HangGuard` 30 s). Wyjątek: okno ciszy 5 s po zabiciu nadzorcy (`Task.Delay` ze stałą `QuietWindow` i tokenem testu); to czas obserwacji braku zdarzenia (jak 10 s w kroku 6 checku), nie limit czekania na warunek.
- `MoonlightCli.HostEnabledFields` daje te same klucze w tej samej kolejności (`apps`, `clientExe`) i te same wartości co dziś kod w `CompositionRoot.cs:684-688`.
- Mapa: ASCII bez BOM, CRLF, wcięcie 2 spacje, kolejność pól `id`, `status`, `tests`, `reason`; `covered` bez `owner` i `run` (`tools/coverage-map.schema.md`). Pliki `.cs` i `.csproj`: UTF-8 bez BOM, znaki końca linii jak w pliku; po każdej edycji `git diff --stat` (tylko twoje linie).

**Never:**
- Nie zmieniać w `src/` niczego poza dwoma plikami z listy; nie zmieniać `tools/check-*.ps1`, `tools/run-gates.ps1`, `tools/test-coverage-map.ps1`, architektury; nic dla DW-410. Mutacje z Tasks są tylko w kopii roboczej i wracają przed commitem.
- Nie zmieniać nazw ani treści istniejących testów; w `Rig` tylko dodać parametr opcjonalny (domyślne zachowanie bez zmian). Nie dodawać `ProjectReference` do `MediaStation.App` ani nowego projektu; nie zmieniać punktu wejścia projektu testów.
- Nie uruchamiać `MediaStation.exe`, żywych checków, Edge ani testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| (a) install#6: nadzorca zabity | folder roboczy w `%TEMP%`; nadzorca S = `<AppContext.BaseDirectory>\MediaStation.App.Tests.exe` z `MEDIASTATION_TEST_SUPERVISOR_STANDIN=<folder>`; S biegnie `SupervisorRun.RunAsync`; dziecko C (ten sam exe, rola dziecka) sygnalizuje gotowość przez `ReadinessSignal` i śpi | log S (`<folder>\supervisor.jsonl`): jeden `superviseChildStarted {pid: C}` i `superviseChildReady`; przed zabiciem procesy obrazu exe (pełna ścieżka, bez procesu testu) = {S, C}, rodzic C = S; po `S.Kill(entireProcessTree: false)`, końcu S i oknie ciszy 5 s: C żyje (ten sam PID), procesy obrazu exe = {C}, w logu S dalej jeden `superviseChildStarted` | komunikat asercji xUnit; C i S zabite w `finally`, folder usunięty (best effort) |
| (b) M3: brak pliku klienta | `configured = <tmp>\no-such-client\Moonlight.exe` (nie istnieje), `programFiles = <tmp>\pf`, prawdziwe `File.Exists`; kontrola: pusty plik `<tmp>\client\Moonlight.exe` | `HostEnabledFields(1, configured, ...)` = `{apps: 1, clientExe: null}` (klucz jest); linia `JsonLinesLog.Format(..., "app", "moonlightHostEnabled", pola)` ma `"clientExe":null`; kontrola daje ścieżkę pliku; `Rig(fileExists: File.Exists) { ConfiguredExe = configured }`, `Start`: `CommandFailed(1, ClientNotFound)`, jeden `moonlightStartFailed` `info` z `reason: clientNotFound` i `path` = `configured`, `Starts` puste | komunikat asercji xUnit; folder tymczasowy usunięty w `finally` |
| Mutacja M1 | w kopii roboczej testu (a): `Kill(entireProcessTree: true)` | (a) czerwony (C nie żyje) | po przywróceniu zielony |
| Mutacja M2 | w kopii roboczej `MoonlightCli.HostEnabledFields`: `clientExe` = `configured ?? DefaultExecutable(programFiles)` bez sprawdzenia pliku | (b) czerwony | po przywróceniu zielony |

</intent-contract>

## Code Map

Maszyna planu: ALDER (host `ALDER`, płyta `B760 Pro RS/D4`), baza `3e8f78b6a9ded09d34a3628590cc7814c5f8884f`.

- `src/MediaStation.App/Supervise/SuperviseMode.cs` -- tylko do odczytu (linkowany w `MediaStation.App.Tests`). `Start` (`:22-61`) składa porty nadzorcy: `NamedReadinessEvent(pid)`, `NamedReadinessEvent(SupervisedChild.ConfigBlockedEventName(pid))`, `SupervisorHandoffPlatform(stagingDir)`, `RejectedVersionsFile`, `VersionFolderStore(install?.InstallRoot)`, `ProbationFileStore`, `ConfigFolderStamp`, `SessionEndSignalSource`. `CreateStartInfo` (`:68-77`). Prywatny `ProcessChildLauncher` (`:79-87`) = `Process.Start(CreateStartInfo(...))` + `new ProcessChild(process)`; `ProcessChild` (`:89-103`) jest `internal`.
- `src/MediaStation.Core/Supervise/SupervisorRun.cs` -- tylko do odczytu. `RunAsync` (`:213`), `SupervisorPorts` (`:169-178`), `SupervisorContext(ExePath, WorkingDirectory, SupervisorPid, Install, RollbackTo)` (`:184`), wpis `superviseChildStarted {pid}` (`:285`). `SessionEndLatch` w `SessionEnd.cs:29`. `SupervisorBackoff.InitialDelay` 1 s.
- `src/MediaStation.App/Supervise/ReadinessSignal.cs` -- tylko do odczytu; rola dziecka: `new ReadinessSignal(SupervisedChild.SupervisorPid(env), ReadinessSignal.OpenNamedEvent, log).Signal()` (jak `CompositionRoot.cs:339-341`).
- `src/MediaStation.Core/Logging/JsonLinesLog.cs` (`JsonLinesLog(TimeProvider, ILogLineSink)`, statyczne `Format`) i `ILogLineSink.Append(fileName, line)` -- tylko do odczytu; prosty ujście testu dopisuje linie do jednego pliku z `FileShare.ReadWrite`.
- `tests/MediaStation.App.Tests/SuperviseStartInfoTests.cs` -- wzór: prawdziwe procesy bez okna, `KillIfAlive` w `finally`, WMI `Win32_Process` przez `System.Management`.
- `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj` -- dodać `<Compile Include="..\MediaStation.Core.Tests\TestWait.cs" Link="TestWait.cs" />` obok linku `RecordingLog.cs` (namespace `MediaStation.Core.Tests`, pakiet `Microsoft.Extensions.TimeProvider.Testing` już jest).
- `tests/MediaStation.Core.Tests/TestWait.cs` -- tylko do odczytu; `UntilAsync`, `HangGuard`.
- `src/MediaStation.App/CompositionRoot.cs:680-707` -- `CreateMoonlightHost`; linie `:684-688` zamienić na `log.Info(Src, "moonlightHostEnabled", MoonlightCli.HostEnabledFields(apps.Count, config.Settings.MoonlightExe, programFiles, File.Exists));` (`Src` = `"app"`, `:44`). Reszta metody bez zmian.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` -- dodać obok `ResolveExecutable` (`:58-64`) `public static IReadOnlyDictionary<string, object?> HostEnabledFields(int apps, string? configured, string programFiles, Func<string, bool> exists)`: `apps`, potem `clientExe` = `ResolveExecutable(configured, programFiles, exists)`; `<summary>` po angielsku (ticket 5.6, wpis `moonlightHostEnabled`). Plik już linkowany w `MediaStation.Core.Tests`.
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` -- `Rig` (`:2241`), konstruktor `Rig(TimeSpan? windowTimeout = null, MoonlightApp? entry = null)`: dodać `Func<string, bool>? fileExists = null`; host dostaje `fileExists ?? <dzisiejsza lambda ExistingFiles>`. Wzór testu: teoria `A_missing_client_file_fails_the_start_with_its_path_and_starts_nothing` (`:707-724`), `rig.Settled(1)`, `rig.Posted`, `rig.Log.Entries`, `rig.Starts`. Wzór zmiennej i folderu tymczasowego: `:603-633`.
- `tools/check-install.ps1` (krok 6, sekcja `--- 6. Run C`) i `tools/check-moonlight-host.ps1` (M3: nagłówek `:28-31`, `Get-NoClientProblems` `:267-279`) -- tylko do odczytu; źródło treści `reason`.
- `tools/coverage-map.json` -- `check-install#6` (`:529-534`) i `check-moonlight-host#M3` (`:827-832`): `gap`, `owner`, `run`. Wzór `covered`: `check-browserhost-errors#A` (`:222-228`). Dziś `covered=31 live-only=252 gap=2`; po zmianie `covered=33 live-only=252 gap=0`.
- `tools/test-coverage-map.ps1` (`-MapPath`, `-InventoryDir`) i `tools/run-gates.ps1` (`-Ref`, `-LogDir`; krok `dotnet-test` = `dotnet test MediaStation.slnx --filter "Category!=Desktop"`, oba projekty testów; inwentarz `<LogDir>\inventory\dotnet.jsonl`, nazwa `className.name`) -- tylko do odczytu.

## Tasks & Acceptance

**Execution:**
- [x] `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj` -- link `TestWait.cs` (Code Map) -- wspólne czekanie z ticketu 5.2.
- [x] `tests/MediaStation.App.Tests/SupervisorStandIn.cs` -- `internal static class` z `[ModuleInitializer]`: bez `MEDIASTATION_TEST_SUPERVISOR_STANDIN` od razu `return`. Rola nadzorcy (zmienna jest, `MEDIASTATION_SUPERVISOR_PID` nie ma): `JsonLinesLog` do `<folder>\supervisor.jsonl`; porty jak w `SuperviseMode.Start`, z dwiema różnicami: uruchamiacz = `new SuperviseMode.ProcessChild(Process.Start(SuperviseMode.CreateStartInfo(exe, dir, pid))!)` (to samo ciało co prywatny `ProcessChildLauncher`), koniec sesji = `new SessionEndLatch()`; pliki i folder staging w `<folder>`; `install` null; `SupervisorRun.RunAsync` z tokenem strażnika 10 min, potem `Environment.Exit(kod)` (1 po anulowaniu). Rola dziecka (obie zmienne są): `JsonLinesLog` do `<folder>\child.jsonl`, `ReadinessSignal(...).Signal()`, `Thread.Sleep` strażnika 10 min, `Environment.Exit(0)`. Ostrzeżenie CA2255, jeśli wystąpi: `#pragma warning disable` z komentarzem (exe testów, nie biblioteka). `<summary>` po angielsku -- nadzorca z prawdziwym kodem `SupervisorRun` bez `MediaStation.exe` i bez okna.
- [x] `tests/MediaStation.App.Tests/SupervisorKillTests.cs` -- `[Fact] Killing_the_supervisor_leaves_its_child_running_and_starts_nothing_new` (wiersz (a)); pomocnik WMI: procesy o `ExecutablePath` równej ścieżce exe (bez wielkości liter), bez `Environment.ProcessId`, z `ParentProcessId`; `finally`: zabicie C i S, `TestWait.UntilAsync` na `HasExited`, usunięcie folderu -- zamyka `install#6`.
- [x] `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` i `src/MediaStation.App/CompositionRoot.cs` -- `HostEnabledFields` i jej wywołanie (Code Map) -- wpis testowalny bez korzenia kompozycji, działanie bez zmian.
- [x] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` -- parametr `fileExists` w `Rig` i `[Fact] A_missing_client_file_logs_moonlightHostEnabled_with_clientExe_null_and_fails_the_start_with_that_path` (wiersz (b), z kontrolą istniejącego pliku) -- zamyka `moonlight-host#M3`.
- [x] `tools/coverage-map.json` -- dwie pozycje: `covered`, `tests` z jedną nazwą (`dotnet:MediaStation.App.Tests.SupervisorKillTests.Killing_the_supervisor_leaves_its_child_running_and_starts_nothing_new`, `dotnet:MediaStation.Core.Tests.MoonlightHostTests.A_missing_client_file_logs_moonlightHostEnabled_with_clientExe_null_and_fails_the_start_with_that_path`), `reason` z Design Notes, bez `owner` i `run`.
- [x] Mutacje M1 (test (a)) i M2 (`MoonlightCli.cs`) -- tylko w kopii roboczej: po każdej bieg filtra z AC 1, zapis w `## Verification`; potem `git restore` tych plików i `git diff --stat` bez mutacji.
- [x] ten plan, `## Verification` -- zapis każdej komendy: komenda, kod wyjścia, commit, ścieżka logu, nazwy czerwonych testów.

**Acceptance Criteria:**
- Given gałąź z nowymi testami, when biegną `dotnet test --project tests/MediaStation.App.Tests --filter "FullyQualifiedName~SupervisorKillTests&Category!=Desktop"` i `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~MoonlightHostTests.A_missing_client_file_logs&Category!=Desktop"`, then oba kody 0, razem 2 passed, 0 skipped.
- Given mutacja M1, when pierwszy filtr z AC 1, then kod różny od 0 i czerwony test (a); given mutacja M2, when drugi filtr, then kod różny od 0 i czerwony test (b); po przywróceniu oba kody 0.
- Given liczba procesów `MediaStation.App.Tests.exe` z folderu wyjścia tej gałęzi (`Get-CimInstance Win32_Process`, `ExecutablePath`) przed biegiem z AC 1, when bieg się kończy, then liczba po biegu jest taka sama (żaden proces nadzorcy ani dziecka nie zostaje).
- Given gałąź, when `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.6 -LogDir %TEMP%\mediastation-briefs\5.6-gate` biegnie w tle (limit ≥ 45 min), then `GATE PASS`, kod 0, `MAP covered=33 live-only=252 gap=0`, `MAPTEST PASS`, a `dotnet.jsonl` ma rekord `PASS` dla obu nowych nazw.
- Given kopia mapy w `%TEMP%` z nazwą testu (a) zmienioną na `dotnet:MediaStation.App.Tests.SupervisorKillTests.No_such_test`, when `tools/test-coverage-map.ps1 -MapPath <kopia> -InventoryDir <LogDir>\inventory`, then kod 1 i linia `FAIL check-install#6: ... is not in the inventory`.
- Given gałąź, when `git diff --stat 3e8f78b6a9ded09d34a3628590cc7814c5f8884f -- src`, then tylko `CompositionRoot.cs` i `MoonlightCli.cs`; when `git diff --stat 3e8f78b6a9ded09d34a3628590cc7814c5f8884f -- tools/check-*.ps1 tools/run-gates.ps1 tools/test-coverage-map.ps1`, then wynik pusty.

## Implementation Notes

Etap dev, 2026-12-12 (ALDER, `B760 Pro RS/D4`), baza `3e8f78b6a9ded09d34a3628590cc7814c5f8884f`.

**Zmiana planu (auto), 2026-12-12: startup hook zamiast inicjalizatora modułu.** Plan każe włączać rolę zastępczą inicjalizatorem modułu. To nie działa: inicjalizator modułu trzyma blokadę do końca, a wątki puli nadzorcy używają typów tego samego modułu (`FileSink`, `ProcessChild`, `NamedReadinessEvent`) i czekają na tę blokadę. Test wisiał 30 s, a dziecko zostawało sierotą (pierwszy bieg, log `5.6-dev-test-1.log`). Mały eksperyment w `%TEMP%\modinit-exp` potwierdził: zadanie z puli, które dotyka typu modułu, nie kończy się w 5 s. Zamiast tego rola startuje z hooka startowego środowiska (`DOTNET_STARTUP_HOOKS` = `MediaStation.App.Tests.dll`, klasa `StartupHook` w nowym pliku `tests/MediaStation.App.Tests/StartupHook.cs`), przed punktem wejścia i bez blokady modułu. Test ustawia `DOTNET_STARTUP_HOOKS` i `MEDIASTATION_TEST_SUPERVISOR_STANDIN` tylko w `ProcessStartInfo.Environment` nadzorcy; dziecko dziedziczy obie zmienne, więc gra rolę dziecka (jest też `MEDIASTATION_SUPERVISOR_PID`). Bez zmiennej folderu hook nic nie robi. Cel planu (prawdziwy `SupervisorRun`, bez okna, bez zmiany punktu wejścia) bez zmian; zmienił się tylko sposób włączenia roli, a pliki `SupervisorStandIn.cs` i nowy `StartupHook.cs` są w `tests/MediaStation.App.Tests`. Poza listą plików z Boundaries jest tylko ten jeden plik.

**Pliki:**
- `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs`: `HostEnabledFields`.
- `src/MediaStation.App/CompositionRoot.cs`: wywołanie `HostEnabledFields` (tylko `CreateMoonlightHost`).
- `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj`: link `TestWait.cs`.
- `tests/MediaStation.App.Tests/SupervisorStandIn.cs`, `StartupHook.cs`, `SupervisorKillTests.cs`: test (a).
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs`: parametr `fileExists` w `Rig` i test (b).
- `tools/coverage-map.json`: dwie pozycje `covered` (`covered=33 live-only=252 gap=0`).

**Zaskoczenia:** `System.IO` nie jest niejawnym `using` w projekcie WPF (dodany jawnie). Pierwszy bieg zostawił proces-sierotę, który trzymał potok `dotnet test`; `finally` testu kończy teraz każde dziecko z logu nadzorcy.
## Plan Change Log

Bez zmian planu przez pętlę przeglądu (`review_loop_iteration: 0`). Zmiana sposobu włączenia roli zastępczej: zob. Implementation Notes.

## Review Triage Log

### 2026-12-12 — Review pass
- verdicts: 26 findings — high 0, medium 2, low 19, false 5, maybe-false 0
- findings:
  - `[low]` `[patch]` Blind: sieroty po wielu dzieciach w `finally` (pętla nadpisuje `child`) — `finally` kończy teraz wszystkie dzieci z logu (`EndChildrenAsync`).
  - `[low]` `[reject]` Blind: ponowne użycie pid w sprzątaniu — pid z logu sprzed sekund; ponowne użycie w tym czasie jest nieprawdopodobne, a poprawka (ścieżka obrazu, czas startu) dodaje złożoność.
  - `[low]` `[patch]` Blind: zbiory procesów kruche, gdy działa inny proces tego exe — test bierze bazę procesów obcych przed startem i ją pomija (`ImageProcesses(exe, foreign)`).
  - `[false]` `[reject]` Blind: `VersionFolderStore(null)` nie jest hermetyczny — to samo robi produkt bez `install.json` (`install?.InstallRoot`); z `null` nic się nie usuwa i nic nie czyta z instalacji.
  - `[false]` `[reject]` Blind: test dowodzi mniej niż mówi `reason` — `reason` nazywa część żywą (dziecko MediaStation, zadanie) i tak jest w planie (AD-18).
  - `[low]` `[reject]` Blind: test (b) nie pokrywa wywołania w `CompositionRoot` — ticket wprost dopuszcza test funkcji w linkowanym pliku; ryzyko resztkowe opisane niżej.
  - `[low]` `[reject]` Blind: kruche asercje i jeden test z trzema sprawami — kolejność `Dictionary` bez usuwania jest stała, `"app"` to stała `Src` prywatna w `CompositionRoot`; rozdzielenie testu zmienia plan.
  - `[low]` `[patch]` Blind: sprzątanie testu (b) łapie tylko `DirectoryNotFoundException` — łapie teraz `IOException` i `UnauthorizedAccessException` jak test (a).
  - `[false]` `[reject]` Blind: `ReadLog` bez `TryGetProperty` i przerwa na pustej linii — `JsonLinesLog` zawsze pisze `msg`, ucięta linia nie jest poprawnym JSON (łapany `JsonException`), puste linie nie powstają.
  - `[low]` `[patch]` Blind: `QuietWindow` nie jest związany ze stałą — `5 * SupervisorBackoff.InitialDelay`; brak nowej linii na końcu `StartupHook.cs` dopisany.
  - `[medium]` `[patch]` Edge: `EndAsync(supervisor)` może rzucić i pominąć kończenie dziecka i usunięcie folderu — zagnieżdżone `try/finally`.
  - `[low]` `[reject]` Edge: ponowne użycie pid z logu — jak wyżej.
  - `[low]` `[patch]` Edge: inny proces tego exe daje fałszywą czerwień — jak wyżej (baza procesów obcych).
  - `[low]` `[reject]` Edge: przejściowy błąd WMI — spekulacja; `SuperviseStartInfoTests` ma to samo zapytanie bez ponowień.
  - `[low]` `[patch]` Edge: `FileSink` łapie tylko `IOException` — łapie też `UnauthorizedAccessException`.
  - `[low]` `[patch]` Edge: sprzątanie testu (b) — jak wyżej.
  - `[low]` `[reject]` Edge: plan mówi inicjalizator modułu, kod ma hook i dodatkowy plik — odstępstwo opisane w Implementation Notes z powodem i dowodem.
  - `[false]` `[reject]` Edge: zmienna hooka dziedziczona przez dziecko — zamierzone: dziecko gra rolę dziecka dzięki obu zmiennym; opisane w Implementation Notes.
  - `[medium]` `[patch]` Edge: przerwane `finally` przy wolnym końcu nadzorcy łamie AC 3 — ta sama przyczyna i poprawka co wyżej (zagnieżdżone `try/finally`).
  - `[low]` `[reject]` Gap: wpis `moonlightHostEnabled` w `CompositionRoot` nie jest przypięty testem — ticket dopuszcza test funkcji; błąd kolejności dwóch argumentów typu `string` skompilowałby się, ale wywołanie to jedna linia, zmieniana tylko świadomie. Ryzyko resztkowe.
  - `[low]` `[reject]` Gap: test używa kopii prywatnego uruchamiacza i dziecka-uśpienia — plan zabrania zmian w `SuperviseMode.cs`; `CreateStartInfo` i `ProcessChild` są prawdziwe; `reason` nazywa część żywą.
  - `[low]` `[patch]` Gap (inne): inny proces tego exe — jak wyżej.
  - `[false]` `[reject]` Gap (inne): okno ciszy 5 s — to czas obserwacji braku zdarzenia, nie czekanie na warunek (plan, Design Notes).
  - `[low]` `[reject]` Intent: rzeczywisty `MediaStation.exe` i zadanie z jobem poza testem — czytanie A2; plan i `reason` zostawiają to w żywym checku (AD-18).
  - `[low]` `[reject]` Intent: test (b) nie uruchamia `CompositionRoot` — jak Gap 1.
  - `[low]` `[reject]` Intent: ścieżka handoffu i joba (`NewSupervisorProcess`) poza testem — poza zakresem tego ticketu (kill bez restartu).

## Design Notes

Decyzja (2026-12-12 (auto), plan 5.6): nadzorcą testu (a) jest exe projektu `MediaStation.App.Tests` w roli zastępczej, którą włącza inicjalizator modułu i zmienna środowiska. Działa w nim prawdziwy `SupervisorRun.RunAsync` z prawdziwymi portami `SuperviseMode` i z adapterem dziecka `SuperviseMode.CreateStartInfo` + `SuperviseMode.ProcessChild` (to samo ciało co prywatny `ProcessChildLauncher`). Dwie różnice od `SuperviseMode.Start`: koniec sesji to `SessionEndLatch` bez sygnału (prawdziwe źródło robi ukryte okno `SystemEvents` i zmienia kolejność zamykania procesu) i brak WPF `Application` (używa go tylko koniec biegu). Odrzucone: prawdziwy `MediaStation.exe --supervise` (dziecko to aplikacja z oknem shella; przy wyłączonych żywych checkach nie startujemy aplikacji); sam `cmd.exe` i `ping.exe` (sprawdza Windows, nie kod nadzorcy); nowy projekt pomocnika (nowy projekt w rozwiązaniu i w bramce, poza Boundaries epiki); zmiana punktu wejścia xUnit (zmiana harnessu).

Decyzja (2026-12-12 (auto), plan 5.6): „nic nowego nie startuje” sprawdza zbiór procesów obrazu exe (pełna ścieżka) bez procesu testu, przed zabiciem {S, C}, po oknie ciszy 5 s {C}. Okno ciszy to 5 × `SupervisorBackoff.InitialDelay`; check czeka 10 s. To czas obserwacji, nie limit czekania (reguła `TestWait` ticketu 5.2 dotyczy czekania na warunek). Gotowość dziecka (`superviseChildReady`) przed zabiciem odpowiada `snapshotPublished` w kroku 6 checku.

Decyzja (2026-12-12 (auto), plan 5.6): test (b) jest w `MoonlightHostTests` (dostęp do `Rig`, `AppId`), a pola wpisu w `MoonlightCli` (plik już linkowany w `MediaStation.Core.Tests`, obok `ResolveExecutable`). Słownik `data` nie gubi wartości null (`WhenWritingNull` dotyczy właściwości, nie wpisów słownika), więc linia JSON ma `"clientExe":null`, który check czyta jako null.

Nowe `reason` w mapie (angielski, ASCII):
- `check-install#6`: `the test starts a real windowless supervisor (a stand-in exe of the test project that runs the real SupervisorRun with the child start info and the child adapter of SuperviseMode) and its real child, waits for superviseChildStarted and superviseChildReady, kills the supervisor without its tree (like Stop-Process) and sees the same child alive and no other process of the exe for 5 s; the real MediaStation child with its home screen and the scheduled task with its job stay in the live check (AD-18)`.
- `check-moonlight-host#M3`: `the test builds the moonlightHostEnabled fields with the function the composition root uses and a real missing file (clientExe null, written as null in the JSON line; an existing file gives its path), and the real MoonlightHost with the same missing file fails the start with clientNotFound and that path and starts nothing; the real settings.json, the installed client and the failed tile on screen stay in the live check (AD-18)`.

## Verification

Każdy pełny bieg testów: całe wyjście do `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\5.6-<etap>-test-<k>.log` (albo ścieżki z briefu); w planie ścieżka, kod wyjścia, commit i nazwa każdego czerwonego testu.

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez nowych ostrzeżeń w zmienionych plikach.
- Dwa filtry z AC 1 -- expected: kody 0, razem 2 passed, 0 skipped; liczba procesów `MediaStation.App.Tests.exe` z folderu wyjścia przed i po bez zmian (AC 3).
- Mutacje M1 i M2 z filtrami z AC 1 -- expected: jak AC 2; po przywróceniu `git diff --stat` bez mutacji.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~MoonlightHostTests&Category!=Desktop"` -- expected: kod 0 (parametr `Rig` nie psuje starych testów).
- `dotnet test --project tests/MediaStation.App.Tests --filter "Category!=Desktop"` -- expected: kod 0 (inicjalizator modułu bez zmiennej nic nie robi).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.6 -LogDir %TEMP%\mediastation-briefs\5.6-gate` w tle, limit ≥ 45 min (około 20-27 min) -- expected: `GATE PASS`, kod 0; `MAP covered=33 live-only=252 gap=0`, `MAPTEST PASS`. Krok `dotnet-test` bramki biegnie `dotnet test --filter "Category!=Desktop"`, więc osobny pełny bieg nie jest potrzebny. `FAIL gate-mutex` = could-not-run, nie czerwień.
- `Select-String` na `<LogDir>\inventory\dotnet.jsonl` dla dwóch nowych nazw -- expected: 2 rekordy `PASS`.
- Przypadek ujemny mapy (AC 5) -- expected: kod 1, linia `FAIL check-install#6: ...`.
- Dwa `git diff --stat` z AC 6 -- expected: jak AC 6.

**Live (not-applicable: live checks off):**
- `tools/check-install.ps1` krok 6 (zadanie Task Scheduler startuje prawdziwy `MediaStation.exe --supervise`, dziecko pokazuje ekran domowy, `Stop-Process` nadzorcy, 10 s bez nowego procesu folderu) i `tools/check-moonlight-host.ps1` krok M3 (prawdziwy `settings.json` z `moonlightExe` na brakujący plik, kafel `starting>failed`, zrzut `m3-failed.png`): `not-applicable`, powód `live checks off`; etap weryfikacji też jest wyłączony (`Verification stage: off`).

**Record (plan, ALDER `B760 Pro RS/D4`, 2026-12-12, baza `3e8f78b6a9ded09d34a3628590cc7814c5f8884f`):**
- Maszyna: `ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`.
- `git merge-base --is-ancestor 3e8f78b6a9ded09d34a3628590cc7814c5f8884f HEAD`: kod 0; gałąź `ticket/5.6-nadzorca-zabity-dziecko-zyje-dalej-install-6-i-klient`; drzewo czyste (`git add --refresh -- .`, `git status --short` pusty).
- `tools/coverage-map.json` na bazie (`ConvertFrom-Json`, `items` według `status`): `covered=31 gap=2 live-only=252`; luki: `check-install#6`, `check-moonlight-host#M3`.
- Pełnych biegów testów w planie nie było (brak logów `5.6-plan-test-<k>.log`).
- Sprawdzenie założenia o null w `data`: prawdziwy log `%LOCALAPPDATA%\MediaStation\logs` ma linie `"data":{"file":"input.json","path":null,...}`, więc `JsonLinesLog` pisze wpisy słownika z null.

**Record dev (ALDER `B760 Pro RS/D4`, 2026-12-12, baza `3e8f78b6a9ded09d34a3628590cc7814c5f8884f`):** logi w `%TEMP%\mediastation-briefs\`, numer `k` w `5.6-dev-test-<k>.log`.
- `git merge-base --is-ancestor 3e8f78b6… HEAD`: kod 0 (start, HEAD `716605ea`).
- `dotnet build MediaStation.slnx`: kod 0, bez nowych ostrzeżeń w zmienionych plikach (`5.6-dev-build-6.log`, drzewo commitu `a0369874` przed commitem; bramka buduje jeszcze raz na `5f434544`). Wcześniejsze biegi `5.6-dev-build-1/2.log` (kod 1) to brak `using System.IO`.
- Test (a) `SupervisorKillTests`, filtr `FullyQualifiedName~SupervisorKillTests&Category!=Desktop`: `test-1` czerwony (wisiał 30 s przez inicjalizator modułu, dziecko zostało sierotą, uśmiercone ręcznie), `test-2` czerwony (komunikat asercji czytał `ExitCode` żywego procesu), `test-3` kod 0 (1 passed). Czerwony test we wszystkich trzech: `MediaStation.App.Tests.SupervisorKillTests.Killing_the_supervisor_leaves_its_child_running_and_starts_nothing_new` (`test-1`, `test-2`). Po recenzji i patchu: `test-11` kod 0, 1 passed, 0 skipped (commit `a0369874`).
- Test (b), filtr `FullyQualifiedName~MoonlightHostTests.A_missing_client_file_logs&Category!=Desktop`: `test-4` kod 0; po patchu `test-12` kod 0 (1 passed, 0 skipped). `MoonlightHostTests` w całości (`test-5`): kod 0, 129 passed.
- AC 1: oba filtry kod 0, razem 2 passed, 0 skipped (`test-11`, `test-12`).
- AC 3: procesy `MediaStation.App.Tests.exe` z folderu wyjścia tej gałęzi (`Get-CimInstance Win32_Process`): 0 przed i 0 po każdym biegu (`test-3`, `test-8`, `test-10`, `test-11`, M1).
- AC 2, M1 (`Kill(entireProcessTree: true)` w teście (a)): `test-6` kod 2, czerwony `SupervisorKillTests.Killing_the_supervisor_…`; ponownie po patchu `test-13` kod 2, czerwony ten sam test. M2 (`clientExe = configured ?? DefaultExecutable(programFiles)`): `test-7` kod 2, czerwony `MoonlightHostTests.A_missing_client_file_logs_…` (`Assert.Null() Failure`). Po `git restore` `test-8` (kod 0) i `test-9` (kod 0); `git diff --stat -- src tests tools` pusty.
- `dotnet test --project tests/MediaStation.App.Tests --filter "Category!=Desktop"`: `test-10` kod 0, 351 passed, 0 failed, 0 skipped (commit `fe39bf3e`, przed patchem recenzji; po nim bieg całej bramki poniżej).
- Bramka: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.6 -LogDir %TEMP%\mediastation-briefs\5.6-gate` w tle, kod 0, commit `5f434544`, wyjście w `5.6-gate.out`. Ostatnia linia: `GATE PASS`. `DOTNET passed=6406 failed=0 skipped=0 desktopExcluded=110`. `RUNNER dotnet passed=3803 failed=0 skipped=0`, `RUNNER vitest passed=2476 failed=0 skipped=0`, `RUNNER vitest-edge passed=111 failed=0 skipped=0`, `RUNNER node passed=131 failed=0 skipped=0`, `RUNNER selftest passed=5120 failed=0 skipped=0`, `RUNNER check passed=1442 failed=0 skipped=16`. `MAP covered=33 live-only=252 gap=0`, `MAPTEST PASS` (`5.6-gate\coverage-map.log`).
- `dotnet.jsonl` (`5.6-gate\inventory`): rekord `PASS` dla obu nowych nazw testów.
- AC 5: `tools/test-coverage-map.ps1 -MapPath <kopia z No_such_test> -InventoryDir 5.6-gate\inventory`: kod 1, linia `FAIL check-install#6: the test "dotnet:MediaStation.App.Tests.SupervisorKillTests.No_such_test" is not in the inventory`, `MAPTEST FAIL: 1 problems`.
- AC 6: `git diff --stat 3e8f78b6… -- src`: tylko `CompositionRoot.cs` (6 linii) i `MoonlightCli.cs` (11 linii); `git diff --stat 3e8f78b6… -- tools/check-*.ps1 tools/run-gates.ps1 tools/test-coverage-map.ps1`: pusty.
- Żywe pozycje: `not-applicable`, powód `live checks off`; nie uruchomiono aplikacji, Edge z oknem ani `tools/check-*` (poza bramką, która biegnie `-NoDesktop`/self-testy).

## Auto Run Result

Etap dev (2026-12-12, ALDER `B760 Pro RS/D4`, route `full` pinned, risk `medium`). Status jest we front matter (`built`); wynik tego biegu zastępuje blok etapu planu.

**Zmiana:** dwa testy bez okna zamykają ostatnie luki mapy. (a) `SupervisorKillTests` w `MediaStation.App.Tests`: prawdziwy nadzorca (exe projektu testów z prawdziwym `SupervisorRun`, uruchamiany hookiem startowym) startuje prawdziwe dziecko; po `Kill` bez drzewa dziecko żyje i nic nowego nie startuje przez 5 s. (b) test w `MoonlightHostTests`: `MoonlightCli.HostEnabledFields` (wydzielona z `CompositionRoot.cs` bez zmiany działania) z prawdziwym brakującym plikiem daje `clientExe` null, a prawdziwy `MoonlightHost` kończy start `ClientNotFound` ze ścieżką pliku. Mapa: `covered=33 live-only=252 gap=0`.

**Pliki:**
- `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs`: `HostEnabledFields`.
- `src/MediaStation.App/CompositionRoot.cs`: wywołanie tej funkcji w `CreateMoonlightHost`.
- `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj`: link `TestWait.cs`.
- `tests/MediaStation.App.Tests/SupervisorStandIn.cs`: rola nadzorcy i dziecka.
- `tests/MediaStation.App.Tests/StartupHook.cs`: hook startowy środowiska (nowy plik, poza listą planu; zob. Implementation Notes).
- `tests/MediaStation.App.Tests/SupervisorKillTests.cs`: test (a).
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs`: parametr `fileExists` w `Rig` i test (b).
- `tools/coverage-map.json`: `check-install#6` i `check-moonlight-host#M3` jako `covered`.

**Odstępstwo od planu (auto):** hook startowy zamiast inicjalizatora modułu (inicjalizator blokował wątki puli nadzorcy). Powód i dowód w Implementation Notes.

**Recenzja (thorough, 4 soczewki, 1 przebieg):** 26 uwag: medium 2, low 19, false 5. Zastosowane patche (6 wpisów po grupowaniu: 1 medium, 5 low): sprzątanie wszystkich dzieci z logu i zagnieżdżone `try/finally` w `finally` testu (a), baza procesów obcych w zbiorach procesów, szersze `catch` przy sprzątaniu testu (b) i w `FileSink`, `QuietWindow = 5 * SupervisorBackoff.InitialDelay`, nowa linia w `StartupHook.cs`. Odroczone: brak (`deferred` puste, brak wpisów DW). Odrzucone z powodem (każde w `## Review Triage Log`): ponowne użycie pid w sprzątaniu, `VersionFolderStore(null)`, zakres `reason`, wywołanie w `CompositionRoot` poza testem, kruchość asercji, `ReadLog`, WMI bez ponowień, odstępstwo hooka (opisane), dziedziczenie zmiennej hooka, kopia uruchamiacza i dziecko-uśpienie, okno ciszy, test z prawdziwym `MediaStation.exe`, ścieżka handoffu.

**Follow-up review recommended:** `false`. Patche tego przebiegu: 1 wpis `medium` (po zgrupowaniu przyczyny wspólnej: dwie uwagi o `finally`), 5 `low`, 0 `high`.

**Weryfikacja:** zob. `## Verification`, „Record dev”: build kod 0; AC 1 oba filtry kod 0 (2 passed, 0 skipped); M1 i M2 czerwone, po przywróceniu zielone; `App.Tests` w całości 351 passed; bramka `GATE PASS` (`DOTNET passed=6406`, `MAP covered=33 live-only=252 gap=0`, `MAPTEST PASS`); przypadek ujemny mapy kod 1; AC 3 i AC 6 spełnione.

**Ryzyka resztkowe:** (1) wywołanie `HostEnabledFields` w `CompositionRoot.cs` nie ma testu; zamiana dwóch argumentów typu `string` skompilowałaby się i przeszła testy (live check `check-moonlight-host.ps1` M3 by ją złapał, ale jest wyłączony). (2) Dziecko testu (a) to proces śpiący, a launcher testu to kopia prywatnego `ProcessChildLauncher` (z prawdziwym `CreateStartInfo` i `ProcessChild`); regresja prywatnego launchera lub prawdziwego dziecka (np. job object, wyjście po śmierci nadzorcy) zostaje w żywym checku (AD-18). (3) Test (a) zakłada, że inny proces tego exe nie startuje w ciągu 5 s okna ciszy.

**Open:** brak. Żadne wyrażenie AD nie wymaga zmiany.