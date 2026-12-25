---
title: 'Użytkownik dodaje stronę WWW z adresem wpisanym z pilota'
type: feature
ticket: '2'
created: '2026-12-25'
status: in-review
baseline_revision: '52d301c8f7e9c30d4d8054aa34e97fcea4481e1e'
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
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-text-entry.html
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** E02-REQ-01, E02-REQ-02, E02-REQ-03, E02-REQ-10, E02-REQ-12, E02-REQ-22, OKR-1, INV-1, INV-2, INV-5

**Problem:** Kafelek strony WWW powstaje dziś tylko przez ręczny wpis w `preferences.json` i restart MediaStation. Domownik na kanapie nie może go dodać pilotem ani zmienić jego adresu.

**Approach:** Sekcja Kafelki dostaje wiersz „Dodaj kafelek”, podstronę rodzaju i formularz strony WWW z polem adresu i rzędem znaków adresu na klawiaturze. Core sprawdza adres, zapisuje wpis w `ownApps` i rozsyła nowy rejestr aplikacji komendą `SetAppRegistry`, więc kafelek działa bez restartu. Strona kafelka dostaje wiersz „Adres strony”.

## Boundaries & Constraints

**Always:**
- INV-1, INV-2, INV-5. Reguły AD-24, AD-25, AD-26, AD-27 i AD-31 z `master` obowiązują bez zmian.
- Core jest jedynym miejscem reguły adresu, nazwy z adresu i identyfikatora. Shell nie sprawdza adresu i nie zgaduje `appId`.
- Pole, które tylko sprawdza wartość (`siteAddress` zawsze, `tileTitle` bez `appId`), nigdy nie daje zapisu.
- Adres i nazwa są prywatne. Nie ma ich w logu, w `ToString()` ani w tekście błędu. Log ma najwyżej ich długość.
- Rejestr aplikacji jest stanem Orchestratora. Hosty i CommandRouter znają aplikacje tylko z `SetAppRegistry`.
- Pola imienia i nazwy istniejącego kafelka, kolejność starych kafelków oraz komendy do Netflixa zostają takie same.
- Każdy nowy tekst jest w obu słownikach. `hitl` zostaje `false`. Testy .NET idą tylko z filtrem `Category!=Desktop`.

**Never:**
- Adopcja działającej strony po restarcie, skrypt strony i klawiatura ekranowa nad stroną (2.3).
- Zmiana zakładki istniejącego kafelka, usuwanie, pole `own`, `removedProfiles` (2.4).
- Chip „Niedostępne” i `edgeMissing` (2.5).
- Wiersz „Program Windows”, `programs`, `addProgram`, `setProgram`, `programName`, obrazki kafelków (2.6); programy ze Sklepu (2.7).
- Nowe okna strony (2.8); ostrzeżenie o administratorze (2.10).
- Wiersz „Gra z Moonlight”, wpisy wewnętrzne `link` i `moonlight-session` (epic-hosty-moonlight).
- Zmiany w `web/page/drivers/`, `web/page/runtime/`, `apps.json` i w sterowniku albo manifeście Netflixa.
- Żywe checki, sondy, start aplikacji, Edge z oknem, konto Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E02-REQ-02 | Adres bez schematu | `przyklad.pl` | `url` = `https://przyklad.pl` | Brak |
| E02-REQ-02 | Adres ze schematem | `http://a.pl`, `https://a.pl/x?q=1` | `url` bez zmiany | Brak |
| E02-REQ-02 | Port bez schematu | `nas.local:8080`, `nas.local:8080/x` | `https://nas.local:8080`, `https://nas.local:8080/x` | Brak |
| E02-REQ-02 | Spacje na końcach | ` przyklad.pl ` | Jak `przyklad.pl` | Brak |
| E02-REQ-02 | Drugie sprawdzenie | Każdy przyjęty `url`, także z 2048 znakami | Ten sam `url` | Brak |
| E02-REQ-02 | Zły adres | Pusty tekst, `przyklad pl`, `ftp://a`, `mailto:a`, `http:/a`, `https:przyklad.pl`, `https://u:p@a.pl`, `u@a.pl` | `textResult{ ok: false, errorCode: invalidAddress }` bez `url`; tekst i klawiatura zostają | „To nie wygląda na adres. Przykład: przyklad.pl” w miejscu nazwy pola |
| E02-REQ-02 | Limit adresu | 2048 i 2049 znaków UTF-16, licząc dopisane `https://` | Przyjęty; `invalidAddress` | Tekst adresu, nie tekst długości |
| E02-REQ-02 | Nazwa nowego kafelka | `tileTitle` bez `appId`: 0, 40 i 41 elementów tekstu | `accepted` bez zapisu; `accepted` bez zapisu; `textTooLong` | Klawiatura zostaje |
| E02-REQ-02 | Zły cel pola | `tileTitle` albo `siteAddress` z nieznanym `appId`; `siteAddress` z `appId` Netflixa | Intent pominięty z powodem `unknownApp` | Klawiatura się nie otwiera |
| E02-REQ-02 | `length` | 12 z formularza; brak; -1; `userName` albo `tileTitle` z `appId` | `OskTarget.length`: 12; 0; 0; wartość z Core | Brak |
| E02-REQ-01 | Dodanie | `addWebsite{ url, title: "Kino", category: audio }` | Jeden zapis; potem w jednym kroku `SetAppRegistry`, snapshot z kafelkiem na końcu Audio, `settings` i `settingResult{ ok, args.appId }` | Brak |
| E02-REQ-01 | Kolizja identyfikatora | Generator daje zajęty identyfikator, potem wolny | Wpis ma wolny identyfikator `site-<8 hex>` | Brak |
| E02-REQ-01 | Pusta nazwa | `title` pusty albo same spacje | Zapisana nazwa z adresu | Brak |
| E02-REQ-01 | Długi host | Host ponad 40 elementów tekstu | Najwyżej 40 elementów, tyle samo co w `suggestedTitle` | Brak |
| E02-REQ-01 | Złe `addWebsite` | Zły `url`; `title` z 41 elementami | `settingResult{ ok: false }` z `invalidAddress`; z `textTooLong` | Bez zapisu i bez `appId` |
| E02-REQ-01 | Nieudany zapis | `CommandFailed{ PreferencesWriteFailed }` po `addWebsite` | Brak kafelka, brak `SetAppRegistry`, wynik bez `appId` | Formularz zostaje z wartościami, linia błędu w nagłówku |
| E02-REQ-01 | Wyjście z formularza | Zakładka Audio, potem Wstecz albo Home | Żaden Intent; nowy formularz jest pusty z zakładką Video | Brak |
| E02-REQ-01 | Wynik po wyjściu | `settingResult` przychodzi po Wstecz z formularza | Tylko linia „Zapisano”; strona kafelka się nie otwiera | Brak |
| E02-REQ-01 | Wynik z obcym `appId` | `args.appId` nie ma w ostatnich `settings` | Sekcja Kafelki z linią „Zapisano” | Brak |
| E02-REQ-01 | Nieznana aplikacja | `StartApp` z `appId` spoza rejestru | `CommandFailed{ AppNotRegistered }` z tym samym `cmdId` | `warn` z `appId` |
| E02-REQ-03 | Znany serwis | `netflix.com`, `https://www.netflix.com/browse` | `knownService: "netflix"` i `suggestedTitle` | Brak |
| E02-REQ-03 | Bez rozpoznania | Zwykły adres; adres Netflixa bez kafelka `web` w rejestrze; zły manifest | Bez `knownService`, bez dialogu | Zły manifest: `warn` przy starcie |
| E02-REQ-03 | Zgoda | „mimo to”, potem inny adres tego serwisu; inny znany serwis; nowy formularz | Bez dialogu; dialog; dialog | Brak |
| E02-REQ-03 | Anuluj | „Anuluj” albo Wstecz w dialogu, potem „Dodaj kafelek” | Adres w polu, fokus na „Adres strony”; potem dialog jeszcze raz | Brak |
| E02-REQ-12 | Nowy adres | Dobry adres na stronie kafelka, także adres Netflixa | `accepted` bez zapisu, potem jeden `setWebsiteUrl`, jeden zapis i jeden `settingResult`; nazwa zostaje; bez dialogu | Brak |
| E02-REQ-12 | Działająca strona | `setWebsiteUrl` dla kafelka w tle | Okno działa dalej; następny start otwiera nowy adres | Brak |
| E02-REQ-12 | Nieudany zapis adresu | `CommandFailed{ PreferencesWriteFailed }` | Wiersz ma poprzedni adres | „Nie udało się zapisać. Spróbuj jeszcze raz.” |
| E02-REQ-12 | Zły cel zapisu | `setWebsiteUrl` z nieznanym `appId` albo z `appId` Netflixa; ze złym `url` | `unknownTile`; `invalidAddress` | Bez zapisu |
| E02-REQ-10 | Prywatność | Adres i nazwa ze znacznikiem: „Gotowe”, `addWebsite`, `setWebsiteUrl`, `settings`, zły payload, nieudane wysłanie `settings` | Żaden wpis logu nie ma znacznika | Odrzucony payload: wpis bez treści |

</intent-contract>

## Code Map

**Core, reguły i zapis**
- `src/MediaStation.Core/Config/WebsiteAddress.cs` -- jedyna reguła adresu. `TryParse` zwraca dziś `Uri.AbsoluteUri`; ta postać może być dłuższa niż tekst i dopisuje `/`.
- `src/MediaStation.Core/Config/TextFieldRules.cs` -- limity i długość w elementach tekstu; `Limit` rzuca dla nieznanego pola.
- `src/MediaStation.Core/Config/Preferences.cs` -- `OwnApps` (`[JsonIgnore]`), unia `PreferenceChange` (linie 105-112).
- `src/MediaStation.Core/Config/PreferencesReader.cs` -- czyta `ownApps` i używa `WebsiteAddress.TryParse`.
- `src/MediaStation.Core/Config/SettingsReducer.cs` -- stosuje jedną zmianę do obiektu JSON; pomocnik `Object` zastępuje brakującą albo złą wartość.
- `src/MediaStation.Core/Config/DriverManifest.cs` -- `Parse(json, service)` i `IsAppDocument(url)`, czyli dopasowanie adresu do `matches`.
- `AppRegistry.Compose`, `WebsiteApp`, `AppsConfig` w `src/MediaStation.Core/Config/` -- skład rejestru; przy tym samym `id` wygrywa `apps.json`.

**Core, kontrakt i Orchestrator**
- `src/MediaStation.Core/Contracts/OskCommands.cs` (`OskTextField`, `OskTarget`), `TextFieldMessages.cs` (`TextResult`, `OpenTextField`), `ShellSettings.cs` (`SettingsTile`, `SettingChange`, `SettingErrorCode`, `SettingResult`), `Messages.cs` (`ErrorCode`), `MessageTypes.cs` (lista typów).
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs:227` -- konstruktor buduje `_apps` i `_appsById` z configu przez `Describe`.
- `Orchestrator.Startup.cs:20` -- kroki startu: routing, sondy, `SetLanguage(0, …)`.
- `Orchestrator.TextField.cs` -- `OnOpenTextField`, `OnCommitText`, `Accept`, `FailField`, `TextCommitOutcome`.
- `Orchestrator.Settings.cs` -- `OnChangeSetting`, `Write`, `_settingWrites`, `Answer`, `Failure`, `SettingsState`.
- `Orchestrator.Preferences.cs` -- `OnPreferencesChanged`: jedyny moment, w którym zmienia się `_preferences`.
- `Orchestrator.Failures.cs:18` -- `CommandFailed` z `_pendingStarts` prowadzi do `Failed`; nieznany `cmdId` nic nie robi.

**App**
- `src/MediaStation.App/Orchestrator/CommandRouter.cs` -- `_appTypes` z konstruktora; `TryGetHost` daje dziś tylko `warn commandForUnknownApp`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.cs:88,178` i części `.Launch.cs:22`, `.Probe.cs:71`, `.Renew.cs:34`, `.Website.cs:38`, `.Cdp.cs:197`, `.PageMessages.cs:26` -- odczyty `_apps`. Dwa ostatnie rozróżniają `website` i `web` przez rejestr, więc brak wpisu dałby zachowanie `web`.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs:70,119,150,317,334`, `Hosts/Native/NativeAppHost.cs:40,71,94,152`, `Hosts/ProcessAppHost.cs`, `Hosts/MissingHostPort.cs` -- pozostałe hosty.
- `src/MediaStation.App/Hosts/HostSelection.cs` -- `CreateOrchestrator`, `BrowserApps`, `BuildHosts` (`web` i `website` mają jeden BrowserHost).
- `src/MediaStation.Core/Ports/Ports.cs` -- `IAppHostPort`; w testach ma go siedem fałszywych hostów.
- `src/MediaStation.App/CompositionRoot.cs` -- pętla i mapa typów (ok. 379-395), fabryki hostów (653-729), `StartSmoke` (282) tworzy host bez Orchestratora.
- `src/MediaStation.App/Shell/ShellMessageGate.cs` -- `changeSetting` nie ma trybu `quiet`, więc odrzucony payload trafia do logu z tekstem wyjątku.
- `src/MediaStation.App/Shell/OskPanelModel.cs`, `OskPanelController.cs:122`, `OskWindow.xaml.cs:457-515`, `Platform/Window/WindowOskPort.cs:474-491` -- dodatkowy rząd istnieje tylko jako `Name`, a port wybiera go dla każdego pola Shella.

**Shell**
- `web/shell/src/settingsNav.ts` -- reducer: `view`, `row`, `edit`, `pending`, `openField`, `commit`, `textAnswer`, `applyTextMessage`, `applySettingResult`.
- `web/shell/src/SettingsScreen.tsx`, `Dialog.tsx`, `SettingRow.tsx`, `TextRow.tsx`, `layout.ts` (`listOffset`, `fieldShift`), `tokens.css` (`.pane--wide`, `.pane-note`).
- `web/shell/src/textField.ts` (`TEXT_LIMITS`), `bridge.ts` (strażnicy i `sendFocusIntent`), `focus.ts` (`ClickTarget`), `App.tsx:70` (woła `applySettingResult` bez `settings`).
- `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- słowniki.

**Testy**
- .NET, `tests/MediaStation.Core.Tests/`: `WebsiteAddressTests` (asercje postaci kanonicznej), `OwnAppsTests`, `OrchestratorTextFieldTests`, `OrchestratorSettingsTests`, `CoreMessageContractTests`, `SchemaExportTests`, `CommandRouterTests`, `BrowserHostTests.Support.cs` (jedno miejsce konstruktora hosta), `MoonlightHostTests`, `NativeAppHostTests`, `SmokeModeTests`, `TextFieldPrivacyTests`, `ShellSettingsBridgeTests`, `WebsiteRegressionTests`, `OskPanelTests`, `WindowOskPortTests`; `tests/MediaStation.App.Tests/OskPanelImageTests.cs`.
- Web: `settingsNav.test.ts`, `SettingsScreen.test.tsx`, `bridge.test.ts`, `layout.test.ts` w `web/shell/src/`; `web/page/edge/shell-settings.edge.test.ts` (zrzuty do `artifacts/l3-settings/`).

## Tasks & Acceptance

**Execution:**

*Core: reguły i zapis*
- [ ] `src/MediaStation.Core/Config/WebsiteAddress.cs` -- `TryParse` zwraca przyjęty tekst bez zmiany. Dodaj `Accept(typed)`: dopisuje `https://`, gdy tekst nie zaczyna się od `http://` albo `https://`, i odrzuca inny jawny schemat. Dodaj `TitleOf(url)`: nazwa hosta ucięta do 40 elementów tekstu -- jedna reguła dla pola, `addWebsite`, `setWebsiteUrl` i pliku.
- [ ] `src/MediaStation.Core/Config/TextFieldRules.cs` -- limit pola `SiteAddress` = `WebsiteAddress.MaxLength` -- panel i kontrakt pytają o limit każdego pola.
- [ ] `src/MediaStation.Core/Config/Preferences.cs`, `SettingsReducer.cs` -- `OwnWebsitePreference(AppId, Category, Title, Url)` dopisuje wpis na końcu `ownApps`; `WebsiteUrlPreference(AppId, Url)` zmienia tylko `url` wpisu z tym `id`. Brak listy albo zła wartość daje nową listę. Inne wpisy i nieznane pola zostają. `ToString()` podaje długości.
- [ ] `src/MediaStation.Core/Config/KnownServices.cs` (nowy) -- czysta funkcja: adres, rejestr i manifesty serwisów dają `appId` pierwszego kafelka `web`, którego manifest pasuje, albo `null`.

*Core: kontrakt*
- [ ] `src/MediaStation.Core/Contracts/OskCommands.cs`, `TextFieldMessages.cs`, `ShellSettings.cs`, `Messages.cs`, `MessageTypes.cs` -- `OskTextField.SiteAddress`; `OpenTextField.Length` (`int?`, pomijane); `TextResult.Url`, `SuggestedTitle`, `KnownService` (jawne `null`, jak `errorCode`); `SettingsTile.Url` (jawne `null` poza `website`); `AddWebsite(Url, Title, Category)` jako `addWebsite` i `SetWebsiteUrl(AppId, Url)` jako `setWebsiteUrl`; `SettingErrorCode.InvalidAddress`; `ErrorCode.AppNotRegistered`; `SetAppRegistry(CmdId)` z `[JsonIgnore] Entries`. Każdy rekord z adresem albo nazwą ma `ToString()` z długościami.

*Core: Orchestrator*
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.cs`, `Orchestrator.Startup.cs` -- rejestr z wymiennymi wpisami: `AppState` bierze nazwę, zakładkę i adres z bieżącego wpisu, a stan cyklu życia zostaje. Konstruktor dostaje opcjonalnie manifesty serwisów i generator identyfikatora. Start wysyła `SetAppRegistry(0)` przed pierwszą sondą; ekran błędu configu go nie wysyła.
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.TextField.cs` -- otwarcie `siteAddress` i `tileTitle` bez `appId` z `length` z Intentu; `siteAddress` z `appId` tylko dla kafelka `website`, z długością z Core. `OnCommitText` ma przed drogą zapisu gałąź „tylko sprawdza”: przyjęcie przez `Accept` z polami wyniku albo powrót do `Typing` z `invalidAddress` lub `textTooLong`. Nowe wartości `TextCommitOutcome`: `Checked`, `InvalidAddress`.
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.Settings.cs` -- `addWebsite`: drugie sprawdzenie adresu i nazwy, nazwa z adresu dla pustej, identyfikator wolny w rejestrze i w trwających zapisach, jeden zapis, bez odmowy dla znanego serwisu. `setWebsiteUrl`: `unknownTile`, `invalidAddress`, ten sam adres bez trwającego zapisu daje `ok` bez zapisu. `SettingsState()` podaje `url`.
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.Preferences.cs` -- po `PreferencesChanged` złóż rejestr od nowa. Gdy wpisy się różnią, `SetAppRegistry` jest pierwszą komendą kroku, a snapshot i `settings` idą zawsze. Udany `addWebsite` ma `args.appId`. Wpis usunięty ręcznie z pliku zostaje w rejestrze do następnego startu.

*App*
- [ ] `src/MediaStation.Core/Ports/Ports.cs` (`IAppHostPort`) i hosty w `src/MediaStation.App/Hosts/` (`BrowserHost*`, `ProcessAppHost`, `MoonlightHost`, `NativeAppHost`, `MissingHostPort`) -- metoda `SetRegistry(SetAppRegistry)`. Host podmienia jedną referencją (`volatile`) niezmienny słownik swoich typów; konstruktory nie biorą już listy aplikacji. `StartApp` dla nieznanego `appId` daje `AppNotRegistered`.
- [ ] `src/MediaStation.App/Hosts/Browser/BrowserHost.Session.cs`, `.Cdp.cs`, `.PageMessages.cs`, `.Website.cs` -- sesja pamięta, czy jest stroną WWW, i oba miejsca czytają to z sesji. `Page.navigate` dostaje `new Uri(app.Url).AbsoluteUri`, czyli ten sam argument co dziś.
- [ ] `src/MediaStation.App/Orchestrator/CommandRouter.cs` -- mapa typów pochodzi z `SetAppRegistry`, a komenda idzie do każdego różnego hosta raz. Nieznany `appId` daje `warn commandForUnknownApp` i `CommandFailed{ AppNotRegistered }`.
- [ ] `src/MediaStation.App/CompositionRoot.cs`, `Hosts/HostSelection.cs` -- usuń budowę słowników z configu. Przeczytaj `page/drivers/<service>/manifest.json` dla każdego serwisu `web` i podaj manifesty Orchestratorowi; brak albo zły manifest daje `warn`. Tryb `--smoke` daje hostowi rejestr wprost przed startem.
- [ ] `src/MediaStation.App/Shell/ShellMessageGate.cs` -- `changeSetting` w trybie `quiet`, jak `commitText` -- odrzucony payload ma teraz adres i nazwę.
- [ ] `src/MediaStation.App/Shell/OskPanelModel.cs`, `OskPanelController.cs`, `OskWindow.xaml.cs`, `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- `OskExtraRow.Address`: dziewięć klawiszy `Symbol` zależnych od języka. `OskView` niesie listę klawiszy rzędu, a okno buduje rząd z tej listy i używa istniejących wizualizacji ponownie. `Aa` i licznik długości działają tylko dla `Name`. Port pamięta język z `SetLanguage` i wybiera `Address` dla `SiteAddress`.

*Shell*
- [ ] `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- teksty: „Dodaj kafelek”, „Nowa strona WWW”, „Adres strony”, „Zakładka”, błąd adresu, zdanie o kursorze i dialog znanego serwisu, dosłownie z „Voice and Tone” EXPERIENCE. Wiersz „Strona WWW” i pole „Nazwa” używają istniejących kluczy.
- [ ] `web/shell/src/bridge.ts`, `textField.ts` -- strażnicy nowych pól, limit `siteAddress` 2048, `length` w `openTextField`. Ostrzeżenie o złym `settings` nie wypisuje payloadu.
- [ ] `web/shell/src/settingsNav.ts`, `focus.ts`, `App.tsx` -- `row: null` znaczy „Dodaj kafelek”; widoki `addKind` i `website`; stan formularza `{ url, title, ownTitle, category, row, suggestedTitle, knownService, consents, changeId }`; dialogi `knownService` i `tab`; wiersz `address` na stronie kafelka `website` po „Zmień kolejność”; `setWebsiteUrl` po `textClose{ accepted }`. `applySettingResult` dostaje ostatnie `settings` i otwiera stronę nowego kafelka.
- [ ] `web/shell/src/SettingsScreen.tsx`, `layout.ts`, `tokens.css` -- wiersz „Dodaj kafelek”, podstrona rodzaju, formularz z `pane-note`, dialogi, wiersz „Adres strony” z wielokropkiem dla długiego adresu. `listOffset` liczy wysokość pierwszego wiersza.

*Testy i dokumenty*
- [ ] Testy .NET z listy w Code Map -- każdy wiersz macierzy. `WebsiteAddressTests` i `OwnAppsTests` sprawdzają tekst bez zmiany; test `Page.navigate` pilnuje postaci kanonicznej. Dodaj pomocnik testowy, który daje hostowi rejestr. Jeden test porównuje komendy startu, Home i zamknięcia Netflixa przed dodaniem strony i po nim.
- [ ] `tests/MediaStation.Core.Tests/TextFieldPrivacyTests.cs`, `CoreMessageContractTests.cs` -- bieg z adresem i nazwą ze znacznikiem obejmuje ostatni wiersz macierzy. Test refleksji: każde pole tekstowe z adresem albo nazwą w nowych rekordach jest na jawnej liście wyjątków, a `ToString()` rekordu go nie zawiera.
- [ ] `tests/MediaStation.App.Tests/OskPanelImageTests.cs` -- rząd adresu `pl` i `en` w skalach 1, 1,5 i 3: dziewięć klawiszy, każdy tekst mieści się w klawiszu, wysokość panelu 416 -- obrazy `artifacts/osk-panel/address-row-<pl|en>-<skala>x.png`.
- [ ] `web/shell/src/*.test.ts(x)`, `web/page/edge/shell-settings.edge.test.ts` -- testy reducera i widoku dla macierzy; L3: droga od „Dodaj kafelek” do strony nowego kafelka, zły adres, trzy odpowiedzi dialogu i Wstecz. Popraw kroki starych testów, bo pierwszym wierszem jest „Dodaj kafelek”. Zrzuty `artifacts/l3-settings/<pl|en>-<ekran>-<skala>.png` dla ekranów `add-kind`, `website-address`, `website-form`, `website-error`, `website-known`, `website-tab`, `website-tile`.
- [ ] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- oznacz `[zbudowane, ticket 2.2, <data> (auto)]` w AD-24 (zapis `ownApps`), AD-25 (`SetAppRegistry`, `AppNotRegistered`, dodanie i adres), AD-26 (`url`, `addWebsite`, `setWebsiteUrl`, `args.appId`, pola `textResult`), AD-27 (`siteAddress`, pola tylko sprawdzające, formularz, rząd `address`, prywatność) i AD-31 (adres serwisu ze sterownikiem). Popraw zdania po tickecie 2.1, które mówią, że wpis powstaje tylko ręcznie.

**Acceptance Criteria:**
- **E02-REQ-01-A:** WHEN użytkownik wejdzie do panelu sekcji Kafelki, Shell shall postawić fokus na pierwszym wierszu „Dodaj kafelek”.
- **E02-REQ-01-B:** WHEN użytkownik wybierze „Dodaj kafelek”, a potem „Strona WWW”, Shell shall pokazać formularz „Nowa strona WWW” i wysłać jedno `openTextField{ siteAddress, length: 0 }`.
- **E02-REQ-01-C:** Shell shall pokazywać pod wierszami formularza zdanie o kursorze i zakładkę Video jako wartość początkową.
- **E02-REQ-01-D:** WHEN `addWebsite` się uda, Orchestrator shall wysłać `SetAppRegistry` przed każdą komendą do nowego `appId` i dać kafelek w snapshocie bez restartu.
- **E02-REQ-01-E:** WHEN wynik `addWebsite` przyjdzie do otwartego formularza, Shell shall otworzyć stronę nowego kafelka z linią „Zapisano”.
- **E02-REQ-01-F:** WHEN użytkownik naciśnie Wstecz na stronie nowego kafelka, Shell shall postawić fokus na wierszu tego kafelka w sekcji Kafelki.
- **E02-REQ-01-G:** IF komenda aplikacji ma `appId` spoza rejestru, THEN MediaStation shall odpowiedzieć `CommandFailed{ AppNotRegistered }`.
- **E02-REQ-01-H:** WHERE pole to adres strony, klawiatura shall pokazać `.` `/` `-` `:` `?` `=` `&` `.pl` `.com` po polsku, a po angielsku `.com` `.net` na końcu.
- **E02-REQ-02-A:** WHEN adres jest poprawny, Core shall zwrócić `url` i `suggestedTitle` bez zapisu, a Shell shall postawić fokus na „Dodaj kafelek”.
- **E02-REQ-02-B:** IF adres jest zły, THEN MediaStation shall zostawić tekst i klawiaturę i pokazać błąd adresu w miejscu nazwy pola.
- **E02-REQ-02-C:** WHILE użytkownik ma w formularzu własną nazwę, Shell shall zostawić ją po przyjęciu nowego adresu.
- **E02-REQ-03-A:** WHEN przyjęty adres ma `knownService` bez zgody, Shell shall po `textClose` pokazać dialog z fokusem na „Pokaż wbudowany kafelek”.
- **E02-REQ-03-B:** WHEN użytkownik wybierze „Pokaż wbudowany kafelek”, Shell shall wysłać `setTileHidden{ hidden: false }` i otworzyć stronę tego kafelka, a Wstecz z niej shall prowadzić na jego wiersz w sekcji Kafelki.
- **E02-REQ-03-C:** WHEN użytkownik wybierze „Dodaj stronę mimo to”, Shell shall nie pytać o ten serwis do zamknięcia formularza.
- **E02-REQ-03-D:** WHEN użytkownik wybierze „Anuluj” albo Wstecz, Shell shall niczego nie wysłać i postawić fokus na „Adres strony”.
- **E02-REQ-12-A:** WHERE kafelek jest stroną WWW, strona kafelka shall mieć wiersz „Adres strony” z `settings.url`.
- **E02-REQ-12-B:** WHEN klawiatura tego adresu zamknie się z `accepted`, Shell shall wysłać jedno `setWebsiteUrl` z `url` z `textResult`, bez dialogu.
- **E02-REQ-12-C:** WHEN zapis adresu się uda, host shall otworzyć nowy adres przy następnym starcie.
- **E02-REQ-12-D:** IF zapis adresu się nie uda, THEN Shell shall pokazać poprzedni adres i linię błędu zapisu.
- **E02-REQ-10-A:** MediaStation shall nie zapisać w logu adresu ani nazwy z żadnego nowego komunikatu, także po błędzie.
- **E02-REQ-22-A:** Nowe ekrany shall mieć zrzuty w `pl` i `en` w skalach 1, 1,5 i 3, bez elementu poza ekranem.
- **INV-5-A:** WHEN strona zostanie dodana, MediaStation shall zachować kolejność starych kafelków i te same komendy do Netflixa.

## Implementation Notes

Etap dev, `2026-12-25`. Maszyna: **ALDER** (`$env:COMPUTERNAME` = `ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). `live_run` = false: bez live checków, sond, aplikacji i Edge z oknem.

**Przeczytane:** z architektury (ok. 750 KB) tylko AD-24, AD-25, AD-26, AD-27 i AD-31, a do tego sekcje EXPERIENCE i DESIGN o formularzu i klawiaturze oraz mockup z listy `context`. Reszty architektury ta sesja nie czytała.

**Decyzje, wszystkie `2026-12-25 (auto)`:**

- Port po nazwie hosta nie jest schematem (`nas.local:8080`); tę regułę ma tylko `WebsiteAddress.Accept`.
- Pola formularza wysyłają `length` w `openTextField`, bo Core nie zna treści niezapisanego formularza.
- Zatwierdzenie pola „tylko sprawdza” nie daje linii „Zapisano”.
- Formularz pomija OK, dopóki `addWebsite` nie ma wyniku.
- `SettingsTile.Url` nie ma wartości domyślnej, więc kontrakt TS ma `url: string | null`, a Shell odrzuca kafelek bez `url` (AD-26).
- `applySettingResult` otwiera stronę nowego kafelka tylko wtedy, gdy `appId` jest w ostatnim `settings`; inaczej pokazuje listę Kafelki z „Zapisano” (AD-26).
- `MoonlightHost` i `NativeAppHost` nie biorą już listy aplikacji w konstruktorze. `BrowserApps` zostaje tylko dla licznika w logu.

**Zmienione obszary:** Core (`Config/`, `Contracts/`, `Orchestrator/`, `Ports/`, `Strings/`, nowy `Config/KnownServices.cs`), App (`Hosts/`, `Orchestrator/CommandRouter.cs`, `CompositionRoot.cs`, `Shell/`, `Platform/Window/WindowOskPort.cs`), Shell (`web/shell/src/`), testy .NET (nowy `OrchestratorAddWebsiteTests.cs`), testy web i L3, znaczniki w architekturze.

**Niespodzianki:**

- `ConfigLoader` składa `ownApps` do rejestru, więc test Orchestratora musi użyć `AppRegistry.Compose`, żeby wpis z pliku był w rejestrze.
- Nowy pierwszy wiersz „Dodaj kafelek” zmienił kroki 30 starych testów Shella i testów L3.
- Przegląd własny po zielonych testach znalazł dwie luki wobec AD-26 (brak sprawdzenia `appId` w `settings` i kafelek bez `url` przyjęty przez most); obie są poprawione i mają testy.
- Test L3 wymaga `npm run build:page` (plik `web/page/dist/runtime.js`); `test:edge` robi to sam.

## Plan Change Log

## Review Triage Log

### 2026-12-25 — Review pass
- verdicts: 32 findings — high 4, medium 8, low 14, false 6, maybe-false 0
- findings:
  - `[medium]` `[patch]` (blind) `MoonlightHost.FailWith` pomija `errorCode`, więc nieznana aplikacja daje `Unexpected` — `FailWith` bierze teraz `errorCode`; test oczekuje `AppNotRegistered`.
  - `[high]` `[patch]` (blind) Rząd adresu po zmianie języka rzuca wyjątek: siedem równych klawiszy miało jeden obraz i dwa panele — okno ma jeden panel rzędu i wypełnia go od nowa; test STA `pl` → `en` → `pl` w jednym oknie.
  - `[medium]` `[patch]` (blind) Nietknięta nazwa z adresu staje się nazwą użytkownika — `formAnswer` porównuje z `suggestedName`; test Shella.
  - `[low]` `[reject]` (blind) Strona kafelka pokazuje stary adres w czasie zapisu — zapis pliku trwa milisekundy, a otwarcie pola i „Gotowe” trwa sekundy; nakładka oczekującej wartości dodaje stan.
  - `[low]` `[reject]` (blind) Długi adres ucina wielokropek, więc dwa długie adresy mogą wyglądać tak samo — plan wymaga wielokropka; pełny adres wymaga nowego układu wiersza.
  - `[low]` `[patch]` (blind) Komentarz w `bridge.ts` podaje E02-REQ-14 zamiast E02-REQ-10 — poprawiony.
  - `[false]` `[reject]` (blind) Ostrzeżenie o złej kopercie może zapisać adresy — w `src/` nic nie czyta konsoli WebView2 Shella, więc ten tekst nie trafia do logu MediaStation.
  - `[false]` `[reject]` (blind) Strażnik `textResult` jest luźniejszy niż kontrakt — wygenerowany `web/contracts/generated/text-result.ts` ma `url?`, `suggestedTitle?`, `knownService?`, a host wysyła jawne `null`.
  - `[low]` `[reject]` (blind) „Pokaż wbudowany kafelek” bierze pierwszy wpis `web` serwisu, także ukryty — wymaga dwóch kafelków jednego serwisu w ręcznie zmienionym `apps.json`; wybór po widoczności dodaje regułę.
  - `[low]` `[reject]` (blind) `quiet` w `changeSetting` ukrywa przyczynę odrzucenia każdego rodzaju — plan wymaga `quiet`; przyczyna potrzebna jest tylko przy błędzie kontraktu, a podział po rodzaju dodaje parsowanie.
  - `[low]` `[patch]` (blind) Ręczne przycięcie indeksu w `settingsNav.ts` powtarza `step()` — użyte `step()`.
  - `[high]` `[patch]` (edge) Równe `OskKey` w rzędzie `pl` i `en` dają `InvalidOperationException` — ta sama poprawka co wyżej.
  - `[medium]` `[patch]` (edge) `MoonlightHost` odpowiada `Unexpected` dla nieznanej aplikacji (E02-REQ-01-G) — ta sama poprawka co wyżej.
  - `[medium]` `[patch]` (edge) Nietknięta nazwa z adresu zostaje przy następnym adresie — ta sama poprawka co wyżej.
  - `[low]` `[reject]` (edge) Wpis skasowany ręcznie z pliku i zmiana jego adresu daje „Zapisano” bez zapisu — wymaga ręcznej zmiany pliku w czasie pracy; błąd zapisu z reducera dodaje nową ścieżkę.
  - `[false]` `[reject]` (edge) „Pokaż wbudowany kafelek” nie wysyła `setTileHidden` dla widocznego kafelka — kafelek jest już widoczny i Shell otwiera jego stronę, więc wymaganie jest spełnione; test pilnuje obu przypadków.
  - `[medium]` `[patch]` (verification-gap) Test Moonlight oczekuje starego kodu — asercja poprawiona razem z kodem.
  - `[high]` `[patch]` (verification-gap) Brak testu rzędu adresu w dwóch językach w jednym oknie — test dodany.
  - `[medium]` `[patch]` (verification-gap) Nic nie sprawdza, że `HostSelection.CreateOrchestrator` przekazuje manifesty — test w `OrchestratorAddWebsiteTests` buduje Orchestrator tą drogą.
  - `[low]` `[patch]` (verification-gap) Rejestr hosta w `--smoke` bez testu — asercja na źródle w `CompositionRootStartupOrderTests`.
  - `[low]` `[patch]` (verification-gap) Druga zmiana adresu w czasie zapisu bez testu — test dodany.
  - `[low]` `[patch]` (verification-gap) Pole adresu na stronie kafelka bez testu widoku i kliknięcia — dwa testy dodane.
  - `[medium]` `[patch]` (verification-gap, inne) `FailWith` ma nieużyty `errorCode` — ta sama poprawka co wyżej.
  - `[high]` `[patch]` (verification-gap, inne) `ExtraRowPanel` dodaje obraz klawisza do drugiego panelu — ta sama poprawka co wyżej.
  - `[medium]` `[patch]` (intent) Nietknięta nazwa z adresu staje się nazwą użytkownika — ta sama poprawka co wyżej.
  - `[low]` `[patch]` (intent) Nieudany zapis adresu na stronie kafelka bez testu Shella — test dodany.
  - `[low]` `[patch]` (intent) Koniec zakładki z kolejnością użytkownika tylko częściowo sprawdzony — test z zapisaną kolejnością.
  - `[low]` `[patch]` (intent) `length` przy polu `userName` bez testu — test dodany.
  - `[false]` `[reject]` (intent) Droga użytkownika sprawdzona tylko kawałkami — `Verify` biletu żąda właśnie tych warstw, a punkty żywe są `not-applicable`.
  - `[low]` `[patch]` (intent) Złe identyfikatory wymagań w komentarzach (`bridge.ts`, test Netflixa) — E02-REQ-10 i INV-5.
  - `[false]` `[reject]` (intent) Błąd „ponad 2048 znaków” widać tylko przy granicy — reguła Core działa, a pole Shella ma limit jak każde pole.
  - `[false]` `[reject]` (intent) Dodatkowa zmiana znaczników architektury — zadanie planu jej wymaga.

## Design Notes

Decyzje planu, wszystkie `2026-12-25 (auto)`:

- **Zakres:** zmiana adresu istniejącej strony (E02-REQ-12) zostaje w bilecie. Używa tej samej reguły adresu, tej samej gałęzi pola i tego samego `SetAppRegistry`, więc osobny bilet powtórzyłby testy.
- **Ryzyko:** `high` zamiast `medium` z biletu. `SetAppRegistry` zmienia konstruktory hostów i wszystkie komendy do Netflixa idą przez nowy rejestr.
- **Tekst adresu bez zmiany:** plik, `settings.url` i `textResult.url` mają przyjęty tekst. Postać kanoniczna dopisuje `/` i może przekroczyć 2048 znaków, więc drugie sprawdzenie dałoby inny wynik. Przeglądarka dostaje postać kanoniczną jak dotąd.
- **Jawny schemat:** początek `litery:` to schemat, chyba że po dwukropku stoi port (1-5 cyfr, a potem koniec albo `/`, `?`, `#`). Dlatego `nas.local:8080` jest adresem, a `mailto:a` nie.
- **Rejestr także przy starcie:** AD-25 zabrania hostom własnego słownika z configu, więc jest jedna droga. `cmdId` 0 przy starcie działa jak w `SetLanguage`: numery późniejszych komend się nie zmieniają.
- **`Entries` poza kontraktem JSON:** komenda zostaje w procesie, a wpisy mają adres. Wzorem jest `Preferences.OwnApps`.
- **`http://` Netflixa:** manifest ma tylko wzorce `https://`, więc `http://www.netflix.com` nie daje dialogu. Dialog to rada, a manifestu ten bilet nie zmienia.
- **„Dodaj kafelek” bez adresu:** OK otwiera pole adresu. Wiersz bez działania wymagałby nowego tekstu z powodem.
- **Zapis w toku:** od `addWebsite` do wyniku OK w formularzu nic nie robi. Wstecz i Home działają.
- **Wstecz w formularzu** wraca na podstronę rodzaju, a z niej do sekcji Kafelki na „Dodaj kafelek”.
- **Skasowana nazwa** nie jest własną nazwą, więc następny przyjęty adres znów ją podpowiada.
- **Restart:** MediaStation nie przejmuje działającej strony po restarcie do biletu 2.3. Ten limit jest już przyjęty i dotyczy teraz także stron dodanych z pilota.

Kolejność kroku po udanym dodaniu:

```
PreferencesChanged → SetAppRegistry → snapshot → settings → settingResult{ args.appId } → Shell otwiera stronę kafelka
```

## Verification

Maszyna planu: ALDER (płyta `B760 Pro RS/D4`). Dev zapisuje maszynę jeszcze raz. Etap planu nie uruchomił testów.

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: 0 błędów i 0 ostrzeżeń.
- `dotnet test --filter "Category!=Desktop"` -- expected: wszystkie testy przechodzą; pełne wyjście w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\2.2-dev-test-<k>.log`.
- `npm ci`, `npm run contracts`, `npm run build:shell`, `npm run typecheck`, `npm test`, `npm run test:edge` w `web/`, w tej kolejności -- expected: kod wyjścia 0; nowe zrzuty w `artifacts/l3-settings/`.
- `git diff --stat bd284255ab06b970555546954904f476bd875be2 -- web/page/drivers web/page/runtime` -- expected: brak zmian.
- `tools/run-gates.ps1 -Ref 2.2` w tle, z limitem co najmniej 60 min -- expected: wszystkie bramki zielone.

**Manual checks (if no CLI):**
- Obejrzyj zrzuty z `artifacts/l3-settings/` i `artifacts/osk-panel/`: tekst jest ostry i cały, jest jeden biały fokus, a pole stoi nad linią 610 px.

Live (not-applicable: live checks off):
- Pisanie adresu pilotem na UM760: `not-applicable`, powód `live checks off`; sprawdza to akceptacja epiki.
- Start dodanej strony w Edge z oknem i nowy adres po `setWebsiteUrl`: `not-applicable`, powód `live checks off`; dowodem są testy hosta z fałszywym CDP.
- Dialog na prawdziwym koncie Netflix: `not-applicable`, powód `live checks off`; dowodem są testy Core z manifestem z repo i L3.

## Auto Run Result

Status: ready-for-dev

- Etap planu skończony na ALDER (płyta `B760 Pro RS/D4`). Kodu i testów ten etap nie zmienił ani nie uruchomił.
- Plan obejmuje cały bilet, także zmianę adresu istniejącej strony (E02-REQ-12). Nowego biletu nie trzeba.
- Ryzyko podniesione z `medium` na `high`: `SetAppRegistry` zmienia drogę wszystkich komend aplikacji, także do Netflixa.
- Render skilla zatrzymał się na `[WinError 5]`; `tools/render-skill-retry.py` z tymi samymi argumentami przeszedł.
