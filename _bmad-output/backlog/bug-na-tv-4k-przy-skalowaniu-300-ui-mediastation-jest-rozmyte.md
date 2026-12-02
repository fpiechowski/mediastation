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
tracker_status: in-progress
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
   **Then** App jest PerMonitorV2 przez `src/MediaStation.App/app.manifest` (`PerMonitorV2, PerMonitor`, `true/pm`), a csproj go wskazuje przez `ApplicationManifest`; kod nie woła `SetProcessDpiAwareness*` (AD-8)
   **And** test źródeł to potwierdza i na starym kodzie pada asercją, nie błędem kompilacji
2. **Współrzędne i prostokąty okien zgodne z AD-8**
   **Given** AD-8 zaktualizowany (commit 514f28b)
   **When** biegną testy współrzędnych kursora, OSK, `fitStage` i prostokątów okien
   **Then** przechodzą przy skali 1, 1,5 i 3, a kod i komentarze nie zawierają już założenia „App jest `SYSTEM_AWARE`” w 11 miejscach z listy AD-8
   **And** rozmiar i układ shellu przy 100% i 150% są takie jak przed zmianą
3. **Testy pokrywają warunek**
   **Given** zestaw testów
   **When** biegnie `dotnet test --filter "Category!=Desktop"` (raz)
   **Then** nowy test manifestu pada na starej logice asercją z komunikatem (nie błędem kompilacji) i przechodzi po poprawce
   **And** jeśli test potrzebuje nowego typu, `verify` w planie mówi, jak dostać czerwoną asercję: minimalny stub typu na bazie albo test przez istniejący interfejs

## Verify

Kroki buildu (nie blokery):

- Test manifestu: PerMonitorV2, `true/pm`, csproj wskazuje manifest, brak `SetProcessDpiAwareness` w `src`.
- Testy arytmetyki przy skali 1, 1,5 i 3: `PointerInput`, `Win32MonitorLookup`, `Win32DisplayLayoutReader`, `OskWindow`/`OskPlacement` (symulator lub fałszywy adapter DPI) i `fitStage` (czysta funkcja).
- `dotnet build` projektu App: zielone.
- `dotnet test --filter "Category!=Desktop"` raz: zielone. Plan zapisuje nazwy czerwonych testów i komunikaty asercji.
- Plan zapisuje dowód (dokumentacja albo źródło pakietu WebView2 1.0.4258.31), że kontrolka WPF podaje DPI okna do `RasterizationScale`; gdy nie podaje, to ryzyko do poprawki AD-8.
- `not-applicable`, powód `live checks off` (część odbioru na UM760): ostrość na TV 4K przy 300%; układ przy 100% i 150%; położenie, clip i narożnik OSK przy 300%; kilka monitorów o różnych skalach.

## Boundaries

- Must not change: położenie kursora, OSK i prostokąty okien przy 100% i 150%.
- Poza zakresem: rozmycie w oknach aplikacji zewnętrznych (Edge, Moonlight).

## References

- parent — none
- source — src/MediaStation.App/Platform/Input/PerMonitorDpiScope.cs
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-8 („Przestrzeń współrzędnych”)

## Notes

- Decision: bilet w backlogu, bez epiku (decyzja użytkownika, 2026-12-01).
- Decision: AD-8 zaktualizowany: App jest PerMonitorV2 przez manifest; AD-2, AD-9 i AD-15 dopisane (Winston, commit 514f28b; auto, 2026-12-02). Bilet może startować.
- Decision: ponowne logowanie przy 300% nie zmienia decyzji, bo wyrównuje DPI tylko do następnej zmiany skali albo trybu TV (DW-11). Kryterium „zmiana niepotrzebna” odpada (AD-8; auto, 2026-12-02).
- Sprawdzenie na prawdziwym Netflixie i na TV 4K na UM760: best-effort; w planie `not-applicable`, powód `live checks off`.
- Decision: bilet ma `refined: true`; krok architektury (AD-8) jest zrobiony (auto, 2026-12-02).
- Risk high, jedno sprawdzenie ponad kryteria: przegląd 11 miejsc z listy AD-8 (manifest, `PerMonitorDpiScope`, `PointerInput`, `Win32MonitorLookup`, `Win32DisplayLayoutReader`, `OskWindow`, `OskPlacement`, `ShellWindow`/WebView2, `fitStage`, testy Desktop, `tools/check-osk-netflix.ps1`), z listą w planie (auto, 2026-12-02).
- Assumption zamknięta: ponowne zalogowanie nie blokuje buildu i nie zastępuje kryteriów (AD-8; auto, 2026-12-02).
