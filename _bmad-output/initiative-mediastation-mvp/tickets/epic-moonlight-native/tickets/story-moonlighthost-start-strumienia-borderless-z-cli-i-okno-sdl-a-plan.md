---
title: 'MoonlightHost: start strumienia borderless z CLI i okno SDL_app'
type: 'feature'
ticket: '3'
created: '2026-11-24'
status: 'built'
baseline_revision: '1663f1eca192cb7386425f4236acf20f6c0fc6af'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred:
  - summary: >-
      Stop that lands between the Stopping check and the AppWindowAttached post makes MoonlightHost (and NativeAppHost) report an attach after the exit.
    evidence: |-
      Same design as NativeAppHost from ticket 10.1: Hwnd and the two posts are not under _gate. The window is milliseconds wide and the Orchestrator ignores AppWindowAttached outside Starting, but a fix touches both hosts.
    location: >-
      src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs StartCoreAsync
    severity: low
  - summary: >-
      A graceful exit of the Moonlight root after WM_CLOSE may leave child processes of the client alive.
    evidence: |-
      Unverified: it is not known whether Moonlight spawns children that outlive the root. The E2E check (no Moonlight process after Zamknij, check-moonlight-host.ps1 M1) settles it.
    location: >-
      src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs StopSessionAsync
    severity: medium (unverified)
  - summary: >-
      MoonlightCli.CommandLineMatches accepts an app name that is a word prefix of another app name.
    evidence: |-
      Moved unchanged from the harness; used only by ticket 10.7 (adopting a live client), where it must be tightened.
    location: >-
      src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs CommandLineMatches
    severity: low
---

Maszyna planu: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), sprawdzone poleceniem z AGENTS.md 2026-11-24. Na niej: `C:\Program Files\Moonlight Game Streaming\Moonlight.exe` 6.2.0.0, host `alder` z `apps.json` odpowiada na 47989, monitor 3840×2160 @ 60 Hz.

<intent-contract>

## Intent

**Problem:** Kafelek `moonlight` ma host tylko z `MEDIASTATION_DEV_HARNESS=1` (`DevHarnessHostPort`), bez zmiennej kończy w `Unavailable`. Puste `host` i `app` przechodzą walidację, a wiązanie zbioru typów z hostem w `CompositionRoot` pilnuje tylko test tekstu źródła (DW-282).

**Approach:** Nowy produkcyjny `MoonlightHost` w `Hosts/Moonlight` startuje `Moonlight.exe stream <host> <app> --display-mode borderless --mute-on-focus-loss` i dołącza okno klasy `SDL_app` z drzewa procesu (DW-47). `HostSelection` daje go zawsze, a harness i odczyt zmiennej znikają z kodu App. Walidacja odrzuca puste `host`, `app` i `moonlightExe`. Orchestrator powstaje w `HostSelection.CreateOrchestrator` i ma test zachowania. Do tego kontrola na żywo `tools/check-moonlight-host.ps1`.

## Boundaries & Constraints

**Always:**
- Host wykonuje i raportuje fakty (AD-4): metody portu nie blokują (`Task.Run`), żaden wyjątek nie przechodzi przez port, host sam nie wynosi okna (AD-15). `ProcessExited` idzie najwyżej raz na proces (DW-58, wzór `NativeAppHost`).
- Okno: widoczne, bez właściciela, klasa dokładnie `SDL_app`, proces z drzewa korzenia. Służy do tego `WindowTreePicker.FindInTree(..., MoonlightCli.StreamWindowClass)` i `WindowWait.FindWindow`, bez kopii.
- Ścieżka klienta (decyzja 2026-11-24 (auto)): nowe pole `settings.json` `moonlightExe` (konfiguracja w danych, AD-11). Brak albo `null` oznacza domyślną instalację `%ProgramFiles%\Moonlight Game Streaming\Moonlight.exe`. Istnienie pliku sprawdza App przy `StartApp`, nie walidacja, bo Core nie dotyka dysku (AD-3).
- Dziecko dostaje katalog roboczy = folder `exe` i środowisko bez zmiennych `MEDIASTATION_*` (reguła harnessu, bug 5.8).
- `adopted` idzie tylko do wpisu logu `appWindowAttached`, rekord faktu się nie zmienia (DW-191; tak samo w 10.1).
- Nowy kod i komentarze po angielsku. Komunikaty walidacji po polsku, w stylu sąsiedniego kodu („host nie może być pusty”).

**Never:**
- Nie zmieniać `Messages.cs`, `AppCommands.cs`, `IWindowApi`, `IAppHostPort` ani zachowania `NativeAppHost`. W `NativeAppHost` wolno tylko poprawić komentarz klasy, który odsyła do usuwanego `DevHarnessHostPort` (reguła DW-58).
- Nie przełączać trybu monitora i nie dodawać argumentów rozdzielczości ani FPS (S11, AD-5).
- Nie robić rzeczy z innych wpisów epiki: `quit` z limitem 30 s (6), adopcji żywego Moonlighta w `ProbeExisting` (7), czytelnego stanu przy braku klienta albo nieosiągalnym hoście (4), Home i wyciszenia (5).
- Kontrola na żywo nie używa `taskkill` na cudzych procesach i nie zmienia `settings.json`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Start | `StartApp` wpisu `{host, app}`, klient istnieje | `Process.Start(exe)`, `ArgumentList` = `stream`, host, app, `--display-mode`, `borderless`, `--mute-on-focus-loss`; `UseShellExecute=false`, katalog = folder `exe`, bez `MEDIASTATION_*`; wpis `appLaunch {appId, commandLine, args, workingDirectory, removedEnvironment, pid}` | — |
| Okno ładowania | drzewo ma najpierw widoczne okno Qt (`Qt6…QWindowIcon`), potem `SDL_app` | dołączone okno `SDL_app`: `appWindowAttached {appId, hwnd, class: SDL_app, rootPid, adopted:false}`, `AppWindowAttached`, `CommandCompleted` | — |
| Okna pomocnicze | `SDL_app` z właścicielem albo niewidoczne, potem właściwe | pominięte, wybrane właściwe | — |
| Brak wpisu / klienta / startu | nieznany `appId`; brak pliku klienta; `Process.Start` rzuca albo daje `null` | warn `moonlightStartFailed {reason: unknownApp / clientNotFound (+ path) / processStartFailed}`, `CommandFailed(Unexpected)` | sesja zdjęta |
| Brak okna strumienia | 20 s bez `SDL_app` (np. nieistniejący host); proces wychodzi przed oknem | kill drzewa, warn `moonlightStartFailed {reason: windowTimeout / exitedBeforeWindow, failedStage, moonlightLogHints, windows}`, `CommandFailed(WindowNotFound)`; Orchestrator → `Failed` | bez `ProcessExited`, bez zawieszenia |
| Stop | żywa sesja | `WM_CLOSE` do dołączonego `hwnd`, do 5 s na wyjście korzenia, potem `KillTree` i do 5 s (`processKillTimedOut` warn); `appStopped {appId, cmdId, graceful}`, `processExited {cause: stop}`, `ProcessExited`, `CommandCompleted` (zastępczo do wpisu 6) | brak sesji: `ProcessExited` + `CommandCompleted` |
| Wyjście samo | proces kończy się po dołączeniu | `processExited {cause: exit}`, `ProcessExited` raz; Stop po nim loguje `exitAlreadyReported` | — |
| Probe | własna żywa sesja z oknem / brak sesji | ponowny `AppWindowAttached` / cisza (adopcja to wpis 7) | — |
| Renew, `SendPage*` | dowolne | cisza | — |
| Walidacja `apps.json` | `host` albo `app` = `""` / `"   "` | `ConfigError` `$.apps[i].host` „host nie może być pusty”, `$.apps[i].app` „app nie może być pusty” | ekran błędu |
| Walidacja `settings.json` | `moonlightExe` = `"  "` / ścieżka względna; brak pola / `null` / ścieżka bezwzględna | błąd `$.moonlightExe` („moonlightExe nie może być pusty” / „moonlightExe musi być pełną ścieżką do Moonlight.exe”); poprawne | ekran błędu |

</intent-contract>

## Code Map

- `src/MediaStation.App/Hosts/Native/NativeAppHost.cs` -- wzór hosta: sesja przed startem, `WaitForWindow` na `TimeProvider`, `WatchExit`, DW-58 (`_exitsReported`, `exitAlreadyReported`), `StopSessionAsync` (`WM_CLOSE` → grace → `KillTree` → `processKillTimedOut`), `FailWith`, `LogAttached`. Kopiuj strukturę. Zachowania nie zmieniaj, wolno tylko poprawić komentarz (patrz Never).
- `src/MediaStation.App/Hosts/DevHarness/HarnessMoonlight.cs` -- czyste helpery Moonlighta: `StreamWindowClass`, `BuildArguments`, `BuildLaunch`/`Apply`/`EnvironmentToRemove`, `ClassifyStage`/`TimeoutDiagnostics`/`LogHints`/`LatestLogFile`, `CommandLineMatches`/`MatchingRoots` (zostają dla wpisu 7). Tylko na potrzeby badania 5.8: `ExeEnvVarName`, `ManualLaunch`, `Differences`, `DescribeEnvironment`.
- `src/MediaStation.App/Hosts/DevHarness/DevHarnessHostPort.cs` -- harness do usunięcia. Z niego bierzemy `ReadMoonlightLogLines` (plik `%TEMP%\Moonlight-*.log`) i opis okien drzewa w diagnostyce timeoutu (`LogStage`, bez `TitleOf` i P/Invoke).
- `src/MediaStation.App/Hosts/HostSelection.cs` -- `HostChoice`, `For`, `HostedTypes`, `BuildHosts`, `IsEnabled`, `DevHarnessEnvVar`.
- `src/MediaStation.App/CompositionRoot.cs:287-309,469-501` -- `harnessValue`, `new CoreOrchestrator(..., HostSelection.HostedTypes(harnessValue))`, `BuildHosts`, `CreateHarnessHost` (usunąć), `CreateNativeHost` (wzór `CreateMoonlightHost`), `CreateWebHost` loguje `browserHostEnabled` (wzór `moonlightHostEnabled`).
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs:170` -- konstruktor `(LoadedConfig, TimeProvider, IForegroundLookup?, IReadOnlySet<AppType>?)`.
- `src/MediaStation.Core/Config/Settings.cs`, `ConfigValidation.cs:299-301` (gałąź `MoonlightApp`), `:560-590` (reguły `settings`), `CheckTitleAndIcon` jako wzór pustej wartości. `AppsConfig.cs` bez zmian.
- `tests/MediaStation.Core.Tests/NativeAppHostTests.cs` -- rig (`FakeProcess`, `FakeWindows`, `RecordingLog`, `FakeTimeProvider`) jako wzór `MoonlightHostTests`.
- `tests/MediaStation.Core.Tests/DevHarnessTests.cs` -- testy helperów (przenieść), `DevHarnessHostPortTests.cs` -- do usunięcia.
- `tests/MediaStation.Core.Tests/HostSelectionTests.cs`, `OrchestratorUnavailableTests.cs:12-13,113-150`, `OrchestratorLoopTests.cs:1093`, `CompositionRootStartupOrderTests.cs:60-82` -- biorą zbiór z `HostSelection.HostedTypes(harnessValue)` albo regexami pilnują wiązania. `MediaStation.Core.Tests.csproj:83-87` -- linki plików.
- `tools/check-native-tracer.ps1` -- wzór nowej kontroli: generowany `apps.json` z kopią i przywróceniem w `finally` (`$hadApps` przed zapisem), `Wait-ForegroundLock`, exit 0/1/2, AppMenu przez long-press OK (`timing.longPressMs` z `input.json` + 300), Down, OK, `Save-Evidence`.
- `tools/check-home-s10.ps1:60-80,449-535,874-920,1370-1404` -- cel `moonlight` oczekuje dziś `devHarnessEnabled{type:Moonlight}` x1 i `MEDIASTATION_HARNESS_MOONLIGHT`. Zmienną `MEDIASTATION_DEV_HARNESS=1` ustawia dla każdego celu, także `web`, i to zostaje. `tools/check-moonlight-return.ps1:6-30,160-190,255-270` (regresja 5.8/DW-47) robi to samo. `tools/check-checks-module.ps1:273` -- lista `$foregroundChecks`. `tools/MediaStation.Checks.psm1:639` -- eksport helperów.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Config/Settings.cs`, `ConfigValidation.cs` -- `public string? MoonlightExe { get; init; }` (null = domyślna instalacja). Walidacja: niepuste i `Path.IsPathFullyQualified` dla nie-null `moonlightExe`, niepuste `host` i `app` w gałęzi `MoonlightApp` (komunikaty z macierzy). Pokrywa F18 dla `moonlight` i AD-11.
- [x] `src/MediaStation.App/Hosts/DevHarness/HarnessMoonlight.cs` → `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` (`git mv`) -- `internal static class MoonlightCli`, namespace `MediaStation.App.Hosts.Moonlight`. Usunąć `ExeEnvVarName`, `ManualLaunch`, `Differences`, `DescribeEnvironment`. Dodać `DefaultExecutable(string programFiles)` = `<programFiles>\Moonlight Game Streaming\Moonlight.exe` i `ResolveExecutable(string? configured, string programFiles, Func<string,bool> exists)`: `configured ?? DefaultExecutable(...)`, `null`, gdy plik nie istnieje. Dodać też `ReadClientLogLines()` przeniesione z harnessu. Zmienione i nowe składowe po angielsku -- helpery zostają jednym źródłem.
- [x] `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` -- `internal sealed class MoonlightHost : IAppHostPort`, `Src = "host"`, zachowanie według macierzy. Seamy w konstruktorze: `ILog`, `post`, `IReadOnlyDictionary<string, MoonlightApp>`, `IWindowApi`, `parentMap`, `Func<string?> clientExe`, `Func<IEnumerable<string>> environmentNames`, `Func<ProcessStartInfo, IBrowserProcess?> startProcess`, `Func<long,bool> postClose`, `Func<IReadOnlyList<string>> clientLogLines`, `TimeProvider`. Stałe: okno 20 s, grace 5 s, kill 5 s, odpytywanie 100 ms. Pole `windows` w diagnostyce to `hwnd/pid/class/visible/owner` okien drzewa, bez tytułów -- produkcyjny host Moonlighta (AD-5, AD-11, DW-47).
- [x] `src/MediaStation.App/Hosts/DevHarness/DevHarnessHostPort.cs` -- usunąć, razem z pustym folderem `Hosts/DevHarness` -- harness nie ma już ścieżki wyboru.
- [x] `src/MediaStation.App/Hosts/HostSelection.cs` -- `HostChoice { Browser, Moonlight, Native, Missing }`, `For(AppType)` bez parametru zmiennej (`Moonlight => HostChoice.Moonlight`), `HostedTypes()`, `BuildHosts<T>(browser, moonlight, native, missing)`. Nowe `CreateOrchestrator(LoadedConfig, TimeProvider, IForegroundLookup?)` = `new Orchestrator(config, time, lookup, HostedTypes())`. Usunąć `IsEnabled` i `DevHarnessEnvVar`, poprawić dokumentację. Zbiór i mapa idą z jednej funkcji, a Orchestrator z jednej fabryki (DW-282).
- [x] `src/MediaStation.App/CompositionRoot.cs` -- usunąć odczyt `MEDIASTATION_DEV_HARNESS`, `CreateHarnessHost` i `using ...DevHarness`. Orchestrator przez `HostSelection.CreateOrchestrator(config, time, foregroundLookup)`. `CreateMoonlightHost(log, config, time, loop.Post)`: wpisy `OfType<MoonlightApp>()`, `Win32WindowApi`, `Win32ProcessSnapshot.ParentMap`, `() => MoonlightCli.ResolveExecutable(config.Settings.MoonlightExe, Environment.GetFolderPath(SpecialFolder.ProgramFiles), File.Exists)`, nazwy z `Environment.GetEnvironmentVariables()`, `Process.Start` → `ProcessBrowserProcess`, `WindowClose.Post`, `MoonlightCli.ReadClientLogLines`, `time`. Wpis info `moonlightHostEnabled {apps, clientExe}` (ścieżka po rozwiązaniu albo `null`) -- podłączenie.
- [x] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` (nowy) -- rig jak w `NativeAppHostTests`, każdy wiersz macierzy hosta: argumenty CLI i katalog, `removedEnvironment` z `MEDIASTATION_*` i bez `PATH`, pominięcie okna Qt i okna `SDL_app` z właścicielem albo niewidocznego, `class`/`rootPid`/`adopted:false` w logu, `unknownApp`/`clientNotFound`/`processStartFailed`, `windowTimeout` z `failedStage: handshake` przy samym oknie Qt i `exitedBeforeWindow` (kill, `WindowNotFound`, bez `ProcessExited`), Stop łagodny / po grace / kill timed out, wyjście samo i Stop po nim (`exitAlreadyReported`), Probe z własną sesją i cisza bez niej, Renew/`SendPage*` ciche, wyjątek seamu nie przechodzi przez port.
- [x] `tests/MediaStation.Core.Tests/DevHarnessTests.cs` → `MoonlightCliTests.cs` (`git mv`); usunąć `DevHarnessHostPortTests.cs` -- bez testów usuniętych helperów; nowe testy `DefaultExecutable` i `ResolveExecutable` (skonfigurowana, domyślna, brak pliku); csproj: linki `MoonlightCli.cs`, `MoonlightHost.cs` zamiast dwóch plików harnessu.
- [x] `tests/MediaStation.Core.Tests/HostSelectionTests.cs` -- `For(Moonlight) == Moonlight`, `For(Web) == Browser`, `For(Native) == Native`; `HostedTypes()` = {Web, Moonlight, Native} i równe typom, którym `BuildHosts` daje fabrykę inną niż `missing`, a każda fabryka idzie raz. Test zachowania DW-282: Orchestrator z `CreateOrchestrator` z kafelkami `netflix`, `moonlight-pc`, `plex` daje na `LaunchApp` każdego z nich `Starting` i `StartApp`, nie `Unavailable`. Test źródła: żaden plik `src/MediaStation.App/**/*.cs` nie zawiera `MEDIASTATION_DEV_HARNESS`, więc wynik jest ten sam przy zmiennej ustawionej i bez niej.
- [x] `tests/MediaStation.Core.Tests/OrchestratorUnavailableTests.cs`, `OrchestratorLoopTests.cs`, `CompositionRootStartupOrderTests.cs` -- testy `Unavailable` dostają jawny zbiór `{Web, Native}` zamiast `HostedTypes(harnessValue)`, bo mechanizm AD-10 zostaje jako siatka. Testy harnessu zastąpić przez „`moonlight-pc` ze zbiorem produkcyjnym startuje”. Regexy `CompositionRoot`: `HostSelection.CreateOrchestrator(config, time, foregroundLookup)` przed adapterami, `BuildHosts<IAppHostPort>(` z `CreateMoonlightHost(log, config, time, loop.Post)`, brak `CreateHarnessHost` -- testy idą za nowym wiązaniem.
- [x] `tests/MediaStation.Core.Tests/ConfigValidationTests.cs` -- `host`/`app` `""` i `"   "` dają po jednym błędzie z komunikatem; `moonlightExe` biały i względny dają błąd `$.moonlightExe`, a brak, `null` i `C:\x\Moonlight.exe` przechodzą.
- [x] `tools/MediaStation.Checks.psm1` -- `Get-MoonlightClientPath -ConfigDir`: `moonlightExe` z `settings.json`, gdy jest niepuste, inaczej `$env:ProgramFiles\Moonlight Game Streaming\Moonlight.exe`; eksport. Kontrole rozwiązują klienta jak produkt.
- [x] `tools/check-home-s10.ps1`, `tools/check-moonlight-return.ps1` -- cel `moonlight` i kontrola 5.8 bez `MEDIASTATION_HARNESS_MOONLIGHT`: klient z `Get-MoonlightClientPath`, powód n/a „Moonlight.exe not found: <path>”. Oczekiwane są zero wpisów `devHarnessEnabled` (każdego typu) i jedno `moonlightHostEnabled`; `appLaunch` z `src=host` i `appWindowAttached` z `class=SDL_app`. `check-home-s10` dalej ustawia `MEDIASTATION_DEV_HARNESS=1` dla każdego celu. Poprawić nagłówki i przypadki `-SelfTest` (874-920), żeby kontrole nie czerwieniały na produkcyjnym hoście.
- [x] `tools/check-moonlight-host.ps1` (nowy) + `tools/check-checks-module.ps1` (`$foregroundChecks`) -- kontrola E2E, nagłówek jak w innych `check-*`. Najpierw `Wait-ForegroundLock`. Could-not-run (exit 2), gdy działa MediaStation albo Moonlight. Klient z `Get-MoonlightClientPath`, a jego brak to exit 2. Host i aplikacja: `-MoonlightHost`/`-MoonlightApp`, domyślnie z pierwszego wpisu `moonlight` w prawdziwym `apps.json`. `MEDIASTATION_DEV_HARNESS=1` ustawione na cały przebieg, a w logu każdego przebiegu zero `devHarnessEnabled` i jedno `moonlightHostEnabled` (AC 2). Tryb monitora (`Win32_VideoController`: rozdzielczość i częstotliwość) zapisany przed startem i porównywany później. **M1** (pomijany z powodem `M1 not applicable: <reason>`, gdy host nie odpowiada na `-SunshinePort` 47989): OK, czekanie do 45 s na `appWindowAttached`, potem AC 3; Home, long-press OK, Down, OK („Zamknij”), potem AC 4. **M2:** kafelek z hostem `mediastation-no-such-host.invalid`, OK, potem AC 5. Generowany `apps.json` kopiowany i przywracany w `finally`. Dowody w `Save-Evidence` (zrzut `m1-stream.png`, `measurements.jsonl`). Exit 0/1/2 -- powtarzalny E2E tego wpisu.

**Acceptance Criteria:**
- Given `apps.json` z wpisem `moonlight` o `host` albo `app` pustym lub z samych spacji, albo `settings.json` z `moonlightExe` białym lub względnym, when MediaStation ładuje konfigurację, then shell pokazuje ekran błędu z polem z macierzy, a host nie dostaje `StartApp`.
- Given zbudowana aplikacja, when Orchestrator dostaje `LaunchApp` kafelka `moonlight` przy `MEDIASTATION_DEV_HARNESS=1` i bez niej, then stan to `Starting` z `StartApp` do `MoonlightHost`, a log nie ma `devHarnessEnabled` i ma jedno `moonlightHostEnabled`.
- Given UM760 z działającym `alder` (Sunshine 47989), bez MediaStation i Moonlighta, when `tools/check-moonlight-host.ps1` naciska OK na kafelku, then log ma jedno `appLaunch` z argumentami `stream <host> <app> --display-mode borderless --mute-on-focus-loss` i jedno `appWindowAttached` z `class: SDL_app`, `adopted:false` i `rootPid` = `pid` z `appLaunch`. Okno o tym `hwnd` ma klasę `SDL_app`, jest na pierwszym planie i nie ma `WS_CAPTION` ani `WS_THICKFRAME`. Rozdzielczość i częstotliwość monitora 5 s po dołączeniu są takie same jak przed startem.
- Given ten przebieg po Home, when kontrola wybiera „Zamknij” w AppMenu, then log ma `appStopped`, `processExited {cause: stop}` i `appStateChanged` przez `stopping` do `notRunning`, nie ma procesu Moonlight, a tryb monitora jest taki jak przed startem.
- Given kafelek z hostem `mediastation-no-such-host.invalid`, when kontrola naciska OK, then w ciągu 60 s log ma warn `moonlightStartFailed` z `reason` `windowTimeout` albo `exitedBeforeWindow` i `appStateChanged` `starting>failed`. Nie ma `appWindowAttached` ani procesu Moonlight, a MediaStation żyje i publikuje snapshot.

## Implementation Notes

Maszyna: **UM760** (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). Etap dev: bez uruchamiania aplikacji i kontroli na żywo (to etap E2E).

- **Config.** `Settings.MoonlightExe` (`string?`), walidacja w `ConfigValidation`: biały => „moonlightExe nie może być pusty”, niepełna ścieżka => „moonlightExe musi być pełną ścieżką do Moonlight.exe”. Odstępstwo od planu: Core nie używa `System.IO.Path` (AD-3, `CoreBoundaryTests`), więc „pełna ścieżka” to wzorzec (dysk `X:\` albo `X:/`, albo UNC), a nie `Path.IsPathFullyQualified`. `host` i `app` puste lub z samych spacji dają błędy `$.apps[i].host` i `$.apps[i].app`.
- **`MoonlightCli`** (`git mv` z `HarnessMoonlight`, przepisany na angielski): usunięte `ExeEnvVarName`, `ManualLaunch`, `Differences`, `DescribeEnvironment`; dodane `DefaultExecutable`, `ResolveExecutable(configured, programFiles, exists)` i `ReadClientLogLines`. Skonfigurowana ścieżka, której plik nie istnieje, nie cofa się do domyślnej instalacji (test).
- **`MoonlightHost`**: kopia struktury `NativeAppHost`. Odstępstwo od planu w seamach: zamiast `Func<string?> clientExe` host dostaje `Func<string?> configuredExe`, `programFiles` i `Func<string,bool> fileExists`, żeby `clientNotFound` mógł zalogować `path` (skonfigurowany albo domyślny) przez `MoonlightCli`. `Process.Start`, które rzuca, daje `processStartFailed` z polem `error` (macierz: „rzuca albo daje null”), a nie `moonlightCommandFailed`; wyjątek innego seamu (np. nazw środowiska) to `moonlightCommandFailed` i `CommandFailed(Unexpected)`. Diagnostyka (`failedStage`, `moonlightLogHints`, `windows` bez tytułów) jest zbierana przed `KillTree`, dla `windowTimeout` i `exitedBeforeWindow`, nie dla `stoppedDuringStart`.
- **`HostSelection`**: `For(AppType)`, `HostedTypes()`, `CreateOrchestrator(config, time, lookup)` i `BuildHosts(browser, moonlight, native, missing)`; `DevHarnessEnvVar` i `IsEnabled` usunięte. `CompositionRoot`: `CreateMoonlightHost` loguje `moonlightHostEnabled {apps, clientExe}` (ścieżka po rozwiązaniu albo `null`).
- **Usunięte:** `Hosts/DevHarness/DevHarnessHostPort.cs` (606 linii) i `DevHarnessHostPortTests.cs`. `rg` po `src` na `MEDIASTATION_DEV_HARNESS|DevHarness|HarnessMoonlight|MEDIASTATION_HARNESS_MOONLIGHT` nic nie znajduje. Poprawione komentarze `NativeAppHost`, `WindowTreePicker`, `WindowWait`, `MissingWebTextSink`, które odsyłały do harnessu.
- **Testy:** `MoonlightHostTests` (29 metod, z teoriami), `MoonlightCliTests` (po przeniesieniu), `HostSelectionTests` (w tym test zachowania DW-282: `CreateOrchestrator` daje `Starting` i `StartApp` dla `netflix`, `moonlight-pc`, `plex`; test źródła na brak `MEDIASTATION_DEV_HARNESS` w `src/MediaStation.App`), `ConfigValidationTests` (host/app, `moonlightExe`; lista pól schematu settings zyskała `moonlightExe`), `CompositionRootStartupOrderTests` (regex idzie za `CreateOrchestrator` i `CreateMoonlightHost`), `OrchestratorUnavailableTests` i `OrchestratorLoopTests` (jawny zbiór `{Web, Native}`).
- **Narzędzia:** `Get-MoonlightClientPath` w `MediaStation.Checks.psm1` (z przypadkami w `check-checks-module.ps1`); `check-home-s10.ps1` i `check-moonlight-return.ps1` bez `MEDIASTATION_HARNESS_MOONLIGHT` (zero `devHarnessEnabled`, jedno `moonlightHostEnabled` przy zmiennej `=1`); nowy `check-moonlight-host.ps1` z `-SelfTest` (logika werdyktu na spreparowanych wpisach) i z wpisem na liście `$foregroundChecks`. Kontroli na żywo nie uruchamiano (etap E2E).

## Plan Change Log

## Review Triage Log

### 2026-11-24 — Review pass
- verdicts: 33 findings — high 0, medium 5, low 22, false 5, maybe-false 1
- Uwaga: Edge Case Hunter i Verification Gap przerwał limit użycia (HTTP 429); oba uruchomiono ponownie i dały pełne raporty. Pierwszy, urwany raport Edge Case Huntera odrzucono.
- findings:
  - Blind Hunter
    - `[low]` `[reject]` Plan sam sobie przeczy (status, stary Auto Run Result, brak dowodów) — Auto Run Result i status są przepisywane w Finalize tego przebiegu, dowody są w Implementation Notes i poniżej; poprawka to edycja planu.
    - `[low]` `[defer]` Wyścig Stop między sprawdzeniem `Stopping` a wysłaniem `AppWindowAttached` (to samo: Edge Case 1) — realne, ale to ten sam projekt co w `NativeAppHost` z 10.1 (okno rzędu milisekund, Orchestrator w `Stopping` ignoruje `AppWindowAttached`); naprawa dotyka obu hostów, więc do wpisu 12 (Refactor sweep). Zapisane w `deferred`.
    - `[low]` `[reject]` `File.Exists` przy starcie na ścieżce UNC może zablokować start — plan wprost każe logować `clientExe` po rozwiązaniu; ścieżka UNC do klienta w telewizyjnym HTPC jest mało prawdopodobna, a naprawa to asynchroniczny log.
    - `[low]` `[reject]` Słaba walidacja `moonlightExe` (katalog, brak `.exe`) i `host`/`app` zaczynające się od `-` — macierz planu określa dokładnie które walidacje; błąd daje `clientNotFound` albo timeout z diagnostyką, nie zawieszenie.
    - `[low]` `[reject]` `Get-MoonlightClientPath` dla pustego `moonlightExe` zwraca domyślną ścieżkę, a produkt odrzuca config — przy odrzuconym configu produkt się nie uruchomi, więc kontrola nie dojdzie do startu; poprawka to guard bez korzyści.
    - `[medium]` `[patch]` Kontrola `check-moonlight-host.ps1`: wyjątek w M1 pomija M2 i zostawia żywy Moonlight — M1 ma własny `try/catch`, a `finally` zamyka pozostały Moonlight oknem, potem `Stop-Process` (naprawione, `Close-LeftoverMoonlight`).
    - `[low]` `[reject]` Tryb monitora z `Win32_VideoController` jest per karta, nie per monitor — to metoda wskazana w planie (S11, jak w innych kontrolach); na UM760 jedna karta, jeden monitor.
    - `[low]` `[reject]` `check-moonlight-return.ps1`: `throw` przy braku Sunshine zamiast exit 2, usunięty `-MoonlightExe`, `taskkill` w `finally` — zachowanie istniejące sprzed zmiany; `-MoonlightExe` nie ma wywołujących (`rg` po `tools`), a n/a dla niedostępnego hosta ocenia etap E2E.
    - `[low]` `[patch]` `check-checks-module.ps1`: dwa nagłówki `# --- Stop-Profile. ---` i puste linie po wstawieniu bloku — naprawione (jeden nagłówek, blok Moonlight wcześniej).
    - `[low]` `[reject]` Asercje oparte na czasie w `MoonlightHostTests` — ten sam wzór co `NativeAppHostTests`; brakujące testy wyścigu przenosi wiersz Verification Gap poniżej.
    - `[low]` `[reject]` Test źródła `No_source_file_of_the_app_reads_the_dev_harness_variable` słabszy niż opis — to deklarowana sieć na regresję nazwy zmiennej; zachowanie pilnuje test `CreateOrchestrator`.
    - `[low]` `[reject]` Martwy kod `CommandLineMatches`/`MatchingRoots` i kopia ~600 linii `NativeAppHost` — decyzje planu (Design Notes: kopia do wpisu 12, helpery dla wpisu 7).
    - `[low]` `[reject]` `appLaunch.commandLine` nie cytuje argumentów ze spacjami — jak w `NativeAppHost`; pole `args` jest jednoznaczne.
    - `[low]` `[reject]` Brak dokumentacji `moonlightExe` w przykładzie i polskie komentarze w dotkniętych liniach — pole opisuje komentarz XML i schemat; zmiana języka istniejących linii nie jest wymagana (AGENTS.md).
  - Edge Case Hunter
    - `[low]` `[defer]` Wyścig attach/Stop (patrz wyżej) — ten sam wiersz.
    - `[maybe-false]` `[defer]` Łagodne wyjście korzenia bez `KillTree` zostawia procesy potomne — nieznane, czy Moonlight ma potomków po `WM_CLOSE`; rozstrzygnie E2E (`Moonlight` count 0 po Zamknij) — zapisane w `deferred` jako niezweryfikowane (if-true medium).
    - `[false]` `[reject]` `Environment.GetFolderPath(ProgramFiles)` może być pusty — na Windows x64 zawsze zwraca ścieżkę; konstruktor `NativeAppHost`/BrowserHost nie zabezpiecza podobnych wejść.
    - `[low]` `[reject]` Drugi `StartApp` w trakcie zamykania poprzedniej sesji może mignąć oknem — ten sam wzór co `NativeAppHost`, scenariusz rzadki, naprawa dodaje strażnik.
    - `[low]` `[defer]` `CommandLineMatches` akceptuje aplikację będącą prefiksem słownym innej — kod przeniesiony bez zmian z harnessu, używany dopiero od wpisu 7; `deferred`.
    - `[low]` `[reject]` `ReadClientLogLines` może czytać log starszego przebiegu i cały plik — przeniesione z harnessu, tylko diagnostyka.
    - `[low]` `[reject]` `host`/`app` zaczynające się od `-` — patrz Blind Hunter.
    - `[false]` `[reject]` Utrata adopcji żywego klienta w `ProbeExisting` — decyzja z briefu i planu: adopcja Moonlighta to wpis 10.7, harness adoptował tylko z flagą dev.
    - `[false]` `[reject]` `ProcessCommandLines.HarnessApps` to martwy kod — wywołuje go `CreateWebHost` (BrowserHost, adopcja po restarcie).
  - Verification Gap
    - `[medium]` `[patch]` Zgubiony test: rzucające czekanie łaskawe w Stop nadal kończy zabiciem drzewa — dodany `A_stop_whose_graceful_wait_cannot_observe_the_process_still_kills_the_tree` (`ThrowOnTimedWait` w `FakeProcess`).
    - `[medium]` `[patch]` Zgubiony test: wyjście równoległe do Stopu daje jeden `ProcessExited` przed `CommandCompleted` — dodany test 100 rund.
    - `[medium]` `[patch]` Zgubiony test: drugi Stop po zgłoszonym wyjściu — dodany `A_second_stop_after_a_reported_exit_has_no_report_left_to_consume`.
    - `[medium]` `[patch]` Brak testu, że `Settings.MoonlightExe` trafia do hosta — dodana asercja w `CompositionRootStartupOrderTests` na `() => config.Settings.MoonlightExe,` (test źródła; zachowanie hosta ze skonfigurowaną ścieżką pokrywa `A_configured_client_path_wins_over_the_default_installation`).
    - `[false]` `[reject]` `-SelfTest` kontroli nie jest w żadnej bramce — uruchomiony w tym przebiegu w obu edycjach (exit 0); dodanie do sekcji Verification to edycja planu, a lista merge checks jest w `fp-orchestrator.toml`, poza zakresem.
    - `[low]` `[reject]` `CommandLineMatches`/`MatchingRoots` bez wywołań w produkcji — decyzja planu (wpis 7).
    - `[low]` `[reject]` `ReadClientLogLines` bez testu — przeniesione I/O, błędy łapane, tylko diagnostyka.
  - Intent Alignment (opisowy; rozbieżności zapisane jako wiersze)
    - `[false]` `[reject]` Harness usunięty z kodu, a „harness zostaje dla web w kontrolach” rozumiane jako zmienna dalej ustawiana przez skrypty — zapisana decyzja `(auto)` w Design Notes planu; kontrole ustawiają zmienną, a log musi pokazać brak `devHarnessEnabled`.
    - `[low]` `[reject]` DW-282 pokryty testem zachowania fabryki `CreateOrchestrator`, a sam `CompositionRoot` regexem — decyzja `(auto)` planu: zbiór i mapa z jednej funkcji, root tylko woła fabrykę.
    - `[low]` `[reject]` Część „na żywo” (SDL_app, ramka, tryb monitora, błąd hosta) bez testu jednostkowego — należy do etapu E2E (`check-moonlight-host.ps1`), nieuruchamianego w dev.

### 2026-11-24 — Review pass (attempt 2, after the M2 check fix)
- verdicts: 32 findings — high 0, medium 0, low 23, false 9, maybe-false 0
- Rows marked `carried` have the same location and claim as the first pass of 2026-11-24, and the code there is unchanged.
- findings:
  - Blind Hunter
    - `[low]` `[defer]` `carried` Stop racing the window attach, `Hwnd` without a lock, `StopSessionAsync` with no `Process` yet — same design as `NativeAppHost` (10.1), already in `deferred`.
    - `[false]` `[reject]` `clientNotFound`/`processStartFailed`/`unknownApp` give `ErrorCode.Unexpected` — the I/O matrix prescribes `CommandFailed(Unexpected)` for these and `WindowNotFound` only for the window reasons; the reason and path are logged; a readable state is ticket 10.4.
    - `[low]` `[reject]` Adoption of a live client dropped in `Probe` — decision (auto) of the plan and the brief: adoption is ticket 10.7; the harness adopted only with the dev flag, the product never.
    - `[low]` `[reject]` `carried` Shallow `moonlightExe` validation (drive root, no `.exe`) and `host`/`app` with a leading `-` — the matrix names exactly which validations exist; a bad value ends in `clientNotFound` or a start timeout with diagnostics.
    - `[low]` `[reject]` Missing client is silent until first use, the default path comes only from `ProgramFiles` — a readable state for a missing client is ticket 10.4; a configured path is the fallback the plan gives.
    - `[low]` `[reject]` `carried` `ReadClientLogLines` reads the newest log (possibly of an earlier run) whole — moved unchanged from the harness, diagnostics only.
    - `[low]` `[reject]` `Process.Start` failure keeps only the message; the poll uses `Task.Delay(...).GetResult()` on a pool thread — same pattern as `NativeAppHost`; the matrix asks for `processStartFailed` with the error text.
    - `[low]` `[reject]` Root not exited after `KillTree` still ends in `ProcessExited` — the `processKillTimedOut` warn is the plan's behaviour (Stop row), copied from `NativeAppHost`; E2E run 1 showed no Moonlight left after Zamknij.
    - `[low]` `[reject]` `carried` Time-based negative assertions, a 100-round test, a process environment variable set in a test — same pattern as `NativeAppHostTests`; no failure seen.
    - `[low]` `[reject]` `carried` Source-text tests in `CompositionRootStartupOrderTests` and the `src` scan for the variable — decision (auto) of the plan: the set and the map come from one function, and behaviour is tested at `CreateOrchestrator`.
    - `[low]` `[reject]` The hosted set now covers every type, so the `Unavailable` path is unreachable in production and the loop tests use `{Web, Native}` — plan decision; AD-10 stays as a safety net and the tests say so.
    - `[low]` `[reject]` Scripts still set `MEDIASTATION_DEV_HARNESS`; `tools/samples/config/settings.json` has no `moonlightExe` — the plan keeps the variable in the checks on purpose; the field is optional and in the schema.
    - `[low]` `[reject]` `check-moonlight-host.ps1` header on `taskkill`, M1 not applicable without Sunshine, `check-moonlight-return.ps1` dropped `-MoonlightExe` — `Stop-Process` only touches a Moonlight the check itself started (the run refuses to start while one is running); n/a for an unreachable host is the plan's rule; `-MoonlightExe` had no callers.
  - Edge Case Hunter
    - `[low]` `[reject]` An exception in `WaitForWindow` or `StopSessionAsync(previous)` leaves the client running — needs a Win32 enumeration failure; same structure as `NativeAppHost`; the next start or Stop closes the session; a guard adds branches.
    - `[false]` `[reject]` `carried` Empty `ProgramFiles` makes the constructor throw at startup — `Environment.GetFolderPath(ProgramFiles)` returns a path on every Windows install the product supports.
    - `[low]` `[defer]` Plain `long` `Hwnd` read by Stop between the pick and the assignment — same root cause as the attach/Stop race above, already in `deferred`; the fallback is `CloseMainWindow`, then the tree kill.
    - `[low]` `[reject]` Kill timeout still ends with `ProcessExited` — same as the Blind Hunter row on `processKillTimedOut`.
    - `[low]` `[patch]` Test `Settings_moonlight_exe_must_be_a_full_path`: the C# case `@"\\Moonlight.exe"` reaches the JSON as an escaped backslash pair, so it decodes to one backslash and never tested a UNC path without a share — added cases whose decoded value is `\\Moonlight.exe` and `\\server`; both pass.
    - `[low]` `[patch]` Stale "harness" wording in the `WindowTreePicker` and `WindowInfo` class comments — reworded (comments only).
  - Verification Gap
    - `[low]` `[patch]` UNC-without-share case not tested (same root as the Edge Case Hunter test row) — fixed with it.
    - `[low]` `[reject]` Composition-root wiring of `postClose` and `clientLogLines` is checked only by source text — decision (auto) of the plan; E2E run 1 exercised the real wiring (graceful Zamknij, `processExited {cause: stop}`, no Moonlight left); an extraction would add an internal surface.
    - `[low]` `[reject]` The source scan for the variable name stands in for behaviour — a declared safety net; behaviour is `CreateOrchestrator`'s test.
    - `[false]` `[reject]` Blank `ProgramFiles` fails startup — see the Edge Case Hunter row.
  - Intent Alignment (descriptive; each divergence has a row)
    - `[low]` `[reject]` `carried` The `For(Moonlight, variable)` surface is removed, so "with and without the variable" holds by deletion — decision (auto): the variable has no reader; the source scan and the E2E runs with `=1` show it.
    - `[false]` `[reject]` "Harness stays for web in the checks" reduces to the checks still setting the variable — decision (auto) of the plan: `web` never used the harness in code.
    - `[low]` `[reject]` `carried` The DW-282 behaviour test lives at `CreateOrchestrator`, the root binding stays text — decision (auto) of the plan.
    - `[false]` `[reject]` "Zmienna konfiguracyjna" read as a `settings.json` field — decision (auto) of the plan (AD-11), recorded.
    - `[false]` `[reject]` Window-selection tests go through `MoonlightHost` and the real picker with fakes — what the matrix asks; live window classes are proven by E2E.
    - `[false]` `[reject]` Foreground, no frame and monitor mode only in the live check — the verify line puts them on the live machine; E2E run 1 proved them.
    - `[false]` `[reject]` The live check uses a generated tile, not the real PC tile — host and app come from the real entry; the plan prescribes the generated `apps.json`.
    - `[low]` `[reject]` Behaviour not named in the intent (adoption removed from `Probe`, 5 s close, `WindowNotFound`) — all in the plan's matrix and decisions.
    - `[false]` `[reject]` Unreachable host at unit and live level — both exist (`windowTimeout`, `exitedBeforeWindow`, M2).

## Design Notes

- **Kopia struktury `NativeAppHost`, a nie wspólna baza (2026-11-24 (auto)).** Wpis 6 zmieni Stop Moonlighta na `quit` z limitem 30 s, a wpis 7 doda Probe po linii poleceń, więc cykle obu hostów się rozejdą. Wspólna klasa teraz przebudowałaby host zamknięty z E2E w 10.1. Usunięty harness (ok. 600 linii) równoważy nowy host. Ewentualne scalenie to wpis 12 (Refactor sweep).
- **Harness znika z kodu App (2026-11-24 (auto)).** „Harness zostaje dla `web` w kontrolach” rozumiemy tak: skrypty (`check-home-s10`) dalej ustawiają `MEDIASTATION_DEV_HARNESS=1` dla każdego celu, ale nic jej już nie czyta. Moonlight ma host produkcyjny przy zmiennej ustawionej i bez niej z konstrukcji, a dowodem jest test źródła i przebieg kontroli ze zmienną `=1`. Do czasu wpisu 7 nie ma adopcji żywego Moonlighta: harness adoptował go tylko z flagą dev, a produkt nigdy.
- **DW-282.** Gubienie zbioru (`null` = każdy typ ma host) przestało szkodzić, bo każdy typ ma host. Test zachowania sprawdza Orchestrator z tej samej fabryki co produkcja (`CreateOrchestrator`), a regex sprawdza już tylko jej wywołanie. Po budowie DW-282 jest do zamknięcia przez Sofię.
- Okno Qt łączenia (`Qt6…QWindowIcon`, 4–6 s) jest widoczne i bez właściciela, więc dowolna klasa wybrałaby je i wróciłby błąd 5.8. Stąd jawna klasa `SDL_app`. Diagnostyka timeoutu (`failedStage`, `moonlightLogHints`) przydaje się wpisowi 4.

## Verification

**Commands:**
- `dotnet build` -- expected: 0 błędów, 0 ostrzeżeń.
- `dotnet test` -- expected: wszystkie przechodzą. Wyjątek: gdy pada tylko `ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order`, powtórzyć go 3 razy i zapisać „intermittent, DW-301”; nie blokuje. Każdy inny padający test blokuje.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1` i `tools/check-run-entries.ps1`, potem `pwsh -NoProfile -File` z tymi samymi dwoma -- expected: każdy exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-home-s10.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-home-s10.ps1 -SelfTest` -- expected: exit 0 (merge check przy zmianie tego skryptu).
- `rg -n "MEDIASTATION_DEV_HARNESS|DevHarness|HarnessMoonlight|MEDIASTATION_HARNESS_MOONLIGHT" src` -- expected: brak trafień. Testy mogą używać tych nazw jako danych.

**E2E (fp-e2e stage):**
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-host.ps1` na UM760 -- expected: exit 0 z dowodami AC 3–5. Gdy `alder` nie odpowiada, M1 jest not applicable z powodem, a werdykt dają M2 i testy jednostkowe. Exit 2 to could-not-run, nie porażka.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-return.ps1 -MoonlightHost alder -Cycles 2` -- expected: exit 0, regresja 5.8/DW-47 na hoście produkcyjnym (dołączone okno `SDL_app`, strumień żyje po Home i powrocie). Not applicable z powodem, gdy `alder` nie odpowiada.
- Bez przebiegu na żywo: kill po limicie i `exitedBeforeWindow` (testy jednostkowe). Prawdziwy pilot i TV są w odbiorze epiki na UM760.

## Auto Run Result

Status: built (2026-11-24, UM760: MEDIASTATION, F7BSI, EliteMini Series; dev stage, bez uruchamiania aplikacji i kontroli na żywo).

**Zmiana.** Produkcyjny `MoonlightHost` (`Hosts/Moonlight`) zastępuje harness: `Moonlight.exe stream <host> <app> --display-mode borderless --mute-on-focus-loss`, okno klasy `SDL_app` z drzewa procesów (DW-47), `ProcessExited` raz na proces (DW-58), Stop przez `WM_CLOSE` z kill po limicie. Ścieżka klienta z `settings.json` `moonlightExe` albo domyślnej instalacji. Walidacja odrzuca puste `host`, `app` i `moonlightExe`. `HostSelection` daje host Moonlighta zawsze, a Orchestrator powstaje w `HostSelection.CreateOrchestrator` (DW-282, test zachowania). Harness i odczyt `MEDIASTATION_DEV_HARNESS` zniknęły z `src`.

**Pliki.**
- `src/MediaStation.Core/Config/Settings.cs`, `ConfigValidation.cs` -- `MoonlightExe`, walidacja `moonlightExe`, `host`, `app`.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` (nowy), `MoonlightCli.cs` (`git mv` z `HarnessMoonlight.cs`) -- host i czyste decyzje klienta.
- `src/MediaStation.App/Hosts/HostSelection.cs`, `CompositionRoot.cs` -- wybór hosta bez zmiennej, `CreateOrchestrator`, `CreateMoonlightHost`, wpis `moonlightHostEnabled`.
- `src/MediaStation.App/Hosts/DevHarness/DevHarnessHostPort.cs` -- usunięty.
- `NativeAppHost.cs`, `WindowTreePicker.cs`, `WindowWait.cs`, `MissingWebTextSink.cs` -- tylko komentarze.
- `tests/MediaStation.Core.Tests/` -- `MoonlightHostTests` (nowy), `MoonlightCliTests` (z `DevHarnessTests`), `HostSelectionTests`, `ConfigValidationTests`, `CompositionRootStartupOrderTests`, `OrchestratorUnavailableTests`, `OrchestratorLoopTests`, csproj; `DevHarnessHostPortTests` usunięty.
- `tools/MediaStation.Checks.psm1` (`Get-MoonlightClientPath`), `check-checks-module.ps1`, `check-home-s10.ps1`, `check-moonlight-return.ps1`, `check-moonlight-host.ps1` (nowy, z `-SelfTest`).

**Przegląd (thorough, 4 soczewki).** 33 wiersze: high 0, medium 5, low 22, false 5, maybe-false 1. Poprawione (patch): kontrola `check-moonlight-host.ps1` (M1 nie pomija M2, sprzątanie pozostałego Moonlighta), zdublowany nagłówek w `check-checks-module.ps1`, cztery zgubione testy (rzucające czekanie w Stop, wyścig Stop i wyjścia 100 rund, drugi Stop po wyjściu, wiązanie `moonlightExe` w `CompositionRoot`). Odłożone (3 wpisy w `deferred`): wyścig attach/Stop wspólny z `NativeAppHost`, potomne procesy klienta po łagodnym wyjściu (niezweryfikowane, rozstrzygnie E2E), prefiks nazwy aplikacji w `CommandLineMatches` (wpis 7). Pozostałe wiersze odrzucone, każdy z powodem w logu (m.in. adopcja w `ProbeExisting` to wpis 7, harness usunięty zgodnie z decyzją planu).

**Rekomendacja przeglądu uzupełniającego: `true`.** Załatano 5 wpisów `medium` (cztery to testy i wiązanie, jeden to kontrola na żywo). Niezweryfikowane ryzyko: `tools/check-moonlight-host.ps1` (logika werdyktu sprawdzona tylko `-SelfTest`, przepływ M1/M2 z kluczami i Zamknij nigdy nie uruchomiony) oraz zachowanie potomków Moonlighta po łagodnym zamknięciu; oba rozstrzygnie etap E2E.

**Weryfikacja (UM760).**
- `dotnet build`: 0 błędów, 0 ostrzeżeń.
- `dotnet test`: 4023 przechodzą, 0 niepowodzeń (bez przypadku DW-301).
- `check-checks-module.ps1`, `check-run-entries.ps1`, `check-home-s10.ps1 -SelfTest`, `check-moonlight-host.ps1 -SelfTest`: exit 0 w `powershell` 5.1 i `pwsh` 7.
- `rg -n "MEDIASTATION_DEV_HARNESS|DevHarness|HarnessMoonlight|MEDIASTATION_HARNESS_MOONLIGHT" src`: brak trafień.
- Audyt macierzy I/O: każdy wiersz ma pokrywający test w `MoonlightHostTests` albo `ConfigValidationTests` i test przeszedł.
- Nie uruchamiano (etap E2E): `dotnet publish`, `check-moonlight-host.ps1`, `check-moonlight-return.ps1 -MoonlightHost alder -Cycles 2`.

**Odstępstwa od planu.** Walidacja „pełnej ścieżki” wzorcem (Core nie używa `System.IO.Path`, AD-3); seamy hosta `configuredExe` + `programFiles` + `fileExists` zamiast `clientExe` (żeby `clientNotFound` zalogował ścieżkę); `Process.Start`, które rzuca, daje `processStartFailed` z polem `error`.

**Próba 2 (dev, 2026-11-24, UM760: MEDIASTATION, F7BSI, EliteMini Series).** Poprawka z `## E2E checks` (fail: M2 `check-moonlight-host.ps1`): `Get-UnexpectedLogProblems` dostał parametr `-AllowedCommandErrors`, a M2 przekazuje `windowNotFound`, więc warn `commandFailed {errorCode: windowNotFound}` (Orchestrator loguje tak `CommandFailed(WindowNotFound)` hosta, zgodnie z macierzą) nie jest „nieoczekiwany”. Inny `errorCode` i `commandFailed` w M1 nadal są błędem. `-SelfTest` ma trzy nowe przypadki. Commit `18000a73`.

**Przegląd próby 2 (thorough, 4 soczewki, cały diff od `baseline_revision`).** 32 wiersze: high 0, medium 0, low 23, false 9, maybe-false 0. Poprawione (patch, 3 wiersze, 2 przyczyny, oba low): przypadki testu `Settings_moonlight_exe_must_be_a_full_path` kodowały UNC jako jeden backslash po JSON, więc dodane przypadki UNC bez udziału (`\\Moonlight.exe`, `\\server`); zdezaktualizowane „harness” w komentarzach `WindowTreePicker` i `WindowInfo`. Odłożone: wyścig attach/Stop (już w `deferred`, wiersze `carried`). Reszta odrzucona z powodem w logu triage (decyzje (auto) planu, wzór `NativeAppHost`, zakres wpisów 10.4 i 10.7).

**Rekomendacja przeglądu uzupełniającego: `false`.** Ten przebieg załatał 0 wpisów `high` i 0 `medium`.

**Weryfikacja próby 2 (UM760).**
- `dotnet build`: 0 błędów, 0 ostrzeżeń. `dotnet test`: 4025 przechodzą, 0 niepowodzeń (w tym dwa nowe przypadki UNC).
- `check-moonlight-host.ps1 -SelfTest`, `check-checks-module.ps1`, `check-run-entries.ps1`: exit 0 w `powershell` 5.1 i `pwsh` 7 (po poprawce M2); `check-home-s10.ps1` bez zmian od pierwszego przebiegu.
- `rg` po `src` na nazwy harnessu w plikach `.cs`: brak trafień.
- Nie uruchamiano (etap E2E, powtórka po poprawce M2): `dotnet publish`, `check-moonlight-host.ps1`, `check-moonlight-return.ps1 -MoonlightHost alder -Cycles 2`.

**Ryzyka resztkowe.** Patrz `deferred` i rekomendacja wyżej; kontrola na żywo nie była uruchomiona na tej maszynie.

**Decyzje (auto) planu (do listy odbioru epiki):** ścieżka klienta w `settings.json` `moonlightExe` z domyślną instalacją; harness i odczyt `MEDIASTATION_DEV_HARNESS` usunięte z kodu App, a skrypty dalej ustawiają zmienną; `MoonlightHost` kopiuje strukturę `NativeAppHost` zamiast wspólnej bazy (scalenie to wpis 12); Stop zastępczo przez `WM_CLOSE` z kill po limicie do wpisu 6; Probe bez adopcji żywego procesu do wpisu 7; DW-282 przez `HostSelection.CreateOrchestrator` z testem zachowania.

## E2E checks

Maszyna: **UM760** (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). HEAD `ba6aebcf9618ee6f77584b37bb8d886c6edb4bba`. 2026-11-24, ok. 11:39–11:41. Publish `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` exit 0. Przed startem: brak MediaStation i Moonlight, `alder:47989` odpowiada, Moonlight.exe 6.2.0.0 jest, monitor 3840x2160@60 (`Win32_VideoController`).

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| M1 start strumienia na `alder`/Desktop (AC 3) | `tools/check-moonlight-host.ps1` | pass | okno `SDL_app` 0x21B0552, root 9372, styl 0x96020000 (bez WS_CAPTION/THICKFRAME), na pierwszym planie; monitor przed i 5 s po: 3840x2160@60; zrzut `m1-stream.png` obejrzany (strumień z `alder`, nakładka statystyk Moonlighta, 3840x2160 120 FPS) |
| M1 Home, long-press OK, Down, OK = Zamknij (AC 4) | to samo | pass | po Zamknij: Moonlight gone True, okno gone True, monitor bez zmian; `m1-closed.png` — brak procesu potomnego Moonlighta, więc deferred „potomne procesy po WM_CLOSE” nie wystąpiło |
| M2 host `mediastation-no-such-host.invalid` (AC 5) | to samo | pass w produkcie, fail w skrypcie | `moonlightStartFailed reason=windowTimeout` po ok. 20 s, Moonlight gone True, MediaStation alive True, snapshoty 2; `m2-failed.png` (kafelek „Nie odpowiada”) |
| Werdykt skryptu | to samo | **fail**, exit 1 | patrz niżej |
| Regresja 5.8/DW-47 na hoście produkcyjnym | `tools/check-moonlight-return.ps1 -MoonlightHost alder -Cycles 2` | pass, exit 0 | 2/2 cykle, `appWindowAttached` 1, `class=SDL_app`, `devHarnessEnabled=0`, `moonlightHostEnabled=1`, `appLaunch=1`, `processExited=0`, warn/error 0; dowody `%LOCALAPPDATA%\MediaStation\logs\moonlight-return-20261124-114041` |
| `key:` do Moonlighta na żywo | M1 i return | pass | wstrzyknięte Home, OK, long OK, Down; Moonlight log: RTSP handshakes=1, input stream starts=1 |
| Tryb monitora | M1 | pass | bez zmian przed/w trakcie/po (3840x2160@60) |

### fail: `check-moonlight-host.ps1` M2 — nieoczekiwane ostrzeżenie

- Oczekiwane: exit 0 przy M2 z `moonlightStartFailed windowTimeout`.
- Zaobserwowane: `PROBLEM: unexpected log warn: commandFailed {"cmdId":4,"errorCode":"windowNotFound"}`, `FAIL (1 problems)`, exit 1.
- Przypuszczalna przyczyna (domysł): skrypt `check-moonlight-host.ps1:491` dopuszcza w M2 tylko `appIconMissing` i `moonlightStartFailed`, a plan (macierz I/O) wprost przewiduje `CommandFailed(WindowNotFound)`, które Orchestrator loguje jako warn `commandFailed`. Zachowanie produktu jest zgodne z planem; poprawka to dopisanie `commandFailed` (z `errorCode=windowNotFound`) do listy dozwolonych w M2 i do przypadku `-SelfTest`.

Evidence: `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\moonlight-host-evidence-20261124-113936` (poza repo, nie commitowane).

E2E verdict: fail

### Attempt 2

Maszyna: **UM760** (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). HEAD `badb9dc4ca52536429998243c90874c833ce1e8d`. 2026-11-24, ok. 11:50–11:53 (czas logów). Publish `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` exit 0. Przed startem: brak MediaStation i Moonlight, `alder:47989` odpowiada, monitor 3840x2160@60. Kod produktu bez zmian względem próby 1 (poprawka skryptu, testy, komentarze), więc publish i `key:` sprawdzono ponownie tylko przez przebiegi poniżej.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| M1 start strumienia na `alder`/Desktop (AC 3) | `tools/check-moonlight-host.ps1` | pass | okno `SDL_app` 0x910440, root 5756, styl 0x96020000 (bez WS_CAPTION/THICKFRAME), na pierwszym planie; monitor przed i 5 s po: 3840x2160@60 |
| M1 Home, long-press OK, Down, OK = Zamknij (AC 4) | to samo | pass | Moonlight gone True, okno gone True, monitor bez zmian |
| M2 host `mediastation-no-such-host.invalid` (AC 5) | to samo | pass | `moonlightStartFailed reason=windowTimeout`, Moonlight gone True, MediaStation alive True, snapshoty 2; `m2-failed.png` obejrzany (kafelek „Nie odpowiada”). Poprawka allowlisty `commandFailed windowNotFound` działa |
| Werdykt skryptu | to samo | **pass**, exit 0 | `PASS: OK on a moonlight tile started the stream borderless...` |
| Regresja 5.8/DW-47 | `tools/check-moonlight-return.ps1 -MoonlightHost alder -Cycles 2` | pass, exit 0 | 2/2 cykle, `appWindowAttached` 1 `SDL_app`, `devHarnessEnabled=0`, `moonlightHostEnabled=1`, `appLaunch=1`, `processExited=0`, warn/error 0; Moonlight: RTSP handshakes=1, input stream starts=1, ok. 118 FPS in |
| `key:` do Moonlighta na żywo | M1 i return | pass | wstrzyknięte Home, OK, long OK, Down; Moonlight przyjął wejście (input stream starts=1), AppMenu i Zamknij zadziałały |
| Tryb monitora | M1 | pass | bez zmian przed/w trakcie/po (3840x2160@60) |

Uwaga (nie porażka): `m1-stream.png` tym razem jest całkowicie czarny (36 KB; w próbie 1 pokazywał strumień). Kryteria AC 3 nie wymagają treści obrazu i wszystkie asercje logów i okna przeszły, a Moonlight raportował ok. 118 FPS; przypuszczalna przyczyna (domysł): chwilowo czarny pulpit `alder` albo zrzut okna z dekodowaniem sprzętowym w tym momencie. Zrzuty `cycle1-b.png`/`cycle2-a.png` z `check-moonlight-return` mają ok. 91 KB. Dowody: `%LOCALAPPDATA%\MediaStation\logs\moonlight-host-evidence-20261124-115120` i `moonlight-return-20261124-115211` (poza repo).

E2E verdict: pass
