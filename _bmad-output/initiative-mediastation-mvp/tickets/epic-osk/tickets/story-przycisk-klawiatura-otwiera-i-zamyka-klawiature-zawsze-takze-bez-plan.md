---
title: 'Przycisk Klawiatura otwiera i zamyka klawiaturę zawsze, także bez fokusu w polu tekstowym'
type: 'feature'
ticket: 25
created: '2026-11-15'
status: 'built'
baseline_revision: '0777118d3a27fe816de59aa163a57f217e442264'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md'
warnings: [oversized]
deferred: []
---

Plan: ran on UM760 (MEDIASTATION / F7BSI / EliteMini Series), 2026-11-15. Ryzyko podniesione z `low` do `medium`: zmiana obejmuje kontrakt Core (`OskTargetKind`, nowy Command, pole `ShellSnapshot`), sesję OSK bez `appId` (4 miejsca dziś wyłuskują `_appsById[osk.AppId]`), okno WPF i Shell.

<intent-contract>

## Intent

**Problem:** Action `Keyboard` (F2) bez zgłoszonego `textFocus` daje dziś `oskIgnored` (`noTextFocus`, `noWindow`, `shellNoTextFocus`), więc przycisk nie otwiera klawiatury bez pola ani na ekranie głównym (odbiór UM760 runda 2, B14, DW-286; R8 i Done when 6 przepisane).

**Approach:** Zbudować kierunek AD-8 „Klawiatura bez pola” i AD-9 „Wskazówka bez pola” (Winston, 2026-11-15 (auto)): `Keyboard` `press` poza `osk` otwiera OSK zawsze, w `osk` zamyka; OSK bez pola ma `target` `none` (bez żadnego `TextSink`, ze wskazówką `osk-hint`), późne pole daje `SetOskTarget` bez zamknięcia, DW-227 tylko z polem, nad ekranem głównym `ShellSnapshot.shellOsk` chowa fokus Shella. Bez zmiany `web/page` (punkt (6) EXPERIENCE i dokładny powrót ringu → DW-299).

## Boundaries & Constraints

**Always:**
- Otwarcie z `textFocus` (DW-109, OK na polu, autofokus) i zamknięcia Back, Home, „Gotowe”, siatka wyjść działają po staremu (R1, R6); `oskIgnored` zostaje tylko ze `staleShowId`.
- Okno OSK się nie aktywuje (`oskWindowActivated` 0); znaki bez pola nie idą do CDP (`Input.insertText`, `Input.dispatchKeyEvent`), `SendInput`, `trustedKey`, bufora ani logu; bez `textInsertDropped`/`oskTextDropped` przy `none` (R7, AD-13).
- `SetOskTarget` tylko z `none` na `web(appId)` tej samej aplikacji, gdy jest `Foreground` i tryb `osk`; bez nowego `showId`, routingu i drugiego `SendPageOsk`; port wykonuje go w tej samej kolejce co `Show`/`Deliver`, nieaktualny albo zamknięty `showId` pomija; fokus panelu zostaje na tym samym klawiszu (bez `Reset`).
- Pokazanie i schowanie OSK nad aplikacją nadal nie zmienia snapshotu; OSK w `shell` zmienia (`shellOsk`, nowy `rev`).
- Nowe rekordy pod testem refleksji „bez pola na tekst” (AD-16); komentarze i logi po angielsku.
- Zmiany AD w budowie wg „Zmiana AD w budowie”: lista „Zastępuje” z AD-8 „Klawiatura bez pola” wykonana, znaczniki `[kierunek 8.25]` i „do zbudowania” zdjęte, znacznik `[ticket 8.25]` i `(auto)`, wpis `event` w `.memlog.md` architektury.
- Nowe DW od DW-300.

**Never:**
- Żadnej zmiany w `web/page/` (`git diff --stat 0777118d3a27fe816de59aa163a57f217e442264 -- web/page` puste). Gdy budowa musiałaby go zmienić: `blocked` z powodem.
- Bez `tools/check-netflix-pause.ps1` (DW-166, DW-230), bez nowej metody CDP (AD-1), bez `Runtime.enable`, bez `SetCursorPos`.
- Bez bufora znaków, bez znaków jako klawiszy strony, bez otwierania wyszukiwania Netflixa, bez samoczynnego zamknięcia po czasie.
- `Keyboard` w trybie `app` bez aplikacji `Foreground` (przejściowo `Starting`) bez zmian: nic.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| web z polem | `app`+`web`, `HasTextFocus`, `Keyboard press` | `ShowOsk{web(appId)}`, `SendPageOsk{true}`, routing `osk`; `oskOpened reason=keyboard field=true` | — |
| web bez pola | `app`+`web`, bez `HasTextFocus` | `ShowOsk{none}`, `SendPageOsk{true}`, routing `osk` (`appType web`, `pointer allowed`, `clipHwnd` okna OSK); `oskOpened field=false`; brak `oskIgnored` | — |
| moonlight/native | z `hwnd` / bez `hwnd` | `foreground(hwnd)` jak dotąd / `none` zamiast `noWindow` | — |
| shell | tryb `shell`, `Keyboard press` | `ShowOsk{none}`, routing `osk` z `appType null`, `pointer allowed`, `clipHwnd` OSK; sesja bez `appId`; snapshot `shellOsk: true`; `oskOpened` bez `appId`, `field=false` | — |
| zamknięcie `Keyboard` | `osk`, z polem albo bez | `HideOsk`, (`SendPageOsk{false}` nad `web`), routing sprzed OSK (`shell` bez aplikacji); `oskClosed reason=keyboard action=keyboard`; nad shellem `shellOsk: false` | — |
| późne pole | `osk` `none` nad `web` X w `Foreground`, `textFocus{true}` X | `SetOskTarget{showId, web(X)}`, `oskFieldGained {showId, appId}`; wskazówka znika, okno maleje | fakt innej aplikacji, `osk` z polem, aplikacja nie `Foreground` → tylko pamięć |
| DW-227 | `textFocus{false}` celu | cel `web(appId)` (od otwarcia albo z `SetOskTarget`) → `oskClosed textFocusLost`; `none` → tylko pamięć | — |
| znaki bez pola | `none`, litera/wariant/Spacja/Usuń z D-pada i kliku | panel reaguje (`oskActionApplied`/`oskPointerApplied` jak dotąd), żaden sink nie wołany, zero warn | — |
| Home nad shell-OSK | `osk` w `shell` | `HideOsk`, `SetInputRouting shell`, potem zwykłe Home (snapshot `shellOsk:false`), Action `home` do Shell | — |
| siatka wyjść nad shellem | OSK w `shell`, aplikacja wychodzi na `Foreground` albo przełączenie z zewnątrz | `HideOsk` pierwsza, bez `SendPageOsk`, `oskClosed reason=exit`; snapshot kroku ma `shellOsk:false` | — |
| `SetOskTarget` w porcie | `showId` nieaktualny/zamknięty | pominięty, jak `Deliver` dla tego przypadku | log porzucenia jak `oskActionDropped` |

</intent-contract>

## Code Map

Core (`src/MediaStation.Core/`):
- `Contracts/OskCommands.cs` -- `OskTargetKind {Web, Foreground}` L4-11 (+`None`), `OskTarget` L18 z fabrykami L21/L24 (+`None` z `AppId`/`Hwnd` null), `ShowOsk` L32, `HideOsk` L38, `SendOskAction` L44; nowy `SetOskTarget(long CmdId, long ShowId, OskTarget Target) : Command`.
- `Contracts/MessageTypes.cs` L32-34 -- dopisać `SetOskTarget` (schemat `set-osk-target` z `ContractJson.SchemaFileName`).
- `Contracts/ShellSnapshot.cs` L56-61 -- dopisać na końcu `bool ShellOsk` (kolejność pól = kontrakt); konstrukcje: `Orchestrator.cs:273`, `Config/ShellSnapshotFactory.cs:19` (start: `false`).
- `Orchestrator/Orchestrator.Home.cs` `OnAction` L22-59 -- `Keyboard` w `shell` (L36-39) daje dziś `ShellNoTextFocus`; tu otwarcie shell-OSK.
- `Orchestrator/Orchestrator.Osk.cs` -- `OskTrace` L43 (+init `Field`, nowy `OskTraceKind` dla `oskFieldGained`), `OskReasons` L54-85 (usunąć `NoTextFocus`, `NoWindow`, `ShellNoTextFocus`), `_osk`/`_showId` L90-91, `OskSession(ShowId, AppId)` L97 (→ `string? AppId`, + `OskTarget Target`), `OnKeyboardInApp` L110-122, `OpenOsk` L129-145 (`clipHwnd` L139-140; przyjmuje dziś niepuste `AppState`), `OnOskAction` L152-171 (Home L154-159, Keyboard L161-164), `OnOskCloseRequested` L177-187, `CloseOsk` L193-212 (`PageOsk(_appsById[osk.AppId])` L198), `RouteBeforeOsk` L215-218, `CloseOskAfterExit` L226-247 (L230, L240 wyłuskują `AppId`).
- `Orchestrator/Orchestrator.TextFocus.cs` `OnPageTextFocus` L29-64 -- DW-109 L52-55, DW-227 L57-61 (dodać „cel `web`”), późne pole między L55 a L57.
- `Orchestrator/Orchestrator.cs` -- `Handle` L231-241 (`CloseOskAfterExit` po kroku; snapshot kroku zbudowany wcześniej → nieaktualne `shellOsk`), `Snapshot()` L262-279, `Route()` L311-315.
- `Orchestrator/Orchestrator.Leave.cs` L160-166 -- `PageSessionReady` nad otwartą OSK (null-safe `string.Equals`; zostaje).
- `Ports/Ports.cs` L154-164 -- `IOskPort` (+metoda dla `SetOskTarget`).

App (`src/MediaStation.App/`):
- `Orchestrator/CommandRouter.cs` L154-169 -- case dla `SetOskTarget` (inaczej `commandWithoutPort`).
- `Orchestrator/OrchestratorLoop.cs` `LogOsk` L239-265 -- nazwy wpisów L258-263 (`_` → `oskIgnored`: nowy kind musi dać `oskFieldGained`), pole `field` w `oskOpened`.
- `Platform/Window/WindowOskPort.cs` -- kolejka `Item` L99/L711-718, `Enqueue`/`Drain`/`Process` L290-352, `IsClosed`/`IsUnusable` L243/L252, `_target` L111 (`OnShow` L362, `OnHide` L447), `oskPanelShown` L381-391, `oskFont` L413-428, `Perform` L617-639, `Type` L646-667, `Delete` L674-695, `DropNoSink` L704-709 (przy `none` wczesny cichy powrót po `IsUnusable`).
- `Shell/OskPanelModel.cs` -- `OskView` L71 (jedyna konstrukcja L148), `Reset` L165-173, `CanPoint` L243-254.
- `Shell/OskPanelController.cs` -- `ShowId` L96, `Show` L105-110, `Deliver` L313-333 (powody porzucenia L8-17).
- `Shell/OskWindow.xaml` L24-41 (`Rows`, dziecko 0 = `VariantsHost`; `ShowLayer` usuwa wszystko poza indeksem 0) i `OskWindow.xaml.cs` -- `Reposition` L99-119 (`panelHeight` + `OskVariantsRowHeight` gdy `_variantsOpen`), `Present` L122-143, `LoadedFontFamily` L146-156, `RoundCorners` L207-220, `ShowVariants` L272-302.
- `Shell/OskResources.xaml` -- `OskText2Color`/`OskText2` L18/L26 są; `OskVariantsRowHeight` 86 L62; typografia L72-75 (dodać `body`: 26, `Normal`, lineHeight 1.3).
- `Resources/Fonts/RobotoFlex-Medium.ttf`, `OFL.txt`; `MediaStation.App.csproj` L33-42 (komentarz z przepisem: `@fontsource-variable/roboto-flex` 5.3.0, latin + latin-ext scalone, fontTools `varLib.instancer --static`, nazwy ustawione ręcznie: ID1 „Roboto Flex”, ID4/ID6 wg wagi, usWeightClass).
- `Shell/ShellBridge.cs` L113-123 -- `snapshotPublished` (dziś `rev`, `focusRequest`; dodać `shellOsk`).
- `Platform/Input/ClipCursorGate.cs` -- mierzy okno przy każdym `Apply`; zaczepiony clip idzie za zmianą prostokąta przy następnym zdarzeniu (nie zmieniać).

web/shell (`web/shell/src/`):
- `focus.ts` -- `FocusState` L22-38, `applyFocusRequest` L74-89, `reconcileMenu` L91-99 (zamyka AppMenu przy `foreground`; dodać `shellOsk`), `applySnapshot` L102.
- `Placeholder.tsx` -- `tab--focused` L37-41, `focused` kafelka L54, `--row-offset` L24-26 (zostaje bez zmiany przy `shellOsk`); `AppMenu.tsx` (`appmenu__item--focus`).
- `bridge.ts` `isSnapshot` L63-74 -- wymagać `typeof shellOsk === 'boolean'`.
- Testy: `focus.test.ts` (fabryka `snapshot()` L31-37, AppMenu L320-400, `reconcileMenu` L383-392), `Placeholder.test.tsx` (L58-64, L73-79), `bridge.test.ts` (L41-74).

Kontrakty: `web/contracts/schema|generated` są git-ignored i nie istnieją w świeżym worktree — `npm run contracts` (eksport z testu `Category=SchemaExport`) przed `typecheck`/`vitest`.

Testy C# (`tests/MediaStation.Core.Tests/`, chyba że zaznaczono):
- `CoreMessageContractTests.cs` -- refleksja L144-155 (L146 lista rekordów), enum `kind` L167 (`["web","foreground"]` → + `"none"`), lista nazw L682 (+`setOskTarget`), lista plików schematów L1047-1117 (+`set-osk-target.schema.json`), envelope L96-124 (wzór round-tripu), `ShellSnapshot` L572.
- `ShellSnapshotContractTests.cs` (L9, L16, JSON L29/L52/L108, required L182), `LatestSnapshotSlotTests.cs:9`, `ShellOutboxTests.cs:8`.
- `OrchestratorOskTests.cs` (L113, L125, L165, L177, L190, L437-445, L618-633, Home L403/L422, siatka L637/L649, rev L679, refleksja L829), `OrchestratorOskClosingTests.cs` (DW-227 L108/L136/L195/L206, Home/wyjścia L320-415), `OrchestratorTextFocusTests.cs` (L145, L431, L457), `OrchestratorLoopTests.cs` (sekwencja L1250-1293, L1313), ukryte: `OrchestratorActionTests.cs` L177-188 i `OrchestratorHomeTests.cs` L272-284 (zakładają, że `Keyboard` bez pola nic nie daje).
- `WindowOskPortTests.cs` (fakes L22/L111/L130, sinki L526/L592/L607, kolejka L212-259, closed/stale L314-422, dozwolone pola L730/L750, `oskFont` L494-508), `CommandRouterTests.cs` (`FakeOskPort` L647, L400), `LogOskPort.cs` (drugi `IOskPort`), `OskPanelTests.cs`, `ClipCursorGateTests.cs`.
- `OskWindowSourceTests.cs` -- tokeny `DesignTokens()` L45-76, typografia L239-252, wiersz wariantów L287-313, font `Resource` przypięty dokładnym napisem L315-324, zakazane typy L369-380, literały L342-365, dokładnie 4 `Focusable = false` w code-behind L414 (wskazówkę deklarować w XAML), wołający sinków L453-493.
- `tests/MediaStation.App.Tests/` -- `OskWindowHarnessTests.cs` (region L134), `OskWindowHitTestTests.cs`, `OskWindowCornerClickTests.cs` (wyższe okno L196). Pack URI fontu nie działa w App.Tests (WPF bierze inny krój).

Kontrole (`tools/`):
- `check-osk-netflix.ps1` -- `Enter-Step`/`Problem`/`Stop-NotApplicable` L235-252, `$vks['keyboard']` L297-301, `Get-OskState` L310, `Get-OskPageState` L404-411, `Press-OskKey` L456-467, `Wait-OskOpened` L490, `Open-OskByDpad` L497-519 (działa „skądkolwiek” z nagłówkiem), `Assert-OskShown` L521, `Wait-OskClosed` L590-616; krok 1 L907-950 (kończy na `browse`), `oskFont` L966-968, krok 3 (marker D-padem) L981-1003, krok 5 Back L1409-1422, krok 6 Home L1424-1458 (shell na wierzchu L1441-1451, potem OK na kafelku), krok 6d DW-110 L1611-1756 (runda `home-open`, gałąź L1736-1741 wymaga `oskIgnored noTextFocus`; F2 L1719-1722; gałąź tolerancyjna L1743-1751), krok 8 L2071-2110 (marker, `Get-OskShowLeaks`), werdykt L2112-2133, pomoc L1-123.
- `MediaStation.Checks.psm1` `Get-OskShowLeaks` L464-500 (lista dozwolonych pól wpisów portu w pokazie; dopisać nowe wpisy/pola, jeśli wpadną w zakres), `Send-Key` L175.
- `check-run-entries.ps1` L391-436 wyciąga z `check-osk-netflix.ps1` funkcje `Get-CursorDrift`, `Measure-CenterLanding`, `Measure-EdgeLanding`, `$script:LandingAttempts`, `Get-GalleryCardRects`, `Find-CardPointUnder`, `ConvertTo-CssPoint`, `Get-CssPointFacts` -- każda dokładnie raz (nie zmieniać nazw). `check-checks-module.ps1`: nowa funkcja nie może nosić nazwy funkcji modułu.
- `check-shell-long-title.ps1` L158-163 -- ręczny snapshot mostu; dodać `shellOsk = $false`, bo `isSnapshot` zacznie go wymagać.
- `check-netflix-dpad.ps1` -- nie dotyka `Keyboard` ani `oskIgnored`; bez zmian.

Dokumenty: `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` (AD-8 L379-411, AD-9 L450, AD-16 L717, AD-7 „`textFocus` i `osk`”), `.memlog.md` obok; `deferred-work.md` (DW-286, DW-227; nowe od DW-300).

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Contracts/OskCommands.cs`, `MessageTypes.cs`, `ShellSnapshot.cs`, `Config/ShellSnapshotFactory.cs`, `Ports/Ports.cs` -- `OskTargetKind.None` + `OskTarget.None`; Command `SetOskTarget`; `ShellSnapshot.ShellOsk` na końcu (start `false`); `IOskPort.SetTarget(SetOskTarget)` -- kontrakt AD-16.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs`, `Orchestrator.Home.cs`, `Orchestrator.TextFocus.cs`, `Orchestrator.cs` -- `OskSession(ShowId, string? AppId, OskTarget Target)`; `Keyboard` otwiera zawsze wg macierzy (`web` bez pola i `moonlight`/`native` bez `hwnd` → `none`, `shell` → `none` bez `appId`, routing `osk` z `appType null`); `OskTrace.Field` (init) i kind `FieldGained`; usunąć 3 powody; null-safe `CloseOsk`/`RouteBeforeOsk`/`CloseOskAfterExit` (bez aplikacji: bez `SendPageOsk`, powrót `Shell, null, Blocked`); Home nad shell-OSK: `HideOsk` + routing `shell`, potem `OnHome`; późne pole → `SetOskTarget` + `oskFieldGained`, `_osk` z celem `web`; DW-227 tylko przy celu `web`; siatka wyjść: shell-OSK żyje, póki tryb `osk` i żadna aplikacja nie jest `Foreground`; snapshot przy otwarciu i zamknięciu shell-OSK (`Snapshot()` czyta `_osk`), a gdy `CloseOskAfterExit` zamyka shell-OSK, snapshot kroku budowany na nowo po wyczyszczeniu `_osk` -- AD-8 „Klawiatura bez pola”.
- [x] `src/MediaStation.App/Orchestrator/CommandRouter.cs`, `OrchestratorLoop.cs`, `Shell/ShellBridge.cs` -- routing `SetOskTarget` do portu; `oskOpened` z `field`, nowy wpis `oskFieldGained {showId, appId}` (`info`); `snapshotPublished` z `shellOsk` -- ślad dla kontroli.
- [x] `src/MediaStation.App/Platform/Window/WindowOskPort.cs`, `Shell/OskPanelModel.cs`, `Shell/OskPanelController.cs` -- `Type`/`Delete` przy `none`: cichy powrót bez sinka i bez `oskTextDropped`; 4. `Item` (`SetTargetItem`) w tej samej kolejce, pomija nieaktualny/zamknięty `showId` z porzuceniem jak `Deliver`; zmienia `_target` na `web(appId)` bez `Reset` i ponownie prezentuje widok; `OskView` niesie flagę wskazówki (`true` przy `none`) -- AD-9.
- [x] `src/MediaStation.App/Shell/OskWindow.xaml`, `OskWindow.xaml.cs`, `OskResources.xaml` -- wskazówka zadeklarowana w XAML w slocie dziecka 0 `Rows` (obok `VariantsHost`, nie jako osobne dziecko), `TextBlock` `Focusable="False"`, bez tła i bez linii separatora, wyrównana do lewej krawędzi pierwszego klawisza, tekst stały „Tu nie ma pola do pisania. Gotowe zamyka klawiaturę.”; `Reposition` liczy wysokość z „wiersz wariantów albo wskazówka”; otwarty rząd wariantów zastępuje wskazówkę do swojego zamknięcia; tokeny `OskBody*` (26, `Normal`, 1.3) i druga rodzina/waga w słowniku -- DESIGN `osk-hint`.
- [x] `src/MediaStation.App/Resources/Fonts/RobotoFlex-Regular.ttf`, `MediaStation.App.csproj`, `WindowOskPort.cs` (`oskFont`) -- statyczna instancja wght 400 opsz 26 tym samym przepisem co Medium (latin + latin-ext, `uv run --with fonttools --with brotli`, ID1 „Roboto Flex”, ID2 „Regular”, ID4 „Roboto Flex Regular”, ID6 „RobotoFlex-Regular”, usWeightClass 400), `Resource` w csproj i komentarz z przepisem; `oskFont` loguje też rodzinę `body` w nowym polu `loadedBody` (dopisane do list dozwolonych pól: `WindowOskPortTests.cs` L750 i `oskFont` w `Get-OskShowLeaks`; kontrola L966-968 wymaga też `loadedBody == 'Roboto Flex'`) -- AD-9.
- [x] `web/shell/src/focus.ts`, `Placeholder.tsx`, `AppMenu.tsx`, `bridge.ts` -- przy `shellOsk` brak `tab--focused`, `tile--focused` i `appmenu__item--focus`, stan fokusu nietknięty, `reconcileMenu` zamyka AppMenu; `isSnapshot` wymaga boolean `shellOsk` -- jeden fokus (R4).
- [x] testy C# z Code Map + nowe -- każdy wiersz macierzy (w tym `Keyboard` w `web` z polem i bez, `moonlight`/`native` z `hwnd` i bez, `shell`, `osk`), `SetOskTarget` (tylko z `none`, tylko aplikacja celu w `Foreground` i `osk`; inna aplikacja, cel `web` i `Background` nic nie dają), DW-227 tylko przy `web` (także po `SetOskTarget`), Home/panel/`Keyboard` nad shellem z routingiem `shell`, siatka wyjść nad shellem bez `SendPageOsk`, `shellOsk` w snapshocie (także po wyjściu z siatki), port przy `none` (żaden fake sink nie wołany, zero warn, `oskActionApplied` jest), kolejność `SetTarget` w kolejce, pominięcie nieaktualnego `showId`, kontrakty (refleksja, enum, nazwy, pliki schematów, round-trip `setOskTarget`), test źródła wskazówki i tokenu `body`, w `MediaStation.App.Tests` test `GlyphTypeface` obu plików TTF (rodzina „Roboto Flex”, waga 400 i 500) i wysokość okna +86 px sceny przy wskazówce -- AC 4 wpisu.
- [x] `web/shell/src/focus.test.ts`, `Placeholder.test.tsx`, `bridge.test.ts` -- fixture'y z `shellOsk`; Vitest: brak fokusu przy `shellOsk:true`, zamknięcie AppMenu, ten sam element (zakładka/kafelek) po `false`, guard odrzuca brak `shellOsk`.
- [x] `tools/check-osk-netflix.ps1`, `tools/MediaStation.Checks.psm1`, `tools/check-shell-long-title.ps1` -- kroki opisane w AC 5-8; runda `home-open` 6d czeka na `oskOpened field=false` (bez `oskIgnored`), potem F2 zamyka (`reason=keyboard`); gałąź tolerancyjna 6d nie dopuszcza już `oskIgnored`; `Get-OskShowLeaks` dopuszcza `loadedBody` w `oskFont` oraz `oskFieldGained {showId, appId}` i pole `field` w `oskOpened`, gdy sprawdza wpisy Orchestratora w pokazie; pomoc i zdanie PASS zaktualizowane; fałszywy snapshot z `shellOsk`.
- [x] `architecture-mediastation.md`, `.memlog.md`, `deferred-work.md` -- wykonać listę „Zastępuje” AD-8 „Klawiatura bez pola” (AD-8, AD-9, AD-7, AD-16), zdjąć `[kierunek 8.25]`/„do zbudowania”, dopisać `[ticket 8.25] (auto)`; `event` w `.memlog.md`; DW-286 `Update` (zbudowane, B14 w następnym odbiorze), DW-300: zaczepiony clip po `SetOskTarget` (okno maleje o 86 px) przy następnym zdarzeniu ściąga kursor stojący w pasie wskazówki do okna — przyjęte w AD-9 („zaczepiony clip maleje z nim”), jak przy zamknięciu rzędu wariantów, obserwacja dla odbioru.

**Acceptance Criteria:**
- AC 1: Given `dotnet test MediaStation.slnx` po zmianie, when biegną testy z zadania „testy C#”, then każdy wiersz macierzy I/O ma test zgodny z nowym R8, a testy Back, Home, „Gotowe”, D-pada, DW-109 i `staleShowId` przechodzą bez zmiany oczekiwań; żaden test ani kod w `src/` nie zawiera `noTextFocus`, `shellNoTextFocus` ani `OskReasons.NoWindow`.
- AC 2: Given `web/` po `npm run contracts`, when `npm run typecheck` i `npm test`, then oba kończą się kodem 0, a Vitest pokazuje brak fokusu Shella i zamknięte AppMenu przy `shellOsk:true` oraz ten sam element po `false`.
- AC 3: Given gałąź ticketu, when `git diff --stat 0777118d3a27fe816de59aa163a57f217e442264 -- web/page`, then wynik jest pusty.
- AC 4: Given `git grep -n "Input.dispatchKeyEvent\|SetCursorPos\|Runtime.enable" -- src` po zmianie, when porównany z bazą, then nie ma nowych wystąpień.
- AC 5 (E2E): Given Netflix na `browse` po kroku 1 `check-osk-netflix.ps1`, bez pola z fokusem, when kontrola wstrzyknie F2, wpisze D-padem marker (litery, „Spacja”, „Usuń”) i wstrzyknie F2 drugi raz, then log ma `oskOpened reason=keyboard field=false` z `appId` netflix i bez `oskIgnored`, okno OSK jest widoczne i o 86 px sceny (± 2 px fizycznych po skali) wyższe niż przy pokazaniu z polem w kroku 2, zrzut ekranu pokazuje wskazówkę, `oskActionApplied` rośnie, nie ma `textInsertDropped` ani `oskTextDropped`, adres strony się nie zmienia, strona nie dostaje `keydown`, a potem `oskClosed reason=keyboard action=keyboard`.
- AC 6 (E2E): Given wyniki `/search` po kroku 5 (Back, pole bez fokusu), when kontrola wstrzyknie F2, a potem sama zrobi `focus()` pola wyszukiwania i naciśnie literę na panelu, then log ma `oskOpened field=false`, potem `oskFieldGained` z tym samym `showId` bez `oskClosed` pomiędzy, okno maleje o wysokość wskazówki, litera trafia do `?q=`, a zamknięcie panelem daje `oskClosed` jak z polem.
- AC 7 (E2E): Given ekran główny na wierzchu po Home w kroku 6, when kontrola wstrzyknie F2, F2, F2, a potem Home, then log ma `oskOpened` bez `appId` z `field=false`, `snapshotPublished shellOsk=true`, `oskClosed reason=keyboard`, `snapshotPublished shellOsk=false`, drugie `oskOpened`, `oskClosed reason=exit action=home`; shell zostaje na wierzchu, a następne OK na kafelku uruchamia tę samą aplikację co bez F2 (fokus wrócił na ten sam kafelek).
- AC 8 (E2E): Given cały przebieg `check-osk-netflix.ps1`, when kończy się krok 8, then kod 0, `oskWindowActivated` 0, marker i polska litera nie występują w logu ani `measurements.jsonl`, `Get-OskShowLeaks` nie zgłasza nic, a runda `home-open` kroku 6d pokazuje `oskOpened field=false` zamiast `noTextFocus`.
- AC 9 (E2E): Given `check-netflix-dpad.ps1` na gałęzi, when biegnie raz na próbę, then kod 0 (kroki 1-17).

## Implementation Notes

Etap dev (Amelia, sesja „Dev 8.25”), ran on UM760 (MEDIASTATION / F7BSI / EliteMini Series), 2026-11-15, baza `0777118d3a27fe816de59aa163a57f217e442264`.

- **Core.** `OskTargetKind.None` i `OskTarget.None`; Command `SetOskTarget` (w `MessageTypes`, schemat `set-osk-target`); `ShellSnapshot.ShellOsk` na końcu (start `false`); `IOskPort.SetTarget`. `OskSession(ShowId, string? AppId, OskTarget Target)` z pomocniczą `OskApp` (null bez aplikacji); `OpenOsk(AppState?, ...)` otwiera zawsze (`web` bez pola, `moonlight`/`native` bez `hwnd` i `shell` dają `none`; `shell` z routingiem `osk` i `appType null` oraz snapshotem); `GainOskField` daje `SetOskTarget` i ślad `FieldGained`; DW-227 tylko przy celu `web`; Home nad shell-OSK: `HideOsk` + routing `shell`, potem `OnHome` z jednym snapshotem; `CloseOskAfterExit` zamyka shell-OSK, gdy tryb nie jest `osk` albo jakaś aplikacja jest `Foreground`, a `Handle` buduje snapshot kroku od nowa po jej zamknięciu. Usunięte powody `NoTextFocus`, `NoWindow`, `ShellNoTextFocus`. `OskTrace.Field` (init) i pole `field` w `oskOpened`.
- **App.** `CommandRouter` kieruje `SetOskTarget` do portu; `LogOsk` loguje `oskFieldGained` i `field`; `ShellBridge` loguje `shellOsk` w `snapshotPublished`. `WindowOskPort`: czwarty `Item` (`SetTargetItem`) w tej samej kolejce, pomija nieaktualny i zamknięty `showId` (wpis `oskActionDropped`), zmienia `_target` bez `Reset` i rysuje widok bez wskazówki; `Type`/`Delete` przy `none` wracają po `IsUnusable` bez sinka i bez wpisu. `OskView.Hint` jest stanem kontrolera (`Show(showId, hint)`, `ClearHint`), nie modelu, więc `CanPoint` jej nie widzi. Okno: `TopSlot` (Grid) w slocie dziecka 0 `Rows` z `VariantsHost` i `HintText` (`Focusable="False"`, bez tła), `Reposition` liczy wysokość z „slot otwarty” (wiersz wariantów albo wskazówka), otwarty wiersz wariantów zastępuje wskazówkę. Tokeny `OskBody*`, `OskHint*` stoją za typografią `OskText*`, bo `StaticResource` w stylu widzi tylko wcześniej zdefiniowane klucze (pierwsza wersja z tokenami po stylu kończyła hostem testów `UnsetValue` dla `LineHeight`). `RobotoFlex-Regular.ttf` (wght 400, opsz 26, latin + latin-ext) wycięty tym samym przepisem co Medium; przepis w komentarzu `MediaStation.App.csproj`; `oskFont` loguje `loadedBody`, a `LoadedFamilyOf` dopisuje wagę, gdy WPF wczytał inną niż zadaną.
- **Shell (web).** `shellOsk` w `isSnapshot` (wymagany boolean), `reconcileMenu(state, apps, shellOsk)` zamyka AppMenu, `Placeholder` nie rysuje `tab--focused`, `tile--focused` i fokusu pozycji AppMenu przy `shellOsk`, stan fokusu zostaje nietknięty. `web/page` bez zmian.
- **Kontrole.** `check-osk-netflix.ps1`: krok 1b (F2 bez pola na `browse`, marker + „Usuń” + „Spacja” D-padem, zamknięcie F2; AC 5), różnica wysokości okna w kroku 2 (86 px sceny ±2), krok 5b (późne pole; AC 6), `Test-ShellKeyboard` w rundzie 1 kroku 6 (AC 7), runda `home-open` kroku 6d czeka na `oskOpened field=false`, a gałąź tolerancyjna nie dopuszcza `oskIgnored` (AC 8), `loadedBody`, pomoc i zdanie PASS; `Get-OskShowLeaks` zna `loadedBody`, `oskOpened {…, field}` i `oskFieldGained`; `check-run-entries.ps1` ma dwa nowe przypadki; `check-shell-long-title.ps1` ma `shellOsk = $false`.
- **Dokumenty.** AD-8 (tabela, `Keyboard` w `press`, Utrata pola, Ślad w logu, Siatka wyjść), AD-9 (wyzwalacze, `none`, font, Wskazówka bez pola), AD-7, AD-16: znaczniki `[kierunek 8.25]` i „do zbudowania” zdjęte, w to miejsce `[ticket 8.25, 2026-11-15 (auto)]`, lista „Zastępuje” wykonana; `event` w `.memlog.md`; DW-286 `Update`, nowe DW-300 (clip po `SetOskTarget`).
- **Decyzje (auto), 2026-11-15.** (1) `Keyboard` w trybie `shell` z aplikacją w `Starting` otwiera OSK nad ekranem głównym, a aplikacja wychodząca na `Foreground` zamyka ją z `exit` bez `action` (zdanie „w trybie `app` bez `Foreground` nic” dotyczy trybu `app`; zapisane w AD-8). (2) Wskazówka i dwa wiersze rozróżniane wagą: dwa pliki jednej rodziny „Roboto Flex”, waga rozstrzyga o twarzy; test na plikach (`FontFamily` z folderu) pokazuje, że WPF wybiera 400 dla `Normal` i 500 dla `Medium`. (3) Port nie sprawdza rodzaju celu `SetOskTarget`: jedyny nadawca to Orchestrator, a tylko on zna regułę „z `none` na `web`”.
- **Pominięte: kontrola pauzy** (`tools/check-netflix-pause.ps1`, DW-166, DW-230) nie biegnie, bo `web/page` bez zmian (`git diff --stat 0777118d3a27fe816de59aa163a57f217e442264 -- web/page`: puste).

### Weryfikacja (etap dev, bez uruchamiania aplikacji i kontroli na żywo)

- `dotnet build MediaStation.slnx -c Release`: kod 0, 0 błędów, 0 ostrzeżeń.
- `dotnet test MediaStation.slnx -c Release`: 3930 testów, 0 niepowodzeń (Core.Tests i App.Tests). Pierwszy przebieg po zmianach miał 9 czerwonych testów (stare oczekiwania `oskIgnored`, lista pól `oskFont`, kolejność schematów); poprawione według nowego R8, a potem dopisane testy z AC 1 (`OrchestratorOskNoFieldTests`, port, panel, źródło okna, `OskWindowHintTests`).
- `web/`: `npm run contracts`, `npm run typecheck` (kod 0), `npm test` (52 pliki, 2015 testów).
- `check-run-entries.ps1`, `check-checks-module.ps1` w `powershell` i `pwsh`: kod 0 (wszystkie przypadki). Parser AST `check-osk-netflix.ps1`, `check-shell-long-title.ps1`, `MediaStation.Checks.psm1` w `powershell` i `pwsh`: 0 błędów.
- AC 3: `git diff --stat 0777118d3a27fe816de59aa163a57f217e442264 -- web/page`: puste. AC 1: `git grep -n "noTextFocus\|shellNoTextFocus" -- src tests web tools`: puste; `OskReasons.NoWindow` nie istnieje (`noWindow` w `BrowserHost.Probe.cs` to wynik sondy, nie powód OSK). AC 4: `git grep` na `Input.dispatchKeyEvent`, `SetCursorPos`, `Runtime.enable` w `src`: te same wystąpienia co w bazie (komentarze i stałe sesji CDP), żadnego nowego.
- AC 5-9 (E2E): etap `fp-e2e` (żywa aplikacja, `check-osk-netflix.ps1`, `check-netflix-dpad.ps1`); dev ich nie uruchamia.

## Plan Change Log

## Review Triage Log

### 2026-11-15 — Review pass
- verdicts: 21 findings — high 0, medium 1, low 20, false 0, maybe-false 0 (8 poprawionych: 1 `medium` i 7 `low`; 13 odrzuconych `low`, w tym już zapisane DW-300 i opisowy raport lensu intencji)
- findings:
  - `[low]` `[patch]` AD-9 „Font i ikony” mówi o jednej instancji wght 500 (blind-hunter) — poprawione: dwie instancje, `loadedBody`.
  - `[low]` `[reject]` `Test-ShellKeyboard` po `Problem` zwraca i może zostawić otwartą klawiaturę (blind-hunter) — to ścieżka już czerwonego przebiegu na żywo, a poprawka dokłada gałęzie; przebieg i tak jest FAIL.
  - `[low]` `[patch]` dwa kroki „6.” w pomocy `check-osk-netflix.ps1` (blind-hunter) — etykieta „6 (round 1, ticket 8.25)”.
  - `[low]` `[reject]` stałe `86` i `1696` skopiowane do kontroli i testu (blind-hunter) — wartości sceny, które testy źródła przypinają do tokenów; rozjazd złapią `OskWindowSourceTests`.
  - `[low]` `[reject]` `OnSetTarget` loguje porzucenie jako `oskActionDropped` i nie sprawdza rodzaju celu (blind-hunter; edge-case E1) — plan każe „log porzucenia jak `oskActionDropped`”, a jedynym nadawcą jest Orchestrator (decyzja 3).
  - `[low]` `[reject]` DW-300: brak pomiaru kursora po zdjęciu wskazówki (blind-hunter) — już zapisane jako DW-300 (przyjęte w AD-9).
  - `[low]` `[patch]` słabe testy: `The_hint_is_no_key…` nie sprawdza wskazówki (blind-hunter, verification-gap) — usunięty, bo `OskWindowHintTests` mierzy to na oknie; pozostałe (Theory z jednym wierszem, test źródła) zostają.
  - `[low]` `[patch]` brak testu JSON dla `shellOsk: true` po stronie C# (blind-hunter) — `Shell_osk_true_serializes_as_a_boolean_after_the_focus_request_and_round_trips`.
  - `[low]` `[patch]` cienkie pokrycie siatki wyjść nad ekranem (blind-hunter) — testy `SystemResumed` i `ProcessExited` aplikacji w tle nad shell-OSK.
  - `[low]` `[patch]` `Keyboard` przy `Starting` niedookreślone w AD (blind-hunter; intent-alignment) — zdanie w AD-8 i decyzja (1) w Implementation Notes.
  - `[low]` `[reject]` wskazówka „Tu nie ma pola” bywa nieprawdziwa dla `moonlight`/`native` bez okna (blind-hunter) — przyjęte ryzyko w AD-8 („Ryzyka przyjęte”).
  - `[low]` `[patch]` AD mówi `oskFieldGained {showId, appId}`, kod loguje też `reason` (blind-hunter) — AD poprawione.
  - `[medium]` `[patch]` brak sprawdzenia, że WPF wybiera twarz 400 dla `Normal` i 500 dla `Medium`, a `loadedBody` podaje tylko nazwę rodziny (blind-hunter, edge-case E4, verification-gap) — `LoadedFamilyOf` dopisuje wagę, gdy wczytana jest inna niż zadana (kontrola wymaga gołej rodziny), a `OskWindowHintTests.Wpf_resolves_the_family…` sprawdza wybór twarzy z folderu.
  - `[low]` `[reject]` `Present` rzuca po `ClearHint` (edge-case E2) — wyjątek loguje `oskCommandFailed`, a następny `Present` z dowolnej Akcji rysuje właściwy widok; brak realnej ścieżki do zmiany stanu na stałe.
  - `[low]` `[reject]` `moonlight`/`native` z `hwnd` poznanym po otwarciu zostaje bez celu (edge-case E3) — przyjęte w AD („`moonlight`, `native` i `shell` nie zgłaszają `textFocus`”, ich `none` zostaje do zamknięcia).
  - `[low]` `[reject]` shell-OSK zamykana bez Akcji, gdy aplikacja wychodzi na `Foreground` (edge-case E5) — reguła siatki wyjść z planu; OSK nad ekranem głównym nie ma celu, więc nic nie traci.
  - `[low]` `[reject]` test `The_hint_is_no_key…` jest zbędny (verification-gap, inne) — scalone z wierszem „słabe testy” wyżej.
  - `[low]` `[reject]` brak asercji `snapshotPublished.shellOsk` w testach (verification-gap, inne) — to samo pokrycie ma pole `focusRequest`; sprawdza je kontrola na żywo.
  - `[low]` `[reject]` DW-300 bez pomiaru (verification-gap, inne) — już zapisane.
  - `[low]` `[reject]` intent-alignment, czytanie D2 („`Keyboard` przy `Starting` zawsze nic”) — opisowy raport; rozstrzygnięte decyzją (1), tryb `shell` otwiera.
  - `[low]` `[reject]` intent-alignment, powierzchnie testów (Core/port/panel zamiast urządzenia) — opisowy raport bez wady; urządzenie i log pokrywa etap E2E (AC 5-9).

## Design Notes

- Sesja shell-OSK: `AppId` null, `Target` `none`. Wszystkie wyłuskania `_appsById[osk.AppId]` idą przez jedną pomocniczą, która zwraca `null` bez aplikacji; `OpenOsk` przyjmuje `AppState?`.
- Snapshot: `Snapshot()` liczy `ShellOsk = _osk is { AppId: null }`, więc wystarczy, że otwarcie i zamknięcie shell-OSK (także Home i siatka wyjść) zwracają snapshot zbudowany po zmianie `_osk`. Pokazanie nad aplikacją dalej `Snapshot: null` (test L679 zostaje).
- `OrchestratorResult.Osk` trzyma jeden ślad na krok; późne pole nie współistnieje z zamknięciem w tym samym kroku (warunki się wykluczają), więc nie trzeba listy.
- `--row-offset` Shella zostaje przy `shellOsk` (to położenie rzędu, nie fokus), żeby po zamknięciu nic nie skakało.
- opsz 26 dla `body` idzie za AD-9 „Wskazówka bez pola” (nowsza decyzja niż ogólne „opsz 32” z `.memlog.md` 2026-11-13); `tokens.css` Shella nie zmienia się.
- `GlyphTypeface` w `MediaStation.App.Tests` sprawdza dane, po których WPF wybiera krój z jednej rodziny (nazwa rodziny i `Weight`); żywy wybór kroju pokazuje zrzut wskazówki w E2E.
- Kolejność cięcia z EXPERIENCE (10) zachowana: wypada tylko (6) (DW-299).

## Verification

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- expected: kod 0, bez nowych ostrzeżeń.
- `dotnet test MediaStation.slnx` -- expected: kod 0. Gdy test pada przy scalaniu: nazwa testu i 3 powtórzenia w Implementation Notes.
- W `web/`: `npm ci` (świeży worktree), `npm run contracts`, potem `npm run typecheck` i `npm test` -- expected: kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1` i `tools/check-checks-module.ps1`, oraz to samo przez `pwsh -NoProfile -File` -- expected: kod 0.
- Parser AST `tools/check-osk-netflix.ps1`, `tools/check-shell-long-title.ps1` i `tools/MediaStation.Checks.psm1` w `powershell -NoProfile` i `pwsh -NoProfile` -- expected: 0 błędów.
- `git diff --stat 0777118d3a27fe816de59aa163a57f217e442264 -- web/page` -- expected: puste (AC 3); wynik w Implementation Notes.
- `git grep -n "noTextFocus\|shellNoTextFocus" -- src tests web tools` -- expected: puste.
- E2E (fp-e2e stage), bez operacji zasilania i ekranu, port CDP 9224, bez dodatkowych OK na koncie:
  - **Przygotowanie:** `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`; pilot odłożony, mysz w spoczynku (A9, DW-268); Edge z profilem `netflix` bez `MediaStation.exe` to sierota: sprawdzić, zamknąć, zapisać.
  - **`check-osk-netflix.ps1`**, raz na próbę -- expected: AC 5-8, kod 0.
  - **`check-netflix-dpad.ps1`**, raz na próbę -- expected: AC 9; krok 14 to znana niestabilność czasu (pojedyncze chybienie blisko limitu: jedno ponowienie); „nie dotyczy” tylko z przyczyn spoza kodu.
  - **`check-netflix-pause.ps1` nie biegnie** (DW-166, DW-230; `web/page` bez zmian, AC 3).
  - **Żywa ścieżka (R4-F2, R4-F3):** F2 przez prawdziwy hook, Orchestrator, okno i stronę, bez pola w `web` (AC 5, AC 6) i w `shell` (AC 7).
  - **Gałęzie bez przebiegu na żywo**, zapisane jawnie w E2E: `moonlight` i `native` (z `hwnd` i bez), siatka wyjść nad shellem, DW-227 po `SetOskTarget`, `SetOskTarget` z nieaktualnym `showId`, klik myszy na klawiszu przy `none`, rząd wariantów zastępujący wskazówkę, F2 ze źródła `remote` (kontrola wstrzykuje `keyboard`); pokrywają je testy z AC 1.

## Auto Run Result

Status: built (2026-11-15, etap dev, ran on UM760 MEDIASTATION / F7BSI / EliteMini Series, baza `0777118d3a27fe816de59aa163a57f217e442264`, trasa `full`, przegląd `thorough`).

**Zbudowana zmiana.** `Keyboard` otwiera klawiaturę zawsze, nad stroną bez pola, nad aplikacją `moonlight`/`native` bez okna i nad ekranem głównym, a zamyka ją zawsze. OSK bez pola ma cel `none` i wskazówkę `osk-hint`; znaki z panelu nie idą nigdzie. Późne pole daje `SetOskTarget` i `oskFieldGained` bez zamknięcia. DW-227 zamyka tylko OSK z polem. Nad ekranem głównym snapshot niesie `shellOsk`, a Shell nie rysuje fokusu. Bez zmiany `web/page` (DW-299).

**Pliki.** Core: `Contracts/OskCommands.cs`, `MessageTypes.cs`, `ShellSnapshot.cs`, `Config/ShellSnapshotFactory.cs`, `Ports/Ports.cs`, `Orchestrator/Orchestrator.Osk.cs`, `.Home.cs`, `.TextFocus.cs`, `Orchestrator.cs` (kontrakt, sesja bez `appId`, shell-OSK, późne pole, siatka wyjść, snapshot). App: `Orchestrator/CommandRouter.cs`, `OrchestratorLoop.cs`, `Shell/ShellBridge.cs`, `Platform/Window/WindowOskPort.cs`, `Shell/OskPanelController.cs`, `OskPanelModel.cs`, `OskWindow.xaml`, `OskWindow.xaml.cs`, `OskResources.xaml`, `Resources/Fonts/RobotoFlex-Regular.ttf`, `MediaStation.App.csproj` (port, panel, wskazówka, font body). Web: `web/shell/src/focus.ts`, `Placeholder.tsx`, `AppMenu.tsx`, `App.tsx`, `bridge.ts` i testy. Testy: nowe `OrchestratorOskNoFieldTests.cs`, `OskWindowHintTests.cs` oraz poprawione testy Core, portu, panelu, kontraktów i źródła okna. Narzędzia: `tools/check-osk-netflix.ps1`, `MediaStation.Checks.psm1`, `check-run-entries.ps1`, `check-shell-long-title.ps1`. Dokumenty: AD (`architecture-mediastation.md`, `.memlog.md`), `deferred-work.md` (DW-286 Update, DW-300).

**Przegląd.** 21 ustaleń czterech soczewek: 0 `high`, 1 `medium` (poprawione), 20 `low` (7 poprawionych, 13 odrzuconych). Zastosowane poprawki: waga face'u w `oskFont` i test wyboru twarzy, test JSON `shellOsk: true`, testy wyjść nad shell-OSK, usunięcie zbędnego testu, poprawki AD (font, `oskFieldGained`, `Starting`) i etykieta kroku w pomocy kontroli. Odroczone: brak (DW-300 zapisane przy budowie). Odrzucone z uzasadnieniem w `## Review Triage Log`.

**Zalecenie przeglądu niezależnego.** `followup_review_recommended: false`: poprawiono jeden wpis `medium` (waga twarzy fontu) i zero `high`.

**Weryfikacja.** Build 0 błędów i 0 ostrzeżeń; `dotnet test` 3930/3930; web: typecheck 0, 2015 testów; skrypty kontroli i parsery AST bez błędów w `powershell` i `pwsh`; `git diff --stat ... -- web/page` puste; `git grep noTextFocus|shellNoTextFocus` puste. Nie uruchamiano aplikacji ani kontroli na żywo (etap E2E).

**Ryzyka.** (1) Układ okna po zdjęciu wskazówki i zaczepiony clip kursora (DW-300) czekają na pomiar na żywo i odbiór UM760. (2) Wygląd wskazówki (waga 400, wyrównanie do lewej krawędzi klawisza `q`) ocenia zrzut `osk-hint.png` z etapu E2E. (3) Wybór twarzy fontu przez WPF z pack URI aplikacji sprawdza dopiero `oskFont` (`loaded`, `loadedBody`) w kontroli na żywo; test w repozytorium sprawdza wybór z folderu plików.


## E2E checks

Maszyna: MEDIASTATION (UM760; płyta F7BSI, EliteMini Series), 2026-11-15. HEAD: `083f678fac6c416a8378ff8c2582e6bc1575be6a`. Build: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, kod 0; oba przebiegi zaczynają się wpisem `start` z `version` `1.0.0+083f678...`. Sierota Edge z profilem `netflix` bez `MediaStation.exe`: brak (był tylko domyślny Edge użytkownika w tle, nietknięty). Pilot odłożony, mysz w spoczynku. Dziennik: `%LOCALAPPDATA%\MediaStation\logs\mediastation-2026-11-15.jsonl`, wpisy z 19:22-19:33 UTC (godziny kontroli w konsoli są lokalne, +1 h).

### Attempt 1

| Scenariusz | Polecenie / działanie | Wynik | Dowód |
|---|---|---|---|
| AC 5: F2 bez pola nad Netflixem (`browse`) | `check-osk-netflix.ps1` (krok 1b) | pass | Kod 0, werdykt PASS. Log: `oskOpened reason=keyboard showId=1 appId=netflix-osk-check field=false` (19:22:24), potem `oskClosed reason=keyboard action=keyboard` (19:22:41). Zrzut `osk-hint.png` obejrzany: okno z napisem „Tu nie ma pola do pisania. Gotowe zamyka klawiaturę.” nad klawiszem `q`, nad stroną Netflixa. Różnica wysokości okna 86 px sceny ±2 asercją kroku 2. Brak `oskIgnored`, `textInsertDropped`, `oskTextDropped` w oknie przebiegu. |
| AC 6: późne pole na `/search` | krok 5b | pass | `oskOpened keyboard showId=3 field=false` (19:23:57.466), `oskFieldGained reason=textFocus showId=3` (19:23:58.599) bez `oskClosed` pomiędzy, potem `oskClosed reason=back showId=3` (19:23:59). Zrzut `osk-late-field.png`: `?q=zqzq1q`, wyniki widoczne. |
| AC 7: ekran główny | krok 6, runda 1 (`Test-ShellKeyboard`) | pass | `oskOpened keyboard showId=5 field=false` bez `appId` + `snapshotPublished rev=5 shellOsk=true`; `oskClosed reason=keyboard` + `rev=6 shellOsk=false`; `oskOpened showId=6` + `rev=7 shellOsk=true`; `oskClosed reason=exit action=home` + `rev=8 shellOsk=false` (19:24:10-13). Zrzut `shell-osk.png` obejrzany: ekran główny bez fokusu zakładki i kafelka, klawiatura ze wskazówką. Następne OK na kafelku uruchamia tę samą aplikację (kontrola, krok 6). |
| AC 8: cały przebieg | `check-osk-netflix.ps1` | pass | Kod 0, `oskWindowActivated` 0, 18 pokazów, „keyboard entries with a field outside the list: 0”, marker nie występuje w logu, `Get-OskShowLeaks` bez zgłoszeń, w logu tylko `appIconMissing x1` (ostrzeżenie). `oskFont` ma `loadedBody=Roboto Flex`. Runda `home-open` 6d: `oskOpened field=false` (showId=12) i `oskClosed reason=keyboard`, zero `oskIgnored` w oknie przebiegu. |
| AC 9: D-pad | `check-netflix-dpad.ps1` (raz) | pass | Kod 0, kroki 1-17, VERDICT PASS; krok 14 bez ponowienia. Dowody: `netflix-dpad-evidence-20261115-192747`. |

Uwaga: wyniki kontroli (kod 0, PASS) zapisałem z konsoli przebiegów; dziennik zawiera wcześniejsze przebiegi z `oskIgnored noTextFocus` z tego dnia (stary kod), nie z tego HEAD.

Gałęzie bez przebiegu na żywo (R4-F2/R4-F3), pokryte testami z AC 1: `moonlight` i `native` (z `hwnd` i bez), siatka wyjść nad shellem (aplikacja wychodząca na `Foreground`), DW-227 po `SetOskTarget`, `SetOskTarget` z nieaktualnym `showId`, klik myszy na klawiszu przy `none`, rząd wariantów zastępujący wskazówkę, F2 ze źródła `remote` (kontrola wstrzykuje `keyboard`). Pauza (`check-netflix-pause.ps1`) nie biegła (DW-166, DW-230; `web/page` bez zmian).

E2E verdict: pass
