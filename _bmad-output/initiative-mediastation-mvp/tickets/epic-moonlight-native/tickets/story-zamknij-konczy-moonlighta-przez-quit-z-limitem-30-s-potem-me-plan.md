---
title: 'Zamknij kończy Moonlighta przez quit z limitem 30 s, potem MediaStation zamyka klienta'
type: 'feature'
ticket: '6'
created: '2026-11-24'
status: 'built'
baseline_revision: '927f972f9b47abf079df09b6aff3d03fce50cf3a'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred:
  - summary: >-
      `quit` jest uruchamiany z `ProcessStartInfo.WindowStyle = Hidden`, ale przy `UseShellExecute = false` .NET nie przekazuje go do `CreateProcess`, więc okno Qt może mignąć albo zasłonić shell.
    evidence: |-
      Edge Case Hunter, `MoonlightHost.StartQuit`: WindowStyle działa w .NET tylko z `UseShellExecute = true`, a ten tryb nie pozwala usunąć `MEDIASTATION_*` ze środowiska dziecka. Plan (Design Notes) zakłada, że rozstrzygną M1 (shell na wierzchu 2 s po Zamknij) i M7 (okna drzewa po 3 s); widoczne okno to nowy wpis DW (od DW-307), bez zmiany w tym tickecie. Zapisane jako DW-307 po E2E 10.6 (M7: okno `Qt6120QWindowIcon` widoczne po 3 s).
    location: >-
      src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs (StartQuit)
    severity: medium (unverified)
---

Maszyna planu: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), sprawdzone poleceniem z AGENTS.md 2026-11-24. `settings.json` na tej maszynie: `stoppingTimeout` 45, `startingTimeout` 30.

<intent-contract>

## Intent

**Problem:** „Zamknij” kafelka `moonlight` wysyła dziś tylko `WM_CLOSE` do okna strumienia i zabija drzewo po 5 s, więc sesja gry na hoście zostaje otwarta (AD-10 wymaga `quit`). Plakietka „Zamykanie” ma znikać razem z `ProcessExited`, a nie wisieć do `stoppingTimeout` (DW-266).

**Approach:** `StopApp` żywej sesji z dołączonym oknem uruchamia `<klient> quit <host>` i czeka do 30 s (stała hosta) na wyjście korzenia strumienia. Wyjście kończy stop bez `WM_CLOSE` i kill, a po limicie działa dotychczasowe zamknięcie (`WM_CLOSE`, 5 s, kill drzewa). Proces `quit`, który sam się nie kończy (spike S11), host zabija przed `ProcessExited`. Nieudany `quit` daje jeden `warn` bez treści i nie skraca czekania. Stand-in `tools/sdl-app-standin` dostaje tryby, a `tools/check-moonlight-host.ps1` dostaje scenariusze M4–M7, czyli E2E bez żywego hosta.

## Boundaries & Constraints

**Always:**
- `unmute` drzewa wychodzi z Orchestratora przed `StopApp` (AD-5). Kod już to robi (`Orchestrator.Stop.cs` `OnStop`), a ticket dokłada test dla kafelka `moonlight`. Orchestrator się nie zmienia.
- Limit `quit` to stała `MoonlightHost` (30 s), a nie ustawienie, jak 3 s `prepareClose` w AD-14. Najgorszy budżet stopu (30 + 5 + 5 s) ma być krótszy od domyślnego `stoppingTimeout` (45 s), czego pilnuje test.
- `quit` używa tego samego pliku klienta co start sesji (zapamiętanego w sesji), hosta z wpisu, katalogu roboczego i usuwania `MEDIASTATION_*` z `MoonlightCli.BuildLaunch`/`Apply`, z `ProcessStartInfo.WindowStyle = Hidden`.
- Proces `quit` jest zabity (`KillTree`) przed wysłaniem `ProcessExited`, bo późny `quit` przerwałby nową sesję po restarcie. `ProcessExited` wychodzi zaraz po wyjściu korzenia, bez czekania na resztę limitu.
- Reguły 10.3 bez zmian: DW-58 (`ProcessExited` najwyżej raz, `exitAlreadyReported`), brak wyjątku przez port, host nie wynosi okien (AD-15), `Task.Run`.
- Wpisy logu bez treści: bez stdout klienta i bez komunikatu wyjątku w `warn`. Kod i komentarze po angielsku.

**Never:**
- Nie zmieniać Orchestratora, `Messages.cs`, `AppCommands.cs`, `IAppHostPort`, `NativeAppHost` ani ścieżki zamknięcia poprzedniej sesji w `StartCoreAsync` (ponowny start tej samej aplikacji zostaje przy `WM_CLOSE` i kill, bez `quit`).
- Nie dodawać ustawienia limitu ani nie zmieniać walidacji `stoppingTimeout`.
- Nie robić adopcji (10.7), Home (10.5) ani stanu `Failed` (10.4). Kontrole nie używają `taskkill` i nie zamykają cudzych procesów.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Quit działa | `StopApp`, sesja z oknem; korzeń wychodzi po 2 s | `moonlightQuit {appId, cmdId, host, args:[quit,host], pid}` (info), bez `WM_CLOSE` i kill, kill drzewa `quit`, `appStopped {graceful:true, stage:quit}`, `processExited {cause:stop}`, `ProcessExited` po 2 s, potem `CommandCompleted` | — |
| Klient ignoruje quit | korzeń żyje 30 s | `moonlightQuitTimedOut {appId, cmdId, timeoutSeconds:30}` (info), `WM_CLOSE`, do 5 s, `KillTree`; `stage: close` albo `kill`, `graceful` jak dziś | `processKillTimedOut` jak dziś |
| Quit z błędem | proces `quit` kończy się kodem ≠ 0 / `Process.Start` rzuca / zwraca `null` | jeden `warn` `moonlightQuitFailed {appId, cmdId, reason: exitCode (+exitCode) / startFailed}`, czekanie do 30 s trwa dalej, potem jak wyżej | stop się kończy |
| Quit z kodem 0 albo nadal żyje | proces `quit` kończy się z 0 albo żyje do końca | bez `warn`; żywy proces zabity przed `ProcessExited` | — |
| Bez okna / bez sesji | sesja bez `Hwnd` (stop w czekaniu na okno) albo brak sesji | bez `quit`, zachowanie z 10.3/10.4 (testy bez zmian) | — |
| Korzeń już nie żyje | `HasExited` przy `StopApp` | bez `quit`, `stage: quit`, `graceful:true` | — |
| Wyjście w trakcie | watcher wyciszony od `Stopping` | jeden `ProcessExited`, przed `CommandCompleted` (DW-58) | — |

</intent-contract>

## Code Map

- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` -- `StopCoreAsync` (198-251) woła `StopSessionAsync` (519-578: `WM_CLOSE`/`CloseMainWindow`, `GracefulCloseTimeout` 5 s, `KillTree`, `KillExitTimeout` 5 s, `processKillTimedOut`). Nowa metoda stopu z `quit` jest tylko dla `StopCoreAsync`. `StartCoreAsync:319-322` (poprzednia sesja) zostaje przy `StopSessionAsync`. `Session` (614-629) dostaje plik klienta i host z `StartCoreAsync:287,296`. `_startProcess` to ten sam seam dla `quit`. `IBrowserProcess.ExitCode` istnieje (`Hosts/Browser/BrowserHost.cs:20`). Stałe w 37-39.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` -- `BuildArguments`/`BuildLaunch`/`Apply` (149-195). Dodać `BuildQuitArguments(host)` = `["quit", host]` i wariant launchu dla `quit`, bez kopii reguł środowiska.
- `src/MediaStation.App/CompositionRoot.cs:471-500` -- `CreateMoonlightHost`, bez zmian (seam już jest).
- `src/MediaStation.Core/Orchestrator/Orchestrator.Stop.cs:21-82` -- `UnmuteProcessTree` przed `StopApp`. `Orchestrator.Failures.cs:36-57` -- `ProcessExited` w `Stopping` → `OnStopped` → `NotRunning` i anulowanie timera. Tylko do odczytu.
- `src/MediaStation.Core/Config/Settings.cs:17` -- `StoppingTimeout = 45` (dla testu budżetu).
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` -- `Rig` (681+: `StartProcess`, `Prepare`, `StartAttached`, `IgnoreClose`, `PostedCloses`, `AdvanceUntil`, `Settled`), `FakeProcess` (943+, `ExitCode` daje dziś zawsze 0). Testy stopu 390-600: `Stop_posts_wm_close_...` i `Stop_kills_the_tree_when_the_window_ignores_wm_close_...` zmienią przebieg (najpierw `quit` i 30 s).
- `tests/MediaStation.Core.Tests/MoonlightFailedStartLoopTests.cs` -- wzór testu hosta z prawdziwym Orchestratorem (`Rig.Forward`). `OrchestratorMoonlightReturnTests.cs`, `OrchestratorStopTests.cs:40-160` -- wzór testów kolejności `UnmuteProcessTree` przed `StopApp`.
- `tools/sdl-app-standin/Program.cs` -- okno `SDL_app`, zdarzenia w `standin-events.jsonl` (`start`, `key`, `activate`, `close`), `WM_CLOSE` niszczy okno. Dziś `quit <host>` otworzyłby drugie okno.
- `tools/check-moonlight-host.ps1` -- M1 (żywy host, Zamknij: `Get-CloseProblems` 133-145, czeka 40 s na `notRunning`: 587), M2 i M3 (10.4), `Write-Apps`, `Write-SettingsWithClient` (442), `Close-LeftoverMoonlight`, `Get-MoonlightCount`, `Wait-State`, `Send-MenuKey`, `-SelfTest` (233+). Budowa stand-ina jest w `tools/check-moonlight-return.ps1:697-707` i zostaje wzorem.
- `tools/check-moonlight-return.ps1` -- `-StandIn` zamyka stand-in sam, bez Zamknij, więc go nie zmieniamy. Uruchomienie regresji w E2E i tak jest potrzebne, bo stand-in się zmienia.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` -- `BuildQuitArguments(host)` i launch `quit` (ten sam exe, katalog roboczy, `EnvironmentToRemove`) -- jedno źródło reguł dziecka.
- [x] `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` -- stałe `QuitTimeout` 30 s i `internal static TimeSpan StopBudget` (quit + grace + kill). `Session` zapamiętuje exe i host. Stop według macierzy: `quit` tylko przy żywym korzeniu z `Hwnd != 0`, czekanie na korzeń na `TimeProvider`, stan `quit` (kod wyjścia, błąd startu) zbierany najpóźniej na końcu czekania, jeden `moonlightQuitFailed`, `moonlightQuitTimedOut`, potem zamknięcie z `StopSessionAsync` bez powtórnego oznaczania. `KillTree` procesu `quit`, jeśli żyje, przed `ProcessExited`. `appStopped` dostaje `stage`. Komentarz klasy opisuje Stop z `quit` (AD-10, DW-266).
- [x] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` -- rig: start z `ArgumentList[0] == "quit"` daje osobny `FakeProcess` `quit` (tryby: kończy korzeń po N s, kod wyjścia N, rzuca, `null`, żyje), `FakeProcess.ExitCode` ustawialny. Testy: argumenty, exe, katalog, `WindowStyle.Hidden` i `removedEnvironment` w `quit`; wyjście przed limitem bez `PostedCloses` i kill, z `ProcessExited` po 2 s czasu fake; po 30 s `WM_CLOSE`, a po kolejnych 5 s kill; `exitCode` 3 / rzucający start / `null` dają jeden `warn` bez pola z tekstem i nie skracają czekania; kod 0 bez `warn`; `quit` zabity przed `ProcessExited`; brak `quit` bez sesji, w czekaniu na okno i przy ponownym starcie; `StopBudget < TimeSpan.FromSeconds(new Settings().StoppingTimeout)`. Istniejące testy stopu przepisane na nowy przebieg (macierz).
- [x] `tests/MediaStation.Core.Tests/MoonlightFailedStartLoopTests.cs` albo nowy `MoonlightQuitLoopTests.cs` -- host i prawdziwy Orchestrator: Zamknij z `Background` → `UnmuteProcessTree` przed `StopApp`; `quit` kończy korzeń po 2 s → snapshot `NotRunning` po 2 s czasu fake, bez `TimerElapsed`; klient ignoruje `quit` i `WM_CLOSE` → `NotRunning` po ok. 35 s, przed 45 s.
- [x] `tools/sdl-app-standin/Program.cs` -- tryb ze zmiennej `SDL_APP_STANDIN_MODE`, bo argumenty składa produkt (decyzja (auto) niżej). `quit <host>` loguje `quit {pid, args}` i nie otwiera okna. Bez trybu ustawia nazwane zdarzenie `Local\MediaStation.SdlAppStandIn.Quit` i żyje do zabicia, jak Moonlight. `quit-fails`: kończy się kodem 3 bez sygnału. Instancja `stream` zeruje zdarzenie na starcie i czeka na nie w tle. Po sygnale loguje `quitReceived {ignored}` i niszczy okno, a w trybie `ignore-close` ignoruje sygnał i `WM_CLOSE` (`close {ignored:true}`). Komentarz pliku i csproj opisują tryby.
- [x] `tools/check-moonlight-host.ps1` -- M1: AC 1 (czekanie na `notRunning` 45 s). Nowe M4–M6 na stand-inie (budowa jak w `check-moonlight-return.ps1`, `moonlightExe` przez `Write-SettingsWithClient`, host `mediastation-standin.invalid`, zmienna trybu ustawiana i zdejmowana w `finally`): AC 2–5. M7: AC 6. Could-not-run, gdy działa `sdl-app-standin`. Sprzątanie tylko pidów z `appLaunch` i `moonlightQuit`. Przypadki `-SelfTest` dla nowych funkcji werdyktu. Nagłówek opisuje scenariusze.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- linia `Update (2026-11-24 (auto), [ticket 10.6], ran on UM760 ...)` w DW-266: część „Zamykanie” zrobiona w 10.6, z dowodem z E2E. Status zamyka Sofia.

**Acceptance Criteria:**
- Given żywa sesja z hostem osiągalnym (M1) po Home, when kontrola wybiera Zamknij w AppMenu, then log ma `moonlightQuit` i `processExited {cause:stop}` w odstępie < 30 s, `appStopped {stage:quit}`, `audioRuleApplied {rootPid, muted:false}` przed `processExited` i `stopping>notRunning` z przyczyną `ProcessExited`. Shell zostaje na pierwszym planie 2 s po Zamknij, nie ma procesu `Moonlight`, a tryb monitora się nie zmienia. Przebieg z `stage: close` (okno „Połączenie przerwane”, spike S11) kontrola zapisuje z logiem klienta i zrzutem i powtarza raz. Dwa takie przebiegi to porażka.
- Given stand-in bez trybu (M4), when Zamknij po Home, then `moonlightQuit` → `processExited` < 10 s, `stage: quit`, stand-in ma `quit` i `quitReceived {ignored:false}` bez `close`, a `muted:false` jest przed `processExited`. Nie ma `warn`, nie zostaje proces `sdl-app-standin` (także `quit`), a `stopping>notRunning` jest najwyżej 1 s po `processExited`.
- Given stand-in `ignore-close` (M5), when Zamknij, then `processExited` przychodzi 30–37 s po `moonlightQuit` (limit 30 s, 5 s na `WM_CLOSE`, kill), z `moonlightQuitTimedOut` x1, `stage: kill` i `close {ignored:true}` w stand-inie. Nie ma `warn`, kafelek jest w `notRunning` najwyżej 1 s po `processExited`, a żaden stand-in nie zostaje.
- Given stand-in `quit-fails` (M6), when Zamknij, then jedynym `warn` przebiegu jest `moonlightQuitFailed {reason: exitCode, exitCode: 3}` bez innych pól z tekstem. `processExited` przychodzi 30–32 s po `moonlightQuit` ze `stage: close`, a potem jest `notRunning`.
- Given trzy scenariusze M4–M6, when każdy się kończy, then `settings.json` i `apps.json` są takie jak przed przebiegiem, a zrzut `m4-closed.png` pokazuje kafelek bez plakietki „Zamykanie”.
- Given prawdziwy `Moonlight.exe` (M7), when kontrola uruchamia sama `quit mediastation-no-such-host.invalid` (ukryte okno, limit 40 s), then zapisuje kod wyjścia i czas albo „żyje po 40 s” oraz widoczne okna jego drzewa (klasa, bez tytułów) po 3 s, a na koniec nie zostaje proces z tym pidem. To obserwacja, a jej wynik bramkuje tylko sprzątanie.

## Implementation Notes

Maszyna: **UM760** (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), sesja Dev 2026-11-24.

- `MoonlightCli`: `BuildQuitArguments(host)` i `BuildQuitLaunch(exe, host, names)` (ten sam katalog roboczy i `EnvironmentToRemove` co start). `MoonlightHost`: `QuitTimeout` 30 s, `StopBudget` (30 + 5 + 5), `Session.Exe`/`Host`, `StopSessionWithQuitAsync` dla `StopCoreAsync`, a `StopSessionAsync` (bez `quit`) dla poprzedniej sesji w `StartCoreAsync`. `CloseAndKillAsync` to dawny `StopSessionAsync` zwracający `stage` (`close`/`kill`/`none`).
- `quit` startuje tylko przy żywym korzeniu z `Hwnd != 0`. Błąd `quit` (kod ≠ 0, wyjątek startu, `null`) jest czytany na końcu czekania (`ReportQuitFailure`), przed zabiciem procesu `quit` (kill zmienia kod wyjścia), jeden `warn` `moonlightQuitFailed` z samymi polami `appId`, `cmdId`, `reason` (+`exitCode`). `moonlightQuit` dostaje też `workingDirectory` i `removedEnvironment` jak `appLaunch` (test środowiska dziecka bez nowego pola produktu).
- `WindowStyle.Hidden` ustawione jak w planie. Uwaga na E2E/M7: przy `UseShellExecute = false` .NET nie przekazuje `WindowStyle` do `CreateProcess` (działa tylko `CreateNoWindow`, a ten dotyczy aplikacji konsolowych), więc ustawienie może nie ukryć okna Qt. Rozstrzyga M1 (shell na wierzchu po Zamknij) i M7 (okna drzewa); widoczne okno to nowy wpis DW (wolne od DW-307), bez zmiany w tym tickecie.
- Testy: `Rig` rozróżnia start `quit` po `ArgumentList[0]` i tworzy osobny `FakeProcess` (`QuitRootExitsAfter`, `QuitExitCode`, `QuitThrows`, `QuitReturnsNull`, `QuitIgnoresKill`), korzeń kończy się timerem `FakeTimeProvider`; `FakeProcess.ExitCodeValue` i `ExitWithoutNotice` (korzeń „już nie żyje” przy Stopie, zanim zareaguje watcher). Domyślnie `quit` działa od razu, więc stare testy stopu przeszły na nowy przebieg; przepisane: `Stop_posts_wm_close_...`, `Stop_kills_the_tree_...`, `A_root_that_survives_the_kill_...`, `A_stop_whose_graceful_wait_...`, `A_window_that_cannot_be_closed_...`. Nowy `MoonlightQuitLoopTests` (prawdziwy Orchestrator): `unmute` przed `quit`, `NotRunning` po 2 s i po 35 s (przed 45 s), bez `TimerElapsed`.
- Stand-in: tryby przez `SDL_APP_STANDIN_MODE` (`ignore-close`, `quit-fails`), `quit <host>` bez okna, nazwane zdarzenie `Local\MediaStation.SdlAppStandIn.Quit`; sprawdzone ręcznie poza produktem (stream + quit: `quitReceived {ignored:false}`, okno kończy się bez `close`, `quit` żyje do zabicia; `quit-fails` kończy kodem 3).
- `tools/check-moonlight-host.ps1`: M1 z werdyktem `quit` (pętla do 2 prób dla `stage: close`), nowe M4–M6 na stand-inie, M7 obserwacja prawdziwego `quit`, skrót SHA-256 `settings.json` i `apps.json` przed i po. `-SelfTest` ma nowe przypadki dla każdej funkcji werdyktu. Nie uruchamiałem żywych M1/M4–M7: to etap E2E.
- DW-266: linia Update w `deferred-work.md` (część „Zamykanie” w kodzie; dowód z żywego przebiegu dopisze E2E w `## E2E checks`).

## Plan Change Log

## Review Triage Log

### 2026-11-24 — Review pass
- verdicts: 24 findings — high 0, medium 1, low 20, false 3, maybe-false 0 (the intent lens's 4 divergences are rows too)
- findings:
  - `[low]` `[reject]` Blind: `stage: quit` on a root that already exited, though no `quit` ran — the I/O matrix row "Korzeń już nie żyje" prescribes exactly `stage: quit`, `graceful: true`.
  - `[low]` `[reject]` Blind: a failed `quit` still waits the full 30 s — Design Notes and the matrix decide this (the client may end by itself); a test pins it.
  - `[low]` `[reject]` Blind: `StartQuit` swallows exceptions, only `startFailed` is logged — the plan demands a warn without exception text; a type name would add a field for an unlikely diagnosis.
  - `[low]` `[reject]` Blind: `StopBudget` is not enforced at runtime for a shorter `stoppingTimeout` — Never (no new validation of `stoppingTimeout`), recorded in the Design Notes.
  - `[low]` `[reject]` Blind: restart and windowless stops skip `quit` — Never (the previous-session path stays `WM_CLOSE` and kill) and the matrix row "Bez okna".
  - `[low]` `[patch]` Blind: the doc comment of `ExitCodeValue` sat on `_silentExit` in `FakeProcess` — moved to the property.
  - `[low]` `[patch]` Blind: the stand-in csproj comment said M4-M7, M7 runs the real client — now M4-M6.
  - `[low]` `[patch]` Blind: the help text claims M4's screenshot shows the tile without the badge while nothing asserts it — reworded as evidence for the eye (the verdict is the log).
  - `[false]` `[reject]` Blind: no way to skip the new phases, and M7 runs without a client — the script exits 2 before M1 when the client file is missing, so M7 always has one; a skip switch adds a code path nobody asked for.
  - `[low]` `[patch]` Blind: the summary record had `m1 =$(if` without a space — fixed. The second part (an exception in M4-M7 skips the summary) is false: the scenario and M7 functions catch.
  - `[low]` `[reject]` Blind: absence assertions depend on short real sleeps — the same pattern as the existing host tests (`Settled`), and the fake clock is stopped there.
  - `[low]` `[reject]` Blind: no test of a second `StopApp` or a `StartApp` during the `quit` wait — the Orchestrator never sends either for the same app while `Stopping` (a restart starts after the stop result); a shorter `stoppingTimeout` than the 40 s budget is a Never.
  - `[false]` `[reject]` Blind: the `deferred-work` line reads as done while live proof is pending — it says the live evidence goes to the plan's `## E2E checks`.
  - `[medium]` `[defer]` Edge: `WindowStyle = Hidden` is ignored by .NET with `UseShellExecute = false` — real, but unverified live and the plan decides it with M1/M7; deferred with that severity, unverified.
  - `[false]` `[reject]` Edge: `WaitForExitAsync` throwing `InvalidOperationException` skips the 30 s wait — a root that cannot be observed cannot be waited on; the close path (and its kill) is the only action left, as in the pre-existing grace wait.
  - `[low]` `[reject]` Edge: an exception after `_startProcess` succeeded (the log call) would leave `quit` untracked — the log call does not throw in practice and the fix adds a tracking variable and a second path.
  - `[low]` `[reject]` Edge: the session leaves `_sessions` before the up-to-35 s wait, so a `StartApp` of the same app would not see it — same reasoning as the Blind row on overlap; the removal is the pre-existing design of 10.3.
  - `[low]` `[patch]` Edge: M7 may record a null `ExitCode` (Start-Process -PassThru quirk) — `$null = $started.Handle` right after the start.
  - `[low]` `[reject]` Edge: the script exits 2 without `-MoonlightHost` or a client before M4-M6 — the preconditions are the documented ones of the whole script, and the E2E machine has both.
  - `[low]` `[reject]` Edge: a stop with `Hwnd == 0` or a dead root gets no `quit` or `stage: quit` — the same matrix rows as above.
  - `[low]` `[reject]` Intent: the 30 s limit can read as the whole stop (30 s) or as the wait before the close — the plan's AC fix 30–37 s for `ignore-close` (limit + `WM_CLOSE` + kill), which the diff implements.
  - `[low]` `[reject]` Intent: M4–M6 check the host against a stand-in written in the same change — `verify` itself allows a stand-in for the client that ignores `quit`; the real `quit` of a live session is M1 and the user's UM760 acceptance.
  - `[low]` `[reject]` Intent: `quit` is gated on an attached window, so a stop during `Starting` does not reach the host session — the matrix row "Bez okna / bez sesji" and the Never list.
  - `[low]` `[reject]` Intent: the live evidence is not in this diff — the E2E stage supplies it (this build runs no E2E, by its brief).
- Verification-gap lens: no findings.

### 2026-11-24 — Review pass 2 (Dev #2, po E2E podejście 1; przyrostowy diff od d629c32)
- zakres: poprawka kontroli po porażce M4 (`tools/check-moonlight-host.ps1`: `Stop-MediaStation` po M3, strażnik w `Start-MediaStation`) i wpis DW-307. Produkt bez zmian od `d333efc`, więc soczewki uruchomione tylko dwie (Blind, Edge Case) na samym przyrostowym diffie, bo pełny diff przeszedł 4 soczewki w pass 1; Verification-gap i Intent nie uruchamiane (bez zmiany testów ani intencji).
- verdicts: 8 findings — high 0, medium 0, low 3, false 0, maybe-false 0; 5 odrzuconych jako zaprojektowane lub poza zakresem (nie `false`, bo fakt prawdziwy, ale bez szkody)
- findings:
  - `[low]` `[patch]` Blind: DW-307 opiera się na M7, który uruchamia klienta przez `Start-Process -WindowStyle Hidden`, nie ścieżką produktu — wpis przepisany: M7 obserwuje klienta, wniosek o `StartQuit` oznaczony jako wnioskowanie, ścieżka produktu do sprawdzenia w odbiorze.
  - `[low]` `[patch]` Edge: DW-307 pisze „małej poprawki w produkcie nie ma”, a sam proponuje małą zmianę (`ShowShell` po `quit`, `SW_HIDE` drzewa) — zdanie usunięte, propozycja nazwana „mała zmiana w hoście”.
  - `[low]` `[patch]` Blind, Edge: strażnik w `Start-MediaStation` rzuca bez pid — komunikat nazywa teraz pidy.
  - `[low]` `[reject]` Blind, Edge: strażnik dopasowuje `Get-Process -Name 'MediaStation'`, nie ścieżkę ani pid poprzedniej instancji — kontrola już na starcie kończy się exit 2, gdy działa jakikolwiek `MediaStation` (linia 869), a blokada pojedynczej instancji jest maszynowa, więc obca instancja jest właśnie tym, czego strażnik ma pilnować.
  - `[low]` `[reject]` Edge: po timeoucie strażnika kolejne fazy abortują łańcuchem — pierwszy `throw` jest pierwszym problemem w wyniku, a zabijanie obcego procesu łamie zasadę kontroli (nie zamykać cudzych procesów).
  - `[low]` `[reject]` Blind: 15 s to „magiczna liczba” — taka sama skala jak inne `Wait-For` skryptu (10–45 s), zamknięcie okna po `CloseMainWindow` trwa do 8 s.
  - `[low]` `[reject]` Blind: błędy z zamykania M3 nie są sprawdzane — `Get-HostLogProblems` i `Get-UnexpectedLogProblems` przed stopem objęły całe zamknięcie z `Failed`; zamknięcie aplikacji nie jest przedmiotem M3.
  - `[low]` `[reject]` Blind: brak asercji regresyjnej, że M4 dostał nowy pid — strażnik rzuca głośno, gdy poprzednia instancja żyje, a przebieg M4 sam jest asercją (trzy przebiegi 18:02, 18:05, 18:13 przeszły).

## Design Notes

- **Czekanie pełne 30 s mimo błędu `quit` (2026-11-24 (auto)).** Opis ticketu mówi „po limicie klient i tak jest zamykany”, więc błąd `quit` limitu nie skraca. Klient może jeszcze wyjść sam, a odpowiedź hosta mogła dojść przed błędem.
- **`quit` tylko dla dołączonej sesji (auto).** Stop w czekaniu na okno, ponowny start i brak sesji zostają przy ścieżkach z 10.3 i 10.4, więc Zamknij z `Failed` dalej trwa kilka sekund.
- **`graceful` znaczy to co dziś (korzeń wyszedł bez kill)**, a nowe pole `stage` (`quit` | `close` | `kill`) mówi, który krok zamknął klienta. Dzięki temu `Get-CloseProblems` z M1 dalej działa.
- **Tryb stand-ina przez zmienną środowiska (auto).** Produkt składa argumenty (`stream …`, `quit <host>`), więc przełącznik w linii poleceń nie dojdzie do stand-ina. Zmienna przechodzi przez MediaStation, bo produkt usuwa tylko `MEDIASTATION_*`.
- **`WindowStyle.Hidden` dla `quit` (auto).** Moonlight to aplikacja GUI uruchamiana z procesu na pierwszym planie, więc jej okno mogłoby zasłonić shell. Czy Qt honoruje `SW_HIDE`, nie wiadomo: rozstrzygną M1 (shell na wierzchu) i M7 (okna drzewa). Widoczne okno to nowy wpis DW (wolne od DW-307), bez zmiany w tym tickecie.
- Budżet: 30 + 5 + 5 = 40 s przy `stoppingTimeout` 45 s (domyślnie i na UM760). Krótszy `stoppingTimeout` z configu da `TimerElapsed` → `Failed` przy kliencie, który ignoruje `quit`, i to zostaje bez walidacji (Never).

## Verification

**Commands:**
- `dotnet build` -- expected: 0 błędów, 0 ostrzeżeń.
- `dotnet build tools/sdl-app-standin/sdl-app-standin.csproj -c Release` -- expected: 0 błędów (stand-in nie jest w `MediaStation.slnx`).
- `dotnet test` -- expected: wszystkie przechodzą. Gdy pada tylko `ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order`, powtórzyć go 3 razy i zapisać „intermittent, DW-301”; nie blokuje. Każdy inny padający test blokuje (nazwa i 3 powtórzenia).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, `tools/check-run-entries.ps1`, potem `pwsh -NoProfile -File` z tymi samymi dwoma -- expected: każdy exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-host.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-moonlight-host.ps1 -SelfTest` -- expected: exit 0.

**E2E (fp-e2e stage):**
- Sonda `alder:47989` (`Test-NetConnection alder -Port 47989`) na starcie E2E i ok. 10 min później, z godzinami obu prób w planie. Gdy obie padną, M1 jest not applicable z tym powodem, a żywe `quit` z prawdziwą sesją idzie do odbioru epiki na UM760.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-host.ps1` -- expected: exit 0 z dowodami AC 1–6 (M1 not applicable bez hosta; M2 i M3 jako regresja 10.4). Exit 2 to could-not-run, nie porażka.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-return.ps1 -StandIn -Cycles 2` -- expected: exit 0 (regresja 10.5 po zmianie stand-ina). Z `-MoonlightHost alder`, gdy sonda przeszła.
- Bez przebiegu na żywo: rzucający i `null` start `quit`, `processKillTimedOut` i wyjście korzenia w trakcie stopu. Te gałęzie mają testy jednostkowe, a E2E zapisuje to wprost.

## Verification results (Dev, UM760, 2026-11-24)

- `dotnet build`: 0 błędów, 0 ostrzeżeń. `dotnet build tools/sdl-app-standin/sdl-app-standin.csproj -c Release`: 0 błędów.
- `dotnet test`: 4080/4080, także po poprawkach z review; `ForegroundTextSinkNotepadTests...` nie padł (DW-301 nie wystąpił).
- `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1`: exit 0 w Windows PowerShell 5.1 i w pwsh 7. `tools/check-moonlight-host.ps1 -SelfTest`: exit 0 w obu.
- Poza produktem sprawdzony ręcznie stand-in (stream + `quit`, `quit-fails`): zdarzenia i kod wyjścia zgodnie z planem.
- Audyt macierzy I/O: wiersze 1–7 mają testy w `MoonlightHostTests` (`Stop_runs_quit_...`, `A_client_that_ends_after_two_seconds_...`, `A_client_that_ignores_quit_...` x2, `A_failed_quit_...`, `A_quit_that_ended_with_zero_or_is_still_alive_...`, `Stop_during_the_window_wait_...`, `Stop_without_a_session_...`, `A_second_start_closes_...`, `A_root_that_already_exited_at_stop_...`, `A_process_exiting_during_stop_...`), a `unmute` przed `quit` i `NotRunning` bez `TimerElapsed` w `MoonlightQuitLoopTests`; wszystkie biegły i przeszły.
- E2E (fp-e2e): nie uruchamiane w tym etapie.

## Auto Run Result

Status: ready-for-dev (halt after planning). Etap planu bmad-build-auto (route `full`, pinned; risk `medium` jak w tickecie), ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-24. Plan przeszedł bramkę Ready for Development; implementacja, testy i E2E należą do następnych etapów.

### Dev + review (bmad-build-auto, full, thorough), 2026-11-24, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)

Status: built. Etap E2E (fp-e2e) i oznaczenie ticketu jako done należą do następnych etapów.

**Zmiana.** `MoonlightHost.StopCoreAsync` dla żywej sesji z oknem uruchamia `<klient> quit <host>` (ten sam plik, katalog roboczy i środowisko co start, `WindowStyle.Hidden`), czeka do 30 s (`QuitTimeout`) na wyjście korzenia i kończy stop bez `WM_CLOSE` i kill; po limicie loguje `moonlightQuitTimedOut` i wykonuje dotychczasowe zamknięcie (`WM_CLOSE` 5 s, kill drzewa). Proces `quit` jest zabijany przed `ProcessExited`; nieudany `quit` daje jeden `warn` `moonlightQuitFailed {appId, cmdId, reason[, exitCode]}` i nie skraca czekania. `appStopped` ma pole `stage` (`quit` | `close` | `kill` | `none`). `StopBudget` = 40 s < `stoppingTimeout` 45 s (test). Plakietka „Zamykanie” znika razem z `ProcessExited` (DW-266, część zamykania).

**Pliki.**
- `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs`: `BuildQuitArguments`, `BuildQuitLaunch`.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs`: stop z `quit`, `Session.Exe`/`Host`, `StopBudget`, `stage`.
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs`: rig z procesem `quit`, nowe i przepisane testy stopu; `MoonlightQuitLoopTests.cs`: host + prawdziwy Orchestrator (unmute przed `quit`, `NotRunning` po 2 s i po 35 s).
- `tools/sdl-app-standin/Program.cs` (+ csproj): tryby `ignore-close` i `quit-fails`, `quit <host>` bez okna, sygnał przez nazwane zdarzenie.
- `tools/check-moonlight-host.ps1`: M1 z werdyktem `quit` (do 2 prób dla `stage: close`), M4–M6 na stand-inie, M7 obserwacja prawdziwego `quit`, kontrola SHA-256 `settings.json` i `apps.json`, nowe przypadki `-SelfTest`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: linia Update w DW-266.

**Review (4 soczewki, uruchomione równolegle w jednej turze).** 24 wiersze w `## Review Triage Log`: patch 5 (wszystkie `low`: komentarz `FakeProcess`, komentarz csproj stand-ina, opis zrzutu M4, spacja w rekordzie podsumowania, `$null = $started.Handle` w M7), defer 1 (`WindowStyle.Hidden` bez efektu przy `UseShellExecute = false`, `medium (unverified)`, rozstrzygną M1 i M7), reject 18 (zaprojektowane w macierzy albo w Never, albo za małe na dodatkową ścieżkę). Verification-gap: bez uwag. Odrzucone z powodu: patrz tabela.

**Follow-up review recommended: false.** Poprawione wiersze to wyłącznie `low` (0 `high`, 0 `medium`).

**Weryfikacja.** `dotnet build` 0/0; stand-in build 0 błędów; `dotnet test` 4080/4080 (przed i po poprawkach z review); `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 w PowerShell 5.1 i 7; `check-moonlight-host.ps1 -SelfTest` exit 0 w obu. Stand-in sprawdzony ręcznie poza produktem. Nie uruchamiano M1/M4–M7 ani żadnej kontroli na żywo (to etap E2E).

**Ryzyka resztkowe.** (1) `WindowStyle.Hidden` może nie ukryć okna Qt (defer wyżej): E2E M1 patrzy na pierwszy plan 2 s po Zamknij, M7 na okna drzewa. (2) Prawdziwy `quit` z żywą sesją nie był jeszcze uruchomiony (host `alder` do sprawdzenia sondą w E2E); stand-in zna tylko zachowanie z planu, nie klienta Moonlight. (3) `stoppingTimeout` krótszy niż 40 s da `TimerElapsed` → `Failed` przy kliencie ignorującym `quit` (Never: bez walidacji).

### Dev #2 po E2E podejście 1 (bmad-build-auto, full), 2026-11-24, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)

Status: built. E2E (fp-e2e) rusza ponownie po tej sesji; ticket nie jest oznaczony jako done.

**Przyczyna porażki M4 (E2E podejście 1).** Błąd kontroli, nie produktu. Przed 10.6 M3 było ostatnią fazą i jego MediaStation zatrzymywał blok `finally`; M4 dodane w 10.6 startuje nową instancję zaraz po M3 (1,2 s po Zamknij), a poprzednia jeszcze trzymała blokadę pojedynczej instancji, więc nowa kończyła się `instanceRejected` (exit 3), a kontrola miała `No snapshotPublished within 30s`. Poprawka w `tools/check-moonlight-host.ps1`: (1) `Stop-MediaStation` + `$app = $null` na końcu M3, jak po M2; (2) `Start-MediaStation` czeka do 15 s, aż nie będzie procesu `MediaStation`, a gdy jest, rzuca z pidem zamiast milcząco zacząć od odrzuconej instancji (powtarzalny strażnik, na wypadek innej fazy bez stopu).

**Dowód po poprawce (UM760, host `alder:47989` nie odpowiada: `TcpTestSucceeded=False` o 19:02 czasu lokalnego, więc M1 not applicable).** `tools/check-moonlight-host.ps1` trzy razy exit 0 (18:02, 18:05, 18:13 UTC): M4 `quit to processExited 0.1 s, stage [quit], left []` w trzech z trzech (AC 2); M5 35 s / 35,1 s / 35 s, `stage [kill]` (AC 3); M6 30 s, `stage [close]` (AC 4); sprawdzenie skrótów `settings.json` i `apps.json` (AC 5) bez problemu w trzech przebiegach; M7 `alive after 40 s`, okno `Qt6120QWindowIcon visible=True` po 3 s, na koniec brak procesu (AC 6). Foldery dowodów: `moonlight-host-evidence-20261124-180218`, `-180533`, `-181308`. Merge checks: `dotnet build` 0/0, `dotnet test` 4080/4080 (DW-301 nie wystąpił), `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 w PowerShell 5.1 i pwsh 7, `check-moonlight-host.ps1 -SelfTest` exit 0 w obu.

**M7: okno klienta.** Okno Qt jest widoczne mimo ukrycia przy starcie. Małej poprawki w ramach tego ticketu nie ma (decyzja (auto), 2026-11-24): zapisane jako DW-307 (`deferred-work.md`), do oceny w odbiorze epiki z prawdziwym hostem (shell na wierzchu po Zamknij).

**Review pass 2.** 8 wierszy: patch 3 (wszystkie `low`: dwa przeredagowania DW-307, pid w komunikacie strażnika), reject 5. Follow-up review recommended: false (0 `high`, 0 `medium`).

**Pliki.** `tools/check-moonlight-host.ps1` (stop po M3, strażnik), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-307), ten plan.

## E2E checks

Maszyna: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), 2026-11-24. HEAD `d333efc9ea17efef9977ccd468563407529fdbce`. Publish `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`: exit 0; log `start` ma `version 1.0.0+d333efc9ea17efef9977ccd468563407529fdbce`. Przebiegi 18:50–19:00 (czas lokalny).

Sonda hosta `Test-NetConnection alder -Port 47989`: 18:50:18 `TcpTestSucceeded=False` (ping False); 18:59:07 `TcpTestSucceeded=False`. Obie padły, więc M1 not applicable; żywe `quit` z prawdziwą sesją Moonlighta idzie do odbioru epiki na UM760 (gałąź „quit działa na żywo, `stage: quit`" i „okno Połączenie przerwane" nie wystąpiły na żywo).

| Scenariusz | Polecenie / akcja | Wynik | Dowód |
|---|---|---|---|
| M1 (AC 1): Zamknij żywej sesji z `quit` | `tools/check-moonlight-host.ps1` | not-applicable | host `alder:47989` nie odpowiada (dwie sondy wyżej); kontrola: „M1 not applicable: the host alder:47989 does not answer" |
| M2, M3 (regresja 10.4): Zamknij z `Failed` | ten sam przebieg, dwa razy | pass | M2 `moonlightStartFailed windowTimeout`, M3 `moonlightExe` brak; `m2-failed.png`, `m3-failed.png`, `processExited {cause:stop}` → `stopping>notRunning ProcessExited` w ciągu 10 ms; w folderze `moonlight-host-evidence-20261124-175109` i `-175450` |
| M4 (AC 2): stand-in bez trybu | ten sam przebieg | **fail** | patrz niżej, dwa przebiegi |
| M5 (AC 3): stand-in `ignore-close` | ten sam przebieg | pass | `quit to processExited 35.1 s` (przebieg 1) i `35 s` (przebieg 2), `stage [kill]`, `left []`; `m5-closed.png` |
| M6 (AC 4): stand-in `quit-fails` | ten sam przebieg | pass | `quit to processExited 30 s`, `stage [close]`, `left []`, w obu przebiegach; `m6-closed.png`; `standin-events.jsonl`: `quit`, `close {ignored:false}` |
| M7 (AC 6): prawdziwy `Moonlight.exe quit <host nieistniejący>` | ten sam przebieg | pass (obserwacja) | `alive after 40 s`, drzewo `[9868]` / `[8104]`, okna po 3 s: `Qt6120QWindowIcon visible=True`, reszta niewidoczna; na koniec brak procesu (`left`) |
| Regresja 10.5, stand-in zmieniony | `tools/check-moonlight-return.ps1 -StandIn -Cycles 2` | pass | exit 0, 2/2 cykle, `warnOrError=0`; `moonlight-return-20261124-175829` |
| AC 5: `settings.json` / `apps.json` bez zmian po M4–M6 | skrót SHA-256 w kontroli | could-not-run | M4 przerwane, kontrola nie doszła do podsumowania M4; M5/M6 nie zgłosiły różnicy |
| Bez przebiegu na żywo | rzucający i `null` start `quit`, `processKillTimedOut`, wyjście korzenia w trakcie stopu | not-applicable | gałęzie mają testy jednostkowe (`MoonlightHostTests`, 4080/4080 u Dev); nie wystąpiły na żywo |

Obserwacja M7: okno klasy `Qt6120QWindowIcon` jest widoczne po 3 s, więc `WindowStyle.Hidden` przy `UseShellExecute = false` nie ukrywa okna Qt klienta (zgodnie z odroczonym ryzykiem). Prawdziwy `quit` bez osiągalnego hosta żyje po 40 s i jest sprzątany przez kontrolę. Nie nowy wpis DW w tym etapie: decyzję podejmuje Ticket lead (numery od DW-307).

### Porażka: M4 (AC 2)

- Oczekiwane: stand-in bez trybu, Zamknij po Home → `moonlightQuit` → `processExited` < 10 s, `stage: quit`, `quitReceived {ignored:false}`, `muted:false` przed `processExited`.
- Zaobserwowane (dwa przebiegi, 17:52:23 i 17:56:04 UTC; wynik kontroli `M4 aborted: No snapshotPublished within 30s.`, exit 1): kontrola nie doszła do Zamknij. Log `mediastation-2026-11-24.jsonl`, nowa instancja MediaStation startuje 1,2 s po Zamknij z M3 i się odrzuca: `{"msg":"start","data":{"pid":3920...}}` → `{"level":"warn","msg":"instanceRejected","data":{"mode":"run"}}` → `{"msg":"stop","data":{"exitCode":3}}` (17:51:53 i 17:55:33). M5 i M6 w tych samych przebiegach przeszły, więc host i stand-in działają.
- Przypuszczalna przyczyna (zgadywanie): w skrypcie `tools/check-moonlight-host.ps1` M4 startuje MediaStation (`Start-MediaStation`, ok. linii 1055–1075) zanim poprzednia instancja z M3 zwolniła blokadę pojedynczej instancji, albo M3 jej nie zamknęło przed M4. To błąd kontroli, nie produktu; AC 2 nie ma więc dowodu. Wynik powtarzalny (2 z 2), nie przypadkowy.

E2E verdict: fail

### Attempt 2

Maszyna: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), 2026-11-24, przebiegi 19:17–19:28 (czas lokalny). HEAD `b8c12e436df1667d61d3c10a3995cef792a07fb6` (po poprawce kontroli z Dev #2). Publish `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`: exit 0. Przy starcie nie działał żaden proces `MediaStation`, `Moonlight` ani `sdl-app-standin`.

Sonda hosta `Test-NetConnection alder -Port 47989`: 19:17:26 `TcpTestSucceeded=False` (ping False); 19:27:38 `TcpTestSucceeded=False` (ping False). Obie padły, więc M1 not applicable; żywe `quit` z prawdziwą sesją idzie do odbioru epiki na UM760. Gałęzie „quit działa na żywo, `stage: quit`" i „okno Połączenie przerwane" nie wystąpiły na żywo.

| Scenariusz | Polecenie / akcja | Wynik | Dowód |
|---|---|---|---|
| M1 (AC 1): Zamknij żywej sesji z `quit` | `tools/check-moonlight-host.ps1` | not-applicable | „M1 not applicable: the host alder:47989 does not answer"; dwie sondy wyżej |
| M2, M3 (regresja 10.4) | ten sam przebieg | pass | M2 `moonlightStartFailed windowTimeout`, M3 brak `moonlightExe`; Zamknij z `Failed` w kilka sekund; `m2-failed.png`, `m3-failed.png` |
| M4 (AC 2): stand-in bez trybu | ten sam przebieg (exit 0, 19:18:11–19:21:21) | pass | `M4: quit to processExited 0.1 s, stage [quit], left []`; wcześniej padało na `instanceRejected`, teraz M4 startuje po `Stop-MediaStation` z M3 |
| M5 (AC 3): `ignore-close` | ten sam przebieg | pass | `quit to processExited 35 s, stage [kill], left []`; `m5-closed.png` |
| M6 (AC 4): `quit-fails` | ten sam przebieg | pass | `quit to processExited 30 s, stage [close], left []`; `m6-closed.png` |
| AC 5: `settings.json` i `apps.json` bez zmian po M4–M6 | skrót SHA-256 w kontroli | pass | podsumowanie kontroli `problems: []`; zrzut `m4-closed.png` obejrzany: kafelek „Moonlight host check" w zakładce Game, bez plakietki „Zamykanie" |
| M7 (AC 6): prawdziwy `Moonlight.exe quit <host nieistniejący>` | ten sam przebieg | pass (obserwacja) | `alive after 40 s`, drzewo `[17488]`, po 3 s okno `Qt6120QWindowIcon visible=True`, reszta niewidoczna; na koniec brak procesu |
| Regresja 10.5 po zmianie stand-ina | `tools/check-moonlight-return.ps1 -StandIn -Cycles 2` | pass | exit 0, 2/2 cykle, `warnOrError=0`; `moonlight-return-20261124-182131` |
| Bez przebiegu na żywo | rzucający i `null` start `quit`, `processKillTimedOut`, wyjście korzenia w trakcie stopu | not-applicable | gałęzie mają testy jednostkowe (4080/4080 u Dev) |

Folder dowodów: `%LOCALAPPDATA%\MediaStation\logs\moonlight-host-evidence-20261124-181811` (`measurements.jsonl`, `m2`–`m6` PNG, `standin\standin-events.jsonl`). Po przebiegach nie został żaden proces `MediaStation`, `Moonlight` ani `sdl-app-standin`. Obserwacja M7 (widoczne okno Qt) jest już zapisana jako DW-307.

E2E verdict: pass
