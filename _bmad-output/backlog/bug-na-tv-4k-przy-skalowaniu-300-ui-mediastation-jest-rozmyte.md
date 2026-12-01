---
id: 27
type: bug
title: "Na TV 4K przy skalowaniu 300% UI MediaStation jest rozmyte"
parent: none
covers: []
after: []
assignee: ""
refined: false
hitl: false
risk: high
severity: P2
---

# Na TV 4K przy skalowaniu 300% UI MediaStation jest rozmyte

## Description

Na TV 4K (85 cali) przy skalowaniu 300% UI MediaStation jest rozmyte, jak w niskiej rozdzielczości. Layout ma te same proporcje co przy 100% i 150%, a tam rozmycia nie widać. UI ma być ostre przy 300%.

## Reproduction

1. Podłącz TV 4K (85 cali) i ustaw skalowanie Windows na 300%.
2. Uruchom MediaStation i patrz na shell.
3. Actual: UI rozmyte. Expected: UI ostre jak przy 100% i 150%.
4. Do weryfikacji: czy wylogowanie i ponowne zalogowanie przy 300% usuwa rozmycie.

## Cause Hypothesis

Hipoteza (bmad, 2026-12-01): aplikacja WPF jest celowo `SYSTEM_AWARE` (AD-8, `src/MediaStation.App/Platform/Input/PerMonitorDpiScope.cs`). Przy DPI monitora innym niż DPI systemu z logowania Windows rozciąga okno jako bitmapę. Wynik ponownego zalogowania potwierdzi albo obali hipotezę.

## Acceptance Criteria

Pełny opis w refine (`refine = true`). Szkic:

1. **UI jest ostre przy 300%**
   **Given** DPI monitora 300%, inne niż DPI systemu z logowania
   **When** aplikacja pokazuje shell
   **Then** okno nie jest rozciągane jako bitmapa
2. **Współrzędne i prostokąty okien zgodne z AD-8**
   **Given** zaktualizowany AD-8
   **When** testy współrzędnych kursora, OSK i prostokątów okien
   **Then** przechodzą przy 100%, 150% i 300%
3. **Testy pokrywają warunek**
   **Given** zestaw testów
   **When** `dotnet test --filter "Category!=Desktop"`
   **Then** nowe testy padają na starej logice i przechodzą po poprawce
4. **Albo: zmiana niepotrzebna, z dowodem**
   **Given** reprodukcja
   **When** ponowne zalogowanie przy 300%
   **Then** rozmycie znika, hipoteza odpada, dowód w Notes; zastępuje 1–3

## Boundaries

- Must not change: położenie kursora, OSK i prostokąty okien przy 100% i 150%.

## References

- parent — none
- source — src/MediaStation.App/Platform/Input/PerMonitorDpiScope.cs
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-8 („Przestrzeń współrzędnych”)

## Notes

- Decision: bilet w backlogu, bez epiku (decyzja użytkownika, 2026-12-01).
- Decision: naprawa przez PerMonitorV2 zmienia AD-8, więc przed buildem Winston (`bmad-architecture`) aktualizuje AD-8 (2026-12-01). Bilet nie startuje bez tego kroku.
- Open question: czy ponowne zalogowanie przy 300% usuwa rozmycie; sprawdzić przed wyborem naprawy.
- Sprawdzenie na prawdziwym Netflixie i na TV 4K na UM760: best-effort; w planie `not-applicable`, powód `live checks off`.
