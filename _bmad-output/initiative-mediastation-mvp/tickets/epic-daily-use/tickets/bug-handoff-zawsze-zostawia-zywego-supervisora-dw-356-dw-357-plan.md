---
title: 'Handoff zawsze zostawia żywego supervisora (DW-356, DW-357)'
type: 'bugfix'
ticket: '2'
created: '2026-11-29'
status: built
baseline_revision: '43bda907a27ae914d4d51309245a14dc449e63b6'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: thorough
review_source: pinned
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      `SupervisorHandoffPlatform.ReadyEventExists` czyta odmowę dostępu przy otwarciu eventu jako "brak eventu".
    evidence: |-
      Gdy `EventWaitHandle.TryOpenExisting` rzuci `UnauthorizedAccessException` (ACL eventu nowego supervisora odmawia praw `Modify`), istniejący event wygląda jak brak, a zdrowy nowy supervisor ginie po 30 s jako `newSupervisorTimeout`. Obie strony działają na koncie zadania, więc ACL powinien pasować; nie ma dowodu, że tak się dzieje. Rozstrzyga to test na żywo (odbiór epiki na UM760) albo otwarcie eventu z prawem `Synchronize` tylko.
    location: >-
      src/MediaStation.App/Supervise/SupervisorHandoffPlatform.cs (ReadyEventExists)
    severity: medium (unverified)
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
- [x] `src/MediaStation.Core/Supervise/SupervisorRun.cs` -- port: `StartSupervisor` zwraca `INewSupervisor` (`Id`, `Breakaway`, `BreakawayRefusedError` (`int?`), `HasExited`, `ExitCode`, `WaitForExitAsync`, `Kill` tylko procesu, `Dispose`); nowe `bool ReadyEventExists(int supervisorPid)`. Stałe `HandoffObservationTimeout` = 30 s i `HandoffObservationPoll` = 250 ms. `Switch` staje się `async`: po starcie loguje `superviseBreakawayRefused`, gdy jest błąd odmowy; potem w każdym kroku najpierw event, potem koniec procesu, a po 30 s (znów najpierw event) kill i `newSupervisorTimeout`. Porażka obserwacji cofa zadanie jak `startFailed` i przekazuje `reason` z `exitCode` (gdy jest) do `fail`. `TryHandoff` i `TryRollback` dają `breakaway` we wpisach; przy `Breakaway == false` po sukcesie `superviseHandoffWaiting`, czekanie na koniec nowego i jego kod jako kod `RunAsync`. -- DW-356, DW-357, AD-17.
- [x] `src/MediaStation.Core/Supervise/RollbackPolicy.cs` -- przejściowy błąd rollbacku (`taskRepointFailed`, `startFailed`, `newSupervisorExited`, `newSupervisorTimeout`) zostawia okres próbny; licznik nie przekracza `FailedStartsLimit`, więc każdy następny nieudany start daje `RollBack` z `FailedStarts` = 3. Odrzucony plan kończy okres próbny jak dziś. -- AD-17 „Błąd rollbacku”.
- [x] `src/MediaStation.App/Supervise/SupervisorHandoffPlatform.cs` (oraz nowy plik w `src/MediaStation.App/Supervise/`, gdy kod jest długi) -- czysta funkcja zamiast `CreateSupervisorStartInfo`: z exe, katalogu, argumentów, migawki środowiska i `breakaway` daje rekord danych startu (exe, wiersz poleceń z cytowaniem Windows jak `ArgumentList`, katalog, flagi `CREATE_BREAKAWAY_FROM_JOB` tylko przy `breakaway` plus `CREATE_UNICODE_ENVIRONMENT`, `inheritHandles: false`, środowisko bez `MEDIASTATION_SUPERVISOR_PID`). Publiczne `Start(spec)` przez `CreateProcess` (błąd: `Win32Exception` z `NativeErrorCode`). Konstruktor platformy bierze opcjonalny starter `Func<spec, INewSupervisor>` (domyślnie `Start`), więc test sprawdza kolejność prób. `StartSupervisor` próbuje z breakaway, przy `ERROR_ACCESS_DENIED` (5) raz bez niego (`BreakawayRefusedError` = 5), inny błąd idzie dalej jako wyjątek. Adapter `INewSupervisor` trzyma uchwyt procesu z `PROCESS_INFORMATION` (nie `Process.GetProcessById`: proces może już nie żyć), zamyka uchwyt wątku. `ReadyEventExists`: `EventWaitHandle.TryOpenExisting` i od razu `Dispose`; wyjątek to `false`. -- DW-356.
- [x] `src/MediaStation.App/Platform/System/NativeMethods.txt` -- nazwy CsWin32 dla adaptera.
- [x] `tests/MediaStation.Core.Tests/SupervisorRunTests.cs` -- `FakeHandoff` z fałszywym nowym supervisorem (event po N krokach albo nigdy, koniec z kodem, odmowa breakaway, licznik `Kill`); `CountingTimeProvider` liczy timery `HandoffObservationPoll` osobno, żeby `SettleTimer` czekał tylko na backoff. Przypadki: wiersze handoffu z I/O Matrix (sukces z `breakaway: true` w dzisiejszym teście, event po 5 s, `newSupervisorExited` z kodem 10, `newSupervisorTimeout` bez kill przed 30 s i z kill w 30 s, odmowa breakaway z kodem nowego jako kodem przebiegu). -- kryteria 2, 3, 4.
- [x] `tests/MediaStation.Core.Tests/SupervisorRunProbationTests.cs` -- teoria z l. 300 tylko dla `noExe`, `sameVersion`, `noTaskName`; nowa teoria dla czterech przejściowych powodów (okres próbny trwa, drugi `superviseRollback` po następnym nieudanym starcie, `failedStarts` = 3); sukces rollbacku ma `breakaway`. -- AD-17 „Błąd rollbacku”.
- [x] `tests/MediaStation.Core.Tests/RollbackPolicyTests.cs` -- przejściowy błąd: `IsActive` true, następne `OnFailedStart` to `RollBack(…, 3)`, termin gotowości dalej jest.
- [x] `tests/MediaStation.App.Tests/SupervisorHandoffPlatformTests.cs` -- dane startu: flaga breakaway jest przy `breakaway: true` i nie ma jej przy zwykłym starcie, `CREATE_UNICODE_ENVIRONMENT`, `inheritHandles` false, exe i katalog, środowisko bez zmiennej (inne zmienne zostają), cytowanie (ścieżka ze spacją, pusty argument, cudzysłów, końcowy `\`). `StartSupervisor` z fałszywym starterem: pierwsza próba z flagą; starter, który na nią rzuca `Win32Exception(5)`, dostaje drugą próbę bez flagi, a wynik ma `Breakaway` false i `BreakawayRefusedError` 5; inny kod błędu nie daje drugiej próby. `ReadyEventExists`: true dla istniejącego eventu z unikalnym pid, false po jego zamknięciu. Integracja bez okna: `Start` na danych bez breakaway dla `cmd.exe /c exit 7` z dodanym `CREATE_NO_WINDOW` daje kod 7 przez `WaitForExitAsync` i `HasExited` true; te same dane z breakaway dają start albo `Win32Exception` z kodem 5 (job hosta testów może odmówić). -- kryterium 1, 4.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-356 i DW-357: `status: done` i linia `Update` (data, `(auto)`, Dev 14.2, maszyna, commit), CRLF.
- [x] ten plan -- `## Implementation Notes` (maszyna, decyzje, odstępstwa), `## Verification` z każdą komendą, kodem wyjścia i commitem.

**Acceptance Criteria:**
- Given `SupervisorHandoffPlatform` z fałszywym starterem, when `StartSupervisor` startuje nowego supervisora, then pierwsza próba ma dane z `CREATE_BREAKAWAY_FROM_JOB` i bez `MEDIASTATION_SUPERVISOR_PID`, a tylko odmowa z kodem 5 daje jedną drugą próbę bez flagi (kryterium 1, DW-356).
- Given handoff po kodzie 15 i nowy supervisor z breakaway albo po odmowie, when handoff się kończy, then wpis `superviseHandoff` ma `breakaway: true` albo `false`, a po odmowie jest `superviseBreakawayRefused {win32Error: 5}`, `superviseHandoffWaiting` i kod przebiegu to kod nowego (kryterium 1).
- Given nowy supervisor, który kończy się kodem 10 przed eventem albo nie daje eventu w 30 s, when `RunAsync` biegnie, then przebieg nie kończy się kodem 0, zadanie wraca na bieżącą wersję, jest `superviseHandoffFailed` z `newSupervisorExited` albo `newSupervisorTimeout` i bieżąca wersja startuje znów po backoffie (kryterium 2, DW-357).
- Given nowy supervisor żywy z eventem, when handoff się kończy, then kod to 0, a kolejność wpisów i pola `superviseTaskRepointed` i `superviseHandoff` są jak dziś, plus `breakaway` (kryterium 3).
- Given kod z bazy `43bda907`, when nowe testy sukcesu z breakaway, `newSupervisorExited` i `newSupervisorTimeout` biegną na nim, then padają (kryterium 4; dowód w `## Verification`).

## Implementation Notes

Maszyna: UM760 (`MEDIASTATION`, board `F7BSI`, model `EliteMini Series`), sprawdzona 2026-11-29 poleceniem z AGENTS.md. Baza `43bda907a27ae914d4d51309245a14dc449e63b6` jest przodkiem HEAD. Kod w commicie `a64a7a50`.

Zmiany:
- `src/MediaStation.Core/Supervise/SupervisorRun.cs`: port `IHandoffPort.StartSupervisor` zwraca `INewSupervisor`; nowe `ReadyEventExists`. `SwitchAsync` (repoint, start, obserwacja) obsługuje handoff i rollback. `ObserveAsync` co 250 ms sprawdza event, potem koniec procesu, a po 30 s zabija tylko proces nowego. Porażka cofa zadanie (`RestoreTask`). `EndAfterSwitchAsync`: po breakaway kod 0, po odmowie `superviseHandoffWaiting` i kod nowego. `TryHandoffAsync` i `TryRollbackAsync` są `async` i zwracają kod przebiegu albo `null`.
- `src/MediaStation.Core/Supervise/RollbackPolicy.cs`: `OnRollbackFailed(reason)`; cztery przyczyny przejściowe zostawiają okres próbny, licznik stoi na limicie (`Math.Min`).
- `src/MediaStation.App/Supervise/NewSupervisorProcess.cs` (nowy): `SupervisorStart.CreateSpec` (czysta funkcja: wiersz poleceń jak `ArgumentList`, flagi, środowisko bez `MEDIASTATION_SUPERVISOR_PID`), `Start` przez `CreateProcess`, adapter `NewSupervisorProcess` z uchwytem procesu.
- `src/MediaStation.App/Supervise/SupervisorHandoffPlatform.cs`: starter wstrzykiwany; breakaway, przy kodzie 5 jeden zwykły start (`BreakawayRefusedSupervisor`); `ReadyEventExists`. `SuperviseMode.cs` bez zmian: konstruktor platformy ma drugi parametr opcjonalny.
- `NativeMethods.txt` (App i App.Tests) i `MediaStation.App.Tests.csproj` (link do nowego pliku, bo testy kompilują pliki App przez link).

Decyzje i odstępstwa (2026-11-29 (auto), Dev 14.2):
- Nowe testy Core są w nowym pliku `SupervisorRunHandoffTests.cs` (część klasy `SupervisorRunTests`), nie w `SupervisorRunTests.cs`. Powód: plik ma już 700 linii. Teoria przejściowych błędów rollbacku też jest tam, a nie w `SupervisorRunProbationTests.cs`; ten plik zachował teorię dla `noExe`, `sameVersion`, `noTaskName`.
- Kod `INewSupervisor.Kill`: `TerminateProcess` z kodem 1 (uchwyt z `CreateProcess` ma pełne prawa).
- Wpis porażki ma `supervisorPid` nowego; `exitCode` tylko przy `newSupervisorExited` (D7). Wpis `superviseRollbackFailed` dostaje te same pola.
- `CountingTimeProvider` liczy timery kroku obserwacji osobno (`PollTimersCreated`) i ma `AdvancePollsAsync`, żeby test nie wyprzedzał kodu.
- Zdarzenie `superviseHandoffWaitFailed` (D6) jest `error`, kod 1.
- Ryzyko przyjęte: zachowanie `CREATE_BREAKAWAY_FROM_JOB` w prawdziwym jobie zadania sprawdza dopiero odbiór epiki na UM760; test z `CreateProcess` przyjmuje start albo błąd 5.

## Plan Change Log

Brak zmian planu. Nie było pętli `bad_plan`.

## Review Triage Log

### 2026-11-29 — Review pass
- verdicts: 33 findings — high 0, medium 2, low 23, false 7, maybe-false 1
- findings:
  - `[low]` `[reject]` Blind: anulowanie podczas obserwacji zostawia zadanie na niesprawdzonej wersji — jedyny wywołujący (`SuperviseMode`) używa `CancellationToken.None`; poprawka dodaje gałąź w ścieżce nieosiągalnej w produkcji.
  - `[low]` `[reject]` Blind: nieudany `Kill` liczy się jako cofnięty handoff — wiersz macierzy I/O mówi dokładnie to („błąd kill: warn, dalej ta sama droga”); intencja to wyklucza.
  - `[low]` `[reject]` Blind: wyścig `Kill` i dziecko nowego supervisora — okno to mikrosekundy po 30 s bez eventu; poprawka (drugi odczyt eventu) dodaje gałąź.
  - `[false]` `[reject]` Blind: czekanie starego po odmowie breakaway tworzy łańcuch — AD-17 przyjmuje to wprost („stary czeka na koniec nowego”); to zgodne z intencją.
  - `[low]` `[reject]` Blind: brak limitu ponowień rollbacku — AD-17 i wiersz macierzy każą ponawiać po następnym nieudanym starcie; plan odrzucony (`noExe`) kończy okres próbny, a każde ponowienie kosztuje pełny backoff.
  - `[low]` `[reject]` Blind: powody jako napisy w `IsTransientFailure` — brak nazwanej szkody dziś; stałe wspólne dodałyby publiczną powierzchnię.
  - `[low]` `[patch]` Blind: słabsze asercje rollbacku po zmianie testu — dopisano w teorii asercję cofnięcia zadania na bieżącą wersję (0 dla `taskRepointFailed`, 2 dla pozostałych).
  - `[low]` `[reject]` Blind: `ERROR_ACCESS_DENIED` z innej przyczyny gubi pierwszy błąd — drugi start daje ten sam kod; strata informacji znikoma.
  - `[false]` `[reject]` Blind: brak sygnału dla operatora i dokumentacji — wpisy są w AD-17; `tools/` zakazane planem.
  - `[low]` `[reject]` Blind: błąd czekania daje kod 1 i zabija zdrowego nowego — decyzja D6 planu.
  - `[low]` `[reject]` Blind: za mało walidacji `CreateSpec` — wywołujący zawsze daje katalog z planu; limit 32 767 znaków nieosiągalny.
  - `[low]` `[reject]` Blind: higiena testów (wyciek eventu, `cmd.exe`, 250 ms) — testy bez okien i bez pierwszego planu; backoff zaczyna się od 1000 ms, więc 250 ms nie zderza się.
  - `[false]` `[reject]` Blind: brak testu kolejności w prawdziwym adapterze — kolejność jest w Core i ma testy z fałszywym portem; adapter `ReadyEventExists` ma test z prawdziwym eventem.
  - `[low]` `[reject]` Edge: skok zegara ściennego w oknie 30 s — decyzja D2 (jak `ReadinessDeadline`); skok trwa rzadko.
  - `[low]` `[reject]` Edge: błąd `Kill`, gdy proces żyje — jak wiersz macierzy; patrz Blind 2.
  - `[low]` `[reject]` Edge: wyścig `Kill` i event — patrz Blind 3.
  - `[low]` `[reject]` Edge: anulowanie w `SwitchAsync` — patrz Blind 1.
  - `[false]` `[reject]` Edge: powtórny zapis listy odrzuconych — `RejectedVersions.Add` nie dubluje wpisu (`Contains`), więc lista się nie zmienia.
  - `[low]` `[reject]` Edge: wieczny cykl rollbacku — patrz Blind 5.
  - `[false]` `[reject]` Edge: uchwyty standardowe nowego procesu — `Process.Start` bez przekierowania też ich nie dziedziczy, a supervisor jest `WinExe`.
  - `[low]` `[reject]` Edge: pusty katalog roboczy — patrz Blind 11.
  - `[low]` `[reject]` Edge: `STILL_ACTIVE` w `ExitCode` — interfejs mówi „ważne, gdy `HasExited`”; jedyny wywołujący sprawdza to najpierw.
  - `[maybe-false]` `[defer]` Edge: odmowa dostępu przy otwarciu eventu czytana jako brak — nie ma dowodu, że ACL odmawia; rozstrzyga żywy przebieg na UM760 albo otwarcie z prawem `Synchronize`. Wpis w `deferred`.
  - `[low]` `[patch]` Edge: usunięta asercja cofnięcia zadania w rollbacku — ta sama łata co Blind 7.
  - `[low]` `[reject]` Edge: teoria przejściowych błędów w innym pliku niż w planie — opisane w Implementation Notes; bez skutku dla kodu.
  - `[false]` `[reject]` Edge: `deferred-work.md` nie ma w diffie — wpisy DW-356 i DW-357 są w osobnym commicie planu i rejestru po commicie kodu.
  - `[medium]` `[patch]` Gap: odwzorowanie środowiska, katalogu i argumentów w prawdziwym `CreateProcess` nieobserwowane — dopisano test `The_new_process_gets_the_environment_the_folder_and_the_arguments_of_the_spec_and_not_the_supervisor_variable` (plik `.cmd` sprawdza katalog, zmienną, brak zmiennej supervisora i argument).
  - `[low]` `[reject]` Gap: flaga breakaway nie jest obserwowana na poziomie Win32 — linia `(PROCESS_CREATION_FLAGS)spec.CreationFlags` przekazuje flagi bez zmian; test z jobem wymagałby wsadzenia hosta testów do jobu. Droga w prawdziwym jobie idzie do odbioru epiki (Live `not-applicable`).
  - `[medium]` `[patch]` Gap: prawdziwy `Kill` bez testu — dopisano `Kill_ends_only_the_process_of_the_handle_and_the_handle_gives_its_exit_code` (proces `cmd /c ping`, `Kill`, kod 1, `HasExited`).
  - `[low]` `[patch]` Gap: anulowanie podczas czekania na nowego w jobie bez testu — dopisano `Cancelling_while_the_run_waits_for_a_new_supervisor_that_stayed_in_the_job_ends_it_by_the_cancellation_and_not_as_a_failed_wait`.
  - `[low]` `[reject]` Intent: powierzchnia Win32 (job, event prawdziwego supervisora) poza testami — kontrole na żywo wyłączone; punkty Live idą do odbioru epiki. Patrz Gap 2.
  - `[false]` `[reject]` Intent: pole `breakaway` znaczy „flaga przyjęta”, nie „proces poza jobem” — wiersz macierzy mówi „start z flagą”; diff zgodny z macierzą.
  - `[low]` `[reject]` Intent: `Id`, `Breakaway` i `Dispose` poza `try` — adapter nie rzuca w tych miejscach; poprawka dodaje osłony bez nazwanej szkody.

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

**Wyniki (Dev 14.2, 2026-11-29 (auto), ran on UM760: MEDIASTATION, F7BSI, EliteMini Series):**
- `git merge-base --is-ancestor 43bda907a27ae914d4d51309245a14dc449e63b6 HEAD` -- exit 0 (przed pracą, HEAD `9e6d41c2`).
- `dotnet build MediaStation.slnx` -- exit 0, 0 błędów, bez nowych ostrzeżeń (5 starych ostrzeżeń w `tests/MediaStation.App.Tests`: `ApplyVersionRequestWatcherTests`, `PointerInputTests`, `ReadinessSignalTests`; żadne z plików tego wpisu).
- `dotnet test --filter "Category!=Desktop"` -- dwa przebiegi: pierwszy przed łatami z przeglądu (5413 testów, exit 0), drugi po łatach, na drzewie z commitu `a64a7a50` (5416 testów, 0 błędów, 0 pominiętych, exit 0). Łaty zmieniły tylko testy. Nowe testy: `SupervisorRunHandoffTests` (wiersze handoffu z I/O Matrix i teoria czterech przejściowych powodów rollbacku), `RollbackPolicyTests` (powody odrzucone i przejściowe), `SupervisorHandoffPlatformTests` (dane startu, kolejność prób, event, prawdziwy `CreateProcess`, `Kill`, środowisko i katalog). Bez testów `Category=Desktop`. DW-348 nie wystąpił.
- Dowód „pada przed poprawką”: `git worktree add --detach <tmp> 43bda907a27ae914d4d51309245a14dc449e63b6`, skopiowane `SupervisorRunTests.cs`, `SupervisorRunHandoffTests.cs`, `SupervisorRunProbationTests.cs`, `RollbackPolicyTests.cs`, potem `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop" -p:SkipWebBuild=true` -- exit 1: kompilacja pada (`CS0738`, `CS0246 INewSupervisor`), bo port bazy zwraca `int` i nie zna `INewSupervisor`; testy sukcesu z `breakaway`, `newSupervisorExited` i `newSupervisorTimeout` nie mogą więc przejść na kodzie z bazy (plan dopuszcza „nie kompilują się”). Worktree usunięty: `git worktree remove --force`.
- `git diff --stat 43bda907a27ae914d4d51309245a14dc449e63b6 -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- 4 wstawienia, 2 usunięcia (CRLF zachowany).

**Live (not-applicable: live checks off) -- wynik:** oba punkty `not-applicable`, powód `live checks off`; idą do odbioru epiki na UM760.

**Manual checks (if no CLI):**
- DW-356 i DW-357: `status: done` i nowa linia `Update`.

**Live (not-applicable: live checks off):**
- Bieg H `tools/check-supervise.ps1` (nowy supervisor żyje 30 s po końcu starego, pole `breakaway` w logu): `not-applicable`, powód `live checks off`; idzie do odbioru epiki na UM760.
- Prawdziwa aktualizacja z wydania przez zadanie `MediaStation` (droga `breakaway: true` albo `superviseBreakawayRefused` i `superviseHandoffWaiting`): `not-applicable`, powód `live checks off`; idzie do odbioru epiki na UM760.

## Auto Run Result

Status: ready-for-dev (halt po planowaniu, `14.2 full. Halt after planning.`). Plan napisał `bmad-build-auto` 2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), na bazie `43bda907a27ae914d4d51309245a14dc449e63b6`. Bez zmian kodu. Sygnał gotowości nie dotyka `Orchestrator.Startup.cs` (D3), więc brak konfliktu z 14.13.

Status: built (Dev 14.2, 2026-11-29 (auto), ran on UM760: MEDIASTATION, F7BSI, EliteMini Series). Baza `43bda907a27ae914d4d51309245a14dc449e63b6`; kod w commicie `a64a7a50`, plan i rejestr w następnym commicie.

- Zmiana: handoff i rollback startują nowego supervisora przez `CreateProcess` z `CREATE_BREAKAWAY_FROM_JOB` (przy kodzie 5 jeden zwykły start, wpis `superviseBreakawayRefused`, czekanie starego i jego kod z `superviseHandoffWaiting`). Potem stary czeka do 30 s na event `Local\MediaStation.Ready.<pid nowego>`. Koniec nowego przed eventem albo brak eventu w 30 s cofa zadanie i restartuje bieżącą wersję zamiast kodu 0. Przejściowy błąd rollbacku zostawia okres próbny.
- Pliki: `SupervisorRun.cs`, `RollbackPolicy.cs`, `NewSupervisorProcess.cs` (nowy), `SupervisorHandoffPlatform.cs`, dwa `NativeMethods.txt`, `MediaStation.App.Tests.csproj`, testy (`SupervisorRunHandoffTests.cs` nowy, `SupervisorRunTests.cs`, `SupervisorRunProbationTests.cs`, `RollbackPolicyTests.cs`, `SupervisorHandoffPlatformTests.cs`), `deferred-work.md` (DW-356, DW-357 `done`).
- Przegląd (`thorough`, cztery soczewki): 33 uwagi — wysokich 0, średnich 2, niskich 23, fałszywych 7, niepewnych 1. Łaty: 4 wpisy (dwa średnie: test środowiska i katalogu w prawdziwym `CreateProcess`, test prawdziwego `Kill`; dwa niskie: asercja cofnięcia zadania w rollbacku, test anulowania podczas czekania). Odroczone: 1 (`ReadyEventExists` przy odmowie dostępu, niezweryfikowane, medium). Odrzucone: 28, powody w `## Review Triage Log`.
- `followup_review_recommended: true`. Powód: dwa wpisy `medium` zostały załatane (zasada: dwa i więcej). Niezweryfikowane ryzyko: działanie `CREATE_BREAKAWAY_FROM_JOB` i odmowy w prawdziwym jobie zadania oraz `ReadyEventExists` przy ACL prawdziwego eventu; testy używają `cmd.exe` i fałszywych portów, a kontrole na żywo są wyłączone.
- Weryfikacja: build, `dotnet test --filter "Category!=Desktop"` (5416 testów, 0 błędów), dowód „pada przed poprawką” (kompilacja bazy pada) — szczegóły w `## Verification`.
- Ryzyka: patrz wyżej; pierwsza aktualizacja z wersji starszej niż 14.2 idzie starą drogą (AD-17, ryzyko przyjęte). Odbiór epiki na UM760 sprawdza drogę z prawdziwym jobem (`breakaway` w logu).

## Independent review

Review 14.2, 2026-11-29 (auto), `bmad-review` (soczewki: adversarial, edge-case-hunter, verification-gap; każda w osobnym subagencie, bez wglądu w sekcję przeglądu planu), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Diff `43bda907..d4174ece` (`src`, `tests`). Brane pod uwagę też: `CREATE_BREAKAWAY_FROM_JOB` w prawdziwym jobie zadania, `ReadyEventExists` przy ACL prawdziwego eventu, AD-17 jako wiążąca. Wynik: 26 uwag (adversarial 15, edge 7, gap 4); łaty 4, odroczone 3, odrzucone pozostałe. Zgodność z AD-17 potwierdzona (adversarial 15), poza dwoma punktami niżej.

**Łaty (commit `ade64528`):**
- `[patch]` adversarial 3, adversarial 12, edge 1, edge 2, gap 2: `ReadyEventExists` czytał `UnauthorizedAccessException` (event jest, ACL odmawia `Modify`) jako brak eventu, więc żywy nowy supervisor ginąłby po 30 s. Teraz odmowa dostępu to `true`: istnienie eventu jest dowodem (AD-17). Nowy test `A_readiness_event_whose_acl_refuses_the_open_still_counts_as_there` (event z ACL tylko `Synchronize`; test sprawdza też, że `TryOpenExisting` rzuca). Ta łata zamyka uwagę z `deferred` we frontmatterze planu. Otwarcie przez `OpenEvent(SYNCHRONIZE)` (edge 2) niepotrzebne: odmowa i tak znaczy „jest”.
- `[patch]` gap 3: gałąź „start rzuca” w rollbacku zwraca kod nowego supervisora po odmowie breakaway, a nie 0; bez testu. Nowy test `A_rollback_after_three_starts_that_throw_with_a_refused_breakaway_waits_for_the_new_supervisor_and_ends_with_its_code`.
- `[patch]` gap 4: przejściowy błąd rollbacku z gałęzi „start rzuca” bez testu. Nowy test `A_transient_rollback_failure_after_starts_that_throw_keeps_the_probation_and_the_next_throwing_start_rolls_back_again` (dwa `superviseRollbackFailed` `startFailed`, `failedStarts` [3, 3], bez `superviseProbationEnded`).
- `[patch]` adversarial 13: test `Kill` zabijał `cmd.exe`, a `ping` zostawał. Test startuje teraz `PING.EXE` wprost.

**Odroczone (`deferred-work.md`):**
- `[defer]` adversarial 1, adversarial 15 (luka): przeglądarki i Moonlight starego dziecka zostają w jobie instancji po handoffie z breakaway — DW-392. Nie regresja (przed 14.2 tak samo); rozstrzyga odbiór UM760, decyzja dla AD-17.
- `[defer]` adversarial 9: brak czasu do dowodu życia w logu (zapas względem 30 s) — DW-393. Nowe pole wymaga AD-17; plan zabrania zmian udanego handoffu poza `breakaway`.
- `[defer]` adversarial 14: `NamedReadinessEvent` bez `createdNew` (pid użyty ponownie) — DW-394. Poza plikami planu, rzadkie.

**Odrzucone (powód):**
- adversarial 2, edge 4: wyścig event/`Kill` w terminie. Każdy krok sprawdza event tuż przed terminem (kolejność AD-17), okno to mikrosekundy; ten sam wynik co w triage planu (Blind 3).
- edge 3: `Kill` rzuca, gdy proces żyje. `TerminateProcess` na uchwycie z pełnymi prawami z `CreateProcess` nie pada na żywym procesie; wiersz macierzy I/O każe iść dalej tą samą drogą.
- adversarial 4: kod 5 nie zawsze z breakaway (ACL pliku, AppLocker). Wtedy zwykły start też daje 5 i jest `startFailed`; ścieżka czekania zachodzi tylko, gdy zwykły start się udał, czyli odmowa była od joba.
- adversarial 5, edge 5: po odmowie i nieudanym zwykłym starcie ginie pierwszy błąd. Macierz I/O: „zwykły start też pada: `startFailed` jak dziś”; drugi błąd jest przyczyną operacyjną, test `…other error…` to przypina.
- adversarial 6: łańcuch czekających supervisorów po odmowie breakaway. AD-17 przyjmuje to wprost („stary czeka na koniec nowego”, sprzątanie pomija zajęty katalog).
- adversarial 7: brak limitu ponowień rollbacku. AD-17 „Błąd rollbacku” każe ponawiać po każdym nieudanym starcie; każde ponowienie kosztuje pełny backoff.
- adversarial 8: powody jako napisy. Brak nazwanej szkody dziś; nowe testy przypinają cztery powody przez obie gałęzie.
- adversarial 10: wyciek uchwytu przy `checked((int)dwProcessId)` i `ProcessWaitHandle` bez `DangerousAddRef`. Pid Windows mieści się w `int`; `Dispose` biegnie po `Unregister`, w jednym przepływie, bez współbieżnego `HasExited`.
- adversarial 11, gap 1: prawdziwy breakaway nie jest obserwowany w teście. AD-17 „Ryzyko przyjęte” i plan (Live `not-applicable`) kierują to do odbioru epiki na UM760; test z jobem wymaga wsadzenia hosta testów albo procesu pomocniczego do joba.
- edge 6: anulowanie podczas czekania po odmowie bez wpisu. Jedyny wywołujący (`SuperviseMode`) daje `CancellationToken.None`.
- edge 7: `Breakaway` z flagi, nie ze sprawdzenia joba. Udany `CreateProcess` z `CREATE_BREAKAWAY_FROM_JOB` znaczy proces poza jobem (także przy jobach zagnieżdżonych, wtedy odmowa daje 5); `IsProcessInJob` nie dodałby informacji.

**Weryfikacja (ran on UM760, 2026-11-29):**
- `git merge-base --is-ancestor 43bda907a27ae914d4d51309245a14dc449e63b6 HEAD` -- exit 0.
- Testy celowane: `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~SupervisorRun"` -- 84, 0 błędów; `dotnet test --project tests/MediaStation.App.Tests --filter "FullyQualifiedName~SupervisorHandoffPlatform"` -- 27, 0 błędów.
- Kontrola scalenia `dotnet test --filter "Category!=Desktop"` (raz, na drzewie commitu `ade64528`) -- 5419 testów, 0 błędów, 0 pominiętych, exit 0. DW-348 nie wystąpił.
- Gałąź nie zmienia `web/` ani `tools/`, więc inne kontrole scalenia nie dotyczą.
- Live: oba punkty `not-applicable`, powód `live checks off`.
