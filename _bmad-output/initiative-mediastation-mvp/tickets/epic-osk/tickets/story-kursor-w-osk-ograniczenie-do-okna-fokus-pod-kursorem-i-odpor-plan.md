---
title: 'Kursor w OSK: ograniczenie do okna, fokus pod kursorem i odporny clip'
type: 'feature'
ticket: '6'
created: '2026-11-14'
status: 'built'
baseline_revision: '2ef74c1da7142ca81bb6d89eb746dd354ce2c643'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/tickets/epic-osk/tickets/story-kursor-w-osk-ograniczenie-do-okna-fokus-pod-kursorem-i-odpor.md'
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md'
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
  - '{project-root}/AGENTS.md'
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** OSK z 8.4–8.5 nie reaguje na kursor: `SetInputRouting` niesie `clipHwnd: null`, więc mysz i żyroskop wychodzą poza panel, klik poza OSK nie jest połykany, a panel nie przenosi fokusu pod kursor ani nie przyjmuje kliku (okno ma `Cursor="None"`, DW-232). Istniejący clip liczy się tylko przy zmianie `epoch`, przyjmuje zdegenerowany `GetWindowRect` (DW-22), a bramka kliku poza clipem czyta surowe `pt` hooka, które przy aktywnym clipie niesie cel wstrzykniętego ruchu spoza prostokąta (DW-220); rozjazd przestrzeni DPI clipu i `pt` nie jest zabezpieczony (DW-11).

**Approach:** Orchestrator wysyła `clipHwnd` okna OSK przy pokazaniu (AD-8). App liczy clip stanowo (ważny prostokąt, przeliczenie przy zmianie okna, foreground i clipu systemu, wywołania Win32 w kontekście per-monitor DPI), a miejsce kliku to `pt` przycięty do `GetClipCursor`, podane w `PointerStroke`. Okno OSK przekazuje komunikaty myszy do panelu: fokus pod kursorem tylko przy rzeczywistym ruchu, klik zatwierdza klawisz na zwolnieniu przycisku. Wszystko według AD-8 „Clip i klik poza oknem” oraz „Przestrzeń współrzędnych” i AD-9 „Wskaźnik” (już zapisane przez Winstona w `0f869d6`).

## Boundaries & Constraints

**Always:**
- `description` i `verify` wpisu 8.6 wiążą, razem z AD-8 („Clip i klik poza oknem”, „Przestrzeń współrzędnych”, „Wskaźnik nigdy nie jest połykany”) i AD-9 („Wskaźnik”): InputHub tylko ogranicza kursor i połyka klik poza oknem; wskaźnik nigdy nie jest połykany; okno OSK bez okien potomnych i bez aktywacji (`oskWindowActivated` = 0).
- Ważny prostokąt clipu: `GetWindowRect` okna `clipHwnd`, tylko gdy okno jest widoczne (`IsWindowVisible`), nie jest zminimalizowane (`IsIconic`), ma niezerowe pole i przecina monitor; inaczej clipu nie ma i żaden klik nie jest połykany. Porażka `GetWindowRect` albo `ClipCursor` zwalnia clip i raportuje `inputHubError {clipCursor}` raz na przejście w porażkę.
- Clip liczy wątek Input od nowa przy nowym `epoch`, przy zmianie foreground widzianej w callbacku, przy zdarzeniu myszy, gdy `GetClipCursor` różni się od założonego albo `GetWindowRect` od zapamiętanego (przesunięcie, zmiana rozmiaru, rząd wariantów DW-240). Foreground obce (`IForegroundProbe.IsManaged()` false) zwalnia clip bez zmiany `mode`, a powrót zakłada go od nowa. Zmiana trybu na inny niż `osk` zwalnia clip jak dziś.
- Miejsce kliku: `pt` hooka przycięty do `GetClipCursor` (ten sam kontekst DPI co prostokąt), policzone w App i niesione w `PointerStroke` (nowe pola `LandX`, `LandY`); `InputPolicy.OnPointer` porównuje z prostokątem to miejsce (a gdy brak: `X`, `Y`); Core nie woła Win32. Klik naprawdę poza oknem (system nie trzyma clipu) jest połykany, a zwolnienie przycisku idzie za decyzją wciśnięcia.
- Wszystkie wywołania `GetWindowRect`, `GetClipCursor`, `ClipCursor` (i `GetCursorPos`, jeśli użyte) w `Platform/Input` idą w `DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2` przez `SetThreadDpiAwarenessContext`, ustawianym i przywracanym wokół każdego wywołania. Przeliczanie pojedynczych punktów jest niedozwolone. Manifest DPI i skala systemowa nie są ruszane.
- Fokus pod kursorem i klik: panel bierze je z komunikatów myszy własnego okna. Pierwszy komunikat myszy po pokazaniu ustawia bazę pozycji bez ruchu fokusu; fokus przenosi dopiero komunikat z inną pozycją niż poprzednia; `MouseEnter` po pokazaniu albo zmianie układu i `pt` hooka fokusu nie przenoszą. Klik: wciśnięcie zapamiętuje klawisz, zwolnienie na tym samym klawiszu zatwierdza go (fokus idzie na niego, potem jak OK `press`); zwolnienie na innym klawiszu albo poza klawiszem anuluje. Klik działa niezależnie od bazy ruchu. Przy otwartym rzędzie wariantów ruch i klik działają na klawiszach wariantów (`OskView.Variants`, wiersz `VariantsRow`); klik w klawisz spoza rzędu zamyka rząd bez wstawiania, a ruch nad nimi nic nie robi (decyzja (auto) tego planu). Rząd zmienia wysokość okna (DW-240), więc prostokąt clipu i hit-test idą za oknem.
- DW-232: okno OSK nie ma `Cursor="None"`; wskaźnik jest widoczny nad panelem.
- Tekst i znaki nie trafiają do logów, Intents, Events, snapshotu ani view-modelu; wpisy logu o myszy mówią tylko, co zrobił panel (bez klawisza, pozycji i znaku).
- Nowe komentarze po angielsku; nowe DW od DW-242 (sprawdź `deferred-work.md`); brak operacji zasilania i ekranu; `hitl = false`.

**Never:**
- Połykanie ruchu, kółka albo kliku w oknie (poza klikiem poza clipem w `osk`); aktywacja okna OSK; okna potomne, `Popup`, `ToolTip`, `Button` w oknie; zmiana skali systemowej; manifest per-monitor DPI (zmiana AD-2, idzie przez Winstona — wtedy `Status: blocked`).
- Przycięcie `pt` w samym `PointerStroke.X/Y` (wyłączyłoby bramkę); decyzja bramki z surowego `pt`.
- Merge, push, tag; kontrola pauzy `check-netflix-pause.ps1` (DW-166); zmiany innych epik; ruch i kliki myszy ręcznie na żywej maszynie (tylko przez kontrolę).
- Przebudowa reguły AD albo kod wbrew AD: `Status: blocked` z pytaniem pod `Open`.

## I/O & Edge-Case Matrix

| Scenariusz | Wejście / stan | Oczekiwane | Błąd |
|---|---|---|---|
| Pokazanie | `ShowOsk`, `OskHwnd` znany | `SetInputRouting osk` z `clipHwnd` = uchwyt okna OSK; powrót do `app`/`shell` bez `clipHwnd` | `OskHwnd` = 0 → `clipHwnd: null` |
| Clip ważny | okno widoczne, niezerowe, na monitorze, foreground nasze | `ClipCursor(prostokąt)` | — |
| Zdegenerowany | prostokąt zerowy, okno ukryte, zminimalizowane albo poza monitorem | brak clipu, żaden klik nie połknięty; zdarzenie myszy mierzy okno od nowa i zakłada clip, gdy stanie się ważny | brak `inputHubError` |
| Zmiana okna | przesunięcie, zmiana rozmiaru, otwarcie rzędu wariantów | następne zdarzenie myszy przelicza clip do nowego prostokąta | porażka → zwolnienie + jeden `inputHubError` |
| Clip systemu zmieniony | inny proces zdjął albo zmienił clip | zdarzenie myszy zakłada clip od nowa; klik z tego zdarzenia poza oknem połknięty | — |
| Obce okno | Alt+Tab, UAC (foreground obce), `mode` bez zmiany | clip zwolniony, klik nie połknięty; po powrocie clip założony od nowa | — |
| Zmiana trybu | `osk` → `app`/`shell` | clip zwolniony | porażka zwolnienia → `inputHubError` |
| DW-220 | `pt` poza prostokątem, `GetClipCursor` = prostokąt, klik | `LandX/LandY` w prostokącie, klik nie połknięty | — |
| Klik naprawdę poza | clip systemu zdjęty, `pt` poza prostokątem | klik (down i up) połknięty; ruch nie | — |
| Ruch kursora | komunikat myszy z pozycją inną niż poprzednia, nad klawiszem | fokus na klawiszu | nad przerwą między klawiszami fokus zostaje |
| Po pokazaniu | pierwszy komunikat myszy (także z założenia clipu), `MouseEnter` po zmianie układu | baza ustawiona, fokus bez zmiany | — |
| Klik | down i up na tym samym klawiszu | fokus na nim, akcja jak OK `press` (znak do `TextSink` itd.) | up na innym klawiszu → nic |
| Rząd wariantów | rząd otwarty; ruch/klik na wariancie; klik na innym klawiszu | wariant: fokus/wstawia i zamyka rząd; inny klawisz: rząd zamknięty bez wstawiania | — |
| Panel zamknięty | zdarzenie myszy bez `ShowId` | zignorowane | — |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Orchestrator/Orchestrator.cs:305` -- `Route(mode, appType, pointer)`: dodać opcjonalne `long? clipHwnd`; `Orchestrator.Osk.cs:95` (`OpenOsk`) przekazuje `_foreground?.OskHwnd` (niezerowe; `IForegroundLookup.OskHwnd`), `RouteBeforeOsk` i pozostałe wywołania bez clipu. Komentarz „stays null until 8.6” poprawić.
- `src/MediaStation.Core/Contracts/SetInputRouting.cs`, `Input/InputRoutingState.cs` (`PointerClip.WindowOf`) -- `ClipHwnd` już jest end-to-end; nie zmieniać kontraktu ani schematu. `InputHubRoutingPort.cs:72` loguje `inputRouting`: dodać `clipHwnd` po `epoch` tylko gdy niepuste (kolejność kluczy w teście).
- `src/MediaStation.Core/Input/PointerStroke.cs` -- `PointerStroke` + `ScreenRectangle.Contains` (prawa/dolna krawędź wyłączna); dodać `int? LandX = null, int? LandY = null` na końcu rekordu i czystą funkcję przycięcia (np. `PointerLanding.Clamp`) oraz czystą fabrykę `PointerStroke` z danych hooka (rodzaj, przycisk, `pt`, flagi, czas, extra, clip systemu), żeby szew hook → `PointerStroke` → `OnPointer` był testowalny bez Win32. `InputPolicy.cs:365` (`OnPointer`) używa `LandX ?? X`; `InputCalibration.OnPointer`, `TracingInputTarget` bez zmian.
- `src/MediaStation.App/Platform/Input/ClipCursorGate.cs` (linkowany do Core.Tests) -- dziś epoch-only z szwami `measure`/`apply`. Przepisać na stanowy: szew pomiaru zwraca stan okna (prostokąt, widoczne, zminimalizowane, na monitorze) albo porażkę; szew odczytu clipu systemu; wejście: wiersz routingu + `managed` foreground; wynik `ClipOutcome` (`Unchanged`/`Changed`/`Failed`, raport porażki tylko na przejściu). `ForceRelease` i `Release` zostają.
- `src/MediaStation.App/Platform/Input/PointerInput.cs` -- szwy Win32 (`MeasureClipWindow`, `ApplyClipCursor`, `PointerStrokeOf`, `SyncClip`): dodać `IsWindowVisible`, `IsIconic`, `MonitorFromRect` (`MONITOR_DEFAULTTONULL`), `GetClipCursor`, `SetThreadDpiAwarenessContext` (zakres per-monitor v2 z przywróceniem), przekazać `IForegroundProbe`; `PointerStrokeOf` woła fabrykę z clipem systemu. `InputHub.cs:93,309,362` -- konstruktor dostaje opcjonalny `IForegroundProbe? foreground`, `MouseHookCallback` już woła `SyncClip` przed `OnPointer`. `CompositionRoot.cs:395-405` -- ten sam `foregroundProbe` do `InputHub`. `Platform/System/NativeMethods.txt` -- dopisać `GetClipCursor`, `MonitorFromRect`, `MONITOR_FROM_FLAGS`, `SetThreadDpiAwarenessContext`, `DPI_AWARENESS_CONTEXT`.
- `src/MediaStation.App/Shell/OskPanelModel.cs` (linkowany) -- `Focus`, `Move`, `Press`, `OpenVariants`, `CloseVariants`, `_anchorX`; dodać `PointAt(OskKey)` (przeniesienie fokusu) i `Click(OskKey)` (fokus + `Press`, klawisz musi należeć do bieżącej warstwy albo do rzędu wariantów; przy otwartym rzędzie klik w inny klawisz = `CloseVariants(null)`). `OskPanelController.cs` (linkowany) -- dodać `Pointer(OskPointerEvent)` z regułami: tylko przy otwartym pokazie, baza pozycji resetowana w `Show`, ruch tylko przy pozycji ≠ poprzedniej, wciśnięty klawisz zapamiętany do zwolnienia; wynik jako `OskDelivery`/`OskStep`.
- `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- `IOskSurface`: dodać zdarzenie wskaźnika (wątek okna); port subskrybuje, przekazuje do `_panel.Pointer`, a ten sam kod co w `OnDeliver` (log `oskActionApplied`-podobny bez klawisza, `Present`, `Type`, `Delete`, `OskCloseRequested`) wydzielić do wspólnej metody. `src/MediaStation.App/Shell/OskWindow.xaml(.cs)` -- usunąć `Cursor="None"`, zdarzenia myszy okna (`PreviewMouseMove`, przyciski), hit-test klawisza przez słownik wizual → `OskKey` (klawisze wariantów też), pozycja ekranowa w pikselach do bazy ruchu; `OskWindowChrome.cs` -- bez zmian (nie aktywować).
- `tests/MediaStation.Core.Tests/` -- `ClipCursorGateTests.cs` (przepisać), `PointerPolicyTests.cs`, `InputHubRoutingPortTests.cs`, `OrchestratorOskTests.cs`, `OskPanelTests.cs`, `WindowOskPortTests.cs` (fake `IOskSurface` dostaje zdarzenie), `*.csproj` (linki nowych plików). `tests/MediaStation.App.Tests/OskWindowHarnessTests.cs` -- wzorzec testów okna (opcjonalnie: okno bez `Cursor=None`, klik nie aktywuje).
- `tools/check-osk-netflix.ps1` (724 linie, kroki M1–M4, słowo, koniec z logiem) -- dołożyć krok kursora (Tasks). `deferred-work.md` (DW-11, DW-22, DW-220, DW-232, DW-240: `Update`), architektura AD-8/AD-9 (stan zbudowany `[ticket 8.6]`, `.memlog.md` `event`).
- Nie zmieniać: kontraktów Core (`SetInputRouting`, schematy), `OskWindowChrome`, `WindowManager`, `BrowserHost`, PageRuntime, innych epik.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.cs`, `Orchestrator.Osk.cs` -- `Route(..., long? clipHwnd = null)`; pokazanie OSK niesie `clipHwnd` okna OSK (niezerowe), zamknięcie nie -- AD-8 „Pokazanie”
- [x] `src/MediaStation.App/Platform/Input/InputHubRoutingPort.cs` -- wpis `inputRouting` z `clipHwnd`, gdy jest -- diagnostyka dla kontroli
- [x] `src/MediaStation.Core/Input/PointerStroke.cs`, `InputPolicy.cs` -- `LandX/LandY`, przycięcie i fabryka, bramka z miejsca kliku -- DW-220
- [x] `src/MediaStation.App/Platform/Input/ClipCursorGate.cs`, `PointerInput.cs`, `InputHub.cs`, `CompositionRoot.cs`, `NativeMethods.txt` -- stanowy clip, ważny prostokąt, foreground, kontekst DPI, clip systemu -- DW-22, DW-11, DW-240
- [x] `src/MediaStation.App/Shell/OskPanelModel.cs`, `OskPanelController.cs` -- `PointAt`, `Click`, `Pointer` z regułą rzeczywistego ruchu i zwolnienia przycisku -- AD-9 „Wskaźnik”
- [x] `src/MediaStation.App/Platform/Window/WindowOskPort.cs`, `Shell/OskWindow.xaml`, `OskWindow.xaml.cs` -- zdarzenia myszy okna do panelu, hit-test z wariantami, widoczny kursor -- DW-232, DW-240
- [x] `tests/MediaStation.Core.Tests/*` -- testy z macierzy: odrzucenie zdegenerowanego prostokąta (zerowy, ukryty, zminimalizowany, poza monitorem), przeliczenie przy przesunięciu i zmianie rozmiaru, zwolnienie przy zmianie trybu i przy obcym foreground, klik naprawdę poza oknem połknięty (clip systemu zdjęty), szew hook → `PointerStroke` → `OnPointer` (`pt` poza clipem, `GetClipCursor` = prostokąt: klik nie połknięty), kolejność kluczy `inputRouting`, `clipHwnd` w `ShowOsk`/zamknięciu, model i kontroler: baza bez ruchu fokusu, ruch przenosi, klik na zwolnieniu, rząd wariantów
- [x] `tools/check-osk-netflix.ps1` -- krok kursora z otwartą OSK (pomiar na bieżącej maszynie): kursor wypchnięty poza okno zatrzymuje się na krawędzi (`GetCursorPos` w prostokącie okna, w kontekście per-monitor), ruch na inny klawisz zmienia fokus (log panelu), klik wstawia literę do pola (`?q=`), zero `oskWindowActivated`; pomiar DPI: `GetProcessDpiAwareness` procesu App i zgodność prostokąta okna ze współrzędnymi kursora na krawędzi clipu
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md`, architektura -- `Update` DW-11, DW-22, DW-220, DW-232, DW-240 (zamknięte; DW-11: monitor o skali innej niż systemowa jako ryzyko przyjęte z datą (auto) i punkt odbioru epiki), nowe DW od DW-242 za rzeczy odroczone, stan zbudowany w AD-8/AD-9 z `[ticket 8.6]` i wpis `event` w `.memlog.md`

**Acceptance Criteria:**
- Given OSK pokazana nad polem Netflixa, when kursor jest wypychany poza okno (żyroskop/mysz), then zatrzymuje się na krawędzi okna OSK, a klik poza OSK jest połykany tylko wtedy, gdy system nie trzyma clipu
- Given prostokąt okna zerowy, ukryty, zminimalizowany albo poza monitorem, when przychodzi klik, then nie jest połknięty, a clip zakłada się, gdy okno stanie się ważne
- Given OSK z otwartym rzędem wariantów (okno wyższe), when kursor przesuwa się nad rząd, then clip obejmuje nowy prostokąt, a fokus trafia na wariant
- Given OSK po pokazaniu bez ruchu myszy, when pojawia się `MouseEnter` albo pierwszy komunikat myszy, then fokus zostaje na pierwszej literze; dopiero ruch do innej pozycji go przenosi
- Given kursor nad klawiszem litery, when przycisk jest wciśnięty i zwolniony na tym klawiszu, then litera trafia do pola, a `oskWindowActivated` zostaje 0
- Given zmiana trybu, Alt+Tab do obcego okna albo zamknięcie OSK, when kursor się rusza, then clip jest zwolniony i żaden klik nie jest połykany

## Implementation Notes

- Maszyna (2026-11-14): ran on UM760 (MEDIASTATION / F7BSI / EliteMini Series), gałąź `ticket/8.6-kursor-w-osk-ograniczenie-do-okna-fokus-pod`, baza `2ef74c1`. Porty: CDP kafelka `netflix` 9224.
- Zbudowane według planu (2026-11-14 (auto)): `clipHwnd` w `ShowOsk` (`Route(..., clipHwnd)`), wpis `inputRouting` z `clipHwnd` po `epoch`; `PointerLanding` (`Clamp`, `Stroke`) i `PointerStroke.LandX/LandY`; `InputPolicy.OnPointer` z miejsca kliku; stanowy `ClipCursorGate` (`ClipWindowState`, szwy `measure`, `readSystemClip`, `apply`, `isManaged`), `PointerInput` z `PerMonitorDpiScope` (`SetThreadDpiAwarenessContext` wokół każdego wywołania `GetWindowRect`, `GetClipCursor`, `ClipCursor`), `InputHub` z `IForegroundProbe`; `OskPanelModel.CanPoint/PointAt/Click`, `OskPanelController.Pointer` (`OskPointerEvent`); `IOskSurface.Pointer`, `WindowOskPort.OnPointer`/`Perform`, `OskWindow` bez `Cursor="None"` z hit-testem; krok 4 kontroli; DW-11, DW-22, DW-220, DW-232, DW-240 zamknięte, nowe DW-242 i DW-243, AD-8/AD-9 `[ticket 8.6]` i `.memlog.md`.
- Odchylenia (auto): (1) zwolnienie przycisku idzie za wciśnięciem także w samej polityce (zbiór połkniętych przycisków w `InputPolicy`): połknięte wciśnięcie połyka swoje zwolnienie wszędzie, a zwolnienie wciśnięcia, które przeszło, przechodzi też poza clipem; bez tego klik, przy którym clip założył to samo zdarzenie, zostawiał zwolnienie bez wciśnięcia. (2) `SyncClip` woła także callback hooka klawiatury (zmiana foreground widziana w callbacku, AD-8), a nie tylko zdarzenie myszy i zmiana wiersza. (3) Clip nie śledzi już `epoch`: każde wywołanie mierzy okno od nowa (jedno `GetWindowRect` i trzy tanie wywołania na zdarzenie myszy tylko w `osk` z `clipHwnd`; poza `osk` żadnego wywołania Win32). (4) Krok 4 kontroli zastąpił dawny M4 („wskaźnik nic nie robi”), bo wskaźnik działa: zostaje zero `oskWindowActivated`, brak zmiany foreground i brak `oskActionApplied` od wskaźnika. (5) Kontrola nie przenosi foreground na obce okno (dezaktywacja Edge daje `blur` pola i `textFocus{false}`): zwolnienie clipu przy obcym oknie pokrywają testy jednostkowe, żywy dowód to DW-243.
- Pomiar DPI (2026-11-14, UM760, jeden ekran 3840×2160 przy 200%): `GetProcessDpiAwareness` opublikowanego exe = 1 (`SYSTEM_AWARE`); prostokąt okna OSK `224,1388,3616,2052` = `GetClipCursor` (±0 px, oba w kontekście per-monitor v2); kursor wypchnięty wstrzykniętymi ruchami względnymi w prawo, lewo, dół i górę stoi na krawędzi okna (odstęp 0 px, `GetCursorPos` w tym samym kontekście); absolutny ruch na środek okna ląduje ±0 px. Gałąź „rozjazd przestrzeni, przelicz albo manifest” nie uruchomiła się, manifest i skala systemowa bez zmian. Monitor o skali innej niż systemowa nie był mierzony: ryzyko przyjęte w DW-11 (2026-11-14 (auto)) i punkt odbioru epiki na UM760.
- Dowody: `dotnet build MediaStation.slnx -c Release` 0 ostrzeżeń i 0 błędów; `dotnet test MediaStation.slnx -c Release` 3371 zielonych (Core.Tests i App.Tests); `tools/check-osk-netflix.ps1` kod 0 (`osk-netflix-evidence-20261114-020202`: clip = okno, 4 krawędzie 0 px, hover `focusChanged` bez wpisu znaku, klik wpisuje `p`, klik „Usuń” kasuje, klik nad panelem przy zdjętym clipie połknięty z clipem przywróconym, zero `oskWindowActivated`, marker i polski znak poza logiem); `tools/check-netflix-dpad.ps1` kod 0 na krokach 1–17 (`netflix-dpad-evidence-20261114-020336`); `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` kod 0 w Windows PowerShell 5.1 i pwsh. `web/` bez zmian. Pominięte z powodu: `tools/check-netflix-pause.ps1` (DW-166, zakaz planu).
- Poprawki po przeglądzie (2026-11-14 (auto)): komentarze po angielsku; `foreground` wymagane w `InputHub` i `PointerInput`; `PerMonitorDpiScope` z bramką 1703 (build 15063) i testami; decyzja o punkcie lądowania wyniesiona do `PointerLanding.StrokeFor` (Core) z testami; `OskWindowHitTestTests` na prawdziwym `OskWindow` (`KeyAt`, `CenterOf` internal); poprawki AD-8 i AD-9 w architekturze.
- Dowody po poprawkach (UM760, końcowe drzewo): `dotnet build MediaStation.slnx -c Release` 0 ostrzeżeń, 0 błędów; `dotnet test` 3391 zielonych; `tools/check-osk-netflix.ps1` kod 0 (`osk-netflix-evidence-20261114-022317`, zero `oskWindowActivated`); `tools/check-netflix-dpad.ps1` kod 0 na krokach 1–17 (`netflix-dpad-evidence-20261114-022445`). `tools/check-netflix-pause.ps1` nie biegła (DW-166, poza `verify` wpisu).


## Plan Change Log

## Review Triage Log

### 2026-11-14 — Review pass
- verdicts: 34 findings — high 0, medium 7, low 21, false 6, maybe-false 0
- findings:
  - `[low]` `patch` (blind) nowe komentarze w ClipCursorGate, PointerInput, InputPolicy.OnPointer i testach po polsku — wbrew regule „komentarze po angielsku”; przetłumaczone tylko dodane lub przepisane linie
  - `[low]` `reject` (blind) `SyncClip` w `catch` raportuje przy każdym zdarzeniu — żadne ze szwów nie rzuca (Win32 oddaje kody, zewnętrzny try/catch hooka i tak raportuje `hookCallback`); poprawka dodawałaby strażników bez pokazanej ścieżki
  - `[low]` `reject` (blind) ciężka praca Win32 w callbackach hooków — poza `osk` z `clipHwnd` albo przy obcym foreground `Apply` zwalnia clip bez pomiaru, a w `osk` to kilka tanich wywołań; brak wskazanego przekroczenia `LowLevelHooksTimeout`
  - `[medium]` `patch` (blind, grupa z verification-gap 3) `foreground` opcjonalne i `null` = clip nigdy nie zwalniany — parametr wymagany w `InputHub` i `PointerInput`; kalibracja przekazuje `null` jawnie
  - `[medium]` `patch` (blind, grupa z verification-gap 2 i intent-alignment 5) hit-test okna i klawisze rzędu wariantów (DW-240) tylko na fake'ach i tekście źródła — dodane `OskWindowHitTestTests` na prawdziwym `OskWindow` (klawisz, przerwa, warstwa „123”, warianty)
  - `[low]` `reject` (blind) DW-11 zamknięte bez otwartego wpisu o monitorze o innej skali — ticket wprost każe dać DW-11 `Update` jako ryzyko przyjęte (auto) z punktem odbioru epiki
  - `[low]` `patch` (blind, grupa z edge 4 i verification-gap 4) `PerMonitorDpiScope`: bramka wersji 14393 zamiast 15063 i brak testu — poprawiona bramka i komentarz, dodane `PerMonitorDpiScopeTests`; cicha porażka wywołania zostaje (Windows 11, brak dowodu ścieżki)
  - `[low]` `reject` (blind) kroki myszy omijają FIFO akcji portu — wymaga akcji w kolejce i kliku w tej samej turze dispatchera, brak pokazanej szkody; poprawka przebudowuje kolejkę portu
  - `[low]` `reject` (blind) asercja klika połkniętego i stałe układu w kontroli są kruche — dotyczy utrzymania kontroli, która przeszła; połknięcie pokrywają też testy jednostkowe
  - `[low]` `reject` (blind) brak wpisu logu dla zmian clipu i połknięć — ulepszenie, nie błąd; `InputPolicy` nie ma loga, a lukę dowodową odbioru nazywa DW-243
  - `[low]` `patch` (blind) AD-9 „Rdzeń bez okna” zdanie niespójne, AD-8 bez zwolnienia połkniętego wciśnięcia — poprawione w architekturze; DW-12 ma już `status: done` (druga część fałszywa)
  - `[false]` `reject` (blind) księgowość planu — rejestr triażu wypełnia ten krok, odchylenia są w Implementation Notes, a edycja planu nie jest poprawką
  - `[low]` `reject` (edge) `SyncClip` catch bez ForceRelease — jak wyżej, żaden szew nie rzuca
  - `[false]` `reject` (edge) fokus kradziony po przesunięciu kursora przez clip przy zmianie wysokości okna — clip zakłada się dopiero przy następnym zdarzeniu myszy, które jest rzeczywistym ruchem; okno nie przesuwa kursora samo
  - `[false]` `reject` (edge) `PointToScreen` rzuca bez `PresentationSource` — zdarzenia myszy docierają do okna tylko przy żywym źródle
  - `[low]` `patch` (edge, grupa z blind 7) wersja Windows w `PerMonitorDpiScope` — poprawione
  - `[low]` `reject` (edge) `FailApply` powtarza próby przy każdym zdarzeniu — porażka `ClipCursor` przy ważnym oknie i naszym foreground nie ma pokazanej ścieżki; raport idzie raz na przejście
  - `[false]` `reject` (edge) `_swallowedButtons` po zmianie trybu połyka zwolnienie — zwolnienie idzie za decyzją wciśnięcia z założenia (AD-8); następny `ButtonDown` czyści wpis
  - `[false]` `reject` (edge) klik połykany przy nieaktualnym clipie systemu po skurczeniu okna — obszar poza widocznym oknem OSK nie jest już OSK, połknięcie jest zamierzone
  - `[medium]` `patch` (verification-gap 1, grupa z intent-alignment 1) decyzja „które komunikaty dostają punkt lądowania” w kodzie Win32 bez testu — wyniesiona do `PointerLanding.StrokeFor` w Core, dodane `PointerLandingTests` (w tym szew z `OnPointer`)
  - `[medium]` `patch` (verification-gap 2) hit-test `OskWindow` — jak wyżej, `OskWindowHitTestTests`
  - `[medium]` `patch` (verification-gap 3) wiązanie probe'a foreground opcjonalne — jak wyżej, parametr wymagany
  - `[low]` `patch` (verification-gap 4) brak testu `PerMonitorDpiScope` — dodany
  - `[low]` `reject` (verification-gap, inne) `SyncClip` w hooku klawiatury bez pomiaru opóźnienia — jak wyżej
  - `[false]` `reject` (verification-gap, inne) `_swallowedButtons` nie jest czyszczony — jak wyżej
  - `[medium]` `patch` (intent-alignment 1) test szwu DW-220 przez `PointerLanding.Stroke`, nie przez adapter — patrz verification-gap 1
  - `[low]` `reject` (intent-alignment 2) połknięcie kliku poza oknem dowodzone pośrednio na żywo — stan istnieje tylko przy zdjętym clipu; unit testy plus krok 4.5 kontroli
  - `[low]` `reject` (intent-alignment 3) brak pomiaru dla monitora o skali innej niż systemowa — ticket dopuszcza ryzyko przyjęte w DW-11
  - `[low]` `reject` (intent-alignment 4) przeliczenie clipu tylko przy zdarzeniu wejścia, rząd wariantów bez dowodu na żywo — tak mówi AD-8; przeliczenie pokrywają testy bramki, a hit-test wariantów patch powyżej
  - `[medium]` `patch` (intent-alignment 5) hit-test i widoczny kursor tylko jako tekst źródła — patrz verification-gap 2
  - `[low]` `reject` (intent-alignment 6) kontrola nie sprawdza „pokazanie bez ruchu nie zmienia fokusu” na żywo — pokrywa kontroler (testy), log nie niesie fokusu
  - `[low]` `reject` (intent-alignment 7) tylko ruch wstrzyknięty, bez fizycznej myszy i żyroskopu — DW-220 sam to zaznacza, nie do zmierzenia automatem
  - `[low]` `reject` (intent-alignment 8) tylko lewy przycisk — zapisane w DW-242
  - `[low]` `reject` (intent-alignment 9) `_swallowedButtons` poza literą intencji — AD-8 „zwolnienie idzie za decyzją wciśnięcia” tego wymaga

## Independent review

### 2026-11-14 — Review 8.6 (`bmad-review`, pełny: adversarial, edge-case-hunter, verification-gap), ran on UM760 (MEDIASTATION / F7BSI / EliteMini Series)
- Zakres: diff `master...ticket/8.6-kursor-w-osk-ograniczenie-do-okna-fokus-pod` (`c2a4cbe`, `27c56d5` na `2ef74c1`), claims = ten plan (tylko edge-case), `also_consider` z briefu (refaktor `PointerStrokeOf` → `PointerLanding.StrokeFor`, fizyczna mysz i żyroskop, DW-243, `PerMonitorDpiScope`, trzy poprawki `medium` po przeglądzie budowy). Sekcji przeglądu w planie nie brano za dowód.
- Wynik: 28 ustaleń (adversarial 16, edge-case 7, verification-gap 5); patch 10 (adversarial 5 w dwóch częściach), defer 12 (DW-244, DW-245, DW-246), reject 6. Bez zmiany reguły AD i bez kodu wbrew AD-8/AD-9.
- Sprawdzone bez ustalenia (verification-gap): refaktor `PointerStrokeOf` → `PointerLanding.StrokeFor` zachowuje kolejność argumentów i pól, a `PointerLandingTests` pokrywają, które komunikaty dostają punkt lądowania; `PerMonitorDpiScope` ustawia i przywraca kontekst (także zagnieżdżony); hit-test na prawdziwym `OskWindow`; poprawka „wymagany probe foreground” trzyma `CompositionRoot` przy prawdziwej sondzie (adapter bez testu: DW-244).
- findings:
  - `patch` (edge 1) `Release` woła `ClipCursor(NULL)` także wtedy, gdy obce okno założyło już własny clip — zwolnienie porównuje `GetClipCursor` z clipem, który założyliśmy, i przy różnicy tylko zapomina swój (AD-8: InputHub ogranicza kursor tylko do klawiatury); testy `A_clip_that_another_application_put_in_place_of_ours_is_not_lifted_by_the_release`, `A_clip_the_system_already_lifted_is_forgotten_without_ClipCursor`
  - `patch` (edge 2, grupa z edge 7) nieudane `ClipCursor(NULL)` nie jest ponawiane, bo `Current` jest już `null` — flaga `_releasePending`, ponowienie przy następnym zwolnieniu (także po porażce pomiaru), raport raz na przejście; test `A_failed_release_is_tried_again_on_the_next_release_and_reported_once`
  - `patch` (edge 3, grupa z edge 7) wyjątek szwu w `SyncClip` zostawia clip i raportuje przy każdym zdarzeniu — `ForceRelease` w `catch` i raport raz na przejście (`_clipThrew`); bez testu, bo `PointerInput` nie ma szwu testowego (DW-244)
  - `patch` (adversarial 8) `_clipErrorCode` z wcześniejszego zdarzenia może opisać późniejszy raport — zerowany na początku `SyncClip` i `ReleaseClip`
  - `patch` (adversarial 5, część App) clip zostaje po crashu procesu — `AppDomain.UnhandledException` z `IsTerminating` woła `PointerInput.ReleaseOnCrash` (`ClipCursor(NULL)`)
  - `patch` (adversarial 5, część kontroli) `finally` kontroli po `Stop-Process -Force` nie zwalnia clipu — `ClipCursor(NULL)` po zatrzymaniu procesów
  - `patch` (adversarial 13) `RaisePointer` bez `PresentationSource` rzuca z `PointToScreen` w handlerze WPF — wczesny powrót (AD-4)
  - `patch` (verification-gap 4) przypięcie zdarzeń myszy okna tylko tekstem źródła — `The_mouse_messages_of_the_window_reach_the_panel_as_their_kinds` (zdarzenia routowane na prawdziwym `OskWindow`: Down, Up, Move)
  - `patch` (verification-gap 5) reset „raport raz” po zwolnieniu bez testu — trzy testy: po zmianie trybu, obcym foreground i nieważnym oknie porażka pomiaru jest raportowana ponownie
  - `patch` (adversarial 11) krok 4.3 kontroli liczył `oskPointerApplied` przed ruchem przygotowawczym, który też jest nad klawiszem — licznik po ruchu przygotowawczym, więc tylko ruch nad `p` spełnia warunek
  - `patch` (adversarial 12) `Invoke-PerMonitor`, `GetClipCursor` i `GetCursorPos` w kontroli bez sprawdzenia porażki — `Problem` przy `SetThreadDpiAwarenessContext` = 0 i przy `false`
  - `defer` DW-244 (verification-gap 1, 2, 3; adversarial 3, 4, 6, 7, 16; edge 5) adapter hooka bez testu bez Win32: kolejność odczytu `GetClipCursor` przed `SyncClip`, trzy odczyty routingu na zdarzenie, kontekst DPI szwów, wiązanie sondy foreground, brak żywego kroku z ruchem i wciśnięciem w jednym wstrzyknięciu; kod jest dziś poprawny (kolejność w `MouseHookCallback`, wyścig rzędu mikrosekund tylko na przejściu trybu), naprawa wymaga szwu w `PointerInput` i testu w App.Tests
  - `defer` DW-245 (adversarial 1) drżenie żyroskopu cofa fokus przy nawigacji D-padem — zmiana reguły AD-9 „pozycja inna niż poprzednia” to decyzja UX i architektury; odbiór epiki na UM760 z pilotem
  - `defer` DW-246 (adversarial 14, edge 4) `_pressed` po zwolnieniu poza oknem — ścieżka wymaga zmiany foreground w środku kliku i powrotu nad ten sam klawisz
  - `reject` (adversarial 2) zaokrąglenie DIP i przesunięcie kursora przez clip po zamknięciu rzędu wariantów przenosi fokus — `PointToScreen(GetPosition)` liczy od fizycznego położenia okna i kursora, więc przy nieruchomym kursorze punkt jest ten sam; clip wypycha kursor na krawędź okna, a krawędź to padding panelu (36 jednostek sceny), bez klawisza: nowy test `Every_edge_of_the_window_is_the_padding_of_the_panel_not_a_key`
  - `reject` (edge 6, claim) „clip zakłada się dopiero przy zdarzeniu myszy” jest nieścisłe, bo `SyncClip` idzie też przy klawiszu i wierszu routingu — prawda, ale skutek jak wyżej: kursor wypchnięty na krawędź nie stoi nad klawiszem, więc `PointAt` nie rusza fokusu
  - `reject` (adversarial 9) jedna flaga porażki i brak backoffu `ClipCursor` — AD-8 każe raportować raz na przejście, a ponawianie przy każdym zdarzeniu daje natychmiastowy powrót clipu; brak ścieżki trwałej porażki `ClipCursor` przy naszym foreground
  - `reject` (adversarial 10) opóźnienie hooka — w `osk` z `clipHwnd` kilka wywołań rzędu mikrosekund (`SetThreadDpiAwarenessContext` to zmiana pola wątku), `LowLevelHooksTimeout` to setki ms; brak pokazanego przekroczenia
  - `reject` (adversarial 15) nieaktualny wpis `_swallowedButtons` połyka zwolnienie w `app` — następne wciśnięcie tego przycisku, które przechodzi, usuwa wpis (`InputPolicy.OnPointer`), więc połknięte mogłoby być tylko zwolnienie bez widzianego wciśnięcia
  - `reject` (edge 7, claim „raz na przejście”) `Release()` z wynikiem `Failed` bez księgowania — po poprawce edge 2 księgowanie jest w `_releasePending`; ścieżka wyjątku poprawiona w edge 3
- Weryfikacja po poprawkach (UM760, końcowe drzewo): `dotnet build MediaStation.slnx -c Release` 0 ostrzeżeń, 0 błędów; `dotnet test MediaStation.slnx -c Release` 3399 zielonych (8 nowych); `tools/check-osk-netflix.ps1` kod 0 (`osk-netflix-evidence-20261114-024646`: DPI produktu `system`, kursor wypchnięty w 4 strony 0 px od krawędzi, klik wpisuje, „Usuń” kasuje, klik poza oknem przy zdjętym clipie połknięty, zero `oskWindowActivated`); `tools/check-netflix-dpad.ps1` kod 0 na krokach 1–17 (`netflix-dpad-evidence-20261114-024822`); `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` kod 0 w Windows PowerShell 5.1 i pwsh 7. `web/` i skrypty D-pada bez zmian, więc ich `merge_checks` nie dotyczą. `tools/check-netflix-pause.ps1` nie biegła (DW-166, poza `verify`).
- Architektura: AD-8 „Zbudowane [ticket 8.6]” dostało zdanie o zwolnieniu clipu (cudzy clip, ponowienie, wyjątek, crash) — nowy wyjątek rozstrzygnięty w tickecie, bez przebudowy reguły; wpis `event` w `.memlog.md`.

## Design Notes

- **Miejsce kliku (DW-220), wybór budowy (auto, 2026-11-14):** `pt` przycięty do `GetClipCursor` w `PointerStroke.LandX/LandY` (nie `GetCursorPos`, które w callbacku podaje pozycję sprzed zdarzenia; AD-8). Gdy system trzyma clip, klik ląduje w oknie; połknięty jest tylko klik przy clipu zdjętym przez innego. Test szwu: fabryka `PointerStroke` + `InputPolicy.OnPointer`.
- **Stan clipu:** `ClipCursorGate` trzyma `Current` (założony prostokąt), ostatni pomiar okna i flagę porażki; przy każdym wywołaniu (routing, zdarzenie myszy): brak `clipHwnd`/tryb ≠ `osk`/foreground obce → zwolnij; pomiar → nieważny → zwolnij (bez raportu); ważny i różny od `Current` albo clip systemu ≠ `Current` → załóż. Raport porażki tylko przy przejściu w porażkę.
- **Fokus z myszy:** baza pozycji w kontrolerze (reset w `Show`); okno podaje pozycję ekranową i klawisz pod kursorem z hit-testu, kontroler decyduje; WPF sam odświeża `MouseMove` po zmianie układu pod nieruchomym kursorem, więc reguła „pozycja inna niż poprzednia” jest jedyną ochroną.
- **Poza zakresem (DW do założenia, jeśli budowa potwierdzi):** otwarcie rzędu wariantów kursorem (long klik), prawy przycisk i kółko w panelu.

## Verification

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- expected: 0 błędów, 0 ostrzeżeń (warningsAsErrors)
- `dotnet test MediaStation.slnx -c Release` -- expected: wszystkie testy zielone, w tym nowe z macierzy
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` (na bieżącej maszynie UM760, kopia profilu Netflixa, CDP 9224) -- expected: kod 0; krok kursora i pomiar DPI w dowodzie, zero `oskWindowActivated`; „nie dotyczy” tylko z przyczyn wpisu 4 z dowodem zastępczym
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` (raz, z gałęzi) -- expected: kod 0 na krokach 1–17; „nie dotyczy” tylko z przyczyn spoza kodu (bramka „Kto ogląda?”, ekran `limit`, zajęta blokada foreground, brak sesji); skutek OSK nigdy

**Manual checks (if no CLI):**
- Plan ma wynik pomiaru DPI (`GetProcessDpiAwareness` opublikowanego exe; zgodność prostokąta okna i współrzędnych kursora na krawędzi clipu) oraz zapis, że monitor o skali innej niż systemowa jest ryzykiem przyjętym w DW-11 (data, (auto)) i punktem odbioru epiki.

## Auto Run Result

- **Podsumowanie:** pokazanie OSK wysyła `clipHwnd` okna OSK; clip jest stanowy (ważny prostokąt, przeliczenie przy zmianie okna, foreground i clipu systemu, wywołania Win32 w kontekście per-monitor v2); miejsce kliku to `pt` przycięty do `GetClipCursor` (`PointerStroke.LandX/LandY`), a zwolnienie idzie za wciśnięciem; panel bierze fokus pod kursorem tylko przy rzeczywistym ruchu, klik zatwierdza klawisz na zwolnieniu; okno ma widoczny kursor (DW-232) i hit-test z klawiszami rzędu wariantów (DW-240). Ran on UM760.
- **Pliki:** Core: `Orchestrator(.Osk).cs`, `PointerStroke.cs` (`PointerLanding`), `InputPolicy.cs`; App: `ClipCursorGate.cs`, `PointerInput.cs`, `PerMonitorDpiScope.cs`, `InputHub.cs`, `InputHubRoutingPort.cs`, `CompositionRoot.cs`, `NativeMethods.txt`, `WindowOskPort.cs`, `OskPanelModel.cs`, `OskPanelController.cs`, `OskWindow.xaml(.cs)`; testy Core i App; `tools/check-osk-netflix.ps1`; AD-8/AD-9, `deferred-work.md` (DW-11, DW-22, DW-220, DW-232, DW-240 `Update`; nowe DW-242, DW-243).
- **Przegląd:** 34 ustalenia (medium 7, low 21, false 6). Poprawione (patch): komentarze po angielsku, wymagany `foreground`, bramka i test `PerMonitorDpiScope`, szew punktu lądowania w Core, test hit-testu okna, poprawki AD. Odroczone: brak (DW-242, DW-243 zapisane przez budowę). Odrzucone z powodem w `Review Triage Log`.
- **Zalecenie przeglądu uzupełniającego:** `true`. Poprawione zostały trzy wpisy `medium` (wymagany probe foreground, szew punktu lądowania, hit-test okna), już po przeglądzie, a nie sprawdzone ponownie niezależnie; niezweryfikowane ryzyko: refaktor `PointerInput.PointerStrokeOf` → `PointerLanding.StrokeFor` i ścieżka hooka z fizyczną myszą i żyroskopem (kontrola używa ruchu wstrzykniętego).
- **Weryfikacja:** build 0/0, 3391 testów zielonych, `check-osk-netflix.ps1` kod 0, `check-netflix-dpad.ps1` kod 0 na krokach 1–17, pomiar DPI (UM760, 200%, `GetProcessDpiAwareness` = 1, prostokąt = `GetClipCursor` ±0 px).
- **Ryzyka:** monitor o skali innej niż systemowa niezmierzony (DW-11, ryzyko przyjęte, punkt odbioru epiki); zwolnienie clipu nad obcym oknem (Alt+Tab, UAC) bez dowodu na żywo (DW-243); otwarcie rzędu wariantów kursorem poza zakresem (DW-242).
