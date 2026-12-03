---
title: 'Kafelek „PC” otwiera aplikację Moonlight zamiast streamu na stałym hoście'
type: feature
ticket: '30'
created: '2026-12-03'
status: in-progress
baseline_revision: '41790c6d7e23d74d21802610c04a77d9a8c6e115'
route: full
route_source: pinned
risk: high
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: []
deferred: []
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

## Plan Change Log

## Review Triage Log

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

**Live (not-applicable: live checks off):**
- Start kafelka „PC” na prawdziwym Moonlight pokazuje okno Moonlight z listą hostów (wpis `appLaunch` bez argumentów, `appWindowAttached` z klasą `Qt…QWindowIcon`).
- Stream z listy, Home i powrót wracają do streamu (`moonlightWindowChanged` na `SDL_app`, `MinimizeWindow show=minimize` na oknie SDL).
- Zamknięcie streamu skrótem Moonlight zostawia na wierzchu okno Moonlight, bez `appStateChanged` i bez `foregroundSwitch` na `shell`.
- Home nad listą hostów i powrót.
- Zamknięcie okna Moonlight daje `NotRunning` i ekran główny z fokusem na kafelku; zamknięcie kafelka w MediaStation nie uruchamia `quit` (`closeTarget: qt`).

Każdy punkt: `not-applicable`, powód `live checks off`; należy do odbioru użytkownika na UM760.

## Auto Run Result

Status: ready-for-dev
Bieg `bmad-build-auto` z `30 full. Halt after planning.` (2026-12-03, ran on ALDER, B760 Pro RS/D4). Plan napisany na bazie `41790c6d7e23d74d21802610c04a77d9a8c6e115`, bez zmian kodu i bez biegów testów. `risk` podniesione z `medium` na `high`: zmiana dotyka wspólnej bazy hostów (`ProcessAppHost`, także Native), cyklu życia w Orchestratorze i kontraktu `ProcessExited` (2026-12-03 (auto)).
