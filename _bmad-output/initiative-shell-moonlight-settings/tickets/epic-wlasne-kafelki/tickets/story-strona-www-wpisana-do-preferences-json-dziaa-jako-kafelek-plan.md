---
title: 'Strona WWW wpisana do preferences.json działa jako kafelek'
type: feature
ticket: '1'
created: '2026-12-25'
status: ready-for-dev
baseline_revision: ''
route: full
route_source: pinned
risk: high
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** E02-REQ-04, E02-REQ-05, E02-REQ-06, E02-REQ-10, INV-5, INV-7, INV-8

**Problem:** MediaStation otwiera w Edge tylko strony, które mają usługę, manifest i sterownik. Domownik nie może mieć kafelka z dowolną stroną WWW, a obca strona nie może dostać tego, co ma Netflix.

**Approach:** Wpis `website` z `ownApps` w `preferences.json` wchodzi przy starcie do rejestru aplikacji jako nowy typ. BrowserHost otwiera go w Edge z własnym profilem i wolnym portem, bez skryptu, bindingu i manifestu. Klawisze idą do strony surowe, Home i Wstecz obsługuje MediaStation, a reguły typu `web` się nie zmieniają.

## Boundaries & Constraints

**Always:**
- INV-5, INV-7, INV-8.
- Typ `web`, manifest i sterownik Netflixa zostają bez zmian. `apps.json` nie zna typu `website`: wpis z tym typem dalej jest błędem configu.
- Adres i tytuł strony są prywatne. Nie ma ich w logu, w `ToString()`, w kontrakcie wiadomości ani w tekście błędu. Log ma tylko `appId`.
- Każdy `switch` po typie aplikacji ma jawną gałąź dla `website`. Nieznany typ nie dostaje po cichu zachowania innego typu.
- `hitl` zostaje `false`. Testy .NET idą tylko z filtrem `Category!=Desktop`.

**Never:**
- Własny obrazek kafelka z `data\images\` i host obrazka (AD-26 „Host obrazka”, 2.6).
- Formularz, `SetAppRegistry` na żywo i pole `url` w ustawieniach (2.2).
- Skrypt strony (`hello`, `textFocus`), izolowany świat, klawiatura ekranowa z pola, adopcja po restarcie (2.3).
- Edycja, usuwanie, `removedProfiles` i pole `own` (2.4); chip „Niedostępne” i `edgeMissing` (2.5); wpis `native` w `ownApps` (2.6); nowe okna, `Page.close` i metody `Browser.*Window*` (2.8).
- `Page.reload`, `Runtime.evaluate` i `Input.*` dla `website`.
- Żywe checki, sondy, start aplikacji, Edge z oknem, konto Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E02-REQ-04 | Dobry wpis | `{ "id": "site-1a2b3c4d", "type": "website", "category": "video", "title": "Kino", "url": "https://a.example/x" }` | Kafelek „Kino” na zakładce Wideo, po kafelkach z `apps.json` | Brak |
| E02-REQ-04 | Zły identyfikator | `site-XYZ`, `site-1a2b3c4`, `site-1A2B3C4D`, brak | Wpis pominięty, reszta działa | `warn preferenceIgnored`, `path: $.ownApps[i].id` |
| E02-REQ-04 | Zły adres | `ftp://a`, `https://u:p@a.example`, `https://u@a.example`, `javascript:1`, `a.example`, 2049 znaków, liczba, brak | Wpis pominięty | `path: $.ownApps[i].url`, bez wartości |
| E02-REQ-04 | Granica adresu | Poprawny adres `http` albo `https`, który ma dokładnie 2048 znaków | Wpis przyjęty | Brak |
| E02-REQ-04 | Zły typ, zakładka albo nazwa | `type: native`, nieznany `category`, pusty `title` albo `title` ponad 40 elementów tekstu | Wpis pominięty | `path: $.ownApps[i].<pole>` |
| E02-REQ-04 | Zła lista albo element | `ownApps` nie jest listą; element nie jest obiektem | Pusta lista; element pominięty | `$.ownApps`; `$.ownApps[i]` |
| E02-REQ-04 | Powtórzony identyfikator | Dwa wpisy z tym samym `id` albo `id` zajęte w `apps.json` | Zostaje pierwszy wpis; `apps.json` wygrywa | `$.ownApps[i].id`; przy kolizji z `apps.json` `$.ownApps` i `appId` |
| E02-REQ-04 | Ikona | `icon` w `ownApps`: brak, `null`, `kino.png`, także gdy taki plik jest w `config\icons\`, albo wartość złego typu | Snapshot ma `icon: null`, kafelek pokazuje nazwę; pole zostaje w pliku | Pole nie jest czytane: bez `preferenceIgnored` i bez `appIconMissing` |
| E02-REQ-04 | Wybór portu | Porty z `apps.json`: 9224; zajęty 9220 | Edge dostaje 9221 | Brak wolnego portu: `browserStartFailed`, `reason: noFreePort`, `CommandFailed(PortInUse)`, proces nie startuje |
| E02-REQ-04 | Dwa starty naraz | Dwie strony startują, zanim Edge otworzy port | Dwa różne porty | Brak |
| E02-REQ-05 | Wstecz ma dokąd wrócić | Historia `about:blank`, A, B; bieżąca B | Strona A; aplikacja zostaje na wierzchu | Brak |
| E02-REQ-05 | Pierwsza strona | Historia `about:blank`, A; bieżąca A, albo sam `about:blank` | Ekran główny, to samo co po Home | Brak |
| E02-REQ-05 | CDP milczy, zwraca błąd albo nie ma kanału | `NavigateBack` bez odpowiedzi | Ekran główny po 500 ms | `warn navigateBackDropped { appId, cmdId, reason }`; późna odpowiedź niczego nie zmienia i strona się nie cofa |
| E02-REQ-05 | Drugi Wstecz w czasie czekania | Wstecz, Wstecz w 500 ms | Jedno `NavigateBack`, termin się nie przesuwa | Brak |
| E02-REQ-06 | Obcy komunikat | `Runtime.bindingCalled` z sesji `website`: `trustedKey`, `playback`, `action`, także `hello`, `screen` i zła wersja koperty | Zero Events i zero metod CDP w odpowiedzi | `warn pageMessageRejected { appId, reason: notAllowed }`; bez `PageVersionRejected` |
| E02-REQ-10 | Nawigacja nieudana | `errorText: net::ERR_NAME_NOT_RESOLVED` | Start zakończony, strona błędu Edge | `warn pageNavigateFailed { appId, errorText }`; inny kształt niż `net::ERR_*` nie trafia do logu |
| INV-8 | Pusty albo brak `ownApps` | Dzisiejszy `preferences.json` | Rejestr, argumenty Edge i komendy do Netflixa jak przed biletem | Brak |

</intent-contract>

## Code Map

**Config (Core)**
- `src/MediaStation.Core/Config/AppsConfig.cs` -- `AppEntry` (polimorfizm JSON) i `AppTypeOf` (rzuca dla nieznanego typu). Nowy rekord `WebsiteApp` nie dostaje `JsonDerivedType`, więc `apps.json` i jego schemat się nie zmieniają.
- `src/MediaStation.Core/Config/PreferencesReader.cs` -- wzór pobłażliwego odczytu: `Order`, `Tiles`, `Text(node)`, `ignored.Add(path)`. Nazwę sprawdza `TextFieldRules.Accept(OskTextField.TileTitle, …)`.
- `src/MediaStation.Core/Config/Preferences.cs` -- ręczne `Equals`, `GetHashCode`, `ToString`; uwaga na kolejność pól statycznych przed `NewInstall`. Rekord jest w kontrakcie przez `InitializePreferences`.
- `src/MediaStation.Core/Config/ConfigValidation.cs` -- `CdpPortMin`, `CdpPortMax`, `LoadedConfig.IconOf` (z niej biorą ikonę pierwszy snapshot i Orchestrator).
- `src/MediaStation.Core/Config/SettingsReducer.cs` -- pracuje na `JsonObject`, więc `ownApps` zostaje w pliku. Bez zmian, tylko test.
- `src/MediaStation.App/Config/ConfigLoader.cs` -- `WithPreferences` to miejsce złożenia rejestru: po odczycie, przed `LogOverriddenOrder` i sprawdzeniem ikon. `AppIcons.FindMissing` jest w `src/MediaStation.App/Config/AppIcons.cs`.
- `ShellSnapshotFactory`, Orchestrator, `CompositionRoot` i smoke czytają `config.Apps.Apps`, więc dostają złożony rejestr bez osobnej zmiany.

**Orchestrator i wejście (Core)**
- `src/MediaStation.Core/Contracts/SetInputRouting.cs` (`AppType`), `Contracts/ShellSettings.cs` (`SettingsTileKind`), `Contracts/AppCommands.cs`, `Contracts/MessageTypes.cs`, `Ports/Ports.cs` (`IAppHostPort`).
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs` `Describe` (~418); `Orchestrator.Settings.cs` `KindOf` (~213, dziś `_` daje rodzaj Moonlight); `BackPolicy.cs` `OnPress`; `Orchestrator.Home.cs` `OnBackPress` (~100).
- `src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs` `OnPageSessionReadyCore` (~159) -- wysyła `SendPagePause` do każdej aplikacji w `Background`, bez sprawdzenia typu. Reconnect strony w tle dałby jej `pause`.
- Bez zmian, bo pytają o `AppType.Web`, a `website` idzie ścieżką `native`: `LeaveForeground`, `OnAdopt`, `OnSystemResumed`, `OnStop`, `OnKeyboardInApp`, `PageOsk`, `OnPageTextFocus`, `RaiseAdoptionWindow`.
- `src/MediaStation.Core/Input/InputPolicy.cs` `ShouldSwallow` (~508) i `GamepadPolicy.cs` `GamepadProducesActions` (~207).

**Host (App)**
- `src/MediaStation.App/Hosts/HostSelection.cs` -- `BuildHosts` woła fabrykę raz na typ. `web` i `website` muszą dostać tę samą instancję.
- `src/MediaStation.App/CompositionRoot.cs` `CreateWebHost` (~651, `OfType<WebApp>()`); `Orchestrator/CommandRouter.cs` (~121).
- `src/MediaStation.App/Hosts/Browser/BrowserHost.cs` (`_apps`, konstruktor z szwami), `BrowserHost.Launch.cs` (`StartCoreAsync`, `LoadPageAssets`), `BrowserHost.Cdp.cs` (`ConnectCdpAsync`, `InstallAsync`), `BrowserHost.Reconnect.cs` (`TryReconnectOnceAsync`), `BrowserHost.PageMessages.cs` (`OnCdpEvent`, `OnBindingCalled`), `BrowserHost.Probe.cs` (`ProbeCoreAsync`), `BrowserHost.Renew.cs`, `BrowserHost.Session.cs`, `CdpSession.cs` (`ForbiddenMethods`).
- `BrowserLaunch.BuildArguments(profileDir, port)` i `BrowserLaunch.InitialUrl` (`about:blank`) -- użyj bez zmian. Adres nie trafia więc do linii poleceń ani do `appLaunch`.
- Porty bez strony, które dostają nową metodę: `MissingHostPort.cs`, `ProcessAppHost.cs`; atrapy w testach (`CommandRouterTests` i inne implementacje `IAppHostPort`).

**Shell i L3**
- `web/shell/src/bridge.ts` `TILE_KINDS` (~135), `web/shell/src/SettingsScreen.tsx` `KIND_ICONS` (~34), tekst z `settings.kind.<kind>`; słowniki `src/MediaStation.Core/Strings/strings.pl.json` i `strings.en.json`.
- `web/shell/src/tileView.ts` -- bez zmian: typ inny niż `web` ma w tle „Wyciszony”. Kafelek z `icon: null` pokazuje już nazwę.
- `web/page/edge/harness.ts` -- start dodaje binding (~714) i ponawia go po nawigacji (~640); `openShell` jest wzorem obsługi `Fetch`. `tools/cdp.mjs` w trybie `fixture` przepuszcza metody historii, bez zmian.
- `tests/MediaStation.Core.Tests/SchemaExportTests.cs` `ExportHostLiterals_*`, `web/contracts/host-literals.d.ts`, `web/contracts/host-literals.test.ts` -- most stałych hosta do L3.

## Tasks & Acceptance

**Execution:**

Najpierw, na kodzie sprzed zmiany:
- [ ] `tests/MediaStation.Core.Tests/WebsiteRegressionTests.cs` -- Jedno sprawdzenie ponad kryteria: zapisz w teście literały rejestru, linii poleceń Edge, ciągu metod CDP i ciągu komend do Netflixa (start, Wstecz, Home, zamknięcie) przy braku i przy pustym `ownApps`. Uruchom test na niezmienionym kodzie, a potem po zmianie -- dowód, że bilet nie rusza Netflixa.

Rejestr:
- [ ] `src/MediaStation.Core/Config/WebsiteAddress.cs` -- Dodaj jedną czystą funkcję `TryParse(string? text, out string url)`: bezwzględny `http` albo `https`, niepusty host, bez loginu (także bez pustego `@` przed hostem), bez białych i sterujących znaków, wejście do 2048 znaków. Wynik to `Uri.AbsoluteUri` -- jedna reguła dla odczytu i dla formularza z 2.2.
- [ ] `src/MediaStation.Core/Contracts/SetInputRouting.cs`, `src/MediaStation.Core/Config/AppsConfig.cs` -- Dodaj `AppType.Website` i rekord `WebsiteApp(Id, Category, Title, Url)` z pustą ikoną w `AppEntry`, `PointerPolicy.Allowed`, gałęzią w `AppTypeOf` i `ToString()` bez adresu i nazwy -- typ istnieje tylko poza `apps.json`.
- [ ] `src/MediaStation.Core/Config/Preferences.cs`, `PreferencesReader.cs`, `ConfigValidation.cs` -- Dodaj `OwnApps` (`[JsonIgnore]`, udział w `Equals`, w `ToString()` sama liczba) i odczyt według macierzy. Pola `icon` nie czytaj. `IconOf` daje `null` dla każdego `WebsiteApp` -- adres nie wchodzi do kontraktu komendy, a Shell nie szuka własnego obrazka w hoście `icons`.
- [ ] `src/MediaStation.Core/Config/AppRegistry.cs`, `src/MediaStation.App/Config/ConfigLoader.cs`, `src/MediaStation.App/Config/AppIcons.cs` -- Dodaj czystą funkcję, która dokłada strony po wpisach `apps.json` i zwraca `appId` pominięte przez kolizję. Wołaj ją w `WithPreferences`. `FindMissing` pomija `WebsiteApp`. Przy pustej liście zwróć ten sam obiekt `AppsConfig` -- jeden rejestr dla wszystkich czytelników.

Orchestrator i wejście:
- [ ] `src/MediaStation.Core/Contracts/AppCommands.cs`, `MessageTypes.cs`, `src/MediaStation.Core/Ports/Ports.cs`, `src/MediaStation.App/Orchestrator/CommandRouter.cs`, `src/MediaStation.App/Hosts/MissingHostPort.cs`, `ProcessAppHost.cs` -- Dodaj komendę `NavigateBack(CmdId, AppId)`, metodę portu i trasę. Odpowiedzią jest istniejące `PageBackAnswered`, a `handled: false` znaczy pierwszą stronę -- bez drugiego Eventu o tym samym znaczeniu.
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.cs`, `Orchestrator.Home.cs`, `BackPolicy.cs` -- Dodaj `website` do `Describe` i `OnPress`; `OnBackPress` wysyła dla tego typu `NavigateBack` zamiast `SendPageBack`, z tym samym terminem i tą samą korelacją.
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs` -- `SendPagePause` po `PageSessionReady` wysyłaj tylko do typu `web` -- strona nie ma pauzy.
- [ ] `src/MediaStation.Core/Contracts/ShellSettings.cs`, `src/MediaStation.Core/Orchestrator/Orchestrator.Settings.cs` -- Dodaj `SettingsTileKind.Website`. `KindOf` wymienia każdy typ osobno i rzuca `InvalidOperationException` dla nieznanego (AD-26).
- [ ] `src/MediaStation.Core/Input/InputPolicy.cs`, `GamepadPolicy.cs` -- Traktuj `website` jak `native`.

Host:
- [ ] `src/MediaStation.App/Hosts/Browser/CdpMethods.cs`, `CdpSession.cs` -- Dodaj dwie zamknięte listy, `Web` (10 metod z AD-1) i `Website` (5 metod z Design Notes). Sesja CDP dostaje listę swojego typu i rzuca przed wysłaniem metody spoza niej -- granica działa w kodzie, nie tylko w teście.
- [ ] `src/MediaStation.App/Hosts/Browser/BrowserHost.cs`, `BrowserHost.Session.cs`, `BrowserHost.Launch.cs`, `BrowserHost.Cdp.cs` -- Przyjmij `IEnumerable<AppEntry>` i zapisuj port w sesji. Dla `website`: bez zasobów strony, Edge, wolny port, `Page.enable`, `Browser.getVersion`, `Page.navigate` na adres wpisu, potem `CommandCompleted`. `cdpConnected`, `pageNavigateFailed` i `cdpUnavailable` nie mają dla tego typu adresu, tytułu ani tekstu wyjątku.
- [ ] `src/MediaStation.App/Hosts/Browser/BrowserHost.Website.cs` -- Dodaj wybór portu i `NavigateBack` według Design Notes.
- [ ] `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs`, `BrowserHost.Reconnect.cs`, `BrowserHost.Probe.cs`, `BrowserHost.Renew.cs` -- Dla `website`: odrzuć każdy `Runtime.bindingCalled` przed `Parse`, nie ponawiaj bindingu, po reconnekcie uznaj sesję za gotową bez drzewa ramek, reloadu i czekania na `hello`, a sondę zakończ wpisem `probeExisting` z `outcome: notSupported`.
- [ ] `src/MediaStation.App/Hosts/HostSelection.cs`, `src/MediaStation.App/CompositionRoot.cs` -- `For(Website)` daje `Browser`, a `BuildHosts` tworzy jeden host przeglądarki dla obu typów. `CreateWebHost` przekazuje wpisy `WebApp` i `WebsiteApp`.

Shell i dokumenty:
- [ ] `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json`, `web/shell/src/bridge.ts`, `web/shell/src/SettingsScreen.tsx` -- Dodaj rodzaj `website`: „Strona WWW” i „Website”, ikona `language`.
- [ ] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- Oznacz zbudowane punkty `[zbudowane, ticket 2.1, <data> (auto)]`: AD-24 (wiersz `ownApps` dla `website`, identyfikator `site-`), AD-26 („Rodzaj kafelka strony”), AD-31 (typ, port, profil, klawisze, kursor, log, Wstecz, dwie z pięciu metod). Popraw noty w AD-1, AD-5 i AD-6, wiersz `native` tabeli AD-8 oraz listę rekordów z `NavigateBack`. Punkty z 2.3 i 2.8 zostają `[do zbudowania]`.

Testy:
- [ ] `tests/MediaStation.Core.Tests/WebsiteAddressTests.cs`, `OwnAppsTests.cs`, `ConfigLoaderDefaultsTests.cs`, `ConfigValidationTests.cs`, `SchemaExportTests.cs` -- Wiersze macierzy o wpisie. Wpis z `icon: "kino.png"` i plikiem o tej nazwie w katalogu ikon daje `icon: null` w pierwszym snapshocie i w snapshocie Orchestratora, bez `appIconMissing`. `type: website` w `apps.json` jest błędem; schemat `apps.json` nie ma słowa `website`; schemat `InitializePreferences` nie ma `ownApps`.
- [ ] `tests/MediaStation.Core.Tests/TilePreferencesTests.cs`, `TileOrderTests.cs`, `PreferencesStoreTests.cs` -- Ukrycie, nazwa i kolejność kafelka strony. Po zapisie każdego z tych wyborów `ownApps` w pliku jest takie samo, także z nieznanymi polami.
- [ ] `tests/MediaStation.Core.Tests/OrchestratorWebsiteTests.cs`, `BackPolicyTests.cs`, `OrchestratorSettingsTests.cs`, `InputPolicyTests.cs`, `GamepadPolicyTests.cs` -- Home, Wstecz, termin na sztucznym czasie, brak `pause`, kursor, klawisze surowe. Test rodzaju przechodzi po każdej wartości `AppType`.
- [ ] `tests/MediaStation.Core.Tests/BrowserHostTests.Website.cs`, `CdpMethodsTests.cs`, `HostSelectionTests.cs`, `CommandRouterTests.cs`, `MissingHostPortTests.cs`, `CoreMessageContractTests.cs` -- Start, port, Wstecz, odrzucone komunikaty, reconnect bez reloadu, log. Obie listy metod są porównane osobno z literałem w teście, a każda metoda wysyłana w `Hosts/Browser` jest na jednej z nich.
- [ ] `tests/MediaStation.Core.Tests/SchemaExportTests.cs`, `web/contracts/host-literals.d.ts`, `web/contracts/host-literals.test.ts` -- Wyeksportuj `website: { methods, initialUrl }` z hosta.
- [ ] `web/page/edge/harness.ts`, `web/page/edge/website.edge.test.ts` -- Dodaj start bez bindingu i `openWebsite` ze stronami podanymi jako tekst pod `https://site.l3.invalid`. Harness wysyła dla strony tylko metody z `website.methods` (poza bramką `Fetch` i odczytami testu). Przypadki: druga strona i Wstecz dwa razy, strona, która próbuje wysłać `trustedKey`, `playback` i `action`.
- [ ] `web/shell/src/bridge.test.ts`, `web/shell/src/SettingsScreen.test.tsx`, `web/page/edge/shell-settings.edge.test.ts` -- Shell przyjmuje `website`, sekcja Kafelki pokazuje rodzaj w `pl` i `en`, a kafelek strony z `icon: null` pokazuje nazwę.

**Acceptance Criteria:**
- E02-REQ-04: WHEN MediaStation startuje z poprawnym wpisem `website` w `ownApps`, the system shall podać kafelek tej strony w pierwszym snapshocie i w `settings`, na zakładce z wpisu.
- E02-REQ-04: IF wpis ma zły identyfikator albo adres, THEN the system shall pokazać tylko dobre kafelki i zapisać `warn preferenceIgnored` ze ścieżką JSON, bez wartości.
- E02-REQ-04: WHEN użytkownik ukryje, nazwie albo przestawi kafelek strony, the system shall pokazać wynik tak jak dla kafelka z `apps.json` i zostawić `ownApps` w pliku bez zmian.
- E02-REQ-04: WHILE sekcja Kafelki jest otwarta, the system shall pokazywać przy kafelku strony „Strona WWW” po polsku i „Website” po angielsku.
- E02-REQ-04: WHEN użytkownik otworzy kafelek strony, the system shall uruchomić Edge z `--kiosk`, `--user-data-dir` równym `profiles\<appId>` i `--remote-debugging-port` z 9220–9239, którego nie ma w `apps.json`.
- E02-REQ-04: WHEN Edge zakończy nawigację na adres wpisu, the system shall zakończyć start bez żadnego komunikatu ze strony.
- E02-REQ-04: WHILE strona jest na wierzchu, the system shall przepuszczać strzałki, OK i litery bez Actions i mieć politykę kursora `allowed`.
- E02-REQ-04: The system shall podawać w każdym snapshocie `icon: null` dla kafelka `website`, także gdy wpis ma pole `icon`, i pokazywać na kafelku nazwę.
- E02-REQ-05: WHEN użytkownik naciśnie Home nad stroną, the system shall wyciszyć i zminimalizować jej okno i pokazać ekran główny, bez `SendPagePause`.
- E02-REQ-05: WHEN użytkownik naciśnie Wstecz na drugiej stronie, the system shall wrócić na pierwszą stronę i zostawić aplikację na wierzchu.
- E02-REQ-05: WHEN użytkownik naciśnie Wstecz na pierwszej stronie, the system shall zrobić to, co po Home: wyciszyć i zminimalizować okno strony, pokazać ekran główny i dać routing `shell`.
- E02-REQ-05: IF odpowiedź na `NavigateBack` nie przyjdzie w 500 ms, THEN the system shall pokazać ekran główny.
- E02-REQ-06: IF strona wyśle `trustedKey`, `playback` albo `action`, THEN the system shall odrzucić komunikat bez Eventu i bez klawisza.
- E02-REQ-06: WHILE strona działa, the system shall trzymać `window.__msBridge` poza jej zasięgiem.
- E02-REQ-06: The system shall mieć dla typu `web` tę samą listę metod CDP co przed biletem i osobną listę dla `website`.
- E02-REQ-10: WHEN strona się otwiera, cofa, traci CDP albo nie da się otworzyć, the system shall zapisać w logu `appId`, bez adresu i bez tytułu.
- INV-8: WHILE `ownApps` jest puste albo go nie ma, the system shall dawać ten sam rejestr, te same argumenty Edge i te same komendy do Netflixa co przed biletem.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Plan powstał na maszynie **ALDER** (host `ALDER`, płyta `B760 Pro RS/D4`), na bazie `0cdbc89a4403f65d760f158a65a253213f5e2baf`.

**Decyzje (2026-12-25 (auto)):**

1. **Bez skryptu i bez bindingu.** Mały skrypt w izolowanym świecie jest wymaganiem 2.3 (E02-REQ-07). Ten bilet go nie potrzebuje, bo start nie czeka na komunikat. Strona nie ma więc żadnej drogi do hosta. Filtr w `OnBindingCalled` stoi mimo to, żeby 2.3 musiał jawnie dopuścić `hello` i `textFocus`.
2. **Lista metod `website`:** `Page.enable`, `Page.navigate`, `Browser.getVersion`, `Page.getNavigationHistory`, `Page.navigateToHistoryEntry`. Pozostałe trzy metody z AD-31 doda 2.8, a metody skryptu 2.3.
3. **Pierwsza strona.** Edge startuje na `about:blank`, a adres idzie przez `Page.navigate`. Dlatego wpis 0 historii to `about:blank`. Regułę liczy czysta funkcja na odpowiedzi CDP:

   ```text
   index = currentIndex
   index <= 0                                       -> first page
   index == 1 && entries[0].url == InitialUrl       -> first page
   otherwise navigateToHistoryEntry(entries[index-1].id) -> handled: true
   bad shape                                        -> dropped, no answer
   ```

   L3 potwierdza kształt historii na prawdziwym Edge. Gdy wpis 0 jest inny, popraw regułę według wyniku L3 i zapisz to w `Implementation Notes`.
4. **Termin po stronie hosta.** Wywołania CDP dla Wstecz mają limit `BackPolicy.PageAnswerTimeout` na zegarze hosta. Późna odpowiedź historii nie może cofnąć strony, gdy widać już ekran główny.
5. **Port.** Host zbiera zajęte porty przed zamkiem `_gate`, a pod nim wybiera pierwszy numer spoza portów `WebApp`, zajętych portów i portów innych sesji, i od razu zapisuje go w sesji. Zapis w sesji rozdziela dwa starty naraz.
6. **Reconnect.** Po powrocie CDP host nie porównuje dokumentu. Reload skasowałby to, co użytkownik wpisał na stronie. `PageSessionReady` idzie jak dziś, a Orchestrator nie wysyła do strony `pause`.
7. **Restart MediaStation.** Do 2.3 host nie przejmuje działającego Edge ze stroną. Ponowny start kafelka daje wtedy `ProfileInUse`, czyli „Nie odpowiada”, a „Zamknij” z menu nie zna tego procesu. To przyjęte na czas epiki, bo wpis powstaje tylko ręcznie.
8. **Identyfikator** ma tylko małe cyfry szesnastkowe. `AppIdRule` nie dopuszcza wielkich liter, a `appId` jest nazwą katalogu.
9. **Wspólny kod startu.** `website` używa tej samej ścieżki startu co `web`, z rozgałęzieniem w trzech miejscach: zasoby, port, cel nawigacji. Osobny host powtórzyłby okno, wyjście procesu, stop i reconnect.
10. **Ikona zawsze `null`** (decyzja Initiative Lead). Do 2.6 Shell zna tylko host obrazków `icons`, a własny obrazek leży w `data\images\`. Pełną regułę (AD-26 „Host obrazka”) buduje 2.6.

**Przyjęte ograniczenie:** strona, która sama od razu przekierowuje dalej, może po Wstecz wrócić na to samo miejsce. Home zawsze działa.

## Verification

Przed bramką albo pełnym przebiegiem testów wywołaj `list_queued_prompts` dla własnej sesji. Każdy przebieg zapisz z komendą, kodem wyjścia i commitem.

**Commands:**
- `npm ci` w `web/` -- expected: kod 0, świeże `node_modules`
- `npm run contracts` w `web/` -- expected: kod 0; `host-literals.json` ma `website.methods` i `website.initialUrl`
- `npm run build:shell` w `web/` -- expected: kod 0, razem z `typecheck`
- `dotnet test --filter "Category!=Desktop"` -- expected: kod 0, zero czerwonych
- `npm test` w `web/` -- expected: kod 0
- `npm run test:edge` w `web/` -- expected: kod 0, w tym `website.edge.test.ts` (Edge z `--headless=new`, tylko fixture'y)
- `pwsh -NoProfile -File tools/run-gates.ps1`, w tle, z limitem 60 min albo więcej -- expected: ostatnia linia `GATE PASS`
- `git diff --stat 0cdbc89a4403f65d760f158a65a253213f5e2baf -- web/page/drivers web/page/runtime` -- expected: brak zmian

**Live (not-applicable: live checks off):**
- Na UM760: wpisz do `preferences.json` prawdziwą stronę, uruchom MediaStation i otwórz kafelek. Strona ma być na pełnym ekranie, a kursor widoczny.
- Na UM760: przejdź pilotem z kursorem na drugą stronę i naciśnij Wstecz dwa razy. Najpierw ma być pierwsza strona, potem ekran główny.
- Na UM760: naciśnij Home nad stroną i otwórz kafelek ponownie. Ma wrócić ta sama strona.
- Na UM760: przeszukaj log po adresie i tytule strony. Wynik ma być pusty.
- Na UM760: otwórz Netflix po stronie. Ma działać jak przed zmianą.

## Auto Run Result

Status: ready-for-dev

Etap planu na maszynie ALDER. Kod produkcyjny i testy bez zmian. Testów i bramki w tym etapie nie uruchomiono.
