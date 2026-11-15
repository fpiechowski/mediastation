---
title: 'Otwarcie klawiatury nie przesuwa kursora, a zamknięcie nie odsuwa go w róg, bez uruchamiania podglądu pod kursorem'
type: 'feature'
ticket: '23'
created: '2026-11-15'
status: 'built'
baseline_revision: '5cb3779d3913bfc35addba2a3d78ff7b63752f52'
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
deferred: []
---

<intent-contract>

## Intent

**Problem:** Otwarcie OSK zakłada `ClipCursor` od razu, więc kursor spoza okna skacze do okna klawiatury, często nad miniaturkę, która zaczyna grać. Zamknięcie odsuwa kursor w róg (8.15), a ponowne otwarcie go przywraca i odracza clip (8.20). Użytkownik chce, żeby kursor stał tam, gdzie go zostawił, i żeby podgląd pod nim nie startował (DW-287, R14).

**Approach:** Według AD-8 „Kursor stoi tam, gdzie go zostawiono” (Winston, 2026-11-15 (auto), `7c04ee0`) produkt w ogóle nie rusza kursora. Znika `SetCursorPos`, a z nim odsunięcie, przywrócenie i odroczenie. Clip w `osk` **zaczepia** dopiero wtedy, gdy punkt kursora leży w zwężonym prostokącie (8.22). Bramka kliku to prostokąt okna także przed zaczepem. Najechanie tłumi PageRuntime drugim konstruowanym arkuszem `pointer-events: none !important`, który działa przy ukrytym kursorze i przez całe `osk{active:true}`.

## Boundaries & Constraints

**Always:**
- Kursor nie zmienia położenia przy żadnym otwarciu i zamknięciu OSK, w `web`, `moonlight`, `native` i `shell` (Home). Każde zamknięcie tylko zwalnia clip.
- Kursor przesuwa tylko zaczepiony clip, który maleje z oknem (zamknięcie rzędu wariantów). To jedyny wyjątek.
- Zaczep w callbacku hooka myszy liczy się z `pt` zdarzenia, poza callbackiem z `GetCursorPos` (szew `readCursor`). Oba w `PerMonitorDpiScope`. W callbacku tylko porównanie z pomiarem: bez `WindowFromPoint` i bez komunikatu do wątku UI.
- Bramka kliku: w wierszu `osk` z ważnym, zmierzonym prostokątem i foreground naszym albo zarządzanym `ClickGate` to prostokąt okna, z zaczepem lub bez.
  - Wciśnięcie poza oknem i w narożniku poza regionem (8.18) jest połykane razem ze zwolnieniem.
  - Bez ważnego prostokąta nic nie jest połykane (DW-284 bez zmian).
- Klik poza oknem w `osk` nie zamyka OSK i nie dociera do strony (R5, R6, 8.18, 8.20).
- Fizyczna mysz zawsze działa, a wskaźnik nie jest połykany poza tym klikiem.
- Okno OSK się nie aktywuje (zero `oskWindowActivated`), a fokus zostaje w polu (R1, R4).
- Reguły 8.16 (przytrzymanie) i 8.22 (wcięcie, `ClipRectangle`) bez zmian.
- Strona: arkusz bez nowego węzła DOM, komunikatu (AD-7, AD-16) i metody CDP (AD-1). Mysz nie jest połykana, a liczą się tylko zdarzenia zaufane. Przy `pointer: allowed` arkusza nie ma.
- Nowe komentarze, nazwy testów i komunikaty kontroli po angielsku, plan i rejestr po polsku. Commity po ścieżkach, bez `git add -A`, push, tagu i scalania.

**Never:**
- `SetCursorPos` i każde inne przesunięcie kursora przez produkt, także w timerze albo w callbacku hooka.
- Zdjęcie clipu w `osk` (R5 zostaje).
- Połykanie ruchu w hooku, `Input.setIgnoreInputEvents`, zatrzymywanie `mouseover` i pokrewnych w capture.
- Systemowe ukrycie kursora.
- Zmiany drivera Netflixa.
- Nowy Command, Event, pole kontraktu, wpis logu albo DW poza numerami od DW-294.
- Zmiana `InputPolicy.OnPointer`, `PointerLanding`, reguły 8.16 i wcięcia 8.22.
- Edycja EXPERIENCE, R5 i Done when 3 epiki (należą do Sally i Sofii) oraz pliku ticketu i `tickets.toml`.
- Prawdziwe `ClipCursor`, `SendInput` i ruch kursora w `dotnet test`. Operacje zasilania i ekranu.
- Zmiany w `.agents/skills/`, `AGENTS.md` i `epic-do-oceny`.
- Gdy zaufane `mousemove`, `mousedown` albo `wheel` nie docierają do `window` przy włączonym arkuszu, budowa kończy się `blocked` z pomiarem. Nie łagodzi reguły sama.

## I/O & Edge-Case Matrix

| Scenariusz | Stan | Oczekiwane |
|---|---|---|
| Otwarcie, kursor poza oknem (także w paśmie `d` i w narożniku poza regionem) | wiersz `osk` + `clipHwnd`, prostokąt ważny | brak `ClipCursor`, kursor 0 px, `ClickGate` = prostokąt okna; wciśnięcie poza oknem połknięte ze zwolnieniem; wciśnięcie w paśmie `d` w regionie przechodzi do panelu |
| Otwarcie, kursor w zwężonym prostokącie | jak wyżej | `ClipCursor(ClipRectangle)` przy pierwszym przeliczeniu (zmiana wiersza, klawisz, zdarzenie myszy), 0 px |
| Brak zaczepu, ruch myszy do zwężonego prostokąta | callback hooka, `pt` w środku | zaczep w tym zdarzeniu; bramka przepuszcza wciśnięcie na klawiszu |
| Zaczepiony, okno przesunięte, zmienione albo rząd wariantów | `Current` ≠ null | clip idzie za oknem jak dotąd, bez sprawdzania zaczepu |
| Zaczepiony, obce okno na wierzchu, nieważny prostokąt, porażka `ClipCursor` albo clip podmieniony przez inny proces | odcinek `osk` trwa | odczep (`Current` = null); ponowny zaczep tylko według reguły |
| Każde zamknięcie (Gotowe, Back, `Keyboard`, `textFocusLost`, Home, siatka wyjść), pointer `blocked` albo `allowed` | wiersz spoza `osk` | tylko zwolnienie clipu, kursor 0 px |
| `readCursor` zawodzi albo szwu nie ma | poza callbackiem | brak zaczepu, bez wyjątku i bez wpisu logu |
| Prostokąt nieważny albo niezmierzony | wiersz `osk` | `ClickGate` = null, nic nie jest połykane (DW-284) |
| Strona: start dokumentu, 3000 ms bezruchu | `pointer` ≠ `allowed` | arkusz `cursor: none` i arkusz `pointer-events` włączone |
| Strona: zaufany `mousemove` z inną pozycją, `mousedown`, `wheel` poza `osk` | ukryty kursor | oba arkusze wyłączone, zegar 3000 ms od nowa |
| Strona: `osk{true}` | dowolny | arkusz `pointer-events` włączony do końca `osk`, a kursor może się pokazać |
| Strona: przejście `osk` na false, także zgubione przy `action`, `back`, `pagehide` | wcześniej `osk` true | kursor ukryty, arkusz `pointer-events` włączony, zegar zatrzymany, punkt odniesienia wyzerowany; pierwszy zaufany `mousemove` tylko go ustawia |
| Strona: zdarzenie niezaufane | dowolny | nic |
| Strona: brak API, `pointer: allowed` albo strona nadpisała `adoptedStyleSheets` | — | brak arkuszy i nasłuchu, a wywołania `osk` są bezpieczne; włączony arkusz dopisywany z powrotem bez duplikatu |

</intent-contract>

## Code Map

Maszyna planu: UM760 (MEDIASTATION / F7BSI / EliteMini Series, komenda z AGENTS.md, 2026-11-15). Linie są z `5cb3779`. Dev potwierdza je przed edycją.

**Produkt (C#):**
- `src/MediaStation.App/Platform/Input/ClipCursorGate.cs`:
  - Usunąć:
    - opis odsunięcia, odroczenia i czekania 8.20 (68-89);
    - pola `_moveCursor`, `_parkPointOf` (98-99), `_parkedAt`, `_cameFrom` (112-114), `_deferredGate`, `_deferredSince` (116-118), `_pendingPark`, `_syncRequested`, `_requestSync`, `_nowMs` (120-124);
    - `RestoreTolerancePx`, `RestoreDeferralLimitMs` (126-133);
    - parametry konstruktora `moveCursor`, `parkPointOf`, `requestSync`, `nowMs` (141-158);
    - `_oskRectangle` i `_oskEpoch` (107-110), o ile zostają tylko dla odsunięcia;
    - w `Apply` linie 184, 186-192, 203-224, 229-230 i 260-287; w `ForceRelease` linie 348-349;
    - metody `Park`, `RestoreCursor`, `WayBackHolds`, `RestoreStillDue`, `DeferralExpired`, `ForgetPark`, `Defer`, `CanDefer` (357-472).
  - Zostawić `_readCursor` (97, 140, 154) jako źródło punktu poza callbackiem.
  - Nowe:
    - **zaczep**: w gałęzi „`Current` is null” (dziś 262) `_apply(state.ClipRectangle)` tylko wtedy, gdy punkt (`eventPoint` w hooku, inaczej `_readCursor()`) spełnia `L ≤ x < R` i `T ≤ y < B` w `ClipRectangle`; inaczej zwrot bez clipu;
    - **odczep przy podmienionym clipie**: gdy `Current` ≠ null, a clip systemu nie jest naszym (`_expectedSystemClip`, 252-258), gate zapomina swój jak w `Release` (bez `ClipCursor(NULL)`) i idzie do reguły zaczepu;
    - **pole `_clickGate`**: zmierzony prostokąt okna przy każdym `Apply` w wierszu `osk` z `clipHwnd`, foreground zarządzanym i ważnym pomiarem, także gdy `_apply` zawiedzie. Czyszczą je gałęzie bez `clipHwnd` (200-211), obcego foreground (233), porażki pomiaru (239), nieważnego okna (244) i `ForceRelease`. `ClickGate => _clickGate`.
  - Opis klasy, `Current` i `ClickGate` po nowemu.
- `src/MediaStation.App/Platform/Input/PointerInput.cs`:
  - Usunąć:
    - `ParkInsetPx` (31-32);
    - opisy i parametry `moveCursor`, `parkPointOf`, `requestSync`, `nowMs` (50-59, 71-74, 88-91);
    - `MoveCursor` (447-459, jedyne `SetCursorPos` w `src/`);
    - `ParkPointOf` (461-492).
  - Zostawić `ReadCursor` (433-445) i `readCursor`.
  - Przepisać opis `ClickClip` (97-102) i `SyncClip` (211-215).
  - Bez zmian: `Process` i `ProcessCore` (120-131), które podają `pt` jako `eventPoint`, oraz `MeasureClipWindow` i `CornerInsetOf` (8.22).
- `src/MediaStation.App/Platform/Input/InputHub.cs`:
  - Usunąć:
    - `CursorSyncTimerId` i `CursorSyncDelayMs` (44-52);
    - `requestSync: RequestCursorSync` (104);
    - gałąź `WM_TIMER` (317-322);
    - komentarz 399-400;
    - `RequestCursorSync` (417-421);
    - `KillTimer` (544).
  - Linia 401 zostaje dosłownie, bo `PointerInputTests.cs:272` sprawdza jej tekst.
- `src/MediaStation.Core/Input/InputRoutingState.cs`: usunąć `PointerPark` (98-113). `PointerClip.WindowOf` (85-96) zostaje.
- `src/MediaStation.App/Platform/System/NativeMethods.txt`: usunąć `SetCursorPos` (130) i `GetMonitorInfo` (131), jeśli build pokaże, że nic innego jej nie używa. `GetCursorPos` (129) i `MonitorFromRect` zostają.
- Tylko do odczytu: `InputPolicy.OnPointer` (`InputPolicy.cs:368-402`), `PointerLanding`, `PointerStroke`, `CompositionRoot.cs` (bez szwów wskaźnika), `InputHubRoutingPort.cs`.

**Testy (C#)** (numery i nazwy z `5cb3779`):
- `tests/MediaStation.Core.Tests/ClipCursorGateTests.cs` (82 testy):
  - Rig (24-143) traci szwy ruchu, punktu odsunięcia, synchronizacji i zegara. `Cursor` (60,120) zostaje, bo leży w `Rect` i w zwężonym clipie.
  - Usunąć testy samego odsunięcia, przywrócenia i odroczenia: :809, :822, :834, :872, :886, :955, :1010 (zostaje część `Unchanged`), :1022, :1035, :1049, :1096, :1120, :1140, :1152, :1165, :1208, :1220, :1282, :1301, :1312, :1350, :1374, :1405, :1454, :1468.
  - Przepisać:
    - :776 i :791: zamknięcie daje samo `release`, a kursor zostaje;
    - :846 i :860: tylko `Failed` i „brak zwolnienia”;
    - :899 i :1063: odczyt, który zawodzi albo rzuca, nie daje zaczepu ani wyjątku;
    - :929 i :580: brak szwu `readCursor` to brak zaczepu poza hookiem; :580 dostaje szew, jeśli sprawdza clip;
    - :939, :977 i :993 to przypadki zaczepu przy ponownym otwarciu;
    - :1178 i :1197: zaczep w hooku z `pt`;
    - :352 i :372: kursor w paśmie `d` nie zaczepia, `ClickGate` = `Rect`;
    - :1250: wciśnięcie poza oknem zaraz po otwarciu, bez zaczepu, daje `ClickGate` = `Rect` i brak `clip`;
    - :1269, :1325, :1392 i :1436 bez odsunięcia i zegara.
  - Nowe: odczep przy obcym oknie i ponowny zaczep, odczep przy clipie podmienionym przez inny proces, `ClickGate` przy porażce `_apply`, zaczepiony clip idzie za przesuniętym oknem (:444).
- `tests/MediaStation.App.Tests/PointerInputTests.cs` (23 testy):
  - Rig (23-99) bez `moveCursor`, `parkPointOf`, `requestSync`, `nowMs`.
  - Usunąć :141, :164, :254 i :510.
  - Przepisać:
    - :124 i :290: kolejność `["readClip","apply:release"]` i kursor bez zmian;
    - :204: wciśnięcie i zwolnienie w (150,2) to `Swallow` przez `ClickClip` = okno, przy `Clip` null;
    - :236: ruch do (50,50) zaczepia, a wciśnięcie przechodzi;
    - :304, :487 (nowa nazwa), :105, :327, :349 i :404: kolejność i `Clip` według zaczepu.
  - :272 bez zmian.
  - Nowy test źródła: `src/**/NativeMethods.txt` nie ma `SetCursorPos`, a `src/**/*.cs` nie woła `SetCursorPos(`.
- `tests/MediaStation.Core.Tests/OrchestratorOskTests.cs`: :471, :485, :496, :507 tracą asercje `PointerPark.ParksOnLeave`. Asercje wiersza (`Mode`, `Pointer`) zostają.
- `tests/MediaStation.App.Tests/OskWindowCornerClickTests.cs` (8.18 i 8.20):
  - `ReopenedSeam` (69-137) bez szwów odsunięcia;
  - `Seam.Click` podaje polityce `ClickClip` zamiast `Pointer.Clip` (56, 59), bo tak robi hub (`InputHub.cs:401`);
  - :237 i :258 bez odsunięcia: klik poza oknem i w rogu połknięty, klawisz przechodzi.
- `tests/MediaStation.App.Tests/OskWindowCornerHoverTests.cs` (8.22): `Seam` (25-50) dostaje `readCursor` = środek okna (dziś czyta prawdziwy kursor). Asercje bez zmian.
- `tests/MediaStation.App.Tests/NativeMethods.txt`: usunąć `SetCursorPos` (86), a `GetMonitorInfo` (87) wtedy, gdy nic jej nie używa. `GetCursorPos` (85) zostaje.

**Strona (TS)**, `web/page/runtime/`:
- `idle-cursor.ts` (58 linii):
  - `hideIdleCursor(win)` zwraca uchwyt `IdleCursor { osk(active: boolean): void }`. Przy braku API (`try/catch` 18, 55) to uchwyt pusty.
  - Drugi arkusz `NO_HOVER = ':not(:root) { pointer-events: none !important; }'`, tworzony i dopisywany razem z `NO_CURSOR`.
  - Stan: `hidden`, `oskActive`, `last`. `pointerSheet.disabled = !(hidden || oskActive)`.
  - `wake` pokazuje kursor i wyłącza arkusz poza `osk`.
  - `osk(false)` po `true` ustawia `hidden`, zatrzymuje zegar i zeruje `last`.
  - `hide()` dopisuje brakujące, włączone arkusze bez duplikatu.
  - Reguła zaufania (29) i reguła `moved` (41-48) bez zmian.
- `runtime.ts`:
  - uchwyt `idle` (domyślnie pusty) przypisany w 203;
  - `idle.osk(active)` na początku obu wywołań zwrotnych, czyli w `osk` (180-183) i w `dropOsk` (105);
  - wywołania zwrotne biegną tylko przy prawdziwej zmianie (`text-focus.ts:134-149`).
- Testy:
  - `idle-cursor.test.ts`: `FakeSheet` śledzi arkusze po treści albo indeksie, bo dziś `sheet()` i `hidden()` biorą ostatni. Zmienione asercje: :213, :214 i :226 (jeden arkusz → dwa).
  - `runtime.test.ts`: :1189 i :1196 (długość 1 → 2). Nowe przypadki zgubionego `osk{false}` przez `action`, `back`, `pagehide` przy `withSheets()` (osk :845+, `FakeSheet` :1148).
- Tylko do odczytu: `text-focus.ts`, driver Netflixa (`watch-panel-controller.ts:117-130` wysyła niezaufane zdarzenia, a `pointer-events` ich nie dotyczy). Bundle buduje `npm run build:page` w targecie `MediaStation.App.csproj:102`.

**Kontrole:**
- `tools/check-osk-netflix.ps1`:
  - Opis kroków (27-38, 76-100) po nowemu.
  - `Get-CssPointFacts` (701-709) w jednym synchronicznym wyrażeniu:
    - czyta `pointerSheetOn`, czyli czy arkusz `adoptedStyleSheets` z `pointer-events: none` jest włączony;
    - czyta `cardHovered`, czyli `card.matches(':hover')`;
    - wyłącza na czas `elementFromPoint` arkusze z `pointer-events` i przywraca je w `finally`. Inaczej trafienie daje `html`, a `Find-CardPointUnder` (720-738) i kalibracja nie znajdą karty. Skrypt startowy biegnie w świecie głównym: `Page.addScriptToEvaluateOnNewDocument` bez `worldName`, `BrowserHost.Cdp.cs:112`.
  - Nowy lokalny pomocnik: punkt kursora przed i po (`Get-CursorPhysical`, `Get-CursorDrift`) daje rekord `cursor-still-<label>` z `drift`, a `drift > 0` to `Problem`.
  - **Krok 2:** kursor stoi w punkcie z linii 899, poza oknem. Po otwarciu drift 0 i brak zaczepu: `GetClipCursor` to nie clip okna (`cursor-open`).
  - **Krok 4:**
    - nowe 4.0: kursor w `window.Left`, w połowie wysokości (pasmo `d`), daje drift 0 i brak zaczepu; ruch na środek zaczepia (`Test-ClipInsetOfWindow -MinInset 1`, rekord `cursor-engage`). Dopiero potem 4.1 (`cursor-clip`);
    - 4.5 (1048-1066): po zdjęciu clipu i kliku poza oknem (`pageClicks 0`) clip nie wraca, dopóki kursor stoi poza oknem (`clipBackOutside false`, drift 0); wraca po ruchu na środek (`clipRestored`, rekord `clip-reengage`).
  - **Krok 5:** drift 0 po Back.
  - **Krok 6:** drift 0 po każdym Home (`cursor-still-home-<i>`, dowód dla 8.24, DW-289).
  - **6c:** przed obcym oknem ruch na środek okna, żeby kursor był w zwężonym prostokącie.
  - **Krok 7:**
    - runda `done` otwiera przy kursorze w punkcie kontroli (nagłówek). Drift 0 i brak zaczepu. Od razu wciśnięcie i zwolnienie w tym punkcie (8.20, `reopen-click-done`: `pageClicks 0`, `focusLost 0`, `closed 0`, `open`, bez `oskPointerApplied` z `typed`, `deleted` i `close`). Potem ruch na „Gotowe” i OK;
    - runda `back`: kursor na środek, zaczep, cztery rogi (8.22 bez zmian), karta pod oknem, Back;
    - po każdym zamknięciu, po 2,5 s (`cursor-after-<name>`):
      - drift 0 wobec `cursor-before`;
      - `previewOpen` false;
      - `cardHovered` false, gdy pod kursorem jest karta;
      - `pointerSheetOn` true;
      - kursor ukryty (`cursorHandleZero` true);
      - `inKeyboard` i `inCard` tylko jako zapis;
    - runda `back`, ponowne otwarcie przy kursorze nad kartą (`reopen-open-back`): drift 0, zaczep po jednej strzałce w panelu, 3 s z `previewOpen` false i `cardHovered` false. Bez kliku. Back daje drift 0;
    - przed ponownym otwarciem w rundzie `done` kursor idzie do punktu kontroli na 3,5 s;
    - kontrola dodatnia (1830-1841):
      - dwa ruchy względne `Move-CursorBy` na karcie (+4, potem −4 px), potem co 700 ms ruch o 1 px przez najwyżej 4 s;
      - zaliczona przy `cursorHandleZero` false, `pointerSheetOn` false, `cardHovered` true i `previewOpen` true (`preview-control`: `wakeSeen`, `hovered`, `previewOpen`);
      - porażka przy `wakeSeen` false, czyli zaufany ruch nie dotarł do `window`, to warunek `blocked` z Never.
    - Notka 1844 o `reopenAtPark` znika.
- `tools/check-netflix-dpad/page-expressions.ps1:85`: `hit` dla `ringOnTop` (krok 11, `steps-11-search.ps1:179`) liczony przy arkuszach `pointer-events` strony wyłączonych na czas `elementFromPoint` i przywróconych w `finally`. Inaczej przy ukrytym kursorze trafienie to `html`. To poprawka pomiaru, nie asercji. Krok 9 (ruch 5 px pokazuje kursor przy włączonym arkuszu) i krok 10 (`SetCursorPos` na kartę budzi kursor przed klikiem) bez zmian.
- Zmiany kontroli przechodzą parser AST w `powershell` i `pwsh`. Moduł `tools/MediaStation.Checks.psm1` bez zmian, chyba że dev przeniesie tam czystą funkcję. Wtedy dochodzą `$moved`, `Export-ModuleMember` i autotest w `check-run-entries.ps1`.

**Dokumenty** („Zmiana AD w budowie”, znacznik `[ticket 8.23, 2026-11-15 (auto)]`):
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`:
  - wykonać listę „Zastępuje” z punktu „Kursor stoi tam, gdzie go zostawiono” (AD-8): „Wskaźnik nigdy nie jest połykany” od „Kursor odsuwa się” do „[ticket 8.15, 2026-11-15 (auto)]” i opis `blocked`, „Ważny prostokąt”, „Tylko nad naszym oknem”, „Miejsce kliku”, „Zwężony clip”, tabela routingu, AD-9 „Wskaźnik” i AD-6 „Kursor”;
  - kierunek przechodzi w „Zbudowane” z selektorem `:not(:root)` i odczepem przy podmienionym clipie;
  - wpis `event` w `.memlog.md` obok.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`:
  - `Update` w DW-263 (odsunięcie zastąpione) i DW-277 (nieaktualne);
  - `Update` w DW-287 (mechanizm, punkt odbioru UM760: kursor nad miniaturką przy otwarciu) i DW-289 (dowód Home 0 px z kroku 6);
  - DW-284 bez zmian.

## Tasks & Acceptance

**Execution:**
- [ ] `tests/MediaStation.App.Tests/PointerInputTests.cs` -- najpierw, na `5cb3779` i ze starym konstruktorem: nowa teoria na prawdziwych `PointerInput`, `ClipCursorGate` i `PolicyOver`. Wiersze routingu: otwarcie `osk` + `clipHwnd`; zamknięcie do `web`, `moonlight`, `native` i `shell`. Kursor Rigu poza oknem przy otwarciu i w oknie przy zamknięciu. Asercje: żadne `apply` z prostokątem, zero wywołań `moveCursor` i `Swallow` wciśnięcia poza oknem zaraz po otwarciu, razem ze zwolnieniem. Zapisać FAIL. Mapowanie dróg (OK, `Keyboard`, `textFocus`, Gotowe, Back, `textFocusLost`, Home) na wiersze pokrywają istniejące `OrchestratorOskTests`, a dev wskazuje je w Implementation Notes -- AC5
- [ ] `ClipCursorGate.cs`, `PointerInput.cs`, `InputHub.cs`, `InputRoutingState.cs`, oba `NativeMethods.txt` -- według Code Map -- AC1, AC7
- [ ] `ClipCursorGateTests.cs`, `PointerInputTests.cs`, `OrchestratorOskTests.cs`, `OskWindowCornerClickTests.cs`, `OskWindowCornerHoverTests.cs` -- według Code Map, z testem źródła bez `SetCursorPos`. Każdy wiersz macierzy C# ma test. Teoria z zadania 1 przechodzi bez `moveCursor`. Mutacja: zaczep zawsze prawdziwy daje FAIL, potem powrót -- AC1, AC4, AC5, AC7
- [ ] `web/page/runtime/idle-cursor.ts`, `runtime.ts`, `idle-cursor.test.ts`, `runtime.test.ts` -- według Code Map. Vitest pokrywa wiersze macierzy strony -- AC6
- [ ] `tools/check-osk-netflix.ps1`, `tools/check-netflix-dpad/page-expressions.ps1` -- według Code Map, parser AST -- AC2, AC3
- [ ] `architecture-mediastation.md`, `.memlog.md`, `deferred-work.md` -- według Code Map -- AC8
- [ ] Polecenia z `## Verification` bez etapu E2E. Wyniki i lista zmienionych asercji z powodem (A14), sprawdzona wobec Design Notes, idą do Implementation Notes -- AC4, AC9

**Acceptance Criteria:**
- AC1: Given `dotnet test` na prawdziwych `PointerInput`, `ClipCursorGate` i `InputPolicy`, when wiersz routingu przechodzi przez każde otwarcie i zamknięcie, then:
  - przy kursorze spoza zwężonego prostokąta nie ma `ClipCursor`;
  - nie ma żadnego przesunięcia kursora;
  - zaczep następuje dopiero z punktem w środku (`pt` w hooku, `readCursor` poza nim);
  - zamknięcie tylko zwalnia clip.
- AC2: Given E2E `tools/check-osk-netflix.ps1` na UM760, when OSK otwiera się i zamyka (krok 2, 4.0, 5, 6, 7), then:
  - każdy rekord `cursor-still-*`, `cursor-open`, `cursor-after-*` i `reopen-open-back` ma drift 0;
  - przy kursorze poza oknem nie ma zaczepu;
  - przy kursorze w środku zaczep jest bez ruchu;
  - wejście kursora zaczepia clip z wcięciem `1..max`.
- AC3: Given kursor nad kartą wyników przy otwarciu, w trakcie `osk` i po zamknięciu, when kontrola czeka 2,5–3 s, then:
  - `previewOpen` false, `cardHovered` false, `pointerSheetOn` true, a po zamknięciu kursor jest ukryty;
  - po dwóch zaufanych ruchach kursor jest widoczny, karta ma `:hover`, a podgląd się otwiera (`preview-control`). Bez tego wpis kończy się `blocked`.
- AC4: Given testy 8.16, 8.18 i 8.22, when biegną po zmianie, then przechodzą bez zmian asercji, a każda zmieniona asercja 8.15, 8.20 i stanu bramki jest wypisana w Implementation Notes z powodem. Given krok 4.5 i `reopen-click-done` w E2E, when klik pada poza oknem w `osk`, then nie dociera do strony i nie zamyka OSK.
- AC5: Given teoria z zadania 1, when biegnie na `5cb3779`, then pada (FAIL zapisany w Implementation Notes). When biegnie po zmianie, then przechodzi.
- AC6: Given `vitest run`, when biegną testy arkusza, then każdy wiersz macierzy strony przechodzi, a `outerHTML` dokumentu się nie zmienia.
- AC7: Given repozytorium po zmianie, when test źródła czyta `src/`, then w `NativeMethods.txt` nie ma `SetCursorPos` i nic go nie woła.
- AC8: Given AD-8, AD-9, AD-6, `.memlog.md`, DW-263, DW-277, DW-287 i DW-289, when się je czyta, then lista „Zastępuje” jest wykonana ze znacznikiem `[ticket 8.23, 2026-11-15 (auto)]`, `.memlog.md` ma wpis `event`, a cztery DW mają `Update`.
- AC9: Given polecenia z `## Verification`, when biegną, then build, `dotnet test`, polecenia `web/`, autotesty modułu i parser AST kończą się kodem 0 bez nowych ostrzeżeń.

## Implementation Notes

Dev 8.23 (2026-11-15, `bmad-build-auto`, route full), UM760 (MEDIASTATION / F7BSI / EliteMini Series, komenda z AGENTS.md). HEAD przed pracą `5cb3779`, commit kodu `30af6c6`.

**Kolejność i dowody (AC5, AC4):**
- Zadanie 1 wykonane najpierw, na `5cb3779` i ze starym konstruktorem: dwie teorie w `PointerInputTests.cs` (otwarcie z kursorem poza oknem, zamknięcie do sześciu wierszy `web`/`moonlight`/`native`/`shell`). FAIL zapisany: 5 z 31 testów klasy padło (`Opening_the_keyboard_with_the_cursor_outside_its_window...` x2: `apply:clip` na otwarciu; `Closing_the_keyboard_only_releases_the_clip...` x3 (`web`, `moonlight`, `shell` blocked): dodatkowe `readCursor` i `moveCursor:150,2`). Po zmianie przechodzą.
- Mutacja: `CursorInside` zawsze `true` (zaczep zawsze prawdziwy) dała 21 testów FAIL w `PointerInputTests`, `ClipCursorGateTests` i `OskWindowCornerClickTests`; po powrocie 0 FAIL (`git diff` czysty względem kodu z commitu).
- Zamknięcia (Gotowe, Back, `Keyboard`, `textFocusLost`, Home, siatka wyjść) na wiersze routingu pokrywają istniejące `OrchestratorOskTests`: `WebClosings` (`done`, `back`, `keyboard`, `textFocusLost`, `home`; `Every_close_of_the_keyboard_over_a_web_app_ends_in_a_row_outside_osk_with_a_blocked_pointer`), `A_close_of_the_keyboard_over_a_native_app_ends_in_a_row_with_an_allowed_pointer`, `Home_over_a_native_app_goes_to_the_shell_row_with_a_blocked_pointer`, `Every_exit_hides_the_keyboard_first_and_leaves_the_routing_to_the_exit`. Teoria zadania 1 i `Leaving_osk_only_releases_the_clip_and_does_not_read_or_move_the_cursor` (`ClipCursorGateTests`) biorą te wiersze (`web` blocked i allowed, `shell`, `native`, `moonlight`).

**Zmiana kodu (jak w Code Map):**
- `ClipCursorGate.cs`: bez `moveCursor`, `parkPointOf`, `requestSync`, `nowMs` i stanu odsunięcia, odroczenia i `_oskRectangle`/`_oskEpoch`. Zaczep: gałąź „brak clipu” zakłada clip tylko, gdy punkt (`eventPoint` w hooku, bez niego brak zaczepu i brak odczytu; poza hookiem `readCursor`, wyjątek i `null` to brak zaczepu) leży w `ClipRectangle` (`ScreenRectangle.Contains`: `L ≤ x < R`, `T ≤ y < B`). Clip podmieniony przez inny proces: `Forget()` (bez `ClipCursor(NULL)`, wynik `Changed`) i reguła zaczepu. `ClickGate => _clickGate`, ustawiane po ważnym pomiarze także przy porażce `_apply`; gaszą je wiersz bez `clipHwnd`, obce okno, porażka i nieważność pomiaru, `ForceRelease`.
- `PointerInput.cs`: bez `ParkInsetPx`, parametrów odsunięcia, `MoveCursor`, `ParkPointOf`; `ReadCursor` zostaje. `InputHub.cs`: bez `CursorSyncTimerId`, `CursorSyncDelayMs`, `RequestCursorSync`, gałęzi `WM_TIMER` i `KillTimer` tego timera; linia `_target.OnPointer(pointer, _pointer.ClickClip)` bez zmian (test źródła `PointerInputTests`). `InputRoutingState.cs`: bez `PointerPark`. Oba `NativeMethods.txt`: bez `SetCursorPos` i `GetMonitorInfo` (build zielony, nic innego jej nie używało).
- Strona: `idle-cursor.ts` zwraca `IdleCursor { osk(active) }` (przy braku API `NO_IDLE_CURSOR`), drugi arkusz `:not(:root) { pointer-events: none !important; }`, `pointerSheet.disabled = !(hidden || oskActive)`, `osk(false)` po `true` chowa kursor, zatrzymuje zegar i zeruje `last`; `runtime.ts` woła `idle.osk(active)` na początku obu wywołań zwrotnych (`osk` i `dropOsk`).
- Kontrole: `check-osk-netflix.ps1` (nowe `Get-ClipEngagement`, `Assert-CursorStill`; `Get-CssPointFacts` z `cardHovered`, `pointerSheetOn` i hit testem przy wyłączonych arkuszach; rekordy `cursor-open`, `cursor-band`, `cursor-engage`, `cursor-still-back`, `cursor-still-home-<i>`, `clip-reengage`, `cursor-still-open-<name>`, `cursor-after-<name>` z `drift`, `cardHovered`, `pointerSheetOn`, `cursor-still-reopen-done`, `reopen-click-done`, `reopen-open-back`, `preview-control` z `wakeSeen`; 6c przesuwa kursor na środek okna przed obcym oknem), `page-expressions.ps1` (`hit` dla `ringOnTop` przy wyłączonych arkuszach z `pointer-events`). Parser AST w `powershell` i `pwsh`: 0 błędów. Moduł `MediaStation.Checks.psm1` bez zmian. Kontrole nie były uruchamiane (etap E2E).
- Dokumenty: AD-8, AD-9, AD-6 (lista „Zastępuje” wykonana, kierunek przeszedł w „Zbudowane”, zdanie „Zastępuje” usunięte), `.memlog.md` (`event`), `deferred-work.md` (`Update` w DW-263, DW-277, DW-287, DW-289). Bez nowych DW.

**Zmienione asercje (A14), z powodem, sprawdzone wobec Design Notes 1-3 i AD-8:**
- `ClipCursorGateTests`: usunięte testy samego odsunięcia, przywrócenia i odroczenia (8.15 i 8.20: cały rejestr :764-:1476 z numerami z planu; zostały tylko testy bramki kliku, przepisane niżej), bo mechanizm zniknął; rig bez szwów ruchu, punktu odsunięcia, synchronizacji i zegara; `The_park_and_the_restore_judge...` → `The_engagement_judges_the_cursor_against_the_narrowed_clip...` (kursor w paśmie `d` nie zaczepia, `ClickGate` = prostokąt okna: reguła zaczepu 8.23 zamiast przywrócenia 8.20); `While_the_first_clip_waits...` usunięty (odroczenia nie ma, `ClickGate` bez zaczepu pokrywa `A_cursor_outside_the_window_does_not_engage...`); `A_gate_without_a_foreground_probe...` dostał szew `readCursor` (bez niego brak zaczepu z Decyzji 1); `The_click_gate_is_the_clip_when_there_is_a_clip...` i `A_window_that_cannot_be_measured...` przepisane na `ClickGate` bez zaczepu i z porażką `ClipCursor`; `A_foreign_foreground_releases...`, `A_clip_that_another_process_changed_is_applied_again` bez zmian asercji (kursor rigu w oknie). Nowe: przypadki zaczepu (kursor w środku, na krawędziach prawej/dolnej poza oknem, w hooku z `pt`, poza hookiem z odczytem), odczep przy obcym oknie, odczep przy clipie podmienionym, `ClickGate` przy porażce `_apply`, zaczepiony clip za przesuniętym oknem i rzędem wariantów, odczyt zawodzący, rzucający i brak szwu, zamknięcia (5 wierszy) tylko zwalniają clip.
- `PointerInputTests`: usunięte `A_park_that_falls_on_a_mouse_move...`, `A_restore_that_falls...`, `A_deferral_that_the_timer_does_not_end...`, `The_default_park_point...` (mechanizm zniknął); `A_click_outside_the_window_after_another_process_dropped_the_clip...` (:105): zamiast zakładania clipu przez pierwsze zdarzenie, clip zaczepiony, podmieniony i klik poza oknem połknięty przez `ClickClip` przy `Clip` null (reguła zaczepu, Decyzja 2 i 3); `A_row_that_leaves_osk_over_a_blocked_pointer...` (:124) i `..._allowed_pointer_...` (:290): tylko `["readClip","apply:release"]` i kursor bez zmian; `A_press_at_the_park_point...` (:204) → wciśnięcie i zwolnienie poza oknem połknięte przez `ClickClip` bez zaczepu; `A_move_into_the_window...` (:236): ruch z `pt` w środku zaczepia, wciśnięcie przechodzi, bez `readCursor` w hooku; `A_cursor_that_cannot_be_read...` (:304): brak zaczepu zamiast „bez ruchu”; `The_routing_row_is_read_once...` (:327): klik w (50,50), bo (500,500) nie zaczepia; `The_default_cursor_seams...` (:487) → `The_default_cursor_read...` z `Clip` null. Rig bez szwów ruchu. Nowe: dwie teorie zadania 1 i test źródła (`SetCursorPos` poza `src/`).
- `OrchestratorOskTests`: cztery testy tracą `PointerPark.ParksOnLeave`; zostają asercje wiersza (`Mode`, `Pointer`), zmienione nazwy.
- `OskWindowCornerClickTests` (8.18 i 8.20): `Seam.Click` podaje `ClickClip` jak hub; `ReopenedSeam` bez szwów odsunięcia (kursor stoi poza oknem), testy :237 i :258 → klik poza oknem przed zaczepem połknięty, a ruch do okna zaczepia; klik w rogu połknięty, klik w klawisz przechodzi. `OskWindowCornerHoverTests` (8.22): `Seam` z `readCursor` = środek okna, asercje bez zmian. Testy 8.16 bez zmian.
- Vitest: `idle-cursor.test.ts` (`FakeSheet` śledzi arkusze po treści; 3 asercje z jednego arkusza na dwa, nowe: `osk{true}`, `osk{false}`, powtórzenia, niezaufane, brak API, `outerHTML`, nadpisane `adoptedStyleSheets` przy otwartej OSK), `runtime.test.ts` (długość 1 → 2, nowe: `osk{false}` zgubione przy `action`, `back`, `pagehide`, `pointer: allowed` i brak API).

**Wyniki poleceń (AC9, UM760):**
- `dotnet build MediaStation.slnx -c Release`: 0 ostrzeżeń, 0 błędów. `dotnet test MediaStation.slnx -c Release`: 3875 testów, 0 niepowodzeń.
- W `web/`: `npm run contracts`, `npm run typecheck`: kod 0; `vitest run`: 52 pliki, 2007 testów, 0 niepowodzeń.
- `tools/check-run-entries.ps1`, `tools/check-checks-module.ps1`: kod 0 w `powershell` i `pwsh`. Parser AST trzech skryptów: 0 błędów w obu. `git grep -n SetCursorPos -- src`: puste.
- Nie uruchamiano kontroli na żywo ani `check-netflix-pause.ps1` (etap E2E, jeden przebieg po decyzji użytkownika).

**Ryzyka i uwagi dla E2E:**
- Kontrole na żywo nie były uruchamiane, więc kroki 4.0, 4.5, 7 i `preview-control` są sprawdzone tylko parserem; E2E może wymagać poprawek skryptu (np. progi `cursor-band` przy oknie bez regionu, odczyt `cursorHandleZero`).
- Kontrola 6c przesuwa kursor na środek okna (ruch kontroli, jak żyroskop), bo clip zaczepia tylko z kursorem w środku.
**Dev #2 (2026-11-15, `bmad-build-auto`, ponowna budowa po próbie 1 E2E; UM760: MEDIASTATION / F7BSI / EliteMini Series, komenda z AGENTS.md):**
- Powód: próba 1 E2E, `tools/check-osk-netflix.ps1` na żywo, VERDICT FAIL (12 problemów, wszystkie w kroku 7; zapis `8.23-osk-attempt1.txt`, dowody `osk-netflix-evidence-20261115-170843`). Przed pracą nie było sieroty Edge z profilem `netflix` ani `MediaStation.exe`.
- **(a) `results-back`, cztery rogi: wada kontroli, nie produktu.** Kursor stał w (1,2) poza oknem, a krok 7 pchał go do rogów clipu bez zaczepu. Clip nie zaczepiał, bo zgodnie z AD-8 zaczepia tylko z kursorem w zwężonym prostokącie, więc kursor doszedł do rogów ekranu (3839,0 itd.). Kontrola wciąż zakładała clip z otwarcia. Plan (Code Map, krok 7) miał tu „kursor na środek, zaczep, cztery rogi”, a Dev #1 tego nie zrobił. Poprawka: przed rogami kursor idzie na środek okna, po 400 ms `Get-ClipEngagement` musi dać wcięcie `1..max` (rekord `results-corner-engage`, Problem przy braku), a `$cornerClip` to clip odczytany wtedy. Asercje rogów (`onKeyboard`, `pageMoves 0`, `previewOpen` false) bez zmian.
- **(b) `preview-control`: wada pętli kontroli, produkt działa.** Przebieg diagnostyczny z śladem `mousemove` (isTrusted, screenX/Y): oba ruchy +4/−4 dotarły do `window` jako zaufane (`wakeSeen` true), arkusz `pointer-events` się wyłączył, a kursor pokazał (`pointerSheetOn` false, `cursorHandleZero` false). Ruchy po 1 px co 700 ms nie dały żadnego `mousemove` na stronie (przy dpr 2 to 0,5 px CSS), więc `:hover` nie został przeliczony (`cardHovered` false), a po 3 s bezruchu zegar bezczynności (3000 ms) znów ukrył kursor i włączył arkusz. To nie jest wada arkusza ani warunek `blocked` z Never (`wakeSeen` true). Poprawka: krok pętli 4 px (±), z komentarzem; instrumentacja zostaje jako dowód (rekordy `preview-control-wake`, `preview-control-step`, pole `trace` w `preview-control`). Test produktu nie jest potrzebny, bo kod produktu się nie zmienił; regresją jest przebieg na żywo niżej.
- **Test `check-title-walk` (`web/`, wynik z tej budowy):** `StateTemplate` z `tools/check-netflix-dpad/page-expressions.ps1` (poprawka `hit` z 30af6c6) czytał `[...document.adoptedStyleSheets]`, którego jsdom nie ma: 9 testów `check-title-walk.test.ts` padało (`TypeError: document.adoptedStyleSheets is not iterable`), mimo że notatka Dev #1 mówiła o 0 niepowodzeń. Poprawka: `[...(document.adoptedStyleSheets || [])]`; po niej 52 pliki, 2007 testów, 0 niepowodzeń. Te dziewięć testów to test, który pada przed poprawką. Zmiana dotyczy wyrażenia `check-netflix-dpad.ps1` (krok 11 `ringOnTop`), więc E2E powtarza `check-netflix-dpad.ps1` na końcowym HEAD (A14).
- **Zmienione asercje (dopisek do listy A14):** w `check-osk-netflix.ps1` krok 7, runda `back`: dodana asercja `results-corner-engage` (zaczep `1..max` po ruchu kursora na środek okna, przed rogami) i zmieniony warunek początkowy `Move-CursorIntoCorner` (clip zaczepiony, nie z otwarcia); `preview-control`: krok ruchu 1 px → 4 px, bez zmiany progów i bez złagodzenia reguły (te same cztery asercje: arkusz wyłączony, kursor widoczny, `:hover` karty, otwarty podgląd). Reszta bez zmian. Wpis ticketu (`description`) należy do Sofii i Ticket leada, a ta lista idzie do niego w handoffie.
- **Przebiegi diagnostyczne (2 z 2 dozwolonych), mysz w spoczynku, pilot odłożony:** 1) FAIL 4 problemy, tylko `preview-control` (rogi już PASS: zaczep inset 13 px, `onKeyboard` true w 4 rogach, `pageMoves 0`, `previewBranchLive` na tym przebiegu: karta pod rogiem True). 2) **VERDICT PASS, kod 0**, dowody `osk-netflix-evidence-20261115-172314`: `results-corner-engage` engaged true, inset 1..max true; rogi 4 × `onKeyboard` true, `pageMoves` 0, `previewBranchLive` true (`cornersWithCard` 4); `cursor-after-done` i `cursor-after-back`: drift 0, `cardHovered` false, `pointerSheetOn` true, `cursorHandleZero` true, `previewOpen` false; `reopen-open-back`: drift 0, `engaged` true, `previewOpen` false; `preview-control`: `wakeSeen` true, `hovered` true, `previewOpen` true po 1,9 s, `pointerSheetOn` false, `cursorHandleZero` false; zero `oskWindowActivated`. Nie uruchamiano `check-netflix-dpad.ps1` ani `check-netflix-pause.ps1` (etap E2E).
- **Polecenia po zmianie (UM760):** `dotnet publish -c Release -r win-x64 --self-contained true` 0 błędów; `dotnet test MediaStation.slnx -c Release`: 3876 testów, 0 niepowodzeń; w `web/`: `npm run contracts`, `typecheck` kod 0, `vitest run` 52 pliki, 2007 testów, 0 niepowodzeń; `check-run-entries.ps1` i `check-checks-module.ps1` kod 0 w `powershell` i `pwsh`; parser AST trzech skryptów 0 błędów w obu; kod `src/` bez zmian względem `0376a62`.

## Plan Change Log

## Review Triage Log

### 2026-11-15 — Review pass
- verdicts: 25 findings — high 0, medium 3, low 16, false 4, maybe-false 2 (blind 13, edge 7, gap 5; intent-alignment dał raport opisowy bez findings)
- findings:
  - `[low]` `[reject]` blind: zaczepiony clip idzie za oknem bez sprawdzenia punktu i może przesunąć kursor — to dokładnie wyjątek z intent-contract („zaczepiony clip, który maleje z oknem”) i z AD-8; plan nie dopuszcza sprawdzania punktu po zaczepie, a okno OSK rusza się tylko z rzędem wariantów.
  - `[low]` `[reject]` blind: arkusz najechania nie wraca przy powtórzonym `osk{true}` po nadpisaniu `adoptedStyleSheets` — wiersz macierzy strony wymaga dopisania „z powrotem bez duplikatu” przy następnym przejściu (obudzenie, ukrycie), co test pokazuje; host nie powtarza `osk{true}` (wywołanie zwrotne biegnie tylko przy zmianie), a rząd jest ryzykiem istniejącego projektu (arkusz kursora tak samo od 12.9).
  - `[maybe-false]` `[reject]` blind: `pointer-events: none` nie obejmie shadow DOM ani reguły strony z `pointer-events: auto !important` — Design Notes 4 przyjmuje dziedziczenie od hosta; rozstrzyga `preview-control` i krok 9 na żywo w E2E (sufit: low, bez zmiany kodu).
  - `[medium]` `[patch]` blind + edge + gap (jedna przyczyna): wczesny zwrot „brak zaczepu” pomija ponowienie nieudanego zwolnienia (`_releasePending`) — zweryfikowane w `ClipCursorGate.Apply`: stary clip zostaje w systemie, a wcześniej kolejny `Apply` w `osk` go zastępował. Poprawka: ponowienie `Release()` w tej gałęzi + test `A_release_that_failed_is_tried_again_by_the_next_osk_call_even_when_the_cursor_is_outside_the_window`.
  - `[false]` `[reject]` blind: obcy clip przy kursorze w środku jest nadpisywany przy każdym zdarzeniu — to zachowanie sprzed 8.23 (clip zakładany ponownie po zmianie systemowego), a plan nakazuje „reguła zaczepu” dla clipu podmienionego, nie nowy wyjątek.
  - `[low]` `[reject]` blind: kruchość testów (literał `SetCursorPos(`, `Assert.False(string.IsNullOrEmpty(name))`, tautologiczny test wiersza `osk`, nazwa `ReopenedSeam`) — wzorzec `IsNullOrEmpty(name)` jest w pliku od 8.6, test źródła ma pilnować dokładnie tego literału (AC7), a poprawka byłaby kosmetyczna.
  - `[low]` `[reject]` blind: baza dryfu w kontroli czytana po ruchu kontroli — przemieszczenie przez `ClipCursor` przy ruchu do punktu kontroli wykrywa osobny rekord `engaged` (`cursor-band` wymaga braku zaczepu), a `cursor-open` i `cursor-still-*` mierzą od odczytu przed zdarzeniem.
  - `[low]` `[patch]` blind: komentarz 4.0 mówił, że `cursor-engage` „holds” przy oknie bez regionu, a asercja wymaga wcięcia 1..max — poprawiony komentarz (zgodny z AC2).
  - `[low]` `[patch]` blind: usterki skryptu i opisu `check-osk-netflix.ps1`: krok 8 sklejony z krokiem 7, literalne `\n` w komentarzu 4.5, zdublowane `$clip = Get-SystemClip` w 4.1, `}    }` w jednej linii — poprawione, parser AST 0 błędów; powielenie rozpoznawania arkuszy po `pointer-events` w dwóch wyrażeniach to Decyzja 5 planu (opisane w komentarzu), bez zmiany.
  - `[low]` `[patch]` blind: regresje formatowania (brak końcowych newline w `ClipCursorGateTests.cs` i `idle-cursor.ts`, `});});` w `idle-cursor.test.ts`, brak pustych linii między członkami) — poprawione.
  - `[low]` `[patch]` blind: tytuły nowych `it(...)` po polsku wbrew „nazwy testów po angielsku” — przetłumaczone (nowe i zmienione); zachowane polskie komentarze pochodzą sprzed zmiany.
  - `[low]` `[reject]` blind: DW-277 „nieaktualne” ze statusem `open` — status zamyka Sofia przy odbiorze, a plan każe tylko dopisać `Update`.
  - `[low]` `[patch]` blind: zagnieżdżone nawiasy w znaczniku AD („zbudowane [ticket …]]”) — poprawione na „zbudowane w tickecie 8.23, …”; DW-289 „rozstrzygnięte bez diagnozy” zostaje: dowodem są rekordy `cursor-still-home-<i>` (decyzja 11 planu).
  - `[medium]` `[patch]` edge: to samo co wiersz medium wyżej (nieponowione zwolnienie) — wspólna poprawka.
  - `[false]` `[reject]` edge: `_failing` nie jest zerowane w gałęzi bez zaczepu — nowe przejście w porażkę wymaga najpierw sukcesu `ClipCursor`, który zeruje `_failing`; bez sukcesu nie ma przejścia, więc brak powtórnego raportu to reguła „raz na przejście”.
  - `[low]` `[reject]` edge: `idle.osk` może rzucić i pominąć `focus.suspend` — `adoptedStyleSheets` odrzuca przypisanie tylko dla arkuszy spoza dokumentu, czego runtime nie robi; poprawka dokładałaby osłonę na niedowiedzioną ścieżkę.
  - `[maybe-false]` `[reject]` edge: selektor `:not(:root)` nie obejmuje drzewa cienia ani pseudo-elementów — jak wyżej (Decyzja 4, dowód na żywo w E2E); sufit low.
  - `[low]` `[reject]` edge: kółko nad zagnieżdżonym kontenerem przewija stronę zamiast tylko budzić — ryzyko jest w AD („Ryzyka przyjęte”: pierwsze kółko budzi kursor), a zmiana reguły zdarzeń nie należy do wpisu.
  - `[false]` `[reject]` edge (claim): zaczep przy otwarciu następuje dopiero przy kolejnym zdarzeniu — plan i macierz mówią „przy pierwszym przeliczeniu (zmiana wiersza, klawisz, zdarzenie myszy)”; AD tego nie obiecuje inaczej.
  - `[low]` `[reject]` edge (claim): sformułowanie „tylko budzi kursor” przy kółku — wording AD, nie kod; poza zakresem poprawek.
  - `[medium]` `[patch]` gap: brak testu i ponowienia zwolnienia po porażce, gdy kursor jest poza oknem — jak wiersz medium (jedna przyczyna), test dodany.
  - `[false]` `[reject]` gap: komentarz „clip engages in the same event” w teście rogu — w tym teście pomiar nie ma wcięcia (`ClipWindowState` bez `CornerInset`), więc narożnik leży w clipie i komentarz jest prawdziwy.
  - `[low]` `[reject]` gap: test „strona nadpisała adoptedStyleSheets przy otwartej OSK” utrwala brak arkusza do następnego zdarzenia — to zgodne z wierszem macierzy (dopisanie przy następnej zmianie), opis w teście jest dokładny.
  - `[low]` `[reject]` gap: testy źródła pilnują tekstu, a nie położenia kursora — dowód zachowania to rekordy `drift` żywych kontroli (etap E2E); test źródła jest wymaganiem AC7.
  - `[low]` `[reject]` gap: `hitAt` wyłącza też cudze arkusze z `pointer-events` na czas jednego synchronicznego trafienia — skutek ograniczony do jednej sondy, bez renderowania w tym czasie (Decyzja 5).
## Design Notes

**Maszyna i stan:**
- UM760 (MEDIASTATION / F7BSI / EliteMini Series), komenda z AGENTS.md uruchomiona w sesji Plan 8.23.
- Gałąź `ticket/8.23-otwarcie-klawiatury-nie-przesuwa-kursora-a-zamkniecie-nie-odsuwa`, HEAD `5cb3779`; 8.21 i 8.22 scalone, decyzja Winstona `7c04ee0`.
- Plan powstał z odczytu kodu, bez żywych przebiegów.

**Decyzje (2026-11-15 (auto), plan 8.23):**
1. **Punkt zaczepu.**
   - W callbacku `pt` (`eventPoint`), poza nim `readCursor`, jak w AD-8.
   - Brak szwu albo porażka odczytu nie dają zaczepu. To strona bezpieczna: mysz nie jest uwięziona, a bramka kliku i tak działa.
2. **Zaczep trwa, dopóki gate trzyma clip** (`Current` ≠ null), bo AD każe clipowi iść za oknem.
   - Odczep daje każda utrata clipu w odcinku: zwolnienie, porażka i clip podmieniony przez inny proces.
   - Ostatni przypadek AD wymienia tylko pośrednio („Jedyny ruch kursora od clipu zostaje…”, „`ClipCursor` nie może przesunąć kursora”). Ponowne założenie przy kursorze, który w tym czasie wyszedł, byłoby drugim ruchem kursora, a zdanie z 8.6 „clip wraca przy następnym zdarzeniu” zmienia się na „gdy kursor jest w środku”.
   - To wykonanie kierunku, więc budowa zapisuje je w AD jako „Zmiana AD w budowie”.
3. **`ClickGate`** to zmierzony prostokąt w ważnym wierszu `osk` przy foreground zarządzanym, niezależnie od zaczepu i od wyniku `ClipCursor`, zgodnie z dosłownym brzmieniem AD.
   - Gasi go wyjście z `osk`, obce okno, porażka i nieważność pomiaru oraz `ForceRelease`.
   - Dziś `FailApply` gasi bramkę. Po zmianie bramka zostaje i to jest zmiana asercji do listy.
4. **Selektor arkusza `:not(:root)`.** Trafienie przy włączonym arkuszu to `html`, więc zaufane zdarzenia dochodzą do `window`. Arkusz dokumentu nie wchodzi do shadow DOM, ale `pointer-events` dziedziczy się od hosta. Przyjęte.
5. **Kontrole czytają stronę przy wyłączonym arkuszu.**
   - `elementFromPoint` zna `pointer-events`, więc kontrola wyłącza arkusze strony na czas jednego synchronicznego wyrażenia i przywraca je w `finally`.
   - Stan strony się nie zmienia, a `pointerSheetOn` jest dowodem mechanizmu.
   - Rozpoznanie po treści `pointer-events` wiąże kontrolę z runtime. Opisane w komentarzu kontroli.
6. **Numeracja kroków:**
   - ticket mówi o „krokach 4 i 6”, a AD o „4, 6 i 7”;
   - w skrypcie kursor po zamknięciu jest w kroku 7, Home w kroku 6, a Back w kroku 5;
   - plan mierzy drift we wszystkich trzech;
   - Gotowe, Back i Home biegną na żywo;
   - `Keyboard`, `textFocusLost`, siatka wyjść, `moonlight` i `native` pokrywa `dotnet test`. E2E zapisuje je jako gałęzie bez przebiegu na żywo.
7. **`risk` podniesione z `medium` do `high`**, bo zmiana dotyka:
   - bramki w każdym zdarzeniu `WH_MOUSE_LL`;
   - wspólnego stanu 8.15, 8.18, 8.20 i 8.22;
   - całej myszy w Netflixie (warunek `blocked`);
   - dwóch żywych bramek.
8. **`followup_review_recommended: true`** zgodnie z decyzją Sofii z Notes ticketu: niezależny przegląd przed scaleniem (A14).
9. **Lista zmienionych asercji** jest w Code Map, a końcowa wersja w Implementation Notes. Ta skill nie pisze do pliku ticketu ani do `tickets.toml`. Opis wpisu ma już podsumowanie Winstona.
10. **Brief ticketu ma na końcu nieaktualny akapit** („Pause measurement does NOT run… ends blocked”). Wygrywa decyzja użytkownika z tego samego briefu: `check-netflix-pause.ps1` biegnie dokładnie raz, w E2E, z krokiem 9b wyłączonym (DW-230).
11. **8.24 (DW-289) bez zmiany kodu:** dowodem są rekordy `cursor-still-home-<i>` z kroku 6.

## Verification

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- expected: kod 0, bez nowych ostrzeżeń.
- `dotnet test MediaStation.slnx` -- expected: kod 0; FAIL z zadania 1 i mutacja zapisane w Implementation Notes. Gdy test pada przy scalaniu, zapisać nazwę testu i 3 powtórzenia.
- W `web/`: `npm run contracts`, potem `npm run typecheck` i `npm test` (`vitest run`) -- expected: kod 0. `npm ci` tylko przy zmianie lockfile.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1` i `tools/check-checks-module.ps1`, oraz to samo przez `pwsh -NoProfile -File` -- expected: kod 0.
- Parser AST `tools/check-osk-netflix.ps1`, `tools/check-netflix-dpad.ps1` i `tools/check-netflix-dpad/page-expressions.ps1` w `powershell -NoProfile` i `pwsh -NoProfile` -- expected: 0 błędów.
- `git grep -n SetCursorPos -- src` -- expected: puste.
- E2E (fp-e2e stage), bez operacji zasilania i ekranu, port CDP 9224, bez dodatkowych OK na koncie:
  - **Przygotowanie:**
    - `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` (bundle strony buduje target `BuildWeb`);
    - pilot odłożony, mysz w spoczynku (A9, DW-268);
    - Edge z profilem `netflix` bez `MediaStation.exe` to sierota: sprawdzić, zamknąć, zapisać.
  - **`check-osk-netflix.ps1`**, raz na próbę -- expected:
    - kod 0;
    - rekordy `cursor-open`, `cursor-engage`, `cursor-clip`, `clip-reengage`, `cursor-still-*`, `cursor-after-*` (drift 0, `previewOpen` false, `cardHovered` false, `pointerSheetOn` true, `cursorHandleZero` true), `reopen-open-back`, `reopen-click-done` (`pageClicks 0`, `closed 0`, `open` true), `results-corner-*` (8.22) i `preview-control` (`wakeSeen`, `hovered`, `previewOpen` true);
    - zero `oskWindowActivated`.
  - **`check-netflix-dpad.ps1`**, raz na próbę -- expected:
    - kod 0 (kroki 1-17);
    - krok 9 to żywy dowód, że zaufany ruch dociera do `window` przy włączonym arkuszu;
    - krok 14 to znana niestabilność czasu: przy pojedynczym chybieniu blisko limitu jedno ponowienie;
    - krok 13 tylko jako DW-262 z nazwą;
    - „nie dotyczy” tylko z przyczyn spoza kodu.
  - **`check-netflix-pause.ps1`** (decyzja użytkownika 2026-11-15) -- DOKŁADNIE JEDEN przebieg w tym wpisie, w pierwszej próbie E2E:
    - krok 9b jest wyłączony z werdyktu jako znany czerwony (DW-230). Skrypt nie ma przełącznika, więc wyłączenie jest jawne, jak w planie 8.4;
    - werdykt: każdy problem przebiegu leży w kroku 9b, inaczej `fail`;
    - pozycje przesunięte przez kontrolę zostają (DW-168);
    - wynik i katalog dowodów idą do `## E2E checks`;
    - druga próba E2E (po przeglądzie albo Dev #2) nie uruchamia jej bez nowej decyzji użytkownika.
  - **Żywa ścieżka (R4-F2, R4-F3):** kursor rusza się przez wstrzyknięty ruch względny i bezwzględny, jak żyroskop, z prawdziwym hookiem, clipem, oknem i stroną.
  - **Gałęzie bez przebiegu na żywo**, zapisane jawnie w E2E:
    - zamknięcie przez `Keyboard`, `textFocusLost` i siatkę wyjść;
    - `moonlight` i `native`;
    - porażka `ClipCursor` i odczytu kursora;
    - prostokąt nieważny (DW-284);
    - ruch pilota `source=remote`;
    - `previewBranchLive false` z 8.22.
  - **Warunek `blocked`:** `preview-control` z `wakeSeen` false albo krok 9 `check-netflix-dpad` z kursorem, który się nie pokazuje, przy przyczynie w arkuszu.

## Auto Run Result

Etap planowania (2026-11-15, sesja Plan 8.23, `bmad-build-auto`, route full): status `ready-for-dev` (halt after planning).
- Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), HEAD `5cb3779d3913bfc35addba2a3d78ff7b63752f52`. Drzewo czyste przed planem.
- `risk` podniesione z `medium` do `high` (Design Notes 7), a `followup_review_recommended: true` (Design Notes 8).
- Plan powstał z odczytu kodu przez czterech subagentów Explore (C# produktu, testy C#, PageRuntime, kontrole) i z własnego odczytu kroku 7 `check-osk-netflix.ps1`, kroków 9 i 10 `check-netflix-dpad` i `runtime.ts`. Bez żywych przebiegów.
- Ustalenia, których nie ma w decyzji Winstona:
  - arkusz `pointer-events` psuje odczyt `elementFromPoint` w obu kontrolach (`Get-CssPointFacts`, `ringOnTop` kroku 11 D-pada), więc kontrole czytają stronę przy chwilowo wyłączonym arkuszu (Design Notes 5);
  - odczep przy clipie podmienionym przez inny proces (Design Notes 2);
  - `ClickGate` zostaje przy porażce `ClipCursor` (Design Notes 3).

Etap budowy (2026-11-15, sesja Dev 8.23, `bmad-build-auto`, route full): status `built`.
- Zmiana: produkt nie rusza kursora (bez `SetCursorPos`, odsunięcia, przywrócenia i odroczenia); clip zaczepia tylko z kursorem w zwężonym prostokącie (`pt` w hooku, `GetCursorPos` poza nim), clip podmieniony przez inny proces jest zapominany bez `ClipCursor(NULL)`, a `ClickGate` to zmierzony prostokąt okna także bez zaczepu i przy porażce `ClipCursor`. PageRuntime ma drugi arkusz `:not(:root) { pointer-events: none !important; }` przy ukrytym kursorze i przez całe `osk{active:true}` (uchwyt `IdleCursor.osk`). Kontrole `check-osk-netflix.ps1` i `check-netflix-dpad/page-expressions.ps1` mierzą `drift` 0 i czytają stronę przy wyłączonych arkuszach.
- Pliki: `ClipCursorGate.cs`, `PointerInput.cs`, `InputHub.cs`, `InputRoutingState.cs`, dwa `NativeMethods.txt` (kod); `ClipCursorGateTests.cs`, `PointerInputTests.cs`, `OrchestratorOskTests.cs`, `OskWindowCornerClickTests.cs`, `OskWindowCornerHoverTests.cs` (testy C#); `idle-cursor.ts`, `runtime.ts` i ich testy (strona); `check-osk-netflix.ps1`, `page-expressions.ps1` (kontrole); AD-8, AD-9, AD-6, `.memlog.md`, `deferred-work.md` (dokumenty).
- Przegląd (4 soczewki): 25 findings; patche: 8 wierszy (1 przyczyna medium, trzy zgłoszenia: nieponowione zwolnienie po porażce, oraz 5 low: komentarz kontroli, usterki skryptu, formatowanie, tytuły testów, nawiasy w AD), odroczonych 0, odrzuconych 17 (każdy z uzasadnieniem w `## Review Triage Log`).
- Follow-up review recommended: `true` (decyzja Sofii z Notes ticketu, A14 retro). Nazwane ryzyko niezweryfikowane: kroki 4.0, 4.5, 7 i `preview-control` w `check-osk-netflix.ps1` przeszły tylko parser AST, bez przebiegu na żywo; zaufane zdarzenia myszy muszą dotrzeć do `window` przy włączonym arkuszu (`wakeSeen`), a `cursorHandleZero` po `cursor: none` nie był mierzony. Patche: 3 wiersze medium (jedna przyczyna), 5 low.
- Weryfikacja (UM760): `dotnet build MediaStation.slnx -c Release` 0 ostrzeżeń i błędów; `dotnet test MediaStation.slnx -c Release` 3876 testów, 0 niepowodzeń; `web/`: `npm run contracts`, `typecheck` kod 0, `vitest run` 52 pliki i 2007 testów bez niepowodzeń; `check-run-entries.ps1`, `check-checks-module.ps1` kod 0 w `powershell` i `pwsh`; parser AST trzech skryptów 0 błędów w obu; `git grep -n SetCursorPos -- src` puste. FAIL teorii na `5cb3779` (5 testów) i mutacja zaczepu (21 testów) w Implementation Notes. Kontroli na żywo i `check-netflix-pause.ps1` nie uruchamiano (etap E2E).
- Ryzyka resztkowe: jak wyżej (E2E może wymagać poprawek skryptu); kursor przy otwarciu w paśmie `d` nie zaczepia clipu, dopóki nie wejdzie do zwężonego prostokąta (zgodnie z AD); wywołanie „kółko nad zagnieżdżonym kontenerem przy ukrytym kursorze” przewija stronę (ryzyko przyjęte w AD).

Dev #2 (2026-11-15, sesja Dev 8.23 #2, `bmad-build-auto`, route full): status `built`, `followup_review_recommended: true`.
- Przyczyna ponownej budowy: próba 1 E2E, `check-osk-netflix.ps1` VERDICT FAIL (12 problemów w kroku 7). Obie przyczyny leżały w kontroli, nie w produkcie: (a) runda `back` pchała kursor do rogów bez zaczepu (kontrola wciąż zakładała clip z otwarcia), teraz najpierw ruch na środek okna i zaczep `1..max`; (b) pętla `preview-control` robiła ruchy po 1 px, które nie docierają do strony (0,5 px CSS), więc `:hover` nie wracał, a zegar 3 s znów ukrywał kursor; teraz ruchy po 4 px.
- Przy okazji: poprawka `page-expressions.ps1` (`document.adoptedStyleSheets || []`), bo 9 testów `check-title-walk` w `web/` padało w jsdom (z 30af6c6).
- Wynik na żywo: drugi przebieg diagnostyczny `check-osk-netflix.ps1` VERDICT PASS, kod 0 (zob. Implementation Notes, „Dev #2”). `dotnet test` 3876 bez niepowodzeń, `vitest` 2007 bez niepowodzeń, parser AST w `powershell` i `pwsh` 0 błędów.
- Do etapu E2E: powtórka na końcowym HEAD (A14) zmienionych `check-osk-netflix.ps1` i `page-expressions.ps1`, czyli `check-osk-netflix.ps1` i `check-netflix-dpad.ps1`, bez `check-netflix-pause.ps1` (zgoda użytkownika dotyczy jednego przebiegu). Kod `src/` i `web/` bez zmian względem `0376a62`, więc przeglądu nie trzeba powtarzać dla kodu produktu; zmieniły się tylko kontrole.

## E2E checks

### Attempt 2

- Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series, komenda z AGENTS.md). HEAD `3e87882570326af227fa25235d349d5c85551806`. Czas: 2026-11-15, 18:33-18:50 (czas lokalny; znaczniki skryptów w UTC 17:33-17:50). Pilot odłożony, mysz w spoczynku (A9, DW-268). Sierota: przed startem nie było Edge z profilem `netflix` ani `MediaStation.exe` (jedyny Edge to proces tła użytkownika `--no-startup-window`, nietknięty); po przebiegach też brak.
- Build: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` z HEAD: kod 0 (bundle strony zbudowany).

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Kursor stoi przy otwarciu i zamknięciu OSK, zaczep tylko z kursorem w środku (AC2), klik poza oknem połknięty (AC4), arkusz najechania i podgląd (AC3), 8.22 rogi | `check-osk-netflix.ps1` (raz) | **pass**, kod 0, VERDICT PASS | `%LOCALAPPDATA%\MediaStation\logs\osk-netflix-evidence-20261115-173341`, `measurements.jsonl`, wyjście `%TEMP%\8.23-e2e2-osk.txt` |
| Zaufany mousemove dociera do `window` przy włączonym arkuszu `pointer-events`; D-pad bez regresji (krok 9 kursor, krok 11 `ringOnTop` z poprawką `hit`) | `check-netflix-dpad.ps1` (raz) | **pass**, kod 0, kroki 1-17, VERDICT PASS; krok 14 bez ponowienia | `netflix-dpad-evidence-20261115-173842`, `%TEMP%\8.23-e2e2-dpad.txt` |
| Pauza Netflixa bez regresji po zmianie myszy/kursora (jedyny przebieg z decyzji użytkownika 2026-11-15, krok 9b wyłączony z werdyktu) | `check-netflix-pause.ps1` (raz) | **pass**, kod 0, VERDICT PASS (krok 9b też zielony, więc wyłączenie nie było potrzebne) | `netflix-pause-evidence-20261115-174456`, `%TEMP%\8.23-e2e2-pause.txt` |

Szczegóły `check-osk-netflix.ps1` (rekordy `measurements.jsonl` i wyjście):
- Drift 0 px: `cursor-open` (2,2), `cursor-band` (224,1720, pasmo `d`: bez zaczepu), `cursor-engage` (1920,1720), `cursor-still-click-outside`, `cursor-still-back`, `cursor-still-home-1/2/3` (dowód 8.24, DW-289: kursor 237,1401 bez ruchu po każdym Home), `cursor-still-open-done`, `cursor-still-reopen-done`, `cursor-still-reopen-click-done`, `cursor-still-reopen-back-done`, `cursor-still-open-back`, `cursor-still-reopen-back-back`, `reopen-open-back`.
- Zaczep: `cursor-clip` okno [224,1388,3616,2052], clip [237,1401,3603,2039], wcięcie 13, `insetOk` true, `cornersOnKeyboard` true; `clip-reengage` `clipRestored` true (po ruchu na środek, nie wcześniej); `results-back`: „clip engaged True, inset 1..max True”.
- Rogi 8.22 (runda `back`): 4 × `reached` true, `on the keyboard` true, `page moves 0`, `preview open False`, karta pod rogiem okna True (`previewBranchLive` na tym przebiegu: tak).
- Po zamknięciu (`cursor-after-done`, `cursor-after-back`): drift 0, `cardHovered` false, `pointerSheetOn` true, `previewOpen` false, `cursorHandleZero` true; `inKeyboard`/`inCard` true (tylko zapis).
- `reopen-click-done`: klik w punkcie kontroli po otwarciu: `page events 0, field ended 0, keyboard closed 0, open True`.
- Kontrola dodatnia `preview-control`: `wakeSeen` true (trace: dwa zaufane mousemove w `window`), `pointerSheetOn` false, `cursorHandleZero` false, `cardHovered` true, `previewOpen` true po 1,9 s. Warunek `blocked` z Never (zaufane zdarzenia nie docierają do `window` przy arkuszu) nie wystąpił: **zweryfikowane na żywo**.
- `oskWindowActivated` 0 (rekord `end-log`); warn/error przebiegu: tylko `appIconMissing` x1. Zrzuty obejrzane nie były potrzebne do kryteriów wizualnych (kryteria są pomiarowe); ścieżki: `results-preview-control.png`, `results-back-cursor-after.png`, `results-done-cursor-after.png`, `osk-cursor-corners.png` w folderze dowodów.
- `check-netflix-dpad.ps1`: krok 9 `cursor: still 0, after a move 65567, still again 0` (kursor budzi się po ruchu przy włączonym arkuszu), krok 10 mysz otwiera kartę, krok 11 `ringOnTop` bez zmian asercji, krok 13 PASS (DW-262 nie wystąpił), krok 15 `not applicable, no -EpisodePrompts`.
- `check-netflix-pause.ps1`: jedyny przebieg w tym wpisie; pozycje przesunięte przez kontrolę zostają (DW-168).

Gałęzie bez przebiegu na żywo (jawnie): zamknięcie przez `Keyboard`, `textFocusLost` i siatkę wyjść (pokrywa `dotnet test`); `moonlight` i `native`; porażka `ClipCursor` i odczytu kursora; prostokąt nieważny (DW-284); ruch pilota `source=remote`. Żywa ścieżka (wstrzyknięty ruch względny i bezwzględny, prawdziwy hook, clip, okno, strona): przeszła. Zamknięcia Gotowe, Back i Home przeszły na żywo.

E2E verdict: pass

## Independent review

Przegląd niezależny (2026-11-15, sesja Review 8.23, `bmad-review`, pełny: soczewki adversarial, edge-case-hunter, verification-gap; równolegle, każda tylko z diffem `master...HEAD` na HEAD `d7d2e60`, plan jako `claims` tylko dla edge-case). Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series, komenda z AGENTS.md). `also_consider`: kontrole na żywo przeszły w dev #1 tylko parser, potem na żywo w E2E. Własna sekcja przeglądu planu (`## Review Triage Log`) nie była podstawą triage.

Wynik: 21 findings (adversarial 14, edge-case 6, verification-gap 1); patch 2, defer 8 (5 wpisów DW-294..DW-298), reject 11.

Triage (2026-11-15 (auto)):
- `[patch]` gap: `hitAt` w `$StateTemplate` (`page-expressions.ps1`) wyłącza arkusze `pointer-events` na jedno trafienie i przywraca je w `finally`, ale test `check-title-walk` podstawiał `elementFromPoint = () => null` bez arkuszy, więc ani wyłączenie, ani przywrócenie nie było sprawdzone. Dodane dwa testy w `web/page/drivers/netflix/check-title-walk.test.ts`: arkusz najechania wyłączony tylko na czas trafienia i włączony potem, arkusz kursora i arkusz już wyłączony nietknięte, `ringOnTop` true; przywrócenie także przy wyjątku z trafienia. Mutacja (usunięte przywrócenie w `finally`): oba testy FAIL, plik kontroli przywrócony `git checkout`.
- `[patch]` adversarial: test clipu podmienionego przez inny proces stawiał kursor poza obcym clipem (stan fizycznie niemożliwy), a przypadek realny nie był sprawdzony. Dodany `A_foreign_clip_that_holds_the_cursor_inside_the_window_is_replaced_by_ours_in_the_same_call` (`ClipCursorGateTests.cs`): obcy clip nachodzi na okno, kursor w obu, w tym samym wywołaniu `read`, `clip`, `Current` = okno. Utrwala zachowanie sprzed 8.23 (reguła zaczepu, `ClipCursor` nie rusza kursora, który już jest w środku); zmiana tej reguły należałaby do Winstona.
- `[defer]` edge-case: `_failing` zostaje `true` po porażce pomiaru i udanym pomiarze bez zaczepu, więc następna porażka nie daje wpisu → DW-294 (z adversarial niżej). Poprawka wymaga osobnych flag porażki pomiaru i `ClipCursor`, a zmiana `src/` wymusza powtórkę E2E dla gałęzi bez żywego przebiegu; skutek tylko w logu.
- `[defer]` adversarial: `FailApply` pomija wynik `ClipCursor(NULL)` i przy trwałej porażce ponawia `ClipCursor` przy każdym zdarzeniu w oknie → DW-294; kod `FailApply` bez zmian względem `master`.
- `[defer]` adversarial: kółko z kursorem poza oknem w `osk` przechodzi do strony i przewija wyniki pod klawiaturą → DW-295 (Winston; plan zabrania zmiany `InputPolicy.OnPointer`).
- `[defer]` adversarial: po zamknięciu drugi zaufany ruch o dowolną odległość budzi arkusze, także drganie żyroskopu → DW-296 (odbiór UM760, Winston, Sally; `source=remote` bez przebiegu na żywo).
- `[defer]` adversarial ×2: EXPERIENCE → Pointer i A22 nieaktualne po 8.23 (zaczep warunkowy, pierwszy klik po bezruchu tylko budzi) → DW-297 (Sally; plan zabrania edycji EXPERIENCE).
- `[defer]` edge-case ×2: `cursor-band` nie sprawdza, że kursor stoi w pasie wcięcia (w E2E stał: 224 przy `rect.Left` 224, wcięcie 13), a `reopen-open-back` wymaga zaczepu bez `Test-InRect` w ponownie otwartym oknie → DW-298 (kontrole; przebieg E2E był ważny, a zmiana `tools/check-*` wymusza powtórkę E2E).
- `[reject]` adversarial + edge-case (claim): zaczepiony clip idzie za oknem bez sprawdzenia punktu i może przesunąć kursor przy zmianie prostokąta lub wcięcia — to jawny wyjątek AD-8 i intent-contract („zaczepiony clip, który maleje z oknem”); okno OSK zmienia prostokąt tylko z rzędem wariantów.
- `[reject]` adversarial: obcy clip jest nadpisywany zaraz po `Forget`, gdy kursor jest w środku — zachowanie sprzed 8.23 i reguła zaczepu z Design Notes 2; komentarz kodu („engages again only when the cursor is inside”) jest prawdziwy. Teraz utrwalone testem (patch wyżej).
- `[reject]` edge-case + edge-case (claim): pierwszy klik albo kółko przy ukrytym kursorze trafia w `html`, a podgląd pod nieruchomą myszą zwija się po 3 s — ryzyko przyjęte w AD-8 („Ryzyka przyjęte”); to samo zgłoszenie adversarial z brakiem opisu w EXPERIENCE poszło do DW-297.
- `[reject]` adversarial: zamknięcie zawsze chowa kursor, także po kliku „Gotowe” myszą — reguła AD-8 i Implementation Notes (ukrycie z trzymanym arkuszem po `osk{false}`), nie usterka budowy.
- `[reject]` adversarial: klawisz przy kursorze stojącym w oknie zaczepia clip przez `GetCursorPos` — AD-8 wprost („poza callbackiem z `GetCursorPos`”, „przy pierwszym przeliczeniu: zmiana wiersza, klawisz, zdarzenie myszy”); `ClipCursor` nie rusza kursora, a uwięzienie w oknie w `osk` to R5.
- `[reject]` adversarial: `:not(:root)` nie obejmuje shadow DOM z `pointer-events: auto !important` ani ramek — Design Notes 4, dowód na żywo (`preview-control`, `cursor-after-*` z `cardHovered` false) w E2E próba 2.
- `[reject]` adversarial: kontrole rozpoznają arkusze runtime po podciągu `pointer-events` — Design Notes 5, opisane w komentarzu kontroli; zachowanie sondy jest teraz pod testem (patch wyżej).
- `[reject]` adversarial: brak testu przeciw powrotowi `SetCursorPos` — istnieje `The_product_source_never_calls_SetCursorPos_and_does_not_import_it` (`PointerInputTests.cs:466`, AC7), sprawdza kod i `NativeMethods.txt`.
- `[reject]` adversarial: gałęzie bez żywego przebiegu (żyroskop, `Keyboard`, Moonlight/native) i jeden przebieg kontroli — sekcja `## E2E checks` zapisuje je jawnie, jak wymaga brief ticketu; ryzyko żyroskopu po zamknięciu jest w DW-296.

Weryfikacja po patchach (UM760, na drzewie z patchami):
- `dotnet build MediaStation.slnx -c Release`: 0 ostrzeżeń. `dotnet test MediaStation.slnx`: 3877 testów (3876 przed przeglądem + 1 nowy), 0 niepowodzeń; filtr `ClipCursorGateTests` 82/82.
- `web/`: `npm run contracts` kod 0, `npm run typecheck` kod 0, `npm test` (`vitest run`) 52 pliki, 2009 testów (2007 + 2 nowe), 0 niepowodzeń. Mutacja `hitAt` (bez przywrócenia w `finally`): 2 nowe testy FAIL.
- `tools/check-run-entries.ps1` i `tools/check-checks-module.ps1`: kod 0 w `powershell -NoProfile` i `pwsh -NoProfile`. Parser AST `check-osk-netflix.ps1`, `check-netflix-dpad.ps1`, `check-netflix-dpad/page-expressions.ps1`: 0 błędów w obu.
- `git grep -n SetCursorPos -- src`: puste (verify AC7).
- Wcześniej w tej sesji, przed patchami: `dotnet test` 3876/3876, `vitest` 2007/2007 (stan HEAD `d7d2e60`). Pierwsze `npm run contracts` padło na blokadzie pliku `MediaStation.Core.Tests.exe` przez równoległy `dotnet test` tej sesji (MSB3027), powtórzone po nim: kod 0.

Zmienione ścieżki przeglądu: `tests/MediaStation.Core.Tests/ClipCursorGateTests.cs`, `web/page/drivers/netflix/check-title-walk.test.ts` (tylko test), `deferred-work.md`, ten plan. Bez zmian w kodzie produktu `src/`, w kodzie `web/` poza plikiem testu i w `tools/check-*`. Kontroli na żywo i `check-netflix-pause.ps1` nie uruchamiano.
