---
title: 'Kafelek programu i strony mówi prawdę: zwykłe zamknięcie, brak programu, brak Edge'
type: feature
ticket: '5'
created: '2026-12-25'
status: built
baseline_revision: '27ba4251f7f96cf6acc1ec2277d98857f218ade4'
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
warnings: []
deferred:
  - summary: >-
      Brak programu podanego gołą nazwą nie zostaje na kafelku, gdy w PATH jest nieosiągalny udział (DW-NEW-2.5-1).
    evidence: |-
      Niezależny przegląd 2.5 (Adversarial 1, Edge 1, Edge 10): udział daje wynik „nie wiadomo”, a plan liczy go jako obecny plik; po OK powód tylko miga.
    location: >-
      src/MediaStation.App/Hosts/Native/NativeExe.cs (Find, IsFile)
    severity: low
---

<intent-contract>

## Intent

**Traces:** E02-REQ-18, E02-REQ-19, E02-REQ-21, E02-REQ-22, INV-5, INV-7, INV-8

**Problem:** Zwykłe zamknięcie programu wygląda dziś jak awaria. Brak programu albo brak Edge widać dopiero po OK, też jako awarię. Brak pliku `exe` daje w logu stos i kilka ostrzeżeń (DW-386), a program z względną ścieżką uruchamia się po restarcie drugi raz (DW-390).

**Approach:** Kod wyjścia 0 programu, który miał okno, daje `NotRunning`. App sprawdza w tle pliki programów i Edge, a Orchestrator zmienia wynik na stan `Unavailable` z powodem w snapshocie. Shell pokazuje dla każdego powodu inną linię ze słownika. Host `native` rozpoznaje brak pliku i szuka działającego procesu także dla względnej ścieżki.

## Boundaries & Constraints

**Always:**
- INV-5 (kafelki i logowanie do Netflixa zostają), INV-7 (wartości techniczne z plików działają dalej), INV-8 (reszta kontraktu MVP).
- Walidacja konfiguracji się nie zmienia. Gdy sprawdzenie nie wie, czy plik istnieje, kafelek nie jest „Niedostępny”. Program, który dziś startuje, startuje dalej. Jedyny wyjątek w dostępności to `web` z `browser: chrome` bez Edge (AD-31, Design Notes).
- Core nie czyta dysku. Sprawdzenie robi port App na własnym wątku, a wyjątek nie wychodzi z portu (AD-4). Zegar pochodzi z `TimeProvider`.
- Sprawdzenie zmienia tylko kafelek bez procesu. Moonlight nie bierze w nim udziału.
- Snapshot jest jedynym źródłem stanu i powodu (AD-16, AD-26). Pole jest wymagane, a brak powodu to jawny `null`.
- Każdy nowy tekst jest w `strings.pl.json` i `strings.en.json`, w brzmieniu z EXPERIENCE.
- Ścieżka `exe` nie trafia do Shella ani do nowych Commands i Events. `hitl` zostaje `false`. Testy .NET idą tylko z filtrem `Category!=Desktop`.

**Never:**
- Chipy komputerów i gier, `moonlightMissing`, `hostMissing` (epic-hosty-moonlight).
- Lista programów, wpis `native` w `ownApps`, `ImageRef` (2.6); AUMID i programy ze Sklepu (2.7); nowe okna strony (2.8); ostrzeżenie o administratorze (2.10).
- Tłumaczenie pozostałych tekstów kafelka z MVP (epic-wersja-angielska).
- Zmiany w `BrowserHost`, `MoonlightHost`, `web/page/drivers/` i `web/page/runtime/`.
- Zmiana argumentów, katalogu roboczego albo wartości `exe` przy starcie programu.
- Żywe checki, sondy, start aplikacji, Edge z oknem, konto Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E02-REQ-18 | Zwykły koniec na pierwszym planie | `native` w `Foreground`, `ProcessExited` z kodem 0 | `NotRunning`, ekran główny, fokus na kafelku | Wpis `appStateChanged` na `info` |
| E02-REQ-18 | Zwykły koniec w tle | `native` w `Background`, kod 0 | `NotRunning`, tylko koniec reguły audio | Brak |
| E02-REQ-18 | Inny kod albo kod nieznany | Kod 1 albo `null` | `Failed` jak dziś | `warn` jak dziś |
| E02-REQ-18 | Koniec przed oknem | Proces kończy się kodem 0 w `Starting` | `Failed`, `WindowNotFound` jak dziś | Jak dziś |
| E02-REQ-18 | Inne typy | `web`, `website`, `moonlight` ze streamem, kod 0 | Jak dziś | Jak dziś |
| E02-REQ-19 | Brak programu | Kafelek `native` w `NotRunning`, wynik: brak pliku | `Unavailable`, powód `programMissing`, bez OK | Wpis na `info` |
| E02-REQ-19 | Plik wraca | `Unavailable` z powodem, następny wynik: plik jest | `NotRunning`, powód `null`, bez restartu | Brak |
| E02-REQ-19 | Brak Edge | Kilka kafelków `web` i `website`, wynik: brak Edge | Każdy bez procesu ma `Unavailable`, powód `edgeMissing` | Brak |
| E02-REQ-19 | `web` z `browser: chrome` bez Edge | Wynik: brak Edge | `edgeMissing` (AD-31) | Brak |
| E02-REQ-19 | Kafelek z procesem | `Starting`, `Foreground`, `Background`, `Stopping` albo `Failed` ze znanym procesem lub oczekiwanym oknem | Wynik nic nie zmienia | Brak |
| E02-REQ-19 | `Failed` bez procesu | Wynik: brak pliku albo Edge | `Unavailable` z powodem; menu kafelka się zamyka | Brak |
| E02-REQ-19 | `Failed` bez procesu | Wynik: wszystko jest | Zostaje `Failed` | Brak |
| E02-REQ-19 | Ten sam wynik drugi raz | Stan i powód bez zmian | Brak nowego snapshotu | Brak |
| E02-REQ-19 | OK, długie OK, `restartApp`, `closeApp` | `Unavailable` z powodem | Bez komend, snapshotu i wpisu `intentIgnored` | Brak |
| E02-REQ-19 | Okno żywego procesu | `AppWindowAttached` w `Unavailable` z powodem | Adopcja jak z `NotRunning` | Brak |
| E02-REQ-19 | Typ bez hosta | `Unavailable` bez powodu | Wszystko jak dziś, także po wyniku sprawdzenia | Brak |
| E02-REQ-19 | Ukryty kafelek | Ukrycie w `Unavailable` z powodem | Stan zostaje, a pokazany kafelek ma od razu dobry chip | Brak |
| E02-REQ-19 | Rytm | Ekran główny widać | Sprawdzenie co 30 s; po wejściu aplikacji na pierwszy plan żadnego | Brak |
| E02-REQ-19 | Ekran błędu konfiguracji | Start z błędami | Bez sprawdzenia i bez timera | Brak |
| E02-REQ-19 | Sprawdzenie rzuca albo plik jest nieczytelny | Odmowa dostępu, dysk nie odpowiada | Plik liczy się jako obecny; stany bez zmian | Najwyżej `warn availabilityCheckFailed` |
| E02-REQ-19 | Snapshot bez pola albo z nieznanym powodem | Most Shella | Snapshot odrzucony | Ostrzeżenie w konsoli jak dziś |
| E02-REQ-21 | OK przy braku `exe` | Start rzuca `Win32Exception` 2 albo 3 | `Unavailable`, powód `programMissing`, bez przejścia przez `Failed` | Dokładnie jeden `warn`: `commandFailed` z kodem `clientNotFound`, bez stosu |
| E02-REQ-21 | Inny błąd startu | Na przykład `Win32Exception` 5 | `Failed` jak dziś | Jak dziś |
| E02-REQ-21 | Względny `exe` | Działa proces tej ścieżki, start MediaStation, OK | Jeden proces, aplikacja wraca | Brak |
| E02-REQ-21 | OK przed wynikiem sondy | Względny `exe`, działający proces | Start znajduje ten proces i nie uruchamia drugiego | Brak |
| INV-7 | Goła nazwa, na przykład `notepad.exe` | Plik jest w `PATH` albo w folderze Windows | Kafelek jest dostępny i startuje jak dziś | Brak |
| E02-REQ-22 | Języki | Oba powody, `pl` i `en` | Teksty z tabeli w Design Notes | Brak |

</intent-contract>

## Code Map

**Core**
- `src/MediaStation.Core/Contracts/ShellSnapshot.cs` -- `AppLifecycleState.Unavailable` (komentarz), rekord `AppSnapshot`: nowe pole na końcu. Konstruktor wołają `Orchestrator.cs` (`Snapshot()`), `Config/ShellSnapshotFactory.cs` i testy kontraktu.
- `src/MediaStation.Core/Contracts/Messages.cs` -- `ErrorCode.ClientNotFound` (komentarz mówi tylko o Moonlight). `AutostartMessages.cs` i `MessageTypes.All` to wzór nowej pary komenda i Event.
- `src/MediaStation.Core/Ports/Ports.cs` -- wzór `IAutostartPort`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs` -- konstruktor (`updateChecks` to wzór flagi), `Handle` (kroki końcowe), `HasHost`, `_mode`, `_osk`, `AppState.State` (setter czyści `ContentTitle`).
- `src/MediaStation.Core/Orchestrator/Orchestrator.Failures.cs` -- `OnCommandFailed`, `OnProcessExited` (warunek `MoonlightAppMode && ExitCode == 0`), `EnterNotRunning`, `EnterFailed`.
- `Orchestrator.Launch.cs:37` (OK w `Unavailable`), `Orchestrator.Stop.cs:31` (`closeApp` daje dziś `NotRunning`), `Orchestrator.Attach.cs` (`OnAppWindowAttached` adoptuje tylko z `NotRunning`), `Orchestrator.Preferences.cs:61` (ukrycie zeruje `Unavailable`), `Orchestrator.Timers.cs` (`OnTimerElapsed`).
- `Orchestrator.Update.cs` (`UpdateCheckPolicy`) i `StaleMuteCleanupPolicy.cs` -- wzór stałego ujemnego `TimerId`; zajęte są -1 i -2. `TimerScheduler` zastępuje termin o tym samym `timerId`.
- `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json`.

**App**
- `src/MediaStation.App/Hosts/Native/NativeAppHost.cs` -- `TryAbsoluteExe` (używa go sonda i start), `StartCoreAsync`, `FailWith` (`warn nativeStartFailed`), zewnętrzny `catch` → `Fail` (`error` ze stosem, `Unexpected`). Brak `ExitCodeOf`.
- `src/MediaStation.App/Hosts/ProcessAppHost.cs` -- `ExitCodeOf` (wirtualna, domyślnie `null`). `ProcessExited` z obserwatora idzie tylko dla sesji z oknem. Wzór nadpisania: `MoonlightHost.cs:188`. Tylko do odczytu.
- `src/MediaStation.App/Hosts/Browser/BrowserProcess.cs` -- `BrowserPlatform.ResolveBrowser(BrowserKind.Edge)`; użyj ponownie. `BrowserHost.Launch.cs:45` daje `browserNotFound`; bez zmian.
- `src/MediaStation.App/Platform/System/AutostartPort.cs` -- wzór portu z kolejką i jednym wątkiem.
- `src/MediaStation.App/Orchestrator/CommandRouter.cs` -- opcjonalne porty, `Register` (rozsyła `SetAppRegistry`).
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs` -- `warn commandFailed` dla każdego `CommandFailed`; `LogStateChanges` (`Failed` to `warn`, reszta `info`).
- `src/MediaStation.App/Hosts/HostSelection.cs` (`CreateOrchestrator`), `src/MediaStation.App/CompositionRoot.cs` (router ok. 534, `TeardownSequence` ok. 594, `CreateNativeHost` ok. 714).

**Shell**
- `web/shell/src/tileView.ts:55`, `Tile.tsx`, `Placeholder.tsx:78` (ma `language`), `bridge.ts` (`isAppSnapshot`, wzór `APP_TYPES`), `text.ts`. `focus.ts` już dziś nic nie wysyła w `unavailable`, a `reconcileMenu` zamyka menu; bez zmian.
- Ręczne snapshoty, które most odrzuci bez nowego pola: `web/page/edge/shell-long-title.edge.test.ts`, `web/page/edge/shell-settings.edge.test.ts:51`, `tools/check-shell-long-title.ps1:206`, testy w `web/shell/src/`.

**Testy**
- `tests/MediaStation.Core.Tests/`: `NativeAppHostTests` (`Rig`), `NativeAppLoopTests` (`Fixture`, `WarningsAndErrors()`, `StateTrail()`), `OrchestratorUnavailableTests`, `OrchestratorFailureTests`, `OrchestratorLoopTests`, `OrchestratorSettingsTests`, `OrchestratorRemoveTileTests`, `HostSelectionTests`, `CommandRouterTests`, `CompositionRootStartupOrderTests:36,192` (wzorce tekstu), `ShellSnapshotContractTests`, `CoreMessageContractTests`, `SchemaExportTests`, `PolishLiteralGuardTests:37`. `PreferencesStoreTests:370` i `TilePreferencesTests:176` porównują snapshot z nagraniem sprzed zmiany.
- `tests/MediaStation.App.Tests/AutostartPortTests.cs` -- wzór testu portu. Projekty testów linkują pliki App pojedynczo, więc nowe pliki App potrzebują `Compile Include` w `.csproj` projektu, który ich używa.

## Tasks & Acceptance

**Execution:**

*Najpierw czerwone testy*
- [x] `tests/MediaStation.Core.Tests/NativeAppHostTests.cs`, `NativeAppLoopTests.cs` -- dodaj do `Rig` własny wyjątek startu i własne rozwiązanie ścieżki. Napisz testy DW-386 (pętla, `Win32Exception(2)`, OK, dokładnie jeden wpis `warn` lub wyżej) i DW-390 (względny `exe`, działający proces, sonda i OK, zero startów). Uruchom je przed zmianą kodu produktu i zapisz w planie komunikaty asercji -- bilet wymaga porażki asercją, a nie kompilacją. Nowe rozwiązanie ścieżki jest wtedy tylko własnością `Rig`; do konstruktora hosta podłącz je razem z poprawką.

*Core*
- [x] `src/MediaStation.Core/Contracts/ShellSnapshot.cs`, `Config/ShellSnapshotFactory.cs` -- dodaj enum `UnavailableReason { ProgramMissing, EdgeMissing }` i pole `UnavailableReason? UnavailableReason` na końcu `AppSnapshot`, bez wartości domyślnej. Popraw komentarz `Unavailable` -- pole wymagane w TS.
- [x] `src/MediaStation.Core/Contracts/AvailabilityMessages.cs` (nowy), `MessageTypes.cs`, `Messages.cs`, `Ports/Ports.cs` -- komenda `CheckAvailability(CmdId)`, Event `AvailabilityRead(CmdId, EdgeMissing, MissingPrograms)` z listą `appId`, port `IAvailabilityPort { SetRegistry, Check }`. Rozszerz komentarz `ClientNotFound` o `native` -- port zna wpisy z rejestru jak hosty (AD-25), więc ścieżka nie wchodzi do kontraktu.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Availability.cs` (nowy), `Orchestrator.cs`, `Orchestrator.Timers.cs` -- flaga konstruktora `availabilityChecks` (domyślnie `false`), `AvailabilityPolicy` (30 s, `TimerId` -3), obsługa `AvailabilityRead` i krok na końcu `Handle` według Design Notes. Komenda i timer mają `cmdId` 0. `AppState` pamięta powód, a setter `State` czyści go przy każdym innym stanie -- jeden punkt decyduje o wszystkich pięciu momentach sprawdzenia.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Failures.cs` -- kod 0 daje `EnterNotRunning` także dla `AppType.Native`. `CommandFailed{ ClientNotFound }` startu `native` w `Starting` daje `Unavailable` z `programMissing` (korelacja i termin startu znikają, fokus i tryb zostają). Moonlight z tym kodem idzie dalej w `Failed`.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Stop.cs`, `Orchestrator.Attach.cs`, `Orchestrator.Preferences.cs` -- `closeApp` w `Unavailable` z powodem nic nie zmienia; okno w tym stanie jest adopcją; ukrycie zeruje `Unavailable` tylko bez powodu.
- [x] `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- `tile.chip.unavailable`, `tile.line.programMissing`, `tile.line.edgeMissing`.

*App*
- [x] `src/MediaStation.App/Hosts/Native/NativeExe.cs` (nowy) -- `Find(exe)` zwraca pełną ścieżkę istniejącego pliku albo `null`, według reguły z Design Notes. Foldery i sprawdzenie pliku są parametrami wersji testowej -- jedna reguła dla adopcji i dostępności.
- [x] `src/MediaStation.App/Hosts/Native/NativeAppHost.cs` -- `ExitCodeOf` zwraca `process.ExitCode`. Sonda i start szukają procesu po ścieżce z `NativeExe.Find`, a gdy jej nie ma, po ścieżce bezwzględnej z konfiguracji jak dziś. `Win32Exception` z kodem 2 albo 3 ze startu procesu daje `info nativeStartFailed { reason: exeNotFound }` i `CommandFailed{ ClientNotFound }`. Pozostałe powody zostają `warn` -- jeden wpis ostrzeżenia pochodzi z pętli.
- [x] `src/MediaStation.App/Hosts/AvailabilityPort.cs` (nowy) -- kolejka i jeden wątek jak w `AutostartPort`. Gdy jedno sprawdzenie czeka w kolejce, następne jest pomijane. Brak Edge to `BrowserPlatform.ResolveBrowser(BrowserKind.Edge) is null`, a brak programu to `NativeExe.Find(exe) is null`. Obie funkcje są parametrami konstruktora, a `CompositionRoot` podaje produkcyjne. Wyjątek daje `warn availabilityCheckFailed` i żadnego Eventu -- wolny dysk nie zatrzymuje pętli.
- [x] `src/MediaStation.App/Orchestrator/CommandRouter.cs`, `OrchestratorLoop.cs`, `Hosts/HostSelection.cs`, `CompositionRoot.cs` -- router przekazuje portowi rejestr i komendę; `appStateChanged` ma pole `reason` tylko dla `Unavailable` z powodem; `CreateOrchestrator` zawsze włącza sprawdzenia; port jest w routerze i w `TeardownSequence`. Popraw komentarze, które mówią, że typ z hostem nigdy nie jest `Unavailable`.

*Shell i narzędzia*
- [x] `web/shell/src/bridge.ts` -- `isAppSnapshot` wymaga `unavailableReason`: `null` albo klucz `Record<UnavailableReason, true>`.
- [x] `web/shell/src/tileView.ts`, `Tile.tsx`, `Placeholder.tsx` -- `tileStatus(app, language)`; chip i dwie nowe linie ze słownika, linia bez powodu jak dziś. Usuń „Niedostępne” z listy w `PolishLiteralGuardTests`.
- [x] `tools/check-shell-long-title.ps1` i ręczne snapshoty z Code Map -- dopisz `unavailableReason` równe `null`; uruchom tylko `-SelfTest`.

*Testy i dokumenty*
- [x] Testy .NET z Code Map i nowe `tests/MediaStation.Core.Tests/OrchestratorAvailabilityTests.cs`, `tests/MediaStation.App.Tests/AvailabilityPortTests.cs`, `tests/MediaStation.App.Tests/NativeExeTests.cs` -- każdy wiersz macierzy; `OrchestratorAvailabilityTests` używa `FakeTimeProvider` i `TimerScheduler`. Testy okablowania pilnują, że produkcja włącza sprawdzenia i ma port. Dwa testy nagrań sprawdzają nowe pole jako `null` i usuwają je przed porównaniem; nagrań nie zmieniaj.
- [x] `web/shell/src/tileView.test.ts`, `Tile.test.tsx`, `bridge.test.ts`, `Placeholder.test.tsx` -- trzy różne linie w `pl` i `en`, odrzucony snapshot bez pola.
- [x] `web/page/edge/shell-tile-states.edge.test.ts` (nowy) -- zbudowany Shell z trzema kafelkami `unavailable` (oba powody i brak powodu) w `pl` i `en`, w rozmiarach i skalach z `shell-settings.edge.test.ts`. Sprawdź teksty, brak ucięcia linii i to, że OK nie wysyła Intentu. Zrzuty: `artifacts/l3-tiles/<pl|en>-unavailable-<1|1.5|3>.png`.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- w AD-31 oznacz „Stan Niedostępne” (bez AUMID, który zostaje `[do zbudowania]` dla 2.7) i „Koniec programu” jako `[zbudowane, ticket 2.5, <data> (auto)]`. Popraw AD-10 (stany, „Typ bez hosta”, „Koniec procesu a awaria”, lista zmian inicjatywy), AD-14 (wejście w `Unavailable`, rytm 30 s), AD-16 (pole `unavailableReason`, nowe rekordy).
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- zamknij DW-386 i DW-390: `status: done <data>`, `resolution:` i linia `Update`, jak w zamkniętych wpisach.

**Acceptance Criteria:**
- **E02-REQ-18-A:** WHEN aplikacja `native`, która miała okno, skończy się kodem 0, snapshot shall podać `notRunning`.
- **E02-REQ-18-B:** IF aplikacja `native` skończy się kodem innym niż 0, kodem nieznanym albo bez okna, THEN snapshot shall podać `failed`.
- **E02-REQ-19-A:** IF pliku `exe` kafelka nie ma, THEN ekran główny shall pokazać chip „Niedostępne” i linię „Nie ma tego programu” bez OK.
- **E02-REQ-19-B:** IF nie ma Microsoft Edge, THEN ekran główny shall pokazać na każdym kafelku `web` i `website` bez procesu chip „Niedostępne” i linię „Zainstaluj Microsoft Edge”.
- **E02-REQ-19-C:** WHEN brakujący plik wróci i minie najwyżej 30 s z widocznym ekranem głównym, chip shall zniknąć bez restartu MediaStation.
- **E02-REQ-19-D:** MediaStation shall wysłać jedno `CheckAvailability` przy starcie, przy zmianie rejestru, po nieudanym starcie i przy pokazaniu ekranu głównego.
- **E02-REQ-19-E:** WHILE widać ekran główny, MediaStation shall sprawdzać dostępność co 30 s.
- **E02-REQ-19-F:** WHILE aplikacja jest na pierwszym planie, MediaStation shall nie mieć timera sprawdzenia.
- **E02-REQ-19-G:** WHEN użytkownik naciśnie OK na kafelku „Niedostępne”, Shell shall nie wysłać Intentu.
- **E02-REQ-19-H:** WHILE kafelek jest `unavailable` z braku programu albo Edge, snapshot shall podać `unavailableReason` równe `programMissing` albo `edgeMissing`.
- **E02-REQ-19-I:** IF typ kafelka nie ma hosta, THEN Shell shall pokazać linię „Jeszcze nie w tej wersji”.
- **E02-REQ-21-A:** IF brakuje `exe` przy starcie aplikacji `native`, THEN log shall mieć dokładnie jeden wpis `warn` lub wyższy, bez stosu i bez kodu `Unexpected`.
- **E02-REQ-21-B:** WHEN działa proces aplikacji ze względnym `exe` i użytkownik naciśnie OK, host shall nie uruchomić drugiego procesu.
- **E02-REQ-22-A:** Chip i obie nowe linie shall pochodzić ze słowników `pl` i `en`.
- **E02-REQ-22-B:** Kafelki „Niedostępne” shall mieć zrzuty w skalach 1, 1,5 i 3 bez uciętego tekstu.
- **INV-5-A:** WHILE Edge jest zainstalowany, MediaStation shall wysyłać do Netflixa te same komendy startu, Home i zamknięcia co przed zmianą.
- **INV-7-A:** Konfiguracja ze względnym `exe` albo gołą nazwą shall przejść walidację.
- **INV-8-A:** Moonlight bez klienta shall dalej kończyć start stanem `failed` z kodem `clientNotFound`.

## Implementation Notes

`2026-12-25 (auto)`, Dev, ran on ALDER (`B760 Pro RS/D4`).

- **Commity:** czerwone testy `a213f56d`, kod, testy i architektura `aaaefadd`, zamknięcie DW-386 i DW-390 `5e12a19c`, token w testach `1328060c`, poprawki po przeglądzie `2feb5af7`.
- **Porażka przed poprawką** (`dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~NativeApp&Category!=Desktop"`, kod 2, 30 s, `27ba4251` ze zmianami testów, log `%TEMP%\mediastation-briefs\2.5-dev-red.log`; 54 testy, 3 czerwone, wszystkie na asercji):
  - `NativeAppLoopTests.A_start_of_a_missing_exe_writes_exactly_one_warning_and_no_error`: `Assert.Single() Failure: The collection contained 3 items` (`nativeCommandFailed` na `error`, `commandFailed` i `appStateChanged` na `warn`).
  - `NativeAppHostTests.Probe_adopts_the_live_process_of_a_relative_exe`: `Assert.Equal() Failure: Collections differ` (nic nie przyszło).
  - `NativeAppHostTests.Start_of_a_relative_exe_with_a_live_process_starts_no_second_one`: `Assert.Empty() Failure: Collection was not empty` (drugi proces wystartował).
- **Kontekst:** z architektury czytałem tylko fragmenty AD-10, AD-14, AD-16 i AD-31, bo plik jest bardzo duży.
- **Nowe pliki:** `AvailabilityMessages.cs`, `Orchestrator.Availability.cs`, `AvailabilityPort.cs`, `Native/NativeExe.cs`. `AvailabilityPort.cs` i `NativeExe.cs` są linkowane tylko w `MediaStation.App.Tests`.
- **Kod wyjścia:** sonda na ALDER pokazała, że proces otwarty przez `GetProcessById` podaje prawdziwy `ExitCode` po `WaitForExitAsync`. Adoptowana aplikacja `native` też więc podaje kod. Ścieżka `StopApp` w `ProcessAppHost` dalej wysyła `ProcessExited` bez kodu, a Orchestrator w `Stopping` kodu nie czyta.
- **Brak pliku przy starcie:** `Process.Start` daje kod 2 także wtedy, gdy nie ma folderu roboczego (sonda na ALDER).
- **Zmienione sygnatury:** `TeardownSequence` ma opcjonalny `availability`, `NativeAppHost` ma parametr `findExe`, `Orchestrator` ma `availabilityChecks`.
- **Ukryty kafelek:** snapshot go nie zawiera. Test sprawdza więc powód po ponownym pokazaniu.

## Plan Change Log

## Review Triage Log

### 2026-12-25 — Review pass
- verdicts: 23 findings — high 0, medium 5, low 13, false 5, maybe-false 0
- findings:
  - `[medium]` `[patch]` (Blind 1) Kandydat z `PATH`, którego nie da się odczytać, wygrywa w `NativeExe.Find` -- `IsFile` daje `true` dla każdego błędu poza brakiem pliku i folderu, więc ścieżka bez pliku przesłania plik z dalszego folderu. Poprawka: pewny plik wygrywa, a nieznany kandydat jest wynikiem tylko bez pewnego.
  - `[low]` `[patch]` (Blind 2) Gołą nazwę bez rozszerzenia `Find` próbuje dosłownie, a `CreateProcess` tego nie robi -- sonda na ALDER: plik `zzbare` bez rozszerzenia na `PATH` daje przy starcie kod 2. Poprawka: goła nazwa bez rozszerzenia szuka tylko z `.exe`.
  - `[low]` `[reject]` (Blind 3) OK bez skutku, gdy sprawdzenie widzi plik, a start go nie uruchamia -- zdarza się tylko przy aliasie nie do uruchomienia albo dysku bez odpowiedzi (Design Notes, „Przyjęte granice”). Log ma `warn`. Naprawa wymaga `Failed` (przeciw E02-REQ-21) albo zmiany `exe` przy starcie (Never).
  - `[low]` `[reject]` (Blind 4) `web` z `chrome` bez Edge jest „Niedostępny”, a po `CdpFailed` menu nie zamknie jego przeglądarki -- pierwsza część to wymóg intencji (AD-31). Druga wymaga kafelka `chrome`, braku Edge i awarii CDP naraz; poprawka dodaje nowy stan procesu w Core.
  - `[low]` `[patch]` (Blind 5) AD-10 dalej mówi, że z `Failed` wychodzi się tylko przez `AppMenu` -- sprawdzenie przenosi `Failed` bez procesu w `Unavailable` (intencja). Poprawka: jedno zdanie wyjątku w AD-10.
  - `[false]` `[reject]` (Blind 6) Dokumenty UX nie opisują nowych stanów -- `EXPERIENCE.md` (wiersze 465, 560, 562) i `DESIGN.md` (wiersz 327) tej inicjatywy mają teksty, chip i oba przypadki.
  - `[low]` `[reject]` (Blind 7) Jedno wiszące sprawdzenie opóźnia następne bez wpisu w logu -- system kończy odczyt po swoim limicie, a stany się nie zmieniają (intencja: „dysk nie odpowiada”). Limit czasu i nowy wpis to nowy kod dla rzadkiego przypadku.
  - `[low]` `[patch]` (Blind 8) Nowe testy czekają stały czas -- `Probe_adopts_the_live_process_of_a_relative_exe` może paść na obciążonej maszynie. Poprawka: `rig.WaitPosted(1)`. `Thread.Sleep` w teście pętli zostaje: to wzór pliku i nie daje fałszywej czerwieni.
  - `[low]` `[patch]` (Blind 9) Żaden test nie ma klawiatury nad Shellem -- poprawka: nowy przypadek w `OrchestratorAvailabilityTests`.
  - `[false]` `[reject]` (Blind 10) Plan nie ma dowodów po poprawce -- to znalezisko o planie, nie o kodzie. Finalize zapisuje komendy w `## Verification`.
  - `[medium]` `[patch]` (Edge 1) Nieosiągalny wpis `PATH` daje fałszywą ścieżkę -- ta sama przyczyna i poprawka co Blind 1.
  - `[low]` `[patch]` (Edge 2) Plik bez rozszerzenia pasuje do gołej nazwy -- ta sama przyczyna i poprawka co Blind 2.
  - `[medium]` `[patch]` (Gap 1) Część `PATH` przeszukiwania nie ma testu -- poprawka: test prawdziwej listy folderów.
  - `[low]` `[patch]` (Gap 2) Rytm 30 s z klawiaturą nad ekranem głównym nie ma testu -- jak Blind 9.
  - `[medium]` `[patch]` (Gap 3) Kod wyjścia adoptowanego procesu sprawdza tylko zaślepka -- poprawka: test prawdziwego procesu przez `SystemHostProcess.Open`.
  - `[low]` `[patch]` (Gap 4) Dwie nazwy testów mówią o „exe bez ścieżki”, a warunek to brak pliku -- poprawka: nowe nazwy.
  - `[low]` `[patch]` (Gap, inne) Kolejność rozszerzeń różni się od `CreateProcess` -- jak Blind 2.
  - `[medium]` `[patch]` (Intent 3.1a) `NativeExe` może wskazać inny plik niż start przez nieznanego kandydata -- jak Blind 1.
  - `[false]` `[reject]` (Intent 3.1b) `Find` szuka ścieżki z folderem w `PATH`, a `CreateProcess` nie -- sonda na ALDER: `sub\zzsub.exe` widoczny tylko przez `PATH` startuje.
  - `[false]` `[reject]` (Intent 3.2) Nieczytelny Edge daje `edgeMissing` -- `BrowserHost` używa tego samego `ResolveBrowser`, więc taki kafelek też nie wystartuje.
  - `[false]` `[reject]` (Intent 3.3) `SystemResumed` jest piątym wyzwalaczem -- jedno sprawdzenie po wybudzeniu nic nie psuje i jest w Design Notes.
  - `[low]` `[reject]` (Intent 3.4) Wolny dysk opóźnia wyniki -- jak Blind 7.
  - `[low]` `[reject]` (Intent, powierzchnie testów) Żaden test nie łączy całej drogi od pliku do ekranu -- każdy krok ma test, a test okablowania pilnuje połączenia; test całej drogi wymaga aplikacji.

## Design Notes

Decyzje planu, wszystkie `2026-12-25 (auto)`:

- **AD-31 a kod dla `edgeMissing`:** kod uruchamia `web` w przeglądarce z pola `browser`, więc kafelek z `chrome` działa dziś bez Edge. AD-31 daje `edgeMissing` każdemu `web` i `website`. Bilet każe iść za AD-31, więc taki kafelek też jest „Niedostępny”. Brak Chrome przy obecnym Edge zostaje `Failed` jak dziś.
- **DW-390 przy adopcji, nie przy wczytaniu:** host rozwiązuje ścieżkę, gdy szuka procesu. Wartość w konfiguracji i komenda startu zostają bez zmian, a walidacja nic nowego nie odrzuca.
- **Brak `exe` omija `Failed`:** wejście w `Failed` daje drugi `warn` (DW-175). Jedynym ostrzeżeniem jest więc `commandFailed` z pętli, a wpis hosta jest na `info`, jak w Moonlight od 10.4.
- **`web` i `website` bez Edge przy OK:** `BrowserHost` się nie zmienia. Start kończy się `Failed`, a sprawdzenie po nieudanym starcie zmienia stan na `Unavailable`. Dzieje się to tylko, gdy Edge zniknie między sprawdzeniami.
- **Flaga `availabilityChecks`:** bez niej dziesiątki testów, które liczą komendy kroku, dostałyby nowe komendy. Ten sam wzór ma `updateChecks`. Test okablowania pilnuje, że produkcja ją włącza.
- **Linia typu bez hosta zostaje literałem:** wymaganie mówi „jak dziś”, EXPERIENCE nie ma jej po angielsku, a produkcja ma hosta dla każdego typu. Chip jest wspólny i ma angielską wersję w EXPERIENCE, więc idzie do słownika.

**Krok na końcu `Handle`** (tylko z flagą i bez błędów konfiguracji). „Widać ekran główny” znaczy: `_mode` to `Shell` albo klawiatura stoi nad Shellem (`_osk` bez `AppId`).

```
sprawdź = krok ma SetAppRegistry | ekran główny właśnie się pokazał | SystemResumed
        | start native/web/website skończył się w tym kroku Failed albo Unavailable | timer -3
sprawdź                       → CheckAvailability(0)
sprawdź i widać ekran główny  → ScheduleTimer(0, -3, za 30 s)   // zastępuje poprzedni termin
ekran główny właśnie zniknął  → CancelTimer(0, -3)
```

Komendy idą na koniec kroku. Pierwszy start też ma `SetAppRegistry`, więc nie wymaga osobnej reguły. „Start skończył się `Failed`” obejmuje `CommandFailed`, termin `Starting` i restart.

**Wynik sprawdzenia** dotyczy `native`, `web` i `website` z hostem, także ukrytych:

- brak i stan `NotRunning`, albo `Failed` bez `RootPid` i bez `LateWindowExpected` → `Unavailable` z powodem;
- plik jest i stan to `Unavailable` z powodem → `NotRunning`;
- wszystko inne bez zmian. Nieznany `appId` jest pomijany.

**Reguła `NativeExe.Find`** naśladuje kolejność `CreateProcess`, bo start idzie z `UseShellExecute = false`:

1. Ścieżka z korzeniem: `Path.GetFullPath`.
2. Inna: folder MediaStation, bieżący folder, `System32`, `Windows\System`, `Windows`, potem foldery z `PATH`.
3. Ścieżkę próbuje dosłownie, a bez rozszerzenia także z `.exe`. Gołą nazwę bez rozszerzenia próbuje tylko z `.exe`, jak `CreateProcess` (zmiana po przeglądzie).

Plik nie istnieje tylko wtedy, gdy `File.GetAttributes` rzuca `FileNotFoundException` albo `DirectoryNotFoundException`, albo gdy to folder. Inny błąd znaczy „nie wiadomo”. Wygrywa pierwszy pewny plik. Bez pewnego pliku wynikiem jest pierwszy kandydat „nie wiadomo”, więc kafelek nie jest „Niedostępny” (zmiana po przeglądzie). Na ALDER sprawdziłem, że start nieistniejącego pliku daje zawsze kod 2 (brak pliku, brak folderu, brak dysku, goła nazwa) i że aliasy z `WindowsApps` są widoczne jako pliki.

**Teksty:**

| Klucz | `pl` | `en` |
|---|---|---|
| `tile.chip.unavailable` | Niedostępne | Unavailable |
| `tile.line.programMissing` | Nie ma tego programu | This app is not installed |
| `tile.line.edgeMissing` | Zainstaluj Microsoft Edge | Install Microsoft Edge |

Przyjęte granice:

- Po instalacji programu chip znika przy następnym sprawdzeniu, więc OK może nie działać jeszcze do 30 s.
- Alias, którego system nie umie uruchomić, istnieje jako plik. Start daje wtedy „Niedostępne”, a następne sprawdzenie zdejmuje chip.
- Program, którego plik uruchamia inny plik (Notatnik ze Sklepu), ma inną ścieżkę procesu i dalej nie jest adoptowany.
- Względna ścieżka zależy od folderu MediaStation i bieżącego folderu. Gdy oba się zmienią, stary proces nie jest rozpoznany.

## Verification

Maszyna planu: ALDER (`$env:COMPUTERNAME` = `ALDER`, płyta i model `B760 Pro RS/D4`). Dev zapisuje maszynę jeszcze raz. Etap planu nie uruchomił testów ani builda.

**Commands:**
- `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~NativeApp&Category!=Desktop"` przed poprawką -- expected: nowe testy DW-386 i DW-390 padają asercją; zapisz ich nazwy i komunikaty.
- `dotnet build MediaStation.slnx` -- expected: 0 błędów i żadnego nowego ostrzeżenia z plików tego biletu.
- `dotnet test --filter "Category!=Desktop"` -- expected: wszystkie testy przechodzą; pełne wyjście w `%TEMP%\mediastation-briefs\2.5-dev-test-<k>.log`.
- `npm run contracts`, `npm run build:shell`, `npm run typecheck`, `npm test`, `npm run test:edge` w `web/`, w tej kolejności -- expected: kod wyjścia 0; sześć zrzutów w `artifacts/l3-tiles/`.
- `pwsh -NoProfile -File tools/check-shell-long-title.ps1 -SelfTest` -- expected: kod wyjścia 0.
- `git diff --stat dd67299a7c35ef38963bda0884e27765b9a5f14c -- web/page/drivers web/page/runtime src/MediaStation.App/Hosts/Browser src/MediaStation.App/Hosts/Moonlight src/MediaStation.Core/Config/ConfigValidation.cs` -- expected: pusty wynik.
- `tools/run-gates.ps1 -Ref 2.5` w tle, z limitem co najmniej 60 min -- expected: ostatnia linia `GATE PASS`.

**Manual checks (if no CLI):**
- Obejrzyj sześć zrzutów z `artifacts/l3-tiles/`: tekst jest ostry i cały, a trzy linie są różne.

**Wyniki (Dev, `2026-12-25 (auto)`, ALDER, `B760 Pro RS/D4`).** Logi są w `%TEMP%\mediastation-briefs\`.

Przed poprawką:
- `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~NativeApp&Category!=Desktop"` -- kod 2, 30 s, `27ba4251` ze zmianami testów, 3 czerwone na asercji (nazwy w `## Implementation Notes`), log `2.5-dev-red.log`.

W czasie pracy, przed commitem `aaaefadd` (kopia robocza na `a213f56d`; potok nie zachował kodu wyjścia, wynik z wyjścia komendy):
- `npm run contracts` (w `web/`) -- kod 0, 4 s. `npm run typecheck` -- bez błędów.
- `dotnet build MediaStation.slnx -p:SkipWebBuild=true -v q -nologo` -- 0 błędów.
- `dotnet test tests/MediaStation.Core.Tests --no-build --filter "FullyQualifiedName~OrchestratorAvailabilityTests&Category!=Desktop"` -- 38/38.
- `dotnet test tests/MediaStation.App.Tests --no-build --filter "(FullyQualifiedName~AvailabilityPortTests|FullyQualifiedName~NativeExeTests)&Category!=Desktop"` -- 17/17.
- `dotnet test tests/MediaStation.Core.Tests --no-build --filter "Category!=Desktop&(FullyQualifiedName~NativeApp|FullyQualifiedName~CommandRouter|FullyQualifiedName~CompositionRoot|FullyQualifiedName~Teardown|FullyQualifiedName~HostSelection)"` -- 154/154.
- `dotnet test tests/MediaStation.Core.Tests --no-build --filter "Category!=Desktop&(FullyQualifiedName~PreferencesStoreTests|FullyQualifiedName~TilePreferencesTests)"` -- 46/46.

Pełne przebiegi testów:
- `dotnet test --filter "Category!=Desktop"`, przebieg 1, `5e12a19c` -- zatrzymałem go przed końcem, żeby poprawić nowe ostrzeżenie builda `xUnit1051` (`1328060c`); log `2.5-dev-test-1.log`. Czerwone przed zatrzymaniem: te same 5 testów co w przebiegu 2.
- Przebieg 2, `1328060c` -- kod 2, 140 s, 7291 testów, 5 czerwonych, log `2.5-dev-test-2.log`; wszystkie z tej zmiany, poprawione w `2feb5af7`:
  - `ShellSnapshotContractTests.Schema_describes_apps_and_focus_request`
  - `CoreMessageContractTests.Export_schemas_covers_shell_snapshot_registered_records_and_config_files_only`
  - `DesktopTraitGuardTests.Every_app_test_class_whose_file_uses_a_desktop_api_has_the_Desktop_trait`
  - `ConfigLoaderDefaultsTests.A_new_installation_writes_only_the_choices_and_their_copy_after_the_readiness`
  - `HostSessionRaceTests.Exit_before_the_stop_reports_the_exit_once_and_the_stop_only_completes(host: "native")`

Po przeglądzie:
- `dotnet test --filter "(FullyQualifiedName~NativeExe|FullyQualifiedName~NativeApp|FullyQualifiedName~ShellSnapshot|FullyQualifiedName~CoreMessageContract|FullyQualifiedName~DesktopTraitGuard|FullyQualifiedName~ConfigLoaderDefaults|FullyQualifiedName~HostSessionRace|FullyQualifiedName~OrchestratorAvailability|FullyQualifiedName~AvailabilityPort)&Category!=Desktop"` -- kod 0, 24 s, 447/447, na kodzie z `2feb5af7` przed commitem.

Końcowa seria, commit `2feb5af7`:

| Komenda | Kod | Czas | Ostatni wynik |
|---|---|---|---|
| `dotnet build MediaStation.slnx` | 0 | 11 s | 0 błędów, 19 ostrzeżeń, żadne z plików tego biletu |
| `dotnet test --filter "Category!=Desktop"` (`2.5-dev-test-3.log`) | 0 | 134 s | 7300/7300 |
| `npm run contracts` | 0 | 4 s | -- |
| `npm run build:shell` | 0 | 4 s | -- |
| `npm run typecheck` | 0 | 3 s | -- |
| `npm test` (`2.5-dev-test-4.log`) | 0 | 17 s | 2704/2704 |
| `npm run test:edge` (`2.5-dev-test-5.log`) | 0 | 273 s | 163/163 |
| `pwsh -NoProfile -File tools/check-shell-long-title.ps1 -SelfTest` | 0 | 1 s | `SELFTEST PASS: 18 cases` |

Commit `3caaea01` (po `2feb5af7` zmienia tylko ten plan):
- `git diff --stat dd67299a7c35ef38963bda0884e27765b9a5f14c -- web/page/drivers web/page/runtime src/MediaStation.App/Hosts/Browser src/MediaStation.App/Hosts/Moonlight src/MediaStation.Core/Config/ConfigValidation.cs` -- kod 0, pusty wynik.
- `tools/run-gates.ps1 -Ref 2.5` -- kod 0, 2177 s, ostatnia linia `GATE PASS`, log `2.5-dev-gate.log`.

Zrzuty: obejrzałem sześć plików z `artifacts/l3-tiles/`. Tekst jest ostry i cały, a trzy linie są różne.

Live (not-applicable: live checks off):
- Zamknięcie prawdziwego programu jego własnym przyciskiem na UM760: kafelek wraca bez chipa, a log ma `processExited` z `exitCode` 0 i `appStateChanged` do `notRunning`. `not-applicable`, powód `live checks off`; dowodem są testy hosta i Orchestratora.
- Zmiana nazwy pliku `exe` kafelka i powrót nazwy przy widocznym ekranie głównym: chip pojawia się i znika w 30 s. `not-applicable`, powód `live checks off`; dowodem są `OrchestratorAvailabilityTests` i `AvailabilityPortTests` na prawdziwym pliku tymczasowym.
- Względny `exe`, działający program, restart MediaStation, OK: jeden proces. `not-applicable`, powód `live checks off`; dowodem jest test hosta z zaślepką.
- Netflix startuje i wraca jak przed zmianą. `not-applicable`, powód `live checks off`; dowodem są testy hosta przeglądarki i Orchestratora bez zmian w `BrowserHost`.

## Auto Run Result

Status: built

**Etap dev**, `2026-12-25 (auto)`, maszyna ALDER (`B760 Pro RS/D4`), gałąź `ticket/2.5-kafelek-programu-i-strony-mowi-prawde`, baza `27ba4251`.

**Co zrobiłem:**
- Program `native`, który miał okno i skończył się kodem 0, wraca do `NotRunning`.
- Kafelek programu bez pliku `exe` i kafelek `web` albo `website` bez Edge ma stan `Unavailable` z powodem. Shell pokazuje chip „Niedostępne” i linię z powodem w `pl` i `en`.
- Start programu bez pliku daje jeden wpis `warn` (DW-386).
- Program ze względnym `exe` jest rozpoznawany i nie startuje drugi raz (DW-390).

**Pliki:**
- `src/MediaStation.Core/Orchestrator/Orchestrator.Availability.cs` (nowy) i pozostałe `Orchestrator*.cs` -- rytm sprawdzenia, wynik, powód, kod wyjścia 0.
- `src/MediaStation.Core/Contracts/` -- `UnavailableReason`, pole snapshotu, `CheckAvailability`, `AvailabilityRead`.
- `src/MediaStation.Core/Ports/Ports.cs`, `Config/ShellSnapshotFactory.cs`, `Strings/*.json` -- port, pole, teksty.
- `src/MediaStation.App/Hosts/AvailabilityPort.cs` (nowy) -- sprawdzenie na własnym wątku.
- `src/MediaStation.App/Hosts/Native/NativeExe.cs` (nowy), `NativeAppHost.cs` -- reguła pliku programu, kod wyjścia, brak pliku przy starcie.
- `src/MediaStation.App/` (`CommandRouter.cs`, `OrchestratorLoop.cs`, `HostSelection.cs`, `CompositionRoot.cs`, `TeardownSequence.cs`) -- okablowanie.
- `web/shell/src/` (`tileView.ts`, `Tile.tsx`, `Placeholder.tsx`, `bridge.ts`) -- linia i chip z powodu, walidacja pola.
- `tests/`, `web/**/*.test.*`, `web/page/edge/shell-tile-states.edge.test.ts` (nowy), `tools/check-shell-long-title.ps1` -- testy i ręczne snapshoty.
- `architecture-mediastation.md`, `deferred-work.md` -- AD-10, AD-14, AD-16, AD-31; DW-386 i DW-390 zamknięte.

**Przegląd (jeden przebieg, 4 soczewki):** 23 znaleziska; pełny zapis w `## Review Triage Log`.
- Poprawione (patch), według wpisów po zgrupowaniu: `medium` 3 (nieznany kandydat w `NativeExe.Find`; test części `PATH`; test kodu wyjścia prawdziwego procesu), `low` 5 (goła nazwa bez rozszerzenia; zdanie w AD-10; stały czas w teście; test klawiatury nad Shellem; dwie nazwy testów). `high` 0.
- Odroczone: 0.
- Odrzucone, z powodem:
  - Blind 3 (OK bez skutku): tylko przy aliasie nie do uruchomienia albo dysku bez odpowiedzi; naprawa łamie E02-REQ-21 albo Never.
  - Blind 4 (`chrome` bez Edge): wymóg AD-31; druga część wymaga trzech błędów naraz.
  - Blind 6 (UX): teksty i przypadki są w `EXPERIENCE.md` i `DESIGN.md` inicjatywy.
  - Blind 7 i Intent 3.4 (wolny dysk): odczyt kończy się po limicie systemu; stany się nie zmieniają.
  - Blind 10 (dowody w planie): znalezisko o planie, nie o kodzie.
  - Intent 3.1b (ścieżka z folderem w `PATH`): sonda pokazała, że `CreateProcess` też tam szuka.
  - Intent 3.2 (nieczytelny Edge): taki kafelek też by nie wystartował.
  - Intent 3.3 (`SystemResumed`): jedno nieszkodliwe sprawdzenie, zapisane w Design Notes.
  - Intent, powierzchnie testów: każdy krok ma test; test całej drogi wymaga aplikacji.
- Następny przegląd: **tak** (`followup_review_recommended: true`), bo poprawiłem trzy wpisy `medium`. Ryzyko niesprawdzone: przeszukiwanie z prawdziwym nieosiągalnym udziałem albo dyskiem w `PATH` sprawdza tylko zaślepka sprawdzenia pliku (`NativeExeTests`).

**Weryfikacja:** wszystkie komendy w `## Verification` przeszły na końcowym kodzie; bramka `GATE PASS`.

**Ryzyka, które zostają:**
- Żaden test nie łączy w `CompositionRoot` portu z prawdziwym `NativeExe.Find` i szukaniem Edge; pilnuje tego test tekstu źródła.
- Punkty żywe czekają na akceptację na UM760.
- Linia typu bez hosta zostaje po polsku także w `en` (decyzja planu).

## Independent review

`2026-12-25 (auto)`, `bmad-review` (pełny), ran on ALDER (`B760 Pro RS/D4`). Zakres: `dd67299a..eec3c1c0`. Soczewki: adversarial (15 znalezisk), edge-case-hunter (10), verification-gap (3). Soczewki redakcyjne nie dotyczą diffu kodu.

**Wynik:** 28 znalezisk: 10 patch, 2 defer, 16 reject. Dwa znaleziska „patch” to błędy produktu: `exe` w cudzysłowie albo ze spacją na brzegu (`medium`, łamało INV-7) i zły wpis w `PATH` (`low`).

**Patch:**
- `medium` (Edge 8, Edge 9) `exe` ze spacjami na brzegach albo w cudzysłowie dawał stałe „Niedostępne”, choć dziś startuje. Sonda: `Process.Start` uruchamia ` where.exe`, `where.exe ` i `"where.exe"`. `NativeExe.Find` zdejmuje teraz spacje i cudzysłów.
- `low` (Adversarial 1, część) Wpis w `PATH` z niedozwolonym znakiem daje błąd 123, a `IsFile` liczył go jako „nie wiadomo”. Brak programu podanego gołą nazwą był wtedy niewidoczny. Błąd 123 znaczy teraz „nie ma pliku”.
- `low` (Adversarial 10) Wyjście z aplikacji czekało do 5 s na sprawdzenie, którego wyniku nikt nie potrzebuje. Limit to teraz 500 ms.
- `low` (Adversarial 14) AD-14 dalej mówił, że zwykłe zamknięcie Plexa daje `Failed`. Zdanie jest poprawione.
- `low` (Adversarial 15) Komentarz `OnAppWindowAttached` nie znał adopcji z `Unavailable` z powodem.
- `low` (Gap 1, Adversarial 12) Żaden test nie sprawdzał prawdziwego błędu udziału. Nowy przypadek używa udziału, którego nie ma na `localhost`.
- `low` (Gap 2) Test sprawdza teraz całą listę folderów i jej kolejność.
- `low` (Gap 3) Nowy test zamyka port w czasie sprawdzenia, które nie odpowiada.

**Defer:**
- `low` (Adversarial 1, reszta; Edge 1; Edge 10) Nieosiągalny udział w `PATH` i brak programu podanego gołą nazwą: powód tylko miga po OK. Reguła „nie wiadomo znaczy obecny” jest w kontrakcie intencji, a naprawa zmienia kontrakt `AvailabilityRead`: `DW-NEW-2.5-1`. Adversarial 1 liczę raz, w patch.

**Reject:**
- Adversarial 2 (host szuka procesu po niepewnej ścieżce): dzieje się tylko bez pewnego pliku, a wtedy start też nie uruchamia programu, więc drugiej instancji nie ma.
- Adversarial 3, Edge 7 (`chrome` bez Edge): AD-31 daje `edgeMissing` każdemu `web`, a bilet każe iść za AD-31.
- Adversarial 4, Edge 6 (jeden wolny odczyt opóźnia cały wynik): nieznany host odpowiada błędem po 2,7 s (pomiar), a stany do tego czasu się nie zmieniają.
- Adversarial 5, Edge 2 (wyszukiwanie zużywa czas startu): dotyczy tylko `exe` bez pełnej ścieżki, którego nie ma we wcześniejszych folderach. `CreateProcess` przeszukuje te same foldery.
- Adversarial 6, Edge 5 (stary wynik po nieudanym starcie): nieudany start zawsze prosi o nowe sprawdzenie, więc stan poprawia się sam.
- Adversarial 7 (OK nie prosi o sprawdzenie): E02-REQ-19 mówi, że OK nic nie robi.
- Adversarial 8 (`Failed` bez `RootPid` może mieć proces): host `native` zabija drzewo po nieudanym starcie, a przypadek przeglądarki wymaga nieudanego startu i zniknięcia Edge naraz.
- Adversarial 9 (linia bez hosta po polsku): E02-REQ-19 mówi „jak dziś”, a produkcja ma hosta dla każdego typu.
- Adversarial 11 (brak testu z prawdziwym `CreateProcess`): niezależna sonda potwierdziła regułę. `sub\zzsub.exe` i `sub\zzsub` startują przez `PATH`; goła nazwa bez rozszerzenia nie pasuje do pliku bez rozszerzenia (kod 2). Różnica jest tylko dla `.\sub\zzsub.exe`: `CreateProcess` nie szuka go w `PATH`. Kafelek nie ma wtedy chipa przed OK, a program i tak nie działał.
- Adversarial 13 (okablowanie sprawdza tylko tekst źródła): typy konstruktora pilnują argumentów, a `CompositionRoot` startuje całą aplikację. Port z prawdziwym `NativeExe.Find` i prawdziwym plikiem ma test w `AvailabilityPortTests`.
- Edge 3 (późny `ClientNotFound` po terminie `Starting`): wymaga startu dłuższego niż termin i braku pliku naraz. Kafelek zostaje w `Failed` jak przed zmianą.
- Edge 4 (proces startowy kończy się kodem 0, a okno ma jego dziecko): host już wcześniej śledził tylko proces główny i dawał `Failed`; E02-REQ-18 mówi o kodzie 0 tego procesu.

**Porażka przed poprawką:** `dotnet test tests/MediaStation.App.Tests --filter "(FullyQualifiedName~NativeExe|FullyQualifiedName~AvailabilityPort)&Category!=Desktop"`, kod 2, 10 s, 29 testów, 5 czerwonych na asercji (`Spaces_and_quotes_around_the_value_are_not_part_of_the_name` cztery razy, `Only_a_missing_file_or_a_folder_says_that_there_is_no_file`), log `2.5-review-red.log`. Po poprawce: 29/29, log `2.5-review-green.log`.

**Weryfikacja po poprawkach**, ALDER (`B760 Pro RS/D4`), commit `e36aa07c` (kod z `056326c0`), logi w `%TEMP%\mediastation-briefs\`:

| Komenda | Kod | Czas | Ostatnia linia | Log |
|---|---|---|---|---|
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.5` | 0 | 2192 s | `GATE PASS` | `2.5-review-gate-1.log` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` | 0 | 330 s | `SELFTEST PASS (55 cases)` | `2.5-review-test-1.log` |
| `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` | 0 | 349 s | `SELFTEST PASS (55 cases)` | `2.5-review-test-2.log` |

`verify` biletu przeszedł w krokach bramki, każdy raz:
- testy .NET bez `Desktop`: `DOTNET passed=7307 failed=0 skipped=0`;
- `npm test`: 2703, 0 czerwonych; `npm run test:edge`: 163, 0 czerwonych.

Czerwonych testów nie ma. Punkty żywe: `not-applicable`, powód `live checks off`.
