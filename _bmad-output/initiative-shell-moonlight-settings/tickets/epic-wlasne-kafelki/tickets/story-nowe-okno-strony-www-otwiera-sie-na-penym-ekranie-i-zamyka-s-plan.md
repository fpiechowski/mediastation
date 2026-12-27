---
title: 'Nowe okno strony WWW otwiera się na pełnym ekranie i zamyka się przez Wstecz'
type: feature
ticket: '8'
created: '2026-12-26'
status: built
baseline_revision: 'f4e973febef7faa81c542c8a9723321da0d531c0'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-mediastation-mvp/deferred-work.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/tickets/epic-wlasne-kafelki/sonda-kafelkow-um760.md
  - tools/probe-tiles.mjs
  - src/MediaStation.App/Hosts/Browser/BrowserHost.Website.cs
  - src/MediaStation.App/Hosts/Browser/CdpTargets.cs
  - src/MediaStation.App/Hosts/ProcessAppHost.cs
warnings: []
deferred:
  - summary: |-
      DW-NEW-2.8-1: błędna para strona–uchwyt okna nie jest poprawiana (medium, niesprawdzone).
    evidence: |-
      BrowserHost.Windows.cs, `Pair`: strona, która ma już uchwyt, trzyma go, aż uchwyt zniknie. Uchwyt dostaje strona w kolejności pojawiania się, a po adopcji w kolejności Z. Okno spoza listy celów (np. DevTools albo dialog `edge://` z klasą `Chrome_WidgetWin_1`) może dostać parę ze stroną. Nie zmierzono, czy Edge z `--kiosk` otwiera takie okna.
    location: |-
      src/MediaStation.App/Hosts/Browser/BrowserHost.Windows.cs (`Pair`)
    severity: medium
  - summary: |-
      DW-NEW-2.8-2: host daje pełny ekran nowemu oknu strony, gdy kafelek jest w tle (low).
    evidence: |-
      Niezależny przegląd 2.8; szczegóły w deferred-work.md i w `## Independent review` tego planu.
    location: |-
      src/MediaStation.App/Hosts/Browser/BrowserHost.Windows.cs (`SetUpWindowAsync`)
    severity: low
  - summary: |-
      DW-NEW-2.8-3: adopcja może wziąć nowe okno za stronę główną, gdy jej historia nie zaczyna się od `about:blank` (low).
    evidence: |-
      Niezależny przegląd 2.8; szczegóły w deferred-work.md i w `## Independent review` tego planu.
    location: |-
      src/MediaStation.App/Hosts/Browser/BrowserHost.Probe.cs (`ConnectAdoptedWebsiteAsync`)
    severity: low
  - summary: |-
      DW-NEW-2.8-4: test adopcji z obcym dokumentem jest niestabilny, bo czeka na log, a nie na fakt (low).
    evidence: |-
      Niezależny przegląd 2.8; szczegóły w deferred-work.md i w `## Independent review` tego planu.
    location: |-
      tests/MediaStation.Core.Tests/BrowserHostTests.ForeignDocument.cs
    severity: low
---

<intent-contract>

## Intent

**Traces:** E02-REQ-11, OKR-1, INV-5, INV-8. Bilet domyka dla nowych okien także E02-REQ-06, E02-REQ-07, E02-REQ-08, E02-REQ-09, E02-REQ-10 i E02-REQ-13.

**Problem:** MediaStation zna tylko jedno okno kafelka strony WWW. Okno logowania otwiera się więc w połowie ekranu, a Wstecz i klawiatura działają na oknie pod nim. Po restarcie adopcja bierze pierwszy cel z listy, czyli często to nowe okno (DW-601).

**Approach:** BrowserHost obserwuje listę celów i okna procesu, przyjmuje nowe okna i podaje Orchestratorowi okno bieżące razem z pozostałymi. Orchestrator kieruje foreground, Wstecz i klawiaturę do okna bieżącego, a w tle minimalizuje wszystkie. Adopcja wybiera cel główny po historii, która zaczyna się od `about:blank`.

## Boundaries & Constraints

**Always:**
- INV-5, INV-8. Reguły AD-1, AD-5, AD-8, AD-9, AD-10, AD-15, AD-26, AD-27 i AD-31 obowiązują. AD-15 i AD-31 dostają tylko zmiany z tego planu.
- „Nowe okno” to każdy nowy cel `page` poza `devtools://` i `edge://`: osobne okno albo karta w oknie głównym. „Okno bieżące” to najnowsze otwarte nowe okno, a bez nich okno główne.
- Typ `web` ma ten sam wybór celu, listę metod, adopcję i stop. `WebsiteRegressionTests.cs` przechodzi bez zmian.
- Lista metod `website` rośnie tylko o `Page.close`, `Browser.getWindowForTarget` i `Browser.setWindowBounds`.
- Skrypt strony przyjmuje w każdym oknie tylko `hello` i `textFocus`. Każdy inny komunikat to `notAllowed`.
- `windowId` jest liczbą `long`. Komenda `setWindowBounds` nie idzie nigdy z `windowId` okna głównego.
- Log ma tylko `appId`, `hwnd` i nazwy stanów. Nie ma adresu, tytułu, identyfikatora celu ani tekstu wyjątku.
- Po `ProcessExited` host nie wysyła już `AppWindowAttached` tej sesji.
- `hitl` zostaje `false`. Testy .NET idą tylko z filtrem `Category!=Desktop`.

**Never:**
- `Runtime.enable`, `Target.*`, `Page.bringToFront`, `Page.reload` albo `Page.navigate` w nowym oknie lub przy adopcji.
- Reguła oparta na wysokości okna głównego (2159 px) albo na samej kolejności listy, gdy jest znacznik `about:blank`.
- Zmiany w `web/page/website/`, `web/page/runtime/`, `web/page/drivers/`, `apps.json` i manifeście Netflixa.
- Programy ze Sklepu i AUMID (2.7). Pola tekstowe w shadow DOM (DW-600).
- Żywe checki, sondy, start aplikacji, Edge z oknem, konto Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E02-REQ-11 | Osobne okno | Lista `[nowe, edge://, główne]`, stan `normal`, `windowId` 4294967301 | Jedno `setWindowBounds { windowId: 4294967301, bounds: { windowState: fullscreen } }` w ciągu 2 s, potem `AppWindowAttached` z nowym `Hwnd`, tym samym `rootPid` i `OtherHwnds = [główne]` | Brak |
| E02-REQ-11 | Karta | Nowy cel z `windowId` okna głównego | Bez `setWindowBounds`; Wstecz idzie do karty; `Hwnd` bez zmian | Brak |
| E02-REQ-11 | Obce cele | `edge://`, `devtools://`, `background_page`, `service_worker` | Bez połączenia i bez komend | Brak |
| E02-REQ-11 | Wstecz: pierwsza strona | Nowe okno: 1 wpis; `about:blank` i 1 strona | `Page.close`, `PageBackAnswered { handled: true }`, bez Home | Kanał zamknięty w trakcie `Page.close` to sukces |
| E02-REQ-11 | Wstecz: dalsza strona | Nowe okno: 2 strony | `Page.navigateToHistoryEntry` w tym oknie | Termin 500 ms i `navigateBackDropped`, jak dziś |
| E02-REQ-11 | Dwa szybkie Wstecz | Drugie naciśnięcie, zanim cel zniknie z listy | Drugie działa na poprzednim oknie | Cel nadal na liście po 2 s: okno znów jest bieżące |
| E02-REQ-11 | Strona zamyka okno | Cel znika z listy | Poprzednie okno jest bieżące; bez `CdpLost`, bez zmiany stanu i bez Shella | Brak |
| E02-REQ-11 | Znika starsze z dwóch | Lista bez starszego nowego okna | Bieżące zostaje; zmienia się tylko `OtherHwnds` | Brak |
| E02-REQ-11 | Błąd listy | Odczyt się nie udał | Nic się nie zmienia; następny odczyt za 500 ms | Brak |
| E02-REQ-11 | Okno bez CDP | Brak połączenia, błąd komendy albo brak odpowiedzi w 2 s | Kafelek działa; Wstecz idzie do ostatniego okna z kanałem; host próbuje dalej | Jeden `warn pageWindowFailed` na okno |
| E02-REQ-07 | Pole w nowym oknie | `textFocus{true}` okna bieżącego | `ShowOsk` z celem `foreground(hwnd nowego okna)` | Fakt sprzed zmiany okna bieżącego host oddaje zaraz po niej |
| E02-REQ-07 | Pole w innym oknie | `textFocus` okna, które nie jest bieżące | Bez Eventu | Brak |
| E02-REQ-07 | Zmiana okna z klawiaturą | Nowe okno, karta albo zamknięcie, klawiatura otwarta polem lub przyciskiem | `PageTextFocusReported(false)`, potem `AppWindowAttached`; klawiatura się zamyka | Brak |
| E02-REQ-07 | Dokument sprzed skryptu | Okno wczytane przed rejestracją | Klawiaturę otwiera przycisk; pole od następnego dokumentu | Brak |
| E02-REQ-06 | Zakazany komunikat | `trustedKey` albo `playback` z nowego okna | `notAllowed`, bez Eventu i komendy | `warn` jak dziś |
| E02-REQ-08 | Home z dwoma oknami | `Foreground`, `Hwnd` i `OtherHwnds` | Jedno `MuteProcessTree(rootPid)` i `MinimizeWindow` dla każdego okna | Okno już zniknęło: `CommandFailed`, stan bez zmian |
| E02-REQ-08 | Okno otwarte w tle | Nowy fakt w `Background` | `MinimizeWindow` tylko dla nieznanych uchwytów i `ShowShell`, gdy żadna aplikacja nie jest aktywna | Brak |
| E02-REQ-08 | Adopcja dwóch okien | Dwa okna procesu, CDP działa albo nie | Pierwszy `AppWindowAttached` ma oba uchwyty; oba okna zminimalizowane, drzewo wyciszone | Bez CDP: `cdpUnavailable` i `CdpLost`, jak dziś |
| E02-REQ-08 | Powrót, potem Wstecz | Okno główne zminimalizowane, nowe okno zamknięte w `Foreground` | Powrót aktywuje okno bieżące; po zamknięciu `ActivateWindow(główne)` | Brak |
| E02-REQ-13 | Zamknięcie | `StopApp` z dwoma oknami | `WM_CLOSE` do każdego okna, potem `ProcessExited` | Po 3 s zabicie drzewa, jak dziś |
| E02-REQ-09 | DW-601 | `[nowe, edge://, główne]`; `[główne, nowe]`; główne zaczyna się od `about:blank` | Cel główny to ten z `about:blank`; drugi jest nowym oknem | Nieczytelna historia znaczy brak znacznika |
| E02-REQ-09 | Bez znacznika | Żaden cel albo dwa cele z `about:blank` | Ostatni pasujący na liście | Brak |
| E02-REQ-09 | Jeden cel | Jeden pasujący cel | Ten cel, bez odczytu historii; CDP tylko `Page.enable` i rejestracja skryptu | Jak dziś |
| E02-REQ-10 | Log | Pełny przebieg i każdy błąd z adresem w tekście | Żaden wpis nie ma adresu ani tytułu | Brak |
| INV-5 | Netflix | Start, adopcja, stop typu `web` | Bez odczytu listy przez obserwatora i bez nowych komend | Brak |

</intent-contract>

## Code Map

**Host (`src/MediaStation.App/Hosts/Browser/`)**
- `CdpMethods.cs` -- `Website` ma 7 metod; dojdą trzy.
- `CdpTargets.cs` -- `PageWebSocketUrl` bierze pierwszy cel `page` i zostaje bez zmian dla `web`. `LoopbackWebSocket` użyj dla każdego celu.
- `CdpSession.cs:332` -- `CdpConnector.ConnectAsync(port)` odpytuje co 250 ms. `ReconnectAsync(endpoint)` łączy dokładny cel.
- `BrowserHost.cs` -- konstruktor i szwy. Kolejność blokad: `_gate` hosta, potem `_gate` sesji.
- `BrowserHost.Website.cs` -- `ConnectWebsiteCdpAsync`, `AdoptWebsiteCdpAsync`, `NavigateBackAsync`, `PreviousPage` (`EntryId` równe `null` to pierwsza strona).
- `BrowserHost.Probe.cs` -- `ProbeCoreAsync` wysyła pierwszy fakt; `TryReuseAdopted` powtarza `session.Hwnd`; `AttachAdoptedCdpAsync` woła `_connect(port)`, i to jest błąd DW-601.
- `BrowserHost.Launch.cs:143` -- pierwszy fakt po starcie. `BrowserHost.Cdp.cs` -- `InstallWebsiteAsync(cdp, script, addBinding, token)`, `CreateCdp`.
- `BrowserHost.PageMessages.cs` -- `OnWebsiteEvent`, `OnWebsiteBindingCalled`, `RefreshBindingAsync`, `ReportTextFocus`.
- `BrowserHost.Session.cs` -- jeden `_cdp`, `Hwnd` tylko do odczytu (0 po starcie), `Endpoint`, `AwaitsDocument`, `StopToken`, `MarkReady`.
- `BrowserHost.Stop.cs:121` -- `CloseMainWindow`, 3 s, `KillTree`. `WatchExit` wysyła `ProcessExited` pod `_gate` hosta.
- `BrowserProcess.cs:37` -- `WindowFinder`. `src/MediaStation.App/CompositionRoot.cs:684` -- podpięcie szwów.

**Wzory poza przeglądarką (nie zmieniaj)**
- `Hosts/ProcessAppHost.cs` -- `TryPostWindow` i `TryReportWindowChange`: sprawdzenie sesji i wysłanie faktu w jednej sekcji pod `_gate`.
- `Hosts/Moonlight/MoonlightHost.cs` -- `ObserveWindowAsync`: pętla obserwatora i dwa zgodne odczyty.
- `Platform/Window/WindowTreePicker.cs` -- `FindInTree`, `Descendants`, `BrowserWindowClass`. `Platform/Window/WindowClose.cs` -- `Post(hwnd)`.

**Core (`src/MediaStation.Core/`)**
- `Contracts/Messages.cs:123` -- `AppWindowAttached(AppId, Hwnd, RootPid, Adopted, Elevated = null)`.
- `Orchestrator/Orchestrator.Attach.cs` -- `OnAppWindowAttached` (zmiana okna: linie 53-66), `OnLateWindow`, `OnAdopt`.
- `Hwnd` zeruje się w `Orchestrator.Failures.cs:136,213` i `Orchestrator.Stop.cs:126`. Okna minimalizują: `Leave.cs:41` (`HideCommands`), `Home.cs:228`, `Startup.cs:136`, `Failures.cs:229`, `Attach.cs:81,131`.
- `Orchestrator.TextFocus.cs` -- `active: false` zamyka klawiaturę z celem `foreground` nad stroną, także otwartą przyciskiem.
- Bez zmian: `ForegroundOwnerResolver.cs` i `Orchestrator.ManagedWindows.cs` rozpoznają drugie okno po `rootPid`; dźwięk idzie po `rootPid`.

**Testy**
- `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs` -- `Harness`, `FakeTransport` (`HistoryResult`, `FailMethod`, `HoldMethod`), `FakeProcess`, `Reconnects`, `AddOrphan`.
- `BrowserHostTests.Website.cs` (`SiteHarness`, `SiteTransport`), `BrowserHostTests.WebsiteAdoption.cs` (`SiteAdoptSetup`), `CdpMethodsTests.cs:19`, `OrchestratorWebsiteTests.cs`, `SchemaExportTests.cs`, `WindowCommandExecutorTests.cs`.
- `web/contracts/host-literals.test.ts:28` -- „seven methods”. `web/page/edge/harness.ts` -- obsługa `Target.targetCreated` zamyka każdy obcy cel; bramka `Fetch` podaje strony tylko sesji głównej. `web/page/edge/website.edge.test.ts` -- przypadki strony.

## Tasks & Acceptance

**Execution:**

*Kontrakt i Orchestrator*
- [x] `src/MediaStation.Core/Contracts/Messages.cs` i `SchemaExportTests.cs` -- dodaj do `AppWindowAttached` opcjonalne `IReadOnlyList<long>? OtherHwnds = null`: pozostałe okna aplikacji. Host daje `null`, gdy ich nie ma, bo równość rekordu porównuje listę przez referencję. -- Home musi znać wszystkie okna.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.cs`, `Orchestrator.Attach.cs`, `Orchestrator.Leave.cs`, `Orchestrator.Home.cs`, `Orchestrator.Startup.cs`, `Orchestrator.Failures.cs`, `Orchestrator.Stop.cs` -- trzymaj `OtherHwnds` obok `Hwnd` i zeruj je razem. Każde miejsce, które minimalizuje `Hwnd`, minimalizuje potem pozostałe okna. Zmiana okna kafelka `website` w `Foreground` z innym `Hwnd` daje `ActivateWindow`. W `Background` daje `MinimizeWindow` dla nieznanych uchwytów i `ShowShell`, gdy żadna aplikacja nie jest aktywna. Inne typy działają jak dziś. -- E02-REQ-08 i „Okno bieżące”.
- [x] `tests/MediaStation.Core.Tests/OrchestratorWebsiteTests.cs`, `WindowCommandExecutorTests.cs` -- wiersze macierzy E02-REQ-07 i E02-REQ-08; Home, powrót, Wstecz, `CloseApp`, adopcja i `Failed` z dwoma oknami; `moonlight` bez nowych komend przy zmianie okna.

*Lista celów i DW-601*
- [x] `src/MediaStation.App/Hosts/Browser/CdpTargets.cs`, `CdpSession.cs`, `BrowserHost.cs`, `BrowserProcess.cs`, `src/MediaStation.App/CompositionRoot.cs`, `BrowserHostTests.Support.cs` -- dodaj szwy: odczyt listy (`null` to nieudany odczyt), wszystkie widoczne okna `Chrome_WidgetWin_1` drzewa bez właściciela i zamknięcie okna po `hwnd`. Szew `_connect` dostaje informację, czy to `website`. Dodaj czystą funkcję z listą celów `page` dla `website`, w kolejności listy, bez `devtools://` i `edge://`. Domyślna lista w `Harness` ma jeden cel z adresem `FakeTransport`. -- testy sterują listą i oknami.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.WebsiteAdoption.cs` -- napisz test DW-601 (`[nowe, edge://, główne]`) po szwach, a przed regułą. Uruchom go i zapisz w Implementation Notes czerwoną asercję. Potem dodaj resztę wierszy E02-REQ-09.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.Probe.cs`, `BrowserHost.Website.cs` -- wybór celu głównego według Design Notes 5.

*Nowe okna w hoście*
- [x] `src/MediaStation.App/Hosts/Browser/CdpMethods.cs`, `CdpMethodsTests.cs`, `web/contracts/host-literals.test.ts` -- trzy nowe metody; lista `web` bez zmian.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.Windows.cs` (nowy), `BrowserHost.Session.cs`, `BrowserHost.Launch.cs`, `BrowserHost.Probe.cs` -- obserwator, przyjęcie okna, para celu z uchwytem i raport (Design Notes 1-4). `TryReuseAdopted` podaje obecny widok okien.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs`, `BrowserHost.Website.cs` -- komunikaty z kanału każdego okna; `textFocus` tylko z bieżącego; Wstecz w oknie bieżącym.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.Stop.cs` -- zamknięcie wszystkich okien i zwolnienie ich kanałów przy stopie i wyjściu procesu (Design Notes 7).
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.WebsiteWindows.cs` (nowy) -- wiersze macierzy E02-REQ-06, 07, 10, 11 i 13 z `FakeTimeProvider`. Dodaj: brak `AppWindowAttached` po `ProcessExited`; ponowne podpięcie okna z zerwanym kanałem; jeden `warn` przy wielu próbach.

*L3 i dokumenty*
- [x] `web/page/edge/harness.ts`, `web/page/edge/website.edge.test.ts` -- opcja przebiegu `website`, która zostawia okno otwarte przez stronę, z bramką `Fetch` na jego kanale. Przypadek: strona otwiera `about:blank` jako popup, test łączy się z jego celem i rejestruje skrypt z bindingiem, a okno przechodzi na stronę fixture. Sprawdź `textFocus` pola, brak bindingu w świecie strony (`trustedKey` nie wychodzi), krok wstecz i zniknięcie celu po `Page.close`. Bez tej opcji harness działa jak dziś.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- AD-31: „Adopcja `website`” (reguła `about:blank`), „Nowe okno strony” (okno bieżące, minimalizacja i zamknięcie kilku okien), „Metody CDP tylko dla `website`”, „Stan po tickecie 2.1” (nowe okna są zbudowane). AD-1: trzy metody. AD-15 „Zmiana okna”: wyjątek dla `website` i pole `OtherHwnds`. Każda zmiana ma znacznik `[zbudowane, ticket 2.8, <data> (auto)]`.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- zamknij DW-601 z commitem i nazwą testu.

**Acceptance Criteria:**
- E02-REQ-11: WHEN strona kafelka `website` otworzy nowe okno, BrowserHost shall przejąć je z listy celów i ustawić mu `windowState: fullscreen` w ciągu 2 s.
- E02-REQ-11: BrowserHost shall nie wysyłać `Browser.setWindowBounds` do okna głównego.
- E02-REQ-11: MediaStation shall kierować foreground, Wstecz i klawiaturę ekranową do okna bieżącego.
- E02-REQ-11: WHEN użytkownik naciśnie Wstecz na pierwszej stronie nowego okna, BrowserHost shall zamknąć je przez `Page.close`, a kafelek shall zostać na pierwszym planie.
- E02-REQ-11: WHEN użytkownik naciśnie Wstecz poza pierwszą stroną okna bieżącego, BrowserHost shall cofnąć to okno.
- E02-REQ-11: WHEN nowe okno zniknie, MediaStation shall uznać poprzednie za bieżące bez `CdpLost` i bez wyjścia na ekran główny.
- E02-REQ-11: IF nowe okno nie przyjmie połączenia albo komendy CDP, THEN BrowserHost shall zapisać `warn` i zostawić kafelek działający.
- E02-REQ-07: WHEN pole tekstowe głównej ramki nowego okna wyśle `textFocus`, MediaStation shall otworzyć klawiaturę dla tego okna.
- E02-REQ-07: WHEN okno bieżące się zmieni przy otwartej klawiaturze, MediaStation shall zamknąć klawiaturę.
- E02-REQ-06: BrowserHost shall stosować do nowego okna te same reguły wiadomości i metod CDP co do okna głównego.
- E02-REQ-08: WHILE kafelek jest w tle, MediaStation shall mieć wszystkie jego okna zminimalizowane i wyciszone.
- E02-REQ-13: WHEN MediaStation zamyka kafelek, BrowserHost shall zamknąć wszystkie jego okna i zakończyć proces Edge.
- E02-REQ-09: WHEN MediaStation adoptuje kafelek, BrowserHost shall wziąć za główny cel, którego historia zaczyna się od `about:blank`.
- E02-REQ-09: IF żaden albo więcej niż jeden cel ma taką historię, THEN BrowserHost shall wziąć ostatni pasujący na liście.
- E02-REQ-09: BrowserHost shall nie brać celu `devtools://` ani `edge://` za okno kafelka `website`.
- E02-REQ-09: WHEN adopcja znajdzie inne cele `page`, BrowserHost shall przyjąć je jako nowe okna.
- E02-REQ-10: MediaStation shall nie zapisywać w logu adresu ani tytułu nowego okna.
- INV-5: WHILE działa kafelek typu `web`, BrowserHost shall wysyłać te same komendy CDP i te same Eventy co przed zmianą.
- INV-8, OKR-1: WHEN użytkownik otworzy stronę z oknem logowania, zaloguje się i naciśnie Home, MediaStation shall pokazać ekran główny bez dotykania klawiatury i myszy komputera (punkt żywy, niżej).

## Implementation Notes

Etap dev na ALDER (płyta `B760 Pro RS/D4`, Windows 11 Home).

- **DW-601, czerwony test.** Po szwach, z dawną regułą w `AttachAdoptedCdpAsync` (pierwsza strona z listy), test `BrowserHostTests.The_adoption_takes_the_main_page_and_not_a_new_window_or_an_edge_dialog` był czerwony: `Assert.Equal() Failure: Strings differ; Expected: "MAIN"; Actual: "NEW"` (log `2.8-dev-red.log`). Z nową regułą jest zielony.
- **Nowy plik hosta:** `BrowserHost.Windows.cs`. Projekt testów dołącza pliki hosta po jednym, więc `MediaStation.Core.Tests.csproj` dostał jeszcze ten plik.
- (auto) Okno w stanie `maximized` dostaje najpierw `normal`, a potem `fullscreen`, bo przeglądarka odmawia pełnego ekranu dla okna zmaksymalizowanego.
- (auto) Cele o tym samym `windowId` to karty jednego okna: uchwyt bierze tylko najstarszy z nich, a okno główne daje swój uchwyt wszystkim swoim kartom.
- (auto) Po adopcji z kilkoma oknami okno główne bierze najstarszy uchwyt, który zostaje po parach.
- (auto) Wstecz działa tylko na stronie, której kanał ma już skrypt kafelka (`Installed`). Strona w trakcie ponownego łączenia ma kanał bez skryptu, więc Wstecz idzie do strony pod nią.
- `AppWindowAttached` serializuje `otherHwnds: null` obok `elevated: null`, więc test `App_window_attached_event_envelope_serializes_exactly_and_round_trips` ma nowy tekst.
- L3: `harness.ts` ma opcję `keepOpenedPages` i metodę `attachOpened`. Drugi kanał to klient `Cdp` w trybie `fixture`, więc ma tę samą bramkę AD-19.
- **Poprawki po przeglądzie** (commit `ca9de028`): Orchestrator minimalizuje pozostałe okna przed bieżącym; obserwator czyta od razu po zamknięciu kanału strony bieżącej; nawigacja czyści zapamiętany fokus pola; `TryReuseAdopted` sprawdza `IsLive` pod `_gate`; `ListPagesAsync` ma jednego klienta HTTP; filtr okien jest w `WindowTreePicker.AllInTree`; doszły brakujące testy.
- **Ostrzeżenia kompilacji.** Plan oczekiwał 0 ostrzeżeń. `dotnet build` daje 19 ostrzeżeń sprzed tego ticketa (`NU1903`, `CS8602`, `CA1416`, `xUnit*`); `CdpMethodsTests.cs:44` pochodzi z commita `bb1904591` (2026-12-25). Ticket nie dodaje ostrzeżeń.

## Plan Change Log

## Review Triage Log

### 2026-12-27 — Review pass
- verdicts: 45 findings — high 0, medium 7, low 27, false 9, maybe-false 2
- findings:
  - `[low]` `[patch]` (blind) Nowe okno, które wczytało dokument przed rejestracją skryptu, nie otwiera klawiatury samo; AD-31 tego nie mówi — zachowanie wyklucza Intent (przycisk Klawiatura, jak przy adopcji); dopisane zdanie w AD-31 „Budowa”
  - `[medium]` `[patch]` (blind) Gdy strona sama zamknie nowe okno po Home i powrocie, okno główne jest zminimalizowane, więc shell może wejść na pierwszy plan i ustalić się (300 ms) przed odczytem obserwatora (do 500 ms) – kafelek zejdzie na ekran główny — z kodu: `Orchestrator.Foreground.cs` i obserwator; zachowania Windows przy zminimalizowanym oknie głównym nie zmierzono. Zamknięcie kanału strony bieżącej budzi obserwatora (najwyżej raz na 500 ms); test `A_closed_channel_of_the_current_window_reads_at_once`
  - `[low]` `[reject]` (blind) Okno otwarte przez kafelek w tle dostaje pełny ekran przed minimalizacją — Edge blokuje okna bez gestu użytkownika, a kafelek w tle gestu nie dostaje; naprawa wymaga nowego stanu w hoście
  - `[low]` `[reject]` (blind) Obserwator działa dalej po `CdpLost` — po `CdpLost` użytkownik zamyka kafelek; obserwator kończy się ze stopem; naprawa to nowa reguła życia sesji
  - `[false]` `[reject]` (blind) Wstecz działa na stronie pod spodem, gdy nowe okno nie ma kanału — matrix intent-contract wymaga: Wstecz idzie do ostatniego okna z kanałem
  - `[false]` `[reject]` (blind) Przy kartach najnowsza strona może nie być widoczną kartą — Intent: okno bieżące to najnowsza otwarta strona
  - `[maybe-false]` `[defer]` (blind) Błędna para strona–uchwyt nie jest nigdy poprawiana (okno `edge://` albo DevTools, kolejność Z po restarcie) — nie zmierzono, czy takie okna powstają; DW-NEW-2.8-1
  - `[false]` `[reject]` (blind) Przy kilku stronach `about:blank` adopcja bierze ostatnią na liście, nie ostatnią pustą — matrix: „dwa znaczniki → ostatni na liście”
  - `[false]` `[reject]` (blind) Historia 50 wpisów gubi `about:blank` strony głównej — wtedy host bierze ostatni na liście, a strona główna jest najstarsza, więc ostatnia
  - `[low]` `[reject]` (blind) Przy jednej stronie połączenie czyta listę drugi raz i okno otwarte pomiędzy może ją przejąć — okno czasowe kilku ms przy adopcji; naprawa wymaga połączenia po adresie celu zamiast `_connect` (plan)
  - `[low]` `[reject]` (blind) Ponowienia co 500 ms; ścieżka ogólna pisze `browserWatchFailed` przy każdej próbie — ponowienia to wymóg intentu; ścieżka ogólna wymaga błędu, którego nie znamy
  - `[low]` `[reject]` (blind) Jeden nieoczekiwany wyjątek kończy obserwację; `ReadWindows` połyka błędy — błędy odczytu nic nie zmieniają z założenia; wyjątek spoza oczekiwanych to błąd programu i ma wpis w logu
  - `[low]` `[patch]` (blind) Nowy `HttpClient` i nowe połączenie dwa razy na sekundę — jeden statyczny klient dla `ListPagesAsync`
  - `[low]` `[reject]` (blind) Dialog `beforeunload` jest ukryty przez 2 s — rzadkie; notatka projektowa planu; po 2 s okno jest znowu bieżące
  - `[medium]` `[patch]` (blind) Brak testu hosta dla adopcji z kilkoma oknami — testy `An_adopted_website_with_two_windows_connects_the_new_one_and_makes_it_current` i `An_adopted_website_without_cdp_still_names_every_window`
  - `[low]` `[reject]` (blind) Asercje „nic nie przyszło” stoją na prawdziwym czekaniu — wzorzec repo; naprawa to nowa infrastruktura testów
  - `[low]` `[patch]` (blind) AD-31 ma dalej [ZAŁOŻENIE], a opis Wstecz pomija uchwyt i skrypt — sonda UM760 2026-12-26 potwierdziła `setWindowBounds`; AD-31 poprawione
  - `[medium]` `[patch]` (edge) Home przy dwóch oknach: druga minimalizacja kasuje `_handoffFrom` przed `ShowShell` — potwierdzone w `WindowCommandExecutor.Execute`; Orchestrator minimalizuje pozostałe okna najpierw, a bieżące na końcu; testy kolejności i `Show_shell_after_the_minimizes_of_two_windows_waits_for_the_one_on_top_that_went_last`
  - `[low]` `[patch]` (edge) `textFocus` strony, która potem nawiguje, otwiera klawiaturę po przełączeniu — `page.TextFocus` czyszczony przy nawigacji głównej ramki; test `A_field_of_an_earlier_document_is_forgotten`
  - `[low]` `[reject]` (edge) Fokus pola strony głównej w < 500 ms po zamknięciu okna ginie — naprawa dodaje stan; użytkownik ma przycisk Klawiatura
  - `[low]` `[reject]` (edge) Odczyt listy drugi raz przy jednej stronie — jak wyżej (blind B8c)
  - `[low]` `[reject]` (edge) Adopcja łączy wybraną stronę jedną próbą — nieudana próba daje `CdpLost` jak dotąd (ticket 2.3); ponowienia to zmiana reguły adopcji
  - `[low]` `[patch]` (edge) `TryReuseAdopted` wysyła fakt bez ponownego sprawdzenia, że sesja żyje — sprawdzenie `IsLive` w tej samej sekcji `_gate`
  - `[medium]` `[patch]` (edge) Brak testu dwóch minimalizacji i `ShowShell` — test executora jak przy E1
  - `[medium]` `[patch]` (verification-gap) Obserwator na adoptowanym kafelku bez testu — test adopcji z dwoma oknami (skrypt bez bindingu, pełny ekran, `Adopted`, binding po nawigacji)
  - `[low]` `[patch]` (verification-gap) Pierwszy fakt po adopcji przy błędzie CDP z kilkoma oknami bez testu — test `An_adopted_website_without_cdp_still_names_every_window`
  - `[low]` `[patch]` (verification-gap) `TryReuseAdopted` z bieżącym nowym oknem bez testu — start w teście adopcji z dwoma oknami
  - `[low]` `[patch]` (verification-gap) Brak asercji połączenia w trybie `website` i adopcji obok dialogu `edge://` — `ConnectedWebsite` w teście uruchomienia; test `The_adoption_of_one_page_beside_an_edge_dialog_connects_to_the_page`
  - `[low]` `[patch]` (verification-gap) Prawdziwy `CdpConnector` z `edge://` na początku listy bez testu — test loopback `The_real_connector_of_a_website_skips_an_edge_dialog_and_lists_the_page`
  - `[low]` `[patch]` (verification-gap) `ListPagesAsync` bez testu — ten sam test i `The_page_list_of_an_unused_loopback_port_is_a_failed_read`
  - `[low]` `[patch]` (verification-gap) Filtr `WindowLister` bez testu — filtr przeniesiony do `WindowTreePicker.AllInTree` z testem
  - `[low]` `[patch]` (verification-gap) Drugie Home z shella przy dwóch oknach bez testu — test `A_second_Home_from_the_shell_minimizes_each_window_again`
  - `[low]` `[patch]` (verification-gap) Wybudzenie przy dwóch oknach bez testu — test `A_resume_with_two_windows_mutes_once_and_minimizes_each`
  - `[low]` `[patch]` (verification-gap) Karta w nowym oknie bez testu — test `A_tab_of_a_new_window_shares_its_handle_and_takes_Back`
  - `[low]` `[patch]` (verification-gap) Nieudane `Page.close` bez testu — test `A_window_that_refuses_to_close_gets_Page_close_again_with_the_next_Back`
  - `[false]` `[reject]` (intent-alignment) Kilka `about:blank` → ostatni na liście — jak blind B8a: matrix tego wymaga
  - `[false]` `[reject]` (intent-alignment) Wstecz omija okno bez kanału — jak blind B5: matrix tego wymaga
  - `[maybe-false]` `[defer]` (intent-alignment) Para strona–uchwyt jest regułą, nie pomiarem — DW-NEW-2.8-1
  - `[false]` `[reject]` (intent-alignment) Dodatkowe zachowanie: `ShowShell` w tle i `ActivateWindow` na pierwszym planie — wymagane i opisane w `OnWebsiteWindows`
  - `[medium]` `[patch]` (intent-alignment) Brak dowodu obserwatora po adopcji — test adopcji z dwoma oknami (V1)
  - `[medium]` `[patch]` (intent-alignment) Brak dowodu po stronie WindowManager — test executora dwóch minimalizacji (E7)
  - `[low]` `[patch]` (intent-alignment) Prawdziwe adaptery nie są ćwiczone — testy loopback i `AllInTree` (V5–V7)
  - `[low]` `[reject]` (intent-alignment) L3 nie uruchamia hosta C# ani okna, które ładuje stronę wprost — AD-19 stawia granicę L3; zachowanie klawiatury jak w blind B1
  - `[false]` `[reject]` (intent-alignment) „W ciągu 2 s” mierzone na sztucznym zegarze — test liczy czas okresów obserwatora, a prawdziwy czas CDP należy do akceptacji UM760
  - `[false]` `[reject]` (intent-alignment) Brak dowodu na żywo, a AD-31 ma [zbudowane] — `live_run` = false: live checks off; [zbudowane] znaczy kod i testy

## Design Notes

Plan powstał na ALDER (płyta `B760 Pro RS/D4`), na commicie `8c45eb0cebf5b192ce6715b28ccc093b9bc3a93f`. Wszystkie decyzje niżej są `(auto)`, 2026-12-26.

1. **Obserwator.** Działa tylko dla sesji `website`, od `MarkReady` do `StopToken`. Co 500 ms czyta listę celów i okna drzewa. Dwa odczyty mieszczą się w 2 s. Każda komenda CDP nowego okna ma termin 2 s i nie zatrzymuje obserwacji innych okien. Główny kanał zostaje w `Session` z obecnym reconnectem. Nowe okna mają osobny, mały zbiór w sesji. Tożsamość okna to adres WebSocket celu. Okno znika, gdy nie ma go na liście z udanego odczytu. Zerwany kanał celu, który jest na liście, host podpina ponownie.
2. **Przyjęcie okna.** Kolejność: `_reconnect(adres celu)`, `InstallWebsiteAsync`, `Browser.getWindowForTarget`, porównanie z `windowId` okna głównego (czytanym raz, głównym kanałem). Ten sam `windowId` to karta i uchwyt okna głównego. Inny `windowId` w stanie innym niż `fullscreen` i `minimized` dostaje `setWindowBounds`. Okno `minimized` czeka na powrót kafelka. Nieudany pełny ekran nie blokuje roli okna bieżącego. Okna z pierwszego odczytu po adopcji czekają z bindingiem na nowy dokument (`AwaitsDocument`), jak okno główne.
3. **Para celu z uchwytem.** CDP nie zna `hwnd`. Nowe cele bez uchwytu biorą go od najnowszego: ten, który pojawił się ostatnio i nie ma pary, a przy remisie najwyższy w Z-order. Po adopcji okno główne dostaje uchwyt, który zostaje. Okno bez uchwytu nie jest jeszcze bieżące. Uchwyt, który zniknął, traci parę.
4. **Raport.** Jedna funkcja pod `_gate` hosta sprawdza, że sesja jest zarejestrowana i nie jest zatrzymywana. Przy zmianie okna bieżącego wysyła `PageTextFocusReported(false)`, potem `AppWindowAttached` z tym samym `rootPid` i `adopted`. `false` zamyka klawiaturę także przy karcie, gdzie `Hwnd` się nie zmienia. Gdy nowe okno zgłosiło już `textFocus{true}`, host oddaje ten fakt po zmianie. Nie robi tego dla okna, które wraca jako bieżące. Zmiana samego zbioru pozostałych okien daje tylko `AppWindowAttached`. `OtherHwnds` pochodzi z okien drzewa z dwóch zgodnych odczytów, więc Home chowa też okno bez CDP. Wyjątek: pierwszy fakt adopcji ma `OtherHwnds` od razu, z jednego odczytu okien, bo bez CDP obserwator nie rusza.
5. **Cel główny przy adopcji.** Host czyta listę co 250 ms, aż ma pasujący cel albo minie `cdpConnectTimeout`. Przy jednym celu woła `_connect`, jak dziś. Przy kilku otwiera krótkie kanały, czyta `Page.getNavigationHistory` (termin 2 s na cel), zamyka je i łączy wybrany cel przez `_reconnect`. Znacznik to pierwszy wpis równy `about:blank`. Start kafelka `website` też pomija `edge://`.
6. **Wstecz.** Cel to okno bieżące z żywym kanałem. Po `Page.close` okno przez 2 s nie jest bieżące, więc następne Wstecz trafia do poprzedniego. Strona z pytaniem `beforeunload` może zostać otwarta; wtedy okno wraca do roli bieżącego. Na pierwszej stronie okna głównego odpowiedź to `handled: false`, jak dziś.
7. **Zamknięcie.** Przy więcej niż jednym oknie host wysyła `WM_CLOSE` do każdego uchwytu z drzewa. Przy jednym zostaje `CloseMainWindow`. Potem jest obecne czekanie 3 s i zabicie drzewa, więc proces kończy się zawsze.
8. **Dlaczego `ActivateWindow`.** AD-15 mówi, że MediaStation nie wynosi nowego okna. Po Home i powrocie okno główne jest jednak zminimalizowane. Gdy użytkownik zamknie nowe okno, Edge sam go nie przywróci. Dlatego `website` ma wyjątek, a Moonlight zostaje bez zmian.
9. **Log.** `info pageWindowOpened` i `info pageWindowClosed` mają `appId` i `hwnd`. `warn pageWindowFailed` ma `appId` i `reason` z zamkniętej listy (`notConnected`, `setupFailed`, `boundsFailed`).

**Odrzucone:** `Target.setDiscoverTargets` (metoda spoza listy AD-31); jeden wspólny kanał przeglądarki (inny model sesji niż AD-1); minimalizacja przez `setWindowBounds` (okna w tle chowa WindowManager, AD-15); druga sesja hosta dla nowego okna (daje fałszywe `ProcessExited` i `CdpLost`).

**Ryzyka:**
- `risk` jest `high`, a nie `medium`: zmiana dotyka sesji, adopcji i stopu wspólnych z Netflixem oraz kontraktu `AppWindowAttached`.
- Para celu z uchwytem jest regułą, a nie pomiarem. Błąd jest możliwy przy kilku oknach naraz po adopcji. Home, wyciszenie i zamknięcie działają wtedy dalej, bo używają wszystkich uchwytów.
- Okno otwarte w tle może na chwilę wziąć foreground, zanim host je zgłosi. Sprawdza to tylko akceptacja na UM760.
- Gdy zniknie cel główny, a nowe okno zostanie, obowiązuje obecna reguła `CdpLost`.

## Verification

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: 0 błędów i 0 ostrzeżeń.
- `dotnet test --filter "Category!=Desktop"` -- expected: wszystkie zielone; całe wyjście w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\2.8-dev-test-<k>.log`.
- w `web/`, po kolei: `npm ci`, `npm run contracts`, `npm run build:shell`, `npm run typecheck`, `npm test`, `npm run test:edge` -- expected: kod 0.
- `git diff --stat 8c45eb0cebf5b192ce6715b28ccc093b9bc3a93f -- web/page/drivers web/page/runtime web/page/website tests/MediaStation.Core.Tests/WebsiteRegressionTests.cs` -- expected: puste wyjście.
- `NO_COLOR=1`, potem `tools/run-gates.ps1 -Ref 2.8` w tle, z limitem co najmniej 60 min -- expected: `GATE PASS`.

**Wyniki** (ALDER, płyta `B760 Pro RS/D4`, Windows 11 Home). Logi są w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`.

| Polecenie | Commit | Kod | Czas | Wynik i log |
| --- | --- | --- | --- | --- |
| `dotnet build MediaStation.slnx` | `2fce7584` | 0 | 12 s | 0 błędów; `2.8-dev-build.log` |
| `dotnet test --filter "Category!=Desktop"` | `2fce7584` | 0 | 137 s | `2.8-dev-test-1.log`, bez czerwonych |
| `npm ci`, `npm run contracts`, `npm run build:shell`, `npm run typecheck` (w `web/`) | `2fce7584` | 0 | 3, 4, 4, 4 s | |
| `npm test` | `2fce7584` | 0 | 18 s | `2.8-dev-test-2.log`, bez czerwonych |
| `npm run test:edge` | `2fce7584` | 0 | 354 s | `2.8-dev-test-3.log`, bez czerwonych |
| `dotnet test` na testach dotkniętych poprawkami, `-p:SkipWebBuild=true` | drzewo przed `ca9de028` | 0 | – | 2386 z 2386; `2.8-dev-patch-1.log` |
| `dotnet build MediaStation.slnx` | `ca9de028` | 0 | 18 s | 19 ostrzeżeń sprzed ticketa, 0 błędów; `2.8-dev-build-2.log` |
| `dotnet test --filter "Category!=Desktop"` | `ca9de028` | 0 | 140 s | 7758 z 7758; `2.8-dev-test-4.log` |
| `npm ci`, `npm run contracts`, `npm run build:shell`, `npm run typecheck` | `ca9de028` | 0 | 3, 4, 4, 4 s | |
| `npm test` | `ca9de028` | 0 | 18 s | 2761 z 2761; `2.8-dev-test-5.log` |
| `npm run test:edge` | `ca9de028` | 0 | 346 s | 174 z 174; `2.8-dev-test-6.log` |
| `git diff --stat 8c45eb0c HEAD -- web/page/drivers web/page/runtime web/page/website tests/MediaStation.Core.Tests/WebsiteRegressionTests.cs` | `ca9de028` | 0 | – | puste |
| `NO_COLOR=1 pwsh -File tools/run-gates.ps1 -Ref 2.8` | `ca9de028` | 0 | 2364 s | ostatni wiersz `GATE PASS`; `2.8-dev-gate-1.log` |

Kroki bramki (wszystkie `PASS`, czas w sekundach): `dotnet-test` 136,5; `dotnet-list-desktop` 1,5; `npm-ci` 2,7; `npm-contracts` 3,8; `npm-build-shell` 4,1; `npm-typecheck` 3,6; `npm-test` 17,5; `npm-test-edge` 344,2; `selftests` 1130,3; `check-checks-module` 174,6 i 132,6; `check-run-entries` 26,3 i 23,8; `check-dpad-verdict` 18,1 i 15,4; `check-watch-keys-prompt` 114,5 i 111,6; `check-dpad-title-steps` 5,8 i 5,8; `check-dpad-login-step` 6,9 i 6,9; `check-log-append` 5,3 i 3,2; `coverage-map` 6,3.

Jedyny zamierzony czerwony przebieg to test DW-601 przed regułą (`2.8-dev-red.log`, Implementation Notes). Audyt macierzy: każdy wiersz I/O & Edge-Case Matrix ma test, który przeszedł w przebiegu na `ca9de028`.

**Live (not-applicable: live checks off)**
- UM760: strona z oknem logowania otwiera je na całym ekranie, a pole otwiera klawiaturę. Wstecz zamyka okno i wraca do strony. `not-applicable`, powód `live checks off`.
- UM760: Home przy otwartym oknie logowania chowa i wycisza oba okna, a OK na kafelku wraca do okna logowania. `not-applicable`, powód `live checks off`.
- UM760: Zamknij z dwoma oknami kończy proces Edge tego profilu. `not-applicable`, powód `live checks off`.
- UM760: restart MediaStation z dwoma oknami; Wstecz działa na oknie logowania, a po jego zamknięciu na stronie. `not-applicable`, powód `live checks off`.
- UM760: `log\` po tych krokach nie ma adresu ani tytułu strony. `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built

Etap dev, 2026-12-27, na ALDER. Kafelek `website` obsługuje teraz okna, które otwiera jego strona: pełny ekran, rola okna bieżącego, Wstecz, klawiatura, Home, adopcja i zamknięcie. DW-601 jest zamknięte. Commity: `2fce7584` (budowa), `ca9de028` (poprawki po przeglądzie) i commit końcowy tego planu.

**Zmienione pliki**
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Windows.cs` (nowy) i pozostałe pliki `BrowserHost*`: obserwator okien, para celu z uchwytem, Wstecz, stop, adopcja.
- `CdpSession.cs`, `CdpTargets.cs`, `CdpMethods.cs`, `BrowserProcess.cs`, `CompositionRoot.cs`: lista stron, trzy metody CDP, lista okien.
- `src/MediaStation.Core`: `AppWindowAttached.OtherHwnds` i minimalizacja wszystkich okien w Orchestratorze.
- `tests/`, `web/page/edge/`, `web/contracts/host-literals.test.ts`: testy hosta, Orchestratora, executora, pickera i L3.
- AD-31 w architekturze i `deferred-work.md` (DW-601 `done`, nowy DW-NEW-2.8-1).

**Przegląd** (thorough, 45 pozycji, szczegóły w Review Triage Log)
- Poprawione (`patch`): 23 pozycje. Trzy zmiany zachowania: kolejność minimalizacji (druga minimalizacja kasowała oczekiwanie `ShowShell`), natychmiastowy odczyt po zamknięciu okna bieżącego, czyszczenie fokusu przy nawigacji. Reszta to testy, drobne poprawki i AD-31.
- Odłożone (`defer`): 2 pozycje w jednym wpisie DW-NEW-2.8-1 (błędna para strona–uchwyt, medium, niesprawdzone, `backlog`).
- Odrzucone (`reject`):
- [low] (blind) Okno otwarte przez kafelek w tle dostaje pełny ekran przed minimalizacją — Edge blokuje okna bez gestu użytkownika, a kafelek w tle gestu nie dostaje; naprawa wymaga nowego stanu w hoście
- [low] (blind) Obserwator działa dalej po `CdpLost` — po `CdpLost` użytkownik zamyka kafelek; obserwator kończy się ze stopem; naprawa to nowa reguła życia sesji
- [false] (blind) Wstecz działa na stronie pod spodem, gdy nowe okno nie ma kanału — matrix intent-contract wymaga: Wstecz idzie do ostatniego okna z kanałem
- [false] (blind) Przy kartach najnowsza strona może nie być widoczną kartą — Intent: okno bieżące to najnowsza otwarta strona
- [false] (blind) Przy kilku stronach `about:blank` adopcja bierze ostatnią na liście, nie ostatnią pustą — matrix: „dwa znaczniki → ostatni na liście”
- [false] (blind) Historia 50 wpisów gubi `about:blank` strony głównej — wtedy host bierze ostatni na liście, a strona główna jest najstarsza, więc ostatnia
- [low] (blind) Przy jednej stronie połączenie czyta listę drugi raz i okno otwarte pomiędzy może ją przejąć — okno czasowe kilku ms przy adopcji; naprawa wymaga połączenia po adresie celu zamiast `_connect` (plan)
- [low] (blind) Ponowienia co 500 ms; ścieżka ogólna pisze `browserWatchFailed` przy każdej próbie — ponowienia to wymóg intentu; ścieżka ogólna wymaga błędu, którego nie znamy
- [low] (blind) Jeden nieoczekiwany wyjątek kończy obserwację; `ReadWindows` połyka błędy — błędy odczytu nic nie zmieniają z założenia; wyjątek spoza oczekiwanych to błąd programu i ma wpis w logu
- [low] (blind) Dialog `beforeunload` jest ukryty przez 2 s — rzadkie; notatka projektowa planu; po 2 s okno jest znowu bieżące
- [low] (blind) Asercje „nic nie przyszło” stoją na prawdziwym czekaniu — wzorzec repo; naprawa to nowa infrastruktura testów
- [low] (edge) Fokus pola strony głównej w < 500 ms po zamknięciu okna ginie — naprawa dodaje stan; użytkownik ma przycisk Klawiatura
- [low] (edge) Odczyt listy drugi raz przy jednej stronie — jak wyżej (blind B8c)
- [low] (edge) Adopcja łączy wybraną stronę jedną próbą — nieudana próba daje `CdpLost` jak dotąd (ticket 2.3); ponowienia to zmiana reguły adopcji
- [false] (intent-alignment) Kilka `about:blank` → ostatni na liście — jak blind B8a: matrix tego wymaga
- [false] (intent-alignment) Wstecz omija okno bez kanału — jak blind B5: matrix tego wymaga
- [false] (intent-alignment) Dodatkowe zachowanie: `ShowShell` w tle i `ActivateWindow` na pierwszym planie — wymagane i opisane w `OnWebsiteWindows`
- [low] (intent-alignment) L3 nie uruchamia hosta C# ani okna, które ładuje stronę wprost — AD-19 stawia granicę L3; zachowanie klawiatury jak w blind B1
- [false] (intent-alignment) „W ciągu 2 s” mierzone na sztucznym zegarze — test liczy czas okresów obserwatora, a prawdziwy czas CDP należy do akceptacji UM760
- [false] (intent-alignment) Brak dowodu na żywo, a AD-31 ma [zbudowane] — `live_run` = false: live checks off; [zbudowane] znaczy kod i testy

**Zalecenie drugiego przeglądu:** tak (`followup_review_recommended: true`), bo poprawionych pozycji `medium` jest 7. Zachowania bez testu: Windows przy zamknięciu okna, gdy okno główne jest zminimalizowane, oraz para strona–uchwyt przy kilku oknach na prawdziwym Edge.

**Weryfikacja:** patrz `## Verification`. Ostatnia bramka: `GATE PASS` na `ca9de028`. Punkty żywe są `not-applicable` (`live checks off`).

**Ryzyka, które zostają**
- Para celu z uchwytem jest regułą, a nie pomiarem (DW-NEW-2.8-1).
- Okno otwarte w tle może na chwilę wziąć pierwszy plan.
- Natychmiastowy odczyt po zamknięciu okna zawęża wyścig ze `foregroundSettleMs`, ale go nie dowodzi na żywo.
- Akceptacja epiki na UM760 musi przejść punkty żywe z `## Verification`.

## Independent review

Drugi, niezależny przegląd skillem `bmad-review`, 2026-12-27 (auto), na ALDER (płyta `B760 Pro RS/D4`, Windows 11 Home). Zakres: diff `8c45eb0c..a5a73f7a` bez tego planu. Soczewki: `adversarial` (A), `edge-case-hunter` (E, z planem jako `claims`) i `verification-gap` (V). Soczewki `structure` i `prose` dotyczą tylko dokumentów, więc nie biegły. Wynik: 30 pozycji, 19 `patch`, 4 `defer`, 7 `reject`. Poprawki są w commicie `01bc2552`.

**Patch**
- A1, E3, V2 `[medium]` Po zamknięciu kanału strony bieżącej był tylko jeden odczyt od razu. Gdy strona była jeszcze na liście, następny odczyt szedł po 500 ms, a pierwszy plan ustala się po 300 ms. Teraz idą do czterech dalszych odczytów co 100 ms, a do ich końca host nie łączy tej strony od nowa. Test `A_page_that_leaves_the_list_after_its_channel_closed_is_seen_before_the_foreground_settles`.
- E4 `[low]` Drugie zamknięcie okna w ciągu 500 ms nie budziło obserwatora. Limit jest teraz osobny dla każdej strony (bez osobnego testu dwóch zamknięć).
- V3 `[low]` Brak testu limitu wczesnych odczytów: `A_page_whose_channel_closes_again_gives_no_early_read_within_the_poll_interval`.
- A2, E1, V1 `[medium]` Nowe okno kafelka w tle mogło wziąć pierwszy plan. Ocena foreground (300 ms) wypadała przed faktem hosta (dwa odczyty co 500 ms), więc kafelek wracał do `Foreground` z dźwiękiem i chował inną aplikację. Teraz nieznane okno kafelka `website` w `Background` nie jest przełączeniem z zewnątrz. Znane okno działa jak dotąd. Testy `A_window_that_takes_the_foreground_in_the_background_does_not_bring_the_tile_back` i `A_known_window_of_a_background_tile_on_top_brings_the_tile_back`.
- E5 `[medium]` Okno, które zamknęło się samo w trakcie Wstecz, dawało `navigateBackDropped`, a po 500 ms Home. Teraz odpowiedź to `handled: true`. Test `Back_on_a_window_that_closes_itself_stays_on_the_tile`.
- A6, E7 `[medium]` Adopcja z kilkoma stronami miała jedną próbę połączenia, a jej błąd dawał od razu `CdpLost`. Teraz host czyta listę i wybiera od nowa, aż do `cdpConnectTimeout`. Test `A_failed_connection_to_the_chosen_page_is_tried_again`.
- A7, E6 `[low]` Okno otwarte między odczytem jednej strony a połączeniem mogło zostać stroną główną. Host porównuje teraz adres połączenia z wybraną stroną. Test `A_window_that_opens_while_the_adoption_connects_is_not_the_main_page`.
- E12 `[low]` AD-15 mówiło, że pozostałe okna są minimalizowane po `Hwnd`. Kod i AD-31 robią odwrotnie. AD-15 poprawione.
- V4 `[low]` Test okna otwartego po adopcji: `A_window_that_opens_after_the_adoption_gets_the_binding_at_once`.
- V5 `[low]` Testy pustej i nieudanej listy przy adopcji: `The_adoption_reads_the_list_again_until_it_has_a_page` i `The_adoption_without_a_page_is_cdp_lost_at_the_connect_deadline`.
- V6 `[low]` Test strony, która odmawia albo nie odpowiada: `A_page_that_does_not_answer_does_not_stop_the_choice_of_the_main_page`.
- V7 `[low]` Test dwóch zgodnych odczytów: `A_window_counts_only_after_two_equal_reads`.
- V8 `[low]` Test karty i okna w jednym odczycie: `A_new_tab_in_its_set_up_does_not_take_the_handle_of_a_new_window`.

**Defer**
- A3 `[medium]` Po Home i restarcie MediaStation kolejność Z zminimalizowanych okien może być odwrotna, więc para strona–okno może być błędna. Dopisane do DW-NEW-2.8-1 z krokami dla UM760. Nie zmierzono.
- E2, E11 `[low]` Host daje pełny ekran nowemu oknu także wtedy, gdy kafelek jest w tle: DW-NEW-2.8-2.
- E10 `[low]` Gdy historia strony głównej nie zaczyna się od `about:blank`, a historia nowego okna tak, adopcja bierze nowe okno: DW-NEW-2.8-3. Odrzucenie „historia 50 wpisów” w Review Triage Log jest więc prawdziwe tylko wtedy, gdy nowe okno nie ma tego wpisu.

**Reject**
- A4 Wstecz działa na stronie głównej, gdy nowe okno nie ma jeszcze kanału. Powód: macierz każe wysłać Wstecz do ostatniego okna z kanałem.
- A5 Okno bieżące to najnowsza strona, a nie okno z przodu (np. `window.open` z nazwą starszego okna). Powód: tak definiuje je Intent. Zmiana wymaga decyzji o kontrakcie.
- A8, E9 Zamknięcie strony głównej przy otwartym nowym oknie daje `CdpLost`. Powód: plan świadomie zostawia tę regułę. Strona nie zamknie sama okna, którego nie otworzył skrypt.
- A9 Nieudane połączenie i pełny ekran są ponawiane co 500 ms bez przerwy rosnącej. Powód: macierz wymaga dalszych prób. Stan `normal` idzie tylko raz, bo okno nie jest już potem `maximized`.
- A10 Obserwator czyta listę, okna i procesy dwa razy na sekundę dla każdego kafelka. Powód: to okres z planu, a obserwator Moonlight działa tak samo. Nikt nie zmierzył problemu.
- E8 Fokus pola strony głównej ginie, gdy przyjdzie przed odczytem po zamknięciu okna. Powód: przerwa po poprawce A1 trwa zwykle do 100 ms, a klawiaturę otwiera też przycisk.

**Dowody poprawek.** Na dawnym `src` testy nowych zachowań są czerwone (`2.8-review-red.log`), a na nowym cały zestaw 1200 testów jest zielony (`2.8-review-green-1.log`). Czerwone na dawnym kodzie:
- `A_window_that_takes_the_foreground_in_the_background_does_not_bring_the_tile_back` (oba przypadki)
- `Back_on_a_window_that_closes_itself_stays_on_the_tile`
- `A_failed_connection_to_the_chosen_page_is_tried_again`
- `A_window_that_opens_while_the_adoption_connects_is_not_the_main_page`
- `A_page_that_leaves_the_list_after_its_channel_closed_is_seen_before_the_foreground_settles`
- `A_page_whose_channel_closes_again_gives_no_early_read_within_the_poll_interval` (dawny kod nie ma odczytów co 100 ms)
- `A_broken_channel_of_an_open_window_is_connected_again` (ten test zmienił się razem z odczytami co 100 ms)
- `ForeignDocument_ok_before_the_probe_fact_gets_the_window_and_key_back_home_and_close_in_it_are_info`: niestabilny test spoza ticketa, wyścig logu z faktem, DW-NEW-2.8-4

Pozostałe nowe testy (V4–V8 i znane okno w tle) przechodzą też na dawnym kodzie. Pilnują reguł, które już działały.

**Weryfikacja** na commicie `01bc2552`, ALDER, 2026-12-27. Logi są w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`.

| Polecenie | Kod | Wynik i log |
| --- | --- | --- |
| `dotnet build MediaStation.slnx` | 0 | 0 błędów, 19 ostrzeżeń (tyle samo co przed poprawkami); `2.8-review-build.log` |
| `powershell` 5.1: `tools/run-gates.ps1 -SelfTest` | 0 | `SELFTEST PASS (55 cases)`; `2.8-review-selftest-ps5.log` |
| `pwsh` 7: `tools/run-gates.ps1 -SelfTest` | 0 | `SELFTEST PASS (55 cases)`; `2.8-review-selftest-pwsh.log` |
| `NO_COLOR=1 pwsh -File tools/run-gates.ps1 -Ref 2.8`, jeden przebieg | 0 | `GATE PASS` po 2683 s razem z czekaniem na mutex; `DOTNET passed=7775 failed=0 skipped=0`; 24 kroki `PASS`; `2.8-review-gate-1.log` |
| `git diff --stat 8c45eb0c HEAD -- web/page/drivers web/page/runtime web/page/website tests/MediaStation.Core.Tests/WebsiteRegressionTests.cs` | 0 | puste |

- `verify` ticketa (testy hosta z fałszywym CDP) oraz kroki `web/` z sekcji Verification biegły w bramce (`dotnet-test`, `npm-*`). Nie powtórzono ich osobno.
- Każdy punkt żywy z sekcji Verification: `not-applicable`, powód `live checks off`.
- Commit po `01bc2552` zmienia tylko ten plan.
