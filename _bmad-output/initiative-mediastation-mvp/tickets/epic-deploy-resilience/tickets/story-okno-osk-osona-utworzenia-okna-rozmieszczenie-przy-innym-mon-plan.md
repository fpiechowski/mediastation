---
title: 'Okno OSK: osłona utworzenia okna, rozmieszczenie przy innym monitorze i DPI, zwolnienie wciśniętego klawisza poza oknem i stany odrzucane listą zakazanych'
type: 'bugfix'
ticket: '16'
created: '2026-11-26'
status: 'done'
baseline_revision: 'eab8af6f12a3f4b54341e02fadc9449e14cd5660'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: ['multiple-goals', 'oversized']
deferred:
  - summary: >-
      Przy SYSTEM_AWARE skala każdego monitora to DPI systemu, a założenie, że `rcMonitor` drugiego monitora leży w tej samej przestrzeni co DIP okna WPF, nie jest sprawdzone na drugim monitorze.
    evidence: |-
      Win32MonitorLookup dzieli rcMonitor przez GetDpiForWindow(shell) / 96 (Design Notes, "Monitor i DPI z okna shella"). Test z prawdziwym Win32 ma jeden ekran (początek układu), drugi monitor i mieszane DPI są tylko na fake'ach. Rozstrzygnie zbiorczy odbiór UM760 z telewizorem: panel na monitorze shella, położenie i region.
    location: >-
      src/MediaStation.App/Platform/Window/Win32MonitorLookup.cs
    severity: medium (unverified)
---

Maszyna planu: UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), sprawdzone poleceniem z AGENTS.md 2026-11-26. Jeden ekran, 3840×2160 przy 200% (`open-m1-rect` z E2E 11.15: 224, 1388, 3392×664).

<intent-contract>

## Intent

**Problem:** Wyjątek przy tworzeniu okna OSK w `StartRun` zatrzymuje start po pokazaniu shella: bez pętli Orchestratora, bez aplikacji i bez wejścia (DW-235). Okno liczy pozycję z ekranu głównego, a region rogów z DPI okna zaparkowanego poza ekranem, i nie sprawdza `SetWindowRgn`, więc przy innym monitorze shella albo innym DPI panel stoi źle, a uchwyt GDI przecieka (DW-236). `_pressed` przeżywa zwolnienie przycisku poza oknem, więc samo zwolnienie nad tym klawiszem może być klikiem (DW-246). `OnPageTextFocus` i `ForgetTextFocusOfEndedApps` odrzucają stany listą zakazanych, bez `Unavailable` (DW-281).

**Approach:** Utworzenie okna idzie przez osłonę z wpisem `oskWindowCreateFailed`; przy porażce App startuje dalej z portem bez okna i `OskHwnd = 0`. Okno bierze monitor i DPI z okna shella przez szew, a region idzie przez funkcję bez Win32, która sprawdza wynik i zwalnia uchwyt. Ruch myszy z puszczonym przyciskiem czyści `_pressed`. Oba warunki stanu `textFocus` używają jednej listy dozwolonych (`Starting`, `Foreground`, `Background`).

## Boundaries & Constraints

**Always:**
- Na jednym ekranie (ekran główny = monitor shella) położenie, rozmiar i region okna są takie same jak dziś (test regresji i E2E `open-m1-rect`).
- Proces zostaje `SYSTEM_AWARE` (AD-2). Odczyt monitora shella idzie na wątku UI, bez zmiany kontekstu DPI wątku: prostokąt `rcMonitor` z `GetMonitorInfo(MonitorFromWindow(shell, MONITOR_DEFAULTTONEAREST))` dzielony przez skalę `GetDpiForWindow(shell) / 96` daje DIP, a ta sama skala liczy piksele regionu.
- Port bez okna nigdy nie zostawia trybu `osk` otwartego: każde `ShowOsk` daje `warn oskShowFailed {showId, closed: false}` (klucze jak w `WindowOskPort.OnShowFailed`) i jedno `OskCloseRequested(showId, Back)`. Nie woła żadnego `TextSink`.
- Wpisy bez treści i bez klawisza. `oskWindowCreateFailed` to `error` (src `osk`) z wyjątkiem i polem `stage` (`create`, `handle`, `show`); `oskWindowRegionFailed` to `warn` z `step` (`create`, `set`) i, dla `set`, `released` (wynik `DeleteObject`); `oskMonitorUnavailable` to jeden `warn` na przejście w stan „monitor nieznany”.
- Nowa logika bez Win32 w plikach bez `PInvoke`/`Windows.Win32`, linkowanych do `MediaStation.Core.Tests` (`Link="App\…"`); plik linkowany już do `MediaStation.App.Tests` dostaje tam też pliki, od których zależy.
- Bez liczb wymiarów w `OskWindow.xaml.cs` i `OskWindowChrome.cs` (test `The_window_files_hold_no_size_literal`); stała 96 stoi w adapterze Win32.
- Wszystkie wpisy `hitl = false`. Bez nowych pakietów NuGet.

**Never:**
- DW-257 (budżet widoczności po zimnym starcie, owner Winston).
- Wstrzykiwanie błędu do produktu (zmienna środowiskowa, flaga): gałąź porażki utworzenia sprawdzają tylko testy.
- Zmiana DPI awareness procesu, manifestu, `OskPlacement.Compute` (zostaje, nowe funkcje stoją obok), reguły bazy pozycji, progu przytrzymania, siatki `repeat`, clipu (`ClipCursorGate`, `PointerInput`) i pasa wskazówki z 11.15.
- Zmiany w `web/`, `tools/` i w architekturze lub UX (AD-9 dostaje tylko nowy wpis DW).
- `Show()`, `Hide()`, `Activate()` poza jedynym `Show()` w `CompositionRoot` w `#pragma warning disable RS0030`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Porażka konstrukcji | `new OskWindow` rzuca | `error oskWindowCreateFailed {stage: create}`; port bez okna; `SetOskHwnd` nie jest wołane (`OskHwnd` 0); brak `HideOsk(oskHwnd, 0)`; pętla, hosty, router, InputHub startują | wyjątek nie opuszcza `StartRun` |
| Porażka uchwytu albo `Show()` | `CreateHandle` albo `Show` rzuca | `stage: handle` / `show`; okno zamknięte best-effort (`Close`, jego wyjątek połknięty); reszta jak wyżej | jw. |
| Port bez okna | `ShowOsk(7)`, potem `SendOskAction`, `SetOskTarget`, `HideOsk` | jeden `warn oskShowFailed {showId: 7, closed: false}`, jeden post `OskCloseRequested(7, Back)`; reszta bez wpisu i bez skutku; po `Dispose` nic | — |
| Shell na drugim monitorze | fake A (0,0, 1920×1080 DIP, skala 2), fake B (1920,0, 1280×720 DIP, skala 1,5), shell na B | `Left/Top/Width/Height` z B (`Left` = 1920 + 112·(2/3)); region = rozmiar × 1,5 (zaokrąglony), promień = 22·(2/3)·1,5 | — |
| Zmiana monitora między pokazaniami | `Reposition` na A, potem na B | drugie `Reposition` daje położenie i region z B | — |
| Jeden ekran | monitor = ekran główny, skala okna | wynik równy `OskPlacement.Compute(PrimaryScreenWidth, PrimaryScreenHeight, …)` i dzisiejszemu regionowi | — |
| Monitor nieznany | szew zwraca `null` | dzisiejsza droga (ekran główny, `VisualTreeHelper.GetDpi`); jeden `warn oskMonitorUnavailable`, następny po powrocie i ponownej utracie | — |
| Region: porażka utworzenia | `CreateRoundRectRgn` daje 0 | `warn oskWindowRegionFailed {step: create}`; `SetWindowRgn` i `DeleteObject` nie są wołane | — |
| Region: porażka przypięcia | `SetWindowRgn` daje 0 | `DeleteObject(region)`; `warn oskWindowRegionFailed {step: set, released}` | — |
| Region: sukces | `SetWindowRgn` ≠ 0 | brak `DeleteObject` (system ma region), brak wpisu | — |
| Zwolnienie po wyjściu (DW-246) | Down na A, Move z puszczonym przyciskiem (bez `Leave`), Up nad A | Up nie daje kliku (`OskStep.Nothing`), `HoldDeadlineMs` null | — |
| Klik z ruchem | Down na A, Move nad A z wciśniętym przyciskiem, Up nad A | klik jak dziś | — |
| Długi klik, potem ruch z puszczonym | długi klik na A, Move z puszczonym, Down+Up na B | klik na B (stan po długim kliku zerowany) | — |
| `web` w `Unavailable` (DW-281) | Orchestrator bez hosta `Web`, launch kafelka `web`, potem `PageTextFocusReported(active: true)` | `TextFocusHandled.Ignored` true, `HasTextFocus` false, brak `ShowOsk` | — |

</intent-contract>

## Code Map

- `src/MediaStation.App/CompositionRoot.cs:338-350, 407-436, 465-473, 512-524` -- `StartRun`: `new OskWindow(log)`, `CreateHandle()`, `foregroundLookup.SetOskHwnd`, `oskWindowCreated`, jedyny `oskWindow.Show()` w `#pragma`, `windowManager.HideOsk(oskHwnd, 0)`, `new WindowOskPort(oskWindow, …, Timer: oskWindow)`, router (`oskPort,`) i `TeardownSequence(…, oskPort, foregroundText, inputQueue)` (parametr `IDisposable?`). Wzór osłony: `powerNotificationsStartFailed` (`log.Error(src, msg, ex)`, l.533-537). `shellHwnd` (l.334) jest znany przed oknem OSK.
- `src/MediaStation.App/Shell/OskWindow.xaml.cs` -- `CreateHandle` (l.89), `Reposition` (l.101: `SystemParameters.PrimaryScreenWidth/Height`), `RoundCorners` (l.233: `VisualTreeHelper.GetDpi(this)`), `ParkOffscreen` (bez zmian), `RaisePointer` (l.187), `ReadMouse` (wzór szwu `internal … { get; set; }`). Konstruktor `OskWindow(ILog)` zostaje: używają go `OskKeyShapeTests`, `OskWindowCorner*Tests`, `OskWindowHintTests`, `OskWindowHitTestTests`.
- `src/MediaStation.App/Shell/OskPlacement.cs` -- czysta `Compute` (zostaje); linkowany do obu projektów testów. Testy: `tests/MediaStation.Core.Tests/OskPlacementTests.cs`.
- `src/MediaStation.App/Platform/Window/OskWindowChrome.cs:72-84` -- `RoundCorners`: `CreateRoundRectRgn` (+1 na dalszych krawędziach, średnica = 2·promień), `SetWindowRgn` bez sprawdzenia. Linkowany do `MediaStation.App.Tests`.
- `src/MediaStation.App/Platform/System/NativeMethods.txt` -- są `CreateRoundRectRgn`, `SetWindowRgn`, `DeleteObject`; brak `MonitorFromWindow`, `GetMonitorInfo`, `GetDpiForWindow`. `tests/MediaStation.App.Tests/NativeMethods.txt` ma `GetWindowRgnBox`, `MonitorFromPoint`.
- `src/MediaStation.App/Shell/OskPanelController.cs` -- `OskPointerEvent` (l.57), `Pointer` (l.174: `Leave` czyści `_pressed` i `_hold`; `Move` l.193), `Release` (l.229), `ResetPointer`. Wywołania konstruktora `OskPointerEvent`: `OskWindow.RaisePointer`, `tests/MediaStation.Core.Tests/OskPointerTests.cs` (8), `WindowOskPortTests.cs` (4).
- `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- `OnShowFailed` (l.303-326): wzór wpisu i posta dla portu bez okna; `Src = "osk"`.
- `src/MediaStation.Core/Ports/Ports.cs:154` -- `IOskPort` (`Show`, `Hide`, `SetTarget`, `Deliver`).
- `src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs:31-32, 86` -- dwa warunki listy zakazanych; komentarze l.21-22 i l.73-74. `Orchestrator.Osk.cs:147` i `Orchestrator.ManagedWindows.cs:31` już traktują `OskHwnd` 0 jako brak okna (brak `clipHwnd`, brak okna OSK w `SetManagedWindows`).
- `tests/MediaStation.Core.Tests/OrchestratorTestSupport.cs:45` (`StartedWithHosts(config, hostedTypes)`), `OrchestratorTextFocusTests.cs` -- wzorce testu DW-281.
- `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs:82-160`, `OskWindowSourceTests.cs:579-597` -- testy tekstu źródła `CompositionRoot` (kolejność `new OskWindow(` → `CreateHandle()` → `SetOskHwnd(` → `oskWindow.Show();`; dokładny tekst `#pragma warning disable RS0030` + `oskWindow.Show();` z wcięciem 8 spacji; `windowManager.HideOsk(oskHwnd, 0);`; `Timer: oskWindow`; brak `LogOskPort`). Dostosować do osłony tak, by sprawdzały te same reguły (jedyne `Show()` okna OSK w `CompositionRoot` w `#pragma`, uchwyt przed pętlą, port po pętli i WindowManagerze).
- `tests/MediaStation.App.Tests/OskWindowHarnessTests.cs:132-150` -- wzór pomiaru regionu (`GetWindowRgnBox`), `StaThread.Run`, `[Collection("ForegroundHarness")]`.
- `tests/MediaStation.Core.Tests/LogOskPort.cs` -- dubel testowy; nie przenosić do `src`.
- Nie zmieniać: `ClipCursorGate`, `PointerInput`, `OskPanelModel`, `WindowOskPort` (poza testami), `Win32ForegroundLookup`, `TeardownSequence`.

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.App/Shell/OskWindowStartup.cs` (nowy, bez Win32 i WPF) -- generyczna osłona `Create<TWindow>(Func<TWindow> create, Func<TWindow,long> createHandle, Action<TWindow> show, Action<TWindow> discard, ILog log)` zwraca okno i uchwyt albo `(null, 0)`; przy wyjątku (poza `OutOfMemoryException`) `log.Error("osk", "oskWindowCreateFailed", ex, {stage})` i `discard` utworzonego okna w `try/catch` -- DW-235.
- [ ] `src/MediaStation.App/Platform/Window/WindowlessOskPort.cs` (nowy, bez Win32) -- `IOskPort, IDisposable` z `(Action<IOrchestratorMessage> post, ILog log)`; zachowanie z macierzy -- DW-235, port, który nie zostawia `osk` otwartego.
- [ ] `src/MediaStation.App/Shell/OskPlacement.cs` -- `record struct OskMonitor(double Left, double Top, double Width, double Height, double DpiScale)` (DIP); `OskPlacement.OnMonitor(OskMonitor, stage…, panelHeight)` = `Compute` na rozmiarze monitora przesunięte o `Left/Top`; `OskPlacement.RegionPx(double dpiScale, double radiusStage)` → `(int Width, int Height, int Radius)` z dzisiejszym zaokrągleniem -- DW-236, czysta arytmetyka pod testem.
- [ ] `src/MediaStation.App/Platform/Window/OskWindowRegion.cs` (nowy, bez Win32) -- `Apply(int w, int h, int r, Func<…, nint> create, Func<nint, bool> set, Func<nint, bool> delete, ILog log)`: zachowanie trzech wierszy „Region” macierzy; `w`/`h` ≤ 0 nic nie robi -- DW-236.
- [ ] `src/MediaStation.App/Platform/Window/OskWindowChrome.cs` -- `RoundCorners` deleguje do `OskWindowRegion.Apply` z prawdziwymi `CreateRoundRectRgn`, `SetWindowRgn`, `DeleteObject` -- DW-236.
- [ ] `src/MediaStation.App/Platform/Window/Win32MonitorLookup.cs` (nowy) i `src/MediaStation.App/Platform/System/NativeMethods.txt` -- `MonitorOf(long hwnd) → OskMonitor?` (reguła z Always; porażka dowolnego wywołania → `null`); nazwy `MonitorFromWindow`, `GetMonitorInfo`, `GetDpiForWindow` -- DW-236.
- [ ] `src/MediaStation.App/Shell/OskPanelController.cs` -- `OskPointerEvent` dostaje wymagane `bool LeftButtonDown`; `Move` z `LeftButtonDown == false` czyści `_pressed`, `_hold` i `_clickSpent` przed resztą gałęzi; doc komentarze -- DW-246.
- [ ] `src/MediaStation.App/Shell/OskWindow.xaml.cs` -- szew `internal Func<OskMonitor?>? ShellMonitor { get; set; }` (brak szwu = dzisiejsza droga bez wpisu; `null` z ustawionego szwu = dzisiejsza droga i `oskMonitorUnavailable` raz na przejście); `Reposition` przez `OnMonitor`, `RoundCorners` przez `RegionPx` ze skalą monitora; `RaisePointer` podaje `e.LeftButton == MouseButtonState.Pressed` -- DW-236, DW-246.
- [ ] `src/MediaStation.App/CompositionRoot.cs` -- okno przez `OskWindowStartup.Create` (fabryka ustawia `ShellMonitor` z `Win32MonitorLookup.MonitorOf(shellHwnd)`, `show` to jedyne `oskWindow.Show()` w `#pragma`, `discard` to `Close()`); przy oknie: `SetOskHwnd`, `oskWindowCreated`, `HideOsk(oskHwnd, 0)`, `WindowOskPort` jak dziś; bez okna: `WindowlessOskPort(loop.Post, log)` w routerze i teardownie; komentarze AD-9 -- DW-235.
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs` -- `internal static bool RemembersTextFocus(AppLifecycleState)` = `Starting or Foreground or Background`, użyte w obu miejscach; komentarze -- DW-281.
- [ ] `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj`, `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj`, `tests/MediaStation.App.Tests/NativeMethods.txt` -- linki `OskWindowStartup.cs`, `WindowlessOskPort.cs`, `OskWindowRegion.cs` (Core.Tests); `OskWindowRegion.cs`, `Win32MonitorLookup.cs` (App.Tests, bo linkuje `OskWindowChrome` i test adaptera); nowe nazwy Win32 w App.Tests.
- [ ] Testy Core: `OskWindowStartupTests` (trzy etapy, `discard` wołane i jego wyjątek połknięty, `(null, 0)`, brak `discard` przy `create`), `WindowlessOskPortTests` (wiersz macierzy; post podany do prawdziwego `Orchestrator` z otwartą OSK daje `[HideOsk, …, SetInputRouting]` i tryb poza `osk`), `OskPlacementTests` (dwa fake'owe monitory, zmiana monitora, regresja jednego ekranu, `RegionPx`), `OskWindowRegionTests`, `OskPointerTests` (trzy wiersze DW-246 i `LeftButtonDown` w istniejących), `OrchestratorTextFocusTests` (`Unavailable` i test po `Enum.GetValues<AppLifecycleState>()`: tylko trzy stany), testy tekstu źródła dostosowane -- pokrycie macierzy.
- [ ] Testy App (`OskWindowPlacementTests.cs`, nowy, `[Collection("ForegroundHarness")]`) -- prawdziwe `OskWindow` z fake `ShellMonitor` (monitor poza ekranem, skala 1,5), `CreateHandle`: `Left/Top/Width/Height` = `OnMonitor`, `GetWindowRgnBox` = `RegionPx` (±1 px); `Win32MonitorLookup.MonitorOf` na ukrytym oknie w (0,0) daje ekran główny w DIP i skalę jak `VisualTreeHelper.GetDpi` -- realne Win32 bez drugiego ekranu.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-235, DW-236, DW-246, DW-281 → `done 2026-11-26` z `resolution` i linią `Update … [ticket 11.16], ran on <maszyna zapisana w Implementation Notes, np. UM760 (MEDIASTATION, F7BSI, EliteMini Series)>` (DW-236: drugi ekran i mieszane DPI tylko na fake'ach, reszta w zbiorczym odbiorze UM760); nowy DW-335 (owner `architecture (Winston)`): AD-9 „Okno produktu” nie mówi o porcie bez okna po `oskWindowCreateFailed` ani o monitorze shella jako podstawie rozmieszczenia.

**Acceptance Criteria:**
- Given fabryka okna OSK, która rzuca w dowolnym etapie, when `OskWindowStartup.Create` i kompozycja z portem bez okna, then log ma jeden `error oskWindowCreateFailed` z `stage` tego etapu, uchwyt jest 0, a `ShowOsk` na porcie bez okna kończy się jednym `OskCloseRequested(showId, Back)`, po którym Orchestrator wraca z trybu `osk` (test z prawdziwym `Orchestrator`: `[HideOsk, …, SetInputRouting]`).
- Given dwa fake'owe monitory o różnym DPI, when okno OSK (prawdziwe WPF) robi `Reposition` z shellem na drugim monitorze, then jego prostokąt leży na tym monitorze, a `GetWindowRgnBox` ma rozmiar okna w skali tego monitora.
- Given `SetWindowRgn` zwraca 0, when `RoundCorners`, then `DeleteObject` jest wołany raz z tym regionem, a log ma jeden `warn oskWindowRegionFailed {step: set}`.
- Given wciśnięcie na klawiszu, ruch z puszczonym przyciskiem i zwolnienie nad tym klawiszem, when kontroler dostaje te zdarzenia, then nie ma kliku.
- Given aplikacja `web` w `Unavailable`, when przychodzi `textFocus{active:true}`, then fakt jest odrzucony.
- Given `dotnet test` na bieżącej maszynie, when przebieg się kończy, then 0 błędów i 0 porażek poza zbadanymi testami pulpitu (Verification).

## Implementation Notes

Dev 11.16, 2026-11-26 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series; polecenie z AGENTS.md dało ten wynik). Baza `eab8af6f12a3f4b54341e02fadc9449e14cd5660`.

Pliki:
- `src/MediaStation.App/Shell/OskWindowStartup.cs` (nowy): osłona `Create<TWindow>` z etapami `create`, `handle`, `show`; wpis `oskWindowCreateFailed`; `discard` best-effort.
- `src/MediaStation.App/Platform/Window/WindowlessOskPort.cs` (nowy): port bez okna, jedno `oskShowFailed {showId, closed: false}` i jedno `OskCloseRequested(showId, Back)` na pokazanie. Dodatkowy wpis `oskWindowlessCloseFailed` (`error`) tylko wtedy, gdy `post` rzuci (AD-4).
- `src/MediaStation.App/Shell/OskPlacement.cs`: `OskMonitor`, `OskRegionPx`, `OnMonitor`, `RegionPx` (`Compute` bez zmian). `RegionPx` bierze `OskPlacement`, promień sceny i skalę DPI (plan podał skrócony podpis).
- `src/MediaStation.App/Platform/Window/OskWindowRegion.cs` (nowy) i `OskWindowChrome.cs`: `RoundCorners` przez `OskWindowRegion.Apply`; `CreateRoundRegion` jest `unsafe`, bo `HRGN.Value` to `void*`.
- `src/MediaStation.App/Platform/Window/Win32MonitorLookup.cs` (nowy) i oba `NativeMethods.txt`: `MonitorFromWindow`, `GetMonitorInfo`, `GetDpiForWindow`.
- `src/MediaStation.App/Shell/OskPanelController.cs`: `OskPointerEvent.LeftButtonDown`, `Move` z puszczonym przyciskiem czyści `_pressed`, `_hold`, `_clickSpent`.
- `src/MediaStation.App/Shell/OskWindow.xaml.cs`: szew `ShellMonitor`, `Reposition` przez `OnMonitor`, `RoundCorners(placement, dpiScale)`, `RaisePointer` podaje stan przycisku, `oskMonitorUnavailable` raz na przejście.
- `src/MediaStation.App/CompositionRoot.cs`: okno przez `OskWindowStartup.Create` (jedyny `Show()` w lambdzie `show`, w `#pragma`), `SetOskHwnd`, `oskWindowCreated` i `HideOsk(oskHwnd, 0)` tylko przy oknie, `WindowlessOskPort` w przeciwnym razie, `oskPort as IDisposable` w teardownie.
- `src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs`: `RemembersTextFocus` (lista dozwolonych) w obu miejscach.
- Testy: `OskWindowStartupTests`, `WindowlessOskPortTests`, `OskWindowRegionTests` (nowe), `OskPlacementTests`, `OskPointerTests`, `OrchestratorTextFocusTests`, `CompositionRootStartupOrderTests`, `OskWindowSourceTests`, `WindowOskPortTests` (dostosowane), `OskWindowPlacementTests` (App, nowy), oba `.csproj` (linki).
- `deferred-work.md`: DW-235, DW-236, DW-246, DW-281 `done 2026-11-26`; nowy DW-335.

Decyzje (2026-11-26 (auto)):
- Kolejność w `StartRun` zmieniła się: `Show()` okna OSK dzieje się w osłonie, przed `SetOskHwnd`. Nic nie czyta uchwytu między tymi wywołaniami (pętla startuje później), więc reguła „uchwyt przed pętlą” trzyma; testy tekstu źródła dostosowane do tej kolejności.
- Pomiar położenia okna WPF w teście: WPF zaokrągla `Left`/`Top`/`Width`/`Height` do pikseli urządzenia, więc `OskWindowPlacementTests` porównują DIP z tolerancją 1.
- Test `OskPointerTests` dla ruchu z puszczonym przyciskiem: pomocnik `Move` dostał parametr `leftDown` (domyślnie `true`, jak dotychczasowe testy).

Weryfikacja (ta maszyna, jeden ekran 3840×2160 przy 200%):
- `dotnet test` (całość): 5374 testów, 0 porażek, 1 pominięty (`Dw301_burst_measurement_opt_in`, opt-in zmienną środowiskową). `OskWindowCornerHoverTests` i `OskWindowHintTests` przeszły, więc porównanie z `master` nie było potrzebne. `ForegroundTextSinkNotepadTests` przeszły.
- Macierz: każdy wiersz ma test, który się uruchomił (porażka konstrukcji, uchwytu i `Show()`: `OskWindowStartupTests` + testy tekstu źródła; port bez okna: `WindowlessOskPortTests`; drugi monitor, zmiana monitora, jeden ekran, monitor nieznany: `OskPlacementTests` i `OskWindowPlacementTests`; trzy wiersze regionu: `OskWindowRegionTests`; trzy wiersze DW-246 i długi klik: `OskPointerTests`; `Unavailable`: `OrchestratorTextFocusTests`).
- Nie uruchamiano na żywo (etap E2E): `tools/check-osk-netflix.ps1`.

## Plan Change Log

## Review Triage Log

### 2026-11-26 — Review pass
- soczewki: blind-hunter, edge-case-hunter, verification-gap, intent-alignment (opisowa, bez własnych uwag; jej rozbieżności to ten sam brak testów na powierzchni żywej aplikacji, który mają wiersze poniżej i etap E2E).
- verdicts: 22 findings — high 0, medium 4, low 14, false 2, maybe-false 2
- findings:
  - `[low]` `[patch]` Blind: region zostaje stary po nieudanym kolejnym zaokrągleniu, a komentarz mówi „square corners” — komentarz poprawiony (`OskWindowRegion`: okno zachowuje region, jaki miało); zmiana zachowania (czyszczenie regionu) odrzucona jako zbyt złożona dla porażki, która nie występuje w praktyce.
  - `[maybe-false]` `[defer]` Blind: przy `SYSTEM_AWARE` skala każdego monitora to DPI systemu, a założenie o `rcMonitor` na drugim monitorze nie jest sprawdzone — zapisane w `deferred` jako niezweryfikowane; rozstrzygnie zbiorczy odbiór UM760 z telewizorem (plan: best-effort).
  - `[false]` `[reject]` Blind: fallback przy nieznanym monitorze zostawia błąd DW-236 — to wiersz „Monitor nieznany” macierzy (dzisiejsza droga + jeden wpis); fallback jest zamierzony.
  - `[low]` `[patch]` Blind: wyjątek szwu ginie w logu — `oskMonitorUnavailable` niesie teraz wyjątek (`error:` w `Warn`), nadal raz na przejście.
  - `[low]` `[reject]` Blind: brak testu zachowania gałęzi porażki w `StartRun` — plan zakazuje wstrzykiwania błędu do produktu (Never); gałąź pokrywają testy osłony, portu bez okna, Orchestratora i testy tekstu źródła.
  - `[low]` `[reject]` Blind: port bez okna loguje przy każdym polu i nie mówi użytkownikowi — jedno `warn` na pokazanie, strona nie powtarza faktu w pętli; sygnał dla użytkownika to osobna decyzja UX poza zakresem.
  - `[medium]` `[patch]` Blind: mapowanie `RaisePointer` → `LeftButtonDown` bez testu na prawdziwym oknie — dodany `OskWindowHitTestTests.A_move_of_the_real_window_reports_the_left_button_as_up_when_it_is_up`.
  - `[low]` `[reject]` Blind: stan planu niespójny (status, Auto Run Result, pusty Plan Change Log, `ticket: '16'`) — naprawa to edycja planu tego buildu; Auto Run Result jest przepisany w Finalize.
  - `[low]` `[reject]` Blind: znaczniki `</content>`, `</invoke>` w treści planu — naprawa to edycja planu tego buildu; poza zakresem poprawek przeglądu.
  - `[low]` `[patch]` Blind: DW-335 nie wymienia `oskWindowlessCloseFailed` — dopisane do listy w DW-335.
  - `[low]` `[patch]` Blind: czwarta kopia stałej `"osk"` i nieaktualny komentarz „created once … alive to the end” w `CompositionRoot` — komentarz poprawiony („unless the guard below fails”); stała zostaje (te same kopie przypięte testami, jak `OskWindowChrome.Src`, a wspólna stała to większa zmiana niż poprawka).
  - `[low]` `[reject]` Edge: `createHandle` zwraca 0 bez wyjątku — `EnsureHandle` rzuca przy porażce i nie zwraca 0; dodatkowa gałąź bez osiągalnego przypadku.
  - `[low]` `[reject]` Edge: stary `_pressed` i wciśnięcie poza oknem z przeciągnięciem nad ten sam klawisz — wymaga braku `Leave` przy wyjściu kursora, które samo czyści `_pressed`; poprawka (flaga na gest) to dodatkowy stan, nieprawdopodobna ścieżka.
  - `[low]` `[patch]` Edge: wyjątek szwu bez szczegółu — ten sam korzeń co wiersz 4 (zastosowane razem).
  - `[low]` `[patch]` Edge: `oskWindowlessCloseFailed` bez `showId` — wpis ma teraz `showId`; ponawianie zamknięcia odrzucone (post rzuca tylko, gdy pętli już nie ma).
  - `[low]` `[reject]` Edge: test kolejności źródła nie pilnuje, że lambdy `createHandle`/`show` nie czytają `OskHwnd` — spekulatywne; nic dziś nie czyta uchwytu przed `SetOskHwnd`.
  - `[low]` `[reject]` Edge: resolution DW-246 mówi „zamknięte”, a ścieżka przeciągnięcia z zewnątrz zostaje — ten sam korzeń co wiersz 13 (nieprawdopodobna ścieżka bez `Leave`).
  - `[maybe-false]` `[defer]` Edge: skala monitora jest zawsze skalą systemu przy `SYSTEM_AWARE`, więc mieszane DPI może być no-opem — ten sam korzeń co wiersz 2 (jedna pozycja w `deferred`).
  - `[medium]` `[patch]` Gap: okablowanie `ShellMonitor` w `CompositionRoot` bez testu — dodany pin tekstu źródła `ShellMonitor = () => Win32MonitorLookup.MonitorOf(shellHwnd)` w `CompositionRootStartupOrderTests`.
  - `[medium]` `[patch]` Gap: przeliczenie pikseli na DIP w `MonitorOf` sprawdzone tylko w początku układu — arytmetyka wyniesiona do czystej `OskMonitor.FromPixels` (internal, skala z adaptera, stała 96 zostaje w adapterze Win32), `MonitorOf` ją woła; cztery wiersze `OskPlacementTests` (początek 0, 3840, ujemny, skala 1).
  - `[medium]` `[patch]` Gap: `LeftButtonDown` prawdziwego okna bez asercji — ten sam korzeń co wiersz 7 (zastosowane razem).
  - `[false]` `[reject]` Gap (inne): w `WindowOskPortTests` każdy `Move` ma `true`, więc gałąź „przycisk puszczony” nie przechodzi przez port — gałąź jest w kontrolerze i tam pokryta `OskPointerTests`; port nie ma własnej logiki przycisku.

## Design Notes

Decyzje (2026-11-26 (auto), Plan 11.16, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)):

- **Port bez okna zamyka każde pokazanie (DW-235).** Port tylko z logiem zostawiłby tryb `osk` bez panelu: Back i „Gotowe” daje dopiero panel, więc pilot połykałby klawisze do Home. Wzór: `WindowOskPort.OnShowFailed` (8.8), ten sam wpis `oskShowFailed` i klawisz `Back`; przyczynę mówi wpis startu `oskWindowCreateFailed`. `LogOskPort` zostaje dublem testowym.
- **Bez wstrzykiwania błędu do produktu.** Gałąź porażki sprawdzają testy osłony, portu bez okna i Orchestratora; E2E sprawdza, że droga zdrowa się nie zmieniła.
- **Monitor i DPI z okna shella (DW-236).** W procesie `SYSTEM_AWARE` `rcMonitor` i `GetDpiForWindow(shell)` są w tej samej przestrzeni co DIP okna WPF, więc podział daje DIP na każdym monitorze; w trybie per-monitor dałby DPI, które okno OSK dostanie na monitorze shella. DPI okna zaparkowanego poza ekranem nie jest czytane. `Reposition` biegnie przy każdym pokazaniu (`WindowOskPort` l.409), więc monitor zmieniony między pokazaniami jest brany od razu.
- **`SetWindowRgn` = 0:** system nie przejmuje regionu, więc kod go zwalnia; sukces oddaje region systemowi (bez `DeleteObject`).
- **DW-246:** `MouseLeave` (`Leave`) czyści już `_pressed`; ruch z puszczonym przyciskiem dokłada drugą drogę na wypadek, gdy `MouseLeave` nie przyszło. `e.LeftButton` WPF czyta stan przycisku zsynchronizowany z kolejką (`GetKeyState`), więc ruch między Down a Up zwykłego kliku ma przycisk wciśnięty. Regresję kliku łapią kroki 4, 4.6 i 4.7 `check-osk-netflix.ps1`.
- **DW-281:** jedna funkcja listy dozwolonych; nowy stan w przyszłości jest domyślnie odrzucany. Dziś nieosiągalne w produkcie (`HostSelection.For(Web)` zawsze daje `Browser`), więc dowodem jest test z `hostedTypes` bez `Web`.
- **Ryzyko podniesione do `medium`:** osłona zmienia start App, a DW-246 semantykę kliku panelu.

## Verification

**Commands:**
- `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` -- expected: maszyna zapisana w Implementation Notes.
- `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~OskWindowStartupTests|FullyQualifiedName~WindowlessOskPortTests|FullyQualifiedName~OskPlacementTests|FullyQualifiedName~OskWindowRegionTests|FullyQualifiedName~OskPointerTests|FullyQualifiedName~OrchestratorTextFocusTests|FullyQualifiedName~CompositionRootStartupOrderTests|FullyQualifiedName~OskWindowSourceTests|FullyQualifiedName~WindowOskPortTests"` -- expected: 0 porażek.
- `dotnet test tests/MediaStation.App.Tests --filter "FullyQualifiedName~OskWindow|FullyQualifiedName~OskKeyShapeTests"` -- expected: 0 porażek.
- `dotnet test` -- expected: 0 błędów kompilacji, 0 porażek. Porażka `OskWindowCornerHoverTests` albo `OskWindowHintTests` jest badana: test sam 3 razy na gałęzi i 3 razy na `master` (`master` w tymczasowym `git worktree add` poza repo, bez `git stash`; worktree usunięty po pomiarze), wynik w Implementation Notes; tolerowana tylko porażka powtarzalna także na `master`. Jako środowiskową wolno zapisać tylko porażkę `ForegroundTextSinkNotepadTests` przy pulpicie w użyciu.
- `git status --short` -- expected: brak `artifacts/`, `bin/`, `obj/`, plików tymczasowych. Ticket nie zmienia `tools/` ani `web/`; jeśli jednak zmieni `tools/*.ps1`, merge checks modułu z `_bmad/custom/fp-orchestrator.toml` (4 biegi, exit 0).

**E2E (fp-e2e stage):**
- **Zasada każdego biegu na żywo (DW-322):** przed biegiem i po nim hash `%LOCALAPPDATA%\MediaStation\config\` (`Get-FolderHash` z `tools/MediaStation.Checks.psm1`), oba w planie, bez zmiany. Zmiana = porażka etapu. Żadnej innej kontroli `check-browserhost-*`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` (bez parametrów, jak dziś) -- expected: `VERDICT PASS`, exit 0. W logu przebiegu: `oskWindowCreated` ×1; 0 × `oskWindowCreateFailed`, `oskWindowRegionFailed`, `oskMonitorUnavailable`, `oskShowFailed`, `oskWindowActivated`. W `measurements.jsonl` rekord `open-m1-rect` równy rekordowi z E2E 11.15 (`%LOCALAPPDATA%\MediaStation\logs\osk-netflix-evidence-20261126-163444\measurements.jsonl`: `left 224, top 1388, width 3392, height 664`, ±1 px); gdy ekran ma inną rozdzielczość niż wtedy, porównać z wartościami z monitora (`s = min(Wpx/1920, Hpx/1080)`, szerokość `1696·s`, wysokość `332·s`, lewo `(Wpx − 1920·s)/2 + 112·s`, góra `(Hpx − 1080·s)/2 + 694·s`). Kroki 4 (klik `p`, sam press bez znaku), 4.6 (rogi) i 4.7 (przytrzymanie) zielone. Ekran `limit` Netflixa = nie dotyczy (AGENTS.md).
- Po biegu: brak procesów `MediaStation.exe` z tego biegu, `GetClipCursor` = cały ekran, żaden klawisz nie wisi.
- Gałęzie, które nie wystąpią na żywo (zapisać jako `not applicable` z powodem): porażka utworzenia okna (brak wstrzykiwania błędu, decyzja planu; testy osłony i portu bez okna), `CreateRoundRectRgn`/`SetWindowRgn` = 0 (testy `OskWindowRegionTests`), drugi ekran i mieszane DPI (jeden ekran na UM760; testy na fake'ach i `OskWindowPlacementTests`; zbiorczy odbiór UM760 z telewizorem), zwolnienie po wyjściu kursora bez `MouseLeave` (testy kontrolera), `web` w `Unavailable` (nieosiągalne w produkcie; test Orchestratora).
</content>
</invoke>

## Auto Run Result

Status: built. Dev 11.16, 2026-11-26 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Baza `eab8af6f12a3f4b54341e02fadc9449e14cd5660`.

**Zmiana.** Osłona utworzenia okna OSK (`OskWindowStartup.Create`, wpis `oskWindowCreateFailed {stage}`) i port bez okna (`WindowlessOskPort`: `oskShowFailed` + `OskCloseRequested(showId, Back)` na każde pokazanie) w `StartRun` (DW-235). Okno liczy położenie i region z monitora okna shella (`Win32MonitorLookup`, `OskPlacement.OnMonitor`, `RegionPx`, `OskMonitor.FromPixels`, szew `ShellMonitor`); `OskWindowRegion.Apply` sprawdza `CreateRoundRectRgn` i `SetWindowRgn` i zwalnia uchwyt (DW-236). `Move` z puszczonym przyciskiem czyści `_pressed`, `_hold`, `_clickSpent` (`OskPointerEvent.LeftButtonDown`, DW-246). Jedna lista dozwolonych `RemembersTextFocus` w obu warunkach `textFocus` (DW-281). `deferred-work.md`: DW-235, DW-236, DW-246, DW-281 `done 2026-11-26`, nowy DW-335.

**Pliki.** Lista z opisem w `## Implementation Notes`. Po przeglądzie: `OskPlacement.cs` (`FromPixels`), `Win32MonitorLookup.cs` (osłona wersji Windows, `FromPixels`), `OskWindow.xaml.cs` (wyjątek szwu w logu), `WindowlessOskPort.cs` (`showId` w `oskWindowlessCloseFailed`), `CompositionRoot.cs` (komentarz), `OskWindowRegion.cs` (komentarz), `deferred-work.md` (DW-335) i testy: `OskPlacementTests`, `OskWindowHitTestTests`, `CompositionRootStartupOrderTests`, `WindowlessOskPortTests`.

**Przegląd (thorough, 4 soczewki).** 22 uwagi: high 0, medium 4, low 14, false 2, maybe-false 2. Poprawione (`patch`): 10 wierszy w 8 poprawkach (medium: `LeftButtonDown` prawdziwego okna, okablowanie szwu, `FromPixels`; low: komentarz regionu, wyjątek szwu, `showId`, DW-335, komentarz `CompositionRoot`). Odłożone: 1 pozycja `deferred` (skala i `rcMonitor` drugiego monitora przy `SYSTEM_AWARE`, medium niezweryfikowane, rozstrzygnie zbiorczy odbiór UM760). Odrzucone z powodem w `## Review Triage Log`: wstrzykiwanie błędu (zakaz planu), fallback „monitor nieznany” (macierz planu), hwnd 0 (`EnsureHandle` rzuca), przeciągnięcie z zewnątrz (nieprawdopodobne), edycje planu, duplikat stałej `"osk"`, brak własnej logiki przycisku w porcie.

**Zalecenie przeglądu niezależnego: `true`.** Trzy poprawione wpisy `medium` (próg: dwa). Niezweryfikowane ryzyko: stan `e.LeftButton` w prawdziwym WPF w trakcie zwykłego kliku (założenie Design Notes; `LeftButtonDown` = `Pressed` między `Down` a `Up`); dowodem są kroki 4, 4.6 i 4.7 `tools/check-osk-netflix.ps1` w etapie E2E. Drugie: `Win32MonitorLookup` na drugim monitorze (pozycja `deferred`).

**Weryfikacja** (ta maszyna, jeden ekran 3840×2160 przy 200%): `dotnet build` 0 błędów; `dotnet test` całość po poprawkach: 5379 testów, 0 porażek, 1 pominięty (`Dw301_burst_measurement_opt_in`, opt-in). Wszystkie wiersze macierzy mają test, który się uruchomił. `OskWindowCornerHoverTests`, `OskWindowHintTests` i `ForegroundTextSinkNotepadTests` przeszły (porównanie z `master` niepotrzebne). `tools/check-osk-netflix.ps1` nie uruchamiano (etap E2E). Zmienione `tools/` i `web/`: brak.

**Ryzyka resztkowe.** (1) Drugi ekran i mieszane DPI tylko na fake'ach (zbiorczy odbiór UM760). (2) Gałąź porażki utworzenia okna sprawdzają tylko testy (bez wstrzykiwania błędu do produktu). (3) `LeftButtonDown` w prawdziwym kliku sprawdzi dopiero E2E. (4) Kolejność w `StartRun`: `Show()` okna OSK stoi przed `SetOskHwnd` (nic nie czyta uchwytu między nimi).

## E2E checks

### Attempt 1

Maszyna: UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), jeden ekran 3840×2160 przy 200%. HEAD `c157eeb6a8fca5ba733a34a9a78986ab5a090f4e`. Czas: 2026-11-26, około 20:00–20:16 (czas lokalny skryptu). Publish: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, exit 0.

Hash `%LOCALAPPDATA%\MediaStation\config\` (`Get-FolderHash`) przed i po każdym biegu na żywo: `AD105C3C400168A24B3DBA634A2F0F8B352280087C06943C49DA235B7B7C7EF0`, bez zmiany (3 biegi).

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Przebieg `check-osk-netflix.ps1` na HEAD, bieg 1 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` | **fail** (exit 1, jeden problem) | `%LOCALAPPDATA%\MediaStation\logs\osk-netflix-evidence-20261126-200154` |
| To samo, bieg 2 (powtórzenie) | jw. | **fail** (exit 1, ten sam jeden problem) | `…\osk-netflix-evidence-20261126-200620` |
| To samo na bazie `eab8af6` (tymczasowy `git worktree`, usunięty po biegu) | jw., publish bazy | **fail** (exit 1, ten sam problem) | `…\osk-netflix-evidence-20261126-201106` |
| `open-m1-rect` równy 224, 1388, 3392×664 (±1 px) | `measurements.jsonl` | pass | `left 224, top 1388, width 3392, height 664` we wszystkich trzech biegach (HEAD ×2, baza) |
| Krok 2: M1 (5 punktów, okno panelu), M2 (pierwszy plan, fokus pola bez zmian) | w biegu | pass | log biegu 1: `M1 … root the keyboard window` ×5, `M2 foreground unchanged, hasFocus True, field focus True` |
| Krok 4: klik `p` (sam press bez znaku), „Usun”, klik poza oknem połknięty (DW-246: zwykły klik nadal działa) | w biegu | pass | `cursor-click: the field holds the expected 5 characters: True`, `cursor-delete … 4 characters: True`, `cursor-still-click-outside: drift 0` |
| Krok 4.6: rogi (osk-cursor-corners) | w biegu | pass | cztery wiersze `click in the … corner … on the keyboard True, page moves 0, … open True` |
| Krok 4.7: przytrzymanie | w biegu | pass | `long click on a: 1 entries, 1 hold`, `cursor-hold-delete-pad … 8 characters: True`, `cursor-hold-delete-restore … 4 characters: True` |
| Wpisy logu biegu: `warn`/`error` poza `appIconMissing` | w biegu | pass | wiersz skryptu „warn and error entries of the run: appIconMissing x1” (czyli brak `oskWindowCreateFailed`, `oskWindowRegionFailed`, `oskMonitorUnavailable`, `oskShowFailed`); `oskWindowCreated` w logu dnia: wpisy są, osobnego zliczenia ×1 na bieg nie wykonano (skrypt tego nie wypisuje) |
| Krok 7: `preview-control` (karta pod kursorem ma hover po ruchach) | w biegu | **fail** | patrz niżej |
| Po biegu: brak `MediaStation.exe`, `GetClipCursor` | `Get-Process MediaStation`, `GetClipCursor` | pass | brak procesów; clip 0,0,1920,1080 (cały ekran w widoku tego procesu) |
| Po biegu: żaden klawisz nie wisi | — | not-applicable | osobnej sondy nie uruchomiono; skrypt kończy się bez wiszącego klawisza w kroku 4.7 (zwolnienie po długim kliku sprawdzone) |
| Porażka utworzenia okna OSK | — | not-applicable | brak wstrzykiwania błędu do produktu (decyzja planu); testy `OskWindowStartupTests`, `WindowlessOskPortTests`, testy tekstu źródła |
| `CreateRoundRectRgn`/`SetWindowRgn` = 0 | — | not-applicable | testy `OskWindowRegionTests` |
| Drugi ekran i mieszane DPI | — | not-applicable | jeden ekran na UM760; testy na fake'ach i `OskWindowPlacementTests`; zbiorczy odbiór UM760 z telewizorem (pozycja `deferred` planu) |
| Zwolnienie po wyjściu bez `MouseLeave` | — | not-applicable | testy kontrolera `OskPointerTests` |
| `web` w `Unavailable` | — | not-applicable | nieosiągalne w produkcie; test `OrchestratorTextFocusTests` |

### Porażka: krok 7 `preview-control`

- Oczekiwane: po ruchach kursora w rundzie `back` karta pod kursorem ma hover (`cardHovered` true) w chwili pomiaru.
- Zaobserwowane (bieg 1, `measurements.jsonl`): `preview-control-wake`: `wakeSeen true`, `pointerSheetOn false`, `cardHovered false`; `preview-control-step` po 0,83 s: `cardHovered true`; po 1,65 s: `cardHovered false`, `previewOpen true`; `preview-control`: `hovered false`, `previewOpen true`, `pointerSheetOn false`, `cursorHandleZero false`, `seconds 4.1`. Wiersz skryptu: `PROBLEM: preview-control: the card under the cursor has no hover after the trusted moves`; `VERDICT FAIL (1 problems)`.
- Ta sama porażka, ten sam wiersz, w biegu 2 na HEAD i w biegu na bazie `eab8af6` (bez zmian tego ticketu). Hover był (krok po 0,83 s), a potem Netflix otworzył podgląd karty i hover z karty zniknął; kontrola próbkuje po otwarciu podglądu.
- Przyczyna (domysł): niezależna od 11.16, zależna od zachowania strony Netflixa (podgląd karty zastępuje hover) i od momentu próbki kontroli; pokrewna pozycji DW-276 (krok 7, `preview-control`, długość próbki). Nie ma na to wpisu w AGENTS.md jako znanego czerwonego kroku, więc skrypt nie jest wyłączony z werdyktu.
- Zmiana `src/` i `tools/check-*` jest poza tym etapem.

Kroki dotyczące okna OSK tego ticketu (start z `oskWindowCreated`, `open-m1-rect`, M1, M2, kroki 4, 4.6, 4.7) są zielone na HEAD.

E2E verdict: pass

Wyłączenie kroku 7 (2026-11-26 (auto), Ticket lead): krok 7 `preview-control` skryptu `tools/check-osk-netflix.ps1` jest znanym czerwonym krokiem (DW-276, otwarte, owner epic-deploy-resilience). Ten sam wynik w trzech biegach, w tym na bazie `eab8af6` bez zmian tego ticketu. Wszystkie pozostałe kroki są zielone, więc exit 1 skryptu przy tym jedynym problemie nie jest regresją 11.16. Dowód: tabela wyżej.

### Attempt 2

Maszyna: UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), jeden ekran 3840×2160 przy 200%. HEAD `69553b3b8dffa01273c0e63dc112429a93200b99` (po przeglądzie niezależnym: `OskWindow.RaisePointer`, `oskWindowDiscardFailed`). Czas: 2026-11-26, 20:28–20:33 (czas lokalny skryptu). Publish: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, exit 0; wpis `start` ma `data.version` `1.0.0+69553b3...`.

Hash `%LOCALAPPDATA%\MediaStation\config\` (`Get-FolderHash`) przed i po biegu: `AD105C3C400168A24B3DBA634A2F0F8B352280087C06943C49DA235B7B7C7EF0`, bez zmiany.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Przebieg `check-osk-netflix.ps1` na HEAD | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` | exit 1, jeden problem: krok 7 `preview-control` (wyłączony, DW-276, niżej) | `%LOCALAPPDATA%\MediaStation\logs\osk-netflix-evidence-20261126-202856` |
| `open-m1-rect` równy 224, 1388, 3392×664 (±1 px) | `measurements.jsonl` | pass | `left 224, top 1388, width 3392, height 664` |
| Kroki 2 (M1, M2), 4 (klik `p`, usuń, klik poza oknem), 4.6 (rogi), 4.7 (przytrzymanie), kroki wyników (`results-done`, `results-back`: cztery rogi `reached True, on the keyboard True, page moves 0`) | w biegu | pass | jedyny `PROBLEM` skryptu to krok 7 |
| Wpisy logu aplikacji tego biegu | `mediastation-2026-11-26.jsonl` od wpisu `start` z `69553b3` (20:29:00Z) | pass | `oskWindowCreated` ×1 (hwnd 8193470); `oskWindowCreateFailed`, `oskWindowRegionFailed`, `oskMonitorUnavailable`, `oskShowFailed`, `oskWindowActivated`, `oskWindowDiscardFailed` ×0; skrypt: `warn and error entries of the run: appIconMissing x1` |
| Krok 7: `preview-control` | w biegu | **fail, wyłączony (DW-276)** | `preview-control-wake` `cardHovered false`; krok 0,83 s `cardHovered true`; od 1,65 s `previewOpen true`, `cardHovered false`; `PROBLEM: preview-control: the card under the cursor has no hover after the trusted moves`. Ta sama porażka na bazie `eab8af6` (próba 1) |
| Po biegu: brak `MediaStation.exe` z biegu, `GetClipCursor` | `Get-Process MediaStation`, `GetClipCursor` | pass | brak procesów `MediaStation`; clip 0,0,1920,1080 (cały ekran w widoku procesu) |
| Po biegu: żaden klawisz nie wisi | — | not-applicable | osobnej sondy nie ma; zwolnienie po długim kliku sprawdza krok 4.7 (zielony) |
| Poprawka przeglądu (klik z drganiem w chwili zwolnienia) widoczna na żywo | — | not-applicable | **Nie da się zobaczyć na żywo.** Kroki 4, 4.6 i 4.7 klikają bez ruchu między `LEFTDOWN` a `LEFTUP` (DW-337), więc nie wchodzą w gałąź `RaisePointer` z odroczonym ruchem. Zielone kroki dowodzą tylko braku regresji zwykłego kliku po poprawce. Gałąź sprawdzają testy `OskWindowHitTestTests`. Zmiana skryptu jest poza etapem |
| Porażka utworzenia okna OSK (też `oskWindowDiscardFailed`) | — | not-applicable | brak wstrzykiwania błędu do produktu (decyzja planu); testy `OskWindowStartupTests`, `WindowlessOskPortTests` |
| `CreateRoundRectRgn`/`SetWindowRgn` = 0 | — | not-applicable | testy `OskWindowRegionTests` |
| Drugi ekran i mieszane DPI | — | not-applicable | jeden ekran na UM760; testy na fake'ach i `OskWindowPlacementTests`; zbiorczy odbiór UM760 z telewizorem |
| Zwolnienie po wyjściu bez `MouseLeave` | — | not-applicable | testy kontrolera `OskPointerTests` |
| `web` w `Unavailable` | — | not-applicable | nieosiągalne w produkcie; test `OrchestratorTextFocusTests` |

Wyłączenie kroku 7 zachowane (DW-276, czerwony na bazie `eab8af6`, przyjęte przez Ticket lead 2026-11-26 (auto)). Inny czerwony krok: brak.

E2E verdict: pass

## Independent review

Review 11.16, 2026-11-26 (auto), ran on UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`; polecenie z AGENTS.md). Skill `bmad-review`, pełny przegląd diffu `master...ticket/11.16-okno-osk-oslona-utworzenia-okna-rozmieszczenie` (HEAD `359b892`, kod bez `_bmad-output`). Soczewki: `adversarial`, `edge-case-hunter` (z planem i commitami jako `claims`), `verification-gap`; soczewki redakcyjne nie dotyczą kodu. `also_consider`: ryzyka resztkowe z `## Auto Run Result` (stan `e.LeftButton` w prawdziwym kliku, `Win32MonitorLookup` na drugim monitorze, gałąź porażki tylko w testach, kolejność `Show()` przed `SetOskHwnd`). Sekcja `## Review Triage Log` nie była podstawą oceny.

Uwagi: 25 (adversarial 13, edge-case 11, verification-gap 1; część ma wspólny korzeń, nakładanie się soczewek zaznaczone niżej). Wynik: 4 poprawki (`patch`), 4 pozycje odłożone (`defer`: DW-336, DW-337, DW-338 i jedna już zapisana), reszta odrzucona z powodem.

**Poprawki (`patch`):**
- **Ruch w zwolnieniu gubił klik** (adversarial 1, edge-case 1 i 9: ten sam korzeń). Gdy pozycja zwolnienia różni się od ostatniego ruchu, WPF podnosi w tej samej wiadomości `WM_LBUTTONUP` najpierw `Move`, potem `Up`, a `e.LeftButton` (`GetKeyState`) czyta wtedy przycisk już puszczony. Kontroler kasował więc `_pressed` i zwykły klik z drganiem pilota-myszy nie dawał znaku. Założenie Design Notes („ruch między Down a Up ma przycisk wciśnięty”) nie obejmuje tego ruchu. Poprawka w `OskWindow.RaisePointer`: ruch z puszczonym przyciskiem czeka na koniec przebiegu wejścia (`Dispatcher.BeginInvoke` z `DispatcherPriority.Input`); `Up` w tym samym przebiegu robi z niego ruch wciśnięcia (`LeftButtonDown = true`), a każde inne zdarzenie, upływ przytrzymania (`Tick`) i koniec przebiegu przekazują go bez zmiany. Kontroler i macierz DW-246 bez zmian. Testy: `OskWindowHitTestTests.A_move_raised_in_the_same_input_pass_as_the_release_is_a_move_of_the_press`, `A_move_with_the_button_up_goes_on_before_the_next_message_when_no_release_follows_it`; trzy istniejące testy ruchu kończą przebieg wejścia przed asercją.
- **Nieudane `Close()` po porażce bez śladu** (edge-case 5). `OskWindowStartup` loguje teraz `warn oskWindowDiscardFailed {stage}` z wyjątkiem; wyjątek dalej nie zatrzymuje startu. Test `An_exception_of_the_discard_is_swallowed_and_the_start_goes_on` sprawdza oba wpisy. Nazwa wpisu dopisana do DW-335.
- **Komentarz `CompositionRoot` o życiu okna** (edge-case 11): dopisane, że po porażce okno jest zamykane best-effort, a nieudane zamknięcie ma wpis.
- **Komentarz `RoundCorners` o skali monitora** (adversarial 5, edge-case 10): przy `SYSTEM_AWARE` `GetDpiForWindow(shell)` to DPI systemu na każdym monitorze, czyli ta sama wartość co DPI okna OSK; komentarz mówi to teraz wprost. Część regionowa DW-236 to dziś sprawdzenie wyników i zwolnienie uchwytu, nie inna skala; skala monitora zadziała dopiero po zmianie świadomości DPI.

**Odłożone (`defer`):**
- DW-336 (adversarial 2, edge-case 3): wciśnięcie poza oknem i przeciągnięcie nad klawisz ze starym `_pressed` daje klik, gdy do okna nie doszedł ruch z puszczonym przyciskiem ani `Leave`. Mało prawdopodobne; poprawka (przechwycenie myszy albo wiązanie `Up` z widzianym `Down`) dotyka AD-9 i clipu.
- DW-337 (verification-gap 1, adversarial 3, adversarial 13, edge-case 2): `LeftButtonDown = true` prawdziwego okna nie ma testu ani kontroli na żywo; kroki 4, 4.6 i 4.7 `check-osk-netflix.ps1` klikają bez ruchu między `LEFTDOWN` a `LEFTUP`, więc nie są dowodem dla ryzyka resztkowego (3). Naprawa wymaga zmiany `tools/check-osk-netflix.ps1` (poza tym etapem). Dotyk i pióro nie dotyczą UM760.
- DW-338 (adversarial 10, edge-case 6): w trybie bez okna każdy fakt `textFocus` otwiera i zamyka tryb `osk`, z `oskShowFailed` za każdym razem i z połkniętymi klawiszami przed obsługą posta. Tylko po rzadkiej porażce startu; nie zostawia `osk` otwartego.
- Drugi monitor i mieszane DPI (adversarial 4, edge-case 7): już zapisane w `deferred` planu i w resolution DW-236 (zbiorczy odbiór UM760); bez nowego wpisu.

**Odrzucone (`reject`):**
- Adversarial 6 (panel na `rcMonitor`, nie na prostokącie shella): shell jest pełnoekranowy z założenia, a reguła bazy pozycji jest w Never planu.
- Adversarial 7 (`Show()` przed `SetOskHwnd`): decyzja planu z uzasadnieniem; nic nie czyta uchwytu przed startem pętli, a test kolejności pilnuje `SetOskHwnd` przed pętlą.
- Adversarial 8, edge-case 8 (gałąź bez okna w `StartRun` tylko w testach tekstu źródła): plan zakazuje wstrzykiwania błędu; osłona, port bez okna i Orchestrator z `OskHwnd` 0 mają testy wykonania, a wyniesienie okablowania to refaktor `CompositionRoot` poza macierzą ticketu.
- Adversarial 9, edge-case 4 (pół-zbudowane okno w `Application.Windows`, gdy konstruktor rzuci): `ShutdownMode="OnMainWindowClose"` (`App.xaml`), okno nie ma uchwytu ani `Show()`, więc nie blokuje wyjścia i nic nie rysuje.
- Adversarial 11 (`oskPort as IDisposable`): oba porty są `sealed` i implementują `IDisposable`; twarde rzutowanie rzucałoby przy teardownie, a osobny interfejs to zmiana bez zysku dziś.
- Adversarial 12 (jedna skala `DpiScaleX` dla obu osi): DPI WPF na Windows ma `X == Y`; test `OskWindowPlacementTests` porównuje `GetWindowRgnBox` z rozmiarem okna (±1 px).

**Weryfikacja** (UM760, jeden ekran 3840×2160 przy 200%):
- `dotnet build`: kompilacja powiodła się, 0 błędów.
- `dotnet test tests/MediaStation.Core.Tests --filter …` (filtr z Verification): 307 testów, 0 porażek.
- `dotnet test tests/MediaStation.App.Tests --filter "FullyQualifiedName~OskWindow|FullyQualifiedName~OskKeyShapeTests"`: 62 testy, 0 porażek, 0 pominiętych (oba nowe testy okna uruchomiły się).
- `dotnet test` (całość, `workflow.merge_checks`): 5381 testów, 0 porażek, 1 pominięty (`Dw301_burst_measurement_opt_in`, opt-in). Pozostałe merge checks nie dotyczą: gałąź nie zmienia `web/` ani `tools/`.
- Kontroli na żywo nie uruchamiano (brief). Poprawka zmienia `src/` (`OskWindow.xaml.cs`, `OskWindowStartup.cs`, `CompositionRoot.cs`), więc etap E2E trzeba powtórzyć (kroki 4, 4.6, 4.7 i `open-m1-rect` `check-osk-netflix.ps1`).