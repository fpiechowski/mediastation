---
id: 27
type: bug
title: "Na TV 4K przy skalowaniu 300% UI MediaStation jest rozmyte"
parent: none
covers: []
after: []
assignee: ""
refined: true
hitl: false
risk: high
severity: P2
tracker_id: "MED-12"
remote: "nimbalyst://MED-12"
tracker_status: backlog
---

# Na TV 4K przy skalowaniu 300% UI MediaStation jest rozmyte

## Description

Na TV 4K (85 cali) przy skalowaniu 300% UI MediaStation jest rozmyte, jak w niskiej rozdzielczości. Layout ma te same proporcje co przy 100% i 150%, a tam rozmycia nie widać. UI ma być ostre przy 300%.

## Reproduction

1. Podłącz TV 4K (85 cali) i ustaw skalowanie Windows na 300%.
2. Uruchom MediaStation i patrz na shell.
3. Actual: UI rozmyte. Expected: UI ostre jak przy 100% i 150%.
4. Do weryfikacji przez użytkownika: czy wylogowanie i ponowne zalogowanie przy 300% usuwa rozmycie. Ten krok jest sprawdzeniem hipotezy, nie warunkiem startu buildu.

Środowisko: UM760 z TV 4K. Live checks są wyłączone, a agent nie ma TV 4K, więc dowodem są testy i symulator (patrz Verify).

## Cause Hypothesis

Hipoteza (bmad, 2026-12-01): aplikacja WPF jest celowo `SYSTEM_AWARE`, bez manifestu DPI (AD-8, „Przestrzeń współrzędnych”; `src/MediaStation.App/Platform/Input/PerMonitorDpiScope.cs`). Przy DPI monitora innym niż DPI systemu z logowania Windows rozciąga okno jako bitmapę. Gdy DPI systemu jest równe DPI monitora, rozmycia nie ma. Ponowne zalogowanie przy 300% to potwierdzi albo obali. Hipoteza, nie zalecana poprawka.

## Acceptance Criteria

1. **UI nie jest rozciągane jako bitmapa**
   **Given** DPI monitora 300%, inne niż DPI systemu z logowania
   **When** aplikacja pokazuje shell i okno OSK
   **Then** Windows nie skaluje okien bitmapą: proces ma awareness, który to wyklucza, i test (lub odczyt API) to potwierdza
   **And** rozmiar i układ shellu przy 100% i 150% są takie jak przed zmianą
2. **Współrzędne i prostokąty okien zgodne z AD-8**
   **Given** AD-8 zaktualizowany przed buildem (patrz Notes)
   **When** biegną testy współrzędnych kursora, OSK, `fitStage` i prostokątów okien
   **Then** przechodzą przy skali 100%, 150% i 300%, a kod nie zawiera już założenia „App jest `SYSTEM_AWARE`” tam, gdzie AD-8 je zmienia
3. **Testy pokrywają warunek**
   **Given** zestaw testów
   **When** biegnie `dotnet test --filter "Category!=Desktop"` (raz)
   **Then** nowy test pada na starej logice asercją z komunikatem (nie błędem kompilacji) i przechodzi po poprawce
   **And** jeśli test potrzebuje nowego typu, `verify` w planie mówi, jak dostać czerwoną asercję: minimalny stub typu na bazie albo test przez istniejący interfejs
4. **Albo: zmiana niepotrzebna, z dowodem**
   **Given** reprodukcja
   **When** ponowne zalogowanie przy 300%
   **Then** rozmycie znika, hipoteza odpada, dowód leży w Notes; to zastępuje 1–3

## Verify

- `dotnet test --filter "Category!=Desktop"` raz: zielone. Plan zapisuje nazwy czerwonych testów i komunikaty asercji.
- Test na symulatorze lub fałszywym adapterze DPI: skale 100%, 150%, 300% dla `PointerInput`, `Win32DisplayLayoutReader`, `Win32MonitorLookup`, `OskWindow`.
- Sprawdzenie ręczne na TV 4K 300%: `not-applicable`, powód `live checks off`. Best-effort na UM760 i część odbioru epiki.

## Boundaries

- Must not change: położenie kursora, OSK i prostokąty okien przy 100% i 150%.
- Poza zakresem: rozmycie w oknach aplikacji zewnętrznych (Edge, Moonlight).

## References

- parent — none
- source — src/MediaStation.App/Platform/Input/PerMonitorDpiScope.cs
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-8 („Przestrzeń współrzędnych”)

## Notes

- Decision: bilet w backlogu, bez epiku (decyzja użytkownika, 2026-12-01).
- Decision: naprawa przez PerMonitorV2 zmienia AD-8, więc przed buildem Winston (`bmad-architecture`) aktualizuje AD-8 (2026-12-01). Bilet nie startuje bez tego kroku.
- Open question: czy ponowne zalogowanie przy 300% usuwa rozmycie; sprawdzić przed wyborem naprawy.
- Sprawdzenie na prawdziwym Netflixie i na TV 4K na UM760: best-effort; w planie `not-applicable`, powód `live checks off`.
- Decision: bilet ma `refined: true`, a krok architektury (AD-8) to warunek wejścia do buildu, nie część tego refine. Backlog Lead uruchamia Winston przed Ticket Leadem (auto, 2026-12-01).
- Risk high, jedno sprawdzenie ponad kryteria: przegląd wszystkich miejsc, które mówią „App jest `SYSTEM_AWARE`” (`PerMonitorDpiScope`, `PointerInput`, `Win32DisplayLayoutReader`, `Win32MonitorLookup`, `OskWindow`, `fitStage`), z listą w planie (auto, 2026-12-01).
- Assumption: ponowne zalogowanie nie blokuje buildu; jeśli rozmycie znika po nim, kryterium 4 zastępuje 1–3 (auto, 2026-12-01).
