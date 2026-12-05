---
title: 'Kroki i mapa: check-netflix-pause'
type: feature
ticket: 17
created: '2026-12-05'
status: built
baseline_revision: 'd558018ea47b1ac1b7fb156effe803bbffc513a7'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/tools/coverage-map.schema.md']
warnings: []
deferred:
  - summary: >-
      The collection of the step facts in catch, finally and the end of check-netflix-pause.ps1, the arguments of its final Write-RunSteps call and the flag of each NOT-APPLICABLE result line have no test: the wiring cases read the try body, the order of the ranges and the keys only.
    evidence: |-
      Review pass 1 (blind-hunter, verification-gap, intent-alignment): a deleted stepResults['cleanup'] line, a dropped -Failed argument or a swapped flag (barHomeRan for 7) would pass all 24 new cases. The code is correct today (read in the diff). Same shape as DW-431: no -Io seam, so the real run is not run on fake facts, and live checks are off.
    location: >-
      tools/check-netflix-pause.ps1 (catch, finally, the lines after Add-Jsonl -Record $summaryRecord)
    severity: low
  - summary: >-
      Get-NetflixStepReason reads the start of the Stop-NotApplicable texts, and no case ties the five real call sites to it.
    evidence: |-
      Review pass 1: the reason cases use copies of the strings. Rewording 'the Netflix limit screen is showing: ...' would give an empty reason with no failing case. There are five call sites; the design is the one of check-netflix-screens (3.15).
    location: >-
      tools/check-netflix-pause.ps1 Get-NetflixStepReason
    severity: low
  - summary: >-
      An exception after the finally block (Add-Jsonl, Test-Leak) or before the try prints no STEP line.
    evidence: |-
      Review pass 1: Write-RunSteps runs after Add-Jsonl. This is the known shape of DW-431 (an exception before the try, in the inner finally and after the finally), kept open by the brief.
    location: >-
      tools/check-netflix-pause.ps1 end of the run
    severity: low
---

<intent-contract>

## Intent

**Problem:** `tools/check-netflix-pause.ps1` nie deklaruje `$Steps` i nie drukuje linii `STEP`. Jego `-SelfTest` drukuje `ok   <przypadek>` i `FAIL <przypadek>: [...]`, a nie linie `CASE`, więc bramka nie ma jego 280 przypadków w inwentarzu, a mapa nie ma pozycji jego kroków (AD-20, AD-22, R1). Check nie ma `$ExcludedSteps`.

**Approach:** Wzór `check-netflix-screens` (3.15). Check dostaje literał `$Steps` z 22 krokami (`setup`, 18 kroków nagłówka od `1` do `9d`, `10`, `cleanup`, `end`) i drukuje jedną linię `STEP` na krok przez lokalną `Write-RunSteps` z faktów biegu (zakresy `Start-StepPart`/`Complete-StepPart` i liczba problemów). Self-test przechodzi na `Write-CaseResult` i dostaje przypadki `reason:`, `steps:` i dwa przypadki AST `wiring:`. Mapa dostaje 22 pozycje `live-only`. Asercja DW-217 w kroku bramki `selftests` zostaje bez zmian.

## Boundaries & Constraints

**Always:**
- Kod, komentarze i wyjście po angielsku, ASD-STE100. Nowy tekst tylko ASCII. Plik checku zostaje UTF-8 bez BOM, CRLF: jego dzisiejsze bajty spoza ASCII (linia 1760, `$limitPattern`, 10 bajtów) zostają bez zmiany. Mapa zostaje ASCII, CRLF, bez BOM. Skrypt działa w Windows PowerShell 5.1 i w pwsh 7.
- **Literał:** `$Steps = @('setup', '1', '2', '3', '4', '5', '5b', '6', '7', '8', '8b', '8c', '8d', '8e', '9', '9b', '9c', '9c2', '9d', '10', 'cleanup', 'end')` w jednej linii, zaraz po `Import-Module` (linia 126). Żadna inna zmienna (najwyższego poziomu ani w funkcjach i blokach) nie ma nazwy `$steps` (PowerShell nie rozróżnia wielkości liter).
- **Funkcje czyste** (przed `function Invoke-SelfTest`, po `Wait-BrowseDocument`; kopie z `check-netflix-screens.ps1` 474–521 z tą samą logiką):
  - `Get-NetflixStepReason -Text`: `StartsWith` ordinal: `the Netflix limit screen is showing` → `limit`; `limit was seen` → `limit`; `no Netflix session` → `no-session`; inny tekst → `''`.
  - `Write-RunSteps -Results -Failed -Done -Open -StoppedNotApplicable -Reason -Ledger` (puste kolekcje domyślnie): reguła na krok, pierwsza pasująca: w `-Failed` → `FAIL`; w `-Results` → ta wartość, bez powodu; `-ceq -Open` → `NOT-APPLICABLE` z `-Reason` przy `-StoppedNotApplicable`, inaczej `FAIL`; w `-Done` → `PASS`; przy `-StoppedNotApplicable` → `NOT-APPLICABLE` z `-Reason`; reszta → `COULD-NOT-RUN` z `-Reason`. Potem 22 jawne wywołania `Write-StepResult -Id '<krok>' -Result ... -Reason ... -Ledger $Ledger` ze stałym id, w kolejności `$Steps`. Innego wyjścia nie ma.
- **Stan biegu** (najwyższy poziom, zaraz po `$secrets`, linia 1532, z komentarzem jak screens 114–115): `$stepLedger` (HashSet ordinal), `$stepResults` (`Dictionary[string,string]` ordinal), `$stepsFailed`, `$stepsDone` (HashSet ordinal), `$script:stepOpen = ''`, `$script:partAt = 0`. `Start-StepPart` i `Complete-StepPart` (kopie screens 164–175) zaraz po `Add-Problems` (1577).
- **`Stop-CouldNotRun`** (1566) dostaje `[string]$StepReason = ''`; ciało: `Write-RunSteps -Reason $StepReason -Ledger $stepLedger`, potem dzisiejsze `Write-Host "VERDICT not applicable: $Reason"` i `exit 2` jako ostatnia instrukcja. Wywołania (16, wszystkie na najwyższym poziomie): `if ($lockReason)` (2154) → `-StepReason 'lock'`; „no profile to copy” (2155) → `'no-profile'`; „is in use” (2156), „MediaStation is already running” (2158), „port $CdpPort is already listening” (2159), „port $ShellCdpPort is already listening” (2160) → `'busy'`; pozostałe 10 (1892, 1894, 2146, 2148–2151, 2157, 2161, 2167) bez `-StepReason`.
- **Okablowanie `try`** (numery na `d558018`; przed każdym komentarzem kroku stoi `Complete-StepPart -Id '<poprzedni>'`, opcjonalna linia wyniku, `Start-StepPart -Id '<krok>'`):
  - `Start-StepPart -Id 'setup'` jako pierwsza instrukcja `try` (przed `Note "install copy ..."`, 2195);
  - granice przed komentarzami: `# 1.` (2208), `# 2.` (2244), `# 3.` (2289), `# 4.` (2322), `# 5.` (2339), `# 5b.` (2387), `# 6.` (2453), `# 7.` (2488), `# 8.` (2533), `# 8b.` (2568), `# 8c.` (2609), `# 8d.` (2626), `# 8e.` (2644); krok `9` zaczyna się przed komentarzem `# The way back runs on a tile in the background ...` (2668), bo ostatni Home należy do drogi powrotu; dalej `# 9b.` (2685), `# 9c.` (2732), `# 9c2.` (2779, przed pierwszą z dwóch linii komentarza), `# 9d.` (2924);
  - `Complete-StepPart -Id '9d'` jako ostatnia instrukcja `try` (po `$summary = ...`, 2962);
  - linie wyniku (kroki, które biegły tylko częściowo; kod wyjścia jak dziś): po `Complete-StepPart -Id '5b'` `if (-not $script:barHomeRan) { $stepResults['5b'] = 'NOT-APPLICABLE' }`; to samo dla `7` (`$script:reloadRan`), `8` (`$script:loadingRan`), `8b` (`$script:returnRan`), `9c2` (`$script:browseTitleRan`).
- **`catch`** (2964): pierwsza instrukcja `if ($script:stepOpen.Length -gt 0 -and $problems.Count -gt $script:partAt) { [void]$stepsFailed.Add($script:stepOpen) }`; reszta bez zmian; `$script:stepOpen` zostaje.
- **`finally`** (2968–3020):
  - droga powrotu (krok `9`): `$wayBackAt = $problems.Count` przed `if ($null -ne $startPosition)` (2971), po bloku `if ($problems.Count -gt $wayBackAt) { [void]$stepsFailed.Add('9') }`;
  - log (krok `10`): `$logAt = $problems.Count` przed `if ($null -ne $app)` (2980), po bloku `if ($problems.Count -gt $logAt) { [void]$stepsFailed.Add('10') } elseif ($null -ne $app -and $script:notApplicable.Length -eq 0) { [void]$stepsDone.Add('10') }`;
  - `cleanup`: `$cleanupAt = $problems.Count` przed `try` zamknięcia (2995), ostatnia instrukcja `finally` (po bloku `if (Test-Path -LiteralPath $installRoot)`) to `$stepResults['cleanup'] = if ($problems.Count -gt $cleanupAt) { 'FAIL' } else { 'PASS' }`.
- **Koniec:** w bloku `if (Test-Leak ...)` (3034) nowa pierwsza instrukcja `[void]$stepsFailed.Add('end')`; po bloku `[void]$stepsDone.Add('end')`; jedno wywołanie `Write-RunSteps -Results $stepResults -Failed $stepsFailed -Done $stepsDone -Open $script:stepOpen -StoppedNotApplicable ($script:notApplicable.Length -gt 0) -Reason (Get-NetflixStepReason -Text $script:notApplicable) -Ledger $stepLedger` po `Add-Jsonl -Record $summaryRecord` (3039), przed `Write-Host ''` (3041).
- **Self-test:** pętla przypadków (1465–1471) drukuje `Write-CaseResult -Name $case.name -Result 'PASS' -Ledger $caseLedger` w miejscu `ok   <nazwa>` i `Write-CaseResult -Name $case.name -Result 'FAIL' -Detail ("[{0}]" -f ($problems -join '; ')) -Ledger $caseLedger` w miejscu `FAIL <nazwa>: [...]`; jeden `$caseLedger` (HashSet ordinal) na bieg. Nazwy i ciała 280 dzisiejszych przypadków, linia `info: title id not applicable: node is not available` z `return` w przypadku `title id (12.13, review): ...` (1325–1327), `SELFTEST PASS: <n> cases`, `SELFTEST FAIL: <f> of <n>` i kody wyjścia zostają. Nowe przypadki (I/O Matrix) na końcu tablicy `$cases`, z pomocnikami jak screens 559–588 (`$runStepLines` z `6>&1` i świeżym ledgerem, `$stepsMismatch` z `Get-StepLineProblems -Steps $Steps`, `$tails`, `$reasonMismatch`). Przypadki `wiring:` parsują plik skryptu raz (`[System.Management.Automation.Language.Parser]::ParseFile($PSCommandPath, ...)`).
- **Nagłówek:** `.DESCRIPTION` dostaje akapit „Steps (AD-22)” przed `Evidence goes to`: 22 kroki (`setup` to kopia instalacji, profilu i kafelka przed krokiem 1; `cleanup` to zamknięcie i sprzątanie w `finally`; `end` to skan `measurements.jsonl` po identyfikatorach), reguła wyniku `Write-RunSteps`, powody (`limit`, `no-session`, `lock`, `no-profile`, `busy`), kroki częściowe (`5b`, `7`, `8`, `8b`, `9c2`: `NOT-APPLICABLE` bez powodu, kod wyjścia bez zmiany), droga powrotu z `finally` liczy się do kroku `9`, log do `10`; linie `STEP` przed `Evidence:` i przed `VERDICT not applicable`; „tools/coverage-map.json has an item for each step”. `.PARAMETER SelfTest` dostaje zdanie: one `CASE PASS <case>` or `CASE FAIL <case>` line for each case (`Write-CaseResult`), with the `steps:`, `reason:` and `wiring:` cases.
- **`tools/coverage-map.json`:** 22 pozycje z tabeli Design Notes na końcu `items`, `status` `live-only`, `run` = `tools/check-netflix-pause.ps1`, bez `owner`, `excluded`, `needsPerson`, `tests`.

**Never:**
- Bez zmiany tego, co kroki robią i sprawdzają: te same działania, problemy i ich teksty, notatki, rekordy `measurements.jsonl` (także `summary`), linie `VERDICT`, słowa PASS, kody wyjścia 0, 1, 2 i reguła „1 wygrywa z 2”. Bez zmiany ciał funkcji ocen (`Get-*Problems`, `Get-CloseMove`, `Restore-Position`, `Invoke-OtherTitleWayBack`, `Test-Leak` i reszta) i 280 dzisiejszych przypadków.
- Bez przenoszenia instrukcji między `try`, `catch` i `finally`, bez nowych `try` i bez zmiany kolejności kroków.
- Bez zmiany linii `info: title id not applicable: node is not available` i jej warunku, `tools/run-gates.ps1` (`$dw217Line`, `$dw217Check`), `tools/run-all-check-selftests.ps1`, `tools/MediaStation.Checks.psm1`, `tools/coverage-map.schema.md`, `tools/test-coverage-map.ps1`, `tools/check-checks-module.ps1`, `tools/check-self-test-stubs.psd1`, innych checków, `tests/`, `AGENTS.md`, architektury i `deferred-work.md`. Bez nowego kroku bramki i bez nowego testu xUnit.
- Bez `covered`, `gap`, `excluded`, `needsPerson` w nowych pozycjach (Design Notes). Bez `$ExcludedSteps` (check go nie ma).
- Bez szwu `-Io` (DW-431), bez zamykania DW-429, DW-430, DW-431, DW-432, DW-433, bez lintu zagnieżdżonych `$steps` (3.22).
- Bez pól `tracker_id`/`remote` i narzędzi trackera.
- Bez żywego checku (bieg bez `-SelfTest`), aplikacji, Edge z oknem i niczego na Netflix: live checks off.

## I/O & Edge-Case Matrix

`reason:` (`Get-NetflixStepReason`; inny kod: `CASE FAIL` z kodem):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `reason: the limit screen` | `the Netflix limit screen is showing: too many screens in use` | `limit` | `CASE FAIL` z kodem |
| `reason: limit seen in a wait` | `limit was seen: too many screens in use` | `limit` | jw. |
| `reason: no Netflix session` | `no Netflix session in profiles\netflix: the copy shows the login page` | `no-session` | jw. |
| `reason: no title with room has no code` | `no title with 300 s left and a known position among 6 progress cards` | `''` | jw. |
| `reason: a skip button has no code` | `a skip or next-episode button is showing, so OK would click it instead of resuming` | `''` | jw. |

`steps:` (`Write-RunSteps`; `F` = `-Failed`, `R` = `-Results`, `D` = `-Done`, `O` = `-Open`, `NA` = `-StoppedNotApplicable`; „bieg” = 19 kroków `setup`, `1`–`9d` w kolejności `$Steps`; „pełny” = `D` bieg + `10` + `end`, `R` `cleanup` `PASS`; wynik niewymieniony = `PASS`; inna lista albo problem z `Get-StepLineProblems` = `CASE FAIL` z listą i oczekiwaną):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `steps: a full run` | pełny | 22 × `PASS` | `CASE FAIL` |
| `steps: the parts that did not run` | pełny, `R` `5b`, `7`, `8`, `8b`, `9c2` `NOT-APPLICABLE` | te 5 `NOT-APPLICABLE` bez powodu | jw. |
| `steps: a problem in step 8c` | pełny, `F` `8c` | `8c FAIL` | jw. |
| `steps: a problem wins over a part that did not run` | pełny, `R` `7` `NOT-APPLICABLE`, `F` `7` | `7 FAIL` | jw. |
| `steps: run aborted in step 6` | `D` `setup`–`5b`, `10`, `end`; `O` `6`; `R` `cleanup` `PASS` | `6 FAIL`, `7`–`9d COULD-NOT-RUN` | jw. |
| `steps: run aborted in setup` | `D` `end`; `O` `setup`; `R` `cleanup` `PASS` | `setup FAIL`, `1`–`10 COULD-NOT-RUN` | jw. |
| `steps: the limit screen in step 3` | `D` `setup`, `1`, `2`, `end`; `O` `3`; `NA`, `limit`; `R` `cleanup` `PASS` | `3`–`10 NOT-APPLICABLE limit` | jw. |
| `steps: no session in step 1` | `D` `setup`, `end`; `O` `1`; `NA`, `no-session`; `R` `cleanup` `PASS` | `1`–`10 NOT-APPLICABLE no-session` | jw. |
| `steps: another not applicable stop` | `D` `setup`, `1`, `end`; `O` `2`; `NA`, `''`; `R` `cleanup` `PASS` | `2`–`10 NOT-APPLICABLE` bez powodu | jw. |
| `steps: a way back in finally that missed` | `D` `setup`–`4`, `end`; `O` `5`; `NA`, `''`; `F` `9`; `R` `cleanup` `PASS` | `5`–`8e`, `9b`–`10 NOT-APPLICABLE`, `9 FAIL` | jw. |
| `steps: a log problem` | pełny, `F` `10` | `10 FAIL` | jw. |
| `steps: a cleanup problem` | pełny z `R` `cleanup` `FAIL` | `cleanup FAIL` | jw. |
| `steps: a title in measurements.jsonl` | pełny, `F` `end` | `end FAIL` | jw. |
| `steps: lock` / `steps: busy` / `steps: no profile` / `steps: a missing file` | brak faktów, `-Reason` `lock` / `busy` / `no-profile` / `''` | 22 × `COULD-NOT-RUN lock` / `busy` / `no-profile` / bez powodu | jw. |

`wiring:` (AST pliku skryptu; inny wynik: `CASE FAIL` z tym, co znalazł):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `wiring: the parts of the run follow $Steps` | główny `try` najwyższego poziomu | wywołania `Start-StepPart`/`Complete-StepPart` ze stałym `-Id` w kolejności źródła: `Start setup`, `Complete setup`, `Start 1`, …, `Start 9d`, `Complete 9d` (19 par w kolejności `$Steps`); ostatnia instrukcja ciała `try` to `Complete-StepPart -Id '9d'`; klucze przypisań `$stepResults[...] = 'NOT-APPLICABLE'` w `try` to dokładnie `5b`, `7`, `8`, `8b`, `9c2`; jedno wywołanie `Write-RunSteps` na najwyższym poziomie | `CASE FAIL` |
| `wiring: the step reasons of Stop-CouldNotRun` | wywołania `Stop-CouldNotRun` poza definicjami funkcji | 16 wywołań: 1 `lock` (to z `$lockReason`), 1 `no-profile`, 4 `busy`, 10 bez `-StepReason`; pierwsza instrukcja ciała funkcji to wywołanie `Write-RunSteps`, ostatnia `exit 2` | jw. |

Razem 24 nowe przypadki: 304 linie `CASE PASS` na edycję (dziś 280 linii `ok   `). Żywy bieg (tylko kontrakt, `not-applicable`: live checks off): 22 linie `STEP` przed `Evidence:` i linią `VERDICT`; w każdym wyjściu `Stop-CouldNotRun` 22 linie `STEP` przed `VERDICT not applicable`.

</intent-contract>

## Code Map

Numery linii na `d558018`. Maszyna planu: ALDER (B760 Pro RS/D4, Windows 11 Home).

- `tools/check-netflix-pause.ps1` (3060 linii, UTF-8 bez BOM, CRLF, 10 bajtów spoza ASCII w linii 1760):
  - nagłówek 1–108: kroki 22–89, `-ReloadWatchSeconds` 91, akceptacja 93–95, `Evidence goes to` 97, kody 98, `.PARAMETER SelfTest` 100–101; `Import-Module` 126 (już na górze, przed `if ($SelfTest)`; `Write-CaseResult` dostępny w self-teście).
  - funkcje czyste 128–887 (ostatnia `Wait-BrowseDocument` 849–887); `Invoke-SelfTest` 889–1476: `$hasNode` 997, `$cases` do 1463, przypadek DW-217 1325–1341 (linia `info:` 1327), pętla 1465–1471, podsumowanie 1473–1474; `if ($SelfTest)` 1478.
  - `PSModulePath` 1481 (po self-teście, bez zmiany); `$problems` 1531, `$secrets` 1532; flagi `$script:*Ran` 1548–1558; `Stop-CouldNotRun` 1566 (jedna linia); `Stop-NotApplicable` 1568–1573; `Problem` 1575; `Add-Problems` 1577; `Assert-NoLimit` 1813–1817 (`limit was seen`); `Stop-IfBlocked` 1773–1780 (`limit`, `no Netflix session`).
  - wywołania `Stop-CouldNotRun`: 1892, 1894, preflight 2146–2161, 2167.
  - `try` 2194–2963: kroki jak w Boundaries; `$hungRan` 2193 i 2460; flagi częściowe 2446 (`barHomeRan`), 2524 (`reloadRan`), 2562 (`loadingRan`), 2597 (`returnRan`), 2919 (`browseTitleRan`); `throw` drogi powrotu 2683; `$summary` 2962.
  - `catch` 2964–2967; `finally` 2968–3020: droga powrotu 2970–2977, log 2979–2993, zamknięcie 2995–3015, `$installRoot` 3016–3019; `Test-Leak` 3023–3030; `$summaryRecord` 3032; blok przecieku 3034–3038; `Add-Jsonl` 3039; `Write-Host ''` 3041; werdykty 3043–3060.
- `tools/check-netflix-screens.ps1` -- tylko odczyt, wzór: `$Steps` 82, stan 114–121, `Stop-CouldNotRun` 147–153, `Start-StepPart`/`Complete-StepPart` 164–175, `Get-NetflixStepReason` 474–481, `Write-RunSteps` 483–521, pomocnicy self-testu 559–588, pętla z `Write-CaseResult` 631–641, `catch` 949, `cleanup` 977, wywołanie 981.
- `tools/MediaStation.Checks.psm1` -- tylko użycie: `Write-StepResult` 1599 (id `^[0-9A-Za-z][0-9A-Za-z-]*$`, więc `5b`, `9c2` są dobre), `Get-StepLineProblems` 1614, `Write-CaseResult` 1661 (nazwa bez spacji na końcach i bez łamania linii: 280 dzisiejszych nazw spełnia regułę, sprawdzone).
- `tools/run-gates.ps1` 144–146, 742–751 -- tylko odczyt: asercja DW-217 czyta `check-netflix-pause-5.1.out.txt` i `-7.out.txt` (i `.err.txt`) i szuka linii `info:`; plik musi istnieć. `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` 175 pilnuje literału w skrypcie bramki.
- `tools/check-checks-module.ps1` 376 (`$foregroundChecks` z tym checkiem), `Get-LockGaps`/`Test-StopsWithTwo` -- tylko odczyt: ta sama postać `Stop-CouldNotRun` co w screens przechodzi (3.15).
- `tools/coverage-map.json` -- 198 pozycji (ostatnia `check-netflix-dpad#end`), `MAP covered=2 live-only=165 gap=31`; 22 nowe na końcu `items`.
- `tools/test-coverage-map.ps1`, `tools/coverage-map.schema.md` -- tylko odczyt: test mapy czyta `$Steps` każdego `tools/check-*.ps1` (AST) i wymaga pozycji na krok.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Pause.cs`, `OrchestratorLeaveTests.cs`, `OrchestratorCloseTests.cs`; `web/page/drivers/netflix/page-error.test.ts`, `watch-bar*.test.ts` -- tylko odczyt: źródło powodów pozycji.

## Tasks & Acceptance

**Execution:**
- [ ] `tools/check-netflix-pause.ps1` -- `$Steps`, `Get-NetflixStepReason`, `Write-RunSteps`, stan biegu, `Start-StepPart`/`Complete-StepPart`, `Stop-CouldNotRun -StepReason` i 6 wywołań z powodem, okablowanie `try`/`catch`/`finally`/końca, wywołanie `Write-RunSteps`, nagłówek -- protokół kroków (AD-22).
- [ ] `tools/check-netflix-pause.ps1` (self-test) -- pętla na `Write-CaseResult`, przypadki `reason:`, `steps:`, `wiring:` z I/O Matrix -- `CASE` w inwentarzu (AD-20) i jedna linia `STEP` na krok na fałszywych faktach (AD-22).
- [ ] `tools/coverage-map.json` -- 22 pozycje z Design Notes -- bijekcja kroków (R1).
- [ ] Ten plan -- liczby „po”, zapis poleceń i bramki -- dowód.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when `tools/check-netflix-pause.ps1 -SelfTest` biegnie w 5.1 i w pwsh, then exit 0, 304 linie `CASE PASS`, 0 `CASE FAIL`, 0 `CASE SKIP`, każda nazwa raz, 0 linii od `ok ` i od `FAIL `, 0 linii `STEP`, 0 linii `info: title id not applicable`, wśród nich `CASE PASS title id (12.13, review): the watch session rule of ticket 12.4, run under node`, ostatnia linia `SELFTEST PASS: 304 cases`.
- Given ta sama gałąź i `PATH` bez folderu `node.exe`, when `tools/check-netflix-pause.ps1 -SelfTest` biegnie w pwsh, then wyjście ma linię `info: title id not applicable: node is not available` dokładnie raz (asercja DW-217 bramki ma dalej co złapać), exit 0, 304 linie `CASE PASS` z `CASE PASS title id (12.13, review): ...` i `SELFTEST PASS: 304 cases` (dziś w tym stanie: exit 0, 280 `ok   `, jedna linia `info:`, `3.17-plan-test-5.log`).
- Given kopia skryptu w folderze tymczasowym (`tools/` z modułem) bez wywołania `Complete-StepPart -Id '8c'`, when biegnie jej `-SelfTest` w pwsh, then `CASE FAIL wiring: the parts of the run follow $Steps` i exit 1; kopia ze zmienionym `-StepReason 'busy'` na `'lock'` w jednym wywołaniu daje `CASE FAIL wiring: the step reasons of Stop-CouldNotRun`; folder usunięty.
- Given ta sama gałąź, when biegnie `3.11-ast-steps.ps1` na `tools/check-netflix-pause.ps1` w pwsh i w 5.1, then `declarations=1`, 22 kroki jak w Boundaries, `missing=[]`, `ASTSTEPS PASS`; z `-Replace "Write-StepResult -Id '9c2'" -With "Write-StepResult -Id 'x'"` `missing=[9c2]`, exit 1.
- Given ta sama gałąź, when `tools/check-checks-module.ps1 -NoDesktop` biegnie w pwsh i w 5.1, then exit 0, `All module cases passed.`, `stop-functions`, `lock-callers`, `lock-required`, `module-calls-exported` zielone.
- Given inwentarz `3.16-merge-gate\inventory`, when `tools/test-coverage-map.ps1` biegnie na mapie repo w 5.1 i w pwsh, then exit 0, `MAP covered=2 live-only=187 gap=31`, `MAPTEST PASS`; kopia bez `check-netflix-pause#9c2` i kopia z dodatkową pozycją `check-netflix-pause#11` dają exit 1 i jedną linię `FAIL` z tym id, kopia bez zmian exit 0.
- Given ta sama gałąź, when sprawdzić bajty `tools/check-netflix-pause.ps1` i mapy, then brak BOM, CRLF (`\n` = `\r\n`), mapa tylko ASCII, w checku bajty spoza ASCII tylko w linii `$limitPattern` (10, jak dziś); when `git diff d558018 --stat`, then zmienione są tylko `tools/check-netflix-pause.ps1`, `tools/coverage-map.json` i ten plan.
- Given ta sama gałąź, when jednorazowy skrypt AST porównuje funkcje checku z `d558018` (bez `Stop-CouldNotRun`) z gałęzią, then ciała wszystkich dzisiejszych funkcji poza `Invoke-SelfTest` są te same (zapis w planie); diff `try`, `catch`, `finally` i końca ma tylko dodane linie z Boundaries.
- Given ta sama gałąź po ostatnim commicie kodu, when bramka biegnie raz ze świeżym `-Ref`, then `GATE PASS`, krok `selftests` `PASS` (asercja DW-217 bez problemu), `RUNNER selftest failed=0 skipped=0` i `passed` większe o 608 od bazy z `3.16-merge-gate.log` (4144) przy tym samym zestawie innych checków, `cases.jsonl` inwentarza ma 608 wierszy `runner=selftest`, `check=check-netflix-pause` (304 na edycję), `MAP covered=2 live-only=187 gap=31`; pełne wyjście w `%TEMP%\mediastation-briefs\3.17-dev-test-<k>.log`. `FAIL gate-mutex` to could-not-run: nowy `-Ref` i jeszcze jeden bieg. Gdy `master` zmienił inne liczby, plan zapisuje różnicę z powodem.
- Given biegi z AC 1, when porównać czas z biegami planu (`-SelfTest` 2,05 s w 5.1 i 1,95 s w pwsh), then każdy rośnie najwyżej o ok. 5 s; więcej dev zapisuje w planie dla Epic Leada (nie porażka ticketu).

## Implementation Notes

### Dev 3.17, 2026-12-05 (ran on ALDER, B760 Pro RS/D4, Windows 11 Home)

- Kod wg Boundaries, bez odchyleń od kontraktu. Edycje `tools/check-netflix-pause.ps1` poszły jednorazowym skryptem `%TEMP%\mediastation-briefs\3.17-dev-edit.py`: każda kotwica musi pasować dokładnie raz, plik zostaje CRLF bez BOM, a 10 bajtów spoza ASCII (`$limitPattern`) bez zmiany. Mapa: `3.17-dev-map.py` (22 pozycje z tabeli Design Notes, tekst `reason` bez zmiany).
- Commit kodu: `996f9f8` (`tools/check-netflix-pause.ps1`, `tools/coverage-map.json`).
- `tools/check-netflix-pause.ps1`: `$Steps` (22); `Get-NetflixStepReason`; `Write-RunSteps` (22 jawne wywołania `Write-StepResult`); `Start-StepPart` i `Complete-StepPart`; `Stop-CouldNotRun -StepReason` (16 wywołań: 1 `lock`, 1 `no-profile`, 4 `busy`, 10 bez powodu); w `try` `Start-StepPart -Id 'setup'`, 18 granic zakresów i `Complete-StepPart -Id '9d'` na końcu; 5 linii wyniku kroków częściowych; `catch`, `finally` (`9`, `10`, `cleanup`) i koniec (`end`, wywołanie `Write-RunSteps`); nagłówek; pętla self-testu na `Write-CaseResult`; 24 nowe przypadki.
- Przypadki `wiring:` czytają AST pliku (`$PSCommandPath`). Plik jest parsowany raz na bieg (`$wiringCache`). Predykaty `FindAll` nie używają zmiennych z zewnątrz, a filtr „poza funkcją” robi wywołujący (`$inFunction`).
- Pomocnik `$range` (kroki od-do w kolejności `$Steps`) jest nowy: skraca zapis ogonów w przypadkach `steps:`. Nie zmienia kontraktu.
- Stan bez zmiany: ciała 91 dzisiejszych funkcji poza `Invoke-SelfTest` i `Stop-CouldNotRun` (AC 8). Usunięte linie diffu to tylko: ostatni dzisiejszy przypadek (dostał przecinek), 2 linie pętli, stary `Stop-CouldNotRun` i 6 wywołań z powodem.
- Niespodzianka (tylko w jednorazowym skrypcie `3.17-bodies.ps1`): pierwszy bieg pokazał `CHANGED Get-Screen`, bo konsola zdekodowała 10 bajtów spoza ASCII z `git show` w stronie OEM. Z `[Console]::OutputEncoding` UTF-8 wynik jest `BODIES PASS`. Repo bez zmiany.

## Plan Change Log

## Review Triage Log

### 2026-12-05 — Review pass
- verdicts: 18 findings — high 0, medium 0, low 10, false 8, maybe-false 0
- findings:
  - `[low]` `[defer]` blind-hunter 2: the `finally` ledger (`9`, `10`, `cleanup`, `end`) has no wiring test — the wiring cases read the `try` body only; the code is correct in the diff, and the gap is the known no-seam shape of DW-431 (brief: carry-over, do not fix); item 1 of `deferred`.
  - `[low]` `[reject]` blind-hunter 1: the step list is written 3 times — `Write-RunSteps` needs a constant `-Id` in each call (the map test and `3.11-ast-steps.ps1` read them as constants), and `$partIds` is a test fixture; the contract orders 22 explicit calls.
  - `[low]` `[defer]` blind-hunter 3: `Get-NetflixStepReason` depends on message prefixes — the cases use copies of the texts; same design as `check-netflix-screens` (3.15); item 2 of `deferred`.
  - `[low]` `[reject]` blind-hunter 4: hard-coded call counts in the wiring case — the I/O matrix of the contract sets these numbers (16; 1, 1, 4, 10) as the tripwire, and the case message names the counts.
  - `[false]` `[reject]` blind-hunter 5: step 9 is not PASS after a successful way back in `finally` — the contract and Design Notes say that this way gives only `FAIL` on a problem; a passed repeat keeps the general rule.
  - `[false]` `[reject]` blind-hunter 6: a skipped part has no reason — the contract says `NOT-APPLICABLE` with no reason, because the closed list has no code for it.
  - `[false]` `[reject]` blind-hunter 7: the self-test format changed with no consumer check — `Write-CaseResult` is in `MediaStation.Checks.psm1` (3.11), the self-test shows 304 `CASE PASS`, and the gate run reads them (record in `## Verification`).
  - `[false]` `[reject]` blind-hunter 8: map reasons do not name the self-test, and `#setup` says robocopy — the 22 texts are the ones of Design Notes (the contract orders them); `Copy-Profile` is a robocopy of `profiles\netflix` (header of the script, line 9).
  - `[low]` `[defer]` blind-hunter 9: an exception after the `finally` block or before the `try` prints no STEP line — the known shape of DW-431 that the brief keeps open; item 3 of `deferred`.
  - `[false]` `[reject]` blind-hunter 10: the open-step rule gives a misleading result — the rule is the one of `check-netflix-screens` and of the contract; the order against `-Results` is in the comment of `Write-RunSteps`.
  - `[false]` `[reject]` edge-case-hunter 1: a throw between `Complete-StepPart` and the next `Start-StepPart` leaves no open step — only a result line of the form `if (-not $script:<flag>) { $stepResults[...] = ... }` stands between them, and it cannot throw.
  - `[false]` `[reject]` edge-case-hunter 2: the final `Write-RunSteps` can throw — its ids are constants, the results are `PASS`, `FAIL` or `NOT-APPLICABLE`, the reason comes from `Get-NetflixStepReason`, and the ledger is new; the `steps:` cases run the same function.
  - `[false]` `[reject]` edge-case-hunter 3: `Write-RunSteps` in `Stop-CouldNotRun` can throw — same evidence as edge-case-hunter 2, and the `steps:` cases for `lock`, `busy`, `no-profile` and a missing file run it.
  - `[low]` `[reject]` edge-case-hunter 4: step 9 prints `NOT-APPLICABLE` after a good way back in `finally` — the contract orders it (see blind-hunter 5); the claim is marked low confidence by the lens.
  - `[low]` `[defer]` verification-gap 1: the final `Write-RunSteps` call has no check of its arguments — a dropped `-Failed` would print `PASS` for a failed step; it is correct in the diff, and it is the DW-431 shape; item 1 of `deferred`.
  - `[low]` `[defer]` verification-gap 2: the facts collected in `catch`, `finally` and the end have no test, and the `$script:*Ran` flag of each result line is not checked — same root cause as blind-hunter 2; item 1 of `deferred`.
  - `[low]` `[defer]` verification-gap 3: the `reason:` cases use copies of the stop texts, not the real ones — same root cause as blind-hunter 3; item 2 of `deferred`.
  - `[low]` `[defer]` intent-alignment: the expectations of the intent live in the output of a live run, and the tests exercise `Write-RunSteps` on injected facts and two AST shapes — the hooks of `catch`, `finally` and the end carry no wiring case; same root cause as blind-hunter 2 (DW-431, the intent lists exactly two `wiring:` cases); item 1 of `deferred`.

## Design Notes

**Decyzje (2026-12-05 (auto), Plan 3.17, ran on ALDER):**
- **22 kroki.** Nagłówek numeruje 18 kroków od `1` do `9d` (z `5b`, `8b`–`8e`, `9b`–`9d`, `9c2`) i krok `10` (log). Problemy przed krokiem 1 (kopia instalacji, profilu, `apps.json` w `try`), w zamknięciu w `finally` i ze skanu przecieku po `finally` dają dziś `VERDICT FAIL`, więc dostają kroki `setup`, `cleanup`, `end` (wzór 3.16; bez nich linie `STEP` byłyby same `PASS` przy werdykcie FAIL). Każdy problem biegu ma krok: w `try` zakres otwarty, w `finally` `9`, `10` albo `cleanup`, po nim `end`.
- **Wzór screens, nie dpad.** Check jest jednym plikiem z liniowym `try` i `Problem` bez kroku, tak jak `check-netflix-screens`; zakresy `Start-StepPart`/`Complete-StepPart` liczą problemy (także te, które moduł dodaje przez `-OnProblem`). `Assert-NoLimit` na końcu kroku należy do tego kroku.
- **Droga powrotu w `finally` liczy się do kroku `9`** (nagłówek: „9. A run that stopped before its own way back goes back here first”), także gdy wraca inny tytuł kroku `9c2` (`$startOther`; nagłówek: „with the way back of step 9, which `finally` repeats”). Ta droga daje tylko `FAIL` przy problemie; bez problemu krok `9` ma wynik z reguły ogólnej.
- **Krok `10`** to `PASS`, gdy aplikacja była i log oceniono w całości (bez stopu „not applicable”); po stopie `Get-LogProblems` nie biegnie, więc krok ma `NOT-APPLICABLE` z powodem stopu; bez aplikacji `COULD-NOT-RUN`. Problem logu albo tytułu w logu: `FAIL`.
- **Kroki częściowe** `5b`, `7`, `8`, `8b`, `9c2`: flaga `$script:*Ran` false (przycisk pominięcia, przeładowanie poza oknem, wideo gotowe przed klawiszem, OK poza oczekiwaniem, luka DW-183) to `NOT-APPLICABLE` bez powodu: zamknięta lista nie ma kodu, a werdykt mówi „has no live proof in this run” przy kodzie 0. Problem w tym samym kroku wygrywa (`FAIL`). Kroki `5`, `6`, `8c`–`8e`, `9d` mają flagi, które tylko zapisują wykonanie, więc linii wyniku nie dostają.
- **DW-217 bez zmian.** Przypadek `title id (12.13, review)` bez `node` dalej drukuje linię `info:` i daje `CASE PASS` (dziś `ok`). Odrzucone `CASE SKIP`: zmienia liczbę pominięć bramki i znaczenie przypadku, a krok `selftests` czyta linię `info:` (RunGatesScriptTests pilnuje literału). Bramka z `node` w `PATH` nie widzi tej linii w obu plikach `.out.txt`.
- **Przypadki `wiring:` (AST).** Brief każe dodać szew tylko, gdy jest tani. Bez szwu `-Io` (DW-431) ścieżki PASS, FAIL, aborted, limit i lock biegną tylko w `Write-RunSteps` na fałszywych faktach; dwa przypadki AST sprawdzają za to okablowanie: kolejność zakresów względem `$Steps`, linie wyniku kroków częściowych i powody `Stop-CouldNotRun`. Parsowanie pliku jest raz na bieg (ok. 0,5 s).
- **Status pozycji** (reguła 3.8–3.16): `covered` tylko wtedy, gdy test bez pulpitu sprawdza całą obserwację kroku; tu żaden. `gap` to krok, którego obserwację może sprawdzić test bez pulpitu (np. L3 na fixture'ach). Każdy krok tego checku obserwuje prawdziwą aplikację, Shell, foreground, log prawdziwego biegu albo wideo z DRM na koncie (krok `8d` też: po zdjęciu widoku wideo gra dalej), więc wszystkie 22 to `live-only`; testy bez pulpitu sprawdzają tylko reguły na fake'ach albo w jsdom. Bez `needsPerson`: dźwięk i prawdziwy sen należą do odbioru epiki, nie do kroku.
- **Wpis DW:** brak. Znane kształty bez linii `STEP` (DW-431): wyjątek przed `try` (np. `Add-Type`, `Set-CheckContext`, zły `input.json`), wyjątek w wewnętrznym `finally` (`Move-Item`) i po `finally`; zostają otwarte.
- **Czas bramki:** 24 przypadki w procesie (milisekundy) i jedno parsowanie AST na edycję; `selftests` ok. +2 s. Nowy krok bramki nie powstaje.

**Pozycje mapy** (`status` `live-only`; `reason` dokładnie ten tekst, ASCII; `run` = `tools/check-netflix-pause.ps1`):

| id | `reason` |
|---|---|
| `check-netflix-pause#setup` | the install copy of the real publish, the robocopy of the real netflix profile without caches and the throwaway tile written over the real apps.json; no test reads them |
| `check-netflix-pause#1` | the start of the real app on the copy of the profile with the Shell port in its environment, OK on the tile, appWindowAttached, pageHello and cdpConnected in the log of a real run, and the gate and the progress cards of the real /browse; no test starts the app |
| `check-netflix-pause#2` | a progress-card title of the real account that plays with DRM, with a growing time, room left and a start position for the way back; no test plays a real video |
| `check-netflix-pause#3` | Home over the real app: the shell on top, the real video paused, pauseResolved before mute and minimize in the log of a real run and the title on the tile line of the real Shell; BrowserHostTests.Pause and OrchestratorLeaveTests check the rules with fakes only |
| `check-netflix-pause#4` | the real video stands for 5 s after the return from the tile in the real foreground; no test plays a real video |
| `check-netflix-pause#5` | OK of the remote resumes the real video with video.play() and no trustedKeyDispatched, and the next two OKs stop the real player with one key and start it with none; no test plays a real video |
| `check-netflix-pause#5b` | down shows the control bar of the real player with the ring on play/pause, Home drops the bar and its ring, and OK resumes with no key; the watch-bar tests check the rules on fixtures in jsdom only, and no test plays a real video |
| `check-netflix-pause#6` | Home with the thread of the real page busy: the shell on top before the pause deadline, mute and minimize after it and one pauseResolved timeout in the log of a real run; OrchestratorLeaveTests checks the deadline with fakes only |
| `check-netflix-pause#7` | a silent reload of the real page around a synthetic wake, its entries in the log of a real run and nothing playing for the last 5 s; the commit window depends on the real Netflix server, and no test plays a real video |
| `check-netflix-pause#8` | Home while the real /watch loads a new document: pauseResolved paused and nothing playing for the last 5 s; no test loads a real /watch |
| `check-netflix-pause#8b` | Home and OK on the tile inside the wait of a busy real page: the window ends on top and not minimized and the tile does not leave again; no test reads the real foreground |
| `check-netflix-pause#8c` | the error view in the real player reloads the same /watch address with location.replace, with the window on top and the real video standing until OK; page-error.test.ts checks the error rule on error.html in jsdom only, and no test plays a real video |
| `check-netflix-pause#8d` | the same address again: one more error screen with no new pageHello in the log of a real run, the ring on the main action, and the real video that plays on after the view goes; page-error.test.ts checks the rules in jsdom only |
| `check-netflix-pause#8e` | the error view on the hidden real page: a reload with staleAnswer, the window still minimized and the real video standing after the return from the tile; no test plays a real video |
| `check-netflix-pause#9` | the seeks of the way back on the real player of the real account, with the landings on its key frames; the self-test checks Restore-Position on a simulated player only |
| `check-netflix-pause#9b` | Zamknij on the real /watch: prepareClose, the move to /browse, closeResolved under 3 s and no process of the profile left, in the log of a real run; OrchestratorCloseTests checks the rules with fakes only |
| `check-netflix-pause#9c` | Uruchom ponownie on the real /browse: closeReady from the same document and the stop and start of the real app in the log of a real run; OrchestratorCloseTests checks the rules with fakes only |
| `check-netflix-pause#9c2` | /watch, Back and Home in one document of the real page, and the tile line of the real Shell with and without the content title; no test routes a real /watch |
| `check-netflix-pause#9d` | Zamknij with the thread of the real page busy: closeResolved timeout at the deadline and no process of the profile left; OrchestratorCloseTests checks the deadline with fakes only |
| `check-netflix-pause#10` | the warnings, errors, keys and titles in the log of a real run of the real app; no test reads them |
| `check-netflix-pause#cleanup` | the close of the real app, the deletion of the copy of the netflix profile and of the install copy, and the real apps.json put back; no test reads them |
| `check-netflix-pause#end` | the search for each title and id that the run read in measurements.jsonl of a real run; no test reads them |

Razem 22 `live-only`. Mapa po zmianie: 220 pozycji, `MAP covered=2 live-only=187 gap=31`.

**Kody wyjścia i kryteria PASS, przed i po:** 0, 1, 2 i ich kryteria bez zmian; nowe są tylko linie `STEP` (22, przed `Evidence:` i przed `VERDICT not applicable`), które nie zmieniają kodu. Kształty bez linii `STEP` (DW-431) jak wyżej.

**Liczby kroków i przypadków** (przed: biegi planu na `d558018`; „po” wypełnia dev z biegów):

| Co | Przed | Po (plan) |
|---|---|---|
| kroki `check-netflix-pause` | 0 (bez `$Steps`, bez `$ExcludedSteps`) | 22 (dev: 22) |
| `-SelfTest` (5.1 i 7) | 280 linii `ok   `, 0 `CASE`, 0 `info:`, `SELFTEST PASS: 280 cases` | 304 `CASE PASS`, 0 `ok   `, `SELFTEST PASS: 304 cases` (dev: tak, w 5.1 i w 7) |
| mapa | 198 pozycji, `MAP covered=2 live-only=165 gap=31` | 220, `MAP covered=2 live-only=187 gap=31` (dev: tak) |
| bramka | `RUNNER selftest passed=4144` (`3.16-merge-gate.log`) | +608 przy tym samym zestawie innych checków (dev: `RUNNER selftest passed=4752`, +608) |

## Verification

Verification stage: off (`verification stage off`). Live checks: off.

**Commands:** (każde z kodem wyjścia i commitem w planie; logi w `%TEMP%\mediastation-briefs\`; pełne wyjście każdego biegu testów do `3.17-dev-test-<k>.log`, każdy czerwony test w planie; wzór pomiaru `%TEMP%\mediastation-briefs\3.17-plan-baseline.ps1 -Exe <edycja> -Log <log> -Script <skrypt> -Extra <argumenty>`)
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1 -SelfTest` i to samo w `pwsh` -- expected: AC 1 (liczyć `CASE PASS`, `CASE FAIL`, `CASE SKIP`, `ok `, `FAIL `, `STEP `, `info:`, powtórzone nazwy; czas).
- W `pwsh`: `$env:PATH` bez folderów z `node.exe`, potem `pwsh -NoProfile -File tools/check-netflix-pause.ps1 -SelfTest` (log `3.17-dev-nonode.log`) -- expected: AC 2.
- Jednorazowy skrypt mutacji (`%TEMP%\mediastation-briefs\3.17-wiring.ps1`, log `3.17-dev-wiring.log`): kopiuje `tools/check-netflix-pause.ps1` i `tools/MediaStation.Checks.psm1` do folderu tymczasowego `tools`, robi dwie kopie z mutacjami z AC 3, uruchamia `-SelfTest` każdej w `pwsh`, usuwa folder -- expected: AC 3.
- `pwsh -NoProfile -File $env:TEMP\mediastation-briefs\3.11-ast-steps.ps1 -Files tools/check-netflix-pause.ps1`, to samo w `powershell -NoProfile -ExecutionPolicy Bypass`, i przypadek ujemny z `-Replace` -- expected: AC 4.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` (z powłoki, która nie przekazuje `PSModulePath` pwsh do 5.1; uwaga 3.14) -- expected: AC 5.
- `tools/test-coverage-map.ps1 -InventoryDir $env:TEMP\mediastation-briefs\3.16-merge-gate\inventory` w 5.1 i w `pwsh`, i kopie mapy (wzór `%TEMP%\mediastation-briefs\3.16-map-neg.ps1` z id `check-netflix-pause#9c2` i `check-netflix-pause#11`; folder w `%TEMP%` usunięty; log `3.17-dev-map-neg.log`) -- expected: AC 6.
- Bajty i zakres: pierwsze trzy bajty, bajty spoza ASCII z numerami linii, liczba `\n` i `\r\n` dla checku i mapy; `git diff d558018ea47b1ac1b7fb156effe803bbffc513a7 --stat`; jednorazowy skrypt AST (`3.17-bodies.ps1`, log `3.17-dev-bodies.log`): tekst każdej funkcji z `git show d558018:tools/check-netflix-pause.ps1` i z gałęzi -- expected: AC 7 i AC 8.
- Bramka raz, po ostatnim commicie kodu: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.17-dev-1 *> $env:TEMP\mediastation-briefs\3.17-dev-test-<k>.log` (folder `3.17-dev-1-gate` nie istnieje przed biegiem, DW-421; przy `FAIL gate-mutex` albo istniejącym folderze następny numer `-Ref`) -- expected: AC 9. Krok `dotnet-test` bramki to `dotnet test --filter "Category!=Desktop"` całego rozwiązania raz (reguła AGENTS.md); osobnego `dotnet test` dev nie uruchamia. Bramka jest potrzebna, bo zmiana self-testu zmienia to, co krok `selftests` czyta do inwentarza i do asercji DW-217.

**Live (not-applicable: live checks off):**
- Pełny żywy bieg `check-netflix-pause` (22 linie `STEP` przed `Evidence:` i `VERDICT PASS`; `5b`, `7`, `8`, `8b`, `9c2` `PASS` albo `NOT-APPLICABLE` według flag biegu): `not-applicable`, powód `live checks off`.
- Żywy bieg przy zajętym `foreground.lock` (22 × `COULD-NOT-RUN lock`, kod 2) i przy limicie Netflixa (`NOT-APPLICABLE limit` od kroku stopu, kod 2): `not-applicable`, powód `live checks off`.
- Żywy bieg z problemem w kroku (np. `8c FAIL`, kod 1) i z przerwaniem (`run aborted`, otwarty krok `FAIL`, następne `COULD-NOT-RUN`): `not-applicable`, powód `live checks off`.

**Record of the runs (plan stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, na `d558018ea47b1ac1b7fb156effe803bbffc513a7`):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor d558018ea47b1ac1b7fb156effe803bbffc513a7 HEAD` | 0 | worktree na bazie; drzewo czyste po `git add --refresh -- .` |
| `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` | 0 | `ALDER`, `B760 Pro RS/D4`, `B760 Pro RS/D4` |
| `3.17-plan-baseline.ps1 -Exe powershell -Script tools/check-netflix-pause.ps1 -Extra -SelfTest` (`3.17-plan-test-1.log`) | 0 | 281 linii: 280 `ok   `, 0 `FAIL `, 0 `CASE`, 0 `STEP`, 0 `info:`, 0 powtórzeń, `SELFTEST PASS: 280 cases`, 2,05 s; czerwonych brak; 280 nazw spełnia regułę nazwy `Write-CaseResult` |
| to samo z `-Exe pwsh` (`3.17-plan-test-2.log`) | 0 | jw., 1,95 s |
| `pwsh -NoProfile -File tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.16-merge-gate\inventory` (`3.17-plan-test-3.log`) | 0 | `MAP covered=2 live-only=165 gap=31`, `MAPTEST PASS`, 4,3 s; mapa ma 198 pozycji |
| to samo w `powershell -NoProfile -ExecutionPolicy Bypass` (`3.17-plan-test-4.log`) | 0 | jw., 4,6 s |
| `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.11-ast-steps.ps1 -Files tools/check-netflix-pause.ps1` | 1 | `declarations=0` (stan przed zmianą), `ASTSTEPS FAIL: 1 file(s)` |
| `git grep -n ExcludedSteps -- tools/check-netflix-pause.ps1` | 1 | 0 trafień (check nie ma `$ExcludedSteps`) |
| bajty `tools/check-netflix-pause.ps1` | -- | bez BOM, 3060 `\n` = 3060 `\r\n`, 10 bajtów spoza ASCII, wszystkie w linii 1760 |
| `node --version` | 0 | `v24.22.0` (przypadek DW-217 biegnie z `node`) |
| w `pwsh`: `$env:PATH` bez folderów z `node.exe`, potem `3.17-plan-baseline.ps1 -Exe pwsh -Script tools/check-netflix-pause.ps1 -Extra -SelfTest` (`3.17-plan-test-5.log`) | 0 | 282 linie: 280 `ok   `, 1 linia `info: title id not applicable: node is not available`, `SELFTEST PASS: 280 cases`, 1,59 s |

**Record of the runs (dev stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home; kod na commicie `996f9f8`, bez zmian od biegów; logi w `%TEMP%\mediastation-briefs\`):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `3.17-plan-baseline.ps1 -Exe powershell -Script tools/check-netflix-pause.ps1 -Extra -SelfTest` (`3.17-dev-selftest-powershell.log`) | 0 | 305 linii: 304 `CASE PASS`, 0 `CASE FAIL`, 0 `CASE SKIP`, 0 `ok   `, 0 `FAIL `, 0 `STEP`, 0 `info:`, 0 powtórzeń, `SELFTEST PASS: 304 cases`, 3,12 s (plan: 2,05 s, +1,07 s) |
| to samo z `-Exe pwsh` (`3.17-dev-selftest-pwsh.log`) | 0 | jw., 2,85 s (plan: 1,95 s, +0,9 s) |
| w `pwsh`: `$env:PATH` bez folderów z `node.exe`, `3.17-plan-baseline.ps1 -Exe pwsh ... -SelfTest` (`3.17-dev-nonode.log`) | 0 | 306 linii: 304 `CASE PASS`, 1 linia `info: title id not applicable: node is not available`, jest `CASE PASS title id (12.13, review): ...`, `SELFTEST PASS: 304 cases`, 2,47 s |
| `pwsh -NoProfile -File 3.17-wiring.ps1` (kopie w folderze tymczasowym `tools`, usunięty; `3.17-dev-wiring.log`) | 0 | kopia bez `Complete-StepPart -Id '8c'`: exit 1, jedna linia `CASE FAIL wiring: the parts of the run follow $Steps`; kopia z jednym `-StepReason 'busy'` zmienionym na `'lock'`: exit 1, jedna linia `CASE FAIL wiring: the step reasons of Stop-CouldNotRun`; `WIRING PASS` |
| `3.11-ast-steps.ps1 -Files tools/check-netflix-pause.ps1` w `pwsh` i w `powershell -NoProfile -ExecutionPolicy Bypass` | 0 / 0 | `declarations=1`, 22 kroki jak w Boundaries, `missing=[]`, `ASTSTEPS PASS` |
| to samo z `-Replace "Write-StepResult -Id '9c2'" -With "Write-StepResult -Id 'x'"` w obu edycjach | 1 / 1 | `missing=[9c2]`, `ASTSTEPS FAIL: 1 file(s)` |
| `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` (`3.17-dev-module-7.log`) i `powershell -NoProfile -ExecutionPolicy Bypass -File ... -NoDesktop` z powłoki bash (`3.17-dev-module-51.log`) | 0 / 0 | `All module cases passed.`; `CASE PASS` dla `stop-functions`, `lock-callers`, `lock-required`, `module-calls-exported` w obu; `NODESKTOP excluded=15`; 35,6 s i 39,3 s |
| `tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.16-merge-gate\inventory` w 5.1 i w `pwsh` (`3.17-dev-map-51.log`, `3.17-dev-map-7.log`) | 0 / 0 | `MAP covered=2 live-only=187 gap=31`, `MAPTEST PASS` |
| `pwsh -NoProfile -File 3.17-map-neg.ps1 -Inventory ...` (`3.17-dev-map-neg.log`) | 0 | kopia bez `check-netflix-pause#9c2`: exit 1, jedna linia `FAIL check-netflix-pause#9c2: the step has no item in the map`; kopia z `check-netflix-pause#11`: exit 1, jedna linia `FAIL check-netflix-pause#11: ...`; kopia bez zmian: exit 0; `MAPNEG PASS` |
| bajty (`3.17-bytes.py`) | -- | check: bez BOM, 3337 `\n` = 3337 `\r\n`, 10 bajtów spoza ASCII, wszystkie w linii 1984 (`$limitPattern`, dawniej 1760); mapa: bez BOM, 1374 `\n` = 1374 `\r\n`, 0 bajtów spoza ASCII, 220 pozycji |
| `git diff d558018ea47b1ac1b7fb156effe803bbffc513a7 --stat` (przed commitem planu) | 0 | tylko `tools/check-netflix-pause.ps1`, `tools/coverage-map.json` i ten plan; `src`, `tests`, `web` bez zmian |
| `pwsh -NoProfile -File 3.17-bodies.ps1` (`3.17-dev-bodies.log`) | 0 | 93 funkcje przed, 97 po; 91 porównanych (bez `Invoke-SelfTest` i `Stop-CouldNotRun`), ciała te same; nowe: `Get-NetflixStepReason`, `Write-RunSteps`, `Start-StepPart`, `Complete-StepPart`; `BODIES PASS`; usunięte linie diffu `git diff -U0` tylko jak w Implementation Notes |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.17-dev-1 > %TEMP%\mediastation-briefs\3.17-dev-test-1.log 2>&1` (log: `3.17-dev-test-1.log`, folder `3.17-dev-1-gate`) | 0 | `GATE PASS`, 22 kroków `PASS`, w tym `selftests` 458,5 s (asercja DW-217 bez problemu), `RUNNER selftest passed=4752 failed=0 skipped=0` (baza 4144, +608), `RUNNER check passed=1278 skipped=30` (bez zmian), `RUNNER dotnet passed=3693`, `vitest 2452`, `node 44`, `MAP covered=2 live-only=187 gap=31`; `inventory/cases.jsonl` ma 608 wierszy `runner=selftest`, `check=check-netflix-pause`; czerwonych testów brak; `FAIL gate-mutex` nie wystąpił |

Różnica `DOTNET passed=6162` wobec 6113 z `3.16-merge-gate.log`: ten ticket nie zmienia `src`, `tests` ani `web` (`git diff d558018 --stat -- tests src web` jest pusty), więc +49 pochodzi z testów, które weszły do `master` po biegu bramki 3.16 (backlog-33 i backlog-34 w `git log -- tests`). Liczby, które zależą od tego ticketu (selftest +608, check, mapa), zgadzają się z AC 9.

Czas (AC 10): `-SelfTest` +1,07 s w 5.1 i +0,9 s w pwsh, poniżej 5 s. Nie ma nic dla Epic Leada.

Dev nie uruchomił żywego checku, aplikacji, Edge z oknem ani niczego na koncie Netflix (live checks off). Żywe pozycje powyżej są `not-applicable`, powód `live checks off`. Dev nie uruchomił osobnego `dotnet test`: krok `dotnet-test` bramki zrobił to raz.

Etap planu nie uruchomił `dotnet test`, bramki ani żadnego checku poza `-SelfTest` i testem mapy. Liczby bazowe bramki pochodzą z `3.16-merge-gate.log` (`DOTNET passed=6113`, `RUNNER selftest passed=4144`, `RUNNER check passed=1278 skipped=30`, `MAP covered=2 live-only=165 gap=31`, `selftests` 455,2 s, `GATE PASS`).

## Auto Run Result

Status: ready-for-dev. Etap planu (bmad-build-auto, `3.17 full. Halt after planning.`), 2026-12-05, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `d558018ea47b1ac1b7fb156effe803bbffc513a7`. Plan przeszedł bramkę READY FOR DEVELOPMENT; workflow zatrzymał się po planowaniu, jak każe wywołanie.

Decyzje (auto), szczegóły w Design Notes: wzór `check-netflix-screens` (3.15: `Start-StepPart`/`Complete-StepPart`, `Write-RunSteps`, `Get-NetflixStepReason`); 22 kroki (`setup`, `1`–`9d` z nagłówka, `10`, `cleanup`, `end`); droga powrotu z `finally` liczy się do `9`, log do `10`; kroki częściowe `5b`, `7`, `8`, `8b`, `9c2` to `NOT-APPLICABLE` bez powodu przy fladze `false`; asercja DW-217 i linia `info:` bez zmian (odrzucone `CASE SKIP`); dwa tanie przypadki AST `wiring:` zamiast szwu `-Io` (DW-431 zostaje otwarty); 22 pozycje mapy, wszystkie `live-only`; bez wpisu DW; dev uruchamia bramkę raz ze świeżym `-Ref`.

Biegi planu: `%TEMP%\mediastation-briefs\3.17-plan-test-1..5.log` (wszystkie exit 0, czerwonych testów brak; tabela w `## Verification`). Etap planu nie zmienił kodu, nie uruchomił `dotnet test`, bramki ani żywego checku.

## Auto Run Result (dev, bmad-build-auto `3.17 full`, 2026-12-05, ran on ALDER)

Status: built. Plan: `built`, `followup_review_recommended: false`.

Zmiana: `tools/check-netflix-pause.ps1` ma protokół kroków AD-22 (`$Steps` z 22 krokami, `Write-RunSteps`, `Start-StepPart`/`Complete-StepPart`, `Stop-CouldNotRun -StepReason`, okablowanie `try`/`catch`/`finally`/końca, nagłówek) i self-test na `Write-CaseResult` z 24 nowymi przypadkami (5 `reason:`, 17 `steps:`, 2 `wiring:`). `tools/coverage-map.json` ma 22 nowe pozycje `live-only` (220 razem). Asercja DW-217 i linia `info:` bez zmian.

Pliki: `tools/check-netflix-pause.ps1` (kod, self-test), `tools/coverage-map.json` (22 pozycje), ten plan. Commit kodu: `996f9f8`.

Review (thorough, 4 soczewki, tabela w `## Review Triage Log`): 18 findings, 0 high, 0 medium, 10 low, 8 false. Łatki: 0. Odroczone: 3 pozycje w `deferred` (wszystkie low, kształt DW-431: zbieranie faktów w `catch`/`finally`/końcu i argumenty końcowego `Write-RunSteps` bez testu; zależność `Get-NetflixStepReason` od prefiksów tekstów stopu; wyjątek po `finally` lub przed `try` bez linii `STEP`). Odrzucone z powodem w tabeli: lista kroków w 3 miejscach, twarde liczby w przypadku `wiring:`, krok `9` bez `PASS` po udanej drodze powrotu w `finally`, brak powodu kroków częściowych (wszystko z kontraktu), format self-testu, teksty pozycji mapy, reguła kroku otwartego, 3 findings o wyjątkach w `Write-RunSteps` i między zakresami (nie mogą wystąpić).

Weryfikacja: self-test `304 CASE PASS` w 5.1 i 7 (+1,07 s i +0,9 s); bez `node` jedna linia `info:` i `CASE PASS title id (12.13, review)`; dwie mutacje wiringu dają `CASE FAIL`; `3.11-ast-steps.ps1` PASS i FAIL (`missing=[9c2]`) w obu edycjach; `check-checks-module -NoDesktop` PASS w obu; test mapy PASS (`MAP covered=2 live-only=187 gap=31`) z negatywami; bajty i zakres; ciała 91 funkcji bez zmian; bramka raz (`-Ref 3.17-dev-1`): `GATE PASS`, selftest +608, 608 wierszy inwentarza. Szczegóły i polecenia w `## Verification`.

Ryzyko resztkowe: żywy bieg `check-netflix-pause` nie był uruchomiony (live checks off). Okablowanie hooków `catch`/`finally`/końca jest sprawdzone czytaniem diffu, nie testem (DW-431). Dev nie uruchomił sesji własnych poza czterema soczewkami przeglądu (blind-hunter, edge-case-hunter, verification-gap, intent-alignment).
