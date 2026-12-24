---
title: 'Użytkownik wpisuje z pilota imię w powitaniu i nazwę kafelka'
type: feature
ticket: '7'
created: '2026-12-24'
status: built
baseline_revision: 'fd430c16222c062af4f3ae2a8c01e28a03a74c72'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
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

**Traces:** E01-REQ-09, E01-REQ-10, E01-REQ-11, E01-REQ-12, E01-REQ-14, E01-REQ-17, E01-REQ-18, OKR-1, INV-1, INV-2, INV-8

**Problem:** Użytkownik nie może wpisać z pilota imienia ani nazwy kafelka. Klawiatura ekranowa pisze tylko do stron i do obcych okien.

**Approach:** Klawiatura dostaje cel `shell(field)` według AD-27. Znaki idą z okna klawiatury przez ShellBridge prosto do pola w Shellu. Wartość przechodzi przez Orchestratora raz, po „Gotowe”, i trafia do `preferences.json`.

## Boundaries & Constraints

**Always:**
- INV-1: zmiana działa od razu, bez restartu MediaStation i bez widoku pulpitu.
- INV-2: wiersz tekstowy i pole to komponenty, których kreator użyje bez zmian. Nie znają one ekranu ustawień.
- INV-8: każda funkcja działa samym pilotem: strzałki, OK, Wstecz, Home, Klawiatura.
- E01-REQ-12: wpisywany tekst jest tylko w `textInsert`, w `commitText` i w komendzie zapisu, a po udanym zapisie w `settings` i w snapshocie. Nie ma go w żadnym wpisie logu ani w `ToString()` żadnego rekordu.
- E01-REQ-18: jedno przyjęte `commitText` daje dokładnie jeden wynik: `textResult`, gdy klawiatura z tym `showId` jest otwarta, a w każdym innym przypadku `settingResult`.
- E01-REQ-12: każde zamknięcie klawiatury z celem `shell` daje jedno `textClose`. `accepted` jest tylko po udanym zapisie.
- E01-REQ-12: klawiatura nad celami `web`, `foreground` i `none` ma ten sam model panelu, tę samą wysokość i ten sam clip co przed ticketem.
- Stan zmienia się dopiero po `PreferencesChanged`. Zapis rusza jedno pole. Nieznane pola zostają w pliku.
- `apps.json`, `input.json` i `settings.json` zostają bajt w bajt bez zmian.
- Każdy nowy tekst Shella jest w `strings.pl.json` i `strings.en.json`.
- Testy .NET biegną z filtrem `Category!=Desktop`. Nowe testy nie pokazują okna.

**Never:**
- Pole `siteAddress`, rząd `address`, `suggestedTitle`, `knownService` i formularz nowego kafelka (epic-wlasne-kafelki).
- Język, język napisów na klawiaturze i start z Windows (1.8).
- `setUserName` i `setTileTitle` w unii `change`: pola zapisuje tylko `commitText`.
- Zamykanie menu aplikacji myszą, teksty Windows po angielsku i DW-594 (Initiative Lead).
- Blokada wiersza tekstowego w czasie zapisu. Cofanie zapisu drugim zapisem.
- Znaki pola w kolejce Orchestratora. Własna klawiatura w HTML. `SendInput` do okna MediaStation.
- Live check, aplikacja, Edge z oknem, Moonlight i konto Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E01-REQ-09, INV-8 | Sekcja Ogólne | Dół na liście sekcji | Kolejność: Kafelki, Ogólne, Ekran główny. Ogólne ma wiersz „Imię w powitaniu” z imieniem albo „Bez imienia” | brak |
| E01-REQ-10 | Strona kafelka | Strona kafelka | Wiersze: „Pokazuj na ekranie głównym”, „Nazwa”, „Zmień kolejność”. Góra i Dół idą po jednym wierszu i stają na krańcach | brak |
| E01-REQ-12, INV-2 | Otwarcie | OK (`press`) na wierszu tekstowym | Wiersz jest polem z karetką na końcu. Idzie `openTextField{field, appId?}`, potem `ShowOsk{shell(field)}`, routing `osk` bez `clipHwnd`, `textOpen{showId, field}` | Tryb inny niż `shell`, błąd configu albo nieznany `appId`: `intentIgnored`, bez klawiatury. Wstecz zamyka pole |
| E01-REQ-12 | Kolejność znaków | `textInsert "a"`, `textDelete`, `textInsert "b"` | W polu jest `b`; każda zmiana działa w miejscu karetki | Inne `showId`: pominięte |
| E01-REQ-12 | Limit | Pole ma 20 znaków (imię) albo 40 (nazwa) i przychodzi znak | Tekst się nie zmienia | brak |
| E01-REQ-12 | Gotowe | „Gotowe” | `textFinish{showId}`, potem `commitText{showId, changeId, field, appId?, value}` i jeden zapis. Do wyniku nie ma `HideOsk` ani `textClose` | Drugie „Gotowe” w tym czasie: pominięte |
| E01-REQ-12, E01-REQ-18, INV-1 | Udany zapis | `PreferencesChanged` przy otwartej klawiaturze | Kolejno: snapshot, `settings`, `textResult{ok: true}`, `textClose{accepted}`. Fokus wraca na wiersz z nową wartością, „Zapisano” stoi 3 s | brak |
| E01-REQ-12 | Ta sama wartość | Wartość równa obecnej, żaden zapis tego pola nie trwa | Jak „Udany zapis”, ale bez zapisu | brak |
| E01-REQ-12 | Zła wartość | 21 znaków imienia albo 41 znaków nazwy w `commitText` | `textResult{ok: false, textTooLong}` bez zapisu. Klawiatura i tekst zostają, błąd stoi w miejscu nazwy pola | Zmiana tekstu usuwa błąd. Następne „Gotowe” działa |
| E01-REQ-18 | Nieudany zapis | `PreferencesWriteFailed` przy otwartej klawiaturze | `textResult{ok: false, preferencesWriteFailed}`. Klawiatura i tekst zostają, w polu stoi „Nie udało się zapisać. Spróbuj jeszcze raz.”, plik ma starą wartość | Następne „Gotowe” robi drugi zapis. Wstecz przywraca poprzedni tekst |
| E01-REQ-12 | Cofnięcie | Wstecz, Klawiatura, wybudzenie albo aplikacja na wierzchu | `HideOsk`, `textClose{cancelled}`, poprzedni tekst | brak |
| E01-REQ-12 | Home | Home przy klawiaturze | `textClose{cancelled}`, a potem Action `home`: ekran główny | brak |
| E01-REQ-12, E01-REQ-18 | Wstecz w czasie zapisu, udany zapis | `PreferencesChanged` po zamknięciu | Poprzedni tekst, potem nowa wartość w `settings`, jeden `settingResult{ok: true}`, „Zapisano”. Bez `textResult` | brak |
| E01-REQ-18 | Wstecz w czasie zapisu, nieudany zapis | `PreferencesWriteFailed` po zamknięciu | Jeden `settingResult{ok: false}`, stara wartość, błąd w nagłówku. Bez `textResult` | brak |
| E01-REQ-18 | Ustawienia zamknięte | Home albo nowy `focusRequest` w czasie zapisu, potem wynik | Brak linii, także po ponownym otwarciu ustawień. Ekran główny ma wartość z pliku | brak |
| E01-REQ-12 | Drugie otwarcie | „Gotowe”, Wstecz, to samo pole, „Gotowe”, pierwszy zapis trwa | Dwa zapisy i dwa wyniki: pierwszy `settingResult`, drugi `textResult` | `commitText` ze starszym `showId`: bez zapisu i bez wyniku |
| E01-REQ-12 | Brak odpowiedzi | 1 s po `textFinish` bez `commitText` | Zamknięcie jak przy Wstecz | Późne `commitText` ma starsze `showId`: pominięte |
| E01-REQ-12 | Pole zniknęło | `textOpen`, gdy Shell nie edytuje pola | Shell wysyła `cancelText{showId}`, klawiatura się zamyka | brak |
| E01-REQ-12, E01-REQ-17 | Rząd `name` | Klawiatura z celem `shell`; skala 1, 1,5 i 3 | Nad literami stoi `Aa` `-` `.` `'`, także w warstwie „123”. Górna krawędź okna jest na 610 px sceny | Rząd wariantów staje w miejscu rzędu `name`; wysokość okna się nie zmienia |
| E01-REQ-12 | `Aa` | Puste pole; spacja; „Usuń” do pustego pola; OK na `Aa` | `Aa` włącza się samo w trzech pierwszych przypadkach, a OK je przełącza. Następna litera albo wariant są wielkie, potem `Aa` gaśnie | Znak i cyfra nie zmieniają `Aa` |
| E01-REQ-12 | Fizyczna klawiatura | Pierwszy znak z klawiatury | Znak jest w polu, idzie jedno `textTyped{showId}`, fokus panelu stoi na „Gotowe”. Enter kończy, Esc cofa | Inne `showId`: pominięte |
| E01-REQ-14 | Klik | Lewy klik na klawiszu, w polu, w innym miejscu | Klawisz działa; karetka staje w miejscu kliku; nic, a pole zachowuje fokus DOM | brak |
| E01-REQ-11, OKR-1 | Imię | Imię puste albo z samych spacji | Zapis `userName: ""`, powitanie bez imienia, „Bez imienia” | brak |
| E01-REQ-10, OKR-1 | Nazwa | Nazwa pusta; nazwa z 40 znaków | Nazwa z `apps.json`, a `title` znika z pliku; na kafelku wielokropek | brak |
| E01-REQ-10 | Zła nazwa w pliku | `tiles.plex.title` nie jest tekstem albo ma ponad 40 znaków | `warn preferenceIgnored` ze ścieżką, nazwa z `apps.json`, `hidden` tego wpisu działa | brak |
| E01-REQ-12 | Prywatność | Pełny przebieg ze znacznikiem w wartości | Żaden wpis logu mostu, pętli, portu i Store nie ma znacznika | Zła koperta `commitText`: wpis bez treści wyjątku |
| UX-13 | Kursor | Ruch myszy, potem 2999 ms i 3000 ms bez ruchu | Kursor widoczny, potem ukryty | brak |

</intent-contract>

## Code Map

**Core**
- `src/MediaStation.Core/Contracts/OskCommands.cs` -- `OskTargetKind`, `OskTarget(Kind, AppId, Hwnd)`; fabryki `Web`, `Foreground`, `None`.
- `src/MediaStation.Core/Contracts/ShellSettings.cs` -- `ShellSettings` nie ma dziś imienia; `SettingErrorCode`.
- `src/MediaStation.Core/Contracts/Envelope.cs`, `MessageTypes.cs` -- `settings` i `settingResult` to nazwy koperty poza rejestrem; Intents i Commands są w rejestrze. `BuildIndex` pilnuje zarezerwowanych nazw.
- `src/MediaStation.Core/Config/PreferencesReader.cs` -- `UserName` ma regułę długości w elementach tekstu. `Tiles` robi `continue`, gdy brak `hidden`, więc wpis z samym `title` dziś przepada.
- `src/MediaStation.Core/Config/Preferences.cs`, `SettingsReducer.cs`, `ShellSnapshotFactory.cs` -- `TilePreference(Hidden)`, unia `PreferenceChange`, `Object(parent, name)`, pierwszy snapshot z `app.Title`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs` -- `OpenOsk`, `OnOskAction` (Home, Klawiatura), `OnOskCloseRequested` (`Done` zamyka dziś od razu), `CloseOsk`, `CloseOskAfterExit`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs` -- `Handle` ma jedno miejsce po decyzji (`CloseOskAfterExit`, `SettleHides`). `Snapshot()` liczy `shellOsk` z `_osk is { AppId: null }`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Startup.cs` -- `OnSystemResumed` bez aplikacji na wierzchu nie zmienia routingu. Klawiatura nad Shellem zostaje więc dziś otwarta po wybudzeniu.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Settings.cs`, `Orchestrator.Preferences.cs`, `Orchestrator.Failures.cs`, `Orchestrator.Timers.cs` -- `_settingWrites`, `Write()`, `Answer()`, `OnSettingWriteFailed`; `settings` idzie dziś tylko po zmianie kafelka, kolejności albo języka; wzór terminu z `timerId`.
- `app.Title` jest czytane w `Orchestrator.cs` (snapshot) i w `Orchestrator.Settings.cs` (`SettingsState`, dwa błędy zamknięcia).

**App**
- `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- FIFO na wątku okna; `OnShow`, `Type` i `Delete` rozgałęziają się po `Kind`; `OnSetTarget` to wzór dla nowej komendy; `IsUnusable` odrzuca zamknięte `showId`.
- `src/MediaStation.App/Shell/OskPanelModel.cs`, `OskPanelController.cs` -- rzędy są statyczne; `VariantsRow = -1`; `CanPoint` i `Move` liczą po indeksach; `OskView` ma pola z wartością domyślną.
- `src/MediaStation.App/Shell/OskWindow.xaml`, `.xaml.cs`, `OskResources.xaml` -- `TopSlot` (warianty albo wskazówka, 86 px) stoi przed rzędami; `Reposition` dolicza jego wysokość; `ShowLayer` zostawia `Rows.Children[0]`. `OskWindowSourceTests` pilnuje tokenów i wołających `DeleteBackward`.
- `src/MediaStation.App/Shell/ShellBridge.cs`, `ShellOutbox.cs`, `ShellMessageGate.cs`, `CoreWebView2ShellView.cs`, `IShellView.cs` -- jeden `Flush` na wątku UI; bramka to lista dozwolonych typów, a jej powód odrzucenia niesie `ex.Message`.
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs` -- `LogOsk`, kolejność publikacji: snapshot, `settings`, `settingResult`, Actions. `CommandRouter.cs` -- kieruje komendy klawiatury do portu. `CompositionRoot.cs` -- most powstaje przed portem klawiatury.
- `src/MediaStation.App/Config/ConfigLoader.cs` -- `LogOverriddenOrder` to wzór wpisu `settingOverridden`.
- Bez zmian: `src/MediaStation.Core/Input/InputPolicy.cs`. Litery, cyfry, spacja i Backspace nie są w `BaseInputMap`, więc hook je przepuszcza. Enter i Esc idą do panelu.

**Shell**
- `web/shell/src/settingsNav.ts` -- `SECTIONS`, `PageRow` (dziś Góra i Dół wybierają wiersz na stałe), `send()` nadaje `s<n>`, `pending` ma klucz `changeId`, `closeSettings` robi zmiany `quiet`.
- `web/shell/src/focus.ts` -- `applyClick` kończy się od razu przy `shellOsk`; lista celów ustawień jest jawna; `applyFocusRequest` zamyka ustawienia.
- `web/shell/src/bridge.ts`, `App.tsx` -- strażnik na każdy typ, `ERROR_CODES`, `IntentPayloads`, `connectBridge`.
- `web/shell/src/SettingsScreen.tsx`, `SettingRow.tsx`, `layout.ts`, `tokens.css` -- `.pane`, `.pane--wide`, `.tile__mark` (dziś bez wielokropka), `.tile__name` (ma wielokropek).
- `web/shell/src/main.tsx` -- `CURSOR_IDLE_MS = 2000`, nasłuch przy imporcie.

**Testy, które się zmieniają**
- `tests/MediaStation.Core.Tests/CoreMessageContractTests.cs` -- `Osk_records_have_no_text_property_besides_the_target_app_id` i `Osk_schemas_have_title_required_and_named_enums`.
- `tests/MediaStation.Core.Tests/OskWindowSourceTests.cs`, `web/page/edge/shell-settings.edge.test.ts`, `web/shell/src/settingsNav.test.ts`, `SettingsScreen.test.tsx`.
- Bez zmian zostają: `tests/fixtures/home-before-1.5/` i testy klawiatury nad `web`, `foreground` i `none`.

## Tasks & Acceptance

**Execution:**

*A. Dowody sprzed zmiany*
- [x] `web/shell/src/main.test.ts` (nowy), `web/shell/src/main.tsx` -- test w jsdom importuje `./main` z `#root` i zaślepką `./App`; uruchom go na starym kodzie i zapisz czerwoną asercję po 2999 ms; potem ustaw 3000 ms -- UX-13.
- [x] `tests/fixtures/osk-panel-before-1.7.json`, `tests/MediaStation.Core.Tests/OskPanelBeforeTests.cs` (nowe) -- przed zmianą `OskPanelModel` zapisz model: klawisze obu warstw, warianty, widok po pokazaniu i kroki po stałym ciągu Actions i klików, dla `web`, `foreground` i `none`; test porównuje z plikiem -- „Must not change”, jedno sprawdzenie ponad kryteria.

*B. Wartości w Core*
- [x] `src/MediaStation.Core/Config/TextFieldRules.cs` (nowy), `Preferences.cs`, `PreferencesReader.cs`, `SettingsReducer.cs` -- jedna reguła długości i pustej wartości dla odczytu i `commitText`; `TilePreference` z `Title`; zmiany `userName` i `tileTitle`; odczyt wpisu z samym `title` -- AD-24, AD-27 krok 5.
- [x] `src/MediaStation.Core/Config/ShellSnapshotFactory.cs`, `Orchestrator/Orchestrator.cs`, `Orchestrator.Settings.cs`, `Orchestrator.Preferences.cs`, `Contracts/ShellSettings.cs` -- nazwa skuteczna w każdym miejscu, które czyta dziś nazwę z rejestru (Code Map); `userName` w `settings`; snapshot i `settings` po zmianie imienia albo nazwy; kod `textTooLong` -- E01-REQ-10, E01-REQ-11.
- [x] `src/MediaStation.App/Config/ConfigLoader.cs` -- `info settingOverridden {key: "tiles.<appId>.title"}`, gdy nazwa z wyborów różni się od nazwy z `apps.json` -- AD-24.
- [x] `tests/MediaStation.Core.Tests/TextFieldRulesTests.cs` (nowy), `TilePreferencesTests.cs`, `SettingsOnDiskTests.cs` -- wiersze „Imię”, „Nazwa”, „Zła nazwa w pliku”; pierwszy snapshot z nazwą; trzy pliki techniczne bajt w bajt -- L0.

*C. Kontrakty i Orchestrator*
- [x] `src/MediaStation.Core/Contracts/OskCommands.cs`, `TextFieldMessages.cs` (nowy), `Envelope.cs`, `MessageTypes.cs` -- cel `shell`, komunikaty pola, komenda `FocusOskDone`; kształty w Design Notes -- AD-27.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.TextField.cs` (nowy), `Orchestrator.cs`, `Orchestrator.Osk.cs`, `Orchestrator.Startup.cs`, `Orchestrator.Settings.cs`, `Orchestrator.Preferences.cs`, `Orchestrator.Failures.cs`, `Orchestrator.Timers.cs` -- przebieg pola według Design Notes, także zamknięcie przy wybudzeniu -- E01-REQ-12, E01-REQ-18.
- [x] `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs`, `CommandRouter.cs` -- publikacja komunikatów pola po `settingResult` i przed Actions; wpisy logu z Design Notes; droga `FocusOskDone` do portu -- AD-14.
- [x] `tests/MediaStation.Core.Tests/OrchestratorTextFieldTests.cs` (nowy), `CoreMessageContractTests.cs`, `CommandRouterTests.cs`, `OrchestratorLoopTests.cs` -- każdy wiersz matrycy, który dotyczy Orchestratora; koperty; refleksja z wyjątkiem dla `commitText.value` i `textInsert.text`; `ToString()` bez wartości -- L0.

*D. Most i klawiatura w App*
- [x] `src/MediaStation.App/Shell/ShellOutbox.cs`, `ShellBridge.cs`, `ShellMessageGate.cs`, `IShellView.cs`, `CoreWebView2ShellView.cs`, `ShellWindow.xaml.cs` -- jedna kolejka FIFO komunikatów pola; ShellBridge jako ujście tekstu; fokus WebView2 przed `textOpen`; cztery nowe Intents; stały powód odrzucenia `commitText` -- AD-26, AD-27.
- [x] `src/MediaStation.Core/Ports/Ports.cs`, `src/MediaStation.App/Platform/Window/WindowOskPort.cs`, `WindowlessOskPort.cs`, `src/MediaStation.App/CompositionRoot.cs`, `tests/MediaStation.Core.Tests/LogOskPort.cs` -- port `IShellTextSink`, gałąź celu `shell`, `FocusOskDone` -- znaki omijają Orchestratora.
- [x] `src/MediaStation.App/Shell/OskPanelModel.cs`, `OskPanelController.cs`, `OskWindow.xaml`, `OskWindow.xaml.cs`, `OskResources.xaml` -- parametr `extraRow: none | name`, stan `Aa`, rysunek rzędu; reguły w Design Notes -- DESIGN `osk-extra-row`.
- [x] `tests/MediaStation.Core.Tests/OskPanelTests.cs`, `WindowOskPortTests.cs`, `OskWindowSourceTests.cs`, `ShellTextFieldBridgeTests.cs` (nowy) -- rząd, `Aa`, warianty, kolejność wstawień, `showId`, komunikat przed `ready`, tokeny -- L0 i L1.
- [x] `tests/MediaStation.Core.Tests/TextFieldPrivacyTests.cs` (nowy) -- pełny przebieg z prawdziwą pętlą, mostem, portem i Store na folderze tymczasowym; żaden wpis `RecordingLog` nie ma znacznika z wartości, także po złej kopercie i po błędzie dysku -- E01-REQ-12.
- [x] `tests/MediaStation.App.Tests/OskPanelImageTests.cs` (nowy), `MediaStation.App.Tests.csproj` -- trzy obrazy z `RenderTargetBitmap` bez pokazanego okna i bez cechy `Desktop`; fonty jako `Resource` -- E01-REQ-17.

*E. Shell*
- [x] `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- teksty z Design Notes.
- [x] `web/shell/src/textField.ts` (nowy), `settingsNav.ts`, `focus.ts` -- czyste funkcje tekstu i karetki; sekcja Ogólne; trzy wiersze strony kafelka; stan pola; wynik po `changeId` -- E01-REQ-09, E01-REQ-12, E01-REQ-18.
- [x] `web/shell/src/bridge.ts`, `App.tsx` -- strażnicy i Intents pola; klik poza polem nie zabiera fokusu DOM -- E01-REQ-14.
- [x] `web/shell/src/TextRow.tsx` (nowy), `SettingsScreen.tsx`, `layout.ts`, `tokens.css` -- wiersz i pole według `text-field` i `text-field-error`; przewinięcie nad klawiaturę; wielokropek w `.tile__mark` -- DESIGN, INV-2.
- [x] `web/shell/src/textField.test.ts`, `TextRow.test.tsx` (nowe), `settingsNav.test.ts`, `focus.test.ts`, `bridge.test.ts`, `SettingsScreen.test.tsx`, `layout.test.ts` -- wiersze matrycy, które dotyczą Shella, w tym oba teksty językowe.
- [x] `web/page/edge/shell-settings.edge.test.ts` -- strony `general`, `text` i `text-error` w teście zrzutów; przypadki z kryteriów niżej -- L3.

*F. Dokumenty*
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- znaczniki i poprawki z listy w Design Notes; wpis `event` -- „Zmiana AD w budowie”.

**Acceptance Criteria:**
- E01-REQ-12, INV-8: WHEN test L3 przejdzie samymi Actions z pilota od „Ustawienia” do pola imienia i dostanie komunikaty pola, Shell shall pokazać nowe imię w powitaniu na ekranie głównym.
- E01-REQ-10, E01-REQ-11, OKR-1, INV-1: WHEN zapis imienia albo nazwy się uda, MediaStation shall wysłać snapshot z nową wartością w tym samym procesie, bez komendy końca procesu i bez zmiany okna na wierzchu.
- E01-REQ-10, OKR-1: WHEN MediaStation wystartuje ponownie z zapisaną nazwą, MediaStation shall pokazać ją już w pierwszym snapshocie.
- E01-REQ-10: WHEN kafelek bez ikony ma nazwę z 40 znaków, Shell shall zakończyć ją wielokropkiem i na karcie, i pod kartą, bez zmiany położenia sąsiedniego kafelka.
- E01-REQ-12: WHILE klawiatura jest otwarta, Shell shall trzymać cały edytowany wiersz nad linią 610 px sceny, z odstępem 12 px.
- E01-REQ-14: WHEN użytkownik kliknie w Shellu poza polem przy otwartej klawiaturze, Shell shall zostawić fokus DOM w polu, a następny `textInsert` shall zmienić tekst pola.
- E01-REQ-17: WHEN biegnie `dotnet test` z filtrem `Category!=Desktop`, test shall zapisać `artifacts/osk-panel/name-row-1x.png`, `name-row-1.5x.png` i `name-row-3x.png` o wymiarach 1696×416 razy skala, narysowane fontem Roboto Flex, z widocznym rzędem `name`.
- E01-REQ-17: WHEN biegnie `npm run test:edge`, test shall zapisać zrzuty nowych stron w `pl` i `en` przy `deviceScaleFactor` 1, 1,5 i 3.
- E01-REQ-12: WHILE cel to `web`, `foreground` albo `none`, panel shall dawać model równy `tests/fixtures/osk-panel-before-1.7.json`.
- INV-2: Pole tekstowe shall rysować się z samych właściwości, w teście bez ekranu ustawień.
- E01-REQ-18: WHEN zapis się nie uda, MediaStation shall zostawić `preferences.json` bajt w bajt bez zmian.

## Implementation Notes

- Maszyna: ALDER. Data: 2026-12-24.
- Poza planem (z review): `OnCommitText` sprawdza „bez zmiany” przed długością, także na tekście bez obciętych spacji. Nazwa z `apps.json` dłuższa niż 40 znaków albo ze spacjami na końcach, przyjęta bez edycji, nie jest błędem i nie tworzy wpisu w `preferences.json`.
- Poza planem: test L3 włącza emulację fokusu w CDP razem z `textOpen`. Headless Edge nie ma fokusu, więc strona nie dostaje `focusin` i React nie zgłasza karetki. W aplikacji fokus daje `WebView.Focus()` przed `textOpen`.
- Przy zmianie znaczników w architekturze skrypt PowerShell uciął dwa zdania (AD-9, AD-27). Review to znalazło; commit `9a501239` to naprawia.

## Plan Change Log

## Review Triage Log

### 2026-12-24 — Review pass
- verdicts: 37 findings — high 0, medium 11, low 26, false 0, maybe-false 0
- findings:
  - `[low]` `[patch]` BH-1: niezmieniona nazwa z `apps.json` ponad 40 znaków daje `textTooLong` — prawda przy ręcznie zmienionym pliku; kolejność sprawdzeń w `OnCommitText` zmieniona (`6e2b650a`), test w `OrchestratorTextFieldTests`.
  - `[low]` `[reject]` BH-2: znaki wpisane po „Gotowe” w czasie zapisu giną — zapis trwa milisekundy, a naprawa to nowa blokada edycji w Shellu.
  - `[low]` `[reject]` BH-3: Enter po samym Backspace z klawiatury wpisuje literę, a pełne pole nie wysyła `textTyped` — EXPERIENCE mówi „Po pierwszej literze fokus staje na „Gotowe””, plan to powtarza; przypadek z samym kasowaniem jest w Open dla UX.
  - `[low]` `[reject]` BH-4: licznik długości w panelu rozjeżdża się po kliku myszą w polu — skutek to tylko stan `Aa`; naprawa to nowa wiadomość protokołu.
  - `[low]` `[reject]` BH-5: klawiatura zostaje bez pola po przeładowaniu strony shella — wymaga awarii strony; Wstecz albo termin 1 s po „Gotowe” zamyka ją.
  - `[low]` `[patch]` BH-6: zdanie w AD-9 ucięte — poprawione w `9a501239`.
  - `[low]` `[patch]` BH-7: nagłówek w AD-27 uszkodzony — poprawiony w `9a501239`.
  - `[medium]` `[patch]` BH-8: brak testu na `preferences.json` bajt w bajt po nieudanym zapisie pola i na `settingOverridden {tiles.<appId>.title}` — oba testy dodane (`6e2b650a`).
  - `[medium]` `[patch]` BH-9: pole „Nazwa” nie ma testu w przeglądarce — L3 ma zrzut i sprawdzenie linii 610 px dla pola nazwy kafelka (`2acfd180`).
  - `[low]` `[patch]` BH-10: `OskPanelImageTests` dowodzi mniej niż mówi — usunięty pusty warunek; dodany test napisów po `Aa` i wysokości z wariantami (`6e2b650a`). Ostrość i styl `Aa` sprawdzone wzrokiem na obrazach.
  - `[low]` `[patch]` BH-11: tekst polski wymieszany z angielskim w `bridge.ts` — poprawiony (`2acfd180`). Zdanie w `ShellMessageGate` jest po polsku jak reszta komentarza i zostaje.
  - `[low]` `[patch]` EC-1: jak BH-1 — ta sama poprawka.
  - `[low]` `[patch]` EC-2: nazwa ze spacjami na końcach, przyjęta bez edycji, zapisuje zmianę — ta sama poprawka i test.
  - `[low]` `[reject]` EC-3: jak BH-4.
  - `[low]` `[reject]` EC-4: karetka poza widokiem, gdy tekst jest szerszy niż pole — pole ma ponad 1000 px i mieści zwykłe 40 znaków; naprawa to synchronizacja przewijania.
  - `[low]` `[reject]` EC-5: `textOpen` pierwszego otwarcia trafia do drugiego pola — wymaga dwóch otwarć w kilka milisekund.
  - `[medium]` `[patch]` VG-1: strażnik źródła `CompositionRoot` czerwony i nie pilnuje `shellSink` — test poprawiony i rozszerzony (`9a501239`).
  - `[medium]` `[patch]` VG-2: strażnik `ShellWindow` oczekuje starego konstruktora widoku — poprawiony (`9a501239`).
  - `[medium]` `[patch]` VG-3: brak testu spóźnionego `cancelText` — dodany (`6e2b650a`).
  - `[low]` `[patch]` VG-4: klik i przytrzymanie nie mają testu `Aa` — dodany w `OskPanelTests`.
  - `[low]` `[patch]` VG-5: brak testu licznika na limicie — dodany.
  - `[low]` `[patch]` VG-6: brak testu, że port podaje długość pola — asercja w `WindowOskPortTests`.
  - `[low]` `[patch]` VG-7: brak testu napisów okna po `Aa` — dodany w `OskPanelImageTests`.
  - `[low]` `[patch]` VG-8: brak testu wysokości panelu z wariantami nad polem — ten sam test.
  - `[medium]` `[patch]` VG-9: brak testu drogi od `<input>` do stanu (fizyczna klawiatura, karetka) — L3 wpisuje znak z klawiatury, przesuwa karetkę i sprawdza `textTyped` i miejsce znaku (`2acfd180`).
  - `[medium]` `[patch]` VG-10: nazwa kafelka bez testu zapisu po Wstecz i przy drugim otwarciu — test dodany (`6e2b650a`).
  - `[medium]` `[patch]` VG-11: Core bez testu Home w czasie zapisu — testy zapisu są teraz teorią dla Wstecz i Home.
  - `[medium]` `[patch]` VG-12: `settingOverridden` dla nazwy bez testu — dodany w `TileOrderTests`.
  - `[low]` `[patch]` VG-13: błąd zamknięcia z własną nazwą bez testu — dodany w `OrchestratorSettingsTests`.
  - `[low]` `[patch]` VG-14: `ToString()` rekordów ustawień i snapshotu bez testu — test prywatności rozszerzony.
  - `[low]` `[reject]` IA-1: żaden test nie łączy prawdziwego okna klawiatury z WebView2 — live checks off; sprawdza to akceptacja epiki na UM760.
  - `[medium]` `[patch]` IA-2: jak BH-9.
  - `[low]` `[reject]` IA-3: test obrazu nie sprawdza ostrości — ostrość ocenia się na obrazach i na telewizorze.
  - `[medium]` `[patch]` IA-4: jak VG-11.
  - `[low]` `[reject]` IA-5: test kursora nie widzi narysowanego kursora — sprawdza klasę, a reguła CSS tej klasy była przed ticketem.
  - `[low]` `[reject]` IA-6: klawisze „Gotowe”, „Usuń”, „Spacja” po polsku przy języku angielskim — sprzed ticketu; zaplanowane w epic-wersja-angielska (lista wyjątków w `PolishLiteralGuardTests`).
  - `[low]` `[patch]` IA-7: jak BH-7.

## Design Notes

Wszystkie decyzje niżej: 2026-12-24 (auto), etap planu.

**Kształty.** `OskTextField` to `userName | tileTitle`. `siteAddress` dodaje epic-wlasne-kafelki, bo każdy ticket dodaje tylko to, czego używa (AD-26).

```text
OskTarget        { kind: shell, field, length }     length: liczba znaków w polu przy otwarciu; null dla innych celów
FocusOskDone     { cmdId, showId }                  Command, po textTyped
Core → Shell     textOpen { showId, field }  textInsert { showId, text }  textDelete { showId }  textFinish { showId }
                 textResult { showId, ok, errorCode? }  textClose { showId, reason: accepted | cancelled }
Shell → Core     openTextField { field, appId? }  commitText { showId, changeId, field, appId?, value }
                 cancelText { showId }  textTyped { showId }
```

Komunikaty Core → Shell mają nazwy zarezerwowane w `Envelope`, jak `settings`. Intents i `FocusOskDone` są w `MessageTypes`. `ToString()` rekordów z wartością podaje tylko długość: dotyczy to `commitText`, `textInsert` i dwóch nowych zmian w `PreferenceChange`.

**Wartość.** `commitText` obcina spacje na końcach, a potem używa wspólnej reguły: same spacje to pusty tekst, a długość to najwyżej 20 albo 40 elementów tekstu. Odczyt pliku nie obcina spacji, więc stary plik daje to samo co dziś. Pusta nazwa usuwa `title` z wpisu i zostawia resztę wpisu. Test granicy ma emoji złożone z kilku punktów kodowych. `Intl.Segmenter` w Shellu i `StringInfo` w .NET mogą się różnić w rzadkim znaku; wtedy użytkownik widzi błąd `textTooLong`.

**Orchestrator.**
- Sesja klawiatury z celem `shell` ma pole, `appId` kafelka i jeden z trzech stanów: pisanie, czekanie na `commitText` (termin 1 s), zapis (`cmdId`). „Gotowe” działa tylko w stanie pisania. `commitText` działa tylko w stanie czekania z tym samym `showId` i polem.
- Rekord trwającego zapisu dostaje `showId`. W kroku wyniku Orchestrator porównuje go z otwartą sesją i wybiera `textResult` albo `settingResult`.
- Zapis pomija się tylko wtedy, gdy wartość jest równa obecnej i żaden zapis tego pola nie trwa.
- `textClose` powstaje w jednym miejscu, na końcu `Handle`: sesja z celem `shell` była otwarta przed krokiem, a po nim jej nie ma. Tak każda droga zamknięcia daje jedno `textClose`. Krok, który zamyka klawiaturę, buduje snapshot po zamknięciu.
- `OnSystemResumed` zamyka klawiaturę z celem `shell` i przywraca routing. Klawiatura bez pola nad ekranem głównym zachowuje się jak dziś.
- „Okno na wierzchu” znaczy aplikację w `Foreground`, jak mówi AD-27 („aplikacja na wierzchu”). Zamyka ją dzisiejsza siatka `CloseOskAfterExit`.

**Klik i clip.** Cel `shell` nie dostaje `clipHwnd`. Z clipem hook połyka każdy klik poza klawiaturą, więc klik w polu nie dojdzie do Shella (E01-REQ-14, AD-26 „Klik jako OK”). Bez clipu Shell sam pomija klik poza polem: `mousedown` poza polem ma `preventDefault`, a `applyClick` nic nie robi, gdy pole jest otwarte. Zdanie w AD-8 „przy każdym `ShowOsk`” dostaje ten wyjątek.

**Panel.**
- Rząd `name` stoi nad literami w obu warstwach. Ma 84 px: klawisz 56, odstęp 14, linia 2, odstęp 12. Okno ma 416 px, więc górna krawędź jest na 1080 − 54 − 416 = 610.
- Rząd wariantów staje w miejscu rzędu `name`, z tą samą wysokością. Okno nie rośnie, więc nie zasłania edytowanego wiersza. Dla innych celów rząd wariantów się nie zmienia.
- `Aa` to stan modelu. Klawisze zachowują tożsamość z małą literą, a widok ma znacznik wielkich liter dla napisów. Pierwszy fokus dalej stoi na `q`.
- Panel nie zna tekstu. Zna długość z `OskTarget.length` i liczy wstawienia i usunięcia, najwyżej do limitu pola. `Aa` włącza się, gdy długość jest 0, i po wpisaniu spacji. Po `textTyped` panel nie zna długości, więc zostaje tylko reguła spacji.

**Shell.**
- Stan pola: `field`, `appId`, `showId` (puste do `textOpen`), tekst, karetka, błąd, `changeId`. Pole pokazuje wartość z `settings`, nigdy wartość, która czeka na zapis.
- Do `textOpen` Shell bierze tylko Wstecz i Home. Tak odrzucone `openTextField` nie blokuje ekranu.
- Tylko prawdziwe wpisanie znaku wysyła `textTyped`, raz na `showId`. Gdy znak wyprzedzi `textOpen`, wiadomość idzie po `textOpen`. Tab nie przenosi fokusu DOM.
- `pending` dostaje drugi rodzaj wpisu: zmianę pola. Pytania o ukrycie i kolejność go pomijają.
- `.tile__mark` łamie się do dwóch linii i kończy wielokropkiem. Nazwy z `config-v0.3.0` (Netflix, PC, Plex) mieszczą się w jednej linii, więc te kafelki się nie zmieniają.
- Przewinięcie liczy czysta funkcja w `layout.ts` z położenia wiersza. Dziś oba pola stoją nad 610 px, więc wynik to 0; test ma też czwarty wiersz, który się przewija.

**Log.**
- `oskOpened`, `oskPanelShown`: `targetKind: shell` i `textField`, bez długości.
- `textCommitted {field, length, outcome}`; `outcome` to `writing`, `unchanged`, `textTooLong`, `stale` albo `unexpected`.
- `textResult {field, showId, ok, errorCode}`.
- `warn shellTextDropped {type, showId, reason: notReady}` dla komunikatu przed `ready`.
- Nowy powód `oskClosed`: `finishTimeout`.

**Teksty.** Etykiety EN są z makiet. Tekst `textTooLong` jest nowy, bo EXPERIENCE go nie ma. Użytkownik widzi go tylko wtedy, gdy Shell i Core różnie policzą znaki.

| Klucz | PL | EN |
| --- | --- | --- |
| `settings.section.general` | Ogólne | General |
| `settings.general.userName` | Imię w powitaniu | Name in the greeting |
| `settings.general.noName` | Bez imienia | No name |
| `settings.tile.name` | Nazwa | Name |
| `settings.text.tooLong` | Tekst jest za długi. Usuń kilka znaków. | The text is too long. Delete some characters. |

**Architektura.**
- AD-24: `tiles.title`. AD-25: imię i nazwa. AD-26: wiersze `text*`, cztery Intents, wynik `settingResult` po `commitText`, klik w polu, obraz panelu. AD-27: każdy zbudowany punkt. Znacznik: `[zbudowane, ticket 1.7, <data> (auto)]`.
- `[do zbudowania]` zostaje przy `siteAddress`, rzędzie `address`, formularzu nowego kafelka i w nagłówkach AD-24 do AD-27.
- Stare AD: „Zmiany” w AD-2 (pole w HTML) i AD-9 (cel `shell`, „Gotowe”, ujście ShellBridge); AD-8 (wyjątek od `clipHwnd`); AD-16 (rekordy, komunikaty i wyjątek testu refleksji).

**Próby etapu planu** (pliki prób usunięte):
- Test kursora przez import `main.tsx` w jsdom jest czerwony na starym kodzie: `expected false to be true` po 2999 ms.
- `OskWindow` bez `Show()` i bez uchwytu daje obraz panelu przy 1, 1,5 i 3. Mierzy się i układa `window.Content`, a nie okno.
- Font Roboto Flex działa w teście, gdy oba pliki `.ttf` są w csproj testów jako `Resource` z `Link="Resources\Fonts\%(Filename)%(Extension)"`. Po dodaniu usuń stary `*.g.resources` z `obj` albo zbuduj od nowa: przyrostowy build go nie odświeżył.

**Ryzyka.** Pliki mają CRLF w katalogu roboczym: po każdej zmianie sprawdź `git diff --stat`. Pole traci fokus DOM przy zmianie okna: wracając, Shell ustawia go jeszcze raz.

## Verification

Plan powstał na ALDER (płyta `B760 Pro RS/D4`), na commicie `87520b71`. Etap planu nie uruchomił pełnych testów. Uruchomił tylko dwie próby z Design Notes.

**Commands:**
- `git merge-base --is-ancestor 87520b71 HEAD` -- expected: kod 0.
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez nowych ostrzeżeń.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: kod 0 i trzy pliki w `artifacts/osk-panel/`. Całe wyjście zapisz do `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/1.7-dev-test-<k>.log`, a ścieżkę i każdy czerwony test wpisz do planu.
- w `web/`: `npm run contracts`, `npm run typecheck`, `npm test`, `npm run build:shell`, `npm run test:edge` -- expected: kod 0 dla każdej komendy; nowe zrzuty w `artifacts/l3-settings/`.
- `git diff --exit-code 87520b71 -- tests/fixtures/home-before-1.5 tests/fixtures/config-v0.3.0 tools/samples/config` -- expected: kod 0.
- `tools/run-gates.ps1 -Ref 1.7` -- expected: ostatnia linia `GATE PASS`. Uruchom raz, po ostatniej zmianie kodu, w tle, z limitem co najmniej 60 min.

**Manual checks (if no CLI):**
- Otwórz trzy obrazy z `artifacts/osk-panel/` i porównaj z DESIGN `osk-extra-row`: rząd nad literami, linia pod nim, włączone `Aa` na tle `text-2`, wielkie litery na klawiszach, brak uciętych napisów.
- Otwórz zrzuty `text` i `text-error` i porównaj z ekranami 1 i 3 makiety: obrys pola, karetka, błąd w miejscu nazwy pola, brak drugiego fokusu.

**Live (not-applicable: live checks off):**
- Wpisanie imienia i nazwy kafelka pilotem w działającej aplikacji; log nie ma wartości, końca procesu ani nowego startu -- `not-applicable`, powód `live checks off`; best-effort w akceptacji epiki na UM760.
- Pisanie fizyczną klawiaturą w polu: fokus klawiatury dostaje WebView2 shella -- `not-applicable`, powód `live checks off`.
- Klik prawdziwej myszy w polu i na klawiszach -- `not-applicable`, powód `live checks off`.
- Klawiatura nad Netflixem i nad oknem obcej aplikacji bez zmian -- `not-applicable`, powód `live checks off`.
- Ostrość panelu i pola na telewizorze -- `not-applicable`, powód `live checks off`; best-effort w akceptacji epiki na UM760.

**Wyniki budowy (2026-12-24, ran on ALDER, płyta `B760 Pro RS/D4`):**

Logi są w `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/`.

| Komenda | Kod | Commit | Wynik |
| --- | --- | --- | --- |
| `git merge-base --is-ancestor 87520b71 HEAD` | 0 | `a01249f1` | |
| `dotnet build MediaStation.slnx` (`1.7-dev-build.log`) | 0 | `a01249f1` | 0 błędów; ostrzeżenia tylko w plikach testów sprzed ticketu |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (`1.7-dev-test-1.log`) | 2 | `a01249f1` | 6780, 2 czerwone: `CompositionRootStartupOrderTests.The_loop_publishes_the_settings_and_their_results_through_the_bridge`, `CompositionRootStartupOrderTests.The_shell_window_subscribes_navigation_once_per_event_through_the_bridge`; naprawione w `9a501239` |
| w `web/`: `npm run contracts`; `npm run typecheck` | 0; 0 | `6e2b650a` i zmiany webowe przed `2acfd180` | |
| w `web/`: `npm test` (`1.7-dev-test-2.log`) | 0 | jak wyżej | 2593 zielone |
| w `web/`: `npm run build:shell` | 0 | jak wyżej | |
| w `web/`: `npm run test:edge` (`1.7-dev-test-3.log`, `1.7-dev-test-4.log`) | 1; 1 | jak wyżej | 141 z 142; czerwony w obu: `shell-settings.edge.test.ts` „walks with the remote to the name field, and the new name is in the greeting” (test bez fokusu strony; naprawiony w `2acfd180`) |
| `npx vitest run --config vitest.edge.config.ts page/edge/shell-settings.edge.test.ts` | 0 | przed `2acfd180` | 7/7; wcześniej dwa biegi samego przypadku „walks with the remote” z sondą fokusu, oba czerwone |
| `dotnet build MediaStation.slnx` (`1.7-dev-build-2.log`) | 0 | `2acfd180` | 0 błędów, 18 ostrzeżeń jak wyżej |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (`1.7-dev-test-5.log`) | 0 | `2acfd180` | 6792/6792; trzy obrazy w `artifacts/osk-panel/` |
| w `web/`: `npm test` (`1.7-dev-test-6.log`) | 0 | `2acfd180` | 2593/2593 |
| `git diff --exit-code 87520b71 -- tests/fixtures/home-before-1.5 tests/fixtures/config-v0.3.0 tools/samples/config` | 0 | `2acfd180` | |
| `tools/run-gates.ps1 -Ref 1.7` (`1.7-dev-gate-1.log`) | 0 | `4f8251d9` | `GATE PASS`; .NET 6792, vitest 2592, vitest-edge 142, node 394, selftest 5572, check 1938; 0 czerwonych; `npm-test-edge` zielony; ostatnia linia `GATE PASS`; 2108 s (suma kroków z logu) |

Testy celowane w trakcie budowy (`dotnet test ... -p:SkipWebBuild=true`, filtr z `Category!=Desktop`; `npx vitest run` na zmienionych plikach): przed commitami części A–E biegi Core (ostatnie 830 z 1 czerwonym przed powstaniem fixtury), `OskPanelBeforeTests` 1/1 na bazie `fd430c16` i w drzewie, `TextFieldPrivacy` 1/1, `ShellTextFieldBridge` 7/7, `OskPanelImage` 3/3; vitest 282/282 na `af85ade1`; po review Core 353/353, `CompositionRootStartupOrderTests` 22/22, `OskPanelImageTests` 4/4.

**Naruszenia reguły bramki (moje, gdy mutex bramki był zajęty):**
- Jeden bieg `npx vitest run shell/src/main.test.ts` (ok. 1 s).
- Dwa biegi `dotnet build MediaStation.slnx` (ok. 21:30), które przez `BuildWeb` uruchamiają `dotnet test --filter Category=SchemaExport`, eksport kontraktów i typecheck. Pierwszy miał 1 błąd C#, drugi kod 2 z `npm run typecheck`.

**Obrazy (sprawdzone wzrokiem):** `artifacts/osk-panel/name-row-1x.png` (rząd `Aa - . '` nad literami, linia, włączone `Aa`, wielkie litery, Roboto Flex); `artifacts/l3-settings/pl-text-1.png`, `pl-text-error-1.png`, `en-tile-name-1.png` (obrys, karetka, błąd w miejscu nazwy pola, jeden fokus).

**Macierz I/O:** każdy wiersz ma test (Core, App, vitest albo L3).

**Live:** wszystkie punkty z listy wyżej: `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built

Ran on ALDER (płyta `B760 Pro RS/D4`), 2026-12-24. `bmad-build-auto` jest wycofywany na rzecz `bmad-agent-dev` w trybie auto.

**Co powstało:** pole tekstowe w ustawieniach z klawiaturą ekranową dla imienia w powitaniu i nazwy kafelka (cel `shell`, rząd `Aa - . '`, „Gotowe” zapisuje, Wstecz i Home cofają, wynik zapisu także po zamknięciu klawiatury), sekcja Ogólne, wiersz „Nazwa”, kursor w shellu znika po 3 s.

**Pliki:**
- `src/MediaStation.Core/` -- reguła tekstu i preferencje `userName` i `tiles.title`, kontrakty pola, `Orchestrator.TextField.cs`, teksty `pl` i `en`.
- `src/MediaStation.App/` -- rząd `name` i `Aa` w panelu klawiatury, ShellBridge jako ujście tekstu, komunikaty i Intents, `FocusOskDone`.
- `web/shell/src/` -- `textField.ts`, `TextRow.tsx`, stan pola w `settingsNav.ts`, układ i style.
- `web/page/edge/shell-settings.edge.test.ts`, testy w `tests/` i fixtura `osk-panel-before-1.7.json`.
- Architektura i `.memlog.md` -- znaczniki `[zbudowane, ticket 1.7]`.

**Review (thorough):** 37 uwag; 26 wierszy `patch` (11 medium, 15 low), 11 `reject` (low), 0 `defer`.

Odrzucone:
- BH-2: znaki po „Gotowe” giną -- zapis trwa milisekundy, naprawa to nowa blokada edycji.
- BH-3: Enter po samym Backspace wpisuje literę -- zgodne z planem i EXPERIENCE.
- BH-4, EC-3: licznik panelu po kliku w polu -- skutek to tylko `Aa`, naprawa to nowa wiadomość.
- BH-5: klawiatura bez pola po przeładowaniu shella -- wymaga awarii strony, Wstecz ją zamyka.
- EC-4: karetka poza widokiem -- pole mieści zwykłe 40 znaków.
- EC-5: `textOpen` trafia do drugiego pola -- wymaga dwóch otwarć w kilka milisekund.
- IA-1: brak testu prawdziwego okna z WebView2 -- live checks off, akceptacja epiki.
- IA-3: test obrazu nie sprawdza ostrości -- ocena na obrazach i telewizorze.
- IA-5: test kursora nie widzi kursora -- sprawdza klasę, reguła CSS była przed ticketem.
- IA-6: polskie klawisze przy języku angielskim -- sprzed ticketu, epic-wersja-angielska.

**Follow-up review:** `false`. Załatano więcej niż jedną uwagę medium, ale każda to test albo strażnik źródła, które przeszły w pełnym biegu i w bramce; nie da się nazwać konkretnego niesprawdzonego ryzyka w kodzie.

**Weryfikacja:** `GATE PASS` na `4f8251d9`; szczegóły w `## Verification`.

**Ryzyka i uwagi:**
- Fokus WebView2 przy `textOpen` (fizyczna klawiatura, karetka po kliku) i prawdziwa klawiatura nad prawdziwym shellem nie były sprawdzone na żywo (`live checks off`).
- Fizyczna klawiatura: po samym kasowaniu (bez litery) Enter wpisuje literę z panelu. EXPERIENCE mówi tylko o pierwszej literze.
- Klawisze „Gotowe”, „Usuń”, „Spacja” są po polsku także przy języku angielskim (zaplanowane w epic-wersja-angielska).
