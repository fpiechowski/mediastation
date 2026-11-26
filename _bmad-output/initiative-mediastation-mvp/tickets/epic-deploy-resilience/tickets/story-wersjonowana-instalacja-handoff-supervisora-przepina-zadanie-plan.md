---
title: 'Wersjonowana instalacja: handoff supervisora przepina zadanie na nowy katalog wersji, dziecko sygnalizuje gotowość po ekranie głównym, a ApplyUpdate kończy dziecko kodem „zastosuj wersję”'
type: 'feature'
ticket: 11
created: '2026-11-26'
status: done
baseline_revision: 'f0b4f0899c10a55bb178c0b17e32b1da8bc34435'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: [oversized]
deferred:
  - summary: >-
      Nowy supervisor startowany zwykłym `Process.Start` może zginąć razem z instancją zadania, gdy stary supervisor się kończy (job obiektu Task Scheduler).
    evidence: |-
      Nic w kodzie nie robi breakaway z joba; przeżycie nowego supervisora rozstrzyga bieg H kontroli (próbki 250 ms do 30 s po końcu starego). Poprawka, jeśli zginie: `CREATE_BREAKAWAY_FROM_JOB` albo start przez Run zadania (plan, Design Notes: dev #2).
    location: >-
      src/MediaStation.App/Supervise/SupervisorHandoffPlatform.cs (StartSupervisor)
    severity: medium (unverified)
  - summary: >-
      Gdy nowy supervisor wystartuje, ale od razu zginie, zadanie zostaje przepięte na nową wersję, a stary supervisor kończy się kodem 0 bez przywrócenia.
    evidence: |-
      Przywrócenie jest tylko przy wyjątku `StartSupervisor`; rollback po nieudanych startach to ticket 11.12. Rozstrzyga go E2E (zadanie po handoffie) i ticket 12.
    location: >-
      src/MediaStation.Core/Supervise/SupervisorRun.cs (TryHandoff)
    severity: medium (unverified)
  - summary: >-
      `RegisterTaskDefinition` z `TASK_LOGON_INTERACTIVE_TOKEN` i pustym użytkownikiem mógłby zmienić principal zadania, które nie ma takiego logowania.
    evidence: |-
      Zadanie z `install.ps1` ma `Interactive` i `Limited`; `Get-TaskProblems` w biegu H sprawdza typ logowania, poziom, trigger i ustawienia po handoffie. Obiekty COM nie są zwalniane jawnie (tylko `service`), co przy jednorazowym wywołaniu nie szkodzi.
    location: >-
      src/MediaStation.App/Platform/System/ScheduledTaskAction.cs
    severity: medium (unverified)
  - summary: >-
      `--apply-version` kończy się kodem 0 po odbiorze pliku, nawet gdy dziecko potem odrzuci cel (DW-327).
    evidence: |-
      Wykonawca sprawdza ostrzej niż CLI (`rejectCurrent`, `notSupervised`, `noTaskName`, zapis); rozstrzygnięcie należy do architektury.
    location: >-
      src/MediaStation.App/Supervise/ApplyVersionMode.cs
    severity: low
---

<intent-contract>

## Intent

**Problem:** Nowa wersja nie ma dziś drogi na działającą instalację bez autora przy UM760: supervisor z 11.2 umie tylko restartować tę samą wersję, nie zna gotowości dziecka (zeruje backoff po 60 s życia) i nie umie przełączyć zadania na inny katalog wersji (Done when 6, AD-17). Updater (13, 14) i rollback (12) potrzebują tego mechanizmu.

**Approach:** Dziecko zgłasza gotowość named eventem z `pid` supervisora po pierwszym dostarczonym snapshocie ekranu głównego, a gotowość zeruje backoff. Command `ApplyUpdate` (z Orchestratora) kończy dziecko kodem `ApplyVersion` z nazwą wersji w pliku obok; supervisor robi handoff: przepina akcję zadania z `install.json`, uruchamia nowego supervisora z `--rollback-to <poprzednia>` i kończy się. `MediaStation.exe --apply-version <katalog wersji>` daje ten sam przebieg bez Updatera, a `tools/check-supervise.ps1` dostaje przebieg H na dwóch wersjach.

## Boundaries & Constraints

**Always:**
- Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowana 2026-11-26 w etapie plan komendą z AGENTS.md; każdy etap identyfikuje ją ponownie i zapisuje w planie.
- AD-17 (decyzja Winstona w opisie wpisu): nazwa zadania tylko z `taskName` w `install.json`; nowa wersja to katalog bezpośrednio w katalogu instalacji działającego exe (`<root>\<wersja>\MediaStation.exe`); akcja zadania `<wersja>\MediaStation.exe` z argumentem `--supervise` bez innych flag, katalog roboczy = katalog wersji; trigger, principal i ustawienia zadania bez zmian; supervisor nie przekazuje dziecku ani nowemu supervisorowi żadnej ścieżki (`--rollback-to` niesie nazwę wersji); exe bez `install.json` nie robi handoffu (błąd w logu, zadanie nietknięte).
- Działający exe nigdy nie jest nadpisywany: każda wersja ma własny katalog, kod nie pisze do żadnego katalogu wersji.
- Nazwa wersji (katalogu) = `^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$` (ta sama reguła co nazwa paczki w `install.ps1`).
- Gotowość: event `Local\MediaStation.Ready.<supervisorPid>` (ManualReset, tworzy supervisor przed każdym startem dziecka, reset przed każdym startem). Dziecko pod supervisorem ustawia go raz, po pierwszym udanym wysłaniu do strony shella snapshotu z pustym `configErrors` (to samo miejsce co wpis `snapshotPublished`); wcześniej (most bez widoku, przed `ready`, wysyłka nieudana, snapshot z błędem configu) nie. Gotowość zastępuje próg 60 s: awaria dziecka, które zgłosiło gotowość, to próba 1 (1000 ms); awaria dziecka bez gotowości (także start, który rzuca) to poprzednia próba + 1.
- Kody: `ApplyVersion = 15` (dziecko: zastosuj wersję; supervisor robi handoff), `ApplyVersionFailed = 16` (tylko tryb `--apply-version`: odrzucenie albo brak odbiorcy). Istniejące kody bez zmiany znaczenia. `ShouldRestart` zwraca `true` dla 15 i 16 (15 obsługuje handoff przed tą decyzją, 16 dziecko nigdy nie zwraca).
- Nieudany handoff nigdy nie zostawia pulpitu: wpis `superviseHandoffFailed` (error, `reason`), potem restart tej samej wersji z backoffem (`supervisorChildExited {exitCode: 15}`); zadanie wraca na bieżącą wersję, jeśli było przepięte.
- Log nowych wpisów wg tabeli w Design Notes; tryb `--apply-version` pisze wpisy pod `src: applyVersion` i nie pisze `stop` (wpis `start` z `args` zostaje), żeby dzielenie logu na biegi w kontrolach było jednoznaczne.
- Bezpieczeństwo maszyny (kontrola i każdy etap): nigdy nie instalować do `%LOCALAPPDATA%\Programs\MediaStation`; rejestrować, przepinać i usuwać tylko własne zadanie `MediaStation-Check-<unikat>` (innych nie czytać); zabijać tylko procesy z exe pod `$tmp` albo przeglądarki z `--user-data-dir` pod nim i ich potomków; nie pisać w `config\`, `data\`, `profiles\`, `logs\` użytkownika poza folderem dowodów; żaden `appId`, `cdpPort` ani profil kontroli nie pokrywa się z `apps.json` użytkownika; bez certyfikatów i polityk Edge; Netflix tylko na kopii profilu, bez odtwarzania i klików na stronie; testy jednostkowe nie wołają Task Schedulera.
- Kod, komentarze, wyjście skryptów i nowe teksty powodów po angielsku; plan po polsku. Skrypty w Windows PowerShell 5.1 i pwsh 7.

**Never:** rollback po 3 nieudanych startach, lista odrzuconych wersji, sprzątanie starszych katalogów (12); Updater, `UpdateStaged`, przycisk i wysyłanie `ApplyUpdate` z `UpdateStaged` (13, 14); nowa wiadomość Shell → Core ani zmiana `web/`; zmiana mutexu `Local\MediaStation.SingleInstance`; flaga lub zmienna z ścieżką danych; walidacja `taskName` jako `InstallInvalid`; limit restartów; prawdziwy Moonlight, restart Windows, prawdziwy GitHub Release; `git push`, tagi.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| CLI | `--supervise` / `--supervise --rollback-to 1.0.0` / `--apply-version C:\i\1.0.1` | `Supervise(null)` / `Supervise("1.0.0")` / `ApplyVersion("C:\i\1.0.1")` | `--rollback-to` bez wartości, z `..\x`, `1.0`; `--apply-version` bez ścieżki albo z `-x`; nadmiar → `InvalidArguments` 2 |
| Cel wersji | instalacja `C:\i`, bieżąca `1.0.0`; ścieżka `C:\i\1.0.1` (exe jest), także `C:/i/1.0.1\`, `c:\I\1.0.1` | `Accepted(version 1.0.1, exe C:\i\1.0.1\MediaStation.exe)` | — |
| Cel odrzucony | brak `install.json`; `i\1.0.1`; `C:\j\1.0.1`; `C:\i\x\1.0.1`; `C:\i\..\i\1.0.1`; `C:\i\abc`; `C:\i\1.0.0`; `C:\i\9.9.9` bez exe | `Rejected` z `notInstalled` / `notAbsolute` / `notInInstallRoot` ×3 / `invalidVersionName` / `sameVersion` / `noExe` | bez pliku, bez wyjścia dziecka, bez przepięcia |
| `--apply-version` | instalacja, wolny cel, dziecko z watcherem | plik żądania w `<data root>\staging`, dziecko go zabiera, CLI exit 0 (`applyVersionDelivered`) | brak odbiorcy przez 10 s → plik usunięty, `applyVersionUndelivered` (error), exit 16; odrzucenie → `applyVersionRejected` (error), exit 16, bez pliku |
| `ApplyUpdate` | dziecko pod supervisorem, instalacja, cel `Accepted` | `<data root>\staging\handoff-<supervisorPid>.json` = `{schemaVersion 1, version}`, wpis `applyUpdate`, `CommandCompleted`, wyjście 15 | `Rejected` albo brak supervisora (`notSupervised`) albo błąd zapisu → `applyUpdateRejected`/`applyUpdateFailed` (error), `CommandFailed{UpdateApplyRejected}`, dziecko żyje |
| Handoff | kod 15, plik `handoff-<pid>.json` z `1.0.1`, `taskName` `T` | przepięcie `T` na `C:\i\1.0.1\MediaStation.exe`, `--supervise`, katalog `C:\i\1.0.1`; start `C:\i\1.0.1\MediaStation.exe` z `["--supervise","--rollback-to","1.0.0"]`, katalog `C:\i\1.0.1`, bez zmiennej `MEDIASTATION_SUPERVISOR_PID`; supervisor kończy się 0 | — |
| Handoff pada | brak/zły plik; brak `install.json`; brak `taskName`; cel odrzucony; przepięcie rzuca; start nowego rzuca | `superviseHandoffFailed {reason: noRequest / notInstalled / noTaskName / <powód celu> / taskRepointFailed / startFailed}`, restart tej samej wersji z backoffem | przy `startFailed` zadanie przepięte z powrotem na bieżącą wersję (`superviseTaskRepointed` z bieżącym exe) |
| Gotowość | snapshot dostarczony po `ready` z `configErrors` pustym; drugi snapshot | jeden `readySignaled {supervisorPid}`, event ustawiony; supervisor `superviseChildReady {pid}` raz na dziecko | przed `Attach`, przed `ready`, nieudana wysyłka, błąd configu → nic; brak eventu → `readySignalFailed` (warn); dziecko bez supervisora → nic, bez wpisu |
| Backoff | awarie: dziecko gotowe, gotowe, niegotowe, niegotowe | `attempt`/`restartInMs`: 1/1000, 1/1000, 2/2000, 3/4000 (gotowość dziecka, które padło, zeruje licznik; bez niej wzrost; sufit 30 s) | start rzuca → dziecko niegotowe |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Supervise/SupervisorRun.cs` -- pętla restartu 11.2 (porty `IChildLauncher`, `IChildProcess`, `Src = "supervise"`, wpisy `superviseChildStarted`, `superviseChildExited`, `supervisorChildExited`, `superviseChildStartFailed`). Tu: czekanie na wyjście i gotowość naraz, gałąź kodu 15 → handoff.
- `src/MediaStation.Core/Supervise/SupervisorBackoff.cs` -- `ShouldRestart`, `RecordStart`, `Next`, `StableAfter` 60 s (do usunięcia: zastępuje go gotowość). `src/MediaStation.App/Shell/ShellRecovery.cs:60` -- komentarz cytuje `SupervisorBackoff.StableAfter`: zmienić na „60 s” bez odwołania; logiki `ShellRecovery` nie zmieniać.
- `src/MediaStation.Core/Supervise/SupervisedChild.cs` -- `EnvironmentVariable`, `IsSupervised`; tu stała nazwy eventu gotowości.
- `src/MediaStation.App/Supervise/SuperviseMode.cs` -- `Start(app, log)`, `CreateStartInfo` (pure, test `SuperviseStartInfoTests`), `ProcessChildLauncher`; plik bez `SingleInstance`, `LoadConfig`, `ConfigDir`, `WebView2`, `ShellWindow` (pilnuje `SuperviseModeSourceTests`).
- `src/MediaStation.Core/Cli/{CliArgs,StartDecision,ExitCode}.cs` -- parser (dziś `--supervise` bez argumentów), decyzja startu (Supervise i Version przed mutexem), kody do 14; testy `CliArgsTests`, `StartDecisionTests`, `ExitCodeTests`.
- `src/MediaStation.Core/Install/DataRootResolution.cs` -- `Resolved(DataRoot)` bez `taskName`; `Missing` = brak instalacji. `src/MediaStation.App/Config/InstallFileReader.cs`, `src/MediaStation.App/DataPaths.cs` (dodać `Staging`).
- `src/MediaStation.App/CompositionRoot.cs:75-163` -- `Start`: `--version`, `install.json` → `_paths`, log, `Decide`, gałęzie trybów; `StartRun` l. 285-495 (most `ShellBridge` l. 295, `supervised` l. 296, `CommandRouter` l. 418-427, `loop.Start()` l. 429, `app.Exit` teardown l. 441).
- `src/MediaStation.App/Shell/ShellBridge.cs` -- `OnWebMessage` (gałąź `Ready`, `LogSnapshotPublished` l. 139) i `Flush` (l. 160-163): jedyne dwa miejsca udanej wysyłki snapshotu; testy `tests/MediaStation.Core.Tests/ShellBridgeTests.cs` (fake widok).
- `src/MediaStation.Core/Contracts/{AppCommands,Messages,MessageTypes}.cs` -- rekordy Command/Event, `ErrorCode` (koniec: `ClientNotFound`), rejestr `MessageTypes.All` (test `MessageTypesTests`); `src/MediaStation.Core/Ports/Ports.cs` -- interfejsy portów.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs:229-253` -- switch komunikatów; wzór komendy z `NextCmdId()`: `Orchestrator.Attach.cs:54`, `Orchestrator.Startup.cs`.
- `src/MediaStation.App/Orchestrator/CommandRouter.cs` -- `Dispatch` (switch, `default` → `commandWithoutPort`); konstruktor z portami; testy `CommandRouterTests`.
- `src/MediaStation.App/Platform/System/NativeMethods.txt` -- CsWin32 0.3.363, już z COM (`CoCreateInstance`, `IMMDeviceEnumerator`, wzór użycia `src/MediaStation.App/Platform/Audio/CoreAudioSessionBackend.cs`).
- `tools/install.ps1:150-162` -- rejestracja zadania: akcja `-Execute <exe> -Argument '--supervise' -WorkingDirectory <wersja>`, trigger at logon, `Interactive`, `Limited`, ustawienia kiosku. Bez zmian.
- `tools/check-supervise.ps1` -- kroki 0-13 (help l. 1-112), stałe l. 126-134, punktacja: `Split-SupervisorRuns` l. 151, `Get-RunStartProblems` l. 190 (args dokładnie `[--supervise]`), `Get-FailureSequenceProblems` l. 208 (`attempt` 1..n, `restartInMs` ściśle rosnące), `Get-ClosingProblems` l. 243, `Get-RestartRunProblems` l. 270, `Get-BrowserAdoptionProblems` l. 308; self-test l. 730; krok 1 (pakiet, stand-in) l. 1229; krok 2 l. 1249; bieg K l. 1269; krok 12 (Netflix) l. 1688; cleanup 13 l. 1763.
- `tools/MediaStation.Checks.psm1` -- `Find-SupervisorPair -Folder` l. 849 (supervisor = `--supervise` w linii poleceń), `Get-TaskFacts` l. 871, `Get-TaskProblems -Facts -ExePath -VersionDir -User` l. 892 (sprawdza też trigger, logon, ustawienia), `Write-CheckConfig` l. 927, `Get-MediaStationProcessesUnder`, `Send-ShellTileKey` l. 702, `Stop-ProcessesUnder`, `Copy-NetflixProfile`, `Stop-Profile`; nowa funkcja modułu = wpis w `$moved` w `tools/check-checks-module.ps1`.
- `tools/fixtures/check-supervise.fixture.jsonl` -- zapisany bieg K, W, U, N (i inne) dla `-SelfTest`; K ma dziś `restartInMs` 1000/2000/4000.
- `tools/check-install.ps1` -- bez zmian w logice (`Get-SupervisedRunProblems` nie liczy `attempt`); jego `-SelfTest` w weryfikacji.
- `MediaStation.exe` to `WinExe`: PowerShell `&` nie czeka na jego koniec; kontrola uruchamia go `Start-Process -Wait -PassThru`.
- Stan UM760 przy planie: brak procesu `MediaStation`, wolne numery DW od DW-325.

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.Core/Supervise/VersionFolder.cs` (nowy) -- `ExeName = "MediaStation.exe"`, `IsValidName(string)` wg reguły z Always -- jedna reguła nazwy dla CLI, celu i handoffu.
- [ ] `src/MediaStation.Core/Supervise/InstallContext.cs` i `ApplyVersionTarget.cs` (nowe) -- `InstallContext(InstallRoot, CurrentVersion, TaskName?)`; `ApplyVersionTarget.Resolve(string path, InstallContext? install, Func<string,bool> fileExists, bool rejectCurrent = true)` → `Accepted(Version, VersionDir, ExePath)` | `Rejected(Reason)` wg macierzy (`sameVersion` tylko przy `rejectCurrent`) (bez `System.IO.Path`: `/`→`\`, obcięcie końcowych `\`, segmenty `.`/`..` → `notInInstallRoot`, rodzic porównany `OrdinalIgnoreCase`, absolutność przez `WindowsPaths.IsFullyQualified`) -- AD-17 „nowa wersja z katalogu instalacji działającego exe”.
- [ ] `src/MediaStation.Core/Supervise/HandoffRequest.cs` i `ApplyVersionRequest.cs` (nowe) -- nazwy plików (`handoff-<pid>.json`, `apply-version.request.json`), `Serialize`/`Parse` (`schemaVersion` 1; `version` prawidłowa nazwa; `path` niepusty) → wartość albo powód -- formaty plików w Core.
- [ ] `src/MediaStation.Core/Supervise/SupervisorHandoff.cs` (nowy) -- `TaskArguments = "--supervise"`, `NewSupervisorArguments(rollbackTo)` = `["--supervise","--rollback-to",rollbackTo]`, `Plan(InstallContext?, string version, fileExists)` → `HandoffPlan(TaskName, ExePath, WorkingDirectory, Arguments, RollbackTo)` | `Rejected(reason)` -- polecenie przepięcia jako czysta funkcja.
- [ ] `src/MediaStation.Core/Supervise/SupervisedChild.cs` -- `ReadyEventName(int supervisorPid)` = `Local\MediaStation.Ready.<pid>` (invariant) -- AD-17 „nazwa z pid supervisora”.
- [ ] `src/MediaStation.Core/Supervise/SupervisorBackoff.cs` -- usunąć `StableAfter` i zależność czasu życia; `Next(bool childWasReady)` (dziecko, które właśnie padło): gotowe → próba 1, inaczej poprzednia + 1; reszta (sufit, brak przepełnienia, `ShouldRestart`) jak dziś; doc-komentarz o gotowości -- wpis zastępuje próg.
- [ ] `src/MediaStation.Core/Supervise/SupervisorRun.cs` -- `RunAsync(SupervisorPorts ports, ILog, TimeProvider, SupervisorContext ctx, CancellationToken)`; porty: `IChildLauncher`, `IReadinessEvent` (`Reset()`, `IsSet`, `WaitAsync(ct)`), `IHandoffPort` (`ReadRequest(supervisorPid)` → tekst albo null i usuwa plik, `RepointTask(taskName, exe, arguments, workingDirectory)`, `StartSupervisor(exe, workingDirectory, arguments)` → pid); `SupervisorContext(ExePath, WorkingDirectory, SupervisorPid, InstallContext? Install)`; pętla: reset eventu → start → `WhenAny(wyjście, gotowość)` → `superviseChildReady {pid}` raz (także gdy event jest ustawiony dopiero przy wyjściu) → kod 15: handoff wg macierzy i wpisów z Design Notes, sukces → `return 0` -- AD-2, AD-17.
- [ ] `src/MediaStation.Core/Cli/CliArgs.cs`, `StartDecision.cs`, `ExitCode.cs` -- `CliMode.Supervise(string? RollbackTo)`, `CliMode.ApplyVersion(string Path)` (`LogName` `applyVersion`), kształty i odrzucenia z macierzy (nowe powody po angielsku); `StartDecision.Supervise(RollbackTo)`, `StartDecision.ApplyVersion(Path)` bez wołania mutexu; `ApplyVersion = 15`, `ApplyVersionFailed = 16` z opisami -- jeden słownik.
- [ ] `src/MediaStation.Core/Install/DataRootResolution.cs` -- `Resolved(DataRoot, InstallInfo? Install)`, `InstallInfo(string? TaskName)`: `null` przy `Missing`; `taskName` niebędący niepustym stringiem → `TaskName` null, bez `Invalid` -- odczyt `taskName` (AD-17, addytywnie).
- [ ] `src/MediaStation.Core/Contracts/AppCommands.cs`, `Messages.cs`, `MessageTypes.cs`, `src/MediaStation.Core/Ports/Ports.cs` -- `ApplyUpdate(long CmdId, string Path) : Command`, Event `ApplyVersionRequested(string Path)`, `ErrorCode.UpdateApplyRejected` na końcu enumu, oba rekordy w `MessageTypes.All`, `IUpdatePort { void Apply(ApplyUpdate command); }` -- kontrakt AD-17 i AD-4.
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.cs` i `Orchestrator.Update.cs` (nowy) -- ramię `ApplyVersionRequested` → jedna komenda `ApplyUpdate(NextCmdId(), path)` w każdym stanie, bez zmiany stanu i snapshotu -- Command wychodzi z Orchestratora (AD-3); 14 dołoży `UpdateStaged` w tym samym miejscu.
- [ ] `src/MediaStation.App/Orchestrator/CommandRouter.cs` -- port `IUpdatePort` w konstruktorze, `case ApplyUpdate apply: _update.Apply(apply)` -- wykonawca.
- [ ] `src/MediaStation.App/DataPaths.cs` -- `Staging` (`<root>\staging`) -- AD-17 „`staging/` w data root”.
- [ ] `src/MediaStation.App/Supervise/ReadinessSignal.cs` (nowy) -- jednorazowy zatrzask: `Signal()` otwiera `EventWaitHandle.TryOpenExisting(ReadyEventName(pid))` (opener wstrzykiwany), `Set`, wpis `readySignaled {supervisorPid}`; brak eventu → `readySignalFailed {supervisorPid, reason}` (warn); bez supervisora no-op bez wpisu -- gotowość po stronie dziecka.
- [ ] `src/MediaStation.App/Shell/ShellBridge.cs` -- opcjonalny parametr `Action? onHomeScreen = null`, wołany raz, po `LogSnapshotPublished` w obu miejscach, tylko dla snapshotu z `ConfigErrors.Count == 0` -- „pierwszy snapshot ekranu głównego”.
- [ ] `src/MediaStation.App/Supervise/ApplyUpdateExecutor.cs` (nowy, `IUpdatePort`) -- wejście: `InstallContext?`, pid supervisora (`int?`), `DataPaths.Staging`, `fileExists`, zapis atomowy (`.tmp` + `File.Move(overwrite)`), `post`, `shutdown(int)`, log; wg wiersza `ApplyUpdate` macierzy; `shutdown` przez `Dispatcher.BeginInvoke` -- jedyne miejsce kodu 15.
- [ ] `src/MediaStation.App/Supervise/ApplyVersionRequestWatcher.cs` (nowy) -- `FileSystemWatcher` na `Staging` (katalog tworzony), filtr `apply-version.request.json`, zdarzenia `Created`/`Renamed`/`Changed`; odczyt (3 próby co 50 ms przy `IOException`), usunięcie, `Parse` → `post(ApplyVersionRequested)` + `applyVersionRequested {path}` albo `applyVersionRequestInvalid {reason}` (warn); plik zastany przy starcie → usunięty, `applyVersionRequestDiscarded` (info); `IDisposable` -- kanał `--apply-version` → dziecko.
- [ ] `src/MediaStation.App/Supervise/ApplyVersionMode.cs` (nowy) -- `--apply-version`: `ApplyVersionTarget.Resolve` z kontekstem własnego exe i `rejectCurrent: false` (bieżącą wersję zna dziecko, a autor może wołać exe nowej wersji); odrzucenie → `applyVersionRejected {path, reason}` (error), 16; inaczej zapis żądania atomowo, czekanie do 10 s (co 100 ms, `TimeProvider`) na zniknięcie pliku → `applyVersionDelivered {path, version}`, 0; po terminie usunięcie, `applyVersionUndelivered` (error), 16; wszystkie wpisy `src: applyVersion`; logika w klasie z wstrzykiwanym fs i zegarem -- ręczne N+1 nad N bez Updatera.
- [ ] `src/MediaStation.App/Platform/System/ScheduledTaskAction.cs` i `NativeMethods.txt` -- `Repoint(taskName, exe, arguments, workingDirectory)`: COM Task Scheduler przez CsWin32 (`TaskScheduler`, `ITaskService.Connect` z pustymi `VARIANT`, `GetFolder("\\")`, `GetTask`, `Definition`, `Actions`: dokładnie jedna akcja `TASK_ACTION_EXEC` → `IExecAction` `Path`/`Arguments`/`WorkingDirectory`, `RegisterTaskDefinition` z `TASK_UPDATE` i `TASK_LOGON_INTERACTIVE_TOKEN`); inna liczba albo typ akcji → wyjątek. Jeśli CsWin32 0.3.363 nie wygeneruje kompilowalnych typów, ta sama metoda robi `schtasks.exe /Query /TN <nazwa> /XML` → zmiana `Exec/Command`, `Exec/Arguments`, `Exec/WorkingDirectory` w XML → `schtasks.exe /Create /TN <nazwa> /XML <plik tymczasowy> /F`; wybór do Implementation Notes -- przepięcie bez ruszania triggera i principal.
- [ ] `src/MediaStation.App/Supervise/SuperviseMode.cs` i `SupervisorHandoffPlatform.cs` (nowy) -- kontekst z `AppContext.BaseDirectory` (katalog wersji, jego rodzic, nazwa) i `InstallInfo`; `NamedReadinessEvent` (`EventWaitHandle` ManualReset, nazwa z własnego pid); `IHandoffPort`: plik `Staging\handoff-<pid>.json` (odczyt + usunięcie), `ScheduledTaskAction.Repoint`, `CreateSupervisorStartInfo(exe, dir, args)` (pure: `ArgumentList`, `UseShellExecute=false`, `WorkingDirectory`, `Environment.Remove(MEDIASTATION_SUPERVISOR_PID)`) -- adaptery handoffu poza Core.
- [ ] `src/MediaStation.App/CompositionRoot.cs` -- `installFile`/`Resolved.Install` → `InstallContext`; gałęzie `StartDecision.Supervise` (z `RollbackTo`, tylko w wpisie `start`) i `ApplyVersion` (bez `AttachStopLogging`); w `StartRun`: `ReadinessSignal` do `ShellBridge`, `ApplyUpdateExecutor` do `CommandRouter`, watcher po `loop.Start()` tylko przy instalacji i supervisorze, `Dispose` w `app.Exit` -- jedno miejsce składania.
- [ ] `src/MediaStation.App/Shell/ShellRecovery.cs:60` -- komentarz bez `SupervisorBackoff.StableAfter` -- stała znika.
- [ ] `tests/MediaStation.Core.Tests/` -- `VersionFolderTests`, `ApplyVersionTargetTests` (każdy wiersz celu), `HandoffRequestTests`, `ApplyVersionRequestTests`, `SupervisorHandoffTests` (polecenie przepięcia i argumenty `--rollback-to`), `SupervisorBackoffTests` (przepisane: sekwencja, gotowość zeruje, sufit, 100 awarii), `SupervisorRunTests` (fake event/handoff: gotowość → próba 1; brak → wzrost; `superviseChildReady` raz; handoff udany: kolejność wywołań i wpisów, return 0; każdy powód porażki → brak `StartSupervisor`, restart; `startFailed` → przepięcie z powrotem), `CliArgsTests`, `StartDecisionTests` (ApplyVersion bez mutexu), `ExitCodeTests` (15, 16, decyzja restartu dla każdego kodu), `DataRootResolutionTests` (`taskName`), `MessageTypesTests`, `OrchestratorApplyUpdateTests` (nowy), `CommandRouterTests`, `ShellBridgeTests` (sygnał po pierwszym snapshocie ekranu głównego i nie wcześniej, raz), `SuperviseModeSourceTests` (dalej bez `SingleInstance`, `LoadConfig`, `WebView2`) -- macierz w testach.
- [ ] `tests/MediaStation.App.Tests/` -- linki nowych plików App w csproj; `ReadinessSignalTests` (prawdziwy event o unikalnej nazwie), `ApplyUpdateExecutorTests` (katalog tymczasowy: nieistniejąca ścieżka → błąd bez pliku i bez `shutdown`; `notSupervised`; `notInstalled`; sukces → treść pliku, `shutdown(15)`), `ApplyVersionRequestWatcherTests`, `ApplyVersionModeTests` (odrzucenie, brak odbiorcy, odbiorca), `SupervisorHandoffPlatformTests` (`CreateSupervisorStartInfo`, plik żądania) -- ścieżki App bez Task Schedulera.
- [ ] `tools/check-supervise.ps1` -- wg Design Notes „Kontrola”: drugi pakiet, readiness w K/W/R/A/L, nowa reguła sekwencji, `Split-SupervisorRuns` z trybem CLI, przebieg H (13), H2 (14, `-Netflix`), cleanup 15; help (kroki, gałęzie bez żywego przebiegu); `-SelfTest` -- kontrola z `verify`.
- [ ] `tools/fixtures/check-supervise.fixture.jsonl` -- K, R, A z gotowością (próby 1/1000), W i L bez gotowości (1, 2…), nowe biegi H (stary i nowy supervisor, wpis `start` CLI w środku dziecka, negatywny `applyVersionRejected`) -- dane self-testu.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-325 i DW-326 wg Design Notes; `architecture-mediastation.md` AD-17 „Gotowość” i punkt handoffu: znacznik `[zbudowane, ticket 11.11, <data> (auto)]` z nazwami wpisów, kodami 15/16 i `--apply-version` (wykonanie kierunku), osobny commit `docs` z `[ticket 11.11]` i wpis `event` w `.memlog.md` -- reguła „Zmiana AD w budowie”.

**Acceptance Criteria:**
- Given czyste drzewo na bieżącej maszynie, when `dotnet test MediaStation.slnx`, then 0 błędów (poza zapisanymi `ForegroundTextSinkNotepadTests`, jeśli gałąź ich nie dotyka), a wśród zielonych są testy z Tasks: sygnał gotowości dopiero po pierwszym snapshocie ekranu głównego (fake), kod 15 z nazwą wersji w pliku, polecenie przepięcia i `--rollback-to`, nieistniejąca ścieżka → błąd bez handoffu.
- Given `check-supervise.ps1 -SelfTest` i `check-install.ps1 -SelfTest` w Windows PowerShell 5.1 i pwsh 7, when biegną bez aplikacji i zadań, then każdy przypadek PASS i exit 0; `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 w obu edycjach.
- Given brak działającej MediaStation i wolny mutex, when `check-supervise.ps1 -Netflix` biegnie na żywo, then `VERDICT PASS` (exit 0), a krok 13 (H) w `steps.jsonl` ma: akcja zadania testowego wskazuje `<root>\N+1\MediaStation.exe`, `--supervise`, katalog N+1, trigger i ustawienia jak po `install.ps1`; stary supervisor zakończony z `LastTaskResult` 0; nowy supervisor z linią poleceń `--supervise --rollback-to N` i wpisem `start` wersji N+1; dziecko N+1 z `readySignaled`, `superviseChildReady` i `snapshotPublished`; stand-in uruchomiony przed handoffem z `appWindowAttached {adopted: true}` o tym samym `hwnd` i `rootPid`, żywy przez cały bieg; negatywne `--apply-version` z nieistniejącą ścieżką: exit 16, `applyVersionRejected`, zadanie bez zmian.
- Given ten sam bieg, when krok 14 (H2, Netflix) się kończy, then `pass` z `appAdopted` przeglądarki kopii profilu po handoffie albo `notApplicable` z powodem w werdykcie (nigdy FAIL z powodu konta).
- Given działająca MediaStation spoza katalogu kontroli albo zajęty mutex, when kontrola startuje, then `VERDICT could not run: <powód>` (exit 2) przed pakowaniem i nic nie zostaje zatrzymane ani przepięte.

## Implementation Notes

Etap dev (`bmad-build-auto`, ta sama sesja), 2026-11-26, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Commity: `373f940` (src i testy), `9bb84b2` (kontrola i fixture), `d81679f` (AD-17, DW-325, DW-326).

Decyzje i odstępstwa (wszystkie `(auto)`):
- **Przepięcie zadania przez COM późnym wiązaniem, nie CsWin32 i nie `schtasks`.** `ScheduledTaskAction.Repoint` używa `Schedule.Service` przez `dynamic` (`Connect`, `GetFolder`, `GetTask`, `Definition.Actions`, `RegisterTaskDefinition` z `TASK_UPDATE` i `TASK_LOGON_INTERACTIVE_TOKEN`). Powód: nie wymaga wygenerowanych typów `VARIANT` ani konwersji XML (wyjście `schtasks /Query /XML` idzie w stronie kodowej konsoli i psuje ścieżki z polskimi literami, np. `C:\Users\Użytkownik\...`). Dopuszczone przez plan jako alternatywa; wynik potwierdzi dopiero E2E (krok 13 kontroli).
- **`CommandRouter` dostaje `IUpdatePort? update = null` jako ostatni parametr**, a nie w środku listy: 22 miejsca w testach tworzą router, a `ApplyUpdate` bez portu kończy się wpisem `commandWithoutPort` (warn). W aplikacji port jest zawsze podany.
- **Gotowość wymaga `ready` strony.** `ShellBridge` woła `onHomeScreen` dopiero, gdy strona zgłosiła `ready` (po nawigacji flaga spada), bo widok przyjmuje snapshot także przed załadowaniem strony; sam wysłany snapshot nie dowodzi ekranu głównego (DW-326).
- **`SupervisedChild.SupervisorPid`** (nowa funkcja obok `IsSupervised`, ta sama reguła); `CompositionRoot` dalej wylicza `supervised` z `IsSupervised` (test `CompositionRootStartupOrderTests`).
- **Kontrola:** `Split-SupervisorRuns` zakłada, że stary supervisor zapisuje `superviseHandoff` i `stop` przed `start` nowego (nowy proces potrzebuje setek ms). Bieg H2 (Netflix) idzie za krokiem 12 i używa tej samej kopii profilu; gdy krok 12 był not applicable, H2 też. Własne testy kontroli: 196 przypadków `-SelfTest` (fixture: dziesięć biegów, w tym dwa biegi handoffu).
- `ApplyVersionRequestWatcher` zabiera plik na `Created`/`Renamed`/`Changed` pod blokadą; zatrzymany plik zastany przy starcie jest usuwany i nigdy nie stosowany.

Pliki: Core: `Supervise/{VersionFolder,InstallContext,ApplyVersionTarget,HandoffRequest,ApplyVersionRequest,SupervisorHandoff,SupervisorBackoff,SupervisorRun,SupervisedChild}.cs`, `Cli/{CliArgs,StartDecision,ExitCode}.cs`, `Install/DataRootResolution.cs`, `Contracts/{AppCommands,Messages,MessageTypes}.cs`, `Ports/Ports.cs`, `Orchestrator/{Orchestrator,Orchestrator.Update}.cs`. App: `Supervise/{ReadinessSignal,ApplyUpdateExecutor,ApplyVersionRequestWatcher,ApplyVersionMode,SupervisorHandoffPlatform,SuperviseMode}.cs`, `Platform/System/ScheduledTaskAction.cs`, `Shell/{ShellBridge,ShellRecovery}.cs`, `Orchestrator/CommandRouter.cs`, `DataPaths.cs`, `CompositionRoot.cs`. Narzędzia: `tools/check-supervise.ps1`, `tools/fixtures/check-supervise.fixture.jsonl`. Dokumenty: `deferred-work.md` (DW-325, DW-326), AD-17 i `.memlog.md`.
## Dev #2 (poprawka po E2E fail)

Etap dev #2 (`bmad-build-auto`, `11.11 full`), 2026-11-26, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).

Decyzja 2026-11-26 (auto): **reguła kontroli była błędna, start zostaje bez zmian.** Reguła „nowy supervisor jest dzieckiem starego” (`ParentProcessId` = pid starego) sprawdzała relację rodzica, a AD-17 wymaga niezależności nowego supervisora od starego i od instancji zadania. WMI zachowuje pid twórcy jako `ParentProcessId` także po jego końcu, więc nowy supervisor startowany przez `Process.Start` zawsze go pokazuje. Przeżycie nowego supervisora po końcu starego dowodzą próbki co 250 ms przez 30 s (`Get-HandoffSamplingProblems`; E2E: `PAlive`, `NewSupervisors: 1` w każdej próbce), a ryzyko jobu zadania nie wystąpiło. `CREATE_BREAKAWAY_FROM_JOB` nie jest więc potrzebne i nie dodano go (dodałoby kod bez dowodu szkody). Wpis `deferred` o jobie zadania jest rozstrzygnięty przez ten bieg E2E.

Zmiana: `tools/check-supervise.ps1` -- reguła z l. 2092 zastąpiona czystą funkcją `Get-NewSupervisorProblems -OldPid -NewPid -OldAlive -NewParentPid`: nowy supervisor ma inny pid niż stary, a stary już nie żyje. Relacja rodzica nie jest oceniana. Regresja: `-SelfTest` ma 3 nowe przypadki (pid twórcy jako `ParentProcessId` przechodzi; ten sam pid; stary jeszcze żywy), razem 199 przypadków.

Weryfikacja na UM760: `check-supervise.ps1 -SelfTest` 199 PASS (Windows PowerShell 5.1 i pwsh 7); `check-install.ps1 -SelfTest` 44 PASS (oba); `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 (oba); `dotnet test MediaStation.slnx` 4933 testy, 4932 zielone, 1 pominięty, 0 niepowodzeń. Kodu `src/` nie zmieniono. Kontroli na żywo nie uruchamiano (etap E2E). Bez nowych wpisów DW.

## Plan Change Log

## Review Triage Log

### 2026-11-26 — Review pass
- verdicts: 44 findings — high 0, medium 3, low 15, false 7, maybe-false 3 (plus 16 rows of the intent-alignment lens, descriptive, no verdict)
- findings:
  - `[low]` `[defer]` Backoff w pętli po gotowości (1 s bez końca) — DW-325 opisuje to z planu; dopisano dziecko na ekranie błędu configu.
  - `[low]` `[defer]` `--apply-version` kod 0 po odbiorze, mimo odrzucenia przez dziecko — DW-327 (owner: architecture).
  - `[maybe-false]` `[defer]` Nowy supervisor może zginąć z jobem zadania — rozstrzyga bieg H (próbki), poprawka dev #2 z planu; zapisane w `deferred`.
  - `[low]` `[reject]` `--rollback-to` sparsowany, nieużyty — świadomie: rollback buduje 11.12, w 11.11 tylko trafia do `start` (plan, Design Notes).
  - `[low]` `[reject]` `TryHandoff` zamienia powód parsera na `noRequest` — to wiersz macierzy planu („brak/zły plik: noRequest”).
  - `[low]` `[reject]` Watcher: wyścig między usunięciem starego pliku a włączeniem, brak `Error`, pliki `.tmp` — okno mikrosekund i wymaga CLI w tej chwili; poprawka dodaje gałęzie za mało; `.tmp` zostaje w `staging\` i jest nadpisywany.
  - `[false]` `[reject]` Osierocony `handoff-<pid>.json` i powtórzenie po ponownym użyciu pid — supervisor czyta plik tylko po kodzie 15, a dziecko zapisuje go tuż przed (`overwrite`), więc stary plik nie jest odczytany.
  - `[maybe-false]` `[defer]` `ScheduledTaskAction`: brak testu jednostkowego, principal przy `RegisterTaskDefinition`, brak zwalniania obiektów COM — wpis w `deferred`; testuje to bieg H (`Get-TaskProblems` po handoffie).
  - `[low]` `[patch]` `VersionFolder` używa `\d` (cyfry Unicode) — poprawione na `[0-9]`, test z cyframi arabskimi. Kropka na końcu sufiksu zostaje (ta sama reguła co nazwa paczki w `install.ps1`).
  - `[low]` `[patch]` Tekst werdyktu mówi o „rosnącym backoffie” w biegu K — poprawiony na regułę gotowości.
  - `[low]` `[patch]` `function Get-LevelProblems {` sklejone z komentarzem; puste linie na końcu plików — poprawione.
  - `[low]` `[patch]` Wykonawca `ApplyUpdate` kończy dziecko przy braku `taskName`, choć handoff i tak padnie (`noTaskName`) — dodany strażnik `noTaskName` w wykonawcy i test.
  - `[low]` `[patch]` Brak testu, gdy przywrócenie zadania po `startFailed` też rzuca — dodany test `A_task_that_cannot_be_put_back_...`.
  - `[low]` `[patch]` Komentarz `IHandoffPort.StartSupervisor` obiecuje start poza jobem, kod tego nie robi — komentarz mówi, co rozstrzyga bieg H.
  - `[low]` `[reject]` Różnica języka powodów w `CliArgs` — plan: nowe powody po angielsku.
  - `[low]` `[reject]` Duplikaty parserów, nazwy, rzutowanie wzorcem, `fromVersion`/`rollbackTo` ta sama wartość, opcjonalny port routera, ten sam `ErrorCode` dla zapisu — kosmetyka bez nazwanej szkody; opcjonalny port opisany w Implementation Notes.
  - `[low]` `[reject]` Watcher: `File.Delete` po odczycie, wyjątek spoza `IOException` w wykonawcy i przy starcie watchera, latch `ReadinessSignal` przed `Set` — niskie prawdopodobieństwo, poprawka dodaje gałęzie; awaria watchera wyłącza tylko `--apply-version`.
  - `[false]` `[reject]` Brak plików schematów w diffie — generowane przy buildzie (`npm run contracts`), testy kontraktów zielone.
  - `[false]` `[reject]` Brak zmian AD i ticketu w diffie — diff obejmuje `src`, `tests`, `tools`; AD-17, DW i memlog są w commicie `d81679f`.
  - `[false]` `[reject]` `_pageReady` redundantny w `ShellBridge` — `Flush` wysyła snapshot także bez `ready` (test pokazał wywołanie bez flagi), flaga jest potrzebna.
  - `[false]` `[reject]` Opis, co dzieje się z Moonlightem i Edge przy kodzie 15 — to adopcja AD-10; bieg H sprawdza stand-in `native`, Netflix to best-effort (H2) i zbiorczy odbiór.
  - `[false]` `[reject]` Wiersze audytora zgodności z intencją (odczyty A–E) — opis, bez nowych wad; rozbieżności (ścieżka vs nazwa wersji, `--apply-version` przez kanał plikowy, gotowość po `ready` strony) to decyzje planu `(auto)` i DW-326.
## Design Notes

Decyzje planu (2026-11-26 (auto), etap plan, ran on UM760; Build lead przekaże je w handoffie):
- **`--apply-version` przez działające dziecko.** Opis wpisu mówi „ten sam kod bez Updatera”, a `verify` każe sprawdzić, że stary supervisor sam się zakończył. Dlatego CLI nie robi handoffu sam: zostawia żądanie w `staging\` data rootu (wspólny, bo czyta ten sam `install.json`), dziecko je zabiera, idzie Event `ApplyVersionRequested` → Orchestrator → `ApplyUpdate` → kod 15 → handoff supervisora. Kanał plikowy nie dodaje obiektu jądra o nazwie globalnej (AD-17 każe nazywać obiekty pary `pid` supervisora). Watcher działa tylko w dziecku zainstalowanym i nadzorowanym. Opis kanału nie jest w AD-17: DW-326.
- **Gotowość = pierwsze udane wysłanie snapshotu bez błędu configu** (to samo zdarzenie co wpis `snapshotPublished`, którego kontrole używają jako znacznika ekranu głównego). Bez nowej wiadomości Shell → Core (AD-16 ma zamkniętą listę). Ekran błędu configu nie jest ekranem głównym. Doprecyzowanie AD-17 „wyrenderowany”: DW-326.
- **Gotowość zeruje backoff** zamiast 60 s życia. Skutek: awaria po ekranie głównym restartuje zawsze po 1 s, bez końca (dawniej rosło do 30 s). Decyzja o limicie należy do architektury: DW-325. Kontrole K, R i A oczekują teraz prób 1/1000 po gotowym dziecku; W i L (dziecko pada przed gotowością) dalej 1, 2… — to dowód na żywo, że gotowość zastąpiła próg.
- **Nazwa wersji, nie ścieżka:** dziecko → supervisor przez `handoff-<supervisorPid>.json` z `version`; supervisor składa ścieżkę z własnego katalogu instalacji i sprawdza ją ponownie. `--rollback-to` niesie nazwę (AD-17: bez ścieżek do nowego supervisora); w 11.11 tylko trafia do wpisu `start`, rollback buduje 12.
- **Po handoffie supervisor kończy się 0** (zamierzony koniec, `LastTaskResult` 0). Nowy supervisor działa poza instancją zadania; przy następnym logowaniu zadanie startuje N+1. Ryzyko: gdyby Task Scheduler kończył potomków instancji po wyjściu starego supervisora, nowy supervisor zginie; kontrola H to wykryje (próbkowanie co 250 ms do 30 s po końcu starego), a poprawka dev #2 to `CREATE_BREAKAWAY_FROM_JOB` przy starcie nowego.
- **Netflix po handoffie (H2)** stosuje N nad N+1 (ten sam kod w drugą stronę), bo trzecia paczka wydłużyłaby kontrolę o kolejny `dotnet publish`; best-effort jak krok 12.

Wpisy logu (nowe):

| src / msg | poziom | data |
|---|---|---|
| supervise `superviseChildReady` | info | `pid` |
| supervise `superviseHandoffRequested` | info | `pid`, `version` |
| supervise `superviseTaskRepointed` | info | `taskName`, `exe` |
| supervise `superviseHandoff` | info | `fromVersion`, `toVersion`, `supervisorPid` (nowy), `rollbackTo` |
| supervise `superviseHandoffFailed` | error | `pid`, `reason`, `version?` (+ wyjątek przy `taskRepointFailed`/`startFailed`) |
| app `readySignaled` / `readySignalFailed` | info / warn | `supervisorPid` (+ `reason`) |
| update `applyVersionRequested` / `applyVersionRequestInvalid` / `applyVersionRequestDiscarded` | info / warn / info | `path` / `reason` / — |
| update `applyUpdate` / `applyUpdateRejected` / `applyUpdateFailed` | info / error / error | `cmdId`, `version` / `cmdId`, `path`, `reason` |
| applyVersion `applyVersionDelivered` / `applyVersionRejected` / `applyVersionUndelivered` | info / error / error | `path`, `version?`, `reason?` |

Kontrola `tools/check-supervise.ps1` (zmiany; reszta biegów bez zmian):
- Stałe: `$versionNext = "0.0.1-check.<ts>"`, `$versionDirNext`, `$exePathNext`. Krok 1 buduje też drugi pakiet (`package.ps1 -Version $versionNext`, ta sama asercja `ProductVersion`).
- `Split-SupervisorRuns`: wpis `start` z `args[0] == '--apply-version'` i wpisy `src: applyVersion` nie są dzieckiem i nie tną segmentu; zbiera je osobna lista (`ApplyVersionEntries`).
- `Get-RunStartProblems -ExpectedArgs` (domyślnie `@('--supervise')`, wersja dzieci = wersja supervisora).
- `Get-FailureSequenceProblems`: oczekiwana próba = 1, gdy dziecko, którego dotyczy wpis, ma w S `superviseChildReady` ze swoim `pid`, inaczej próba poprzedniego wpisu + 1 (pierwszy wpis: 1); oczekiwane `restartInMs` = min(1000 × 2^(próba−1), 30000) dokładnie (zamiast „ściśle rosnące”). Nowa `Get-ReadinessProblems`: dziecko ma `readySignaled {supervisorPid: S}` wtedy i tylko wtedy, gdy ma `snapshotPublished`, nie przed pierwszym z nich, a S ma dla niego jeden `superviseChildReady`. Wołana w K, W, R, A, L (i U: brak).
- Krok 13, bieg H: `Write-CheckConfig` z kafelkiem `native`; rozpakowanie zipu N+1 do `<root>\.N+1.partial-<guid>` i przeniesienie na `<root>\N+1` (bez `install.ps1`, który przepiąłby zadanie); `Get-TaskProblems` na N. Zadanie → para pod N, `snapshotPublished` i gotowość C1, OK na kafelku → H, P. Negatyw: `Start-Process $exePath -ArgumentList '--apply-version', "`"$root\9.9.9-check-missing`"" -Wait -PassThru` → exit 16, wpis `applyVersionRejected {reason: noExe}`, C1 żywe, zadanie na N. Potem to samo z `$versionDirNext` → exit 0 do 15 s. Do 30 s stary S znika, do 60 s para pod N+1. Próbkowanie co 250 ms (pomija proces z `--apply-version`): P żywy, najwyżej jedno dziecko naraz, nowy S żyje 30 s po końcu starego. Oceniane czystą funkcją `Get-HandoffRunProblems` (stary bieg: jedno dziecko, `readySignaled`, `applyVersionRequested`, `applyUpdate {version: N+1}`, `stop {exitCode: 15}`, S: `superviseHandoffRequested`, `superviseTaskRepointed`, `superviseHandoff {fromVersion N, toVersion N+1, rollbackTo N, supervisorPid = nowy}`, `stop {exitCode: 0}`, bez `supervisorChildExited`; nowy bieg: `start` args `[--supervise, --rollback-to, N]` wersja N+1, dziecko N+1 gotowe, `appWindowAttached {adopted: true}` z H i P, bez `appLaunch`; zamknięcie → 0) oraz `Get-TaskProblems` na N+1, `LastTaskResult` 0, linia poleceń nowego S. Ostrzeżenia biegu: tylko `mutexAbandoned`, `appIconMissing` i dokładnie jeden `applyVersionRejected`.
- Krok 14, bieg H2 (tylko `-Netflix` i bez powodów not applicable kroku 12; inaczej `notApplicable` z powodem): config z samym kafelkiem Netflixa (kopia profilu z kroku 12), zadanie (teraz N+1), OK → `pageHello`, `--apply-version <root>\N` z exe N+1, ocena `Get-BrowserAdoptionProblems` dziecka wersji N i `start` nowego S z `--rollback-to N+1`; brak `pageHello`, `limit` albo login → `notApplicable`. Zamknięcie, `Stop-Profile`.
- Krok 15 = dawny 13 (cleanup), dodatkowo: zadanie testowe usunięte niezależnie od tego, na którą wersję wskazuje.
- `-SelfTest`: fixture i mutacje po jednym problemie: K z próbą 2 po gotowym dziecku, W z próbą 1 po niegotowym, brak `readySignaled`, `readySignaled` przed snapshotem; H: brak `superviseHandoff`, zły `rollbackTo`, dziecko `stop` 0 zamiast 15, `supervisorChildExited` w starym biegu, `adopted: false` po handoffie, inny `hwnd`, wpis `start` CLI w środku dziecka nie tnie segmentu, dwa dzieci naraz w próbkach, `Get-TaskProblems` na złym exe.

Gałęzie bez żywego przebiegu (tylko testy): `--apply-version` z exe bez `install.json` (pisałby do logu użytkownika), brak odbiorcy żądania, `applyVersionRequestInvalid`, plik handoffu brakujący albo zły, brak `taskName`, `taskRepointFailed`, `startFailed` i cofnięcie przepięcia, `readySignalFailed`, `ApplyUpdate` z `UpdateStaged` (14).

Nowe wpisy rejestru (dev dopisuje do `deferred-work.md`, format jak DW-324):
- DW-325 (`owner: architecture`, severity low): po zastąpieniu progu 60 s gotowością awaria po ekranie głównym restartuje co 1 s bez limitu; czy potrzebny limit albo dolny próg.
- DW-326 (`owner: architecture`, severity low): AD-17 nie opisuje kanału `--apply-version` (plik `apply-version.request.json` w `staging\`, watcher dziecka, kody 15/16) ani definicji gotowości jako dostarczonego snapshotu bez błędu configu; do zapisania w AD-17 albo zmiany.

## Verification

**Commands:**
- `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` -- expected: maszyna zapisana w Implementation Notes.
- `dotnet test MediaStation.slnx` -- expected: 0 błędów; porażki tylko w `ForegroundTextSinkNotepadTests` zapisane z nazwami i powtórzeniami.
- `cd web; npm run contracts; npm run typecheck` -- expected: exit 0 (nowe rekordy w `MessageTypes` dają nowe schematy; `web/` bez zmian w git).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1 -SelfTest`, `pwsh -NoProfile -File tools/check-supervise.ps1 -SelfTest`, to samo dla `tools/check-install.ps1 -SelfTest` -- expected: exit 0 w każdym.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1`, `pwsh -NoProfile -File tools/check-checks-module.ps1`, `pwsh -NoProfile -File tools/check-run-entries.ps1` -- expected: exit 0 w każdym.

**E2E (fp-e2e stage):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1 -Netflix` na bieżącej maszynie -- expected: `VERDICT PASS`, exit 0, kroki 0-15 w `steps.jsonl`, krok 13 (H) `pass` z asercjami z AC, krok 14 (H2) `pass` albo `notApplicable` z powodem; po biegu `Get-ScheduledTask -TaskName 'MediaStation-Check-*'` pusty, brak procesu pod `$tmp`, hash `config\` użytkownika bez zmian, `Test-Path "$env:LOCALAPPDATA\Programs\MediaStation"` jak przed biegiem; exit 2 z powodem, gdy działa inna MediaStation (wtedy not applicable z tym powodem).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1` -- expected: `VERDICT PASS` (regresja startu pod supervisorem z gotowością).
- Na żywo nie zachodzą (zbiorczy odbiór na UM760): handoff na prawdziwej instalacji `%LOCALAPPDATA%\Programs\MediaStation` z zadaniem `MediaStation`, adopcja zalogowanego Netflixa użytkownika i prawdziwego Moonlighta po handoffie, start N+1 po restarcie Windows.

**Manual checks (if no CLI):**
- Po E2E: zadanie `MediaStation` (jeśli istnieje) nieruszone; w `%LOCALAPPDATA%\MediaStation\profiles` i `staging\` użytkownika nie przybyło plików.

## Auto Run Result

Status: built (etap dev, `bmad-build-auto`, route `full`, review `thorough`). Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-26.

Zmiana: dziecko zgłasza gotowość (`Local\MediaStation.Ready.<pid>`) po pierwszym snapshocie ekranu głównego, który dotarł do strony po jej `ready`, a gotowość zastąpiła próg 60 s w backoffie; Command `ApplyUpdate` (z Eventu `ApplyVersionRequested`) kończy dziecko kodem 15 z nazwą wersji w `staging\handoff-<pid>.json`; supervisor robi handoff (przepięcie zadania z `install.json` przez COM, nowy supervisor z `--rollback-to`, koniec z kodem 0); `MediaStation.exe --apply-version <katalog wersji>` daje tę samą drogę dla autora (plik `staging\apply-version.request.json`, kody 0 i 16). `tools/check-supervise.ps1` ma bieg H (13) i H2 (14, `-Netflix`), cleanup to krok 15.

Review: 4 soczewki (blind-hunter, edge-case-hunter, verification-gap, intent-alignment); patche: 6 (wszystkie low), odroczone: 4 (DW-325 uzupełniony, DW-327, dwa ryzyka E2E: job zadania i przywracanie zadania, principal przy rejestracji), odrzucone: reszta z uzasadnieniem w `## Review Triage Log`. `followup_review_recommended: false` (żaden patch nie był high, medium: 0).

Weryfikacja na UM760: `dotnet test MediaStation.slnx` 4933 testy, 4932 zielone, 1 pominięty, 0 niepowodzeń (w tym `ForegroundTextSinkNotepadTests` bez porażek); `web`: `npm run contracts` i `npm run typecheck` exit 0; `check-supervise.ps1 -SelfTest` 196 przypadków PASS w Windows PowerShell 5.1 i pwsh 7; `check-install.ps1 -SelfTest` 44 PASS (oba); `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 (oba). Kontrola na żywo (`check-supervise.ps1 -Netflix`, `check-install.ps1`) jest etapem E2E; dev jej nie uruchamiał.

Ryzyka dla E2E: (1) `Schedule.Service` przez `dynamic` nie był jeszcze uruchomiony na zadaniu; (2) przeżycie nowego supervisora po końcu instancji zadania (job); (3) kolejność wpisów starego `stop` i nowego `start` w logu (założenie `Split-SupervisorRuns`); (4) kontrola buduje drugą paczkę, więc krok 1 jest dłuższy.

Poprzedni stan planu: ready-for-dev (etap plan, `bmad-build-auto`, route `full`, pinned; halt po planowaniu). Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-26, baseline `f0b4f0899c10a55bb178c0b17e32b1da8bc34435`, gałąź `ticket/11.11-wersjonowana-instalacja-handoff-supervisora`. Kodu nie zmieniono. Decyzje planu (auto) są w Design Notes; nowe wpisy rejestru do dopisania w etapie dev: DW-325, DW-326 (oba `owner: architecture`).

## E2E checks

### Attempt 1

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series). HEAD: `badd579889bb9f3d08d9e55748d1f43c77f40aed`. Czas: 2026-11-26, 04:40–04:46 (czas lokalny; wpisy kontroli w UTC 03:40–03:45).

Stan przed biegiem: brak procesu MediaStation, brak zadań `MediaStation*`, brak `%LOCALAPPDATA%\Programs\MediaStation`, 7 plików `config\` z hashami SHA256 zapisanymi. Stan po obu biegach: bez zmian (te same hashe, brak zadania, brak procesu, brak `Programs\MediaStation`).

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Kroki 1–12 kontroli (pakiet i drugi pakiet, instalacja, K, W, U, I, R, A, F, ostrzeżenia, Netflix) z gotowością i nową regułą sekwencji | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1 -Netflix` (exit 1) | pass | `steps.jsonl` w `%LOCALAPPDATA%\MediaStation\logs\supervise-evidence-20261126034055`; kroki 1–12 `pass`; K: 3 restarty, okno na wierzchu należy do dziecka |
| Krok 13, bieg H: handoff na żywo | to samo | **fail** | niżej |
| Krok 14, bieg H2 (Netflix po handoffie, kopia profilu, własny kafelek) | to samo | pass | `run H2: --apply-version ... exited 0`, `14 ... pass` |
| Krok 15, cleanup | to samo | pass | zadanie testowe usunięte |
| Regresja startu pod supervisorem z gotowością | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1` (exit 0) | pass | `VERDICT PASS`, kroki 1–7 `pass`; `install-evidence-20261126034449` |

Krok 13 (H), co zaszło na żywo: stary supervisor 11856 z dzieckiem 20244; negatywne `--apply-version` z brakującym folderem → exit 16 (zgodnie z AC); `--apply-version` z folderem N+1 → exit 0; stary supervisor zakończony o 03:43:47; próbki co 250 ms (`samples-H.jsonl`) pokazują cały czas `PAlive: true`, `Children: 1`, `NewSupervisors: 1`, a nowy supervisor 18116 z dzieckiem 14948 żył do końca biegu. Czyli ścieżka żywa działa: przepięcie zadania przez COM (`Schedule.Service` przez `dynamic`), start nowego supervisora, przeżycie po końcu instancji zadania (ryzyko 2 planu nie wystąpiło), adopcja stand-ina i kolejność wpisów stop/start (ryzyko 3) nie dały żadnego problemu w ocenie.

Jedyny problem biegu: `the new supervisor is a child of the old one` (`steps.jsonl`, krok 13 `fail`; werdykt `VERDICT FAIL (1 problems)`).
- Oczekiwane: werdykt `VERDICT PASS` i krok 13 `pass`.
- Zaobserwowane: reguła `tools/check-supervise.ps1` l. 2092 (`ParentProcessId` nowego supervisora = pid starego supervisora) zadziałała.
- Prawdopodobna przyczyna (przypuszczenie): nowy supervisor jest startowany zwykłym `Process.Start` przez stary (`SupervisorHandoffPlatform.StartSupervisor`), więc jego `ParentProcessId` w WMI to pid starego, który już nie żyje, a to, że przeżył, dowodzą próbki. Reguła kontroli sprawdza więc relację rodzica, a nie to, co ma dowodzić (niezależność od instancji zadania). Do rozstrzygnięcia przez etap dev: usunąć regułę albo zastąpić ją sprawdzeniem, że stary proces nie żyje, albo zmienić start (np. `CREATE_BREAKAWAY_FROM_JOB`, jeśli intencją jest brak powiązania rodzica). Nie rozstrzygałem tego w E2E.

Gałęzie, które nie zaszły na żywo (tylko testy, jak w planie): `--apply-version` z exe bez `install.json`, brak odbiorcy żądania, `applyVersionRequestInvalid`, brakujący lub zły plik handoffu, brak `taskName`, `taskRepointFailed`, `startFailed` z cofnięciem przepięcia, `readySignalFailed`, `ApplyUpdate` z `UpdateStaged` (14). Do zbiorczego odbioru na UM760: handoff na prawdziwej instalacji `%LOCALAPPDATA%\Programs\MediaStation`, adopcja zalogowanego Netflixa użytkownika i prawdziwego Moonlighta po handoffie, start N+1 po restarcie Windows.

E2E verdict: fail

### Attempt 2

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series). HEAD: `af27aa7ff37e312cede2f57bbd763ace03b9c761` (po dev #2: reguła `Get-NewSupervisorProblems` zamiast reguły rodzica). Czas: 2026-11-26, 04:51–04:56 (czas lokalny; wpisy kontroli w UTC 03:51–03:56).

Stan przed biegiem: brak procesu MediaStation, brak zadań `MediaStation*`, brak `%LOCALAPPDATA%\Programs\MediaStation`, 7 plików `config\` z hashami SHA256 zapisanymi, `profiles` + `staging` użytkownika: 16422 elementów. Stan po obu biegach: bez zmian (te same hashe, 0 różnic; brak zadania i procesu; brak `Programs\MediaStation`; 16422 elementów).

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Kroki 1–15 kontroli, w tym bieg H (13) i H2 (14, Netflix) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1 -Netflix` (exit 0) | pass | `VERDICT PASS`; `supervise-evidence-20261126035141\steps.jsonl`: kroki 1–15 `pass` (Moonlight i restart Windows: `notApplicable`, zbiorczy odbiór); 13 `pass`, 14 `pass` |
| Krok 13 (H): handoff na żywo | to samo | pass | stary supervisor 9804 z dzieckiem 17268; `--apply-version` z brakującym folderem: exit 16; z folderem N+1: exit 0; stary supervisor zakończony; nowy supervisor 18528 z dzieckiem 15468; `samples-H.jsonl` do końca: `PAlive: true`, `Children: 1`, `OldAlive: false`, `NewSupervisors: 1` |
| Krok 14 (H2): Netflix po handoffie (kopia profilu, własny kafelek) | to samo | pass | `run H2: --apply-version ... exited 0`, `14 ... pass` |
| Regresja startu pod supervisorem z gotowością | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1` (exit 0) | pass | `VERDICT PASS`, kroki 1–7 `pass`; `install-evidence-20261126035525` |
| Stan maszyny po biegach | porównanie z zapisem sprzed | pass | brak zadań `MediaStation*`, brak procesu, hashe `config\` bez zmian, brak `Programs\MediaStation`, `profiles`/`staging` użytkownika bez przyrostu |

Poprawka dev #2 potwierdzona na żywo: reguła rodzica nie występuje, krok 13 `pass` z `problems: []`. Ryzyka planu 1–3 (COM `Schedule.Service` przez `dynamic`, przeżycie nowego supervisora po końcu instancji zadania, kolejność wpisów stop/start) nie dały problemu; wpis `deferred` o jobie zadania rozstrzygnięty (nowy supervisor przeżył bez `CREATE_BREAKAWAY_FROM_JOB`).

Gałęzie, które nie zaszły na żywo (tylko testy, jak w planie): `--apply-version` z exe bez `install.json`, brak odbiorcy żądania, `applyVersionRequestInvalid`, brakujący lub zły plik handoffu, brak `taskName`, `taskRepointFailed`, `startFailed` z cofnięciem przepięcia, `readySignalFailed`, `ApplyUpdate` z `UpdateStaged` (14). Do zbiorczego odbioru na UM760: handoff na prawdziwej instalacji `%LOCALAPPDATA%\Programs\MediaStation` z zadaniem `MediaStation`, adopcja zalogowanego Netflixa użytkownika i prawdziwego Moonlighta po handoffie, start N+1 po restarcie Windows.

E2E verdict: pass
