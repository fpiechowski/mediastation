---
title: 'Błąd configu w okresie próbnym nie odrzuca wersji na stałe (DW-376)'
type: 'bugfix'
ticket: '4'
created: '2026-11-29'
status: built
baseline_revision: '20f35d8d4e25d7e3503e5e838d9fc5b161bc83ef'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: thorough
review_source: pinned
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      `Reject` w `SupervisorRun` nadpisuje nieczytelny `rejected-versions.json` jednym wpisem i gubi wcześniejsze (DW-378).
    evidence: |-
      `Reject` czyta listę przez `ReadRejected(run)`, który dla złego JSON daje pustą listę, i zapisuje `Add(...)` nad plikiem. Istniało przed 14.4 i ma wpis DW-378; `ClearRejected` z 14.4 ma już osłonę (`readable`).
    location: >-
      src/MediaStation.Core/Supervise/SupervisorRun.cs (Reject)
    severity: low
  - summary: >-
      Gdy `child.Kill()` rzuca (po 120 s albo po evencie `ConfigBlocked`), supervisor czeka na wyjście dziecka bez limitu.
    evidence: |-
      Obsługa `superviseChildKillFailed` istnieje od 11.12 i matryca 14.4 zachowuje ją „jak dziś”; event `ConfigBlocked` korzysta z tego samego miejsca. Rozstrzygnęłaby ją sonda, w której zabicie zawodzi na żywym procesie.
    location: >-
      src/MediaStation.Core/Supervise/SupervisorRun.cs (WaitForChildAsync)
    severity: low
---

<intent-contract>

## Intent

**Problem:** W okresie próbnym każdy koniec dziecka bez gotowości to nieudany start, także kod 3 (`AlreadyRunning`) i kod 6 (`ConfigInvalid`). Dziecko trybu głównego przy błędzie configu nie kończy się, tylko pokazuje ekran błędu bez gotowości, więc po 120 s supervisor je zabija. Ręczne N+1 przy złym configu daje więc rollback i wpis `notReady` w `rejected-versions.json`, którego nic nie usuwa, a Updater już nigdy nie oferuje N+1 (DW-376).

**Approach:** Zbuduj decyzję (4) AD-17 „Kody wyjścia i błąd configu w okresie próbnym” (`architecture-mediastation.md` l. 841–846): kod 3 w okresie próbnym to celowy koniec; kod 0 zostaje nieudanym startem; nowy named event `Local\MediaStation.ConfigBlocked.<pid supervisora>` (dziecko go ustawia) albo kod 6 daje od razu nieudany start z powodem `configErrors`. Rollback zapisuje powód startu, który go dał, a ponowne odrzucenie zastępuje wpis. Każda gotowość dziecka usuwa wpisy `configErrors` starsze niż najnowszy zapis pliku w `config\`, a gotowość wersji usuwa jej własny wpis, przed sprzątaniem katalogów.

## Boundaries & Constraints

**Always:**
- Maszyna planowania: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-29. Dev sprawdza maszynę jeszcze raz poleceniem z AGENTS.md i zapisuje ją w `## Implementation Notes`.
- AD-17 „Kody wyjścia i błąd configu w okresie próbnym” jest wiążąca (decyzja (4) wpisu 14.1). Gdy plan albo kod wymaga zmiany tej reguły: HALT `blocked` z pytaniem.
- Zapis listy odrzuconych zostaje atomowy i w data root (adapter `RejectedVersionsFile`, `AtomicFile`). Updater dalej nie oferuje wersji z listy (każdy `reason`).
- Operacje na liście, na czasie configu i na evencie nie rzucają poza swój krok: porażka to wpis, a start, restart, rollback i sprzątanie idą dalej. Listy nieczytelnej supervisor przy gotowości nie nadpisuje.
- Czas tylko przez wstrzyknięty `TimeProvider`; testy z `FakeTimeProvider` i fałszywymi portami.
- Testy .NET: `dotnet test --filter "Category!=Desktop"`, raz (ponownie tylko po zmianie kodu), wyjście do pliku logu. Nowe testy `SupervisorRunTests`, `RejectedVersionsTests` i `UpdaterTests` dla kryteriów 1 i 3 padają na kodzie z bazy (kompilacja albo asercja).
- DW-376 w `deferred-work.md`: `status: done` i jedna linia `Update` z datą, `(auto)`, maszyną i commitem; CRLF zachowany.
- Commity po ścieżkach, po angielsku, bez push i tagów, nigdy `git add -A`. Komentarze w kodzie po angielsku.

**Never:**
- Nie zmieniaj `src/MediaStation.App/Platform/Input/` (wpis 14.6 biegnie równolegle). W `CompositionRoot.cs` zmieniaj tylko l. 135 (argument) i l. 315 (callback mostu).
- Nie zmieniaj udanego handoffu, rollbacku po 3 nieudanych startach z powodem innym niż config, adopcji żywych aplikacji, pliku próby z 14.3 (zapis, odczyt, usunięcie), obserwacji nowego supervisora z 14.2, `VersionCleanup.Plan`, `--apply-version` (dalej nie czyta listy).
- Poza okresem próbnym `ConfigBlocked` nic nie zmienia: kod 6 kończy supervisor jak dziś, dziecko z ekranem błędu żyje.
- Bez zmiany UI i EXPERIENCE (linia po rollbacku nie rozróżnia przyczyny), bez zmiany architektury, bez zmiany `tools/` (`tools/check-supervise.ps1` sprawdza wpisy, które zostają).
- Bez żywego przebiegu: bez `tools/check-*` na żywo, bez aplikacji i Edge, bez konta Netflix, bez zainstalowanej aplikacji i zadań harmonogramu. Bez testów `Category=Desktop`.

## I/O & Edge-Case Matrix

Bieżąca wersja `1.2.3` z `install.json`, `rollbackTo` `1.2.2`; „okres próbny” = `--rollback-to 1.2.2` albo plik próby tej wersji.

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Kod 3 w okresie próbnym | dziecko kończy się kodem 3 bez gotowości, plik próby z licznikiem 1 | `superviseChildExited {pid, exitCode: 3}`, supervisor kończy się kodem 3; bez restartu, bez zapisu pliku próby (licznik zostaje 1), bez zapisu listy | — |
| Kod 0 w okresie próbnym | 3 × kod 0 | rollback jak dziś, wpis `reason: "notReady"` | — |
| Kod 6 w okresie próbnym | 3 × kod 6 | rollback, wpis `reason: "configErrors"`, `superviseVersionRejected {version, reason}` | — |
| Event w okresie próbnym | dziecko ustawia `ConfigBlocked`, żyje | od razu `superviseChildConfigBlocked {pid}` (warn) i zabicie procesu dziecka (bez drzewa), bez czekania 120 s; trzeci taki start: rollback z `configErrors` | błąd zabicia: `superviseChildKillFailed`, jak dziś |
| Powód z ostatniego startu | `Exit(1)`, `Exit(1)`, `Exit(6)` / `Exit(6)`, `Exit(6)`, `Exit(1)` | `configErrors` / `notReady` | — |
| Gotowość i event naraz | oba eventy ustawione | gotowość wygrywa: bez zabicia, koniec okresu próbnego | — |
| Event po wyjściu | dziecko ustawia event i samo kończy się kodem 0 | nieudany start z `configErrors` | — |
| Poza okresem próbnym | event ustawiony / kod 6 | bez zabicia, dziecko żyje / supervisor kończy się kodem 6 | — |
| Ponowne odrzucenie | lista ma `1.2.3` (`notReady`, stare `rejectedAt`) | wpis zastąpiony w tym samym miejscu: nowe `rejectedAt`, `reason`, `failedStarts` | — |
| Gotowość: własny wpis | lista ma `1.2.3` (dowolny powód, dowolna wielkość liter) | wpis usunięty, `superviseRejectCleared {versions: [1.2.3], reason: "versionReady"}`, zapis listy przed sprzątaniem; katalog nie jest usunięty jako odrzucony | błąd zapisu: `superviseRejectClearFailed` (warn), sprzątanie i tak |
| Gotowość: config zmieniony | `1.2.5` `configErrors` z `rejectedAt` T0, czas configu T1 > T0 | wpis usunięty (`reason: "configChanged"`); `1.2.5` > `1.2.3` zostaje na dysku | — |
| Gotowość: config niezmieniony | `configErrors` z `rejectedAt` ≥ czasu configu albo brak plików w `config\` | wpis zostaje, bez zapisu | — |
| Wpis `notReady` innej wersji | `2.0.0` `notReady` | zostaje (sprzątanie usuwa katalog jak dziś) | — |
| Każda gotowość | gotowość 1 z T0 < `rejectedAt`, awaria, gotowość 2 z T3 > `rejectedAt` | druga gotowość usuwa wpis `configErrors` | — |
| Lista nieczytelna / brak | zły JSON / brak pliku | bez zapisu; zły JSON: `rejectedVersionsUnreadable` jak dziś | — |
| Czas configu rzuca | port rzuca | `superviseConfigStampFailed` (warn), reguła (a) pominięta, reguła (b) działa | — |
| Bez instalacji | brak `install.json` | listy nie czyta i nie pisze, czasu configu nie czyta | — |
| Dziecko: snapshot z błędami | strona po `ready` dostaje snapshot z niepustym `configErrors` | jeden callback `onConfigBlocked`; `ReadinessSignal` ustawia `ConfigBlocked` raz (`configBlockedSignaled`); brak supervisora: nic | brak eventu: `configBlockedSignalFailed` (warn) |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Supervise/SupervisorRun.cs` -- `SupervisorPorts` (l. 152): dwa nowe porty na końcu. `RunAsync` (l. 191): `Readiness.Reset()` (l. 209), gałąź okresu próbnego (l. 256–264: dziś każdy kod to `OnFailedStart`), `ShouldRestart` (l. 265). `WaitForChildAsync` (l. 310): wzór zabicia po 120 s (`superviseChildNotReady`, `readiness.IsSet` oszczędza dziecko, `killed`). `NoteReady` (l. 394): `DeleteProbation` + `Cleanup` raz na przebieg. `ReadRejected` (l. 593, nieczytelna = `[]`). `TryRollbackAsync` (l. 628) woła `Reject` (l. 653, 707).
- `src/MediaStation.Core/Supervise/RejectedVersions.cs` -- `Add` (l. 78: dziś zostawia pierwszy wpis, zawsze `NotReady`), `Contains`, `Serialize`, `Parse` (`reason` to dowolny tekst).
- `src/MediaStation.Core/Supervise/SupervisedChild.cs` -- `ReadyEventName` (wzór nazwy).
- `src/MediaStation.Core/Supervise/SupervisorBackoff.cs:28` -- `ShouldRestart`: bez zmian.
- `src/MediaStation.App/Supervise/SupervisorHandoffPlatform.cs:13` -- `NamedReadinessEvent(int supervisorPid)`: event po nazwie `ReadyEventName`.
- `src/MediaStation.App/Supervise/SuperviseMode.cs:21,33–40` -- buduje porty. Plik jest w linkach `MediaStation.App.Tests.csproj` (l. 81).
- `src/MediaStation.App/Supervise/VersionFolderStore.cs:124` -- `RejectedVersionsFile`, `ProbationFileStore`: miejsce na adapter czasu configu (plik w linkach testów, l. 87).
- `src/MediaStation.App/Supervise/ReadinessSignal.cs` -- latch `Signal()`; linkowany w App.Tests (l. 90).
- `src/MediaStation.App/Shell/ShellBridge.cs:47,194–203` -- `onHomeScreen` po pierwszym snapshocie bez `ConfigErrors` na stronie po `ready`; linkowany w Core.Tests (l. 111).
- `src/MediaStation.App/CompositionRoot.cs:135` (`SuperviseMode.Start`), `:315` (`new ShellBridge(..., readiness.Signal)`). `DataPaths.Config` = `<root>\config`.
- `src/MediaStation.App/Update/Updater.cs:332` -- `ReadRejected` czyta listę przy każdym sprawdzeniu: bez zmian.
- Testy: `tests/MediaStation.Core.Tests/SupervisorRunTests.cs` (helper `Run` l. 415, jedyne `new SupervisorPorts`; `FakeLauncher` l. 537, `Step` l. 516, `FakeReadiness` l. 613, `FakeRejected` l. 669), `SupervisorRunProbationTests.cs` (teoria l. 159–176 z `InlineData(3)`; `RunTwoFailuresThen`, `RollbackSequence`; testy sprzątania l. 420–500), `RejectedVersionsTests.cs` (l. 48 „keeps its first entry”), `ShellBridgeTests.cs` (rig l. 47, `HomeScreenCalls`), `tests/MediaStation.App.Tests/ReadinessSignalTests.cs`, `UpdaterTests.cs` (`_rejectedText` l. 36, `A_rejected_version_is_not_offered` l. 273), `VersionFolderStoreTests.cs`, `SupervisedChildTests.cs`, `SupervisorHandoffPlatformTests.cs:198`.

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.Core/Supervise/RejectedVersions.cs` -- stała `ConfigErrors = "configErrors"`; `Add(list, version, rejectedAt, failedStarts, reason)` zastępuje wpis tej wersji (bez wielkości liter) w tym samym miejscu; czysta `ClearOnReady(list, currentVersion, configWrittenAt)` → rekord `(Kept, Removed)` z powodem każdego usuniętego (`versionReady` dla bieżącej wersji, `configChanged` dla `configErrors` z `RejectedAt < configWrittenAt`; `null` czasu: tylko (b)). -- AD-17 „W okresie próbnym”, „Wpis listy znika”.
- [ ] `src/MediaStation.Core/Supervise/SupervisedChild.cs` -- `ConfigBlockedEventName(pid)` = `Local\MediaStation.ConfigBlocked.<pid>`.
- [ ] `src/MediaStation.Core/Supervise/SupervisorRun.cs` -- porty `IReadinessEvent ConfigBlocked` i nowy `IConfigStamp Config` (`DateTimeOffset? LatestWrite()`, może rzucić) jako siódmy i ósmy element `SupervisorPorts`. `RunAsync`: `ConfigBlocked.Reset()` obok `Readiness.Reset()`; w okresie próbnym kod 3 idzie do gałęzi `ShouldRestart` (koniec kodem 3); powód nieudanego startu (`configErrors` przy kodzie 6 albo ustawionym evencie, inaczej `notReady`; start, który rzuca: `notReady`) idzie przez `TryRollbackAsync` do `Reject` i do `superviseVersionRejected {version, reason}`. `WaitForChildAsync`: tylko w okresie próbnym czeka też na `ConfigBlocked`; event przed gotowością: `superviseChildConfigBlocked {pid}` (warn) i `Kill` jak po 120 s; zwraca `ConfigBlocked` (event ustawiony na końcu). `NoteReady`: przy każdej gotowości z `Install` najpierw `ClearRejected` (odczyt bez nadpisania nieczytelnej listy, `ClearOnReady`, zapis tylko przy usunięciu, wpis `superviseRejectCleared {versions, reason}` raz na powód; błędy: `superviseConfigStampFailed`, `superviseRejectClearFailed`, oba warn), potem plik próby i `Cleanup` jak dziś. -- kryteria 1–3.
- [ ] `src/MediaStation.App/Supervise/SupervisorHandoffPlatform.cs` -- `NamedReadinessEvent(string name)`; konstruktor z pid zostaje i woła nowy.
- [ ] `src/MediaStation.App/Supervise/VersionFolderStore.cs` -- `ConfigFolderStamp(configDir) : IConfigStamp`: najnowszy `File.GetLastWriteTimeUtc` plików wprost w katalogu (`TopDirectoryOnly`), `null` bez katalogu albo bez plików.
- [ ] `src/MediaStation.App/Supervise/SuperviseMode.cs` -- parametr `string configDir`; porty `new NamedReadinessEvent(SupervisedChild.ConfigBlockedEventName(pid))` (`using`) i `new ConfigFolderStamp(configDir)`.
- [ ] `src/MediaStation.App/Supervise/ReadinessSignal.cs` -- `SignalConfigBlocked()`: osobny latch, event `ConfigBlockedEventName`, wpisy `configBlockedSignaled` / `configBlockedSignalFailed {supervisorPid, reason}`; wspólna metoda prywatna z `Signal`.
- [ ] `src/MediaStation.App/Shell/ShellBridge.cs` -- opcjonalny parametr `onConfigBlocked` po `onHomeScreen`; w `LogSnapshotPublished` raz, gdy `_pageReady` i `ConfigErrors.Count > 0`.
- [ ] `src/MediaStation.App/CompositionRoot.cs` -- l. 135: argument `Paths.Config`; l. 315: `readiness.SignalConfigBlocked`. Nic więcej.
- [ ] `tests/MediaStation.Core.Tests/SupervisorRunTests.cs` -- `Run` przekazuje `launcher.ConfigBlocked` i `FakeConfigStamp` (parametr `config`); `FakeLauncher.ConfigBlocked` (`FakeReadiness`); kroki `Step.ConfigBlocked(gate)` (ustawia event po starcie, `Kill` kończy -1) i `Step.ConfigBlockedExit(code)`; `FakeConfigStamp` (kolejka wartości, błąd).
- [ ] `tests/MediaStation.Core.Tests/SupervisorRunConfigErrorsTests.cs` (nowy, część `SupervisorRunTests`) -- każdy wiersz macierzy supervisora; w teście „config zmieniony” `FakeFolders.Deleted` bez `1.2.5`.
- [ ] `tests/MediaStation.Core.Tests/SupervisorRunProbationTests.cs` -- teoria l. 159–176 bez `InlineData(3)` (kod 3 ma własny test); asercja `reason` w teście kodu 6 i w jednym teście `notReady`.
- [ ] `tests/MediaStation.Core.Tests/RejectedVersionsTests.cs` -- test l. 48 na „zastępuje wpis w tym samym miejscu”; `Add` z `configErrors` w obie strony; `ClearOnReady`: każdy wiersz gotowości z macierzy (granica `rejectedAt == configWrittenAt` zostaje).
- [ ] `tests/MediaStation.Core.Tests/ShellBridgeTests.cs` -- callback config: raz po snapshocie z błędami na stronie po `ready`, nie przed `ready`, nie dla snapshotu bez błędów; `HomeScreenCalls` wtedy 0.
- [ ] `tests/MediaStation.App.Tests/ReadinessSignalTests.cs`, `SupervisedChildTests.cs`, `VersionFolderStoreTests.cs`, `SupervisorHandoffPlatformTests.cs` -- `SignalConfigBlocked` (raz, bez supervisora nic, brak eventu warn); nazwa eventu; `ConfigFolderStamp` (brak katalogu, pusty, maks z plików, plik w podkatalogu pominięty); `NamedReadinessEvent(name)`.
- [ ] `tests/MediaStation.App.Tests/UpdaterTests.cs` -- wpis `configErrors` nie jest oferowany (`updateCheckNoUpdate {reason: rejected}`, wzór l. 273); po `ClearOnReady` (`_rejectedText` z `Serialize` wyniku) ta sama wersja jest oferowana (`updateAvailable` z tą wersją, wzór l. 185).
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-376: `status: done` i linia `Update` (data, `(auto)`, Dev 14.4, maszyna, commit), CRLF.
- [ ] ten plan -- `## Implementation Notes` (maszyna, decyzje, odstępstwa), `## Verification` z każdą komendą, kodem wyjścia i commitem.

**Acceptance Criteria:**
- Given supervisor `1.2.3` w okresie próbnym i dziecko, które pokazuje ekran błędu configu (event `ConfigBlocked`), when trzy starty kończą się tak, then log ma trzy `superviseChildConfigBlocked`, potem `superviseRollback`, `superviseVersionRejected {reason: configErrors}` i `superviseRolledBack`, bez czekania 120 s (kryterium 1).
- Given dziecko kończy się kodem 3 w okresie próbnym, when supervisor to widzi, then kończy się kodem 3, a plik próby i lista odrzuconych są bez zmian (kryterium 1).
- Given trzy nieudane starty z wyjątkiem, kodem 0 albo 1 lub brakiem gotowości w 120 s, when okres próbny trwa, then rollback i wpis listy są jak na bazie, z `reason: notReady` (kryterium 2).
- Given lista z wpisem `configErrors` starszym niż zapis pliku w `config\`, when dziecko zgłasza gotowość, then wpis znika z `rejected-versions.json` przed sprzątaniem, a Updater z tą listą oferuje tę wersję (kryterium 3).
- Given kod z bazy `20f35d8d`, when nowe testy kryteriów 1 i 3 biegną na nim, then padają (dowód w `## Verification`).

## Implementation Notes

Dev 14.4, 2026-11-29 (auto), ran on UM760 (komenda z AGENTS.md: `MEDIASTATION`, `F7BSI`, `EliteMini Series`). Baza `20f35d8d`, kod w commicie `fd6ca65e`.

- Kod Core: `RejectedVersions` (stała `ConfigErrors`, `VersionReady`, `ConfigChanged`; `Add(..., reason)` zastępuje wpis w miejscu; `ClearOnReady` zwraca `ClearedList(Kept, Removed)`), `SupervisedChild.ConfigBlockedEventName`, `SupervisorRun` (porty `ConfigBlocked` i `Config`/`IConfigStamp` na końcu `SupervisorPorts`; kod 3 w okresie próbnym wychodzi gałęzią `ShouldRestart`; powód `configErrors` przy kodzie 6 albo ustawionym evencie; `WaitForChildAsync` czeka też na event i zabija dziecko jak po 120 s, gotowość wygrywa; `ClearRejected` przy każdej gotowości z `Install`, przed plikiem próby i sprzątaniem).
- Kod App: `NamedReadinessEvent(string name)`, `ConfigFolderStamp`, `SuperviseMode.Start(..., configDir)`, `ReadinessSignal.SignalConfigBlocked` (wspólna metoda `SetOnce` z `Signal`, osobny latch), `ShellBridge` (`onConfigBlocked`), `CompositionRoot` tylko l. 135 i l. 315. `Platform/Input/` bez zmian.
- Decyzje wykonawcze (2026-11-29 (auto), Dev 14.4):
  - `ClearRejected` czyta czas configu tylko gdy lista ma wpis `configErrors`: bez wpisu nie ma pracy na dysku ani ostrzeżeń przy każdej gotowości. Brak wpisu `configErrors` = brak odczytu `LatestWrite`.
  - `ReadRejected` dostał wariant `out bool readable` (plik jest, ale nieczytelny): wtedy `ClearRejected` nie zapisuje, więc zły JSON nie jest nadpisany. Brak pliku to lista pusta i też brak zapisu.
  - Wynik `WaitForChildAsync` ma trzeci element `ConfigBlocked` = `!ready && event ustawiony po wyjściu dziecka`. Dotyczy tylko okresu próbnego, bo poza nim `OnFailedStart` się nie woła.
  - `FakeLauncher` ustawia `ConfigBlocked` po starcie, jak `Readiness`; rekordy `ExitStep` i `WaitStep` mają pole `SetsConfigBlocked` (nazwa `ConfigBlocked` kolidowała ze statyczną metodą `Step.ConfigBlocked`).
- Odstępstwa od planu: brak. Reguła AD-17 (4) bez zmian.
- Dowód „pada przed poprawką”: patrz `## Verification` (kompilacja testów na bazie nie przechodzi: brak `IConfigStamp`, `RejectedVersions.ConfigErrors`, `ConfigFolderStamp`).

## Plan Change Log

## Review Triage Log

### 2026-11-29 — Review pass
- verdicts: 25 findings — high 0, medium 2, low 12, false 11, maybe-false 0
- findings (kolejność: Blind Hunter 1–14, Edge Case Hunter 15–21, Verification Gap 22–24, Intent Alignment 25):
  - `[false]` `[reject]` 1 Ekran błędu configu znika razem z dzieckiem w okresie próbnym — AD-17 wybiera to jawnie („ekran nowej wersji znika razem z dzieckiem”, przyczyna w logu i w `reason`); nie jest to błąd tej zmiany.
  - `[false]` `[reject]` 2 Rollback może nie pomóc przy błędzie configu — AD-17 „Odrzucone” opisuje ten przypadek i go przyjmuje; brak `configErrors` ponownie przy gotowości starej wersji, bo wpis zostaje do zmiany configu.
  - `[false]` `[reject]` 3 Czas zapisu pliku w `config\` może wyczyścić wpis przez zapis samej aplikacji — reguła (a) to dosłownie AD-17; `grep` po `src`: jedyny użytkownik `ConfigDir` to `ConfigFileReader.ReadAll` (odczyt), aplikacja nie zapisuje do `config\`.
  - `[low]` `[reject]` 4 Usunięcie albo przywrócenie pliku configu ze starym czasem nie czyści wpisu — AD-17: „supervisor czyta tylko czasy zapisu”; naprawa to więcej gałęzi (hash, lista nazw) bez udowodnionej potrzeby, a wpis i tak znika przy każdym zapisie pliku.
  - `[low]` `[reject]` 5 Katalog wersji z zachowanym wpisem `configErrors` jest usuwany przez sprzątanie — AD-17: sprzątanie bez zmian (`VersionCleanup.Plan` poza zakresem); koszt to ponowne pobranie po naprawie configu.
  - `[false]` `[reject]` 6 Powód zależy tylko od ostatniego startu — AD-17: powód ma start, który dał rollback; test `The_reason_is_the_one_of_the_start_that_gave_the_rollback` zapisuje tę regułę.
  - `[low]` `[patch]` 7 `ShellBridge` wywołuje `onConfigBlocked` także po zgłoszeniu ekranu głównego (przeładowanie configu) — realne, ale tylko wpis w logu i ustawiony event zdrowego dziecka; poprawka: warunek `!_homeScreenReported` i test (commit `e4476a20`).
  - `[low]` `[defer]` 8 `Reject` nadpisuje nieczytelną listę odrzuconych — istniało przed zmianą i ma wpis DW-378; plan wyłącza `Reject` poza powód.
  - `[false]` `[reject]` 9 Zgodność między wersjami (stare dziecko, stary Updater) — dziecko i supervisor biegną z tego samego katalogu wersji; `RejectedVersions.Parse` przyjmuje dowolny tekst `reason`; AD-17 zapisuje, że starsze dziecko daje `notReady`.
  - `[medium]` `[patch]` 10 Okablowanie ścieżki (`CompositionRoot`, `SuperviseMode`) nie ma testu: pominięty argument kompiluje się i testy jednostkowe wstrzykują własne porty — poprawka: trzy testy źródłowe w `SuperviseModeSourceTests` (commit `e4476a20`).
  - `[low]` `[reject]` 11 `Task.Delay(100)` w teście „bez okresu próbnego” — ten sam wzór mają istniejące testy (`Task.Delay(50)`); test sprawdza brak zdarzenia, a nie czas.
  - `[low]` `[reject]` 12 Stałe powodów usunięcia obok powodów odrzucenia — sama kosmetyka nazw; żaden zapis nie używa stałych usunięcia jako `Reason`.
  - `[false]` `[reject]` 13 Brak aktualizacji dokumentacji i katalogu logów — AD-17 (Winston, 14.1) już opisuje decyzję i nowe wpisy; DW-376 jest zaktualizowany w commicie `35a21374`; zmiana architektury jest poza zakresem.
  - `[false]` `[reject]` 14 Kod 3 zostawia okres próbny nierozwiązany — AD-17: „plik próby zostaje, następny start ciągnie ten sam licznik”.
  - `[low]` `[patch]` 15 (= 7) `onConfigBlocked` po ekranie głównym — ta sama przyczyna, poprawka jak w 7.
  - `[low]` `[reject]` 16 (= 4) Usunięcie albo przywrócenie pliku ze starym czasem — jak w 4.
  - `[false]` `[reject]` 17 (= 3) Zapis do `config\` przez wersję po rollbacku — jak w 3.
  - `[low]` `[defer]` 18 (= 8) `Reject` nadpisuje nieczytelną listę — jak w 8 (DW-378).
  - `[false]` `[reject]` 19 Dziecko, które kończy się, a event ustawia po wyjściu, dostaje `notReady` — `WaitForChildAsync` czyta `ConfigBlocked.IsSet` po `await exitTask`, a dziecko ustawia event przed wyjściem; test `A_child_that_sets_the_config_blocked_event_and_ends_by_itself_with_code_0...` to pokrywa.
  - `[false]` `[reject]` 20 Kod 3 nie zeruje licznika i nic nie loguje — AD-17 zostawia plik próby; wpis `superviseChildExited` jest.
  - `[low]` `[defer]` 21 Nieudane zabicie dziecka po evencie zostawia oczekiwanie na wyjście bez limitu — ta sama obsługa co po 120 s od 11.12 („`superviseChildKillFailed`, jak dziś” w macierzy); istniało przed zmianą.
  - `[medium]` `[patch]` 22 (= 10) Brak testu okablowania `CompositionRoot` l. 135 i 315 oraz `SuperviseMode` — jak w 10.
  - `[low]` `[patch]` 23 (= 7) Config-blocked po ekranie głównym, bez testu kolejności — jak w 7; test `The_config_blocked_callback_does_not_run_after_the_home_screen_was_reported`.
  - `[low]` `[reject]` 24 Test Updatera „oferowana ponownie” woła `ClearOnReady` w teście — plan i kryterium 3 wymagają testu Updatera z listą po usunięciu wpisu; łańcuch supervisor→plik ma `SupervisorRunConfigErrorsTests`.
  - `[false]` `[reject]` 25 Odczytanie R1 kryterium 1 (kod 6 bez wpisu na liście) — kryterium 1 mówi „robi to, co mówi AD-17”, a AD-17 i brief dają `reason: "configErrors"`; opis rozbieżności jest zgodny z planem (Design Notes D1–D8).

## Design Notes

Decyzje planu (każda 2026-11-29 (auto), Plan 14.4, ran on UM760):
- D1 Event `ConfigBlocked` to drugi `IReadinessEvent` w `SupervisorPorts`, a czas configu to nowy port `IConfigStamp`. Powód: testy bez dysku i bez kernel objects, jak lista i plik próby. Odrzucone: odczyt `config\` w Core.
- D2 Kod 3 w okresie próbnym nie woła `OnFailedStart`, więc plik próby zostaje bez zapisu (AD-17: „plik próby zostaje”). Wpis to dzisiejszy `superviseChildExited`.
- D3 Powód rollbacku to powód startu, który dał rollback (AD-17), a nie większość z trzech. Rekord pliku próby nie dostaje powodu.
- D4 Gotowość wygrywa z eventem, gdy oba są ustawione (ten sam wzór co `readiness.IsSet` przed zabiciem po 120 s): dziecko z gotowością działa.
- D5 Czyszczenie listy przy każdej gotowości z `Install`, także poza okresem próbnym; reguła (b) przy każdej gotowości daje ten sam wynik co przy pierwszej (wpis znika raz). `Cleanup` czyta listę z pliku jak dziś: po błędzie zapisu plik dalej odrzuca wersję, więc usunięcie katalogu zgadza się z Updaterem.
- D6 Nowe wpisy (AD-17 ich nie nazywa): `superviseRejectCleared {versions, reason: versionReady | configChanged}` (info), `superviseRejectClearFailed {versions}` (warn, z wyjątkiem), `superviseConfigStampFailed` (warn, z wyjątkiem), `configBlockedSignaled` / `configBlockedSignalFailed` (dziecko, jak `readySignaled`). `superviseVersionRejected` dostaje pole `reason`.
- D7 Porównanie czasu ściśle `RejectedAt < configWrittenAt` (AD: „wcześniejsze niż”), oba w UTC.
- D8 `Add` zastępuje wpis w miejscu (kolejność listy bez zmiany). To zmienia test `RejectedVersionsTests` l. 48: AD-17 mówi „Ponowne odrzucenie wersji zastępuje jej wpis”.

```csharp
// RunAsync, after the handoff branch
var configBlocked = waited.ConfigBlocked || exitCode == (int)ExitCode.ConfigInvalid;
if (run.Policy.IsActive && exitCode != (int)ExitCode.AlreadyRunning) { /* OnFailedStart, reason from configBlocked */ }
else if (!SupervisorBackoff.ShouldRestart(exitCode)) { /* superviseChildExited, return exitCode */ }
```

## Verification

Etap verification: off. Kontrole na żywo: off (decyzja użytkownika 2026-11-29).

**Commands:**
- `git merge-base --is-ancestor 20f35d8d4e25d7e3503e5e838d9fc5b161bc83ef HEAD` -- expected: exit 0.
- `dotnet build MediaStation.slnx -p:SkipWebBuild=true` -- expected: exit 0, bez nowych ostrzeżeń (`web/` się nie zmienia).
- `dotnet test --solution MediaStation.slnx --filter "Category!=Desktop" -p:SkipWebBuild=true *> <tmp>\14.4-test.log` -- expected: exit 0, z nowymi testami z Tasks. Czerwony test: nazwa w planie, porównanie z `master` (znany flake DW-348).
- Dowód „pada przed poprawką”: `git worktree add --detach <tmp>\ms-base-14.4 20f35d8d4e25d7e3503e5e838d9fc5b161bc83ef`, skopiuj tam tylko nowe i zmienione pliki testów (Core i `UpdaterTests.cs`), `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop" -p:SkipWebBuild=true` i to samo dla `tests/MediaStation.App.Tests`, potem `git worktree remove --force` (bez `git stash`) -- expected: exit różny od 0 (kompilacja albo asercje).
- `git diff --stat 20f35d8d4e25d7e3503e5e838d9fc5b161bc83ef -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- expected: kilka linii, nie cały plik.
- `git diff 20f35d8d4e25d7e3503e5e838d9fc5b161bc83ef -- src/MediaStation.App/CompositionRoot.cs src/MediaStation.App/Platform/Input/` -- expected: dwie zmienione linie w `CompositionRoot.cs` (l. 135 i 315), nic w `Platform/Input/`.

**Manual checks (if no CLI):**
- DW-376: `status: done` i nowa linia `Update`.

**Live (not-applicable: live checks off):**
- Ręczne `--apply-version` N+1 przy złym configu (np. zły `update.repo`) na UM760: ekran błędu, `superviseChildConfigBlocked`, rollback, wpis `configErrors`, po poprawie configu gotowość usuwa wpis i Updater znów oferuje N+1: `not-applicable`, powód `live checks off`; idzie do odbioru epiki na UM760.
- Bieg X `tools/check-supervise.ps1` (rollback z `reason: notReady`): `not-applicable`, powód `live checks off`.

**Records (Dev 14.4, ran on UM760, 2026-11-29):**

| Komenda | Exit | Commit | Wynik |
|---------|------|--------|-------|
| `git merge-base --is-ancestor 20f35d8d… HEAD` | 0 | `b671f016` (start) | baza jest przodkiem |
| `dotnet build MediaStation.slnx -p:SkipWebBuild=true` | 0 | `fd6ca65e` | 0 błędów; ostrzeżenia tylko dawne (`OrchestratorLoopTests` CS8602, `PointerInputTests` CA1416, `ApplyVersionRequestWatcherTests` xUnit2031, `ReadinessSignalTests` l. 193 xUnit1031/1051) |
| `dotnet test --solution MediaStation.slnx --filter "Category!=Desktop" -p:SkipWebBuild=true` (log `%TEMP%\14.4-test.log`) | 0 | `fd6ca65e` | 5595 testów, 0 niepowodzeń, 0 pominiętych (Core 1 m 35 s, App 10 s); bez czerwonego testu, więc bez porównania z `master` |
| baza `20f35d8d` + nowe pliki testów: `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop" -p:SkipWebBuild=true` | 1 | `20f35d8d` + testy | nie kompiluje się: `IConfigStamp`, `RejectedVersions.ConfigErrors` bez definicji |
| to samo dla `tests/MediaStation.App.Tests` | 1 | `20f35d8d` + testy | nie kompiluje się: `ConfigFolderStamp`, `SignalConfigBlocked`, `RejectedVersions.ConfigErrors` bez definicji |
| po review (patch): `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&(FullyQualifiedName~ShellBridgeTests\|FullyQualifiedName~SuperviseModeSourceTests)" -p:SkipWebBuild=true` | 0 | `e4476a20` | 40 testów, 0 niepowodzeń |
| po review (patch): `dotnet test --solution MediaStation.slnx --filter "Category!=Desktop" -p:SkipWebBuild=true` (log `%TEMP%\14.4-test2.log`) | 0 | `e4476a20` | 5599 testów, 0 niepowodzeń, 0 pominiętych (Core 1 m 35 s, App 10 s); bez czerwonego testu |
| `git diff -U0 20f35d8d… -- src/MediaStation.App/CompositionRoot.cs src/MediaStation.App/Platform/Input/` | 0 | `fd6ca65e` | dwie zmienione linie w `CompositionRoot.cs` (argument `Paths.Config`, callback `readiness.SignalConfigBlocked`), nic w `Platform/Input/` |
| `git diff --stat 20f35d8d… -- …/deferred-work.md` | 0 | (po commicie docs) | 3 linie (2 dodane, 1 zmieniona), CRLF zachowany |

Audyt macierzy I/O: każdy wiersz ma test, który się uruchomił i przeszedł (`SupervisorRunConfigErrorsTests.cs`, `SupervisorRunProbationTests.cs`, `RejectedVersionsTests.cs`, `ShellBridgeTests.cs`, `ReadinessSignalTests.cs`, `VersionFolderStoreTests.cs`, `SupervisorHandoffPlatformTests.cs`, `UpdaterTests.cs`).

## Auto Run Result

Status: built. Dev 14.4, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), baza `20f35d8d4e25d7e3503e5e838d9fc5b161bc83ef`.

**Zmiana.** AD-17 (4) zbudowane: w okresie próbnym kod 3 to celowy koniec (supervisor kończy się kodem 3, plik próby i lista bez zmian); kod 0 zostaje nieudanym startem (`notReady`); kod 6 albo event `Local\MediaStation.ConfigBlocked.<pid>` (ustawia dziecko po snapshocie z błędami configu) daje nieudany start z `reason: "configErrors"`, a event kończy dziecko od razu (`superviseChildConfigBlocked`), bez 120 s; gotowość wygrywa z eventem. Ponowne odrzucenie zastępuje wpis w miejscu. Każda gotowość z instalacją czyści listę przed sprzątaniem: wpis własnej wersji (`versionReady`) i wpisy `configErrors` starsze niż najnowszy zapis pliku w `config\` (`configChanged`); lista nieczytelna nie jest nadpisywana. Udany handoff, rollback po 3 nieudanych startach z innym powodem i adopcja żywych aplikacji bez zmian. DW-376: `status: done`.

**Pliki.**
- `src/MediaStation.Core/Supervise/RejectedVersions.cs`: stałe powodów, `Add(..., reason)` zastępuje wpis, `ClearOnReady`.
- `src/MediaStation.Core/Supervise/SupervisedChild.cs`: `ConfigBlockedEventName`.
- `src/MediaStation.Core/Supervise/SupervisorRun.cs`: `IConfigStamp`, dwa nowe porty, kod 3, powód odrzucenia, czekanie na event i zabicie, `ClearRejected`.
- `src/MediaStation.App/Supervise/`: `NamedReadinessEvent(string)`, `ConfigFolderStamp`, `SuperviseMode.Start(..., configDir)`, `ReadinessSignal.SignalConfigBlocked`.
- `src/MediaStation.App/Shell/ShellBridge.cs`: `onConfigBlocked` (raz, po `ready`, tylko przed ekranem głównym); `src/MediaStation.App/CompositionRoot.cs`: tylko l. 135 i 315.
- Testy: nowy `SupervisorRunConfigErrorsTests.cs`; zmienione `SupervisorRunTests.cs`, `SupervisorRunProbationTests.cs`, `RejectedVersionsTests.cs`, `ShellBridgeTests.cs`, `SupervisedChildTests.cs`, `SuperviseModeSourceTests.cs`, `ReadinessSignalTests.cs`, `VersionFolderStoreTests.cs`, `SupervisorHandoffPlatformTests.cs`, `UpdaterTests.cs`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-376 `done` (3 linie, CRLF).

**Commity.** `fd6ca65e` (kod i testy), `35a21374` (DW-376, plan, rekordy weryfikacji), `e4476a20` (patch po review), ten commit planu (po nim w gałęzi).

**Review (4 soczewki, thorough).** 25 uwag: high 0, medium 2, low 12, false 11, maybe-false 0. Patche (2 wpisy): okablowanie bez testu (medium: 3 testy źródłowe) i `onConfigBlocked` po ekranie głównym (low: warunek `!_homeScreenReported` i test). Odroczone (2, w `deferred`): `Reject` nadpisuje nieczytelną listę (DW-378), zabicie, które zawodzi, i oczekiwanie bez limitu (istniało od 11.12). Odrzucone: 17 uwag z powodem w logu triażu (wiersze 1–6, 9, 11–14, 16–17, 19–20, 24–25).

**Follow-up review recommended: `false`.** Patche tego przebiegu: 1 wpis `medium` (okablowanie), 1 wpis `low`; brak `high`, mniej niż dwa `medium`.

**Weryfikacja** (szczegóły i komendy w `## Verification`): `dotnet build` exit 0; `dotnet test --solution MediaStation.slnx --filter "Category!=Desktop"` exit 0, 5599 testów, 0 niepowodzeń (po patchu, commit `e4476a20`; przed patchem 5595); testy kryteriów 1 i 3 nie kompilują się na bazie `20f35d8d` (exit 1). Żywe punkty: `not-applicable`, powód `live checks off`; idą do odbioru epiki na UM760.

**Ryzyka szczątkowe.** Reguła „config zmieniony” czyta tylko czasy zapisu plików wprost w `config\` (AD-17): przywrócenie pliku ze starym czasem nie czyści wpisu. Dziecko starsze niż 14.4 nie ustawia eventu, więc jego start z błędem configu to `notReady` (AD-17). Cała ścieżka (żywe N+1 przy złym configu) nie była uruchomiona na żywo (live checks off).
