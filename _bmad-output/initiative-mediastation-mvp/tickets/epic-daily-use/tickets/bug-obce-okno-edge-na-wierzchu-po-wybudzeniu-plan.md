---
title: 'Po wybudzeniu na wierzchu jest obce okno Edge zamiast ekranu głównego'
type: bugfix
ticket: '13'
created: '2026-11-29'
status: ready-for-dev
baseline_revision: '3d73a6f992fa6a4dc7ba4117516e2b2fc2b0163d'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred: []
---

<intent-contract>

## Intent

**Problem:** `Orchestrator.OnSystemResumed` (`Orchestrator.Startup.cs:94-130`) wysyła `ShowShell` tylko wtedy, gdy aplikacja jest w `Foreground` ze znanym `Hwnd`. Po wybudzeniu w trybie `shell` shell nie wraca na wierzch, więc obce okno (Edge „Nowa karta”, bilet 24) zostaje nad ekranem głównym. AD-10 („Wybudzenie z Modern Standby”) mówi: Orchestrator przechodzi na ekran główny.

**Approach:** Decision (2026-11-29 (auto), Plan 14.13): każde wybudzenie bez aplikacji w `Foreground` wysyła jeden `ShowShell`, przed `RenewSession`, bez routingu i bez zmiany stanów. Ścieżka z aplikacją w `Foreground` zostaje bez zmian. Home nad obcym oknem już dziś wysyła `ShowShell`; nowy test pętli przypina całą sekwencję wybudzenie → obce okno → Home.

## Boundaries & Constraints

**Always:** Ścieżka wybudzenia z `Foreground` (web: termin `pause`, `ShowShell`, routing; inne: `MuteProcessTree`, `MinimizeWindow`, `ShowShell`, routing) daje te same komendy co dziś. `RenewSession` dostają te same aplikacje, w kolejności `apps.json`, po `ShowShell`. Nowe `transitionId` i `focusRequest{default}` jak dziś. Spóźnione okno `Starting` dostaje kompensację jak dziś. Otwarta OSK shella zostaje (bez `HideOsk`, `shellOsk` bez zmiany). CRLF w plikach, które go mają.

**Never:** Zmiana AD-8, AD-10, AD-15 ani kontraktów (`Contracts`). Routing (`SetInputRouting`) i `MinimizeWindow` okien `Background` przy wybudzeniu w trybie `shell`. Zmiana ścieżki `Foreground` bez `Hwnd` (bez `ShowShell`, jak dziś). Zmiana `OnHome`, `WindowCommandExecutor`, BrowserHost. Uruchamianie aplikacji, Edge, `tools/check-*` na żywo, testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Nic nie biegnie | wszystkie `NotRunning`; `SystemResumed` | `[ShowShell]`; snapshot z nowym `seq` | — |
| Home przed uśpieniem | `netflix` web i `plex` w `Background` | `[ShowShell, RenewSession(netflix)]`; bez `MinimizeWindow` i routingu | — |
| Start w trakcie | `netflix` w `Starting` | `[ShowShell]`; późny `AppWindowAttached` dostaje kompensację (mute, minimize) bez `ActivateWindow` | timeout `Starting` biegnie dalej |
| `Failed` / `Stopping` | `netflix` w `Failed` albo `Stopping` | `[ShowShell]`, bez `RenewSession`; stan bez zmiany | — |
| OSK shella otwarta | tryb `osk`, nic w `Foreground` | `ShowShell`; bez `HideOsk`; `shellOsk` true | — |
| Czekające opuszczenie | Home z web, `pause` bez odpowiedzi; `SystemResumed` | `CancelTimer`, reszta opuszczenia, potem `ShowShell`, `RenewSession` | późna odpowiedź `StaleAnswer` |
| Z `Foreground` | `netflix` w `Foreground` z `Hwnd` | komendy jak dziś | — |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Orchestrator/Orchestrator.Startup.cs:94-130` -- `OnSystemResumed`: jedyna zmiana kodu. Dodać gałąź „brak `Foreground`” z `commands.Add(new ShowShell(NextCmdId()))` przed pętlą `RenewSession`. Uaktualnić `<summary>` (zdanie „Gdy nic nie jest w `Foreground`, komendy okienkowe i routing nie lecą” jest teraz fałszywe).
- `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs:184-217` -- `OnHome`: wzór (Home w `Starting` i w trybie `shell` wysyła `ShowShell`). Tylko do odczytu.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Foreground.cs` -- `ShowShell` to `WindowCommand`: blokuje ocenę do wyniku, obce okno nie daje przełączenia (`WouldSwitch` = false). Tylko do odczytu.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs:57-86` -- `EndLeavesBeforeDecision`: wybudzenie kończy czekające opuszczenie przed własnymi komendami. Tylko do odczytu.
- `src/MediaStation.App/Platform/Window/WindowCommandExecutor.cs:220-252` -- `ShowShellWindow`: przy shellu już na wierzchu bez odblokowania; log `windowCommand {type: ShowShell, result: completed}`. OSK ma `HWND_TOPMOST`, więc zostaje nad shellem. Tylko do odczytu.
- `tests/MediaStation.Core.Tests/OrchestratorStartupTests.cs:98-269` -- testy, które dziś przypinają brak `ShowShell`: `System_resumed_with_nothing_running_...` (106), `System_resumed_from_home_renews_only_the_web_app` (158), `System_resumed_renews_web_apps_in_apps_json_order_...` (179), `System_resumed_while_app_is_starting_...` (197, numery `cmdId` kompensacji +1), `System_resumed_does_not_renew_web_app_that_is_failed_or_stopping` (263).
- `tests/MediaStation.Core.Tests/OrchestratorLoopTests.cs` -- wzór pętli z logiem: `Settled_foreground_logs_switch_and_failed_transition` (701), `FixedForegroundLookup` (1061), `OrchestratorActionSink` z Home (1832), `TwoApps()` (2055).
- Inne testy z `SystemResumed`, które mogą się zmienić tylko przez nowy `ShowShell` lub przesunięte `cmdId`: `OrchestratorStopTests.cs:184`, `OrchestratorLeaveTests.cs:260` (`AssertTail`) i `:395`, `OrchestratorOskNoFieldTests.cs:259`.

## Tasks & Acceptance

**Execution:**
- [ ] `tests/MediaStation.Core.Tests/OrchestratorLoopTests.cs` -- nowy test `Wake_in_shell_mode_shows_the_shell_and_home_over_a_foreign_window_shows_it_again`: pętla z `RecordingLog`, `FakeTimeProvider` i `FixedForegroundLookup(shell: 0x500)`; start bez żywych aplikacji (`TwoApps()`); `SystemResumed` → `ShowShell` w dispatch, potem `CommandCompleted`; `ForegroundChanged(0x900, 15620)` → log `foregroundChanged owner=foreign`, `TimerElapsed` timera `foreground` → brak `foregroundSwitch`; Home z pilota przez `OrchestratorActionSink` → log `action` (Home) i drugi `ShowShell`; `CommandCompleted`, `ForegroundChanged(0x500, …)` → log `owner=shell`; stany aplikacji bez zmiany, brak `SetInputRouting` po starcie -- test regresji całej sekwencji (kryterium 2 i 3 biletu).
- [ ] `tests/MediaStation.Core.Tests/OrchestratorStartupTests.cs` -- zmienić 5 testów z Code Map na oczekiwany `ShowShell` (nazwa i `<summary>` każdego mówią o `ShowShell`, nowe `cmdId`); dodać `[Theory]` stanów `NotRunning`, `Background`, `Starting`, `Stopping`, `Failed`: dokładnie jeden `ShowShell`, brak `SetInputRouting` i `MinimizeWindow` -- przypina macierz.
- [ ] Dowód „pada przed poprawką”: uruchomić oba pliki testów na bazie, przed zmianą `Orchestrator.Startup.cs`; zapisać polecenie, exit i commit.
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.Startup.cs` -- zmiana z Code Map i `<summary>` -- zachowanie z AD-10.
- [ ] Testy z ostatniego punktu Code Map i każdy inny, który pada tylko przez nowy `ShowShell` lub przesunięte `cmdId` -- poprawić oczekiwania; każda inna porażka to błąd poprawki, nie testu.

**Acceptance Criteria:**
- Given Orchestrator bez aplikacji w `Foreground` (`netflix` w `Background`), when przychodzi `SystemResumed`, then dispatch ma jeden `ShowShell` przed `RenewSession(netflix)` i nie ma `SetInputRouting` ani `MinimizeWindow`.
- Given pętla Orchestratora po wybudzeniu, a na wierzchu obce okno (`foregroundChanged owner=foreign`, ustalone bez `foregroundSwitch`), when użytkownik wciska Home na pilocie, then log ma `action` z Home, dispatch ma `ShowShell`, a po jego wyniku log ma `foregroundChanged owner=shell`.
- Given kod bazy `3d73a6f9`, when biegną nowe i zmienione testy wybudzenia, then padają (brak `ShowShell`); po poprawce przechodzą.
- Given aplikacja w `Foreground` ze znanym `Hwnd`, when przychodzi `SystemResumed`, then komendy są takie jak dziś (`System_resumed_from_foreground_...` bez zmian).

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Decision (2026-11-29 (auto), Plan 14.13): bez routingu, bo tryb jest już `shell`, a nowe `epoch` to zbędny krok InputHub. Bez `MinimizeWindow` okien `Background` (droga Home, DW-41): shell na wierzchu i tak je zakrywa, a bilet prosi tylko o `ShowShell`. `ShowShell` także w `Starting`, `Stopping` i `Failed`, tak jak Home w `Starting`: wybudzenie to decyzja o ekranie głównym (AD-10). `Foreground` bez `Hwnd` zostaje jak dziś: aplikacja zostaje na pierwszym planie, więc `ShowShell` bez routingu dałby niespójny stan.

Decision (2026-11-29 (auto), Plan 14.13): kryteria 1 i 4 biletu (cykle uśpienia na UM760, źródło obcego okna) i kryterium 2 z prawdziwym pilotem są `not-applicable`, powód `live checks off`; idą do odbioru epiki na UM760. Bez wpisu rejestru (wpis 13 to mówi).

## Verification

Plan napisany na UM760 (MEDIASTATION, F7BSI, EliteMini Series).

**Commands:**
- Dowód „pada przed poprawką”: `dotnet test tests/MediaStation.Core.Tests --filter "(FullyQualifiedName~OrchestratorStartupTests|FullyQualifiedName~OrchestratorLoopTests)&Category!=Desktop"` przed zmianą `Orchestrator.Startup.cs` -- expected: exit różny od 0; czerwone tylko testy wybudzenia bez `Foreground` i nowy test pętli.
- `dotnet build` (rozwiązanie) -- expected: exit 0, bez nowych ostrzeżeń.
- `dotnet test --filter "Category!=Desktop"`, raz -- expected: exit 0 (znany flake DW-348 porównać z `master`).

**Live (not-applicable: live checks off):**
- Kilka cykli uśpienia i wybudzenia na UM760 z zapisem procesów Edge; proces i linia poleceń obcego okna (kryterium 1 biletu) -- `not-applicable`, powód `live checks off`.
- Home z prawdziwego pilota nad obcym oknem po wybudzeniu; log `action home`, `windowCommand ShowShell completed`, `foregroundChanged owner=shell` (kryterium 2 biletu) -- `not-applicable`, powód `live checks off`.
- 10 cykli bez reprodukcji i okno Edge otwarte celowo przed uśpieniem (kryterium 4 biletu) -- `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: ready-for-dev. Plan 14.13, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Baza `3d73a6f992fa6a4dc7ba4117516e2b2fc2b0163d`. Halt po planowaniu na polecenie wywołania („Halt after planning.”). Bez zmian kodu.
