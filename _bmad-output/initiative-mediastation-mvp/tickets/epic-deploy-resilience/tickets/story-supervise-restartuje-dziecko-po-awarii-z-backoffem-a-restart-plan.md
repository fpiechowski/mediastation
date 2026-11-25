---
title: '--supervise restartuje dziecko po awarii z backoffem, a restart wraca na ekran główny z adopcją żywych aplikacji'
type: 'feature'
ticket: 2
created: '2026-11-25'
status: 'built'
baseline_revision: '14218eb66472de4ad76b3d1f45ce5c0d8fd46135'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: [oversized]
deferred: []
---

<intent-contract>

## Intent

**Problem:** Supervisor z 11.1 kończy się razem z dzieckiem, więc zabicie albo crash MediaStation zostawia pulpit (Done when 2 epiki, CAP-12). Brakuje też nadpisania data rootu z `install.json` (AD-17), przez co kontrola instalacji pisze do logu użytkownika, a dwa odroczone wpisy epiki (`mutexUnavailable` bez testu, modalny `MessageBox` przy awarii WebView2) blokują pracę bezobsługową.

**Approach:** Czysta polityka `SupervisorBackoff` i klasyfikacja kodów w Core, pętla restartu w `SupervisorRun`; data root rozstrzygany w Core z `..\install.json` przed pierwszym wpisem logu, z nowym kodem `InstallInvalid`; dziecko pod supervisorem (zmienna środowiskowa z pid supervisora) kończy awarię shella kodem bez okna; `install.ps1 -DataRoot` pisze `install.json`; `check-install.ps1` przechodzi na izolowany data root, a nowa `check-supervise.ps1` dowodzi restartu, backoffu i adopcji na żywo.

## Boundaries & Constraints

**Always:**
- Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowana 2026-11-25 w etapie plan; każdy etap identyfikuje ją ponownie komendą z AGENTS.md i zapisuje w planie.
- Bez restartu (koniec zamierzony): `Ok` 0, `InvalidArguments` 2, `AlreadyRunning` 3, `ConfigInvalid` 6, `InstallInvalid` 10. Każdy inny kod (m.in. -1 po `Stop-Process -Force`, 1, `ShellStartFailed` 5, 7, 8, `-532462766` = `0xE0434352`) to awaria → restart z backoffem. Wyjątek startu dziecka też jest awarią (ponowienie z backoffem).
- `SupervisorBackoff` (Core, `TimeProvider`): stałe `InitialDelay` 1 s, `MaxDelay` 30 s, `StableAfter` 60 s; opóźnienie próby n = min(1 s × 2^(n−1), 30 s) bez przepełnienia; dziecko, które żyło ≥ `StableAfter`, zeruje licznik (następna awaria to próba 1). Czekanie supervisora: `Task.Delay(delay, time, ct)`.
- Log supervisora: start dziecka `superviseChildStarted {pid}` (info); zamierzony koniec `superviseChildExited {pid, exitCode}` (info) i ten kod jest kodem procesu; awaria `supervisorChildExited {pid, exitCode, restartInMs, attempt}` na `warn`; wyjątek startu `superviseChildStartFailed` (error, z wyjątkiem) z `{exePath, restartInMs, attempt}`. Następne dziecko startuje dopiero po zakończeniu poprzedniego (nigdy dwa naraz).
- Data root (AD-17): jedna czysta funkcja w Core zna nazwę `MediaStation` pod `LocalApplicationData` (folder podaje App). Core nie używa `System.IO.Path` (BannedSymbols): łączy `\` i ocenia ścieżkę regexem `FullyQualifiedWindowsPath` z `ConfigValidation` (wydzielonym do wspólnego miejsca). App czyta `Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "install.json"))` przed `new JsonLinesLog(`; supervisor i dziecko idą tą samą ścieżką `CompositionRoot.Start`.
- `InstallInvalid = 10` na końcu `ExitCode`: proces kończy się `app.Shutdown(10)` bez żadnego wpisu logu (także bez `start`/`stop`), bez mutexu, bez domyślnego data rootu.
- Dziecko wie, że jest pod supervisorem, ze zmiennej `MEDIASTATION_SUPERVISOR_PID` (dodatnia liczba całkowita), którą supervisor ustawia w `ProcessStartInfo.Environment`; argumentów dziecko dalej nie dostaje. Pod supervisorem błąd startu shella: wpis `webView2StartFailed` (error) i `Shutdown(5)` bez `MessageBox`; bez supervisora jak dziś (wpis, okno, kod 5).
- Mutex zostaje `Local\MediaStation.SingleInstance` (AD-2).
- Bezpieczeństwo maszyny (kontrole i każdy etap): nigdy nie instalować do `%LOCALAPPDATA%\Programs\MediaStation`; zadania: tylko własne `MediaStation-Check-<unikat>` (inne nieczytane, niezmieniane); zamykać i zabijać tylko procesy z exe pod katalogiem kontroli, przeglądarki z `--user-data-dir` pod nim i ich potomków; nie pisać w `config\`, `profiles\` ani `data\` użytkownika (hash `config\` przed i po; profil Netflixa tylko czytany przez robocopy); żaden `appId`, `cdpPort` ani profil kontroli nie pokrywa się z `apps.json` użytkownika (dziś `netflix` 9224, `chrome-test` 9223, `moonlight-pc`).
- Kod, komentarze, wyjście skryptów po angielsku; plan po polsku. Skrypty w Windows PowerShell 5.1 i pwsh 7.

**Never:** sygnał gotowości (named event), handoff, `--rollback-to`, `ApplyUpdate` (11.11); rollback po 3 startach i sprzątanie wersji (11.12); limit liczby restartów; walidacja `taskName` w `install.json` (czyta go dopiero 11.11); flaga `--data-root` ani zmienna środowiskowa jako źródło data rootu (AD-17 odrzuca); mutex per data root; DW-308 (adopcja Moonlighta bez linii `stream`); prawdziwy Moonlight; restart Windows; odtwarzanie na Netfliksie (żadnego `/watch`, wyboru profilu ani klików w stronę).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Brak `install.json` | plik i katalog o tej nazwie nie istnieją (build z `bin/`, publish) | data root `<LocalApplicationData>\MediaStation` | — |
| `dataRoot` | `{"schemaVersion":1,"dataRoot":"C:\\x\\data","taskName":"T"}` | data root `C:\x\data`; config, ikony, `data\`, `profiles\`, `logs\`, `webview2\` pod nim | — |
| Pole nieznane | `{"schemaVersion":1,"future":true}` | domyślny data root | pole pominięte |
| Brak `taskName` | `{"schemaVersion":1}` | domyślny data root | nie walidowany w 11.2 |
| Plik niepoprawny | zły JSON; korzeń nie-obiekt; brak `schemaVersion`; `schemaVersion` 2, `"1"`, `1.5`; `dataRoot` `""`, `"  "`, `null`, liczba, `"data"`, `"\\data"`, `"C:data"`; plik nieczytelny (blokada, katalog `install.json`) | `InstallInvalid` (10) | bez logu i bez domyślnego data rootu |
| Klasyfikacja | kod dziecka 0 / 2 / 3 / 6 / 10 | brak restartu; `superviseChildExited`; supervisor kończy się tym kodem | — |
| Awaria | kod -1 / 1 / 5 / 7 / 8 / 9 / `-532462766` | `supervisorChildExited` (warn), czekanie `restartInMs`, nowe dziecko | — |
| Backoff | kolejne awarie dzieci żyjących < 60 s | `attempt` 1..n, `restartInMs` 1000, 2000, 4000, 8000, 16000, 30000, 30000… | bez przepełnienia przy 100 awariach |
| Zerowanie | dziecko żyło 60 s (≥ próg) / 59,999 s | następna awaria: próba 1, 1000 ms / próba n+1 | — |
| Start pada | launcher rzuca (`Win32Exception`, brak pliku) | `superviseChildStartFailed` z `restartInMs`/`attempt` (czas życia 0), ponowienie | bez kodu 9 z biegu |
| `SingleInstance` | wolny / trzymany przez inny wątek / porzucony / nazwa zajęta obiektem innego typu (event) | `true` / `false` bez wpisu / `true` + `warn mutexAbandoned` / `false` + `error mutexUnavailable` | — |
| Shell pada | wyjątek w `ShellWindow.OnLoaded`, `MEDIASTATION_SUPERVISOR_PID` ustawione / brak / `"abc"` / `"0"` | wpis `webView2StartFailed`, kod 5; okno tylko bez supervisora (brak, `abc`, `0`) | — |
| Instalacja z `-DataRoot` | `-DataRoot .\d` (względny) | rozwiązany względem lokalizacji PowerShell; `<root>\install.json` z bezwzględnym `dataRoot`; katalogi w nim | zła paczka: exit 1, nic nie zapisane (także `DataRoot`) |
| Instalacja bez `-DataRoot` | ponowna instalacja tej samej wersji | `install.json` przepisany bez `dataRoot` (naprawa), katalogi w domyślnym data root | zapis przez plik tymczasowy i `Move-Item -Force` |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Supervise/SupervisorRun.cs` -- dziś jeden start, czekanie, kod; porty `IChildLauncher.Start(exePath, workingDirectory)` (bez argumentów, zostaje) i `IChildProcess`; `Src = "supervise"`. Tu dochodzi pętla, `TimeProvider` i polityka.
- `src/MediaStation.App/Supervise/SuperviseMode.cs` -- `Start(app, log)` na puli wątków, `CreateStartInfo(exePath, workingDirectory)` (pure, linkowany do `tests/MediaStation.App.Tests`), `ProcessChildLauncher`, `ProcessChild`; tu `TimeProvider.System` i pid supervisora (`Environment.ProcessId`) do `CreateStartInfo`.
- `src/MediaStation.Core/Cli/ExitCode.cs` -- słownik kodów; `9` (`SuperviseChildStartFailed`) zostaje w enumie z poprawionym opisem; nowy `InstallInvalid = 10`; przypięte w `tests/MediaStation.Core.Tests/ExitCodeTests.cs`.
- `src/MediaStation.App/CompositionRoot.cs:49-73` -- statyczne `DataRoot`, `ConfigDir`, `IconsDir`, `LogsDir`, `WebView2UserDataDir` liczone przy ładowaniu typu z `GetFolderPath` (jedyne miejsce w `src/` znające ścieżkę danych); użycia tylko w tym pliku (l. 72, 131, 146, 256, 463 `profiles`). `Start` tworzy log w pierwszej linii. Gałąź `StartDecision.Supervise` l. 91-97.
- `src/MediaStation.App/Shell/ShellWindow.xaml.cs:67-73` -- catch w `OnLoaded`: `webView2StartFailed`, `MessageBox.Show`, `Shutdown(ShellStartFailed)`; `Directory.CreateDirectory(_userDataDir)` (l. 38) rzuca, gdy `webview2` jest plikiem: wyzwalacz kontroli na żywo.
- `src/MediaStation.App/SingleInstance.cs` -- `TryAcquire(log)` ze stałą nazwą; `IsUnavailable` (Unauthorized, `WaitHandleCannotBeOpenedException`, IOException). Nazwa zajęta przez `EventWaitHandle` daje `WaitHandleCannotBeOpenedException` w `new Mutex`.
- `src/MediaStation.Core/Config/ConfigValidation.cs:222-223` -- prywatny regex `FullyQualifiedWindowsPath` (`C:\`, `C:/`, UNC) do współdzielenia.
- `src/MediaStation.App/Hosts/Native/NativeAppHost.cs:230-283` -- `ProbeExisting` adoptuje proces o tej samej pełnej ścieżce `exe` (korzeń drzewa) z oknem z drzewa; wpis `appWindowAttached {appId, hwnd, rootPid, adopted}`. Pakietowy Notatnik Windows 11 ma obraz w WindowsApps, więc nie da się go adoptować (`tools/check-native-tracer.ps1:34-35`).
- `tools/sdl-app-standin/` -- okno klasy `SDL_app` na cały ekran główny, `args: []` daje okno, `WM_CLOSE` kończy; zapisuje `standin-events.jsonl` obok exe; budowany `dotnet build <csproj> -c Release -o <dir>` (`tools/check-moonlight-host.ps1:942`); `bin/`, `obj/` ignorowane.
- `tools/install.ps1` -- walidacja paczki przed zapisem, rozpakowanie `.partial` + `Directory.Move`, katalogi data rootu (dziś stałe `%LOCALAPPDATA%\MediaStation`), zadanie; help mówi „no install.json, no data root parameter” (do zmiany).
- `tools/check-install.ps1` -- kroki 0-7; czyta log użytkownika (`$LogsDir`, `Get-SupervisorPidSince`, `Get-RunEntries`); funkcje do przeniesienia do modułu: `Test-PathUnder`, `Get-PreflightReason`, `Get-FolderHash` (pusty katalog = `absent`), `Invoke-ToolScript`; `Get-CheckProcesses` filtruje tylko `MediaStation.exe`; `Get-SupervisedRunProblems` + fixture `tools/fixtures/check-install.fixture.jsonl`.
- `tools/MediaStation.Checks.psm1` -- `Set-CheckContext -LogsDir`, `Get-RunEntries [-LogsDir] [-ThroughOtherStarts]` (wpisy logu nie mają pid poza `start`; run kończy się na `start` innego pid), `Send-ShellTileKey`, `Send-AppMenuKey`, `Stop-Profile`, `Wait-For`, `Add-Jsonl`, `Wait-ForegroundLock`; `Export-ModuleMember` z jawną listą.
- `tools/check-checks-module.ps1:72` -- `$moved` (lista nazw modułu; żaden inny `tools/*.ps1` nie może ich definiować, moduł eksportuje dokładnie `Set-CheckContext` + `$moved`); reguła stop-funkcji i `Wait-ForegroundLock` sprawdzana AST.
- `tools/check-netflix-playback.ps1:72,165-171` -- wzór kopii profilu: robocopy `/E /XJ /R:1 /W:1 ... /XD <cache dirs> /XF lockfile Singleton*`, kod ≥ 8 = błąd.
- `tools/samples/config/{apps.json,input.json,settings.json}` -- wymagane trzy pliki configu (`ConfigPreflight.RequiredFiles`); kontrole kopiują `input.json` i `settings.json` stąd.
- `tests/MediaStation.Core.Tests/{SupervisorRunTests,SuperviseModeSourceTests,CompositionRootStartupOrderTests,ExitCodeTests}.cs`, `RecordingLog.cs`; `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj` (linkuje źródła App, ma `FakeTimeProvider` i `RecordingLog`), `SuperviseStartInfoTests.cs`.
- Stan UM760 przy planie: brak procesu `MediaStation`, brak zadania z `MediaStation` w nazwie, brak `%LOCALAPPDATA%\Programs\MediaStation`; wolne numery DW od DW-321.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Config/WindowsPaths.cs` (nowy) i `ConfigValidation.cs` -- `internal static bool IsFullyQualified(string)` z dzisiejszym regexem; `ConfigValidation` go używa -- jedna reguła ścieżki bez `System.IO.Path`.
- [x] `src/MediaStation.Core/Install/DataRootResolution.cs` (nowy) -- `InstallFile` (`Missing` | `Unreadable(reason)` | `Text(json)`), wynik `DataRootResolution.Resolved(string DataRoot)` | `Invalid(string Reason)`, `Resolve(InstallFile, string localApplicationData)` wg macierzy; `DefaultFolderName = "MediaStation"` -- AD-17, jedyne miejsce znające nazwę.
- [x] `src/MediaStation.Core/Cli/ExitCode.cs` -- `InstallInvalid = 10` (opis: niepoprawny `install.json`, bez logu, supervisor nie restartuje, naprawa = `install.ps1`); opis `9`: od 11.2 bieg go nie zwraca (start ponawiany z backoffem), wartość zarezerwowana -- jeden słownik.
- [x] `src/MediaStation.Core/Supervise/SupervisorBackoff.cs` (nowy) -- stałe z Always; `RecordStart()` (znacznik z `TimeProvider.GetTimestamp`), `Next()` po awarii → `(TimeSpan Delay, int Attempt)` z zerowaniem po `StableAfter`; `static bool ShouldRestart(int exitCode)` wg klasyfikacji -- czysta polityka.
- [x] `src/MediaStation.Core/Supervise/SupervisedChild.cs` (nowy) -- `EnvironmentVariable = "MEDIASTATION_SUPERVISOR_PID"`, `static bool IsSupervised(string? value)` (dodatnia liczba całkowita, invariant) -- znacznik dziecka w Core, odczyt zmiennej w App.
- [x] `src/MediaStation.Core/Supervise/SupervisorRun.cs` -- `RunAsync(launcher, log, time, exePath, workingDirectory, ct)`: pętla wg Always (start → `superviseChildStarted` → czekanie → `ShouldRestart` ? `supervisorChildExited` + delay : `superviseChildExited` + return); wyjątek startu → wpis i backoff; doc-komentarz klasy bez „No restart” -- AD-2.
- [x] `src/MediaStation.App/Supervise/SuperviseMode.cs` -- `CreateStartInfo(exePath, workingDirectory, supervisorPid)` ustawia `Environment[SupervisedChild.EnvironmentVariable]`; `Start` przekazuje `TimeProvider.System` i `Environment.ProcessId`; plik dalej bez `SingleInstance`, `LoadConfig`, `ConfigDir`, `WebView2`, `ShellWindow`.
- [x] `src/MediaStation.App/Config/InstallFileReader.cs` (nowy) i `src/MediaStation.App/DataPaths.cs` (nowy) -- reader: plik obok katalogu wersji → `InstallFile` (katalog o tej nazwie i błąd I/O → `Unreadable`); `DataPaths(root)` z `Config`, `Icons`, `Logs`, `Profiles`, `WebView2` (`Path.Combine`) -- I/O tylko w App.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- pierwsze kroki `Start`: reader → `Resolve(…, GetFolderPath(LocalApplicationData))`; `Invalid` → `app.Shutdown((int)ExitCode.InstallInvalid)` i `return` przed logiem i `AttachLifecycleLogging`; `Resolved` → `_paths`; statyczne ścieżki czytają `_paths` (zamiast inicjalizatorów); `CreateWebHost` bierze `Profiles`; `ShellWindow` dostaje `supervised: SupervisedChild.IsSupervised(Environment.GetEnvironmentVariable(...))` -- jedno miejsce startu.
- [x] `src/MediaStation.App/Shell/ShellStartFailure.cs` (nowy) i `ShellWindow.xaml.cs` -- `Report(ILog, Exception, bool supervised, Action<string> showDialog, Action<int> shutdown)`: wpis `webView2StartFailed` (error, `data.supervised`), okno tylko bez supervisora, potem `shutdown(5)`; `ShellWindow` przyjmuje `supervised` i woła helper z `MessageBox.Show` -- testowalne bez WPF (R7/N8).
- [x] `src/MediaStation.App/SingleInstance.cs` -- `internal static bool TryAcquire(ILog log, string mutexName, out Mutex? held)` z całą dzisiejszą logiką; publiczne `TryAcquire(log)` woła je ze stałą nazwą i zapisuje `held` w `_mutex`, a test zwalnia i zamyka `held` sam; zachowanie bez zmian (R4/N3).
- [x] `tests/MediaStation.Core.Tests/` -- `DataRootResolutionTests.cs` (wszystkie wiersze macierzy data rootu), `SupervisorBackoffTests.cs` (`FakeTimeProvider`: sekwencja do sufitu, 100 awarii bez przepełnienia, granica 60 s i 59,999 s, start-fail = czas 0, `ShouldRestart` dla każdego kodu macierzy), `SupervisedChildTests.cs`, `SupervisorRunTests.cs` (fake launcher z kolejką kodów i `FakeTimeProvider`: trzy awarie potem 0 → trzy `supervisorChildExited` z 1000/2000/4000 i `attempt` 1-3, nowy start dopiero po `Advance` o `restartInMs`; 3, 6, 10 → bez restartu, kod przekazany; wyjątek startu → wpis z `restartInMs` i kolejna próba; dispose każdego dziecka), `ExitCodeTests.cs` (`("InstallInvalid", 10)`), `CompositionRootStartupOrderTests.cs` (odczyt i `Resolve` przed `new JsonLinesLog(`, `ExitCode.InstallInvalid` przed `new JsonLinesLog(`, brak `GetFolderPath` poza tym odczytem), `SuperviseModeSourceTests.cs` (bez zmian zakresu) -- macierz w testach.
- [x] `tests/MediaStation.App.Tests/` -- linki `SingleInstance.cs`, `Shell/ShellStartFailure.cs`, `Config/InstallFileReader.cs` w csproj; `SingleInstanceTests.cs` (unikalna nazwa `Local\MediaStation.Test.<guid>`: wolny → `true`; drugi właściciel na innym wątku → `false` bez wpisu; event o tej nazwie → `false` + `mutexUnavailable` error; porzucony przez zakończony wątek → `true` + `mutexAbandoned`), `ShellStartFailureTests.cs` (supervised → 0 wywołań okna, wpis przed `shutdown(5)`; bez → okno raz, potem 5), `InstallFileReaderTests.cs` (brak, plik, katalog, plik zablokowany `FileShare.None` → `Unreadable`), `SuperviseStartInfoTests.cs` (bez argumentów, zmienna = pid) -- ścieżki App-only z R4.
- [x] `tools/install.ps1` -- `-DataRoot` (rozwiązany jak `-InstallRoot`); kolejność: walidacja → rozpakowanie → katalogi w data root (`-DataRoot` albo domyślny) → `<InstallRoot>\install.json` (`schemaVersion` 1, `dataRoot` tylko przy `-DataRoot`, `taskName`; UTF-8 bez BOM, `ConvertTo-Json`, plik `.tmp` + `Move-Item -Force`; błąd → exit 1 przed zadaniem) → zadanie; help zaktualizowany -- AD-17 (a).
- [x] `tools/MediaStation.Checks.psm1` i `tools/check-checks-module.ps1` -- przenieść z `check-install.ps1`: `Test-PathUnder`, `Get-PreflightReason`, `Get-FolderHash`, `Invoke-ToolScript`; nowe: `Get-ProcessesUnder -Folder` (exe pod katalogiem albo `--user-data-dir` pod nim, plus potomkowie), `Stop-ProcessesUnder -Folder` (`taskkill /T /F` tylko na nich), `Write-CheckConfig -DataRoot -Apps` (`config\apps.json` z podanych kafelków, `input.json` i `settings.json` z `tools/samples/config`, UTF-8 bez BOM), `Get-InstallJsonProblems -Path -DataRoot -TaskName`, `Get-UserLogStartProblems -LogsDir -Since -Pids` (wpis `start` z którymkolwiek pid od znacznika), `Copy-NetflixProfile -Source -Destination` (robocopy jak w Code Map); dopisać do eksportu i `$moved` -- wspólne helpery zamiast kopii.
- [x] `tools/check-install.ps1` -- wg Design Notes „Zmiany check-install”; help i werdykt -- AD-17 (c).
- [x] `tools/check-supervise.ps1` (nowy) -- wg Design Notes „Kontrola check-supervise”; `-SelfTest`, `-Netflix`, `-LockWaitMinutes` 30, `-EvidenceDir`; help z listą kroków, kodami wyjścia i gałęziami, które na żywo nie zachodzą.
- [x] `tools/fixtures/check-supervise.fixture.jsonl` (nowy) -- zapisany poprawny bieg: S z trzema `supervisorChildExited` (1000/2000/4000, -1), C1-C4 z `start`, `snapshotPublished`, C2-C4 z `appWindowAttached {adopted: true}` o tym samym `hwnd`/`rootPid` co C1 `{adopted: false}`, `mutexAbandoned`, zamknięcie 0; bieg W (dwa `webView2StartFailed` + exit 5, potem dziecko z `snapshotPublished`); bieg U (`mutexUnavailable`, `instanceRejected`, exit 3, bez restartu); bez danych użytkownika.

**Acceptance Criteria:**
- Given czyste drzewo na bieżącej maszynie, when `dotnet test MediaStation.slnx`, then 0 błędów, a wśród zielonych są testy z Tasks (data root, backoff, klasyfikacja, `SupervisorRun`, `SingleInstance` z `mutexUnavailable`, `ShellStartFailure`, `InstallInvalid` bez restartu).
- Given `check-install.ps1 -SelfTest` i `check-supervise.ps1 -SelfTest` w Windows PowerShell 5.1 i pwsh 7, when biegną bez aplikacji i zadań, then każdy przypadek PASS, exit 0, a `check-checks-module.ps1` i `check-run-entries.ps1` kończą się 0 w obu edycjach.
- Given brak działającej MediaStation i wolny mutex, when `check-install.ps1` biegnie na żywo, then `VERDICT PASS` (exit 0): `install.json` z `dataRoot` = `<tmp>\data`, katalogi w `<tmp>\data`, wpis `start` dziecka w `<tmp>\data\logs`, w `%LOCALAPPDATA%\MediaStation\logs` od startu kontroli brak wpisu `start` z pid jej procesów, hash `config\` użytkownika ten sam, brak zadania `MediaStation-Check-*` i procesu pod `$tmp` po biegu.
- Given to samo, when `check-supervise.ps1 -Netflix` biegnie na żywo, then `VERDICT PASS` (exit 0) z krokami z Design Notes: trzy `supervisorChildExited` z `attempt` 1-3 i rosnącym `restartInMs`, po każdym restarcie `snapshotPublished` nowego dziecka i `appWindowAttached {adopted: true}` kafelka stand-inu z tym samym `hwnd` i `rootPid`, nigdy dwa żywe dzieci naraz, zamknięcie okna daje 0 bez restartu; bieg W bez okna dialogowego; bieg U i bieg I bez restartu; te same asercje izolacji co `check-install`; krok Netflix `pass` albo `notApplicable` z powodem w werdykcie.
- Given działająca MediaStation spoza katalogu kontroli albo zajęty mutex, when którakolwiek z dwóch kontroli startuje, then `VERDICT could not run: <powód>` (exit 2) przed pakowaniem i nic nie zostaje zatrzymane.

## Implementation Notes

Etap dev (`bmad-build-auto`, route `full`), 2026-11-25. Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). Bazowa rewizja `14218eb` (HEAD gałęzi `0cbe55b` dokłada tylko plan).

Zrobione, zgodnie z Tasks:
- Core: `Config/WindowsPaths.cs` (jedna reguła ścieżki, `ConfigValidation` z niej korzysta), `Install/DataRootResolution.cs` (`InstallFile`, `Resolved`/`Invalid`, `DefaultFolderName`), `Supervise/SupervisorBackoff.cs`, `Supervise/SupervisedChild.cs`, pętla restartu w `Supervise/SupervisorRun.cs` (dodany parametr `TimeProvider`), `ExitCode.InstallInvalid = 10` i nowy opis `9`.
- App: `Config/InstallFileReader.cs`, `DataPaths.cs`, `Shell/ShellStartFailure.cs`, `SingleInstance.TryAcquire(log, name, out held)`, `SuperviseMode` (zmienna `MEDIASTATION_SUPERVISOR_PID`, `TimeProvider.System`), `CompositionRoot.Start` rozstrzyga data root przed `new JsonLinesLog(` i kończy `Shutdown(10)` bez logu, `ShellWindow` dostaje `supervised`.
- Testy: Core (`DataRootResolutionTests`, `SupervisorBackoffTests`, `SupervisedChildTests`, `SupervisorRunTests`, `ExitCodeTests`, `CompositionRootStartupOrderTests`) i App (`SingleInstanceTests`, `ShellStartFailureTests`, `InstallFileReaderTests`, `SuperviseStartInfoTests`).
- Skrypty: `install.ps1 -DataRoot` i `install.json`; moduł `MediaStation.Checks.psm1` z przeniesionymi i nowymi pomocnikami; `check-install.ps1` na izolowanym data roocie; nowy `check-supervise.ps1` z `-SelfTest`, `-Netflix` i fixture `tools/fixtures/check-supervise.fixture.jsonl`.

Decyzje i odstępstwa (2026-11-25 (auto), etap dev):
- `Test-PathUnder` z planu trafia do modułu jako `Test-PathUnderFolder`: `tools/pause-measure.ps1` ma własną funkcję `Test-PathUnder -Root` o innym podpisie, a reguła „single-source” `check-checks-module.ps1` zabrania innym skryptom definiować nazwę z modułu.
- Do modułu przeszło więcej niż w planie, bo obie kontrole potrzebują tego samego (zamiast kopii): `ConvertTo-UtcOffset`, `ConvertTo-Entries`, `Get-ParentageProblems`, `Get-TaskFacts`, `Get-TaskProblems`, `Get-SupervisorPidSince`, `Get-MediaStationProcessesUnder`, `Find-SupervisorPair`, `Get-StartPids`. Wszystkie są na liście `$moved` w `check-checks-module.ps1`.
- `mutexAbandoned` nie jest wymagany na żywo: zabity proces zamyka uchwyty, więc mutex może zniknąć zamiast zostać porzuconym. Wpis jest tylko na liście dozwolonych `warn` i w fixture jako wariant.
- Trzy biegi (K, W, U) dzielą jeden log `<tmp>\data\logs`, więc kontrola dzieli go na biegi po wpisie `start` z `--supervise` (`Split-SupervisorRuns`), a dziecko od jego `start` do następnego; pierwszy `stop` dziecka jest jego, następny supervisora.
- `Get-RunEntries -ThroughOtherStarts` nie nadaje się do biegu K: zabite dzieci nie mają `stop`, więc bieg nie kończy się na własnym `stop` supervisora.
- Weryfikacja `install.ps1` na sztucznym zipie (Windows PowerShell 5.1 i pwsh 7): `install.json` z `dataRoot` bezwzględnym, katalogi w nim, ponowna instalacja bez `-DataRoot` przepisuje plik bez `dataRoot`, brak `.tmp`; własne zadanie testowe zdjęte. Przy tym jedno próbne wywołanie z względnym `-DataRoot` (w górę od `tools\`) rozwiązało się do `C:\Users`; tworzenie katalogów nie powiodło się (brak uprawnień, exit 1) i nic nie powstało (sprawdzone). To był błąd próby, nie skryptu, i nie wraca do kontroli (podają ścieżki bezwzględne).

Wyniki weryfikacji (szczegóły w `## Auto Run Result`): `dotnet test MediaStation.slnx` 4358 zaliczone, 0 błędów, 1 pominięty (opt-in DW-301); `-SelfTest` obu kontroli exit 0 w obu edycjach; `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 w obu edycjach. Kontrole na żywo należą do etapu E2E.

Dev #2 (2026-11-25, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series) — poprawka po porażce E2E (podejście 1, krok 8 `check-supervise.ps1 -Netflix`):
- Przyczyna: asercja kroku 8 szukała `appWindowAttached {adopted: true}` (wpis hosta natywnego), a host przeglądarkowy loguje adopcję jako `appAdopted {appId, rootPid, hwnd, class}` (`BrowserHost.Probe.cs:130-136`) i kończy sondę wpisem `probeExisting {appId, outcome}` (l. 150-160). Produkt był poprawny (log E2E: ten sam `hwnd`/`rootPid`, `probeExisting adopted`, `pageSessionReady`, brak `appLaunch`); błąd był w kontroli.
- Poprawka (tylko `tools/check-supervise.ps1` i fixture, kod produktu bez zmian): czysta funkcja `Get-BrowserAdoptionProblems` (używana przez krok 8 i selftest) wymaga `appAdopted` kafelka z `hwnd`/`rootPid` pierwszego dziecka, `probeExisting` z `outcome` `adopted`, `adoptionProbed` kafelka i braku `appLaunch`; wpis natywny `appWindowAttached {adopted: true}` nie jest dowodem adopcji przeglądarki (przypadek selftestu). Krok czeka do 15 s na trzy wpisy sondy przed jednorazowym odczytem. `Get-ChildEntries` bez `-Msg` zwraca wszystkie wpisy dziecka. Bieg K (host natywny) bez zmian: `appWindowAttached {adopted: true}`.
- Fixture: nowy bieg N (dwa dzieci, jedna awaria, kafelek Netflixa, `appAdopted` po restarcie) i 14 przypadków selftestu (`run N fixture`, kształt biegu, brak `appAdopted`, wpis natywny nie wystarcza, inne okno, inny proces, `probeExisting` bez adopcji lub brak, brak `adoptionProbed`, `adoptionProbed` innej aplikacji, `appLaunch`, brak `appWindowAttached` pierwszego dziecka, `appAdopted` bez `hwnd`/`rootPid`, lista ostrzeżeń).
- Weryfikacja: `check-supervise.ps1 -SelfTest` 65 przypadków i `check-install.ps1 -SelfTest` 44 przypadki, exit 0 w Windows PowerShell 5.1 i w pwsh 7; `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 w obu edycjach; `dotnet test MediaStation.slnx` (przed poprawką skryptu, kod produktu nietknięty): 4359 testów, 4358 zaliczone, 0 błędów, 1 pominięty (opt-in DW-301). Kontroli na żywo nie uruchomiono (robi to etap E2E, podejście 2).
- Przegląd: cztery soczewki na delcie poprawki (zakres uzasadniony w `## Review Triage Log`): 18 uwag, 4 poprawione (null `$First`, filtr `appId` w `adoptionProbed`, czekanie na wpisy sondy, brakujące przypadki negatywne), 14 odrzuconych z powodami; `followup_review_recommended: false`.

## Plan Change Log

## Review Triage Log

### 2026-11-25 — Review pass
- verdicts: 28 findings — high 0, medium 1, low 22, false 5, maybe-false 0 (8 patched, 20 rejected, 0 deferred)
- findings:
  - `[low]` `[reject]` Blind: restart loop without a cap or a terminal state (permanent exit 5 retries every 30 s for ever) — the intent excludes it ("limit liczby restartów", the rollback after 3 starts is entry 12); the 30 s ceiling is recorded in Design Notes as a deliberate boundary.
  - `[low]` `[reject]` Blind: a transient lock on install.json becomes exit 10 — it needs another process holding the file at logon; a retry loop is more than a direct correction, and a lock that stays is `InstallInvalid` by the matrix row "plik nieczytelny (blokada)".
  - `[low]` `[reject]` Blind: exit 10 is silent for the operator — the intent says no log entry and no data root to write to; the remedy is in the `ExitCode` doc and the entry's description.
  - `[low]` `[patch]` Blind: `ShouldRestart` hard-codes numbers, so a new `ExitCode` is restarted by default — `ShouldRestart` now names the `ExitCode` members, and `Every_exit_code_has_a_restart_decision` fails when a value has no decision.
  - `[false]` `[reject]` Blind: dataRoot is not normalized (`..`, `/`, trailing separator, bare drive root) — all of them are valid Windows paths that `Path.Combine` and the OS resolve; AD-17 asks only for "not empty, not relative".
  - `[low]` `[patch]` Blind: supervisor tests depend on a real 50 ms sleep before the fake clock moves — `CountingTimeProvider` counts the timers, and `SettleTimer(time, log)` waits until there is one timer per logged failure entry.
  - `[low]` `[reject]` Blind: `superviseChildExited` and `supervisorChildExited` differ by one letter — both names are fixed by the ticket (`supervisorChildExited` for the failure) and by the 11.1 contract; the tests and the scoring match them with `-ceq` and a mutation of each.
  - `[low]` `[patch]` Blind: Polish text in new code of `CompositionRoot.cs` — the comment and the exception message of `Paths` and the changed comment in `ShellWindow` are English now (`_bmad/custom/languages.toml`: code and comments English).
  - `[low]` `[patch]` Blind: the Netflix step leaves a copy of the sign-in data in Temp when the folder cannot be removed — the cleanup adds a REMARK that names the folder; the temporary folder is removed with retries as before.
  - `[false]` `[reject]` Blind: `Get-StartPids` greedy regex can take another `"pid":` — the `start` line has exactly one `pid` field (`version`, `pid`, `args`); it is the pattern `Get-RunEntries` uses.
  - `[low]` `[reject]` Blind: source-text tests are brittle — it is the repo's guard pattern for the composition root (`CompositionRootStartupOrderTests`), which cannot run in a test; the behaviour is covered by run I live.
  - `[low]` `[reject]` Blind: no test of the public `TryAcquire(log)` wrapper and of cancellation during `WaitForExitAsync` — the wrapper is two lines and run U live reaches it; the supervisor never passes a token that is cancelled (`CancellationToken.None`).
  - `[low]` `[reject]` Edge: a transient IOException on install.json — the same as the second Blind finding.
  - `[false]` `[reject]` Edge: a dataRoot that passes the shape but is unusable crashes `FileLogSink` and restarts for ever — `FileLogSink.Append` catches `IOException`, `UnauthorizedAccessException` and `SecurityException` and skips the entry, so the process does not crash; `install.ps1` writes only a path it created.
  - `[low]` `[reject]` Edge: an exception from `WaitForExitAsync`, `Id`, `Dispose` or a log call ends the supervisor — `Process` after `WaitForExitAsync` does not throw for a child this process started; the fix is a try/catch around the loop body, more than a correction.
  - `[false]` `[reject]` Edge: an empty `GetFolderPath(LocalApplicationData)` gives `\MediaStation` — the behaviour of the code before this change (`Path.Combine("", "MediaStation")`), and the interactive user always has the folder.
  - `[false]` `[reject]` Edge: `ShellStartFailure.Report` skips `shutdown` when `log.Error` throws — `ILog` implementations never throw (the contract in `ILog.cs`).
  - `[low]` `[reject]` Edge: any positive integer in the variable marks the child as supervised, also a stale one — the variable is set only by the supervisor; a stale value means "no dialog", never a wrong data root.
  - `[low]` `[reject]` Edge: `Get-ProcessesUnder` could take a process of a reused parent pid for a descendant — needs a pid reuse within one snapshot of the check's own run; the guard needs `CreationDate`, which the artificial process lists of the self-test do not have.
  - `[medium]` `[patch]` Verification gap: `install.ps1` without `-DataRoot` (the install the user will run) is never run by a check, so a `dataRoot: ""` would make the app exit 10 at every logon — step 3 of `check-install.ps1` now installs once without `-DataRoot` under its own `LOCALAPPDATA` and own task and asserts `install.json` and the folders; also checked by hand on a stub zip in both editions.
  - `[low]` `[patch]` Verification gap: the folder names of `DataPaths` (`webview2`, `profiles`, `config\icons`) have no test — `DataPathsTests` is added and `DataPaths.cs` is linked into `MediaStation.App.Tests`.
  - `[low]` `[reject]` Verification gap, other: `The_data_root_is_resolved_before_the_log...` pins source order, not the exit code or the missing entry — `Start` cannot run in a test; run I of `check-supervise.ps1` asserts task result 10, no process and no log growth.
  - `[low]` `[patch]` Verification gap, other: the real 50 ms sleep in `SupervisorRunTests` — fixed with the timer counter (see the sixth row).
  - `[low]` `[reject]` Intent: adoption and the home screen after a restart are proved only by the live check — as the ticket's `verify` says (`check-supervise.ps1`); the code path of a restart is the cold start, unchanged.
  - `[low]` `[reject]` Intent: `mutexUnavailable` is reached by an event of the same name, not by the supervisor/old-child race — the ticket asks for "drugi właściciel mutexu" with a test and a log entry; exit 3 after the old child still holds the mutex is run U live.
  - `[low]` `[patch]` Intent: the wiring `CompositionRoot` → `ShellWindow` (`supervised`) is proved only by run W live — `CompositionRootStartupOrderTests` now pins that the variable name and the parser feed the constructor.
  - `[low]` `[reject]` Intent: `InstallInvalid` before the log is proved by source order and run I — the same as the "other" row of the verification-gap lens.
  - `[low]` `[reject]` Intent: the environment variable is a mechanism chosen by the diff — it is the plan's decision (Design Notes, 2026-11-25 (auto)): the launcher takes no arguments, and AD-17 forbids the variable only as a source of the data root.

### 2026-11-25 — Review pass (dev #2, poprawka kroku 8; diff = zmiana względem HEAD `83fd847`, nie względem `baseline_revision`)
- verdicts: 18 findings — high 0, medium 0, low 13, false 5, maybe-false 0 (4 patched, 14 rejected, 0 deferred)
- Zakres: soczewki widziały tylko deltę poprawki (`tools/check-supervise.ps1`, fixture), bo reszta ticketu przeszła przegląd powyżej, a ten przegląd nie zmienia kodu produktu (decyzja (auto), dev #2).
- findings:
  - `[false]` `[reject]` Blind: pola `appAdopted`/`probeExisting` sprawdzane tylko względem fixture napisanego razem ze skryptem — `BrowserHost.Probe.cs:130-136` loguje `appAdopted {appId, rootPid, hwnd, class}`, l. 150-160 `probeExisting {appId, outcome, rootPid}`, a log E2E z podejścia 1 (sekcja `## E2E checks`) ma te same pola; fixture jest ich kopią.
  - `[low]` `[reject]` Blind: oceniany tylko pierwszy `appAdopted`/`probeExisting` (kontrakt „dowolny/ostatni”) — sonda loguje po jednym wpisie na start dziecka, drugiego nie ma skąd wziąć; strażnik dodałby gałąź bez przypadku, który zachodzi.
  - `[low]` `[patch]` Blind: `$First` bez strażnika null (komunikat „expected 0”) — `Get-BrowserAdoptionProblems` zwraca własny problem, gdy brak `appWindowAttached` pierwszego dziecka albo `hwnd`/`rootPid`; przypadek selftestu „N: the first child has no appWindowAttached”.
  - `[low]` `[patch]` Blind: brak przypadków negatywnych (inny `appId`, brak `hwnd`/`rootPid`) — dodane: „adoptionProbed of another app does not count”, „appAdopted without hwnd and rootPid”, brak `appWindowAttached` pierwszego dziecka; brak `Children[1]` w fixture odrzucony (fixture jest stały).
  - `[low]` `[reject]` Blind: `class` i `probeExisting.rootPid` nieoceniane — pole `class` nie niesie dowodu adopcji (okno i korzeń to `hwnd`/`rootPid`).
  - `[low]` `[reject]` Blind: kolejność `appAdopted`/`probeExisting` względem `pageSessionReady` nie jest sprawdzana — kolejność nie jest wymaganiem ticketu; liczy się obecność wpisów, a `pageSessionReady` ma własne czekanie.
  - `[low]` `[reject]` Blind: kaskada problemów, gdy czekanie na `snapshotPublished`/`pageSessionReady` zawiedzie — dodatkowe „no appAdopted” to właśnie przyczyna (strona nie odpowiada, bo nie zaadoptowano); ucięcie punktacji ukryłoby ją.
  - `[low]` `[reject]` Blind: długa linia nagłówka kroku 8 i brak notatki o liczbie biegów fixture — kosmetyka; liczba biegów jest przypięta przypadkiem „fixture: four runs”.
  - `[low]` `[reject]` Edge: tylko `[0]` z `appAdopted`/`probeExisting` — jak drugi wiersz Blind.
  - `[low]` `[patch]` Edge: `adoptionProbed` bez filtra `appId` — filtr `-ceq $AppId` w funkcji, przypadek selftestu „an adoptionProbed of another app does not count”.
  - `[low]` `[patch]` Edge: odczyt wpisów raz po `pageSessionReady` może wyprzedzić `probeExisting`/`adoptionProbed` (zadania sondy) — przed odczytem krok czeka do 15 s na trzy wpisy (`appAdopted`, `probeExisting`, `adoptionProbed`); brak wpisu po czekaniu daje precyzyjny problem funkcji.
  - `[low]` `[reject]` Edge: kaskada przy timeoucie `pageSessionReady` — jak Blind (kaskada).
  - `[low]` `[reject]` Edge: `Score-N` rzuca przy braku drugiego dziecka — fixture jest stały i ma dwoje dzieci; przypadek „fixture: four runs, 4 + 3 + 1 + 2 children” to przypina.
  - `[false]` `[reject]` Edge (claim): `adoptionProbed` i `pageSessionReady` mają być „tej aplikacji” — `adoptionProbed` ma teraz filtr; `pageSessionReady` bez filtra wystarcza, bo config kontroli ma jeden kafelek (`supervise-check-netflix`), więc wpis innej aplikacji nie może wystąpić.
  - `[low]` `[reject]` Verification gap: `Get-ChildEntries` z pustym `-Msg` nie jest w selftescie — funkcja czyta żywy log (`Read-CheckLog`, zdefiniowany po wyjściu selftestu), więc pokrycie wymaga refaktoru wstrzykiwania; ścieżkę ćwiczy sam etap E2E (krok 8).
  - `[false]` `[reject]` Verification gap, other: fixture zgodny z produktem — potwierdzone (l. 130-136, 150-160 i `BrowserHostTests.Probe.cs:55-66`), brak uwag.
  - `[false]` `[reject]` Intent: skutek rozbieżności „fixture pisany razem ze skryptem” — jak pierwszy wiersz (pola potwierdzone w źródle i w logu E2E).
  - `[false]` `[reject]` Intent: asercja `probeExisting {outcome: adopted}` wykracza poza listę intencji — wpis jest jedynym podsumowaniem sondy w kodzie; zaostrza kontrolę, nie osłabia (intencja: adopcja, nie `appLaunch`).

## Design Notes

Decyzje planu (2026-11-25 (auto), etap plan, ran on UM760):
- Stand-in `native` to `tools/sdl-app-standin` zbudowany do `<tmp>\standin`, nie Notatnik z `verify`: pakietowy Notatnik ma obraz w WindowsApps, więc `ProbeExisting` go nie adoptuje (`check-native-tracer.ps1:34-35`), a jego karty to dane użytkownika. Intencja `verify` (adopcja `native`, ten sam `hwnd`) zostaje; exe leży w katalogu kontroli, więc reguła „tylko własne procesy” obejmuje go wprost.
- Wyjątek startu dziecka jest ponawiany z backoffem: wiersz macierzy 11.1 „bez ponowienia (backoff to wpis 2)” oddaje go temu wpisowi, a outcome epiki to brak pulpitu. Kod 9 zostaje w enumie (wartość nie zmienia znaczenia), ale bieg go nie zwraca.
- Nazwy wpisów z ticketu: awaria `supervisorChildExited` (warn), koniec zamierzony dalej `superviseChildExited` (info, kontrakt 11.1 i `check-install`). Do pól ticketu dochodzi `pid`, bo kontrola łączy wpisy z dziećmi.
- Znacznik dziecka to zmienna środowiskowa z pid supervisora: launcher z założenia nie ma argumentów, a AD-17 zapowiada przekazanie dziecku pid supervisora (named event 11.11). AD-17 odrzuca zmienną tylko jako źródło data rootu (Task Scheduler jej nie ustawia); tu ustawia ją supervisor.
- Wartości backoffu: 1 s, sufit 30 s, próg 60 s (do zastąpienia gotowością z 11.11). Nieskończone ponawianie po 30 s przy trwałej awarii to świadoma granica do 11.12 (rollback).
- Kafelek Netflixa kontroli: `supervise-check-netflix`, Edge, `cdpPort` 9239 (nieużywany przez żadną kontrolę ani `apps.json` użytkownika), profil = kopia `profiles\netflix` użytkownika w `<tmp>\data\profiles\supervise-check-netflix`.

Zmiany `check-install.ps1` (kroki 0-7 bez zmiany kolejności):
- 0: dodatkowo zapamiętuje, których z `config data profiles logs` brak w `%LOCALAPPDATA%\MediaStation`, i znacznik czasu dla asercji logu użytkownika. 2: `install.ps1 … -DataRoot $tmp\data`, potem `Write-CheckConfig` z jednym kafelkiem `install-check-native` (`exe` = `$tmp\none\none.exe`, plik nie istnieje, kafelek nigdy nie jest uruchamiany); katalogi w `$tmp\data`, żaden nowy w danych użytkownika, `Get-InstallJsonProblems`. Biegi A-C czytają `$tmp\data\logs` (`Set-CheckContext -LogsDir`, `Get-SupervisorPidSince`); `Get-SupervisedRunProblems` dokłada: brak `supervisorChildExited`, dokładnie jeden `superviseChildStarted`. 7: `Stop-ProcessesUnder $tmp`, `Get-UserLogStartProblems` dla pidów z `start` w `$tmp\data\logs`, hash `config\`. Dowody zostają w `%LOCALAPPDATA%\MediaStation\logs\install-evidence-<ts>` (jak dziś; skan logu użytkownika czyta tylko `mediastation-*.jsonl`).
- Self-test: dotychczasowe przypadki plus `Get-InstallJsonProblems` (poprawny, bez `dataRoot`, zła `schemaVersion`, inny `dataRoot`), `Get-UserLogStartProblems` na sztucznych liniach, mutacja „`supervisorChildExited` w biegu A”, zła paczka z `-DataRoot` → brak katalogu data rootu.

Kontrola `tools/check-supervise.ps1` (`$tmp` = `<LocalApplicationData>\Temp\ms-check-supervise-<yyyyMMddHHmmss>-<pid>`, zadanie `MediaStation-Check-<ten sam sufiks>`, wersja `0.0.0-check.<ts>`, logi z `$tmp\data\logs`; każdy krok pisze rekord do `%LOCALAPPDATA%\MediaStation\logs\supervise-evidence-<ts>\steps.jsonl` i wycinki logu):
0. Preflight jak `check-install` (lock, mutex, `MediaStation.exe` spoza `$tmp`, hash `config\`, znacznik). Z `-Netflix` dodatkowo, jako powód not applicable kroku 8 (nie całej kontroli): brak `profiles\netflix` użytkownika, brak Edge, port 9239 zajęty.
1. `package.ps1`; `dotnet build tools/sdl-app-standin/sdl-app-standin.csproj -c Release -o $tmp\standin`.
2. `install.ps1 -DataRoot $tmp\data`; `Write-CheckConfig` z kafelkiem `supervise-check-native` (`exe` = `$tmp\standin\sdl-app-standin.exe`, `args` `[]`, kategoria `video`).
3. Bieg K: `Start-ScheduledTask`; S i C1 (`Win32_Process`, jak `Find-Pair`); C1 `snapshotPublished` do 60 s; OK na kafelku (`Send-ShellTileKey`) → `appWindowAttached {appId, adopted: false}` (H, P). Trzy razy: `Stop-Process -Force` bieżącego dziecka; S `supervisorChildExited {pid, exitCode: -1, attempt: n, restartInMs}`; następne `superviseChildStarted` nie wcześniej niż `restartInMs` − 100 ms po nim; nowe dziecko `snapshotPublished` do 60 s i `appWindowAttached {adopted: true, hwnd: H, rootPid: P}` do 30 s, bez `appLaunch`. Przez cały bieg co 250 ms: najwyżej jeden `MediaStation.exe` z `ParentProcessId` = S, proces P żywy, dokładnie jeden proces `sdl-app-standin` pod `$tmp`. Oceniane: `attempt` 1, 2, 3, `restartInMs` ściśle rosnące i ≤ 30000 (dziecko, które żyło ≥ 60 s, to problem „za wolno na pomiar wzrostu”). Pomiar (nie bramka, w dowodach i REMARK): okno na wierzchu po każdym restarcie (pid dziecka vs stand-in). Potem `CloseMainWindow` ostatniego dziecka: S `superviseChildExited {exitCode: 0}`, koniec S do 30 s, brak nowego `start` przez 10 s, `LastTaskResult` 0.
4. Bieg W: `$tmp\data\webview2` jako pusty plik; zadanie; kontrola usuwa plik zaraz po drugim `supervisorChildExited` S (okno 2 s backoffu). Oceniane: co najmniej dwa dzieci z `webView2StartFailed` i exit 5, ich `supervisorChildExited` z `attempt` 1, 2 (… n) i ściśle rosnącym `restartInMs`; każde padnięte dziecko kończy się do 15 s od swojego `start` i żadne okno klasy `#32770` z jego pid nie powstaje (próbkowanie co 250 ms); pierwsze dziecko po usunięciu pliku `snapshotPublished` do 60 s; zamknięcie → 0.
5. Bieg U: kontrola tworzy `EventWaitHandle` o nazwie `Local\MediaStation.SingleInstance`; zadanie; dziecko `mutexUnavailable` (error), `instanceRejected`, `stop {exitCode: 3}`; S `superviseChildExited {exitCode: 3}`, brak `supervisorChildExited` i drugiego dziecka, `LastTaskResult` 3; event zwolniony.
6. Bieg I: `$tmp\install\install.json` = `{"schemaVersion":2}`; zadanie; `LastTaskResult` 10 do 30 s, brak nowych linii w `$tmp\data\logs`, brak procesu pod `$tmp`; potem `install.ps1` z tymi samymi parametrami naprawia plik (`Get-InstallJsonProblems` czysty).
7. Ostrzeżenia: w całym logu `$tmp\data\logs` `warn`/`error` tylko z listy kroku (`supervisorChildExited`, `mutexAbandoned`, `appIconMissing`; w W `webView2StartFailed`; w U `mutexUnavailable`, `instanceRejected`); inne to problem.
8. Netflix (tylko `-Netflix`; inaczej `notApplicable: not requested`): `Copy-NetflixProfile`; `Write-CheckConfig` z samym kafelkiem `supervise-check-netflix`; zadanie; C1 `snapshotPublished`; OK na kafelku; do 60 s `pageHello {service: netflix}` i `appWindowAttached {adopted: false}` (H, P); `Stop-Process -Force` C1; C2: `snapshotPublished`, `appWindowAttached {adopted: true, hwnd: H, rootPid: P}`, `adoptionProbed` i `pageSessionReady` tej aplikacji, brak `appLaunch`, jeden korzeń przeglądarki na skopiowanym profilu; zamknięcie C2, potem `Stop-Profile` kopii. Bez `pageHello`, `pageScreen` `limit` albo login → `notApplicable` z powodem (nie FAIL). Żadnych akcji na stronie.
9. `finally`: zwolnienie eventu i mutexu, `Unregister-ScheduledTask` własnego zadania, `Stop-ProcessesUnder $tmp`, usunięcie `$tmp` (best-effort, `Note`; kopia profilu w nim), `Get-UserLogStartProblems`, hash `config\`, `Programs\MediaStation` nie powstał.
`-SelfTest`: funkcje oceny biegów K, W, U, I na fixture i mutacjach (po jednym problemie: `restartInMs` nierosnący, brak `snapshotPublished` po restarcie, dwoje dzieci naraz, `adopted: false` albo inny `hwnd` po restarcie, `warn` spoza listy, restart po kodzie 3, brak `webView2StartFailed`), preflight na sztucznych listach, `Get-InstallJsonProblems` i `Get-UserLogStartProblems` jak w `check-install`.

Gałęzie, które na żywo nie zachodzą (tylko testy): kody 2 i 6 (dziecko nie dostaje argumentów, a zły config w trybie głównym daje ekran błędu, nie wyjście), `0xE0434352` (brak wyzwalacza nieobsłużonego wyjątku), wyjątek startu dziecka, sufit 30 s i zerowanie po 60 s (czas), `install.json` nieczytelny.

## Verification

**Commands:**
- `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` -- expected: maszyna zapisana w Implementation Notes.
- `dotnet test MediaStation.slnx` (z katalogu repo) -- expected: 0 błędów, nowe testy wśród przechodzących.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1 -SelfTest`, `pwsh -NoProfile -File tools/check-install.ps1 -SelfTest`, to samo dla `tools/check-supervise.ps1 -SelfTest` -- expected: exit 0 w każdym.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1`, `pwsh -NoProfile -File tools/check-checks-module.ps1`, `pwsh -NoProfile -File tools/check-run-entries.ps1` -- expected: exit 0 w każdym (merge check dla `tools/*.ps1`).
- `dotnet build tools/sdl-app-standin/sdl-app-standin.csproj -c Release -o <tmp>` -- expected: exit 0, `sdl-app-standin.exe`.

**E2E (fp-e2e stage):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1` na bieżącej maszynie -- expected: `VERDICT PASS`, exit 0, kroki 0-7 w `steps.jsonl`, asercje izolacji z AC; exit 2 z powodem, gdy działa inna MediaStation (wtedy not applicable z tym powodem).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1 -Netflix` na bieżącej maszynie -- expected: `VERDICT PASS`, exit 0, kroki 0-9 w `steps.jsonl`; krok 8 `pass` albo `notApplicable` z powodem (Netflix: best-effort na kopii profilu w izolowanym data root, bez odtwarzania); po biegu `Get-ScheduledTask -TaskName 'MediaStation-Check-*'` pusty, brak procesu pod `$tmp`, hash `config\` bez zmian, `Test-Path "$env:LOCALAPPDATA\Programs\MediaStation"` jak przed biegiem.
- Prawdziwy Moonlight po restarcie supervisora i restart Windows: not applicable w budowie, do zbiorczego odbioru użytkownika na UM760.

**Manual checks (if no CLI):**
- Po E2E: zadanie `MediaStation` (jeśli istnieje) nieruszone; w `%LOCALAPPDATA%\MediaStation\profiles` nie przybyło katalogu.

## Auto Run Result

Status: ready-for-dev (etap plan, `bmad-build-auto`, route `full`, pinned; halt po planowaniu). Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-25, baseline `14218eb66472de4ad76b3d1f45ce5c0d8fd46135`, gałąź `ticket/11.2-supervise-restartuje-dziecko-po-awarii-z-backoffem`. Kodu nie zmieniono. Decyzje planu (auto) są w Design Notes.

### Etap dev (2026-11-25, ran on UM760)

Status: built (route `full`, review `thorough`, jedno przejście).

**Zmiana.** `--supervise` restartuje dziecko po awarii z backoffem 1 s … 30 s (zerowanym po 60 s życia), kończy się tylko kodami zamierzonymi (0, 2, 3, 6, 10) i loguje `supervisorChildExited` (warn); wyjątek startu dziecka też jest awarią. Data root z `..\install.json` (AD-17) rozstrzyga Core przed pierwszym wpisem logu, a niepoprawny plik daje `InstallInvalid` (10) bez logu i bez restartu. Dziecko pod supervisorem (zmienna `MEDIASTATION_SUPERVISOR_PID`) kończy błąd startu shella kodem 5 bez `MessageBox`. `SingleInstance` ma testowalny wariant z nazwą (R4/N3), `ShellStartFailure` jest testowalny bez WPF (R7/N8). `install.ps1 -DataRoot` pisze `install.json`. `check-install.ps1` pracuje w izolowanym data roocie, a nowy `check-supervise.ps1` dowodzi restartu, backoffu i adopcji (biegi K, W, U, I i krok Netflix).

**Pliki.** Core: `Config/WindowsPaths.cs`, `Install/DataRootResolution.cs`, `Supervise/SupervisorBackoff.cs`, `Supervise/SupervisedChild.cs`, `Supervise/SupervisorRun.cs`, `Cli/ExitCode.cs`, `Config/ConfigValidation.cs`. App: `Config/InstallFileReader.cs`, `DataPaths.cs`, `Shell/ShellStartFailure.cs`, `Shell/ShellWindow.xaml.cs`, `SingleInstance.cs`, `Supervise/SuperviseMode.cs`, `CompositionRoot.cs`. Testy: Core (`DataRootResolutionTests`, `SupervisorBackoffTests`, `SupervisedChildTests`, `SupervisorRunTests`, `ExitCodeTests`, `CompositionRootStartupOrderTests`), App (`SingleInstanceTests`, `ShellStartFailureTests`, `InstallFileReaderTests`, `DataPathsTests`, `SuperviseStartInfoTests`). Narzędzia: `tools/install.ps1`, `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1`, `tools/check-install.ps1`, `tools/check-supervise.ps1`, `tools/fixtures/check-supervise.fixture.jsonl`.

**Przegląd.** 28 uwag z czterech soczewek (Blind Hunter, Edge Case Hunter, Verification Gap, Intent Alignment): high 0, medium 1, low 22, false 5. Naprawione (patch, 8): `ShouldRestart` na nazwach `ExitCode` z testem „każdy kod ma decyzję”; deterministyczny `SettleTimer` (licznik timerów w `FakeTimeProvider`); angielskie komentarze i komunikat w `CompositionRoot`/`ShellWindow`; REMARK, gdy folder z kopią profilu Netflixa nie da się usunąć; krok 3 `check-install.ps1` instaluje też bez `-DataRoot` (medium); `DataPathsTests`; strażnik źródła dla przekazania `supervised` do `ShellWindow`. Odroczone: 0. Odrzucone (20) z powodami w `## Review Triage Log`; najważniejsze: limit restartów i rollback to wpis 12 (intencja je wyklucza), cichy exit 10 jest w intencji (bez logu), nazwy wpisów logu są z ticketu.

**Rekomendacja przeglądu niezależnego.** `followup_review_recommended: false`: żadnego patcha `high`, jeden `medium` (poniżej progu dwóch).

**Weryfikacja (ran on UM760, 2026-11-25).**
- `dotnet test MediaStation.slnx`: 4359 testów, 4358 zaliczone, 0 błędów, 1 pominięty (opt-in DW-301); nowe testy z Tasks wśród zielonych (data root, backoff, klasyfikacja, `SupervisorRun`, `SingleInstance`, `ShellStartFailure`, `InstallInvalid`).
- `check-install.ps1 -SelfTest` (44 przypadki) i `check-supervise.ps1 -SelfTest` (51) exit 0 w Windows PowerShell 5.1 i w pwsh 7; `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 w obu edycjach.
- `install.ps1` na sztucznym zipie w obu edycjach: `install.json` z `dataRoot` i bez niego (naprawa), katalogi w data roocie, zadanie testowe zdjęte.
- Nie uruchomiono: kontroli na żywo (`check-install.ps1`, `check-supervise.ps1 -Netflix`) i budowy stand-inu: to etap E2E (`fp-e2e`). Prawdziwy Moonlight po restarcie i restart Windows: not applicable w budowie, do zbiorczego odbioru użytkownika na UM760.

**Ryzyka resztkowe.** (1) Skrypt `check-supervise.ps1` nie biegł na żywo: sposób wskazania kafelka (`Send-ShellTileKey` Enter na jedynym kafelku), pomiar procesu rodzica stand-inu po `Stop-Process` bez drzewa i rzeczywiste logi `appWindowAttached` po restarcie potwierdzi dopiero E2E. (2) Trwała awaria (np. brak WebView2) restartuje się co 30 s bez końca do wpisu 12 (rollback); pod supervisorem nie ma wtedy okna z powodem, tylko `webView2StartFailed` w logu. (3) `mutexAbandoned` po zabiciu dziecka może nie wystąpić; kontrola go nie wymaga.

### Etap dev #2 (2026-11-25, ran on UM760)

Status: built (poprawka po `E2E verdict: fail`, podejście 1; route `full`, jedno przejście przeglądu na delcie).

**Zmiana.** Krok 8 `check-supervise.ps1 -Netflix` ocenia adopcję przeglądarki po restarcie wpisem hosta przeglądarkowego (`appAdopted`, `probeExisting` `adopted`, `adoptionProbed`, brak `appLaunch`, ten sam `hwnd`/`rootPid`), nie wpisem hosta natywnego; funkcja `Get-BrowserAdoptionProblems`, fixture z biegiem N i przypadki selftestu. Kod produktu bez zmian (zachowanie było poprawne).

**Pliki.** `tools/check-supervise.ps1` (funkcja, krok 8, `Get-ChildEntries`, nagłówek, selftest), `tools/fixtures/check-supervise.fixture.jsonl` (bieg N), ten plan.

**Przegląd.** 18 uwag (high 0, medium 0, low 13, false 5): 4 poprawione, 14 odrzuconych z powodami w `## Review Triage Log`; odroczone: 0. `followup_review_recommended: false` (żaden patch `high`, żaden `medium`).

**Weryfikacja (ran on UM760, 2026-11-25).** `check-supervise.ps1 -SelfTest` 65 przypadków i `check-install.ps1 -SelfTest` 44, exit 0 w 5.1 i pwsh 7; `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 w obu edycjach; `dotnet test MediaStation.slnx` 4358 zaliczone, 0 błędów, 1 pominięty. Nie uruchomiono: kontroli na żywo (etap E2E, podejście 2).

**Ryzyka resztkowe.** (1) `Get-ChildEntries` z pustym `-Msg` i czekanie na wpisy sondy ćwiczy dopiero bieg na żywo (selftest nie ma dostępu do `Read-CheckLog`). (2) Reszta ryzyk z etapu dev #1 bez zmian.

## E2E checks

Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-25. HEAD: `4d645f3d18a0221408b0785238c976024625c630`. Etap E2E (`fp-e2e`), podejście 1. Przed biegiem: brak procesu `MediaStation`, brak zadań `*MediaStation*`, brak `%LOCALAPPDATA%\Programs\MediaStation`.

Hash `config\` użytkownika (7 plików, `Get-FileHash` SHA-256) przed i po obu kontrolach identyczny; m.in. `apps.json` `AB69FD61…56A69D`, `input.json` `11B305B3…5E5EBA`, `settings.json` `AA2BF71F…B2531256`. `profiles\` użytkownika bez zmian (`chrome-test`, `netflix`, `restore-*`); `Programs\MediaStation` nie powstał; po biegach brak zadań `*MediaStation*`, procesów `MediaStation`/`sdl-app-standin`, katalogów `ms-check-*` w Temp.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Instalacja w izolowanym data root, biegi A-C, brak zapisu w danych użytkownika | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1` | pass, exit 0, `VERDICT PASS`, kroki 1-7 pass (~44 s) | `%LOCALAPPDATA%\MediaStation\logs\install-evidence-20261125090318`; wyjście `%TEMP%\e2e-11.2-install.txt` |
| Bieg K: 3 × zabicie dziecka, restart z backoffem, adopcja stand-inu (`attempt` 1-3, ten sam `hwnd`/`rootPid`), zamknięcie → 0 bez restartu | `tools/check-supervise.ps1 -Netflix`, krok 3 | pass (38 próbek co 250 ms: nigdy dwa dzieci naraz); okno na wierzchu po restartach 1-3 należy do dziecka (pomiar) | `supervise-evidence-20261125090405\steps.jsonl`, `samples-K.jsonl` |
| Bieg W: błąd shella pod supervisorem, bez okna dialogowego, restart z backoffem | krok 4 | pass | `steps.jsonl` |
| Bieg U: zajęty mutex (event o tej nazwie) → `mutexUnavailable`, `instanceRejected`, exit 3 bez restartu | krok 5 | pass; w logu: `superviseChildExited {exitCode:3}` | `check-data-logs\mediastation-2026-11-25.jsonl` |
| Bieg I: `install.json` `{"schemaVersion":2}` → kod 10, bez logu i procesu; naprawa `install.ps1` | krok 6 | pass | `steps.jsonl` |
| Ostrzeżenia tylko z listy | krok 7 | pass | `steps.jsonl` |
| Netflix (kopia profilu, kafelek `supervise-check-netflix`, `cdpPort` 9239, bez odtwarzania) | krok 8 | **fail**: `no appWindowAttached of the Netflix tile in the new child` | patrz niżej |
| Sprzątanie i izolacja (zadanie, procesy, `$tmp`, log i `config\` użytkownika) | krok 9 | pass | `steps.jsonl` |
| Prawdziwy Moonlight po restarcie, restart Windows | — | not-applicable: zbiorczy odbiór użytkownika na UM760 | brief |

Gałęzie, które na żywo nie zaszły (tylko testy, zgodnie z Design Notes): kody 2 i 6, `0xE0434352`, wyjątek startu dziecka, sufit 30 s i zerowanie po 60 s, `install.json` nieczytelny, `mutexAbandoned` (nie wystąpił; kontrola go nie wymaga).

### Fail: krok 8 (Netflix)

- Oczekiwane (Design Notes, krok 8): po zabiciu C1 nowe dziecko C2 loguje `appWindowAttached {adopted: true, hwnd: H, rootPid: P}` kafelka Netflixa.
- Zaobserwowane (`check-data-logs\mediastation-2026-11-25.jsonl`): produkt zachował się poprawnie, ale dla hosta przeglądarkowego loguje inny wpis. C1: `appWindowAttached {appId: supervise-check-netflix, hwnd: 16450018, rootPid: 16708}` oraz `pageHello {service: netflix}`, `pageScreen {name: profiles}` (bez akcji na stronie). Zabicie C1 → `supervisorChildExited {pid: 2080, exitCode: -1, restartInMs: 1000, attempt: 1}`. C2: `snapshotPublished`, `appAdopted {rootPid: 16708, hwnd: 16450018}`, `appStateChanged notRunning→background cause AppWindowAttached`, `probeExisting outcome adopted`, `adoptionProbed {result: unhandled, action: ready}`, `pageSessionReady`; brak `appLaunch`; potem zamknięcie → `superviseChildExited {exitCode: 0}`. Ten sam `hwnd` i `rootPid` co C1, czyli adopcja żywej przeglądarki zadziałała; kontrola nie znalazła wpisu `appWindowAttached` z `adopted: true`.
- Prawdopodobna przyczyna (domysł): asercja kroku 8 w `tools/check-supervise.ps1` szuka `appWindowAttached {adopted: true}` (wpis hosta natywnego, który działa w kroku 3), a `BrowserAppHost` loguje adopcję jako `appAdopted`. To błąd kontroli (albo niezgodność planu z kodem), nie produktu. Naprawa: asercja kroku 8 ma akceptować `appAdopted` z `hwnd`/`rootPid` kroku C1 i dołożyć fixture/selftest dla ścieżki przeglądarkowej.
- Wyjście: `%TEMP%\e2e-11.2-supervise.txt`, `VERDICT FAIL (1 problems)`, exit 1.

E2E verdict (podejście 1, zastąpiony werdyktem podejścia 2): fail

### Attempt 2

Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-25, 09:15-09:18. HEAD: `fd38f30d86065f0a5dfc3d2d04a7b8d1c386d32a` (dev #2: krok 8 ocenia `appAdopted` hosta przeglądarkowego). Etap E2E (`fp-e2e`), podejście 2; uruchomiono całość od nowa. Przed biegiem: brak procesów `MediaStation`/`sdl-app-standin`, brak zadań `*MediaStation*`, brak `%LOCALAPPDATA%\Programs\MediaStation`.

Hash `config\` użytkownika (7 plików, SHA-256) przed i po obu kontrolach identyczny (`%TEMP%\e2e-11.2-cfg-before2.txt` i `-after2.txt`); m.in. `apps.json` `AB69FD61…56A69D`, `input.json` `11B305B3…5E5EBA`, `settings.json` `AA2BF71F…B2531256`. `profiles\` użytkownika bez zmian (`chrome-test`, `netflix`, `restore-chrome`, `restore-desktop`, `restore-edge`, `restore-game`); `Programs\MediaStation` nie powstał; po biegach brak zadań `*MediaStation*`, brak procesów, brak `ms-check-*` w Temp.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Instalacja w izolowanym data root, biegi A-C, brak zapisu w danych użytkownika | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1` | pass, exit 0, `VERDICT PASS`, kroki 1-7 pass (~40 s) | `%LOCALAPPDATA%\MediaStation\logs\install-evidence-20261125091520`; wyjście `%TEMP%\e2e-11.2-install-2.txt` |
| Bieg K: 3 × zabicie dziecka, restart z backoffem, adopcja stand-inu, zamknięcie → 0 bez restartu | `tools/check-supervise.ps1 -Netflix`, krok 3 | pass (38 próbek: nigdy dwa dzieci naraz; okno na wierzchu po restartach 1-3 należy do dziecka) | `supervise-evidence-20261125091603\steps.jsonl`, `samples-K.jsonl` |
| Bieg W: błąd shella pod supervisorem, bez okna dialogowego | krok 4 | pass | `steps.jsonl` |
| Bieg U: zajęty mutex → exit 3 bez restartu | krok 5 | pass | `steps.jsonl`, `check-data-logs\mediastation-2026-11-25.jsonl` |
| Bieg I: `install.json` niepoprawny → kod 10, bez restartu; naprawa | krok 6 | pass | `steps.jsonl` |
| Ostrzeżenia tylko z listy | krok 7 | pass | `steps.jsonl` |
| Netflix (kopia profilu, kafelek `supervise-check-netflix`, `cdpPort` 9239, bez odtwarzania): adopcja po zabiciu dziecka | krok 8 | **pass**: C1 `appLaunch` + `appWindowAttached {hwnd 26870136, rootPid 15332}`; po restarcie C2 `appAdopted {rootPid 15332, hwnd 26870136}`, `adoptionProbed {unhandled, ready}`, bez drugiego `appLaunch` (ten sam hwnd i rootPid) | `check-data-logs\mediastation-2026-11-25.jsonl` |
| Sprzątanie i izolacja | krok 9 | pass | `steps.jsonl` |
| Prawdziwy Moonlight po restarcie, restart Windows | — | not-applicable: zbiorczy odbiór użytkownika na UM760 | brief |

`check-supervise.ps1 -Netflix`: `VERDICT PASS`, exit 0, kroki 0-9; wyjście `%TEMP%\e2e-11.2-supervise-2.txt`, dowody `%LOCALAPPDATA%\MediaStation\logs\supervise-evidence-20261125091603`.

Gałęzie, które na żywo nie zaszły (tylko testy, zgodnie z Design Notes): kody 2 i 6, `0xE0434352`, wyjątek startu dziecka, sufit 30 s i zerowanie po 60 s, `install.json` nieczytelny, `mutexAbandoned`.

E2E verdict: pass
