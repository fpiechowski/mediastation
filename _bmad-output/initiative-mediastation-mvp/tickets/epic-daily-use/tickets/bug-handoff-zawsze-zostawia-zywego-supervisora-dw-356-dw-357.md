---
id: 2
type: bug
title: "Handoff zawsze zostawia żywego supervisora (DW-356, DW-357)"
parent: epic-daily-use
covers: [CAP-12]
after: [1]
refined: true
hitl: false
risk: high
---

# Handoff zawsze zostawia żywego supervisora (DW-356, DW-357)

## Description

DW-356, DW-357 (severity medium). Dziś `SupervisorHandoffPlatform.StartSupervisor` (`src/MediaStation.App/Supervise/SupervisorHandoffPlatform.cs:76-101`) startuje nowego supervisora przez `Process.Start` bez breakaway z joba zadania, więc nowy może zginąć razem z instancją zadania (DW-356). `SupervisorRun.TryHandoff` (`src/MediaStation.Core/Supervise/SupervisorRun.cs:512-555`) zwraca sukces, gdy `StartSupervisor` da pid, a cofa zadanie tylko przy wyjątku, więc śmierć nowego supervisora zaraz po starcie zostawia zadanie na nowej wersji bez nadzorcy, a stary kończy się kodem 0 (DW-357; także nowa wersja, która kończy się kodem 10 przed `RunAsync`, `CompositionRoot.cs:93-99`). Wpis buduje decyzje (1) i (2) wpisu 1 z AD-17: start nowego supervisora, który przeżywa koniec starego, i obserwację nowego w `TryHandoff` z cofnięciem zadania na bieżącą wersję i restartem tej wersji przy wczesnej śmierci. Udany handoff, rollback po 3 nieudanych startach i adopcja żywych aplikacji się nie zmieniają.

## Requirements

Verify: Na bieżącej maszynie `dotnet test --filter "Category!=Desktop"` przechodzi, z nowymi testami, które padają na kodzie przed poprawką: w `SupervisorRunTests` (fałszywy `FakeHandoff` i `FakeTimeProvider`) nowy supervisor, który kończy się w oknie obserwacji z AD-17, daje cofnięcie zadania na bieżącą wersję, wpis `superviseHandoffFailed` z nowym powodem i restart bieżącej wersji, bez kodu 0 starego supervisora; nowy supervisor żywy po oknie daje dzisiejszy udany handoff. W `SupervisorHandoffPlatformTests` dane startu nowego supervisora mają sposób startu z decyzji (1) wpisu 1 (np. flaga breakaway). Gdy wpis zmienia `tools/check-supervise.ps1`: jego `-SelfTest` w 5.1 i 7 oraz `tools/run-all-check-selftests.ps1` i kontrole modułu z merge_checks, każdy kod 0. Bieg H `tools/check-supervise.ps1` i prawdziwa aktualizacja z wydania: `not-applicable`, powód `live checks off`; idą do odbioru na UM760. DW-356 i DW-357 dostają `status: done`.

1. **Nowy supervisor przeżywa koniec starego**
   **Given** handoff na nową wersję po kodzie 15 dziecka
   **When** stary supervisor startuje nowego i się kończy, także gdy Task Scheduler kończy instancję zadania razem z jej jobem
   **Then** nowy supervisor startuje sposobem z decyzji (1) wpisu 1 i nie należy do joba instancji zadania (DW-356)
2. **Wczesna śmierć nowego supervisora nie zostawia zadania bez nadzorcy**
   **Given** handoff przepiął zadanie na nową wersję i wystartował nowego supervisora
   **When** nowy supervisor kończy się w oknie obserwacji z decyzji (2) wpisu 1, także kodem 10 przed `RunAsync` bez logu
   **Then** stary supervisor cofa akcję zadania na bieżącą wersję, loguje `superviseHandoffFailed` z nowym powodem i restartuje bieżącą wersję z backoffem, zamiast kończyć się kodem 0 (DW-357)
3. **Udany handoff bez zmian**
   **Given** nowy supervisor żyje po oknie obserwacji
   **When** handoff się kończy
   **Then** stary supervisor kończy się kodem 0, a wpisy `superviseTaskRepointed` i `superviseHandoff` są takie jak dziś
4. **Testy pokrywają obie drogi**
   **Given** testy .NET z fałszywym `FakeHandoff`, `FakeLauncher` i `FakeTimeProvider`
   **When** działa `dotnet test --filter "Category!=Desktop"`
   **Then** `SupervisorRunTests` ma przypadki z kryteriów 2 i 3, `SupervisorHandoffPlatformTests` sprawdza dane startu z kryterium 1, a przypadki 1 i 2 padają na kodzie przed poprawką

Żywy przebieg tej ścieżki ma w planie `not-applicable` z powodem `live checks off` i idzie do odbioru epiki na UM760.

## Boundaries

- Must not change: rollback po 3 nieudanych startach w okresie próbnym i adopcja żywych aplikacji po handoffie.
- Must not change: `--apply-version` i jego kody wyjścia (0, 16).

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-daily-use/epic-daily-use.md
- ../../src/MediaStation.Core/Supervise/SupervisorRun.cs (`TryHandoff`, `Switch`)
- ../../src/MediaStation.App/Supervise/SupervisorHandoffPlatform.cs (`StartSupervisor`)
- architecture-mediastation/architecture-mediastation.md, AD-17 (handoff)
- deferred-work.md, DW-356, DW-357

## Notes

- Decision: pełne kryteria napisane przy cięciu epic-daily-use (2026-11-29 (auto), Sofia, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)), bo bug wymaga ich przed startem.
