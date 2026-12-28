---
title: 'MediaStation.exe rejestruje, zamyka i uruchamia instalację, a ponowna instalacja nie włącza startu z Windows'
type: feature
ticket: '2'
created: '2026-12-27'
status: built
baseline_revision: '2241659a7fbd6efad7aa775e9ae59c472de22b20'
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
warnings: []
deferred:
  - summary: >-
      DW-NEW-6.2-1: event zamknięcia jest jeden na sesję Windows, więc `--shutdown` jednej instalacji zamyka też aplikację innej.
    evidence: |-
      Supervisor i aplikacja każdej instalacji czekają na `Local\MediaStation.Shutdown` (AD-32, E06-REQ-03). Zabicie dotyczy tylko folderu instalacji, event nie.
    location: >-
      src/MediaStation.Core/Install/InstallDefaults.cs (ShutdownEventName)
    severity: medium
  - summary: >-
      DW-NEW-6.2-2: `--register` włącza start z Windows, gdy użytkownik wyłączył całe zadanie w Harmonogramie.
    evidence: |-
      `ScheduledTaskRegistration.Read` czyta tylko `Enabled` wyzwalacza. E06-REQ-04 i AD-32 nie opisują zadania wyłączonego w całości.
    location: >-
      src/MediaStation.App/Platform/System/ScheduledTaskRegistration.cs (Read)
    severity: medium
  - summary: >-
      DW-NEW-6.2-3: nic nie sprawdza `--shutdown` na prawdziwym supervisorze i aplikacji ani tego, czy Edge i Moonlight działają dalej.
    evidence: |-
      Połączenia pilnują tylko testy tekstu źródeł, a zabicie też daje kod 0. Przesłanka o jobie Harmonogramu (DW-356, DW-401) jest niesprawdzona.
    location: >-
      src/MediaStation.App/Setup/ShutdownMode.cs
    severity: medium
---

<intent-contract>

## Intent

**Traces:** E06-REQ-01, E06-REQ-02, E06-REQ-03, E06-REQ-04, E06-REQ-05, E06-REQ-16; OKR-3; INV-5, INV-7, INV-8

**Problem:** Reguły instalacji zna dziś tylko `tools/install.ps1`. Skrypt rejestruje zadanie od nowa z włączonym wyzwalaczem, więc ponowna instalacja po cichu włącza start z Windows (DW-597), a instalator z biletu 6.4 nie ma czego wywołać.

**Approach:** `MediaStation.exe` dostaje tryby bez okna `--register`, `--shutdown` i `--launch` (AD-32). `tools/install.ps1` rozpakowuje paczkę i woła `--register`. Supervisor i aplikacja czekają na event `Local\MediaStation.Shutdown`. Po pierwszej gotowości aplikacja poprawia wpis „Aplikacje” i skrót.

## Boundaries & Constraints

**Always:**
- INV-5: IF aplikacja się aktualizuje, THEN zachować kafelki i logowanie do Netflixa bez zmian. Tryby tworzą tylko brakujące katalogi danych i niczego w nich nie zmieniają (poza wpisem w `logs\`).
- INV-7: nadal czytać wartości techniczne, które użytkownik edytuje ręcznie w plikach.
- INV-8: spełniać linie Constraints specu MVP, których inicjatywa nie zmienia.
- Handoff aktualizacji przepina tylko akcję zadania. `--supervise`, `--check-config` i kody wyjścia 0–19 zostają bez zmian.
- Zadanie jest ostatnim krokiem rejestracji. Jedyną wartością „startu z Windows” jest `Enabled` wyzwalacza „at logon”.
- `--shutdown` zabija tylko procesy, których pełna ścieżka to `<katalog instalacji>\<poprawna nazwa wersji>\MediaStation.exe`. Tożsamość (czas startu i ścieżkę) sprawdza jeszcze raz tuż przed zabiciem. Edge, Moonlight i programy Windows zostają.
- Wpis i skrót powstają tylko dla folderu `%LOCALAPPDATA%\Programs\MediaStation` i zadania `MediaStation`.
- Tryby nie biorą mutexu instancji, nie otwierają okna i nie startują Orchestratora, hooka ani WebView2 (AD-2, AD-32).
- Core nie robi I/O. Czas idzie tylko przez `TimeProvider`.
- Testy używają folderów tymczasowych, atrapy Harmonogramu, prywatnego pliku rejestru i własnej nazwy eventu. Żaden test nie dotyka prawdziwego zadania, rejestru, skrótu, danych ani eventu `Local\MediaStation.Shutdown`.
- Bilet 4.1 ma pierwszeństwo w `CompositionRoot.cs`. Zmiana w tym pliku ma być mała, a przy kolizji ten bilet się dopasowuje.

**Never:**
- `--unregister` i kod 23 (6.3); okno instalatora, `--autostart-state` i kod 24 (6.4).
- Instalacja, odinstalowanie, start aplikacji, Edge z oknem, `tools/live-run.ps1` albo live check na ALDER.
- Zatrzymanie zadania w Harmonogramie, zabijanie po samej nazwie procesu albo zabijanie drzewa procesów.
- Drugi czytelnik `install.json` albo druga lista reguł zadania w PowerShell.
- Zmiana AD-32, UX albo specu.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E06-REQ-01 | Świeży katalog, instalacja domyślna | `--register`, brak zadania | `config`, `data`, `profiles`, `logs`; `install.json`; wpis; skrót z `--launch`; zadanie zapisane ostatnie; kod 0 | brak |
| E06-REQ-01 | Inny katalog albo inne zadanie | `--register --data-root D --task-name T` | katalogi w `D`, `install.json` z `dataRoot` i `taskName`, zadanie `T`; bez wpisu i skrótu; kod 0 | brak |
| E06-REQ-01 | Naprawa | błędny `install.json` | plik zapisany od nowa; kod 0 | błąd starego pliku nie zatrzymuje trybu |
| E06-REQ-01 | Błąd przed zadaniem | katalog, `install.json`, wpis albo skrót odmawia zapisu | zadanie bez zmian | kod 22 i `error registerFailed` z nazwą kroku |
| E06-REQ-01 | Błąd zadania | Harmonogram odmawia odczytu albo zapisu | istniejące zadanie bez zmian | kod 22 |
| E06-REQ-01 | Exe poza katalogiem wersji | folder exe nie jest poprawną nazwą wersji | zero zapisów | kod 22, powód na stderr |
| E06-REQ-02 | Nowsza wersja | `--register --check`, zadanie wskazuje istniejące exe nowszej wersji | kod 20, zero zapisów | brak |
| E06-REQ-02 | Równa, starsza, brak zadania, brak pliku exe z zadania albo obca akcja | `--register --check` | kod 0, zero zapisów | brak |
| E06-REQ-02 | Harmonogram nie odpowiada | `--register --check` | zero zapisów | kod 22 |
| E06-REQ-03 | Zwykłe zamknięcie | event istnieje, procesy kończą się przed 15 s | kod 0, zero zabić | brak |
| E06-REQ-03 | Brak procesów | żaden proces z katalogu instalacji | kod 0, event bez zmian | brak |
| E06-REQ-03 | Proces nie reaguje | event istnieje, procesy żyją po 15 s | koniec supervisorów, potem reszty; kod 0 | brak |
| E06-REQ-03 | Wersja sprzed zmiany | procesy żyją, eventu nie ma | zabicie od razu w tej samej kolejności; kod 0 | brak |
| E06-REQ-03 | Proces nadal żyje | zabicie nie działa | procesy wymienione w logu | kod 21 |
| E06-REQ-03 | Obcy proces | `MediaStation.exe` z innego katalogu, z podkatalogu, z folderu bez nazwy wersji; PID użyty ponownie; ścieżka nieczytelna | proces żyje | `warn shutdownProcessSkipped` dla nieczytelnej ścieżki |
| E06-REQ-04 | Zachowany wybór | brak `--autostart`, wyzwalacz „at logon” wyłączony albo włączony | wartość zostaje | brak |
| E06-REQ-04 | Pierwsza instalacja | brak zadania albo brak wyzwalacza „at logon” | wyzwalacz włączony | brak |
| E06-REQ-04 | Życzenie | `--autostart on` albo `off` | podana wartość | inna wartość: kod 2 |
| E06-REQ-05 | Nowa wersja gotowa | instalacja domyślna, wpis i skrót ze starą wersją | nowe `DisplayVersion`, ścieżka exe i cel skrótu; `info arpUpdated` | brak |
| E06-REQ-05 | Bez zmian | inna instalacja, brak wpisu i skrótu albo wartości już dobre | zero zapisów | brak |
| E06-REQ-05 | Błąd rejestru albo skrótu | zapis rzuca wyjątek | druga część poprawiona, aplikacja startuje dalej | `warn arpUpdateFailed` z nazwą części |
| E06-REQ-16 | Skrypt | `install.ps1` z paczką testową | jedno wywołanie rozpakowanego exe z `--register` | kod exe różny od 0: skrypt kończy się 1 i podaje kod |
| INV-8 | Złe argumenty | powtórzona opcja, nieznana opcja, brak wartości, względny `--data-root`, `--shutdown x` | zero zapisów | kod 2 |

</intent-contract>

## Code Map

Core:
- `src/MediaStation.Core/Cli/CliArgs.cs` -- `CliMode` i `CliArgs.Parse`. Łańcuch `is SmokeFlag or … or CheckConfigFlag` stoi w czterech miejscach (ok. 187, 210, 240, 269).
- `src/MediaStation.Core/Cli/StartDecision.cs` -- `Decide` ma jawne ramię dla każdego trybu. Wzór wczesnego rozpoznania: `TryGetCheckConfig`.
- `src/MediaStation.Core/Cli/ExitCode.cs` -- ostatnia wartość 19. Lista przypięta w `tests/MediaStation.Core.Tests/ExitCodeTests.cs`.
- `src/MediaStation.Core/Supervise/SupervisorRun.cs` -- `SupervisorPorts` (169–178); pętla od 233; `SessionEnd` czytany przed startem (236), po wyjątku startu (252) i po wyjściu dziecka (296); handoff 301; próba 306; backoff `Task.Delay` 276 i 348; `EndOnSessionEnd` jako wzór wpisu. `SwitchAsync`, `ObserveAsync` i `RestoreTask`: nie zmieniać.
- `src/MediaStation.Core/Install/DataRootResolution.cs` -- `SchemaVersion`, `DefaultFolderName`, jedyny czytelnik formatu `install.json`; format zapisu musi przez niego przejść.
- Do użycia: `Supervise/VersionFolder.cs` (`ExeName`, `NormalizeRoot`, `IsValidName`), `VersionOrder.Compare`, `InstallContext`, `Config/WindowsPaths.cs` (`IsFullyQualified`).

App:
- `src/MediaStation.App/CompositionRoot.cs` -- `Start` (82–196): `--check-config` kończy się przed `ResolveDataRoot()`; `StartRun(app, log, time);` i `AttachStopLogging(app, log);` stoją obok siebie (180–181); `ReadinessGate` 335; `readinessGate.Attach(preferences.OpenWrites, loop.Post);` 601; warunek zainstalowanego dziecka pod supervisorem 604; `AppVersion()` na końcu. W pliku wolno mieć tylko jedno `SpecialFolder.LocalApplicationData`, `InstallFileReader.Read(` i `new JsonLinesLog(` (`CompositionRootStartupOrderTests`).
- `src/MediaStation.App/Config/ReadinessGate.cs` -- `Run()` idzie raz, po decyzji o gotowości; nie idzie, gdy zapisy są wstrzymane.
- `src/MediaStation.App/Supervise/SuperviseMode.cs` -- buduje porty. `SuperviseModeSourceTests` przypina: `sessionEnd` ostatni, `new ProbationFileStore(probationFile),` przed `configBlocked,`, bez `SingleInstance`, `LoadConfig`, `ConfigDir`, `WebView2` i `ShellWindow`.
- `src/MediaStation.App/Supervise/SupervisorHandoffPlatform.cs` -- `NamedReadinessEvent(string name)`: event manual-reset z czekaniem; do użycia dla eventu zamknięcia.
- `src/MediaStation.App/Supervise/ApplyVersionMode.cs` -- wzór trybu bez okna z pracą poza dispatcherem i `app.Shutdown(kod)`.
- `src/MediaStation.App/Supervise/AtomicFile.cs` -- zapis atomowy dla `install.json`.
- `src/MediaStation.App/Platform/System/ScheduledTaskAction.cs` (`CreateService`, `WithRootFolder`), `ScheduledTaskTrigger.cs` (typ 9), `AutostartPort.cs` (brak zadania: `FileNotFoundException` albo HResult `0x80070002`).
- `src/MediaStation.App/Platform/System/Win32ProcessIdentity.cs` (`TryGet(pid)`: czas startu i ścieżka), `ProcessCommandLines.cs`, `WindowsCommandLine.cs` (`Arguments`).
- `src/MediaStation.App/Platform/System/NativeMethods.txt` -- lista CsWin32; brakuje `IShellLinkW`, `ShellLink` i `IPersistFile`.

Skrypty i testy:
- `tools/install.ps1` -- kroki 1–2 zostają; kroki 3 (katalogi), 4 (`install.json`) i 5 (zadanie) przechodzą do exe. Kody 0/1 i tekst „already installed” zostają.
- `tests/MediaStation.Core.Tests/InstallScriptTests.cs` -- sterownik z zaślepkami, porównanie prawdziwych katalogów przed biegiem i po nim, kotwica `Register-ScheduledTask -TaskName $TaskName`.
- `tests/MediaStation.App.Tests/` -- `FakeScheduler.cs`; `SupervisorStandIn.cs` i `StartupHook.cs` (exe testów w roli, przez `DOTNET_STARTUP_HOOKS`); wzór procesu z kopii `PING.EXE` o nazwie `MediaStation.exe`: `VersionFolderStoreTests.cs:331`. Źródła App są linkowane w `.csproj`.
- `new SupervisorPorts(` poza App: `tests/MediaStation.App.Tests/SupervisorStandIn.cs:64`, `tests/MediaStation.Core.Tests/SupervisorRunTests.cs:430`.
- `tests/MediaStation.Core.Tests/PreferencesSourceTests.cs:36` -- wzorzec z `readinessGate.Attach(preferences.OpenWrites, loop.Post);`.
- `tools/MediaStation.Checks.psm1` -- `Get-TaskProblems` (1283) i `Get-InstallJsonProblems` (1330) są kontraktem kształtu zadania i pliku. Nie zmieniać.
- `tools/check-install.ps1:550-566` -- krok 3 instaluje bez `-DataRoot` i przekierowuje `$env:LOCALAPPDATA`. Exe czyta folder z Windows, nie ze zmiennej, więc po zmianie ten bieg trafiłby w dane użytkownika.
- `tools/coverage-map.json` -- wpisy `InstallScriptTests` w ok. 555, 563–564, 610, 666, 776 i 802.
- Inne checki wołają `install.ps1` tylko z paczką z bieżącego kodu i zawsze z `-DataRoot`.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Cli/ExitCode.cs`, `tests/MediaStation.Core.Tests/ExitCodeTests.cs` -- dodaj `NewerInstalled = 20`, `ShutdownFailed = 21`, `RegisterFailed = 22` i przypnij je -- kody są kontraktem instalatora.
- [x] `src/MediaStation.Core/Cli/CliArgs.cs`, `src/MediaStation.Core/Cli/StartDecision.cs`, `tests/MediaStation.Core.Tests/CliArgsTests.cs`, `tests/MediaStation.Core.Tests/StartDecisionTests.cs` -- dodaj `CliMode.Register(Check, DataRoot, TaskName, Autostart)`, `CliMode.Shutdown` i `CliMode.Launch`, jawne ramiona w `Decide` bez mutexu i jedną metodę `IsModeFlag` zamiast czterech łańcuchów -- parser jest jedynym miejscem składni.
- [x] `src/MediaStation.Core/Install/InstallDefaults.cs`, `InstallFileText.cs`, `NewerInstalled.cs`, `OwnProcesses.cs` i ich testy w `tests/MediaStation.Core.Tests/` -- dodaj reguły: czy instalacja jest domyślna; tekst `install.json`; czy zadanie wskazuje nowszą wersję; które procesy są własne i w jakiej kolejności je kończyć -- czyste reguły dają się sprawdzić bez Windows.
- [x] `src/MediaStation.Core/Supervise/SupervisorRun.cs`, `tests/MediaStation.Core.Tests/SupervisorRunTests.cs` -- dodaj port `Shutdown` (`IReadinessEvent`) przed `SessionEnd`; czytaj go przed startem dziecka, po wyjątku startu, po wyjściu dziecka i po nieudanym handoffie; event budzi też oba czekania backoffu; bieg pisze `info superviseShutdown` i kończy się kodem 0, a pliki próby i odrzuconych wersji zostają bez zmian -- koniec na życzenie nie jest nieudanym startem.
- [x] `src/MediaStation.App/Setup/SetupMode.cs` -- dodaj jeden punkt wejścia trzech trybów: katalog instalacji z położenia exe, log w `logs\` katalogu danych i mapowanie na kod wyjścia -- `CompositionRoot` dostaje jedno wywołanie.
- [x] `src/MediaStation.App/Setup/RegisterMode.cs`, `src/MediaStation.App/Platform/System/ScheduledTaskRegistration.cs`, `tests/MediaStation.App.Tests/RegisterModeTests.cs`, `tests/MediaStation.App.Tests/FakeScheduler.cs` -- dodaj kroki rejestracji w stałej kolejności, `--check` i zapis zadania przez COM z regułą `Enabled`; rozszerz atrapę o `NewTask`, `Create` i `Run` -- E06-REQ-01, E06-REQ-02, E06-REQ-04.
- [x] `src/MediaStation.App/Setup/InstallEntry.cs`, `src/MediaStation.App/Setup/StartMenuShortcut.cs`, `src/MediaStation.App/Platform/System/NativeMethods.txt`, `tests/MediaStation.App.Tests/InstallEntryTests.cs` -- dodaj zapis i odczyt wpisu „Aplikacje” oraz skrótu; klucz główny rejestru i folder skrótów przychodzą z zewnątrz -- to są szwy testów.
- [x] `src/MediaStation.App/Setup/ShutdownMode.cs`, `src/MediaStation.App/Setup/InstallProcesses.cs`, `tests/MediaStation.App.Tests/ShutdownModeTests.cs` -- dodaj event, czekanie 15 s, dwa kroki zabicia i strażnika tożsamości; testy z zaślepką procesów i sztucznym czasem oraz jeden test na kopiach `PING.EXE` w folderze tymczasowym: własny proces ginie, obcy żyje -- E06-REQ-03 i ryzyko `high`.
- [x] `src/MediaStation.App/Setup/LaunchMode.cs`, `tests/MediaStation.App.Tests/LaunchModeTests.cs` -- uruchom zadanie z `install.json` na żądanie; działające zadanie (`0x8004131F`) to sukces -- skrót działa przy wyłączonym wyzwalaczu.
- [x] `src/MediaStation.App/Supervise/SuperviseMode.cs`, `src/MediaStation.App/Setup/ShutdownListener.cs`, `tests/MediaStation.App.Tests/SupervisorStandIn.cs`, `tests/MediaStation.Core.Tests/SuperviseModeSourceTests.cs` -- podłącz event do portów supervisora i dodaj słuchacza, który w dziecku woła zwykłe `app.Shutdown(0)`; atrapa supervisora dostaje event o własnej nazwie -- obie strony kończą się same.
- [x] `src/MediaStation.App/Setup/InstallEntryRefresh.cs`, `src/MediaStation.App/Config/ReadinessGate.cs`, `tests/MediaStation.App.Tests/InstallEntryRefreshTests.cs`, `tests/MediaStation.Core.Tests/ReadinessGateTests.cs` -- popraw wpis i skrót po gotowości, na osobnym wątku STA w tle; `Attach` dostaje trzeci, opcjonalny krok -- E06-REQ-05.
- [x] `src/MediaStation.App/CompositionRoot.cs`, `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs`, `tests/MediaStation.Core.Tests/PreferencesSourceTests.cs` -- wywołaj `SetupMode` zaraz po `--check-config`, a przed `ResolveDataRoot()`; włącz słuchacza po `AttachStopLogging(app, log);`; podaj krok po gotowości tylko zainstalowanemu dziecku pod supervisorem; zmień tylko te wzorce testów, które to obejmuje -- błędny `install.json` nie może zatrzymać naprawy.
- [x] `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj`, `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` -- zlinkuj nowe pliki App, których używają testy -- projekty testów nie mają referencji do App.
- [x] `tools/install.ps1` -- zastąp kroki 3–5 jednym `Start-Process -FilePath $exePath -Wait -PassThru` z `--register --task-name <nazwa>` i, gdy podano `-DataRoot`, z `--data-root <katalog>`; cytuj argumenty według reguł wiersza poleceń Windows, także przy `\` na końcu ścieżki; popraw opis w nagłówku -- E06-REQ-16.
- [x] `tests/MediaStation.App.Tests/InstallScriptTests.cs`, `tests/MediaStation.App.Tests/RegisterStandIn.cs`, `tests/MediaStation.App.Tests/StartupHook.cs` -- przenieś klasę z `MediaStation.Core.Tests` bez zmiany nazw czterech testów instalacji; zaślepka `Start-Process` zapisuje exe i argumenty, a potem uruchamia exe testów w roli z prawdziwym `RegisterMode`, stanem zadania w pliku i folderami tymczasowymi; wszystkie komendy zadań kończą bieg kodem 99, więc test strażnika dostaje nową nazwę i kotwicę przy `Start-Process` -- jeden test przechodzi od skryptu do reguł rejestracji.
- [x] `tests/MediaStation.App.Tests/InstallScriptTests.cs` -- dodaj test „wyłączony wyzwalacz zostaje wyłączony po `install.ps1`” oraz testy kodu exe różnego od 0 i kodu 2; pokaż raz, że test DW-597 jest czerwony na `install.ps1` z commita `29029158` z zaślepką, która zapisuje włączony wyzwalacz, i zapisz ten bieg w planie -- DW-597.
- [x] `tools/check-install.ps1` -- usuń z kroku 3 bieg bez `-DataRoot`, zmienną `$defaultTaskName` i jej sprzątanie (439, 550–565, 687); popraw opis w nagłówku; ten przypadek sprawdza dalej `InstallScriptTests` na folderze tymczasowym -- live check nie może pisać do danych użytkownika.
- [x] `tools/coverage-map.json` -- zmień przedrostek przeniesionych testów na `MediaStation.App.Tests` i popraw `reason` tam, gdzie opis zaślepki zadania jest już nieprawdziwy -- mapa ma mówić prawdę.
- [x] `docs/release.md` -- dodaj po angielsku sekcję o trzech trybach i kodach 20–22 -- zespół i bilet 6.4 czytają ten kontrakt.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- ustaw DW-597 na `status: closed` z `resolution:` i commitem -- bilet zamyka ten wpis.
- [x] Ten plan, `## Implementation Notes` -- zapisz przegląd ścieżek zabicia: każde miejsce z `Kill(` w `src/MediaStation.App/Setup/`, warunek, który je chroni, i test, który to sprawdza -- kontrola ponad kryteria z biletu.

**Acceptance Criteria:**
- E06-REQ-01: WHEN `--register` kończy się kodem 0, `DataRootResolution` shall przeczytać zapisany `install.json` jako poprawny, z tym samym katalogiem danych i nazwą zadania.
- E06-REQ-01: WHEN `--register` zapisuje zadanie, zadanie shall mieć jeden wyzwalacz „at logon” użytkownika, akcję `<exe> --supervise` z folderem wersji jako katalogiem roboczym, sesję interaktywną bez podniesienia praw, brak limitu czasu, priorytet 4, brak warunków baterii i `IgnoreNew`.
- E06-REQ-01: IF krok przed zadaniem się nie uda, THEN liczba rejestracji w atrapie Harmonogramu shall wynosić 0, a kod wyjścia 22.
- E06-REQ-02: WHEN `--register --check` kończy się dowolnym kodem, drzewo folderów testu, plik rejestru i stan zadania shall być takie same jak przed biegiem.
- E06-REQ-03: WHEN event zamknięcia jest ustawiony, supervisor shall skończyć się kodem 0 i nie uruchomić następnego dziecka, także w czasie backoffu i po nieudanym handoffie.
- E06-REQ-03: WHEN event zamknięcia jest ustawiony w czasie próby nowej wersji, supervisor shall zostawić plik próby i listę odrzuconych wersji bez zmian.
- E06-REQ-03: WHILE nie minęło 15 s od ustawienia eventu, `--shutdown` shall nie zabić żadnego procesu.
- E06-REQ-03: WHEN dowolny przypadek `--shutdown` się kończy, każdy proces spoza `<katalog instalacji>\<wersja>\MediaStation.exe` shall nadal działać.
- E06-REQ-04: WHEN `tools/install.ps1` biegnie drugi raz na folderze tymczasowym z wyłączonym wyzwalaczem, wyzwalacz shall zostać wyłączony (Verify biletu, DW-597).
- E06-REQ-05: IF poprawka wpisu się nie uda, THEN `ReadinessReported` shall mimo to dojść do pętli.
- E06-REQ-16: WHEN `tools/install.ps1` kończy się kodem 0, sterownik testu shall zapisać dokładnie jedno wywołanie rozpakowanego exe z `--register` i zero komend modułu `ScheduledTasks`.
- INV-5: WHEN `--register` biegnie na istniejącym katalogu danych, pliki w `config`, `data` i `profiles` shall zostać bajt w bajt takie same.
- INV-7: WHEN tryby i zmiany supervisora są gotowe, testy odczytu `apps.json`, `input.json` i `settings.json` shall przejść bez zmian w tych testach.
- INV-8: WHEN proces dostaje argumenty sprzed tego biletu, istniejące testy parsera i kodów wyjścia shall przejść bez zmiany oczekiwanych wartości.
- OKR-3: WHEN `--register` biegnie z rozpakowanej wersji, MediaStation shall skończyć rejestrację bez pytania użytkownika i bez okna.

## Implementation Notes

- note 6.4: AppId Inno musi być `MediaStation`, bo `--register` pisze klucz `Uninstall\MediaStation_is1`. Inny AppId da dwa wpisy.
- note 6.4: `--register` nie pisze `UninstallString`. Windows może więc nie pokazać wpisu po samym `install.ps1`; wartość daje Inno.
- note 6.4: przy naprawie instalacji z własnym katalogiem danych podaj `--data-root` z obecnego `install.json`.

Dev, 2026-12-27 (auto), ran on ALDER:

- Nowy kod trybów jest w `src/MediaStation.App/Setup/` i w `ScheduledTaskRegistration.cs`. Reguły bez I/O są w `src/MediaStation.Core/Install/`.
- Testy parsera i decyzji startu są w nowym `SetupCliTests.cs`. Testy poprawki po gotowości są w `InstallEntryTests.cs`, nie w osobnym `InstallEntryRefreshTests.cs`. Słuchacz ma `ShutdownListenerTests.cs`. Prywatny plik rejestru i foldery testu daje `SetupSandbox.cs`.
- Nazwa eventu zamknięcia jest jedna dla sesji (AD-32). `--shutdown` instalacji, która ma własne procesy, ustawia event także dla aplikacji z innego katalogu w tej sesji. Kod robi to, co mówi AD-32; lukę zgłaszam w handoffie.

Czerwony bieg DW-597 (2026-12-28, ALDER, jeden raz, test tymczasowy, nie w repozytorium): po pierwszej instalacji nowym skryptem wyzwalacz został wyłączony, potem biegł `install.ps1` z commita `29029158` z zaślepkami, które zapisują włączony wyzwalacz. Test nie przeszedł: „DW-597: the old script turned the start with Windows on again”. W tym samym biegu `A_second_install_keeps_the_start_with_Windows_that_the_user_turned_off` przeszedł w obu edycjach PowerShell. Log: `%TEMP%\mediastation-briefs\6.2-dev-targeted-2.log` (commit bazowy `2241659a` z niezacommitowaną zmianą; 127 z 128 testów App zielonych, 483 z 483 testów Core).

Przegląd ścieżek zabicia (`git grep -n "Kill(" -- src/MediaStation.App/Setup`):

| Miejsce | Warunek, który je chroni | Test |
|---------|--------------------------|------|
| `InstallProcesses.Kill`: `process.Kill(entireProcessTree: false)`, jedyne wywołanie systemu | Najpierw otwarty uchwyt, potem `TryGet(pid)`: ten sam czas startu i `OwnProcesses.IsOwn(<katalog instalacji>, ścieżka)`. Inaczej wyjście bez zabicia. | `ShutdownModeTests.A_pid_that_no_longer_names_the_same_process_of_the_folder_is_not_killed`, `Only_the_processes_of_the_install_folder_die` |
| `ShutdownMode.RunAsync`: dwa wywołania prywatnego `Kill` (supervisorzy, potem reszta) | Cele pochodzą tylko z `Scan(<katalog instalacji>)`: bez własnego procesu, tylko `IsOwn`. Potem każdy cel przechodzi przez strażnika wyżej. | `ShutdownModeTests.After_15_seconds_the_supervisors_are_killed_first_and_then_the_rest`, `A_child_that_starts_while_the_supervisor_is_killed_is_killed_too`; `InstallRulesTests.Only_the_program_of_a_version_folder_of_the_root_is_its_own_process` |

Po przeglądzie (2026-12-28) doszły dwa testy na prawdziwych procesach: `ShutdownModeTests.A_killed_process_leaves_the_programs_that_it_started` (kopia `cmd.exe` jako `MediaStation.exe` z dzieckiem `ping.exe`: zabicie nie bierze drzewa procesów) i `A_running_process_with_the_supervise_argument_is_a_supervisor`.

Lista kandydatów produktu to procesy o nazwie `MediaStation`. Sama nazwa nie wystarcza do zabicia. Test, który zabija, dostaje tylko PID procesów, które sam uruchomił (kopie `PING.EXE` w folderze tymczasowym).

Poprawki po przeglądzie, 2026-12-28 (auto), ran on ALDER:

- `SetupMode.Shutdown` jest `internal` i dostaje procesy i nazwę eventu z zewnątrz. Nowy `SetupModeTests.cs` sprawdza kod 2, kody błędu 21 i 1, katalog instalacji (także z `\` na końcu) i bieg przy błędnym `install.json`.
- `RegisterModeTests` ma też przypadek nieudanego kroku `entry`.
- `install.ps1` przy nieudanym `--register` podaje katalog logów. `docs/release.md` i dwa komentarze mówią dokładniej o evencie, kodach 21 i 22, naprawie z własnym katalogiem danych i wpisie „Aplikacje”.

## Plan Change Log

## Review Triage Log

### 2026-12-28 — Review pass
- verdicts: 38 findings — high 0, medium 8, low 26, false 3, maybe-false 1
- findings:
  - `[medium]` `[defer]` Blind: `--shutdown` sięga innych instalacji przez event; `docs/release.md` mówi inaczej — Potwierdzone: jeden event na sesję. Nazwę daje AD-32 i E06-REQ-03, więc kod zostaje: DW-NEW-6.2-1. Zdanie w `docs/release.md` poprawione.
  - `[low]` `[reject]` Blind: `--register` włącza zadanie wyłączone w całości, więc start z Windows wraca — Prawda tylko dla zadania wyłączonego ręcznie w Harmonogramie. E06-REQ-04 i AD-32 każą zachować `Enabled` wyzwalacza, a decyzja planu naprawia całe zadanie, bo wyłączonego zadania nie uruchomi `--launch`. Rzadkie; poprawka to nowa reguła.
  - `[low]` `[reject]` Blind: nieudany krok zadania zostawia `install.json`, wpis i skrót na nowej wersji — Kolejność daje AD-32. Stara wersja uruchomiona zadaniem poprawia wpis i skrót po gotowości; cofanie zapisów to nowy kod.
  - `[low]` `[patch]` Blind: naprawa bez `--data-root` i `--task-name` wraca do domyślnych — Zachowanie jak w dawnym `install.ps1` (AD-17). Dopisane w `docs/release.md`.
  - `[low]` `[reject]` Blind: `install.ps1` nie instaluje starszej paczki; nazwa zadania z `\` daje kod 2 — E06-REQ-16 każe wołać `--register`; nagłówek i komunikat skryptu mówią o kodzie 2. Nazwy z `\` nikt nie używa (decyzja parsera w planie).
  - `[low]` `[patch]` Blind: `install.ps1` gubi powód błędu — Komunikat skryptu podaje teraz katalog logów z wpisem `registerFailed`.
  - `[false]` `[reject]` Blind: proces o nieczytelnej ścieżce (np. z uprawnieniami) daje kod 0 — `PROCESS_QUERY_LIMITED_INFORMATION` czyta też proces z podniesionymi uprawnieniami tego użytkownika. Nieczytelny proces nie należy do instalacji, a wiersz macierzy każe go zostawić z `warn`.
  - `[low]` `[patch]` Blind: lista procesów nie jest ograniczona do sesji, a komentarz mówi inaczej — AD-32 każe zamknąć procesy z katalogu instalacji, więc kod zostaje. Komentarz `InstallProcesses` poprawiony.
  - `[low]` `[patch]` Blind: tabela kodów wyjścia jest niedokładna — Wiersze 21 i 22 w `docs/release.md` poprawione. `--check` z innymi opcjami dopuszcza składnia AD-32.
  - `[low]` `[patch]` Blind: wpis „Aplikacje” bez `UninstallString` może być niewidoczny — Znane (note 6.4). Dopisane w `docs/release.md`.
  - `[low]` `[reject]` Blind: nieudany `--launch` ze skrótu nic nie pokazuje — AD-32: tryby są bez okna, wynik to kod i log.
  - `[low]` `[reject]` Blind: zamknięcie w czasie rollbacku wygląda jak nieudany rollback — Lista odrzuconych jest zapisana przed eventem, a ścieżka porażki zapisuje plik próby od nowa, więc stan zostaje. Zostają tylko dodatkowe wpisy w logu; poprawka to nowe strażniki.
  - `[medium]` `[patch]` Blind: ścieżki produktu bez testu (`SetupMode`, wykrycie supervisora, domyślny katalog danych) — Dodane `SetupModeTests` i test supervisora. Domyślny katalog danych z Windows sprawdza tylko żywy check.
  - `[low]` `[patch]` Blind: DW-597 dalej `open` — Zamknięty w `deferred-work.md`.
  - `[low]` `[reject]` Edge: zadanie wyłączone w całości zostaje włączone — Jak wiersz 2.
  - `[low]` `[reject]` Edge: nazwa zadania z `: * ? " < > |` zapisuje `install.json` przed błędem zadania — Tak było też w dawnym `install.ps1`. Rzadkie; kod 22 i log nazywają krok.
  - `[low]` `[patch]` Edge: naprawa gubi własny katalog danych i nazwę zadania — Jak wiersz 4.
  - `[maybe-false]` `[reject]` Edge: junction, subst albo ścieżka 8.3 ukrywa proces przed `--shutdown` — Trzeba sprawdzić, jaką ścieżkę daje `QueryFullProcessImageName` dla takiego startu. Gdyby to była prawda, waga `low`: instalator ma stały katalog w `%LOCALAPPDATA%`.
  - `[low]` `[patch]` Edge: procesy innej sesji są zabijane bez eventu — Jak wiersz 8 (komentarz).
  - `[low]` `[reject]` Edge: `--shutdown` zabija równoległy `--launch`, `--register` albo drugi `--shutdown` — Instalator woła tryby po kolei; te procesy żyją krótko. Poprawka to nowy filtr.
  - `[low]` `[reject]` Edge: po nieudanym przeniesieniu zostaje `install.json.tmp` — Plik nie szkodzi, a następny udany zapis go zastępuje.
  - `[low]` `[patch]` Edge: DW-597 dalej `open` — Jak wiersz 14.
  - `[medium]` `[patch]` Verification gap: żaden test nie wykrywa zabicia drzewa procesów — Dodany `A_killed_process_leaves_the_programs_that_it_started`.
  - `[medium]` `[patch]` Verification gap: prawdziwe wykrycie supervisora nigdy nie znajduje supervisora — Dodany `A_running_process_with_the_supervise_argument_is_a_supervisor`.
  - `[medium]` `[patch]` Verification gap: nic nie testuje katalogu instalacji w `--shutdown` — Dodany test w `SetupModeTests` z `\` na końcu i bez.
  - `[medium]` `[patch]` Verification gap: nic nie testuje `--shutdown` przy błędnym `install.json` — Ten sam test daje `DataRootResolution.Invalid`.
  - `[low]` `[patch]` Verification gap: nic nie testuje kodu 2 dla złych argumentów trybów — Dodany `Wrong_arguments_end_with_code_2`.
  - `[low]` `[patch]` Verification gap: opis eventu w `docs/release.md` pomija inne instalacje — Poprawiony (jak wiersz 1).
  - `[low]` `[patch]` Intent: DW-597 nie jest zamknięty — Jak wiersz 14.
  - `[medium]` `[defer]` Intent: event zamyka też MediaStation spoza folderu instalacji — Jak wiersz 1: DW-NEW-6.2-1.
  - `[false]` `[reject]` Intent: nieczytelny proces daje 0, a nie 21 — Wiersz macierzy E06-REQ-03 „Obcy proces” każe właśnie tak.
  - `[medium]` `[patch]` Intent: wybór trybu (`SetupMode`) nie ma testu zachowania — Dodany `SetupModeTests`.
  - `[low]` `[reject]` Intent: testy `install.ps1` nie uruchamiają prawdziwego `MediaStation.exe` — App Control na ALDER blokuje świeże niepodpisane exe (Design Notes). Obejmuje to żywy check.
  - `[low]` `[reject]` Intent: koniec supervisora i aplikacji jest testowany w częściach — Tabela Verification biletu prosi o testy L1; połączenia pinują testy źródeł.
  - `[low]` `[reject]` Intent: czerwonego biegu DW-597 nie ma w repozytorium — Bieg i log są zapisane w Implementation Notes. `RegisterModeTests` pilnuje reguły na stałe.
  - `[false]` `[reject]` Intent: poprawka wpisu biegnie przy każdej gotowości i tylko u dziecka supervisora — Obejmuje pierwszą gotowość nowej wersji i pisze tylko przy różnicy; nowa wersja po aktualizacji biegnie pod supervisorem.
  - `[low]` `[patch]` Intent: nie ma testu nieudanego kroku `entry` — Dodany przypadek w `RegisterModeTests`.
  - `[low]` `[reject]` Intent: `check-install.ps1` nie instaluje już bez `-DataRoot` — Celowa zmiana planu: ten bieg pisałby do danych użytkownika. Pokrywa go `InstallScriptTests`.

## Design Notes

Decyzje planu, 2026-12-27 (auto):

- **Parser:** opcje `--register` idą w dowolnej kolejności, każda najwyżej raz. `--data-root` musi być pełną ścieżką. `--task-name` nie może być pusty, zaczynać się od `-` ani mieć `\` lub `/`. Nowe teksty powodów są po angielsku. Powtórzony łańcuch flag konsoliduję, bo trzy nowe tryby zmieniłyby go w czterech miejscach.
- **Rejestracja:** kolejność to katalogi, `install.json` (UTF-8 bez BOM), wpis, skrót, zadanie. Bez `--data-root` plik nie ma pola `dataRoot`, tak jak dziś przy naprawie (AD-17).
- **Zadanie:** nowa definicja przez `NewTask(0)` i rejestracja z flagą 6. Domyślne wartości COM są inne niż w skrypcie (limit 72 h, priorytet 7, warunki baterii), więc kod ustawia je jawnie. Przy kilku wyzwalaczach „at logon” jeden włączony znaczy „włączony”. Nieczytelne istniejące zadanie to kod 22, bo inaczej wybór użytkownika by przepadł. Całe wyłączone zadanie rejestracja naprawia, a wartość wyzwalacza zachowuje.
- **`--check`:** wersję zadania daje nazwa folderu jego exe. Plik exe musi istnieć, żeby zadanie po skasowanej wersji nie zablokowało instalacji. Własną wersję daje exe (`AppVersion()` bez `+…`), bo przy `--check` folder nazywa się `.partial`. Tryb nie pisze nawet logu; powód idzie na stdout albo stderr.
- **Wpis:** klucz `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\MediaStation_is1`, czyli ten, którego użyje Inno z AppId `MediaStation`. Dzięki temu będzie jeden wpis. Wartości: `DisplayName`, `DisplayVersion`, `DisplayIcon` (ścieżka exe), `InstallLocation`. `UninstallString` należy do Inno i MediaStation go nie rusza.
- **Test rejestru:** `RegLoadAppKey` ładuje prywatny plik rejestru z folderu tymczasowego. Próba na ALDER 2026-12-27: zapis i odczyt działa, prawdziwy klucz nie powstał, plik dał się usunąć.
- **Zamykanie:** kolejność to lista własnych procesów bez siebie, event, czekanie, zabicie supervisorów, nowa lista, zabicie reszty, nowa lista. Nowa lista łapie dziecko, które powstało w trakcie. Na koniec po zabiciu jest najwyżej 5 s. Tryb kasuje event przed wyjściem, żeby następny start nie skończył się od razu. Tryb działa też przy błędnym `install.json`; wtedy pisze powód na stderr zamiast do logu.

```csharp
// The guard before each kill: the handle is open first, so the pid cannot change its owner in between.
using var process = Process.GetProcessById(own.Pid);
_ = process.SafeHandle;
if (identities.TryGet(own.Pid) is not { } now || now.StartTime != own.StartTime || !OwnProcesses.IsOwn(installRoot, now.Exe)) return;
process.Kill(entireProcessTree: false);
```

- **Supervisor:** handoff zostaje bez zmian. Gdy event przyjdzie w czasie obserwacji nowego supervisora, nowy supervisor kończy się sam, stary przywraca zadanie jak przy każdym nieudanym handoffie i kończy się na nowym sprawdzeniu.
- **Poprawka po gotowości:** biegnie przy każdej gotowości i pisze tylko przy różnicy, więc naprawia też wpis po cofnięciu wersji. Nie tworzy wpisu ani skrótu, których nie ma. Wpis i skrót to dwie osobne próby.
- **`--launch`:** błędny `install.json` daje kod 10 jak dziś. Brak `install.json` albo błąd Harmonogramu daje `error launchFailed` i ogólny kod 1, bo AD-32 nie podaje kodu.
- **`install.ps1`:** woła tylko `--register`. Nie zamyka aplikacji i nie blokuje starszej wersji, tak jak dziś. Kod 2 z exe znaczy, że paczka jest starsza niż ten tryb; skrypt mówi to wprost.
- **Test skryptu:** paczka testowa ma pusty `MediaStation.exe`, a kontrola aplikacji Windows na ALDER blokuje świeże niepodpisane exe. Dlatego zaślepka uruchamia exe testów w roli.

Ryzyka, których testy tego biletu nie obejmują: jak prawdziwy Harmonogram zapisuje zadanie, czy Windows pokazuje wpis i skrót oraz jak kończy się prawdziwa aplikacja z Edge i Moonlight. Obejmują je kroki live niżej i akceptacja epika na UM760.

## Verification

Bieg na ALDER. Etap planu nie uruchamiał testów, więc nie ma logów testów ani czerwonych testów.

**Commands:**
- `dotnet build` -- expected: kod 0, zero ostrzeżeń.
- `dotnet test --filter "Category!=Desktop"` -- expected: kod 0; raz, cały log do `%TEMP%\mediastation-briefs\6.2-dev-test-<k>.log`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1 -SelfTest` i to samo w `pwsh` -- expected: `SELFTEST PASS`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` i to samo w `pwsh` -- expected: kod 0 i ostatnia linia `All module cases passed.`
- `tools/run-gates.ps1` -- nie biegnie w etapie dev (decyzja użytkownika 2026-12-28, `83e6fce9`). Biegnie przy merge (Epic lead) i w CI. Żaden `verify` ticketu jej nie wymaga.
- `git grep -n "ScheduledTask" -- tools/install.ps1` -- expected: brak komend modułu `ScheduledTasks`.
- `git grep -n "Kill(" -- src/MediaStation.App/Setup` -- expected: tylko miejsca opisane w przeglądzie ścieżek zabicia.

Live (not-applicable: live checks off):
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1 -Manual` -- expected: kroki 2 i 3 potwierdzają kształt zadania z prawdziwego Harmonogramu i ponowną instalację. `not-applicable`, powód `live checks off`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1 -Manual` -- expected: naprawa błędnego `install.json` przez `install.ps1` i handoff jak przed biletem. `not-applicable`, powód `live checks off`.
- Na działającej instalacji uruchom `<katalog instalacji>\<wersja>\MediaStation.exe --shutdown` -- expected: kod 0 przed upływem 15 s, `info superviseShutdown` w logu, zero procesów `MediaStation.exe` z tego katalogu, Edge i Moonlight działają. `not-applicable`, powód `live checks off`.
- Wyłącz start z Windows w ustawieniach, uruchom `tools/install.ps1` z tą samą paczką, potem kliknij skrót MediaStation w menu Start -- expected: ustawienia dalej pokazują „Wyłączone”, a skrót uruchamia aplikację. `not-applicable`, powód `live checks off`.

### Wyniki etapu dev (ALDER)

Logi są w `%TEMP%\mediastation-briefs`.

- `2241659a` ze zmianami roboczymi: bieg wybranych testów (log `6.2-dev-targeted-2.log`). App: 127 ze 128, Core: 483 z 483. Jeden czerwony test był celowy i tymczasowy (DW-597 przed poprawką).
- `5dadb624`: `dotnet build` kod 1 (`CS0246` w `SetupModeTests.cs`, log `6.2-dev-build-0-failed.log`). Poprawka: `395426ad`.
- `395426ad` (log `6.2-dev-verify-1.log`):
  - `npm ci` i `npm run contracts` w `web/`: kod 0.
  - `dotnet build`: kod 0, 0 błędów, 11 ostrzeżeń w plikach sprzed biletu (w tym NU1903 YamlDotNet).
  - `dotnet test --filter "Category!=Desktop"`: kod 2, 8332 testy, 2 czerwone: `SupervisorKillTests.Killing_the_supervisor_leaves_its_child_running_and_starts_nothing_new` i `SupervisorBackoffTests.Every_exit_code_has_a_restart_decision` (log `6.2-dev-test-1-395426ad-red.log`). Poprawka: `6cdda433`.
  - `tools/check-install.ps1 -SelfTest` (5.1 i pwsh 7): kod 0, `SELFTEST PASS: 54 cases`.
  - `tools/check-checks-module.ps1 -NoDesktop` (5.1 i pwsh 7): kod 0, `All module cases passed.`
- `6cdda433`:
  - `tools/run-gates.ps1 -SelfTest` bez mutexu: pwsh 7 kod 0 (386 s), PowerShell 5.1 kod 0 (352 s), w obu `SELFTEST PASS (55 cases)`.
  - `git grep -n "ScheduledTask" -- tools/install.ps1`: kod 1, brak trafień.
  - `git grep -n "Kill(" -- src/MediaStation.App/Setup`: kod 0, tylko `InstallProcesses.cs` (28, 92, 113) i `ShutdownMode.cs` (62, 65, 89, 97).
- `85ae2030` (scalony `master` `09880b1a`, bez konfliktów), pod mutexem (log `6.2-dev-verify-2.log`):
  - `dotnet build`: kod 0 (17 s), 0 błędów, 17 ostrzeżeń w plikach, których bilet nie tworzy ani nie zmienia (w tym NU1903).
  - `dotnet test --filter "Category!=Desktop"`: kod 0 (173 s), 8373 testy, 0 czerwonych (log `6.2-dev-test-2.log`).
- `6889bd58` (zmienia tylko plan, więc kod jest ten sam co w `85ae2030`): kontrole zmienionych ścieżek (`git diff --name-only master...HEAD`, bez zmian z `master`).
  - `src/`, `tests/`: `dotnet test` z `85ae2030` (8373 testy, 0 czerwonych). Typy kontraktu hosta i `web/` są bez zmian, więc testów `web/` nie ma.
  - `tools/check-install.ps1`: `-SelfTest` z `395426ad`; plik jest od tego commita bez zmian.
  - `tools/install.ps1`: `InstallScriptTests` w `dotnet test`. `verify` ticketu pokrywa `A_second_install_keeps_the_start_with_Windows_that_the_user_turned_off`.
  - `tools/coverage-map.json`: `pwsh -NoProfile -NonInteractive -File tools/test-coverage-map.ps1` kod 1 (4 s, log `6.2-dev-coverage-map-1.log`): `MAP covered=33 live-only=263 gap=0`, 64 problemy. Wszystkie 64 to `no inventory for runner`: bieg bez `-InventoryDir`, a inwentarz powstaje tylko w biegu bramki. Innych problemów mapa nie ma. Cztery testy `InstallScriptTests` z nowych wpisów są w `MediaStation.App.Tests` i przeszły w `dotnet test`. Regułę inwentarza udowodni bramka merge.
  - `docs/release.md`, `deferred-work.md`, plan: tekst, bez testów.
  - Pełna bramka: nie biegła (decyzja wyżej). Udowodni ją bramka merge.

## Auto Run Result

Status: built

- Etap: dev (implementacja, weryfikacja, przegląd). Maszyna: ALDER. Baza etapu: `2241659a`. Scalony `master`: `09880b1a`.

### Co powstało

`MediaStation.exe` ma tryby bez okna `--register`, `--shutdown` i `--launch` (AD-32). `tools/install.ps1` rozpakowuje paczkę i woła `--register`. Ponowna instalacja nie włącza startu z Windows (DW-597, zamknięty). Supervisor i aplikacja kończą się na `Local\MediaStation.Shutdown`. Po gotowości aplikacja poprawia wpis „Aplikacje” i skrót.

### Zmienione pliki

- `src/MediaStation.Core/Cli/ExitCode.cs`: kody 20 `NewerInstalled`, 21 `ShutdownFailed`, 22 `RegisterFailed`.
- `src/MediaStation.Core/Cli/CliArgs.cs`: składnia trzech nowych trybów.
- `src/MediaStation.Core/Cli/StartDecision.cs`: decyzja startu dla nowych trybów.
- `src/MediaStation.Core/Install/InstallDefaults.cs`: domyślne nazwy, ścieżki i nazwa eventu.
- `src/MediaStation.Core/Install/InstallFileText.cs`: treść `install.json`.
- `src/MediaStation.Core/Install/NewerInstalled.cs`: porównanie wersji dla `--check`.
- `src/MediaStation.Core/Install/OwnProcesses.cs`: reguła własnego procesu instalacji.
- `src/MediaStation.Core/Supervise/SupervisorRun.cs`: koniec bez wznowienia po evencie.
- `src/MediaStation.App/Setup/SetupMode.cs`: wybór trybu.
- `src/MediaStation.App/Setup/RegisterMode.cs`: kroki rejestracji, zadanie na końcu.
- `src/MediaStation.App/Setup/ShutdownMode.cs`: event, 15 s, dwa kroki zabicia.
- `src/MediaStation.App/Setup/InstallProcesses.cs`: lista procesów i zabicie ze strażnikiem tożsamości.
- `src/MediaStation.App/Setup/ShutdownListener.cs`: czekanie aplikacji na event.
- `src/MediaStation.App/Setup/LaunchMode.cs`: uruchomienie przez zadanie.
- `src/MediaStation.App/Setup/InstallEntry.cs`: wpis „Aplikacje”.
- `src/MediaStation.App/Setup/InstallEntryRefresh.cs`: poprawka wpisu i skrótu po gotowości.
- `src/MediaStation.App/Setup/StartMenuShortcut.cs`: skrót w menu Start.
- `src/MediaStation.App/Platform/System/ScheduledTaskRegistration.cs`: nowa rejestracja i odczyt zadania.
- `src/MediaStation.App/Platform/System/ScheduledTaskAction.cs`: wspólny dostęp do usługi Harmonogramu.
- `src/MediaStation.App/Platform/System/NativeMethods.txt`: nowe wywołania Windows.
- `src/MediaStation.App/CompositionRoot.cs`: tryby, słuchacz eventu i poprawka po gotowości.
- `src/MediaStation.App/Config/ReadinessGate.cs`: trzeci, opcjonalny krok po gotowości.
- `src/MediaStation.App/Supervise/SuperviseMode.cs`: supervisor czeka na event.
- `tools/install.ps1`: woła `--register`.
- `tools/check-install.ps1`: kroki dla nowej rejestracji, bez biegu bez `-DataRoot`.
- `tools/coverage-map.json`: `InstallScriptTests` są w `MediaStation.App.Tests`.
- `docs/release.md`: tryby, kody, event i naprawa instalacji.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-597 zamknięty, nowy DW-NEW-6.2-1.
- `tests/MediaStation.App.Tests/`: testy trybów, wpisu, słuchacza i skryptu oraz zaślepki i foldery testu; test zabicia supervisora biegnie sam.
- `tests/MediaStation.Core.Tests/`: testy parsera, reguł instalacji, supervisora i testy źródeł.

### Przegląd

38 wyników: high 0, medium 8, low 26, false 3, maybe-false 1.

Poprawki (wpisy bez powtórzeń): medium 3, low 9.

- medium: test, że zabicie nie bierze drzewa procesów; test wykrycia supervisora na prawdziwym procesie; szew i testy `SetupMode` (katalog instalacji, błędny `install.json`).
- low: opisy w `docs/release.md` (naprawa z własnym katalogiem danych, kody 21 i 22, wpis bez `UninstallString`, event); komunikat błędu `install.ps1` z katalogiem logów; komentarz o sesji w `InstallProcesses`; test kodu 2; test kroku `entry`; DW-597 zamknięty.

Odłożone: DW-NEW-6.2-1 (medium): event zamknięcia jest jeden na sesję Windows.

Odrzucone, z powodem (pełny zapis w `## Review Triage Log`):

- Całe wyłączone zadanie zostaje włączone: E06-REQ-04 chroni `Enabled` wyzwalacza, a plan naprawia zadanie.
- Nieudany krok zadania zostawia nowe pliki: kolejność daje AD-32.
- Starsza paczka i nazwa zadania z `\`: kod 2 z komunikatem jest zamierzony.
- Nieczytelny proces daje 0 (dwa wyniki): macierz każe go zostawić.
- Nieudany `--launch` nic nie pokazuje: AD-32 każe działać bez okna.
- Zamknięcie w czasie rollbacku: stan zostaje, są tylko dodatkowe wpisy w logu.
- Nazwa zadania ze znakami zakazanymi: tak było w dawnym skrypcie, log nazywa krok.
- Junction, subst, ścieżka 8.3 (maybe-false): niesprawdzone; instalator ma stały katalog.
- `--shutdown` zabija równoległy tryb: instalator woła tryby po kolei.
- Zostaje `install.json.tmp`: nie szkodzi.
- Testy `install.ps1` bez prawdziwego exe: App Control na ALDER je blokuje.
- Koniec supervisora i aplikacji testowany w częściach: bilet prosi o testy L1.
- Czerwonego biegu DW-597 nie ma w repozytorium: log i zapis są w planie.
- Poprawka wpisu przy każdej gotowości: pisze tylko przy różnicy.
- `check-install.ps1` nie instaluje bez `-DataRoot`: celowa decyzja planu.

### Niezależny przegląd

Zalecany: tak (`followup_review_recommended: true`). Poprawione: medium 3, low 9, high 0. Niesprawdzone zachowania:

- jak prawdziwy Harmonogram zapisuje definicję zadania z `--register`;
- jak prawdziwa aplikacja z Edge i Moonlight kończy się na `--shutdown`.

Żaden test ich nie uruchamia. Nowy szew `SetupMode` i nowe testy nie miały drugiego przeglądu.

### Weryfikacja

- `dotnet build` i `dotnet test --filter "Category!=Desktop"` na `85ae2030`: kod 0, 8373 testy, 0 czerwonych; 17 ostrzeżeń w plikach spoza biletu (plan oczekiwał zera).
- `check-install.ps1 -SelfTest` i `check-checks-module.ps1 -NoDesktop` (5.1 i pwsh 7): kod 0.
- `run-gates.ps1 -SelfTest` (5.1 i pwsh 7) na `6cdda433`: kod 0.
- Mapa pokrycia poza bramką: kod 1, tylko brak inwentarza (szczegóły w `## Verification`).
- Pełna bramka: nie biegła (decyzja użytkownika 2026-12-28); biegnie przy merge.
- Live: `not-applicable`, powód `live checks off`.

### Ryzyka

- Kroki live i akceptacja epika na UM760 są jeszcze przed nami.
- Domyślny katalog danych z Windows w `SetupMode` sprawdza tylko żywy check.
- `--shutdown` jednej instalacji zamyka też aplikację innej w tej sesji (DW-NEW-6.2-1).
- Regułę inwentarza mapy pokrycia i pozostałe kroki bramki udowodni dopiero bramka merge.
- `bmad-build-auto` jest przestarzały; zastępuje go `bmad-agent-dev` (Amelia) w trybie auto.

## Independent review

Sesja przeglądu (`bmad-review`), 2026-12-28 (auto), ran on ALDER (B760 Pro RS/D4, Windows 11 Home). Diff: gałąź wobec `master` po scaleniu `687ae71f` (merge `4057590a`; konflikt tylko w `deferred-work.md`, wpisy obu stron zostały). Soczewki: Adversarial (A), Edge-Case Hunter (E), Verification Gap (V). Wyniki: 21 + 12 + 6. Powtórzenia między soczewkami stoją w jednym wierszu.

| Wynik | Decyzja | Powód albo poprawka |
|-------|---------|---------------------|
| A1, A2, E1: Windows odmawia nazwy eventu (np. event procesu z podniesionymi uprawnieniami), więc aplikacja albo supervisor nie startuje | patch (medium) | `ShutdownListener.Open` daje wtedy event bez nazwy i `warn shutdownEventUnavailable`. Używają go aplikacja i supervisor. Test `An_event_that_windows_refuses_does_not_stop_the_start`. |
| A3, E2: przy takim evencie `--shutdown` kończy się 21 bez próby zabicia i bez nazw procesów | patch (medium) | Tryb idzie od razu drogą zabicia. Test `An_event_that_windows_refuses_leaves_the_kill`. |
| A12, E4: junction, `subst` albo ścieżka 8.3 ukrywa własne procesy, a `--shutdown` daje 0 | patch (medium) | Katalog instalacji idzie teraz z tego samego źródła co ścieżki procesów (`InstallProcesses.ProgramFolder`). Przegląd dev dał tu `maybe-false`; test z prawdziwym junction rozstrzyga: `The_program_folder_has_the_path_that_the_list_has_also_through_a_junction`. |
| E5: własny proces, który się kończy, traci czytelną ścieżkę i znika z listy przed końcem | patch (low) | Znany proces, który jest jeszcze na liście, liczy się jako żywy. Test `A_process_that_is_still_ending_is_not_gone`. |
| A14, E9: błąd odczytu konta na wątku UI kończy gotową aplikację | patch (low) | Odczyt i poprawka idą w tle, a wyjątek to `warn arpUpdateFailed`. Test `An_error_of_the_repair_is_a_log_entry`. |
| A5: pusty folder „Programy”, gdy go nie ma, daje błąd kroku `shortcut` | patch (low) | `SpecialFolderOption.DoNotVerify`. |
| A18, V5: definicję zadania sprawdza tylko atrapa | patch (medium) | Nowy `ScheduledTaskDefinitionTests`: prawdziwy obiekt COM składa definicję w pamięci, test czyta jej XML. Żadnego zadania nie czyta ani nie zapisuje. |
| V1: nic nie sprawdza, że lista produktu widzi działający `MediaStation.exe` | patch (medium) | Test `The_list_of_the_product_has_the_running_program_of_the_folder_and_no_other`; zastępuje test, który przechodził dla każdej nazwy. |
| V2: nic nie sprawdza `--shutdown` na zablokowanym wątku z kontekstem | patch (low) | Test `Shutdown_ends_on_a_thread_whose_context_is_blocked`. |
| V3: nic nie sprawdza, gdzie `--shutdown` pisze log | patch (low) | Test `Shutdown_writes_its_log_in_the_data_root`. |
| V4: nic nie sprawdza prawdziwych folderów konta, w tym domyślnego katalogu danych | patch (medium) | Test `The_account_is_the_one_of_the_user`, tylko odczyt. |
| A21: druga stała z nazwą procesu | patch (low) | Kod używa `VersionFolder.ProcessName`. |
| A4, E11: zadanie wyłączone w całości wraca jako włączone | defer (medium) | DW-NEW-6.2-2. Kod jest zgodny z dosłownym E06-REQ-04; zmiana to decyzja w AD-32. `docs/release.md` mówi to teraz wprost. |
| A17, V6: nic nie sprawdza `--shutdown` na prawdziwej aplikacji ani życia Edge i Moonlight | defer (medium, niesprawdzone) | DW-NEW-6.2-3. |
| E6: event skasowany, zanim supervisor innej instalacji go przeczyta | defer (medium) | Dopisane do DW-NEW-6.2-1. Supervisor tej samej instalacji jest na liście, więc event czeka na jego koniec. |
| A6, E7: nieudany krok zadania zostawia nowe `install.json`, wpis i skrót | reject | Kolejność daje AD-32, a dawny `install.ps1` też pisał `install.json` przed zadaniem. |
| A7: błąd wpisu albo skrótu zatrzymuje rejestrację | reject | Tego żąda E06-REQ-01 („Zadanie na końcu”): kod 22 i zadanie bez zmian. |
| A8: `--register` z innego folderu bez `--task-name` przejmuje zadanie `MediaStation` | reject | Tak samo działał `install.ps1`; nazwa domyślna wynika z AD-32, a kontrole podają własną. |
| A9, E3: równoległe tryby instalacji zabijają się nawzajem | reject | Instalator woła tryby po kolei (AD-32). |
| A10: `--smoke` i `--calibrate-input` nie słuchają eventu | reject | To tryby narzędziowe. AD-32 każe skończyć każdy proces z katalogu instalacji. |
| A11: nieczytelny proces daje kod 0 | reject | Tak mówi macierz planu (E06-REQ-03, „Obcy proces”). Własny proces, który się kończy, naprawia wiersz E5. |
| A13, E8: `--shutdown` i `--launch` bez `install.json` piszą do domyślnego katalogu logów | reject | AD-17: brak pliku znaczy domyślny katalog danych; zwykły start robi to samo. |
| A15: stara wersja uruchomiona po instalacji nowej przywraca stary wpis | reject | Wpis nazywa wtedy wersję, która działa. Pierwsza gotowość nowej wersji go poprawia. |
| A16: WMI, które nie odpowiada, zatrzymuje `--shutdown` | reject | Rzadkie; błąd WMI ma już drogę zapasową. Limit czasu to nowy mechanizm (low). |
| A19: po kodzie 2 albo 22 zostaje rozpakowana wersja | reject | Tak było przed biletem; ponowny bieg kończy rejestrację. |
| A20, E10: zostaje `install.json.tmp` | reject | Nic go nie czyta, a następny udany zapis go zastępuje. |
| E12: supervisor uruchomiony w czasie `--shutdown` może jeszcze zmienić plik próby | reject | To zwykłe przygotowanie startu, które następny supervisor powtarza; dziecko nie rusza. |

Przegląd ścieżek zabicia: poprawki nie dodają wywołania `Kill`. `ProgramFolder` zmienia tylko źródło katalogu instalacji i przyjmuje wyłącznie własny `MediaStation.exe`; strażnik tożsamości przed zabiciem jest bez zmian.

Dowody (ALDER, logi w `%TEMP%\mediastation-briefs`, każdy bieg testów pod mutexem bramki):

- `4057590a` z niezacommitowanymi poprawkami: wybrane testy trybów (`dotnet test tests/MediaStation.App.Tests`, filtr na klasy trybów), kod 0, 45 testów, 0 czerwonych (log `6.2-review-targeted-1.log`).
- `a75f2289`: `dotnet test --filter "Category!=Desktop"`, kod 0, 8385 testów, 0 czerwonych (log `6.2-review-test-1.log`). Bieg obejmuje `verify` ticketu: `InstallScriptTests.A_second_install_keeps_the_start_with_Windows_that_the_user_turned_off`.
- `a75f2289`: `git grep -n "ScheduledTask" -- tools/install.ps1`, kod 1, brak trafień; `git grep -n "Kill(" -- src/MediaStation.App/Setup`, tylko `InstallProcesses.cs` i `ShutdownMode.cs`, te same miejsca co w przeglądzie ścieżek zabicia.
- `tools/` i `web/`: przegląd nic tam nie zmienił, więc zostają dowody etapu dev. Zmiany z `master` nie miały konfliktu w kodzie.
- Pełna bramka: nie biegła; biegnie przy merge. Live: `not-applicable`, powód `live checks off`.
