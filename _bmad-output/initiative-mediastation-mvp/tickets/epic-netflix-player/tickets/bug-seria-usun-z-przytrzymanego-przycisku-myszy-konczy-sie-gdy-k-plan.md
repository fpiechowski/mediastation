---
title: 'Seria Usuń z przytrzymanego przycisku myszy kończy się, gdy kursor wychodzi z okna OSK albo przycisk jest puszczony poza oknem (DW-339)'
type: 'bugfix'
ticket: '14'
created: '2026-11-28'
status: 'ready-for-dev'
baseline_revision: 'c94a92ebf7ea38ac172719a8962e5c8a35694c42'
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

## Plan Change Log

## Review Triage Log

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

Status: ready-for-dev (Plan 13.14, 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)). Halt after planning, as the invocation asks.
