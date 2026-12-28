---
title: 'Sekcja Moonlight pokazuje program, komputery i drogę do dodania komputera'
type: feature
ticket: '8'
created: '2026-12-27'
status: built
baseline_revision: '68b7797a12bc94e10624f22c6f326e5272f17bd6'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-wizard.html
warnings: []
deferred: ['DW-NEW-3.8-1', 'DW-NEW-3.8-2']
---

<intent-contract>

## Intent

**Traces:** E03-REQ-09, E03-REQ-10, E03-REQ-11, E03-REQ-23, E03-REQ-02, E03-REQ-05, E03-REQ-15, OKR-1, OKR-2, INV-1, INV-2, INV-4, INV-5, INV-7

**Problem:** MediaStation bierze Moonlight tylko z `settings.json` albo z folderu domyślnego. Nie zna jego wersji ani braku. Użytkownik nie ma w ustawieniach drogi do dodania komputera, a nieudany start okna Moonlight nie daje tekstu.

**Approach:** Port App rozpoznaje program Moonlight, a Core trzyma jego stan i skuteczną ścieżkę. Nowa sekcja ustawień pokazuje program, komputery, „Dodaj komputer”, „Odśwież listę” i link do strony Moonlight. Komunikat `moonlight` niesie też stan programu i ostatni nieudany start okna.

## Boundaries & Constraints

**Always:**
- INV-1, INV-2, INV-4, INV-5 i INV-7. Obowiązują AD-4, AD-14, AD-16, AD-24, AD-25, AD-26, AD-29, AD-30 i AD-31.
- Sekcja Moonlight jest osobnym komponentem bez zależności od listy sekcji, bo użyje go kreator (INV-2).
- Czas, korelacja i reguły stanu należą do Core. Shell wysyła zamiar i widok. Shell dostaje zegar do reguły 500 ms jako parametr.
- Klucz klienta, adresy i nazwy komputerów nie trafiają do logu, do `ToString()` ani do fixture'ów. To samo dotyczy pełnej ścieżki programu, bo może mieć nazwę użytkownika. Testy mają zmyślone nazwy `TEST-PC-<n>` i ścieżki `C:\Test\…`.
- Adres strony Moonlight jest stałą w Core. Komunikat z Shell niesie tylko wartość `moonlightDownload`.
- Teksty pochodzą ze słowników `pl` i `en`. Jeden tekst ma jeden klucz.
- Bilety 2.12, 2.13 i 4.1 powstają równolegle, a bramka scalania 2.12 ma pierwszeństwo. W `Orchestrator.cs` są tylko nowe linie `switch` i przypisania w konstruktorze.

**Never:**
- Zmiana w `MoonlightHost.cs`, `HostSession.cs`, `Orchestrator.Availability.cs`, `Orchestrator.Failures.cs` i `Orchestrator.Timers.cs`.
- Zmiana w `apps.json`, `input.json`, `settings.json` i w danych Moonlight. Parowanie komputera.
- Program bez `exe` (program ze Sklepu, bilet 2.7) jako Moonlight.
- Sesja gry, pasek sesji i `gameResult`: 3.6. Rozłączenie i koniec gry: 3.7. Przypięcia: 3.9. Czytnik magazynu: 3.10. Czytnik `list --csv`: 3.11. Reguła jednego klienta: 3.12. Kreator i instalator: ich epiki.
- Limit czasu odczytu listy programów (DW-605) i zmiana architektury albo UX poza dopiskiem o zbudowaniu.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E03-REQ-10 | Kolejność | program jest w kilku miejscach | wygrywa pierwszy: wybór, `settings.json`, „Aplikacje” `HKLM`, `HKCU`, folder domyślny | Brak pliku albo obcy `ProductName`: następny krok |
| E03-REQ-10 | Wersja | 6.1.0; 6.2.0; wersji nie da się odczytać | `outdated`; `found`; `found` z wersją `null` | Wyjątek odczytu pliku: następny krok |
| E03-REQ-10 | Brak, nigdy nie było | pusta pamięć, brak wyboru, `missing` | snapshot bez kafelków komputerów i bez wbudowanego kafelka całej aplikacji | Wpis z ręcznego `apps.json` zostaje jako `Unavailable` |
| E03-REQ-10 | Zniknął | pamięć ma komputery, `missing` | kafelki komputerów i całej aplikacji są `Unavailable`, powód `moonlightMissing`; OK nic nie robi | Działające okno zostaje do swojego końca |
| INV-1 | Wrócił | `missing`, potem instalacja | najpóźniej przy następnej kontroli dostępności kafelki działają, a magazyn jest przeczytany | — |
| INV-4 | Stan jeszcze nieznany | pierwszy odczyt trwa ponad 1 s | nic nie jest ukryte ani `Unavailable`; sekcja mówi „Sprawdzam…” | Wynik przychodzi później i zmienia stan |
| INV-4 | Stara wersja | `outdated` | kafelek całej aplikacji działa; zero `ReadMoonlightGames`; ekran komputera prosi o aktualizację | — |
| E03-REQ-10 | Wskazanie | Moonlight z listy | `moonlight.program` zapisane; „Zapisano”; następny start używa nowej ścieżki | Zapis nieudany: `saveFailed`, poprzedni wybór |
| E03-REQ-10 | Zły wybór | obcy program; program ze Sklepu; nieznany klucz | `notMoonlight`; `notMoonlight`; `unknownProgram`; plik bez zmiany | Lista i fokus zostają; komunikat w nagłówku |
| E03-REQ-10 | Ten sam program | ścieżka równa skutecznej | wynik `ok` bez zapisu | — |
| E03-REQ-10 | Zła wartość w pliku | `moonlight.program` nie jest pełną ścieżką do `.exe` | wartość pominięta, `$.moonlight.program` na liście pominiętych | Reszta preferencji działa |
| E03-REQ-10 | `moonlightProgramKey` | inna wielkość liter; dwie pozycje z tym `exe`; brak na liście; brak Moonlight | klucz; pozycja bez `args`, a bez niej pierwsza; `null`; `null` | Komunikat bez tego pola: Shell go odrzuca |
| E03-REQ-11 | Odświeżenie | `refreshHosts` bez `hostId` w widoku sekcji | rozpoznanie, odczyt magazynu i pełna runda od razu; „Sprawdzam…”; następna runda 20 s po niej | Inny widok albo trwające odświeżenie: `IgnoredIntent`; pusty `hostId`: bramka odrzuca |
| E03-REQ-11 | Zero komputerów | sekcja z Moonlight, pusta lista | wiersze programu, dodania i odświeżenia; zero rund | — |
| E03-REQ-11 | Powrót przez Home | okno Moonlight działa dalej w tle; nowy komputer w magazynie | sam odczyt magazynu; komputer jest na liście; na „Dodaj komputer” zero rund | Odczyt nieudany: zapamiętane komputery zostają |
| E03-REQ-11 | Link | „Otwórz stronę Moonlight”, potem Home | wpis `link` startuje z kursorem; Home wraca do tego samego wiersza | Brak Edge: `IgnoredIntent`; poprzedni start `Failed`: restart |
| E03-REQ-09 | Nieudany start | wpis przechodzi `Starting` → `Failed` | tekst `computer.openMoonlightFailed` w linii albo w nagłówku; fokus bez ruchu | Następne OK próbuje znowu |
| E03-REQ-09 | Start bez Moonlight | wpis `Unavailable` | tekst o braku Moonlight; `warn intentIgnored` bez nazwy i adresu komputera | Plik zniknął dopiero przy starcie: tekst zmienia się po odczycie |
| E03-REQ-11 | Wiersz znika pod fokusem | komputer znika z listy; Moonlight wraca | fokus na sąsiednim wierszu; OK i klik nic nie robią przez 500 ms | Lista pusta: fokus na „Dodaj komputer” |

</intent-contract>

## Code Map

**Core** (`src/MediaStation.Core/`)
- `Moonlight/MoonlightProgram.cs` -- nowy. Stałe (nazwa produktu, minimum 6.2.0, klucze „Aplikacji”, folder domyślny, adres strony) i czyste reguły: kolejność kandydatów, stan z wersji, porównanie ścieżek.
- `Ports/` -- wzór: port dostępności. Nowe komendy, zdarzenia i `IMoonlightProgramPort`.
- `Config/Preferences.cs`, `Config/SettingsReducer.cs` -- preferencja, jej odczyt i zapis. `Config/ConfigValidation.cs` (`LoadedConfig`), `Config/AppRegistry.cs` (`WithMoonlightApp` jest wzorem dla `link`), `ShellSnapshotFactory` -- pierwszy snapshot.
- `Contracts/` -- `UnavailableReason`, `ShellView`, `RefreshHosts`, `ShellMoonlight`, `ShellPrograms`, `SettingErrorCode`, `SettingChange`, `MessageTypes.cs`, `Envelope.cs`, `ContractJson.cs`.
- `Orchestrator/Orchestrator.Moonlight.cs` -- `ComputersShow`, `OnRefreshHosts`, `ReadStore`, `PlanMoonlight`, `PlanRound`, `PlanGames`, `TakeMoonlight`, `Tiles()`, `TileSnapshot`. `PlanMoonlight` biegnie jako ostatni i widzi `CheckAvailability` w `result.Commands`.
- `Orchestrator/Orchestrator.MoonlightProgram.cs` -- nowy. Stan programu, `openFailure`, `OnOpenLink`, `OnSetMoonlightProgram`.
- `Orchestrator/Orchestrator.Launch.cs` (`OnOpenMoonlight`), `Orchestrator.Programs.cs` (`ProgramOf`, `ProgramsState`, `PathOf`), `Orchestrator.Settings.cs` (`OnChangeSetting`, `Write`, `Answer`), `Orchestrator.cs` (`switch`, konstruktor).
- `Strings/strings.pl.json`, `Strings/strings.en.json` -- teksty.

**App** (`src/MediaStation.App/`)
- `Hosts/Moonlight/MoonlightProgramPort.cs` -- nowy. Rejestr, `FileVersionInfo` i skuteczna ścieżka. Wzory: `AvailabilityPort.cs` (jedna kolejka, jeden wątek) i `BrowserPreflight.cs:70`.
- `Hosts/Moonlight/MoonlightHost.cs` -- bez zmiany. Woła `_configuredExe()` przy sondzie i przy każdym starcie.
- `Hosts/Native/NativeAdoption.cs` -- `ForeignProcesses.MoonlightClient`, dziś stały napis.
- `CompositionRoot.cs` -- `CreateMoonlightHost`, `CreateNativeHost`, porty, router, `TeardownSequence`. `Config/ConfigLoader.cs` -- `WithPreferences`, `settingOverridden`.
- `Shell/ShellMessageGate.cs`, `Orchestrator/CommandRouter.cs`, `Orchestrator/OrchestratorLoop.cs` -- droga komunikatów, komend i logu.

**Shell i testy**
- `web/shell/src/settingsNav.ts` (sekcje, `ProgramPicker`), `focus.ts` (`viewOf`, `applyFocusRequest`, `applyMoonlight`), `computerNav.ts` (`bodyOf`, `openedMoonlight`), `ComputerScreen.tsx`, `SettingsScreen.tsx`, `SettingRow.tsx`, `tileView.ts`, `bridge.ts`, `App.tsx`, `tokens.css`.
- `web/page/edge/shell-settings.edge.test.ts`, `shell-programs.edge.test.ts`, `shell-computer-screen.edge.test.ts`, `shell-steps.ts` -- wzory L3.
- `tests/MediaStation.Core.Tests/`, `tests/MediaStation.App.Tests/` -- oba `.csproj` linkują pliki App po jednym.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Moonlight/MoonlightProgram.cs` -- dodaj stałe i czyste reguły rozpoznania -- jedno źródło dla App, Core i instalatora (AD-32)
- [x] `src/MediaStation.Core/Ports/` -- dodaj `IMoonlightProgramPort`, trzy komendy i dwa zdarzenia z Design Notes; ścieżki z `[JsonIgnore]` i bez `ToString()` -- port odpowiada zawsze raz
- [x] `src/MediaStation.Core/Contracts/`, `ContractJson.cs` -- dodaj pola i wartości z Design Notes -- kontrakt Shell
- [x] `src/MediaStation.Core/Config/` -- dodaj `MoonlightProgramPreference`, odczyt i zapis `moonlight.program`, wpis `link` i pola `LoadedConfig`; daj te same reguły `ShellSnapshotFactory` -- pierwszy snapshot jest zgodny z następnymi
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.MoonlightProgram.cs`, `Orchestrator.cs` -- dodaj stan programu, rozpoznanie, `openFailure`, `OnOpenLink` i `OnSetMoonlightProgram`; w `Orchestrator.cs` dopisz tylko `switch` i konstruktor
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Moonlight.cs` -- dodaj widok `moonlightSection`, odświeżenie bez `hostId`, odczyt magazynu po powrocie, stany braku i starej wersji
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Launch.cs`, `Orchestrator.Programs.cs`, `Orchestrator.Settings.cs` -- dodaj nieudany start, `moonlightProgramKey` i zmianę programu
- [x] `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- dodaj klucze z Design Notes
- [x] `src/MediaStation.App/Hosts/Moonlight/MoonlightProgramPort.cs` -- dodaj port z interfejsem źródła (rejestr, pliki) -- testy biegną na zapisanych danych
- [x] `src/MediaStation.App/Hosts/Native/NativeAdoption.cs` -- zmień `MoonlightClient` na delegat -- host `native` widzi zmianę wyboru
- [x] `src/MediaStation.App/Shell/ShellMessageGate.cs`, `Orchestrator/CommandRouter.cs`, `Orchestrator/OrchestratorLoop.cs`, `Config/ConfigLoader.cs`, `CompositionRoot.cs` -- podłącz port, komunikaty, log i pierwszy odczyt
- [x] `web/shell/src/bridge.ts`, `tileView.ts` -- dodaj strażników pól i stan `moonlightMissing`
- [x] `web/shell/src/settingsNav.ts`, `focus.ts`, `computerNav.ts` -- dodaj sekcję, podstronę, listę wyboru, `viewOf`, powrót z okna i regułę linii błędu
- [x] `web/shell/src/MoonlightSection.tsx` (nowy), `SettingsScreen.tsx`, `SettingRow.tsx`, `ComputerScreen.tsx`, `App.tsx`, `tokens.css` -- pokaż widoki
- [x] `tests/MediaStation.Core.Tests/OrchestratorMoonlightProgramTests.cs`, `MoonlightProgramTests.cs` (nowe) i istniejące klasy Core -- pokryj matrycę: czas sztuczny, kontrakt, bramka, router, prywatność, brak adopcji; zmień test 3.4 „brak `moonlight` bez komputerów”
- [x] `tests/MediaStation.App.Tests/MoonlightProgramPortTests.cs` (nowy), oba `.csproj` -- pokryj brak, 6.1.0, 6.2.0, obcy program, kolejność i jedną odpowiedź po wyjątku
- [x] `web/shell/src/*.test.ts`, `*.test.tsx` -- pokryj `bridge`, `settingsNav`, `focus`, `computerNav`, `tileView`, `SettingsScreen`, `ComputerScreen`
- [x] `web/page/edge/shell-moonlight-section.edge.test.ts` (nowy), `shell-computer-screen.edge.test.ts` -- L3 w `pl` i `en`, skale 1, 1,5 i 3, zrzuty w `artifacts/l3-moonlight-section/`
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- dopisz `[zbudowane, ticket 3.8, <data> (auto)]` przy zbudowanych punktach AD-24, AD-25, AD-26, AD-29 i AD-31
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- zamknij DW-636 -- robi to ten bilet

**Acceptance Criteria:**
- E03-REQ-10: WHEN użytkownik zmieni program Moonlight, the system shall użyć nowego pliku przy następnym starcie okna Moonlight.
- INV-1: WHEN użytkownik zmieni program Moonlight, the system shall zastosować zmianę bez ponownego uruchomienia MediaStation.
- E03-REQ-10, E03-REQ-15: WHILE wybrany jest Moonlight inny niż w `settings.json`, the system shall nie przejmować procesu tego pliku kafelkiem programu.
- E03-REQ-10: IF Moonlight jest za stary, THEN the system shall pokazać w sekcji wiersz „Moonlight wymaga aktualizacji”, który otwiera stronę Moonlight.
- E03-REQ-10: IF Moonlight jest za stary, THEN the system shall pokazać na ekranie komputera prośbę o aktualizację z przyciskami „Otwórz stronę Moonlight” i „Otwórz Moonlight”.
- E03-REQ-10: IF Moonlight brakuje, THEN the system shall pokazać w sekcji tylko informację, „Otwórz stronę Moonlight” i „Wskaż program Moonlight”.
- E03-REQ-10: WHEN użytkownik otworzy listę wyboru Moonlight, the system shall postawić fokus na wierszu z podpisem „Obecny program”.
- E03-REQ-10: WHEN użytkownik naciśnie OK na obecnym programie, the system shall wrócić do sekcji bez zapisu.
- E03-REQ-10: WHILE lista wyboru Moonlight jest otwarta, the system shall nie pokazywać zdania o programie administratora.
- E03-REQ-10: IF program na liście wyboru Moonlight nie ma ikony, THEN the system shall pokazać w jego wierszu symbol `web_asset`.
- E03-REQ-10: WHEN Core odpowiada komunikatem `programs`, the system shall liczyć `moonlightProgramKey` z bieżącego programu.
- E03-REQ-11: WHILE sekcja Moonlight z komputerami jest widoczna, the system shall pokazywać każdy komputer z nazwą i stanem.
- E03-REQ-11: WHEN użytkownik naciśnie OK na komputerze w sekcji, the system shall otworzyć stronę kafelka tego komputera.
- E03-REQ-11: WHEN użytkownik naciśnie Wstecz na stronie kafelka otwartej z sekcji Moonlight, the system shall wrócić na wiersz tego komputera.
- E03-REQ-11: WHEN użytkownik otworzy „Dodaj komputer”, the system shall pokazać trzy kroki i przycisk „Otwórz Moonlight”.
- E03-REQ-09, E03-REQ-11: WHEN okno Moonlight otwarte z „Dodaj komputer” odda ekran przez Home, the system shall pokazać „Dodaj komputer”.
- E03-REQ-09, E03-REQ-11: WHEN okno Moonlight otwarte z „Dodaj komputer” się zamknie, the system shall pokazać „Dodaj komputer”.
- E03-REQ-02, E03-REQ-11: WHILE lista komputerów w sekcji jest widoczna, the system shall zaczynać rundę pytań w 0, 20 i 40 s.
- E03-REQ-02, E03-REQ-11: WHEN lista komputerów w sekcji zniknie, a żaden inny widok nie pokazuje komputerów, the system shall wysłać zero zapytań do komputerów przez następne 60 s.
- E03-REQ-11: WHILE fokus stoi na liście sekcji albo w panelu Moonlight z komputerami, the system shall zgłaszać widok `moonlightSection`.
- E03-REQ-11: WHEN nad panelem Moonlight otworzy się dialog, the system shall zostawić zgłoszony widok bez zmiany.
- E03-REQ-09: WHEN użytkownik naciśnie następny raz OK na przycisku po nieudanym starcie okna, the system shall usunąć tekst o błędzie.
- E03-REQ-09: WHEN użytkownik wyjdzie z ekranu po nieudanym starcie okna, the system shall usunąć tekst o błędzie.
- E03-REQ-05: WHEN MediaStation zapisze w logu zmianę stanu programu Moonlight, the system shall podać tylko stan, wersję i źródło.
- INV-5: WHEN MediaStation wystartuje z plikiem preferencji bez `moonlight.program`, the system shall zachować kafelki i ich kolejność.
- INV-7: IF użytkownik nie wybrał programu, THEN the system shall użyć ścieżki Moonlight z `settings.json`, gdy wskazuje ona Moonlight.
- E03-REQ-23: WHERE skala to 1, 1,5 albo 3, the system shall pokazać sekcję Moonlight i jej podstrony bez uciętego tekstu w `pl` i `en`.
- OKR-1: WHEN użytkownik przejdzie sekcję Moonlight, „Dodaj komputer” i wybór programu samymi strzałkami, OK i Wstecz, the system shall dać dostęp do każdej akcji.

## Implementation Notes

Linie dla późniejszych biletów (Lead zapisuje je przy scaleniu):
- note 6: „Otwórz Moonlight” na pasku sesji ma użyć `openFailure` z komunikatu `moonlight` i znaku `opened` z 3.8. Kryteria UX-49 obowiązują też tam.
- note 9: przypięta gra ma dostać stan `Unavailable` z powodem `moonlightMissing` z tego samego miejsca, które daje go kafelkom komputerów.
- note 10: Core nie czyta magazynu, gdy Moonlight brakuje. Czytnik nie może zwrócić pustego `Ok` w miejsce „nie zainstalowano”, bo to skasuje pamięć komputerów.
- note 11: Core nie prosi o gry, gdy Moonlight brakuje albo jest starszy niż 6.2.0. Czytnik `list --csv` ma brać skuteczną ścieżkę z 3.8.
- note 12: skuteczna ścieżka Moonlight stoi w stanie Core od 3.8. Test Orchestratora „kafelek programu z tym plikiem i gra” należy do 3.12, jeśli 3.12 powstaje po 3.8.

Budowa 2026-12-27 `(auto)`, na ALDER (`B760 Pro RS/D4`):
- Reguły wyszukiwania są w klasie `MoonlightProgramRules` (plik `Core/Moonlight/MoonlightProgram.cs`), bo `MoonlightProgram` to nazwa właściwości.
- Port i odczyt plików to `App/Hosts/Moonlight/MoonlightProgramPort.cs` i `WindowsMoonlightFiles.cs`. Log portu ma tylko typ błędu.
- Orchestrator dostał flagę `moonlightProgram` i plik `Orchestrator.MoonlightProgram.cs`. W `Orchestrator.cs` są tylko przypisania w konstruktorze i linie `switch`. Pliki `MoonlightHost.cs`, `HostSession.cs`, `Availability`, `Failures` i `Timers` bez zmian.
- W Shell reguły wierszy i fokusu sekcji są w `moonlightRows.ts`, a komponent w `MoonlightSection.tsx`. Na Windows nie mogą różnić się tylko wielkością liter.
- `CompositionRoot` woła `MoonlightProgramPort.FindNow` przed pierwszym snapshotem, a port powstaje po pętli. Hosty `moonlight` i `native` biorą ścieżkę z delegata `moonlightExe`.
- Orchestrator dodaje wpis `link` tylko z flagą `moonlightProgram`. Bez tego wpis przesuwa `cmdId` w zapisanych wzorcach `WebsiteRegression`.
- Testy, które istniały wcześniej, zmieniły się tylko tam, gdzie przypinały stare okablowanie: nowe pola i komunikaty w kontrakcie, `refreshHosts {}` w bramce, kolejność w `CompositionRoot`, lista `SettingChange`, lista `warn` w `HostSessionRaceTests` i pozycja „Ogólne” na liście sekcji.
- `SettingRow.tsx` i `tokens.css` nie wymagały zmiany.
- Test 3.4 „bez komputerów nie ma komunikatu” (`OrchestratorComputerScreenTests.Without_a_computer_there_is_no_message`) zostaje bez zmian, bo stan programu istnieje tylko z flagą. Nowy przypadek pokrywa `OrchestratorMoonlightProgramTests`.
- `tests/MediaStation.Core.Tests/*.csproj` nie wymagał zmiany.

## Plan Change Log

## Review Triage Log

### 2026-12-28 — Review pass
- verdicts: 50 findings — high 0, medium 11, low 35, false 4, maybe-false 0
- findings:
  - `[low]` `[patch]` BH1: przed pierwszą odpowiedzią wyszukiwania hosty nie widzą wyboru użytkownika — `moonlightExe` bierze teraz `Effective ?? moonlight.program ?? moonlightExe`.
  - `[low]` `[reject]` BH2: otwarty ekran komputera nie ma stanu dla braku Moonlight — brak przy otwartym ekranie wymaga odinstalowania w tym momencie; po nieudanym starcie linia UX-49 mówi o braku; poprawka dodaje nową gałąź ekranu.
  - `[low]` `[reject]` BH3: zawieszona ścieżka sieciowa opóźnia jeden wątek portu — `File.Exists` kończy się po limicie SMB, więc port nie staje na stałe; wybór pochodzi z menu Start; limit czasu dodaje mechanizm.
  - `[low]` `[reject]` BH4: jeden błędny klucz „Aplikacji” gubi wszystkich kandydatów z rejestru — zwykły użytkownik czyta `Uninstall`; folder domyślny i tak zostaje; poprawka dodaje ochronę per klucz.
  - `[low]` `[reject]` BH5: względna ścieżka z `InstallLocation` pustych cudzysłowów — wymaga zepsutego wpisu i obcego `Moonlight.exe` w bieżącym folderze; `moonlightExe` względny działał tak samo przed biletem.
  - `[low]` `[patch]` BH6: parser „Aplikacji” i wersji nie ma testu — dodany test czystej części `WindowsMoonlightFiles`.
  - `[medium]` `[patch]` BH7: ścieżki bez testu (router, pierwszy snapshot, `ConfigLoader`, adopcja, wiersz aktualizacji, `bridge`) — testy dodane (wiersze VG).
  - `[low]` `[reject]` BH8: nieudane otwarcie strony Moonlight nie daje tekstu — macierz I/O mówi `IgnoredIntent`; Edge jest częścią Windows; poprawka dodaje pole kontraktu.
  - `[low]` `[patch]` BH9: komentarz `MoonlightWasHere` mówi o „tym przebiegu”, którego metoda nie sprawdza — komentarz poprawiony; reguła w `ShellSnapshotFactory` ma teraz test zgodności z Orchestratorem.
  - `[low]` `[reject]` BH10: `openTextField` nie odrzuca wpisu `link` — Shell nigdy nie dostaje kafelka `link`, więc nie wysyła jego id; poprawka dodaje ochronę.
  - `[low]` `[reject]` BH11: każde wyszukiwanie czyta cały rejestr — biegnie na wątku portu, a koszt jest niewidoczny; leniwe wyliczanie zmienia regułę kandydatów.
  - `[low]` `[reject]` BH12: plan nie ma jeszcze zapisu dowodów — dotyczy tylko pliku planu; finalizacja go zapisuje.
  - `[low]` `[patch]` BH13: brak spacji w komentarzu `ShellMessageGate` poprawiony; dopiski architektury są datowaną historią, taka jest konwencja, więc ta część zarzutu odpada.
  - `[low]` `[reject]` EC1: jak BH4 — ten sam powód.
  - `[low]` `[reject]` EC2: jak BH3 — ten sam powód.
  - `[low]` `[patch]` EC3: jak BH1 — ta sama poprawka.
  - `[low]` `[reject]` EC4: jak BH8 — ten sam powód.
  - `[low]` `[reject]` EC5: jak BH2 — ten sam powód.
  - `[low]` `[patch]` EC6: po wyjściu z listy przed wynikiem `notMoonlight` pokazuje „nie zapisano” — gałąź ogólna rozpoznaje teraz `notMoonlight`.
  - `[false]` `[reject]` EC7: strona kafelka znikniętego komputera pokazuje inny kafelek — `settingsArrived` wraca wtedy do panelu, bo `tileRows` ma wszystkie zakładki.
  - `[medium]` `[patch]` VG1: linia UX-49 na ekranie komputera bez testu — test dla `failed` i `moonlightMissing`.
  - `[medium]` `[patch]` VG2: otwarty ekran komputera ma zostać `outdated` — test dodany.
  - `[low]` `[patch]` VG3: Home ze strony otwartej z ekranu komputera — test dodany.
  - `[low]` `[patch]` VG4: wiersze `checking` i `unpaired` — test dodany.
  - `[low]` `[patch]` VG5: OK na „Wskaż program” i wierszu aktualizacji — test dodany.
  - `[low]` `[patch]` VG6: kliknięcie w sekcji i na „Dodaj komputer” — test dodany.
  - `[low]` `[patch]` VG7: „Zmień kolejność” ze strony otwartej z sekcji — test dodany.
  - `[low]` `[patch]` VG8: walidatory `moonlight` bez złych danych — przypadki w `bridge.test.ts`.
  - `[medium]` `[patch]` VG9: pierwszy snapshot bez Moonlight — test `ShellSnapshotFactory`.
  - `[medium]` `[patch]` VG10: wpis `link` w rejestrze hostów — asercja `SetAppRegistry`.
  - `[low]` `[patch]` VG11: `ConfigLoader` ustawia `LinkApp` — test dodany.
  - `[low]` `[patch]` VG12: `settingOverridden` dla `moonlight.program` — test dodany.
  - `[medium]` `[patch]` VG13: produkcja włącza wyszukiwanie — test `HostSelection`.
  - `[medium]` `[patch]` VG14: router trzech komend — test dodany.
  - `[medium]` `[patch]` VG15: host `native` widzi nowy program po zmianie — test w `NativeAppHostTests`.
  - `[low]` `[patch]` VG16: jak BH6 — ten sam test.
  - `[low]` `[patch]` VG17: jak BH9 — komentarz poprawiony.
  - `[medium]` `[patch]` IA1: nieudany start na „Dodaj komputer” stał w panelu, a ma stać w nagłówku w miejscu „Zapisano” — przeniesiony do nagłówka.
  - `[false]` `[reject]` IA2: znaleziony bez komputerów liczy się po restarcie jak nigdy nie widziany — AD-29 „Brak Moonlight” definiuje to pustą pamięcią katalogu.
  - `[false]` `[reject]` IA3: odczyt magazynu przy każdym zejściu okna w tło — to tylko dodatkowy odczyt pliku, bez sieci i bez skutku dla użytkownika.
  - `[low]` `[reject]` IA4: ponowne użycie w kreatorze obejmuje rysunek i reguły wierszy, a nie nawigację — plan wymaga komponentu bez zależności od listy sekcji; bilet kreatora przeniesie nawigację, gdy zna potrzeby.
  - `[low]` `[reject]` IA5: `MoonlightHost` może zapisać w logu ścieżkę wybraną przez użytkownika — tylko gdy plik zniknie między wyszukiwaniem a startem; bilet nie zmienia `MoonlightHost.cs`; ryzyko w „Auto Run Result”.
  - `[medium]` `[patch]` IA6: UX-49 na ekranie komputera i z `moonlightMissing` bez testu — jak VG1.
  - `[medium]` `[patch]` IA7: adopcja bez testu zachowania — jak VG15.
  - `[false]` `[reject]` IA8: brak testu z grą — bilet daje go późniejszemu z 3.8 i 3.12, a 3.12 nie ma w `master`.
  - `[low]` `[patch]` IA9: rundy sekcji bez testu wygaszenia, aplikacji na wierzchu i 60 s ciszy — test Orchestratora dodany; drogę loopback pokrywają testy 3.2.
  - `[low]` `[patch]` IA10: jak VG4.
  - `[low]` `[patch]` IA11: L3 nie sprawdza symbolu `web_asset` — asercja dodana.
  - `[low]` `[patch]` IA12: L3 nie wysyła Home na „Dodaj komputer” — krok dodany.
  - `[low]` `[patch]` IA13: jak BH6.

## Design Notes

Wszystkie decyzje poniżej: 2026-12-27 `(auto)`. Kod zbadano na ALDER (`B760 Pro RS/D4`). `ProductName` i wersja `6.2.0.0` pochodzą z raportu sondy z UM760.

**Kontrakty.**

```text
Shell → Core
  refreshHosts { hostId? }                      brak pola = cała lista, tylko w moonlightSection
  openLink { link: "moonlightDownload" }
  changeSetting: setMoonlightProgram { programKey }
  viewChanged { view: home|settings|computer|moonlightSection, … }
Core → Shell
  moonlight { rev, moonlightAppId, linkAppId, computers, refreshing,
              program: { state: found|outdated|missing, version } | null,
              openFailure: { seq, reason: failed|moonlightMissing } | null }
  programs { programs, moonlightProgramKey: string | null }
  settingResult.error += notMoonlight;  unavailableReason += moonlightMissing
Core ↔ port
  FindMoonlightProgram(cmdId) { chosen }  → MoonlightProgramRead(cmdId, state, version, source) { exe }
  InspectMoonlightProgram(cmdId) { exe }  → MoonlightProgramInspected(cmdId, isMoonlight, version)
  UseMoonlightProgram(cmdId) { exe }      synchronicznie, bez odpowiedzi
```

`source` to `choice`, `settings`, `apps` albo `default`. Komunikat `moonlight` idzie też bez komputerów, gdy stan programu jest znany.

**Rozpoznanie.** Plik jest Moonlight, gdy jego `ProductName` to `Moonlight`. Wersja pochodzi z liczbowych części wersji pliku; ekran pokazuje trzy. Kandydat z „Aplikacji” to `Moonlight.exe` w `InstallLocation` albo plik z `DisplayIcon` o tej nazwie, w widoku 64- i 32-bitowym. Pierwszy odczyt biegnie przed pierwszym snapshotem i Core czeka na niego najwyżej 1 s. Potem stan jest `null` i obowiązuje dzisiejsze zachowanie.

**Kiedy Core czyta program znowu.** Gdy krok ma `CheckAvailability`; po `CommandFailed{ClientNotFound}`; przy „Odśwież listę”; po zmianie wyboru. Zmiana wyboru unieważnia trwający odczyt, a zbadany program obowiązuje od razu. Dzięki temu `Orchestrator.Availability.cs` zostaje bez zmian.

**Skuteczna ścieżka.** Port trzyma ją po `UseMoonlightProgram`. Biorą ją istniejący delegat `configuredExe` hosta Moonlight i nowy delegat `ForeignProcesses.MoonlightClient`. Bez niej obowiązuje `settings.json` albo folder domyślny, jak dziś.

**Brak Moonlight.** „Był” znaczy: pamięć katalogu ma wpis, jest `moonlight.program` albo program znaleziono w tym przebiegu. Wpis `moonlight` w stanie `NotRunning` albo `Failed` bez procesu przechodzi na `Unavailable`; po powrocie programu wraca na `NotRunning`. W czasie braku Core nie czyta magazynu i nie robi rund dla zakładki Game. Gdy program wróci, Core czyta magazyn. `Tiles()` pomija wbudowany kafelek, więc snapshot, ustawienia i kolejność są zgodne.

**Odświeżenie.** `refreshing` jest prawdą od przyjęcia zamiaru do końca rozpoznania, odczytu magazynu i rundy. Wiersz „Odśwież listę” pokazuje wtedy „Sprawdzam…”, także przy zerze komputerów. Każdy pytany komputer ma stan `checking`.

**Powrót z okna.** Przejście wpisu całej aplikacji z `Foreground` do `Background` daje sam odczyt magazynu. Shell trzyma `opened: 'moonlight' | 'link' | null` na ekranie komputera i w ustawieniach. `focusRequest` albo `fromAppId` równe `moonlightAppId` albo `linkAppId` zostawia otwarty ekran.

**Nieudany start.** `openFailure.seq` rośnie, gdy wpis całej aplikacji przejdzie ze `Starting` albo `Stopping` do `Failed`, i gdy `openMoonlight` trafi na wpis `Unavailable`. Drugi przypadek daje też `IgnoredIntent`, który pętla zapisuje w logu (DW-636). Gdy wpis dostanie `moonlightMissing`, `reason` zmienia się bez nowego `seq`. Shell przy OK zapamiętuje ostatni widziany `seq` i pokazuje tekst tylko dla nowszego. Każde OK na przycisku i wyjście czyszczą tekst.

**Wpis `link`.** To wewnętrzny wpis typu strona z własnym profilem i kursorem. Nie ma go w snapshotcie, w ustawieniach ani w kolejności. Rejestr pilnuje, że jego id jest wolne, jak przy `WithMoonlightApp`. Core sonduje go przy starcie, bo żywy profil daje inaczej `profileInUse`.

**Sekcja.** Stoi między „Kafelki” i „Ogólne”, z ikoną `sports_esports`. „Pilot” dochodzi w swoim bilecie.

| Stan programu | Wiersze po kolei |
| --- | --- |
| `null` | „Program Moonlight” z „Sprawdzam…”, komputery, „Dodaj komputer”, „Odśwież listę” |
| `found` | „Program Moonlight” z wersją, komputery, „Dodaj komputer”, „Odśwież listę” |
| `outdated` | jak `found`, a pod programem „Moonlight wymaga aktualizacji” |
| `missing` | informacja bez fokusu, „Otwórz stronę Moonlight” (fokus startowy), „Wskaż program Moonlight” |

Komputery stoją w kolejności z komunikatu, także ukryte na zakładce Game. Przeniesienie kafelka ze strony otwartej tutaj zmienia sekcję na „Kafelki”.

| Co jest na ekranie | Widok |
| --- | --- |
| lista sekcji z zaznaczoną sekcją Moonlight albo jej panel, program nie jest `missing` | `moonlightSection` |
| „Dodaj komputer”, lista programów, strona kafelka, panel bez Moonlight | `settings` |
| dialog nad panelem | bez zmiany |

**Lista wyboru.** `ProgramPicker` dostaje cel `moonlight`: nagłówek „Program Moonlight”, jeden podpis „Obecny program”, bez zdania o administratorze i bez blokady programów, które mają kafelek. Po udanym zapisie fokus wraca na wiersz programu z „Zapisano”. Wstecz wraca na wiersz, który listę otworzył.

**Kafelek i ekran komputera.** `tileStatus` sprawdza `unavailable` przed `computer`. Treść `outdated` ma pierwszeństwo przed każdą inną treścią ekranu komputera.

**Teksty.** Istniejące klucze zostają (`tile.line.checking`, `tile.line.computerOn`, `tile.chip.computerOff`, `tile.chip.unpaired`, `computer.openMoonlight`, `settings.saved`, `settings.saveFailed`). Nowe:

| Klucz | pl | en |
| --- | --- | --- |
| `moonlight.missing` | Nie ma tu Moonlight. Zainstaluj go, a MediaStation znajdzie go sama. | Moonlight is not installed here. Install it and MediaStation finds it by itself. |
| `computer.openMoonlightFailed` | Nie udało się otworzyć Moonlight. Spróbuj jeszcze raz. | Could not open Moonlight. Try again. |
| `computer.outdated.title` | Zaktualizuj Moonlight, żeby zobaczyć gry | Update Moonlight to see the games |
| `computer.outdated.body` | Potrzebna wersja 6.2.0 albo nowsza. | You need version 6.2.0 or newer. |
| `tile.line.moonlightMissing` | Zainstaluj Moonlight | Install Moonlight |
| `moonlight.openDownload` | Otwórz stronę Moonlight | Open the Moonlight website |
| `moonlight.openDownload.sub` | Otwiera przeglądarkę. Potrzebujesz myszy. Home wraca tutaj | Opens the browser. You need a mouse. Home comes back here |
| `moonlight.locate` | Wskaż program Moonlight | Locate Moonlight |
| `moonlight.locate.sub` | Gdy masz go w innym miejscu | If you keep it somewhere else |
| `settings.section.moonlight` | Moonlight | Moonlight |
| `moonlight.program` | Program Moonlight | Moonlight app |
| `moonlight.program.found` | Znaleziony | Found |
| `moonlight.program.current` | Obecny program | Current app |
| `moonlight.program.notMoonlight` | To nie jest Moonlight. Wybierz inny program. | This is not Moonlight. Choose another app. |
| `moonlight.update` | Moonlight wymaga aktualizacji | Moonlight needs an update |
| `moonlight.update.sub` | Potrzebna wersja 6.2.0 albo nowsza | You need version 6.2.0 or newer |
| `moonlight.add` | Dodaj komputer | Add a computer |
| `moonlight.refresh` | Odśwież listę | Refresh the list |
| `moonlight.add.step1` | W Moonlight wybierz komputer albo dodaj go plusem. | In Moonlight, choose a computer or add it with the plus sign. |
| `moonlight.add.step2` | Moonlight pokaże PIN. | Moonlight shows a PIN. |
| `moonlight.add.step3` | Wpisz PIN na tamtym komputerze. | Type the PIN on that computer. |

EXPERIENCE nie podaje tekstu angielskiego dla `moonlight.program`, `moonlight.program.found`, `moonlight.update`, `moonlight.add`, `moonlight.refresh` i trzech kroków. Teksty w tabeli są decyzją tego planu. Krok 3 powtarza słowa z `computer.unpaired.body`.

**Pokrycie tabeli weryfikacji biletu.** Każdy wiersz ma test w metodzie, którą podaje bilet, z jednym wyjątkiem: wiersz „kafelek programu z tym plikiem i gra” wymaga reguły jednego klienta z 3.12. Jeśli 3.12 jest w `master` przed końcem dev, ten test robi 3.8.

**Ryzyka.**
- Kształt wpisu Moonlight w „Aplikacjach” nie jest potwierdzony na prawdziwej maszynie. Folder domyślny i ręczny wybór dają drogę zapasową.
- Po Home okno Edge z wpisu `link` działa w tle i nie ma kafelka. Zamyka je użytkownik albo koniec MediaStation.
- Produkcja nie ma czytnika magazynu (3.10) ani gier (3.11), więc komputery w sekcji działają dziś tylko na sztucznym katalogu.
- Podstrona „Dodaj komputer” i panel z komputerami nie mają makiety. Układ bierze komponenty z DESIGN.

## Verification

Etap planu nie uruchomił żadnego testu ani budowania. Etap dev zapisuje cały output każdego pełnego przebiegu do `%TEMP%\mediastation-briefs\3.8-dev-test-<k>.log`. W planie podaje ścieżkę, kod wyjścia, commit i nazwy czerwonych testów.

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez nowych ostrzeżeń.
- `dotnet test --filter "Category!=Desktop"` -- expected: kod 0.
- W `web/`, w tej kolejności: `npm ci` (gdy brak `node_modules`), `npm run contracts`, `npm run typecheck`, `npm run build:shell`, `npm test`, `npm run test:edge` -- expected: kod 0; zrzuty sekcji, „Dodaj komputer” i listy wyboru w `artifacts/l3-moonlight-section/` dla obu języków i trzech skal.
- `git diff --stat 5fb45cbb633a6f4bb86b6de31019684549e1e04d -- src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs src/MediaStation.Core/Orchestrator/Orchestrator.Availability.cs src/MediaStation.Core/Orchestrator/Orchestrator.Failures.cs src/MediaStation.Core/Orchestrator/Orchestrator.Timers.cs src/MediaStation.App/Hosts/HostSession.cs tools/samples/config` -- expected: pusty wynik, dopóki do gałęzi nie wejdzie `master`.
- Pełna bramka (`tools/run-gates.ps1`): etap dev jej nie uruchamia. Dowodzi jej bramka scalenia, którą stawia Epic Lead (decyzja użytkownika 2026-12-28, commit `83e6fce9`).

**Live (not-applicable: live checks off):**
- `not-applicable`, powód `live checks off`: na UM760 sprawdź, że sekcja pokazuje „Znaleziony” i wersję zainstalowanego Moonlight.
- `not-applicable`, powód `live checks off`: na UM760 otwórz „Dodaj komputer”, wybierz „Otwórz Moonlight”, sparuj komputer i naciśnij Home. Podstrona ma wrócić, a komputer ma być na liście (po 3.10).
- `not-applicable`, powód `live checks off`: na UM760 otwórz stronę Moonlight z sekcji, użyj myszy i naciśnij Home.
- `not-applicable`, powód `live checks off`: na UM760 wskaż Moonlight z innego folderu i otwórz jego okno.

**Zapis przebiegów (etap dev, ALDER).** Logi stoją w `%TEMP%\mediastation-briefs\`. Komendy testów biegły pod mutexem `Local\MediaStation.Gate`.

Przebieg 1, 2026-12-27, commit `68b7797a` z niezacommitowaną zmianą:

| Komenda | Kod | Log |
| --- | --- | --- |
| `npm run contracts` | 0 | `3.8-dev-contracts.log` |
| `npm run typecheck` | 2 | `3.8-dev-typecheck.log`: `moonlightSection.ts` i `MoonlightSection.tsx` różniły się tylko wielkością liter |
| `dotnet test --filter "Category!=Desktop"` | 2 | `3.8-dev-test-1.log`: 12 czerwonych z 8235 |
| `npm test` | 1 | `3.8-dev-test-2.log`: 11 czerwonych z 2887 |

- Czerwone w logu 1 (`MediaStation.Core.Tests`): `BrowserHostTests.Without_own_websites_the_netflix_session_is_the_one_from_before_ticket_2_1` (dwa przypadki); `CompositionRootStartupOrderTests.Only_the_shell_bridge_reads_the_loop_lazily`, `.The_availability_port_is_built_from_the_search_of_the_hosts_and_wired_to_the_router`, `.The_native_host_gets_the_real_sources_of_its_adoption`, `.The_orchestrator_comes_from_the_host_selection_factory_and_moonlight_gets_its_production_host`; `ConfigLoaderDefaultsTests.A_new_installation_writes_only_the_choices_and_their_copy_after_the_readiness`; `CoreMessageContractTests.Registry_names_are_unique_camel_case_and_do_not_collide_with_bridge_types`; `HostSessionRaceTests.The_warn_entries_of_the_hosts_keep_their_names_and_the_two_start_failures_stay_apart`; `MoonlightHostTests.A_missing_client_file_logs_moonlightHostEnabled_with_clientExe_null_and_fails_the_start_with_that_path`; `OrchestratorSettingsTests.No_setting_change_ends_a_process_or_changes_a_window`; `ShellMessageGateTests.Bad_intents_of_the_screen_of_a_computer_are_rejected("refreshHosts", "{}")`.
- Czerwone w logu 2: 3 testy `moonlightSection.test.tsx` (`draws only the way to Moonlight…`, `draws the program with its version…`, `says that it checks…`) i 8 testów `settingsNav.test.ts` (grupy `the general section and the text field` i `the language and the start with Windows`), bo przejście listy sekcji trafiało w Moonlight.

Przebieg 2, 2026-12-28 00:56, commit `68b7797a` z niezacommitowaną zmianą: `contracts` 0, `typecheck` 0, `build:shell` 0, `npm test` 0 (`3.8-dev-test-3.log`, 2887), `test:edge` 1 (`3.8-dev-test-4.log`), `dotnet build` 0, `dotnet test` 0 (`3.8-dev-test-5.log`, 8239).

- Czerwony w logu 4: `shell-settings.edge.test.ts > a left click opens the list of the languages, takes a language and switches the start with Windows (E01-REQ-11)`. Test klikał drugą sekcję, a „Ogólne” jest teraz trzecia.

Poza mutexem 2026-12-28 01:18 biegł jeden wąski `npx vitest run` trzech plików web (77 testów, 1 s, kod 0).

Przebieg 3 po poprawkach z review, 2026-12-28 02:21, commit `06b053bd`:

| Komenda | Kod | Wynik |
| --- | --- | --- |
| `npm run contracts`, `npm run typecheck`, `npm run build:shell` | 0 | |
| `npm test` | 0 | `3.8-dev-test-6.log`, 2901 testów |
| `npm run test:edge` | 0 | `3.8-dev-test-7.log`, 180 testów |
| `dotnet build MediaStation.slnx` | 0 | `3.8-dev-build.log`, ostrzeżenia tylko w plikach, których bilet nie zmienia |
| `dotnet test --filter "Category!=Desktop"` | 0 | `3.8-dev-test-8.log`, 8252 testy |
| `git diff --stat 5fb45cbb…` dla plików zakazanych | 0 | pusty wynik |

Zrzuty w `artifacts/l3-moonlight-section/` sprawdzone wzrokowo w `pl` i `en`: bez uciętego tekstu. `npm ci` nie biegł, bo `node_modules` już były.

Kontrole zmienionych ścieżek (`_bmad/custom/bmad-build-auto.toml`, stan z `83e6fce9`), 2026-12-28. Przebieg 3 obejmuje całą listę na commicie `06b053bd`:

- `src/` i `tests/`: `dotnet test --filter "Category!=Desktop"`, kod 0.
- `web/`: `contracts`, `typecheck`, `build:shell`, `npm test` i `test:edge`, kod 0.
- `tools/`: bez zmian, więc bez przebiegu.
- `_bmad-output/` (architektura, `deferred-work.md`, plan): bez przebiegu.

Po `06b053bd` zmienił się tylko plik planu. Pełną bramkę dowodzi bramka scalenia.

### Merge of master 2026-12-28

Sesja dev #2, maszyna **ALDER** (`B760 Pro RS/D4`). Scalony `master` to `61bf92ff`, poprzedni HEAD gałęzi to `874cbfa8`. Commit merge: `b787cbf2`.

**Konflikty** (dwa pliki, oba w `_bmad-output/`; obie strony zostały):

- `architecture-mediastation.md`, AD-29, trzy punkty. „Rozpoznanie Moonlight (H-18)”: tekst z `master` (sprawdzone na UM760) i na końcu dopisek „zbudowane, ticket 3.8” z gałęzi. „Brak Moonlight”: tekst z gałęzi z dopiskiem „zbudowane”. „Argument hosta”: tekst z `master`.
- `deferred-work.md`: najpierw wpisy `master` (DW-639 do DW-643) bez zmian, po nich `DW-NEW-3.8-1` i `DW-NEW-3.8-2` z gałęzi. Numery wpisów gałęzi się nie zmieniły.

`tests/MediaStation.App.Tests/NativeAdoptionProcessTests.cs` git scalił sam. Po rozwiązaniu `git diff --name-only --diff-filter=U`, `git diff --check` i `git grep` markerów konfliktu nic nie wypisały.

**Review:** nie biegł. Konflikty były tylko w plikach `_bmad-output/`.

**Komendy** na scalonym drzewie, commit `b787cbf2`, pod mutexem `Local\MediaStation.Gate`. Logi stoją w `%TEMP%\mediastation-briefs\`. Czerwonych testów nie ma.

| Komenda | Kod | Log i wynik |
| --- | --- | --- |
| `dotnet build MediaStation.slnx` | 0 | `3.8-dev-2-test-1.log`: 0 błędów, 19 ostrzeżeń |
| `dotnet test --filter "Category!=Desktop"` | 0 | `3.8-dev-2-test-2.log`: 8309 testów |
| `npm run contracts` | 0 | `3.8-dev-2-test-3.log` |
| `npm run typecheck` | 0 | `3.8-dev-2-test-4.log` |
| `npm run build:shell` | 0 | `3.8-dev-2-test-5.log` |
| `npm test` | 0 | `3.8-dev-2-test-6.log`: 2902 testy |
| `npm run test:edge` | 0 | `3.8-dev-2-test-7.log`: 189 testów |

`npm ci` nie biegł: merge nie zmienił `web/package-lock.json`. Kontrole `tools/` nie biegły: gałąź nie zmienia `tools/`, a zmiany z merge są z `master`. Pełna bramka nie biegła: stawia ją Epic Lead przy scaleniu.

### Merge of master 2026-12-28 (second)

Sesja dev #3, maszyna **ALDER** (`B760 Pro RS/D4`). Scalony `master` to `e98a2572` (po ticketach 2.12, 2.13, 5.2 i 6.2), poprzedni HEAD gałęzi to `fe34571c`. Commit merge: `0e44ebfa`. Poprawka po review: `ed71007a`.

**Konflikty** (jeden plik; lista w `3.8-dev-3-conflicts.txt`):

- `HostSessionRaceTests.cs`: zostały wszystkie testy i pomocnicze metody z `master` (2.12) i komentarz gałęzi o pięciu wpisach `warn`.

Git scalił sam `architecture-mediastation.md` i `deferred-work.md`. Wobec `master` mają tylko zmiany gałęzi. Po rozwiązaniu `git diff --name-only --diff-filter=U`, `git diff --check` i `git grep` markerów konfliktu nic nie wypisały.

**Review** (`bmad-review`, soczewki `adversarial` (11 uwag) i `edge-case-hunter` (1), diff `git show --remerge-diff 0e44ebfa`; konflikt był poza `_bmad-output/`). Skróty: A = adversarial, E = edge-case-hunter. Decyzje 2026-12-28 (auto). **`patch` 2, `defer` 6, `reject` 4.**

- `[patch]` `[medium]` A1: gałąź miała kopię warunku `Unavailable` bez `StopFailed` z 2.12. Gdy klient przeżył stop bez okna, a Moonlight zniknął, kafelek szedł w `Unavailable` i nie dało się zamknąć klienta.
- `[patch]` `[low]` A2: `HasMoonlightClient` nie liczył takiego klienta, więc magazyn był czytany przed jego końcem. A1 i A2 mają test w `OrchestratorMoonlightProgramTests`. Oba testy były czerwone bez poprawki (`3.8-dev-3-test-8.log`) i zielone z nią (`3.8-dev-3-test-9.log`, 44 testy).
- `[defer]` A4: do **DW-NEW-3.8-1** (`moonlightHostEnabled.clientExe` już tam stoi).
- `[defer]` `[low]` A8: **DW-NEW-3.8-3**.
- `[defer]` `[low]` A5, A6, A7, A9: **DW-NEW-3.8-4**.
- `[reject]` A3, E1: nazwy wpisów portu spoza wzorca testu. To samo co E18 z niezależnego review; test pilnuje hostów sesji.
- `[reject]` A10: brak testu limitu zatrzymania portu nie wynika ze scalenia; gałąź miała już swój review z soczewką `verification-gap`.
- `[reject]` A11: recenzent nie znalazł wejścia, które rzuca wyjątek w tym miejscu.

**Komendy** na scalonym drzewie, commit `0e44ebfa`, pod mutexem `Local\MediaStation.Gate`. Logi stoją w `%TEMP%\mediastation-briefs\`. Czerwonych testów nie ma.

| Komenda | Kod | Log i wynik |
| --- | --- | --- |
| `dotnet build MediaStation.slnx` | 0 | `3.8-dev-3-test-1.log`: 0 błędów, 17 ostrzeżeń |
| `dotnet test --filter "Category!=Desktop"` | 0 | `3.8-dev-3-test-2.log`: 8618 testów |
| `npm run contracts` | 0 | `3.8-dev-3-test-3.log` |
| `npm run typecheck` | 0 | `3.8-dev-3-test-4.log` |
| `npm run build:shell` | 0 | `3.8-dev-3-test-5.log` |
| `npm test` | 0 | `3.8-dev-3-test-6.log`: 2962 testy |
| `npm run test:edge` | 0 | `3.8-dev-3-test-7.log`: 200 testów |

Kod poprawki `ed71007a` obejmują przebiegi .NET z następnej sekcji.

### Merge of master 2026-12-28 (third)

Zlecenie Ticket Leada z 14:49 (priorytet użytkownika): 4.1 jest na `master`. Sesja dev #3, maszyna **ALDER**. Scalony `master` to `b1d46b75`, poprzedni HEAD gałęzi to `ed71007a`. Commit merge: `df5bb3d6`. Poprawka po review: `fe9cdc00`.

**Konflikty** (18 plików; lista w `3.8-dev-3-conflicts-2.txt`). We wszystkich zostały obie strony:

- `deferred-work.md`: najpierw wpisy `master` (DW-658, DW-659) bez zmian, po nich wpisy gałęzi `DW-NEW-3.8-1` do `-4`.
- `Preferences.cs`: pola `MoonlightProgram` i `Learned` w `Equals`, `GetHashCode` i `ToString`. `GetHashCode` pakuje dwa liczniki w krotkę, bo `HashCode.Combine` przyjmuje 8 argumentów.
- `PreferencesReader.cs`, `SettingsReducer.cs`, `ShellSettings.cs`, `Orchestrator.Settings.cs`, `ConfigLoader.cs`, `ShellMessageGate.cs`, `strings.pl.json`, `strings.en.json`: obie zmiany obok siebie.
- `settingsNav.ts`, `SettingsScreen.tsx`, `bridge.ts`, `focus.ts`: obie sekcje. Kolejność sekcji według UX: Kafelki, Moonlight, Pilot, Ogólne, Ekran główny.
- `CoreMessageContractTests.cs`, `OrchestratorSettingsTests.cs`, `shell-settings.edge.test.ts`, `settingsNav.test.ts`: listy z obiema stronami.

Przed commitem merge `git diff --name-only --diff-filter=U`, `git diff --check` i `git grep` markerów konfliktu nic nie wypisały.

**Review** (`bmad-review`, `adversarial` (11 uwag) i `edge-case-hunter` (7), diff `git show --remerge-diff df5bb3d6`). Decyzje 2026-12-28 (auto). **`patch`: wszystkie uwagi oprócz jednej; `reject` 1.**

- `[patch]` `[medium]` A1 do A4, A6 do A8, E1 do E6: po scaleniu lista ma dwie nowe sekcje, a testy obu stron liczyły jedną. Git scalił te linie bez markera. Pilot jest teraz dwa kroki w dół, a Ogólne trzy (w liście sekcji czwarta pozycja).
- `[patch]` `[medium]` A5: fixture w `moonlightSection.test.tsx` nie miał pola `remote`, więc `typecheck` i `dotnet build` były czerwone.
- `[patch]` `[low]` A9, E7: rozwiązanie konfliktu przeniosło linie `owner` i `status` wpisu DW-659 do ostatniego wpisu gałęzi. DW-659 ma je znowu.
- `[patch]` `[low]` A10: komentarze o kolejności sekcji.
- `[reject]` A11: krotka w `GetHashCode` daje poprawny wynik; to tylko styl.

**Komendy**, pod mutexem. Czerwony przebieg na commicie `df5bb3d6` miał przyczynę w samym scaleniu (uwagi wyżej):

| Komenda (`df5bb3d6`) | Kod | Log i wynik |
| --- | --- | --- |
| `dotnet build MediaStation.slnx` | 1 | `3.8-dev-3-test-10.log`: `npm run typecheck` w budowaniu, `TS2741` w `moonlightSection.test.tsx` |
| `dotnet test --filter "Category!=Desktop"` | 0 | `3.8-dev-3-test-11.log`: 8781 testów |
| `npm run contracts` | 0 | `3.8-dev-3-test-12.log` |
| `npm run typecheck` | 2 | `3.8-dev-3-test-13.log`: ten sam błąd `TS2741` |
| `npm run build:shell` | 2 | `3.8-dev-3-test-14.log` |
| `npm test` | 1 | `3.8-dev-3-test-15.log`: 28 czerwonych z 2991, w `settingsNav.test.ts`, `learningNav.test.ts` i `App.test.tsx` |

`test:edge` na `df5bb3d6` sesja przerwała, bo testował stary `dist` (`3.8-dev-3-test-16.log`, bez wyniku).

| Komenda (`fe9cdc00`) | Kod | Log i wynik |
| --- | --- | --- |
| `dotnet build MediaStation.slnx` | 0 | `3.8-dev-3-test-17.log` |
| `npm run typecheck` | 0 | `3.8-dev-3-test-18.log` |
| `npm run build:shell` | 0 | `3.8-dev-3-test-19.log` |
| `npm test` | 0 | `3.8-dev-3-test-20.log`: 2991 testów |
| `npm run test:edge` | 0 | `3.8-dev-3-test-21.log`: 204 testy |

`dotnet test` nie biegł drugi raz: `fe9cdc00` nie zmienia `src/` ani projektów .NET. `npm ci` nie biegł: `web/package-lock.json` się nie zmienił. Pełna bramka nie biegła: stawia ją Epic Lead przy scaleniu.

## Auto Run Result

Status: built

Etap dev skończony na ALDER (`B760 Pro RS/D4`). Baza planu to `68b7797a`, kod stoi w commicie `06b053bd`.

**Co zrobiono.** Ustawienia mają sekcję Moonlight. Sekcja pokazuje program i jego wersję, komputery, „Dodaj komputer” i „Odśwież listę”. Bez Moonlight pokazuje drogę do strony programu i wybór pliku. MediaStation sama szuka programu i pamięta wybór użytkownika. Kafelek i ekran komputera mówią, że Moonlight brakuje albo jest za stary. Nieudany start okna Moonlight daje tekst na ekranie (UX-49, DW-636 zamknięte).

**Zmienione pliki:**

- `Core/Moonlight/MoonlightProgram.cs` (nowy): stałe i reguły rozpoznania programu.
- `Core/Contracts/MoonlightProgramMessages.cs` (nowy) i pozostałe `Core/Contracts/`: komendy, zdarzenia i pola kontraktu.
- `Core/Orchestrator/Orchestrator.MoonlightProgram.cs` (nowy) i pozostałe części Orchestratora: stan programu, odświeżenie, nieudany start, strona pobrania i wybór programu.
- `Core/Config/`: preferencja `moonlight.program`, wewnętrzny wpis `link` i te same reguły w pierwszym snapshotcie.
- `Core/Ports/Ports.cs`, `Core/Strings/strings.pl.json`, `strings.en.json`: port programu i teksty.
- `App/Hosts/Moonlight/MoonlightProgramPort.cs`, `WindowsMoonlightFiles.cs` (nowe): wyszukiwanie w „Aplikacjach” i w folderze domyślnym.
- `App/` (`CompositionRoot.cs`, `ConfigLoader.cs`, `HostSelection.cs`, `MoonlightCli.cs`, `NativeAdoption.cs`, `CommandRouter.cs`, `OrchestratorLoop.cs`, `ShellMessageGate.cs`): podłączenie portu i skutecznej ścieżki.
- `web/shell/src/MoonlightSection.tsx`, `moonlightRows.ts` (nowe) i pozostałe pliki Shell: sekcja, „Dodaj komputer”, lista wyboru, fokus i stany.
- `tests/` i `web/`: nowe testy Orchestratora, reguł, portu, Shell i L3; dopasowane testy, które przypinały stare okablowanie.
- `architecture-mediastation.md` i `deferred-work.md`: dopiski „zbudowane” i zamknięcie DW-636.

**Review.** Cztery soczewki, 50 znalezisk: high 0, medium 11, low 35, false 4.

- Poprawione: 32 (medium 11, low 21). Odłożone: 0.
- Odrzucone: 18 (low 14, false 4). Powód każdego stoi w `## Review Triage Log`.

**Rekomendacja niezależnego review: tak** (`followup_review_recommended: true`). Poprawek o wadze medium jest 11. Testy dodane po review (okablowanie produkcyjne w `HostSelection`, `CommandRouter` i wpis `link` w `SetAppRegistry`) i poprawiony kod nie przeszły przez żadną soczewkę. Żaden test nie uruchamia też odczytu prawdziwego rejestru i `ProductName` w `WindowsMoonlightFiles.cs`.

**Weryfikacja.** `npm test` (2901), `test:edge` (180), `dotnet build` i `dotnet test --filter "Category!=Desktop"` (8252) skończyły się kodem 0 na `06b053bd`. `typecheck`, `contracts` i `build:shell` też. Pełna bramka nie biegła: dowodzi jej bramka scalenia. Punkty live: `not-applicable`, powód `live checks off`.

**Ryzyka, które zostają:**

- Kształt wpisu Moonlight w „Aplikacjach” nie jest potwierdzony na UM760. Folder domyślny i ręczny wybór dają drogę zapasową.
- `MoonlightHost` zapisuje w logu pełną ścieżkę programu przy każdym starcie, także ścieżkę wybraną przez użytkownika (poprawione przez niezależne review, DW-NEW-3.8-1). Bilet nie zmienia `MoonlightHost.cs`.
- Po Home okno Edge z wpisu `link` działa w tle i nie ma kafelka.
- Produkcja nie ma jeszcze czytnika magazynu (3.10), więc komputery w sekcji działają tylko na sztucznym katalogu.

## Independent review

Sesja `bmad-review`, 2026-12-28, maszyna **ALDER** (płyta `B760 Pro RS/D4`). Treść: diff `5fb45cbb..7a80a22f` bez pliku planu. Soczewki: `adversarial` (13 uwag), `edge-case-hunter` (18), `verification-gap` (13). Soczewki `structure` i `prose` są dla dokumentów, więc nie biegły. Plan jako `claims` dostała tylko `edge-case-hunter`. Wszystkie decyzje: 2026-12-28 (auto).

**Triage: 44 uwagi: `patch` 21, `defer` 8, `reject` 15.** Skróty: A = adversarial, E = edge-case-hunter, V = verification-gap, liczba = numer uwagi w soczewce.

Poprawki kodu:

- `[patch]` `[low]` A4, E4, V4: jeden nieczytelny wpis „Aplikacji” gubił wszystkich kandydatów. `WindowsMoonlightFiles` pomija teraz tylko ten wpis. Etap dev odrzucił to jako BH4 i EC1. Macierz mówi „wyjątek: następny krok”, a poprawka jest mała.
- `[patch]` `[low]` A5, E6: `InstallLocation` bez pełnej ścieżki (na przykład `""`) dawał szukanie `Moonlight.exe` w bieżącym folderze. Taki kandydat odpada. Filtr po `DisplayName` z A5 odrzucony: kształt wpisu nie jest potwierdzony, a o wyborze decyduje `ProductName`.
- `[patch]` `[low]` E9: gdy pierwszy wynik wyszukiwania to brak, a Moonlight nigdy nie było, kafelek działającego okna znikał. Kafelek zostaje teraz do końca okna.
- `[patch]` `[low]` A12, E14: `openTextField` przyjmował wewnętrzny wpis `link`. Core odpowiada teraz `unknownApp`, tak jak przy `setTileHidden`.
- `[patch]` `[low]` E16: lista wyboru Moonlight zamykała się, gdy z listy zniknął komputer, którego strona była otwarta wcześniej. Lista zostaje otwarta.

Poprawki testów (kod był dobry, brakowało dowodu):

- `[patch]` `[medium]` A13, V2, V3: prawdziwy odczyt `ProductName` i wersji (zasób wersji biblioteki testów) i prawdziwy odczyt rejestru (tymczasowy klucz w `HKCU`, także wpis bez prawa odczytu). Kształt wpisu instalatora Moonlight zostaje do odbioru na UM760.
- `[patch]` `[medium]` V5: start podaje hostom znaleziony program przed pierwszą sondą.
- `[patch]` `[medium]` V6: `CompositionRoot` podaje routerowi port, a pierwszemu snapshotowi `MoonlightSeen` i wynik wyszukiwania.
- `[patch]` `[medium]` V7: `MoonlightHost` bierze nową ścieżkę przy drugim starcie.
- `[patch]` `[low]` V8: komunikat `settings` zmienia się razem z brakiem i powrotem Moonlight.
- `[patch]` `[low]` V9: „Odśwież listę” kończy się dopiero po ostatniej odpowiedzi.
- `[patch]` `[medium]` V10: spóźniona odpowiedź starego wyszukiwania nie przywraca starego programu.
- `[patch]` `[medium]` V11: druga zmiana w czasie pierwszej nie dostaje fałszywego „Zapisano”.
- `[patch]` `[low]` V12: pierwszy snapshot z ręcznym `apps.json`.
- `[patch]` `[low]` V13: wpis `moonlightProgram` w logu pętli ma tylko stan, wersję i źródło.

Odłożone (wpisy w `deferred-work.md`):

- `[defer]` `[medium]` A1, E1, E2, E3, E17, V1: **DW-NEW-3.8-1**. `MoonlightHost` zapisuje pełną ścieżkę wybranego programu w logu przy **każdym** udanym starcie (`appLaunch.commandLine`), a nie tylko w rzadkim wyścigu. Ocena IA5 z etapu dev była więc błędna. „Always” tego planu zabrania pełnej ścieżki w logu, a „Never” zabrania zmiany w `MoonlightHost.cs`, więc ta sesja nie zmieniła tego pliku.
- `[defer]` `[low]` A7, E15: **DW-NEW-3.8-2**. Otwarty ekran komputera nie ma stanu dla braku Moonlight. Zamknięcie ekranu ukryłoby tekst z UX-49, więc potrzebna jest decyzja UX.

Odrzucone:

- `[reject]` A2 (fałszywa): strona kafelka znikniętego komputera nie pokazuje innego kafelka. Zmiana listy komputerów wysyła `settings`, a `settingsArrived` wraca wtedy do panelu.
- `[reject]` A3, E10: OK na obecnym programie nie zapisuje nic, także gdy zapisany wybór wskazuje brakujący plik. Tak mówi kryterium tego planu, a kolejność źródeł daje pierwszeństwo wyborowi, gdy jego plik wróci.
- `[reject]` A6, E5: powtarzany `warn` wymaga trwałego błędu odczytu. Nieczytelny wpis „Aplikacji” nie daje już `warn`. Wyszukiwanie co 30 s to decyzja „Kiedy Core czyta program znowu”.
- `[reject]` A8, E12: nieudane otwarcie strony Moonlight bez tekstu. Macierz wymaga tu `IgnoredIntent` i restartu przy następnym OK.
- `[reject]` A9, E13: okno Edge z wpisu `link` zostaje w tle. To znane ryzyko planu.
- `[reject]` A10: brak limitu czasu w Core. Pytanie o plik na martwym udziale kończy się po limicie Windows, a port ma własny wątek.
- `[reject]` A11, E8: brak wpisu o odrzuconym programie z `settings.json`. AD-29 i INV-7 wymagają `ProductName` „Moonlight”, a log ma `state` i `source`.
- `[reject]` E7: plik nieczytelny w czasie aktualizacji Moonlight. Macierz mówi „następny krok”, a następna kontrola naprawia stan.
- `[reject]` E11: spóźniony pierwszy wynik nie powtarza sondy. OK na kafelku i tak przejmuje żywego klienta przed startem.
- `[reject]` E18: `warn` portu poza listą w `HostSessionRaceTests`. Ten test pilnuje hostów sesji, a nazwy wpisów portu sprawdza `MoonlightProgramPortTests`.

**Weryfikacja (ALDER, 2026-12-28, pod mutexem `Local\MediaStation.Gate`).** Logi stoją w `%TEMP%\mediastation-briefs\`.

Przebieg 1, `7a80a22f` z niezacommitowanymi poprawkami:

| Komenda | Kod | Wynik |
| --- | --- | --- |
| `npm run contracts`, `npm run typecheck`, `npm run build:shell` | 0 | `3.8-review-contracts-1.log`, `3.8-review-typecheck-1.log`, `3.8-review-build-shell-1.log` |
| `npm test` | 0 | `3.8-review-test-web-1.log`, 2902 testy |
| `npm run test:edge` | 0 | `3.8-review-test-edge-1.log`, 180 testów |
| `dotnet build MediaStation.slnx` | 0 | `3.8-review-build-1.log` |
| `dotnet test --filter "Category!=Desktop"` | 2 | `3.8-review-test-dotnet-1.log`, 1 czerwony z 8268 |

- Czerwony: `MoonlightProgramPortTests.An_entry_of_Apps_names_the_program(installLocation: "C:", …)`. Nowy przypadek miał złe oczekiwanie: `Path.Combine("C:", …)` daje pełną ścieżkę `C:\Moonlight.exe`. Przypadek ma teraz ścieżkę względną do dysku (`C:Test`). Kod produkcyjny bez zmiany.

Przebieg 2, commit `eb5eab38` (po przebiegu 1 zmienił się tylko ten test, więc bez powtórki `web/`):

| Komenda | Kod | Wynik |
| --- | --- | --- |
| `dotnet build MediaStation.slnx` | 0 | `3.8-review-build-2.log` |
| `dotnet test --filter "Category!=Desktop"` | 0 | `3.8-review-test-dotnet-2.log`, 8268 testów, 0 czerwonych |
| `git diff --stat 5fb45cbb…` dla plików zakazanych | 0 | pusty wynik |

- Poza mutexem biegła jedna kompilacja `dotnet build -p:SkipWebBuild=true`, kod 0.
- Pełna bramka nie biegła: dowodzi jej bramka scalenia.
- Punkty live biletu: `not-applicable`, powód `live checks off`.
