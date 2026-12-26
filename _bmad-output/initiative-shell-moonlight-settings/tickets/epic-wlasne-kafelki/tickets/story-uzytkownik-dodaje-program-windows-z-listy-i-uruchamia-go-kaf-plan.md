---
title: 'Użytkownik dodaje program Windows z listy i uruchamia go kafelkiem'
type: feature
ticket: '6'
created: '2026-12-26'
status: built
baseline_revision: '54a08743e6a43f10c09d24c6172ce2bebf19161b'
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
deferred:
  - summary: >-
      DW-NEW-2.6-1: adopcja programu native patrzy tylko na ścieżkę exe.
    evidence: |-
      `NativeAppHost` adoptuje działający proces po samej ścieżce `exe`. Dwa programy z listy z tym samym `exe` i różnymi
      `args` mogą dzielić okno, a kafelek Edge albo innego programu, który MediaStation już uruchomiło, może przejąć i zamknąć
      cudzy proces. Zmiana adopcji dotyka każdego wpisu `native`, a intencja biletu ją wyklucza. Niezależny przegląd podniósł
      severity na high: zamknięcie takiego kafelka kończy drzewo cudzego procesu (Edge, `explorer.exe`).
    location: >-
      src/MediaStation.App/Hosts/Native/NativeAppHost.cs
    severity: high
  - summary: >-
      DW-NEW-2.6-2: odczyt listy programów nie ma limitu czasu.
    evidence: |-
      Core czeka na `ProgramsRead` bez timera; zawieszony odczyt powłoki Windows zostawia „Szukam programów…” do restartu.
      Nie wiadomo, czy taki odczyt może się zdarzyć; rozstrzygnie to zawieszenie zaobserwowane na prawdziwej maszynie.
    location: >-
      src/MediaStation.Core/Orchestrator/Orchestrator.Programs.cs
    severity: medium (unverified)
  - summary: >-
      DW-NEW-2.6-3: start z kafelka różni się od startu ze skrótu.
    evidence: |-
      App dzieli argumenty skrótu na listę, a host składa je od nowa, więc program, który sam czyta linię poleceń, może dostać
      inny tekst. Folder „Rozpocznij w” ginie. Intencja biletu wyklucza zmianę startu procesu.
    location: >-
      src/MediaStation.App/Hosts/Programs/AppsFolderReader.cs
    severity: medium
---

<intent-contract>

## Intent

**Traces:** E02-REQ-12, E02-REQ-15, E02-REQ-16, E02-REQ-22, OKR-1, INV-1, INV-2, INV-5, INV-8

**Problem:** Użytkownik może dodać z kanapy tylko stronę WWW. Kafelek programu Windows wymaga dziś ręcznego wpisu w `apps.json` ze ścieżką do `exe` i z plikiem ikony.

**Approach:** Podstrona „Dodaj kafelek” dostaje wiersz „Program Windows” z listą programów z menu Start. App czyta listę w tle i zapisuje ikony w `data\images\`, a Core trzyma ścieżki u siebie i wysyła do Shella tylko klucz, nazwę, ikonę i kafelek, który ma już ten program. Wybór zapisuje w `ownApps` wpis `native`, który trafia do rejestru przez `SetAppRegistry` i działa bez restartu. Każdy obrazek w komunikacie ma od teraz host (`ImageRef`).

## Boundaries & Constraints

**Always:**
- INV-1, INV-2, INV-5, INV-8. Reguły AD-16, AD-24, AD-25, AD-26, AD-27 i AD-31 z `master` obowiązują bez zmian.
- Shell nie dostaje i nie wysyła ścieżki ani argumentów. Zna tylko `programKey`, `name`, `icon`, `tileAppId` i `programName`.
- Ścieżki, argumentów i nazw programów z listy nie ma w logu listy, w `ToString()` komend, Eventów i zmian ani w tekście błędu. Log listy ma liczbę pozycji i czas. Wpis `appLaunch` hosta zostaje taki jak dziś.
- Na `ReadPrograms` zawsze przychodzi jedna odpowiedź, także po wyjątku.
- Host obrazka wybiera Core ze źródła wpisu: `ownApps` daje `images`, `apps.json` i rejestr wbudowany dają `icons`. Nie decyduje o nim `appId`, typ ani nazwa pliku.
- App zapisuje plik ikony, zanim poda listę. App nie usuwa żadnego pliku z `data\images\`.
- Nazwa pliku w `icon` i pole `program` idą do `preferences.json` w jednym zapisie.
- Wpisy `native` z `apps.json`, pole `icon` w `apps.json`, folder `config/icons/` i host `icons.mediastation.example` zostają bez zmian.
- Każdy nowy tekst jest w obu słownikach. `hitl` zostaje `false`. Testy .NET idą tylko z filtrem `Category!=Desktop`.

**Never:**
- Programy ze Sklepu, `aumid` i `ActivateApplication` (2.7); nowe okna strony (2.8).
- Zdanie o administratorze nad listą, `elevated` i `warn programElevated` (2.10).
- `moonlightProgramKey`, „Obecny program”, lista w sekcji Moonlight, `setMoonlightProgram`, okładki gier, wiersz „Gra z Moonlight” (epic-hosty-moonlight). Komunikat `programs` nie ma pustego pola na zapas.
- Zmiana hosta przeglądarki, hosta Moonlight, adopcji `native` i sposobu startu procesu. Zmiany w `web/page/drivers/` i `web/page/runtime/`.
- Zapis listy programów na dysk. Własna ikona kafelka wybrana przez użytkownika. Drugi host po błędzie pierwszego.
- Żywe checki, sondy, start aplikacji, Edge z oknem, konto Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E02-REQ-15 | Reguła listy | Zapisane dane: dwa programy `exe`, odinstalator, adres `.url`, pomoc `.chm`, pozycja bez nazwy, pozycja bez `exe`, plik `exe`, którego nie ma | Tylko dwa programy | Inne pozycje pominięte bez wpisu w logu |
| E02-REQ-15 | Dwa skróty do tego samego | To samo `exe` i te same `args` dwa razy | Jedna pozycja, pierwsza z odczytu | Brak |
| E02-REQ-15 | Klucz | Ten sam program w dwóch odczytach; to samo `exe` z innymi `args` | Ten sam klucz; dwa różne klucze | Brak |
| E02-REQ-15 | Kolejność | `Żabka`, `Zoom`, `łuk`, `Lato`, `Ćma`, `Czat` w `pl` i w `en` | Kolejność `CompareInfo` języka tekstów, bez różnicy wielkości liter | Równe nazwy: kolejność według klucza |
| E02-REQ-15 | Kafelek programu | Program z `ownApps`, z `apps.json`, ukryty; to samo `exe` z innymi `args`; inna wielkość liter w `exe` | `tileAppId` dla trzech pierwszych i dla ostatniego; `null` dla innych `args` | Brak |
| E02-REQ-15 | Dwa kafelki z tym samym programem | Wpis w `ownApps` i w `apps.json` | `tileAppId` pierwszego w kolejności skutecznej | Brak |
| E02-REQ-15 | Goła nazwa `exe` w `apps.json` | `exe: notepad.exe` | `null`, bo nie jest pełną ścieżką | Brak |
| E02-REQ-15 | Nieudany odczyt | Czytnik rzuca wyjątek | `programs` z pustą listą; jeden `warn programListFailed` | Shell pokazuje tylko ostatni wiersz, z fokusem |
| E02-REQ-15 | Druga prośba w czasie odczytu | `requestPrograms` dwa razy przed odpowiedzią | Jedna komenda `ReadPrograms`, jedna odpowiedź | Brak |
| E02-REQ-15 | Wstecz w czasie wczytywania | Lista jeszcze nie przyszła | Wstecz od razu zamyka listę; późna odpowiedź niczego nie otwiera | OK, Góra, Dół, Lewo i Prawo nic nie robią |
| E02-REQ-15 | Skok po literach | Nazwy `7-Zip`, `Ala`, `ananas`, `Ćma`, `Czat`; Prawo i Lewo | Prawo: pierwszy wiersz następnej litery; Lewo: pierwszy wiersz poprzedniej litery; nazwy bez litery na początku to jedna grupa | Na krańcach fokus stoi |
| E02-REQ-15 | Ostatni wiersz | Fokus na wierszu o menu Start | OK nic nie robi; Lewo idzie do ostatniej litery; Prawo nic nie robi | Brak |
| E02-REQ-15 | Ikona pozycji | Plik zapisany; Windows nie daje ikony; zapis się nie udał | `ImageRef{ images, <64 hex>.png }`; `null`; `null` | Pozycja zostaje na liście, z symbolem `web_asset` |
| E02-REQ-16 | Dodanie | `addProgram{ programKey }` z ostatniej listy | Jeden zapis; potem w jednym kroku `SetAppRegistry`, snapshot z kafelkiem na końcu Video, `settings` i `settingResult{ ok, args.appId }` | Brak |
| E02-REQ-16 | Kolizja identyfikatora | Generator daje zajęty identyfikator, potem wolny | `program-<8 hex>` z wolnym identyfikatorem | Brak |
| E02-REQ-16 | Nieznany klucz | `addProgram` albo `setProgram` z kluczem spoza listy, także po nieudanym odczycie | `settingResult{ ok: false, errorCode: unknownProgram }`, bez zapisu | Lista zostaje; „Nie udało się zapisać. Spróbuj jeszcze raz.” |
| E02-REQ-16 | Nieudany zapis | `PreferencesWriteFailed` po `addProgram` | Brak kafelka, brak `SetAppRegistry`, wynik bez `appId` | Lista zostaje z tym samym tekstem błędu |
| E02-REQ-12 | Zmiana programu | `setProgram{ appId, programKey }` na własnym programie, także działającym | Nowe `program`, `title` i `icon` w jednym zapisie; `SetAppRegistry`; działające okno zostaje | Brak |
| E02-REQ-12 | Ten sam program | `setProgram` z programem, który kafelek już ma | `settingResult{ ok }` bez zapisu | Brak |
| E02-REQ-12 | Zły cel | `setProgram` dla kafelka z `apps.json`, dla strony WWW, dla nieznanego albo usuwanego `appId` | `settingResult{ ok: false, errorCode: unknownTile }` | Bez zapisu |
| E02-REQ-16 | Wpis przy starcie | `native` z `program: { exe, args }`, `icon` i `title` w `ownApps` | Kafelek w rejestrze, na końcu swojej zakładki | Brak |
| E02-REQ-16 | Zły wpis | Brak `program`; `program` bez `exe`; pusty `exe`; `args` nie jest listą tekstów; tylko `aumid` | Wpis pominięty; reszta działa; wpis zostaje w pliku | `warn preferenceIgnored` ze ścieżką `$.ownApps[i].program` |
| E02-REQ-16 | Zły kształt ikony we wpisie | `icon: "..\\x.png"`, `icon: 5` | Kafelek jest, `icon` to `null` | `warn preferenceIgnored` ze ścieżką `$.ownApps[i].icon` |
| E02-REQ-16 | Identyfikator i typ | `site-…` z `type: native`; `program-…` z `type: website` | Wpis pominięty | `warn preferenceIgnored` |
| E02-REQ-16 | Długa nazwa programu | `title` własnego programu ponad 40 elementów tekstu | Kafelek zostaje z całą nazwą | Brak |
| E02-REQ-16 | Host obrazka | `native` z `apps.json` i z `ownApps` z tą samą nazwą pliku; `website`; pozycja `programs` | `icons`; `images`; `null`; `images` | Brak |
| E02-REQ-16 | Brak pliku ikony | Plik jest tylko w `config\icons\`, nie w `data\images\` | `icon: null` | `warn appIconMissing{ appId, icon }` |
| E02-REQ-16 | Zły obrazek w komunikacie | `icon` jako tekst; bez `host`; z hostem `covers`; bez `file` | Shell odrzuca cały komunikat, w `snapshot` i w `programs` | Zostaje ostatni dobry stan |
| E02-REQ-16 | Plik znika później | `<img>` zgłasza błąd; potem snapshot z tym samym obrazkiem; potem z innym plikiem | Nazwa albo `web_asset`; brak drugiego żądania; nowy adres jest ładowany | Brak |
| E02-REQ-16 | Dwa odczyty listy | Ta sama lista dwa razy | Brak nowych i usuniętych plików; pliki nie są pisane drugi raz | Brak |
| E02-REQ-16 | Usunięcie kafelka | `removeTile` na własnym programie | Kafelek i wpis znikają; plik ikony zostaje; profilu nie ma, więc `removedProfiles` się nie zmienia | Brak |
| E02-REQ-16 | Start z argumentami | `exe` ze spacją w ścieżce i `args` `one`, `two words`, `--path=C:\a b\`, `say "hi"` | Proces dostaje dokładnie te cztery argumenty | Brak |

</intent-contract>

## Code Map

Ścieżki od katalogu głównego repo. Numery linii są z bazy `12cf3520`.

**Core, config i wybory** (`src/MediaStation.Core/Config/`)
- `Preferences.cs:61,80` -- `OwnApps: IReadOnlyList<WebsiteApp>`; `Equals` porównuje przez `SequenceEqual`; unia `PreferenceChange` z `OwnWebsitePreference`, `WebsiteUrlPreference` i `TileRemovedPreference`. Wzór na redagowany `ToString`.
- `PreferencesReader.cs:139-211` -- `OwnApps()` przyjmuje tylko `^site-[0-9a-f]{8}\z` i `website`. `IsSiteId` służy też `removedProfiles`: nie rozszerzaj jej, dodaj drugą funkcję.
- `SettingsReducer.cs` -- `Apply` ze `switch` po zmianie; `default` rzuca wyjątek.
- `AppsConfig.cs` -- `NativeApp(Id, Category, Title, Icon, Exe) { Args, Back, Pointer }`. `Args` porównuje się dziś przez referencję.
- `AppRegistry.cs:15` -- `Compose`. `ConfigValidation.cs:28` -- `IconOf`. `ShellSnapshotFactory.cs:44` -- używa `IconOf`.
- `WindowsPaths.cs` -- pełna ścieżka bez `System.IO.Path`, który jest w Core zakazany.

**Core, kontrakty i Orchestrator**
- `Contracts/ShellSnapshot.cs:52` (`string? Icon`), `Contracts/ShellSettings.cs` (`SettingsTile`, `SettingChange`, `SettingErrorCode`), `Contracts/Messages.cs`, `MessageTypes.cs` (`All` i nazwy zarezerwowane, ok. :121), `Envelope.cs:25-34`, `ContractJson.cs:118-127` (typy w schemacie).
- `Contracts/AppCommands.cs` -- `SetAppRegistry`: wzór na `[JsonIgnore]` i redagowany `ToString`. `Contracts/AvailabilityMessages.cs` i `Ports/Ports.cs:224` -- wzór pary komenda i Event oraz portu.
- `Orchestrator/Orchestrator.cs` -- konstruktor (`newSiteId`), `OrchestratorResult`, `Snapshot()` :366, `AddApp` :261 i :427, `AppState.Icon` :460.
- `Orchestrator/Orchestrator.Settings.cs` -- `OnChangeSetting`, `OnAddWebsite` (pętla identyfikatora), `IsOwn` :145, `OnSetWebsiteUrl` :208, usuwanie :274, `SettingsState()` :318, `KindOf` :333.
- `Orchestrator/Orchestrator.Preferences.cs` -- `args.appId` :55, `LostWebsiteChange` :108, `RefreshRegistry` :138-163 (dziś tylko `WebsiteApp`, nowy wpis z `icon: null`).
- `Orchestrator/Orchestrator.Availability.cs:43` -- `native` jest już sprawdzany; `SetAppRegistry` wywołuje sprawdzenie. Bez zmian.
- `Strings/strings.pl.json`, `strings.en.json` -- `settings.kind.program` i `settings.saved` już są.

**App** (`src/MediaStation.App/`)
- `Hosts/AvailabilityPort.cs` -- wzór portu z kolejką i wątkiem tła (`Dispose` czeka 500 ms). Różnica: ten port milczy po błędzie, a nowy nie może.
- `Orchestrator/CommandRouter.cs:53-58,209`, `CompositionRoot.cs:58-69,321-323,385-400,526-558,598-614`, `TeardownSequence.cs:55-112`.
- `Config/AppIcons.cs:23`, `Config/ConfigLoader.cs:59-74,97`, `DataPaths.cs`, `Supervise/AtomicFile.cs` (`WriteAllBytes`), `Hosts/Native/NativeExe.cs`.
- `Shell/ShellMessageGate.cs:68-80` (Intent bez pól: wzór `installUpdate`), `Shell/ShellOutbox.cs:186` (kolejność w `Drain`), `Shell/ShellBridge.cs:210-266`, `Orchestrator/OrchestratorLoop.cs:40-48,531-586`.
- `Shell/ShellOrigin.cs:13`, `Shell/ShellWindow.xaml.cs:25,53-54` (mapowanie poza `#if`, więc działa w Debug i w Release).
- `Hosts/Native/NativeAppHost.cs` -- tylko do odczytu: `ProcessStartInfo` z `ArgumentList`, folder roboczy to folder `exe`, adopcja patrzy tylko na ścieżkę `exe`.
- `Platform/System/NativeMethods.txt` -- brak interfejsów Shell. Wzór COM: `PInvoke.CoCreateInstance<T>` i `Marshal.ReleaseComObject`.

**Shell** (`web/shell/src/`)
- `settingsNav.ts` -- widoki :143, `PageRow` :67, `pageRows` :70, `SettingIntent` :181, `SettingsTarget` :194, `addKindStep` :423, `formStep` :449, strona kafelka :599-625, `applySettingsClick` :631, `settingsArrived` :689, `applySettingResult` :706.
- `SettingsScreen.tsx:107-203`, `SettingRow.tsx` (`icon` to dziś tylko ligatura), `layout.ts` (`listOffset` zawsze liczy podpis grupy), `focus.ts:241-273`.
- `bridge.ts:63,139,239,263,297`, `App.tsx:26-77`, `tileView.ts:6,81`, `Tile.tsx:19-27` (`failedIcon` znika po odmontowaniu).
- CSP: `web/shell/index.html:8` i `web/shell/vite.config.ts:6`.

**Testy i harness**
- `web/page/edge/harness.ts:214,337,629-681` -- podaje tylko pliki origin shella, resztę kończy `Fetch.failRequest` i zapisuje w `run.requests`. `web/page/edge/shell-settings.edge.test.ts` -- pomocniki, skale i zrzuty.
- Testy, które zmienia nowy kształt `icon`: `Tile.test.tsx`, `tileView.test.ts`, `bridge.test.ts`, `Placeholder.test.tsx`, `ShellSnapshotContractTests`, `ShellSnapshotFactoryTests`, `OrchestratorStartupTests`, `ConfigValidationTests`, `TilePreferencesTests`, `PreferencesStoreTests`.
- Nagrania `tests/fixtures/home-before-1.1/` i `home-before-1.5/` zostają bez zmian. Test zamienia starą nazwę pliku na `ImageRef{ icons, … }` przed porównaniem, jak w 2.5.
- Testy, które oczekują formularza strony po jednym OK na podstronie rodzaju: `settingsNav.test.ts:749-803,901`, `shell-settings.edge.test.ts:430-436`, `SettingsScreen.test.tsx:206`.
- `tests/MediaStation.App.Tests` włącza pliki App pojedynczo (`Compile Include`), ma `StaThread.cs` i własny `NativeMethods.txt`. `CompositionRootStartupOrderTests` czyta źródło wyrażeniami regularnymi.

## Tasks & Acceptance

**Execution:** (ścieżka, której nie ma w repo, to nowy plik)

Core, model i kontrakty:
- [x] `src/MediaStation.Core/Contracts/ImageRef.cs` -- dodaj `ImageRef(ImageHost Host, string File)` i `ImageHost { Icons, Images }` -- jeden kształt obrazka w każdym komunikacie.
- [x] `src/MediaStation.Core/Config/AppsConfig.cs` -- daj `NativeApp` równość po wartości, z `Args` przez `SequenceEqual` -- ponowny odczyt pliku nie może dać fałszywego `SetAppRegistry`.
- [x] `src/MediaStation.Core/Config/Preferences.cs` -- zmień `OwnApps` na `IReadOnlyList<AppEntry>`; dodaj zmiany `addProgram` (AppId, Category, Title, Exe, Args, Icon) i `setProgram` (AppId, Title, Exe, Args, Icon) z redagowanym `ToString` -- wpis `native` obok `website`.
- [x] `src/MediaStation.Core/Config/PreferencesReader.cs` -- czytaj wpis `native` według macierzy: identyfikator `^program-[0-9a-f]{8}\z` zgodny z typem, wymagane `program.exe`, opcjonalne `args`, `icon` tylko w kształcie `<64 hex>.png`, `title` niepusty bez limitu 40 -- zły wpis nie psuje reszty.
- [x] `src/MediaStation.Core/Config/SettingsReducer.cs` -- zapisz `addProgram` jako `{ id, type: native, category, title, icon?, program: { exe, args } }`; `setProgram` wymienia całe `program`, `title` i `icon` (bez ikony usuwa pole), a inne pola zostawia -- jeden zapis na zmianę.
- [x] `src/MediaStation.Core/Config/AppRegistry.cs`, `ConfigValidation.cs`, `ShellSnapshotFactory.cs` -- przyjmij `AppEntry` w `Compose`; `IconOf` zwraca `ImageRef?` ze źródła wpisu -- host wybiera Core.
- [x] `src/MediaStation.Core/Contracts/ShellSnapshot.cs`, `ShellSettings.cs` -- `Icon` jako `ImageRef?`; `SettingsTile.ProgramName`; zmiany `addProgram{ programKey }` i `setProgram{ appId, programKey }`; `UnknownProgram` na końcu `SettingErrorCode` -- kontrakt dla Shella bez ścieżki.
- [x] `src/MediaStation.Core/Contracts/ProgramMessages.cs`, `Messages.cs`, `MessageTypes.cs`, `Envelope.cs`, `ContractJson.cs`, `Ports/Ports.cs` -- dodaj Intent `requestPrograms`, komendę `ReadPrograms`, Event `ProgramsRead` z `[JsonIgnore]` na liście, komunikat `programs` i `IProgramListPort` -- pary i rejestr typów jak w `AvailabilityMessages`.
- [x] `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- dodaj teksty z tabeli w Design Notes -- E02-REQ-22.

Core, Orchestrator:
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Programs.cs` -- nowy plik: prośba o listę, łączenie próśb, ostatnia lista w pamięci, sortowanie i `tileAppId` -- lista ma jedno miejsce.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.cs` -- przyjmij `newProgramId`; dodaj `Programs` do wyniku kroku; `AppState` dostaje `Own` i zmienną `Icon` -- kafelek `native` ma dwa źródła.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Settings.cs` -- obsłuż `addProgram` i `setProgram`; `IsOwn` czyta `Own`; `programName` w `SettingsState()` -- własny program zachowuje się jak własny kafelek z 2.4.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Preferences.cs` -- `RefreshRegistry` dla obu typów, tylko dla wpisów, które się zmieniły; `args.appId` także dla `addProgram`; ogólna reguła utraconej zmiany -- brakująca ikona nie wraca po cudzym zapisie.
- [x] `tests/MediaStation.Core.Tests/` -- testy Core i Orchestratora dla wierszy macierzy: odczyt wpisu, kolejność, `tileAppId`, dodanie, zmiana, usunięcie, błędy, `ImageRef`, prywatność `ToString` i schematów -- dowód bez okna.

App:
- [x] `src/MediaStation.App/Hosts/Programs/ProgramRules.cs` -- czysta reguła listy: filtr, powtórzenia, klucz, nazwa pliku ikony -- test na zapisanych danych bez COM.
- [x] `src/MediaStation.App/Hosts/Programs/ProgramImages.cs` -- zapisz PNG przez `AtomicFile` pod nazwą z SHA-256 treści, tylko gdy pliku nie ma; błąd daje `null` -- dwa odczyty nie zmieniają folderu.
- [x] `src/MediaStation.App/Hosts/Programs/AppsFolderReader.cs`, `Platform/System/NativeMethods.txt` -- odczytaj `shell:AppsFolder` i ikony 256 px przez COM; podziel argumenty przez `CommandLineToArgvW` -- źródło listy z AD-31.
- [x] `src/MediaStation.App/Hosts/Programs/ProgramListPort.cs` -- jeden wątek tła STA z kolejką; zawsze odpowiada; `warn programListFailed` albo `info programListRead { count, ms }` -- „Szukam programów…” nie może zostać po błędzie.
- [x] `src/MediaStation.App/Orchestrator/CommandRouter.cs`, `CompositionRoot.cs`, `TeardownSequence.cs` -- podłącz port, generator identyfikatora i zamknięcie portu -- jak `AvailabilityPort`.
- [x] `src/MediaStation.App/DataPaths.cs`, `Config/AppIcons.cs`, `Config/ConfigLoader.cs` -- dodaj ścieżkę `data\images\`; sprawdzaj ikonę w folderze jej źródła; wpis bez `icon` nie daje ostrzeżenia -- `appIconMissing` według hosta.
- [x] `src/MediaStation.App/Shell/ShellMessageGate.cs`, `ShellOutbox.cs`, `ShellBridge.cs`, `Orchestrator/OrchestratorLoop.cs` -- przepuść `requestPrograms` i wyślij `programs` po `settings`, a przed `settingResult`; przed `ready` odrzuć go z wpisem w logu -- znane reguły mostu.
- [x] `src/MediaStation.App/Shell/ShellOrigin.cs`, `Shell/ShellWindow.xaml.cs` -- dodaj `ImagesHost`; utwórz oba foldery i zmapuj oba hosty z `DenyCors` -- AD-26, „Host obrazka”.
- [x] `tests/MediaStation.Core.Tests/`, `tests/MediaStation.App.Tests/` -- testy reguły listy, portu, folderu ikon, `AppIconsTests`, mostu, kolejności startu i zamknięcia oraz startu z argumentami -- także prawdziwy proces bez okna, bez cechy `Desktop`.

Shell:
- [x] `web/shell/index.html`, `web/shell/vite.config.ts`, `web/shell/src/tileView.ts` -- dopuść host `images` w `img-src`; dodaj `imageUrl(ImageRef)` z `Record<ImageHost, string>` i pamięć nieudanych adresów -- jedna funkcja adresu.
- [x] `web/shell/src/bridge.ts` -- sprawdzaj `ImageRef` w `snapshot` i w `programs`; dodaj Intent `requestPrograms`, nowe zmiany i kod `unknownProgram` -- zły obrazek odrzuca komunikat.
- [x] `web/shell/src/Tile.tsx`, `SettingRow.tsx`, style -- obrazek z pamięcią adresu; wiersz z obrazkiem albo ligaturą; ikona z hosta `images` ma na kafelku najwyżej 128 px sceny -- ostrość 2× z pliku 256 px.
- [x] `web/shell/src/settingsNav.ts`, `focus.ts`, `App.tsx` -- dwa wiersze na podstronie rodzaju, widok `programs`, skok po literach, wiersz strony `program`, wyniki zmian i kliki -- UX-32 do UX-35.
- [x] `web/shell/src/SettingsScreen.tsx`, `layout.ts` -- narysuj listę z przewijaniem, podpisami i ostatnim wierszem; tekst czekania; wiersz „Program” z `programName` -- E02-REQ-15 i E02-REQ-12.
- [x] `web/shell/src/*.test.ts(x)`, `web/shell/src/imageHosts.test.ts` -- testy reducera, wierszy, mostu i adresu; test źródła porównuje hosty w `ShellOrigin.cs`, obu CSP i mapie Shella -- wiersze macierzy po stronie Shella.
- [x] `web/page/edge/harness.ts`, `web/page/edge/shell-settings.edge.test.ts`, `web/page/edge/shell-programs.edge.test.ts` -- podaj plik testowy pod adresem `images`, tylko gdy test o to prosi; dodaj testy L3 i zrzuty z sekcji Verification -- domyślnie harness dalej odrzuca obce żądania.

Dokumenty:
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- oznacz zbudowane części AD-16, AD-24, AD-25, AD-26 i AD-31 znacznikiem `[zbudowane, ticket 2.6, <data> (auto)]`; części z 2.7, 2.10 i epic-hosty-moonlight zostaw jako `[do zbudowania]` -- dokument mówi prawdę o kodzie.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- dodaj `### DW-NEW-2.6-1: adopcja programu native nie patrzy na args`, severity medium, owner `backlog`; dodaj ten sam wpis do `deferred` w planie -- opis w Design Notes.

**Acceptance Criteria:**
- **E02-REQ-15-A:** WHEN użytkownik naciśnie OK na „Program Windows”, Shell shall od razu pokazać „Szukam programów…” i wysłać jeden `requestPrograms`.
- **E02-REQ-15-B:** WHEN przyjdzie `programs`, Shell shall pokazać wiersze w kolejności z komunikatu, każdy z ikoną albo z symbolem `web_asset`, a po nich wiersz „Nie widzisz programu? Dodaj go do menu Start w Windows.”.
- **E02-REQ-15-C:** Komunikat `programs` shall mieć w każdej pozycji dokładnie pola `programKey`, `name`, `icon` i `tileAppId`, z jawnym `null`.
- **E02-REQ-15-D (UX-32):** WHEN użytkownik naciśnie OK w liście „Dodaj kafelek” na programie z widocznym kafelkiem, Shell shall otworzyć stronę tego kafelka i nie wysłać `addProgram`. Wiersz ma podpis „Jest już na ekranie głównym”.
- **E02-REQ-15-E (UX-32):** WHEN użytkownik naciśnie tam OK na programie z ukrytym kafelkiem, Shell shall otworzyć jego stronę z fokusem na „Pokazuj na ekranie głównym” i zostawić kafelek ukryty. Wiersz ma podpis „Ma już ukryty kafelek”.
- **E02-REQ-15-F (UX-34):** WHEN użytkownik naciśnie Wstecz na stronie kafelka otwartej z listy „Dodaj kafelek”, Shell shall pokazać sekcję Kafelki z fokusem na wierszu tego kafelka.
- **E02-REQ-16-A:** WHEN zapis `addProgram` się uda, Shell shall otworzyć stronę nowego kafelka z linią „Zapisano”, a Wstecz shall wrócić na jego wiersz w sekcji Kafelki.
- **E02-REQ-16-B:** WHEN użytkownik otworzy nowy kafelek bez restartu MediaStation, host shall dostać start programu z tym `exe` i tymi `args`, które były na liście.
- **E02-REQ-16-C:** WHEN MediaStation startuje z wpisem `native` w `ownApps`, snapshot shall mieć ten kafelek z jego ikoną z hosta `images`.
- **E02-REQ-16-D:** Kafelek własnego programu shall pokazywać ikonę programu, a przy `icon: null` jego nazwę.
- **E02-REQ-16-E:** Zbudowany Shell z jego CSP shall narysować obrazek z hosta `images` na kafelku i na liście.
- **E02-REQ-16-F:** `ShellOrigin`, oba CSP i mapa hostów w Shell shall mieć te same dwa hosty obrazków, a CSP shall dopuszczać je tylko w `img-src`.
- **E02-REQ-16-G:** WHEN okno shella powstaje, w Debug i w Release, App shall utworzyć foldery `config\icons\` i `data\images\`, gdy ich nie ma, i zmapować na nie oba hosty z `DenyCors`.
- **E02-REQ-12-A:** Strona kafelka własnego programu shall mieć wiersz „Program” z `programName`. Kafelki z `apps.json`, strony WWW i kafelki wbudowane go nie mają.
- **E02-REQ-12-B (UX-33):** WHILE lista jest otwarta z wiersza „Program”, wiersz programu innego kafelka shall być nieaktywny, z podpisem z UX-32 jako powodem, a OK na nim shall niczego nie wysłać.
- **E02-REQ-12-C (UX-33):** WHEN użytkownik naciśnie OK na „Program tego kafelka”, Shell shall wrócić na wiersz „Program” bez Intentu i bez „Zapisano”.
- **E02-REQ-12-D (UX-35):** WHEN lista otworzy się z wiersza „Program”, Shell shall postawić fokus na „Program tego kafelka”, a gdy go nie ma, na pierwszym wierszu.
- **E02-REQ-12-E:** WHEN zapis `setProgram` się uda, Shell shall wrócić na wiersz „Program” z nową nazwą i linią „Zapisano”, a następny start kafelka shall uruchomić nowy program. Okno starego programu, które już działa, zostaje do swojego końca.
- **E02-REQ-22-A:** Obie listy, tekst czekania i strona kafelka shall być po polsku i po angielsku, bez uciętego tekstu, przy skali 1, 1,5 i 3.
- **E02-REQ-22-B:** Obrazek ikony shall mieć co najmniej 2 piksele źródła na 1 px sceny, na liście i na kafelku.
- **INV-1-A:** WHEN zapis `addProgram` albo `setProgram` się uda, snapshot i rejestr hostów shall mieć zmianę bez restartu MediaStation, a otwarte aplikacje shall działać dalej.
- **INV-2-A:** Lista programów shall być widokiem wspólnego reducera i `SettingsScreen`, bez osobnej kopii dla „Dodaj kafelek” i dla wiersza „Program”.
- **INV-5-A:** WHEN MediaStation startuje z nagranym plikiem wyborów i `apps.json` sprzed 1.1 i sprzed 1.5, ekran główny shall mieć te same kafelki, nazwy, kolejność i adresy ikon co nagranie.
- **INV-8-A:** Foldery `web/page/drivers/`, `web/page/runtime/`, `Hosts/Browser` i `Hosts/Moonlight` shall nie mieć zmian względem bazy.
- **OKR-1-A:** Użytkownik shall dodać i otworzyć program samymi klawiszami pilota, bez pliku i bez restartu; dowodem jest ścieżka L3 od sekcji Kafelki do strony nowego kafelka i test Orchestratora ze startem.

## Implementation Notes

Dev, 2026-12-26, ALDER (płyta `B760 Pro RS/D4`, Windows 11 Home).

**Decyzje w budowie (2026-12-26, auto, Dev 2.6):**
- `addProgram{ programKey }` nie ma pola `category`: Core daje zakładkę Video. AD-26 miał to pole; dokument mówi teraz, jak jest.
- Ikonę pozycji czytnik bierze z tego samego `IShellItem`, który dał nazwę. `SHCreateItemFromParsingName` na nazwie `SIGDN_DESKTOPABSOLUTEPARSING` dawał dla części pozycji `FileNotFound`.
- Testy L3 ustawień i listy programów dzielą pomocniki: przeniosłem je z `shell-settings.edge.test.ts` do nowego `web/page/edge/shell-steps.ts`.
- Nowy plik `web/shell/src/useImage.ts` trzyma pamięć nieudanych adresów dla kafelka i wiersza.

**Pomiar czytnika na ALDER** (tymczasowa diagnostyka w teście, potem usunięta; tylko odczyt): 348 pozycji, 208 programów po regule listy, 53 z argumentami, ikona dla 208, te same nazwy w dwóch odczytach dla 208, największy PNG 144 KB, czas 3,3 s.

**Niespodzianki:**
- CsWin32 generuje dla funkcji Shell sygnatury ze wskaźnikami (`PCWSTR`, `Guid*`, `out void*`).
- Nagranie `home-before-1.5/snapshot.json` ma ikony jako tekst. Test zamienia je na `ImageRef{ icons }`; pliki nagrań są bez zmian.

**Poza planowaną listą plików:** `web/page/edge/shell-steps.ts`, `web/shell/src/useImage.ts`.

**Po przeglądzie (2026-12-26, auto, Dev 2.6):** poprawki to osłona na jedną pozycję w `AppsFolderReader`, porównanie `exe` bez spacji i cudzysłowów w `Orchestrator.Programs`, komentarz w `AppsConfig` i testy. Poprawiony test kolejności pokazał, że wpisana w nim kolejność `en` była zła: w `en-US` „Ćma” stoi przed „Czat”. Kod się nie zmienił, zmieniły się dane testu.

## Plan Change Log

## Review Triage Log

### 2026-12-26 — Review pass
- verdicts: 41 findings — high 0, medium 8, low 28, false 2, maybe-false 3
- findings:
  - `[low]` `[patch]` BH1: `appLaunch` i błąd startu logują ścieżkę i argumenty — `appLaunch` zostaje jak dziś, bo tak każe kontrakt intencji (Boundaries); błąd startu to istniejąca droga hosta. Wadą jest komentarz przy `NativeApp.ToString`, który obiecuje więcej; komentarz poprawiony.
  - `[medium]` `[defer]` BH2: program z listy (Edge, MediaStation) może przejąć proces innego kafelka — potwierdzone: `NativeAppHost.MatchingRoots` porównuje tylko ścieżkę `exe`. Intencja wyklucza zmianę adopcji; dopisane do `DW-NEW-2.6-1`.
  - `[low]` `[reject]` BH3: mysz nie przewinie listy programów — listy Shella przesuwają się fokusem, sterowaniem jest pilot i klawiatura (EXPERIENCE); obsługa kółka to nowy mechanizm.
  - `[maybe-false]` `[defer]` BH4: lista może zostać na „Szukam programów…” — kod nie ma limitu czasu (decyzja w Design Notes); nie wiadomo, czy odczyt powłoki Windows może się zawiesić. Rozstrzygnie to zawieszenie zaobserwowane na prawdziwej maszynie. `DW-NEW-2.6-2`.
  - `[medium]` `[patch]` BH5: jedna dziwna pozycja menu Start kasuje całą listę — potwierdzone: rzutowanie na `IShellItem2` i odczyt nazwy nie mają osłony na każdy wyjątek. Błąd pozycji pomija teraz tylko tę pozycję.
  - `[low]` `[reject]` BH6: obiekty COM nie są zwalniane jawnie — zwalnia je GC; brak skutku widocznego dla użytkownika.
  - `[low]` `[reject]` BH7: ponowny wybór tego samego programu nie odświeża ikony — intencja każe `settingResult{ ok }` bez zapisu; brakujący plik po restarcie wraca.
  - `[low]` `[reject]` BH8: nieudany adres obrazka jest zablokowany na całą sesję — tego wymaga wiersz macierzy „Plik znika później” (brak drugiego żądania, nowy adres ładowany).
  - `[low]` `[reject]` BH9: długa nazwa programu a limit 40 pola nazwy — pole pozwala kasować tekst ponad limit (`withinLimit`), a niezmieniony tekst jest przyjęty; kafelek tnie nazwę wielokropkiem.
  - `[low]` `[reject]` BH10: kafelki Moonlight nie są rozpoznane na liście — `moonlightProgramKey` i wpisy Moonlight są poza intencją (epic-hosty-moonlight); adopcję obejmuje `DW-NEW-2.6-1`.
  - `[low]` `[reject]` BH11: folder „Rozpocznij w” ze skrótu ginie — intencja wyklucza zmianę startu procesu (przyjęta granica w Design Notes); rzadkie.
  - `[low]` `[reject]` BH12: filtr odinstalatorów za wąski i za szeroki — reguła zgodna z Design Notes; poszerzenie to nowe reguły. Licznik pominiętych przeczy „bez wpisu w logu”.
  - `[false]` `[reject]` BH13: test menu Start zależy od maszyny — każda instalacja Windows ma skróty do `.exe` (np. Windows PowerShell); test tylko czyta.
  - `[medium]` `[defer]` EC1: Edge, Moonlight albo `explorer.exe` adoptowane i zamykane — ta sama przyczyna co BH2 (adopcja po ścieżce); `DW-NEW-2.6-1`.
  - `[maybe-false]` `[defer]` EC2: brak `ProgramsRead` po zawieszeniu odczytu — ta sama przyczyna co BH4; `DW-NEW-2.6-2`.
  - `[medium]` `[patch]` EC3: wyjątek jednej pozycji opróżnia listę — ta sama przyczyna co BH5; osłona na pozycję.
  - `[low]` `[patch]` EC4: `exe` w cudzysłowie albo ze spacjami w `apps.json` nie pasuje do pozycji listy — potwierdzone: `NativeExe.Find` przyjmuje taki tekst, a `IsProgramOf` nie. Porównanie obcina spacje i parę cudzysłowów.
  - `[medium]` `[patch]` VG1: brak testu, że pętla przekazuje `programs` do Shella — dodany test w `OrchestratorLoopTests`.
  - `[medium]` `[patch]` VG2: brak testu `args`, `exe` i klucza z pozycji menu Start do `ProgramEntry` — dodana asercja w teście portu.
  - `[low]` `[patch]` VG3: rozmiar 256 px ikony z Windows bez asercji — dodana w teście prawdziwego menu Start.
  - `[low]` `[patch]` VG4: `setProgram` na własnej stronie WWW bez testu — dodany własny wpis `site-…` do testu złego celu.
  - `[low]` `[patch]` VG5: drugi `setProgram` w czasie zapisu bez testu — dodany test.
  - `[low]` `[patch]` VG6: wpis usunięty ręcznie w czasie zapisu programu bez testu — dodany test.
  - `[low]` `[patch]` VG7: zmiana zakładki własnego programu bez testu — dodany test.
  - `[low]` `[patch]` VG8: wiersz „Program” przy zmienionej nazwie kafelka bez testu — dodany test.
  - `[low]` `[patch]` VG9: skok po literach w `pl` i grupy bez wielkości liter bez testu — dodane asercje z przykładem z intencji.
  - `[low]` `[patch]` VG10: `Uninstall`, `/uninstall` i `-uninstall` bez testu — dodane wiersze.
  - `[low]` `[patch]` VG11: nazwa folderu `data\images\` i jej podłączenie bez testu — dodane asercje.
  - `[low]` `[patch]` VG12: kliknięcie wiersza listy bez testu w DOM — dodany krok w teście L3.
  - `[medium]` `[defer]` IA1: to samo `exe` z innymi `args` może dzielić okno — `DW-NEW-2.6-1`.
  - `[maybe-false]` `[defer]` IA2: zawieszony odczyt — `DW-NEW-2.6-2`.
  - `[low]` `[reject]` IA3: pamięć nieudanych adresów na poziomie strony — jak BH8, zgodnie z macierzą.
  - `[low]` `[reject]` IA4: dowód „dodaj i uruchom” w częściach — części łączą się (rejestr z Orchestratora, odczyt pliku, start hosta); całość sprawdza akceptacja epiki na UM760, bo live checki są wyłączone.
  - `[medium]` `[patch]` IA5: przekazanie listy przez pętlę sprawdzone tylko tekstem źródła — jak VG1.
  - `[low]` `[reject]` IA6: mapowanie hosta `images` w WebView2 sprawdzone tylko tekstem źródła — prawdziwy WebView2 wymaga startu aplikacji (live checks off); ta sama konwencja co dla `icons`.
  - `[low]` `[patch]` IA7: brak ucięć sprawdzony tylko na jednym ekranie — dodane sprawdzenia w teście L3.
  - `[low]` `[patch]` IA8: rozmiar ikony sprawdzony na sztucznych PNG — jak VG3.
  - `[low]` `[patch]` IA9: test kolejności sortuje oczekiwaną tablicę ponownie — asercja na tablicach wprost.
  - `[low]` `[reject]` IA10: dwa odczyty listy sprawdzone na stałych danych — pomiar na ALDER dał te same nazwy plików w dwóch odczytach (Implementation Notes).
  - `[low]` `[patch]` IA11: zły cel dla strony WWW sprawdzony tylko na wpisie z `apps.json` — jak VG4.
  - `[false]` `[reject]` IA12: testy zależą od maszyny i startują PowerShell bez cechy `Desktop` — kopia startuje z `CreateNoWindow`, a odczyt menu Start nie otwiera okna.

## Design Notes

Wszystkie decyzje: 2026-12-26 (auto), Plan 2.6.

**Model wpisu.** Własny program to zwykły `NativeApp`. Host, router i sprawdzanie dostępności nie potrzebują więc nowego typu. Informacja „własny” nie jest polem pliku. `AppState.Own` powstaje przy tworzeniu stanu: wpis pochodzi z `Preferences.OwnApps` albo doszedł przez `RefreshRegistry`. `NativeApp.Icon` ma dla własnego programu samą nazwę pliku albo pusty tekst.

```json
{ "id": "program-1a2b3c4d", "type": "native", "category": "video", "title": "Plex",
  "icon": "<64 hex>.png",
  "program": { "exe": "C:\\Program Files\\Plex\\Plex.exe", "args": ["--tv", "two words"] } }
```

`args` to lista tekstów, jak w `apps.json`. `title` nie ma limitu 40 elementów, bo nazwę daje Windows. Z limitem kafelek z dłuższą nazwą zniknąłby po restarcie. Nazwa wpisana przez użytkownika idzie dalej przez `tiles.<appId>.title` i ma stary limit.

**`setProgram` zmienia też `title`.** `programName` to `title` wpisu. Nazwa kafelka zmieniona przez użytkownika leży osobno i zostaje. Core nie odrzuca programu, który ma już kafelek: to reguła ekranu (UX-33), a AD-26 nie ma na to kodu błędu.

**Droga listy.** `requestPrograms` → `ReadPrograms{ cmdId }` → `ProgramsRead{ cmdId }` → `programs`. Core trzyma ostatnią listę z `exe` i `args`; po nieudanym odczycie jest ona pusta. Na ekranie błędu configu Core pomija prośbę. Zawieszony odczyt COM zostawia „Szukam programów…”, a Wstecz dalej działa. To przyjęta granica: limit czasu dałby pustą listę na wolnym dysku.

**Reguła listy.** Zostaje pozycja z niepustą nazwą i pełną ścieżką do istniejącego `.exe`. Odpada odinstalator: plik `unins*` albo `msiexec.exe`, argument `/x`, `/uninstall`, `-uninstall` albo `--uninstall`, nazwa zaczynająca się od `Uninstall`, `Odinstaluj` albo `Deinstall`. Pomoc i adresy odpadają, bo nie są plikami `.exe`. Pomiar na ALDER (2026-12-26, tylko odczyt): 348 pozycji, 216 z `.exe`, 58 z nich z argumentami. Windows podaje argumenty jednym tekstem, więc App dzieli go raz przez `CommandLineToArgvW`. Dalej idzie lista.

**Klucz** to SHA-256 z `exe` (wielkie litery, kultura niezmienna) i `args`, z separatorem, który nie może wystąpić w argumencie.

**`tileAppId`** porównuje `exe` bez różnicy wielkości liter, po ujednoliceniu ukośników, a `args` dokładnie. Goła nazwa pliku w `apps.json` nie pasuje do żadnej pozycji.

**Ikony.** `IShellItemImageFactory.GetImage(256×256, SIIGBF_ICONONLY)` dało na ALDER ikonę dla 216 z 216 pozycji. Zapis PNG dał w kolejnych odczytach te same bajty, więc nazwa z treści jest stała. Pierwszy odczyt ikon trwał 10,2 s, następny 2,4 s, a sama lista bez ikon 0,4 s. Lista czeka na ikony, bo tak każe AD-26. Stąd tekst czekania i Wstecz od razu.

**Brakująca ikona** zostaje `null` do `setProgram` albo do następnego startu. `RefreshRegistry` zmienia ikonę tylko we wpisie, który się zmienił.

**Shell.** Podstrona rodzaju ma wiersze w kolejności UX: „Program Windows”, „Strona WWW”. Fokus startuje na pierwszym, a Wstecz z listy i z formularza wraca na swój wiersz. Widok `programs` ma stan: kafelek, z którego go otwarto (albo `null`), lista (albo `null`), klucz wiersza z fokusem (`null` to ostatni wiersz) i numer czekającej zmiany.
- Komunikat `programs` działa tylko przy otwartym widoku. Fokus trzyma się klucza.
- W czasie zapisu OK jest zablokowany. Wynik z innym numerem niczego nie zmienia.
- Gdy kafelek, z którego otwarto listę, zniknie, `settingsArrived` zamyka widok i wraca do sekcji Kafelki.
- `tileAppId`, którego nie ma w `settings`, to kafelek usunięty po odczycie listy: wiersz nie ma podpisu, a OK działa jak na programie bez kafelka (zmiana 2026-12-26 (auto), Review 2.6; wcześniej OK nic nie robiło).
- Litery grupuje `Intl.Collator(język, { sensitivity: 'base' })` po pierwszym znaku.
- Wiersz „Program” stoi na stronie kafelka tam, gdzie „Adres strony” u stron WWW.
- Lista ma nawet kilkaset wierszy: wiersze są `memo`, a obrazki mają `loading="lazy"` i `decoding="async"`. Przewijanie używa `--list-offset`, z funkcją dla listy bez podpisów grup.

**Pamięć nieudanych adresów** stoi na poziomie modułu, z adresem jako kluczem. Dziś stan jest w komponencie i ginie po odmontowaniu.

**Ostrość.** Kafelek pozwala dziś na obrazek wysoki na ok. 184 px sceny, a plik ma 256 px. Dlatego obrazek z hosta `images` ma limit 128 px sceny. Ikony z hosta `icons` rysują się jak dziś.

**Teksty.** Tytuł listy to istniejący `settings.kind.program`.

| pl | en |
|---|---|
| Szukam programów… | Looking for apps… |
| Nie widzisz programu? Dodaj go do menu Start w Windows. | Do not see your app? Add it to the Start menu in Windows. |
| Jest już na ekranie głównym | Already on the home screen |
| Ma już ukryty kafelek | Already has a hidden tile |
| Program tego kafelka | The app of this tile |
| Program | App |

**Test startu z argumentami (ryzyko high)** ma dwie części:
- Droga danych: zapisana pozycja listy → `addProgram` → plik → odczyt → `ProcessStartInfo` hosta. `FileName` i `ArgumentList` są równe wartościom z listy.
- Prawdziwy proces bez okna: kopia `powershell.exe` pod nazwą ze spacją, w folderze tymczasowym ze spacją, uruchamia skrypt, który zapisuje swoje argumenty do pliku. Sprawdzone na ALDER 2026-12-26: kod wyjścia 0, a `one`, `two words`, `--path=C:\a b\` i `say "hi"` wróciły bez zmian.

**Przyjęte granice.**
- Folder „Rozpocznij w” ze skrótu nie jest zachowany. Folderem roboczym jest folder `exe`.
- Program, który oddaje pracę innemu procesowi i się kończy, zachowuje się jak dziś wpis z `apps.json`.
- Ten sam program wpisany ręcznie w `apps.json` daje dwa kafelki (Notes biletu, 2026-12-25).
- DW-248 zostaje `open`, bo ta budowa nie ma dowodu z Plexa.

**`DW-NEW-2.6-1`.** NativeAppHost adoptuje działający proces po samej ścieżce `exe`. Gdy dwa kafelki mają to samo `exe` i różne `args` (aplikacje z przeglądarki), drugi może przejąć okno pierwszego i nie wystartować ze swoimi `args`. Zmiana adopcji dotyka każdego wpisu `native`, więc jest poza biletem. Właściciel: `backlog`.

## Verification

Maszyna planu: ALDER (płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Dev zapisuje maszynę jeszcze raz. Etap planu nie uruchomił builda ani testów repo.

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: 0 błędów i żadnego nowego ostrzeżenia w zmienionych plikach.
- `dotnet test --filter "Category!=Desktop"` -- expected: wszystkie testy przechodzą; pełne wyjście w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\2.6-dev-test-<k>.log`.
- `npm ci`, `npm run contracts`, `npm run build:shell`, `npm run typecheck`, `npm test`, `npm run test:edge` w `web/`, w tej kolejności -- expected: kod wyjścia 0 i nowe zrzuty w `artifacts/`.
- `pwsh -NoProfile -File tools/check-shell-long-title.ps1 -SelfTest` -- expected: kod wyjścia 0.
- `git diff --stat 12cf3520f3628cae5e5da1bd37ac0b9f588faf1a -- web/page/drivers web/page/runtime src/MediaStation.App/Hosts/Browser src/MediaStation.App/Hosts/Moonlight tests/fixtures/home-before-1.1 tests/fixtures/home-before-1.5` -- expected: brak zmian.
- `tools/run-gates.ps1 -Ref 2.6` w tle, z limitem co najmniej 60 min -- expected: `GATE PASS`.

**Manual checks (if no CLI):**
- Obejrzyj zrzuty `artifacts/l3-settings/<pl|en>-<programs-loading|programs|programs-end|program-choice|program-tile>-<1|1.5|3>.png`: tekst jest cały, jest jeden biały fokus, ikony są ostre, a nieaktywny wiersz ma powód.
- Obejrzyj zrzuty `artifacts/l3-tiles/program-<icon|no-icon>-<1|1.5|3>.png`: ikona jest ostra i mieści się w kafelku; bez pliku widać nazwę.

Live (not-applicable: live checks off):
- Prawdziwa lista z ikonami na UM760, w oknie MediaStation: `not-applicable`, powód `live checks off`; sprawdza to akceptacja epiki.
- Wybór programu, start z kafelka, Home i powrót do działającego okna: `not-applicable`, powód `live checks off`; dowodem w bilecie są testy Orchestratora, hosta i prawdziwego procesu bez okna.
- Pisanie i kasowanie klawiaturą w polu Plexa (DW-248), gdy użytkownik używa Plexa: `not-applicable`, powód `live checks off`; best-effort w akceptacji epiki.

### Wyniki (Dev 2.6, 2026-12-26, ALDER)

Maszyna: ALDER (`$env:COMPUTERNAME` = ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Logi stoją w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`.

| Komenda | Exit | Commit | Wynik, log, czas |
|---|---|---|---|
| `git merge-base --is-ancestor 12cf3520f3628cae5e5da1bd37ac0b9f588faf1a HEAD` | 0 | `54a08743` | baza jest przodkiem |
| `dotnet build MediaStation.slnx` | 0 | `d75f8f0d` | 0 błędów; 19 ostrzeżeń, żadne nowe w zmienionych plikach; `2.6-dev-build-6.log`; 12 s |
| `dotnet test --filter "Category!=Desktop"` | 0 | `d75f8f0d` | 7379/7379; `2.6-dev-test-9.log`; 135 s |
| `npm ci` (w `web/`) | 0 | `61065056` | 3 s |
| `npm run contracts` | 0 | `61065056` | 4 s |
| `npm run build:shell` | 0 | `61065056` | 4 s |
| `npm run typecheck` | 0 | `61065056` | 3 s |
| `npm test` | 0 | `61065056` | 2735/2735; `2.6-dev-test-7.log`; 17 s |
| `npm run test:edge` | 0 | `61065056` | 167/167; `2.6-dev-test-8.log`; 328 s; zrzuty w `artifacts/l3-settings/` i `artifacts/l3-tiles/` |
| `pwsh -NoProfile -File tools/check-shell-long-title.ps1 -SelfTest` | 0 | `61065056` | `SELFTEST PASS: 18 cases`; 1 s |
| `git diff --stat 12cf3520… -- web/page/drivers web/page/runtime src/MediaStation.App/Hosts/Browser src/MediaStation.App/Hosts/Moonlight tests/fixtures/home-before-1.1 tests/fixtures/home-before-1.5` | 0 | `d75f8f0d` | brak zmian |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.6` | 0 | `d75f8f0d` | `GATE PASS`; `DOTNET passed=7379 failed=0 skipped=0 desktopExcluded=110`; `2.6-dev-gate.log`; 2225 s |

Commit `d75f8f0d` zmienia względem `61065056` tylko jeden test C#, więc wyniki `web/` z `61065056` obowiązują; bramka uruchomiła je jeszcze raz na `d75f8f0d` i przeszła.

Czerwone przebiegi po drodze, wszystkie z kodu i testów tego biletu, poprawione przed następnym przebiegiem:
- `2.6-dev-test-1.log` (`3b22bce7`, exit 2): `TextFieldPrivacyTests.No_record_of_a_website_tile_shows_its_address_or_name_as_text`, `CompositionRootStartupOrderTests.The_updater_is_built_only_from_the_approved_endpoint_and_wired_to_the_loop_the_router_and_the_exit`, `CompositionRootStartupOrderTests.The_real_osk_port_replaces_the_log_adapter_and_comes_after_the_loop_and_the_window_manager`.
- `2.6-dev-build-2.log` (`c029ef46`, exit 1): `typecheck` nowego testu `useImage.test.tsx`.
- `2.6-dev-test-2.log` (`7142c6fc`, exit 2): `TextFieldPrivacyTests.No_record_of_a_website_tile_shows_its_address_or_name_as_text`.
- `2.6-dev-test-6.log` (`61065056`, exit 2): `OrchestratorProgramsTests.The_list_has_the_order_of_the_language_of_the_texts` (`en`).

Wcześniejsze zielone pełne przebiegi: `2.6-dev-test-3.log` (`fbfac50e`, 7370/7370), `2.6-dev-test-4.log` (`fbfac50e`, `npm test` 2735/2735), `2.6-dev-test-5.log` (`fbfac50e`, `test:edge` 166/166).

Audyt macierzy I/O: każdy wiersz ma test, który się uruchomił i przeszedł w przebiegach wyżej.

## Auto Run Result

Status: built

Etap dev, 2026-12-26, ALDER (płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`, Windows 11 Home).

**Zmiana.** Podstrona „Dodaj kafelek” ma wiersz „Program Windows” z listą programów z menu Start, z ikonami. Wybór zapisuje w `ownApps` wpis `native`, który od razu jest kafelkiem i startuje z zapisanymi argumentami. Strona kafelka programu ma wiersz „Program”, który zmienia program. Każdy obrazek w komunikacie ma host (`ImageRef`).

**Pliki.**
- `src/MediaStation.Core/Contracts/ImageRef.cs`, `ProgramMessages.cs` — nowe rekordy: obrazek z hostem, prośba o listę, odczyt i komunikat `programs`.
- `src/MediaStation.Core/Contracts/ContractJson.cs`, `Envelope.cs`, `MessageTypes.cs`, `ShellSettings.cs`, `ShellSnapshot.cs` — nowe typy w moście i schematach, `programName`, `ImageRef` w snapshocie.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Programs.cs` (nowy), `Orchestrator.cs`, `Orchestrator.Settings.cs`, `Orchestrator.Preferences.cs` — lista, `addProgram`, `setProgram`, własny kafelek i jego obrazek.
- `src/MediaStation.Core/Config/` (`AppRegistry`, `AppsConfig`, `ConfigValidation`, `Preferences`, `PreferencesReader`, `SettingsReducer`) — wpis `native` w `ownApps` i jego zapis.
- `src/MediaStation.Core/Ports/Ports.cs`, `Strings/strings.pl.json`, `strings.en.json` — port listy i nowe teksty.
- `src/MediaStation.App/Hosts/Programs/` (`AppsFolderReader`, `ProgramRules`, `ProgramImages`, `ProgramListPort`), `Platform/System/NativeMethods.txt` — odczyt menu Start, reguła listy, zapis ikon, port.
- `src/MediaStation.App/CompositionRoot.cs`, `TeardownSequence.cs`, `DataPaths.cs`, `Config/AppIcons.cs`, `ConfigLoader.cs`, `Orchestrator/CommandRouter.cs`, `OrchestratorLoop.cs` — podłączenie portu i folderu `data\images\`.
- `src/MediaStation.App/Shell/` (`ShellBridge`, `ShellOutbox`, `ShellMessageGate`, `ShellOrigin`, `ShellWindow.xaml.cs`) — komunikaty i host obrazków.
- `web/shell/src/` (`settingsNav`, `SettingsScreen`, `SettingRow`, `Tile`, `useImage`, `tileView`, `bridge`, `App`, `focus`, `layout`, `tokens.css`), `index.html`, `vite.config.ts` — lista programów, ikony i CSP.
- `web/page/edge/` (`shell-programs.edge.test.ts`, `shell-steps.ts`, `shell-settings.edge.test.ts`, `harness.ts`) i `tests/` — testy.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, `deferred-work.md` — zbudowane części AD-16, AD-24, AD-25, AD-26, AD-31; `DW-NEW-2.6-1` i `DW-NEW-2.6-2`.

**Przegląd (4 soczewki, 41 ustaleń).** Poprawki: 17 wpisów, w tym medium 3 (błąd jednej pozycji menu Start kasował listę; brak testu przekazania listy przez pętlę; brak testu `args`, `exe` i klucza z pozycji) i low 14; high 0. Odłożone: `DW-NEW-2.6-1` (medium: adopcja po samej ścieżce `exe`, także cudzego procesu) i `DW-NEW-2.6-2` (medium, niezweryfikowane: odczyt listy bez limitu czasu). Odrzucone, z powodami jak w Review Triage Log:
- BH3 mysz i przewijanie — sterowaniem jest pilot i klawiatura.
- BH6 obiekty COM — zwalnia je GC.
- BH7 ikona po ponownym wyborze — intencja każe `ok` bez zapisu.
- BH8, IA3 pamięć nieudanych adresów — wymaga jej macierz.
- BH9 długa nazwa — pole pozwala ją skrócić.
- BH10 kafelki Moonlight — poza intencją.
- BH11 folder „Rozpocznij w” — zmiana startu procesu jest wykluczona.
- BH12 filtr odinstalatorów — zgodny z Design Notes.
- BH13, IA12 zależność testów od maszyny — nieprawda: każdy Windows ma takie skróty, a proces startuje bez okna.
- IA4 dowód w częściach — całość sprawdza akceptacja epiki.
- IA6 host `images` w WebView2 — wymaga startu aplikacji (live checks off).
- IA10 dwa odczyty listy — zmierzone na ALDER.

**Dalszy przegląd: zalecany (`true`)**, bo przegląd poprawił trzy wpisy medium. Niesprawdzone ryzyko: osłona na jedną pozycję w `AppsFolderReader` nie ma testu, bo nie da się wymusić błędu Windows bez nowego szwu; żaden test nie prowadzi przez prawdziwy WebView2 od listy z menu Start do startu programu.

**Weryfikacja.** Wyniki komend stoją w `## Verification`; ostatnia bramka: `GATE PASS` na `d75f8f0d`. Obejrzałem zrzuty listy, wyboru programu, strony kafelka i kafelka z ikoną: tekst cały, jeden fokus, ikona 128 px, plik bez obrazka daje symbol.

**Ryzyka pozostałe.** Prawdziwa lista, start z kafelka i Home sprawdza dopiero akceptacja epiki na UM760 (live checks off). DW-248 zostaje `open`.

## Independent review

Review 2.6 (`bmad-review`), 2026-12-26 (auto), ALDER (płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Zakres: branch względem `12cf3520`, HEAD `4ab716d7`. Soczewki: adversarial (12 ustaleń), edge-case-hunter (11), verification-gap (8). Soczewki structure i prose dotyczą tylko dokumentów. Razem 31 ustaleń: 19 patch, 6 defer, 6 reject. Kilka ustaleń ma tę samą przyczynę.

**Patch** (commit `66c91b52`, zdanie w architekturze w `9d1443b6`):
- `[medium]` A5, E4, E10: kafelek usunięty, gdy lista „Dodaj kafelek” jest otwarta, zostawiał wiersz „Jest już na ekranie głównym”, a OK nic nie robiło. Wiersz działa teraz jak program bez kafelka: nie ma podpisu, a OK wysyła `addProgram`. To zmienia jedną regułę z Design Notes.
- `[medium]` E1, E11: `OutOfMemoryException` przy jednej ikonie albo przy odczycie kończył proces bez `ProgramsRead`. .NET daje ten wyjątek także dla `E_OUTOFMEMORY` powłoki. Port odpowiada teraz zawsze; test `No_memory_for_a_picture_or_for_the_read_still_gives_an_answer`.
- `[medium]` A8, E7, V1 (`also_consider` 1): osłona na jedną pozycję menu Start nie miała testu. Pętla to teraz `AppsFolderReader.Programs`, a test podaje jej zepsutą pozycję między dwiema dobrymi. Mutacja (`catch (COMException)`) daje czerwony test. Licznika pominiętych pozycji nie ma, bo intencja zostawia w logu tylko liczbę i czas.
- `[medium]` A9, V5 (`also_consider` 2): nowy `ProgramRunTests` prowadzi JSON Shella przez prawdziwe `ShellBridge`, `OrchestratorLoop`, `CommandRouter`, `ProgramListPort`, `PreferencesStore` i `NativeAppHost`: `requestPrograms`, `programs`, `addProgram`, start, `setProgram` i drugi start. Fałszywe są tylko odczyt menu Start, proces i okno. Prawdziwy WebView2 zostaje dla akceptacji epiki.
- `[low]` A6, E5: ikona, która raz się nie załadowała, nie wracała, choć App zapisał plik jeszcze raz pod tą samą nazwą. Nowa lista programów czyści pamięć nieudanych adresów; po samym snapshocie drugiego żądania dalej nie ma.
- `[low]` A12: zdanie „Dziś `icon` w snapshocie to sama nazwa pliku” w AD-26 było nieprawdą po tym bilecie; ma teraz czas przeszły.
- `[low]` V2: test prawdziwego menu Start sprawdza też program bez argumentów.
- `[low]` V3: testy `addProgram` i `setProgram` sprawdzają, że zapis jest jedyną komendą kroku.
- `[low]` V4: test hosta, że po nowym rejestrze ten sam `appId` startuje nowy program.
- `[low]` V6: test zmiany z programu z ikoną na program bez ikony.
- `[low]` V7: test L3 klika myszą wiersz „Program”.
- `[low]` V8: dane testów miały własny program bez `programName`, a Core takiego nie wysyła; dane poprawione.

**Defer:**
- `[high]` A1, E8: adopcja po samej ścieżce `exe`: `DW-NEW-2.6-1`, severity podniesione z medium na high. Menu Start na ALDER ma 13 pozycji z `cmd.exe`, 1 z `explorer.exe` i 1 z `msedge.exe`. Zamknięcie takiego kafelka może zakończyć drzewo cudzego procesu, także sesji Netflixa albo pulpitu. Intencja wyklucza zmianę adopcji.
- `[medium, unverified]` A4, E2: odczyt listy bez limitu czasu: istniejący `DW-NEW-2.6-2`.
- `[medium]` A2, A3: argumenty dzielone i składane od nowa oraz utracony folder „Rozpocznij w”: nowy `DW-NEW-2.6-3`.

**Reject:**
- A7: wybór tego samego programu nie odświeża ikony. Macierz w kontrakcie intencji każe `settingResult{ ok }` bez zapisu.
- A10: każde otwarcie listy czyta wszystkie ikony od nowa. AD-26 każe czekać na ikony, a pomiar dev na ALDER to 3,3 s. Pamięć ikon to nowy mechanizm, a nie poprawka.
- A11: brak zdania o administratorze. Bilet oddaje je ticketowi 10, a AD-26 ma tę część jako `[do zbudowania]`.
- E3: dwa kafelki tego samego programu po szybkim powrocie do listy w czasie zapisu. Core celowo nie odrzuca programu, który ma kafelek (Design Notes); w praktyce zapis kończy się przed nowym odczytem listy.
- E6: błąd `IEnumShellItems.Next` w połowie listy. Wygenerowana metoda rzuca wyjątek, więc nie ma pętli bez końca, a wynik to opisana pusta lista z `warn programListFailed`.
- E9: test przez prawdziwy WebView2. Wymaga okna, a live checks są wyłączone; część bez WebView2 ma teraz `ProgramRunTests`.
- Z A8 i E7 odrzucona jest tylko część o liczniku w logu (powód wyżej).

### Weryfikacja przeglądu

Logi stoją w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`. `HEAD` bramki: `9d1443b6`.

| Komenda | Exit | Wynik i log |
|---|---|---|
| `dotnet build MediaStation.slnx` | 0 | 0 błędów, 19 ostrzeżeń, jak przed przeglądem; `2.6-review-build-1.log` |
| `dotnet test --filter "Category!=Desktop"` | 0 | 7384/7384, `skipped=0`; przebieg w bramce na `9d1443b6` (pierwszy przebieg był czerwony, opis niżej) |
| `npm run contracts`, `build:shell`, `typecheck` | 0 | `2.6-review-contracts-1.log`, `2.6-review-shell-1.log`, `2.6-review-typecheck-1.log` |
| `npm test` | 0 | 2737/2737; `2.6-review-test-2.log` |
| `npm run test:edge` | 0 | 167/167; `2.6-review-test-3.log`; zrzuty w `artifacts/l3-settings/` i `artifacts/l3-tiles/` |
| `pwsh -NoProfile -File tools/check-shell-long-title.ps1 -SelfTest` | 0 | `SELFTEST PASS: 18 cases` |
| `git diff --stat 12cf3520… -- <foldery bez zmian z Verification>` | 0 | brak zmian |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.6` | 0 | `GATE PASS`; `DOTNET passed=7384 failed=0 skipped=0 desktopExcluded=110`; `2.6-review-gate-1.log`; 2240 s |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` | 0 | `SELFTEST PASS (55 cases)`; `2.6-review-selftest-ps5.log` |
| `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` | 0 | `SELFTEST PASS (55 cases)`; `2.6-review-selftest-ps7.log` |

Czerwony przebieg po drodze: `2.6-review-test-1.log` (exit 2, 7383/7384), `ProgramRunTests.A_program_of_the_list_becomes_a_tile_that_starts_it_and_then_its_next_program`. Przyczyna była w nowym teście: wysyłał `closeApp` do aplikacji na wierzchu, a Core przyjmuje go dopiero w tle. Test poprawiony przed commitem.

Punkty żywe: `not-applicable`, powód `live checks off`.
