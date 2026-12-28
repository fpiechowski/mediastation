---
title: 'MediaStation czyta prawdziwe komputery z magazynu Moonlight'
type: feature
ticket: '10'
created: '2026-12-28'
status: built
baseline_revision: 'a75f5e711a141bee17cf28f4cc238d8ec9f0f647'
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
  - _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/tickets/story-mediastation-czyta-prawdziwe-komputery-z-magazynu-moonlight.md
  - _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/um760-moonlight-probe-report.json
warnings: []
deferred:
  - summary: >-
      AD-29 does not describe the built behaviour of the store reader and the catalog: the backup read,
      the missing-array rule, the 5 s store limit, the set-aside file name and the one-bad-computer rule.
    evidence: |-
      The reader and the catalog of ticket 3.10 implement these rules, and the plan marks only two existing
      AD-29 rows as built. The brief sends a change of architecture to the Ticket Lead under Open.
    location: >-
      _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-29)
    severity: low
  - summary: >-
      DW-NEW-3.10-1: a lock of the Moonlight memory file that lasts longer than the retries still loses the good memory.
    evidence: |-
      Independent review of 3.10 (plan section Independent review): Load tries 3 times at 100 ms, then gives an empty memory.
    location: >-
      src/MediaStation.App/Hosts/Catalog/MoonlightCatalogFile.cs (Load, Save)
    severity: low
---

<intent-contract>

## Intent

**Traces:** E03-REQ-19, E03-REQ-03, E03-REQ-05, E03-REQ-06, OKR-2, INV-4, INV-5, INV-8

**Problem:** Produkcja nie ma czytnika magazynu Moonlight (`reader: null`). Zakładka Game nie pokazuje więc prawdziwych komputerów ani ich gier.

**Approach:** Nowy czytnik `IMoonlightStoreReader` czyta `HKCU\Software\Moonlight Game Streaming Project\Moonlight` tylko do odczytu i daje komputery, gry i parę klienta. `CompositionRoot` podaje go katalogowi. Bilet zamyka też DW-617 i DW-618, bo oba błędy działają dopiero z czytnikiem.

## Boundaries & Constraints

**Always:**
- INV-4 (granie bez listy hostów), INV-5 i INV-8 (reszta kontraktu MVP). Obowiązuje AD-29 („Źródła”, „Fakty z sondy”, „Pamięć”, „Nieczytelny magazyn”).
- Czytnik otwiera klucze tylko do odczytu, nie używa sieci i nie rzuca wyjątku.
- Nieznany kształt i brak klucza Moonlight to `Unreadable`, nigdy pusta lista `Ok`. Pusta lista `Ok` usuwa wszystkie komputery z pamięci.
- Log ma tylko kody, typy wyjątków i liczby. Nie ma nazwy, adresu, tytułu gry, certyfikatu, klucza ani tekstu wyjątku. Nowe wpisy nie mają też uuid; znany wpis `moonlightGameSource` zostaje ze swoim `appId` (`host-<uuid>`).
- Certyfikat i klucz klienta są tylko w pamięci procesu.
- Fixture ma nazwy i typy wartości z raportu oraz sztuczne wartości. Klucze i certyfikaty testów powstają w czasie biegu.
- Testy rejestru używają prywatnego hive'a (`SetupHive`). Żaden test nie czyta ani nie zmienia prawdziwego klucza Moonlight.
- Testy biegną z filtrem `Category!=Desktop`. `hitl` zostaje `false`.

**Never:**
- Zapis w danych Moonlight i parowanie.
- `Moonlight.exe list --csv`, czytnik gier w produkcji i okładki (3.11). `games: null` zostaje.
- Przypięte gry (3.9). Rozłączanie i kończenie gry (3.7, powstaje równolegle). `host` w logu dawnego wpisu (DW-670).
- Magazyn wersji portable Moonlight.
- Zmiana Core, portu `IMoonlightCatalog`, kontraktów, Shella, `web/`, `apps.json`, `input.json` i `settings.json`.
- Test, który czyta plik z `_bmad-output` (reguła `Filter` w `CiWorkflowTests` daje wtedy czerwień).
- Start aplikacji i Moonlight, żywe checki, sondy (poza `-SelfTest`), konto Netflix.

## I/O & Edge-Case Matrix

„Pusty” znaczy pusty tekst albo puste opakowanie `@ByteArray()`.

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| R1 (E03-REQ-19) | Kształt z raportu | `hosts\size` = 1 `QWord`, puste `manualaddress` i `ipv6address`, `apps\size` = 6 `QWord` | `Ok`, jeden komputer: nazwa z `hostname`, `uuid`, dwa adresy z portami, `Paired`, PEM z `srvcert`, sześć gier z id, nazwą i ukryciem | — |
| R2 (E03-REQ-19) | Licznik `DWord` | `size` jako `DWord` w `hosts` i `apps` | ten sam wynik co R1 | — |
| R3 (E03-REQ-19) | Kodowanie Qt | `@ByteArray(PEM)`, zwykły PEM, `@@NAZWA`, `@String(...)` | PEM bez opakowania; nazwa z jednym `@`; tekst z opakowania | — |
| R4 (E03-REQ-19) | Brak pary | pusty `srvcert` | `Paired = false`, `ServerCertificatePem = null` | — |
| R5 (E03-REQ-19) | Port | brak portu albo 0 przy niepustym adresie | port 47989 | — |
| R6 (E03-REQ-19) | Zły adres | adres, który nie jest nazwą ani IP, albo port ponad 65535 | adres pominięty, komputer zostaje | `warn moonlightStoreAddressSkipped {count}` |
| R7 (E03-REQ-19) | Powtórzony adres | `localaddress` = `remoteaddress`, ten sam port | jeden adres | — |
| R8 (E03-REQ-19) | Bez gier | brak klucza `apps` | komputer z pustą listą; katalog zostawia znane gry | — |
| R9 (E03-REQ-19) | Zły kształt gier | `apps\1\id` jako `String` albo brak `name` | komputer z pustą listą gier, magazyn dalej `Ok` | — |
| R10 (E03-REQ-19) | Para klienta | `certificate` i `key` jako `String` | `Client` z dwoma tekstami PEM, które przyjmuje kod z 3.3 | — |
| R11 (E03-REQ-19) | Bez pary klienta | brak wartości, wartość pusta albo innego typu | `Ok` z komputerami, `Client = null` | HTTPS daje znany kod `noKey` |
| U1 (E03-REQ-03) | Brak Moonlight w rejestrze | brak klucza korzenia | `Unreadable`, `UnknownFormat` | bez wyjątku |
| U2 (E03-REQ-03) | Zły licznik | brak `size`, `size` jako `String` albo ujemny | `Unreadable`, `UnknownFormat` | bez wyjątku |
| U3 (E03-REQ-03) | Zły komputer | brak klucza `hosts\n`; brak, pusta wartość albo zły typ `uuid` lub `hostname`; brak albo zły typ adresu lub `srvcert`; port jako `String` | cały magazyn `Unreadable`, `UnknownFormat` | bez wyjątku |
| U4 (E03-REQ-03) | Brak prawa odczytu | ACL odmawia odczytu klucza | `Unreadable`, `AccessDenied`, bez ponowienia | bez wyjątku |
| U5 (E03-REQ-03) | Inny błąd | `IOException` albo inny wyjątek w każdej próbie (w teście: zamknięty klucz korzenia) | `Unreadable`, `ReadFailed` | bez wyjątku |
| E1 (E03-REQ-19) | Pusta lista | `hosts\size` = 0 | `Ok`, zero komputerów | — |
| E2 (E03-REQ-19) | Świeży Moonlight | jest korzeń, nie ma `hosts` ani `hostsbackup`, pamięć pusta | `Ok`, zero komputerów | — |
| E3 (INV-4) | Zniknęła tablica | jak E2, ale pamięć ma komputery | `Unreadable`, `UnknownFormat`; komputery w pamięci zostają | znany `warn moonlightStoreUnreadable` |
| S1 (E03-REQ-19) | Zapis w toku | `hostsbackup\size` > 0 i częściowe `hosts` | komputery z `hostsbackup`, bez gier | — |
| S2 (E03-REQ-19) | Chwilowo niepełny magazyn | pierwsza próba niepełna, druga pełna | wynik drugiej próby | najwyżej 3 próby co 200 ms |
| M1 (DW-617) | Pamięć chwilowo zablokowana | plik zablokowany w pierwszej próbie `Load` | pamięć z pliku | najwyżej 3 próby co 100 ms, potem `warn` jak dziś |
| M2 (DW-617) | Pamięć z innym `schemaVersion` | dobry odczyt magazynu chce zapisać plik | stary plik leży jako `moonlight-catalog.schema-<n>.json`, a nowy plik jest zapisany | gdy odłożenie się nie uda, zapisu nie ma: `moonlightCatalogWriteFailed`, następny odczyt próbuje znowu |
| T1 (DW-618) | Czytnik zawisł | `Read()` nie wraca przez 5 s | `Unreadable`, `ReadFailed`; następny odczyt działa | `warn moonlightStoreReadFailed {reason: TimeoutException}` |
| T2 (DW-618) | Spóźniony wynik | zawieszony `Read()` wraca po limicie | brak drugiej odpowiedzi, brak zmiany pamięci i kluczy | — |

</intent-contract>

## Code Map

- `src/MediaStation.App/Hosts/Catalog/IMoonlightStoreReader.cs` -- typy `StoredAddress` (`DefaultPort` 47989), `StoredClient`, `StoredComputer`, `StoreRead` i port. Komentarz portu mówi, że nie ma implementacji.
- `src/MediaStation.App/Hosts/Catalog/MoonlightCatalog.cs` -- `ReadStore` uruchamia `Read(cmdId)` w `Task.Run`; `Read` wysyła dokładnie jedną odpowiedź. `KeepKeys` i `Remember` działają tylko po dobrym odczycie. `Remember` usuwa komputery, których nie ma w odczycie, a pusta lista gier zostawia znane gry. `OverHttpsAsync` czeka na `_storeRead` w swoim limicie. Zegar to `_time`.
- `src/MediaStation.App/Hosts/Catalog/MoonlightCatalogFile.cs` -- `Load` (powody `schemaVersion`, `badJson`, `unreadable`) i `Save` (`AtomicFile.WriteAllBytes`, zwraca `false` po błędzie; katalog ma wtedy `_unsaved`).
- `src/MediaStation.App/Hosts/Catalog/MoonlightClientKey.cs`, `TransientClientKey.cs`, `MoonlightHttps.cs` -- odbiorcy PEM. Oczekują certyfikatu i klucza RSA jako czystego tekstu PEM. Nie zmieniaj.
- `src/MediaStation.App/CompositionRoot.cs:614-619` -- wywołanie konstruktora z `reader: null` i komentarz do zmiany. `Load` woła linia 336, przed pierwszym snapshotem.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Moonlight.cs` -- `OnMoonlightStoreRead`, `ReadStore`, `ListState`. Komputer ze znanymi grami ma listę gotową także bez czytnika gier (`NoReader when Known.Games.Count > 0 => Ready`), więc gry z magazynu widać przed 3.11. Tylko do odczytu.
- `src/MediaStation.Core/Orchestrator/Orchestrator.MoonlightProgram.cs:176` -- odczyt magazynu po Home (zbudowany w 3.8). Tylko do odczytu.
- `tests/MediaStation.Core.Tests/OrchestratorMoonlightTests.cs` -- zachowanie Core po odczycie magazynu: miejsce komputerów, wybór użytkownika, nieczytelny magazyn. To dowód dla INV-4 i INV-5; bez zmian, chyba że brakuje przypadku „pierwszy odczyt daje komputery, inne kafelki zostają” (wtedy dodaj go tutaj).
- `src/MediaStation.Core/Moonlight/MoonlightGameList.cs` -- `Accept` odrzuca fałszywy wpis Vibepollo i powtórzenia; katalog już go używa. Czytnik daje gry bez filtra.
- `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs:716-719` -- sprawdza dokładny tekst konstruktora katalogu.
- `tests/MediaStation.Core.Tests/MoonlightCatalogTests.cs` -- testy katalogu i pliku pamięci. `FakeTimeProvider` i `SteppedTime` są w projekcie. `PausingTimeProvider` w `PreferencesStoreTests.cs` to wzór pauzy bez czekania.
- `tests/MediaStation.App.Tests/SetupSandbox.cs` -- `SetupHive.Root`, prywatny hive rejestru.
- `tests/MediaStation.App.Tests/MoonlightHttpsCatalogTests.cs`, `FakeMoonlightHost.cs`, `MoonlightHttpsSpikeTests.cs` (`NewPair`, `NewKey`, `NewContainerName`) -- loopback HTTP i HTTPS, klucze z czasu biegu, `AssertNothingLeaked`.
- `tests/MediaStation.App.Tests/MoonlightProgramPortTests.cs:188-212` -- wzór ACL `Deny` na kluczu rejestru.
- `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj:46-54` -- linki plików katalogu. Nowy czytnik linkuj tylko tu: `MediaStation.Core.Tests` nie ma typów Windows (CA1416).
- E03-REQ-19 „Nazwa produktu” jest już zbudowana: `MoonlightProgramPortTests.The_version_gives_the_state` (`6.2.0.0` → `Found`, `6.2.0`) i `MoonlightProgramTests.Only_the_product_Moonlight_is_Moonlight`. Bez zmiany kodu; dev podaje je jako dowód.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.App/Hosts/Catalog/IMoonlightStoreReader.cs` -- dodaj do `StoreRead` znak `HasList` (domyślnie `true`); `false` znaczy: korzeń jest, tablicy komputerów nie ma. Popraw komentarz portu -- katalog rozróżnia E2 i E3.
- [x] `src/MediaStation.App/Hosts/Catalog/MoonlightStoreReader.cs` (nowy) -- czytnik według wierszy R, U, E i S oraz Design Notes. Konstruktor bierze korzeń rejestru (`RegistryKey`), `ILog` i `TimeProvider` dla pauz -- jedyne miejsce, które zna format.
- [x] `src/MediaStation.App/Hosts/Catalog/MoonlightCatalog.cs` -- wołaj czytnik z limitem 5 s na `_time` (T1, T2). Dla `Ok` bez `HasList` i z niepustą pamięcią daj `Unreadable`/`UnknownFormat` (E3) -- DW-618 i INV-4.
- [x] `src/MediaStation.App/Hosts/Catalog/MoonlightCatalogFile.cs` -- ponawiaj odczyt zablokowanego pliku w `Load`; w `Save` najpierw odłóż plik z innym `schemaVersion` (M1, M2) -- DW-617.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- podaj `new MoonlightStoreReader(Registry.CurrentUser, log, time)` w miejsce `reader: null` i popraw komentarz. Zmień tylko te linie -- start produkcji; plik zmienia też 3.7.
- [x] `tests/fixtures/moonlight/store/hosts.json` (nowy) i `tests/fixtures/moonlight/README.md` -- opis korzenia, `hosts\1` i sześciu gier: nazwa, typ i sztuczna wartość każdej wartości z raportu. Certyfikaty i klucz to znaczniki, które test zamienia na dane z czasu biegu -- E03-REQ-05.
- [x] `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj` -- link nowego czytnika.
- [x] `tests/MediaStation.App.Tests/MoonlightStoreReaderTests.cs` (nowy) -- wiersze R1–R11, U1–U5, E1, E2, S1, S2 na prywatnym hivie. Test „tylko odczyt”: ACL daje tylko prawo odczytu, czytnik daje `Ok`, a zawartość klucza jest ta sama przed odczytem i po nim. Test prywatności logu i `ToString()`. Test fixture: tylko dozwolone sztuczne wartości, brak bloków PEM.
- [x] `tests/MediaStation.App.Tests/MoonlightStoreCatalogTests.cs` (nowy) -- prawdziwy czytnik, `MoonlightCatalog` i komputer z loopbacku: komputer i gry w `MoonlightStoreRead`, potem odpowiedź z `source: https`. W pliku pamięci i w logu nie ma certyfikatu ani klucza. Wiersz E3.
- [x] `tests/MediaStation.Core.Tests/MoonlightCatalogTests.cs` -- wiersze M1, M2 (także nieudane odłożenie), T1 i T2.
- [x] `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs` -- nowy tekst konstruktora z czytnikiem.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- dopisz tylko znacznik `[zbudowane, ticket 3.10, <data> (auto)]` w AD-29: wiersz „komputery” w „Źródła” i „Kolejność” (porównanie `certificate` i `key`). Nie zmieniaj reguł -- wymaga tego bilet.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- zamknij DW-617 i DW-618 z polem `resolution`.
- [x] Ten plan, `## Implementation Notes` -- porównaj raz fixture z raportem (nazwy i typy) i zapisz wynik. Testy nie czytają raportu.

**Acceptance Criteria:**
- E03-REQ-19: WHEN magazyn ma kształt z raportu, the system shall podać Orchestratorowi komputer i jego sześć gier przez port katalogu, bez pytania do sieci.
- E03-REQ-19: WHEN katalog z prawdziwym czytnikiem pyta sparowany komputer, the system shall zapisać w logu `moonlightGameSource` z `source: https`.
- E03-REQ-19: WHEN aplikacja startuje, `CompositionRoot` shall dać katalogowi `MoonlightStoreReader` dla `HKCU`.
- E03-REQ-19: WHEN plik ma `ProductName` = `Moonlight` i wersję `6.2.0.0`, the system shall uznać program za znaleziony i aktualny.
- E03-REQ-03, INV-4: IF magazyn jest nieczytelny, THEN the system shall zachować zapamiętane komputery i wysłać jedną odpowiedź `Unreadable`.
- E03-REQ-06: WHEN użytkownik ma do klucza tylko prawo odczytu, the system shall przeczytać magazyn i zostawić go bez zmian.
- E03-REQ-05: The system shall nie zapisywać w logu nazwy, adresu, tytułu, certyfikatu ani klucza.
- E03-REQ-05: The system shall nie zapisywać certyfikatu ani klucza w `data\`.
- INV-5: WHEN pierwszy odczyt magazynu daje komputery, the system shall zachować wszystkie inne kafelki i ich ustawienia użytkownika.
- INV-8: The system shall zostawić `apps.json`, `input.json` i `settings.json` bez zmian.
- OKR-2: WHEN użytkownik UM760 otwiera zakładkę Game, the system shall pokazać komputery z jego Moonlight (punkt żywy, niżej).

## Implementation Notes

Etap dev na ALDER (płyta `B760 Pro RS/D4`, Windows 11 Home), 2026-12-28.

- **Fixture a raport.** Jedno porównanie (PowerShell, poza testami): 66 wpisów raportu i 66 wpisów fixture według kształtu (`hosts\#`, `apps\#`), nazwa i typ. Różnic nie ma. `certificate` i `key` leżą w korzeniu jako `String`, a czytnik daje z nich czysty PEM, który przyjmuje `TransientClientKey.Create`.
- **Port (auto).** Czytnik przyjmuje port tylko jako `DWord` albo brak wartości. Inny typ to nieznany kształt. `DWord` ujemny albo ponad 65535 to adres pominięty.
- **Kopia (auto).** Gdy jest `hostsbackup` bez licznika większego od 0 i nie ma `hosts`, wynik to `Unreadable`/`UnknownFormat`.
- **Limit 5 s a test z 3.3.** `A_read_of_the_store_that_hangs_ends_at_the_limit_with_the_value_of_http` miał limit pytania w tej samej chwili co nowy limit czytnika. Pytanie zaczyna się teraz 500 ms przed odczytem magazynu. Sens testu i jego asercje zostają.
- **Testy praw.** Hive z pliku odmawia zmiany praw jednego klucza (sprawdzone na ALDER: `UnauthorizedAccessException`). Dwa testy (U4 i „tylko odczyt”) używają więc klucza `HKCU\Software\MediaStation.Tests\<guid>`, jak `MoonlightProgramPortTests`. Żaden test nie dotyka klucza Moonlight.
- **`CompositionRoot`.** Czytnik ma zmienną `moonlightStore` i pełną nazwę `Microsoft.Win32.Registry.CurrentUser`, bez nowego `using`.
- **Pliki.** Nowe: `MoonlightStoreReader.cs`, `MoonlightStoreFixture.cs`, `MoonlightStoreReaderTests.cs`, `MoonlightStoreCatalogTests.cs`, `tests/fixtures/moonlight/store/hosts.json`. Zmienione: pliki z `## Tasks & Acceptance` i `MoonlightHttpsCatalogTests.cs`.

## Plan Change Log

## Review Triage Log

### 2026-12-28 — Review pass
- verdicts: 28 findings — high 0, medium 2, low 21, false 5, maybe-false 0
- findings:
  - `low` `reject` Blind: blokada pliku pamięci dłuższa niż 3 próby, a potem `Save` nadpisuje dobrą pamięć — M1 każe ponowić 3 razy co 100 ms i ostrzec jak dziś; przypadek rzadki, naprawa wymaga nowego stanu.
  - `low` `reject` Blind: luki plików odłożonych (nadpisanie starszego `schema-<n>`, brak logu, brak odczytu, błąd zapisu po przeniesieniu) — nowszy plik zastępuje starszy; przypadek rzadki, naprawa dodaje złożoność.
  - `false` `reject` Blind: nieznane kodowania Qt (`@Invalid`, `@Variant`) przechodzą jako tekst — Moonlight zapisuje te pola jako `QString` albo `QByteArray`; Qt nie pisze dla nich tych form, a pusta tablica to `@ByteArray()`.
  - `low` `reject` Blind: przyczyna `ReadFailed` i `UnknownFormat` nie ma logu — Core loguje `moonlightStoreUnreadable {reason}`; naprawa to więcej niż prosta poprawka.
  - `low` `reject` Blind: odrzucona lista gier nie ma logu — R9 każe dać pustą listę przy magazynie `Ok`; naprawa wymaga licznika przez `GamesOf`.
  - `low` `reject` Blind: zawieszony czytnik zostawia wątek przy każdym odczycie, a log spóźnionego wyniku ginie — zawieszony rejestr jest bardzo rzadki; Design Notes przyjmują taki wątek.
  - `low` `reject` Blind: zmieniony test HTTPS nie pokrywa już kolejności z produkcji — oba wyniki zachowują wartość z HTTP; ściga się tylko powód w logu.
  - `low` `patch` Blind: asercje wycieku mogą nie znaleźć linii PEM ze znakiem `+` (JSON `\u002B`) — poprawione: asercje szukają też formy z `\u002B`.
  - `low` `reject` Blind: stany trwałe (brak klucza, nowy Moonlight) są ponawiane — Design Notes tak każą; najwyżej 400 ms na wątku w tle.
  - `low` `reject` Blind: reguła brakującej tablicy zostawia stare kafelki po resecie Moonlight — wiersz E3 macierzy tego wymaga.
  - `low` `defer` Blind: AD-29 nie opisuje nowych zachowań czytnika i katalogu — brief każe podać zmianę architektury pod `Open`; plan nie zmienia reguł AD-29.
  - `low` `reject` Blind: ostrzeżenie o pominiętym adresie powtarza się przy każdym odczycie — ostrzeżenie nie ma adresu i nie psuje niczego.
  - `medium` `patch` Blind: testy zapisu w trakcie nie mają głównych stanów (brak klucza `hosts`, kopia o rozmiarze 0) — poprawione razem z luką o kopii: S1 to teoria (usunięte `hosts`, usunięte `hosts\size`), nowy `A_backup_of_size_0_leaves_the_array`.
  - `low` `reject` Blind: klucze testów zostawiają ślad `HKCU\Software\MediaStation.Tests` — wzorzec z repozytorium; klucze są tymczasowe.
  - `low` `reject` Edge-case: blokada dłuższa niż próby prowadzi do nadpisania — jak pierwszy wiersz.
  - `low` `reject` Edge-case: istniejący plik odłożony tej samej wersji ginie — jak drugi wiersz.
  - `low` `reject` Edge-case: liczba zawieszonych wątków nie ma granicy — jak szósty wiersz.
  - `medium` `patch` Verification gap: nie ma testu kopii o rozmiarze 0 obok pełnego `hosts` — poprawione: `A_backup_of_size_0_leaves_the_array`.
  - `low` `patch` Verification gap: nie ma testu, że plik bieżącej wersji zostaje pod swoją nazwą — poprawione: `A_memory_file_of_this_schema_version_stays_under_its_name`.
  - `low` `patch` Verification gap: nie ma testu z istniejącym plikiem odłożonym — poprawione: test M2 zapisuje wcześniej plik odłożony.
  - `low` `reject` Intent: punkt OKR-2 na żywo nie ma próby — live checks off (AD-21); sprawdzi go odbiór na UM760.
  - `low` `reject` Intent: U4 i testy tylko do odczytu używają klucza testowego w HKCU, nie `SetupHive` — prywatny hive odmawia praw na klucz (sprawdzone na ALDER); żaden test nie dotyka klucza Moonlight.
  - `low` `reject` Intent: R9 jest szerszy (brak albo inna wartość `hidden` czyści gry) — Design Notes: `hidden` to `true` albo `false`; Qt zapisuje `bool` właśnie tak.
  - `false` `reject` Intent: ponowienia są szersze (każdy nieczytelny wynik poza `AccessDenied`) — Design Notes wymieniają `UnknownFormat`, `ReadFailed` i brak tablicy.
  - `false` `reject` Intent: test E3 nie sprawdza logu `moonlightStoreUnreadable` — to zachowanie Core, które pokrywają istniejące `OrchestratorLoopTests`.
  - `false` `reject` Intent: nic nie pokazuje, że katalog trzyma znane gry (R8) — pokazuje to istniejący `A_list_of_the_store_takes_the_known_covers_and_an_empty_one_keeps_the_games`.
  - `false` `reject` Intent: „nigdy pusta lista `Ok`” trzyma katalog, a nie czytnik — tak ma być: `HasList` rozdziela E2 i E3 w katalogu.
  - `low` `reject` Intent: granica DW-617 (plik dalej zablokowany, potem nadpisany) — jak pierwszy wiersz.

## Design Notes

Decyzje poniżej są `(auto)`, 2026-12-28. Fakty o formacie pochodzą ze źródeł moonlight-qt v6.2.0 i qtbase v6.8.0. Nikt nie sprawdził ich na żywym Moonlight.

- **Kodowanie Qt.** `certificate`, `key` i `srvcert` to `QByteArray`, więc rejestr ma `@ByteArray(-----BEGIN ...)`. Raport podaje dla `certificate` i `key` tylko typ `String`. Kod z 3.3 nie przyjmie PEM z opakowaniem, więc czytnik zawsze je zdejmuje. Jeden dekoder obsługuje każdy tekst:

  ```text
  @ByteArray(abc) -> abc     @String(abc) -> abc
  @@abc           -> @abc    abc          -> abc
  ```
- **Kolejność zapisu Moonlight.** Moonlight zapisuje `hostsbackup` (bez gier), usuwa `hosts`, zapisuje `hosts` z licznikiem na końcu i usuwa `hostsbackup`. Czytnik robi to samo co Moonlight przy starcie: gdy `hostsbackup\size` > 0, czyta kopię. Niepełny odczyt ponawia, bo MediaStation czyta także przy otwartym oknie Moonlight. Ponowienie dotyczy `UnknownFormat`, `ReadFailed` i braku tablicy. Ostatni wynik jest ważny.
- **Jeden zły komputer psuje cały odczyt.** Pominięty komputer zniknąłby z pamięci i z ekranu. `Unreadable` zostawia stary stan i odsłania kafelek Moonlight (INV-4). Zły kształt gier nie psuje odczytu, bo katalog ma znane gry.
- **Ścisłe są tylko pola, których używa MediaStation.** Czytnik nie sprawdza `mac`, `customname`, `nvidiasw` ani dodatkowych wartości i kluczy.
- **Typy.** `GetValue` z `DoNotExpandEnvironmentNames` daje `string`, `int` albo `long`. `hidden` to tekst `true` albo `false`; inna wartość to zły kształt gier. `id` gry i port to `int` (`DWord`).
- **Limit czytnika.** Katalog czeka 5 s i idzie dalej. Zawieszony wątek czytnika zostaje, bo odczytu rejestru nie da się przerwać. Limit obejmuje sam `Read()`, przed `KeepKeys` i `Remember`, więc spóźniony wynik niczego nie zmienia.
- **Hive testu.** Znacznik w fixture ma postać `{{clientCertificate}}`, `{{clientKey}}` i `{{serverCertificate}}`. Adresy to `127.0.0.1` i adresy z zakresów dokumentacyjnych, nazwa to `TEST-PC-1`, gry to `TEST-GAME-<n>`, uuid to `00000000-0000-4000-8000-00000000000<n>`.

## Verification

Przebieg testów trzyma mutex `Local\MediaStation.Gate`, w jednym procesie PowerShell w tle, z limitem 90 min. Przed nim sprawdź `list_queued_prompts` i `C:\Users\fpiec\mediastation\.leads\gate-priority.md`. Pełny wynik zapisz do logu, który podaje brief. Pełna bramka biegnie tylko przy scaleniu i w CI.

**Commands:**
- `dotnet test --filter "Category!=Desktop"` -- expected: kod 0; zielone `MoonlightStoreReaderTests`, `MoonlightStoreCatalogTests`, `MoonlightCatalogTests`, `MoonlightCatalogGamesTests`, `MoonlightHttpsCatalogTests`, `MoonlightProgramPortTests`, `MoonlightProgramTests`, `MoonlightPrivacyTests`, `OrchestratorMoonlightTests`, `CompositionRootStartupOrderTests` i `CiWorkflowTests`.
- `git diff --name-only <baza> HEAD -- apps.json input.json settings.json src/MediaStation.Core web tools` -- expected: pusty wynik.

**Wyniki etapu dev** (ALDER, 2026-12-28; `%TEMP%\mediastation-briefs\`):

- `dotnet build tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj -p:SkipWebBuild=true` i to samo dla `MediaStation.Core.Tests` -- kod 0, na drzewie przed commitem `dd3cedf8`.
- `dotnet test --project <App.Tests> -p:SkipWebBuild=true --filter "FullyQualifiedName~Moonlight"` i Core z `~Moonlight|~CompositionRoot|~CiWorkflow` (`3.10-dev-targeted.log`, przed commitem) -- App kod 2, Core kod 0 (846/846). Czerwone w App: `With_only_the_right_to_read_the_store_is_read_and_stays_as_it_was` (błąd listy praw w teście) i dwa razy `A_read_of_the_store_that_hangs_ends_at_the_limit_with_the_value_of_http` (Implementation Notes, „Limit 5 s”). Po poprawce testów ten sam przebieg App: kod 0 (190/190).
- `dotnet test --filter "Category!=Desktop"` -- kod 0, 9094/9094, 0 pominiętych, commit `dd3cedf86076d6e24d3b4a5c195a0f769fc531c7` (`3.10-dev-test-1.log`).
- `git diff --name-only 34e5d716 HEAD -- apps.json input.json settings.json src/MediaStation.Core web tools` -- kod 0, pusty wynik, commit `dd3cedf8`.
- Po poprawkach z przeglądu (testy w `c08b519c`, wpis przeglądu w `fd91f070`): `dotnet test --filter "Category!=Desktop"` -- kod 0, 9097/9097, 0 pominiętych, commit `fd91f07038cd392506dae7daef9ebf1615f4f850` (`3.10-dev-test-2.log`).
- Ten sam `git diff --name-only 34e5d716 HEAD -- ...` -- kod 0, pusty wynik, commit `fd91f070`.

**Live (not-applicable: live checks off):**
- Start MediaStation na UM760: komputery z Moonlight stoją na zakładce Game, a ekran komputera pokazuje jego gry. Best-effort, przy odbiorze epiki.
- Log na UM760 ma `moonlightGameSource` z `source: https` dla komputera z Vibepollo. Best-effort, przy odbiorze epiki.
- Gra uruchomiona z UM760 i rozłączona daje chip „W grze”. Best-effort, przy odbiorze epiki.
- Chwila zapisu: w sekcji Moonlight wybierz „Dodaj komputer” i „Otwórz Moonlight”, dodaj komputer i naciśnij Home przy otwartym oknie. Komputer jest na liście. Potem zamknij okno i sprawdź listę jeszcze raz. Gdy komputer pojawia się dopiero po zamknięciu, wynik idzie do Initiative Leada, a AD-29 zmienia Winston.
- Nazwa po zmianie w Moonlight i znak pary: lista pokazuje nową nazwę, a komputer bez pary ma stan niesparowany. Best-effort, przy odbiorze epiki.

## Auto Run Result

Status: built

Etap dev na ALDER (płyta `B760 Pro RS/D4`, Windows 11 Home), 2026-12-28. Plan powstał z odczytu kodu, raportu sondy i publicznych źródeł Moonlight i Qt.

**Zmiana.** MediaStation czyta komputery i gry z prawdziwego magazynu Moonlight w rejestrze (`HKCU`). Zmiana zamyka DW-617 i DW-618. Commity: `dd3cedf8` (kod i testy), `c08b519c` (testy po przeglądzie), `fd91f070` (wpis przeglądu) i commit z tym wynikiem.

**Pliki.**
- `src/MediaStation.App/Hosts/Catalog/MoonlightStoreReader.cs` -- nowy czytnik magazynu.
- `src/MediaStation.App/Hosts/Catalog/IMoonlightStoreReader.cs` -- `StoreRead.HasList`.
- `src/MediaStation.App/Hosts/Catalog/MoonlightCatalog.cs` -- limit 5 s na odczyt magazynu; brak tablicy i same złe komputery dają `Unreadable`.
- `src/MediaStation.App/Hosts/Catalog/MoonlightCatalogFile.cs` -- ponowienie odczytu pamięci i plik odłożony innej wersji schematu.
- `src/MediaStation.App/CompositionRoot.cs` -- aplikacja daje katalogowi czytnik.
- `tests/MediaStation.App.Tests/MoonlightStoreReaderTests.cs`, `MoonlightStoreCatalogTests.cs`, `MoonlightStoreFixture.cs`, `tests/fixtures/moonlight/store/hosts.json`, `README.md` i csproj -- testy i fixture.
- `tests/MediaStation.App.Tests/MoonlightHttpsCatalogTests.cs`, `tests/MediaStation.Core.Tests/MoonlightCatalogTests.cs`, `CompositionRootStartupOrderTests.cs` -- zmienione i nowe testy.
- `architecture-mediastation.md` -- dwa znaki `[zbudowane]` w AD-29; `deferred-work.md` -- DW-617 i DW-618 `done`.

**Przegląd** (cztery soczewki, 28 znalezisk; wiersze w `## Review Triage Log`).
- Poprawione: medium 1 wpis (testy stanów zapisu w trakcie, w tym kopia o rozmiarze 0), low 3 wpisy (forma `\u002B` w asercjach wycieku; test pliku bieżącej wersji; test z istniejącym plikiem odłożonym). Kod produkcyjny bez zmian.
- Odłożone: 1 wpis low (AD-29 nie opisuje nowych zachowań).
- Odrzucone jako `false` (5): kodowania `@Invalid`/`@Variant` (Qt nie pisze ich dla tych pól); szersze ponowienia (tak mówią Design Notes); brak asercji logu w E3 (pokrywają `OrchestratorLoopTests`); R8 bez testu (test istnieje); „pusta lista `Ok`” w katalogu, a nie w czytniku (tak ma być).
- Odrzucone jako `low`: blokada pliku pamięci dłuższa niż próby, a potem nadpisanie (3 znaleziska; rzadkie, naprawa wymaga nowego stanu); luki plików odłożonych (2; rzadkie, naprawa dodaje złożoność); brak logu przyczyny i odrzuconych gier (2; to więcej niż prosta poprawka, a Core loguje stan magazynu); wątki zawieszonego czytnika (2; bardzo rzadkie, przyjęte w Design Notes); kolejność z produkcji w teście HTTPS (wartość z HTTP zostaje); ponawianie stanów trwałych (najwyżej 400 ms w tle); stare kafelki po resecie Moonlight (wymaga tego E3); powtarzane ostrzeżenie o adresie (bez danych, bez szkody); ślad kluczy testów w `HKCU` (wzorzec z repozytorium); brak próby na żywo (live checks off); klucz w `HKCU` zamiast `SetupHive` (hive odmawia praw na klucz); ścisłe `hidden` (tak pisze Qt).

**Dalszy przegląd:** `followup_review_recommended: true`. Liczby poprawek same dają `false` (medium 1, low 3, high 0). Powód to zachowanie zmienionego kodu, którego nie uruchamia żaden test, self-test ani symulator: start aplikacji w `CompositionRoot.StartRun` daje czytnikowi `Registry.CurrentUser`, a katalog czyta wtedy prawdziwy magazyn Moonlight. To okablowanie sprawdza tylko kompilator i test tekstu źródła.

**Weryfikacja.** `dotnet test --filter "Category!=Desktop"`: kod 0, 9097/9097, commit `fd91f070`. Diff chronionych ścieżek od `34e5d716`: pusty. Pełnej bramki etap dev nie uruchamia. Pozycje live: `not-applicable`, powód `live checks off`.

**Ryzyka.**
- Nikt nie sprawdził czytnika na żywym Moonlight: kodowanie Qt, kształt wartości i chwila zapisu pochodzą ze źródeł i z raportu sondy. Gdy jeden komputer nie ma ścisłego pola (na przykład `srvcert`), cały odczyt jest `Unreadable`, a ekran zachowuje stary stan i pokazuje kafelek Moonlight.
- Start aplikacji z czytnikiem nie biegł w żadnej próbie (wyżej).
- Testy U4 i tylko-do-odczytu używają klucza testowego w `HKCU\Software\MediaStation.Tests`, a nie prywatnego hive'a.
- Zmieniłem jeden test z 3.3 (`A_read_of_the_store_that_hangs_ends_at_the_limit_with_the_value_of_http`), bo nowy limit 5 s trafiał w tę samą chwilę zegara co limit pytania.

## Independent review

Przegląd `bmad-review` na ALDER (płyta `B760 Pro RS/D4`, Windows 11 Home), 2026-12-28, na diffie `34e5d716..695a4983`. Soczewki: adversarial (14 znalezisk), edge-case-hunter (8), verification-gap (5). Razem 27: 11 `patch`, 2 `defer`, 14 `reject`. Soczewki wzięły diff same z gita, bo błąd w moim poleceniu nie utworzył pliku diffu. Commity były te same; edge-case-hunter czytał tylko `src` i `tests`.

**Sprawdzone u źródła.** `NvComputer::serialize` w moonlight-qt v6.2.0 zawsze zapisuje każde ścisłe pole: `hostname`, `uuid`, cztery adresy, cztery porty i `srvcert`. Zapis w `computermanager.cpp` ma kolejność, którą opisują Design Notes. Brak `srvcert` jest więc możliwy tylko w uszkodzonym albo bardzo starym magazynie. To dowód ze źródeł, a nie z żywego Moonlight.

**Poprawione (`patch`):**
- Adversarial 4, Edge-case 3 — log nie mówił, która część formatu zawiodła. Czytnik zapisuje teraz `moonlightStoreUnknownShape {part}` (stała nazwa części, na przykład `srvcert`), `moonlightStoreReadFailed {reason}` (typ wyjątku) i `moonlightStoreGamesIgnored {count}`. Etap dev odrzucił to jako większą zmianę. Pierwszy żywy odczyt jest jednak dopiero przy odbiorze, a bez tego wpisu przyczyny trzeba szukać w kluczu rejestru, który ma klucz prywatny.
- Adversarial 5 (część), Gap 1 — żaden test nie trzymał prawdziwej ścieżki klucza, bo fixture używa stałej czytnika. Nowy test `The_store_is_the_key_of_moonlight`.
- Adversarial 6 (część), Gap 2 — żaden test nie czytał dwóch dobrych komputerów. Nowy test `Two_computers_come_in_their_order_each_with_its_own_values`; drugi komputer nie ma pary.
- Gap 3 — kopia bez licznika obok dobrego `hosts`. Nowy test `A_backup_with_no_size_leaves_the_array`.
- Gap 4 — adres IPv6 bez testu pytania. Nowy test `A_computer_answers_at_its_ipv6_address` (tylko HTTP; HTTPS buduje adres tym samym `UriBuilder`).
- Gap 5 — testy INV-5 odpowiadały `NoReader`, a produkcja ma teraz czytnik. `MoonlightHomeRegressionTests` odpowiada `Ok` z pustą listą.
- Adversarial 14 — komentarz mówił, że tekst z zerem przychodzi jako `@String(`. Qt zapisuje go jako wartość binarną. Poprawiony komentarz; obsługa `@String(` zostaje (wiersz R3).
- Edge-case 8 — komentarz `Save` nie mówił, że plik odłożony zostaje pod nową nazwą także po nieudanym zapisie. Poprawiony komentarz. Bieżąca wersja i tak nie czyta tego pliku.

**Odłożone (`defer`):**
- Adversarial 11 i Edge-case 1 — blokada pliku pamięci dłuższa niż próby: `DW-NEW-3.10-1` (low, `backlog`).

**Odrzucone (`reject`):**
- Adversarial 1, Edge-case 2 — Moonlight, którego nikt nie uruchomił, daje `Unreadable`. Tak każą wiersz U1 i sekcja „Always”. Kafelek Moonlight jest wtedy widoczny, więc użytkownik ma drogę do pierwszego startu. Zmiana reguły należy do specyfikacji; pytanie jest pod `Open` w handoffie.
- Adversarial 2 — jeden zły komputer psuje cały odczyt. Tak każą wiersz U3 i Design Notes, a Moonlight 6.2.0 zawsze zapisuje te pola (wyżej). Nowy wpis w logu poda nazwę pola.
- Adversarial 3 — pusty `uuid` psuje cały odczyt. Tak każe wiersz U3.
- Adversarial 5 (reszta) — start w `CompositionRoot.StartRun` dalej nie biegnie w teście. Test startu czytałby prawdziwy klucz Moonlight, a tego zabraniają granice planu. Okablowanie pokrywają test tekstu źródła, test ścieżki klucza i `MoonlightStoreCatalogTests`. Resztę sprawdza odbiór na UM760.
- Adversarial 6 (reszta) — fixture z prawdziwego `QSettings` wymaga Qt, którego repozytorium nie ma. Kształt pochodzi z raportu sondy.
- Adversarial 7 — `srvcert` zostaje po cofnięciu pary na komputerze. AD-29 wybiera ten znak pary. Gdy HTTPS zawiedzie, zostaje wartość z HTTP, a log ma `source: http` z powodem.
- Adversarial 8 — zdalny adres może być publiczny. Moonlight pyta te same adresy, a AD-29 każe brać adresy z magazynu. Pytanie nie ma danych użytkownika, a odpowiedź innego komputera jest odrzucana po `uniqueid`.
- Adversarial 9, Edge-case 6 — zawieszone odczyty zostawiają wątki. Design Notes to przyjmują; zawieszony rejestr jest bardzo rzadki.
- Adversarial 10 — odczyt magazynu nie kończy się przy zamknięciu. Proces kończy się zaraz potem, a zapis pliku jest atomowy.
- Adversarial 12 — powtarzane ostrzeżenie o adresie. Magazyn jest czytany po zdarzeniach (na przykład start, koniec Moonlight, powrót z jego okna), a nie w rundzie co 20 s, więc log się nie zapełnia.
- Adversarial 13 — ślad kluczy testów w `HKCU`. To wzorzec z repozytorium; każdy test usuwa swój klucz.
- Edge-case 4 — nowy komputer z `hostsbackup` nie ma gier do następnego odczytu. Tak każe wiersz S1, a chwila zapisu jest krótka.
- Edge-case 5 — po resecie Moonlight zostają stare kafelki. Tak każe wiersz E3.
- Edge-case 7 — opis commita `dd3cedf8` mówi, że zablokowany plik nie ginie. Historii nie zmieniamy; resztę problemu opisuje `DW-NEW-3.10-1`.

**Weryfikacja po poprawkach** (ALDER, 2026-12-28):
- `dotnet test --filter "Category!=Desktop"` -- kod 0, 9101/9101, 0 czerwonych, 0 pominiętych, commit `8b9f30438460ec5020ada0e32c55489830c557a3` (`%TEMP%\mediastation-briefs\3.10-review-test-1.log`). Późniejsze commity zmieniają tylko `_bmad-output/`.
- `git diff --name-only 34e5d716 HEAD -- apps.json input.json settings.json src/MediaStation.Core web tools` -- kod 0, pusty wynik.
- Pięć pozycji live z `## Verification`: `not-applicable`, powód `live checks off`.
- Pełnej bramki przegląd nie uruchamia; biegnie przy scaleniu.
