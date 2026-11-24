---
title: 'Tracer bullet: Plex startuje z kafelka przez NativeAppHost i znika po zamknięciu'
type: 'feature'
ticket: '1'
created: '2026-11-24'
status: 'built'
baseline_revision: '8e5de86fde3ca0ef4404ab29ddcded72296ed251'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred:
  - summary: >-
      Gdy korzeń procesu kończy się przed oknem (launcher albo stub, który startuje właściwą aplikację i wychodzi), start kończy się `exitedBeforeWindow` i zabija drzewo, choć okno potomka mogłoby się jeszcze pojawić.
    evidence: |-
      `NativeAppHost.StartCoreAsync` przekazuje `process.HasExited` korzenia do `WindowWait.FindWindow` jako warunek przerwania, tak samo jak `DevHarnessHostPort`. Pomiar Notatnika na UM760 (Code Map) pokazał korzeń żywy do `WM_CLOSE`, więc ten wariant nie wystąpił, ale nie wiadomo, czy Plex HTPC (Qt) go nie ma. Rozstrzygnie to przebieg E2E (Notatnik) i odbiór epiki z prawdziwym Plexem na UM760: jeśli kafelek kończy `nativeStartFailed {reason: exitedBeforeWindow}` mimo żywego okna, trzeba czekać, dopóki w drzewie żyje jakikolwiek proces.
    location: >-
      src/MediaStation.App/Hosts/Native/NativeAppHost.cs (WaitForWindow)
    severity: medium (unverified)
---

Maszyna planu: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), sprawdzone poleceniem z AGENTS.md 2026-11-24.

<intent-contract>

## Intent

**Problem:** Kafelek `native` (Plex) kończy dziś w `Unavailable`, bo `HostSelection.For(AppType.Native)` daje `Missing`, a pusty albo biały `exe` w `apps.json` przechodzi walidację (F18).

**Approach:** Nowy `NativeAppHost` w `Hosts/Native` (port `IAppHostPort`, AD-4) startuje `exe` + `args` wpisu, wybiera okno drzewa procesów wspólnym helperem z harnessem, zamyka przez `WM_CLOSE` z kill po limicie i adoptuje żywy proces o tej samej ścieżce `exe`. `HostSelection` mapuje `Native` na ten host, a walidacja odrzuca pusty `exe`. Do tego żywa kontrola `tools/check-native-tracer.ps1` z Notatnikiem zamiast Plexa.

## Boundaries & Constraints

**Always:**
- Host wykonuje i raportuje fakty (AD-4): metody portu nie blokują (praca na `Task.Run`), żaden wyjątek nie przechodzi przez port, host sam nie wynosi okna na wierzch (AD-15). `ProcessExited` idzie najwyżej raz na proces (reguła DW-58 z `DevHarnessHostPort`: decyzja watchera i flaga pod jednym zamkiem, Stop po zgłoszonym wyjściu loguje `exitAlreadyReported`).
- Wybór okna: widoczne, bez właściciela, dowolna klasa, proces z drzewa korzenia, przez ten sam helper co harness (`WindowTreePicker`), nie kopię.
- Pole `adopted` (AD-14/AD-15) idzie do wpisu logu hosta `appWindowAttached`. Rekord `AppWindowAttached(AppId, Hwnd, RootPid)` zostaje bez zmian, bo wymagane pole w fakcie należy do DW-191 (epic-deploy-resilience). Decyzja 2026-11-24 (auto).
- Adopcja (`ProbeExisting`) tylko dla `exe` ze ścieżką bezwzględną: porównanie `Path.GetFullPath(exe)` z `ExecutablePath` procesu bez rozróżniania wielkości liter. Przy `exe` bez ścieżki host milczy, bo nie ma ścieżki do porównania. Decyzja 2026-11-24 (auto).
- Teksty logów i komunikaty walidacji idą w stylu sąsiedniego kodu (`"exe nie może być pusty"`). Kod i komentarze nowych plików są po angielsku.

**Never:**
- Nie zmieniać kształtu kontraktów Core (`Messages.cs`, `AppCommands.cs`) ani `IWindowApi`.
- Nie ruszać `host`/`app` dla `moonlight` (wpis 3) ani wiązania typów z hostem w `CompositionRoot` poza dodaniem fabryki `native` (DW-282, wpis 3).
- Nie przebudowywać cyklu życia `DevHarnessHostPort`: dzielimy tylko helper okna i pętlę czekania.
- Kontrola Notatnika nie pisze do żadnego okna, nie zamyka cudzych kart i nie używa `taskkill`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Start | `StartApp` wpisu `{exe, args}` | `Process.Start(exe)` z `ArgumentList` = `args`, `UseShellExecute=false`, katalog roboczy = folder `exe` (gdy ma ścieżkę); okno w drzewie → `appWindowAttached {appId,hwnd,class,rootPid,adopted:false}`, `AppWindowAttached`, `CommandCompleted` | — |
| Okna pomocnicze | drzewo ma okno z właścicielem i niewidoczne przed głównym | wybrane okno główne | — |
| Brak wpisu / start się nie udał | nieznany `appId`; `Process.Start` rzuca albo zwraca `null` | `nativeStartFailed {reason: unknownApp / processStartFailed}` (warn), `CommandFailed(Unexpected)` | sesja zdjęta |
| Brak okna | 20 s bez okna; proces wyszedł przed oknem | kill drzewa, `nativeStartFailed {reason: windowTimeout / exitedBeforeWindow}`, `CommandFailed(WindowNotFound)` | bez `ProcessExited` |
| Stop | żywa sesja | `WM_CLOSE` do dołączonego `hwnd`, czekanie na wyjście korzenia do 5 s, potem `KillTree` i do 5 s (`processKillTimedOut` warn); `appStopped {appId,cmdId,graceful}`, wpis `processExited {appId, cause: stop}` i `ProcessExited`, `CommandCompleted` | brak sesji: `ProcessExited` + `CommandCompleted` |
| Wyjście samo | proces kończy się w `Foreground` | `processExited {appId, cause: exit}` w logu, `ProcessExited` raz | — |
| Probe z żywym | proces o tej samej ścieżce `exe`, z oknem | korzenie = pasujące PID-y, których rodzic nie pasuje; pierwszy z oknem → `appWindowAttached {adopted:true}`, `AppWindowAttached`, watcher | — |
| Probe bez żywego | brak procesu albo `exe` bez ścieżki | cisza (bez Eventu) | — |
| Renew | `RenewSession` | cisza | — |
| Walidacja | `exe` = `""` albo `"   "` | `ConfigError` na `$.apps[i].exe`, „exe nie może być pusty” | ekran błędu, nie start |

</intent-contract>

## Code Map

- `src/MediaStation.App/Hosts/DevHarness/DevHarnessHostPort.cs` -- wzór hosta procesu: sesja przed startem, `WaitForWindow`, `WatchExit`, `StopCoreAsync`/DW-58, `ProbeCore`, `FailWith`. Wzoruj się na nim, nie kopiuj `HarnessMoonlight`. Jego `FindWindow` przechodzi na wspólny helper.
- `src/MediaStation.App/Platform/Window/WindowTreePicker.cs` -- `Pick` (domyślna klasa to Chromium, więc native podaje `null`) i `Descendants`: wspólny helper okna.
- `src/MediaStation.App/Hosts/DevHarness/HarnessWait.cs` -- pętla czekania na okno; przenieść do `Platform/Window` jako wspólną.
- `src/MediaStation.App/Hosts/Browser/BrowserProcess.cs` -- `BrowserPlatform.OpenProcess`, `ProcessBrowserProcess` (`IBrowserProcess`: `KillTree`, `WaitForExitAsync`); `WindowFinder` też może użyć helpera.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Stop.cs:110-150` -- wzór zamknięcia: grace, kill, `processKillTimedOut`, `TimeProvider`.
- `src/MediaStation.App/Platform/System/ProcessCommandLines.cs` -- wzór zapytania WMI `Win32_Process` (wolne, tylko w tle).
- `src/MediaStation.App/Platform/Window/Win32ProcessSnapshot.cs` -- `ParentMap()` dla drzewa.
- `src/MediaStation.App/Platform/System/NativeMethods.txt` -- `PostMessageW` już jest (CsWin32); `WM_CLOSE` = `0x0010`.
- `src/MediaStation.App/Hosts/HostSelection.cs` -- `HostChoice`, `For`, `HostedTypes`, `BuildHosts`.
- `src/MediaStation.App/CompositionRoot.cs:286-307,467-482` -- jedno czytanie `harnessValue`, `BuildHosts<IAppHostPort>(harnessValue, …)`, `CreateHarnessHost` jako wzór `CreateNativeHost`.
- `src/MediaStation.Core/Config/ConfigValidation.cs:303-321` -- gałąź `NativeApp` w `CheckApps`; `CheckTitleAndIcon` jako wzór reguły pustej wartości.
- `src/MediaStation.Core/Config/AppsConfig.cs` -- `NativeApp(Exe, Args, Back, Pointer)`; bez zmian.
- `tests/MediaStation.Core.Tests/DevHarnessHostPortTests.cs` -- rig `Harness`, `FakeProcess`, `FakeWindows`, `RecordingLog`: wzór testów hosta.
- `tests/MediaStation.Core.Tests/HostSelectionTests.cs`, `OrchestratorUnavailableTests.cs`, `OrchestratorLoopTests.cs:1000-1070` (`Missing_host_tiles_end_in_unavailable_without_a_warning`), `CompositionRootStartupOrderTests.cs:75-82` -- oczekują `Native` = `Missing`; zmienić.
- `tests/MediaStation.Core.Tests/ConfigValidationTests.cs` -- testy reguł `native` (`args`, `back`).
- `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs:463-534` -- jak bezpiecznie otworzyć Notatnik na własnym pliku i zamknąć tylko swoje okno.
- `tools/check-moonlight-return.ps1`, `tools/check-browserhost-restart.ps1` -- wzór kontroli: generowany `apps.json` z kopią i przywróceniem w `finally`, `Wait-ForegroundLock`, could-not-run = exit 2, AppMenu przez klawisze; `tools/MediaStation.Checks.psm1` (`Send-Key -HoldMs`, `Get-RunEntries`, `Save-Evidence`).
- Pomiar na UM760 (2026-11-24): `Process.Start("notepad.exe", plik)` daje proces-korzeń bez okna (`MainWindowHandle` 0), a okno `Notepad` ma jego dziecko. Oba procesy mają `ExecutablePath` w `WindowsApps\Microsoft.WindowsNotepad_*\Notepad\Notepad.exe` i kończą się po `WM_CLOSE` na oknie. Dlatego Stop wysyła `WM_CLOSE` do dołączonego `hwnd`, a nie `CloseMainWindow` korzenia, a adopcji Notatnika nie da się pokazać na żywo.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.App/Platform/Window/WindowTreePicker.cs` -- dodać `FindInTree(candidates, parentOf, rootPid, windowClass)` = `Pick(candidates, Descendants(rootPid, parentOf), windowClass)`; użyć w `DevHarnessHostPort.FindWindow` i `BrowserPlatform.WindowFinder` -- jeden helper dla trzech hostów.
- [x] `src/MediaStation.App/Hosts/DevHarness/HarnessWait.cs` → `src/MediaStation.App/Platform/Window/WindowWait.cs` -- przenieść bez zmiany zachowania (namespace `MediaStation.App.Platform.Window`), poprawić wywołania w `DevHarnessHostPort` i `DevHarnessTests` -- pętla czekania wspólna, nie kopia.
- [x] `src/MediaStation.App/Platform/System/ProcessImagePaths.cs` -- `All()`: pary `(pid, ExecutablePath)` z WMI `Win32_Process` (wiersze bez ścieżki pominięte) -- źródło dopasowania adopcji.
- [x] `src/MediaStation.App/Hosts/Native/NativeAppHost.cs` -- `internal sealed class NativeAppHost : IAppHostPort`, `Src = "host"`, wg macierzy I/O. Seamy w konstruktorze: `ILog`, `post`, `IReadOnlyDictionary<string, NativeApp>`, `IWindowApi`, `parentMap`, `imagePaths`, `Func<ProcessStartInfo, IBrowserProcess?> startProcess`, `Func<int, IBrowserProcess?> openProcess`, `Func<long, bool> postClose`, `TimeProvider`. Stałe: okno 20 s, grace 5 s, kill 5 s, odpytywanie co 100 ms. `Send*` i `Renew` milczą -- host natywny AD-4/AD-10/AD-11.
- [x] `src/MediaStation.App/Hosts/HostSelection.cs` -- `HostChoice.Native`; `For(AppType.Native, _) => Native`; `BuildHosts` dostaje fabrykę `native`; poprawić dokumentację -- kafelek przestaje być `Unavailable` (AD-10, 8.17).
- [x] `src/MediaStation.App/CompositionRoot.cs` -- `CreateNativeHost(log, config, loop.Post)` (wpisy `OfType<NativeApp>()`, `Win32WindowApi`, `Win32ProcessSnapshot.ParentMap`, `ProcessImagePaths.All`, start przez `Process.Start` → `ProcessBrowserProcess`, `BrowserPlatform.OpenProcess`, `PostMessageW(hwnd, WM_CLOSE)`, `TimeProvider`), podane do `BuildHosts`; zmienna harnessu dalej czytana raz -- podłączenie.
- [x] `src/MediaStation.Core/Config/ConfigValidation.cs` -- w gałęzi `NativeApp`: `string.IsNullOrWhiteSpace(native.Exe)` → `errors.Add($.apps[i].exe, "exe nie może być pusty")` -- F18.
- [x] `tests/MediaStation.Core.Tests/NativeAppHostTests.cs` -- rig jak w `DevHarnessHostPortTests`, przypadki: start z `exe` i `args` z wpisu (plik, `ArgumentList`, katalog roboczy), pominięcie okna z właścicielem i niewidocznego, `appWindowAttached` z `rootPid` i `adopted:false`, timeout okna i wyjście przed oknem (`CommandFailed`, kill, brak `ProcessExited`), Stop kończy `ProcessExited` + `CommandCompleted` (łagodnie: `postClose` na dołączonym `hwnd`; po grace: `KillTree`), Stop po wyjściu zgłoszonym przez watcher (`exitAlreadyReported`, jedno `ProcessExited`), `ProbeExisting` z żywym procesem tej ścieżki (`adopted:true`, korzeń, a nie dziecko) i cisza bez niego oraz przy `exe` bez ścieżki, `Renew` cicho, wyjątek seamu nie przechodzi przez port.
- [x] `tests/MediaStation.Core.Tests/HostSelectionTests.cs`, `OrchestratorUnavailableTests.cs`, `OrchestratorLoopTests.cs`, `CompositionRootStartupOrderTests.cs`, `DevHarnessTests.cs` -- `For(Native)` = `Native` i nie `Missing`; `HostedTypes(null)` = {Web, Native}, `("1")` = {Web, Moonlight, Native}; `BuildHosts` liczy wywołania fabryki native; przypadki `Unavailable` tylko dla `moonlight-pc` bez harnessu, nowy test „launch `plex` daje `StartApp` i `Starting`”; test pętli tylko z `moonlight-pc` (liczby snapshotów i `appStateChanged` przeliczone); asercja źródła dla fabryki native -- testy idą za nowym mapowaniem.
- [x] `tests/MediaStation.Core.Tests/ConfigValidationTests.cs` -- `exe` `""` i `"   "` dają jeden błąd na `$.apps[0].exe` z tym komunikatem; niepusty przechodzi -- F18.
- [x] `tools/check-native-tracer.ps1` -- kontrola na żywo (opis w nagłówku jak w innych `check-*`). Najpierw `Wait-ForegroundLock`. Could-not-run (exit 2), gdy MediaStation albo jakikolwiek proces Notatnika już działa. Generuje `apps.json` z jednym wpisem `native` z `tools/samples/config/apps.json` (id, tytuł, ikona z sample'a; `exe` = `$env:WINDIR\System32\notepad.exe`, `args` = [pusty plik tymczasowy kontroli]); prawdziwy plik jest kopiowany i przywracany w `finally`, plik tymczasowy usuwany. Kroki: start MediaStation, brak `appWindowAttached` przed OK, OK (`Send-Key 0x0D`), Home (`0x24`), long-press OK na kafelku (`Send-Key -HoldMs` = `timing.longPressMs` z `input.json` + 300), Down, OK („Zamknij”). Werdykt z logu (`Get-RunEntries`) i okna; dowody w `Save-Evidence`; exit 0/1/2 -- powtarzalny E2E zastępnika Plexa.

**Acceptance Criteria:**
- Given `apps.json` z wpisem `native` o `exe` pustym albo z samych spacji, when MediaStation ładuje konfigurację, then walidacja zwraca błąd `$.apps[i].exe` „exe nie może być pusty” (ekran błędu), a host nie dostaje `StartApp`.
- Given zbudowana aplikacja i `MEDIASTATION_DEV_HARNESS` nieustawione, when Orchestrator dostaje `LaunchApp` kafelka `native`, then stan to `Starting` z `StartApp` do `NativeAppHost`, a nie `Unavailable`.
- Given bieżąca maszyna (UM760) bez działającego Notatnika i MediaStation, when `tools/check-native-tracer.ps1` naciska OK na kafelku z Notatnikiem, then log ma jedno `appWindowAttached` z `rootPid` (PID z `appLaunch`) i `adopted:false`, `appStateChanged` do `foreground`, a okno Notatnika z plikiem kontroli jest na pierwszym planie.
- Given ten przebieg po Home, when kontrola wybiera „Zamknij” w AppMenu, then log ma `appStopped {graceful:true}`, `processExited` i `appStateChanged` przez `stopping` do `notRunning`, okno nie istnieje (`IsWindow` false), a procesu `rootPid` już nie ma, bez `processKillTimedOut`.

## Implementation Notes

Maszyna implementacji: **UM760** (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), sprawdzone 2026-11-24.

- `WindowTreePicker.FindInTree(candidates, parentOf, rootPid, windowClass)` to wspólny helper trzech hostów: używają go `DevHarnessHostPort.FindWindow`, `BrowserPlatform.WindowFinder` i `NativeAppHost.FindWindow` (native podaje `windowClass: null`). `HarnessWait` przeniesiony (`git mv`) do `Platform/Window/WindowWait.cs` bez zmiany zachowania; sleep ma typ `global::System.Action`, bo w przestrzeni nazw `MediaStation.App.Platform.Window` `Action` koliduje z `MediaStation.Core.Contracts.Action`.
- `NativeAppHost` (`Hosts/Native/NativeAppHost.cs`) wzoruje się na `DevHarnessHostPort` (sesja przed startem, DW-58, `exitAlreadyReported`). Różnice: okno 20 s, grace `WM_CLOSE` 5 s, potem `KillTree` i do 5 s (`processKillTimedOut` warn); czasy idą przez `TimeProvider` (`CancellationTokenSource(timeout, time)`, `Task.Delay(poll, time)`), więc testy używają `FakeTimeProvider`. `Stop` wysyła `WM_CLOSE` do dołączonego `hwnd` (`WindowClose.Post`, `PostMessageW`), a gdy `hwnd` nieznany albo post się nie udał, wraca do `CloseMainWindow` korzenia. Logi: `appLaunch`, `appWindowAttached {appId,hwnd,class,rootPid,adopted}`, `appStopped {appId,cmdId,graceful}`, `processExited {appId,cause: stop|exit}`, `nativeStartFailed {reason: unknownApp|processStartFailed|windowTimeout|exitedBeforeWindow|stoppedDuringStart}` (warn), `nativeCommandFailed`/`nativeProbeFailed`/`nativeWatchFailed` (error). `windowTimeout` i `exitedBeforeWindow` dają `CommandFailed(WindowNotFound)`, reszta `Unexpected`.
- `ProbeExisting`: `exe` musi być bezwzględny (`Path.IsPathFullyQualified`); `ProcessImagePaths.All()` (WMI `Win32_Process.ExecutablePath`) porównane z `Path.GetFullPath(exe)` bez rozróżniania wielkości liter; korzenie to pasujące PID-y, których rodzic nie pasuje (`NativeAppHost.MatchingRoots`); pierwszy korzeń z oknem w drzewie i otwieralnym procesem jest adoptowany (`adopted:true` w logu).
- `HostSelection`: `HostChoice.Native`, `For(Native) = Native`, `BuildHosts` dostaje czwartą fabrykę (`native`); `CompositionRoot.CreateNativeHost`. `HostedTypes(null)` to teraz `{Web, Native}`.
- `ConfigValidation`: pusty albo biały `exe` daje `ConfigError` na `$.apps[i].exe` „exe nie może być pusty” (F18).
- Testy: nowy `NativeAppHostTests` (32 przypadki: start z `exe`/`args`/katalogiem, pominięcie okna z właścicielem i niewidocznego, okno z dziecka, timeout 20 s i wyjście przed oknem na `FakeTimeProvider`, Stop łagodny / po grace / kill timed out, Stop po wyjściu zgłoszonym przez watchera, drugi start, `ProbeExisting` z korzeniem, wielkość liter, cisza bez procesu, bez okna, bez ścieżki, wyjątek seamu, `Renew`/`SendPage*` ciche, `MatchingRoots`), poprawione testy wyboru hosta i `Unavailable` (tylko `moonlight-pc`; nowy test „launch `plex` daje `StartApp` i `Starting`”, także z harnessem), test pętli z jednym kafelkiem `Unavailable`, asercja źródła `CreateNativeHost`, walidacja `exe`.
- Po review: skrypt `check-native-tracer.ps1` ustala `$hadApps` przed jakimkolwiek zapisem (wcześniej wyjątek przed ustawieniem flagi mógł skasować prawdziwy `apps.json` w `finally`); dwa testy „wyjście własne → ponowny start albo adopcja → Stop” (mutacja: usunięcie obu `_exitsReported.Remove` czerwieni oba); `foreach` po jednym elemencie i zbędna asercja w testach uproszczone.
- `tools/check-native-tracer.ps1` (E2E dla etapu fp-e2e, nie uruchamiany tutaj): Notatnik jako zastępnik Plexa na własnym pliku, could-not-run (exit 2) przy działającym MediaStation lub jakimkolwiek procesie Notatnika, brak pisania w okno i `taskkill`; dodany do listy `$foregroundChecks` w `tools/check-checks-module.ps1`.
- Końce linii: pliki repo są CRLF; pliki dotknięte skryptem Pythona wróciły do CRLF po tym, jak `OskWindowSourceTests` (szuka `#pragma ...
` w `CompositionRoot.cs`) wykrył zmianę na LF.
- Odchylenia od planu: brak. Nie ruszono `Messages.cs`, `AppCommands.cs`, `IWindowApi`, wiązania `moonlight` ani cyklu życia `DevHarnessHostPort`.

## Plan Change Log

## Review Triage Log

### 2026-11-24 — Review pass
- verdicts: 35 findings — high 0, medium 2, low 28, false 3, maybe-false 2
- findings:
  - `[maybe-false]` `[defer]` Blind Hunter: korzeń-launcher kończący się przed oknem failuje start (`exitedBeforeWindow`) mimo okna potomka — nie wiadomo, czy Plex tak robi; rozstrzygną E2E i odbiór epiki z prawdziwym Plexem (patrz `deferred`)
  - `[low]` `[reject]` Blind Hunter: `Hwnd` zapisane raz, wybrane okno może być splashem, `WM_CLOSE` do martwego uchwytu — skutek to zamknięcie po limicie przez kill, nie zła akcja; poprawka (ponowne wyznaczanie okna przy Stop) dokłada gałąź bez pokazanego przypadku
  - `[low]` `[reject]` Blind Hunter: wyjątek `WaitForExitAsync` w watcherze zostawia kafelek bez `ProcessExited` — `OpenProcess` łapie brak dostępu już przy `HasExited` (zwraca `null`), więc watcher po adopcji nie rzuca; ten sam wzorzec ma `DevHarnessHostPort` i `BrowserHost`
  - `[low]` `[reject]` Blind Hunter: uchwyty `IBrowserProcess` nie są zwalniane — `Process` zwalnia uchwyt finalizerem, a liczba startów jest mała; wzorzec harnessu i BrowserHosta
  - `[false]` `[reject]` Blind Hunter: brak referencji `System.Management` i wpisu `PostMessageW` w `NativeMethods.txt` — oba istnieją (`ProcessCommandLines` używa WMI, `PostMessageW` jest w pliku), `dotnet build` daje 0 błędów i 0 ostrzeżeń
  - `[low]` `[reject]` Blind Hunter: WMI bez limitu czasu przy każdym `ProbeExisting` — decyzja planu (wzór `ProcessCommandLines`, tylko w tle); sonda idzie raz na start
  - `[low]` `[reject]` Blind Hunter: testy hosta zależą od czasu rzeczywistego (`Settled` 150 ms) — ten sam wzorzec co `DevHarnessHostPortTests`; zegar hosta jest sztuczny, więc timeouty nie czekają
  - `[low]` `[reject]` Blind Hunter: względny `exe` przechodzi walidację, a adopcja po restarcie milczy — decyzja (auto) planu: adopcja tylko dla ścieżki bezwzględnej; start działa
  - `[low]` `[reject]` Blind Hunter: skrypt rzuca przy braku publish zamiast exit 2 — jak `check-moonlight-return.ps1` i `check-browserhost-restart.ps1` (`throw` dla brakującego exe, exit 2 tylko dla blokady i zajętej maszyny)
  - `[false]` `[reject]` Blind Hunter: `Set-Content -Encoding UTF8` w PS 5.1 pisze BOM do `apps.json` — siostrzane kontrole robią to samo, a loader czyta takie pliki
  - `[low]` `[reject]` Blind Hunter: kontrola nie pokrywa adopcji i kill po limicie — plan to deklaruje (sekcja E2E), pokrywają je testy jednostkowe
  - `[low]` `[reject]` Blind Hunter: Stop przed `Process.Start` raportuje czysty stop, a start dobija proces chwilę później — ta sama konstrukcja co `DevHarnessHostPort` (sesja przed startem); okno to milisekundy, a proces i tak jest zabity
  - `[low]` `[patch]` Blind Hunter: `foreach` po jednoelementowej tablicy w `OrchestratorLoopTests` — uproszczony do `const string appId`
  - `[low]` `[patch]` Blind Hunter: zbędna asercja `NotEqual(Missing)` w `Native_always_gets_the_native_host` — usunięta
  - `[low]` `[reject]` Blind Hunter: `InlineData("\\t ")` nieoczywiste — działa przez ucieczkę JSON i jest przetestowane
  - `[low]` `[reject]` Blind Hunter: brak testu `ArgumentNullException` dla fabryki `native` w `BuildHosts` — testy obok też nie sprawdzają tego dla pozostałych fabryk
  - `[low]` `[reject]` Blind Hunter: `Session.Hwnd` zwykły `long` między wątkami — odczyt i zapis 64-bitowy jest atomowy na x64, a zapis poprzedza `_post`
  - `[low]` `[reject]` Blind Hunter: `appLaunch` loguje `args` — `args` to konfiguracja użytkownika bez sekretów, jak w harnessie
  - `[low]` `[reject]` Blind Hunter: `WaitForWindow` blokuje wątek puli do 20 s — jak harness (`Thread.Sleep`), host i tak działa na `Task.Run`
  - `[low]` `[reject]` Edge Case Hunter: wyjątek po `session.Process = started`, a przed `WatchExit` zostawia proces — `EnumerateTopLevel` i `ParentMap` nie rzucają (zwracają puste), nie pokazano osiągalnego przypadku; wzorzec harnessu
  - `[low]` `[reject]` Edge Case Hunter: błąd watchera (`nativeWatchFailed`) bez `ProcessExited` — duplikat wyniku Blind Huntera o `WaitForExitAsync`, ta sama ocena
  - `[low]` `[reject]` Edge Case Hunter: Stop równoległy do startu przed `Process.Start` wysyła fakty przed zabiciem — duplikat wyniku o Stop przed startem, ta sama ocena
  - `[low]` `[reject]` Edge Case Hunter: `Stop` zadany tuż po `Start` może wyprzedzić rejestrację sesji w `Task.Run` — Orchestrator wysyła Stop dopiero po `Start` i potrzebuje odpowiedzi poza milisekundami; ta sama konstrukcja co harness
  - `[low]` `[reject]` Edge Case Hunter: Stop między znalezieniem okna a `session.Hwnd` pomija `WM_CLOSE` — okno rzędu mikrosekund; skutek to zamknięcie po limicie, nie utrata danych
  - `[maybe-false]` `[defer]` Edge Case Hunter: korzeń-launcher (jak wyżej, `hasExited` korzenia) — ta sama przyczyna, jedna pozycja w `deferred`
  - `[low]` `[reject]` Edge Case Hunter: wyścig sondy gubi uchwyt otwartego procesu — duplikat wyniku o uchwytach
  - `[medium]` `[patch]` Edge Case Hunter: `$hadApps` w skrypcie ustawiane po `WriteAllText`, wyjątek przed tym kasuje prawdziwy `apps.json` w `finally` — realne; poprawione: `$hadApps = Test-Path` przed `try`, kopia zapasowa przed jakimkolwiek zapisem
  - `[low]` `[reject]` Edge Case Hunter: plan mówi „najpierw `Wait-ForegroundLock`”, a skrypt najpierw sprawdza istnienie exe — siostrzane kontrole robią tak samo (reguła `lock-required` wymaga kolejności tylko względem `Get-Process MediaStation`), brakujący publish ma zgłosić się od razu, nie po 240 min
  - `[false]` `[reject]` Edge Case Hunter: drugi Stop bez sesji wysyła drugie `ProcessExited` — macierz I/O wprost każe „brak sesji: `ProcessExited` + `CommandCompleted`”, a Orchestrator wysyła jeden Stop na zamknięcie
  - `[low]` `[patch]` Verification Gap: brak testu „wyjście własne → ponowny start albo adopcja → Stop” chroniącego `_exitsReported.Remove` — kod jest poprawny, więc to luka testowa; dodano `A_stop_of_a_relaunched_app...` i `A_stop_of_an_adopted_app...` (mutacja usunięcia `Remove` czerwieni oba)
  - `[low]` `[reject]` Verification Gap (inne): prawdziwe `WindowClose.Post` i `ProcessImagePaths.All` bez testu jednostkowego — lens sam go nie zgłosił; pokrywa je kontrola na żywo etapu E2E
  - `[low]` `[reject]` Intent Alignment: `adopted` tylko w logu hosta, a nie w `AppWindowAttached` — decyzja (auto) 2026-11-24 w planie (Boundaries) i w briefie; pole w fakcie należy do DW-191 (epic-deploy-resilience); do listy decyzji (auto) w handoffie
  - `[low]` `[reject]` Intent Alignment: sample `apps.json` nie został zmieniony, zastępnik jest generowany przez `check-native-tracer.ps1` — decyzja (auto) planu: kontrola ma własny `apps.json` z kopią i przywróceniem
  - `[low]` `[reject]` Intent Alignment: `exe` bez ścieżki nie jest adoptowany (`notepad.exe` nie da się adoptować) — decyzja (auto) planu: adopcja tylko ze ścieżką bezwzględną; adopcję pokrywa test jednostkowy
  - `[low]` `[reject]` Intent Alignment: `WM_CLOSE` tylko do dołączonego okna, kill drzewa dopiero po limicie, `windowClass: null` — decyzje planu (pomiar Notatnika na UM760, helper wspólny z harnessem)

## Design Notes

Korzenie adopcji: Plex i Notatnik mają kilka procesów z tym samym `ExecutablePath`, więc korzeniem jest pasujący PID, którego rodzic nie pasuje. Okno szukamy w drzewie korzenia, jak przy starcie. `exe` bez ścieżki można uruchomić (`Process.Start` szuka w `PATH`), ale nie da się go adoptować. Jeśli Plex HTPC zostawia procesy pomocnicze po wyjściu korzenia, `KillTree` po wyjściu korzenia ich nie zabije. Ten bilet tego nie rozwiązuje: sprawdza to odbiór epiki z prawdziwym Plexem na UM760.

## Verification

**Commands:**
- `dotnet build` -- expected: 0 errors, 0 warnings (analizatory, `BannedSymbols`).
- `dotnet test` -- expected: wszystkie testy przechodzą. Wyjątek: gdy pada tylko `ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order`, powtórzyć go 3 razy, wpisać wyniki jako „intermittent, DW-301”, a test nie blokuje. Każdy inny padający test blokuje (zapisać jego nazwę i 3 powtórzenia).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1` i `tools/check-run-entries.ps1`, potem `pwsh -NoProfile -File` z tymi samymi dwoma -- expected: każdy exit 0 (merge check dla `tools/*.ps1`; nowy skrypt parsuje się w obu edycjach i zatrzymuje na powodzie `Wait-ForegroundLock`).

**E2E (fp-e2e stage):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-native-tracer.ps1` na UM760 -- expected: exit 0 i dowody dwóch ostatnich AC. Exit 2 to could-not-run z powodem, nie porażka. Gałęzie bez przebiegu na żywo: adopcja `ProbeExisting` z `adopted:true` (Notatnik ma `ExecutablePath` w `WindowsApps`, inną niż `exe`; pokrywa ją test jednostkowy) oraz kill po limicie. Prawdziwy Plex jest w odbiorze epiki na UM760.

## Auto Run Result

Status: built (2026-11-24, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series). Dev ticketu 10.1 wykonany w tej sesji; E2E (`tools/check-native-tracer.ps1` na żywej aplikacji) to osobny etap fp-e2e i nie był tu uruchamiany.

**Zmiana.** `NativeAppHost` (`Hosts/Native`) startuje `exe` + `args` wpisu `native`, wybiera okno drzewa procesów wspólnym helperem (`WindowTreePicker.FindInTree` dla harnessu, BrowserHosta i hosta natywnego; `WindowWait` przeniesiony z `DevHarness`), zamyka przez `WM_CLOSE` na dołączonym oknie z kill po limicie, adoptuje żywy proces o tej samej bezwzględnej ścieżce `exe` (`adopted:true` w logu) i milczy przy `RenewSession`. `HostSelection.For(Native)` daje `Native`, `HostedTypes(null)` to `{Web, Native}`, `CompositionRoot.CreateNativeHost` podłącza fabrykę. Walidacja odrzuca pusty i biały `exe` (F18). Nowa kontrola na żywo `tools/check-native-tracer.ps1` (Notatnik jako zastępnik Plexa).

**Pliki.**
- `src/MediaStation.App/Hosts/Native/NativeAppHost.cs`: nowy host (port `IAppHostPort`, reguła DW-58, czasy przez `TimeProvider`).
- `src/MediaStation.App/Platform/Window/WindowTreePicker.cs`: `FindInTree`; używają go `DevHarnessHostPort`, `BrowserPlatform.WindowFinder` i `NativeAppHost`.
- `src/MediaStation.App/Platform/Window/WindowWait.cs` (z `Hosts/DevHarness/HarnessWait.cs`), `WindowClose.cs` (`PostMessage WM_CLOSE`), `src/MediaStation.App/Platform/System/ProcessImagePaths.cs` (WMI `ExecutablePath`).
- `src/MediaStation.App/Hosts/HostSelection.cs`, `src/MediaStation.App/CompositionRoot.cs`: mapowanie `Native` i fabryka.
- `src/MediaStation.Core/Config/ConfigValidation.cs`: reguła pustego `exe`.
- `tools/check-native-tracer.ps1` (nowy), `tools/check-checks-module.ps1` (skrypt na liście kontroli z `Wait-ForegroundLock`).
- Testy: `NativeAppHostTests` (32), `HostSelectionTests`, `OrchestratorUnavailableTests`, `OrchestratorLoopTests`, `CompositionRootStartupOrderTests`, `DevHarnessTests`, `ConfigValidationTests`, `MediaStation.Core.Tests.csproj` (linki do nowych plików).

**Review (4 soczewki: blind-hunter, edge-case-hunter, verification-gap, intent-alignment).** 35 wyników: high 0, medium 2, low 28, false 3, maybe-false 2. Poprawione (patch): skrypt kontroli kasował prawdziwy `apps.json`, gdy wyjątek wyprzedził ustawienie `$hadApps` (medium); dwa testy „własne wyjście → ponowny start albo adopcja → Stop” (luka testowa, low); `foreach` po jednym elemencie i zbędna asercja (low). Odłożone (defer): korzeń-launcher kończący się przed oknem (maybe-false, medium niezweryfikowane; w `deferred`). Odrzucone: 28 low i 3 false z powodami w `## Review Triage Log` (wzorzec harnessu, decyzje (auto) planu, E2E).

**Zalecenie review następczego: `followup_review_recommended: false`.** Poprawiony był jeden wynik medium (skrypt), bez high; poprawki to skrypt testowy i testy, bez zmian w logice hosta.

**Weryfikacja na UM760.**
- `dotnet build`: 0 błędów, 0 ostrzeżeń.
- `dotnet test`: 3966 zaliczonych, 0 niepowodzeń, 0 pominiętych (w tym `ForegroundTextSinkNotepadTests.A_burst_of_keys_...`: DW-301 nie wystąpił).
- `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1`: exit 0 w Windows PowerShell 5.1 i w pwsh 7; `lock-required` obejmuje nowy skrypt.
- Macierz I/O: każdy wiersz ma test, który się wykonał (start/args/katalog, okna pomocnicze, nieznana aplikacja i nieudany start, timeout okna i wyjście przed oknem, Stop łagodny i kill, wyjście samo, probe z żywym i bez, `RenewSession`, walidacja).
- Próba mutacyjna: usunięcie obu `_exitsReported.Remove` czerwieni dwa nowe testy; kod przywrócony.

**Decyzje (auto) z tego dev (do listy odbioru epiki).** Bez nowych poza decyzjami planu (`adopted` tylko w logu do czasu DW-191; adopcja tylko dla ścieżki bezwzględnej; `WM_CLOSE` na dołączonym oknie; własna kontrola `check-native-tracer.ps1`). Dodatkowo: `windowTimeout` i `exitedBeforeWindow` dają `CommandFailed(WindowNotFound)`, reszta `Unexpected` (macierz I/O); `Stop` wraca do `CloseMainWindow`, gdy `hwnd` nieznany albo post się nie udał.

**Ryzyka rezydualne.** (1) Korzeń-launcher kończący się przed oknem (`deferred`). (2) Gałęzie bez przebiegu na żywo w E2E: adopcja `ProbeExisting` z `adopted:true` (Notatnik ma `ExecutablePath` w `WindowsApps`, inny niż `exe`) i kill po limicie; pokrywają je testy jednostkowe. (3) Procesy pomocnicze Plexa po wyjściu korzenia (Design Notes) sprawdza dopiero odbiór epiki z prawdziwym Plexem na UM760. (4) `WindowClose.Post` i `ProcessImagePaths.All` nie mają testu jednostkowego (P/Invoke i WMI); pokrywa je kontrola na żywo.

## E2E checks

Maszyna: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`). HEAD: `38f61b5e6a9a46899d73b4594c7bf4fa782610b5`. Czas: 2026-11-24 07:13 (czas lokalny maszyny). Przed startem: brak procesów MediaStation i Notatnika.

Build: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` -- exit 0.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| N1: przed OK brak `appWindowAttached` i procesu Notatnika | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-native-tracer.ps1` | pass | `appWindowAttached 0, Notepad processes 0` |
| N2 (AC 3): OK na kafelku startuje Notatnik przez `NativeAppHost` | j.w. | pass | jedno `appLaunch`, jedno `appWindowAttached` z `rootPid` 1312 (= pid z `appLaunch`), okno `0x1F0688` „mediastation-native-tracer-5ac4f761235e.txt - Notatnik”, klasa `Notepad`, `adopted: False`; `appStateChanged` notRunning>starting, starting>foreground; okno na pierwszym planie (`True`). Zrzut `n2-foreground.png` obejrzany: okno Notatnika z kartą pliku kontroli (plus karta „Bez tytułu” przywrócona przez Notatnik, nietknięta) |
| N3: Home wynosi aplikację w tło | j.w. | pass | `appStateChanged` foreground>background, powłoka na pierwszym planie (`True`); `n3-home.png` |
| N4 (AC 4): „Zamknij” z AppMenu zamyka okno łagodnie | j.w. (long-press OK 900 ms, Down, OK) | pass | `appStateChanged` background>stopping, stopping>notRunning; `appStopped` 1 `graceful: True`; `processExited` 1 `cause: stop`; okno nie istnieje (`IsWindow` false), pid 1312 zniknął, brak procesów Notatnika, brak `processKillTimedOut`; `n4-appmenu.png`, `n4-closed.png` (obejrzany: powłoka z kafelkiem Plex, brak okna Notatnika) |
| Całość: jedno `appLaunch`, jedno `appWindowAttached`, jedno `processExited`, brak warn/error poza `appIconMissing` | j.w. | pass | `log: appLaunch=1 appWindowAttached=1 processExited=1`; exit 0 |

Skrypt: exit **0**, `PASS`. Dowody: `%LOCALAPPDATA%\MediaStation\logs\native-tracer-evidence-20261124-071326` (`measurements.jsonl`, `n2-foreground.png`, `n3-home.png`, `n4-appmenu.png`, `n4-closed.png`). Po przebiegu: brak procesów MediaStation i Notatnika, prawdziwy `apps.json` przywrócony przez skrypt.

Gałęzie, które nie wystąpiły na żywo (zapis jawny, zgodnie z briefem):
- Adopcja `ProbeExisting` (`adopted:true`): `ExecutablePath` pakietowego Notatnika leży w `WindowsApps`, nie jest `exe` wpisu, więc nie do pokazania na żywo; pokrywają ją testy jednostkowe `NativeAppHostTests`.
- Kill po limicie (`processKillTimedOut`): zamknięcie przyszło łagodnie (`graceful: True`); pokrywa to test jednostkowy.
- Wariant „korzeń-launcher kończy się przed oknem” (`exitedBeforeWindow` mimo okna potomka, pole `deferred`): nie wystąpił -- korzeń Notatnika (pid 1312) żył do `WM_CLOSE`; rozstrzygnie go odbiór epiki z prawdziwym Plexem na UM760.
- Prawdziwy Plex i jego procesy pomocnicze: poza E2E (odbiór epiki).

E2E verdict: pass
