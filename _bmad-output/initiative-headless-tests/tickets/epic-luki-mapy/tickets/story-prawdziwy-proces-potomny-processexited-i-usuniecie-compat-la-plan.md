---
title: 'Prawdziwy proces potomny: ProcessExited i usunięcie __COMPAT_LAYER'
type: feature
ticket: '4'
created: '2026-12-12'
status: built
baseline_revision: 'd0cf79d99a80c3ef82dcbd3a26b3872ac0181502'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Dwie pozycje mapy pokrycia mają status `gap`. `check-browserhost-restart#P7`: żaden test nie zabija prawdziwego procesu potomnego i nie widzi, że obserwator wyjścia hosta (`WatchExit` na `SystemHostProcess`) zgłasza `processExited` i `ProcessExited`; teoria `J4_close_or_restart_from_failed_logs_the_dropped_prepare_close_as_info` (`processExited`, `noSession`) kończy tylko `FakeProcess`. `check-browserhost-errors#A`: żaden test nie uruchamia dziecka przez `ProcessBrowserLauncher` przy ustawionym `__COMPAT_LAYER` i nie czyta środowiska dziecka; `BrowserProcess.cs` nie jest linkowany w testach.

**Approach:** Dwa nowe testy xUnit w `MediaStation.Core.Tests`, bez okna i bez cechy `Desktop`: (a) prawdziwy `BrowserHost` i Orchestrator (`J4Pump`) z uruchamiaczem testowym, który startuje prawdziwe dziecko bez okna i zwraca `SystemHostProcess`; test zabija dziecko z zewnątrz, widzi `ProcessExited` z obserwatora, a potem restart J4 z `noSession`; (b) prawdziwy `ProcessBrowserLauncher` startuje `cmd.exe`, które kodem wyjścia mówi, czy dostało `__COMPAT_LAYER`; test biegnie w osobnej kolekcji xUnit bez równoległości. Dwie pozycje mapy dostają `covered` z nazwą testu i `reason`, który nazywa część żywą (AD-18). Kod produktu bez zmian.

## Boundaries & Constraints

**Always:**
- Zmieniane pliki: `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj`, `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs` (tylko nowy parametr opcjonalny `Harness`), nowe `tests/MediaStation.Core.Tests/BrowserHostTests.RealProcess.cs`, `tests/MediaStation.Core.Tests/BrowserProcessLauncherTests.cs`, `tests/MediaStation.Core.Tests/Win32ProcessSnapshotDouble.cs`, `tools/coverage-map.json`, ten plan; przy odroczeniu `medium`/`high` także `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (nagłówek `### DW-NEW-5.4-<k>: <title>`, k od 1).
- Każde dziecko startuje bez okna: w (a) `CreateNoWindow = true` i `UseShellExecute = false`; w (b) `ProcessBrowserLauncher` (produkt, bez `CreateNoWindow`), więc dziecko konsolowe dzieli konsolę procesu testu. Każde dziecko jest zabite i zakończone w `finally` testu.
- Test (b) ustawia `__COMPAT_LAYER` procesu testu tylko w klasie z kolekcją `[CollectionDefinition(..., DisableParallelization = true)]` i przywraca poprzednią wartość (także `null`) w `finally`. Na ALDER proces testu może już mieć `__COMPAT_LAYER=DetectorsAppHealth` (AGENTS.md, Known pitfalls).
- Czekanie tylko przez `TestWait` (`Eventually`, `h.WaitLog`, `h.WaitPosted`, `pump.Feed`, `FeedUntil`, `WaitPrepareCloseDropped`); na wyjście prawdziwego dziecka `TestWait.UntilAsync` z `HasExited` albo `WaitForExitAsync` z tokenem `Ct`. Żadnych nowych limitów zegara ściany. Test (a) kończy się `await pump.AssertQuiet()`.
- Mapa: ASCII bez BOM, CRLF, wcięcie 2 spacje, kolejność pól `id`, `status`, `tests`, `reason`; `covered` bez `owner` i `run` (`tools/coverage-map.schema.md`). Pliki `.cs` i `.csproj`: UTF-8 bez BOM, CRLF; po każdej edycji `git diff --stat` (tylko twoje linie).

**Never:**
- Nie commitować zmian w `src/`, `tools/check-*.ps1`, `tools/run-gates.ps1`, `tools/test-coverage-map.ps1`, w architekturze; nic dla DW-410. Mutacje z Tasks są tylko w kopii roboczej i wracają przed commitem.
- Nie zmieniać nazw ani treści istniejących testów; w `Harness` tylko dodać parametr opcjonalny (domyślne zachowanie bez zmian). Nie dodawać CsWin32 ani `ProjectReference` do `MediaStation.App` w `MediaStation.Core.Tests`.
- Nie uruchamiać żywych checków, aplikacji, Edge ani testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| (a) P7: zabite dziecko, obserwator, restart J4 | `Harness` z uruchamiaczem prawdziwych dzieci (np. `ping.exe -n 600 127.0.0.1`, wyjście przekierowane i opróżniane), `findWindow` zwraca okno dla każdego PID, `FreshTransports`; `J4Pump { RealPrepareClose = true }`; `Launch`; zabicie dziecka przez osobny `Process.GetProcessById(pid).Kill()` (jak `Stop-Process`) | `h.Posted[2]` = `ProcessExited(AppId)`, dokładnie jeden; wpis `processExited` z `appId` i `exitCode` równym `ExitCode` zabitego procesu (odczyt z prawdziwego `Process`); stan `Failed`; po `RestartApp`: wpis `pagePrepareCloseDropped` `info`, `reason: noSession`, fakt `PagePrepareCloseDropped(AppId, cmdId, "noSession")` zaraz po `ProcessExited`; drugi start z nowym prawdziwym PID, stany `Starting, Foreground, Failed, Stopping, Starting, Foreground`; pierwsze dziecko `HasExited`, drugie żyje do `finally` | komunikat asercji xUnit; dzieci zabite w `finally` |
| (b) errors#A: `__COMPAT_LAYER` | `__COMPAT_LAYER=DetectorsAppHealth` w procesie testu; kontrola: to samo dziecko przez zwykły `ProcessStartInfo` (`CreateNoWindow`); potem `new ProcessBrowserLauncher().Start(ComSpec, ["/d", "/c", "if defined __COMPAT_LAYER (exit 3) else (exit 0)"])` | kontrola kończy się kodem 3 (sonda widzi zmienną); dziecko uruchamiacza kodem 0; `Start` zwraca proces (nie `null`); zmienna procesu testu wraca do wartości sprzed testu | komunikat asercji xUnit; dziecko zabite w `finally`, jeśli żyje |
| Mutacja M1 | w kopii roboczej `BrowserProcess.cs:54` `info.Environment.Remove("__COMPAT_LAYER");` usunięte | (b) czerwony: dziecko uruchamiacza kończy się kodem 3 | po przywróceniu zielony |
| Mutacja M2 | w kopii roboczej `BrowserHost.Launch.cs:135` `WatchExit(session, process);` usunięte | (a) czerwony w skończonym czasie (brak `ProcessExited`, limit `HangGuard` 30 s) | po przywróceniu zielony |

</intent-contract>

## Code Map

Maszyna planu: ALDER (host `ALDER`, płyta `B760 Pro RS/D4`), baza `d0cf79d99a80c3ef82dcbd3a26b3872ac0181502`.

- `src/MediaStation.App/Hosts/Browser/BrowserProcess.cs` -- tylko do odczytu (poza M1). `ProcessBrowserLauncher.Start` (`:48-61`, `Environment.Remove("__COMPAT_LAYER")` w `:54`, `ArgumentList`, `SystemHostProcess.Start`). `BrowserPlatform.WindowFinder` (`:37-42`) woła `Win32ProcessSnapshot.ParentMap()` (CsWin32), którego `MediaStation.Core.Tests` (net10.0, bez CsWin32) nie skompiluje.
- `src/MediaStation.App/Platform/Window/Win32ProcessSnapshot.cs` -- tylko do odczytu; sygnatura dla dublera: `internal static class Win32ProcessSnapshot` w `MediaStation.App.Platform.Window`, `public static IReadOnlyList<KeyValuePair<int, int>> ParentMap()`.
- `src/MediaStation.App/Hosts/SystemHostProcess.cs` -- tylko do odczytu; do linku (bez Win32). `Start(ProcessStartInfo)`, `WaitForExitAsync`, `ExitCode`, `KillTree`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Stop.cs:15-58` -- tylko do odczytu. `WatchExit`: `WaitForExitAsync(None)`, wpis `processExited {appId, exitCode}`, `_post(new ProcessExited(appId))`. `BrowserHost.Launch.cs:91-135` -- `_launcher.Start`, `appLaunch {pid}`, `WaitForWindowAsync` (`_findWindow(process.Id)`), `appWindowAttached {rootPid}`, `WatchExit` (`:135`, M2).
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` -- dodać `<Compile Include=...>` z `Link="App\..."` dla `Hosts\Browser\BrowserProcess.cs` i `Hosts\SystemHostProcess.cs` (obok `:96-98`), z krótkim komentarzem (ticket 5.4, dubler snapshotu).
- `tests/MediaStation.Core.Tests/LogOskPort.cs` -- wzór dublera testowego w przestrzeni nazw `MediaStation.App.Platform.Window`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs` -- `Harness` (`:50-125`): dziś `Launcher = new FakeLauncher(Process)` bez wstrzyknięcia; dodać parametr opcjonalny `IBrowserProcessLauncher? launcher = null`, a host dostaje `launcher ?? Launcher`. `Dispose` (`:240-258`) kończy tylko fałszywe procesy. `J4Pump` (`:268-409`): `RealPrepareClose`, `Prepares`, `States`, `Fed`, `Feed`, `Launch`, `AssertQuiet`; nie używa `Launcher`. `FakeProcess` (`:447-513`) -- dzisiejsze „fałszywe zakończenie” (`Exit`).
- `tests/MediaStation.Core.Tests/BrowserHostTests.Restart.cs:421-463` -- wzór testu (a): teoria `J4_close_or_restart_from_failed_logs_the_dropped_prepare_close_as_info` (przypadek `processExited`, `noSession`, `restart: true`). Pomocniki: `FeedUntil`, `WaitPrepareCloseDropped`, `DropReason` (`BrowserHostTests.Transport.cs`).
- `tests/MediaStation.Core.Tests/BrowserHostTests.cs` -- `AppId`, `Window` (`:30`), `Ct` (`:48`), `FreshTransports` (`:150-156`), `Eventually` (`:165-168`).
- `tests/MediaStation.Core.Tests/TestWait.cs` -- `UntilAsync`, `HangGuard` 30 s.
- `tests/MediaStation.App.Tests/SupervisorHandoffPlatformTests.cs:273-290` -- wzór dziecka bez okna (`ping.exe` wprost, nie przez `cmd.exe`, więc zabity proces nie zostawia wnuka) i `ComSpec`; `MoonlightHostTests.cs:612-633` i `SupervisorHandoffPlatformTests.cs:72-88` -- wzór zmiennej procesu przywracanej w `finally`.
- `tools/check-browserhost-restart.ps1:592-630` (krok P7) i `tools/check-browserhost-errors.ps1:1-34`, `:289-296` (krok A) -- tylko do odczytu; źródło treści `reason`.
- `tools/coverage-map.json` -- `check-browserhost-restart#P7` (`:208-213`) i `check-browserhost-errors#A` (`:221-226`): `gap`, `owner`, `run`. Wzór `covered`: `check-browserhost-cdp-reset#4` (`:117-124`). Dziś `covered=29 live-only=252 gap=4`; po zmianie `covered=31 live-only=252 gap=2`.
- `tools/test-coverage-map.ps1` (`-MapPath`, `-InventoryDir`) i `tools/run-gates.ps1` (`-Ref`, `-LogDir`; inwentarz `<LogDir>\inventory\dotnet.jsonl`, nazwa `className.name`) -- tylko do odczytu.

## Tasks & Acceptance

**Execution:**
- [x] `tests/MediaStation.Core.Tests/Win32ProcessSnapshotDouble.cs` -- dubler `Win32ProcessSnapshot` (ta sama przestrzeń nazw i sygnatura), `ParentMap()` rzuca `NotSupportedException`; `<summary>` po angielsku: tylko po to, żeby `BrowserProcess.cs` kompilował się bez CsWin32; testy nie chodzą po drzewie procesów.
- [x] `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` -- linki `BrowserProcess.cs` i `SystemHostProcess.cs` (Code Map).
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs` -- parametr opcjonalny `launcher` w `Harness` (Code Map).
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.RealProcess.cs` -- `[Fact] The_exit_watcher_reports_a_killed_real_child_and_j4_restarts_the_tile_with_prepare_close_dropped_no_session` (wiersz (a)) i prywatny uruchamiacz testowy (zapisuje każdy `Process`, zabija wszystkie w `finally`); `<summary>` po angielsku (krok P7, AD-14) -- zamyka `restart#P7`.
- [x] `tests/MediaStation.Core.Tests/BrowserProcessLauncherTests.cs` -- kolekcja bez równoległości i `[Fact] The_launched_child_does_not_inherit_the_compat_layer_of_the_host_process` (wiersz (b), z kontrolą) -- zamyka `errors#A`.
- [x] `tools/coverage-map.json` -- dwie pozycje: `covered`, `tests` z jedną nazwą `dotnet:MediaStation.Core.Tests.<klasa>.<metoda>`, `reason` z Design Notes, bez `owner` i `run`.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserProcess.cs` (M1) i `src/MediaStation.App/Hosts/Browser/BrowserHost.Launch.cs` (M2) -- mutacje tylko w kopii roboczej: po każdej bieg filtra z AC 1, zapis w `## Verification`; potem `git restore -- src` i `git diff --stat -- src` pusty.
- [x] ten plan, `## Verification` -- zapis każdej komendy: komenda, kod wyjścia, commit, ścieżka logu, nazwy czerwonych testów.

**Acceptance Criteria:**
- Given gałąź z nowymi testami, when biegnie `dotnet test --project tests/MediaStation.Core.Tests --filter "(FullyQualifiedName~BrowserHostTests.The_exit_watcher_reports_a_killed_real_child|FullyQualifiedName~BrowserProcessLauncherTests)&Category!=Desktop"`, then kod 0, 2 passed, 0 skipped.
- Given mutacja M1, when ten sam filtr, then kod różny od 0 i czerwony tylko test (b); given mutacja M2, then czerwony test (a) w czasie poniżej 60 s; po przywróceniu kod 0.
- Given liczba procesów `ping.exe` i `cmd.exe` (`Get-CimInstance Win32_Process`) przed biegiem z AC 1, when bieg się kończy, then liczby po biegu są takie same (żaden proces dziecka nie zostaje).
- Given gałąź, when `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.4 -LogDir %TEMP%\mediastation-briefs\5.4-gate` biegnie w tle (limit ≥ 45 min), then `GATE PASS`, kod 0, `MAP covered=31 live-only=252 gap=2`, `MAPTEST PASS`, a `dotnet.jsonl` ma rekord `PASS` dla obu nowych nazw.
- Given kopia mapy w `%TEMP%` z nazwą testu (b) zmienioną na `dotnet:MediaStation.Core.Tests.BrowserProcessLauncherTests.No_such_test`, when `tools/test-coverage-map.ps1 -MapPath <kopia> -InventoryDir <LogDir>\inventory`, then kod 1 i linia `FAIL check-browserhost-errors#A: ... is not in the inventory`.
- Given gałąź, when `git diff --stat d0cf79d99a80c3ef82dcbd3a26b3872ac0181502 -- src tools/check-*.ps1 tools/run-gates.ps1 tools/test-coverage-map.ps1`, then wynik pusty.

## Implementation Notes

Dev, 2026-12-12, ALDER (`B760 Pro RS/D4`), baza `d0cf79d99a80c3ef82dcbd3a26b3872ac0181502`. Kod zrobiony zgodnie z planem, bez zmian w `src/`.

- `tests/MediaStation.Core.Tests/Win32ProcessSnapshotDouble.cs` (nowy): dubler `Win32ProcessSnapshot.ParentMap()` rzuca `NotSupportedException`.
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj`: linki `BrowserProcess.cs` i `SystemHostProcess.cs` z komentarzem (ticket 5.4).
- `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs`: parametr opcjonalny `IBrowserProcessLauncher? launcher = null` w `Harness`; host dostaje `launcher ?? Launcher`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.RealProcess.cs` (nowy): test (a) i prywatny `RealChildLauncher` (`ping.exe -n 600 127.0.0.1`, `CreateNoWindow`, wyjście przekierowane i opróżniane; zapisuje każdy `Process`; `KillAllAsync` w `finally`). Kafel dostaje okno dla każdego PID przez `findWindow`.
- `tests/MediaStation.Core.Tests/BrowserProcessLauncherTests.cs` (nowy): kolekcja `CompatLayerEnvironment` z `DisableParallelization = true` i test (b) z kontrolą (`cmd.exe` przez zwykły `ProcessStartInfo` kończy się kodem 3; dziecko `ProcessBrowserLauncher` kodem 0); zmienna procesu wraca w `finally`.
- `tools/coverage-map.json`: `restart#P7` i `errors#A` na `covered` z jedną nazwą testu i `reason` z Design Notes; bez `owner` i `run`.
- Brak odroczeń `medium`/`high`: `deferred-work.md` bez zmian.

## Plan Change Log

## Review Triage Log

### 2026-12-12 — Review pass
- verdicts: 16 findings — high 0, medium 0, low 12, false 4, maybe-false 0
- findings:
  - `[false]` `[reject]` Blind: `launched.KillTree()` w `finally` rzuca `NotSupportedException` przez dubler `ParentMap` — `SystemHostProcess.KillTree` woła tylko `Process.Kill(entireProcessTree: true)`, nie `ParentMap`.
  - `[low]` `[reject]` Blind: uchwyty bez `Dispose`, ping zostaje po awarii testhostu — `SystemHostProcess` nigdy nie woła `Dispose`, więc `ObjectDisposedException` nie wystąpi; wyciek po zabiciu testhostu to `ping -n 600` (około 10 min); poprawka dodałaby straż bez częstego przypadku.
  - `[low]` `[reject]` Blind: test (b) nie sprawdza reszty środowiska ani cytowania argumentów, `CreateNoWindow` — plan wymaga tylko braku `__COMPAT_LAYER` (AD-18); produkt bez `CreateNoWindow` jest decyzją planu (konsola procesu testu).
  - `[low]` `[reject]` Blind: dubler `Win32ProcessSnapshot` może się rozjechać z prawdziwym typem — rozjazd sygnatury albo drugi typ w projekcie daje głośny błąd kompilacji.
  - `[false]` `[reject]` Blind: `covered` bez `owner` i `run` ukrywa żywy check — `tools/coverage-map.schema.md` zakazuje `owner` i `run` przy `covered`; część żywą nazywa `reason` (AD-18).
  - `[low]` `[reject]` Blind: kruche indeksy `h.Posted[2]` i dokładna lista stanów — ten sam wzór ma istniejąca teoria J4; lista stanów jest w macierzy I/O planu.
  - `[low]` `[patch]` Edge: `KillAllAsync` łapie tylko `InvalidOperationException`, a anulowane czekanie zostawia późniejsze dzieci — poprawka: łapie też `Win32Exception`, a zabija wszystkie dzieci przed czekaniem.
  - `[low]` `[patch]` Edge: kod wyjścia porównany z `first.ExitCode` z tego samego `Process` — poprawka: `Assert.NotEqual(0, first.ExitCode)` (zabite dziecko nie kończy się kodem 0).
  - `[low]` `[reject]` Edge: wyjątek po `Process.Start` przed zapisem dziecka zostawia ping — `BeginOutputReadLine` po udanym starcie nie rzuca w tym teście; ping kończy się sam po około 10 min.
  - `[low]` `[reject]` Edge: `finally` testu (b) nie czeka na zabite dzieci — sonda `cmd.exe` kończy się od razu; zabicie to tylko ścieżka awarii.
  - `[low]` `[reject]` Edge: `Kill` w `finally` testu (b) może rzucić `Win32Exception` — dziecko jest już zakończone (`HasExited`), więc gałąź jest martwa w praktyce.
  - `[low]` `[reject]` Edge: wątek tła wcześniejszego testu może wystartować dziecko, gdy zmienna jest ustawiona — kolekcja bez równoległości biegnie sama; teoretyczne.
  - `[low]` `[reject]` Intent: test (a) startuje dziecko przez `RealChildLauncher`, nie przez `ProcessBrowserLauncher` — decyzja planu (Design Notes, 2026-12-12 (auto)); ścieżka obserwatora jest produkcyjna, a `ProcessBrowserLauncher` pokrywa test (b).
  - `[low]` `[reject]` Intent: test (b) woła uruchamiacz bezpośrednio, nie przez `BrowserHost` — powierzchnia, na której produkt usuwa zmienną, jest właśnie `ProcessBrowserLauncher.Start`.
  - `[false]` `[reject]` Intent: przypadek ujemny (b) tylko z inspekcji — mutacja M1 uruchomiona: test (b) czerwony, kod 2 (log `5.4-dev-test-2-M1.log`).
  - `[false]` `[reject]` Intent: zmiany poza listą plików ticketu (`Support.cs`, dubler, link `SystemHostProcess.cs`) — wszystkie są w sekcji Boundaries planu.
- Patch pass: dwie poprawki (Edge 1 i 2) w `BrowserHostTests.RealProcess.cs`; testy z AC 1 zielone po poprawce (log `5.4-dev-test-5.log`, kod 0, 2 passed).

## Design Notes

Decyzja (2026-12-12 (auto), plan 5.4): `BrowserProcess.cs` jest linkowany do `MediaStation.Core.Tests` z dublerem `Win32ProcessSnapshot` w projekcie testów (wzór: `LogOskPort.cs`). Odrzucone: CsWin32 w `MediaStation.Core.Tests` (nowy generator kodu w dużym projekcie testów), `MediaStation.App.Tests` (nie ma `BrowserHost` z interfejsem `IBrowserProcessLauncher` ani `Harness`), wydzielenie `ProcessBrowserLauncher` do osobnego pliku w `src` (zmiana kodu produktu; ticket nazywa tylko link).

Decyzja (2026-12-12 (auto), plan 5.4): test (a) idzie drogą kroku P7 (zabicie, `Failed` z `ProcessExited`, restart J4 z `noSession`, nowy korzeń na pierwszym planie), jak przypadek `processExited` istniejącej teorii, ale z prawdziwym procesem. Uruchamiacz testowy, nie `ProcessBrowserLauncher`: host podaje argumenty przeglądarki, na których prawdziwe dziecko (`ping.exe`) kończy się od razu, a `ProcessBrowserLauncher` nie ma `CreateNoWindow`. Ścieżka obserwatora (`WatchExit`, `SystemHostProcess.WaitForExitAsync`, `ExitCode`) jest produkcyjna. Kafel jest na pierwszym planie, nie w tle (`foreground>failed` zamiast `background>failed`): przyczyna `ProcessExited` i dalsza droga są te same.

Decyzja (2026-12-12 (auto), plan 5.4): test (b) czyta środowisko dziecka przez kod wyjścia `cmd.exe /c if defined`; kontrola przez zwykły `ProcessStartInfo` dowodzi, że sonda widzi zmienną, więc zielony wynik uruchamiacza nie jest pusty. Dziecko uruchamiacza dzieli konsolę procesu testu (`dotnet test` ją ma), więc nie otwiera okna; produktu nie zmieniamy.

Nowe `reason` w mapie (angielski, ASCII):
- `check-browserhost-restart#P7`: `the test kills a real windowless child process started for the tile from outside the host (like Stop-Process); the exit watcher of the host on SystemHostProcess logs processExited with the real exit code and sends ProcessExited, the tile goes to Failed, and RestartApp drops prepareClose with reason noSession on info and brings a new real child to the foreground; the real Edge root, its profile and its foreground window stay in the live check (AD-18)`.
- `check-browserhost-errors#A`: `the test sets __COMPAT_LAYER=DetectorsAppHealth in its own process and starts a child through the real ProcessBrowserLauncher: the child does not get the variable, and a control child started without the launcher does; the version entries are in BrowserHostTests on a fake file; a real Edge that stays alive under DetectorsAppHealth (no relaunch, no processExited) stays in the live check (AD-18)`.

## Verification

Każdy pełny bieg testów: całe wyjście do `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\5.4-dev-test-<k>.log` (albo ścieżki z briefu Deva); w planie ścieżka, kod wyjścia, commit i nazwa każdego czerwonego testu.

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez nowych ostrzeżeń w zmienionych plikach.
- Filtr z AC 1 -- expected: kod 0, 2 passed, 0 skipped; liczby `ping.exe` i `cmd.exe` przed i po bez zmian (AC 3).
- Mutacje M1 i M2 z tym samym filtrem -- expected: jak AC 2; po przywróceniu `git diff --stat -- src` pusty.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~BrowserHostTests&Category!=Desktop"` -- expected: kod 0 (parametr `Harness` nie psuje starych testów).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.4 -LogDir %TEMP%\mediastation-briefs\5.4-gate` w tle, limit ≥ 45 min (około 20-27 min) -- expected: `GATE PASS`, kod 0; `MAP covered=31 live-only=252 gap=2`, `MAPTEST PASS`. Krok `dotnet-test` bramki biegnie `dotnet test --filter "Category!=Desktop"`, więc osobny pełny bieg nie jest potrzebny. `FAIL gate-mutex` = could-not-run, nie czerwień.
- `Select-String` na `<LogDir>\inventory\dotnet.jsonl` dla dwóch nowych nazw -- expected: 2 rekordy `PASS`.
- Przypadek ujemny mapy (AC 5) -- expected: kod 1, linia `FAIL check-browserhost-errors#A: ...`.
- `git diff --stat d0cf79d99a80c3ef82dcbd3a26b3872ac0181502 -- src tools/check-*.ps1 tools/run-gates.ps1 tools/test-coverage-map.ps1` -- expected: pusto.

**Live (not-applicable: live checks off):**
- `tools/check-browserhost-restart.ps1` krok P7 (`Stop-Process` korzenia R4 prawdziwego Edge, `background>failed`, nowy korzeń R5 z oknem na pierwszym planie) i `tools/check-browserhost-errors.ps1` krok A (MediaStation pod `__COMPAT_LAYER=DetectorsAppHealth`, korzeń Edge żywy, brak `processExited`, zrzut ekranu): `not-applicable`, powód `live checks off`; etap weryfikacji też jest wyłączony (`Verification stage: off`).

**Record (plan, ALDER `B760 Pro RS/D4`, 2026-12-12, baza `d0cf79d99a80c3ef82dcbd3a26b3872ac0181502`):**
- Maszyna: `ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`.
- `git merge-base --is-ancestor d0cf79d99a80c3ef82dcbd3a26b3872ac0181502 HEAD`: kod 0; gałąź `ticket/5.4-prawdziwy-proces-potomny-processexited-i-usuniecie`; drzewo czyste.
- `tools/coverage-map.json` na bazie (`ConvertFrom-Json`, liczba według `status`): `covered=29 gap=4 live-only=252`; luki: `check-browserhost-restart#P7`, `check-browserhost-errors#A`, `check-install#6`, `check-moonlight-host#M3`.
- Pełnych biegów testów w planie nie było (brak logów `5.4-plan-test-<k>.log`).

**Dev record (ALDER `B760 Pro RS/D4`, 2026-12-12, baza `d0cf79d99a80c3ef82dcbd3a26b3872ac0181502`; wszystkie logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- `dotnet build tests/MediaStation.Core.Tests` (w `dotnet test`): kod 0, 7 ostrzeżeń, żadne w zmienionych plikach (stare: `OrchestratorLoopTests.cs`, `InstallScriptTests.cs`).
- Filtr z AC 1 na kodzie sprzed commita `c84e9f15`: kod 0, 2 passed, 0 skipped; log `5.4-dev-test-1.log`. Liczba `ping.exe` i `cmd.exe` przed i po: 1 i 1 (AC 3).
- M1 (usunięte `info.Environment.Remove("__COMPAT_LAYER");`), ten sam filtr: kod 2, czerwony tylko `BrowserProcessLauncherTests.The_launched_child_does_not_inherit_the_compat_layer_of_the_host_process`; log `5.4-dev-test-2-M1.log`; po `git restore -- src` pusto. Procesy `ping.exe` i `cmd.exe` przed i po: 1 i 1.
- M2 (usunięte `WatchExit(session, process);`), ten sam filtr: kod 2 po 34,6 s całości (test (a) czerwony po `HangGuard` 30 s, poniżej 60 s); czerwony tylko `BrowserHostTests.The_exit_watcher_reports_a_killed_real_child_and_j4_restarts_the_tile_with_prepare_close_dropped_no_session`; log `5.4-dev-test-3-M2.log`; po `git restore -- src` pusto. Procesy przed i po: 1 i 1.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~BrowserHostTests&Category!=Desktop"` na commicie `c84e9f15`: kod 0, 989 passed, 0 failed; log `5.4-dev-test-4.log`.
- Filtr z AC 1 po poprawce przeglądu (commit `23a7e5f7`): kod 0, 2 passed, 0 skipped; log `5.4-dev-test-5.log`; procesy przed i po: 1 i 1.
- Czerwone testy: tylko w mutacjach M1 i M2 (nazwy wyżej); w biegach bez mutacji brak.
- `tools/run-gates.ps1 -Ref 5.4 -LogDir %TEMP%\mediastation-briefs\5.4-gate` w tle (start 03:33:53, koniec 03:53:52, około 20 min), commit `23a7e5f77799c0d7bdb05a23a1d87038918b327d`, konsola `5.4-gate-console.log`: `GATE PASS` (ostatnia linia; kod wyjścia procesu nie został odczytany osobno), `MAP covered=31 live-only=252 gap=2`, `coverage-map.log` = `MAPTEST PASS`, `DOTNET passed=6404 failed=0 skipped=0 desktopExcluded=110`, `CHECKS runs=14 failed=0`. Brak linii `FAIL`. `__COMPAT_LAYER` usunięte przed bramką (`Remove-Item Env:\__COMPAT_LAYER`).
- `dotnet.jsonl`: 2 rekordy `PASS` dla `...BrowserHostTests.The_exit_watcher_reports_a_killed_real_child_and_j4_restarts_the_tile_with_prepare_close_dropped_no_session` i `...BrowserProcessLauncherTests.The_launched_child_does_not_inherit_the_compat_layer_of_the_host_process`.
- Przypadek ujemny mapy (AC 5): kopia mapy `5.4-map-negative.json` z nazwą `...BrowserProcessLauncherTests.No_such_test`, `tools/test-coverage-map.ps1 -MapPath <kopia> -InventoryDir <LogDir>\inventory`: kod 1, linia `FAIL check-browserhost-errors#A: the test "dotnet:MediaStation.Core.Tests.BrowserProcessLauncherTests.No_such_test" is not in the inventory`, `MAPTEST FAIL: 1 problems`.
- `git diff --stat d0cf79d99a80c3ef82dcbd3a26b3872ac0181502 -- src tools/check-*.ps1 tools/run-gates.ps1 tools/test-coverage-map.ps1`: pusto.
- Pełne biegi testów (`dotnet test` bez filtra nazwy) w tym zadaniu: brak poza bramką; krok `dotnet-test` bramki biegnie `--filter "Category!=Desktop"`.

## Auto Run Result

Etap dev (2026-12-12, ALDER `B760 Pro RS/D4`, route `full` pinned, risk `medium`, review `thorough`). Status jest we front matter (`built`). Blok etapu planu (`ready-for-dev`) zastąpiony tym wynikiem.

**Zmiana:** dwa testy bez okna i bez cechy `Desktop` zamykają luki mapy `check-browserhost-restart#P7` i `check-browserhost-errors#A`. (a) prawdziwe dziecko (`ping.exe`) zabite z zewnątrz: prawdziwy obserwator wyjścia hosta (`SystemHostProcess`) loguje `processExited` z prawdziwym kodem wyjścia i wysyła `ProcessExited`, kafel idzie do `Failed`, `RestartApp` zrzuca `prepareClose` z powodem `noSession` na `info` i startuje nowe dziecko na pierwszym planie. (b) prawdziwy `ProcessBrowserLauncher` nie przekazuje dziecku `__COMPAT_LAYER` (kontrola przez zwykły `ProcessStartInfo` dostaje zmienną), w kolekcji xUnit bez równoległości. Kod produktu bez zmian.

**Pliki:**
- `tests/MediaStation.Core.Tests/BrowserHostTests.RealProcess.cs` (nowy): test (a) i `RealChildLauncher`.
- `tests/MediaStation.Core.Tests/BrowserProcessLauncherTests.cs` (nowy): kolekcja `CompatLayerEnvironment` i test (b).
- `tests/MediaStation.Core.Tests/Win32ProcessSnapshotDouble.cs` (nowy): dubler `Win32ProcessSnapshot`.
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj`: linki `BrowserProcess.cs` i `SystemHostProcess.cs`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs`: parametr `launcher` w `Harness`.
- `tools/coverage-map.json`: dwie pozycje `covered` (`covered=31 live-only=252 gap=2`).
- Plan (ten plik).

**Przegląd (thorough, 4 soczewki):** 16 uwag — high 0, medium 0, low 12, false 4. Poprawki (patch): 2 (`low`): `KillAllAsync` zabija wszystkie dzieci przed czekaniem i łapie też `Win32Exception`; `Assert.NotEqual(0, first.ExitCode)`. Odroczone: 0. Odrzucone: 14, z powodami w `## Review Triage Log`. Commity: `c84e9f1500bd65b74a22af881e1de5399bd95c88` (testy i mapa), `23a7e5f77799c0d7bdb05a23a1d87038918b327d` (poprawka i dziennik przeglądu).

**Rekomendacja przeglądu niezależnego:** `followup_review_recommended: false` (zero poprawek `high`, zero `medium`).

**Weryfikacja:** zapis w `## Verification` (Dev record): AC 1 (2 passed), AC 2 (M1 czerwony tylko test (b); M2 czerwony tylko test (a), 34,6 s), AC 3 (procesy 1 i 1), AC 4 (`GATE PASS`, `MAP covered=31 live-only=252 gap=2`, `MAPTEST PASS`, 2 rekordy `PASS`), AC 5 (kod 1 z linią `FAIL check-browserhost-errors#A`), AC 6 (diff `src` i skryptów pusty). Elementy żywe: `not-applicable`, powód `live checks off`.

**Ryzyka resztkowe:** `ping -n 600` zostaje do 10 minut, gdy testhost zginie przed `finally`; test (b) zależy od konsoli procesu testu (dziecko bez `CreateNoWindow` dzieli ją); żywy Edge pod `DetectorsAppHealth` i prawdziwy korzeń Edge zostają w żywym checku (AD-18).

**Open:** brak.