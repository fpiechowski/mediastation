---
title: 'Refactor sweep'
type: 'refactor'
ticket: '12'
created: '2026-11-25'
status: 'built'
baseline_revision: '59a29d813a804df15469458eb0c4014fcd284256'
route: 'full'
route_source: 'pinned'
risk: 'low'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred: []
---

Maszyna planu: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), sprawdzone poleceniem z AGENTS.md 2026-11-25. Kod czytany na `59a29d813a804df15469458eb0c4014fcd284256` (gałąź `ticket/10.12-refactor-sweep`). Etap planu nie uruchamiał aplikacji ani kontroli na żywo.

<intent-contract>

## Intent

**Problem:** Epika zostawiła kopie kodu między hostami `native` i `moonlight`: zamknięcie przez `WM_CLOSE`, grace 5 s i zabicie drzewa (`NativeAppHost.StopSessionAsync` i `MoonlightHost.CloseAndKillAsync`/`KillTreeAndWaitAsync`), wybór korzeni procesów i `TryFullPath` (`NativeAppHost.MatchingRoots` i `MoonlightCli.AdoptionRoots`) oraz dwie identyczne lambdy startu procesu w `CompositionRoot`. Po usunięciu harnessu (10.3) zostały też jego resztki: `ProcessCommandLines.HarnessApps` z martwym `OR Name = 'Moonlight.exe'`, nazwy `IBrowserProcess`/`ProcessBrowserProcess`/`BrowserPlatform.OpenProcess` dla procesu każdego hosta i nieaktualne komentarze.

**Approach:** Wspólne helpery w miejsce kopii, przeniesienie i zmiana nazw, poprawione komentarze. Zachowanie bez zmian: te same wpisy logu, pola, terminy i kolejność, dowiedzione istniejącymi testami hostów, nowymi testami helperów i tym samym werdyktem kontroli na żywo przed sweepem i po nim.

## Boundaries & Constraints

**Always:**
- Zero zmiany zachowania. Stałe (`GracefulCloseTimeout`, `KillExitTimeout`, `WindowTimeout`, `QuitSettleTimeout`, `StopBudget`) zostają w swoich hostach i idą do helpera jako argumenty. Wpis `processKillTimedOut {pid, timeoutSeconds}` (warn, `src` hosta) i łapane wyjątki (`OperationCanceledException`, `InvalidOperationException`, `Win32Exception`) bez zmian. Lock `_gate` i ustawianie `Stopping`/`StopRequested` zostają w hostach (DW-58).
- Różnice między kopiami zostają: Native porównuje `exePath` bez normalizacji, Moonlight normalizuje `exe` i filtruje `IsStreamOf`; Moonlight mapuje wynik zamknięcia na `StopOutcome` (`close`/`kill`/`none`).
- Istniejące testy hostów (`NativeAppHostTests`, `MoonlightHostTests`, `MoonlightCliTests`, `MoonlightQuitLoopTests`, `BrowserHostTests.*`, `HostSelectionTests`) zmieniają się tylko o nazwy typów. Żaden test nie jest usuwany poza przeniesieniem do innego pliku.
- Każdy nowy plik źródłowy, którego używa kod linkowany do `MediaStation.Core.Tests`, trafia do `<Compile Include ... Link=...>` w `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj`.
- Edytowane komentarze piszemy po angielsku (`_bmad/custom/languages.toml`); nietkniętych polskich komentarzy nie przepisujemy.

**Never:**
- Bez wspólnej bazy sesji hostów (`StopCoreAsync`, `WatchExit`, `LogAttached`, `Unregister`, `Session`, rejestracja w `StartCoreAsync`): to kod pod `_gate` z regułą DW-58 i różnymi wpisami porażek startu, więc trafia do nowego wpisu DW-319.
- Bez zmiany `BrowserHost.StopSessionAsync`: ma inny grace (3 s), zawsze `CloseMainWindow`, zawsze zabija drzewo i dodaje `appId`, więc wspólny helper zmieniłby jego zachowanie.
- Bez zmian w `tools/`, `web/`, `spike/` i w `apps.json`/`settings.json`. `MEDIASTATION_DEV_HARNESS` i `devHarnessEnabled` w kontrolach zostają, bo kontrole dowodzą nimi, że produkt ich nie czyta. `MissingHostPort` i `HostChoice.Missing` zostają: to awaryjne wyjście dla przyszłego typu, a testy go używają.
- Bez poprawek wymagających nowego zachowania albo decyzji (lista w Design Notes): DW-250 (Winston), DW-318 (ryzyko produktu), DW-316 wobec AD-5, DW-193 i DW-194 (poprawki diagnostyki i COM w audio), DW-195, DW-215, DW-304, DW-305, DW-307, DW-308, DW-312, DW-315, DW-317.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Łagodne zamknięcie | `hwnd != 0`, `postClose` true, proces kończy się w grace | `true`, bez `KillTree`, bez wpisu logu | brak |
| Brak okna albo nieudany post | `hwnd == 0` albo `postClose` false | `CloseMainWindow()`, potem jak wyżej | brak |
| Grace mija | proces żyje po grace, kończy się po kill | `KillTree()`, `false`, bez wpisu | brak |
| Kill nie pomaga | proces żyje po kill wait | `false`, jeden `warn processKillTimedOut {pid, timeoutSeconds}` | wyjątek nie wychodzi |
| Proces nieobserwowalny | `WaitForExitAsync` rzuca `InvalidOperationException`/`Win32Exception` | traktowany jak brak wyjścia w grace; po kill bez wpisu | wyjątek nie wychodzi |
| Korzenie | pid dopasowany, którego rodzic też pasuje; powtórzony pid w mapie rodziców | rodzic zostaje, dziecko odpada; wygrywa ostatni wpis; wynik w kolejności pid | brak |
| `TryFullPath` | `null`, puste, spacje, ścieżka z niedozwolonym znakiem | `false`, `full` pusty | `ArgumentException`, `NotSupportedException`, `PathTooLongException` połknięte |

</intent-contract>

## Code Map

- `src/MediaStation.App/Hosts/Browser/BrowserHost.cs:14-30` -- `IBrowserProcess` (Id, HasExited, ExitCode, WaitForExitAsync, CloseMainWindow, KillTree); `IBrowserProcessLauncher` (:33-37) zostaje, zwraca nowy typ.
- `src/MediaStation.App/Hosts/Browser/BrowserProcess.cs` -- `BrowserPlatform.OpenProcess` (:43-61), `ProcessBrowserLauncher.Start` (:73-89, usuwa `__COMPAT_LAYER`), `ProcessBrowserProcess` (:92-152). Plik nie jest linkowany do testów.
- `src/MediaStation.App/Hosts/Native/NativeAppHost.cs` -- stałe :33-36; `MatchingRoots` :296-317 (bez normalizacji `exePath`), `TryFullPath` :319-336; `StopSessionAsync` :525-584 (lock :528-532, reszta to kopia).
- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` -- komentarz klasy :17-30 (nieaktualny po 10.13: `quit` kończy się też na odpowiedź hosta albo zniknięcie okna strumienia; poprawny opis w :750-757); stałe :50-62; `MarkStopping` :732-740; `CloseAndKillAsync` :1028-1063; `KillTreeAndWaitAsync` :1066-1085 (woła je też gałąź `settled` ok. :854).
- `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` -- `AdoptionRoots` :386-419, `TryFullPath(string?)` :421-438.
- `src/MediaStation.App/CompositionRoot.cs` -- `ProcessCommandLines.HarnessApps` :469; komentarz `CreateMoonlightHost` :474-476 („`WM_CLOSE` on stop”, nieaktualny: najpierw `quit`); lambdy startu :499 i :520; `BrowserPlatform.OpenProcess` :470, :501, :521.
- `src/MediaStation.App/Platform/System/ProcessCommandLines.cs:6-28` -- `HarnessApps`; zapytanie WMI z `OR Name = 'Moonlight.exe'` (wiersze Moonlighta odrzuca `BrowserLaunch.CommandLineMatchesProfile` w `BrowserHost.Probe.cs:89`, więc są martwe). Plik nie jest linkowany do testów.
- `src/MediaStation.App/Platform/Audio/ProcessTreeMatcher.cs:16` -- `ToParentMap` (ostatni wpis wygrywa): użyć w nowym helperze korzeni.
- Komentarze do poprawy: `Platform/Window/Win32ProcessSnapshot.cs:10` („drzewa procesów harnessu”), `Platform/Window/WindowTreePicker.cs:6-8` i :17 (klasa jest parametrem; `null` to host natywny, Moonlight podaje `SDL_app`), `Hosts/HostSelection.cs:29`, `Hosts/MissingHostPort.cs:10` i :16 (każdy typ ma host; adapter tylko dla przyszłego typu i testów), `MoonlightHost.cs:18`.
- `tests/MediaStation.Core.Tests/MoonlightCliTests.cs:13-56` i :395-431 -- ogólne testy `WindowTreePicker`/`WindowWait` (pozostałość `DevHarnessTests`).
- `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs:411-446`, `MoonlightHostTests.cs` (ok. :1693, :1975), `NativeAppHostTests.cs` -- użycia `IBrowserProcess` w testach.
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj:28-87` -- lista linkowanych plików.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.App/Hosts/HostProcess.cs` (nowy, namespace `MediaStation.App.Hosts`) -- przenieść `IBrowserProcess` jako `IHostProcess` z tymi samymi członkami i komentarzami po angielsku; zamienić każde użycie w `src/` i `tests/` (11 plików) -- proces każdego hosta to nie proces przeglądarki.
- [x] `src/MediaStation.App/Hosts/SystemHostProcess.cs` (nowy, nielinkowany do testów) -- przenieść `ProcessBrowserProcess` jako `SystemHostProcess` bez zmian ciała; dodać `static IHostProcess? Start(ProcessStartInfo info)` (`Process.Start(info) is { } p ? new SystemHostProcess(p) : null`) i przenieść `BrowserPlatform.OpenProcess` jako `static IHostProcess? Open(int pid)` z tym samym ciałem; w `BrowserProcess.cs` usunąć te dwa elementy, a `ProcessBrowserLauncher.Start` kończy się `SystemHostProcess.Start(info)` -- jeden start i jedno otwarcie procesu.
- [x] `src/MediaStation.App/Hosts/ProcessTreeStop.cs` (nowy, linkowany) -- `internal static class ProcessTreeStop` z `Task<bool> CloseThenKillAsync(IHostProcess process, long hwnd, Func<long, bool> postClose, TimeProvider time, ILog log, string src, TimeSpan grace, TimeSpan killWait)` (ciało z `NativeAppHost.StopSessionAsync` od `var hwnd`) i `Task KillTreeAndWaitAsync(IHostProcess process, TimeProvider time, ILog log, string src, TimeSpan killWait)` (ciało z `MoonlightHost.KillTreeAndWaitAsync`); `CloseThenKillAsync` woła `KillTreeAndWaitAsync` -- wspólny helper zamykania drzewa.
- [x] `src/MediaStation.App/Platform/System/ProcessRoots.cs` (nowy, linkowany) -- `static bool TryFullPath(string? path, out string full)` i `static IReadOnlyList<int> Topmost(IReadOnlySet<int> matching, IEnumerable<KeyValuePair<int, int>> parentOf)` przez `ProcessTreeMatcher.ToParentMap`, wynik w kolejności pid -- wspólny wybór korzeni.
- [x] `src/MediaStation.App/Hosts/Native/NativeAppHost.cs` -- `StopSessionAsync`: lock i brak procesu bez zmian, reszta `ProcessTreeStop.CloseThenKillAsync(..., Src, GracefulCloseTimeout, KillExitTimeout)`; `MatchingRoots` buduje zbiór jak dziś i zwraca `ProcessRoots.Topmost`; usunąć `TryFullPath` -- koniec kopii.
- [x] `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` -- `CloseAndKillAsync` woła helper i mapuje `true`→`StopOutcome(true, "close")`, `false`→`StopOutcome(false, "kill")`; `KillTreeAndWaitAsync` deleguje do `ProcessTreeStop.KillTreeAndWaitAsync`; komentarz klasy :17-30 opisuje stop po 10.13 (wait kończy wyjście klienta, odpowiedź hosta albo zniknięcie okna strumienia, `WM_CLOSE` i kill dopiero po limicie), bez „replaces the dev harness” -- koniec kopii i zgodny opis.
- [x] `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` -- `AdoptionRoots` zwraca `ProcessRoots.Topmost`, `TryFullPath` z `ProcessRoots` -- koniec kopii.
- [x] `src/MediaStation.App/Platform/System/ProcessCommandLines.cs` -- `HarnessApps` → `Browsers`, zapytanie tylko `msedge.exe` i `chrome.exe`, komentarze po angielsku; wywołanie w `CompositionRoot.cs:469` -- martwy kod harnessu.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- lambdy :499 i :520 → `SystemHostProcess.Start`; `BrowserPlatform.OpenProcess` → `SystemHostProcess.Open`; komentarz `CreateMoonlightHost` mówi o `quit` przed `WM_CLOSE` -- jedna ścieżka startu.
- [x] `src/MediaStation.App/Platform/Window/Win32ProcessSnapshot.cs:10`, `src/MediaStation.App/Platform/Window/WindowTreePicker.cs:6-8` i :17, `src/MediaStation.App/Hosts/HostSelection.cs:29`, `src/MediaStation.App/Hosts/MissingHostPort.cs:10` i :16 -- przepisać komentarze zgodnie z kodem (Code Map), po angielsku -- nieaktualne nazwy i opisy.
- [x] `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` -- linki `Hosts\HostProcess.cs`, `Hosts\ProcessTreeStop.cs`, `Platform\System\ProcessRoots.cs`.
- [x] `tests/MediaStation.Core.Tests/ProcessTreeStopTests.cs` i `ProcessRootsTests.cs` (nowe) -- każdy wiersz macierzy I/O, z `FakeTimeProvider` i fałszywym `IHostProcess` (licznik `CloseMainWindow`/`KillTree`, sterowane `WaitForExitAsync`) -- helpery mają własne testy.
- [x] `tests/MediaStation.Core.Tests/WindowTreePickerTests.cs` (nowy) -- przenieść bez zmian treści testy `WindowTreePicker`/`WindowWait` z `MoonlightCliTests.cs:13-56` i :395-431 -- testy we właściwej klasie.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- linie `Update 2026-11-25 (auto), Dev 10.12, ran on <maszyna>` w DW-36 (`MissingHostPort` nieosiągalny dla trzech typów, zostaje dla przyszłego typu; do zamknięcia jako nieaktualny przez Sofię), DW-47 (host produkcyjny wybiera `SDL_app` od 10.3, harness usunięty; do zamknięcia), DW-282 (`HostSelectionTests.The_production_orchestrator_starts_a_tile_of_every_hosted_type` testuje zachowanie, `harnessValue` nie istnieje; do zamknięcia); nowe wpisy DW-319 (wspólna baza sesji `NativeAppHost`/`MoonlightHost`, niezrobiona w sweepie, low) i DW-320 (`Hwnd` i post `AppWindowAttached` poza `_gate` w obu hostach, `deferred` planu 10.3, low), oba `owner: epic-moonlight-native`, `status: open` -- rejestr zgodny z kodem.

**Acceptance Criteria:**
- Given gałąź na bieżącej maszynie, when `dotnet build` i `dotnet test`, then build ma 0 błędów i 0 ostrzeżeń, a testy przechodzą (wyjątek DW-301 z Verification), liczba testów ≥ liczby na `59a29d8` plus nowe testy helperów.
- Given gałąź, when `git grep -n -E "IBrowserProcess\b|ProcessBrowserProcess|HarnessApps|BrowserPlatform\.OpenProcess" -- src tests`, then wynik jest pusty, a `git grep -n -i harness -- src/MediaStation.App` zwraca tylko `BrowserHost.TrustedKeys.cs` (ścieżka `spike/harness`) i `Shell/OskWindow.xaml.cs` („harness tests”).
- Given gałąź, when `git diff --stat 59a29d813a804df15469458eb0c4014fcd284256 -- tools web spike`, then wynik jest pusty.
- Given werdykty bazowe z `59a29d8`, when E2E uruchamia `tools/check-moonlight-return.ps1` i `tools/check-audio-tiles.ps1` na gałęzi z tymi samymi przełącznikami, then kod wyjścia i linia `VERDICT` są takie same jak na bazie.
- Given gałąź, when E2E uruchamia raz `tools/check-moonlight-host.ps1`, `tools/check-native-tracer.ps1` i `tools/check-browserhost-adopt.ps1`, then każdy kończy się kodem 0 (M1 i M10 kontroli Moonlighta „not applicable”, gdy `alder` nie odpowiada).

## Implementation Notes

Dev 10.12, 2026-11-25 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Wszystkie zadania z `Tasks & Acceptance` wykonane zgodnie z planem; kontrole na żywo (E2E) nie były uruchamiane.

- `IBrowserProcess` → `IHostProcess` w `Hosts/HostProcess.cs` (ciało i członkowie bez zmian, komentarze po angielsku); 10 plików `src/` i `tests/` plus `CompositionRoot` (lambdy startu). `ProcessBrowserProcess` → `Hosts/SystemHostProcess.cs` z `Start(ProcessStartInfo)` i `Open(int pid)` (ciało `BrowserPlatform.OpenProcess` bez zmian); `ProcessBrowserLauncher.Start` kończy się `SystemHostProcess.Start(info)`. `CompositionRoot` podaje `SystemHostProcess.Start` i `.Open` jako grupy metod.
- `Hosts/ProcessTreeStop.cs`: `CloseThenKillAsync` (ciało z `NativeAppHost.StopSessionAsync` od `var hwnd`, kończy przez `KillTreeAndWaitAsync`) i `KillTreeAndWaitAsync` (ciało z `MoonlightHost`). Argumenty `ArgumentNullException.ThrowIfNull` dodane tylko na wejściu helpera. `NativeAppHost.StopSessionAsync` zostawia lock i brak procesu, resztę deleguje; `MoonlightHost.CloseAndKillAsync` mapuje `true` → `close`, `false` → `kill`, a `KillTreeAndWaitAsync` hosta jest cienką delegacją (woła ją też gałąź `settled`).
- `Platform/System/ProcessRoots.cs`: `Topmost(IReadOnlySet<int>, IEnumerable<KeyValuePair<int,int>>)` przez `ProcessTreeMatcher.ToParentMap` i `TryFullPath(string?, out string)`. `NativeAppHost` używa go w `MatchingRoots` (`TryFullPath` i `Topmost`) oraz w `ProbeCore`, gdzie `TryFullPath(entry.Exe)` było użyciem, którego plan nie wymieniał; `MoonlightCli.AdoptionRoots` w `TryFullPath` (dwa razy) i `Topmost`. Różnice zostają: Native porównuje `exePath` bez normalizacji, Moonlight normalizuje `exe` i filtruje `IsStreamOf`.
- `ProcessCommandLines.HarnessApps` → `Browsers` (zapytanie tylko `msedge.exe` i `chrome.exe`); komentarze po angielsku. Komentarze `MoonlightHost` (klasa, opis stopu po 10.13), `CompositionRoot.CreateMoonlightHost`, `Win32ProcessSnapshot`, `WindowTreePicker`, `HostSelection`, `MissingHostPort` poprawione zgodnie z kodem. `MissingHostPort`: cały komentarz klasy przepisany na angielski (był polski, mieszanie języków w jednym bloku byłoby gorsze), z poprawką, że `CompositionRoot` buduje go tylko dla typu bez hosta.
- Testy: `ProcessTreeStopTests` (8 przypadków: łagodne zamknięcie przez post, `CloseMainWindow` po nieudanym poście i bez okna, kill po grace bez wpisu, kill bez skutku z jednym `warn processKillTimedOut {pid, timeoutSeconds}`, `InvalidOperationException` i `Win32Exception` w oczekiwaniu, sam `KillTreeAndWaitAsync`), `ProcessRootsTests` (9 przypadków), `WindowTreePickerTests` (4 testy `WindowTreePicker` i 4 testy `WindowWait` z klasą `Clock` przeniesione bez zmiany treści z `MoonlightCliTests`). Do `MediaStation.Core.Tests.csproj` dodane linki `HostProcess.cs`, `ProcessTreeStop.cs`, `ProcessRoots.cs`.
- `deferred-work.md`: linie `Update 2026-11-25 (auto)` w DW-36, DW-47, DW-282; nowe DW-319 (wspólna baza sesji hostów) i DW-320 (`Hwnd` i `AppWindowAttached` poza `_gate`).
- Końce linii: pliki `.cs` w drzewie są CRLF (`core.autocrlf=true`), więc nowe pliki zapisane jako CRLF, żeby diff nie pokazywał zmian białych znaków.

## Plan Change Log

## Review Triage Log

### 2026-11-25 — Review pass
- verdicts: 20 findings — high 0, medium 0, low 14, false 6, maybe-false 0
- findings:
  - `[low]` `[patch]` Blind: zbędne `using MediaStation.App.Hosts.Browser;` i `using System.Linq;` w `NativeAppHost.cs` — potwierdzone grepem (jedyny użytkownik `IBrowserProcess` i jedyny łańcuch LINQ przeniesione); usunięte, build 0/0.
  - `[low]` `[patch]` Blind: zbędne `using MediaStation.App.Hosts.Browser;` w `MoonlightHost.cs` — jak wyżej; usunięte.
  - `[low]` `[patch]` Blind: polskie komentarze w nowym `SystemHostProcess.cs` — przetłumaczone na angielski (nowy plik). To samo ustalenie zgłosił Edge Case Hunter (osobny wiersz niżej).
  - `[low]` `[patch]` Blind: DW-36 przypisuje 10.13 to, że każdy typ ma host; 10.13 to `quit` — zmienione na „po 10.1 i 10.3”.
  - `[low]` `[patch]` Blind: linia `Update` w DW-47 rozcina blok metadanych (przed `ticket:`) i w DW-282 stoi przed wcześniejszym `Update` z 2026-11-24 — przeniesione za `ticket:` i za starszy `Update`, kolejność chronologiczna.
  - `[low]` `[patch]` Blind: trzecia kopia wzorca zamknięcia (`BrowserHost.StopSessionAsync`) nie ma śladu w rejestrze — dopisana do `reason` DW-319 (inny grace, `CloseMainWindow`, `appId`).
  - `[false]` `[reject]` Blind: brak dowodów build/test/grep w planie — dowody są w `Implementation Notes` i w `Auto Run Result`; poprawka to edycja planu, więc odrzucone.
  - `[false]` `[reject]` Blind: plan sam sobie przeczy po etapie Dev (status, checkboxy, `lenses_ran`) — stan pośredni w trakcie przebiegu; `Finalize` ustawia status, `lenses_ran` i `Auto Run Result`, checkboxy odhaczone.
  - `[false]` `[reject]` Blind: DW-320 nie ma śladu w `deferred` planu — DW-320 pochodzi z `deferred` planu 10.3 (`story-moonlighthost-start-strumienia-...-plan.md`, linia 22: „Hwnd and the two posts are not under _gate”), a `deferred` tego planu zbiera tylko ustalenia tego przeglądu.
  - `[low]` `[reject]` Blind: `ProcessRoots` w `Platform/System` zależy od `Platform.Audio` (`ProcessTreeMatcher`) — decyzja planu (`Design Notes`: użyć `ToParentMap` zamiast trzeciej pętli); `ProcessTreeMatcher` jest czystą funkcją bez COM, a przeniesienie typu to osobna zmiana poza zakresem sweepu.
  - `[low]` `[reject]` Blind: `SystemHostProcess.Start`/`Open` bez testów; brak testu dla `postClose == false`; `ThrowOnTimedWait` nie odróżnia grace od kill — `Start`/`Open` nie były testowane i przed sweepem (ciało bez zmian, plik niełinkowany wg planu), `postClose == false` pokrywa `A_failed_post_falls_back...`, a oba czekania rzucają w teście, co jest wierszem macierzy „proces nieobserwowalny”.
  - `[low]` `[reject]` Blind: `ArgumentNullException.ThrowIfNull` w `ProcessTreeStop` i ośmioargumentowa sygnatura — wołający zawsze przekazują niepuste argumenty (konstruktory hostów już je sprawdzają), a sygnaturę wyznacza plan; zmiana kształtu to nie sprzątanie.
  - `[low]` `[reject]` Blind: `MoonlightHost.KillTreeAndWaitAsync` to jednolinijkowy wrapper z komentarzem „5 s” — wrapper jest wprost w planie (woła go gałąź `settled`), a 5 s to wartość `KillExitTimeout`; komentarz był taki sam przed sweepem.
  - `[low]` `[patch]` Edge: zbędne `using MediaStation.App.Hosts.Browser;` w `NativeAppHost.cs` — to samo co pierwszy wiersz Blind; usunięte.
  - `[low]` `[patch]` Edge: polskie komentarze w `SystemHostProcess.cs` — to samo co trzeci wiersz Blind; przetłumaczone.
  - `[false]` `[reject]` Edge: Native „porównuje `exePath` bez normalizacji”, a `exePath` jest normalizowany przez `TryFullPath` — `MatchingRoots` dostaje już znormalizowany `exePath` od `ProbeCore` (kod nietknięty w tym zakresie); zdanie planu opisuje `MatchingRoots`, nie wskazuje defektu kodu.
  - `[low]` `[patch]` Gap: `processKillTimedOut` w testach hostów nie asercjonuje `src` ani `timeoutSeconds` — dodane `Assert.Equal(<Host>.Src, warning.Src)` i `Assert.Equal(5.0, warning.Data["timeoutSeconds"])` w `NativeAppHostTests.A_root_that_survives_the_kill_logs_a_warning_after_five_more_seconds` i `MoonlightHostTests.A_root_that_survives_the_kill_logs_a_warning_after_forty_seconds`; testy zielone.
  - `[low]` `[reject]` Intent: wiersz `TryFullPath` macierzy ma trzy połknięte wyjątki, a test dotyka tylko `ArgumentException` — `NotSupportedException` i `PathTooLongException` zależą od ustawień ścieżek systemu i nie da się ich wywołać przenośnie; ciało `catch` jest przeniesione bez zmian.
  - `[false]` `[reject]` Intent: opakowanie produkcyjne (`SystemHostProcess`, `ProcessCommandLines.Browsers`, `CompositionRoot`) bez testu — opisowe; dowód to E2E (`check-browserhost-adopt.ps1`, kontrole Moonlighta) zgodnie z planem.
  - `[false]` `[reject]` Intent: DW-320 i linie `Update` w DW-36/47/282 poza intencją — wymienione w ostatnim zadaniu planu; opisowe.

## Design Notes

Decyzje (2026-11-25 (auto), Plan 10.12, ran on UM760):
- Zakres to cztery punkty wpisu i tylko kod bez zmiany zachowania. DW-193 i DW-194 są jednowierszowe, ale zmieniają diagnostykę (ślad stosu w `warn audioUnavailable`) i zwalnianie COM, więc to poprawki, nie sprzątanie: zostają otwarte.
- `ProcessRoots` leży w `Platform/System` obok `ProcessImagePaths` i `ProcessCommandLines` i używa `ProcessTreeMatcher.ToParentMap` zamiast trzeciej pętli budującej mapę.
- `IBrowserProcessLauncher` i `ProcessBrowserLauncher` zostają nazwami przeglądarki, bo usuwają `__COMPAT_LAYER` tylko dla Edge.
- Wybór okna jest już wspólny (`WindowTreePicker.FindInTree`, `WindowWait.FindWindow`). Pętle adopcji i czekania na okno w hostach różnią się zachowaniem (osobne wyliczanie okien na kandydata w Native, jedna migawka i `moonlightAdoptionSkipped` w Moonlight, inny początek terminu), więc nie są scalane.

Zostaje otwarte (nie ten wpis): DW-250 (zmiana AD-9, Winston), DW-318 i DW-317 (asercje `check-audio-tiles.ps1`), DW-316 (spike i sprostowanie wobec AD-5), DW-193, DW-194, DW-195, DW-215 (audio), DW-304, DW-305, DW-307, DW-308, DW-312, DW-315 (nowe zachowanie hosta albo kolejki), DW-36 (decyzja Sofii), DW-40, DW-248, DW-266, DW-313, DW-314; z planów: 10.1 (`exitedBeforeWindow` przy launcherze, dzieci Plexa po wyjściu korzenia), 10.4 (`warn` i `Unexpected` brakującego exe w `NativeAppHost`), 10.13 (trzy sygnały `quit` i 3 s w AD-10, Winston).

## Verification

**Commands:**
- `dotnet build` -- expected: 0 błędów, 0 ostrzeżeń.
- `dotnet test` -- expected: 0 niepowodzeń. Wyjątek: gdy padnie sam `ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order`, uruchomić go 3 razy (`dotnet test --filter "FullyQualifiedName~A_burst_of_keys_queued_without_waiting"`) i zapisać „intermittent, DW-301”; nie blokuje. Każda inna porażka blokuje.
- Polecenia z AC 2 i 3 (`git grep`, `git diff --stat`) -- expected: jak w AC.

**E2E (fp-e2e stage):**
- Przed kontrolami: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` z drzewa, które jest sprawdzane. Sonda hosta (`Test-NetConnection alder -Port 47989`) na początku etapu i przed każdą parą przebiegów; zapisać wynik.
- Baza na `59a29d813a804df15469458eb0c4014fcd284256` (osobny worktree albo checkout tej rewizji, publikacja z niego): `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-return.ps1 -StandIn -Cycles 2` oraz `tools/check-audio-tiles.ps1` z `-MoonlightStandIn`, gdy `alder` nie odpowiada, a bez przełącznika, gdy odpowiada (Netflix prawdziwy). Zapisać kod wyjścia, linię `VERDICT` i użyte przełączniki.
- Gałąź: te same dwa polecenia z identycznymi przełącznikami; expected: ten sam kod i ta sama linia `VERDICT`. Gdy stan `alder` zmienił się między bazą a gałęzią, powtórzyć bazę z nowym zestawem przełączników.
- Gałąź, raz: `tools/check-moonlight-host.ps1` (bez przełączników; M1 i M10 „not applicable” bez `alder`), `tools/check-native-tracer.ps1`, `tools/check-browserhost-adopt.ps1` (zmiana `ProcessCommandLines.Browsers` dotyczy adopcji Edge); expected: kod 0. Przy kodzie innym niż 0 uruchomić tę samą kontrolę na bazie i porównać werdykt.
- Kontrola scalenia: `workflow.merge_checks` z `_bmad/custom/fp-orchestrator.toml` (`dotnet test`; gałąź nie zmienia `web/` ani `tools/`).

## Auto Run Result

Status: built (2026-11-25, Dev 10.12, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)). Kontrole na żywo (E2E: baza na `59a29d8` i gałąź) nie były uruchamiane w tym etapie; to etap `fp-e2e`.

**Zmiana.** Zdublowany kod hostów zastąpiony helperami, bez zmiany zachowania: `ProcessTreeStop` (zamknięcie `WM_CLOSE`/`CloseMainWindow` z grace i zabicie drzewa, wspólne dla `NativeAppHost` i `MoonlightHost`), `ProcessRoots` (`Topmost` i `TryFullPath`, wspólne dla `NativeAppHost.MatchingRoots`/`ProbeCore` i `MoonlightCli.AdoptionRoots`), `SystemHostProcess` (start i otwarcie procesu, jedna ścieżka w `CompositionRoot`). `IBrowserProcess` → `IHostProcess`, `ProcessCommandLines.HarnessApps` → `Browsers` (bez martwego `Moonlight.exe`). Komentarze `MoonlightHost`, `CompositionRoot`, `Win32ProcessSnapshot`, `WindowTreePicker`, `HostSelection`, `MissingHostPort` zgodne z kodem. Testy `WindowTreePicker`/`WindowWait` przeniesione do `WindowTreePickerTests`. Rejestr: DW-36, DW-47, DW-282 (Update), nowe DW-319 i DW-320.

**Pliki.** Nowe: `src/MediaStation.App/Hosts/HostProcess.cs`, `SystemHostProcess.cs`, `ProcessTreeStop.cs`, `src/MediaStation.App/Platform/System/ProcessRoots.cs`, `tests/MediaStation.Core.Tests/ProcessTreeStopTests.cs`, `ProcessRootsTests.cs`, `WindowTreePickerTests.cs`. Zmienione: `BrowserHost*.cs` (nazwa typu), `BrowserProcess.cs`, `NativeAppHost.cs`, `MoonlightHost.cs`, `MoonlightCli.cs`, `CompositionRoot.cs`, `ProcessCommandLines.cs`, `HostSelection.cs`, `MissingHostPort.cs`, `Win32ProcessSnapshot.cs`, `WindowTreePicker.cs`, `MediaStation.Core.Tests.csproj`, `BrowserHostTests.Support.cs`, `MoonlightHostTests.cs`, `MoonlightCliTests.cs`, `NativeAppHostTests.cs`, `deferred-work.md`.

**Przegląd (thorough, 4 soczewki).** 20 ustaleń (high 0, medium 0, low 14, false 6). Poprawione (patch, wszystkie `low`): 9 wierszy, 6 poprawek (zbędne `using` w dwóch hostach, polskie komentarze w `SystemHostProcess.cs`, nazwa ticketu w DW-36, kolejność linii `Update` w DW-47 i DW-282, wpis `BrowserHost` w DW-319, asercje `src` i `timeoutSeconds` w testach `processKillTimedOut` obu hostów). Odroczone: 0. Odrzucone: 11, każde z powodem w `Review Triage Log` (6 `false`; 5 `low`: zależność `ProcessRoots` od `Platform.Audio` wprost z `Design Notes`, testy opakowań i `ThrowIfNull` w helperze, wrapper `KillTreeAndWaitAsync`, wyjątki `TryFullPath` niewywoływalne przenośnie). Follow-up review recommended: `false` (poprawek `high`: 0, `medium`: 0).

**Weryfikacja (Dev, UM760).** `dotnet build`: 0 błędów, 0 ostrzeżeń (także po poprawkach przeglądu). `dotnet test`: 4245 testów (4244 przeszło, 1 pominięty `Dw301_burst_measurement_opt_in`, 0 niepowodzeń); bazowo 4228 na `59a29d8` (wpis 10.13) + 17 nowych (`ProcessTreeStopTests` 8, `ProcessRootsTests` 9); test DW-301 nie padł. `git grep -n -E "IBrowserProcess\b|ProcessBrowserProcess|HarnessApps|BrowserPlatform\.OpenProcess" -- src tests`: pusty; `git grep -n -i harness -- src/MediaStation.App`: tylko `BrowserHost.TrustedKeys.cs` (`spike/harness`) i `Shell/OskWindow.xaml.cs` („harness tests”). `git diff --stat 59a29d813a804df15469458eb0c4014fcd284256 -- tools web spike`: pusty. `workflow.merge_checks`: `dotnet test` jak wyżej; gałąź nie zmienia `web/` ani `tools/`, więc pozostałe punkty nie dotyczą.

**Ryzyka resztkowe.** Zachowanie hostów w żywym procesie (zamknięcie `Moonlight.exe`, adopcja Edge po zmianie zapytania WMI, start przez `SystemHostProcess.Start`) dowodzą dopiero kontrole E2E z planu (`check-moonlight-return`, `check-audio-tiles` względem bazy, `check-moonlight-host`, `check-native-tracer`, `check-browserhost-adopt`). `SystemHostProcess` i `ProcessCommandLines.Browsers` nie są linkowane do testów (jak przedtem).

## E2E checks

Maszyna: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), sprawdzone poleceniem z AGENTS.md. HEAD gałęzi `c22420c4fdc5811d812257b6c56f103858dadca6` (`ticket/10.12-refactor-sweep`), baza `59a29d813a804df15469458eb0c4014fcd284256` w osobnym, odłączonym worktree (publikacja z niego, gałąź nietknięta; worktree usunięty po przebiegach). Czas: 2026-11-25, ok. 05:30-05:44 (czas lokalny). Obie publikacje: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, kod 0. Sonda `Test-NetConnection alder -Port 47989` przed każdą parą i przed kontrolami jednorazowymi: `TcpTestSucceeded True` (alder odpowiada), więc audio-tiles bez przełączników (Netflix prawdziwy, Moonlight prawdziwy), a return z `-StandIn -Cycles 2` jak w planie. Stan `alder` nie zmienił się między bazą a gałęzią.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Baza: powrót z Moonlighta (stand-in) | `tools/check-moonlight-return.ps1 -StandIn -Cycles 2` na `59a29d8` | kod 0, `OK: 2/2 cycles`, bez `warn`/`error` w logu | `%LOCALAPPDATA%\MediaStation\logs\moonlight-return-20261125-053137` |
| Baza: audio kafelków | `tools/check-audio-tiles.ps1` (bez przełączników) na `59a29d8` | kod 0, `VERDICT PASS` (13 przełączeń) | `...\logs\audio-tiles-20261125-053219` |
| Gałąź: powrót z Moonlighta | to samo, `-StandIn -Cycles 2` | kod 0, `OK: 2/2 cycles`, ta sama liczba wpisów hosta (`appWindowAttached=1 processExited=0 warnOrError=0`) | `...\logs\moonlight-return-20261125-053444` |
| Gałąź: audio kafelków | to samo, bez przełączników | kod 0, `VERDICT PASS` (13 przełączeń) | `...\logs\audio-tiles-20261125-053520` |
| Gałąź: host Moonlighta | `tools/check-moonlight-host.ps1` | kod 0, PASS; M1 i M10 na prawdziwym kliencie (alder odpowiada): zamknięcie przez `quit` poniżej 30 s | `...\logs\moonlight-host-evidence-20261125-053743` |
| Gałąź: host natywny | `tools/check-native-tracer.ps1` | kod 0, PASS (zamknięcie łagodne, jedno `processExited`) | `...\logs\native-tracer-evidence-20261125-054316` |
| Gałąź: adopcja Edge (`ProcessCommandLines.Browsers`) | `tools/check-browserhost-adopt.ps1` | kod 0, PASS (adopcja po crashu bez drugiego startu) | `...\logs\browserhost-adopt-evidence-20261125-054334` |

Porównanie z bazą: kody wyjścia i linie werdyktu identyczne (return: 0 / `OK: 2/2 cycles` na obu; audio-tiles: 0 / `VERDICT PASS` na obu). Żadna z kontrol nie ma znanego czerwonego kroku w tym przebiegu, nic nie wykluczono. Żywa gałąź, która nie wystąpiła, nie została zapisana. Kontrole nie zostawiły działających procesów MediaStation ani Moonlight. Nie zmieniono kodu produktu, testów ani skryptów.

E2E verdict: pass
