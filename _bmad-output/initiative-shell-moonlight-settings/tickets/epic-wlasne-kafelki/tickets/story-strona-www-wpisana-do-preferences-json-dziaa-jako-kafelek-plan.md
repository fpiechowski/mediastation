---
title: 'Strona WWW wpisana do preferences.json działa jako kafelek'
type: feature
ticket: '1'
created: '2026-12-25'
status: built
baseline_revision: '6c50ab7aa4b7a92968b821a3f8ba0ebe743a33a9'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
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
- [x] `tests/MediaStation.Core.Tests/WebsiteRegressionTests.cs` -- Jedno sprawdzenie ponad kryteria: zapisz w teście literały rejestru, linii poleceń Edge, ciągu metod CDP i ciągu komend do Netflixa (start, Wstecz, Home, zamknięcie) przy braku i przy pustym `ownApps`. Uruchom test na niezmienionym kodzie, a potem po zmianie -- dowód, że bilet nie rusza Netflixa.

Rejestr:
- [x] `src/MediaStation.Core/Config/WebsiteAddress.cs` -- Dodaj jedną czystą funkcję `TryParse(string? text, out string url)`: bezwzględny `http` albo `https`, niepusty host, bez loginu (także bez pustego `@` przed hostem), bez białych i sterujących znaków, wejście do 2048 znaków. Wynik to `Uri.AbsoluteUri` -- jedna reguła dla odczytu i dla formularza z 2.2.
- [x] `src/MediaStation.Core/Contracts/SetInputRouting.cs`, `src/MediaStation.Core/Config/AppsConfig.cs` -- Dodaj `AppType.Website` i rekord `WebsiteApp(Id, Category, Title, Url)` z pustą ikoną w `AppEntry`, `PointerPolicy.Allowed`, gałęzią w `AppTypeOf` i `ToString()` bez adresu i nazwy -- typ istnieje tylko poza `apps.json`.
- [x] `src/MediaStation.Core/Config/Preferences.cs`, `PreferencesReader.cs`, `ConfigValidation.cs` -- Dodaj `OwnApps` (`[JsonIgnore]`, udział w `Equals`, w `ToString()` sama liczba) i odczyt według macierzy. Pola `icon` nie czytaj. `IconOf` daje `null` dla każdego `WebsiteApp` -- adres nie wchodzi do kontraktu komendy, a Shell nie szuka własnego obrazka w hoście `icons`.
- [x] `src/MediaStation.Core/Config/AppRegistry.cs`, `src/MediaStation.App/Config/ConfigLoader.cs`, `src/MediaStation.App/Config/AppIcons.cs` -- Dodaj czystą funkcję, która dokłada strony po wpisach `apps.json` i zwraca `appId` pominięte przez kolizję. Wołaj ją w `WithPreferences`. `FindMissing` pomija `WebsiteApp`. Przy pustej liście zwróć ten sam obiekt `AppsConfig` -- jeden rejestr dla wszystkich czytelników.

Orchestrator i wejście:
- [x] `src/MediaStation.Core/Contracts/AppCommands.cs`, `MessageTypes.cs`, `src/MediaStation.Core/Ports/Ports.cs`, `src/MediaStation.App/Orchestrator/CommandRouter.cs`, `src/MediaStation.App/Hosts/MissingHostPort.cs`, `ProcessAppHost.cs` -- Dodaj komendę `NavigateBack(CmdId, AppId)`, metodę portu i trasę. Odpowiedzią jest istniejące `PageBackAnswered`, a `handled: false` znaczy pierwszą stronę -- bez drugiego Eventu o tym samym znaczeniu.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.cs`, `Orchestrator.Home.cs`, `BackPolicy.cs` -- Dodaj `website` do `Describe` i `OnPress`; `OnBackPress` wysyła dla tego typu `NavigateBack` zamiast `SendPageBack`, z tym samym terminem i tą samą korelacją.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs` -- `SendPagePause` po `PageSessionReady` wysyłaj tylko do typu `web` -- strona nie ma pauzy.
- [x] `src/MediaStation.Core/Contracts/ShellSettings.cs`, `src/MediaStation.Core/Orchestrator/Orchestrator.Settings.cs` -- Dodaj `SettingsTileKind.Website`. `KindOf` wymienia każdy typ osobno i rzuca `InvalidOperationException` dla nieznanego (AD-26).
- [x] `src/MediaStation.Core/Input/InputPolicy.cs`, `GamepadPolicy.cs` -- Traktuj `website` jak `native`.

Host:
- [x] `src/MediaStation.App/Hosts/Browser/CdpMethods.cs`, `CdpSession.cs` -- Dodaj dwie zamknięte listy, `Web` (10 metod z AD-1) i `Website` (5 metod z Design Notes). Sesja CDP dostaje listę swojego typu i rzuca przed wysłaniem metody spoza niej -- granica działa w kodzie, nie tylko w teście.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.cs`, `BrowserHost.Session.cs`, `BrowserHost.Launch.cs`, `BrowserHost.Cdp.cs` -- Przyjmij `IEnumerable<AppEntry>` i zapisuj port w sesji. Dla `website`: bez zasobów strony, Edge, wolny port, `Page.enable`, `Browser.getVersion`, `Page.navigate` na adres wpisu, potem `CommandCompleted`. `cdpConnected`, `pageNavigateFailed` i `cdpUnavailable` nie mają dla tego typu adresu, tytułu ani tekstu wyjątku.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.Website.cs` -- Dodaj wybór portu i `NavigateBack` według Design Notes.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs`, `BrowserHost.Reconnect.cs`, `BrowserHost.Probe.cs`, `BrowserHost.Renew.cs` -- Dla `website`: odrzuć każdy `Runtime.bindingCalled` przed `Parse`, nie ponawiaj bindingu, po reconnekcie uznaj sesję za gotową bez drzewa ramek, reloadu i czekania na `hello`, a sondę zakończ wpisem `probeExisting` z `outcome: notSupported`.
- [x] `src/MediaStation.App/Hosts/HostSelection.cs`, `src/MediaStation.App/CompositionRoot.cs` -- `For(Website)` daje `Browser`, a `BuildHosts` tworzy jeden host przeglądarki dla obu typów. `CreateWebHost` przekazuje wpisy `WebApp` i `WebsiteApp`.

Shell i dokumenty:
- [x] `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json`, `web/shell/src/bridge.ts`, `web/shell/src/SettingsScreen.tsx` -- Dodaj rodzaj `website`: „Strona WWW” i „Website”, ikona `language`.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- Oznacz zbudowane punkty `[zbudowane, ticket 2.1, <data> (auto)]`: AD-24 (wiersz `ownApps` dla `website`, identyfikator `site-`), AD-26 („Rodzaj kafelka strony”), AD-31 (typ, port, profil, klawisze, kursor, log, Wstecz, dwie z pięciu metod). Popraw noty w AD-1, AD-5 i AD-6, wiersz `native` tabeli AD-8 oraz listę rekordów z `NavigateBack`. Punkty z 2.3 i 2.8 zostają `[do zbudowania]`.

Testy:
- [x] `tests/MediaStation.Core.Tests/WebsiteAddressTests.cs`, `OwnAppsTests.cs`, `ConfigLoaderDefaultsTests.cs`, `ConfigValidationTests.cs`, `SchemaExportTests.cs` -- Wiersze macierzy o wpisie. Wpis z `icon: "kino.png"` i plikiem o tej nazwie w katalogu ikon daje `icon: null` w pierwszym snapshocie i w snapshocie Orchestratora, bez `appIconMissing`. `type: website` w `apps.json` jest błędem; schemat `apps.json` nie ma słowa `website`; schemat `InitializePreferences` nie ma `ownApps`.
- [x] `tests/MediaStation.Core.Tests/TilePreferencesTests.cs`, `TileOrderTests.cs`, `PreferencesStoreTests.cs` -- Ukrycie, nazwa i kolejność kafelka strony. Po zapisie każdego z tych wyborów `ownApps` w pliku jest takie samo, także z nieznanymi polami.
- [x] `tests/MediaStation.Core.Tests/OrchestratorWebsiteTests.cs`, `BackPolicyTests.cs`, `OrchestratorSettingsTests.cs`, `InputPolicyTests.cs`, `GamepadPolicyTests.cs` -- Home, Wstecz, termin na sztucznym czasie, brak `pause`, kursor, klawisze surowe. Test rodzaju przechodzi po każdej wartości `AppType`.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.Website.cs`, `CdpMethodsTests.cs`, `HostSelectionTests.cs`, `CommandRouterTests.cs`, `MissingHostPortTests.cs`, `CoreMessageContractTests.cs` -- Start, port, Wstecz, odrzucone komunikaty, reconnect bez reloadu, log. Obie listy metod są porównane osobno z literałem w teście, a każda metoda wysyłana w `Hosts/Browser` jest na jednej z nich.
- [x] `tests/MediaStation.Core.Tests/SchemaExportTests.cs`, `web/contracts/host-literals.d.ts`, `web/contracts/host-literals.test.ts` -- Wyeksportuj `website: { methods, initialUrl }` z hosta.
- [x] `web/page/edge/harness.ts`, `web/page/edge/website.edge.test.ts` -- Dodaj start bez bindingu i `openWebsite` ze stronami podanymi jako tekst pod `https://site.l3.invalid`. Harness wysyła dla strony tylko metody z `website.methods` (poza bramką `Fetch` i odczytami testu). Przypadki: druga strona i Wstecz dwa razy, strona, która próbuje wysłać `trustedKey`, `playback` i `action`.
- [x] `web/shell/src/bridge.test.ts`, `web/shell/src/SettingsScreen.test.tsx`, `web/page/edge/shell-settings.edge.test.ts` -- Shell przyjmuje `website`, sekcja Kafelki pokazuje rodzaj w `pl` i `en`, a kafelek strony z `icon: null` pokazuje nazwę.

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

Etap dev biegł na maszynie **ALDER** (płyta `B760 Pro RS/D4`), od rewizji `6c50ab7aa4b7a92968b821a3f8ba0ebe743a33a9`. Baza z briefu `0cdbc89a4403f65d760f158a65a253213f5e2baf` jest jej przodkiem.

- **Test regresji (INV-8)** stoi w `WebsiteRegressionTests.cs` jako część `BrowserHostTests`, bo używa jego harnessu. Literały nagrał kod sprzed biletu: kopia `git archive 6c50ab7a` poza worktree z dodanym tylko tym testem. Ten sam plik przeszedł na tej kopii drugi raz z literałami.
- **Druga lista typów w Shellu.** Plan nie wymieniał `APP_TYPES` w `web/shell/src/bridge.ts`. Bez wpisu `website` Shell odrzucałby cały snapshot z kafelkiem strony. Wykrył to `typecheck`. Test w `bridge.test.ts` pilnuje, że snapshot z takim kafelkiem przechodzi.
- **`errorText` innego kształtu niż `net::ERR_*`:** wpis `pageNavigateFailed` powstaje, ale bez pola `errorText`.
- **Reconnect strony** wysyła tylko `Page.enable`. Nie czyta drzewa ramek.
- **Wybór portu** biegnie po zatrzymaniu poprzedniej sesji i po sprawdzeniu profilu.
- **Powody `navigateBackDropped`:** `noSession`, `noChannel`, `badReply`, `sendFailed`, `timeout`.
- **Ukrycie, nazwę i kolejność** kafelka strony sprawdza `PreferencesStoreTests.cs` (plan wymieniał też `TilePreferencesTests.cs` i `TileOrderTests.cs`; zostały bez zmian).

## Plan Change Log

## Review Triage Log

### 2026-12-25 — Review pass

- verdicts: 31 findings — high 0, medium 2, low 17, false 12, maybe-false 0
- findings:
  - `[false]` `[reject]` B1: pad nie porusza fokusu i nie wybiera na stronie — `EXPERIENCE.md` mówi, że stronę obsługujesz kursorem, a pad nią nie steruje; Home i Wstecz działają.
  - `[low]` `[reject]` B2: po wybudzeniu `RenewSession` idzie tylko do `web`, więc ścieżka `website` w `BrowserHost.Renew` jest nieosiągalna — prawda; zerwany kanał na loopbacku i tak łączy się sam (`WatchCdp`), a strona nie ma bindingu do odnowienia; poprawka zmienia regułę wybudzenia albo usuwa ścieżkę, o którą prosi plan.
  - `[low]` `[reject]` B3: odpowiedź `navigateToHistoryEntry` po 500 ms daje krok wstecz i ekran główny — krok jest już wysłany i nie da się go cofnąć bez nowego kodu; odpowiedź tej metody przychodzi od razu.
  - `[false]` `[reject]` B4: `AbsoluteUri` dłuższy niż 2048 nie przejdzie ponownej walidacji — `WebsiteAddress.TryParse` woła tylko `PreferencesReader`, na tekście z pliku; postaci kanonicznej nikt nie zapisuje i nie sprawdza drugi raz, a Edge przyjmuje dłuższe adresy.
  - `[low]` `[patch]` B5: AD-31 nie mówi, że do adopcji restart MediaStation zostawia Edge ze stroną — dopisane zdanie w „Stan po tickecie 2.1” AD-31.
  - `[low]` `[patch]` B6: AD-31 nie mówi o stronie, która po Wstecz sama przekierowuje z powrotem — dopisane w tym samym miejscu.
  - `[low]` `[patch]` B7: test L3 „Back twice” woła `back()` raz — zmieniony tytuł i komentarz na to, co test sprawdza.
  - `[low]` `[patch]` B8: test L3 bez mostu nie wykonuje kodu produktu, a `openWebsite` nie woła `dropInitScript()` — stronę hosta pokrywają testy jednostkowe (lista wysłanych metod, odrzucony `bindingCalled`); dodane `dropInitScript()` w `openWebsite`.
  - `[low]` `[reject]` B9: brak testów `website` dla klawiatury `foreground(hwnd)`, wybudzenia, przełączenia z Netflix i `CdpLost` — to gałęzie wspólne z `native` i `web`, niezmienione; klawiatura na stronie należy do następnego ticketu; testy dodałyby kod bez reguły `website`.
  - `[false]` `[reject]` B10: brak strażnika w `SendAction`/`SendBack` i w `DeliverAsync` — Orchestrator wysyła `SendPageAction`, `SendPageBack`, `SendPagePause` i `SendPageOsk` tylko do `web`; `CdpSession` odrzuca metodę spoza listy typu (test `A_session_of_a_website_refuses_a_method_outside_its_list_before_it_sends`).
  - `[low]` `[reject]` B11: port zajęty między wyborem a startem Edge daje `portInUse` zamiast następnego portu — bardzo wąski wyścig, ponowne OK wybiera port od nowa; poprawka to pętla ponowień.
  - `[false]` `[reject]` B12: test regresji jest kruchy — literały są celem testu INV-8; zmiana sekwencji `web` ma go zatrzymać.
  - `[low]` `[patch]` B13: nagłówek uwagi w AD-5 mówi „do zbudowania”, a ostatnie zdanie jest zbudowane — nagłówek zmieniony na „częściowo zbudowane”.
  - `[low]` `[reject]` E1: wybudzenie nie odnawia sesji strony — jak B2.
  - `[low]` `[reject]` E2: po restarcie MediaStation sprzątanie wyciszeń może odciszyć nieadoptowaną stronę w tle — prawda; adopcja `website` jest poza zakresem ticketu (ticket 3 epiki), a plan przyjął restart jako ograniczenie (Design Notes 7); przypadek opisany w AD-31 razem z B5.
  - `[false]` `[reject]` E3: pad nie steruje stroną — jak B1.
  - `[low]` `[reject]` E4: pętla przekierowań unieważnia Wstecz — przyjęte w planie (Design Notes, „Przyjęte ograniczenie”), Home działa; poprawka to heurystyka historii; zapis w AD-31 jak B6.
  - `[low]` `[reject]` E5: okno `beforeunload` wstrzymuje krok wstecz, a host daje `handled: true` — użytkownik odpowiada na okno kursorem albo strzałkami i OK, Home działa; poprawka to obsługa dialogów.
  - `[low]` `[reject]` E6: spóźniony `navigateToHistoryEntry` — jak B3.
  - `[false]` `[reject]` E7: długość adresu po kanonizacji — jak B4; limit dotyczy adresu z pliku.
  - `[medium]` `[patch]` VG1: filtr `WebApp or WebsiteApp` w `CompositionRoot.CreateWebHost` nie ma testu — filtr przeniesiony do `HostSelection.BrowserApps`, z testem czterech typów wpisu.
  - `[low]` `[reject]` VG2: wznowienie bez `RenewSession` dla `website` — jak B2.
  - `[low]` `[patch]` VG3: test L3 robi jeden krok wstecz — jak B7.
  - `[medium]` `[patch]` IA-a: brak testu całego łańcucha, w tym filtra `CompositionRoot` — filtr jak VG1; reszty łańcucha nie da się uruchomić bez aplikacji (żywy przebieg).
  - `[low]` `[patch]` IA-b: L3 robi jeden Wstecz własnym kodem TS — jak B7.
  - `[false]` `[reject]` IA-c: odrzucenie w L3 jest syntetyczne — L3 pokazuje, że Edge bez bindingu nie daje stronie mostu; odrzucenie przez host pokrywają testy jednostkowe.
  - `[false]` `[reject]` IA-d: test sprawdza `.tile__name`, nie `.tile__mark` — `Tile.test.tsx` pokrywa znak z tytułem przy `icon: null`.
  - `[false]` `[reject]` IA-e: brak testu tytułu strony — host nie czyta tytułu (`BrowserHost.Website.cs`).
  - `[false]` `[reject]` IA-f: brak testu liter — litera nie jest `ActionKind`, więc polityka jej nie połyka w żadnym wierszu; kursor sprawdza `OrchestratorWebsiteTests`.
  - `[false]` `[reject]` IA-g: `web` ma teraz kontrolę metod w runtime — lista `web` to lista AD-1, a test źródeł sprawdza każdą metodę hosta; literały regresji są z kopii bazy.
  - `[false]` `[reject]` IA-h: dodatkowe walidacje adresu i gałąź klawiatury — są ostrzejsze od tekstu i zgodne z AD-31; żaden zły skutek.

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

**Wyniki etapu dev (maszyna ALDER).** `git merge-base --is-ancestor 0cdbc89a4403f65d760f158a65a253213f5e2baf HEAD`: kod 0. Logi: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs`.

| Komenda | Commit | Kod | Wynik | Log |
| --- | --- | --- | --- | --- |
| test regresji na kopii `git archive 6c50ab7a`, drugi przebieg z literałami | 6c50ab7a | 0 | 2/2 | `2.1-dev-targeted-baseline-2.log` |
| `npm test` | 6c50ab7a + zmiany | 1 | 1 czerwony | `2.1-dev-test-1.log` |
| `npm run test:edge` | 6c50ab7a + zmiany | 1 | 14 czerwonych (brak `web/shell/dist`) | `2.1-dev-test-2.log` |
| `npm test` | 6c50ab7a + zmiany | 0 | zielone | `2.1-dev-test-3.log` |
| `npm run test:edge` | 6c50ab7a + zmiany | 0 | zielone | `2.1-dev-test-4.log` |
| `dotnet test --filter "Category!=Desktop"` | 6c50ab7a + zmiany | 2 | 9 czerwonych z 7016 | `2.1-dev-test-5.log` |
| `dotnet test --filter "Category!=Desktop"` | 6c50ab7a + zmiany | 0 | 7016/7016 | `2.1-dev-test-6.log` |
| `dotnet test --filter "Category!=Desktop"` | bb190459 | 0 | 7017/7017, 146 s | `2.1-dev-test-7.log` |
| `npm ci` w `web/` | bb190459 | 0 | 3 s | `2.1-npmci.log` |
| `npm run contracts` | bb190459 | 0 | 4 s | `2.1-web-contracts.log` |
| `npm run build:shell` | bb190459 | 0 | 4 s | `2.1-web-build-shell.log` |
| `npm test` | bb190459 | 0 | 2629/2629 | `2.1-dev-test-8.log` |
| `npm run test:edge` | bb190459 | 0 | 148/148, Edge headless | `2.1-dev-test-9.log` |
| `git diff --stat 0cdbc89a… -- web/page/drivers web/page/runtime` | bb190459 | 0 | brak zmian | — |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.1 -LogDir …\2.1-gate-1` | bb190459 | 0 | ostatnia linia `GATE PASS`, 2160 s | `2.1-merge-gate-1.log` |

Czerwone testy w przebiegach przed poprawkami:

- `2.1-dev-test-1.log`: `bridge.test.ts` „passes a good settings message, and rejects an older rev and a bad one”.
- `2.1-dev-test-2.log`: `harness.edge.test.ts` „gives a fixture its own window after openShell…”; `shell-long-title.edge.test.ts` (2 testy elipsy); `shell-settings.edge.test.ts` (11 testów: lewy klik ×2, przeniesienie kafelka, język i start z Windows, strony en i pl w trzech skalach, wiersz kafelka strony en i pl, nazwa z elipsą, fokus na długiej liście, pole nazwy).
- `2.1-dev-test-5.log`: `BrowserHostTests` (trzy testy literałów metod CDP i `The_first_page_has_no_step`), `CoreMessageContractTests` (trzy testy rejestru i schematów), `OrchestratorWebsiteTests.A_close_stops_the_browser_without_a_message_to_the_page`, `ShellSnapshotContractTests.Schema_describes_apps_and_focus_request`.

Kilka celowanych przebiegów `vitest` (pliki `tileView`, `bridge`, `SettingsScreen` i dwa przypadki `shell-settings`) poszło poza mutexem bramki. Żadna bramka na tym nie ucierpiała.

Pięć punktów żywych niżej: `not-applicable`, powód `live checks off`.

**Live (not-applicable: live checks off):**
- Na UM760: wpisz do `preferences.json` prawdziwą stronę, uruchom MediaStation i otwórz kafelek. Strona ma być na pełnym ekranie, a kursor widoczny.
- Na UM760: przejdź pilotem z kursorem na drugą stronę i naciśnij Wstecz dwa razy. Najpierw ma być pierwsza strona, potem ekran główny.
- Na UM760: naciśnij Home nad stroną i otwórz kafelek ponownie. Ma wrócić ta sama strona.
- Na UM760: przeszukaj log po adresie i tytule strony. Wynik ma być pusty.
- Na UM760: otwórz Netflix po stronie. Ma działać jak przed zmianą.

### Merge of master 2026-12-25

Scalenie i testy biegły na maszynie **ALDER** (płyta `B760 Pro RS/D4`). Przed scaleniem `git merge-base --is-ancestor 0cdbc89a4403f65d760f158a65a253213f5e2baf HEAD` dał kod 0 (HEAD `14b561f6`).

**Merge commit:** `2d7221ce`. Rodzice: `14b561f6` i `master` `f28a9a01` (po scaleniu 2.9).

**Konflikty (1 plik):** `web/page/edge/shell-settings.edge.test.ts`. Obie strony dopisały testy w tym samym miejscu. Zostały obie. Najpierw stoi przypadek `it.each` ticketu 2.1 (wiersz kafelka strony, `pl` i `en`), potem dwa przypadki z `master` (2.9, E02-REQ-23). Przypadek 2.1 dostał z powrotem własne zakończenie (`expect(current.errors)` i `});`). Po rozwiązaniu `git diff master` pokazywał dla pliku tylko 21 linii brancha, a `git diff 14b561f6` tylko 89 linii z `master`. `git diff --name-only --diff-filter=U`, `git diff --check` i `git grep` po znacznikach nie wypisały nic. `deferred-work.md` się nie zmienił.

**Review rozwiązania:** `bmad-review`, lensy adversarial i edge-case-hunter, na `git show --remerge-diff 2d7221ce`. Powód: plik z konfliktu leży poza `_bmad-output/`. W samym rozwiązaniu nie ma błędu. Edge-case-hunter: 0 znalezisk. Adversarial: 5 znalezisk o treści testów (lens oczekuje co najmniej 10). Wszystkie poprawione w `d37d8b4c`:

- `[patch]` A1: warunek `width < 48` przechodził też dla ikony o szerokości 0 — test wymaga teraz szerokości większej od 0.
- `[patch]` A2: test nie sprawdzał, która to ikona — test wymaga `['language', 'chevron_right']`.
- `[patch]` A3: `.tile__name` jest też na kafelku z ikoną — test sprawdza `.tile__mark` i brak `.tile__icon`.
- `[patch]` A4: `settle('.tile--focused')` był spełniony przed nowym snapshotem — test czeka na `.tile--focused:only-child`.
- `[patch]` A5: nagłówek pliku nie wymieniał ticketów 2.1 i 2.9 — dopisane.

**Komendy.** Trzy zestawy testów biegły raz, w jednym procesie PowerShell, pod mutexem bramki. Logi: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs`. Czerwonych testów nie ma.

| Komenda | Commit | Kod | Wynik | Log |
| --- | --- | --- | --- | --- |
| `npm ci` w `web/` | 2d7221ce | 0 | — | `2.1-dev-2-npmci.log` |
| `npm run contracts` w `web/` | 2d7221ce | 0 | — | `2.1-dev-2-web-contracts.log` |
| `npm run build:shell` w `web/` | 2d7221ce | 0 | razem z `typecheck` | `2.1-dev-2-web-build-shell.log` |
| `git diff --stat 0cdbc89a4403f65d760f158a65a253213f5e2baf -- web/page/drivers web/page/runtime` | 2d7221ce | 0 | brak zmian | — |
| `dotnet test --filter "Category!=Desktop"` | d37d8b4c | 0 | 7017/7017, 137 s | `2.1-dev-2-test-1.log` |
| `npm run build:shell` w `web/` | d37d8b4c | 0 | razem z `typecheck` | `2.1-dev-2-web-build-shell-2.log` |
| `npm test` w `web/` | d37d8b4c | 0 | 2635/2635 | `2.1-dev-2-test-2.log` |
| `npm run test:edge` w `web/` | d37d8b4c | 0 | 150/150, Edge headless | `2.1-dev-2-test-3.log` |

Pełnej bramki `tools/run-gates.ps1` ta próba nie uruchomiła: uruchomi ją Epic Lead przed scaleniem. `GATE PASS` z etapu dev (`bb190459`) nie obejmuje tego scalenia. Punkty żywe: `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built

Etap dev na maszynie ALDER. Commity: `4d399f2d` (triage), `bb190459` (kod).

**Zmiana.** Wpis `website` w `ownApps` z `preferences.json` daje kafelek. Strona ma własny profil Edge i wolny port CDP z zakresu 9220–9239. Dostaje strzałki, OK, litery i kursor. Nie ma sterownika, skryptu ani mostu. Wstecz idzie po historii przeglądarki, a na pierwszej stronie i po 500 ms bez odpowiedzi daje ekran główny. Log ma tylko `appId`.

**Pliki.**

- `src/MediaStation.Core/Config/`: nowe `WebsiteAddress.cs` i `AppRegistry.cs`; odczyt `ownApps` i typ `WebsiteApp`.
- `src/MediaStation.Core/{Contracts,Input,Orchestrator,Ports,Strings}`: typ `website`, `NavigateBack`, reguły klawiszy, pada i Wstecz, napisy pl i en.
- `src/MediaStation.App/Hosts/Browser/`: nowe `BrowserHost.Website.cs` i `CdpMethods.cs`; ścieżka strony bez skryptu i bindingu; `CdpSession` odrzuca metodę spoza listy typu.
- `src/MediaStation.App/` (reszta): rejestr, wybór hosta (`HostSelection.BrowserApps`), ikony, router komend.
- `tests/MediaStation.Core.Tests/`: nowe testy adresu, rejestru, Orchestratora, hosta, list metod i regresji `web`.
- `web/`: typ `website` w Shellu (`bridge.ts`, `SettingsScreen.tsx`), harness i test L3 strony.
- Architektura: AD-1, AD-5, AD-6, AD-8, AD-24, AD-26, AD-31.

**Review** (thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment): 31 znalezisk, high 0, medium 2, low 17, false 12. Wiersze są w `## Review Triage Log`.

- Poprawki: 1 wpis `medium` (VG1, IA-a: filtr hosta przeglądarki ma test) i 4 wpisy `low` (B5+B6: granice w AD-31; B7+VG3+IA-b: tytuł testu L3; B8: `dropInitScript` w `openWebsite`; B13: nagłówek w AD-5).
- Odroczone: brak.
- Odrzucone `false`: B1, E3 (pad nie steruje stroną z założenia), B4, E7 (limit dotyczy adresu z pliku), B10 (strażniki są wyżej), B12 (literały regresji są celem), IA-c–IA-h (brak złego skutku).
- Odrzucone `low`: B2, E1, VG2 (wybudzenie nie odnawia sesji strony, a loopback łączy się sam), B3, E6 (wysłanego kroku nie da się cofnąć), B9 (wspólne gałęzie bez reguły `website`), B11 (wąski wyścig portu), E2 (adopcja poza zakresem), E4 (przyjęte w planie), E5 (okno `beforeunload` obsługuje użytkownik).

**Follow-up review:** `false`. Poprawione: 1 wpis `medium`, 4 wpisy `low`, 0 `high`.

**Weryfikacja** (`## Verification`): na `bb190459` `dotnet test` 7017/7017, `npm test` 2629/2629, `npm run test:edge` 148/148, bramka `GATE PASS` (kod 0, 2160 s). Punkty żywe: `not-applicable`, `live checks off`.

**Ryzyka.**

- Prawdziwych stron i UM760 nikt nie sprawdził.
- Po wybudzeniu `RenewSession` idzie tylko do `web`. Ścieżka `website` w `BrowserHost.Renew` jest nieosiągalna.
- Do czasu adopcji restart MediaStation zostawia Edge ze stroną: kafelek daje „Nie odpowiada”, a dźwięk strony może wrócić. Plan przyjął to, bo wpis powstaje ręcznie. Formularz dodawania strony (ticket 2.2) usuwa ten argument, jeśli wejdzie przed adopcją.
- Strona, która po Wstecz sama przekierowuje dalej, wraca na to samo miejsce. Działa Home.
