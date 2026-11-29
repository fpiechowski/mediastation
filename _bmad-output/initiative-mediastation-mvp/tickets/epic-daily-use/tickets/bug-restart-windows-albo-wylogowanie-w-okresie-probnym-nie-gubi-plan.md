---
title: 'Restart Windows albo wylogowanie w okresie próbnym nie gubi drogi powrotu (DW-328)'
type: 'bugfix'
ticket: '3'
created: '2026-11-29'
status: ready-for-dev
baseline_revision: '978fe1a8f19e5e6c86b82d6b63140fc16b03bccb'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: ''
review_source: ''
lenses_ran: []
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
- [ ] `src/MediaStation.Core/Supervise/ProbationFile.cs` (nowy) -- rekord `ProbationRecord(Version, RollbackTo, FailedStarts)`; `ProbationFile.FileName = "probation.json"`, `SchemaVersion = 1`, `Parse` (`RequestParse<ProbationRecord>`, powody D2) i `Serialize`; czysta `ProbationStart.Resolve(flagRollbackTo, currentVersion, read)` według Design Notes; port `IProbationFile` (`Read` → tekst albo `null`, `Write`, `Delete`; każdy może rzucić). -- AD-17 „Plik próby”.
- [ ] `src/MediaStation.Core/Supervise/RollbackPolicy.cs` -- parametr `int failedStarts = 0` (ucięty do 0…`FailedStartsLimit`) i właściwość `RollbackTo`. -- licznik z pliku.
- [ ] `src/MediaStation.Core/Supervise/SupervisorRun.cs` -- `IProbationFile Probation` jako szósty element `SupervisorPorts`; stała `ProbationReadRetry` = 200 ms i 3 próby. Przy starcie (tylko z `Install`): odczyt, `Resolve`, wpisy i operacje z planu startu, potem polityka z `RollbackTo` i licznikiem planu. Po każdym `OnFailedStart` w okresie próbnym zapis pełnego rekordu (D5). `NoteReady`: pierwsza gotowość przebiegu usuwa plik przed `Cleanup` (D8). `TryRollbackAsync`: usunięcie po `superviseRolledBack` i przy powodzie, który nie jest przejściowy. `TryHandoffAsync`: zapis `{version, plan.RollbackTo, 0}` przed `SwitchAsync`; `SwitchFailure` dostaje `TaskOnCurrent` (`taskRepointFailed` albo udane `RestoreTask`, które zwraca `bool`); porażka handoffu z `TaskOnCurrent` po udanym zapisie usuwa plik (D9). -- kryteria 1–4.
- [ ] `src/MediaStation.App/Supervise/VersionFolderStore.cs` -- `ProbationFileStore(path) : IProbationFile` obok `RejectedVersionsFile`: `Read` (`null` bez pliku), `Write` (katalog + `AtomicFile`), `Delete` (`File.Delete`, brak pliku to nie błąd).
- [ ] `src/MediaStation.App/DataPaths.cs` -- `Probation` = `<root>\probation.json` (z `ProbationFile.FileName`).
- [ ] `src/MediaStation.App/Supervise/SuperviseMode.cs` -- parametr `string probationFile`, port `new ProbationFileStore(probationFile)`.
- [ ] `src/MediaStation.App/CompositionRoot.cs` -- l. 135: dodaj argument `Paths.Probation`. Nic więcej.
- [ ] `tests/MediaStation.Core.Tests/ProbationFileTests.cs` (nowy) -- `Parse` (poprawny plik, każdy powód z D2, wielkość liter w nazwie), `Serialize` w obie strony, `Resolve` dla każdego wiersza macierzy startu.
- [ ] `tests/MediaStation.Core.Tests/RollbackPolicyTests.cs` -- licznik 2 z pliku: pierwszy `OnFailedStart` to `RollBack(…, 3)`; licznik 7: 3 i `RollBack`; licznik ujemny: 0; `RollbackTo`.
- [ ] `tests/MediaStation.Core.Tests/SupervisorRunTests.cs` -- `Run` z parametrem `FakeProbation? probation`; `CountingTimeProvider` liczy timery `ProbationReadRetry` osobno; `FakeProbation` (tekst, błędy `Read` dla n pierwszych prób, błąd `Write` i `Delete`, lista zapisów, usunięć i wspólna lista wywołań z `FakeHandoff.Calls` dla kolejności).
- [ ] `tests/MediaStation.Core.Tests/SupervisorRunProbationFileTests.cs` (nowy, część klasy `SupervisorRunTests`) -- każdy wiersz macierzy I/O; przy restarcie: kolejność wpisów `RollbackSequence` z `superviseProbationResumed` na początku, zapisy liczników [2, 3], argumenty startu po rollbacku tylko `--supervise`, kod 0; przy handoffie: `write` przed `repoint`.
- [ ] `tests/MediaStation.App.Tests/VersionFolderStoreTests.cs` i `DataPathsTests.cs` -- `ProbationFileStore` na katalogu tymczasowym (brak pliku → `null`, zapis tworzy katalog, brak `.tmp` po zapisie, usunięcie brakującego pliku nie rzuca); ścieżka `C:\r\probation.json`.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-328: `status: done` i linia `Update` (data, `(auto)`, Dev 14.3, maszyna, commit), CRLF.
- [ ] ten plan -- `## Implementation Notes` (maszyna, decyzje, odstępstwa), `## Verification` z każdą komendą, kodem wyjścia i commitem.

**Acceptance Criteria:**
- Given handoff na `1.2.4` bez gotowości nowej wersji i plik próby po nim, when supervisor `1.2.4` startuje z samym `--supervise` (restart Windows), then log ma `superviseProbationResumed` z tym samym `rollbackTo` i licznikiem, a trzeci nieudany start łącznie przed restartem i po nim daje `superviseRollback`, `superviseVersionRejected` i `superviseRolledBack` do `1.2.3` (kryteria 1 i 2).
- Given zapisany plik próby, when dziecko zgłasza pierwszą gotowość, then log ma `superviseProbationEnded`, plik znika, a następny start z samym `--supervise` nie ma okresu próbnego (kryterium 3).
- Given plik, którego nie da się przeczytać, when supervisor startuje bez flagi, then log ma `superviseProbationUnreadable {reason}`, a trzy nieudane starty dają sam backoff bez rollbacku; bez pliku i bez flagi wpisy i kody są jak na bazie (kryterium 4).
- Given kod z bazy `978fe1a8`, when nowe testy `SupervisorRunTests` i `RollbackPolicyTests` biegną na nim, then padają (dowód w `## Verification`).

## Implementation Notes

## Plan Change Log

## Review Triage Log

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

**Commands:**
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

Status: ready-for-dev (halt po planowaniu, `14.3 full. Halt after planning.`). Plan napisał `bmad-build-auto` 2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), na bazie `978fe1a8f19e5e6c86b82d6b63140fc16b03bccb`. Bez zmian kodu. Reguła AD-17 „Plik próby” bez zmian; interpretacje w Design Notes D2–D10 (auto). W `CompositionRoot.cs` tylko l. 135 (gałąź supervisora), więc brak konfliktu z 14.10.
