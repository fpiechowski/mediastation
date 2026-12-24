---
title: 'Użytkownik przestawia kafelki w zakładce pilotem'
type: feature
ticket: '6'
created: '2026-12-24'
status: built
baseline_revision: 'acc00bec7ef93cf47237f46900576296729ec650'
route: full
route_source: pinned
risk: low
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
deferred: []
---

<intent-contract>

## Intent

**Traces:** E01-REQ-10, E01-REQ-18, OKR-1, INV-1, INV-5

**Problem:** Użytkownik nie może zmienić kolejności kafelków z pilota. Kolejność daje tylko ręczna edycja `apps.json`.

**Approach:** Strona kafelka dostaje wiersz „Zmień kolejność” i tryb przesuwania. Core zapisuje kolejność zakładki w polu `order` pliku `preferences.json` i po udanym zapisie układa według niej snapshot i komunikat `settings`.

## Boundaries & Constraints

**Always:**
- INV-1: zmiana działa od razu. Ten ticket robi to bez restartu MediaStation i bez widoku pulpitu (AD-25).
- INV-5: bez pola `order` kolejność jest taka jak dziś, a snapshot jest taki sam jak przed ticketem.
- `apps.json` zostaje bajt w bajt bez zmian. Kafelki w tle działają dalej.
- Orchestrator zmienia kolejność dopiero po `PreferencesChanged`. Nieudany zapis zostawia starą kolejność.
- Zapis rusza tylko `order.<zakładka>`. Inne zakładki i nieznane pola zostają w pliku.
- Fokus i przesuwany wiersz mają klucz `appId`, nigdy indeks. Zmienia je tylko czysty reducer. Na ekranie jest najwyżej jeden fokus.
- Każda prośba `setTileOrder` dostaje dokładnie jeden `settingResult`.
- Każdy nowy tekst jest w `strings.pl.json` i `strings.en.json`.
- Testy .NET biegną z filtrem `Category!=Desktop`.

**Never:**
- Nazwa kafelka, imię i pole tekstowe (1.7). Język i start z Windows (1.8).
- Przeniesienie kafelka do innej zakładki, `setTileCategory`, dodawanie i usuwanie kafelków, `SetAppRegistry` (epic-wlasne-kafelki).
- Uwagi z 1.5: `settingResult` dla zastąpionego ukrycia, zamykanie menu aplikacji myszą, czas znikania kursora.
- Zmiana kolejności `_apps` w Orchestratorze: używają jej start i okna.
- Nowy kod w unii `SettingErrorCode`. Nowe pole w snapshocie albo w `SettingsTile`.
- Live check, aplikacja, Edge z oknem i konto Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E01-REQ-10 | Strona kafelka | Strona kafelka `plex`, drugiego z 2 w Video | Pod przełącznikiem stoi „Zmień kolejność” z wartością „2 z 2 w zakładce Video”; Góra i Dół zmieniają wiersz i stają na krańcach; strona zawsze otwiera się na przełączniku | brak |
| E01-REQ-10 | Podniesienie | OK (`press`) na „Zmień kolejność” | Panel ze zdaniem pomocy i samą zakładką kafelka; wiersz podniesiony, ikona `swap_vert`, „Miejsce 2 z 2”; brak Intentu | Zapis kolejności tej zakładki w toku: OK nic nie robi |
| E01-REQ-10 | Przesunięcie | Góra albo Dół | Wiersz zamienia się miejscem z sąsiadem, także ukrytym; na krańcu zostaje; Lewo i Prawo nic nie robią | brak |
| E01-REQ-10 | Odłożenie | Góra, OK | Jeden `changeSetting{setTileOrder, category, appIds}` ze wszystkimi kafelkami zakładki; lista sekcji Kafelki w nowej kolejności, fokus na przesuniętym wierszu | Wiersz „Nieudany zapis” |
| E01-REQ-10 | Odłożenie bez zmiany | OK na starym miejscu | Fokus na tym wierszu, bez Intentu i bez „Zapisano” | brak |
| E01-REQ-10 | Anulowanie | Góra, Wstecz | Stara kolejność, fokus na tym samym wierszu listy, bez Intentu | brak |
| E01-REQ-10 | Home | Góra, Home | Ekran główny ze starą kolejnością, fokus na „Ustawienia”, bez Intentu | brak |
| E01-REQ-10, INV-1 | Zapis | `setTileOrder{video, [plex, netflix]}` | `ApplyPreferenceChange`, a po `PreferencesChanged`: `order.video` w pliku, snapshot i `settings` w nowej kolejności, `settingResult ok` | Następny wiersz |
| E01-REQ-18 | Nieudany zapis | `CommandFailed{PreferencesWriteFailed}` | Lista wraca do starej kolejności, fokus zostaje na tym kafelku, stoi „Nie udało się zapisać. Spróbuj jeszcze raz.” | brak |
| E01-REQ-10 | Ta sama kolejność | Prośba równa obecnej, żaden zapis tej zakładki nie trwa | `settingResult ok` bez zapisu | brak |
| E01-REQ-10 | Zła lista | `appIds` ma brak, powtórzenie, `null`, nieznany kafelek albo kafelek innej zakładki | `settingResult{ok: false, unknownTile}` bez zapisu; Shell pokazuje tekst nieudanego zapisu | Brak zmiany stanu |
| E01-REQ-10 | Zła koperta | Brak `appIds` albo nieznana `category` | Most odrzuca wiadomość z wpisem w logu | Brak zmiany stanu |
| E01-REQ-10 | Nowy wpis | `apps.json` ma nowy wpis, `order` go nie ma | Wpis stoi na końcu swojej zakładki; kilka nowych wpisów ma kolejność z pliku | brak |
| E01-REQ-10 | Stary wpis | `order` ma `appId`, którego nie ma w rejestrze albo który ma inną zakładkę | `appId` jest pomijany, reszta zachowuje kolejność | brak |
| E01-REQ-10 | Zły `order` | `order` nie jest obiektem; zakładka nie jest listą; element nie jest tekstem albo się powtarza | `warn preferenceIgnored` ze ścieżką `$.order`, `$.order.video` albo `$.order.video[1]`; dobre elementy działają; nieznana zakładka jest pomijana bez wpisu | brak |
| E01-REQ-10 | Ukryty kafelek | Ukryty kafelek w środku `order` | Zajmuje miejsce na liście ustawień; po pokazaniu stoi tam na ekranie głównym | brak |
| INV-5 | Bez wyboru | `preferences.json` bez `order` | Kolejność z `apps.json` | brak |
| E01-REQ-10 | Klik w trybie | Lewy klik na podniesionym wierszu; na innym wierszu albo sekcji | Jak OK; nic | brak |

</intent-contract>

## Code Map

**Core**
- `src/MediaStation.Core/Config/Preferences.cs` -- `Tiles` to wzór dla `Order`: własność `init`, pusta stała przed `NewInstall` (inaczej jest `null`), ręczne `Equals`. Unia `PreferenceChange` z `kind`.
- `src/MediaStation.Core/Config/PreferencesReader.cs` -- `Tiles(file, ignored)` to wzór odczytu; `Text(node)` daje tekst albo `null`, także przy połowie pary zastępczej.
- `src/MediaStation.Core/Config/SettingsReducer.cs` -- `Object(parent, name)` tworzy brakujący obiekt; dodaj gałąź w `switch`.
- `src/MediaStation.Core/Config/ShellSnapshotFactory.cs` (`Apps`), `src/MediaStation.Core/Orchestrator/Orchestrator.cs` (`Snapshot()`), `Orchestrator.Settings.cs` (`SettingsState()`) -- trzy miejsca, które podają kafelki w kolejności rejestru.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Settings.cs` -- `_tileWrites` i `TileWrite` wiążą `cmdId` z odpowiedzią; `WriteTile` dokłada wartości startu (DW-590); `Answer` i `Failure` budują wynik.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Preferences.cs` -- `OnPreferencesChanged` wysyła snapshot i `settings` tylko przy zmianie ukrycia. `Orchestrator.Failures.cs:25` woła `OnTileWriteFailed`.
- `src/MediaStation.Core/Contracts/ShellSettings.cs` -- unia `SettingChange`. Eksport schematów i typy TS biorą ją same.
- `src/MediaStation.App/Shell/ShellMessageGate.cs`, `src/MediaStation.App/Config/PreferencesStore.cs` -- bez zmian: bramka już odrzuca zły `change`, a Store stosuje każdą zmianę.
- `src/MediaStation.App/Config/ConfigLoader.cs` -- `WithPreferences` pisze `preferenceIgnored`; tu dochodzi `settingOverridden` (AD-24, „Wartość skuteczna”).

**Shell**
- `web/shell/src/settingsNav.ts` -- cała nawigacja. `pending` ma dziś klucz `appId` i tylko `hidden`. Strona kafelka ma dziś jeden wiersz. `dialogStep` to wzór dla osobnego kroku trybu. `closeSettings` gubi stan ekranu, więc Home anuluje tryb bez nowego kodu.
- `web/shell/src/SettingsScreen.tsx` -- `TileList` i strona kafelka; `SettingRow.tsx` -- jeden wiersz.
- `web/shell/src/layout.ts` -- `listOffset(groups, index)` liczy przewinięcie dla `PANE_HEIGHT`.
- `web/shell/src/focus.ts` -- `applyClick` ma jawną listę celów ustawień; dodaj nowy cel. `tilesOf` bierze kolejność ze snapshotu, więc ekran główny nie potrzebuje zmian.
- `web/shell/src/tokens.css` -- `.setting-row--focused`, `.pane`, `--elevation-lift`, `--space-4`.
- `web/shell/src/bridge.ts`, `App.tsx` -- bez zmian.

**Testy, które się zmieniają**
- `tests/MediaStation.Core.Tests/OrchestratorSettingsTests.cs` -- `No_setting_change_ends_a_process_or_changes_a_window` wymaga próbki każdej zmiany z unii.
- `web/shell/src/SettingsScreen.test.tsx` -- kształt `pending` i jeden wiersz na stronie kafelka. `web/page/edge/shell-settings.edge.test.ts` -- `.setting-row__value` na stronie kafelka ma teraz dwa elementy.
- Bez zmian zostają: `tests/fixtures/home-before-1.5/` i `TilePreferencesTests.Without_a_hidden_tile_the_first_snapshot_is_the_one_from_before_the_change` (dowód INV-5).

## Tasks & Acceptance

**Execution:**

*A. Kolejność w Core*
- [x] `src/MediaStation.Core/Config/Preferences.cs`, `PreferencesReader.cs`, `SettingsReducer.cs` -- dodaj `Order` (zakładka → lista `appId`, równość przez wartość), zmianę `TileOrderPreference(Category, AppIds)` z `kind` `setTileOrder`, odczyt z `preferenceIgnored` i zapis całej listy jednej zakładki -- pole `order` z AD-24.
- [x] `src/MediaStation.Core/Config/TileOrder.cs` -- nowa czysta funkcja: kafelki rejestru i `Order` dają kolejność skuteczną -- jedna reguła dla snapshotu, `settings` i sprawdzenia prośby.
- [x] `src/MediaStation.Core/Config/ShellSnapshotFactory.cs`, `src/MediaStation.Core/Orchestrator/Orchestrator.cs` -- ułóż kafelki funkcją `TileOrder` -- pierwszy snapshot też ma nową kolejność, więc kafelki nie skaczą przy starcie.
- [x] `src/MediaStation.App/Config/ConfigLoader.cs` -- wpis `info settingOverridden {key: "order.<zakładka>"}`, gdy kolejność skuteczna różni się od kolejności z rejestru -- AD-24; to pierwszy wybór, który zakrywa plik techniczny.
- [x] `tests/MediaStation.Core.Tests/TileOrderTests.cs` (nowy plik) -- pokryj wiersze „Nowy wpis”, „Stary wpis”, „Zły `order`”, „Ukryty kafelek” i „Bez wyboru”, zapis jednej zakładki przy nieznanych polach i wpis `settingOverridden` -- L0.

*B. Prośba i odpowiedź*
- [x] `src/MediaStation.Core/Contracts/ShellSettings.cs` -- dodaj `SetTileOrder(AppCategory Category, IReadOnlyList<string> AppIds)` z `kind` `setTileOrder`; opisz w `ShellSettings`, że `tiles` mają kolejność skuteczną -- AD-26.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Settings.cs`, `Orchestrator.Preferences.cs`, `Orchestrator.Failures.cs` -- obsłuż `SetTileOrder`; zamień `TileWrite` na wspólny zapis `cmdId` → (`changeId`, `PreferenceChange`); wyślij snapshot i `settings`, gdy zmieni się kolejność skuteczna -- reguły w Design Notes.
- [x] `tests/MediaStation.Core.Tests/OrchestratorSettingsTests.cs`, `CoreMessageContractTests.cs`, `ShellSettingsBridgeTests.cs`, `SettingsOnDiskTests.cs` -- pokryj wiersze „Zapis”, „Nieudany zapis”, „Ta sama kolejność”, „Zła lista” i „Zła koperta”; kopertę `setTileOrder`; wartości startu przy zmianie kolejności (DW-590); zapis prawdziwym Store na `config-v0.3.0`, ponowny odczyt i trzy pliki techniczne bajt w bajt -- E01-REQ-10, E01-REQ-18, INV-5.

*C. Shell*
- [x] `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- dodaj teksty z Design Notes -- E01-REQ-13 pilnuje obu języków.
- [x] `web/shell/src/settingsNav.ts`, `focus.ts` -- drugi wiersz strony kafelka, tryb przesuwania, `pending` dla obu rodzajów zmian, nowy cel kliku -- reguły w Design Notes.
- [x] `web/shell/src/SettingsScreen.tsx`, `SettingRow.tsx`, `layout.ts`, `tokens.css` -- wiersz „Zmień kolejność” i panel trybu według `setting-row-moving` i ekranu 5 makiety -- E01-REQ-10.
- [x] `web/shell/src/settingsNav.test.ts`, `focus.test.ts`, `SettingsScreen.test.tsx`, `layout.test.ts` -- pokryj wiersze matrycy, które dotyczą Shella, w tym `long` i `repeat` na OK, nowy kształt `pending` i teksty `en` -- testy bez DOM (AD-13).
- [x] `web/page/edge/shell-settings.edge.test.ts` -- strona `move` w teście zrzutów (`pl`, `en`, trzy skale) i nowy przypadek: przesunięcie, OK, Intent, `settingResult`, nowa kolejność na ekranie głównym; podniesiony wiersz cały w panelu na liście 14 kafelków -- L3 na zbudowanym Shellu.

*D. Dokumenty*
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- oznacz `[zbudowane, ticket 1.6, <data> (auto)]`: pole `order` i `settingOverridden` w AD-24, kolejność w tabeli AD-25, `setTileOrder` w AD-26; dopisz „od ticketu 1.6” w punktach „Zmiana w initiative-shell-moonlight-settings” AD-3 (kolejność z wyborów) i AD-11 (kolejność wpisów w pliku jest tylko domyślna); dodaj wpis `event`. Nagłówki AD-24, AD-25 i AD-26 zostają `[do zbudowania]` -- „Zmiana AD w budowie”.

**Acceptance Criteria:**
- E01-REQ-10, OKR-1, INV-1: WHEN użytkownik odłoży wiersz na nowym miejscu i zapis się uda, MediaStation shall pokazać nową kolejność na ekranie głównym w tym samym procesie, bez komendy końca procesu i bez zmiany okna na wierzchu.
- E01-REQ-10: WHEN MediaStation wystartuje ponownie z zapisanym `order`, MediaStation shall pokazać tę kolejność już w pierwszym snapshocie.
- INV-5: WHILE `preferences.json` nie ma pola `order`, MediaStation shall wysyłać snapshot równy `tests/fixtures/home-before-1.5/snapshot.json` dla configu `config-v0.3.0`.
- INV-5: WHEN użytkownik zmieni kolejność, MediaStation shall zostawić `apps.json`, `input.json` i `settings.json` bajt w bajt bez zmian.
- E01-REQ-10: WHILE wiersz jest podniesiony, Shell shall rysować dokładnie jeden fokus i trzymać ten wiersz cały w panelu.
- E01-REQ-10: WHEN biegnie `npm run test:edge`, test shall zapisać zrzut trybu przesuwania w `pl` i `en` przy `deviceScaleFactor` 1, 1,5 i 3.

## Implementation Notes

2026-12-24, ALDER, etap dev. Commity: `8f48c493` (Core), `24bf00de` (Shell), `e5a6fac1` (dokumenty).

- Kolejność skuteczną daje jedna funkcja `TileOrder.Apply`. Używają jej snapshot, `settings`, sprawdzenie prośby i wpis `settingOverridden`. Kolejność `_apps` się nie zmienia.
- `StrictEnumConverter` czyta i pisze teraz także klucze słownika. Bez tego odczyt komendy `applyPreferenceChange` z polem `order` kończył się wyjątkiem. Wykrył to test `Preference_order_round_trips_with_the_tab_as_the_key`.
- W Shellu stan czekających zmian ma klucz `changeId`. Funkcja `tileRows(values, nav)` nakłada na listę kolejność z trybu albo kolejność, która czeka na wynik.
- `.pane--wide` ma teraz układ kolumny z odstępem `--row-gap`. Bez tego dwa wiersze strony kafelka się stykały. Pokazał to zrzut ekranu.
- Test L3 ma 36 zrzutów: doszła strona `move`.

## Plan Change Log

## Review Triage Log

### 2026-12-24 — Review pass
- verdicts: 26 findings — high 0, medium 1, low 15, false 10, maybe-false 0
- findings:
  - `[low]` `[reject]` (BH1) Wiersz „Zmień kolejność” nie pokazuje, że czeka na zapis — zapis trwa milisekundy; styl nieaktywny wymaga nowego stanu i nowego tekstu z powodem; przełącznik z 1.5 działa tak samo.
  - `[low]` `[reject]` (BH2) Panel obcina cień podniesionego wiersza — tak samo robi makieta (`.pane` ma `overflow:hidden`); sprawa tylko wyglądu.
  - `[low]` `[reject]` (BH3) Myszą można podnieść wiersz, ale nie przesunąć — matryca, wiersz „Klik w trybie”, tak stanowi; klik na podniesionym wierszu odkłada go bez zmiany, więc wyjście istnieje.
  - `[low]` `[reject]` (BH4) Tryb nie uzgadnia się z nową wiadomością `settings` (OK bez ruchu może nadpisać nowszą kolejność) — wymaga ręcznej edycji pliku i trwającego zapisu w czasie trybu; poprawka dodaje stan dla przypadku, którego nie pokazano. Kafelek nie może zniknąć z wiadomości, bo rejestr nie zmienia się w procesie.
  - `[low]` `[reject]` (BH5) Nowa kolejność gubi miejsca `appId`, których nie ma dziś w rejestrze — plan zapisuje całą listę zakładki; zachowanie starych `appId` wymaga reguły scalania; skutek to kafelek na końcu zakładki.
  - `[false]` `[reject]` (BH6) Rekordy zmian porównują listę przez referencję — żaden kod nie porównuje tych rekordów (przeszukane `src` i `tests`); równość ma tylko `Preferences`.
  - `[low]` `[patch]` (BH7) Brak testu w obie strony dla `ApplyPreferenceChange(TileOrderPreference)` — dodany `Write_of_the_order_round_trips_as_a_preference_change`.
  - `[low]` `[patch]` (BH8) Nazwy zakładek są mapowane w kilku miejscach — dodany test `The_reader_takes_back_the_list_that_a_change_writes_for_each_tab` po wszystkich wartościach `AppCategory`.
  - `[false]` `[reject]` (BH9) Po odmowie `unknownTile` Shell ma stare dane — rejestr jest stały w procesie, a `settings` przychodzi przy starcie Shella; Shell nie może mieć innego zbioru.
  - `[false]` `[reject]` (BH10) Liczby układu w CSS i TypeScript nie mają strażnika — `LIFTED_WHOLE` w teście L3 mierzy prawdziwy CSS na liście 14 kafelków, więc rozjazd daje czerwony test.
  - `[low]` `[patch]` (BH11) Brak testów dwóch rodzajów zapisu naraz — dodany test Core `A_hide_and_a_new_order_that_wait_together_each_get_their_own_answer`; OK i Wstecz w trybie pokrywa test reducera.
  - `[low]` `[reject]` (ECH1) Zmiana kolejności na dysku w czasie trybu, potem OK bez ruchu — to samo co BH4, ten sam powód.
  - `[medium]` `[patch]` (VG1) Brak testu Shella, w którym kolejność i ukrycie czekają naraz — dodany przypadek w `settingsNav.test.ts`.
  - `[low]` `[patch]` (VG2) Brak testu odczytu kolejności zakładki Audio — ten sam test po wszystkich zakładkach co przy BH8.
  - `[low]` `[patch]` (VG3) Komentarz `applySettingResult` mówi o zmianie zastąpionej przez nowszą — poprawiony.
  - `[low]` `[reject]` (IA1) Żaden test nie przechodzi przez obie strony granicy wiadomości — projekt testów L0–L3 tak dzieli; test wspólny wymaga nowego harnessu.
  - `[low]` `[reject]` (IA2) Brak końca procesu i zmiany okna jest dowiedziony tylko na komendach Orchestratora — to samo co IA1; komendy są jedyną drogą do procesów i okien.
  - `[false]` `[reject]` (IA3) Test restartu nie restartuje aplikacji — `ConfigLoader` i `ShellSnapshotFactory` to droga startu; live checks są wyłączone.
  - `[false]` `[reject]` (IA4) Dowodu INV-5 z fixture nie ma w diffie — istniejący test `TilePreferencesTests` idzie teraz przez `TileOrder` i przeszedł.
  - `[false]` `[reject]` (IA5) Bajty plików technicznych sprawdzone tylko po udanym zapisie — żaden kod tej zmiany nie pisze tych plików, także po błędzie.
  - `[false]` `[reject]` (IA6) Przy klawiaturze ekranowej nie ma fokusu — tak stanowią Design Notes („najwyżej jeden fokus”).
  - `[low]` `[reject]` (IA7) Sprawdzenie wiersza w panelu jest tylko pionowe i nie widzi cienia — to samo co BH2.
  - `[false]` `[reject]` (IA8) Zrzuty nie są porównane ze wzorcem — kryterium żąda zapisu zrzutów; porównanie z makietą zrobione wzrokiem.
  - `[low]` `[reject]` (IA9) Nieudany zapis sprawdzony tylko w reducerze i w Core — obie strony są pokryte; linia rysuje się jak w 1.5.
  - `[false]` `[reject]` (IA10) Fokus po Home w trybie nie jest sprawdzony — `focus.test.ts` („after Back and after Home…”) pokrywa tę samą drogę.
  - `[false]` `[reject]` (IA11) Zmiany, o które nie prosi kontrakt (`settingOverridden` tylko przy odczycie, klucz `changeId`, klucze słownika w enum, układ `.pane--wide`) — każda jest zadaniem planu albo jest potrzebna; dokument AD-24 mówi to samo co kod.

## Design Notes

Wszystkie decyzje niżej: 2026-12-24 (auto), etap planu.

**Kształty.**

```json
{ "order": { "video": ["plex", "netflix"] } }
{ "type": "changeSetting", "payload": { "changeId": "s1", "change": { "kind": "setTileOrder", "category": "video", "appIds": ["plex", "netflix"] } } }
```

**Kolejność skuteczna.** Stabilne sortowanie rejestru: klucz to miejsce `appId` w `order` jego własnej zakładki, a bez miejsca klucz jest największy. Puste `order` nie zmienia więc niczego, a nowe wpisy stoją na końcu w kolejności z pliku. Shell dzieli kafelki na zakładki sam, więc przeplot zakładek w snapshocie nie ma znaczenia.

**Orchestrator.**
- Prośba jest dobra tylko wtedy, gdy `appIds` to dokładnie wszystkie kafelki tej zakładki, każdy raz, także ukryte. Każda inna daje `unknownTile`.
- Zapis, który trwa: nowa prośba o tę zakładkę zawsze pisze. Store ma jedną kolejkę, więc wygrywa ostatnia. Każda prośba ma swój zapis, więc każda dostaje jeden wynik.
- `TileWrite` znika. Nowy rekord z `PreferenceChange` obsługuje oba rodzaje zmian, bo odpowiedź po zapisie jest ta sama. `LastTileWrite` szuka w nim `TileHiddenPreference`. Zachowanie ukrycia się nie zmienia.
- `OnPreferencesChanged` porównuje kolejność skuteczną, a nie pole, więc widzi też ręczną edycję pliku.

**Nawigacja.**
- Tryb to nowe pole stanu w widoku `pane` (np. `move: { category, appIds } | null`), a przesuwany kafelek to `row`. Gdy pole nie jest puste, każdą Action oprócz Home bierze osobna funkcja, jak dziś dialog.
- Po OK i po Wstecz użytkownik jest na liście sekcji Kafelki, z fokusem na tym wierszu. EXPERIENCE mówi to dla OK. Dla Wstecz mówi „przywraca stare miejsce”, więc wiersz zostaje w tej samej liście.
- Tylko `press` podnosi i odkłada wiersz. `repeat` Góry i Dołu przesuwa dalej, jak na zwykłej liście.
- `pending` dostaje klucz `changeId` i wartość `{ change, quiet }`. Zapytania „czy ten kafelek czeka” i „czy ta zakładka czeka” szukają po `change`. Lista pokazuje kolejność, która czeka na wynik; po błędzie wraca kolejność z `settings`.
- Zakładka z jednym kafelkiem też ma wiersz („1 z 1”). Tryb się otwiera, a przesunięcie nic nie robi.
- W trybie klik ma skutek tylko na podniesionym wierszu, bo fokus nie może z niego zejść. To ta sama reguła co przy dialogu.

**Rysunek.** Zdanie pomocy (`pane-note`) stoi nad listą i się nie przewija, więc użytkownik widzi je zawsze; `listOffset` dostaje wtedy mniejszą wysokość panelu. Wiersze w trybie nie mają strzałki `chevron_right`. Podniesiony wiersz: style fokusu, `--elevation-lift`, lewy odstęp `--space-4`, `z-index` nad sąsiadami, żeby cień było widać. Przy `shellOsk` tryb nie rysuje fokusu.

**Teksty.**

| Klucz | PL | EN |
| --- | --- | --- |
| `settings.tile.order` | Zmień kolejność | Change the order |
| `settings.tile.place` | {place} z {count} w zakładce {tab} | {place} of {count} in the {tab} tab |
| `settings.move.hint` | Góra i Dół przesuwają. OK odkłada. Wstecz cofa. | Up and Down move the tile. OK puts it down. Back cancels. |
| `settings.move.place` | Miejsce {place} z {count} | Position {place} of {count} |

**Ryzyka.** Pliki mają CRLF w katalogu roboczym: po każdej zmianie sprawdź `git diff --stat` (AGENTS.md, „Known pitfalls”). `Order` ma klucz enum: przebieg `SchemaExport` musi przejść dla `apply-preference-change`.

## Verification

Plan powstał na ALDER (płyta `B760 Pro RS/D4`), na commicie `b244c7ac`. Etap planu nie uruchamiał budowania ani testów.

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez nowych ostrzeżeń.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: kod 0. Całe wyjście zapisz do `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/1.6-dev-test-<k>.log`, a ścieżkę i każdy czerwony test wpisz do planu.
- w `web/`: `npm run contracts`, `npm run typecheck`, `npm test`, `npm run build:shell`, `npm run test:edge` -- expected: kod 0 dla każdej komendy; 36 zrzutów w `artifacts/l3-settings/`.
- `git diff --exit-code b244c7ac -- tests/fixtures tools/samples/config tools/cdp.mjs` -- expected: kod 0.
- `tools/run-gates.ps1 -Ref 1.6` -- expected: ostatnia linia `GATE PASS`. Uruchom raz, po ostatniej zmianie kodu, w tle, z limitem co najmniej 60 min.

**Manual checks (if no CLI):**
- Otwórz zrzuty `move` i porównaj je z ekranem 5 makiety: ikona `swap_vert` jako znak, a nie tekst; jeden fokus; brak uciętych napisów w `pl` i `en`.

**Live (not-applicable: live checks off):**
- Przestawienie kafelka pilotem w działającej aplikacji: ekran główny ma nową kolejność, a log nie ma końca procesu ani nowego startu -- `not-applicable`, powód `live checks off`.
- Przestawienie, gdy aplikacja działa w tle: aplikacja działa dalej -- `not-applicable`, powód `live checks off`.
- Wygoda i ostrość na telewizorze -- `not-applicable`, powód `live checks off`; best-effort w akceptacji epiki na UM760.

**Wyniki etapu dev** (ALDER, 2026-12-24). Logi testów są w `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/`.

| Komenda | Commit | Kod | Wynik |
| --- | --- | --- | --- |
| `git merge-base --is-ancestor b244c7ac HEAD` | `acc00bec` | 0 | worktree stoi na bazie |
| `dotnet build MediaStation.slnx --no-incremental` | `e5a6fac1` | 0 | 0 błędów, 18 ostrzeżeń, żadne w plikach tego ticketu |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` | `e5a6fac1` | 0 | 6707 z 6707, `1.6-dev-test-1.log` |
| `npm run contracts`, `npm run typecheck` | `e5a6fac1` | 0 | |
| `npm test` | `e5a6fac1` | 0 | 2553 z 2553, `1.6-dev-test-2.log` |
| `npm run build:shell`, `npm run test:edge` | `e5a6fac1` | 0 | 140 z 140, `1.6-dev-test-3.log` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` | drzewo `c8895ca7` | 0 | 6710 z 6710, `1.6-dev-test-4.log` |
| `npm run contracts`, `npm run typecheck` | drzewo `c8895ca7` | 0 | |
| `npm test` | drzewo `c8895ca7` | 0 | 2554 z 2554, `1.6-dev-test-5.log` |
| `npm run build:shell`, `npm run test:edge` | drzewo `c8895ca7` | 0 | 140 z 140, `1.6-dev-test-6.log`, 36 zrzutów |
| `git diff --exit-code b244c7ac -- tests/fixtures tools/samples/config tools/cdp.mjs` | `e5a6fac1`, drzewo `c8895ca7` | 0 | bez zmian |
| `tools/run-gates.ps1 -Ref 1.6` | `a5fa1a05` | 0 | `GATE PASS` (ostatnia linia), 2077 s kroków, `1.6-dev-gate.log` |

- W zapisanych przebiegach nie ma czerwonych testów. Przed commitem `24bf00de` jeden przebieg `test:edge` miał jeden czerwony test w `shell-settings.edge.test.ts` (stara asercja `.setting-row__value`); asercja jest poprawiona, a logu tego przebiegu nie zapisano.
- Matryca I/O: każdy wiersz ma test, który przeszedł w przebiegach wyżej.
- Zrzuty `move` (`pl`, `en`) porównane z ekranem 5 makiety: ikona `swap_vert` jest znakiem, fokus jest jeden, napisy nie są ucięte.

### Merge of master 2026-12-24

Scalenie na ALDER (płyta `B760 Pro RS/D4`): `master` `81122863` do gałęzi ticketu `0d4ed2ea`. Commit scalenia: `b9a075cb`.

**Konflikty** (lista w `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/1.6-dev-2-conflicts.txt`):
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/.memlog.md`: obie strony dopisały wpisy na końcu. Zostały wszystkie wpisy, najpierw wpis ticketu 1.6, potem pięć wpisów z `master`. Usunięte są tylko cztery linie znaczników. Każda linia z `master` jest w wyniku. Z linii gałęzi ticketu brakuje tylko starego znacznika `||||||| 2b74f611`, który usunął `master`. Plik zachował końce linii CRLF.

**Review:** nie, ponieważ jedyny plik z konfliktem jest w `_bmad-output/`.

**Bramka i pełne testy:** nie, decyzja Epic Leada: bramkę scalenia uruchomi on.

**Komendy:**
- `git merge-base --is-ancestor b244c7ac HEAD`, na `0d4ed2ea`: kod 0.
- `git merge --no-edit master`, na `0d4ed2ea`: kod 1 (konflikt).
- `git diff --name-only --diff-filter=U`, po rozwiązaniu, przed commitem: kod 0, brak wyjścia.
- `git diff --check`, przed commitem na `0d4ed2ea`: kod 0, brak wyjścia.
- `git grep -n -E "^(<<<<<<<|=======|>>>>>>>|\|\|\|\|\|\|\|)( |$)" -- <plik z konfliktem>`, przed commitem na `0d4ed2ea`: kod 1, brak wyjścia (brak znaczników).
- `git commit --no-edit`: kod 0, commit `b9a075cb`.
- `git merge-base --is-ancestor master HEAD`, na `b9a075cb`: kod 0.

## Auto Run Result

Status: built

**Zmiana.** Strona kafelka ma wiersz „Zmień kolejność” i tryb przesuwania. Core zapisuje kolejność zakładki w `order` pliku `preferences.json`. Po udanym zapisie snapshot i `settings` mają nową kolejność, bez restartu.

**Pliki.**
- `src/MediaStation.Core/Config/TileOrder.cs` (nowy): kolejność skuteczna.
- `Config/Preferences.cs`, `PreferencesReader.cs`, `SettingsReducer.cs`: pole `order`, jego odczyt i zapis.
- `Config/ShellSnapshotFactory.cs`, `Orchestrator/Orchestrator*.cs`: kolejność w snapshocie i w `settings`, prośba `setTileOrder`, wspólny rekord zapisu.
- `Contracts/ShellSettings.cs`, `StrictEnumConverter.cs`: `SetTileOrder` i klucze słownika z enum.
- `Strings/strings.*.json`: cztery nowe teksty.
- `src/MediaStation.App/Config/ConfigLoader.cs`: wpis `settingOverridden`.
- `web/shell/src/`: nawigacja trybu, wiersz i panel (`settingsNav.ts`, `focus.ts`, `SettingsScreen.tsx`, `SettingRow.tsx`, `layout.ts`, `tokens.css`).
- Testy .NET, vitest i L3 dla tych zmian.
- Architektura i `.memlog.md`: znaczniki „zbudowane, ticket 1.6”.

**Review** (thorough, cztery soczewki, 26 uwag):
- Poprawki (4 wpisy): `medium` 1 (brak testu dwóch czekających zmian naraz), `low` 3 (round trip `TileOrderPreference`, odczyt każdej zakładki, stary komentarz). Zmiany są w testach i w jednym komentarzu.
- Odroczone: brak.
- Odrzucone, z powodem: BH1 (stan trwa milisekundy), BH2 i IA7 (cień obcina też makieta), BH3 (matryca tak stanowi), BH4 i ECH1 (przypadek prawie nieosiągalny), BH5 (cała lista to decyzja planu), BH6 (nic nie porównuje tych rekordów), BH9 (rejestr jest stały w procesie), BH10 (test L3 mierzy CSS), IA1 i IA2 (podział testów L0–L3), IA3 (live checks off), IA4 (istniejący test pokrywa INV-5), IA5 (kod nie pisze plików technicznych), IA6 (Design Notes), IA8 (kryterium żąda zapisu zrzutów), IA9 (obie strony pokryte), IA10 (`focus.test.ts` pokrywa), IA11 (zmiany są potrzebne).

**Ponowny review:** nie (`followup_review_recommended: false`).

**Weryfikacja:** tabela w `## Verification`; pełna bramka `GATE PASS` na `a5fa1a05`.

**Ryzyka i uwagi.**
- Live checks: `not-applicable`, powód `live checks off`. Zachowanie w działającej aplikacji i na telewizorze nie jest sprawdzone.
- `master` (`81122863`) ma po bazie nowe commity z dokumentami. Próbne scalenie daje jeden konflikt: `architecture-mediastation/.memlog.md` (dwie dopisane linie na końcu).
