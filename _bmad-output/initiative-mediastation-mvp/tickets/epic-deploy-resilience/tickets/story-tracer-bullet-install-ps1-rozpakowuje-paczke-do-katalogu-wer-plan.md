---
title: 'Tracer bullet: install.ps1 rozpakowuje paczkę do katalogu wersji, zadanie at logon uruchamia --supervise, a dziecko pokazuje ekran główny'
type: 'feature'
ticket: 1
created: '2026-11-25'
status: 'built'
baseline_revision: '5e33d7ca8997e902e87bad3bdbd4ced8d02c15aa'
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
- [x] `src/MediaStation.Core/Cli/CliArgs.cs` -- `SuperviseFlag = "--supervise"`, `CliMode.Supervise` (`LogName` `supervise`), kształt `--supervise` bez dalszych argumentów; nowa flaga w obu sprawdzeniach duplikatu; doc-komentarz: cztery kształty -- AD-2.
- [x] `src/MediaStation.Core/Cli/ExitCode.cs` -- `SuperviseChildStartFailed = 9` z opisem (supervisor nie uruchomił dziecka) -- jeden słownik kodów.
- [x] `src/MediaStation.Core/Cli/StartDecision.cs` -- rekord `Supervise`; po udanym parse `CliMode.Supervise` zwraca `Supervise` przed `tryAcquireInstance`; komentarze `Decide` i klasy poprawione -- AD-2 „supervisor nie trzyma mutexu”.
- [x] `src/MediaStation.Core/Supervise/SupervisorRun.cs` (nowy) -- czysty przebieg (AD-3): port `IChildLauncher` (`IChildProcess Start(string exePath, string workingDirectory)`, bez parametru argumentów, więc dziecko nie może dostać `--supervise`) i `IChildProcess : IDisposable` (`int Id`, `Task<int> WaitForExitAsync(CancellationToken)`); `RunAsync(launcher, log, exePath, workingDirectory, ct)` loguje `superviseChildStarted{pid}`, czeka, loguje `superviseChildExited{pid, exitCode}`, zwraca kod; wyjątek startu → `superviseChildStartFailed` (error, z wyjątkiem) i `(int)ExitCode.SuperviseChildStartFailed`; `src` wpisów `supervise` -- logika testowalna bez procesów.
- [x] `src/MediaStation.App/Supervise/SuperviseMode.cs` (nowy) -- `ProcessChildLauncher` (`ProcessStartInfo(exePath)`, `UseShellExecute=false`, bez argumentów, `WorkingDirectory`) i `Start(Application app, ILog log)`: `SupervisorRun.RunAsync` z `Environment.ProcessPath` i `AppContext.BaseDirectory` na puli wątków, potem `app.Dispatcher.BeginInvoke(() => app.Shutdown(code))`; plik nie odwołuje się do `SingleInstance`, `LoadConfig`, `ConfigDir`, `WebView2`, `ShellWindow` -- minimalny rodzic.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- gałąź `StartDecision.Supervise` zaraz po gałęzi `Exit`, przed kalibracją: `AttachStopLogging(app, log)`, `SuperviseMode.Start(app, log)`, `return` -- jedyny punkt wpięcia.
- [x] `tests/MediaStation.Core.Tests/CliArgsTests.cs`, `StartDecisionTests.cs`, `ExitCodeTests.cs` -- wiersze macierzy: parse, nadmiar, oba duplikaty, decyzja bez wywołania delegatu (licznik wywołań 0, delegat zwracający `false`), `--supervise x` jako `InvalidArguments` bez mutexu, przypięte `("SuperviseChildStartFailed", 9)`.
- [x] `tests/MediaStation.Core.Tests/SupervisorRunTests.cs` (nowy) -- fake launcher: kody 0, 6, 3, -532462766 przekazane bez zmian; exe i katalog roboczy przekazane launcherowi; wpisy w kolejności; wyjątek startu → 9 i jeden `superviseChildStartFailed`; dispose dziecka po zakończeniu.
- [x] `tests/MediaStation.Core.Tests/SuperviseModeSourceTests.cs` (nowy) -- strażnik źródła jak `CompositionRootStartupOrderTests`: `SuperviseMode.cs` nie zawiera `SingleInstance`, `LoadConfig`, `ConfigDir`, `WebView2`, `CoreWebView2`, `ShellWindow`; w `CompositionRoot.cs` gałąź `StartDecision.Supervise` leży przed `StartCalibration(` i `StartRun(` -- „bez configu i WebView2” bez uruchamiania WPF.
- [x] `tools/package.ps1` (nowy) -- `-Version <semver>` (walidacja wzorca z macierzy), `-OutDir` (domyślnie `<repo>\artifacts`, dopisać `artifacts/` do `.gitignore`): `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained -p:Version=<v> -p:IncludeSourceRevisionInInformationalVersion=false -o <OutDir>\publish-<v>`, potem `[System.IO.Compression.ZipFile]::CreateFromDirectory` do `<OutDir>\MediaStation-<v>-win-x64.zip` (zip z zawartością katalogu, bez folderu nadrzędnego; istniejący zip nadpisany); wypisuje ścieżkę zipa ostatnią linią; exit≠0 przy błędzie publish -- jedno polecenie dla 11.10.
- [x] `tools/install.ps1` (nowy) -- `-Package <zip>` (wymagany), `-InstallRoot` (domyślnie `%LOCALAPPDATA%\Programs\MediaStation`), `-TaskName` (domyślnie `MediaStation`): wersja z nazwy zipa; zachowanie wg macierzy; katalogi data rootu; zadanie wg Always; komunikaty po angielsku; exit 0/1 -- AD-13, AD-17.
- [x] `tools/check-install.ps1` (nowy) -- kontrola wg Design Notes; `-SelfTest`; funkcje oceny wspólne dla biegu i self-testu; help (`.SYNOPSIS`, `.DESCRIPTION` z listą kroków, kody wyjścia, `-SelfTest`, „restart Windows: not applicable”).
- [x] `tools/fixtures/check-install.fixture.jsonl` (nowy) -- zapisany poprawny bieg (start S z `--supervise`, start C z `[]` i wersją, `superviseChildStarted`, `snapshotPublished`, `stop` obu) plus wersja z `instanceRejected`; bez danych użytkownika.

**Acceptance Criteria:**
- Given czyste drzewo na bieżącej maszynie, when `dotnet test`, then przechodzą wszystkie testy, w tym nowe przypadki macierzy, `SupervisorRunTests` i strażnik źródła.
- Given `tools/package.ps1 -Version 0.0.0-check.1 -OutDir <tmp>`, when skrypt kończy się 0, then jest `<tmp>\MediaStation-0.0.0-check.1-win-x64.zip` z `MediaStation.exe`, `shell\index.html` i `page\runtime.js` w korzeniu zipa, a `(Get-Item <rozpakowany>\MediaStation.exe).VersionInfo.ProductVersion` to dokładnie `0.0.0-check.1`.
- Given `check-install.ps1 -SelfTest` w PowerShell 5.1 i pwsh 7, when biegnie bez aplikacji i bez zadań, then każdy przypadek ma PASS, exit 0, a jego wyjście nie nazywa żadnego zadania ani procesu użytkownika.
- Given brak działającej MediaStation i wolny mutex, when `check-install.ps1` biegnie na żywo, then kończy się `VERDICT PASS` (exit 0) z krokami z Design Notes, a po nim nie ma zadania `MediaStation-Check-*`, procesu z exe w katalogu kontroli ani katalogu `%LOCALAPPDATA%\Programs\MediaStation` (jeśli nie istniał przed), i `config\` użytkownika ma ten sam hash plików przed i po.
- Given działająca MediaStation spoza katalogu kontroli albo zajęty mutex, when `check-install.ps1` startuje, then kończy się `VERDICT could not run: <powód>` (exit 2) przed pakowaniem i niczego nie zatrzymuje.

## Implementation Notes

Etap dev, 2026-11-25, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), baseline `5e33d7ca8997e902e87bad3bdbd4ced8d02c15aa`.

Zmienione i nowe pliki:
- Core: `Cli/CliArgs.cs` (`--supervise`, `CliMode.Supervise`, `SuperviseFlag` w obu sprawdzeniach duplikatu), `Cli/ExitCode.cs` (`SuperviseChildStartFailed = 9`), `Cli/StartDecision.cs` (`Supervise` zwracane przed `tryAcquireInstance`), `Supervise/SupervisorRun.cs` (porty `IChildLauncher`/`IChildProcess`, `RunAsync`).
- App: `Supervise/SuperviseMode.cs` (`ProcessChildLauncher`, `Start` na puli wątków, `app.Shutdown(code)` przez Dispatcher), `CompositionRoot.cs` (gałąź `StartDecision.Supervise` po gałęzi `Exit`, przed kalibracją).
- Testy: `CliArgsTests`, `StartDecisionTests`, `ExitCodeTests` (nowe wiersze macierzy), `SupervisorRunTests`, `SuperviseModeSourceTests` (nowe).
- Narzędzia: `tools/package.ps1`, `tools/install.ps1`, `tools/check-install.ps1`, `tools/fixtures/check-install.fixture.jsonl`; `.gitignore` (`artifacts/`).

Decyzje i odstępstwa (2026-11-25 (auto)):
- `package.ps1` buduje zip wpis po wpisie z nazwami `/` zamiast `ZipFile.CreateFromDirectory`: Windows PowerShell 5.1 zapisuje tam `\`, a pakiet ma być identyczny, którą edycją go zbudowano (i dla workflow wpisu 10).
- `install.ps1` sprawdza zip (nazwa, plik, `MediaStation.exe` w korzeniu) przed zapisem czegokolwiek, więc zła paczka nie tworzy nawet `InstallRoot`; folder `.<v>.partial-<guid>` jest tylko dla poprawnej paczki.
- Kontrola: asercja „bez `config\ data\ profiles\ logs\` poza data rootem” sprawdza katalog wersji i `InstallRoot` (bezpośrednio), nie cały `$tmp` rekurencyjnie: publish może mieć własne podkatalogi o takich nazwach.
- Kontrola: bieg B znajduje supervisora po jego wpisie `start` (`--supervise` w `args`) w logu, nie po liście procesów, bo odrzucone dziecko kończy się w ciągu sekundy lub dwóch; pid dziecka bierze z `superviseChildStarted`.
- Kontrola: preflight nie dotyka żadnego procesu ani zadania; `MediaStation.exe` spoza `$tmp` (także z przerwanego biegu tej kontroli) to could-not-run.
- Efekt uboczny weryfikacji dev: ręczny bieg `install.ps1` do katalogu tymczasowego z zadaniem `MediaStation-Check-dev-<pid>` (usunięte) utworzył na UM760 brakujący, pusty `%LOCALAPPDATA%\MediaStation\data` (to zachowanie AD-17: „tworzy tylko brakujące katalogi”).

Wyniki weryfikacji (dev, bez aplikacji na żywo): `dotnet test MediaStation.slnx`: 4268 testów, 4267 zielonych, 1 pominięty (istniejący `Dw301_burst_measurement_opt_in`), 0 błędów. `tools/package.ps1 -Version 0.0.0-check.1` (Windows PowerShell 5.1): exit 0, zip z `MediaStation.exe`, `shell/index.html`, `page/runtime.js` w korzeniu, brak nazw z `\`, `ProductVersion` `0.0.0-check.1`. `check-install.ps1 -SelfTest`: 28 PASS, exit 0 w Windows PowerShell 5.1 i pwsh 7. `check-checks-module.ps1` i `check-run-entries.ps1`: exit 0 w obu edycjach. Ręcznie `install.ps1` na prawdziwej paczce do katalogu tymczasowego: exit 0, wyzwalacz `MSFT_TaskLogonTrigger` bieżącego użytkownika, akcja `<v>\MediaStation.exe --supervise` z katalogiem roboczym wersji, `Interactive`/`Limited`, `PT0S`, priorytet 4, `IgnoreNew`; drugi bieg: „already installed”, exe z datą 2001-01-01 nietknięty; zadanie i katalog usunięte po próbie.

## Plan Change Log

## Review Triage Log

### 2026-11-25 — Review pass
- verdicts: 33 findings — high 0, medium 5, low 20, false 8, maybe-false 0 (the 8 `false` rows are the descriptive intent-alignment items, which carry no defect; the rows below group findings that share a cause, ids as the lenses numbered them)
- findings:
  - `[low]` `[patch]` BH1 preflight exemption never matches `$tmp` — the behavior (any running MediaStation.exe, also a leftover of an earlier check run, is could-not-run) is what the plan asks; only the comment at the call was misleading. Patched: comment at the call.
  - `[low]` `[patch]` BH2 PASS text says "nothing of the user changed" while only `config\` is hashed — overclaim in the verdict text. Patched: the text says the config files are unchanged. The data-root folders the install creates are AD-17 by design (the second half of the finding is rejected).
  - `[low]` `[patch]` BH3 `Get-FolderHash` in `finally` can throw and skip the cleanup verdict — patched: try/catch turns it into a cleanup problem.
  - `[low]` `[patch]` BH4 new doc comments in Core Cli files are Polish — AGENTS.md says English for code and comments since 2026-11-07. Patched: the new members' comments are English.
  - `[medium]` `[patch]` BH5/EC2 a relative `-InstallRoot` reaches the task action and `ExtractToDirectory` unresolved — the task would start from another directory. Patched: `install.ps1` resolves it against the PowerShell location first; verified by a run with `.\ms-dev-install-<pid>`.
  - `[low]` `[reject]` BH6 version comes from the zip name only, "already installed" trusts any folder with an exe, no package hash — the name is the version by the plan (AD-13 pattern), a half-extracted folder cannot exist (partial folder + rename), the checksum is entry 10; a fix is more than a direct correction.
  - `[low]` `[reject]` BH7 `.partial-<guid>` left after a kill or power loss — pre-existing shape of any extract-then-rename; a sweep adds logic for a rare case.
  - `[low]` `[patch]` BH8 `.gitignore` `artifacts/` matches anywhere in the tree — patched to `/artifacts/`.
  - `[low]` `[reject]` BH9 thin failure-path tests (wait throws, null Process.Start, source guard substrings) — `WaitForExitAsync` only throws on cancellation and the token is `None`; `Process.Start` null maps to `Win32Exception`, which the start-failure test covers through the port; the adapter and wiring gaps are VG1.
  - `[low]` `[reject]` BH10 fire-and-forget `Task.Run`, `InvokeAsync` outside try, bare `1` — `Write` never throws (port contract) and the wait cannot throw, so the catch is unreachable in practice; a dispatcher that is shutting down means the process is already ending; `1` is the documented general-failure code.
  - `[low]` `[patch]` BH11 `package.ps1` leaves a truncated zip under the final name when zipping fails midway (same as EC4) — patched: zip is written as `<zip>.partial` and renamed at the end; checksum, sort order and a package self-test are entry 10's (rejected).
  - `[low]` `[reject]` BH12 no docs for the new mode and exit code — no document outside `_bmad-output` lists CLI modes; AD-2 already specifies `--supervise`; the matrix is the plan's.
  - `[low]` `[reject]` BH13 run C assumes Task Scheduler leaves an orphaned child alone — that is exactly what run C proves live; not a defect of the diff.
  - `[medium]` `[patch]` EC1/EC9 `config\` absent before the run and created empty by `install.ps1` makes the hash differ: false FAIL on a clean machine — patched: a folder with no files hashes as `absent`.
  - `[low]` `[patch]` EC3 `Move-Item` nests the partial folder when the version folder appears between the check and the move — patched: `[System.IO.Directory]::Move`.
  - `[low]` `[reject]` EC5 `ProcessPath` null or a post-start exception leaves exit 1 / an orphan — unreachable on Windows (`ProcessPath` is set; log writes and `WaitForExitAsync` with `None` do not throw); same as BH10.
  - `[low]` `[reject]` EC6 `Local\` mutex is per session, so a check started from another session (SSH) sees no rejection — the app itself uses `Local\` by design (AD-2) and the E2E session runs in the interactive session; a session test adds a P/Invoke. Residual risk, named in Auto Run Result.
  - `[low]` `[reject]` EC7 one process sample in the 10 s window of run C — the log's start count also covers a process that starts and exits within the window.
  - `[low]` `[reject]` EC8 cleanup force-kills without `CloseMainWindow` — runs only after a failure; the normal runs close the windows themselves.
  - `[medium]` `[patch]` VG1 the adapter that builds the child's `ProcessStartInfo` and the stop-entry order in the supervise branch have no failing test: `Arguments = "--supervise"` would make a fork loop and stay green. Patched: `SuperviseMode.CreateStartInfo` (pure) with `SuperviseStartInfoTests` in the App tests (linked source), and a source-order test for `AttachStopLogging` before `SuperviseMode.Start`.
  - `[low]` `[reject]` VG2 the bare `1` and the self-test not being in CI — repository convention: self-tests are merge checks run by hand (`fp-orchestrator.toml`).
  - `[false]` `[reject]` IA1–IA8 (intent alignment: exit-code pass-through proven through a fake, the mutex claim by `Decide` plus live runs, `start` entry from existing code, install shape proven live, surface added beyond the text, could-not-run vs not-applicable, restart only registered shape, live check not run in dev) — descriptive, no defect: the live parts are the E2E stage's by the plan; `package.ps1`, exit code 9 and run C are named in the plan; the restart goes to the batch acceptance.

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

### Etap dev (próba 2), 2026-11-25, UM760 (MEDIASTATION, F7BSI, EliteMini Series)

Status: built. Review `thorough` (4 soczewki, jedna runda): 33 uwagi; 10 grup poprawek (patch) wykonanych (3 grupy medium, 7 low), 0 odroczonych, reszta odrzucona z powodem w Review Triage Log. Poprawki z przeglądu: `install.ps1` rozwiązuje względny `-InstallRoot` i używa `Directory.Move`; `package.ps1` zapisuje zip jako `.partial` i zmienia nazwę; `check-install.ps1` (hash pustego `config\` = `absent`, try/catch w sprzątaniu, tekst werdyktu, komentarz preflightu); `SuperviseMode.CreateStartInfo` z testem (dziecko bez argumentów) i test kolejności `AttachStopLogging` przed `SuperviseMode.Start`; komentarze nowych członków po angielsku; `.gitignore` `/artifacts/`.

Zaimplementowano: tryb `--supervise` (parser, `StartDecision.Supervise` przed mutexem, `ExitCode.SuperviseChildStartFailed = 9`, `SupervisorRun` w Core, `SuperviseMode` w App, gałąź w `CompositionRoot`), `tools/package.ps1`, `tools/install.ps1`, `tools/check-install.ps1` z `-SelfTest` i fixture. Lista plików w Implementation Notes.

Weryfikacja (dev, po poprawkach): `dotnet test MediaStation.slnx`: 4270 testów, 4269 zielonych, 1 pominięty (istniejący), 0 błędów. `tools/package.ps1 -Version 0.0.0-check.1` (Windows PowerShell 5.1): exit 0, zip z `MediaStation.exe`, `shell/index.html`, `page/runtime.js` w korzeniu, bez `\` w nazwach, `ProductVersion` `0.0.0-check.1`. `check-install.ps1 -SelfTest`: 28 PASS, exit 0 w 5.1 i pwsh 7. `check-checks-module.ps1`, `check-run-entries.ps1`: exit 0 w obu edycjach. Ręczny `install.ps1` na prawdziwej paczce do katalogu tymczasowego (także ze względnym `-InstallRoot`) z zadaniem `MediaStation-Check-dev-<pid>`: exit 0, kształt zadania zgodny (wyzwalacz at logon bieżącego użytkownika, `<v>\MediaStation.exe --supervise`, katalog wersji, Interactive/Limited, PT0S, priorytet 4, IgnoreNew), drugi bieg „already installed”; zadanie i katalog usunięte. Audyt macierzy: wiersze parse, nadmiar, duplikat, decyzja, kod dziecka i start dziecka padł pokryte testami Core (uruchomione, zielone); wiersze instalacji: zła nazwa, brak pliku i zip bez exe w self-teście; „Instalacja” i „Ta sama wersja” ręcznie jak wyżej oraz w E2E (`check-install.ps1` na żywo).

Nie wykonano w dev (etap `fp-e2e`): `tools/check-install.ps1` na żywo (kroki 0–7) i `## E2E checks`. Restart Windows: not applicable w budowie, idzie do zbiorczego odbioru użytkownika na UM760.

Ryzyka resztkowe: `Local\` mutex jest per sesja, więc kontrola uruchomiona z innej sesji niż interaktywna (np. SSH) może dać fałszywe FAIL w biegu B (E2E biegnie w sesji interaktywnej); zadanie at logon sprawdzane ręcznym `Start-ScheduledTask`, nie prawdziwym logowaniem; ręczna próba `install.ps1` w dev utworzyła na UM760 brakujący, pusty `%LOCALAPPDATA%\MediaStation\data` (zachowanie AD-17).

Follow-up review recommended: false. Poprawki: 3 medium (względny `-InstallRoot`, pusty `config\` w haszu, test dziecka bez argumentów), żadna nie ma niezweryfikowanego ryzyka: pierwsze dwie sprawdzone ręcznym biegiem, trzecia testem; zmieniony kod `src/` to tylko wydzielona `CreateStartInfo`.

## E2E checks

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series). HEAD: `22f0eedef2bf5760f1b416f8f7ed9296a2c6b6e8`. Czas: 2026-11-25, 09:09 (czas lokalny), etap `fp-e2e`, próba 1. Stan przed biegiem: brak procesu MediaStation, brak zadań z `MediaStation` w nazwie, brak `%LOCALAPPDATA%\Programs\MediaStation`.

| Scenariusz | Polecenie / działanie | Wynik | Dowód |
|---|---|---|---|
| Cała kontrola na żywo, kroki 0-7 (preflight, pakowanie, instalacja, ponowna instalacja, bieg A, bieg B z mutexem trzymanym przez kontrolę, bieg C z zabitym supervisorem, sprzątanie) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1`, exit 0, `VERDICT PASS` | pass | `%LOCALAPPDATA%\MediaStation\logs\install-evidence-20261125080903\` (`steps.jsonl`: 7 kroków pass; `run-A-supervisor.jsonl`, `run-A-child.jsonl`, `run-B-*.jsonl`, `install-output.txt`, `package-output.txt`) |
| Bieg A: zadanie startuje supervisora (`--supervise`), jedno dziecko bez argumentów, `snapshotPublished`, brak mutexu u supervisora, zamknięcie dziecka daje `stop` 0 i `LastTaskResult` 0 | krok 4 kontroli (supervisor pid 8452, dziecko pid 15024) | pass | `run-A-*.jsonl` |
| Bieg B: mutex trzymany, dziecko `instanceRejected` + `stop{exitCode:3}`, supervisor przekazuje 3, `LastTaskResult` 3 | krok 5 | pass | `run-B-*.jsonl` |
| Bieg C: zabity supervisor, dziecko zostaje jedno przez 10 s, brak nowego `start` | krok 6 | pass | `steps.jsonl` |
| Instalacja i ponowna instalacja („already installed”, exe nietknięty) | kroki 2-3 | pass | `install-output.txt` |
| Stan po biegu: brak zadania `MediaStation-*`, brak procesu MediaStation, brak katalogu w `ms-check-install-*` pod Temp, `Programs\MediaStation` nie istnieje, hash 7 plików `config\` bez zmian (przed i po te same) | `Get-ScheduledTask`, `Get-Process`, `Test-Path`, `Get-FileHash` | pass | wyjście poleceń po biegu |
| Restart Windows (Done when 1) | nie wykonano | not-applicable | prawdziwy restart idzie do zbiorczego odbioru użytkownika na UM760 |

Gałęzie, które nie zaszły na żywo: preflight z powodem could-not-run (inna MediaStation, mutex zajęty z zewnątrz) i ścieżki błędów instalatora (zła paczka) nie wystąpiły w biegu na żywo; pierwsze pokrywa self-test (dev), drugie self-test i testy. Zadanie uruchamiane `Start-ScheduledTask`, nie prawdziwym logowaniem.

E2E verdict: pass
