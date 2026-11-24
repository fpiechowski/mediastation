---
title: 'Adopcja żywego Moonlighta po restarcie MediaStation przez ProbeExisting'
type: 'feature'
ticket: '7'
created: '2026-11-24'
status: 'built'
baseline_revision: '2f5d924bcc13be561bfcb34e8edc1cde3163ab27'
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
deferred: []
---

Maszyna planu: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), sprawdzone poleceniem z AGENTS.md 2026-11-24. Kod czytany na `2f5d924bcc13be561bfcb34e8edc1cde3163ab27`. Host strumienia `alder:47989` odpowiadał tylko w czasie 10.3; plan nie zakłada, że odpowie.

<intent-contract>

## Intent

**Problem:** `MoonlightHost.Probe` podpina dziś tylko własną sesję, więc po restarcie MediaStation (awaria, wyjście do aktualizacji) żywy `Moonlight.exe stream` zostaje bez właściciela: kafelek jest `NotRunning`, a OK uruchamia drugi `stream` obok trwającego. `MoonlightCli.CommandLineMatches` uznaje też nazwę aplikacji, która jest słownym prefiksem innej (deferred z 10.3).

**Approach:** Host szuka żywego klienta po ścieżce obrazu równej rozwiązanemu `moonlightExe` i po linii poleceń `stream <host> <app>` wpisu (dokładne tokeny), z widocznym oknem `SDL_app` bez właściciela w drzewie korzenia, i raportuje `AppWindowAttached` z `adopted:true` w logu. To samo wyszukanie idzie w `Start` przed uruchomieniem procesu, więc OK nie startuje drugiego `stream`, także gdy wyprzedzi sondę. Core już adoptuje (AD-10: `Background`, `MuteProcessTree`, `MinimizeWindow`, `ShowShell`) i dostaje tylko testy. Dowód na żywo daje rozszerzony `tools/check-moonlight-host.ps1`.

## Boundaries & Constraints

**Always:**
- Kandydat do adopcji: proces, którego `ExecutablePath` po `Path.GetFullPath` równa się rozwiązanemu klientowi (`MoonlightCli.ResolveExecutable`, bez rozróżniania wielkości liter), którego linia poleceń po podziale na tokeny według reguł Windows ma `stream`, host i app wpisu jako trzy kolejne tokeny po tokenie 0 (bez rozróżniania wielkości liter), i który jest korzeniem (rodzic nie jest kandydatem). Kolejność: rosnący `pid`, wygrywa pierwszy z oknem.
- Okno: `WindowTreePicker.FindInTree(..., MoonlightCli.StreamWindowClass)` (widoczne, bez właściciela, klasa dokładnie `SDL_app`). Okno zminimalizowane jest widoczne, więc też się liczy.
- Sesja adoptowana ma `Process` (z `openProcess(pid)`), `Hwnd`, `Exe` = rozwiązany klient i `Host` wpisu, więc Stop idzie przez `quit <host>` z limitem 30 s jak sesja uruchomiona (10.6), a `ProcessExited` idzie najwyżej raz (DW-58, `WatchExit`).
- `adopted` idzie tylko do wpisu logu `appWindowAttached` (DW-191; rekord `AppWindowAttached` bez zmian).
- Wynik w `Probe` i `Start` rejestruje się pod `_gate` tylko wtedy, gdy aplikacja nie ma jeszcze sesji; inaczej pierwsza zarejestrowana wygrywa.
- Wyjście MediaStation (awaria, zwykłe zamknięcie, przyszłe wyjście do aktualizacji, AD-17) nie zatrzymuje klienta: bez job object, bez `StopApp` przy wyjściu. Tego nie zmieniamy.
- Kod, komentarze, nazwy testów i wyjście skryptów po angielsku.

**Never:**
- Nie zmieniać `Messages.cs`, `AppCommands.cs`, `IAppHostPort`, rekordu `AppWindowAttached`, kodu `src/MediaStation.Core/Orchestrator/*`, `NativeAppHost`, `BrowserHost` ani `ProcessCommandLines.HarnessApps`.
- Nie adoptować klienta bez linii `stream <host> <app>` wpisu (np. strumienia uruchomionego z GUI Moonlighta) ani procesu bez okna strumienia.
- Nie robić rzeczy innych wpisów: audio Netflix ↔ Moonlight kafelkami (11), OSK (8-10), refactor wspólnej bazy hostów (12).
- Kontrola nie używa `taskkill` i zamyka tylko procesy z `pid` z własnego logu albo z własnego startu.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Adopcja sondą | brak sesji; żyje kandydat z oknem `SDL_app` | `appWindowAttached {appId, hwnd, class: SDL_app, rootPid: pid, adopted: true}`, `AppWindowAttached(appId, hwnd, pid)`, bez `Process.Start`; potem watcher | — |
| Proces bez okna strumienia | kandydat żyje, w drzewie brak widocznego `SDL_app` bez właściciela (np. samo okno Qt) | brak Eventu; info `moonlightAdoptionSkipped {appId, pid, reason: noStreamWindow, trigger: probe}` | — |
| Brak procesu | żaden proces nie pasuje | brak Eventu i brak wpisu | — |
| Nie ten klient | pasuje linia, ale inna ścieżka obrazu; albo inny host, inna app, app będąca prefiksem (`Steam` przy `stream h Steam Big Picture`), `quit <host>` | brak Eventu | — |
| Brak pliku klienta | `ResolveExecutable` daje `null` | `Probe` milczy | — |
| Proces znika przy otwarciu | `openProcess(pid)` daje `null` albo rzuca | następny kandydat; bez kandydata info `moonlightAdoptionSkipped {reason: processGone}` | — |
| Seam procesów rzuca | WMI rzuca w `Probe` | error `moonlightProbeFailed`, brak Eventu | nic nie przechodzi przez port |
| Start przy żywym kliencie | `StartApp`, brak sesji, kandydat z oknem | bez `Process.Start` i `appLaunch`: `appWindowAttached {adopted: true}`, `AppWindowAttached`, `CommandCompleted(cmdId)`, watcher | — |
| Start po adopcji sondą | `StartApp`, sesja adoptowana żyje i ma okno w drzewie | to samo co wyżej, bez drugiego wyszukania | okno zniknęło → zwykła ścieżka startu (stara sesja zamykana jak `previous`) |
| Start, klient bez okna | `StartApp`, kandydat bez okna | info `moonlightAdoptionSkipped {reason: noStreamWindow, trigger: start}`, potem nowy `stream` jak dziś (`appLaunch`, `adopted:false`) | — |
| Start, wyszukanie rzuca | seam procesów rzuca w `Start` | error `moonlightAdoptionSearchFailed`, potem nowy `stream` jak dziś | — |
| Stop sesji adoptowanej | `StopApp` | `moonlightQuit {args: quit <host>}`, `appStopped {stage}`, jeden `processExited {cause: stop}`, `CommandCompleted` | jak w 10.6 |
| Wyjście adoptowanego | proces kończy się sam | `processExited {cause: exit}`, `ProcessExited` raz; Stop po nim `exitAlreadyReported` | — |

</intent-contract>

## Code Map

- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` -- `ProbeCore` (`:264-285`, dziś tylko własna sesja), `StartCoreAsync` (`:287-418`: rozwiązanie klienta `:297-305`, rejestracja sesji i `previous` `:311-333`), `Session` (`:776-797`: `Process`, `Exe`, `Host`, `Hwnd`), `LogAttached(..., adopted)` (`:446`), `WatchExit` (`:458`), `FindWindow` (`:512`), `StopSessionWithQuitAsync` (`:550`, `quit` tylko przy `Hwnd != 0`, `Exe`, `Host`). Konstruktor `:71-116` dostaje dwa seamy.
- `src/MediaStation.App/Hosts/Native/NativeAppHost.cs:231-290,296-338` -- wzór adopcji (`ProbeCore`: rejestracja pod `_gate` tylko bez sesji, `_exitsReported.Remove`, `LogAttached(adopted: true)`, `WatchExit`; `MatchingRoots`, `TryFullPath`). Kopiować wzór, pliku nie zmieniać.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs:219-262` -- `CommandLineMatches` (wada prefiksu, wymóg podciągu `moonlight`) i `MatchingRoots` (bez wywołań w produkcji) do zastąpienia.
- `src/MediaStation.App/Platform/System/ProcessCommandLines.cs` -- `HarnessApps` (WMI, filtr po nazwie `Moonlight.exe`; nie pasuje do stand-ina) zostaje dla `BrowserHost`. `ProcessImagePaths.cs` -- wzór zapytania o wszystkie procesy.
- `src/MediaStation.App/CompositionRoot.cs:471-496` (`CreateMoonlightHost`) -- podłączenie seamów; `BrowserPlatform.OpenProcess` (`:463`, `:509`) daje `Func<int, IBrowserProcess?>`. `TeardownSequence` (`:379-390`) nie zawiera hostów, więc wyjście nie zatrzymuje klienta.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Attach.cs:23-128` -- `NotRunning` + `AppWindowAttached` = `OnAdopt` (`Background`, `HideCommands` = `MuteProcessTree`, `MinimizeWindow`, potem `ShowShell` bez innej aktywnej aplikacji); `Starting` + okno = `Foreground` (`ActivateWindow`, `Unmute`, routing). `Orchestrator.Launch.cs` -- `Background` + `LaunchApp` = powrót bez `StartApp`. `Orchestrator.Foreground.cs:218-265` (`WouldSwitch`, `Decide`) -- okno aplikacji `Background` na wierzchu po `foregroundSettleMs` daje `Foreground` z `UnmuteProcessTree` i routingiem. Bez zmian.
- `tests/MediaStation.Core.Tests/OrchestratorAttachTests.cs:158` (adopcja `moonlight-pc`: komendy i stan), `OrchestratorMoonlightReturnTests.cs` (`StartedWith(WebAndMoonlight())`, wzór `Assert.Collection`), `OrchestratorForegroundTests.cs:98` (wzór `ForegroundChanged` i timera ustalenia).
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs:896-930` (`Rig`, konstruktor hosta `:913`), `FakeProcess` `:1251`, `FakeWindows` `:1304`; `NativeAppHostTests.cs:333-470,538-760` (`Adoptable`, `ImagePaths`, `OpenProcess`, `ImagePathsThrow`) -- wzór rigu adopcji. `MoonlightCliTests.cs:92-119` -- testy `CommandLineMatches`/`MatchingRoots` do przepisania.
- `tools/check-moonlight-host.ps1` -- fazy M1-M7. Do użycia: `Start-MediaStation` (`:843`, czeka na zwolnienie blokady jednej instancji), `Stop-MediaStation` (`:855`, `CloseMainWindow`, potem kill), `Use-Client`, `Write-Apps`, `Build-StandIn`, `Read-StandInEvents`, `Stop-RunClients`, `Get-QuitStopProblems`, `Get-LeftoverClientProblems`, `Get-UnexpectedLogProblems`, `Get-HostLogProblems`, `Send-ShellKey`, `Send-MenuKey`, `Wait-State`, `Get-Since`, `Get-Mark`, `Save-Evidence`; P/Invoke w `:513-520`; `-SelfTest` z `Expect` i `V`/`E` (`:420-500`); kolejność faz `:922-1091`; komunikaty PASS `:1119-1124`. M1 i M10 używają prawdziwego `settings.json`, więc idą przed M3.
- `tools/sdl-app-standin/Program.cs` -- instancja `stream` loguje `start {pid, args}`; `quit <host>` loguje `quit` i ustawia nazwane zdarzenie `Local\MediaStation.SdlAppStandIn.Quit`, które kończy każdą słuchającą instancję `stream`. Bez zmian.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:3185` -- format wpisu (DW-307, po polsku); wolny numer DW-308.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.App/Platform/System/ProcessCommandLines.cs` -- `internal readonly record struct ProcessCommandLine(int Pid, string ExecutablePath, string CommandLine)` i `All()`: WMI `SELECT ProcessId, ExecutablePath, CommandLine FROM Win32_Process`, wiersze bez ścieżki albo linii pominięte; `HarnessApps` bez zmian -- źródło dopasowania adopcji Moonlighta (stand-in nie nazywa się `Moonlight.exe`).
- [x] `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` -- zamiast `CommandLineMatches` i `MatchingRoots`: `SplitCommandLine(string?)` (reguły Windows: biały znak poza cudzysłowem dzieli, `"` przełącza cytat i znika, 2n ukośników + `"` daje n ukośników i przełączenie, 2n+1 daje n ukośników i dosłowny `"`), `IsStreamOf(string? commandLine, string host, string app)` (Always) i `AdoptionRoots(IEnumerable<ProcessCommandLine>, IEnumerable<KeyValuePair<int,int>> parents, string exe, string host, string app)` → korzenie kandydatów w kolejności `pid` -- naprawa deferred z 10.3 i jedno źródło dopasowania.
- [x] `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` -- seamy `Func<IReadOnlyList<ProcessCommandLine>> processes` i `Func<int, IBrowserProcess?> openProcess`. Prywatne `TryAdopt(appId, app, exe, trigger)`: wyszukanie, okno, `openProcess`, wpisy `moonlightAdoptionSkipped`, rejestracja pod `_gate` tylko bez sesji (`_exitsReported.Remove`), `LogAttached(adopted: true)`, `WatchExit`; zwraca sesję albo `null`. `ProbeCore`: własna sesja jak dziś, inaczej rozwiązanie klienta i `TryAdopt(trigger: probe)` z postem `AppWindowAttached`. `StartCoreAsync` po rozwiązaniu klienta: sesja adoptowana żywa z oknem → raport; brak sesji → `TryAdopt(trigger: start)` (wyjątek → `moonlightAdoptionSearchFailed` i dalej); trafienie → `AppWindowAttached` + `CommandCompleted` bez `Process.Start`; inaczej ścieżka dzisiejsza. Pole `Session.Adopted`. Komentarz klasy i metod po angielsku -- wiersze macierzy.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- `CreateMoonlightHost` przekazuje `ProcessCommandLines.All` i `BrowserPlatform.OpenProcess`; komentarz metody wspomina adopcję -- podłączenie.
- [x] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` -- rig: lista procesów (`pid`, ścieżka, linia), rodzice, `OpenProcess`, flaga rzucania (wzór `NativeAppHostTests`). Po jednym teście na wiersz macierzy, w tym: adopcja korzenia (dziecko o tej samej ścieżce i linii pominięte), okno zminimalizowane widoczne adoptowane, samo okno Qt → `noStreamWindow`, prefiks app, inny host, `quit <host>`, inna ścieżka obrazu, brak pliku klienta, `openProcess` `null`, seam rzuca w Probe i w Start, Start przy żywym kliencie (zero `Process.Start`, `CommandCompleted` z `cmdId`), Start po adopcji sondą (bez drugiego wyszukania), Start przy kliencie bez okna (nowy `stream`), Stop adoptowanej przez `quit` z `Exe` i `Host` (jeden `ProcessExited`), wyjście samo i Stop po nim (`exitAlreadyReported`), Probe i Start równolegle 100 rund dają jedną sesję i zero `Process.Start` -- `verify`: adopcja `adopted:true`, milczenie bez okna i bez procesu.
- [x] `tests/MediaStation.Core.Tests/MoonlightCliTests.cs` -- teoria `IsStreamOf` (istniejące przypadki + `stream h "Steam Big Picture"` przy app `Steam` → false, ukośniki i cytaty, token `stream` jako token 0 → false, `quit h` → false), `SplitCommandLine` (cytaty, `\"`, ukośniki przed cytatem), `AdoptionRoots` (ścieżka względna i `..` normalizowane, inna ścieżka, korzeń vs dziecko, kolejność `pid`).
- [x] `tests/MediaStation.Core.Tests/OrchestratorMoonlightAdoptionTests.cs` (nowy) -- na `StartedWith(WebAndMoonlight())`: (1) adopcja `moonlight-pc` daje dokładnie `MuteProcessTree(rootPid)`, `MinimizeWindow(hwnd)`, `ShowShell`, `SetManagedWindows`, stan `Background`, bez `StartApp` i routingu aplikacji; (2) potem `LaunchApp` daje `ActivateWindow(hwnd)`, `UnmuteProcessTree(rootPid)`, routing `App/Moonlight/Allowed`, bez `StartApp`, stan `Foreground`; (3) adoptowane okno na wierzchu (`ForegroundChanged(hwnd, rootPid)` i timer ustalenia) daje `Foreground` z `UnmuteProcessTree` i routingiem, bez `ActivateWindow`; (4) `LaunchApp` w `NotRunning`, potem `AppWindowAttached` (start, który host zakończył adopcją) daje `Foreground` z `ActivateWindow` -- `verify`: adoptowana aplikacja w tle dostaje `MuteProcessTree`, a „`Background` albo `Foreground` zgodnie z oknem na wierzchu” (Design Notes).
- [x] `tools/check-moonlight-host.ps1` -- trzy nowe fazy, każda z własnym `try/catch/finally` (porażka fazy nie pomija następnych), `Stop-RunClients` po `pid` z logu i `ShowWindow` dodane do P/Invoke:
  - **M10** (prawdziwy klient, po M1, z prawdziwym `settings.json`; not applicable z powodem M1, gdy host nie odpowiada albo klienta brak): MediaStation A, OK, `appWindowAttached {adopted:false}`; `Stop-Process -Force` A przy strumieniu na wierzchu; klient żyje (ten `pid`, `IsWindow(hwnd)`); MediaStation B: asercje adopcji (AC 2); OK: asercje powrotu (AC 3); Home, Zamknij: werdykt stopu jak w M1 próba 1 (`stage` `quit` albo `close`), brak procesu Moonlight.
  - **M8** (stand-in, po M4-M6): A, OK, attach `adopted:false`; kill A przy stand-inie na wierzchu; B: adopcja; OK: powrót; Home; zwykłe zamknięcie B (`Stop-MediaStation`, w logu B wpis `stop`); stand-in żyje; C: adopcja z okna zminimalizowanego; OK: powrót; Home, Zamknij: `moonlightQuit`, `stage: quit`, jeden `processExited` w < 10 s, bez stand-ina. Zdarzenia stand-ina: dokładnie jeden `start` przed Zamknij.
  - **M9** (stand-in, po M8): D, OK, attach; kill D; `ShowWindow(hwnd, SW_HIDE)`; E: przez 15 s od pierwszego `snapshotPublished` zero `appWindowAttached` tej aplikacji, jeden `moonlightAdoptionSkipped {pid: ukryty, reason: noStreamWindow, trigger: probe}`, brak `appStateChanged` tej aplikacji; OK: `moonlightAdoptionSkipped {trigger: start}`, jedno `appLaunch` z nowym `pid`, jedno `appWindowAttached {adopted:false, rootPid ≠ ukryty}`, stan `foreground`, dwa `start` stand-ina. Sprzątanie: `Stop-MediaStation` E, `Stop-RunClients` obu `pid`.
  - Funkcje czyste z przypadkami pass i fail w `-SelfTest`: `Get-AdoptionProblems -Entries -AppId -Hwnd -RootPid` (AC 2), `Get-AdoptedReturnProblems -Entries -AppId -Hwnd -RootPid` (AC 3), `Get-NoWindowProbeProblems -Entries -AppId -HiddenPid` i `Get-NoWindowStartProblems -Entries -AppId -HiddenPid`, `Get-StandInStartProblems -Events -Expected`. Każda faza: `Get-HostLogProblems` i `Get-UnexpectedLogProblems` (`appIconMissing`) na logu każdego swojego przebiegu MediaStation. `.SYNOPSIS`/`.DESCRIPTION` i oba komunikaty PASS dostają M8-M10; zrzuty `m8-adopted.png`, `m8-returned.png`, `m9-new-stream.png`, `m10-adopted.png`.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-308 (po polsku, format DW-307, `owner: epic-moonlight-native`, `status: open`, `severity: low`): klient bez linii `stream <host> <app>` wpisu (strumień z GUI Moonlighta) i klient po końcu sesji po stronie hosta (żywy proces bez okna strumienia) nie są adoptowane, więc OK uruchamia nowy `stream` obok nich, a stary proces zostaje -- granica adopcji zapisana jawnie.

**Acceptance Criteria:**
- Given gałąź zbudowana na UM760, when `dotnet test`, then przechodzą nowe testy `MoonlightHostTests`, `MoonlightCliTests` i `OrchestratorMoonlightAdoptionTests` oraz cały zestaw (wyjątek DW-301 z Verification).
- Given żywy klient (prawdziwy w M10, stand-in w M8) ze strumieniem uruchomionym przez poprzednią instancję MediaStation, when nowa instancja startuje, then w ciągu 20 s od jej pierwszego `snapshotPublished` jej log ma dokładnie jedno `appWindowAttached` tej aplikacji z `adopted: true`, `class: SDL_app`, tym samym `hwnd` i `rootPid`, co przed restartem, `audioRuleApplied {rootPid, muted: true}` i `appStateChanged` do `background`, a zero `appLaunch` i zero `appStateChanged` do `starting`. Okno jest `IsIconic`, a shell jest na wierzchu. Dotyczy restartu po kill i (M8) po zwykłym zamknięciu z wpisem `stop`.
- Given ta adopcja, when kontrola naciska OK na kafelku, then w ciągu 10 s stan to `foreground`, log ma `windowCommand ActivateWindow` z tym `hwnd` i `completed` oraz `audioRuleApplied {rootPid, muted: false}`, na wierzchu jest to samo `hwnd`, a log tej instancji nadal ma zero `appLaunch`, a stand-in (M8) nadal jeden `start`.
- Given sesja adoptowana po Home, when kontrola wybiera Zamknij w AppMenu, then log ma `moonlightQuit {args: [quit, <host>]}`, jedno `processExited {cause: stop}` i `appStateChanged` do `notRunning`, a po 10 s (M8) albo 15 s (M10) nie ma procesu klienta.
- Given stand-in żyje z ukrytym oknem po kill MediaStation (M9), when nowa instancja startuje i potem kontrola naciska OK, then przed OK nie ma `appWindowAttached` tej aplikacji, a jest `moonlightAdoptionSkipped {reason: noStreamWindow, trigger: probe}`; po OK jest jedno `appLaunch` z nowym `pid` i jedno `appWindowAttached {adopted: false}` z tym `pid`.
- Given przebieg `tools/check-moonlight-host.ps1` z fazami M8-M10, when kontrola kończy przebieg (także po przerwanej fazie), then `apps.json` i `settings.json` są bajt w bajt takie jak przed nim, a każda faza nie ma `warn`/`error` poza `appIconMissing` i dozwolonymi w M2/M3.

## Implementation Notes

Dev 10.7 #1 (bmad-build-auto, trasa `full`, implementacja w tej sesji), 2026-11-24, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series; polecenie z AGENTS.md uruchomione w tej sesji).

- `ProcessCommandLine` (`readonly record struct`) jest w osobnym pliku `Platform/System/ProcessCommandLine.cs`, bo `MediaStation.Core.Tests` linkuje źródła App pojedynczo i nie ma `System.Management`; `ProcessCommandLines.All()` (WMI) zostaje w `ProcessCommandLines.cs`. Plik rekordu jest dolinkowany w `MediaStation.Core.Tests.csproj`.
- `MoonlightCli`: `CommandLineMatches` i `MatchingRoots` zastąpione przez `SplitCommandLine`, `IsStreamOf` i `AdoptionRoots` (naprawa prefiksu z 10.3: nazwa aplikacji jest całym tokenem, więc `Steam` nie pasuje do `"Steam Big Picture"`). Nielegalna ścieżka obrazu (`Path.GetFullPath` rzuca) daje brak kandydatów.
- `MoonlightHost`: konstruktor dostaje `processes` i `openProcess` zaraz po `startProcess`. `TryAdopt(app, exe, trigger, report)` robi wyszukanie, okno, `openProcess`, rejestrację pod `_gate` tylko bez sesji, `LogAttached(adopted: true)`, `report(window, pid)` i dopiero potem `WatchExit` (kolejność jak w `NativeAppHost`). `Probe` bez sesji i `Start` (`TryReportExisting`) używają go z `trigger` `probe` i `start`. `Session.Adopted` odróżnia sesję adoptowaną; `Start` przy żywej sesji adoptowanej z oknem tylko ją raportuje (`ReportAdoptedSession`, drugie `appWindowAttached {adopted: true}` w logu), a przegrany wyścig rejestracji z sondą kończy się tym samym raportem.
- Orchestrator bez zmian (Core nietknięty): `OrchestratorMoonlightAdoptionTests` przypina to, na czym host polega. Przypadek 3 (okno na wierzchu po ustaleniu) wymaga najpierw wyników komend okiennych adopcji, bo `IsHardBlocked` wstrzymuje ocenę (AD-15); test je potwierdza.
- `tools/check-moonlight-host.ps1`: funkcje czyste `Get-AdoptionProblems`, `Get-AdoptedReturnProblems`, `Get-NoWindowProbeProblems`, `Get-NoWindowStartProblems`, `Get-StandInStartProblems` z przypadkami w `-SelfTest`; fazy M10 (po M1, prawdziwy klient i `settings.json`), M8 i M9 (stand-in, po M4-M6), P/Invoke `IsIconic` i `ShowWindow`. Fazy NIE były uruchamiane na żywo w tej sesji (etap E2E); sprawdzone `-SelfTest` w Windows PowerShell 5.1 i pwsh 7 oraz parsowanie obu.
- DW-308 dopisany w `deferred-work.md` (granica adopcji).

Pliki: `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs`, `MoonlightCli.cs`, `src/MediaStation.App/Platform/System/ProcessCommandLine.cs` (nowy), `ProcessCommandLines.cs`, `src/MediaStation.App/CompositionRoot.cs`, `tests/MediaStation.Core.Tests/MoonlightHostTests.cs`, `MoonlightCliTests.cs`, `OrchestratorMoonlightAdoptionTests.cs` (nowy), `MediaStation.Core.Tests.csproj`, `tools/check-moonlight-host.ps1`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md`.

## Plan Change Log

## Review Triage Log

### 2026-11-24 — Review pass
- verdicts: 28 findings — high 0, medium 1, low 23, false 4, maybe-false 0
- findings:
  - `[low]` `[reject]` (blind-hunter) Zapytanie WMI na ścieżce `Start` bez limitu czasu i bez pomiaru opóźnienia — koszt przyjęty w Design Notes (jedno zapytanie na start, 1-2 s); wisząca WMI jest hipotetyczna, a limit czasu to dodatkowy wątek i gałąź; granica opisana w DW-308 (patch dokumentacji).
  - `[false]` `[reject]` (blind-hunter) Uchwyty procesów z `OpenCandidate` wyciekają — `IBrowserProcess` nie jest `IDisposable` (`BrowserHost.cs:14`), a wszystkie hosty (`NativeAppHost`, `BrowserHost`) trzymają go tak samo; nie ma czego zwalniać.
  - `[low]` `[reject]` (blind-hunter) Dwa nieatomowe zrzuty (lista procesów, mapa rodziców, okna) — okno wyścigu to milisekundy, a wzór jest ten sam co w `NativeAppHost`; błąd daje najwyżej pominiętego kandydata, nie złą adopcję.
  - `[false]` `[reject]` (blind-hunter) Względna `moonlightExe` rozwiązywana względem bieżącego katalogu — start klienta (`Process.Start` z tą samą ścieżką) rozwiązuje ją tak samo, więc dopasowanie i start są spójne; `NativeAppHost` wymaga pełnej ścieżki, bo jego wpis jest z `apps.json`, a tu ustawienie.
  - `[low]` `[reject]` (blind-hunter) Zduplikowana logika adopcji (trzeci selektor korzeni i trzeci enumerator WMI) — intencja wyklucza refaktor wspólnej bazy hostów („nie robić rzeczy innych wpisów: 12"), a wzór `NativeAppHost` miał być tylko skopiowany.
  - `[low]` `[patch]` (blind-hunter) `SplitCommandLine` twierdzi „reguły `CommandLineToArgvW`", a token 0 i `""` w cudzysłowie różnią się — poprawiony komentarz (zakres reguł); kod bez zmian, bo token 0 nie jest używany do dopasowania.
  - `[false]` `[reject]` (blind-hunter) `Session.Adopted` i `Hwnd` bez synchronizacji — `Adopted` jest ustawiane przy tworzeniu przed publikacją pod `_gate` (bariera pamięci), a `Hwnd` to `long` zapisywany w procesie 64-bitowym atomowo; czytelnik czyta po zdjęciu sesji z mapy pod tym samym zamkiem.
  - `[low]` `[reject]` (blind-hunter) Testy używają stałych opóźnień jako asercji negatywnych — ten sam wzór ma istniejący plik (`Task.Delay(300)` w testach Probe), a fałszywy zielony wynik wymagałby wyścigu w stronę „nic się nie stało"; zamiana na licznik zakończenia to nowa powierzchnia seamu.
  - `[low]` `[reject]` (blind-hunter) Brak testów zachowań hosta (wyjście MediaStation zostawia klienta, `Renew`/`SendPage*` na sesji adoptowanej, `Start` w `Stopping`, wielu kandydatów w `Start`) — wyjście MediaStation nie ma kodu do przetestowania na poziomie hosta (brak job object to brak zmian, AD-17 sprawdza M8 na żywo), `Renew`/`SendPage*` nie czytają sesji, a wiele kandydatów pokrywa test sondy tym samym `TryAdopt`.
  - `[low]` `[patch]` (blind-hunter) DW-308 pomija klienta, którego WMI nie zwraca (podwyższone uprawnienia), i opóźnienie WMI na `Start` — dopisane do DW-308 punkt (d) i zdanie o zapytaniu bez limitu czasu.
  - `[false]` `[reject]` (blind-hunter) M9 może przejść próżno (stały sen 15 s) — `Get-NoWindowProbeProblems` wymaga dokładnie jednego `moonlightAdoptionSkipped {trigger: probe}`, więc sonda, która nie zdążyła, daje problem, nie zielony wynik; scenariusz tylko-okno-Qt pokrywa test jednostkowy, a na żywo M9 ukrywa okno `SDL_app` (plan).
  - `[low]` `[reject]` (blind-hunter) Pole `m10` w rekordzie `summary` duplikuje `m1`, a tekst PASS nie powtarza powodu — powód jest w tym samym wierszu (`M1 not applicable: <powód>`), a tekst PASS powstaje tylko bez problemów, więc przerwana faza go nie wywoła; kosmetyka.
  - `[low]` `[reject]` (blind-hunter) M10 idzie po nieudanym M1 i bez pokrycia `-SelfTest` dla funkcji żywych — M1 przy przerwaniu zamyka klienta (`Close-LeftoverMoonlight`), funkcje żywe dotykają okien i procesów, więc `-SelfTest` ich nie obejmuje (jak w M1-M7); komentarz „przed M3" i „po M1" opisują to samo.
  - `[low]` `[patch]` (edge-case-hunter) `ReportAdoptedSession` poza `try`: wyjątek z odczytu okna adoptowanej sesji kończy `Start` błędem zamiast nowym `stream` — oba wywołania są teraz w `try` z `moonlightAdoptionSearchFailed`; test `Start_whose_reuse_of_an_adopted_session_throws_logs_the_error_and_starts_a_new_stream`.
  - `[low]` `[patch]` (edge-case-hunter) `process.HasExited` mogło rzucić poza ochroną kandydata i przerwać całe wyszukanie — odczyt przeniesiony do `OpenCandidate` (wyjątek daje `processGone`, pętla idzie dalej).
  - `[low]` `[reject]` (edge-case-hunter) Zapytanie WMI bez limitu czasu na ścieżce `Start` — ta sama przyczyna co pierwszy wiersz blind-huntera; odrzucone z tego samego powodu.
  - `[low]` `[reject]` (edge-case-hunter) Ponowne użycie pid między listą WMI a `OpenCandidate` — okno wyścigu milisekund; okno klasy `SDL_app` w drzewie tego pid zostało znalezione przed otwarciem, więc ewentualny obcy proces musiałby mieć okno `SDL_app`.
  - `[low]` `[reject]` (edge-case-hunter) `report` rzuca przed `WatchExit` — `report` to dwa `_post` (kolejka pętli), które nie rzucają; przestawienie kolejności grozi `ProcessExited` przed `AppWindowAttached`.
  - `[low]` `[reject]` (edge-case-hunter) Wyścig sonda/`Start` zostawia dwa wpisy `appWindowAttached {adopted:true}` — Orchestrator toleruje powtórzony `AppWindowAttached` (sonda własnej sesji też go powtarza); dotyczy tylko `OK` naciśniętego przed raportem sondy, a AC 2 liczy restart bez `OK`.
  - `[low]` `[reject]` (edge-case-hunter) Ścieżki 8.3, `\\?\` i junction nie są normalizowane przez `GetFullPath` — klient jest uruchamiany ze ścieżką z ustawień, więc obraz procesu ma tę samą postać; skrajne ustawienie, poza intencją.
  - `[low]` `[reject]` (edge-case-hunter) Mapa rodziców przed listą procesów i tylko bezpośredni rodzic — klient Moonlight nie tworzy potomków o tej samej linii poleceń z pośrednikiem; plan mówi „rodzic nie jest kandydatem".
  - `[low]` `[reject]` (edge-case-hunter) Każdy biały znak Unicode dzieli tokeny (Windows tylko spację i tab) — host i aplikacja z NBSP w nazwie nie występują; poprawka to nowa gałąź w czystej funkcji.
  - `[low]` `[patch]` (edge-case-hunter) Faza, która rzuca przed zapisem pid (`Start-AdoptionClient`), zostawia klienta bez sprzątania — pid z `appLaunch` trafia teraz do listy fazy zaraz po wpisie w logu (parametr `-ClientPids` w M8 i M9).
  - `[medium]` `[patch]` (verification-gap) Czyszczenie `_exitsReported` przy adopcji nie ma testu: usunięcie `Remove` kazałoby Stopowi adoptowanego klienta uznać wyjście za zgłoszone i nie wysłać `ProcessExited` — test `Stop_of_an_adopted_client_reports_its_exit_after_an_earlier_own_session_exited` (ręcznie usunięty `Remove` czerwieni go).
  - `[low]` `[reject]` (intent-alignment) Wyjście dla `--supervise` i aktualizacji nie ma zmiany produkcyjnej ani testu — AD-17 to istniejąca własność (brak job object, brak stopu przy wyjściu), a wybór dowodu (zwykłe zamknięcie i kill w M8) jest decyzją `(auto)` w Design Notes.
  - `[low]` `[reject]` (intent-alignment) „Milczy" a wpis `moonlightAdoptionSkipped` przy żywym procesie bez okna — świadome (Design Notes): milczenie dotyczy portu, wpis `info` daje dowód w E2E (M9).
  - `[low]` `[reject]` (intent-alignment) Adopcja także w `Start`, `quit` dla sesji adoptowanej i test wyścigu wykraczają poza opis wpisu — to decyzje `(auto)` z planu (Design Notes), a intencja ich nie wyklucza.
  - `[low]` `[reject]` (intent-alignment) Brak testu łączącego pocztę hosta z Orchestratorem — `AppWindowAttached` nie niesie `adopted` (DW-191), więc test Orchestratora z ręcznym komunikatem jest tym samym kontraktem; łączenie to test E2E (M8/M10).

## Design Notes

- **`Background` albo `Foreground` (2026-11-24 (auto)).** AD-10 mówi: „adoptowana aplikacja ląduje w `Background`, a na wierzchu jest ekran główny”, a `verify` wymaga kafelka w `Background`. Opis wpisu („zgodnie z oknem na wierzchu”) czytamy jako istniejącą regułę AD-15: gdy okno adoptowanej aplikacji jest na wierzchu po `foregroundSettleMs`, `Decide` daje `Foreground` z `UnmuteProcessTree` i routingiem. Orchestrator ma obie ścieżki od 10.1 i 6.5, więc plan dodaje tylko testy (zadanie Core, przypadki 1 i 3).
- **Wyszukanie także w `Start` (2026-11-24 (auto)).** Sonda biegnie raz, przy starcie pętli, a zapytanie WMI trwa do ok. 1-2 s. OK naciśnięte wcześniej dałoby drugi `stream` do tego samego hosta. Wyszukanie przed `Process.Start` zamyka ten wyścig bez zmian w Core: Orchestrator w `Starting` bierze `AppWindowAttached` jako okno startu i daje `Foreground`. Koszt to jedno zapytanie WMI na start, w budżecie okna liczonym od przyjęcia `StartApp`.
- **Dopasowanie po ścieżce i linii poleceń (2026-11-24 (auto)).** Ścieżka obrazu równa rozwiązanemu `moonlightExe` (jak w `NativeAppHost`) mówi „nasz klient” i działa dla stand-ina. Linia `stream <host> <app>` rozróżnia kafelki per host, a podział na tokeny usuwa wadę prefiksu z 10.3 (deferred w planie 10.3). Wymóg podciągu `moonlight` znika, bo zastępuje go ścieżka.
- **Wpisy `moonlightAdoptionSkipped` (2026-11-24 (auto)).** „Milczy” dotyczy portu: bez Eventu. Wpis `info` z `pid` i `reason` daje E2E dowód, że gałąź „proces bez okna” wydarzyła się na żywo (M9).
- **AD-17 i `--supervise` (2026-11-24 (auto)).** Ścieżka aktualizacji i `--supervise` nie są jeszcze zbudowane (epic-deploy-resilience). Wyjście do aktualizacji to zwykłe wyjście z kodem, a restart po awarii to nowy proces po śmierci starego, więc dowodem są dwa restarty M8: po zwykłym zamknięciu (wpis `stop` w logu) i po kill. W obu klient żyje, a nowa instancja go adoptuje.
- **Stand-in i nazwane zdarzenie `quit`.** Zdarzenie kończy każdą instancję `stream` stand-ina, więc M9 nie zamyka sesji przez Zamknij (zamknąłby też ukrytą); sprząta `Stop-MediaStation` i `Stop-RunClients`.

## Verification

**Commands:**
- `dotnet build` -- expected: 0 błędów, 0 ostrzeżeń.
- `dotnet test` -- expected: wszystkie przechodzą. Gdy pada tylko `ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order`, powtórzyć go 3 razy i zapisać „intermittent, DW-301”; nie blokuje. Każdy inny padający test blokuje.
- `dotnet test --filter "FullyQualifiedName~MoonlightHostTests|FullyQualifiedName~MoonlightCliTests|FullyQualifiedName~OrchestratorMoonlightAdoptionTests"` -- expected: wszystkie przechodzą; każdy wiersz macierzy ma test, który się wykonał.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-host.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-moonlight-host.ps1 -SelfTest` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1` i `tools/check-run-entries.ps1`, potem `pwsh -NoProfile -File` z tymi samymi dwoma -- expected: każdy exit 0.
- `rg -n "CommandLineMatches|MatchingRoots" src/MediaStation.App/Hosts/Moonlight` -- expected: brak trafień.

**E2E (fp-e2e stage):**
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` -- expected: exit 0.
- Sonda hosta: `TcpClient` do `alder:47989` z limitem 2 s na początku etapu i drugi raz ok. 10 minut później, obie z godziną w `## E2E checks`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-host.ps1` -- expected: exit 0. Host odpowiada: M1 i M10 przebiegają (AC 2-4 na prawdziwym kliencie). Host nie odpowiada w obu sondach: M1 i M10 not applicable z powodem, a AC 2-5 dowodzą M8 i M9 na stand-inie. Gdy druga sonda odpowie po przebiegu z M10 n/a, kontrola idzie drugi raz.
- Zrzuty `m8-adopted.png` i `m8-returned.png` obejrzeć: po adopcji kafelek w tle („W tle · wyciszony”), po OK obraz stand-ina.
- Gałęzie bez przebiegu na żywo, zapisane jawnie w `## E2E checks`: adopcja prawdziwego klienta przy hoście nieosiągalnym (odbiór, Done when 4); wyjście do aktualizacji i `--supervise` (niezbudowane; zastępczo zwykłe zamknięcie i kill w M8); Start, który wyprzedza sondę, i wyjątek WMI (testy jednostkowe); słyszalny dźwięk (brak urządzenia audio, odbiór); proces bez okna przy prawdziwym kliencie (M9 tylko na stand-inie).

## Auto Run Result

Status: built (2026-11-24, Dev 10.7 #1, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series; trasa `full`, przegląd `thorough`).

**Zmiana.** `MoonlightHost` adoptuje żywego klienta po restarcie MediaStation: `Probe` bez sesji i `Start` przed `Process.Start` szukają procesu, którego obraz to rozwiązany klient, a linia poleceń to `stream <host> <app>` wpisu (całe tokeny), z widocznym oknem `SDL_app` bez właściciela w drzewie korzenia; raportują `AppWindowAttached` i logują `appWindowAttached {adopted: true}`. Sesja adoptowana zamyka się przez `quit <host>` z limitem 30 s jak uruchomiona, `ProcessExited` idzie najwyżej raz. Naprawiony prefiks nazwy aplikacji z 10.3. Core (Orchestrator) bez zmian, tylko testy.

**Pliki.**
- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` — `TryAdopt`, `TryReportExisting`, `ReportAdoptedSession`, `Session.Adopted`, dwa nowe seamy.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` — `SplitCommandLine`, `IsStreamOf`, `AdoptionRoots` zamiast `CommandLineMatches` i `MatchingRoots`.
- `src/MediaStation.App/Platform/System/ProcessCommandLine.cs` (nowy), `ProcessCommandLines.cs` — rekord i `All()` (WMI: pid, ścieżka, linia).
- `src/MediaStation.App/CompositionRoot.cs` — podłączenie seamów.
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs`, `MoonlightCliTests.cs`, `OrchestratorMoonlightAdoptionTests.cs` (nowy), `MediaStation.Core.Tests.csproj` — testy.
- `tools/check-moonlight-host.ps1` — fazy M8-M10, pięć funkcji werdyktu, przypadki `-SelfTest`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` — DW-308.

**Przegląd.** 28 wpisów: 6 patchy (1 `medium`, 5 `low`), 0 defer, 22 odrzucone z zapisanym powodem (4 `false`, 18 `low` bez opłacalnej poprawki lub poza intencją). Patche: test czyszczenia `_exitsReported` przy adopcji (`medium`), `ReportAdoptedSession` w `try`, `HasExited` chronione per kandydat, komentarz `SplitCommandLine`, rozszerzony DW-308, sprzątanie pid z `appLaunch` w fazach M8/M9. Odrzucone: patrz `## Review Triage Log`.

**Follow-up review: `false`.** Patche tej rundy: 1 `medium`, 5 `low`, 0 `high`; jeden `medium` poniżej progu (dwa) i żaden `high`.

**Weryfikacja (UM760, 2026-11-24).**
- `dotnet build` — 0 błędów, 0 ostrzeżeń.
- `dotnet test` — 4143 testów, 0 niepowodzeń (po patchach; przed nimi 4141). Pas intermitentny DW-301 nie wystąpił.
- Filtr `MoonlightHostTests|MoonlightCliTests|OrchestratorMoonlightAdoptionTests` — wszystkie przechodzą; każdy wiersz macierzy ma test, który się wykonał (audyt macierzy: adopcja sondą, korzeń bez dzieci, kolejność pid, okno zminimalizowane, tylko okno Qt, okno ukryte i z właścicielem, brak procesu, inny host/app/komenda/ścieżka, brak pliku klienta, `openProcess` null i `processGone`, seam rzuca w Probe i w Start, Start przy żywym kliencie, po adopcji sondą, po zniknięciu okna, klient bez okna, Stop przez `quit`, wyjście samo i Stop po nim, wyścig Probe/Start ×100).
- `check-moonlight-host.ps1 -SelfTest` w Windows PowerShell 5.1 i pwsh 7 — exit 0; skrypt parsuje się w obu.
- `check-checks-module.ps1` i `check-run-entries.ps1` w obu powłokach — exit 0.
- `rg "CommandLineMatches|MatchingRoots" src/MediaStation.App/Hosts/Moonlight` — brak trafień.
- NIE uruchomione (etap E2E, `fp-e2e`): publish Release, sondy hosta `alder:47989`, `tools/check-moonlight-host.ps1` (M8-M10 na żywo), oględziny zrzutów `m8-*.png`.

**Ryzyka.** Fazy M8-M10 i `ProcessCommandLines.All` (prawdziwe WMI) nie były wykonane na żywo; pierwsze uruchomienie w E2E może wymagać dostrojenia czasów (20 s adopcji, 15 s ciszy M9). Wyszukanie adopcji to jedno zapytanie WMI na `Start` bez limitu czasu (DW-308).

### Etap planu

Status: ready-for-dev (2026-11-24, UM760: MEDIASTATION, F7BSI, EliteMini Series; etap planu, wywołanie „Halt after planning.”).

Plan przeszedł bramkę READY FOR DEVELOPMENT po jednej poprawce (AC o przywróceniu plików bez „when”). Trasa `full` (pinned), `risk: high` (wpis ma `medium`; podniesione, bo zmiana dotyka ścieżki `Start` każdego Moonlighta i zamykania adoptowanego procesu przez `quit`). Kod produktu bez zmian w tym etapie. Decyzje `(auto)` są w Design Notes: odczyt „Background albo Foreground” jako AD-10 + AD-15, wyszukanie adopcji także w `Start`, dopasowanie po ścieżce i tokenach linii poleceń, wpisy `moonlightAdoptionSkipped`, dowód AD-17 przez zwykłe zamknięcie i kill, DW-308 jako granica adopcji.

## E2E checks

### Attempt 1

Maszyna: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), polecenie z AGENTS.md uruchomione w tej sesji. HEAD `6d86e311cdfccb1917f1443ebb454a64a9614ceb`. Etap 2026-11-24, 20:04-20:16 (czas lokalny; log kontroli liczy czas o godzinę wcześniej).

| Scenariusz | Polecenie / działanie | Wynik | Dowód |
|---|---|---|---|
| Publish Release | `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` | pass (exit 0) | `...\publish\MediaStation.exe` |
| Sonda hosta 1 | `TcpClient alder:47989`, limit 2 s, 20:04:23 | brak połączenia | — |
| Sonda hosta 2 | to samo, 20:14:36 (ok. 10 min później) | połączenie udane | — |
| Przebieg 1 kontroli (host nieosiągalny w chwili startu) | `tools/check-moonlight-host.ps1`, 20:04:41-20:08:50 | exit 0, PASS | `%LOCALAPPDATA%\MediaStation\logs\moonlight-host-evidence-20261124-190445` |
| M1, M10 (prawdziwy klient) w przebiegu 1 | — | not-applicable: host `alder:47989` nie odpowiadał | log kontroli |
| M2-M6 | w przebiegu 1 | pass | `m2-failed.png` ... `m6-closed.png` |
| M8 (AC 2-4 na stand-inie) | adopcja po kill (B) i po zwykłym zamknięciu (C), powrót OK, Zamknij przez `quit` | pass: `adopted True, window minimized True, shell foreground True` dla B i C, okno adoptowane na wierzchu po OK, `left []` | `m8-adopted.png`, `m8-returned.png` |
| M9 (AC 5, stand-in z ukrytym oknem) | 15 s ciszy, potem OK startuje nowy `stream` | pass | `m9-new-stream.png` |
| M7 (obserwacja prawdziwego `quit` na nieistniejący host) | przebieg 1 | zakończony (obserwacja), bez werdyktu | log kontroli |
| Oględziny zrzutów | obejrzane | `m8-adopted.png`: kafelek „Moonlight host check”, „W tle · wyciszony”, plakietka „Wyciszony”. `m8-returned.png` i `m9-new-stream.png`: w całości czarne, co jest obrazem stand-ina (tło `BlackBrush` w `tools/sdl-app-standin/Program.cs:72`); same w sobie nie rozróżniają stand-ina od pustego ekranu, rozstrzygają asercje logu | pliki wyżej |
| Przebieg 2 kontroli (M1 i M10 na prawdziwym hoście) | `tools/check-moonlight-host.ps1`, start 20:14:36 | **could-not-run**: przebieg przerwany (sesja przerwana) w M1 próba 2, przed M10 | `%LOCALAPPDATA%\MediaStation\logs\moonlight-host-evidence-20261124-191439` (M1 próba 1: `stage close`, zapisany problem „shell is not the foreground 2 s after Zamknij”; to tylko wejście do próby 2 i nie jest werdyktem M10) |

Stan po przerwanym przebiegu 2: w `%LOCALAPPDATA%\MediaStation\config` leży `apps.json.restore-bak` z przerwanego przebiegu; nie sprawdziłem, czy `apps.json` i `settings.json` są bajt w bajt jak przed nim (AC 6 dla tego przebiegu nieudowodnione). Przebieg 1 zakończył się exit 0 z PASS, a jego własne porównanie `apps.json` i `settings.json` nie zgłosiło problemu.

Gałęzie bez przebiegu na żywo: adopcja prawdziwego klienta przy hoście nieosiągalnym (odbiór, Done when 4); wyjście do aktualizacji i `--supervise` (niezbudowane; zastępczo zwykłe zamknięcie i kill w M8); Start wyprzedzający sondę i wyjątek WMI (testy jednostkowe); słyszalny dźwięk (brak urządzenia audio, odbiór); proces bez okna przy prawdziwym kliencie (M9 tylko na stand-inie); **M10 na prawdziwym kliencie nie przebiegł**, choć host odpowiedział w sondzie 2.

E2E verdict: could-not-run

### Attempt 2

Maszyna: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), polecenie z AGENTS.md uruchomione w tej sesji. HEAD `b3e6709326e9a1d4a639c05aa05a78ddd697b400` (kod z `6d86e31`, od tego czasu tylko dokumenty). Etap 2026-11-24, 21:06-21:16 (czas lokalny; log kontroli i `utc` w `measurements.jsonl` liczą o godzinę wcześniej).

Korekta próby 1: przebieg 2 z próby 1 nie został przerwany przed M10. Jego folder `moonlight-host-evidence-20261124-191439` ma `measurements.jsonl` z rekordem `summary` (20:21:54) i `m10-adopted.png`: przebieg dobiegł końca z problemami w M1 (próba 1 `close`, próba 2 bez okna w 45 s) i M10 (nie doszedł do `notRunning` w 45 s po Zamknij). Tamte problemy dotyczą kroku Zamknij; nie były analizowane w próbie 1.

Konfiguracja przed przebiegiem (krok 1): `apps.json` (638 B, zapis 6.11.2026 23:07:17, SHA-256 `AB69FD61...C56A69D`) i `settings.json` (203 B, zapis 26.10.2026 19:46:58, SHA-256 `AA2BF71F...2531256`) nie mają zmienionej daty zapisu od dni przed próbą 1, a pliku `apps.json.restore-bak` z przerwanego przebiegu już nie ma. Zawartość odpowiada prawdziwemu wpisowi (`netflix`, `chrome-test`, `moonlight-pc` → `alder`/`Desktop`). Nic nie przywracano. Po przebiegu 2 skróty i daty zapisu są identyczne, a kontrola nie zgłosiła problemu z AC 6.

| Scenariusz | Polecenie / działanie | Wynik | Dowód |
|---|---|---|---|
| Publish Release | `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` | pass (exit 0) | `...\publish\MediaStation.exe` |
| Sonda hosta 1 | `TcpClient alder:47989`, limit 2 s, 21:06:31 (i 21:07:19) | połączenie udane | — |
| Sonda hosta 2 | to samo, 21:15:08 (po przebiegu; host odpowiadał przez cały przebieg) | połączenie udane | — |
| Przebieg kontroli | `tools/check-moonlight-host.ps1`, 20:07:22-20:14:19 (log kontroli) | **exit 1**, FAIL (3 problemy, wszystkie z M1) | `%LOCALAPPDATA%\MediaStation\logs\moonlight-host-evidence-20261124-200722`, log kontroli `%TEMP%\check-10.7-e2e2.log` |
| M10 (AC 2-4, prawdziwy klient `Moonlight.exe` 6.2.0, host `alder`) | A: OK, kill A, B adoptuje klienta 16312 (okno 0x6360612); OK; Home, Zamknij | pass: `adopted True, window minimized True, shell foreground True`; po OK `the adopted window is the foreground window True`; Zamknij: Moonlight gone, stage `close` (dozwolone w M10), brak problemów fazy | `m10-adopted.png` (obejrzany: kafelek „Moonlight host check”, „W tle · wyciszony”, plakietka „Wyciszony”), log MediaStation B: `appWindowAttached {hwnd 104203794, SDL_app, rootPid 16312, adopted true}` o 20:09:29.593, `appStateChanged notRunning>background`, `MinimizeWindow`, `ShowShell`, po OK `ActivateWindow` z tym `hwnd` |
| M8 (AC 2-4, stand-in) | adopcja po kill (B) i po zwykłym zamknięciu (C), OK, Zamknij | pass: `adopted True, window minimized True, shell foreground True` dla B i C, okno adoptowane na wierzchu po OK, `closed through quit; left []` | `m8-adopted.png` (obejrzany: „W tle · wyciszony”), `m8-returned.png` (cały czarny: obraz stand-ina, jak w próbie 1; rozstrzygają asercje logu) |
| M9 (AC 5, stand-in z ukrytym oknem) | 15 s ciszy, potem OK startuje nowy `stream` | pass | `m9-new-stream.png` (czarny, jak wyżej) |
| M1 (10.6, prawdziwy klient, bez adopcji) | OK, Home, Zamknij; dwie próby | **fail** (wyłączony z werdyktu 10.7, patrz niżej): obie próby stage `close`; problemy: `processExited came 30.1 s after moonlightQuit, expected 0..29,9 s`, `appStopped stage is 'close', expected quit`, `moonlightQuitTimedOut x1, expected 0` | `m1-stage-close-client.log`, `m1-stage-close.png`, `m1-closed.png`; log MediaStation: `moonlightQuit {args [quit, alder]}` 20:08:45.601, `moonlightQuitTimedOut` 20:09:15.615 |
| M2-M7 | w przebiegu | M2-M6 pass; M7 obserwacja (`quit` na nieistniejący host żyje po 40 s, okno `Qt6120QWindowIcon` widoczne, jak w DW-307) | log kontroli |
| AC 6 (konfiguracja bajt w bajt) | skróty i daty zapisu `apps.json`, `settings.json` przed/po | pass | skróty wyżej |

**Znalezisko M1 / Zamknij (krok 3 briefu).** Przy żywej sesji prawdziwego klienta Zamknij kończy się etapem `close` po 30 s, nie `quit`, także w M10 (sesja adoptowana). Oczekiwane (10.6): `stage quit`. Zaobserwowane: `moonlightQuitTimedOut {timeoutSeconds: 30}`, potem `appStopped {stage: close}`, jedno `processExited {cause: stop}`, `notRunning`; klient i okno znikają, `shellForeground: true` 2 s po Zamknij, więc widoczne okno Qt (DW-307) nie trzyma pierwszego planu. Log klienta procesu `quit`: host odpowiedział `Quit response ... <cancel>1</cancel>` (status 200), a proces `quit` żył do limitu. Powtarza się w obu próbach M1 i w M10, więc nie jest jednorazowe. Przyczyna (domysł): `Moonlight.exe quit` zostaje w pętli zdarzeń Qt po udanej odpowiedzi. Nie jest to wada 10.7: M1 nie dotyka adopcji, a M10 po adopcji zachowuje się tak samo jak przed nią; kontrola nie została poluzowana. Zapisane jako DW-309 (nowy wpis, `deferred-work.md`). Krok M1 jest wyłączony z werdyktu 10.7 po kroku i wpisie DW (AGENTS.md, „Acceptance and verification”), więc kod wyjścia 1 kontroli pochodzi wyłącznie z M1/DW-309; pozostałe fazy nie zgłosiły problemu.

Gałęzie bez przebiegu na żywo: wyjście do aktualizacji i `--supervise` (niezbudowane; zastępczo zwykłe zamknięcie i kill w M8/M10); Start wyprzedzający sondę i wyjątek WMI (testy jednostkowe); słyszalny dźwięk (brak urządzenia audio, odbiór); proces bez okna przy prawdziwym kliencie (M9 tylko na stand-inie); Zamknij z etapem `quit` na prawdziwym kliencie (nie wystąpił, DW-309). Zdarzyły się na żywo: adopcja prawdziwego klienta po kill (M10), adopcja stand-ina po kill i po zwykłym zamknięciu (M8), brak adopcji klienta bez okna strumienia (M9).

E2E verdict: pass (10.7: M8, M9, M10 i AC 2-6; M1 czerwone na DW-309, spoza 10.7 i wyłączone po kroku i wpisie)
