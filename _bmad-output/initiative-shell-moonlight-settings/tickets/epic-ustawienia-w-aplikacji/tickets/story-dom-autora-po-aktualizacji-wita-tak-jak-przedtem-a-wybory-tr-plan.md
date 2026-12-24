---
title: 'Dom autora po aktualizacji wita tak jak przedtem, a wybory trafiają do preferences.json'
type: 'feature'
ticket: '1'
created: '2026-12-24'
status: built
baseline_revision: '022f8a1149ee29ad4df61132eb4bf0b781b1d8ef'
route: 'full'
route_source: 'pinned'
risk: 'high'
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
      DW-NEW-1.1-1: po nieudanym zapisie migracji pierwsza późniejsza zmiana ustawienia utworzyłaby `preferences.json` bez imienia i języka z migracji.
    evidence: |-
      `Orchestrator.OnReadinessReported` wysyła wartości startu raz; `SettingsReducer.Apply` dopisze innej zmianie tylko `schemaVersion` i pola tej zmiany.
      Dziś nie ma innej zmiany niż `InitializePreferences`. Rozstrzygnie to sposób, w jaki ticket 1.5 doda pierwszą zmianę.
    location: >-
      src/MediaStation.Core/Orchestrator/Orchestrator.Preferences.cs
    severity: medium (unverified)
  - summary: >-
      DW-NEW-1.1-2: utrata zasilania w środku `File.Replace` może zostawić dom bez `preferences.json`, a start czyta to jako dom sprzed zmiany.
    evidence: |-
      `File.Replace` może przenieść stary plik do `.bak` i nie dokończyć podmiany; `Recover` obsługuje tylko wyjątek w procesie.
      Od ticketu 1.5 taki start straciłby wybory użytkownika.
    location: >-
      src/MediaStation.App/Config/PreferencesStore.cs
    severity: medium (unverified)
  - summary: >-
      DW-NEW-1.1-3: dziecko może zgłosić gotowość między sprawdzeniem `IsSet` i `Kill()` supervisora i zacząć zapis w `config\`.
    evidence: |-
      Wyścig sprzed ticketu 1.1; rollback może wtedy zastać zmieniony `config\`.
    location: >-
      src/MediaStation.Core/Supervise/SupervisorRun.cs
    severity: low
---

<intent-contract>

## Intent

**Traces:** E01-REQ-01, E01-REQ-02, E01-REQ-03, E01-REQ-04, E01-REQ-06, E01-REQ-07, E01-REQ-08; INV-5, INV-7, INV-8; OKR-5

**Problem:** MediaStation nie ma miejsca na wybory użytkownika, a imię w powitaniu jest stałą w kodzie Shella. Każdy dom widzi więc imię autora, a następne bilety epiki nie mają gdzie zapisać ustawienia.

**Approach:** App czyta i pisze czwarty plik `config\preferences.json` przez jednego autora, `PreferencesStore`, dopiero po pierwszej gotowości. Czysta tabela startu w Core rozpoznaje dom sprzed zmiany i nową instalację, a imię idzie do Shella w snapshocie.

## Boundaries & Constraints

**Always:**
- INV-5: aktualizacja zachowuje kafelki, powitanie i logowanie do Netflixa. Profile przeglądarki zostają bez zmian.
- INV-7: `apps.json`, `input.json` i `settings.json` zachowują schemat, ścisłą walidację i treść co do bajta.
- INV-8: reszta kontraktu MVP zostaje bez zmian.
- Core nie robi I/O (AD-3). Wykonawca nie rzuca wyjątku przez port (AD-4). Zapis pliku nie idzie na wątku UI ani na wątku Orchestratora.
- Przed udaną gotowością App nie tworzy, nie zmienia i nie usuwa niczego w `config\`, także pliku `.tmp`.
- Wartość wyboru nie trafia do logu. Log ma ścieżkę pola, nazwę pliku i kod.
- Literał „Eliza” jest w `src` i `web/shell/src` tylko raz: w stałej migracji w Core.

**Never:**
- Wartości wbudowane przy braku pliku technicznego i `configFileDefaulted`: ticket 1.4. Do tego czasu pusty `config\` daje ekran błędu, jak dziś.
- Pola `tiles`, `order` i komunikat `settings`: tickety 1.5 i 1.6. Zmiana imienia z UI: ticket 1.7. Użycie języka i start z Windows: ticket 1.8. Dla tej wersji pola spoza `schemaVersion`, `language`, `userName`, `wizard` są nieznane.
- `configRecovery`, przyciski ekranu błędu i kod 19: epic-pilot-wersja-i-naprawa. Ekran kreatora: epic-kreator-pierwszego-uruchomienia.
- Bez nowego klucza w plikach technicznych. Bez zmiany `--calibrate-input`: ten tryb nie czyta `preferences.json`.
- Bez wpisu `settingOverridden`: żadne pole tego biletu nie zakrywa wartości technicznej.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E01-REQ-02, OKR-5, INV-5 | Dom sprzed zmiany | config z `v0.3.0`, brak `preferences.json` | W pamięci `pl`, „Eliza”, `wizard.state = done`. Po gotowości jeden zapis tych trzech wartości i `schemaVersion: 1`. Pliki techniczne bez zmian | Błąd zapisu: te same wartości w pamięci, następny start próbuje znowu |
| E01-REQ-02 | Drugi start | `preferences.json` jest | Wartości z pliku, zero zapisów po gotowości | — |
| E01-REQ-03 | Nowa instalacja | żadnego z czterech plików | `auto`, puste imię, `pending`, krok `welcome`. Po gotowości jeden zapis | — |
| E01-REQ-03 | Ręczny `apps.json` po nowej instalacji | w `preferences.json` jest `pending` | Zostaje `pending`, bez imienia | — |
| E01-REQ-03 | Puste imię | snapshot z `userName: ""` | „Dobry wieczór” bez przecinka, bez avatara | — |
| E01-REQ-01 | Nieznane pola | `{ "schemaVersion": 2, "future": { "a": 1.50 }, "tiles": {} }` i zapis | `schemaVersion`, `future` i `tiles` zostają. Zmienia się tylko pole zmiany | — |
| E01-REQ-01 | Zła wartość | `language: "de"`, `userName: 7`, imię z 21 znakami | Wartość domyślna pola, inne pola działają | `warn preferenceIgnored {path}`, np. `$.language`, bez wartości |
| E01-REQ-04 | Zapis przed gotowością | `ApplyPreferenceChange` przed gotowością | Brak śladu na dysku | `CommandFailed{PreferencesWriteFailed}` |
| E01-REQ-04 | Trzy nieudane starty | sztuczne dziecko czyta config, próbuje zapisu i kończy się kodem 1 | Rollback; nazwy, bajty i czasy plików w `config\` jak przed | — |
| E01-REQ-04 | Sygnał gotowości nieudany | nadzorowane dziecko, event supervisora nie istnieje | Zapis zostaje zamknięty do końca procesu | `warn preferencesWritesHeld` |
| E01-REQ-06 | Błąd dysku | plik docelowy zablokowany albo wyjątek przed podmianą | Plik ma starą treść, `.tmp` znika, stan Orchestratora i snapshot bez zmian | `CommandFailed{PreferencesWriteFailed}`, `warn preferencesWriteFailed` |
| E01-REQ-06 | Ręczna zmiana pliku między zapisami | plik zmieniony po starcie | Zapis bierze nową treść z dysku i dodaje tylko swoją zmianę | Plik zepsuty w tym czasie: błąd zapisu, plik bez zmian |
| E01-REQ-07 | Kopia po gotowości | trzy pliki techniczne i `preferences.json` | `config\last-good\` ma cztery pliki z tymi samymi bajtami | Błąd jednego pliku: `warn lastGoodCopyFailed {file}`, reszta się kopiuje |
| E01-REQ-08 | Zepsuty plik | `preferences.json` = `{`, `[]`, `null`, zduplikowany klucz albo plik bez dostępu | Ekran błędu konfiguracji, żadna aplikacja, zero zapisów | `configError` w logu; `--check-config` i `--smoke` kończą się kodem 6 |

</intent-contract>

## Code Map

**Core (`src/MediaStation.Core`)**
- `Config/ConfigValidation.cs` -- `LoadedConfig` ma wzorzec opcjonalnej własności `init` (`MissingIcons`). `Validate(files)` sprawdza tylko trzy pliki techniczne i takie zostaje. `ConfigJson.Options` jest ścisłe: nie używać go do wyborów.
- `Config/ConfigPreflight.cs` -- `ConfigFileState` (`Present`, `Missing`, `Unreadable`), `CheckFile` (powód i ścieżka błędu JSON), `RequiredFiles` (trzy nazwy; nie dodawać czwartej).
- `Config/ShellSnapshotFactory.cs`, `Contracts/ShellSnapshot.cs`, `Orchestrator/Orchestrator.cs` (`Snapshot()`, konstruktor, `Handle`) -- jedyne trzy miejsca produkcji, które budują snapshot.
- `Orchestrator/Orchestrator.Failures.cs` (`OnCommandFailed`) -- porażka spoza korelacji daje `None`, więc stan zostaje. `OrchestratorLoop` loguje każdy `CommandFailed` jako `commandFailed`.
- `Orchestrator/Orchestrator.Update.cs` -- wzorzec komendy z odpowiedzią i `NextCmdId()`.
- `Contracts/Messages.cs` (`ErrorCode`, Events), `Contracts/AppCommands.cs` (Commands), `Contracts/MessageTypes.cs` (każdy nowy rekord), `Ports/Ports.cs` (`IUpdaterPort` jako wzorzec).
- `Contracts/ContractJson.cs` -- eksport schematów; unia polimorficzna jak `AppEntry`.
- `Cli/ConfigCheck.cs` -- `Evaluate(directory, files)` daje linie i kod.
- `Supervise/SupervisorRun.cs` (`ClearRejected`) -- bez zmian; zmienia się tylko adapter czasu.

**App (`src/MediaStation.App`)**
- `CompositionRoot.cs` -- `LoadConfig` (tryb główny, smoke, kalibracja), `StartRun` (`ReadinessSignal`, `ShellBridge`, `CommandRouter`, `TeardownSequence`).
- `Config/ConfigFileReader.cs` (dziś zwraca tylko tekst), `Config/CheckConfigMode.cs`, `DataPaths.cs`.
- `Supervise/AtomicFile.cs` -- zapis bez flush (DW-576). Wzorzec z flush: `Platform/Audio/AudioMuteJournalFile.cs`. Wzorzec `File.Replace` z `.bak`: `Calibration/InputConfigFile.cs`. Tych dwóch plików nie zmieniać.
- `Supervise/VersionFolderStore.cs` -- `ConfigFolderStamp` liczy dziś wszystkie pliki i czas folderu.
- `Supervise/ReadinessSignal.cs` -- `Signal()` nie mówi, czy event został ustawiony.
- `Orchestrator/CommandRouter.cs` (opcjonalny port na końcu konstruktora, jak `updater`), `TeardownSequence.cs` (opcjonalne sloty).
- `Shell/ShellBridge.cs` -- `onHomeScreen` działa raz, na wątku UI, po pierwszym snapshocie bez błędów, który dotarł do strony. Bez zmian.

**Web i testy**
- `web/shell/src/headerInfo.ts` (`USER_NAME`), `Header.tsx`, `Placeholder.tsx`, `App.tsx`, `bridge.ts` (`isSnapshot`).
- Snapshoty w testach bez nowego pola: `bridge.test.ts`, `focus.test.ts`, `Placeholder.test.tsx`, `web/page/edge/shell-long-title.edge.test.ts`.
- `web/vitest.config.ts` -- `server.fs.allow` wymienia foldery spoza `web/`.
- `tests/MediaStation.Core.Tests/*.csproj` linkuje pliki App bez WPF; nowe pliki App dopisać tam. `SupervisorRunTests.cs` ma `FakeLauncher`, `Step`, `FakeHandoff`, `FakeRejected`.
- Testy, które przypinają dzisiejszy stan i trzeba je zmienić razem z regułą: `VersionFolderStoreTests` (dwa testy czasu folderu i test „newest write”), `SuperviseModeSourceTests` (`readiness.Signal, readiness.SignalConfigBlocked`), `CompositionRootStartupOrderTests`, `CheckConfigModeTests`, `web/shell/src/Header.test.tsx` i `headerInfo.test.ts` (imię ze stałej).
- `tools/samples/config/*.json` nie zmieniły się od `v0.3.0`. `check-supervise.ps1` (bieg X) liczy hash `config\` po pierwszej gotowości i porównuje nazwy i bajty, więc kopia z tą samą treścią go nie zmienia. Skryptów nie zmieniać.

## Tasks & Acceptance

**Execution:**

- [x] `tests/fixtures/config-v0.3.0/{apps,input,settings}.json`, `tests/fixtures/home-before-1.1/{snapshot.json,header.html}` -- skopiować przykład przez `git show v0.3.0:tools/samples/config/<plik>`. Na kodzie **sprzed zmiany** zapisać snapshot z `ShellSnapshotFactory` i HTML z `renderToStaticMarkup(<Header now={2026-10-26 21:07} />)`. Zrobić to przed każdą zmianą kodu i osobnym commitem -- wzorzec „przed” dla testu ryzyka high.
- [x] `src/MediaStation.App/Supervise/AtomicFile.cs` -- zapis `.tmp` przez `FileStream` z `Flush(flushToDisk: true)`, potem przeniesienie. Wydzielić wspólny zapis pliku tymczasowego z bajtów dla nowych klas -- DW-576.
- [x] `src/MediaStation.App/Supervise/VersionFolderStore.cs` -- `ConfigFolderStamp`: czas zapisu i utworzenia tylko `ConfigPreflight.RequiredFiles`, bez czasu folderu; `null`, gdy żadnego nie ma -- E01-REQ-04, DW-376.
- [x] `src/MediaStation.Core/Config/Preferences.cs`, `PreferencesReader.cs`, `StartupPreferences.cs`, `SettingsReducer.cs` -- rekord wyborów; odczyt tekstu na `(Preferences, ignorowane ścieżki)` albo `ConfigError`; tabela startu, która daje wartości startu i ewentualną `InitializePreferences`; czysta funkcja `Apply(JsonObject, PreferenceChange)`. `LoadedConfig` dostaje `Preferences` i `InitialPreferences` (`null`, gdy zapis nie jest potrzebny).
- [x] `src/MediaStation.Core/Contracts/*`, `Ports/Ports.cs` -- `ApplyPreferenceChange(cmdId, change)`, unia `PreferenceChange` z jednym rekordem `InitializePreferences`, Events `ReadinessReported` i `PreferencesChanged(cmdId, preferences)`, `ErrorCode.PreferencesWriteFailed` na końcu, `IPreferencesPort`, `ShellSnapshot.UserName` jako ostatnie pole. Wpisy w `MessageTypes`.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Preferences.cs`, `Orchestrator.cs`, `Config/ShellSnapshotFactory.cs` -- pierwszy `ReadinessReported` wysyła `InitialPreferences` jeden raz; `PreferencesChanged` podmienia stan i daje snapshot tylko przy zmianie imienia; `PreferencesWriteFailed` nie zmienia niczego.
- [x] `src/MediaStation.App/Config/ConfigFileReader.cs`, nowy `Config/ConfigLoader.cs` -- przenieść odczyt i logowanie z `CompositionRoot.LoadConfig` do klasy bez WPF. Zachować bajty wczytanych plików dla kopii. Dołączyć błąd `preferences.json` do listy błędów. Wariant kalibracji nie czyta wyborów -- jedna droga dla startu, smoke i testów.
- [x] `src/MediaStation.App/Config/PreferencesStore.cs`, `Config/LastGoodCopy.cs` -- `IPreferencesPort` z jedną kolejką i jednym wątkiem, zamknięty do `OpenWrites()`. Zachowanie opisują Design Notes.
- [x] `src/MediaStation.App/Supervise/ReadinessSignal.cs`, `CompositionRoot.cs`, `Orchestrator/CommandRouter.cs`, `TeardownSequence.cs` -- `Signal()` zwraca `true`, gdy event jest ustawiony albo nie ma supervisora. Kolejność po `onHomeScreen`: sygnał, `OpenWrites()`, kopia, `ReadinessReported`. Store zwalnia się po pętli i kończy zaczęty zapis z limitem czasu.
- [x] `src/MediaStation.Core/Cli/ConfigCheck.cs`, `src/MediaStation.App/Config/CheckConfigMode.cs` -- czytać też `preferences.json`: błąd parsowania to linia błędu i kod 6; zła wartość to linia `warning: preferences.json: <ścieżka>: <powód>` po pozostałych liniach i kod 0; brak pliku nic nie zmienia.
- [x] `web/shell/src/{headerInfo.ts,Header.tsx,Placeholder.tsx,App.tsx,bridge.ts}`, `web/vitest.config.ts` (dopisać `../tests/fixtures` do `fs.allow`) -- usunąć `USER_NAME`; `greeting(date, userName)`; imię z `snapshot.userName`; puste imię: sama pora dnia i brak elementu avatara; `isSnapshot` wymaga tekstu w `userName`.
- [x] `tests/MediaStation.Core.Tests`, `tests/MediaStation.App.Tests`, testy web -- każdy wiersz macierzy. W testach Shella użyć innego imienia niż „Eliza”. Osobno:
  - test „przed i po”: snapshot z fixture równa się wzorcowi po usunięciu `userName`, a `userName` to „Eliza”; HTML nagłówka równa się `header.html`;
  - test rollbacku: `SupervisorRun` z fałszywym launcherem, którego dziecko używa prawdziwych `ConfigLoader` i `PreferencesStore` na folderze tymczasowym;
  - strażnik literału „Eliza” w plikach tekstowych `src` i `web/shell/src` (bez `bin`, `obj`, `node_modules`, `dist`) z jednym dozwolonym plikiem i jednym wystąpieniem, oraz test negatywny strażnika;
  - test źródła: `AtomicFile` używa flush na dysk; test kolejności w `CompositionRoot`.
- [x] `architecture-mediastation.md`, `.memlog.md` (folder architektury), `deferred-work.md`, `docs/release.md` -- opis w Design Notes, „Dokumenty”.

**Acceptance Criteria:**
- E01-REQ-01: MediaStation shall zapisywać `config\preferences.json` tylko z `PreferencesStore` działającej App; `--check-config`, `--smoke`, `--calibrate-input` i supervisor shall nie pisać tego pliku ani `last-good\`.
- E01-REQ-02 (OKR-5): WHEN dom z configiem `v0.3.0` startuje pierwszy raz po aktualizacji, ekran główny shall mieć te same kafelki, ich kolejność i to samo powitanie co przed zmianą.
- E01-REQ-04: WHEN zmieni się tylko `preferences.json`, jego `.tmp`, `.bak` albo `last-good\`, supervisor shall zostawić listę odrzuconych wersji bez zmian.
- E01-REQ-04: WHEN jeden z trzech plików technicznych dostanie nowy czas zapisu albo utworzenia, supervisor shall usunąć starsze wpisy `configErrors` przy następnej gotowości, jak dziś.
- E01-REQ-06: WHEN zapis podmienia istniejący plik, MediaStation shall zostawić poprzednią treść w `preferences.json.bak`.
- E01-REQ-07: WHEN zapis wyborów się uda, MediaStation shall odświeżyć `last-good\preferences.json`; błąd tej kopii shall nie zmieniać wyniku zapisu.
- INV-7: WHEN przebieg testu obejmuje start, gotowość i zapis, trzy pliki techniczne shall mieć te same bajty co przed startem.
- INV-8: Zestaw testów sprzed zmiany shall przechodzić; zmieniają się tylko testy, które Code Map wymienia jako przypięte do starej reguły, i dane testów z nowym polem snapshotu.

## Implementation Notes

Commity: `5d8c9d6d` (wzorzec „przed”), `e7ba9666` (kod, testy, dokumenty), `0f5af4cd` (przypięte oczekiwania testów), `3eecfd9e` (nieużywana stała i test migracji po błędzie zapisu).

- Wzorzec „przed” powstał z eksportu `git archive 022f8a11` w `%TEMP%\mediastation-golden-1.1`, bo gate innej sesji trzymał muteks. Eksport nie miał żadnej zmiany kodu. Fixture są w osobnym commicie przed kodem.
- Imię „Eliza” jest w kodzie produkcyjnym tylko raz: `StartupPreferences.MigrationUserName`. Test nagłówka bierze to imię z wzorca HTML, więc `web/shell/src` go nie zawiera.
- `ConfigLoader.Load` zwraca `ConfigLoad(Result, HasTechnicalFile, Loaded)`; `Loaded` to bajty dla kopii `last-good\`. Kalibracja wywołuje go z `readPreferences: false`.
- `ReadinessSignal.Signal()` zwraca `bool`. Przy `false` App pisze w logu `preferencesWritesHeld` i nie otwiera zapisu.
- Przypięte testy, które zmieniły się razem z kontraktem: rejestr komunikatów, schematy i kody błędów, `ShellSnapshot`, kolejność w `CompositionRoot` i `SuperviseMode`, `focus.test.ts`.
- Pierwszy pełny bieg `dotnet test` miał też czerwony `RunGatesSelfTestPart3Tests` (przypadek `step-timeout`, znany DW-491). Bilet nie zmienia `tools/`.
- Bramka `-Ref 1.1`, bieg 1 na `daa220b5`: czerwony tylko test czasowy z `DW-494`.
- Bramka `-Ref 1.1`, bieg 2 (start 05:46) na `bfb0d841`: zatrzymany bez wyniku. Polecenie Ticket Leada z 05:52: muteks ma najpierw Backlog Lead. To nie jest czerwony wynik. Następny bieg po wiadomości „master wolny”.

## Plan Change Log

## Review Triage Log

### 2026-12-24 — Review pass
- verdicts: 34 findings — high 0, medium 13, low 17, false 3, maybe-false 1
- findings:
  - `[medium]` `[patch]` BH: `tools/check-shell-long-title.ps1` wysyła snapshot bez `userName` — linie 203-208 budują snapshot bez pola, a `bridge.ts` go odrzuca, więc bieg żywy dałby FAIL; grupa G1; poprawka: snapshot w skrypcie ma `userName = 'Ola'`
  - `[low]` `[reject]` BH: nieudany zapis przywraca stary `.bak`, gdy pliku nie było już przed zapisem — potrzebne jest ręczne skasowanie pliku i błąd dysku naraz; poprawka dodaje nowy stan i warunek
  - `[low]` `[reject]` BH: połówka pary surrogate w wartości może zablokować każdy zapis — plik z `\ud800` powstaje tylko ręcznie; ten bilet nie zapisuje istniejącego pliku; poprawka dodaje obsługę w reducerze
  - `[low]` `[patch]` BH: stempel configu nie widzi skasowania pliku technicznego i pomija błąd dostępu — skasowanie: dziś brak pliku jest nadal błędem, więc nie naprawia wersji (pytanie dla ticketu 1.4 w handoffie); błąd dostępu: komentarz obiecuje wyjątek, a `File.Exists` daje `false`; grupa G2; poprawka: komentarz `ConfigFolderStamp` opisuje plik, którego `File.Exists` nie widzi
  - `[low]` `[patch]` BH: nieaktualne komentarze (`IConfigStamp`, `CliArgs`, `ConfigCheckReport`, `TeardownSequence`) — cztery komentarze opisują regułę sprzed zmiany; grupa G3; poprawka: pięć komentarzy opisuje nową regułę
  - `[maybe-false]` `[defer]` BH: po nieudanym zapisie migracji późniejsza zmiana ustawienia tworzy plik bez „Eliza” i `pl` — w tym bilecie nie ma innej zmiany niż `InitializePreferences`, więc nie da się tego dziś wywołać; rozstrzygnie to, jak ticket 1.5 doda pierwszą zmianę; severity medium (unverified), DW-NEW-1.1-1
  - `[low]` `[reject]` BH: brak `preferences.json` pomija `.bak` i `last-good\` — tabela startu z intencji każe tak czytać brak pliku; odzyskiwanie z kopii to `configRecovery` w epic-pilot-wersja-i-naprawa
  - `[false]` `[reject]` BH: test rollbacku nie może nie przejść — nie przejdzie, gdy store zapisze przed `OpenWrites()` albo gdy `ConfigLoader` zmieni `config\`; taki kształt testu każe plan; bramkę w `CompositionRoot` sprawdza grupa G4
  - `[medium]` `[patch]` BH: bramka gotowości i flush mają tylko testy na tekście źródła — odwrócony warunek przechodzi przez test kolejności; flush na dysk nie ma obserwacji w zachowaniu; grupa G4; poprawka: test dopasowuje cały blok `if (readiness.Signal())` i ciało `afterReadiness`
  - `[low]` `[patch]` BH: imię niejednolite na ekranie (avatar po punkcie kodowym, spacje, znaki sterujące) — `initial()` rozcina element tekstu; spacje i nowe linie HTML i tak skleja; grupa G5; poprawka: `initial()` bierze pierwszy element tekstu (`Intl.Segmenter`), z testem
  - `[low]` `[patch]` BH: `release.md` przy kodzie 6 nie mówi o liniach `warning:` — `ConfigCheck` dodaje je także po błędach; grupa G6; poprawka: wiersz kodu 6 w `release.md` mówi o liniach `warning:`
  - `[low]` `[patch]` BH: notatka w architekturze niespójna — nagłówek `[do zbudowania]` jest zamierzony (decyzja w tickecie); zdanie „dziś czyściła ją” miesza czasy; grupa G7; poprawka: „przed ticketem 1.1 czyściła ją”
  - `[medium]` `[patch]` ECH: wyjątek przy kasowaniu `.tmp` pomija przywrócenie pliku z `.bak` — ten sam uchwyt, który psuje `File.Replace`, może zablokować kasowanie; następny start nadpisałby wybory wartościami migracji; grupa G8; poprawka: `Recover` najpierw przywraca plik, potem kasuje `.tmp`
  - `[low]` `[reject]` ECH: połówka pary surrogate w nazwie pola wywraca odczyt — potrzebny jest ręcznie napisany `\ud800` w kluczu; poprawka dodaje obsługę wyjątku w dwóch miejscach
  - `[low]` `[reject]` ECH: plik zapisany w cp1250 daje imię ze znakiem U+FFFD — tak samo czytane są pliki techniczne; Notatnik zapisuje UTF-8; poprawka dodaje ścisły dekoder
  - `[low]` `[reject]` ECH: poprawiony `preferences.json` nie czyści listy odrzuconych — intencja każe czyścić listę tylko po zmianie pliku technicznego (ryzyko przyjęte w Design Notes)
  - `[low]` `[patch]` ECH: avatar z litery rozłożonej albo emoji złożonego pokazuje część znaku — `Array.from` dzieli po punktach kodowych; grupa G5; poprawka: `initial()` bierze pierwszy element tekstu (`Intl.Segmenter`), z testem
  - `[medium]` `[patch]` VG: skrypt `check-shell-long-title` ze starym snapshotem — z dowodu lensa; grupa G1; poprawka: snapshot w skrypcie ma `userName = 'Ola'`
  - `[medium]` `[patch]` VG: nic nie sprawdza, że udany sygnał daje `true` — z dowodu lensa; grupa G9; poprawka: `Assert.True(signal.Signal())` przy obu wywołaniach
  - `[medium]` `[patch]` VG: nieudany sygnał sprawdzony tylko kolejnością w źródle — z dowodu lensa; grupa G4; poprawka: test dopasowuje cały blok `if (readiness.Signal())` i ciało `afterReadiness`
  - `[medium]` `[patch]` VG: nic nie sprawdza, że imię ze snapshotu trafia do nagłówka — z dowodu lensa; grupa G10; poprawka: test Edge czyta powitanie i avatar zbudowanego Shella; test migracji czyta `userName` z pierwszego snapshotu
  - `[medium]` `[patch]` VG: test smoke z zepsutym `preferences.json` przechodzi bez czytania go — z dowodu lensa; grupa G11; poprawka: folder testu smoke ma trzy poprawne pliki techniczne
  - `[medium]` `[patch]` VG: brak testu kopii istniejącego `preferences.json` po gotowości — z dowodu lensa; grupa G12; poprawka: test `The_readiness_copies_the_choices_of_the_start_without_a_write`
  - `[medium]` `[patch]` VG: brak testu przywrócenia pliku po nieudanym `File.Replace` — z dowodu lensa; grupa G13; poprawka: test `A_replace_that_moved_the_old_file_away_puts_it_back`, też z trzymanym `.tmp` (G8)
  - `[low]` `[patch]` VG: nic nie sprawdza, że kalibracja podaje `readPreferences: false` — z dowodu lensa; grupa G14; poprawka: test `The_check_and_calibration_modes_do_not_touch_the_writer_or_the_choices`
  - `[low]` `[patch]` VG: brak testu configu z BOM — z dowodu lensa; grupa G15; poprawka: test `A_technical_file_with_a_byte_order_mark_loads`
  - `[low]` `[patch]` VG (inne): `ConfigFolderStamp` po cichu pomija nieczytelny plik — `File.Exists` zwraca `false` przy błędzie dostępu; grupa G2; poprawka: komentarz `ConfigFolderStamp` opisuje plik, którego `File.Exists` nie widzi
  - `[low]` `[reject]` IA-D1: nowy dom z ręcznie dodanymi plikami technicznymi dostaje „Eliza” — tabela startu z intencji tak każe (plik techniczny i brak `preferences.json`); przed zmianą imię też było stałe; pusty `config\` buduje ticket 1.4
  - `[medium]` `[patch]` IA-D2: test smoke nie sprawdza nowego zachowania — w folderze brakuje plików technicznych; grupa G11; poprawka: folder testu smoke ma trzy poprawne pliki techniczne
  - `[medium]` `[patch]` IA-D3: dowód „ten sam ekran” jest w częściach, bez testu `userName` z Orchestratora i z `App` — żaden test nie czyta imienia z pierwszego snapshotu Orchestratora; grupa G10; poprawka: test Edge czyta powitanie i avatar zbudowanego Shella; test migracji czyta `userName` z pierwszego snapshotu
  - `[medium]` `[patch]` IA-D4: bramka gotowości bez testu zachowania w `CompositionRoot` — część o fałszywym dziecku jest zgodna z planem; bramka: grupa G4; poprawka: test dopasowuje cały blok `if (readiness.Signal())` i ciało `afterReadiness`
  - `[false]` `[reject]` IA-D5: drugi start pisze w `config\` — to kopia `last-good\` po gotowości, której wymaga E01-REQ-07
  - `[low]` `[patch]` IA-D6: strażnik „tylko działająca App pisze” nie obejmuje `CheckConfigMode` — skan bierze trzy foldery; grupa G14; poprawka: test `The_check_and_calibration_modes_do_not_touch_the_writer_or_the_choices`
  - `[false]` `[reject]` IA-D7: zmiany poza tekstem intencji — DW-576, dokumenty i `initial()` są w zadaniach planu i w Notes ticketu; brak wady

## Design Notes

**Kształt pliku po migracji** (UTF-8 bez BOM, wcięcia, polskie litery bez `\u`):

```json
{
  "schemaVersion": 1,
  "language": "pl",
  "userName": "Eliza",
  "wizard": { "state": "done" }
}
```

Nowa instalacja zapisuje `auto`, `""` i `{ "state": "pending", "step": "welcome" }`.

**Reguły odczytu:**
- Korzeń musi być obiektem. Zduplikowany klucz to błąd parsowania, tak samo jak w plikach technicznych.
- `userName` ma do 20 elementów tekstu (`StringInfo`); same spacje znaczą puste imię. `step` to tekst `welcome`, `1`–`4` albo `end`; zły krok przy `pending` daje `welcome`.
- Brak albo zła wartość `wizard.state` przy istniejącym pliku: `done`, gdy jest plik techniczny, a inaczej `pending`. AD-24 odsyła tu do tabeli startu. Brak pola nie daje wpisu w logu.
- Plik techniczny „jest”, gdy jego stan to nie `Missing`, także gdy jest niepoprawny.
- `schemaVersion` nigdy nie blokuje odczytu. Reducer dopisuje `1` tylko wtedy, gdy pola nie ma.

**Reducer** pracuje na `JsonObject`, więc nieznane pola i zapis liczb zostają. `InitializePreferences` dopisuje tylko brakujące pola: plik, który człowiek utworzył między startem i gotowością, wygrywa. Tickety 1.5–1.8 dodają do unii swoje rekordy. Ten bilet ich nie tworzy, bo nic by ich nie wysyłało.

**`PreferencesStore`, jeden zapis:** odczyt z dysku → `SettingsReducer.Apply` → `preferences.json.tmp` z `Flush(true)` → `File.Replace(tmp, plik, .bak)`, a bez pliku docelowego `File.Move` → `PreferencesChanged` → odświeżenie `last-good\preferences.json`. Każdy wyjątek I/O daje `PreferencesWriteFailed` i usuwa `.tmp`. `File.Replace` może zawieść po przeniesieniu starego pliku do `.bak`; gdy wtedy nie ma pliku docelowego, store przywraca go z `.bak`. Szew testu to delegat przed podmianą, jak w `AudioMuteJournalFile`.

**Bramka gotowości** jest w store, a nie u wywołującego, więc żaden późniejszy bilet nie zapisze niczego w okresie próbnym. Gdy supervisor nie dostał sygnału, i tak zrobi rollback po 120 s, dlatego nieudany `Signal()` nie otwiera zapisu.

**Kopia `last-good\`** bierze bajty wczytane przy starcie, a nie ponowny odczyt: autor mógł zmienić plik techniczny po starcie, a tej treści nikt nie sprawdził. Pliki idą przez `AtomicFile`.

**Pusty `config\` przed ticketem 1.4** kończy się ekranem błędu, więc App nie dochodzi do gotowości. Wiersze nowej instalacji sprawdza się na tabeli startu, Orchestratorze i store, bez okna.

**Powtórzenia:** nowe klasy używają jednego zapisu pliku tymczasowego z `AtomicFile`. `AudioMuteJournalFile` i `InputConfigFile` zostają osobno: pierwszy ma już flush i swój szew, a drugi należy do `--calibrate-input`, którego bilet nie zmienia.

**Ryzyko przyjęte:** wersja odrzucona z `configErrors` z powodu zepsutego `preferences.json` zostaje na liście do zmiany pliku technicznego. Tak każe AD-24 (`ClearRejected`).

**Dokumenty** (znacznik `[zbudowane, ticket 1.1, <data> (auto)]`, reguła „Zmiana AD w budowie”):
- AD-24: znacznik przy zbudowanych punktach: dwa rodzaje plików, zapis, bez zapisu przed gotowością, tabela startu, ostatnia dobra kopia, `ClearRejected`, `--check-config` i `--smoke`. Nagłówek zostaje `[do zbudowania]`.
- AD-11: „Zmiana”: czwarty plik jest zbudowany; brak pliku technicznego buduje ticket 1.4.
- AD-17: „Wpis listy znika (DW-376)” (a): czas zapisu i utworzenia trzech plików technicznych, bez folderu.
- AD-16: `ShellSnapshot` ma na końcu wymagane `userName: string`; pusty tekst znaczy bez imienia.
- `.memlog.md`: wpis `event`. `deferred-work.md`: DW-576 zamknięte przez ticket 1.1. `docs/release.md` (po angielsku): `--check-config` czyta cztery pliki, linia `warning:`.

## Verification

Maszyna: ALDER. Pełny wynik każdego biegu `dotnet test` i `npm test` idzie do `%TEMP%\mediastation-briefs\1.1-<etap>-test-<k>.log`; ścieżkę i nazwy czerwonych testów zapisać w planie.

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez nowych ostrzeżeń
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: kod 0; są w nim testy tabeli startu, reducera, store, rollbacku, `--check-config`, smoke, fixture `v0.3.0` i strażnika literału
- `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` w `web/` -- expected: kod 0; nagłówek z imieniem, bez imienia i równy wzorcowi „przed”
- `npm run build:shell`, potem `npm run test:edge` w `web/` (headless Edge na fixtures) -- expected: kod 0
- `git diff --exit-code v0.3.0 -- tools/samples/config` -- expected: kod 0, przykładowy config bez zmian
- `powershell -NoProfile -File tools/run-gates.ps1 -Ref 1.1` w tle, limit co najmniej 60 min -- expected: ostatnia linia `GATE PASS`

**Live (not-applicable: live checks off):**
- Start zainstalowanej App na kopii configu `v0.3.0`: ekran główny pokazuje „Dzień dobry, Eliza” albo „Dobry wieczór, Eliza”, a log ma `readySignaled` przed zapisem `preferences.json`.
- `tools/check-supervise.ps1`, bieg X: rollback po trzech nieudanych startach, hash `config\` bez zmian.
- Aktualizacja domu autora na UM760: best-effort w akceptacji epiki, którą robi użytkownik.

### Merge of master 2026-12-24

Sesja „Dev 1.1 #2”, ran on ALDER (płyta `B760 Pro RS/D4`). Gałąź przed merge: `1f3da6c4`. `master`: `bb2c6cc8` (ma `eb2cdd09` i backlog-60).

- Merge commit: `4ce71a1c`.
- Pliki z konfliktem (lista w `%TEMP%\mediastation-briefs\1.1-dev-2-conflicts.txt`): tylko `_bmad-output/initiative-mediastation-mvp/deferred-work.md`.
- Rozwiązanie: jeden konflikt we wpisie `DW-494`. Zostały obie strony: najpierw wpis `Update` z `master` (backlog-60), potem dwa wpisy `Update` z gałęzi (Dev 1.1). Wpisy `master` są bez zmian. Wpisy gałęzi mają dalej numery `DW-NEW-1.1-1`, `DW-NEW-1.1-2` i `DW-NEW-1.1-3`.
- Przegląd: nie było go. Lista plików z konfliktem nie ma pliku poza `_bmad-output/`.
- Bramki, jej self-testu i testów ta sesja nie uruchamiała: bramkę merge robi Epic Lead po handoffie.

Komendy:

| Komenda | Kod wyjścia | Commit |
| --- | --- | --- |
| `git merge-base --is-ancestor 78a917360cdf72d3077695bf1b4bcc02183191f1 HEAD` | 0 | `1f3da6c4` |
| `git merge --no-edit master` | 1 (konflikt) | `1f3da6c4` + `bb2c6cc8` |
| `git diff --name-only --diff-filter=U` po rozwiązaniu | 0, pusty wynik | przed `4ce71a1c` |
| `git diff --check` | 0, pusty wynik | przed `4ce71a1c` |
| `git grep -n -E "^(<<<<<<<\|=======\|>>>>>>>)( \|$)" -- <plik z konfliktem>` | 1 (brak trafień) | przed `4ce71a1c` |
| `git commit --no-edit` | 0 | `4ce71a1c` |
| `dotnet build MediaStation.slnx` (log `%TEMP%\mediastation-briefs\1.1-dev-2-build.log`) | 0; 0 błędów, 18 ostrzeżeń | `4ce71a1c` |

## Auto Run Result

Status: built

- Etap: dev, ran on ALDER (płyta `B760 Pro RS/D4`), baza `022f8a11`. Droga: `full`. Przegląd: `thorough`.
- Zmiana: App czyta `config\preferences.json` i pisze go tylko przez `PreferencesStore`, po pierwszej gotowości. Tabela startu w Core rozpoznaje dom sprzed zmiany i nową instalację. Imię w powitaniu idzie do Shella w snapshocie. Zapis `.tmp` robi flush na dysk (DW-576 zamknięte). Stempel configu liczy tylko trzy pliki techniczne.

Pliki:
- `src/MediaStation.Core/Config/{Preferences,PreferencesReader,StartupPreferences,SettingsReducer}.cs` (nowe): rekord wyborów, odczyt, tabela startu, reducer.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Preferences.cs` (nowy), `Orchestrator.cs`, `Contracts/*`, `Ports/Ports.cs`: komunikaty, port i `userName` w snapshocie.
- `src/MediaStation.Core/Config/{ConfigValidation,ShellSnapshotFactory}.cs`, `Cli/{ConfigCheck,CliArgs}.cs`, `Supervise/SupervisorRun.cs`: wybory w wyniku configu, `--check-config`, komentarze.
- `src/MediaStation.App/Config/{ConfigLoader,PreferencesStore,LastGoodCopy}.cs` (nowe), `ConfigFileReader.cs`, `CheckConfigMode.cs`: odczyt, jeden autor zapisu, ostatnia dobra kopia.
- `src/MediaStation.App/{CompositionRoot,TeardownSequence}.cs`, `Orchestrator/CommandRouter.cs`, `Supervise/{AtomicFile,ReadinessSignal,VersionFolderStore}.cs`: bramka gotowości, flush, stempel.
- `web/shell/src/{headerInfo.ts,Header.tsx,Placeholder.tsx,App.tsx,bridge.ts}`, `web/vitest.config.ts`: imię ze snapshotu.
- `tests/`, `web/**/*.test.*`, `tools/check-shell-long-title.ps1`: testy, fixture `v0.3.0` i „przed”, snapshot checku z `userName`.
- Architektura (znaczniki AD-24, AD-11, AD-16, AD-17) z `.memlog.md`, `deferred-work.md`, `docs/release.md`.

Przegląd (34 uwagi: high 0, medium 13, low 17, false 3, maybe-false 1; wiersze w Review Triage Log):
- Poprawki: 15 grup, medium 8, low 7.
- Odłożone: 1 (`DW-NEW-1.1-1`, medium (unverified), owner ticket 1.5).
- Odrzucone, z powodem:
  - stary `.bak` po błędzie zapisu (low): potrzebne ręczne skasowanie i błąd dysku naraz;
  - połówka pary surrogate w wartości i w nazwie pola (2 × low): tylko plik pisany ręcznie;
  - brak pliku pomija kopie (low): tak każe tabela startu; odzyskiwanie buduje inna epika;
  - test rollbacku nie może nie przejść (false): nie przejdzie, gdy zapis wyprzedzi `OpenWrites()`;
  - plik w cp1250 (low): tak samo jak pliki techniczne;
  - lista odrzuconych po naprawie `preferences.json` (low): intencja liczy tylko pliki techniczne;
  - „Eliza” w nowym domu z ręcznymi plikami (low): tak każe tabela startu;
  - zapis `last-good\` przy drugim starcie (false): E01-REQ-07;
  - zmiany poza intencją (false): są w zadaniach planu.
- Follow-up review recommendation: true. Ryzyko niesprawdzone: bramkę w `CompositionRoot` (`Signal()` → `OpenWrites()` → `ReadinessReported`) sprawdza tylko test tekstu źródła, a App nie była uruchomiona.

Verification:
- `tools/run-gates.ps1 -Ref 1.1`, bieg 1 na kodzie `daa220b5`: `GATE FAIL`. Czerwony tylko `dotnet-test`: `TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit` (czas ścienny 3,7 s przy limicie 2 s, `DW-494`). Kod wyjścia i czas biegu: not recorded. Log `%TEMP%\mediastation-briefs\1.1-dev-gate-1.log`.
- `tools/run-gates.ps1 -Ref 1.1`, bieg 2 (start 05:46) na `bfb0d841`: zatrzymany bez wyniku, bo muteks ma najpierw Backlog Lead (polecenie Ticket Leada, 05:52). To nie jest czerwony wynik.
- Merge `master` (`a94dcdb4`, z ticketem 1.2) do gałęzi: `59581cac`. Jeden konflikt w `.memlog.md` architektury; zostały oba wpisy.
- `tools/run-gates.ps1 -Ref 1.1`, bieg 3 na `59581cac`: `GATE FAIL`. Czerwony tylko ten sam test z `DW-494` (2,1 s przy limicie 2 s); `DOTNET passed=6518 failed=1`, inne kroki zielone. Kod wyjścia i czas biegu: not recorded. Log `%TEMP%\mediastation-briefs\1.1-dev-gate-3.log`. Żadna inna bramka wtedy nie biegła.
- `tools/run-gates.ps1 -Ref 1.1`, bieg 4 na commicie `c881b43e` (kod jak w biegu 3, doszedł tylko wpis w `deferred-work.md`): kod 0, `GATE PASS`, 2048 s kroków. `DOTNET passed=6519 failed=0`, vitest 2480, Edge 112, `CHECKS runs=14 failed=0`, `MAP gap=0`. Log `%TEMP%\mediastation-briefs\1.1-dev-gate-4.log`. Bramka obejmuje `dotnet test --filter "Category!=Desktop"`, `npm ci`, `contracts`, `build:shell`, `typecheck`, `npm test`, `test:edge`, self-testy checków (w tym `check-shell-long-title -SelfTest`) i mapę pokrycia.
- Uwaga o regule bramki: biegi 1 i 3 były czerwone na tym samym teście `DW-494`, a kod biegu 3 miał już `master`. Potraktowałem bieg 3 jako pierwszy wynik na nowym kodzie i powtórzyłem go raz.
- `dotnet build MediaStation.slnx` na poprawkach przeglądu i po merge `master`: kod 0, 0 błędów.
- `git diff --exit-code v0.3.0 -- tools/samples/config`: kod 0.
- Biegi przed bramką: `1.1-dev-test-1.log` (wzorzec „przed” na kodzie `022f8a11`, zielony); `-test-2.log` na `e7ba9666` (7 czerwonych: 6 przypiętych oczekiwań w `CompositionRootStartupOrderTests`, `ShellSnapshotContractTests`, `CoreMessageContractTests`, poprawione w `0f5af4cd`, i `RunGatesSelfTestPart3Tests` `step-timeout`, DW-491); `-test-3.log` 289/289; `-test-4.log` npm 2481/2481; `-test-5.log` Edge 112/112; `-test-6.log` na poprawkach przeglądu 99/99; `-test-7.log` `headerInfo.test.ts` 9/9. Wszystkie w `%TEMP%\mediastation-briefs\`.
- Live: not-applicable, `live checks off` (start zainstalowanej App, `check-supervise.ps1` bieg X, `check-shell-long-title.ps1`, UM760).

Ryzyka:
- Aktualizacja domu autora na UM760 zostaje dla akceptacji epiki.
- Ticket 1.4: skasowanie pliku technicznego nie zmienia stempla configu. Gdy brak pliku przestanie być błędem, taka naprawa nie wyczyści listy odrzuconych.
- `DW-NEW-1.1-1` czeka na ticket 1.5.

## Independent review

2026-12-24 (auto), sesja „Review 1.1”, ran on ALDER, baza `78a91736`, kod `c5748dbc`. Skill `bmad-review`, diff gałęzi względem `master` bez pliku planu. Soczewki: adversarial (ADV, 14 uwag), edge-case-hunter (ECH, 7), verification-gap (VG, 4). Razem 25 uwag: 13 patch, 3 defer, 9 reject.

### Triage

| Uwaga | Decyzja | Poprawka albo powód |
| --- | --- | --- |
| VG-1, ADV-7: bramkę gotowości sprawdza tylko tekst źródła | patch | Nowa klasa `Config/ReadinessGate.cs` bez WPF. `ReadinessGateTests` sprawdza kolejność, jedno wykonanie, nieudany sygnał i drogę migracji na prawdziwych `PreferencesStore`, `ConfigLoader` i Orchestratorze. Test źródła sprawdza już tylko argumenty w `CompositionRoot` |
| ECH-5, ADV-8: ekran główny przed ustawieniem kroków gubi zapis bez wpisu w logu | patch | Bramka pamięta gotowość i wykonuje kroki przy `Attach`. `Attach` jest po `loop.Start()` |
| ECH-1, ECH-7: połówka pary surrogate w nazwie pola wywraca start i `--check-config` | patch | `PreferencesReader.Parse` zamienia `InvalidOperationException` na błąd configu. Pierwszy przegląd odrzucił to jako low, ale skutek był sprzeczny z E01-REQ-08. Dwa nowe przypadki testu |
| ECH-3, ADV-4: nieudany zapis bez pliku przywraca stary `.bak` | patch | `Recover` przywraca plik tylko wtedy, gdy plik był przed tym zapisem. Test `A_failed_write_without_a_file_does_not_bring_an_older_backup_back` |
| VG-2: test smoke sam wybiera sposób odczytu | patch | Test źródła `The_smoke_mode_reads_the_choices` |
| VG-3: brak testu dwóch zepsutych plików naraz | patch | Test `A_broken_technical_file_and_broken_choices_are_both_reported` |
| VG-4: linia `warning:` bez testu przy kodzie 6 | patch | Test `A_bad_choice_beside_an_error_is_a_warning_line_after_the_error` |
| ADV-12: test flush nie sprawdza kolejności z nazwy | patch | Test dopasowuje zapis, flush, zwrot i przeniesienie |
| ADV-3: wiersz „pusty” tabeli startu nie działa jeszcze w App, a test buduje zmianę ręcznie | patch | Znacznik w AD-24 mówi o tickecie 1.4. Test bierze zmianę z tabeli startu |
| ECH-4, ADV-5: utrata zasilania w środku `File.Replace` | defer | `DW-NEW-1.1-2`, owner ticket 1.5. Naprawa zmienia regułę AD-24 |
| ADV-10: gotowość między `IsSet` i `Kill()` supervisora | defer | `DW-NEW-1.1-3`, owner backlog. Wyścig sprzed ticketu; naprawa zmienia AD-17 |
| ECH-2: połówka pary surrogate w wartości blokuje zapis | reject | Taki plik powstaje tylko ręcznie. Zapis kończy się zgłoszonym błędem, a plik zostaje bez zmian |
| ADV-1: naprawa `preferences.json` nie czyści listy odrzuconych | reject | Tak każą E01-REQ-04 i AD-24 |
| ADV-2: nowy dom z plikami technicznymi dostaje „Eliza” | reject | Tak każą E01-REQ-02 i tabela startu. Pytanie o wydanie bez ticketu 1.4 jest w `Open` handoffu |
| ADV-6: krótka blokada `preferences.json` daje ekran błędu | reject | Macierz planu każe tak dla pliku bez dostępu; pliki techniczne działają tak samo |
| ECH-6, ADV-9: nieudany sygnał zamyka zapis także poza okresem próbnym | reject | Macierz planu każe zamknąć zapis do końca procesu. Uwaga jest jednak prawdziwa: zdanie Design Notes „i tak zrobi rollback po 120 s” dotyczy tylko okresu próbnego. Sprawa jest w `Open` handoffu |
| ADV-11: `.tmp` zostaje w `last-good\` po błędzie | reject | Następna kopia tego pliku nadpisuje `.tmp`; E01-REQ-07 nie mówi o pliku tymczasowym |
| ADV-13: udany zapis nie ma wpisu w logu | reject | Kryteria nie żądają wpisu, a dowodem migracji jest sam plik |
| ADV-14: imię ze znakami niewidocznymi albo wieloma znakami łączonymi | reject | Dziś imię zmienia się tylko ręcznie w pliku. Wpis z UI i jego reguły buduje ticket 1.7 |

### Verification

- `dotnet build MediaStation.slnx` na kodzie `cf4a9d31`: kod 0, 0 błędów, 18 ostrzeżeń.
- Pauza bramek od Ticket Leada: 09:03–10:42. Żaden bieg nie był zatrzymany.
- `git diff --exit-code v0.3.0 -- tools/samples/config`: kod 0.
- Testy celowane na `7173e2c9` (kod jak w `cf4a9d31`; klasy `ReadinessGate`, `Preferences*`, `CheckConfigMode`, `SmokeMode`, `SuperviseModeSource`, `CompositionRoot*`, `Teardown*`): kod 0, 159/159. Log `%TEMP%\mediastation-briefs\1.1-review-test-1.log`.
- Merge `master` (`db830d4e`, z backlog-61) do gałęzi: `315cfb76`, bez konfliktu.
- Bramka `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 1.1` na `315cfb76`, jeden bieg od 10:43: kod 1, `GATE FAIL`, 1947 s od startu do końca logu. Log `%TEMP%\mediastation-briefs\1.1-merge-gate.log`. Czerwony tylko krok `dotnet-test`, jeden test: `MediaStation.Core.Tests.TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit` (`took 00:00:02.0076951` przy limicie 2 s, `DW-494`). `DOTNET passed=6531 failed=1 skipped=0`. Inne kroki zielone: vitest 2480, Edge 112, node 379, `CHECKS runs=14 failed=0`, `MAP gap=0`.
- Ten sam test osobno na `315cfb76` (`dotnet test tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&FullyQualifiedName~TestWaitTests"`): kod 0, 8/8. Log `%TEMP%\mediastation-briefs\1.1-review-test-2.log`.
- Bramka nie była powtórzona. Log nie pokazuje błędu systemu ani obcego biegu obciążeniowego, a tylko wtedy zasada (`fp-lead-core`, `references/ticket-builds.md`, „A red the ticket did not cause”) pozwala na drugi bieg na tym samym kodzie. Gałąź nie zmienia `TestWait*`. Naprawę ma backlog-60 (`02fda4ee`), dziś tylko na gałęzi `integration/backlog-50-57-60`.
- Self-test bramki na `315cfb76`: Windows PowerShell 5.1 kod 0, `SELFTEST PASS (55 cases)`; pwsh 7 kod 0, `SELFTEST PASS (55 cases)`. Logi `%TEMP%\mediastation-briefs\1.1-review-selftest-5.1.log` i `1.1-review-selftest-7.log`.
- Wynik przeglądu: `blocked` na czerwonej bramce. Uwagi przeglądu są zamknięte.
- Punkty żywe: `not-applicable`, powód `live checks off`.
