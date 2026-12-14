---
title: 'Skrypt biegu: wynik L5 z TRX (Category=Desktop) i z linii CASE; brak testu daje could-not-run'
type: feature
ticket: '15'
created: '2026-12-14'
status: ready-for-dev
baseline_revision: 'c4bfebd55d12b1929d2fb0e849fdc9885b3c9a47'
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

**Problem:** Skrypt żywego biegu (`tools/live-run.ps1`) pomija dziś każdą pozycję `desktop:` mapy (18 pozycji na `c4bfebd5`: 10 klas `desktop:<klasa>` i 8 przypadków `desktop:check-checks-module#<przypadek>`), więc L5 nie ma wyniku w `report.json` (Done when 5 epiki, AD-22). Klasa z cechą `Desktop`, której czytnik testu mapy nie widzi (DW-442), biegnie w L5 bez pozycji i bez wyniku.

**Approach:** Skrypt dostaje dwa wywołania L5, które biegną jako pierwsze w biegu: `dotnet test MediaStation.slnx --filter "Category=Desktop"` z plikami TRX i `check-checks-module.ps1 -DesktopOnly` w Windows PowerShell 5.1. Pozycję klasy skrypt ocenia z wierszy TRX tej klasy, a pozycję przypadku z linii `CASE`; brak testu albo przypadku daje `could-not-run no-test`, a klasa z TRX bez pozycji w mapie daje `fail no-map-item`. Oba polecenia to jeden szew (`-L5Invoker`), więc test podaje fałszywy TRX i fałszywe linie `CASE`, a żadne prawdziwe polecenie, okno ani test pulpitu nie biegnie.

## Boundaries & Constraints

**Always:**
- Pozycja L5 nigdy nie czeka na linię `STEP` i nie czyta kodu wyjścia polecenia; reguły L7 (`Get-LiveRunStepVerdict`) się nie zmieniają.
- Kierunek bezpieczny (AD-22): każdy stan bez pełnego dowodu (brak TRX, plik TRX nieczytelny, brak wiersza klasy, brak linii `CASE`, wynik bez `TestMethod`) daje `could-not-run` albo `fail`, nigdy `pass`.
- Nazwa testu z elementu `TestMethod` (`className` + `.` + `name`), nie z `testName` (AD-22, „Inwentarz bramki”); klasa pozycji to `className`.
- Szew `-L5Invoker` jest obowiązkowy w `Invoke-LiveRunPipeline`, jak `-IdleFacts` i `-InputWatch`: bez niego bieg kończy się na starcie z exit 2 (`LIVE-RUN could-not-run none`). `-TestPipeline` i self-test podają tylko szew fałszywy; prawdziwy invoker (`Get-LiveRunDefaultL5Invoker`) podłącza dopiero wpis 17.
- Pliki biegu (folder TRX) leżą pod `<ReportRoot>\<runId>\l5\`; testy używają folderu tymczasowego (strażnik 5.10: nic pod prawdziwym `%LOCALAPPDATA%\MediaStation`).
- Wywołania L5 przechodzą przez tę samą pętlę co checki: decyzja bezczynności przed nimi i między nimi, hak wejścia w trakcie, zatrzymanie biegu daje ich pozycjom `could-not-run <powód zatrzymania>`.
- Self-test biegnie w PowerShell 5.1 i 7 (bramka, krok `selftests`).

**Never:**
- Żaden test ani etap tego ticketu nie uruchamia `dotnet test --filter "Category=Desktop"`, `check-checks-module.ps1 -DesktopOnly` na prawdziwym pulpicie, aplikacji, Edge z oknem ani niczego na koncie Netflix.
- Bez zmian: czytnik klas testu mapy (`tools/test-coverage-map.ps1`, DW-442 zamyka skrypt biegu, nie czytnik), `tools/run-gates.ps1` (bez nowego kroku bramki), `tools/check-checks-module.ps1`, moduł `tools/MediaStation.Checks.psm1` (nowe powody NIE idą do `$script:StepReasons`), tekst architektury (AD-20/21/22: zmiany idą jako Open do Winstona przez Initiative Leada).
- Nie w tym tickecie: mutex bramki na czas L5 (wpis 16), prawdziwa ścieżka biegu, worktree biegu, build i limit czasu wywołania (wpis 17), przełącznik `live_run` (wpis 18).
- Żadnego ponowienia wywołania przez skrypt (AD-21: ponowienie to decyzja Leada).

## I/O & Edge-Case Matrix

Klasa = pozycja `desktop:<className>`; „wiersz” = jeden `UnitTestResult` z TRX biegu `Category=Desktop`. Przypadek = pozycja `desktop:check-checks-module#<przypadek>`.

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Klasa zielona, test zwykły | 2 metody klasy, każda 1 wiersz `Passed` | `pass`, evidence `TRX: 2 row(s) Passed` | — |
| Klasa zielona, teoria | metoda teorii z 3 wierszami `Passed` (osobne `UnitTest` z tym samym `TestMethod` i też jeden `testId` z kilkoma wynikami) | `pass` | — |
| Jeden wiersz teorii `Failed` | teoria 3 wiersze, jeden `Failed` | `fail` (bez powodu), evidence nazywa `className.name` i liczbę wierszy złych | — |
| Wynik inny niż `Passed`/`NotExecuted`/`NotRunnable` | `Error`, `Timeout`, `Aborted`, nieznany | `fail` | — |
| Brak klasy w TRX | pozycja klasy, TRX bez jej wiersza | `could-not-run no-test`, nigdy `pass` | — |
| Wiersz `NotRunnable` | test `Explicit` niewybrany (pomiar DW-301 w `ForegroundTextSinkNotepadTests`) | wiersz pominięty w ocenie; evidence liczy go (`1 NotRunnable left out`); klasa z samymi `NotRunnable` = `could-not-run no-test` | — |
| Jedno pominięcie | 1 wiersz `NotExecuted` (`Assert.Skip`), reszta `Passed` | `could-not-run skipped`, evidence z tekstem powodu | — |
| Więcej niż jedno pominięcie z powodem foreground | ≥2 wiersze `NotExecuted`, tekst (`Output/ErrorInfo/Message`, inaczej `Output/StdOut`) zawiera `DW-310` albo `DW-311` | `fail` (AD-20, DW-347), evidence z liczbą | — |
| Klasa z TRX bez pozycji (DW-442) | wiersze klasy `Ns.Hidden`, mapa bez `desktop:Ns.Hidden` | nowy wiersz wyniku `desktop:Ns.Hidden`, `mapStatus` `null` w `report.json`, `fail no-map-item`; wiersze na końcu, w porządku ordinal | — |
| Brak plików TRX | folder `l5\dotnet` pusty albo brak | każda klasa `could-not-run no-test`, evidence `no TRX file` | — |
| Problem TRX | plik nie jest XML albo wynik bez `TestMethod` | klasa, która byłaby `pass`, dostaje `could-not-run no-test` z problemem w evidence; `fail` zostaje `fail` | — |
| Przypadek zielony / czerwony | linia `CASE PASS <c>` / `CASE FAIL <c>` (linie szczegółu z wcięciem pomijane) | `pass` / `fail` | — |
| Brak przypadku w `CASE` | pozycja przypadku, brak jego linii (np. `physical-pixels` bez wyniku, albo `FAILED: the desktop cases stopped: ...`) | `could-not-run no-test`, evidence z ostatnią linią `FAILED:`/`DESKTOPONLY`, gdy jest | — |
| `CASE SKIP <c>: <powód>` | linia SKIP | `could-not-run skipped` | — |
| Przypadek dwa razy albo zła linia `CASE ` | dwie linie jednego przypadku / linia `CASE ` spoza formy `Write-CaseResult` | dwa razy: `fail` (evidence `printed twice`); zła linia bez nazwy: brak wiersza, a brakujące przypadki dostają `no-test` z tą linią w evidence | — |
| Zły `run` pozycji `desktop:` | klasa z `run` innym niż `dotnet test MediaStation.slnx --filter "Category=Desktop"`; przypadek z `run` innym niż `tools/check-checks-module.ps1 -DesktopOnly`; `desktop:check-<inny>#<c>` | `fail bad-run`, evidence z oczekiwanym tekstem albo `no L5 source for check-<inny>` | — |
| Bieg zatrzymany | `busy`/`locked` przed pierwszym wywołaniem, `user-returned` w trakcie L5 | pozycje L5 `could-not-run <powód>` (`New-LiveRunStoppedVerdict`) | — |
| Szew rzuca wyjątek | `-L5Invoker` rzuca | wywołanie bez linii i bez TRX: pozycje `could-not-run no-test`, `error` w zdarzeniu `invocation`; skrypt nie pada | — |
| Brak szwu | `Invoke-LiveRunPipeline` bez `-L5Invoker` | stop na starcie, exit 2, `LIVE-RUN could-not-run none` | — |
| Mapa bez pozycji `desktop:` | tylko pozycje checków | brak wywołań L5; zachowanie jak dziś | — |

</intent-contract>

## Code Map

- `tools/live-run.ps1` -- skrypt (2034 linii). Dot-source plików funkcji w l. 124-130; `-BreakRule` ValidateSet l. 112; `Get-LiveRunPlanLines` l. 153 (`-ShowPlan`); `Get-LiveRunDefaultInvoker` l. 166 (wzór dla invokera L5, ten sam `2>&1`, `TrimEnd("`r")`); `New-LiveRunFakeSeams` l. 213-329 (fałszywe szwy z JSON `-IdleFakePath`: tu dochodzi sekcja `l5`); `Invoke-RuleCases` l. 398 (przypadki w pamięci; przypadki `plan-desktop-items-are-not-of-this-ticket` l. 440, `plan-real-map-has-no-bad-run-and-no-unplanned-item` l. 469 (`desktopPlanned`), `desktop-items-have-no-result` l. 544 przypinają stare zachowanie i zmieniają się z tym ticketem); `Invoke-ProcessCases` l. 808 (dzieci `-TestPipeline`, fałszywa mapa l. 897 ma pozycję `desktop:Some.Test`, `show-plan-on-a-fake-map` l. 904); `Invoke-IdleRuleCases` l. 1359 (przypadek „pipeline needs -X” l. 1693 z listą szwów); `Invoke-BreakRuleCases` l. 1958 (mapa reguła -> przypadek); blok `-TestPipeline` l. 1993; komentarze o haku l. 44 i l. 1159 („desktop case of entry 14”, nieprawda: wpis 14 nie ma takiego przypadku; hak nie ma testu pulpitu, DW-515).
- `tools/live-run/plan.ps1` -- czyste reguły L7. `Get-LiveRunPlan` (l. 75) pomija `desktop:` (l. 86); `Get-LiveRunItemResults` (l. 204) pomija `desktop:` (l. 222); `New-LiveRunVerdict`, `Get-LiveRunWorst`, `New-LiveRunStoppedVerdict` (l. 186), `New-LiveRunItemResult` -- do ponownego użycia. Pozycje bez `run` szukają wywołań po `Script` (l. 248): wywołanie L5 ma inny `Kind`, więc nie może tu trafić.
- `tools/live-run/report.ps1` -- `Invoke-LiveRunPipeline` (l. 235): pętla wywołań l. 295-381 (decyzja przed pierwszym, lock, decyzje między, watch, `& $Invoker`, zdarzenie `invocation`), wyniki l. 397; `New-LiveRunReport` (l. 89) pisze `mapStatus` jako `[string]` (dla wiersza `no-map-item` ma pisać `null`); `Get-LiveRunVerdict` bez zmian.
- `tools/live-run/idle.ps1:21` -- komentarz o `-DesktopOnly` i haku (poprawka tekstu, jak l. 44 i 1159).
- `tools/live-run/l5.ps1` -- NOWY plik funkcji L5 (dot-source po `plan.ps1`, ta sama osłona `InvocationName -ne '.'`).
- `tools/run-gates.ps1:300-344` (`Get-TrxCounts`), `:388` (`Get-RunnerRecords`), `:206-207` (wzorce linii `CASE`) -- TYLKO do odczytu: wzór czytania TRX (`UnitTest` -> `TestMethod` po `id`, `UnitTestResult` po `testId`, wyniki `Passed` / `NotExecuted`,`NotRunnable` / reszta) i linii `CASE`. Skrypt bramki nie jest modułem (ma blok główny), więc `l5.ps1` ma własny czytnik z tą samą regułą nazwy; nie zmieniać `run-gates.ps1` (DW-448).
- `tools/MediaStation.Checks.psm1` -- TYLKO odczyt: `$script:StepReasons` (l. 2010), `Get-StepReasonResult` (l. 2015), `Get-StepLineProblems`, `Get-CaseFieldProblems` (l. 2206: walidacja nazwy przypadku przy czytaniu linii `CASE`), `Write-CaseResult` (l. 2223: forma `CASE PASS|FAIL <c>`, `CASE SKIP <c>: <r>`, szczegóły z 4 spacjami).
- `tools/check-checks-module.ps1` -- TYLKO odczyt: opis `-DesktopOnly` l. 195-201 (linia `edition`, linie `CASE`, `DESKTOPONLY cases=<n>`, werdykt; `FAILED: the desktop cases stopped: <m>` bez linii `DESKTOPONLY`; przypadek bez wyniku nie ma linii).
- `tools/coverage-map.json` -- 18 pozycji `desktop:` (recheck na `c4bfebd5`): 10 klas z `run` `dotnet test MediaStation.slnx --filter "Category=Desktop"`, 8 przypadków z `run` `tools/check-checks-module.ps1`. Plik ASCII, bez BOM.
- `tools/coverage-map.schema.md` -- l. 89 (`run` klas Desktop), l. 98 (`run` przypadków „stays tools/check-checks-module.ps1 … entry 15”).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- LF. DW-442 (l. 4793-4800, `status: open`), DW-347 (l. 3828-3837, częściowe zamknięcie przez bramkę). Wzór zamknięcia w miejscu: DW-436 (`status: closed` + linia `Update 2026-12-13 (auto), Amelia (ticket 6.6), ran on ALDER (...): zamknięty. ... Wynik: ...`).
- `tools/run-all-check-selftests.ps1` -- bez zmian: już wykrywa `live-run.ps1` po nazwie (6.6), więc nowe przypadki wchodzą do bramki same.

## Tasks & Acceptance

**Execution:**
- [ ] `tools/live-run/l5.ps1` (nowy) -- funkcje L5: (1) `Get-LiveRunL5Kind -Item` (czysta: `dotnet` dla `desktop:<klasa>`, `cases` dla `desktop:check-checks-module#<c>`, `none` dla `desktop:check-<inny>#<c>`) i stałe oczekiwanych `run` obu rodzajów; (2) `Read-LiveRunTrx -Folder` (pliki `*.trx` rekurencyjnie; zwraca `Files`, `Rows` {Class, Method, Outcome, Message}, `Problems`; nazwa z `TestMethod`, tekst pominięcia z `Output/ErrorInfo/Message`, inaczej `Output/StdOut`); (3) `Get-LiveRunDesktopClassVerdicts -Rows -Problems -Files` (czysta, reguły macierzy: klasy z wyniku i lista klas TRX); (4) `ConvertFrom-LiveRunCaseLines -Lines` (czysta: przypadek -> PASS/FAIL/SKIP, `Get-CaseFieldProblems` na nazwie, podwójne i złe linie jako problemy, ostatnia linia `FAILED:`/`DESKTOPONLY`); (5) `Get-LiveRunDesktopResults -Items -Plan -Trx -CaseLines -Stopped` (czysta: wynik każdej pozycji `desktop:` w kolejności mapy, `bad-run`, zatrzymanie, potem wiersze `no-map-item`); (6) `Get-LiveRunL5Command -Kind -Root -OutDir -SystemRoot` (czysta: `dotnet` + `test <Root>\MediaStation.slnx --filter Category=Desktop --logger trx --results-directory <OutDir>`; `<SystemRoot>\System32\WindowsPowerShell\v1.0\powershell.exe` + `-NoProfile -NonInteractive -ExecutionPolicy Bypass -File <Root>\tools\check-checks-module.ps1 -DesktopOnly`); (7) `Get-LiveRunDefaultL5Invoker` (prawdziwe uruchomienie polecenia z (6), linie wyjścia; tylko dla wpisu 17, żaden test go nie woła). Każda reguła z `-BreakRule` ma gałąź testową (`no-test`, `no-map-item`, `theory-row`) -- jedno źródło reguł L5, z którego korzysta skrypt i self-test.
- [ ] `tools/live-run/plan.ps1` -- `Get-LiveRunPlan` dodaje na początku planu do dwóch wywołań L5 (`Kind` `l5-dotnet`, `l5-cases`; `Key` = oczekiwany tekst `run` rodzaju; `ItemIds` = pozycje rodzaju; `Runs` = $true), gdy mapa ma co najmniej jedną pozycję rodzaju; wywołania checków dostają `Kind` `check`; wynik planu dostaje pole `L5` (liczba wywołań L5), `Count` i `Run` liczą je. `Get-LiveRunItemResults` dalej pomija `desktop:` i nie bierze wywołań o `Kind` innym niż `check`. Komentarze l. 77-78 i l. 209 zaktualizować.
- [ ] `tools/live-run/report.ps1` -- `Invoke-LiveRunPipeline`: parametr `-L5Invoker` (obowiązkowy, `throw 'live-run: the pipeline needs -L5Invoker, the seam of the L5 run'`); w pętli wywołanie `Kind` L5 woła `& $L5Invoker $invocation $outDir` (`$outDir` = `<runDir>\l5\dotnet` dla `l5-dotnet`, tworzony przed wywołaniem; dla `l5-cases` `<runDir>\l5\cases`); zdarzenie `invocation` ma `kind`, `command` z `Get-LiveRunL5Command`, `lines`, a dla `l5-dotnet` listę plików TRX; po pętli wyniki = wyniki L7 i wyniki `Get-LiveRunDesktopResults`, złożone w kolejności mapy, wiersze `no-map-item` na końcu. `New-LiveRunReport`: pusty `MapStatus` daje `mapStatus: null`. Komentarze opisu potoku (l. 236-249) o L5 i szwie.
- [ ] `tools/live-run.ps1` -- dot-source `l5.ps1`; `-BreakRule` + `no-test`, `no-map-item`, `theory-row` (ValidateSet, opis parametru, `Invoke-BreakRuleCases`: `no-test` -> `l5-class-missing-is-could-not-run`, `no-map-item` -> `l5-class-without-map-item-is-fail`, `theory-row` -> `l5-theory-one-failed-row-is-fail`); `-ShowPlan`: linia `PLAN L5 <key>` dla wywołania L5 i `l5=<d>` na końcu linii sumy; `New-LiveRunFakeSeams` zwraca `L5Invoker` z sekcji `l5` specyfikacji (`trx`: lista tekstów plików TRX do zapisu w `$OutDir`; `caseLines`: linie; `throws`: tekst wyjątku; brak sekcji: brak TRX i brak linii) i dopisuje ją do opisu formatu; opis skryptu (`.DESCRIPTION` l. 10, 52-53) i komentarze l. 44, l. 1159: hak LL nie ma testu pulpitu (DW-515), bez „entry 14”.
- [ ] `tools/live-run/idle.ps1` -- komentarz l. 21: ta sama poprawka (hak nie ma testu pulpitu, DW-515); kod bez zmian.
- [ ] `tools/live-run.ps1` (self-test) -- przypadki z macierzy na fałszywym TRX (XML z `xmlns` TeamTest 2010, `TestDefinitions/UnitTest/TestMethod`, `Results/UnitTestResult`) i fałszywych liniach `CASE`, w pamięci i przez `Read-LiveRunTrx` na plikach w folderze tymczasowym; zastąpienie trzech przypadków, które przypinały pomijanie `desktop:` (nowe nazwy, stare znikają, zapis w Implementation Notes); przypadek prawdziwej mapy `l5-real-map-desktop-runs` (każda pozycja `desktop:` ma oczekiwany `run`, plan ma 2 wywołania L5, `bad=0`); `l5-command-lines` (polecenia z `Get-LiveRunL5Command`, bez uruchomienia); `l5-reasons-are-not-step-reasons` (`Get-StepReasonResult` daje `''` dla `no-test`, `skipped`, `no-map-item`, a `Get-StepLineProblems` odrzuca `STEP 1 COULD-NOT-RUN no-test`); przypadki potoku w dziecku `-TestPipeline` z fałszywą mapą z pozycjami `desktop:` i sekcją `l5`: `pipeline-l5-results-in-report` (wyniki w `report.json`, `mapStatus: null` wiersza `no-map-item`, oba wywołania L5 przed checkami w zdarzeniach `invocation`, exit 1), `pipeline-l5-stopped-busy` (pozycje L5 `could-not-run busy`, żadne wywołanie), `pipeline-l5-invoker-throws` (`no-test`, zdarzenie z `error`); lista szwów przypadku l. 1693 dostaje `L5Invoker`; `show-plan-on-a-fake-map` oczekuje linii `PLAN L5`.
- [ ] `tools/coverage-map.json` -- `run` 8 pozycji `desktop:check-checks-module#<c>`: `tools/check-checks-module.ps1 -DesktopOnly` (zostaje ASCII, bez BOM; inne pola bez zmian).
- [ ] `tools/coverage-map.schema.md` -- l. 89 i l. 98: `run` przypadków to `tools/check-checks-module.ps1 -DesktopOnly`; skrypt biegu uruchamia oba źródła L5 sam (wywołanie w 5.1) i sprawdza, że `run` pozycji `desktop:` ma te teksty (`fail bad-run`); jak ocenia klasę i przypadek (skrót reguł macierzy, powody `no-test`, `skipped`, `no-map-item`).
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-442: w miejscu, `status: closed` i jedna linia `Update` w formie linii DW-436 (data builda, `(auto)`, `Amelia (ticket 6.15)`, maszyna zidentyfikowana według `AGENTS.md`, „Current machine”, potem `zamknięty.`) z wynikiem (reguła `no-map-item`, nazwy przypadków, commit); DW-347: linia `Update` (L5: ≥2 pominięcia z powodem foreground w klasie dają `fail`, jedno daje `could-not-run skipped`; status bez zmiany, właściciel inicjatywy); nowy wpis `### DW-NEW-6.15-1: Kształt prawdziwego TRX biegu Category=Desktop nie jest zmierzony` (severity medium: `NotRunnable` dla niewybranego `Explicit` według ADR bramki, miejsce tekstu pominięcia w TRX, nazwa klasy zagnieżdżonej i generycznej; sprawdza pierwszy żywy bieg; właściciel epic-zywy-bieg-raz-na-epike) i ten sam placeholder jako pozycja frontmatter `deferred` planu. Plik zostaje LF.

**Acceptance Criteria:**
- Given fałszywa mapa z pozycjami klas i przypadków oraz fałszywy TRX i fałszywe linie `CASE` z macierzy, when `tools/live-run.ps1 -SelfTest` biegnie w pwsh 7 i w Windows PowerShell 5.1, then każdy wiersz macierzy ma swój `CASE PASS` i wynik to `SELFTEST PASS`, exit 0.
- Given `-BreakRule no-test` (brak klasy albo przypadku daje `pass`), `no-map-item` albo `theory-row`, when self-test biegnie jako dziecko, then dziecko kończy się exit 1 z `CASE FAIL` przypadku tej reguły (przypadki `break-rule-<reguła>-is-red` zielone).
- Given dziecko `-TestPipeline` na fałszywej mapie z pozycjami `desktop:` i sekcją `l5`, when bieg się kończy, then `report.json` ma wynik każdej pozycji `desktop:` według macierzy, wiersz `no-map-item` z `mapStatus: null`, a `run.jsonl` pokazuje oba wywołania L5 przed wywołaniami checków; ostatnia linia to `LIVE-RUN red <ścieżka>`.
- Given prawdziwa mapa, when `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan`, then wyjście ma dwie linie `PLAN L5` (klasy i przypadki), żadnej `PLAN BAD-RUN`, a linia sumy kończy się `l5=2`; nic nie startuje.
- Given cała gałąź, when `tools/run-gates.ps1 -Ref 6.15`, then ostatnia linia to `GATE PASS`, `MAP covered=33 live-only=252 gap=0` (`gap` 0, `covered` nie maleje), krok `selftests` ma `live-run` w 5.1 i 7.
- Given `deferred-work.md` po zmianie, when czytam DW-442, then ma `status: closed` i linię `Update` z wynikiem i commitem; plan ma pozycję `deferred` dla DW-NEW-6.15-1, a plik ma ten wpis.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Maszyna planu: ALDER (`ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`), 2026-12-14; baza `c4bfebd5` (`git merge-base --is-ancestor` exit 0). Gałąź jeszcze `worktree/vibrant-summit` (nazwę zmienia Epic Lead).

Decyzje (2026-12-14 (auto), Plan 6.15):

1. **Powód braku testu: nowy `no-test`, nie `no-step-line`.** `no-step-line` znaczy „brak linii `STEP`”, a L5 z definicji nie czyta linii `STEP` (pkt (c) ticketu); jedno słowo, jedno znaczenie. `no-test` to `could-not-run`, którego Lead nie ponawia (nie ma go na liście ponowień AD-21: brak testu to wada mapy, filtra albo builda, nie stan maszyny). `no-test` NIE idzie do `$script:StepReasons` modułu: ta lista to powody linii `STEP`, które drukuje check; `no-step-line`, `no-reason`, `bad-step-line` i `bad-run` też tam nie są, bo to powody pozycji skryptu biegu. Gdyby `no-test` był na liście, check mógłby wydrukować `STEP x COULD-NOT-RUN no-test` i ukryć własną porażkę. Przypadek `l5-reasons-are-not-step-reasons` pilnuje tego rozdziału. Z tego samego powodu dwa inne powody skryptu: `skipped` (`could-not-run`: pominięcie testu albo linia `CASE SKIP`; AD-20 „każde pominięcie daje pozycji `could-not-run`”) i `no-map-item` (`fail`: klasa z TRX bez pozycji, DW-442, wada mapy). Tekst AD-22 o tych trzech powodach to Open dla Winstona.
2. **Edycja biegu `-DesktopOnly`: Windows PowerShell 5.1** (`%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe`), niezależnie od edycji samego `live-run.ps1`. Powody: (a) 5.1 jest w każdym Windows, także na UM760, gdzie użytkownik odbiera epikę; PowerShell 7 nie jest tam pewny, a checki i self-testy repo celują w 5.1 (tabela wersji architektury: „Windows PowerShell (checki i self-testy w 5.1)”); (b) reguła bramki („przypadek zaliczony, gdy ma PASS w 5.1 i w 7”) już co bramkę sprawdza w obu edycjach wszystko z `-DesktopOnly`, co biegnie bez pulpitu: odmowy (3 przypadki w dziecku) i reguły AST D1-D7; ciała przypadków pulpitu wołają te same funkcje modułu w obu edycjach; (c) jedna edycja skraca L5, a z nim czas, w którym wpis 16 trzyma mutex bramki. Ryzyko różnicy edycji na prawdziwym pulpicie zostaje dla odbioru (L8).
3. **Szew:** jeden parametr `-L5Invoker` (`param($Invocation, $OutDir)`, zwraca linie) dla obu poleceń. Test podaje szew fałszywy, który zapisuje fałszywe pliki TRX do `$OutDir` albo zwraca fałszywe linie `CASE`; czytnik TRX czyta więc prawdziwe pliki z dysku. Polecenia buduje czysta `Get-LiveRunL5Command` (test sprawdza ich tekst bez uruchomienia). Prawdziwy invoker istnieje, ale podaje go tylko wpis 17; szew obowiązkowy (bez wartości domyślnej), żeby nic nie uruchomiło prawdziwego `dotnet test` po cichu.
4. **L5 jako pierwsze wywołania biegu**, najpierw klasy, potem przypadki: pulpit jest wtedy czysty (checki zostawiają okna MediaStation i Edge, DW-514), a testy `ForegroundTextSinkNotepadTests` mniej tracą pierwszy plan (DW-310). Wpis 16 owija te dwa wywołania mutexem po `Kind`.
5. **`run` przypadków w mapie: `tools/check-checks-module.ps1 -DesktopOnly`** (otwarte z 6.14, D6). `run` mówi, jak człowiek uruchamia źródło wyniku pozycji (AD-22); bez `-DesktopOnly` człowiek uruchamia ok. 260 przypadków z Edge i regułami AST. Skrypt nie parsuje tych tekstów (polecenie L5 jest stałe w `l5.ps1`), ale sprawdza, że `run` każdej pozycji `desktop:` ma oczekiwany tekst (`fail bad-run`), więc mapa i skrypt nie rozjadą się po cichu. `id` się nie zmienia.
6. **`NotRunnable` pominięty w ocenie klasy:** AD-20 mówi, że pomiar DW-301 (`[Fact(Explicit = true)]`) nie biegnie w L5, a ADR `tools/adr-gate-fails-on-any-skipped-test-including-explicit.md` mówi, że niewybrany `Explicit` to w TRX `NotRunnable`. Liczenie go dałoby `ForegroundTextSinkNotepadTests` stałe `could-not-run`. Evidence zawsze podaje liczbę pominiętych `NotRunnable`; klasa z samymi `NotRunnable` to `no-test`. Kształt prawdziwego TRX nie jest zmierzony (live checks off): DW-NEW-6.15-1.
7. **DW-347 w L5:** reguła AD-20 („więcej niż jedno pominięcie w klasie z powodem foreground daje FAIL”) wchodzi tutaj, bo ten ticket daje wynik L5. Powód foreground = tekst pominięcia z `DW-310` albo `DW-311` (teksty `ForegroundTextSinkNotepadTests`, ticket 11.18). DW-347 dostaje linię `Update`, nie zamknięcie (właściciel inicjatywa).
8. **Komentarze o haku LL** (Open 1 z 6.14): poprawka tekstu w `live-run.ps1` l. 44, l. 1159 i `idle.ps1` l. 21 („hak nie ma testu pulpitu, DW-515”), bez zmiany kodu.

Przykład fałszywego TRX (forma; wiersz teorii `Failed`):

```xml
<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"><TestDefinitions>
 <UnitTest id="u1"><TestMethod className="Ns.ClassA" name="Plain" /></UnitTest>
 <UnitTest id="u2"><TestMethod className="Ns.ClassA" name="Theory" /></UnitTest>
 <UnitTest id="u3"><TestMethod className="Ns.ClassA" name="Theory" /></UnitTest></TestDefinitions>
 <Results><UnitTestResult testId="u1" testName="Ns.ClassA.Plain" outcome="Passed" />
 <UnitTestResult testId="u2" testName="Ns.ClassA.Theory(x: 1)" outcome="Passed" />
 <UnitTestResult testId="u3" testName="Ns.ClassA.Theory(x: 2)" outcome="Failed" /></Results></TestRun>
```

## Verification

**Commands:**
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` -- expected: exit 0, `SELFTEST PASS: <n> cases`, w tym nowe przypadki L5 i `break-rule-no-test-is-red`, `break-rule-no-map-item-is-red`, `break-rule-theory-row-is-red`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` -- expected: to samo w 5.1.
- `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` -- expected: exit 0, dwie linie `PLAN L5`, brak `PLAN BAD-RUN`, suma z `l5=2`.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (raz, wyjście do logu) -- expected: exit 0, 0 failed.
- `tools/run-gates.ps1 -Ref 6.15` (w tle, limit 45 min lub więcej) -- expected: `GATE PASS`, `MAP covered=33 live-only=252 gap=0`, `selftests` z `live-run` w 5.1 i 7.
- `git diff --stat` i `git diff -- _bmad-output/initiative-mediastation-mvp/deferred-work.md tools/coverage-map.json` -- expected: tylko zmienione linie, LF w `deferred-work.md`, mapa ASCII bez BOM.

**Live (not-applicable: live checks off):**
- Prawdziwy `dotnet test MediaStation.slnx --filter "Category=Desktop"` z TRX na pulpicie i ocena 10 klas (kształt `NotRunnable`, tekst pominięcia, nazwy klas) -- not-applicable, live checks off (DW-NEW-6.15-1; pierwszy żywy bieg).
- Prawdziwy `powershell.exe ... tools/check-checks-module.ps1 -DesktopOnly` na pulpicie i ocena 8 przypadków -- not-applicable, live checks off.
- Pełny bieg L5 pod `tools/live-run.ps1` z prawdziwym invokerem (`Get-LiveRunDefaultL5Invoker`) -- not-applicable, live checks off (ścieżkę biegu podłącza wpis 17).

## Auto Run Result

Etap planu (bmad-build-auto, trasa `full`, `Halt after planning.`), 2026-12-14, ALDER (`B760 Pro RS/D4`), baza `c4bfebd55d12b1929d2fb0e849fdc9885b3c9a47`. Plan przeszedł bramkę READY FOR DEVELOPMENT; zatrzymanie po planowaniu. Żadnego kodu, testu ani biegu w tym etapie (live checks off, verification stage off). Decyzje (auto) z 2026-12-14 są w `## Design Notes` (1-8).