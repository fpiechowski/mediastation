---
title: 'Start i zatrzymanie klienta Moonlight kończą się w czasie i prawdziwym wpisem'
type: bugfix
ticket: '5'
created: '2026-12-26'
status: ready-for-dev
baseline_revision: ''
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-mediastation-mvp/deferred-work.md
  - src/MediaStation.App/Hosts/ProcessAppHost.cs
  - src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs
  - tests/MediaStation.Core.Tests/adr-test-waits-hang-guard-or-fake-time.md
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** E03-REQ-22, INV-5, INV-7, INV-8

**Problem:** Host Moonlight ma osiem małych wad w starcie i zatrzymaniu (DW-304, DW-305, DW-320, DW-385, DW-387, DW-389, DW-391, DW-607). Start i stop mogą przegrać z terminem Orchestratora, fakt okna może przyjść po końcu procesu, a wpis `appStopped` może podać `quit`, którego nie było.

**Approach:** Host zgłasza przyczynę nieudanego startu przed czytaniem logu klienta, a czekanie w Stop mieści w `stoppingTimeout`. Fakt okna i stan sesji zmieniają się w jednej sekcji pod `_gate`. Host zwalnia pomocnicze obiekty procesu.

## Boundaries & Constraints

**Always:**
- INV-5, INV-7, INV-8. Każdy `stoppingTimeout` 1–600 i każdy `startingTimeout`, który walidacja przyjmuje dziś, zostaje przyjęty.
- Przy domyślnych czasach (`startingTimeout` 30, `stoppingTimeout` 45) limity się nie zmieniają: okno 20 s, `quit` 30 s, cisza po zniknięciu okna 3 s, `WM_CLOSE` 5 s, czekanie po zabiciu 5 s.
- Jeden proces daje najwyżej jeden `ProcessExited`, a `ProcessExited` stopu stoi przed jego `CommandCompleted` (DW-58).
- Nieudany start daje jeden `warn` z pętli (`commandFailed`); wpis hosta `moonlightStartFailed` zostaje na `info`.
- Klucz klienta, adresy i nazwy komputerów nie trafiają do nowych pól logu ani do nowych fixture'ów. Nowe pole ma tylko liczbę.
- Pod `_gate` host nie czyta procesu, okien ani plików. Pod nim wolno: zmienić stan, zapisać wpis i wywołać `_post`, który tylko wkłada fakt do kolejki.
- `hitl` zostaje `false`. Testy .NET idą tylko z filtrem `Category!=Desktop`.

**Never:**
- Zmiana w `src/MediaStation.App/Hosts/Browser/`, `src/MediaStation.Core/`, `web/`, `apps.json`, `input.json`, `settings.json` i w walidacji konfiguracji.
- Zapis w danych Moonlight.
- Zmiana tego, co Stop mówi o procesie, którego Windows nie pozwala zabić (DW-608, DW-609, backlog).
- Tabela końca sesji, „Rozłącz” i `gameResult` (3.6, 3.7), jeden klient Moonlight dla dwóch hostów (3.6, 3.8), kafelki komputerów (3.2).
- Zwalnianie procesu żywej sesji: używa go obserwator wyjścia.
- W `CompositionRoot` nic poza dwoma argumentami z listy zadań (3.2 zmienia ten plik równolegle).
- Live checki, sondy, start aplikacji i Moonlight, konto Netflix.

## I/O & Edge-Case Matrix

„Zapas” to różnica między terminem Orchestratora a końcem czekania hosta.

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E03-REQ-22 (DW-304) | Najkrótszy termin | `startingTimeout` 1 albo 2, brak okna strumienia | `starting>failed` z przyczyną `CommandFailed` przed terminem; jeden `warn commandFailed {windowNotFound}` | Bez `TimerElapsed` |
| E03-REQ-22 (DW-305) | Wolny log klienta | Czytanie logu trwa 3 s, `startingTimeout` 1, 2 albo 10 | Jak wyżej; `moonlightStartFailed` przychodzi później, z pełną diagnostyką | Wyjątek z logu: `moonlightDiagnosticsFailed`, bez drugiego `CommandFailed` |
| E03-REQ-22 (DW-305) | Pomiar | Wolny log 3 s | `diagnosticsMs` co najmniej 3000 | — |
| E03-REQ-22 (DW-305) | Start bez diagnostyki | `clientNotFound`, `unknownApp`, `processStartFailed`, `stoppedDuringStart` | `diagnosticsMs: 0` | — |
| E03-REQ-22 (DW-320) | Stop po znalezieniu okna, start procesu | Stop kończy się, zanim host zgłosi okno | Brak `AppWindowAttached`; `CommandFailed` startu, powód `stoppedDuringStart`; proces zabity | Jeden `ProcessExited` |
| E03-REQ-22 (DW-320) | Stop w czasie sondy | Stop kończy się w czasie szukania okna własnej sesji | Brak faktu okna po `ProcessExited` | — |
| E03-REQ-22 (DW-607) | Koniec procesu w czasie sondy | Obserwator zgłosił wyjście, zanim sonda użyła okna | Brak `AppWindowAttached` po `ProcessExited` | — |
| E03-REQ-22 (DW-607) | Koniec procesu w starcie z adopcją | To samo w `StartApp` przejętej sesji | Brak faktu okna martwego procesu; start uruchamia nowy proces | — |
| E03-REQ-22 (DW-385) | Krótki termin, uparty klient | `stoppingTimeout` 1, 5, 10 albo 40; klient ignoruje `quit` i `WM_CLOSE` | `stopping>notRunning` z przyczyną `ProcessExited` przed terminem | Drzewo zabite |
| E03-REQ-22 (DW-385) | Krótki termin, proces przeżywa zabicie | `stoppingTimeout` 10, korzeń nie kończy się | `ProcessExited` przed terminem | Jeden `warn processKillTimedOut` z użytym limitem |
| E03-REQ-22, INV-7 (DW-385) | Domyślny termin | `stoppingTimeout` 45, uparty klient | Zabicie po 35 s, jak dziś | — |
| E03-REQ-22 (DW-387) | Wyjątek zabicia drzewa | `KillTree` rzuca `AggregateException` | Stop kończy się `ProcessExited` i `CommandCompleted` | Bez `CommandFailed` |
| E03-REQ-22 (DW-389) | Martwy korzeń przy Stop | `HasExited` prawda, obserwator jeszcze milczy | `appStopped {graceful: true, stage: "none"}`; brak `quit` i `WM_CLOSE` | — |
| E03-REQ-22 (DW-391) | Proces `quit` | Koniec Stop, także gdy `quit` przeżył zabicie | Obiekt `quit` zwolniony raz; obiekt korzenia nie | — |
| E03-REQ-22 (DW-391) | Odrzucony kandydat | Aplikacja dostała sesję w czasie szukania albo kandydat już się skończył | Obiekt kandydata zwolniony raz | — |

</intent-contract>

## Code Map

Numery linii są z bazy `5dafeba8`.

**App, do zmiany** (`src/MediaStation.App/`)
- `Hosts/HostTimes.cs:19` -- `HostWindow.Timeout(int)`: `clamp(s − 2, 1, 20)`. Używają go oba hosty; `MoonlightCli.WindowTimeout` (`Moonlight/MoonlightCli.cs:52`) tylko go woła i powtarza opis.
- `Hosts/ProcessAppHost.cs` -- `_gate` (:41); `Stop` (:119) i `StopCoreAsync` (:680); `MarkStopping` (:229); `RegisterForStartAsync` (:242); `CloseAndKillAsync` (:288); `ReportStarted` (:324, bez zamka); `TryAdopt` (:340, rejestracja i fakt w dwóch sekcjach); `OpenCandidate` (:450); `PostWindow` (:474, dziś zamek na sesji); `WatchExit` (:515, wzór jednej sekcji); `TryReportWindowChange` (:589, wzór sprawdzenia); `ProbeOwnSession` (:635) i `ReportAdoptedSession` (:659, oba bez zamka).
- `Hosts/Moonlight/MoonlightHost.cs` -- stałe limitów (:56–68); `StopSessionAsync` (:288); gałąź nieudanego startu (:412–426); `TimeoutDiagnostics` (:466); `StopSessionWithQuitAsync` (:506, martwy korzeń :514, `finally` :582); `KillTreeAndWaitAsync` (:773); `FailWith` (:776).
- `Hosts/Native/NativeAppHost.cs` -- konstruktor (:59), `StopSessionAsync` (:116), `RegisterForStartAsync` (:188), gałąź nieudanego startu (:247–259).
- `Hosts/ProcessTreeStop.cs:63` -- `KillTreeAndWaitAsync`, wywołanie `KillTree` bez osłony.
- `Hosts/HostProcess.cs`, `Hosts/SystemHostProcess.cs:87` -- `IHostProcess` i `KillTree`; `CloseMainWindow` ma taki sam `catch`.
- `Hosts/HostSession.cs` -- opis `Elevated` mówi o zamku sesji.
- `CompositionRoot.cs:722`, `:743` -- argument `windowTimeout` obu hostów.

**App i Core, tylko do odczytu**
- `Core/Orchestrator/Orchestrator.Attach.cs:24` -- `AppWindowAttached` w `NotRunning` to adopcja. Dlatego spóźniony fakt ożywia kafelek.
- `Core/Orchestrator/Orchestrator.Stop.cs:86` -- termin `Stopping` rusza w tym samym kroku co `StopApp`.
- `Hosts/Browser/BrowserHost.Launch.cs:127`, `BrowserHost.Stop.cs:134` -- wołają `KillTree`, więc poprawka w `SystemHostProcess` obejmuje je bez zmiany pliku.
- `tools/check-moonlight-host.ps1` -- M2 czeka na `moonlightStartFailed`, potem na `failed`; M3 (`clientNotFound`) czeka tylko na `failed`. Obie kolejności po zmianie są dobre, a skrypt zostaje bez zmian.

**Testy** (`tests/MediaStation.Core.Tests/`)
- `MoonlightHostTests.Rig` (:2374): `ClientLog`, `StartDelay` (wzór wolnego szwu, który przesuwa `Time`), `FakeWindows.OnNextEnumeration` (:3018), `BlockFirstProcessListing`. Wzór wyścigu: `App_mode_observer_drops_a_change_when_the_client_exits_during_the_read` (:450).
- `NativeAppHostTests.Rig` (:1423): `ReadElevated` to szew między znalezieniem okna a faktem. `FakeWindows` nie ma `OnNextEnumeration`.
- `HostSessionRaceTests.World` -- wspólna powierzchnia hostów `native` i `moonlight`. Test źródłowy zamyka tam listę wpisów `warn`; nie dodawaj nowego.
- `MoonlightFailedStartLoopTests`, `MoonlightQuitLoopTests`, `NativeAppLoopTests` -- prawdziwa pętla i termin Orchestratora na sztucznym zegarze.
- `TestWait.AdvanceUntilLimit` -- zatrzymuje zegar przed terminem. Użyj go w każdym teście terminu.
- `CompositionRootStartupOrderTests.cs:141`, `:229` -- sprawdza argumenty na tekście źródła; `NativeExe.Find, ProcessElevation.Read);` musi dalej kończyć konstruktor.
- `IHostProcess` mają cztery zaślepki: `MoonlightHostTests`, `NativeAppHostTests`, `ProcessTreeStopTests`, `BrowserHostTests.Support.cs`. Konstruktor `NativeAppHost` woła też `tests/MediaStation.App.Tests/NativeAdoptionProcessTests.cs:157`.

## Tasks & Acceptance

**Execution:** (kolejność jest ważna)

Krok 1, szwy bez zmiany zachowania:
- [ ] `src/MediaStation.App/Hosts/HostProcess.cs`, `SystemHostProcess.cs` -- `IHostProcess : IDisposable`; `Dispose` zwalnia `Process`, a proces działa dalej; po nim właściwości i `KillTree` nie rzucają -- DW-391.
- [ ] `src/MediaStation.App/Hosts/ProcessAppHost.cs`, `Moonlight/MoonlightHost.cs`, `Native/NativeAppHost.cs` -- dodaj parametr konstruktora `TimeSpan stoppingTimeout` zaraz po `windowTimeout`, z tą samą kontrolą `> 0`; jeszcze go nie używaj -- host zna swój termin.
- [ ] `src/MediaStation.App/CompositionRoot.cs` -- w obu hostach podaj `TimeSpan.FromSeconds(config.Settings.StoppingTimeout)` zaraz po limicie okna -- to jedyne źródło wartości.
- [ ] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs`, `NativeAppHostTests.cs`, `ProcessTreeStopTests.cs`, `BrowserHostTests.Support.cs`, `tests/MediaStation.App.Tests/NativeAdoptionProcessTests.cs` -- zaślepki dostają `Dispose` (z licznikiem `DisposeCalls` w dwóch pierwszych) i `KillThrows` (wyjątek z `KillTree`); `Rig` dostaje `stoppingTimeout` (domyślnie 45 s), a rig Moonlight `ClientLogDelay` (przesuwa `Time` w szwie logu); `FakeWindows` hosta `native` dostaje `OnNextEnumeration` -- szwy z biletu.

Krok 2, testy czerwone:
- [ ] Pliki testów z tabeli w Design Notes -- dodaj testy z tabeli; dostosuj cztery dotychczasowe miejsca opisane pod tabelą -- wiersze macierzy.
- [ ] Ten plan, `## Verification` -- uruchom nowe testy na kodzie z kroku 1; zapisz nazwę i komunikat asercji każdego czerwonego testu -- wymaga tego `Verify` biletu.

Krok 3, poprawki:
- [ ] `src/MediaStation.App/Hosts/HostTimes.cs`, `Moonlight/MoonlightCli.cs` -- `HostWindow.Timeout`: dla 1 i 2 s połowa terminu, dla reszty `min(s − 2, 20)`; dodaj czyste funkcje budżetu stopu (Design Notes, „Budżet stopu”); popraw opisy -- DW-304, DW-385.
- [ ] `src/MediaStation.App/Hosts/ProcessAppHost.cs`, `HostSession.cs` -- jedna sekcja faktu okna, oznaczenie sesji w sekcji jej usunięcia, budżet w `CloseAndKillAsync` i `RegisterForStartAsync`, zwalnianie kandydata (Design Notes) -- DW-320, DW-385, DW-391, DW-607.
- [ ] `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` -- kolejność nieudanego startu, `diagnosticsMs`, limity `quit` z budżetu, etap `none`, zwolnienie `quit` w `finally`; popraw opis klasy i `StopBudget` -- DW-304, DW-305, DW-385, DW-389, DW-391.
- [ ] `src/MediaStation.App/Hosts/Native/NativeAppHost.cs` -- użyj nowych metod bazy w Stop i w starcie -- ten sam kontrakt w obu hostach.
- [ ] `src/MediaStation.App/Hosts/SystemHostProcess.cs`, `ProcessTreeStop.cs` -- `AggregateException` nie wychodzi z `SystemHostProcess.KillTree`, a `KillTreeAndWaitAsync` po wyjątku z `KillTree` (`AggregateException`, `InvalidOperationException`, `Win32Exception`) dalej czeka na korzeń; bez nowego wpisu w logu -- DW-387.

Krok 4, dokumenty:
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- osiem wpisów: `status: done <data>` i `resolution` z commitem i nazwami testów; DW-607 ma też właściciela `ticket 3.5`; w DW-304 zapisz, że wariant żywy M2 nie biegł (`live checks off`) -- wzór: DW-604.

**Acceptance Criteria:**
- **E03-REQ-22-A (DW-304, DW-305):** IF okno strumienia nie powstanie, THEN MoonlightHost shall wysłać `CommandFailed{windowNotFound}` przed terminem `Starting`, także gdy czytanie logu klienta trwa dłużej niż zapas.
- **E03-REQ-22-B (DW-305):** Wpis `moonlightStartFailed` shall mieć pole `diagnosticsMs`.
- **E03-REQ-22-C (DW-320):** IF Stop przyjdzie między znalezieniem okna a zgłoszeniem, THEN host shall nie wysłać `AppWindowAttached` tej sesji.
- **E03-REQ-22-D (DW-607):** IF proces skończył się przed zgłoszeniem okna z sondy albo ze startu z adopcją, THEN host shall nie wysłać `AppWindowAttached` po `ProcessExited`.
- **E03-REQ-22-E (DW-385):** WHEN `stoppingTimeout` jest krótszy niż budżet zamknięcia, host shall wysłać `ProcessExited` przed terminem `Stopping`.
- **E03-REQ-22-F, INV-7 (DW-385):** MediaStation shall przyjmować każdy `stoppingTimeout` od 1 do 600.
- **E03-REQ-22-G (DW-387):** IF zabicie drzewa rzuci `AggregateException`, THEN host shall wysłać `ProcessExited`, a potem `CommandCompleted`.
- **E03-REQ-22-H (DW-389):** IF proces klienta nie żyje w chwili Stop, THEN `appStopped` shall mieć `stage: "none"`.
- **E03-REQ-22-I (DW-391):** WHEN Stop się kończy, MoonlightHost shall mieć zwolniony obiekt procesu `quit`.
- **E03-REQ-22-J (DW-391):** WHEN host odrzuci otwartego kandydata adopcji, host shall zwolnić jego obiekt procesu.
- **INV-8:** WHILE czasy są domyślne, host shall zachować dotychczasowe limity startu i stopu.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Każda decyzja niżej jest `(auto)`, 2026-12-26.

**Nieudany start (DW-304, DW-305).** Kolejność dla `windowTimeout` i `exitedBeforeWindow`:
1. Odczytaj drzewo procesów i listę okien. Zabicie drzewa usuwa okna, więc ten odczyt idzie pierwszy. To te same dwa odczyty, które host robi co 100 ms w czekaniu na okno.
2. Zabij drzewo i wyślij `CommandFailed`. Jak dziś host nie czeka tu na koniec procesu.
3. Odczytaj log klienta (skan `%TEMP%` i plik) i zapisz `moonlightStartFailed`.

Wolna praca z plikami nie opóźnia już przyczyny, więc nie potrzebuje limitu ani timera. Limit czasu odrzucony: gubi diagnostykę i wymaga porzuconego zadania. `CommandFailed` przed zabiciem odrzucony: szybkie „Uruchom ponownie” spotkałoby żywego klienta. Pozostałe powody zachowują kolejność wpis, potem fakt.

`diagnosticsMs` to suma czasu kroków odczytu 1 i 3 na `_time`, bez zabicia drzewa. Bez diagnostyki ma wartość 0. Wyjątek po kroku 2 nie może dać drugiego `CommandFailed`.

**Jedna sekcja (DW-320, DW-607).** Jest jedna metoda, która wysyła fakt okna. Host czyta `elevated` przed zamkiem. Potem pod `_gate`:

```csharp
if (session.Stopping || session.ExitReported || !IsCurrent(appId, session)) return false;
session.Hwnd = window.Hwnd;      // LogAttached tam, gdzie jest dziś
_post(new AppWindowAttached(...));
completed?.Invoke();             // CommandCompleted startu
return true;
```

- Używają jej: start (`TryReportStarted`, dziś `ReportStarted`), sonda, start przejętej sesji i `TryReportWindowChange`.
- `TryAdopt` rejestruje sesję, zapisuje wpis i wysyła fakty w tej samej sekcji. Między rejestracją a faktem nie ma już miejsca na Stop.
- Zamek na sesji znika, bo `Elevated` zmienia się tylko pod `_gate`. Reguła „tylko z `false` na `true`, jeden wpis `programElevated`” zostaje.
- `StopCoreAsync` ustawia `Stopping` i `StopRequested` w sekcji, która usuwa sesję, jak robi to `RegisterForStartAsync`. `MarkStopping` jest wtedy zbędne.
- Gdy `TryReportStarted` zwróci `false`, start idzie w dotychczasową gałąź nieudanego startu z powodem `stoppedDuringStart`.
- Granica bez zmian: Stop w czasie szukania procesu do przejęcia nie przerywa startu. Start uruchamia wtedy nowy proces i zgłasza jego okno, więc Orchestrator o nim wie.

**Budżet stopu (DW-385).** `Stop` zapisuje chwilę przyjścia, jak `Start`. `pozostało = stoppingTimeout − min(2 s, stoppingTimeout / 2) − czas od przyjścia`. Limit etapu to `pełny × min(1, pozostało / budżet)`, nie mniej niż 0, gdzie budżet to suma etapów od tej chwili:

| Kiedy host liczy | Budżet | Limity |
| --- | --- | --- |
| Przed `quit` | 40 s | `quit` 30 s, cisza po zniknięciu okna 3 s |
| Przed `WM_CLOSE` | 10 s | `WM_CLOSE` 5 s, czekanie po zabiciu 5 s |
| Zabicie po zniknięciu okna | 5 s | czekanie po zabiciu 5 s |

Przykłady: 45 daje pełne limity, 10 daje `quit` 6 s. Host liczy limity na nowo przed każdym etapem, więc spóźniony etap skraca następny. `moonlightQuitTimedOut` i `processKillTimedOut` podają użyty limit w `timeoutSeconds`. Obejmuje to też `native` i tryb aplikacji (budżet 10 s), bo `CloseAndKillAsync` jest w bazie. `RegisterForStartAsync` zamyka poprzednią sesję w czasie, który zostaje z limitu okna, bo ten stop należy do terminu `Starting`.

**Etap (DW-389).** Martwy korzeń daje `{graceful: true, stage: "none"}`: nikt go nie zabił i nikt nie wysłał `quit`. `StopOutcome` zna już `none`; popraw jego opis. Zmiana jest tylko w ścieżce strumienia.

**Zwalnianie (DW-391).** `quit` host zwalnia w `finally`, po `ReportQuitFailure` i `KillQuit`. Kandydata zwalnia w `OpenCandidate`, gdy proces już się skończył albo odczyt rzucił, i w `TryAdopt`, gdy aplikacja ma już sesję.

**Testy z kroku 2:**

| Test | Plik | Czerwony na kodzie z kroku 1 |
| --- | --- | --- |
| `A_slow_client_log_does_not_hide_the_cause_of_a_failed_start` (1, 2, 10) | `MoonlightFailedStartLoopTests` | tak: przyczyna `TimerElapsed` |
| `The_start_failure_entry_says_how_long_the_diagnostics_took` | `MoonlightHostTests` | tak: brak pola |
| `A_start_failure_without_diagnostics_reports_zero` (4 powody) | `MoonlightHostTests` | tak: brak pola |
| `A_client_log_that_throws_after_the_failure_posts_no_second_failure` | `MoonlightHostTests` | nie, straż |
| `A_stop_between_the_window_and_its_report_leaves_no_window_fact` (szew `ReadElevated`) | `NativeAppHostTests` | tak |
| `A_stop_during_a_probe_leaves_no_window_fact_after_the_exit` (oba hosty) | `HostSessionRaceTests` | tak |
| `An_exit_during_a_probe_leaves_no_window_fact_after_the_exit` (oba hosty) | `HostSessionRaceTests` | tak |
| `An_exit_during_a_start_that_adopts_starts_a_new_process` (oba hosty) | `HostSessionRaceTests` | tak |
| `A_short_stopping_timeout_ends_the_stop_with_the_exit_before_the_deadline` (1, 5, 10, 40) | `MoonlightQuitLoopTests` | tak |
| To samo dla `native` (1, 5) i trybu aplikacji (5) | `NativeAppLoopTests`, `MoonlightHostTests` | tak |
| `A_root_that_survives_the_kill_still_ends_a_short_stop_in_time` | `MoonlightHostTests` | tak |
| Tabela funkcji budżetu: 1, 2, 10, 40, 42, 45, 600 i pozostały czas poniżej 0 | nowe testy obok `MoonlightCliTests` | nowa funkcja, bez czerwonego biegu |
| `A_kill_that_throws_still_ends_the_stop_with_the_exit` (oba hosty) | `HostSessionRaceTests` | tak: `CommandFailed` |
| `A_tree_kill_that_throws_still_waits_for_the_root` | `ProcessTreeStopTests` | tak |
| `The_quit_process_is_released_when_the_stop_ends` (także `QuitIgnoresKill`) | `MoonlightHostTests` | tak: `DisposeCalls` 0 |
| `A_rejected_adoption_candidate_is_released` (sesja już jest; kandydat skończony) | `MoonlightHostTests` | tak: `DisposeCalls` 0 |
| `A_released_process_keeps_running_and_its_wrapper_does_not_throw` (prawdziwy `cmd.exe`, wzór `A_process_opened_by_its_pid_gives_its_exit_code`) | `NativeAppHostTests` | nie, straż |

Prawdziwego `AggregateException` z Windows test nie wywoła bez procesu z wyższymi prawami. Wydziel w `SystemHostProcess` wspólną osłonę dla `CloseMainWindow` i `KillTree` i sprawdź ją operacją, która rzuca.

**Dotychczasowe testy, które się zmieniają:**
- `A_root_that_already_exited_at_stop_…_at_the_quit_stage` (:1341): oczekuje `none`; zmień nazwę na `…_and_the_stop_has_no_stage`.
- `The_window_timeout_ends_before_the_starting_deadline_…` (`MoonlightCliTests.cs:478`): dla 1 oczekuje 0,5 s; dodaj wiersz 2 → 1 s.
- Testy, które po `CommandFailed` czytają `moonlightStartFailed` (`MoonlightHostTests`, `MoonlightFailedStartLoopTests`): najpierw czekają na ten wpis, bo teraz przychodzi po fakcie. `Settled` nie jest barierą.
- `CompositionRootStartupOrderTests`: wymagaj `TimeSpan.FromSeconds(config.Settings.StoppingTimeout)` w obu hostach; stałe `:142` i `:144` zostają.
- `ConfigValidationTests`: dodaj wiersz `stoppingTimeout` 1 obok istniejących 10 i 600.

**Ryzyka, które zostają:** praca Windows bez limitu (lista procesów z WMI, start procesu, zabicie drzewa) musi zmieścić się w zapasie. Przy terminie 1 s zapas to 0,5 s. Gdy użytkownik szybko uruchomi Moonlight ponownie, a log czyta się wolno, wskazówki we wpisie mogą pochodzić z logu nowego klienta.

## Verification

Maszyna planu: ALDER (`$env:COMPUTERNAME` = ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Dev zapisuje maszynę jeszcze raz. Etap planu nie uruchomił builda ani testów.

**Commands:**
- `dotnet test tests/MediaStation.Core.Tests --filter "(FullyQualifiedName~MoonlightHostTests|FullyQualifiedName~MoonlightFailedStartLoopTests|FullyQualifiedName~MoonlightQuitLoopTests|FullyQualifiedName~NativeAppHostTests|FullyQualifiedName~NativeAppLoopTests|FullyQualifiedName~HostSessionRaceTests|FullyQualifiedName~ProcessTreeStopTests)&Category!=Desktop"` na kodzie z kroku 1 -- expected: padają asercją testy z „tak” w tabeli; zapisz nazwy i komunikaty.
- To samo polecenie po kroku 3 -- expected: 0 błędów.
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez nowych ostrzeżeń w zmienionych plikach.
- `dotnet test --filter "Category!=Desktop"` -- expected: 0 błędów; całe wyjście w `%TEMP%\mediastation-briefs\3.5-dev-test-<k>.log`.
- `git diff --stat 5dafeba86acd77acb67f160f6fe3d1cc958dffe8 -- src/MediaStation.App/Hosts/Browser src/MediaStation.Core web` -- expected: puste wyjście.
- `git diff 5dafeba86acd77acb67f160f6fe3d1cc958dffe8 -- src/MediaStation.App/CompositionRoot.cs` -- expected: tylko dwa nowe argumenty.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.5`, w tle, z limitem co najmniej 60 min -- expected: ostatnia linia `GATE PASS`.

**Live (not-applicable: live checks off):**
- `not-applicable`, `live checks off`: `tools/check-moonlight-host.ps1`, kroki M1–M5 i M10; uruchamia go tylko żywy bieg.
- `not-applicable`, `live checks off`: ustaw `startingTimeout` 10 i uruchom kafelek hosta, który nie istnieje. Kafelek przechodzi w `Failed` przed 10 s, `commandFailed` ma `windowNotFound`, a `moonlightStartFailed` ma `diagnosticsMs`.
- `not-applicable`, `live checks off`: ustaw `stoppingTimeout` 10 i zamknij działający strumień. Kafelek wraca do `NotRunning` przed 10 s, nie do `Failed`.
- `not-applicable`, `live checks off`: przy domyślnych czasach zamknij działający strumień. `appStopped` ma `stage: quit`.

Te punkty są best-effort w akceptacji epiki na UM760.

## Auto Run Result

Status: ready-for-dev

- Etap planu na ALDER, baza `5dafeba86acd77acb67f160f6fe3d1cc958dffe8`. Ten etap nie zmienił kodu i nie uruchomił builda, testów ani bramki.
- Plan spełnia standard „Ready for Development”. Bramka dodała jedno zdanie: nieudany start nie czeka na koniec procesu po zabiciu drzewa.
- Decyzje `(auto)` są w `## Design Notes`.
- Do decyzji Ticket Leada: AD-10 podaje dla `quit` stały limit 30 s. Po zmianie krótszy `stoppingTimeout` skraca ten limit. Plan nie ma zadania dla architektury.
