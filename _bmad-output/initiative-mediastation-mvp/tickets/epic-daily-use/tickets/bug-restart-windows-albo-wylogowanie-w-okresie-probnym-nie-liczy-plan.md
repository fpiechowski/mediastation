---
title: 'Restart Windows albo wylogowanie w okresie próbnym nie liczy się jako nieudany start (SessionEnding)'
type: 'bugfix'
ticket: '14'
created: '2026-11-29'
status: ready-for-dev
baseline_revision: 'f58144bb5bce0314848c404f15c7ef5f900a3a69'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: ['oversized']
deferred: []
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
- [ ] `src/MediaStation.Core/Supervise/SessionEnd.cs`, `src/MediaStation.Core/Supervise/SupervisorRun.cs` (tylko rekord `SupervisorPorts`), `src/MediaStation.App/Supervise/SuperviseMode.cs` (tymczasowo `new SessionEndLatch()`), `tests/MediaStation.Core.Tests/SupervisorRunTests.cs` (helper `Run`, `FakeLauncher.BeforeStart`) -- atrapa portu na bazie: kod się kompiluje, `RunAsync` jeszcze nie czyta sygnału -- dowód z asercji (kryt. 5, retro D6).
- [ ] `tests/MediaStation.Core.Tests/SupervisorRunSessionEndTests.cs` (nowy, `partial class SupervisorRunTests`) -- test dla każdego wiersza Core matrycy. Każdy test z sygnałem czeka `WaitUntil` na `superviseSessionEnded`, `superviseRollback`, `supervisorChildExited` albo `superviseChildStartFailed`, potem najpierw sprawdza licznik (`Assert.Empty(probation.Written)` albo `[1]`), a dopiero potem czeka na wynik przebiegu -- na starym kodzie test pada na asercji licznika, nie na limicie czasu.
- [ ] `_bmad-output/initiative-mediastation-mvp/tickets/epic-daily-use/tickets/bug-restart-windows-albo-wylogowanie-w-okresie-probnym-nie-liczy-plan.md` (ten plan) -- przebieg czerwony: uruchom komendę „czerwona” z `## Verification`, zapisz w Implementation Notes nazwy czerwonych testów, komunikat asercji, kod wyjścia i SHA. Commit `test(14.14): session-end tests on a stub port (red)` -- dowód ma SHA.
- [ ] `src/MediaStation.Core/Supervise/SupervisorRun.cs` -- `RunAsync`: pamięta `pid` i `exitCode` ostatniego dziecka; czyta `ports.SessionEnd.Reason` (1) po wyjściu dziecka przed gałęzią handoffu, (2) w `catch` startu przed `OnFailedStart`, (3) na początku każdej iteracji pętli, przed `Reset` i startem. Po sygnale: wpis `superviseSessionEnded {pid, exitCode, reason}` (`info`, `reason` `logoff`/`shutdown`), wynik `exitCode ?? 0`. Zaktualizuj `<summary>` `RunAsync` i `SupervisorPorts`.
- [ ] `src/MediaStation.App/Platform/System/SessionEndSignalSource.cs`, oba `NativeMethods.txt`, `SuperviseMode.cs`, `MediaStation.App.Tests.csproj` -- adapter i podłączenie według Code Map; najpierw subskrypcja, potem poziom, każda część w osobnym `try`.
- [ ] `tests/MediaStation.App.Tests/SessionEndSignalSourceTests.cs` (nowy) -- wiersze adaptera z fałszywą platformą; `Map` dla `Logoff` i `SystemShutdown`; prawdziwy `SystemSessionEndPlatform`: `SetShutdownOrder(0x3FF, 1)`, potem `GetShutdownOrder()` daje `(0x3FF, 1)` (proces testów, bez okna).
- [ ] `tests/MediaStation.Core.Tests/SuperviseModeSourceTests.cs` -- strażnik: `SessionEndSignalSource.Start(log)` stoi przed `new SupervisorPorts(`, a ostatni argument portów to `sessionEnd)`.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- pod DW-328 nowa linia `Update 2026-11-29 (auto), Dev 14.14`, z nazwą bieżącej maszyny i pełnym SHA commitu poprawki: koniec sesji Windows nie jest nieudanym startem (AD-17 „Koniec sesji Windows”); restart i wylogowanie sprawdza odbiór epiki na UM760.

**Acceptance Criteria:**
- Given test Core kryterium 1 na kodzie z atrapą portu, when uruchomisz go, then pada na asercji licznika pliku próby, a Implementation Notes mają jego nazwę i komunikat.
- Given cały zestaw po poprawce, when uruchomisz `dotnet test --filter "Category!=Desktop"`, then kod wyjścia to 0, a nowe testy Core i App przechodzą.
- Given `SuperviseMode.cs`, when supervisor startuje, then adapter powstaje przed pierwszym startem dziecka i trafia do `SupervisorPorts.SessionEnd`, co pokazuje strażnik tekstu.
- Given istniejące testy `SupervisorRun*`, when uruchomisz je po poprawce, then przechodzą bez zmian swoich asercji.

## Implementation Notes

## Plan Change Log

## Review Triage Log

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

## Auto Run Result

Status: ready-for-dev
Etap: plan (`bmad-build-auto 14.14 full. Halt after planning.`), 2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).
Plan spełnia standard Ready for Development; ostrzeżenie `oversized` (około 1650 słów). Kodu nie zmieniono.
