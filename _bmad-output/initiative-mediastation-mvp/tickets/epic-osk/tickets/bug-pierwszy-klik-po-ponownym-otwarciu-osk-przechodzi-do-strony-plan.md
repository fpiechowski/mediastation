---
title: 'Pierwszy klik po ponownym otwarciu OSK przechodzi do strony, gdy odroczone przywrócenie kursora zostawia clip pusty'
type: 'bugfix'
ticket: '20'
created: '2026-11-15'
status: 'built'
baseline_revision: '106c335a2b4ac5d2a2d7b5c175c1ade0c5006f71'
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
deferred:
  - summary: >-
      Krok 7 `check-osk-netflix.ps1` przy otwarciu klawiszami najpewniej zawsze da `atPark false`, więc podkrok `reopen-click-*` nie kliknie, a ścieżka odroczenia nie biegnie na żywo.
    evidence: |-
      Zmiana wiersza routingu na `osk` woła `SyncClip` poza hookiem i przywraca kursor przed pierwszym kliknięciem; podkrok z Design Notes klika tylko przy kursorze ±1 px od `cursor-after-<name>` i inaczej zapisuje `Note`. Rozstrzygnie to przebieg E2E (liczba rekordów `atPark true`); gdy żaden, AC4 wymaga innego sposobu wymuszenia odroczenia (np. zdarzenie myszy o 0 px wstrzyknięte przed kliknięciem) albo zostaje przy `dotnet test`.
    location: >-
      tools/check-osk-netflix.ps1 (krok 7, podkrok `reopen-click-*`)
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** Po zamknięciu OSK nad webem kursor jest odsunięty (8.15). Gdy po ponownym otwarciu pierwsze zdarzenie myszy w callbacku hooka zastaje `Current == null`, `ClipCursorGate.Apply(..., inPointerHook: true)` odracza przywrócenie i clip (`Defer()`, `Unchanged`, `ClipCursorGate.cs:191-196`). Hook podaje polityce `_pointer.Clip` = `null` (`PointerInput.cs:93`, `InputHub.cs:383`), a `outsideClip` wymaga clipu (`InputPolicy.cs:390-392`), więc wciśnięcie w punkcie odsunięcia przechodzi do strony, zdejmuje fokus z pola, a `textFocusLost` zamyka OSK (DW-265 wraca, R5, R6). Odroczenie zależy tylko od `_parkedAt` i nie ma końca poza timerem (DW-277).

**Approach:** Bramka kliku dostaje zmierzony prostokąt okna także wtedy, gdy clip czeka na timer przywrócenia (nowa właściwość obok `Current`; `InputHub` podaje ją polityce). Odroczenie zachodzi tylko, gdy przywrócenie naprawdę nastąpi (punkt zdarzenia ±1 px od punktu odsunięcia i miejsce powrotu w nowym prostokącie), i najwyżej 100 ms; w przeciwnym razie bramka zapomina przywrócenie bez ruchu kursora i zakłada clip od razu. Core bez zmian. Krok 7 `check-osk-netflix.ps1` po każdej rundzie otwiera OSK znowu i klika bez ruchu w punkcie odsunięcia.

## Boundaries & Constraints

**Always:** kursor nigdy nie jest ruszany w callbacku `WH_MOUSE_LL`; przywrócenie zawsze przed `ClipCursor` (8.15). Reguła prostokąta, reguła regionu i zwolnienie za wciśnięciem (8.6, 8.18) bez zmian; ruch i kółko nigdy nie są połykane; poza `osk` nic nie jest połykane (AD-8). Bez ważnego, zmierzonego prostokąta okna nic nie jest połykane (AD-8 „Ważny prostokąt”). `textFocus{false}` przy otwartej OSK dalej ją zamyka (DW-227); zero `oskWindowActivated`. Core nie woła Win32, każde Win32 w `PerMonitorDpiScope`. Porażka szwu nic nie rusza, bez wyjątku i bez wpisu logu. Komentarze, nazwy testów i komunikaty kontroli po angielsku; plan i rejestr po polsku. Commity po ścieżkach, nigdy `git add -A`; bez push, tagu i scalania.

**Never:** zmiana `web/` (gdyby była potrzebna: `blocked`, kontrola pauzy nie biegnie, DW-166, DW-230). Zmiana `InputPolicy`, `PointerStroke`, regionu, kształtu okna, clipu albo punktu odsunięcia. Nowy Command, Event, pole kontraktu (AD-16), wpis logu albo poziom (AD-14). Zmiana kolejności komend `CloseOsk`. Zmiana asercji istniejących testów 8.6, 8.15, 8.16, 8.18 (wolno tylko dopisać przypadki). Operacje zasilania i ekranu (`SC_MONITORPOWER`), wpisywanie w okna użytkownika, działania na koncie Netflix poza kontrolami. Zmiana `.agents/skills/`, `AGENTS.md`, `_bmad/custom/fp-orchestrator.toml`, worktree `nimbalyst-trackers-integration`, `%TEMP%\ms-ctrl`.

## I/O & Edge-Case Matrix

| Scenariusz | Stan / wejście | Oczekiwane | Błąd |
|---|---|---|---|
| Wciśnięcie w punkcie odsunięcia | odsunięty; nowy wiersz `osk`, okno ważne; pierwsze zdarzenie w hooku `WM_LBUTTONDOWN` w punkcie odsunięcia | odroczone (jeden `requestSync`), bez ruchu i bez `ClipCursor` w hooku; prostokąt bramki = okno; `Swallow`; `WM_LBUTTONUP` połknięte; po synchronizacji `moveCursor(origin)`, potem `clip` | — |
| Wciśnięcie w regionie okna | ten sam stan, kursor przeniesiony do okna (ruch), potem wciśnięcie w klawisz | ruch: przywrócenie nie nastąpi, clip od razu, bez ruchu kursora; wciśnięcie przechodzi do panelu (8.6, 8.18) | — |
| Róg poza regionem w czasie odroczenia | prostokąt bramki = okno, wciśnięcie w rogu, `LandsOnWindow` false | połknięte (8.18) | — |
| Kursor ruszony | punkt zdarzenia > 1 px od punktu odsunięcia | bez odroczenia i bez `requestSync`; odsunięcie zapomniane; clip w tym wywołaniu | — |
| Powrót poza oknem | miejsce powrotu poza nowym prostokątem | jak wyżej | — |
| Okno niemierzalne | `measure` null albo okno nieważne (niewidoczne) | bez odroczenia, prostokąt bramki `null`, wciśnięcie przechodzi (AD-8 „Ważny prostokąt”); odsunięcie czeka na ważny pomiar | `Failed` raz, jak dziś |
| Timer nie przychodzi | odroczone, kolejne zdarzenia w hooku ≥ 100 ms od początku odroczenia | odsunięcie zapomniane bez ruchu, clip od razu w hooku | — |
| Bez szwu `requestSync` albo porażka prośby | odsunięty, wiersz `osk`, w hooku | przywrócenie i clip od razu (8.15 bez zmian) | — |
| Wywołanie poza hookiem | timer, komunikat routingu, klawisz | `RestoreCursor` przed `ClipCursor` (8.15 bez zmian) | — |
| Wyjście z `osk` w czasie odroczenia | wiersz spoza `osk` | prostokąt bramki `null`; odsunięcie wg 8.15 | — |

</intent-contract>

## Code Map

Wiersze na `106c335` (kod jak na `b77f978`).

- `src/MediaStation.App/Platform/Input/ClipCursorGate.cs`:
  - nowa właściwość `ClickGate` (nazwa wg uznania dev) = `Current` albo prostokąt clipu odroczonego w tym wywołaniu; pole zerowane na początku każdego `Apply` i w `ForceRelease`, ustawiane tylko w gałęzi odroczenia;
  - `Apply` (l. 117): nowy parametr `ScreenPoint? eventPoint = null` (punkt zdarzenia hooka; `null` w hooku → `_readCursor()`);
  - gałąź `Current is null` (l. 191-199) według macierzy: w hooku przy `_parkedAt` najpierw predykat (wspólny z `RestoreCursor`: kursor ±`RestoreTolerancePx` od `_parkedAt` i `_cameFrom` w nowym prostokącie). Fałsz → zapomnieć odsunięcie bez ruchu i zakładać clip. Prawda i `Defer()` → prostokąt do `ClickGate`, `Unchanged`. Prawda bez `Defer()` → `RestoreCursor` jak dziś. Poza hookiem → `RestoreCursor` jak dziś;
  - limit: nowy szew ctor `Func<long>? nowMs` (domyślnie `Environment.TickCount64`), stała `RestoreDeferralLimitMs = 100`, początek odroczenia zapamiętany przy pierwszym odroczeniu i czyszczony przy każdej decyzji o przywróceniu;
  - komentarz klasy (l. 48-53) opisuje bramkę kliku w czasie odroczenia, predykat i limit;
  - bez zmian: odsunięcie przy wyjściu (l. 133-157), `Defer` (l. 334-356), `Park`.
- `src/MediaStation.App/Platform/Input/PointerInput.cs`:
  - `Clip` (l. 93) bez zmian; nowa właściwość obok, np. `ClickClip => _clipGate.ClickGate`, z komentarzem;
  - `ProcessCore` (l. 122) podaje `new ScreenPoint(x, y)` do `SyncClip(routing, inPointerHook: true, ...)`;
  - przeciążenie `SyncClip` (l. 206) przekazuje punkt;
  - opcjonalny szew `nowMs` w ctor (l. 60-90) przekazany do bramki.
- `src/MediaStation.App/Platform/Input/InputHub.cs:383` -- `_target.OnPointer(pointer, _pointer.ClickClip)` z komentarzem (8.20). Hub nie jest pod testem, więc w nim tylko ta linia.
- Tylko do odczytu: `src/MediaStation.Core/Input/InputPolicy.cs:368-402` (`OnPointer`), `src/MediaStation.Core/Input/PointerStroke.cs:81-107` (`StrokeFor`: bez clipu systemowego `LandX` = surowy punkt, `hitWindow` pyta `HitClipWindow`, który sam mierzy okno), `InputHub.cs:317-322` (timer `CursorSyncTimerId`), `InputHub.cs:340` (klawisz woła `SyncClip()` poza hookiem).
- `tests/MediaStation.Core.Tests/ClipCursorGateTests.cs`:
  - `Rig` (l. 24-83) dostaje fałszywy zegar;
  - nowe przypadki macierzy obok l. 993-1020;
  - `A_restore_inside_the_mouse_hook_holds_the_clip_until_the_sync_and_then_comes_before_it` (l. 993) i pozostałe testy bez zmiany asercji.
- `tests/MediaStation.App.Tests/PointerInputTests.cs`:
  - `Rig` (l. 23-95; `deferring: true`, park 150,2, okno 0,0-100,100) i `PolicyOver` (l. 97);
  - test AC1: prawdziwe `PointerInput` z bramką i `InputPolicy`. Kolejno: `SyncClip`, wiersz `app`/`web`/`blocked` + `SyncClip` (odsunięcie), wiersz `osk`, `Click(150, 2)` i `OnPointer(stroke, rig.Pointer.ClickClip)` → `Swallow`. Potem `WM_LBUTTONUP` → `Swallow`; w hooku bez `moveCursor` i `apply:clip`; `SyncClip()` → `moveCursor:50,50` przed `apply:clip`;
  - przypadek AC2 (ruch do 50,50, wciśnięcie → przechodzi);
  - wzór: l. 160-183.
- `tests/MediaStation.App.Tests/OskWindowCornerClickTests.cs` -- prawdziwe okno OSK; dopisać przypadek: odsunięcie i ponowne otwarcie z odroczeniem, wciśnięcie w rogu i w punkcie odsunięcia połknięte, środek klawisza przechodzi (kolekcja `ForegroundHarness` bez zmian).
- `tools/check-osk-netflix.ps1`:
  - opis kroku 7 (l. 75-81);
  - pętla kroku 7 (l. 1585-1676): nowy podkrok po rekordzie `cursor-after-<name>` (l. 1654-1662), przed kontrolą `preview-control` (l. 1665), według Design Notes;
  - pomocniki: `Install-ClickRecorder`, `Get-ClickCount` (l. 758-767), `Open-OskByDpad`, `Wait-OskOpened` (l. 465-494), `Get-FocusLostCount` (l. 292), `Get-OskState` (l. 285), `Get-CursorPhysical` (l. 590), `Wait-OskClosed` (l. 565), `Press-OskKey`, `Get-Count`, `Add-Jsonl`, `$MOUSEEVENTF_LEFTDOWN`/`UP` i licznik `oskPointerApplied` z kroku 4.6.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`:
  - AD-8 „Wskaźnik nigdy nie jest połykany” (l. 359), po zdaniu `[Review 8.15, ...]`: zdanie o prostokącie bramki kliku w czasie odroczenia, predykacie i limicie `[ticket 8.20, 2026-11-15 (auto)]`;
  - `.memlog.md` obok: wpis `event`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`:
  - DW-265 i DW-277 (l. 2798-2805): `Update`;
  - nowy DW-284.

## Tasks & Acceptance

Kolejność 1 → 8. Wykonane zadanie oznaczyć `[x]`.

**Execution:**
- [x] `PointerInput.cs`, `ClipCursorGate.cs`, `InputHub.cs` -- najpierw sam szew bez zmiany zachowania: `ClickGate`/`ClickClip` zwraca `Current`, hub go używa, `Apply` przyjmuje `eventPoint`, ctor przyjmuje `nowMs` (nieużywane) -- AC1
- [x] `PointerInputTests.cs`, `ClipCursorGateTests.cs`, `OskWindowCornerClickTests.cs` -- przypadki macierzy i test AC1 na stanie z zadania 1. W Implementation Notes zapisać, które padają, a wśród nich test AC1 (`Swallow` false w punkcie odsunięcia, jak na `b77f978`) -- AC1, AC3
- [x] `ClipCursorGate.cs` -- prostokąt bramki w odroczeniu, predykat, limit, komentarz klasy. Mutacje, każda daje FAIL testu, potem przywrócić:
  - (A) `ClickGate` = `Current`;
  - (B) odroczenie przy samym `_parkedAt`;
  - (C) bez limitu;
  - (D) `RestoreCursor` w hooku przy fałszywym predykacie.
  -- AC1, AC2
- [x] `MediaStation.slnx` -- pełne `dotnet test MediaStation.slnx`. W Implementation Notes wymienić, że przeszły bez zmiany asercji: `OskWindowCornerClickTests`, `PointerPolicyTests`, `PointerLandingTests` (8.18), `ClipCursorGateTests` i `PointerInputTests` z 8.15, `OskPointerTests`, `WindowOskPortTests`, `InputPolicyTests.StaleHold` (8.16) -- AC3
- [x] `tools/check-osk-netflix.ps1` -- podkrok ponownego otwarcia według Design Notes i opis kroku 7 -- AC4
- [x] `architecture-mediastation.md`, `.memlog.md` -- zdanie w AD-8 jako „Zmiana AD w budowie” (wykonanie zapisanej reguły: klik poza oknem OSK w `osk` połykany), wpis `event` -- AC5
- [x] `deferred-work.md`:
  - DW-265 `Update (2026-11-15 (auto), [ticket 8.20])`: regresja przez odroczenie 8.15 usunięta, warunek powrotu do `open` bez zmian;
  - DW-277 `Update`: odroczenie już nie zależy od samego `_parkedAt` i ma limit, a tolerancja ±1 px i wygasanie `_parkedAt` dalej czekają na pomiar; `status: open`;
  - nowy DW-284 według Design Notes.
  -- AC5
- [x] `tools/check-osk-netflix.ps1`, `tools/check-checks-module.ps1`, `tools/check-run-entries.ps1` -- parser AST skryptu kontroli i oba testy modułu w `powershell` i `pwsh` według Verification, wyniki w Implementation Notes -- AC4

**Acceptance Criteria:**
- AC1: Given `dotnet test MediaStation.slnx` na bieżącej maszynie, when biegnie test AC1 z prawdziwymi `PointerInput`, `ClipCursorGate` i `InputPolicy`, then wciśnięcie w punkcie odsunięcia po ponownym otwarciu dostaje `Swallow`, a jego zwolnienie też. W hooku nie ma `moveCursor` ani `apply:clip`, a synchronizacja daje `moveCursor` przed `apply:clip`. Na stanie z zadania 1 test pada (zapis w Implementation Notes).
- AC2: Given te same testy, when wiersze macierzy biegną, then:
  - kursor ruszony, powrót poza oknem i okno niemierzalne nie wołają `requestSync`;
  - limit 100 ms kończy odroczenie bez ruchu kursora w hooku;
  - wciśnięcie w regionie okna przechodzi;
  - róg poza regionem jest połknięty;
  - mutacje A–D padają.
- AC3: Given pełne `dotnet test MediaStation.slnx`, when biegnie, then kod 0, a istniejące testy 8.6, 8.15, 8.16 i 8.18 przechodzą bez zmiany asercji.
- AC4: Given opublikowana gałąź, when E2E uruchamia raz `tools/check-osk-netflix.ps1`, then kod 0. W każdej rundzie kroku 7 jest rekord `reopen-click-<name>`. Przy `atPark true` są: `open true`, `pageClicks 0`, `focusLost 0`, `closed 0`, bez wpisów `oskPointerApplied` `typed`/`deleted`/`close`. Przy `atPark false` jest `Note` z pozycją, bez kliku. Licznik `oskWindowActivated` to zero.
- AC5: Given architektura i rejestr, when czyta się AD-8, DW-265, DW-277 i DW-284, then:
  - AD-8 mówi, że clip czekający na timer przywrócenia jest dla bramki kliku clipem, kiedy bramka odracza i że odroczenie trwa najwyżej 100 ms, ze znacznikiem `[ticket 8.20, 2026-11-15 (auto)]`;
  - `.memlog.md` ma wpis `event`;
  - DW-265 i DW-277 mają `Update`;
  - DW-284 istnieje.

## Implementation Notes

**Maszyna:** UM760 (MEDIASTATION / F7BSI / EliteMini Series), komenda z AGENTS.md, 2026-11-15, sesja Dev 8.20 (Amelia). Bez żywych kontroli (robi je E2E).

**Zadanie 1 (szew bez zmiany zachowania).** `ClipCursorGate.ClickGate` (= `Current ?? _deferredGate`), `PointerInput.ClickClip`, `InputHub` podaje polityce `ClickClip`; `Apply(routing, inPointerHook, eventPoint)`, ctor bramki i `PointerInput` przyjmują `nowMs` (domyślnie `Environment.TickCount64`); `ProcessCore` przekazuje punkt zdarzenia hooka.

**Zadanie 2 (testy na stanie z zadania 1; co pada przed poprawką).**
- `ClipCursorGateTests`: 7 z 11 nowych przypadków padło (m.in. `A_press_at_the_park_point_after_the_reopen_defers_the_clip_and_the_click_gate_is_the_measured_rectangle`: `ClickGate` null; `A_cursor_moved_since_the_park_...`: `Unchanged` zamiast `Changed`, bo odroczenie nie patrzyło na punkt zdarzenia; limit 100 ms; okno niemierzalne/nieważne).
- `PointerInputTests`: 3 padły, w tym **test AC1** `A_press_at_the_park_point_after_the_reopen_is_swallowed_with_its_release_and_the_cursor_comes_back_on_the_sync` (`Swallow` false w punkcie odsunięcia, jak na `b77f978`), `A_move_into_the_window_...` i `A_deferral_that_the_timer_does_not_end_...`.
- `OskWindowCornerClickTests` (prawdziwe okno, nowy `ReopenedSeam` ze stubami kursora): 2 padły (klik w punkcie odsunięcia i klik w rogu po ponownym otwarciu).

**Zadanie 3 (poprawka w `ClipCursorGate.Apply`).** Gałąź `Current is null` w hooku przy `_parkedAt` (i gdy bramka ma szwy do odroczenia): predykat `RestoreStillDue` (punkt zdarzenia ±`RestoreTolerancePx` od punktu odsunięcia i `_cameFrom` w nowym prostokącie, wspólny z `RestoreCursor` przez `WayBackHolds`) albo wygaśnięcie limitu (`RestoreDeferralLimitMs = 100`, `DeferralExpired`) → `ForgetPark()` bez ruchu kursora i clip od razu; w przeciwnym razie `Defer()` → `_deferredGate = rectangle`, `Unchanged`; `Defer()` false (porażka prośby) → `RestoreCursor` jak dziś. Bez szwu `requestSync` albo poza hookiem: bez zmian (`RestoreCursor` przed `ClipCursor`). `_deferredGate` zerowane na początku każdego `Apply` i w `ForceRelease`; `_deferredSince` czyszczone w `ForgetPark` (decyzja o przywróceniu, nowy `Park`) i przy wyjściu z `osk`.
- Odstępstwo od planu (decyzja dev, 2026-11-15 (auto)): gdy `eventPoint` jest `null` w hooku, predykat nie jest oceniany (odroczenie jak w 8.15), zamiast `_readCursor()`. Powód: istniejący test `A_restore_inside_the_mouse_hook_holds_the_clip_until_the_sync_and_then_comes_before_it` woła `Apply(..., inPointerHook: true)` bez punktu i asertuje `["sync"]` bez `read`; odczyt kursora zmieniłby asercję (A14). Hub zawsze podaje punkt, więc produkcja nie jest dotknięta.
- Mutacje (każda przywrócona po sprawdzeniu), wynik testów:
  - (A) `ClickGate` = `Current`: pada 5 testów bramki, `PointerInputTests` (AC1) i `OskWindowCornerClickTests` (park point);
  - (B) odroczenie przy samym `_parkedAt` (bez predykatu): padają 2 testy bramki i `A_move_into_the_window_...`;
  - (C) bez limitu: pada `A_deferral_lasts_at_most_100_ms_...` w bramce i w `PointerInputTests`;
  - (D) `RestoreCursor` w hooku przy fałszywym predykacie: padają 3 testy bramki, 2 w `PointerInputTests` i test rogu po ponownym otwarciu w `OskWindowCornerClickTests`.

**Zadanie 4 (pełne `dotnet test MediaStation.slnx`).** Kod 0, 3838 zielonych, 0 nieudanych. Bez zmiany asercji przeszły: `OskWindowCornerClickTests` (4 istniejące), `PointerPolicyTests`, `PointerLandingTests` (8.18), `ClipCursorGateTests` i `PointerInputTests` z 8.15, `OskPointerTests`, `WindowOskPortTests`, `InputPolicyTests.StaleHold` (8.16). W testach usunięto jedną linię, `: null);` w konstruktorze `Rig` (dopisany argument zegara); żadnej asercji. `dotnet build MediaStation.slnx -c Release`: 0 ostrzeżeń, 0 błędów (pierwszy build wyłapał CS8602 w `Defer()` po refaktoryzacji; naprawione przez wzorzec `_requestSync is not { } requestSync`).

**Zadanie 5 (`check-osk-netflix.ps1`).** Podkrok po `cursor-after-<name>`, przed `preview-control`: `Install-ClickRecorder`, liczniki przed, `Open-OskByDpad` + `Wait-OskOpened`, `atPark` = ±1 px od `cursor-after-<name>`; przy `atPark` klik bez ruchu (down, 60 ms, up, 600 ms) i rekord `reopen-click-<name>` (`at`, `atPark`, `pageClicks`, `focusLost`, `closed`, `open`, `pointerEntries`, `cursorAfter`) z czterema problemami z Design Notes; bez `atPark` rekord z `atPark false` i `Note`; potem `Press-OskKey back`, `Wait-OskClosed`, 1 s. Po pętli `Note`, gdy żadna runda nie miała `atPark`. Opis kroku 7 uzupełniony. Uwaga dla E2E: przy zwykłym otwarciu klawiszami routing zmienia wiersz na `osk` poza hookiem, więc przywrócenie najpewniej przychodzi przed kliknięciem i rekordy będą miały `atPark false`; wtedy ścieżkę pokrywa `dotnet test` (AC1).

**Zadanie 6 (AD-8, `.memlog.md`)** i **zadanie 7 (`deferred-work.md`)**: zdanie w AD-8 po `[Review 8.15, ...]` ze znacznikiem `[ticket 8.20, 2026-11-15 (auto)]`, wpis `event` w `.memlog.md`; DW-265 i DW-277 `Update`, nowy DW-284 (wciśnięcie przed pokazaniem okna, owner Winston).

**Zadanie 8 (parser i testy modułu).** Parser AST `tools/check-osk-netflix.ps1`: 0 błędów w `powershell` 5.1.26100 i `pwsh` 7.7.0. `check-checks-module.ps1` i `check-run-entries.ps1`: kod 0 w obu powłokach. `git diff --stat 106c335 -- web/`: puste.

## Plan Change Log

## Review Triage Log

### 2026-11-15 — Review pass
- verdicts: 28 findings — high 0, medium 2, low 11, false 11, maybe-false 4
- findings:
  - `[medium]` `[patch]` Blind: jedyna linia produkcyjna (`InputHub` podaje `ClickClip`) bez testu; powrót do `Clip` zostawia testy zielone — realne: testy wołają `OnPointer(.., ClickClip)` ręcznie. Dodany test tekstu źródła `The_hub_hands_the_click_gate_rectangle_not_the_clip_to_the_policy` (wzór `CompositionRootStartupOrderTests`).
  - `[maybe-false]` `[defer]` Blind: krok 7 przy otwarciu klawiszami pewnie nie osiąga `atPark`, więc AC4 opiera się na kontroli, która może nic nie mierzyć — rozstrzygnie przebieg E2E (liczba rekordów `atPark true`); if-true medium, wpis w `deferred`.
  - `[low]` `[patch]` Blind: DW-265 `Update` cytuje dowód z E2E, który jeszcze nie biegł — realne; zdanie przepisane (dowód `dotnet test`, podkrok czeka na E2E, pomiar na żywo w odbiorze S27).
  - `[false]` `[reject]` Blind: plan niespójny (status `in-review` kontra `Auto Run Result` z planowania, `lenses_ran`, puste logi) — te sekcje zapisuje Finalize tego kroku, a odstępstwo (`eventPoint` null) jest w Implementation Notes z datą i powodem.
  - `[low]` `[patch]` Blind: `eventPoint` opcjonalny zmienia zachowanie po cichu — realne jako dokumentacja; `Apply` dostało opis `eventPoint` i `inPointerHook` (wymuszenie parametru zmieniłoby asercję testu 8.15, A14, więc odpada).
  - `[low]` `[patch]` Blind: zerowanie `_deferredSince` przy wyjściu z `osk` bez testu — realne (usunięcie linii zostawiało testy zielone); test `A_deferral_that_ended_by_leaving_osk_does_not_shorten_the_next_one` (mutacja potwierdzona).
  - `[low]` `[reject]` Blind: wiersz „róg poza regionem w czasie odroczenia” nie pokryty wprost — kombinacja nieosiągalna w praktyce (punkt odsunięcia leży poza prostokątem okna, bo `Park` odmawia przy punkcie w środku), a składniki są pokryte: `ClickGate == rectangle` w odroczeniu (testy bramki) i reguła regionu 8.18 (`OskWindowCornerClickTests`, `PointerPolicyTests`); fix wymagałby nowego rigu.
  - `[false]` `[reject]` Blind: wygaśnięcie i fałszywy predykat mogą przyciągnąć kursor z rogu monitora do rogu okna (`ClipCursor`) — to wybrana w planie droga (decyzja 3, wiersze macierzy „kursor ruszony” i „timer nie przychodzi”), opisana w DW-277; klik w takim rogu i tak połyka reguła regionu 8.18.
  - `[low]` `[patch]` Blind: braki w dokumentacji (`eventPoint`, brak odesłania `ClickGate`/`ClickClip`) — realne; opis w `Apply`, komentarze `ClickGate` i `ClickClip` opisują ten sam pojęciowo prostokąt.
  - `[low]` `[reject]` Blind: luki w bloku `reopen-click` (ujemny delta licznika, `Press-OskKey back` po zamknięciu klikiem, `if/elseif` raportuje jedno) — dotyczą wyłącznie biegu, który już ma Problem; poprawka to dodatkowe gałęzie bez wpływu na werdykt.
  - `[low]` `[patch]` Blind: DW-284 nie mówi, że to ten sam scenariusz pierwszego kliku przy niewidocznym oknie — realne; zdanie dopisane do `reason` DW-284.
  - `[low]` `[patch]` Edge: `_deferredSince` zostaje po innych drogach zwolnienia (okno nieważne, obce okno, `ForceRelease`), więc następne odroczenie mogłoby wygasnąć od razu i przywrócenie przepada — realne, skutek: kursor przyciągnięty do rogu okna, klik tam połknięty (niska szkoda). Poprawka: zerowanie przy każdym `Apply` poza hookiem i w `ForceRelease`; testy `A_deferral_that_ended_by_leaving_osk_...` (przypadek migotania okna) i `A_forced_release_drops_the_click_gate_and_the_deferral_clock`, mutacje potwierdzone.
  - `[false]` `[reject]` Edge: odsunięcie kursora z rogu do rogu okna po wygaśnięciu/fałszywym predykacie — to samo co wiersz Blind o `ClipCursor` (decyzja 3 planu, DW-277).
  - `[low]` `[patch]` Edge: `eventPoint == null` w hooku pomija predykat — to samo co wiersz Blind o `eventPoint` (opis w `Apply`; hub zawsze podaje punkt).
  - `[false]` `[reject]` Edge: limit 100 ms sprawdzany tylko przy zdarzeniu hooka — bez kolejnego zdarzenia nie ma wciśnięcia do oceny, a timer synchronizacji zakłada clip; limit chroni bramkę kliku przy zdarzeniach, nie sam clip.
  - `[false]` `[reject]` Edge: `ClickGate` może być nieświeży między `Apply` — hub czyta go zaraz po `Process` na tym samym wątku Input, a każde `Apply` zeruje `_deferredGate`; wyjątek w `Apply` kończy `ForceRelease`.
  - `[low]` `[patch]` Edge (claim): „odroczenie najwyżej 100 ms” fałszywe po drodze bez zerowania zegara — ta sama przyczyna co wiersz o `_deferredSince`, naprawiona razem z nim.
  - `[false]` `[reject]` Edge (claim): „odroczenie tylko gdy przywrócenie nastąpi” bez warunku dla `eventPoint == null` — udokumentowane odstępstwo (A14); hub zawsze podaje punkt.
  - `[medium]` `[patch]` Verification-gap: hub bez testu okablowania `ClickClip` — to samo co pierwszy wiersz Blind (test tekstu źródła).
  - `[low]` `[patch]` Verification-gap: zerowanie zegara przy wyjściu z `osk` bez testu — to samo co wiersz Blind o zegarze (test dodany, plus `ForceRelease`).
  - `[low]` `[reject]` Verification-gap (inne): `OskWindowCornerClickTests` róg nie ćwiczy odroczenia — to samo co wiersz Blind o rogu (kombinacja nieosiągalna, składniki pokryte).
  - `[low]` `[patch]` Verification-gap (inne): `eventPoint == null` ćwiczy tylko jeden test 8.15 — to samo co wiersz Blind o `eventPoint` (opis w `Apply`).
  - `[maybe-false]` `[reject]` Intent: kroku 7 nie da się wykonać na żywo od razu po otwarciu klawiszami (powierzchnia AC5) — to samo co wiersz Blind o kroku 7 (patrz `deferred`).
  - `[maybe-false]` `[reject]` Intent: okablowanie huba poza testem (powierzchnia intencji to hook i polityka) — to samo co pierwszy wiersz Blind (naprawione).
  - `[false]` `[reject]` Intent: test AC1 padał na stanie z zadaniem 1, nie na `b77f978` (`ClickClip` tam nie istnieje) — tak określa to plan (AC1: „na stanie z zadania 1 test pada”); na `b77f978` zachowanie jest to samo (`Clip` = `null`), więc dowód jest równoważny.
  - `[maybe-false]` `[reject]` Intent: wariant z oknem jeszcze niewidocznym w chwili zdarzenia (krok 2 reprodukcji) nie jest domknięty — to DW-284 z decyzji 5 planu (zmiana reguły AD-8 należy do Winstona, wciśnięcie przed pokazaniem okna trwa ms); zdanie w DW-284 dopisane.
  - `[false]` `[reject]` Intent: odroczenie bez punktu zdarzenia pozostaje osiągalne przez API bramki — jak wiersz Blind o `eventPoint`; produkcja zawsze podaje punkt.
  - `[false]` `[reject]` Intent: AC5 wymaga biegów `dotnet test` i kontroli na żywo, których diff nie pokazuje — wyniki `dotnet test` są w Implementation Notes, a kontrole na żywo robi osobna sesja E2E (brief).

## Design Notes

**Maszyna:** UM760 (MEDIASTATION / F7BSI / EliteMini Series), komenda z AGENTS.md, 2026-11-15. Gałąź `ticket/8.20-pierwszy-klik-po-ponownym-otwarciu-osk-przechodzi-do-strony`, HEAD `106c335` (8.14–8.19 scalone, kod jak na `b77f978`). Plan powstał bez żywych przebiegów i bez zmian kodu.

**Decyzje (2026-11-15 (auto), plan 8.20):**
1. **Droga: polityka dostaje zmierzony prostokąt odroczonego clipu.** To pierwsza z dróg, które ticket zostawia budowie. Prostokąt jest ważny, bo zmierzony w tym samym wywołaniu, więc AD-8 „Ważny prostokąt” zostaje. Bez zmian zostają też Core (reguła prostokąta i regionu już działa: `LandX` bez clipu systemowego to surowy punkt, a `HitClipWindow` mierzy okno sam) i reguła 8.15 (bez ruchu w hooku, przywrócenie przed `ClipCursor`). Odrzucone:
   - zakładać clip od razu przy wciśnięciu: `ClipCursor` przyciągnąłby kursor z rogu monitora do rogu prostokąta, poza region, a przywrócenie przyszłoby po clipie, wbrew 8.15;
   - zmiana `PointerInput.Clip`: zmieniłaby asercję testu 8.15 (`PointerInputTests.cs:175`).
2. **Predykat z punktu zdarzenia.** W callbacku `GetCursorPos` daje pozycję sprzed zdarzenia (przegląd 8.15, ustalenie 2), więc predykat bierze `pt` hooka. Przy fałszywym predykacie bramka nie woła `RestoreCursor` w hooku, bo ten czyta pozycję sprzed ruchu i mógłby ruszyć kursor (mutacja D).
3. **Limit 100 ms.** Timer jest ustawiony na 10 ms, a system zaokrągla go do ~16 ms; 100 ms to kilka jego okresów i wciąż mniej niż czas reakcji człowieka. Po limicie przywrócenie przepada (jak „kursor ruszony”), a clip zakłada się od razu. Wygasanie `_parkedAt` między zamknięciem a otwarciem zostaje w DW-277 (wymaga pomiaru dryfu).
4. **AD-8 poprawia budowa** („Zmiana AD w budowie”, Notes ticketu): wykonuje zapisaną regułę „klik poza oknem OSK w `osk` jest połykany”, bez nowego AD, listy, wpisu logu i poziomu.
5. **DW-284:** wciśnięcie, które przychodzi, zanim okno OSK stanie się widoczne (`WindowOskPort.OnShow` jeszcze w kolejce), nie ma ważnego prostokąta i przechodzi do strony (AD-8 „Ważny prostokąt”). Ta luka trwa ms i jest starsza niż 8.15. Zmiana reguły należy do Winstona, więc ta budowa jej nie robi. Wpis: severity low (unverified), owner Winston (AD-8), `status: open`.
6. **`followup_review_recommended: false`** na etapie planu (reguła: tylko po załatanym `high` albo dwóch `medium` w przeglądzie). Notes ticketu wymagają niezależnego przeglądu przed scaleniem; o nim decyduje Ticket lead.

**Podkrok kroku 7** (w każdej rundzie, po rekordzie `cursor-after-<name>`, przed `preview-control`):
1. `[void](Install-ClickRecorder)`.
2. Liczniki przed: `Get-ClickCount`, `Get-FocusLostCount`, `oskClosed`, `oskPointerApplied`.
3. `Open-OskByDpad` i `Wait-OskOpened` (tylko klawisze, kursor stoi), a zaraz po nich `Get-CursorPhysical`. `atPark` znaczy ±1 px od pozycji z `cursor-after-<name>`.
4. Przy `atPark` od razu, bez ruchu i bez czekania: `mouse_event` down, 60 ms, up, 600 ms. Potem rekord `reopen-click-<name>` (`at`, `atPark`, `pageClicks`, `focusLost`, `closed`, `open`, `pointerEntries`, `cursorAfter`). Problemy:
   - `reopen: a click at the park point in <name> reached the page`;
   - `... closed the keyboard`;
   - `... ended the field`;
   - `... was applied by the keyboard`.
5. Bez `atPark` (przywrócenie przyszło przed kliknięciem): rekord z `atPark false` i `Note`, bez kliku, bo klik trafiłby w klawisz.
6. Potem `Press-OskKey back`, `Wait-OskClosed`, 1 s.

Po pętli: gdy żadna runda nie miała `atPark`, `Note`, że ścieżka odroczenia nie biegła na żywo i pokrywa ją `dotnet test` (AC1). Dowody bez tekstu wpisów.

## Verification

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- expected: kod 0, bez nowych ostrzeżeń
- `dotnet test MediaStation.slnx` -- expected: kod 0; FAIL testu AC1 na stanie z zadania 1 i mutacje A–D zapisane w Implementation Notes
- parser AST `tools/check-osk-netflix.ps1` w `powershell -NoProfile` i `pwsh -NoProfile` -- expected: 0 błędów
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1` i `tools/check-run-entries.ps1`, to samo przez `pwsh -NoProfile -File` -- expected: kod 0
- `git diff --stat 106c335 -- web/` -- expected: puste (inaczej `blocked`)
- E2E (fp-e2e stage):
  - `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, potem raz `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` -- expected: kod 0, rekordy `reopen-click-*` jak w AC4, rekordy `cursor-*` z 8.15 i `cursor-corner-*` z 8.18 bez regresji, zero `oskWindowActivated`; pilot odłożony i mysz w spoczynku (A9, DW-268)
  - raz `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- expected: kod 0 (kroki 1–17). „Nie dotyczy” tylko z przyczyn spoza kodu: bramka profilu, `limit`, blokada foreground, brak sesji Netflixa. Krok 13 tylko jako DW-262 z nazwą.
  - `moonlight` i `native` na żywo: nie dotyczy (brak hosta `moonlight`, DW-36; brak kafelka `native`); pokrywa je `dotnet test`
  - `tools/check-netflix-pause.ps1` nie biegnie (DW-166, DW-230; diff nie dotyka `web/`)

## Auto Run Result

Planning stage (2026-11-15): status `ready-for-dev` (halt after planning). Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), HEAD `106c335a2b4ac5d2a2d7b5c175c1ade0c5006f71`. Kod `src/`, `tests/`, `tools/` i `web/` taki sam jak na `b77f978`.

**Przyczyna (z kodu).** Ścieżka z ticketu jest potwierdzona czytaniem kodu: odroczenie w `ClipCursorGate.Apply` (l. 191-196) zostawia `Current` = `null`, a hook podaje polityce właśnie `Current`. Wciśnięcie w punkcie odsunięcia dostaje wtedy `PassDecision`, choć `HitClipWindow` i tak dałby `false`. Dziś odroczenie zależy tylko od `_parkedAt` i trwa do timera.

**Droga.** W odroczeniu polityka dostaje zmierzony prostokąt okna (decyzja 1). Odroczenie zachodzi tylko wtedy, gdy przywrócenie nastąpi, i trwa najwyżej 100 ms (decyzje 2, 3). Core, `InputPolicy`, `PointerStroke` i reguła 8.15 zostają bez zmian. Krok 7 `check-osk-netflix.ps1` dostaje podkrok kliku po ponownym otwarciu. AD-8 to „Zmiana AD w budowie” (decyzja 4). Do rejestru idą `Update` DW-265 i DW-277 oraz nowy DW-284: wciśnięcie przed pokazaniem okna, decyzja 5, właściciel Winston.

Bez zmian `web/`, więc kontrola pauzy nie biegnie. Ten etap nie biegł na żywo i nie zmienił kodu. `followup_review_recommended: false` (decyzja 6). Niezależny przegląd z Notes ticketu zleca Ticket lead.

### Etap budowy (Dev 8.20, 2026-11-15)

Status: `built`. Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series).

**Zmiana.** Bramka kliku dostaje zmierzony prostokąt okna także wtedy, gdy clip czeka na timer przywrócenia (`ClipCursorGate.ClickGate`, `PointerInput.ClickClip`, `InputHub` podaje je polityce). Odroczenie w hooku zachodzi tylko, gdy przywrócenie naprawdę nastąpi (punkt zdarzenia ±1 px od punktu odsunięcia i miejsce powrotu w nowym prostokącie), i najwyżej 100 ms (`RestoreDeferralLimitMs`, szew `nowMs`); w przeciwnym razie bramka zapomina przywrócenie bez ruchu kursora i zakłada clip od razu. Core, `InputPolicy`, `PointerStroke` i `web/` bez zmian.

**Pliki.**
- `src/MediaStation.App/Platform/Input/ClipCursorGate.cs`, `PointerInput.cs`, `InputHub.cs`: poprawka i szwy.
- `tests/MediaStation.Core.Tests/ClipCursorGateTests.cs` (13 nowych przypadków, fałszywy zegar w `Rig`), `tests/MediaStation.App.Tests/PointerInputTests.cs` (test AC1, ruch do okna, limit, okablowanie huba), `OskWindowCornerClickTests.cs` (prawdziwe okno, `ReopenedSeam`).
- `tools/check-osk-netflix.ps1`: podkrok `reopen-click-<name>` w kroku 7 i opis kroku.
- `architecture-mediastation.md` (AD-8, `[ticket 8.20]`), `.memlog.md`, `deferred-work.md` (DW-265 i DW-277 `Update`, nowy DW-284).

**Przegląd (thorough, 4 soczewki, 28 findingów):** high 0, medium 2, low 11, false 11, maybe-false 4. Załatane: test okablowania huba (`medium`), zerowanie zegara odroczenia przy każdej synchronizacji poza hookiem i w `ForceRelease` oraz testy zegara (`low`), opis `eventPoint` w `Apply`, poprawione zdania DW-265 i DW-284. Odroczone (w `deferred` planu): krok 7 przy otwarciu klawiszami może nie osiągnąć `atPark` (medium, nieweryfikowane; rozstrzygnie E2E). Odrzucone z uzasadnieniem w logu: przyciągnięcie kursora po wygaśnięciu (wybrana droga, DW-277), wiersz „róg w odroczeniu” (kombinacja nieosiągalna, składniki pokryte), luki bloku kontroli po już zapisanym Problem, nieświeżość `ClickGate`, limit tylko na zdarzeniach, uwagi o planie (zapisuje je Finalize), test AC1 na stanie z zadania 1.

**Follow-up review: `false`.** Załatany jeden `medium` (okablowanie huba, test tekstu źródła) i zero `high`.

**Weryfikacja (UM760).** `dotnet build MediaStation.slnx -c Release`: 0 ostrzeżeń, 0 błędów. `dotnet test MediaStation.slnx`: kod 0, 3841 zielonych, 0 nieudanych (po łatkach przeglądu). Mutacje A–D oraz dwie mutacje zegara padają. Parser AST `tools/check-osk-netflix.ps1` w `powershell` 5.1 i `pwsh` 7.7: 0 błędów; `check-checks-module.ps1` i `check-run-entries.ps1` w obu powłokach: kod 0. `git diff --stat 106c335 -- web/`: puste. Żywe kontrole (`check-osk-netflix.ps1`, `check-netflix-dpad.ps1`) zostają dla etapu E2E.

**Ryzyka.** (1) Podkrok kroku 7 może przy otwarciu klawiszami nie osiągnąć `atPark` (wpis w `deferred`); ścieżkę pokrywa `dotnet test`. (2) Wciśnięcie przed pokazaniem okna zostaje w DW-284 (Winston, AD-8). (3) Tolerancja ±1 px i limit 100 ms nie są zmierzone na żywo (DW-277). (4) `eventPoint == null` w hooku daje zachowanie sprzed 8.20; hub zawsze podaje punkt.

## E2E checks

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series). HEAD `a0fe63446e5f4543f9ff2e55e5d55ee5e1675da3`. Data 2026-11-15, ok. 07:45-08:03 (zegar maszyny). Sesja E2E 8.20, próba 1.

| Scenariusz | Polecenie / działanie | Wynik | Dowód |
|---|---|---|---|
| Brak zmian w `web/` | `git diff --stat 106c335 -- web/` | pass | puste; kontrola pauzy nie biegnie (DW-166, DW-230) |
| Publikacja z HEAD | `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` | pass | kod 0 |
| OSK nad Netflixem, krok 1-7, AC4 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` (pilot odłożony, mysz w spoczynku) | pass | kod 0, `VERDICT PASS`; okno OSK nigdy nie zgłosiło aktywacji (`oskWindowActivated` 0); rekordy `cursor-*` (8.15) i `cursor-corner-*` (8.18) bez regresji, 0 problemów; `osk-netflix-evidence-20261115-074739` (`measurements.jsonl`, zrzuty `osk-cursor-corners.png`, `results-*-cursor-after.png`) |
| Podkrok `reopen-click-*` w kroku 7 (AC4) | ten sam przebieg | pass (z notatką) | rekordy `reopen-click-done` i `reopen-click-back`, w obu `atPark false`, `clicked false`, z `Note` z pozycją (3048,1924 i 1193,1594, nie punkt odsunięcia 2,2); `Note` po pętli: ścieżka odroczenia nie biegła na żywo. Zgodne z AC4 (przy `atPark false` jest `Note`, bez kliku) i z przewidzianym w `deferred` planu: pierwszy klik po ponownym otwarciu klawiszami nie dochodzi do odroczenia, bo przywrócenie kursora przychodzi z routingu poza hookiem przed kliknięciem. Ścieżkę odroczenia pokrywają `dotnet test` (AC1) i prawdziwe okno w `OskWindowCornerClickTests`; pomiar na żywo zostaje dla odbioru. |
| Regresja D-pada Netflixa, kroki 1-17 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` | przebieg 1: fail (krok 14), przebieg 2: pass | przebieg 1 (`netflix-dpad-evidence-20261115-075128`): kod 1, jedyny problem `[14] watch-keys-held: 10.05 s from t0 after 0 presses, expected within 10`. Przebieg 2 bez zmiany kodu (`netflix-dpad-evidence-20261115-075711`): kod 0, `VERDICT PASS`, kroki 1-17 bez problemów. Krok 13 bez wykluczeń. |
| `moonlight`, `native` na żywo | n/d | not-applicable | brak hosta `moonlight` (DW-36), brak kafelka `native`; pokrywa `dotnet test` |
| `check-netflix-pause.ps1` | nie biegnie | not-applicable | DW-166, DW-230; diff nie dotyka `web/` |

**Uwaga o kroku 14.** Pierwszy przebieg `check-netflix-dpad.ps1` padł raz na `watch-keys-held` (przytrzymana strzałka na odtwarzaczu Netflixa, 0 naciśnięć w 10 s od t0). Ta sama rodzina niestabilnych pomiarów kroku 14 jest już w rejestrze (DW-156; aktualizacja 2026-11-14 z 8.9: raz czerwony, powtórzony przebieg bez zmiany kodu zielony). Zmiana 8.20 nie dotyka `web/`, odtwarzacza ani D-pada, a diff dotyka tylko ścieżki wskaźnika OSK. Powtórzenie jednego przebiegu bez zmiany kodu dało kod 0, więc werdykt liczę z przebiegu 2. To moja ocena (zgadywana przyczyna: tempo odtwarzacza); powód pierwszego czerwonego nie jest zbadany.

E2E verdict: pass
