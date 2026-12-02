---
title: 'Na TV 4K przy skalowaniu 300% UI MediaStation jest rozmyte'
type: bugfix
ticket: '27'
created: '2026-12-02'
status: built
baseline_revision: '76ea0bed01d037c0f1f2ceacc7285e86101c1491'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran:
  - blind-hunter
  - edge-case-hunter
  - verification-gap
  - intent-alignment
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: []
deferred:
  - summary: >-
      Krok DPI w OskWindow.Reposition (najpierw ruch do rogu monitora shella) zakłada, że WPF przyjmie DPI monitora; nie wiadomo, czy ukryte okno dostaje WM_DPICHANGED i który monitor wybierze Windows, gdy okno przy starym DPI jest szersze niż monitor.
    evidence: |-
      BH1 i EC1. AD-8 zapisuje to jako ryzyko przyjęte (nie zmierzono); na jednym TV krok nie biegnie (MonitorEntry = null przy równym DPI). Jeśli nie, rozmiar i region liczone dla DPI monitora trafiają w okno ze starym DPI (zły rozmiar i region). Rozstrzygnie pomiar na UM760 z kilkoma monitorami o różnych skalach (odbiór użytkownika).
    location: >-
      src/MediaStation.App/Shell/OskWindow.xaml.cs (Reposition), src/MediaStation.App/Shell/OskPlacement.cs (MonitorEntry, Reposition)
    severity: medium (unverified)
  - summary: >-
      OskDpiChangeFilter zakłada, że WPF wywołuje OnDpiChanged synchronicznie w SetWindowPos; jeśli odkłada zdarzenie, zmiana DPI wywołana przez własne Reposition wyjdzie z filtra.
    evidence: |-
      EC3. WM_DPICHANGED jest wysyłane synchronicznie, a Reposition i ParkOffscreen nie wywołują się nawzajem, więc zagnieżdżenia nie ma. Czy WPF nie odkłada zdarzenia, trzeba zmierzyć na prawdziwym oknie; skutek to drugi Reposition i drugi wpis oskRepositioned.
    location: >-
      src/MediaStation.App/Shell/OskPlacement.cs (OskDpiChangeFilter), src/MediaStation.App/Shell/OskWindow.xaml.cs (OnDpiChanged)
    severity: medium (unverified)
  - summary: >-
      tools/check-osk-netflix.ps1 zapisuje GetProcessDpiAwareness, ale go nie sprawdza, a wynik 2 nie odróżnia PerMonitor od PerMonitorV2.
    evidence: |-
      BH7 i VG7. Stan sprzed zmiany; plan zleca tylko tekst. Kontrola nie biegnie przy wyłączonych live checks.
    location: >-
      tools/check-osk-netflix.ps1:1504-1511
    severity: low
---

<intent-contract>

## Intent

**Problem:** App nie ma manifestu DPI, więc jest `SYSTEM_AWARE`. Gdy skala monitora (300% na TV 4K) różni się od DPI systemu z logowania, Windows rozciąga okna shella i OSK jak bitmapę i UI jest rozmyte.

**Approach:** App staje się PerMonitorV2 tylko przez `src/MediaStation.App/app.manifest` (AD-2), a 11 miejsc z listy AD-8 „Przestrzeń współrzędnych” (commit 514f28b) dostaje regułę z AD-8: kod tam, gdzie AD-8 każe go zmienić, w pozostałych miejscach komentarze. Każdą zmianę arytmetyki chroni czysty test przy skali 1, 1,5 i 3.

## Boundaries & Constraints

**Always:**
- Awareness ustawia tylko manifest: `<dpiAwareness>PerMonitorV2, PerMonitor</dpiAwareness>` i `<dpiAware>true/pm</dpiAware>`, podpięty przez `<ApplicationManifest>app.manifest</ApplicationManifest>` w `MediaStation.App.csproj`.
- Każde wywołanie Win32 o współrzędnych (stare i nowe) idzie w `PerMonitorDpiScope`, jak dziś.
- Wywołania Win32 zostają w `Platform/*`; `Shell/OskWindow` dostaje je przez szew (`Func<...>`), jak `ShellMonitor` i `ReadMouse`.
- Położenie kursora, clip, OSK i prostokąty okien przy 100% i 150% na jednym monitorze są takie jak przed zmianą (arytmetyka `OskPlacement`, `ClipCornerInset` i `fitStage` daje te same liczby).
- Komentarze i kod po angielsku; ten plan po polsku.
- Live checks są wyłączone: bez App, bez Edge, bez `tools/check-*` (poza `-SelfTest`), bez konta Netflix; testy .NET tylko z `--filter "Category!=Desktop"`.

**Never:**
- `SetProcessDpiAwareness*` ani `SetProcessDpiAwarenessContext` w `src`.
- `SystemParameters.PrimaryScreenWidth`, `PrimaryScreenHeight` i `VirtualScreenLeft` w `Shell/OskWindow.xaml.cs`.
- Przeliczanie pojedynczych punktów między przestrzeniami DPI (AD-8).
- Zmiana `ShellWindow.xaml`, `WindowState`, `WindowStyle`, ustawień WebView2 (`ShouldDetectMonitorScaleChanges`, `RasterizationScale`, `BoundsMode`, `ZoomFactor`).
- Zmiana reguły ±2 px w `PointerInput` (zostaje jako siatka dla regionu spóźnionego).
- Zmiany architektury, UX, specyfikacji, `.nimbalyst/trackers/*`, innych plików w `_bmad-output/backlog/`, plików w `web/page/drivers/netflix/` (backlog-26 buduje się równolegle).
- Rozmycie w oknach zewnętrznych (Edge, Moonlight): poza zakresem.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Manifest | `app.manifest` i csproj po zmianie | test źródeł zielony: `PerMonitorV2`, `true/pm`, `ApplicationManifest`, brak `SetProcessDpiAwareness` w `src` | na starym kodzie: czerwona asercja z komunikatem „brak pliku app.manifest”, nie wyjątek |
| Monitor shella w PMv2 | `rcMonitor` 0,0–3840×2160, DPI shella 96 / 144 / 288 | `OskMonitor.FromPixels` = 3840×2160 / 2560×1440 / 1280×720 DIP, skala 1 / 1,5 / 3 | odczyt Win32 zawodzi → `null` (bez zmian) |
| Region = prostokąt | placement na monitorze 3840×2160 przy skali 1, 1,5, 3 | `RegionPx` (szer., wys.) różni się od `placement.Width/Height × skala` o ≤ 1 px; `ClipCornerInset.Of` z zaokrąglonym regionem tego rozmiaru > 0 | — |
| Okno OSK z innym DPI niż monitor shella | DPI okna 1, monitor shella skala 3 | najpierw ruch okna do lewego górnego rogu monitora shella (`Left` = `monitor.Left × monitor.DpiScale / windowScale`, tak samo `Top`), potem położenie | — |
| Okno OSK z tym samym DPI | DPI okna = skala monitora (różnica ≤ 0,001) | tylko położenie, bez ruchu do rogu | — |
| Zmiana DPI otwartego okna | `OnDpiChanged` przy otwartym, używalnym pokazaniu | port: jedno `Reposition` i jeden wpis `info oskRepositioned {showId}` przez kolejkę, jak `DisplayChanged` | zamknięte / nigdy nie pokazane / nieużywalne pokazanie: nic; zmiana DPI wywołana przez własne `Reposition` okna nie daje zdarzenia |
| Brak monitora shella | szew `ShellMonitor` brak albo `null` | monitor główny z `Win32MonitorLookup.PrimaryMonitor` (`MonitorFromPoint` + `MONITOR_DEFAULTTOPRIMARY`, `GetMonitorInfo`, `GetDpiForMonitor` `MDT_EFFECTIVE_DPI`); wpis `oskMonitorUnavailable` jak dziś | monitor główny też `null` → monitor zastępczy `OskMonitor(0, 0, OskStageWidth, OskStageHeight, windowDpiScale)` (decyzja niżej) |
| Parkowanie | lewa krawędź wirtualnego ekranu `SM_XVIRTUALSCREEN` w px (np. −1920, 0), skala okna 1 / 1,5 / 3 | `Left` = `px / windowScale − 2 × Width`; prawa krawędź okna w px leży na lewo od `px` | odczyt zawodzi → `px = −32000` (decyzja niżej) |
| `fitStage` | ekran 3840×2160 px przy `devicePixelRatio` 1 / 1,5 / 3 (viewport 3840×2160, 2560×1440, 1280×720 px CSS) | prostokąt sceny × DPR = 0, 0, 3840, 2160 px przy każdej skali; 2560×1080 px przy DPR 1 i 1,5 daje ten sam prostokąt w px | — |
| `shellDpi` przy 300% | układ z `shellDpi` 288, monitor i shell 3840×2160 | wpis `displayChanged` niesie `shellDpi` 288 i `shellCovers` true | — |

</intent-contract>

## Code Map

- `src/MediaStation.App/MediaStation.App.csproj` -- brak `ApplicationManifest`; dopisać w pierwszym `PropertyGroup`. `TreatWarningsAsErrors` jest włączone.
- `src/MediaStation.App/app.manifest` (nowy) -- `assemblyIdentity` (`version="1.0.0.0" name="MediaStation.app"`), `trustInfo` `asInvoker`, `compatibility` z `supportedOS` Windows 10/11 (`{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}`), `windowsSettings`: `dpiAware` (`http://schemas.microsoft.com/SMI/2005/WindowsSettings`) = `true/pm`, `dpiAwareness` (`.../2016/WindowsSettings`) = `PerMonitorV2, PerMonitor`.
- `src/MediaStation.App/Platform/Input/PerMonitorDpiScope.cs:9` -- komentarz „App stays SYSTEM_AWARE” → scope jako jawna gwarancja przestrzeni (AD-8). Kod bez zmian; `tests/MediaStation.App.Tests/PerMonitorDpiScopeTests.cs` bez zmian.
- `src/MediaStation.App/Platform/Input/PointerInput.cs:402-405` -- komentarz `HitClipWindow`: region okna PMv2 jest w pikselach fizycznych; `null` tylko dla regionu spóźnionego (rząd wariantów, zmiana DPI przed `Reposition`). Kod, `RegionSpanTolerancePx` i `CornerInsetOf` bez zmian.
- `src/MediaStation.App/Platform/Window/Win32MonitorLookup.cs` -- `MonitorOf`: komentarz typu bez „SYSTEM_AWARE” (rcMonitor fizyczny, skala = DPI monitora shella), ciało w `using var scope = PerMonitorDpiScope.Enter();`. Nowe: `PrimaryMonitor()` → `OskMonitor?` i `VirtualScreenLeftPx()` → `int?` (`GetSystemMetrics(SM_XVIRTUALSCREEN)`), oba w scope i z tym samym `catch` co `MonitorOf`.
- `src/MediaStation.App/Platform/System/NativeMethods.txt` -- dopisać `MonitorFromPoint`, `GetDpiForMonitor`, `GetSystemMetrics` (CsWin32; `MonitorFromWindow`, `GetMonitorInfo`, `GetDpiForWindow` już są).
- `src/MediaStation.App/Platform/Window/Win32DisplayLayoutReader.cs:13` -- tylko komentarz: App jest PerMonitorV2, `shellDpi` = DPI monitora shella w chwili odczytu (AD-15).
- `src/MediaStation.App/Shell/OskPlacement.cs` -- czysta arytmetyka bez zmian; komentarz `OskMonitor` („DIP skali monitora shella, przestrzeń `Left`/`Top` okna o tym DPI”). Nowe czyste funkcje (plik jest linkowany do `MediaStation.Core.Tests`, `.csproj:116`): `MonitorEntry`, `ParkLeft`, `Reposition` (zadanie 4).
- `src/MediaStation.App/Shell/OskWindow.xaml.cs` -- `Reposition` (l. 107-141: fallback `SystemParameters.PrimaryScreen*` l. 126-134), `ParkOffscreen` (l. 350: `SystemParameters.VirtualScreenLeft`), `RoundCorners` (komentarz l. 352-356), `CreateHandle` (l. 95-104). Szwy wzorem `ShellMonitor` (l. 148) i `ReadMouse` (l. 230).
- `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- `IOskSurface` (l. 16-56; `ReadPointer` ma domyślną implementację), konstruktor (l. 158-199, subskrypcje `_surface.Pointer`), `DisplayChanged()` (l. 279) → `DisplayChangedItem` → `OnDisplayChanged` (l. 416-425), `Dispose` (odsubskrybowanie).
- `src/MediaStation.App/CompositionRoot.cs:358` -- tworzy `OskWindow` z `ShellMonitor`; domyślne wartości nowych szwów wystarczą, bez zmian tutaj.
- `src/MediaStation.App/Shell/ShellWindow.xaml:12` -- `<wv2:WebView2>` (HwndHost) bez ustawień DPI; bez zmian.
- `web/shell/src/main.tsx:14-23` -- `fitStage` liczy w miejscu z `window.innerWidth/innerHeight`; wyciągnąć arytmetykę do czystego modułu.
- `tests/MediaStation.Core.Tests/OskPlacementTests.cs`, `ClipCornerInsetTests.cs` (helper `Rounded(w, h, r)` l. 12), `WindowOskPortTests.cs`, `DisplayChangeReporterTests.cs`, `OskWindowSourceTests.cs` (wzór testu źródeł: `RepoRoot()` przez `MediaStation.slnx`) -- miejsca nowych testów.
- `tests/MediaStation.App.Tests/OskWindowCornerClickTests.cs:273`, `OskWindowCornerHoverTests.cs:227` -- Desktop, tylko komentarze. `OskWindowPlacementTests.cs` (Desktop) używa `SystemParameters.PrimaryScreen*` w asercjach przypadku bez szwu: nie zmieniać, ma się tylko kompilować.
- `tools/check-osk-netflix.ps1:43` i `:1504-1508` -- tylko tekst: komentarz i `Note` etapu `cursor-dpi-awareness` oczekują `per-monitor` (2). Bez nowej logiki, bez uruchamiania.

## Tasks & Acceptance

**Execution:**
- [x] `tests/MediaStation.Core.Tests/AppManifestSourceTests.cs` (nowy) -- test źródeł: `Assert.True(File.Exists(manifest), "brak src/MediaStation.App/app.manifest")`, potem XML: `dpiAwareness` = `PerMonitorV2, PerMonitor`, `dpiAware` = `true/pm`; csproj ma `ApplicationManifest` = `app.manifest`; żaden plik w `src` (bez `bin`, `obj`) nie zawiera `SetProcessDpiAwareness`. Uruchomić go przed zadaniem 2 i zapisać czerwoną asercję -- dowód AC 3; czysty odczyt plików, więc bez stuba typu.
- [x] `src/MediaStation.App/app.manifest`, `MediaStation.App.csproj` -- manifest i `ApplicationManifest` jak w Code Map -- AD-2.
- [x] `src/MediaStation.App/Platform/System/NativeMethods.txt`, `Platform/Window/Win32MonitorLookup.cs` -- scope w `MonitorOf`, nowe `PrimaryMonitor()` i `VirtualScreenLeftPx()`, komentarz typu -- AD-8 `Win32MonitorLookup`, fallback i `ParkOffscreen`.
- [x] `src/MediaStation.App/Shell/OskPlacement.cs` -- trzy czyste funkcje: `MonitorEntry(OskMonitor monitor, double windowDpiScale)` → `(double Left, double Top)?` (`null`, gdy |skala okna − `monitor.DpiScale`| ≤ 0,001; inaczej róg monitora w DIP okna); `ParkLeft(int virtualLeftPx, double windowDpiScale, double width)` = `virtualLeftPx / windowDpiScale − 2 × width`; `Reposition(OskMonitor monitor, double windowDpiScale, Action<double, double> moveTo, Action<OskMonitor> place)`: woła `moveTo` z `MonitorEntry`, gdy nie jest `null`, a potem zawsze `place(monitor)`. Komentarz `OskMonitor` -- kolejność „najpierw monitor, potem położenie” testowalna bez okna.
- [x] `src/MediaStation.App/Shell/OskWindow.xaml.cs` -- szwy `internal Func<OskMonitor?> PrimaryMonitor` (domyślnie `Win32MonitorLookup.PrimaryMonitor`), `internal Func<double> WindowDpiScale` (domyślnie `VisualTreeHelper.GetDpi(this).DpiScaleX`), `internal Func<int?> VirtualScreenLeftPx` (domyślnie `Win32MonitorLookup.VirtualScreenLeftPx`). `Reposition`: monitor = `ReadShellMonitor() ?? PrimaryMonitor()` (wyjątek szwu = `null`) ?? monitor zastępczy; przez `OskPlacement.Reposition` najpierw `Left`/`Top` = róg, potem `OskPlacement.OnMonitor`, `Left/Top/Width/Height` i `RoundCorners(placement, monitor.DpiScale)`; flaga `_repositioning` na czas metody. Override `OnDpiChanged(DpiScale, DpiScale)`: `base`, potem `ScaleChanged?.Invoke()`, chyba że `_repositioning`. `ParkOffscreen`: `Left = OskPlacement.ParkLeft(VirtualScreenLeftPx() ?? -32000, WindowDpiScale(), Width)`. Komentarze `RoundCorners`/typu bez „SYSTEM_AWARE” -- AD-8 `OskWindow` (a)-(e).
- [x] `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- `IOskSurface`: `event global::System.Action? ScaleChanged` z domyślną implementacją `add { } remove { }` (fałszywe powierzchnie w testach się nie zmieniają); konstruktor subskrybuje `_surface.ScaleChanged += DisplayChanged`, `Dispose` odsubskrybowuje -- AD-9 i AD-15, ta sama pozycja kolejki co zmiana ekranu.
- [x] `src/MediaStation.App/Platform/Input/PerMonitorDpiScope.cs`, `Platform/Input/PointerInput.cs`, `Platform/Window/Win32DisplayLayoutReader.cs`, `tests/MediaStation.App.Tests/OskWindowCornerClickTests.cs`, `OskWindowCornerHoverTests.cs`, `tools/check-osk-netflix.ps1` -- tylko komentarze i tekst według AD-8 -- 11 miejsc.
- [x] `web/shell/src/stage.ts` (nowy), `web/shell/src/main.tsx` -- `export function stageFit(viewportWidth, viewportHeight)` → `{ scale, x, y }` (te same wzory i stałe 1920×1080); `fitStage` w `main.tsx` tylko ustawia z niego zmienne CSS; nasłuch `resize` bez zmian.
- [x] Testy: `tests/MediaStation.Core.Tests/OskPlacementTests.cs` (`FromPixels` przy skali 3; region = prostokąt przy 1, 1,5, 3; `MonitorEntry`; `ParkLeft` przy 1, 1,5, 3 z ujemnym i zerowym `virtualLeftPx`; `Reposition` z nagrywającymi delegatami: kolejność ruch → położenie przy różnym DPI, samo położenie przy równym); `ClipCornerInsetTests.cs` (wcięcie > 0 dla regionu z `RegionPx` przy 1, 1,5, 3); `WindowOskPortTests.cs` (fałszywa powierzchnia podnosi `ScaleChanged`: otwarte pokazanie → 1 × `Reposition` + 1 × `oskRepositioned`; zamknięte / nigdy nie pokazane → nic; po `Dispose` → nic); `DisplayChangeReporterTests.cs` (`shellDpi` 288 na 3840×2160); `web/shell/src/stage.test.ts` (macierz `fitStage`) -- macierz I/O.

**Acceptance Criteria:**
- Given drzewo przed zadaniem 2, when biegnie `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~AppManifestSourceTests"`, then test pada asercją z komunikatem o braku `app.manifest` (nie błędem kompilacji ani wyjątkiem), a po zadaniu 2 przechodzi.
- Given zbudowany `MediaStation.exe` (`dotnet build src/MediaStation.App`), when czytamy jego osadzony manifest (`mt.exe -inputresource:<exe>;#1 -out:<plik>` albo odczyt zasobu `RT_MANIFEST` skryptem), then manifest ma `PerMonitorV2, PerMonitor` i `true/pm`.
- Given gotowa zmiana, when biegnie `rg -n "(App|product)( itself)? (is|stays) \S*SYSTEM_AWARE" src tests tools/check-osk-netflix.ps1`, then nie ma ani jednego trafienia.
- Given gotowa zmiana, when biegnie `rg -n "SystemParameters\.(PrimaryScreen|VirtualScreenLeft)" src`, then nie ma ani jednego trafienia.
- Given gotowa zmiana, when biegnie raz `dotnet test --filter "Category!=Desktop"` w katalogu repo, then wszystkie testy są zielone, w tym nowe testy przy skali 1, 1,5 i 3.
- Given gotowa zmiana, when biegnie `npm test` w `web/`, then `stage.test.ts` i pozostałe testy są zielone.

## Implementation Notes

Maszyna: ALDER (`B760 Pro RS/D4`), 2026-12-02, baza `76ea0bed01d037c0f1f2ceacc7285e86101c1491`. Etap dev, `bmad-build-auto` (route `full`).

**Pliki.** Nowe: `src/MediaStation.App/app.manifest`, `tests/MediaStation.Core.Tests/AppManifestSourceTests.cs`, `web/shell/src/stage.ts`, `web/shell/src/stage.test.ts`. Zmienione: `MediaStation.App.csproj` (`ApplicationManifest`), `Platform/System/NativeMethods.txt` i `tests/MediaStation.App.Tests/NativeMethods.txt` (`MonitorFromPoint`, `GetDpiForMonitor`, `GetSystemMetrics`), `Win32MonitorLookup.cs` (scope w `MonitorOf`, `PrimaryMonitor()`, `VirtualScreenLeftPx()`), `OskPlacement.cs` (`MonitorEntry`, `ParkLeft`, `Reposition`, `ChooseMonitor`, `OskDpiChangeFilter`), `OskWindow.xaml.cs` (szwy, krok DPI, `OnDpiChanged`, parkowanie), `WindowOskPort.cs` (`IOskSurface.ScaleChanged`), komentarze w 6 plikach (11 miejsc AD-8), `web/shell/src/main.tsx` (`fitStage` woła `stageFit`), testy w `OskPlacementTests`, `ClipCornerInsetTests`, `WindowOskPortTests`, `DisplayChangeReporterTests`, `OskWindowSourceTests`.

**Przegląd 11 miejsc AD-8 (Notes biletu).** 1 manifest + csproj: kod + test źródeł. 2 `PerMonitorDpiScope`: komentarz. 3 `PointerInput`: komentarz + test arytmetyki regionu i wcięcia przy 1, 1,5 i 3. 4 `Win32MonitorLookup`: scope, monitor główny, lewa krawędź ekranu wirtualnego. 5 `Win32DisplayLayoutReader`: komentarz + test `shellDpi` 288. 6 `OskWindow`: krok DPI, `OnDpiChanged`, fallback, `ParkOffscreen`, komentarze. 7 `OskPlacement`: komentarz + czyste funkcje. 8 `ShellWindow` + WebView2: bez zmian (dowód w Design Notes). 9 `fitStage`: czysta funkcja `stageFit` + test. 10 testy Desktop: komentarze. 11 `tools/check-osk-netflix.ps1`: tekst (komentarz kroku 4 i opis w nagłówku; kod `Note` etapu `cursor-dpi-awareness` bez zmian, bo już drukuje nazwę awareness, a oczekiwanie `per-monitor` jest w komentarzu).

**Decyzje (auto), 2026-12-02:**
- `OskDpiChangeFilter` i `OskPlacement.ChooseMonitor` (nowe, czyste, w `OskPlacement.cs`, bo plik jest linkowany do `MediaStation.Core.Tests`) zastępują pole `_repositioning` i wybór monitora w `OskWindow` z planu. Powód: wiersze 6 i 7 macierzy I/O muszą mieć test, który biegnie bez okna (live checks off, testy Desktop nie biegną); to samo zachowanie, tylko testowalne. `ParkLeft` przyjmuje `int?` (`null` = `-32000`, stała `OskPlacement.OffEveryScreenPx`), żeby wiersz „Parkowanie, odczyt zawodzi” też miał test.
- `ParkOffscreen` też idzie przez `OskDpiChangeFilter.WhilePlacing`: ruch zaparkowanego okna na inny monitor może dać `WM_DPICHANGED`, a to nie jest zmiana ekranu pod otwartą klawiaturą.
- `OskWindow.PrimaryMonitor` jest czytany tylko wtedy, gdy szew monitora shella nie dał monitora (bez zbędnego wywołania Win32).
- `OskWindowSourceTests.Panel_geometry_follows_the_stage_...`: stałe `STAGE_WIDTH` i `STAGE_HEIGHT` są teraz w `web/shell/src/stage.ts`, więc test czyta ten plik zamiast `main.tsx`. Oczekiwane wartości (1920, 1080 = słownik OSK) bez zmian.
- Komentarze, które nazywają zakazane symbole (`SystemParameters.PrimaryScreen*`, `SetProcessDpiAwareness*`), są sformułowane bez tych nazw, bo `rg` z AC 4 i test źródeł (AC 1) szukają ich w całym `src`, także w komentarzach.
- Log pierwszego pełnego przebiegu (`-test-1.log`) to błąd kompilacji, nie wynik testów: projekt `MediaStation.App.Tests` ma własny `NativeMethods.txt` i linkuje `Win32MonitorLookup.cs`; nowe symbole dopisane tam.

**Różnica wobec tekstu AD-8 (otwarty punkt 1 planu, od Ticket Leada; architektura bez zmian).** Kontrolka WPF WebView2 (`wv2:WebView2`, HwndHost, pakiet 1.0.4258.31) nie ustawia `RasterizationScale` sama; robi to runtime WebView2 (`ShouldDetectMonitorScaleChanges`, domyślnie `true`). Wynik ten sam: `devicePixelRatio` strony = skala monitora, mechanizm inny niż w AD-8 („kontrolka WPF podaje to DPI do `RasterizationScale`”). Kod bez zmian, dowód w Design Notes. Do poprawki tekstu AD-8 przez Winstona (handoff, `Open`).

**Nie zmierzono (ryzyko przyjęte, AD-8):** czy ukryte okno OSK dostaje `WM_DPICHANGED` przy ruchu na monitor o innej skali; na jednym TV krok nie biegnie.

**Dla Ticket Leada (poza zakresem):** `tests/MediaStation.App.Tests/OskWindowPlacementTests.cs` (Desktop) nie ma testu kroku DPI ani fallbacku na monitor główny na prawdziwym oknie; to samo zachowanie pokrywają czyste testy (`OskPlacementTests`, `WindowOskPortTests`), a okno na żywo to odbiór UM760.

## Plan Change Log

## Review Triage Log

### 2026-12-02 — Review pass
- verdicts: 38 findings — high 0, medium 1, low 24, false 10, maybe-false 3
- findings:
  - Blind Hunter (BH):
  - `[maybe-false]` `[defer]` BH1 krok DPI może wybrać zły monitor (Windows bierze DPI z monitora o największym pokryciu, okno przy starym DPI jest szersze niż monitor) — nie da się rozstrzygnąć z kodu: zależy od układu monitorów i od tego, czy `WM_DPICHANGED` dochodzi do okna; AD-8 opisuje ten krok jako zdecydowany i zapisuje „nie zmierzono” jako ryzyko przyjęte; rozstrzygnie pomiar na UM760 z kilkoma monitorami. Zapisane w `deferred`.
  - `[low]` `[reject]` BH2 `ParkOffscreen` przy innym DPI okna po zaparkowaniu — okno jest ukryte, a ta sama niepewność była przed zmianą (`SystemParameters.VirtualScreenLeft`); naprawa to drugi odczyt DPI i druga korekta, więcej niż bezpośrednia poprawka.
  - `[false]` `[reject]` BH3 `WindowDpiScale` przed utworzeniem HWND — `CreateHandle` woła `EnsureHandle()` przed `Reposition` i `ParkOffscreen` (`OskWindow.xaml.cs`, `CreateHandle`), więc DPI okna jest już znane.
  - `[low]` `[reject]` BH4 szwy `OskWindow` bez testu okna — okablowanie to kilka linii; czyste części mają testy (`ChooseMonitor`, `OskDpiChangeFilter`, `Reposition`, `ParkLeft`), a test okna to test Desktop, który nie biegnie przy wyłączonych live checks; odbiór UM760 pokryje (patrz VG1).
  - `[false]` `[reject]` BH5a test `FromPixels` nie dotyka `Win32MonitorLookup` — wiersz „Monitor shella w PMv2” macierzy planu wymaga właśnie `OskMonitor.FromPixels` przy 96/144/288; odczyty Win32 pokrywa `Win32MonitorLookupTests` (patrz VG3).
  - `[low]` `[reject]` BH5b `stage.test.ts` jest arytmetyką czystej funkcji i nie dowodzi zachowania WebView2 — tak jest zaplanowane (wiersz `fitStage` macierzy); WebView2 pokrywa dowód w Design Notes i odbiór UM760.
  - `[low]` `[patch]` BH5c pusta asercja `expect(ratio).toBeGreaterThan(0)` w pierwszym `it.each` — parametr usunięty, tytuł mówi, co test sprawdza (`stage.test.ts`).
  - `[low]` `[patch]` BH6 test źródeł szuka tylko `SetProcessDpiAwareness` — szuka teraz `SetProcessDpiAware` bez rozróżniania wielkości liter (łapie `SetProcessDPIAware`, `SetProcessDpiAwareness`, `...Context`); czytanie wszystkich plików w `src` zostaje (AC 1 mówi „żaden plik w `src`”).
  - `[low]` `[defer]` BH7 `check-osk-netflix.ps1` zapisuje awareness i go nie sprawdza — stan sprzed zmiany; plan zleca tylko tekst, bez nowej logiki; `GetProcessDpiAwareness` daje 2 także dla PerMonitor (nie odróżnia V2). Zapisane w `deferred`.
  - `[low]` `[reject]` BH8 polski tekst „brak src/MediaStation.App/app.manifest” w teście — komunikat podany w planie i w AC 1 dosłownie; reszta komunikatów pliku po angielsku, ale tekst planu ma pierwszeństwo.
  - `[low]` `[reject]` BH9 komentarze nie trzymają ASD-STE100 — komentarze w tych plikach mają ten styl od dawna; przepisanie to zmiana poza zakresem biletu.
  - `[false]` `[reject]` BH10 reszta aplikacji nie jest sprawdzona pod PMv2 — przegląd miejsc z `rg` (`SystemParameters`, `GetDpiForWindow`, `GetSystemMetrics`, `DpiScale`, `GetCursorPos`, `PointToScreen`) po `src` daje tylko miejsca z listy AD-8 (`Win32DisplayLayoutReader`, `PointerInput`, `ClipCursorGate` w komentarzu, pliki OSK); lista 11 miejsc jest w Implementation Notes.
  - `[low]` `[patch]` BH11 skala monitora głównego z `GetDpiForMonitor`, a monitora shella z `GetDpiForWindow`, a dokument `OskMonitor` mówi tylko o oknie shella — dopisane w komentarzu `OskMonitor` (`OskPlacement.cs`); brak straży wersji OS w `VirtualScreenLeftPx` jest bez znaczenia, bo `PerMonitorDpiScope.Enter()` ma własną.
  - `[false]` `[reject]` BH12a wpisy `GetDpiForMonitor` i `GetSystemMetrics` w `NativeMethods.txt` testów są nieużywane — plik `Win32MonitorLookup.cs` jest kompilowany w tym projekcie i potrzebuje ich (błąd kompilacji w przebiegu 1); teraz używa ich też `Win32MonitorLookupTests`.
  - `[false]` `[reject]` BH12b `MonitorFromPoint` tylko w App — jest też w `tests/MediaStation.App.Tests/NativeMethods.txt` (linia 88).
  - `[low]` `[reject]` BH12c kolejność składowych w `OskPlacement` (stała po metodach) i pełne nazwy typów w teście — analizator je przepuszcza, a poprawka to przeniesienie bez skutku.
  - `[low]` `[reject]` BH12d `-32000` jako zapasowa współrzędna i granica `/ 4` w teście wcięcia — `-32000` to decyzja `(auto)` planu, `/ 4` to granica z AD-8 („≤ min(szerokość, wysokość) / 4”).
  - Edge Case Hunter (EC):
  - `[maybe-false]` `[defer]` EC1 gdy `moveTo` nie daje `WM_DPICHANGED` (ukryte okno), rozmiar i region liczone dla DPI monitora trafiają w okno ze starym DPI — to ten sam punkt co BH1 i „ryzyko przyjęte” planu (AD-8); rozstrzygnie pomiar na UM760. Zapisane razem z BH1.
  - `[low]` `[reject]` EC2 `ParkOffscreen` i nieaktualne DPI — jak BH2.
  - `[maybe-false]` `[defer]` EC3 `OnDpiChanged` wołane po wyjściu z `WhilePlacing` albo zagnieżdżone `WhilePlacing` — `WM_DPICHANGED` jest wysyłane synchronicznie przez `SetWindowPos`, a żadne z dwóch miejsc wywołania nie woła drugiego, więc zagnieżdżenia nie ma; czy WPF nie odkłada zdarzenia, trzeba zmierzyć na oknie. Jeśli tak: drugi `Reposition` i drugi wpis `oskRepositioned` (medium, niezweryfikowane). Zapisane w `deferred`.
  - `[low]` `[reject]` EC4 `GetSystemMetrics` przy porażce daje 0, nie `null` — przy poprawnym indeksie wywołanie nie zawodzi; `null` zostaje dla wyjątku (ścieżka planu „odczyt zawodzi”); stara wartość `SystemParameters.VirtualScreenLeft` miała tę samą cechę.
  - `[false]` `[reject]` EC5 `ParkLeft` przy skali 0 albo NaN — `VisualTreeHelper.GetDpi` nie daje 0, a szerokość okna jest skończona; straż dodałaby gałąź bez pokazanego przypadku.
  - `[low]` `[reject]` EC6 monitor zastępczy bez wpisu logu — to decyzja `(auto)` planu („Bez nowego wpisu logu”); `oskMonitorUnavailable` już istnieje dla szwu monitora shella.
  - `[low]` `[reject]` EC7 twierdzenie wiersza „Parkowanie, odczyt zawodzi” a zachowanie przy porażce `GetSystemMetrics` — jak EC4; test `An_unreadable_virtual_screen_parks_the_window_at_minus_32000_pixels` pokrywa ścieżkę `null`.
  - `[low]` `[patch]` EC8 brak testu zmiany DPI pod pokazaniem, którego WindowManager nie uczynił widocznym (wiersz „nieużywalne pokazanie”) — dodany `WindowOskPortTests.A_change_of_the_dpi_under_a_show_the_window_manager_did_not_make_visible_does_nothing`.
  - Verification Gap (VG):
  - `[low]` `[reject]` VG1 okablowanie `OskWindow` (szwy, `OnDpiChanged`, parkowanie) bez testu okna — nazwane szkody: powtórzony `Reposition` i wpis `oskRepositioned` przy przyszłym refaktorze; poprawka to testy Desktop, których przy wyłączonych live checks nie da się uruchomić ani sprawdzić; logika jest w czystych typach z testami, a okno sprawdza odbiór UM760 (wpis `oskRepositioned` jest w logu).
  - `[low]` `[reject]` VG2 `Without_a_seam_the_window_takes_the_primary_screen_and_logs_nothing` zgadza się ze starą i nową ścieżką na jednym ekranie — test Desktop, nie biegnie; zmiana jego oczekiwania jest poza zakresem planu („nie zmieniać, ma się tylko kompilować”).
  - `[medium]` `[patch]` VG3 `Win32MonitorLookup.PrimaryMonitor` i `VirtualScreenLeftPx` bez testu — dodany `tests/MediaStation.App.Tests/Win32MonitorLookupTests.cs` (2 testy): monitor główny w punkcie 0,0 i rozmiar w pikselach równy `SM_CXSCREEN`/`SM_CYSCREEN` w kontekście per-monitor; lewa krawędź równa `SM_XVIRTUALSCREEN` i ≤ 0. Same odczyty systemu, bez okna.
  - `[low]` `[reject]` VG4 `main.tsx` nie ma testu, że `fitStage` ustawia trzy zmienne CSS — moduł ma efekty przy imporcie; test wymagałby eksportu; zamiana `x` i `y` wyszłaby przy odbiorze na ekranie z pasami.
  - `[low]` `[patch]` VG5 pusta asercja `ratio` w `stage.test.ts` — jak BH5c.
  - `[low]` `[patch]` VG6 test źródeł nie łapie `SetProcessDPIAware` — jak BH6.
  - `[low]` `[defer]` VG7 `check-osk-netflix.ps1` nie asercjonuje awareness — jak BH7.
  - Intent Alignment (IA), opis bez zaleceń:
  - `[false]` `[reject]` IA1 dowód o `RasterizationScale` nie leży w diffie — leży w planie (Design Notes), tak jak żąda Verify biletu; kod WebView2 bez zmian (Boundaries planu).
  - `[low]` `[reject]` IA2 testy czytają pliki i czyste funkcje, nie skutek awareness — skutek (ostrość) to część `not-applicable: live checks off`, odbiór UM760.
  - `[false]` `[reject]` IA3 `Win32MonitorLookup`, `Win32DisplayLayoutReader`, `PointerInput` bez testów arytmetyki przy 1, 1,5 i 3 — arytmetykę tych miejsc pokrywają `OskMonitor.FromPixels` (96/144/288), `RegionPx` i wcięcie narożnika przy 1, 1,5 i 3, `shellDpi` 288 i nowy `Win32MonitorLookupTests`; ich zmiany to komentarze i scope.
  - `[false]` `[reject]` IA4 kod OSK większy niż „aktualizacja założenia” — reguły (a)-(e) `OskWindow` w AD-8 i plan to nakazują.
  - `[low]` `[reject]` IA5 brak `SYSTEM_AWARE` sprawdzony przez `rg`, nie przez test — AC 2 i `## Verification` nazywają `rg`; wynik jest w planie (exit 1).
  - `[false]` `[reject]` IA6 diff traktuje hipotezę jako poprawkę — decyzja jest w Notes biletu i w AD-8 (ponowne logowanie nie zmienia decyzji).

## Design Notes

**Dowód WebView2 (Verify, AD-8 `ShellWindow`), ran on ALDER, 2026-12-02, bez uruchamiania App.** Pakiet `Microsoft.Web.WebView2` 1.0.4258.31, `lib_manual/net5.0-windows10.0.17763.0/Microsoft.Web.WebView2.Wpf.dll` (assembly, które bierze build .NET 5+ według `build/Common.targets:133`). Odczyt metadanych i IL (System.Reflection.Metadata): assembly nie odwołuje się do `RasterizationScale`, `ShouldDetectMonitorScaleChanges` ani `BoundsMode`. DPI czytają tylko `WebView2Base.OnRender` (`VisualTreeHelper.GetDpi`, `PixelsPerDip`) i `WebView2CompositionControl` (`UpdateDpiScale`, `SyncControllerBounds`); shell używa `wv2:WebView2` (HwndHost), nie kontrolki kompozycji. Skalę ustawia więc sam runtime: dokumentacja `Microsoft.Web.WebView2.Core.xml` (l. 3059-3071) mówi, że przy `ShouldDetectMonitorScaleChanges = true` WebView śledzi DPI monitora, aktualizuje `RasterizationScale` i podnosi `RasterizationScaleChanged`. App nigdzie nie ustawia tej właściwości (wartość domyślna `true` według publicznej dokumentacji Microsoft, lokalny XML jej nie podaje). Wniosek: `devicePixelRatio` = skala monitora jest oczekiwane, ale mechanizm jest inny niż w AD-8 („kontrolka WPF podaje to DPI do `RasterizationScale`”): robi to runtime, a nie kontrolka WPF. To ryzyko do poprawki tekstu AD-8 przez Winstona (handoff, `Open`); kod bez zmian.

**Decyzje (auto), 2026-12-02:**
- Monitor zastępczy, gdy nie ma ani monitora shella, ani głównego: `OskMonitor(0, 0, OskStageWidth, OskStageHeight, windowDpiScale)`. AD-8 zabrania tylko `SystemParameters.PrimaryScreen*`; obie porażki Win32 naraz to przypadek skrajny, a scena 1920×1080 daje okno o znanym rozmiarze i rośnięcie w górę dla rzędu wariantów. Bez nowego wpisu logu (`oskMonitorUnavailable` już jest).
- Parkowanie przy nieudanym `GetSystemMetrics`: `virtualLeftPx = −32000`, współrzędna, której Windows używa dla okien zminimalizowanych, poza każdym ekranem.
- Zmiana DPI wywołana przez własne `Reposition` okna nie podnosi `ScaleChanged`: `Reposition` i tak kładzie okno po ruchu, a zdarzenie dałoby drugie `Reposition` i drugi wpis `oskRepositioned`.
- `IOskSurface.ScaleChanged` ma pustą domyślną implementację, jak `ReadPointer`, więc 5 fałszywych powierzchni w testach się nie zmienia.
- `followup_review_recommended` zostaje `false` mimo zdania briefu o ryzyku HIGH: reguła projektu w `bmad-build-auto` (decyzja użytkownika, 2026-11-15) zabrania ustawiania tej flagi z powodu ryzyka albo briefu; flagę ustawia tylko Finalize kroku 4.

**Przegląd 11 miejsc AD-8 (Notes biletu):** 1 manifest + csproj (kod, test źródeł); 2 `PerMonitorDpiScope` (komentarz); 3 `PointerInput` (komentarz + test arytmetyki); 4 `Win32MonitorLookup` (scope, monitor główny, lewa krawędź wirtualnego ekranu); 5 `Win32DisplayLayoutReader` (komentarz + test `shellDpi`); 6 `OskWindow` (krok DPI, `OnDpiChanged`, fallback, `ParkOffscreen`, komentarze); 7 `OskPlacement` (komentarz + nowe czyste funkcje); 8 `ShellWindow` + WebView2 (bez zmian, dowód wyżej); 9 `fitStage` (wyciągnięcie czystej funkcji + test); 10 testy Desktop (komentarze); 11 `tools/check-osk-netflix.ps1` (tekst).

**Ryzyko przyjęte (AD-8):** czy ukryte okno OSK dostaje `WM_DPICHANGED` przy ruchu na monitor o innej skali, nie zmierzono; na jednym TV krok nie biegnie.

## Verification

Maszyna: ALDER (`B760 Pro RS/D4`). Wszystkie polecenia biegły na commicie `76ea0bed01d037c0f1f2ceacc7285e86101c1491` z niezatwierdzonymi zmianami tego etapu (commit etapu: SHA w handoffie etapu i w `git log` gałęzi). Logi w `%TEMP%\mediastation-briefs\`.

**Commands (record, dev stage, 2026-12-02):**
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~AppManifestSourceTests"` przed zadaniem 2 -- exit 2, czerwony: 4 z 5 testów padły asercją `brak src/MediaStation.App/app.manifest` (nie błędem kompilacji); piąty (`SetProcessDpiAwareness` w `src`) zielony. Log: `backlog-27-dev-test-red.log`. Po zadaniu 2 wszystkie 5 zielone (przebiegi 3 i 4).
- `dotnet build src/MediaStation.App/MediaStation.App.csproj` -- exit 0, `Build succeeded`, 0 błędów. Wyjście pokazuje 5 ostrzeżeń `CS8602` w `tests/MediaStation.Core.Tests/OrchestratorLoopTests.cs` (linie 2173-2182), plik bez zmian w tym tickecie; ostrzeżeń kodu App: 0.
- Odczyt osadzonego manifestu z `src/MediaStation.App/bin/Debug/net10.0-windows/MediaStation.exe` (PowerShell: `LoadLibraryEx` + `FindResource` `RT_MANIFEST` id 1; `mt.exe` niepotrzebny) -- manifest ma `<dpiAwareness>PerMonitorV2, PerMonitor</dpiAwareness>` i `<dpiAware>true/pm</dpiAware>` (oba dopasowania `True`).
- `rg -n "(App|product)( itself)? (is|stays) \S*SYSTEM_AWARE" src tests tools/check-osk-netflix.ps1` -- exit 1, brak trafień. Samo `SYSTEM_AWARE` w tych ścieżkach też nie występuje.
- `rg -n "SystemParameters\.(PrimaryScreen|VirtualScreenLeft)" src` -- exit 1, brak trafień (po przeformułowaniu trzech komentarzy).
- `dotnet test --filter "Category!=Desktop"` (katalog repo), cztery przebiegi, bo kod zmieniał się między nimi:
  - `backlog-27-dev-test-1.log`: exit 1, błąd kompilacji `MediaStation.App.Tests` (brak symboli w jego `NativeMethods.txt`); żaden test nie biegł.
  - `backlog-27-dev-test-2.log`: exit 2, 5749 testów, 1 czerwony: `MediaStation.Core.Tests.OskWindowSourceTests.Panel_geometry_follows_the_stage_the_gutter_and_the_mockup_rows` (`System.FormatException : The input string '' was not in a correct format`: test czytał `STAGE_WIDTH` z `main.tsx`; naprawione, patrz Implementation Notes).
  - `backlog-27-dev-test-3.log`: exit 0, 5749 testów, 0 czerwonych.
  - `backlog-27-dev-test-4.log` (ostatni, po `OskDpiChangeFilter` i `ChooseMonitor`): exit 0, 5756 testów, 0 czerwonych, 0 pominiętych.
  - `backlog-27-dev-test-5.log` (po poprawkach z przeglądu: `Win32MonitorLookupTests`, test nieużywalnego pokazania, szerszy test źródeł, `stage.test.ts`): exit 0, 5759 testów, 0 czerwonych, 0 pominiętych. To ostatni przebieg przed commitem.
- `npm run contracts` i `npm run typecheck` w `web/` -- exit 0 oba. `npm test` w `web/` -- exit 0, 62 pliki, 2444 testy zielone, w tym `stage.test.ts` (10 testów). Logi: `backlog-27-dev-test-npm-1.log` (przed przeglądem) i `backlog-27-dev-test-npm-2.log` (po przeglądzie, ten sam wynik).

**Matrix Test Audit (I/O i przypadki brzegowe), test dla każdego wiersza:**
- Manifest: `AppManifestSourceTests` (5 testów).
- Monitor shella w PMv2: `OskPlacementTests.A_4k_monitor_in_a_per_monitor_process_is_divided_by_the_scale_of_the_shell_at_100_150_and_300_percent` (96/144/288).
- Region = prostokąt: `OskPlacementTests.The_region_in_pixels_is_the_window_in_pixels_at_each_scale`, `ClipCornerInsetTests.The_region_of_the_window_at_a_scale_gives_an_inset_above_zero_...` (skala 1, 1,5, 3).
- Okno z innym DPI: `OskPlacementTests.A_window_of_another_dpi_goes_to_the_corner_...` i `A_placement_on_a_monitor_of_another_dpi_moves_the_window_first_...`.
- Okno z tym samym DPI: `A_window_with_the_dpi_of_the_monitor_has_no_step_to_the_corner`, `A_placement_on_a_monitor_of_the_same_dpi_only_places_the_window`.
- Zmiana DPI otwartego okna: `WindowOskPortTests.A_change_of_the_dpi_of_an_open_keyboard_places_it_once_...`, `..._of_a_closed_keyboard_does_nothing`, `..._never_shown_does_nothing`, `After_dispose_...`; własne `Reposition` bez zdarzenia: `OskPlacementTests.A_change_of_the_dpi_during_the_own_placement_is_not_passed_on_...` i `The_filter_is_open_again_after_a_placement_that_throws`.
- Brak monitora shella: `OskPlacementTests.The_monitor_of_the_shell_wins_and_without_it_the_primary_monitor_...`, `The_stage_sized_monitor_places_the_panel_inside_the_stage_at_each_window_dpi`.
- Parkowanie: `OskPlacementTests.The_parking_puts_the_right_edge_...` (ujemny i zerowy `virtualLeftPx`, skala 1, 1,5, 3), `An_unreadable_virtual_screen_parks_the_window_at_minus_32000_pixels`.
- `fitStage`: `web/shell/src/stage.test.ts`.
- `shellDpi` przy 300%: `DisplayChangeReporterTests.At_300_percent_the_entry_carries_the_dpi_...`.
Wszystkie biegły i przeszły w przebiegu 5 (`dotnet`) albo w `npm test`.

**Live (not-applicable: live checks off):**
- Ostrość shella i OSK na TV 4K przy 300% -- `not-applicable`, powód `live checks off`; odbiór na UM760.
- Układ shella przy 100% i 150% na ekranie -- `not-applicable`, powód `live checks off`; odbiór na UM760.
- Położenie OSK, clip i klik w narożniku przy 300% (`tools/check-osk-netflix.ps1`, kroki 4.x, etap `cursor-dpi-awareness` oczekuje `per-monitor`) -- `not-applicable`, powód `live checks off`; odbiór na UM760.
- Okno OSK przy kilku monitorach o różnych skalach (`WM_DPICHANGED` ukrytego okna) -- `not-applicable`, powód `live checks off`; odbiór na UM760.
- Ponowne zalogowanie przy 300% (hipoteza z Reproduction) -- `not-applicable`, powód `live checks off`; nie zmienia decyzji (AD-8).

## Auto Run Result

Status: built. Ran on ALDER (`B760 Pro RS/D4`), 2026-12-02, na bazie `76ea0bed01d037c0f1f2ceacc7285e86101c1491`. Route `full`, przegląd `thorough` (4 soczewki: blind-hunter, edge-case-hunter, verification-gap, intent-alignment), jeden przebieg.

**Zmiana.** App jest PerMonitorV2 przez `src/MediaStation.App/app.manifest` (`PerMonitorV2, PerMonitor`, `true/pm`), wskazany przez `ApplicationManifest` w `MediaStation.App.csproj`; kod nie woła `SetProcessDpiAwareness*` (test źródeł pilnuje). Osadzony manifest w `MediaStation.exe` sprawdzony. 11 miejsc AD-8: kod w `Win32MonitorLookup` (scope, monitor główny, lewa krawędź ekranu wirtualnego), `OskPlacement` (`MonitorEntry`, `ParkLeft`, `Reposition`, `ChooseMonitor`, `OskDpiChangeFilter`), `OskWindow` (krok DPI przed położeniem, `OnDpiChanged` → `IOskSurface.ScaleChanged` → port jak zmiana ekranu, fallback na monitor główny, parkowanie w pikselach fizycznych), `web/shell` (`stageFit` w `stage.ts`); komentarze w `PerMonitorDpiScope`, `PointerInput`, `Win32DisplayLayoutReader`, dwóch testach Desktop; tekst w `tools/check-osk-netflix.ps1`; `ShellWindow`/WebView2 bez zmian (dowód w Design Notes).

**Pliki.** Lista i uzasadnienia w `## Implementation Notes`. Nowe pliki: `app.manifest`, `AppManifestSourceTests.cs`, `Win32MonitorLookupTests.cs`, `stage.ts`, `stage.test.ts`.

**Przegląd.** 38 findings: high 0, medium 1, low 24, false 10, maybe-false 3. Zastosowane poprawki (patch, 7 wierszy w 5 poprawkach): test `Win32MonitorLookup` (medium), test zmiany DPI pod nieużywalnym pokazaniem, szerszy test źródeł (`SetProcessDpiAware`, bez rozróżniania wielkości liter), pusta asercja w `stage.test.ts` (2 wiersze), komentarz `OskMonitor`. Odłożone (`deferred`, 3 pozycje): krok DPI przy ukrytym oknie i wybór monitora (maybe-false, medium niezweryfikowane, pomiar UM760), zdarzenie `OnDpiChanged` po wyjściu z filtra (maybe-false, medium niezweryfikowane), `check-osk-netflix.ps1` nie sprawdza awareness (low, stan sprzed zmiany). Odrzucone wiersze (reject) z powodami są w `## Review Triage Log`.

**Follow-up review: `false`.** Patche tego przebiegu: 1 medium, 0 high, reszta low; próg (high albo ≥ 2 medium) nie przekroczony.

**Weryfikacja.** `## Verification`: manifest RED (4 asercje „brak src/MediaStation.App/app.manifest”) i GREEN; `dotnet build` App exit 0; osadzony manifest OK; oba `rg` bez trafień; `dotnet test --filter "Category!=Desktop"` ostatni przebieg (`-test-5.log`) exit 0, 5759 testów, 0 czerwonych; `npm run contracts`, `typecheck`, `npm test` exit 0 (2444 testy). Wiersze live `not-applicable`, powód `live checks off`.

**Ryzyka resztkowe.** (1) Czy ukryte okno OSK dostaje `WM_DPICHANGED` przy ruchu na monitor o innej skali i który monitor wybiera Windows, gdy okno przy starym DPI jest szersze niż monitor: nie zmierzono (AD-8, ryzyko przyjęte), punkt odbioru UM760 przy kilku monitorach. (2) Okablowanie `OskWindow` (szwy, `OnDpiChanged`) nie ma testu na prawdziwym oknie (testy Desktop nie biegną przy wyłączonych live checks); logika jest w czystych typach z testami. (3) Różnica wobec tekstu AD-8: `RasterizationScale` ustawia runtime WebView2, nie kontrolka WPF (do poprawki tekstu przez Winstona). (4) Ostrość na TV 4K przy 300%, układ przy 100% i 150%, OSK przy 300% i kilka monitorów: odbiór użytkownika na UM760.
