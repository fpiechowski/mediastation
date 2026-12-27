---
title: 'Ekran błędu konfiguracji naprawia konfigurację jednym przyciskiem'
type: feature
ticket: '4'
created: '2026-12-26'
status: built
baseline_revision: '05f580106992acc5af17962883e98fb744b65ee1'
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
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** E04-REQ-13, E04-REQ-14, E04-REQ-15, E04-REQ-16, E04-REQ-17, E04-REQ-18, E04-REQ-19, E04-REQ-20, E04-REQ-21, OKR-1, INV-5, INV-7, INV-8

**Problem:** Ekran „Coś nie gra w konfiguracji” nie ma akcji, podaje stałą ścieżkę (DW-573) i każe poprawić plik ręcznie. Po naprawie supervisor dalej trzyma wersje odrzucone z powodu configu (DW-594).

**Approach:** Czysta funkcja w Core liczy z czterech plików i ich kopii jeden plan naprawy. Ten plan daje pierwszy przycisk i kroki operacji na plikach. Shell wysyła Intent `configRecovery`, Orchestrator zleca operację, czeka 3 s i kończy proces kodem 19, a supervisor od razu startuje dziecko.

## Boundaries & Constraints

**Always:**
- INV-5 (profile, logowania i `data\` zostają), INV-7 (treść pliku technicznego zmienia tylko przywrócona kopia), INV-8 (kontrakt MVP). Obowiązują AD-24, AD-17, AD-16, AD-14 i AD-26.
- Przycisk i operacja na plikach używają tego samego planu.
- Po każdym przerwaniu operacji następny start daje ekran błędu albo naprawiony dom, nigdy wartości migracji.
- Każda treść sprzed akcji leży potem w `config\` pod nazwą pliku, pod `.broken-…` albo w `last-good\`. Operacja nie nadpisuje istniejącego pliku `.broken-…`.
- Operacja staje na pierwszym nieudanym kroku.
- App czyta kopie z `last-good\` tylko wtedy, gdy start ma błędy configu.
- 3 s to stała w Core. Czas liczy Orchestrator z zegara, który dostał w konstruktorze.
- Tytuł, wskazówka, przyciski i zdanie o restarcie są w `strings.pl.json` i `strings.en.json`.
- Folder `config` ma w ścieżce nazwę konta Windows. Nie trafia do logu ani do `ToString()`.
- Zmiany w `Orchestrator.cs`, `ShellSnapshot.cs` i `CompositionRoot.cs` są małe: równolegle zmieniają je epic-hosty-moonlight i epic-wlasne-kafelki. Logika idzie do nowych plików.
- Testy .NET biegną z filtrem `Category!=Desktop`. `hitl` zostaje `false`.

**Never:**
- Nauczone przyciski na ekranie błędu (4.1, E04-REQ-06). Sekcja Wersja (4.3). Kreator po „Zacznij od nowa”.
- Tłumaczenie powodów błędu i linii „…i jeszcze K błędów” (epic-wersja-angielska). Zmiana języka klawiatury ekranowej na ekranie błędu (AD-9).
- `File.Replace`, trzeci przycisk, komunikat `settings` na ekranie błędu, timer w Shellu, nowy klucz w `settings.json`.
- Zmiana rollbacku w okresie próbnym, reguł zapisu `preferences.json`, formatu `rejected-versions.json` i `ConfigFolderStamp`.
- Start aplikacji z kafelka na ekranie błędu.
- Zmiana architektury, UX i pliku biletu.
- Start MediaStation, Edge z oknem, żywe checki, sondy (poza `-SelfTest`), konto Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E04-REQ-13 | Zepsuty plik techniczny | `apps.json` zepsuty, `preferences.json` dobry; kopia dobra, zła albo jej nie ma | pierwszy przycisk `restore` w każdym z trzech wariantów | — |
| E04-REQ-13 | Dwa zepsute, kopia `apps.json` | `apps.json` i `input.json` zepsute, `preferences.json` dobry | `restore`: `apps.json` z kopii, `input.json` tylko odłożony | — |
| E04-REQ-13 | Dwa zepsute, kopia `preferences.json` | `apps.json` i `preferences.json` zepsute | `restore`: `preferences.json` z kopii, `apps.json` tylko odłożony | — |
| E04-REQ-13 | Dwa zepsute, kopia tylko `apps.json` | `apps.json` i `preferences.json` zepsute | `startOver`: wszystkie istniejące pliki odłożone | — |
| E04-REQ-13 | Brak `preferences.json` | zepsuty plik techniczny bez dobrej kopii; to samo z dobrą kopią | `startOver`; `restore` | przy dwóch zepsutych wystarczy jeden bez dobrej kopii, żeby był `startOver` |
| E04-REQ-13 | Zła kopia | kopii nie da się przeczytać, nie jest JSON-em albo nie przechodzi walidacji swojego pliku | jak brak kopii | wyjątek odczytu kopii nie przerywa startu |
| E04-REQ-13 | Obsługa | strzałki, OK `press`, klik | Lewo i Góra: pierwszy przycisk; Prawo i Dół: drugi; OK i klik wysyłają `configRecovery` | na krawędzi fokus stoi; OK `long` i `repeat`, Back i Home nic nie robią; przy otwartej klawiaturze ekranowej fokusu nie widać, a klik nic nie robi |
| E04-REQ-14 | `restore` z kopią | zepsuty `apps.json`, dobra kopia | `apps.json.broken-<rrrrMMdd-GGmmss>` ma starą treść, a `apps.json` ma bajty kopii; reszta bajt w bajt bez zmian | zajęty plik: trzy próby przeniesienia co 200 ms, potem błąd operacji |
| E04-REQ-14 | `restore` bez dobrej kopii | zepsuty `input.json` | tylko nazwa `.broken-…`; następny start ma mapę bazową i wpis `configFileDefaulted` | — |
| E04-REQ-14 | Plik zniknął przed OK | zepsutego pliku już nie ma | kopia wraca; bez kopii krok nic nie robi | — |
| E04-REQ-15 | `startOver` | cztery pliki, `profiles\`, `data\`, `last-good\` | pliki techniczne, potem `preferences.json`, mają nazwy `.broken-…`; foldery bez zmian; następny start daje `Preferences.NewInstall` i wbudowany rejestr | brakujący plik jest pominięty |
| E04-REQ-16 | `retry` | dowolny błąd | `config\` bajt w bajt bez zmian, kod 19 po 3 s | — |
| E04-REQ-17 | Czas | operacja trwa 0 s; 5 s; kończy się błędem | koniec po 3 s; po 5 s; po max(3 s, błąd) | nieudana operacja też daje kod 19 i wraca ekran błędu |
| E04-REQ-17 | Cisza | drugi klik, każda Action (także Home `press` i `long`) i każdy Intent po pierwszej akcji | brak drugiej operacji, Commands i Actions do Shella | Intent daje wpis `intentIgnored` z powodem `restarting` |
| E04-REQ-17 | Obca akcja | Intent z akcją, której ekran nie pokazuje, albo Intent na ekranie głównym | nic się nie dzieje | `intentIgnored`: `notOffered`, `noConfigError` |
| E04-REQ-17 | Otwarta klawiatura ekranowa | `configRecovery` w trybie `osk` | klawiatura znika w tym samym kroku, snapshot ma `restarting: true` | — |
| E04-REQ-17 | Supervisor | dziecko kończy się kodem 19 poza okresem próbnym | następny start bez opóźnienia, licznik backoffu bez zmian, wpis `info` | koniec sesji Windows ma pierwszeństwo |
| E04-REQ-18 | Przerwanie | zatrzymanie przed każdym krokiem `restore` i `startOver`, dla każdego wiersza przycisków | start na kopii folderu: błąd configu albo dom po naprawie | resztka `.tmp` nie przeszkadza następnej próbie |
| E04-REQ-19 | Gotowość po kodzie 19 | lista ma `configErrors` i `notReady` innych wersji | zostaje `notReady`; `superviseRejectCleared` z `reason: configRecovered` | nieudany zapis listy: `superviseRejectClearFailed`, jak dziś |
| E04-REQ-19 | Bez naprawy | po kodzie 19 znów ekran błędu; gotowość bez kodu 19 i bez zapisu configu | lista bez zmian | druga gotowość w tym samym biegu nie używa znacznika |
| E04-REQ-20 | Folder i język | inny data root; `preferences.json` z `en` na polskim Windows; `auto`; plik zepsuty albo brak pliku | folder z `Paths`; `en`; język Windows; język Windows | długa ścieżka łamie się w linii i nie wychodzi poza ekran |
| E04-REQ-21 | Okres próbny | `probation.json` z tą wersją albo nieczytelny, dowolna akcja | `config\` bez zmian, brak kodu 19, przyciski zostają | `intentIgnored` z powodem `probation` albo `probationUnreadable` |

</intent-contract>

## Code Map

**Core** (`src/MediaStation.Core/`)
- `Config/ConfigValidation.cs` -- `Validate(files, builtInForMissing)` sprawdza każdy plik osobno, więc słownik z jednym plikiem sprawdza jedną kopię.
- `Config/StartupPreferences.cs` -- `Resolve` i `HasTechnicalFile`: tabela startu. Brak `preferences.json` obok pliku technicznego daje wartości migracji. Nie zmieniaj.
- `Config/PreferencesReader.cs`, `LanguageRule.cs` (`Resolve(choice, windowsLanguage)`), `BuiltInConfig.cs` (`ErrorScreen`), `ConfigPreflight.cs` (`RequiredFiles`) -- użyj.
- `Config/ShellSnapshotFactory.cs` -- snapshot startowy (`rev` 0). Musi mieć te same nowe pola, żeby ekran nie mignął złym językiem.
- `Contracts/ShellSnapshot.cs` -- kolejność pól rekordu to kontrakt JSON; nowe pole idzie na koniec. `Contracts/Messages.cs` (Intents, `ErrorCode`), `AppCommands.cs` (Commands), `MessageTypes.cs` (rejestr nazw).
- `Orchestrator/Orchestrator.cs` -- `Handle`, `Snapshot()`, `_configErrors`, parametry opcjonalne konstruktora. `Orchestrator.Timers.cs` -- `OnTimerElapsed`; zajęte stałe `TimerId`: -1, -2, -3, -4, ten bilet bierze -5. `Orchestrator.Osk.cs` -- `CloseOsk(OskReasons.Exit, restoreRouting: true, withSnapshot: false)`. `Orchestrator.Launch.cs:78` -- odrzucenie Intentu z `IgnoredIntent`.
- `Orchestrator/Orchestrator.Home.cs` -- `OnAction`: długie Home daje dziś `SendKey` w każdym stanie, więc cisza musi być sprawdzona przed nim, na początku `Handle`.
- `Cli/ExitCode.cs` -- ostatni kod to 18.
- `Supervise/SupervisorRun.cs` -- po końcu dziecka (wiersze 296–337): koniec sesji, `ApplyVersion`, okres próbny, `ShouldRestart`, backoff. `NoteReady` woła `ClearRejected` → `RejectedVersions.ClearOnReady`. `RunState` trzyma stan biegu.
- `Supervise/ReadinessDecision.cs` -- reguła okresu próbnego; użyj `Resolve(signalled: false, …)`.

**App** (`src/MediaStation.App/`)
- `Config/ConfigLoader.cs` -- przy błędzie `Loaded` jest puste, a wybory z `preferences.json` giną; wynik musi je dać ekranowi błędu. `ConfigFileReader.cs`, `LastGoodCopy.cs` (`FolderName`) -- użyj.
- `Supervise/AtomicFile.cs` -- `WriteTemporary` robi `Flush(true)`. `Config/PreferencesStore.cs` -- wzór: trzy próby przeniesienia co 200 ms na wstrzykniętym zegarze i szew `atStep`.
- `Config/ReadinessGate.cs` -- ma prywatny odczyt pliku próby; wydziel go do wspólnego użycia, zachowanie bramki zostaje.
- `Supervise/ApplyUpdateExecutor.cs` -- wzór wykonawcy, który odpowiada `CommandCompleted` albo `CommandFailed` i woła `shutdown(kod)`.
- `Orchestrator/CommandRouter.cs` (port opcjonalny), `Shell/ShellMessageGate.cs` (lista Intentów), `Hosts/HostSelection.cs` (`CreateOrchestrator`), `CompositionRoot.cs` (`StartRun`, wiersze ok. 320–580).

**Shell** (`web/shell/src/`)
- `ConfigErrorScreen.tsx` -- polskie teksty i stała ścieżka. `configErrors.ts` -- `MAX_VISIBLE_ERRORS`. `App.tsx:103,147` -- akcje i kliki idą dziś zawsze do logiki ekranu głównego, także na ekranie błędu. `bridge.ts` -- strażnik snapshotu, `IntentPayloads`, `sendIntent`. `text.ts` -- `text(language, key, params)`. `tokens.css` -- `.config-error*` (od wiersza 578), `.form-button` i `.form-button--focused` (od 861).

**Testy, wzory**
- `tests/MediaStation.Core.Tests/`: `ConfigErrorStartTests.cs`, `OrchestratorConfigErrorTests.cs`, `PreferencesStoreTests.cs` (szew), `SupervisorRunConfigErrorsTests.cs`, `RejectedVersionsTests.cs`, `OrchestratorTestSupport.cs:115` (stary snapshot bez nowego pola). Projekt linkuje pliki App w `.csproj`: dopisz nowe.
- `web/page/edge/shell-computers.edge.test.ts` i `shell-steps.ts` -- trzy skale, dwa języki, zrzuty.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Config/ConfigRecoveryPlan.cs` (nowy) i `tests/MediaStation.Core.Tests/ConfigRecoveryPlanTests.cs` (nowy) -- czysta funkcja: stan czterech plików (dobry, zepsuty, brak) i dobra kopia tak albo nie → pierwsza akcja i uporządkowane kroki `restore` i `startOver`; test na każdej kombinacji -- przycisk i operacja mają jeden plan.
- [x] `src/MediaStation.Core/Contracts/ShellSnapshot.cs`, `Messages.cs`, `AppCommands.cs`, `MessageTypes.cs`, `src/MediaStation.Core/Cli/ExitCode.cs` -- ostatnie pole snapshotu `configRecovery` (`null` albo `{ language, folder, firstAction, restarting }`), Intent `ConfigRecovery{ action }`, Commands `RepairConfig{ action }` i `RequestRestart`, `ErrorCode.ConfigRepairFailed`, `RestartRequested = 19` -- kontrakt całej drogi.
- [x] `src/MediaStation.App/Config/ConfigLoader.cs`, `src/MediaStation.App/Config/ConfigRecoverySource.cs` (nowy) -- przy błędach configu: stan plików, wybór języka z czytelnego `preferences.json`, odczyt i walidacja kopii, plan i sprawdzone bajty kopii -- jedyne miejsce, które czyta `last-good\`.
- [x] `src/MediaStation.App/Config/ConfigRepair.cs` (nowy), `src/MediaStation.App/Config/ConfigRecoveryExecutor.cs` (nowy) -- kroki planu na plikach ze szwem przed każdym krokiem, na własnym wątku; jedna odpowiedź na `RepairConfig`; `RequestRestart` woła `shutdown(19)`; log ma nazwę pliku, krok i typ wyjątku, bez ścieżki -- operacja nie blokuje kolejki Orchestratora.
- [x] `src/MediaStation.App/Config/ReadinessGate.cs`, `src/MediaStation.App/Config/ProbationReader.cs` (nowy) -- wydziel odczyt pliku próby -- ekran błędu i bramka gotowości mają jedną regułę.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.ConfigRecovery.cs` (nowy), `Orchestrator.cs`, `Orchestrator.Timers.cs` -- Intent, cisza na początku `Handle`, timer -5, koniec operacji, `RequestRestart` raz, pole w snapshocie; parametr konstruktora z językiem, folderem, pierwszą akcją i powodem blokady -- decyzje i czas są w Core.
- [x] `src/MediaStation.Core/Config/ShellSnapshotFactory.cs`, `src/MediaStation.App/Hosts/HostSelection.cs`, `src/MediaStation.App/Orchestrator/CommandRouter.cs`, `src/MediaStation.App/Shell/ShellMessageGate.cs`, `src/MediaStation.App/CompositionRoot.cs` -- okablowanie; plik próby czytany raz, tylko przy błędach configu -- droga działa w produkcji.
- [x] `src/MediaStation.Core/Supervise/RejectedVersions.cs`, `SupervisorRun.cs`, `SupervisorBackoff.cs` (komentarz) -- `ClearOnReady(…, configRecovered)`, powód `configRecovered`, znacznik w `RunState` do pierwszej gotowości, start od razu po kodzie 19 poza okresem próbnym -- DW-594.
- [x] `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- teksty z Design Notes -- E04-REQ-20.
- [x] `web/shell/src/configErrorNav.ts` (nowy), `ConfigErrorScreen.tsx`, `configErrors.ts`, `App.tsx`, `bridge.ts`, `tokens.css` -- fokus dwóch przycisków, OK i klik, zdanie w miejscu przycisków, folder i język ze snapshotu, `MAX_VISIBLE_ERRORS` = 4, żeby przyciski mieściły się w title-safe -- E04-REQ-13, DW-573.
- [x] `tests/MediaStation.Core.Tests/ConfigRepairTests.cs`, `OrchestratorConfigRecoveryTests.cs`, `ConfigRecoveryStartTests.cs` (nowe) oraz istniejące `OrchestratorConfigErrorTests.cs`, `ConfigErrorStartTests.cs`, `RejectedVersionsTests.cs`, `SupervisorRunConfigErrorsTests.cs`, `ReadinessGateTests.cs`, `CommandRouterTests.cs`, `ShellMessageGateTests.cs`, `CoreMessageContractTests.cs`, `ShellSnapshotContractTests.cs`, `ShellSnapshotFactoryTests.cs`, `ExitCodeTests.cs`, `PolishLiteralGuardTests.cs` (usuń wyjątek dla `ConfigErrorScreen.tsx`), `OrchestratorTestSupport.cs`, `MediaStation.Core.Tests.csproj` -- pokryj każdy wiersz macierzy dla .NET, test zachowania treści i test z linii `Verify` biletu -- ryzyko wysokie.
- [x] `web/shell/src/configErrorNav.test.ts` (nowy), `ConfigErrorScreen.test.tsx`, `App.test.tsx`, `bridge.test.ts` i literały snapshotu w testach `web/shell/src/` i `web/page/edge/`; `web/page/edge/shell-config-error.edge.test.ts` (nowy) -- wiersze Shella; L3 z `restore`, `startOver` i zdaniem, w `pl` i `en`, w trzech skalach, z długą ścieżką i pięcioma błędami; zrzuty w `artifacts/l3-config-error/` -- wygląd i obsługa na prawdziwym buildzie Shella.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-573 i DW-594: `status: done <data>` i `resolution` z commitem i nazwami testów -- oba wpisy należą do tego biletu.

**Acceptance Criteria:**
- E04-REQ-13: WHEN ekran błędu się pokaże, MediaStation shall pokazać dwa przyciski pod listą błędów, z fokusem na pierwszym, a oba shall mieścić się w title-safe przy pięciu błędach z powodami w dwóch liniach.
- E04-REQ-14: WHEN użytkownik wybierze `restore` na folderze tymczasowym z zepsutym `apps.json` i dobrą kopią, proces shall dostać kod 19, a następne `ConfigLoader.Load` shall nie mieć błędów.
- E04-REQ-14, E04-REQ-15: WHEN dowolna akcja się skończy, każda treść sprzed akcji shall leżeć w `config\` pod nazwą pliku, pod `.broken-…` albo w `last-good\`.
- E04-REQ-15, INV-5: WHEN MediaStation startuje po `startOver`, MediaStation shall pokazać ekran główny na wartościach wbudowanych, a `profiles\` i `data\` shall być bajt w bajt takie same.
- E04-REQ-17: WHEN użytkownik wybierze akcję, ekran shall pokazać zdanie o restarcie w miejscu obu przycisków, a tytuł, wskazówka i lista błędów shall zostać.
- E04-REQ-18: IF operacja stanie przed dowolnym krokiem, THEN start na kopii folderu shall dać błąd configu albo dom po naprawie, nigdy imię i język migracji.
- E04-REQ-20: WHILE ekran błędu jest widoczny, pierwszy snapshot (`rev` 0) i każdy następny shall mieć ten sam język i folder.
- E04-REQ-21, INV-7: WHILE wersja jest w okresie próbnym, `config\` shall być bajt w bajt taki sam po każdej z trzech akcji, a po trzech nieudanych startach shall zadziałać dzisiejszy rollback.
- INV-8, OKR-1: Dom bez błędów configu shall mieć snapshot jak przed biletem, poza nowym polem `configRecovery: null`.

## Implementation Notes

Etap dev, 2026-12-26, maszyna ALDER (`B760 Pro RS/D4`), baza `05f580106992acc5af17962883e98fb744b65ee1`. Ten etap pracował w jednej sesji, bez subagentów implementacji.

**Decyzje (auto), 2026-12-26.**

- Plik zepsuty to plik z błędem wczytania. Ekran i naprawa mają więc jedną regułę.
- Kopię z `last-good\` czytam tylko dla zepsutych plików.
- `startOver` ma krok dla każdego z trzech plików technicznych, także dla brakującego. Krok dla brakującego pliku nic nie robi. Plik, który pojawi się po wczytaniu, też więc odchodzi.
- Dodałem `ErrorCode.ConfigRepairFailed`. To odpowiedź na `RepairConfig`, gdy krok się nie uda.
- `intentIgnored` z ekranu błędu ma `appId` `-`.
- Do `ReadinessGateTests.cs` nie dodałem testu. Reguła odczytu pliku próby przeszła do `ProbationReader.cs` bez zmiany i ma testy bramki.

**Pliki wspólne z innymi epikami (małe zmiany):** `CompositionRoot.cs`, `Orchestrator.cs`, `ShellSnapshot.cs`, `Messages.cs`, `MessageTypes.cs`, `AppCommands.cs`, `CommandRouter.cs`, `strings.pl.json`, `strings.en.json`.

**Nowe pliki testów:** `ConfigRecoveryPlanTests.cs`, `ConfigRepairTests.cs`, `OrchestratorConfigRecoveryTests.cs`, `ConfigRecoveryStartTests.cs`, `ConfigHome.cs`, `configErrorNav.test.ts`, `shell-config-error.edge.test.ts`.

**Weryfikacja przed review**, maszyna ALDER, kod commita `38a8f2f3`.

| Polecenie | Kod wyjścia | Wynik | Zapis |
| --- | --- | --- | --- |
| `dotnet test --filter "Category!=Desktop"` | 0 | 7783 zielone, 0 czerwonych | `%TEMP%\mediastation-briefs\4.4-dev-test-3.log` |
| `npm ci`, `npm run contracts` | 0 | | `4.4-dev-test-4.log` |
| `npm run typecheck`, `npm test` | 0 | 2783 zielone | sesja dev |
| `npm run contracts`, `npm run build:shell`, `npm run test:edge` | 0 | 175 zielonych | `4.4-dev-test-5.log` |
| `npx vitest run --config vitest.edge.config.ts shell-config-error` | 0 | po wydłużeniu powodów do dwóch linii | `4.4-dev-test-6.log` |

Czerwone po drodze: `4.4-dev-test-1.log` to błąd kompilacji nowego testu `ConfigRecoveryStartTests.cs`. `4.4-dev-test-2.log` ma 10 czerwonych testów ze starymi listami kontraktu: `SupervisorBackoffTests.Every_exit_code_has_a_restart_decision`, `TilePreferencesTests.Without_a_hidden_tile_the_first_snapshot_is_the_one_from_before_the_change`, trzy testy `CoreMessageContractTests` (`Export_schemas…`, `Command_failed_schema…`, `Registry_names…`), `ShellSnapshotContractTests.Schema_requires…`, dwa testy `CompositionRootStartupOrderTests`, `PreferencesStoreTests.The_home_screen_after_the_migration…` i `MoonlightHomeRegressionTests.The_home_screen_of_a_home_without_computers…`. Poprawiłem testy, nie zachowanie. W `4.4-dev-test-4.log` typecheck miał 3 błędy typów, a `npm test` 3 czerwone testy ze starym limitem pięciu błędów.

Zrzuty `pl` i `en` w `artifacts/l3-config-error/` obejrzałem: przyciski leżą w title-safe.

**Weryfikacja po poprawkach z review**, 2026-12-27, maszyna ALDER, kod commita `78383e1c`. Każde polecenie biegło z `NO_COLOR=1` i trzymało mutex bramki.

| Polecenie | Kod wyjścia | Wynik | Zapis |
| --- | --- | --- | --- |
| `dotnet test --filter "Category!=Desktop"` | 0 | 7785 zielonych, 0 czerwonych | `%TEMP%\mediastation-briefs\4.4-dev-test-7.log` |
| `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` | 0 | 2783 zielone | `4.4-dev-test-8.log` |
| `npm run build:shell`, `npm run test:edge` | 0 | 175 zielonych | `4.4-dev-test-8.log` |

Zrzuty `pl` i `en` po zmianie tokenów obejrzałem: przyciski i zdanie o restarcie leżą w title-safe.

## Plan Change Log

## Review Triage Log

### 2026-12-27 — Review pass
- verdicts: 29 findings — high 0, medium 5, low 17, false 7, maybe-false 0
- findings:
  - `[low]` `[patch]` Zdanie o restarcie i odstęp przycisków nie mają tokenów z DESIGN; komentarz CSS mówi o 5 błędach — potwierdzone w `tokens.css` i `config-error-actions`: `gap` jest teraz `--space-3`, kolor zdania `--text-2`, komentarz mówi o 4 błędach.
  - `[low]` `[reject]` Bez supervisora ekran mówi „Uruchamiam się od nowa”, a proces tylko się kończy — prawda, i tak mówi Design Notes. Instalacja startuje zawsze pod supervisorem (skrót ma `--launch`), więc to dotyczy tylko ręcznego startu exe. Naprawa wymaga nowego tekstu albo nowego stanu ekranu.
  - `[low]` `[reject]` DW-594 ma `done`, a ręczne usunięcie pliku i utrata znacznika w pamięci zostawiają listę — architektura przyjmuje oba skutki (AD-24, „Usunięcie pliku też nie”; znacznik w pamięci), a `resolution` mówi o ręcznej naprawie. Naprawa wymaga nowej reguły i trwałego stanu.
  - `[low]` `[reject]` `restore` i `startOver` nie sprawdzają plików ponownie przed działaniem — plan powstaje raz, przy starcie (intent: jeden plan dla przycisku i operacji). Poprawka zrobiona ręcznie zostaje pod `.broken-…`. Ponowne sprawdzenie to nowa gałąź i inny plan niż na przycisku.
  - `[low]` `[reject]` Czekanie na koniec operacji nie ma limitu — AD-24 każe kończyć proces po końcu operacji. Zawieszenie operacji na lokalnym dysku nie zdarza się w zwykłym użyciu, a limit to drugi timer. `Thread.Start` rzuca tu w praktyce tylko `OutOfMemoryException`.
  - `[medium]` `[patch]` Zepsuty plik tylko do odczytu zatrzymuje `restore` przy każdej próbie — potwierdzone sondą w folderze tymczasowym (`File.Move` z nadpisaniem: `UnauthorizedAccessException`). `ConfigRepair` zdejmuje atrybut w kroku `replace`; test `ConfigRepairTests.A_read_only_broken_file_is_repaired`.
  - `[low]` `[reject]` Tylko przeniesienie ma trzy próby — macierz i Design Notes dają próby przeniesieniu. Po błędzie odczytu start wraca do tego samego ekranu i użytkownik próbuje ponownie. Ponowienia odczytu i zapisu to nowa logika.
  - `[low]` `[reject]` W okresie próbnym przyciski wyglądają na czynne i nic nie robią, także przy nieczytelnym `probation.json` — tak mówi wiersz E04-REQ-21 („przyciski zostają”), a Design Notes nazywa ryzyko. Nieczytelny plik próby razem z zepsutym configiem to podwójna awaria.
  - `[false]` `[reject]` Log nie mówi, że wybrano `retry` — `restore` i `startOver` piszą `configRepaired` albo `configRepairFailed` przed `configRestartRequested`, bo restart czeka na odpowiedź. `configRestartRequested` bez tych wpisów to `retry`.
  - `[medium]` `[patch]` Okablowania produkcyjnego nie pilnuje żaden test — nowy test `CompositionRootStartupOrderTests.The_config_error_screen_gets_the_probation_the_context_and_the_end_of_the_process`.
  - `[low]` `[reject]` Bez supervisora kod 19 zamyka MediaStation — ten sam fakt co w wierszu 2, z tym samym powodem.
  - `[medium]` `[patch]` Zepsuty plik tylko do odczytu albo bez prawa odczytu zatrzymuje `restore` — część o atrybucie naprawiona jak w wierszu 6. Plik, którego nie da się przeczytać, kończy operację błędem z decyzji planu (Design Notes, „Kroki `restore`”): treść musi mieć kopię `.broken-…`, a nazwa pliku nie może zniknąć.
  - `[low]` `[reject]` Folder w miejscu pliku configu daje ekran błędu po każdej naprawie — ktoś musi ręcznie utworzyć folder o nazwie pliku. Naprawa to zmiana nazwy folderu użytkownika, a tego plan nie ma.
  - `[low]` `[reject]` `RepairConfig` bez odpowiedzi zostawia zdanie o restarcie na zawsze — jak w wierszu 5.
  - `[low]` `[reject]` Nieudany odczyt albo zapis listy przy pierwszej gotowości gubi znacznik naprawy — DW-594 i wiersz E04-REQ-19 dają znacznik tylko pierwszej gotowości, a nieudany zapis działa „jak dziś” (`superviseRejectClearFailed`).
  - `[medium]` `[patch]` Nic nie pilnuje, że korzeń daje `recovery?.Context` Orchestratorowi i `app.Shutdown(code)` wykonawcy — ten sam nowy test co w wierszu 10.
  - `[medium]` `[patch]` Nic nie pilnuje, że korzeń daje ekranowi błędu wersję z instalacji i plik próby — ten sam nowy test.
  - `[low]` `[patch]` Komentarz w `tokens.css` mówi o 5 błędach — poprawiony jak w wierszu 1.
  - `[false]` `[reject]` Ekran pokazuje cztery błędy, a E04-REQ-13 mówi o pięciu — kryterium żąda przycisków w title-safe przy pięciu błędach; test L3 ma pięć błędów, cztery widoczne i linię „…i jeszcze 1 błąd”. Limit 4 jest w zadaniu i w Design Notes.
  - `[low]` `[patch]` Komentarz w `tokens.css` mówi o 5 błędach — poprawiony jak w wierszu 1.
  - `[low]` `[reject]` Wpis DW-594 jest szerszy niż naprawa — jak w wierszu 3.
  - `[false]` `[reject]` Test przerwania nie sprawdza, że naprawiony dom nie ma wartości migracji — przy `restore` bez `preferences.json` wartości z tabeli startu to dom sprzed awarii (Design Notes). E04-REQ-18 mówi o przerwaniu, a test porównuje stan po przerwaniu.
  - `[false]` `[reject]` Brakujący `preferences.json` z dobrą kopią nie wraca — AD-24: `restore` przywraca tylko zepsute pliki, a brak pliku nie jest błędem.
  - `[false]` `[reject]` W okresie próbnym `startOver` przy ekranie z `restore` daje `notOffered`, nie `probation` — Shell nie wysyła tej akcji, a `config\` i tak się nie zmienia. To wiersz E04-REQ-17 („obca akcja”).
  - `[low]` `[reject]` Odczyt w `writeBroken` nie ma ponowień — jak w wierszu 7.
  - `[low]` `[reject]` Bez supervisora ekran obiecuje restart — jak w wierszu 2.
  - `[low]` `[reject]` Drogę ekran → pliki → kod 19 → dziecko testy sprawdzają w częściach — każde ogniwo ma test, a okablowanie ma teraz test z wiersza 10. Cała droga wymaga żywego biegu (`live checks off`).
  - `[false]` `[reject]` E04-REQ-15 sprawdza `ConfigLoader.Load`, nie snapshot ekranu głównego — start z `Config` różnym od `null` i bez błędów pokazuje ekran główny, a to sprawdzają testy startu.
  - `[false]` `[reject]` Brak nowego testu trzech startów z ekranem błędu — `SupervisorRunConfigErrorsTests.Three_config_error_codes_on_probation_roll_back_and_reject_the_version_with_the_reason_config_errors` i test z eventem `ConfigBlocked` to sprawdzają, a ten bilet nie zmienia tej drogi.

## Design Notes

Plan powstał na maszynie ALDER (płyta `B760 Pro RS/D4`), na bazie `7bbc422a`. Decyzje są (auto), 2026-12-26.

**Kolejność `startOver`.** Najpierw odchodzą dobre pliki techniczne, potem zepsute pliki techniczne, a na końcu `preferences.json`. AD-24 każe tylko dać `preferences.json` na koniec. To nie wystarcza, gdy tego pliku nie ma: po odłożeniu zepsutego `apps.json` zostaje sam dobry `input.json`, a taki folder daje wartości migracji.

```text
brak preferences.json, apps.json zepsuty bez kopii, input.json dobry
źle:    apps.json -> .broken | przerwanie | start: input.json sam = migracja
dobrze: input.json -> .broken | przerwanie | start: apps.json zepsuty = ekran błędu
```

**Kroki `restore`.** Dla pliku z dobrą kopią: treść zepsutego pliku do pliku tymczasowego z `Flush(true)` i przeniesienie na nazwę `.broken-…`; sprawdzone bajty kopii do `<nazwa>.tmp` z `Flush(true)`; jedno `File.Move` na nazwę pliku. Plik `.broken-…` nigdy nie jest więc zapisany do połowy. Plik techniczny bez dobrej kopii ma jeden `File.Move`. Zepsuty plik, którego nie da się przeczytać, kończy operację błędem bez zmiany.

**Nazwa.** Cała operacja ma jeden znacznik czasu lokalnego `yyyyMMdd-HHmmss`. Gdy taka nazwa już jest, operacja kończy się błędem, a następna próba ma nowy znacznik.

**`restore` bez `preferences.json`.** Dobra kopia zepsutego pliku technicznego wraca, a start używa tabeli startu dla takiego folderu. To jest skończona naprawa i dom sprzed awarii. E04-REQ-18 mówi o przerwaniu, a do ostatniego kroku zepsuty plik stoi na miejscu, więc start daje ekran błędu.

**Snapshot zamiast `settings`.** Ekran błędu dostaje język i folder w snapshocie, także w `rev` 0. Komunikat `settings` na ekranie błędu dalej nie istnieje.

**Okres próbny.** Przyciski są widoczne, ale akcja nic nie robi. Supervisor kończy takie dziecko zaraz po sygnale o błędzie configu, więc użytkownik zwykle nie zdąży nacisnąć. Ryzyko: nieczytelny `probation.json` blokuje przyciski także poza okresem próbnym. To ta sama ostrożna reguła co przy zapisie `preferences.json` (AD-24).

**Koniec procesu.** `RequestRestart` wychodzi raz, gdy minęły 3 s i przyszła odpowiedź na `RepairConfig`. Przy `retry` nie ma `RepairConfig`, więc liczy się tylko czas. Bez supervisora kod 19 tylko kończy proces.

**Cisza.** Jedno sprawdzenie na początku `Handle` obejmuje każdą Action i każdy Intent. Zdarzenia systemu działają dalej. Zewnętrzne `ApplyVersionRequested` może skończyć proces w trakcie operacji; to bezpieczne, bo każdy krok znosi przerwanie.

**Teksty.** Przyciski, tytuł i zdanie są z EXPERIENCE („Voice and Tone”). Wskazówki nie ma w tej tabeli, więc zostaje tekst MVP z miejscem na folder:

| Tekst | PL | EN |
| --- | --- | --- |
| Tytuł | Coś nie gra w konfiguracji | Something is off in the configuration |
| Wskazówka | Popraw pliki w {folder} i uruchom MediaStation ponownie. | Fix the files in {folder} and start MediaStation again. |
| `restore` | Przywróć poprzednie ustawienia | Restore the previous settings |
| `startOver` | Zacznij od nowa | Start over |
| `retry` | Spróbuj jeszcze raz | Try again |
| Restart | Uruchamiam się od nowa. Przez chwilę zobaczysz pulpit. Nic nie naciskaj. | I am restarting. You will see the desktop for a moment. Do not press anything. |

**Miejsce.** Pięć błędów z powodami w dwóch liniach kończy się na ok. 982 px z 1026 px. Przyciski potrzebują ok. 80 px, więc lista pokazuje cztery błędy, a resztę liczy linia „…i jeszcze K”.

**Ryzyka.** Restart pod prawdziwym supervisorem, widok pulpitu i fizyczny pilot nie mają dowodu w tym bilecie. Sprawdza je akceptacja epiki na UM760 (UX-20).

## Verification

**Commands:**
- `dotnet test --filter "Category!=Desktop"` -- expected: zero czerwonych testów. Pełny wynik idzie do `%TEMP%\mediastation-briefs\4.4-dev-test-<k>.log`; ścieżka i każdy czerwony test idą do planu.
- `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` w `web/`, w tej kolejności -- expected: kod 0.
- `npm run contracts`, `npm run build:shell`, `npm run test:edge` w `web/` -- expected: kod 0, zrzuty w `artifacts/l3-config-error/`; obejrzyj zrzuty `pl` i `en` w trzech skalach.
- `tools/run-gates.ps1` z `NO_COLOR=1` -- expected: `GATE PASS`. Zmienna jest potrzebna do scalenia backlog-63 (znana czerwień `check-checks-module` w pwsh 7, DW-616). Uruchom w tle z limitem co najmniej 60 min i czekaj na `GATE PASS` albo `GATE FAIL`.
- Przed bramką przeczytaj `list_queued_prompts`. Bramki po scaleniu idą pierwsze. Nie startuj bramki, gdy dwie lub więcej czekają. Kolejność: epic-wlasne-kafelki, epic-hosty-moonlight, ta epika.

**Live (not-applicable: live checks off):**
- Restart pod prawdziwym supervisorem po każdej z trzech akcji i pulpit przez ok. 3 s: `not-applicable`, `live checks off`.
- Fizyczny pilot, pad i klik myszą na ekranie błędu: `not-applicable`, `live checks off`.

### Merge of master 2026-12-27

Etap dev, próba 2, 2026-12-27 (auto), maszyna ALDER (`B760 Pro RS/D4`). Commit merge'a: `cade9864df1530e193d22689983f3a098ca486d5` (rodzice: `fe82ef11` z gałęzi biletu i `d2cc0c74` z `master`).

**Drugi merge.** W czasie pierwszego merge'a `master` dostał commit `0cff1566` (status ticketa 3.4). Commit merge'a: `5b6720565371799ca4f0368f216f582109ceb214`, bez konfliktów. Zmienia tylko jeden plik ticketa w `_bmad-output/`, więc testy z tabeli nie biegły drugi raz.

**Konflikty.** Jeden plik (pierwszy merge):

- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: obie strony dodały wpisy na końcu pliku. Wpisy z `master` (DW-620 do DW-625) zostały bez zmian. Po nich stoi wpis tej gałęzi `DW-NEW-4.4-1`. Zamknięcia DW-573 i DW-594 z tej gałęzi scaliły się bez konfliktu.

Pozostałe pliki zmienione po obu stronach scaliły się automatycznie: `CompositionRoot.cs`, `Messages.cs`, `Orchestrator.cs`, `Orchestrator.Failures.cs`, `CompositionRootStartupOrderTests.cs`, `CoreMessageContractTests.cs` i `MediaStation.Core.Tests.csproj`.

**Review.** `bmad-review` nie biegł: lista konfliktów nie ma pliku poza `_bmad-output/`.

**Weryfikacja**, commit `cade9864`, z `NO_COLOR=1`, pod mutexem bramki. Zapis: `%TEMP%\mediastation-briefs\4.4-dev-2-verify.log`.

| Polecenie | Kod wyjścia | Sekundy | Wynik |
| --- | --- | --- | --- |
| `dotnet build` | 0 | 14 | 0 błędów, 19 ostrzeżeń |
| `dotnet test --no-build --filter "Category!=Desktop"` | 0 | 147 | 7955 zielonych, 0 czerwonych, 0 pominiętych |
| `npm run contracts` (w `web/`) | 0 | 4 | zielone |
| `npm run typecheck` (w `web/`) | 0 | 3 | zielone |
| `npm test` (w `web/`) | 0 | 17 | 2783 zielone |
| `npm run build:shell` (w `web/`) | 0 | 4 | zielone |
| `npm run test:edge` (w `web/`, Edge headless) | 0 | 366 | 176 zielonych |

`tools/run-gates.ps1` nie biegł: pełną bramkę uruchamia Epic Lead w swoim oknie merge'a. Żywe checki: `not-applicable`, `live checks off`.

### Red merge gate 2026-12-27

Etap dev, próba 3, 2026-12-27 (auto), maszyna ALDER (`B760 Pro RS/D4`). Bramka scalenia 4.4 miała jeden czerwony test: `RemovedProfileTests.A_write_does_not_wait_for_the_delete_of_a_profile`, `the store did not get there in time`, czas 15 197 ms (log `%TEMP%\mediastation-briefs\4.4-gate\dotnet-test.log`).

**Przyczyna.** Test czyta `preferences.json` w pętli. Windows odmawia wtedy `File.Move` na ten plik (`UnauthorizedAccessException`), także przy `FileShare.Delete`. Store czeka 200 ms na następną próbę na swoim zegarze. Test dawał mu `FakeTimeProvider`, którego nikt nie przesuwał, więc wątek store'a stawał na stałe. Czas 15 s to 10 s limitu testu i 5 s zamykania store'a. Kod produktu używa zegara systemowego, więc błąd dotyczy tylko testu.

**Zmiana.** Poprawka `WaitFor` przyszła z `master` (`bf0e8454`, ticket 5.1). Ta gałąź dodaje dwa commity w `RemovedProfileTests.cs`:

- `7722ca9c`: pozostałe czekania z `Patience` kończą się na `TestWait.HangGuard`, a `Patience` znika.
- `4978f6ed`: store w teście dostaje domyślnie `TimeProvider.System`.

**Odstępstwo od polecenia Ticket Leada.** Polecenie z 14:30 dopuszczało w tym pliku tylko poprawki czekań z `Patience`. Commit `4978f6ed` wychodzi poza nie, bo wersja z `master` z tymi poprawkami nadal była czerwona pod sondą, a zamknięcie DW-610 byłoby wtedy nieprawdziwe. `git revert 4978f6ed` cofa tylko tę zmianę; DW-610 trzeba wtedy otworzyć ponownie.

**Sonda** nie jest w żadnym commicie. Na czas `release.Set()` otwierała `preferences.json` i trzymała go 100 ms.

**Ryzyko.** Czytelnik, który trzyma plik przez wszystkie 3 próby store'a (około 400 ms), nadal dałby czerwony test. Pętla testu czyta plik bardzo krótko.

**Polecenia.** `<k>` to `dotnet test --project tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter-class MediaStation.Core.Tests.RemovedProfileTests`, a `<p>` to to samo polecenie z `--filter "Category!=Desktop"` zamiast `--filter-class`. Każde biegło pod mutexem bramki. Logi: `%TEMP%\mediastation-briefs\4.4-dev-3-<nazwa>.log`.

| Nazwa | Polecenie | Kod | Stan | Kod wyjścia | Sekundy | Wynik |
| --- | --- | --- | --- | --- | --- | --- |
| `probe-red` | `<k>` | stary test z sondą | `ec4ad882` + zmiana niezacommitowana | 2 | 26 | 1 czerwony (15 176 ms), 17 zielonych |
| `probe-waits-only` | `<k>` | same czekania przez `TestWait`, z sondą | `ec4ad882` + zmiana niezacommitowana | 2 | 47 | 1 czerwony (35 214 ms), 17 zielonych |
| `probe-master-red` | `<k>` | `master` i czekania, z sondą | `7722ca9c` + sonda | 2 | 52 | 1 czerwony (35 196 ms), 17 zielonych |
| `probe-clock-green` | `<k>` | z zegarem systemowym i sondą | `7722ca9c` + zmiana niezacommitowana | 0 | 7 | 18/18 |
| `final-class` | `<k>` | końcowy | `673a0666` | 0 | 8 | 18/18 |
| `final-core` | `<p>` | końcowy | `673a0666` | 0 | 201 | 7446/7446 |

**Merge `master`.** Dwa merge:

- `bfe5e0c9` (rodzice `ec4ad882` i `23c9a7e1`, z ticketem 5.1). Jeden konflikt, w `deferred-work.md`: wpisy z `master` (DW-626 do DW-630) zostały bez zmian, po nich stoi `DW-NEW-4.4-1`.
- `673a0666` (rodzice `4978f6ed` i `d999f6cc`, `live_run` i sonda dryfu). Bez konfliktów.

`bmad-review` nie biegł: żaden konflikt nie był poza `_bmad-output/`. Pełna bramka nie biegła. Żywe checki: `not-applicable`, `live checks off`.

### Merge of master 2026-12-27 (2)

Etap dev, próba 4, 2026-12-27 (auto), maszyna ALDER (`B760 Pro RS/D4`). Commit merge'a: `38f5224bbe5167be52e3d6982cae26deeb06de11` (rodzice: `1e49f47b` z gałęzi biletu i `9c918463` z `master`, z ticketem 2.7).

**Konflikty.** Jeden plik:

- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: obie strony dodały wpisy na końcu pliku. Wpisy z `master` (DW-631 do DW-633) zostały bez zmian. Po nich stoi wpis tej gałęzi `DW-NEW-4.4-1`. `master` nie zamknął DW-610, więc DW-610 zostaje zamknięty jak na gałęzi. Zamknięcia DW-573 i DW-594 też zostały.

Pozostałe pliki zmienione po obu stronach scaliły się automatycznie: `CompositionRoot.cs`, `CompositionRootStartupOrderTests.cs` i `MediaStation.Core.Tests.csproj`.

**Review.** `bmad-review` nie biegł: lista konfliktów nie ma pliku poza `_bmad-output/`.

**Weryfikacja**, commit `38f5224b`, z `NO_COLOR=1`, pod mutexem bramki. Przed commitem merge'a: brak niescalonych ścieżek, `git diff --check` czysty, brak znaczników konfliktu. Zapis: `%TEMP%\mediastation-briefs\4.4-dev-4-verify.log`.

| Polecenie | Kod wyjścia | Sekundy | Wynik |
| --- | --- | --- | --- |
| `dotnet build` | 0 | 17 | 0 błędów, 19 ostrzeżeń |
| `dotnet test --filter "Category!=Desktop"` | 0 | 227 | 8078 zielonych, 0 czerwonych, 0 pominiętych |

Testy web nie biegły: merge nie zmienia plików w `web/`. `tools/run-gates.ps1` i `tools/live-run.ps1` nie biegły. Żywe checki: `not-applicable`, `live checks off`.

### Merge of master 2026-12-27 (3)

Etap dev, próba 5, 2026-12-27 (auto), maszyna ALDER (`B760 Pro RS/D4`). Commit merge'a: `e76dda9a0ffb4430d77a73e88393514f4a09ca76` (rodzice: `82f1c45f` z gałęzi biletu i `a40bce6c` z `master`, z backlog-64 i mergami dokumentów).

**Drugi merge.** W czasie biegu testów `master` dostał pięć commitów (do `ba01ba17`). Commit merge'a: `af1d5228769db9bbead8149c16edd9d8687c98b8` (rodzice: `23394f55` z gałęzi biletu i `ba01ba17` z `master`), bez konfliktów. Zmienia pliki ticketów w `_bmad-output/` oraz pliki procesu: `AGENTS.md`, `.agents/skills/fp-ticket-lead/SKILL.md`, `_bmad/custom/bmad-build-auto.toml` i `_bmad/custom/fp-lead-core.toml`. Nie zmienia kodu ani testów, więc polecenia z tabeli nie biegły drugi raz. Review nie biegł: nie było konfliktu.

**Konflikty.** Jeden plik (lista: `%TEMP%\mediastation-briefs\4.4-dev-5-conflicts.txt`):

- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: obie strony dodały wpis na końcu pliku. Wpis z `master` (DW-634) został bez zmian. Po nim stoi wpis tej gałęzi `DW-NEW-4.4-1`. `master` nie zamknął DW-610, więc DW-610 zostaje zamknięty jak na gałęzi. Zamknięcia DW-573 i DW-594 też zostały.

`PreferencesStoreTests.cs` scalił się automatycznie.

Linia `Update` z `master` w DW-479 mówi, że `RemovedProfileTests` ma `Patience` 10 s (DW-610). Po merge'u to nieaktualne: commit `7722ca9c` z tej gałęzi usunął `Patience`. Linia została bez zmian, bo wpisy z `master` zostają takie, jakie są.

**Review.** `bmad-review` nie biegł: lista konfliktów nie ma pliku poza `_bmad-output/`.

**Weryfikacja**, commit `e76dda9a`, pod mutexem bramki. Przed commitem merge'a: brak niescalonych ścieżek, `git diff --check` czysty, brak znaczników konfliktu. Logi: `%TEMP%\mediastation-briefs\4.4-dev-5-build.log` i `4.4-dev-5-test.log`.

| Polecenie | Kod wyjścia | Sekundy | Wynik |
| --- | --- | --- | --- |
| `dotnet build` | 0 | 16 | 0 błędów, 19 ostrzeżeń |
| `dotnet test tests/MediaStation.Core.Tests --filter "Category!=Desktop"` | 0 | 218 | 7507 zielonych, 0 czerwonych, 0 pominiętych |

Testy web nie biegły (polecenie Ticket Leada). `tools/run-gates.ps1` i `tools/live-run.ps1` nie biegły: pełną bramkę uruchamia Epic Lead w swoim oknie merge'a. Żywe checki: `not-applicable`, `live checks off`.

## Auto Run Result

Status: built

Etap dev, 2026-12-27, maszyna ALDER (`B760 Pro RS/D4`), baza `05f580106992acc5af17962883e98fb744b65ee1`.

**Zmiana.** Ekran błędu konfiguracji ma dwa przyciski. Pierwszy to `restore` albo `startOver`, drugi to `retry`. Czysta funkcja w Core liczy jeden plan dla przycisku i dla operacji na plikach. Po wyborze Orchestrator zleca operację, czeka 3 s i kończy proces kodem 19, a supervisor startuje dziecko od razu. Pierwsza gotowość potem usuwa z listy odrzuconych wpisy `configErrors` (DW-594). Ekran pokazuje prawdziwy folder configu i język użytkownika (DW-573).

**Pliki.**

- `src/MediaStation.Core/Config/ConfigRecoveryPlan.cs` (nowy) -- plan naprawy z czterech plików i ich kopii.
- `src/MediaStation.Core/Orchestrator/Orchestrator.ConfigRecovery.cs` (nowy) -- Intent, cisza, timer 3 s, `RequestRestart`.
- `Orchestrator.cs`, `.Failures.cs`, `.Stop.cs`, `.Timers.cs`, `Ports/Ports.cs` -- podłączenie i port `IConfigRecoveryPort`.
- `Contracts/ShellSnapshot.cs`, `Messages.cs`, `AppCommands.cs`, `MessageTypes.cs`, `Cli/ExitCode.cs` -- pole `configRecovery`, Intent, Commands, błąd i kod 19.
- `Config/ShellSnapshotFactory.cs` -- te same pola w snapshocie `rev` 0.
- `Supervise/RejectedVersions.cs`, `SupervisorRun.cs`, `SupervisorBackoff.cs` -- czyszczenie listy po naprawie i start bez opóźnienia.
- `Strings/strings.pl.json`, `strings.en.json` -- sześć tekstów ekranu.
- `src/MediaStation.App/Config/ConfigRepair.cs`, `ConfigRecoveryExecutor.cs`, `ConfigRecoverySource.cs`, `ProbationReader.cs` (nowe) -- operacja na plikach, wykonawca, odczyt kopii i pliku próby.
- `ConfigLoader.cs`, `ReadinessGate.cs`, `HostSelection.cs`, `CommandRouter.cs`, `ShellMessageGate.cs`, `CompositionRoot.cs` -- okablowanie.
- `web/shell/src/configErrorNav.ts` (nowy), `ConfigErrorScreen.tsx`, `App.tsx`, `bridge.ts`, `configErrors.ts`, `tokens.css` -- przyciski, fokus, teksty i cztery błędy na liście.
- `web/page/edge/shell-steps.ts` i testy .NET, vitest oraz Edge -- dowód.
- `deferred-work.md` -- DW-573 i DW-594 zamknięte.

**Review** (`thorough`, cztery soczewki, jeden przebieg): 29 znalezisk, high 0, medium 5, low 17, false 7. Pełne wiersze są w `## Review Triage Log`.

Poprawione (commit `78383e1c`): 2 wpisy `medium` i 1 wpis `low`.

- `medium`: `restore` nie działał na zepsutym pliku tylko do odczytu.
- `medium`: okablowania ekranu błędu w `CompositionRoot` nie pilnował żaden test.
- `low`: tokeny i komentarz CSS ekranu błędu.

Odłożone: nic.

Odrzucone, z powodem:

- Bez supervisora ekran obiecuje restart, a proces tylko się kończy (3 wiersze): instalacja startuje zawsze pod supervisorem, a naprawa wymaga nowego stanu ekranu.
- DW-594 nie obejmuje ręcznego usunięcia pliku ani utraty znacznika w pamięci (2 wiersze): architektura przyjmuje oba skutki.
- `restore` i `startOver` nie sprawdzają plików drugi raz: plan powstaje raz, a treść zostaje pod `.broken-…`.
- Czekanie na operację nie ma limitu (2 wiersze): AD-24 każe czekać na koniec operacji.
- Tylko przeniesienie ma trzy próby (2 wiersze): tak mówią macierz i Design Notes.
- W okresie próbnym przyciski nic nie robią: tak mówi wiersz E04-REQ-21.
- Plik bez prawa odczytu zatrzymuje `restore` (część znaleziska o atrybucie): decyzja planu, treść musi mieć kopię `.broken-…`.
- Folder w miejscu pliku configu: wymaga ręcznego błędu i zmiany nazwy folderu użytkownika.
- Nieudany zapis listy gubi znacznik: DW-594 daje go tylko pierwszej gotowości.
- Całą drogę ekran → dziecko testy sprawdzają w częściach: cała droga wymaga żywego biegu.
- Fałszywe (7): wybór `retry` widać w logu; cztery błędy spełniają E04-REQ-13; `restore` bez `preferences.json` to dom sprzed awarii; brakujący plik nie jest zepsuty; niepokazana akcja daje `notOffered`; start bez błędów pokazuje ekran główny; trzy starty z rollbackiem mają już testy.

**Ponowny review.** `followup_review_recommended: true`, bo poprawione są dwa wpisy `medium`. Ryzyko bez testu zachowania: okablowanie w `CompositionRoot` sprawdza tylko test tekstu źródła. Żaden test nie uruchamia korzenia, więc prawdziwy kod 19 procesu pod supervisorem nie ma dowodu.

**Weryfikacja.**

- `dotnet test --filter "Category!=Desktop"`: kod 0, 7785 z 7785 (`4.4-dev-test-7.log`).
- `npm ci`, `contracts`, `typecheck`, `test`: kod 0, 2783 testy; `build:shell`, `test:edge`: kod 0, 175 testów (`4.4-dev-test-8.log`).
- `tools/run-gates.ps1 -Ref 4.4` z `NO_COLOR=1` (DW-616): `GATE PASS`, kod commita `78383e1c`; checki 2062 zielone, 0 czerwonych, 20 pominiętych (`4.4-gate-run-1.log`). Kod wyjścia 0, ostatnia linia `GATE PASS`, suma czasów kroków z logu 1670 s (Ticket Lead 4.4, 2026-12-27).
- Żywe checki: `not-applicable`, `live checks off`.

**Ryzyka, które zostają.** Restart pod prawdziwym supervisorem, widok pulpitu przez ok. 3 s i fizyczny pilot nie mają dowodu. Sprawdza je akceptacja epiki na UM760. Nieczytelny `probation.json` razem z zepsutym configiem zostawia przyciski bez działania.

`bmad-build-auto` jest przestarzały; zastępuje go `bmad-agent-dev` (Amelia) w trybie auto.

## Independent review

`bmad-review`, 2026-12-27 (auto), maszyna ALDER (`B760 Pro RS/D4`), diff `7bbc422a..c713a696` bez `_bmad-output`. Soczewki: `adversarial` (13 znalezisk), `edge-case-hunter` (9) i `verification-gap` (5). Soczewki `structure` i `prose` nie biegły, bo treść to kod. Razem 27 znalezisk: 9 `patch`, 3 `defer`, 15 `reject`.

**Poprawione** (commit `aaec187f`)

| Znalezisko | Soczewka | Poprawka |
| --- | --- | --- |
| Bez `preferences.json` przerwany `startOver` mógł zostawić tylko zepsuty plik z dobrą kopią. Następny start dawał wtedy `restore`, a po nim dom z wartościami migracji (E04-REQ-18) | edge-case-hunter | `ConfigRecoveryPlan.For`: zepsuty plik bez dobrej kopii odchodzi jako ostatni plik techniczny. Ze starą kolejnością oba nowe sprawdzenia są czerwone (`4.4-review-test-0.log`) |
| Test przerwania nie miał takiego wiersza i nie porównywał domu po drugiej próbie | edge-case-hunter | Nowy wiersz w `ConfigRepairTests`, porównanie przycisku i domu po każdym przerwaniu, a w `ConfigRecoveryPlanTests` każdy skrócony `startOver` dla 256 stanów |
| Kod 19 prawdziwego procesu pod prawdziwym supervisorem nie miał dowodu | adversarial, verification-gap | `SupervisorKillTests.A_child_that_ends_with_the_restart_code_is_started_again_at_once`: prawdziwy `SupervisorRun`, launcher produktu i proces, który kończy się kodem 19 |
| Drogę wyboru przez pętlę, router i timer sprawdzał tylko test tekstu źródła | adversarial, verification-gap | `ConfigRecoveryStartTests.Restore_goes_through_the_real_loop_router_and_timer_and_ends_with_exit_code_19_once`. Argumentów w `CompositionRoot` dalej pilnuje tylko test tekstu: nowy typ okablowania to większa zmiana pliku, który równolegle zmieniają dwie epiki |
| Nic nie sprawdzało, że znacznik kodu 19 przeżywa awarię dziecka przed gotowością | verification-gap | `The_mark_of_code_19_stays_through_a_child_that_fails_before_readiness` |
| Test „żadna Action nie daje Intent” wołał logikę ekranu głównego, której ekran błędu już nie używa | verification-gap | Test usunięty z `ConfigErrorScreen.test.tsx`; reguła dla ekranu bez części naprawy jest w `App.test.tsx`, na drodze aplikacji |
| `tools/check-shell-long-title.ps1` ma snapshot bez pola `configRecovery`, więc Shell go odrzuca (dwóch pól brakowało już przed biletem) | verification-gap | Snapshot ma `computersUnreadable`, `configRecovery` i `computer`. Żywy bieg checku: `not-applicable`, `live checks off` |

**Odłożone**

- Nieczytelny `probation.json` blokuje oba przyciski na stałe, a ekran nie podaje powodu (adversarial, 2 znaleziska) oraz jeden nieudany odczyt tego pliku blokuje je do końca procesu (adversarial): `DW-NEW-4.4-1`. Naprawa zmienia regułę AD-24, więc nie należy do tego przeglądu.

**Odrzucone**

- Bez supervisora ekran obiecuje restart (adversarial, edge-case-hunter): AD-24 i opis kodu 19 to przyjmują, a instalacja startuje zawsze pod supervisorem.
- Operacja bez limitu czasu (adversarial, edge-case-hunter): AD-24 każe czekać na koniec operacji.
- Naprawa odkłada plik poprawiony ręcznie albo tylko zablokowany przy starcie (adversarial, 2 znaleziska; edge-case-hunter): AD-24 daje jeden plan dla przycisku i operacji, a treść zostaje pod `.broken-…`. Dla poprawionego pliku jest „Spróbuj jeszcze raz”.
- Odczyt zepsutego pliku nie ma ponowień (adversarial, edge-case-hunter): AD-24 daje trzy próby przeniesieniu. Nieudana operacja nic nie zmienia, a ekran wraca.
- Nieudana naprawa nie ma komunikatu (adversarial): E04-REQ-17 każe skończyć proces kodem 19 także po błędzie. Powód jest w logu (`configRepairFailed`).
- Kod 19 po `retry` też czyści odrzucone wersje (adversarial): AD-17, „Po naprawie z ekranu błędu”, wprost obejmuje `retry`.
- `startOver` zostawia stare kopie w `last-good\` (adversarial): tak mówi tabela w AD-24.
- Folder o nazwie pliku configu (edge-case-hunter): wymaga ręcznego błędu, a plan nie ma kroku dla folderu użytkownika.
- Jeden nieudany odczyt pliku próby (edge-case-hunter): poza okresem próbnym pliku zwykle nie ma, a w okresie próbnym blokada jest właściwa. Resztę obejmuje `DW-NEW-4.4-1`.
- Nieudany zapis listy odrzuconych gubi znacznik (edge-case-hunter): AD-17 daje go tylko pierwszej gotowości.

**Weryfikacja**, maszyna ALDER, kod commita `aaec187f`, każdy przebieg z `NO_COLOR=1`. Zapisy leżą w `%TEMP%\mediastation-briefs\`.

| Polecenie | Kod wyjścia | Sekundy | Wynik | Zapis |
| --- | --- | --- | --- | --- |
| `dotnet test --filter "Category!=Desktop"` | 0 | 153 | 7789 zielonych, 0 czerwonych, 0 pominiętych | `4.4-review-test-1.log` |
| `npm run contracts`, `npm run typecheck`, `npm test` | 0 | 4, 4, 17 | 2783 zielone | `4.4-review-test-1.log` |
| `npm run build:shell`, `npm run test:edge` (L3 ekranu w `pl` i `en`) | 0 | 4, 346 | 175 zielonych; obejrzałem zrzuty `pl-restore-1.5` i `en-restarting-1` | `4.4-review-test-1.log` |
| `powershell … -File tools/run-gates.ps1 -SelfTest` | 0 | 272 | `SELFTEST PASS (55 cases)` | `4.4-review-selftest-1.log` |
| `pwsh … -File tools/run-gates.ps1 -SelfTest` | 0 | 329 | `SELFTEST PASS (55 cases)` | `4.4-review-selftest-1.log` |
| `powershell … -File tools/check-shell-long-title.ps1 -SelfTest` | 0 | 1 | `SELFTEST PASS: 18 cases` | `4.4-review-selftest-1.log` |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.4` | 0 | 3171 (z czekaniem na mutex) | `GATE PASS`, `DOTNET passed=7789 failed=0 skipped=0` | `4.4-review-gate-1.log` |

Pozycje `verify` biletu: testy Orchestratora ze sztucznym czasem, L1 `restore` i `startOver` przerwanych przed każdym krokiem, supervisor z kodem 19 i listą odrzuconych oraz L3 w obu językach są zielone. Bramka przeszła za pierwszym razem, więc zmiana `ThreadPoolMinThreads` z `be39ef5c` nie była potrzebna.

Czerwone po drodze: tylko `4.4-review-test-0.log`, celowo ze starą kolejnością `startOver`: `ConfigRecoveryPlanTests.Every_state_of_the_four_files_gives_a_plan_that_keeps_the_rules` i nowy wiersz `ConfigRepairTests.A_stop_before_any_step_leaves_a_config_error_or_the_repaired_home`.

Żywe pozycje (restart prawdziwej aplikacji pod supervisorem, fizyczny pilot, pad i mysz, żywy bieg `check-shell-long-title.ps1`): `not-applicable`, `live checks off`.
