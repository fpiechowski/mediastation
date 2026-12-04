---
title: 'Kroki i mapa: check-native-tracer, -shell-long-title i -foreground-report'
type: feature
ticket: 10
created: '2026-12-04'
status: built
baseline_revision: '5da3c92cb7792c0ef5e740f74e82dc2b0c84e8db'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/tools/coverage-map.schema.md']
warnings: []
deferred:
  - summary: >-
      Unguarded statements in the finally block of check-native-tracer (Get-ProcessesUnder, Stop-ProcessesUnder) and check-shell-long-title (Get-CimInstance) can throw, and then the run ends with an error and no STEP lines.
    evidence: |-
      The finally blocks are unchanged by this ticket; the throw already ended the run with exit 1 and no verdict line before it. The STEP lines now come after the finally block, so a throw there leaves them out.
    location: >-
      tools/check-native-tracer.ps1 (finally), tools/check-shell-long-title.ps1 (finally)
    severity: low
  - summary: >-
      No test runs the lock route of check-native-tracer and check-foreground-report end to end (Wait-ForegroundLock, then Stop-CouldNotRun -StepReason 'lock'); the steps: lock cases call Write-RunSteps directly.
    evidence: |-
      The child cases stop at the first preflight exit. A child run of the lock route needs a held foreground.lock and waits at least 1 minute (-LockWaitMinutes has ValidateRange 1..1440). This is the open DW-431 (no -Io seam).
    location: >-
      tools/check-native-tracer.ps1 (preflight), tools/check-foreground-report.ps1 (preflight)
    severity: low
---

<intent-contract>

## Intent

**Problem:** Trzy żywe checki (`check-native-tracer`, `check-foreground-report`, `check-shell-long-title`) nie deklarują `$Steps` i nie drukują linii `STEP`. Ich self-testy drukują stare formaty (`PASS <przypadek>`, `ok <przypadek>`), więc bramka nie ma ich przypadków w inwentarzu, a mapa nie ma pozycji ich kroków (AD-22, R1).

**Approach:** Każdy check dostaje literał `$Steps` z krokami, które dziś nazywa, i dokładnie jedną linię `STEP` na krok. Linie drukuje na końcu biegu jedna lokalna funkcja z faktów biegu (wzór `Write-SuiteSteps` z 3.9), więc self-test sprawdza każdą regułę wyniku w procesie, na fałszywych faktach. Self-testy przechodzą na `Write-CaseResult` i dostają przypadek dziecka na brakującym warunku wstępnym. `tools/coverage-map.json` dostaje 11 pozycji.

## Boundaries & Constraints

**Always:**
- Kod, komentarze i wyjście po angielsku, ASD-STE100, tylko ASCII w `.ps1` i w mapie, CRLF i brak BOM jak dziś. Każdy zmieniony skrypt działa w Windows PowerShell 5.1 i w pwsh 7.
- Kroki (decyzja w Design Notes), literał raz, na najwyższym poziomie, zaraz po `Import-Module`:
  - `check-native-tracer`: `$Steps = @('N1', 'N2', 'N3', 'N4', 'R1', 'R2', 'R3')`;
  - `check-foreground-report`: `$Steps = @('1', '2', '3')`;
  - `check-shell-long-title`: `$Steps = @('all')`.
- Każdy krok ma w checku jawne wywołanie `Write-StepResult -Id '<krok>' ...` ze stałym tekstem `-Id` (strażnik AST z 3.22, polecenie AST z `## Verification`).
- `native-tracer` i `foreground-report` mają te same dane biegu i jedną lokalną funkcję `Write-RunSteps`:
  - `$stepMarks` (`[ordered]@{}`: krok → `$problems.Count` w chwili, gdy krok się zaczyna; kroki zaczynają się w kolejności `$Steps`), `$stepsDone` (kroki, których blok doszedł do końca), `$stepLedger` (HashSet dla `-Ledger`);
  - `Write-RunSteps -Marks -Done -Final -Reason -Ledger` (`foreground-report` także `-NoSilentShellRaise`) drukuje linie wszystkich kroków w kolejności `$Steps`. Okno kroku to problemy od jego znacznika do znacznika następnego rozpoczętego kroku; ostatni rozpoczęty krok ma okno do `-Final`. Reguła: krok bez znacznika → `COULD-NOT-RUN` z `-Reason` (`''` albo `lock`); okno z problemem → `FAIL`; krok w `-Done` bez problemu → `PASS`; krok rozpoczęty, nie w `-Done`, bez problemu → `COULD-NOT-RUN` bez powodu. W `foreground-report` `-NoSilentShellRaise` zmienia `PASS` kroku `2` na `COULD-NOT-RUN` bez powodu;
  - funkcja stoi przed self-testem (self-test ją woła); jej jedyne wyjście to linie `STEP` (`Write-Host`);
  - bieg woła ją raz, po bloku `finally`, przed `Write-Host ''`, z `-Final $problems.Count`; `foreground-report` przed rekordem `summary` (565) i z `-NoSilentShellRaise:($silentShellSteps -eq 0)`.
- `Stop-CouldNotRun` w obu: `param([string]$Reason, [string]$StepReason = '')`, potem `Write-RunSteps` z pustymi znacznikami i `-Reason $StepReason`, potem ta sama linia `VERDICT could not run: <Reason>`, potem `exit 2` jako własna instrukcja bloku funkcji (reguła `stop-functions`). Każde wyjście `could not run` przed `try` idzie przez nią; zajęty `foreground.lock` z `-StepReason 'lock'`. Para `$lockReason = Wait-ForegroundLock` / `if ($lockReason) { Stop-CouldNotRun ... }` zostaje obok siebie (reguły `lock-callers`, `lock-required`).
- Granice kroków (znacznik na początku, wpis do `$stepsDone` na końcu bloku):
  - `native-tracer`: `N1` od pierwszej instrukcji `try` (kopia aplikacji, `install.json`, build stand-in, `Write-CheckConfig`, `Start-Run`) do końca N1; `N2` z podkrokami `N2b` i `N2c`; `N3`; `N4` z sumą całego biegu Notatnika i `Stop-Run`; `R1` od `$script:AppId = $StandinAppId`; `R2`; `R3` z Zamknij i rekordem `summary-r`.
  - `foreground-report`: `1` od pierwszej instrukcji `try` (świadek, obce okno) do końca pętli startów; `2` od `Note '=== 2. raises ==='` do końca pętli podniesień; `3` od `Note '=== 3. Alt+Tab ==='` do `$app = $null` po `Stop-App`.
- `shell-long-title`: po bloku `finally`, przed `Write-Host ''`: `Write-StepResult -Id 'all' -Result $(if ($problems.Count -gt 0) { 'FAIL' } else { 'PASS' }) -Ledger $stepLedger`. Ścieżki `could not run` ten check nie ma.
- Self-testy: każdy przypadek drukuje `CASE PASS|FAIL <przypadek>` przez `Write-CaseResult` z jednym ledgerem na bieg; szczegół porażki idzie do `-Detail`. Dzisiejsze nazwy przypadków zostają. Linie końcowe (`All self-test cases passed.` / `FAILED: <n> case(s)`, `VERDICT PASS|FAIL: <n> self-test cases`, `SELFTEST PASS|FAIL: ...`) i kody wyjścia self-testów zostają; liczba w nich to nowa liczba przypadków. Przypadki `steps:` w procesie łapią linie przez `& { ... } 6>&1` i sprawdzają je też przez `Get-StepLineProblems -Steps $Steps` (bez problemów).
- Przypadek dziecka (wzór `Invoke-Case` z `check-browserhost-restart`): dziecko tej edycji (`(Get-Process -Id $PID).Path`), `$ErrorActionPreference = 'Continue'` w self-teście, folder tymczasowy usunięty w `finally`. Jeden bieg dziecka daje dwa przypadki: `<nazwa>` (kod i linia werdyktu) i `steps: <nazwa>` (linie `STEP` dokładnie jak w I/O Matrix, w kolejności `$Steps`, każda przed linią `VERDICT`, żadna po niej).
- `.DESCRIPTION` każdego checku dostaje akapit „Steps (AD-22)” (kroki, reguła wyniku, miejsce linii); opis `-SelfTest` mówi o liniach `CASE` i przypadkach `steps:`.
- Nowy wpis w `deferred-work.md` bez numeru: `DW-NEW-3.10-1` w nagłówku i w każdym cytowaniu.

**Never:**
- Bez zmiany tego, co krok robi i sprawdza: te same działania na aplikacji, oknach, Edge i Notatniku, te same problemy, te same kody wyjścia (`native-tracer` 0, 1, 2; `foreground-report` 0, 1, 2 z `undecided`; `shell-long-title` 0, 1), te same linie `VERDICT ...`, `FAIL (<n> problems)` z `  - <problem>`, `PASS: ...`, `Evidence:`, ta sama linia `Silent steps ...` i te same pliki dowodów.
- Bez przenoszenia instrukcji spoza `try` do `try` (np. `native-tracer` 348–364, `Get-CimInstance`, `Get-FolderHash`).
- Bez nowego kroku bramki, nowego testu xUnit, zmiany `tools/run-gates.ps1`, `tools/MediaStation.Checks.psm1`, `tools/coverage-map.schema.md`, `tools/check-checks-module.ps1`, `tools/test-coverage-map.ps1`, innych checków, `AGENTS.md` i architektury.
- Bez szwu `-Io` (DW-431), bez zamykania DW-429, DW-430, DW-431, DW-432, bez lintu na zagnieżdżone `$steps` (3.22), bez poprawki checków z `DW-NEW-3.10-1`.
- Bez pozycji `covered` (Design Notes).
- Bez pól `tracker_id`/`remote` i narzędzi trackera.
- Bez żywego checku (także `check-shell-long-title` bez `-SelfTest`), aplikacji, Edge i niczego na Netflix: live checks off.

## I/O & Edge-Case Matrix

Self-test `native-tracer` (`-SelfTest`, w 5.1 i w pwsh):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| 35 dzisiejszych przypadków | sztuczne wpisy, listy stand-in, tytuły (jak dziś) | po jednej linii `CASE PASS <nazwa>`, nazwy jak dziś (`R2: a clean start-branch run`, ..., `N2: no window class`) | przypadek czerwony: `CASE FAIL <nazwa>` ze szczegółem, `FAILED: <n> case(s)`, exit 1 |
| `no MediaStation.exe` | dziecko: `-MediaStation <tmp>\missing.exe -EvidenceDir <tmp>\evidence` | exit 2 i dokładnie jedna linia `VERDICT could not run: MediaStation.exe not found...` | inny kod albo inna liczba linii: `CASE FAIL` z wyjściem dziecka |
| `steps: no MediaStation.exe` | wyjście tego samego dziecka | `STEP N1 COULD-NOT-RUN` ... `STEP R3 COULD-NOT-RUN` (7) | brakująca, podwójna, inna albo późniejsza linia: `CASE FAIL` |
| `steps: a full run` | znaczniki `N1`..`R3` = 0, wszystkie w `Done`, `Final` 0 | 7 × `STEP <id> PASS` | każda inna lista: `CASE FAIL` z listą i oczekiwaną |
| `steps: a problem in N3` | `N1`..`N3` = 0, `N4`..`R3` = 1, wszystkie w `Done`, `Final` 1 | `N3 FAIL`, reszta `PASS` | jw. |
| `steps: run aborted in R2` | znaczniki `N1`..`R2` = 0, `Done` `N1`..`R1`, `Final` 1 | `N1`..`R1 PASS`, `R2 FAIL`, `R3 COULD-NOT-RUN` | jw. |
| `steps: a cleanup problem` | wszystkie = 0 i w `Done`, `Final` 1 | `R3 FAIL`, reszta `PASS` | jw. |
| `steps: lock` | brak znaczników, `Reason` `lock` | 7 × `STEP <id> COULD-NOT-RUN lock` | jw. |

Self-test `foreground-report` (`-SelfTest`, w 5.1 i w pwsh):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| 14 dzisiejszych przypadków | tabele `Test-ForegroundStep` i `Test-HookReported` (jak dziś) | po jednej linii `CASE PASS <nazwa>` (`matching`, ..., `no step with an event`) | `CASE FAIL <nazwa>` z wynikiem, `VERDICT FAIL: <n> self-test cases`, exit 1 |
| `no MediaStation.exe` | dziecko: `-MediaStation <tmp>\missing.exe -LogsDir <tmp>\logs -EvidenceDir <tmp>\evidence` | exit 2 i jedna linia `VERDICT could not run: MediaStation.exe not found...` | `CASE FAIL` z wyjściem dziecka |
| `steps: no MediaStation.exe` | wyjście tego samego dziecka | `STEP 1 COULD-NOT-RUN`, `STEP 2 COULD-NOT-RUN`, `STEP 3 COULD-NOT-RUN` | jw. |
| `steps: a full run` | `1`,`2`,`3` = 0, wszystkie w `Done`, `Final` 0 | `1 PASS`, `2 PASS`, `3 PASS` | `CASE FAIL` z listą |
| `steps: no silent raise of the shell` | jak wyżej, `-NoSilentShellRaise` | `1 PASS`, `2 COULD-NOT-RUN`, `3 PASS` | jw. |
| `steps: a problem in step 1` | `1` = 0, `2`,`3` = 1, wszystkie w `Done`, `Final` 1 | `1 FAIL`, `2 PASS`, `3 PASS` | jw. |
| `steps: a problem in step 2 and no silent raise` | `1`,`2` = 0, `3` = 1, wszystkie w `Done`, `Final` 1, `-NoSilentShellRaise` | `1 PASS`, `2 FAIL`, `3 PASS` | jw. |
| `steps: could not run in step 2` | `1`,`2` = 0, `Done` `1`, `Final` 0 | `1 PASS`, `2 COULD-NOT-RUN`, `3 COULD-NOT-RUN` | jw. |
| `steps: run aborted in step 3` | wszystkie = 0, `Done` `1`,`2`, `Final` 1 | `1 PASS`, `2 PASS`, `3 FAIL` | jw. |
| `steps: a cleanup problem` | wszystkie = 0 i w `Done`, `Final` 1 | `1 PASS`, `2 PASS`, `3 FAIL` | jw. |
| `steps: lock` | brak znaczników, `Reason` `lock` | 3 × `STEP <id> COULD-NOT-RUN lock` | jw. |

Self-test `shell-long-title` (`-SelfTest`, w 5.1 i w pwsh):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| 16 dzisiejszych przypadków | układy z `Invoke-SelfTest` (jak dziś) | po jednej linii `CASE PASS <nazwa>` (`layout passes`, ..., `tiles missing`) | `CASE FAIL <nazwa>` z problemami, `SELFTEST FAIL: <n> of <m>`, exit 1 |
| `no built Shell` | dziecko: `-ShellDir <tmp>\missing -LogsDir <tmp>\logs -Edge <tmp>\missing-edge.exe` | exit 1, jedna linia `VERDICT FAIL (1 problems)` i linia problemu `no built Shell in ...`; Edge nie startuje | `CASE FAIL` z wyjściem dziecka |
| `steps: no built Shell` | wyjście tego samego dziecka | dokładnie `STEP all FAIL`, przed linią `VERDICT` | jw. |

Razem linii `CASE` na edycję: `native-tracer` 42, `foreground-report` 24, `shell-long-title` 18.

Żywy bieg (tylko kontrakt, `not-applicable`: live checks off): każdy check daje po jednej linii `STEP` na krok przed pustą linią, `Evidence:` i werdyktem; problem sprzątania daje `FAIL` ostatniego rozpoczętego kroku; `foreground-report` z werdyktem `undecided` daje `STEP 2 COULD-NOT-RUN`, a z `could not run` w kroku daje `COULD-NOT-RUN` temu krokowi i dalszym.

</intent-contract>

## Code Map

Numery linii na `5da3c92`.

- `tools/check-browserhost-restart.ps1` -- wzór, bez zmian: akapit „Steps (AD-22)” (39–43), `$Steps` po `Import-Module` (80), `Stop-CouldNotRun` z `-StepReason` (364–370), `Invoke-SelfTest` z `$caseLedger`, `$edition`, `Invoke-Case` (dwa przypadki z jednego dziecka, 372–427).
- `tools/check-browserhost-e2e.ps1` -- wzór, bez zmian: `Write-SuiteSteps` (czysta funkcja z jawnymi `Write-StepResult -Id '<krok>'`) i przypadki `steps:` z `6>&1` w self-teście (3.9).
- `tools/MediaStation.Checks.psm1` -- tylko użycie: `Write-StepResult` (1599; rzuca przy złym polu i przy drugiej linii kroku w ledgerze), `Get-StepLineProblems` (1614), `Write-CaseResult` (1661; `-Detail` tylko z FAIL). Moduł ma już `Complete-Step`: nowa funkcja nie nosi tej nazwy.
- `tools/check-native-tracer.ps1` -- `.DESCRIPTION` (5–60: akapit „Steps (AD-22)” po kodach wyjścia, 58), `.PARAMETER SelfTest` (72–74). `$Steps` po `Import-Module` (87). `Stop-CouldNotRun` (136, dziś jedna linia). `Invoke-SelfTest` (239–330): `Assert-Case` (242–245) na `Write-CaseResult`, nowe przypadki przed końcem (327). Wyjścia preflightu: 335–337 (już `Stop-CouldNotRun`), 341 (`lock`), 342, 345 (po `$mutexProbe.Dispose()`), 346 (dziś `Write-Host ...; exit 2`). Kroki w `try` (389–637): `N1` 390–418; `N2` 420–483 (`N2b` 448–469, `N2c` 471–483); `N3` 485–497; `N4` 499–541; `R1` 543–572; `R2` 574–600; `R3` 602–636. `catch` 638–640 (`run aborted`), `finally` 641–666 (sprzątanie i izolacja: problemy idą do okna ostatniego rozpoczętego kroku). Wywołanie `Write-RunSteps` przed 668. Brak zmiennej `$steps`.
- `tools/check-foreground-report.ps1` -- `.DESCRIPTION` (6–35: akapit „Steps (AD-22)” po kodach wyjścia, 32–34; zdanie o `-SelfTest`, 29–30). `$Steps` po `Import-Module` (51). `Write-RunSteps` po `Test-HookReported` (80–85), przed `if ($SelfTest)` (87). Self-test w bloku `if` (87–123): linie `Write-Host` przypadków (106, 118) na `Write-CaseResult`, nowe przypadki przed linią końcową (120). `Stop-CouldNotRun` (298) dostaje `-StepReason`; `Abort-CouldNotRun` (302–307) bez zmian. Preflight 473, 475 (`lock`), 476. Kroki w `try` (492–543): `1` 493–508, `2` 510–527, `3` 529–542. `catch` 544–546 (`couldNotRun` nie dodaje problemu), `finally` 547–563. Wywołanie `Write-RunSteps` po `finally`, przed `Add-Jsonl` `summary` (565). Zmienna pętli `$step` (522, 535) to nie `$Steps`.
- `tools/check-shell-long-title.ps1` -- `.DESCRIPTION` (6–13: akapit „Steps (AD-22)” po kodach wyjścia, 13), `.PARAMETER SelfTest` (15–16). `$Steps` i `$stepLedger` po `Import-Module` (36). `Invoke-SelfTest` (67–111) zwraca kod (113: `exit (Invoke-SelfTest)`), więc nic poza kodem nie idzie do strumienia wyjścia; linie 104–105 na `Write-CaseResult`; przypadek dziecka przed linią końcową (108). Dziecko kończy się w `try` na 200 (`no built Shell`) przed portem i Edge. Linia `STEP all` po `finally` (273–286), przed 288.
- `tools/coverage-map.json` -- 11 nowych pozycji na końcu `items` (Design Notes); dzisiejsze 64 bez zmian; ASCII, bez BOM, CRLF.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis `DW-NEW-3.10-1` po DW-432 (forma wpisu jak DW-432; LF, tekst po polsku).
- `tools/test-coverage-map.ps1` -- tylko odczyt: `Get-StepsDeclaration` (141–204; przypisanie najwyższego poziomu, literał stałych napisów), linie `FAIL <id>: ...`, `MAP ...`, `MAPTEST PASS|FAIL`; parametry `-MapPath`, `-InventoryDir`.
- `tools/check-checks-module.ps1` -- tylko odczyt: `$stopCommands` (260), `Get-LooseLockCalls` (285–308), `Get-LooseStopDefinitions` (322–331), `$foregroundChecks` (372–378; `native-tracer` i `foreground-report` na liście).
- `tools/run-gates.ps1` -- tylko odczyt: linie `CASE` idą do `cases.jsonl`; inna linia nie jest przypadkiem.

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-native-tracer.ps1` -- `$Steps`, `$stepMarks`/`$stepsDone`/`$stepLedger`, `Write-RunSteps`, znaczniki i `Done` na granicach 7 kroków, wywołanie po `finally`, `Stop-CouldNotRun` z `-StepReason` dla 7 wyjść preflightu, self-test na `Write-CaseResult` z 7 nowymi przypadkami, `.DESCRIPTION` i `.PARAMETER SelfTest` -- protokół kroków i `CASE` (AD-22).
- [x] `tools/check-foreground-report.ps1` -- to samo dla 3 kroków, `-NoSilentShellRaise`, 3 wyjścia preflightu, self-test z 10 nowymi przypadkami, `.DESCRIPTION` -- jw.
- [x] `tools/check-shell-long-title.ps1` -- `$Steps = @('all')`, linia `STEP all` po `finally`, self-test na `Write-CaseResult` z przypadkiem dziecka, `.DESCRIPTION` i `.PARAMETER SelfTest` -- jw.
- [x] `tools/coverage-map.json` -- 11 pozycji z tabeli Design Notes -- bijekcja kroków w teście mapy (R1).
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis `DW-NEW-3.10-1` (Design Notes) -- dziura w czterech checkach z 3.7–3.8 idzie do właściciela.
- [x] Ten plan -- liczby „po” z faktycznych biegów i zapis poleceń -- dowód.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when self-test każdego z trzech checków biegnie w 5.1 i w pwsh, then exit 0, liczba linii `CASE PASS` 42, 24 i 18, każda nazwa raz, 0 `CASE FAIL`, żadnej linii, która zaczyna się od `PASS `, `FAIL ` albo `ok `, a przypadki `steps:` i przypadki dzieci są `PASS`.
- Given ta sama gałąź, when biegnie polecenie AST z `## Verification` na trzech checkach, then każdy ma `declarations=1`, kroki jak w Boundaries, `missing=[]` i `ASTSTEPS PASS`, exit 0; when to samo biegnie na `native-tracer` z `-Replace "Write-StepResult -Id 'R3'" -With "Write-StepResult -Id 'x3'"`, then `missing=[R3]`, `ASTSTEPS FAIL`, exit 1.
- Given ta sama gałąź, when biegnie `pwsh tools/check-checks-module.ps1 -NoDesktop` i to samo w 5.1, then exit 0 i `All module cases passed.`; reguły `stop-functions`, `lock-callers` i `lock-required` zielone.
- Given ta sama gałąź, when biegnie `tools/test-coverage-map.ps1 -SelfTest` w 5.1 i w pwsh, then `SELFTEST PASS: 86 cases`, exit 0.
- Given ta sama gałąź, when bramka biegnie raz w pwsh ze świeżym `-Ref`, then exit 0 i `GATE PASS`; `DOTNET ... failed=0 skipped=0`; `RUNNER selftest passed=560 failed=0 skipped=0` (392 + 2 × (42 + 24 + 18)); `MAP covered=2 live-only=65 gap=8`; linie `RUNNER dotnet|vitest|node|check` i `CHECKS` jak w `3.9-dev-gate.log` (inna liczba: dev zapisuje ją z powodem); `inventory\cases.jsonl` ma 42, 24 i 18 rekordów `PASS` tych checków w `5.1` i w `7`, 0 innych.
- Given inwentarz tego biegu i kopie mapy w folderze tymczasowym, when kopia nie ma pozycji `check-native-tracer#R3`, ma dodatkową pozycję `check-foreground-report#4` albo ma pozycję `check-shell-long-title#all` bez `owner`, then test mapy daje exit 1 i jedną linię `FAIL` z tym id (`the step has no item in the map`, `the item has no step in a $Steps declaration`, `a gap item needs an owner`); kopia bez zmian daje exit 0.
- Given ten sam bieg bramki, when porównać czasy z `3.9-dev-gate.log` (suma kroków 1107,1 s, `selftests` 438,7 s), then `selftests` rośnie najwyżej o ok. 20 s, a suma najwyżej o ok. 40 s; więcej dev zapisuje w planie dla Epic Leada (nie porażka ticketu).

## Implementation Notes

Dev, 2026-12-04 (bmad-build-auto, `3.10 full`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home). Kod w commicie `cb424fd65a6b761955e82829b3a44635f4814e48` (baza `5da3c92`).

- Pliki: `tools/check-native-tracer.ps1` (`$Steps` 7 kroków, `Write-RunSteps`, `Stop-CouldNotRun -StepReason`, 7 wyjść preflightu, 7 nowych przypadków: 5 `steps:` + dziecko z `steps:`), `tools/check-foreground-report.ps1` (3 kroki, `-NoSilentShellRaise`, 10 nowych przypadków), `tools/check-shell-long-title.ps1` (`$Steps = @('all')`, linia po `finally`, 2 nowe przypadki), `tools/coverage-map.json` (+11 pozycji: 10 `live-only`, 1 `gap`), `deferred-work.md` (`DW-NEW-3.10-1`).
- Znaczniki `$stepMarks['<krok>'] = $problems.Count` stoją na początku bloku kroku, `$stepsDone.Add('<krok>')` na jego końcu, jak w Boundaries. Funkcja `Write-RunSteps` liczy wynik w słowniku, a potem woła `Write-StepResult -Id '<krok>'` z literałem dla każdego kroku (strażnik AST; wzór `Write-SuiteSteps` z 3.9). Każdy check ma własną kopię funkcji: zestawy parametrów i reguły się różnią (`-NoSilentShellRaise` tylko w `foreground-report`), a reguła `single-source-rule` modułu dotyczy funkcji modułu, nie lokalnych.
- **Odchylenie od planu (luka planu, wykryta przy pierwszym biegu dziecka w pwsh):** `Add-Type` w `check-foreground-report.ps1` nie kompiluje się w PowerShell 7 (`ManualResetEvent`, `Thread`, `Component`, `Point` bez odwołań do zestawów), a dziecko dochodzi do preflightu dopiero po nim. Plan zakładał, że dziecko `foreground-report` kompiluje się w obu edycjach, ale etap planu nie uruchamiał dziecka. Poprawka: w edycji `Core` lista `-ReferencedAssemblies` dostaje `System.Threading`, `System.Threading.Thread`, `System.Runtime.InteropServices`, `System.Collections`, `System.ComponentModel.Primitives`, `System.Drawing.Primitives`; Windows PowerShell 5.1 ma listę jak dotąd. Kod C# i to, co krok robi, bez zmian. Bez tej poprawki AC 1 w pwsh nie przejdzie.
- Przy zapisie `check-foreground-report.ps1` narzędzie edycji zamieniło CRLF na LF; przywrócono CRLF przed commitem (bajty: CRLF, bez BOM, 0 bajtów spoza ASCII we wszystkich czterech plikach).
- Dziecko `native-tracer` i `foreground-report` dostaje `LOCALAPPDATA` w folderze tymczasowym (wzór `restart`); `shell-long-title` nie czyta `LOCALAPPDATA` w ścieżce dziecka.
- Żadnego żywego checku, aplikacji, Edge ani niczego na Netflix nie uruchomiono (live checks off).

## Plan Change Log

## Review Triage Log

### 2026-12-04 — Review pass
- verdicts: 27 findings — high 0, medium 0, low 21, false 6, maybe-false 0
- findings:
  - Blind Hunter
    - `[low]` `[reject]` Write-RunSteps duplicated in two checks, child block in three — the shared home would be the module, which the plan forbids touching (Never); the plan chose local functions (wzór `Write-SuiteSteps`); not worth a change.
    - `[false]` `[reject]` Hardcoded Write-StepResult calls — the explicit literal `-Id` per step is required by the AST guard (3.22) and by AC 2; the AST command in `## Verification` shows `missing=[]` and the negative case `missing=[R3]`.
    - `[low]` `[reject]` Throws before the `try` print no STEP lines — Design Notes accept it (same shape as 3.8 and 3.9) and Never forbids moving those instructions into `try`.
    - `[false]` `[reject]` Late aggregate problems land on step 3 — the plan defines the window rule (a problem after the last mark goes to the last step that began, also for the cleanup); the hook-reports-nothing problem is inside step 3 itself.
    - `[low]` `[reject]` `-NoSilentShellRaise` repeats the condition of `undecided` — the intent contract fixes the argument as `-NoSilentShellRaise:($silentShellSteps -eq 0)`.
    - `[false]` `[reject]` R1 `live-only` contradicts its reason — the plan's gap measure (a gap needs a test that a non-desktop test can write at the product level; R1 needs a real process end) is in Design Notes.
    - `[low]` `[reject]` Child self-test has no timeout — the child ends in the preflight in about 1–4 s, the same shape as `check-browserhost-restart`; a guard adds code for a reorder that no one planned.
    - `[low]` `[reject]` Brittle message strings in the child cases — the strings are the contract lines of the matrix (`VERDICT could not run: MediaStation.exe not found...`, `VERDICT FAIL (1 problems)`).
    - `[low]` `[reject]` Self-test coverage gaps — the matrix lists the cases; the lock route through `Stop-CouldNotRun` is DW-431 (see the deferred item); the other combinations are covered by the rule tests of neighbours.
    - `[false]` `[reject]` Unrelated `Add-Type` change, not tried on 5.1 — the added references are only for `PSEdition -eq 'Core'`; the 5.1 self-test (24 `CASE PASS`) runs the unchanged compile path; the change is required for AC 1 in pwsh and is recorded in Implementation Notes.
    - `[low]` `[reject]` Garbled header text and long sentences — cosmetic; the old sentence is not this change's; a rewording would change code files after the gate run.
    - `[low]` `[reject]` DW-NEW-3.10-1 claims without line references — the text is the planned entry; the claims come from the plan stage's reading of the four checks.
    - `[low]` `[reject]` N2b and N2c are not in the map reasons — AD-22 says a sub-step belongs to the declared step; the reason of N2 names the behaviour.
  - Edge Case Hunter
    - `[low]` `[reject]` `-NoSilentShellRaise` set when the verdict is FAIL or could-not-run — plan rule: the PASS of step 2 turns to COULD-NOT-RUN whenever no shell raise was silent, because the run has no evidence of the first silent raise.
    - `[low]` `[reject]` Same claim, second form (step 2 shows not-run next to a problem in step 3) — same plan rule; a FAIL of step 2 stays FAIL.
    - `[low]` `[defer]` Unguarded statements in `finally` of `check-native-tracer` can throw and leave out the STEP lines — pre-existing code of the finally block; put in `deferred`.
    - `[low]` `[defer]` Unguarded `Get-CimInstance` in `finally` of `check-shell-long-title` — same; put in `deferred` (same entry).
    - `[low]` `[reject]` Throw between the preflight and the `try` in `check-native-tracer` ends the run with no STEP lines — Never forbids moving these instructions into `try`.
    - `[low]` `[reject]` Same for `check-foreground-report` (New-Item, Get-CimInstance before `try`) — same reason.
  - Verification Gap Reviewer
    - `[low]` `[defer]` The lock route (`Wait-ForegroundLock` to `Stop-CouldNotRun -StepReason 'lock'`) has no end-to-end test — a child run needs a held lock and at least 1 minute (ValidateRange 1..1440); DW-431 (no `-Io` seam) stays open for it; put in `deferred`.
    - `[low]` `[reject]` Step wiring in the live runs (marks, `Done`, the call) has no test — live-only, `not-applicable: live checks off`; the check of each call site is 3.22's (`tools/test-coverage-map.ps1` line 31).
    - `[low]` `[reject]` `STEP 2 COULD-NOT-RUN` next to `VERDICT FAIL` — the documented plan rule (see the Edge Case Hunter row).
  - Intent Alignment Auditor
    - `[low]` `[reject]` Live-run output (marks, ordering, the call) exercised only by inspection — the intent itself marks the live run `not-applicable: live checks off`; `check-shell-long-title` shows the tail end to end in its child.
    - `[false]` `[reject]` No test shows that the gate inventory and the map test accept the new ids — the gate run (`GATE PASS`, `MAP covered=2 live-only=65 gap=8`), the inventory grouping and the three map copies in `## Verification` show it.
    - `[low]` `[reject]` `$Steps` of `check-native-tracer` stands after `Set-ChecksPSModulePath`, not directly after `Import-Module` — one line apart, still one top-level declaration (AST: `declarations=1`); moving it changes nothing.
    - `[low]` `[reject]` `Add-Type` references for Core not in Boundaries — a gap of the plan, recorded in Implementation Notes and in the handoff; the C# code is unchanged.
    - `[false]` `[reject]` Child cases set `LOCALAPPDATA` to a temp folder, passing cases lose the old detail text — the child pattern of `check-browserhost-restart`, restored in `finally`; the detail of a passing case is not a CASE field (`-Detail` is FAIL only).

## Design Notes

**Decyzje (2026-12-04 (auto), Plan 3.10, ran on ALDER):**
- `native-tracer`: kroki to `N1`–`N4` i `R1`–`R3`, jak w opisie ticketu. `N2b` i `N2c` to podkroki `N2` (AD-22: „Podkrok należy do kroku z deklaracji”, jak `9a`–`9e` w 3.9). Kopia aplikacji, build stand-in i pierwszy `Start-Run` przed `N1` należą do `N1` (wzór 3.7–3.9). Preflight przed `try` nie jest krokiem.
- `foreground-report`: kroki to numerowane kroki nagłówka `1`, `2`, `3`. Werdykt `undecided` (exit 2: żadne podniesienie shella nie było ciche) daje `STEP 2 COULD-NOT-RUN`: krok `2` istnieje, żeby pokazać pierwsze ciche podniesienie shella (DW-61), a bez niego w biegu nie ma dowodu. Bez tego czytelnik L7 widziałby same `PASS` przy kodzie 2. Reguła działa tylko na `PASS` kroku `2`; `FAIL` zostaje.
- `shell-long-title`: check nie ma osobnych kroków w wyniku, więc ma krok `all` (AD-22). Linia `STEP all` nie ma ścieżki `COULD-NOT-RUN`, bo kod 2 tego checku nie istnieje.
- Linie na końcu biegu z faktów, a nie w środku `try` (inaczej niż 3.7 i 3.8): (1) problemy z `finally` (sprzątanie, izolacja danych użytkownika, procesy pod `<tmp>`) dają `FAIL` ostatniego rozpoczętego kroku, więc kod 1 zawsze ma linię `FAIL`; (2) `undecided` w `foreground-report` zależy od całego biegu (ciche podniesienie może przyjść też w kroku `3`), więc linii kroku `2` nie można wypisać na jego końcu; (3) czysta reguła daje tani bieg na fałszywych faktach dla ścieżek `PASS`, `FAIL`, `run aborted`, `could not run` w kroku, sprzątania i `lock` (część zakresu DW-431 dla tych dwóch checków, bez szwu `-Io`; DW-431 zostaje otwarty, bo dotyczy innych checków). Żywe wywołanie `Write-RunSteps` (argumenty z prawdziwego biegu) biegnie tylko w żywym biegu, jak `Write-SuiteSteps` w 3.9.
- `DW-NEW-3.10-1`: `check-browserhost-action`, `-errors`, `-reload` i `-restart` (3.7–3.8) wypisują linie kroków w `try`, a ich `finally` dodaje problemy (`cleanup: ...`, np. hash `page\runtime.js` w `restart`). Problem sprzątania daje tam kod 1 przy samych `STEP ... PASS`, a L7 czyta tylko linie `STEP`. `adopt` (3.9) ma na to krok `10`; `tracer`, `cdp-reset`, `reconnect` i `e2e` nie dodają problemów w `finally`. Ten ticket nie zmienia tych checków (Never).
- Instrukcje przed `try` (`native-tracer` 348–364: odczyt próbek, `New-Item`, `Get-CimInstance`, `Get-FolderHash`; `foreground-report` 478–481) mogą rzucić i zakończyć bieg bez linii `STEP`, z głośnym exit 1. Ten sam kształt przyjęto w 3.8 i 3.9; przeniesienie do `try` zmieniłoby to, co check robi (Never).
- Dziecko `foreground-report` kompiluje `Add-Type` z WinForms przed preflightem (ok. 2–4 s na edycję), ale nie pokazuje okna: `SetProcessDPIAware` zmienia tylko proces dziecka, a świadek i okna powstają dopiero w `try`. Dziecko `native-tracer` kończy się na 335, a `shell-long-title` na 200, przed portem i Edge.
- Status pozycji (przegląd testów przez subagenta Explore, tylko odczyt; reguła z 3.8 i 3.9): `covered` tylko wtedy, gdy test bez pulpitu sprawdza całą obserwację kroku: tu żaden. `gap`, gdy dla odrębnego przypadku zachowania produktu brakuje testu bez pulpitu na każdym poziomie, a taki test może go sprawdzić (miara z dzisiejszych 7 pozycji `gap`); brak pojedynczej asercji w teście, który sprawdza ten przypadek po częściach, nie daje `gap`. Wynik: kroki `native-tracer` i `foreground-report` są `live-only` (części zachowania mają testy na fałszywym porcie, zegarze i oknie, nazwane w `reason`; reszta to prawdziwe okna, foreground, hook i proces). `R1` też `live-only`: test nie istnieje, ale host nie ma kodu, który zatrzymuje sesję przy końcu MediaStation (`NativeAppHost` i `ProcessAppHost` bez `Dispose`), więc zachowanie widać tylko przy prawdziwym końcu procesu. `check-shell-long-title#all` to `gap` z właścicielem `epic-kontrakt-strony-headless`: układ zbudowanego shella w przeglądarce może zmierzyć test L3 w headless Edge (AD-19), a `Tile.test.tsx` czyta tylko reguły; ticket tej epiki („Luki mapy pokrycia z właścicielem tej epiki”) już tę pozycję wymienia. Brak `needsPerson`.
- Czas bramki: trzy biegi dzieci na edycję (`native-tracer` ok. 1 s, `foreground-report` ok. 2–4 s, `shell-long-title` ok. 1 s); przypadki `steps:` w procesie (milisekundy).

**Pozycje mapy** (`run`: `tools/<check>.ps1` bez parametrów; `reason` dokładnie ten tekst, ASCII):

| id | status | `reason` (i `owner`) |
|---|---|---|
| `check-native-tracer#N1` | live-only | no Notepad process and no attached window before OK in a real session of the published app; NativeAppHostTests check that the probe is silent without a live process or a window |
| `check-native-tracer#N2` | live-only | a real Notepad started through NativeAppHost, its real window class and title, the foreground, and the real Back through the hook that minimizes it and brings it back; NativeAppHostTests check the start and the attached window, OrchestratorLaunchTests the launch, OrchestratorBackPolicyTests and OrchestratorLoopTests the home policy on fakes |
| `check-native-tracer#N3` | live-only | the real shell window in the foreground after Home over a real Notepad window; OrchestratorHomeTests and WindowCommandExecutorTests check the home sequence on fakes |
| `check-native-tracer#N4` | live-only | a real long-press through the hook, the real AppMenu and a real WM_CLOSE that ends Notepad; NativeAppHostTests check the graceful stop and one processExited, OrchestratorStopTests the stopping and notRunning states, and the web tests the AppMenu |
| `check-native-tracer#R1` | live-only | a real end of the MediaStation process while the stand-in it started lives on; no test exists, and the host has no code that stops a session when MediaStation ends (NativeAppHost has no dispose, AD-17) |
| `check-native-tracer#R2` | live-only | a real stand-in window that the check hides from the startup probe of a new MediaStation and shows again before OK; NativeAppHostTests check the silent probe and the adoption by the start without a second process on fakes |
| `check-native-tracer#R3` | live-only | a quick OK right after a real restart over a live stand-in, then a real Zamknij of the adopted window; NativeAppLoopTests and NativeAppHostTests check the adoption races and the stop of an adopted session on fakes |
| `check-foreground-report#1` | live-only | the real foreground window behind which the app starts, with the startup report against GetForegroundWindow; ForegroundReporterTests check the startup report and the probe on fakes, and the Desktop class WindowManagerProbeHarnessTests checks the order of the first messages |
| `check-foreground-report#2` | live-only | real SetForegroundWindow raises and a real silent first raise of the shell; ForegroundReporterTests check that the probe reports a silent change once, and ForegroundOwnerTests the owners shell and foreign |
| `check-foreground-report#3` | live-only | real Alt+Tab through the system switcher and the events of the real WinEventForegroundHook; ForegroundReporterTests check that a late switcher event reports the foreground and not the switcher |
| `check-shell-long-title#all` | gap (owner `epic-kontrakt-strony-headless`) | no test measures the layout of the built Shell in a browser (one line, the ellipsis, the tile height, the lead and tail inside the line); Tile.test.tsx reads only the rules in tokens.css, and an L3 test in headless Edge on the built Shell can measure it |

Razem 10 `live-only` i 1 `gap`. Mapa po zmianie: 75 pozycji, `MAP covered=2 live-only=65 gap=8`.

**Wpis `DW-NEW-3.10-1`** (dev dopisuje po DW-432; tekst po polsku):
- nagłówek: `### DW-NEW-3.10-1: Problem z bloku finally w check-browserhost-action, -errors, -reload i -restart daje kod 1 przy samych liniach STEP PASS.`;
- `origin`: 3.10 (kroki i mapa: check-native-tracer, -shell-long-title i -foreground-report), 2026-12-04 (auto), Plan 3.10; ran on ALDER (B760 Pro RS/D4, Windows 11 Home);
- `location`: `tools/check-browserhost-action.ps1`, `tools/check-browserhost-errors.ps1`, `tools/check-browserhost-reload.ps1`, `tools/check-browserhost-restart.ps1` (`Write-StepResult` w `try`, `$problems.Add` w `finally`);
- `source_spec`: ten plan (`## Design Notes`); `severity`: low;
- `reason`: punkt `DW-NEW-3.10-1` z decyzji wyżej, plus zakres poprawki: problemy z `finally` dają `FAIL` ostatniego rozpoczętego kroku (wzór `Write-RunSteps` z 3.10) albo krok sprzątania z nagłówka (wzór kroku `10` z 3.9);
- `owner`: epic-mapa-pokrycia (Epic Lead decyduje: osobny ticket albo 3.22); `status`: open.

**Liczby kroków i przypadków** (przed: biegi planu na `5da3c92`, logi `3.10-plan-test-1..6.log`; „po” wypełnia dev z faktycznych biegów):

| Check | Kroki przed | Kroki po (plan) | Przypadki przed (5.1 i 7) | Przypadki po (plan) |
|---|---|---|---|---|
| `check-native-tracer` | 0 (bez `$Steps`; nagłówek nazywa N1–N4 z N2b, N2c i R1–R3) | 7 | 35 (`PASS <przypadek>`), 0 `CASE` | 42 (`CASE PASS`) |
| `check-foreground-report` | 0 (bez `$Steps`; nagłówek numeruje 1–3) | 3 | 14 (`ok   <przypadek>: ...`), 0 `CASE` | 24 (`CASE PASS`) |
| `check-shell-long-title` | 0 (bez `$Steps`; jeden pomiar) | 1 (`all`) | 16 (`ok   <przypadek>`), 0 `CASE` | 18 (`CASE PASS`) |

Po (dev, faktyczne biegi, ran on ALDER): `check-native-tracer` 7 kroków i 42 `CASE PASS` (5.1 i 7); `check-foreground-report` 3 kroki i 24; `check-shell-long-title` 1 krok i 18; wszystkie jak w planie.

## Verification

**Commands:** (każde z kodem wyjścia i commitem w planie; logi w `%TEMP%\mediastation-briefs\`, pełne wyjście każdego biegu testów do `3.10-dev-test-<k>.log`, każdy czerwony test w planie)
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/<check>.ps1 -SelfTest` i `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/<check>.ps1 -SelfTest` dla `check-native-tracer`, `check-foreground-report`, `check-shell-long-title` -- expected: AC 1 (liczyć linie `CASE PASS`, `CASE FAIL`, `PASS `, `FAIL `, `ok `, `STEP `).
- Polecenie AST (`%TEMP%\mediastation-briefs\3.10-ast-steps.ps1`, zapisane przez etap planu; treść jak `3.9-ast-steps.ps1`, z „Ticket 3.10” w komentarzu): `pwsh -NoProfile -File $env:TEMP\mediastation-briefs\3.10-ast-steps.ps1 -Files tools/check-native-tracer.ps1,tools/check-foreground-report.ps1,tools/check-shell-long-title.ps1`, to samo w `powershell`, i przypadek ujemny `... -Files tools/check-native-tracer.ps1 -Replace "Write-StepResult -Id 'R3'" -With "Write-StepResult -Id 'x3'"` -- expected: AC 2.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: AC 3.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -SelfTest` i to samo w `pwsh` -- expected: AC 4.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.10-dev *> $env:TEMP\mediastation-briefs\3.10-dev-gate.log` -- raz, po ostatnim commicie kodu; świeży `-Ref` (folder `<ref>-gate` nie istnieje przed biegiem, DW-421; inaczej `3.10-dev-2`); `FAIL gate-mutex` to could-not-run: powtórzyć raz z nowym `-Ref`. Krok `dotnet-test` bramki to jedyny bieg `dotnet test --filter "Category!=Desktop"` tego stanu kodu (linia `DOTNET`); osobnego biegu nie ma -- expected: AC 5 i AC 7.
- Po bramce, w pwsh: `$inv = "$env:TEMP\mediastation-briefs\3.10-dev-gate\inventory"; $t = Join-Path $env:TEMP ('3.10-map-' + [guid]::NewGuid().ToString('N')); New-Item -ItemType Directory $t | Out-Null; $src = Get-Content tools/coverage-map.json -Raw; $a = $src | ConvertFrom-Json; $a.items = @($a.items | Where-Object { $_.id -cne 'check-native-tracer#R3' }); [IO.File]::WriteAllText("$t\a.json", ($a | ConvertTo-Json -Depth 10)); $b = $src | ConvertFrom-Json; $b.items = @($b.items) + @([pscustomobject]@{ id = 'check-foreground-report#4'; status = 'live-only'; reason = 'x'; run = 'tools/check-foreground-report.ps1' }); [IO.File]::WriteAllText("$t\b.json", ($b | ConvertTo-Json -Depth 10)); $d = $src | ConvertFrom-Json; ($d.items | Where-Object { $_.id -ceq 'check-shell-long-title#all' }).PSObject.Properties.Remove('owner'); [IO.File]::WriteAllText("$t\d.json", ($d | ConvertTo-Json -Depth 10)); Copy-Item tools/coverage-map.json "$t\c.json"; foreach ($f in 'a','b','d','c') { pwsh -NoProfile -File tools/test-coverage-map.ps1 -MapPath "$t\$f.json" -InventoryDir $inv; "exit $f=$LASTEXITCODE" }; Remove-Item $t -Recurse -Force` -- expected: AC 6 (`a`, `b`, `d` exit 1 z jedną linią `FAIL` o tym id i `MAPTEST FAIL: 1 problems`; `c` exit 0 i `MAPTEST PASS`).
- `Get-Content "$env:TEMP\mediastation-briefs\3.10-dev-gate\inventory\cases.jsonl" | ConvertFrom-Json | Where-Object { $_.check -in 'check-native-tracer','check-foreground-report','check-shell-long-title' } | Group-Object check, edition, result | Select-Object Name, Count` -- expected: 42, 24 i 18 rekordów `PASS` w każdej edycji, 0 innych.

**Live (not-applicable: live checks off):**
- Pełny żywy bieg `check-native-tracer` (7 linii `STEP` przed `Evidence:`; `FAIL` i `COULD-NOT-RUN` po `run aborted`; problem sprzątania jako `FAIL` ostatniego rozpoczętego kroku; `COULD-NOT-RUN lock` przy zajętym locku): `not-applicable`, powód `live checks off`.
- Pełny żywy bieg `check-foreground-report` (3 linie `STEP` przed rekordem `summary` i `Evidence:`; `STEP 2 COULD-NOT-RUN` przy `undecided`; `COULD-NOT-RUN` od kroku z `could not run`): `not-applicable`, powód `live checks off`.
- Pełny bieg `check-shell-long-title` (headless Edge na zbudowanym shellu, `STEP all PASS|FAIL` przed `Evidence:`): `not-applicable`, powód `live checks off` (to żywy check L7, nie test L3/L4 na fixture).

**Record of the runs (plan stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, na `5da3c92cb7792c0ef5e740f74e82dc2b0c84e8db`):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor 5da3c92cb7792c0ef5e740f74e82dc2b0c84e8db HEAD` | 0 | worktree na bazie |
| `powershell -NoProfile -Command "$env:COMPUTERNAME; ..."` | 0 | `ALDER`, `B760 Pro RS/D4` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-native-tracer.ps1 -SelfTest` (`3.10-plan-test-1.log`) | 0 | 35 × `PASS <przypadek>`, 0 `FAIL`, 0 `CASE`, 0 `STEP`, `All self-test cases passed.`; czerwonych brak |
| `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/check-native-tracer.ps1 -SelfTest` (`3.10-plan-test-2.log`) | 0 | jw. |
| `powershell ... tools/check-foreground-report.ps1 -SelfTest` (`3.10-plan-test-3.log`) | 0 | 14 × `ok   <przypadek>`, 0 `FAIL`, 0 `CASE`, `VERDICT PASS: 14 self-test cases`; czerwonych brak |
| `pwsh ... tools/check-foreground-report.ps1 -SelfTest` (`3.10-plan-test-4.log`) | 0 | jw. |
| `powershell ... tools/check-shell-long-title.ps1 -SelfTest` (`3.10-plan-test-5.log`) | 0 | 16 × `ok   <przypadek>`, 0 `FAIL`, 0 `CASE`, `SELFTEST PASS: 16 cases`; czerwonych brak |
| `pwsh ... tools/check-shell-long-title.ps1 -SelfTest` (`3.10-plan-test-6.log`) | 0 | jw. |
| skrypt AST `3.10-ast-steps.ps1` na trzech checkach (pwsh) | 1 | `declarations=0` w każdym (stan przed zmianą), `ASTSTEPS FAIL: 3 file(s)` |
| skrypt AST na `check-browserhost-restart` (`powershell`) | 0 | `missing=[]`, `ASTSTEPS PASS` (sprawdzenie skryptu na checku z 3.8) |
| bajty plików (pwsh) | 0 | trzy checki i mapa: CRLF, bez BOM, 0 bajtów spoza ASCII |

Etap planu nie uruchomił `dotnet test`, bramki ani żadnego checku poza `-SelfTest`; czasów self-testów nie mierzył. Liczby bazowe bramki pochodzą z `3.9-dev-gate.log` (`RUNNER selftest passed=392`, `MAP covered=2 live-only=55 gap=7`, `selftests` 438,7 s, suma kroków 1107,1 s, `GATE PASS`). Przegląd testów pokrywających kroki zrobił subagent Explore (tylko odczyt); wynik jest w Design Notes (statusy i powody pozycji).

**Record of the runs (dev stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home; kod na `cb424fd65a6b761955e82829b3a44635f4814e48`; logi w `%TEMP%\mediastation-briefs\`):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-native-tracer.ps1 -SelfTest` (`3.10-dev-selftest-check-native-tracer-powershell.log`) | 0 | 42 × `CASE PASS`, 0 `CASE FAIL`, 0 linii `PASS `/`FAIL `/`ok `, `All self-test cases passed.` |
| `pwsh ... tools/check-native-tracer.ps1 -SelfTest` (`...-pwsh.log`) | 0 | jw. |
| `powershell ... tools/check-foreground-report.ps1 -SelfTest` (`3.10-dev-selftest-check-foreground-report-powershell.log`) | 0 | 24 × `CASE PASS`, 0 `CASE FAIL`, `VERDICT PASS: 24 self-test cases` |
| `pwsh ... tools/check-foreground-report.ps1 -SelfTest` (`...-pwsh.log`) | 0 | jw. (po poprawce referencji `Add-Type`; przed nią dziecko w pwsh: `CASE FAIL no MediaStation.exe` i `steps: no MediaStation.exe`, exit 1) |
| `powershell ... tools/check-shell-long-title.ps1 -SelfTest` (`3.10-dev-selftest-check-shell-long-title-powershell.log`) | 0 | 18 × `CASE PASS`, `SELFTEST PASS: 18 cases` |
| `pwsh ... tools/check-shell-long-title.ps1 -SelfTest` (`...-pwsh.log`) | 0 | jw. |
| `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.10-ast-steps.ps1 -Files <trzy checki>` | 0 | `declarations=1` każdy; kroki `N1,N2,N3,N4,R1,R2,R3` / `1,2,3` / `all`; `missing=[]`; `ASTSTEPS PASS` |
| to samo w `powershell -NoProfile -ExecutionPolicy Bypass` | 0 | `ASTSTEPS PASS` |
| to samo z `-Files tools/check-native-tracer.ps1 -Replace "Write-StepResult -Id 'R3'" -With "Write-StepResult -Id 'x3'"` (pwsh) | 1 | `missing=[R3]`, `ASTSTEPS FAIL: 1 file(s)` |
| `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` (`3.10-dev-test-1.log`) | 0 | `All module cases passed.`; `stop-functions`, `lock-callers`, `lock-required` i ich `-rule` `CASE PASS` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` (`3.10-dev-test-2.log`) | 0 | jw. |
| `powershell ... tools/test-coverage-map.ps1 -SelfTest` i to samo w `pwsh` | 0 | `SELFTEST PASS: 86 cases` (oba) |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.10-dev *> %TEMP%\mediastation-briefs\3.10-dev-gate.log` (start 12:54:49, koniec 13:15:08, 1218,6 s) | 0 | `GATE PASS`; `DOTNET passed=6084 failed=0 skipped=0 desktopExcluded=110`; `RUNNER dotnet passed=3661`, `vitest passed=2452`, `node passed=44`, `selftest passed=560 failed=0 skipped=0`, `check passed=1212 failed=0 skipped=30`; `CHECKS runs=14 failed=0 desktopExcluded=30`; `MAP covered=2 live-only=65 gap=8`. Wszystkie liczby jak w `3.9-dev-gate.log` poza `selftest` (392 → 560) i `MAP` (55 → 65 `live-only`, 7 → 8 `gap`), zgodnie z AC 5. Krok `dotnet-test` bramki to jedyny bieg `dotnet test --filter "Category!=Desktop"` tego stanu kodu; czerwonych testów brak |
| Grupowanie `inventory\cases.jsonl` (`3.10-dev-gate\inventory`) po `check, edition, result` | 0 | `check-native-tracer` 42 `PASS` w `5.1` i 42 w `7`; `check-foreground-report` 24 i 24; `check-shell-long-title` 18 i 18; 0 innych rekordów tych checków |
| Kopie mapy z `## Verification` (pwsh, `-InventoryDir 3.10-dev-gate\inventory`) | `a`=1, `b`=1, `d`=1, `c`=0 | `a`: `FAIL check-native-tracer#R3: the step has no item in the map`, `MAPTEST FAIL: 1 problems`; `b`: `FAIL check-foreground-report#4: the item has no step in a $Steps declaration`, 1 problem; `d`: `FAIL check-shell-long-title#all: a gap item needs an owner`, 1 problem; `c`: `MAPTEST PASS` |

Czasy bramki (AC 7), `3.10-dev-gate.log` wobec `3.9-dev-gate.log`: `selftests` 484,3 s wobec 438,7 s (+45,6 s); suma kroków 1215,3 s wobec 1107,1 s (+108,2 s). Oba wzrosty są nad granicą z AC 7 (ok. 20 s i ok. 40 s); to nie porażka ticketu, wartości dla Epic Leada. W sumie jest też `dotnet-test` 312,2 s wobec 263,8 s (+48,4 s): ten krok nie zależy od tej zmiany (zmiana nie dotyka `src/` ani testów xUnit), więc to szum maszyny; bez niego wzrost sumy to ok. 60 s. Z `selftests` nie da się wydzielić kosztu trzech checków z jednego biegu: dzieci `foreground-report` (Add-Type WinForms, 2 edycje) i `native-tracer` (2 edycje) plus `shell-long-title` (2 edycje) i dodatkowe przypadki to najpewniej większość z +45,6 s. Pozostałe kroki w granicach szumu (`check-checks-module` 42,3 s wobec 40,0 s).

Żywe punkty (`## Verification`, lista `Live`): `not-applicable`, powód `live checks off`. Ten etap nie uruchomił żadnego żywego checku, aplikacji ani Edge; jedyne `dotnet test` to krok bramki.

## Auto Run Result
Status: ready-for-dev. Etap planu (bmad-build-auto, `3.10 full. Halt after planning.`), 2026-12-04, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `5da3c92cb7792c0ef5e740f74e82dc2b0c84e8db`. Plan przeszedł bramkę READY FOR DEVELOPMENT za pierwszym razem; route `full` (pinned), risk `low` (z wpisu; przegląd nie pokazał więcej: zmiana dotyczy tylko raportu kroków, self-testów i mapy). Warnings: brak. Render skilla: pierwszy `render_skill.py` dał `[WinError 5]` przy publikacji; ten sam bieg przez `tools/render-skill-retry.py` przeszedł (AGENTS.md).

Decyzje (auto), szczegóły w Design Notes: kroki `native-tracer` `N1`–`N4` i `R1`–`R3` (`N2b`, `N2c` w `N2`), `foreground-report` `1`–`3`, `shell-long-title` `all`; linie `STEP` drukuje na końcu biegu lokalna funkcja `Write-RunSteps` z faktów biegu (znaczniki problemów na granicach kroków), więc problem z `finally` daje `FAIL` ostatniego rozpoczętego kroku, a self-test sprawdza każdą regułę wyniku w procesie; `undecided` w `foreground-report` daje `STEP 2 COULD-NOT-RUN`; 11 pozycji mapy: 10 `live-only`, 1 `gap` (`check-shell-long-title#all`, owner `epic-kontrakt-strony-headless`); nowy wpis `DW-NEW-3.10-1` (problem z `finally` w czterech checkach z 3.7–3.8 daje kod 1 przy samych `STEP ... PASS`; owner epic-mapa-pokrycia). Dev uruchamia bramkę raz (jej krok `dotnet-test` to jedyny bieg `dotnet test` tego stanu kodu), bo wspólny `verify` wymaga zielonej bramki i liczb inwentarza. Etap nie uruchomił `dotnet test`, bramki ani żywego checku.

### Dev stage (bmad-build-auto, `3.10 full`), 2026-12-04, ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
Status: built. Kod w commicie `cb424fd65a6b761955e82829b3a44635f4814e48` (baza `5da3c92cb7792c0ef5e740f74e82dc2b0c84e8db`), plan w commicie tego etapu.

**Zmiana:** trzy żywe checki mają `$Steps` i po jednej linii `STEP` na krok (lokalna funkcja `Write-RunSteps` z faktów biegu, po bloku `finally`); self-testy są na `Write-CaseResult` i mają przypadki `steps:` oraz przypadek dziecka; `tools/coverage-map.json` ma 11 nowych pozycji (10 `live-only`, 1 `gap` z właścicielem `epic-kontrakt-strony-headless`); `deferred-work.md` ma `DW-NEW-3.10-1`.

**Pliki:** `tools/check-native-tracer.ps1`, `tools/check-foreground-report.ps1`, `tools/check-shell-long-title.ps1`, `tools/coverage-map.json`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md`, ten plan.

**Przegląd (thorough, 4 soczewki):** 27 findings, 0 patch, 2 wpisy w `deferred` (3 findings, oba `low`: niezabezpieczone instrukcje w `finally`; brak testu trasy `lock` do końca, DW-431), 24 odrzucone z powodem w `## Review Triage Log` (`false` 6, `low` 18). `followup_review_recommended`: `false` (0 patchy).

**Weryfikacja:** `## Verification`, "Record of the runs (dev stage ...)". Self-testy 42/24/18 `CASE PASS` w 5.1 i pwsh, AST `ASTSTEPS PASS` i przypadek ujemny `missing=[R3]`, `check-checks-module -NoDesktop` w obu edycjach, `test-coverage-map -SelfTest` 86 w obu, bramka `GATE PASS` (`selftest passed=560`, `MAP covered=2 live-only=65 gap=8`, inwentarz 42/24/18 w `5.1` i `7`), trzy kopie mapy dają `FAIL` z właściwym id i jedna `MAPTEST PASS`. Żywe punkty: `not-applicable`, powód `live checks off`.

**Ryzyka resztkowe i odchylenia:** (1) `Add-Type` w `check-foreground-report.ps1` dostał dodatkowe odwołania do zestawów tylko w edycji `Core`, bo bez nich dziecko self-testu w pwsh się nie kompilowało (luka planu; kod C# bez zmian; opis w Implementation Notes). (2) Czasy bramki wyższe niż granice z AC 7: `selftests` +45,6 s (granica ok. 20 s), suma +108,2 s (granica ok. 40 s; z tego `dotnet-test` +48,4 s bez związku z tą zmianą): dla Epic Leada. (3) Instrukcje przed `try` i w `finally` mogą rzucić i zakończyć bieg bez linii `STEP` (kształt jak w 3.8 i 3.9; deferred). (4) Linie `STEP` w żywym biegu sprawdzone tylko przez inspekcję i testy czystej funkcji; żywy bieg `not-applicable: live checks off`.
