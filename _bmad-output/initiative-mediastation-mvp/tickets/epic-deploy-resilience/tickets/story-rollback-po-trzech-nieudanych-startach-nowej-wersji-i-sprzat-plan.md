---
title: 'Rollback po trzech nieudanych startach nowej wersji i sprzątanie starszych katalogów wersji'
type: 'feature'
ticket: 12
created: '2026-11-26'
status: 'built'
baseline_revision: '12d3f7ef4e6f2d67fc8878cc0829fc3d72ae5a20'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/tickets/epic-deploy-resilience/tickets/story-wersjonowana-instalacja-handoff-supervisora-przepina-zadanie-plan.md'
warnings: [oversized]
deferred:
  - summary: >-
      Restart Windows albo wylogowanie w okresie próbnym gubi `--rollback-to`, więc zła wersja startuje z zadania bez rollbacku (DW-328).
    evidence: |-
      Akcja zadania ma samo `--supervise` (AD-17), a okres próbny zależy od flagi procesu. Wpis DW-328 w deferred-work.md ma opcje (plik próby w data root albo flaga w akcji zadania).
    location: >-
      src/MediaStation.Core/Supervise/SupervisorRun.cs, RollbackPolicy.cs
    severity: low
---

<intent-contract>

## Intent

**Problem:** Po handoffie 11.11 nowa wersja, która nie dochodzi do ekranu głównego, restartuje się z backoffem bez końca, a zadanie wskazuje na nią; Eliza zostaje przed pulpitem albo pustym oknem (Done when 6, AD-17). Na dysku zostają też wszystkie stare katalogi wersji.

**Approach:** Supervisor z `--rollback-to <poprzednia>` jest w „okresie próbnym”: czysta klasa `RollbackPolicy` w Core (z `TimeProvider`) liczy starty bez gotowości; po 3 z rzędu supervisor zapisuje wersję na liście odrzuconych w data root i robi tym samym kodem handoffu przejście na `<poprzednia>` (bez `--rollback-to`). Po pierwszej gotowości dziecka supervisor usuwa w katalogu instalacji działającego exe starsze i odrzucone katalogi wersji, z osłoną. `tools/check-supervise.ps1` dostaje bieg X z zepsutą N+2.

## Boundaries & Constraints

**Always:**
- Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowana 2026-11-26 w etapie plan komendą z AGENTS.md; każdy etap identyfikuje ją ponownie i zapisuje w planie.
- AD-17 i decyzja Winstona (opis wpisu, d582b88): lista odrzuconych w data root (`<data root>\rejected-versions.json`, obok `audio-muted.json`, poza `config\`, `data\`, `profiles\`, `logs\` i poza katalogami wersji); sprzątanie tylko w katalogu instalacji działającego exe (`InstallContext.InstallRoot`), nigdy pod stałą ścieżką.
- Okres próbny działa tylko, gdy supervisor ma `RollbackTo` i `InstallContext` (jest `install.json`). Kończy go pierwsza gotowość dziecka (`superviseProbationEnded`); potem obowiązuje backoff z 11.11 bez zmian.
- Nieudany start w okresie próbnym = każdy koniec dziecka bez gotowości, który nie jest udanym handoffem: wyjątek przy starcie, dowolny kod wyjścia (także 0, 2, 3, 6, 10, bo nowa wersja, która nie startuje z tą instalacją, jest zła) oraz brak gotowości w `RollbackPolicy.ReadinessTimeout` = 120 s od startu (supervisor zabija wtedy tylko proces dziecka, bez drzewa: przeglądarki i Moonlight żyją do adopcji). Kod 15 najpierw idzie do handoffu jak w 11.11.
- Limit `RollbackPolicy.FailedStartsLimit` = 3. Starty 1 i 2 dają restart z backoffem 11.11 (`supervisorChildExited`, próby 1 i 2, 1000 i 2000 ms); trzeci daje rollback bez czekania.
- Rollback = ta sama ścieżka co handoff (`RepointTask`, `StartSupervisor`, cofnięcie zadania przy `startFailed`): cel `<root>\<RollbackTo>\MediaStation.exe`, akcja zadania `--supervise`, katalog roboczy = katalog wersji, nowy supervisor z `["--supervise"]` (bez `--rollback-to`, więc dobra wersja nie wraca do złej). Cel sprawdza `ApplyVersionTarget.Resolve` (bieżąca wersja odrzucona jako `sameVersion`). Supervisor po udanym rollbacku kończy się 0.
- Zapis listy odrzuconych przed przepięciem zadania; błąd zapisu daje wpis `error` i rollback idzie dalej. Plik: `{ schemaVersion: 1, versions: [ { version, rejectedAt (UTC ISO-8601), reason: "notReady", failedStarts } ] }`, zapis atomowy (`.tmp` + `File.Move(overwrite)`), wersja już na liście nie dubluje się; plik nieczytelny albo zły → traktowany jak pusty (wpis `warn`) i nadpisany. Lista blokuje tylko propozycję Updatera (13); `--apply-version` i handoff jej nie czytają.
- Sprzątanie: raz na proces supervisora, po pierwszym `superviseChildReady`, tylko z `InstallContext`. Kandydaci: bezpośrednie podkatalogi katalogu instalacji z prawidłową nazwą wersji (`VersionFolder.IsValidName`), bez reparse pointów. C = bieżąca; P = najwyższa (precedencja SemVer 2.0) wersja niższa od C, której nie ma na liście odrzuconych. Usuwane: każdy kandydat ≠ C, ≠ P, który jest niższy od C albo jest na liście odrzuconych. Wyższe, nieodrzucone (np. N+1 rozpakowana, a jeszcze nie zastosowana, albo wersja po downgrade) zostają.
- Osłona usuwania: nigdy C ani P; nigdy katalog, pod którym leży exe żywego procesu (dowolnego, ścieżka z `ProcessImagePaths.All()`), a gdy proces o nazwie `MediaStation` nie ma czytelnej ścieżki, sprzątanie nic nie usuwa (`skipped`, `reason: processPathUnknown`); błąd usuwania jednego katalogu daje `warn` i sprzątanie idzie dalej. Nic poza katalogiem instalacji; nigdy pliki (`install.json`) ani katalogi o innej nazwie (`.partial-*`).
- Przełącznik testowy tylko ze zmiennej środowiskowej: `MEDIASTATION_DEBUG_CRASH` (11.3) dostaje opcjonalny sufiks `@<wersja>`; z sufiksem crash jest planowany tylko w zainstalowanym exe, którego katalog wersji ma tę nazwę (`OrdinalIgnoreCase`). Bez sufiksu działa jak dziś. Task Scheduler i supervisor jej nie ustawiają; dziecko dziedziczy ją tylko od procesu, który sam ją ma.
- Nowe wpisy logu wg tabeli w Design Notes. Kod, komentarze, wyjście skryptów po angielsku; plan po polsku. Skrypty w Windows PowerShell 5.1 i pwsh 7.
- Bezpieczeństwo maszyny (kontrola i każdy etap): jak w 11.11 — nigdy nie instalować do `%LOCALAPPDATA%\Programs\MediaStation`; rejestrować, przepinać i usuwać tylko własne zadanie `MediaStation-Check-<unikat>`; zabijać tylko procesy z exe pod `$tmp` (i ich potomków); nie pisać w danych użytkownika poza folderem dowodów (w data root użytkownika nie powstaje `rejected-versions.json`); testy jednostkowe nie wołają Task Schedulera i usuwają katalogi tylko w swoim katalogu tymczasowym; bez certyfikatów i polityk Edge; Netflix tylko jak w krokach 12 i 14.

**Never:** Updater, odczyt listy przy propozycji, przycisk (13, 14); limit restartów po gotowości albo zmiana reguły backoffu 11.11 (DW-325 zostaje otwarty); rollback po restarcie Windows w okresie próbnym (DW-328); zmiana akcji zadania na flagę `--rollback-to`; usuwanie z listy odrzuconych; nowa wiadomość Shell → Core, zmiana `web/`; nowy kod wyjścia; nowa kontrola `tools/check-*.ps1`; przełącznik z pliku w katalogu wersji; `git push`, tagi.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Trzy porażki | `--supervise --rollback-to 1.0.0`, bieżąca 1.0.1, dziecko pada 3× bez gotowości | `supervisorChildExited` próby 1, 2; `superviseRollback {failedStarts 3}`, `superviseVersionRejected`, przepięcie na `1.0.0`, start `1.0.0\MediaStation.exe ["--supervise"]`, `superviseRolledBack`, return 0 | — |
| Dwie i sukces | 2 porażki, trzeci start gotowy | bez rollbacku, `superviseProbationEnded {failedStarts 2}`; późniejsze porażki: backoff 11.11 (próba 1 po gotowym), nigdy rollback | — |
| Bez próby | `--supervise` bez `--rollback-to` albo bez `install.json` | zachowanie 11.11, bez limitu czasu gotowości, bez rollbacku | — |
| Zawieszony start | okres próbny, brak gotowości 120 s | `superviseChildNotReady {pid, timeoutMs}` (warn), kill dziecka, liczy się jako porażka | gotowość ustawiona tuż przed killem → dziecko gotowe, bez killa |
| Rollback pada | cel bez exe / `sameVersion` / brak `taskName` / przepięcie rzuca / start rzuca | `superviseRollbackFailed {reason, version}` (error), okres próbny kończy się, restart tej samej wersji (`supervisorChildExited`, próba 3, 4000 ms) | `startFailed` → zadanie cofnięte na bieżącą (jak 11.11) |
| Lista odrzuconych | brak pliku / plik z `1.0.1` / zły JSON / zapis rzuca | plik z jedną pozycją / bez duplikatu / `rejectedVersionsUnreadable` (warn) i nowy plik / `superviseRejectWriteFailed` (error), rollback dalej | — |
| Sprzątanie | root: `0.9.0`, `1.0.0`, `1.0.1` (C), `1.1.0`, `2.0.0` (odrzucona), `.1.2.0.partial-x`, `install.json` | usunięte `0.9.0`, `2.0.0`; zostają `1.0.0` (P), `1.0.1`, `1.1.0` i reszta | proces z exe pod `0.9.0` → `skipped {reason: processRunning}`; błąd usuwania → `superviseCleanupFailed` (warn) |
| Przełącznik | `dispatcher:0.05@1.0.2`; exe w `<root>\1.0.2` / w `1.0.1` / bez `install.json`; `@zła`; bez `@` | crash / nic / nic / nic / crash jak dziś | — |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Supervise/SupervisorRun.cs` -- pętla 11.11: `RunAsync`, `WaitForChildAsync` (`WhenAny(exit, ready)`, `superviseChildReady`), `TryHandoff` (repoint → start → cofnięcie przy `startFailed`), `Fail`. Tu: okres próbny, timeout, rollback, sprzątanie po gotowości. Wydzielić wspólny krok przełączenia z `TryHandoff` dla handoffu i rollbacku; wpisy handoffu 11.11 bez zmian.
- `src/MediaStation.Core/Supervise/SupervisorBackoff.cs` -- `Next(childWasReady)`, `ShouldRestart`: bez zmian.
- `src/MediaStation.Core/Supervise/SupervisorHandoff.cs` -- `Plan` (`HandoffPlan(TaskName, ExePath, WorkingDirectory, Arguments, RollbackTo)`), `NewSupervisorArguments`. Dodać plan rollbacku z argumentami `["--supervise"]` (np. pole listy argumentów nowego supervisora w `HandoffPlan`).
- `src/MediaStation.Core/Supervise/{ApplyVersionTarget,VersionFolder,InstallContext}.cs` -- reguła celu i nazwy; użyć, nie zmieniać.
- `src/MediaStation.Core/Cli/{CliArgs,StartDecision}.cs` -- `Supervise(RollbackTo)` już parsowane; bez zmian.
- `src/MediaStation.Core/Diagnostics/DebugCrash.cs` (`Parse`, `DebugCrashRequest(Mode, Delay)`), `src/MediaStation.App/Diagnostics/DebugCrashSchedule.cs`, `CompositionRoot.cs:171-174` (planowanie po `StartRun`) -- przełącznik 11.3; test `tests/MediaStation.Core.Tests/DebugCrashTests.cs`.
- `src/MediaStation.App/Supervise/SuperviseMode.cs` -- `Start(app, log, install, stagingDir)`, `ProcessChildLauncher`, `ProcessChild`; `SuperviseModeSourceTests` pilnuje, że plik nie używa `SingleInstance`, `LoadConfig`, `ConfigDir`, `WebView2`, `ShellWindow` — nowe adaptery w osobnym pliku.
- `src/MediaStation.App/Supervise/SupervisorHandoffPlatform.cs` -- `NamedReadinessEvent`, `IHandoffPort`; wzór adaptera.
- `src/MediaStation.App/Platform/System/ProcessImagePaths.cs` -- `All()` (WMI, pid → `ExecutablePath`, pomija procesy bez ścieżki); źródło osłony.
- `src/MediaStation.App/DataPaths.cs` -- dodać `RejectedVersions` (`<root>\rejected-versions.json`).
- `src/MediaStation.App/CompositionRoot.cs:129-135` -- gałąź `StartDecision.Supervise` (dziś bez `RollbackTo`); `_install` z `InstallContextFor` l. 683.
- `tests/MediaStation.Core.Tests/SupervisorRunTests.cs` (fake porty, `FakeTimeProvider`), `SupervisorHandoffTests.cs`; `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj` l. 73-80 -- linki plików App.
- `tools/check-supervise.ps1` -- help kroki l. 10-95, „branches without a live run” l. 97-105; stałe l. 1251-1271 (`$stamp`, `$version = "0.0.0-check.$stamp"`, `$versionNext = "0.0.1-check.$stamp"`, `$installRoot = $tmp\install`, `$dataRoot = $tmp\data`, `$checkLogsDir`); `Complete-Step` l. 1274, `New-Found` l. 1282; `Get-LogSizes` l. 1305; `Start-TestTask` l. 1327; `Close-ShellWindow` l. 1343; dozwolone ostrzeżenia l. 1467-1478; krok 1 (paczki, `$zipNext`) l. 1484-1512; bieg H l. 2027-2134 (rozpakowanie `.partial-<guid>` + `Directory.Move` l. 2034-2038, `--apply-version` przez `Start-Process -Wait -PassThru` l. 2063, 2073, nowa para l. 2098-2117); H2 l. 2136-2210; cleanup `finally` l. 2217-2257; werdykt l. 2259. Funkcje czyste: `Split-SupervisorRuns` l. 171, `Get-RunStartProblems` l. 219, `Get-FailureSequenceProblems` l. 238, `Get-ReadinessProblems` l. 279, `Get-ClosingProblems` l. 307, `Get-HandoffOldRunProblems` l. 723, `Get-HandoffRunProblems` l. 784, `Get-LevelProblems` l. 841, `Get-LogGrowthProblems` l. 869. `-SelfTest` l. 918-1243 (`Assert-Case`, `Assert-One`, `Assert-Has`, `Drop`, `MutateLine`, `InsertAfter`; fixture: 10 biegów, asercja liczby l. 974-975; 199 przypadków).
- `tools/check-audio-tiles.ps1:1021-1022` -- wzór zmiennej środowiskowej dla `Start-Process` (`$env:` → start → `Remove-Item Env:` w `finally`).
- `tools/MediaStation.Checks.psm1` -- `Get-FolderHash` l. 777, `Get-ProcessesUnder` l. 810, `Stop-ProcessesUnder` l. 835, `Find-SupervisorPair` l. 849, `Get-TaskFacts` l. 871, `Get-TaskProblems` l. 892, `Write-CheckConfig` l. 927. Nowa funkcja modułu wymaga wpisu w `$moved` (`tools/check-checks-module.ps1` l. 91) i w `Export-ModuleMember` l. 1400; nowe funkcje lepiej w samym `check-supervise.ps1`.
- `tools/fixtures/check-supervise.fixture.jsonl` -- dane self-testu.
- Bieg X używa kopii N+1 jako N+2: wpis `start` dzieci i supervisora N+2 ma `version` = N+1 (wersja produktu z exe), a nazwa wersji w logach supervisora (`fromVersion`) = nazwa katalogu N+2.

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.Core/Supervise/VersionOrder.cs` (nowy) -- `Compare(string a, string b)` wg precedencji SemVer 2.0 dla nazw z `VersionFolder.IsValidName` (liczby porównywane długością, potem znakami; prerelease niższy od wydania; identyfikatory numeryczne niższe od alfanumerycznych; krótsza lista niższa) -- jedna reguła „starsza wersja” (Updater 13 użyje tej samej).
- [ ] `src/MediaStation.Core/Supervise/RejectedVersions.cs` (nowy) -- `FileName = "rejected-versions.json"`, `Parse(text)` → lista albo powód, `Add(list, version, rejectedAt, failedStarts)`, `Serialize`, `Contains(list, version)` (`OrdinalIgnoreCase`) -- format w Core dla supervisora i Updatera.
- [ ] `src/MediaStation.Core/Supervise/RollbackPolicy.cs` (nowy) -- czysta klasa: konstruktor (`string? rollbackTo`, `bool installed`, `TimeProvider`), `IsActive`, `FailedStartsLimit` 3, `ReadinessTimeout` 120 s, `ReadinessDeadline()` (czas od `TimeProvider` albo null poza próbą), `OnReady()` → koniec próby i liczba porażek, `OnFailedStart()` → `Restart` albo `RollBack(toVersion, failedStarts)`, `OnRollbackFailed()` -- decyzja w jednym miejscu.
- [ ] `src/MediaStation.Core/Supervise/VersionCleanup.cs` (nowy) -- `Plan(currentVersion, folderNames, rejected, busyVersions, bool pathsUnknown)` → `(Kept, Remove, Skipped{version, reason})` wg reguły z Always -- sprzątanie testowalne bez dysku.
- [ ] `src/MediaStation.Core/Supervise/SupervisorHandoff.cs` -- `PlanRollback(install, rollbackTo, fileExists)` → `HandoffPlan` z argumentami nowego supervisora `["--supervise"]`; `Plan` bez zmiany zachowania -- rollback = ten sam handoff.
- [ ] `src/MediaStation.Core/Supervise/SupervisorRun.cs` -- `SupervisorContext` + `RollbackTo`; `SupervisorPorts` + `IRejectedVersionsFile` (`Read()` → tekst albo null, `Write(text)`) i `IVersionFolders` (`List(installRoot)` → nazwy bez reparse pointów, `BusyVersions(installRoot)` → nazwy katalogów z żywym procesem i flaga „ścieżka nieznana”, `Delete(versionDir)`); `IChildProcess.Kill()`; pętla wg macierzy: timeout gotowości w próbie, `superviseProbationEnded`, rollback, sprzątanie raz po pierwszej gotowości; wpisy z Design Notes -- AD-2, AD-17.
- [ ] `src/MediaStation.Core/Diagnostics/DebugCrash.cs` -- `DebugCrashRequest(Mode, Delay, string? Version)`; `Parse` przyjmuje `<tryb>:<s>[@<wersja>]` (zła nazwa po `@` → null); `AppliesTo(request, string? currentVersion)` (bez wersji → true; z wersją → tylko równa nazwa katalogu zainstalowanego exe) -- przełącznik tylko dla N+2.
- [ ] `src/MediaStation.App/CompositionRoot.cs` -- gałąź Supervise przekazuje `RollbackTo` i `Paths.RejectedVersions`; planowanie `DebugCrash` tylko gdy `AppliesTo(crash, _install?.CurrentVersion)` -- jedno miejsce składania.
- [ ] `src/MediaStation.App/DataPaths.cs` -- `RejectedVersions` -- AD-17 „lista odrzuconych w data root”.
- [ ] `src/MediaStation.App/Supervise/SuperviseMode.cs` -- `Start(app, log, install, stagingDir, rollbackTo, rejectedFile)`; `ProcessChild.Kill()` = `process.Kill(entireProcessTree: false)` -- adapter dziecka.
- [ ] `src/MediaStation.App/Supervise/VersionFolderStore.cs` (nowy) -- `IVersionFolders` (katalogi przez `DirectoryInfo`, pomija `ReparsePoint`; zajętość z `ProcessImagePaths.All()` przez porównanie prefiksu `<root>\<wersja>\` `OrdinalIgnoreCase`; proces `MediaStation` bez ścieżki przez `Process.GetProcessesByName` minus te z WMI → „nieznana”; `Directory.Delete(recursive)` z ponowną kontrolą, że cel jest bezpośrednio w katalogu instalacji) i `IRejectedVersionsFile` (zapis atomowy) -- adaptery poza Core.
- [ ] `tests/MediaStation.Core.Tests/` -- `VersionOrderTests`, `RejectedVersionsTests` (pusty, duplikat, zły JSON, `schemaVersion` ≠ 1), `RollbackPolicyTests` (3 porażki → rollback; 2 + gotowość → koniec próby, licznik zerowany, potem nigdy rollback; bez `rollbackTo`/instalacji → nieaktywny; termin = start + 120 s z `FakeTimeProvider`), `VersionCleanupTests` (wiersz „Sprzątanie”, odrzucona P pominięta jako P, downgrade: wyższe zostają, `pathsUnknown` → nic), `SupervisorHandoffTests` (`PlanRollback`), `SupervisorRunTests` (każdy wiersz macierzy: kolejność wywołań portów i wpisów, timeout z kill na fake zegarze, rollback pada ×5, sprzątanie raz, bez sprzątania bez instalacji), `DebugCrashTests` (sufiks), `SuperviseModeSourceTests` (dalej zielone) -- macierz w testach.
- [ ] `tests/MediaStation.App.Tests/` -- link `VersionFolderStore.cs` (i `ProcessImagePaths.cs`, jeśli nie jest linkowany) w csproj; `VersionFolderStoreTests` w katalogu tymczasowym: usuwa tylko wskazany katalog, pomija junction, „omija katalog z żywym procesem” (kopia `%SystemRoot%\System32\ping.exe` w `<tmp>\1.0.0\`, uruchomiona `-n 30 127.0.0.1`, zabita w `finally`), zapis i odczyt listy -- osłona na prawdziwym procesie.
- [ ] `tools/check-supervise.ps1` -- krok 15 bieg X wg Design Notes, cleanup przesunięty na 16; czyste funkcje `Get-RollbackRunProblems`, `Get-VersionFolderProblems`, `Get-LogAppendProblems` (+ `Get-LogSnapshot`: długość i SHA256 każdego pliku); dozwolone ostrzeżenia biegu X; help (krok 15, 16, gałęzie bez żywego przebiegu); `-SelfTest` z przypadkami z Design Notes -- kontrola z `verify`, bez nowej kontroli.
- [ ] `tools/fixtures/check-supervise.fixture.jsonl` -- trzy biegi X (S1 N+1 ze sprzątaniem starej, S2 N+2 z trzema porażkami i rollbackiem, S3 N+1 bez `--rollback-to` ze sprzątaniem N+2); asercja liczby biegów w self-teście -- dane self-testu.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-328 (nowy) i uzupełnienie DW-325 wg Design Notes; `architecture-mediastation.md` AD-17 (punkty „Gotowość” i „Na dysku zostają…”): znacznik `[zbudowane, ticket 11.12, <data> (auto)]` z regułą próby, limitem 120 s, plikiem listy, regułą P i osłoną; osobny commit `docs` z `[ticket 11.12]` i wpis `event` w `.memlog.md` -- reguła „Zmiana AD w budowie”, jak 11.11.

**Acceptance Criteria:**
- Given czyste drzewo na bieżącej maszynie, when `dotnet test MediaStation.slnx`, then 0 błędów (poza zapisanymi `ForegroundTextSinkNotepadTests` i `OskWindowCornerHoverTests`, jeśli gałąź ich nie dotyka), a wśród zielonych są: trzy porażki gotowości z rzędu → rollback; dwie i udany start → bez rollbacku i licznik zerowany; odrzucona wersja zapisana; sprzątanie usuwa tylko starsze i odrzucone katalogi i omija katalog z żywym procesem.
- Given `check-supervise.ps1 -SelfTest` i `check-install.ps1 -SelfTest` w Windows PowerShell 5.1 i pwsh 7, when biegną bez aplikacji i zadań, then każdy przypadek PASS i exit 0; `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 w obu edycjach.
- Given brak działającej MediaStation i wolny mutex, when `check-supervise.ps1` biegnie na żywo (z `-Netflix` albo bez), then `VERDICT PASS` (exit 0) i krok 15 (X) `pass` z: po `--apply-version <root>\N+2` (exit 0) supervisor N+2 z `--rollback-to N+1` ma 3 dzieci bez `readySignaled`, potem `superviseRollback {failedStarts 3}` i `superviseRolledBack`; akcja zadania testowego wskazuje `<root>\N+1\MediaStation.exe`, `--supervise`, katalog N+1; nowy supervisor N+1 z linią poleceń dokładnie `--supervise`, jego dziecko z `snapshotPublished` i `readySignaled` (znacznik ekranu głównego, jak w 11.11; okno na wierzchu zapisane jako pomiar, jak w K); `<tmp>\data\rejected-versions.json` zawiera N+2, a data root użytkownika nie ma tego pliku; w `<root>` z nazw wersji zostają tylko N i N+1 (stara `0.0.0-check.1` usunięta po pierwszej gotowości, N+2 po gotowości po rollbacku); `config\`, `data\`, `profiles\` check data rootu z tym samym hashem, a w `logs\` tylko dopisane linie; kroki 3-14 dalej `pass` (H z `superviseCleanup` bez usunięć).
- Given działająca MediaStation spoza katalogu kontroli albo zajęty mutex, when kontrola startuje, then `VERDICT could not run: <powód>` (exit 2) i nic nie zostaje zatrzymane, przepięte ani usunięte.

## Implementation Notes

Etap dev, 2026-11-26 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), dev w jednej sesji (bez subagenta implementacji, jak każe krok 3). Baseline `12d3f7ef4e6f2d67fc8878cc0829fc3d72ae5a20`.

Zmiany w Core (`src/MediaStation.Core`):
- `Supervise/VersionOrder.cs` (nowy): precedencja SemVer 2.0 dla nazw katalogów wersji, liczby porównywane bez przepełnienia (długość, potem znaki).
- `Supervise/RejectedVersions.cs` (nowy): format `rejected-versions.json` (`Parse`, `Add`, `Contains`, `Serialize`), czas w UTC, `RequestParse<T>` jako wynik.
- `Supervise/RollbackPolicy.cs` (nowy): okres próbny, limit 3 i 120 s, `ReadinessDeadline()` z `TimeProvider`, `OnReady`, `OnFailedStart`, `OnRollbackFailed`.
- `Supervise/VersionCleanup.cs` (nowy): czysty plan sprzątania (C, P, `Remove`, `Skipped` z `processRunning` i `processPathUnknown`).
- `Supervise/SupervisorHandoff.cs`: `PlanRollback`, `HandoffPlan.RollbackTo` jest `string?` (null = rollback), `SupervisorArguments` daje `["--supervise"]` albo `["--supervise", "--rollback-to", x]`. Wspólny `Build` dla obu planów.
- `Supervise/SupervisorRun.cs`: porty `IRejectedVersionsFile`, `IVersionFolders` (z `BusyVersions`), `IChildProcess.Kill()`, `SupervisorContext.RollbackTo`; limit gotowości w `WaitForChildAsync` (`WhenAny` z trzecim zadaniem, `IsSet` sprawdzane przed kill), `NoteReady` (koniec próby i sprzątanie raz), `TryRollback`, `Reject`, `Switch` (wspólny krok handoffu i rollbacku, wpisy handoffu 11.11 bez zmian).
- `Diagnostics/DebugCrash.cs`: sufiks `@<wersja>`, `AppliesTo`.

Zmiany w App (`src/MediaStation.App`): `DataPaths.RejectedVersions`; `CompositionRoot` (`RollbackTo` i plik listy do `SuperviseMode.Start`, `DebugCrash.AppliesTo(crash, _install?.CurrentVersion)`); `Supervise/SuperviseMode.cs` (`Start` z nowymi parametrami, `ProcessChild.Kill()` = `Kill(entireProcessTree: false)`, `ProcessChild` jest `internal` dla testu); `Supervise/VersionFolderStore.cs` (nowy): `IVersionFolders` (junction pominięty, zajętość z WMI, `Delete` tylko bezpośrednio w katalogu instalacji) i `RejectedVersionsFile` (zapis atomowy).

Testy: Core (`VersionOrderTests`, `RejectedVersionsTests`, `RollbackPolicyTests`, `VersionCleanupTests`, `SupervisorRunProbationTests` z każdym wierszem macierzy, `SupervisorHandoffTests`, `DebugCrashTests`) i App (`VersionFolderStoreTests` na prawdziwym katalogu, procesie i junction, `SuperviseStartInfoTests` z prawdziwym `Kill`, `DataPathsTests`). W csproj testów App doszły linki `VersionFolderStore.cs` i `ProcessImagePaths.cs` oraz pakiet `System.Management`.

Kontrola `tools/check-supervise.ps1`: bieg X (krok 15), cleanup przesunięty na krok 16; funkcje `Get-CleanupEntryProblems`, `Get-RollbackRunProblems`, `Get-VersionFolderProblems`, `Get-LogSnapshot`, `Get-LogAppendProblems`, `Get-RejectedFileProblems`; bieg H sprawdza `superviseCleanup` bez usunięć; fixture ma trzy nowe biegi (S1, S2, S3) i wpisy sprzątania w biegu H; self-test 262 przypadki (było 199). Dozwolone ostrzeżenia biegu X: `$AllowedX` i `$AllowedX2` (nazwy wpisów crashu z kodu: `debugCrashScheduled`, `dispatcherUnhandledException`, `lastChanceUnmute`).

Dokumenty (osobny commit `docs`): AD-17 (dwa znaczniki „zbudowane, ticket 11.12”), `.memlog.md` (wpis `event`), DW-328 (nowy) i uzupełnienie DW-325 w deferred-work.md.

Decyzje dev (auto): (1) wpisy `superviseChildNotReady`, `superviseChildKillFailed` (warn) i `superviseProbationEnded` są nowe względem tabeli Design Notes: dwa pierwsze dla limitu czasu, trzeci dla końca próby. (2) Wyjątek trzeciego nieudanego startu (start, który rzuca) idzie do wpisu `superviseRollback`, a nie do osobnego `superviseChildStartFailed`: jedna porażka to jeden wpis. (3) `RejectedVersions.Parse` zwraca powód `badEntry` dla wpisu bez któregokolwiek pola. (4) Bieg X liczy wpis `stop` supervisora S2 z `children[-1].Stop`, bo dziecko, które padło, nie pisze własnego `stop` i splitter przypisuje `stop` supervisora ostatniemu dziecku. (5) Kontrola nie była uruchomiona na żywo: etap E2E robi to w osobnej sesji.

Powtórzenia testów na desktopie: `ForegroundTextSinkNotepadTests` i `OskWindowCornerHoverTests` przeszły w pełnych przebiegach (0 porażek), więc nie ma nazw do zapisania.

## Plan Change Log

## Review Triage Log

### 2026-11-26 — Review pass
- verdicts: 32 findings — high 0, medium 2, low 23, false 7, maybe-false 0
- findings:
  - `[low]` `[reject]` Blind Hunter 1: sprzątanie biegnie w pętli oczekiwania na dziecko, zapytanie WMI bez limitu czasu wstrzymuje obsługę wyjścia dziecka — Opóźnienie o sekundy, nie błąd: wyjście dziecka jest obsłużone po sprzątaniu. WMI jest już gotowe po pierwszej gotowości dziecka. Poprawka (zadanie w tle z limitem) dodaje złożoność, a problem trudno spotkać.
  - `[low]` `[reject]` Blind Hunter 2: nieczytelna lista odrzuconych jest nadpisywana jednym wpisem — Tak każe kontrakt (macierz, wiersz „Lista odrzuconych”: plik zły → pusty, wpis `warn`, nadpisanie). Skutek to ponowna propozycja wersji, a plik pisze tylko supervisor, atomowo.
  - `[low]` `[reject]` Blind Hunter 3: wersja trafia na listę przed sprawdzeniem, że rollback jest możliwy — Kontrakt wymaga zapisu przed przepięciem zadania. Wersja, która 3 razy nie zgłosiła gotowości, jest zła także wtedy, gdy rollback się nie uda. Ponowna propozycja tej samej nazwy po naprawie to zmiana numeru wersji.
  - `[low]` `[reject]` Blind Hunter 4: wyjście użytkownika (kod 0) w okresie próbnym liczy się jako nieudany start — Decyzja planu (auto, Design Notes „Kody zamierzonego końca”). Trzeba trzech zamknięć z rzędu w kilka sekund przed ekranem głównym nowej wersji.
  - `[low]` `[reject]` Blind Hunter 5: zajętość folderu przez porównanie prefiksu bez kanonizacji ścieżek (8.3, prefiks `\\?\`) — Katalog instalacji i ścieżka z WMI mają tę samą postać, bo oba pochodzą z uruchomienia tej samej instalacji; test na prawdziwym procesie przeszedł także z krótką ścieżką `%TEMP%`. Kanonizacja przez długie nazwy dodaje złożoność bez dowodu, że luka występuje.
  - `[medium]` `[patch]` Blind Hunter 6: kill po 120 s tylko z `FakeChild`, nic nie dowodzi, że drzewo procesów zostaje — Prawda (tak samo luka z lensa weryfikacji). Poprawka: `ProcessChild` jest `internal`, test `Kill_ends_the_process_of_the_child_and_leaves_the_processes_under_it_alive` na prawdziwym `cmd.exe` z `ping`.
  - `[low]` `[defer]` Blind Hunter 7: restart Windows w okresie próbnym gubi `--rollback-to` — Znane i zapisane jako DW-328 (`owner: architecture`) oraz w AD-17; dodane do `deferred`.
  - `[low]` `[reject]` Blind Hunter 8: P wybrane z nazwy bez sprawdzenia, że ma `MediaStation.exe` — Katalog bez exe powstaje tylko po przerwanym kopiowaniu spoza produktu. Sprawdzenie exe wymaga nowego wejścia do planu. `PlanRollback` i tak odrzuci cel bez exe (`noExe`).
  - `[low]` `[reject]` Blind Hunter 9: zapis listy bez `Flush(true)`, zostaje `.tmp` po błędzie — Zerowy plik po awarii zasilania daje `notJson`, czyli pustą listę (jedna ponowna propozycja). Kolejny zapis nadpisuje `.tmp`.
  - `[low]` `[reject]` Blind Hunter 10: higiena testów (opóźnienia 50 ms, wiszące zadanie, brak testu nieudanego handoffu w próbie) — Testy na zegarze fałszywym używają krótkich opóźnień tylko dla przypadków „nic się nie dzieje”; wynik pozytywny dowodzą inne asercje. Handoff z kodem 15 w okresie próbnym jest nierealny.
  - `[low]` `[patch]` Blind Hunter 11: podwójny wpis `superviseChildStartFailed` przy starcie, który rzuca, i nieudanym rollbacku (pozostałe dwa punkty: etykieta `listFailed`, `fromVersion` z `plan.RollbackTo`, są poprawne) — Poprawka: wyjątek trafia do wpisu `superviseRollback`, a po nieudanym rollbacku jest jeden wpis z polami `attempt` i `restartInMs`; test `A_start_that_throws_and_a_rollback_that_fails_...`.
  - `[low]` `[reject]` Blind Hunter 12: luźny parsing listy (ujemne `failedStarts`, duplikaty, rozmiar) — Plik pisze tylko supervisor; `Add` nie dubluje. Walidacja zakresów to dodatkowe gałęzie bez ścieżki, która je wywoła.
  - `[low]` `[reject]` Blind Hunter 13: `VersionOrder` przyjmuje zera wiodące (`01.2.3`) — Regułę nazwy ustala `VersionFolder.IsValidName` z 11.11 (jedna reguła dla `install.ps1`). Paczki nie mają zer wiodących.
  - `[low]` `[reject]` Blind Hunter 14: kontrola (pamięć przy logu ponad 2 GB, zmienna środowiskowa u aplikacji S1, kod crashu w stałej) i dokumenty (AD-5, AD-14, styl STE) — Log kontroli ma kilka KB. Aplikacje S1 nie czytają przełącznika. AD nie opisuje zmiennej `MEDIASTATION_DEBUG_CRASH`, więc nie ma czego uzupełnić; sufiks jest w komentarzu `DebugCrash.cs`.
  - `[low]` `[reject]` Edge Case 1: `Kill()` rzuca, a dziecko żyje dalej, więc supervisor czeka bez końca — Jedno dziecko naraz: bez końca procesu nie ma gdzie startować następnego. Wpis `superviseChildKillFailed` zostawia ślad. Kill rzuca tylko wtedy, gdy proces już się kończy.
  - `[low]` `[reject]` Edge Case 2: `Reject` przed `PlanRollback` zostawia bieżącą wersję na liście po nieudanym rollbacku — To samo co Blind Hunter 3.
  - `[low]` `[reject]` Edge Case 3: jeden zły wpis listy kasuje poprzednie wpisy — To samo co Blind Hunter 2.
  - `[low]` `[reject]` Edge Case 4: uśpienie komputera w okresie próbnym zabija zdrową wersję po 120 s zegara ściennego — Trzeba trzech takich startów z rzędu, każdy z uśpieniem przed ekranem głównym.
  - `[low]` `[patch]` Edge Case 5: dwa wpisy `superviseChildStartFailed` dla jednej porażki — Ten sam korzeń co Blind Hunter 11; naprawione razem.
  - `[low]` `[reject]` Edge Case 6: `Busy` i `Normalize` (8.3, dowiązania) — To samo co Blind Hunter 5.
  - `[low]` `[reject]` Edge Case 7: `Directory.Delete` zostawia częściowo usunięty katalog z nazwą wersji — Sprawdziłem poprawkę (zmiana nazwy przed usunięciem) testem na prawdziwym procesie: zmiana nazwy folderu z działającym exe się udaje, więc nic nie daje, a zostawia wieczny katalog `.deleting-*`. Zabezpiecza to wcześniejsza kontrola `Busy`, a nieudany katalog jest ponawiany przy następnym sprzątaniu.
  - `[medium]` `[patch]` Verification gap 1: prawdziwy `ProcessChild.Kill` bez testu — Ten sam korzeń co Blind Hunter 6; test dodany.
  - `[low]` `[patch]` Verification gap 2: `DataPaths.RejectedVersions` bez testu — Poprawka: asercja w `DataPathsTests`.
  - `[low]` `[patch]` Verification gap 3 (inne): brak testu „start rzuca i rollback się nie udaje” — Ten sam korzeń co Blind Hunter 11; test dodany.
  - `[false]` `[reject]` Intent 1: „nieproponowana” nie ma testu po stronie Updatera — Intencja i Never planu wyłączają Updater (wpis 13); ticket zapisuje listę i jej format w Core, a czytanie przy propozycji należy do 13.
  - `[false]` `[reject]` Intent 2: P z reguły SemVer, a nie z `--rollback-to`, zostają też wyższe katalogi — Decyzja planu (auto, Design Notes „Poprzednia (P) z reguły SemVer”) i znacznik w AD-17.
  - `[false]` `[reject]` Intent 3: szerszy wyzwalacz niż „nie zgłosi gotowości” (kod 0, wyjątek przy starcie, limit 120 s) — Decyzje planu (auto), każda z testem jednostkowym i opisem w AD-17.
  - `[low]` `[defer]` Intent 4: okres próbny tylko dla supervisora z `--rollback-to` — To DW-328 (wpis już w `deferred`).
  - `[false]` `[reject]` Intent 5: „ekran główny wersji N+1” dowodzony wpisami logu, okno na wierzchu tylko jako pomiar — Tak mówi plan (krok 15, jak w biegu K); bramką są `snapshotPublished` i `readySignaled`.
  - `[false]` `[reject]` Intent 6: bieg X nie był uruchomiony, fixture jest pisany ręcznie — Etap E2E (`fp-e2e`) uruchamia kontrolę w osobnej sesji; ten etap ma self-test. Fixture odwzorowuje wpisy z kodu.
  - `[false]` `[reject]` Intent 7: hashe `config`, `data`, `profiles` zdjęte po sprzątaniu S1, nie przed — Plan każe zdjąć je po gotowości S1 (cleanup S1 dotyka tylko folderów wersji w katalogu instalacji, nie data root).
  - `[false]` `[reject]` Intent 8: dokumenty AD-17 i memlog to opis zbudowanego, nie część `verify` — Wymaga ich reguła „Zmiana AD w budowie” z planu.

## Design Notes

Decyzje planu (2026-11-26 (auto), etap plan, ran on UM760; Build lead przekaże je w handoffie):
- **Okres próbny tylko po handoffie.** Supervisor wie, że wersja jest nowa, tylko z `--rollback-to` (akcja zadania ma samo `--supervise`, AD-17). Skutek: restart Windows albo wylogowanie w okresie próbnym (sekundy do kilku minut) daje start z zadania bez `--rollback-to` i bez rollbacku: DW-328 (`owner: architecture`, severity low).
- **Limit czasu gotowości 120 s w próbie.** `ReadinessTimeout` to powód, dla którego `RollbackPolicy` ma `TimeProvider` (opis wpisu). Zepsuta wersja, która wisi (biały ekran, ekran błędu configu nowej wersji), też wraca do poprzedniej. Poza próbą limitu nie ma, bo nie ma do czego wracać. 120 s to zapas nad zimnym startem WebView2 na UM760.
- **Kody „zamierzonego końca” w próbie to porażka.** Inaczej nowa wersja, która kończy się `InstallInvalid` albo `InvalidArguments` z tą instalacją, zostawia pulpit i zadanie na złej wersji. Limit 3 ogranicza powtórzenia.
- **Poprzednia (P) z reguły SemVer, nie ze stanu.** Supervisor po rollbacku i po starcie z zadania nie zna wersji, z której przyszedł; reguła „najwyższa niższa, nieodrzucona” daje w każdym z tych przypadków tę samą P i nie wymaga nowego pliku stanu. Wyższe nieodrzucone katalogi zostają, bo Updater (13) rozpakowuje przed `ApplyUpdate`, a po downgrade (H2) wyższa jest drogą powrotu.
- **Odrzucone katalogi są usuwane**, także wyższe, bo `verify` każe zostawić tylko bieżącą i poprzednią. Ręczne `--apply-version` odrzuconej wersji dalej działa (lista dotyczy propozycji, AD-17 „nie jest ponownie proponowana”), ale jej katalog zniknie przy następnej gotowości innej wersji.
- **Osłona szersza niż „proces MediaStation”:** każdy żywy proces z exe w katalogu wersji blokuje jego usunięcie (WMI daje ścieżki, a nazwa procesu nic nie dowodzi). Wyścig ze starym supervisorem po rollbacku (kończy się w ms, gotowość nowego to sekundy) daje co najwyżej `skipped`; katalog zniknie przy następnej gotowości.
- **DW-325 nie jest zamykany.** Powód: (1) `owner: architecture`, a wybór (limit restartów, dolny próg życia po gotowości albo próg 60 s obok gotowości) zmienia AD-2 i AD-17; (2) AD-17 i opis wpisu definiują rollback przez brak gotowości, więc wersja, która dochodzi do ekranu głównego i potem pada co sekundę, nie wraca do poprzedniej; (3) `verify` tego nie wymaga, a zmiana reguły backoffu zmieniłaby oczekiwania biegów K, W, R, A. Dev dopisuje do DW-325 punkt (2) jako drugi skutek.
- **Przełącznik z sufiksem wersji zamiast pliku w paczce.** Brief wymaga przełącznika tylko ze zmiennej. Zmienna dociera do N+2, bo kontrola uruchamia supervisora N+1 przez `Start-Process` (Task Scheduler nie przekazuje zmiennych), a handoff i rollback dziedziczą środowisko supervisora (11.11 usuwa tylko `MEDIASTATION_SUPERVISOR_PID`). Sufiks chroni N+1 po rollbacku. Crash po 50 ms (`dispatcher:0.05@N+2`) wyprzedza gotowość (WebView2, nawigacja, `ready` strony); kontrola to sprawdza (brak `readySignaled` w dzieciach N+2).

Wpisy logu (nowe, `src: supervise`):

| msg | poziom | data |
|---|---|---|
| `superviseChildNotReady` | warn | `pid`, `timeoutMs` |
| `superviseProbationEnded` | info | `version`, `failedStarts` |
| `superviseRollback` | warn | `pid`, `exitCode`, `fromVersion`, `toVersion`, `failedStarts` |
| `superviseVersionRejected` / `superviseRejectWriteFailed` / `rejectedVersionsUnreadable` | info / error / warn | `version` (+ wyjątek) / `reason` |
| `superviseRolledBack` | info | `fromVersion`, `toVersion`, `supervisorPid` (nowy) |
| `superviseRollbackFailed` | error | `reason`, `version` (+ wyjątek) |
| `superviseCleanup` | info | `current`, `previous`, `removed[]`, `skipped[{version, reason}]` |
| `superviseCleanupFailed` | warn | `version`, wyjątek |

Przy rollbacku `superviseTaskRepointed` (11.11) z exe celu.

Kontrola `tools/check-supervise.ps1`, krok 15, bieg X (zawsze, także bez `-Netflix`; bez katalogu N+1 z H → `fail` z powodem):
1. Stałe: `$versionBroken = "0.0.2-check.$stamp"`, `$versionOld = "0.0.0-check.1"` (niższa od N: identyfikator numeryczny 1 < `$stamp`), ich katalogi. `Write-CheckConfig` jak w H (kafelek `native`). `<root>\$versionOld\marker.txt`. Zip N+1 → `<root>\.$versionBroken.partial-<guid>` → `Directory.Move` na `<root>\$versionBroken`.
2. `$env:MEDIASTATION_DEBUG_CRASH = "dispatcher:0.05@$versionBroken"`, `Start-Process $exePathNext -ArgumentList '--supervise' -WorkingDirectory $versionDirNext -PassThru`, `Remove-Item Env:` w `finally`.
3. Para pod N+1 (S1), `snapshotPublished`, `readySignaled`, `superviseCleanup` S1 → `$versionOld` znika, N, N+1, N+2 są. Teraz zdjęcie: `Get-FolderHash` `config\`, `data\`, `profiles\` check data rootu i `Get-LogSnapshot` `logs\`.
4. `Start-Process $exePathNext -ArgumentList '--apply-version', "`"$versionDirBroken`"" -Wait -PassThru` → exit 0.
5. Do 90 s: `superviseRolledBack` w logu; para pod N+1 z linią poleceń kończącą się `--supervise` (S3 ≠ S1), dziecko `snapshotPublished` i `readySignaled`; właściciel okna na wierzchu zapisany jako pomiar, nie bramka (jak w K, `check-supervise.ps1` l. 1567-1571); do 15 s `superviseCleanup` S3 i brak `$versionDirBroken`.
6. Ocena: `Get-RollbackRunProblems` (S1: `start` `[--supervise]` wersja N+1, jedno dziecko gotowe, `superviseCleanup {removed: [$versionOld]}`, `superviseHandoff {fromVersion N+1, toVersion N+2, rollbackTo N+1}`, stop 0; S2: `start` `[--supervise, --rollback-to, N+1]` z `version` N+1, 3 dzieci z `debugCrashScheduled` i bez `readySignaled`, `Get-FailureSequenceProblems` dla 2 restartów (1000, 2000), `superviseRollback {fromVersion N+2, toVersion N+1, failedStarts 3}`, `superviseVersionRejected`, `superviseTaskRepointed` (exe N+1), `superviseRolledBack {supervisorPid S3}`, bez `superviseChildReady`, `superviseCleanup`, `superviseRollbackFailed`, stop 0; S3: `start` `[--supervise]`, dziecko gotowe, `superviseCleanup {removed: [N+2]}`, bez `superviseRollback`), `Get-TaskProblems` na N+1, `Get-VersionFolderProblems` (nazwy wersji w `<root>` = {N, N+1}), lista z N+2 w `<tmp>\data`, brak `rejected-versions.json` w data root użytkownika (`Test-Path` jak przed biegiem), hashe równe, `Get-LogAppendProblems` (każdy plik sprzed zdjęcia ma dłuższą albo równą długość i ten sam SHA256 pierwszych bajtów; nowe pliki dozwolone). Ostrzeżenia: S1 i S3 `mutexAbandoned`, `appIconMissing`; S2 dodatkowo `supervisorChildExited`, `superviseRollback`, `debugCrashScheduled` i wpisy błędu crashu z 11.3 (`dispatcherUnhandledException` i inne, które ścieżka 11.3 pisze; dev bierze nazwy z kodu).
7. Zamknięcie S3 (`Close-ShellWindow`, `Wait-SupervisorEnded`), `Stop-AllOfCheck`.

`-SelfTest` (mutacje po jednym problemie): rollback po 2 porażkach; brak `superviseRollback`; `readySignaled` w dziecku N+2; S3 z `--rollback-to`; S3 bez `superviseCleanup`; `removed` bez N+2; `superviseChildReady` w S2; zły `toVersion`; `Get-VersionFolderProblems` z nadmiarową N+2 i z brakującą N; `Get-LogAppendProblems`: bez zmian, dopisane, ucięte, przepisane o tej samej długości, plik usunięty.

Gałęzie bez żywego przebiegu (tylko testy): limit czasu gotowości z killem, każdy powód `superviseRollbackFailed` i cofnięcie zadania, `superviseRejectWriteFailed`, `rejectedVersionsUnreadable`, `skipped` (`processRunning`, `processPathUnknown`), junction w katalogu instalacji, `superviseCleanupFailed`, rollback po restarcie Windows (DW-328, nie istnieje), kody „zamierzonego końca” w próbie.

Nowe i zmienione wpisy rejestru (dev, format jak DW-327, wolne od DW-328):
- DW-328 (`owner: architecture`, severity low): restart Windows albo wylogowanie w okresie próbnym gubi `--rollback-to`, więc zła wersja startuje z zadania bez rollbacku (backoff bez końca); opcje: plik próby w data root albo flaga w akcji zadania.
- DW-325: dopisać, że rollback 11.12 nie obejmuje wersji, która zgłasza gotowość i potem pada (decyzja planu 11.12 powyżej); status bez zmian.

## Verification

**Commands:**
- `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` -- expected: maszyna zapisana w Implementation Notes.
- `dotnet test MediaStation.slnx` -- expected: 0 błędów; porażki tylko w `ForegroundTextSinkNotepadTests` albo `OskWindowCornerHoverTests` (pulpit w użyciu) zapisane z nazwami i powtórzeniami.
- `cd web; npm run contracts; npm run typecheck` -- expected: exit 0, `web/` bez zmian w git.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1 -SelfTest`, `pwsh -NoProfile -File tools/check-supervise.ps1 -SelfTest`, to samo dla `tools/check-install.ps1 -SelfTest` -- expected: exit 0 w każdym.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1`, `pwsh -NoProfile -File tools/check-checks-module.ps1`, `pwsh -NoProfile -File tools/check-run-entries.ps1` -- expected: exit 0 w każdym.

**E2E (fp-e2e stage):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1 -Netflix` na bieżącej maszynie -- expected: `VERDICT PASS`, exit 0, kroki 0-16 w `steps.jsonl`, krok 15 (X) `pass` z asercjami z AC, kroki 13 (H) i 14 (H2) `pass` (14 może być `notApplicable` z powodem konta); po biegu `Get-ScheduledTask -TaskName 'MediaStation-Check-*'` pusty, brak procesu pod `$tmp`, hash `config\` użytkownika bez zmian, brak `rejected-versions.json` w `%LOCALAPPDATA%\MediaStation`, `Test-Path "$env:LOCALAPPDATA\Programs\MediaStation"` jak przed biegiem; exit 2 z powodem, gdy działa inna MediaStation (wtedy not applicable z tym powodem).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1` -- expected: `VERDICT PASS` (regresja startu pod supervisorem; `superviseCleanup` bez usunięć jest dozwolony).
- Na żywo nie zachodzą (zbiorczy odbiór na UM760): rollback na prawdziwej instalacji `%LOCALAPPDATA%\Programs\MediaStation` z zadaniem `MediaStation`, zepsuta wersja z prawdziwego release'u, adopcja zalogowanego Netflixa i prawdziwego Moonlighta po rollbacku, gałęzie z listy „Gałęzie bez żywego przebiegu”.

**Manual checks (if no CLI):**
- Po E2E: zadanie `MediaStation` (jeśli istnieje) nieruszone; w `%LOCALAPPDATA%\Programs\MediaStation` (jeśli istnieje) te same katalogi wersji co przed biegiem.

## Auto Run Result

Status: built (etap dev, `bmad-build-auto`, route `full`, review `thorough`). Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-26, baseline `12d3f7ef4e6f2d67fc8878cc0829fc3d72ae5a20`, gałąź `ticket/11.12-rollback-po-trzech-nieudanych-startach-nowej`.

**Zmiana.** Supervisor z `--rollback-to` jest w okresie próbnym (`RollbackPolicy`): trzeci start z rzędu bez gotowości (koniec dziecka z dowolnym kodem, start, który rzuca, albo brak gotowości w 120 s i kill samego procesu dziecka) zapisuje wersję w `<data root>\rejected-versions.json` i robi rollback tym samym handoffem do wersji z `--rollback-to` (nowy supervisor bez tej flagi). Po pierwszej gotowości supervisor raz usuwa starsze i odrzucone katalogi wersji w katalogu instalacji działającego exe (`VersionCleanup`, osłona na żywe procesy, junction i nieznane ścieżki). Przełącznik `MEDIASTATION_DEBUG_CRASH` ma sufiks `@<wersja>`. Kontrola `tools/check-supervise.ps1` ma bieg X (krok 15).

**Pliki** (szczegóły w Implementation Notes). Core: `VersionOrder.cs`, `RejectedVersions.cs`, `RollbackPolicy.cs`, `VersionCleanup.cs` (nowe), `SupervisorRun.cs`, `SupervisorHandoff.cs`, `DebugCrash.cs`. App: `VersionFolderStore.cs` (nowy), `SuperviseMode.cs`, `CompositionRoot.cs`, `DataPaths.cs`. Testy Core i App (nowe i zmienione, linki w csproj testów App). Kontrola: `tools/check-supervise.ps1` i `tools/fixtures/check-supervise.fixture.jsonl`. Dokumenty: AD-17, `.memlog.md`, DW-328 i uzupełnienie DW-325.

**Review (thorough, 4 lensy, 32 znaleziska).** high 0, medium 2, low 23, false 7. Poprawione (`patch`, 3 wpisy): medium — test prawdziwego `ProcessChild.Kill` (drzewo procesów zostaje; `ProcessChild` jest `internal`); low — jeden wpis dla porażki startu, który rzuca, przy nieudanym rollbacku (wyjątek w `superviseRollback`, test dodany); low — asercja `DataPaths.RejectedVersions`. Odroczone: DW-328 (restart Windows w okresie próbnym; w `deferred`). Odrzucone z powodem w `## Review Triage Log`: 24 znaleziska (m.in. nadpisanie nieczytelnej listy i zapis przed planem rollbacku wynikają z kontraktu planu; kanonizacja ścieżek, trwałość zapisu listy i zera wiodące w nazwach to koszt bez ścieżki, która je wywoła; zmiana nazwy przed usunięciem katalogu nic nie daje przy działającym exe, co sprawdził test).

**Follow-up review recommended: false.** Pierwszy przebieg, żaden wpis `high` nie został poprawiony, jeden wpis `medium` (dwa znaleziska o tym samym korzeniu) poprawiony. Poprawione wpisy: medium 1, low 2.

**Weryfikacja** (UM760 / MEDIASTATION):
- `dotnet test MediaStation.slnx`: 5071 zielonych, 1 pominięty (`Dw301_burst_measurement_opt_in`, opt-in), 0 porażek; w tym wszystkie wiersze macierzy (`SupervisorRunProbationTests`), `VersionFolderStoreTests` na prawdziwym katalogu, procesie i junction, `Kill` na prawdziwym procesie. `ForegroundTextSinkNotepadTests` i `OskWindowCornerHoverTests` bez porażek.
- `web`: `npm run contracts` i `npm run typecheck` exit 0, `web/` bez zmian w git.
- `check-supervise.ps1 -SelfTest`: 262 przypadki PASS w Windows PowerShell 5.1 i pwsh 7. `check-install.ps1 -SelfTest` (44 przypadki), `check-checks-module.ps1` i `check-run-entries.ps1`: exit 0 w obu edycjach.
- Nie uruchomiono (etap E2E, osobna sesja): `check-supervise.ps1 -Netflix` na żywo i `check-install.ps1`.

**Ryzyka resztkowe.** (1) Bieg X nie był uruchomiony na żywo: jego fixture i oczekiwania pochodzą z kodu (kod wyjścia crashu -532462766, kolejność wpisów, brak własnego `stop` padniętego dziecka). Pierwszy E2E może pokazać różnice w ostrzeżeniach crashu (`$AllowedX2`) albo w hashach `config\`, `data\`, `profiles\` (jeśli aplikacja coś tam zapisuje w trakcie biegu). (2) Okno na wierzchu po rollbacku to pomiar, nie bramka. (3) DW-328 i DW-325 zostają otwarte (`owner: architecture`). (4) Czytanie listy odrzuconych przy propozycji to wpis 13.

## E2E checks

Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). HEAD `30c3fcb82e03cc1a00f76f3b6847f20eba317b46`. Czas: 2026-11-26, 04:58-05:04 (czas lokalny maszyny). Sesja E2E była jedyną na żywej maszynie.

Stan przed biegiem: brak procesu `MediaStation`, brak zadań `MediaStation*`, brak `%LOCALAPPDATA%\Programs\MediaStation`, brak `rejected-versions.json` w `%LOCALAPPDATA%\MediaStation`.

| # | Scenariusz | Komenda / działanie | Wynik | Dowód |
|---|-----------|---------------------|-------|-------|
| 1 | `check-supervise.ps1 -Netflix` na żywo: kroki 0-16, w tym krok 15 (bieg X) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1 -Netflix` | pass (exit 0, `VERDICT PASS`) | Log: `%TEMP%\e2e-1112-supervise.log`; dowody: `%LOCALAPPDATA%\MediaStation\logs\supervise-evidence-20261126045839\steps.jsonl` |
| 2 | Krok 15 bieg X: N+2 zepsuta przez `MEDIASTATION_DEBUG_CRASH=dispatcher:0.05@0.0.2-check.20261126045839`, 3 porażki, rollback, sprzątanie | w ramach 1: `--apply-version` N+2 exit 0; S2 pid 12964, S3 pid 13176 | pass | `steps.jsonl`: `15 run X ... "status":"pass","problems":[]`; S3 pokazał ekran główny (log kontroli 05:02:35-05:02:39) |
| 3 | `rejected-versions.json` w `<tmp>\data` zawiera N+2 | odczyt pliku z folderu dowodów | pass | `{"schemaVersion":1,"versions":[{"version":"0.0.2-check.20261126045839","rejectedAt":"2026-11-26T05:02:35.005Z","reason":"notReady","failedStarts":3}]}` |
| 4 | Kroki 13 (H) i 14 (H2) dalej pass; `superviseCleanup` w H bez usunięć | w ramach 1 | pass | `13 run H ... pass`, `14 run H2 (netflix after a handoff): pass`; krok 16 cleanup: pass |
| 5 | Okno na wierzchu po rollbacku (pomiar, nie bramka) | w ramach 1 | pass (pomiar) | `MEASURED rollback: the window on top belongs to the child` |
| 6 | Po biegu: brak zadań `MediaStation-Check-*`, brak procesów MediaStation, brak `rejected-versions.json` w data root użytkownika, brak `Programs\MediaStation`, pliki użytkownika poza `logs\` bez zmian (hash przed/po) | `Get-ScheduledTask`, `Get-Process`, `Test-Path`, `Get-FileHash` | pass | 0 zadań, 0 procesów, oba `Test-Path` False, 0 różnic w hashach |
| 7 | `check-install.ps1` na żywo (regresja startu pod supervisorem) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1` | pass (exit 0, `VERDICT PASS`) | Log: `%TEMP%\e2e-1112-install.log`; dowody: `%LOCALAPPDATA%\MediaStation\logs\install-evidence-20261126050306` |
| 8 | Gałęzie bez żywego przebiegu (limit czasu gotowości z killem, powody `superviseRollbackFailed`, `superviseRejectWriteFailed`, `rejectedVersionsUnreadable`, `skipped`, junction, `superviseCleanupFailed`, rollback po restarcie Windows, kody zamierzonego końca w próbie) | nie uruchamiane na żywo | not-applicable | Plan (`## Verification`, E2E): pokrywają je testy jednostkowe; rollback na prawdziwej instalacji i prawdziwy Moonlight idą do zbiorczego odbioru na UM760 |

Netflix: kroki 12 i 14 przeszły na koncie bez ekranu `limit`. Nie zrobiono nic ponad to, co robią istniejące kroki.

E2E verdict: pass
