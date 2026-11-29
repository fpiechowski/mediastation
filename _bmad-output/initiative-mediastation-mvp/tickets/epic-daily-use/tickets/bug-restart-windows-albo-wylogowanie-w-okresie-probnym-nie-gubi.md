---
id: 3
type: bug
title: "Restart Windows albo wylogowanie w okresie próbnym nie gubi drogi powrotu (DW-328)"
parent: epic-daily-use
covers: [CAP-12]
after: [1, 2]
refined: true
hitl: false
risk: medium
---

# Restart Windows albo wylogowanie w okresie próbnym nie gubi drogi powrotu (DW-328)

## Description

DW-328 (severity low, skutek dla Elizy duży: zła wersja restartuje się bez końca). Okres próbny ma dziś tylko supervisor z flagą `--rollback-to` (`RollbackPolicy.cs:26-83`, `CompositionRoot.cs:131-135`), a akcja zadania ma samo `--supervise`, więc restart Windows albo wylogowanie między handoffem a pierwszą gotowością daje supervisora bez okresu próbnego. Wpis buduje decyzję (3) wpisu 1 z AD-17: stan próby, który przeżywa restart (wersja powrotu i licznik nieudanych startów), czytany przez supervisora z zadania, kasowany przy pierwszej gotowości, z regułą dla stanu nieczytelnego. Po restarcie w okresie próbnym trzeci nieudany start daje rollback jak dziś.

## Requirements

Verify: Na bieżącej maszynie `dotnet test --filter "Category!=Desktop"` przechodzi, z nowymi testami w `RollbackPolicyTests` i `SupervisorRunTests` (fałszywe `FakeLauncher`, `FakeFolders`, `FakeRejected`, `FakeTimeProvider`), które padają na kodzie przed poprawką: supervisor startowany z samym `--supervise` przy zapisanym stanie próby kontynuuje okres próbny z tym samym licznikiem i po trzecim nieudanym starcie robi rollback do wersji powrotu; pierwsza gotowość kończy okres próbny i usuwa stan próby; stan nieczytelny daje zachowanie z AD-17 i wpis w logu; supervisor bez stanu próby działa jak dziś. Restart Windows na UM760 w okresie próbnym: `not-applicable`, powód `live checks off`; idzie do odbioru na UM760. DW-328 dostaje `status: done`.

1. **Okres próbny przeżywa restart**
   **Given** handoff na nową wersję, a ta wersja nie zgłosiła jeszcze gotowości
   **When** Windows się restartuje albo użytkownik się wylogowuje, a zadanie startuje supervisora z samym `--supervise`
   **Then** supervisor czyta stan próby z decyzji (3) wpisu 1 i kontynuuje okres próbny z tą samą wersją powrotu i tym samym licznikiem nieudanych startów
2. **Rollback po restarcie**
   **Given** kryterium 1
   **When** nowa wersja trzeci raz z rzędu nie zgłasza gotowości
   **Then** supervisor robi rollback do wersji powrotu tym samym handoffem co dziś, a zła wersja trafia na listę odrzuconych
3. **Gotowość kończy próbę**
   **Given** zapisany stan próby
   **When** dziecko zgłasza pierwszą gotowość
   **Then** okres próbny się kończy, a stan próby znika, więc następny restart Windows nie zaczyna próby od nowa
4. **Stan nieczytelny**
   **Given** stan próby, którego nie da się przeczytać
   **When** supervisor startuje
   **Then** zachowuje się według reguły z decyzji (3) wpisu 1 i loguje powód; supervisor bez stanu próby działa jak dziś

Żywy przebieg tej ścieżki ma w planie `not-applicable` z powodem `live checks off` i idzie do odbioru epiki na UM760.

## Boundaries

- Must not change: dobra wersja po rollbacku nie wraca do złej (nowy supervisor bez okresu próbnego).
- Must not change: sprzątanie katalogów wersji po pierwszej gotowości.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-daily-use/epic-daily-use.md
- ../../src/MediaStation.Core/Supervise/RollbackPolicy.cs
- ../../src/MediaStation.Core/Supervise/SupervisorRun.cs
- ../../src/MediaStation.App/CompositionRoot.cs (gałąź `StartDecision.Supervise`)
- architecture-mediastation/architecture-mediastation.md, AD-17 („Gotowość”, okres próbny)
- deferred-work.md, DW-328

## Notes

- Decision: pełne kryteria napisane przy cięciu epic-daily-use (2026-11-29 (auto), Sofia, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)), bo bug wymaga ich przed startem.
