---
title: 'Tracer: OSK nad wyszukiwarką Netflixa wpisuje litery D-padem'
type: 'feature'
ticket: '4'
created: '2026-11-13'
status: done
baseline_revision: '51f7c846faa57e7af142a5a94f2cfa30f07f5be4'
route: 'full'
route_source: 'auto'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/tickets/epic-osk/tickets/story-tracer-osk-nad-wyszukiwarka-netflixa-wpisuje-litery-d-padem.md'
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md'
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md'
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/ux-mediastation/mockups/key-netflix-search-osk.html'
  - '{project-root}/AGENTS.md'
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** Po 8.3 `master` ma Orchestrator z `ShowOsk`/`HideOsk`/`SendOskAction` i trybem `osk`, ale port to `LogOskPort`: nie ma okna, strzałki są połykane, nic nie wpisuje liter ani nie mówi stronie `osk{active}`, a krok 11 `check-netflix-dpad.ps1` staje (DW-226, DW-228). Okno OSK, jego most akcji, `TextSink` `web` i kontrole żywe (DW-222) nie istnieją.

**Approach:** Tracer przez wszystkie warstwy według AD-9 „Panel OSK w WPF” i komend z 8.3: jedno okno WPF z `WS_EX_NOACTIVATE`, tworzone raz przy starcie App, prawdziwy `IOskPort` zamiast `LogOskPort` (pokazanie i schowanie przez WindowManager, kolejka FIFO akcji z `showId` i `tsMono`, `OskCloseRequested`), `TextSink` `web` przez CDP `Input.insertText`, `SendPageOsk` przy każdym pokazaniu i schowaniu, uchwyt okna w `Win32ForegroundLookup.OskHwnd` od startu, nowa kontrola `tools/check-osk-netflix.ps1` i dostosowany krok 11 `check-netflix-dpad.ps1`.

## Boundaries & Constraints

**Always:**
- Zakres 1–7 z `description` wpisu 4 jest wiążący (okno, wygląd, model panelu bez typów WPF, port, uchwyt okna, `TextSink` `web`, `SendPageOsk` z `adoptionPending`); `verify` jest kryterium odbioru.
- AD-9: styl `WS_EX_NOACTIVATE|WS_EX_TOPMOST|WS_EX_TOOLWINDOW`, `ShowActivated=false`, `WM_MOUSEACTIVATE`→`MA_NOACTIVATE`, brak `Owner`, okno nieprzezroczyste (rogi przez region), klawisze `Focusable=false`, `focus-pill` to stan panelu. Pokazanie: `SetWindowPos(HWND_TOPMOST, SWP_NOMOVE|SWP_NOSIZE|SWP_NOACTIVATE|SWP_NOOWNERZORDER|SWP_SHOWWINDOW|SWP_ASYNCWINDOWPOS)`, schowanie: `ShowWindowAsync(SW_HIDE)`, oba wykonuje WindowManager (AD-15); nigdy `Show()`/`Hide()` WPF (poza inicjalizacją okna w CompositionRoot, w `#pragma warning disable RS0030`), `SW_SHOW`, `SetForegroundWindow`, `SetActiveWindow`. Win32 tylko w `Platform/*` przez CsWin32.
- `oskWindowActivated` (`warn`, bez treści) przy `WM_ACTIVATE` z aktywacją, `WM_NCACTIVATE` z `TRUE` i `WM_SETFOCUS`; po pierwszym pokazaniu wpis z rodziną fontu, którą WPF faktycznie wczytał.
- Znak z OSK idzie do `TextSink` z pominięciem Orchestratora; w logach, Intents, Events, snapshocie i view-modelu nie ma treści. Odrzucenie znaku w oknie adopcji to `warn` (AD-14).
- Akcja z innym `showId` albo starsza niż `ShellOutbox.MaxActionAgeMs` (1000 ms, modulo 2^32 jak `ShellOutbox.IsStale`) jest odrzucana; po `HideOsk` nic się nie wpisuje.
- `SendPageOsk`: rekord Core z `[property: JsonRequired] bool AdoptionPending` bez wartości domyślnej, schemat, typy TS, test kontraktu pokrywający pole w każdym rekordzie `SendPage*`. Nadawca (Orchestrator) ustawia flagę jawnie jak przy pozostałych `SendPage*`; host loguje nieudane dostarczenie według AD-14 (`info` + `reason: adoptionPending` pod flagą, inaczej `warn`).
- Reguła „Zmiana AD w budowie”: budowa sama dopisuje w gałęzi (znacznik `[ticket 8.4]`, `(auto)`, wpis `event` w `architecture-mediastation/.memlog.md`) `SendPageOsk` na listach AD-7/AD-14/AD-16, wynik pomiaru, nowe wartości list. Przebudowa reguły albo kod wbrew AD → `Status: blocked` z pytaniem pod `Open`.
- Wszystkie nowe komentarze po angielsku; nowe DW od DW-230 (sprawdź `deferred-work.md`). Brak operacji zasilania/ekranu (`SC_MONITORPOWER`, uśpienie). `hitl = false`.
- Żywa maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), jedna sesja naraz, CDP kafelka `netflix` 9224 (port 9222 trzyma Nimbalyst: nie ruszać). Prawdziwe konto Netflix tylko przez to, co robią kontrole.

**Never:**
- `Show()`/`Hide()`/`Owner`/WebView2/`HwndHost`/`Popup`/`ToolTip`/`ContextMenu`/`Button` w plikach okna OSK; `Runtime.enable`; tekst w komendzie, Evencie, logu.
- Poza wpisem: fokus pod kursorem, klik w panelu i `clipHwnd` (wpis 6; `clipHwnd` zostaje `null`), „Usuń”, „Spacja”, „123”, warianty i long OK (wpis 5; long OK na literze w 8.4 nic nie robi), `TextSink` `foreground` (wpis 7), zamknięcie przy wyjściu/awarii poza siatką z 8.3 (wpis 8), `osk{true}` po `PageSessionReady` (wpis 8).
- Żadnych merge'y do `master`, push, tag; nie ruszać innych epik; `check-netflix-dpad.ps1` i `check-netflix-pause.ps1` tylko z tej gałęzi, pause najwyżej jeden przebieg (DW-166).
- `Backspace` przez CDP `Input.dispatchKeyEvent` (przeczy AD-1; to wpis 5 po Winstonie).

## I/O & Edge-Case Matrix

| Scenariusz | Wejście / stan | Oczekiwane | Błąd |
|---|---|---|---|
| Pokazanie nad `web` | `ShowOsk{web(appId), showId}` | okno `SWP_SHOWWINDOW` bez aktywacji, fokus klawisza na `q`, `SendPageOsk{active:true}` do tej aplikacji, `oskHwnd` w pierwszym `SetManagedWindows` | brak strony → log hosta wg AD-14, OSK zostaje |
| Litera | `SendOskAction` OK `press` na literze, ten `showId`, świeża | `Input.insertText` z tą literą przez CDP, brak logu treści, bez kolejki Orchestratora | brak sesji/kanału CDP → `warn` bez treści |
| Ruch fokusu | strzałki (`press`/`repeat`) | fokus klawisza przesuwa się po siatce QWERTY + „Gotowe”, na krawędzi zostaje | — |
| Action inna | inny `showId` lub starsza niż 1000 ms, albo po `HideOsk` | odrzucona, nic nie wpisane | log bez treści |
| Zamknięcie | Back (bez rzędu wariantów) albo OK na „Gotowe” | `OskCloseRequested{showId, key: back/done}`, panel sam się nie chowa | — |
| Schowanie | `HideOsk` (także przy Home) | `ShowWindowAsync(SW_HIDE)`, `SendPageOsk{active:false}` do `web` | — |
| Aktywacja | `WM_ACTIVATE`/`WM_NCACTIVATE`(TRUE)/`WM_SETFOCUS` | `oskWindowActivated` `warn` | — |
| `adoptionPending` | `SendPageOsk` do strony, której nie ma, flaga `true` / `false` | wpis hosta `info`+`reason: adoptionPending` / `warn` | — |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Contracts/OskCommands.cs` -- `ShowOsk`/`HideOsk`/`SendOskAction`/`OskCloseRequested`/`OskTarget` z 8.3; nie zmieniać kształtu.
- `src/MediaStation.Core/Contracts/AppCommands.cs:42-79`, `MessageTypes.cs:27-33,64` -- `SendPageAction/Back/Pause/PrepareClose` z `[property: JsonRequired] bool AdoptionPending`; tu dochodzi `SendPageOsk(CmdId, AppId, bool Active, AdoptionPending)` i rejestracja. `PageOsk(bool Active)` i `PageProtocol.OskType` już są (`PageMessages.cs:61,590`; `InboundEnvelope` w :76).
- `src/MediaStation.Core/Ports/Ports.cs:17,115` -- `IAppHostPort` (fake'i: `CommandRouterTests.cs`, `OrchestratorLoopTests.cs`, `SmokeModeTests.cs`, `DevHarnessHostPort`, `MissingHostPort`), `IOskPort {Show, Hide, Deliver}`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs` (`OpenOsk` 88, `OnOskAction` 105, `OnOskCloseRequested` 129, `CloseOsk` 143, `CloseOskAfterExit` 170), `Orchestrator.ManagedWindows.cs:31` (`oskHwnd` z `IForegroundLookup.OskHwnd`), `Orchestrator.Home.cs:24`, `Orchestrator.TextFocus.cs`; `CommandRouter.cs:101-155` rozsyła komendy do hostów i `_osk`. Testy: `OrchestratorOskTests.cs` (m.in. :678 `Osk_window_learned_while_open…`), `LogOskPortTests.cs`.
- `src/MediaStation.App/CompositionRoot.cs:233-377` (`StartRun`: `ShellWindow` :244, `window.Show()` :249 w pragmie, `ManagedWindows` :260, `OrchestratorLoop` :269, `Win32WindowManagerPort(log, loop.Post)` :302, `LogOskPort` 8. argument `CommandRouter` :318, `TeardownSequence` :334); `CompositionRootStartupOrderTests.cs` pilnuje kolejności tekstowo; `loop.Post` to jedyny sink zdarzeń.
- `src/MediaStation.App/Platform/Window/`: `Win32WindowManagerPort.cs` (wątek `window-manager`, `SetShellHandle`), `IWindowApi.cs`/`Win32WindowApi.cs` (brak `SW_HIDE`, `HWND_TOPMOST`, `SWP_SHOWWINDOW` → rozszerzyć), `Win32ForegroundLookup.cs` (brak `OskHwnd`: dodać pole z `Volatile`, `IForegroundLookup.OskHwnd` :ForegroundOwnerResolver.cs:30), `LogOskPort.cs` (zostaje jako wzór logu; usunąć z produkcji). `Platform/System/NativeMethods.txt` (CsWin32): dopisać `SetWindowLongPtr`/`GetWindowLongPtr`, `WS_EX_*`, `WM_MOUSEACTIVATE`/`WM_ACTIVATE`/`WM_NCACTIVATE`/`WM_SETFOCUS`, `HWND_TOPMOST`, `CreateRoundRectRgn`/`SetWindowRgn`. `BannedSymbols.txt` + `Platform/Window/.editorconfig` (RS0030 wyłączone tylko tam). Precedens `HwndSource.AddHook`: `Platform/System/PowerNotifications.cs:50`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs` (`SendAction` 51 … `DeliverAsync` 140, infiksy `-a/-b/-p/-c` → dodać `-o`, `ExpectedWhileAdoptionPending` 351, `DropAction` 354), `BrowserHost.TrustedKeys.cs` (wzór dla `Input.insertText`: `session.Channel`, `warn` bez treści), test literału w `BrowserHostTests.Cdp.cs:~496` (nowy test: `"Input.insertText"` w dokładnie jednym pliku); `CdpSession.ForbiddenMethods = {"Runtime.enable"}`.
- `src/MediaStation.App/Shell/ShellOutbox.cs:35,146` (`MaxActionAgeMs`, `IsStale` private → wyciągnąć do wspólnej czystej funkcji linkowanej do testów), `ShellWindow.xaml(.cs)` (styl okna, brak DPI), `web/shell/src/main.tsx` (`fitStage`: `scale=min(w/1920,h/1080)`, `stage-x/y` centrowanie).
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` -- linkuje pliki App bez WPF/Win32 (`<Compile Include=… Link="App\…"/>`): każdy nowy czysty plik (model panelu, kolejka akcji, `BrowserHost.TextSink.cs`) dostaje link. `tests/MediaStation.App.Tests` (`net10.0-windows`, WPF, `StaThread`) na testy okna WPF.
- `CoreMessageContractTests.cs:766-770,1203-1209` -- teorie `adoptionPending` i schematów; `ContractJson.cs:~121` (eksport), `web/scripts/contracts.mjs`, `npm run contracts`.
- Narzędzia: `tools/MediaStation.Checks.psm1` (`Send-Key` przez `keybd_event`, `Set-Front`, `Get-RunEntries`, `Wait-ForegroundLock`, `Save-Evidence`, `Stop-Profile`, `Wait-For`; brak CDP/`WindowFromPoint`), `tools/check-netflix-dpad.ps1` + `tools/check-netflix-dpad/helpers.ps1` (CDP, `Start-Run`, `Press-Arrow`, `Get-State`, `Wait-Browse`; `Get-KeyCode` z `input.json`) i `steps-11-search.ps1` (11c–11h, `Send-PageOsk` l.34; `Press-Back` jest dopiero w `steps-12-13…`), `tools/osk-overlay-probe/{run.mjs,Native.cs,OverlayWindow.cs,local-page.html}` (pomiar M1–M6, zachowanie referencyjne, nie kod do kopiowania). Dziennik: `%LOCALAPPDATA%\MediaStation\logs\mediastation-YYYY-MM-DD.jsonl`; wpisy `oskOpened/oskClosed/oskIgnored` (orchestrator), `inputRouting`, `managedWindows`, `pageTextFocus`.
- Strona: `web/page/runtime/runtime.ts:177`, `text-focus.ts:110` (`osk(active)` → `input-active` jako style inline), `focus.ts:344` (suspend), `drivers/netflix/driver.ts:1130` (`onOskClosed`): strona gotowa, nie zmieniać bez potrzeby.
- Dokumenty: `DESIGN.md` (tokeny: kolory `surface #1E2024`, `surface-2 #26292E`, `line #33363C`, `text #FFF`, `text-2 #C4C7CC`, `text-3 #9AA0A6`, `focus #FFF`, `focus-ink #0F1012`; `typography.tab` 30/500, `button` 26/500; `rounded.tile` 22, `full`; `spacing.gutter` 112, `title-safe-y` 54), mockup (panel 1696 px szer., padding 36, gap 12, klawisz 128×56, „Usuń/123” 200, „Spacja” 904, „Gotowe” 260; rząd 1 `qwertyuiop`, 2 `asdfghjkl`, 3 `zxcvbnm`+Usuń, 4 `123`,Spacja,Gotowe), `deferred-work.md` (DW-112, 222, 226, 228 + obserwacje 126, 146, 147, 150–152, 154, 156, 165), `architecture-mediastation/.memlog.md`.

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.Core/Contracts/AppCommands.cs`, `MessageTypes.cs`, `Ports/Ports.cs`, `Orchestrator/CommandRouter.cs`, `Orchestrator/Orchestrator.Osk.cs` (+ hosty/fake'i) -- `SendPageOsk(CmdId, AppId, Active, AdoptionPending)` jako rekord z wymaganym polem; Orchestrator dokłada go do `ShowOsk` i `HideOsk` z celem `web` (także Home i siatka wyjścia z 8.3), flaga z tej samej reguły co przy `SendPageAction`; router kieruje do hosta (`IAppHostPort.SendOsk` albo wąski interfejs, bez psucia fake'ów); schemat i typy TS -- DW-112 część 1, AD-14.
- [ ] `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs`, nowy `BrowserHost.TextSink.cs` (+ interfejs `IWebTextSink` w Core) -- dostarczenie `osk{active}` przez `DeliverAsync` z infiksem `-o` i logiem AD-14; `InsertText(appId, text)` przez `Input.insertText` na kanale CDP aplikacji, `warn` bez treści przy braku sesji/kanału/błędzie; test literału `Input.insertText` w jednym pliku.
- [ ] `src/MediaStation.App/Platform/Window/` (`IWindowApi`, `Win32WindowApi`, `Win32WindowManagerPort`, `Win32ForegroundLookup`, `NativeMethods.txt`) -- operacje WindowManagera `ShowOsk(hwnd)` (`SetWindowPos` topmost, bez aktywacji, `SWP_ASYNCWINDOWPOS`) i `HideOsk(hwnd)` (`ShowWindowAsync(SW_HIDE)`) na wątku `window-manager`; `Win32ForegroundLookup.OskHwnd` ustawiany po utworzeniu okna (`Volatile`).
- [ ] nowy `src/MediaStation.App/Shell/OskPanelModel.cs` (bez typów WPF) + `OskActionQueue`/czysta funkcja świeżości (wspólna z `ShellOutbox.IsStale`) + linki w `MediaStation.Core.Tests.csproj` -- układ QWERTY + „Gotowe”, ruch fokusu klawisza (strzałki, brzegi, przejścia między rzędami), wynik OK/Back (litera / `done` / `back`), odrzucanie Action z obcym `showId` lub starej.
- [ ] nowe `src/MediaStation.App/Shell/OskWindow.xaml(.cs)`, `OskResources.xaml`, `Platform/Window/OskWindowChrome.cs` (ex-style, `HwndSource` hook, `oskWindowActivated`, region rogów), `App/Resources/RobotoFlex-*.ttf` + `OFL.txt` + ikony Material Symbols Rounded, `MediaStation.App.csproj` -- okno WPF zgodne z AD-9: słownik tokenów z `DESIGN.md` (kolory `#AARRGGBB`, piksele sceny 1920×1080 skalowane jak `fitStage`; panel na dole w stage, gutter 112, dół 54), klawisze `Border`/`TextBlock` z `Focusable=false`, `focus-pill` jako stan, statyczna instancja Roboto Flex 3.200 (`wght` 500, `opsz` 32; źródło: `@fontsource-variable/roboto-flex` i `uv run --with fonttools --with brotli`, jeśli trzeba) i wpis z rodziną wczytaną przy pierwszym pokazaniu.
- [ ] nowy `Platform/Window/WindowOskPort.cs` (lub w `Shell/`), `CompositionRoot.cs`, `TeardownSequence`, `Platform/Window/Win32ForegroundLookup.cs` -- prawdziwy `IOskPort`: okno tworzone raz po `ShellWindow` (jedyny `Show()` w pragmie, od razu schowane przez WindowManagera, bez błysku na ekranie), `OskHwnd` ustawiony zaraz po utworzeniu, `Show/Hide/Deliver` przez jedną kolejkę FIFO do wątku UI z `showId` i `tsMono`, `OskCloseRequested` przez `loop.Post`, znaki OK na literze do `IWebTextSink` (cel z `ShowOsk`), brak treści w logach; aktualizacja `CompositionRootStartupOrderTests`; `LogOskPort` zostaje tylko w testach (albo jako wzór logu).
- [ ] testy w `tests/MediaStation.Core.Tests` (+ `MediaStation.App.Tests` na okno WPF, STA): `TextSink` `web` na fałszywym CDP; kolejka akcji (inny `showId`, zbyt stara, brak znaku po `HideOsk`); `OskCloseRequested` z Back i „Gotowe”; `oskHwnd` w pierwszym `SetManagedWindows` po pokazaniu (test 8.3 z :678 dostosowany do uchwytu znanego od startu); `SendPageOsk` przy pokazaniu i schowaniu, także przy Home, z `adoptionPending` `true`/`false` i poziomem wpisu hosta; kontrakt `adoptionPending` we wszystkich `SendPage*`; słownik XAML vs frontmatter `DESIGN.md` i brak literałów kolorów/wymiarów w pozostałych plikach okna; zakaz typów okien potomnych i `Button` w plikach okna; model panelu (ruch fokusu).
- [ ] `tools/check-osk-netflix.ps1` (+ ewentualne `tools/check-osk-netflix/*.ps1`) -- importuje `tools/MediaStation.Checks.psm1`; start produktu z wybranym profilem na kopii publikacji jak `check-netflix-dpad.ps1` (port CDP z własnej stałej, `apps.json` z kopią/przywróceniem); na prawdziwym polu wyszukiwania: OK na polu otwiera OSK pokazaną przez WindowManager; M1 (`WindowFromPoint`→`GA_ROOT` w 5 punktach), M2 (foreground przy Edge, `document.hasFocus()`, `activeElement`, `input-active`, brak ringu), M3 (litery D-padem zmieniają `/search?q=` w ≤ 3 s), M4 (`SendInput` ruchy/kliki nad panelem nie aktywują okna i nic nie wpisują), M6 (Home ≥ 3 razy: ekran główny bez OSK, `osk{active:false}`, po powrocie OSK znowu przez D-pad na pole i OK, bez `SetForegroundWindow` kontroli poza przywróceniem aplikacji), „Gotowe” i Back zamykają OSK z ringiem na wynikach; zero wpisów `oskWindowActivated`, rodzina fontu Roboto Flex, brak tekstu-znacznika w logach i snapshocie, zrzut z OSK w dowodach, czasy pokazania okna; tryb `-LocalPage` na `tools/osk-overlay-probe/local-page.html` jako dowód zastępczy przy „nie dotyczy” (bramka „Kto ogląda?”, `limit`, blokada foreground, brak sesji).
- [ ] `tools/check-netflix-dpad.ps1`, `tools/check-netflix-dpad/steps-11-search.ps1` (i `steps-12-13-errors-back.ps1`, jeśli 13c tego wymaga) -- krok 11: po fokusie pola `oskOpened`+tryb `osk`, zamknięcie OSK pilotem (Back albo „Gotowe”) przed każdą strzałką dla strony, 11g2 sprawdza `osk{active}` wysłane przez produkt (zamiast `Send-PageOsk` sondy), kroki 12–17 bez zmiany asercji; wymienić w planie każdą zmienioną asercję kroku 11.
- [ ] `architecture-mediastation/architecture-mediastation.md` + `.memlog.md`, `deferred-work.md` -- AD-7/AD-14/AD-16: `SendPageOsk`; AD-9: wynik pomiaru na oknie produktu i rozstrzygnięcia (cień, geometria, font); wpis `event` w memlogu; `Update` w DW-112 (część 1), DW-222, DW-226, DW-228 z wynikiem, nowe DW od DW-230 dla znalezisk; plan notuje obserwacje DW-126, 146, 147, 150–152, 154, 156, 165 i tik runtime z wpisu 12.

**Acceptance Criteria:**
- Given produkt startuje z wybranym profilem Netflixa na UM760, when OK na polu wyszukiwania, then OSK pokazuje WindowManager, `GetForegroundWindow` zostaje przy Edge, pole ma `input-active` bez ringu i w logu nie ma `oskWindowActivated`.
- Given OSK jest otwarta, when D-pad i OK na literach, then `/search?q=` zmienia się w ≤ 3 s, a tekst nie występuje w logach ani snapshocie.
- Given OSK jest otwarta, when Home (≥ 3 razy), then za każdym razem ekran główny bez OSK i `osk{active:false}`, a po powrocie D-pad na pole i OK otwiera OSK znowu.
- Given OSK jest otwarta, when Back albo OK na „Gotowe”, then `OskCloseRequested`, `HideOsk`, `osk{active:false}` i ring na wynikach.
- Given gałąź 8.4, when `tools/check-netflix-dpad.ps1`, then kod 0 na krokach 1–17 (DW-226 i DW-228 zamknięte); `tools/check-netflix-pause.ps1` kod 0 w jednym przebiegu.
- Given `dotnet test` (Core.Tests i App.Tests) i `npm run contracts` + `npm run typecheck`, then zielone.

## Implementation Notes

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), 2026-11-13 (auto).

**Zbudowane.** `SendPageOsk` (Core, schemat, typ TS, router, `IAppHostPort.SendOsk`, fake'i); Orchestrator dokłada je do `ShowOsk`/`HideOsk` z celem `web` (także Home, siatka wyjścia; po awarii aplikacji poza `Foreground`/`Background` komendy nie ma). `BrowserHost.SendOsk` (infiks `-o`, poziomy AD-14) i `BrowserHost.TextSink.cs` (`IWebTextSink`, `Input.insertText`, `warn` bez treści). `ActionAge` wspólne z `ShellOutbox`; `OskPanelModel`/`OskPanelController` (bez WPF); `WindowOskPort` (kolejka FIFO, wątek okna, `IOskSurface`, `IOskWindowVisibility`); `OskWindowExecutor` + operacje w `Win32WindowManagerPort` (`SetWindowPos` topmost/no-activate/async, `SW_HIDE`); `OskWindowChrome` (ex-style, `MA_NOACTIVATE`, `oskWindowActivated`, region rogów); `OskWindow.xaml(.cs)` + `OskResources.xaml`; Roboto Flex 500/32 (`fonttools`, latin + latin-ext) z `OFL.txt` i ikona `check`; `CompositionRoot` (okno przed pętlą, `OskHwnd` od razu, jedyny `Show()` w pragmie, schowanie przez WindowManagera, `TeardownSequence`); `LogOskPort` przeniesiony do testów. `tools/check-osk-netflix.ps1` (nowa), krok 11 i 13c `check-netflix-dpad`.

**Odchylenia i rozstrzygnięcia (auto).** (1) `SetWindowLong` nie ustawia `WS_EX_TOPMOST` (zmierzone w teście harnessu); topmost daje pierwsze `SetWindowPos(HWND_TOPMOST)` WindowManagera, `OskWindowChrome` ustawia `NOACTIVATE|TOOLWINDOW`. (2) Dodane wpisy bez treści: `oskActionApplied` (co zrobił panel, nie który klawisz) jako punkt synchronizacji kontroli; `oskWindowShown {queuedMs, visibleMs}` na czasy pokazania. (3) CsWin32 na AnyCPU nie ma `SetWindowLongPtr`, użyte `Get/SetWindowLong`. (4) Port CDP kontroli to 9236 (walidacja configu: 9220-9239). (5) Tryb `-LocalPage` kontroli nie został zbudowany: pole Netflixa było dostępne (bramka profilu kliknięta przez sondę), więc „nie dotyczy” nie wystąpiło. (6) Dowód AD-9 „Okno produktu [ticket 8.4]”, AD-7, AD-14 i memlog zapisane (znacznik `[ticket 8.4]`, `(auto)`).

**Weryfikacja.** `dotnet build MediaStation.slnx -c Release`: 0/0. `dotnet test` Core.Tests 3184 zielone, App.Tests 23 zielone (w tym harness okna: ex-style, `WM_MOUSEACTIVATE`=3, `oskWindowActivated`, region, pokazanie/schowanie przez WindowManager bez zmiany foreground). `npm run contracts`, `npm run typecheck`, `vitest run` (1970) zielone. Żywe, UM760: `tools/check-osk-netflix.ps1` kod 0 (`osk-netflix-evidence-20261113-214712`): M1 5/5, M2, M3 (litery w `/search?q=` w ≤ 30 ms), M4, M6 (Home 3 razy), „Gotowe” i Back z ringiem na pierwszym wyniku, zero `oskWindowActivated`, `oskFont` Roboto Flex, znacznik poza logiem i dowodami; czasy `SetWindowPos` → widoczne okno 5-20 ms (kolejka 0 ms); zrzuty `osk-open.png`, `osk-typed.png`. `tools/check-netflix-dpad.ps1` kod 0 na krokach 1-17 (`netflix-dpad-evidence-20261113-215014`; DW-226 i DW-228 zamknięte, tik runtime z 8.12 w przebiegu, żadna z obserwacji DW-126, 146, 147, 150-152, 154, 156, 165 nie wróciła: brak problemów w przebiegu). **`tools/check-netflix-pause.ps1` (jeden przebieg, DW-166): kod 1**, 7 problemów w kroku 9b (zamknięcie z `/watch`: `prepareClose` dostarczone, brak `closeReady` w 3 s), kroki 1-9a zielone; ścieżka bez udziału OSK i bez zmian w `web/page`; zapisane jako DW-230, nie powtórzone.

**Zmienione asercje kroku 11 i 13c (DW-228).** 11c: zamiast ringu na polu i `uia` pola, `oskOpened` + `pageOskDelivered{true}`, brak ringu, fokus DOM; usunięte `ringInsideNav` dla pola. 11d: `field-down` zastąpione zamknięciem OSK Backiem i marszem ringu do pola; OK na polu otwiera OSK. 11e: litera z klawiatury (down, OK) zamiast `Input.insertText` sondy. 11f: przed zejściem po sugestiach Back zamyka OSK i ring wraca na pole. 11g: po OK na polu `oskOpened` bez ringu zamiast `Assert-Ring`. 11g2: `osk{active}` z wpisów hosta zamiast `Send-PageOsk`, zamknięcie pilotem. 11h: przy otwartej OSK (późny autofokus) Back i ring na pierwszym wyniku zamiast pierwszego `down`. 13c: Back zamyka OSK przed Backiem strony; usunięta asercja „brak ringu po Backu” (ring po zamknięciu OSK jest na wynikach). Kroki 12, 14-17 bez zmian.

**Poprawki po przeglądzie (2026-11-13 (auto)).** `WindowOskPort.OnShow`: wyjątek z `Reposition`/`Present` cofa `_panel` i `_target` i leci dalej do logu `oskCommandFailed` (test z `ThrowingSurface`). AD-9 „Co zostaje dla epic-osk [story 7.20]” zaktualizowane do stanu `[ticket 8.4]`. `OskHwnd`/`SetOskHwnd` pokryte (`Win32ForegroundLookup` zlinkowany do Core.Tests). `MissingWebTextSink` pokryty (jeden `warn textInsertDropped {appId, reason: noHost}` bez tekstu). Rozmieszczenie okna wyniesione do czystej `OskPlacement.Compute` z Theory 1920x1080, 3840x2160, 1280x800, 2560x1080 (dół panelu `title-safe-y` × skala nad dołem sceny). 11g2: liczniki `pageOskDelivered` od bazy tuż przed OK z 11g (dokładnie jedno `true`, potem jedno `false`), komentarz nagłówka poprawiony i opisuje 13c. Nowe DW-231 (kolejka OSK po kolejce komend okiennych, `Sleep` do 200 ms; wpis 8.8) i DW-232 (`Cursor="None"`; wpis 8.6).

**Niedokończone / ryzyko.** Kontrola pauzy czerwona (DW-230), brak przebiegu bazowego z `master`. Niezależny przegląd (`risk: high`) przed scaleniem należy do sesji Review. `-LocalPage` nie powstał. Fokus pod kursorem, klik w panelu, `clipHwnd`, „Usuń”/„Spacja”/„123”/warianty i `TextSink foreground` poza wpisem (8.5-8.7).

## Plan Change Log

## Review Triage Log

### 2026-11-13 — Review pass
- verdicts: 28 findings — high 0, medium 5, low 21, false 1, maybe-false 1
- findings (Blind Hunter):
  - `[low]` `[defer]` kolejka OSK w `Win32WindowManagerPort` drenowana po kolejce komend okiennych, więc `HideOsk` z Home może wylądować po `ShowShell` — krótkotrwała kolejność Z, zmierzone M6 3x zielone; DW-231 (wpis 8.8).
  - `[low]` `[defer]` `OskWindowExecutor.Show` czeka do 200 ms (`Thread.Sleep`) na wątku `window-manager` — zmierzone 5–20 ms; DW-231.
  - `[low]` `[defer]` `Cursor="None"` w `OskWindow.xaml` kontra wskaźnik nad OSK z AD-8 — należy do wpisu 8.6 (klik/fokus pod kursorem); DW-232.
  - `[low]` `[patch]` stary punkt „Co zostaje dla epic-osk [story 7.20]” w AD-9 przeczył reszcie — zaktualizowany do stanu `[ticket 8.4]`.
  - `[maybe-false]` `[defer]` kontrola pauzy, krok 9b `closeResolved timeout`, brak przebiegu bazowego z `master` — jeśli to regresja, `high` (unverified); ścieżka `prepareClose` z `/watch` (nawigacja `closePath`, `closeReady` z pierwszego `screen` nowego dokumentu) nie dotyka OSK; DW-230, do rozstrzygnięcia przez Build lead (DW-166: jeden przebieg).
  - `[medium]` `[patch]` krok 11g2 liczył `pageOskDelivered` z całego przebiegu, więc otwarcie przechodziło na wpisach z 11c — baza tuż przed OK z 11g, dokładnie jedno `true` i jedno `false`.
  - `[low]` `[patch]` (nagłówek) / `[reject]` (13c) usunięta asercja „brak ringu po Back” w 13c i nieaktualny nagłówek `steps-11-search.ps1` — nagłówek poprawiony; asercji nie da się już wykonać z pilota (Back zamyka najpierw OSK, strona stawia ring na wynikach), zmiana opisana w DW-228 i w planie.
  - `[low]` `[reject]` testy tekstowe źródeł kruche — to istniejący wzorzec repo (`CompositionRootStartupOrderTests`), a zasada AD „Testy kodu App” je dopuszcza; analizator banowanych API już chroni `Show()`.
  - `[medium]` `[patch]` `WindowOskPort.OnShow` nieatomowe: wyjątek z `Reposition`/`Present` zostawiał panel otwarty przy ukrytym oknie — rollback `_panel`/`_target`, wyjątek leci do `oskCommandFailed`, test z `ThrowingSurface`.
  - `[low]` `[patch]` `MissingWebTextSink` bez testu — dodany test (jeden `warn textInsertDropped {appId, reason: noHost}` bez tekstu); stałe `"browser"`/`"noHost"` zostają (jedyny użytkownik).
  - `[low]` `[reject]` zwrot do `Segoe UI` tylko `info` — kontrola żywa wymaga rodziny Roboto Flex, a wpis `oskFont` niesie `loaded` i `requested`; `warn` bez wymagania w tickecie.
  - `[low]` `[reject]` font bez skryptu odtworzenia — przepis w komentarzu csproj, `OFL.txt` w zasobach; poprawa wymagałaby narzędzia poza zakresem wpisu.
  - `[low]` `[reject]` `WindowShow.HideOsk` wycieka do `IWindowApi.ShowAsync` — interfejs `internal` w `Platform/Window`, jedyny wywołujący to `OskWindowExecutor`; ochrona uchwytem to więcej kodu niż zysk.
  - `[low]` `[reject]` `RoundCorners` nie sprawdza `SetWindowRgn` — jedno wywołanie przy tworzeniu okna, skutek to kwadratowe rogi, nie wada funkcjonalna.
  - `[low]` `[reject]` kruchość `check-osk-netflix.ps1` (`$shownBefore - 1`, bramka ostrzeżeń, znacznik `zqzq`) — znacznik nie trafia do logów w żadnej formie (log nie niesie znaków), a pozostałe punkty są zmierzone na żywo; poprawka to dodatkowe gałęzie bez nazwanej szkody.
- findings (Edge Case Hunter):
  - `[medium]` `[patch]` `OnShow` bez rollbacku (ta sama przyczyna co wyżej, grupa z poprawką `OnShow`).
  - `[low]` `[reject]` kolejka OSK nieopróżniana przy `Dispose` — tylko zamknięcie aplikacji, okno znika z procesem.
  - `[false]` `[reject]` `Show` zaraz po `Hide` (async `SW_HIDE`) zostawia okno ukryte — `ShowWindowAsync` i `SetWindowPos(ASYNCWINDOWPOS)` są kolejkowane do wątku okna i wykonują się w kolejności wysłania.
  - `[low]` `[defer]` 200 ms `Sleep` na wątku `window-manager` (jak wyżej, DW-231).
  - `[low]` `[reject]` `Input.insertText` bez limitu czasu — ten sam wzorzec co `Input.dispatchKeyEvent` w `BrowserHost.TrustedKeys.cs`; zamknięcie sesji kończy oczekujące odpowiedzi.
  - `[low]` `[reject]` `BeginInvoke` po zamknięciu dispatchera zostawia `_scheduled` — tylko przy zamykaniu aplikacji.
  - `[low]` `[reject]` brak odczytu stylu `WS_EX_NOACTIVATE` po ustawieniu — styl jest sprawdzany testem harnessu i żywą kontrolą (zero `oskWindowActivated`).
  - `[low]` `[reject]` wyjście aplikacji w stanach `Starting`/`Stopping`/`Failed` zamyka panel bez `osk{false}` — strona jest wtedy zamykana albo nieobecna, a ponowne `osk` po `PageSessionReady` to wpis 8.8.
- findings (Verification Gap Reviewer):
  - `[medium]` `[patch]` rozmieszczenie okna (`Reposition`) bez testu — czysta `OskPlacement.Compute` + Theory na czterech rozdzielczościach.
  - `[medium]` `[patch]` `Win32ForegroundLookup.OskHwnd`/`SetOskHwnd` bez testu — plik zlinkowany do Core.Tests, test wartości początkowej i po ustawieniu.
  - `[low]` `[patch]` `MissingWebTextSink` bez testu (jak wyżej).
  - `[low]` `[reject]` usunięta asercja 13c (jak wyżej).
  - `[low]` `[reject]` testy tekstowe źródeł (jak wyżej).
- Intent Alignment Auditor: opisowy, bez findings; wskazał trzy rozbieżności powierzchni: bramka pauzy czerwona (DW-230, wyżej), asercja 13c (wyżej), profil Netflixa przez kopię i sondę zamiast własnego kafelka (DW-222 zapisuje to jawnie).

## Design Notes

- Decyzje (2026-11-13 (auto)): okno stałej wysokości dla 4 rzędów z mockupu (rząd wariantów dochodzi we wpisie 5); okno nieprzezroczyste, więc cień z mockupu nie jest rysowany (AD-9); klawisze specjalne w `typography.button` 26 jak w mockupie, litery w `typography.tab` 30; pozycja panelu liczona względem stage 1920×1080 wyśrodkowanej jak `fitStage` (min ilorazów, DIP). Długość rzędu 4 i szerokości klawiszy z mockupu.
- Wzór kolejki: `ConcurrentQueue`/`Channel` do wątku UI, jeden konsument; świeżość `unchecked((uint)(now - tsMono)) > 1000 && < 0x8000_0000` jak `ShellOutbox.IsStale`.
- Show/Hide: WPF wymaga jednego `Show()` przy inicjalizacji, żeby okno rysowało zawartość; potem widoczność wyłącznie przez WindowManager (SW_HIDE / SWP_SHOWWINDOW). Zweryfikuj, że po `SW_HIDE` + `SWP_SHOWWINDOW` WPF nadal renderuje (spike 8.1 pokazuje, że tak).

## Verification

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- expected: 0 błędów, 0 ostrzeżeń (TreatWarningsAsErrors)
- `dotnet test --project tests/MediaStation.Core.Tests` oraz `dotnet test --project tests/MediaStation.App.Tests` -- expected: wszystkie zielone
- `cd web; npm ci; npm run contracts; npm run typecheck; npx vitest run` -- expected: sukces
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` -- expected: kod 0 (M1, M2, M3, M4, M6)
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- expected: kod 0, kroki 1–17
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1` -- expected: kod 0 (jeden przebieg)

**Manual checks (if no CLI):**
- Zrzut ekranu z OSK nad polem Netflixa w dowodach; czasy pokazania okna produktu w planie.
- „Nie dotyczy” tylko z przyczyny spoza kodu (bramka „Kto ogląda?”, `limit`, blokada foreground, brak sesji Netflixa), z przyczyną w planie.

## Auto Run Result

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), 2026-11-13 (auto).

**Zmiana.** Tracer OSK według AD-9: okno WPF (`OskWindow`, `OskResources.xaml`, Roboto Flex 500/32 z `OFL.txt`), `OskPanelModel`/`OskPlacement`, `WindowOskPort` w miejsce `LogOskPort` (kolejka FIFO z `showId` i `tsMono`, pokazanie/schowanie przez WindowManager, `OskCloseRequested`), `OskWindowChrome` (`NOACTIVATE`, `oskWindowActivated`), `Win32ForegroundLookup.OskHwnd` od startu, `TextSink` `web` (`Input.insertText`), `SendPageOsk` z wymaganym `adoptionPending`, `tools/check-osk-netflix.ps1` i dostosowany krok 11 (oraz 13c) `check-netflix-dpad.ps1`; AD-7/9/14/16 i memlog, DW-112/222/226/228 z `Update`, nowe DW-230, DW-231, DW-232.

**Przegląd.** 28 findings: patche (poprawione): `OnShow` bez rollbacku, 11g2 bez bazy, brak testów `OskPlacement`, `OskHwnd`, `MissingWebTextSink`, nieaktualny akapit AD-9, nagłówek kroku 11; odroczone: DW-230 (pauza 9b), DW-231 (kolejka OSK, `Sleep`), DW-232 (`Cursor="None"`); odrzucone z powodem w logu: 17 (w tym 1 false).

**Weryfikacja (UM760).** `dotnet build MediaStation.slnx -c Release` 0/0; Core.Tests 3193 i App.Tests 23 zielone po poprawkach; `npm run contracts`, `typecheck`, `vitest` (1970) zielone przed poprawkami (poprawki nie dotykają `web/`). Żywe: `tools/check-osk-netflix.ps1` kod 0 (M1 5/5, M2, M3 ≤ 30 ms, M4, M6 Home 3x, zero `oskWindowActivated`, font Roboto Flex, brak znacznika w logach; czasy pokazania 5–20 ms, zrzuty `osk-open.png`/`osk-typed.png`); `tools/check-netflix-dpad.ps1` kod 0 na krokach 1–17 dwukrotnie, drugi raz po poprawkach przeglądu (DW-226 i DW-228 zamknięte; obserwacje DW-126, 146, 147, 150–152, 154, 156, 165 nie wróciły; tik runtime z 8.12 w przebiegu). **`tools/check-netflix-pause.ps1`: jeden przebieg, kod 1** (krok 9b, `closeResolved timeout`, DW-230); bez przebiegu bazowego z `master`, więc bramka kryterium odbioru NIE jest spełniona; rozstrzyga Build lead (DW-166: nie powtarzałem).

**Ryzyka.** Czerwona bramka pauzy (nie wiadomo, czy regresja). Kolejność kolejki OSK względem komend okiennych (DW-231). `Cursor="None"` nad panelem (DW-232). `-LocalPage` kontroli nie powstał (pole Netflixa było dostępne). Nie dotyczy: fokus pod kursorem, klik w panelu, `clipHwnd`, „Usuń”/„Spacja”/„123”/warianty, `TextSink` `foreground` (wpisy 8.5–8.7).

**Zalecenie przeglądu uzupełniającego:** `true`: po pierwszym przejściu poprawiono 4 wpisy `medium` (`OnShow`, 11g2, `OskPlacement`, `OskHwnd`); niezweryfikowane ryzyko: rollback `OnShow` i licznik 11g2 (ten drugi sprawdzony żywym przebiegiem D-pada). Niezależny `Review 8.4` i tak jest obowiązkowy (`risk: high`).

## Independent review

Sesja „Review 8.4” (2026-11-13 (auto)), ran on UM760 (MEDIASTATION / F7BSI / EliteMini Series). `bmad-review`, pełny przegląd bez wskazanych soczewek, na diffie gałęzi względem `master` (baza `51f7c84`, commity `5d21dd5`, `945cf8d`; kod bez dokumentów i fontów, 5476 linii). Uruchomione soczewki: adversarial (21 findings), edge-case-hunter (18, w tym 3 `claim` przeciw temu planowi), verification-gap (2); structure i prose nie dotyczą kodu. `also_consider`: rollback `OnShow`, licznik 11g2, kolejka OSK a komendy okienne (DW-231), `Cursor="None"` (DW-232), czerwona bramka pauzy (DW-230). Do tego jeden finding własny z builda. Findings pokrywające się między soczewkami liczone razem; nakładanie się podane w nawiasie.

**Patch (zastosowane):**
- `[medium]` Rollback `OnShow` cofał tylko panel portu, a Orchestrator zostawał z `_osk` i routingiem `osk`, więc każdy klawisz (także Back) przepadał jako `closed` aż do Keyboard albo Home (adversarial 1, edge-case 1 i `claim` 2). `WindowOskPort.OnShow` po wyjątku z `Reposition`/`Present` wysyła `OskCloseRequested(showId, Back)`; Orchestrator zamyka pokaz i przywraca routing (`HideOsk` portu daje `oskHideIgnored`, okno nie było pokazane). Test `A_surface_that_throws_on_show_…` sprawdza też tę prośbę.
- `[low]` Błąd odczytu fontu po udanym pokazaniu zamieniał je w `oskCommandFailed` na poziomie `error` (adversarial 16). Log `oskFont` ma własne `try/catch` (`loaded: null`, `error: <typ>`). Nowy test `A_font_family_that_cannot_be_read_…`.
- `[low]` `EnqueueOsk` nie sprawdzał `_dead` po kolejkowaniu, a koniec wątku WindowManagera nie logował próśb OSK z kolejki (adversarial 19, edge-case 3). Jak w `Execute`: ponowne sprawdzenie i `FailOskQueued` (wpis `oskWindowShown`/`oskWindowHidden` z `Unexpected`), także w `finally` wątku. Nowy test `A_keyboard_request_to_a_stopped_window_manager_…` (App.Tests).
- `[low]` `tools/check-osk-netflix.ps1` krok 6 brał bazę `oskWindowShown` jako `liczba − 1` po `oskOpened`, więc mógł sprawdzić wpis poprzedniej rundy (adversarial 12, edge-case 11). Baza brana przed OK, jak w kroku 2.
- `[low]` 11g2 nie widział `pageOskDropped`, więc zgubione `osk{false}` przechodziło (edge-case 14, adversarial 9 częściowo). Krok liczy `pageOskDropped` od OK z 11g i zgłasza problem z przyczynami.
- `[low]` Krok 11 stracił sprawdzenie pierścienia w nagłówku (`ringInsideNav`) i `Assert-Ring` na każdym kroku przejścia do pola (adversarial 10). `Walk-RingToField` sprawdza pierścień po każdej strzałce, a `field-up` sprawdza `ringInsideNav` (na 11c pierścień ustępuje `input-active`).
- `[low]` `MissingWebTextSink` logował `reason: noHost` także przy hoście dev harness, który istnieje, ale nie pisze tekstu (adversarial 18). Przyczyna to teraz `noTextSink`; test zaktualizowany.
- `[low]` Dokumentacja `IOskSurface.Reposition` twierdziła, że okno jest wtedy ukryte; po `Hide(n)` i `Show(n+1)` w jednym przebiegu bywa widoczne (edge-case `claim` 1). Komentarz poprawiony.
- `[low]` (własny) `dotnet build -c Release` dawał 1 ostrzeżenie xUnit1026 (`OskPlacementTests`, nieużyty `stageY`), a „Auto Run Result” podaje 0/0; test liczył też oczekiwane przesunięcie tą samą formułą co kod (dla 1280×800 dane miały `stageY = 0`, prawda to 40). Dane poprawione, test używa parametru.

**Defer:**
- Kolejność ukrycia OSK względem komend okiennych gubi się w dwóch miejscach (przeskok przez dispatcher UI i `Drain`), limit pomiaru to ok. 625 ms, nie 200 ms, `queuedMs` nie obejmuje dispatchera (verification-gap 1 i 2, adversarial 3 i 4, edge-case 5 i 6, `claim` 3): `Update` w DW-231 (wpis 8.8).
- `Cursor="None"` nad panelem (adversarial 8, edge-case 9): już DW-232 (wpis 8.6).
- Nieudane pokazanie w WindowManagerze nie wraca do portu ani Orchestratora (adversarial 2, edge-case 2): DW-233.
- Okno OSK widoczne bez właściciela przy starcie i bez odmowy `WM_CLOSE`; `MainWindowHandle`/`CloseMainWindow` w kontrolach (adversarial 5 i 6): DW-234 (pokazanie przy starcie to wyjątek R4 z AD-9).
- Utworzenie okna OSK w `StartRun` bez osłony i zapasowego portu (adversarial 14, edge-case 7): DW-235.
- Ekran główny i DPI w rozmieszczeniu, region rogów przy zmianie DPI, wynik `SetWindowRgn` (adversarial 13 i 15, edge-case 8): DW-236.
- `Input.insertText` bez terminu; litera po `osk{false}` przy Home (adversarial 17, edge-case 10 i 4): DW-237.
- Późny autofokus (R1) poza 11h i 13c w kontroli D-pada (adversarial 11, edge-case 12 i 13): DW-238.

**Reject:**
- Adversarial 7, edge-case 15 (9b): analiza, nie wada; wynik jest pod DW-230 niżej.
- Adversarial 9, część o bazie `pageTextFocus` po OK: `Assert-TextFocusEntries` sprawdza naprzemienność wszystkich faktów przebiegu, więc ponowne `textFocus{true}` w odpowiedzi na `osk{true}` i tak daje problem.
- Adversarial 20 (`BeginInvoke` po starcie zamykania dispatchera): dotyczy tylko wyjścia aplikacji, kiedy nie ma czego pokazywać; `TeardownSequence` zwalnia port OSK przed WindowManagerem.
- Adversarial 21 (`cmdId` komend wyjścia przydzielane po komendach kroku, `Osk = exitTrace` nadpisuje ślad): oba zachowania są na `master` (`exitHide` i `Osk = exitTrace` sprzed 8.4); nic nie porządkuje po `cmdId`, a krok, który daje własny ślad OSK (otwarcie, zamknięcie, ignorowane), nie spełnia warunku wyjścia w `CloseOskAfterExit`.

**DW-230 (czerwona bramka pauzy).** Z diffu i logów: w czerwonym przebiegu z 21:55 (build `51f7c84` z pracą 8.4) i w przebiegu tego przeglądu sekwencja wpisów od `CloseApp` do `closeResolved` jest taka jak w zielonej bazie `cba9e10` (te same cmdId 156, zero wpisów OSK, `CloseOskAfterExit` bez `_osk` zwraca pustą listę), `web/` i droga `prepareClose`/`closeReady` są niezmienione; strona nie daje `pageHello` nowego dokumentu w 3 s. Oba czerwone przebiegi stoją na tym samym tytule konta („Ricky Gervais: Kocie życie”, 54-66 s), baza na innym („Love Is Blind”, ok. 1795 s). Przyczyny w kodzie 8.4 nie wskazano; `Update` w DW-230.

**Weryfikacja (UM760, po poprawkach):**
- `dotnet build MediaStation.slnx -c Release`: 0 błędów, 0 ostrzeżeń (przed poprawką testu: 1 ostrzeżenie xUnit1026).
- `dotnet test --project tests/MediaStation.Core.Tests -c Release`: 3194/3194; `tests/MediaStation.App.Tests`: 24/24; `dotnet test` (cała solucja, Debug): 3218/3218.
- `web/`: lockfile bez zmian, `npm run contracts`, `npm run typecheck`, `npm test` (vitest 1970/1970) zielone.
- `tools/check-dpad-verdict.ps1`, `check-watch-keys-prompt.ps1`, `check-dpad-title-steps.ps1`, `check-dpad-login-step.ps1`: kod 0; `check-checks-module.ps1` i `check-run-entries.ps1`: kod 0 w Windows PowerShell 5.1 i w pwsh 7. `check-netflix-pause.ps1` niezmieniony, więc bez `-SelfTest`.
- `tools/check-osk-netflix.ps1`: kod 0, PASS (dowody `osk-netflix-evidence-20261113-223557`; pokazania okna `queued 0 ms`, `visible 5-13 ms`, `result completed` w kroku 2 i trzech rundach Home).
- `tools/check-netflix-dpad.ps1`: kod 0, kroki 1-17, PASS (dowody `netflix-dpad-evidence-20261113-223719`; nowe asercje przejścia do pola wykonały się 9 razy bez problemu, 11g2 `osk active: handled`, `osk closed: handled`, zero `pageOskDropped`).
- `tools/check-netflix-pause.ps1`: jeden przebieg, **kod 1** (dowody `netflix-pause-evidence-20261113-224243`): 6 problemów, wszystkie w kroku 9b (`closeResolved timeout`, brak `pageHello`/`pageScreen`/`pageCloseReady`, 3000 ms, „closeResolved timeout x2”); kroki 1-9a, 9c, 9d i reszta zielone. Bramka kryterium odbioru 8.4 nie jest spełniona; decyzja o przebiegu bazowym z `master` należy do Build leada.

**Decyzja Build leada (2026-11-14 (auto), „Build lead: epic-osk (2)”, UM760 MEDIASTATION / F7BSI / EliteMini Series).** Przebieg bazowy `tools/check-netflix-pause.ps1` z `master` `51f7c84` (sesja „Check: pauza z master (DW-230)”, dowody `netflix-pause-evidence-20261113-225317`) na tym samym tytule też kończy się kodem 1, a 6 problemów jest wyłącznie w kroku 9b. Wada kroku 9b nie pochodzi więc z 8.4. W tym wpisie krok 9b `tools/check-netflix-pause.ps1` jest wyłączony z werdyktu jako znany czerwony krok z DW-230, a pozostałe kroki (1–9a, 9c, 9d i dalsze) są zielone w obu przebiegach z gałęzi. Przed scaleniem kontrole z `merge_checks` przeszły w worktree: `dotnet test` 3218/3218, w `web/` `npm run contracts` i `npm test` 1970/1970, cztery skrypty werdyktu D-pada z kodem 0, a `check-checks-module.ps1` i `check-run-entries.ps1` z kodem 0 w PowerShell 5.1 i w pwsh 7. Scalenie: `9de32d3`.
