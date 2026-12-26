---
title: 'Komputery z katalogu Moonlight stoją na zakładce Game'
type: feature
ticket: '2'
created: '2026-12-26'
status: in-review
baseline_revision: '1d7a6e6fb4e22cebcf70f0890b6868a6510596fc'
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
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-moonlight-game.html
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** E03-REQ-01, E03-REQ-02, E03-REQ-03, E03-REQ-04, E03-REQ-05, E03-REQ-06, E03-REQ-12, E03-REQ-21, E03-REQ-23, OKR-2, INV-1, INV-4, INV-5, INV-8

**Problem:** Zakładka Game nie zna komputerów z Moonlight. Użytkownik szuka komputera na liście w oknie Moonlight i nie widzi przed startem, czy komputer działa.

**Approach:** Nowy port `IMoonlightCatalog` czyta magazyn przez wymienny czytnik i pyta komputery przez HTTP `serverinfo`. Orchestrator trzyma listę komputerów, jeden warunek odczytu i jeden timer rundy, a snapshot niesie kafelki `host-<uuid>`. Produkcja nie ma jeszcze czytnika, więc ekran domowników się nie zmienia; cała droga działa na sztucznym katalogu.

## Boundaries & Constraints

**Always:**
- INV-1 (zmiana działa od razu), INV-4 (kafelek całej aplikacji pozwala grać przy nieczytelnej liście), INV-5 (kafelki domowników bez zmian), INV-8 (reszta kontraktu MVP). Obowiązują AD-5, AD-14, AD-18, AD-24, AD-25, AD-26 i AD-29.
- Raportu sondy nie ma. Kod działa na sztucznych danych i nie zgaduje formatu magazynu Moonlight.
- Tylko adapter zna adresy. Adres nie jest w żadnym Evencie, Command, snapshocie ani komunikacie do Shella.
- Log i `ToString()` nie mają adresu, nazwy komputera, tytułu gry ani klucza. Log ma `appId` i kod z zamkniętej listy. Dotyczy to też tekstu wyjątków HTTP i JSON.
- Fixture'y mają tylko zmyślone wartości: nazwa `TEST-PC-1`, adres `127.0.0.1`, uuid `00000000-0000-4000-8000-00000000000<n>`.
- Orchestrator jest jedynym właścicielem czasu rundy. Port odpowiada dokładnie jednym Eventem na każdy pytany komputer, także po wyjątku.
- Każdy nowy tekst jest w `strings.pl.json` i `strings.en.json`. W UI jest słowo „komputer”, a nie „host”.
- Testy .NET biegną z filtrem `Category!=Desktop`. `hitl` zostaje `false`.

**Never:**
- Zmiany w `src/MediaStation.App/Hosts/Moonlight/` i w `ProcessAppHost.cs`: równolegle zmienia je bilet 3.5.
- HTTPS, certyfikat i klucz klienta (3.3). Ekran komputera, okładki, `refreshHosts` z `hostId`, `openMoonlight`, `viewChanged` z `hostId`, komunikat `moonlight` (3.4). Wady klienta DW-304, 305, 320, 385, 387, 389, 391, 607 (3.5). Sesja gry i `moonlight-session` (3.6). Rozłączenie i dialog ukrycia komputera z grą (3.6, 3.7). Sekcja Moonlight, `moonlightSection`, `refreshHosts` bez `hostId`, odczyt po powrocie przez Home, wykrycie i brak Moonlight (3.8). Przypięte gry (3.9). Prawdziwy czytnik (3.10). CSV i argument hosta (3.11).
- Operacja zapisu albo parowania w `IMoonlightCatalog`. Zapis w danych Moonlight.
- Zmiana `apps.json`, `input.json` i `settings.json`. Usuwanie wpisu `tiles` komputera, który zniknął.
- Wpis komputera w `SetAppRegistry`: komputer nie jest procesem i nie ma hosta.
- Timer w Shellu. Druga droga odczytu obok tej jednej.
- Start aplikacji i Moonlight, żywe checki, sondy (poza `-SelfTest`), konto Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E03-REQ-01 | Dwa komputery, potem jeden | dobry odczyt z A i B, potem tylko z A; B ma wpis `tiles` | dwa kafelki `host-…`, potem jeden; wpis `tiles` B zostaje; B po powrocie jest dalej ukryty albo widoczny jak przedtem | późny wynik zapytania do B jest pominięty |
| E03-REQ-01 | Ukrycie i kolejność | `setTileHidden` i `setTileOrder` z `host-…` | jeden zapis, kafelek znika albo zmienia miejsce po `PreferencesChanged` | nieznany `host-…`: `unknownTile` |
| E03-REQ-01 | Strona kafelka komputera | `kind: computer`, `own: false` | dwa wiersze: przełącznik i kolejność; bez „Nazwa” | `openTextField` albo `commitText` nazwy: odmowa, bez zapisu |
| E03-REQ-01 | OK i długie OK na komputerze | dowolny stan | Shell nie wysyła Intentu i nie otwiera menu | `launchApp`, `closeApp`, `restartApp` z `host-…` nic nie robią w Core |
| E03-REQ-01 | Kiedy czytać magazyn | start; koniec dowolnego klienta Moonlight; bez widoku z komputerami | jeden `ReadMoonlightStore` na start i na każdy koniec; zero zapytań sieciowych | koniec w trakcie odczytu: jeden ponowny odczyt po odpowiedzi |
| E03-REQ-02 | Trwający warunek | zakładka Game, sztuczny czas | rundy w 0, 20 i 40 s; „Sprawdzam…” tylko w pierwszej | komputer z zapytaniem w toku nie dostaje drugiego |
| E03-REQ-02 | Koniec warunku | aplikacja w `Foreground`, `on: false`, inna zakładka albo ustawienia | `CancelTimer` w tym samym kroku, brak rundy | wynik w toku zmienia stan i pamięć; późny `TimerElapsed` nic nie robi |
| E03-REQ-02 | Powrót | przed 20 s; w 20 s i później | runda 20 s po ostatniej, ostatni stan; runda od razu i „Sprawdzam…” | — |
| E03-REQ-02 | Nowy komputer | magazyn dodaje C, warunek spełniony | jedno zapytanie, tylko do C; C ma „Sprawdzam…”; następna runda w swoim czasie | gdy C to pierwszy komputer w ogóle, to pytanie jest pierwszą rundą |
| E03-REQ-02 | Spokój w sieci | 60 s poza widokiem, host na loopbacku | zero połączeń | — |
| E03-REQ-02 | Stany | poprawna odpowiedź i para; brak odpowiedzi; poprawna odpowiedź bez pary | „Włączony”; „Wyłączony”; „Niesparowany” | kod inny niż 200, zły XML, ponad 64 KB, przekierowanie albo inny `uniqueid`: „Wyłączony” |
| E03-REQ-02 | Terminy | serwer przyjmuje połączenie i milczy | wynik po 2 s; całość na komputer najwyżej 5 s; trzy takie komputery mają „Wyłączony” po jednej rundzie | wyjątek dowolnego typu daje „Wyłączony” |
| E03-REQ-02 | Stan ekranu | `Data[0]` 0, 1, 2; notyfikacja po rejestracji | `false`, `true`, `true`; echo podaje stan i nie jest wybudzeniem | obcy GUID albo zły payload: brak Eventu; bez notyfikacji ekran jest włączony |
| E03-REQ-02 | Start Shella | `connectBridge` | `ready`, potem jeden `viewChanged` | ten sam widok drugi raz: brak komunikatu |
| E03-REQ-03, INV-4 | Nieczytelny magazyn | kafelek całej aplikacji ukryty, są zapamiętane komputery | komputery zostają; kafelek jest widoczny i startuje z OK; `warn moonlightStoreUnreadable {reason}` | gdy magazyn znów jest czytelny, a aplikacja działa, kafelek znika dopiero po jej końcu |
| E03-REQ-03 | Nieczytelny i bez pamięci | zero komputerów | pod kafelkami Game stoi „Nie widzę listy komputerów. Wybierz grę w Moonlight.” | — |
| E03-REQ-04 | Start z pamięcią | poprawny `data\moonlight-catalog.json` | kafelki już w pierwszym snapshocie (`rev` 0), stan `checking` | uszkodzony plik albo inny `schemaVersion`: brak pamięci i `warn moonlightCatalogIgnored {reason}`; nieudany zapis: `warn`, stary plik zostaje cały |
| E03-REQ-12 | `currentgame` po HTTP | 7; 0 po dawnym 7; 0 bez dawnej wartości; brak albo tekst | `game(7)`; `none`; `unknown`; `unknown` | znak „dał wartość różną od 0” przeżywa restart w pliku pamięci |
| E03-REQ-12 | Kafelek w grze | `game(7)` ze znanym tytułem; bez tytułu | chip „W grze” i „Działa: <gra>”; chip „W grze” i linia „Włączony” | — |
| INV-5 | Dom po aktualizacji | config z `tests/fixtures/config-v0.3.0`, brak czytnika | snapshot ekranu głównego jak przed biletem; po 60 s na Game zero zapytań i zero timerów rundy | — |

</intent-contract>

## Code Map

**Core, stan i kroki** (`src/MediaStation.Core/`)
- `Orchestrator/Orchestrator.cs` -- `Handle` (switch komunikatów i koniec kroku z `PlanAvailabilityCheck`), `Snapshot()`, konstruktor z parametrami opcjonalnymi, `AppState`. Komputer nie jest `AppState`.
- `Orchestrator/Orchestrator.Availability.cs` -- wzór do powtórzenia: flaga w konstruktorze, `cmdId` 0, stałe ujemne `TimerId`, plan liczony na końcu każdego kroku. Zajęte `TimerId`: -1, -2, -3; ten bilet bierze -4.
- `Orchestrator/Orchestrator.Timers.cs` -- `OnTimerElapsed` oddaje `None` dla stałych `TimerId`; dopisz -4.
- `Orchestrator/Orchestrator.Settings.cs` -- `OnSetTileHidden`, `OnSetTileOrder`, `Ordered`, `TabIds`, `SettingsState`, `KindOf`, `IsHiddenOrHiding`, `LastTileWrite`: dziś znają tylko `_apps`.
- `Orchestrator/Orchestrator.Preferences.cs` -- `OnPreferencesChanged`: `tilesChanged` i `_notProbed` liczą się po `_apps`. `RefreshRegistry` zostawia obce wpisy.
- `Orchestrator/Orchestrator.Failures.cs` -- `OnProcessExited`; potwierdzony stop kończy się w `OnStopped`. Oba są końcem klienta Moonlight.
- `Orchestrator/Orchestrator.Launch.cs:27` -- `LaunchApp` odrzuca ukryty kafelek; wyjątek dla kafelka odsłoniętego przez nieczytelny magazyn.
- `Config/AppRegistry.cs`, `Config/BuiltInConfig.cs` (`moonlight-app`), `Config/TileOrder.cs`, `Config/ShellSnapshotFactory.cs`, `Config/ConfigValidation.cs` (`LoadedConfig`; walidator pozwala na najwyżej jeden wpis w trybie aplikacji).
- `Config/Preferences.cs`, `Config/PreferencesReader.cs` -- `TilePreference.Hidden` to `bool`, więc wpis z samą nazwą znaczy dziś „widoczny”.
- `Contracts/` -- `Messages.cs`, `MessageTypes.cs` (rejestr nazw), `ShellSnapshot.cs`, `ShellSettings.cs` (`SettingsTileKind`), `ProgramMessages.cs` (wzór `[JsonIgnore]` i `ToString()` bez danych). `Ports/Ports.cs`: wzór `IAvailabilityPort`.

**App** (`src/MediaStation.App/`)
- `Hosts/AvailabilityPort.cs`, `Hosts/Programs/ProgramListPort.cs` -- wzór portu: własny wątek, jedna odpowiedź, `StopBudget`, log bez tekstu wyjątku.
- `Supervise/AtomicFile.cs` -- użyj do zapisu pamięci; folder musi istnieć. `DataPaths.cs` -- nowa ścieżka.
- `Platform/System/PowerSignalRouter.cs`, `PowerSignalReporter.cs`, `DisplayStateNotification.cs` -- `DataOffset` 20, echo w oknie rejestracji i do 5 s po nim. Reguła wybudzenia się nie zmienia.
- `Orchestrator/CommandRouter.cs`, `Orchestrator/OrchestratorLoop.cs`, `Shell/ShellMessageGate.cs`, `Hosts/HostSelection.cs` (`CreateOrchestrator`), `CompositionRoot.cs` (`StartRun`), `TeardownSequence.cs`, `Config/ConfigLoader.cs` (`WithPreferences`).

**Shell** (`web/shell/src/`)
- `bridge.ts` -- strażniki `Record<Union, true>`, `IntentPayloads`, `ready` na końcu `connectBridge`.
- `App.tsx`, `focus.ts` (`applyAction`, `ok`), `Placeholder.tsx`, `Tile.tsx`, `tileView.ts`, `tokens.css`, `settingsNav.ts` (`pageRows`), `SettingsScreen.tsx` (`KIND_ICONS`; wiersz „Nazwa” jest dziś bezwarunkowy).

**Testy, wzory**
- `tests/MediaStation.Core.Tests/`: `OrchestratorAvailabilityTests.cs`, `OrchestratorTestSupport.cs` (`RemoveNullUnavailableReasons` pokazuje, jak porównać stary snapshot), `TilePreferencesTests.cs`, `PowerSignalRouterTests.cs`, `LoopbackCdpServer.cs`, `RecordingLog.cs`. Projekt testów linkuje pliki App w `.csproj`: dopisz nowe.
- `web/page/edge/shell-tile-states.edge.test.ts` -- trzy skale, dwa języki, zrzuty.

**Źródła fixture'ów** (odczyt 2026-12-26 na ALDER, `src/nvhttp.cpp`, funkcja `serverinfo`)
- Sunshine: `LizardByte/Sunshine@76054f62452bf0a3b9f8c5ac1313248443637ad8`. HTTP daje prawdziwe `currentgame`, a `state` to `SUNSHINE_SERVER_BUSY` albo `SUNSHINE_SERVER_FREE`.
- Vibepollo: `Nonary/Vibepollo@227cd5ef792e80fdbaf23a281bd705a392ad67be`. HTTP zawsze daje `currentgame` 0, puste `currentgameuuid` i `SUNSHINE_SERVER_FREE`.
- W obu `PairStatus` po HTTP to zawsze 0. Znak pary bierz więc z magazynu, nigdy z HTTP. `uniqueid` w odpowiedzi to uuid komputera.

## Tasks & Acceptance

**Execution:**
- [ ] `tests/fixtures/home-before-3.2/snapshot.json`, `tests/MediaStation.Core.Tests/MoonlightHomeRegressionTests.cs` -- zanim zmienisz kod, zapisz snapshot po `OrchestratorStarted` z `config-v0.3.0` i fabryki `HostSelection.CreateOrchestrator`; test porównuje go z obecnym -- dowód INV-5 musi powstać ze starego kodu.
- [ ] `src/MediaStation.Core/Moonlight/MoonlightComputer.cs`, `RunningGame.cs`, `ServerInfoReply.cs` -- czyste typy (`hostId`, nazwa, para, gry `{id, tytuł}`), wartości `game`/`none`/`unknown`, reguła zera po HTTP i rozbiór XML bez DTD, do 64 KB -- reguły testowalne bez sieci.
- [ ] `src/MediaStation.Core/Contracts/MoonlightMessages.cs`, `Messages.cs`, `MessageTypes.cs`, `Ports/Ports.cs` -- `ReadMoonlightStore`, `AskMoonlightComputers{hostIds}`, `MoonlightStoreRead` (`ok`, `unreadable` z kodem, `noReader`), `MoonlightComputerRead`, `DisplayStateChanged{on}`, `ViewChanged{view, tab?}` i port z dwiema operacjami odczytu -- kontrakt całej drogi; nazwy i tytuły poza `ToString()`.
- [ ] `src/MediaStation.Core/Contracts/ShellSnapshot.cs`, `ShellSettings.cs` -- `AppSnapshot.computer` (`null` albo `{ state: checking|on|off|unpaired, game: null|{ title: string|null } }`), `ShellSnapshot.computersUnreadable`, rodzaj `computer` -- snapshot jest jedynym źródłem kafelków (AD-26).
- [ ] `src/MediaStation.Core/Config/AppRegistry.cs`, `ConfigValidation.cs`, `Preferences.cs`, `PreferencesReader.cs`, `ShellSnapshotFactory.cs`, `src/MediaStation.App/Config/ConfigLoader.cs` -- dodaj wewnętrzny `moonlight-app`, gdy `apps.json` istnieje i nie ma wpisu w trybie aplikacji; jest domyślnie ukryty; `TilePreference.Hidden` ma wartość „brak wyboru”; `LoadedConfig` niesie zapamiętane komputery -- jeden wpis całej aplikacji bez zmiany ekranu.
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.Moonlight.cs` (nowy) i pliki Orchestratora z Code Map -- lista komputerów, warunek, runda, odczyt magazynu, odsłonięcie kafelka aplikacji, wspólna kolejność i ukrywanie dla aplikacji i komputerów -- cała decyzja jest w Core; flaga `moonlightCatalog` domyślnie `false`, żeby stare testy miały te same komendy.
- [ ] `src/MediaStation.App/Hosts/Catalog/MoonlightCatalog.cs`, `IMoonlightStoreReader.cs`, `MoonlightCatalogFile.cs` (nowe), `DataPaths.cs` -- adapter: czytnik albo jego brak, HTTP z terminami, plik pamięci -- jedyne miejsce, które zna adresy.
- [ ] `src/MediaStation.App/Platform/System/PowerSignalRouter.cs`, `PowerSignalReporter.cs` -- zgłoś `DisplayStateChanged` dla każdej poprawnej notyfikacji, także echa, przed regułą wybudzenia -- Core wie, że ekran zgasł.
- [ ] `src/MediaStation.App/Orchestrator/CommandRouter.cs`, `OrchestratorLoop.cs`, `Shell/ShellMessageGate.cs`, `Hosts/HostSelection.cs`, `CompositionRoot.cs`, `TeardownSequence.cs` -- okablowanie bez czytnika, wczytanie pamięci przed pierwszym snapshotem, wpisy logu, `viewChanged` na liście mostu -- droga działa w produkcji.
- [ ] `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- stany, chipy, linie, zdanie o nieczytelnej liście i `settings.kind.computer` („Komputer” / „Computer”) według EXPERIENCE -- E03-REQ-23.
- [ ] `web/shell/src/bridge.ts`, `focus.ts`, `App.tsx` -- strażniki nowych pól, czysta funkcja widoku z `FocusState`, `viewChanged` po `ready` i po każdej zmianie, brak Intentu na kafelku komputera -- Core zna widok.
- [ ] `web/shell/src/Tile.tsx`, `tileView.ts`, `Placeholder.tsx`, `tokens.css`, `settingsNav.ts`, `SettingsScreen.tsx` -- `host-tile`, `host-tile-off`, trzy chipy, zdanie pod kafelkami, strona komputera bez „Nazwa” -- wygląd z DESIGN.
- [ ] `tests/fixtures/moonlight/` (`sunshine/`, `vibepollo/`, `README.md` z commitami) i `tests/MediaStation.Core.Tests/`: `FakeMoonlightHost.cs`, `OrchestratorMoonlightTests.cs`, `MoonlightCatalogTests.cs`, `ServerInfoReplyTests.cs`, `MoonlightPrivacyTests.cs`; rozszerz `PowerSignalRouterTests.cs`, `PowerSignalReporterTests.cs`, `CommandRouterTests.cs`, `ShellMessageGateTests.cs`, `TeardownSequenceTests.cs`, `HostSelectionTests.cs`, testy kontraktów i preferencji -- pokryj każdy wiersz macierzy; testy katalogu jako `[Theory]` na obu zestawach.
- [ ] `web/shell/src/App.test.tsx` (nowy), `bridge.test.ts`, `focus.test.ts`, `tileView.test.ts`, `Tile.test.tsx`, `Placeholder.test.tsx`, `settingsNav.test.ts`, `SettingsScreen.test.tsx`, `web/page/edge/shell-computers.edge.test.ts` (nowy) -- wiersze Shella z macierzy i zrzuty w `artifacts/l3-computers/`.
- [ ] `architecture-mediastation.md` (AD-24, AD-25, AD-26, AD-29) -- tylko dopisek `[zbudowane, ticket 3.2, <data> (auto)]` przy zbudowanych punktach -- stan dokumentu zgodny z kodem.
- [ ] `tickets/story-mediastation-czyta-prawdziwe-komputery-z-magazynu-moonlight.md`, tylko komendą `tickets.py note` dla wpisu 3.10 -- notatka: gdzie podłączyć `IMoonlightStoreReader` i jakie kody powodu już są -- następny bilet nie szuka miejsca.

**Acceptance Criteria:**
- E03-REQ-01: WHEN katalog poda komputer, snapshot shall mieć na zakładce Game kafelek `host-<uuid>` z jego nazwą; nowy komputer stoi na końcu zakładki, a kolejność przy pierwszym uruchomieniu daje decyzja planu 5.
- E03-REQ-01: WHEN użytkownik ukryje albo przestawi komputer w sekcji Kafelki, ekran główny shall zmienić się od razu, bez restartu (INV-1).
- E03-REQ-02: WHILE zakładka Game jest widoczna, żadna aplikacja nie jest w `Foreground` i ekran jest włączony, MediaStation shall mieć stan każdego komputera nie starszy niż 30 s.
- E03-REQ-02: WHILE żaden widok nie pokazuje komputerów, fałszywy host na loopbacku shall nie dostać żadnego połączenia.
- E03-REQ-02: WHEN Shell wystartuje, host shall dostać `ready`, a po nim dokładnie jeden `viewChanged`.
- E03-REQ-03: IF czytnik zgłosi nieczytelny magazyn, THEN użytkownik shall móc uruchomić Moonlight z zakładki Game także wtedy, gdy ukrył ten kafelek (INV-4).
- E03-REQ-03: Rejestr shall mieć dokładnie jeden wpis całej aplikacji Moonlight dla każdego z trzech configów: bez `apps.json`, z wpisem w trybie aplikacji i bez takiego wpisu.
- E03-REQ-04: IF proces padnie w trakcie zapisu pamięci, THEN `data\moonlight-catalog.json` shall mieć stary albo nowy cały odczyt.
- E03-REQ-05: Pełny przebieg testowy z nazwą, adresem, tytułem gry i błędem połączenia shall nie zostawić żadnej z tych wartości w logu.
- E03-REQ-06: `IMoonlightCatalog` shall mieć tylko operacje odczytu; test sprawdza listę jego metod.
- E03-REQ-12: WHEN Sunshine poda po HTTP działającą grę, kafelek shall pokazać chip „W grze”; dla odpowiedzi Vibepollo z zerem stan gry shall być `unknown`, a kafelek shall pokazać „Włączony”.
- E03-REQ-21: Każdy test, który czyta odpowiedź komputera, shall biec na fixture'ach Sunshine i Vibepollo z podanych commitów.
- E03-REQ-23: Kafelki w pięciu stanach shall mieć teksty `pl` i `en` i być ostre przy skali 1, 1,5 i 3.
- INV-5: Dom z dzisiejszym `apps.json` i bez czytnika shall mieć snapshot ekranu głównego taki sam jak przed biletem, poza nowymi polami o wartości `null` i `false`.

## Implementation Notes

**Etap dev** (2026-12-26, maszyna ALDER: `COMPUTERNAME` = `ALDER`, płyta i model `B760 Pro RS/D4`).

**Decyzje:**
- Reguła kolejności i ukrywania aplikacji i komputerów jest w jednym miejscu, `Config/TileLayout.cs`. Używają jej Orchestrator i `ShellSnapshotFactory` (pierwszy snapshot, `rev` 0).
- `TilePreference.Hidden` ma trzy wartości. `null` oznacza brak wyboru, a `IsHidden(appId, byDefault)` daje wtedy wartość domyślną wpisu.
- Testy kontraktów starych domów usuwają z JSON tylko puste nowe pola (`OrchestratorTestSupport.RemoveEmptyComputerMembers`). Niepuste pole dalej daje czerwony test.
- Testy Edge, które liczą Intenty Shella, pomijają `viewChanged`. Ten komunikat sprawdzają `shell-computers.edge.test.ts` i `App.test.tsx`.

**Pliki poza Code Map:** `Config/TileLayout.cs` (nowy), `web/shell/src/useImage.test.tsx`, `ConfigErrorScreen.test.tsx`, `web/page/edge/shell-steps.ts`, `shell-long-title.edge.test.ts`, `shell-tile-states.edge.test.ts` (nowe pola w sztucznych snapshotach).

**Niespodzianki:**
- Klient strumienia, który wychodzi sam z `Foreground`, daje stan `Failed`. Testy Orchestratora zamykają go więc przed `ProcessExited`.
- Store ticketów to Nimbalyst, więc `tickets.py note` odmawia zapisu („add the note through the store”). Brief zakazuje `tracker_*`. Notatkę dla 3.10 przekazuje handoff (`Open`).
- ALDER zrestartował się o 13:48. Przerwane komendy zostały uruchomione ponownie.

## Plan Change Log

## Review Triage Log

### 2026-12-26 — Review pass
- verdicts: 44 findings — high 0, medium 17, low 17, false 10, maybe-false 0
- findings:
  - `[medium]` `[patch]` Blind 1: nowy test `HostSelectionTests` nie może przejść — czekał na `ReadMoonlightStore(0)`, a `ReadStore` numeruje od 1; test sprawdza teraz typ komendy.
  - `[low]` `[patch]` Blind 2: nieudany zapis pamięci nie jest ponawiany — potwierdzone w `Remember`; adapter pamięta nieudany zapis i pisze przy następnym odczycie magazynu.
  - `[medium]` `[patch]` Blind 3: `Save` przyjmuje dane, które `Load` odrzuca — pusty adres albo port 0 z czytnika usuwałby całą pamięć po restarcie; `Remember` odrzuca złe adresy i komputery bez uuid.
  - `[low]` `[patch]` Blind 4: zły port jednego adresu kończy wszystkie pytania komputera — taki adres może dojść tylko z czytnika; `Remember` go teraz odrzuca, a `Load` odrzucał go wcześniej.
  - `[low]` `[patch]` Blind 5: tytuły gier bez czyszczenia i niezgodny dopisek architektury — niewidoczne znaki nie zmieniają obrazu, a czyszczenie to E03-REQ-07 (bilet 3.3); dopisek „bez gier i okładek” był błędny i jest poprawiony; punkt „Stan…” słusznie ma dwa znaczniki (reszta to 3.4 i 3.8).
  - `[medium]` `[patch]` Blind 6: brak testu miejsca komputerów przy wbudowanym rejestrze — dodany test Orchestratora i pierwszego snapshotu oraz asercje `AppsBuiltIn` w `ConfigLoaderDefaultsTests`.
  - `[medium]` `[patch]` Blind 7: inne nowe zachowania bez testu (kolizja id, pokazanie wpisu wewnętrznego, wpisy logu z pętli; odczyt z `cmdId` 1000 w teście prywatności jest pomijany) — dodane testy rejestru, ustawień i `OrchestratorLoopTests` (klucze danych wpisów).
  - `[low]` `[reject]` Blind 8: odsłonięty kafelek zostaje, gdy aplikacja ma `Failed` bez procesu — tylko przy awarii Moonlight i naraz znów czytelnym magazynie; kafelek pokazuje wtedy błąd i pozwala go zamknąć; poprawka to nowy warunek.
  - `[low]` `[reject]` Blind 9: ukrycie odsłoniętego kafelka wygląda na błąd — E03-REQ-03 wymaga, żeby kafelek był widoczny; wyjaśnienie w Ustawieniach wymaga nowego tekstu UX.
  - `[low]` `[patch]` Blind 10: pierwszy snapshot i Orchestrator mają różne reguły dla komputera o id wpisu rejestru — `ShellSnapshotFactory` pomija teraz taki komputer tak jak Orchestrator.
  - `[false]` `[reject]` Blind 11: kontrakt `viewChanged` jest luźny — Shell wysyła `home` zawsze z zakładką, a `home` bez zakładki daje tylko brak rund; AD-26 ma `{ view, tab? }`.
  - `[false]` `[reject]` Blind 12: stałe `+ 140px` w `.tiles-note` — nazwa i linia stanu to po jednym wierszu z wielokropkiem; zrzuty `pl` i `en` w skalach 1, 1,5 i 3 nie mają nakładania.
  - `[medium]` `[patch]` Edge 1: rundy idą, gdy wszystkie kafelki komputerów są ukryte — AD-29 „bez widocznych komputerów nie ma ruchu w sieci”; warunek wymaga teraz widocznego komputera; dodany test.
  - `[low]` `[reject]` Edge 2: kafelek po `Failed` bez procesu — jak Blind 8.
  - `[low]` `[patch]` Edge 3: nieudany zapis pamięci — jak Blind 2.
  - `[low]` `[patch]` Edge 4: dwa wpisy z tym samym uuid w pliku pamięci dają dwa kafelki z jednym id — `Load` odrzuca taki plik (`badJson`); dodany przypadek testu.
  - `[low]` `[patch]` Edge 5: zdublowany `appId` w pierwszym snapshocie — jak Blind 10.
  - `[medium]` `[patch]` Edge 6: test czeka na `CmdId` 0 — jak Blind 1.
  - `[medium]` `[patch]` Edge 7: ukryte komputery dalej pytane — jak Edge 1.
  - `[low]` `[reject]` Edge 8: przy wpisie aplikacji w kategorii innej niż `game` zakładka Game nie ma kafelka — wymaga ręcznej zmiany kategorii w `apps.json`; kafelek jest dostępny na swojej zakładce; poprawka przenosi kafelki między zakładkami.
  - `[medium]` `[patch]` Gap 1: domyślne miejsce komputerów bez testu — dodany test całej listy zakładki Game (Orchestrator i fabryka).
  - `[medium]` `[patch]` Gap 2: kolejność przy wbudowanym rejestrze bez testu — jak Blind 6.
  - `[medium]` `[patch]` Gap 3: pamięć w pierwszym snapshocie przez `CompositionRoot` bez testu — dodany test kolejności źródła w `CompositionRootStartupOrderTests`.
  - `[medium]` `[patch]` Gap 4: wpisy `moonlightStoreUnreadable` i `computerStateChanged` bez testu — dodany test w `OrchestratorLoopTests`.
  - `[medium]` `[patch]` Gap 5: nieczytelna lista przy widocznym kafelku Moonlight bez testu — dodany test, z powrotem do czytelnej.
  - `[medium]` `[patch]` Gap 6: pokazanie ukrytego wpisu wewnętrznego bez testu — dodany test.
  - `[low]` `[patch]` Gap 7: odczyt magazynu a znak `SawRunningGame` bez testu — dodany test.
  - `[medium]` `[patch]` Gap 8: lista programów przy komputerach bez testu — dodany test.
  - `[medium]` `[patch]` Gap 9: „dokładnie jeden wpis” bez testu wprost — dodany test `AppRegistry.WithMoonlightApp` z kolizją id.
  - `[low]` `[patch]` Gap 10: termin 2 s sprawdzany tylko do 5 s — dodana asercja `AskTimeout`.
  - `[low]` `[patch]` Gap 11: `EverListed` po opróżnieniu listy bez testu — dodany test.
  - `[low]` `[reject]` Intent 1: brak testu od czytnika do Shella — to wymaga uruchomienia aplikacji; adapter z Orchestratorem i snapshot z Shellem mają osobne testy.
  - `[medium]` `[patch]` Intent 2: brak testu zachowania dla E03-REQ-04 przez `CompositionRoot` — jak Gap 3.
  - `[medium]` `[patch]` Intent 3: wpisy logu pętli bez testu — jak Gap 4.
  - `[false]` `[reject]` Intent 4: dowód na loopbacku jest podzielony — adapter daje brak odpowiedzi trzech komputerów w jednej rundzie, Orchestrator daje z niego „Wyłączony”, a bez `AskMoonlightComputers` nie ma połączenia.
  - `[false]` `[reject]` Intent 5: ostrość bez asercji — plan sprawdza ją na zrzutach; zrzuty w skalach 1, 1,5 i 3 są ostre.
  - `[false]` `[reject]` Intent 6: nowy ukryty wiersz w Ustawieniach — wymagają go E03-REQ-03 i AD-25 (decyzja planu 7).
  - `[low]` `[reject]` Intent 7: nowy kafelek WWW w Game bez zapisanej kolejności staje przed komputerami — rzadkie (WWW w Game) i poprawka wymaga zapisu kolejności przy dodaniu; ten sam problem ma bilet 3.9 (przypięte gry), więc idzie do `Open`.
  - `[false]` `[reject]` Intent 8: termin 5 s spełniony tylko przez HTTP — HTTPS to bilet 3.3.
  - `[false]` `[reject]` Intent 9: brak „Odśwież listę” i „Sprawdź ponownie” — to bilety 3.4 i 3.8.
  - `[false]` `[reject]` Intent 10: „katalog zapisuje wynik” — stan trzyma Orchestrator (późna odpowiedź go zmienia), a plik pamięci ma odczyt magazynu i znak `SawRunningGame`.
  - `[false]` `[reject]` Intent 11: `viewChanged` po pierwszym snapshocie, a nie przy samym `ready` — „raz po `ready`” jest spełnione.
  - `[false]` `[reject]` Intent 12: OK na komputerze nic nie robi — ekran komputera to bilet 3.4; tak mówi macierz planu.
  - `[low]` `[patch]` Intent 13: dopisek „bez gier i okładek” — jak Blind 5.

## Design Notes

**Decyzje planu** (2026-12-26 (auto)):
1. **Komputer to osobny stan, nie `AppState`.** Kolejność, ukrycie i lista ustawień biorą wspólny widok „kafelek” z aplikacji i komputerów. W snapshocie komputer ma `type: moonlight`, `state: notRunning`, `icon: null` i wypełnione `computer`; każda inna aplikacja ma `computer: null`.
2. **„Wyłączony” wygrywa z „Niesparowany”.** Komputer bez pary, który nie odpowiada, jest „Wyłączony”, bo parowanie wymaga włączonego komputera.
3. **Inny `uniqueid` pod tym adresem to brak odpowiedzi.** Router mógł dać adres innemu komputerowi.
4. **Tytuł gry** pochodzi z listy gier komputera w magazynie albo w pamięci. HTTP daje samo id. Bez tytułu kafelek ma chip „W grze” i linię „Włączony”.
5. **Pierwsze uruchomienie:** przy wbudowanym rejestrze komputery z pierwszego odczytu, który podał choć jeden komputer, stoją przed kafelkiem całej aplikacji (EXPERIENCE, „Zakładka Game”). Pamięć zapisuje ten znak przy komputerze. Każdy inny nowy komputer stoi na końcu. Kolejność użytkownika zawsze wygrywa.
6. **Brak czytnika** (`noReader`) to nie „nieczytelny”: bez wpisu `warn`, bez odsłaniania kafelka, bez zapisu pliku. Bez komputerów nie ma rundy ani timera.
7. **`moonlight-app` w ustawieniach:** dom bez wpisu w trybie aplikacji zobaczy w sekcji Kafelki nowy ukryty wiersz „Moonlight”. Tak mówią AD-25 i E03-REQ-03; ekran główny się nie zmienia. Gdy wpis strumieniowy z `apps.json` ma już id `moonlight-app`, wpis wewnętrzny dostaje pierwszy wolny numer: `moonlight-app-2`.
8. **Widok:** `view` ma dziś dwie wartości: `home` (z `tab`) i `settings`. Core pyta komputery tylko przy `home` i `tab: game`. Menu aplikacji, dialog i klawiatura ekranowa nie zmieniają widoku.
9. **`DisplayStateChanged` zostaje w tym bilecie.** Zmiana jest mała: dwa pliki adaptera i jeden warunek.
10. **Log:** pętla zapisuje `moonlightStoreUnreadable {reason}` z Eventu i `computerStateChanged {appId, from, to}` tylko wtedy, gdy ustalony stan się zmienił. `checking` nie daje wpisu, więc runda co 20 s nie zapełnia logu.
11. **HTTP:** bez proxy, bez przekierowań, bez ciasteczek i bez parametrów w adresie. Kilka adresów jednego komputera adapter pyta równolegle w jednym terminie 2 s; pierwsza poprawna odpowiedź wygrywa.
12. **Zapis pamięci:** adapter pisze plik po dobrym odczycie, który coś zmienił, i gdy komputer pierwszy raz poda po HTTP wartość różną od 0. Plik ma `schemaVersion`, a dla każdego komputera uuid, nazwę, adresy z portem, znak pary, gry i oba znaki z decyzji 5 i E03-REQ-12. Nie ma w nim klucza ani certyfikatu.

**Oś czasu rundy:**

```text
t=0   Game widoczna            → runda, checking, timer 20
t=20  TimerElapsed(-4)         → runda, ostatni stan, timer 40
t=25  aplikacja w Foreground   → CancelTimer w tym samym kroku
t=30  Home, Game               → timer 40, ostatni stan (od startu rundy minęło 10 s)
t=41  ustawienia, powrót t=70  → od rundy t=40 minęło 30 s: runda od razu, checking
```

**Ryzyka:**
- INV-5: wpis `moonlight-app` i nowa wartość „brak wyboru” ruszają reguły widoczności wszystkich kafelków. Chronią przed tym snapshot sprzed biletu i dzisiejsze testy preferencji.
- Zgubiona odpowiedź portu zostawiłaby komputer „w toku” na zawsze. Port odpowiada w `finally`, a test wymusza wyjątek.
- Konflikt z biletem 3.5: oba mogą zmienić `CompositionRoot.cs` i `Orchestrator.Failures.cs`. Ten bilet nie rusza `Hosts/Moonlight/` ani `ProcessAppHost.cs`.
- Prawdziwy komputer i prawdziwy magazyn sprawdzą dopiero bilet 3.10 i akceptacja epiki.

## Verification

Maszyna planu: ALDER (`$env:COMPUTERNAME` = `ALDER`, płyta i model `B760 Pro RS/D4`). Dev zapisuje maszynę jeszcze raz. Etap planu nie uruchomił testów ani builda.

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: 0 błędów i żadnego nowego ostrzeżenia z plików tego biletu.
- `dotnet test --filter "Category!=Desktop"` -- expected: wszystkie testy przechodzą; pełne wyjście w `%TEMP%\mediastation-briefs\3.2-dev-test-<k>.log`; nazwa każdego czerwonego testu w planie.
- `npm run contracts`, `npm run build:shell`, `npm run typecheck`, `npm test`, `npm run test:edge` w `web/`, w tej kolejności -- expected: kod wyjścia 0; zrzuty w `artifacts/l3-computers/`.
- `git diff --stat 5dafeba86acd77acb67f160f6fe3d1cc958dffe8 -- src/MediaStation.App/Hosts/Moonlight src/MediaStation.App/Hosts/ProcessAppHost.cs web/page/drivers web/page/runtime` -- expected: pusty wynik.
- `tools/run-gates.ps1 -Ref 3.2` w tle, z limitem co najmniej 60 min -- expected: ostatnia linia `GATE PASS`.

**Manual checks (if no CLI):**
- Obejrzyj zrzuty z `artifacts/l3-computers/` (`pl` i `en`, skale 1, 1,5 i 3) i porównaj je z makietą, ekrany 1 i 2: tekst jest ostry, długa nazwa kończy się wielokropkiem, wyłączony komputer ma ciemniejsze tło, a na ekranie jest jeden fokus.
- Przejrzyj `tests/fixtures/moonlight/`: nie ma tam prawdziwej nazwy, adresu, uuid ani klucza.

Live (not-applicable: live checks off):
- Na UM760 uruchom MediaStation po aktualizacji i otwórz zakładkę Game: kafelki, ich kolejność i nazwy są takie jak przed aktualizacją. `not-applicable`, powód `live checks off`; dowodem jest `MoonlightHomeRegressionTests`.
- Na UM760 wygaś ekran na 60 s przy widocznej zakładce Game i włącz go: log nie ma wybudzenia z samego wygaszenia. `not-applicable`, powód `live checks off`; dowodem są `PowerSignalRouterTests` i testy Orchestratora.
- Prawdziwe komputery na zakładce Game: `not-applicable`, powód `live checks off`; to możliwe dopiero po bilecie 3.10.

## Auto Run Result

Status: ready-for-dev

**Etap planu**, `2026-12-26`, maszyna ALDER (`B760 Pro RS/D4`), baza `5dafeba86acd77acb67f160f6fe3d1cc958dffe8`.

- Powstał tylko ten plan. Kod, testy i dokumenty się nie zmieniły. Etap nie uruchomił builda, testów ani bramki.
- Plan obejmuje cały bilet. `DisplayStateChanged` i koniec odczytu przy wygaszeniu zostają w 3.2.
- Plan nie zmienia `Hosts/Moonlight/` ani `ProcessAppHost.cs` z biletu 3.5.
