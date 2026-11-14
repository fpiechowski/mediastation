---
title: 'OSK zamyka się przy każdym wyjściu, a nowy dokument dostaje `osk` jeszcze raz'
type: 'feature'
ticket: '8'
created: '2026-11-14'
status: 'built'
baseline_revision: 'ae6fe407d648b04b6462f173e0ccf9aec91ed97c'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/tickets/epic-osk/tickets/story-osk-zamyka-sie-przy-kazdym-wyjsciu-a-nowy-dokument-dostaje-o.md'
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md'
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
  - '{project-root}/AGENTS.md'
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** (1) `textFocus{active:false}` aplikacji docelowej nie zamyka otwartej OSK (DW-227), a strona wysyła `false` także przy utracie aktywacji okna Edge (Home, Alt+Tab), więc sama reguła zamykałaby OSK przy obcym oknie. (2) Nowy dokument po reloadzie przy otwartej OSK nie dostaje `osk{active:true}` (DW-112, część druga). (3) Kolejność `HideOsk` względem komend okiennych ginie między routerem a WindowManagerem (DW-231), nieudane pokazanie okna nie wraca do Orchestratora (DW-233), a litera z kolejki portu może dojść do strony po zamknięciu (DW-237).

**Approach:** Core: nowy powód `textFocusLost` i ponowne `SendPageOsk{active:true}` po `PageSessionReady`. PageRuntime: `focusout` pola, które zostaje `document.activeElement`, nie jest faktem (AD-7). App: port OSK przyjmuje `HideOsk` synchronnie w wątku routera i odrzuca wszystko dla zamkniętego `showId`; WindowManager ma jedną kolejkę FIFO dla komend okiennych i widoczności OSK; nieudane pokazanie prosi o zamknięcie jak `Back`.

## Boundaries & Constraints

**Always:**
- Reguła i kolejność z AD-8 („Utrata pola”, „Siatka wyjść”) oraz AD-9 i AD-7 (punkt „Utrata aktywacji okna nie jest faktem”) są wiążące; kod ma być z nimi zgodny, nie odwrotnie.
- `textFocusLost` zamyka tylko, gdy w kroku OSK jest otwarta z celem `web(appId)` tej aplikacji i `Foreground`; `false` przy zamkniętej OSK, fakt innej aplikacji i `true` przy otwartej niczego nie zamykają. Zamknięcie to `[HideOsk, SendPageOsk{false}, SetInputRouting]` jak „Gotowe”, wpis `oskClosed` z `reason: textFocusLost`.
- Ponowne `osk{active:true}` po `PageSessionReady` tylko dla aplikacji `web` w `Foreground` z otwartą OSK tej aplikacji; `adoptionPending` ustawione jawnie po zdjęciu flagi (czyli `false`).
- `HideOsk` jest pierwszą komendą kroku, a po nim `SendPageOsk{false}` (dla celu `web`), przed komendami okiennymi i `SendPagePause` w każdym zamknięciu: Home, przełączenie z zewnątrz na shell i na aplikację, wyjście, awaria, `Failed`, zamknięcie aplikacji docelowej.
- Brak tekstu i klawisza w logu, Events i komendach (AD-9, AD-13). Komentarze, nazwy i logi po angielsku. Wyjątek nie opuszcza portu ani wątku WindowManagera (AD-4).
- Nowe wartości zamkniętych list (powód `textFocusLost`; powód porzucenia `closed` w `oskActionDropped`; powód `timeout` w `textInsertDropped`) dopisujesz do AD-9/AD-8 w gałęzi sam, ze znacznikiem `[ticket 8.8, 2026-11-14 (auto)]`; przebudowy reguły ani kodu wbrew AD-8, AD-9, AD-14 nie robisz (wtedy zgłoś `blocked`).

**Never:**
- Nie zmieniać sygnatur `IForegroundTextSink` ani `IWebTextSink` (DW-249 idzie do sweepu 8.11 przez Winstona); nie dotykać `ForegroundTextSink`.
- Nie zmieniać listy CDP z AD-1 ani obserwatora `attributes` w PageRuntime.
- Nie używać `Show()`, `Hide()`, `SetForegroundWindow` ani `SW_SHOW` dla okna OSK (AD-9); nie dodawać operacji zasilania ani ekranu.
- Nie zamykać OSK przy `PageSessionReady` ani przy skasowaniu `HasTextFocus`; reload bez pola nie zamyka OSK.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Utrata pola przy otwartej OSK | OSK nad `web(netflix)`, `PageTextFocusReported(netflix,false)` | `[HideOsk(showId), SendPageOsk{false}, SetInputRouting app]`, `oskClosed textFocusLost`, `pageTextFocusHandled` | Brak |
| `false` przy zamkniętej OSK | OSK zamknięta, `false` | Bez komend, bez `oskClosed`/`oskIgnored` | Brak |
| `false` innej aplikacji | OSK nad netflix, `false` appId plex | Bez komend, OSK otwarta | Aplikacja nie jest `Foreground`: `ignored` |
| Nowy dokument | OSK otwarta nad netflix, `PageSessionReady(netflix)` | `SendPageOsk{active:true, adoptionPending:false}`, OSK otwarta | Brak |
| Sesja gotowa przy zamkniętej OSK albo w `Background` | `PageSessionReady` | Bez `SendPageOsk`; `Background` dalej dostaje `SendPagePause` | Brak |
| Zamknięcie aplikacji docelowej | OSK otwarta, `CloseApp` / `StopApp` | `HideOsk` pierwszy, przed komendami okiennymi i `SendPagePause` | Brak |
| Strona traci aktywację okna | `focusout` pola, `document.activeElement` to nadal to pole | Nic nie idzie do hosta | Brak |
| `blur()` pola | pole traci fokus w dokumencie | `textFocus{false}`, także gdy `document.hasFocus()` jest `false` | Brak |
| Router: `[HideOsk, ShowShell]` | okno UI zajęte, port nie wykonał kolejki | widoczność OSK wchodzi do WindowManagera przed `ShowShell` | Brak |
| Litera po `HideOsk` | `Deliver` i kliknięcie myszą w kolejce portu przed `OnHide` | nic nie trafia do `TextSink` | `oskActionDropped reason: closed` |
| `Show` po `Hide` tego samego `showId` | `Hide(n)` przyszło, zanim wątek okna wykonał `Show(n)` | okno nie jest pokazane | `info oskShowSkipped` |
| Nieudane pokazanie | WindowManager: `WindowNotFound`, `Unexpected`, `notVisible` | port wysyła `OskCloseRequested(showId, Back)` | `warn oskShowFailed` |
| `Input.insertText` bez odpowiedzi | renderer zawieszony > 2 s | wysyłka anulowana | `warn textInsertDropped reason: timeout` |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs` -- `OskReasons`, `CloseOsk(reason, restoreRouting)`, `CloseOskAfterExit` (siatka wyjść, już daje `HideOsk` + `SendPageOsk{false}` jako pierwsze komendy kroku), `PageOsk(app, active)`; tu dochodzi `OskReasons.TextFocusLost`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs` -- `OnPageTextFocus`: `false` aplikacji docelowej przy `_osk` z tym `AppId` i `_mode == InputMode.Osk` woła `CloseOsk(TextFocusLost, restoreRouting: true) with { TextFocus = handled }`; pamięć `_textFocusApp` aktualizowana jak dotąd.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs` -- `OnPageSessionReady`: po zdjęciu `AdoptionPending` dokłada `PageOsk(app, true)`, gdy `_osk` jest otwarta nad tą aplikacją (`web`, `Foreground`, `_mode == Osk`); dzisiejsze wyjścia (`Background` → `SendPagePause`, tytuł → snapshot) zostają.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs` -- `Handle`: `CloseOskAfterExit` przed `WithManagedWindows` i polityką foreground; `Decide` (Orchestrator.Foreground.cs) schodzi z `Foreground` już w kroku, więc siatka widzi przełączenie z zewnątrz.
- `web/page/runtime/text-focus.ts` -- `watchTextFocus`, listener `focusout`; dochodzi: `focusout`, po którym `win.document.activeElement === target`, nic nie zmienia (okno straciło aktywację). Testy: `web/page/runtime/text-focus.test.ts`, także `runtime.test.ts`, `bundle.dom.test.ts` i `web/page/drivers/netflix/text-focus.test.ts` nie mogą się wywrócić. `onOskClosed` drivera Netflixa (`web/page/drivers/netflix/driver.ts`, ok. linii 1130) zdejmuje fokus przez `blur()`: ma dalej dawać `false` (OSK jest już zamknięta, Orchestrator go ignoruje).
- `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- jeden FIFO na wątek okna (`Enqueue`/`Drain`/`Process`, `OnShow`/`OnHide`/`OnDeliver`/`OnPointer`/`Perform`/`Type`/`Delete`). `IOskSurface.Hwnd` jest znany od utworzenia okna.
- `src/MediaStation.App/Platform/Window/IOskWindowVisibility.cs`, `Win32WindowManagerPort.cs`, `OskWindowExecutor.cs` -- widoczność OSK; WindowManager ma dwie kolejki (`_queue` komend okiennych i `_oskQueue`), `Drain` opróżnia najpierw pierwszą (stąd `HideOsk` ląduje po `ShowShell`, DW-231).
- `src/MediaStation.App/Orchestrator/CommandRouter.cs` -- `Dispatch` wysyła komendy z kroku po kolei w wątku Orchestratora (`ShowOsk`/`HideOsk` do `IOskPort`, `WindowCommand` do WindowManagera); nie zmieniać.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.TextSink.cs` -- `InsertTextAsync`, `DeleteBackwardAsync`, `DropText`; `CdpSession.SendAsync(method, parameters, CancellationToken)` ma już token.
- `src/MediaStation.App/CompositionRoot.cs` -- składa `Win32WindowManagerPort`, `WindowOskPort`, `CommandRouter`; `windowManager.HideOsk(oskHwnd, 0)` przy starcie musi dalej działać.
- Testy do rozszerzenia: `tests/MediaStation.Core.Tests/OrchestratorOskTests.cs`, `OrchestratorOskPageTests.cs`, `OrchestratorTextFocusTests.cs` (wzorce `WebWithOsk`, `WebWithOskSettled`, `Exit`, `OrchestratorTestSupport`), `WindowOskPortTests.cs` (`FakeSurface`, `FakeVisibility`, `FakeSink`), `WindowCommandExecutorTests.cs`, `OskWindowExecutorTests.cs`, `BrowserHostTests.Osk.cs`, `CommandRouterTests.cs`.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs`, `Orchestrator.TextFocus.cs` -- `OskReasons.TextFocusLost = "textFocusLost"` i zamknięcie przy utracie pola według macierzy -- DW-227.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs` -- `SendPageOsk{active:true, adoptionPending:false}` po `PageSessionReady` przy otwartej OSK nad tą aplikacją -- DW-112 część druga.
- [x] `web/page/runtime/text-focus.ts` (+ Vitest) -- `focusout` z polem, które zostaje `activeElement`, nic nie wysyła i nie zdejmuje stylu; `blur()` pola wysyła `false`, także przy `document.hasFocus() === false`; pole na pole i `focusin` bez zmian -- AD-7 „Utrata aktywacji okna nie jest faktem”.
- [x] `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- `Show` i `Hide` zapisują synchronnie w wątku wołającego najwyższy zażądany `showId`; `Hide` aktualnego pokazania przekazuje widoczność do WindowManagera od razu (zanim wątek okna wykona kolejkę), zapamiętuje `closedThrough`; w wątku okna `OnShow` pomija `showId <= closedThrough` (`info oskShowSkipped`), `OnDeliver`/`OnPointer`/`Type`/`Delete` porzucają wszystko dla takiego `showId` (`oskActionDropped reason: closed`); `OnHide` nie woła już drugi raz widoczności; nieaktualny `Hide` zostaje `oskHideIgnored`. Nieudane pokazanie z WindowManagera (zdarzenie `OskShowFailed` w `IOskWindowVisibility`, wołane z wątku WindowManagera) daje `warn oskShowFailed {showId, ...}` i `OskCloseRequested(showId, Back)` -- DW-231, DW-233, DW-237, „Akcja po zamknięciu nie wpisuje niczego”.
- [x] `src/MediaStation.App/Platform/Window/Win32WindowManagerPort.cs` (+ `IOskWindowVisibility.cs`) -- jedna kolejka FIFO dla `WindowCommand` i próśb o widoczność OSK, wykonywana w kolejności kolejkowania; `FailQueued` obejmuje oba rodzaje; `ShowOsk`/`HideOsk` bez zmian dla wołających; zdarzenie `OskShowFailed(showId)` po nieudanym `Show` (także gdy port padł) -- DW-231. Test kolejności rzeczywistego wykonania (komenda okienna i `Hide` w jednej kolejce) bez prawdziwego okna: dopuszczalny nowy wewnętrzny konstruktor z `IWindowApi` albo wydzielona mała klasa kolejki.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.TextSink.cs` -- termin 2 s na `Input.insertText` i na parę klawiszy „Usuń” (`CancellationTokenSource`), po terminie `warn textInsertDropped {appId, reason: timeout}`; inne przerwania zostają `sendFailed` -- DW-237.
- [x] `tests/MediaStation.Core.Tests/*` -- patrz macierz; w szczególności: Home, przełączenie z zewnątrz na shell, na aplikację i na obce okno (nic się nie zmienia), wyjście (`CdpLost`, `ProcessExited`, `PageVersionRejected`, wznowienie), `Failed`, zamknięcie aplikacji docelowej (`CloseApp`/`StopApp`) -- `HideOsk` pierwsze, `SendPageOsk{false}` zaraz po nim, przed komendami okiennymi i `SendPagePause`; `PageSessionReady` z otwartą i zamkniętą OSK i w `Background`; `textFocus{false}` przy otwartej i zamkniętej OSK, innej aplikacji, w `Background`, po reloadzie bez `false`; `Keyboard` i Action po zamknięciu nic nie wpisują; test `CommandRouter` + port + fałszywy WindowManager pokazuje, że widoczność OSK wchodzi do WindowManagera przed `ShowShell`, gdy wątek okna jeszcze nie ruszył; test `OskCloseRequested` po nieudanym pokazaniu; testy portu dla `closedThrough`; test terminu `insertText` w `BrowserHostTests.Osk.cs`.

**Acceptance Criteria:**
- Given OSK otwarta nad `web(netflix)`, when host zgłasza `textFocus{false}` netflixa, then krok zawiera `HideOsk`, `SendPageOsk{false}`, routing powrotny, a ślad to `oskClosed` z `textFocusLost`.
- Given OSK otwarta, when `PageSessionReady` tej aplikacji, then `SendPageOsk{active:true, adoptionPending:false}` i OSK zostaje otwarta.
- Given każde wyjście z listy macierzy, when krok się wykonuje, then `HideOsk` jest pierwszą komendą kroku.
- Given strona z polem, które zostaje `activeElement` po utracie aktywacji okna, when przychodzi `focusout`, then host nie dostaje `textFocus`.
- Given `[HideOsk, ShowShell]` z jednego kroku i zajęty wątek okna, when router wykona komendy, then WindowManager dostaje prośbę o ukrycie OSK przed `ShowShell`.
- Given kolejka portu z literami i `HideOsk` tego `showId`, when wątek okna je wykonuje, then żaden znak nie trafia do `TextSink`.
- Given WindowManager nie pokazał okna OSK, when port dostaje wynik, then Orchestrator dostaje `OskCloseRequested(showId, Back)`.
- `dotnet test` i w `web/` `npm run contracts`, `npm run typecheck`, `npm test` przechodzą.

## Implementation Notes

Maszyna: ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-14, Build 8.8 (Amelia), gałąź worktree `weekly-willow`.

**Zmiany**

- Core: `OskReasons.TextFocusLost`; `OnPageTextFocus` zamyka OSK (`CloseOsk(TextFocusLost, restoreRouting: true)`) przy `false` aplikacji `web` w `Foreground`, będącej celem otwartej OSK w trybie `osk`; `OnPageSessionReady` dokłada `SendPageOsk{active:true, adoptionPending}` (flaga po zdjęciu, czyli `false`) dla `web` w `Foreground` z otwartą OSK. Siatka wyjść (`CloseOskAfterExit`) bez zmian: dokładam testy kolejności.
- PageRuntime: `focusout` z polem, które zostaje `document.activeElement`, nic nie wysyła i nie zdejmuje stylu; `blur()` dalej daje `false`, także przy `document.hasFocus() === false`.
- App: `WindowOskPort.Hide` synchronicznie (blokada `_gate`) zapisuje `closedThrough` i przekazuje schowanie do WindowManagera od razu; `OnShow` pomija `showId <= closedThrough` (`oskShowSkipped`), sprawdzenie i `ShowOsk` do WindowManagera to jeden krok pod blokadą; Action, klik, znak i „Usuń” dla zamkniętego albo nieudanego pokazania są porzucane (`oskActionDropped reason: closed`); `OnHide` tylko zeruje panel; nieaktualny `Hide` to `oskHideIgnored`. `IOskWindowVisibility.OskShowFailed(showId)` (z wątku WindowManagera, także gdy port martwy) daje `warn oskShowFailed` i `OskCloseRequested(showId, Back)`. Nowa klasa `WindowManagerQueue` (jedna kolejka FIFO komend okiennych i próśb o widoczność OSK) w `Win32WindowManagerPort`; `FailQueued` obejmuje oba rodzaje. `BrowserHost.TextSink`: termin 2 s na `Input.insertText` i na parę „Usuń” (`warn textInsertDropped reason: timeout`).
- Architektura (zmiana AD w budowie, `[ticket 8.8, 2026-11-14 (auto)]`): AD-9 „Zamknięcie i widoczność [ticket 8.8]”, nowe wartości zamkniętych list (`closed`, `timeout`), „Utrata pola” zbudowane; wpis `event` w `.memlog.md`. Rejestr: `Update` w DW-112, DW-227, DW-231, DW-233, DW-237.
- Kontrola: `tools/check-osk-netflix.ps1` rozszerzona o liczenie `textFocus false` przy wpisywaniu (po krokach 3-4b), krok 6b (nowy dokument przy otwartej OSK) i krok 6c (obce okno na wierzchu).

**Decyzje (auto)**

- (auto) `CloseApp` i `RestartApp` biorą tylko aplikację w `Background` albo `Failed` (`OnStop`), więc nad aplikacją z otwartą OSK (`Foreground`) są ignorowane i OSK zostaje; „zamknięcie aplikacji docelowej” z planu to w praktyce `ProcessExited`, `CdpLost` i `PageVersionRejected`, które siatka wyjść już zamyka z `HideOsk` pierwszym. Test `Closing_the_target_app_while_the_keyboard_is_open_is_ignored_and_the_keyboard_stays_open` to utrwala. Reguły AD-8 nie zmieniałem.
- (auto) Pokazanie, którego WindowManager nie pokazał, port uznaje za nieużywalne (Action, klik i znaki odrzucane jak po zamknięciu), a `Hide` Orchestratora wciąż idzie do WindowManagera (ukrycie okna, które mogło się pokazać częściowo, `notVisible`).
- (auto) `IOskSurface.Hwnd` port czyta raz w konstruktorze (uchwyt znany od utworzenia okna), bo `Hide` woła WindowManagera w wątku wołającego.
- (auto) Test `OrchestratorTextFocusTests.Active_app_remembers_the_end_of_the_fact_without_commands_or_a_snapshot` zakładał starą regułę (otwarta OSK ignoruje `false`); używa teraz zamkniętej OSK (`WithFocus`), a przypadek otwartej OSK pokrywa `OrchestratorOskClosingTests`.
- Nie zmieniałem sygnatur `IForegroundTextSink` i `IWebTextSink` (DW-249), `ForegroundTextSink`, listy CDP z AD-1 ani obserwatora `attributes`.

**Weryfikacja (ran on UM760)**

- `dotnet test` (cały zestaw): 3478 z 3478 zielone (Core.Tests i App.Tests), przy braku otwartego Notatnika. Nowe i zmienione testy: `OrchestratorOskClosingTests` (utrata pola, ponowne `osk` po `PageSessionReady`, kolejność `HideOsk`/`SendPageOsk{false}` przy Home, przełączeniu z zewnątrz na shell i na aplikację zarządzaną, obcym oknie, `CdpLost`, `ProcessExited`, `PageVersionRejected`, wznowieniu, `Failed`), `WindowOskPortTests` (Hide od razu, `closedThrough`, `oskShowSkipped`, porzucanie po zamknięciu, nieudane pokazanie), `WindowManagerQueueTests` (jedna kolejka, kolejność wykonania), `CommandRouterTests` (`HideOsk` przed `ShowShell`, gdy wątek okna nie ruszył), `BrowserHostTests.Osk` (termin 2 s).
- `web/`: `npm run contracts`, `npm run typecheck`, `npm test` (52 pliki, 1974 testy) kod 0; `text-focus.test.ts` dostał przypadki utraty aktywacji okna, `blur()` przy `hasFocus() === false` i powrotu aktywacji.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, potem `tools/check-osk-netflix.ps1` z gałęzi: kod 0 (dwa przebiegi, ostatni z krokami 6b i 6c; dowody `osk-netflix-evidence-20261114-061120` i `...-061408` w `%LOCALAPPDATA%\MediaStation\logs`). Pomiary: wpisywanie i kasowanie (kroki 3, 4b) dało 0 faktów `textFocus{false}`, więc reguła DW-227 nie zamyka OSK w trakcie (bez `blocked`); Home trzy razy: `oskClosed exit`, potem `false` z `blur()` dochodzi jako `ignored`; krok 6b: nowy dokument przy otwartej OSK dał drugie `pageOskDelivered {active: true}` (`oskActiveDelivered` 1), OSK zostało otwarte i widoczne, `false` ze starego dokumentu nie zdążył przed `pagehide` (zamknięcia `textFocusLost` nie było), a nowy dokument nie miał pola z fokusem (`activeIsField` false), więc „pole w `input-active`” po reloadzie nie było do sprawdzenia, OSK zostaje do Back (AD-8); krok 6c: z pulpitem na wierzchu `document.hasFocus()` false, pole nadal `activeElement`, 0 faktów `textFocus`, OSK otwarta, po powrocie pole `input-active` bez ringu; pomiar `focusout`: `activeElement` odróżnia utratę aktywacji okna od `blur()`. Zero wpisów `oskWindowActivated`; brak wpisanego tekstu w logu i dowodach.
- `tools/check-netflix-dpad.ps1` z gałęzi: kod 0, kroki 1-17 (dowody `netflix-dpad-evidence-20261114-061610`); krok 15 (`-EpisodePrompts`) nie dotyczy bez tego przełącznika, jak zawsze.
- Alt+Tab (zamiast pulpitu) nie był mierzony osobno: obce okno na wierzchu daje to samo `focusout` bez zmiany `activeElement`; kontrola używa pulpitu (`GetShellWindow`), bo nie dotyka cudzych okien.

**Niezweryfikowane / ryzyko**

- Test kolejności `HideOsk` przed komendami `leaveCommands` (oczekujące opuszczenie innej aplikacji) nie ma scenariusza w Orchestratorze: OSK otwarta nad aplikacją B wymaga braku oczekujących opuszczeń (`LaunchApp` i Home kończą wszystkie), więc `HideOsk` jest pierwszy w każdym osiągalnym kroku.
- `Hide` portu woła WindowManagera pod blokadą `_gate` (kolejkowanie, bez czekania na Win32), a zdarzenie `OskShowFailed` bierze tę samą blokadę na wątku WindowManagera: bez zagnieżdżenia odwrotnego, więc bez zakleszczenia. Brak testu wielowątkowego wyścigu `Hide` z `OnShow` poza deterministycznym przypadkiem „Hide w trakcie `Present`”.
- Monitor o skali innej niż systemowa, UM760 pod odbiór epiki: bez zmian względem wcześniejszych wpisów.

**Po przeglądzie (Build 8.8, ran on UM760)**

- Sprostowanie do „Weryfikacji” wyżej: w przebiegu końcowym `check-osk-netflix.ps1` autofokus Netflixa po reloadzie przy otwartej OSK raz przychodził, a raz nie. Kontrola dostała więc krok pewny: gdy nowy dokument nie ma pola z fokusem, ustawia je sama (`focusedByCheck` w dowodzie) i mierzy `input-active` bez ringu, a OSK zostaje otwarta. Przebiegi końcowe: `osk-netflix-evidence-20261114-062738` i `-064049`, kod 0.
- Krok 6c mierzy też zwolnienie clipu przy obcym oknie (DW-243): `GetClipCursor` to cały ekran, a po powrocie Edge clip znów równa się oknu OSK; odmowa systemu przy wynoszeniu obcego okna to `nie dotyczy` (kod 2), a nie przejście.
- Patche z przeglądu: testy prawdziwego `Win32WindowManagerPort` w `OskWindowHarnessTests` (`OskShowFailed`, `oskWindowHidden` przed `ShowShell`), poprawione podsumowanie `WindowOskPort`, zdanie o niezmienniku w `IOskWindowVisibility`, opis terminu 2 s („czekanie anulowane, znak niepotwierdzony”), angielskie nazwy testów w `text-focus.test.ts`, nazwa testu stałej `textFocusLost`.
- Rejestr: DW-112, DW-227, DW-233, DW-237, DW-243 zamknięte; DW-231 zostaje w części pomiaru widoczności (sweep 8.11); DW-249 przeniesione do sweepu 8.11 (kształt portu wymaga Winstona); DW-250 część (1) do 8.9, część (2) do odbioru epiki (decyzje (auto), 2026-11-14).


## Plan Change Log

## Review Triage Log

### 2026-11-14 — Review pass
- verdicts: 21 findings — high 0, medium 2, low 9, false 10, maybe-false 0
- findings:
  - `[low]` `[patch]` blind-hunter: `Hide`/`OnShow` wołają `_visibility` pod `_gate`, a `OskShowFailed` może wrócić synchronnie (port martwy) — Monitor jest wejściowy, `_post` tylko kolejkuje, więc zakleszczenia nie ma; poprawka: jedno zdanie niezmiennika w `IOskWindowVisibility`.
  - `[medium]` `[patch]` blind-hunter: brak testu z prawdziwą kolejką/portem WindowManagera (jedna kolejka FIFO, `OskShowFailed`) — `WindowManagerQueueTests` testuje klasę osobno, ale podpięcie w `Win32WindowManagerPort` i zdarzenie nie mają testu; poprawka: testy w `OskWindowHarnessTests` (razem z verification-gap).
  - `[medium]` `[patch]` verification-gap: prawdziwy `Win32WindowManagerPort` nie jest sprawdzony na `OskShowFailed` ani na kolejność `HideOsk` przed `ShowShell` — stopped-port test nie subskrybuje zdarzenia, a testy routera używają fałszywego WindowManagera; poprawka jak wyżej.
  - `[low]` `[patch]` blind-hunter, edge-case-hunter: termin 2 s anuluje tylko oczekiwanie na odpowiedź, ramka już zapisana mogłaby dojść do strony; opis „wysyłka anulowana” przesadza — poprawka: sformułowanie w kodzie, AD-9 i DW-237 („nieudane potwierdzenie”, ramka mogła wyjść).
  - `[false]` `[reject]` blind-hunter, edge-case-hunter: połowa „Usuń” przy terminie zostawia klawisz wciśnięty — obie ramki (`rawKeyDown`, `keyUp`) są zapisane synchronnie przed pierwszym `await`, termin dotyczy tylko odpowiedzi, więc zawieszonego klawisza nie powstaje.
  - `[false]` `[reject]` blind-hunter: `focusout` przy remoncie pola (React) wysyła `false` i zamyka OSK — to samo dawał kod przed zmianą (zawsze `false`), a nowa reguła tylko zawęża; mignięcie opisuje AD-8 jako przyjęte, a pomiar na żywo (wpisywanie z aktualizacją wyników) dał 0 faktów.
  - `[false]` `[reject]` blind-hunter: komentarz w `OnPageSessionReady` o fladze „ustawionej jawnie” myli — kod czyta flagę po zdjęciu i przekazuje ją jawnie do `SendPageOsk`, zgodnie z opisem wpisu i AD-14.
  - `[low]` `[reject]` blind-hunter: pominięte logi (`OnHide` bez `oskHideIgnored`, `Hide` po `Dispose`, `Move`/`Down` bez logu) — nieaktualny `Hide` loguje się z wątku wołającego, a log ruchu myszy zalałby plik; fix to dodatkowe gałęzie.
  - `[low]` `[patch]` blind-hunter: podsumowanie klasy `WindowOskPort` jest uszkodzone (`</para>` w środku zdania) i nieaktualne (jedna kolejka, hide omija ją) — poprawka: przepisane podsumowanie.
  - `[low]` `[patch]` blind-hunter: nazwy nowych testów i komentarz w `text-focus.test.ts` po polsku, wbrew `languages.toml` — poprawka: tłumaczenie dopisanych.
  - `[low]` `[patch]` blind-hunter: nazwa testu `The_reason_of_a_lost_text_field_is_text_focus_lost_and_nothing_else_in_the_trace_carries_text` zapowiada więcej, niż sprawdza — poprawka: zmiana nazwy.
  - `[low]` `[patch]` blind-hunter: werdykt PASS kontroli twierdzi „obce okno niczego nie zmienia”, choć 6c przy odmowie systemu tylko notuje — poprawka: odmowa to `Stop-NotApplicable` z powodem (wykonane w skrypcie).
  - `[low]` `[reject]` blind-hunter: werdykt PASS mówi „OSK zostaje otwarta”, a zamknięcie `textFocusLost` w kroku 6b jest tylko notatką — AD-8 uznaje je za bezpieczny kierunek i pomiar; zmiana tekstu werdyktu to szum.
  - `[false]` `[reject]` blind-hunter: krok 6c twierdzi DW-243 bez zmiany źródła bramki clipu — krok mierzy zachowanie istniejące (żywy dowód), który właśnie był brakujący; zmiana źródła nie jest potrzebna.
  - `[low]` `[reject]` edge-case-hunter: `Hide` zaakceptowany między `IsUnusable` a wywołaniem ujścia w `Type`/`Delete` przepuści jeden znak — to okno mikrosekund, równoważne znakowi wpisanemu tuż przed Home; blokada przez wywołanie ujścia to zmiana projektu dla znikomego zysku.
  - `[false]` `[reject]` edge-case-hunter: spóźnione `textFocus{false}` starego dokumentu po `PageSessionReady` zamknie OSK — AD-8 („Reload”) opisuje to jako bezpieczny kierunek i wynik pomiaru; na żywo nie zdążyło (krok 6b).
  - `[false]` `[reject]` edge-case-hunter: OSK zostaje otwarta nad stroną bez pola po reloadzie — przyjęte w opisie wpisu i AD-8 (2026-11-13 (auto)), Back albo „Gotowe” ją zamyka.
  - `[false]` `[reject]` edge-case-hunter: `Hide` po `Dispose` jest pomijany — `Dispose` to koniec procesu (okno ginie z nim), wcześniej `Enqueue` też wracał po `Dispose`.
  - `[false]` `[reject]` verification-gap (Other): `OnShowFailed` może zamknąć nowsze pokazanie — `OskCloseRequested` niesie `showId` nieudanego pokazania, a Orchestrator odrzuca inny `showId` jako `staleShowId`.
  - `[false]` `[reject]` intent-alignment (opis): „zamknięcie aplikacji docelowej” — `CloseApp` i `RestartApp` biorą tylko aplikację w `Background`/`Failed`, więc nad otwartą OSK są ignorowane; zamknięcie procesu to `ProcessExited`, `CdpLost`, `PageVersionRejected`, które siatka zamyka z `HideOsk` pierwszym (testy w `OrchestratorOskClosingTests`); decyzja (auto) już w Implementation Notes.
  - `[false]` `[reject]` intent-alignment (opis): pole w `input-active` po reloadzie bywa ustawiane przez kontrolę — kontrola mierzy, że nowy dokument zna stan otwartej OSK; autofokus Netflixa nie zawsze przychodzi, a bez pola OSK zostaje otwarta (przyjęte, AD-8).

## Design Notes

- Dlaczego `Hide` przekazuje widoczność od razu: wątek okna (UI) wykonuje kolejkę portu później niż router wysyła komendy okienne, więc `SetWindowPos`/`SW_HIDE` OSK lądował po `ShowShell`. Samo przestawienie kolejności w `Drain` tego nie naprawia, bo prośba o ukrycie jeszcze nie istnieje. `Show` zostaje w wątku okna (Reposition i Present muszą być przed pokazaniem), więc `Hide` wyprzedzający `Show` tego samego `showId` zostawia `closedThrough`, a `OnShow` pomija pokazanie.
- Wzór zapisu do kolejki WindowManagera: `record struct` z `WindowCommand?` albo `OskVisibilityRequest?`; `Drain` pyta po kolei, w kolejności kolejkowania.

## Verification

**Commands:** (ran on UM760, 2026-11-14, po patchach z przeglądu)
- `dotnet test` -- 3480 z 3480 zielone (App.Tests i Core.Tests), przy braku otwartego Notatnika.
- w `web/`: `npm run contracts`, `npm run typecheck`, `npm test` -- kod 0 (52 pliki, 1974 testy).
- `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` w Windows PowerShell 5.1 i `pwsh` 7 -- kod 0 (zmieniono `tools/check-osk-netflix.ps1`).
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, potem `tools/check-osk-netflix.ps1` -- kod 0 (przebiegi `osk-netflix-evidence-20261114-062738` i `-064049`): Home 3 razy z otwartą OSK pokazuje ekran główny bez OSK; reload przy otwartej OSK daje drugie `pageOskDelivered {active: true}` i pole w `input-active` bez ringu; wpisywanie i kasowanie dają 0 faktów `textFocus{false}`; obce okno na wierzchu: 0 faktów, OSK otwarta, clip zwolniony i przywrócony; zero `oskWindowActivated`; brak wpisanego tekstu w logu i dowodach.
- `tools/check-netflix-dpad.ps1` z gałęzi (`netflix-dpad-evidence-20261114-061610`) -- kod 0, kroki 1-17, `problems` i `excluded` puste; krok 15 (`-EpisodePrompts`) bez przełącznika nie dotyczy, jak zawsze. `check-netflix-pause.ps1` nie biegła (DW-166, poza `verify`).

**Manual checks (if no CLI):**
- Alt+Tab fizyczny nie był mierzony osobno: obce okno na wierzchu (pulpit) daje stronie to samo `focusout` bez zmiany `activeElement`.
- Monitor o skali innej niż systemowa i okna `foreground` (Moonlight, Plex) zostają w odbiorze epiki na UM760.

## Auto Run Result

**Status:** built, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-14.

**Zmiana:** `textFocus{false}` aplikacji `web` będącej celem otwartej OSK zamyka ją (`textFocusLost`); `PageSessionReady` przy otwartej OSK wysyła `osk{active:true}` jeszcze raz; PageRuntime nie zgłasza `false` przy utracie aktywacji okna; port OSK przekazuje schowanie do WindowManagera synchronicznie i odrzuca wszystko dla zamkniętego `showId`; WindowManager ma jedną kolejkę FIFO; nieudane pokazanie zamyka OSK jak Back; `Input.insertText` i „Usuń” mają termin 2 s.

**Pliki:** `Orchestrator.Osk.cs`, `Orchestrator.TextFocus.cs`, `Orchestrator.Leave.cs` (Core); `WindowOskPort.cs`, `IOskWindowVisibility.cs`, `Win32WindowManagerPort.cs`, nowy `WindowManagerQueue.cs`, `BrowserHost.TextSink.cs` (App); `web/page/runtime/text-focus.ts`; testy (`OrchestratorOskClosingTests`, `WindowManagerQueueTests`, `WindowOskPortTests`, `CommandRouterTests`, `BrowserHostTests.Osk`, `OskWindowHarnessTests`, `OrchestratorTextFocusTests`, `text-focus.test.ts`); `tools/check-osk-netflix.ps1`; AD-7, AD-8, AD-9, `.memlog.md`, `deferred-work.md`.

**Przegląd (thorough, 4 soczewki):** 21 ustaleń: high 0, medium 2 (jeden wpis), low 9, false 10. Patche: testy prawdziwego portu WindowManagera, podsumowanie klasy portu, niezmiennik w interfejsie, opis terminu 2 s, angielskie nazwy testów, nazwa testu stałej, `nie dotyczy` przy odmowie obcego okna. Odrzucone (z uzasadnieniem w `Review Triage Log`): brak logów w gałęziach pomijanych, tekst werdyktu przy `textFocusLost` w 6b, okno mikrosekund między `IsUnusable` a ujściem, spóźnione `false` starego dokumentu (AD-8 uznaje), OSK nad stroną bez pola po reloadzie (przyjęte), `Hide` po `Dispose`, remont pola (AD-8), `OnShowFailed` a nowsze pokazanie (Orchestrator odrzuca `staleShowId`), `CloseApp` przy OSK (ignorowane w `Foreground`).

**Follow-up review recommended:** false (jeden patch o wadze medium, bez high).

**Ryzyka resztkowe:** okno `foreground` bez wiedzy o polu (DW-250) i zaległość kolejki `ForegroundTextSink` (DW-249) zostają; autofokus Netflixa po reloadzie bywa spóźniony, wtedy OSK zostaje nad stroną bez pola do Back (przyjęte w AD-8); mignięcie przy podmianie pola przez stronę (AD-8); `CloseApp` nad aplikacją z otwartą OSK jest ignorowane, bo aplikacja jest w `Foreground`.

## Independent review

**Przebieg:** Review 8.8, 2026-11-14 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). `bmad-review`, pełny przegląd diffu `ae6fe40..a6c58b7` (bez wskazanych soczewek): adversarial, edge-case-hunter (z tym planem jako `claims`), verification-gap; structure i prose nie dotyczą (treść to kod). Sekcji przeglądu z budowy nie brałem za dowód. 25 ustaleń (adversarial 16, edge-case-hunter 8, verification-gap 1); po złączeniu tych samych ustaleń z kilku soczewek: 5 patch, 3 defer, 11 reject.

**Patch**

- adversarial, edge-case-hunter (twierdzenie z AD-7), verification-gap: `text-focus.ts` od 8.8 pomija `focusout` przy utracie aktywacji okna, a Chromium nie daje `focusout` dla pola zdjętego (`blur()`, usunięcie) w oknie bez aktywacji. Wtedy `focused` zostaje `true`, `false` nie idzie, a następne wejście w pole jest połykane jako powtórzenie (`focused === sent`): OSK nie otwiera się sama, `Keyboard` daje `noTextFocus`. Test z `hasFocus()` tego nie widział (kod nie czyta `hasFocus`, jsdom zawsze daje `focusout`). Poprawka zgodna z AD-7 („faktem jest zmiana pola w dokumencie, np. `blur()` z `onOskClosed` w ukrytym oknie”): `reconcile` po `osk{false}` (także gdy driver rzuci) i przy `focus` okna wysyła spóźnione `false`, gdy `activeElement` nie jest już polem; nigdy `true`. Testy: pole usunięte bez `focusout` i powrót aktywacji, powrót aktywacji z polem nadal `activeElement` (nic), `osk(false)` z driverem, który zdejmuje pole bez `focusout` albo rzuca. AD-7: opis stanu zbudowanego i zdanie o teście poprawione (reguła bez zmian).
- adversarial, edge-case-hunter (dwa twierdzenia): termin 2 s szedł tokenem do całego `CdpSession.SendAsync`, także do `_sendGate.WaitAsync` i do zapisu `ClientWebSocket` (anulowanie zapisu zrywa socket, czyli całą sesję CDP; anulowanie czekania na bramkę gubi znak w środku słowa albo `keyUp` pary „Usuń” po zapisanym `rawKeyDown`). Odrzucenie z triażu budowy („obie ramki zapisane synchronicznie”) było prawdziwe tylko przy wolnej bramce. Poprawka: termin tylko na czekanie na odpowiedź (`WaitAsync(TextSendTimeout, _time)`), ramka zawsze wychodzi, spóźniony błąd obserwowany bez wpisu; opis terminu przepisany. Test: zapis trzymający bramkę, termin mija (dwa `timeout`), po zapisie obie połówki „Usuń” wychodzą, bez `textInsertFailed`.
- adversarial, edge-case-hunter: `check-osk-netflix.ps1` krok 6c przy odmowie systemu (foreground lock) wołał `Stop-NotApplicable`, który kończy cały przebieg: kroki 7 i 8 (Gotowe/Back, prywatność, `oskWindowActivated`) nie biegły. Poprawka: „nie dotyczy” kroku (`$stepsNotApplicable`), przebieg idzie dalej, werdykt 2 tylko bez problemów (problem daje 1).
- adversarial: krok 6b przy zamknięciu `textFocusLost` tylko notował, a werdykt PASS twierdził, że nowy dokument dostał `osk{active:true}`. Poprawka: to też „nie dotyczy” kroku 6b z powodem, więc przebieg bez pomiaru ponownego `osk` nie daje kodu 0.
- adversarial: `windowManagerShutdownTimeout.droppedCommands` po jednej kolejce liczył też prośby o widoczność OSK. Poprawka: `WindowManagerQueue.CountByKind()`, wpis ma `droppedCommands` (jak przed 8.8) i `droppedOskRequests`; test.

**Defer**

- DW-252 (adversarial): przy zawieszonym rendererze znaki dalej wychodzą, `timeout` znaczy „niepotwierdzony”, a po powrocie renderera wszystko wchodzi naraz (z powtórzeniami użytkownika). Decyzja AD-9 (bez bufora i ponowień) dla Winstona, sweep 8.11.
- DW-253 (adversarial): brak testu integracyjnego prawdziwego `WindowOskPort` nad prawdziwym `Win32WindowManagerPort` z fałszywym `IWindowApi` i wyścigiem `Hide`/`OnShow` na dwóch wątkach. Sweep 8.11.
- DW-254 (edge-case-hunter): po Home i powrocie z polem, które zostało `activeElement`, host nie zna fokusu (AD-7: powrót aktywacji nie daje `true`, a pamięć kasuje wyjście z `Foreground`). AD-7 uznaje to za bezpieczny kierunek, więc zmiana reguły należy do Winstona; patch wyżej usuwa tylko połykanie następnego `true`.

**Reject**

- edge-case-hunter: `_runOnWindowThread` rzuca, więc `ShowItem` ginie bez `OskShowFailed` — dzieje się tylko po zamknięciu dispatchera WPF (wyjście aplikacji); wtedy routing nie ma znaczenia, a wpis `oskPortUnavailable` mówi, czemu komendy przepadły.
- adversarial: `notVisible` zamyka OSK jak Back, a krótkie odpytywanie może nie zdążyć — tak każe macierz planu (`notVisible` to nieudane pokazanie, DW-233); `OnShow` prosi o pokazanie dopiero po `Present`, więc wątek okna wraca do pompy i wykonuje `SetWindowPos`; w dziennym logu UM760 (wszystkie przebiegi 2026-11-14, także ten przegląd) 0 wpisów `oskShowFailed`.
- adversarial: w jednej kolejce odpytywanie `Show` opóźnia `ShowShell` — kolejność to cel wpisu (DW-231); `Hide` przed `OnShow` pomija pokazanie (`closedThrough`), więc opóźnienie zostaje tylko dla pokazania, o które już poproszono, i jest ograniczone czasem odpytywania.
- adversarial: przy wyjściu `FailQueued` daje `OskShowFailed`, a port woła `Post` na zwolnionej pętli — `OrchestratorLoop.Post` po `Dispose` po prostu wraca (`OrchestratorLoop.cs:88`); zostaje jeden `warn` dla pokazania czekającego w chwili wyjścia, obok istniejącego `oskWindowShown Unexpected`.
- adversarial: `Hide` woła WindowManagera pod `_gate`, a martwy port wykonuje `FailQueued` synchronicznie pod tą blokadą — niezmiennik zapisany w `IOskWindowVisibility` (`_post` i log nie blokują); ryzyko dotyczy przyszłej zmiany, nie dzisiejszego kodu.
- adversarial: każde `false` zamyka OSK, więc remont pola (React) miga — reguła AD-8 „Utrata pola”, zmiana byłaby przebudową AD; na żywo 0 faktów `textFocus{false}` przy wpisywaniu (kroki 3, 4b).
- adversarial: spóźnione `false` starego dokumentu po `PageSessionReady` zamyka OSK — AD-8 („Reload”) przyjmuje to jako bezpieczny kierunek; kontrola pokazuje to teraz jako „nie dotyczy” kroku 6b (patch wyżej).
- adversarial: `CloseApp` nad aplikacją w `Foreground` jest ignorowane bez śladu — ślad jest: `OnStop` zwraca `Ignored` z powodem „stan Foreground nie pozwala na zatrzymanie” (`Orchestrator.Stop.cs:33`); odstępstwo od macierzy to decyzja (auto) z Implementation Notes, do listy decyzji odbioru epiki.
- edge-case-hunter: `sent = false; flush()` przy powrocie aktywacji (ponowne `true`) — wbrew AD-7 („`focusin` po powrocie aktywacji nie daje `true`”), więc nie w tym wpisie; luka jest w DW-254.
- adversarial: debounce `false` przed zamknięciem — jak remont pola: przebudowa reguły AD-8.
- adversarial: numer generacji dokumentu w `PageTextFocusReported` — zmiana kontraktu wbrew AD-8 („Reload” przyjmuje spóźnione `false`); bez tego OSK nie zostaje zawieszona, a tylko się zamyka.

**Weryfikacja po patchach (ran on UM760, 2026-11-14)**

- `dotnet test` (bez otwartego Notatnika): 3482 z 3482 zielone w dwóch przebiegach pod rząd; we wcześniejszym przebiegu jeden test App.Tests był czerwony (nazwy nie złapałem, wyjście było przycięte), a potem App.Tests przeszły 4 razy osobno (41 z 41) i cały zestaw 2 razy. Patche nie dotykają App.Tests, więc to niestabilny test bez odtworzenia.
- `web/`: lockfile bez zmian (bez `npm ci`); `npm run contracts` kod 0, `npm run typecheck` kod 0, `npm test` 52 pliki, 1977 testów, kod 0.
- `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` w Windows PowerShell 5.1 i w pwsh 7: kod 0; `check-osk-netflix.ps1` parsuje się w obu bez błędów.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` (nowy `page\runtime.js`), potem `tools/check-osk-netflix.ps1`: VERDICT PASS, kod 0 (`osk-netflix-evidence-20261114-070414`). 6b: drugie `pageOskDelivered {active: true}` (`oskActiveDelivered` 1), OSK otwarta i widoczna, pole `input-active` bez ringu (`focusedByCheck` true, autofokus nie przyszedł); 6c: pulpit na wierzchu, `hasFocus` false, pole dalej `activeElement`, 0 faktów `textFocus`, OSK otwarta, clip zwolniony (cały ekran) i po powrocie znów okno OSK; Home 3 razy jak wcześniej; 0 `oskShowFailed`, 0 `textInsertDropped`, 0 `oskWindowActivated`.
- `tools/check-netflix-dpad.ps1` z tego samego publishu: VERDICT PASS, kod 0, kroki 1-17 (`netflix-dpad-evidence-20261114-070654`), `problems` i `excluded` puste; krok 15 (`-EpisodePrompts`) bez przełącznika nie dotyczy, jak zawsze.
- `check-netflix-pause.ps1` nie biegła (DW-166).
