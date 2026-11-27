---
title: 'Parytet hostów: NativeAppHost sprawdza żywy proces przed startem i czeka na okno w terminie Starting, a wspólny kod sesji hosta jest w jednym miejscu (F1, F2, DW-319)'
type: 'bugfix'
ticket: 20
created: '2026-11-27'
status: 'done'
baseline_revision: '41d4730821f2e135ac99d99d3654afde9ed3e082'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred: []
---

<intent-contract>

## Intent

**Problem:** `NativeAppHost` i `MoonlightHost` mają dwie kopie kodu sesji (DW-319), więc utwardzenia 10.4 i 10.7 są tylko w Moonlight. Dlatego `native` ma dwie wady: start nie sprawdza żywego procesu aplikacji, więc szybkie OK po restarcie MediaStation przy żywym Plexie uruchamia drugą instancję i kończy się `Failed exitedBeforeWindow` (F1). Czekanie na okno ma stałe 20 s od `Process.Start` i nie ma ostatniego szukania, więc po restarcie (stop starej sesji do 10 s plus 20 s) kafelek kończy `TimerElapsed`, a nie `WindowNotFound` (F2). Do tego `Platform.System.ProcessRoots` zależy od `Platform.Audio.ProcessTreeMatcher.ToParentMap` (F10).

**Approach:** Wspólna abstrakcyjna baza hostów procesów (sesja, rejestracja, stop, obserwator wyjścia, adopcja przy starcie, czekanie na okno od komendy z ostatnim szukaniem, opakowania portu, stałe) w `src/MediaStation.App/Hosts/`. Oba hosty z niej korzystają, a zachowanie i nazwy wpisów `MoonlightHost` zostają bez zmian. `NativeAppHost` dostaje przez nią F1 i F2, termin okna z `startingTimeout` (ta sama formuła co Moonlight), a `ToParentMap` przechodzi do `Platform.System`. `tools/check-native-tracer.ps1` dostaje izolowany data root i przypadek restartu ze stand-inem `tools/sdl-app-standin`.

## Boundaries & Constraints

**Always:**
- Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowana 2026-11-27 w etapie plan. Każdy etap identyfikuje ją ponownie komendą z AGENTS.md i zapisuje w planie.
- Kontrakty Core bez zmian (AD-16): żaden nowy rekord ani pole, `AppWindowAttached.Adopted` z 11.5 ma te same wartości (`true` dla procesu znalezionego, `false` dla uruchomionego). Orchestrator, pętla i `BrowserHost` bez zmian.
- DW-58 we wspólnej bazie: decyzja, flaga `ExitReported`, wyrejestrowanie i `ProcessExited` w jednej sekcji pod `_gate`; `ProcessExited` najwyżej raz na proces; `Stopping`/`StopRequested` poprzedniej sesji ustawiane w tej samej sekcji co jej usunięcie; `_post` pod lockiem tylko kolejkuje.
- F1 (`native`, wzór `MoonlightHost.TryReportExisting`): `StartApp` bez własnej sesji, z bezwzględnym `exe` wpisu, najpierw zgłasza żywą sesję adoptowaną (`Adopted`, nie `Stopping`, proces żyje, okno jest), a bez niej szuka korzenia procesu o tym samym `exe` (te same reguły co sonda: `MatchingRoots`, okno z drzewa bez klasy, proces da się otworzyć i żyje). Znaleziony proces: `appWindowAttached {adopted: true}`, `AppWindowAttached(Adopted: true)`, `CommandCompleted`, zero `Process.Start` i zero `appLaunch`. Wyjątek wyszukiwania: `error nativeAdoptionSearchFailed {appId}`, potem zwykły start. Sesja własna (nie adoptowana) albo startująca jest zamykana przez zwykły start jak dziś. Bez bezwzględnego `exe` start nie szuka.
- F2 (`native`): termin okna `HostWindow.Timeout(startingTimeout)` = `clamp(startingTimeout − 2, 1, 20)` s (formuła `MoonlightCli.WindowTimeout` z 10.4, przeniesiona; `MoonlightCli.WindowTimeout` ją woła), liczony od przyjścia `StartApp` w `Start` (`_time.GetTimestamp()` przed `Task.Run`). Gdy czekanie się kończy bez okna, a proces żyje i sesja nie jest zatrzymywana, jest jedno końcowe `FindWindow`. Powody porażki i kody bez zmian (`windowTimeout`/`exitedBeforeWindow` → `WindowNotFound`).
- Nazwy i poziomy wpisów: wszystkie dzisiejsze nazwy obu hostów zostają (pola też, z `stage` tylko w `appStopped` Moonlighta); jedyna nowa nazwa to `nativeAdoptionSearchFailed` (`error`). Zbiór wpisów `warn` hostów przed i po: `nativeStartFailed`, `moonlightQuitFailed`, `processKillTimedOut`. Nazwy są literałami w kodzie (bez sklejania z prefiksu), więc test źródła je widzi.
- F10: jedna funkcja mapy rodziców w `Platform.System`; `ProcessRoots` nie ma `using MediaStation.App.Platform.Audio`; `ProcessTreeMatcher.ToParentMap` zostaje jako wywołanie tej funkcji (testy `ProcessTreeMatcherTests` bez zmian).
- Kontrola `check-native-tracer.ps1`: izolowany data root jak 11.5 (`check-browserhost-adopt.ps1`): `<LocalApplicationData>\Temp\ms-check-native-<ts>-<pid>` (`<tmp>`), kopia katalogu `-MediaStation` w `<tmp>\app\current`, `<tmp>\app\install.json` `{"schemaVersion":1,"dataRoot":"<tmp>\\data"}`, `Write-CheckConfig`, log w `<tmp>\data\logs`. Hash `config\` użytkownika (`Get-FolderHash`) przed i po jest ten sam, `Get-UserLogStartProblems` jest pusty, po biegu żaden proces spod `<tmp>` nie żyje. Zatrzymuje tylko procesy spod `<tmp>` (`Stop-ProcessesUnder`) i swoje MediaStation. Notatnik zamyka tylko produkt albo `CloseMainWindow` okna z plikiem kontroli, jak dziś.
- Kod, komentarze i wyjście skryptów po angielsku; plan po polsku. Skrypty w Windows PowerShell 5.1 i pwsh 7. Commity po ścieżkach.

**Never:** F3–F9 z retro (walidacja `stoppingTimeout`, `ClientNotFound` dla `native`, `nativeStartFailed` na `info`, `AggregateException` w `KillTree`, `stage` w `appStopped`, względny `exe` w walidacji, `IDisposable`); DW-320 (`Hwnd` i post faktu poza `_gate` zostają jak są); DW-308; RM1–RM6; zmiana `BrowserHost` (jego 20 s i `StopSessionAsync` zostają); zmiana plików `MoonlightHostTests.cs`, `MoonlightFailedStartLoopTests.cs`, `MoonlightQuitLoopTests.cs`, `MoonlightCliTests.cs`; zmiana sygnatury konstruktora `MoonlightHost` albo linii jego kompozycji (`CompositionRootStartupOrderTests` przypina `MoonlightCli.WindowTimeout(config.Settings.StartingTimeout)`); zmiana architektury; zmiana `check-moonlight-host.ps1`, `check-moonlight-return.ps1` (piszą `config\` użytkownika, DW-349) i `check-supervise.ps1`; przeniesienie `Get-Mark`/`Get-Since` z `check-native-tracer.ps1` (to wpis 21); furtka w produkcie dla kontroli; zabicie procesu, którego kontrola nie uruchomiła; prawdziwy Plex albo Moonlight użytkownika.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Start przy żywym procesie | brak sesji; żywy korzeń o tym `exe` z oknem | `AppWindowAttached(H, P, Adopted: true)`, `CommandCompleted`; 0 startów, 0 `appLaunch` | — |
| Start po sondzie | sonda zaadoptowała P | ten sam H i P z `Adopted: true`, `CommandCompleted`, bez drugiego wyszukiwania i startu | — |
| Sonda ściga start | sonda i start szukają naraz | jedna sesja, 0 startów, jeden fakt na komendę | pierwsza rejestracja wygrywa |
| Adopcja bez okna | sesja adoptowana, okno zniknęło | zwykły start nowego procesu, stara sesja zamknięta, jej wyjście ciche | — |
| Proces bez okna | żywy proces o tym `exe` bez widocznego okna | zwykły start (`appLaunch`) | — |
| Wyszukiwanie rzuca | migawka ścieżek rzuca | `error nativeAdoptionSearchFailed`, potem zwykły start | — |
| `exe` bez ścieżki | `exe: "plex.exe"` | bez wyszukiwania, start jak dziś | — |
| Brak okna do terminu | `startingTimeout` 30 / 10 | `nativeStartFailed {windowTimeout}`, `CommandFailed(WindowNotFound)` po 20 / 8 s od komendy (< 21 / 9 s), kill drzewa | — |
| Restart z wolnym stopem | stara sesja ignoruje `WM_CLOSE` (5 s + kill), nowy proces bez okna | `CommandFailed(WindowNotFound)` 20 s po drugim `StartApp` (< 21 s), przed terminem `Starting` 30 s | — |
| Okno przy końcu terminu | start zużywa cały termin (opóźnienie startu > termin), okno jest | `AppWindowAttached(Adopted: false)` z końcowego `FindWindow`, bez kill | — |
| Wyścig stop / wyjście | oba hosty: stop przed wyjściem, wyjście przed stopem, wyjście w trakcie stopu, start w trakcie stopu, drugi start w trakcie startu | `ProcessExited` raz na proces; po zgłoszonym wyjściu stop daje `exitAlreadyReported` i tylko `CommandCompleted`; stare wyjście po nowej rejestracji ciche | — |

</intent-contract>

## Code Map

- `src/MediaStation.App/Hosts/Native/NativeAppHost.cs` (553 l.) -- `WindowTimeout` 20 s `:32`; `Start` `:89` (bez znacznika czasu); `StopCoreAsync` `:175-228`; `ProbeCore` `:230-289` (adopcja: `MatchingRoots`, `FindInTree(..., null)`, `_openProcess` bez sprawdzenia `HasExited`, rejestracja `:267-277`); `MatchingRoots` `:295` (static internal, test `:530`); `StartCoreAsync` `:312-415` (rejestracja `:324-341`, start `:361-378`, `WaitForWindow` `:391`, porażka `:392-402`); `LogAttached`, `WatchExit`, `WaitForWindow`, `FindWindow`, `Unregister`, `StopSessionAsync`, `FailWith` (`warn nativeStartFailed`), `Fail` (`error nativeCommandFailed`), klasa `Session` `:534`.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` (1103 l.) -- ten sam kod sesji: `StopCoreAsync` `:233-287` (`appStopped` z `stage`), `Start` z `received` `:144-159`, końcowe `FindWindow` `:435-438`, `TryAdopt` `:476-521` (`moonlightAdoptionSkipped`), `OpenCandidate` `:524`, `TryReportExisting` `:552-599`, `ReportAdoptedSession` `:602-621`, `LogAttached`, `WatchExit`, `WaitForWindow(received)`, `Unregister`, `MarkStopping`, `StopSessionAsync`, `CloseAndKillAsync` `:1028`, `Session` `:1078` (plus `Exe`, `Host`); stałe `:47-62` (`GracefulCloseTimeout` i `QuitSettleTimeout` są `internal static`, używane w testach `MoonlightHostTests.cs:1014`); część `quit` (`:758-1022`) i diagnostyka zostają w hoście.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs:48` -- `WindowTimeout(int)`; testy `MoonlightCliTests.cs:343`, `MoonlightFailedStartLoopTests.cs:124`, `MoonlightQuitLoopTests.cs:131`, pin źródła `CompositionRootStartupOrderTests.cs:125`.
- `src/MediaStation.App/CompositionRoot.cs:628-678` -- `CreateMoonlightHost` (bez zmian), `CreateNativeHost` `:663` (dostaje termin okna).
- `src/MediaStation.App/Hosts/ProcessTreeStop.cs` (`CloseThenKillAsync`, `KillTreeAndWaitAsync`, `warn processKillTimedOut`), `HostProcess.cs` (`IHostProcess`), `SystemHostProcess.cs`, `Platform/Window/WindowWait.cs`, `WindowTreePicker` -- do ponownego użycia bez zmian.
- `src/MediaStation.App/Platform/System/ProcessRoots.cs:5,21` -- `using ...Platform.Audio`, `ProcessTreeMatcher.ToParentMap`; `Platform/Audio/ProcessTreeMatcher.cs:16` (`ToParentMap`, też `AudioRouterEngine.cs:550`). Audio już używa `Platform.System` (`Win32AudioRouterPort.cs`).
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj:93-101` -- źródła hostów linkowane (`HostProcess.cs`, `ProcessTreeStop.cs`, `ProcessRoots.cs` `:96`, `MoonlightHost.cs`, `NativeAppHost.cs` `:101`, `WindowWait.cs`); nowe pliki muszą być tu dodane.
- `tests/MediaStation.Core.Tests/NativeAppHostTests.cs` (887 l.) -- test stałego 20 s `:145`; `Rig` `:541` jest `private` (konstruktor `:552`, `Prepare`, `StartAttached`, `Adoptable`, `ImagePathsThrow`, `IgnoreClose`, `AdvanceUntil` krokami 100 ms, `Settled`); `FakeProcess` `:790`. `MoonlightHostTests.Rig` (`internal`, `:1684`, `StartDelay` `:1731`, `Forward` `:1717`) i `MoonlightFailedStartLoopTests.Fixture` `:116-144` to wzory dla nowego `Rig` i testu pętli; testy startu z adopcją Moonlight `MoonlightHostTests.cs:1461-1632` to wzór dla `native`. `MoonlightHostTests.cs` ma 81 atrybutów `[Fact]`/`[Theory]`.
- `tests/.../BrowserHostTests.ActionResult.cs:246` -- wzór `RepoRoot()` do testu źródła.
- `tools/check-native-tracer.ps1` (327 l.) -- dziś pisze `config\apps.json` użytkownika (`:94-96`, `:163-166`, przywraca `:304-305`), czyta `input.json` użytkownika `:144-147`, log użytkownika (`-LogsDir` `:56`); kroki N1–N4 na Notatniku `:174-284`; bez `-SelfTest`; `Get-Mark`/`Get-Since` `:105-111` (zostają, wpis 21).
- `tools/check-supervise.ps1` -- wzór stand-inu: build `:1771-1775` (`dotnet build tools/sdl-app-standin -c Release -o <tmp>\standin`), kafelek `Write-CheckConfig ... exe = $standinExe` `:1794`, `Test-ProcessIsStandIn` `:1680`. `tools/sdl-app-standin/Program.cs`: okno `SDL_app` bez właściciela, `WM_CLOSE` kończy proces; bez argumentu `stream` nie słucha `quit`.
- `tools/MediaStation.Checks.psm1` -- `Write-CheckConfig` `:961` (input/settings z `tools/samples/config`, `longPressMs` 600), `Get-FolderHash` `:811`, `Get-ProcessesUnder` `:844`, `Stop-ProcessesUnder` `:869`, `Get-UserLogStartProblems`, `Test-PathUnderFolder`, `Send-ShellTileKey -NoLeadIn` `:738`, `Get-NotepadProcessCount` `:691`. `tools/check-checks-module.ps1`: `$foregroundChecks` `:306` (ma `check-native-tracer.ps1`), reguła `$moved`, `module-calls-exported`; `tools/run-all-check-selftests.ps1` sam znajdzie nowy `-SelfTest`.
- Stan przy planie: Orchestrator przy starcie wysyła `ProbeExisting` dla każdej pozycji bez czekania (`Orchestrator.Startup.cs:27`); fakt `Adopted: true` w `Starting` dla `native` daje `Foreground` (flaga okna adopcji tylko dla `web`, 11.5); wyjście MediaStation nie zatrzymuje aplikacji (`TeardownSequence` bez hostów). Wolne numery DW od DW-349.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.App/Hosts/HostSession.cs` (nowy) -- klasa `HostSession` (`Process`, `Adopted`, `Hwnd`, `Stopping`, `StopRequested`, `ExitReported` z dzisiejszymi komentarzami); `MoonlightHost` dziedziczy ją we własnej sesji z `Exe`, `Host` -- DW-319.
- [x] `src/MediaStation.App/Hosts/ProcessAppHost.cs` (nowy) -- abstrakcyjna `ProcessAppHost<TSession> : IAppHostPort where TSession : HostSession` wg Design Notes: `Start`/`Stop`/`Probe` z `Task.Run` i `received`, sześć cichych komend (`Renew`, `Send*`), `_gate`, `_sessions`, `_exitsReported`, `RegisterForStart`, `TryRegisterAdopted`, `Unregister`, `MarkStopping`, `StopCoreAsync` (z wpisem `appStopped` z pól hosta), `WatchExit`, `LogAttached`, `TryReportExisting`/`ReportAdoptedSession`, `OpenCandidate`, `WaitForWindowAsync(received)` z końcowym `FindWindow`, `CloseAndKillAsync`, `Fail` (nazwa wpisu z hosta); stałe w niegenerycznej `HostTimes` (`GracefulClose` 5 s, `KillExit` 5 s, `Poll` 100 ms) i `HostWindow.Timeout(int startingTimeoutSeconds)` -- jedno miejsce kodu sesji, DW-319.
- [x] `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs`, `MoonlightCli.cs` -- przejście na bazę bez zmiany zachowania: własne zostają `StartCoreAsync` (klient, `clientNotFound`, diagnostyka, `moonlightStartFailed` info), `TryAdopt` (kandydaci z linii poleceń, `moonlightAdoptionSkipped`), `ProbeCore`, `FindWindow` (klasa `SDL_app`), stop z `quit`; `GracefulCloseTimeout` i `Src` dalej dostępne pod `MoonlightHost.` (aliasy do wartości z bazy); konstruktor bez zmian; `MoonlightCli.WindowTimeout` woła `HostWindow.Timeout` -- DW-319.
- [x] `src/MediaStation.App/Hosts/Native/NativeAppHost.cs` -- przejście na bazę; konstruktor dostaje `TimeSpan windowTimeout` (`> 0`); F1: `TryReportExisting` przed rejestracją startu (tylko z bezwzględnym `exe`), wspólny `TryAdopt` sondy i startu (bez wpisów pominięcia); F2: czekanie z bazy; opis klasy o F1, F2 i bazie; `MatchingRoots` zostaje -- F1, F2.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- `CreateNativeHost` podaje `HostWindow.Timeout(config.Settings.StartingTimeout)`; linia Moonlighta bez zmian -- F2.
- [x] `src/MediaStation.App/Platform/System/ProcessParentMap.cs` (nowy), `ProcessRoots.cs`, `Platform/Audio/ProcessTreeMatcher.cs` -- `ProcessParentMap.From(pairs)` (ciało dzisiejszego `ToParentMap`); `ProcessRoots` go woła i traci `using ...Audio`; `ProcessTreeMatcher.ToParentMap` woła `ProcessParentMap.From` -- F10.
- [x] `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` -- linki `HostSession.cs`, `ProcessAppHost.cs`, `ProcessParentMap.cs` (i każdy nowy plik źródła).
- [x] `tests/MediaStation.Core.Tests/NativeAppHostTests.cs` -- `Rig` `internal` z `TimeSpan? windowTimeout` (domyślnie `HostWindow.Timeout(30)`), `StartDelay`, `Forward`, licznikiem wywołań migawki ścieżek i blokadą jej pierwszego wywołania; test `:145` zastąpiony teorią terminu z konfiguracji (30 → 20 s, 10 → 8 s, porażka nie wcześniej i przed `+1 s`); nowe: termin od komendy przy wolnym stopie poprzedniej sesji, końcowe `FindWindow`, wiersze F1 z macierzy (wzór `MoonlightHostTests.cs:1461-1632`); dzisiejsze testy zostają zielone -- F1, F2.
- [x] `tests/MediaStation.Core.Tests/NativeAppLoopTests.cs` (nowy, wzór `MoonlightFailedStartLoopTests.Fixture`) -- (a) restart przy żywej aplikacji jednoinstancyjnej: sonda startowa wstrzymana na migawce, `LaunchApp`, start adoptuje, potem sonda: stan `notRunning→starting→foreground`, 0 startów, 0 `nativeStartFailed`, 0 `warn`; (b) brak okna: `Failed` z `cause: CommandFailed`, `errorCode: WindowNotFound` przed terminem `Starting` (30 i 10 s), bez `TimerElapsed` -- F1, F2 na powierzchni pętli.
- [x] `tests/MediaStation.Core.Tests/HostSessionRaceTests.cs` (nowy) -- teorie po `native` i `moonlight` (adapter nad `NativeAppHostTests.Rig` i `MoonlightHostTests.Rig`, kolejność sterowana fake'ami): stop przed wyjściem, wyjście przed stopem, wyjście w trakcie stopu, start w trakcie stopu, drugi start w trakcie startu; w każdym `ProcessExited` raz na proces i kolejność `ProcessExited` przed `CommandCompleted` stopu; plus test źródła: wpisy `.Warn(<src>, "<nazwa>"` w `Hosts/Native/*.cs`, `Hosts/Moonlight/*.cs`, `Hosts/ProcessAppHost.cs`, `Hosts/HostSession.cs`, `Hosts/ProcessTreeStop.cs` to dokładnie `{nativeStartFailed, moonlightQuitFailed, processKillTimedOut}`, a dwa wpisy porażki startu są różne -- DW-319.
- [x] `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs` -- dodatkowa asercja źródła `HostWindow.Timeout(config.Settings.StartingTimeout)` w `CreateNativeHost`; asercja Moonlighta bez zmian.
- [x] `tools/check-native-tracer.ps1` -- izolacja z Always (bez `-LogsDir`; dowody dalej w `%LOCALAPPDATA%\MediaStation\logs\native-tracer-evidence-<ts>` plus kopia logu biegu); kafelki `native-tracer-notepad` (N1–N4 bez zmian kroków) i `native-tracer-standin`; build stand-inu jak `check-supervise.ps1`; przypadek R wg Design Notes; `-SelfTest` dla punktacji R i stand-inów na liniach w skrypcie (bez aplikacji, wychodzi przed `Wait-ForegroundLock`); help (kroki, kody wyjścia, gałęzie bez przebiegu na żywo) -- verify ticketu.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-319: linia `Update 2026-11-27 (auto), Dev 11.20 [ticket 11.20], ran on <maszyna>` (co zbudowano, commit, testy), `status` zostaje `open` (zamyka Ticket lead po E2E `pass`); nowy DW-349: `check-moonlight-host.ps1` i `check-moonlight-return.ps1` piszą `config\apps.json` i `settings.json` użytkownika (`owner: epic-deploy-resilience`, `severity: low`, naprawa jak 11.5 / DW-322).

**Acceptance Criteria:**
- Given czyste drzewo na bieżącej maszynie, when `dotnet test MediaStation.slnx`, then 0 błędów poza znanymi niestabilnymi z Verification, a wśród zielonych są nowe testy z Tasks.
- Given baseline i HEAD, when `dotnet test MediaStation.slnx --list-tests` filtrowane po `MoonlightHostTests`, `MoonlightFailedStartLoopTests`, `MoonlightQuitLoopTests`, `MoonlightCliTests`, then liczba testów jest ta sama, wszystkie przechodzą, a `git diff <baseline> -- <te cztery pliki>` jest pusty.
- Given `-SelfTest` kontroli `check-native-tracer.ps1` w Windows PowerShell 5.1 i pwsh 7, when biegnie bez aplikacji, then każdy przypadek PASS i exit 0; `check-checks-module.ps1`, `check-run-entries.ps1` i `run-all-check-selftests.ps1` kończą się 0 w obu edycjach.
- Given brak działającej MediaStation i Notatnika, when `check-native-tracer.ps1` biegnie na żywo, then `VERDICT PASS` (exit 0) z N1–N4 jak dziś i R1–R3 z Design Notes; hash `config\` użytkownika bez zmian.
- Given działająca MediaStation albo Notatnik, when `check-native-tracer.ps1` startuje, then `VERDICT could not run: <powód>` (exit 2) i nic nie zostaje zatrzymane.

## Implementation Notes

Etap dev, 2026-11-27 (auto), `bmad-build-auto` route `full`, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series; komenda z AGENTS.md, ponownie zidentyfikowana w tym etapie). Gałąź `ticket/11.20-parytet-hostow-nativeapphost-sprawdza-zywy-proces`, baseline `41d4730`. Implementacja w tej sesji, bez podagenta (instrukcja `bmad-build-auto` dla route `full`).

**Co zbudowano (DW-319, F1, F2, F10):**
- `src/MediaStation.App/Hosts/HostSession.cs` (nowy): klasa sesji (`Process`, `Adopted`, `Hwnd`, `Stopping`, `StopRequested`, `ExitReported`). `MoonlightHost.Session` dziedziczy ją i dodaje `Exe`, `Host`; `NativeAppHost` używa jej wprost.
- `src/MediaStation.App/Hosts/HostTimes.cs` (nowy): `HostTimes` (`GracefulClose` 5 s, `KillExit` 5 s, `Poll` 100 ms), `HostWindow.Timeout(int)` (formuła `clamp(startingTimeout − 2, 1, 20)` przeniesiona z `MoonlightCli.WindowTimeout`, które ją woła) i rekord `HostEntryNames` (cztery nazwy wpisów `error` z prefiksem hosta, literały w konstruktorze każdego hosta).
- `src/MediaStation.App/Hosts/ProcessAppHost.cs` (nowy): `ProcessAppHost<TSession>` z jednym kodem sesji: `Start` (znacznik `received` przed `Task.Run`), `Stop`, `Probe` (z łapaniem wyjątku pod nazwą `*ProbeFailed`), sześć cichych komend, `_gate`, `_sessions`, `_exitsReported`, `RegisterForStartAsync` (rejestracja przed startem plus zamknięcie poprzedniej sesji, `Task.Yield` po zamknięciu), `Unregister`, `MarkStopping`, `CloseAndKillAsync`, `StopCoreAsync` (wpis `appStopped` z polami hosta, sekcja DW-58, `CommandCompleted`), `WatchExit`, `LogAttached`, `TryAdopt` (wspólne: migawka okien, otwarcie kandydata ze sprawdzeniem `HasExited`, pierwsza rejestracja wygrywa), `TryReportExisting`/`ReportAdoptedSession`, `ProbeOwnSession`, `FindStartedWindow` (czekanie od komendy plus końcowe `FindWindow`), `ReportStarted`, `Fail`. Host dostarcza tylko: `WindowClass`, `StartCoreAsync`, `ProbeCore`, `StopSessionAsync` (pola `appStopped`), `OnAdoptionSkipped`.
- `MoonlightHost.cs`: dziedziczy bazę; zostają jego `StartCoreAsync` (klient, `clientNotFound`, diagnostyka, `moonlightStartFailed` na `info`), `TryAdopt` (kandydaci z linii poleceń, `moonlightAdoptionSkipped` z powodem `noStreamWindow`), stop z `quit` (`StopSessionWithQuitAsync`, `StopOutcome` z bazy). Konstruktor bez zmian; `GracefulCloseTimeout` dalej `internal static` pod `MoonlightHost`. Wpisy `warn`: dalej `moonlightQuitFailed` i `processKillTimedOut`.
- `NativeAppHost.cs`: dziedziczy bazę; konstruktor dostał `TimeSpan windowTimeout` (`> 0`, sprawdza baza). F1: `TryAbsoluteExe` (bezwzględny `exe`) i `TryReportExisting` przed rejestracją startu, wspólne `TryAdopt` sondy i startu (`MatchingRoots`), nowy wpis `error nativeAdoptionSearchFailed`. F2: `FindStartedWindow` z terminem z `startingTimeout` liczonym od komendy i końcowym `FindWindow`. `nativeStartFailed` (`warn`) bez zmian.
- `CompositionRoot.cs`: `CreateNativeHost` dostaje `HostWindow.Timeout(config.Settings.StartingTimeout)`; linia Moonlighta bez zmian.
- F10: `Platform/System/ProcessParentMap.cs` (nowy, `From(pairs)`); `ProcessRoots` woła go i nie ma `using ...Platform.Audio`; `ProcessTreeMatcher.ToParentMap` woła `ProcessParentMap.From`.
- `tools/check-native-tracer.ps1`: izolowany data root (`<tmp>\app\current`, `install.json`, `Write-CheckConfig`, log w `<tmp>\data\logs`), kafelki `native-tracer-notepad` (N1–N4 bez zmian kroków) i `native-tracer-standin` (build `tools/sdl-app-standin` do `<tmp>\standin`), przypadek R1–R3 z Design Notes, czyste funkcje punktacji `Get-AdoptRunProblems` / `Get-AdoptStopProblems` i `-SelfTest` (mutacje z Design Notes), mutex i Notatnik jako warunki wstępne (exit 2), hash `config\` użytkownika, `Get-UserLogStartProblems`, `Stop-ProcessesUnder` tylko pod `<tmp>`; parametr `-LogsDir` usunięty (dowody w `%LOCALAPPDATA%\MediaStation\logs\native-tracer-evidence-<ts>`).

**Testy:** `NativeAppHostTests.cs` (`Rig`, `FakeProcess`, `FakeWindows` `internal`; `Rig` z `windowTimeout`, `StartDelay`, `Forward`, licznikiem i blokadą migawki ścieżek; test stałego 20 s zastąpiony teorią 30→20 s i 10→8 s; nowe: termin od komendy, restart z wolnym stopem poprzedniej sesji, końcowe `FindWindow`, wiersze F1 z macierzy, wyścig sondy ze startem), `NativeAppLoopTests.cs` (nowy: restart przy żywej aplikacji i brak okna pod prawdziwą pętlą), `HostSessionRaceTests.cs` (nowy: pięć scenariuszy wyścigu po `native` i `moonlight` oraz test źródła zbioru wpisów `warn`), `CompositionRootStartupOrderTests.cs` (asercja `HostWindow.Timeout(config.Settings.StartingTimeout)`), `MediaStation.Core.Tests.csproj` (linki nowych plików). Cztery pliki Moonlight (`MoonlightHostTests.cs`, `MoonlightFailedStartLoopTests.cs`, `MoonlightQuitLoopTests.cs`, `MoonlightCliTests.cs`) bez zmian.

**Decyzje i niespodzianki (2026-11-27 (auto)):**
- `Task.Yield()` w `RegisterForStartAsync` po zamknięciu poprzedniej sesji: zamknięcie kończy się wewnątrz wywołania zegara (`CancellationTokenSource` z `TimeProvider`), a dalszy start blokuje się w czekaniu na okno. Bez tego test z `FakeTimeProvider` wisiał (kontynuacja szła na wątku, który przesuwa zegar). W produkcji zmiana nic nie zmienia poza tym, że czekanie nie blokuje wątku timera.
- Powód pominięcia kandydata w bazie to `noWindow`; `MoonlightHost.OnAdoptionSkipped` zapisuje go jako `noStreamWindow`, więc wpis Moonlighta jest ten sam co przed zmianą.
- Adopcja `native` otwiera teraz proces przez wspólne `OpenCandidate` (z `HasExited` i łapaniem wyjątku), czego `ProbeCore` `native` nie robił; martwy kandydat jest pomijany, nie adoptowany.
- Test kontroli skryptów PowerShell: `-SelfTest` przechodzi w Windows PowerShell 5.1 i pwsh 7 (21 przypadków).

**Lista przeniesień wpisów logu (przed → po; nazwy i pola bez zmian, 2026-11-27 (auto)):**
- `appWindowAttached`, `processExited`, `exitAlreadyReported`, `appStopped`: pisze `ProcessAppHost` (dla obu hostów, te same nazwy i pola; `appStopped` ma `appId`, `cmdId` i pola hosta: `graceful`, a w Moonlighcie dodatkowo `stage`). Powód: DW-319, jedno miejsce kodu sesji.
- `nativeProbeFailed`, `nativeWatchFailed`, `nativeCommandFailed`, `moonlightProbeFailed`, `moonlightWatchFailed`, `moonlightCommandFailed` (`error`): pisze baza, nazwy przychodzą w `HostEntryNames` jako literały konstruktora hosta.
- `moonlightAdoptionSearchFailed` (`error`): pisze baza (`LogSearchFailed`), nazwa z `HostEntryNames`; `nativeAdoptionSearchFailed` (`error`) jest jedyną nową nazwą (F1).
- `moonlightAdoptionSkipped` (`info`, powód `noStreamWindow` albo `processGone`): zostaje w `MoonlightHost` (`OnAdoptionSkipped`); `native` nie loguje pominięć.
- `appLaunch`: zostaje w obu hostach (pola różne: `removedEnvironment` tylko Moonlight).
- `nativeStartFailed` (`warn`), `moonlightStartFailed` (`info`), `moonlightQuit*`, `moonlightStreamWindowGone`, `moonlightDiagnosticsFailed`: zostają w swoich hostach.
- Zbiór wpisów `warn` hostów przed i po: `{nativeStartFailed, moonlightQuitFailed, processKillTimedOut}` (pilnuje go `HostSessionRaceTests.The_warn_entries_of_the_hosts_keep_their_names_and_the_two_start_failures_stay_apart`).

**Etap dev 2 (2026-11-27 (auto)), poprawka porażki N2 z E2E 1:** zmieniono tylko kontrolę, nie hosty. `tools/check-native-tracer.ps1`: nowa czysta funkcja `Get-NotepadWindowProblems` (klasa okna musi być `Notepad`; tytuł zawiera nazwę pliku kontroli albo jest gołym tytułem Notatnika, z opcjonalną gwiazdką i przyrostkiem ` - Notatnik`/` - Notepad`; tytuł z inną nazwą dokumentu to porażka). N2 czeka do 5 s na nazwę pliku w tytule (`Wait-WindowTitle`), potem ocenia to, co jest. Tożsamość okna dowodzą dalej `rootPid` równy pidowi `appLaunch`, `adopted: false`, `appStateChanged` i okno na wierzchu (bez osłabienia), do tego pid właściciela okna trafia do `Note` i dowodów. Sprzątanie Notatnika w `finally` znajduje okno także po pidzie właściciela okna z N2, bo tytuł może nie mieć nazwy pliku. Nazwy wpisów i kroki R1–R3 bez zmian; `-SelfTest` ma 14 nowych przypadków `N2: ...`. To samo założenie jest w `tools/check-osk-netflix/foreground.ps1` (krok F1): poza zakresem, zapisane jako DW-350.

## Plan Change Log

## Review Triage Log

### 2026-11-27 — Review pass
- verdicts: 27 findings — high 0, medium 0, low 15, false 12, maybe-false 0
- findings:
  - Blind Hunter:
    - `[low]` `[reject]` `await Task.Yield()` w `RegisterForStartAsync` zmienia wątek kontynuacji restartu Moonlighta, a opis mówi „bez zmiany zachowania" — wpływ to tylko wątek (zegar testowy nie blokuje się), testy restartu Moonlighta przechodzą bez zmian; dopisane do Implementation Notes i do aktualizacji DW-319, bez zmiany kodu.
    - `[low]` `[reject]` brak testu Stopu w szczelinie między rejestracją a ustawieniem `Process` — zachowanie sprzed zmiany (ta sama reguła `none` w `CloseAndKillAsync`), ticket żąda trzech kolejności stop / wyjście / start i są pokryte; test szczeliny nie jest wymagany.
    - `[low]` `[reject]` powód pominięcia `noWindow` mapowany na `noStreamWindow` jako gołe napisy — zmiana jednej strony wywala istniejący test Moonlighta (`Start_with_a_client_that_has_no_stream_window...` czyta `noStreamWindow`), więc rozjazd zostałby wykryty; poprawka dodałaby stałe bez korzyści.
    - `[false]` `[reject]` wyciek uchwytu procesu przy przegranym wyścigu rejestracji — `IHostProcess` nie ma `Dispose`, a kod sprzed zmiany (oba hosty) porzucał sesję tak samo; nic nowego.
    - `[low]` `[patch]` test `A_probe_racing_a_start` czekał tylko na dwa fakty i stałe 100 ms, a asercja wymaga `CommandCompleted` — przy obciążeniu mogła być zbyt wczesna; test czeka teraz na `CommandCompleted` (`Rig.WaitCompleted`). Reszta punktu (regex tylko literałów, `Thread.Sleep` w teście pętli) — `[false]`: literały są wymaganiem planu, a ten sam wzorzec czekania mają istniejące testy.
    - `[false]` `[reject]` brak testów granic `HostWindow.Timeout` — formuła ma testy granic w `MoonlightCliTests.cs` (to samo wywołanie przez `MoonlightCli.WindowTimeout`), a `native` woła tę samą funkcję.
    - `[low]` `[patch]` kontrola buduje stand-in z `2>&1` pod `$ErrorActionPreference = 'Stop'` (5.1 zamienia stderr na błąd) i pisze `obj/` w repo — wywołanie ma teraz `Continue` w bloku (sąd po kodzie wyjścia), a opis kontroli mówi o folderach budowania (git-ignorowane) jako jedynym zapisie poza `<tmp>`; ten sam wzór ma `check-supervise.ps1`.
    - `[low]` `[patch]` R2 zależy od stałych 5 s po `snapshotPublished` (powolne zapytanie sondy o ścieżki obrazów mogło trafić w okno już pokazane) — czekanie 10 s z komentarzem, nieużywany `$mark` usunięty.
    - `[false]` `[reject]` usunięcie `-LogsDir` bez sprawdzenia wołających — `git grep` po repo i artefaktach nie znajduje wołającego z `-LogsDir`; usunięcie jest w planie (Tasks) z uzasadnieniem.
    - `[false]` `[reject]` `-SelfTest` nie jest w żadnym biegu — `tools/run-all-check-selftests.ps1` znajduje go sam (wiersze `check-native-tracer [5.1]` i `[7]` w wyniku); duplikat listy dozwolonych ostrzeżeń i brak mutacji gałęzi `probe` to kosmetyka (`low`, odrzucone: poprawka tylko dodałaby kod).
    - `[low]` `[reject]` `MoonlightHost` bez biegu na żywo, DW-349 jako `low` — decyzja planu (2026-11-27 (auto)): niezmienione testy Moonlighta i testy wyścigu są dowodem, a bieg na żywo w zbiorczym odbiorze; punkt trafia do `Open` handoffu, severity zostaje.
    - `[false]` `[reject]` linki testowe jako krucha lista — tylko `MediaStation.Core.Tests.csproj` linkuje `ProcessRoots.cs` i `ProcessTreeMatcher.cs` (grep), a rozwiązanie buduje się w całości.
    - `[low]` `[patch]` drobiazgi: druga pusta linia po `namespace` w `NativeAppHost.cs` usunięta; reszta (trzy typy w `HostTimes.cs`, pola `protected readonly`, aliasy `Src`, nadpisanie `out`) — `[low]` `[reject]`: kosmetyka bez nazwanej szkody.
  - Edge Case Hunter:
    - `[low]` `[reject]` Stop w czasie wyszukiwania adopcji (przed rejestracją sesji) kończy się bez sesji, a potem start adoptuje albo uruchamia proces — ta sama kolejność ma `MoonlightHost` od 10.7 i plan każe iść „wzorem `TryReportExisting`"; okno to czas jednego zapytania o procesy, skutkiem jest aplikacja żywa przy kafelku `notRunning`, którą następne OK adoptuje; poprawka wymaga stanu zastępczego sesji.
    - `[low]` `[patch]` komentarz „sesja jest rejestrowana przed startem procesu, więc Stop z szczeliny nie ginie" nie obejmuje już wyszukiwania adopcji `native` — komentarz w `NativeAppHost.StartCoreAsync` mówi o tym wprost.
    - `[low]` `[reject]` termin całkowicie zużyty przed `Process.Start` — proces startuje, dostaje jedno szukanie i jest zabijany jako `windowTimeout`; to zachowanie `MoonlightHost` od 10.4 (test „okno przy końcu terminu" pokrywa jego dobrą stronę), a poprawka dodałaby gałąź i zmieniła kody porażki.
    - `[low]` `[patch]` R2 z 5 s (jak wyżej) — poprawione razem z pierwszym wierszem o R2.
    - `[low]` `[reject]` `Task.Yield` zmienia czas restartu Moonlighta — jak pierwszy wiersz Blind Huntera.
  - Verification Gap Reviewer:
    - brak wpisów („No verification gaps found").
  - Intent Alignment Auditor (opis, bez wad; wiersze informacyjne):
    - `[false]` `[reject]` opis, nie wada: kontrola `check-native-tracer.ps1` przepisana szerzej niż „dodaje przypadek" (izolowany data root, `-SelfTest`, bez `-LogsDir`, DW-349) — to wymaga plan (Always: izolacja, AGENTS: nie pisać `config\` użytkownika), nie nadmiar.
    - `[false]` `[reject]` opis, nie wada: termin okna łączy z `startingTimeout` tylko skrót źródła w `CompositionRootStartupOrderTests` — ten sam wzór co dla Moonlighta od 10.4; tak zostaje.
    - `[false]` `[reject]` opis, nie wada: launcher Plexa (korzeń kończy się przed oknem) nie jest odtwarzany — zapisane w ticketach jako best-effort i zbiorczy odbiór (RM1).
    - `[false]` `[reject]` opis, nie wada: czasu wysłania sondy startowej nie zmieniono; adopcja przy starcie sprawia, że kolejność nie ma znaczenia (test pętli z wstrzymaną sondą).
    - `[false]` `[reject]` opis, nie wada: R3 przyjmuje obie gałęzie, a R2 wymusza gałąź startu — tak w Design Notes.
    - `[false]` testy wyścigu używają prawdziwych wątków zamiast bazy z atrapą — ticket żąda testów „na fake'ach z kontrolowaną kolejnością" dla obu hostów i to jest zrobione (`HostSessionRaceTests`).
    - `[low]` `[reject]` wpisy `error` (`*WatchFailed`, `*CommandFailed`) nie są w teście źródła — test ma pilnować zbioru `warn` (ticket); nazwy `error` są literałami w konstruktorach, ich zmiana jest widoczna w diffie.
    - `[false]` `[reject]` opis, nie wada: zmiany poza „bez zmiany zachowania": `Task.Yield`, `OpenCandidate` w adopcji `native`, `ProbeSafe` — wszystkie zapisane w Implementation Notes.
    - `[low]` `[reject]` granice progu `HostWindow.Timeout` (1–2 s) bez testów w ticketach — pokryte `MoonlightCliTests`.

## Design Notes

**Baza (DW-319).** Szkic podziału (nazwy wiążące, ciała dowolne):

```csharp
internal abstract class ProcessAppHost<TSession> : IAppHostPort where TSession : HostSession
{
    protected ProcessAppHost(ILog log, Action<IOrchestratorMessage> post, IWindowApi windows,
        Func<IReadOnlyList<KeyValuePair<int,int>>> parents, Func<int, IHostProcess?> open,
        Func<long, bool> postClose, TimeProvider time, HostEntryNames names);   // literały: probe/watch/command/searchFailed
    protected abstract Task StartCoreAsync(StartApp command, long received);
    protected abstract void ProbeCore(ProbeExisting command);
    protected abstract Task<IReadOnlyDictionary<string, object?>> StopSessionAsync(TSession s, StopApp c); // pola appStopped poza appId, cmdId
    protected abstract WindowInfo? FindWindow(int rootPid);
}
```

`StopCoreAsync` bazy: `TakeForStop` (pod `_gate`: usunięcie sesji i flagi raportu) → `StopSessionAsync` hosta → `info appStopped {appId, cmdId, …pola hosta}` → sekcja DW-58 (`exitAlreadyReported` albo `processExited {cause: stop}` + `ProcessExited`) → `CommandCompleted`. `RegisterForStart` zwraca poprzednią sesję (już `Stopping`), host zamyka ją `CloseAndKillAsync` jak dziś.

**Nazwy wpisów przed → po.** `native`: `appLaunch`, `appWindowAttached`, `appStopped {appId, cmdId, graceful}`, `exitAlreadyReported`, `processExited` (info); `nativeStartFailed`, `processKillTimedOut` (warn); `nativeProbeFailed`, `nativeWatchFailed`, `nativeCommandFailed` (error) → te same plus `nativeAdoptionSearchFailed` (error, F1). `moonlight`: wszystkie dzisiejsze (`moonlightStartFailed`, `moonlightAdoptionSkipped`, `moonlightQuit*`, `moonlightStreamWindowGone`, `appStopped` z `stage`, `moonlightAdoptionSearchFailed`, `moonlightDiagnosticsFailed`, …) → bez zmian. Przeniesienia: `processExited`, `exitAlreadyReported`, `appStopped`, `appWindowAttached` piszą teraz metody bazy (te same nazwy i pola); nazwy z prefiksem hosta przychodzą do bazy w `HostEntryNames` jako literały.

**Przypadek R w `check-native-tracer.ps1`** (po N4 i zamknięciu pierwszej instancji; konfiguracja tylko z kafelkiem `native-tracer-standin`, `exe` = `<tmp>\standin\sdl-app-standin.exe`, `args` puste):
- R1: instancja M2, OK startuje stand-in P z oknem H (`appLaunch`, `adopted: false`, `foreground`); zamknięcie M2 przez `CloseMainWindow` (exit 0); P żyje i jest jedynym procesem spod `<tmp>\standin`.
- R2 (gałąź startu, deterministyczna): kontrola ukrywa H (`ShowWindow` `SW_HIDE`), startuje M3, czeka na `snapshotPublished` i 5 s (sonda startowa nie widzi ukrytego okna), sprawdza 0 `appWindowAttached` w M3, pokazuje H (`SW_SHOWNA`), OK na kafelku. Oczekiwane w M3: `notRunning>starting`, jeden `appWindowAttached {adopted: true, rootPid: P, hwnd: H}`, `starting>foreground`, H na wierzchu, 0 `appLaunch`, 0 `nativeStartFailed`, jeden proces stand-inu (P). Gałąź inna niż `start` to FAIL z tą przyczyną. Zamknięcie M3 jak w R1.
- R3 (szybkie OK): M4 z widocznym H, OK z `-NoLeadIn` zaraz po `snapshotPublished`. Oczekiwane: `appWindowAttached {adopted: true}` z P i H, `foreground`, 0 `appLaunch`, jeden proces stand-inu; gałąź (`start`: `notRunning>starting` przed faktem; `probe`: `notRunning>background`, potem `background>foreground`) zapisana w dowodach, obie przyjęte. Potem Zamknij z AppMenu: `appStopped {graceful: true}`, jeden `processExited {cause: stop}`, P i H zniknęły, 0 procesów spod `<tmp>\standin`.
- W każdej instancji 0 `warn`/`error` poza `appIconMissing`. Punktacja R to czyste funkcje na wpisach jednej instancji (wejście: wpisy, `appId`, P, H, oczekiwana gałąź), sprawdzane przez `-SelfTest` mutacjami: `appLaunch` obecny, `adopted: false`, inny P albo H, `nativeStartFailed`, wpis `warn`, gałąź `probe` przy oczekiwanym `start`, dwa procesy stand-inu.

## Verification

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- expected: 0 błędów i 0 ostrzeżeń.
- `dotnet test MediaStation.slnx` -- expected: 0 błędów. Mogą paść tylko `ForegroundTextSinkNotepadTests`, `OskWindowCornerHoverTests` (pulpit), DW-344 (`SuperviseStartInfoTests`) i DW-348 (`SingleInstanceTests`); każdy taki zapisać z nazwą i powtórzeniem.
- `dotnet test MediaStation.slnx --list-tests` na baseline i na HEAD, liczba wierszy z `MoonlightHostTests`, `MoonlightFailedStartLoopTests`, `MoonlightQuitLoopTests`, `MoonlightCliTests` -- expected: równa; `git diff <baseline> -- tests/MediaStation.Core.Tests/MoonlightHostTests.cs tests/MediaStation.Core.Tests/MoonlightFailedStartLoopTests.cs tests/MediaStation.Core.Tests/MoonlightQuitLoopTests.cs tests/MediaStation.Core.Tests/MoonlightCliTests.cs` pusty.
- `git grep -n "using MediaStation.App.Platform.Audio" -- src/MediaStation.App/Platform/System/ProcessRoots.cs` -- expected: brak wyniku (F10).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-native-tracer.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-native-tracer.ps1 -SelfTest` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1`, `pwsh -NoProfile -File tools/check-checks-module.ps1` i `pwsh -NoProfile -File tools/check-run-entries.ps1` -- expected: każdy exit 0 (merge check `tools/*.ps1`).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1` i `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- expected: `SELFTESTS PASS`, exit 0, wśród wierszy `check-native-tracer` w 5.1 i 7 (merge check `tools/`, ok. 7 min na bieg).
- Merge checks `web/`, `check-netflix-dpad`, `check-netflix-pause`, `check-home-s10` z `_bmad/custom/fp-orchestrator.toml` -- nie dotyczą (gałąź tych ścieżek nie zmienia).

**E2E (fp-e2e stage):**
- Przed i po każdym biegu na żywo: hash `%LOCALAPPDATA%\MediaStation\config` (`Get-FolderHash`) ten sam; brak procesu `MediaStation` i Notatnika przed startem.
- `tools/check-native-tracer.ps1` na opublikowanym Release (`dotnet publish` jak dziś) -- `VERDICT PASS`, exit 0: N1–N4 na Notatniku jak dziś; R1–R3 z Design Notes; zapisać gałąź R3 (`start` albo `probe`); gałąź `probe` R3 nie jest porażką, gałąź startu pokrywa R2.
- `tools/check-supervise.ps1` (bez `-Netflix`) -- `VERDICT PASS`, exit 0: regresja kodu sesji `native` pod supervisorem (adopcja stand-inu po restarcie w biegach K i H, śmierć procesu w biegu A, bieg F).
- Plex HTPC (best-effort, RM1): gdy jest zainstalowany na bieżącej maszynie i nie działa, ręczny bieg z izolowanym data rootem: start z kafelka, restart MediaStation, szybkie OK → `adopted`, jedna instancja. Gdy go nie ma: nie dotyczy z powodem, do zbiorczego odbioru na UM760.
- `MoonlightHost` na żywo: nie dotyczy w tym tickecie (`check-moonlight-host.ps1` i `check-moonlight-return.ps1` piszą `config\` użytkownika, DW-349); dowodem są niezmienione testy Moonlight i nowe testy wyścigu; prawdziwy klient z hostem `alder` w zbiorczym odbiorze.

**Wyniki etapu dev (2026-11-27 (auto), ran on UM760: MEDIASTATION, F7BSI, EliteMini Series):**
- `dotnet build MediaStation.slnx -c Release`: 0 błędów; 0 ostrzeżeń w `src/`; 5 ostrzeżeń w projektach testów, wszystkie w plikach, których gałąź nie zmienia (`ApplyVersionRequestWatcherTests`, `PointerInputTests`, `ReadinessSignalTests`, `OrchestratorLoopTests`: stan z baseline).
- `dotnet test MediaStation.slnx -c Release`: pierwszy bieg 5416 testów, 0 porażek, 1 pominięty (opt-in DW-301); po łatkach przeglądu: bieg A 1 porażka w `MediaStation.App.Tests` (nazwa nie zapisana, to nie jest kod gałęzi; znane niestabilne: DW-344, DW-348, testy pulpitu), `MediaStation.App.Tests` osobno 351 z 351, biegi B i C pełne 5416 testów, 0 porażek, 1 pominięty. Nowe testy: `NativeAppHostTests` (termin z konfiguracji 30→20 s i 10→8 s, termin od komendy, restart z wolnym stopem 20 s, końcowe `FindWindow`, wiersze F1 z macierzy, wyścig sondy ze startem), `NativeAppLoopTests` (3), `HostSessionRaceTests` (11, w tym test źródła zbioru `warn`), asercja w `CompositionRootStartupOrderTests`.
- `dotnet test ... --list-tests`: wiersze `MoonlightHostTests`, `MoonlightFailedStartLoopTests`, `MoonlightQuitLoopTests`, `MoonlightCliTests` identyczne na baseline `41d4730` i na HEAD (175 = 175, `diff` pusty; wszystkie testy 4977 → 5003); `git diff 41d4730 -- <cztery pliki>` pusty.
- `git grep -n "using MediaStation.App.Platform.Audio" -- src/MediaStation.App/Platform/System/ProcessRoots.cs`: brak wyniku (F10).
- `tools/check-native-tracer.ps1 -SelfTest` w Windows PowerShell 5.1 i pwsh 7: 21 przypadków PASS, exit 0.
- `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` w obu edycjach: exit 0.
- `tools/run-all-check-selftests.ps1` w obu edycjach: `SELFTESTS PASS: 24 checks x 2 editions` (411,8 s i 404,9 s), wśród wierszy `check-native-tracer [5.1]` i `[7]`.
- Przegląd (`thorough`, cztery soczewki): 27 wpisów, 0 `high`, 0 `medium`, 4 łatki `low` (czekanie testu wyścigu na `CommandCompleted`; build stand-inu pod `Continue` i opis; R2 czeka 10 s zamiast 5 s; komentarz i pusta linia w `NativeAppHost`), reszta odrzucona z powodem (`## Review Triage Log`).
- Nie uruchomiono (zgodnie z briefem): E2E na żywo (`check-native-tracer.ps1` na publikacji Release, `check-supervise.ps1`, Plex HTPC): robi je osobna sesja `fp-e2e`.

**Wyniki etapu dev 2 (2026-11-27 (auto), ran on UM760: MEDIASTATION, F7BSI, EliteMini Series; poprawka kontroli po porażce N2 w E2E 1):**
- `tools/check-native-tracer.ps1 -SelfTest` w Windows PowerShell 5.1 i pwsh 7: exit 0, w tym 14 nowych przypadków `N2: ...` (pusty tytuł, goły `Notatnik`/`Notepad`, `Untitled - Notepad`, `Bez tytulu - Notatnik`, gwiazdka niezapisanych zmian, tytuł z nazwą pliku w innej wielkości liter; porażka dla: inny dokument w tytule (z gwiazdką i bez), tytuł innego programu, pusty tytuł, inna klasa okna przy gołym tytule i przy nazwie pliku w tytule, brak klasy).
- `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` w obu edycjach: exit 0.
- `tools/run-all-check-selftests.ps1` w obu edycjach: `SELFTESTS PASS: 24 checks x 2 editions` (406,3 s i 403,9 s, 0 nieudanych biegów), wiersze `check-native-tracer [5.1]` i `[7]` PASS.
- `dotnet test MediaStation.slnx -c Release`: 5415 zakończonych powodzeniem, 0 niepowodzeń, 1 pominięty (opt-in DW-301). Kod `src/` i testy bez zmian w tym etapie (zmiana tylko `tools/check-native-tracer.ps1` i `deferred-work.md`).
- Bieg na żywo `check-native-tracer.ps1` nie był uruchamiany (zgodnie z briefem robi go osobna sesja `fp-e2e`); poprawka została sprawdzona tylko samotestem i regułami modułu.
- Przegląd niezależnymi soczewkami: nie powtarzano dla tej poprawki (jedna funkcja o 14 liniach, tylko skrypt kontroli, bez zmiany `src/`); `followup_review_recommended` zostaje `false`, bo żadna łatka przeglądu nie powstała w tym etapie.

## Auto Run Result

Status: ready-for-dev (HALT po planowaniu, zgodnie z wywołaniem `11.20 full. Halt after planning.`).
Etap plan, `bmad-build-auto` route `full` (pinned), 2026-11-27 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series; komenda z AGENTS.md). Gałąź `ticket/11.20-parytet-hostow-nativeapphost-sprawdza-zywy-proces`, HEAD 41d4730821f2e135ac99d99d3654afde9ed3e082, drzewo czyste przed planem. Render skilla: pierwszy bieg `render_skill.py` dał `[WinError 5]` przy publikacji, drugi przez `tools/render-skill-retry.py` przeszedł (AGENTS.md).
Decyzje planu (2026-11-27 (auto)): wspólna baza jako abstrakcyjna `ProcessAppHost<TSession>` z `HostSession`; termin okna `native` z tej samej formuły co Moonlight (`clamp(startingTimeout − 2, 1, 20)`), przeniesionej do `HostWindow.Timeout`; jedna nowa nazwa wpisu `nativeAdoptionSearchFailed` (`error`), zbiór `warn` bez zmian; `check-native-tracer.ps1` przechodzi na izolowany data root, bo dziś pisze `config\apps.json` użytkownika; gałąź startu w R2 jest deterministyczna dzięki ukryciu okna stand-inu na czas sondy; Moonlight na żywo nie dotyczy (DW-349, nowy wpis do dodania przez dev).
HALT: wykonany punkt 2 protokołu HALT z `workflow.md` (ticket z drzewa, status końcowy `ready-for-dev`, nie `blocked`, więc bez `tickets.py mark`): `status` we frontmatterze i ta sekcja; punkt 3: „On Complete” jest puste, workflow zakończony. Sesja: `CLAUDE_CODE_SESSION_ID` a4292709-0bf4-4a81-ad74-c8d5abdb3e05.

### Etap dev (2026-11-27 (auto), `bmad-build-auto` route `full`, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series)

Status: built.
- Co zbudowano: wspólna baza `ProcessAppHost<TSession>` (DW-319) z testami wyścigu dla `native` i `moonlight`; `NativeAppHost` sprawdza żywy proces przed startem i adoptuje go zamiast startować drugi (F1); czekanie `native` na okno bierze termin z `startingTimeout`, liczy od komendy i kończy końcowym `FindWindow` (F2); `ProcessRoots` nie zależy od warstwy audio (F10); `tools/check-native-tracer.ps1` ma izolowany data root, kafelek stand-inu, przypadek R1–R3 i `-SelfTest`; DW-349 dopisany, DW-319 zaktualizowany (zostaje `open`).
- Pliki: `src/MediaStation.App/Hosts/{HostSession,HostTimes,ProcessAppHost}.cs` (nowe), `Hosts/Moonlight/{MoonlightHost,MoonlightCli}.cs`, `Hosts/Native/NativeAppHost.cs`, `CompositionRoot.cs`, `Platform/System/{ProcessParentMap,ProcessRoots}.cs`, `Platform/Audio/ProcessTreeMatcher.cs`; testy `NativeAppHostTests.cs`, `NativeAppLoopTests.cs` (nowy), `HostSessionRaceTests.cs` (nowy), `CompositionRootStartupOrderTests.cs`, `MediaStation.Core.Tests.csproj`; `tools/check-native-tracer.ps1`; `deferred-work.md`.
- Przegląd: 27 wpisów (15 `low`, 12 `false`), 4 łatki zastosowane (wszystkie `low`), 0 odroczonych, 23 odrzucone z powodem w `## Review Triage Log`. `followup_review_recommended: false` (żadna łatka `high`, mniej niż dwie `medium`).
- Weryfikacja: wyniki w `## Verification` (build 0 błędów, `dotnet test` 5416 testów, lista testów Moonlighta identyczna, selftesty 24 x 2 edycje, merge checks `tools/`).
- Ryzyka resztkowe: (1) bieg na żywo `check-native-tracer.ps1` (N1–N4, R1–R3) nie był uruchamiany w tym etapie; skrypt przeszedł tylko `-SelfTest`, parsowanie w 5.1 i 7 i reguły `check-checks-module`; to zadanie etapu `fp-e2e`. (2) `MoonlightHost` po przejściu na bazę nie ma biegu na żywo (kontrole Moonlighta piszą `config\` użytkownika, DW-349); dowodem są niezmienione testy Moonlighta i nowe testy wyścigu, a prawdziwy klient z hostem `alder` idzie do zbiorczego odbioru. (3) Stop w czasie wyszukiwania adopcji (przed rejestracją sesji) kończy się bez sesji, jak w `MoonlightHost` od 10.7 (wiersz przeglądu `low`, odrzucony). (4) Prawdziwy Plex HTPC (korzeń kończący się przed oknem, RM1) to best-effort i zbiorczy odbiór na UM760.

### Etap dev 2 (2026-11-27 (auto), `bmad-build-auto` route `full`, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series)

Status: built.
- Co zrobiono: poprawka asercji tożsamości okna N2 w `tools/check-native-tracer.ps1` po porażce E2E 1 (Notatnik z Windows 11 daje tytuł `Notatnik` bez nazwy pliku). Reguła w czystej funkcji `Get-NotepadWindowProblems` (klasa `Notepad`; tytuł z nazwą pliku albo goły tytuł Notatnika; inny dokument w tytule to porażka), czekanie do 5 s na nazwę pliku, pid właściciela okna w dowodach i w sprzątaniu, 14 nowych przypadków `-SelfTest`. R1–R3, nazwy wpisów i kod `src/` bez zmian. Pozostałe założenie o tytule w `tools/check-osk-netflix/foreground.ps1` to DW-350 (nie ruszane).
- Pliki: `tools/check-native-tracer.ps1`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-350), ten plan.
- Przegląd: niezależny przegląd nie był powtarzany dla tej poprawki skryptu kontroli (zob. `## Verification`); żadnych łatek ani odroczeń; `followup_review_recommended: false`.
- Weryfikacja: `-SelfTest` w 5.1 i 7 exit 0, `check-checks-module` i `check-run-entries` w obu edycjach exit 0, `run-all-check-selftests` `SELFTESTS PASS: 24 checks x 2 editions` w obu edycjach, `dotnet test` 5415 zielonych, 0 porażek, 1 pominięty.
- Ryzyka resztkowe: poprawka nie była uruchomiona na żywo (to zadanie kolejnego etapu `fp-e2e`); jeśli Notatnik zwróci jeszcze inną klasę okna niż `Notepad` (wersja inna niż na UM760), N2 nadal padnie, tym razem z nazwaną przyczyną klasy.

## E2E checks

Etap `fp-e2e`, attempt 1, 2026-11-27 04:45-04:57 UTC (05:45-05:57 czasu lokalnego), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series; komenda z AGENTS.md). HEAD `8dfb9703d58355c8a22efdb1913413c92fe2142e`, gałąź `ticket/11.20-parytet-hostow-nativeapphost-sprawdza-zywy-proces`. Publikacja: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` (exit 0). Przed biegami: brak procesów `MediaStation`, Notatnika i stand-inu. Hash `%LOCALAPPDATA%\MediaStation\config` (`Get-FolderHash`) przed biegami, po biegach `check-native-tracer` i po biegach `check-supervise`: `AD105C3C400168A24B3DBA634A2F0F8B352280087C06943C49DA235B7B7C7EF0` (bez zmian). Po biegach brak procesów `MediaStation`, `sdl-app-standin`, Notatnika i zadań `MediaStation-Check*`. Host Moonlight `alder` (port 47989): sonda o 05:45:48 odpowiada, druga sonda o 05:56:53 odpowiada. Nie uruchamiano `check-moonlight-host.ps1` ani `check-moonlight-return.ps1` (DW-349).

| # | Co dowodzi | Komenda | Wynik | Dowód |
|---|-----------|---------|-------|-------|
| 1 | N1, N2b, N2c, N3, N4 na Notatniku (start, Back `home`, powrót, Home, Zamknij: `appStopped graceful`, jeden `processExited stop`, okno i proces zniknęły) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-native-tracer.ps1` | pass | wiersze `N2b:`, `N2c:`, `N3:`, `N4:` bez problemów w biegach 1 i 2; wyjście `%TEMP%\e2e-11.20-tracer.txt`, `...tracer2.txt` |
| 2 | N2: jedno `appLaunch`, jedno `appWindowAttached {adopted: false}`, `notRunning>starting>foreground`, okno na wierzchu | j.w. | fail (tylko asercja tytułu okna, patrz niżej) | `N2: ... adopted False, appStateChanged [notRunning>starting, starting>foreground], window foreground True`; `n2-foreground.png` obejrzany: okno Notatnika na wierzchu, jeszcze puste |
| 3 | R1: stand-in startuje z OK (`appLaunch`, `adopted: false`), M2 kończy się, stand-in żyje | j.w. | pass | `R1: stand-in pid 15140 / 7176, adopted False, appLaunch x1; M2 exited True, stand-in alive True`; `r1-started.png` |
| 4 | R2 (gałąź startu): okno ukryte w sondzie, 0 faktów, potem OK: `appWindowAttached {adopted: true}`, 0 `appLaunch`, jeden proces stand-inu | j.w. | pass | `R2: appWindowAttached while the window was hidden: 0`; `R2: branch start, window foreground True, appStateChanged [notRunning>starting, starting>foreground]`; `r2-adopted.png` (czarne okno stand-inu SDL, bez treści: stand-in nie rysuje) |
| 5 | R3 (szybkie OK po restarcie), Zamknij: stand-in zamknięty, 0 procesów pod `<tmp>\standin` | j.w. | pass | `R3: branch probe, window foreground True, appStateChanged [notRunning>background, background>foreground]`; `R3: window gone True, stand-in gone True, stand-in processes []`; gałąź R3 w obu biegach: `probe`; gałąź `start` pokrywa R2 |
| 6 | Izolacja kontroli: hash `config\` użytkownika bez zmian, log użytkownika bez `start` procesu biegu | j.w. + `Get-FolderHash` | pass | hash jak wyżej; brak problemu z `Get-UserLogStartProblems` |
| 7 | `check-supervise.ps1` (bez `-Netflix`): regresja kodu sesji `native` pod supervisorem (K, H, A, F) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1` | pass (bieg 2); bieg 1 fail tylko w kroku 9 (run L) | bieg 2: `VERDICT PASS`, exit 0, kroki 3 K, 8 A, 10 F, 13 H, 15 X pass. Bieg 1: kroki 3, 8, 10, 13, 15 pass, krok 9 (run L, shell bez dokumentu) fail; to znany niestabilny krok DW-323 (kod nie dotyka `native`); powtórzenie przeszło. Dowody: `supervise-evidence-20261127044820`, `supervise-evidence-20261127045316` |
| 8 | Plex HTPC (RM1, best-effort) | brak | not-applicable | Plex HTPC nie jest zainstalowany na UM760 (`%LOCALAPPDATA%\Plex HTPC`, `Program Files\Plex\Plex HTPC` nie istnieją); do zbiorczego odbioru |
| 9 | `MoonlightHost` na żywo | brak | not-applicable | kontrole Moonlighta piszą `config\` użytkownika (DW-349); dowodem testy dev; host `alder` odpowiadał, prawdziwy klient w zbiorczym odbiorze |

### Porażka: N2, asercja tytułu okna (wiersz 2)

- Uruchomiono: `tools/check-native-tracer.ps1` dwa razy (biegi 044618 i 044723), ten sam wynik.
- Oczekiwano: tytuł okna Notatnika, które host przyłączył, zawiera nazwę pliku kontroli (`$stem`, np. `mediastation-native-tracer-a5ccb8b48491`).
- Zaobserwowano: `PROBLEM: N2: the attached window title 'Notatnik' does not name the file of the check (mediastation-native-tracer-a5ccb8b48491)`; `VERDICT` `FAIL (1 problems)`, exit 1. Wszystkie inne asercje N1-N4 i R1-R3 przeszły: okno jest na wierzchu, `adopted: false`, przejścia stanów poprawne.
- Przyczyna (domysł): ta sama asercja jest w kontroli na baseline `41d4730` (`git show 41d4730:tools/check-native-tracer.ps1`, ta sama linia z `IndexOf($stem...)`), więc nie jest to skutek zmiany hostów. Notatnik z Windows 11 zwraca tytuł `Notatnik` bez nazwy pliku (zakładka niesie nazwę), a `n2-foreground.png` pokazuje okno jeszcze puste w chwili odczytu. Wersja Notatnika na UM760 mogła zmienić tytuł od czasu 10.1. Nie sprawdzono na baseline, bo baseline pisze `config\` użytkownika. Poprawka (np. czytanie tytułu po chwili albo ocena po `rootPid` i `appLaunch`) to zadanie dla etapu dev; E2E niczego nie zmienia.

E2E verdict: fail

### Attempt 2

Etap `fp-e2e`, attempt 2, 2026-11-27 06:17-06:27 (czas lokalny), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series; komenda z AGENTS.md). HEAD `2cc366d60a0e023cb738826de3c71bf52557720f` (zmiana względem próby 1: tylko `tools/check-native-tracer.ps1`, asercja okna N2). Publikacja: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` (exit 0). Przed biegami: brak procesów `MediaStation`, Notatnika i stand-inu. Hash `%LOCALAPPDATA%\MediaStation\config` (`Get-FolderHash`) przed biegami i po biegach: `AD105C3C400168A24B3DBA634A2F0F8B352280087C06943C49DA235B7B7C7EF0` (bez zmian). Po biegach brak procesów `MediaStation`, `sdl-app-standin`, Notatnika i zadań `MediaStation-Check*`; drzewo git czyste. Host Moonlight `alder` (port 47989): sonda TCP o 06:17 odpowiada (informacyjnie). Nie uruchamiano `check-moonlight-host.ps1` ani `check-moonlight-return.ps1` (DW-349).

| # | Co dowodzi | Komenda | Wynik | Dowód |
|---|-----------|---------|-------|-------|
| 1 | N1-N4 na Notatniku, w tym N2 po poprawce (klasa `Notepad`, `rootPid`, `adopted: false`, `notRunning>starting>foreground`, okno na wierzchu) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-native-tracer.ps1` (bieg 1) | pass | exit 0, `PASS`; `N2: root 15980, window ... "mediastation-native-tracer-9854568e9c3b.txt — Notatnik", owner pid 5008, class Notepad, adopted False, ... window foreground True`; dowody `%LOCALAPPDATA%\MediaStation\logs\native-tracer-evidence-20261127-051817`; wyjście `%TEMP%\e2e-11.20-a2-tracer1.txt` |
| 2 | to samo, powtórzenie | j.w. (bieg 2) | pass | exit 0, `PASS`; N2: tytuł z nazwą pliku, klasa `Notepad`, `adopted False`; dowody `native-tracer-evidence-20261127-051910`; `%TEMP%\e2e-11.20-a2-tracer2.txt` |
| 3 | R1-R3 (adopcja stand-inu po restarcie MediaStation) | j.w. | pass | R1: `adopted False, appLaunch x1`, M2 zakończony, stand-in żyje; R2: 0 `appWindowAttached` przy ukrytym oknie, gałąź `start`, `notRunning>starting, starting>foreground`; R3: gałąź `probe` w obu biegach (`notRunning>background, background>foreground`); stand-in zamknięty, 0 procesów pod `<tmp>\standin`. Gałąź `start` pokrywa R2 |
| 4 | Izolacja: hash `config\` użytkownika bez zmian, log użytkownika bez startu procesu biegu | j.w. + `Get-FolderHash` | pass | hash jak wyżej |
| 5 | `check-supervise.ps1` (bez `-Netflix`): regresja kodu sesji `native` pod supervisorem | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1` (jeden bieg) | could-not-run | exit 1, `VERDICT FAIL (4 problems)`; kroki 3 K, 8 A, 9 L, 10 F pass; kroki 13 (run H) i 15 (run X) fail tylko na `warn entry 'updateCheckFailed' is not on the list of the run`; dowody `supervise-evidence-20261127052003` |
| 6 | Plex HTPC (RM1, best-effort) | brak | not-applicable | Plex HTPC nie jest zainstalowany na UM760 (jak w próbie 1); do zbiorczego odbioru |
| 7 | `MoonlightHost` na żywo | brak | not-applicable | DW-349; dowodem testy dev; prawdziwy klient z hostem `alder` w zbiorczym odbiorze |

### Wiersz 5: could-not-run, `check-supervise.ps1` kroki 13 i 15

- Uruchomiono: `tools/check-supervise.ps1` raz. Krok 9 (run L, znany niestabilny DW-323) przeszedł, więc powtórzenie z briefu nie dotyczy.
- Oczekiwano: `VERDICT PASS`, exit 0.
- Zaobserwowano: w dowodach wpis `{"level":"warn","src":"update","msg":"updateCheckFailed","data":{"reason":"httpStatus","status":403}}` (05:22:38Z). Kroki 13 (`new supervisor`) i 15 (S1, S2, S3) padły tylko z tego powodu: `warn entry 'updateCheckFailed' is not on the list of the run`. Kroki dla kodu sesji `native` (3 K, 8 A, 10 F) przeszły; krok 13 (run H) padł tylko na liście ostrzeżeń, nie na asercjach adopcji.
- Przyczyna (domysł): odpowiedź HTTP 403 usługi, z której pobiera aktualizacje (najpewniej limit zapytań GitHub), czyli czynnik poza zmianą; gałąź nie zmienia kodu aktualizacji. W próbie 1 ten wpis się nie pojawił. Nie powtarzano biegu: brief dopuszcza powtórzenie tylko dla kroku 9. Ticket lead decyduje, czy powtórzyć (np. po zniknięciu limitu).

E2E verdict: could-not-run

### Attempt 2, Ticket lead's repeat of `check-supervise.ps1` (2026-11-27 (auto), Build 11.20)

Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), HEAD 2cc366d, the same session as no other session drove the live machine. Decision (auto): the E2E #2 run of `check-supervise.ps1` failed only on the warn entry `updateCheckFailed` (httpStatus 403, a GitHub rate limit of the update check, code the branch does not touch). The Ticket lead repeated the run once: it failed again, all 20 problems being `updateCheckFailed` (19 as "warn entry not on the list of the run", 1 as the extra warn in run A child 2 `[updateCheckFailed, appStateChanged]`). No problem names a `native` step or a host entry. Evidence for the host code: attempt 1 `VERDICT PASS` of `check-supervise.ps1` at 8dfb970; `git diff 8dfb970 HEAD -- src tests` is empty (dev #2 changed only `tools/check-native-tracer.ps1` and docs); attempt 2 `native` steps 3 K, 8 A (host part) and 10 F passed; `check-native-tracer.ps1` passed twice at 2cc366d. The 403 noise is for the user's batch acceptance to see (the check's warn list does not allow `updateCheckFailed`; recorded as DW-351 if not present). Console output: `%TEMP%\e2e-11.20-a2-supervise-rerun.txt`. Hash of the user's `config\` unchanged by the run (folder untouched by the check, isolated data root).

E2E verdict: pass
