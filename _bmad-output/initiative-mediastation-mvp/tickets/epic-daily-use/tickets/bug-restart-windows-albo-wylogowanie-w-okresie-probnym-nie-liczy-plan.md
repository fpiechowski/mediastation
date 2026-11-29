---
title: 'Restart Windows albo wylogowanie w okresie próbnym nie liczy się jako nieudany start (SessionEnding)'
type: 'bugfix'
ticket: '14'
created: '2026-11-29'
status: built
baseline_revision: 'f58144bb5bce0314848c404f15c7ef5f900a3a69'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: ['oversized']
deferred:
  - summary: >-
      Kolejność zamykania (poziom 0x3FF) ma sprawić, że supervisor dostaje sygnał końca sesji przed końcem dziecka; testy tego nie sprawdzają.
    evidence: |-
      AD-17 „Koniec sesji Windows” zakłada, że `SetProcessShutdownParameters(0x3FF, SHUTDOWN_NORETRY)` ustawia supervisora przed dzieckiem (0x280) i że handler `SystemEvents.SessionEnding` zapisuje zatrzask przed końcem dziecka.
      Testy Core ustawiają zatrzask przed odczytem, więc nie sprawdzają tej kolejności. Rozstrzygnie to restart Windows w okresie próbnym na UM760 (log: `superviseShutdownOrder`, potem `superviseSessionEnded` bez `superviseRollback`) albo krótki ponowny odczyt sygnału po końcu dziecka.
    location: >-
      src/MediaStation.App/Platform/System/SessionEndSignalSource.cs
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** `SupervisorRun.RunAsync` nie zna końca sesji Windows. Restart Windows albo wylogowanie kończy dziecko bez gotowości, a w okresie próbnym to nieudany start (`OnFailedStart` zapisuje licznik + 1 w `probation.json`). Wersja z licznikiem 2 dostaje wtedy rollback i odrzucenie w czasie zamykania sesji (retro B1, DW-328).

**Approach:** Punkt AD-17 „Koniec sesji Windows” (Winston, f58144bb): port `ISessionEndSignal` (`SupervisorPorts.SessionEnd`) z zatrzaskiem w Core; `RunAsync` czyta sygnał w trzech miejscach i po sygnale kończy przebieg wpisem `superviseSessionEnded` bez liczenia, rollbacku, handoffu i restartu. Adapter w App na `SystemEvents.SessionEnding`/`SessionEnded` ustawia też poziom zamykania `0x3FF` z `SHUTDOWN_NORETRY`.

## Boundaries & Constraints

**Always:** Plan idzie za tekstem AD-17 „Koniec sesji Windows” (architektura, `context`). Reguła działa w okresie próbnym i poza nim. Gotowość, udany handoff, rollback po 3 nieudanych startach bez sygnału i adopcja żywych aplikacji działają jak dziś. Wpisy `superviseProbationResumed` i `superviseProbationEnded` zostają. Handler sygnału tylko zapisuje wartość (bez logu, I/O i czekania) i nigdy nie ustawia `Cancel`. Adapter nie rzuca. Testy używają fałszywych portów i `CountingTimeProvider`. Pliki z CRLF zostają z CRLF; nowe pliki `.cs` i plan mają CRLF. Commit po ścieżkach, nigdy `git add -A`.

**Never:** Nie zmieniaj `src/MediaStation.App/Supervise/VersionFolderStore.cs` (14.15 biegnie równolegle). Nie zmieniaj dziecka, AD-17 ani innych AD. Nie dotykaj zainstalowanej aplikacji, configu użytkownika ani prawdziwych zadań harmonogramu. Sygnał nie przerywa backoffu, czekania na dziecko ani kroku `Switch`. Bez testów `Category=Desktop`, bez kontroli na żywo, bez uruchamiania aplikacji i Edge.

## I/O & Edge-Case Matrix

Plik próby bieżącej wersji `1.2.3` z `failedStarts` = N, bez flagi (start z zadania), chyba że wiersz mówi inaczej.

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Sygnał w czasie startu (kryt. 1) | N=2, dziecko bez gotowości, sygnał `Logoff` albo `Shutdown`, potem wyjście -1 | `probation.Written` puste, plik bez zmian i bez `Delete`, brak `superviseRollback`, lista odrzuconych bez zapisu, brak wywołań handoffu, 1 start; kod -1; log `[superviseProbationResumed, superviseChildStarted, superviseSessionEnded]`, wpis `{pid:100, exitCode:-1, reason:"logoff"/"shutdown"}` | brak |
| Wyjątek startu po sygnale | N=0, sygnał w trakcie `Launcher.Start`, start rzuca | brak zapisu licznika, brak `superviseChildStartFailed`; kod 0; `superviseSessionEnded {pid:null, exitCode:null}` | wyjątek nie trafia do logu jako porażka |
| `ConfigBlocked` po sygnale | N=2, sygnał w trakcie `Start`, dziecko ustawia `ConfigBlocked`, zabite | `superviseChildConfigBlocked`, potem `superviseSessionEnded`; brak zapisu licznika i rollbacku | jak dziś przy zabiciu |
| Kod 15 po sygnale | sygnał w trakcie `Start`, wyjście 15 | brak `ReadRequest`, `handoff.Calls` puste; kod 15; `superviseSessionEnded` | brak |
| Sygnał w backoffie | N=0, wyjście -1 bez sygnału, sygnał w backoffie, zegar +30 s | licznik `[1]`, 1 start; kod -1; `superviseSessionEnded {pid:100, exitCode:-1}` | brak |
| Sygnał przed pierwszym startem | sygnał przed `RunAsync` | 0 startów; kod 0; `superviseSessionEnded {pid:null, exitCode:null}` | brak |
| Bez sygnału (kryt. 3) | N=0, 3× wyjście -1, zatrzask bez sygnału | licznik `[1,2,3]`, rollback do `1.2.2`, wpis `1.2.3` na liście odrzuconych, 3 starty; kod 0 | jak dziś |
| Po gotowości (kryt. 4) | N=1, dziecko gotowe, potem sygnał, potem wyjście -1 | gotowość jak dziś (`superviseProbationEnded`, 1 `Delete` pliku, `superviseCleanup`), brak zapisu pliku i listy, 1 start; kod -1; ostatni wpis `superviseSessionEnded` | brak |
| Wznowienie (kryt. 2) | przebieg 1 jak wiersz 1; przebieg 2 z tym samym `FakeProbation`, nowy launcher (`Step.ReadyExit(0)`) i nowy zatrzask bez sygnału | przebieg 2: pierwszy wpis `superviseProbationResumed {failedStarts:2}` | brak |
| Poza okresem próbnym | bez pliku i flagi, wyjście -1 po sygnale | brak restartu, 1 start; kod -1; `superviseSessionEnded` | brak |
| Adapter: poziom | fałszywa platforma | `Set(0x3FF, 1)`, potem `Get`; `superviseShutdownOrder {level:1023, flags:1}` (`info`) | `Set`/`Get` rzuca `Win32Exception` → `superviseShutdownOrderFailed {win32Error}` (`warn`), subskrypcja dalej działa |
| Adapter: subskrypcja | fałszywa platforma, sygnał | `Reason` = sygnał; drugi sygnał nie zmienia wartości; `Dispose` odpina | `Subscribe` rzuca → `superviseSessionEndUnavailable` (`warn`), poziom dalej ustawiony |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Supervise/SupervisorRun.cs` -- `SupervisorPorts` (:168) dostaje ostatni parametr `ISessionEndSignal SessionEnd`. `RunAsync` (:209-310): pętla, gałąź wyjątku startu (:235), wyjście dziecka (:264-269), gałąź handoffu (:271), gałąź okresu próbnego z `OnFailedStart`/`TryRollbackAsync` (:276-287). `WaitForChildAsync`, `NoteReady`, `OnFailedStart`, `TryRollbackAsync`, `TryHandoffAsync` bez zmian.
- `src/MediaStation.Core/Supervise/SessionEnd.cs` (nowy) -- `enum SessionEndReason { Logoff, Shutdown }`, `interface ISessionEndSignal { SessionEndReason? Reason { get; } }`, `sealed class SessionEndLatch : ISessionEndSignal` z `bool TrySet(SessionEndReason)` (pierwszy wygrywa, `Interlocked.CompareExchange` na polu `int`, 0 = brak) i odczytem `Volatile.Read`.
- `src/MediaStation.App/Supervise/SuperviseMode.cs` -- `Start` (:28-56): w `Task.Run`, przed eventami gotowości, `using var sessionEnd = SessionEndSignalSource.Start(log);`; `sessionEnd` jako ostatni argument `new SupervisorPorts(`.
- `src/MediaStation.App/Platform/System/SessionEndSignalSource.cs` (nowy) -- adapter `internal sealed class SessionEndSignalSource : ISessionEndSignal, IDisposable` z `SessionEndLatch`, `Start(ILog)` z prawdziwą platformą i konstruktor `internal` z `ISessionEndPlatform` (szew testów). `ISessionEndPlatform`: `SetShutdownOrder(uint level, uint flags)`, `(uint Level, uint Flags) GetShutdownOrder()` (oba rzucają `Win32Exception` przy `FALSE`), `IDisposable Subscribe(Action<SessionEndReason> signal)`. `SystemSessionEndPlatform`: CsWin32 `PInvoke.SetProcessShutdownParameters`/`GetProcessShutdownParameters`, `SystemEvents.SessionEnding` i `SessionEnded`, `static SessionEndReason Map(SessionEndReasons)` (`Logoff` → `Logoff`, każda inna → `Shutdown`). Wpisy ze źródłem `SupervisorRun.Src`. Wzór subskrypcji: `Platform/Window/SystemEventsDisplayChangeSource.cs`.
- `src/MediaStation.App/Platform/System/NativeMethods.txt` i `tests/MediaStation.App.Tests/NativeMethods.txt` -- dopisz `SetProcessShutdownParameters`, `GetProcessShutdownParameters`, `SHUTDOWN_NORETRY`. Gdy CsWin32 nie wygeneruje stałej, użyj `const uint ShutdownNoRetry = 0x1` z komentarzem.
- `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj` -- App.Tests linkuje pliki App (`<Compile Include=... Link=...>`, bez `ProjectReference` do App): dodaj link do `SessionEndSignalSource.cs`.
- `tests/MediaStation.Core.Tests/SupervisorRunTests.cs` -- helper `Run(...)` (:415-441) dostaje `SessionEndLatch? sessionEnd = null` (domyślnie nowy zatrzask). `FakeLauncher` (:555) dostaje `Action? BeforeStart { get; init; }`, wołane na początku `Start`. Fałszywki `FakeProbation` (:742), `FakeRejected`, `FakeHandoff` i `CountingTimeProvider`, `WaitUntil`, `SettleTimer`, `AdvanceThroughFailure` do ponownego użycia.
- `tests/MediaStation.Core.Tests/SupervisorRunProbationFileTests.cs` -- wzór: `ProbationText`, `WrittenCounts`, `RunFromFileThrough`, `RollbackSequence`, `Previous`.
- `tests/MediaStation.Core.Tests/SuperviseModeSourceTests.cs` -- strażnik tekstu `SuperviseMode.cs`; nie wolno w nim słów `SingleInstance`, `LoadConfig`, `ConfigDir`, `WebView2`, `ShellWindow`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (CRLF) -- DW-328 ma `status: done`; dopisz linię `Update`.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Supervise/SessionEnd.cs`, `src/MediaStation.Core/Supervise/SupervisorRun.cs` (tylko rekord `SupervisorPorts`), `src/MediaStation.App/Supervise/SuperviseMode.cs` (tymczasowo `new SessionEndLatch()`), `tests/MediaStation.Core.Tests/SupervisorRunTests.cs` (helper `Run`, `FakeLauncher.BeforeStart`) -- atrapa portu na bazie: kod się kompiluje, `RunAsync` jeszcze nie czyta sygnału -- dowód z asercji (kryt. 5, retro D6).
- [x] `tests/MediaStation.Core.Tests/SupervisorRunSessionEndTests.cs` (nowy, `partial class SupervisorRunTests`) -- test dla każdego wiersza Core matrycy. Każdy test z sygnałem czeka `WaitUntil` na `superviseSessionEnded`, `superviseRollback`, `supervisorChildExited` albo `superviseChildStartFailed`, potem najpierw sprawdza licznik (`Assert.Empty(probation.Written)` albo `[1]`), a dopiero potem czeka na wynik przebiegu -- na starym kodzie test pada na asercji licznika, nie na limicie czasu.
- [x] `_bmad-output/initiative-mediastation-mvp/tickets/epic-daily-use/tickets/bug-restart-windows-albo-wylogowanie-w-okresie-probnym-nie-liczy-plan.md` (ten plan) -- przebieg czerwony: uruchom komendę „czerwona” z `## Verification`, zapisz w Implementation Notes nazwy czerwonych testów, komunikat asercji, kod wyjścia i SHA. Commit `test(14.14): session-end tests on a stub port (red)` -- dowód ma SHA.
- [x] `src/MediaStation.Core/Supervise/SupervisorRun.cs` -- `RunAsync`: pamięta `pid` i `exitCode` ostatniego dziecka; czyta `ports.SessionEnd.Reason` (1) po wyjściu dziecka przed gałęzią handoffu, (2) w `catch` startu przed `OnFailedStart`, (3) na początku każdej iteracji pętli, przed `Reset` i startem. Po sygnale: wpis `superviseSessionEnded {pid, exitCode, reason}` (`info`, `reason` `logoff`/`shutdown`), wynik `exitCode ?? 0`. Zaktualizuj `<summary>` `RunAsync` i `SupervisorPorts`.
- [x] `src/MediaStation.App/Platform/System/SessionEndSignalSource.cs`, oba `NativeMethods.txt`, `SuperviseMode.cs`, `MediaStation.App.Tests.csproj` -- adapter i podłączenie według Code Map; najpierw subskrypcja, potem poziom, każda część w osobnym `try`.
- [x] `tests/MediaStation.App.Tests/SessionEndSignalSourceTests.cs` (nowy) -- wiersze adaptera z fałszywą platformą; `Map` dla `Logoff` i `SystemShutdown`; prawdziwy `SystemSessionEndPlatform`: `SetShutdownOrder(0x3FF, 1)`, potem `GetShutdownOrder()` daje `(0x3FF, 1)` (proces testów, bez okna).
- [x] `tests/MediaStation.Core.Tests/SuperviseModeSourceTests.cs` -- strażnik: `SessionEndSignalSource.Start(log)` stoi przed `new SupervisorPorts(`, a ostatni argument portów to `sessionEnd)`.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- pod DW-328 nowa linia `Update 2026-11-29 (auto), Dev 14.14`, z nazwą bieżącej maszyny i pełnym SHA commitu poprawki: koniec sesji Windows nie jest nieudanym startem (AD-17 „Koniec sesji Windows”); restart i wylogowanie sprawdza odbiór epiki na UM760.

**Acceptance Criteria:**
- Given test Core kryterium 1 na kodzie z atrapą portu, when uruchomisz go, then pada na asercji licznika pliku próby, a Implementation Notes mają jego nazwę i komunikat.
- Given cały zestaw po poprawce, when uruchomisz `dotnet test --filter "Category!=Desktop"`, then kod wyjścia to 0, a nowe testy Core i App przechodzą.
- Given `SuperviseMode.cs`, when supervisor startuje, then adapter powstaje przed pierwszym startem dziecka i trafia do `SupervisorPorts.SessionEnd`, co pokazuje strażnik tekstu.
- Given istniejące testy `SupervisorRun*`, when uruchomisz je po poprawce, then przechodzą bez zmian swoich asercji.

## Implementation Notes

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series). Etap: Dev 14.14 (`bmad-build-auto 14.14 full`), 2026-11-29.

**Kolejność commitów.**
1. `bb56d25ff28443988a22abfc4a76714a62976874` — `test(14.14): session-end tests on a stub port (red)`: atrapa portu (`SessionEnd.cs`, `SupervisorPorts.SessionEnd`, tymczasowo `new SessionEndLatch()` w `SuperviseMode`, helper `Run(sessionEnd:)`, `FakeLauncher.BeforeStart`) i nowy plik `SupervisorRunSessionEndTests.cs`.
2. `f95f31a7c221a01c99b23be1195883ccb7fa9e4d` — test kryterium 4 dostał asercję `superviseSessionEnded` przed czekaniem na wynik, żeby na starym kodzie padał na asercji, a nie na limicie czasu.
3. `46cacfe9945a68b9df2842709bd6e35eb3d85bec` — poprawka: `RunAsync` czyta sygnał, adapter `SessionEndSignalSource`, podłączenie w `SuperviseMode`, testy App i strażnik tekstu.
4. `3db107495f62d920972c41225bf2a90df919a3ff` — poprawki po przeglądzie (patche z `## Review Triage Log`).

**Czerwone testy (kryt. 5).** Przebieg na `f95f31a7` (komenda „czerwona” z `## Verification`): kod wyjścia 2, 10 z 167 testów pada, wszystkie na asercji (nie na kompilacji i nie na limicie czasu). Testy z klasy `SupervisorRunTests` (plik `SupervisorRunSessionEndTests.cs`):
- Kryterium 1: `A_signal_while_the_child_starts_makes_its_end_without_readiness_no_failed_start(reason: Logoff)` i `(reason: Shutdown)` — `Assert.Empty() Failure: Collection was not empty` na `probation.Written` (plik próby dostaje licznik 3 zamiast zostać na 2).
- `A_signal_while_the_child_starts_and_a_start_that_throws_is_no_failed_start_and_no_error_entry` — ta sama asercja (licznik zapisany po wyjątku startu).
- `A_signal_while_the_child_starts_and_a_config_error_keeps_the_kill_and_counts_nothing` — ta sama asercja (licznik 3 po `ConfigBlocked`).
- `A_signal_while_the_child_starts_and_the_exit_code_of_the_handoff_does_not_read_the_request` — `Assert.Empty()` na `handoff.Calls` = `["read 5000"]`.
- `A_signal_in_the_backoff_ends_the_run_instead_of_the_next_start` — `Assert.Single() Failure: The collection contained 2 items` (`launcher.Starts`).
- `A_signal_before_the_first_start_ends_the_run_with_no_child` — `Assert.Empty()` na `launcher.Starts` (jest 1 start).
- Kryterium 4: `A_signal_after_readiness_changes_nothing_in_the_probation_file_and_the_rejected_list` — `Assert.Contains() Failure: Item not found in collection` (`superviseSessionEnded`).
- Kryterium 2: `The_next_supervisor_resumes_the_probation_with_the_count_that_the_session_end_left` — `Assert.Empty()` na `probation.Written` w przebiegu 1.
- `Outside_the_probation_a_signal_stops_the_restart_of_a_child_that_ended` — `Assert.DoesNotContain() Failure` (`supervisorChildExited`).
Zielone na atrapie, jak ma być: `Without_a_signal_the_third_end_without_readiness_still_rolls_back_and_rejects_the_version` (kryterium 3, zachowanie bez zmian) i `The_latch_keeps_the_first_reason`.

**Decyzje.**
- `EndOnSessionEnd` loguje pid i kod ostatniego dziecka, które działało (`lastPid`, `lastExitCode`). Wynik to ten kod albo 0, gdy żadne dziecko nie działało. Po przeglądzie to samo dotyczy gałęzi wyjątku startu. Wiersz „Wyjątek startu po sygnale” zostaje spełniony, bo przy pierwszym starcie oba pola są `null`.
- Adapter: najpierw subskrypcja, potem `SetShutdownOrder(0x3FF, 1)` i `GetShutdownOrder()`, każda część w osobnym `try`. W przestrzeni `MediaStation.App.Platform.System` nazwa `System` przesłania globalną, więc kod pisze `global::System.Action`.
- CsWin32 wygenerował `SetProcessShutdownParameters` i `GetProcessShutdownParameters(out ...)`. Nazwa `SHUTDOWN_NORETRY` stoi w `NativeMethods.txt`, a kod używa własnej stałej `ShutdownNoRetry = 0x1`.
- Test prawdziwego adaptera `SystemEvents` woła prywatne metody `OnSessionEnding` i `OnSessionEnded` przez refleksję (wzór `SystemEventsDisplayChangeSourceTests`). Żadna sesja się nie kończy i nie otwiera się okno.
- W repozytorium wszystkie pliki mają LF (normalizacja Gita); w drzewie roboczym pliki z CRLF zostały z CRLF.

**Audyt macierzy I/O.** Każdy wiersz ma test, który się wykonał i przeszedł (`dotnet test --solution`, 5662 testy):
- Wiersze Core: `SupervisorRunSessionEndTests` — `A_signal_while_the_child_starts_makes_its_end_without_readiness_no_failed_start` (sygnał w czasie startu, 2 przypadki), `..._a_start_that_throws_...` (wyjątek startu), `..._a_config_error_keeps_the_kill_...` (`ConfigBlocked`), `..._the_exit_code_of_the_handoff_does_not_read_the_request` (kod 15), `A_signal_in_the_backoff_...`, `A_signal_before_the_first_start_...`, `Without_a_signal_the_third_end_...`, `A_signal_after_readiness_...`, `The_next_supervisor_resumes_...`, `Outside_the_probation_...`. Dodatkowo `A_start_that_throws_after_the_signal_ends_the_run_with_the_pid_and_the_code_of_the_last_child`.
- Wiersze adaptera: `SessionEndSignalSourceTests` — `The_source_subscribes_first_then_sets_the_order_...`, `A_shutdown_order_that_fails_is_a_warning_...` (Set i Get), `The_first_signal_wins_and_Dispose_unsubscribes`, `A_subscription_that_throws_is_a_warning_and_the_order_is_still_set`, `The_reasons_of_SystemEvents_map_...`, `The_real_platform_sets_the_shutdown_order_...`, `The_real_platform_gives_both_system_events_...`.
- Strażnik tekstu (AC 3): `SuperviseModeSourceTests.The_session_end_adapter_is_made_before_the_ports_and_is_their_last_argument`.

## Plan Change Log

Brak zmian planu w tym przebiegu.

## Review Triage Log

### 2026-11-29 — Review pass
- verdicts: 26 findings — high 0, medium 1, low 20, false 3, maybe-false 2
- findings:
  - `[low]` `[reject]` Blind Hunter 1: anulowane zamykanie zostawia zatrzask ustawiony (`SessionEnding` to faza zapytania, zatrzask nie ma resetu) — wynik jest prawdziwy, ale wymaga weta od innej aplikacji na kiosku z jedną aplikacją, a poprawka zmienia projekt AD-17 (zatrzask i `SessionEnding` wymaga reguła); zostaje jako ryzyko w `## Auto Run Result`.
  - `[maybe-false]` `[defer]` Blind Hunter 2: kolejność zamykania `0x3FF` nie jest sprawdzona — zależy od zachowania Windows, którego offline nie da się sprawdzić; rozstrzygnie restart na UM760 (wpis w `deferred`, medium niezweryfikowane).
  - `[low]` `[patch]` Blind Hunter 3: komentarz `ShutdownLevel` mówi „najwyższy z zakresu aplikacji”, a 0x3FF nim nie jest — komentarz poprawiony (commit `3db10749`).
  - `[low]` `[patch]` Blind Hunter 4: test prawdziwej platformy zmienia kolejność zamykania procesu testów i jej nie przywraca — test czyta wartość przed zmianą i przywraca ją w `finally`.
  - `[false]` `[reject]` Blind Hunter 5: wynik supervisora to kod dziecka — macierz wprost wymaga kodu -1 (sygnał w czasie startu, backoff, po gotowości) i 15 (kod 15 po sygnale).
  - `[low]` `[reject]` Blind Hunter 6: po kodzie 15 i sygnale zamówiona aktualizacja przepada bez śladu — macierz (wiersz „Kod 15 po sygnale”) wprost wymaga braku `ReadRequest`; wpis `superviseSessionEnded` ma `exitCode` 15, a sprawdzanie aktualizacji zaproponuje wersję ponownie.
  - `[low]` `[reject]` Blind Hunter 7: strażnik tekstu `SuperviseMode.cs` jest kruchy — AC 3 wprost żąda strażnika tekstu, w stylu pozostałych strażników tego pliku.
  - `[low]` `[reject]` Blind Hunter 8: test sygnału w backoffie używa stałych 30 s — to ten sam krok co w `AdvanceThroughFailure`; zmiana backoffu zmieni też wszystkie istniejące testy.
  - `[low]` `[reject]` Blind Hunter 9: luki w testach adaptera (Dispose po nieudanej subskrypcji, połączone flagi) — `_subscription?.Dispose()` przy `null` nie rzuca, a `SessionEndReasons` ma tylko dwie wartości; nic z tego nie psuje reguły.
  - `[low]` `[patch]` Blind Hunter 10: `SessionEndLatch.Reason` bez dokumentu — dodane `<inheritdoc />`; część o braku rozróżnienia restartu to `false` (typ `SessionEndReasons` zna tylko `Logoff` i `SystemShutdown`).
  - `[false]` `[reject]` Blind Hunter 11: pełny SHA w `deferred-work.md` — plan wprost żąda pełnego SHA, a konwencja skilla każe zachować pełny identyfikator.
  - `[low]` `[reject]` Edge Case Hunter 1: ten sam wynik co Blind Hunter 1 (anulowane zamykanie) — ten sam powód.
  - `[low]` `[patch]` Edge Case Hunter 2: wyjątek startu po wcześniejszym dziecku daje pid `null` i kod 0 zamiast danych ostatniego dziecka — gałąź wyjątku podaje teraz `lastPid` i `lastExitCode`; nowy test `A_start_that_throws_after_the_signal_ends_the_run_with_the_pid_and_the_code_of_the_last_child`.
  - `[low]` `[patch]` Edge Case Hunter 3: po nieudanym starcie wpis na początku pętli ma pid i kod starszego dziecka — to są dane ostatniego dziecka, które działało; komentarz `EndOnSessionEnd` mówi to teraz wprost.
  - `[low]` `[reject]` Edge Case Hunter 4: pominięty handoff bez śladu — jak Blind Hunter 6.
  - `[low]` `[patch]` Edge Case Hunter 5: test prawdziwej platformy nie przywraca zmian — jak Blind Hunter 4.
  - `[medium]` `[patch]` Verification Gap 1: prawdziwa subskrypcja `SystemSessionEndPlatform.Subscribe` nie ma testu (zdarzenie, odwzorowanie, odpięcie) — dodany test `The_real_platform_gives_both_system_events_to_the_signal_with_their_reasons_and_stops_after_Dispose` przez refleksję (wzór testu zmiany ekranu).
  - `[low]` `[reject]` Verification Gap, inne 1: strażnik `SuperviseMode` czyta tekst, nie zachowanie — AC 3 wprost żąda strażnika tekstu; nie ma wykonalnego testu zachowania (potrzebuje WPF i procesów).
  - `[false]` `[reject]` Verification Gap, inne 2: sygnał z backoffu jest zauważony po jego końcu — granica planu wprost: sygnał nie przerywa backoffu.
  - `[low]` `[patch]` Verification Gap, inne 3: test prawdziwej platformy zmienia stan procesu — jak Blind Hunter 4.
  - `[maybe-false]` `[defer]` Intent Alignment 1: oczekiwanie żyje na poziomie sesji Windows, a testy ustawiają zatrzask przed odczytem, więc kolejność nie jest ćwiczona — jak Blind Hunter 2 (wpis w `deferred`).
  - `[low]` `[reject]` Intent Alignment 2: podłączenie sprawdza tekst — jak Verification Gap, inne 1.
  - `[low]` `[reject]` Intent Alignment 3: zatrzask ustawiany też z `SessionEnding` zostaje po anulowaniu zamykania — jak Blind Hunter 1.
  - `[low]` `[reject]` Intent Alignment 4: zwykłe wyjście po sygnale daje `superviseSessionEnded` zamiast `superviseChildExited` — tak chce reguła AD-17 (wpis końca sesji zastępuje wpisy końca dziecka).
  - `[low]` `[reject]` Intent Alignment 5: test prawdziwej platformy zmienia kolejność zamykania procesu testów — poprawione patchem z Blind Hunter 4.
  - `[low]` `[reject]` Intent Alignment 6: pola logu poza macierzą (`error`, `win32Error` `null`, pominięte `Get` po błędzie `Set`) — macierz podaje tylko `Win32Exception`; inny wyjątek też daje wpis `warn`, a adapter nie rzuca.

## Design Notes

Maszyna planu: UM760 (MEDIASTATION, F7BSI, EliteMini Series).

Czytanie sygnału na początku pętli pokrywa „przed każdym startem, po backoffie” i start bez dziecka. Kontrola (1) stoi przed gałęzią handoffu, więc kod 15 po sygnale nie czyta prośby. Gotowość zostaje w `WaitForChildAsync`, więc gotowość przed sygnałem i po nim działa jak dziś.

Fałszywe źródło to sam `SessionEndLatch`: test woła `TrySet` w dowolnej chwili (przed `RunAsync`, w `BeforeStart`, po `superviseChildStarted`, w backoffie). Sygnał „w trakcie startu” idzie przez `BeforeStart`, bo kontrola (3) stoi przed `Launcher.Start`.

Szkic kontroli (1):

```csharp
lastPid = pid; lastExitCode = exitCode;
if (ports.SessionEnd.Reason is { } ended)
{
    return EndOnSessionEnd(run, ended, lastPid, lastExitCode);
}
```

## Verification

Etap verification: off. Kontrole na żywo: off (decyzja użytkownika 2026-11-29). Każdą komendę zapisz w tabeli `Records` z kodem wyjścia i commitem (wzór: plan 14.4).

**Commands:**
- `git merge-base --is-ancestor 743d22f5d384254da49c077c077db94df6db4114 HEAD` -- expected: kod 0.
- `dotnet build MediaStation.slnx -p:SkipWebBuild=true` -- expected: kod 0, bez nowych ostrzeżeń (`web/` się nie zmienia).
- czerwona, na commicie z atrapą: `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~SupervisorRunTests" -p:SkipWebBuild=true *> $env:TEMP\14.14-red.log` -- expected: kod różny od 0; test kryterium 1 pada na asercji licznika (nie na kompilacji ani limicie czasu).
- `dotnet test --solution MediaStation.slnx --filter "Category!=Desktop" -p:SkipWebBuild=true *> $env:TEMP\14.14-test.log` (raz, po poprawce) -- expected: kod 0. Przy czerwonym teście spoza zakresu: nazwa w planie i porównanie z `master` (znany flake DW-348).
- `git diff --stat f58144bb5bce0314848c404f15c7ef5f900a3a69 -- src/MediaStation.App/Supervise/VersionFolderStore.cs` -- expected: pusto.
- `git diff --stat f58144bb5bce0314848c404f15c7ef5f900a3a69 -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- expected: kilka linii, CRLF zachowany.

**Live (not-applicable: live checks off):**
- Restart Windows i wylogowanie na UM760 w czasie startu bez gotowości: `failedStarts` bez zmian, po logowaniu `superviseProbationResumed` z tym licznikiem, brak `superviseRollback`, w logu `superviseShutdownOrder` z poziomem 1023 -- `not-applicable`, powód `live checks off`; sprawdza odbiór epiki na UM760.

**Records** (każda komenda raz po zmianie kodu; maszyna UM760, 2026-11-29):

| Komenda | Kod wyjścia | Commit | Wynik |
|---|---|---|---|
| `git merge-base --is-ancestor 743d22f5d384254da49c077c077db94df6db4114 HEAD` | 0 | `7eec0442` (start etapu) | baza zgodna |
| `dotnet build MediaStation.slnx -p:SkipWebBuild=true` | 0 | `bb56d25f` (atrapa) | bez błędów; ostrzeżenia tylko z istniejących plików App.Tests |
| czerwona: `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~SupervisorRunTests" -p:SkipWebBuild=true` | 2 | `f95f31a7` | 167 testów, 10 pada, wszystkie na asercji (lista w `## Implementation Notes`); pierwszy przebieg na `bb56d25f` dał te same 10, ale test kryterium 4 padał na limicie czasu, więc `f95f31a7` dodał asercję |
| `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&(FullyQualifiedName~SupervisorRun\|FullyQualifiedName~SuperviseModeSource)"` | 0 | `46cacfe9` | 179 testów, 0 błędów |
| `dotnet test --project tests/MediaStation.App.Tests --filter "Category!=Desktop&FullyQualifiedName~SessionEndSignalSourceTests"` | 0 | `46cacfe9` | 8 testów, 0 błędów |
| `dotnet test --solution MediaStation.slnx --filter "Category!=Desktop" -p:SkipWebBuild=true` | 0 | `46cacfe9` | 5660 testów, 0 błędów, 0 pominiętych |
| `dotnet build MediaStation.slnx -p:SkipWebBuild=true` | 0 | `3db10749` (po przeglądzie) | bez błędów |
| `dotnet test --solution MediaStation.slnx --filter "Category!=Desktop" -p:SkipWebBuild=true` | 0 | `3db10749` | 5662 testy, 0 błędów, 0 pominiętych (to jest przebieg końcowy) |
| `git diff --stat f58144bb... -- src/MediaStation.App/Supervise/VersionFolderStore.cs` | 0 | `3db10749` | pusto |
| `git diff --stat f58144bb... -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` | 0 | drzewo robocze | 1 linia dodana (`Update ... Dev 14.14`), CRLF zachowany |

Testy `Category=Desktop` nie biegły. Żadna kontrola na żywo nie biegła (`live checks off`).

## Auto Run Result

Status: built
Etap: dev (`bmad-build-auto 14.14 full`), 2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).

**Co zrobiono.** Koniec sesji Windows nie liczy się już jako nieudany start (AD-17, „Koniec sesji Windows”, DW-328). Port `ISessionEndSignal` (`SupervisorPorts.SessionEnd`) i zatrzask `SessionEndLatch` stoją w Core. `SupervisorRun.RunAsync` czyta sygnał po końcu dziecka (przed handoffem i liczeniem), w wyjątku startu i przed każdym startem. Po sygnale kończy przebieg wpisem `superviseSessionEnded {pid, exitCode, reason}`, bez `OnFailedStart`, rollbacku, handoffu i restartu. Plik próby i lista odrzuconych zostają bez zmian, więc kolejny supervisor wznawia okres próbny z tym samym licznikiem. Adapter `SessionEndSignalSource` w App łapie `SystemEvents.SessionEnding` i `SessionEnded` oraz ustawia poziom zamykania `0x3FF` z `SHUTDOWN_NORETRY`. `SuperviseMode` tworzy go przed pierwszym startem dziecka.

**Pliki.**
- `src/MediaStation.Core/Supervise/SessionEnd.cs` (nowy) — `SessionEndReason`, `ISessionEndSignal`, `SessionEndLatch`.
- `src/MediaStation.Core/Supervise/SupervisorRun.cs` — port w `SupervisorPorts`, trzy odczyty sygnału, `EndOnSessionEnd`.
- `src/MediaStation.App/Platform/System/SessionEndSignalSource.cs` (nowy) — adapter, szew `ISessionEndPlatform`, prawdziwa platforma.
- `src/MediaStation.App/Supervise/SuperviseMode.cs` — adapter jako ostatni port.
- `src/MediaStation.App/Platform/System/NativeMethods.txt`, `tests/MediaStation.App.Tests/NativeMethods.txt`, `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj` — CsWin32 i link do nowego pliku.
- `tests/MediaStation.Core.Tests/SupervisorRunSessionEndTests.cs` (nowy), `SupervisorRunTests.cs` (helper `Run`, `FakeLauncher.BeforeStart`), `SuperviseModeSourceTests.cs` (strażnik) — testy Core.
- `tests/MediaStation.App.Tests/SessionEndSignalSourceTests.cs` (nowy) — testy adaptera.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` — linia `Update` pod DW-328.
- Nie zmieniono `VersionFolderStore.cs`, dziecka ani AD-17.

**Przegląd (4 lensy: blind-hunter, edge-case-hunter, verification-gap, intent-alignment).** 26 znalezisk: high 0, medium 1, low 20, false 3, maybe-false 2.
- Patche (6 wpisów): komentarz poziomu `0x3FF`, `<inheritdoc />` przy `Reason`, przywracanie poziomu zamykania w teście prawdziwej platformy, pid i kod ostatniego dziecka w gałęzi wyjątku startu, komentarz o „ostatnim dziecku, które działało”, nowy test prawdziwej subskrypcji `SystemEvents` (medium, luka weryfikacji).
- Odroczone (1 wpis w `deferred`): kolejność zamykania `0x3FF` przed końcem dziecka nie jest sprawdzona offline (medium, niezweryfikowane).
- Odrzucone: wszystkie wpisy z powodem w `## Review Triage Log`.
- Rekomendacja ponownego przeglądu: `false` (patche: 1 medium, 5 low; żaden high i mniej niż dwa medium).

**Weryfikacja.** Tabela `Records` w `## Verification`: czerwony przebieg (kod 2, 10 testów na asercji) na `f95f31a7`, przebieg końcowy `dotnet test --solution MediaStation.slnx --filter "Category!=Desktop"` kod 0 (5662 testy) na `3db10749`, build kod 0. Kontrole na żywo: `not-applicable`, powód `live checks off`.

**Ryzyka.**
- Zamykanie anulowane po `SessionEnding` zostawia zatrzask ustawiony: po następnym końcu dziecka supervisor kończy przebieg i nie startuje dziecka aż do następnego logowania. Wymaga weta od innej aplikacji; na kiosku mało prawdopodobne. Zmiana wymaga decyzji w AD-17 (Winston).
- Kolejność zamykania (supervisor przed dzieckiem) opiera się na dokumentacji Windows i AD-17; sprawdzi ją odbiór epiki na UM760 (restart i wylogowanie w czasie startu bez gotowości: w logu `superviseShutdownOrder`, `superviseSessionEnded`, po logowaniu `superviseProbationResumed` z tym samym licznikiem, bez `superviseRollback`).
