---
title: 'Klik albo OK pilota w zaokrąglonym rogu okna OSK zamyka klawiaturę'
type: 'bugfix'
ticket: '18'
created: '2026-11-15'
status: 'built'
baseline_revision: '952ac5e509b07c54c389a2a7277aab01d20b12f3'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: [oversized]
deferred:
  - summary: >-
      Współrzędne regionu okna (`GetWindowRgn`, jednostki okna SYSTEM_AWARE) i prostokąta (`GetWindowRect` w kontekście per-monitor) mogą różnić się przy monitorze o skali innej niż systemowa, więc `PtInRegion` mógłby dać złą odpowiedź.
    evidence: |-
      Nie zmierzone: jeden ekran 3840x2160 przy 200% (skala systemowa = skali monitora) nie odtwarza rozjazdu; to samo ryzyko AD-8 „Przestrzeń współrzędnych” przyjmuje w DW-11 dla clipu. Rozstrzygnie pomiar na monitorze o innej skali niż systemowa (zmiana skali w trakcie sesji): róg poza regionem połknięty, środek klawisza przepuszczony, krok 4.6 kontroli.
    location: >-
      src/MediaStation.App/Platform/Input/PointerInput.cs (HitClipWindow)
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** Clip kursora w trybie `osk` to cały prostokąt okna OSK (`GetWindowRect`), a okno ma region z zaokrąglonymi rogami (`CreateRoundRectRgn`, promień `OskPanelRadius` 22 px sceny × skala × DPI, na UM760 44 px). Punkt w rogu clipu leży w prostokącie, ale poza regionem: hook go nie połyka (połyka tylko poza prostokątem), a system kieruje klik do okna pod spodem, czyli do Edge. Klik w stronę zdejmuje fokus z pola, strona wysyła `textFocus{false}`, a Orchestrator zamyka OSK z `textFocusLost` (DW-227) — dokładnie log z odbioru (S24, S27, DW-265).

**Approach:** Bramka kliku hooka w `osk` połyka także klik, którego punkt lądowania leży w prostokącie clipu, ale poza regionem okna `clipHwnd`. App sprawdza punkt na prawdziwym regionie okna (`GetWindowRgn` + `PtInRegion`) i podaje wynik w `PointerStroke`; Core decyduje bez Win32. Kontrola `check-osk-netflix.ps1` dostaje krok 4.6: klik w każdym rogu clipu. AD-8 „Narożniki” i DW-265 dostają zapis zmiany.

## Boundaries & Constraints

**Always:** Wskaźnik nie jest połykany poza klikiem poza oknem OSK w `osk` (AD-8): ruch i kółko nigdy, klik w regionie okna nigdy; zwolnienie przycisku idzie za decyzją wciśnięcia. Wynik nieznany (porażka `GetWindowRect`, uchwyt nieważny) zostawia dzisiejszą regułę prostokąta. Clip dalej równa się prostokątowi okna (krok 4.1, 4.2 bez zmian). `textFocus{false}` przy otwartej OSK dalej ją zamyka (DW-227). Okno OSK się nie aktywuje (zero `oskWindowActivated`). Core nie woła Win32; każde wywołanie Win32 bramki idzie w `PerMonitorDpiScope`. Nowe komentarze, nazwy testów i komunikaty kontroli po angielsku; plan i rejestr po polsku. Commity po ścieżkach, nigdy `git add -A`; bez push i tagu.

**Never:** Zmiana `web/` (gdyby była potrzebna: `blocked`, bo kontrola pauzy nie biegnie, DW-166, DW-230). Zmiana kształtu okna, regionu, promienia, `AllowsTransparency` albo clipu (AD-9). Nowy wpis logu, nowy poziom (AD-14) i nowy rekord kontraktu (AD-16). `WindowFromPoint` albo inne wywołanie, które wysyła komunikat do wątku UI, w callbacku hooka. Operacje zasilania i ekranu, wpisywanie w okna użytkownika, działania na koncie Netflix poza kontrolami. Zmiana `.agents/skills/`, `AGENTS.md`, `_bmad/custom/fp-orchestrator.toml`.

## I/O & Edge-Case Matrix

| Scenariusz | Stan / wejście | Oczekiwane | Błąd |
|---|---|---|---|
| Klik w rogu | `osk`, clip = okno, wciśnięcie w (R-1, T), poza regionem | połknięte, zwolnienie też; OSK otwarta, brak `textFocus{false}` | — |
| Cztery rogi | (L,T), (R-1,T), (L,B-1), (R-1,B-1) | każdy połknięty | — |
| Klik w regionie | środek, klawisz, środek każdej krawędzi | przechodzi do okna OSK; klawisz zatwierdza jak w 8.6 | — |
| Klik poza clipem | clip zdjęty, punkt nad panelem | połknięty jak dziś (DW-220) | — |
| Rząd wariantów otwarty | okno wyższe, nowy region | rogi nowego prostokąta połknięte | — |
| Okno bez regionu | `GetWindowRgn` = `ERROR` | punkt w prostokącie liczy się jako okno, przechodzi | — |
| Wynik nieznany | `GetWindowRect` pada (np. uchwyt 0x1234 w testach) | `LandsOnWindow = null`, reguła prostokąta | bez wyjątku |
| Inny tryb | `shell`, `app`, `osk` bez `clipHwnd` | test regionu nie jest wołany, przechodzi | — |
| `osk` bez clipu | obce okno na wierzchu, clip zwolniony | przechodzi (AD-8 „Tylko nad naszym oknem”) | — |
| Ruch, kółko w rogu | `Move`, `Wheel` | przechodzi, test regionu nie jest wołany | — |
| Własne wstrzyknięcie | `dwExtraInfo` = znacznik | przechodzi | — |

</intent-contract>

## Code Map

Wiersze na `952ac5e`.

- `src/MediaStation.Core/Input/PointerStroke.cs` -- `PointerStroke` (l. 36-46): nowy ostatni parametr `bool? LandsOnWindow = null` (czy punkt, z którego decyduje bramka, leży w kształcie okna clipu; `null` = nie sprawdzono). `PointerLanding.StrokeFor` (l. 75-93): nowy parametr `Func<long, int, int, bool?>? hitWindow = null`; tylko dla `ButtonDown` w wierszu z `PointerClip.WindowOf(routing)` `is { } hwnd` woła `hitWindow(hwnd, LandX ?? X, LandY ?? Y)` po `Stroke(...)` i zwraca `stroke with { LandsOnWindow = … }`; zwolnienie, ruch, kółko i inne wiersze bez wywołania. `Stroke` bez zmian. Komentarze klas dopisują region (AD-8 „Narożniki”).
- `src/MediaStation.Core/Input/InputPolicy.cs` -- `OnPointer` (l. 351-397): `outsideClip` = `osk` && `clip is { }` && (`!rectangle.Contains(LandX ?? X, LandY ?? Y)` || `pointer.LandsOnWindow == false`); zbiór `_swallowedButtons` bez zmian; komentarz mówi o rogu regionu. `InputCalibration.OnPointer` i `TracingInputTarget` bez zmian.
- `src/MediaStation.App/Platform/Input/PointerInput.cs` -- ctor (l. 38-58): nowy szew `Func<long, int, int, bool?>? hitWindow = null` (domyślnie `HitClipWindow`), pole obok `_readSystemClip`; `PointerStrokeOf` (l. 141-151) podaje go do `StrokeFor`. Nowa metoda `HitClipWindow(long handle, int x, int y)` wzorem `MeasureClipWindow` (l. 241-256): w `PerMonitorDpiScope` `GetWindowRect` (porażka → `null`), punkt poza prostokątem → `false`, `CreateRectRgn(0,0,0,0)` (pusty uchwyt → `null`), `GetWindowRgn` = `ERROR` (okno bez regionu) → `true`, inaczej `PtInRegion(rgn, x - left, y - top)`; `DeleteObject` w `finally`. Komentarz klasy i `PointerStrokeOf` dopisują region.
- `src/MediaStation.App/Platform/System/NativeMethods.txt` -- dopisać `GetWindowRgn`, `PtInRegion`, `CreateRectRgn`, `DeleteObject` (obok `CreateRoundRectRgn`, `SetWindowRgn`, l. 126-127); użyć przeciążeń, które CsWin32 wygeneruje.
- `src/MediaStation.App/Shell/OskWindow.xaml.cs` (`RoundCorners`, l. 179-192), `src/MediaStation.App/Platform/Window/OskWindowChrome.cs` (`RoundCorners`, l. 72-84) -- tylko do odczytu: źródło regionu; bez zmian.
- `src/MediaStation.App/Platform/Input/InputHub.cs:365-370` -- tylko do odczytu: `OnPointer(pointer, _pointer.Clip)` po `Process`; bez zmian.
- `tests/MediaStation.Core.Tests/PointerLandingTests.cs` -- wzór `Reader` i `Of(...)`; nowe przypadki `hitWindow` z macierzy (wołany tylko dla wciśnięcia w wierszu z clipem i z punktem bramki; wynik w `LandsOnWindow`; róg z `false` połknięty z zwolnieniem, `true` przechodzi, `null` = reguła prostokąta).
- `tests/MediaStation.Core.Tests/PointerPolicyTests.cs` -- `OnPointer` z `LandsOnWindow = false`: `osk` z clipem połyka, `shell`/`app` i `clip = null` przepuszczają, znacznik własny przechodzi.
- `tests/MediaStation.App.Tests/PointerInputTests.cs` -- `Rig` (l. 24-60): bez zmiany istniejących przypadków (uchwyt 0x1234 daje domyślnie `null`); nowy przypadek z szwem `hitWindow`: wołany po `readClip`, tylko dla wciśnięcia, z punktem lądowania.
- `tests/MediaStation.App.Tests/OskWindowCornerClickTests.cs` (nowy) -- test szwu hook → `PointerStroke` → `OnPointer` na prawdziwym oknie: `WithWindow` jak `OskWindowHitTestTests.cs:18-35` (STA, `CreateHandle`, `Show` poza ekranem, `UpdateLayout`); prostokąt z `PInvoke.GetWindowRect(window.Hwnd)` w `PerMonitorDpiScope`; `PointerInput` z routingiem `osk` i `clipHwnd = window.Hwnd`, szwy `measure` (ten prostokąt, `Visible`, `OnMonitor` true), `readSystemClip` (prostokąt), `apply` (true), `foreground: null`, domyślne `hitWindow`; `InputPolicy(new InputConfig([], []), FakeTimeProvider, routing)` jak `PointerLandingTests.cs:106`. Przypadki: `Process(WM_LBUTTONDOWN, x, y, 0, 0, t, 0)` i `WM_LBUTTONUP` w każdym z 4 rogów → `Swallow` true; środek i środek każdej krawędzi → false; to samo z otwartym rzędem wariantów (`OskWindowHitTestTests.cs:134-153`).
- `tools/check-osk-netflix.ps1` -- nagłówek kroku 4 (l. 27-37) i nowy krok 4.6 po 4.5 (l. 806-826), przed końcowymi asercjami M4 (l. 828-836). Pomocniki: `Move-CursorBy`, `Get-CursorPhysical`, `Get-OskState`, `Get-FocusLostCount`, `Get-OskPageState`, `Test-QueryIs`, `Get-Count`, `Add-Jsonl`, `$MOUSEEVENTF_LEFTDOWN`/`UP`; wzór rejestratora strony `Install-FocusRecorder` (l. 278-283).
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- AD-8 „Narożniki” (l. 344) i zdanie „Jedynym wyjątkiem jest kliknięcie poza `clipHwnd` w `osk`” (l. 347); `.memlog.md` obok (wpis `event`).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-265 (l. 2680-2687).

## Tasks & Acceptance

Kolejność 1 → 7. Wykonane zadanie oznaczyć `[x]`.

**Execution:**
- [x] `tests/MediaStation.App.Tests/OskWindowCornerClickTests.cs` -- napisać najpierw, uruchomić na kodzie `952ac5e` (`dotnet test --filter OskWindowCornerClickTests`) i zapisać w Implementation Notes, że rogi padają (`Swallow` false); po zmianie przechodzą -- AC1
- [x] `src/MediaStation.Core/Input/PointerStroke.cs`, `src/MediaStation.Core/Input/InputPolicy.cs` -- `LandsOnWindow`, `hitWindow` w `StrokeFor`, bramka -- AC1
- [x] `src/MediaStation.App/Platform/System/NativeMethods.txt`, `src/MediaStation.App/Platform/Input/PointerInput.cs` -- szew i `HitClipWindow` -- AC1
- [x] `tests/MediaStation.Core.Tests/PointerLandingTests.cs`, `tests/MediaStation.Core.Tests/PointerPolicyTests.cs`, `tests/MediaStation.App.Tests/PointerInputTests.cs` -- przypadki macierzy; mutacja (bramka bez `LandsOnWindow`) daje FAIL testu rogów, przywrócona -- AC1
- [x] `tools/check-osk-netflix.ps1` -- krok 4.6 i nagłówek (szczegóły w Design Notes) -- AC2
- [x] `architecture-mediastation.md`, `.memlog.md` -- AD-8 „Narożniki” i wyjątek wskaźnika `[ticket 8.18, 2026-11-15 (auto)]`, wpis `event` -- AC4
- [x] `deferred-work.md` -- DW-265 `Update (2026-11-15 (auto), [ticket 8.18])` z przyczyną i poprawką, `status: closed` -- AC4

**Acceptance Criteria:**
- AC1: Given `dotnet test MediaStation.slnx` na bieżącej maszynie, when biegną przypadki macierzy, then `OskWindowCornerClickTests` (zapisany jako FAIL na `952ac5e`) przechodzi: wciśnięcie i zwolnienie w każdym z 4 rogów prawdziwego okna OSK są połknięte, także z otwartym rzędem wariantów, środek i środki krawędzi przechodzą; całość kod 0.
- AC2: Given opublikowana gałąź, when E2E uruchamia raz `tools/check-osk-netflix.ps1`, then krok 4.6 w każdym z 4 rogów: kursor w rogu clipu (±1 px), po kliku `mouse_event` OSK otwarta, zero nowych `pageTextFocusHandled` z `active:false`, zero kliknięć widzianych przez stronę, pole `activeElement`, `?q=` bez zmiany; kroki 4.4 (klik klawisza wpisuje) i 4.5 (klik poza clipem połknięty) i 4b (litery D-padem w polu po kliku w róg, jeden fokus: `Assert-M2`) przechodzą; zero `oskWindowActivated`; kod 0.
- AC3: Given ta sama gałąź, when E2E uruchamia raz `tools/check-netflix-dpad.ps1`, then kod 0 (kroki 1–17; „nie dotyczy” tylko z przyczyn spoza kodu: bramka profilu, `limit`, blokada foreground, brak sesji Netflixa; krok 13 tylko jako DW-262 z nazwą).
- AC4: Given architektura i rejestr, when czyta się AD-8 i DW-265, then „Narożniki” mówi, że klik w rogu poza regionem jest połykany (szew `LandsOnWindow`, `GetWindowRgn`/`PtInRegion`), wyjątek wskaźnika obejmuje region, `.memlog.md` ma wpis `event`, a DW-265 ma `Update` z przyczyną i `status: closed`.

## Implementation Notes

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), 2026-11-15. Gałąź `ticket/8.18-...`, baza `952ac5e`.

- **Test przed zmianą (AC1).** `OskWindowCornerClickTests` napisany pierwszy i uruchomiony na kodzie `952ac5e` (`dotnet test tests/MediaStation.App.Tests --filter OskWindowCornerClickTests`): oba przypadki FAIL, `Swallow` false w rogu: „The click in the top-left corner (-6784,1388) ... must be swallowed with its release” (okno zaparkowane poza ekranem) oraz to samo z rzędem wariantów (`(224,1216)`). Po zmianie przechodzą (3 przypadki, w tym okno bez regionu).
- **Mutacja.** Bramka `InputPolicy.OnPointer` bez `|| pointer.LandsOnWindow == false`: FAIL 3 testów (`OskWindowCornerClickTests` x2 i `PointerInputTests.The_press_asks_the_window_...`); przywrócona, pełny zestaw zielony.
- **Core.** `PointerStroke.LandsOnWindow` (`bool?`, ostatni parametr z domyślnym `null`); `PointerLanding.StrokeFor(..., hitWindow)`: tylko wciśnięcie w wierszu z `PointerClip.WindowOf(routing)` woła `hitWindow(uchwyt, LandX ?? X, LandY ?? Y)`; zwolnienie, ruch, kółko i inne wiersze bez wywołania. `InputPolicy.OnPointer`: `outsideClip` rozszerzone o `pointer.LandsOnWindow == false`; zbiór `_swallowedButtons` bez zmian, więc zwolnienie idzie za decyzją wciśnięcia.
- **App.** `PointerInput`: szew `hitWindow` (domyślnie `HitClipWindow`), podawany do `StrokeFor`. `HitClipWindow` w `PerMonitorDpiScope`: `GetWindowRect` (porażka `null`), punkt poza prostokątem `false`, `CreateRectRgn(0,0,0,0)` (pusty uchwyt `null`), `GetWindowRgn` = `RGN_ERROR` (okno bez regionu) `true`, inaczej `PtInRegion(region, x - left, y - top)`, `DeleteObject` w `finally`, wyjątek (poza OOM) daje `null`. Szew woła się przed `SyncClip`, po odczycie `GetClipCursor` (kolejność sprawdza `PointerInputTests`). `NativeMethods.txt` (App i testy): `GetWindowRgn`, `PtInRegion`, `CreateRectRgn`, `DeleteObject`.
- **Testy.** `PointerLandingTests` (7 nowych przypadków: wywołanie tylko dla wciśnięcia z uchwytem i punktem lądowania, surowy punkt bez clipu, wiersze bez clipu, `null` = reguła prostokąta), `PointerPolicyTests` (6: róg połknięty z zwolnieniem, `true`/`null` przechodzi, `shell`/`app`, clip zdjęty, własne wstrzyknięcie, ruch i kółko), `PointerInputTests` (5: kolejność `readClip`, `hitWindow`, `measure`, `apply`; punkt lądowania; zwolnienie, ruch, kółko i wiersz bez okna nie pytają; domyślny szew z uchwytem 0x1234 daje `null`), `OskWindowCornerClickTests` (nowy: 4 rogi z wciśnięciem i zwolnieniem, środek, środek klawisza `p` i środki krawędzi przechodzą, rząd wariantów otwarty, okno bez regionu przepuszcza róg). `OskWindowCornerClickTests` i `OskWindowHitTestTests` dostały `[Collection("ForegroundHarness")]`: równoległe ładowanie XAML okna OSK z trzech klas dało jednorazowo `ArgumentOutOfRangeException` w `PackagePart.CleanUpRequestedStreamsList` (`OskWindowHitTestTests.A_point_outside_every_key_is_no_key`); po serializacji 3 pełne przebiegi po 3678 testów bez porażki.
- **Kontrola.** `tools/check-osk-netflix.ps1`: krok 4.6 po 4.5 (nagłówek kroku 4 dopisany), nowe `Install-ClickRecorder`, `Get-ClickCount`, `Move-CursorIntoCorner` (do 3 prób po 3 pchnięcia, róg ±1 px); rekord `cursor-corner-<nazwa>` (`at`, `reached`, `pageClicks`, `focusLost`, `closed`, `open`, `fieldStillFocused`, `pointerEntries`); po pierwszym zamknięciu pozostałe rogi pomijane z `Note`. Nie biegła na żywo: to etap E2E.
- **Dokumenty.** AD-8 „Narożniki” i zdanie o jedynym wyjątku wskaźnika `[ticket 8.18, 2026-11-15 (auto)]` jako „Zmiana AD w budowie” (decyzja 4 planu), `.memlog.md` wpis `event`, DW-265 `status: closed` z `Update`. Bez nowego AD, wpisu logu, poziomu (AD-14) i rekordu kontraktu (AD-16).
- **Weryfikacja (Verify, bez E2E).** `dotnet build MediaStation.slnx -c Release`: kod 0, 0 ostrzeżeń, 0 błędów. `dotnet test MediaStation.slnx`: 3678 zaliczonych, 0 porażek (3 przebiegi po poprawce kolekcji). Parser AST `tools/check-osk-netflix.ps1` w `powershell -NoProfile` i `pwsh -NoProfile`: 0 błędów. `tools/check-checks-module.ps1` przez `powershell` i `pwsh`: kod 0. `git diff --stat 952ac5e -- web/`: puste. Kontrola pauzy nie biegnie (DW-166, DW-230).
- **Audyt macierzy.** Każdy wiersz ma test, który biegł: klik w rogu i cztery rogi (`OskWindowCornerClickTests`, `PointerInputTests`, `PointerPolicyTests`), klik w regionie (środek, klawisz, krawędzie), klik poza clipem (`Click_outside_the_clip_rectangle_is_swallowed`), rząd wariantów (`With_the_variants_row_open_...`), okno bez regionu (`A_window_without_a_region_...`), wynik nieznany (`The_default_window_test_of_a_handle_that_does_not_exist_...`, `null` w `PointerLandingTests`), inny tryb i `osk` bez `clipHwnd` (`A_press_in_a_row_that_does_not_confine_the_cursor_never_asks_the_window`, `An_answer_..._outside_the_osk_mode`), `osk` bez clipu (`..._when_the_clip_is_released`), ruch i kółko, własne wstrzyknięcie.

## Plan Change Log

## Review Triage Log

### 2026-11-15 — Review pass
- verdicts: 26 findings — high 0, medium 2, low 12, false 10, maybe-false 2
- findings:
  - `[low]` `[reject]` Blind Hunter: porażka `HitClipWindow` (`null`) wraca do reguły prostokąta bez śladu w logu — Boundaries ticketu wykluczają nowy wpis logu i poziom (AD-14), a wynik nieznany ma wracać do reguły prostokąta (decyzja 5); poprawka wymagałaby nowego wpisu.
  - `[low]` `[reject]` Blind Hunter: połknięty klik w rogu nie zostawia śladu w logu — ten sam powód: nowy wpis logu wykluczony przez intencję; dowód daje krok 4.6 (brak `oskClosed`, brak kliku strony).
  - `[medium]` `[patch]` Blind Hunter: krok 4.6 klika także wtedy, gdy kursor nie doszedł do rogu, i psuje następne rogi i asercje pola — w `check-osk-netflix.ps1` róg nieosiągnięty daje problem, rekord `clicked false` i `continue` bez kliku. Ta sama przyczyna: Edge Case Hunter (`Move-CursorIntoCorner`, klik po „not reached”).
  - `[low]` `[reject]` Blind Hunter: krok 4.6 nie sprawdza, że piksel rogu leży poza regionem — test App na prawdziwym oknie (padał na `952ac5e`) dowodzi, że `PtInRegion` daje `false` w rogu; dodanie odczytu regionu w PowerShellu to nowa złożoność bez realnego ryzyka.
  - `[low]` `[patch]` Blind Hunter: `$clicksBase` przypisane i nieużywane (rejestrator klików zostaje na `window` do końca przebiegu, brak odczytu `-1` przy instalacji) — zmienna zastąpiona `[void](Install-ClickRecorder)`; odczyt `-1` przy rogu już jest problemem (`recorder was not in the page`).
  - `[false]` `[reject]` Blind Hunter: DW-265 zamknięte bez żywej reprodukcji — AC4 i decyzja 7 planu wprost każą ustawić `status: closed` z `Update` z przyczyną; ticket 8.18 i odbiór epiki (tylko „accepted” użytkownika zamyka epikę) dowodzą reszty.
  - `[low]` `[patch]` Blind Hunter: zdanie dokumentacji `InputPolicy.OnPointer` mieszało polski z angielskim — przepisane po angielsku (zdanie edytowane w tym wpisie); „Narozniki” w komentarzach skryptu zostaje ASCII (skrypt nie ma znaków spoza ASCII), bez zmiany.
  - `[low]` `[patch]` Blind Hunter: luki testowe i martwy kod — stały uchwyt 0x1234 w `Rig` mógłby nazywać żywe okno (Rig podstawia teraz `hitWindow` zwracający `null`, a test domyślnego szwu używa uchwytu 0x7FFFFFF1), nieużywana stała `ClipHwndWhenUnknown` usunięta, dodany test `LandsOnWindow = true` poza prostokątem clipu (połknięty); brak testu ścieżki wyjątku i porażki `CreateRectRgn` oraz okna przesuniętego między pomiarem a wciśnięciem odrzucone (niska szansa, szew i tak daje `null`).
  - `[false]` `[reject]` Blind Hunter: `NativeMethods.txt` projektu testów dodaje symbole, których testy nie wołają — `PointerInput.cs` jest linkowany do projektu testów i woła `GetWindowRgn`, `PtInRegion`, `CreateRectRgn`, `DeleteObject`; bez nich projekt się nie buduje.
  - `[low]` `[patch]` Blind Hunter: `[Collection("ForegroundHarness")]` na `OskWindowHitTestTests` bez wyjaśnienia — komentarz przy klasie `OskWindowCornerClickTests` (równoległe ładowanie XAML okna OSK ściga się w pakietach WPF); przyczyna już w Implementation Notes.
  - `[false]` `[reject]` Blind Hunter: koszt `GetWindowRect`/`CreateRectRgn`/`GetWindowRgn`/`PtInRegion` w callbacku hooka bez budżetu — wywołania biegną tylko przy wciśnięciu przycisku w trybie `osk`, nie przy ruchu; to kilka wywołań GDI w mikrosekundach, daleko od `LowLevelHooksTimeout`.
  - `[low]` `[reject]` Blind Hunter: założenia dokumentacji (okno bez `WS_EX_LAYOUTRTL`, tylko lewy przycisk testowany) — okno OSK nie jest RTL, a bramka z założenia dotyczy każdego przycisku (ten sam wiersz kodu), więc test lewego przycisku pokrywa regułę.
  - `[maybe-false]` `[defer]` Edge Case Hunter: przy monitorze o skali innej niż systemowa współrzędne regionu i prostokąta mogą się rozjechać — do sprawdzenia pomiarem na monitorze o innej skali (DW-11); `deferred` w ramce planu, `medium (unverified)`. Ta sama przyczyna: wiersz Verification Gap „mixed-DPI” (niezgłoszony jako luka).
  - `[false]` `[reject]` Edge Case Hunter: `RGN_ERROR` po zniszczeniu okna daje `true` zamiast `null` — okno zniszczone między `GetWindowRect` a `GetWindowRgn` to mikrosekundowe okno, a `true` daje regułę prostokąta, jak `null`.
  - `[low]` `[reject]` Edge Case Hunter: nieaktualny `clipHwnd` użyty ponownie przez obce okno — ten sam uchwyt zasila już prostokąt clipu (8.6); poza zakresem tego wpisu i nie pogarsza tego, co jest, a Orchestrator odświeża routing.
  - `[low]` `[reject]` Edge Case Hunter: własne wstrzyknięte wciśnięcie też woła `hitWindow` — OSK nie wstrzykuje kliknięć, więc koszt jest teoretyczny; pomijanie wymagałoby dodatkowego parametru w `StrokeFor`.
  - `[false]` `[reject]` Edge Case Hunter: kolejność (test okna przed `SyncClip`) rozjeżdża `LandsOnWindow` z `Clip` — oba odczytują okno w tej samej mikrosekundowej sekwencji hooka, a rozbieżność tylko połyka więcej (OR z regułą prostokąta), nigdy mniej.
  - `[false]` `[reject]` Edge Case Hunter: inne klasy ładujące XAML okna OSK poza kolekcją — `OskWindowHarnessTests` już jest w kolekcji `ForegroundHarness`, a `new OskWindow(` występuje tylko w klasach hit-test i rogów.
  - `[false]` `[reject]` Edge Case Hunter: rejestrator klików gubi licznik po przeładowaniu — odczyt `-1` daje problem „recorder was not in the page” (przed i po kliku), więc strata licznika nie ukrywa kliku.
  - `[medium]` `[patch]` Edge Case Hunter: klik mimo nieosiągniętego rogu (ta sama przyczyna co trzeci wiersz tego logu; naprawione tam).
  - `[low]` `[patch]` Verification Gap: żaden test nie sprawdza, że region utworzony przy każdym wciśnięciu jest usuwany (`DeleteObject`) — dodany test `Repeated_clicks_in_the_corners_do_not_leak_a_region_each` (GDI objects przez `GetGuiResources` po 300 klikach); mutacja bez `DeleteObject` daje FAIL (37 → 337), przywrócona.
  - `[low]` `[patch]` Verification Gap (Other): stały uchwyt 0x1234 jako „uchwyt, który nie istnieje” — naprawione razem z wierszem o lukach testowych.
  - `[maybe-false]` `[defer]` Verification Gap (Other): mixed-DPI `HitClipWindow` niemierzalne na jednym monitorze — ta sama przyczyna co wiersz Edge Case Hunter o skali (DW-11), jeden wpis w `deferred`.
  - `[false]` `[reject]` Intent Alignment: czytania R1–R5 i miejsce oczekiwań (system kieruje klik do Edge, łańcuch `textFocus{false}`) — opisowe; wpływ na system dowodzi krok 4.6 w etapie E2E, a testy jednostkowe dowodzą decyzji bramki; brak wady do poprawy.
  - `[false]` `[reject]` Intent Alignment: „OK pilota” jako Action w `osk` (R3), niezmieniona droga Actions — ticket opisuje OK jako lewy przycisk myszy w trybie żyroskopu (Reproduction), a Action OK idzie do OSK, nie do strony; w kodzie odpada (decyzja 1 planu, DW-265 `Update`).
  - `[false]` `[reject]` Intent Alignment: testy nie obejmują punktów między łukiem a krawędzią (poza pikselem rogu) i zgodności punktu lądowania z dostarczeniem — `PtInRegion` liczy całą okolicę rogu, punkt lądowania jest tym z DW-220, który kontrola 4.6 potwierdza na żywo.

## Design Notes

**Maszyna:** UM760 (MEDIASTATION / F7BSI / EliteMini Series), komenda z AGENTS.md, 2026-11-15. Gałąź `ticket/8.18-klik-albo-ok-pilota-w-zaokraglonym-rogu-okna-osk`, HEAD `952ac5e` (8.19 scalone). Plan bez żywych przebiegów.

**Przyczyna.** Na UM760 (3840×2160, 200%) okno ma prostokąt `[224,1388,3616,2052]` (8.19), promień regionu 22 × 1 × 2 = 44 px. Piksel rogu clipu, np. (3615, 1388), leży ok. 18 px za łukiem; każdy róg ma ok. 415 px² poza regionem. Region decyduje, które okno dostaje klik (Win32 nie wysyła komunikatów myszy poza region), więc klik idzie do Edge; `mousedown` na stronie zdejmuje fokus z pola. To daje log odbioru: `pageTextFocus active=false`, `oskClosed textFocusLost`, bez `oskPointerApplied` (panel nic nie dostał) i bez `oskActionApplied` (to klik myszy, nie klawisz). Druga droga z ticketu odpada w kodzie: `releaseField` (`web/page/drivers/netflix/driver.ts:268-271`) biegnie tylko na Action strony, a w `osk` Actions idą do OSK; `onScreen` zdejmuje fokus tylko na pierwszym ekranie `search` (l. 647-650). AD-8 zapisało ten róg jako ryzyko przyjęte („kilka pikseli”), a odbiór pokazał, że kursor żyroskopu pchnięty w górę i w prawo staje właśnie tam.

**Decyzje (2026-11-15 (auto), plan 8.18):**
1. Ścieżka kryteriów 1–4 ticketu, nie 5: przyczyna wynika z geometrii regionu i kodu, a test App na prawdziwym oknie pada na `952ac5e`; żywej reprodukcji w planie nie było, krok 4.6 dowodzi stanu po zmianie.
2. Połykanie w hooku zamiast zmiany okna. Odrzucone: `DWMWA_WINDOW_CORNER_PREFERENCE` (inny promień, tylko Windows 11, zmiana AD-9), okno warstwowe (`AllowsTransparency`: przezroczyste piksele też przepuszczają klik, niezmierzone w AD-9), mniejszy clip (tylko prostokąt, łamie 4.2).
3. Test na prawdziwym regionie (`GetWindowRgn` + `PtInRegion`), nie geometria z promienia: obejmuje zaokrąglenie krawędzi przy 200% i chwilę, w której okno już urosło (rząd wariantów), a region jeszcze nie; nie wysyła komunikatów. `WindowFromPoint` odrzucone, bo może wysłać `WM_NCHITTEST` do wątku UI z callbacku hooka (`LowLevelHooksTimeout`).
4. AD-8 poprawia budowa („Zmiana AD w budowie”): reguła „klik poza oknem OSK połykany, poza tym wskaźnik nigdy” zostaje; zmiana zamyka ryzyko przyjęte, które odbiór odrzucił, a ticket każe usunąć. Bez nowego AD, listy, wpisu logu i poziomu (AD-14).
5. Wynik nieznany (`null`) zostawia regułę prostokąta, bo wskaźnik to wyjście awaryjne (AD-8).
6. Pytania przeglądu z Notes ticketu: krawędź przy 200% → test regionu; chwila między pokazaniem a clipem → bez ważnego prostokąta clipu nie ma i nic nie jest połykane (AD-8 „Ważny prostokąt”), a pierwszy klik po pokazaniu dostaje clip przeliczony w tym samym zdarzeniu (`ProcessCore`: stroke, `SyncClip`, potem `OnPointer` z `Clip`), więc prostokąt i region już działają; rząd wariantów → `Reposition` ustawia region po zmianie rozmiaru, a lukę pokrywa test regionu. Ruch w rogu dalej trafia do strony (AD-8) i może obudzić hover pod rogiem: to R14, wpis 15, nie ten.
7. DW-265 zamknięty `Update`: pytanie do Winstona („czy utrata fokusu strony ma zamykać OSK”) rozstrzygają Boundaries ticketu (DW-227 zostaje); zmienia się tylko to, że klik w oknie nie zdejmuje fokusu.

**Krok 4.6 kontroli** (po 4.5, clip już przywrócony): nowa `Install-ClickRecorder` wzorem `Install-FocusRecorder` (nasłuch `pointerdown`, `mousedown`, `click` na `window` w fazie capture, tylko licznik, bez celu i pozycji; zwraca liczbę). Dla każdego rogu (`up-right`, `up-left`, `down-left`, `down-right`): 3 pchnięcia `Move-CursorBy` (±4000, ±3000) z 60 ms, 120 ms, `Get-CursorPhysical`; róg nieosiągnięty (> 1 px od rogu prostokąta) → problem `cursor: pushed <name> the cursor is at x,y, not in the corner of the window`; liczniki przed: `Get-FocusLostCount`, `Get-Count oskClosed`, `oskPointerApplied`, klików strony; `mouse_event` down, 60 ms, up, 600 ms; rekord `cursor-corner-<name>` (`at`, `reached`, `pageClicks`, `focusLost`, `closed`, `open`); problemy: `cursor: a click in the <name> corner reached the page` (klik strony > 0), `... closed the keyboard` (`oskClosed` przybył albo `-not (Get-OskState).open`), `... ended the field` (`Get-FocusLostCount` wzrósł), `... blurred the field` (`activeIsField` nie `true`), `... changed the field` (`Test-QueryIs` z markerem). Po pierwszym problemie zamknięcia pozostałe rogi się pomija (OSK zamknięta), z `Note`. Nagłówek kroku 4 dopisuje 4.6 (ticket 8.18).

## Verification

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- expected: kod 0, bez nowych ostrzeżeń
- `dotnet test MediaStation.slnx` -- expected: kod 0; `OskWindowCornerClickTests` FAIL na `952ac5e` zapisany przed zmianą
- parser AST `tools/check-osk-netflix.ps1` w `powershell -NoProfile` i `pwsh -NoProfile` -- expected: 0 błędów
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1` i to samo przez `pwsh -NoProfile -File` -- expected: kod 0
- `git diff --stat 952ac5e -- web/` -- expected: puste (inaczej `blocked`)
- E2E (fp-e2e stage):
  - `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, potem raz `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` -- expected: kod 0, rekordy `cursor-corner-*` z `reached true`, `pageClicks 0`, `focusLost 0`, `closed 0`, `open true` (AC2)
  - raz `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- expected: kod 0 (AC3)
  - `tools/check-netflix-pause.ps1` nie biegnie (DW-166, DW-230; diff nie dotyka `web/`)

## Auto Run Result

Dev stage (2026-11-15), UM760 (MEDIASTATION / F7BSI / EliteMini Series): status `built`.

**Zmiana.** Bramka kliku hooka w `osk` połyka też klik, którego punkt lądowania leży w prostokącie clipu, ale poza regionem okna `clipHwnd`. App (`PointerInput.HitClipWindow`, `GetWindowRgn` + `PtInRegion` w `PerMonitorDpiScope`) podaje wynik w `PointerStroke.LandsOnWindow`, `PointerLanding.StrokeFor` pyta tylko przy wciśnięciu w wierszu z clipem, a `InputPolicy.OnPointer` decyduje w Core bez Win32; `null` zostawia regułę prostokąta, zwolnienie idzie za wciśnięciem. Krok 4.6 `check-osk-netflix.ps1`: klik w każdym z 4 rogów. AD-8 „Narożniki” (Zmiana AD w budowie, decyzja 4), `.memlog.md`, DW-265 `closed`.

**Pliki.**
- `src/MediaStation.Core/Input/PointerStroke.cs`, `InputPolicy.cs` — `LandsOnWindow`, `hitWindow` w `StrokeFor`, bramka.
- `src/MediaStation.App/Platform/Input/PointerInput.cs`, `Platform/System/NativeMethods.txt` — szew `hitWindow`, `HitClipWindow`, symbole CsWin32.
- `tests/MediaStation.Core.Tests/PointerLandingTests.cs`, `PointerPolicyTests.cs`; `tests/MediaStation.App.Tests/PointerInputTests.cs`, `OskWindowCornerClickTests.cs` (nowy), `OskWindowHitTestTests.cs` (kolekcja), `NativeMethods.txt` — macierz, prawdziwe okno, przeciek regionu.
- `tools/check-osk-netflix.ps1` — krok 4.6, `Install-ClickRecorder`, `Get-ClickCount`, `Move-CursorIntoCorner`.
- `architecture-mediastation.md`, `.memlog.md`, `deferred-work.md` — AD-8, wpis `event`, DW-265.

**Przegląd (thorough, 4 soczewki, 26 ustaleń).** Poprawki (patch): 2 średnie (jedna przyczyna: krok 4.6 klikał mimo nieosiągniętego rogu) i 6 niskich (nieużywana zmienna, język zdania dokumentacji, stały uchwyt 0x1234 i martwa stała, test `LandsOnWindow = true` poza clipem, komentarz kolekcji, test przecieku regionu). Odroczone (`deferred` w ramce): 1 wpis, mixed-DPI regionu, `medium (unverified)`, DW-11. Odrzucone: 10 `false` i 8 `low` z powodami w dzienniku (nowy wpis logu wykluczony przez Boundaries, koszt hooka, uchwyt nieaktualny jak w 8.6, itd.).

**Follow-up review: `followup_review_recommended: true`.** Powód z decyzji Ticket leada (zmiana dotyka ścieżki okna i zamykania, lekcja A6), nie z liczby poprawek. Nieweryfikowane ryzyko: zachowanie na żywo (klik w rogu naprawdę nie trafia do Edge, po zmianie skali monitora region i prostokąt zgodne) potwierdza dopiero etap E2E (`check-osk-netflix.ps1` krok 4.6, `check-netflix-dpad.ps1`).

**Weryfikacja (ta maszyna, bez E2E).** `dotnet build MediaStation.slnx -c Release`: 0 ostrzeżeń, 0 błędów. `dotnet test MediaStation.slnx`: 3680 zaliczonych, 0 porażek (kilka przebiegów po poprawkach). `OskWindowCornerClickTests` FAIL na `952ac5e` (zapisane w Implementation Notes), po zmianie PASS; mutacja bramki (bez `LandsOnWindow`) FAIL 3 testów, mutacja bez `DeleteObject` FAIL testu przecieku. Parser AST `check-osk-netflix.ps1` (`powershell` i `pwsh`): 0 błędów; `check-checks-module.ps1` w obu: kod 0. `git diff --stat 952ac5e -- web/`: puste. Kontrola pauzy nie biegnie (DW-166, DW-230). Audyt macierzy: każdy wiersz ma test, który biegł.

**Ryzyka resztkowe.** Mixed-DPI (wpis `deferred`); żywe kroki 4.6, kroki 1–17 `check-netflix-dpad.ps1` i `check-osk-netflix.ps1` jeszcze nie biegły (etap E2E, `dotnet publish` przed nimi); porażka `HitClipWindow` wraca po cichu do reguły prostokąta (decyzja 5, bez nowego wpisu logu).

**Etap planowania (wcześniej).**

Planning stage (2026-11-15): status ready-for-dev (halt after planning). Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), HEAD `952ac5e509b07c54c389a2a7277aab01d20b12f3`. Przyczyna z geometrii regionu i kodu (Design Notes): róg prostokąta clipu leży poza zaokrąglonym regionem okna (44 px na UM760), więc klik trafia do Edge i zdejmuje fokus z pola; druga droga z ticketu (driver) odpada w kodzie. Droga: kryteria 1–4 ticketu; bramka hooka połyka klik poza regionem okna (`GetWindowRgn`/`PtInRegion` w App, `PointerStroke.LandsOnWindow` w Core), krok 4.6 `check-osk-netflix.ps1`, AD-8 „Narożniki” jako „Zmiana AD w budowie” (decyzja 4), DW-265 zamknięty. `web/` bez zmian, kontrola pauzy nie biegnie. Bez żywych przebiegów i bez zmian kodu w tym etapie. Niezależny przegląd przed scaleniem: `followup_review_recommended: true`.

## E2E checks

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), 2026-11-15 (dwa przebiegi 01:54-02:03 UTC). HEAD `44fe0b24ed9aed2179b30ef34134cc3d68d88429`. Aplikacja z `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` (kod 0); pierwszy start: `msg=start`, `data.version` = `1.0.0+44fe0b24...` (zgodne z HEAD). `git diff --stat 952ac5e -- web/` puste, więc kontrola pauzy nie biegnie (DW-166, DW-230).

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| AC2: klik w 4 rogach clipu OSK nie zamyka klawiatury, nie dociera do strony, pole zostaje; kroki 4.4, 4.5, 4b, brak `oskWindowActivated` | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` | pass, kod 0, `VERDICT PASS` | `measurements.jsonl` rekordy `cursor-corner-up-right` (3615,1388), `-up-left` (224,1388), `-down-left` (224,2051), `-down-right` (3615,2051): `reached true`, `pageClicks 0`, `focusLost 0`, `closed 0`, `open true`, `fieldStillFocused true`; zrzut `osk-cursor-corners.png` obejrzany (klawiatura otwarta, pole „zqzq” zachowane); folder `%LOCALAPPDATA%\MediaStation\logs\osk-netflix-evidence-20261115-015412`; ostrzeżenia/błędy przebiegu: tylko `appIconMissing` x1 |
| AC3: D-pad Netflixa, kroki 1-17 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` | pass, kod 0, `VERDICT PASS` | folder `...\netflix-dpad-evidence-20261115-015716`; jedyne „not applicable”: `episode-prompts` (brak `-EpisodePrompts`, opcjonalny); brak czerwonych kroków |
| Mixed-DPI `HitClipWindow` (wpis `deferred` planu) | — | not-applicable | jeden ekran 3840x2160 przy 200%, skala systemowa = skali monitora; brak drugiego monitora o innej skali |

E2E verdict: pass

## Independent review

Sesja Review 8.18 (2026-11-15 (auto)), ran on UM760 (MEDIASTATION / F7BSI / EliteMini Series), `bmad-review` pełny (adversarial, edge-case-hunter z planem jako `claims`, verification-gap; soczewki edytorskie nie dotyczą diffu kodu) na diffie gałęzi względem `952ac5e`; `also_consider`: ryzyko z `## Auto Run Result` (zachowanie na żywo, zgodność regionu i prostokąta po zmianie skali, cichy powrót do reguły prostokąta). 20 ustaleń; trzy soczewki niezależnie wskazały ten sam główny problem (mixed-DPI regionu).

**Patch (zastosowane).**
- Region w innej skali niż prostokąt (adversarial 1, edge-case 1 i 6, verification-gap 1, adversarial 11). App jest `SYSTEM_AWARE` (`PerMonitorDpiScope`), więc region `GetWindowRgn` jest w DPI okna, a prostokąt fizyczny; po zmianie skali w sesji przesunięcia fizyczne na mniejszym regionie połykałyby kliki w klawisze z prawej i u dołu, czyli gorzej niż przed 8.18. `HitClipWindow`: gdy oba boki ramki regionu (`GetRgnBox`) różnią się od prostokąta o więcej niż 2 px, wynik `null` (reguła prostokąta, jak na `952ac5e`); różnica jednego boku (okno urosło o rząd wariantów, region jeszcze nie) zostaje testem regionu wprost, bo system kieruje klik według tego regionu (zgodnie z AD-8). Przeskalowanie punktu odrzucone: bez pomiaru przy dwóch skalach nie wiadomo, czy system skaluje region przy wirtualizacji DPI (DW-273). Testy: `A_region_at_another_scale_is_no_measurement_so_the_rectangle_rule_keeps_every_key_clickable` (region o połowie rozmiaru: środek, klawisz `p`, krawędzie i rogi przechodzą) i `A_region_not_yet_grown_with_the_window_is_tested_as_is_because_the_system_routes_the_click_by_it`. AD-8 „Narożniki” dostaje zdanie o przestrzeni regionu, `.memlog.md` wpis `event`.
- Krok 4.6 nie sprawdzał `pointerEntries` (verification-gap 2, edge-case 4): po kliku w róg `oskPointerApplied` z `typed`, `deleted` albo `close` to problem „was applied by the keyboard”.
- Późne zamknięcie po ostatnim rogu (edge-case 5): po pętli 1 s czekania i problem, gdy przybył `oskClosed` albo OSK jest zamknięta; `$closedBefore` ustawione przed pętlą.
- DW-265 zamknięty bez żywej reprodukcji (adversarial 5): nowy `Update` mówi, że wpis wraca do `open`, jeśli powtórzenie S27 na odbiorze zamknie OSK z `textFocusLost`, i wskazuje DW-273.

**Defer.**
- DW-273 (adversarial 2, edge-case 3): cichy powrót do reguły prostokąta (porażka pomiaru, inna skala) bez śladu w logu; nowy wpis logu wykluczony przez Boundaries (AD-14), decyzja Winstona; pomiar przy zmianie skali.
- DW-274 (adversarial 8): kółko, ruch i samo `mouseup` w rogu idą do strony (AD-8: wskaźnik poza klikiem nie jest połykany); nie sprawdzono, czy zdejmują fokus pola.
- DW-275 (adversarial 4, część edge-case 4): krok 4.6 nie biegł na kodzie bez poprawki; rejestrator widzi tylko nasłuch `window` głównego dokumentu.
- Wpis `deferred` w ramce planu (mixed-DPI) zostaje; jego skutek „zła odpowiedź” zawęża patch do `null`, resztę niesie DW-273.

**Reject.**
- adversarial 3 (`NULLREGION` połyka wszystko): przy pustym regionie system nie oddaje oknu żadnego kliku, więc połknięcie chroni pole, a mysz i tak nie trafia w okno; `RoundCorners` nie ustawia pustego regionu (wraca przy rozmiarze ≤ 0).
- adversarial 6 (punkty przy łuku): przesunięcie lub skalę testu pilnują krawędzie przy przesunięciu 0 i `w-1` (muszą przejść) oraz nowy test regionu o połowie skali; promień zależy od skali maszyny testów.
- adversarial 7 (nieaktualny `$rect` w 4.6): krok 4.5 tuż przed 4.6 sprawdza, że clip po kliku równa się `$rect`, a między nimi nic nie zmienia rozmiaru okna.
- adversarial 9 (trzy odczyty na jedną decyzję): test regionu bierze prostokąt i region z tej samej chwili; okno zmienia się tylko w `Reposition`, rozjazd z clipem dotyczy jednego wciśnięcia, a różnica skali daje teraz `null`.
- adversarial 10 (koszt `hitWindow` przy każdym wciśnięciu): kilka wywołań GDI/USER na wciśnięcie przycisku, które jest rzadkie; test przecieku przy 300 klikach przechodzi.
- edge-case 2 (porażka `SetThreadDpiAwarenessContext`): na Windows 11 wywołanie nie zawodzi, a clip i punkt lądowania mają tę samą ekspozycję (AD-8, DW-11).
- edge-case 7 (twierdzenie „połyka tylko więcej”): nieaktualne po patchu; fałszywe `false` przy innej skali daje teraz `null`.

**Weryfikacja (ta maszyna, bez żywych kontroli).**
- `dotnet test tests/MediaStation.App.Tests --filter FullyQualifiedName~OskWindowCornerClickTests`: 6/6 PASS; mutacja (strażnik skali wyłączony) FAIL 1 (test regionu o połowie skali), po przywróceniu PASS.
- `dotnet build MediaStation.slnx -c Release`: 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx`: kod 0, 3682 zaliczonych, 0 porażek.
- `check-checks-module.ps1` i `check-run-entries.ps1` w `powershell` 5.1 i `pwsh` 7.7: każde kod 0; parser AST `check-osk-netflix.ps1` w obu: 0 błędów.
- `git diff --stat 952ac5e -- web/`: puste, kontrola pauzy nie biegnie.
- Nie biegło: żywe `check-osk-netflix.ps1` (krok 4.6 z nowymi asercjami) i `check-netflix-dpad.ps1` (brief: bez żywych kontroli); zmiana kroku 4.6 tylko dokłada asercje.
