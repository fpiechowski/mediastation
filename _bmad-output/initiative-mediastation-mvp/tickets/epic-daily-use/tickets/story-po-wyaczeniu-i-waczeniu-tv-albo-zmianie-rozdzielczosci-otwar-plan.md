---
title: 'Po wyłączeniu i włączeniu TV albo zmianie rozdzielczości otwarta OSK i shell pokrywają ekran shella, a log zapisuje nowy ekran (DW-40)'
type: 'feature'
ticket: '7'
created: '2026-11-29'
status: ready-for-dev
baseline_revision: '15ca3404d4be9bb9395ddbfa12c336f6c555442a'
route: 'full'
route_source: 'pinned'
risk: 'medium'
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

**Problem:** W `src` nic nie obsługuje zmiany ekranu (DW-40). OSK liczy położenie tylko przy pokazaniu (`WindowOskPort.OnShow` → `IOskSurface.Reposition`), więc otwarta klawiatura po wyłączeniu i włączeniu TV albo po zmianie rozdzielczości stoi w starym miejscu. Log nie mówi, czy shell i okno na pierwszym planie pokrywają nowy ekran, więc odbiór na UM760 nie ma z czego tego ocenić.

**Approach:** Źródło zdarzenia zmiany ekranu za interfejsem (adapter `SystemEvents.DisplaySettingsChanged` w App, fałszywe źródło w testach). Przy zdarzeniu port OSK przez swoją kolejkę FIFO przelicza położenie otwartej klawiatury na monitorze shella, a reporter pisze wpis `displayChanged` z granicami monitora shella, okna shella i okna na pierwszym planie.

## Boundaries & Constraints

**Always:**
- Zmiana położenia idzie tylko przez kolejkę portu na wątku okna (ta sama FIFO co `Show`/`Hide`/`Deliver`), więc nie wyprzedza `ShowOsk` i nie trafia w schowaną albo zamkniętą klawiaturę (`IsUnusable`, `_panel.ShowId`).
- Położenie liczy istniejące `OskWindow.Reposition` (monitor shella z `ShellMonitor`, rząd wariantów i wskazówka, region narożników). Literał `ShellMonitor = () => Win32MonitorLookup.MonitorOf(shellHwnd)` w `CompositionRoot.cs` zostaje (pilnuje go `CompositionRootStartupOrderTests`).
- Wyjątek źródła, odczytu granic albo przeliczenia nie przechodzi przez granicę portu ani reportera (AD-4): wpis zostaje z polami `null` i `error`.
- Granice w logu to piksele fizyczne: odczyt w `PerMonitorDpiScope` (AD-8, „Przestrzeń współrzędnych”). Wpis nie niesie tytułów okien ani ścieżek (AD-13).
- Pliki linkowane do `MediaStation.Core.Tests` (`net10.0`) nie używają typów Win32, WPF ani `Microsoft.Win32.SystemEvents`.

**Never:**
- Zmiana flagi okna przeglądarki: zostaje `--kiosk` (AD-1). Bez nowego Eventu ani Command w Core i bez zmiany schematów AD-16.
- Zmiana AD-1, AD-2 (`SYSTEM_AWARE`), AD-9 ani innego AD. Bez nowej kontroli `tools/check-*`.
- Pliki wpisu 14.4 (`src/MediaStation.Core/Supervise/`, `src/MediaStation.App/Supervise/`, `src/MediaStation.App/Update/`, `Orchestrator.Update.cs`) i gałąź supervisora w `CompositionRoot.cs`. Bez zmiany `TeardownSequence` (konstruktor pod testami).
- Uruchamianie testów z trait `Desktop` (`OskWindowPlacementTests`).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Otwarta OSK | `ShowOsk` przyjęte, potem zdarzenie zmiany ekranu | jedno `Reposition` więcej i `info oskRepositioned {showId}` | brak |
| Zamknięta OSK | po `HideOsk` albo przed pierwszym `ShowOsk` | ani `Reposition`, ani wpisu `oskRepositioned` | brak |
| Pokazanie bez okna | `OskShowFailed` dla bieżącego `showId` | nic (show `IsUnusable`) | brak |
| Seria zdarzeń | dwa zdarzenia przy otwartej OSK (TV off, TV on) | dwa przeliczenia i dwa wpisy `displayChanged` z rosnącym `seq` | brak |
| Wpis logu | fałszywy odczyt: monitor 3840×2160, shell -8,-8,3856×2176, okno na wierzchu 0,0,3840×2160 | `displayChanged {seq, monitor, shellDpi, shell, foreground{hwnd,pid,…}, shellCovers: true, foregroundCovers: true}` | brak |
| Brak okna na wierzchu | odczyt bez okna pierwszego planu | `foreground: null`, `foregroundCovers: false` | brak |
| Odczyt rzuca | delegat odczytu rzuca | wpis `displayChanged` z `error` (nazwa typu), port i tak przelicza OSK | wyjątek połknięty |
| Przeliczenie rzuca | `Reposition` rzuca przy otwartej OSK | `error oskCommandFailed` (jak dziś `Drain`), następne pozycje kolejki idą dalej | wyjątek połknięty |
| Bez okna OSK | `WindowlessOskPort` (DW-235) | sam wpis `displayChanged` | brak |

</intent-contract>

## Code Map

- `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- port OSK: `Enqueue`/`Drain`/`Process` (FIFO na wątku okna), `OnShow` woła `_surface.Reposition()` (l. 417), `IsUnusable`, `_panel.ShowId` (otwarte pokazanie), typ `Item` z pozycjami. Tu nowa pozycja kolejki i metoda publiczna.
- `src/MediaStation.App/Shell/OskWindow.xaml.cs` -- `Reposition()` (l. 107-141) liczy położenie na monitorze shella i jest bezpieczne na widocznym oknie (kontrakt `IOskSurface.Reposition`). Bez zmian.
- `src/MediaStation.App/Shell/OskPlacement.cs` -- czysta arytmetyka `OskMonitor.FromPixels`, `OskPlacement.OnMonitor`, `RegionPx`. Bez zmian.
- `src/MediaStation.App/Platform/Window/Win32MonitorLookup.cs` -- wzór odczytu monitora (`MonitorFromWindow` NEAREST, `GetMonitorInfo`, `GetDpiForWindow`).
- `src/MediaStation.App/Platform/Input/PerMonitorDpiScope.cs`, `Win32ForegroundWindow.cs` -- kontekst DPI dla pikseli fizycznych; `GetForegroundWindow` → `GA_ROOT` → pid.
- `src/MediaStation.App/Platform/System/NativeMethods.txt` -- ma już `GetWindowRect`, `GetForegroundWindow`, `GetAncestor`, `GetWindowThreadProcessId`, `MonitorFromWindow`, `GetMonitorInfo`.
- `src/MediaStation.App/CompositionRoot.cs` -- `StartRun`: `shellHwnd` (l. 334), okno OSK (l. 347), port OSK (l. 432-461), wzór `app.Exit += …Dispose()` (l. 483). Tu podpięcie źródła i reportera.
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` -- lista `Compile Include` plików App (l. 29-126); nowe pliki bez Win32 dopisać tutaj.
- `tests/MediaStation.Core.Tests/WindowOskPortTests.cs` -- `FakeSurface` (l. 22, `Calls` z `"reposition"`), `FakeVisibility`, `FakeSink`; `OskPlacementTests.cs` -- monitory i `PlaceOn`; `RecordingLog.cs` -- log do asercji; `CompositionRootStartupOrderTests.cs` -- testy źródła `CompositionRoot.cs`.

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.App/Platform/Window/IDisplayChangeSource.cs` -- nowy interfejs: `event Action? Changed`, `Start()`, `IDisposable` -- szew dla fałszywego źródła.
- [ ] `src/MediaStation.App/Platform/Window/SystemEventsDisplayChangeSource.cs` -- adapter `Microsoft.Win32.SystemEvents.DisplaySettingsChanged`; `Start` subskrybuje, `Dispose` odpina; handler tylko podnosi `Changed` i połyka wyjątek z wpisem `warn` -- jedyne miejsce z `SystemEvents`.
- [ ] `src/MediaStation.App/Platform/Window/DisplayLayout.cs` -- nowe czyste rekordy `DisplayRect(Left, Top, Width, Height)`, `DisplayForeground(Hwnd, Pid, Rect)`, `DisplayLayout(Monitor?, ShellDpi?, Shell?, Foreground?)`; `Covers(rect, monitor)` (prostokąt zawiera monitor) i `Data(layout, seq)` → słownik pól wpisu -- testowalne bez Win32.
- [ ] `src/MediaStation.App/Platform/Window/Win32DisplayLayoutReader.cs` -- odczyt `DisplayLayout` dla `shellHwnd` w `PerMonitorDpiScope`: monitor shella, `GetDpiForWindow`, `GetWindowRect` shella i korzenia okna na wierzchu z pid; każde pole z błędem to `null`.
- [ ] `src/MediaStation.App/Platform/Window/DisplayChangeReporter.cs` -- nowy: na `Changed` woła `onChanged` (port), potem `runOnWindowThread` z odczytem i wpisem `info window displayChanged` (licznik `seq`); wyjątek odczytu daje wpis z `error`; `Dispose` odpina i zwalnia źródło.
- [ ] `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- `public void DisplayChanged()` kolejkuje nową pozycję; na wątku okna, gdy `_panel.ShowId` jest i nie `IsUnusable`, `_surface.Reposition()` i `info oskRepositioned {showId}`, inaczej nic.
- [ ] `src/MediaStation.App/CompositionRoot.cs` -- po porcie OSK: źródło, czytnik ze `shellHwnd`, reporter z `onChanged` = `DisplayChanged` portu okna (null przy `WindowlessOskPort`), `runOnWindowThread` = `app.Dispatcher.BeginInvoke(work, DispatcherPriority.Background)`, `Start()` w `try` z `error displayChangeSourceFailed`, `app.Exit += … Dispose()`.
- [ ] `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` -- link `IDisplayChangeSource.cs`, `DisplayLayout.cs`, `DisplayChangeReporter.cs`.
- [ ] `tests/MediaStation.Core.Tests/OskPlacementTests.cs` -- teoria: 3840×2160 przy 200 % → 1920×1080 przy 100 % → 3840×2160 przy 200 % (`OskMonitor.FromPixels`); każde położenie w DIP i region w pikselach mieszczą się w granicach bieżącego monitora; plus zmiana z 1920×1080 na 1280×720 przy 100 % daje inne położenie.
- [ ] `tests/MediaStation.Core.Tests/DisplayChangeReporterTests.cs` -- nowy: fałszywe źródło + reporter + prawdziwy `WindowOskPort` z fałszywą powierzchnią, która liczy położenie z fałszywego monitora (`OskPlacement.OnMonitor`); wiersze macierzy I/O; pola wpisu `displayChanged`.
- [ ] `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs` -- test źródła: `SystemEventsDisplayChangeSource` powstaje po porcie OSK, reporter dostaje `DisplayChanged`, a `Dispose` stoi w `app.Exit`.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-40: linia `Update 2026-11-29 (auto)` (zbudowane, co zostaje dla odbioru); `status: open`, właściciel bez zmian; CRLF zachowany.

**Acceptance Criteria:**
- Given otwarta OSK nad shellem i fałszywe źródło, when źródło zgłasza zmianę ekranu, a fałszywy monitor zmienia się z 1920×1080 na 1280×720, then powierzchnia dostaje nowe położenie w granicach nowego monitora, a log ma `oskRepositioned` z bieżącym `showId`.
- Given zamknięta OSK, when źródło zgłasza zmianę ekranu, then powierzchnia nie dostaje `Reposition`, a log ma tylko `displayChanged`.
- Given dowolny stan, when źródło zgłasza zmianę ekranu, then log ma `displayChanged` z polami `seq`, `monitor`, `shellDpi`, `shell`, `foreground` i dwoma polami `…Covers`, w pikselach z odczytu.
- Given ta sama zmiana kodu, when `dotnet test --filter "Category!=Desktop"` biegnie raz, then exit 0 (czerwony test porównany z `master`, znany flake DW-348).

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

- Decision (2026-11-29 (auto), Plan 14.7): zdarzenie idzie wprost z adaptera do portu OSK i reportera w App, bez Eventu Core. Zmiana ekranu nie zmienia stanu sesji (AD-3) i nie jest decyzją produktu (AD-4); położenie okna OSK to już dziś sprawa samego okna (`Reposition` przy pokazaniu). Nowy Event wymagałby schematu AD-16 bez zysku. AD-1 i AD-9 bez zmian.
- Decision (2026-11-29 (auto), Plan 14.7): jeden wpis na zdarzenie, odczyt na wątku UI z priorytetem `Background`, czyli po komunikatach rozmiaru w kolejce. Wyłączenie i włączenie TV daje kilka zdarzeń, więc odbiór czyta ostatni wpis serii. Gdy odbiór pokaże nieaktualny prostokąt albo okno, które nie pokrywa ekranu, to nowy wpis DW (opis wpisu 7).
- Decision (2026-11-29 (auto), Plan 14.7): `Covers` znaczy „prostokąt zawiera monitor”, bo zmaksymalizowane okno WPF wystaje poza monitor o ramkę (np. -8 px).
- Decision (2026-11-29 (auto), Plan 14.7): DW-40 dostaje `Update`, nie `done`: prawdziwy TV na HDMI i kilka monitorów to odbiór na UM760; ostateczny status ustala sweep (wpis 9).
- Znane ograniczenie (AD-2): App jest `SYSTEM_AWARE`, więc po zmianie skali bez ponownego logowania `GetDpiForWindow` shella zostaje przy DPI systemu. Test zmiany 200 % → 100 % sprawdza arytmetykę na `OskMonitor`; prawdziwe skalowanie sprawdza odbiór (pole `shellDpi` we wpisie).
- Clip kursora (`ClipCursorGate`) sam stosuje się na nowo, gdy okno OSK zmieni prostokąt, przy następnym zdarzeniu myszy albo klawisza; plan go nie zmienia.
- Kolizja z 14.4: tylko `CompositionRoot.cs`, w innym miejscu (`StartRun` przy OSK, nie Updater ani supervisor); merge robi Epic Lead po kolei.

## Verification

Plan napisany na UM760 (MEDIASTATION, F7BSI, EliteMini Series).

**Commands:**
- `dotnet build` (rozwiązanie) -- expected: exit 0, bez nowych ostrzeżeń.
- `dotnet test tests/MediaStation.Core.Tests --filter "(FullyQualifiedName~OskPlacementTests|FullyQualifiedName~DisplayChangeReporterTests|FullyQualifiedName~WindowOskPortTests|FullyQualifiedName~CompositionRootStartupOrderTests)&Category!=Desktop"` -- expected: exit 0.
- `dotnet test --filter "Category!=Desktop" *> dotnet-test-14.7.log`, raz -- expected: exit 0; nazwa każdego czerwonego testu w planie, porównanie z `master` (DW-348).
- Testy z trait `Desktop` (`OskWindowPlacementTests`) -- nie uruchamiane, powód `live checks off`.

**Live (not-applicable: live checks off):**
- Prawdziwy TV na HDMI wyłączony i włączony przy Netfliksie i przy otwartej OSK: OSK na monitorze shella, kiosk i shell pokrywają ekran, ostatni wpis `displayChanged` serii ma `shellCovers` i `foregroundCovers` równe `true` -- `not-applicable`, powód `live checks off`; idzie do odbioru epiki na UM760.
- Zmiana rozdzielczości 3840×2160 → 1920×1080 → powrót na żywym ekranie przy otwartej OSK -- `not-applicable`, powód `live checks off`; idzie do odbioru epiki na UM760.

## Auto Run Result

Status: ready-for-dev (Plan 14.7, 2026-11-29, ran on UM760 MEDIASTATION / F7BSI / EliteMini Series). Wywołanie `14.7 full. Halt after planning.`: trasa `full` (pinned), ryzyko `medium` (z wpisu, dochodzenie go nie podnosi). Plan przeszedł bramkę READY FOR DEVELOPMENT za pierwszym razem. Bez subagentów (brief: oszczędnie). Ostrzeżenie `oversized`: plan ma ok. 1560 słów, bo macierz I/O i mapa kodu niosą całe dochodzenie dla etapu dev.
