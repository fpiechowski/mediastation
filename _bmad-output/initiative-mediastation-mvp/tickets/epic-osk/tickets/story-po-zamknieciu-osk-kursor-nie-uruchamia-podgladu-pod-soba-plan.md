---
title: 'Po zamknięciu OSK kursor nie uruchamia podglądu pod sobą'
type: 'bugfix'
ticket: '15'
created: '2026-11-15'
status: 'built'
baseline_revision: '0149ab17a7971e7613d7144a4287c0abb0d46431'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred: []
---

<intent-contract>

## Intent

**Problem:** Po zamknięciu OSK clip znika, a kursor zostaje tam, gdzie stał w oknie OSK; okno się chowa, więc kursor stoi nad kartą wyników, a Netflix uruchamia jej podgląd (S22, S27, DW-263). Ukrycie kursora tego nie zmienia: PageRuntime chowa go tylko stylem CSS (`web/page/runtime/idle-cursor.ts`), a hover dalej działa, i w `src/` nic nie przesuwa kursora.

**Approach:** Przy wyjściu z trybu `osk` do wiersza z `pointer: blocked` wątek Input odsuwa kursor, gdy ten stoi w prostokącie okna OSK. Ląduje w lewym górnym rogu monitora okna OSK (+2 px), poza treścią strony. Przy następnym clipie OSK kursor wraca na zapamiętane miejsce, o ile nikt nim nie ruszył. Wiersze z `pointer: allowed` (`moonlight`, `native`) zostają bez zmian. `check-osk-netflix.ps1` krok 7 mierzy kursor i brak podglądu po „Gotowe” i po Back.

## Boundaries & Constraints

**Always:** clip, fokus pod kursorem i połykanie kliku poza oknem w `osk` bez zmian (R5, DW-220, DW-22, 8.18). Wskaźnik nigdy nie jest połykany (AD-8). Kursor odsuwa się tylko przy foreground naszym albo zarządzanym, w tej samej bramce co clip (AD-8 „Tylko nad naszym oknem”). Odsunięcie biegnie po zwolnieniu clipu (`SetCursorPos` jest przycinany do clipu), a przywrócenie przed jego założeniem. Wszystkie wywołania Win32 idą w `PerMonitorDpiScope`. Decyzja jest bez Win32 (Core + `ClipCursorGate`). Porażka odczytu albo przesunięcia nic nie robi: bez wyjątku i bez nowego wpisu logu. Nowe komentarze, nazwy testów i komunikaty kontroli po angielsku; plan i rejestr po polsku. Commity po ścieżkach, nigdy `git add -A`; bez push i tagu.

**Never:** zmiana `web/` (gdyby była potrzebna: `blocked`, bo kontrola pauzy nie biegnie, DW-166, DW-230). Nowy Command, Event ani pole kontraktu (AD-16); nowy wpis logu albo poziom (AD-14). Zmiana kolejności komend `CloseOsk` w Orchestratorze. Ukrywanie kursora systemowo (`ShowCursor`, `SetSystemCursor`). Okno-parking i każda inna zmiana okien poza WindowManagerem (AD-15). Operacje zasilania i ekranu, wpisywanie w okna użytkownika, działania na koncie Netflix poza kontrolami. Zmiana `.agents/skills/`, `AGENTS.md`, `_bmad/custom/fp-orchestrator.toml`.

## I/O & Edge-Case Matrix

| Scenariusz | Stan / wejście | Oczekiwane | Błąd |
|---|---|---|---|
| Zamknięcie nad webem | `osk` z clipem, kursor w prostokącie; nowy wiersz `app`/`web`/`blocked` („Gotowe”, Back, `Keyboard`, `textFocusLost`) | clip zwolniony, potem kursor w (monitor.left+2, monitor.top+2); zapamiętany punkt startowy | — |
| Home | ten sam stan; wiersz `shell`/`blocked` | odsunięty tak samo | — |
| Wskaźnik dozwolony | wiersz `app`/`moonlight` albo `native`/`allowed` | kursor bez ruchu | — |
| Kursor poza prostokątem | kursor już poza oknem OSK | bez ruchu | — |
| Clip nigdy nie założony | w tym wierszu `osk` okno nieważne albo obce na wierzchu | bez ruchu | — |
| Obce okno przy zamknięciu | `isManaged` false | bez ruchu | — |
| Zwolnienie nie wyszło | `ClipCursor(null)` daje false | bez ruchu | raport jak dziś |
| `osk` → `osk` | nowy `epoch`, ten sam tryb | bez ruchu | — |
| Ponowne otwarcie | odsunięty, kursor ±1 px od punktu odsunięcia, pierwszy clip nowego `osk` | `SetCursorPos(zapamiętany)` przed `ClipCursor`; pierwszy komunikat panelu tylko ustawia bazę, fokus nie przechodzi | — |
| Ruszony w międzyczasie | odsunięty, potem ruch myszy | bez przywrócenia; clip przycina jak dziś | — |
| Porażka Win32 | `GetCursorPos`, monitor albo `SetCursorPos` padają | bez ruchu, stan wyczyszczony | bez wyjątku |

</intent-contract>

## Code Map

Wiersze na `0149ab1`.

- `src/MediaStation.Core/Input/InputRoutingState.cs` -- obok `PointerClip` (l. 80-96) nowa czysta reguła `PointerPark.ParksOnLeave(InputRouting row)` = `Mode != Osk && Pointer == Blocked`, z komentarzem (R14, AD-8).
- `src/MediaStation.Core/Input/PointerStroke.cs` -- obok `ScreenRectangle` (l. 139) nowy `ScreenPoint(int X, int Y)`, jeśli dev nie wybierze krotki.
- `src/MediaStation.App/Platform/Input/ClipCursorGate.cs` -- nowe opcjonalne szwy w ctor (l. 51-65): `readCursor`, `moveCursor`, `parkPointOf(ScreenRectangle)`. `null` znaczy brak odsuwania, więc obecne testy się nie zmieniają. Stan: prostokąt trzymany w bieżącym wierszu `osk` (ustawiany razem z `Current`, czyszczony przy każdym wierszu spoza `osk`) i punkty odsunięcia (gdzie wylądował, skąd przyszedł). W gałęzi `WindowOf is null` (l. 79-83), po `Release()` i bez wyniku `Failed`, działa macierz „Zamknięcie”. Przed `_apply(rectangle)` przy `Current is null` (l. 109) działa „Ponowne otwarcie”. Komentarz klasy opisuje odsuwanie.
- `src/MediaStation.App/Platform/Input/PointerInput.cs` -- ctor (l. 46-68) dostaje te szwy z domyślnymi Win32, wzorem `MeasureClipWindow` (l. 254-269), każdy w `PerMonitorDpiScope`. `GetCursorPos`; `SetCursorPos`; `MonitorFromRect(MONITOR_DEFAULTTONEAREST)` + `GetMonitorInfo` → `rcMonitor.left + 2, top + 2` (ten sam punkt co parking kontroli, `tools/check-osk-netflix.ps1:700-703`). Porażka daje `null`/`false`. Szew woła się także z callbacku hooka, jak `ClipCursor` od 8.6.
- `src/MediaStation.App/Platform/System/NativeMethods.txt` (l. ~129) i `tests/MediaStation.App.Tests/NativeMethods.txt` (l. ~86) -- dopisać `GetCursorPos`, `SetCursorPos`, `GetMonitorInfo`.
- Tylko do odczytu, bez zmian:
  - `src/MediaStation.App/Platform/Input/InputHub.cs:307-311, 324, 365` -- `SyncClip` z komunikatu routingu i z obu callbacków.
  - `src/MediaStation.App/Shell/OskPanelController.cs:87-121` -- pierwszy komunikat po pokazaniu ustawia tylko bazę, więc przywrócenie nie przenosi fokusu.
  - `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs:159-184` -- `CloseOsk` i `RouteBeforeOsk`; Home wysyła `Route(Shell, null, Blocked)`.
  - `src/MediaStation.Core/Config/AppsConfig.cs:62, 78, 95` -- domyślne `pointer`: web `Blocked`, moonlight i native `Allowed`.
- `tests/MediaStation.Core.Tests/ClipCursorGateTests.cs` -- `Rig` (l. 24) dostaje fałszywy kursor (pozycja, lista przesunięć, wspólna kolejność z `apply`). Nowe przypadki: każdy wiersz macierzy.
- `tests/MediaStation.App.Tests/PointerInputTests.cs` -- `Rig` (l. 23-71) z nowymi szwami. Przypadek: wiersz routingu `osk` → `app`/`web`/`blocked` przez `SyncClip` daje kolejność `apply(null)`, potem `moveCursor(park)`. Domyślne szwy nie rzucają.
- `tests/MediaStation.Core.Tests/OrchestratorOskTests.cs` (wzór :208, :225, :400, :419, :450) -- nowa teoria. Dla każdego zamknięcia (Done, Back, `Keyboard`, `textFocus{false}`, Home) nad `web` ostatni `SetInputRouting` daje `PointerPark.ParksOnLeave` true. Nad `native` (`Keyboard` otwiera z celem `foreground`; zamyka Done, Back, `Keyboard`) daje false. Home nad `native` idzie zwykłym Home: `ParksOnLeave` wiersza `shell` true.
- `tools/check-osk-netflix.ps1`:
  - typ `Native` (l. 128-155): `CURSORINFO` i `GetCursorInfo`, jak `check-netflix-dpad.ps1:187-189`.
  - opis kroku 7 (l. 66-67) i krok 7 (l. 1319-1346).
  - pomocniki: `Move-CursorTo` (l. 540), `Get-CursorPhysical` (l. 538), `Invoke-PerMonitor` (l. 525), `Get-PanelPoints` (l. 458), układ klawiszy w jednostkach sceny jak `$pAt` (l. 803-805; układ w `src/MediaStation.App/Shell/OskWindow.xaml`), `Invoke-PageEvaluate` (`check-netflix-dpad/helpers.ps1:109`), selektor galerii z `check-netflix-dpad/page-expressions.ps1:120-139`, `Save-Evidence`, `Add-Jsonl`.
  - parking kontroli w l. 700-703 i 917 zostaje.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- AD-8, punkt „Wskaźnik nigdy nie jest połykany” (l. 347): nowe zdanie o odsunięciu i przywróceniu `[ticket 8.15, 2026-11-15 (auto)]`. Obok `.memlog.md` dostaje wpis `event`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-263 (l. 2662-2669).

## Tasks & Acceptance

Kolejność 1 → 7. Wykonane zadanie oznaczyć `[x]`.

**Execution:**
- [x] `ClipCursorGate.cs`, `PointerInput.cs`, `NativeMethods.txt` (oba) -- najpierw same szwy kursora z domyślnymi wartościami, bez reguły. Potem testy z zadania 2 uruchomione na tym stanie: zapisać w Implementation Notes, że przypadki odsunięcia i przywrócenia padają (kursor zostaje w prostokącie, jak na `0149ab1`) -- AC1
- [x] `ClipCursorGateTests.cs`, `PointerInputTests.cs` -- przypadki macierzy, z kolejnością zwolnienia, odsunięcia, przywrócenia i założenia -- AC1
- [x] `InputRoutingState.cs` (`PointerPark`), `ClipCursorGate.cs` -- reguła odsunięcia i przywrócenia. Mutacja (bez warunku `Pointer == Blocked` albo z odsunięciem przed `Release`) daje FAIL testów; potem przywrócić -- AC1, AC2
- [x] `OrchestratorOskTests.cs` -- teoria zamknięć nad `web` i `native` -- AC1, AC2
- [x] `tools/check-osk-netflix.ps1` -- krok 7 według Design Notes, z opisem kroku -- AC3
- [x] `architecture-mediastation.md`, `.memlog.md` -- AD-8 jako „Zmiana AD w budowie” (decyzja 3), wpis `event` -- AC4
- [x] `deferred-work.md` -- DW-263 `Update (2026-11-15 (auto), [ticket 8.15])`: przyczyna, poprawka, `status: closed`. Uwaga użytkownika o clipie zostaje decyzją z Notes ticketu (R5, następny odbiór) -- AC4

**Acceptance Criteria:**
- AC1: Given `dotnet test MediaStation.slnx` na bieżącej maszynie, when biegną nowe przypadki, then każde zamknięcie OSK nad `web` (Done, Back, `Keyboard`, `textFocus{false}`, Home) kończy się wierszem, po którym kursor z prostokąta okna OSK trafia do punktu odsunięcia. Dzieje się to po zwolnieniu clipu. Przypadki zapisane jako FAIL przed regułą przechodzą, a całość kończy się kodem 0.
- AC2: Given te same testy, when OSK zamyka się nad `moonlight` albo `native` (`pointer: allowed`), then szew przesunięcia nie jest wołany, a kursor zostaje na miejscu. Ponowne otwarcie po odsunięciu woła przesunięcie na zapamiętany punkt przed `ClipCursor`. Clip równy oknu i fokus pod kursorem: dotychczasowe testy 8.6 i 8.18 przechodzą bez zmian.
- AC3: Given opublikowana gałąź, when E2E uruchamia raz `tools/check-osk-netflix.ps1`, then kod 0. Krok 7 daje rekordy `cursor-after-done` i `cursor-after-back`: kursor poza prostokątem okna OSK, `inCard false`, `previewOpen false`, flagi `GetCursorInfo` zapisane. Kontrola pozytywna `preview-control` ma `previewOpen true`. Zrzuty `results-*-cursor-after` są obejrzane i opisane w planie. Liczba `oskWindowActivated` to zero.
- AC4: Given architektura i rejestr, when czyta się AD-8 i DW-263, then AD-8 mówi, kiedy kursor jest odsuwany i przywracany, ze znacznikiem `[ticket 8.15, 2026-11-15 (auto)]`. `.memlog.md` ma wpis `event`, a DW-263 ma `Update` i `status: closed`.

## Implementation Notes

**Dev (2026-11-15, UM760).** Zadania 1–2: szwy kursora (`readCursor`, `moveCursor`, `parkPointOf`) w `ClipCursorGate` i `PointerInput` z domyślnymi szwami Win32 (`GetCursorPos`, `SetCursorPos`, `MonitorFromRect` + `GetMonitorInfo`, każdy w `PerMonitorDpiScope`), bez reguły. Testy z zadania 2 na tym stanie (kursor zostaje w prostokącie, jak na `0149ab1`): `ClipCursorGateTests` 7 FAIL z 54 (zamknięcie nad `web` i `shell`, kursor poza oknem czyta pozycję, okno znikające przed wierszem, trzy przypadki ponownego otwarcia), `PointerInputTests` 1 FAIL z 15 (zamknięcie nad `web`: oczekiwana kolejność `readClip`, `apply:release`, `readCursor`, `moveCursor:2,2`, a kursor zostaje w oknie). Pozostałe przypadki (wskaźnik dozwolony, brak clipu, obce okno, porażki) przechodzą już teraz, bo „bez ruchu” jest stanem bez reguły.

Zadanie 3 (reguła): `PointerPark.ParksOnLeave` w Core (`Mode != Osk && Pointer == Blocked`), a w `ClipCursorGate` stan `_oskRectangle` (+ epoka wiersza), `_parkedAt`, `_cameFrom`. Gałąź `WindowOf is null` w `Apply`: zapamiętuje prostokąt, zwalnia clip (`Release`), a potem, gdy wiersz spoza `osk` ma `Blocked`, zwolnienie nie zostało w toku (`!_releasePending`) i `isManaged()`, wywołuje `Park` (odczyt kursora, test prostokąta, `parkPointOf`, `moveCursor`). Przywrócenie: `RestoreCursor` przed `_apply(rectangle)` przy `Current is null`, raz, gdy kursor stoi ±1 px od punktu odsunięcia. Wszystkie szwy w `try/catch` (bez wyjątku i bez logu); gate bez szwów nigdy nie odsuwa. Decyzja dewelopera: prostokąt trzymany jest też po zwolnieniu clipu w tym samym wierszu `osk` (okno może zniknąć przed wierszem routingu, decyzja 6 planu) i czyszczony przy każdym wierszu spoza `osk` oraz przy nowej epoce wiersza `osk` (kolejny wiersz `osk` bez założonego clipu nie dziedziczy prostokąta). `ForceRelease` czyści prostokąt.

Mutacje (zadanie 3): (A) `ParksOnLeave` bez warunku `Pointer == Blocked` → FAIL `An_allowed_pointer_row_leaves_the_cursor_where_it_is`; (B) odsunięcie przed `Release` (bez `!_releasePending`) → FAIL 4 przypadków `ClipCursorGateTests` (oba wiersze zamknięcia, kursor poza oknem, nieudane zwolnienie) i 1 `PointerInputTests` (kolejność). Po obu kod przywrócony, testy zielone.

Zadanie 4: `OrchestratorOskTests` (teoria `WebClosings`: Done, Back, `Keyboard`, `textFocusLost`, Home nad `web` → ostatni `SetInputRouting` ma `ParksOnLeave` true; `native` Done/Back/`Keyboard` → false; Home nad `native` → wiersz `shell` true; wiersz `osk` nigdy). Zadanie 5: `check-osk-netflix.ps1` krok 7 (kalibracja CSS→piksele fizyczne przez `mousemove` strony w punkcie parkingu, bo kontrola nie zna początku CSS; `Find-CardPointUnder` z marginesem 60 px od krawędzi okna; `cursor-before-*`, `cursor-after-*`, `preview-control`, `GetCursorInfo`, zrzuty `results-*-cursor-after`; runda „Gotowe” prowadzi kursor na klawisz zamiast klawiszy kierunkowych, z układu sceny: środek „Gotowe” 564/1696 szerokości, 268/332 wysokości). Parser AST: 0 błędów w `powershell` (Desktop) i `pwsh` (Core). `check-checks-module.ps1`: kod 0 w obu. Zadania 6–7: AD-8 (zdanie w punkcie „Wskaźnik nigdy nie jest połykany”, `[ticket 8.15, 2026-11-15 (auto)]`), wpis `event` w `.memlog.md`, DW-263 `Update` i `status: closed`.

Weryfikacja (UM760, 2026-11-15): `dotnet build MediaStation.slnx -c Release` kod 0, 0 ostrzeżeń; `dotnet test MediaStation.slnx` 3711 z 3711 zielonych (w tym `ClipCursorGateTests` 54, `PointerInputTests` 15, `OrchestratorOskTests` 72); `git diff --stat 0149ab1 -- web/` puste. Krok 7 kontroli (rekordy AC3) i obie kontrole żywe biegną w etapie E2E.

**Dev, próba 2 (2026-11-15, UM760: MEDIASTATION, F7BSI, EliteMini Series).** Przyczyna błędu E2E z próby 1 (`op_Addition` w rundzie `back` kroku 7): `Get-GalleryCardRects` kończyło się `return (Invoke-PageEvaluate ...) | ConvertFrom-Json`. W Windows PowerShell 5.1 taka postać oddaje tablicę kart jako jeden element, więc `$card` w pętli `Find-CardPointUnder` było całą tablicą, `$card.x` tablicą x wszystkich kart, a `originX + $card.x * dpr` rzucało `op_Addition` (odtworzone na funkcjach wyjętych z AST przy dwóch kartach; jedna karta i `pwsh` działały). Runda „Gotowe” nie używa kart, stąd przeszła. Poprawka: JSON przez `ForEach-Object` (`return @($cards | ForEach-Object { $_ })`), który wysyła elementy pojedynczo w obu edycjach. Pozostałe `return (...) | ConvertFrom-Json` w skrypcie zwracają obiekt, nie tablicę, więc nie dotyczy. Test regresji w `tools/check-run-entries.ps1` (`cards-none`, `cards-one`, `cards-two-the-larger-overlap-wins`, `cards-the-page-sees-no-card`, `cards-outside-the-keyboard`, strona zastąpiona atrapą) przechodzi w `powershell` i `pwsh`. Kod produktu bez zmian. Weryfikacja: parser AST `check-osk-netflix.ps1` i `check-run-entries.ps1` w obu powłokach 0 błędów; `check-checks-module.ps1` kod 0 w obu (55 PASS); `check-run-entries.ps1` kod 0 w obu; `dotnet test MediaStation.slnx` 3720 z 3720. Kontrole żywe nie biegły (próba 2 E2E).

## Plan Change Log

## Review Triage Log

### 2026-11-15 — Review pass
- verdicts: 24 findings — high 0, medium 4, low 17, false 3, maybe-false 0
- findings:
  - `[low]` `[reject]` Blind: stan odsunięcia (`_parkedAt`, `_cameFrom`) nie wygasa; kursor w ±1 px od punktu odsunięcia przy dużo późniejszym otwarciu zostałby przeniesiony — prawdziwe, ale wymaga kursora spoczywającego dokładnie w rogu monitora do następnego `osk`, a poprawka (zegar albo test monitora) to nowa złożoność; nie warto
  - `[low]` `[reject]` Blind: cel przywrócenia może leżeć poza nowym oknem — `ClipCursor` przyciąga go do krawędzi, jak na `0149ab1`; nic gorszego niż dziś
  - `[low]` `[reject]` Blind: przywrócenie zużywane przed `_apply(rectangle)`; przy porażce `ClipCursor` kursor jest przeniesiony bez clipu — porażka clipu jest raportowana i zwalnia clip tak jak dziś, a kursor stoi w miejscu sprzed zamknięcia; bez szkody
  - `[medium]` `[patch]` Blind: nowa epoka wiersza `osk` zeruje prostokąt (zdanie o „osk → osk”) — ten sam defekt co wiersz 11: ścieżka `Unchanged` nie odtwarzała prostokąta ani epoki; poprawione razem z nim (wariant z oknem nieważnym w nowym wierszu zostaje wg macierzy: „clip nigdy nie założony w tym wierszu”)
  - `[false]` `[reject]` Blind: DW-263 `closed` przed odbiorem — zadanie 7 planu i precedens DW-265 (zamknięty po poprawce, z warunkiem powrotu do `open` w `Update`); wpis ma dopisane, że uwaga o clipie zostaje decyzją następnego odbioru
  - `[low]` `[patch]` Blind: komentarze `PointerPark` po polsku w kodzie — przepisane na angielski (Boundaries: komentarze po angielsku)
  - `[low]` `[reject]` Blind: krok 7 traci klawiszową drogę do „Gotowe” i ma stałe ułamki układu — wprost z Design Notes (rundy „Gotowe” z kursorem na klawiszu); klawiszowa droga zostaje w krokach 3–4b i w testach modelu panelu; `keys = @()` to dane rundy, nie błąd
  - `[low]` `[reject]` Blind: punkt parkingu kontroli (okno +2) a produktu (monitor +2); restore nie jest asercją kontroli — na UM760 okno przeglądarki jest w początku monitora (parking kontroli od 8.6), a rekord `cursor-after` zapisuje pozycję; asercja punktu nie jest w AC3
  - `[low]` `[patch]` Blind: luki testów (granica tolerancji, `ForceRelease`, szwy Win32, wiele monitorów) — dodane: kursor 2 px od punktu odsunięcia nie jest przywracany, `ForceRelease` zapomina prostokąt, domyślne szwy nie rzucają i nie ruszają kursora poza oknem, `PointerInput.ParkPointOf` równa się rogowi monitora +2 (`internal`); test na drugim monitorze odpada (jedna maszyna testowa)
  - `[low]` `[reject]` Blind: porażki szwów bez logu i detektor podglądu po nazwach klas — brak logu to decyzja (AD-14, Boundaries); detektor ma kontrolę pozytywną `preview-control`, która go wyłapie
  - `[medium]` `[patch]` Edge: nowy wiersz `osk` z tym samym oknem zeruje `_oskRectangle` na początku `Apply`, a wczesny `return Unchanged` go nie przywraca, więc późniejsze zamknięcie nie odsuwa kursora (DW-263 wraca) — potwierdzone czytaniem kodu; poprawka: na ścieżce `Unchanged` ustawić prostokąt i epokę; test `A_new_epoch_with_the_same_window_keeps_the_rectangle_for_the_park_on_leaving` pada bez poprawki (mutacja)
  - `[low]` `[reject]` Edge: nieudane zwolnienie, potem udane ponowienie — prostokąt już wyczyszczony, kursor nie odsunięty; macierz mówi wprost „Zwolnienie nie wyszło → bez ruchu”, a ponowienie po porażce `ClipCursor(null)` to stan awaryjny, w którym odsunięcie jest najmniejszym problemem
  - `[low]` `[reject]` Edge: stary stan odsunięcia przy późnym otwarciu albo na innym monitorze — ten sam co pierwszy wiersz Blind
  - `[false]` `[reject]` Edge: reentrancja przez `SetCursorPos` w callbacku hooka — stan jest spójny w każdej kolejności: prostokąt jest wyczyszczony przed `Release`, a `_parkedAt` zapisany po `moveCursor`; zagnieżdżone `Apply` na wierszu spoza `osk` nie ma co odsuwać, a `RestoreCursor` czyści stan przed ruchem; zdarzenie z `SetCursorPos` przechodzi przez hook dopiero po powrocie callbacku
  - `[false]` `[reject]` Edge: `GetWindowRect($window)` poza `Invoke-PerMonitor` w kroku 7 — ta sama konstrukcja co istniejący parking kontroli (l. 700-703, 917), od 8.6; kontrola jest `SYSTEM_AWARE`, a punkt służy tylko do kalibracji i parkowania, nie do asercji położenia
  - `[low]` `[reject]` Edge: krok 7 traci klawiszową drogę do „Gotowe” — jak wiersz 7
  - `[medium]` `[patch]` Edge (claim): zdanie planu „osk → osk bez ruchu” ukrywa utratę prostokąta na ścieżce `Unchanged` — ten sam korzeń co wiersz 11, naprawiony razem z nim
  - `[medium]` `[patch]` Verification gap: reguła epoki nie ma testu; usunięcie jej nie psuje żadnego testu, a wariant z tym samym oknem gubi odsunięcie — dodane dwa testy (to samo okno zachowuje prostokąt, okno nieważne w nowej epoce go nie dziedziczy) i poprawka z wiersza 11
  - `[low]` `[patch]` Verification gap: wyjątek szwu przy przywróceniu nie jest testowany poza pierwszym szwem — dodane: odsunięcie udane, potem `readCursor` albo `moveCursor` rzuca przy ponownym otwarciu: wynik `Changed`, clip założony; oraz `parkPointOf` rzucający zostawia kursor
  - `[low]` `[patch]` Verification gap (other): domyślne szwy `PointerInput` bez testu — dodane dwa testy (patrz wiersz 9)
  - `[low]` `[reject]` Intent: niezgodność powierzchni — oczekiwanie jest na stronie Netflixa, a testy dotykają bramki i szwów — tak zaplanowano: powierzchnię strony mierzy krok 7 w E2E (AC3), `dotnet test` pokrywa decyzję (AC1, AC2)
  - `[low]` `[reject]` Intent: „ukryty albo poza treścią” — diff odsuwa, nie chowa; `GetCursorInfo` zapisane tylko jako dowód — decyzja 1 planu (ukrycie nie działa: hover zostaje), AC3 nie wymaga asercji widoczności
  - `[low]` `[reject]` Intent: Home z `native`/`moonlight` odsuwa kursor (wiersz `shell`, `Blocked`) mimo wymagania 2 — Home wychodzi z aplikacji do Shella, a Shell ma `pointer: blocked`; test dokumentuje tę decyzję (macierz: „Home”)
  - `[low]` `[reject]` Intent: kontrola pokrywa tylko Gotowe i Back, a punkt parkingu zakłada okno w początku monitora — pozostałe zamknięcia pokrywa teoria `OrchestratorOskTests` (AC1), a kontrola mierzy skutek dla obu dróg wskaźnika, które mają znaczenie (klawisz i karta pod oknem)

## Design Notes

**Maszyna:** UM760 (MEDIASTATION / F7BSI / EliteMini Series), komenda z AGENTS.md, 2026-11-15. Gałąź `ticket/8.15-po-zamknieciu-osk-kursor-nie-uruchamia-podgladu-pod-soba`, HEAD `0149ab1` (8.18 i 8.19 scalone). Plan powstał bez żywych przebiegów.

**Decyzje (2026-11-15 (auto), plan 8.15):**

1. **Odsunięcie, nie ukrycie.** Ticket zostawia wybór budowie (Notes). Ukrycie nie działa: CSS `cursor:none` PageRuntime i systemowe ukrycie zostawiają hover, a Chromium po zmianie okna pod kursorem i po przewinięciu wysyła syntetyczny ruch. Odrzucone są też:
   - okno-parking (AD-15),
   - połykanie ruchu (AD-8),
   - zmiana strony (`web/`).
2. **Punkt odsunięcia** to lewy górny róg monitora okna OSK +2 px. Kontrola parkuje tam od 8.6 (l. 700-703), a kroki 2–7 przechodzą: to pas nagłówka bez kart i bez menu. Ten sam punkt działa nad Shellem po Home.
3. **AD-8 poprawia budowa** („Zmiana AD w budowie”). Reguła „wskaźnik nigdy nie jest połykany” i podpowiedź `pointer` zostają. Zmiana wykonuje zapisany kierunek R14 i EXPERIENCE (Wejście: „kursor ukryty”, Pointer: „Netflix — D-pad”). Nie odwraca reguły i nie zmienia innych kontroli, bo te parkują same. Bez nowego AD, kontraktu, wpisu logu i poziomu.
4. **Warunek „kursor w prostokącie okna OSK”** ogranicza zmianę do skutku zamknięcia. Kursor przesunięty gdzie indziej (fizyczna mysz, obce okno) zostaje.
5. **Przywrócenie przy pierwszym clipie** następnego pokazania spełnia R5 („ponowne otwarcie przywraca kursor tam, gdzie da się wybierać klawisze”). Bez niego `ClipCursor` przyciąga kursor z rogu monitora do rogu prostokąta, poza zaokrąglony region (8.18). Kursor stanąłby wtedy nad stroną pod oknem OSK i mógłby obudzić hover karty pod klawiaturą. Fokus się nie przesuwa (`OskPanelController.Pointer`: pierwszy komunikat po pokazaniu to baza).
6. **Kolejność wątków.** `HideOsk` (wątek WindowManagera) i nowy wiersz routingu (wątek Input) są asynchroniczne. Okno może zniknąć kilka ms przed odsunięciem, więc Edge dostaje krótki ruch nad kartą. Podgląd Netflixa startuje po opóźnieniu hovera, a odsunięcie (PostMessage, ms) daje `mouseleave` przed nim. Kolejność komend zostaje. Krok 7 mierzy wynik i ma kontrolę pozytywną. Gdyby E2E pokazało podgląd, to jest `fail` z pomiarem, a kolejność przechodzi do Ticket leada.
7. **`followup_review_recommended: true`:** nowy efekt Win32 w ścieżce callbacku hooka, maszyna stanów odsunięcia i przywrócenia oraz wyścig wątków z decyzji 6, który potwierdza tylko E2E.

**Krok 7 kontroli** (obie rundy, po otwarciu OSK i 800 ms):

1. Strona podaje prostokąty kart galerii (CSS) i `devicePixelRatio`. Kontrola wybiera punkt P: kartę pod prostokątem okna OSK, co najmniej 60 px od krawędzi okna, czyli poza zaokrąglonymi rogami.
   - Runda `back`: kursor do P (`Move-CursorTo`), potem `back`.
   - Runda `done`: kursor na środek „Gotowe” z układu sceny, potem tylko `ok` (wskaźnik postawił fokus na „Gotowe”). `cardUnder` w tym punkcie jest zapisany.
2. Rekord `cursor-before-<name>`: pozycja, `inKeyboard`, `cardUnder`.
3. Zamknięcie, potem `Wait-OskClosed`.
4. Po 2,5 s rekord `cursor-after-<name>`:
   - pozycja `GetCursorPos` (per-monitor);
   - `GetCursorInfo` (`flags`, czy `hCursor` jest zerem);
   - `inKeyboard`;
   - `inCard`: `elementFromPoint` w punkcie CSS kursora leży w karcie;
   - `previewOpen`: `.previewModal--wrapper` albo `[data-uia^="preview-modal-container"]`;
   - zrzut `results-<name>-cursor-after`.

   Każde z `inKeyboard`, `inCard`, `previewOpen` równe true to problem.
5. Na końcu rundy `back`, z zamkniętą OSK, kontrola pozytywna: kursor do P, 3 s, rekord `preview-control`. `previewOpen` musi być true, inaczej problem „the preview detector saw no preview over a card”. Potem kursor wraca do parkingu kontroli.

Dowody zapisują tylko `data-uia` i liczby, bez tytułów.

## Verification

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- expected: kod 0, bez nowych ostrzeżeń
- `dotnet test MediaStation.slnx` -- expected: kod 0. FAIL nowych przypadków przed regułą zapisany w Implementation Notes.
- parser AST `tools/check-osk-netflix.ps1` w `powershell -NoProfile` i `pwsh -NoProfile` -- expected: 0 błędów
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1` i to samo przez `pwsh -NoProfile -File` -- expected: kod 0
- `git diff --stat 0149ab1 -- web/` -- expected: puste (inaczej `blocked`)
- E2E (fp-e2e stage):
  - `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, potem raz `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` -- expected: kod 0, rekordy kroku 7 jak w AC3, zrzuty `results-*-cursor-after` w planie
  - raz `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- expected: kod 0 (kroki 1–17). „Nie dotyczy” tylko z przyczyn spoza kodu: bramka profilu, `limit`, blokada foreground, brak sesji Netflixa. Krok 13 tylko jako DW-262 z nazwą.
  - `moonlight` i `native` na żywo: nie dotyczy (produkt nie ma hosta `moonlight`, DW-36, wpis 17; brak kafelka `native`). Pokrywa je `dotnet test` (AC2).
  - `tools/check-netflix-pause.ps1` nie biegnie (DW-166, DW-230; diff nie dotyka `web/`).

## Auto Run Result

Planning stage (2026-11-15): status `ready-for-dev` (halt after planning). Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), HEAD `0149ab17a7971e7613d7144a4287c0abb0d46431`.

**Przyczyna (z kodu).** Zamknięcie zdejmuje tylko clip. W `src/` nic nie przesuwa kursora, a PageRuntime chowa go stylem CSS, który hovera nie wyłącza. Kontrola nie widziała błędu, bo przed krokami 5 i 7 parkuje kursor sama (l. 917).

**Droga.** Wątek Input odsuwa kursor z prostokąta okna OSK do rogu monitora (+2 px) przy wyjściu z `osk` do wiersza `pointer: blocked` i przywraca go przy następnym clipie. `pointer: allowed` zostaje bez zmian. Krok 7 `check-osk-netflix.ps1` mierzy kursor i brak podglądu, z kontrolą pozytywną. AD-8 to „Zmiana AD w budowie” (decyzja 3), a DW-263 zostaje zamknięty.

`web/` bez zmian, więc kontrola pauzy nie biegnie. Ten etap nie biegł na żywo i nie zmienił kodu. `followup_review_recommended: true` (decyzja 7).

**Build (2026-11-15, UM760: MEDIASTATION, F7BSI, EliteMini Series), status `built`.**

*Zmiana.* Wyjście z trybu `osk` do wiersza z `pointer: blocked` odsuwa kursor z prostokąta okna OSK do lewego górnego rogu monitora okna +2 px po zwolnieniu clipu; pierwszy clip następnego `osk` przywraca kursor na zapamiętane miejsce, o ile stoi ±1 px od punktu odsunięcia. `pointer: allowed` (`moonlight`, `native`) zostaje bez zmian, `web/` bez zmian, bez nowego Commandu, Eventu, pola kontraktu, wpisu logu i poziomu.

*Pliki.*
- `src/MediaStation.Core/Input/InputRoutingState.cs`: `PointerPark.ParksOnLeave` (czysta reguła, bez Win32).
- `src/MediaStation.Core/Input/PointerStroke.cs`: `ScreenPoint`.
- `src/MediaStation.App/Platform/Input/ClipCursorGate.cs`: szwy `readCursor`/`moveCursor`/`parkPointOf`, stan prostokąta stretchu `osk`, odsunięcie po `Release`, przywrócenie przed `ClipCursor`.
- `src/MediaStation.App/Platform/Input/PointerInput.cs`: domyślne szwy Win32 (`GetCursorPos`, `SetCursorPos`, `MonitorFromRect` + `GetMonitorInfo`, każdy w `PerMonitorDpiScope`).
- `NativeMethods.txt` (App i testy): `GetCursorPos`, `SetCursorPos`, `GetMonitorInfo` (testy też `MonitorFromPoint`).
- Testy: `ClipCursorGateTests` (macierz zamknięcia i ponownego otwarcia, epoka, wyjątki szwów), `PointerInputTests` (kolejność przez `SyncClip`, domyślne szwy), `OrchestratorOskTests` (zamknięcia nad `web` i `native`).
- `tools/check-osk-netflix.ps1`: krok 7 (kursor, kalibracja CSS, karta pod kursorem, `preview-control`, `GetCursorInfo`, zrzuty `results-*-cursor-after`) i opis kroku.
- AD-8 w `architecture-mediastation.md` („Zmiana AD w budowie”, `[ticket 8.15, 2026-11-15 (auto)]`) i wpis `event` w `.memlog.md`; DW-263 `Update` i `status: closed`.

*Przegląd (4 soczewki, `thorough`).* 24 wiersze: patche zastosowane 4 wpisy (grupa „epoka wiersza `osk` na ścieżce `Unchanged`” `medium`, komentarze `PointerPark` po polsku `low`, luki testów szwów i granicy tolerancji `low`, wyjątki szwów przy przywróceniu `low`), odroczone 0, odrzucone 17 `low` i 3 `false` z przyczynami w Review Triage Log. Poprawki: `ClipCursorGate` odtwarza prostokąt i epokę stretchu także na ścieżce `Unchanged`, komentarze Core po angielsku, 9 testów (`dotnet test` 3720, wcześniej 3711), mutacja usunięcia poprawki pada na nowym teście.

*Weryfikacja (UM760).* `dotnet build MediaStation.slnx -c Release` kod 0, 0 ostrzeżeń; `dotnet test MediaStation.slnx` 3720 z 3720; parser AST `check-osk-netflix.ps1` w `powershell` i `pwsh` 0 błędów; `check-checks-module.ps1` kod 0 w obu; `git diff --stat 0149ab1 -- web/` puste. FAIL nowych przypadków przed regułą i mutacje: Implementation Notes. Krok 7 i obie kontrole żywe: etap E2E (AC3).

*Follow-up review: `followup_review_recommended: false`.* Reguła Finalize liczy tylko wpisy z tego przebiegu triażowane jako patch: jeden `medium` (epoka), zero `high`, więc `false`; wcześniejsze `true` z planowania (decyzja 7) było oceną przed budową. Ryzyka niepotwierdzone, które zostają do E2E i odbioru: (1) wyścig wątków z decyzji 6 (okno chowa się kilka ms przed odsunięciem; krótki ruch Edge nad kartą) potwierdza tylko krok 7 na żywo; (2) `SetCursorPos` w callbacku hooka (jak `ClipCursor` od 8.6) generuje wstrzyknięty ruch, którego zachowania na UM760 nie mierzono; (3) punkt parkingu zakłada nagłówek strony bez kart w rogu monitora, a kontrola parkuje względem okna przeglądarki; (4) stan przywrócenia nie wygasa (kursor spoczywający ±1 px od rogu do następnego `osk` zostałby przeniesiony; przyjęte jako `low`).

*Dev, próba 2 (2026-11-15).* Naprawiony błąd skryptu z E2E próby 1 (`Get-GalleryCardRects`, `tools/check-osk-netflix.ps1`), test regresji w `tools/check-run-entries.ps1`; szczegóły w Implementation Notes. Nie biegł przegląd (brief: osobna sesja po E2E, jeśli flaga) i nie biegły kontrole żywe. `followup_review_recommended: false`: zmiana to jedna funkcja skryptu kontrolnego z testem regresji, bez patchy z przeglądu `high` ani `medium` w tym przebiegu; ryzyka niezmierzone zostają jak wyżej (wyścig wątków z decyzji 6, kontrola pozytywna `preview-control`) i rozstrzyga je E2E próby 2.

## E2E checks

### Attempt 1

- Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series). HEAD `f8af060aece643811577aae297e689d87c5693a2`. Data 2026-11-15, ok. 02:49–02:58 UTC (czas lokalny kontroli).
- Build: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, kod 0.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| AC3: krok 7 `check-osk-netflix.ps1` (kursor po „Gotowe” i po Back, `preview-control`) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` | **fail** (kod 1, `VERDICT FAIL (1 problems)`) | `%LOCALAPPDATA%\MediaStation\logs\osk-netflix-evidence-20261115-024953` (`measurements.jsonl`, zrzuty), log `%TEMP%\e2e815\osk.log` |
| AC3, runda „Gotowe” | j.w. | pass (częściowo) | `cursor-before-done` 3048,1924 w oknie OSK, `cardUnder true`; `cursor-after-done` 2,2: `inKeyboard false`, `inCard false`, `previewOpen false`, `cursorFlags 0`; zrzut `results-done-cursor-after.png` |
| AC3, runda Back + `preview-control` | j.w. | **fail** (nie wykonana) | log: `[7] run aborted: Method invocation failed because [System.Object[]] does not contain a method named 'op_Addition'.` po `injected ok on the search field, results-back`; brak rekordów `cursor-before-back`, `cursor-after-back`, `preview-control` i zrzutu `results-back-cursor-after` |
| `check-netflix-dpad.ps1` (kroki 1–17) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` | pass (kod 0, `VERDICT PASS`) | `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261115-025259`, log `%TEMP%\e2e815\dpad.log` |
| `moonlight`/`native` na żywo | — | not-applicable | brak hosta `moonlight` (DW-36), brak kafelka `native`; pokrywa `dotnet test` |
| `check-netflix-pause.ps1` | — | nie biegnie | DW-166, DW-230; diff nie dotyka `web/` |

Zrzut `results-done-cursor-after.png` nie został obejrzany; kryterium rundy mierzą rekordy liczbowe.

**fail: AC3 (krok 7, runda `back`)**
- Oczekiwane: rekordy `cursor-before-back` i `cursor-after-back` (kursor poza oknem OSK, `inCard false`, `previewOpen false`), `preview-control` z `previewOpen true`, kod 0.
- Zaobserwowane: kontrola przerwana błędem skryptu `[System.Object[]] does not contain a method named 'op_Addition'` w kroku 7 zaraz po otwarciu OSK w rundzie `back`; kod 1. Runda „Gotowe” przeszła, więc produkt odsunął kursor do 2,2 (ścieżka Gotowe).
- Prawdopodobna przyczyna (przypuszczenie): błąd w nowym kodzie kroku 7 w `tools/check-osk-netflix.ps1`, w ścieżce tylko rundy `back` (`Find-CardPointUnder`/`Get-GalleryCardRects`, ok. l. 618–641 i 1457–1461), gdzie wartość tablicowa trafia do dodawania. Nie badano ani nie naprawiano (E2E nie zmienia skryptów). Wyścig wątków z decyzji 6 i kontrola pozytywna pozostają niezmierzone.

E2E verdict: fail

### Attempt 2

- Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series). HEAD `e9b612af0ecce65954936af9da6322d4fe523949`. Data 2026-11-15, 04:04–04:13 (czas lokalny; logi kontroli w UTC 03:04–03:13).
- Build: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, kod 0.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| AC3: `check-osk-netflix.ps1`, krok 7 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` | pass (kod 0, `VERDICT PASS`) | `%LOCALAPPDATA%\MediaStation\logs\osk-netflix-evidence-20261115-030448` (`measurements.jsonl`), log `%TEMP%\e2e815b\osk.log` |
| Runda „Gotowe” | j.w. | pass | `cursor-before-done` 3048,1924 (`inKeyboard true`, `cardUnder true`); `cursor-after-done` 2,2: `inKeyboard false`, `inCard false`, `previewOpen false`, `cursorFlags 0` |
| Runda Back | j.w. | pass | `cursor-before-back` 1193,1594 (`inKeyboard true`, `cardUnder true`); `cursor-after-back` 2,2: `inKeyboard false`, `inCard false`, `previewOpen false`, `cursorFlags 1` |
| Kontrola pozytywna | j.w. | pass | `preview-control` 1193,1594: `previewOpen true` |
| `oskWindowActivated` | j.w. | pass | rekord `end-log`: `oskWindowActivated` 0 |
| `check-netflix-dpad.ps1` (kroki 1–17) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` | pass (kod 0, `VERDICT PASS`) | `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261115-030805`, log `%TEMP%\e2e815b\dpad.log` |
| `moonlight`/`native` na żywo | — | not-applicable | brak hosta `moonlight` (DW-36), brak kafelka `native`; pokrywa `dotnet test` (AC2) |
| `check-netflix-pause.ps1` | — | nie biegnie | DW-166, DW-230; diff nie dotyka `web/` |

Zrzuty obejrzane:
- `results-done-cursor-after.png`: wyniki wyszukiwania „a”, żadna karta bez podglądu, pierwsza karta (Arcane) z pierścieniem D-pada; brak okna podglądu ani okna OSK.
- `results-back-cursor-after.png`: jak wyżej, brak podglądu po Back.
- `results-preview-control.png`: kursor nad kartą „The One About Matthew Perry”, otwarty modal podglądu (wideo, przyciski, opis), więc detektor działa.

Wyścig wątków z decyzji 6 nie dał podglądu w żadnej z rund; kursor stał w 2,2 (róg monitora +2) po obu zamknięciach.

E2E verdict: pass

## Independent review

**Review 8.15 (2026-11-15 (auto), UM760: MEDIASTATION, F7BSI, EliteMini Series).** `bmad-review`, pełny przegląd bez wskazanych soczewek, na diffie `0149ab1..e362b98` (gałąź ticketu względem `master`), plan jako `claims` tylko dla edge-case. Soczewki: adversarial (16), edge-case-hunter (11, w tym 3 `claim`), verification-gap (2); razem 29. Sekcja przeglądu z budowy nie była brana za dowód. Triaż: **patch 13, defer 10, reject 6**.

**Główne znalezisko (wszystkie trzy soczewki niezależnie).** Odsunięcie i przywrócenie mogły biec w callbacku `WH_MOUSE_LL`: `PointerInput.ProcessCore` wołał `SyncClip(routing)` przy każdym zdarzeniu myszy, a `InputHub.MouseHookCallback` potem przepuszcza ruch (`CallNextHookEx`). System stosuje przepuszczony ruch po powrocie z callbacku, więc cofnąłby `SetCursorPos`, a kursor wróciłby nad kartę (DW-263). Wywołania hooka są wysyłane, więc wyprzedzają zakolejkowany `RoutingChangedMessage`, i przy żyroskopie w ruchu w chwili zamknięcia nowy wiersz pierwszy widzi właśnie callback myszy. Przy ponownym otwarciu przywrócenie zostałoby cofnięte tak samo, a `ClipCursor` przyciągnąłby kursor do rogu prostokąta poza regionem (8.18). E2E tego nie widziało: krok 7 trzyma kursor w bezruchu i zamyka OSK klawiszem.

| # | Soczewka | Znalezisko | Triaż | Uzasadnienie / poprawka |
|---|---|---|---|---|
| 1 | verification-gap 1, edge-case 1, adversarial 1 | odsunięcie w callbacku ruchu cofane przez przepuszczone zdarzenie | patch | `ClipCursorGate.Apply(routing, inPointerHook)`: w callbacku myszy bramka nie rusza kursora. Odsunięcie zostaje w `_pendingPark`, a bramka prosi o synchronizację poza hookiem (`requestSync`, raz do następnego wywołania poza hookiem). `InputHub` ustawia jednorazowy timer `CursorSyncTimerId` (~10 ms), nie `PostMessage`, bo komunikat wysłany z callbacku mógłby się wykonać, zanim system zastosuje ruch. Bez szwu albo przy porażce prośby bramka działa od razu. |
| 2 | edge-case 2 | `GetCursorPos` w callbacku zwraca pozycję sprzed zdarzenia | patch | jak 1: odczyt biegnie w synchronizacji po zastosowaniu ruchu |
| 3 | edge-case 3, adversarial 2 | przywrócenie w callbacku ruchu cofane, potem `ClipCursor` do rogu | patch | przy `Current is null`, z odsuniętym kursorem i w callbacku myszy, clip czeka na synchronizację (`Unchanged`), więc przywrócenie nadal poprzedza `ClipCursor` |
| 4 | edge-case `claim` 9, adversarial 14 | triaż budowy odrzucił reentrancję jako `false`, a AD-8 nie mówi, w jakim kontekście biegnie odsunięcie | patch | AD-8 dostaje zdanie o braku ruchu kursora w callbacku `WH_MOUSE_LL` i o timerze; wpis `event` w `.memlog.md` |
| 5 | edge-case 5 | punkt odsunięcia w prostokącie OSK | patch | `Park` nie rusza kursora, gdy `keyboard.Contains(park)` |
| 6 | adversarial 12 (część) | przestarzały stan przywraca kursor w nieodpowiednie miejsce | patch + defer | przywrócenie tylko wtedy, gdy zapamiętane miejsce leży w nowym prostokącie okna; wygasanie stanu → DW-277 |
| 7 | adversarial 8 | test domyślnych szwów porównuje prawdziwy kursor przed i po (niestabilny na wspólnej maszynie) i obiecuje więcej, niż sprawdza | patch | test przemianowany na `The_default_cursor_seams_do_not_throw_or_report_for_a_cursor_outside_the_window`, bez porównania prawdziwego kursora |
| 8 | edge-case `claim` 11, adversarial 10 (część) | AD-8 i komentarze mówią „ten sam punkt co parking kontroli”, a kontrola parkuje w rogu okna przeglądarki | patch + defer | sformułowanie poprawione w AD-8 i `PointerInput.cs` (ten sam punkt tylko przy oknie na cały monitor); asercja punktu w kontroli → DW-276 |
| 9 | adversarial 15 | DW-263 zamknięty bez warunku powrotu do `open` | patch | `Update` DW-263 z poprawką przeglądu i warunkiem powrotu (podgląd albo kursor w obszarze OSK przy poruszanym żyroskopie w odbiorze) |
| 10 | verification-gap 2 | kontrola nie zapisuje pozycji po przywróceniu | defer | DW-276 (1) |
| 11 | edge-case 7 | runda `done` nie sprawdza fokusu na „Gotowe” | defer | DW-276 (3) |
| 12 | edge-case 8 | punkt CSS poza widokiem daje `inCard` false bez pomiaru | defer | DW-276 (4) |
| 13 | edge-case `claim` 10, adversarial 7 | ścieżka hooka i zamknięcie przy ruchu nie biegły na żywo | defer | DW-276 (runda z drganiem); przegląd nie uruchamia kontroli żywych (brief) |
| 14 | adversarial 3 | tolerancja ±1 px wobec dryfu żyroskopu | defer | DW-277, wymaga pomiaru na UM760 |
| 15 | adversarial 4 | `cursorFlags` 0/1 po rundach niewyjaśnione | defer | DW-276 (5) |
| 16 | adversarial 5 | jedna próbka po 2,5 s nie widzi krótkiego podglądu w wyścigu z decyzji 6 | defer | DW-276 (2) |
| 17 | adversarial 6 | próbka negatywna 2,5 s krótsza niż kontrola pozytywna 3 s | defer | DW-276 (2); zmiana kontroli bez przebiegu na żywo nie jest dowodem |
| 18 | adversarial 10 (asercja) | kontrola nie asertuje punktu odsunięcia | defer | DW-276 (6) |
| 19 | edge-case 4, adversarial 13 (dwa wpisy) | obcy clip przycina `SetCursorPos`, a `_parkedAt` zapisuje cel | reject | przywrócenie i tak porównuje pozycję z punktem odsunięcia, więc przycięty ruch nigdy nie przywraca; położenie kursora pod obcym clipem należy do tamtej aplikacji |
| 20 | edge-case 6 | jednorazowa porażka odczytu nie jest ponawiana | reject | macierz planu („Porażka Win32: bez ruchu, stan wyczyszczony”) to zamierzone zachowanie; ponawianie dawałoby ruch kursora długo po zamknięciu |
| 21 | adversarial 9 | test punktu odsunięcia jest tautologią | reject | szew to cienka obudowa Win32; test porównuje `MonitorFromRect` z `MonitorFromPoint`, czyli inne API, i jest testem dymnym; UM760 ma jeden monitor |
| 22 | adversarial 11 | fizyczna mysz zamykająca „Gotowe” też jest odsuwana; Home z `native` odsuwa | reject | decyzja 4 i AD-8: odsunięcie tylko w wierszach `pointer: blocked` (D-pad), mysz działa dalej, a przywrócenie przy następnym `osk`; wiersz `shell` po Home jest `blocked` z założenia |
| 23 | adversarial 16 | brak logu odsunięcia | reject | AD-14 i „Never” planu: bez nowego wpisu logu, poziomu ani pola kontraktu (AD-16) |

**Zmienione pliki (przegląd).** `src/MediaStation.App/Platform/Input/ClipCursorGate.cs` (`inPointerHook`, `_pendingPark`, `Defer`, `requestSync`, ochrona punktu w prostokącie, warunek przywrócenia); `src/MediaStation.App/Platform/Input/PointerInput.cs` (szew `requestSync`, `SyncClip(routing, inPointerHook)`, wywołanie z `ProcessCore` z `true`, komentarze punktu); `src/MediaStation.App/Platform/Input/InputHub.cs` (`CursorSyncTimerId`, `RequestCursorSync`, obsługa `WM_TIMER`, `KillTimer` przy zamknięciu); testy `ClipCursorGateTests` (+8) i `PointerInputTests` (+2, punkt odsunięcia rigu przeniesiony poza okno na 150,2, test domyślnych szwów bez prawdziwego kursora); AD-8 i `.memlog.md`; `deferred-work.md` (DW-263 `Update`, DW-276, DW-277). `web/` i `tools/` bez zmian.

**Weryfikacja (UM760: MEDIASTATION, F7BSI, EliteMini Series, 2026-11-15).**
- `dotnet build MediaStation.slnx -c Release`: kod 0, 0 ostrzeżeń.
- `dotnet test MediaStation.slnx`: 3730 z 3730 (przed przeglądem 3720 z 3720).
- Mutacja: `ProcessCore` z `inPointerHook: false` → FAIL obu nowych testów `PointerInputTests` (ścieżka `Process(WM_MOUSEMOVE)`); po przywróceniu zielono. Pierwszy pełny przebieg po przeglądzie złapał też błąd cofnięcia mutacji (przeciążenie `SyncClip(routing)` z `true`), poprawiony przed ostatnim przebiegiem.
- `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1`: kod 0 w `powershell -NoProfile` (5.1) i `pwsh -NoProfile`.
- `git diff --stat 0149ab1 -- web/`: puste.
- Kontrole żywe nie biegły (brief: nie dotykać żywej maszyny; E2E próby 2 przeszło na kodzie sprzed przeglądu). Poprawka zmienia tylko ścieżkę, w której park albo przywrócenie wypada w callbacku myszy; ścieżka klawiszowa i komunikatu routingu, którą mierzył krok 7, działa jak przedtem (wywołania poza hookiem bez odroczenia). Pomiar zamknięcia przy poruszanym kursorze: DW-276 i odbiór epiki (warunek w DW-263).
