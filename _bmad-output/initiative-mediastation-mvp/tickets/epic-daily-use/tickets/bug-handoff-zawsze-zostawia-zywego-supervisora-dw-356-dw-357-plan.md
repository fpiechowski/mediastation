---
title: 'Handoff zawsze zostawia żywego supervisora (DW-356, DW-357)'
type: 'bugfix'
ticket: '2'
created: '2026-11-29'
status: ready-for-dev
baseline_revision: '43bda907a27ae914d4d51309245a14dc449e63b6'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** Handoff startuje nowego supervisora przez `Process.Start` bez breakaway z joba instancji zadania, więc nowy może zginąć razem ze starym (DW-356). `TryHandoff` uznaje sukces, gdy jest pid, więc nowy supervisor, który zaraz ginie (także kodem 10 bez logu), zostawia zadanie na nowej wersji bez nadzorcy, a stary kończy się kodem 0 (DW-357).

**Approach:** Zbuduj decyzje (1) i (2) AD-17 „Start i obserwacja nowego supervisora”: start przez `CreateProcess` z `CREATE_BREAKAWAY_FROM_JOB` (przy `ERROR_ACCESS_DENIED` jeden zwykły start, a stary czeka na koniec nowego), potem dowód życia przez named event `Local\MediaStation.Ready.<pid nowego>` w 30 s. Porażka cofa zadanie i restartuje bieżącą wersję. Ten sam krok `Switch` obsługuje handoff i rollback, a przejściowy błąd rollbacku zostawia okres próbny.

## Boundaries & Constraints

**Always:**
- Maszyna planowania: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-29. Dev sprawdza maszynę jeszcze raz poleceniem z AGENTS.md i zapisuje ją w `## Implementation Notes`.
- AD-17 jest wiążąca (`architecture-mediastation.md` l. 825–833). Nazwy wpisów i powodów jak w AD-17: `superviseBreakawayRefused {win32Error}` (warn), `superviseHandoffWaiting {supervisorPid}`, pole `breakaway` (`true`/`false`) w `superviseHandoff` i `superviseRolledBack`, `reason` `newSupervisorExited` (z `exitCode`) i `newSupervisorTimeout`.
- Nowe operacje nie rzucają poza swój krok: porażka to wpis i reguła błędu kroku, nie koniec supervisora.
- Czas tylko przez wstrzyknięty `TimeProvider`; testy z `FakeTimeProvider`, bez prawdziwego czekania 30 s.
- Testy .NET: `dotnet test --filter "Category!=Desktop"`, raz (ponownie tylko po zmianie kodu). Nowe przypadki z kryteriów 1 i 2 padają na kodzie z bazy.
- DW-356 i DW-357 w `deferred-work.md`: `status: done` i jedna linia `Update` z datą, `(auto)`, maszyną i commitem; CRLF zachowany (`git diff --stat` pokazuje kilka linii).
- Commity po ścieżkach, po angielsku, bez push i tagów, nigdy `git add -A`.

**Never:**
- Nie zmieniaj udanego handoffu poza polem `breakaway`, rollbacku po 3 nieudanych startach, adopcji żywych aplikacji, `--apply-version` i jego kodów (0, 16), `RejectedVersions`, `VersionCleanup`.
- Nie buduj pliku próby `probation.json` (wpis 14.3) ani reguł kodów 3/6/0 i `configErrors` (wpis 14.4).
- Nie zmieniaj `CompositionRoot.cs`, `Orchestrator.Startup.cs` (wpis 14.13 biegnie równolegle), `SuperviseMode.cs` poza tym, co wymaga nowy port, ani `tools/` (patrz Design Notes, D3 i D4).
- Bez żywego przebiegu: bez `tools/check-*` na żywo, bez uruchamiania aplikacji i Edge, bez konta Netflix, bez zainstalowanej aplikacji i zadań harmonogramu. Bez testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Sukces z breakaway | kod 15, plan OK, start z flagą, event nowego jest | `superviseTaskRepointed`, `superviseHandoff {…, breakaway: true}`, kod 0 | — |
| Event po kilku krokach | event pojawia się po 5 s | jak wyżej; bez kill | — |
| Nowy kończy się wcześnie | proces nowego kończy się (np. kod 10) przed eventem | zadanie wraca na bieżącą wersję, `superviseHandoffFailed {reason: newSupervisorExited, exitCode}`, backoff i restart bieżącej wersji; nie kod 0 | błąd cofnięcia: `superviseTaskRestoreFailed`, restart i tak |
| Brak eventu w 30 s | nowy żyje bez eventu | `Kill` tylko procesu nowego, cofnięcie, `reason: newSupervisorTimeout`, restart bieżącej | błąd kill: warn `superviseNewSupervisorKillFailed`, dalej ta sama droga |
| Odmowa breakaway | start z flagą daje `ERROR_ACCESS_DENIED` | jeden zwykły start, `superviseBreakawayRefused {win32Error: 5}`, po evencie `superviseHandoff {breakaway: false}` i `superviseHandoffWaiting`; stary kończy się kodem nowego, gdy nowy się skończy | zwykły start też pada: `startFailed` jak dziś |
| Rollback: przejściowy błąd | 3. nieudany start, rollback z `taskRepointFailed`, `startFailed`, `newSupervisorExited` albo `newSupervisorTimeout` | `superviseRollbackFailed {reason}`, okres próbny trwa, licznik zostaje 3, następny nieudany start znów robi rollback | — |
| Rollback: plan odrzucony | `noExe`, `sameVersion`, `noTaskName` | jak dziś: koniec okresu próbnego, sam backoff | — |
| Rollback: sukces | event nowego jest | `superviseRolledBack {…, breakaway}`, kod 0 | — |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Supervise/SupervisorRun.cs` -- `IHandoffPort` (l. 56–73): `StartSupervisor` zwraca dziś `int`. `RunAsync` woła `TryHandoff` (l. 189) i `TryRollback` (l. 159 w `catch`, l. 197). `TryRollback` (l. 435) z lokalnym `Fail` → `Policy.OnRollbackFailed()`. `TryHandoff` (l. 512), `Switch` (l. 561: repoint, start, cofnięcie przy wyjątku), statyczny `Fail` (l. 604). Wszystko synchroniczne: obserwacja wymaga `async` (`await` w `catch` jest dozwolony w C#).
- `src/MediaStation.Core/Supervise/RollbackPolicy.cs` -- `OnFailedStart` (licznik bez górnej granicy), `OnRollbackFailed` (kończy okres próbny). Reuse dla rozróżnienia: przejściowy błąd vs odrzucony plan.
- `src/MediaStation.Core/Supervise/SupervisedChild.cs` -- `ReadyEventName(pid)`: ta sama nazwa eventu dla dowodu życia.
- `src/MediaStation.App/Supervise/SupervisorHandoffPlatform.cs` -- `StartSupervisor` (l. 76, `Process.Start`), `CreateSupervisorStartInfo` (l. 87, czysta funkcja, testowana). `NamedReadinessEvent` (l. 14) w tym samym pliku.
- `src/MediaStation.App/Supervise/SuperviseMode.cs` -- tworzy `NamedReadinessEvent(własny pid)` przed `RunAsync`, czyli przed pierwszym dzieckiem: to już jest event, który stary otwiera. `ProcessChild` (l. 81) to wzór adaptera procesu.
- `src/MediaStation.App/CompositionRoot.cs:93-99` -- kod 10 przed logiem: nowy nie tworzy eventu, więc to `newSupervisorExited`. Tylko do odczytu.
- `src/MediaStation.App/Platform/System/NativeMethods.txt` -- lista CsWin32 (pakiet `Microsoft.Windows.CsWin32` 0.3.363, `AllowUnsafeBlocks`). Dopisz potrzebne nazwy (np. `CreateProcess`, `PROCESS_CREATION_FLAGS`, `STARTUPINFOW`, `PROCESS_INFORMATION`, `GetExitCodeProcess`, `TerminateProcess`, `CloseHandle`).
- `tests/MediaStation.Core.Tests/SupervisorRunTests.cs` -- `FakeHandoff` (l. 698), `CountingTimeProvider` (l. 448: liczy timery backoffu, a timer `ReadinessTimeout` osobno po `dueTime`), `SettleTimer`, `AdvanceThroughFailure`, test sukcesu (l. 164), `startFailed` (l. 273, 297).
- `tests/MediaStation.Core.Tests/SupervisorRunProbationTests.cs` -- teoria `A_rollback_that_fails_ends_the_probation…` (l. 300): `taskRepointFailed` i `startFailed` zmieniają oczekiwanie (AD-17 „Błąd rollbacku”).
- `tests/MediaStation.Core.Tests/RollbackPolicyTests.cs:85` -- `A_failed_rollback_ends_the_probation…`.
- `tests/MediaStation.App.Tests/SupervisorHandoffPlatformTests.cs` -- testy `CreateSupervisorStartInfo` (do zastąpienia), pliku żądania i `FileExists` (bez zmian).
- `tools/check-supervise.ps1` (l. 786–802, 924, 969) -- bieg H sprawdza wpisy, które zostają; nowe pole `breakaway` i nowe wpisy go nie łamią. Tylko do odczytu.

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.Core/Supervise/SupervisorRun.cs` -- port: `StartSupervisor` zwraca `INewSupervisor` (`Id`, `Breakaway`, `BreakawayRefusedError` (`int?`), `HasExited`, `ExitCode`, `WaitForExitAsync`, `Kill` tylko procesu, `Dispose`); nowe `bool ReadyEventExists(int supervisorPid)`. Stałe `HandoffObservationTimeout` = 30 s i `HandoffObservationPoll` = 250 ms. `Switch` staje się `async`: po starcie loguje `superviseBreakawayRefused`, gdy jest błąd odmowy; potem w każdym kroku najpierw event, potem koniec procesu, a po 30 s (znów najpierw event) kill i `newSupervisorTimeout`. Porażka obserwacji cofa zadanie jak `startFailed` i przekazuje `reason` z `exitCode` (gdy jest) do `fail`. `TryHandoff` i `TryRollback` dają `breakaway` we wpisach; przy `Breakaway == false` po sukcesie `superviseHandoffWaiting`, czekanie na koniec nowego i jego kod jako kod `RunAsync`. -- DW-356, DW-357, AD-17.
- [ ] `src/MediaStation.Core/Supervise/RollbackPolicy.cs` -- przejściowy błąd rollbacku (`taskRepointFailed`, `startFailed`, `newSupervisorExited`, `newSupervisorTimeout`) zostawia okres próbny; licznik nie przekracza `FailedStartsLimit`, więc każdy następny nieudany start daje `RollBack` z `FailedStarts` = 3. Odrzucony plan kończy okres próbny jak dziś. -- AD-17 „Błąd rollbacku”.
- [ ] `src/MediaStation.App/Supervise/SupervisorHandoffPlatform.cs` (oraz nowy plik w `src/MediaStation.App/Supervise/`, gdy kod jest długi) -- czysta funkcja zamiast `CreateSupervisorStartInfo`: z exe, katalogu, argumentów, migawki środowiska i `breakaway` daje rekord danych startu (exe, wiersz poleceń z cytowaniem Windows jak `ArgumentList`, katalog, flagi `CREATE_BREAKAWAY_FROM_JOB` tylko przy `breakaway` plus `CREATE_UNICODE_ENVIRONMENT`, `inheritHandles: false`, środowisko bez `MEDIASTATION_SUPERVISOR_PID`). Publiczne `Start(spec)` przez `CreateProcess` (błąd: `Win32Exception` z `NativeErrorCode`). Konstruktor platformy bierze opcjonalny starter `Func<spec, INewSupervisor>` (domyślnie `Start`), więc test sprawdza kolejność prób. `StartSupervisor` próbuje z breakaway, przy `ERROR_ACCESS_DENIED` (5) raz bez niego (`BreakawayRefusedError` = 5), inny błąd idzie dalej jako wyjątek. Adapter `INewSupervisor` trzyma uchwyt procesu z `PROCESS_INFORMATION` (nie `Process.GetProcessById`: proces może już nie żyć), zamyka uchwyt wątku. `ReadyEventExists`: `EventWaitHandle.TryOpenExisting` i od razu `Dispose`; wyjątek to `false`. -- DW-356.
- [ ] `src/MediaStation.App/Platform/System/NativeMethods.txt` -- nazwy CsWin32 dla adaptera.
- [ ] `tests/MediaStation.Core.Tests/SupervisorRunTests.cs` -- `FakeHandoff` z fałszywym nowym supervisorem (event po N krokach albo nigdy, koniec z kodem, odmowa breakaway, licznik `Kill`); `CountingTimeProvider` liczy timery `HandoffObservationPoll` osobno, żeby `SettleTimer` czekał tylko na backoff. Przypadki: wiersze handoffu z I/O Matrix (sukces z `breakaway: true` w dzisiejszym teście, event po 5 s, `newSupervisorExited` z kodem 10, `newSupervisorTimeout` bez kill przed 30 s i z kill w 30 s, odmowa breakaway z kodem nowego jako kodem przebiegu). -- kryteria 2, 3, 4.
- [ ] `tests/MediaStation.Core.Tests/SupervisorRunProbationTests.cs` -- teoria z l. 300 tylko dla `noExe`, `sameVersion`, `noTaskName`; nowa teoria dla czterech przejściowych powodów (okres próbny trwa, drugi `superviseRollback` po następnym nieudanym starcie, `failedStarts` = 3); sukces rollbacku ma `breakaway`. -- AD-17 „Błąd rollbacku”.
- [ ] `tests/MediaStation.Core.Tests/RollbackPolicyTests.cs` -- przejściowy błąd: `IsActive` true, następne `OnFailedStart` to `RollBack(…, 3)`, termin gotowości dalej jest.
- [ ] `tests/MediaStation.App.Tests/SupervisorHandoffPlatformTests.cs` -- dane startu: flaga breakaway jest przy `breakaway: true` i nie ma jej przy zwykłym starcie, `CREATE_UNICODE_ENVIRONMENT`, `inheritHandles` false, exe i katalog, środowisko bez zmiennej (inne zmienne zostają), cytowanie (ścieżka ze spacją, pusty argument, cudzysłów, końcowy `\`). `StartSupervisor` z fałszywym starterem: pierwsza próba z flagą; starter, który na nią rzuca `Win32Exception(5)`, dostaje drugą próbę bez flagi, a wynik ma `Breakaway` false i `BreakawayRefusedError` 5; inny kod błędu nie daje drugiej próby. `ReadyEventExists`: true dla istniejącego eventu z unikalnym pid, false po jego zamknięciu. Integracja bez okna: `Start` na danych bez breakaway dla `cmd.exe /c exit 7` z dodanym `CREATE_NO_WINDOW` daje kod 7 przez `WaitForExitAsync` i `HasExited` true; te same dane z breakaway dają start albo `Win32Exception` z kodem 5 (job hosta testów może odmówić). -- kryterium 1, 4.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-356 i DW-357: `status: done` i linia `Update` (data, `(auto)`, Dev 14.2, maszyna, commit), CRLF.
- [ ] ten plan -- `## Implementation Notes` (maszyna, decyzje, odstępstwa), `## Verification` z każdą komendą, kodem wyjścia i commitem.

**Acceptance Criteria:**
- Given `SupervisorHandoffPlatform` z fałszywym starterem, when `StartSupervisor` startuje nowego supervisora, then pierwsza próba ma dane z `CREATE_BREAKAWAY_FROM_JOB` i bez `MEDIASTATION_SUPERVISOR_PID`, a tylko odmowa z kodem 5 daje jedną drugą próbę bez flagi (kryterium 1, DW-356).
- Given handoff po kodzie 15 i nowy supervisor z breakaway albo po odmowie, when handoff się kończy, then wpis `superviseHandoff` ma `breakaway: true` albo `false`, a po odmowie jest `superviseBreakawayRefused {win32Error: 5}`, `superviseHandoffWaiting` i kod przebiegu to kod nowego (kryterium 1).
- Given nowy supervisor, który kończy się kodem 10 przed eventem albo nie daje eventu w 30 s, when `RunAsync` biegnie, then przebieg nie kończy się kodem 0, zadanie wraca na bieżącą wersję, jest `superviseHandoffFailed` z `newSupervisorExited` albo `newSupervisorTimeout` i bieżąca wersja startuje znów po backoffie (kryterium 2, DW-357).
- Given nowy supervisor żywy z eventem, when handoff się kończy, then kod to 0, a kolejność wpisów i pola `superviseTaskRepointed` i `superviseHandoff` są jak dziś, plus `breakaway` (kryterium 3).
- Given kod z bazy `43bda907`, when nowe testy sukcesu z breakaway, `newSupervisorExited` i `newSupervisorTimeout` biegną na nim, then padają (kryterium 4; dowód w `## Verification`).

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Decyzje planu (każda 2026-11-29 (auto), Plan 14.2, ran on UM760):
- D1 Port: `StartSupervisor` zwraca uchwyt nowego supervisora, a `ReadyEventExists` sprawdza event. Powód: obserwacja i czekanie po odmowie breakaway potrzebują procesu, a Core zostaje bez Win32. Odrzucone: osobny port obserwatora (więcej typów bez zysku).
- D2 Obserwacja krokami co 250 ms przez `Task.Delay(…, time)` i termin z `time.GetUtcNow()`, bez osobnego timera 30 s. Powód: AD-17 mówi „w każdym kroku najpierw event, potem koniec procesu”, a fałszywy zegar steruje jednym rodzajem timera.
- D3 Sygnał gotowości nie dotyka `Orchestrator.Startup.cs` ani `CompositionRoot.cs`: `SuperviseMode` już tworzy `Local\MediaStation.Ready.<własny pid>` przed pierwszym dzieckiem (od 11.11), a kod 10 przed logiem nie tworzy eventu. Brak konfliktu z 14.13.
- D4 Bez zmiany `tools/check-supervise.ps1`: bieg H sprawdza wpisy i pola, które zostają, a dodatkowe pole i wpisy go nie łamią. Kontrole `tools/` z merge_checks więc nie dotyczą. Gdy dev jednak zmieni `tools/`, biegną `-SelfTest` w 5.1 i 7, `tools/run-all-check-selftests.ps1` i kontrole modułu.
- D5 Przejściowy błąd rollbacku zostawia okres próbny już w 14.2 (AD-17 „Gotowość”: „od wpisu 14.2 okres próbny kończy tylko odrzucenie planu”), w pamięci procesu. Plik próby z licznikiem to 14.3.
- D6 Błąd `WaitForExitAsync` przy czekaniu po odmowie breakaway: wpis `superviseHandoffWaitFailed` (error) i kod 1, jak `superviseFailed`. Błąd `Kill`: warn `superviseNewSupervisorKillFailed`, potem ta sama droga porażki.
- D7 Wpis porażki ma `supervisorPid` nowego obok dzisiejszych pól; `exitCode` tylko przy `newSupervisorExited`.

Szkic kroku obserwacji (Core):

```csharp
var deadline = time.GetUtcNow() + HandoffObservationTimeout;
while (true) {
    if (SafeReady(ports, next.Id)) return Observed.Ready;
    if (next.HasExited) return Observed.Exited(next.ExitCode);
    if (time.GetUtcNow() >= deadline) { TryKill(next); return Observed.Timeout; }
    await Task.Delay(HandoffObservationPoll, time, ct);
}
```

## Verification

Etap verification: off. Kontrole na żywo: off (decyzja użytkownika 2026-11-29).

**Commands:**
- `git merge-base --is-ancestor 43bda907a27ae914d4d51309245a14dc449e63b6 HEAD` -- expected: exit 0.
- `dotnet build MediaStation.slnx` -- expected: exit 0, bez nowych ostrzeżeń.
- `dotnet test --filter "Category!=Desktop"` -- expected: exit 0, z nowymi testami `SupervisorRunTests`, `RollbackPolicyTests`, `SupervisorHandoffPlatformTests`. Znany flake: DW-348 (`SingleInstanceTests.An_abandoned_mutex_is_taken_with_a_warning`); czerwony test porównaj z `master`, zanim nazwiesz go flake.
- Dowód „pada przed poprawką”: nowe testy Core (sukces z `breakaway`, `newSupervisorExited`, `newSupervisorTimeout`) na kodzie z `43bda907`: tymczasowy `git worktree add --detach <katalog tymczasowy> 43bda907a27ae914d4d51309245a14dc449e63b6`, skopiuj tam tylko zmienione pliki testów, `dotnet test tests/MediaStation.Core.Tests --filter "Category!=Desktop"`, potem `git worktree remove` (bez `git stash`: stos jest wspólny) -- expected: padają albo się nie kompilują; zapisz komendę i wynik.
- `git diff --stat 43bda907a27ae914d4d51309245a14dc449e63b6 -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- expected: kilka linii, nie cały plik.

**Manual checks (if no CLI):**
- DW-356 i DW-357: `status: done` i nowa linia `Update`.

**Live (not-applicable: live checks off):**
- Bieg H `tools/check-supervise.ps1` (nowy supervisor żyje 30 s po końcu starego, pole `breakaway` w logu): `not-applicable`, powód `live checks off`; idzie do odbioru epiki na UM760.
- Prawdziwa aktualizacja z wydania przez zadanie `MediaStation` (droga `breakaway: true` albo `superviseBreakawayRefused` i `superviseHandoffWaiting`): `not-applicable`, powód `live checks off`; idzie do odbioru epiki na UM760.

## Auto Run Result

Status: ready-for-dev (halt po planowaniu, `14.2 full. Halt after planning.`). Plan napisał `bmad-build-auto` 2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), na bazie `43bda907a27ae914d4d51309245a14dc449e63b6`. Bez zmian kodu. Sygnał gotowości nie dotyka `Orchestrator.Startup.cs` (D3), więc brak konfliktu z 14.13.
