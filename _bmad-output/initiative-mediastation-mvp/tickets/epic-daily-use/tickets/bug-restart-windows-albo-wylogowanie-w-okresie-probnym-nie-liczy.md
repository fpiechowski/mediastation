---
id: 14
type: bug
title: "Restart Windows albo wylogowanie w okresie próbnym nie liczy się jako nieudany start (SessionEnding)"
parent: epic-daily-use
covers: [CAP-12]
after: []
refined: true
hitl: false
risk: medium
---

# Restart Windows albo wylogowanie w okresie próbnym nie liczy się jako nieudany start (SessionEnding)

## Description

Remediacja po retro epic-daily-use (B1). `src/` nie obsługuje końca sesji Windows (`SessionEnding`, `WM_QUERYENDSESSION`), a 14.3 zapisuje koniec dziecka bez gotowości w okresie próbnym jako nieudany start w `probation.json` (`SupervisorRun.cs:276-287`, `:583-592`). Wersja B z 2 nieudanymi startami i restart Windows w czasie startu 3 dają licznik 3, rollback i odrzucenie B w czasie zamykania sesji. To osłabia cel DW-328. Decision (2026-11-29 (auto), Sofia): sposób wykrycia to nowa reguła AD-17, więc Ticket Lead uruchamia najpierw sesję Winstona (`bmad-agent-architect`) w worktree wpisu; zmiana architektury idzie na `master` przez merge Epic Leada (wzór 14.1 i 14.12). Gdy Winston stwierdzi, że AD-17 wystarcza, zapisuje to w planie.

## Requirements

Verify: Na bieżącej maszynie `dotnet test --filter "Category!=Desktop"` przechodzi, raz, z nowymi testami z fałszywymi portami (fałszywe źródło końca sesji, `FakeTimeProvider`, fałszywy plik próby, fałszywe dziecko). Test daje czerwoną asercję na kodzie przed poprawką, nie sam błąd kompilacji (retro D6): gdy test wymaga nowego portu, na bazie stoi minimalna atrapa. Restart Windows na UM760: `not-applicable`, powód `live checks off`.

1. **Koniec sesji w okresie próbnym**
   **Given** okres próbny trwa, a plik próby ma licznik `failedStarts` = N
   **When** Windows sygnalizuje koniec sesji (restart albo wylogowanie), a dziecko kończy się bez gotowości
   **Then** licznik w pliku próby zostaje N, supervisor nie woła rollbacku ani odrzucenia, nie restartuje dziecka, a plik próby zostaje na dysku
2. **Wznowienie po restarcie**
   **Given** kryterium 1 i nowy start supervisora po restarcie Windows
   **When** supervisor czyta plik próby
   **Then** okres próbny się wznawia (`superviseProbationResumed`) z licznikiem N
3. **Koniec dziecka bez sygnału końca sesji**
   **Given** okres próbny trwa
   **When** dziecko kończy się bez gotowości i bez sygnału końca sesji
   **Then** to nieudany start jak dziś; trzeci daje rollback i odrzucenie wersji
4. **Koniec sesji po gotowości**
   **Given** dziecko zgłosiło gotowość
   **When** przychodzi sygnał końca sesji
   **Then** nic się nie zmienia w pliku próby ani w liście odrzuconych
5. **Dowód z asercji**
   **Given** testy kryteriów 1–4
   **When** uruchomisz je na kodzie przed poprawką
   **Then** kryterium 1 pada na asercji licznika (nie na błędzie kompilacji), a plan zapisuje nazwy czerwonych testów

## Boundaries

- Must not change: udany handoff, rollback po 3 nieudanych startach z innym powodem i adopcja żywych aplikacji.
- Must not change: wpisy logu `superviseProbationResumed` i `superviseProbationEnded` zostają.
- Gdy wykrycie wymaga nowej reguły, Winston zmienia tylko AD-17 (z datą i `(auto)`), nie inne decyzje.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-daily-use/epic-daily-use.md
- ../../src/MediaStation.Core/Supervise/SupervisorRun.cs (`OnFailedStart`, `TryRollbackAsync`)
- ../../src/MediaStation.Core/Supervise/ProbationFile.cs
- architecture-mediastation/architecture-mediastation.md, AD-17 („Plik próby”)
- tickets/epic-daily-use/epic-daily-use-retrospective.md, B1, RM1, D6
- deferred-work.md, DW-328

## Notes

- Decision: pełne kryteria napisane przy remediacji po retro (2026-11-29 (auto), Sofia, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)).
- Decision (2026-11-29 (auto), Winston, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): AD-17 nie wystarczało, więc ma nowy punkt „Koniec sesji Windows” (pod „Gotowość”). Plan i kod idą za tym punktem. Skrót:
  - Port `ISessionEndSignal` (Core) jako `SupervisorPorts.SessionEnd` z `SessionEndReason? Reason` (`Logoff` albo `Shutdown`; `null` przed sygnałem). Testy dają fałszywe źródło, które ustawia sygnał w dowolnej chwili przebiegu.
  - Adapter w App (`Platform/System`) subskrybuje `SystemEvents.SessionEnding` i `SystemEvents.SessionEnded` przed pierwszym startem dziecka. Ustawia też supervisorowi `SetProcessShutdownParameters(0x3FF, SHUTDOWN_NORETRY)` przez CsWin32, więc Windows pyta supervisora przed dzieckiem (`0x280`). Adapter nie rzuca i pisze `superviseShutdownOrder`, `superviseShutdownOrderFailed` albo `superviseSessionEndUnavailable`.
  - `RunAsync` czyta sygnał po końcu dziecka (przed handoffem i liczeniem), w gałęzi wyjątku startu i przed każdym startem dziecka. Po sygnale koniec bez gotowości nie jest nieudanym startem: bez `OnFailedStart`, bez `TryRollbackAsync`, bez handoffu, bez restartu; plik próby i lista odrzuconych bez zmian. Wpis `superviseSessionEnded {pid, exitCode, reason}`.
  - Gotowość, udany handoff i rollback po 3 nieudanych startach bez sygnału działają jak dziś. Po logowaniu okres próbny wznawia się z tym samym licznikiem (`superviseProbationResumed`).
  - Dziecko się nie zmienia. `VersionFolderStore.cs` poza zakresem.