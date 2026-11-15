---
title: 'Kursor w dolnych rogach okna klawiatury, poza zaokrąglonym regionem, uruchamia podgląd miniaturki pod oknem'
type: 'bugfix'
ticket: '22'
created: '2026-11-15'
status: 'built'
baseline_revision: '048c09e7d06b5d06401b4d3ca5cf31f32ef98a71'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred: []
---

<intent-contract>

## Intent

**Problem:** Clip kursora w `osk` to cały prostokąt okna OSK (`GetWindowRect`), a okno ma zaokrąglony region (`rounded.tile`, promień 22 px sceny, na UM760 44 px fizycznie). Kursor w rogu prostokąta stoi więc poza regionem, system kieruje tam ruch do strony pod oknem, a hover na miniaturce Netflixa uruchamia podgląd (B23, DW-288). 8.18 połyka tylko klik w tym miejscu (AD-8 „Narożniki”).

**Approach:** Clip przestaje sięgać rogów. `ClipCursor` dostaje prostokąt okna zwężony z każdej strony o **wcięcie narożnika** `d`: najmniejsze `d`, przy którym cztery narożne piksele zwężonego prostokąta leżą w prawdziwym regionie okna (`GetWindowRgn`, `PtInRegion`, jak w 8.18). Region jest wypukły, więc każdy osiągalny punkt clipu leży w oknie i `WindowFromPoint` zwraca okno OSK. Prostokąt okna zostaje prostokątem klawiatury dla bramki kliku, odsunięcia i przywrócenia kursora (8.15, 8.20). Reguła „Narożniki” zostaje bez zmian jako siatka: działa, gdy clipu nie ma (zdjął go inny proces), gdy region nie nadąża za oknem albo gdy wcięcia nie da się zmierzyć.

## Boundaries & Constraints

**Always:**
- Klik poza prostokątem okna i w rogu poza regionem w `osk` jest połykany razem ze zwolnieniem (8.18). Klik w regionie trafia do panelu (R5, R6).
- Poza `osk` wskaźnik bez zmian (AD-8). Fizyczna mysz zawsze działa.
- Kursor nigdy nie jest przesuwany w callbacku `WH_MOUSE_LL`. Pomiar w callbacku nie wysyła komunikatów do wątku UI: bez `WindowFromPoint`, tylko GDI na kopii regionu.
- `ClipCursorGate.Current` i `ClickGate` to dalej prostokąt okna. Zwężony jest tylko prostokąt podany do `ClipCursor` i oczekiwany z `GetClipCursor`.
- Wcięcie liczone jest z prawdziwego regionu, w `PerMonitorDpiScope`. Region przy każdym wywołaniu jest kopiowany do własnego obiektu i zwalniany w `finally`.
- Wcięcie `0`, czyli clip jak przed 8.22 z regułą 8.18, gdy:
  - okno nie ma regionu (`NULLREGION`, `RGN_ERROR`);
  - którykolwiek bok ramki regionu (`GetRgnBox`) różni się od prostokąta o więcej niż 2 px (inna skala, DW-11, albo region spóźniony za rzędem wariantów);
  - żadne `d` ≤ min(w, h) / 4 nie spełnia warunku;
  - zwężony prostokąt byłby pusty.
- Komentarze, nazwy testów i komunikaty kontroli po angielsku, plan i rejestr po polsku. Commity po ścieżkach, bez `git add -A`, push, tagu i scalania.

**Never:**
- Kształt okna, region, promień i `OskResources.xaml`: to DESIGN (Sally).
- Połykanie ruchu w hooku: odwraca „Wskaźnik nigdy nie jest połykany” i należy do Winstona.
- Dodatkowe okna nad rogami (AD-15).
- Wcięcie z geometrii promienia zamiast z regionu.
- Odsunięcie i przywrócenie kursora (8.15, 8.20), odroczenie 8.20, `PointerPark` ani reguła kliku `InputPolicy.OnPointer`. Nie rozstrzygamy DW-287 (wpis 23) ani DW-289.
- Zmiana `web/`. Gdyby była potrzebna, budowa kończy się `blocked`, a kontrola pauzy nie biegnie (DW-166, DW-230).
- Nowy Command, Event, pole kontraktu albo wpis logu (AD-16).
- Zmiana asercji istniejących testów.
- Prawdziwe `ClipCursor`, `SetCursorPos` i `SendInput` w `dotnet test`.
- Operacje zasilania i ekranu.
- Zmiany w `.agents/skills/`, `AGENTS.md` i `epic-do-oceny`.

## I/O & Edge-Case Matrix

| Scenariusz | Stan | Oczekiwane |
|---|---|---|
| Okno OSK z regionem `rounded.tile`, foreground nasz, `osk` + `clipHwnd` | region pasuje do prostokąta ±2 px | `ClipCursor` = prostokąt zwężony o `d` (UM760 200%: około 13 px), `Current` = prostokąt okna, każdy piksel obwodu clipu w regionie |
| Rząd wariantów otwarty, region już urósł | wyższe okno | to samo `d`, clip idzie za oknem (ponowne `ClipCursor`) |
| Region spóźniony (okno urosło, region jeszcze nie: jeden bok różni się o > 2 px) | chwila | `d = 0`, clip = prostokąt okna, klik w części bez regionu połknięty (8.18); następny pomiar po `SetWindowRgn` zwęża clip |
| Okno bez regionu | `SetWindowRgn(null)` | `d = 0`, klik w rogu przechodzi do okna (8.18) |
| Region w innej skali (oba boki różne) | DW-11 | `d = 0`, reguła prostokąta, każdy klawisz klikalny (ryzyko przyjęte w DW-11) |
| Zmiana wcięcia przy tym samym prostokącie | region zmieniony | clip założony ponownie |
| Clip zdjęty przez inny proces, klik w rogu prostokąta poza regionem | 4.5/8.18 | połknięty ze zwolnieniem |
| Kursor stoi w paśmie `d` w chwili otwarcia | otwarcie OSK | `ClipCursor` wciąga go do clipu (jak dotąd do prostokąta). Przesunięcie o najwyżej `d` to skutek clipu, a nie nowa reguła położenia |
| Pomiar regionu rzuca albo GDI zawodzi | — | `d = 0`, bez wyjątku do hooka |

</intent-contract>

## Code Map

- `src/MediaStation.App/Platform/Input/ClipCornerInset.cs` (nowy, bez Win32) -- `internal static int Of(int width, int height, Func<int,int,bool> inRegion)`. Szuka najmniejszego `d` w `0..min(w,h)/4`, przy którym punkty okna `(d,d)`, `(w-1-d,d)`, `(d,h-1-d)` i `(w-1-d,h-1-d)` leżą w regionie. Gdy takiego `d` nie ma, zwraca `0`. Link do `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` obok `ClipCursorGate.cs` (l. 36).
- `src/MediaStation.App/Platform/Input/ClipCursorGate.cs`:
  - `ClipWindowState` (l. 24) dostaje opcjonalne `int CornerInset = 0` i właściwość `ClipRectangle`: prostokąt zwężony o `CornerInset`. Przy wcięciu `<= 0` albo pustym wyniku to `Rectangle`.
  - `Apply` (l. 219-270): nowe pole `_appliedClip`. Warunek `Unchanged` porównuje też `_appliedClip == state.ClipRectangle`. `_apply(state.ClipRectangle)`; `_expectedSystemClip = _readSystemClip() ?? clip`.
  - `Current`, `_oskRectangle` i `_deferredGate` dalej dostają `state.Rectangle`.
  - `Release`, `ForceRelease`, `FailApply` czyszczą `_appliedClip`.
  - Doc klasy, `Current` i `ClipWindowState` opisują zwężenie.
- `src/MediaStation.App/Platform/Input/PointerInput.cs`:
  - `MeasureClipWindow` (l. 292-307) dodaje `CornerInset` z nowej `internal static int CornerInsetOf(HWND window, in RECT rect)`, wołanej w tym samym `PerMonitorDpiScope`.
  - `CornerInsetOf` robi to samo co `HitClipWindow` (l. 317-371): kopia regionu (`CreateRectRgn`, `GetWindowRgn`, `RegionBox`, `DeleteObject` w `finally`) i `PtInRegion` w `ClipCornerInset.Of`.
  - Ramka regionu musi pasować do prostokąta na **obu** bokach (`RegionSpanTolerancePx`). Każdy inny przypadek, także wyjątek, daje `0`.
  - Bez cache. Gdy pomiar zadania 5 wyjdzie powyżej 200 µs na wywołanie, cache po (w, h, ramka regionu), zapisany w Implementation Notes.
  - `HitClipWindow` bez zmian.
- `src/MediaStation.App/Platform/Window/OskWindowChrome.cs`, `Shell/OskWindow.xaml.cs` -- tylko do odczytu: region z `CreateRoundRectRgn(0,0,w+1,h+1,2r,2r)` (l. 82), `RoundCorners` przy każdym `Reposition` (l. 118, 207-220).
- `src/MediaStation.Core/Input/InputPolicy.cs` `OnPointer` (l. 368-402), `PointerLanding` -- tylko do odczytu. Bramka kliku dostaje `ClickClip`, czyli prostokąt okna (`InputHub.cs:401`), a punkt lądowania jest przycinany do clipu systemu, który leży w oknie.
- Testy:
  - `tests/MediaStation.Core.Tests/ClipCornerInsetTests.cs` (nowy): predykat zaokrąglonego prostokąta r = 44 daje `d = 13`; prostokąt bez zaokrąglenia daje `0`; region bez rogów w zasięgu daje `0`; okno 1×1 daje `0`.
  - `tests/MediaStation.Core.Tests/ClipCursorGateTests.cs` (wzór rigu w pliku, 73 testy bez zmian), nowe przypadki:
    - `apply` dostaje zwężony prostokąt, a `Current` i `ClickGate` to prostokąt okna;
    - zmiana samego wcięcia zakłada clip ponownie;
    - wcięcie, które opróżnia prostokąt, daje prostokąt okna;
    - `SystemClipUnchanged` liczony wobec zwężonego;
    - odsunięcie i przywrócenie liczą prostokąt okna.
  - `tests/MediaStation.App.Tests/OskWindowCornerHoverTests.cs` (nowy, `[Collection("ForegroundHarness")]`, wzór `OskWindowCornerClickTests.cs:146-163`):
    - Okno: `CreateHandle`, `Reposition()` na ekran główny, `Show`, `SetWindowPos(HWND_TOPMOST, SWP_NOMOVE|SWP_NOSIZE|SWP_NOACTIVATE|SWP_SHOWWINDOW)`.
    - `PointerInput` z **domyślnym** `measure`, `apply` zapisującym prostokąt (bez prawdziwego `ClipCursor`), `readSystemClip` zwracającym zapisany i `isManaged: () => true`; potem `SyncClip()`.
    - Warunek wstępny: `GetAncestor(WindowFromPoint(środek), GA_ROOT)` to okno, inaczej FAIL „okno zasłonięte”.
    - Dla każdego piksela obwodu zapisanego clipu (`[L, R-1] × [T, B-1]`) korzeń `WindowFromPoint` to okno OSK. Ta sama teoria przy otwartym rzędzie wariantów (wzór l. 215-233).
    - Region bez ekranu przez `CornerInsetOf`: prawdziwy region daje `1 ≤ d ≤ promień px`, `SetWindowRgn(null)` daje `0`, region w pół skali daje `0`, region o 50 px niższy daje `0`.
    - 1000 pomiarów bez wycieku GDI (< 30 obiektów, wzór l. 333-354) i średni czas pomiaru zapisany w Implementation Notes.
  - Brakujące symbole idą do `tests/MediaStation.App.Tests/NativeMethods.txt`.
  - Bez zmian i zielone: `OskWindowCornerClickTests` (8.18, 8.20), `PointerInputTests`, `PointerLandingTests`, `PointerPolicyTests`, testy odsunięcia (8.15) i przytrzymania (8.16).
- `tools/check-osk-netflix.ps1`:
  - Opis kroków (l. 27-38, 76-85).
  - **4.1** (l. 948-955): zamiast `clipSame` sprawdzamy, że clip leży w oknie z jednym wcięciem na czterech bokach i `1 ≤ d ≤ ceil(22 × panel.width / 1696)`, a cztery narożne piksele clipu mają korzeń `WindowFromPoint` = okno OSK. Wzór `WindowFromPoint` i `GetAncestor` w l. 537-545. Rekord `cursor-clip` dostaje `inset` i `cornersOnKeyboard`.
  - **4.2** (`Measure-EdgeLanding`), **4.5** (`clipRestored`) i **4.6** (`Move-CursorIntoCorner`) dostają prostokąt clipu z 4.1 zamiast `$rect`.
  - **4.6**: rekordy `cursor-corner-*` dostają `onKeyboard` z `WindowFromPoint` kursora i `pageMoves`. Licznik `mousemove` strony (rejestrator 8.15, l. 659-662), wzięty po 4.5, nie rośnie od pierwszego pchnięcia do końca czterech rogów. Asercje kliku bez zmian.
  - **7**, runda `back`, przed `Find-CardPointUnder` (l. 1658):
    - kursor wpychany w każdy z czterech rogów clipu (`GetClipCursor`), potem 3 s postoju;
    - rejestrator `mousemove` jest instalowany na nowo w tym dokumencie;
    - asercje: licznik bez zmian, `previewOpen` false (`Get-CssPointFacts`), korzeń `WindowFromPoint` to okno OSK;
    - rekord `results-corner-<name>` z `cardUnderCorner`: czy pod narożnym pikselem prostokąta okna leży karta (kalibracja kroku 7);
    - gdy pod żadnym rogiem nie ma karty, `Note` i rekord `previewBranchLive false`. Licznik ruchu dalej rozstrzyga.
  - Zmiany przechodzą parser AST w `powershell` i `pwsh`.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`:
  - AD-8 „Ważny prostokąt” (l. 351) i „Narożniki” (l. 356): zdanie o zwężonym clipie, wcięciu z regionu, przypadkach wcięcia `0` i o tym, że reguła kliku zostaje siatką;
  - znacznik `[ticket 8.22, 2026-11-15 (auto)]`;
  - wpis `event` w `.memlog.md` obok.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`:
  - `Update` w DW-288 (l. 2900): mechanizm i punkt odbioru na UM760 (kursor w czterech rogach nad miniaturkami, bez podglądu), `status: open` do odbioru;
  - `Update` w DW-11: przy innej skali wcięcie wynosi `0`, a hover w rogach wraca (ryzyko przyjęte).
  - Nowe DW tylko z przeglądu, od DW-294.

## Tasks & Acceptance

**Execution:**
- [x] `OskWindowCornerHoverTests.cs` (sama teoria obwodu i warunek wstępny) -- najpierw na stanie bez zmiany. Zapisać FAIL z punktem i `git diff --stat 7c4f632 HEAD -- src/MediaStation.App/Platform/Input src/MediaStation.App/Shell src/MediaStation.App/Platform/Window`; dziś puste dla `PointerInput.cs`, `ClipCursorGate.cs`, `Shell`, `Window`. Dowód, że test pada na `7c4f632` -- AC1
- [x] `ClipCornerInset.cs`, `ClipCornerInsetTests.cs`, link w csproj -- AC4
- [x] `ClipCursorGate.cs`, nowe przypadki `ClipCursorGateTests.cs` -- AC3, AC4
- [x] `PointerInput.cs` (`CornerInsetOf`, `MeasureClipWindow`), reszta `OskWindowCornerHoverTests.cs` -- teoria z zadania 1 przechodzi. Mutacja: `CornerInset = 0` w `MeasureClipWindow` daje FAIL i wraca -- AC1, AC4
- [x] `tests/MediaStation.App.Tests/OskWindowCornerHoverTests.cs` (test 1000 pomiarów `CornerInsetOf`) -- średni czas jednego wywołania zapisać w Implementation Notes tego planu. Powyżej 200 µs: cache w `PointerInput.cs` według Code Map -- AC4
- [x] `check-osk-netflix.ps1` według Code Map -- AC2, AC3
- [x] `architecture-mediastation.md`, `.memlog.md`, `deferred-work.md` -- AC6
- [x] `MediaStation.slnx`, `tools/check-osk-netflix.ps1` -- uruchomić polecenia z `## Verification` (bez etapu E2E), a wyniki zapisać w Implementation Notes tego planu -- AC5

**Acceptance Criteria:**
- AC1: Given prawdziwe okno OSK na ekranie i `PointerInput` z prawdziwym pomiarem, when clip jest liczony w `osk`, then dla każdego piksela obwodu prostokąta podanego do `ClipCursor`, także przy otwartym rzędzie wariantów, `WindowFromPoint` zwraca okno OSK. Ten sam test pada na stanie z `7c4f632` (róg prostokąta okna).
- AC2: Given E2E i `check-osk-netflix.ps1`, when kursor jest wpychany w cztery rogi clipu (krok 4.6 i krok 7 nad wynikami), then:
  - `GetClipCursor` leży w oknie z jednym wcięciem `1..ceil(r)`;
  - korzeń `WindowFromPoint` kursora w każdym rogu to okno OSK;
  - strona nie dostaje `mousemove`;
  - po 3 s nad wynikami `previewOpen` jest false;
  - rekord mówi, czy pod rogiem okna leżała karta.
- AC3: Given te same rogi, when klik, then nie dociera do strony (`pageClicks 0`), klawiatura otwarta, fokus i tekst pola bez zmian, panel nic nie stosuje. Testy 8.18 (`OskWindowCornerClickTests`: klik w rogu poza regionem i przy zdjętym clipie połknięty, klik na klawiszu przechodzi) są zielone bez zmian asercji. `Current` i `ClickGate` to prostokąt okna.
- AC4: Given brak regionu, region w innej skali, region spóźniony, wcięcie opróżniające prostokąt albo błąd GDI, when liczony jest clip, then `d = 0` i clip to prostokąt okna. 1000 pomiarów nie zostawia obiektów GDI. Koszt pomiaru jest zapisany.
- AC5: Given `dotnet build MediaStation.slnx -c Release` i `dotnet test MediaStation.slnx`, when biegną, then oba kończą się kodem 0, bez nowych ostrzeżeń, a testy 8.15, 8.16, 8.18 i 8.20 przechodzą bez zmian asercji. `git diff --stat 048c09e -- web/` jest puste.
- AC6: Given AD-8, `.memlog.md`, DW-288 i DW-11, when się je czyta, then:
  - „Ważny prostokąt” i „Narożniki” opisują zwężony clip i przypadki `d = 0` ze znacznikiem `[ticket 8.22, 2026-11-15 (auto)]`;
  - `.memlog.md` ma wpis `event`;
  - DW-288 i DW-11 mają `Update`.

## Implementation Notes

Etap Dev 8.22 (2026-11-15, sesja Dev 8.22). Maszyna: UM760 (płyta F7BSI, model EliteMini Series, host MediaStation; z komendy AGENTS.md). HEAD przy starcie `048c09e`.

**Zrobione (wszystkie zadania poza etapem E2E):**
- `src/MediaStation.App/Platform/Input/ClipCornerInset.cs` (nowy, bez Win32): `Of(width, height, inRegion)` szuka najmniejszego `d` w `0..min(w,h)/4`; `0`, gdy go nie ma albo okno jest puste. Link w `MediaStation.Core.Tests.csproj` i `MediaStation.App.Tests.csproj`.
- `ClipCursorGate.cs`: `ClipWindowState` ma `CornerInset = 0` i `ClipRectangle` (okno zwężone o wcięcie; przy `<= 0` albo pustym wyniku samo okno); `Apply` podaje `ClipRectangle` do `_apply`, a warunek `Unchanged` porównuje też `_appliedClip`; `Current`, `_oskRectangle`, `_deferredGate` i `ClickGate` zostają prostokątem okna. `_appliedClip` czyszczą `Release`, `ForceRelease`, `FailApply`.
- `PointerInput.cs`: `internal static int CornerInsetOf(HWND, in RECT)` (kopia regionu, `RGN_ERROR` i `NULLREGION` dają `0`, ramka regionu na obu bokach w granicy `RegionSpanTolerancePx`, `ClipCornerInset.Of` z `PtInRegion`, `DeleteObject` w `finally`, każdy wyjątek daje `0`); `MeasureClipWindow` woła ją tylko dla okna widocznego i nie zminimalizowanego, w tym samym `PerMonitorDpiScope`. `HitClipWindow` bez zmian.
- Testy: `ClipCornerInsetTests` (7 przypadków), 12 nowych przypadków w `ClipCursorGateTests` (po przeglądzie 16) (zwężony prostokąt do `apply`, `Current` i `ClickGate` bez zmian, zmiana samego wcięcia, wcięcie 0/ujemne/opróżniające, system podmienił clip, ruch okna, zwolnienie, odsunięcie i przywrócenie z kursorem w paśmie, `ClickGate` przy odroczeniu), `OskWindowCornerHoverTests` (8 testów na prawdziwym oknie: obwód clipu, rząd wariantów, `Applied` kontra `Clip` i `ClickClip`, wcięcie prawdziwego regionu, brak regionu, błąd GDI, region w pół skali, region o 50 px niższy i jego wzrost, 1000 pomiarów). `NativeMethods.txt` testów App: `WindowFromPoint`.
- `tools/check-osk-netflix.ps1`: opis kroków; 4.1 (`cursor-clip`: `inset`, `insets`, `maxInset`, `insetOk`, `cornersOnKeyboard`), 4.2, 4.5 (`clipRestored`) i 4.6 wobec prostokąta clipu; 4.6 dostaje `onKeyboard` i `pageMoves` (rejestrator `mousemove` po 4.5); krok 7, runda `back`, przed `Find-CardPointUnder`: cztery rogi clipu po 3 s (`results-corner-<name>`: `onKeyboard`, `pageMoves`, `previewOpen`, `cardUnderCorner`, `windowCorner`) i `results-corner-preview-branch` z `previewBranchLive`. Nowy `Get-RootWindowAt`. Parser AST: 0 błędów w `powershell` i `pwsh`.
- AD-8 („Ważny prostokąt”, „Narożniki”, nowy punkt „Zwężony clip”) ze znacznikiem `[ticket 8.22, 2026-11-15 (auto)]`, wpis `event` w `.memlog.md`, `Update` w DW-288 (status `open` do odbioru) i DW-11. Bez nowego DW.

**Decyzje budowy (2026-11-15 (auto)):**
1. `CornerInsetOf` nie wchodzi sama w `PerMonitorDpiScope`: robi to `MeasureClipWindow`, a GDI regionu nie zależy od DPI wątku. Test woła ją wprost na prawdziwym oknie.
2. Cache nie jest potrzebny (zadanie 5): koszt pomiaru jest poniżej progu 200 µs.
3. Wcięcie liczone tylko dla okna widocznego i nie zminimalizowanego: okno ukryte i tak nie ma clipu (`IsValid`).

**Dowody (UM760):**
- Zadanie 1, FAIL przed zmianą (`OskWindowCornerHoverTests.Every_pixel_of_the_clip_border_is_over_the_keyboard_window`, okno przy 200% `224,1388-3616,2052`, clip = prostokąt okna): „336 pixels of the clip ... are not over the keyboard window, first: (224,1388) (224,2051) (225,1388) (225,2051)”. Wariant z rzędem wariantów: okno `224,1216-3616,2052`, 336 pikseli, pierwszy `(224,1216)`. `git diff --stat 7c4f632 HEAD -- src/MediaStation.App/Platform/Input src/MediaStation.App/Shell src/MediaStation.App/Platform/Window` dotyczy tylko `InputHub.cs` i `RawInputReader.cs`; `PointerInput.cs`, `ClipCursorGate.cs`, `Shell` i `Platform/Window` bez zmian od `7c4f632`, więc FAIL na `048c09e` jest FAIL na `7c4f632`.
- Zadanie 4, mutacja: w `MeasureClipWindow` wcięcie podstawione na `0` daje FAIL 5 z 7 ówczesnych testów okna (obwód clipu x2, `Applied` kontra `Clip`, region spóźniony, ...); po przywróceniu kodu zielone. Rzeczywiste wcięcie na UM760 przy 200%: `d` = 13 px (zgodnie z modelem okręgu o promieniu 44).
- Zadanie 5, koszt: średnio 8,3 µs na wywołanie `CornerInsetOf` (1000 wywołań, bez wzrostu obiektów GDI, próg testu < 30 obiektów), bez cache.
- `dotnet build MediaStation.slnx -c Release`: kod 0, 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx`: kod 0, 3883 testy, 0 niepowodzeń (Core.Tests i App.Tests); `OskWindowCornerClickTests` (8.18, 8.20), `PointerInputTests`, `PointerLandingTests` i testy 8.15, 8.16 przechodzą bez zmian asercji. Po dodaniu testu błędu GDI: `OskWindowCornerHoverTests` + `OskWindowCornerClickTests` 16 z 16.
- `tools/check-run-entries.ps1` i `tools/check-checks-module.ps1`: kod 0 w `powershell` i w `pwsh`.
- `git diff --stat 048c09e -- web/`: puste.
- Etap E2E (`check-osk-netflix.ps1`, `check-netflix-dpad.ps1`, żywa ścieżka R4-F2, R4-F3) nie biegnie w tym etapie, tylko w `fp-e2e`.

**Audyt macierzy (każdy wiersz ma test, który biegł i przeszedł):**
- Okno z regionem: `The_clip_is_the_window_rectangle_drawn_in_by_one_inset_...` (App), `The_clip_is_the_window_rectangle_drawn_in_by_the_corner_inset_...` (Core), obwód clipu.
- Rząd wariantów: `With_the_variants_row_open_every_pixel_of_the_clip_border_...`.
- Region spóźniony: `A_region_that_has_not_grown_with_the_window_has_no_inset_until_it_does`.
- Okno bez regionu: `The_inset_of_the_real_region_is_between_one_pixel_and_the_radius_and_a_window_without_a_region_has_none`.
- Inna skala: `A_region_at_half_scale_has_no_inset_...`.
- Zmiana wcięcia przy tym samym prostokącie: `A_change_of_the_inset_alone_applies_the_clip_again`.
- Clip zdjęty przez inny proces, klik w rogu: `OskWindowCornerClickTests` (8.18) bez zmian i `A_narrowed_clip_that_another_process_replaced_is_applied_again`.
- Kursor w paśmie `d` przy otwarciu: `The_park_and_the_restore_judge_the_cursor_against_the_window_rectangle_...`.
- Błąd pomiaru: `A_measurement_that_fails_in_GDI_has_no_inset_and_does_not_throw` oraz `ClipCornerInsetTests` (puste okno, brak rozwiązania).

**Gałęzie, których na żywo nie ma (do zapisania w E2E):** wcięcie `0` (brak regionu, inna skala, region spóźniony) pokrywa AC4 w `dotnet test`; ruch pilota `source=remote`; podgląd przy rogu bez karty (`previewBranchLive false`).

### Próba 2 (Dev 8.22 #2, 2026-11-15): poprawka kontroli po E2E próba 1

Maszyna: UM760 (z komendy AGENTS.md w sesji Plan 8.22; ta sama maszyna). HEAD przy starcie `32d8ffc`. Naprawa wady kontroli z `## E2E checks` / Attempt 1 (krok 6c, DW-243). Kod aplikacji bez zmian.

- `tools/MediaStation.Checks.psm1`: nowe `Get-MaxClipInset` (promień panelu 22 z 1696 szerokości, w górę) i `Test-ClipInsetOfWindow` (clip leży w oknie z jednym równym wcięciem `-MinInset..-MaxInset`; `-MinInset 0` domyślnie bierze też sam prostokąt okna, `1` wymaga clipu wciągniętego). Reguła ta sama co w aplikacji: prostokąt okna zwężony o wcięcie.
- `tools/check-osk-netflix.ps1`: krok 6c pytał `GetClipCursor` o równość z pełnym prostokątem okna (`$foreignRect`) w dwóch miejscach: „clip nadal na oknie przy obcym oknie na wierzchu” (`$clipHeld`, `0..promień`) i „clip wrócił” (`$clipReturned`, `1..promień`, bo wrócić ma clip wciągnięty, nie ten sprzed 8.22). Oba idą teraz przez `Test-ClipInsetOfWindow`; rekordy `foreign-window-clip` i `foreign-window-clip-back` mają `inset`, `insets`, `maxInset`. Krok 4.1 używa tej samej funkcji z `-MinInset 1` (jedno źródło reguły).
- Przegląd innych porównań clipu z oknem w `tools/check-*` i `tools/*`: w `check-osk-netflix.ps1` 4.5 (`clipRestored`, l. ~1059) i 4.6 porównują z clipem zmierzonym w 4.1 (`$clipRect`), nie z oknem; l. ~1050 sprawdza zdjęcie clipu, krok 7 (`$cornerClip`) czyta clip do rogów. Żaden inny skrypt `check-*` nie woła `GetClipCursor`; `tools/osk-overlay-probe/run.mjs` to sonda spoza `check-*` (poza zakresem). `check-netflix-dpad.ps1` nietknięty (could-not-run to stan konta).
- Autotesty `tools/check-run-entries.ps1`: 10 nowych przypadków `clip-*` (wcięcie 13, 0, maksymalne, o jeden za duże, nierówne, tylko prawy bok, cały ekran przy obcym oknie, szerszy niż okno, `-MinInset 1` dla okna i dla wcięcia 13) i 3 `clip-max-inset-*`; `tools/check-checks-module.ps1`: obie funkcje na liście `$moved` (jedno źródło w module).
- Decyzja (2026-11-15 (auto)): przegląd próby 2 obejmuje tylko różnicę tej próby (`git diff HEAD -- tools`); kod z próby 1 przeszedł pełny przegląd i jego wiersze zostają w logu.

**Weryfikacja próby 2 (UM760):** `tools/check-run-entries.ps1` i `tools/check-checks-module.ps1` kod 0 w `powershell` i w `pwsh`; parser AST `check-osk-netflix.ps1` 0 błędów w obu; `git diff --stat 048c09e -- web/` puste. `dotnet build` i `dotnet test` nie biegły ponownie: zmiany tylko w `tools/`, kod aplikacji i testów jak w `2f32878`. E2E (`check-osk-netflix.ps1`, `check-netflix-dpad.ps1`) powtarza `fp-e2e` na końcowym HEAD, bo zmieniły się `tools/check-*`.

## Plan Change Log

## Review Triage Log

### 2026-11-15 — Review pass
- verdicts: 27 findings — high 0, medium 1, low 16, false 10, maybe-false 0
- findings:
  - `[false]` `[reject]` Blind: koszt pomiaru bez górnej granicy na ścieżce bez wcięcia (do 4 x (min/4 + 1) wywołań `PtInRegion`) — ścieżka sukcesu (d = 13, 56 wywołań) kosztuje 8,3 µs, czyli około 0,15 µs na wywołanie; ścieżka najgorsza to około 670 wywołań, czyli około 100 µs, poniżej progu 200 µs z planu i daleko poniżej `LowLevelHooksTimeout`.
  - `[low]` `[reject]` Blind: przełączanie wcięcia 0 ↔ d przy spóźnionym regionie wywołuje `ClipCursor` w hooku — takie przejście zdarza się tylko w chwili wzrostu okna (rząd wariantów), `ClipCursor` jest tani i był już wołany przy każdej zmianie prostokąta; skutek to wciągnięcie kursora o najwyżej `d` px; debounce dodałby stan do bramki.
  - `[low]` `[patch]` Blind: żywa kontrola traci pomiar połykania kliku w rogu prostokąta poza regionem, a komentarz 4.6 twierdzi, że 4.5 go pokrywa — 4.5 mierzy klik poza prostokątem, a róg poza regionem pokrywają `OskWindowCornerClickTests` na prawdziwym oknie (na żywo pierwsze zdarzenie zakłada clip i wciąga kursor, zanim klik by wylądował); poprawiony komentarz w `check-osk-netflix.ps1`.
  - `[false]` `[reject]` Blind: klik w 4.6 zakłada brak klawisza pod rogiem clipu — róg clipu leży najwyżej o promień (13 px = 6,5 DIP) od rogu okna, a margines panelu ma 36 DIP bez klawiszy; asercje `oskPointerApplied` wykryłyby przeciwne.
  - `[false]` `[reject]` Blind: `previewOpen` czytany w innym punkcie niż karta pod rogiem okna — `Get-CssPointFacts.previewOpen` to `document.querySelector` bez punktu, jest globalne dla strony; `cardUnderCorner` mierzone osobno w narożu okna.
  - `[false]` `[reject]` Blind: blok rogów w kroku 7 po cichu pomijany bez `$calibration` — ten sam krok kończy się `Problem` „no calibration” w `cursor-after` (i w `Get-ClientCalibration`), więc brak dowodu nie przechodzi na zielono.
  - `[low]` `[reject]` Blind: rogi sprawdzane przed kontrolą dodatnią `preview-control` — kontrola biegnie w tej samej rundzie i tym samym przebiegu, a ślepy detektor wywala przebieg; licznik `mousemove` rozstrzyga niezależnie od detektora.
  - `[low]` `[reject]` Blind: jeden zbłąkany `mousemove` daje do czterech `Problem` z błędnym rogiem — kosmetyka opisu błędu, jedna linia wyniku; poprawka to osobne bazy na róg, więcej niż bezpośrednia korekta.
  - `[low]` `[patch]` Blind: `CornerInsetOf` nie mówi o warunku DPI — dopisane w komentarzu: prostokąt w pikselach fizycznych, region we współrzędnych okna (porównywany tylko rozmiar).
  - `[low]` `[reject]` Blind: testy zależą od pulpitu i stałych 22/1696 oraz próg GDI < 30 — ten sam wzór co testy 8.18, stała jest w planie i w kontroli, a pulpit interaktywny wymagają już istniejące testy okna.
  - `[low]` `[patch]` Blind: luki brzegowe `ClipRectangle` (zapadnięcie jednego boku) i gałąź okna niewidocznego w `MeasureClipWindow` — dodana teoria `The_narrowed_rectangle_follows_the_inset_only_while_both_sides_keep_a_positive_size` (3 przypadki); gałąź okna niewidocznego to jedno `visible && !minimized`, bez własnego testu.
  - `[false]` `[reject]` Blind: odwołania DW-287 i DW-273 oraz AD-9 w tekście AD — DW-287 i DW-273 istnieją w `deferred-work.md`; region i promień to tokeny DESIGN (AD-9 opisuje okno), zdanie jest zgodne z planem.
  - `[low]` `[reject]` Edge: `CornerInsetOf` daje 0, gdy którykolwiek bok ramki regionu odbiega, a `HitClipWindow` tylko gdy oba — to zapis planu (macierz „Region spóźniony”, granice „Zawsze”): wcięcie liczone na spóźnionym regionie byłoby błędne, a chwilowy clip równy prostokątowi ma siatkę z 8.18; następny pomiar po `SetWindowRgn` zwęża clip (test `A_region_that_has_not_grown_with_the_window_has_no_inset_until_it_does`).
  - `[low]` `[reject]` Edge: próg GDI < 30 przy 1000 pomiarach przepuści wyciek jednego regionu na 40 wywołań — wartość i wzór z planu (zadanie 5 i testu 8.18); wyciek na każde wywołanie (jedyny realny w tej ścieżce `finally`) przekroczyłby 1000.
  - `[false]` `[reject]` Edge: pętla do 4 x (min/4 + 1) wywołań bez cache w hooku — jak wyżej, około 100 µs w najgorszym przypadku, cache zapisany w planie jako warunkowy po pomiarze (8,3 µs, bez cache).
  - `[low]` `[reject]` Edge: brak sprawdzenia, że `$cornerClip` leży w oknie przed pchnięciem rogów w kroku 7 — brak clipu daje czerwony przebieg z mylącym opisem, a 4.1 i 4.2 w tym samym przebiegu raportują prawdziwą przyczynę; guard to nowa gałąź.
  - `[medium]` `[patch]` VerGap: żaden test nie ma nieczytelnego `GetClipCursor` zaraz po zwężonym `ClipCursor`, więc zmiana `?? rectangle` na `?? clip` nie jest pilnowana (przy błędzie zwolnienie uznałoby clip za cudzy i mysz zostałaby uwięziona) — dodany test `A_system_clip_that_cannot_be_read_right_after_a_narrowed_clip_still_lets_the_release_free_the_cursor` (`SystemClipUnreadableOnce` w `Rig`); mutacja `?? rectangle` daje FAIL, po zwrocie zielony.
  - `[low]` `[patch]` VerGap (inne): nieaktualny komentarz „clip to cały prostokąt okna” w `OskWindowCornerClickTests` — komentarz klasy poprawiony (bez zmiany asercji).
  - `[low]` `[reject]` VerGap (inne): brak automatycznego testu lądowania kliku wobec prawdziwego zwężonego clipu — lądowanie to `PointerLanding.Clamp` wobec prostokąta z `GetClipCursor` (testy bez zmian, wartość prostokąta jest dowolna), a prawdziwy clip mierzy żywy krok 4.6.
  - `[low]` `[patch]` VerGap (inne): nietestowana gałąź zapadnięcia wysokości w `ClipRectangle` — pokryta nową teorią (przypadki 200x40 i 40x200 z wcięciem 20).
  - `[false]` `[reject]` Intent: AC1 mówi o rogach „prostokąta clipu”, a clip się zmienia — AC1 dopuszcza gałąź „punkt jest nieosiągalny”, a rogi nowego clipu mają okno OSK pod sobą (test obwodu, 4.1).
  - `[low]` `[patch]` Intent: na żywo nie ćwiczy się już kliku w rogu prostokąta poza regionem — to samo co wiersz 3 (komentarz poprawiony; test jednostkowy na prawdziwym oknie).
  - `[low]` `[reject]` Intent: w stanach z wcięciem 0 (brak regionu, inna skala, region spóźniony, błąd GDI, brak rozwiązania) wada nadal istnieje — to wiersze macierzy planu i `Update` DW-11; siatką jest reguła 8.18.
  - `[low]` `[reject]` Intent: clip zdjęty przez inny proces nie chroni przed najechaniem — wiersz macierzy „Clip zdjęty przez inny proces”: klik połknięty (8.18), ruch poza zakresem wpisu, jak przed zmianą.
  - `[false]` `[reject]` Intent: kursor w paśmie `d` przy otwarciu jest wciągany do clipu, co dotyka granicy „położenie kursora przy otwarciu” — to skutek clipu (najwyżej 13 px), nie nowa reguła; wiersz macierzy i decyzja 4 planu, DW-287 nierozstrzygnięte.
  - `[false]` `[reject]` Intent: zwężony pas nieosiągalny dla kursora — pas to margines panelu o szerokości najwyżej promienia, 36 DIP marginesu bez klawiszy; plan decyzja 1.
  - `[false]` `[reject]` Intent: przyczyna zapisana jako ustalona, choć wpis mówi „nie rozstrzygnięty” — test obwodu pokazuje 336 pikseli clipu bez okna pod nimi na stanie sprzed zmiany, a odbiór B23 na UM760 zostaje otwarty w DW-288.

### 2026-11-15 — Review pass (próba 2, różnica `tools/` po E2E próba 1)
- verdicts: 16 findings — high 0, medium 0, low 14, false 2, maybe-false 0
- findings:
  - `[low]` `[patch]` Blind: krok 4.1 ma własną kopię arytmetyki wcięcia obok `Test-ClipInsetOfWindow` — 4.1 woła teraz funkcję z `-MinInset 1`, jedno źródło reguły.
  - `[low]` `[patch]` Blind: 4.1 wymaga wcięcia ≥ 1, a 6c przyjmuje 0..max bez uzasadnienia — dodany `-MinInset`; 6c „clip wrócił” używa `-MinInset 1` (komentarz w kodzie), „nadal na oknie” zostaje 0..max (clip sprzed 8.22 też trzyma mysz na oknie).
  - `[low]` `[patch]` Blind: rekordy 6c mają tylko `inset`, bez `insets` — dopisane `insets` w obu rekordach.
  - `[low]` `[patch]` Blind: luki w autotestach — dodany przypadek tylko prawego boku i dwa przypadki `-MinInset 1`; `$null`, ujemne `MaxInset` i puste prostokąty odrzucone (`Get-SystemClip` zawsze oddaje strukturę RECT, wywołanie z `$null` nie występuje).
  - `[low]` `[reject]` Blind: brak testu, że 6c woła `Test-ClipInsetOfWindow`, a nie starą równość — nowy test wymagałby parsowania AST skryptu na jedno wywołanie; ryzyko powrotu starej równości łapie żywy przebieg E2E (próba 1 pokazała dokładnie ten błąd).
  - `[low]` `[reject]` Blind: stare `$clipHeld` i `$clipReturned` mogły dawać fałszywy zielony/czerwony — dotyczy historii przebiegów sprzed 8.22, a tylko `$clipHeld` mogło przejść bez prawdy; od 8.22 obie mają pomiar, zapis w `## E2E checks` próba 1 wskazuje przyczynę.
  - `[low]` `[reject]` Blind: nazwa `Rc` i stałe 22/1696 w funkcji — `Rc` jest lokalne w skrypcie autotestów (inne `R` kolidowało z aliasem `r`), stałe to token DESIGN zapisany w planie i kontroli 4.1 od próby 1.
  - `[false]` `[reject]` Blind: `$foreignMaxInset` zestarzeje się przy zmianie panelu lub monitora — mierzone w tym samym kroku co `$foreignRect`, a panel w kroku 6c się nie zmienia.
  - `[false]` `[reject]` Edge: `$null` w `-Clip` lub `-Rect` przerwie 6c — `Get-SystemClip` i `Get-PanelPoints` zawsze oddają obiekt; przy błędzie `GetClipCursor` oddany RECT zer daje `onWindow` false i `Problem`, nie wyjątek.
  - `[low]` `[patch]` Edge: 0..max przepuszcza clip wrócony jako cały prostokąt okna — to samo co drugi wiersz Blind: `-MinInset 1` dla „clip wrócił”.
  - `[low]` `[reject]` Edge: zerowa szerokość panelu daje `MaxInset` 0 i mylący komunikat — okno bez rozmiaru wywala wcześniejsze kroki (`Get-PanelPoints`, `Assert-OskShown`) z własną przyczyną; guard to nowa gałąź.
  - `[low]` `[reject]` Edge: usunięta ścisła równość, wymagać wcięcia równego 4.1 — wcięcie zależy od pomiaru regionu przy rzędzie wariantów; ścisła równość wiązałaby 6c z pomiarem, który sprawdza 4.1 (`cornersOnKeyboard`, `insetOk`).
  - `[low]` `[patch]` Intent: tolerancja 0..max w 6c a AC „wcięcie 1..ceil(r)” — jak wiersz 2 Blind (`-MinInset 1` przy powrocie clipu).
  - `[low]` `[patch]` Intent: sweep po innych porównaniach clipu z oknem bez zapisanego powodu — zapis w Implementation Notes (próba 2): 4.5, 4.6, l. ~1050, krok 7 i sonda `osk-overlay-probe` poza `check-*`.
  - `[low]` `[reject]` Intent: oczekiwania intencji leżą na żywo, a różnica zmienia skrypty i autotesty na prostokątach — próba 2 jest naprawą wady kontroli; E2E powtarza `fp-e2e` na końcowym HEAD (wymóg briefu).
  - `[low]` `[reject]` Intent: `Get-MaxClipInset` to stały stosunek, nie region — 4.1 sprawdza `cornersOnKeyboard` na prawdziwym oknie, górna granica 22/1696 jest z AC2.

## Design Notes

**Maszyna:** UM760 (MEDIASTATION / F7BSI / EliteMini Series), sprawdzone komendą z AGENTS.md 2026-11-15 w sesji Plan 8.22. Gałąź `ticket/8.22-kursor-w-dolnych-rogach-okna-klawiatury-poza-zaokraglonym-region`, HEAD `048c09e` (8.21 scalone, `7e22d35`). Plan powstał z odczytu kodu, bez żywych przebiegów.

**Decyzje (2026-11-15 (auto), plan 8.22):**
1. **Zwężony clip.** Ticket wymienia „inny kształt clipu” wśród sposobów, które wybiera budowa. Reguła „Narożniki” nie jest odwrócona, bo klik poza regionem dalej jest połykany, więc nie trzeba Winstona. Zapis w AD-8 to „Zmiana AD w budowie”. Kształt okna się nie zmienia, więc nie trzeba Sally. Kursor nie dochodzi do zewnętrznych około 6,5 DIP marginesu panelu (36 DIP), gdzie nie ma klawiszy. Odrzucone:
   - prostokątny region, bo to DESIGN;
   - połykanie ruchu, bo odwraca AD-8;
   - okna nad rogami (AD-15);
   - wcięcie z promienia, bo 8.18 wybrało test regionu ze względu na skalę i chwilę rzędu wariantów.
2. **Prostokąt okna zostaje prostokątem klawiatury** dla bramki kliku, odsunięcia, przywrócenia i odroczenia. Dzięki temu reguły 8.15, 8.18 i 8.20 działają bez zmian, a zwężony jest tylko `ClipCursor`.
3. **Wcięcie liczone przy każdym pomiarze** (każde zdarzenie myszy), bo region zmienia się z rzędem wariantów bez zmiany źródła. Region spóźniony daje `d = 0` tylko na moment, a następny pomiar zwęża clip.
4. **Położenie kursora przy otwarciu:** `ClipCursor` wciąga kursor do clipu jak dotąd, teraz najwyżej `d` pikseli głębiej. To nie jest rozstrzygnięcie DW-287 (wpis 23). Gdy 23 zmieni reguły clipu, poprawia te same testy (Notes ticketu).
5. **Ryzyko podniesione do `high`:** pomiar GDI w każdym zdarzeniu `WH_MOUSE_LL` (wolny hook system zdejmuje po cichu) i stan clipu wspólny z 8.15, 8.18 i 8.20.
6. **`followup_review_recommended: false`** na etapie planu: ustawia go przegląd (step-04).

## Verification

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- expected: kod 0, bez nowych ostrzeżeń.
- `dotnet test MediaStation.slnx` -- expected: kod 0. W Implementation Notes zapisać FAIL z zadania 1, mutację z zadania 4 i koszt pomiaru. Gdy test pada przy scalaniu, zapisać nazwę testu i 3 powtórzenia.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1` i `tools/check-checks-module.ps1`, to samo przez `pwsh -NoProfile -File` -- expected: kod 0.
- Parser AST `tools/check-osk-netflix.ps1` w `powershell -NoProfile` i `pwsh -NoProfile` -- expected: 0 błędów.
- `git diff --stat 048c09e -- web/` -- expected: puste, inaczej `blocked`.
- E2E (fp-e2e stage):
  - `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, potem raz na próbę `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1`. Expected: kod 0, rekordy `cursor-clip` (`inset`, `cornersOnKeyboard`), `cursor-corner-*` (`onKeyboard`, `pageMoves 0`, `pageClicks 0`) i `results-corner-*` (`previewOpen false`, `cardUnderCorner`), zero `oskWindowActivated`. Pilot odłożony, mysz w spoczynku (A9, DW-268).
  - Raz na próbę `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1`. Expected: kod 0 (kroki 1-17). „Nie dotyczy” tylko z przyczyn spoza kodu. Krok 14 to znana niestabilność czasu: przy pojedynczym chybieniu blisko limitu jedno ponowienie. Krok 13 tylko jako DW-262 z nazwą.
  - Żywa ścieżka (R4-F2, R4-F3): kursor wpychany przez wstrzyknięty ruch względny, jak żyroskop, z prawdziwym hookiem, clipem i oknem.
  - Gałęzie, które na żywo nie występują, E2E zapisuje jawnie: wcięcie `0` (brak regionu, inna skala, region spóźniony; pokrywa je AC4 w `dotnet test`); ruch pilota `source=remote`; podgląd, gdy pod rogiem okna nie leży karta (`previewBranchLive false`).
  - `tools/check-netflix-pause.ps1` nie biegnie (DW-166, DW-230; bez zmian `web/`).
  - Bez operacji zasilania i ekranu. Port CDP 9224. Bez dodatkowych OK na koncie.

## Auto Run Result

Etap planowania (2026-11-15, sesja Plan 8.22): status `ready-for-dev` (halt after planning). Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), HEAD `048c09e7d06b5d06401b4d3ca5cf31f32ef98a71`. Kod `PointerInput.cs`, `ClipCursorGate.cs`, `Shell/` i `Platform/Window/` taki sam jak na `7c4f632`.

**Przyczyna (z kodu).** Clip to cały prostokąt okna (`MeasureClipWindow`, `ClipCursorGate.Apply`), a okno ma region `CreateRoundRectRgn` z promieniem `OskPanelRadius` (22 px sceny). W rogu prostokąta poza regionem ruch trafia do strony. 8.18 połyka tam tylko klik.

**Droga (decyzja 1, auto).** `ClipCursor` dostaje prostokąt okna zwężony o wcięcie narożnika `d`, mierzone na prawdziwym regionie: najmniejsze `d`, przy którym cztery narożne piksele leżą w regionie. Gdy regionu nie da się zmierzyć, `d = 0`. Prostokąt okna zostaje dla bramki kliku, odsunięcia i przywrócenia. Reguła „Narożniki” nie jest odwrócona, więc bez Winstona. Kształt okna bez zmian, więc bez Sally. Zapis w AD-8 jako „Zmiana AD w budowie”.

Ryzyko podniesione z `medium` do `high` (decyzja 5). Bez zmian `web/`, więc kontrola pauzy nie biegnie. `followup_review_recommended: false` (decyzja 6). Ten etap nie biegł na żywo i nie zmienił kodu.

### Wynik etapu Dev (2026-11-15, sesja Dev 8.22, `bmad-build-auto`, route full, review thorough)

**Zmiana.** `ClipCursor` dostaje prostokąt okna zwężony z każdej strony o wcięcie narożnika `d` (najmniejsze `d`, przy którym cztery narożne piksele zwężonego prostokąta leżą w prawdziwym regionie okna). Na UM760 przy 200% `d` = 13 px. `Current` i `ClickGate` zostają prostokątem okna; reguła „Narożniki” (8.18) jest siatką.

**Pliki:**
- `src/MediaStation.App/Platform/Input/ClipCornerInset.cs` (nowy): szukanie `d` bez Win32.
- `src/MediaStation.App/Platform/Input/ClipCursorGate.cs`: `ClipWindowState.CornerInset` i `ClipRectangle`, `_appliedClip`, `Apply` podaje zwężony prostokąt.
- `src/MediaStation.App/Platform/Input/PointerInput.cs`: `CornerInsetOf` (GDI na kopii regionu), `MeasureClipWindow` go woła.
- `tests/MediaStation.Core.Tests/ClipCornerInsetTests.cs` (nowy), `ClipCursorGateTests.cs` (16 nowych przypadków), `tests/MediaStation.App.Tests/OskWindowCornerHoverTests.cs` (nowy, 8 testów na prawdziwym oknie), `NativeMethods.txt`, oba `csproj` (link), komentarz w `OskWindowCornerClickTests.cs`.
- `tools/check-osk-netflix.ps1`: 4.1, 4.2, 4.5, 4.6 wobec clipu, nowe pomiary `onKeyboard` i `pageMoves`, cztery rogi nad wynikami w kroku 7 (`results-corner-*`).
- AD-8 („Ważny prostokąt”, „Narożniki”, „Zwężony clip”), `.memlog.md`, DW-288 i DW-11 (`Update`).

**Przegląd (4 soczewki, 27 ustaleń):** 5 łatek zastosowanych w 7 wierszach (1 `medium`: test nieczytelnego clipu systemu po zwężonym clipie, mutacja pada; 4 `low`: komentarz kontroli 4.6, dokumentacja warunku DPI `CornerInsetOf`, teoria zapadnięcia boków `ClipRectangle`, komentarz klasy testów 8.18), 0 odroczonych. Odrzucone: 20 wierszy z zapisanym powodem w `## Review Triage Log` (10 `false`, 10 `low`). Bez nowego DW.

**Zalecenie przeglądu uzupełniającego:** `followup_review_recommended: false`. Łatki: 1 `medium`, 0 `high`, więc próg (`high` albo co najmniej dwa `medium`) nie jest osiągnięty.

**Weryfikacja (UM760):** `dotnet build MediaStation.slnx -c Release` kod 0, 0 ostrzeżeń; `dotnet test MediaStation.slnx` kod 0, 3888 testów, 0 niepowodzeń (po łatkach); `tools/check-run-entries.ps1` i `tools/check-checks-module.ps1` kod 0 w `powershell` i `pwsh`; parser AST `check-osk-netflix.ps1` 0 błędów w obu; `git diff --stat 048c09e -- web/` puste; FAIL testu obwodu przed zmianą i mutacja `CornerInset = 0` zapisane w Implementation Notes; koszt pomiaru 8,3 µs. Etap E2E nie biegł (osobna sesja `fp-e2e`).

**Ryzyka resztkowe:**
- Prawdziwy `ClipCursor` z kursorem żyroskopu w czterech rogach nad miniaturkami Netflixa pozostaje do pomiaru w E2E (`check-osk-netflix.ps1` 4.1, 4.6, krok 7) i w odbiorze UM760 (B23); DW-288 zostaje `open`.
- Wcięcie `0` (brak regionu, inna skala w trakcie sesji, region spóźniony, błąd GDI) przywraca stary skutek (hover w rogach); siatką jest reguła 8.18, ryzyko przyjęte w DW-11.
- Kursor stojący w paśmie `d` w chwili otwarcia jest wciągany do clipu o najwyżej 13 px (nie rozstrzyga DW-287).
- Pomiar GDI w callbacku `WH_MOUSE_LL`: 8,3 µs w typowym przypadku, około 100 µs w najgorszym szacowanym; kontrola na żywo sprawdzi, że hook nie jest zdejmowany.

### Wynik próby 2 etapu Dev (2026-11-15, sesja Dev 8.22 #2, `bmad-build-auto`, route full, review thorough na różnicy próby)

**Zmiana.** Poprawka wady kontroli z E2E próba 1: krok 6c `check-osk-netflix.ps1` porównywał clip z pełnym prostokątem okna. Teraz pyta o clip wciągnięty o wcięcie (`Test-ClipInsetOfWindow`, `Get-MaxClipInset` w module), tak samo jak 4.1. Kod aplikacji bez zmian. Pliki: `tools/MediaStation.Checks.psm1`, `tools/check-osk-netflix.ps1`, `tools/check-run-entries.ps1`, `tools/check-checks-module.ps1`.

**Przegląd (4 soczewki, 16 ustaleń):** 7 łatek (wszystkie `low`) zastosowane, 0 odroczonych, 9 odrzuconych z zapisanym powodem w `## Review Triage Log` (7 `low`, 2 `false`). Soczewka luk w weryfikacji: bez ustaleń. Bez nowego DW.

**Zalecenie przeglądu uzupełniającego:** `followup_review_recommended: false` (łatki: 0 `high`, 0 `medium`).

**Weryfikacja (UM760):** `check-run-entries.ps1` i `check-checks-module.ps1` kod 0 w `powershell` i `pwsh`; parser AST `check-osk-netflix.ps1` 0 błędów w obu; `git diff --stat 048c09e -- web/` puste. Nie biegłem `dotnet build/test` (zmiany tylko w `tools/`). Etap E2E powtarza `fp-e2e` na końcowym HEAD.

**Ryzyka resztkowe:** krok 6c po poprawce nie biegł na żywo (do potwierdzenia w E2E próba 2); `check-netflix-dpad.ps1` could-not-run z próby 1 to stan konta Netflix, nietknięty.

## E2E checks

### Attempt 1

Maszyna: UM760 (MEDIASTATION / F7BSI, sprawdzone komendą z AGENTS.md). HEAD `2f32878d72e939a02a003cee7cf9c107731f5384`. Czas: 2026-11-15, 13:46-14:00. Przed startem: brak procesów MediaStation.exe i osieroconego Edge na profilu netflix (nic do zamknięcia). `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`: kod 0. Pilot odłożony, mysz w spoczynku.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Clip zwężony o wcięcie z regionu (AC1, AC2) | `tools/check-osk-netflix.ps1`, krok 4.1 | pass | `cursor-clip`: okno 224,1388-3616,2052, clip 237,1401-3603,2039, `inset` 13, `insets` 13x4, `maxInset` 44, `insetOk` true, `cornersOnKeyboard` true |
| Kursor w czterech rogach clipu, krok 4.6 (AC2, AC3) | j.w. | pass | `cursor-corner-*`: `reached` true, `onKeyboard` true, `pageMoves` 0, `pageClicks` 0, klawiatura otwarta, fokus pola bez zmian, `pointerEntries` 0; zrzut `osk-cursor-corners.png` |
| Rogi nad wynikami, krok 7 (AC2, R4-F2, R4-F3) | j.w. | pass | rundy `results-done` i `results-back`: cztery rogi, `page moves` 0, `preview open` False, `card under the window corner` True (gałąź podglądu wystąpiła na żywo: `previewBranchLive` true) |
| Cały przebieg `check-osk-netflix.ps1` | j.w. | **fail** | kod 1, `VERDICT FAIL (1 problems)`, dowody: `%LOCALAPPDATA%\MediaStation\logs\osk-netflix-evidence-20261115-134926` |
| `tools/check-netflix-dpad.ps1` (kroki 1-17) | j.w. | could-not-run | kod 2, `VERDICT not applicable: the profile gate is still showing after 8 clicks`; dowody: `netflix-dpad-evidence-20261115-135404` |

**Fail: krok 6c (obcy okno na wierzchu przy otwartej klawiaturze, AD-7).**
- Oczekiwane: po powrocie aplikacji clip wraca na okno klawiatury.
- Zaobserwowane: `PROBLEM: foreign: the cursor clip did not come back on the keyboard window when the app came back (DW-243)`. Rekord `foreign-window-clip-back`: `clip [237,1401,3603,2039]`, `confinedAgain false`. Przy obcym oknie `foreign-window-clip`: `clip [0,0,3840,2160]`, `stillConfined false` (to oczekiwane).
- Przyczyna (przypuszczenie): clip wrócił, ale jako zwężony prostokąt (wcięcie 13 px), a `check-osk-netflix.ps1` l. 1466 i 1483 porównuje `GetClipCursor` z pełnym prostokątem okna `$foreignRect` (224,1388,3616,2052). Zmiana 8.22 poprawiła 4.1, 4.2, 4.5 i 4.6, ale nie 6c. To wada kontroli, nie aplikacji; nie naprawiałem jej (E2E nie zmienia skryptów).
- Pozostałe asercje przebiegu (m.in. `oskWindowActivated` 0, `oskActionApplied` 0, w logu aplikacji tylko `appIconMissing` x1) bez problemów.

**Could-not-run: `check-netflix-dpad.ps1`.** Krok 2/back-deadline: bramka profilu Netflixa nadal widoczna po 8 kliknięciach OK (stan konta, nie zmiana kodu; osobno nieanalizowane). Kroki 1-17 nie dały kodu 0, więc wymóg „raz na próbę, kod 0” nie jest spełniony w próbie 1. Nie powtarzałem (jeden bieg na próbę).

**Gałęzie, których na żywo nie było:** wcięcie `0` (brak regionu, inna skala, region spóźniony; pokrywa AC4 w `dotnet test`); ruch pilota `source=remote`. Podgląd przy rogu z kartą pod spodem wystąpił (`card under the window corner True`), więc `previewBranchLive` true, a podgląd i tak się nie otworzył.

`followup_review_recommended`: bez zmian (false).

E2E verdict: fail

### Attempt 2

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series, z komendy AGENTS.md). HEAD `1f29364d920078ca7720fb87578688583bee53f9` (Dev #2, poprawka kroku 6c). Czas: 2026-11-15, 14:07-14:17 (zegar maszyny). Przed startem: brak MediaStation.exe; działające procesy Edge to Edge domyślnego profilu (`--no-startup-window`, rodzic 33376), nie `profiles\netflix`, więc nie osierocony Edge z profilem netflix i nic nie zamykałem. `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`: kod 0. Pilot odłożony, mysz w spoczynku (A9, DW-268); każda kontrola raz.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Clip zwężony o wcięcie z regionu (AC1, AC2) | `tools/check-osk-netflix.ps1`, krok 4.1 | pass | log: `clip inset 13 px (all four sides equal: True, at most 44), corner pixels of the clip on the keyboard window: True` |
| Kursor w czterech rogach clipu, krok 4.6 (AC2, AC3) | j.w. | pass | `cursor-corner-*` bez problemów (klik połknięty, klawiatura otwarta, fokus bez zmian) |
| Rogi nad wynikami, krok 7 (AC2, R4-F2, R4-F3) | j.w. | pass | runda `results-back`: cztery rogi (3602,1401; 237,1401; 237,2038; 3602,2038): `reached True`, `on the keyboard True`, `page moves 0`, `preview open False`, `card under the window corner True` |
| Krok 6c, obcy okno na wierzchu (poprawka Dev #2, DW-243) | j.w. | pass | brak `PROBLEM` o clipie; clip wrócił na okno klawiatury (wcięcie 1..max) |
| Cały przebieg `check-osk-netflix.ps1` | j.w. | pass | kod 0, `VERDICT PASS`; `oskWindowActivated` 0, `oskActionApplied` 0, w logu aplikacji tylko `appIconMissing` x1; dowody: `%LOCALAPPDATA%\MediaStation\logs\osk-netflix-evidence-20261115-140700` |
| `tools/check-netflix-dpad.ps1` (kroki 1-17) | j.w. | pass | kod 0, `VERDICT PASS`, kroki 1-17 (15 nie dotyczy: brak `-EpisodePrompts`); bez ponowienia kroku 14; dowody: `netflix-dpad-evidence-20261115-141130` |

**Gałęzie, których na żywo nie było:** wcięcie `0` (brak regionu, inna skala, region spóźniony; pokrywa AC4 w `dotnet test`); ruch pilota `source=remote`. Podgląd przy rogu z kartą pod spodem wystąpił (`card under the window corner True`, `previewBranchLive` true), a podgląd się nie otworzył. Krok kontroli „deferred-restore” (kursor w punkcie parkowania po ponownym otwarciu) na żywo nie biegł; pokrywa go `dotnet test` (8.20), zapis w logu kontroli.

`followup_review_recommended`: bez zmian (false).

E2E verdict: pass
