---
title: 'Użytkownik uczy jeden przycisk pilota i potwierdza go w próbie'
type: feature
ticket: '1'
created: '2026-12-27'
status: built
baseline_revision: 'dc0e7b91ca98666ac81911b8f063f7d715121057'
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
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-settings-remote.html
warnings: []
deferred: ['DW-NEW-4.1-1', 'DW-NEW-4.1-2']
---

<intent-contract>

## Intent

**Traces:** E04-REQ-01, E04-REQ-02, E04-REQ-03, E04-REQ-04, E04-REQ-05, E04-REQ-06, E04-REQ-07, E04-REQ-09, OKR-1, INV-1, INV-2, INV-5, INV-7, INV-8

**Problem:** Użytkownik nie może nauczyć MediaStation przycisku swojego pilota. Mapa klawiszy powstaje raz przy starcie, z mapy bazowej i `input.json`.

**Approach:** Nad `input.json` staje trzecia warstwa mapy: `remote.learned` z `preferences.json`. Czysta maszyna `RemoteLearning` w Core prowadzi krok 10 s i próbę 20 s. InputHub w trybie `learning` oddaje surowy przycisk jako Event. Orchestrator podmienia mapę w pamięci i zapisuje ją dopiero po „Zostaw”. Shell pokazuje sekcję Pilot, krok i próbę z komunikatu `learning`.

## Boundaries & Constraints

**Always:**
- INV-1 (działa od razu), INV-2 (panel, krok i próba to komponenty bez wiedzy o ekranie, użyje ich kreator), INV-5 (domownicy), INV-7 (`input.json` bez zmian), INV-8 (kontrakt MVP). Obowiązują AD-28, AD-24, AD-25, AD-26, AD-8 i AD-16.
- Niższa warstwa mapy zawsze wygrywa. Nauczony wpis tylko dodaje kod i obowiązuje dla każdego urządzenia.
- Każde wyjście z nauki bez udanego zapisu daje mapę z `preferences.json`. Pilnuje tego jedno miejsce na końcu `Handle`, a nie każda ścieżka osobno.
- Czas liczy tylko Core, zegarem z konstruktora. 10 s, 20 s i 600 ms to stałe albo istniejący `timing.longPressMs`. Shell nie ma timera nauki.
- Kod klawisza i usage są tylko w `preferences.json` i w pamięci. Nie ma ich w logu, w `ToString()`, w komunikatach do Shella ani w wyeksportowanym schemacie (`[JsonIgnore]`).
- Wątek Input nigdy nie czeka na Orchestratora.
- Teksty są w `strings.pl.json` i `strings.en.json`.
- Zmiany w `Orchestrator.cs`, `ShellSettings.cs` i `CompositionRoot.cs` są małe, bo zmieniają je też inne epiki. Logika idzie do nowych plików.
- Testy .NET biegną z filtrem `Category!=Desktop`. `hitl` zostaje `false`.

**Never:**
- Wiersz „Naucz pilota”, „Przycisk 3 z 8”, nauka 8 funkcji i koniec po trzech pustych krokach (4.2). Sekcja Wersja (4.3). Kreator, `reportUnmapped` i `UnmappedButtonPressed` (epic-kreator). DW-635.
- Zmiana `input.json`, `--calibrate-input`, mapy pada, mapy bazowej i progów czasu z `input.json`.
- Rejestracja klawiatury w Raw Input (spike 3.11). Kolizyjne usage `0x0223` i `0x0224` jako przycisk HID.
- Wiersz, tekst albo limit czasu nauki liczony w Shellu. Zapis próby na dysk przed „Zostaw”.
- Zmiana architektury, UX i pliku biletu.
- Start MediaStation, Edge z oknem, żywe checki, sondy (poza `-SelfTest`), `tools/live-run.ps1`, konto Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E04-REQ-07 | Lista | brak `remote`; jeden nauczony przycisk dla OK | 8 funkcji w kolejności OK, Wstecz, Home, Klawiatura, Góra, Dół, Lewo, Prawo; „Standardowy” albo „Nauczony” | — |
| E04-REQ-01 | Start kroku | OK `press` albo klik na funkcji | krok z nazwą funkcji, 10 s, tryb `learning` | `startLearning` poza trybem `shell`, na ekranie błędu albo w trakcie nauki: wpis `intentIgnored`, brak zmiany |
| E04-REQ-01 | Nowy przycisk | klawisz bez funkcji, zwolniony w kroku | próba z tym przyciskiem | klawisz wciśnięty przed krokiem nie jest odpowiedzią |
| E04-REQ-01 | Przycisk HID | usage bez klawisza, z dowolnego urządzenia | próba; potem jedna Action `press` na naciśnięcie, bez `repeat` i `long` | usage, po którym przyszedł klawisz, nie liczy się; odpowiedzią jest klawisz |
| E04-REQ-02 | Ta sama funkcja | przycisk z uczoną funkcją, standardowy albo nauczony | „Ten już działa.”, koniec, bez próby | nie ma tekstu „Przyciski bez zmian” |
| E04-REQ-02 | Inna funkcja | przycisk z inną funkcją | „Ten przycisk ma już funkcję: <funkcja>. Naciśnij inny.”, znów 10 s | — |
| E04-REQ-02 | Przycisk Windows | klawisz albo usage z listy AD-28, bez funkcji w mapie | idzie do Windows, „Tego przycisku używa Windows. Naciśnij inny.”, znów 10 s | Event ma `system: true` i nie ma kodu |
| E04-REQ-02 | Cisza | 10 s bez przycisku | „Przyciski bez zmian”, koniec | spóźniony Event ze starym `learnId` nic nie robi |
| E04-REQ-02 | Krótkie Wstecz i Home | zwolnione przed 600 ms | odpowiedź, jak każdy przycisk; ustawienia zostają otwarte | długie Home też jest odpowiedzią i nie wysyła klawisza Windows |
| E04-REQ-03 | Przerwanie | Wstecz, Esc, nauczone Wstecz albo B pada trzymane 600 ms | koniec bez zmian po 600 ms, „Przyciski bez zmian” | zwolnienie potem nic nie daje; B trzymane od przed kroku nie kończy nauki |
| E04-REQ-03 | Utrata pierwszego planu | obce okno w czasie kroku | koniec bez zmian | klawisze nad obcym oknem idą do niego |
| E04-REQ-03 | Pad w kroku | D-pad, A, krótkie B, kombinacja Home | nic | w próbie pad działa normalnie |
| E04-REQ-04 | Próba | nowy przycisk | mapa tylko w pamięci, fokus na „Cofnij”, licznik 20, 19, … | `preferences.json` bajt w bajt bez zmian |
| E04-REQ-04 | Zostaw | `decideLearning{ keep: true }` | zapis, „Zapisano”, funkcja „Nauczony” | nieudany zapis: poprzednia mapa i „Nie udało się zapisać. Spróbuj jeszcze raz.” |
| E04-REQ-04 | Cofnięcie | „Cofnij”; 20 s bez decyzji | poprzednia mapa, „Wróciły poprzednie przyciski” | `decideLearning` ze starym `learnId` albo drugi w czasie zapisu nic nie robi |
| E04-REQ-04 | Pierwszy plan w próbie | obce okno albo aplikacja na wierzchu | poprzednia mapa od razu | w czasie zapisu decyduje wynik zapisu |
| E04-REQ-04 | Awaria | Shell milczy; Shell ładuje stronę od nowa; App pada w próbie | cofnięcie po 20 s; ekran próby wraca z komunikatu; start z pliku bez próby | — |
| E04-REQ-04 | Wyjścia w próbie | Wstecz, Home (także `long`), Klawiatura; klawisz, pilot, pad | „Działa: <funkcja>”, czas biegnie dalej | nic się nie zamyka, klawiatura ekranowa i menu Start się nie otwierają |
| E04-REQ-05 | Mapa bazowa | `learned` daje kodowi bazowemu albo kodowi z `input.json` inną funkcję | kod ma funkcję z niższej warstwy | wpis jest bez skutku |
| E04-REQ-05 | Podmiana przy trzymanym klawiszu | mapa zmienia się między key-down i key-up | key-up kończy trzymanie według decyzji z key-down | klawisz usunięty z mapy nie zostawia wpisu ani samego key-up w aplikacji |
| E04-REQ-06 | Po restarcie | `preferences.json` z nauczonym przyciskiem; ekran błędu z czytelnym `preferences.json`; drugie urządzenie | przycisk działa od pierwszego zdarzenia, bez Command | zły wpis `learned[i]`: `warn preferenceIgnored` ze ścieżką, reszta działa; nieczytelny plik: mapa bazowa |
| E04-REQ-06 | Nad aplikacjami | nauczone Home, Wstecz, Klawiatura w `web`, `moonlight`, `native`, `website` | jak przycisk standardowy | — |
| E04-REQ-06 | Strzałki i OK | nauczone, w `shell`, `osk` i `web`; w `moonlight`, `native`, `website` | jak standardowe; w trzech ostatnich idą bez zmian i bez Action | HID daje tam też zero Actions |
| E04-REQ-06 | Przykryty plik | nauczony usage, który `input.json` daje tylko jednemu urządzeniu | jeden wpis `info settingOverridden { key: remote.learned }` przy odczycie configu | bez kodu i funkcji |
| E04-REQ-07 | Przywróć | dialog: „Anuluj”, Wstecz; „Przywróć” | bez zmian; wszystko „Standardowy” i mapa od razu | nieudany zapis: przyciski i lista bez zmian, komunikat nieudanego zapisu; bez nauczonych: `ok` bez zapisu |
| E04-REQ-09 | Log | cała nauka z rzadkim kodem i usage, także przy `MS_INPUT_TRACE=1` w kroku | `learningStep{ function, outcome }` na każdą odpowiedź, jeden `learningFinished{ added, kept }` | żaden wpis nie ma kodu |

</intent-contract>

## Code Map

**Core, wejście** (`src/MediaStation.Core/Input/`)
- `BaseInputMap.cs` -- `Keys`, `Effective(InputConfig)`: pierwsze urządzenie wygrywa, potem baza przez `TryAdd`. Tu dochodzi trzecia warstwa.
- `InputPolicy.cs` -- `_kinds` powstaje raz w konstruktorze. W `OnKey` szukanie w `_kinds` (wiersz 216) stoi przed `_holds`, a key-up (wiersz 289) bierze `kind` z mapy zamiast `held.Kind`: po podmianie mapy to błąd. `OnHidConsumer` kończy się od razu dla urządzenia innego niż dopasowany `Remote`; `_hidHeld` ma klucz z sygnatury. `ResolveSource` i para `0x0223`/`0x0224` zostają. `ShouldSwallow` i `IsForeign` użyj też dla HID.
- `InputHolds.cs` -- `SyncMode` kończy siatki i czekający `long` przy zmianie trybu, wpisy zostają. `GamepadPolicy.cs` -- każdy tryb inny niż `App` daje Actions, a Home pada działa zawsze: w `learning` oba muszą milczeć.
- `InputRoutingState.cs` -- wzór stanu, który pisze Orchestrator, a czyta wątek Input. `InputTarget.cs`, `ActionQueue.cs`, `OrchestratorActionSink.cs`, `LogActionSink.cs` -- droga Actions; Event przycisku idzie tą samą kolejką.
- `InputCalibration.cs` -- nie zmieniaj zachowania.

**Core, config i kontrakty**
- `Config/Preferences.cs` (rekord z własnym `Equals`, `GetHashCode` i `ToString`; `PreferenceChange`), `PreferencesReader.cs` (jedna metoda na pole, lista `ignored`), `SettingsReducer.cs` (helpery `Object`, `Array`).
- `Config/ConfigValidation.cs:279-283,563-605` -- `hid` w `input.json`: tylko `remote`, strona `0x000C`, tylko `keyboard`, bez `0x0223` i `0x0224`.
- `Contracts/ShellSettings.cs`, `Messages.cs`, `MessageTypes.cs` (`All`), `Envelope.cs`, `AppCommands.cs` (`SetAppRegistry`: wzór na `[JsonIgnore]` i bezpieczne `ToString`), `SetInputRouting.cs` (`InputMode`). `Ports/Ports.cs:155,272`.

**Core, Orchestrator** (`src/MediaStation.Core/Orchestrator/`)
- `Orchestrator.cs` -- `Handle` i kroki po nim; `Route(...)` to jedyny twórca `SetInputRouting`; `OrchestratorResult`. `Orchestrator.Home.cs` `OnAction` -- długie Home daje `SendKey 0x5B`, Keyboard otwiera OSK, Home `press` prowadzi do domu: próba musi stać przed tym. `Orchestrator.Osk.cs` `CloseOskAfterExit` -- wzór siatki wyjść.
- `Orchestrator.Settings.cs` (`OnChangeSetting`, `Write`, `OnSettingWriteFailed`, `SettingsState`), `Orchestrator.Preferences.cs` (`OnPreferencesChanged`), `Orchestrator.Timers.cs` (zajęte `TimerId`: -1 do -5; ten bilet bierze -6), `Orchestrator.TextField.cs` (`IgnoredIntent` z powodami `notOnShell`, `configError`), `Orchestrator.Foreground.cs` (`OnForegroundChanged` zna właściciela okna; obce okno nie zmienia trybu).

**App** (`src/MediaStation.App/`)
- `Platform/Input/InputHub.cs`, `RawInputReader.cs`, `ActionPump.cs`, `InputHubRoutingPort.cs`, `TracingInputTarget.cs` (dziś milczy tylko w `osk`, a pisze VK).
- `Orchestrator/OrchestratorLoop.cs` (opcjonalne delegaty publikacji, wpisy śladów), `CommandRouter.cs`; `Shell/ShellBridge.cs`, `ShellOutbox.cs` (slot `settings`: wygrywa najnowszy, wraca po `ready`), `ShellMessageGate.cs` (lista Intentów).
- `Config/ConfigLoader.cs` -- `FileLanguage` niesie język na ekran błędu, `LogOverriddenTitles` pisze `settingOverridden`. `CompositionRoot.cs:350,432,569,675-686` -- config, routing, port, pompa, polityka.

**Shell** (`web/shell/src/`)
- `settingsNav.ts` (`SECTIONS`, `SettingsDialog`, `confirmStep`, `Notice`, `applySettingsAction`, `applySettingsClick`), `SettingsScreen.tsx` (`SECTION_ICONS`, `SettingRow`, linia `settings-status`), `Dialog.tsx`, `App.tsx`, `bridge.ts` (strażniki, `IntentPayloads`, `connectBridge`), `focus.ts` (`FocusIntent`), `text.ts`, `tokens.css`.

**Testy, wzory**
- `tests/MediaStation.Core.Tests/`: `TextFieldPrivacyTests.cs` (prawdziwa pętla i log), `HidKeyboardPolicyTests.cs`, `ConfigRecoveryStartTests.cs`, `OrchestratorTestSupport.cs`; nowe pliki App dopisz w `.csproj`, bo projekt je linkuje. `web/page/edge/shell-config-error.edge.test.ts` i `shell-steps.ts` -- trzy skale, dwa języki, zrzuty.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Config/Preferences.cs`, `PreferencesReader.cs`, `SettingsReducer.cs`, `src/MediaStation.Core/Input/LearnedButton.cs` (nowy) -- rekord `LearnedButton{ function, source: key|hid, code }`, pole `Learned`, odczyt `remote.learned` z pominięciem złego wpisu, zmiany `learnButton` i `resetRemote`; nieznane pola `remote` zostają -- AD-24.
- [x] `src/MediaStation.Core/Input/SystemButtons.cs` (nowy) -- zamknięta lista AD-28 dla VK i usage, z Design Notes -- jedno miejsce dla polityki i czytnika.
- [x] `src/MediaStation.Core/Input/BaseInputMap.cs`, `InputMap.cs` (nowy), `InputMapState.cs` (nowy) -- czysta funkcja składa trzy warstwy dla klawiszy i HID, mówi, czy kod można dać funkcji i czy nauczony wpis zmienia `input.json`; stan mapy jak `InputRoutingState`, z mapą startową w konstruktorze -- E04-REQ-05, E04-REQ-06.
- [x] `src/MediaStation.Core/Contracts/SetInputRouting.cs`, `AppCommands.cs`, `Messages.cs`, `MessageTypes.cs`, `Envelope.cs`, `ShellSettings.cs`, `ShellLearning.cs` (nowy), `src/MediaStation.Core/Ports/Ports.cs` -- `InputMode.Learning` z `learnId`, Command `SetInputMap`, Event `RawButtonObserved`, Intents `startLearning{ function }` i `decideLearning{ learnId, keep }`, zmiana `resetRemote`, lista `remote` w `settings`, komunikat `learning` -- kontrakt całej drogi, kształt w Design Notes.
- [x] `src/MediaStation.Core/Input/InputPolicy.cs`, `InputPolicy.Learning.cs` (nowy), `GamepadPolicy.cs`, `InputRoutingState.cs`, `ActionQueue.cs`, `OrchestratorActionSink.cs`, `LogActionSink.cs` -- mapa czytana raz na zdarzenie ze stanu; trzymanie szukane przed mapą, a key-up z `held.Kind`; HID z każdego urządzenia; tryb `learning`; Event w tej samej kolejce, bez wpisu w logu -- AD-25, AD-8.
- [x] `src/MediaStation.Core/Learning/RemoteLearning.cs` (nowy) -- czysta maszyna: krok, próba, zapis, koniec z wynikiem, następny termin i liczba sekund -- E04-REQ-01 do E04-REQ-04.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Learning.cs` (nowy), `Orchestrator.cs`, `Orchestrator.Home.cs`, `Orchestrator.Settings.cs`, `Orchestrator.Preferences.cs`, `Orchestrator.Timers.cs`, `Orchestrator.Foreground.cs` -- Intents, timer -6, tryb, `SetInputMap`, przejęcie Wstecz, Home i Klawiatury w próbie, zapis, siatka wyjść na końcu `Handle`, ślady logu -- stan nauki ma jednego właściciela.
- [x] `src/MediaStation.App/Platform/Input/InputHub.cs`, `RawInputReader.cs`, `ActionPump.cs`, `InputHubRoutingPort.cs`, `TracingInputTarget.cs` -- przekazanie Eventu, `SetInputMap` do stanu mapy, cisza śladu w `learning` -- okablowanie wejścia.
- [x] `src/MediaStation.App/Config/ConfigLoader.cs`, `Orchestrator/OrchestratorLoop.cs`, `Orchestrator/CommandRouter.cs`, `Shell/ShellBridge.cs`, `ShellOutbox.cs`, `ShellMessageGate.cs`, `CompositionRoot.cs` -- nauczone przyciski czytelnego pliku na ekranie błędu, `settingOverridden`, slot `learning`, mapa startowa -- droga działa w produkcji.
- [x] `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- teksty z Design Notes -- oba języki.
- [x] `web/shell/src/RemotePane.tsx`, `LearningScreen.tsx`, `learningNav.ts` (nowe), `settingsNav.ts`, `SettingsScreen.tsx`, `App.tsx`, `bridge.ts`, `focus.ts`, `tokens.css` -- sekcja Pilot między Kafelkami a Ogólnymi, dialog przywracania, krok i próba według `learn-prompt` i `trial-countdown`, OK i klik, linia wyniku w nagłówku -- E04-REQ-07, INV-2.
- [x] `tests/MediaStation.Core.Tests/RemoteLearningTests.cs`, `InputMapTests.cs`, `SystemButtonsTests.cs`, `LearningInputPolicyTests.cs`, `LearnedPreferencesTests.cs`, `OrchestratorLearningTests.cs`, `LearningStartTests.cs`, `LearningPrivacyTests.cs` (nowe) oraz istniejące `EffectiveInputMapTests.cs`, `InputPolicyTests.*`, `HidKeyboardPolicyTests.cs`, `GamepadPolicyTests.cs`, `ActionPumpTests.cs`, `InputHubRoutingPortTests.cs`, `TracingInputTargetTests.cs`, `CommandRouterTests.cs`, `CoreMessageContractTests.cs`, `MessageTypesTests.cs`, `ShellOutboxTests.cs`, `ShellMessageGateTests.cs`, `ShellSettingsBridgeTests.cs`, `CompositionRootStartupOrderTests.cs`, `MediaStation.Core.Tests.csproj` -- pokryj każdy wiersz macierzy dla .NET -- ryzyko wysokie.
- [x] `web/shell/src/learningNav.test.ts`, `LearningScreen.test.tsx` (nowe), `settingsNav.test.ts`, `SettingsScreen.test.tsx`, `App.test.tsx`, `bridge.test.ts`, literały `settings` w testach; `web/page/edge/shell-remote.edge.test.ts` (nowy) i `shell-steps.ts` -- wiersze Shella; L3 z listą, krokiem i jego komunikatami, próbą z „Zostaw”, próbą bez potwierdzenia i dialogiem, w `pl` i `en`, w trzech skalach; zrzuty w `artifacts/l3-remote/` -- wygląd i obsługa na prawdziwym buildzie Shella.

**Acceptance Criteria:**
- E04-REQ-01, E04-REQ-04: WHEN sztuczny klawisz przejdzie przez prawdziwe `InputPolicy`, kolejkę, Orchestratora i `PreferencesStore` aż do „Zostaw”, `preferences.json` shall mieć jeden wpis `remote.learned`, a następne naciśnięcie shall dać Action uczonej funkcji.
- E04-REQ-06: WHEN MediaStation startuje z plikiem z poprzedniego kryterium, pierwsze naciśnięcie shall dać tę samą Action, przed jakąkolwiek komendą Orchestratora, na ekranie głównym i na ekranie błędu.
- E04-REQ-05, INV-8: WHEN skończy się dowolna ścieżka nauki (każdy wynik kroku, każdy wynik próby, przerwanie w kroku i w próbie), sama mapa bazowa oraz sam pad shall przejść ekran ustawień: strzałki, OK, Wstecz i Home.
- E04-REQ-04: IF nauka skończy się bez udanego zapisu, THEN mapa w InputHub shall być równa mapie sprzed nauki, a tryb shall być taki, jaki wynika ze stanu aplikacji, nigdy `learning`.
- E04-REQ-04, INV-1: WHEN próba się zaczyna, nowy przycisk shall działać od następnego zdarzenia wejścia, bez restartu.
- E04-REQ-01: WHILE trwa krok, ekran shall nie mieć elementu z fokusem, a linia pomocy shall mówić o przytrzymaniu Wstecz.
- E04-REQ-07: WHEN nauka albo dialog się skończy, fokus shall stać na wierszu, z którego użytkownik zaczął.
- E04-REQ-07, INV-2: WHEN test wyrenderuje panel Pilot, krok i próbę bez `SettingsScreen`, komponenty shall działać tak samo.
- E04-REQ-09: WHEN test eksportu przejdzie po schematach i po `ToString()` nowych rekordów, żaden shall nie zawierać kodu przycisku.
- INV-7: WHEN skończy się dowolna nauka, `input.json` shall być bajt w bajt taki sam, a testy `--calibrate-input` shall przejść bez zmiany.

## Implementation Notes

Implementacja powstała na maszynie ALDER, 2026-12-27.

- Mapa ma trzy warstwy w `InputMap.Compose`: baza, `input.json`, `remote.learned`. `InputMapState` podmienia ją po `SetInputMap`.
- `SettleLearning` na końcu `Handle` jest jedynym miejscem, które daje mapę, tryb, timer -6 i komunikat `learning`. Każde wyjście z nauki przechodzi przez nie.
- Próbę kończy tryb `app` albo `osk` i aplikacja `Foreground`. Warunek „tryb nie jest `shell`” z Design Notes objąłby też chwilę przejścia kroku w próbę, bo tryb jest wtedy jeszcze `learning`.
- `ActionQueue` niesie `IOrchestratorMessage`, więc odpowiedź kroku zachowuje kolejność z Actions.
- Krok i próba w Shellu przykrywają każdy ekran. Wynik trafia do ustawień przez `learningEnded`.
- Pliki wspólne z innymi epikami: `Orchestrator.cs` (wynik i dyspozycja), `ShellSettings.cs` (`remote`, `resetRemote`), `CompositionRoot.cs` (mapa startowa i `PublishLearning`).
- Test z przebiegu 1 pokazał lukę w „Ten już działa”: `RemoteLearning` bez `knownFunction` nie czytał klawisza z mapy. Teraz czyta. Usage, który `input.json` daje innemu urządzeniu z tą samą funkcją, nadal można nauczyć.

## Plan Change Log

## Review Triage Log

### 2026-12-27 — Review pass
Przegląd biegł na diffie sprzed testów, bo testy czekały na mutex bramki. Zmiany po przeglądzie sprawdzają testy z sekcji Verification.
- verdicts: 37 findings — high 0, medium 14, low 15, false 8, maybe-false 0
- findings:
  - `[medium]` `[patch]` blind: koniec z timera nie daje `CancelTimer`, więc dwa testy by nie przeszły — kod jest dobry (timer już upłynął); poprawiona asercja.
  - `[low]` `[reject]` blind: nauka może ruszyć, gdy obce okno już zasłania shell — Actions dochodzą do Shella tylko nad MediaStation, więc to wymaga wyścigu w milisekundach; krok kończy się sam po 10 s, a klawisze idą do obcego okna; poprawka dokłada strażnika.
  - `[medium]` `[patch]` blind: VK `0xFF` można nauczyć, a czytnik go odrzuca — krok odpowiada teraz „używa Windows” dla VK od `0xFF`.
  - `[false]` `[reject]` blind: stan `saving` nie ma wyjścia — `PreferencesStore` odpowiada na każdy zapis (`PreferencesChanged` albo `CommandFailed`, także gdy zapis jest zamknięty).
  - `[low]` `[reject]` blind: raport HID po własnym klawiszu może być drugą odpowiedzią — raport przychodzi, gdy klawisz jest jeszcze trzymany, a taki raport jest pomijany; kolejność na sprzęcie sprawdza UM760; poprawka dokłada stan.
  - `[false]` `[reject]` blind: brak `settingOverridden` po „Zostaw” — macierz mówi: jeden wpis przy odczycie configu.
  - `[false]` `[reject]` blind: wyniki nauki w nagłówku nie znikają — tak mówią Design Notes: tylko „Zapisano” stoi 3 s.
  - `[false]` `[reject]` blind: Góra i Dół nie są potwierdzane w próbie — E04-REQ-04 potwierdza Wstecz, Home i Klawiaturę; strzałki idą do Shella.
  - `[medium]` `[patch]` blind: testy nie obejmują wszystkich ścieżek — dodane ścieżki w `LearningStartTests` i próba bez potwierdzenia w L3 w `pl` i `en`.
  - `[false]` `[reject]` blind: `MS_INPUT_TRACE` w próbie pisze kod kandydata — macierz E04-REQ-09 i Design Notes wymagają ciszy tylko w kroku; w próbie ślad to jawna diagnostyka.
  - `[low]` `[patch]` blind: rozbity komentarz w `bridge.ts` — poprawiony.
  - `[medium]` `[patch]` edge: VK `0xFF` — ta sama poprawka jak wyżej.
  - `[low]` `[reject]` edge: wpis przykryty niższą warstwą pokazuje „Nauczony” — powstaje tylko po ręcznej edycji plików; „Przywróć” go usuwa; poprawka dokłada składanie mapy.
  - `[false]` `[reject]` edge: nauczone Home jako klawisz nie działa nad obcym oknem — źródło `remote` wynika z urządzenia, tak samo jak dla standardowego Home.
  - `[low]` `[reject]` edge: klawisz Windows w kroku otwiera Start, więc krok kończy się utratą pierwszego planu — rzadkie na pilocie; dwa wiersze macierzy się tu spotykają, a poprawka musiałaby połknąć klawisz Windows wbrew E04-REQ-02. Idzie do akceptacji na UM760.
  - `[low]` `[patch]` edge: `ToString()` rekordu `HidAnswer` pokazuje usage — nadpisany.
  - `[medium]` `[patch]` gap: regex pętli w `CompositionRootStartupOrderTests` nie zna `PublishLearning` — poprawiony.
  - `[medium]` `[patch]` gap: brak testu, że `InputHub` kolejkuje odpowiedź kroku — dodany w `InputHubOskBackTests`.
  - `[medium]` `[patch]` gap: brak testu `OrchestratorActionSink.Observe` — dodany.
  - `[medium]` `[patch]` gap: brak testu `NextDeadline` dla odpowiedzi HID — dodany.
  - `[medium]` `[patch]` gap: brak testu klawisza, który przeszedł przed krokiem — dodany.
  - `[medium]` `[patch]` gap: brak testu kroku, któremu inny handler zabrał tryb — dodany.
  - `[low]` `[patch]` gap: pola `learningStep` i `learningFinished` bez asercji — dodane.
  - `[medium]` `[patch]` gap: `LearnedButton.Code` bez `[JsonIgnore]` — dodane.
  - `[medium]` `[patch]` gap: VK `0xFF` — ta sama poprawka jak wyżej.
  - `[false]` `[reject]` intent: ślad w próbie — jak wyżej, macierz mówi „w kroku”.
  - `[low]` `[reject]` intent: „Nauczony” przy przykrytym wpisie — jak wyżej.
  - `[low]` `[reject]` intent: nagłówek próby to „Pilot”, a linie wyniku są w ustawieniach — tak rysuje makieta; kreator może dać własny nagłówek.
  - `[low]` `[reject]` intent: po przeładowaniu strony nie ma wiersza do fokusu — macierz wymaga tylko powrotu ekranu próby.
  - `[medium]` `[patch]` intent: AC1 nie przechodzi przez kolejkę — test `InputHub` i `ActionPumpTests` pokrywają kolejkę.
  - `[false]` `[reject]` intent: restart testuje harness, nie `CompositionRoot` — prawdziwe okablowanie przypina test źródła (`The_policy_reads_the_input_map_that_the_routing_port_applies`).
  - `[medium]` `[patch]` intent: AC3 nie obejmuje każdej ścieżki — jak wyżej, dodane ścieżki.
  - `[low]` `[patch]` intent: eksport schematów bez asercji o kodzie — dodany test.
  - `[low]` `[patch]` intent: `input.json` porównany tylko po „Zostaw” — porównanie także po każdej ścieżce bez zapisu.
  - `[low]` `[patch]` intent: nauczone Wstecz, Home i Klawiatura nad aplikacjami bez testu — dodany.
  - `[low]` `[reject]` intent: test prywatności omija politykę — ciszę śladu i odpowiedź polityki sprawdzają osobne testy.
  - `[low]` `[patch]` intent: rodzaje notek bez testu serializacji — dodany w `CoreMessageContractTests`.

## Design Notes

Plan powstał na maszynie ALDER (płyta `B760 Pro RS/D4`), na bazie `dc0e7b91`. Decyzje są (auto), 2026-12-27.

**Kształt komunikatów.** Eventy i komunikat niosą tylko to, czego używa odbiorca:

```text
SetInputRouting   + learnId?                  (tylko w trybie learning)
SetInputMap       { cmdId, [JsonIgnore] learned }   ToString: tylko liczba wpisów
RawButtonObserved { learnId, source: key|hid|null, [JsonIgnore] code?, knownFunction?, press: short|long, system }
learning          { rev, learnId, stage: none|step|trial, function?, secondsLeft?,
                    note?: { kind: otherFunction|usedByWindows|works, function? },
                    result?: alreadyWorks|unchanged|reverted|saved|saveFailed }
settings.remote   [ { function, learned } ]   zawsze 8 pozycji
```

`press: long` powstaje tylko dla Wstecz trzymanego 600 ms. Pad daje wtedy ten sam Event z `source: null` i `knownFunction: back`.

**Mapa.** Polityka czyta stan mapy raz na zdarzenie, więc podmiana leży między dwoma zdarzeniami (AD-25) bez drugiej kolejki do wątku Input. Mapa startowa wchodzi w konstruktorze `CompositionRoot`, więc pierwszy klawisz nie czeka na Orchestratora. Mapa próby to zapisane przyciski i kandydat. Każda zmiana `Learned` w `PreferencesChanged` też wysyła `SetInputMap`.

**Kolejność sprawdzeń w kroku.** Własne wstrzyknięcie, potem klawisz trzymany od wcześniej, potem obce okno, potem funkcja w mapie, na końcu lista systemowa. Klawisz z listy, któremu `input.json` dał funkcję, ma więc zwykłą odpowiedź „ma już funkcję”. Dzięki temu przytrzymane Wstecz działa także na takim klawiszu.

**Lista systemowa, VK:** `08` Backspace, `09` Tab, `10`–`12` i `A0`–`A5` Shift, Ctrl i Alt, `20` spacja, `2E` Delete, `30`–`39` cyfry, `41`–`5A` litery, `5B` i `5C` Windows, `5F` uśpienie, `60`–`6F` klawiatura numeryczna, `AD`–`AF` głośność, `BA`–`C0`, `DB`–`DF` i `E2` znaki, `E7` znak Unicode. **Usage:** `30` zasilanie, `32` uśpienie, `E2`, `E9` i `EA` głośność. Czytnik pomija wpis `learned` z tej listy i wpis HID z `0x0223`, `0x0224` albo `0`.

**HID i klawisz.** Część przycisków daje raport HID, a potem VK. Raport jest odpowiedzią dopiero po zwolnieniu (usage 0) i nie wcześniej niż `CorrelationWindowMs` (50 ms) po raporcie. Klawisz, który przyjdzie w tym czasie, usuwa raport. Czekanie robi istniejący timer wątku Input. HID nie da się połknąć, więc Windows też go widzi.

**HID poza nauką.** Action ma `source: remote`. Nauczone Home z HID działa więc także nad obcym oknem, jak dzisiejsze Home pilota. Reszta przechodzi przez bramkę foreground i `ShouldSwallow`. Usage, który ma już `Keyboard` z `input.json` dla tego urządzenia, daje jedną Action.

**Ten sam usage na innym urządzeniu.** `input.json` daje usage tylko jednemu urządzeniu. Na drugim urządzeniu przycisk nie działa, więc można go nauczyć jako Klawiaturę. Dla innej funkcji odpowiedź to „ma już funkcję: Klawiatura”. To jedyny przypadek, w którym nauczony przycisk zmienia to, co mówi `input.json`: AD-28 daje pierwszeństwo niższej warstwie, a walidacja dopuszcza w `hid` tylko `keyboard`. Wpis `settingOverridden` powstaje więc tylko tu, przy odczycie configu, jak dla kolejności i nazw.

**Stan nauki.** `none → step → trial → saving → none`. `saving` jest dla Shella dalej próbą. W tym stanie nie biegnie 20 s, bo użytkownik już zdecydował, a mapę ustala wynik zapisu. Siatka wyjść kończy krok, gdy tryb nie jest `learning`, i próbę, gdy tryb nie jest `shell` albo aplikacja jest `Foreground`. Obce okno nie zmienia trybu, więc `OnForegroundChanged` kończy naukę samo.

**Licznik.** Jeden timer celuje w następną pełną sekundę. `secondsLeft` to sufit z różnicy terminu i zegara, więc spóźniony timer nie psuje liczby.

**Powrót strony shella.** `learning` wraca po `ready`. Krok i próba przykrywają każdy ekran, więc po przeładowaniu próba jest znowu widoczna. `result` pokazuje tylko strona, która widziała naukę z tym `learnId`. „Zapisano” stoi 3 s, a pozostałe wyniki jak dzisiejszy komunikat błędu w nagłówku.

**Log.** `outcome`: `learned`, `alreadyWorks`, `otherFunction`, `usedByWindows`, `silent`, `stopped`, `foregroundLost`. `added` to 0 albo 1, `kept` to `true` tylko po udanym zapisie. Ślad `MS_INPUT_TRACE` milczy w `learning` jak w `osk`. W próbie działa jak dziś, bo to jawna diagnostyka odbioru.

**Teksty** (EXPERIENCE i makieta; EN dla „Działa” jest (auto), bo UX go nie ma):

| Tekst | PL | EN |
| --- | --- | --- |
| Sekcja, grupa | Pilot · Przyciski | Remote · Buttons |
| Funkcje | OK · Wstecz · Home · Klawiatura · Góra · Dół · Lewo · Prawo | OK · Back · Home · Keyboard · Up · Down · Left · Right |
| Stan | Standardowy · Nauczony | Standard · Learned |
| Przywróć | Przywróć standardowe przyciski · Usuwa wszystkie nauczone przyciski | Restore the standard buttons · Removes all learned buttons |
| Dialog | Przywrócić standardowe przyciski? · Nauczone przyciski przestaną działać. · Anuluj · Przywróć | Restore the standard buttons? · Learned buttons will stop working. · Cancel · Restore |
| Krok | Naciśnij na pilocie · jeszcze {seconds} s | Press on the remote · {seconds} s left |
| Pomoc | Nie masz takiego przycisku? Poczekaj, zostawię go bez zmiany. · Przytrzymaj Wstecz, żeby przerwać. | No such button? Wait, and it stays as it is. · Hold Back to stop. |
| Odpowiedzi | Ten już działa. · Ten przycisk ma już funkcję: {function}. Naciśnij inny. · Tego przycisku używa Windows. Naciśnij inny. · Przyciski bez zmian | This one already works. · This button already has a function: {function}. Press another one. · Windows uses this button. Press another one. · Buttons not changed |
| Próba | Wypróbuj nowe przyciski · Przejdź strzałką na „Zostaw” i naciśnij OK. Jeśli coś nie działa, nic nie rób. · {seconds} s · Potem wrócą poprzednie przyciski. | Try the new buttons · Move to “Keep” with an arrow and press OK. If something does not work, do nothing. · {seconds} s · Then the previous buttons come back. |
| Koniec próby | Cofnij · Zostaw · Działa: {function} · Wróciły poprzednie przyciski | Undo · Keep · Works: {function} · The previous buttons are back |

**Ryzyka.** Fizyczny pilot, kolejność raportu HID i klawisza na prawdziwym sprzęcie oraz utrata pierwszego planu w prawdziwym Windows nie mają dowodu w tym bilecie. Sprawdza je akceptacja epiki na UM760. Nauczony klawisz multimedialny, który wysyła też raport HID, liczy się raz, jako klawisz.

## Verification

**Commands:**
- `dotnet test --filter "Category!=Desktop"` -- expected: zero czerwonych testów. Pełny wynik idzie do `%TEMP%\mediastation-briefs\4.1-dev-test-<k>.log`; ścieżka i każdy czerwony test idą do planu.
- `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` w `web/`, w tej kolejności -- expected: kod 0.
- `npm run contracts`, `npm run build:shell`, `npm run test:edge` w `web/` (Edge headless) -- expected: kod 0, zrzuty w `artifacts/l3-remote/`; obejrzyj zrzuty `pl` i `en` w trzech skalach i porównaj z makietą.
- `tools/run-gates.ps1` -- nie biegnie w etapie dev ani review (decyzja użytkownika 2026-12-28); biegnie przy scaleniu biletu.

**Live (not-applicable: live checks off):**
- Nauka prawdziwego przycisku pilota (klawisz i HID), próba z „Zostaw” i bez, restart App: `not-applicable`, `live checks off`.
- Nauczone Home, Wstecz i Klawiatura nad Netfliksem, Moonlight i programem Windows: `not-applicable`, `live checks off`.
- Obce okno na wierzchu w kroku i w próbie na prawdziwym pulpicie: `not-applicable`, `live checks off`.
- Pad: B trzymane w kroku i obsługa próby: `not-applicable`, `live checks off`.

## Auto Run Result

Status: built

Etap dev, 2026-12-27 i 2026-12-28, maszyna ALDER (`B760 Pro RS/D4`), baza `dc0e7b91ca98666ac81911b8f063f7d715121057`. Kod: commit `d6da7dde`.

`bmad-build-auto` jest przestarzały; zastępuje go `bmad-agent-dev` (Amelia) w trybie auto.

**Summary.** MediaStation uczy jeden przycisk pilota: sekcja Pilot, krok 10 s, próba 20 s, „Zostaw” albo powrót poprzednich przycisków, „Przywróć standardowe przyciski”. Mapa ma trzecią warstwę `remote.learned`, a zapis idzie do `preferences.json` dopiero po „Zostaw”.

**Zmienione pliki.**
- `src/MediaStation.Core/Input/`: `InputMap.cs`, `InputMapState.cs`, `LearnedButton.cs`, `SystemButtons.cs`, `InputPolicy.Learning.cs` (nowe) i polityka, pad, trzymania, kolejka Actions: mapa trzech warstw i tryb `learning`.
- `src/MediaStation.Core/Learning/RemoteLearning.cs` (nowy): maszyna kroku i próby.
- `src/MediaStation.Core/Orchestrator/`: `Orchestrator.Learning.cs` (nowy) i małe zmiany w `Orchestrator.cs` i jego częściach: Intents, timer -6, przejęcie przycisków w próbie, siatka wyjść.
- `src/MediaStation.Core/Contracts/`, `Config/`, `Ports/`, `Strings/`: kontrakt `learning`, `SetInputMap`, `RawButtonObserved`, `remote.learned`, teksty `pl` i `en`.
- `src/MediaStation.App/`: okablowanie wejścia, pętli, mostu i `CompositionRoot.cs`.
- `web/shell/src/`: `RemotePane.tsx`, `LearningScreen.tsx`, `learningNav.ts` (nowe) i sekcja Pilot w ustawieniach.
- `tests/`, `web/shell/src/*.test.*`, `web/page/edge/`: testy macierzy i L3 `shell-remote.edge.test.ts`.

**Przegląd** (blind-hunter, edge-case-hunter, verification-gap, intent-alignment): 37 uwag, 0 high, 14 medium, 15 low, 8 false. Naprawione: 10 grup medium i 7 grup low. Odłożone w etapie dev: nic; wpisy DW dodał niezależny przegląd (`## Independent review`). Odrzucone uwagi z powodem są w Review Triage Log.

**Follow-up review:** zalecany (`true`). Poprawki po przeglądzie są liczne, a odpowiedź HID i utratę pierwszego planu sprawdzają tylko atrapy. Kolejność raportu HID i klawisza na prawdziwym sprzęcie nie ma dowodu.

**Weryfikacja** (ALDER):
- `dotnet test --filter "Category!=Desktop"`: przebieg 1 (`%TEMP%\mediastation-briefs\4.1-dev-test-1.log`) 12 czerwonych z 8227: `OrchestratorSettingsTests.No_setting_change_ends_a_process_or_changes_a_window`, `LearningStartTests.A_kept_button_writes_one_entry_and_works_at_once_and_after_a_restart`, `LearningStartTests.A_kept_button_works_on_the_config_error_screen_from_the_first_press`, `LearningInputPolicyTests.Keys_over_a_foreign_window_go_to_it_but_the_home_of_the_remote_still_leads_home`, `CoreMessageContractTests` (`Set_input_routing_with_clip_hwnd_round_trips`, `Registry_names_are_unique_camel_case_and_do_not_collide_with_bridge_types`, `Set_input_routing_schema_has_title_required_and_enum_values`, `Set_input_routing_as_command_serializes_with_cmd_id_first_and_explicit_null`, `Set_input_routing_with_app_type_round_trips`), `RemoteLearningTests.A_button_that_has_the_function_ends_without_a_trial(code: 13)`, `BrowserHostTests.Without_own_websites_the_netflix_session_is_the_one_from_before_ticket_2_1` (dwa przypadki). Jedna przyczyna była w kodzie („Ten już działa”), reszta w testach.
- Przebieg 4 (`4.1-dev-test-4.log`): 10 czerwonych w `OrchestratorLearningTests` (`Every_way_out_of_the_trial_without_keep_gives_the_saved_buttons_back` trzy przypadki, `A_failed_write_gives_the_saved_buttons_back`, `Keep_writes_the_button_and_the_saved_answer_ends_the_trial`, `In_the_trial_back_home_and_keyboard_are_only_confirmed_and_the_arrows_and_ok_reach_the_shell`, `An_application_in_front_ends_the_trial`, `A_new_button_starts_the_trial_with_the_candidate_in_the_map_before_the_routing`, `The_trial_keeps_the_saved_buttons_of_the_start_in_the_map`, `During_the_write_the_result_of_the_write_decides_and_not_the_foreground`). Przyczyna: testy brały za nowy przycisk klawisz `0xAC`, który w mapie bazowej jest Home.
- Przebieg 5 (`4.1-dev-test-5.log`), testy nauki: 132 z 132 zielone.
- Przebieg 6 (`4.1-dev-test-6.log`), pełny, na kodzie `d6da7dde`: 8227 z 8227 zielone.
- `npm ci`, `npm run contracts`, `npm run typecheck`: kod 0. `npm test`: 2812 z 2812 (`4.1-dev-test-2.log`).
- `npm run build:shell`, `npm run test:edge`: kod 0 (`4.1-dev-test-3.log`). Zrzuty w `artifacts/l3-remote/` obejrzane w `pl` i `en`, w trzech skalach; zgodne z makietą i EXPERIENCE.
- Pełna bramka: nie biegła w etapie dev (decyzja użytkownika 2026-12-28, 83e6fce9); biegnie przy scaleniu biletu. Jedna próba o 05:13 została zatrzymana poza kolejką i nie jest czerwonym biegiem. Po ostatnim biegu testów gałąź scaliła `master` (`356d21c4`); sprawdzenia na `HEAD` robi etap review.
- Punkty live: `not-applicable`, `live checks off`.

**Ryzyka.** Fizyczny pilot, kolejność raportu HID i klawisza, utrata pierwszego planu w prawdziwym Windows: sprawdza je akceptacja epiki na UM760. Klawisz Windows naciśnięty w kroku otwiera menu Start i kończy krok bez zmian.

## Independent review

2026-12-28, `bmad-review` (adversarial, edge-case-hunter, verification-gap), maszyna ALDER (`B760 Pro RS/D4`). Zakres: diff gałęzi względem `master` (merge-base `be7bc8c1`), bez `_bmad-output`. Każda soczewka biegła w osobnym kontekście. Plan jako `claims` dostała tylko edge-case-hunter.

Scalenie `ab3a9750` powstało już po starcie przeglądu. Wnosi tylko 5 plików procesu (`.agents/`, `AGENTS.md`, `_bmad/custom/`). Diff biletu względem `master` jest po nim taki sam jak przed nim.

**Wynik:** 37 uwag: 16 patch, 2 defer (jeden wpis DW), 19 reject. Poprawki: commit `132f27b2`.

**Patch, zachowanie kodu:**
- Jeden przycisk, który daje klawisz i raport HID, mógł odpowiedzieć dwa razy (adversarial 1, edge 1–3). Działo się tak, gdy raport przyszedł po zwolnieniu klawisza, gdy klawisz miał czas trochę wcześniejszy niż raport albo gdy przyszedł później niż 50 ms po raporcie. Teraz klawisz zawsze zabiera czekający raport, a raport do 50 ms po klawiszu kroku nie jest odpowiedzią. Przegląd z etapu dev odrzucił część tej uwagi. Tamten powód obejmował tylko klawisz jeszcze trzymany.
- W czasie zapisu po „Zostaw” Home, Wstecz i Klawiatura nic nie robiły, także nad aplikacją, która weszła na wierzch (adversarial 2, edge 12). Teraz działają wtedy zwykłą drogą.
- Nauczone Home z HID nad obcym oknem w kroku nic nie robiło (adversarial 12). Teraz prowadzi do domu, jak poza krokiem.

**Patch, brakujące testy** (verification-gap 1–9): odpowiedź HID i termin 600 ms przez prawdziwy `InputHub` (`OnTimer` jest teraz `internal`); raport HID po klawiszu; autorepeat i zwolnienie Wstecz oraz B po końcu kroku; `ResetHookState` w kroku; klawisz ze zgubionym zwolnieniem; kombinacja Home pada trzymana przez koniec kroku; wartości startowe w zapisie „Zostaw”; kod w postaci `0xF7` w teście prywatności, z prawdziwą polityką i śladem `MS_INPUT_TRACE`; zła lista `remote` w `bridge.ts`.

**Defer:** `DW-NEW-4.1-1` (medium, unverified): czytnik bierze surowe bajty raportu jako usage. Mapa bitów i dwubajtowy raport z report ID dają złą naukę albo brak odpowiedzi (edge 4 i 5).

**Reject, z powodem:**

| Uwaga | Powód |
| --- | --- |
| Start nauki, gdy obce okno już jest na wierzchu (adversarial 3, edge 9) | Wymaga wyścigu w milisekundach, a krok kończy się sam po 10 s. Strażnik szkodziłby: klik w Shell zza obcego okna może dać Intent przed `ForegroundChanged` i zostałby odrzucony |
| Ślad `MS_INPUT_TRACE` pisze kod w próbie (adversarial 4, edge 14) | Kontrakt planu (E04-REQ-09) wymaga ciszy w kroku. Poza nim ślad to jawna diagnostyka, jak przed biletem |
| Klawisz Windows otwiera Start i kończy krok (adversarial 5, edge 7) | AD-28 każe przepuścić klawisz z listy. Zmiana należy do architektury; sprawdza to akceptacja na UM760 |
| Terminy na zegarze ściennym (adversarial 6) | Wszystkie terminy Orchestratora i `TimerScheduler` liczą tak samo z `TimeProvider` (AD-14). Skok zegara w tych 30 s jest rzadki |
| Caps Lock, Num Lock, F4 poza listą; akord, np. Alt+F4 (adversarial 7, edge 6) | AD-28 ma zamkniętą listę. Klawisz, który przeszkadza, użytkownik widzi w próbie. Zmiana listy należy do architektury |
| Log bez powodu końca próby i bez źródła przycisku (adversarial 8) | AD-28 ustala pola `learningStep` i `learningFinished` |
| Spóźnione `decideLearning` bez wpisu (adversarial 9) | Macierz mówi: nic nie robi. `learningFinished` pokazuje koniec próby |
| Zatrzymany licznik w czasie zapisu (adversarial 10) | Zapis trwa milisekundy, a przy zajętym pliku około 0,4 s. `PreferencesStore` odpowiada na każdy zapis |
| „Nauczony” przy przykrytym wpisie (adversarial 11, edge 13) | Powstaje tylko po ręcznej edycji plików; „Przywróć” usuwa wpis |
| Wynik nauki stoi w nagłówku (adversarial 13) | Tak mówią Design Notes: tylko „Zapisano” stoi 3 s |
| Brak nagrania z prawdziwego pilota (adversarial 14) | `not-applicable`, `live checks off`; sprawdza akceptacja na UM760. Obie kolejności klawisza i raportu mają teraz test |
| Przycisk wciśnięty przed końcem 10 s i zwolniony po nim (edge 8) | Okno to czas jednego naciśnięcia. Nic się nie psuje, a użytkownik zaczyna krok jeszcze raz |
| Home trzymane przez koniec próby otwiera Start (edge 10) | Próba już się skończyła, a przytrzymane Home ma wtedy zwykłe znaczenie |
| OK na „Zostaw” tuż po końcu próby zaczyna nowy krok (edge 11) | Krok kończy się sam i nic nie zmienia. UX nie ma tu blokady OK |

**Sprawdzenia na `132f27b2`** (ALDER, 2026-12-28, 08:50–09:01, jeden bieg pod mutexem bramki, `red steps: 0`):

| Komenda | Wynik | Log w `%TEMP%\mediastation-briefs\` |
| --- | --- | --- |
| `dotnet test --filter Category!=Desktop` | kod 0, 8365 z 8365, zero czerwonych | `4.1-review-test-1.log` |
| `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` | kod 0, 2899 z 2899 | `4.1-review-test-2.log` |
| `npm run build:shell`, `npm run test:edge` (Edge headless) | kod 0, 188 z 188 | `4.1-review-test-3.log` |

- Zrzuty w `artifacts/l3-remote/` powstały od nowa. Obejrzane: próba i wynik „bez zmian” w `en` (skala 3), próba i krok z odpowiedzią w `pl` (skala 1). Kod Shella się nie zmienił, więc reszty nie oglądano drugi raz.
- Pełna bramka nie biegła: biegnie przy scaleniu (decyzja użytkownika 2026-12-28). Punkty live: `not-applicable`, `live checks off`.
- Po `132f27b2` zmieniły się tylko ten plan i `deferred-work.md`.
- Jeden wcześniejszy bieg (07:17) zatrzymał Epic Lead w kolejce, przed pierwszym testem. To nie jest czerwony bieg.

**Biegi Dev na `ab3a9750`** (07:10–07:13), z niezacommitowanymi testami przeglądu w drzewie, więc nie są dowodem dla biletu:
- `4.1-dev-test-7.log`: npm 2898 z 2899. Czerwony: `page/drivers/netflix/page-error.test.ts`, „30 s liczy się od pierwszego wideo: po długim ładowaniu wideo dalej stoi, a po końcu trzymania nic go nie rusza”, limit 5000 ms. Gałąź nie zmienia tego pliku ani jego kodu, a bieg na `132f27b2` jest zielony. Wpis: `DW-NEW-4.1-2`.
- `4.1-dev-test-8.log`: .NET 2518 z 2523. Czerwone to 5 nowych przypadków przeglądu przed poprawką kodu: `During_the_write_home_works_over_an_application_in_front`, `A_report_after_its_key_is_no_second_answer_while_the_key_is_held_and_after_its_release`, `A_learned_hid_home_over_a_foreign_window_leads_home_from_the_step_too` i `A_key_that_comes_while_its_report_waits_is_the_answer` (995 i 1080). Pokazują, że te testy łapią błędy, które naprawia `132f27b2`.

**Dalej bez dowodu:** prawdziwy pilot, kolejność raportu HID i klawisza na sprzęcie, utrata pierwszego planu w prawdziwym Windows. Sprawdza je akceptacja epiki na UM760.
