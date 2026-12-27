---
title: 'Lista programów pokazuje i uruchamia także programy ze Sklepu'
type: feature
ticket: '7'
created: '2026-12-27'
status: built
baseline_revision: 'ac575339f1c9834b3298572eb58bf7ce5a2e7348'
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
  - tools/probe-tiles.ps1
  - src/MediaStation.App/Hosts/Programs/AppsFolderReader.cs
  - src/MediaStation.App/Hosts/Programs/ProgramRules.cs
  - src/MediaStation.App/Hosts/Native/NativeAppHost.cs
warnings: []
deferred:
  - summary: >-
      DW-NEW-2.7-1: kafelek programu ze Sklepu może mówić nieprawdę po zamknięciu okna znakiem X, a ponownie utworzona ramka nie jest zarządzana.
    evidence: |-
      Sonda kafelków zmierzyła tylko kierunek od końca procesu do usunięcia okna. Typ `native` nie ma obserwatora okien (AD-15).
    location: >-
      src/MediaStation.App/Hosts/Native/NativeAppHost.cs (StartStoreAppAsync)
    severity: medium (unverified)
  - summary: >-
      DW-NEW-2.7-2: program ze Sklepu, który po aktywacji oddaje pracę innemu procesowi, daje nieudany start.
    evidence: |-
      FindStartedWindow kończy czekanie, gdy proces z aktywacji się skończy; sonda zmierzyła jeden program.
    location: >-
      src/MediaStation.App/Hosts/ProcessAppHost.cs (FindStartedWindow)
    severity: medium (unverified)
  - summary: >-
      DW-NEW-2.7-3: program ze Sklepu z wieloma kopiami może dostać okno innej kopii.
    evidence: |-
      PickWindow bierze pierwsze widoczne okno z AUMID wpisu; sonda zmierzyła jeden program z jedną kopią.
    location: >-
      src/MediaStation.App/Hosts/Native/NativeAppHost.cs (PickWindow)
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Traces:** E02-REQ-17, E02-REQ-10, E02-REQ-18, E02-REQ-19, E02-REQ-21, OKR-1, INV-1, INV-5, INV-8

**Problem:** Lista programów pomija programy ze Sklepu, bo nie mają ścieżki `exe`. Ich okno należy zwykle do procesu `ApplicationFrameHost`, więc host nie znajduje go w drzewie uruchomionego procesu.

**Approach:** App pokazuje na liście pozycje z AUMID pakietu, a Core zapisuje wybór jako `program: { aumid }`. NativeAppHost uruchamia taki wpis przez `IApplicationActivationManager.ActivateApplication`, szuka okna po `AppUserModel.ID` i podaje pid z aktywacji jako `rootPid`.

## Boundaries & Constraints

**Always:**
- INV-1, INV-5, INV-8. Reguły AD-10, AD-15, AD-16, AD-24, AD-25, AD-26, AD-27 i AD-31 obowiązują, także reguły AD-26 i AD-27 scalone po dopracowaniu biletu (`d9d120a2`).
- Wpisy `program: { exe, args }`, ich klucze, ich start i ich adopcja (AD-10) działają jak dziś. Pozycja listy z istniejącą pełną ścieżką `exe` zostaje programem z `exe`, także gdy ma AUMID.
- Komunikat `programs` ma te same cztery pola: `programKey`, `name`, `icon`, `tileAppId`. Shell nie dostaje AUMID ani ścieżki.
- `programName` w `settings` to nazwa programu z listy (`title` wpisu), nigdy AUMID (AD-26).
- Pole `aumid` w `apps.json` daje ten sam błąd configu co dziś. `apps.json` nie dostaje nowego pola.
- Log nie ma tytułu okna. Log listy ma tylko liczbę pozycji. `ToString()` wpisu, zmiany i Eventu nie pokazuje AUMID. AUMID stoi tylko we wpisie `appLaunch`, tam, gdzie dziś stoi linia poleceń.
- Host nigdy nie kończy `ApplicationFrameHost`, powłoki Windows ani samego MediaStation.
- Host tylko zgłasza fakty. Nie podnosi i nie maksymalizuje okna (AD-14, AD-15).
- W `CompositionRoot` bilet tylko dopisuje linie i argumenty, bez przestawiania kodu: obok budują się 3.3 i 4.4, które zmieniają ten sam plik.
- `hitl` zostaje `false`. Testy .NET idą tylko z filtrem `Category!=Desktop`.

**Never:**
- Adopcja działającego programu ze Sklepu przy starcie MediaStation. `ProbeExisting` dla wpisu z `aumid` bez własnej sesji nic nie zgłasza (otwarte pytanie biletu, należy do Winstona).
- Obserwator okien dla typu `native`, maksymalizacja okna, zmiana Shella, zmiana hostów Browser i Moonlight, pole `moonlightProgramKey` (epic-hosty-moonlight).
- Żywy check, sonda, start MediaStation, start programu ze Sklepu, Edge z oknem, konto Netflix. `live_run` jest `false`.
- Dane z komputera (nazwy programów, AUMID z odczytu) w teście, planie albo logu testu. Surowy raport sondy zostaje poza repo.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E02-REQ-17 | Lista | AUMID pakietu bez `exe`; program z `exe` i AUMID; adres; odinstalowanie; AUMID bez `!` | na liście są dwie pierwsze pozycje; druga ma `exe` i swój dzisiejszy klucz | pozostałe pominięte bez wpisu |
| E02-REQ-17 | Klucz i ikona | ten sam AUMID w dwóch odczytach, raz inną wielkością liter | ten sam `programKey`; ikona PNG tą samą drogą co dla `exe` | brak ikony daje `icon: null` |
| E02-REQ-17 | Dwie pozycje z tym samym AUMID | jeden odczyt | jedna pozycja, pierwsza | bez błędu |
| E02-REQ-17 | Zapis | `addProgram` z kluczem programu ze Sklepu | `ownApps` ma `type: native`, `program: { aumid }`, bez `exe` i `args`; wynik ma `args.appId` | nieudany zapis nie daje kafelka |
| E02-REQ-17 | `setProgram` `exe`→`aumid` i z powrotem | własny kafelek `native` | całe `program` jest nowe; `title` i `icon` w tym samym zapisie; `tiles.<appId>.elevated` znika | nieznany klucz: `unknownProgram`, bez zapisu |
| E02-REQ-17 | `setProgram` z tym samym AUMID | inna wielkość liter | `ok` bez zapisu | bez błędu |
| E02-REQ-17 | Ten sam kafelek | AUMID wpisu różni się tylko wielkością liter | `tileAppId` tego kafelka; wpis z `exe` nigdy nie pasuje do programu ze Sklepu | bez błędu |
| INV-5 | Odczyt wpisu | `{ "aumid": "Contoso.App_0123456789abc!App" }` | `StoreApp` w rejestrze, także po restarcie | brak |
| INV-5 | Zły `aumid` | bez `!`, dwa `!`, spacja, ukośnik, pusty, liczba, ponad 256 znaków | wpis pominięty i zostaje w pliku | jeden `warn preferenceIgnored` z `$.ownApps[i].program` |
| INV-5 | `exe` i `aumid` razem | oba pola | wygrywa `exe` według dzisiejszej reguły; zły `exe` albo złe `args` dalej psują wpis | jak dziś |
| E02-REQ-17 | Okno w ramce | `ApplicationFrameWindow` z AUMID wpisu, inny pid | `AppWindowAttached` z tym `hwnd` i `rootPid` równym pid z aktywacji | brak |
| E02-REQ-17 | Okno bez ramki | okno bez AUMID w drzewie pid z aktywacji | to okno jest wybrane | brak |
| E02-REQ-17 | Ukryta ramka | okno z AUMID wpisu jest `cloaked` i nie jest zminimalizowane | host czeka dalej; odkryte okno zgłasza | po terminie jak „Brak okna” |
| E02-REQ-17 | Zminimalizowane okno | `cloaked` i zminimalizowane | okno jest wybrane | brak |
| E02-REQ-17 | Cudze okno | ramka z innym AUMID; `Windows.UI.Core.CoreWindow` z pid z aktywacji | żadne nie jest wybrane | brak |
| E02-REQ-17 | Program działa przed otwarciem | pid z aktywacji był na liście procesów przed nią | jego okno, `adopted: true`, bez drugiego procesu | brak okna: `Failed`, a program działa dalej |
| E02-REQ-17 | Home i drugie otwarcie | kafelek w `Background` | Orchestrator aktywuje to samo okno; druga aktywacja nie idzie | brak |
| E02-REQ-17 | Zamknięcie | Stop; okno reaguje albo nie reaguje na `WM_CLOSE` | `WM_CLOSE` do ramki; po terminie koniec drzewa `rootPid` i tylko jego | `ProcessExited` najwyżej raz |
| E02-REQ-17 | Aktywacja daje cudzy pid | obraz pid to `ApplicationFrameHost.exe` albo drzewo pid ma MediaStation lub powłokę Windows | start nieudany, bez `WM_CLOSE` i bez kończenia procesu | jeden `warn`, `Failed` |
| E02-REQ-18 | Koniec programu | proces `rootPid` kończy się kodem 0 po oknie | `NotRunning` | inny kod: `Failed`, jak dla `exe` |
| E02-REQ-19 | Brak programu | `shell:AppsFolder` nie zna AUMID | `Unavailable` z `programMissing`, bez czekania na OK | inny błąd odczytu liczy się jako „jest” |
| E02-REQ-21 | Błąd aktywacji | HRESULT błędu, program jest na liście Windows | nieudany start, `Failed` | dokładnie jeden `warn nativeStartFailed` z `reason` i `hresult` |
| E02-REQ-21 | Brak okna | aktywacja się udała, okna nie ma w terminie | `CommandFailed` z `WindowNotFound` przed terminem `Starting` | dokładnie jeden `warn` |
| E02-REQ-19 | Aktywacja programu, którego nie ma | HRESULT błędu i brak AUMID w `shell:AppsFolder` | od razu `programMissing`, jak dla brakującego `exe` | jeden `info` hosta i jeden `warn` pętli (DW-386) |
| E02-REQ-17 | Administrator | token `rootPid`: tak, token procesu ramki: nie | `elevated: true` | odczyt, który rzuca, daje `null` |

</intent-contract>

## Code Map

**Core**
- `src/MediaStation.Core/Config/AppsConfig.cs:93` -- `NativeApp`, `sealed`, z własnym `Equals`, `GetHashCode` i `ToString`. Komentarz `AppEntry` mówi, że rekord ma tylko pola pliku. `WebsiteApp` jest wzorem typu, którego nie ma w `apps.json`.
- `src/MediaStation.Core/Config/ConfigValidation.cs:404,750-765` -- reguły `native` i ścisły odczyt (`UnmappedMemberHandling.Disallow`). Nie zmieniać.
- `src/MediaStation.Core/Config/Preferences.cs` -- `OwnProgramPreference`, `ProgramPreference` (własne `Equals`, `ToString` bez treści).
- `src/MediaStation.Core/Config/PreferencesReader.cs:244,250` -- tworzy `NativeApp`; `TryReadProgram` z komentarzem, że `aumid` przyjdzie później.
- `src/MediaStation.Core/Config/SettingsReducer.cs:71-91,193` -- zapis `program` i pomocnik `Program(exe, args)`.
- `src/MediaStation.Core/Contracts/ProgramMessages.cs` -- `ProgramEntry`; `ProgramsRead` ma listę z `[JsonIgnore]`; `ShellProgram` bez zmian.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Programs.cs:72` -- `IsProgramOf`. `Orchestrator.Settings.cs:229-268` -- `OnAddProgram`, `OnSetProgram`. `Orchestrator.Preferences.cs:201` -- `SamePicture`.
- Tylko do odczytu: `Orchestrator.Failures.cs` (`ClientNotFound` w `Starting` → `EnterProgramMissing`; kod 0 → `NotRunning`), `Orchestrator.Launch.cs` (`Background` → `ActivateWindow`), `ForegroundOwnerResolver` i `Input/ManagedWindows.cs:98` (najpierw `Hwnd`, potem `RootPid`, więc ramka z innym pid działa).

**App**
- `src/MediaStation.App/Hosts/Programs/AppsFolderReader.cs` -- `Programs`, `Text`, `Item(parsingName)`, `Icon`. `ProgramRules.cs` -- `RawProgram`, `ListedProgram`, `Select`, `Key`. `ProgramListPort.cs` -- `Entry` robi `ProgramEntry`.
- `src/MediaStation.App/Hosts/Native/NativeAppHost.cs` -- `StartCoreAsync`, `ProbeCore`, `FailWith`, konstruktor ze szwami. `NativeAdoption.cs` -- `ForeignProcesses` (pid MediaStation i powłoki).
- `src/MediaStation.App/Hosts/ProcessAppHost.cs` -- `PickWindow` (:220), `FindStartedWindow`, `TryReportStarted` (:341, stałe `adopted: false`), `TryReadElevated` w pięciu miejscach z `window.Pid` (:343, :391, :642, :700, :723), `CloseAndKillAsync`, `ProbeOwnSession`, `ReportAdoptedSession`. `CurrentSession(appId)` (:460, `private`) daje bieżącą sesję. Klasa bazowa jest wspólna z `MoonlightHost`: domyślne zachowanie zostaje.
- `src/MediaStation.App/Hosts/HostSession.cs`, `AvailabilityPort.cs:33,~98` (`_findExe(app.Exe) is null`).
- `src/MediaStation.App/Platform/Window/IWindowApi.cs`, `Win32WindowApi.cs`, `WindowTreePicker.cs`; `Platform/System/Win32ProcessIdentity.cs` (obraz procesu po pid), `Platform/System/NativeMethods.txt` (CsWin32).
- `src/MediaStation.App/CompositionRoot.cs:543` (`AvailabilityPort`), `:748-767` (`CreateNativeHost`).

**Testy**
- `tests/MediaStation.Core.Tests/`: `OwnAppsTests.cs:187` (dziś `{ "aumid": … }` to zły program), `NativeAppHostTests.cs` (`Rig`, `FakeWindows`), `NativeAppLoopTests.cs` (jeden `warn`), `OrchestratorProgramsTests.cs`, `OrchestratorSettingsTests.cs`, `OrchestratorElevatedTests.cs`, `ProgramRunTests.cs` (cała droga), `ConfigValidationTests.cs`, `CoreMessageContractTests.cs`, `TextFieldPrivacyTests.cs:350`, `CompositionRootStartupOrderTests.cs:211,228,233` (wyrażenia, które kończą się na `ProcessElevation.Read);` i na linii `AvailabilityPort`).
- `tests/MediaStation.App.Tests/`: `ProgramListTests.cs`, `AvailabilityPortTests.cs`; własny `NativeMethods.txt`.
- Inne atrapy `IWindowApi` do uzupełnienia: `OskWindowHarnessTests.cs:322`, `NativeAdoptionProcessTests.cs:228`, `MoonlightHostTests.cs:3310`, `OskWindowExecutorTests.cs:83`, `WindowCommandExecutorTests.cs:164,806`.
- Projekty testów włączają pliki App po jednym (`Compile Include`). Nowy plik App wymaga wpisu w `MediaStation.Core.Tests.csproj` albo `MediaStation.App.Tests.csproj`.
- `web/` bez zmian: kontrakt Shella jest ten sam.

## Tasks & Acceptance

**Execution:**
- [x] `tests/MediaStation.Core.Tests/OwnAppsTests.cs` -- najpierw test: poprawny `{ aumid }` nie daje wpisu `$.ownApps[0].program`, a rejestr ma jeden wpis. Uruchom go na dzisiejszym kodzie i zapisz nazwę i komunikat czerwonej asercji -- bilet wymaga czerwonej asercji, nie błędu kompilacji. Dzisiejszy przypadek `{ "aumid": "Store.App_1!App" }` zostaje zły, bo nie ma kształtu AUMID pakietu.
- [x] `src/MediaStation.Core/Config/PackageAppId.cs` (nowy) -- `IsValid(string?)`: kształt `<nazwa>_<13 znaków wydawcy>!<id>`, jeden `!`, najwyżej 256 znaków -- jedna reguła dla pliku i listy. Testy przypadków z macierzy.
- [x] `src/MediaStation.Core/Config/AppsConfig.cs` -- `NativeApp` traci `sealed`, jego `Equals` jest `virtual`; nowy `StoreApp : NativeApp` z polem `Aumid`, `Exe` równym `""` i `ToString` bez AUMID; bez `JsonDerivedType` -- wpis `native` dla rejestru, a nie pole `apps.json`. Test w `ConfigValidationTests.cs`: `aumid` w `apps.json` daje ten sam błąd co przed zmianą.
- [x] `src/MediaStation.Core/Contracts/ProgramMessages.cs`, `Config/Preferences.cs` -- `string? Aumid { get; init; }` w `ProgramEntry`, `OwnProgramPreference` i `ProgramPreference`, także w ich `Equals` i `GetHashCode`; `ToString` bez AUMID.
- [x] `src/MediaStation.Core/Config/PreferencesReader.cs`, `SettingsReducer.cs` -- odczyt i zapis `program: { aumid }` według macierzy -- plik przeżywa restart. Testy obu kierunków `exe`↔`aumid` i zapisu z ponownym odczytem.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Programs.cs`, `Orchestrator.Settings.cs`, `Orchestrator.Preferences.cs` -- `IsProgramOf` i `SamePicture` znają AUMID; obie zmiany przekazują `Aumid` -- `tileAppId`, `ok` bez zapisu i nowa ikona. Testy w `OrchestratorProgramsTests.cs` i `OrchestratorSettingsTests.cs` (`programName` bez AUMID).
- [x] `src/MediaStation.App/Hosts/Programs/AppsFolderReader.cs`, `ProgramRules.cs`, `ProgramListPort.cs` -- `RawProgram` dostaje nazwę parsowania (`SIGDN_PARENTRELATIVEPARSING`), `ListedProgram` dostaje `Aumid`; `Select` bierze najpierw regułę `exe`, potem AUMID; klucz to SHA-256 z AUMID wielkimi literami. Testy w `ProgramListTests.cs` na danych zapisanych w teście.
- [x] `src/MediaStation.App/Platform/System/NativeMethods.txt`, `src/MediaStation.App/Hosts/Native/StoreApps.cs` (nowy) -- `Activate(aumid)` zwraca HRESULT i pid (`ActivateApplication` z `AO_NOERRORUI`, bez argumentów); `IsMissing(aumid)` pyta `SHCreateItemFromParsingName("shell:AppsFolder\<aumid>")` i zwraca `true` tylko dla `0x80070002`. Zwolnij obiekty COM. Test `IsMissing` dla AUMID, którego nie ma, bez startu programu.
- [x] `src/MediaStation.App/Platform/Window/IWindowApi.cs`, `Win32WindowApi.cs` i atrapy -- `AppUserModelId(long hwnd)` (`SHGetPropertyStoreForWindow`, `PKEY_AppUserModel_ID`; błąd daje `null`) i `IsCloaked(long hwnd)` (`DWMWA_CLOAKED`; błąd daje `false`). Test App ustawia i czyta AUMID na oknie, którego nikt nie pokazuje. Klasa testu dostaje wpis z powodem w `DesktopTraitExceptions` (`tests/MediaStation.Core.Tests/DesktopTraitGuardTests.cs`), jak `PowerNotificationsHarnessTests`: okno nigdy nie jest widoczne i nie bierze fokusu.
- [x] `src/MediaStation.App/Hosts/HostSession.cs`, `ProcessAppHost.cs` -- sesja ma `Aumid`; `CurrentSession` (dziś `private`) jest `protected`, więc host bierze z niej bieżącą sesję; `TryReportStarted` bierze `session.Adopted`; pid do odczytu `elevated` daje metoda wirtualna, domyślnie `window.Pid`, w pięciu miejscach -- `MoonlightHost` i wpisy `exe` działają jak dziś.
- [x] `src/MediaStation.App/Hosts/Native/NativeAppHost.cs` -- start, wybór okna, straż cudzych procesów, `elevated` z `rootPid` i cicha sonda dla `StoreApp`, według Design Notes; nowe szwy na końcu konstruktora (aktywacja, `IsMissing`, obraz procesu po pid). Testy w `NativeAppHostTests.cs` i `NativeAppLoopTests.cs` dla każdego wiersza macierzy o starcie, oknie, zamknięciu i administratorze.
- [x] `src/MediaStation.App/Hosts/AvailabilityPort.cs` -- `StoreApp` sprawdza `IsMissing`, inny `native` jak dziś. Test w `AvailabilityPortTests.cs`: brak AUMID, obecny AUMID, inny błąd.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- tylko dopisz nowe argumenty na końcu wywołań `AvailabilityPort` i `NativeAppHost`; popraw wyrażenia w `CompositionRootStartupOrderTests.cs` -- 3.3 i 4.4 zmieniają ten sam plik.
- [x] `tests/MediaStation.Core.Tests/ProgramRunTests.cs`, `CoreMessageContractTests.cs`, `TextFieldPrivacyTests.cs` -- cała droga: lista, `addProgram`, plik, aktywacja, Home, drugie otwarcie bez drugiej aktywacji, `setProgram`; komunikat ma cztery pola bez AUMID; znacznik w AUMID jest tylko w `appLaunch`, a znacznik w tytule okna nigdzie.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- AD-31: „Program Windows”, „Okno programu ze Sklepu” i „Niedostępne” dostają `[zbudowane, ticket 2.7, <data> (auto)]`, znacznik ZAŁOŻENIE znika, a okno rozpoznaje NativeAppHost, nie WindowManager. AD-26: źródło `programKey`, reguła „Który kafelek ma program”, punkt „Programy ze Sklepu” i token `rootPid`. AD-15: okno po AUMID. AD-10: wpis ze Sklepu nie jest adoptowany przy starcie. AD-24: `program: { aumid }`. Zmień tylko te zdania.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` i `deferred` w tym planie -- wpis `### DW-NEW-2.7-1: kafelek programu ze Sklepu może mówić nieprawdę po zamknięciu okna znakiem X`, severity `medium (unverified)`, `owner: backlog`; treść w Design Notes, „Granice”.

**Acceptance Criteria:**
- E02-REQ-17: WHEN `shell:AppsFolder` ma pozycję bez `exe` z AUMID pakietu, komunikat `programs` shall mieć ją z nazwą, ikoną i kluczem, w czterech polach, bez AUMID.
- E02-REQ-17: WHEN użytkownik wybierze program ze Sklepu, `preferences.json` shall mieć wpis `type: native` z `program: { aumid }`, a kafelek shall być na ekranie głównym także po ponownym odczycie pliku.
- E02-REQ-17: WHEN użytkownik otworzy ten kafelek, MediaStation shall uruchomić AUMID wpisu dokładnie raz i dać kafelkowi stan `Foreground` z oknem programu.
- E02-REQ-17: WHEN użytkownik naciśnie Home i otworzy kafelek drugi raz, MediaStation shall aktywować to samo okno bez drugiej aktywacji programu.
- E02-REQ-17: WHEN MediaStation zamyka kafelek, MediaStation shall zakończyć najwyżej drzewo `rootPid`, a `ApplicationFrameHost` shall działać dalej.
- E02-REQ-18: WHEN program po pokazaniu okna skończy się kodem 0, kafelek shall mieć stan `NotRunning`.
- E02-REQ-19: IF Windows nie zna AUMID wpisu, THEN kafelek shall mieć stan „Niedostępne” z powodem `programMissing`.
- E02-REQ-21: IF aktywacja zwróci błąd albo okno nie pojawi się w terminie, THEN kafelek shall mieć stan `Failed`, a log shall mieć jeden `warn` o tym starcie.
- E02-REQ-10: Log całej drogi shall nie mieć tytułu okna.
- INV-5: WHERE wpis ma `program: { exe, args }`, MediaStation shall zapisać, porównać, uruchomić i adoptować go tak jak przed zmianą; dotychczasowe testy tych reguł przechodzą bez zmiany oczekiwań.

## Implementation Notes

Etap dev, 2026-12-27, ALDER (`$env:COMPUTERNAME` = `ALDER`, płyta i model `B760 Pro RS/D4`, Windows 11 Home).

**Czerwony test na bazie:** `OwnAppsTests.A_native_entry_with_a_package_aumid_is_a_program_tile` na kopii `ac575339` z samym nowym testem (`dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~OwnAppsTests&Category!=Desktop"`, kod wyjścia 2): `Assert.Empty() Failure: Collection was not empty` (czytnik pomijał `$.ownApps[0].program`). Log: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\2.7-dev-red.log`.

**Decyzje (auto):**
- `StoreActivation` ma własny plik `Hosts/Native/StoreActivation.cs`, bo `Core.Tests` dołącza pliki App pojedynczo.
- Pusta lista procesów przed aktywacją to nieudany odczyt (lista z udanego odczytu ma co najmniej MediaStation). Sesja dostaje wtedy `adopted`, a nieudany start nie kończy programu.
- `StoreApps.Activate` łapie każdy wyjątek i zwraca HRESULT (`E_FAIL`, gdy wyjątek ma `HResult` nieujemny). Poniżej Windows 10 zwraca `E_NOTIMPL` (straż platformy dla CA1416).
- `IWindowApi` nie czyta tytułów okien, więc tytuł okna nie może trafić do logu ani do komunikatu; test prywatności nie ma dla niego osobnego przypadku.

**Co zaskoczyło:**
- Test prywatności w `TextFieldPrivacyTests` wymaga, żeby każde pole tekstowe rekordu miało znacznik. Nowe pola `Aumid` dostały znacznik, a `StoreApp` (pusty `Exe`) ma osobną asercję.
- `NativeAppHostTests` jest teraz `partial`; testy programu ze Sklepu stoją w `NativeAppHostTests.Store.cs`.

note 8: (bilet `Sekcja Moonlight…` w epic-hosty-moonlight) komunikat `programs` ma od ticketu 2.7 także programy ze Sklepu (bez `exe`); `setMoonlightProgram` nie może przyjąć takiej pozycji, a sekcja Moonlight powinna je pomijać.

**Pliki:** `src/MediaStation.Core` (`Config/PackageAppId.cs` nowy, `AppsConfig.cs`, `Preferences.cs`, `PreferencesReader.cs`, `SettingsReducer.cs`, `Contracts/ProgramMessages.cs`, `Orchestrator/*`); `src/MediaStation.App` (`Hosts/Native/StoreApps.cs` i `StoreActivation.cs` nowe, `NativeAppHost.cs`, `ProcessAppHost.cs`, `HostSession.cs`, `AvailabilityPort.cs`, `Hosts/Programs/*`, `Platform/Window/*`, `NativeMethods.txt`, `CompositionRoot.cs`); testy w `tests/MediaStation.Core.Tests` i `tests/MediaStation.App.Tests` (nowe `StoreAppWindowTests.cs`); architektura i `deferred-work.md`.

## Plan Change Log

## Review Triage Log

### 2026-12-27 — Review pass
- verdicts: 37 findings — high 0, medium 10, low 13, false 8, maybe-false 6
- findings:
  - `[maybe-false]` `[defer]` (blind 1) Proces z aktywacji, który odda pracę innemu i skończy się, daje `exitedBeforeWindow` bez szukania okna po AUMID — `FindStartedWindow` kończy czekanie przy `HasExited`; czy któryś program ze Sklepu tak robi, rozstrzygnie pomiar na UM760; grupa z edge 3; `DW-NEW-2.7-2`, medium (unverified)
  - `[low]` `[reject]` (blind 2) Stop w czasie aktywacji działającego programu go nie kończy i nie zwalnia uchwytu — niekończenie cudzego programu to decyzja planu (krok 6); Stop w `Starting` Orchestrator przyjmuje tylko z `Failed`, a uchwyt zwalnia finalizator; poprawka dodaje stan
  - `[low]` `[reject]` (blind 3) Stop w czasie czekania na okno zabija działający program bez `WM_CLOSE` — wymaga Stop z `Failed` przy żywym starcie (rzadkie); zamknięcie kafelka ma zakończyć program; poprawka dodaje gałąź
  - `[low]` `[reject]` (blind 4) `ActivateApplication` bez limitu czasu — Orchestrator ma termin `Starting`; `Process.Start` wpisów `exe` też nie ma limitu; limit dodaje wątek i stan
  - `[maybe-false]` `[defer]` (blind 5) Ponownie utworzona albo druga ramka programu ze Sklepu nie jest zarządzana — `ManagedWindows` porównuje `hwnd` i `rootPid`, a `native` nie ma obserwatora okien; ta sama przyczyna co intent 1; dopisane do `DW-NEW-2.7-1`, medium (unverified)
  - `[false]` `[reject]` (blind 6) Ramka bez AUMID nie jest znaleziona, a znacznik ZAŁOŻENIE znika bez dowodu — sonda na UM760 (Notes biletu, 2026-12-26) zmierzyła `AppUserModel.ID` ramki równy żądanemu, a bilet każe zdjąć znacznik; brak ramki kończy się głośno (`windowTimeout`)
  - `[maybe-false]` `[reject]` (blind 7) Gałąź AUMID przyjmuje `CoreWindow` — widoczne i nieukryte okno najwyższego poziomu z AUMID wpisu jest na ekranie; sonda widziała `CoreWindow` tylko jako okno wewnętrzne; gdyby to była wada, byłaby low
  - `[medium]` `[patch]` (blind 8) Żaden test nie sprawdza, że zainstalowany AUMID liczy się jako obecny — dopisana asercja w teście odczytu menu Start (`ProgramListTests`)
  - `[medium]` `[patch]` (blind 9) Odczyt AUMID z `shell:AppsFolder` i `IsCloaked == true` nie mają testu — ta sama asercja i `StoreAppWindowTests` z okryciem okna przez DWM
  - `[medium]` `[patch]` (blind 10) Brak testu zmiany programu ze Sklepu na inny — dopisany test w `OrchestratorProgramsTests`
  - `[low]` `[patch]` (blind 11) Zduplikowane `CreateWindowExW` i `DestroyWindow` w `App.Tests/NativeMethods.txt` — usunięte
  - `[low]` `[reject]` (blind 12) Wpis braku programu ma `reason: exeNotFound` bez HRESULT — plan (start, krok 3) idzie drogą `exe` (DW-386), a `appId` wskazuje kafelek
  - `[low]` `[reject]` (blind 13) `args` obok `aumid` są pomijane bez wpisu — nikt tego nie zapisuje (`setProgram` pisze cały `program`); poprawka dodaje gałąź
  - `[low]` `[reject]` (blind 14) Przyszły wybór programu Moonlight dostanie pozycje ze Sklepu — sekcja nie jest zbudowana; wiersz dla biletu w Implementation Notes (`note 8`)
  - `[low]` `[reject]` (edge 1) Wyjątek po aktywacji zostawia program działający bez sesji — droga `exe` robi to samo; poprawka dodaje straż w `catch`
  - `[low]` `[patch]` (edge 2) Odczyt AUMID łapie tylko wymienione typy wyjątków — `catch` łapie teraz każdy poza `OutOfMemoryException`
  - `[maybe-false]` `[defer]` (edge 3) Pid z aktywacji kończy się przed oknem — ta sama przyczyna co blind 1; `DW-NEW-2.7-2`, medium (unverified)
  - `[maybe-false]` `[reject]` (edge 4) Procesu uruchomionego jako administrator nie da się otworzyć — ten sam `SystemHostProcess.Open` przejmuje programy `exe` z prawami administratora (ticket 2.10); gdyby to była wada, byłaby low
  - `[false]` `[reject]` (edge 5) Pusta migawka procesów omija straż przodków — aktywacja zwraca proces programu, który nie jest przodkiem MediaStation, a obraz `ApplicationFrameHost` i pulpitu dalej jest sprawdzany
  - `[low]` `[reject]` (edge 6) Stop przed przypisaniem procesu zostawia uchwyt — zwalnia go finalizator; poprawka dodaje stan (grupa z blind 2)
  - `[low]` `[reject]` (edge 7) Ten sam Stop kończy albo zostawia program zależnie od chwili — patrz blind 2 i 3
  - `[medium]` `[patch]` (gap 1) `IsMissing` nie jest sprawdzony dla zainstalowanego programu — asercja w teście odczytu menu Start
  - `[medium]` `[patch]` (gap 2) Prawdziwy odczyt menu Start nie musi dawać programu ze Sklepu — asercja, że jest pozycja z AUMID; test linków bez argumentów liczy tylko pozycje bez AUMID
  - `[medium]` `[patch]` (gap 3) `IsCloaked` nie zwraca `true` w żadnym teście — `StoreAppWindowTests` okrywa niepokazane okno (`DWMWA_CLOAK`); sonda API na ALDER dała `cloaked=1`
  - `[low]` `[patch]` (gap 4) Wybór okna ze Sklepu bez testu okien niewidocznych i z właścicielem — dopisana teoria
  - `[medium]` `[patch]` (gap 5) Brak testu, że po nieudanym odczycie procesów start nie kończy programu — dopisany test
  - `[medium]` `[patch]` (gap 6) Brak testu procesu z aktywacji, którego nie da się otworzyć — dopisany test
  - `[medium]` `[patch]` (gap 7) Zmiana programu ze Sklepu A na B bez testu — patrz blind 10
  - `[low]` `[reject]` (gap other) Spóźniony start może zakończyć pid, który dostał nowszy start — wymaga aktywacji dłuższej niż termin `Starting`; poprawka dodaje stan
  - `[maybe-false]` `[defer]` (intent 1) Koniec programu wykrywa tylko koniec procesu, nie zniknięcie okna — `DW-NEW-2.7-1`, medium (unverified)
  - `[false]` `[reject]` (intent 2) Drugi `StartApp` sesji uruchomionej przez tę instancję aktywuje od nowa — dla kafelka w tle Orchestrator wysyła `ActivateWindow` (`ProgramRunTests`: jedna aktywacja)
  - `[false]` `[reject]` (intent 3) Host aktywuje przed zgłoszeniem istniejącego okna — tak mówi wiersz macierzy „Program działa przed otwarciem”; aktywacja przywraca to okno
  - `[false]` `[reject]` (intent 4) Przy błędzie są dwa wpisy `warn` — bilet wymaga jednego wpisu NativeAppHost; `commandFailed` pętli ma każdy nieudany start, także `exe`
  - `[false]` `[reject]` (intent 5) Wybór okna pomija `CoreWindow` i okna z właścicielem — tak mówi macierz i reguła bazy; `CoreWindow` z sondy jest oknem wewnętrznym ramki
  - `[false]` `[reject]` (intent 6) Zachowania spoza biletu (straż cudzych procesów, zostawienie działającego programu, filtr odinstalowania, ścisły kształt AUMID) — wynikają z macierzy i Design Notes, żadne nie jest wadą
  - `[medium]` `[patch]` (intent 7) Odczyt parsowania i odpowiedź shella dla zainstalowanego programu tylko za atrapą — pokrywa to asercja z gap 1 i 2; `ActivateApplication` i restart zostają dla UM760
  - `[false]` `[reject]` (intent 8) Nie widać czerwonej asercji przed zmianą — uruchomiona na bazie, log `2.7-dev-red.log`

## Design Notes

Decyzje niżej są z 2026-12-27 (auto), Plan 2.7.

**Osobny rekord `StoreApp`, a nie pole w `NativeApp`.** Pomiar w .NET 10 na ALDER: przy `UnmappedMemberHandling.Disallow` pole z `[JsonIgnore]` jest po cichu przyjęte. `aumid` w `apps.json` przestałby więc być błędem. Rekord pochodny bez `JsonDerivedType` zostawia ścisły odczyt, a `OfType<NativeApp>()`, typ, `Back` i `Pointer` działają bez zmian. Zmiany i Eventy (`ProgramEntry`, dwie `…Preference`) nie idą przez `apps.json`, więc tam wystarcza pole `Aumid`.

**Kształt AUMID.** Pomiar tylko do odczytu na ALDER: z 348 pozycji 48 ma `!` w nazwie parsowania. Żadna z nich nie ma ścieżki, a wszystkie pasują do `^[A-Za-z0-9.-]+_[a-z0-9]{13}![A-Za-z][A-Za-z0-9.]*$` i mają najwyżej 83 znaki. Reguła porównuje bez wielkości liter. Pozycja bez `!` zostaje poza listą.

**Start `StoreApp`:**
1. Żywa adoptowana sesja: ten sam raport co dziś (`TryReportExisting`, bez szukania procesów).
2. `RegisterForStartAsync` z sesją, która ma `Aumid`. Potem odczyt listy procesów, potem aktywacja.
3. Błąd HRESULT: gdy `IsMissing`, droga `exeNotFound` (`info` i `ClientNotFound`); inaczej `FailWith` z `activationFailed` i `hresult`.
4. Straż: pid 0, obraz `ApplicationFrameHost.exe` albo drzewo z pid MediaStation lub powłoki daje `FailWith` bez zamykania. Obraz, którego nie da się odczytać, przechodzi.
5. `session.Adopted` = pid był na liście z kroku 2. Host otwiera proces (`_openProcess`); `null` znaczy `exitedBeforeWindow`.
6. Wspólne czekanie na okno i raport. Gdy okna nie ma albo Stop przyszedł w trakcie, host kończy drzewo tylko wtedy, gdy program uruchomił ten start. Programu, który działał wcześniej, nie kończy.

`appLaunch` ma `appId`, `aumid` i `pid`. Każda porażka zwalnia tylko własną sesję.

**Wybór okna.** `PickWindow` czyta `Aumid` z bieżącej sesji, nie z rejestru: po `setProgram` stary program działa dalej. Bez `Aumid` działa reguła bazy.

```csharp
bool Shown(WindowInfo w) => w is { Visible: true, HasOwner: false } && (!_windows.IsCloaked(w.Hwnd) || _windows.IsIconic(w.Hwnd));
var shown = windows.Where(Shown).ToList();
return shown.FirstOrDefault(w => string.Equals(_windows.AppUserModelId(w.Hwnd), aumid, StringComparison.OrdinalIgnoreCase))
    ?? shown.FirstOrDefault(w => tree.Contains(w.Pid) && w.ClassName != "Windows.UI.Core.CoreWindow");
```

Host czyta AUMID i `cloaked` tylko dla sesji ze Sklepu, więc start wpisu `exe` nie robi nowych wywołań.

**„Czy program jest”.** Pomiar na ALDER: `SHCreateItemFromParsingName` działa w MTA i w STA, ok. 15 ms na AUMID. Brak daje `0x80070002`, także dla znanej rodziny z nieznanym id. Port ma własny wątek, więc nie potrzebuje pamięci podręcznej. Inny błąd liczy się jako „jest”, tak jak nieczytelny plik `exe` (AD-31).

**Granice (treść DW-NEW-2.7-1 i akceptacji epiki).**
- Gdy użytkownik zamknie okno znakiem X programu, Windows może trzymać uśpiony proces albo zakończyć go kodem innym niż 0. Kafelek może wtedy dalej wyglądać na działający albo pokazać `Failed`. Sonda zmierzyła tylko odwrotny kierunek: koniec procesu usuwa okno. Typ `native` nie ma obserwatora okien (AD-15), a bilet go nie dodaje. Rozstrzygnie to pomiar na UM760.
- To samo dotyczy programu, który Windows zakończy w tle. Program z pakietu, który odda pracę innemu procesowi i skończy się przed oknem, daje nieudany start, jak dziś wpis `exe`.
- Minimalizacji i powrotu sonda nie mierzyła.

**Testy czułe na obciążenie.** Gdy bramka pada tylko na nich (np. `MoonlightCatalogTests`, `MoonlightPrivacyTests`, `ProgramRunTests`), nie powtarzaj jej bez zmiany. Przenieś z commita `be39ef5c` trzy linie do `<PropertyGroup>` w `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj`, po `<IsTestProject>true</IsTestProject>`, i dopiero wtedy uruchom bramkę. Tych linii nie ma w bazie (sprawdzone 2026-12-27):

```xml
<!-- Many tests block a pool thread while they wait for work that needs the pool. With the default minimum (the CPU count) the pool grows by about one
     thread a second, so at the start of a run a Task.Run can wait more than 20 s and waits of the tests time out. -->
<ThreadPoolMinThreads>100</ThreadPoolMinThreads>
```

Gdy 3.3 albo 4.4 scali je wcześniej, weź wersję z `master`.

## Verification

Maszyna planu: ALDER (`$env:COMPUTERNAME` = `ALDER`, płyta i model `B760 Pro RS/D4`, Windows 11 Home). Dev zapisuje maszynę jeszcze raz. Etap planu nie uruchomił builda, testów ani bramki.

**Commands:**
- `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~OwnAppsTests&Category!=Desktop"` przed zmianą kodu -- expected: nowy test pada na asercji; zapisz nazwę i komunikat.
- `dotnet build MediaStation.slnx` -- expected: 0 błędów i żadnego nowego ostrzeżenia w zmienionych plikach.
- `dotnet test --filter "Category!=Desktop"` -- expected: wszystkie testy przechodzą; pełne wyjście w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\2.7-dev-test-<k>.log`.
- `npm ci`, `npm run contracts`, `npm run build:shell`, `npm run typecheck`, `npm test`, `npm run test:edge` w `web/`, w tej kolejności -- expected: kod wyjścia 0.
- `git diff --stat 868cd1c59755dea3ee3a13816aab67b2f13122a2 -- web src/MediaStation.App/Hosts/Browser src/MediaStation.App/Hosts/Moonlight src/MediaStation.Core/Config/ConfigValidation.cs` -- expected: brak zmian.
- `git diff 868cd1c59755dea3ee3a13816aab67b2f13122a2 -- src/MediaStation.App/CompositionRoot.cs` -- expected: tylko dopisane linie i argumenty.
- `tools/run-gates.ps1 -Ref 2.7` w tle, bez `NO_COLOR`, z limitem co najmniej 60 min -- expected: ostatnia linia `GATE PASS`. Przy czerwonych tylko testach czułych na obciążenie stosuj regułę z Design Notes.

**Manual checks (if no CLI):**
- Przeczytaj zmienione zdania AD-10, AD-15, AD-24, AD-26 i AD-31: żadne nie mówi już, że `aumid` jest do zbudowania albo że okno rozpoznaje WindowManager.

Live (not-applicable: live checks off):
- Dodanie programu ze Sklepu z listy na UM760 i jego ikona na kafelku: `not-applicable`, powód `live checks off`; sprawdza to akceptacja epiki.
- Otwarcie kafelka, Home, drugie otwarcie tego samego okna i zamknięcie z menu na UM760: `not-applicable`, powód `live checks off`; dowodem w bilecie są testy hosta, pętli i `ProgramRunTests`.
- Zamknięcie okna znakiem X programu, a potem stan kafelka na UM760: `not-applicable`, powód `live checks off`; to pomiar dla `DW-NEW-2.7-1`.

### Matrix Test Audit

Etap dev, 2026-12-27, ALDER. Audyt powstał po pierwszym handoffie, na plikach TRX bramki na `2569d1cf` (`2.7-gate\trx`). Commit `c2d48320` po bramce zmienia tylko ten plan. Każdy z 25 wierszy macierzy ma co najmniej jeden test, który działał i przeszedł. Audyt nie wymagał nowego testu.

| # | Wiersz macierzy | Testy (wszystkie Passed) |
|---|---|---|
| 1 | Lista | `ProgramListTests.A_program_of_the_Store_stays_without_a_link_target_and_with_a_package_aumid` |
| 2 | Klucz i ikona | `ProgramListTests.The_key_of_a_program_of_the_Store_is_its_aumid_without_letter_case_and_the_first_item_stays`, `ProgramListTests.The_port_gives_the_aumid_of_a_program_of_the_Store_and_its_icon` |
| 3 | Dwie pozycje z tym samym AUMID | `ProgramListTests.The_key_of_a_program_of_the_Store_is_its_aumid_without_letter_case_and_the_first_item_stays` |
| 4 | Zapis | `OrchestratorProgramsTests.A_program_of_the_Store_is_written_as_its_aumid_and_starts_as_a_program`, `OrchestratorProgramsTests.A_failed_write_adds_no_tile`, `OwnAppsTests.A_program_of_the_Store_is_written_as_its_aumid_and_a_program_file_as_its_exe`, `OwnAppsTests.A_new_page_goes_to_the_end_of_ownApps_and_keeps_the_rest_of_the_file` |
| 5 | `setProgram` `exe`↔`aumid` | `OrchestratorProgramsTests.A_tile_goes_from_a_program_file_to_a_program_of_the_Store_and_back`, `OrchestratorProgramsTests.Another_program_of_the_Store_for_a_tile_reaches_the_hosts`, `OrchestratorProgramsTests.A_key_that_is_not_in_the_list_is_refused_without_a_write`, `OwnAppsTests.A_program_of_the_Store_is_written_as_its_aumid_and_a_program_file_as_its_exe` |
| 6 | `setProgram` z tym samym AUMID | `OrchestratorProgramsTests.The_program_of_the_Store_that_the_tile_has_is_not_written_again_in_any_case_of_letters` |
| 7 | Ten sam kafelek | `OrchestratorProgramsTests.A_program_of_the_Store_is_of_the_tile_with_its_aumid_and_never_of_a_program_file` |
| 8 | Odczyt wpisu | `OwnAppsTests.A_native_entry_with_a_package_aumid_is_a_program_tile`, `OwnAppsTests.The_program_of_the_Store_is_a_StoreApp_with_its_picture_and_without_a_path` |
| 9 | Zły `aumid` | `OwnAppsTests.A_bad_aumid_skips_the_entry`, `OwnAppsTests.The_aumid_has_at_most_256_characters`, `PreferencesStoreTests.A_bad_value_is_a_log_warning_with_the_path_only_and_a_check_config_warning_with_exit_0` |
| 10 | `exe` i `aumid` razem | `OwnAppsTests.With_exe_and_aumid_the_exe_wins_and_keeps_its_rule` |
| 11 | Okno w ramce | `NativeAppHostTests.A_program_of_the_store_is_activated_and_its_frame_is_the_window_of_the_activated_process` |
| 12 | Okno bez ramki | `NativeAppHostTests.A_program_without_a_frame_is_the_window_of_the_activated_process_tree` |
| 13 | Ukryta ramka | `NativeAppHostTests.A_cloaked_frame_is_no_window_until_it_shows`, `NativeAppHostTests.Another_window_is_not_chosen_and_the_start_fails_with_one_warning_and_ends_the_program` |
| 14 | Zminimalizowane okno | `NativeAppHostTests.A_minimized_cloaked_window_is_the_window` |
| 15 | Cudze okno | `NativeAppHostTests.Another_window_is_not_chosen_and_the_start_fails_with_one_warning_and_ends_the_program` |
| 16 | Program działa przed otwarciem | `NativeAppHostTests.A_program_that_ran_before_the_tile_opens_is_reported_as_adopted`, `NativeAppHostTests.A_failed_start_of_a_program_that_ran_before_leaves_it_running` |
| 17 | Home i drugie otwarcie | `ProgramRunTests.A_program_of_the_Store_becomes_a_tile_that_activates_it_once_and_then_its_next_program` |
| 18 | Zamknięcie | `NativeAppHostTests.A_stop_sends_close_to_the_frame_and_the_program_exits`, `NativeAppHostTests.A_program_that_does_not_answer_close_gets_its_activated_tree_killed` |
| 19 | Aktywacja daje cudzy pid | `NativeAppHostTests.An_activation_that_gives_a_foreign_process_fails_and_ends_nothing` |
| 20 | Koniec programu | `NativeAppHostTests.A_program_that_exits_after_its_window_gives_its_exit_code`, `OrchestratorAvailabilityTests.Exit_code_0_of_a_native_app_in_the_foreground_goes_to_the_home_screen_and_not_running`, `OrchestratorAvailabilityTests.Other_exit_code_or_unknown_code_of_a_native_app_is_a_failure` |
| 21 | Brak programu | `AvailabilityPortTests.Only_the_answer_that_no_app_has_the_aumid_counts_as_missing`, `AvailabilityPortTests.Windows_does_not_know_an_aumid_that_no_app_has`, `NativeAppLoopTests.A_start_of_a_missing_program_of_the_store_writes_exactly_one_warning_and_no_error` |
| 22 | Błąd aktywacji | `NativeAppHostTests.An_activation_error_of_an_installed_program_fails_with_one_warning_and_its_code`, `NativeAppLoopTests.A_start_with_an_activation_error_ends_failed_with_one_warning_of_the_host` |
| 23 | Brak okna | `NativeAppHostTests.Another_window_is_not_chosen_and_the_start_fails_with_one_warning_and_ends_the_program` |
| 24 | Aktywacja programu, którego nie ma | `NativeAppHostTests.An_activation_of_a_program_that_windows_does_not_know_is_a_missing_program`, `NativeAppLoopTests.A_start_of_a_missing_program_of_the_store_writes_exactly_one_warning_and_no_error` |
| 25 | Administrator | `NativeAppHostTests.A_program_of_the_store_is_activated_and_its_frame_is_the_window_of_the_activated_process`, `NativeAppHostTests.A_read_of_the_token_that_throws_gives_no_value_and_the_start_succeeds` |

Miejsca, w których test programu ze Sklepu nie sprawdza całego wiersza:
- Wiersz 4: brak kafelka po nieudanym zapisie sprawdza test z programem z `exe`. Ta droga nie zależy od rodzaju programu.
- Wiersz 9: testy z `aumid` sprawdzają pominięcie wpisu i ścieżkę. `warn preferenceIgnored` i pozostanie wpisu w pliku sprawdzają wspólne testy czytnika i zapisu.
- Wiersz 20: test hosta sprawdza tylko kod 0. `NotRunning` i `Failed` sprawdzają testy Orchestratora dla `native` z `exe`; reguła patrzy na typ `Native`, który ma też `StoreApp`.
- Wiersz 23: termin „przed `Starting`” wynika ze wspólnego `HostWindow.Timeout`. Test nie porównuje terminów.
- Wiersz 25: odczyt, który rzuca, sprawdza test z `exe`. Droga odczytu tokenu jest wspólna.

### Merge of master 2026-12-27

Etap dev #2, ALDER (`$env:COMPUTERNAME` = `ALDER`, płyta i model `B760 Pro RS/D4`, Windows 11 Home).

Commit scalenia: `0a0a1923deb50a90fde687961adb4f3a11b79c0e`. Rodzice: `1787de8e` (branch ticketu) i `23c9a7e1` (`master`). Przed scaleniem `868cd1c5` był przodkiem `HEAD`.

Konflikty (lista w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\2.7-dev-2-conflicts.txt`):
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: obie strony dopisały wpisy na końcu pliku. Wynik to plik z `master` bez zmian, a za nim wpisy `DW-NEW-2.7-1`, `DW-NEW-2.7-2` i `DW-NEW-2.7-3` z brancha. Plik ma nadal końce linii LF.

Przed commitem `git diff --name-only --diff-filter=U` nie wypisał nic. `git diff --check` dał kod 0 bez uwag. `git grep` po znacznikach konfliktu nic nie znalazł (kod 1).

Przegląd `bmad-review` nie działał: jedyny plik z konfliktem leży w `_bmad-output/`. Ten etap nie dodał nowego wpisu DW.

Komendy (wszystkie na `0a0a1923`, w jednym procesie pod mutexem `Local\MediaStation.Gate`). Logi są w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`:

| Komenda | Kod | Wynik | Log |
|---|---|---|---|
| `dotnet build MediaStation.slnx` | 0 | 0 błędów; 19 ostrzeżeń, żadne z powodu zmian ticketu | `2.7-dev-2-build.log` |
| `dotnet test --filter "Category!=Desktop"` | 0 | 7987/7987, czerwonych brak | `2.7-dev-2-test-1.log` |
| `dotnet test tests/MediaStation.Core.Tests --no-build --filter "FullyQualifiedName~OwnAppsTests&Category!=Desktop"` | 0 | 85/85 | `2.7-dev-2-ownapps.log` |
| `npm ci` (w `web/`) | 0 | | `2.7-dev-2-npm-ci.log` |
| `npm run contracts` | 0 | | `2.7-dev-2-npm-contracts.log` |
| `npm run build:shell` | 0 | | `2.7-dev-2-npm-build-shell.log` |
| `npm run typecheck` | 0 | | `2.7-dev-2-npm-typecheck.log` |
| `npm test` | 0 | 2761/2761, czerwonych brak | `2.7-dev-2-test-2.log` |
| `npm run test:edge` | 0 | 174/174, czerwonych brak | `2.7-dev-2-test-3.log` |
| `git diff --stat 23c9a7e1 HEAD -- web src/MediaStation.App/Hosts/Browser src/MediaStation.App/Hosts/Moonlight src/MediaStation.Core/Config/ConfigValidation.cs` | 0 | brak zmian | — |
| `git diff 23c9a7e1 HEAD -- src/MediaStation.App/CompositionRoot.cs` | 0 | tylko dopisane argumenty i linie | — |

Dwie komendy `git diff` porównują z `23c9a7e1`, a nie z `868cd1c5`. Dzięki temu pokazują tylko zmiany ticketu, bez zmian z `master`. Krok „test przed zmianą kodu” z listy komend nie ma już stanu czerwonego, bo kod jest zmieniony; filtr `OwnAppsTests` działa teraz na zielono. Pełnej bramki `tools/run-gates.ps1` ten etap nie uruchomił: uruchamia ją Epic Lead na scalonym drzewie. Live checki: `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built

Etap dev, 2026-12-27, ALDER (`$env:COMPUTERNAME` = `ALDER`, płyta i model `B760 Pro RS/D4`, Windows 11 Home).

**Zmiana.** Lista programów pokazuje programy ze Sklepu (nazwa parsowania z kształtem AUMID pakietu, bez ścieżki). Kafelek zapisuje `program: { aumid }`. NativeAppHost aktywuje taki program przez `ActivateApplication`, wybiera okno po `AppUserModel.ID` albo z drzewa procesu z aktywacji, podaje pid z aktywacji jako `rootPid` i z jego tokenu czyta `elevated`. „Niedostępne” pyta `shell:AppsFolder` o AUMID.

**Pliki:**
- `src/MediaStation.Core/Config/PackageAppId.cs` — jedna reguła kształtu AUMID dla pliku i listy.
- `src/MediaStation.Core/Config/{AppsConfig,Preferences,PreferencesReader,SettingsReducer}.cs`, `Contracts/ProgramMessages.cs` — `StoreApp`, pole `Aumid`, odczyt i zapis `program: { aumid }`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.{Programs,Settings,Preferences}.cs` — `tileAppId`, zapis i nowa ikona dla AUMID.
- `src/MediaStation.App/Hosts/Native/{StoreApps,StoreActivation}.cs` — aktywacja i „czy program jest”.
- `src/MediaStation.App/Hosts/{Native/NativeAppHost,ProcessAppHost,HostSession,AvailabilityPort}.cs` — start, okno, cudze procesy, `elevated`, dostępność.
- `src/MediaStation.App/Hosts/Programs/{AppsFolderReader,ProgramRules,ProgramListPort}.cs` — nazwa parsowania i pozycje ze Sklepu.
- `src/MediaStation.App/Platform/{Window/IWindowApi,Window/Win32WindowApi,System/NativeMethods.txt}`, `CompositionRoot.cs` (tylko dopisane argumenty).
- `tests/MediaStation.Core.Tests`, `tests/MediaStation.App.Tests` — testy wierszy macierzy; nowe `NativeAppHostTests.Store.cs` i `StoreAppWindowTests.cs`.
- architektura (AD-10, AD-15, AD-24, AD-26, AD-31) i `deferred-work.md`.

**Przegląd (thorough, 4 soczewki, 37 znalezisk):** high 0, medium 10, low 13, false 8, maybe-false 6. Załatane: 13 wierszy (10 medium, 3 low; głównie brakujące testy, `catch` odczytu AUMID, zduplikowane wpisy `NativeMethods.txt`). Odłożone: `DW-NEW-2.7-1`, `DW-NEW-2.7-2` (medium, unverified). Odrzucone: 20 wierszy, każdy z powodem w `## Review Triage Log`.

**Kontrola po przeglądzie:** `followup_review_recommended: true`, bo załatano więcej niż jedno znalezisko medium. Niesprawdzone ryzyko: żaden test nie woła prawdziwego `ActivateApplication` (`StoreApps.Activate`), a wybór prawdziwej ramki `ApplicationFrameHost` działa tylko na atrapie okien.

**Weryfikacja:**
- Czerwony test na bazie (kopia `ac575339` z nowym testem): `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~OwnAppsTests&Category!=Desktop"` — kod 2, asercja w `A_native_entry_with_a_package_aumid_is_a_program_tile` (`2.7-dev-red.log`).
- Przed commitem `9968928d`, pod mutexem bramki: `dotnet build MediaStation.slnx` — kod 0, 0 błędów, brak nowych ostrzeżeń w zmienionych plikach; `dotnet test --filter "Category!=Desktop"` — kod 2, 7834 z 7835, czerwony `OrchestratorProgramsTests.A_program_of_the_Store_is_of_the_tile_with_its_aumid_and_never_of_a_program_file` (`2.7-dev-test-1.log`; błąd testu: pozycja listy z `exe` i AUMID naraz nie istnieje; poprawiony w `9968928d`); w `web/`: `npm ci`, `npm run contracts`, `npm run build:shell`, `npm run typecheck` — kod 0; `npm test` — kod 0, 2761 (`2.7-dev-test-2.log`); `npm run test:edge` — kod 0, 174 (`2.7-dev-test-3.log`).
- `tools/run-gates.ps1 -Ref 2.7` na `2569d1cf` — kod 0, `GATE PASS`; `dotnet test` 7840 z 7840 (`2.7-dev-test-4.log`), `npm test` 2761, `test:edge` 174, self-testy i `coverage-map` PASS. Logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\2.7-gate`. Czas kroków: 2327,7 s (suma z logu bramki).
- `git diff --stat 868cd1c5… -- web …/Hosts/Browser …/Hosts/Moonlight …/ConfigValidation.cs` — brak zmian. `git diff 868cd1c5… -- src/MediaStation.App/CompositionRoot.cs` — tylko dopisane argumenty (dwie linie zmienione, żeby je dopisać).
- Ręcznie: zmienione zdania AD-10, AD-15, AD-24, AD-26, AD-31 nie mówią już, że `aumid` jest do zbudowania ani że okno rozpoznaje WindowManager.
- Live: `not-applicable`, powód `live checks off` (lista w `## Verification`).

**Ryzyka, które zostają:** `DW-NEW-2.7-1` (zamknięcie znakiem X i nowa ramka), `DW-NEW-2.7-2` (program oddający pracę innemu procesowi); dodanie, otwarcie, Home i zamknięcie na prawdziwym programie ze Sklepu sprawdza akceptacja epiki na UM760.

## Independent review

Niezależny przegląd (`bmad-review`, headless), 2026-12-27, ALDER (`$env:COMPUTERNAME` = `ALDER`, płyta i model `B760 Pro RS/D4`, Windows 11 Home). Diff `868cd1c5...c92bb1f2` bez planu. Soczewki: `adversarial` (16 znalezisk), `edge-case-hunter` (16, w tym 3 o twierdzeniach planu), `verification-gap` (5). Razem 37: patch 13, defer 3, reject 21. Decyzje są (auto).

**Patch (13 znalezisk, 6 zmian):**
- (adversarial 3, edge 1, claim 1) Pusty odczyt listy procesów po aktywacji omijał straż MediaStation i pulpitu, więc późniejszy Stop mógł zakończyć ich drzewo. `IsForeignProcess` zwraca teraz `true`, gdy lista jest pusta: start jest nieudany, a host niczego nie kończy. To zmienia ocenę `edge 5` z pierwszego przeglądu.
- (adversarial 8, gap 3) Okno `Windows.UI.Core.CoreWindow` z AUMID wpisu mogło wygrać z ramką, a macierz go zabrania. Wykluczenie działa teraz dla obu dróg wyboru w `PickWindow`.
- (adversarial 6, edge 6, claim 3) Wyjątek po aktywacji zostawiał program bez sesji i bez zwolnienia uchwytu. Droga `exe` zostawia sesję w rejestrze, więc powód odrzucenia `edge 1` w pierwszym przeglądzie był błędny. Obie drogi porażki po otwarciu procesu używają teraz `EndFailedStart`: program kończy się tylko wtedy, gdy uruchomił go ten start.
- (adversarial 12, edge 12, gap 1; `also_consider`) Nowy test woła prawdziwe `StoreApps.Activate` z AUMID, którego nie ma żaden program. Windows odmawia (`0x80073CF1`), pid jest równy 0 i nic się nie uruchamia. Test sprawdza obiekt COM, wywołanie i drogę HRESULT.
- (gap 2) Nowy test: Stop w czasie czekania na okno programu, który działał wcześniej. Proces zamyka Stop, a start nie zwalnia obiektu procesu.
- (gap 4) Nowy test: zmiana programu ze Sklepu na inny z tą samą ikoną przywraca brakującą ikonę kafelka (`SamePicture`).

**Defer (3):**
- (adversarial 1) Ponowne otwarcie kafelka, który przejął działający program, a okna już nie widać, kończy ten proces przed nową aktywacją. Tak działa wspólna baza, także dla `exe`. Dopisane do `DW-NEW-2.7-1`.
- (adversarial 2, edge 8) Program z wieloma kopiami może dostać okno starej kopii i `rootPid` nowej. `DW-NEW-2.7-3`, medium (unverified), `owner: backlog`.

**Reject (21):**
- (adversarial 4, edge 2) Nieczytelny obraz procesu przechodzi przez straż: odczyt obrazu potrzebuje tylko `PROCESS_QUERY_LIMITED_INFORMATION`. Procesu, który tego odmawia, `SystemHostProcess.Open` też nie otworzy, więc start jest nieudany i nic nie jest kończone.
- (adversarial 5, edge 4, gap 5) Stop w czasie aktywacji programu, który już działał: host go nie kończy (decyzja planu, krok 6). Uchwyt zwalnia finalizator.
- (adversarial 7, edge 11) `ActivateApplication` bez limitu czasu: termin `Starting` pilnuje Orchestrator, a `Process.Start` też nie ma limitu.
- (edge 3) Spóźniony pierwszy start kończy proces nowszego startu: wymaga aktywacji dłuższej niż termin `Starting`. Poprawka dodaje stan między startami.
- (adversarial 9) Zamknięcie może skończyć się końcem drzewa po 5 s: tak każe wymaganie „Zamknięcie”.
- (adversarial 10) Dwa kafelki z jednym procesem: AD-10 dopuszcza to także dla dwóch wpisów `exe`.
- (adversarial 11) Pozycja ze ścieżką i AUMID zostaje programem `exe`: tak każe wymaganie „Pierwszeństwo `exe`”. Pomiar planu na ALDER: żadna z 48 pozycji z `!` nie ma ścieżki.
- (adversarial 13) Prawdziwa ramka tylko na atrapie: sonda na UM760 zmierzyła klasę, AUMID i obcy pid ramki (Notes biletu). Test z prawdziwym programem wymaga pulpitu, więc zostaje dla akceptacji epiki na UM760.
- (adversarial 14) Wpis `foreignProcess` nie mówi, która reguła zadziałała: `appLaunch` tuż przed nim ma AUMID i pid.
- (adversarial 15) `exeNotFound` dla brakującego programu ze Sklepu: tak mówi plan (start, krok 3).
- (adversarial 16, edge 5) Stop w czasie aktywacji, która się nie udała, daje w logu powód błędu aktywacji: start i tak jest nieudany, a wpis mówi prawdę o aktywacji.
- (edge 7, claim 2) Proces, którego nie da się otworzyć, ma powód `exitedBeforeWindow`: start jest nieudany z jednym `warn`. Uwaga o dowodzie jest słuszna (start `exe` nie używa `Open`, używa go tylko adopcja), ale nie wskazuje wady.
- (edge 9) Okno powitalne z drzewa przed oknem z AUMID: ta sama reguła co dla `exe`, a typ `native` nie ma obserwatora okien (AD-15).
- (edge 10) `elevated` z procesu aktywacji, a nie z procesu potomnego: tak każe wymaganie „Administrator”.
- (edge 13) Test menu Start wymaga programu z pakietu: Ustawienia Windows są pakietem w każdym Windows z pulpitem.

**Weryfikacja (ALDER, na `e84ded43`):**
- Czerwony dowód: nowe testy na `NativeAppHost.cs` z `c92bb1f2` dają 4 czerwone z 148: `A_core_window_with_the_aumid_is_not_the_window_beside_the_frame`, `An_exception_after_the_activation_ends_only_a_program_that_the_start_ran` (oba przypadki) i `An_activation_that_gives_a_foreign_process_fails_and_ends_nothing("no process list")` (`2.7-review-red.log`). Testy z gap 1, gap 2 i gap 4 utrwalają zachowanie, które już działało.
- `tools/run-gates.ps1 -Ref 2.7`, bez `NO_COLOR`: kod 0, `GATE PASS`; `DOTNET passed=7847 failed=0 skipped=0`, `npm test` 2761, `test:edge` 174, self-testy i `coverage-map` PASS. Log: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\2.7-review-gate-1.log`, kroki w `2.7-gate-2`. Czas kroków: 2378,6 s (suma z logu bramki).
- `tools/run-gates.ps1 -SelfTest`: `SELFTEST PASS (55 cases)` w Windows PowerShell 5.1 i w pwsh 7, kod 0 (`2.7-review-gate-selftest-51.log`, `2.7-review-gate-selftest-7.log`).
- `web/`, hosty Browser i Moonlight oraz `ConfigValidation.cs` bez zmian od bazy; przegląd nie zmienił `CompositionRoot.cs`.
- Pełny osobny `dotnet test` nie był uruchamiany: bramka uruchamia ten sam zestaw z filtrem `Category!=Desktop`.
- Punkty żywe biletu: `not-applicable`, powód `live checks off`. Udanej aktywacji prawdziwego programu i prawdziwej ramki nadal nie sprawdza żaden test; sprawdza to akceptacja epiki na UM760.
