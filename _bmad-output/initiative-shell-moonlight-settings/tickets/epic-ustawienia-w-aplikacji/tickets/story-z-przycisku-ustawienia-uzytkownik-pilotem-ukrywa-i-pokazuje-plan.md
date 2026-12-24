---
title: 'Z przycisku „Ustawienia” użytkownik pilotem ukrywa i pokazuje kafelek'
type: feature
ticket: '5'
created: '2026-12-24'
status: built
baseline_revision: '598b08a82c5695dc62d853f656dfd043c91701b8'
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
deferred: []
---

<intent-contract>

## Intent

**Traces:** E01-REQ-04, E01-REQ-05, E01-REQ-06, E01-REQ-09, E01-REQ-10, E01-REQ-13, E01-REQ-14, E01-REQ-17, E01-REQ-18, OKR-1, INV-1, INV-2, INV-5, INV-7, INV-8

**Problem:** Użytkownik nie może ukryć kafelka z pilota, bo MediaStation nie ma ekranu ustawień. Zapis wyborów ma też trzy luki: przerwana podmiana gubi plik (DW-591), nieudany zapis migracji gubi imię i język (DW-590), a nieudany sygnał gotowości zamyka zapis także poza okresem próbnym.

**Approach:** Shell dostaje przycisk „Ustawienia”, ramę ustawień, sekcję Kafelki i stronę kafelka. Core trzyma ukrycie w swoim stanie, zmienia je dopiero po udanym zapisie i wysyła Shellowi komunikaty `settings` i `settingResult`. Store, bramka gotowości i pierwsza zmiana działają według AD-24. Teksty nowych ekranów pochodzą ze słowników `pl` i `en`, a lewy klik działa jak OK.

## Boundaries & Constraints

**Always:**
- INV-1: MediaStation stosuje zmianę ustawienia od razu. Ten ticket robi to bez restartu ekranu (AD-25).
- INV-2: kreator użyje tych samych ekranów. Panel i wiersze nie wiedzą, co stoi w lewej kolumnie.
- INV-5: aktualizacja zachowuje kafelki i logowanie do Netflixa. Przy pustych wyborach snapshot ekranu głównego jest taki jak przed ticketem.
- INV-7: `apps.json`, `input.json` i `settings.json` zostają bajt w bajt takie same. MediaStation dalej je czyta.
- INV-8: ticket spełnia linie Constraints specu MVP, których inicjatywa nie zmienia.
- Orchestrator zmienia wartość dopiero po `PreferencesChanged`. Nieudany zapis zostawia starą wartość.
- `preferences.json` pisze tylko `PreferencesStore`. Nieznane pola zostają w pliku.
- Core wysyła kod błędu i parametry, a nie zdanie. Zdanie składa Shell ze słownika.
- Shell zmienia fokus tylko w czystym reducerze. Fokus ma klucz po id, nigdy po indeksie. Na ekranie jest najwyżej jeden fokus.
- Czas w Store, w Core i w testach pochodzi ze wstrzykniętego `TimeProvider`.
- Testy biegną z filtrem `Category!=Desktop`.

**Never:**
- Kolejność kafelków (ticket 1.6), nazwa kafelka, pole tekstowe i imię (1.7), sekcja Ogólne (1.7 i 1.8).
- „Dodaj kafelek”, usuwanie, wybór zakładki, `elevated` (epic-wlasne-kafelki). `configRecovery` i kod 19 (epic-pilot-wersja-i-naprawa). `moonlight-session`, `link` i domyślnie ukryty `moonlight-app` (epic-hosty-moonlight).
- `SetAppRegistry` i `AppNotRegistered`: ukrycie i pokazanie ich nie używa (AD-25, tabela skutków).
- Tłumaczenie starych ekranów (epic-wersja-angielska). DW-592, DW-593 i DW-594.
- `File.Replace` w `PreferencesStore`; odczyt `.bak`, `.tmp` albo `last-good\` przy starcie.
- Nowy klucz w plikach technicznych. Lista ustawień w snapshocie.
- Nowa komenda w `tools/cdp.mjs` i osłabienie zakazu `Input.*` w trybie `fixture` (AD-19).
- Live check, aplikacja, Edge z oknem i konto Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E01-REQ-09 | Przycisk | Ekran główny z ofertą aktualizacji i bez niej | „Ustawienia” stoi między przyciskiem aktualizacji i zegarem; oferta go nie przesuwa | brak |
| E01-REQ-09 | Fokus w nagłówku | Góra z zakładek; Lewo; Prawo; Dół | „Ustawienia”; „Zaktualizuj”, gdy jest oferta, a bez niej bez zmian; „Ustawienia”; aktywna zakładka | brak |
| E01-REQ-09 | Oferta znika | Fokus na „Zaktualizuj”, snapshot bez oferty | Fokus na „Ustawienia” | brak |
| E01-REQ-09 | Wejście i lista | OK na „Ustawienia” | Sekcja Kafelki z treścią, fokus na liście sekcji; Góra i Dół stają na krańcu listy | brak |
| E01-REQ-09 | Panel | Prawo albo OK na sekcji; potem Lewo albo Wstecz | Fokus na zapamiętanym wierszu, za pierwszym razem na pierwszym; potem lista sekcji | Panel bez wierszy: fokus zostaje na liście |
| E01-REQ-09 | Wyjście | Wstecz z listy albo OK na „Ekran główny” | Ekran główny, fokus na „Ustawienia” | brak |
| E01-REQ-09 | Podstrona | Strona kafelka: Lewo; Wstecz | Nic; sekcja Kafelki z fokusem na tym samym wierszu | brak |
| E01-REQ-09 | Home | Home z listy, panelu, strony kafelka i dialogu | Ekran główny, fokus na „Ustawienia”; dialog nic nie zmienia | brak |
| E01-REQ-10, OKR-1 | Ukrycie, aplikacja nie działa | `changeSetting` z `setTileHidden{netflix, true}`, stan `NotRunning` | `ApplyPreferenceChange`; po `PreferencesChanged` snapshot bez kafelka, `settings` z `hidden: true`, `settingResult ok`; w pliku `tiles.netflix.hidden = true` | Wiersz „Nieudany zapis” |
| E01-REQ-10, OKR-1 | Pokazanie | Ukryty kafelek, `hidden: false` | Kafelek w snapshocie na starym miejscu, w pliku `false` | Wiersz „Nieudany zapis” |
| E01-REQ-10 | Dialog | Aplikacja w `background`, OK na przełączniku | Dialog „Ukryć kafelek?” z fokusem na „Anuluj”, bez Intentu; „Anuluj” i Wstecz: nic się nie zmienia | brak |
| E01-REQ-10 | Zgoda | `background`, zgoda, potem `ProcessExited` | Kolejno: `prepareClose` (tylko `web`), `StopApp`, koniec procesu, `ApplyPreferenceChange`, zniknięcie kafelka | Następny wiersz |
| E01-REQ-10 | Nieudane zamknięcie | Timeout `Stopping`; inna aktywna aplikacja; stan `Starting` albo `Foreground` | Kafelek zostaje, bez `ApplyPreferenceChange`; `settingResult{ok: false, appCloseFailed, name}`; przełącznik wraca i stoi tekst z EXPERIENCE | Tekst stoi do następnej zmiany albo do zamknięcia ustawień |
| E01-REQ-10 | Stop w toku | `Stopping` po `CloseApp`, przychodzi ukrycie | Ukrycie czeka na koniec tego samego stopu; drugi `StopApp` nie powstaje | Stop w ramach restartu: `appCloseFailed` |
| E01-REQ-10 | Ukryty nie startuje | `LaunchApp` ukrytego kafelka; start App z ukrytym kafelkiem | Intent odrzucony z wpisem `intentIgnored`; brak `ProbeExisting` dla tego wpisu | brak |
| E01-REQ-10 | Zła prośba | Nieznany `appId`; pusty `changeId`; nieznany `kind` | Nieznany `appId`: `settingResult{ok: false, unknownTile}`; dwa ostatnie most odrzuca z wpisem w logu | Brak zmiany stanu |
| E01-REQ-10 | Pusta zakładka | Jedna zakładka bez kafelka; żadnego kafelka | Zdanie pustej zakładki z EXPERIENCE; przy braku kafelków `focusRequest.default` stawia fokus na „Ustawienia” | brak |
| E01-REQ-10 | Kafelek z fokusem znika | Fokus na kafelku, snapshot już go nie ma | Pierwszy kafelek zakładki, a bez kafelków rząd zakładek | brak |
| E01-REQ-18 | Zapis udany | `settingResult ok` przy otwartych ustawieniach | „Zapisano” przez 3 s w miejscu `update-status`; nowy zapis liczy 3 s od nowa | brak |
| E01-REQ-18 | Nieudany zapis | `CommandFailed{PreferencesWriteFailed}` | Przełącznik wraca, stoi „Nie udało się zapisać. Spróbuj jeszcze raz.” | brak |
| E01-REQ-14 | Klik | Lewy klik na zakładce, kafelku, pozycji menu, przycisku, sekcji, wierszu i przycisku dialogu | Fokus na tym elemencie i ten sam Intent co po OK | Prawy i środkowy przycisk: nic |
| E01-REQ-14 | Klik bez skutku | Ruch wskaźnika; klik pod dialogiem albo menu; klik przy `shellOsk` | Fokus i Intenty bez zmian | brak |
| E01-REQ-06 | Przerwany zapis (DW-591) | Dom z `preferences.json`; kopia `config\` przed każdym krokiem i po ostatnim | `ConfigLoader.Load` na kopii daje całą starą albo całą nową treść, `InitialPreferences` = `null` | brak |
| E01-REQ-06 | Sam `.bak` i `.tmp` | Folder bez `preferences.json` i bez plików technicznych | Start jak nowa instalacja | brak |
| E01-REQ-06 | Udany zapis | Plik istnieje | Nowa treść; `.bak` ma bajty przeczytane z dysku; brak `.tmp` | brak |
| E01-REQ-06 | Zajęty plik | Plik otwarty w pierwszej próbie; plik otwarty w trzech próbach | Zapis udany; `PreferencesWriteFailed`. Odstęp prób 200 ms z zegara | Stara treść zostaje, brak `.tmp` |
| E01-REQ-06 | Krok `.bak` pada | Folder pod nazwą `preferences.json.bak` | `PreferencesWriteFailed`, stary plik bez zmian | Brak `.tmp` |
| E01-REQ-06 | Pierwsza zmiana (DW-590) | Zapis migracji nieudany, potem ukrycie | Jeden zapis z „Eliza”, `pl`, `done` i `tiles` | Gdy i on padnie, następna zmiana znów niesie wartości startu |
| E01-REQ-06 | Zły `tiles` w pliku | `tiles` nie jest obiektem; wpis nie jest obiektem; `hidden` nie jest `bool` | Kafelek widoczny i `warn preferenceIgnored {path}`; zapis zamienia tylko złą wartość na swojej ścieżce | brak |
| E01-REQ-04 | Sygnał nieudany poza próbą | Brak `install.json`; brak pliku próby; plik próby innej wersji | `OpenWrites`, `last-good\`, `ReadinessReported`; `warn preferencesWritesOpenedWithoutSignal`; bez `install.json` plik próby nie jest czytany | brak |
| E01-REQ-04 | Sygnał nieudany w próbie | Plik próby tej wersji; plik nieczytelny albo niepoprawny | `config\` bajt w bajt taki sam do końca procesu; `warn preferencesWritesHeld` z `probation` albo `probationUnreadable` | Każda zmiana daje `PreferencesWriteFailed` |
| E01-REQ-04 | `SupervisorRun` | Sztuczne dziecko i czas, sygnał nieudany | W próbie: trzy starty, rollback, `config\` bez zmian; poza próbą: dziecko żyje ponad 120 s i zapis się udaje | brak |
| E01-REQ-13 | Zły słownik | Klucz tylko w `pl`; różne parametry; kod używa klucza, którego nie ma | Build kończy się błędem, który podaje klucz | brak |
| E01-REQ-13 | Język | `pl`, `en`, `auto` przy polskim i innym Windows | `pl`, `en`, `pl`, `en` | brak |

</intent-contract>

## Code Map

**Zapis i gotowość**
- `src/MediaStation.App/Config/PreferencesStore.cs` -- `Write` → `ReadFile` → `SettingsReducer.Apply` → `Replace` (dziś `File.Replace` i `Recover`), szew `beforeReplace`, `Fail`. Jeden wątek, `StopBudget` 5 s.
- `src/MediaStation.App/Supervise/AtomicFile.cs` -- `WriteTemporary`, `TemporaryPath`, `WriteAllBytes`. Użyj ich do `.tmp` i `.bak`. Nie zmieniaj: test `The_atomic_write_flushes_to_disk_before_the_move` pilnuje tekstu.
- `src/MediaStation.App/Config/ConfigFileReader.cs` -- `Read(path, out bytes)` daje stan, tekst i surowe bajty z jednego odczytu.
- `src/MediaStation.App/Config/ReadinessGate.cs` -- `OnHomeScreen`, `Attach(openWrites, post)`, `Run`. Dziś nieudany sygnał kończy się na `preferencesWritesHeld`.
- `src/MediaStation.App/Config/ConfigLoader.cs`, `LastGoodCopy.cs` -- tylko do użycia w testach; bez zmian.
- `src/MediaStation.Core/Supervise/ProbationFile.cs` -- `Parse(text)`, `ProbationRecord(Version, RollbackTo, FailedStarts)`; porównanie wersji bez wielkości liter (prywatne `Same`).
- `src/MediaStation.App/Supervise/VersionFolderStore.cs:171` -- `ProbationFileStore(path).Read()`, `null` bez pliku. Pliku nie ma w projekcie testów, więc bramka dostaje delegat.
- `src/MediaStation.App/CompositionRoot.cs` -- 310–315 (sygnał, bramka, most), ok. 379 (pętla), ok. 513 (Store), 537 (`Attach`), 765 (`InstallContextFor`: `null` bez `install.json`), `Paths.Probation`.

**Core**
- `src/MediaStation.Core/Config/Preferences.cs` -- `Preferences`, unia `PreferenceChange` (`kind`), `InitializePreferences`. Testy porównują `Preferences` przez wartość.
- `src/MediaStation.Core/Config/SettingsReducer.cs`, `PreferencesReader.cs` -- zapis i odczyt pól; `ignored` daje ścieżki do `preferenceIgnored`.
- `src/MediaStation.Core/Config/ShellSnapshotFactory.cs` -- `FromConfig(result, rev)`, pierwszy snapshot (rev 0).
- `src/MediaStation.Core/Contracts/` -- `Messages.cs` (Intenty, `ErrorCode`), `AppCommands.cs` (`ApplyPreferenceChange`), `MessageTypes.cs` (`All`), `Envelope.cs`, `ContractJson.cs` (eksport schematów).
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs` -- `OrchestratorResult`, konstruktor (`_apps`), `Handle`, `Snapshot()`, `AnotherAppIsActive`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Preferences.cs` -- `OnReadinessReported` zeruje `_initialPreferences` po pierwszym wysłaniu. To jest przyczyna DW-590.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Stop.cs` -- `OnStop` (tylko `Background` i `Failed`; `web` przez `BeginClose`), `OnStopped(PendingStop)`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Failures.cs` -- `OnCommandFailed`, `OnProcessExited`, `EnterFailed` (kasuje korelacje stopu; tu trafia też timeout `Stopping` z `Orchestrator.Timers.cs`).
- `src/MediaStation.Core/Orchestrator/Orchestrator.Launch.cs` (`OnLaunchApp`), `Orchestrator.Startup.cs` (`ProbeExisting` dla każdego wpisu; ekran błędu configu).

**Pętla i most**
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs` -- kolejność: logi, dispatch, snapshot, Actions. Konstruktor ma ponad 40 użyć w testach, więc nowe parametry są opcjonalne.
- `src/MediaStation.App/Shell/ShellBridge.cs`, `ShellOutbox.cs`, `ShellMessageGate.cs` -- odpowiedź na `ready` to ostatni snapshot; snapshot ma jedno miejsce „wygrywa najnowszy”, Actions kolejkę; bramka ma jawną listę typów.

**Web**
- `web/shell/src/focus.ts` -- `FocusState`, `applyFocusRequest`, `reconcileMenu`, `reconcileUpdate` (dziś wraca na `tabs`), `applyAction`, `applyUpdateAction`, `applyMenuAction`.
- `web/shell/src/App.tsx`, `bridge.ts`, `Header.tsx`, `Placeholder.tsx`, `Tile.tsx`, `AppMenu.tsx`, `tokens.css` -- render i most; dziś bez obsługi myszy. `main.tsx` pokazuje kursor po ruchu przez 2 s; bez zmian.
- `web/scripts/contracts.mjs` -- usuwa z `web/contracts/generated/` każdy `.ts`, którego sam nie zrobił. `contracts:generate` woła `BuildWeb` w `src/MediaStation.App/MediaStation.App.csproj`, `npm run contracts` i bramka.
- `web/page/edge/shell-long-title.edge.test.ts` -- wzór testu L3 Shella (atrapa `window.chrome.webview`). Wysyła sam `snapshot`, bez `settings`, i musi dalej przechodzić, tak jak `tools/check-shell-long-title.ps1`.
- `web/page/edge/harness.ts` -- `openShell` ustawia okno 1920×1080 i skalę 1. Test zmienia skalę po otwarciu przez `cdp.send('Emulation.setDeviceMetricsOverride')`. `tools/cdp.mjs:296` w trybie `fixture` odrzuca `Input.*` poza zaufanymi klawiszami.
- `tools/check-update.ps1:1151` -- `Send-UpdateButtonKeys`: dwa razy Góra. Po tym tickecie ta droga prowadzi na „Ustawienia”.

**Testy przypięte, które się zmieniają**
- `tests/MediaStation.Core.Tests/ReadinessGateTests.cs` -- `A_failed_signal_holds_the_writes_with_a_warning`, `The_migration_reaches_the_disk_only_through_a_gate_that_opened`.
- `tests/MediaStation.Core.Tests/PreferencesStoreTests.cs` -- `A_replace_that_moved_the_old_file_away_puts_it_back` (znika), `A_disk_error_keeps_the_old_content_and_the_old_state` (teraz trzy próby, czas z atrapy).
- `tests/MediaStation.Core.Tests/PreferencesSourceTests.cs` -- `The_composition_root_gives_the_signal_and_the_steps_to_the_readiness_gate` (tekst konstruktora bramki).
- `CoreMessageContractTests`, `ShellSnapshotContractTests`, `ShellMessageGateTests`, `CompositionRootStartupOrderTests` -- listy kontraktów i kolejność.
- `focus.test.ts`, `Header.test.tsx`, `Placeholder.test.tsx`, `bridge.test.ts`, `tokens.test.ts`.
- Wzór dla `SupervisorRun`: `SupervisorRunPreferencesTests.cs` (`Stamps`, `BeforeStart`, `RunTwoFailuresThen`) i `CountingTimeProvider` z `SupervisorRunTests.cs`.

## Tasks & Acceptance

**Execution:**

*A. Stan sprzed zmiany (osobny commit, przed każdą zmianą w `src` i `web`)*
- [x] `tests/fixtures/home-before-1.5/` -- zapisz `snapshot.json` (config `tests/fixtures/config-v0.3.0`, puste wybory) i `tiles.html` (zakładki i kafelki z `Placeholder`), zrobione starym kodem -- dowód INV-5, że puste wybory nie zmieniają ekranu głównego.

*B. Zapis i gotowość (AD-24)*
- [x] `src/MediaStation.App/Config/PreferencesStore.cs` -- zapis w krokach: odczyt bajtów, `.tmp` z flush, `.bak` z przeczytanych bajtów (tylko gdy plik był), `File.Move` z nadpisaniem do trzech prób co 200 ms przez `TimeProvider`; po błędzie każdego kroku usuń `.tmp`; usuń `File.Replace` i `Recover`; szew działa przed każdym krokiem i po ostatnim -- DW-591.
- [x] `src/MediaStation.Core/Supervise/ReadinessDecision.cs` -- nowa czysta funkcja: sygnał, czy jest `install.json`, obecna wersja i odczyt pliku próby dają `open`, `openWithoutSignal` albo `held(reason)` -- tabela AD-24.
- [x] `src/MediaStation.App/Config/ReadinessGate.cs` -- po nieudanym sygnale przeczytaj raz plik próby przez delegat, tylko gdy jest `install.json`; wyjątek odczytu znaczy `probationUnreadable`; wpisz właściwy wpis w log; otwarcie bez sygnału ma te same kroki co po sygnale -- E01-REQ-04.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- podaj bramce wersję z `_install` i `new ProbationFileStore(Paths.Probation).Read` -- dziecko nigdy nie pisze i nie usuwa tego pliku (AD-17).
- [x] `tests/MediaStation.Core.Tests/PreferencesStoreTests.cs`, `PreferencesSourceTests.cs`, `ReadinessGateTests.cs`, `SupervisorRunPreferencesTests.cs` -- pokryj wiersze matrycy E01-REQ-04 i E01-REQ-06; zmień testy przypięte; dodaj test źródła bez `File.Replace` -- prawdziwy Store i folder tymczasowy.

*C. Stan w Core*
- [x] `src/MediaStation.Core/Config/Preferences.cs`, `PreferencesReader.cs`, `SettingsReducer.cs` -- dodaj `Tiles` (mapa `appId` → `hidden`, równość przez wartość), zmianę `setTileHidden` i odczyt z `preferenceIgnored`; zapis rusza tylko `tiles.<appId>.hidden` -- inne pola wpisu zostają dla nowszej wersji.
- [x] `src/MediaStation.Core/Contracts/AppCommands.cs` -- `ApplyPreferenceChange` dostaje opcjonalne wartości startu; reducer stosuje je przed zmianą, w jednym zapisie -- DW-590.
- [x] `src/MediaStation.Core/Contracts/ShellSettings.cs`, `Messages.cs`, `MessageTypes.cs`, `Envelope.cs`, `ContractJson.cs` -- dodaj `settings`, `settingResult`, Intent `changeSetting` i unię `SettingChange` z samym `setTileHidden` -- kształty są w Design Notes.
- [x] `src/MediaStation.Core/Config/LanguageRule.cs` -- czysta funkcja: wybór i język Windows dają `pl` albo `en` -- język Windows czyta App i podaje do Core.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Settings.cs` i istniejące pliki częściowe -- obsługa `changeSetting`, ukrycie czekające na stop, korelacja `cmdId` → `changeId`, `settings` przy starcie i po zmianie wyborów, odmowa `LaunchApp`, brak `ProbeExisting` dla ukrytego wpisu i `ProbeExisting` po pokazaniu, wartości startu aż do pierwszego `PreferencesChanged` -- reguły w Design Notes.
- [x] `src/MediaStation.Core/Config/ShellSnapshotFactory.cs` -- pierwszy snapshot bez ukrytych kafelków -- ukryty kafelek nie może mignąć przy starcie.
- [x] `tests/MediaStation.Core.Tests/OrchestratorSettingsTests.cs`, `TilePreferencesTests.cs`, `LanguageRuleTests.cs` (nowe pliki) i testy kontraktów -- pokryj wiersz „Język”, wiersze matrycy E01-REQ-10 i DW-590; test, że żadna `SettingChange` nie daje komendy końca procesu; test snapshotu z `home-before-1.5` -- AD-25, „Dowód”.

*D. Pętla i most*
- [x] `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs`, `src/MediaStation.App/Shell/ShellBridge.cs`, `ShellOutbox.cs`, `ShellMessageGate.cs`, `CompositionRoot.cs` -- wyślij kolejno snapshot, `settings`, `settingResult`, Actions; `settings` ma jedno miejsce „wygrywa najnowszy”; `ready` daje ostatni snapshot i ostatnie `settings`; `settingResult` sprzed `ready` przepada z wpisem w logu; bramka przyjmuje `changeSetting` -- AD-16.
- [x] `tests/MediaStation.Core.Tests/` (testy mostu, outboxa, bramki i pętli) -- kolejność, ponowne `ready`, odrzucenie pustego `changeId` i nieznanego `kind` -- bez WebView2.
- [x] `tests/MediaStation.Core.Tests/SettingsOnDiskTests.cs` -- Orchestrator z prawdziwym Store: ukrycie i pokazanie na folderze z `config-v0.3.0`; trzy pliki techniczne bajt w bajt takie same -- E01-REQ-05.

*E. Słowniki*
- [x] `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- teksty przycisku, ustawień, dialogu, zapisu i pustych zakładek -- wzór: EXPERIENCE „Voice and Tone”, a potem makieta.
- [x] `web/scripts/strings.mjs`, `web/scripts/contracts.mjs`, `web/contracts/strings.test.ts` -- walidator (klucze, parametry) i generator `web/contracts/generated/strings.ts` z typami kluczy i parametrów, wołany z `contracts:generate`; `contracts.mjs` nie usuwa tego pliku; test na klucz usunięty z `en` i na różne parametry -- `dotnet build` i `npm run contracts` kończą się wtedy błędem, a brak klucza w kodzie łapie `typecheck`. `web/vitest.config.ts` zbiera testy z `contracts/*.test.ts`, ale nie z `scripts/`.
- [x] `tests/MediaStation.Core.Tests/PolishLiteralGuardTests.cs` -- skan literałów z polską literą w `web/shell/src` (bez testów) i w plikach okna OSK; lista wyjątków podaje plik i dokładny literał; nieużywany wyjątek też jest błędem -- E01-REQ-13.

*F. Shell*
- [x] `web/shell/src/settingsNav.ts` -- czysty reducer ustawień: lista, panel, strona kafelka, dialog, zapamiętany wiersz, zmiana w toku po `changeId`, stan zapisu -- reguły w Design Notes.
- [x] `web/shell/src/focus.ts` -- strefa `settings` w nagłówku, wejście do ustawień, `reconcileUpdate` na „Ustawienia”, znikający kafelek, `default` bez kafelków, nowy `seq` zamyka ustawienia, funkcja `applyClick` -- klik i OK mają jedną ścieżkę.
- [x] `web/shell/src/bridge.ts`, `App.tsx` -- odbiór `settings` i `settingResult`, wysłanie `changeSetting`, zegar 3 s; do pierwszego `settings` język to `pl` -- stare testy L3 wysyłają sam snapshot.
- [x] `web/shell/src/SettingsScreen.tsx`, `SettingRow.tsx`, `Switch.tsx`, `Dialog.tsx`, `Header.tsx`, `Placeholder.tsx`, `Tile.tsx`, `AppMenu.tsx`, `tokens.css` -- render według DESIGN i makiety (ekrany 1–4), obsługa lewego kliku, puste zakładki ze słownika -- panel bez wiedzy o lewej kolumnie (INV-2).
- [x] `web/shell/src/*.test.ts(x)` -- pokryj wiersze matrycy E01-REQ-09, -10, -14, -18 i porównaj zakładki z `home-before-1.5/tiles.html` -- testy bez DOM (AD-13).
- [x] `web/page/edge/shell-settings.edge.test.ts` -- zbudowany Shell, zapisane `snapshot` i `settings`, `pl` i `en`; strony: nagłówek, lista sekcji, panel, strona kafelka, dialog; trzy skale; klik przez zdarzenie DOM na elemencie z `elementFromPoint` -- E01-REQ-17 i E01-REQ-14.

*G. Narzędzia i dokumenty*
- [x] `tools/check-update.ps1` -- w `Send-UpdateButtonKeys` dodaj Lewo po drugiej Górze i popraw komentarze; uruchom tylko `-SelfTest` -- live check zgubiłby przycisk aktualizacji.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- zmień znaczniki dwóch reguł AD-24 na `[zbudowane, ticket 1.5, <data> (auto)]` i usuń z nich część „Dziś”; oznacz zbudowane punkty AD-25 (ukrycie, tabela: ukrycie) i AD-26 (`settings`, `settingResult`, `changeSetting`, klik, słowniki, język); popraw „Zmiana w initiative-shell-moonlight-settings” w AD-3, AD-8 (klik), AD-16 i AD-17 (plik próby); dodaj wpis `event`. Nagłówki AD-24, AD-25 i AD-26 oraz `SetAppRegistry` zostają `[do zbudowania]` -- „Zmiana AD w budowie”.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- zamknij DW-590 i DW-591 z nazwami testów -- ticket je rozwiązuje.

**Acceptance Criteria:**
- E01-REQ-10, OKR-1, INV-1: WHEN użytkownik zatwierdzi ukrycie albo pokazanie kafelka, MediaStation shall zmienić ekran główny w tym samym procesie, bez komendy restartu, końca procesu i zmiany okna na wierzchu.
- E01-REQ-05, INV-7: WHEN użytkownik zmieni ustawienie, MediaStation shall zostawić `apps.json`, `input.json` i `settings.json` bajt w bajt bez zmian.
- INV-5: WHILE `preferences.json` nie ma pola `tiles`, MediaStation shall wysyłać snapshot ekranu głównego równy zapisowi z `tests/fixtures/home-before-1.5/snapshot.json`.
- INV-2: MediaStation shall rysować panel sekcji i stronę kafelka komponentami, które nie zależą od listy sekcji.
- INV-8: MediaStation shall po tym tickecie przechodzić całą bramkę `tools/run-gates.ps1`.
- E01-REQ-06: `PreferencesStore` shall nie zawierać wywołania `File.Replace`.
- E01-REQ-13: Shell shall brać każdy tekst ustawień, dialogu, przycisku „Ustawienia”, zapisu i pustej zakładki ze słownika w języku z komunikatu `settings`.
- E01-REQ-13: IF plik z `web/shell/src` albo okna OSK dostanie nowy literał z polską literą, THEN test L0 shall zakończyć się błędem z nazwą pliku i literałem.
- E01-REQ-17: WHEN biegnie `npm run test:edge`, test shall zapisać zrzut każdej strony ustawień w `pl` i `en` przy `deviceScaleFactor` 1, 1,5 i 3, a rozmiar PNG shall być równy rozmiarowi okna razy skala.

## Implementation Notes

- Maszyna: ALDER (płyta `B760 Pro RS/D4`).
- Część A: `tests/fixtures/home-before-1.5/` zapisał stary kod w osobnym commicie `2ee53162`, przed pierwszą zmianą `src` i `web`.
- `SettingResult` i `ShellSettings` to typy kopert, a nie `MessageTypes`. `ApplyPreferenceChange` ma opcjonalne `Preferences? Initial` (DW-590).
- Czekające ukrycia rozstrzyga stan aplikacji po każdym kroku (`SettleHides`), więc obejmuje to każdą ścieżkę końca stopu.
- `applyClick` ma parametr `shellOsk`. Shell przyjmuje `settings` z tym samym `rev` (jak snapshot), a odrzuca starsze.
- Ikona `moonlightGame` to `push_pin`. Odstęp `header__update-slot` to `--space-3` z DESIGN. Test HTML nagłówka porównuje bez przycisku ustawień.
- Pusta zakładka audio bierze tekst ze słownika, więc różni się od `tiles.html`; to celowe.
- Błąd znaleziony przez testy: `Preferences.NewInstall.Tiles` było `null` przez kolejność pól statycznych; poprawka `d929ea2b`.
- `.memlog.md` architektury ma starą linię konfliktu `||||||| 2b74f611`, sprzed tego ticketu; nie została zmieniona.

## Plan Change Log

## Review Triage Log

### 2026-12-24 — Review pass
- verdicts: 34 findings — high 0, medium 4, low 25, false 5, maybe-false 0
- findings:
  - `[low]` `[patch]` Zastąpiona albo anulowana prośba nie dostaje `settingResult`, a komentarz kontraktu obiecuje dokładnie jeden. Kod robi to, co każą Design Notes. Shell blokuje wiersz ze zmianą w toku, więc druga prośba powstaje tylko po przeładowaniu strony. Poprawiony komentarz w `Messages.cs`.
  - `[low]` `[reject]` Ręczna edycja `preferences.json` może ukryć działającą aplikację bez zamknięcia. Potrzebuje edycji pliku w czasie pracy i potem zapisu innego kafelka z ekranu. W codziennym użyciu to się nie zdarza, a poprawka dodaje strażnik stanu.
  - `[low]` `[reject]` Adopcja okna nie sprawdza ukrycia. Wpis ukryty przy starcie nie dostaje sondy (`Orchestrator.Startup.cs:36`), więc trzeba ukryć kafelek między sondą a jej odpowiedzią, a sonda odpowiada przed ekranem głównym. Poprawka dodaje strażnik stanu.
  - `[low]` `[patch]` Doc `ProbationRead.Unreadable` mówi o trzech próbach, a bramka czyta raz. Jeden odczyt nakazuje AD-24. Poprawiony komentarz w `ProbationFile.cs`.
  - `[low]` `[reject]` Bramka nie loguje powodu nieczytelnego pliku próby. Log jest zgodny z tabelą AD-24, a supervisor loguje powód i wyjątek dla tego samego pliku (`superviseProbationUnreadable`). Poprawka dodaje pola do decyzji.
  - `[false]` `[reject]` Ukrycie zamyka aplikację przed zapisem, więc nieudany zapis zostawia kafelek bez działającej aplikacji. To zapisane zachowanie: Design Notes („kafelek zostaje w stanie `NotRunning`”) i AD-24 („Co widzi użytkownik”).
  - `[low]` `[reject]` Ponawiane jest tylko przeniesienie, a nie odczyt i `.bak`. Tak każe AD-24 i zadanie o `PreferencesStore`. Zwykły czytnik nie blokuje odczytu, a błąd daje `settingResult` z błędem i stary plik.
  - `[low]` `[reject]` Myszą nie da się zamknąć menu aplikacji bez wyboru pozycji. Spec mówi, że klik to OK na elemencie, i nie ma reguły kliku poza menu. Poprawka dodaje zachowanie; idzie do Open w handoffie.
  - `[low]` `[reject]` Tekst pustej zakładki każe dodać aplikację w Ustawieniach, a ten ticket tego nie umie. Tekst jest z EXPERIENCE; dodawanie dochodzi później w epice.
  - `[low]` `[reject]` Strażnik literałów nie widzi polskich tekstów bez polskich liter. Zadanie planu każe szukać literałów z polską literą; szerszy skan potrzebuje heurystyki języka.
  - `[low]` `[reject]` Test „żadna `SettingChange` nie kończy procesu” sprawdza tylko kafelek bezczynny. Ścieżkę działającej aplikacji, gdzie `StopApp` jest wymagany, mają testy z dokładną listą komend (E01-REQ-10 „Zgoda”).
  - `[low]` `[reject]` Otwarty dialog nie śledzi późniejszej zmiany stanu aplikacji. Zgoda po wyjściu aplikacji daje zwykły zapis, więc wynik jest dobry; stary jest tylko tekst dialogu.
  - `[low]` `[reject]` Spóźniona sonda adoptuje ukryty kafelek. Ta sama przyczyna co wiersz 3: za mało prawdopodobne, a poprawka dodaje strażnik stanu.
  - `[low]` `[reject]` Ręcznie wpisane `hidden: true` dla działającego kafelka. Ta sama przyczyna co wiersz 2.
  - `[low]` `[patch]` Zastąpiony `changeId` nie dostaje odpowiedzi. Ta sama przyczyna i poprawka co wiersz 1.
  - `[low]` `[reject]` Przeładowana strona dostaje `focusRequest` z ukrytym `appId` i nie ma fokusu (`focus.ts`, `applyFocusRequest`). Trzeba awarii strony po ukryciu aplikacji z ostatniego `focusRequest`, a każda strzałka przywraca fokus. Poprawka dodaje gałąź.
  - `[low]` `[reject]` `.Distinct()` w strażniku przepuszcza drugie użycie literału z listy wyjątków. Lista podaje plik i literał, tak jak każe plan; liczenie wystąpień dodaje logikę.
  - `[medium]` `[patch]` Żaden test nie sprawdzał, że prawdziwy Store stosuje `command.Initial`. Dodany test w `PreferencesStoreTests`.
  - `[medium]` `[patch]` Żaden test nie sprawdzał przekazania języka Windows do Orchestratora. Dodany test `pl-PL` i `en-US` w `HostSelectionTests`.
  - `[medium]` `[patch]` Żaden test nie sprawdzał `publishSettings` i `publishSettingResult` w composition root. Dodany test źródła w `CompositionRootStartupOrderTests`.
  - `[low]` `[patch]` Brak testu ukrycia kafelka w stanie `Failed`. Dodany test w `OrchestratorSettingsTests`.
  - `[low]` `[patch]` Brak testu zapisu bez BOM. Asercja pierwszego bajtu w nowym teście Store.
  - `[low]` `[patch]` Tekst pustej zakładki po angielsku nie był rysowany w teście. Dodany test w `Placeholder.test.tsx`.
  - `[low]` `[patch]` Czas napisu „Zapisano” był sprawdzany luźno (> 1,5 s). Test L3 mierzy go w stronie: 2,9–5 s.
  - `[low]` `[patch]` Kontrakt „dokładnie jeden wynik” nie zgadza się z zastąpionymi prośbami. Ta sama przyczyna i poprawka co wiersz 1.
  - `[low]` `[patch]` Otwarcie dialogu kasowało tekst błędu, a ma stać do następnej zmiany (E01-REQ-10). Usunięte `notice: null` w `settingsNav.ts` i dodany test.
  - `[false]` `[reject]` INV-2: `TileList` jest prywatny, a strona kafelka jest w `SettingsScreen`. `TileList`, `SettingRow` i `Switch` nie czytają listy sekcji, więc wymóg jest spełniony. Kreator wyeksportuje to, czego użyje.
  - `[medium]` `[patch]` Kontrakt Core–Shell był sprawdzany osobno po obu stronach, bez połączenia w composition root. Ta sama przyczyna i poprawka co przy teście źródła (wiersz 20).
  - `[false]` `[reject]` Test kliku używa zdarzeń DOM. AD-19 odrzuca `Input.dispatchMouseEvent`; Design Notes zapisują to, a hook i okno są punktem żywym.
  - `[low]` `[reject]` Dowód braku końca procesu jest wąski. Ta sama przyczyna co wiersz 11.
  - `[low]` `[patch]` INV-5 i E01-REQ-09: fixture pochodzi ze starego kodu (osobny pierwszy commit `2ee53162`), a odstęp przycisku aktualizacji jest z DESIGN. Brakowało testu, że oferta nie przesuwa „Ustawień”; dodana asercja w L3.
  - `[false]` `[reject]` Lens opisuje symulacje matrycy i nie podaje żadnej wady.
  - `[false]` `[reject]` Diff nie ma dowodu bramki. Bramka idzie po review; `check-update` jest sprawdzony przez `-SelfTest`, bo live checks są wyłączone.
  - `[low]` `[patch]` Komentarz w `Messages.cs` różni się od zachowania. Ta sama przyczyna i poprawka co wiersz 1.

## Design Notes

Wszystkie decyzje niżej: 2026-12-24 (auto), etap planu.

**Kontrakty.** Rekord nazywa się `ShellSettings`, bo `Settings` to już rekord pliku `settings.json` i jego schemat. Typ koperty to `settings`.

```json
{ "type": "settings", "payload": { "rev": 3, "language": "pl",
  "tiles": [{ "appId": "netflix", "category": "video", "kind": "service", "title": "Netflix", "hidden": false }] } }
{ "type": "changeSetting", "payload": { "changeId": "c1", "change": { "kind": "setTileHidden", "appId": "netflix", "hidden": true } } }
{ "type": "settingResult", "payload": { "changeId": "c1", "ok": false, "errorCode": "appCloseFailed", "args": { "name": "Netflix" } } }
```

- `kind` kafelka: `service` (`web`), `program` (`native`), `moonlightApp`, `moonlightGame` (wpis z `host` i `app`). Core podaje kod, a słowo daje słownik.
- `errorCode`: `preferencesWriteFailed`, `appCloseFailed`, `unknownTile`. Dla `unknownTile` Shell pokazuje tekst nieudanego zapisu.
- `kind` w `change` musi być pierwszym polem JSON, bo tak czyta go `JsonPolymorphic`.

**Ukrycie w Orchestratorze.**

| Stan aplikacji | Skutek `hidden: true` |
| --- | --- |
| `NotRunning`, `Unavailable` | od razu `ApplyPreferenceChange`; `Unavailable` przechodzi po zapisie w `NotRunning` |
| `Background`, `Failed` | ta sama ścieżka co `CloseApp`; zapis dopiero w `OnStopped` |
| `Stopping` bez restartu | czeka na koniec tego stopu |
| `Starting`, `Foreground`, `Stopping` z restartem albo inna aktywna aplikacja | `appCloseFailed` |

- `EnterFailed` w czasie czekania daje `appCloseFailed`. Kafelek zostaje.
- Wartość, która już taka jest, daje `settingResult ok` bez zapisu. `hidden: false` kasuje ukrycie, które czeka na stop.
- Druga prośba o ten sam kafelek w czasie czekania zastępuje `changeId`. Drugi `StopApp` nie powstaje.
- Gdy zamknięcie się uda, a zapis nie, kafelek zostaje w stanie `NotRunning`.
- Pokazanie zapisuje `hidden: false`, a nie usuwa pola. Wartość domyślna `moonlight-app` będzie inna (AD-25), więc jawny wybór musi zostać.
- Ukryty wpis nie dostaje `ProbeExisting` przy starcie, bo adopcja dałaby aplikację bez kafelka. Po pokazaniu dostaje go raz.
- Na ekranie błędu configu `changeSetting` daje `preferencesWriteFailed`, bez komendy.

**DW-590.** `ReadinessReported` wysyła wartości startu jak dziś, ale ich nie kasuje. Kasuje je pierwszy `PreferencesChanged`. Do tego czasu każda zmiana niesie je obok siebie. `AddIfAbsent` nie zakrywa pola, które już jest w pliku, więc podwójne zastosowanie nic nie psuje.

**DW-591 i Store.** `.bak` idzie przez `AtomicFile`, więc przerwany zapis `.bak` też nie zostawia połowy pliku. Sprzątanie usuwa oba pliki tymczasowe. Trzy próby trwają 400 ms, czyli mieszczą się w `StopBudget`.

**Nawigacja.**
- Lista sekcji ma w tym tickecie „Kafelki” i „Ekran główny” (Notes epiki). „Ogólne” dochodzi z 1.7, więc sekcja bez wierszy nie powstaje.
- Home i wyjście z ustawień stawiają fokus na „Ustawienia”. EXPERIENCE podaje to dla Wstecz, a dla Home nie podaje innego miejsca.
- Dialog otwiera się tylko dla stanu `background` ze snapshotu, bo jego tekst mówi „działa w tle”. Kolejność: „Anuluj”, „Ukryj kafelek”. Drugi napis ma wzór „Zakończ grę” z makiety: czasownik i rzecz.
- Po OK przełącznik od razu pokazuje nową wartość. Po nieudanym wyniku wraca do wartości z `settings`. OK na wierszu ze zmianą w toku nic nie robi.
- „Zapisano” znika po 3 s po swoim `changeId`, więc stary zegar nie kasuje nowego napisu. Zmiana w toku przeżywa zamknięcie ustawień, ale jej wynik już nie daje napisu.

**Klik.** `applyClick(state, target)` ustawia fokus na elemencie, a potem woła tę samą obsługę OK `press`. Elementy nie zmieniają fokusu same. Ticket niczego nie odcina, klik zostaje. Zdarzenie DOM w teście L3 jest konieczne, bo AD-19 odrzuca `Input.dispatchMouseEvent`. Hook i okno w tym teście nie biorą udziału; to jest punkt żywy.

**Słowniki.**
- `moonlightGame` nie ma słowa w makiecie. Słowa: „Gra z Moonlight” i „Moonlight game”, z tekstu EXPERIENCE o „Dodaj kafelek”.
- Zasób osadzony dla C# i plik `.isl` nie powstają: żaden kod w tym tickecie ich nie czyta. Dodaje je bilet, który ich użyje.
- Strażnik ma na liście stare literały z `bridge.ts`, `configErrors.ts`, `headerInfo.ts`, `tileView.ts`, `updateButton.ts`, `ConfigErrorScreen.tsx`, `OskWindow.xaml` i `OskWindow.xaml.cs`. Warianty liter w `OskPanelModel.cs` zostają na stałe. `Placeholder.tsx` na liście nie ma.
- W nowej instalacji na angielskim Windows ekran główny ma do epic-wersja-angielska stare teksty po polsku i nowe po angielsku.

**Zrzuty L3.** Ścieżka: `artifacts/l3-settings/<język>-<strona>-<skala>.png` (folder jest poza git). Okna w pikselach CSS: 1920×1080 przy 1, 2560×1440 przy 1,5, 1280×720 przy 3. Dwa ostatnie to ekran 4K przy skali Windows 150% i 300%. Ikony pochodzą z fontu Material Symbols Rounded, więc są ostre w każdej skali.

**Ryzyka.** Pliki z CRLF zmieniaj narzędziem Edit albo skryptem i po każdej zmianie sprawdź `git diff --stat` (AGENTS.md, „Known pitfalls”). UX mówi, że kursor znika po 3 s, a `main.tsx` ma 2 s. Ticket tego nie wymienia, więc wartość zostaje.

## Verification

Plan powstał na ALDER (płyta `B760 Pro RS/D4`), na commicie `e7a58d59`. Etap planu nie uruchamiał budowania ani testów.

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez nowych ostrzeżeń.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: kod 0. Całe wyjście zapisz do `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/1.5-dev-test-<k>.log`, a ścieżkę i każdy czerwony test wpisz do planu.
- w `web/`: `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test`, `npm run build:shell`, `npm run test:edge` -- expected: kod 0 dla każdej komendy; 30 zrzutów w `artifacts/l3-settings/`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-update.ps1 -SelfTest` -- expected: `SELFTEST PASS`.
- `git log --format=%H -- tests/fixtures/home-before-1.5` -- expected: jeden commit, starszy niż pierwsza zmiana w `src` i `web`.
- `git diff --exit-code e7a58d59 -- tools/samples/config tests/fixtures/config-v0.3.0 tools/cdp.mjs` -- expected: kod 0.
- `tools/run-gates.ps1 -Ref 1.5` -- expected: ostatnia linia `GATE PASS`. Uruchom raz, po ostatniej zmianie kodu, w tle, z limitem co najmniej 60 min.

**Wykonane na ALDER (płyta `B760 Pro RS/D4`), 2026-12-24.** Commit kodu: `b096cbd6`. Po nim zmienia się tylko ten plan.

| Komenda | Exit | Commit | Wynik |
| --- | --- | --- | --- |
| `dotnet build MediaStation.slnx` | 0 | `b096cbd6` | 0 błędów; ostrzeżenia tylko z plików bez zmian tego ticketu |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` | 0 | `b096cbd6` | 6654 testy, 0 czerwonych; `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/1.5-dev-test-1.log` |
| `npm ci`, `npm run contracts`, `npm run typecheck` (w `web/`) | 0 | `b096cbd6` | |
| `npm test` | 0 | `b096cbd6` | 68 plików, 2534 testy; `…/1.5-dev-test-2.log` |
| `npm run build:shell`, `npm run build:page` | 0 | `b096cbd6` | |
| `npm run test:edge` | 0 | `b096cbd6` | 139 testów; 30 zrzutów w `artifacts/l3-settings/`; `…/1.5-dev-test-3.log` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-update.ps1 -SelfTest` | 0 | `b096cbd6` | `SELFTEST PASS: 119 cases` |
| `git log --format=%H -- tests/fixtures/home-before-1.5` | 0 | `b096cbd6` | jeden commit `2ee53162`, starszy niż pierwsza zmiana w `src` i `web` (`5d220f78`) |
| `git diff --exit-code e7a58d59 -- tools/samples/config tests/fixtures/config-v0.3.0 tools/cdp.mjs` | 0 | `b096cbd6` | brak różnic |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -Ref 1.5` | 0 | `b096cbd6` | `GATE PASS`, jeden przebieg, ok. 2018 s (17:39–18:12); `…/1.5-dev-gate-1.log` |

Ręczne sprawdzenie zrzutów L3 (`pl-pane-1`, `pl-dialog-3`, `en-tile-1.5`, `pl-header-1`): teksty i jeden fokus są poprawne, bez uciętych napisów.

**Manual checks (if no CLI):**
- Otwórz zrzuty L3 i porównaj je z ekranami 1–4 makiety: teksty, jeden fokus, brak uciętych napisów w `pl` i `en`.

**Live (not-applicable: live checks off):**
- Ukrycie Netflixa pilotem: kafelek znika, a log nie ma końca procesu ani nowego startu -- `not-applicable`, powód `live checks off`.
- Ukrycie Netflixa, który działa w tle: dialog, zgoda, koniec procesu Edge, brak pulpitu na ekranie -- `not-applicable`, powód `live checks off`.
- Lewy klik myszą i pilotem z kursorem w oknie MediaStation -- `not-applicable`, powód `live checks off`.
- Kroki `tools/check-update.ps1`, które wciskają przycisk aktualizacji nową drogą (Góra, Góra, Lewo) -- `not-applicable`, powód `live checks off`.
- Ostrość na telewizorze i wygoda z pilotem -- `not-applicable`, powód `live checks off`; best-effort w akceptacji epiki na UM760.

## Auto Run Result

Status: built

**Zmiana.** Przycisk „Ustawienia” w nagłówku otwiera ekrany ustawień. Pilotem albo lewym klikiem można ukryć i pokazać kafelek bez restartu. Działającą w tle aplikację MediaStation zamyka przed zapisem, po zgodzie w dialogu. `preferences.json` jest zapisywany jednym przeniesieniem (DW-591), a wartości startu nie giną po nieudanym zapisie (DW-590). Po nieudanym sygnale gotowości zapis poza okresem próbnym jest otwarty.

**Pliki.**
- `src/MediaStation.Core/`: `Orchestrator/Orchestrator.Settings.cs` (ukrycie, pokazanie, odpowiedzi), `Contracts/ShellSettings.cs` i komunikaty, `Config/` (`tiles`, reguła języka, reducer), `Strings/strings.{pl,en}.json`, `Supervise/ReadinessDecision.cs`.
- `src/MediaStation.App/`: `PreferencesStore` (zapis), `ReadinessGate` (reguła bramki), most i pętla (`settings`, `settingResult`, `changeSetting`), `HostSelection` (język Windows).
- `web/shell/src/`: `settingsNav.ts`, `SettingsScreen.tsx`, `SettingRow.tsx`, `Switch.tsx`, `Dialog.tsx`, `text.ts`; fokus, klik, przycisk w nagłówku, tokeny. `web/scripts/strings.mjs` daje słowniki Shellowi.
- Testy: nowe testy Core i web, `web/page/edge/shell-settings.edge.test.ts`, fixture `tests/fixtures/home-before-1.5/`.
- `tools/check-update.ps1`: nowa droga do przycisku aktualizacji (Góra, Góra, Lewo).
- Architektura (znaczniki „zbudowane”, AD-3, AD-8, AD-16, AD-17, AD-24, AD-25, AD-26), `.memlog.md`, `deferred-work.md` (DW-590 i DW-591 zamknięte).

**Review.** Cztery lenses, 34 uwagi. Poprawione 15 (medium 4, low 11), odrzucone 19, odłożone 0.

Poprawki: tekst błędu zostaje przy otwarciu dialogu; dwa komentarze kontraktów; testy wartości startu i braku BOM w Store, języka Windows, przekazania komunikatów w composition root, ukrycia w stanie `Failed`, pustej zakładki po angielsku, czasu napisu „Zapisano” i położenia przycisku „Ustawienia”.

Odrzucone (powód; pełny opis w Review Triage Log):
- Ręczna edycja `preferences.json` ukrywa działającą aplikację (2 uwagi): mało prawdopodobne, poprawka dodaje strażnik.
- Spóźniona sonda adoptuje ukryty kafelek (2 uwagi): mało prawdopodobne, poprawka dodaje strażnik.
- Brak powodu nieczytelnego pliku próby w logu bramki: log zgodny z AD-24, supervisor loguje powód.
- Ukrycie zamyka aplikację przed nieudanym zapisem: zapisane zachowanie.
- Brak ponowień odczytu i `.bak`: AD-24 każe ponawiać tylko przeniesienie.
- Myszą nie da się zamknąć menu aplikacji: spec nie ma takiej reguły.
- Tekst pustej zakładki wyprzedza „Dodaj kafelek”: tekst z EXPERIENCE.
- Strażnik literałów nie widzi tekstów bez polskich liter: zakres z planu.
- Wąski test braku końca procesu (2 uwagi): działającą aplikację pokrywają testy E01-REQ-10.
- Dialog nie śledzi zmiany stanu: wynik zgody jest dobry.
- Przeładowana strona bez fokusu po ukryciu: mało prawdopodobne, strzałka przywraca fokus.
- `.Distinct()` w strażniku: lista wyjątków jest taka, jak każe plan.
- INV-2 i ponowne użycie: wymóg spełniony.
- Test kliku na zdarzeniach DOM: ograniczenie AD-19.
- Opis symulacji matrycy: brak wady.
- Brak dowodu bramki w diffie: bramka idzie po review.

**Follow-up review:** `false`. Poprawione wpisy: high 0, medium 4, low 11. Trzy wpisy medium to tylko nowe testy (czwarty ma tę samą przyczynę), a pełne testy i bramka przeszły po nich, więc nie ma nazwanego niesprawdzonego ryzyka.

**Weryfikacja.** Wszystkie komendy z `## Verification` dały kod 0 na `b096cbd6`; bramka `GATE PASS`. Punkty żywe: `not-applicable`, powód `live checks off`.

**Ryzyka.**
- Hook, okno, mysz, telewizor i nowa droga `check-update` do przycisku nie były sprawdzone na żywo.
- Zastąpiona albo anulowana prośba nie dostaje `settingResult`; tabela AD-26 mówi „raz”.
- Mysz nie zamyka menu aplikacji bez wyboru pozycji (luka w UX).
