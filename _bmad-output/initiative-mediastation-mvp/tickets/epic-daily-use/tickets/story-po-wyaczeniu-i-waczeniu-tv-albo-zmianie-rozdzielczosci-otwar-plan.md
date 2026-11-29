---
title: 'Po wyłączeniu i włączeniu TV albo zmianie rozdzielczości otwarta OSK i shell pokrywają ekran shella, a log zapisuje nowy ekran (DW-40)'
type: 'feature'
ticket: '7'
created: '2026-11-29'
status: built
baseline_revision: '15ca3404d4be9bb9395ddbfa12c336f6c555442a'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: thorough
review_source: pinned
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      Po serii zdarzeń zmiany ekranu (TV wyłączony i włączony) OSK jest przeliczana raz na zdarzenie, bez wygładzania, i może zostać z położeniem z niedokończonego stanu ekranu.
    evidence: |-
      Nie da się sprawdzić bez prawdziwego TV (kontrole na żywo wyłączone). Każde zdarzenie serii daje przeliczenie, więc ostatnie liczy po ostatniej zmianie; kłopot byłby tylko wtedy, gdy system zgłasza zdarzenie przed ustaleniem monitora. Rozstrzyga odbiór epiki na UM760: ostatni wpis `displayChanged` serii (`shellCovers`, `foregroundCovers`) i położenie OSK przy otwartej klawiaturze.
    location: >-
      src/MediaStation.App/Platform/Window/WindowOskPort.cs (OnDisplayChanged)
    severity: medium (unverified)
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
- [x] `src/MediaStation.App/Platform/Window/IDisplayChangeSource.cs` -- nowy interfejs: `event Action? Changed`, `Start()`, `IDisposable` -- szew dla fałszywego źródła.
- [x] `src/MediaStation.App/Platform/Window/SystemEventsDisplayChangeSource.cs` -- adapter `Microsoft.Win32.SystemEvents.DisplaySettingsChanged`; `Start` subskrybuje, `Dispose` odpina; handler tylko podnosi `Changed` i połyka wyjątek z wpisem `warn` -- jedyne miejsce z `SystemEvents`.
- [x] `src/MediaStation.App/Platform/Window/DisplayLayout.cs` -- nowe czyste rekordy `DisplayRect(Left, Top, Width, Height)`, `DisplayForeground(Hwnd, Pid, Rect)`, `DisplayLayout(Monitor?, ShellDpi?, Shell?, Foreground?)`; `Covers(rect, monitor)` (prostokąt zawiera monitor) i `Data(layout, seq)` → słownik pól wpisu -- testowalne bez Win32.
- [x] `src/MediaStation.App/Platform/Window/Win32DisplayLayoutReader.cs` -- odczyt `DisplayLayout` dla `shellHwnd` w `PerMonitorDpiScope`: monitor shella, `GetDpiForWindow`, `GetWindowRect` shella i korzenia okna na wierzchu z pid; każde pole z błędem to `null`.
- [x] `src/MediaStation.App/Platform/Window/DisplayChangeReporter.cs` -- nowy: na `Changed` woła `onChanged` (port), potem `runOnWindowThread` z odczytem i wpisem `info window displayChanged` (licznik `seq`); wyjątek odczytu daje wpis z `error`; `Dispose` odpina i zwalnia źródło.
- [x] `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- `public void DisplayChanged()` kolejkuje nową pozycję; na wątku okna, gdy `_panel.ShowId` jest i nie `IsUnusable`, `_surface.Reposition()` i `info oskRepositioned {showId}`, inaczej nic.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- po porcie OSK: źródło, czytnik ze `shellHwnd`, reporter z `onChanged` = `DisplayChanged` portu okna (null przy `WindowlessOskPort`), `runOnWindowThread` = `app.Dispatcher.BeginInvoke(work, DispatcherPriority.Background)`, `Start()` w `try` z `error displayChangeSourceFailed`, `app.Exit += … Dispose()`.
- [x] `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` -- link `IDisplayChangeSource.cs`, `DisplayLayout.cs`, `DisplayChangeReporter.cs`.
- [x] `tests/MediaStation.Core.Tests/OskPlacementTests.cs` -- teoria: 3840×2160 przy 200 % → 1920×1080 przy 100 % → 3840×2160 przy 200 % (`OskMonitor.FromPixels`); każde położenie w DIP i region w pikselach mieszczą się w granicach bieżącego monitora; plus zmiana z 1920×1080 na 1280×720 przy 100 % daje inne położenie.
- [x] `tests/MediaStation.Core.Tests/DisplayChangeReporterTests.cs` -- nowy: fałszywe źródło + reporter + prawdziwy `WindowOskPort` z fałszywą powierzchnią, która liczy położenie z fałszywego monitora (`OskPlacement.OnMonitor`); wiersze macierzy I/O; pola wpisu `displayChanged`.
- [x] `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs` -- test źródła: `SystemEventsDisplayChangeSource` powstaje po porcie OSK, reporter dostaje `DisplayChanged`, a `Dispose` stoi w `app.Exit`.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-40: linia `Update 2026-11-29 (auto)` (zbudowane, co zostaje dla odbioru); `status: open`, właściciel bez zmian; CRLF zachowany.

**Acceptance Criteria:**
- Given otwarta OSK nad shellem i fałszywe źródło, when źródło zgłasza zmianę ekranu, a fałszywy monitor zmienia się z 1920×1080 na 1280×720, then powierzchnia dostaje nowe położenie w granicach nowego monitora, a log ma `oskRepositioned` z bieżącym `showId`.
- Given zamknięta OSK, when źródło zgłasza zmianę ekranu, then powierzchnia nie dostaje `Reposition`, a log ma tylko `displayChanged`.
- Given dowolny stan, when źródło zgłasza zmianę ekranu, then log ma `displayChanged` z polami `seq`, `monitor`, `shellDpi`, `shell`, `foreground` i dwoma polami `…Covers`, w pikselach z odczytu.
- Given ta sama zmiana kodu, when `dotnet test --filter "Category!=Desktop"` biegnie raz, then exit 0 (czerwony test porównany z `master`, znany flake DW-348).

## Implementation Notes

- Dev 14.7, 2026-11-29, UM760 (MEDIASTATION, F7BSI, EliteMini Series). Baza `15ca3404`; plan na `36403bb3`.
- `WindowOskPort.DisplayChanged()` kolejkuje `Item.DisplayChangedItem`; `OnDisplayChanged` na wątku okna wywołuje `_surface.Reposition()` i pisze `info osk oskRepositioned {showId}` tylko gdy `_panel.ShowId` jest i nie `IsUnusable`. Wyjątek z `Reposition` trafia do `Drain` (`oskCommandFailed`), następne pozycje idą dalej.
- Nowe pliki w `src/MediaStation.App/Platform/Window/`: `IDisplayChangeSource` (event `Changed`, `Start()`), `SystemEventsDisplayChangeSource` (jedyne miejsce z `SystemEvents.DisplaySettingsChanged`), `DisplayLayout` (rekordy `DisplayRect`, `DisplayForeground`, `DisplayLayout`; `Covers`, `Data(seq)`), `Win32DisplayLayoutReader` (odczyt w `PerMonitorDpiScope`, każde pole osobno w `Safe`), `DisplayChangeReporter` (`onChanged`, potem `runOnWindowThread` z odczytem i wpisem `info window displayChanged`; `seq` rośnie przy zapisie na wątku okna).
- Wpis `displayChanged` przy wyjątku odczytu niesie `error` (nazwa typu) i pola `null`, `…Covers: false`. Błąd wywołania portu (`displayChangeKeyboardFailed`) albo planisty okna (`displayChangeReportFailed`) to osobny `warn`, a wyjątek nie dochodzi do źródła.
- `CompositionRoot.StartRun`: po porcie OSK powstaje źródło, reporter (`onChanged` = `DisplayChanged` portu okna, `null` przy `WindowlessOskPort`; `runOnWindowThread` = `Dispatcher.BeginInvoke(…, Background)`), `Start()` w `try` z `error displayChangeSourceFailed`, `app.Exit += … Dispose()`. Literał `ShellMonitor` bez zmian; brak zmian w gałęzi supervisora i w `TeardownSequence`.
- Powierzchnia sporu `Action`: w plikach linkowanych do `MediaStation.Core.Tests` (`MediaStation.Core.Contracts.Action`) delegaty są zapisane jako `global::System.Action`.
- Testy: `DisplayChangeReporterTests` (nowy, wiersze macierzy I/O i pola wpisu), `OskPlacementTests` (zmiana ekranu 3840×2160@200 % ↔ 1920×1080@100 %, 1920×1080 → 1280×720), `CompositionRootStartupOrderTests` (źródło po porcie, `Dispose` w `app.Exit`). Wiersz macierzy „Bez okna OSK” ma test z `onChanged = null`; sam `WindowlessOskPort` nie ma w tym przypadku nic do sprawdzenia, bo App przekazuje `null`.

## Plan Change Log

Brak: żadna pętla `bad_plan`.

## Review Triage Log

### 2026-11-29 — Review pass
- verdicts: 26 findings — high 0, medium 1, low 8, false 4, maybe-false 1 (pozostałe wiersze powtarzają twierdzenie z innej soczewki i mają tę samą trasę); trasy: 4 `patch`, 1 `defer`, 21 `reject`
- lenses: blind-hunter, edge-case-hunter, verification-gap, intent-alignment (4 subagenty)
- findings:
  - `[low]` `[patch]` Blind 1 / Edge 8 / Intent: wpis `Update` DW-40 w `deferred-work.md` (zadanie planu) nie był jeszcze w diffie — dopisany w `72a92e7d`, CRLF zachowany.
  - `[low]` `[reject]` Blind 2: plan niezgodny ze stanem (zadania `[ ]`, `Auto Run Result`) — to poprawka planu, którą robi Finalize.
  - `[low]` `[patch]` Blind 3 / Gap 2 / Intent: nazwa testu `…and_a_different_one_between` przeczy asercji `Assert.Equal(before, after)` — zmieniona na `The_placement_in_DIPs_is_the_same_on_3840x2160_at_200_percent_and_1920x1080_at_100_percent_and_the_region_in_pixels_follows_the_scale`.
  - `[low]` `[reject]` Blind 4: testy `OskPlacementTests` sprawdzają stary kod (`OskMonitor.FromPixels`, `OnMonitor`) — tego wprost żąda `verify` wpisu; zachowanie nowego kodu pokrywa `DisplayChangeReporterTests`.
  - `[maybe-false]` `[defer]` Blind 5 / Edge 3 / Edge 4: jedno przeliczenie na zdarzenie, bez wygładzania serii; przy TV zdarzenia przychodzą seriami, a stan ekranu może jeszcze się ustalać. Ostatnie zdarzenie serii liczy po ustaleniu, ale bez prawdziwego TV (kontrole na żywo wyłączone) nie da się tego sprawdzić. Rozstrzyga odbiór na UM760 z ostatnim wpisem `displayChanged` serii (wpis w `deferred`, `DW-40 Update`).
  - `[false]` `[reject]` Blind 6: zmiana nie naprawia okna shella ani przeglądarki — intent wprost zostawia `--kiosk` i daje tylko wpis logu; okno bez pokrycia to nowy wpis DW.
  - `[low]` `[patch]` Blind 7 / Edge 1 / Edge 2 / Edge 9: `Safe` w `Win32DisplayLayoutReader` łapał tylko 4 typy wyjątków, więc np. `Win32Exception` zerowało cały wpis mimo obietnicy „każde pole osobno” — zmienione na `catch (Exception ex) when (ex is not OutOfMemoryException)`. Część o `PerMonitorDpiScope.Enter()` poza `Safe`: wyjątek daje wpis z `error` (zaprojektowane), odrzucona.
  - `[false]` `[reject]` Blind 8 / Edge 7: wyścig `Start`/`Dispose` na `_started` — oba są wołane z wątku UI (`StartRun` i `app.Exit`), wyścig nieosiągalny.
  - `[low]` `[reject]` Blind 9 / Edge 6: `shellDpi` nie pokaże zmiany skali (AD-2, `SYSTEM_AWARE`) — znane ograniczenie z Design Notes; `GetDpiForMonitor` to nowe pole poza intentem.
  - `[low]` `[reject]` Blind 10: brak wyzwalaczy (resume) i wspólnego id dla `oskRepositioned` i `displayChanged` — hotplug HDMI daje `DisplaySettingsChanged`, reszty intent nie żąda; korelacja po czasie wystarcza przy odbiorze.
  - `[low]` `[reject]` Blind 11: luki w testach (Dispose między `Raise` a przebiegiem, `null` w `Rect`, hash porównywacza, kruche podciągi, `WM_DISPLAYCHANGE`) — kosmetyka; podciągi to styl `CompositionRootStartupOrderTests`.
  - `[false]` `[reject]` Edge 4 (zalew logu): jeden wpis na zdarzenie to decyzja Design Notes (odbiór czyta ostatni wpis serii); seria TV to kilka zdarzeń, nie setki.
  - `[low]` `[reject]` Edge 5: prostokąt monitora o zerowym rozmiarze uznany za pokryty — `rcMonitor` z `GetMonitorInfo` nie bywa zerowy; gałąź to złożoność bez osiągalnego przypadku.
  - `[low]` `[reject]` Edge 10: wiersz „Bez okna OSK” pokryty przez `onChanged = null`, nie przez `WindowlessOskPort` — gałąź `oskPort as WindowOskPort` w `CompositionRoot` jest przypięta testem źródła, a `WindowlessOskPort` nic z tą zmianą nie robi.
  - `[medium]` `[patch]` Gap 1: prawdziwy adapter `SystemEventsDisplayChangeSource` bez testu — wszystkie testy szły na `FakeSource`, więc zła subskrypcja albo odwrócony `_started` zostawiłyby testy zielone. Dodane `SystemEventsDisplayChangeSourceTests` w `MediaStation.App.Tests` (prawdziwy `SystemEvents`, sygnał przez wewnętrzny `OnDisplaySettingsChanged`, jak harness `PowerNotifications`): `Start` subskrybuje, drugi `Start` nie dubluje, `Dispose` odpina, wyjątek abonenta ląduje w logu `displayChangeHandlerFailed`.
  - `[low]` `[reject]` Intent (czytania B i C): testy idą przez fałszywe powierzchnie, nie przez prawdziwe okna, a shell nie jest aktorem — intent zostawia pokrycie ekranu odbiorowi na UM760 (kontrole na żywo wyłączone) i `--kiosk`.
  - `[low]` `[reject]` Intent: kolejność `Reposition` względem odczytu wpisu — wpis nie ma nieść granic OSK (intent ich nie żąda), kolejność nie zmienia wyniku.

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

**Wyniki (Dev 14.7, UM760: MEDIASTATION, F7BSI, EliteMini Series; kod w commicie `72a92e7d`):**
- `dotnet build MediaStation.slnx` -- exit 0, 0 błędów; 5 ostrzeżeń istniejących w `MediaStation.App.Tests` (`xUnit2031`, `xUnit1031`, `xUnit1051`, `CA1416`), żadnego z nowych plików.
- `dotnet test tests/MediaStation.Core.Tests --filter "(…OskPlacementTests|…DisplayChangeReporterTests|…WindowOskPortTests|…CompositionRootStartupOrderTests)&Category!=Desktop"` -- exit 0, 179 z 179, na `36403bb3` ze zmianami z `72a92e7d` (przed poprawkami po review); log `dotnet-test-14.7-targeted.log`.
- `dotnet test tests/MediaStation.App.Tests --filter "FullyQualifiedName~SystemEventsDisplayChangeSourceTests"` -- exit 0, 2 z 2, na `72a92e7d`; log `dotnet-test-14.7-adapter.log`.
- `dotnet test --filter "Category!=Desktop"` -- po poprawkach review, na treści `72a92e7d`: exit 0, 5587 z 5587, 0 pominiętych, żadnego czerwonego testu (nie było czego porównywać z `master` ani z DW-348); log `dotnet-test-14.7.log`. Pierwszy pełny przebieg, przed poprawkami review: exit 0, 5585 z 5585.
- Testy z trait `Desktop` (`OskWindowPlacementTests`): nie uruchamiane, powód `live checks off`.
- Logi `dotnet-test-14.7.log`, `dotnet-test-14.7-targeted.log` i `dotnet-test-14.7-adapter.log` leżą poza repo, w `%TEMP%\mediastation-briefs\14.7-logs\` na UM760.

**Commands:**
- `dotnet build` (rozwiązanie) -- expected: exit 0, bez nowych ostrzeżeń.
- `dotnet test tests/MediaStation.Core.Tests --filter "(FullyQualifiedName~OskPlacementTests|FullyQualifiedName~DisplayChangeReporterTests|FullyQualifiedName~WindowOskPortTests|FullyQualifiedName~CompositionRootStartupOrderTests)&Category!=Desktop"` -- expected: exit 0.
- `dotnet test --filter "Category!=Desktop" *> dotnet-test-14.7.log`, raz -- expected: exit 0; nazwa każdego czerwonego testu w planie, porównanie z `master` (DW-348).
- Testy z trait `Desktop` (`OskWindowPlacementTests`) -- nie uruchamiane, powód `live checks off`.

**Live (not-applicable: live checks off):**
- Prawdziwy TV na HDMI wyłączony i włączony przy Netfliksie i przy otwartej OSK: OSK na monitorze shella, kiosk i shell pokrywają ekran, ostatni wpis `displayChanged` serii ma `shellCovers` i `foregroundCovers` równe `true` -- `not-applicable`, powód `live checks off`; idzie do odbioru epiki na UM760.
- Zmiana rozdzielczości 3840×2160 → 1920×1080 → powrót na żywym ekranie przy otwartej OSK -- `not-applicable`, powód `live checks off`; idzie do odbioru epiki na UM760.

## Auto Run Result

**Dev 14.7 (2026-11-29, UM760 MEDIASTATION / F7BSI / EliteMini Series): status `built`.**
- Zmiana: źródło zmiany ekranu za interfejsem (`IDisplayChangeSource`, adapter `SystemEventsDisplayChangeSource`); `WindowOskPort.DisplayChanged()` przelicza położenie otwartej OSK przez kolejkę portu i pisze `oskRepositioned`; `DisplayChangeReporter` pisze wpis `displayChanged` (`seq`, `monitor`, `shellDpi`, `shell`, `foreground`, `shellCovers`, `foregroundCovers`) w pikselach fizycznych (`Win32DisplayLayoutReader` w `PerMonitorDpiScope`); `CompositionRoot.StartRun` łączy całość po porcie OSK. DW-40 ma `Update` i zostaje `open`.
- Pliki: `src/MediaStation.App/Platform/Window/{IDisplayChangeSource,SystemEventsDisplayChangeSource,DisplayLayout,Win32DisplayLayoutReader,DisplayChangeReporter}.cs` (nowe), `WindowOskPort.cs` i `CompositionRoot.cs` (zmienione); testy `DisplayChangeReporterTests` i `SystemEventsDisplayChangeSourceTests` (nowe), `OskPlacementTests`, `CompositionRootStartupOrderTests`; linki w obu `*.Tests.csproj`; `deferred-work.md` (DW-40). Commit `72a92e7d`.
- Review (4 soczewki, 26 wierszy): patche 4 (1 medium: test prawdziwego adaptera; 3 low: wpis DW-40, nazwa testu, szerszy `catch` w czytniku); odroczone 1 (`maybe-false`, jeśli prawdziwe `medium`: położenie OSK po serii zdarzeń TV bez wygładzania, rozstrzyga odbiór na UM760); odrzucone 21, powody w `## Review Triage Log`.
- `followup_review_recommended: false` (patche: 0 high, 1 medium).
- Weryfikacja: build i pełny `dotnet test --filter "Category!=Desktop"` zielone (`## Verification`); żywe punkty `not-applicable`, powód `live checks off`.
- Ryzyka: (1) zachowanie na prawdziwym TV po serii zdarzeń `DisplaySettingsChanged` (pozycja `deferred`); (2) `shellDpi` z `GetDpiForWindow` zostaje przy DPI systemu po zmianie skali bez ponownego logowania (AD-2, Design Notes); (3) wpis `displayChanged` nie był sprawdzony na prawdziwym ekranie, bo kontrole na żywo są wyłączone.

Poprzedni stan: ready-for-dev (Plan 14.7, 2026-11-29, ran on UM760 MEDIASTATION / F7BSI / EliteMini Series). Wywołanie `14.7 full. Halt after planning.`: trasa `full` (pinned), ryzyko `medium` (z wpisu, dochodzenie go nie podnosi). Plan przeszedł bramkę READY FOR DEVELOPMENT za pierwszym razem. Bez subagentów (brief: oszczędnie). Ostrzeżenie `oversized`: plan ma ok. 1560 słów, bo macierz I/O i mapa kodu niosą całe dochodzenie dla etapu dev.
