---
title: 'Tracer bullet: install.ps1 rozpakowuje paczkę do katalogu wersji, zadanie at logon uruchamia --supervise, a dziecko pokazuje ekran główny'
type: 'feature'
ticket: 1
created: '2026-11-25'
status: 'ready-for-dev'
baseline_revision: '5e33d7ca8997e902e87bad3bdbd4ced8d02c15aa'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: [oversized]
deferred: []
---

<intent-contract>

## Intent

**Problem:** MediaStation nie ma instalacji ani startu po zalogowaniu: nie ma paczki, katalogu wersji, zadania Task Scheduler ani trybu `--supervise`, więc po restarcie Windows na UM760 nic nie wraca na ekran główny (CAP-12, Done when 1 epiki).

**Approach:** Najcieńsza ścieżka przez wszystkie warstwy: jeden skrypt pakowania (`dotnet publish` self-contained win-x64 + zip), `tools/install.ps1 -Package -InstallRoot -TaskName` rozpakowuje do `<InstallRoot>\<wersja>\`, zapewnia katalogi data rootu i rejestruje zadanie „at logon” z `<wersja>\MediaStation.exe --supervise`; minimalny supervisor (ramię przed mutexem) startuje dziecko z własnego katalogu wersji, czeka i przekazuje kod wyjścia. Nowa kontrola `tools/check-install.ps1` (z `-SelfTest`) dowodzi tego na żywo w izolacji AD-17.

## Boundaries & Constraints

**Always:**
- Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowana 2026-11-25 komendą z AGENTS.md; każdy etap identyfikuje ją ponownie i zapisuje w planie.
- Data root to `%LOCALAPPDATA%\MediaStation` (AD-17, decyzja Winstona d582b88): `install.ps1` tworzy tylko brakujące `config\`, `data\`, `profiles\`, `logs\` i nic w nich nie pisze.
- Supervisor: wpis `start` (z `--supervise` w `args`) jak każdy proces, potem dziecko = `Environment.ProcessPath` bez argumentów, katalog roboczy = katalog exe; bez mutexu instancji, bez configu, bez WebView2, bez okna; kod wyjścia procesu = kod wyjścia dziecka bez zmian (także ujemny).
- Zadanie: wyzwalacz at logon bieżącego użytkownika, `LogonType Interactive`, `RunLevel Limited`, akcja `<InstallRoot>\<wersja>\MediaStation.exe` z argumentem dokładnie `--supervise`, katalog roboczy = katalog wersji, `ExecutionTimeLimit` zero (domyślne 72 h zabiłoby MediaStation), `Priority 4` (domyślne 7 to below normal, dziedziczone przez dziecko), bez warunku zasilania, `MultipleInstances IgnoreNew`. Rejestracja z `-Force` (naprawa tej samej nazwy).
- Bezpieczeństwo maszyny (kontrola i każdy etap): nigdy nie instalować do `%LOCALAPPDATA%\Programs\MediaStation`; nie czytać, nie rejestrować, nie zmieniać ani nie usuwać zadań poza własnym `MediaStation-Check-<unikat>`; zabijać tylko procesy z exe we własnym katalogu tymczasowym (i ich potomków); nie pisać w `config\` użytkownika.
- Kod, komentarze, wyjście skryptów po angielsku; plan po polsku. Skrypty działają w Windows PowerShell 5.1 i pwsh 7.

**Never:** `install.json`, `-DataRoot`, nadpisanie data rootu, `InstallInvalid`, funkcja data rootu w Core (wpis 2); restart z backoffem (2); handoff, gotowość, `--rollback-to` (11); rollback i sprzątanie wersji (12); `.github/workflows/release.yml` i `.sha256` (10); `parentPid` w logu; prawdziwy restart Windows w budowie; Netflix.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Parse supervise | `["--supervise"]` | `CliMode.Supervise`, `LogName` `supervise` | — |
| Nadmiar / duplikat | `--supervise x`; `--supervise --smoke`; `--smoke --supervise` | `Invalid`: „nadmiarowy argument: x”; „tryb podano więcej niż raz” (oba duplikaty) | `InvalidArguments` (2) przed mutexem |
| Decyzja | `--supervise`, `tryAcquireInstance` zwróciłby `false` | `StartDecision.Supervise`, delegat mutexu nie wywołany | — |
| Kod dziecka | dziecko kończy się 0 / 6 (`ConfigInvalid`) / 3 (`AlreadyRunning`) / -532462766 | supervisor zwraca ten sam kod; wpisy `superviseChildStarted{pid}`, `superviseChildExited{pid, exitCode}` | — |
| Start dziecka pada | launcher rzuca (`Win32Exception`, brak pliku) | `superviseChildStartFailed` (error, z wyjątkiem), kod `SuperviseChildStartFailed` (9) | bez ponowienia (backoff to wpis 2) |
| Instalacja | zip `MediaStation-<v>-win-x64.zip`, brak `<v>\` | `<InstallRoot>\<v>\MediaStation.exe`, katalogi data rootu, zadanie; exit 0 | rozpakowanie do `<InstallRoot>\.<v>.partial-<guid>`, potem rename; przy błędzie folder tymczasowy usunięty |
| Ta sama wersja | `<v>\MediaStation.exe` istnieje | bez rozpakowania (komunikat „already installed”), katalogi i zadanie zapewnione; exe nietknięty | — |
| Zła paczka | nazwa poza wzorcem `^MediaStation-(\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?)-win-x64\.zip$`, brak pliku, zip bez `MediaStation.exe`, `<v>\` bez exe | exit 1 z powodem; przy złej nazwie i braku pliku nic nie zapisane (także `InstallRoot`) | — |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Cli/CliArgs.cs` -- parser trzech kształtów; `SmokeFlag`, `CalibrateInputFlag`, `DuplicateModeReason`, `ExtraArgumentReason`; `--smoke <x>` odrzuca `x` zaczynające się od `-` przed sprawdzeniem duplikatu, więc nowa flaga musi trafić do listy duplikatów obu miejsc.
- `src/MediaStation.Core/Cli/StartDecision.cs` -- `Decide` woła `tryAcquireInstance` po parse dla każdego trybu; `Supervise` potrzebuje ramienia przed mutexem; switch trybów rzuca dla trybu bez ramienia.
- `src/MediaStation.Core/Cli/ExitCode.cs` -- słownik kodów; `4` nie wraca; wolne `9`. Przypięty w `tests/MediaStation.Core.Tests/ExitCodeTests.cs`.
- `src/MediaStation.App/CompositionRoot.cs:68-114` -- `Start`: log `start{version,pid,args}` przed `Decide` (supervisor dostaje go za darmo), gałęzie trybów, `AttachStopLogging` (wpis `stop{exitCode}` na `app.Exit`); `AppVersion()` (l. 571) czyta `InformationalVersion` (dziś `1.0.0+<sha>`); `DataRoot` (l. 48) bez zmian.
- `src/MediaStation.App/App.xaml` -- `ShutdownMode="OnMainWindowClose"`: supervisor bez okna kończy się tylko jawnym `app.Shutdown(code)` przez `Dispatcher`.
- `src/MediaStation.App/SingleInstance.cs` -- mutex `Local\MediaStation.SingleInstance`; supervisor go nie dotyka; kontrola używa tej nazwy.
- `src/MediaStation.App/Hosts/SystemHostProcess.cs` -- wzór opakowania `Process` (nie rzuca na zakończonym procesie); nie reużywać `IHostProcess` (internal, interfejs hostów aplikacji z `KillTree`).
- `src/MediaStation.App/Shell/ShellBridge.cs:114` -- wpis `snapshotPublished` = ekran główny dostał snapshot.
- `src/MediaStation.App/MediaStation.App.csproj` -- build web jako target MSBuild (sam robi `npm ci` przy braku `node_modules`), `shell\` i `page\` kopiowane do publish.
- `tests/MediaStation.Core.Tests/{CliArgsTests,StartDecisionTests,CompositionRootStartupOrderTests}.cs`, `RecordingLog.cs` -- styl testów; strażnik źródła czyta plik App jako tekst.
- `tools/MediaStation.Checks.psm1` -- `Note`, `Wait-For`, `Get-RunEntries -ProcessId` (bieg od `start` danego pid, 2 pliki przez północ), `Add-Jsonl`, `Wait-ForegroundLock`, `Set-CheckContext`, `Set-ChecksPSModulePath`; nowy skrypt nie definiuje żadnej z tych nazw (reguła `tools/check-checks-module.ps1`).
- `tools/check-smoke.ps1` -- wzór: param, `Stop-CouldNotRun` (exit 2, z `exit` w ciele), `Wait-ForegroundLock` zaraz sprawdzony, dowody w `logs\<name>-evidence-<ts>\steps.jsonl`, `CloseMainWindow` potem kill; exit 0/1/2.
- `tools/check-home-s10.ps1` + `tools/fixtures/check-home-s10.fixture.jsonl` -- wzór `-SelfTest` na fixture'ach, te same funkcje oceny dla biegu na żywo i self-testu.
- Stan maszyny przy śledztwie próby 1 (UM760): brak procesu `MediaStation`, brak `%LOCALAPPDATA%\Programs\MediaStation`, brak zadania z `MediaStation` w nazwie. Ścieżka profilu ma „Ż”, a `$env:TEMP` bywa skrótem 8.3 (`UYTKOW~1`).

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.Core/Cli/CliArgs.cs` -- `SuperviseFlag = "--supervise"`, `CliMode.Supervise` (`LogName` `supervise`), kształt `--supervise` bez dalszych argumentów; nowa flaga w obu sprawdzeniach duplikatu; doc-komentarz: cztery kształty -- AD-2.
- [ ] `src/MediaStation.Core/Cli/ExitCode.cs` -- `SuperviseChildStartFailed = 9` z opisem (supervisor nie uruchomił dziecka) -- jeden słownik kodów.
- [ ] `src/MediaStation.Core/Cli/StartDecision.cs` -- rekord `Supervise`; po udanym parse `CliMode.Supervise` zwraca `Supervise` przed `tryAcquireInstance`; komentarze `Decide` i klasy poprawione -- AD-2 „supervisor nie trzyma mutexu”.
- [ ] `src/MediaStation.Core/Supervise/SupervisorRun.cs` (nowy) -- czysty przebieg (AD-3): port `IChildLauncher` (`IChildProcess Start(string exePath, string workingDirectory)`, bez parametru argumentów, więc dziecko nie może dostać `--supervise`) i `IChildProcess : IDisposable` (`int Id`, `Task<int> WaitForExitAsync(CancellationToken)`); `RunAsync(launcher, log, exePath, workingDirectory, ct)` loguje `superviseChildStarted{pid}`, czeka, loguje `superviseChildExited{pid, exitCode}`, zwraca kod; wyjątek startu → `superviseChildStartFailed` (error, z wyjątkiem) i `(int)ExitCode.SuperviseChildStartFailed`; `src` wpisów `supervise` -- logika testowalna bez procesów.
- [ ] `src/MediaStation.App/Supervise/SuperviseMode.cs` (nowy) -- `ProcessChildLauncher` (`ProcessStartInfo(exePath)`, `UseShellExecute=false`, bez argumentów, `WorkingDirectory`) i `Start(Application app, ILog log)`: `SupervisorRun.RunAsync` z `Environment.ProcessPath` i `AppContext.BaseDirectory` na puli wątków, potem `app.Dispatcher.BeginInvoke(() => app.Shutdown(code))`; plik nie odwołuje się do `SingleInstance`, `LoadConfig`, `ConfigDir`, `WebView2`, `ShellWindow` -- minimalny rodzic.
- [ ] `src/MediaStation.App/CompositionRoot.cs` -- gałąź `StartDecision.Supervise` zaraz po gałęzi `Exit`, przed kalibracją: `AttachStopLogging(app, log)`, `SuperviseMode.Start(app, log)`, `return` -- jedyny punkt wpięcia.
- [ ] `tests/MediaStation.Core.Tests/CliArgsTests.cs`, `StartDecisionTests.cs`, `ExitCodeTests.cs` -- wiersze macierzy: parse, nadmiar, oba duplikaty, decyzja bez wywołania delegatu (licznik wywołań 0, delegat zwracający `false`), `--supervise x` jako `InvalidArguments` bez mutexu, przypięte `("SuperviseChildStartFailed", 9)`.
- [ ] `tests/MediaStation.Core.Tests/SupervisorRunTests.cs` (nowy) -- fake launcher: kody 0, 6, 3, -532462766 przekazane bez zmian; exe i katalog roboczy przekazane launcherowi; wpisy w kolejności; wyjątek startu → 9 i jeden `superviseChildStartFailed`; dispose dziecka po zakończeniu.
- [ ] `tests/MediaStation.Core.Tests/SuperviseModeSourceTests.cs` (nowy) -- strażnik źródła jak `CompositionRootStartupOrderTests`: `SuperviseMode.cs` nie zawiera `SingleInstance`, `LoadConfig`, `ConfigDir`, `WebView2`, `CoreWebView2`, `ShellWindow`; w `CompositionRoot.cs` gałąź `StartDecision.Supervise` leży przed `StartCalibration(` i `StartRun(` -- „bez configu i WebView2” bez uruchamiania WPF.
- [ ] `tools/package.ps1` (nowy) -- `-Version <semver>` (walidacja wzorca z macierzy), `-OutDir` (domyślnie `<repo>\artifacts`, dopisać `artifacts/` do `.gitignore`): `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained -p:Version=<v> -p:IncludeSourceRevisionInInformationalVersion=false -o <OutDir>\publish-<v>`, potem `[System.IO.Compression.ZipFile]::CreateFromDirectory` do `<OutDir>\MediaStation-<v>-win-x64.zip` (zip z zawartością katalogu, bez folderu nadrzędnego; istniejący zip nadpisany); wypisuje ścieżkę zipa ostatnią linią; exit≠0 przy błędzie publish -- jedno polecenie dla 11.10.
- [ ] `tools/install.ps1` (nowy) -- `-Package <zip>` (wymagany), `-InstallRoot` (domyślnie `%LOCALAPPDATA%\Programs\MediaStation`), `-TaskName` (domyślnie `MediaStation`): wersja z nazwy zipa; zachowanie wg macierzy; katalogi data rootu; zadanie wg Always; komunikaty po angielsku; exit 0/1 -- AD-13, AD-17.
- [ ] `tools/check-install.ps1` (nowy) -- kontrola wg Design Notes; `-SelfTest`; funkcje oceny wspólne dla biegu i self-testu; help (`.SYNOPSIS`, `.DESCRIPTION` z listą kroków, kody wyjścia, `-SelfTest`, „restart Windows: not applicable”).
- [ ] `tools/fixtures/check-install.fixture.jsonl` (nowy) -- zapisany poprawny bieg (start S z `--supervise`, start C z `[]` i wersją, `superviseChildStarted`, `snapshotPublished`, `stop` obu) plus wersja z `instanceRejected`; bez danych użytkownika.

**Acceptance Criteria:**
- Given czyste drzewo na bieżącej maszynie, when `dotnet test`, then przechodzą wszystkie testy, w tym nowe przypadki macierzy, `SupervisorRunTests` i strażnik źródła.
- Given `tools/package.ps1 -Version 0.0.0-check.1 -OutDir <tmp>`, when skrypt kończy się 0, then jest `<tmp>\MediaStation-0.0.0-check.1-win-x64.zip` z `MediaStation.exe`, `shell\index.html` i `page\runtime.js` w korzeniu zipa, a `(Get-Item <rozpakowany>\MediaStation.exe).VersionInfo.ProductVersion` to dokładnie `0.0.0-check.1`.
- Given `check-install.ps1 -SelfTest` w PowerShell 5.1 i pwsh 7, when biegnie bez aplikacji i bez zadań, then każdy przypadek ma PASS, exit 0, a jego wyjście nie nazywa żadnego zadania ani procesu użytkownika.
- Given brak działającej MediaStation i wolny mutex, when `check-install.ps1` biegnie na żywo, then kończy się `VERDICT PASS` (exit 0) z krokami z Design Notes, a po nim nie ma zadania `MediaStation-Check-*`, procesu z exe w katalogu kontroli ani katalogu `%LOCALAPPDATA%\Programs\MediaStation` (jeśli nie istniał przed), i `config\` użytkownika ma ten sam hash plików przed i po.
- Given działająca MediaStation spoza katalogu kontroli albo zajęty mutex, when `check-install.ps1` startuje, then kończy się `VERDICT could not run: <powód>` (exit 2) przed pakowaniem i niczego nie zatrzymuje.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Decyzje planu (2026-11-25 (auto), etap plan, ran on UM760):
- Wersja instalacji = nazwa zipa (wzorzec AD-13 `MediaStation-<wersja>-win-x64.zip`); `package.ps1` wyłącza sufiks rewizji, więc `version` we wpisie `start` zainstalowanego exe równa się nazwie katalogu wersji (dziś `1.0.0+<sha>`). Buildy deweloperskie bez zmian.
- Nowy kod `SuperviseChildStartFailed = 9`: inaczej supervisor bez dziecka nie miałby kodu w słowniku.
- Ustawienia zadania z Always (limit czasu zero, priorytet 4) to wymóg kiosku, nie dodatek: domyślne zabiłyby lub spowolniły MediaStation.
- Kontrola dokłada bieg z mutexem trzymanym przez siebie: dowodzi na żywo, że supervisor startuje bez mutexu i przekazuje `AlreadyRunning`. Mutex jest trzymany kilka sekund, tylko po preflighcie, zwalniany w `finally`.

Kontrola `tools/check-install.ps1` (parametry: `-SelfTest`, `-LockWaitMinutes` 30, `-EvidenceDir`; `$tmp` = `[Environment]::GetFolderPath('LocalApplicationData')\Temp\ms-check-install-<yyyyMMddHHmmss>-<pid>`, pełna długa ścieżka, porównania ścieżek bez rozróżniania wielkości liter z `\` na końcu prefiksu; unikat zadania = ten sam sufiks; wersja `0.0.0-check.<yyyyMMddHHmmss>`):
0. Preflight: `Wait-ForegroundLock` (powód → could-not-run); `[Threading.Mutex]::TryOpenExisting('Local\MediaStation.SingleInstance')` prawdziwe → could-not-run „mutex held”; jakikolwiek `MediaStation.exe` (Win32_Process) → could-not-run z jego `ExecutablePath`; hash plików `config\` użytkownika.
1. `package.ps1 -Version <v> -OutDir $tmp\pkg`.
2. `install.ps1 -Package <zip> -InstallRoot $tmp\install -TaskName MediaStation-Check-<unikat>`: exit 0; `$tmp\install\<v>\MediaStation.exe`; `config data profiles logs` istnieją w data root; żaden katalog o tych nazwach pod `$tmp`; zadanie (tylko `Get-ScheduledTask -TaskName <własna>`): jeden wyzwalacz `MSFT_TaskLogonTrigger` z `UserId` bieżącego użytkownika, jedna akcja z `Execute` = exe, `Arguments` = `--supervise`, `WorkingDirectory` = katalog wersji, `LogonType Interactive`, `ExecutionTimeLimit` `PT0S`, `Priority` 4.
3. Ponowna instalacja: `LastWriteTimeUtc` exe ustawiony na 2001-01-01, drugi `install.ps1` exit 0 z „already installed”, znacznik czasu bez zmian.
4. Bieg A: `Start-ScheduledTask`; do 60 s S = proces z exe w `$tmp\install\<v>\` i `--supervise` w `CommandLine`, C = proces z `ParentProcessId` = S i `ExecutablePath` w tym katalogu; `Get-RunEntries -ProcessId S -Msg start`: `args` = `["--supervise"]`, `version` = v, `ts` ≥ znacznik; C: `start` z `args` `[]` i `version` = v, potem `snapshotPublished` do 60 s, bez `instanceRejected`; S ma dokładnie jednego potomka (C) i nie ma modułu `WebView2Loader.dll`; `CloseMainWindow` C → S kończy się do 30 s, wpis `stop` S z `exitCode` 0, `LastTaskResult` zadania 0.
5. Bieg B: kontrola przejmuje mutex; `Start-ScheduledTask`; S `start` i `superviseChildStarted`, C `instanceRejected` i `stop{exitCode:3}`, S `stop{exitCode:3}`, `LastTaskResult` 3; mutex zwolniony.
6. Bieg C: `Start-ScheduledTask`, S i C jak w A do `snapshotPublished`; `Stop-Process` S; przez 10 s dokładnie jeden `MediaStation.exe` z `$tmp` (C) i żaden nowy wpis `start` od zabicia; potem zamknięcie C.
7. `finally`: zwolnienie mutexu, gdy trzymany; `Unregister-ScheduledTask` własnego zadania; zamknięcie, potem kill procesów z exe pod `$tmp` i ich potomków; usunięcie `$tmp` (best-effort, `Note` przy porażce); porównanie hasha `config\`.
Każdy krok dopisuje rekord do `%LOCALAPPDATA%\MediaStation\logs\install-evidence-<ts>\steps.jsonl` i wycinki logu S i C. Problemy kroku → FAIL (exit 1). Restart Windows: krok not applicable „real restart goes to the user's batch acceptance on UM760”, wypisany w werdykcie.

`-SelfTest` (bez aplikacji, zadań i prawdziwego logu): funkcje oceny biegu na fixture (poprawny bieg → brak problemów; mutacje w kodzie: brak `snapshotPublished`, `--supervise` w `args` dziecka, zła `version`, zły `ParentProcessId`, `instanceRejected` w biegu A, zły `exitCode` → po jednym problemie); funkcja preflightu na sztucznych listach procesów (pusta → wolne, exe pod `$tmp` → wolne, exe gdzie indziej → powód, mutex → powód); `install.ps1` na prawdziwym skrypcie z `-InstallRoot` w katalogu self-testu: zła nazwa zipa i brak pliku → exit 1 bez utworzenia `InstallRoot`; zip bez `MediaStation.exe` → exit 1, bez katalogu wersji i bez zadania (żaden przypadek nie dochodzi do rejestracji).

## Verification

**Commands:**
- `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` -- expected: maszyna zapisana w Implementation Notes.
- `dotnet test` (z katalogu repo) -- expected: 0 błędów, nowe testy wśród przechodzących.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/package.ps1 -Version 0.0.0-check.1 -OutDir <tmp>` -- expected: exit 0, zip i `ProductVersion` jak w AC.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-install.ps1 -SelfTest` -- expected: exit 0 w obu.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1`, `pwsh -NoProfile -File tools/check-checks-module.ps1`, `pwsh -NoProfile -File tools/check-run-entries.ps1` -- expected: exit 0 w każdym (merge check dla `tools/*.ps1`).

**E2E (fp-e2e stage):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1` na bieżącej maszynie -- expected: `VERDICT PASS`, exit 0, kroki 0–7 w `steps.jsonl`, po biegu brak zadania `MediaStation-Check-*` (`Get-ScheduledTask -TaskName 'MediaStation-Check-*'` pusty), brak procesu z exe w `$tmp`, hash `config\` bez zmian; exit 2 z powodem, gdy działa inna MediaStation (wtedy część na żywo not applicable z tym powodem).
- Restart Windows (Done when 1): not applicable w budowie; pełny restart na UM760 do zbiorczego odbioru użytkownika po inicjatywie.

**Manual checks (if no CLI):**
- Po biegu E2E: `Test-Path "$env:LOCALAPPDATA\Programs\MediaStation"` ma ten sam wynik co przed biegiem, a zadanie `MediaStation` (jeśli istnieje) nie zostało ruszone.

## Auto Run Result

Status: ready-for-dev (etap plan, próba 2, `bmad-build-auto`, route `full`, pinned; halt po planowaniu). Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-25, baseline `5e33d7ca8997e902e87bad3bdbd4ced8d02c15aa`, gałąź `ticket/11.1-tracer-bullet-install-ps1-rozpakowuje-paczke-do-2`. Kodu nie zmieniono.

Próba 1 (gałąź `ticket/11.1-tracer-bullet-install-ps1-rozpakowuje-paczke-do`, commit 5949074) zatrzymała się `blocked` na luce intencji (data root, izolacja kontroli); Winston rozstrzygnął ją w AD-17 (d582b88), więc ten plan jest napisany od nowa, a ustalenia próby 1 (`start`, `snapshotPublished`, mutex po parse) są w Code Map.

Decyzje planu (auto) są w Design Notes: wersja z nazwy zipa i `IncludeSourceRevisionInInformationalVersion=false`, kod `SuperviseChildStartFailed = 9`, ustawienia zadania (limit czasu zero, priorytet 4), bieg kontroli z mutexem trzymanym przez nią.
