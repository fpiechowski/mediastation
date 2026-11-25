---
title: 'Zamknij kończy prawdziwego klienta Moonlight przez quit bez czekania na limit 30 s (DW-309)'
type: 'bugfix'
ticket: '13'
created: '2026-11-25'
status: 'built'
baseline_revision: '6417eb53bb948134e42211409e03363706eb5663'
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

Maszyna planu: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), sprawdzone poleceniem z AGENTS.md 2026-11-25. Kod czytany na `6417eb53bb948134e42211409e03363706eb5663`. Host strumienia `alder:47989` raz odpowiada, raz nie; plan nie zakłada, że odpowie. Etap planu nie uruchamiał aplikacji ani klienta.

<intent-contract>

## Intent

**Problem:** Na prawdziwym kliencie (Moonlight 6.2.0, host `alder`) host strumienia odpowiada na `quit` po ok. 1 s (`Quit response ... status_code="200" ... <cancel>1</cancel>`). Mimo to proces `quit` i klient `stream` żyją do limitu 30 s (`moonlightQuitTimedOut`). Dopiero `WM_CLOSE` kończy klienta w 75 ms (`appStopped {stage: close}`), więc Zamknij zawsze trwa ok. 30 s, a kroki M1 i M10 kontroli `tools/check-moonlight-host.ps1` dają `close` zamiast `quit` (DW-309). Dodatkowo okno Qt procesu `quit` zabiera pierwszy plan na ok. 4 s (DW-307, log 10.7: `foregroundChanged {pid: quit}` po 0,2 s).

**Approach:** Najpierw diagnoza na żywym kliencie nowym skryptem `tools/probe-moonlight-quit.ps1`, który ustala, co dzieje się z oknem `SDL_app`, klientem `stream` i procesem `quit` po odpowiedzi hosta. Potem `MoonlightHost.StopSessionWithQuitAsync` czeka na trzy sygnały zamiast na samo wyjście korzenia. Koniec klienta `stream` działa jak dotąd. Odpowiedź hosta w logu procesu `quit` kończy drzewo `quit` po pidzie. Zniknięcie okna `SDL_app` kończy `quit`, a po 3 s także klienta, gdy nie skończył się sam. Każdy z tych dwóch końców ogłasza etap `quit`. Limit 30 s z `WM_CLOSE` i kill drzewa zostaje zabezpieczeniem (AD-10). Stand-in dostaje tryby odtwarzające oba warianty klienta, a kontrola fazy M11 i M12 na nich oraz zaostrzony werdykt M10.

## Boundaries & Constraints

**Always:**
- `quit` startuje tylko jak dziś: sesja z `Hwnd != 0`, żywym korzeniem, `Exe` i `Host` (uruchomiona albo adoptowana). Bez tych warunków stop idzie dotychczasową ścieżką `CloseAndKillAsync`.
- Odpowiedź hosta liczy się tylko z pliku logu klienta, który powstał po starcie `quit` (czas utworzenia ≥ chwila startu − 1 s). Musi mieć linię z `Quit response:` i `status_code=` z wartością `200`, z cudzysłowami albo bez ukośnika. Inny kod albo log sprzed startu nie jest odpowiedzią, bo zabicie `quit` przed wysłaniem żądania zostawiłoby sesję gry na hoście.
- Okno strumienia uznaje się za zniknięte, gdy w dwóch kolejnych odczytach co `PollInterval` (100 ms) `IWindowApi.IsWindow(hwnd)` albo `IsVisible(hwnd)` daje `false`. Okno zminimalizowane jest widoczne, więc się nie liczy.
- Etap `quit` znaczy: klient skończył się w następstwie `quit`, sam albo zabity po zniknięciu okna. `graceful` dalej znaczy „korzeń wyszedł bez kill” (Design Notes 10.6). `appStopped` bez nowych pól.
- `ReportQuitFailure` czyta stan `quit` dokładnie raz, tuż przed pierwszym `KillQuit` (przy odpowiedzi, przy końcu czekania albo przy limicie). Proces `quit` nie przeżywa stopu: jest zabity przed `ProcessExited`.
- Najgorszy budżet stopu bez zmian: `QuitSettleTimeout` (3 s) ≤ `GracefulCloseTimeout` (5 s), więc okno znikające tuż przed limitem kończy stop przed `StopBudget` (40 s) < `stoppingTimeout` (45 s).
- Nowe wpisy logu są `info` i nie mają tekstu klienta (AD-13): `moonlightQuitAnswered {appId, cmdId, afterMs}` i `moonlightStreamWindowGone {appId, cmdId, afterMs}`, każdy najwyżej raz na stop. Reguły 10.3 i 10.6 bez zmian: `ProcessExited` najwyżej raz (DW-58), brak wyjątku przez port, host nie wynosi okien (AD-15).
- Prawdziwe `quit` przeciw `alder` kończy tylko sesję `stream`, którą uruchomiła sama kontrola albo sonda. Kod, komentarze, nazwy testów i wyjście skryptów są po angielsku.

**Never:**
- Nie zmieniać Orchestratora (`src/MediaStation.Core/Orchestrator/*`), `Messages.cs`, `AppCommands.cs`, `IAppHostPort`, `NativeAppHost`, ścieżki poprzedniej sesji w `StartCoreAsync` (`StopSessionAsync`) ani adopcji (DW-308 poza zakresem).
- Bez zmiany protokołu: bez nowych argumentów klienta, bez żądań HTTP do hosta strumienia, bez zmiany wartości `QuitTimeout` (30 s), `GracefulCloseTimeout` i `KillExitTimeout`.
- Nie luzować werdyktów M1 i M10. Nie ukrywać ani nie podnosić okien w produkcie; DW-307 wchodzi tylko przez szybsze zabicie `quit` i bramkę „shell na wierzchu 2 s po Zamknij”.
- Kontrole i sonda nie używają `taskkill` i zamykają tylko pidy z własnego startu albo z własnego logu.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Klient kończy się po `quit` | korzeń wychodzi w czasie czekania (stand-in bez trybu, M4) | jak dziś: `stage: quit`, `graceful: true`, `quit` zabity przed `ProcessExited`; `moonlightStreamWindowGone` dozwolone, gdy okno zniknęło dwa odczyty przed wyjściem | — |
| Okno znika, klient żyje | okno niewidoczne albo zniszczone w 2 odczytach, korzeń żyje 3 s dalej (tryb `linger`, M11) | `moonlightStreamWindowGone`, kill drzewa `quit`, po `QuitSettleTimeout` kill drzewa korzenia, `appStopped {graceful: false, stage: quit}`, jeden `ProcessExited` ok. 3,2 s po zniknięciu okna; bez `WM_CLOSE` i bez `moonlightQuitTimedOut` | korzeń nie wychodzi po kill: `processKillTimedOut` (warn) jak w `CloseAndKillAsync` |
| Okno znika, klient kończy się sam | jak wyżej, korzeń wychodzi 1 s po zniknięciu okna | `stage: quit`, `graceful: true`, bez kill korzenia | — |
| Klient czeka na koniec `quit` | odpowiedź w logu `quit` po 1 s; korzeń wychodzi, gdy `quit` zginie (tryb `wait-quit`, M12) | `moonlightQuitAnswered {afterMs}`, kill drzewa `quit` od razu, wyjście korzenia, `stage: quit`, `graceful: true`, `ProcessExited` po ok. 1 s | — |
| Odpowiedź hosta, klient zostaje | odpowiedź po 1 s, okno i korzeń żyją | `quit` zabity po odpowiedzi; po 30 s `moonlightQuitTimedOut`, `WM_CLOSE`, `stage: close` albo `kill` (zabezpieczenie AD-10) | — |
| Klient ignoruje `quit`, brak odpowiedzi | M5 (`ignore-close`), M6 (`quit-fails`) | bez zmian względem 10.6 (30–37 s `kill`, 30–32 s `close`, `moonlightQuitFailed` w M6) | — |
| Nie-odpowiedź | log sprzed startu `quit`, `status_code="503"`, brak linii, plik nieczytelny | brak `moonlightQuitAnswered`, `quit` żyje do innego sygnału albo limitu | błąd odczytu = pusta lista |
| Okno chwilowo niewidoczne | jeden odczyt `false`, następny `true` | to nie zniknięcie, czekanie trwa | — |
| `quit` nie wystartował | `Process.Start` rzuca albo daje `null` | bez czytania logu; okno i wyjście korzenia dalej kończą stop; `moonlightQuitFailed {startFailed}` jak dziś | — |
| Sesja adoptowana | sesja z `ProbeExisting`/`Start` (10.7), M10 | te same wiersze co wyżej | — |
| Korzenia nie da się obserwować | `HasExited`/`WaitForExitAsync` rzuca | ścieżka zamknięcia jak dziś, bez `moonlightQuitTimedOut` | — |

</intent-contract>

## Code Map

- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` -- `QuitTimeout`, `GracefulCloseTimeout`, `KillExitTimeout`, `PollInterval`, `StopBudget` (`:48-55`); konstruktor (`:79-130`, nowy seam po `clientLogLines`); `StopSessionWithQuitAsync` (`:742-796`, dziś jedno `WaitForExitAsync(limit)`) do przepisania na pętlę z `Task.Delay(PollInterval, _time)` (wzór `WaitForWindow` `:693-702`); `StartQuit` (`:799-833`), `ReportQuitFailure` (`:836-854`), `KillQuit` (`:856-874`), `CloseAndKillAsync` (`:880-932`: kill drzewa i `processKillTimedOut`, do wspólnego użycia po zniknięciu okna); `Session` (`:968-992`, `Hwnd`). `StopCoreAsync` (`:222-276`) i DW-58 bez zmian. Komentarz klasy (`:17-41`) opisuje stop.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` -- `LatestLogFile` (`:105-121`) i `ReadClientLogLines` (`:124-149`, najnowszy `%TEMP%\Moonlight-*.log`, wspólny odczyt). Dodać czysty wybór pliku po czasie utworzenia, `ReadClientLogLinesSince(DateTimeOffset)` i `IsQuitAnswered(IReadOnlyList<string>)`. `ReadClientLogLines` zostaje dla diagnostyki startu.
- `src/MediaStation.App/CompositionRoot.cs:489-506` -- `CreateMoonlightHost`: przekazać `MoonlightCli.ReadClientLogLinesSince`.
- `src/MediaStation.App/Platform/Window/IWindowApi.cs:39-43` -- `IsWindow`, `IsVisible` (produkcja: `Win32WindowApi`). Tylko do odczytu.
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` -- `Rig` (`:1335`, konstruktor hosta `:1353-1369`, przełączniki `quit` `:1422-1436`, `StartQuit` rigu `:1652-1698`, `PostClose` `:1726`), `FakeProcess` (`:1753`), `FakeWindows` (`:1806`, `IsWindow`/`IsVisible` dają dziś zawsze `true` `:1864`, `:1874`; `NativeAppHostTests` ma własny `FakeWindows`, więc zmiana go nie dotyka). Testy stopu z 10.6 i 10.7 (`:390-700`) mają przejść bez zmian treści asercji.
- `tests/MediaStation.Core.Tests/MoonlightQuitLoopTests.cs` -- host i prawdziwy Orchestrator (wzór `NotRunning` po czasie fake, bez `TimerElapsed`).
- `tests/MediaStation.Core.Tests/MoonlightCliTests.cs` -- miejsce na testy wyboru logu i `IsQuitAnswered`.
- `tools/sdl-app-standin/Program.cs` -- tryby przez `SDL_APP_STANDIN_MODE` (`:14-22`, `:54-61`), `RunQuit` (`:197-209`), `WatchQuit` (`:211-219`), `Proc` (`WmDestroy` → `PostQuitMessage`, `:247`), `Log`. csproj: komentarz trybów.
- `tools/check-moonlight-host.ps1` -- nagłówek M1–M10 (`:1-61`); `Get-QuitStopProblems` (`:277-306`), `Get-StandInEventProblems` (`:326-350`), `Invoke-StandInScenario` (`:887-946`, sprząta pidy z `appLaunch` i `moonlightQuit`), wywołania M4–M6 (`:1481-1483`), M8/M9 (`:1485-1486`); M1 (`:1314-1407`, kopia logu klienta tylko przy `close` `:1388-1389`, shell na wierzchu `:1381-1383`); `Invoke-RealAdoption` (M10, `:1205-1232`, dziś `-Stages quit,close`, `-MaxSeconds 36`, bez sprawdzenia shella); `-SelfTest` (`:512-607`, `Expect`, `V`, `S`, `QuitRun`); komunikaty PASS (`:1519-1522`).
- `tools/MediaStation.Checks.psm1` -- `Wait-ForegroundLock`, `Get-MoonlightClientPath`, `Wait-For` dla sondy.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-307 (`:3198`), DW-309 (`:3216`); wolne numery od DW-319.
- Dowód z 10.7 (UM760): `%LOCALAPPDATA%\MediaStation\logs\moonlight-host-evidence-20261124-200722\m1-stage-close-client.log` (log `quit`: odpowiedź 200 po 1 s) i log MediaStation 2026-11-24 20:08:45–20:09:15 UTC (okno `quit` na wierzchu 0,2–4,1 s, `moonlightQuitTimedOut` po 30 s, `appStopped {stage: close}` 75 ms później). Logu klienta `stream` z tego przebiegu już nie ma.

## Tasks & Acceptance

**Execution:**
- [x] `tools/probe-moonlight-quit.ps1` (nowy) -- sonda diagnostyczna DW-309 (nie kontrola i bez werdyktu produktu), parametry `-MoonlightHost` (domyślnie `alder`), `-MoonlightApp` (`Desktop`), `-SunshinePort` (47989), `-EvidenceDir`, `-SelfTest`. Exit 2, gdy trzyma `foreground.lock` (`Wait-ForegroundLock`), działa `MediaStation` albo `Moonlight`, nie ma klienta (`Get-MoonlightClientPath`) albo host nie odpowiada. Dwa przebiegi, każdy z własnym `stream <host> <app> --display-mode borderless --mute-on-focus-loss` (start, do 45 s na widoczne `SDL_app` w drzewie, potem 5 s), potem `quit <host>` i odczyty co 100 ms przez 35 s. Przebieg A: bez ingerencji. Przebieg B: zabicie `quit` po pidzie, gdy w jego logu jest odpowiedź (reguła z Always), albo po 5 s bez odpowiedzi. Zapis zmian w `quit-probe.jsonl`: ms od startu `quit`, żywy `stream`, żywy `quit` z kodem wyjścia, `IsWindow`/`IsVisible` okna, widoczne okna obu drzew (klasa, bez tytułów), pierwszy plan (pid, klasa), chwila odpowiedzi. Na końcu przebiegu `WM_CLOSE` do okna, do 5 s, potem `Stop-Process` własnych pidów; logi klienta powstałe od startu przebiegu są kopiowane do dowodów. Czysta funkcja `Get-QuitProbeClass -RunA -RunB` daje klasę: `exitsAlone` (A: `stream` kończy się < 30 s), `windowGone` (A: okno znika < 30 s, `stream` żyje), `waitsForQuit` (B: `stream` kończy się ≤ 5 s po zabiciu `quit` po odpowiedzi), `waitsForQuitNoAnswer` (to samo po zabiciu bez odpowiedzi), `streamStays` (żadne). `-SelfTest` ma po jednym przypadku na klasę -- diagnoza wymagana przed poprawką.
- [x] `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` -- `LatestLogFileSince(IEnumerable<(string Path, DateTime CreatedUtc, DateTime WrittenUtc)>, DateTime sinceUtc)` (najnowszy po zapisie spośród utworzonych ≥ `sinceUtc` − 1 s), `ReadClientLogLinesSince(DateTimeOffset since)` (odczyt jak `ReadClientLogLines`, pusta lista przy błędzie) i `IsQuitAnswered(IReadOnlyList<string>)` (reguła z Always) -- jedno źródło rozpoznania odpowiedzi.
- [x] `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` -- seam `Func<DateTimeOffset, IReadOnlyList<string>> quitLogLines` po `clientLogLines`; stała `QuitSettleTimeout` = 3 s. `StopSessionWithQuitAsync`: chwila startu `quit` z `_time.GetUtcNow()` przed `StartQuit`, pętla do `QuitTimeout` co `PollInterval` po wierszach macierzy (wyjście korzenia; odpowiedź → `moonlightQuitAnswered` i `ReportQuitFailure` + `KillQuit`; dwa odczyty bez okna → `moonlightStreamWindowGone` i koniec pętli). Po zniknięciu okna `KillQuit`, do `QuitSettleTimeout` na korzeń, potem kill drzewa korzenia i `KillExitTimeout` z `processKillTimedOut` (wspólny kod z `CloseAndKillAsync`). Wynik `StopOutcome(graceful, "quit")`. Po limicie ścieżka dzisiejsza. Komentarz klasy i metody po angielsku opisuje trzy sygnały i zabezpieczenie -- poprawka DW-309.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- `CreateMoonlightHost` przekazuje `MoonlightCli.ReadClientLogLinesSince` -- podłączenie.
- [x] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` -- rig: seam logu `quit` (zapisuje argument `since`, zwraca linie odpowiedzi od `QuitAnswerAfter` czasu fake), `QuitRemovesWindowAfter` (usuwa okno korzenia, `hwnd = pid + 1`), `QuitHidesWindowFor` (jeden odczyt niewidoczny), `RootExitsWhenQuitEnds` (korzeń kończy się przy kill `quit`), `RootExitsAfterWindowGone`; `FakeWindows.IsWindow`/`IsVisible` liczone z listy okien i `Hide(hwnd)`. Po teście na wiersz macierzy, w tym: `linger` (kill `quit` przed kill korzenia, kill korzenia po 3 s, `graceful: false`, `stage: quit`, `ProcessExited` przed upływem 4 s czasu fake od zniknięcia okna, zero `PostClose`, zero `moonlightQuitTimedOut`); okno znika, korzeń wychodzi w 1 s (`graceful: true`, zero kill korzenia); `wait-quit` (`moonlightQuitAnswered {afterMs: 1000}`, `since` = chwila startu `quit`, `ProcessExited` po ok. 1 s); odpowiedź i klient zostaje (po 30 s `WM_CLOSE`, `stage: close`, `quit` zabity już przy odpowiedzi); okno zniknięte tuż przed limitem (29,9 s) kończy się `stage: quit` przed `StopBudget`; jeden niewidoczny odczyt bez skutku; `quit` z `startFailed` i zniknięciem okna (`stage: quit`, jeden `moonlightQuitFailed`); sesja adoptowana i zniknięcie okna (`stage: quit`, jeden `ProcessExited`); `ReportQuitFailure` raz przy odpowiedzi; `QuitSettleTimeout <= GracefulCloseTimeout` -- `verify`: stand-in w testach.
- [x] `tests/MediaStation.Core.Tests/MoonlightCliTests.cs` -- teoria `IsQuitAnswered` (linia z logu 10.7 `status_code=\"200\"` → true, bez ukośników → true, `503` → false, `<cancel>0</cancel>` przy 200 → true, brak linii → false, pusta lista → false); `LatestLogFileSince` (plik sprzed `since` − 1 s pominięty, najnowszy po zapisie wybrany, pusta lista → `null`).
- [x] `tests/MediaStation.Core.Tests/MoonlightQuitLoopTests.cs` -- prawdziwy Orchestrator: zniknięcie okna klienta, który żyje, daje snapshot `NotRunning` przed 5 s czasu fake od Zamknij, bez `TimerElapsed`; odpowiedź w logu i klient czekający na `quit` dają `NotRunning` po ok. 1 s.
- [x] `tools/sdl-app-standin/Program.cs` (+ csproj) -- tryb `linger`: instancja `stream` po sygnale loguje `quitReceived {ignored: false}`, niszczy okno, loguje `linger {pid}` i żyje do kill (bez `PostQuitMessage` w tym trybie). Tryb `wait-quit`: instancja `quit` zakłada nazwany mutex `Local\MediaStation.SdlAppStandIn.QuitAlive` (posiadany do końca procesu), zapisuje `%TEMP%\Moonlight-<unix s>-standin.log` z linią odpowiedzi w formacie z logu 10.7, loguje `quitLog {path}`, ustawia zdarzenie i żyje do kill; instancja `stream` po sygnale loguje `quitReceived {ignored: false}`, czeka na mutex (porzucony mutex = koniec `quit`), loguje `quitEnded` i niszczy okno. Pozostałe tryby bez zmian; komentarz pliku i csproj opisują tryby -- E2E bez hosta dla obu wariantów.
- [x] `tools/check-moonlight-host.ps1` -- (1) `Get-StandInEventProblems` ze scenariuszami `linger` (jedno `quit`, jedno `quitReceived {ignored: false}`, jedno `linger`, zero `close`) i `wait-quit` (jedno `quit`, `quitLog`, `quitReceived`, `quitEnded`, zero `close`). (2) Nowe `Get-QuitSignalProblems -Entries -AppId -Signal windowGone|answered -Graceful`: dokładnie jeden wpis sygnału, `appStopped.graceful` równe oczekiwanemu. (3) Fazy M11 (`linger`) i M12 (`wait-quit`) przez `Invoke-StandInScenario` po M6: `-Stages quit -MinSeconds 0 -MaxSeconds 10 -TimedOut 0 -NotRunningLagSeconds 1` plus `Get-QuitSignalProblems`. M12 w `finally` usuwa plik z `quitLog`. (4) M10: werdykt jak M1 bez dopuszczenia `close` (`-Stages quit -MaxSeconds 29.9 -TimedOut 0`) i shell na wierzchu 2 s po Zamknij. (5) M1 i M10 zapisują w `measurements.jsonl` i nocie listę sygnałów stopu (`answered`, `windowGone` albo `rootExit`) z `afterMs`. Logi klienta powstałe od OK próby kopiują do dowodów przy każdym przebiegu, nie tylko przy `close`. (6) Przypadki `-SelfTest` pass i fail dla nowych funkcji i scenariuszy; nagłówek i komunikaty PASS opisują M11, M12 i nowe M10 -- `verify`: M1 i M10 zielone, stand-in dla obu wariantów.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- linia `Update (2026-11-25 (auto), Dev 10.13, ran on UM760 ...)` w DW-309 (klasa z sondy albo „diagnoza not applicable: host nie odpowiadał” z godzinami sond, poprawka) i w DW-307 (oś pierwszego planu z sondy, część DW-307 zamykana przez wcześniejsze zabicie `quit`). Statusy zmienia E2E według Verification -- zapis diagnozy przy rejestrze.

**Acceptance Criteria:**
- Given gałąź zbudowana na UM760, when `dotnet test`, then przechodzą nowe testy `MoonlightHostTests`, `MoonlightCliTests` i `MoonlightQuitLoopTests` oraz cały zestaw (wyjątek DW-301 z Verification), w tym test `quit`, który nie kończy się po zniknięciu okna, kończonego po pidzie etapem `quit`, i test klienta, który nie znika, z `stage: close` po 30 s.
- Given host `alder:47989` odpowiada na starcie etapu dev albo ok. 10 min później, when Dev uruchamia `tools/probe-moonlight-quit.ps1`, then `## Implementation Notes` mają klasę sondy, oś czasu obu przebiegów (ms odpowiedzi, zniknięcia okna, końca `stream` i `quit`, pierwszy plan) i ścieżkę dowodów. Klasa `streamStays` albo `waitsForQuitNoAnswer` kończy etap dev statusem `blocked` przed zmianą `src/` (Design Notes).
- Given host `alder:47989` nie odpowiada w obu sondach etapu dev, when Dev kończy diagnozę, then Implementation Notes mają godziny i wyniki obu sond oraz „diagnoza not applicable”, a poprawka powstaje według tego planu bez niej.
- Given host odpowiada w E2E, when `tools/check-moonlight-host.ps1` przechodzi M1 (próba 1, bez powtórki), then log stopu ma jedno `moonlightQuit {args: [quit, alder]}`, jedno `processExited {cause: stop}` mniej niż 29,9 s po nim, `appStopped {stage: quit}`, zero `moonlightQuitTimedOut`, `muted: false` przed `processExited` i `stopping>notRunning` z `ProcessExited`. Shell jest na wierzchu 2 s po Zamknij, nie zostaje proces `Moonlight`, a nota M1 podaje sygnał stopu.
- Given ten sam przebieg, when M10 zamyka sesję adoptowaną, then spełnia te same warunki co M1 (bez dopuszczenia `close`) i nie zostaje proces `Moonlight`.
- Given stand-in `linger` (M11), when Zamknij po Home, then `processExited` przychodzi mniej niż 10 s po `moonlightQuit`, jest jedno `moonlightStreamWindowGone`, `appStopped {graceful: false, stage: quit}`, stand-in ma `linger` i nie ma `close`, nie ma `warn`, a nie zostaje żaden `sdl-app-standin`.
- Given stand-in `wait-quit` (M12), when Zamknij po Home, then `processExited` przychodzi mniej niż 10 s po `moonlightQuit`, jest jedno `moonlightQuitAnswered`, `appStopped {graceful: true, stage: quit}`, stand-in ma `quitEnded` bez `close`, nie zostaje żaden `sdl-app-standin`, a plik z `quitLog` jest usunięty.
- Given przebieg kontroli bez hosta albo z nim, when kończy się, then M2–M6, M8, M9, M11 i M12 przechodzą, `settings.json` i `apps.json` są bajt w bajt jak przed nim, a `tools/check-moonlight-return.ps1 -StandIn -Cycles 2` i `tools/check-audio-tiles.ps1` dają exit 0.

## Implementation Notes

### Diagnoza DW-309 (2026-11-25, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series)

- Sonda hosta `alder:47989` na starcie etapu dev: **odpowiada** (TcpClient, limit 2 s, 04:56:01 czasu lokalnego). Druga sonda niepotrzebna.
- `tools/probe-moonlight-quit.ps1` (nowy, `-SelfTest` 15 przypadków zielone w `powershell` i `pwsh`) uruchomiony na żywo bez zmiany `src/` (04:57–04:59, exit 0). Dowody: `%LOCALAPPDATA%\MediaStation\logs\moonlight-quit-probe-20261125-035736\` (`quit-probe.jsonl`, `summary.json`, logi klienta `stream` i `quit` obu przebiegów).
- **Klasa: `windowGone`.** Okno `SDL_app` znika po zaledwie 0,6–0,7 s od startu `quit` (A 619 ms, B 684 ms), PRZED odpowiedzią hosta (A 1392 ms, B 1229 ms). Klient `stream` nie kończy się sam w 35 s (żadnego `streamEnded` w obu przebiegach): zostaje z widocznym oknem Qt (`Qt6120QWindowIcon`, to okno „Połączenie przerwane / Kod błędu: -1” z logu klienta: `Control stream received unexpected disconnect event`, `Connection terminated: -1`, `Quit event received` po 10 s od startu streamu, a potem sprzątanie), dopóki ktoś go nie zamknie. Dlatego dotychczasowe czekanie na wyjście korzenia trwało do limitu 30 s, a `WM_CLOSE` (do okna Qt tego samego procesu, DW-309) kończył go w 75 ms.
- Przebieg A (bez ingerencji): proces `quit` kończy się sam po 4279 ms z kodem 0 (a więc to on trzyma okno Qt na wierzchu do ok. 4,1 s; po zniknięciu jego okna pierwszy plan trafia gdzie indziej).
- Przebieg B (zabicie `quit` po odpowiedzi hosta, 1229 ms, pid 15108): `quit` kończy się po 188 ms; klient `stream` dalej żyje (to potwierdza, że koniec `quit` nie jest warunkiem końca klienta, więc klasa `waitsForQuit` odpada, a zabicie `quit` po odpowiedzi jest bezpieczne dla sesji hosta: odpowiedź 200 z `<cancel>1</cancel>` była już w logu).
- Oś pierwszego planu (DW-307): start `quit` 0 ms: okno `SDL_app` klienta `stream` (pid 8532); 263 ms (A) / 296 ms (B): okno Qt procesu `quit` (`Qt6120QWindowIcon`) na wierzchu; 619–684 ms: okno SDL znika; A: okno `quit` na wierzchu do 4093 ms (potem Chrome, pid 16176: MediaStation nie działał); B: `quit` zabity po 1229 ms, wierzch pusty, potem Chrome po 1417 ms. Zabicie `quit` po odpowiedzi (ok. 1,2–1,4 s) skraca czas okna Qt `quit` na wierzchu z ok. 4 s do ok. 1 s, o czym mówi Design Notes.
- Wniosek dla poprawki: dobrą klasą jest `windowGone` (Design Notes: klasa nie blokuje; `exitsAlone` odpadło, bo `stream` nie kończy się sam). Poprawka według planu bez zmian: sygnał zniknięcia okna `SDL_app` (dwa odczyty) kończy `quit` po pidzie, po `QuitSettleTimeout` (3 s) także klienta, stage `quit`, `graceful: false`; odpowiedź hosta w logu `quit` zabija `quit` od razu (sygnał `answered`), a klient `stream` kończy się dopiero wtedy po zniknięciu okna (tu okno już dawno zniknęło, więc `windowGone` przychodzi pierwszy, ok. 0,7 s od startu `quit`).

### Implementacja (2026-11-25 (auto), Dev 10.13, ran on UM760)

- `tools/probe-moonlight-quit.ps1`: dwa przebiegi (A bez ingerencji, B z zabiciem `quit` po odpowiedzi), `quit-probe.jsonl`, klasa przez `Get-QuitProbeClass`, `-SelfTest` 15 przypadków (po jednym na klasę i na regułę odpowiedzi). Wołający `Wait-ForegroundLock` zatrzymuje się inline (`exit 2`), bo `check-checks-module.ps1` rozpoznaje tylko `exit`, `return`, `throw` i `Stop-CouldNotRun`/`Stop-NotStarted`.
- `MoonlightCli`: `LatestLogFileSince`, `ReadClientLogLinesSince`, `IsQuitAnswered` (wyrażenie `status_code=\?"?200(?![0-9])` w linii z `Quit response:`; klasa `partial` pod `GeneratedRegex`).
- `MoonlightHost.StopSessionWithQuitAsync`: pętla co `PollInterval`, w której czekaniem jest `WaitForExitAsync` z tokenem 100 ms (wyjście korzenia przerywa je od razu, a korzeń, którego nie da się obserwować, rzuca jak dotąd i idzie ścieżką zamknięcia). Po wyjściu korzenia: etap `quit`, graceful. Odpowiedź w logu `quit` (czytanym tylko, gdy `quit` żyje): `moonlightQuitAnswered`, `ReportQuitFailure` raz, `KillQuit`. Zniknięcie okna w dwóch odczytach: `moonlightStreamWindowGone`, a po `QuitSettleTimeout` (3 s) `KillQuit` i `KillTreeAndWaitAsync` (wspólny kod z `CloseAndKillAsync`), etap `quit`, `graceful: false`. Limit 30 s: `moonlightQuitTimedOut` i `CloseAndKillAsync` jak w 10.6. `GracefulCloseTimeout` jest `internal` (test porządku z `QuitSettleTimeout`).
- Stand-in: tryby `linger` i `wait-quit` (sprawdzone ręcznie poza MediaStation: `linger`: okno znika, proces zostaje po zabiciu `quit`; `wait-quit`: klient kończy się po zabiciu `quit`, zdarzenia `quitLog`, `quitReceived`, `quitEnded`).
- `tools/check-moonlight-host.ps1`: `Get-QuitSignalProblems`, `Get-StopSignals`, `Get-ClientLogsSince`, `Remove-StandInQuitLogs`, sceny M11 i M12, M1 jedna próba (bez `close`), M10 jak M1 plus shell na wierzchu po 2 s, sygnał stopu w nocie i `measurements.jsonl`, logi klienta kopiowane przy każdym przebiegu; `-SelfTest` zielony w `powershell` i `pwsh`.
- Weryfikacja Dev (current machine = UM760): `dotnet build` 0 błędów 0 ostrzeżeń; `dotnet build tools/sdl-app-standin -c Release` 0 błędów; `dotnet test` 4225 testów, 0 niepowodzeń (1 pominięty, jak przed zmianą); `-SelfTest` sondy i kontroli w `powershell` i `pwsh` exit 0; `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 w obu powłokach. Aplikacji ani kontroli na żywo (`check-moonlight-host.ps1`, `check-moonlight-return.ps1`, `check-audio-tiles.ps1`) ten etap nie uruchamiał: to E2E.

### Odchylenia od planu (2026-11-25 (auto))

1. **Zabicie `quit` po zniknięciu okna czeka na odpowiedź hosta albo na koniec okresu osiadania.** Plan: zniknięcie okna kończy drzewo `quit` od razu. Sonda pokazała, że okno `SDL_app` znika po 0,6–0,7 s, PRZED odpowiedzią hosta (1,2–1,4 s). Zabicie `quit` w tym momencie mogłoby przerwać żądanie, gdy okno zniknęło z innego powodu niż anulowanie sesji przez host (np. użytkownik zamknął je sam), i zostawić grę na hoście (Always: „Zabicie quit przed wysłaniem żądania…”). Dlatego `quit` ginie przy odpowiedzi hosta albo, najpóźniej, razem z klientem po `QuitSettleTimeout`. Skutek na żywo: Zamknij ok. 3,7 s (zniknięcie okna 0,7 s + 3 s), okno Qt `quit` na wierzchu do odpowiedzi (ok. 1,2 s). Wiersze macierzy i AC bez zmian (`linger`: `processExited` ok. 3,2 s po zniknięciu okna).
2. **Limit 30 s odracza się o jeden odczyt, gdy okno jest właśnie nieobecne** (`missingReads == 0`), żeby okno znikające w ostatnich 200 ms przed limitem było jeszcze widziane i kończyło stop etapem `quit` (wiersz „okno zniknięte tuż przed limitem” z planu).
3. **Odczyt logu `quit` tylko, gdy `quit` żyje** (po jego własnym końcu odpowiedź nie jest potrzebna, a zabijać nie ma czego).

## Plan Change Log

## Review Triage Log

### 2026-11-25 — Review pass
- verdicts: 29 findings — high 0, medium 3, low 19, false 5, maybe-false 2
- findings:
  - `[low]` `[reject]` (Blind 1, Edge 1) settle: `quit` zabity 3 s po zniknięciu okna bez odpowiedzi hosta może zostawić grę na hoście — zniknięcie okna w 0,6 s następuje, gdy host sam anuluje sesję (sonda), więc żądanie już poszło; przypadek wymaga innej przyczyny zniknięcia okna i braku odpowiedzi w 3 s; odroczenie zabicia do odpowiedzi jest już w kodzie (odchylenie 1), dalszy bufor to nowa polityka poza intencją
  - `[low]` `[reject]` (Blind 2) ścieżka `answered` modeluje zachowanie, którego prawdziwy klient nie ma (klasa `windowGone`) — plan (Design Notes: trzy sygnały zamiast wyboru wariantu) zapisał to świadomie, a ścieżka skraca okno Qt `quit` na wierzchu
  - `[low]` `[reject]` (Blind 3, Edge 6) odczyt logu `quit` co 100 ms — ograniczony do życia `quit` i do 30 s, odpowiedź przychodzi po ok. 1,3 s (ok. 13 odczytów); cache ścieżki to złożoność bez wykazanej szkody
  - `[low]` `[reject]` (Blind 4, Edge 4) filtr po czasie utworzenia z luzem 1 s może wybrać log `stream` startowanego w sekundę przed Zamknij — taki log nie ma linii `Quit response:` (pisze ją tylko `quit`), więc skutek to brak sygnału `answered` i dalsze sygnały; Zamknij w 1 s od startu jest nierealne
  - `[low]` `[patch]` (Blind 5) fixtures logu miały prawdziwy znak nowej linii zamiast tekstu `\n` z prawdziwego logu — poprawione w `MoonlightHostTests` (seam) i `MoonlightCliTests`
  - `[medium]` `[patch]` (Blind 6) test „okno ukryte na jeden odczyt” mógł przejść bez odczytu — licznik `FakeWindows.VisibleReads` i czekanie na odczyt przed `Unhide`
  - `[medium]` `[patch]` (Blind 7) brak testu odpowiedzi w czasie osiadania — dodany `An_answer_during_the_settle_time_kills_quit_once...` (jedno zabicie `quit`, jedno klienta, jeden `appStopped`)
  - `[low]` `[reject]` (Blind 8) test `QuitSettleTimeout <= GracefulCloseTimeout` — plan nakazał go wprost (Always), a najgorszy przypadek pokrywa test „okno tuż przed limitem” z `elapsed < StopBudget`
  - `[low]` `[reject]` (Blind 9) pętla `for ($attempt -le 1)` i kopie `Get-ClientLogsSince`/`Test-QuitAnswered` w sondzie — kosmetyka narzędzi, sonda jest samodzielnym skryptem diagnostycznym; reguła pojedynczego źródła w `check-checks-module` przechodzi
  - `[low]` `[defer]` (Blind 10) trzy sygnały, osiadanie i zależność od logu w `%TEMP%` nie są zapisane w AD-10 — zmiana architektury należy do Winstona/Sofii przy zamknięciu epiki; do `Open` w handoffie
  - `[low]` `[reject]` (Edge 2) nieaktualny lub ukryty `hwnd` zabija zdrowego klienta ok. 3,2 s po Zamknij — Zamknij ma zakończyć klienta, więc zabicie po dwóch odczytach bez okna nie zmienia celu
  - `[low]` `[patch]` (Edge 3) `quit.HasExited`/`ExitCode` w pętli i w `ReportQuitFailure` mogły rzucić i pominąć `KillQuit` — `IsAlive` i `TryGetFailureExitCode` łapią `InvalidOperationException`/`Win32Exception`
  - `[low]` `[reject]` (Edge 5) `<cancel>0</cancel>` liczone jako odpowiedź — plan wymaga tego wprost (macierz i test `IsQuitAnswered`), a zabicie `quit` po wysłanym żądaniu niczego nie psuje
  - `[low]` `[patch]` (Edge 7) `Remove-StandInQuitLogs` zostawiał plik, gdy `quitLog` nie został zapisany — stand-in loguje `quitLog` przed zapisem odpowiedzi, a kontrola usuwa wszystkie `Moonlight-*-standin.log`
  - `[low]` `[reject]` (Edge 8) zniknął zrzut `m1-stage-close` — `m1-closed` i logi klienta są zapisywane przy każdym przebiegu
  - `[false]` `[reject]` (Edge claim 9) „każdy sygnał dowodzi końca sesji” — to zdanie Design Notes planu (nie edytujemy); skutek praktyczny opisuje reguła z odchylenia 1
  - `[low]` `[patch]` (Edge claim 10) opis „trzy sygnały, pierwszy kończy czekanie” w deferred-work — poprawiony: odpowiedź hosta zabija `quit`, a czekanie na korzeń trwa dalej
  - `[low]` `[reject]` (Edge claim 11) wiersz macierzy „kill drzewa `quit` po zniknięciu okna” a kod zabija `quit` przy odpowiedzi albo po osiadaniu — odchylenie 1 zapisane w Implementation Notes z powodem
  - `[medium]` `[patch]` (Gap 1) brak testu adaptera `ReadClientLogLinesSince` na prawdziwych plikach — dodany internal overload z katalogiem i test z `SetCreationTimeUtc`/`SetLastWriteTimeUtc` (stary log z odpowiedzią 200 nie jest zwracany); podpięcie w `CompositionRoot` jest typowane (`Func<DateTimeOffset, …>`), więc `ReadClientLogLines` nie skompiluje się w jego miejsce
  - `[low]` `[reject]` (Gap, inne) kopie reguły odpowiedzi w C# i PowerShellu mogą się rozjechać — sonda i C# mają własne testy tej samej linii z logu 10.7
  - `[false]` `[reject]` (Intent) rozbieżności czytań intencji (żywa maszyna a stand-in, zabicie klienta po zniknięciu okna, stały bufor 3 s) — opis wpisu dopuszcza zabicie klienta („drzewo quit po pidzie… stop etapem quit”), Design Notes planu przyjmują `graceful: false`; dowód na żywo (M1/M10/M11/M12) należy do E2E
  - `[false]` `[reject]` (Intent) DW-307 bez zmiany foreground w kodzie — wpis mówi „tylko tyle, ile trzeba, by shell był na wierzchu”; bramką jest shell na wierzchu po 2 s w M1 i M10
  - `[low]` `[reject]` (Blind) wpis DW-307 „ok. 1 s zamiast ok. 4 s” z dwóch przebiegów — liczby pochodzą z przebiegów A i B sondy, tekst aktualizacji mówi o tych przebiegach
  - `[low]` `[reject]` (Blind) sonda zabija po rodzicielstwie pidów, ryzyko ponownego użycia pidu — drzewo liczone z żywej mapy ułamek sekundy wcześniej, ryzyko pomijalne
  - `[false]` `[reject]` (Gap) podpięcie `CompositionRoot` bez testu — patrz wiersz Gap 1, kompilator pilnuje sygnatury
  - `[low]` `[reject]` (Intent) M1 z 2 prób do 1 — zaostrzenie zgodne z AC 4 („próba 1, bez powtórki”)
  - `[low]` `[reject]` (Intent) sonda, kopie logów, zaostrzone M10 — zakres planu (Tasks)
  - `[maybe-false]` `[reject]` (Edge) okno zniknęło już przy pierwszym odczycie (sesja z ukrytym oknem) — i tak kończy stop etapem `quit` po ok. 3,2 s; to nie wada (Zamknij), nie było wykazane, że host może uznać okno za zniknięte bez przyczyny
  - `[maybe-false]` `[reject]` (Blind) sonda bez wpisu w indeksie narzędzi — w repo nie ma takiego indeksu; opis jest w nagłówku skryptu
  - `[low]` `[reject]` (Blind) brak testu `quit` kończącego się kodem ≠ 0 przed odpowiedzią — pokrywa go `A_failed_quit_does_not_stop_a_client_that_ends_on_its_own_before_the_limit`
  - `[false]` `[reject]` (Gap) tryb `wait-quit` stand-ina nie przechodzi przez `dotnet test` — przechodzi przez M12 w `check-moonlight-host.ps1` (E2E), a ręczny przebieg stand-ina jest w Implementation Notes
  - `[low]` `[reject]` (Edge) `Get-StopSignals` tylko zapisuje sygnał — AC 4 wymaga sygnału w nocie, nie jego werdyktu
  - `[low]` `[reject]` (Blind) test „settle ≤ grace” tautologiczny — jak wyżej (plan nakazał)
  - `[low]` `[reject]` (Blind) `Get-TreePids` w sondzie liczy po rodzicu — jak wyżej

## Design Notes

- **Trzy sygnały zamiast wyboru wariantu (2026-11-25 (auto)).** Opis wpisu dopuszcza dwa wyniki diagnozy: klient kończy się po zniknięciu okna albo czeka na koniec `quit`. Host obsługuje oba naraz. Odpowiedź hosta zabija `quit`, a zniknięcie okna zabija `quit` i, po 3 s, klienta. Każdy sygnał jest dowodem, że sesja na hoście się skończyła, więc nie trzeba zgadywać, który wystąpi. Diagnoza ustala, który działa na żywo, i zapisuje to w planie, a E2E potwierdza go wpisami `moonlightQuitAnswered` i `moonlightStreamWindowGone` w logu M1. Jeśli `quit` z jakiegoś powodu nie dostanie odpowiedzi, czekanie do limitu działa jak w 10.6.
- **Klasy, które blokują (2026-11-25 (auto)).** `streamStays`: po odpowiedzi hosta i zabiciu `quit` okno i klient żyją. Etap `quit` byłby wtedy możliwy tylko przez zamknięcie klienta zaraz po odpowiedzi, czyli przez nowe znaczenie etapu albo zmianę werdyktu M1, a tego wpis zabrania. `waitsForQuitNoAnswer`: klient czeka na `quit`, ale odpowiedzi nie widać w logu za życia `quit`, a zabicie po czasie bez odpowiedzi groziłoby otwartą sesją gry. W obu klasach Dev kończy `Status: blocked` z osią czasu i pytaniem do Ticket leada. Klasa `exitsAlone` przeczy DW-309: Dev zapisuje to i robi poprawkę, a E2E rozstrzyga.
- **Kill klienta po zniknięciu okna to nadal `quit` (auto).** Bez okna strumienia klient nie streamuje, a sesja na hoście skończyła się przez `quit`. Pozostały proces (np. okno Qt „połączenie przerwane”, spike S11) jest sprzątany po pidzie. `graceful: false` zapisuje, że trzeba go było zabić. `WM_CLOSE` nie ma dokąd iść, bo okna już nie ma.
- **Log po czasie utworzenia, nie najnowszy (auto).** Najnowszy plik `Moonlight-*.log` mógłby być logiem poprzedniego `quit`, zanim obecny założy swój. Fałszywa odpowiedź zabiłaby `quit` przed żądaniem i zostawiła grę na hoście. Filtr po czasie utworzenia (≥ start − 1 s) to wyklucza, a czas wybrania pliku nie jest krytyczny.
- **DW-307 tylko przez szybszy koniec `quit` (auto).** Okno Qt procesu `quit` brało pierwszy plan od 0,2 s do ok. 4 s. Po poprawce `quit` ginie po odpowiedzi (ok. 1 s) albo po zniknięciu okna. Produkt nie ukrywa ani nie podnosi okien (AD-15), a bramką jest „shell na wierzchu 2 s po Zamknij” w M1 i, od tego wpisu, w M10.
- **M10 zaostrzone (auto).** `verify` mówi „M10 tak samo” jak M1, więc M10 traci dopuszczenie `close` z 10.7 (`-Stages quit,close`, 36 s), które zapisywało DW-309, i dostaje sprawdzenie shella. To zaostrzenie, nie poluzowanie.
- **Tryb `wait-quit` stand-ina pisze do `%TEMP%` (auto).** Produkt czyta logi klienta z `Path.GetTempPath()`, a stand-in dziedziczy środowisko MediaStation. Nazwa `-standin.log` odróżnia plik, a kontrola go usuwa, żeby diagnostyka startu (`ReadClientLogLines`) nie trafiła na niego w następnych fazach.

## Verification

**Commands:**
- `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` -- expected: maszyna zapisana w Implementation Notes.
- Sonda hosta na starcie etapu dev: `Test-NetConnection alder -Port 47989` (albo `TcpClient` z limitem 2 s), a przy braku odpowiedzi drugi raz ok. 10 min później -- expected: godziny i wyniki obu prób w Implementation Notes.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-moonlight-quit.ps1`, gdy sonda hosta przeszła, przed zmianą `src/` -- expected: exit 0, klasa i oś czasu w Implementation Notes, dowody w `-EvidenceDir`; exit 2 to could-not-run z powodem.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-moonlight-quit.ps1 -SelfTest` i `pwsh -NoProfile -File tools/probe-moonlight-quit.ps1 -SelfTest` -- expected: exit 0.
- `dotnet build` -- expected: 0 błędów, 0 ostrzeżeń.
- `dotnet build tools/sdl-app-standin/sdl-app-standin.csproj -c Release` -- expected: 0 błędów.
- `dotnet test` -- expected: wszystkie przechodzą. Gdy pada tylko `ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order`, powtórzyć go 3 razy i zapisać „intermittent, DW-301”; nie blokuje. Każdy inny padający test blokuje (nazwa i 3 powtórzenia).
- `dotnet test --filter "FullyQualifiedName~MoonlightHostTests|FullyQualifiedName~MoonlightCliTests|FullyQualifiedName~MoonlightQuitLoopTests"` -- expected: wszystkie przechodzą; każdy wiersz macierzy ma test, który się wykonał.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-host.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-moonlight-host.ps1 -SelfTest` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1` i `tools/check-run-entries.ps1`, potem `pwsh -NoProfile -File` z tymi samymi dwoma -- expected: każdy exit 0.

**E2E (fp-e2e stage):**
- Sonda `alder:47989` (`TcpClient`, limit 2 s) na starcie E2E i, gdy nie odpowiada, drugi raz ok. 10 min później, obie z godziną w `## E2E checks`.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` -- expected: exit 0, wersja w logu `start` z HEAD.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-host.ps1` -- expected: exit 0. Host odpowiada: M1 i M10 według AC 3 i 4, z sygnałem stopu zapisanym w nocie i `measurements.jsonl` (to jest diagnoza na żywo na końcowym kodzie). Host nie odpowiada w obu sondach: M1 i M10 not applicable z powodem, a dowodem są testy na stand-inie, M11, M12 i diagnoza z etapu dev. Gdy druga sonda odpowie po przebiegu z M1 n/a, kontrola idzie drugi raz. Exit 2 to could-not-run.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-return.ps1 -StandIn -Cycles 2` -- expected: exit 0 (regresja 10.5 po zmianie stand-ina).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1` raz -- expected: exit 0 (regresja 10.11; zamyka prawdziwego klienta, gdy host odpowiada, inaczej stand-in z powodem).
- Rejestr: gdy M1 i M10 przeszły na żywo, E2E dopisuje w DW-309 `resolution` z folderem dowodów i ustawia `status: done`. Gdy shell był na wierzchu w obu, DW-307 dostaje linię Update z tym dowodem i zostaje `open`: okno Qt jest dalej widoczne do ok. 1 s. Bez hosta oba wpisy zostają `open` z Update „kod gotowy, dowód na żywo w odbiorze epiki”.
- Gałęzie bez przebiegu na żywo zapisane jawnie w `## E2E checks`: ta z dwóch ścieżek sygnału (`answered`, `windowGone`), która nie wystąpiła u prawdziwego klienta; `processKillTimedOut` po zniknięciu okna; jednoodczytowe zniknięcie okna; `quit` z `startFailed` przy żywym hoście (wszystkie mają testy jednostkowe).

## Auto Run Result

### Etap planu

Status: ready-for-dev (2026-11-25, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series; etap planu bmad-build-auto, trasa `full` (pinned), wywołanie „Halt after planning.”).

Plan przeszedł bramkę READY FOR DEVELOPMENT po jednej poprawce: AC o diagnozie łączył dwa przypadki (host odpowiada i nie odpowiada), więc został rozdzielony na dwa. `risk: high` (wpis ma `medium`). Podniesione, bo zmiana dotyczy każdego Zamknij Moonlighta: host zabija `quit` i klienta przed limitem na podstawie obserwowanych sygnałów (okno, log klienta), a fałszywy sygnał zostawiłby grę otwartą na hoście. Kod produktu bez zmian w tym etapie; aplikacji ani klienta nie uruchamiano. Dowód wejściowy przeczytany z dysku UM760: log `quit` i log MediaStation z E2E 10.7 (odpowiedź 200 po 1 s, okno `quit` na wierzchu 0,2–4,1 s, `WM_CLOSE` kończy klienta w 75 ms po limicie). Decyzje `(auto)` są w Design Notes: trzy sygnały zamiast wyboru wariantu, klasy sondy, które blokują dev (`streamStays`, `waitsForQuitNoAnswer`), kill klienta po zniknięciu okna jako etap `quit`, log `quit` wybierany po czasie utworzenia, DW-307 tylko przez szybszy koniec `quit`, zaostrzone M10 i plik logu stand-ina w `%TEMP%`.

### Etap dev (2026-11-25 (auto), ran on UM760: MEDIASTATION, F7BSI, EliteMini Series; bmad-build-auto, trasa `full`, `Dev 10.13`)

Status: built.

- **Zmiana:** `MoonlightHost.StopSessionWithQuitAsync` czeka na trzy sygnały zamiast na samo wyjście korzenia: wyjście korzenia (etap `quit`, graceful), odpowiedź hosta w logu `quit` (`quit` zabity po pidzie od razu, `moonlightQuitAnswered`) i zniknięcie okna `SDL_app` w dwóch odczytach (`moonlightStreamWindowGone`, po `QuitSettleTimeout` 3 s zabity `quit` i klient, etap `quit`, `graceful: false`). Limit 30 s z `WM_CLOSE` i kill drzewa zostają zabezpieczeniem. Diagnoza na żywo (host `alder`, sonda): klasa `windowGone`.
- **Pliki:** `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` (pętla sygnałów, `KillTreeAndWaitAsync`, seam `quitLogLines`), `MoonlightCli.cs` (`LatestLogFileSince`, `ReadClientLogLinesSince`, `IsQuitAnswered`), `CompositionRoot.cs` (seam), testy `MoonlightHostTests`, `MoonlightCliTests`, `MoonlightQuitLoopTests`, `tools/sdl-app-standin` (tryby `linger`, `wait-quit`), `tools/check-moonlight-host.ps1` (M11, M12, M1 jedna próba, M10 jak M1 plus shell), `tools/probe-moonlight-quit.ps1` (nowy), `deferred-work.md` (DW-307 i DW-309: Update), plan.
- **Przegląd:** 4 soczewki, 29 wierszy; patche: 8 wierszy (fixtures logu, test jednego odczytu z licznikiem, test odpowiedzi w czasie osiadania, `IsAlive`/`TryGetFailureExitCode`, test adaptera logu na plikach, sprzątanie logu stand-ina, opis w deferred-work), odroczone: 1 (AD-10 o trzech sygnałach, do `Open`), reszta odrzucona z powodami w logu. Patche według werdyktu: medium 3, low 5.
- **Follow-up review recommended:** `false`: żaden patch `high`, trzy `medium` (dwa to testy, jeden to pokrycie adaptera), poza łapaniem wyjątków obserwacji `quit` kod produktu się nie zmienił.
- **Weryfikacja (Dev):** `dotnet build` 0/0; `dotnet build tools/sdl-app-standin -c Release` 0 błędów; `dotnet test` 4228 (4227 przeszło, 1 pominięty, 0 niepowodzeń; nowe testy czasowe powtórzone 3 razy bez błędu); `-SelfTest` sondy i `check-moonlight-host.ps1` exit 0 w `powershell` i `pwsh`; `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 w obu powłokach; stand-in `linger` i `wait-quit` sprawdzone ręcznie. Sonda na żywo: exit 0, klasa `windowGone`. Aplikacji ani kontroli na żywo (M1, M10, M11, M12, `check-moonlight-return`, `check-audio-tiles`) ten etap nie uruchamiał: to E2E.
- **Ryzyka resztkowe:** prawdziwy przebieg M1/M10 na końcowym kodzie (E2E); zabicie `quit` 3 s po zniknięciu okna bez odpowiedzi hosta (rzadki przypadek, patrz triage); AD-10 bez opisu trzech sygnałów.

## E2E checks

Maszyna: **UM760** (MEDIASTATION, płyta F7BSI, model EliteMini Series), sprawdzone poleceniem z AGENTS.md 2026-11-25. HEAD: `ec0eea2aa1471af8806f39f35960f4cb8306663f`. Przebieg 05:27–05:36 czasu lokalnego (04:27–04:36 UTC w logach). Sonda hosta `alder:47989` (`TcpClient`, limit 2 s) o 05:27:28: **odpowiada**, druga sonda niepotrzebna.

| Scenariusz | Polecenie / działanie | Wynik | Dowód |
|---|---|---|---|
| Publikacja z HEAD | `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` | pass (exit 0) | `src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\`; wersja HEAD w logu `start` sprawdzana przez kontrolę |
| M1 na prawdziwym kliencie (`alder`, próba 1) | `tools/check-moonlight-host.ps1` | pass | log MediaStation 04:28:12.261 `moonlightQuit {args: [quit, alder]}`, 04:28:13.057 `moonlightStreamWindowGone {afterMs: 802}`, 04:28:13.718 `moonlightQuitAnswered {afterMs: 1452}`, 04:28:16.094 `appStopped {graceful: false, stage: quit}` i `processExited {cause: stop}` (3,83 s po `moonlightQuit`, mniej niż 29,9 s), zero `moonlightQuitTimedOut`, `stopping>notRunning` z `ProcessExited`; nota: `stop signal [answered@1452, windowGone@802]`; Moonlight i okno zniknęły, shell na wierzchu (zrzut `m1-closed.png` obejrzany: ekran główny MediaStation, kafelek Game); log `quit` klienta: `Quit response ... status_code="200" ... <cancel>1</cancel>` |
| M10 (sesja adoptowana, prawdziwy klient) | to samo uruchomienie | pass | 04:28:44.105 `moonlightQuit`, `windowGone` 788 ms, `answered` 1446 ms, `appStopped {graceful: false, stage: quit}` 04:28:47.955, `processExited` 3,85 s po `moonlightQuit`, shell na wierzchu, brak procesu Moonlight; `measurements.jsonl` `m10-stop` z sygnałami |
| M11 stand-in `linger` | to samo uruchomienie | pass | `processExited` 3,3 s po `quit`, stage `quit`, zero pozostałych procesów; `m11-closed.png` |
| M12 stand-in `wait-quit` | to samo uruchomienie | pass | `processExited` 1,2 s po `quit`, stage `quit`; `m12-closed.png` |
| M2–M6, M8, M9, M7 | to samo uruchomienie | pass (exit 0, `problems: []`) | M4 0,1 s `quit`; M5 35,1 s `kill`; M6 30,1 s `close`; M8 adopcja dwa razy; M9 bez adopcji; M7 `quit` żywy po 40 s wobec nieistniejącego hosta (obserwacja, bez werdyktu) |
| Regresja 10.5 | `tools/check-moonlight-return.ps1 -StandIn -Cycles 2` | pass (exit 0) | `OK: 2/2 cycles`; `moonlight-return-20261125-043330` |
| Regresja 10.11 | `tools/check-audio-tiles.ps1` | pass (exit 0) | `VERDICT PASS`; `audio-tiles-20261125-043404` (przebieg na stand-inie; prawdziwego klienta ta kontrola tym razem nie zamykała) |

Dowody M1–M12: `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\moonlight-host-evidence-20261125-042747` (`measurements.jsonl`, zrzuty `m*.png`, logi klienta `m1-client-*`, `m10-client-*`). `settings.json` i `apps.json` bajt w bajt jak przed przebiegiem sprawdza sama kontrola (exit 0, brak problemów).

**Gałęzie na żywo.** Wystąpiły obie ścieżki sygnału u prawdziwego klienta: `windowGone` (ok. 0,8 s) i `answered` (ok. 1,45 s); okno znika przed odpowiedzią hosta, więc kończy stop sygnał `windowGone` po `QuitSettleTimeout` (3 s), a `answered` zabija `quit` w trakcie osiadania. Bez przebiegu na żywo, tylko testy jednostkowe: `processKillTimedOut` po zniknięciu okna, jednoodczytowe zniknięcie okna, `quit` z `startFailed` przy żywym hoście.

**Rejestr.** DW-309: `resolution` z folderem dowodów i `status: done`. DW-307: linia Update z dowodem (shell na wierzchu w M1 i M10), zostaje `open`.

E2E verdict: pass