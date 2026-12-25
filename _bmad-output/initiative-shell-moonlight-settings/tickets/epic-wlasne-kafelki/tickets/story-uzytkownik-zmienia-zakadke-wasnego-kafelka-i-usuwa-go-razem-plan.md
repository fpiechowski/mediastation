---
title: 'Użytkownik zmienia zakładkę własnego kafelka i usuwa go razem z profilem'
type: feature
ticket: '4'
created: '2026-12-25'
status: built
baseline_revision: 'dbde883bcccb6b8599c0c9f1c44a4c275e5773d9'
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
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-settings-tiles.html
warnings: []
deferred:
  - summary: >-
      DW-NEW-2.4-1: folder profilu z plikiem tylko do odczytu może nie dać się skasować.
    evidence: |-
      Directory.Delete(recursive: true) na Windows daje UnauthorizedAccessException dla pliku z atrybutem ReadOnly. Nie wiadomo, czy profil Edge ma takie pliki.
      Rozstrzyga: na UM760 policzyć pliki ReadOnly w profiles\site-… po użyciu zalogowanej strony.
    location: >-
      src/MediaStation.App/Config/RemovedProfileCleaner.cs (TryDelete)
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Traces:** E02-REQ-12, E02-REQ-13, E02-REQ-14, E02-REQ-22, OKR-1, INV-1, INV-5

**Problem:** Domownik może dodać stronę WWW, ale nie może przenieść jej do innej zakładki ani jej usunąć. Zalogowanie i dane strony zostają na dysku, aż ktoś ręcznie zmieni plik i skasuje folder.

**Approach:** Strona własnego kafelka dostaje wiersze „Zakładka” i „Usuń kafelek”. Usunięcie zamyka aplikację, zapisuje jeden zapis (wpis znika, `appId` trafia do `removedProfiles`) i wysyła `SetAppRegistry` bez wpisu. Store usuwa potem folder profilu, a nieudane usunięcie ponawia po gotowości przy następnym starcie.

## Boundaries & Constraints

**Always:**
- INV-1 (działa od razu), INV-5 (profil Netflixa zostaje). Reguły AD-24, AD-25, AD-26 i AD-27 z `master` obowiązują bez zmian.
- Orchestrator zmienia rejestr dopiero po `PreferencesChanged`. Nieudane zamknięcie albo nieudany zapis zostawia kafelek.
- Tylko `PreferencesStore` pisze `preferences.json`. Przed pierwszą gotowością nic nie zmienia się w `config\` ani w `profiles\`.
- Kasowanie folderu ma trzy warunki naraz: nazwa jest w `removedProfiles`, ma kształt `site-<8 hex>` małymi literami, a jej folder leży bezpośrednio w `profiles\`.
- Log i `ToString()` nie mają adresu ani nazwy kafelka. Zła wartość z `removedProfiles` nie trafia do logu; trafia tam tylko jej miejsce w pliku.
- Każdy nowy tekst jest w obu słownikach. `hitl` zostaje `false`. Testy .NET idą tylko z filtrem `Category!=Desktop`.

**Never:**
- Wiersze „Zakładka” i „Usuń kafelek” dla kafelka z `apps.json`.
- Chip „Niedostępne” i `edgeMissing` (2.5); wpis `native`, `programs`, `programName` (2.6); programy ze Sklepu (2.7); nowe okna strony i DW-601 (2.8); `elevated` (2.10).
- „Odepnij” dla gier (epic-hosty-moonlight).
- Cofnięcie usunięcia. Usuwanie z rejestru wpisu, który ktoś skasował ręcznie z pliku (zostaje do następnego startu, decyzja 2.2).
- Zmiany w `web/page/drivers/`, `web/page/runtime/`, `apps.json`, w sposobie zamykania w `BrowserHost` i w sterowniku Netflixa.
- Żywe checki, sondy, start aplikacji, Edge z oknem, konto Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E02-REQ-12 | Pole `own` | Kafelek `website` z `ownApps`; każdy kafelek z `apps.json` | `own: true`; `own: false` | Brak |
| E02-REQ-12 | `settings` bez `own` | Kafelek bez tego pola | Shell odrzuca komunikat | Ostrzeżenie bez treści |
| E02-REQ-12 | Inna zakładka | Strona z Video na Audio; Audio ma kolejność użytkownika albo jej nie ma | Jeden zapis; potem `SetAppRegistry`, snapshot i `settings`: kafelek jest ostatni w Audio, reszta stoi jak przedtem | Brak |
| E02-REQ-12 | Ta sama zakładka | `setTileCategory` z obecną zakładką, bez trwającego zapisu | `ok` bez zapisu | Brak |
| E02-REQ-12 | Powrót w czasie zapisu | Video → Audio, a przed odpowiedzią Audio → Video | Drugi zapis; kafelek kończy na końcu Video | Brak |
| E02-REQ-12 | Działająca strona | `setTileCategory` dla kafelka w tle | Okno działa dalej, stan zostaje | Brak |
| E02-REQ-12 | Nieudany zapis zakładki | `CommandFailed{ PreferencesWriteFailed }` | Kafelek zostaje na miejscu | `preferencesWriteFailed` |
| E02-REQ-12 | Zły cel | `setTileCategory` albo `removeTile` z nieznanym `appId` lub z kafelkiem z `apps.json`; wpis zniknął z pliku przed zapisem zakładki | `unknownTile` | Bez zapisu; w ostatnim przypadku bez „Zapisano” |
| E02-REQ-13 | Usunięcie bezczynnego | `NotRunning` albo `Unavailable` | Zapis od razu; po nim `SetAppRegistry` bez wpisu jest pierwszą komendą, potem snapshot, `settings` i `settingResult{ ok }` | Brak |
| E02-REQ-13 | Usunięcie działającego | `Background` albo `Failed`, żadna inna aplikacja nie jest aktywna | `StopApp`; po `ProcessExited` zapis; po zapisie rejestr | Brak |
| E02-REQ-13 | Zamykanie już trwa | `Stopping` bez restartu | Czeka na to samo zamknięcie, bez drugiego `StopApp` | Brak |
| E02-REQ-13 | Zamknięcie nieudane | Koniec czasu zamykania; `Starting`; `Foreground`; restart; inna aplikacja jest aktywna | Kafelek zostaje, bez zapisu | `appCloseFailed` z `args.name` |
| E02-REQ-13 | Nieudany zapis usunięcia | `CommandFailed{ PreferencesWriteFailed }` po zamknięciu | Kafelek zostaje i daje się uruchomić | `preferencesWriteFailed` |
| E02-REQ-13 | Drugie usunięcie | `removeTile` w czasie czekania albo zapisu | Jeden `StopApp` i jeden zapis; odpowiada na ostatni `changeId` | Brak |
| E02-REQ-13 | Ukrycie czeka | `removeTile`, gdy ukrycie czeka na zamknięcie | Usunięcie zastępuje ukrycie | Brak |
| E02-REQ-13 | Inna zmiana w czasie usuwania | `setTileHidden`, `setTileCategory`, `setWebsiteUrl`; `launchApp`, `openTextField` | `unknownTile`; Intent pominięty | Bez zapisu i startu |
| E02-REQ-13 | „Anuluj” | „Anuluj” albo Wstecz w dialogu | Żaden Intent; fokus na „Usuń kafelek” | Brak |
| E02-REQ-13 | Sąsiedni wiersz | Usunięty kafelek: w środku listy; ostatni; jedyny | Fokus: następny; poprzedni; „Dodaj kafelek” | Brak |
| E02-REQ-14 | Zapis usunięcia | Wpis, `tiles.<id>`, `order` i nieznane pola w pliku | W jednym zapisie: bez wpisu, bez `tiles.<id>`, bez `id` w `order`, `id` raz w `removedProfiles`; reszta zostaje | Zły typ `removedProfiles` daje nową listę |
| E02-REQ-14 | Lista z obcą nazwą | `removedProfiles`: `netflix`, `site-0000abcd` | Zostaje `profiles\netflix`, znika `profiles\site-0000abcd` | `preferenceIgnored` z `$.removedProfiles[0]` |
| E02-REQ-14 | Groźne wartości | `..`, `..\x`, `site-0000abcd\..\netflix`, `C:\x`, `site-0000ABCD`, `site-0000abcd ` z spacją, pusty tekst, liczba | Nic nie jest skasowane | `preferenceIgnored` bez wartości |
| E02-REQ-14 | Dowiązanie | `profiles\site-…` jest dowiązaniem; dowiązanie leży w środku profilu | Znika tylko dowiązanie; cel zostaje cały | Brak |
| E02-REQ-14 | Profil w użyciu | `lockfile` jest zajęty, potem wolny w czasie prób | Czeka i kasuje po zwolnieniu | Brak |
| E02-REQ-14 | Plik zablokowany | Plik profilu jest zablokowany przez wszystkie próby | Nazwa zostaje w `removedProfiles`; następny start kasuje po gotowości | `warn profileRemoveFailed`; użytkownik widzi „Zapisano” |
| E02-REQ-14 | Przed gotowością | Start z nazwą na liście, bez `OpenWrites` | Folder zostaje | Brak |
| E02-REQ-14 | Folderu nie ma | Nazwa na liście, bez folderu | Nazwa znika z listy | Brak |
| E02-REQ-14 | Wpis wrócił | Nazwa jest na liście i w `ownApps` | Folder zostaje | Brak |
| E02-REQ-14 | Nowy identyfikator | Generator daje nazwę z `removedProfiles` | Core losuje jeszcze raz | Brak |

</intent-contract>

## Code Map

**Core, plik i reguły**
- `src/MediaStation.Core/Config/Preferences.cs` -- `OwnApps` (`[JsonIgnore]`) jest wzorem dla nowej listy; `Equals`, `GetHashCode` i `ToString` są ręczne; unia `PreferenceChange` ma `JsonDerivedType`.
- `src/MediaStation.Core/Config/PreferencesReader.cs` -- `OwnAppId()` to jedyny wzorzec `site-<8 hex>`; `ignored` zbiera ścieżki bez wartości.
- `src/MediaStation.Core/Config/SettingsReducer.cs` -- `Object`, `Array`, `IdOf` (nie rzuca dla połowy pary zastępczej). Użyj ich ponownie.
- `src/MediaStation.Core/Config/TileOrder.cs` -- najpierw identyfikatory z listy, potem reszta w kolejności rejestru. Dlatego sama zmiana `category` nie daje końca zakładki.

**Core, Orchestrator**
- `src/MediaStation.Core/Contracts/ShellSettings.cs` -- `SettingsTile` (pole bez wartości domyślnej jest wymagane w TS), unia `SettingChange`, `SettingErrorCode` (kody wystarczą).
- `src/MediaStation.Core/Orchestrator/Orchestrator.Settings.cs` -- `OnChangeSetting`, `_hideWaits`, `OnSetTileHidden` (przełącznik stanów), `SettleHides`, `LastTileWrite`, `IsHiddenOrHiding`, `Write`, `OnAddWebsite` (pętla losowania), `SettingsState`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Preferences.cs` -- `OnPreferencesChanged`, `LostWebsiteChange`, `RefreshRegistry`. Zmianę `Category` w rejestrze `RefreshRegistry` już robi.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs` -- `_entries`, `_apps`, `_appsById`, `AddApp`, kroki końca `Handle`.
- Bezpośrednie `_appsById[...]`, które rzuca dla usuniętej aplikacji: `Orchestrator.Foreground.cs:255`, `.Home.cs:148,176`, `.Osk.cs:125`, `.Settings.cs:185`, `.Stop.cs:120`, `.TextField.cs:218`, `.TextFocus.cs:97`.
- `Orchestrator.Launch.cs:27` (`OnLaunchApp`), `Orchestrator.TextField.cs` (`OnOpenTextField`, powód `unknownApp`).
- `WebsiteApp` powstaje tylko z `ownApps`; `apps.json` nie ma tego typu.

**App**
- `src/MediaStation.App/Config/PreferencesStore.cs` -- jedna kolejka i jeden wątek; `Write` = odczyt, reducer, `Replace`, Event, last-good. Konstruktor ma ok. 25 wywołań w testach.
- `src/MediaStation.App/Hosts/Browser/BrowserPreflight.cs` -- `IsProfileInUse(profileDir)`; użyj ponownie, nie zmieniaj.
- `src/MediaStation.App/Supervise/VersionFolderStore.cs:75` -- wzór kasowania folderu: sprawdzenie rodzica, nazwy i `ReparsePoint`.
- `src/MediaStation.App/CompositionRoot.cs:525,556` -- budowa Store i `readinessGate.Attach(preferences.OpenWrites, loop.Post)`; ten zapis pilnuje `PreferencesSourceTests`, więc zostaje. `Paths.Profiles` to folder profili.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Stop.cs` -- wysyła `ProcessExited` także po `processKillTimedOut`. Tylko do odczytu.

**Shell**
- `web/shell/src/settingsNav.ts` -- `PAGE_ROWS`, `pageRows`, `SettingsDialog`, `tabStep` (dziś pisze tylko do formularza), `hideStep`, `send`, `waiting*`, `applySettingsAction`, `applySettingsClick` (mapa celu na rodzaj dialogu), `applySettingResult`.
- `web/shell/src/SettingsScreen.tsx` -- wiersze strony kafelka, `editRow`, dialogi (`tabChoice && form`); `web/shell/src/App.tsx:67` -- odbiór `settings`; `web/shell/src/bridge.ts` -- `isSettingsTile`; `web/shell/src/focus.ts` -- `SETTINGS_TARGETS`; `web/shell/src/Dialog.tsx` -- tytuł, opcjonalna treść, opcje.
- `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- `settings.website.tab`, `settings.closeFailed`, `dialog.hide.*` już są.

**Testy**
- .NET, `tests/MediaStation.Core.Tests/`: `OrchestratorSettingsTests`, `OrchestratorAddWebsiteTests` (pomocnik `Stored`), `PreferencesStoreTests` (`PausingTimeProvider`), `OwnAppsTests`, `TilePreferencesTests`, `TileOrderTests`, `CoreMessageContractTests`, `SchemaExportTests`, `TextFieldPrivacyTests`, `WebsiteRegressionTests`, `PreferencesSourceTests`. Dowiązania w testach: `mklink /J` w `BrowserAutomationGuardTests.cs:510`.
- Web: `settingsNav.test.ts`, `SettingsScreen.test.tsx`, `bridge.test.ts`, `focus.test.ts` w `web/shell/src/`; `web/page/edge/shell-settings.edge.test.ts`.

## Tasks & Acceptance

**Execution:**

*Core: plik i kontrakt*
- [x] `src/MediaStation.Core/Config/Preferences.cs`, `PreferencesReader.cs` -- dodaj `RemovedProfiles` (`[JsonIgnore]`, w `Equals`, sama liczba w `ToString`). Odczyt przyjmuje tylko kształt `OwnAppId()`, a zły element daje `$.removedProfiles[<n>]`. Udostępnij tę samą regułę nazwy jako `PreferencesReader.IsSiteId(string)` -- jedna reguła dla odczytu i kasowania.
- [x] `src/MediaStation.Core/Config/Preferences.cs`, `SettingsReducer.cs` -- dodaj `TileRemovedPreference(AppId, WithProfile)` i `TileCategoryPreference(AppId, Category, Order)`. Usunięcie robi wszystko z wiersza „Zapis usunięcia” macierzy. Zakładka zmienia `category` wpisu, usuwa `id` z każdej listy `order` i ustawia `order.<nowa>` na: listę z pliku, brakujące identyfikatory z `Order`, na końcu `id`. Dodaj funkcję `ForgetProfile(file, appId)`, która usuwa jedną nazwę z `removedProfiles` -- plik na dysku jest źródłem, więc równoległa zmiana kolejności nie ginie.
- [x] `src/MediaStation.Core/Contracts/ShellSettings.cs` -- `SettingsTile.Own` bez wartości domyślnej; `SetTileCategory(AppId, Category)` jako `setTileCategory`; `RemoveTile(AppId)` jako `removeTile` -- kontrakt AD-26.

*Core: Orchestrator*
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Settings.cs` -- zmień `_hideWaits` w czekanie na zamknięcie z celem (ukryj albo usuń) i użyj jednego przełącznika stanów dla obu. Dodaj `OnRemoveTile` i `OnSetTileCategory` według macierzy. Jedna funkcja `IsRemoving(appId)` (czekanie albo zapis w toku) odrzuca inne zmiany tego kafelka. `OnAddWebsite` omija nazwy z `RemovedProfiles`. `SettingsState` podaje `own` = wpis rejestru jest typu `WebsiteApp`.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Preferences.cs`, `Orchestrator.cs` -- po `PreferencesChanged` zapisu usunięcia wyjmij wpis z `_entries`, `_apps`, `_appsById`, `_notProbed`, `_textFocusApps` i czekań, zanim policzysz różnice. `SetAppRegistry` jest pierwszą komendą kroku. Porównania ze starymi wyborami nie mogą czytać usuniętej aplikacji. `LostWebsiteChange` daje `unknownTile` dla zakładki wpisu, którego nie ma w pliku.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Launch.cs`, `Orchestrator.TextField.cs` -- `launchApp` i `openTextField` są pomijane, gdy `IsRemoving`. Otwarte pole tego kafelka zamyka się jak po Wstecz w kroku usunięcia -- inaczej `TextField.cs:218` rzuca.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Foreground.cs`, `.Home.cs`, `.Osk.cs`, `.Stop.cs`, `.TextFocus.cs` -- przejdź każde `_appsById[...]` z Code Map. Tam, gdzie spóźniony timer albo Event może dojść po usunięciu, użyj `TryGetValue` i nic nie rób -- późny Event dla usuniętej aplikacji nie może zatrzymać pętli.

*App*
- [x] `src/MediaStation.App/Config/RemovedProfileCleaner.cs` (nowy) -- kasuje jeden folder profilu na własnym wątku w tle: `Remove(appId, onRemoved)`. Kroki: `IsSiteId`; pełna ścieżka ma rodzica `profiles`; brak folderu to sukces; folder, który jest dowiązaniem, znika sam, bez rekurencji; profil w użyciu albo błąd pliku daje następną próbę. Najwyżej 10 prób co 1 s z wstrzykniętego `TimeProvider`. Log: `info profileRemoved{ appId }`, `warn profileRemoveFailed{ appId, reason }`, gdzie `reason` to typ błędu albo `inUse`. `Dispose` przerywa próby. Nic nie rzuca -- procesy potomne Edge trzymają pliki jeszcze chwilę po końcu.
- [x] `src/MediaStation.App/Config/PreferencesStore.cs` -- opcjonalny ostatni argument konstruktora z tym obiektem. Po udanym zapisie `TileRemovedPreference{ WithProfile: true }` Store zleca jego nazwę. Zadanie z `OpenWrites`, po kopii last-good, czyta plik z dysku i zleca wszystkie nazwy z `RemovedProfiles`. Nazwa, która ma wpis w `ownApps`, jest pominięta. `onRemoved` dodaje do kolejki Store zapis z `ForgetProfile` tą samą drogą `Replace` i last-good, bez `PreferencesChanged` i bez `CommandFailed`; błąd to `warn`. `Dispose` najpierw zatrzymuje kasowanie.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- zbuduj `RemovedProfileCleaner` z `Paths.Profiles` i `BrowserPreflight.IsProfileInUse` i podaj go do Store. Linia z `readinessGate.Attach` zostaje.

*Shell*
- [x] `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- `settings.tile.remove` („Usuń kafelek”, "Remove the tile"), `dialog.remove.title` („Usunąć kafelek?”, "Remove the tile?"), `dialog.remove.website` („Zniknie też zalogowanie na tej stronie.”, "You will also be signed out of this website."), `dialog.remove.cancel` („Anuluj”, "Cancel"), `dialog.remove.confirm` („Usuń kafelek”, "Remove the tile").
- [x] `web/shell/src/bridge.ts` -- `isSettingsTile` wymaga `own` typu boolean.
- [x] `web/shell/src/settingsNav.ts`, `focus.ts` -- `pageRows` daje kolejność makiety: przełącznik, nazwa, zakładka (własny), kolejność, adres (gdy `url` nie jest `null`), usunięcie (własny). Wiersz zakładki otwiera dialog `tab` z obecną zakładką; wybór na stronie kafelka wysyła `setTileCategory` tylko dla innej wartości, a w formularzu działa jak dziś. Wiersz usunięcia otwiera dialog `remove` z fokusem na `cancel`, także dla kafelka, który nie działa. Trwająca zmiana zakładki blokuje wiersze zakładki i kolejności; trwające usunięcie blokuje OK na całej stronie, a Wstecz działa. `dialogButton` trafia do otwartego dialogu `hide` albo `remove`.
- [x] `web/shell/src/settingsNav.ts`, `App.tsx` -- nowa czysta funkcja `settingsArrived(nav, previous, next)`, wołana przy każdym `settings`. Gdy kafelek zapamiętanego wiersza zniknął, czyści jego dialog, przeniesienie i pole, zmienia stronę kafelka na listę i daje fokus wierszowi z tym samym indeksem w `[„Dodaj kafelek”, ...kafelki]`, a za końcem listy ostatniemu.
- [x] `web/shell/src/SettingsScreen.tsx` -- wiersze i dialog `remove` (treść tylko dla `kind: website`), dialog `tab` także na stronie kafelka ze znakiem `check` przy obecnej zakładce; `editRow` liczy indeks z `pageRows` tego kafelka.

*Testy i dokumenty*
- [x] Testy .NET z Code Map i nowy `tests/MediaStation.Core.Tests/OrchestratorRemoveTileTests.cs` -- wiersze macierzy E02-REQ-12 i E02-REQ-13; spóźnione timery i Eventy po usunięciu; oba nowe rodzaje w `CoreMessageContractTests` i `SchemaExportTests`; bieg usunięcia ze znacznikiem w adresie i nazwie w `TextFieldPrivacyTests`.
- [x] Nowy `tests/MediaStation.Core.Tests/RemovedProfileTests.cs` na folderze tymczasowym -- wiersze macierzy E02-REQ-14 z prawdziwym Store. Test groźnych wartości porównuje całe drzewo folderu tymczasowego przed biegiem i po nim. Testy dowiązań używają `mklink /J`. Test zajętego profilu trzyma otwarty `lockfile`.
- [x] `tests/MediaStation.Core.Tests/WebsiteRegressionTests.cs` -- komendy startu, Home i zamknięcia Netflixa są takie same przed usunięciem strony i po nim.
- [x] `web/shell/src/*.test.ts(x)` -- `settingsNav.test.ts`: brak obu wierszy przy `own: false`, trzy położenia sąsiada, blokady, „Anuluj” i Wstecz bez Intentu, brak zmiany adresu i formularza; `bridge.test.ts`: kafelek bez `own`; `SettingsScreen.test.tsx`: treść dialogu dla strony i jej brak dla programu.
- [x] `web/page/edge/shell-settings.edge.test.ts` -- droga pilotem i kliknięciem: zmiana zakładki, „Anuluj”, usunięcie z fokusem na sąsiednim wierszu, błąd zamknięcia. Zrzuty `artifacts/l3-settings/<pl|en>-<own-tile|own-tab|own-remove>-<1|1.5|3>.png`; test sprawdza, że sześć wierszy i dialog mieszczą się na ekranie.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- oznacz `[zbudowane, ticket 2.4, <data> (auto)]` w AD-24 (`removedProfiles`, usuwanie z `ownApps`), AD-25 (usunięcie, profil, wiersz tabeli o usunięciu i zakładce) i AD-26 (`own`, `setTileCategory`, `removeTile`). Dopisz w AD-25, że nazwa znika z `removedProfiles` po skasowaniu folderu. Program i „Odepnij” zostają `[do zbudowania]`.

**Acceptance Criteria:**
- **E02-REQ-12-A:** WHERE kafelek ma `own: true`, strona kafelka shall mieć wiersze „Zakładka” i „Usuń kafelek”.
- **E02-REQ-12-B:** WHERE kafelek ma `own: false`, strona kafelka shall nie mieć tych dwóch wierszy.
- **E02-REQ-12-C:** WHEN użytkownik wybierze inną zakładkę, ekran główny shall pokazać kafelek na końcu tej zakładki bez restartu.
- **E02-REQ-13-A:** WHEN użytkownik wybierze „Usuń kafelek”, Shell shall pokazać dialog z fokusem na „Anuluj” i nie wysłać Intentu.
- **E02-REQ-13-B:** WHERE kafelek jest stroną WWW, dialog shall mówić „Zniknie też zalogowanie na tej stronie.”
- **E02-REQ-13-C:** WHEN użytkownik potwierdzi, Shell shall wysłać jedno `removeTile`.
- **E02-REQ-13-D:** WHEN `settings` przyjdzie bez usuniętego kafelka, Shell shall pokazać sekcję Kafelki z fokusem na sąsiednim wierszu.
- **E02-REQ-13-E:** WHEN zapis usunięcia się uda, Orchestrator shall wysłać `SetAppRegistry` bez wpisu, a następny snapshot shall nie mieć kafelka.
- **E02-REQ-13-F:** IF aplikacja się nie zamknie, THEN Shell shall zostawić kafelek i pokazać „Nie udało się zamknąć aplikacji <nazwa>. Spróbuj jeszcze raz.”
- **E02-REQ-14-A:** WHEN MediaStation usuwa kafelek strony, Store shall zapisać brak wpisu i `appId` w `removedProfiles` jednym zapisem.
- **E02-REQ-14-B:** WHEN żaden proces nie używa profilu, Store shall skasować `profiles\<appId>` i usunąć nazwę z listy.
- **E02-REQ-14-C:** IF kasowanie się nie uda, THEN Store shall ponowić je przy następnym starcie, po gotowości.
- **E02-REQ-14-D:** Store shall nie zmienić żadnego pliku poza folderami `profiles\site-<8 hex>` z listy, dla żadnej wartości `removedProfiles`.
- **E02-REQ-22-A:** Nowe teksty shall być w `pl` i `en`, a strona kafelka i oba dialogi shall mieć zrzuty w skalach 1, 1,5 i 3.
- **INV-1-A:** WHILE Store kasuje folder profilu, MediaStation shall zapisywać następne zmiany ustawień bez czekania.
- **INV-5-A:** WHEN strona zostanie usunięta, MediaStation shall zachować `profiles\netflix` i te same komendy do Netflixa.

## Implementation Notes

Dev na ALDER (`B760 Pro RS/D4`), 2026-12-25.

- Nowy plik `src/MediaStation.App/Config/RemovedProfileCleaner.cs`. Projekt testów linkuje pliki App pojedynczo, więc `MediaStation.Core.Tests.csproj` ma nowy `Compile Include`.
- Nowe testy: `OrchestratorRemoveTileTests.cs`, `RemovedProfileTests.cs`.
- `Orchestrator.Foreground.cs` zostaje bez zmian: odczyt `_appsById[...]` jest za `TryGetValue` z `WouldSwitch` w tym samym wywołaniu.
- `SettingsReducer.HasOwnEntry` czyta surowe `id` z `ownApps`, także z wpisu, który czytnik pomija. Profil wtedy zostaje (ostrożniejsza strona).
- Test „No_setting_change_ends_a_process_or_changes_a_window” i literał koperty `settings` dostały nowe rodzaje i pole `own`.
- Po przeglądzie: `removeTile` w Shellu zapomina czekające ukrycie tego kafelka (`removeTile` w `settingsNav.ts`), a nieczytelny plik przy sprzątaniu daje `warn removedProfilesUnread`. Nowe testy są też w `CompositionRootStartupOrderTests.cs`.
- Strona własnego kafelka `website` ma teraz wiersz zakładki, więc dwa stare testy Shella i przypadek długiego adresu w L3 idą o jeden wiersz dalej.

## Plan Change Log

## Review Triage Log

### 2026-12-25 — Review pass
- verdicts: 24 findings — high 0, medium 1, low 15, false 6, maybe-false 2
- findings:
  - `[low]` `[patch]` blind-hunter: usunięcie zastępuje czekające ukrycie, więc `setTileHidden` w Shellu nigdy nie dostaje odpowiedzi — po nieudanym zamknięciu przełącznik zostaje „Wyłączone” i nie reaguje. Zrobione: Shell przy `removeTile` zapomina czekające ukrycie tego kafelka.
  - `[low]` `[reject]` blind-hunter: zmiana kolejności w czasie zapisu usunięcia może dopisać usunięte `id` do `order` — zostaje tylko nieużywany identyfikator w oknie milisekund (Design Notes: przyjęta granica); naprawa to nowa gałąź.
  - `[false]` `[reject]` blind-hunter: identyfikator może wrócić po skasowaniu profilu — wtedy profilu już nie ma, więc nowy kafelek nie dzieli żadnych danych; prawdopodobieństwo losu to 1 na 2^32.
  - `[false]` `[reject]` blind-hunter: `IsOwn` patrzy na typ, a nie na wpis — czytnik daje dziś tylko wpisy `website`, więc innego własnego kafelka nie ma; program dodaje ticket 2.6 (Design Notes).
  - `[low]` `[reject]` blind-hunter: w czasie zmiany zakładki wiersz kolejności nazywa jeszcze starą zakładkę — trwa to do następnych `settings`, a wiersz jest wtedy zablokowany; naprawa wymaga liczenia miejsca w nowej zakładce.
  - `[low]` `[reject]` blind-hunter: czekające usunięcie nie ma widocznego stanu — zamknięcie trwa zwykle chwilę, a plan i makieta nie mają takiego stanu; naprawa to nowy element ekranu.
  - `[low]` `[patch]` blind-hunter: brak testu, że nieudany zapis usunięcia zostawia profil, i testu `removedProfileForgetFailed`. Zrobione: dwa testy w `RemovedProfileTests`.
  - `[low]` `[patch]` blind-hunter: strażnik `IsRemoving` w `commitText` nie ma testu (ta sama przyczyna co luka verification-gap). Zrobione: test w `OrchestratorRemoveTileTests`.
  - `[low]` `[patch]` blind-hunter: `CleanListedProfiles` pomija nieczytelny plik bez wpisu w logu. Zrobione: `warn removedProfilesUnread` z powodem.
  - `[maybe-false]` `[defer]` blind-hunter: plik tylko do odczytu w profilu zostawia profil na zawsze — rozstrzyga sprawdzenie prawdziwego profilu Edge; DW-NEW-2.4-1.
  - `[low]` `[patch]` blind-hunter: przypadek L3 cytuje zły wpis UX (`UX-38`). Zrobione: `E02-REQ-13`.
  - `[low]` `[patch]` edge-case-hunter: czekające ukrycie bez odpowiedzi po zastąpieniu usunięciem — grupa z pierwszym wierszem.
  - `[low]` `[reject]` edge-case-hunter: sonda adoptuje okno w czasie zapisu usunięcia — wymaga przeglądarki z poprzedniego biegu i usunięcia w oknie milisekund przed odpowiedzią sondy; naprawa to nowa gałąź.
  - `[maybe-false]` `[defer]` edge-case-hunter: plik tylko do odczytu w profilu — grupa z DW-NEW-2.4-1.
  - `[medium]` `[patch]` verification-gap: żaden test nie pilnuje, że aplikacja daje Store obiekt kasujący profile; bez niego żaden profil nie znika. Zrobione: test okablowania w `CompositionRootStartupOrderTests`.
  - `[low]` `[patch]` verification-gap: brak testu `commitText` dla usuwanego kafelka. Zrobione: test w `OrchestratorRemoveTileTests`.
  - `[low]` `[patch]` verification-gap: brak testu `Dispose` w czasie przerwy między próbami. Zrobione: test w `RemovedProfileTests`.
  - `[low]` `[patch]` verification-gap: brak testu, że wiersz „Zakładka” pokazuje czekającą wartość. Zrobione: test w `SettingsScreen.test.tsx`.
  - `[low]` `[reject]` verification-gap (inne): `OnSetTileOrder` nie sprawdza `IsRemoving` — ta sama granica co w wierszu o `order`.
  - `[false]` `[reject]` intent-alignment: własny program nie działa w Core — żaden wpis programu nie może dziś powstać; ticket 2.6 (Notes ticketu).
  - `[false]` `[reject]` intent-alignment: strona uruchamiana albo na pierwszym planie daje błąd zamiast zamknięcia — to wiersz „Zamknięcie nieudane” macierzy i droga ukrycia z AD-25.
  - `[false]` `[reject]` intent-alignment: rejestr idzie dopiero po zapisie — tak mówi AD-25 i wiersz „Usunięcie bezczynnego”.
  - `[false]` `[reject]` intent-alignment: kasowanie ma 10 prób, a potem czeka na następny start — to wymaganie „Ponowienie”.
  - `[low]` `[reject]` intent-alignment: żaden test nie łączy Orchestratora z Shellem ani nie kasuje prawdziwego profilu Edge — żywe checki są wyłączone; punkt na UM760 w akceptacji epiki.

## Design Notes

Decyzje planu, wszystkie `2026-12-25 (auto)`:

- **Jedno czekanie na zamknięcie:** ukrycie i usunięcie mają te same stany, więc plan rozszerza `_hideWaits`, a nie kopiuje przełącznika. Testy ukrycia zostają bez zmian i pilnują tej przebudowy.
- **Zapis przed rejestrem:** kafelek znika dopiero po zapisie. Odwrotna kolejność przy błędzie dysku dałaby kafelek, który wraca po restarcie.
- **`own` z typu wpisu:** `WebsiteApp` powstaje tylko z `ownApps`. Ticket 2.6 rozszerzy regułę o program.
- **Dowolny stan pliku przy usuwaniu:** wpis skasowany wcześniej ręcznie też daje `ok`, bo wynik jest taki, jakiego chciał użytkownik, a profil trafia na listę.
- **Osobny wątek kasowania:** próby trwają do 10 s, a kolejka Store ma obsługiwać następne zapisy. Dlatego też zamknięcie MediaStation przerywa próby i zostawia je na następny start.
- **Nazwa znika z listy po skasowaniu:** AD-24 opisuje listę jako profile do usunięcia. Bez tego każdy start sprawdzałby stare nazwy.
- **Wynik dla użytkownika nie czeka na folder:** „Zapisano” znaczy, że kafelek zniknął. Nieudane kasowanie jest w logu i ma ponowienie.
- **Dialog usuwania zawsze:** ukrycie pyta tylko przy działającej aplikacji, bo da się je cofnąć. Usunięcia nie da się cofnąć.
- **Zakładka w pliku `order`:** zapis pełnej listy nowej zakładki daje pewny koniec, także gdy użytkownik nigdy jej nie układał.

Kolejność kroków usunięcia:

```
removeTile → StopApp → ProcessExited → zapis (ownApps, tiles, order, removedProfiles)
→ PreferencesChanged → SetAppRegistry → snapshot → settings → settingResult{ ok }
Store w tle: profil wolny → skasuj profiles\<appId> → zapis bez nazwy w removedProfiles
```

Przyjęte granice:

- `BrowserHost` zgłasza `ProcessExited` także po `processKillTimedOut`. Kafelek wtedy znika, a sprawdzenie `lockfile` chroni profil do następnego startu. Ukrycie ma tę samą granicę od 1.5.
- Edge, którego MediaStation nie przejął, nie ma stanu w Core. Jego okno zostaje, a profil czeka na start po jego zamknięciu.
- Plik tylko do odczytu w profilu blokuje kasowanie przy każdym starcie i daje jeden `warn` na start.
- Zmiana kolejności, która czeka w czasie usuwania, może zostawić usunięty identyfikator w `order`. `TileOrder` pomija nieznane identyfikatory, a identyfikator nie wraca do użycia, więc nic tego nie widzi.

## Verification

Maszyna planu: ALDER (`$env:COMPUTERNAME` = `ALDER`, płyta i model `B760 Pro RS/D4`). Dev zapisuje maszynę jeszcze raz. Etap planu nie uruchomił testów ani builda.

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: 0 błędów i żadnego nowego ostrzeżenia z plików tego ticketu.
- `dotnet test --filter "Category!=Desktop"` -- expected: wszystkie testy przechodzą; pełne wyjście w `%TEMP%\mediastation-briefs\2.4-dev-test-<k>.log`.
- `npm run contracts`, `npm run build:shell`, `npm run typecheck`, `npm test`, `npm run test:edge` w `web/`, w tej kolejności -- expected: kod wyjścia 0; nowe zrzuty w `artifacts/l3-settings/`.
- `git diff --stat dbde883bcccb6b8599c0c9f1c44a4c275e5773d9 -- web/page/drivers web/page/runtime` -- expected: pusty wynik.
- `tools/run-gates.ps1 -Ref 2.4` w tle, z limitem co najmniej 60 min -- expected: `GATE PASS`.

**Manual checks (if no CLI):**
- Obejrzyj 18 nowych zrzutów z `artifacts/l3-settings/`: tekst jest ostry i cały, jest jeden biały fokus, a w dialogu usuwania stoi on na „Anuluj”.

Live (not-applicable: live checks off):
- Usunięcie zalogowanej strony na UM760 i brak zalogowania po ponownym dodaniu: `not-applicable`, powód `live checks off`; sprawdza to akceptacja epiki.
- Usunięcie strony, która działa w Edge z oknem: `not-applicable`, powód `live checks off`; dowodem są testy Orchestratora i Store z zajętym `lockfile`.
- Netflix nadal zalogowany po usunięciu strony: `not-applicable`, powód `live checks off`; dowodem są test groźnych wartości i `WebsiteRegressionTests`.

**Zapis devu** (ALDER, `2026-12-25`). Zapis do scalenia to bieg na commicie `ad1d5d4d`, z ostatnim kodem po przeglądzie. Testy biegły pod mutexem `Local\MediaStation.Gate`. Logi są w `%TEMP%\mediastation-briefs\`.

| Komenda | Kod wyjścia | Czas | Commit | Wynik |
|---|---|---|---|---|
| `dotnet build MediaStation.slnx` | 0 | 11 s | `ad1d5d4d` | 0 błędów; żadne ostrzeżenie nie jest z plików tego ticketu (`2.4-dev-build-2.log`, build przyrostowy) |
| `dotnet test --filter "Category!=Desktop"` | 0 | 157 s | `ad1d5d4d` | 7221 z 7221, pominięte 0 (`2.4-dev-test-2.log`) |
| `npm run contracts` | 0 | 4 s | `ad1d5d4d` | |
| `npm run build:shell` | 0 | 4 s | `ad1d5d4d` | |
| `npm run typecheck` | 0 | 3 s | `ad1d5d4d` | |
| `npm test` | 0 | 17 s | `ad1d5d4d` | 72 pliki, 2694 z 2694 (`2.4-dev-test-2-web.log`) |
| `npm run test:edge` | 0 | 276 s | `ad1d5d4d` | 11 plików, 161 z 161, Edge headless 159.0.4402.78 (`2.4-dev-test-2-edge.log`) |
| `git diff --stat dbde883bcccb6b8599c0c9f1c44a4c275e5773d9 -- web/page/drivers web/page/runtime` | 0 | | `ad1d5d4d` | pusty wynik |
| `tools/run-gates.ps1 -Ref 2.4` | 0 | 2197 s | `ad1d5d4d` | ostatnia linia `GATE PASS`; .NET 7221, 0 błędów, 0 pominiętych; `CHECKS runs=14 failed=0 desktopExcluded=20`; `MAP covered=33 live-only=263 gap=0` (`2.4-dev-gate-1.log`) |

- Żaden test nie był czerwony w zapisanych biegach.
- Wcześniejszy bieg przed poprawkami z przeglądu (`32fce318` i `01321806` z kodem jeszcze bez commita): te same komendy od `build` do `test:edge` z kodem 0 (`2.4-dev-test-1.log`, `2.4-dev-test-1-web.log`, `2.4-dev-test-1-edge.log`).
- Bramka biegła raz, po ostatniej zmianie kodu.
- Zrzuty: obejrzałem 18 nowych zrzutów z biegu przed poprawkami (`pl` i `en`, skale 1, 1,5 i 3). Wiersze stoją w kolejności makiety, dialog zakładki ma znak przy obecnej zakładce, dialog usuwania ma fokus na „Anuluj” i zdanie o zalogowaniu, wszystko mieści się na ekranie. Poprawki po przeglądzie nie zmieniły układu ekranu; `test:edge` i bramka na `ad1d5d4d` przeszły.

## Auto Run Result

Status: built

**Etap dev**, `2026-12-25`, maszyna ALDER (`B760 Pro RS/D4`).

**Zmiana:** strona własnego kafelka ma wiersze „Zakładka” i „Usuń kafelek”. Zmiana zakładki stawia kafelek na końcu nowej zakładki. Usunięcie zamyka aplikację, zapisuje jeden zapis i wyjmuje kafelek z rejestru. Store kasuje potem folder profilu, a nieudane kasowanie ponawia przy następnym starcie.

**Zmienione pliki:**

- `Core/Config/Preferences.cs`, `PreferencesReader.cs`, `SettingsReducer.cs`: lista `removedProfiles`, reguła nazwy profilu, zmiany usunięcia i zakładki.
- `Core/Contracts/ShellSettings.cs`: pole `own`, `setTileCategory`, `removeTile`.
- `Core/Orchestrator/Orchestrator*.cs`: czekanie na zamknięcie z celem, usunięcie wpisu z rejestru, ochrona przed późnymi timerami i Eventami.
- `App/Config/RemovedProfileCleaner.cs` (nowy): kasowanie folderu profilu w tle.
- `App/Config/PreferencesStore.cs`, `App/CompositionRoot.cs`: zlecanie kasowania i okablowanie.
- `Core/Strings/strings.pl.json`, `strings.en.json`: nowe teksty.
- `web/shell/src/settingsNav.ts`, `focus.ts`, `bridge.ts`, `App.tsx`, `SettingsScreen.tsx`: wiersze, dialogi i fokus po usunięciu.
- Testy: nowe `OrchestratorRemoveTileTests.cs` i `RemovedProfileTests.cs`; rozszerzone testy .NET, Shella i `shell-settings.edge.test.ts`; `MediaStation.Core.Tests.csproj`.
- `architecture-mediastation.md`: AD-24, AD-25 i AD-26 oznaczone `[zbudowane]`; w AD-25 nazwa znika z listy po skasowaniu folderu.
- `deferred-work.md`: `DW-NEW-2.4-1`.

**Przegląd** (`thorough`, cztery soczewki): 24 znaleziska; high 0, medium 1, low 15, false 6, maybe-false 2.

- Poprawione: 10 znalezisk (medium 1, low 9), czyli 8 różnych poprawek:
  - test okablowania kasowania profili (medium);
  - `removeTile` w Shellu zapomina czekające ukrycie;
  - testy nieudanego zapisu i `removedProfileForgetFailed`;
  - test strażnika `commitText`;
  - `warn removedProfilesUnread`;
  - poprawny odnośnik w teście L3;
  - test `Dispose` w czasie przerwy;
  - test czekającej wartości w wierszu „Zakładka”.
- Odłożone: 2 znaleziska o jednej przyczynie, plik tylko do odczytu w profilu (`DW-NEW-2.4-1`).
- Odrzucone jako `low`:
  - zmiana kolejności w czasie zapisu usunięcia zostawia nieużywane `id` w `order` (dwa znaleziska): przyjęta granica z Design Notes, naprawa to nowa gałąź;
  - wiersz kolejności nazywa starą zakładkę w czasie zmiany: wiersz jest wtedy zablokowany i trwa to do następnych `settings`;
  - czekające usunięcie nie ma widocznego stanu: makieta go nie ma, a naprawa to nowy element ekranu;
  - sonda adoptuje okno w czasie zapisu usunięcia: okno liczone w milisekundach, naprawa to nowa gałąź;
  - żaden test nie łączy Orchestratora z Shellem ani nie kasuje prawdziwego profilu Edge: żywe checki są wyłączone, punkt na akceptację UM760.
- Odrzucone jako `false`:
  - identyfikator wraca po skasowaniu profilu: profilu już nie ma, więc nowy kafelek nie dzieli danych;
  - `own` z typu wpisu pomija inne własne kafelki: dziś istnieją tylko strony, program dodaje ticket 2.6;
  - własny program nie działa w Core: taki wpis nie może dziś powstać (ticket 2.6);
  - strona uruchamiana albo na pierwszym planie daje błąd: tak mówi macierz i AD-25;
  - rejestr zmienia się dopiero po zapisie: tak mówi AD-25;
  - po 10 próbach kasowanie czeka na następny start: tak mówi wymaganie o ponowieniu.

**Ponowny przegląd:** `followup_review_recommended: false`. Poprawione w tym przebiegu: high 0, medium 1, low 9. Żadne ryzyko nie nazywa zachowania, którego nie uruchamia test ani symulator (procesy potomne Edge symuluje zajęty `lockfile`).

**Weryfikacja:** tabela „Zapis devu” w `## Verification`; bramka `GATE PASS` na `ad1d5d4d`. Punkty żywe: `not-applicable`, powód `live checks off`.

**Ryzyka, które zostają:**

- Usunięcie zalogowanej strony na prawdziwym Edge sprawdza dopiero akceptacja epiki na UM760.
- `DW-NEW-2.4-1`: nie wiadomo, czy profil Edge ma pliki tylko do odczytu.
- Granice z Design Notes: nieużywane `id` w `order`, profil Edge spoza Core czeka na następny start.
