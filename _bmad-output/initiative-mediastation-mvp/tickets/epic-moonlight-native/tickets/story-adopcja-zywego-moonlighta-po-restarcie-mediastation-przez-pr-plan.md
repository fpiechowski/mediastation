---
title: 'Adopcja żywego Moonlighta po restarcie MediaStation przez ProbeExisting'
type: 'feature'
ticket: '7'
created: '2026-11-24'
status: 'ready-for-dev'
baseline_revision: '2f5d924bcc13be561bfcb34e8edc1cde3163ab27'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: ''
review_source: ''
lenses_ran: []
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
- [ ] `src/MediaStation.App/Platform/System/ProcessCommandLines.cs` -- `internal readonly record struct ProcessCommandLine(int Pid, string ExecutablePath, string CommandLine)` i `All()`: WMI `SELECT ProcessId, ExecutablePath, CommandLine FROM Win32_Process`, wiersze bez ścieżki albo linii pominięte; `HarnessApps` bez zmian -- źródło dopasowania adopcji Moonlighta (stand-in nie nazywa się `Moonlight.exe`).
- [ ] `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` -- zamiast `CommandLineMatches` i `MatchingRoots`: `SplitCommandLine(string?)` (reguły Windows: biały znak poza cudzysłowem dzieli, `"` przełącza cytat i znika, 2n ukośników + `"` daje n ukośników i przełączenie, 2n+1 daje n ukośników i dosłowny `"`), `IsStreamOf(string? commandLine, string host, string app)` (Always) i `AdoptionRoots(IEnumerable<ProcessCommandLine>, IEnumerable<KeyValuePair<int,int>> parents, string exe, string host, string app)` → korzenie kandydatów w kolejności `pid` -- naprawa deferred z 10.3 i jedno źródło dopasowania.
- [ ] `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` -- seamy `Func<IReadOnlyList<ProcessCommandLine>> processes` i `Func<int, IBrowserProcess?> openProcess`. Prywatne `TryAdopt(appId, app, exe, trigger)`: wyszukanie, okno, `openProcess`, wpisy `moonlightAdoptionSkipped`, rejestracja pod `_gate` tylko bez sesji (`_exitsReported.Remove`), `LogAttached(adopted: true)`, `WatchExit`; zwraca sesję albo `null`. `ProbeCore`: własna sesja jak dziś, inaczej rozwiązanie klienta i `TryAdopt(trigger: probe)` z postem `AppWindowAttached`. `StartCoreAsync` po rozwiązaniu klienta: sesja adoptowana żywa z oknem → raport; brak sesji → `TryAdopt(trigger: start)` (wyjątek → `moonlightAdoptionSearchFailed` i dalej); trafienie → `AppWindowAttached` + `CommandCompleted` bez `Process.Start`; inaczej ścieżka dzisiejsza. Pole `Session.Adopted`. Komentarz klasy i metod po angielsku -- wiersze macierzy.
- [ ] `src/MediaStation.App/CompositionRoot.cs` -- `CreateMoonlightHost` przekazuje `ProcessCommandLines.All` i `BrowserPlatform.OpenProcess`; komentarz metody wspomina adopcję -- podłączenie.
- [ ] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` -- rig: lista procesów (`pid`, ścieżka, linia), rodzice, `OpenProcess`, flaga rzucania (wzór `NativeAppHostTests`). Po jednym teście na wiersz macierzy, w tym: adopcja korzenia (dziecko o tej samej ścieżce i linii pominięte), okno zminimalizowane widoczne adoptowane, samo okno Qt → `noStreamWindow`, prefiks app, inny host, `quit <host>`, inna ścieżka obrazu, brak pliku klienta, `openProcess` `null`, seam rzuca w Probe i w Start, Start przy żywym kliencie (zero `Process.Start`, `CommandCompleted` z `cmdId`), Start po adopcji sondą (bez drugiego wyszukania), Start przy kliencie bez okna (nowy `stream`), Stop adoptowanej przez `quit` z `Exe` i `Host` (jeden `ProcessExited`), wyjście samo i Stop po nim (`exitAlreadyReported`), Probe i Start równolegle 100 rund dają jedną sesję i zero `Process.Start` -- `verify`: adopcja `adopted:true`, milczenie bez okna i bez procesu.
- [ ] `tests/MediaStation.Core.Tests/MoonlightCliTests.cs` -- teoria `IsStreamOf` (istniejące przypadki + `stream h "Steam Big Picture"` przy app `Steam` → false, ukośniki i cytaty, token `stream` jako token 0 → false, `quit h` → false), `SplitCommandLine` (cytaty, `\"`, ukośniki przed cytatem), `AdoptionRoots` (ścieżka względna i `..` normalizowane, inna ścieżka, korzeń vs dziecko, kolejność `pid`).
- [ ] `tests/MediaStation.Core.Tests/OrchestratorMoonlightAdoptionTests.cs` (nowy) -- na `StartedWith(WebAndMoonlight())`: (1) adopcja `moonlight-pc` daje dokładnie `MuteProcessTree(rootPid)`, `MinimizeWindow(hwnd)`, `ShowShell`, `SetManagedWindows`, stan `Background`, bez `StartApp` i routingu aplikacji; (2) potem `LaunchApp` daje `ActivateWindow(hwnd)`, `UnmuteProcessTree(rootPid)`, routing `App/Moonlight/Allowed`, bez `StartApp`, stan `Foreground`; (3) adoptowane okno na wierzchu (`ForegroundChanged(hwnd, rootPid)` i timer ustalenia) daje `Foreground` z `UnmuteProcessTree` i routingiem, bez `ActivateWindow`; (4) `LaunchApp` w `NotRunning`, potem `AppWindowAttached` (start, który host zakończył adopcją) daje `Foreground` z `ActivateWindow` -- `verify`: adoptowana aplikacja w tle dostaje `MuteProcessTree`, a „`Background` albo `Foreground` zgodnie z oknem na wierzchu” (Design Notes).
- [ ] `tools/check-moonlight-host.ps1` -- trzy nowe fazy, każda z własnym `try/catch/finally` (porażka fazy nie pomija następnych), `Stop-RunClients` po `pid` z logu i `ShowWindow` dodane do P/Invoke:
  - **M10** (prawdziwy klient, po M1, z prawdziwym `settings.json`; not applicable z powodem M1, gdy host nie odpowiada albo klienta brak): MediaStation A, OK, `appWindowAttached {adopted:false}`; `Stop-Process -Force` A przy strumieniu na wierzchu; klient żyje (ten `pid`, `IsWindow(hwnd)`); MediaStation B: asercje adopcji (AC 2); OK: asercje powrotu (AC 3); Home, Zamknij: werdykt stopu jak w M1 próba 1 (`stage` `quit` albo `close`), brak procesu Moonlight.
  - **M8** (stand-in, po M4-M6): A, OK, attach `adopted:false`; kill A przy stand-inie na wierzchu; B: adopcja; OK: powrót; Home; zwykłe zamknięcie B (`Stop-MediaStation`, w logu B wpis `stop`); stand-in żyje; C: adopcja z okna zminimalizowanego; OK: powrót; Home, Zamknij: `moonlightQuit`, `stage: quit`, jeden `processExited` w < 10 s, bez stand-ina. Zdarzenia stand-ina: dokładnie jeden `start` przed Zamknij.
  - **M9** (stand-in, po M8): D, OK, attach; kill D; `ShowWindow(hwnd, SW_HIDE)`; E: przez 15 s od pierwszego `snapshotPublished` zero `appWindowAttached` tej aplikacji, jeden `moonlightAdoptionSkipped {pid: ukryty, reason: noStreamWindow, trigger: probe}`, brak `appStateChanged` tej aplikacji; OK: `moonlightAdoptionSkipped {trigger: start}`, jedno `appLaunch` z nowym `pid`, jedno `appWindowAttached {adopted:false, rootPid ≠ ukryty}`, stan `foreground`, dwa `start` stand-ina. Sprzątanie: `Stop-MediaStation` E, `Stop-RunClients` obu `pid`.
  - Funkcje czyste z przypadkami pass i fail w `-SelfTest`: `Get-AdoptionProblems -Entries -AppId -Hwnd -RootPid` (AC 2), `Get-AdoptedReturnProblems -Entries -AppId -Hwnd -RootPid` (AC 3), `Get-NoWindowProbeProblems -Entries -AppId -HiddenPid` i `Get-NoWindowStartProblems -Entries -AppId -HiddenPid`, `Get-StandInStartProblems -Events -Expected`. Każda faza: `Get-HostLogProblems` i `Get-UnexpectedLogProblems` (`appIconMissing`) na logu każdego swojego przebiegu MediaStation. `.SYNOPSIS`/`.DESCRIPTION` i oba komunikaty PASS dostają M8-M10; zrzuty `m8-adopted.png`, `m8-returned.png`, `m9-new-stream.png`, `m10-adopted.png`.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-308 (po polsku, format DW-307, `owner: epic-moonlight-native`, `status: open`, `severity: low`): klient bez linii `stream <host> <app>` wpisu (strumień z GUI Moonlighta) i klient po końcu sesji po stronie hosta (żywy proces bez okna strumienia) nie są adoptowane, więc OK uruchamia nowy `stream` obok nich, a stary proces zostaje -- granica adopcji zapisana jawnie.

**Acceptance Criteria:**
- Given gałąź zbudowana na UM760, when `dotnet test`, then przechodzą nowe testy `MoonlightHostTests`, `MoonlightCliTests` i `OrchestratorMoonlightAdoptionTests` oraz cały zestaw (wyjątek DW-301 z Verification).
- Given żywy klient (prawdziwy w M10, stand-in w M8) ze strumieniem uruchomionym przez poprzednią instancję MediaStation, when nowa instancja startuje, then w ciągu 20 s od jej pierwszego `snapshotPublished` jej log ma dokładnie jedno `appWindowAttached` tej aplikacji z `adopted: true`, `class: SDL_app`, tym samym `hwnd` i `rootPid`, co przed restartem, `audioRuleApplied {rootPid, muted: true}` i `appStateChanged` do `background`, a zero `appLaunch` i zero `appStateChanged` do `starting`. Okno jest `IsIconic`, a shell jest na wierzchu. Dotyczy restartu po kill i (M8) po zwykłym zamknięciu z wpisem `stop`.
- Given ta adopcja, when kontrola naciska OK na kafelku, then w ciągu 10 s stan to `foreground`, log ma `windowCommand ActivateWindow` z tym `hwnd` i `completed` oraz `audioRuleApplied {rootPid, muted: false}`, na wierzchu jest to samo `hwnd`, a log tej instancji nadal ma zero `appLaunch`, a stand-in (M8) nadal jeden `start`.
- Given sesja adoptowana po Home, when kontrola wybiera Zamknij w AppMenu, then log ma `moonlightQuit {args: [quit, <host>]}`, jedno `processExited {cause: stop}` i `appStateChanged` do `notRunning`, a po 10 s (M8) albo 15 s (M10) nie ma procesu klienta.
- Given stand-in żyje z ukrytym oknem po kill MediaStation (M9), when nowa instancja startuje i potem kontrola naciska OK, then przed OK nie ma `appWindowAttached` tej aplikacji, a jest `moonlightAdoptionSkipped {reason: noStreamWindow, trigger: probe}`; po OK jest jedno `appLaunch` z nowym `pid` i jedno `appWindowAttached {adopted: false}` z tym `pid`.
- Given przebieg `tools/check-moonlight-host.ps1` z fazami M8-M10, when kontrola kończy przebieg (także po przerwanej fazie), then `apps.json` i `settings.json` są bajt w bajt takie jak przed nim, a każda faza nie ma `warn`/`error` poza `appIconMissing` i dozwolonymi w M2/M3.

## Implementation Notes

## Plan Change Log

## Review Triage Log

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

Status: ready-for-dev (2026-11-24, UM760: MEDIASTATION, F7BSI, EliteMini Series; etap planu, wywołanie „Halt after planning.”).

Plan przeszedł bramkę READY FOR DEVELOPMENT po jednej poprawce (AC o przywróceniu plików bez „when”). Trasa `full` (pinned), `risk: high` (wpis ma `medium`; podniesione, bo zmiana dotyka ścieżki `Start` każdego Moonlighta i zamykania adoptowanego procesu przez `quit`). Kod produktu bez zmian w tym etapie. Decyzje `(auto)` są w Design Notes: odczyt „Background albo Foreground” jako AD-10 + AD-15, wyszukanie adopcji także w `Start`, dopasowanie po ścieżce i tokenach linii poleceń, wpisy `moonlightAdoptionSkipped`, dowód AD-17 przez zwykłe zamknięcie i kill, DW-308 jako granica adopcji.
