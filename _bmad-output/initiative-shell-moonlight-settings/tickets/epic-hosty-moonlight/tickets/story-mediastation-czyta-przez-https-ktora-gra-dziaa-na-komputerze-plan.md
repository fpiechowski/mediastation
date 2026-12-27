---
title: 'MediaStation czyta przez HTTPS, która gra działa na komputerze'
type: feature
ticket: '3'
created: '2026-12-26'
status: built
baseline_revision: '7295f631ae8767b635b8f3ab3324700aab880f3a'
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
  - _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/tickets/spike-czy-mediastation-odczyta-dziaajaca-gre-przez-https-z-kluczem.md
warnings: []
deferred:
  - summary: >-
      DW-NEW-3.3-1: testy Moonlight w Core przekraczają limit, gdy pula wątków procesu testów jest zajęta. Naprawione w 3.3 (status done).
    evidence: |-
      Pełne biegi i trzy bramki na ALDER miały czerwone testy Core z limitem czasu; te same 36 testów osobno przeszło w 5 s. Po ThreadPoolMinThreads 100 pełny bieg: 7787/7787. Szczegóły w deferred-work.md.
    location: >-
      tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj
    severity: medium
  - summary: >-
      DW-NEW-3.3-2: test L3 zamknięcia socketu przez klienta żąda kodu 1000, a Edge czasem daje 1006. Test przyjmuje teraz oba kody (status open do zielonego biegu).
    evidence: |-
      Bramka merge'a 3.3 na ALDER: `socket code 1006`, Edge `alive`. Serwer DevTools w Chromium nie gwarantuje ramki close. Szczegóły w deferred-work.md.
    location: >-
      web/page/edge/harness.edge.test.ts
    severity: medium
  - summary: >-
      Komputer, który magazyn zna tylko po nazwie hosta, może nie odpowiedzieć w limicie 2 s po HTTP, gdy pierwszy adres tej nazwy odmawia połączenia.
    evidence: |-
      Na ALDER adres `localhost` z serwerem tylko na 127.0.0.1 nie dał odpowiedzi HTTP w 2 s, bo odmowa na `::1` trwa ok. 2 s. To zachowanie pytania HTTP z 3.2, nie zmiana 3.3. Nie sprawdzono, jakie nazwy trzyma prawdziwy magazyn; adresy liczbowe tego samego komputera biegną równolegle i wygrywają.
    location: >-
      src/MediaStation.App/Hosts/Catalog/MoonlightCatalog.cs (GetAsync)
    severity: low
---

<intent-contract>

## Intent

**Traces:** E03-REQ-12, E03-REQ-05, E03-REQ-21, OKR-2, INV-4, INV-8

**Problem:** Vibepollo po HTTP zawsze mówi, że nic nie działa, więc kafelek komputera nie ma chipa „W grze”. Prawdziwą wartość daje tylko HTTPS z certyfikatem klienta Moonlight.

**Approach:** Adapter katalogu pyta sparowany komputer, który odpowiedział po HTTP, drugi raz: przez HTTPS, z kluczem w nazwanym kontenerze CNG na czas połączenia. Dobra odpowiedź HTTPS wygrywa. Każdy błąd zostawia wartość z HTTP i daje kod w logu.

## Boundaries & Constraints

**Always:**
- INV-4 (granie bez listy hostów) i INV-8 (reszta kontraktu MVP). Obowiązują AD-29 („Działająca gra”, „Odczyt przez HTTPS”, „Reguły dla biletu 3.3”, „Testy biletu 3.3”) i AD-18.
- Zgoda użytkownika (2026-12-26) obejmuje tylko pytanie o działającą grę. Klucz służy tylko do `GET /serverinfo`.
- HTTP decyduje, czy komputer jest włączony. Błąd HTTPS nigdy nie zmienia `Answered` i nie zatrzymuje odpowiedzi portu.
- Log, `ToString()`, fixture'y i data root nie mają klucza ani certyfikatu klienta. Log nie ma też nazwy i adresu komputera, ścieżki kontenera ani tekstu wyjątku.
- Klucze i certyfikaty testów powstają w czasie biegu. Test używa kontenera `MediaStation.Test.<guid>`, usuwa go w `finally` i nie dotyka `MediaStation.MoonlightClient`.
- Testy należą do L1 i biegną z filtrem `Category!=Desktop`. `hitl` zostaje `false`.
- `CompositionRoot.cs`: tylko dopisane linie i zmiana jednego wywołania konstruktora katalogu.

**Never:**
- `launch`, `resume`, `cancel` i parowanie. Zapis w danych Moonlight.
- Przeglądanie innych kluczy użytkownika, `MachineKeySet`, magazyny `My`, `CA` i `Root`. Nowy pakiet NuGet.
- Zapis `srvcert`, certyfikatu albo klucza w `data\moonlight-catalog.json`.
- Zmiana Core Orchestratora, portu `IMoonlightCatalog`, kontraktów, Shella, `apps.json`, `input.json` i `settings.json`.
- Prawdziwy czytnik magazynu i porównanie nazw `certificate` i `key` z raportem sondy (3.10). „Sprawdź ponownie” (3.4). Sesja gry i odczyt przed startem (3.6). Sprzątanie w `--unregister`: tego trybu jeszcze nie ma, więc robi to epika instalatora (DW-611).
- Start aplikacji i Moonlight, żywe checki, sondy (poza `-SelfTest`), konto Netflix.

## I/O & Edge-Case Matrix

„Zapas” znaczy wartość z HTTP: `game` przy liczbie większej od 0, `none` tylko po dawnym `game` po HTTP, w innym razie `unknown`.

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E03-REQ-12 a | HTTPS daje grę | Vibepollo: HTTP 0, HTTPS 7; Sunshine: HTTP 7, HTTPS 7 | `game(7)`; kafelek ma chip „W grze”; log `source: https` bez `reason`; serwer widział tylko `GET /serverinfo` | — |
| E03-REQ-12 b | HTTPS daje zero | HTTPS 0; HTTP 0 po raz pierwszy albo HTTP 7 | `none` na Sunshine, `noneOwn` na Vibepollo; HTTPS wygrywa | — |
| E03-REQ-12 c | Zły certyfikat serwera | serwer ma inny certyfikat niż `srvcert`; HTTP 0 po raz pierwszy | `unknown`, `reason: serverCertificate`; serwer nie dostał żądania HTTP | brak `srvcert` albo nieczytelny: ten sam `reason`, bez połączenia i bez kontenera |
| E03-REQ-12 d | Brak klucza | magazyn nie ma `certificate` albo `key` | zapas, `noKey`, bez połączenia HTTPS | — |
| E03-REQ-12 e | Zły klucz | klucz EC, zły PEM, klucz niezgodny z certyfikatem | zapas, `keyRejected`, bez kontenera | — |
| E03-REQ-12 f | Błąd magazynu Windows | `CngKey.Create` rzuca | zapas, `keyStore` | — |
| E03-REQ-12 g | Brak połączenia | port HTTPS zamknięty; serwer zrywa uzgadnianie | zapas, `connect` | także każdy nieznany wyjątek |
| E03-REQ-12 h | Zła odpowiedź | HTTP 500; `status_code` 401; brak `currentgame`; tekst w `currentgame`; zły XML; ponad 64 KB; inny `uniqueid`; przekierowanie | zapas, `response` | przekierowanie nie jest wykonane |
| E03-REQ-12 i | Termin, sztuczny czas | HTTP odpowiada po 1,9 s, HTTPS milczy | brak wyniku po 4,9 s; zapas po 5 s, `timeout` | serwer widzi koniec połączenia zaraz po terminie, także w trakcie uzgadniania TLS |
| E03-REQ-12 j | Brak HTTPS | komputer niesparowany albo bez odpowiedzi po HTTP | wynik jak dziś, zero połączeń HTTPS, bez wpisu `moonlightGameSource` | — |
| E03-REQ-12 k | Droga w logu | HTTPS działa, potem nie, potem trzy takie same rundy | dwa wpisy: `https`, potem `http` z `reason` | zmiana samego `reason` daje nowy wpis; koniec aplikacji w trakcie pytania nie daje wpisu |
| E03-REQ-12 l | Pytanie w trakcie odczytu magazynu | `Ask` przychodzi, gdy pierwszy odczyt magazynu trwa | część HTTPS czeka na odczyt, w terminie 5 s; pierwszy wpis to `https`, a nie `noKey` | nieczytelny magazyn zostawia ostatni dobry klucz i `srvcert` |
| E03-REQ-05 a | Kontener po odczycie | udany odczyt i każdy `reason` | gdy odpowiedź portu przychodzi, kontenera nie ma | — |
| E03-REQ-05 b | Dwa odczyty naraz | dwa komputery; pierwszy kończy się wcześniej | jeden kontener; drugi odczyt udaje się; kontener znika po drugim | — |
| E03-REQ-05 c | Zabity proces | proces potomny czeka na odpowiedź HTTPS; test go zabija | kontener zostaje; sprzątanie startowe go usuwa; sąsiedni kontener zostaje | brak kontenera: nic się nie dzieje, bez wpisu |
| E03-REQ-05 d | Nieudane usunięcie | plik kontenera jest otwarty bez zgody na usunięcie | wynik bez zmian; `warn moonlightKeySweepFailed{ at, code }`; następne sprzątanie usuwa kontener | przy starcie: `at: start`, start idzie dalej |
| E03-REQ-05 e | Koniec aplikacji | `Dispose` katalogu w trakcie połączenia | kontenera nie ma, gdy `Dispose` wraca; nowe połączenie nie tworzy kontenera | — |
| E03-REQ-05 f | Prywatność | udany odczyt i każdy `reason` | log nie ma klucza, certyfikatu, nazwy ani adresu komputera; pliki data root nie mają klucza ani certyfikatu; eksport klucza z kontenera jest wyłączony | wyjątek z adresem w tekście: log ma sam kod |

</intent-contract>

## Code Map

**Kod do zmiany** (`src/MediaStation.App/Hosts/Catalog/`)
- `MoonlightCatalog.cs` -- `AskOneAsync` (jedna odpowiedź w `finally`), `ReplyOfAsync` (adresy równolegle, 2 s, pierwsza dobra odpowiedź), `GetAsync` (jedno żądanie, 64 KB, `uniqueid`), `SawRunningGame` (tylko z HTTP; tak zostaje), `Read` i `Remember` (dobry odczyt), `Dispose`. Limit 2 s liczy dziś zegar systemu przez `CancelAfter`.
- `IMoonlightStoreReader.cs` -- `StoredComputer`, `StoreRead`. Rekordy mają własny `ToString()` bez danych. Czytnik da tu PEM; `@ByteArray(...)` rozbiera czytnik z 3.10.
- `MoonlightCatalogFile.cs` -- plik pamięci. Bez zmian.
- `src/MediaStation.App/CompositionRoot.cs:549` -- jedyne miejsce, które tworzy katalog. `StartRun` biegnie dopiero po wzięciu mutexu (`SingleInstance`). `TeardownSequence` już zwalnia katalog; bez zmian.
- `src/MediaStation.Core/Moonlight/ServerInfoReply.cs`, `RunningGame.cs` -- rozbiór odpowiedzi i reguła zera po HTTP.

**Prototyp do przeniesienia** (`tests/MediaStation.App.Tests/`)
- `TransientClientKey.cs` -- kontener: `Create`, `Sweep`, `Dispose`, przedrostek `MediaStation.`. Używają go też serwer testowy i testy spike'a.
- `TlsClientStandIn.cs` -- `CreateClient` i `OfflineChainPolicy` idą do `src/`; zostaje rola procesu potomnego.
- `LoopbackTlsServer.cs` -- dziś ma stałą treść i jeden certyfikat klienta; nie zapisuje linii żądania.
- `MoonlightHttpsSpikeTests.cs` -- 27 przypadków; po przeniesieniu sprawdzają kod produktu. Kolekcja `TlsSpike` nie biegnie równolegle, bo `SupervisorKillTests` liczy procesy exe testów.

**Projekty testów**
- `tests/MediaStation.Core.Tests/` ma cel `net10.0` i linkuje `MoonlightCatalog.cs`. Typy CNG są tylko dla Windows (`CA1416`), więc kod z CNG nie wchodzi do tego projektu.
- `tests/MediaStation.App.Tests/` ma cel `net10.0-windows`. Tu idą testy HTTPS. Projekt linkuje pliki App i `RecordingLog.cs`, `TestWait.cs` z testów Core.
- `tests/MediaStation.Core.Tests/FakeMoonlightHost.cs` -- komputer po HTTP. `Fixture` woła `EffectiveInputMapTests.RepoRoot()`, którego projekt App nie ma.
- `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs:647` -- sprawdza tekst wywołania konstruktora katalogu.
- `tests/fixtures/moonlight/README.md` -- opis fixture'ów i przypięte commity.

**Źródła hostów** (odczyt 2026-12-26, `src/nvhttp.cpp` w commitach z README; kopie w `%TEMP%\mediastation-briefs\3.3-plan-src\`)
- Oba hosty mają ścieżkę `/serverinfo` po HTTPS, bez wymaganych parametrów, i pole `HttpsPort` w odpowiedzi HTTP.
- Oba odpowiadają nieznanemu klientowi po udanym TLS treścią `<root status_code="401" query="/serverinfo" status_message="…"/>`.
- Sunshine po HTTPS daje `PairStatus` 0, gdy żądanie nie ma parametru `uniqueid`. `currentgame` jest wtedy i tak prawdziwe. Nie używaj więc `PairStatus`.
- Vibepollo po HTTPS daje `currentgame` tylko klientowi, który uruchomił grę. Inny sparowany klient dostaje 0 (`exposes_active_game`). Zobacz `Design Notes`, ryzyko 1.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.App/Hosts/Catalog/TransientClientKey.cs` -- przenieś plik z testów przez `git mv`, zmień przestrzeń nazw i komentarz „Prototype”; błąd odczytu PEM klucza albo certyfikatu i niezgodna para dają jeden wynik „odrzucony”, a błąd `Export` i `CngKey.Create` rzuca `CryptographicException` -- `keyRejected` i `keyStore` to różne kody.
- [x] `src/MediaStation.App/Hosts/Catalog/IMoonlightStoreReader.cs` -- dodaj `StoredClient(CertificatePem, KeyPem)` z `ToString()` bez danych, `StoreRead.Client` (może być `null`) i `StoredComputer.ServerCertificatePem` (może być `null`) -- czytnik z 3.10 poda te wartości.
- [x] `src/MediaStation.App/Hosts/Catalog/MoonlightClientKey.cs` (nowy) -- właściciel kontenera: nazwa z konstruktora i stała `MediaStation.MoonlightClient`; licznik połączeń, tworzenie i usuwanie pod jedną blokadą; `SweepAtStart`; `Dispose` usuwa kontener od razu i zamyka drogę do nowego; błąd usunięcia daje `warn moonlightKeySweepFailed` z `at` (`read` albo `start`) i `code` (HRESULT jako `0x…`) -- jeden właściciel z AD-29.
- [x] `src/MediaStation.Core/Moonlight/ServerInfoReply.cs`, `RunningGame.cs` -- dodaj `HttpsPort` (1–65535, inaczej `null`) i osobną regułę HTTPS: liczba większa od 0 to `game`, 0 to `none` -- reguła zera po HTTPS stoi w jednym miejscu.
- [x] `src/MediaStation.App/Hosts/Catalog/IMoonlightHttps.cs` (nowy) -- interfejs jednego pytania HTTPS, wynik (odpowiedź albo `reason`) i zamknięta lista siedmiu kodów `reason` -- katalog i testy Core kompilują się bez CNG.
- [x] `src/MediaStation.App/Hosts/Catalog/MoonlightHttps.cs` (nowy) -- prawdziwa droga HTTPS: ustawienia połączenia z przepisu biletu 3.1, `ConnectCallback` z gniazdem związanym z terminem i mapowanie błędów na `reason` -- `Design Notes`, decyzje 4 i 6.
- [x] `src/MediaStation.App/Hosts/Catalog/MoonlightCatalog.cs` -- dodaj wymagany parametr `IMoonlightHttps` i opcjonalny `TimeProvider`; termin 5 s na komputer obok limitu 2 s dla HTTP, oba na tym `TimeProvider`; klucz i `srvcert` z ostatniego dobrego odczytu tylko w pamięci procesu; czekanie na trwający odczyt magazynu; zapas; wpis `moonlightGameSource`; wspólne żądanie `serverinfo` dla obu dróg -- cała decyzja o drodze w jednym adapterze.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- przed katalogiem utwórz `MoonlightClientKey` i wywołaj `SweepAtStart()`; podaj katalogowi `MoonlightHttps` i `time` -- sprzątanie po mutexie i przed pierwszym połączeniem, także na ekranie błędu konfiguracji.
- [x] `tests/fixtures/moonlight/{sunshine,vibepollo}/serverinfo-https-idle.xml`, `serverinfo-https-running.xml`, `serverinfo-https-refused.xml` i `README.md` -- zmyślone wartości, pola i kolejność ze źródeł; README mówi, że Vibepollo daje grę tylko klientowi, który ją uruchomił -- E03-REQ-21.
- [x] `tests/MediaStation.App.Tests/LoopbackTlsServer.cs`, `TlsClientStandIn.cs`, `MoonlightHttpsSpikeTests.cs`, `MediaStation.App.Tests.csproj`, `tests/MediaStation.Core.Tests/FakeMoonlightHost.cs` -- serwer przyjmuje treść i status, zapisuje linie żądań i umie milczeć przed TLS; `FakeMoonlightHost` umie wstrzymać odpowiedź i sam szuka katalogu repo; rola potomna i testy spike'a używają kodu z `src/`; linki do nowych plików -- jedna kopia kodu połączenia.
- [x] `tests/MediaStation.App.Tests/MoonlightHttpsCatalogTests.cs`, `MoonlightClientKeyTests.cs` (nowe) -- pokryj każdy wiersz macierzy prawdziwym katalogiem, HTTP i HTTPS na loopbacku; testy, które czytają odpowiedź, jako `[Theory]` na obu zestawach; test zabicia w kolekcji `TlsSpike` -- `Design Notes`, „Testy”.
- [x] `tests/MediaStation.Core.Tests/MoonlightCatalogTests.cs`, `MoonlightPrivacyTests.cs`, `ServerInfoReplyTests.cs`, `CompositionRootStartupOrderTests.cs`, `MediaStation.Core.Tests.csproj` -- sztuczna droga HTTPS w starych testach, `HttpsPort` i reguła HTTPS, kolejność w `CompositionRoot` (sprzątanie przed katalogiem, stała nazwa kontenera) -- stare zachowanie zostaje.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` (AD-29) -- tylko dopisek `[zbudowane, ticket 3.3, <data> (auto)]` przy zbudowanych punktach -- Notes biletu; treści reguł nie zmieniaj.

**Acceptance Criteria:**
- E03-REQ-12: WHEN sparowany komputer z Vibepollo poda po HTTP 0, a po HTTPS 7, snapshot Orchestratora shall mieć przy tym komputerze stan `on` i działającą grę.
- E03-REQ-12: Dla każdego `reason` z AD-29 (`noKey`, `keyRejected`, `keyStore`, `serverCertificate`, `connect`, `timeout`, `response`) test shall sprawdzić wynik zapasu i kod w logu.
- E03-REQ-12: Wpis `moonlightGameSource` shall mieć tylko klucze `appId`, `source` i, przy `http`, `reason`.
- E03-REQ-05: WHEN MediaStation startuje w trybie głównym, `CompositionRoot` shall posprzątać kontener `MediaStation.MoonlightClient` po wzięciu mutexu i przed utworzeniem katalogu.
- E03-REQ-05: WHILE kontener istnieje, `ExportPolicy` klucza shall mieć wartość `None`, a certyfikatu klienta shall nie być w magazynach `My`, `CA` i `Root` użytkownika.
- E03-REQ-21: Każdy test, który czyta odpowiedź HTTPS komputera, shall biec na fixture'ach Sunshine i Vibepollo.
- INV-4: IF droga HTTPS rzuci dowolny wyjątek, THEN port shall dać dokładnie jedną odpowiedź na komputer, z `Answered` z HTTP.
- INV-8: WHEN testy się skończą, magazyn kluczy użytkownika shall nie mieć kontenera `MediaStation.*`, którego nie było przed testami.
- INV-8: Build bez czytnika magazynu shall nie otworzyć żadnego połączenia i nie zapisać wpisu `moonlightGameSource`.

## Implementation Notes

2026-12-26, maszyna ALDER (`$env:COMPUTERNAME` = `ALDER`, płyta `B760 Pro RS/D4`).

**Co powstało:**
- `Hosts/Catalog/TransientClientKey.cs` przeszedł z testów do `src/` przez `git mv`. `Create` daje `null` dla pary odrzuconej i rzuca `CryptographicException`, gdy Windows nie zapisze klucza.
- `Hosts/Catalog/MoonlightClientKey.cs` jest jedynym właścicielem kontenera `MediaStation.MoonlightClient`.
- `Hosts/Catalog/IMoonlightHttps.cs` i `MoonlightHttps.cs` mają jedno pytanie HTTPS i siedem kodów `reason`.
- `MoonlightCatalog.cs` ma termin 5 s na komputer, klucze z ostatniego dobrego odczytu w pamięci, czekanie na odczyt magazynu, zapas i wpis `moonlightGameSource`.
- `StoredClient`, `StoreRead.Client` i `StoredComputer.ServerCertificatePem` czekają na czytnik z 3.10.

**Wybory w kodzie:**
- `MoonlightHttps.CreateClient` przyjmuje certyfikat serwera jako bajty DER. Testy spike'a i serwer testowy używają tej samej drogi i tej samej polityki łańcucha.
- `TlsClientStandIn` ma już tylko rolę procesu potomnego. Proces pyta kodem produktu.
- Stare testy katalogu w projekcie Core dostają `FakeMoonlightHttps` z wynikiem `connect`.
- `FakeMoonlightHost` sam szuka katalogu repo, bo projekt App linkuje tylko ten plik.
- W AD-29 doszły same dopiski `[zbudowane, ticket 3.3, 2026-12-26 (auto)]` przy 12 punktach. Część punktów jest zbudowana częściowo i dopisek to mówi.

note 10: czytnik magazynu podaje PEM klienta w `StoreRead.Client` i PEM `srvcert` w `StoredComputer.ServerCertificatePem`, i sam rozbiera `@ByteArray(...)`. Porównanie nazw `certificate` i `key` z raportem sondy należy do 3.10. Czytnik, który zawiśnie (DW-618), daje przy pytaniu HTTPS `timeout` po 5 s.

## Plan Change Log

- 2026-12-27 (auto), decyzja Epic Leada, arch-13 (`eaa15df5`, AD-29 „Cudza gra na Vibepollo”, AD-30): zero po HTTPS z Vibepollo to osobna wartość `noneOwn`, a z Sunshine dalej `none`. Zmienione: wiersz E03-REQ-12 b w macierzy (w `<intent-contract>`, na polecenie tej decyzji) i ryzyko 1. Kod: `RunningGame.cs`, `ServerInfoReply.cs` (`HidesOtherGames`), `IMoonlightHttps.cs`, `MoonlightHttps.cs`, `MoonlightCatalog.cs`; testy `ServerInfoReplyTests` i `MoonlightHttpsCatalogTests`; jedno zdanie w README fixture'ów; `Verify` i zakres w tekście biletu. Czego unikamy: MediaStation mówiłaby, że na komputerze z Vibepollo nic nie działa, gdy działa gra innego urządzenia. KEEP: droga HTTPS, kontener klucza, zapas, log i droga HTTP bez zmian.

- 2026-12-27 (auto), decyzja Ticket Leada 3.3: bramka była trzy razy czerwona na testach Core z limitem czasu (`DW-NEW-3.3-1`), więc naprawa jest w tej gałęzi, tylko w testach. `MediaStation.Core.Tests.csproj` ma `ThreadPoolMinThreads` 100. Czego unikamy: czerwonej bramki z powodu głodu puli wątków. KEEP: asercje, limity i kod produkcyjny bez zmian.

## Review Triage Log

### 2026-12-27 — Review pass
- verdicts: 31 findings — high 0, medium 3, low 19, false 9, maybe-false 0
- findings:
  - `[low]` `[patch]` BH1: klucz publiczny w polu `key` daje `keyStore` zamiast `keyRejected` — `ImportFromPem` przyjmuje klucz publiczny, a dopiero eksport rzuca; `Create` odrzuca teraz PEM bez `PRIVATE KEY`, a test ma przypadek `publicKey`.
  - `[low]` `[patch]` BH2: po nieudanym usunięciu `Dispose` nie próbuje znowu — `Delete` zeruje `_key` przed próbą; `Dispose` sprząta teraz po nazwie, nowy test to sprawdza.
  - `[false]` `[reject]` BH3: wynik HTTP czeka na HTTPS — wiersz E03-REQ-12 i żąda braku wyniku po 4,9 s i zapasu po 5 s, a port daje jedną odpowiedź na komputer (INV-4).
  - `[low]` `[patch]` BH4: komentarz mówi, że zero po HTTPS znaczy brak gry, także dla Vibepollo — komentarz `FromHttpsServerInfo` mówi teraz o cudzej grze; reguły nie zmieniono (AD-29), pytanie idzie do Winstona w `Open`.
  - `[low]` `[patch]` BH5: linia „Odczyt przez HTTPS” w AD-29 ma oba znaczniki — usunięto `[do zbudowania]`, tak jak każe zasada czytania AD-24 do AD-33.
  - `[false]` `[reject]` BH6: brak wskazania na odinstalowanie i nieaktualny DW-611 — build nie ma czytnika, więc produkt nadal nie tworzy kontenera, a DW-611 z właścicielem `epic-instalator` zapisuje brak sprzątania przy odinstalowaniu.
  - `[low]` `[patch]` BH7: żaden test nie łączy się po nazwie hosta — dodano test z adresem `localhost` na obu zestawach.
  - `[low]` `[reject]` BH8: nieznany błąd HTTPS nie ma typu wyjątku w logu — intencja to wyklucza: wpis ma tylko `appId`, `source` i `reason`, a nieznany wyjątek to `connect`.
  - `[medium]` `[patch]` BH9: brak testu, że czekanie na odczyt magazynu kończy się terminem — nowy test `A_read_of_the_store_that_hangs_ends_at_the_limit_with_the_value_of_http`.
  - `[low]` `[reject]` BH10: testy zależą od czasu rzeczywistego — granica 4 s odróżnia zamknięte gniazdo od ok. 5 s .NET, a pauza 200 ms przed asercją o braku wyniku nie może dać fałszywej porażki; naprawa to przebudowa testu.
  - `[low]` `[patch]` BH11: `FakeMoonlightHost.Hold` nie kończy się po `Dispose` — `Dispose` zwalnia teraz odpowiedź.
  - `[low]` `[patch]` EC1: ten sam błąd co BH1 — ta sama poprawka.
  - `[low]` `[patch]` EC2: ten sam błąd co BH2 — ta sama poprawka.
  - `[medium]` `[patch]` VG1: zawieszony odczyt magazynu nie ma testu na terminie 5 s — ten sam nowy test co przy BH9.
  - `[low]` `[patch]` VG2: brak testu, że wpis o drodze jest osobny dla każdego komputera — test dwóch odczytów naraz sprawdza teraz dwa wpisy i brak nowych w następnej rundzie.
  - `[low]` `[patch]` VG3: test końca katalogu przechodzi też bez `_https.Dispose()` — nowy test trzyma dodatkowe połączenie, którego anulowanie nie kończy.
  - `[low]` `[patch]` VG4: ten sam błąd co BH1 — ta sama poprawka.
  - `[low]` `[patch]` VG5: ten sam błąd co BH5 — ta sama poprawka.
  - `[false]` `[reject]` IA1: chip „W grze” nie ma testu Shella w tym diffie — Shell rysuje chip z `computer.game` już od 3.2 (`tileView.ts`, testy `tileView.test.ts` i `Tile.test.tsx`), a intencja wyklucza zmiany Shella.
  - `[low]` `[reject]` IA2: sprzątanie przy starcie sprawdza tylko tekst `CompositionRoot.cs` — tak projekt sprawdza kolejność startu, a zachowanie ma testy właściciela; uruchomienie `CompositionRoot` to start aplikacji, którego build nie robi.
  - `[false]` `[reject]` IA3: koniec aplikacji testuje samo `Dispose` katalogu — `TeardownSequence` zwalnia katalog i nie zmienił się.
  - `[false]` `[reject]` IA4: fixture'y są zmyślone — intencja właśnie tego żąda.
  - `[false]` `[reject]` IA5: klucze pochodzą z `FakeReader` — prawdziwy czytnik należy do 3.10.
  - `[low]` `[reject]` IA6: testy spike'a czytają stałą treść, a nie dwa zestawy — sprawdzają transport TLS, a nie ocenę odpowiedzi; testy katalogu czytają oba zestawy.
  - `[low]` `[reject]` IA7: nowa zła para w czasie żywego kontenera nie daje `keyRejected` — AD-29 ma jeden kontener, użyty klucz jest dobry, a następne połączenie po jego końcu daje `keyRejected`; inna droga wymaga drugiego kontenera.
  - `[low]` `[patch]` IA8: ten sam błąd co BH2 — ta sama poprawka.
  - `[false]` `[reject]` IA9: sprzątanie łapie tylko `CryptographicException` — `CngKey.Exists`, `Open` i `Delete` zgłaszają błędy tym typem, a nazwa kontenera to stała.
  - `[medium]` `[patch]` IA10: ten sam brak co BH9 — ten sam nowy test.
  - `[false]` `[reject]` IA11: brak asercji dla całego zestawu, że nie zostaje kontener — sprawdza to polecenie `certutil` z `## Verification` przed testami i po nich (0 linii).
  - `[false]` `[reject]` IA12: niezgodna para daje teraz `null` zamiast wyjątku — tego wymaga kod `keyRejected` z planu.
  - `[low]` `[patch]` IA13: ten sam błąd co BH5 — ta sama poprawka.

## Design Notes

**Decyzje planu** (2026-12-26 (auto)):
1. **Kolejność:** najpierw HTTP, potem HTTPS na adres, który odpowiedział. HTTPS biegnie zawsze, nie tylko przy zerze (AD-29, „Odrzucone”). Znak `SawRunningGame` dalej uczy się tylko z HTTP.
2. **Port HTTPS** pochodzi z pola `HttpsPort` odpowiedzi HTTP, a bez niego ma wartość 47984. Host ze zmienionym portem bazowym też wtedy działa. Zły port niczego nie zdradza, bo certyfikat serwera musi być równy `srvcert`.
3. **Klucz w pamięci procesu:** katalog trzyma PEM klucza z ostatniego dobrego odczytu. Odczyt magazynu co 20 s nie jest potrzebny. Dobry odczyt bez klucza kasuje go.
4. **Gniazdo ma termin.** Próba na ALDER: po anulowaniu żądania .NET trzyma rozpoczęte uzgadnianie TLS jeszcze ok. 5 s, także po `HttpClient.Dispose`. Połączenie przeżyłoby więc kontener. Własny `ConnectCallback` zamyka gniazdo razem z tokenem terminu, a serwer widzi koniec od razu:

   ```csharp
   await socket.ConnectAsync(context.DnsEndPoint, limit);
   limit.Register(socket.Dispose); // zwolnij rejestrację po żądaniu
   return new NetworkStream(socket, ownsSocket: true);
   ```

5. **Kolejność końca:** zamknij klienta HTTP, oddaj kontener, dopiero potem wyślij odpowiedź portu. Test i Orchestrator widzą wtedy wynik bez kontenera.
6. **Mapowanie:** `serverCertificate` daje znacznik z `RemoteCertificateValidationCallback`, a nie typ wyjątku, bo `AuthenticationException` ma też inne przyczyny. Anulowanie przez termin to `timeout`. Błąd transportu i każdy inny wyjątek to `connect`. Serwer, który odrzuca klienta w TLS, też daje `connect`.
7. **Czekanie na magazyn:** `ReadStore` pamięta trwające zadanie, a część HTTPS czeka na nie w terminie 5 s. Bez tego pierwszy stan po starcie byłby z HTTP przez 20 s, a log miałby fałszywy `noKey`. Czytnik, który zawiśnie (DW-618, bilet 3.10), daje wtedy `timeout` i zapas.
8. **Inny klucz w trakcie połączenia:** połączenie, które zaczyna się przy żywym kontenerze, używa jego klucza. Nowy klucz wchodzi po końcu ostatniego połączenia. To rzadkie i kosztuje jedną rundę na zapasie.
9. **Interfejs `IMoonlightHttps`** istnieje z jednego powodu: projekt testów Core nie jest projektem Windows. Nie dodawaj innych implementacji w `src/`.

**Ryzyka:**
1. **Vibepollo ukrywa cudzą grę.** Rozstrzygnięte 2026-12-27 (auto) przez arch-13: zero po HTTPS z Vibepollo to `noneOwn` (`Plan Change Log`). Opis ryzyka z etapu planu: Wydanie stabilne 2.18.9 i wydania 2.24.22 i 2.24.41 dają po HTTPS 0 każdemu klientowi, który nie uruchomił gry (źródła, odczyt 2026-12-26, bez uruchomienia). AD-29 każe czytać zero po HTTPS jako `none`, i tak robi ten plan. Skutek: gra z innego urządzenia nie daje chipa „W grze”, a stan mówi `none`. Punkt best-effort biletu na UM760 może więc nie przejść. Gra uruchomiona przez Moonlight z tego komputera daje `game`. Zmiana reguły należy do architektury; dotyczy jednej funkcji w `RunningGame.cs`. Punkt idzie do `Open`.
2. Kontener w magazynie użytkownika to stan poza procesem. Chronią go licznik, blokada, sprzątanie przy starcie i test zabicia.
3. Prawdziwy klucz, Windows na UM760 i prawdziwe hosty sprawdzi dopiero akceptacja epiki, po bilecie 3.10.

**Testy, wskazówki z próby** (ALDER, Windows `10.0.26300`, SDK `10.0.402`; kod w `%TEMP%\mediastation-briefs\3.3-plan-probe\`):
- `keyStore`: nazwa kontenera z 600 dodatkowymi znakami daje `CryptographicException` `0x80090027` w `CngKey.Create`. `CngKey.Exists` też wtedy rzuca, a kontener nie powstaje.
- Nieudane usunięcie: plik kontenera otwarty z `FileShare.Read` daje `0x80070020` w `Delete` i w `Create`. Z `FileShare.None` usunięcie się udaje, więc nie używaj tego trybu.
- PEM: pusty tekst, śmieci i `EC PRIVATE KEY` dają `ArgumentException`; EC w PKCS#8 i zły DER dają `CryptographicException`; zły PEM certyfikatu daje `CryptographicException`.
- Sprzątanie bez kontenera trwa poniżej 1 ms, więc nie opóźnia startu.
- Test terminu używa `FakeTimeProvider` i czeka na fakty (zdarzenia serwera) przez `TestWait`, a nie na stały czas.

## Verification

Maszyna planu: ALDER (`$env:COMPUTERNAME` = `ALDER`, płyta i model `B760 Pro RS/D4`). Dev zapisuje maszynę jeszcze raz. Etap planu nie uruchomił testów repo, builda ani bramki.

**Commands** (każda z `NO_COLOR=1`; pełne wyjście `dotnet test` w `%TEMP%\mediastation-briefs\3.3-dev-test-<k>.log`; nazwa każdego czerwonego testu w planie):
- `dotnet build MediaStation.slnx` -- expected: 0 błędów i żadnego nowego ostrzeżenia z plików tego biletu, także `CA1416`.
- `dotnet test --project tests/MediaStation.App.Tests --filter-class "MediaStation.App.Tests.MoonlightHttpsCatalogTests" --filter-class "MediaStation.App.Tests.MoonlightClientKeyTests" --filter-class "MediaStation.App.Tests.MoonlightHttpsSpikeTests"` -- expected: 0 błędów, każdy wiersz macierzy ma test.
- `dotnet test --filter "Category!=Desktop"` -- expected: 0 błędów.
- `certutil -user -key -csp "Microsoft Software Key Storage Provider" | Select-String 'MediaStation'` przed testami i po nich -- expected: brak linii.
- `git diff --stat f029a5dae159b2b287f90eed53ac097ac4cb7a49 -- src/MediaStation.Core/Orchestrator src/MediaStation.Core/Contracts src/MediaStation.Core/Ports web src/MediaStation.App/TeardownSequence.cs` -- expected: pusty wynik.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.3` w tle, z limitem co najmniej 60 min -- expected: ostatnia linia `GATE PASS`.

**Manual checks (if no CLI):**
- Przejrzyj `git diff` testów i fixture'ów: nie ma w nich klucza, certyfikatu, prawdziwej nazwy, adresu ani uuid.
- Przejrzyj `git diff src/MediaStation.App/CompositionRoot.cs`: są tylko dopisane linie i zmienione wywołanie katalogu.

Live (not-applicable: live checks off):
- Na UM760, po bilecie 3.10, z włączonym komputerem z Vibepollo: uruchom grę przez Moonlight z UM760 i wyjdź przez Home; kafelek komputera ma chip „W grze”, a log ma `moonlightGameSource` z `source: https`. `not-applicable`, powód `live checks off`.
- To samo z grą uruchomioną z innego urządzenia: zapisz wynik i wersję Vibepollo (ryzyko 1). `not-applicable`, powód `live checks off`.
- Po odczycie `certutil -user -key -csp "Microsoft Software Key Storage Provider"` na UM760 nie ma `MediaStation.MoonlightClient`. `not-applicable`, powód `live checks off`.

### Merge of master 2026-12-27

- Commit scalenia: `1fef7119` (`git merge --no-edit master`, `master` na `e2ab1eec`, z arch-13 `eaa15df5`).
- Konflikt: tylko AD-29 w `architecture-mediastation.md`, linie „Działająca gra” i „Odczyt przez HTTPS”.
- Rozwiązanie: „Działająca gra” z `master` z dopisanym `[zbudowane, ticket 3.3, 2026-12-26 (auto); droga HTTPS]`; „Odczyt przez HTTPS” z 3.3; przy „Reguła zera po HTTPS” dopisany `[zbudowane, ticket 3.3, 2026-12-27 (auto)]`. Po usunięciu znaczników 3.3 plik jest równy `master`.
- `deferred-work.md` scalił się sam: wpisy `master` bez zmian, doszło 9 linii `DW-NEW-3.3-1`.
- Przed commitem: 0 plików `U`, `git diff --check` bez uwag, 0 znaczników konfliktu.

### Zapis etapu dev 2026-12-27

Maszyna ALDER (`$env:COMPUTERNAME` = `ALDER`, płyta i model `B760 Pro RS/D4`). Pełne wyjścia w `%TEMP%\mediastation-briefs\`. Commit to stan drzewa w czasie biegu. Od decyzji o arch-13 bieg idzie bez `NO_COLOR`.

| Komenda | Kod wyjścia | Commit | Wynik |
|---|---|---|---|
| `dotnet test --project tests/MediaStation.App.Tests` (3 klasy HTTPS), `3.3-dev-test-1.log` | 0 | drzewo `1733cef7` | 89/89 |
| `dotnet build MediaStation.slnx`, `3.3-dev-build-1.log` | 0 | drzewo `1733cef7` | 0 błędów |
| `dotnet test --filter "Category!=Desktop"`, `3.3-dev-test-2.log` | 0 | drzewo `1733cef7` | 7776/7776 |
| `dotnet build MediaStation.slnx`, `3.3-dev-build-2.log` | 0 | `aa152c71` | 0 błędów |
| `dotnet test --filter "Category!=Desktop"`, `3.3-dev-test-3.log` | 2 | `aa152c71` | 3 czerwone z 7785 |
| `dotnet build MediaStation.slnx`, `3.3-dev-build-3.log` | 0 | `95193ed1` | 0 błędów |
| `dotnet test --project tests/MediaStation.App.Tests` (3 klasy HTTPS), `3.3-dev-test-5.log` | 0 | `95193ed1` | 98/98 |
| `dotnet test --filter "Category!=Desktop"`, `3.3-dev-test-4.log` | 2 | `95193ed1` | 2 czerwone z 7785 |
| `dotnet test --project tests/MediaStation.Core.Tests` (`MoonlightCatalogTests`, `MoonlightPrivacyTests`), `3.3-dev-test-6.log` | 0 | `95193ed1` | 36/36 |
| `dotnet build MediaStation.slnx`, `3.3-dev-build-4.log` | 0 | `394978d9` | 0 błędów |
| `dotnet test` (App: 3 klasy HTTPS; Core: `ServerInfoReply`, `MoonlightCatalog`, `Privacy`, `CompositionRoot`), `3.3-dev-test-7.log` | 0 | `394978d9` | 98/98 i 93/93 |
| `dotnet build MediaStation.slnx`, `3.3-dev-build-5.log` | 0 | drzewo `be39ef5c` | 0 błędów, 10 ostrzeżeń |
| `dotnet test --filter "Category!=Desktop"`, `3.3-dev-test-8.log` | 0 | drzewo `be39ef5c` | 7787/7787 |
| `certutil -user -key -csp "Microsoft Software Key Storage Provider"`, przed testami i po nich | 0 linii `MediaStation` | `7295f631`, `be39ef5c` | brak kontenera |
| `git diff --stat f029a5da -- src/MediaStation.Core/Orchestrator src/MediaStation.Core/Contracts src/MediaStation.Core/Ports web src/MediaStation.App/TeardownSequence.cs` | 0 | `394978d9` | pusty |

Czerwone testy w biegach `dotnet test`:
- `aa152c71`: `MoonlightHttpsCatalogTests.A_computer_with_a_host_name_answers_over_https` (oba zestawy; błąd testu z tego biletu, naprawiony w `95193ed1`) i `MoonlightCatalogTests.A_silent_computer_is_no_answer_after_two_seconds_and_three_of_them_take_one_round` (`vibepollo`; `DW-NEW-3.3-1`).
- `95193ed1`: `MoonlightPrivacyTests.No_name_address_or_title_reaches_the_log_or_a_text` i ten sam `A_silent_computer…` (`sunshine`); oba `DW-NEW-3.3-1`.

Pełny build ma ostrzeżenia tylko spoza plików tego biletu, bez `CA1416` z plików biletu.

Ręczne sprawdzenie: w dodanych testach i fixture'ach są tylko zmyślone klucze, `127.0.0.x` i zmyślone uuid; w `CompositionRoot.cs` są tylko dopisane linie i zmienione wywołanie katalogu.

Bramki (`pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.3`; czas obejmuje czekanie na mutex):

| Bramka, log | Commit | Kod wyjścia | Ostatnia linia | Czas | Czerwony krok |
|---|---|---|---|---|---|
| 1 (`NO_COLOR=1`), `3.3-dev-gate-1.log` | `2cd7192d` | 1 | `GATE FAIL` | 2438 s | `dotnet-test` 146,2 s: `A_silent_computer…` (`sunshine`) |
| 2, `3.3-dev-gate-2.log` | `394978d9` | 1 | `GATE FAIL` | 4973 s | `dotnet-test` 141,9 s: `No_name_address_or_title…` |
| 3, `3.3-dev-gate-3.log` | `e1417f4b` | brak (zatrzymana) | `PASS npm-test 17.7 s` | ok. 2977 s | `dotnet-test` 152,3 s: 4 testy |
| 4, `3.3-dev-gate-4.log` | `be39ef5c` | 0 | `GATE PASS` | 4628 s | brak (24 kroki `PASS`, `dotnet-test` 151,9 s) |

Czerwone testy bramki 3: `No_name_address_or_title…`, `MoonlightCatalogTests.A_zero_means_no_game_only_after_the_computer_once_gave_a_game_also_after_a_restart` (`vibepollo`), `MoonlightAppModeLoopTests.A_client_that_ends_with_another_code_leaves_the_tile_in_failed` i `ProgramRunTests.A_program_of_the_list_becomes_a_tile_that_starts_it_and_then_its_next_program`. Etap dev zatrzymał bramkę 3 po czerwonym `dotnet-test`, żeby zwolnić mutex i naprawić przyczynę. Decyzja Ticket Leada, żeby jej nie przerywać, czekała wtedy w kolejce, a etap dev przeczytał ją po zatrzymaniu.

Po poprawce test prywatności trwa 2,1 s (przedtem 7,7–20 s), a testów Core dłuższych niż 10 s jest 8 zamiast 23.

Żywe punkty: `not-applicable`, powód `live checks off`.

### Merge of master 2026-12-27 (2)

Maszyna ALDER (`$env:COMPUTERNAME` = `ALDER`, płyta i model `B760 Pro RS/D4`).

- Commit scalenia: `8a4246ca` (`git merge --no-edit master`, `master` na `fb44277f`, z biletem 2.8).
- Konflikt: tylko `_bmad-output/initiative-mediastation-mvp/deferred-work.md`. Lista plików z konfliktem stoi w `%TEMP%\mediastation-briefs\3.3-dev-2-conflicts.txt`.
- Rozwiązanie: zostały obie strony. Najpierw stoją wpisy `master` (`DW-620`–`DW-623`) bez zmian, po nich `DW-NEW-3.3-1`. Zamknięcie `DW-601` przyszło z `master`.
- `architecture-mediastation.md`, `CompositionRoot.cs` i `MediaStation.Core.Tests.csproj` scaliły się same.
- Przed commitem: 0 plików `U`, `git diff --check` bez uwag, 0 znaczników konfliktu.
- Review (`bmad-review`): nie było, bo żaden plik z konfliktem nie leży poza `_bmad-output/`.
- Pełnej bramki `tools/run-gates.ps1` ta sesja nie uruchomiła. Uruchamia ją Epic Lead.

| Komenda | Kod wyjścia | Commit | Wynik |
|---|---|---|---|
| `dotnet build MediaStation.slnx`, `3.3-dev-2-build-1.log` | 0 | `8a4246ca` | 0 błędów, 19 ostrzeżeń, żadne z plików tego biletu |
| `dotnet test --filter "Category!=Desktop"`, `3.3-dev-2-test-1.log` | 0 | `8a4246ca` | 7864/7864, brak czerwonych testów |
| `dotnet test --project tests/MediaStation.App.Tests` (3 klasy HTTPS), `3.3-dev-2-test-2.log` | 0 | `8a4246ca` | 98/98 |
| `certutil -user -key -csp "Microsoft Software Key Storage Provider"`, przed testami i po nich | 0 | `8a4246ca` | 0 linii `MediaStation`, brak kontenera |
| `git diff --stat master -- src/MediaStation.Core/Orchestrator src/MediaStation.Core/Contracts src/MediaStation.Core/Ports web src/MediaStation.App/TeardownSequence.cs` | 0 | `8a4246ca` | pusty |

Komenda `git diff` z listy wyżej porównuje tu z `master`, a nie z `f029a5da`: od `f029a5da` `master` zmienił te ścieżki. `git diff master -- src/MediaStation.App/CompositionRoot.cs` pokazuje tylko dopisane linie i zmienione wywołanie katalogu.

### Czerwony test edge w bramce merge'a 2026-12-27

Maszyna ALDER (`$env:COMPUTERNAME` = `ALDER`, płyta i model `B760 Pro RS/D4`). Pełne wyjścia w `%TEMP%\mediastation-briefs\`.

- Bramka merge'a na `7151046b` (`3.3-merge-gate.log`): `FAIL npm-test-edge` 346,7 s, 1 czerwony test z 174: `says alive for a real Edge whose socket the client closes with a call in flight`, `socket code 1006` zamiast `1000`, Edge `alive`.
- Przyczyna: klient nie dostał ramki close od Edge. Node zgłasza wtedy 1006. Serwer DevTools w Chromium tylko kolejkuje tę ramkę i od razu usuwa połączenie. `harness.ts` nie leży na tej drodze. Związku z obciążeniem nie odtworzono z prawdziwym Edge (`DW-NEW-3.3-2`).
- Poprawka (decyzja Initiative Leada, 2026-12-27, (auto)): tylko ten test przyjmuje `1000` albo `1006`, bo jego przedmiotem jest `alive`.

| Komenda | Kod wyjścia | Commit | Wynik |
|---|---|---|---|
| `node closecode.mjs` (serwer zastępczy, bez Edge), `3.3-dev-3-test-2.log` | 0 | `7151046b` | ramka close 1000 daje 1000; koniec albo reset TCP bez ramki daje 1006 |
| `npm run typecheck` w `web/`, `3.3-dev-3-test-4.log` | 0 | `7151046b` z poprawką testu | bez błędów |
| `pwsh -NoProfile -File 3.3-dev-3-run.ps1` (czeka na mutex bramki, potem testy edge) | 3 | `7151046b`, potem `4c17c77c` | `gate mutex busy` o 09:30:33; żaden test nie ruszył |

Nie uruchomiono: `npm run contracts`, `npm run build:shell`, `npm run build:page` i `vitest run --config vitest.edge.config.ts page/edge/harness.edge.test.ts`. Mutex trzymała najpierw inna bramka, a od 09:13 bramka `5.1-review`. `npm run typecheck` użył plików wygenerowanych wcześniej w tym worktree. Poprawkę testu sprawdzi dopiero `npm-test-edge` w bramce merge'a.

## Auto Run Result

Status: built

**Co powstało** (maszyna ALDER, 2026-12-27): katalog Moonlight po odpowiedzi HTTP sparowanego komputera pyta go przez HTTPS kluczem klienta Moonlight. Klucz stoi w jednym nazwanym kontenerze tylko na czas połączenia. Po każdym błędzie zostaje wartość z HTTP, a wpis `moonlightGameSource` mówi, którą drogą przyszła wartość i dlaczego. Zero po HTTPS z Vibepollo to `noneOwn`, a z Sunshine to `none` (arch-13). Ten build nie ma czytnika magazynu (bilet 3.10), więc produkt nie otwiera jeszcze żadnego połączenia HTTPS i nie tworzy kontenera.

**Zmienione pliki:**
- `src/MediaStation.App/Hosts/Catalog/`: `MoonlightCatalog.cs` (termin 5 s, klucze z ostatniego dobrego odczytu, zapas, wpis w logu), nowe `IMoonlightHttps.cs`, `MoonlightHttps.cs`, `MoonlightClientKey.cs`, `TransientClientKey.cs` przeniesiony z testów, `IMoonlightStoreReader.cs` (pola klucza i certyfikatu).
- `src/MediaStation.App/CompositionRoot.cs`: sprzątanie kontenera przy starcie i nowe argumenty katalogu.
- `src/MediaStation.Core/Moonlight/`: `RunningGame.cs` (`noneOwn`), `ServerInfoReply.cs` (`HttpsPort`, `HidesOtherGames`).
- Testy: nowe `MoonlightHttpsCatalogTests.cs` i `MoonlightClientKeyTests.cs`, serwer i klient TLS w testach App, poprawki testów Core, `ThreadPoolMinThreads` w projekcie testów Core, sześć zmyślonych fixture'ów HTTPS i ich README.
- Dokumenty: dopiski `[zbudowane, ticket 3.3, …]` w AD-29, zakres i `Verify` w tekście biletu, wpis `DW-NEW-3.3-1`.

**Przegląd** (`thorough`, cztery soczewki, 31 znalezisk: high 0, medium 3, low 19, false 9):
- Poprawione: 17 znalezisk (medium 3, low 14) w 9 grupach: test zawieszonego odczytu magazynu; klucz publiczny daje `keyRejected`; koniec właściciela klucza ponawia usunięcie; komentarz reguły zera; znaczniki w AD-29; test nazwy hosta; koniec atrapy hosta; test wpisu logu na komputer; test końca katalogu.
- Odłożone znaleziska przeglądu: brak. Dwie pozycje `deferred` pochodzą z pracy dev: `DW-NEW-3.3-1` (medium, naprawione w tym bilecie) i limit 2 s dla komputera znanego tylko po nazwie hosta (low).
- Odrzucone:
  - BH3 (false): czekania na HTTPS wymagają wiersz E03-REQ-12 i INV-4.
  - BH6 (false): build nie ma czytnika, więc nie tworzy kontenera; DW-611 zapisuje sprzątanie przy odinstalowaniu.
  - BH8 (low): intencja ogranicza wpis do `appId`, `source` i `reason`.
  - BH10 (low): granice czasu testów nie mogą dać fałszywej porażki, a naprawa to przebudowa testu.
  - IA1 (false): Shell rysuje chip od 3.2 i ma testy; intencja wyklucza zmiany Shella.
  - IA2 (low): kolejność startu projekt sprawdza tekstem `CompositionRoot.cs`; uruchomienie go to start aplikacji.
  - IA3 (false): `TeardownSequence` się nie zmienił i zwalnia katalog.
  - IA4 (false): intencja żąda zmyślonych fixture'ów.
  - IA5 (false): prawdziwy czytnik należy do 3.10.
  - IA6 (low): testy spike'a sprawdzają transport TLS; ocenę odpowiedzi sprawdzają testy katalogu na obu zestawach.
  - IA7 (low): AD-29 ma jeden kontener; inna droga wymaga drugiego.
  - IA9 (false): wywołania `CngKey` zgłaszają `CryptographicException`, a nazwa kontenera jest stała.
  - IA11 (false): brak kontenera sprawdza `certutil` przed testami i po nich.
  - IA12 (false): `null` dla niezgodnej pary wymaga kodu `keyRejected`.
- Dalszy przegląd (`followup_review_recommended`): false. Poprawki przeglądu: medium 3 (jedna grupa, sam test), low 14. Żadne ryzyko nie nazywa niesprawdzonego zachowania. Zmiana `noneOwn` przyszła po przeglądzie (decyzja Epic Leada) i soczewki jej nie czytały; ma testy.

**Weryfikacja:** pełny `dotnet test --filter "Category!=Desktop"` 7787/7787, bramka 4 na `be39ef5c`: `GATE PASS`, kod 0, 4628 s. Bramki 1 i 2 były czerwone na testach z limitem czasu (`DW-NEW-3.3-1`), a bramkę 3 zatrzymał etap dev. Pełny zapis: `## Verification`, „Zapis etapu dev 2026-12-27”.

**Ryzyka, które zostają:**
- Prawdziwy klucz, Windows na UM760 i prawdziwe hosty sprawdzi dopiero akceptacja epiki, po bilecie 3.10.
- Testy z limitem czasu zależą od obciążenia maszyny. `ThreadPoolMinThreads` usuwa głód puli (`DW-NEW-3.3-1`), ale nie pełne obciążenie procesora.
- Zmiana `noneOwn` nie przeszła przez soczewki przeglądu.
