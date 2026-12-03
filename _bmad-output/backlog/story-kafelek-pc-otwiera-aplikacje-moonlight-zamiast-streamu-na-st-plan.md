---
title: 'Kafelek „PC” otwiera aplikację Moonlight zamiast streamu na stałym hoście'
type: feature
ticket: '30'
created: '2026-12-03'
status: built
baseline_revision: '41790c6d7e23d74d21802610c04a77d9a8c6e115'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: []
deferred:
  - summary: >-
      Czy Moonlight sam wynosi okno Qt na wierzch po końcu streamu, a MediaStation go nie zasłania (wymaganie „okno Moonlight zostaje na wierzchu”).
    evidence: |-
      Nic w diffie nie wynosi ani nie sprawdza okna Moonlight: Orchestrator przy zmianie okna nie wysyła komend okiennych (AD-15, „Kto wynosi okno”), a testy ćwiczą
      fałszywe okna, wiadomości i snapshot. Wynik zależy od zachowania Moonlighta i Windows; AD-15 („Ryzyka i nie zmierzone”) mówi o tym wprost i kieruje decyzję do
      Winstona (kierunek: `ActivateWindow` przy zmianie okna w `Foreground`). Rozstrzyga ją tylko żywy odbiór na UM760 (live checks są wyłączone).
    location: >-
      src/MediaStation.Core/Orchestrator/Orchestrator.Attach.cs (gałąź zmiany okna)
    severity: high (unverified)
  - summary: >-
      Kafelek w `Background` (po Home): gdy stream się kończy, Moonlight może pokazać okno Qt nad shellem, a Orchestrator go nie zminimalizuje.
    evidence: |-
      Zmiana okna w `Background` zmienia tylko `Hwnd` i zbiór okien zarządzanych, bez `MinimizeWindow` (AD-15: MediaStation nie wynosi ani nie chowa okna przy
      zmianie okna; foreground ocenia się po `rootPid`). Czy Moonlight w ogóle pokazuje okno Qt w tym stanie i jak bramka foreground to potraktuje, rozstrzyga
      tylko odbiór na UM760 (Home nad listą hostów i powrót).
    location: >-
      src/MediaStation.Core/Orchestrator/Orchestrator.Attach.cs (gałąź zmiany okna, `Background`)
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** Kafelek „PC” uruchamia `Moonlight.exe stream <host> <app>`. Po zamknięciu streamu skrótem Moonlight proces kończy się albo znika z wierzchu, a połączenie z hostem można zakończyć tylko w oknie Moonlight, którego nie widać. Użytkownik chce (2026-12-03), żeby kafelek otwierał samą aplikację Moonlight.

**Approach:** Wpis `moonlight` bez `host` i `app` to tryb aplikacji (AD-11): host uruchamia `Moonlight.exe` bez argumentów, wybiera okno regułą „SDL, inaczej główne okno Qt” i raportuje zmianę okna (AD-15), zatrzymuje klienta bez `quit` (AD-10). `ProcessExited` dostaje `exitCode`, a kod 0 w trybie aplikacji daje `NotRunning`, a nie `Failed` (AD-10, EXPERIENCE). Wpis z `host` i `app` działa jak dziś.

## Boundaries & Constraints

**Always:**
- AD-5, AD-10, AD-11 i AD-15 (commit 79b6ecb) oraz EXPERIENCE (commit 20ffd1d) wiążą, także tam, gdzie dodają coś do kryteriów biletu: `exitCode`, najwyżej jeden wpis w trybie aplikacji, obserwacja okna (decyzja Backlog Lead, 2026-12-03 (auto)).
- Tryb strumieniowy (wpis z `host` i `app`) zostaje bez zmian: argumenty startu, stop przez `quit <host>`, adopcja (`IsStreamOf`), okno tylko `SDL_app`, powód `noStreamWindow`, `ProcessExited` bez `exitCode`.
- Istniejące testy `MoonlightCliTests`, `MoonlightHostTests`, `MoonlightQuitLoopTests`, `MoonlightFailedStartLoopTests`, `NativeAppHostTests`, `HostSessionRaceTests` i `ConfigValidationTests` przechodzą bez zmiany asercji (kryterium 5 biletu). Wyjątek: test kopert opisany w zadaniu 8.
- `NativeAppHost` zachowuje się jak dziś: każdy nowy hook bazy ma domyślne zachowanie równe dzisiejszemu.
- Host raportuje fakty i nigdy nie wynosi okna (AD-14, AD-15). Żaden wyjątek nie przechodzi przez port (AD-4).
- Nowe wpisy logu są `info`. Żadnego nowego `warn` w plikach Moonlight (`HostSessionRaceTests:127` przypina listę nazw `warn`).
- Komunikaty błędów configu po polsku, jak istniejące; komentarze i nazwy w kodzie po angielsku.

**Never:**
- Nie zmieniaj architektury, UX ani speców. Pytanie do nich: `Status: blocked` z pytaniem w `Open`.
- Bez wyboru hosta i aplikacji w UI MediaStation, bez `quit` z hostem odczytanym skądkolwiek, bez zmiany pliku ustawień Moonlight, bez `--display-mode` i `--mute-on-focus-loss` w trybie aplikacji.
- Bez `ActivateWindow` ani innej komendy okiennej przy zmianie okna aplikacji (AD-15, „Odrzucone”).
- Bez nowego pakietu walidatora JSON Schema.
- Nie dotykaj `.nimbalyst/trackers/*` ani innych plików w `_bmad-output/backlog/`.
- Bez live checków, bez uruchamiania aplikacji i Edge, bez testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenariusz | Wejście / stan | Oczekiwany wynik | Obsługa błędu |
|---|---|---|---|
| Wpis trybu aplikacji | `moonlight` bez `host` i `app` (albo oba `null`) | Brak błędów; `MoonlightApp.IsAppMode == true` | — |
| Jedno pole | tylko `host` albo tylko `app` | Jeden błąd na ścieżce brakującego pola (`$.apps[i].app` / `$.apps[i].host`), komunikat nazywa oba pola | Config nie ładuje się |
| Puste pole | `host: ""` / `"  "` przy drugim polu obecnym | Błąd „… nie może być pusty” na ścieżce pola, jak dziś | Config nie ładuje się |
| Drugi wpis trybu aplikacji | dwa wpisy `moonlight` bez `host` i `app` | Błąd na `$.apps[i]` drugiego, komunikat nazywa `id` pierwszego | Config nie ładuje się |
| Start trybu aplikacji | OK na kafelku | Proces bez argumentów, katalog roboczy = folder exe, bez `MEDIASTATION_*`; `AppWindowAttached` z oknem Qt | — |
| Start: oba okna | drzewo ma widoczne okno Qt i `SDL_app` | Wybrane `SDL_app` | — |
| Start bez okna | brak okna Qt i SDL w `WindowTimeout` | `CommandFailed{WindowNotFound}`, `moonlightStartFailed {reason: windowTimeout, failedStage: noWindow}`, drzewo zabite | — |
| Zmiana okna | wybór reguły ≠ `session.Hwnd` w 2 odczytach z rzędu | Nowy `AppWindowAttached` z tym samym `rootPid` i `adopted` | Brak wyboru: nic |
| Zmiana okna w Core | `AppWindowAttached` w `Foreground`/`Background`, ten sam `rootPid`, inny `hwnd` | `Hwnd` zmienione, `SetManagedWindows`; bez zmiany stanu, `transitionId`, komend okiennych zmieniających okno i dźwięku | Inny `rootPid` albo ten sam `hwnd`: nic |
| Stop trybu aplikacji | `StopApp` | Bez `quit`; `WM_CLOSE` do głównego okna Qt (także ukrytego), bez niego do `session.Hwnd`; 5 s, potem zabicie drzewa | Najwyżej ok. 10 s |
| Koniec procesu, kod 0 | tryb aplikacji, `Foreground` | `NotRunning`, `ForgetProcessTree`, `ShowShell`, routing `shell`, `focusRequest` na kafelek, `appStateChanged` `info` | — |
| Koniec procesu, kod 0 w tle | tryb aplikacji, `Background` | `NotRunning`, `ForgetProcessTree`, bez `ShowShell` | — |
| Koniec procesu, inny kod / `null` | tryb aplikacji, `Foreground`/`Background` | `Failed` jak dziś | — |
| Koniec procesu w trybie strumieniowym | dowolny kod | `Failed` jak dziś (`exitCode` `null`) | — |
| Adopcja trybu aplikacji | żywy `Moonlight.exe` bez argumentów z oknem reguły | `AppWindowAttached{adopted: true}` | Bez okna: `moonlightAdoptionSkipped {reason: noWindow}` |
| Klient z argumentami | `stream …` / `quit …` przy wpisie trybu aplikacji | Nie jest adoptowany | — |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Config/AppsConfig.cs:66-79` -- rekord `MoonlightApp(…, string Host, string App)`. Zmiana na `string? Host = null, string? App = null` (ostatnie parametry; `ContractJson.ReadOptions` z `RespectNullableAnnotations` i `RespectRequiredConstructorParameters` daje wtedy pole opcjonalne, a `null` przyjmuje). Własność trybu `IsAppMode` z `[JsonIgnore]`, bo rekordy mają tylko pola pliku.
- `src/MediaStation.Core/Config/ConfigValidation.cs:302-315` -- dzisiejsza reguła `host`/`app` (`IsNullOrWhiteSpace` → „host nie może być pusty”). `CheckApps` `:251-344` ma wzór reguły między wpisami (`ids`, `ports` przed pętlą; komunikat „id … jest już użyte w …”). Ścieżki: `JsonErrorPath.Index`, `JsonErrorPath.Property`; nazwy pól w `Quote(v)` → `„v”`.
- `src/MediaStation.Core/Contracts/ContractJson.cs:137-209` -- `ExportSchema`, lambda `TransformSchemaNode` `:142-199`; tu gałąź `dependentRequired` dla `typeof(MoonlightApp)`. Schematy nie są w repo (`web/contracts/schema/` w `.gitignore`); eksport robi test `SchemaExportTests` (`Category=SchemaExport`) i `npm run contracts`.
- `src/MediaStation.Core/Contracts/Messages.cs:111` -- `ProcessExited(string AppId)`; dodaj `int? ExitCode = null`. `MessageTypes.cs:58` rejestruje typ. `DefaultIgnoreCondition = Never`, więc koperta niesie `"exitCode":null` (precedens `clipHwnd:null`).
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs:372-449` -- `Describe` i `AppState`; dodaj flagę trybu aplikacji Moonlight. Orchestrator nie trzyma `AppEntry`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Failures.cs:41-77` -- `OnProcessExited`; `EnterFailed` `:114-168` to wzór kolejności (Hwnd null, stan, `LowerAdoptionWindow`, `DropPendingStarts/Stops`, `ForgetRule`, przy `Foreground`: `NextTransitionId`, `ShowShell`, `Route(Shell)`, `_focus = new FocusRequest(...)`, potem `CancelStartTimeout`, okno adopcji, `DropClose`).
- `src/MediaStation.Core/Orchestrator/Orchestrator.Attach.cs:23-45` -- `OnAppWindowAttached`; stany inne niż `NotRunning`, `Failed`, `Starting` dają dziś `None`. Tu gałąź zmiany okna.
- `src/MediaStation.Core/Orchestrator/Orchestrator.ManagedWindows.cs:19-45` -- `WithManagedWindows` sam dodaje `SetManagedWindows`, gdy zbiór `(Hwnd, RootPid)` się zmieni. `Orchestrator.Foreground.cs:90-141` może wtedy wysłać `ReportForeground` (reguła „Kiedy nie oceniać” AD-15). `ForegroundOwnerResolver.cs:66` rozpoznaje aplikację po `RootPid == pid`, więc oba okna procesu to ta sama aplikacja.
- `src/MediaStation.Core/Orchestrator/OrchestratorLoop.cs:154-186` -- poziom `appStateChanged`: `warn` tylko dla `Failed`. Bez zmian.
- `src/MediaStation.App/Hosts/ProcessAppHost.cs` -- baza hostów Moonlight i Native. `FindWindow` `:188` (klasa `WindowClass`, bez hooka), `FindStartedWindow` `:268-284`, `ReportStarted` `:287-295`, `TryAdopt` `:304-356` (wybór okna `:320`), `CloseAndKillAsync` `:251-261` (`WM_CLOSE` zawsze do `session.Hwnd`), `WatchExit` `:440-477` (post `ProcessExited` pod `_gate` `:469`), stop bez sesji `:594-599`. Jedna blokada `_gate`; `_post` tylko kolejkuje.
- `src/MediaStation.App/Hosts/HostSession.cs` -- `Process`, `Adopted`, `Hwnd`, `Stopping`, `StopRequested`, `ExitReported`.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` -- `Session` `:123-130` (dodaj flagę trybu), `ProbeCore` `:145-166`, `StartCoreAsync` `:168-272` (`BuildLaunch` `:194`), `TryAdopt` `:281-286`, `OnAdoptionSkipped` `:288-297` (mapuje `noWindow` → `noStreamWindow`), `TimeoutDiagnostics` `:303-323`, `StopSessionWithQuitAsync` `:334-445`, `FailWith` `:604-630`. Po zmianie typu pól `:194`, `:198`, `:284`, `:285` nie kompilują się (`TreatWarningsAsErrors`).
- `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` -- czyste funkcje: `BuildArguments` `:215`, `BuildLaunch` `:231`, `BuildQuitLaunch` `:248`, `SplitCommandLine` `:289`, `IsStreamOf` `:372`, `AdoptionRoots` `:385`, `ClassifyStage` `:66`, stałe etapów `:25-28`. Nie zmieniaj ich sygnatur ani zachowania dla trybu strumieniowego.
- `src/MediaStation.App/Platform/Window/WindowTreePicker.cs` -- `Pick` `:19-39` (dokładna klasa, tylko widoczne bez właściciela), `FindInTree` `:45-52`, `Descendants` `:55-91`. `WindowInfo(long Hwnd, int Pid, string ClassName, bool Visible, bool HasOwner)`.
- `src/MediaStation.App/Hosts/HostProcess.cs:7-23` -- `IHostProcess.ExitCode` (`int?`, `null` gdy żyje albo nieczytelny); `SystemHostProcess.cs:58-71`.
- `src/MediaStation.App/Hosts/HostTimes.cs` -- `Poll` 100 ms, `GracefulClose` 5 s, `KillExit` 5 s.
- `src/MediaStation.App/CompositionRoot.cs:666-690` -- słownik `OfType<MoonlightApp>()`; bez zmian.
- `tools/samples/config/apps.json` -- wpis `moonlight-pc` z `host: desktop`, `app: Desktop`. Skrypty `tools/` czytają z sampla tylko wpis `native`.
- Testy (wszystkie w `tests/MediaStation.Core.Tests`, bez cechy `Desktop`): `ConfigValidationTests.cs` (stała `Moonlight` `:22`, helpery `:37-67`, puste pola `:786-812`, `null` `:548-562`, sample `:195-215` oczekuje 3 wpisów, schemat `:1500-1534`), `MoonlightCliTests.cs`, `MoonlightHostTests.cs` (`Rig` `:1691-2239` ze stałym słownikiem `Pc("alder","Desktop")` `:1712`; `FakeProcess.ExitCodeValue` domyślnie 0; `FakeWindows.Hide` zmienia tylko `IsVisible`, a `EnumerateTopLevel` oddaje flagę z `Add`), `OrchestratorFailureTests.cs:53-136`, `OrchestratorAttachTests.cs:215-249`, `OrchestratorTestSupport.cs` (`StartedWith`, `Foreground` daje `rootPid` 4321, `Background`, `AssertManaged`, `StateOf`), `CoreMessageContractTests.cs:367-377` (dokładna koperta `processExited`) i `:1465` (wymagane pola schematu tylko `appId`), `MoonlightQuitLoopTests.cs:137-159` (wzór testu pętli z prawdziwym hostem).

## Tasks & Acceptance

**Execution:**

Faza czerwona (kryterium 7 biletu: nowe testy kryteriów 1, 2 i 4 padają asercją, nie kompilacją):

- [ ] `src/MediaStation.Core/Config/AppsConfig.cs` -- stub kształtu: `string? Host = null, string? App = null`, `[JsonIgnore] public bool IsAppMode => Host is null && App is null;`. Walidacja zostaje stara. -- testy kompilują się na starej logice.
- [ ] `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` -- stub: `BuildLaunch(string exe, MoonlightApp app, IEnumerable<string> env)` daje stare argumenty strumienia (`app.Host ?? ""`, `app.App ?? ""`, bez walidacji); `BuildQuitLaunch(string exe, MoonlightApp app, IEnumerable<string> env)` zwraca `MoonlightLaunch?` i zawsze daje `quit <host ?? "">`. `MoonlightHost.cs:194`, `:198`, `:284-285` wołają nowe przeciążenia albo `!`, żeby się kompilowało. -- stara logika w nowym kształcie.
- [ ] `tests/MediaStation.Core.Tests/ConfigValidationTests.cs`, `MoonlightCliTests.cs`, `MoonlightHostTests.cs` -- nowe testy czerwone: `Moonlight_entry_without_host_and_app_is_app_mode` (brak błędów, `IsAppMode`), `App_mode_launch_has_no_arguments` (`Args` puste, katalog roboczy i `EnvironmentToRemove` jak w `BuildLaunch` strumienia), `App_mode_has_no_quit_launch` (`BuildQuitLaunch` daje `null`), `App_mode_start_runs_the_client_without_arguments_and_attaches_the_qt_window`, `App_mode_stop_closes_the_qt_window_without_quit` (brak `QuitStarts`, `WM_CLOSE` do okna Qt). `Rig` dostaje przeciążenie z wpisem (domyślnie dzisiejszy `Pc("alder","Desktop")`). -- dowód czerwieni.
- [ ] `_bmad-output/backlog/story-kafelek-pc-otwiera-aplikacje-moonlight-zamiast-streamu-na-st-plan.md` -- bieg czerwony: `dotnet build -c Release`, potem raz `dotnet test --filter "Category!=Desktop"` z logiem w ścieżce z briefu etapu; w `## Implementation Notes` zapisz commit, kod wyjścia, nazwy czerwonych testów i komunikat asercji każdego. Czerwone mają być tylko te pięć testów; inne czerwone to stan bazy do zapisania. -- dowód kryterium 7.

Faza zielona:

- [ ] `src/MediaStation.Core/Config/ConfigValidation.cs` -- reguła `moonlight` według macierzy: oba `null` to tryb aplikacji; jedno `null` to błąd na ścieżce brakującego pola z komunikatem z oboma polami (np. „„host” i „app” muszą być oba albo żadne”); pusty lub biały to dzisiejszy błąd; drugi wpis trybu aplikacji to błąd na `$.apps[i]` z `id` pierwszego (wzór `ids`). -- AD-11.
- [ ] `src/MediaStation.Core/Contracts/ContractJson.cs` -- w `TransformSchemaNode` dla `MoonlightApp`: `dependentRequired: { host: ["app"], app: ["host"] }`; `host` i `app` poza `required`; `isAppMode` nie trafia do schematu. -- AD-11.
- [ ] `src/MediaStation.Core/Contracts/Messages.cs` -- `ProcessExited(string AppId, int? ExitCode = null)` z komentarzem XML (AD-10). -- fakt hosta.
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.cs`, `Orchestrator.Failures.cs`, `Orchestrator.Attach.cs` -- (a) `Describe`/`AppState` niosą flagę trybu aplikacji Moonlight; (b) `OnProcessExited`: flaga, `ExitCode == 0`, stan `Foreground` lub `Background` → nowa metoda wejścia w `NotRunning` w kolejności `EnterFailed` (bez `LateWindowExpected`), z `ShowShell`, routingiem `shell` i `focusRequest` tylko z `Foreground`; inne przypadki bez zmian; (c) `OnAppWindowAttached`: `Foreground` lub `Background`, ten sam `RootPid`, inny `Hwnd` → tylko `app.Hwnd = attached.Hwnd` i wynik bez komend (`SetManagedWindows` dokłada `WithManagedWindows`); ten sam `hwnd` albo inny `rootPid` → `None`. -- AD-10, AD-15.
- [ ] `src/MediaStation.App/Hosts/ProcessAppHost.cs` -- hooki z domyślnym dzisiejszym zachowaniem: wybór okna (`protected virtual`, kluczowany `appId` albo sesją; domyślnie `FindInTree(..., WindowClass)`) używany przez `FindWindow`, `FindStartedWindow`, `ProbeOwnSession`, `ReportAdoptedSession` i `TryAdopt`; cel `WM_CLOSE` w `CloseAndKillAsync` (domyślnie `session.Hwnd`); kod wyjścia do `ProcessExited` w `WatchExit` (domyślnie `null`; wpis `processExited` dostaje pole `exitCode` tylko przy wartości); hook po rejestracji sesji z obserwatorem wyjścia (domyślnie nic), wołany raz na sesję (start i adopcja). -- Native bez zmian.
- [ ] `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` -- prawdziwe funkcje: `BuildLaunch(exe, app, env)` (tryb aplikacji: `Args` puste; strumień: dzisiejsze `BuildLaunch(exe, host, app, env)`); `BuildQuitLaunch(exe, app, env)` (`null` w trybie aplikacji); `IsQtMainWindowClass(string)` (`StartsWith("Qt")` i `EndsWith("QWindowIcon")`, ordinal); `PickAppWindow(windows, tree)` (widoczne bez właściciela w drzewie: najpierw `SDL_app`, potem główne okno Qt, inaczej `null`); `FindQtMainWindow(windows, tree)` (bez właściciela, widoczne albo nie, widoczne pierwsze); `IsAppModeCommandLine(string?)` (`SplitCommandLine` daje 1 token); `AppModeAdoptionRoots(processes, parents, exe)`; stała `StageNoWindow = "noWindow"`. -- czyste decyzje.
- [ ] `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` -- sesja z flagą trybu; w trybie aplikacji: start przez `BuildLaunch(exe, app, env)`, wybór okna `PickAppWindow`, porażka `windowTimeout` z `failedStage: noWindow` (bez `ClassifyStage`); adopcja przez `AppModeAdoptionRoots` i tę samą regułę okna, powód pominięcia `noWindow` (strumień dalej `noStreamWindow`); obserwator okna co `HostTimes.Poll` na zadaniu w tle (patrz Design Notes); stop: `MarkStopping` i `CloseAndKillAsync` z celem `FindQtMainWindow` (bez niego `session.Hwnd`), wpis stopu z polem `closeTarget` (`qt` albo `session`); `ExitCode` procesu w `ProcessExited` tylko w trybie aplikacji. Tryb strumieniowy bez zmian. -- AD-5, AD-10, AD-15.
- [ ] `tools/samples/config/apps.json` -- wpis `moonlight-pc` („PC”) bez `host` i `app`. -- kryterium 6.
- [ ] `tests/MediaStation.Core.Tests/ConfigValidationTests.cs` -- jedno pole (oba warianty, ścieżka i komunikat), `null` w obu polach, puste pole przy drugim obecnym, drugi wpis trybu aplikacji; schemat: `host`/`app` poza `required` i `dependentRequired` jak wyżej; sample: wpis `moonlight-pc` ma `IsAppMode`. -- macierz.
- [ ] `tests/MediaStation.Core.Tests/CoreMessageContractTests.cs` -- jedyna zmiana asercji: oczekiwana koperta `:367-377` dostaje `"exitCode":null`; nowy przypadek z `ExitCode: 0` (`"exitCode":0`). -- nowe pole kontraktu (AD-10, AD-16). Decyzja niżej.
- [ ] `tests/MediaStation.Core.Tests/Orchestrator*Tests.cs` (nowy plik `OrchestratorMoonlightAppModeTests.cs`) -- kod 0 z `Foreground` (komendy i `FocusRequest` jak `OrchestratorFailureTests:93-136`, stan `NotRunning`), kod 0 z `Background` (tylko `ForgetProcessTree` i `SetManagedWindows`), kod 1 i `null` → `Failed`, kod 0 w trybie strumieniowym → `Failed`, zmiana okna w `Foreground` i `Background` (tylko `SetManagedWindows`, ewentualnie `ReportForeground`; bez `ActivateWindow`, `MinimizeWindow`, `ShowShell`, `Mute*`/`Unmute*`; stan i snapshot bez zmian), ten sam `hwnd` → brak wyniku, inny `rootPid` → brak wyniku, powrót z tła po zmianie okna daje `ActivateWindow` z nowym `hwnd`. -- AD-10, AD-15.
- [ ] `tests/MediaStation.Core.Tests/MoonlightCliTests.cs`, `MoonlightHostTests.cs` -- reguła okna (SDL przed Qt, inne okna Qt i okna z właścicielem pominięte, brak wyboru); start z dwoma oknami daje SDL; brak okna → `WindowNotFound`, `failedStage: noWindow`, `KillCalls == 1`; obserwator: zmiana po 2 odczytach daje jeden `AppWindowAttached` z tym samym `rootPid`/`adopted`, jeden odczyt nie daje nic, brak wyboru nie daje nic, po `Stop` i po wyjściu procesu nic; stop z ukrytym oknem Qt i widocznym SDL: `WM_CLOSE` do Qt; stop bez okna Qt: `WM_CLOSE` do `session.Hwnd`; wyjście procesu z kodem 0 i 3 → `ProcessExited(AppId, 0)` i `(AppId, 3)`; adopcja: klient bez argumentów z oknem przyjęty (`adopted: true`), klient `stream …` przy wpisie trybu aplikacji pominięty, klient bez okna → `moonlightAdoptionSkipped {reason: noWindow}`, wpis strumieniowy nie adoptuje klienta bez argumentów; start przejmuje żywego klienta bez argumentów zamiast drugiego procesu. Do ukrytego okna Qt dodaj okno z `Visible: false` w `Add` albo popraw fake tak, żeby `Hide` działał też w `EnumerateTopLevel`. -- macierz.
- [ ] `tests/MediaStation.Core.Tests/MoonlightAppModeLoopTests.cs` -- test pętli na wzór `MoonlightQuitLoopTests` (prawdziwy host, `CommandRouter`, `OrchestratorLoop`): start trybu aplikacji, potem klient kończy się z kodem 0 → kafelek `NotRunning` w snapshocie, brak `warn` w logu; z kodem 1 → `Failed`. -- powierzchnia zewnętrzna (snapshot shella).

**Acceptance Criteria:**
- Given `apps.json` z wpisem `moonlight` bez `host` i `app`, when walidacja go czyta, then wynik nie ma błędów, a wpis jest w trybie aplikacji; wpis z jednym polem, z pustym polem albo drugi wpis trybu aplikacji daje błąd ze ścieżką i komunikatem z macierzy.
- Given kafelek w trybie aplikacji, when MediaStation go startuje, then host uruchamia `Moonlight.exe` bez argumentów, z katalogiem roboczym i środowiskiem jak w trybie strumieniowym, a start kończy się `AppWindowAttached` z oknem Qt; bez okna w limicie: `CommandFailed{WindowNotFound}` z `failedStage: noWindow`.
- Given kafelek w trybie aplikacji ze streamem w toku, when okno SDL znika, a proces żyje, then host raportuje okno Qt jako nowe `AppWindowAttached`, a Orchestrator zostawia stan aplikacji i nie pokazuje shella.
- Given kafelek w trybie aplikacji, when MediaStation go zamyka, then nie powstaje proces `Moonlight.exe quit …`, `WM_CLOSE` idzie do głównego okna Qt, a po 5 s host zabija drzewo; całość mieści się w `settings.stoppingTimeout`.
- Given kafelek w trybie aplikacji na pierwszym planie, when klient kończy się z kodem 0, then kafelek jest `NotRunning` bez `warn`, a na wierzchu jest ekran główny z fokusem na kafelku; z innym kodem kafelek jest `Failed`.
- Given wpis z `host` i `app`, when MediaStation go startuje i zamyka, then argumenty to `stream <host> <app> --display-mode borderless --mute-on-focus-loss`, a stop to `quit <host>`; wszystkie istniejące testy Moonlight, Native i configu przechodzą bez zmiany asercji.
- Given sample `tools/samples/config/apps.json` i schemat `apps-config`, when biegną testy configu i schematu, then sample ma kafelek „PC” bez `host` i `app` i przechodzi walidację, a schemat ma oba pola opcjonalne i `dependentRequired`.
- Given baza z samym stubem kształtu, when biegnie `dotnet test --filter "Category!=Desktop"`, then pięć nowych testów fazy czerwonej pada asercją z komunikatem, a po fazie zielonej wszystkie testy przechodzą.

## Implementation Notes

Maszyna: ALDER (płyta B760 Pro RS/D4), Windows 11 Home; bieg 2026-12-03. Baza: `41790c6d7e23d74d21802610c04a77d9a8c6e115` (sprawdzona `git merge-base --is-ancestor`, kod 0).

**Faza czerwona** (commit `8421f1c86fd4cc24fc5b0a00dc6c361e6235fec1`: stub kształtu `MoonlightApp` z opcjonalnymi `host` i `app` i `IsAppMode`, stub `MoonlightCli.BuildLaunch(exe, app, env)` i `BuildQuitLaunch(exe, app, env)` ze starą logiką, pięć nowych testów):
- `dotnet build -c Release` -- kod 0, na `8421f1c`.
- `dotnet test -c Release --filter "Category!=Desktop"` -- kod 2, na `8421f1c`, log `%TEMP%\mediastation-briefs\backlog-30-dev-test-1.log` (5987 testów: 5982 zielone, 5 czerwonych; projekt `MediaStation.App.Tests` zielony). Czerwone są dokładnie te pięć, każdy z asercją:
  - `ConfigValidationTests.Moonlight_entry_without_host_and_app_is_app_mode` -- `Assert.Empty() Failure: Collection was not empty`; błędy: `$.apps[1].host` „host nie może być pusty”, `$.apps[1].app` „app nie może być pusty”.
  - `MoonlightCliTests.App_mode_launch_has_no_arguments` -- `Assert.Empty() Failure: Collection was not empty`, `["stream", "", "", "--display-mode", "borderless", ···]`.
  - `MoonlightCliTests.App_mode_has_no_quit_launch` -- `Assert.Null() Failure: Value is not null` (`MoonlightLaunch { Exe = C:\M\Moonlight.exe, … }`).
  - `MoonlightHostTests.App_mode_start_runs_the_client_without_arguments_and_attaches_the_qt_window` -- `Assert.Empty() Failure: Collection was not empty`, `["stream", "", "", "--display-mode", "borderless", ···]`.
  - `MoonlightHostTests.App_mode_stop_closes_the_qt_window_without_quit` -- `Expected 4 facts, got: AppWindowAttached…, CommandCompleted 1` (`Assert.Fail` z `Rig.WaitPosted`): na starej logice host zamyka okno SDL (`WM_CLOSE` do 502, nie do okna Qt 501), więc proces nie kończy się i stop nie kończy się w teście. To asercja z komunikatem, nie błąd kompilacji.

**Faza zielona** (commit `6796c90214f6b2032936e271c365876dd848dfb1`; po przeglądzie łatki w `e524450967687e4405683762ccdff88881a8527f`):
- `dotnet build -c Release` -- kod 0 na `6796c90`, log `%TEMP%\mediastation-briefs\backlog-30-dev-build-2.log`; kod 0 na `e524450`, log `…-build-3.log`.
- `dotnet test -c Release --filter "Category!=Desktop"` -- kod 0 na `6796c90`: 6063 testów, wszystkie zielone (5987 z bazy czerwonej + 76 nowych), log `%TEMP%\mediastation-briefs\backlog-30-dev-test-2.log`. Po łatkach z przeglądu kod 0 na `e524450`: 6069 testów, wszystkie zielone, log `…-test-3.log`. Czerwone testy w obu biegach: brak.
- `cd web && npm ci && npm run contracts && npm run typecheck` -- kod 0 na `6796c90` (potem zmieniły się tylko `ProcessAppHost.cs`, `MoonlightHost.cs` i testy, bez kontraktów), log `%TEMP%\mediastation-briefs\backlog-30-dev-web.log`. `web/contracts/generated/process-exited.ts` ma `exitCode?: number | null`, `apps-config.ts` ma `host?: string | null` i `app?: string | null`.

**Zmiany (pliki):**
- `src/MediaStation.Core/Config/AppsConfig.cs` -- `MoonlightApp(…, string? Host = null, string? App = null)`, `[JsonIgnore] IsAppMode`.
- `src/MediaStation.Core/Config/ConfigValidation.cs` -- reguła `moonlight`: oba `null` to tryb aplikacji; jedno `null` to błąd na ścieżce brakującego pola, z komunikatem „„host” i „app” muszą być oba albo żadne (bez obu wpis otwiera aplikację Moonlight)”; pusty lub biały `host`/`app` bez zmian; drugi wpis trybu aplikacji to błąd na `$.apps[i]` z `id` pierwszego.
- `src/MediaStation.Core/Contracts/ContractJson.cs` -- `dependentRequired` (`host` → `app`, `app` → `host`) w schemacie `MoonlightApp`; `host` i `app` wypadają z `required` same (opcjonalne pola rekordu).
- `src/MediaStation.Core/Contracts/Messages.cs` -- `ProcessExited(string AppId, int? ExitCode = null)`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs`, `.Failures.cs`, `.Attach.cs` -- flaga `MoonlightAppMode`; `EnterNotRunning` (kod 0 w `Foreground`/`Background` trybu aplikacji); gałąź zmiany okna (ten sam `rootPid`, inny `hwnd`: tylko `Hwnd`).
- `src/MediaStation.App/Hosts/ProcessAppHost.cs` -- hooki z domyślnym dzisiejszym zachowaniem: `PickWindow(appId, windows, tree)`, `CloseTarget(session)`, `ExitCodeOf(session, process)`, `OnSessionWatched(appId, session, process)`; `TryReportWindowChange`; `FindWindow(appId, rootPid)` i `FindStartedWindow(appId, …)` dostały `appId`; wpis `processExited` ma `exitCode` tylko przy wartości.
- `src/MediaStation.App/Hosts/Native/NativeAppHost.cs` -- tylko nowy argument `FindStartedWindow(app.Id, …)`.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` -- `BuildLaunch(exe, app, env)`, `BuildQuitLaunch(exe, app, env)`, `IsQtMainWindowClass`, `PickAppWindow`, `FindQtMainWindow`, `IsAppModeCommandLine`, `AppModeAdoptionRoots`, `StageNoWindow`.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` -- sesja z `AppMode`; start, adopcja, stop i diagnostyka trybu aplikacji; obserwator okna (`ObserveWindowAsync`); wpisy `info`: `moonlightWindowChanged`, `moonlightWindowReadFailed`, pole `closeTarget` w `appStopped`.
- `tools/samples/config/apps.json` -- `moonlight-pc` bez `host` i `app`.
- Testy: `ConfigValidationTests`, `CoreMessageContractTests`, `MoonlightCliTests`, `MoonlightHostTests` (nowy konstruktor `Rig(…, entry)`, `FakeWindows.EnumerateCalls`, `OnNextEnumeration`), nowe pliki `OrchestratorMoonlightAppModeTests.cs` i `MoonlightAppModeLoopTests.cs`.

**Decyzje (2026-12-03 (auto)):**
- `ProcessAppHost.CloseTarget` i `closeTarget` w `appStopped` (`qt` | `session`): decyzja planu; start ponowny (`RegisterForStartAsync`) używa tego samego celu.
- Komunikat o drugim wpisie trybu aplikacji: „tylko jeden wpis moonlight może być w trybie aplikacji (bez host i app); „<id>” już nim jest”.
- Test `App_mode_stop_closes_the_qt_window_without_quit` na starej logice kończy się komunikatem `Expected 4 facts` z `Rig.WaitPosted` (asercja `Assert.Fail`), nie `Assert.Empty(QuitStarts)`: stary kod nie uruchamia `quit` (stub ma `Host == null`), więc zamyka okno SDL. Zostawiony bez zmiany, bo spełnia „pada asercją z komunikatem”.
- Gałąź zmiany okna w Orchestratorze jest ogólna (AD-15: „Reguła jest ogólna”), nie ograniczona do `MoonlightAppMode`; przegląd zgłosił to dwa razy, odrzucone, a zachowanie dla `web` i `native` przypięte testem.
- Bez zmian architektury, UX i specyfikacji; bez `.nimbalyst/trackers/*` i innych plików `_bmad-output/backlog/`.

**Audyt macierzy I/O (każdy wiersz ma test, który biegł i przeszedł w `…-test-2.log` i `…-test-3.log`):**
- Wpis trybu aplikacji, jedno pole, puste pole, drugi wpis: `ConfigValidationTests` (`Moonlight_entry_without_host_and_app_is_app_mode`, `Moonlight_with_only_one_of_host_and_app_is_rejected_on_the_missing_field`, `Moonlight_with_one_field_empty_and_the_other_absent_…`, `Moonlight_with_null_host_and_null_app_is_app_mode`, `A_second_moonlight_entry_in_app_mode_is_rejected_naming_the_first`, istniejące testy pustych pól).
- Start trybu aplikacji, oba okna, brak okna: `MoonlightHostTests.App_mode_start_*` (3 testy) i `MoonlightCliTests.App_mode_launch_has_no_arguments`.
- Zmiana okna (host): `App_mode_observer_*` (zmiana po 2 odczytach, 1 odczyt, brak wyboru, wyjątek odczytu, po stopie, po wyjściu, dwa wyścigi); (Core): `OrchestratorMoonlightAppModeTests.A_window_change_*`, `A_repeated_fact_*`, `A_fact_of_another_process_*`, `The_window_change_rule_applies_to_web_and_native_tiles_too`, `Returning_from_the_background_*`.
- Stop trybu aplikacji (do 10 s): `App_mode_stop_*` (4 testy), `App_mode_has_no_quit_launch`.
- Koniec procesu: kod 0 z `Foreground`/`Background`, inny kod i `null`, tryb strumieniowy, `Starting`, `Stopping`: `OrchestratorMoonlightAppModeTests`; host: `App_mode_exit_*`, `A_stream_tile_exit_reports_no_exit_code`; pętla: `MoonlightAppModeLoopTests` (3 testy).
- Adopcja trybu aplikacji i klient z argumentami: `App_mode_probe_*`, `A_stream_entry_does_not_adopt_a_client_with_no_arguments`, `App_mode_start_takes_over_a_live_client_*`, `MoonlightCliTests.App_mode_adoption_roots_*`.

## Plan Change Log

## Review Triage Log

### 2026-12-03 — Review pass
- verdicts: 29 findings — high 0, medium 1, low 14, false 11, maybe-false 3
- findings:
  - `[low]` `[reject]` Blind: obserwator odpytuje okna i drzewo procesów co 100 ms przez całe życie sesji — odpytywanie co `HostTimes.Poll` jest wymogiem AD-15 („Zmiana okna”); host robi to samo przy starcie; poprawka to zmiana architektury, a nie bezpośrednia korekta.
  - `[low]` `[reject]` Blind: gdy żadne okno nie spełnia reguły, `Hwnd` w Orchestratorze wskazuje zniszczone okno — AD-15 mówi wprost, że `ActivateWindow` do nieistniejącego okna daje `CommandFailed`, a następny fakt okna naprawia `Hwnd`; zmiana reguły należy do Winstona.
  - `[low]` `[reject]` Blind (i Edge): schemat z `dependentRequired` i walidacja Core różnią się na kluczu z wartością `null` (`{"host": null}` bez `app`) — AD-11 przepisuje właśnie `dependentRequired`, a `null` jako brak pola dotyczy walidacji Core; rozbieżność dotyczy tylko narzędzi schematu; poprawka (if/then) dodałaby złożoność.
  - `[false]` `[reject]` Blind: `"exitCode":null` w każdym `ProcessExited` bez zmian konsumentów i dokumentów — typy webowe wygenerowane na nowo i `typecheck` kod 0; architektura jest poza zakresem builda, a AD-10 i AD-16 opisują pole.
  - `[low]` `[patch]` Blind: brak testu, że `ProcessExited` z kodem w `Stopping` nie zmienia zamknięcia (kod wyjścia czyta tylko watcher, który w `Stopping` milczy) — dodano `An_exit_in_stopping_settles_the_stop_the_same_way_with_or_without_a_code` (kody 0 i 1).
  - `[low]` `[reject]` Blind: `EnterNotRunning` kopiuje kolejność `EnterFailed` — ryzyko rozjazdu jest tylko deweloperskie; wspólny helper to refaktoryzacja większa niż korekta, a plan wprost każe odwzorować kolejność `EnterFailed`.
  - `[low]` `[patch]` Blind: gałąź zmiany okna dotyczy każdego typu aplikacji i nie ma testów dla `web` i `native` — zachowanie jest zamierzone (AD-15), więc dodano `The_window_change_rule_applies_to_web_and_native_tiles_too`.
  - `[low]` `[reject]` Blind: testy z `Thread.Sleep(5)` i `Task.Delay(100)` przed asercjami „nic nie przyszło” mogą być powolne — to wzór istniejących testów (`MoonlightHostTests`, `MoonlightQuitLoopTests`); zegar jest sztuczny, a opóźnienia krótkie.
  - `[false]` `[reject]` Blind: sample traci pokrycie trybu strumieniowego — tryb strumieniowy ma testy w `ConfigValidationTests` (stała `Moonlight`, `Valid_config_loads…`); sample ma być w trybie aplikacji (kryterium 6 biletu, AD-11).
  - `[low]` `[reject]` Blind: duplikat dwóch testów startu i podwójny `try/catch` wokół kodu wyjścia — nieszkodliwe; drugi `catch` w bazie chroni każdego hosta, a testy sprawdzają inne pola wpisu (`appLaunch` kontra fakty).
  - `[false]` `[reject]` Blind: `session.Hwnd` czytany bez blokady w obserwatorze, a pierwszy fakt zmiany może trafić na `Starting` — odczyt `long` jest atomowy na x64, a `TryReportWindowChange` sprawdza pod blokadą; obserwator startuje po wysłaniu `AppWindowAttached` i `CommandCompleted` do tej samej kolejki, więc kolejność jest zachowana.
  - `[false]` `[reject]` Blind: potomny proces `Moonlight.exe stream` mógłby zostać adoptowany przez wpis strumieniowy — Moonlight-qt pokazuje stream w oknie SDL tego samego procesu (AD-15); nic w kodzie ani w AD nie wskazuje drugiego procesu, a adopcja idzie od korzenia (`Topmost`).
  - `[maybe-false]` `[defer]` Edge: kafelek w `Background` — Moonlight może po końcu streamu pokazać okno Qt nad shellem, bez `MinimizeWindow` — AD-15 zabrania komend okiennych przy zmianie okna; czy tak się dzieje i jak bramka foreground to ocenia, rozstrzyga odbiór na UM760; wpis w `deferred` (medium, niezweryfikowane).
  - `[false]` `[reject]` Edge: ograniczyć gałąź zmiany okna do `MoonlightAppMode` — AD-15: „Reguła jest ogólna, ale dziś zmianę okna raportuje tylko Moonlight w trybie aplikacji”; ograniczenie byłoby sprzeczne z AD.
  - `[low]` `[patch]` Edge: `ProbeOwnSession` zgłasza okno wybrane regułą, ale nie zapisuje go w sesji, więc `session.Hwnd` i Orchestrator mogą się rozejść — dodano `session.Hwnd = ownWindow.Hwnd` (jak w `ReportAdoptedSession`).
  - `[low]` `[patch]` Edge: obserwator „osierocony” po zastąpieniu sesji — każda ścieżka usunięcia lub zastąpienia sesji ustawia `Stopping` (`RegisterForStartAsync`, `MarkStopping`, nieudany start), więc pętla kończy się; poprawiono komentarz XML, który obiecywał koniec „gdy sesja nie jest bieżąca”.
  - `[low]` `[reject]` Edge: schemat przepuszcza `host: null` z `app`, a walidacja Core odrzuca — to samo co trzeci wiersz tego przeglądu.
  - `[maybe-false]` `[reject]` Edge: kilka ukrytych okien `Qt…QWindowIcon` bez właściciela — `WM_CLOSE` mógłby pójść do pomocniczego; gdyby się zdarzyło, stop trwa 5 s dłużej do zabicia drzewa (low), a `FindQtMainWindow` bierze widoczne pierwsze; AD-15 mówi, że tylko `…QWindowIcon` liczy się jako okno główne.
  - `[low]` `[patch]` Edge (claim): plan mówi, że obserwator kończy się, gdy sesja nie jest bieżąca — to samo co wiersz o osieroconym obserwatorze; komentarz poprawiony.
  - `[false]` `[reject]` Edge (claim): gałąź zmiany okna dotyczy wszystkich typów, a plan mówi „Native bez zmian” — „Native bez zmian” dotyczy hooków hosta; gałąź Orchestratora jest ogólna z AD-15 i przypięta testem.
  - `[low]` `[patch]` Verification gap: test `Attached_window_outside_not_running_and_starting_is_ignored` nie pokrywa tego samego `rootPid` z innym `hwnd` dla `web` i `native` — dodano `The_window_change_rule_applies_to_web_and_native_tiles_too` (ten sam wiersz co obserwacja o braku testów dla typów innych niż Moonlight); istniejący test (inny `rootPid`) nadal przechodzi bez zmiany.
  - `[medium]` `[patch]` Verification gap: strażnicy w `TryReportWindowChange` (`ExitReported`, `Stopping`, bieżąca sesja) nie mają testu wyścigu; po usunięciu strażnika wszystkie testy by przeszły — dodano `FakeWindows.OnNextEnumeration` i testy `App_mode_observer_drops_a_change_when_the_client_exits_during_the_read` i `…_when_a_stop_starts_during_the_read`.
  - `[maybe-false]` `[defer]` Intent: oczekiwanie „okno Moonlight zostaje na wierzchu” żyje w foreground i z-order Windows, a diff i testy ćwiczą fałszywe okna i wiadomości; nic nie wynosi okna Moonlight — AD-15 przyjmuje, że okno wynosi sam Moonlight, i opisuje ryzyko; rozstrzyga odbiór na UM760; wpis w `deferred` (high, niezweryfikowane).
  - `[false]` `[reject]` Intent: kryterium 5 — w `CoreMessageContractTests` zmieniła się asercja koperty `processExited` — to decyzja planu (2026-12-03 (auto), „Design Notes”): nowe pole kontraktu `exitCode`; ten test nie jest testem `MoonlightCli`, `MoonlightHost` ani walidacji configu z kryterium 5.
  - `[false]` `[reject]` Intent: kryterium 7 — nowe testy nie kompilują się na starej bazie — faza czerwona użyła stubu kształtu (commit `8421f1c`), więc testy kompilowały się i padały asercją (zapisane wyżej).
  - `[false]` `[reject]` Intent: kod wyjścia 0 daje `NotRunning` i jest jeden wpis trybu aplikacji — to poza biletem — oba wynikają z AD-10 i AD-11, które wiążą (decyzja Backlog Lead, 2026-12-03 (auto)).
  - `[false]` `[reject]` Intent: kryterium 6 — odrzucenie jednego pola przez schemat sprawdza tylko struktura — decyzja planu: repo nie ma walidatora JSON Schema, a „Never” zabrania nowego pakietu.
  - `[low]` `[patch]` Intent: testy nie odnoszą się do `settings.stoppingTimeout` — do testu zabicia po `WM_CLOSE` dodano asercję, że stop trwa krócej niż domyślne `stoppingTimeout` (45 s).
  - `[false]` `[reject]` Intent: czytania ścieżki błędu „wpisu” i etapu „brak okna” w logu, nie w `CommandFailed` — plan i AD-11 wybrały ścieżkę brakującego pola, a etap w `moonlightStartFailed` jest wzorem trybu strumieniowego; opis niczego nie przeczy.

## Design Notes

**Decyzje planu (2026-12-03 (auto)):**
- `exitCode` w `ProcessExited` podaje tylko sesja trybu aplikacji; tryb strumieniowy, Native i Browser dają `null`. Powód: Core czyta kod tylko w trybie aplikacji (AD-10), a fake procesu w testach ma kod 0, więc wypełnienie kodu wszędzie zmieniłoby ok. 37 asercji `new ProcessExited(AppId)` wbrew kryterium 5 biletu.
- Zmiana okna w Orchestratorze idzie istniejącą drogą zbioru okien zarządzanych. `ReportForeground` z reguły „Kiedy nie oceniać” (AD-15) jest dopuszczalne: to odczyt foreground, nie komenda zmiany okna. Zakaz AD-15 dotyczy komend, które zmieniają widoczność, Z-order albo foreground.
- Koperta `processExited` w `CoreMessageContractTests` dostaje `"exitCode":null` (precedens `clipHwnd:null`). To jedyna zmiana istniejącej asercji; ten test nie jest w kryterium 5.
- „Schemat odrzuca jedno pole” sprawdza test struktury schematu (`dependentRequired`), bez walidatora JSON Schema, bo repo go nie ma.
- Restart z poprzednią sesją trybu aplikacji (`RegisterForStartAsync` → `CloseAndKillAsync`) używa tego samego celu `WM_CLOSE` (hook), więc zamyka okno Qt, a nie tylko stream.
- Wpis stopu dostaje pole `closeTarget` (`qt` | `session`), a zmiana okna jeden wpis `info` `moonlightWindowChanged {appId, hwnd, class, previousHwnd, rootPid}`. To dowód dla odbioru na UM760.

**Obserwator okna (AD-15, „Zmiana okna”):** jedno zadanie w tle na sesję trybu aplikacji, startowane hookiem po rejestracji (start i adopcja, nie przy ponownym raporcie). Pętla: czekaj `HostTimes.Poll` na `TimeProvider` hosta (wzór `WaitForRootExitAsync`, koniec od razu przy wyjściu procesu); wyjdź, gdy `session.Stopping`, proces zakończony albo sesja nie jest już bieżąca. Odczyt: `PickAppWindow` na świeżym `EnumerateTopLevel` i drzewie `rootPid`. Kandydat ≠ `session.Hwnd` w dwóch odczytach z rzędu (ten sam kandydat) → pod `_gate` sprawdź, że sesja jest bieżąca, nie `Stopping` i nie `ExitReported`; wtedy ustaw `session.Hwnd`, zaloguj i wyślij `AppWindowAttached(appId, hwnd, rootPid, session.Adopted)`. Wysyłka pod tą samą blokadą co `ProcessExited` w `WatchExit` gwarantuje, że żaden fakt okna nie przyjdzie po `ProcessExited`; inaczej Orchestrator w `NotRunning` wziąłby go za adopcję martwego procesu. Wyjątek odczytu: wpis `info` i dalej, bez wyjścia z portu.

**Reguła okna (przykład):**
```csharp
// visible, unowned, in the session tree
var candidates = windows.Where(w => tree.Contains(w.Pid) && w.Visible && !w.HasOwner).ToList();
return candidates.FirstOrDefault(w => w.ClassName == StreamWindowClass)
    ?? candidates.FirstOrDefault(w => IsQtMainWindowClass(w.ClassName));
```

## Verification

**Commands:**
- `dotnet build -c Release` -- expected: kod 0, bez błędów (ostrzeżenia są błędami, `TreatWarningsAsErrors`); na stubie (faza czerwona) i po fazie zielonej.
- `dotnet test --filter "Category!=Desktop"` (faza czerwona, raz) -- expected: czerwone dokładnie `Moonlight_entry_without_host_and_app_is_app_mode`, `App_mode_launch_has_no_arguments`, `App_mode_has_no_quit_launch`, `App_mode_start_runs_the_client_without_arguments_and_attaches_the_qt_window`, `App_mode_stop_closes_the_qt_window_without_quit`, każdy z asercją; pełny log w pliku z briefu etapu.
- `dotnet test --filter "Category!=Desktop"` (faza zielona, raz po ostatniej zmianie kodu) -- expected: wszystkie zielone; pełny log w pliku z briefu etapu.
- `cd web && npm ci && npm run contracts && npm run typecheck` -- expected: kod 0; schematy i typy wygenerowane na nowo z `exitCode` i opcjonalnymi `host`/`app`.

Każde polecenie zapisz w `## Implementation Notes`: polecenie, kod wyjścia, commit, ścieżka logu, nazwy czerwonych testów.

**Zapis biegu (Dev, ALDER, 2026-12-03; logi w `%TEMP%\mediastation-briefs\`):**

| Polecenie | Commit | Kod wyjścia | Wynik / log |
|---|---|---|---|
| `dotnet build -c Release` (faza czerwona, stub) | `8421f1c` | 0 | bez błędów |
| `dotnet test -c Release --filter "Category!=Desktop"` (faza czerwona) | `8421f1c` | 2 | 5 czerwonych z 5987, nazwy w `## Implementation Notes`; `backlog-30-dev-test-1.log` |
| `dotnet build -c Release` (faza zielona) | `6796c90` | 0 | `backlog-30-dev-build-2.log` |
| `dotnet test -c Release --filter "Category!=Desktop"` (faza zielona) | `6796c90` | 0 | 6063 z 6063 zielonych; `backlog-30-dev-test-2.log` |
| `cd web && npm ci && npm run contracts && npm run typecheck` | `6796c90` | 0 | `backlog-30-dev-web.log` |
| `dotnet build -c Release` (po łatkach z przeglądu) | `e524450` | 0 | `backlog-30-dev-build-3.log` |
| `dotnet test -c Release --filter "Category!=Desktop"` (po łatkach z przeglądu) | `e524450` | 0 | 6069 z 6069 zielonych; `backlog-30-dev-test-3.log` |

Pomocniczo, bez zapisu jako dowód: wybrane klasy testowe (`MediaStation.Core.Tests.exe -class …`, bez cechy `Desktop`) biegły w trakcie pracy po zmianach, żeby szybciej znaleźć błąd.

**Live (not-applicable: live checks off):**
- Start kafelka „PC” na prawdziwym Moonlight pokazuje okno Moonlight z listą hostów (wpis `appLaunch` bez argumentów, `appWindowAttached` z klasą `Qt…QWindowIcon`). -- `not-applicable`, powód `live checks off`.
- Stream z listy, Home i powrót wracają do streamu (`moonlightWindowChanged` na `SDL_app`, `MinimizeWindow show=minimize` na oknie SDL). -- `not-applicable`, powód `live checks off`.
- Zamknięcie streamu skrótem Moonlight zostawia na wierzchu okno Moonlight, bez `appStateChanged` i bez `foregroundSwitch` na `shell`. -- `not-applicable`, powód `live checks off`.
- Home nad listą hostów i powrót. -- `not-applicable`, powód `live checks off`.
- Zamknięcie okna Moonlight daje `NotRunning` i ekran główny z fokusem na kafelku; zamknięcie kafelka w MediaStation nie uruchamia `quit` (`closeTarget: qt`). -- `not-applicable`, powód `live checks off`.

Każdy punkt należy do odbioru użytkownika na UM760. Dwa ryzyka z przeglądu (okno Qt nad shellem po końcu streamu, także w `Background`) są w `deferred` jako niezweryfikowane.

## Auto Run Result

Status: built

**Planowanie.** Bieg `bmad-build-auto` z `30 full. Halt after planning.` (2026-12-03, ran on ALDER, B760 Pro RS/D4). Plan napisany na bazie `41790c6d7e23d74d21802610c04a77d9a8c6e115`, bez zmian kodu i bez biegów testów. `risk` podniesione z `medium` na `high`: zmiana dotyka wspólnej bazy hostów (`ProcessAppHost`, także Native), cyklu życia w Orchestratorze i kontraktu `ProcessExited` (2026-12-03 (auto)).

**Budowa i przegląd (etap Dev, `30 full`, 2026-12-03, ALDER).**
- Zmiana: wpis `moonlight` bez `host` i `app` to tryb aplikacji. Host uruchamia `Moonlight.exe` bez argumentów, wybiera okno SDL, a bez niego okno Qt, raportuje zmianę okna, zamyka klienta bez `quit` (`WM_CLOSE` do okna Qt, potem zabicie drzewa) i podaje kod wyjścia w `ProcessExited`. Kod 0 daje `NotRunning` (nie `Failed`). Config, schemat (`dependentRequired`) i sample przyjmują nowy kształt; tryb strumieniowy bez zmian.
- Pliki: lista w `## Implementation Notes`. Commity: `8421f1c` (faza czerwona), `6796c90` (faza zielona), `e524450` (łatki z przeglądu), potem commit planu.
- Przegląd (`thorough`: blind-hunter, edge-case-hunter, verification-gap, intent-alignment): 29 uwag — high 0, medium 1, low 14, false 11, maybe-false 3. Łatki: 6 wpisów (1 medium: testy wyścigu obserwatora; 5 low: test `Stopping` z kodem, testy reguły zmiany okna dla `web` i `native`, `session.Hwnd` w `ProbeOwnSession`, komentarz XML obserwatora, asercja `stoppingTimeout`). Odroczone: 2 (okno Qt nad shellem po końcu streamu i w `Background`; obie niezweryfikowane, do odbioru na UM760). Odrzucone: reszta, każda z powodem w `## Review Triage Log`.
- Follow-up review recommended: `false` (jeden załatany wpis `medium`, żaden `high`).
- Weryfikacja: zapis poleceń w `## Verification` (build, pełny `dotnet test` czerwony 5 z 5987 i zielony 6063 z 6063 oraz 6069 z 6069 po łatkach, `npm ci`/`contracts`/`typecheck` kod 0). Elementy żywe: wszystkie `not-applicable`, powód `live checks off`.
- Ryzyka resztkowe: (1) czy Moonlight sam wynosi okno Qt po końcu streamu i czy bramka foreground go nie zasłoni (AD-15, „Ryzyka i nie zmierzone”; kierunek, gdyby nie: `ActivateWindow` przy zmianie okna w `Foreground`, decyzja Winstona); (2) Home nad listą hostów w `Background`; (3) obserwator okna odpytuje co 100 ms przez całe życie kafelka (wymóg AD-15).
- Decyzje `(auto)` tego biegu: w `## Implementation Notes`.
