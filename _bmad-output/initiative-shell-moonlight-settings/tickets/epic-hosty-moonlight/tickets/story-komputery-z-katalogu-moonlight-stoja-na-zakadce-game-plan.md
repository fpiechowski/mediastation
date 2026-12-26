---
title: 'Komputery z katalogu Moonlight stoją na zakładce Game'
type: feature
ticket: '2'
created: '2026-12-26'
status: built
baseline_revision: '1d7a6e6fb4e22cebcf70f0890b6868a6510596fc'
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
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-moonlight-game.html
warnings: []
deferred:
  - summary: >-
      DW-NEW-3.2-1: pominięty plik pamięci komputerów ginie przy następnym odczycie magazynu.
    evidence: |-
      `Load` daje pustą pamięć także dla zablokowanego pliku i nowszego `schemaVersion`, a następny dobry odczyt nadpisuje plik.
    location: >-
      src/MediaStation.App/Hosts/Catalog/MoonlightCatalogFile.cs (Load), MoonlightCatalog.cs (Remember)
    severity: low
  - summary: >-
      DW-NEW-3.2-2: czytnik magazynu, który zawiśnie, blokuje każdy następny odczyt.
    evidence: |-
      Core czeka na `MoonlightStoreRead` bez terminu.
    location: >-
      src/MediaStation.Core/Orchestrator/Orchestrator.Moonlight.cs (ReadStore), src/MediaStation.App/Hosts/Catalog/MoonlightCatalog.cs (Read)
    severity: low
  - summary: >-
      DW-NEW-3.2-3: nowy kafelek WWW na zakładce Game staje przed komputerami.
    evidence: |-
      Bez zapisanej kolejności zakładki komputery stoją po wszystkich wpisach rejestru.
    location: >-
      src/MediaStation.Core/Config/TileLayout.cs (Arrange), Orchestrator.Settings.cs (OnAddWebsite)
    severity: low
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
- [x] `tests/fixtures/home-before-3.2/snapshot.json`, `tests/MediaStation.Core.Tests/MoonlightHomeRegressionTests.cs` -- zanim zmienisz kod, zapisz snapshot po `OrchestratorStarted` z `config-v0.3.0` i fabryki `HostSelection.CreateOrchestrator`; test porównuje go z obecnym -- dowód INV-5 musi powstać ze starego kodu.
- [x] `src/MediaStation.Core/Moonlight/MoonlightComputer.cs`, `RunningGame.cs`, `ServerInfoReply.cs` -- czyste typy (`hostId`, nazwa, para, gry `{id, tytuł}`), wartości `game`/`none`/`unknown`, reguła zera po HTTP i rozbiór XML bez DTD, do 64 KB -- reguły testowalne bez sieci.
- [x] `src/MediaStation.Core/Contracts/MoonlightMessages.cs`, `Messages.cs`, `MessageTypes.cs`, `Ports/Ports.cs` -- `ReadMoonlightStore`, `AskMoonlightComputers{hostIds}`, `MoonlightStoreRead` (`ok`, `unreadable` z kodem, `noReader`), `MoonlightComputerRead`, `DisplayStateChanged{on}`, `ViewChanged{view, tab?}` i port z dwiema operacjami odczytu -- kontrakt całej drogi; nazwy i tytuły poza `ToString()`.
- [x] `src/MediaStation.Core/Contracts/ShellSnapshot.cs`, `ShellSettings.cs` -- `AppSnapshot.computer` (`null` albo `{ state: checking|on|off|unpaired, game: null|{ title: string|null } }`), `ShellSnapshot.computersUnreadable`, rodzaj `computer` -- snapshot jest jedynym źródłem kafelków (AD-26).
- [x] `src/MediaStation.Core/Config/AppRegistry.cs`, `ConfigValidation.cs`, `Preferences.cs`, `PreferencesReader.cs`, `ShellSnapshotFactory.cs`, `src/MediaStation.App/Config/ConfigLoader.cs` -- dodaj wewnętrzny `moonlight-app`, gdy `apps.json` istnieje i nie ma wpisu w trybie aplikacji; jest domyślnie ukryty; `TilePreference.Hidden` ma wartość „brak wyboru”; `LoadedConfig` niesie zapamiętane komputery -- jeden wpis całej aplikacji bez zmiany ekranu.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Moonlight.cs` (nowy) i pliki Orchestratora z Code Map -- lista komputerów, warunek, runda, odczyt magazynu, odsłonięcie kafelka aplikacji, wspólna kolejność i ukrywanie dla aplikacji i komputerów -- cała decyzja jest w Core; flaga `moonlightCatalog` domyślnie `false`, żeby stare testy miały te same komendy.
- [x] `src/MediaStation.App/Hosts/Catalog/MoonlightCatalog.cs`, `IMoonlightStoreReader.cs`, `MoonlightCatalogFile.cs` (nowe), `DataPaths.cs` -- adapter: czytnik albo jego brak, HTTP z terminami, plik pamięci -- jedyne miejsce, które zna adresy.
- [x] `src/MediaStation.App/Platform/System/PowerSignalRouter.cs`, `PowerSignalReporter.cs` -- zgłoś `DisplayStateChanged` dla każdej poprawnej notyfikacji, także echa, przed regułą wybudzenia -- Core wie, że ekran zgasł.
- [x] `src/MediaStation.App/Orchestrator/CommandRouter.cs`, `OrchestratorLoop.cs`, `Shell/ShellMessageGate.cs`, `Hosts/HostSelection.cs`, `CompositionRoot.cs`, `TeardownSequence.cs` -- okablowanie bez czytnika, wczytanie pamięci przed pierwszym snapshotem, wpisy logu, `viewChanged` na liście mostu -- droga działa w produkcji.
- [x] `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- stany, chipy, linie, zdanie o nieczytelnej liście i `settings.kind.computer` („Komputer” / „Computer”) według EXPERIENCE -- E03-REQ-23.
- [x] `web/shell/src/bridge.ts`, `focus.ts`, `App.tsx` -- strażniki nowych pól, czysta funkcja widoku z `FocusState`, `viewChanged` po `ready` i po każdej zmianie, brak Intentu na kafelku komputera -- Core zna widok.
- [x] `web/shell/src/Tile.tsx`, `tileView.ts`, `Placeholder.tsx`, `tokens.css`, `settingsNav.ts`, `SettingsScreen.tsx` -- `host-tile`, `host-tile-off`, trzy chipy, zdanie pod kafelkami, strona komputera bez „Nazwa” -- wygląd z DESIGN.
- [x] `tests/fixtures/moonlight/` (`sunshine/`, `vibepollo/`, `README.md` z commitami) i `tests/MediaStation.Core.Tests/`: `FakeMoonlightHost.cs`, `OrchestratorMoonlightTests.cs`, `MoonlightCatalogTests.cs`, `ServerInfoReplyTests.cs`, `MoonlightPrivacyTests.cs`; rozszerz `PowerSignalRouterTests.cs`, `PowerSignalReporterTests.cs`, `CommandRouterTests.cs`, `ShellMessageGateTests.cs`, `TeardownSequenceTests.cs`, `HostSelectionTests.cs`, testy kontraktów i preferencji -- pokryj każdy wiersz macierzy; testy katalogu jako `[Theory]` na obu zestawach.
- [x] `web/shell/src/App.test.tsx` (nowy), `bridge.test.ts`, `focus.test.ts`, `tileView.test.ts`, `Tile.test.tsx`, `Placeholder.test.tsx`, `settingsNav.test.ts`, `SettingsScreen.test.tsx`, `web/page/edge/shell-computers.edge.test.ts` (nowy) -- wiersze Shella z macierzy i zrzuty w `artifacts/l3-computers/`.
- [x] `architecture-mediastation.md` (AD-24, AD-25, AD-26, AD-29) -- tylko dopisek `[zbudowane, ticket 3.2, <data> (auto)]` przy zbudowanych punktach -- stan dokumentu zgodny z kodem.
- `tickets/story-mediastation-czyta-prawdziwe-komputery-z-magazynu-moonlight.md`, tylko komendą `tickets.py note` dla wpisu 3.10 -- notatka: gdzie podłączyć `IMoonlightStoreReader` i jakie kody powodu już są -- następny bilet nie szuka miejsca. **Nie wykonane w tym bilecie** (auto, Ticket Lead, 2026-12-26): store Nimbalyst odrzuca `tickets.py note`, a `tracker_*` jest zakazane; treść notatki (`Ryzyka i braki`) idzie do Epic Leada.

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

### Merge of master 2026-12-26

Maszyna: ALDER (`COMPUTERNAME` = `ALDER`, płyta i model `B760 Pro RS/D4`).

Commit scalenia: `3ec7ea93`. Rodzice: `791767b0` (gałąź) i `408e0b49` (`master`, z biletem 3.5).

**Konflikty** (lista w `%TEMP%\mediastation-briefs\3.2-dev-2-conflicts.txt`). W obu plikach zostały obie strony.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` (dwa bloki). Z gałęzi zostały dopiski `[zbudowane, ticket 3.2, …]` w punktach „Pamięć”, „Nieczytelny magazyn”, „Kafelek komputera”, „Stan, gdy widać komputery” i „Działająca gra”. Z `master` zostały zdanie o rundzie i sesji Moonlight w punkcie „Kiedy czytać” (AD-30) i nowa treść punktu „Odczyt przez HTTPS”.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (jeden blok). Wpisy DW-610–DW-616 z `master` są bez zmian. Po nich stoją wpisy gałęzi `DW-NEW-3.2-1`, `DW-NEW-3.2-2` i `DW-NEW-3.2-3`. Wobec `master` plik ma 27 linii dodanych i 0 usuniętych.

Przed commitem `git diff --name-only --diff-filter=U`, `git diff --check` i szukanie markerów w obu plikach nie dały żadnego wyniku.

**Review rozwiązania:** nie biegł, bo oba pliki z konfliktem są w `_bmad-output/`. `CompositionRoot.cs` i `CompositionRootStartupOrderTests.cs` zmieniły obie strony. Git scalił je bez konfliktu, a testy niżej są zielone.

**Weryfikacja** (commit `3ec7ea93`, `NO_COLOR=1`, pod mutexem bramki; logi w `%TEMP%\mediastation-briefs\`):

| Komenda | Kod wyjścia | Commit | Wynik |
| --- | --- | --- | --- |
| `dotnet build MediaStation.slnx` | 0 | `3ec7ea93` | 0 błędów, 19 ostrzeżeń (tyle samo co na etapie dev), `3.2-dev-2-test-1.log` |
| `dotnet test --filter "Category!=Desktop"` | 0 | `3ec7ea93` | 7698/7698, 0 pominiętych, `3.2-dev-2-test-2.log` |
| `npm run contracts` | 0 | `3ec7ea93` | `3.2-dev-2-test-3.log` |
| `npm run build:shell` | 0 | `3ec7ea93` | `3.2-dev-2-test-3.log` |
| `npm run typecheck` | 0 | `3ec7ea93` | `3.2-dev-2-test-3.log` |
| `npm test` | 0 | `3ec7ea93` | 2761/2761, `3.2-dev-2-test-4.log` |
| `npm run test:edge` | 0 | `3ec7ea93` | 173/173, `3.2-dev-2-test-5.log` |
| `git diff --stat 5dafeba8 -- src/MediaStation.App/Hosts/Moonlight src/MediaStation.App/Hosts/ProcessAppHost.cs web/page/drivers web/page/runtime` | 0 | `3ec7ea93` | trzy pliki; to zmiany biletu 3.5 z `master` |
| ta sama komenda wobec `408e0b49` | 0 | `3ec7ea93` | pusty; ten bilet nie zmienia tych ścieżek |

Czerwonych testów nie było. Pełnej bramki (`tools/run-gates.ps1`) ten etap nie uruchamiał, bo robi to Epic Lead. Punkty żywe: `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built

**Etap dev**, `2026-12-26`, maszyna ALDER (`COMPUTERNAME` = `ALDER`, `B760 Pro RS/D4`). Commity: `94942a03` (log review) i `7bb3c6e7` (kod, testy, architektura).

**Zmiana.** Zakładka Game pokazuje komputery z katalogu Moonlight ze stanem i działającą grą. Orchestrator ma jeden warunek odczytu i jeden timer rundy. Nieczytelny magazyn odsłania kafelek całej aplikacji. Produkcja nie ma czytnika magazynu (bilet 3.10), więc ekran domowników się nie zmienia.

**Pliki:**
- `src/MediaStation.App/Hosts/Catalog/` (nowe): adapter portu, interfejs czytnika magazynu i plik pamięci `data\moonlight-catalog.json`.
- `src/MediaStation.App/` (pozostałe): okablowanie bez czytnika, pamięć przed pierwszym snapshotem, wpisy logu, `viewChanged` na moście, `DisplayStateChanged`, teardown.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Moonlight.cs` (nowy) i pliki Orchestratora: lista komputerów, warunek, rundy, odczyt magazynu, wspólne kafelki aplikacji i komputerów.
- `src/MediaStation.Core/Moonlight/`, `Contracts/`, `Ports/`: typy, rozbiór `serverinfo`, kontrakt i port tylko do odczytu.
- `src/MediaStation.Core/Config/` i `Strings/`: `TileLayout.cs` (nowy), wewnętrzny `moonlight-app`, „brak wyboru” dla ukrycia, teksty `pl` i `en`.
- `web/shell/src/`: kafelki komputerów, chipy, zdanie o nieczytelnej liście, strona kafelka bez „Nazwa”, `viewChanged`.
- `web/page/edge/`: `shell-computers.edge.test.ts` (nowy) i nowe pola w starych sztucznych snapshotach.
- `tests/`: testy .NET i fixture'y `moonlight/` i `home-before-3.2/`.
- `architecture-mediastation.md`: pięć dopisków `[zbudowane, ticket 3.2, …]`.

**Review** (`thorough`, cztery soczewki, 44 znaleziska; wiersze są w `Review Triage Log`):
- Poprawione: 28 znalezisk w 17 wpisach (11 `medium`, 6 `low`). Kodu dotyczy: brak rund przy wszystkich kafelkach komputerów ukrytych, ponowny zapis pamięci po błędzie, filtr złych adresów i uuid, powtórzony uuid w pliku pamięci, komputer o id wpisu rejestru w pierwszym snapshocie, dopisek architektury i czerwony test w `HostSelectionTests`. Reszta to brakujące testy.
- Odłożone: nic.
- Odrzucone jako `low`: kafelek po `Failed` bez procesu (dwa znaleziska; tylko przy awarii Moonlight, a kafelek pozwala wtedy zamknąć aplikację); ukrycie odsłoniętego kafelka (wymaga nowego tekstu UX); wpis aplikacji w innej kategorii niż `game` (ręczna zmiana `apps.json`); brak testu od czytnika do Shella (wymaga uruchomienia aplikacji); nowy kafelek WWW w Game przed komputerami (rzadkie; dotyczy też biletu 3.9).
- Odrzucone jako `false`: luźny `viewChanged`; stałe miejsce `.tiles-note`; podzielony dowód na loopbacku; ostrość bez asercji; ukryty wiersz w Ustawieniach (wymaga go AD-25); termin 5 s; „Odśwież listę” i „Sprawdź ponownie” (3.4, 3.8); „katalog zapisuje wynik”; moment `viewChanged`; OK na komputerze (3.4).
- Zalecenie drugiego review: `true`. Żadna soczewka nie widziała poprawek. Niesprawdzone ryzyko: nowy warunek `ComputersShow` łączy rundy z wyborem ukrycia i z odsłoniętym kafelkiem, a filtr i ponowny zapis pamięci zmieniają to, co przeżywa restart.

**Weryfikacja:**

| Komenda | Kod wyjścia | Drzewo | Wynik |
| --- | --- | --- | --- |
| `npm run contracts` | 0 | `1d7a6e6f` + zmiany | — |
| `npm run build:shell` | 0 | `1d7a6e6f` + zmiany | — |
| `npm run typecheck` | 0 | `1d7a6e6f` + zmiany | — |
| `npm test` | 0 | `1d7a6e6f` + zmiany | 2760/2760, `3.2-dev-test-7.log` |
| `npm run test:edge` | 0 | `94942a03` + zmiany | 173/173, `3.2-dev-test-11.log` |
| `dotnet build MediaStation.slnx` | 0 | `94942a03` + zmiany | 0 błędów, 19 ostrzeżeń, żadne z linii tego biletu |
| `dotnet test --filter "Category!=Desktop"` | 2 | `94942a03` + zmiany | 7601/7602, `3.2-dev-test-12.log`; czerwony `OrchestratorMoonlightTests.With_every_computer_tile_hidden_nothing_asks_the_network` (błąd testu: zapytania w toku) |
| `dotnet test --project tests/MediaStation.Core.Tests --filter-class …OrchestratorMoonlightTests` | 0 | `94942a03` + zmiany | 36/36 po poprawce testu, `3.2-dev-test-13.log` |
| `git diff --stat 5dafeba8 -- Hosts/Moonlight ProcessAppHost.cs web/page/drivers web/page/runtime` | 0 | `94942a03` + zmiany | pusty |
| `tools/run-gates.ps1 -Ref 3.2` | 0 | `7bb3c6e7` | `GATE PASS`; 4495 s z czekaniem na mutex, kroki razem 2271 s, `3.2-dev-gate.log` |

Bramka: .NET 7602 zielone, 0 pominiętych, 110 `Desktop` wykluczonych; `vitest-edge` 173; `CHECKS failed=0`; `MAP gap=0`.

Logi są w `%TEMP%\mediastation-briefs\`. Restart ALDER o 13:48 i limit 30 min w tle przerwały po jednym przebiegu (`contracts` i `3.2-dev-test-10.log`); te przebiegi nie mają wyniku.

Kontrole ręczne: zrzuty z `artifacts/l3-computers/` (`pl` i `en`) mają ostry tekst, wielokropek przy długim tytule gry, ciemniejszy wyłączony komputer, jeden fokus i zdanie o liście bez nakładania. Fixture'y `tests/fixtures/moonlight/` mają tylko zmyślone wartości.

Punkty żywe (trzy wyżej): `not-applicable`, powód `live checks off`.

**Czerwone testy w trakcie budowy** (wszystkie zielone w bramce):
- `3.2-dev-test-1.log` (47 z 7502): `BrowserHostTests` (`Without_own_websites_the_netflix_session_is_the_one_from_before_ticket_2_1`); `CompositionRootStartupOrderTests` (`The_real_osk_port_replaces_the_log_adapter_and_comes_after_the_loop_and_the_window_manager`, `The_updater_is_built_only_from_the_approved_endpoint_and_wired_to_the_loop_the_router_and_the_exit`); `ConfigLoaderDefaultsTests` (`An_own_website_tile_is_in_the_registry_without_an_icon_and_apps_json_wins_an_id`); `CoreMessageContractTests` (`Export_schemas_covers_shell_snapshot_registered_records_and_config_files_only`, `Registry_names_are_unique_camel_case_and_do_not_collide_with_bridge_types`); `OrchestratorSettingsTests` (`Every_app_type_has_a_settings_kind`); `PowerNotificationsHarnessTests` (`Display_on_setting_is_copied_and_wins`, `Real_display_wake_right_after_the_echo_wins`, `Registration_echo_is_not_reported_as_a_wake`); `PowerSignalRouterTests` (`Data_length_other_than_a_dword_after_registration_is_ignored`, `Display_off_or_dimmed_after_registration_is_ignored`, `Display_state_after_registration_logs_and_posts_one_resume`, `Display_state_echo_inside_the_registration_window_is_ignored`, `Echo_inside_the_window_means_the_next_on_wins_with_no_wait`, `Echo_wait_counts_from_complete_registration`, `Failed_registration_expects_no_echo`, `Late_echo_inside_the_wait_is_consumed`, `Late_echo_off_or_dimmed_is_consumed_and_the_next_on_wins`, `Malformed_or_foreign_notification_during_the_wait_does_not_consume_the_echo`, `Malformed_or_foreign_notification_inside_the_window_is_not_the_echo`, `Off_or_dimmed_echo_inside_the_window_means_the_next_on_wins_with_no_wait`, `Other_power_setting_guid_after_registration_is_ignored`, `Payload_shorter_than_claimed_data_after_registration_is_ignored`, `Power_mode_resume_during_the_wait_only_logs_and_does_not_consume_the_echo`, `Repeat_inside_the_window_is_dropped_too`, `Resume_automatic_during_the_wait_reports_and_does_not_consume_the_echo`, `Wake_right_after_a_late_echo_wins`, `Without_echo_on_at_exactly_the_wait_wins`, `Without_echo_on_just_under_the_wait_is_treated_as_the_echo`, `Zero_data_length_after_registration_is_ignored`); `PreferencesStoreTests` (`The_home_screen_after_the_migration_is_the_one_from_before_the_change`); `ShellSnapshotContractTests` (`Content_title_is_followed_by_the_unavailable_reason_and_round_trips`, `Envelope_wraps_snapshot`, `Missing_icon_serializes_as_explicit_null_and_round_trips`, `Placeholder_screen_serializes_apps_and_focus_request`, `Schema_describes_apps_and_focus_request`, `Schema_requires_rev_screen_config_errors_apps_focus_request_and_shell_osk`, `Serializes_camel_case_enum_as_string_and_explicit_null`, `Shell_osk_true_serializes_as_a_boolean_after_the_focus_request_and_round_trips`, `Unavailable_reason_serializes_as_camel_case_and_round_trips`); `TilePreferencesTests` (`Without_a_hidden_tile_the_first_snapshot_is_the_one_from_before_the_change`).
- `3.2-dev-test-4.log` (2 z 377): `OrchestratorMoonlightTests` (`An_unreadable_store_keeps_the_computers_and_shows_the_hidden_app_until_it_ends`, `The_store_is_read_at_the_start_and_at_each_end_of_a_client_with_no_question_to_the_network`).
- `3.2-dev-test-6.log` (`npm test`, 8): `App.test.tsx` („goes again only when the screen or the tab changes”; „goes exactly once after ready, when the first snapshot is on the screen”); `bridge.test.ts` („accepts a snapshot with a known unavailableReason or null, and rejects one without the field or with another value”; „przyjmuje snapshot z contentTitle (string albo null), a odrzuca bez niego lub z innym typem”; „przyjmuje snapshot z shellOsk (boolean), a odrzuca bez niego lub z innym typem”; „przyjmuje snapshot z update {available, version, phase}, a odrzuca bez niego lub z innym kształtem”; „requires the text userName; an empty one means no name (AD-24)”; „takes a snapshot with an image or null as icon and with type, and drops one without them”).
- `3.2-dev-test-8.log` (`test:edge`, 31; stare snapshoty bez nowych pól): `shell-long-title.edge.test.ts` („a copy of the built Shell without the ellipsis of .tile__title gives the problem text-overflow”; „the long title stays in one line, cut by an ellipsis, as high as the tile with no title”); `shell-programs.edge.test.ts` („adds a program with the keys of the remote alone, from the tile section to the page of the new tile, in en (OKR-1-A)”; „… in pl (OKR-1-A)”; „draws the tile of a program with its icon of at most 128 px, and with its name without the file (E02-REQ-22)”; „keeps the sentence over the list clear of the line of a failed close with a long name, in en (UX-22)”; „… in pl (UX-22)”; „keeps the sentence over the list clear of the line of a failed save, in en (UX-22)”; „… in pl (UX-22)”; „takes a program with a click of the mouse on its row”); `shell-settings.edge.test.ts` („a left click beside the open menu closes it and does nothing under it (E02-REQ-23)”; „a left click does what OK does, and nothing under the dialog or with the on-screen keyboard (E01-REQ-14, E01-REQ-18)”; „a left click opens the list of the languages, takes a language and switches the start with Windows (E01-REQ-11)”; „a move of a tile: OK sends the order of the tab, and after the answer the home screen has it (E01-REQ-10)”; „a physical keyboard that deletes, or types into a full field, sends textTyped once (E02-REQ-23)”; „answers the question about a built-in tile with "Cancel", Back and "Show the built-in tile" (E02-REQ-03)”; „changes the language and the start with Windows with the remote alone, with the 12-hour clock of Windows (E01-REQ-11, E01-REQ-13, INV-8)”; „cuts a long address with an ellipsis, on the page of the tile, beside its whole label (E02-REQ-12)”; „draws each page in en at the three scales (E01-REQ-17)”; „draws each page in pl at the three scales (E01-REQ-17)”; „draws the row of an own website tile in en with its kind and one icon (ticket 2.1)”; „… in pl … (ticket 2.1)”; „draws the screens of a new website tile in en at the three scales (E02-REQ-01..03, E02-REQ-12)”; „… in pl … (E02-REQ-01..03, E02-REQ-12)”; „ends a name of 40 characters with an ellipsis on the card and under it, and keeps the next tile in place (E01-REQ-10)”; „keeps the focused row in the pane in a long list”; „moves an own tile to another tab and removes it in en at the three scales (E02-REQ-12, E02-REQ-13, E02-REQ-22)”; „… in pl … (E02-REQ-12, E02-REQ-13, E02-REQ-22)”; „walks with the remote to the name field, and the new name is in the greeting (E01-REQ-12, E01-REQ-14, INV-8)”); `shell-tile-states.edge.test.ts` („says what each tile misses in en at the three scales, and OK sends nothing (E02-REQ-19, E02-REQ-22)”; „… in pl …”).
- `3.2-dev-test-9.log` (`test:edge`, 10; testy liczyły też `viewChanged`): `shell-settings.edge.test.ts` („a left click beside the open menu …”; „a left click does what OK does …”; „a left click opens the list of the languages …”; „a move of a tile …”; „changes the language and the start with Windows …”; „draws each page in en …”; „draws each page in pl …”; „walks with the remote to the name field …”); `shell-tile-states.edge.test.ts` („says what each tile misses in en …”; „… in pl …”).

**Ryzyka i braki:**
- Zadanie z notatką `tickets.py note` dla wpisu 3.10 zostaje `[ ]`: store ticketów to Nimbalyst, więc skrypt odmawia, a brief zakazuje `tracker_*`. Treść notatki: czytnik implementuje `IMoonlightStoreReader` (`src/MediaStation.App/Hosts/Catalog`) i wchodzi w `CompositionRoot` w miejsce `reader: null`; tylko czyta, bez sieci; zwraca `StoreRead.Ok` albo `StoreRead.Unreadable` z kodem `readFailed`, `accessDenied` albo `unknownFormat`; wyjątek czytnika daje `warn moonlightStoreReadFailed`; nazwy, adresy i uuid nie idą do logu.
- Nowy kafelek WWW dodany do Game bez zapisanej kolejności staje przed komputerami. Bilet 3.9 ma ten sam problem przy przypiętych grach („na końcu zakładki”).
- Prawdziwy magazyn i prawdziwe komputery nie są sprawdzone (bilet 3.10 i akceptacja epiki na UM760).
- Poza zakresem biletu: w pliku `.impeccable/config.local.json` (poza gitem) doszło wyciszenie `overused-font=Roboto` po zgłoszeniu hooka o `tokens.css:28`, bo DESIGN.md ustala Roboto Flex. To decyzja agenta (auto).

## Independent review

**Etap review** (`bmad-review`), 2026-12-26, maszyna ALDER (`COMPUTERNAME` = `ALDER`, płyta i model `B760 Pro RS/D4`). Zakres: `5dafeba8..241e6ff5` bez tego planu. Soczewki: adversarial (14 znalezisk), edge-case-hunter (10), verification-gap (6). Tylko edge-case-hunter dostał plan. Soczewki redakcyjne nie biegły, bo treść to kod.

Wynik: 13 `patch`, 5 `defer`, 12 `reject`.

**Patch:**
- Adversarial 7 i Edge 8 (`medium`): `RestartApp` przenosi Moonlight ze `Stopping` do `Starting` w jednym kroku, więc koniec starego klienta nie dawał odczytu magazynu. AD-29 każe czytać po każdym końcu. `PlanMoonlight` widzi teraz ten koniec (`HasEnded`); nowy test.
- Adversarial 1 (`medium`): magazyn, w którym żaden komputer nie ma uuid, dawał `ok` z pustą listą. To kasowało pamięć i zostawiało Moonlight ukryty (INV-4). Adapter odpowiada teraz `unreadable` z kodem `unknownFormat` i nie rusza pamięci; nowy test.
- Adversarial 10 (`medium`): Shell pisał do konsoli cały zły snapshot, a snapshot ma teraz nazwy komputerów i tytuły gier. Ostrzeżenie nie ma już treści; nowy test w `bridge.test.ts`.
- Adversarial 14 (`low`): test prywatności nie patrzył na tekst snapshotu, ustawień, `RememberedComputer` i `StoredAddress`; rozszerzony. Wpisy logu pętli sprawdza `OrchestratorLoopTests`.
- Verification 1 (`medium`): nowa nazwa i para znanego komputera bez testu; dodany.
- Verification 2 (`medium`): odsłonięcie kafelka, który ukrył użytkownik (INV-4), bez testu; dodany.
- Verification 3 (`medium`): `Failed` z żywym procesem nie jest końcem klienta; dodany test.
- Verification 4 (`low`), a z nim Adversarial 9 i Edge 3: nieudany zapis znaku `SawRunningGame` ponawia dopiero następny odczyt magazynu; dodany test. Kod zostaje: ponawianie co rundę zapełniałoby log przy trwałym błędzie dysku, a znak wraca przy następnej działającej grze.
- Verification 5 (`low`): jeden uuid w dwóch wielkościach liter bez testu; dodany.
- Verification 6 (`medium`): zmiana samej pary albo samych gier a plik pamięci bez testu; dodany.

**Defer** (wpisy w `deferred-work.md` inicjatywy MVP, jedynym takim pliku):
- Adversarial 2 i Edge 4: `DW-NEW-3.2-1`, właściciel 3.10. Bez czytnika nic nie zapisuje pliku.
- Edge 1: `DW-NEW-3.2-2`, właściciel 3.10. Limit czasu należy do czytnika.
- Edge 6: `DW-NEW-3.2-3`, właściciel 3.9. Bilet 3.9 ma tę samą regułę końca zakładki.
- Adversarial 13: brak wartości „nie ma Moonlight” w porcie. To zakres biletu 3.8 (AD-29, „Brak Moonlight”), więc bez wpisu DW; punkt idzie do `Open`.

**Reject:**
- Adversarial 3: `Name`, `Games` i `Title` nie mogą być `null` według typów, a kompilator pilnuje tego u czytnika.
- Adversarial 4: komputer bez dobrego adresu nie odpowiada, a taki stan to „Wyłączony”. Wpis w logu o złych adresach należy do czytnika (3.10).
- Adversarial 5 i Edge 2: odsłonięty kafelek w `Failed` bez procesu zostaje celowo. Zniknięcie w chwili awarii zabrałoby użytkownikowi informację o błędzie, a zamknięcie z menu usuwa kafelek.
- Adversarial 6: potrzebny jest koniec klienta w trakcie pierwszego odczytu i odpowiedź sondy po drugim odczycie, czyli wyścig w pierwszych milisekundach po starcie.
- Adversarial 8: AD-29 mówi, że runda to pytanie do każdego komputera. Ukrycie decyduje tylko o tym, czy jakiś komputer widać.
- Adversarial 11: zapisane `hidden: false` to wybór użytkownika, a wybór wygrywa z wartością domyślną (AD-25).
- Adversarial 12: E03-REQ-01 zachowuje wpis `tiles`, a nie miejsce. Nowy i powracający komputer staje na końcu zakładki.
- Edge 5: zapis jest atomowy, a pętla po teardown nie czyta już odpowiedzi.
- Edge 7: czyszczenie tytułów to E03-REQ-07 (bilet 3.3).
- Edge 9: wymaga ręcznej zmiany kategorii w `apps.json`; kafelek jest wtedy na swojej zakładce.
- Edge 10: pusta, ale czytelna lista nie odsłania kafelka, bo wpis wewnętrzny jest domyślnie ukryty (AD-25, INV-5).

**Ryzyka z `Auto Run Result`:** `ComputersShow` jest zgodny z AD-29. Odsłonięty kafelek aplikacji nie wpływa na warunek, bo liczą się tylko komputery. Filtr złych wpisów miał jedną lukę (Adversarial 1), już poprawioną.

**Commity:** `3c5ddcaa` (kod i testy), `7ad30f4c` (`deferred-work.md`).

**Weryfikacja** (ALDER, 2026-12-26; logi w `%TEMP%\mediastation-briefs\`):

| Komenda | Kod wyjścia | Drzewo | Wynik |
| --- | --- | --- | --- |
| `dotnet test --project tests/MediaStation.Core.Tests` bez `Desktop` | 2 | `241e6ff5` + zmiany | 7148/7149, `3.2-review-test-1.log`; czerwony `OrchestratorMoonlightTests.A_restart_of_a_client_reads_the_store_once_at_the_end_of_the_old_one` (błąd nowego testu: restart z `Foreground` jest odrzucany) |
| `npm run contracts`, `npm run typecheck`, `npm test` | 0 | `241e6ff5` + zmiany | 2761/2761, `3.2-review-test-1.log` |
| `dotnet test` trzech klas testów Moonlight | 0 | `241e6ff5` + zmiany | 76/76 po poprawce testu, `3.2-review-test-2.log` |
| ten sam przebieg bez reguły restartu | 2 | mutacja, cofnięta | czerwony tylko test restartu, więc test łapie błąd |
| `tools/run-gates.ps1 -Ref 3.2` | 0 | `7ad30f4c` | `GATE PASS`; 2379 s z czekaniem na mutex, kroki razem 2276 s, `3.2-review-gate-1.log` |
| `tools/run-gates.ps1 -SelfTest` w 5.1 i w pwsh 7 | 0 i 0 | `7ad30f4c` | `SELFTEST PASS (55 cases)` w obu, `3.2-review-selftest-51.log` i `3.2-review-selftest-7.log` |

Bramka: .NET 7610 zielonych, 0 pominiętych, 110 `Desktop` wykluczonych; `vitest-edge` 173; `CHECKS failed=0`; `MAP gap=0`. Punkty żywe: `not-applicable`, powód `live checks off`.
