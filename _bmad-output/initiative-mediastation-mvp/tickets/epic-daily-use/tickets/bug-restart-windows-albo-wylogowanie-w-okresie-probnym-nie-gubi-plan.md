---
title: 'Restart Windows albo wylogowanie w okresie próbnym nie gubi drogi powrotu (DW-328)'
type: 'bugfix'
ticket: '3'
created: '2026-11-29'
status: built
baseline_revision: '978fe1a8f19e5e6c86b82d6b63140fc16b03bccb'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** Okres próbny trwa dziś tylko w pamięci supervisora z flagą `--rollback-to`. Akcja zadania ma samo `--supervise`, więc restart Windows albo wylogowanie przed pierwszą gotowością daje supervisora bez okresu próbnego, a zła wersja restartuje się bez końca (DW-328).

**Approach:** Zbuduj decyzję (3) AD-17 „Plik próby” (`architecture-mediastation.md` l. 835–840): plik `<data root>\probation.json` `{ schemaVersion: 1, version, rollbackTo, failedStarts }` z zapisem atomowym. Piszą go handoff (przed przepięciem zadania), supervisor z flagą bez pliku swojej wersji i każdy nieudany start w okresie próbnym. Czyta go supervisor z `install.json` przy starcie. Usuwają go pierwsza gotowość, udany rollback, odrzucony plan rollbacku i nieudany handoff, gdy zadanie wskazuje bieżącą wersję. Stan nieczytelny daje `superviseProbationUnreadable` i brak okresu próbnego bez flagi.

## Boundaries & Constraints

**Always:**
- Maszyna planowania: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-29. Dev sprawdza maszynę jeszcze raz poleceniem z AGENTS.md i zapisuje ją w `## Implementation Notes`.
- AD-17 „Plik próby” jest wiążąca. Nazwy wpisów jak w AD-17: `superviseProbationUnreadable {reason}` (warn), `superviseProbationStale {version}` (info), `superviseProbationWriteFailed` (warn, z wyjątkiem), `superviseProbationDeleteFailed` (warn, z wyjątkiem). Gdy plan albo kod wymaga zmiany tej reguły: HALT `blocked` z pytaniem.
- Operacje na pliku nie rzucają poza swój krok: porażka to wpis, a handoff, restart i rollback idą dalej.
- Czas tylko przez wstrzyknięty `TimeProvider` (także przerwa 200 ms między próbami odczytu); testy z `FakeTimeProvider`.
- Testy .NET: `dotnet test --filter "Category!=Desktop"`, raz (ponownie tylko po zmianie kodu). Nowe testy `SupervisorRunTests` i `RollbackPolicyTests` padają na kodzie z bazy (kompilacja albo asercja).
- DW-328 w `deferred-work.md`: `status: done` i jedna linia `Update` z datą, `(auto)`, maszyną i commitem; CRLF zachowany (`git diff --stat` pokazuje kilka linii).
- Commity po ścieżkach, po angielsku, bez push i tagów, nigdy `git add -A`.

**Never:**
- W `CompositionRoot.cs` zmieniaj tylko gałąź `StartDecision.Supervise` (l. 131–137): wpis 14.10 biegnie równolegle i zmienia inne miejsca.
- Nie zmieniaj udanego handoffu (kolejność i pola wpisów), rollbacku po 3 nieudanych startach, adopcji żywych aplikacji, sprzątania katalogów po pierwszej gotowości (`VersionCleanup`), `RejectedVersions`, `--apply-version`, obserwacji nowego supervisora z 14.2. Dobra wersja po rollbacku startuje bez okresu próbnego.
- Nie buduj reguł kodów 3, 6, 0 i `configErrors` (wpis 14.4). Kod 3 w okresie próbnym zostaje dziś nieudanym startem.
- Nie zmieniaj `tools/` (`tools/check-supervise.ps1` sprawdza wpisy, które zostają; nowe wpisy go nie łamią).
- Bez żywego przebiegu: bez `tools/check-*` na żywo, bez aplikacji i Edge, bez konta Netflix, bez zainstalowanej aplikacji i zadań harmonogramu. Bez testów `Category=Desktop`.

## I/O & Edge-Case Matrix

Bieżąca wersja `1.2.3`, poprzednia `1.2.2`, nowa `1.2.4`; supervisor z `install.json`, jeśli wiersz nie mówi inaczej.

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Restart w okresie próbnym | samo `--supervise`, plik `{1.2.3, 1.2.2, 1}` | `superviseProbationResumed {version, rollbackTo, failedStarts: 1}`; okres próbny z limitem 120 s; plik po starcie 2, potem 3; po trzecim nieudanym starcie `superviseRollback {toVersion: 1.2.2, failedStarts: 3}`, lista odrzuconych, rollback jak dziś, plik usunięty po `superviseRolledBack` | — |
| Licznik 2 z pliku | samo `--supervise`, plik `{1.2.3, 1.2.2, 2}` | pierwszy nieudany start daje rollback | — |
| Licznik nad limitem | plik z `failedStarts: 7` | licznik 3; następny nieudany start daje rollback | — |
| Gotowość | plik czytelny albo nieczytelny, dowolna flaga | pierwsza gotowość przebiegu usuwa plik (raz), potem sprzątanie katalogów jak dziś | błąd: `superviseProbationDeleteFailed`, sprzątanie i tak |
| Bez pliku, bez flagi | brak pliku | jak dziś: bez okresu próbnego, bez zapisu | — |
| Flaga bez pliku | `--rollback-to 1.2.2`, brak pliku | zapis `{1.2.3, 1.2.2, 0}` przy starcie; okres próbny jak dziś | błąd zapisu: `superviseProbationWriteFailed`, okres próbny z flagi trwa |
| Flaga i inny `rollbackTo` | flaga `1.2.2`, plik `{1.2.3, 1.2.1, 2}` | wygrywa flaga, licznik 0, plik zapisany od nowa | jak wyżej |
| Plik innej wersji | plik `{1.2.4, 1.2.3, 0}` | `superviseProbationStale {version: 1.2.4}`, plik usunięty; bez flagi bez okresu próbnego, z flagą zapis nowego pliku | błąd: `superviseProbationDeleteFailed` |
| Odczyt rzuca | `Read` rzuca 3 razy | 3 próby co 200 ms, `superviseProbationUnreadable {reason: readFailed}`, bez okresu próbnego (bez flagi) | druga albo trzecia próba udana: plik działa |
| Treść zła | nie JSON, `schemaVersion` ≠ 1, zła nazwa wersji, zły `rollbackTo`, brak albo ujemny licznik | od razu `superviseProbationUnreadable {reason}`; bez flagi bez okresu próbnego; z flagą okres próbny z flagi i zapis pliku | — |
| Handoff | kod 15, plan OK | zapis `{1.2.4, 1.2.3, 0}` przed `repoint`; potem handoff jak dziś | błąd zapisu: warn, handoff dalej |
| Handoff: przepięcie pada | `taskRepointFailed` | plik usunięty (zadanie wskazuje 1.2.3) | — |
| Handoff: start albo obserwacja pada | `startFailed`, `newSupervisorExited`, `newSupervisorTimeout` | po udanym cofnięciu zadania plik usunięty; po `superviseTaskRestoreFailed` plik zostaje | — |
| Rollback: plan odrzucony | `noExe`, `sameVersion`, `noTaskName` | koniec okresu próbnego, plik usunięty | — |
| Rollback: przyczyna przejściowa | cztery powody z 14.2 | okres próbny trwa, plik zostaje z licznikiem 3 | — |
| Bez instalacji | brak `install.json` | pliku nie czyta, nie pisze i nie usuwa | — |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Supervise/SupervisorRun.cs` -- `SupervisorPorts` (l. 136): nowy port. `RunAsync` (l. 169): tworzy `RollbackPolicy` (l. 184), dwa miejsca `OnFailedStart` (l. 198 start, który rzuca; l. 237 koniec bez gotowości). `NoteReady` (l. 372, flaga `CleanedUp` w `RunState` l. 268). `TryRollbackAsync` (l. 477, lokalne `Fail` l. 504, sukces l. 525). `TryHandoffAsync` (l. 564, plan l. 588, `SwitchAsync` l. 596). `SwitchAsync` (l. 648) i `RestoreTask` (l. 709, dziś `void`). `SwitchFailure` (l. 796).
- `src/MediaStation.Core/Supervise/RollbackPolicy.cs` -- konstruktor (l. 39), `_failedStarts`, `Math.Min` w `OnFailedStart` (l. 77). Brak publicznego `RollbackTo`.
- `src/MediaStation.Core/Supervise/RejectedVersions.cs` i `HandoffRequest.cs` -- wzór formatu: `RequestParse<T>`, powody `notJson`, `notAnObject`, `badSchemaVersion`; `VersionFolder.IsValidName`.
- `src/MediaStation.App/Supervise/VersionFolderStore.cs` (l. 124) -- `RejectedVersionsFile`: wzór adaptera (zapis `AtomicFile`). Plik już jest w linkach `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj` (l. 85).
- `src/MediaStation.App/Supervise/SuperviseMode.cs` (l. 21, 34–40) -- buduje porty.
- `src/MediaStation.App/CompositionRoot.cs:135` -- jedyna linia do zmiany (argument ścieżki).
- `src/MediaStation.App/DataPaths.cs` -- `RejectedVersions` (l. 40); test `tests/MediaStation.App.Tests/DataPathsTests.cs:34`.
- `tests/MediaStation.Core.Tests/SupervisorRunTests.cs` -- helper `Run` (l. 415, jedyne miejsce testów z `new SupervisorPorts`), `CountingTimeProvider` (l. 449; timery z `dueTime` 120 s i 250 ms liczone osobno), fałszywe `FakeLauncher`, `FakeRejected`, `FakeFolders`, `FakeHandoff` (`Calls`).
- `tests/MediaStation.Core.Tests/SupervisorRunProbationTests.cs` (`RollbackSequence`, `RunTwoFailuresThen`) i `SupervisorRunHandoffTests.cs` -- wzory testów okresu próbnego i handoffu.
- `tests/MediaStation.Core.Tests/RollbackPolicyTests.cs` -- helper `Policy` (l. 9).
- `tests/MediaStation.App.Tests/VersionFolderStoreTests.cs` (l. 226–253) -- testy `RejectedVersionsFile` (wzór).
- `tools/check-supervise.ps1` -- tylko do odczytu (D11).

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Supervise/ProbationFile.cs` (nowy) -- rekord `ProbationRecord(Version, RollbackTo, FailedStarts)`; `ProbationFile.FileName = "probation.json"`, `SchemaVersion = 1`, `Parse` (`RequestParse<ProbationRecord>`, powody D2) i `Serialize`; czysta `ProbationStart.Resolve(flagRollbackTo, currentVersion, read)` według Design Notes; port `IProbationFile` (`Read` → tekst albo `null`, `Write`, `Delete`; każdy może rzucić). -- AD-17 „Plik próby”.
- [x] `src/MediaStation.Core/Supervise/RollbackPolicy.cs` -- parametr `int failedStarts = 0` (ucięty do 0…`FailedStartsLimit`) i właściwość `RollbackTo`. -- licznik z pliku.
- [x] `src/MediaStation.Core/Supervise/SupervisorRun.cs` -- `IProbationFile Probation` jako szósty element `SupervisorPorts`; stała `ProbationReadRetry` = 200 ms i 3 próby. Przy starcie (tylko z `Install`): odczyt, `Resolve`, wpisy i operacje z planu startu, potem polityka z `RollbackTo` i licznikiem planu. Po każdym `OnFailedStart` w okresie próbnym zapis pełnego rekordu (D5). `NoteReady`: pierwsza gotowość przebiegu usuwa plik przed `Cleanup` (D8). `TryRollbackAsync`: usunięcie po `superviseRolledBack` i przy powodzie, który nie jest przejściowy. `TryHandoffAsync`: zapis `{version, plan.RollbackTo, 0}` przed `SwitchAsync`; `SwitchFailure` dostaje `TaskOnCurrent` (`taskRepointFailed` albo udane `RestoreTask`, które zwraca `bool`); porażka handoffu z `TaskOnCurrent` po udanym zapisie usuwa plik (D9). -- kryteria 1–4.
- [x] `src/MediaStation.App/Supervise/VersionFolderStore.cs` -- `ProbationFileStore(path) : IProbationFile` obok `RejectedVersionsFile`: `Read` (`null` bez pliku), `Write` (katalog + `AtomicFile`), `Delete` (`File.Delete`, brak pliku to nie błąd).
- [x] `src/MediaStation.App/DataPaths.cs` -- `Probation` = `<root>\probation.json` (z `ProbationFile.FileName`).
- [x] `src/MediaStation.App/Supervise/SuperviseMode.cs` -- parametr `string probationFile`, port `new ProbationFileStore(probationFile)`.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- l. 135: dodaj argument `Paths.Probation`. Nic więcej.
- [x] `tests/MediaStation.Core.Tests/ProbationFileTests.cs` (nowy) -- `Parse` (poprawny plik, każdy powód z D2, wielkość liter w nazwie), `Serialize` w obie strony, `Resolve` dla każdego wiersza macierzy startu.
- [x] `tests/MediaStation.Core.Tests/RollbackPolicyTests.cs` -- licznik 2 z pliku: pierwszy `OnFailedStart` to `RollBack(…, 3)`; licznik 7: 3 i `RollBack`; licznik ujemny: 0; `RollbackTo`.
- [x] `tests/MediaStation.Core.Tests/SupervisorRunTests.cs` -- `Run` z parametrem `FakeProbation? probation`; `CountingTimeProvider` liczy timery `ProbationReadRetry` osobno; `FakeProbation` (tekst, błędy `Read` dla n pierwszych prób, błąd `Write` i `Delete`, lista zapisów, usunięć i wspólna lista wywołań z `FakeHandoff.Calls` dla kolejności).
- [x] `tests/MediaStation.Core.Tests/SupervisorRunProbationFileTests.cs` (nowy, część klasy `SupervisorRunTests`) -- każdy wiersz macierzy I/O; przy restarcie: kolejność wpisów `RollbackSequence` z `superviseProbationResumed` na początku, zapisy liczników [2, 3], argumenty startu po rollbacku tylko `--supervise`, kod 0; przy handoffie: `write` przed `repoint`.
- [x] `tests/MediaStation.App.Tests/VersionFolderStoreTests.cs` i `DataPathsTests.cs` -- `ProbationFileStore` na katalogu tymczasowym (brak pliku → `null`, zapis tworzy katalog, brak `.tmp` po zapisie, usunięcie brakującego pliku nie rzuca); ścieżka `C:\r\probation.json`.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-328: `status: done` i linia `Update` (data, `(auto)`, Dev 14.3, maszyna, commit), CRLF.
- [x] ten plan -- `## Implementation Notes` (maszyna, decyzje, odstępstwa), `## Verification` z każdą komendą, kodem wyjścia i commitem.

**Acceptance Criteria:**
- Given handoff na `1.2.4` bez gotowości nowej wersji i plik próby po nim, when supervisor `1.2.4` startuje z samym `--supervise` (restart Windows), then log ma `superviseProbationResumed` z tym samym `rollbackTo` i licznikiem, a trzeci nieudany start łącznie przed restartem i po nim daje `superviseRollback`, `superviseVersionRejected` i `superviseRolledBack` do `1.2.3` (kryteria 1 i 2).
- Given zapisany plik próby, when dziecko zgłasza pierwszą gotowość, then log ma `superviseProbationEnded`, plik znika, a następny start z samym `--supervise` nie ma okresu próbnego (kryterium 3).
- Given plik, którego nie da się przeczytać, when supervisor startuje bez flagi, then log ma `superviseProbationUnreadable {reason}`, a trzy nieudane starty dają sam backoff bez rollbacku; bez pliku i bez flagi wpisy i kody są jak na bazie (kryterium 4).
- Given kod z bazy `978fe1a8`, when nowe testy `SupervisorRunTests` i `RollbackPolicyTests` biegną na nim, then padają (dowód w `## Verification`).

## Implementation Notes

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series), sprawdzona poleceniem z AGENTS.md na starcie dev, 2026-11-29. Baza `978fe1a8f19e5e6c86b82d6b63140fc16b03bccb`; `git merge-base --is-ancestor` exit 0. Kod w commicie 671ee0d8.

Zbudowane wg Tasks & Acceptance, bez zmiany `<intent-contract>` i bez odstępstw od AD-17 „Plik próby”:
- `ProbationFile.cs` (nowy): `ProbationRecord`, `ProbationFile.Parse/Serialize` (powody D2), `ProbationRead` (`None`, `Unreadable`, `Parsed`), `ProbationStartPlan` i czysta `ProbationStart.Resolve` według szkicu z Design Notes (D3, D4).
- `RollbackPolicy`: parametr `failedStarts` (ucięty do 0…3) i właściwość `RollbackTo`.
- `SupervisorRun`: port `IProbationFile` (szósty element `SupervisorPorts`), `StartProbationAsync` (odczyt do 3 prób co 200 ms tylko przy wyjątku `Read`, `Resolve`, wpisy `superviseProbationUnreadable`, `superviseProbationStale`, `superviseProbationResumed`, zapis przy fladze), `OnFailedStart(run)` zapisuje pełny rekord po każdym nieudanym starcie w okresie próbnym (D5, przed backoffem i rollbackiem), `NoteReady` usuwa plik raz przed sprzątaniem (D8), `TryRollbackAsync` usuwa plik po `superviseRolledBack` i po odrzuconym planie (D10), `TryHandoffAsync` pisze `{nowa, bieżąca, 0}` przed `SwitchAsync` i usuwa plik po porażce z `TaskOnCurrent` (D9); `RestoreTask` zwraca `bool`.
- `VersionFolderStore.cs`: `ProbationFileStore`; `DataPaths.Probation`; `SuperviseMode` (parametr `probationFile`); `CompositionRoot.cs` l. 135: jedna zmieniona linia w gałęzi `StartDecision.Supervise` (`git diff` potwierdza).
- Decyzja (2026-11-29 (auto), Dev 14.3): wpis `superviseProbationResumed` loguje `failedStarts` po ucięciu do limitu (3 dla pliku z 7), bo to licznik, z którym działa okres próbny (D7).
- Decyzja (2026-11-29 (auto), Dev 14.3): w testach handoffu użyto `Step.Exit(15)`, nie `ReadyExit(15)`, bo dziecko z gotowością kasowałoby plik przed handoffem (pierwsza gotowość) i zaciemniało kolejność wywołań.
- Po przeglądzie (patch): przejściowa porażka rollbacku zapisuje rekord od nowa z licznikiem na limicie (supervisor wersji powrotu mógł skasować plik jako nieaktualny, zanim zginął); `ProbationFileStore.Delete` połyka `DirectoryNotFoundException`; komentarze w kodzie po angielsku; testy: `sameVersion` jako powód odrzuconego planu, trzy powody przejściowe, okres próbny wznowiony z limitem 120 s, pierwsza gotowość bez pliku.
- DW-328 w `deferred-work.md`: `status: done` i jedna linia `Update` (CRLF zachowany, 2 dodane linie, 1 zmieniona).
- Bez żywego przebiegu, bez zmian w `tools/` (D11), bez testów `Category=Desktop`.

## Plan Change Log

## Review Triage Log

### 2026-11-29 — Review pass
- verdicts: 22 findings — high 0, medium 0, low 18, false 4, maybe-false 0
- findings:
  - `[low]` `[patch]` Blind: `ProbationFileStore.Delete` rzuca `DirectoryNotFoundException`, gdy brak katalogu data root — `File.Delete` tak robi; fix: złap ten wyjątek, test z brakującym katalogiem (grupa z trzema następnymi i z `Delete` z gap).
  - `[low]` `[patch]` Blind: pierwsza gotowość bez pliku woła `Delete` i przy braku katalogu loguje fałszywy `superviseProbationDeleteFailed` — ten sam korzeń co wyżej; D2 w planie każe wołać `Delete` zawsze, więc poprawiono adapter; dodano test „gotowość bez pliku”.
  - `[false]` `[reject]` Blind: nieczytelny plik wyłącza rollback, supervisor mógłby wziąć poprzednią wersję z `install.json` — AD-17 „Stan nieczytelny”: „Nie zgaduje wersji powrotu”; reguła wiążąca, a `install.json` nie zna poprzedniej wersji.
  - `[low]` `[reject]` Blind: nieaktualny plik jest kasowany, potem zapisywany od nowa (okno bez pliku) — macierz i AD każą kasować z wpisem `superviseProbationStale`; okno to jeden zapis, a naprawa zmienia ustaloną kolejność.
  - `[low]` `[reject]` Blind: zapis handoffu zastępuje rekord bieżącej wersji, a nieudany handoff go kasuje — AD-17 „Zapis” i „Usunięcie” mówią to wprost (D5: następny nieudany start pisze plik od nowa); okno to backoff do 30 s po porażce handoffu w wersji jeszcze nie gotowej.
  - `[false]` `[reject]` Blind: `TaskOnCurrent` to zgadywanie przy `taskRepointFailed` — AD-17 „Usunięcie”: „przepięcie się nie udało” znaczy zadanie na bieżącej wersji; przepięcie to jedna zmiana akcji.
  - `[low]` `[reject]` Blind: flaga i plik z tym samym `rollbackTo` zachowują licznik bez wpisu — AD-17 „Odczyt” każe tak; to diagnostyka kosmetyczna, a pole `failedStarts` wchodzi do każdego `superviseRollback`.
  - `[false]` `[reject]` Blind: wyścig `File.Exists`/`ReadAllText` daje `readFailed` — `FileNotFoundException` jest wyjątkiem `Read`, więc ponowienie po 200 ms widzi brak pliku (`None`); trzy próby wystarczają.
  - `[low]` `[reject]` Blind: licznik timerów testów odróżnia je po czasie (200 ms) — dotyczy tylko testów, stałą wspólną z kodem (`SupervisorRun.ProbationReadRetry`), więc zmiana stałej zmienia też test.
  - `[low]` `[patch]` Blind: komentarze z odsyłaczami „Zapis”, „Usuniecie”, „Odczyt” po polsku, brak opisu `IProbationFile.Write` — przepisano na angielskie odsyłacze i dodano opis; wpis do katalogu wpisów (AD) zrobił wpis 14.1.
  - `[low]` `[patch]` Edge: przejściowa porażka rollbacku po starcie supervisora wersji powrotu: ten supervisor kasuje plik jako nieaktualny (`superviseProbationStale`) i ginie, więc plik znika mimo reguły „Błąd rollbacku” — zapis rekordu od nowa z licznikiem na limicie w gałęzi przejściowej `Fail`; test z trzema powodami (`startFailed`, `taskRepointFailed`, `newSupervisorExited`).
  - `[low]` `[reject]` Edge: nieudane kasowanie przy gotowości bez ponowienia — AD-17 „Usunięcie”: błąd usunięcia to `superviseProbationDeleteFailed`, „ryzyko przyjęte”.
  - `[low]` `[patch]` Edge: `Delete` przy braku katalogu — ten sam korzeń co pierwszy wiersz.
  - `[low]` `[reject]` Edge: rekord bieżącej wersji zastąpiony przez handoff i skasowany po porażce — duplikat wiersza 5 (AD-17, D5).
  - `[false]` `[reject]` Edge: nieudany zapis handoffu zostawia nieaktualny plik, gdy nie wolno go skasować — to własny plik bieżącej wersji, więc ma zostać (kasuje się tylko po udanym zapisie, AD-17 „Usunięcie”).
  - `[low]` `[reject]` Gap: brak testu, że `CompositionRoot` przekazuje `Paths.Probation`, a nie `Paths.RejectedVersions` — dwa kolejne argumenty `string`; kod sprawdzony w diffie, a poprawka (fabryka portów) dodaje powierzchnię poza planem; zmiana jednej linii w `CompositionRoot` jest ograniczona granicami wpisu.
  - `[low]` `[patch]` Gap (inne): `Delete` przy braku katalogu — ten sam korzeń co pierwszy wiersz.
  - `[low]` `[reject]` Gap (inne): decyzja „plan odrzucony kończy okres próbny” jest w dwóch miejscach (`OnRollbackFailed` i usunięcie pliku) — oba używają `IsTransientFailure`, więc rozjazd wymaga zmiany tej jednej funkcji; testy obejmują oba wyniki.
  - `[low]` `[reject]` Intent: macierz leży na powierzchni portu, a problem na powierzchni procesu i zadania — żywy przebieg jest wyłączony (`live checks off`), a restart Windows to nowy `SupervisorRun` z plikiem w testach; odbiór epiki na UM760 sprawdza resztę.
  - `[low]` `[patch]` Intent: wiersz 1 ma plik z licznikiem 1 i limit 120 s, a testy nie dowodzą limitu przy okresie wznowionym — dodano test z `Step.Wait`: dziecko zabite po 120 s, trzeci nieudany start daje rollback (test z licznikiem 1 już był).
  - `[low]` `[patch]` Intent: macierz „Rollback: plan odrzucony” (`sameVersion`) i „przyczyna przejściowa” (cztery powody) mają po jednym teście — dodano `sameVersion` i trzy powody przejściowe w teorii (czwarty, `newSupervisorTimeout`, dzieli ścieżkę z `newSupervisorExited` w `IsTransientFailure`, sprawdzaną w `RollbackPolicyTests`/14.2); „treść zła” z flagą ma jeden powód, reszta bez flagi jest w teorii `Resolve`.
  - `[low]` `[patch]` Intent: usunięcie przy pierwszej gotowości bez pliku i bez flagi (D2) nie ma testu — dodano `The_first_readiness_without_a_file_and_without_the_flag_calls_the_delete_once_and_writes_nothing`.

## Design Notes

Decyzje planu (każda 2026-11-29 (auto), Plan 14.3, ran on UM760):
- D1 Format i decyzja startu w Core jako czyste funkcje; port `IProbationFile` w `SupervisorPorts`. Powód: testy bez dysku, jak lista odrzuconych. Odrzucone: logika pliku w App (bez testów z fałszywym zegarem).
- D2 Ponowienie tylko przy wyjątku `Read` (3 próby, 200 ms między nimi). Zła treść to od razu stan nieczytelny: zapis atomowy nie daje ciętego pliku, więc ponowienie nic nie zmienia. Powody: `readFailed`, `notJson`, `notAnObject`, `badSchemaVersion`, `invalidVersionName`, `invalidRollbackTo`, `badFailedStarts`.
- D3 `version` pliku i bieżąca wersja, a także dwa `rollbackTo`: porównanie bez wielkości liter (`OrdinalIgnoreCase`), jak `RejectedVersions.Contains`.
- D4 Flaga i plik nieczytelny: plik nie jest „plikiem swojej wersji”, więc supervisor z flagą pisze go od nowa. Bez flagi nieczytelny plik zostaje do pierwszej gotowości (AD-17 „Usunięcie”).
- D5 Zapis licznika to zawsze pełny rekord `{bieżąca, RollbackTo, licznik}`. Skutek: po nieudanym handoffie, który usunął plik, gdy bieżąca wersja dalej jest w okresie próbnym (aktualizacja przed gotowością), następny nieudany start tworzy plik znów. To zmiana pliku przez supervisora tej wersji w okresie próbnym, zgodna z AD-17 „Zapis”.
- D6 Nowy wpis `superviseProbationResumed {version, rollbackTo, failedStarts}` (info), gdy okres próbny daje plik, a nie flaga. Powód: odbiór na UM760 widzi drogę restartu w logu. AD-17 nie zabrania wpisów, a reguła się nie zmienia.
- D7 Licznik z pliku powyżej limitu jest ucięty do 3, więc następny nieudany start daje rollback (jak po przejściowym błędzie rollbacku).
- D8 Pierwsza gotowość przebiegu usuwa plik raz, także poza okresem próbnym (każdy plik, także nieczytelny), tylko z `Install`, przed sprzątaniem katalogów.
- D9 Handoff usuwa plik po porażce tylko po udanym zapisie i tylko, gdy zadanie wskazuje bieżącą wersję. Rollback ma własne reguły (D10), więc `SwitchAsync` tylko przekazuje `TaskOnCurrent`.
- D10 Rollback: usunięcie po `superviseRolledBack` (po dowodzie życia, przed czekaniem po odmowie breakaway) i po odrzuconym planie. Przyczyna przejściowa: plik zostaje.
- D11 Bez zmiany `tools/check-supervise.ps1`: sprawdza wpisy, które zostają. Kontrole `tools/` z merge_checks więc nie dotyczą.
- D12 Wyścig po rollbacku: nowy supervisor może przeczytać plik złej wersji, zanim stary go usunie. Wtedy to plik innej wersji (`superviseProbationStale`), więc dobra wersja nie dostaje okresu próbnego. Brak pliku przy `Delete` to nie błąd.

`ProbationStart.Resolve` (szkic):

```csharp
// read: None | Unreadable(reason) | Parsed(record)
flag = IsValidName(flagRollbackTo) ? flagRollbackTo : null;
own  = read is Parsed p && Same(p.Version, current) ? p.Record : null;
stale = read is Parsed q && own is null ? q.Version : null;      // delete + superviseProbationStale
if (flag is not null) return own is not null && Same(own.RollbackTo, flag)
    ? new(flag, own.FailedStarts, write: false, resumed: false)
    : new(flag, 0, write: true, resumed: false);
return own is not null ? new(own.RollbackTo, own.FailedStarts, write: false, resumed: true)
                       : new(null, 0, write: false, resumed: false);
```

## Verification

Etap verification: off. Kontrole na żywo: off (decyzja użytkownika 2026-11-29).

**Run record (Dev 14.3, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series, 2026-11-29; kod w commicie 671ee0d8c9808159f9b4ac02b602438bdd941498, baza 978fe1a8):**
- `git merge-base --is-ancestor 978fe1a8f19e5e6c86b82d6b63140fc16b03bccb HEAD` -- exit 0 (na HEAD 9f065d44 przed zmianami).
- `dotnet build MediaStation.slnx -p:SkipWebBuild=true --no-incremental` (po poprawkach przeglądu, na drzewie commitu 671ee0d8) -- exit 0, 0 błędów, 10 ostrzeżeń, wszystkie sprzed zmiany (`OrchestratorLoopTests`, `PointerInputTests`, `ReadinessSignalTests`, `ApplyVersionRequestWatcherTests`); żadne nie dotyczy plików tego wpisu. `SkipWebBuild` pomija `npm`, bo `web/` nie zmienia się.
- `dotnet test --solution MediaStation.slnx --filter "Category!=Desktop" -p:SkipWebBuild=true` (pierwszy przebieg, przed przeglądem) -- exit 0, 5517 zaliczonych, 0 niezaliczonych (Core.Tests i App.Tests).
- To samo polecenie po poprawkach przeglądu (na drzewie commitu 671ee0d8) -- exit 0, 5523 zaliczone, 0 niezaliczonych, 0 pominiętych. Nowe testy: `ProbationFileTests`, `RollbackPolicyTests` (4), `SupervisorRunProbationFileTests` (cała klasa częściowa `SupervisorRunTests`), `VersionFolderStoreTests` (4), `DataPathsTests` (1). Bez testów `Category=Desktop`.
- Dowód „pada przed poprawką”: `git worktree add --detach <tmp>\ms-base-14.3 978fe1a8f19e5e6c86b82d6b63140fc16b03bccb`, skopiowane `ProbationFileTests.cs`, `RollbackPolicyTests.cs`, `SupervisorRunTests.cs`, `SupervisorRunProbationFileTests.cs`, `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop" -p:SkipWebBuild=true` -- exit 1: błędy kompilacji CS0246 (`ProbationRead`, `ProbationRecord`, `IProbationFile` nie istnieją na bazie); worktree usunięty `git worktree remove --force`.
- `git diff --stat 978fe1a8f19e5e6c86b82d6b63140fc16b03bccb -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- 2 dodane linie, 1 zmieniona (`status: open` → `done`, jedna linia `Update`), CRLF zachowany.
- `git diff 978fe1a8f19e5e6c86b82d6b63140fc16b03bccb -- src/MediaStation.App/CompositionRoot.cs` -- jedna zmieniona linia w gałęzi `StartDecision.Supervise` (l. 135).
- Audyt macierzy I/O (krok 3): każdy wiersz ma test, który przeszedł; wiersze z macierzy → testy w `ProbationFileTests` (`Resolve`) i `SupervisorRunProbationFileTests`.

**Commands (plan):**
- `git merge-base --is-ancestor 978fe1a8f19e5e6c86b82d6b63140fc16b03bccb HEAD` -- expected: exit 0.
- `dotnet build MediaStation.slnx` -- expected: exit 0, bez nowych ostrzeżeń.
- `dotnet test --filter "Category!=Desktop"` -- expected: exit 0, z nowymi testami `ProbationFileTests`, `RollbackPolicyTests`, `SupervisorRunTests` (`SupervisorRunProbationFileTests.cs`), `VersionFolderStoreTests`, `DataPathsTests`. Znany flake: DW-348; czerwony test porównaj z `master`, zanim nazwiesz go flake.
- Dowód „pada przed poprawką”: `git worktree add --detach <katalog tymczasowy> 978fe1a8f19e5e6c86b82d6b63140fc16b03bccb`, skopiuj tam tylko zmienione i nowe pliki testów Core, `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop" -p:SkipWebBuild=true`, potem `git worktree remove --force` (bez `git stash`) -- expected: exit różny od 0 (kompilacja albo asercje); zapisz komendę i wynik.
- `git diff --stat 978fe1a8f19e5e6c86b82d6b63140fc16b03bccb -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- expected: kilka linii, nie cały plik.
- `git diff 978fe1a8f19e5e6c86b82d6b63140fc16b03bccb -- src/MediaStation.App/CompositionRoot.cs` -- expected: jedna zmieniona linia w gałęzi `StartDecision.Supervise`.

**Manual checks (if no CLI):**
- DW-328: `status: done` i nowa linia `Update`.

**Live (not-applicable: live checks off):**
- Restart Windows albo wylogowanie na UM760 w okresie próbnym po aktualizacji z zadania `MediaStation` (wpis `superviseProbationResumed`, rollback po trzecim nieudanym starcie): `not-applicable`, powód `live checks off`; idzie do odbioru epiki na UM760.
- Bieg H `tools/check-supervise.ps1` (rollback bez okresu próbnego dobrej wersji, plik próby w data root kontroli): `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built (Dev 14.3, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series, 2026-11-29). `followup_review_recommended: false`: przegląd (4 soczewki, 22 wiersze) załatał cztery wpisy, wszystkie `low`; zero `high`, zero `medium`.

- Zmiana: okres próbny trwa w `<data root>\probation.json` (AD-17 „Plik próby”). Handoff pisze plik przed przepięciem zadania, supervisor z samym `--supervise` wznawia okres próbny i robi rollback po trzecim nieudanym starcie łącznie przed restartem Windows i po nim. Pierwsza gotowość, udany rollback, odrzucony plan rollbacku i nieudany handoff z zadaniem na bieżącej wersji kasują plik. Stan nieczytelny daje `superviseProbationUnreadable` i brak okresu próbnego bez flagi.
- Pliki: `src/MediaStation.Core/Supervise/ProbationFile.cs` (nowy: format, rekord, decyzja startu), `RollbackPolicy.cs` (licznik z pliku, `RollbackTo`), `SupervisorRun.cs` (port, odczyt z ponowieniem, zapisy, kasowania, `TaskOnCurrent`), `src/MediaStation.App/Supervise/VersionFolderStore.cs` (`ProbationFileStore`), `SuperviseMode.cs`, `DataPaths.cs`, `CompositionRoot.cs` (jedna linia), pięć plików testów w `tests/`, `deferred-work.md` (DW-328 `done`), ten plan.
- Przegląd: patch — 4 wpisy `low` (`Delete` bez katalogu; zapis rekordu po przejściowej porażce rollbacku; komentarze po angielsku; luki testów macierzy), odroczone — 0, odrzucone — 18 wierszy z powodami w `## Review Triage Log` (4 `false`, 14 `low` bez opłacalnej poprawki lub z wiążącą regułą AD-17).
- Weryfikacja: patrz `## Verification`, „Run record”. Żywe punkty: `not-applicable`, powód `live checks off`.
- Ryzyka resztkowe: (1) brak żywego przebiegu restartu Windows w okresie próbnym; idzie do odbioru epiki na UM760. (2) Okno bez pliku po nieudanym handoffie wersji jeszcze nie gotowej (do pierwszego nieudanego startu, backoff do 30 s) — zgodne z AD-17 „Usunięcie”, D5. (3) Przekazanie `Paths.RejectedVersions` i `Paths.Probation` do `SuperviseMode.Start` to dwa kolejne `string`; poprawność sprawdzona w diffie, bez testu przewodowania.

Wcześniejszy przebieg (planowanie), status wtedy: ready-for-dev (halt po planowaniu, `14.3 full. Halt after planning.`). Plan napisał `bmad-build-auto` 2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), na bazie `978fe1a8f19e5e6c86b82d6b63140fc16b03bccb`. Bez zmian kodu. Reguła AD-17 „Plik próby” bez zmian; interpretacje w Design Notes D2–D10 (auto). W `CompositionRoot.cs` tylko l. 135 (gałąź supervisora), więc brak konfliktu z 14.10.
