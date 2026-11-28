---
title: 'Seria Usuń z przytrzymanego przycisku myszy kończy się, gdy kursor wychodzi z okna OSK albo przycisk jest puszczony poza oknem (DW-339)'
type: 'bugfix'
ticket: '14'
created: '2026-11-28'
status: 'built'
baseline_revision: 'c94a92ebf7ea38ac172719a8962e5c8a35694c42'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** Seria „Usuń” z przytrzymanego lewego przycisku myszy (AD-8, „Przytrzymanie w `osk`”, 8.16) trwa dalej, gdy kursor wychodzi z okna OSK bez `MouseLeave` i gdy przycisk jest puszczony poza oknem. Okno nie dostaje wtedy żadnej wiadomości myszy, więc seria kasuje pole do powrotu kursora albo do 60 s (E2E 11.17, 4.7e: 15 kasowań, pole puste).

**Approach:** Przy każdym terminie przytrzymania port pyta okno, gdzie jest kursor teraz (pozycja z systemu i klawisz pod nią), i podaje to panelowi jako ruch przed `Tick`. Kursor poza oknem albo nad innym klawiszem niż trzymany kończy przytrzymanie według istniejącej reguły panelu („kursor nad innym klawiszem albo przerwą kończy przytrzymanie”). Kontrola `tools/check-osk-netflix.ps1` traktuje wtedy dalszą serię jako problem, nie jako znany czerwony krok.

## Boundaries & Constraints

**Always:**
- Okno OSK się nie aktywuje (zero `oskWindowActivated`) i nie zabiera fokusu stronie (AD-9).
- Zaczep kursora (`ClipCursorGate`) i połykanie kliku poza oknem w `osk` (AD-8, EXPERIENCE „Pointer”) bez zmian.
- Opóźnienie (`timing.longPressMs`) i interwał (`timing.repeatIntervalMs`) serii w oknie bez zmian; puszczenie w oknie kończy serię jak dziś (8.16).
- Odczyt kursora nie ocenia stanu przycisku: puszczenie w oknie ma własną wiadomość `Up`, a odczyt `GetAsyncKeyState` ścigałby się z nią w kolejce (klik przy progu mógłby zginąć).
- Log bez klawisza, pozycji i tekstu (AD-9, AD-13); nowy ruch z terminu idzie przez `ApplyPointerDelivery` jak każdy inny.
- Wyjątek odczytu nie wychodzi z handlera (AD-4): błąd to `oskPointerFailed`, jak dziś.
- Kod i komentarze po angielsku (STE), CRLF zachowany.

**Never:**
- Bez przechwycenia myszy (`CaptureMouse`, `SetCapture`): test `OskWindowSourceTests` zabrania go celowo (8.16).
- Bez `MouseEnter` w oknie, bez zmian w `web/page`, bez uruchamiania kontroli pauzy.
- Bez zmian w AD-8/AD-9 w architekturze (decyzja w Design Notes i w rejestrze).
- Bez zmiany mechanizmu `Add-KnownRed` i przełącznika `-StrictKnownRed` (zostają na przyszłe wpisy).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Wyjście bez `MouseLeave` | seria trwa; termin; odczyt: kursor poza oknem | przytrzymanie kończy się w tym terminie, 0 kasowań po wyjściu, timer anulowany | brak |
| Puszczenie poza oknem | jak wyżej, bez `Up` do okna, kursor nie wraca | żadnego `oskPointerApplied` `hold` `deleted` po puszczeniu | brak |
| Kursor nad innym klawiszem | termin; odczyt: inny klawisz w oknie | przytrzymanie kończy się (reguła 8.16); fokus idzie za kursorem tylko przy zmianie pozycji | brak |
| Kursor w rogu / na marginesie | odczyt w oknie, ale poza klawiszem (`KeyAt` = `null`) | przytrzymanie kończy się | brak |
| Kursor stoi na „Usuń” | odczyt: ta sama pozycja, ten sam klawisz | seria idzie w tym samym interwale, brak nowych wpisów logu poza kasowaniami | brak |
| Brak odczytu | `ReadMouse` daje `null` albo okno bez `PresentationSource` | `ReadPointer` daje `null`; port woła sam `Tick`, jak dziś (siatka 60 s zostaje) | brak |
| Odczyt rzuca | `ReadPointer` rzuca wyjątek | `oskPointerFailed`, timer ustawiony dalej przez `finally` | AD-4 |
| Próg przed serią | kursor wyszedł przed `longPressMs` bez `Leave` | długi klik nie zachodzi, brak kasowania | brak |

</intent-contract>

## Code Map

- `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- `IOskSurface` (l. 16–48): dodać członka odczytu kursora; `OnHoldElapsed` (l. 610–635): przed `_panel.Tick` podać panelowi odczyt; `ApplyPointerDelivery` (l. 638) i `UpdateHoldTimer` (l. 662) użyć bez zmian.
- `src/MediaStation.App/Shell/OskWindow.xaml.cs` -- `ReadMouse` (l. 229, szew testów), `RaisePointer` (l. 241: jak dziś liczy pozycję), `KeyAt` (l. 300), tick timera (l. 57–64: `FlushReleasedMove` przed `Elapsed`, kolejność zostaje). Dodać implementację odczytu.
- `src/MediaStation.App/Shell/OskPanelController.cs` -- tylko do czytania: `Pointer` `Move` (l. 195–220) kończy `_hold`, gdy `pointer.Key != held.Key`; `Tick` (l. 291) bez `_hold` nie kasuje. Bez zmian.
- `tests/MediaStation.Core.Tests/WindowOskPortTests.cs` -- `FakeSurface` (l. 22), `FakeHoldTimer.Fire` (l. 79), wzór serii `A_button_held_on_delete_...` (l. 1226), `Special`, `Mouse`, `ShownRig`, `PointerEntries`.
- `tests/MediaStation.App.Tests/OskWindowHitTestTests.cs` -- wzór testu prawdziwego okna (`WithWindow`, `Center`, `ReadMouse = () => ...`, l. 140–171).
- Inne `IOskSurface` w testach (bez zmian, jeśli członek ma domyślną implementację): `ForegroundTextSinkNotepadTests.SilentSurface`, `OskWindowHarnessTests.BlockedSurface`, `CommandRouterTests.IdleSurface`, `WindowOskPortTests` (`HidingSurface`, `FontThrowingSurface`, `ThrowingSurface`, `PresentThrowingSurface`).
- `tools/check-osk-netflix.ps1` -- `Add-SeriesExitFindings` (l. 1055–1061), help 4.7 (l. 69–73) i `-StrictKnownRed` (l. 188–191), komentarze l. 314, 1714–1715, 1744; `Get-SeriesExitFindings` (l. 1026) zostaje.
- `tools/check-run-entries.ps1` -- przypadki `dw339-*` (l. 605–653).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-339 (l. 3605).

## Tasks & Acceptance

**Execution:**
- [ ] `tests/MediaStation.Core.Tests/WindowOskPortTests.cs` -- najpierw (czerwony): `FakeSurface` dostaje ustawialny odczyt kursora (domyślnie `null`). Nowe testy: (a) kolejność z Reproduction: `Down` na „Usuń”, próg i dwa terminy kasują, potem odczyt poza oknem (`Key` `null`, inna pozycja), bez `Leave` i bez `Up`, kolejne `Fire` przez 10 interwałów: najwyżej 1 kasowanie po wyjściu (oczekiwane 0), `Timer.Armed` `null`; (b) to samo, a potem „puszczenie” bez wiadomości: zero kasowań i zero wpisów `hold` `deleted` po nim; (c) odczyt stoi na „Usuń” z tą samą pozycją: kasowania w każdym terminie jak w l. 1226, `Up` kończy; (d) odczyt nad innym klawiszem kończy serię; (e) odczyt `null` zostawia dzisiejsze zachowanie; (f) odczyt rzuca: `oskPointerFailed`, brak wyjątku. Uruchomić (a) i (b) przed zmianą portu i zapisać czerwony wynik w Implementation Notes -- AC 4 wymaga testu, który pada na dzisiejszym zachowaniu.
- [ ] `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- `IOskSurface`: członek `OskPointerEvent? ReadPointer()` z domyślną implementacją `null` (jeśli analizator jej zabrania, dodać go do każdej atrapy z Code Map); `OnHoldElapsed`: po bramce `IsUnusable`, przed `_panel.Tick`, gdy `_panel.HoldDeadlineMs` nie jest `null` i odczyt nie jest `null`, `ApplyPointerDelivery(_panel.Pointer(odczyt, now), OskPointerKind.Move)`; jedno `now` dla obu wywołań; komentarz XML o DW-339 -- ruch z terminu zastępuje zgubione `MouseLeave` i `Up`.
- [ ] `src/MediaStation.App/Shell/OskWindow.xaml.cs` -- `ReadPointer()`: `null` bez `PresentationSource` albo gdy `ReadMouse()` daje `null`; inaczej `PointFromScreen` z pozycji systemu, `Key` = `null` poza `0 ≤ x < ActualWidth`, `0 ≤ y < ActualHeight`, w środku `KeyAt`; zdarzenie `Move` z pozycją systemu i `LeftButtonDown: true` (komentarz: odczyt nie ocenia przycisku, patrz Boundaries). Dopisać zdanie do opisu klasy.
- [ ] `tests/MediaStation.App.Tests/OskWindowHitTestTests.cs` -- testy `ReadPointer` na prawdziwym oknie: `ReadMouse` na środku „Usuń” (`PointToScreen(Center)`) daje klawisz `Delete`; punkt nad oknem (`PointToScreen(new Point(w/2, -20))`) daje `Key` `null`; róg okna daje `null`; `ReadMouse = () => null` daje `null`.
- [ ] `tools/check-osk-netflix.ps1` -- `Add-SeriesExitFindings`: `productGap` idzie do `Problem`, nie do `Add-KnownRed`; help 4.7e i `-StrictKnownRed` bez zdania o DW-339 (dziś zero znanych czerwonych kroków); komentarze l. 1714 i 1744 bez „produkt nie kończy serii”. Dopełnienie 16 znaków zostaje (osłona, gdy seria wróci).
- [ ] `tools/check-run-entries.ps1` -- `dw339-routing-a-page-click-...` oczekuje `problems=3 knownRed=0` (nazwa: `dw339-routing-a-gap-is-a-problem-not-known-red`); `dw339-routing-a-series-that-stops-files-nothing` bez zmian; przypadki `Add-KnownRed` (l. 637–645) przemianować na `known-red-*` z przykładowym wpisem `DW-0`, bo mechanizm nie należy już do DW-339; przypadki `Get-SeriesExitFindings` bez zmian.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-339: linia `Update 2026-11-28 (auto), Dev 13.14 [ticket 13.14], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)` (albo na maszynie, którą dev zidentyfikuje poleceniem z AGENTS.md) z mechanizmem, testami i czerwonym wynikiem przed zmianą; `status: done` z `resolution` pisze etap E2E po zielonym 4.7e.

**Acceptance Criteria:**
- Given seria „Usuń” z przytrzymanego przycisku i zaczep zdjęty, when kursor wychodzi z okna z przyciskiem wciąż wciśniętym, then w logu jest najwyżej jeden `oskPointerApplied` `hold` `deleted` po chwili wyjścia, a pole traci najwyżej jeden znak po wyjściu (4.7e: `deletesAfterExit - deletesAtExit ≤ 1`).
- Given kursor poza oknem, when przycisk jest puszczony poza oknem, a kursor nie wraca, then po puszczeniu nie ma żadnego `oskPointerApplied` `hold` `deleted` (4.7e: `deletesLater = deletesAfterExit`), bez czekania na 60 s.
- Given kursor w oknie przez cały czas, when przycisk jest przytrzymany na „Usuń”, a potem puszczony w oknie, then pierwsze kasowanie przychodzi po `longPressMs`, kolejne co `repeatIntervalMs`, a puszczenie kończy serię (4.7 `cursor-hold-delete`, 4.7f `cursor-hold-short` zielone; testy 8.16 zielone).
- Given `dotnet test` na bieżącej maszynie, when biegnie, then testy (a) i (b) z pierwszego zadania przechodzą, ich czerwony wynik sprzed zmiany jest w Implementation Notes, a testy przytrzymania z 8.16, 11.16 (DW-246) i 11.17 przechodzą.
- Given `tools/check-osk-netflix.ps1 -StrictKnownRed` na bieżącej maszynie według zasad konta epiki, when biegnie, then kończy się kodem 0, 4.7e nie ma linii `KNOWN RED (DW-339)` ani rekordu `known-red`, a `tools/run-all-check-selftests.ps1` w 5.1 i 7 przechodzi z przypadkami `dw339-*` dopasowanymi do zielonego wyniku.
- Given okno OSK w czasie 4.7e, when seria kończy się z odczytu, then `oskWindowActivated` = 0 i zaczep wraca po powrocie kursora (`cursor-series-exit-reengage`).

## Implementation Notes

Dev 13.14, 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series; polecenie z AGENTS.md). Bez podagenta, wszystko w tej sesji.

**Czerwony wynik przed zmianą portu** (`dotnet test tests/MediaStation.Core.Tests --filter WindowOskPortTests`, 118 testów, 6 czerwonych; `FakeSurface` miał już `ReadPointer`, port jeszcze go nie wołał):
- (a) `A_cursor_that_left_the_window_without_a_leave_ends_the_series_at_the_next_term`: „10 deletions after the exit” (oczekiwane 0, najwyżej 1).
- (b) `A_button_let_go_outside_the_window_without_any_message_leaves_no_deletion_after_it`: `Expected: 3, Actual: 13` (kasowania `hold` w logu po wyjściu i „puszczeniu” poza oknem).
- Dodatkowo czerwone: `A_cursor_over_another_key_ends_the_series_and_the_focus_follows_it` (3 kasowania zamiast 2), `A_cursor_over_a_gap_in_the_window_ends_the_series` (3 zamiast 2), `A_cursor_that_left_before_the_threshold_without_a_leave_gives_no_long_click` (długi klik zaszedł), `A_cursor_read_that_throws_is_logged_and_the_timer_still_waits` (brak `oskPointerFailed`).
- Zielone przed zmianą, jak przewidziano: odczyt `null` i ten sam klawisz (zachowanie dzisiejsze).

**Decyzje i pliki:**
- `WindowOskPort.cs`: `IOskSurface.ReadPointer()` z domyślną implementacją `null` (kompiluje się bez zmian w pięciu innych atrapach); `OnHoldElapsed` bierze jedno `now`, a gdy `_panel.HoldDeadlineMs` nie jest `null` i odczyt nie jest `null`, woła `ApplyPointerDelivery(_panel.Pointer(cursor, now), OskPointerKind.Move)` przed `Tick`. Wyjątek odczytu idzie do istniejącego `catch` (`oskPointerFailed`), a `finally` ustawia timer dalej.
- `OskWindow.xaml.cs`: `ReadPointer()` zwraca `null` bez `PresentationSource` albo gdy `ReadMouse()` daje `null`; inaczej `PointFromScreen`, `Key` = `null` poza granicami okna, w środku `KeyAt`; `Move` z `LeftButtonDown: true`. Zdanie w opisie klasy dopisane.
- Testy: 8 nowych w `WindowOskPortTests` (7 przypadków macierzy plus wyjście przed progiem), 4 nowe w `OskWindowHitTestTests` (prawdziwe okno, `ReadMouse` jako szew).
- `tools/check-osk-netflix.ps1`: `Add-SeriesExitFindings` kieruje `productGap` do `Problem`; help 4.7 i `-StrictKnownRed` oraz komentarze bez „produkt nie kończy serii”; dopełnienie 16 znaków zostaje. `tools/check-run-entries.ps1`: `dw339-routing-a-gap-is-a-problem-not-known-red` (`problems=3 knownRed=0 click=1`), przypadki `Add-KnownRed` jako `known-red-*` z wpisem `DW-0`.
- `deferred-work.md`: linia Update w DW-339; `status: done` zostawia etap E2E.

**Weryfikacja (dev):** `dotnet build MediaStation.slnx`: 0 błędów, 0 ostrzeżeń. `dotnet test MediaStation.slnx`: 5438 testów, 0 porażek, 5437 zielonych (1 pominięty). `check-run-entries.ps1` w 5.1 i 7: kod 0. `run-all-check-selftests.ps1` w 5.1 i 7: kod 0. Po przeglądzie: `WindowOskPortTests` + `OskWindowSourceTests` 160/160, `OskWindowHitTestTests` + `OskWindowHarnessTests` 29/29, `check-run-entries.ps1` w 5.1 i 7 kod 0.

## Plan Change Log

## Review Triage Log

### 2026-11-28 — Review pass
- verdicts: 15 findings — high 0, medium 1, low 6, false 8, maybe-false 0
- findings:
  - `[low]` `[patch]` Blind: dwie sprzeczne asercje w teście (a) (`<= 1`, potem `Equal`) — druga zawiera pierwszą; usunięto martwą asercję, komentarz mówi, że odczyt przed `Tick` nie kosztuje kasowania.
  - `[low]` `[reject]` Blind / Edge: wyjątek `ReadPointer` pomija `Tick` tego terminu, przy stale rzucającym odczycie timer 1 ms i pętla logów do 60 s — macierz planu wprost każe `oskPointerFailed` i `finally`; odczyt to `GetCursorPos` (daje `null`, nie rzuca) i `PointFromScreen` za bramką `PresentationSource`, więc trwały wyjątek jest mało prawdopodobny, a identycznie zachowuje się już dziś wyjątek z `Tick`; poprawka (osobny `try` wokół odczytu) to nowa gałąź poza macierzą.
  - `[false]` `[reject]` Blind: odczyt zawsze `LeftButtonDown: true`, więc puszczenie nad innym oknem przy kursorze nad tym samym klawiszem nie kończy serii — okno przykryte innym oknem dostaje `MouseLeave`, a Boundaries wprost zabrania odczytu przycisku (wyścig z `Up`); zachowanie zgodne z intencją.
  - `[false]` `[reject]` Blind: jednostki współrzędnych zdarzenia — `RaisePointer` też podaje pozycję ekranową z `ReadMouse`, więc obie drogi używają tej samej jednostki; test okna sprawdza równość z `ReadMouse`.
  - `[low]` `[reject]` Blind: luki testów `ReadPointer` (brak testu bez `PresentationSource`, granice `ActualWidth`/`ActualHeight`, DPI) — gałąź bez źródła prezentacji nie da się w uprzęży zbudować bez zamykania okna, a skutek to `null`; reszta to dodatkowe przypadki bez opisanej szkody.
  - `[medium]` `[patch]` Blind (domyślny `=> null`) i Verification gap: żaden test nie woła odczytu okna przez `IOskSurface`, więc zmiana nazwy lub widoczności `OskWindow.ReadPointer` kompiluje się i wyłącza poprawkę bez czerwonego testu — dodano `The_port_reaches_the_cursor_read_of_the_window_through_the_surface_interface` w `OskWindowHitTestTests`.
  - `[false]` `[reject]` Blind: mechanizm `Add-KnownRed` bez użytkownika i `problems=3` kruche — Boundaries każe go zachować, a przypadki `known-red-*` z `DW-0` go ćwiczą; liczba 3 to jedna wada kontroli i dwie luki produktu z tego samego wejścia.
  - `[false]` `[reject]` Blind: brak dowodu na żywo — to zadanie etapu E2E (`## Verification`); wpis DW-339 ma linię Update z mechanizmem i testami; powrót kursora na trzymany klawisz po wyjściu nie ma terminu (timer anulowany), więc odczyt tam nie biegnie.
  - `[low]` `[reject]` Edge: ten sam wyjątek odczytu pomija `Tick` — ten sam wiersz co drugi wiersz powyżej (macierz, to samo zachowanie co wyjątek z `Tick` dziś).
  - `[low]` `[patch]` Verification gap (Other): przestarzałe komentarze w `tools/check-osk-netflix.ps1` (l. 314 i `Get-SeriesExitFindings`) opisywały DW-339 jako znany czerwony krok — poprawione.
  - `[low]` `[reject]` Verification gap (Other): test (b) nie zużywa `LeftButtonDown: false` po wyjściu, bo seria kończy się już przy pierwszym terminie — zgodnie z planem (b) „puszczenie bez wiadomości: zero kasowań”; test sprawdza, że po wyjściu i puszczeniu nie ma ani jednego wpisu, a produkcja i tak kończy serię położeniem, nie przyciskiem (Boundaries).
  - `[false]` `[reject]` Verification gap (Other): brak testu gałęzi bez `PresentationSource` w oknie — ten sam wiersz co luki testów powyżej.
  - `[false]` `[reject]` Intent alignment: żaden test nie przechodzi przez prawdziwy `DispatcherTimer`, `PointerInput.ReadCursor` i port razem — to dokładnie etap E2E (`check-osk-netflix.ps1 -StrictKnownRed`), a jego wynik nie należy do tej sesji (brief, plan); część o `IOskSurface` załatwia poprawka wyżej.
  - `[false]` `[reject]` Intent alignment: test (b) podaje `LeftButtonDown: false`, którego okno nie wysyła — to atrapa; produkcja kończy serię przez klawisz `null`, jak czyta wariant A intencji.
  - `[false]` `[reject]` Intent alignment: powrót kursora na trzymany klawisz po puszczeniu poza oknem mógłby wznowić przytrzymanie — po wyjściu timer jest anulowany, więc odczyt nie biegnie; prawdziwy `Move` z oknem ma przycisk puszczony i kończy `_pressed` (DW-246).
## Design Notes

Plan napisany na UM760 (MEDIASTATION, F7BSI, EliteMini Series; polecenie z AGENTS.md, „Current machine”).

Decyzja (2026-11-28 (auto), Plan 13.14): sposób końca serii to odczyt kursora w każdym terminie przytrzymania, nie przechwycenie myszy. Powody: przechwycenie jest zakazane testem źródła (8.16) i zmienia drogę kliku poza oknem (AD-8); odczyt nie zależy od tego, dokąd system wysyła wiadomości, więc pokrywa też wyjście przez zaokrąglony róg i zdjęty zaczep (DW-246). Reguła końca zostaje w panelu: port podaje mu tylko ruch, jaki przyszedłby z wiadomości. Odczyt w porcie, nie w oknie, bo tylko tak test z atrapą okna (`WindowOskPortTests`) pokazuje kolejność zdarzeń z Reproduction: uprząż nie wciśnie prawdziwego przycisku nad „Usuń”, bo klawisz wiadomości `Down` pochodzi z prawdziwego kursora.

Szkic portu:

```csharp
var now = _nowMs();
if (_panel.HoldDeadlineMs is not null && _surface.ReadPointer() is { } cursor)
{
    // DW-339: the window may get no MouseLeave and no release outside it.
    ApplyPointerDelivery(_panel.Pointer(cursor, now), OskPointerKind.Move);
}
ApplyPointerDelivery(_panel.Tick(now), OskPointerKind.Hold);
```

Kryterium 6 biletu (zmiana niepotrzebna) nie zachodzi: przebieg 11.17 pokazał 15 kasowań po wyjściu, a kod nie ma drogi, która kończy serię bez wiadomości okna.

## Verification

**Commands:**
- `dotnet build` -- expected: kod 0, bez nowych ostrzeżeń.
- `dotnet test` -- expected: kod 0. Testy pulpitu (np. `OskWindowCornerHoverTests`, `WindowFromPoint`) mogą paść, gdy inne okno zakrywa ekran: porównać z `master` przed oceną; znany flake DW-348 (`SingleInstanceTests.An_abandoned_mutex_is_taken_with_a_warning`).
- `dotnet test --filter "FullyQualifiedName~WindowOskPortTests|FullyQualifiedName~OskPointerTests|FullyQualifiedName~OskWindowHitTestTests|FullyQualifiedName~OskWindowSourceTests"` -- expected: kod 0; przed zmianą portu testy (a) i (b) czerwone (zapis w Implementation Notes).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1` i `pwsh -NoProfile -File tools/check-run-entries.ps1` -- expected: kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1` i `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- expected: kod 0, `SELFTESTS PASS`.
- `git diff --stat` -- expected: tylko zmienione linie (CRLF zachowany).

**E2E (fp-e2e stage):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1 -StrictKnownRed` na bieżącej maszynie, po `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` z gałęzi, według zasad konta epiki (Notes 2026-11-27). Oczekiwane: kod 0; rekord `cursor-series-exit` z `deletesAfterExit - deletesAtExit ≤ 1` i `deletesLater = deletesAfterExit`; brak rekordu `known-red` i linii `KNOWN RED`; `cursor-hold-delete`, `cursor-hold-short`, `cursor-series-exit-reengage` zielone; zero `oskWindowActivated`. Ekran `limit` daje nie dotyczy z powodem.
- Po zielonym przebiegu etap pisze w `deferred-work.md`: DW-339 `status: done 2026-11-28` z `resolution` (mechanizm, testy, dowód przebiegu).
- Prawdziwy pilot-mysz: nie dotyczy per ticket (wejście kontroli jest syntetyczne, `mouse_event` i `SetCursorPos`); potwierdza go zbiorczy odbiór na UM760.

## Auto Run Result

Status: built (Dev 13.14, 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)).

- Zmiana: port pyta okno o kursor przy każdym terminie przytrzymania (`IOskSurface.ReadPointer()`, domyślnie `null`) i podaje panelowi wynik jako `Move` przed `Tick`; okno czyta pozycję systemu (`ReadMouse`), klawisz `null` poza oknem. Seria kończy się w terminie, w którym kursor jest poza oknem albo nad innym klawiszem (0 kasowań po wyjściu); odczyt `null` zostawia dzisiejsze zachowanie.
- Pliki: `src/MediaStation.App/Platform/Window/WindowOskPort.cs` (członek interfejsu, odczyt w `OnHoldElapsed`), `src/MediaStation.App/Shell/OskWindow.xaml.cs` (`ReadPointer`), `tests/MediaStation.Core.Tests/WindowOskPortTests.cs` (8 testów serii), `tests/MediaStation.App.Tests/OskWindowHitTestTests.cs` (5 testów odczytu okna), `tools/check-osk-netflix.ps1` (luka produktu w 4.7e to `Problem`, help i komentarze), `tools/check-run-entries.ps1` (przypadki `dw339-*` i `known-red-*`), `deferred-work.md` (Update w DW-339).
- Przegląd (thorough, 4 soczewki): 15 wierszy w logu; 3 poprawki `patch` (1 `medium`: test odczytu przez `IOskSurface`; 2 `low`: martwa asercja, nieaktualne komentarze), 0 odroczeń, 12 odrzuconych z powodem w logu.
- Zalecenie przeglądu uzupełniającego: `false` (zero poprawek `high`, jedna `medium`).
- Weryfikacja: `dotnet build` czysty; `dotnet test MediaStation.slnx` 5438 testów, 0 porażek; testy (a) i (b) czerwone przed zmianą portu (10 kasowań po wyjściu; 13 zamiast 3 wpisów), zielone po; `check-run-entries.ps1` i `run-all-check-selftests.ps1` w 5.1 i 7: kod 0. Etap E2E (`check-osk-netflix.ps1 -StrictKnownRed` na żywo, publikacja z gałęzi) nie biegł w tej sesji, zgodnie z planem.
- Ryzyka resztkowe: żywy przebieg 4.7e jeszcze nie potwierdził poprawki (ten etap należy do E2E); odczyt nie ocenia przycisku, więc puszczenie nad tym samym klawiszem pod innym oknem kończy serię dopiero przez `MouseLeave` okna (Boundaries); prawdziwy pilot-mysz potwierdza zbiorczy odbiór na UM760. `DW-339` `status: done` pisze etap E2E.

## Verification checks

Maszyna: UM760 (MEDIASTATION, F7BSI), HEAD `9cf9cfee8faff655710800e20503e39380560d04`, 2026-11-28 (etap weryfikacji 13.14, próba 1).

| Scenariusz | Polecenie / działanie | Wynik | Dowód |
|---|---|---|---|
| Build | `dotnet build MediaStation.slnx` | pass | kod 0, 0 błędów (10 ostrzeżeń z `OrchestratorLoopTests`, poza zmianą) |
| Testy (AC 4, `## Verification`) | `dotnet test MediaStation.slnx --no-build` | pass | 5438 zielonych, 0 porażek, 1 pominięty (`Dw301_burst_measurement_opt_in`); `WindowOskPortTests` (a)–(f) i `OskWindowHitTestTests` wśród nich. Czerwony wynik (a), (b) sprzed zmiany jest w Implementation Notes (wierzę wpisowi dev; nie odtwarzałem, bo to wymaga cofnięcia kodu) |
| Testy asertują to, co AC (AC 1, 2) | odczyt testów (a), (b) w `WindowOskPortTests` | pass | (a): 0 kasowań po wyjściu, timer anulowany; (b): brak wpisu `hold` `deleted` po „puszczeniu” poza oknem |
| `check-run-entries.ps1` | 5.1 i 7 | pass | oba kod 0, `All Get-RunEntries cases passed.` |
| `run-all-check-selftests.ps1` (AC 5) | 5.1 i 7 | pass | oba kod 0 |
| CRLF | `git diff c94a92e --stat` | pass | 8 plików, 491+/23-; same zmienione linie |
| Żywa kontrola (AC 1, 2, 3, 5, 6) | `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` (kod 0), potem `tools/check-osk-netflix.ps1 -StrictKnownRed` | pass | kod 0, `VERDICT PASS`; dowody: `%LOCALAPPDATA%\MediaStation\logs\osk-netflix-evidence-20261128-041532`; `measurements.jsonl`: `cursor-series-exit` deletesAtExit 2, deletesAfterExit 2, deletesLater 2 (różnica 0 ≤ 1, `deletesLater = deletesAfterExit`), `cursor-series-exit-reengage` clipRestored true, `cursor-hold-delete` (3 kasowania, wpisy `hold` 3), `cursor-hold-short` (1 kasowanie, 0 `hold`), `summary` code 0 `knownRed` []; brak linii `KNOWN RED` i rekordu `known-red` w wyjściu; kontrola nie zgłosiła `oskWindowActivated` (jej własna asercja końcowa) |
| DW-339 | wpis `deferred-work.md` | pass | `status: done 2026-11-28` z `resolution` zapisane w tym etapie (zgodnie z planem) |
| Prawdziwy pilot-mysz | — | not-applicable | wejście kontroli jest syntetyczne; potwierdza zbiorczy odbiór epiki na UM760 |

Verification verdict: pass