---
title: 'Wpis logu ma pid procesu, a check-supervise i check-update dzielą log na przebiegi po tym polu'
type: bugfix
ticket: '52'
created: '2026-12-23'
status: built
baseline_revision: 'f702d2bb902604fea21727e1a5021c91105d5454'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
  - 'src/MediaStation.App/Supervise/SuperviseMode.cs'
  - 'tests/MediaStation.App.Tests/SupervisorStandIn.cs'
warnings: []
deferred:
  - summary: >-
      DW-NEW-backlog-52-1: Get-RunEntries modułu kontroli dzieli log po kolejności wpisów i nie czyta pola pid koperty.
    evidence: |-
      Reguła wycinka kończy go na start innego pidu albo na pierwszym stop; przy dwóch supervisorach (AD-17) stop innego procesu może skrócić wycinek. Backlog-52 omija to lokalnie w biegu A (Wait-ChildEntry); moduł i jego test są poza zakresem (decyzja 7). Komentarz funkcji o braku pid w innych liniach jest od tego ticketu nieprawdziwy.
    location: >-
      tools/MediaStation.Checks.psm1:156 (Get-RunEntries)
    severity: low
  - summary: >-
      DW-NEW-backlog-52-2: coverage-map.json opisuje kroki 13 i 15 check-supervise tylko dla drogi udanego breakaway.
    evidence: |-
      Powód check-supervise#13 mówi o nowym supervisorze poza jobem zadania, a #15 o usuniętych folderach wersji; AD-17 dla zadania testowego oczekuje drogi odmowy, w której folder N+2 zostaje. Plik należy do innego builda tej fali.
    location: >-
      tools/coverage-map.json (check-supervise#13, check-supervise#15)
    severity: low
  - summary: >-
      DW-NEW-backlog-52-3: architektura mówi o polu pid jako kierunku i o kontrolach, które nie znają kolejności z 14.2.
    evidence: |-
      AD-13 „Logi” ma „Kierunek … buduje DW-402” i starą kopertę; AD-17 „Kontrole i odbiór” mówi, że check-supervise.ps1 i check-update.ps1 jeszcze tego nie znają. Oba są po backlog-52 nieprawdziwe. Tekst architektury jest poza ticketem.
    location: >-
      _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:770 i :954
    severity: low
---

<intent-contract>

## Intent

**Traces:** BUG-01, BUG-02, BUG-03, BUG-04, BUG-05, BUG-06, BUG-07, BUG-08

**Problem:** Od ticketu 14.2 stary supervisor pisze `superviseHandoff` (i `superviseRolledBack`) dopiero po wpisie `start` nowego supervisora. `Split-SupervisorRuns` (`tools/check-supervise.ps1`) i `Split-UpdateSupervisorRuns` (`tools/check-update.ps1`) dzielą log po kolejności wpisów, więc dają ten wpis i `stop` starego supervisora złemu przebiegowi. Reguły i przepływ biegów H, H2, X i A nie znają też drogi odmowy breakaway (AD-17, „Kontrole i odbiór”). Biegi dadzą fałszywy `FAIL`, a `-SelfTest` jest zielony, bo fikstury mają kolejność sprzed 14.2. Osobno: żaden test nie przypina `new ProcessChildLauncher(supervisorPid)` w `SuperviseMode.Start` (DW-488).

**Approach:** Koperta wpisu `JsonLinesLog` dostaje addytywne pole `pid` procesu, który pisze (AD-13, „Logi”). Oba podziały przypisują wpis z polem `pid` do procesu o tym pidzie, a wpis bez pola idzie starą regułą kolejności. Reguły H, X i A czytają drogę z pola `breakaway` wpisu przełączenia i sprawdzają drogę udaną albo drogę odmowy; przepływ na żywo czeka według tej samej drogi. Fikstury dostają kolejność z 14.2 i obie drogi. Test źródłowy przypina launcher. Wpisy DW-402 i DW-488 są zamknięte.

## Boundaries & Constraints

**Always:**
- Pola koperty `ts`, `level`, `src`, `msg`, `data`, `err` mają tę samą nazwę, wartość i kolejność co przed ticketem. `pid` jest ostatnim polem koperty, liczbą całkowitą, w każdym wpisie, także w zapasowym. Pola w `data` (także `data.pid`) są bez zmian.
- Podział przyjmuje log bez pola `pid` (starsza wersja): dla takiego wpisu wynik jest taki jak przed ticketem. Decyzja jest dla każdego wpisu osobno, więc log mieszany też działa.
- Zachowanie supervisora i każdy plik w `src/` poza `JsonLinesLog.cs` są bez zmian.
- Reguły H, X i A biorą drogę z logu (pole `breakaway` wpisu `superviseHandoff` albo `superviseRolledBack`), nie z założenia o maszynie. Brak pola `breakaway` to problem.
- Każdy istniejący przypadek `-SelfTest` zostaje i ma tę samą nazwę. Kotwica mutacji zmienia się tylko wtedy, gdy zmienił się znacznik czasu przesuniętej linii fikstury.
- Każda nowa reguła jest czystą funkcją (wejście: przebiegi, próbki albo liczby), a `-SelfTest` ma dla niej przypadek zielony i przypadek z problemem.
- Pliki są CRLF. Edycje robi narzędzie PowerShell albo skrypt w pliku; po każdej edycji `git diff --stat` pokazuje tylko zmienione linie (AGENTS.md, „Known pitfalls”).
- Tekst w kodzie, w komunikatach problemów i w nazwach przypadków jest po angielsku. Nagłówek `.DESCRIPTION` obu checków opisuje nową regułę podziału i obie drogi.

**Never:**
- Żadnej zmiany w `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1`, `tools/coverage-map.json`, `tools/check-run-entries.ps1` ani w innym pliku innego buildu (lista w briefie). Gdy zmiana okaże się konieczna: `blocked` z nazwą pliku.
- Poza ticketem: wybór `$h2Code` (DW-498), filtr celu strony w `check-supervise.ps1` (backlog-59), pomiar czasu handoffu i łańcuch supervisorów (DW-401), tekst architektury.
- Żadnego live checku, startu aplikacji, Edge z oknem ani pracy na koncie Netflix. Żadnego testu z `Category=Desktop`.
- Żadnego wyłączenia kroku ręką i żadnej zmiany listy ostrzeżeń ponad `superviseBreakawayRefused`.
- Żadnego nowego modułu ani wspólnej funkcji dla obu checków (uzasadnienie w Design Notes).

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| BUG-01 | Koperta z `pid` | `log.Info("app", "x", { pid: 42, exitCode: 3 })` | Linia ma `pid` równe `Environment.ProcessId` jako ostatnie pole koperty; `data.pid` = 42, `data.exitCode` = 3 | No error expected |
| BUG-01 | Wpis bez `data` | `log.Info("app", "start")` | `{"ts":"…","level":"info","src":"app","msg":"start","pid":<pid>}` | No error expected |
| BUG-02 | Zapis zapasowy | `data` z cyklem; `data` z `NaN` | Wpis z `data.serializationError` ma `pid` | Wpis nie ginie |
| BUG-03 | Podział po `pid`, supervise | Bieg H fikstury w kolejności 14.2: `start` nowego, potem `superviseHandoff` i `stop` starego, `stop` starego po `start` dziecka nowego | `superviseHandoff` i `stop` są w przebiegu starego; dziecko nowego nie ma cudzego `stop` | No error expected |
| BUG-03 | Podział po `pid`, update | Bieg A fikstury w tej samej kolejności | Dwa przebiegi (7000, 7002), po jednym dziecku; `superviseHandoff` i `stop` 0 w przebiegu 7000 | No error expected |
| BUG-03 | Log bez `pid` | Biegi 0–7 fikstury, `check-supervise.pid-reuse.fixture.jsonl`, `check-supervise.run-l-baseline.fixture.jsonl` | Wynik podziału i każdy istniejący przypadek jak przed ticketem | No error expected |
| BUG-03 | Wstawiona linia bez `pid` w biegu z `pid` | Istniejące mutacje `InsertAfter` biegów H i X | Linia idzie regułą kolejności; przypadek daje ten sam problem co przed ticketem | No error expected |
| BUG-03 | Ten sam pid drugi raz | Dwa wpisy `start` z tym samym pidem, wpisy z `pid` po każdym | Wpis należy do najnowszego właściciela pidu przed tym wpisem | No error expected |
| BUG-03 | `pid` bez wpisu `start` w logu | Wpis z `pid`, którego nie ma żaden `start` | Wpis nie trafia do żadnego przebiegu | Bez wyjątku |
| BUG-04 | Droga udana | Fikstury H, X, A: `breakaway: true`, brak `superviseBreakawayRefused` i `superviseHandoffWaiting`, `stop` starego kodem 0 | 0 problemów; oczekiwana liczba procesów `--supervise` po przełączeniu to 1 | No error expected |
| BUG-05 | Droga odmowy | Fikstury H, X, A: `superviseBreakawayRefused {win32Error: 5}` (`warn`), `breakaway: false`, `superviseHandoffWaiting {supervisorPid}`, `stop` starego po `stop` nowego, jego kodem | 0 problemów; oczekiwana liczba procesów `--supervise` to N + 1 (H: 2; X: 3) | No error expected |
| BUG-05 | Nowy jeszcze działa | Droga odmowy, nowy bez `stop`, stary bez `stop` | Reguła drogi nie daje problemu o końcu starego | No error expected |
| BUG-06 | Brak `superviseHandoff` | Fikstura obu dróg bez tej linii | Problem `0 superviseHandoff entries` | Problem |
| BUG-06 | Zły kod końca starego | Droga udana: `stop` starego ≠ 0. Droga odmowy: `stop` starego ≠ kod `stop` nowego (także gdy zmutowany jest tylko kod nowego) | Problem o kodzie końca starego | Problem |
| BUG-06 | Zła droga w logu | Odmowa bez `superviseBreakawayRefused`; odmowa bez `superviseHandoffWaiting`; `superviseHandoffWaiting` z innym pidem; `stop` starego przed `stop` nowego; stary ma `stop`, nowy nie; `breakaway: true` z wpisem `superviseBreakawayRefused`; wpis bez pola `breakaway`; `superviseHandoffWaitFailed` | Każda mutacja daje problem | Problem |
| BUG-06 | Zła liczba procesów | Próbki H i liczba X niezgodne z N + 1 (odmowa: stary zniknął przy żywym nowym; droga udana: dwa supervisory po końcu starego) | Problem | Problem |
| BUG-07 | Launcher przypięty | `SuperviseMode.cs` z bazy | Test zielony; mutacja `var supervisorPid = Environment.ProcessId;` albo pierwszego portu daje czerwony test | Asercja z komunikatem |
| BUG-08 | Wpisy zamknięte | `deferred-work.md` | DW-402 i DW-488: `status: done` z datą zamknięcia, linia `Update` z dowodem i `backlog-52` | No error expected |

</intent-contract>

## Code Map

Numery linii są z bazy `ae2d42449fd5bcfafc2015e4c5095dfc9fce0ff6`, sprawdzone w tym worktree na ALDER (B760 Pro RS/D4).

- `src/MediaStation.Core/Logging/JsonLinesLog.cs` -- `Format` (41–55) serializuje rekord `LogLine(Ts, Level, Src, Msg, Data, Err)` (102–108) dwa razy: zwykły zapis (47) i zapasowy (53). Kolejność pól JSON to kolejność rekordu. `Format` jest `public static` i woła go 8 plików testów (żaden nie porównuje całej linii).
- `tests/MediaStation.Core.Tests/JsonLinesLogTests.cs` -- `Writes_compact_line_to_daily_file` (40–49) porównuje całą linię: jedyna asercja, którą pole `pid` zmienia. `Unserializable_data_keeps_entry` (193) i `Nan_in_data_keeps_entry` (207) to zapis zapasowy.
- `tests/MediaStation.Core.Tests/SuperviseModeSourceTests.cs` -- testy na tekście `SuperviseMode.cs` (wzór: 78–89 i 93–108, `RepoRoot()` 110). Brak testu pierwszego portu.
- `src/MediaStation.App/Supervise/SuperviseMode.cs` -- tylko do czytania. Linia 26 `var supervisorPid = Environment.ProcessId;`, linie 38–39 `new SupervisorPorts(` i `new ProcessChildLauncher(supervisorPid),`.
- `src/MediaStation.Core/Supervise/SupervisorRun.cs` -- tylko do czytania, źródło prawdy o wpisach. `SwitchAsync` (988): `superviseTaskRepointed`, start nowego, `superviseBreakawayRefused {win32Error}` (`warn`, 1024), potem dowód życia. `TryHandoffAsync` (944–955): `superviseHandoff {fromVersion, toVersion, supervisorPid, rollbackTo, breakaway}`. `TryRollbackAsync` (847–860): `superviseRolledBack {…, breakaway}`. `EndAfterSwitchAsync` (963–980): `breakaway` true to kod 0; false to `superviseHandoffWaiting {supervisorPid}` (także po rollbacku) i kod nowego; `superviseHandoffWaitFailed` to kod 1.
- `tools/check-supervise.ps1` (3154 linie):
  - `Split-SupervisorRuns` (231–277): reguła kolejności; wynik `{Pid, Start, SEntries, Children[{Pid, Entries, Stop}], Stop, ApplyVersionEntries}`. Kształt wyniku zostaje.
  - `Get-HandoffOldRunProblems` (788–847): `stop` starego kodem 0 (833–834), `-NewSupervisorPid`. Wołają ją `Get-HandoffRunProblems` (856), `Get-RollbackRunProblems` (940) i krok 14 (2891).
  - `Get-NewSupervisorProblems` (883–892): żywy stary to problem. `Get-HandoffSamplingProblems` (894–907): po końcu starego dokładnie jeden nowy supervisor; próbka `{PAlive, Children, OldAlive, NewSupervisors}`.
  - `Get-RollbackRunProblems` (928–1005): lista wpisów zakazanych dla S2 (953), `stop` S2 z zapasem „stop u ostatniego dziecka” (986–990).
  - Listy ostrzeżeń: `$AllowedX`, `$AllowedX2` (206–207), `$allowedH` (2101). `Get-LevelProblems` (1067).
  - `Invoke-SelfTest` (1287): `$runs[8]`, `$runs[9]` to H, `$runs[10..12]` to X (1315–1316); asercje liczby przebiegów (1345–1346); przypadki H (1591–1642) i X (1643–1677); kotwice po znaczniku czasu (`MutateLine`, `Drop`, `InsertAfter`, 1323–1337).
  - Przepływ na żywo: `Get-RunOf`, `Get-SEntries`, `Get-ChildEntries` (1928–1953) czytają podział; krok 13 (pętla próbek 2770–2789, `Get-NewSupervisorProblems` 2802, `Wait-TaskDone` 2807); krok 14 (`Wait-SupervisorEnded` 2871, reguły 2891); krok 15 (`Wait-SupervisorEnded` S1 2966, `Find-SupervisorPair` dla S3 2981, reguły 3021–3030).
  - Opis kroków 13–15 w `.DESCRIPTION` (81–111) i zdanie o `-SelfTest` (136).
- `tools/check-update.ps1` (1454 linie): `Split-UpdateSupervisorRuns` (302–340, bez `ApplyVersionEntries`); `Get-OneOkRunProblems` (342–440: `stop` starego 394–395, każdy `warn` albo `error` supervisora to problem 396–398); `-SelfTest` biegu A (617–649, wycinek 35 linii, `Without`, `Mutate`, `MutateFirst` 574–580); przepływ biegu A (1186–1250: `Wait-Entry` 1199–1216 czyta `Get-RunEntries -ThroughOtherStarts`, koniec starego 1210, podział i reguły 1239–1243); opis biegu A w `.DESCRIPTION` (24–29).
- `tools/fixtures/check-supervise.fixture.jsonl` (284 linie): biegi 0–7 w liniach 1–198; H w 199–232 (S 15000, dziecko 15001, CLI 15500 i 15501, nowy S 15100, dziecko 15101); X w 233–284 (S1 16000, 16001, CLI 16500; S2 16100 z dziećmi 16101–16103; S3 16200, 16201). Dziś `superviseHandoff` (218, 248), `superviseRolledBack` (271) i `stop` starego (219, 249, 272) stoją przed `start` nowego i nie mają `breakaway`.
- `tools/fixtures/check-update.fixture.jsonl` (75 linii): bieg A w liniach 1–35 (S 7000, dziecko 7001, S' 7002, dziecko 7003); `superviseHandoff` (22) i `stop` S (23) przed `start` S' (24). Wycinek dziecka 7001 to linie 3–20 (asercja `fixture slices`, 18 linii). Biegi B–D (od linii 36) zostają.
- `tools/MediaStation.Checks.psm1` -- tylko do czytania. `Get-RunEntries` (156–214) i wzorzec `"msg":"start".*"pid":(\d+)` (180, 1389) czytają pid wpisu `start`; w tym wpisie `pid` koperty = `data.pid`, więc wynik się nie zmienia. `Find-SupervisorPair` (1240–1248) bierze pierwszego supervisora folderu i zwraca też `.All`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-402 (4393–4401), DW-488 (5227–5235). Wzór zamknięcia: `status: done 2026-12-22` i linia `Update <data> (auto), …, ran on <maszyna>: …`.
- Architektura (kontekst, bez zmian): AD-13 „Logi”, punkt „Kierunek” (linia 770); AD-17, „Start poza jobem zadania” (937), „Długość” (948), „Kontrole i odbiór” (954).

## Tasks & Acceptance

**Execution:**
- [x] `tests/MediaStation.Core.Tests/JsonLinesLogTests.cs` -- dodaj testy BUG-01 (pole `pid` = `Environment.ProcessId`, ostatnie pole koperty, `data.pid` i inne pola `data` bez zmian, pozostałe pola koperty w kolejności `ts`, `level`, `src`, `msg`, `data`, `err`) i BUG-02 (cykl i `NaN`: wpis zapasowy ma `pid`); popraw oczekiwaną linię w `Writes_compact_line_to_daily_file`. Uruchom wąski test przed zmianą produktu i zapisz czerwony wynik -- dowód „czerwone na starej logice”.
- [x] `src/MediaStation.Core/Logging/JsonLinesLog.cs` -- dodaj `Pid` jako ostatni parametr rekordu `LogLine` i podaj pid procesu w obu wywołaniach `Serialize`; popraw komentarz XML klasy (koperta z `pid`). Sygnatura `Format` zostaje -- pole addytywne (AD-13).
- [x] `tests/MediaStation.Core.Tests/SuperviseModeSourceTests.cs` -- dodaj test: tekst `SuperviseMode.cs` zawiera `var supervisorPid = Environment.ProcessId;`, a pierwszy argument `new SupervisorPorts(` to `new ProcessChildLauncher(supervisorPid),`. Dowód mutacji: zmień po kolei każdą z tych dwóch linii w `SuperviseMode.cs`, uruchom test (czerwony), cofnij zmianę (`git diff --stat -- src/MediaStation.App` pusty); zapisz oba wyniki w planie -- BUG-07, DW-488.
- [x] `tools/fixtures/check-supervise.fixture.jsonl` -- biegi H i X: każda linia dostaje `pid` piszącego jako ostatnie pole koperty; `superviseHandoff` i `superviseRolledBack` dostają `"breakaway":true`; te wpisy i `stop` starego supervisora stoją po `start` nowego, z późniejszym `ts`, a `stop` starego także po `start` dziecka nowego. Dopisz na końcu pliku biegi drogi odmowy: H (2 przebiegi) i X (3 przebiegi), z nowymi pidami i późniejszym czasem, według wiersza BUG-05. Biegi 0–7 zostają bez `pid` -- fikstura logu starszej wersji.
- [x] `tools/check-supervise.ps1` (`Invoke-SelfTest`) -- dodaj przypadki wierszy BUG-03 do BUG-06 dla obu dróg H i X, popraw asercję liczby przebiegów i kotwice czasu przesuniętych linii. Uruchom `-SelfTest` na starej logice podziału i reguł, zapisz czerwone przypadki -- dowód „czerwone na starej logice”.
- [x] `tools/check-supervise.ps1` (`Split-SupervisorRuns`) -- wpis z polem `pid` idzie do właściciela pidu (supervisor: `SEntries` i jego `Stop`; dziecko: `Entries` i jego `Stop`; CLI `--apply-version`: `ApplyVersionEntries` przebiegu); wpis bez pola idzie dzisiejszą regułą. Szczegóły w Design Notes -- BUG-03.
- [x] `tools/check-supervise.ps1` (reguły) -- czysta funkcja drogi przełączenia (stary przebieg, nowy przebieg, wpis przełączenia) użyta dla `superviseHandoff` w `Get-HandoffOldRunProblems` i dla `superviseRolledBack` w `Get-RollbackRunProblems`; `Get-HandoffOldRunProblems` dostaje nowy przebieg (trzy wywołania); `Get-HandoffSamplingProblems` i `Get-NewSupervisorProblems` dostają drogę; nowa czysta funkcja liczby procesów `--supervise` (oczekiwane: liczba odmów + 1); `superviseBreakawayRefused` w `$AllowedX` i `$allowedH` -- BUG-04, BUG-05, BUG-06.
- [x] `tools/check-supervise.ps1` (kroki 13, 14, 15 i `.DESCRIPTION`) -- przepływ czeka według drogi z logu (Design Notes, „Przepływ na żywo”); krok 15 znajduje S3 po pidzie w `.All` wyniku `Find-SupervisorPair` -- bez tego droga odmowy daje fałszywy `FAIL`, choć reguły są dobre.
- [x] `tools/fixtures/check-update.fixture.jsonl` -- bieg A (linie 1–35): `pid` w każdej linii, `"breakaway":true`, `superviseHandoff` po `start` S', `stop` S po `start` dziecka 7003. Linie 3–20 zostają na swoich miejscach, liczba linii biegu A zostaje 35. Plik jest poza prognozą ticketu -- potrzebny dla BUG-03.
- [x] `tools/check-update.ps1` -- `-SelfTest`: przypadki BUG-03 do BUG-06 biegu A (droga odmowy zbudowana z wycinka przez dodanie i przesunięcie linii; krótki log bez `pid` dla starej reguły); najpierw czerwone na starej logice, wynik zapisany. Potem `Split-UpdateSupervisorRuns` po `pid`, reguła drogi w `Get-OneOkRunProblems` (`superviseBreakawayRefused` nie jest problemem poziomu; ocenia go reguła drogi), przepływ biegu A według drogi i czekanie biegu A na wpisy dziecka przez podział, nie przez `Get-RunEntries`; `.DESCRIPTION` biegu A.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-402 i DW-488: `status: done <data>`, linia `Update` z dowodem (commit, testy, przypadki `-SelfTest`, maszyna) i `backlog-52`. Dodaj wpis `### DW-NEW-backlog-52-1: Get-RunEntries modułu kontroli dzieli log po kolejności wpisów, choć koperta ma pid` (`severity: low`, `owner: backlog`, treść w Design Notes) -- BUG-08.
- [x] Ten plan -- zapisz komendy z `## Verification` tak, jak biegły (komenda, kod wyjścia, commit, ścieżka logu), i oznacz skończone zadania `- [x]`.

**Acceptance Criteria:**
- BUG-01: WHEN `JsonLinesLog` zapisuje wpis, the system shall dodać do koperty pole `pid` z pidem procesu, który pisze, bez zmiany pól `ts`, `level`, `src`, `msg`, `data`, `err`.
- BUG-02: IF `data` nie da się zserializować, THEN the system shall zapisać wpis zastępczy z polem `pid`.
- BUG-03: WHEN `Split-SupervisorRuns` albo `Split-UpdateSupervisorRuns` dostaje log w kolejności z 14.2 z przeplotem dwóch supervisorów, the system shall przypisać każdy wpis z polem `pid` do przebiegu jego procesu.
- BUG-03: WHEN podział dostaje wpis bez pola `pid`, the system shall przypisać go tak jak przed ticketem.
- BUG-04: WHEN reguły H, X i A dostają fiksturę z `superviseHandoff {breakaway: true}`, the system shall zwrócić zero problemów.
- BUG-05: WHEN reguły H, X i A dostają fiksturę drogi odmowy, the system shall zwrócić zero problemów i oczekiwać N + 1 procesów `--supervise`.
- BUG-06: IF fikstura nie ma `superviseHandoff` albo stary supervisor ma zły kod końca, THEN the system shall zwrócić problem dla każdej z tych wad.
- BUG-07: WHEN biegnie `SuperviseModeSourceTests`, the system shall wymagać `var supervisorPid = Environment.ProcessId;` i `new ProcessChildLauncher(supervisorPid)` jako pierwszego portu; mutacja każdej z tych linii daje czerwony test.
- BUG-08: WHEN ticket się kończy, the system shall mieć wpisy DW-402 i DW-488 ze `status: done` z datą, linią `Update` z dowodem i odnośnikiem do backlog-52.
- BUG-03: WHEN `check-supervise.ps1 -SelfTest` i `check-update.ps1 -SelfTest` biegną w PowerShell 5.1 i 7, the system shall zakończyć każdy bieg kodem 0, a nowe przypadki są czerwone na logice sprzed ticketu.

## Implementation Notes

**Etap dev, 2026-12-23, ALDER (B760 Pro RS/D4, Windows 11 Home).**

- Pliki: `src/MediaStation.Core/Logging/JsonLinesLog.cs`, `tests/MediaStation.Core.Tests/JsonLinesLogTests.cs`, `tests/MediaStation.Core.Tests/SuperviseModeSourceTests.cs`, `tools/check-supervise.ps1`, `tools/check-update.ps1`, obie fikstury, `deferred-work.md`.
- (auto, 2026-12-23) Droga odmowy biegu X: S2 działa z folderu N+2, więc sprzątanie S3 pomija ten folder (`processRunning`) i nic nie usuwa, a folder N+2 zostaje (AD-17, „Długość”). Reguły i krok 15 tego oczekują (`Get-CleanupEntryProblems -Skipped`, `Get-RollbackFolders`). Plan tego nie mówił.
- (auto, 2026-12-23) Parametr z wpisem przełączenia nazywa się `-SwitchEntry`, bo `$switch` to zmienna automatyczna PowerShella.
- Czerwone na starej logice: wąski `dotnet test` przed zmianą `JsonLinesLog.cs` na `f702d2bb` z nowymi testami w drzewie: kod 2, 4 czerwone z 27 (`Writes_compact_line_to_daily_file`, `Envelope_ends_with_the_pid_of_the_writing_process_and_keeps_the_other_fields`, `Unserializable_data_keeps_entry`, `Nan_in_data_keeps_entry`). `-SelfTest` na kopii `tools/` ze starą logiką i pustymi funkcjami w miejsce nowych: `check-supervise.ps1` kod 1, 93 czerwone z 379; `check-update.ps1` kod 1, 25 czerwonych z 112.
- BUG-07, mutacje `SuperviseMode.cs`: `var supervisorPid = Environment.ProcessId + 0;` i `new ProcessChildLauncher(Environment.ProcessId),`. Każda: kod 2, czerwony `The_product_launcher_with_the_pid_of_the_supervisor_is_the_first_supervisor_port`. Po cofnięciu `src/MediaStation.App` bez zmian.
- Kod na żywo (kroki 13, 14, 15 i bieg A) nie biegł (`live checks off`). Parser PowerShell 5.1 i 7 nie zgłasza błędów.
- Po przeglądzie (commit `b2b8e92e`): krok 14 sprawdza kod 0 nowego supervisora, krok 13 bierze próbkę przed odczytem logu, a oba `-SelfTest` mają nowe przypadki drogi odmowy. DW-402 i DW-488 zamknięte po pełnej weryfikacji.
- (auto, 2026-12-24) `b2b8e92e` zmienił też jedną linię komentarza w `tools/MediaStation.Checks.psm1`, a ten plik jest na liście „Never”. Zmiana jest cofnięta: plik jest taki jak na bazie. Uwaga o komentarzu jest w DW-NEW-backlog-52-1.

## Plan Change Log

## Review Triage Log

### 2026-12-23 — Review pass
- verdicts: 28 findings — high 0, medium 0, low 20, false 8, maybe-false 0
- findings:
  - `[low]` `[patch]` Blind: DW-402 i DW-488 nie są zamknięte — krok planu po weryfikacji; zamknięte w tym przejściu przed Finalize.
  - `[false]` `[reject]` Blind: wpisy nieznanego pidu znikają bez problemu — każdy proces produktu pisze `start` przed innym wpisem (`CompositionRoot.cs:117-123`; przed nim pisze tylko obsługa wyjątku nieobsłużonego), a rozdarta linia `start` to proces, który już nic nie napisze.
  - `[low]` `[reject]` Blind: dziecko idzie do ostatniego supervisora po kolejności — tylko przy nieudanym handoffie, który i tak daje `FAIL` przez `superviseHandoffFailed`; `start` nie niesie pidu rodzica (Design Notes), a poprawka to nowa reguła.
  - `[low]` `[reject]` Blind: zapas `stop` S2 z ostatniego dziecka działa też dla logu z `pid` — maskuje brak tylko wtedy, gdy S2 nie ma `stop` i dziecko po awarii go ma; trzy dzieci N+2 padają bez `stop`; poprawka to dodatkowy warunek.
  - `[low]` `[patch]` Blind: H2 słabszy na drodze odmowy (kod nowego supervisora niesprawdzony) — krok 14 woła `Get-ClosingProblems -Run $runB -ExitCode 0`.
  - `[false]` `[reject]` Blind: scorery pozostałych biegów są testowane tylko na logu bez `pid` — z `pid` wpis idzie do prawdziwego piszącego; reguła kolejności go tylko przybliżała, a scorery czytają te same struktury (`SEntries`, `Entries`, `Stop`).
  - `[low]` `[patch]` Blind: pętla próbek H czyta cały log przed próbką — próbka idzie pierwsza, a log jest czytany dopiero, gdy próbka ma nowego supervisora.
  - `[low]` `[patch]` Blind: reguły drogi przełączenia są skopiowane w dwóch skryptach — decyzja 7 zostaje; przeniesienie dopisane do DW-NEW-backlog-52-1.
  - `[low]` `[defer]` Blind: komentarz modułu „the log has no pid on other lines” jest fałszywy — plik jest na liście „Never”, więc poprawka komentarza z `b2b8e92e` jest cofnięta; komentarz i wycinek są w DW-NEW-backlog-52-1; wzorzec `"msg":"start".*"pid":` czyta teraz `pid` koperty, równy `data.pid` (decyzja 1).
  - `[low]` `[defer]` Blind: `coverage-map.json` opisuje tylko drogę udaną — sprzed tego ticketu (od 14.2), plik należy do innego builda; DW-NEW-backlog-52-2.
  - `[low]` `[defer]` Blind: tekst architektury (AD-13 „Logi”, AD-17 „Kontrole i odbiór”) mówi o kierunku i o DW-402 — poza ticketem („tekst architektury”); DW-NEW-backlog-52-3, skill `bmad-agent-architect`.
  - `[false]` `[reject]` Edge: S1 z odmową, S2 bez odmowy daje zły licznik procesów — S2 to dziecko S1 i dziedziczy jego job, więc job, który odmówił S1, odmawia też S2.
  - `[low]` `[patch]` Edge: H2 z odmową przepuszcza ten sam niezerowy kod obu — ta sama poprawka `Get-ClosingProblems` w kroku 14.
  - `[low]` `[patch]` Edge: odczyt logu przed próbką spowalnia próbkowanie — ta sama poprawka kolejności w kroku 13.
  - `[low]` `[patch]` Gap: brak czerwonych przypadków dla `win32Error` i kolejności wpisów — dodane w obu skryptach.
  - `[low]` `[patch]` Gap: kopia w `check-update.ps1` bez trzech przypadków (poziom, `superviseHandoffWaitFailed`, `stop` starego bez `stop` nowego) — dodane.
  - `[low]` `[patch]` Gap: reguła „dokładnie jeden nowy supervisor” przy odmowie nie ma czerwonego przypadku — dodany.
  - `[low]` `[patch]` Gap: `Get-UpdateChildEntries` bez przypadku ponownie użytego pidu — dodany.
  - `[low]` `[defer]` Gap (inne): komentarz modułu o braku `pid` — plik na liście „Never”; DW-NEW-backlog-52-1.
  - `[low]` `[reject]` Intent: części na żywo nie mają testu — `live checks off` z ticketu; decyzje przepływu są w czystych funkcjach z `-SelfTest`.
  - `[false]` `[reject]` Intent: licznik N + 1 nie jest w scorerach H i X — H sprawdza go próbkami, X i A funkcją licznika w przepływie, obie z `-SelfTest`.
  - `[false]` `[reject]` Intent: przy odmowie kod starego jest porównany z kodem nowego, nie z 0 — tak mówi AD-17 („jego kodem”).
  - `[low]` `[patch]` Intent: brak problemu, gdy żaden supervisor nie ma `stop` — H, X i A łapią to przez `Get-ClosingProblems` i regułę S2; w H2 naprawia to poprawka kroku 14.
  - `[false]` `[reject]` Intent: brak pola `breakaway` jest teraz problemem — decyzja 5; produkt pisze je od 14.2.
  - `[low]` `[defer]` Intent: `Get-RunEntries` dalej dzieli po kolejności — plik na liście „Never”; DW-NEW-backlog-52-1.
  - `[false]` `[reject]` Intent: `check-update.fixture.jsonl` poza listą plików — decyzja 6.
  - `[false]` `[reject]` Intent: H2 i bieg A mają drogę odmowy, choć BUG-04 i BUG-05 ich nie nazywają — tytuł ticketu obejmuje `check-supervise` i `check-update`.
  - `[low]` `[patch]` Intent: BUG-08 nie jest w diffie — ten sam krok zamknięcia DW-402 i DW-488.

## Design Notes

**Decyzje (auto), 2026-12-23, etap planu, ALDER:**
1. `pid` jest ostatnim polem koperty. Powód: wstawienie w środek rozrywa sąsiedztwo `"msg":"…","data"`, którego szukają skrypty w `tools/` (119 miejsc w 11 plikach); na końcu nie zmienia żadnego. Wzorzec modułu `"msg":"start".*"pid":(\d+)` trafia wtedy w `pid` koperty, równy `data.pid`.
2. `Format` czyta `Environment.ProcessId` sam (pole statyczne). Powód: sygnatura publiczna zostaje, a 8 plików testów woła `Format` bez zmian.
3. Podział decyduje dla każdego wpisu osobno (z `pid`: po pidzie; bez: po kolejności). Powód: decyzja ticketu „czytniki muszą przyjąć log bez `pid`”, a istniejące mutacje `InsertAfter` wstawiają linie bez `pid`.
4. Ticket obejmuje też przepływ na żywo kroków 13, 14, 15 i biegu A. Powód: opis ticketu („Biegi H i X dadzą fałszywy `FAIL`”) i naprawa (3) w DW-402; same reguły nie zamykają wpisu, bo czekanie na koniec starego supervisora daje `FAIL` przed regułami.
5. Pole `breakaway` jest wymagane. Powód: produkt pisze je zawsze od 14.2; brak pola to regresja, nie stary log.
6. `tools/fixtures/check-update.fixture.jsonl` zmienia się, choć nie ma go w prognozie plików. Powód: BUG-03 wymaga fikstury dla `Split-UpdateSupervisorRuns`; pliku nie ma na liście innych buildów.
7. Oba podziały zostają osobnymi funkcjami w swoich skryptach. Powód: wspólna funkcja należy do `MediaStation.Checks.psm1`, a jej test `tools/check-checks-module.ps1` zmienia inny build.

**Podział po `pid`.** Funkcja idzie po wpisach w kolejności i trzyma stan reguły kolejności (`$run`, `$child`) oraz mapę pid → właściciel.
- `start` z `--supervise`: nowy przebieg, właściciel pidu `data.pid`, `$run` wskazuje na niego. Jak dziś.
- `start` z `--apply-version` jako pierwszym argumentem: CLI przebiegu `$run`; pid CLI dostaje właściciela „CLI tego przebiegu”.
- inny `start`: dziecko przebiegu `$run` (dziecko po kolejności, bo wpis `start` nie niesie pidu supervisora); właściciel pidu to to dziecko. Zła para pokaże się w istniejącej regule `superviseChildStarted` kontra `start` dziecka.
- wpis z `pid`: właściciel z mapy. Supervisor: `SEntries`, a pierwszy `stop` to `Run.Stop`. Dziecko: `Entries`, pierwszy `stop` to `Child.Stop`. CLI: `ApplyVersionEntries`. Brak właściciela: wpis pominięty.
- wpis bez `pid`: dzisiejsze gałęzie (linie 250–267), bez zmian.
- Pole czytaj przez `$entry.PSObject.Properties['pid']` (wzór w linii 1085): `data.pid` to inne pole.
`Split-UpdateSupervisorRuns` robi to samo bez CLI.

**Reguła drogi przełączenia** (stary przebieg, nowy przebieg, wpis `superviseHandoff` albo `superviseRolledBack`):
- `breakaway` nie jest wartością logiczną: problem.
- `true`: zero `superviseBreakawayRefused` i zero `superviseHandoffWaiting` u starego; `stop` starego istnieje i ma kod 0.
- `false`: jeden `superviseBreakawayRefused` (`warn`, `win32Error` 5) przed wpisem przełączenia; jeden `superviseHandoffWaiting` z `supervisorPid` nowego po nim; zero `superviseHandoffWaitFailed`. Gdy nowy ma `stop`: stary ma `stop` nie wcześniejszy (`ts`) i z tym samym kodem. Gdy nowy nie ma `stop`: stary też nie.
- S2 w biegu X: `superviseHandoffWaiting` nie trafia na listę zakazanych (953); zapas `stop` z ostatniego dziecka (987–988) zostaje dla logu bez `pid`.

**Liczba procesów.** Oczekiwana liczba procesów `--supervise` = liczba przełączeń z `breakaway: false` + 1 (AD-17, „Długość”). H: próbki. Droga udana jak dziś. Droga odmowy: od pierwszej próbki z nowym supervisorem każda ma `OldAlive` i `NewSupervisors` = 1 (razem 2), jest co najmniej jedna taka, a próbka bez starego to problem. X: jedna liczba po gotowości dziecka S3.

**Przepływ na żywo** (nie biegnie w tym buildzie; kod musi się parsować w 5.1 i 7, a decyzje idą przez czyste funkcje z `-SelfTest`):
- Krok 13: pętla próbek czyta `superviseHandoff` starego z logu. Droga udana: koniec pętli jak dziś. Odmowa: koniec 30 s po pierwszym odczycie wpisu; brak wpisu w 120 s to problem. Przy odmowie `LastTaskResult` 0 i koniec starego (do 60 s) są sprawdzane po zamknięciu dziecka i końcu nowego supervisora.
- Krok 14: zamiast `Wait-SupervisorEnded` od razu: czekaj do 60 s na `superviseHandoff` supervisora N+1; droga udana: koniec w 60 s; odmowa: żywy przy znalezieniu nowej pary i koniec do 60 s po końcu nowego.
- Krok 15: czekaj do 90 s na `superviseHandoff` S1, potem jak w kroku 14; S3 i jego dziecko szukaj po pidzie w `.All` (S1 i S3 mają ten sam folder); po gotowości dziecka S3 sprawdź liczbę procesów; po końcu S3 przy odmowie czekaj na koniec S2 i S1 (do 60 s każdy), potem reguły.
- Bieg A (`check-update.ps1`): linia 1210 według drogi jak krok 14; czekanie na wpisy dziecka przez podział po `pid`, bo `Get-RunEntries -ThroughOtherStarts` kończy wycinek dziecka na `stop` starego supervisora.

**Fikstura, przykład kolejności 14.2 (droga udana, bieg H):**
```
…"msg":"superviseTaskRepointed",…,"pid":15000}
…"msg":"start","data":{"version":"0.0.1-selftest","pid":15100,"args":["--supervise","--rollback-to","0.0.0-selftest"]},"pid":15100}
…"msg":"superviseHandoff","data":{…,"supervisorPid":15100,"rollbackTo":"0.0.0-selftest","breakaway":true},"pid":15000}
…"msg":"start","data":{"version":"0.0.1-selftest","pid":15101,"args":[]},"pid":15101}
…"msg":"stop","data":{"exitCode":0},"pid":15000}
```

**Wpis DW-NEW-backlog-52-1 (treść).** `Get-RunEntries` (`tools/MediaStation.Checks.psm1:156`) kończy wycinek na `start` innego pidu albo na pierwszym `stop`, bo „log nie ma pidu w innych liniach”. Od tego ticketu koperta ma `pid`, a przy dwóch supervisorach `stop` innego procesu może skrócić wycinek. Ten ticket omija to w biegu A lokalnie. Naprawa: wycinek po `pid` koperty, z regułą kolejności dla logu bez pola; przypadek w `tools/check-checks-module.ps1`. `origin`: plan backlog-52; `location`: plik i linia jak wyżej; `severity: low`; `owner: backlog`; `status: open`.

## Verification

Maszyna: zapisz nazwę z komendy z AGENTS.md („Current machine”); plan powstał na ALDER (B760 Pro RS/D4). Przed każdym biegiem testów sprawdź mutex `Local\MediaStation.Gate` (DW-494). Cały wynik pełnego biegu `dotnet test` zapisz do pliku logu z briefu etapu i podaj tu ścieżkę oraz nazwę każdego czerwonego testu.

**Commands:**
- `dotnet test tests/MediaStation.Core.Tests --filter "Category!=Desktop&(FullyQualifiedName~JsonLinesLogTests|FullyQualifiedName~SuperviseModeSourceTests)"` -- expected: przed zmianą `JsonLinesLog.cs` czerwone nowe testy BUG-01 i BUG-02 (i poprawiona asercja linii); po zmianie kod 0. Dwa biegi z mutacją `SuperviseMode.cs` (BUG-07): czerwone, potem mutacja cofnięta.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-supervise.ps1 -SelfTest` -- expected: na starej logice czerwone nowe przypadki (jeden zapis wystarczy, jedna edycja); po zmianie kod 0 w obu edycjach, zero linii `CASE FAIL`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-update.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-update.ps1 -SelfTest` -- expected: jak wyżej.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: kod 0, zero testów czerwonych i pominiętych; raz, po ostatniej zmianie kodu.
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- expected: `SELFTESTS PASS`, kod 0.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: kod 0 (po poprzedniej komendzie).
- `git diff --stat <baza>..HEAD` -- expected: tylko pliki z listy zadań; `src/` tylko `JsonLinesLog.cs`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` -- gate not run: lead queues it (Backlog Lead puszcza bramkę na gałęzi integracyjnej).

**Biegi etapu dev (ALDER, B760 Pro RS/D4):**

Czerwone przed zmianą (baza `f702d2bb` z nowymi testami w drzewie):
- wąski `dotnet test` jak wyżej -- kod 2, 4 czerwone z 27: `Writes_compact_line_to_daily_file`, `Envelope_ends_with_the_pid_of_the_writing_process_and_keeps_the_other_fields`, `Unserializable_data_keeps_entry`, `Nan_in_data_keeps_entry`.
- `-SelfTest` na kopii `tools/` ze starą logiką (PowerShell 7) -- `check-supervise.ps1` kod 1, `93 of 379`; `check-update.ps1` kod 1, `25 of 112`.
- dwa biegi z mutacją `SuperviseMode.cs` (BUG-07) -- każdy kod 2, 1 czerwony z 13; mutacje cofnięte.

Commit `d001891e` (2026-12-23): wszystkie komendy poniżej kod 0 (`-SelfTest`: 379 i 112 przypadków). Pełny log: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\backlog-52-dev-test-1.log`, 6443 testy, 0 czerwonych, 0 pominiętych.

Commit `b2b8e92e` (2026-12-23 i 24, po poprawkach z przeglądu; ostatni commit kodu):
- `dotnet test tests/MediaStation.Core.Tests --filter "Category!=Desktop&(FullyQualifiedName~JsonLinesLogTests|FullyQualifiedName~SuperviseModeSourceTests)"` -- kod 0, 27 z 27.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1 -SelfTest` -- kod 0, `SELFTEST PASS: 383 cases`.
- `pwsh -NoProfile -File tools/check-supervise.ps1 -SelfTest` -- kod 0, `SELFTEST PASS: 383 cases`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-update.ps1 -SelfTest` -- kod 0, `SELFTEST PASS: 119 cases`.
- `pwsh -NoProfile -File tools/check-update.ps1 -SelfTest` -- kod 0, `SELFTEST PASS: 119 cases`.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- kod 0, 6443 testy, 0 czerwonych, 0 pominiętych; log `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\backlog-52-dev-test-2.log`.
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- kod 0, `SELFTESTS PASS: 27 checks x 2 editions + node --test (9 files)`.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- kod 0, `All module cases passed.`
- `git diff --stat f702d2bb..HEAD` -- tylko pliki zadań i ten plan; w `src/` tylko `JsonLinesLog.cs`.
- `tools/run-gates.ps1 -Ref <ref>` -- gate not run: lead queues it.

Po cofnięciu linii komentarza w `tools/MediaStation.Checks.psm1` (2026-12-24): plik jest bajt w bajt taki jak na `d001891e`, gdzie pełna weryfikacja była zielona, a reszta kodu jest taka jak na `b2b8e92e`. Powtórzone: oba `-SelfTest` w PowerShell 5.1 i 7 (kod 0; 383 i 119 przypadków) i `check-checks-module.ps1 -NoDesktop` (kod 0).

**Live (not-applicable: live checks off):**
- `pwsh -NoProfile -File tools/check-supervise.ps1 -Netflix -Manual`, kroki 13, 14 i 15: `PASS` na drodze, którą pokazuje log (z zadania testowego oczekiwana droga odmowy: `superviseBreakawayRefused`, `breakaway: false`, `superviseHandoffWaiting`, N + 1 procesów `--supervise`) -- not-applicable, powód `live checks off`.
- `pwsh -NoProfile -File tools/check-update.ps1 -GitHub -Manual`, krok A: `PASS` na drodze, którą pokazuje log -- not-applicable, powód `live checks off`.
- Log działającej aplikacji (`%LOCALAPPDATA%\MediaStation\logs\mediastation-<data>.jsonl`): każdy wpis supervisora i dziecka ma `pid` swojego procesu -- not-applicable, powód `live checks off`.

## Auto Run Result

Status: built

Etap dev, 2026-12-23 i 24, ALDER (B760 Pro RS/D4, Windows 11 Home), baza planu `f702d2bb902604fea21727e1a5021c91105d5454`.

**Zmiana.** Koperta wpisu logu ma `pid` procesu, który pisze. `check-supervise.ps1` i `check-update.ps1` dzielą log na przebiegi po tym polu, a log bez pola po kolejności wpisów. Reguły i przepływ biegów H, H2, X i A znają drogę udaną i drogę odmowy breakaway. Test źródłowy przypina launcher supervisora.

**Pliki:**
- `src/MediaStation.Core/Logging/JsonLinesLog.cs` -- pole `pid` na końcu koperty.
- `tests/MediaStation.Core.Tests/JsonLinesLogTests.cs` -- testy `pid`, także zapisu zapasowego.
- `tests/MediaStation.Core.Tests/SuperviseModeSourceTests.cs` -- test launchera (DW-488).
- `tools/check-supervise.ps1` -- podział po `pid`, reguły i przepływ obu dróg, przypadki `-SelfTest`.
- `tools/check-update.ps1` -- to samo dla biegu A.
- `tools/fixtures/check-supervise.fixture.jsonl`, `tools/fixtures/check-update.fixture.jsonl` -- kolejność z 14.2, `pid`, droga odmowy.
- `deferred-work.md` -- DW-402 i DW-488 zamknięte; DW-NEW-backlog-52-1, -2 i -3 dodane.

**Przegląd** (thorough, 4 soczewki): 28 znalezisk, high 0, medium 0, low 20, false 8.
- Poprawki (patch): 12, wszystkie `low` (opisy w Review Triage Log).
- Odłożone (defer): 5, `low` -- `Get-RunEntries` i jego komentarz, 3 znaleziska (DW-NEW-backlog-52-1), `coverage-map.json` (DW-NEW-backlog-52-2), tekst architektury (DW-NEW-backlog-52-3).
- Odrzucone (reject): 11:
  - wpisy nieznanego pidu -- każdy proces produktu pisze najpierw `start`;
  - dziecko idzie do supervisora po kolejności -- tylko przy nieudanym handoffie, który i tak daje `FAIL`;
  - zapas `stop` S2 -- wymaga dwóch anomalii naraz;
  - scorery testowane na logu bez `pid` -- czytają te same struktury;
  - S1 z odmową i S2 bez -- S2 dziedziczy job S1;
  - części na żywo bez testu -- `live checks off`;
  - licznik N + 1 poza scorerami -- sprawdzają go próbki i funkcja licznika;
  - kod starego porównany z kodem nowego -- tak mówi AD-17;
  - brak `breakaway` jest problemem -- decyzja 5;
  - fikstura `check-update` poza listą plików -- decyzja 6;
  - droga odmowy w H2 i A -- tytuł ticketu obejmuje oba checki.

**Follow-up review:** `false` (pierwsze przejście; poprawki: high 0, medium 0, low 12).

**Weryfikacja** na `b2b8e92e`, komendy i kody w `## Verification`: wszystkie kod 0; `dotnet test` 6443 z 6443; `-SelfTest` 383 i 119 przypadków w PowerShell 5.1 i 7; `SELFTESTS PASS`; moduł kontroli zielony. Bramka nie biegła (puszcza ją Backlog Lead). Live: not-applicable, `live checks off`.

**Ryzyka, które zostają:**
- Przepływ na żywo kroków 13, 14, 15 i biegu A nie biegł. Zweryfikowane są tylko czyste funkcje i parser.
- Droga odmowy X zakłada, że sprzątanie S3 pomija folder N+2; potwierdzi to dopiero bieg na żywo.
- `Get-RunEntries` modułu dalej dzieli po kolejności (DW-NEW-backlog-52-1).
