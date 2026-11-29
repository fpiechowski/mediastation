---
id: 6
type: bug
title: "Watchdog wykrywa hook klawiatury zdjęty przez system, gdy żaden klawisz nie jest trzymany (DW-333)"
parent: epic-daily-use
covers: [CAP-3]
after: [1, 10]
refined: true
hitl: false
risk: medium
---

# Watchdog wykrywa hook klawiatury zdjęty przez system, gdy żaden klawisz nie jest trzymany (DW-333)

## Description

DW-333 (severity low, skutek: pilot bez Actions do końca procesu). `HookWatchdog.Tick` (`src/MediaStation.App/Platform/Input/HookWatchdog.cs:57-73`) widzi tylko ciche trzymanie (wpis klawiatury bez zdarzenia hooka dłużej niż `HookSilenceMs` = 3 s). System zdejmuje hook LL po przekroczeniu `LowLevelHooksTimeout`; gdy wtedy żaden klawisz nie jest trzymany, hook zostaje martwy. Wpis buduje decyzję (5) wpisu 1 z AD-8 (okresowa ponowna rejestracja albo test żywotności ze znacznikiem `InjectionMarker`). `ReinstallHooks` (`InputHub.cs:262-301`: nowy hook przed usunięciem starego) zostaje jedyną drogą ponownej rejestracji; ciche trzymanie działa jak dziś.

## Requirements

Verify: Na bieżącej maszynie `dotnet test --filter "Category!=Desktop"` przechodzi, z nowymi testami w `HookWatchdogTests` (`Rig` z `FakeTimeProvider`), które padają na kodzie przed poprawką: hook zdjęty bez trzymanego klawisza jest ponownie rejestrowany najpóźniej po czasie z AD-8, z wpisem `inputHookReregistered` z nowym powodem; ciche trzymanie daje dzisiejszy powód `silentHold`; ponowna rejestracja nie gubi stanu wejścia inaczej niż dziś. Gdy decyzja to test żywotności: test, że wstrzyknięcie ze znacznikiem nie daje Action ani wpisu `keyEnter`. Żywy hook zdjęty przez system: `not-applicable`, powód `live checks off`. DW-333 dostaje `status: done`.

1. **Hook zdjęty bez trzymanego klawisza wraca**
   **Given** system zdjął hook klawiatury LL, a żaden klawisz nie jest trzymany
   **When** mija czas z decyzji (5) wpisu 1 (AD-8)
   **Then** watchdog rejestruje hook ponownie przez `ReinstallHooks` i loguje `inputHookReregistered` z nowym powodem, a następny klawisz pilota daje Action
2. **Ciche trzymanie bez zmian**
   **Given** wpis klawiatury bez zdarzenia hooka dłużej niż `HookSilenceMs` (3 s)
   **When** watchdog sprawdza stan
   **Then** ponowna rejestracja ma powód `silentHold` jak dziś
3. **Test żywotności nie daje Action**
   **Given** decyzja (5) wybiera test żywotności z wstrzyknięciem ze znacznikiem `InjectionMarker`
   **When** test żywotności wstrzykuje klawisz
   **Then** polityka go pomija: brak Action i brak `keyEnter`; przy decyzji „okresowa ponowna rejestracja” to kryterium nie dotyczy, z powodem w planie
4. **Testy**
   **Given** `HookWatchdogTests` (`Rig` z prawdziwym `InputPolicy` i `FakeTimeProvider`)
   **When** działa `dotnet test --filter "Category!=Desktop"`
   **Then** są przypadki kryteriów 1–3, a przypadek 1 pada na kodzie przed poprawką

Żywy przebieg tej ścieżki ma w planie `not-applicable` z powodem `live checks off` i idzie do odbioru epiki na UM760.

## Boundaries

- Must not change: nowy hook jest rejestrowany przed usunięciem starego (`InputHub.ReinstallHooks`).
- Must not change: ponowna rejestracja nie zostawia trzymanego klawisza ani oczekującego `long` (reset stanu jak dziś).

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-daily-use/epic-daily-use.md
- ../../src/MediaStation.App/Platform/Input/HookWatchdog.cs
- ../../src/MediaStation.App/Platform/Input/InputHub.cs (`ReinstallHooks`)
- architecture-mediastation/architecture-mediastation.md, AD-8
- deferred-work.md, DW-333, DW-6

## Notes

- Decision: pełne kryteria napisane przy cięciu epic-daily-use (2026-11-29 (auto), Sofia, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)), bo bug wymaga ich przed startem.
