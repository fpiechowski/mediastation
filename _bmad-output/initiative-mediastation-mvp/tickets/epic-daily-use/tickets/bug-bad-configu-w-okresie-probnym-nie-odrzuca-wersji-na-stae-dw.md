---
id: 4
type: bug
title: "Błąd configu w okresie próbnym nie odrzuca wersji na stałe (DW-376)"
parent: epic-daily-use
covers: [CAP-12]
after: [1, 3]
refined: true
hitl: false
risk: medium
---

# Błąd configu w okresie próbnym nie odrzuca wersji na stałe (DW-376)

## Description

DW-376 (severity medium). W okresie próbnym każdy koniec dziecka bez gotowości jest nieudanym startem, także kod 0, `AlreadyRunning` (3) i `ConfigInvalid` (6) (`SupervisorRun.cs:194-200`), a `Reject` (`:491-505`) jest jedynym zapisem `rejected-versions.json` i nic nie usuwa wpisu. Ręczne N+1 przy złym configu (np. zły `update.repo`) daje więc rollback i trwały wpis, a Updater już nigdy nie zaoferuje N+1. Wpis buduje decyzję (4) wpisu 1 z AD-17 (które kody wyjścia liczą się jako nieudany start i kiedy wpis listy odrzuconych znika).

## Requirements

Verify: Na bieżącej maszynie `dotnet test --filter "Category!=Desktop"` przechodzi, z nowymi testami w `SupervisorRunTests` i `RejectedVersionsTests`, które padają na kodzie przed poprawką: koniec dziecka z kodem wskazanym w AD-17 (co najmniej `ConfigInvalid`) w okresie próbnym nie zapisuje wersji do listy odrzuconych i daje zachowanie z AD-17; wersja, która nie startuje z innego powodu, dalej trafia na listę po 3 nieudanych startach; usunięcie wpisu z listy działa według reguły AD-17. Test Updatera albo Orchestratora pokazuje, że wersja usunięta z listy jest znów oferowana. Żywe N+1 przy złym configu: `not-applicable`, powód `live checks off`. DW-376 dostaje `status: done`.

1. **Kody wyjścia według AD-17**
   **Given** okres próbny nowej wersji
   **When** dziecko kończy się bez gotowości kodem, który decyzja (4) wpisu 1 wyłącza z nieudanych startów (co najmniej `ConfigInvalid` = 6)
   **Then** ten koniec nie liczy się do trzech nieudanych startów i nie zapisuje wersji do `rejected-versions.json`; supervisor robi to, co mówi AD-17
2. **Zła wersja dalej jest odrzucana**
   **Given** okres próbny
   **When** dziecko trzy razy z rzędu kończy się bez gotowości z innego powodu (wyjątek, inny kod, brak gotowości w 120 s)
   **Then** rollback i wpis na liście odrzuconych są takie jak dziś
3. **Wpis listy odrzuconych może zniknąć**
   **Given** wersja na liście odrzuconych
   **When** zachodzi warunek z decyzji (4) wpisu 1 (np. ręczne `--apply-version` tej wersji i jej gotowość)
   **Then** wpis znika z listy, a Updater znów oferuje tę wersję, gdy jest nowsza od bieżącej
4. **Testy**
   **Given** testy .NET z fałszywymi `FakeLauncher`, `FakeRejected` i `FakeTransport`
   **When** działa `dotnet test --filter "Category!=Desktop"`
   **Then** `SupervisorRunTests`, `RejectedVersionsTests` i `UpdaterTests` mają przypadki z kryteriów 1–3, a przypadki 1 i 3 padają na kodzie przed poprawką

Żywy przebieg tej ścieżki ma w planie `not-applicable` z powodem `live checks off` i idzie do odbioru epiki na UM760.

## Boundaries

- Must not change: zapis listy odrzuconych jest atomowy i leży w data root (AD-17).
- Must not change: Updater nie oferuje wersji z listy odrzuconych.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-daily-use/epic-daily-use.md
- ../../src/MediaStation.Core/Supervise/SupervisorRun.cs (okres próbny, `Reject`)
- ../../src/MediaStation.Core/Cli/ExitCode.cs
- architecture-mediastation/architecture-mediastation.md, AD-17 („Gotowość”, lista odrzuconych)
- tickets/epic-deploy-resilience/epic-deploy-resilience-retrospective.md, R1
- deferred-work.md, DW-376

## Notes

- Decision: pełne kryteria napisane przy cięciu epic-daily-use (2026-11-29 (auto), Sofia, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)), bo bug wymaga ich przed startem.
