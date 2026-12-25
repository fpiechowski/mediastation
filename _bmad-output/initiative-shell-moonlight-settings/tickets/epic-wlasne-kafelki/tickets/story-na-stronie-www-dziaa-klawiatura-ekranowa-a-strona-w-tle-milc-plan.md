---
title: 'Na stronie WWW działa klawiatura ekranowa, a strona w tle milczy i przetrwa restart'
type: feature
ticket: '3'
created: '2026-12-25'
status: built
baseline_revision: '70b3e9c55c779e609fb466173151e737f860da62'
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
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
warnings: []
deferred:
  - summary: >-
      DW-NEW-2.3-1: pole tekstowe w shadow DOM strony WWW nie otwiera klawiatury samo.
    evidence: |-
      watchTextFocus słucha focusin na window, a zdarzenie z shadow root ma tam cel = host shadow, który nie jest polem.
      Przycisk „Klawiatura” otwiera klawiaturę z celem foreground, więc tekst da się wpisać.
    location: >-
      web/page/runtime/text-focus.ts:88
    severity: medium
  - summary: >-
      DW-NEW-2.3-2: adopcja strony WWW bierze pierwszy cel z listy, także okno otwarte przez stronę albo okno Edge.
    evidence: |-
      Przy adopcji host łączy się z pierwszym celem typu page z /json/list. Przed stroną bywa edge://sync-confirmation-dialog/ (pomiar w Edge headless).
      Właściciel: ticket 2.8 (MED-202).
    location: >-
      src/MediaStation.App/Hosts/Browser/BrowserHost.Probe.cs (AttachAdoptedCdpAsync)
    severity: medium
---

<intent-contract>

## Intent

**Traces:** E02-REQ-07, E02-REQ-08, E02-REQ-09, INV-5, INV-8

**Problem:** Na kafelku strony WWW pole tekstowe nie otwiera klawiatury ekranowej, bo host nie ma w stronie żadnego skryptu. Po restarcie MediaStation host nie przejmuje działającego Edge ze stroną, więc kafelek daje „Nie odpowiada”.

**Approach:** Host wstrzykuje do strony mały skrypt w izolowanym świecie. Skrypt wysyła tylko `hello` i `textFocus`, a Orchestrator otwiera klawiaturę z celem `foreground` okna strony. Przy starcie BrowserHost adoptuje Edge z profilem strony, z portem z linii poleceń, bez przeładowania i nawigacji. Wyciszenie i minimalizacja już działają dla każdego typu, więc tło dostaje testy.

## Boundaries & Constraints

**Always:**
- INV-5, INV-8. Reguły AD-1, AD-7, AD-9, AD-10, AD-26, AD-27 i AD-31 z `master` obowiązują bez zmian.
- Komendy CDP, komunikaty, adopcja, klawiatura i pauza typu `web` zostają takie same. `WebsiteRegressionTests.cs` przechodzi bez zmian.
- Host rozpoznaje stronę po `session.Website`, a nie po braku skryptu.
- Od strony `website` host przyjmuje tylko `hello` i `textFocus`. Każdy inny komunikat, także z innym `v`, daje `pageMessageRejected { reason: notAllowed }`, bez Eventu i bez komendy CDP.
- Nowe wpisy logu dla strony mają `appId` i nazwy stanów. Nie mają adresu, tytułu, linii poleceń, treści `hello` ani tekstu wyjątku. To spełnia też AD-26 i AD-27.
- `Runtime.enable` nie idzie nigdy. Lista metod CDP dla `website` jest zamknięta.
- `hitl` zostaje `false`. Testy .NET idą tylko z filtrem `Category!=Desktop`.

**Never:**
- Pauza strony. MediaStation jej nie obiecuje.
- Pole `own`, usuwanie i zmiana zakładki (2.4); „Niedostępne” i `edgeMissing` (2.5); programy, `programName` i obrazki (2.6, 2.7); nowe okna, `Page.close`, `Browser.*Window*` (2.8); ostrzeżenie o administratorze (2.10).
- Automatyczna klawiatura dla pola w osadzonej części strony. Działa tam przycisk.
- `Page.navigate`, `Page.reload`, `Page.getFrameTree`, `Runtime.evaluate` albo `Browser.getVersion` przy adopcji strony.
- Nowe `RenewSession` dla strony po wybudzeniu.
- Zmiany w `web/page/drivers/`, `web/page/runtime/`, `apps.json` i manifeście Netflixa.
- Żywe checki, sondy, start aplikacji, Edge z oknem, konto Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E02-REQ-07 | Fokus pola | `textFocus{true}` strony w `Foreground`, tryb `app` | `ShowOsk` z celem `foreground(hwnd)`, routing `osk`, bez `SendPageOsk` | Bez `hwnd`: cel `none`, jak przy przycisku |
| E02-REQ-07 | Fokus przycisku strony | Fixture: pole, potem przycisk | Skrypt wysyła `true`, potem `false`; klawiatura się zamyka z `textFocusLost` | Brak |
| E02-REQ-07 | Pole po otwarciu bez celu | Klawiatura z celem `none`, potem `textFocus{true}` | `SetOskTarget` z celem `foreground(hwnd)`, bez nowego `showId` | Brak |
| E02-REQ-07 | Strona w tle | `textFocus` w `Background` | Fakt zapamiętany, bez komend; powrót nie otwiera klawiatury | Brak |
| E02-REQ-07 | Inny typ | `textFocus` dla `native` albo `moonlight` | Pominięty (`ignored`), jak dziś | Brak |
| E02-REQ-07 | Przycisk Klawiatura | Strona w `Foreground`, z faktem albo bez | `ShowOsk` z celem `foreground(hwnd)` | Brak |
| E02-REQ-07 | Pole w `iframe` | Fokus pola w ramce tego samego pochodzenia | Skrypt nic nie wysyła; przycisk otwiera klawiaturę | Brak |
| E02-REQ-07 | Izolacja | Skrypt strony woła `window.__msBridge` | Binding nie istnieje w świecie strony; host nic nie dostaje | Brak |
| E02-REQ-07 | Zakazany komunikat | `trustedKey`, `playback`, `action`, `screen`, zły JSON, `v: 2` | `notAllowed`, bez Eventu, bez `PageVersionRejected` | `warn` jak dziś |
| E02-REQ-07 | Nowy dokument | `Page.frameNavigated` głównej ramki; ramki potomnej | Jedno `Runtime.addBinding` z nazwą świata; nic | Błąd: `bindingRefreshFailed` z `appId`, bez tekstu błędu |
| E02-REQ-07 | Brak pliku skryptu | `page\website.js` nie istnieje przy starcie | `cdpUnavailable` z `pageAssetMissing`, jak dla `web` | Bez połączenia CDP |
| E02-REQ-08 | Home nad stroną | Strona w `Foreground`, Home | Wyciszenie, minimalizacja, Shell; bez `SendPagePause` i bez terminu pauzy | Brak |
| E02-REQ-08 | Chip | Strona w `Background` | Kafelek ma „Wyciszony” | Brak |
| E02-REQ-09 | Adopcja | Korzeń Edge z profilem, portem 9231 i oknem | `appAdopted`, sesja na porcie 9231, `cdpConnected { adopted: true }`; CDP tylko `Page.enable` i rejestracja skryptu | Brak |
| E02-REQ-09 | Po adopcji | `AppWindowAttached { Adopted: true }` | `Background`, wyciszenie, minimalizacja, Shell | Brak |
| E02-REQ-09 | OK na przejętym kafelku | `StartApp` po adopcji | To samo okno, bez nowego Edge i bez CDP | Brak |
| E02-REQ-09 | Adopcja bez CDP | Brak portu w linii, zły port, brak połączenia, błąd setupu, brak skryptu | `cdpUnavailable { adopted: true }` i jedno `CdpLost`; sesja zostaje, więc Zamknij i Restart działają | Bez tekstu wyjątku |
| E02-REQ-09 | Nic do przejęcia | Brak procesu; proces bez okna; sesja już jest | `notRunning`; `noWindow`; `sessionExists` | Brak |
| E02-REQ-09 | Wolny port | Start drugiej strony, gdy przejęta ma 9231 | Druga strona dostaje inny port | Brak |
| E02-REQ-09 | Przed pierwszą nawigacją | Przejęta strona, fokus pola; potem przycisk | Host nie dodaje bindingu i odrzuca każde `bindingCalled`; klawiatura dopiero po przycisku | Brak |
| E02-REQ-09 | Pierwsza nawigacja | `Page.frameNavigated` głównej ramki | Binding dodany; `hello` i `textFocus` nowego dokumentu działają | Brak |
| E02-REQ-09 | Zerwany kanał | Socket pada przed pierwszą nawigacją; po niej | Po reconnekcie dalej bez bindingu; z bindingiem. Bez przeładowania | Po terminie `CdpLost`, jak dziś |

</intent-contract>

## Code Map

**Strona (`web/`)**
- `web/page/runtime/text-focus.ts` -- `watchTextFocus(win, send, hold)`: użyj z `hold = false`. Nie zmieniaj. `pageHidden()` i `flush()` obsługują bfcache.
- `web/page/runtime/bridge.ts` -- `createBridge(win, bindingName)`: kolejka FIFO czeka na binding. Użyj, nie zmieniaj. `envelope.ts` daje kopertę `{v:1,type,id,payload}`.
- `web/page/runtime/main.ts` -- wzór wejścia z `declare const __msPageConfig`. `runtime/bundle.test.ts` i `bundle.dom.test.ts` -- wzór testu bundla.
- `web/scripts/build-page.mjs` -- jeden wpis esbuild i `--outfile`. Wywołują go też `tools/l3-mutation.test.mjs` i `tools/drift-probe-assess.mjs`, bez argumentów.
- `web/page/edge/harness.ts` -- `website: true` (linie 21, 53, 400, 667, 742, 838-845) nie dodaje dziś bindingu ani skryptu. `website.edge.test.ts` -- dwa testy; drugi oczekuje pustego `messages`.
- `web/contracts/host-literals.d.ts`, `host-literals.test.ts` -- typy i liczba metod `website`.

**Host (`src/MediaStation.App/Hosts/Browser/`)**
- `CdpMethods.cs` -- `Website` ma 5 metod. `BrowserHost.Cdp.cs:122` -- `InstallAsync`: `Runtime.addBinding`, `Page.enable`, `Page.addScriptToEvaluateOnNewDocument`.
- `BrowserHost.Website.cs` -- `PickWebsitePort` (liczy `CdpPort` innych sesji) i `ConnectWebsiteCdpAsync`.
- `BrowserHost.Launch.cs` -- `StartCoreAsync`, `LoadPageAssets(WebApp)`: plik czytany przy każdym użyciu, powody `pageAssetMissing` i `pageAssetInvalid`.
- `BrowserHost.PageMessages.cs:19-50` -- `OnCdpEvent` odrzuca każdy komunikat strony; `RefreshBindingAsync` loguje `ex.Message`; `OnBindingCalled` jest drogą typu `web`.
- `BrowserHost.Probe.cs:71` -- `ProbeCoreAsync` daje `notSupported` dla `website`; `AdoptCdpAsync` i `AdoptedCdpFailed` biorą `WebApp`; `TryReuseAdopted` działa już dla każdego typu.
- `BrowserHost.Reconnect.cs:309` i `BrowserHost.Renew.cs` -- `initScript is null` znaczy dziś „strona”. `ReportSessionReady` wysyła `PageSessionReady`.
- `BrowserHost.Session.cs` -- `Website`, `Adopted`, `CdpPort` (pod `_gate` hosta), `MarkReady`, `TryAttach`.
- `BrowserLaunch.cs` -- `HasDebuggingPort`, `DebuggingPortArgument`, `BuildInitScript`, `PageConfigParameter`.
- `src/MediaStation.Core/Contracts/PageMessages.cs:98` -- `PageProtocol.Parse`: `hello` wymaga `service` (niepusty tekst), `driverVersion` (tekst albo `null`) i `webdriver` (bool). Nie zmieniaj.

**Orchestrator (`src/MediaStation.Core/Orchestrator/`)**
- `Orchestrator.TextFocus.cs:29` -- `OnPageTextFocus` przyjmuje tylko `Web`, otwiera i zamyka tylko cel `Web`.
- `Orchestrator.Osk.cs:139,179` -- `OnKeyboardInApp` daje już `foreground(hwnd)` poza `web`; `GainOskField` daje zawsze cel `Web`; `PageOsk` jest `null` poza `web`.
- Bez zmian, tylko testy: `Orchestrator.Attach.cs:147` (adopcja daje `HideCommands`), `Orchestrator.Home.cs:240`, `Orchestrator.Leave.cs:159` (`PageSessionReady` czyści fakt i nie wysyła nic do strony), `Orchestrator.Startup.cs` (sonda każdej aplikacji po `SetAppRegistry`), `web/shell/src/tileView.ts`.

**Pakiet**
- `src/MediaStation.App/MediaStation.App.csproj:70,83,110-116` -- `page\runtime.js` w obu drogach builda i `<Error>`. Tak samo `tools/package.ps1:69`, `tools/check-release-package.ps1:15,76,350-372`, `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs:1068`, `tools/coverage-map.json:33` (lista przypadków self-testu).

**Testy .NET (`tests/MediaStation.Core.Tests/`)**
- Zmień: `BrowserHostTests.Website.cs` (`WebsiteStart`, `hello` na liście odrzuconych, reconnect i renew, `The_probe_of_a_website_does_not_look_for_its_browser`), `CdpMethodsTests.cs` (lista `website`; wiersze `Runtime.addBinding` i `Page.addScriptToEvaluateOnNewDocument` w teście odmowy), `SchemaExportTests.cs:76-116`.
- Wzory: `BrowserHostTests.Probe.cs` (`AddOrphan`, `BrowserLine`), `BrowserHostTests.TextFocus.cs` (`PushBinding`), `OrchestratorWebsiteTests.cs`.

## Tasks & Acceptance

**Execution:**

*Skrypt strony i dowód transportu (najpierw)*
- [x] `web/page/website/main.ts` (nowy), jego testy Vitest obok i `web/tsconfig.json` (test bundla na liście `exclude`, jak `runtime/bundle.test.ts`) -- działa tylko, gdy `window.top === window`; wysyła `hello { service: "website", driverVersion: null, webdriver }`, potem `textFocus`; `pagehide` woła `pageHidden()`, a `pageshow` z `persisted` wysyła `hello` i `flush()` -- jedyny kod MediaStation w obcej stronie. Test bundla: brak nowych globali i tylko dwa typy komunikatów.
- [x] `web/scripts/build-page.mjs` -- bez argumentów buduje `page/dist/runtime.js` i `page/dist/website.js`; `--outfile` dalej buduje tylko PageRuntime -- obecni wołający się nie zmieniają.
- [x] `src/MediaStation.App/Hosts/Browser/CdpMethods.cs`, `BrowserLaunch.cs`, `BrowserHost.cs` -- dodaj do `Website` metody `Page.addScriptToEvaluateOnNewDocument` i `Runtime.addBinding`; stałą nazwę świata `__msWebsite`; `WebsiteScriptFileName = "website.js"`; `BuildWebsiteScript(source, binding)` z tym samym opakowaniem co `BuildInitScript` i configiem `{ binding }`; `DebuggingPort(commandLine)`, które zwraca port z całego tokenu albo `null` -- jedno miejsce literałów hosta.
- [x] `tests/MediaStation.Core.Tests/SchemaExportTests.cs`, `web/contracts/host-literals.d.ts`, `host-literals.test.ts` -- `website.worldName` obok `methods` i `initialUrl` -- L3 używa nazwy hosta.
- [x] `web/page/edge/harness.ts`, `website.edge.test.ts` -- przebieg `website` rejestruje skrypt z `worldName` i binding z `executionContextName` tak jak host, także po nawigacji. Dodaj opcję rejestracji dopiero po załadowaniu strony. Przypadki: pole i przycisk, `iframe`, izolacja, druga strona, rejestracja po załadowaniu (nic przed nawigacją, `hello` i `textFocus` po niej), Wstecz -- to dowodzi `executionContextName` bez `Runtime.enable`, zanim powstanie reszta.

*Host*
- [x] `BrowserHost.Launch.cs`, `BrowserHost.Cdp.cs`, `BrowserHost.Website.cs` -- start czyta `page\website.js` i instaluje kolejno: binding, `Page.enable`, skrypt, `Browser.getVersion`, `Page.navigate`.
- [x] `BrowserHost.PageMessages.cs` -- własna droga strony: `hello` daje `pageHello` tylko z `appId` i `ReportSessionReady`; `textFocus` daje `pageTextFocus` i `PageTextFocusReported`; reszta `notAllowed`. `Page.frameNavigated` głównej ramki zdejmuje flagę z następnego zadania i dodaje binding -- droga `web` zostaje bez zmian.
- [x] `BrowserHost.Session.cs`, `BrowserHost.Probe.cs` -- adopcja strony tym samym skanem procesów: port z `DebuggingPort` zapisany pod `_gate`, połączenie, `Page.enable`, skrypt, `MarkReady`, `WatchCdp`. Sesja ma flagę „przed pierwszą nawigacją”, która przeżywa reconnect i blokuje binding oraz `bindingCalled` -- skrypt poprzedniego MediaStation może nadal żyć w stronie.
- [x] `BrowserHost.Reconnect.cs`, `BrowserHost.Renew.cs` -- rozpoznanie po `session.Website`; setup strony instaluje skrypt i, bez flagi, binding; bez pytania o dokument i bez przeładowania.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.Website.cs`, nowy `BrowserHostTests.WebsiteAdoption.cs`, `CdpMethodsTests.cs`, test `BrowserLaunch` -- każdy wiersz hosta z macierzy, pełna lista metod CDP adopcji i brak znacznika adresu w logu. Port: cudzysłowy, `92310` wobec `9231`, brak, `0`, tekst, dwa tokeny (wygrywa ostatni, jak w Chromium).

*Orchestrator i Shell*
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs`, `Orchestrator.Osk.cs` -- `Website` pamięta fakt tak jak `Web`. Jedna funkcja daje cel pola według typu i używają jej `OnPageTextFocus`, `GainOskField` i `OnKeyboardInApp`. `false` zamyka też cel `foreground` nad stroną. Popraw komentarze, które mówią „only web”.
- [x] `tests/MediaStation.Core.Tests/OrchestratorWebsiteTests.cs`, `web/shell/src/tileView.test.ts` -- wiersze Orchestratora z macierzy i chip „Wyciszony” dla `website`; E02-REQ-08 bez zmiany kodu produktu.

*Pakiet i architektura*
- [x] `src/MediaStation.App/MediaStation.App.csproj`, `tools/package.ps1`, `tools/check-release-package.ps1`, `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs`, `tools/coverage-map.json` -- `page\website.js` wszędzie tam, gdzie wymagany jest `page\runtime.js`, z przypadkiem self-testu i jego wpisem w mapie -- wydanie bez skryptu nie może powstać.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- oznacz `[zbudowane, ticket 2.3, <data> (auto)]` i popraw stary tekst: AD-1 (lista `website`), AD-6 i AD-13 (drugi plik), AD-7 i AD-8/AD-9 (`textFocus` z `website`, cel `foreground`), AD-10 (adopcja `website`), AD-31 (skrypt, OSK, tło, adopcja; dwie granice adopcji po 2.1 znikają, granica przekierowania zostaje).

**Acceptance Criteria:**
- E02-REQ-07: WHEN fokus staje na polu tekstowym głównej ramki strony, the system shall otworzyć klawiaturę ekranową z celem `foreground` okna strony.
- E02-REQ-07: WHEN użytkownik naciśnie „Klawiatura” nad stroną, the system shall otworzyć tę samą klawiaturę, także dla pola w osadzonej części strony.
- E02-REQ-07: The system shall uruchamiać skrypt strony w izolowanym świecie i wysyłać z niego tylko `hello` i `textFocus`.
- E02-REQ-08: WHILE strona jest w tle, the system shall trzymać ją wyciszoną i zminimalizowaną, pokazywać chip „Wyciszony” i nie wysyłać jej pauzy.
- E02-REQ-09: WHEN MediaStation startuje, a Edge z profilem strony działa, the system shall przejąć go z portem z linii poleceń, bez przeładowania i nawigacji.
- E02-REQ-09: WHILE przejęta strona nie przeszła do nowego dokumentu, the system shall otwierać klawiaturę tylko przyciskiem.
- INV-5, INV-8: The system shall zachować komendy CDP, klawiaturę, pauzę i adopcję typu `web` bez zmian.

## Implementation Notes

Dev na ALDER (`ALDER`, płyta `B760 Pro RS/D4`), 2026-12-25.

- **Transport potwierdzony (L3, Edge headless 159.0.4402.78):** `Runtime.addBinding` z `executionContextName` działa bez zwykłego bindingu i bez `Runtime.enable`. Jak w AD-1, binding nie przechodzi sam do nowego dokumentu; host dodaje go po `Page.frameNavigated`, a kolejka skryptu dostarcza wiadomość.
- **Powrót z bfcache:** wywołanie bindingu w `pageshow`, zanim host doda binding, ginie bez błędu. Skrypt czeka 500 ms (`RESTORE_DELAY_MS`), potem wysyła `hello` i powtarza fakt o polu.
- **L3:** strony headless nie dostają zdarzeń fokusu bez `Emulation.setFocusEmulationEnabled`, więc harness włącza je dla przebiegów `website`. `webdriver` w headless jest `true`.
- **Wiersz „Brak pliku skryptu”:** `jak dla web` czytany tak: start kafelka daje `browserStartFailed` `pageAssetMissing` bez Edge (jak brak `runtime.js`), a adopcja daje `cdpUnavailable` `pageAssetMissing` bez połączenia CDP. Testy sprawdzają oba.
- **Adopcja:** bez portu w linii poleceń powód to `noDebuggingPort`. Połączenie adopcji wydzielone do `AttachAdoptedCdpAsync`; zachowanie adopcji `web` bez zmian.
- **Chip „Wyciszony”:** `web/shell/src/tileView.test.ts` już sprawdzał `website` (ticket 2.1), więc plik bez zmian.
- **Poza planem:** `OrchestratorTextFocusTests.cs` dostał test `Moonlight_app_is_ignored` (wiersz „Inny typ”). `Files[website.js]` w harnessie `BrowserHostTests.Support.cs`.
- **Testy w trakcie pracy:** `2.3-dev-test-1.log` (.NET, 7161/0), `2.3-dev-test-2.log` (web: `npm ci`, `contracts`, `build:shell`, `typecheck`, `npm test` 2673/0, `test:edge` 157/0), `2.3-dev-test-3.log` (.NET, 7162/0), `2.3-dev-test-4.log` (Core, 6758/0, z testem Moonlight). Żaden przebieg nie miał czerwonego testu. Logi w `%TEMP%\mediastation-briefs\`.

## Plan Change Log

## Review Triage Log

### 2026-12-25 — Review pass
- verdicts: 31 findings — high 0, medium 4, low 22, false 5, maybe-false 0
- findings:
  - `[medium]` `[defer]` BH-1: pole w shadow DOM nie otwiera klawiatury — listener na `window` w `web/page/runtime/text-focus.ts:88` widzi hosta shadow zamiast pola; przycisk „Klawiatura” działa. Watcher jest sprzed zmiany, a plan każe go współdzielić bez zmian w `page/runtime`. DW-NEW-2.3-1.
  - `[low]` `[reject]` BH-2: stałe 500 ms po powrocie z bfcache — host dodaje binding od razu po `frameNavigated`; 500 ms to duży zapas, a utrata kończy się z następną nawigacją. Naprawa dodaje ponowienia.
  - `[low]` `[reject]` BH-3: strona może zalać hosta przez `focus`/`blur` — strona ma tę moc także bez skryptu w naszym świecie tylko dla własnych pól; adres dodaje użytkownik. Limit to nowy stan.
  - `[false]` `[reject]` BH-4: bez `hwnd` klawiatura ze wskazówką „nie ma pola” — wiersz macierzy „Fokus pola” każe: bez `hwnd` cel `none`, jak przy przycisku.
  - `[low]` `[reject]` BH-5: fokus z pola do pola w `iframe` zamyka klawiaturę — prawda (`focusout` z `relatedTarget` `null`); przy OSK fokus przenosi tylko kursor, a przycisk otwiera ją znowu. Naprawa dodaje warunek w watcherze.
  - `[low]` `[reject]` BH-6: dziury w bramce „pierwszy nowy dokument” — powrót z bfcache też jest `frameNavigated`, a skrypt starszej MediaStation ma ten sam protokół i te dwa typy; dokument bez skryptu nic nie wysyła. Żadnego złego skutku.
  - `[low]` `[patch]` BH-7: reconnect strony tylko na fałszywym transporcie — zmierzone w headless Edge: druga sesja CDP dostaje `textFocus` z istniejącego dokumentu, więc obawa o niemą stronę nie zachodzi. Dodany stały przypadek L3 „a new channel gets the facts of the open document”.
  - `[low]` `[patch]` BH-8: architektura dalej mówi „inny typ niż `web`” — poprawione oba zdania AD-7 (`textFocus` ignorowany, `pageTextFocusHandled.ignored`).
  - `[low]` `[patch]` BH-9: `docs/release.md` i `docs/driver-hotfix.md` bez `website.js` — dopisany plik w obu dokumentach.
  - `[low]` `[reject]` BH-10: test bundla pisze do `page/dist` — oba budowania dają te same pliki z tych samych źródeł, a kroki bramki idą po kolei. Naprawa dodaje opcję do `build-page.mjs`.
  - `[low]` `[reject]` BH-11: błędy strony bez diagnostyki w logu — intencja: nowe wpisy bez tekstu wyjątku, a `bindingRefreshFailed` ma tylko `appId`.
  - `[false]` `[reject]` BH-12: host nie sprawdza `service` w `hello` — strona nie ma bindingu (świat izolowany, przypadek L3 izolacji), więc `hello` wysyła tylko nasz skrypt.
  - `[low]` `[reject]` BH-13: brak testu `PageSessionReady` przy otwartej klawiaturze — `Orchestrator.Leave.cs:168` wysyła `SendPageOsk` tylko dla `AppType.Web`, a pauzę tylko dla `web`; strona nic nie dostaje.
  - `[false]` `[reject]` BH-14: plan i kod różnią się przy braku skryptu — wiersz mówi „jak dla `web`”: start kafelka jak `web` daje `browserStartFailed` `pageAssetMissing` bez Edge, a adopcja `cdpUnavailable` bez CDP; zapis w Implementation Notes, testy obu dróg.
  - `[low]` `[reject]` EC-1: binding później niż 500 ms po bfcache — jak BH-2.
  - `[medium]` `[defer]` EC-2: pole w shadow root — jak BH-1, DW-NEW-2.3-1.
  - `[low]` `[reject]` EC-3: syntetyczne `focusin`/`pageshow` strony — strona może otworzyć klawiaturę także zwykłym `focus()`; `pageshow` tylko powtarza `hello`. Filtr niczego nie zamyka.
  - `[low]` `[reject]` EC-4: adoptowana strona na `about:blank` zostaje pusta — poza zakresem: intencja zakazuje `Page.navigate` przy adopcji strony.
  - `[low]` `[patch]` VG-1: brak testu `browserProbeFailed` dla strony — dodany `A_probe_of_a_website_that_fails_logs_no_text_of_the_error`.
  - `[medium]` `[patch]` VG-2: zawieszony setup adopcji strony bez testu — dodany `An_adopted_website_whose_setup_hangs_is_cdp_lost_at_the_connect_deadline`.
  - `[low]` `[patch]` VG-3: brak asercji powodu w `bindingRefreshFailed` typu `web` — dodana asercja kluczy `appId`, `reason`.
  - `[low]` `[patch]` VG-4: asercja `dispatchedKeys` strony nie może paść — usunięta.
  - `[low]` `[patch]` VG-5: `docs/release.md` bez `website.js` — jak BH-9.
  - `[false]` `[reject]` IA-1: brak skryptu przy starcie inaczej niż w wierszu — jak BH-14.
  - `[medium]` `[defer]` IA-2: pola w shadow DOM — jak BH-1, DW-NEW-2.3-1.
  - `[low]` `[reject]` IA-3: `false` po przejściu do `iframe` zamyka też klawiaturę z przycisku — jak BH-5.
  - `[low]` `[reject]` IA-4: żaden test nie łączy prawdziwego okna z klawiaturą — poza zakresem: żywe checki wyłączone; sprawdza to akceptacja epiki.
  - `[low]` `[patch]` IA-5: reconnect i adopcja przez dwie sesje tylko na atrapie — przypadek L3 z BH-7 mierzy drugą sesję na żywym dokumencie.
  - `[low]` `[reject]` IA-6: opóźnienie bfcache poza kontraktem, L3 przyjmuje oba powroty — jsdom sprawdza opóźnienie, a bez niego L3 „Back” nie przechodził przy powrocie z bfcache.
  - `[low]` `[patch]` IA-7: słaba asercja `dispatchedKeys` — jak VG-4.
  - `[false]` `[reject]` IA-8: „bez terminu pauzy” bez asercji — `AssertWentHome` wymaga `MuteProcessTree` i `MinimizeWindow` w tym samym wyniku, a z terminem pauzy przyszłyby po nim (przypadek `web`).

## Design Notes

Decyzje planu, wszystkie `2026-12-25 (auto)`:

- **Ryzyko:** `high` zamiast `medium` z biletu. Zmiana dotyka wspólnych dróg hosta z Netflixem, a obca strona dostaje pierwszy kanał do hosta.
- **Osobny plik `website.js`:** PageRuntime niesie sterowniki i odbiór komend, a tego obca strona nie może dostać. Wspólne są tylko `watchTextFocus`, most i koperta.
- **Dowód transportu idzie pierwszy:** sonda T3 (spike transportu) działała 30 na 30 z `worldName` i `executionContextName`, ale w jednej sesji ze zwykłym bindingiem. Osobno nikt tego nie zmierzył. Gdy L3 nie przejdzie, etap dev kończy się jako `blocked` i nie włącza `Runtime.enable`.
- **Brak bindingu przed pierwszą nawigacją:** skrypt z poprzedniego uruchomienia wznowiłby wysyłanie po samym dodaniu bindingu. Wtedy zachowanie zależałoby od tego, czy skrypt przeżył. E02-REQ-09 wymaga jednej reguły: przycisk.
- **`pushState` nie jest nawigacją:** nie daje nowego dokumentu ani `Page.frameNavigated`, więc przejęta strona typu SPA może długo mieć tylko przycisk. To zgodne z tekstem wymagania.
- **Nawigacja w czasie przerwy kanału:** host jej nie widzi, więc flaga zostaje, a taki dokument nie ma skryptu. Kierunek jest bezpieczny: przycisk działa.
- **Klawiatura po nowym dokumencie zostaje otwarta,** jak w `web`. `PageSessionReady` czyści tylko fakt.
- **Bez `PageHelloAccepted`:** czyta go tylko tryb `--smoke` dla `web`.
- **`RenewSession`** po wybudzeniu dostaje dalej tylko `web`. Zerwany socket strony naprawia zwykły reconnect. Gałąź `website` w Renew zostaje i ma test.
- **Brak `website.js` zatrzymuje start CDP** jak brak `runtime.js`. Pakiet pilnuje pliku, więc osobny tryb bez skryptu byłby zbędny.

Różnica między startem a adopcją:

```
start:    addBinding{world} → Page.enable → addScript{world} → Browser.getVersion → Page.navigate
adopcja:                      Page.enable → addScript{world}
potem:    Page.frameNavigated (główna ramka) → addBinding{world} → hello → textFocus
```

## Verification

Maszyna planu: ALDER (płyta `B760 Pro RS/D4`). Dev zapisuje maszynę jeszcze raz. Etap planu nie uruchomił testów.

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: 0 błędów i żadnego nowego ostrzeżenia.
- `dotnet test --filter "Category!=Desktop"` -- expected: wszystkie testy przechodzą; pełne wyjście w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\2.3-dev-test-<k>.log`.
- `npm ci`, `npm run contracts`, `npm run build:shell`, `npm run typecheck`, `npm test`, `npm run test:edge` w `web/`, w tej kolejności -- expected: kod wyjścia 0.
- `git diff --stat 94a75b80c1cbb3c0f9585ec9426ceeca6b6acbfe -- web/page/drivers web/page/runtime tests/MediaStation.Core.Tests/WebsiteRegressionTests.cs` -- expected: brak zmian.
- `tools/run-gates.ps1 -Ref 2.3` w tle, z limitem co najmniej 60 min -- expected: wszystkie bramki zielone.

**Manual checks (if no CLI):**
- Sprawdź w katalogu wyjściowym aplikacji, że `page\website.js` leży obok `page\runtime.js`.

Live (not-applicable: live checks off):
- Pole szukania na prawdziwej stronie w Edge z oknem na UM760: ustaw fokus na polu, wpisz tekst z klawiatury ekranowej, potem otwórz ją przyciskiem „Klawiatura”. `not-applicable`, powód `live checks off`; sprawdza to akceptacja epiki.
- Home nad stroną z dźwiękiem na UM760: dźwięk milknie, okno się minimalizuje, kafelek ma „Wyciszony”. `not-applicable`, powód `live checks off`; dowodem są testy Orchestratora.
- Restart MediaStation przy działającej stronie na UM760: strona się nie przeładowuje, OK na kafelku pokazuje to samo okno. `not-applicable`, powód `live checks off`; dowodem są testy hosta z fałszywym CDP.

**Przebieg dev (ALDER, płyta `B760 Pro RS/D4`, 2026-12-25).** Logi w `%TEMP%\mediastation-briefs\`.

| Komenda | Kod | Wynik | Log |
| --- | --- | --- | --- |
| `git merge-base --is-ancestor 94a75b80c1cbb3c0f9585ec9426ceeca6b6acbfe HEAD` | 0 | worktree na bazie | brak |
| `dotnet build MediaStation.slnx` | 0 | 0 błędów, 19 ostrzeżeń, wszystkie w niezmienionych liniach | `2.3-dev-build-2.log` |
| `dotnet test --filter "Category!=Desktop"` | 0 | 7165/0 | `2.3-dev-test-5.log` |
| `npm ci`, `npm run contracts`, `npm run build:shell`, `npm run typecheck`, `npm test`, `npm run test:edge` (w `web/`) | 0 | `npm test` 2673/0, `test:edge` 158/0 | `2.3-dev-test-6.log` |
| `git diff --stat 94a75b80c1cbb3c0f9585ec9426ceeca6b6acbfe -- web/page/drivers web/page/runtime tests/MediaStation.Core.Tests/WebsiteRegressionTests.cs` | 0 | brak zmian | brak |
| `tools/run-gates.ps1 -Ref 2.3` | 0 | `GATE PASS`, .NET 7165/0, pominięte 0, `MAP gap=0`, czas 2075 s | `2.3-dev-gate-1.log`, kroki w `2.3-gate\` |

- Commit sprawdzony: `9b65b454`. Po bramce zmienia się tylko ten plan.
- `page\website.js` leży obok `page\runtime.js` w katalogu wyjściowym Debug.
- Punkty żywe: `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built

Dev na ALDER (płyta `B760 Pro RS/D4`), 2026-12-25. Commity: `c02db1ef`, `00405dd3`, `9b65b454` i commit zamykający plan.

### Co zrobiono

Kafelek `website` dostał klawiaturę ekranową i adopcję swojej przeglądarki po restarcie MediaStation. W tle strona milknie i minimalizuje się, bez pauzy. Klawiatura i pauza w Netfliksie oraz adopcja typu `web` działają jak przedtem.

### Zmienione pliki

- `web/page/website/main.ts` (nowy): mały skrypt świata izolowanego `__msWebsite`; wysyła tylko `hello` i `textFocus`.
- `web/page/website/bundle.test.ts` (nowy), `web/page/edge/website.edge.test.ts`, `web/page/edge/harness.ts`: testy bundla i L3 na headless Edge.
- `web/scripts/build-page.mjs`, `web/tsconfig.json`, `web/contracts/host-literals.d.ts`, `web/contracts/host-literals.test.ts`: budowanie `website.js` i kontrakt.
- `src/MediaStation.App/Hosts/Browser/`: `BrowserHost.cs`, `.Cdp.cs`, `.Launch.cs`, `.PageMessages.cs`, `.Probe.cs`, `.Reconnect.cs`, `.Renew.cs`, `.Session.cs`, `.Website.cs`, `BrowserLaunch.cs`, `CdpMethods.cs`: binding w świecie izolowanym, start, adopcja i reconnect strony.
- `src/MediaStation.App/MediaStation.App.csproj`: `website.js` w wyjściu i błąd budowania bez niego.
- `src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs`, `Orchestrator.Osk.cs`: fakt o polu i cel klawiatury dla `website`.
- `tests/MediaStation.Core.Tests/`: testy hosta, adopcji (nowy `BrowserHostTests.WebsiteAdoption.cs`), Orchestratora, `CdpMethods`, pakietu i schematów.
- `tools/package.ps1`, `tools/check-release-package.ps1`, `tools/coverage-map.json`: pakiet pilnuje `page\website.js`.
- `docs/release.md`, `docs/driver-hotfix.md`, `architecture-mediastation.md`: opis `website.js` i typu `website`.
- `deferred-work.md`: `DW-NEW-2.3-1`.

### Review

31 znalezisk z czterech soczewek: 0 high, 4 medium, 22 low, 5 false. Pełne uzasadnienia są w `## Review Triage Log`.

- **Poprawione (10: 1 medium, 9 low):** BH-7, BH-8, BH-9, VG-1, VG-2 (medium), VG-3, VG-4, VG-5, IA-5, IA-7.
- **Odłożone (3 znaleziska medium, jeden wpis `DW-NEW-2.3-1`):** BH-1, EC-2, IA-2.
- **Odrzucone (18: 13 low, 5 false):**
  - BH-2, EC-1: 500 ms po bfcache to duży zapas; następna nawigacja naprawia utratę.
  - BH-3: limit `focus`/`blur` to nowy stan, a adres dodaje użytkownik.
  - BH-4 (false): bez `hwnd` cel `none` jest zgodny z macierzą.
  - BH-5, IA-3: przejście fokusu do `iframe` zamyka klawiaturę; przycisk otwiera ją znowu.
  - BH-6: powrót z bfcache i stary skrypt nie dają złego skutku.
  - BH-10: oba budowania dają te same pliki, a kroki bramki idą po kolei.
  - BH-11: intencja zabrania tekstu wyjątku w nowych wpisach logu.
  - BH-12 (false): strona nie ma bindingu, więc `hello` wysyła tylko nasz skrypt.
  - BH-13: `SendPageOsk` i pauza idą tylko do typu `web`.
  - BH-14, IA-1 (false): brak skryptu działa „jak dla `web`”; testy obu dróg.
  - EC-3: strona może otworzyć klawiaturę także zwykłym `focus()`.
  - EC-4: intencja zakazuje `Page.navigate` przy adopcji strony.
  - IA-4: żywe checki są wyłączone; sprawdza to akceptacja epiki.
  - IA-6: jsdom sprawdza opóźnienie, a L3 sprawdza „Back”.
  - IA-8 (false): `AssertWentHome` już wyklucza termin pauzy.

### Rekomendacja follow-up review

`followup_review_recommended: true`. Liczby poprawek same dają `false` (1 medium, 0 high). Powód to zachowanie zmienionego kodu, którego nie uruchamia żaden test ani self-test: nowy skrypt `website.js` przy polu tekstowym w shadow DOM (nie wysyła `textFocus`, działa tylko przycisk „Klawiatura”; `DW-NEW-2.3-1`).

### Weryfikacja

Wszystkie komendy z `## Verification` mają kod wyjścia 0 na kodzie z commita `9b65b454`: build, testy .NET (7165/0), testy web (`npm test` 2673/0, `test:edge` 158/0) i bramka (`GATE PASS`). Pełny zapis jest w `## Verification`, w części „Przebieg dev”.

### Ryzyka pozostałe

- Pole w shadow DOM nie otwiera klawiatury samo (`DW-NEW-2.3-1`).
- Wpisywanie do prawdziwego okna strony i adopcja po prawdziwym restarcie nie były sprawdzone na żywo (`live checks off`); sprawdza je akceptacja epiki na UM760.

Uwaga: `bmad-build-auto` jest wycofywany na rzecz `bmad-agent-dev` (Amelia) w trybie auto.

## Independent review

Niezależny przegląd `bmad-review`, 2026-12-25 (auto), ran on ALDER (płyta `B760 Pro RS/D4`). Treść: diff `94a75b80...a2624aa3`. Soczewki: adversarial (ADV), edge-case-hunter (EC; jako jedyna dostała plan), verification-gap (VG). Soczewki structure i prose nie dotyczą kodu. Znaleziska: 31.

### Triage

**Patch (10 znalezisk), commit `d4f5f173`:**

- EC-1, EC-12 (medium): po zamknięciu klawiatury nad jednym polem następne pole nie otwierało jej, bo skrypt pamiętał `sent = true`, a host nie mówi mu o zamknięciu. Przykład: login, „Gotowe”, klik w pole hasła. To łamało E02-REQ-07. Teraz `web/page/website/main.ts` zgłasza każde nowe pole. Powrót fokusu okna na to samo pole nic nie wysyła. `web/page/runtime/` bez zmian.
- EC-2 (low), część: pole, które stało się `readonly` przed utratą fokusu, uciszało następne pola. Naprawia to ta sama zmiana. Reszta (klawiatura nad takim polem zostaje otwarta) jest w `web/page/runtime/`, którego bilet nie zmienia; zamyka ją użytkownik.
- VG-1 (medium): żaden test nie pilnował 500 ms po powrocie z bfcache. Test sprawdza teraz 499 ms i 500 ms.
- VG-2 (low): brak testu pola, które dostaje fokus w czasie tych 500 ms. Dodany.
- VG-3 (low): brak testu, że bez okna fakt nie zmienia otwartej klawiatury bez celu. Dodany.
- VG-4 (medium): nic nie wiązało opakowania skryptu w hoście z kopią w harnessie L3. Dodane porównanie z tekstem wzorcowym testu hosta.
- ADV-14 (low): trzy komentarze narzędzi i `docs/driver-hotfix.md` nie mówiły o `website.js` i o odczycie przy adopcji. Poprawione.
- ADV-7, EC-3 (low), część: wpis `DW-NEW-2.3-1` nie mówił, że przejście do pola w shadow DOM albo `iframe` zamyka otwartą klawiaturę. Wpis uzupełniony; naprawa zostaje w nim (defer).

**Defer (2 znaleziska, jeden nowy wpis):**

- ADV-10, EC-6 (medium): adopcja bierze pierwszy cel z listy, także okno otwarte przez stronę albo okno Edge. Pomiar niżej: `edge://sync-confirmation-dialog/` bywa przed stroną. `DW-NEW-2.3-2`, właściciel: ticket 2.8. Część o porcie spoza 9220–9239 i obcym procesie odrzucona: port pochodzi z linii poleceń procesu z naszym profilem.

**Reject (19):**

- ADV-1, EC-10: klawiatura zostaje otwarta po nawigacji. To zapisana decyzja planu, ta sama co w `web`. Panel nie ma klawisza Enter, więc wysłanie formularza zwykle następuje po zamknięciu klawiatury.
- ADV-2, EC-5, VG-5: strona może w pętli zmieniać fokus. Adres dodaje użytkownik, Home zawsze wychodzi, a fakt nie niesie danych. Zwykła strona nie robi pętli, bo zamknięcie klawiatury nie zdejmuje fokusu z pola. Limit to nowy stan bez znanego przypadku.
- ADV-3, EC-4: zdarzenia bez `isTrusted`. Strona może tak samo użyć `focus()` i `blur()`, które dają zaufane zdarzenia, więc filtr nic nie zamyka.
- ADV-4: autofokus otwiera klawiaturę. Tego chce E02-REQ-07; `hold = false` jest decyzją planu, a fakt w `Starting` i w tle jest tylko zapamiętany.
- ADV-5: brak `website.js` zatrzymuje kafelek. Decyzja planu i AD-31; pakiet nie powstaje bez tego pliku.
- EC-11: wiersz „Brak pliku skryptu”. Odczyt „jak dla `web`” jest poprawny: start `web` bez `runtime.js` też daje `browserStartFailed` `pageAssetMissing` bez Edge, a `cdpUnavailable` należy do adopcji. Testy obu dróg są, a AD-31 opisuje obie.
- ADV-6, EC-7: nawigacja w czasie przerwy kanału zostawia dokument bez skryptu. Granica jest w Design Notes, przycisk działa, a następna nawigacja ją usuwa.
- EC-8: fakt zgubiony w czasie przerwy kanału. Przerwa trwa krótko, a po zmianie z EC-1 następne pole wysyła fakt.
- ADV-8, EC-9: binding później niż 500 ms po bfcache. Host dodaje go od razu po `Page.frameNavigated`, a utrata kończy się z następnym polem.
- ADV-9: L3 nie dowodzi bfcache. Zmierzone: z `RESTORE_DELAY_MS = 0` przypadek „Back goes…” jest czerwony (brak trzeciego `hello`), więc idzie przez bfcache.
- ADV-11: jeden powód `notAllowed` i brak treści `hello` w logu to wprost wymaganie intencji; strona nie ma bindingu, więc `service` wysyła tylko nasz skrypt.
- ADV-12: `setupFailed` bez szczegółu. Macierz wymaga braku tekstu wyjątku, a powód odróżnia setup od braku portu i połączenia.
- ADV-13: test bundla pisze do `page/dist`. Oba budowania dają te same pliki z tych samych źródeł, a kroki bramki idą po kolei pod mutexem.

`also_consider`: shadow DOM ma wpis `DW-NEW-2.3-1`; brak pliku skryptu rozstrzyga EC-11. We wspólnych drogach z Netflixem (adopcja, reconnect, renew, komunikaty) żadna soczewka nie znalazła zmiany zachowania `web`.

### Czerwony test L3 w czasie weryfikacji

`npm run test:edge` na `d4f5f173` miał jeden czerwony test: `website.edge.test.ts > a new channel gets the facts of the open document, without a navigation` (`expected [] to deeply equal [ …(2) ]`). Test pochodzi z tego biletu (commit `9b65b454`). Pętla 30 przebiegów dała ten sam błąd raz: test brał pierwszy cel `page` z `/json/list`, a był nim `edge://sync-confirmation-dialog/` (DW-409). Binding i skrypt działały. Commit `3f66aea5` wybiera cel po adresie strony; pętla 60 przebiegów jest zielona. Produkt przy adopcji ma tę samą regułę wyboru, więc pomiar jest w `DW-NEW-2.3-2`.

### Weryfikacja

Commit końcowy: `3f66aea5` (po `d4f5f173` zmienia tylko test L3 i `deferred-work.md`). Po nim zmienia się tylko ten plan. Logi w `%TEMP%\mediastation-briefs\`.

| Komenda | Kod | Wynik | Log |
| --- | --- | --- | --- |
| Nowe testy na starym `main.ts` | 1 | 2 czerwone (pole po polu, pole `readonly`), zgodnie z oczekiwaniem | `2.3-review-test-1.log` |
| Te same testy po poprawce, L3 strony i harnessu, `OrchestratorWebsiteTests` | 0 | 10/0, 52/0, bez czerwonych | `2.3-review-test-1.log` |
| `tools/run-gates.ps1 -SelfTest`, Windows PowerShell 5.1 i pwsh 7, na `d4f5f173` | 0 i 0 | `SELFTEST PASS (55 cases)` dwa razy | `2.3-review-test-2.log` |
| `npm ci`, `contracts`, `build:shell`, `typecheck`, `npm test`, na `d4f5f173` | 0 | `npm test` 2676/0 | `2.3-review-test-2.log` |
| `npm run test:edge`, na `d4f5f173` | 1 | 158 zielonych, 1 czerwony (opis wyżej) | `2.3-review-test-2.log` |
| `dotnet build MediaStation.slnx`, na `d4f5f173` | 0 | 0 błędów | `2.3-review-test-2.log` |
| `dotnet test --filter "Category!=Desktop"`, na `d4f5f173` | 0 | 7167/0, pominięte 0 | `2.3-review-test-2.log` |
| `tools/run-gates.ps1 -Ref 2.3`, na `d4f5f173` | 0 | `GATE PASS`, .NET 7167/0, `MAP gap=0`, czas 2209 s | `2.3-review-gate-1.log` |
| Drugi kanał L3 w pętli: przed poprawką i po niej | 1 i 0 | 29 z 30; 60 z 60 | `2.3-review-probe-1.log`, `2.3-review-probe-2.log` |
| `tools/run-gates.ps1 -Ref 2.3`, na `3f66aea5` | 0 | `GATE PASS`, .NET 7167/0, z zielonym `npm-test-edge`, czas 2222 s | `2.3-review-gate-2.log`, kroki w `2.3-review-gate-2\` |
| `git diff --stat 94a75b80 -- web/page/drivers web/page/runtime tests/MediaStation.Core.Tests/WebsiteRegressionTests.cs` | 0 | brak zmian | brak |

- Punkty żywe: `not-applicable`, powód `live checks off`.
