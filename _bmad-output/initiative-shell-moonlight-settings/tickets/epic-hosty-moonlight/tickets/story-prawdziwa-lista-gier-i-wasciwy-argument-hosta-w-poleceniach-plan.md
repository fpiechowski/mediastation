---
title: 'Prawdziwa lista gier i właściwy argument hosta w poleceniach klienta'
type: feature
ticket: '11'
created: '2026-12-28'
status: built
baseline_revision: '2b14c43d56e8f1521146db5c5a5f00e3951d28c5'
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
  - _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/tickets/story-prawdziwa-lista-gier-i-wasciwy-argument-hosta-w-poleceniach.md
  - _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/um760-moonlight-probe-report.json
warnings: []
deferred:
  - summary: >-
      Nowa gra z tytułem spoza strony kodowej ANSI ma `?` w nazwie, stoi na początku siatki i nie startuje do następnego odczytu magazynu (DW-NEW-3.11-1).
    evidence: |-
      `list --csv` gubi znaki spoza ANSI, a `MoonlightCatalog.Merged` odzyskuje tytuł tylko dla znanej gry. Źródło `list --csv` ustala AD-29.
    location: >-
      src/MediaStation.App/Hosts/Catalog/MoonlightCatalog.cs (KeepGames, Merged)
    severity: medium
  - summary: >-
      Otwarcie ekranu komputera bez znanego stanu może obudzić uśpiony komputer (DW-NEW-3.11-2).
    evidence: |-
      `ComputerSeeker` klienta 6.2.0 wysyła Wake-on-LAN do znanego komputera, a `PlanGames` pyta o gry także wtedy, gdy `Answered` to `null`.
    location: >-
      src/MediaStation.Core/Orchestrator/Orchestrator.Moonlight.cs (PlanGames)
    severity: medium
  - summary: >-
      Następna wersja klienta podwaja cudzysłów w tytule i pobiera mniej okładek w czasie `list` (DW-NEW-3.11-3).
    evidence: |-
      Gałąź `master` moonlight-qt: `printAppCSV` podwaja cudzysłów, a `BoxArtManager` porzuca czekające pobrania przy końcu procesu.
    location: >-
      src/MediaStation.App/Hosts/Catalog/MoonlightListCsv.cs (RowOf), MoonlightCatalog.cs (Merged)
    severity: medium
---

<intent-contract>

## Intent

**Traces:** E03-REQ-20, E03-REQ-21, OKR-2, INV-4, INV-8

**Problem:** Produkcja nie ma czytnika gier (`games: null`). Ekran komputera pokazuje więc tylko gry z magazynu, bez okładek, i nie pyta komputera o nową listę.

**Approach:** Nowy czytnik `IMoonlightGamesReader` uruchamia `Moonlight.exe list <uuid> --csv`, czyta wynik i okładki z dysku, a `CompositionRoot` podaje go katalogowi. Katalog łączy listę ze znanymi grami, bo `list` nie podaje ukrycia, kolejności Moonlight ani znaków spoza ANSI. Bilet zamyka DW-637 i DW-638.

## Boundaries & Constraints

**Always:**
- INV-4 (granie bez listy hostów) i INV-8 (reszta kontraktu MVP). Obowiązuje AD-29 („Źródła”, „Tolerancja CSV”, „Argument hosta”, „Pamięć”).
- `list`, `stream`, `quit` i adopcja dostają ten sam tekst: uuid małymi literami, czyli `hostId` bez `host-`.
- Każde pytanie o gry daje dokładnie jedną odpowiedź. Lista i okładki mają razem 30 s. Po terminie i przy zamknięciu MediaStation proces `list` ginie.
- Log i `ToString()` mają tylko kody, liczby, typ wyjątku i `appId`. Nie mają nazwy komputera, adresu, tytułu gry, ścieżki, linii CSV ani tekstu z `stderr`.
- MediaStation niczego nie zapisuje w danych Moonlight. Okładkę tylko czyta i zapisuje kopię w `data\images\`.
- Fixture'y mają tylko sztuczne nazwy (`TEST-GAME-<n>`), uuid `00000000-0000-4000-8000-00000000000<n>` i sztuczne ścieżki (E03-REQ-05).
- Testy biegną z filtrem `Category!=Desktop`. `hitl` zostaje `false`.

**Never:**
- Zmiana `src/MediaStation.Core`, kontraktów, `web/`, `apps.json`, `input.json` i `settings.json`. Dawny wpis w `apps.json` zachowuje swój `host`.
- Przypięte gry (3.9, powstaje równolegle). W `CompositionRoot` i `MoonlightCatalog` zmień tylko linie potrzebne temu biletowi.
- `quit` z nazwą albo adresem. To droga zapasowa z AD-29, gdy odbiór na UM760 pokaże, że `quit` nie przyjmuje uuid.
- Leniwe ładowanie obrazków w siatce. Wynik z odbioru na UM760 decyduje o nim (DW-638).
- Pobieranie okładek z sieci, czytanie pamięci okładek Moonlight poza ścieżką z `Boxart URL` i usuwanie plików z `data\images\`.
- Zmiana reguł AD-29. Dopisz tylko znaczniki `[zbudowane, …]`.
- Test, który czyta plik z `_bmad-output`.
- Start aplikacji i Moonlight, żywe checki, sondy (poza `-SelfTest`), konto Netflix.

## I/O & Edge-Case Matrix

„Znana” znaczy: jest w pamięci katalogu (z magazynu albo z ostatniego odczytu).

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| L1 (E03-REQ-20) | Kształt z raportu | nagłówek ze spacjami, sześć wierszy, kod 0 | `Ok`, sześć gier z id, tytułem i okładką | — |
| L2 (E03-REQ-20) | Kolumny | inna kolejność kolumn, `Name` w środku, nieznana kolumna | te same gry | — |
| L3 (E03-REQ-20) | Cudzysłów i przecinek | `"A "B", C",7,true,false,false,false,"file:///…"` | tytuł `A "B", C` | — |
| L4 (E03-REQ-20) | Bajty ANSI | strona 1250, polskie litery w tytule i w `Boxart URL` | tytuł bez zmian, okładka przeczytana | — |
| L5 (E03-REQ-20) | Zły wiersz | wiersz bez id, z tekstem w `ID` albo bez zamknięcia tytułu, między dobrymi | reszta listy zostaje | `warn moonlightListRowsSkipped {appId, count}` |
| L6 (E03-REQ-20) | Zła odpowiedź | kod różny od 0; puste wyjście; brak kolumny `Name` albo `ID`; wiersze są, ale żaden nie jest dobry | `Failed`; pamięć i siatka zostają | `warn moonlightGamesReadFailed` z `reason` `exitCode` (i polem `exitCode`), `empty`, `noHeader` albo `noRow` |
| L7 (E03-REQ-20) | Zero gier | sam nagłówek, kod 0 | `Ok` z pustą listą | — |
| L8 (E03-REQ-20) | Termin | `list` nie kończy się przez 30 s | `Failed`; drzewo procesu zabite | `reason: timeout` |
| L9 (E03-REQ-20) | Brak programu | pliku nie ma albo start się nie udał | `Failed` | `reason` `clientNotFound` albo typ wyjątku |
| C1 (E03-REQ-20) | Okładka z dysku | `file:///C:/…/a b/1001.png` i ta sama ścieżka z `%20` | plik w `data\images\` | — |
| C2 (DW-637) | Brak pliku | `qrc:/res/no_app_image.png`; brak pliku; adres `http:`; ścieżka UNC; dalej gry z okładkami | gra bez okładki, a znana okładka zostaje; następne gry mają okładki | `info moonlightCoversMissing {appId, count}` |
| C3 (DW-638) | Zła treść | strona błędu; plik większy niż 10 MB (10 × 1024 × 1024 bajtów); zero bajtów | brak zapisu; znana okładka zostaje | jak C2 |
| C4 (DW-638) | Granica | PNG i JPEG, PNG o rozmiarze dokładnie 10 MB | zapis | — |
| C5 (E03-REQ-20) | Drugi odczyt | ta sama lista z tymi samymi plikami | zero plików dodanych i usuniętych | `moonlightCoversSaved` z `averageBytes` jest raz, po pierwszym odczycie |
| M1 (E03-REQ-20) | Ukryta gra | `Hidden` w CSV to `false`, znana gra jest ukryta | gra ukryta | — |
| M2 (E03-REQ-20) | Odkryta gra | po M1 magazyn podaje grę jako widoczną, potem nowa lista | gra widoczna | — |
| M3 (E03-REQ-20) | Tytuł spoza ANSI | znany tytuł z U+200B, w CSV `?` w tym miejscu | zostaje znany tytuł | — |
| M4 (E03-REQ-20) | Zmieniony tytuł | znany tytuł inny także po zamianie na ANSI | tytuł z listy | — |
| M5 (E03-REQ-20) | Kolejność | lista w kolejności hosta, inna niż według nazwy | kolejność jak w Moonlight: według tytułu małymi literami, stabilnie | — |
| F1 (E03-REQ-20) | Zapas z magazynu | w pamięci lista z ostatniego odczytu, magazyn podał inne gry, `list` zawodzi | na ekranie i w pamięci gry z magazynu | `reason` jak w L6 |
| F2 (E03-REQ-20) | Zapas bez magazynu | jak F1, ale magazyn nie podał gier | gry z ostatniego odczytu | jak F1 |
| D1 (E03-REQ-21) | Odmowa Vibepollo | CSV z jednym wierszem o id `114514` | `Denied`, pamięć zostaje | — |

</intent-contract>

## Code Map

- `src/MediaStation.App/Hosts/Catalog/IMoonlightGamesReader.cs` -- `ListedGame(Id, Title, Hidden, Cover)` i port. Komentarz portu mówi, że nie ma implementacji.
- `src/MediaStation.App/Hosts/Catalog/MoonlightCatalog.cs` -- `ReadGamesAsync` (termin `GamesTimeout`, jedna odpowiedź, zapis okładek, `moonlightCoversSaved`, `moonlightGamesReadFailed`), `CoverOfAsync`, `KeepGames`, `CoversOf`. `reader.ReadAsync(computer.Uuid, …)` podaje dziś uuid w pisowni magazynu. `GamesOfStore` w `Remember` już daje magazynowi pierwszeństwo przed ostatnią listą i zachowuje okładki, więc F1 i F2 nie potrzebują nowego kodu.
- `src/MediaStation.App/Hosts/Catalog/MoonlightCovers.cs` -- `Save` zapisuje każdą niepustą treść. Nazwa pliku to skrót treści (`ProgramImages.Save`).
- `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` -- `ResolveExecutable`, `MoonlightLaunch`, `BuildQuitLaunch`, `BuildQuitArguments`, `Apply` (folder roboczy i usunięcie `MEDIASTATION_*`): wzór dla `list`. `ClientsOf` już pomija proces `list` (jeden klient, 3.12). `IsStreamOf` porównuje cały uuid i cały tytuł.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` -- `stream`, `quit` i `AdoptGame` już używają uuid z Core. Bez zmian.
- `src/MediaStation.App/Hosts/SystemHostProcess.cs` -- nie ma wyjścia procesu. Nie rozszerzaj `IHostProcess`; `IgnoreRefusal` nadaje się do zabicia drzewa.
- `src/MediaStation.App/CompositionRoot.cs` -- linia 474 `moonlightExe` (skuteczna ścieżka z 3.8), linia 620 konstruktor katalogu z `games: null`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Moonlight.cs` -- tylko do odczytu. `PlanGames` nie prosi o gry, gdy Moonlight brakuje albo jest starszy niż 6.2.0, a komputer jest wyłączony. `Failed` z zapamiętanymi grami zostawia siatkę, a błąd stoi w linii pod nazwą (`ComputerScreen.tsx`, EXPERIENCE „Błąd odczytu”).
- `src/MediaStation.Core/Orchestrator/Orchestrator.MoonlightSession.cs:343,371` i `Orchestrator.MoonlightEnd.cs:88` -- uuid dla `stream`, adopcji i `quit`: `hostId` bez `IdPrefix`. Tylko do odczytu.
- `tests/MediaStation.Core.Tests/MoonlightCatalogGamesTests.cs` -- `Listed` daje jako okładkę tekst ASCII; po C3 test musi dać sygnaturę PNG. Wartość średniego rozmiaru w `The_new_covers_give_one_log_entry…` też się zmieni.
- `tests/MediaStation.Core.Tests/MoonlightPrivacyTests.cs` -- jego czytnik gier też musi dać PNG, bo test oczekuje `moonlightCoversSaved`.
- `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs:716-722` -- dokładny tekst konstruktora katalogu.
- `tests/MediaStation.Core.Tests/FakeMoonlightHost.cs` (`Fixture`) i `tests/fixtures/moonlight/README.md` -- wzór zestawów `sunshine` i `vibepollo`.
- `tests/MediaStation.App.Tests/NativeAdoptionProcessTests.cs` -- wzór testu z prawdziwym procesem bez okna. `DesktopTraitGuardTests` pilnuje cechy `Desktop`; sprawdź go przed testem procesu.
- Pliki źródeł są w testach jako linki w csproj: `MediaStation.Core.Tests.csproj:124-142` i `MediaStation.App.Tests.csproj:46-56`.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.App/Hosts/Catalog/MoonlightListCsv.cs` (nowy) -- czysty parser: bajty i `Encoding` dają gry z polami `Id`, `Title`, `Hidden`, `BoxartUrl`, liczbę pominiętych wierszy albo kod błędu. Do tego strona kodowa ANSI systemu i porównanie z M3 -- wiersze L1–L7, M3, M4.
- [x] `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` -- dodaj argumenty i start `list <host> --csv` obok `quit` -- ten sam kontrakt startu.
- [x] `src/MediaStation.App/Hosts/Catalog/MoonlightListProcess.cs` (nowy) -- uruchom proces bez okna, zbierz bajty `stdout`, opróżnij `stderr` bez zapisu, zwróć kod wyjścia. Przy anulowaniu i po wyjątku zabij drzewo -- wiersze L8, L9.
- [x] `src/MediaStation.App/Hosts/Catalog/MoonlightListReader.cs` (nowy) -- `IMoonlightGamesReader`: skuteczna ścieżka programu, uruchomienie przez delegat, parser, funkcja okładki z pliku lokalnego. Nieudany odczyt rzuca wyjątek z kodem z L6 i L9 -- jedyne miejsce, które łączy proces, CSV i pliki.
- [x] `src/MediaStation.App/Hosts/Catalog/MoonlightCovers.cs` -- sygnatura PNG albo JPEG i limit 10 MB przed zapisem -- C3, C4.
- [x] `src/MediaStation.App/Hosts/Catalog/MoonlightCatalog.cs` -- podaj czytnikowi uuid z `hostId`; połącz listę ze znanymi grami (M1–M5); gra bez nowej okładki zachowuje znaną (C2, C3), więc zbiór `lost` znika; dodaj `moonlightCoversMissing` i kod błędu w `moonlightGamesReadFailed` -- DW-637, DW-638.
- [x] `src/MediaStation.App/Hosts/Catalog/IMoonlightGamesReader.cs` -- popraw komentarz portu: czytnik istnieje, a kolejność i ukrycie ustala katalog.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- podaj czytnik z `moonlightExe` w miejsce `games: null` -- start produkcji.
- [x] `tests/fixtures/moonlight/sunshine/list.csv`, `tests/fixtures/moonlight/vibepollo/list.csv`, `tests/fixtures/moonlight/vibepollo/list-denied.csv` (nowe) i `tests/fixtures/moonlight/README.md` -- wynik `list --csv` klienta 6.2.0 dla obu hostów, tekst UTF-8, sztuczne dane; Vibepollo ma tytuł z niewidocznym znakiem na początku. Test zamienia tekst na bajty strony 1250 z `\r\n` i wstawia ścieżkę folderu testu -- E03-REQ-21.
- [x] `tests/MediaStation.Core.Tests/MoonlightListCsvTests.cs` (nowy) -- L1–L7, M3 i M4 z jawną stroną 1250.
- [x] `tests/MediaStation.Core.Tests/MoonlightListReaderTests.cs` (nowy) -- prawdziwy czytnik i katalog ze sztucznym uruchomieniem: L1, L4–L9, C1–C5, F1, F2, D1 na obu zestawach; prywatność logu dla kodu błędu, złego wiersza i `stderr`.
- [x] `tests/MediaStation.Core.Tests/MoonlightListProcessTests.cs` (nowy) -- prawdziwy proces `cmd.exe` bez okna: bajty powyżej 127 bez zmian, kod różny od 0, duży `stderr` nie blokuje, anulowanie zabija proces.
- [x] `tests/MediaStation.Core.Tests/MoonlightCatalogGamesTests.cs` i `MoonlightPrivacyTests.cs` -- okładki testów jako PNG; wiersze M1–M5, C3 i C4.
- [x] `tests/MediaStation.Core.Tests/MoonlightCliTests.cs` -- argumenty `list`; jeden test „ten sam argument”: magazyn z uuid wielkimi literami, a czytnik gier, `stream`, `quit` i `ProbeGame` dostają ten sam tekst, i adopcja rozpoznaje linię `stream` z nim. Gdy lepiej pasuje klasa testów Orchestratora, dodaj go tam.
- [x] `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs` -- nowy tekst konstruktora z czytnikiem.
- [x] `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` i `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj` -- linki nowych plików; App.Tests potrzebuje tylko tych, których używa `MoonlightCatalog`.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- dopisz w AD-29 `[zbudowane, ticket 3.11, <data> (auto)]` przy wierszu „gry” w „Źródła”, przy „Pamięć” (czytnik okładek), „Tolerancja CSV” i „Argument hosta”. Nie zmieniaj reguł.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- zamknij DW-637 i DW-638 z polem `resolution`.

**Acceptance Criteria:**
- E03-REQ-20: WHEN ekran komputera prosi o gry, the system shall uruchomić dokładnie jeden proces `list <uuid> --csv` ze skutecznej ścieżki Moonlight.
- E03-REQ-20: WHEN aplikacja startuje, `CompositionRoot` shall dać katalogowi czytnik `list --csv`.
- E03-REQ-20: The system shall podawać `list`, `stream`, `quit` i adopcji ten sam argument hosta.
- E03-REQ-20: WHEN ta sama lista przychodzi drugi raz, the system shall nie dodać ani nie usunąć pliku w `data\images\`.
- E03-REQ-20: IF jedna gra nie ma okładki, THEN the system shall podać okładki następnych gier w tej samej odpowiedzi.
- E03-REQ-21: The system shall przejść testy listy gier na fixture'ach Sunshine i Vibepollo.
- E03-REQ-05: The system shall nie zapisywać w logu nazwy, adresu, tytułu, ścieżki ani tekstu z `stderr`.
- INV-4: IF odczyt listy zawiedzie, THEN the system shall zostawić zapamiętane gry i możliwość ich uruchomienia.
- INV-8: The system shall zostawić `apps.json`, `input.json` i `settings.json` bez zmian.
- OKR-2: WHEN użytkownik UM760 otwiera ekran komputera, the system shall pokazać gry z okładkami i uruchomić wybraną grę (punkt żywy, niżej).

## Implementation Notes

Etap dev biegł na ALDER (płyta `B760 Pro RS/D4`, Windows 11 Home), 2026-12-28. Commit implementacji: `b1dea6fb`.

Pliki:

- Nowe w `src/MediaStation.App/Hosts/Catalog/`: `MoonlightListCsv.cs`, `MoonlightListProcess.cs`, `MoonlightListReader.cs`.
- Zmienione: `IMoonlightGamesReader.cs`, `MoonlightCovers.cs`, `MoonlightCatalog.cs`, `MoonlightCli.cs`, `CompositionRoot.cs`.
- Testy: trzy nowe klasy `MoonlightList*Tests`, cztery zmienione klasy, dwa csproj, trzy fixture'y `list*.csv`.

Decyzje `(auto)`, 2026-12-28:

- Błąd odczytu niesie wyjątek `MoonlightListException(reason, exitCode)` w pliku portu. Katalog pisze jego kod do `moonlightGamesReadFailed`.
- `moonlightListRowsSkipped` ma `appId` komputera (`HostIdOf(uuid)`).
- Testy argumentów `list` są w `MoonlightCliTests`, a test „ten sam argument” jest w `MoonlightListReaderTests`, bo tam jest prawdziwy czytnik.
- `MediaStation.App.Tests` ma link tylko do `MoonlightListCsv.cs`.
- Test anulowania w `MoonlightListProcessTests` sprawdza zabicie drzewa przez blokadę pliku, który trzyma proces potomny.

## Plan Change Log

## Review Triage Log

### 2026-12-28 — Review pass
- verdicts: 28 findings — high 0, medium 7, low 16, false 4, maybe-false 1
- findings:
  - `[low]` `[patch]` Rozwiązanie DW-637 mówi, że żadna okładka nie czeka na sieć, a klient pobiera okładki przed końcem `list` — Termin 30 s i zabicie procesu każe intencja. Poprawiłem tylko opis: dopisałem to ryzyko do `resolution` DW-637.
  - `[low]` `[reject]` Częściowo zapisana okładka przechodzi kontrolę sygnatury i zastępuje znaną — Wymaga przerwania klienta w trakcie zapisu jego pliku. Sam Moonlight pokazałby ten sam plik. Naprawa dodaje kontrolę końca dla dwóch formatów.
  - `[low]` `[reject]` Nowe okładki nie pojawiają się, gdy ekran zostaje otwarty — Intencja daje jedną odpowiedź na prośbę i nie zmienia Core. Okładki daje następny odczyt.
  - `[medium]` `[defer]` Kolejność nowej gry z `?` różni się od kolejności Moonlight — Grupa „tytuł nowej gry spoza ANSI”: odłożone jako DW-NEW-3.11-1, bo stronę kodową ustala klient, a źródło `list --csv` ustala intencja (AD-29).
  - `[medium]` `[defer]` Nowej gry z `?` nie da się uruchomić — Grupa „tytuł nowej gry spoza ANSI”: odłożone jako DW-NEW-3.11-1, bo stronę kodową ustala klient, a źródło `list --csv` ustala intencja (AD-29).
  - `[low]` `[reject]` Znak spoza ANSI w ścieżce profilu gubi wszystkie okładki — Wymaga nazwy konta spoza strony kodowej systemu. Gry dalej startują. Naprawa potrzebuje innego źródła ścieżek.
  - `[low]` `[reject]` Nowa linia w tytule daje dwa złe wiersze, a host może podać ścieżkę lokalnego obrazka — Sunshine i Vibepollo mają nazwę w polu jednej linii, a host jest sparowany. Sfałszowany wiersz tylko pokazuje lokalny obrazek na tym samym ekranie.
  - `[low]` `[reject]` Wyjście `list` nie ma limitu rozmiaru — Wymaga zepsutego albo wrogiego klienta na tym komputerze. Naprawa dodaje limit i nowy kod błędu.
  - `[low]` `[reject]` Nieudane okładki nie mają przyczyny w logu — Intencja ustala wpis `moonlightCoversMissing {appId, count}`.
  - `[low]` `[patch]` DW-638 nie mówi, że stare obrazki zostają w `data\images\` — Dopisałem to do `resolution` DW-638 (AD-26, „Bez sprzątania”). Pomiar siatki stoi w punktach żywych planu.
  - `[low]` `[reject]` AD-29 nie opisuje scalania, kodu `noRow` i nowych wpisów logu — Intencja zabrania zmian AD-29 poza znacznikami. Sprawa idzie pod `Open` w handoffie.
  - `[maybe-false]` `[reject]` Anulowanie zostawia zadania kopiowania strumieni bez obserwacji — Po zabiciu drzewa oba potoki kończą się, a anulowanie daje zadanie anulowane, nie błędne. Rozstrzygnąłby test z wymuszonym GC i `UnobservedTaskException`. Skutkiem byłby tylko wpis w logu.
  - `[medium]` `[defer]` Edge case: nowa gra z tytułem spoza ANSI — Grupa „tytuł nowej gry spoza ANSI”: odłożone jako DW-NEW-3.11-1, bo stronę kodową ustala klient, a źródło `list --csv` ustala intencja (AD-29).
  - `[low]` `[reject]` Edge case: częściowo zapisany plik okładki — Ta sama przyczyna i ten sam powód co przy drugiej uwadze.
  - `[medium]` `[patch]` Test UNC nie może się nie powieść, gdy ktoś usunie filtr adresu — Dodany test `An_address_that_is_no_local_file_gives_no_cover_to_read` sprawdza, że `Cover` jest `null` dla `qrc:`, `http:` i dwóch postaci UNC.
  - `[medium]` `[patch]` Domyślna strona kodowa czytnika nie ma testu — Dodany test `Without_a_given_code_page_the_output_is_read_with_the_ansi_page_of_the_system`.
  - `[low]` `[reject]` Żaden test nie sprawdza folderu roboczego i usuniętych zmiennych procesu `list` — Regresja nie dotyka użytkownika: klient nie czyta zmiennych `MEDIASTATION_*`. `Apply` i obiekt startu mają testy.
  - `[medium]` `[defer]` Gra bez znanego tytułu zachowuje `?` (inne uwagi lensa) — Grupa „tytuł nowej gry spoza ANSI”: odłożone jako DW-NEW-3.11-1, bo stronę kodową ustala klient, a źródło `list --csv` ustala intencja (AD-29).
  - `[low]` `[reject]` Testy M3 zależą od strony ANSI maszyny — ALDER i UM760 mają 1250, a CI 1252. Zawiodłyby tylko z UTF-8 jako stroną ANSI. Naprawa dodaje parametr katalogu.
  - `[low]` `[reject]` Prawdziwy klient i ekran UM760 nie są sprawdzone — Punkty żywe są wyłączone (`live checks off`) i stoją w liście `Live`.
  - `[low]` `[reject]` Okablowanie produkcji ma tylko test tekstu i kompilator — Plan podaje to ryzyko. Test `StartRun` wymaga nowego rusztowania.
  - `[false]` `[reject]` Jeden proces na prośbę ekranu zależy od Core — Strażnik `GamesCmdId` w Core się nie zmienił i ma swoje testy. Katalog uruchamia jeden proces na jedno polecenie, co testy liczą.
  - `[false]` `[reject]` Test „ten sam argument” sprawdza `quit` tylko jako wartość `Host` — `MoonlightHostTests` sprawdza, że argumenty procesu to `quit` i ta wartość.
  - `[low]` `[reject]` Żaden test nie zamyka katalogu w czasie `list` — Token czytnika jest połączony z `_closing`, test procesu dowodzi zabicia drzewa po anulowaniu, a test L8 dowodzi anulowania.
  - `[false]` `[reject]` Po nieudanym odczycie żaden test nie startuje gry — Start bierze grę z pamięci po id i tytule, a nieudany odczyt jej nie zmienia. To sprawdzają testy F1, F2 i L6.
  - `[medium]` `[defer]` Intencja a tytuły spoza ANSI dla nieznanych gier — Grupa „tytuł nowej gry spoza ANSI”: odłożone jako DW-NEW-3.11-1, bo stronę kodową ustala klient, a źródło `list --csv` ustala intencja (AD-29).
  - `[low]` `[reject]` Pierwsze otwarcie dużej biblioteki może przekroczyć 30 s — Termin 30 s ustala intencja. Następny odczyt ma już pobrane okładki. Ryzyko stoi w planie.
  - `[false]` `[reject]` DW-637 i DW-638 zamknięte z otwartymi częściami — Intencja przenosi leniwe ładowanie na odbiór UM760. Czytnik bierze okładki z dysku, więc kolejna pętla nie czeka na sieć.

## Independent review

2026-12-28 (auto), sesja `Review 3.11` (`bmad-review`), ran on ALDER (płyta `B760 Pro RS/D4`, Windows 11 Home). Zakres: `3c4789d6..21540bd4`. Lensy: adversarial (15 uwag), edge-case-hunter (6), verification-gap (4). Lensy redakcyjne nie biegły, bo treść to kod. Razem 25 uwag: 12 patch, 3 defer, 10 reject. Commit poprawek: `c1c530cd`.

Fakty o kliencie przegląd sprawdził w źródłach moonlight-qt v6.2.0 i `master` (`cli/listapps.cpp`, `backend/computerseeker.cpp`, `backend/boxartmanager.cpp`), nie na żywym Moonlight.

**Patch:**

- `[medium]` Ucięta okładka (adversarial 1, edge-case 2, 3 i 6). Klient 6.2.0 zapisuje PNG od razu do pliku docelowego i nigdy nie pobiera ponownie niepustego pliku. MediaStation zabija `list` po 30 s, więc sama może zostawić ucięty PNG, który zastąpi znaną okładkę. To zmienia odrzucenie tej uwagi w `## Review Triage Log`: przerwanie zapisu nie wymaga cudzego błędu. `MoonlightCovers` wymaga teraz końcowego bloku `IEND` w PNG. JPEG zostaje przy samej sygnaturze, bo klient zapisuje tylko PNG.
- `[low]` Wiersz z pustym tytułem dawał grę, której `stream` nie uruchomi (adversarial 6). Parser liczy go jako zły wiersz.
- `[low]` Potoki procesu zostawały otwarte do finalizacji (adversarial 8). `MoonlightListProcess` zamyka je po dobrym końcu.
- `[medium]` Zamknięcie MediaStation w czasie `list` nie miało testu (adversarial 14, verification-gap 1). Nowy test: `The_end_of_MediaStation_cancels_a_running_list`.
- `[medium]` Domyślne uruchomienie czytnika, folder roboczy i usunięte zmienne nie miały testu (adversarial 15, verification-gap 2). Nowy test uruchamia czytnik tak jak produkcja, z prawdziwym procesem `Moonlight.cmd`. Wywołanie w `CompositionRoot.StartRun` dalej sprawdza tylko test tekstu.
- `[low]` Kolejność według scalonego tytułu nie miała testu (verification-gap 3). Test M3 sprawdza też kolejność.
- `[low]` Limit rozmiaru w czytniku i plik otwarty przez klienta nie miały testu (verification-gap 4). Dodany jeden test.

**Defer:**

- `[medium]` `list` budzi uśpiony komputer (edge-case 4): DW-NEW-3.11-2. Naprawa zmienia Core, czego intencja zabrania.
- `[medium]` Następna wersja klienta podwaja cudzysłów i pobiera mniej okładek (edge-case 1 i 5): DW-NEW-3.11-3. Bilet dotyczy 6.2.0. Opis w `resolution` DW-637 mówi teraz o 6.2.0.

**Reject:**

- `[low]` Zabicie `list` w czasie zapisu magazynu Moonlight (adversarial 2). Intencja każe zabić proces po terminie, a klient ma na ten przypadek kopię `hostsbackup`.
- `[low]` `list` biegnie obok startu gry (adversarial 3). `list` trwa ok. 0,3 s (raport sondy), a intencja nie każe go przerywać.
- `[low]` Zły wiersz usuwa znaną grę (adversarial 4). Bilet każe pominąć wiersz i zostawić resztę listy. Następny odczyt magazynu przywraca grę i jej ukrycie.
- `[false]` Spacje po przecinkach w wierszach (adversarial 5). `printAppCSV` w 6.2.0 pisze pola wierszy bez spacji.
- `[low]` Zamiana litery na podobną ukrywa zmianę tytułu (adversarial 7). Wymaga zmiany tytułu tylko o znak diakrytyczny spoza strony kodowej. Następny odczyt magazynu ją poprawia.
- `[low]` Wyjście bez limitu rozmiaru (adversarial 9). Wymaga zepsutego programu na tym komputerze.
- `[low]` Każda okładka jest czytana i liczona dwa razy (adversarial 10). To koszt, nie błąd. Płynność i rozmiar mierzy odbiór na UM760.
- `[low]` Ścieżka profilu spoza strony kodowej (adversarial 11). Powód jak w `## Review Triage Log`.
- `[low]` `moonlightCoversMissing` nie rozdziela przyczyn (adversarial 12). Intencja ustala pola tego wpisu.
- `[low]` Testy M3 zależą od strony ANSI maszyny (adversarial 13). Powód jak w `## Review Triage Log`.

**Dowody:**

- `git merge-base --is-ancestor 3c4789d6 HEAD` -- kod 0, commit `21540bd4`.
- `dotnet test --filter "Category!=Desktop"` -- kod 0, commit `c1c530cd`: 9291 testów, 0 czerwonych, 0 pominiętych (7 nowych przypadków). Log: `%TEMP%\mediastation-briefs\3.11-review-test-1.log`.
- `git diff --name-only 3c4789d6704aa9db47a147a1e267368273832da9 HEAD -- apps.json input.json settings.json src/MediaStation.Core web tools` -- kod 0, commit `c1c530cd`, pusty wynik.
- Testy web nie biegły, bo gałąź nie zmienia `web/` ani typów kontraktu. Punkty żywe i testy Desktop: `not-applicable`, `live checks off`. Pełna bramka biegnie przy scaleniu.

## Design Notes

Decyzje poniżej są `(auto)`, 2026-12-28. Fakty o kliencie pochodzą ze źródeł moonlight-qt v6.2.0 (`cli/listapps.cpp`, `backend/computerseeker.cpp`, `backend/boxartmanager.cpp`, `backend/nvcomputer.cpp`, `backend/nvhttp.cpp`, `main.cpp`). Nikt nie sprawdził ich na żywym Moonlight, poza faktami z raportu sondy.

- **`Hidden` w CSV jest zawsze `false`.** `list` pobiera nową listę z hosta (`NvHTTP::getAppList`), a ukrycie zna tylko magazyn klienta. Dlatego gra jest ukryta, gdy mówi to CSV albo znana gra (M1). Cofnięcie ukrycia przychodzi z magazynu, który MediaStation czyta po każdym końcu Moonlight (M2).
- **`list` podaje kolejność hosta.** Moonlight sortuje w oknie i w magazynie według nazwy małymi literami (`sortAppList`, sortowanie stabilne, porównanie znaków bez kultury). Katalog sortuje tak samo. Bez tego siatka zmieniałaby kolejność między odczytem magazynu i listy.
- **Tytuł po ANSI.** `stream` szuka tytułu w liście Unicode, więc tytuł z `?` nie uruchomi gry. Gdy znany tytuł zamieniony na ANSI i z powrotem daje tytuł z CSV, zostaje znany:

  ```text
  znany "\u200BTEST-GAME-1", CSV "?TEST-GAME-1" -> znany
  znany "TEST-GAME-1",       CSV "TEST-GAME-2"  -> z CSV
  ```

  .NET i Windows dają tu te same bajty dla 1250 i 1252, poza kilkoma rzadkimi spacjami (U+2007–U+200A, U+2012); sprawdzone na ALDER.
- **Strona kodowa.** `CodePagesEncodingProvider.Instance.GetEncoding(0)` daje stronę ANSI systemu (na ALDER 1250). Dla systemu z UTF-8 jako ANSI daje `null`; wtedy użyj UTF-8. Testy parsera podają stronę 1250 jawnie, bo CI ma inną.
- **Parser wiersza.** Klient nie koduje cudzysłowu w tytule. Pola przed `Name` czytaj od lewej, pola po `Name` od prawej, a reszta w cudzysłowach to tytuł. Wzór dla prawej strony: `^(.*),("[^"]*"|[^,"]*)$` (`tools/probe-moonlight.ps1`, `Split-ProbeCsvRow`). Nagłówek to pierwsza linia z kolumnami `Name` i `ID`. Brak kolumny `Hidden` albo `Boxart URL` nie psuje listy.
- **Same złe wiersze to błąd, a nie pusta lista.** Pusta lista usunęłaby zapamiętane gry po zmianie formatu. Sam nagłówek (L7) to prawdziwe zero gier.
- **Oba strumienie są przekierowane.** Gdy `stderr` nie jest przekierowany, klient tworzy `%TEMP%\Moonlight-*.log`, a `MoonlightHost` czyta najnowszy taki plik po nieudanym starcie i przy `quit`.
- **Kod wyjścia dopiero po końcu procesu.** Przy braku okładki w pamięci Moonlight klient daje `qrc:/res/no_app_image.png` i pobiera ją przed końcem procesu. Następny odczyt zwykle ma już plik (EXPERIENCE „Bez okładki”).
- **Gra bez nowej okładki zachowuje znaną.** Jedna reguła dla braku pliku, złej treści i pustego adresu, taka sama jak w `GamesOfStore`. Bez znanej okładki gra zostaje bez okładki. Powód: E03-REQ-04 każe pokazywać ostatni dobry odczyt okładek. `moonlightCoversMissing` liczy każdą grę, dla której ten odczyt nie dał nowej treści okładki, z każdego powodu.
- **Plik lokalny.** Przyjmij tylko adres `file:` bez hosta (`Uri.IsFile`, nie `IsUnc`), bo ścieżka UNC idzie do sieci. `Uri.LocalPath` przyjmuje spację w obu postaciach i polskie litery. Czytaj z `FileShare.ReadWrite | FileShare.Delete`, a rozmiar sprawdź przed odczytem treści.
- **Uuid w `quit`.** W źródłach `list`, `stream` i `quit` szukają komputera tą samą klasą `ComputerSeeker`, bez różnicy wielkich i małych liter. To wzmacnia założenie z biletu; odbiór na UM760 je sprawdza.

## Verification

Przebieg testów trzyma mutex `Local\MediaStation.Gate`, w jednym procesie PowerShell w tle, z limitem 90 min. Przed nim sprawdź `list_queued_prompts` i `C:\Users\fpiec\mediastation\.leads\gate-priority.md`. Pełny wynik zapisz do logu, który podaje brief. Pełna bramka biegnie tylko przy scaleniu i w CI.

**Commands:**
- `dotnet test --filter "Category!=Desktop"` -- expected: kod 0; zielone `MoonlightListCsvTests`, `MoonlightListReaderTests`, `MoonlightListProcessTests`, `MoonlightCatalogGamesTests`, `MoonlightCatalogTests`, `MoonlightPrivacyTests`, `MoonlightCliTests`, `MoonlightHostTests`, `MoonlightStoreCatalogTests`, `MoonlightHttpsCatalogTests`, `OrchestratorComputerScreenTests`, `CompositionRootStartupOrderTests`, `DesktopTraitGuardTests` i `CiWorkflowTests`.
- `git diff --name-only 3c4789d6704aa9db47a147a1e267368273832da9 HEAD -- apps.json input.json settings.json src/MediaStation.Core web tools` -- expected: pusty wynik. Gdy gałąź ma już nowszy `master`, użyj `git merge-base master HEAD` w miejsce tej bazy.

**Przebiegi (etap dev, ALDER, 2026-12-28):**

- `git merge-base --is-ancestor 3c4789d6 HEAD` -- kod 0, commit `2b14c43d`.
- `dotnet build MediaStation.slnx -p:SkipWebBuild=true` -- kod 0, drzewo robocze przed commitem `b1dea6fb`.
- `dotnet test --filter "Category!=Desktop"` -- kod 0, commit `b1dea6fb`: 9282 testy, 0 czerwonych, 0 pominiętych. Log: `%TEMP%\mediastation-briefs\3.11-dev-test-1.log`.
- `git diff --name-only 3c4789d6704aa9db47a147a1e267368273832da9 HEAD -- apps.json input.json settings.json src/MediaStation.Core web tools` -- kod 0, commit `b1dea6fb`, pusty wynik.
- Audyt macierzy: każdy wiersz L1–L9, C1–C5, M1–M5, F1, F2 i D1 ma test w `MoonlightListCsvTests`, `MoonlightListReaderTests`, `MoonlightListProcessTests` albo `MoonlightCatalogGamesTests`, i te testy są w zielonym przebiegu.
- Po poprawkach z przeglądu: `dotnet test --filter "Category!=Desktop"` -- kod 0, commit `5198d07f`: 9284 testy, 0 czerwonych, 0 pominiętych. Log: `%TEMP%\mediastation-briefs\3.11-dev-test-2.log`.
- Po poprawkach z przeglądu: to samo polecenie `git diff --name-only` -- kod 0, commit `5198d07f`, pusty wynik.

**Średni rozmiar prawdziwych okładek:** ALDER nie ma danych z UM760, a agent nie uruchamia Moonlight. Rozmiar zmierzy odbiór na UM760 (`averageBytes` we wpisie `moonlightCoversSaved`).

**Live (not-applicable: live checks off):**
- Ekran komputera na UM760 z Vibepollo pokazuje gry z okładkami, a gra ukryta w Moonlight jest ukryta. Best-effort, przy odbiorze epiki.
- Log ma `moonlightCoversSaved`: zapisz `count` i `averageBytes`. Wartość ponad 2 MB zwraca decyzję „Bez sprzątania data\images” (AD-26) do Initiative Leada. Zapisz też `count` z `moonlightCoversMissing`.
- `quit` z uuid kończy grę. Gdy nie, `quit` dostaje nazwę (AD-29, „Argument hosta”).
- Gra z tytułem spoza strony kodowej ANSI ma dobrą nazwę i startuje, gdy taka gra jest.
- Nowa gra dodana w Vibepollo jest na liście bez otwarcia okna Moonlight.
- Siatka z prawdziwymi okładkami jest płynna. Gdy się zacina, dodaj leniwe ładowanie obrazków (DW-638).

**Ryzyka:**
- Nowa gra, której magazyn jeszcze nie zna, a tytuł ma znak spoza ANSI, ma `?` w nazwie i nie startuje do następnego odczytu magazynu.
- Pierwszy `list` dużej biblioteki bez pamięci okładek może przekroczyć 30 s, bo klient pobiera okładki przed końcem procesu. Siatka zostaje wtedy z magazynu, a następny odczyt ma już pobrane pliki.
- Okablowanie w `CompositionRoot.StartRun` sprawdza tylko kompilator i test tekstu źródła.

## Auto Run Result

Status: built

Etap dev na ALDER (płyta `B760 Pro RS/D4`, Windows 11 Home), 2026-12-28, gałąź `ticket/3.11-prawdziwa-lista-gier-i-wlasciwy-argument`.

**Zmiana:** produkcja ma czytnik gier. `MoonlightListReader` uruchamia `Moonlight.exe list <uuid> --csv`, czyta CSV w stronie kodowej ANSI i okładki z lokalnych plików. Katalog łączy listę ze znanymi grami (tytuł, ukrycie, okładka) i sortuje ją jak Moonlight. `list`, `stream`, `quit` i adopcja dostają ten sam uuid. Okładką jest tylko PNG albo JPEG do 10 MB.

**Pliki:**

- `src/MediaStation.App/Hosts/Catalog/MoonlightListCsv.cs` (nowy) -- parser CSV i strona kodowa ANSI.
- `src/MediaStation.App/Hosts/Catalog/MoonlightListProcess.cs` (nowy) -- proces `list` bez okna, zabicie drzewa po anulowaniu.
- `src/MediaStation.App/Hosts/Catalog/MoonlightListReader.cs` (nowy) -- czytnik portu i okładki z dysku.
- `src/MediaStation.App/Hosts/Catalog/IMoonlightGamesReader.cs` -- wyjątek z kodem błędu i komentarz portu.
- `src/MediaStation.App/Hosts/Catalog/MoonlightCovers.cs` -- sygnatura i limit 10 MB.
- `src/MediaStation.App/Hosts/Catalog/MoonlightCatalog.cs` -- scalanie, kolejność, nowe wpisy logu.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` -- argumenty i start `list`.
- `src/MediaStation.App/CompositionRoot.cs` -- czytnik w miejsce `games: null`.
- `tests/MediaStation.Core.Tests/` -- `MoonlightListCsvTests.cs`, `MoonlightListProcessTests.cs`, `MoonlightListReaderTests.cs` (nowe), zmienione `MoonlightCatalogGamesTests.cs`, `MoonlightCliTests.cs`, `MoonlightPrivacyTests.cs`, `CompositionRootStartupOrderTests.cs` i csproj.
- `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj` -- link parsera.
- `tests/fixtures/moonlight/` -- `sunshine/list.csv`, `vibepollo/list.csv`, `vibepollo/list-denied.csv`, `README.md`.
- `architecture-mediastation.md` -- cztery znaczniki `[zbudowane]` w AD-29.
- `deferred-work.md` -- zamknięte DW-637 i DW-638, nowy DW-NEW-3.11-1.

**Przegląd:** `thorough`, 4 lensy, 28 uwag (7 medium, 16 low, 4 false, 1 maybe-false). Poprawione: 2 medium (testy filtra adresu i domyślnej strony kodowej) i 2 low (opisy DW-637 i DW-638). Odłożone: 7 uwag jako jeden wpis DW-NEW-3.11-1 (tytuł nowej gry spoza ANSI). Odrzucone: 14 low, 4 false i 1 maybe-false; każdy powód stoi w `## Review Triage Log`.

**Dalszy przegląd:** zalecany (`true`), bo ten przebieg poprawił dwie uwagi medium. Niesprawdzone ryzyko: prawdziwy `list --csv` klienta 6.2.0 przez przekierowane strumienie (bajty ANSI, postać `Boxart URL`) i okablowanie w `CompositionRoot.StartRun` mają tylko fixture'y, test tekstu i kompilator. Nikt niezależny nie przejrzał też dwóch nowych testów.

**Weryfikacja:** polecenia, kody wyjścia i commity stoją w `## Verification`. Ostatni przebieg: 9284 testy, 0 czerwonych. Testów web ten etap nie uruchamiał, bo nie zmienił `web/`, `src/MediaStation.Core` ani typów kontraktu. Pełna bramka biegnie przy scaleniu.

**Live (not-applicable: live checks off):** punkty z listy w `## Verification`.

**Ryzyka:** trzy ryzyka z `## Verification` zostają (nowa gra z `?`, pierwszy `list` ponad 30 s, okablowanie).
