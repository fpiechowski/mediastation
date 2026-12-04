---
title: 'Kroki i mapa: check-moonlight-host i check-moonlight-return'
type: feature
ticket: 13
created: '2026-12-04'
status: built
baseline_revision: '2ea741737ae94c928e70bc0277e2ca8a4835dda2'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/tools/coverage-map.schema.md']
warnings: []
deferred:
  - summary: >-
      The live wiring of the two Moonlight checks has no test on fake facts: the step variables and counters, Save-StepResult, Update-StepFailure, and
      the preflight Stop-CouldNotRun of check-moonlight-host (STEP lines before VERDICT, reasons lock and busy).
    evidence: |-
      The self-tests feed ready-made result dictionaries to Write-RunSteps, and check-moonlight-return runs children only for the three exits before the lock wait.
      A wrong -Since snapshot, swapped lock and busy reasons, or Write-RunSteps moved after the VERDICT line in check-moonlight-host would pass every case.
      The plan excludes the fix: no -Io seam (DW-431), no lock child (Design Notes, -LockWaitMinutes has ValidateRange(1, 1440)), and the case counts 170 and 98
      are fixed in the intent contract. The wiring was checked once by the AST script 3.13-wiring.ps1 (log 3.13-dev-wiring.log). Tickets 3.22 (lint of the steps) and
      DW-431 are the place for a test.
    location: >-
      tools/check-moonlight-host.ps1, tools/check-moonlight-return.ps1
    severity: low
---

<intent-contract>

## Intent

**Problem:** Dwa żywe checki Moonlighta (`check-moonlight-host`, `check-moonlight-return`) nie deklarują `$Steps` i nie drukują linii `STEP`. Ich self-testy drukują stary format `PASS <przypadek>`, więc bramka nie ma ich przypadków w inwentarzu, a mapa nie ma pozycji ich kroków (AD-22, R1).

**Approach:** Każdy check dostaje literał `$Steps` z krokami, które dziś numeruje albo opisuje w nagłówku. Linie `STEP` drukuje na końcu biegu jedna lokalna, czysta funkcja `Write-RunSteps` z faktów biegu (wzór 3.11, 3.12). Wynik kroku to `FAIL`, gdy w czasie kroku lista `$problems` urosła, inaczej `PASS`. Kroki, które potrzebują hosta Moonlight, dostają przy braku hosta `NOT-APPLICABLE no-hardware:moonlight-host`. Self-testy przechodzą na `Write-CaseResult` i dostają przypadki `steps:`. `tools/coverage-map.json` dostaje 19 pozycji.

## Boundaries & Constraints

**Always:**
- Kod, komentarze i wyjście po angielsku, ASD-STE100, tylko ASCII w `.ps1` i w mapie, CRLF i brak BOM jak dziś. Każdy zmieniony skrypt działa w Windows PowerShell 5.1 i w pwsh 7.
- Kroki (decyzje w Design Notes), literał raz, na najwyższym poziomie:
  - `check-moonlight-host`: `$Steps = @('M1', 'M2', 'M3', 'M4', 'M5', 'M6', 'M7', 'M8', 'M9', 'M10', 'M11', 'M12', 'config')`, zaraz po `Set-ChecksPSModulePath`;
  - `check-moonlight-return`: `$Steps = @('start', 'home', 'ok', 'back', 'log', 'end')`, zaraz po `Import-Module` (ten check nie woła `Set-ChecksPSModulePath`; bez dodania).
- Obok `$Steps` (najwyższy poziom): `$stepLedger` (HashSet ordinal), `$stepResults` (`Dictionary[string,string]` ordinal: krok → `PASS`|`FAIL`|`NOT-APPLICABLE`), `$stepsBegun` (HashSet ordinal); w `check-moonlight-host` także `$stepReasons` (`Dictionary[string,string]` ordinal); w `check-moonlight-return` także `$stepsFailed` (HashSet ordinal: kroki z co najmniej jednym problemem).
- **check-moonlight-host, wyniki:** lokalna funkcja `Save-StepResult -Id <krok> -Since <liczba>` (w sekcji żywego biegu, zaraz po `Add-Problems`): `$stepResults[$Id] = 'FAIL'`, gdy `$problems.Count -gt $Since`, inaczej `'PASS'`. Każdy krok (miejsca w Code Map): `[void]$stepsBegun.Add('<krok>')` i `$<krok>At = $problems.Count` przed jego pierwszą instrukcją, `Save-StepResult` po jego ostatniej instrukcji. Krok `M4` zaczyna się przed `Build-StandIn`, więc nieudany build to `FAIL` kroku `M4`; kroki `M5`, `M6`, `M8`, `M9`, `M11`, `M12` nie zaczynają się wtedy wcale. Gdy `$m1Reason` nie jest pusty, blok `Note "M1 not applicable: ..."` zapisuje dla `M1` i `M10` wynik `NOT-APPLICABLE` z powodem `no-hardware:moonlight-host` w `$stepResults` i `$stepReasons`. Krok `config`: `Begun` i licznik przed linią `Get-ConfigRestoreProblems`, `Save-StepResult` po niej.
- **check-moonlight-host, `Write-RunSteps -Results -Reasons -Begun -Reason -Ledger`**, reguła po kolei: krok w `-Results` → ten wynik z kodem z `-Reasons` (pusty = bez powodu); krok w `-Begun` bez wyniku → `FAIL`; reszta → `COULD-NOT-RUN` z `-Reason`.
- **check-moonlight-return, wyniki:** dwie lokalne funkcje w sekcji żywego biegu, zaraz po `Add-Problems`: `Update-StepFailure -Id <krok> -Since <liczba>` (dodaje krok do `$stepsFailed`, gdy `$problems.Count -gt $Since`) i `Save-StepResult -Id <krok>` (`FAIL`, gdy krok jest w `$stepsFailed`, inaczej `PASS`). Krok `start`: `Begun` i licznik przed pierwszą instrukcją `try`, `Update-StepFailure` i `Save-StepResult` po notatkach przed pętlą cykli. Kroki `home`, `ok`, `back`: w każdym cyklu `Begun` i licznik na początku swojego odcinka i `Update-StepFailure` na jego końcu; `Save-StepResult` dla trzech kroków dopiero po pętli (krok cyklu kończy się po ostatnim cyklu). Krok `log`: `Begun` i licznik przed `$entries = @(Get-RunEntries ...)` po pętli, `Update-StepFailure` i `Save-StepResult` na końcu bloku `try`. Krok `end`: `Begun` i licznik zaraz po bloku `finally`, `Update-StepFailure` i `Save-StepResult` po bloku dźwięku.
- **check-moonlight-return, `Write-RunSteps -Results -Begun -Reason -NotApplicableReason -Ledger`**, reguła po kolei: krok w `-Results` → ten wynik; krok w `-Begun` bez wyniku → `FAIL`; niepusty `-NotApplicableReason` → `NOT-APPLICABLE` z tym powodem; reszta → `COULD-NOT-RUN` z `-Reason`.
- Obie funkcje `Write-RunSteps` stoją przed blokiem `if ($SelfTest)`; ich jedyne wyjście to linie `STEP`; każdy krok ma w nich jawne `Write-StepResult -Id '<krok>' ...` ze stałym tekstem (wzór 3.10–3.12). Bieg woła `Write-RunSteps` raz: w `check-moonlight-host` przed `Write-Host ''` po kroku `config`, w `check-moonlight-return` przed `if ($problems.Count -gt 0)` na końcu.
- `Stop-CouldNotRun` w obu checkach (przed `if ($SelfTest)`): `param([string]$Reason, [string]$StepReason = '')` (w `check-moonlight-return` także `[string]$NotApplicableReason = ''`), potem `Write-RunSteps` z pustymi faktami i tymi powodami, potem ta sama linia `Write-Host "VERDICT could not run: $Reason"` co dziś (bez koloru, jak dziś), potem `exit 2` jako własna instrukcja bloku funkcji (reguła `stop-functions`). Każde dzisiejsze `Write-Host 'VERDICT could not run: ...'; exit 2` na najwyższym poziomie przechodzi na `Stop-CouldNotRun` z tym samym tekstem. Para `$lockReason = Wait-ForegroundLock` / `if ($lockReason) { Stop-CouldNotRun -Reason $lockReason -StepReason 'lock' }` zostaje obok siebie. Powody: zajęty lock → `lock`; „already running” → `busy`; `Sunshine not reachable` w `check-moonlight-return` → `-NotApplicableReason 'no-hardware:moonlight-host'`; każde inne wywołanie → bez powodu.
- Self-testy: `Expect` drukuje przez `Write-CaseResult` (`PASS`, albo `FAIL` z `-Detail "got [...], expected ..."` tylko przy FAIL) z jednym ledgerem na bieg; nazwy przypadków, licznik `$failures`, linie `FAILED: <n> case(s)` / `All self-test cases passed.` i kody wyjścia zostają. Przypadki `steps:` łapią linie przez `& { ... } 6>&1` (świeży ledger), porównują je z listą oczekiwaną w kolejności `$Steps` i sprawdzają je też przez `Get-StepLineProblems -Steps $Steps` (bez problemów).
- `check-moonlight-return`, przypadki dzieci: `Get-CouldNotRunProblems` dzieli się na uruchomienie dziecka (kod i wyjście) i ocenę; każdy z trzech dzisiejszych przypadków `precondition: ...` zostaje z tą samą nazwą i oceną, a nowy przypadek `steps: precondition: ...` ocenia linie `STEP` tego samego wyjścia (dokładna lista, każda przed linią `VERDICT`). Bez nowego dziecka.
- `.DESCRIPTION` każdego checku dostaje akapit „Steps (AD-22)” (kroki, reguła wyniku, powody, miejsce linii, „the coverage map has one item for each step”), a `.PARAMETER SelfTest` zdanie o liniach `CASE`. Treść kroków nagłówka bez zmian.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: jeden nowy wpis `DW-NEW-3.13-1` na końcu (treść w Design Notes).

**Never:**
- Bez zmiany tego, co krok robi i sprawdza: te same działania, te same problemy i ich teksty, te same notatki, rekordy `measurements.jsonl`, zrzuty i pliki dowodów, te same kody wyjścia (0, 1, 2), te same linie `VERDICT ...`, `FAIL ...`, `PASS ...`, `  - <problem>`, `Evidence:`, `OK: ...`, `FAILED: ...`. Bez zmiany `throw "MediaStation.exe not found ..."` w `check-moonlight-host` (kod 1; wpis `DW-NEW-3.13-1`). Bez zmiany `ValidateRange` parametru `-LockWaitMinutes`.
- Bez przenoszenia instrukcji spoza `try` do `try` i bez nowych `try`. Bez zmiany ciał funkcji faz (`Invoke-StandInScenario`, `Invoke-StandInAdoption`, `Invoke-StandInHiddenWindow`, `Invoke-RealAdoption`, `Invoke-RealQuitObservation`, `Build-StandIn`): kroki liczą problemy wokół ich wywołań.
- Bez nowego kroku bramki, nowego testu xUnit, zmiany `tools/run-gates.ps1`, `tools/MediaStation.Checks.psm1`, `tools/coverage-map.schema.md`, `tools/check-checks-module.ps1`, `tools/test-coverage-map.ps1`, innych checków, `AGENTS.md` i architektury.
- Bez szwu `-Io` (DW-431), bez dziecka self-testu na locku (Design Notes), bez zamykania DW-429, DW-430, DW-431, DW-432, DW-433, bez lintu na zagnieżdżone `$steps` (3.22).
- Bez pozycji `covered`, `needsPerson` i `excluded` (Design Notes).
- Bez pól `tracker_id`/`remote` i narzędzi trackera.
- Bez żywego checku (bieg bez `-SelfTest`), aplikacji, Edge, Moonlighta i niczego na Netflix: live checks off. Bez pełnej bramki w etapie dev (Verification).

## I/O & Edge-Case Matrix

Wspólne dla obu self-testów (`-SelfTest`, w 5.1 i w pwsh):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| dzisiejsze przypadki | jak dziś (sztuczne wpisy logu, zdarzenia stand-ina, dzieci `precondition:`) | po jednej linii `CASE PASS <nazwa>`, nazwy jak dziś: `check-moonlight-host` 161, `check-moonlight-return` 87 | `CASE FAIL <nazwa>` ze szczegółem pod nią, `FAILED: <n> case(s)`, exit 1 |

`check-moonlight-host` (13 kroków; `R` = `$stepResults`, `RR` = `$stepReasons`, `B` = rozpoczęte; „pełny” = `R` wszystkich 13 kroków `PASS`, `B` = 13 kroków):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `steps: a full run` | pełny | 13 × `PASS` | inna lista: `CASE FAIL` z listą i oczekiwaną |
| `steps: the host does not answer` | pełny, `R` `M1` i `M10` `NOT-APPLICABLE`, `RR` obu `no-hardware:moonlight-host` | `M1`, `M10 NOT-APPLICABLE no-hardware:moonlight-host`, reszta `PASS` | jw. |
| `steps: a problem in M5` | pełny, `R` `M5` `FAIL` | `M5 FAIL`, reszta `PASS` | jw. |
| `steps: the stand-in did not build` | `R` `M1`, `M2`, `M3`, `M7`, `M10`, `config` `PASS`; `B` te kroki i `M4` | `M4 FAIL`; `M5`, `M6`, `M8`, `M9`, `M11`, `M12 COULD-NOT-RUN` bez powodu; reszta `PASS` | jw. |
| `steps: run aborted in M2` | `R` `M1`, `M10`, `config` `PASS`; `B` `M1`, `M10`, `M2`, `config` | `M2 FAIL`; `M3`–`M9`, `M11`, `M12 COULD-NOT-RUN`; `M1`, `M10`, `config PASS` | jw. |
| `steps: a problem with the config files` | pełny, `R` `config` `FAIL` | `config FAIL`, reszta `PASS` | jw. |
| `steps: lock` / `steps: busy` | brak faktów, `Reason` `lock` / `busy` | 13 × `COULD-NOT-RUN lock` / `busy` | jw. |
| `steps: no client` | brak faktów, `Reason` pusty | 13 × `COULD-NOT-RUN` bez powodu | jw. |

`check-moonlight-return` (6 kroków; `R`, `B` jak wyżej, `NA` = `-NotApplicableReason`):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `steps: a full run` | `R` 6 kroków `PASS` | 6 × `PASS` | `CASE FAIL` z listą |
| `steps: a problem in one Back` | jw., `R` `back` `FAIL` | `back FAIL`, reszta `PASS` | jw. |
| `steps: run aborted in a cycle` | `R` `start`, `end` `PASS`; `B` `start`, `home`, `ok`, `back`, `end` | `home`, `ok`, `back FAIL`, `log COULD-NOT-RUN`, `start`, `end PASS` | jw. |
| `steps: run aborted before the stream window` | `R` `end` `PASS`; `B` `start`, `end` | `start FAIL`, `home`, `ok`, `back`, `log COULD-NOT-RUN`, `end PASS` | jw. |
| `steps: a problem at the end` | `R` 6 kroków `PASS`, `end` `FAIL` | `end FAIL`, reszta `PASS` | jw. |
| `steps: lock` / `steps: busy` | brak faktów, `Reason` `lock` / `busy` | 6 × `COULD-NOT-RUN lock` / `busy` | jw. |
| `steps: the host does not answer` | brak faktów, `NA` `no-hardware:moonlight-host` | 6 × `NOT-APPLICABLE no-hardware:moonlight-host` | jw. |
| `steps: precondition: no MediaStation.exe (-StandIn)` | wyjście dzisiejszego dziecka | 6 × `STEP <krok> COULD-NOT-RUN`, każda przed `VERDICT` | brakująca, podwójna, inna albo późniejsza linia: `CASE FAIL` z wyjściem dziecka |
| `steps: precondition: no Moonlight` | wyjście dzisiejszego dziecka | 6 × `STEP <krok> COULD-NOT-RUN` przed `VERDICT` | jw. |
| `steps: precondition: no Sunshine` | wyjście dzisiejszego dziecka | 6 × `STEP <krok> NOT-APPLICABLE no-hardware:moonlight-host` przed `VERDICT` | jw. |

Razem linii `CASE` na edycję: `check-moonlight-host` 170 (161 + 9), `check-moonlight-return` 98 (87 + 8 + 3).

Żywy bieg (tylko kontrakt, `not-applicable`: live checks off): po jednej linii `STEP` na krok przed pustą linią i `Evidence:` (host) albo przed liniami `FAIL:` i `OK:` (return); host bez odpowiedzi daje `M1`, `M10 NOT-APPLICABLE no-hardware:moonlight-host`; `run aborted` daje `FAIL` kroku, w którym bieg stanął.

</intent-contract>

## Code Map

Numery linii na `2ea7417`.

- `tools/check-install.ps1` (84–135), `tools/check-smoke.ps1`, `tools/check-supervise.ps1` -- wzór 3.11 i 3.12, bez zmian: zmienne kroków, `Write-RunSteps` z jawnymi `Write-StepResult`, `Stop-CouldNotRun -StepReason`, przypadki `steps:` (`Get-RunStepLines`, `Assert-StepLines`), `Assert-Case` na `Write-CaseResult`.
- `tools/MediaStation.Checks.psm1` -- tylko użycie: `Write-StepResult` (1599; rzuca przy złym polu, przy powodzie spoza listy i przy drugiej linii w ledgerze; `no-hardware:<rodzaj>` przechodzi, 1592), `Get-StepLineProblems` (1614), `Write-CaseResult` (1661; `-Detail` tylko z FAIL; rzuca przy drugiej nazwie w ledgerze), `Wait-ForegroundLock`.
- `tools/check-moonlight-host.ps1` (1588 linii) -- `.DESCRIPTION` (5–72: kroki M1–M12 w 14–64, przywrócenie plików w 65; akapit „Steps (AD-22)” po 72); `.PARAMETER SelfTest` (83–84). `$Steps` i zmienne po `Set-ChecksPSModulePath` (102). `Write-RunSteps` i `Stop-CouldNotRun` przed `if ($SelfTest)` (531). Self-test 531–766: `Expect` (533–539), helpery `E`, `S`, `V`; nowe przypadki przed 763. `Save-StepResult` po `Add-Problems` (819). Preflight: `throw` MediaStation.exe (1329, bez zmian), lock 1333–1334 (`lock`), procesy 1335 (`busy`), brak wpisu 1346 i brak klienta 1350 (bez powodu). `NOT-APPLICABLE` `M1`/`M10`: blok 1366. Kroki w `try` (1381–1556): `M1` blok 1385–1468 (`Begun`, licznik przed `for` 1387, `Save` po pętli `for`, w `if`); `M10` 1471 (`if` jako blok z `Begun`, licznikiem, wywołaniem, `Save`; `else` z `Note` bez zmian); `M2` 1475–1506 (`Begun` przed 1475, `Save` po 1506); `M3` 1509–1537 (jw.); `M4` `Begun` i licznik przed `Build-StandIn` (1539), `Save` po 1542; `M5` 1543, `M6` 1544, `M11` 1546, `M12` 1547, `M8` 1549, `M9` 1550 (każdy: `Begun`, licznik, wywołanie, `Save`); `M7` 1554 (jw.). `catch` 1557–1559, `finally` 1560–1569. `config` 1572. `Write-RunSteps` przed 1574.
- `tools/check-moonlight-return.ps1` (924 linie) -- `.DESCRIPTION` (5–50; akapit „Steps (AD-22)” po kodach wyjścia, 50), `.PARAMETER SelfTest` (58–60). `$Steps` i zmienne po `Import-Module` (82). `Write-RunSteps` i `Stop-CouldNotRun` przed `if ($SelfTest)` (291). Self-test 291–475: `Expect` (293–299), `Get-CouldNotRunProblems` (434–441), dzieci 449, 452, 461; nowe przypadki przed 472. `Update-StepFailure` i `Save-StepResult` po `Add-Problems` (530). Preflight: 644 (brak wpisu), 649 (brak klienta), 650 (Sunshine, `-NotApplicableReason`), 653 (brak MediaStation.exe), 657–658 (`lock`), 659 (`busy`), 680–681 (stand-in, po wypisaniu logu buildu). `try` 706: `start` od 707 do 758; pętla 760–837: `home` 763–785, `ok` 787–815, `back` 817–835; `Save-StepResult` trzech kroków po 837; `log` 839–849; `catch` 851–853; `finally` 854–881; `end` 883–915 (przywrócenie plików, log klienta, dźwięk); `Write-RunSteps` przed 917.
- `tools/coverage-map.json` -- 19 nowych pozycji na końcu `items` (Design Notes); dzisiejsze 127 bez zmian; ASCII, bez BOM, CRLF.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis `DW-NEW-3.13-1` po DW-433 (format pól jak DW-433).
- `tools/test-coverage-map.ps1` -- tylko odczyt: `-MapPath`, `-InventoryDir`, `-SelfTest` (86 przypadków); bijekcja z literałów `$Steps` (AST, najwyższy poziom).
- `tools/check-checks-module.ps1` -- tylko odczyt: `$stopCommands` (260), `Get-LooseStopDefinitions` (322–331), `$foregroundChecks` (372–378, oba checki), `Get-LockGaps` (379–410), `Test-StopsWithTwo` (435–445), `Get-PreconditionThrows` (507–533: `check-moonlight-return.ps1` na liście; ciało warunku pliku albo portu nie może mieć `throw`, innego `exit` ani `return`; `Stop-CouldNotRun` przechodzi).
- `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs` (test mapy na mapie repo), `CheckInventoryTests.cs`, `RunGatesScriptTests.cs` -- tylko odczyt: testy .NET, które czytają mapę i inwentarz. Żaden test .NET nie czyta plików obu checków.

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-moonlight-host.ps1` -- `$Steps` i zmienne kroków, `Write-RunSteps`, `Stop-CouldNotRun` (`lock`, `busy`, bez powodu), `Save-StepResult`, `Begun`/licznik/`Save` dla 13 kroków, `NOT-APPLICABLE` `M1`/`M10` przy `$m1Reason`, wywołanie `Write-RunSteps`, `Expect` na `Write-CaseResult`, 9 przypadków `steps:`, `.DESCRIPTION` i `.PARAMETER SelfTest` -- protokół kroków i `CASE` (AD-22).
- [x] `tools/check-moonlight-return.ps1` -- `$Steps` i zmienne kroków, `Write-RunSteps`, `Stop-CouldNotRun` (`lock`, `busy`, `no-hardware:moonlight-host`, bez powodu), `Update-StepFailure`, `Save-StepResult`, granice 6 kroków, wywołanie `Write-RunSteps`, `Expect` na `Write-CaseResult`, podział `Get-CouldNotRunProblems`, 11 przypadków `steps:`, `.DESCRIPTION` i `.PARAMETER SelfTest` -- jw.
- [x] `tools/coverage-map.json` -- 19 pozycji z tabeli Design Notes -- bijekcja kroków w teście mapy (R1).
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis `DW-NEW-3.13-1` -- wyjątek preflightu bez linii `STEP` zostaje zapisany.
- [x] Ten plan -- liczby „po” z faktycznych biegów i zapis poleceń -- dowód.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when self-test każdego z dwóch checków biegnie w 5.1 i w pwsh, then exit 0, liczba linii `CASE PASS` 170 i 98, każda nazwa raz, 0 `CASE FAIL`, żadnej linii, która zaczyna się od `PASS ` albo `FAIL `, a przypadki `steps:` są `PASS`.
- Given ta sama gałąź, when biegnie polecenie AST z `## Verification` na dwóch checkach, then każdy ma `declarations=1`, kroki jak w Boundaries, `missing=[]` i `ASTSTEPS PASS`, exit 0; when to samo biegnie na `check-moonlight-host` z `-Replace "Write-StepResult -Id 'M7'" -With "Write-StepResult -Id 'x'"`, then `missing=[M7]`, `ASTSTEPS FAIL`, exit 1.
- Given ta sama gałąź, when biegnie `tools/check-checks-module.ps1 -NoDesktop` w pwsh i w 5.1, then exit 0 i `All module cases passed.`; reguły `stop-functions`, `lock-callers`, `lock-required` i `preconditions-could-not-run` zielone.
- Given ta sama gałąź i inwentarz `3.12-merge-gate\inventory`, when biegnie `tools/test-coverage-map.ps1` na mapie repo w 5.1 i w pwsh, then exit 0, `MAP covered=2 live-only=128 gap=16`, `MAPTEST PASS`; `tools/test-coverage-map.ps1 -SelfTest` w obu edycjach daje `SELFTEST PASS: 86 cases`, exit 0.
- Given ten sam inwentarz i kopie mapy w folderze tymczasowym, when kopia nie ma pozycji `check-moonlight-host#M7`, ma dodatkową pozycję `check-moonlight-return#home2` albo ma pozycję `check-moonlight-host#M3` bez `owner`, then test mapy daje exit 1 i jedną linię `FAIL` z tym id (`the step has no item in the map`, `the item has no step in a $Steps declaration`, `a gap item needs an owner`); kopia bez zmian daje exit 0.
- Given ta sama gałąź, when biegnie raz polecenie `dotnet test` z `## Verification`, then exit 0, 0 testów czerwonych, 0 pominiętych; pełne wyjście w `3.13-dev-test-1.log`.
- Given biegi self-testów z AC 1, when porównać czas z biegami planu (`check-moonlight-host` 2,7 s i 2,5 s; `check-moonlight-return` 7,1 s i 5,3 s), then każdy rośnie najwyżej o ok. 2 s; więcej dev zapisuje w planie dla Epic Leada (nie porażka ticketu).

## Implementation Notes

Etap dev (bmad-build-auto, `3.13 full`), 2026-12-04, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `2ea741737ae94c928e70bc0277e2ca8a4835dda2`, commit kodu `5d799c4a11807b2cafcef820feee76795d0f7d04`. Bez odstępstw od planu.

- `tools/check-moonlight-host.ps1`: `$Steps` (13) i zmienne kroków po `Set-ChecksPSModulePath`; `Write-RunSteps` (jawne `Write-StepResult` na krok) i `Stop-CouldNotRun -Reason -StepReason` przed `if ($SelfTest)`; `Save-StepResult -Id -Since` po `Add-Problems`; `Begun` + licznik + `Save-StepResult` wokół `M1`, `M10`, `M2`, `M3`, `M4`, `M5`, `M6`, `M11`, `M12`, `M8`, `M9`, `M7` i `config`; blok `$m1Reason` zapisuje `NOT-APPLICABLE no-hardware:moonlight-host` dla `M1` i `M10`; preflight przechodzi na `Stop-CouldNotRun` (`lock`, `busy`, dwa bez powodu), `throw "MediaStation.exe not found ..."` bez zmian; `Expect` na `Write-CaseResult` (nowa funkcja `Assert-Case`, jeden ledger na bieg); 9 przypadków `steps:`; akapit „Steps (AD-22)” w `.DESCRIPTION` i zdanie o `CASE` w `.PARAMETER SelfTest`.
- `tools/check-moonlight-return.ps1`: `$Steps` (6) po `Import-Module`; `Write-RunSteps` i `Stop-CouldNotRun -Reason -StepReason -NotApplicableReason`; `Update-StepFailure` i `Save-StepResult` po `Add-Problems`; granice kroków `start`, `home`, `ok`, `back` (wynik po ostatnim cyklu), `log` (koniec `try`) i `end` (po `finally`, po bloku dźwięku); `Sunshine not reachable` daje 6 × `NOT-APPLICABLE no-hardware:moonlight-host` (kod 2 bez zmian); `Expect` na `Write-CaseResult`; `Get-CouldNotRunProblems` podzielone na `Invoke-PreconditionChild` i ocenę; 8 przypadków `steps:` w procesie i 3 `steps: precondition: ...` na wyjściu dzisiejszych dzieci (bez nowego dziecka); akapit „Steps (AD-22)” i zdanie o `CASE`.
- `tools/coverage-map.json`: 19 pozycji (18 `live-only`, 1 `gap`: `check-moonlight-host#M3`, owner `epic-luki-mapy`) z tabeli Design Notes, `reason` skopiowane z tego planu skryptem; mapa ma 146 pozycji, ASCII, CRLF, bez BOM.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: wpis `DW-NEW-3.13-1` po DW-433.
- Pliki zmieniane skryptem Pythona (zachowanie CRLF); skrypty pomocnicze (`3.13-patch-*.py`, `3.13-wiring.ps1`) leżą w `%TEMP%\mediastation-briefs\`, nie w repo.
- Czas (AC 7): pojedyncze biegi z zapisu (`3.13-dev-test-2..5.log`): host 3,4 s (5.1) i 3,0 s (pwsh), return 12,8 s (5.1) i 8,7 s (pwsh), na komputerze z szumem. Pomiar na przemian stary (`2ea7417`) i nowy skrypt, 3 rundy w każdej edycji: najkrótszy bieg host 5.1 1,2 s przed i 1,4 s po, host pwsh 1,0 przed i 1,2 po, return 5.1 4,5 przed i 5,0 po, return pwsh 4,9 przed i 5,1 po; wzrost najwyżej 0,5 s przy najkrótszym biegu. Mediana jest zaszumiona (pojedyncze biegi stare i nowe dochodzą do 9–10 s), więc pojedyncze biegi z zapisu (return +3,4 do +5,7 s względem biegów planu) nie rozstrzygają AC 7; najkrótsze biegi naprzemienne mieszczą się w +0,5 s. Dla Epic Leada: nowe przypadki biegną w procesie i nie dodają dziecka, a bramka mierzy czas kroku `selftests` w biegu scalającym.
- Pełnej bramki nie uruchomiono (brief i Verification). Zmieniono tylko pliki z listy Verification, więc nie ma warunku na jej bieg.

## Plan Change Log

## Review Triage Log

### 2026-12-04 — Review pass
- verdicts: 18 findings — high 0, medium 0, low 9, false 9, maybe-false 0
- findings:
  - `[low]` `[patch]` (blind-hunter) the `.DESCRIPTION` of `check-moonlight-return` says a run that stops in a cycle gives FAIL to all three cycle steps — real: a cycle step begins in its own part of the cycle, so a stop in `home` of cycle 1 leaves `ok` and `back` COULD-NOT-RUN; patched: the paragraph now names the cases (cycle 2 or later: three FAIL; `home` of cycle 1: `ok` and `back` COULD-NOT-RUN; `ok` of cycle 1: `back` COULD-NOT-RUN); the code follows the plan (`Begun` at the start of each part), so the code stays; the sentence in Design Notes has the same flaw, and a fix of the plan is not made here
  - `[false]` `[reject]` (blind-hunter) problems added in `finally` belong to no step — the `finally` blocks of both checks have no `Problem` and no `$problems.Add` (grep of both blocks, no hit); the restore of the configuration files is checked after `finally` by `config` (host) and `end` (return), and the phase functions count their own `finally` problems inside their step
  - `[low]` `[defer]` (blind-hunter) `Save-StepResult` and `Update-StepFailure` have no self-test — real but excluded by the intent (no `-Io` seam, DW-431; the case counts are fixed); checked once by the AST wiring script; deferred (item in `deferred`)
  - `[low]` `[defer]` (blind-hunter) `check-moonlight-host` has no child case for the new `Stop-CouldNotRun` exits — same root cause as the row above and the verification-gap row; deferred together
  - `[false]` `[reject]` (blind-hunter) the two checks treat the same cause (stand-in build) differently — they keep the exit codes of today: the build failure of the host is a problem (exit 1, `M4` FAIL), that of `check-moonlight-return` is `VERDICT could not run` (exit 2, all COULD-NOT-RUN); the contract fixes both (Boundaries); the reason list is one list in `Write-StepResult`
  - `[false]` `[reject]` (blind-hunter) `-Cycles 0` prints PASS for steps that never ran — `-Cycles` has `ValidateRange(1, 100)`, so the loop runs at least once
  - `[low]` `[reject]` (blind-hunter) the two `Write-RunSteps` and the self-test helpers are copies — the plan prescribes local pure functions with explicit `Write-StepResult` (pattern of 3.10 to 3.12), and a change of `MediaStation.Checks.psm1` is in Never; a shared helper is a refactor of all checks, not a direct correction
  - `[low]` `[reject]` (blind-hunter) map entries uneven (M3 gap without a DW, M10 reason generic, no cycle in the STEP line, ids `ok` and `end`) — the `gap` has an owner, which is the tracked form of the map; the reasons and ids are the text of the plan; the cycle detail stays in the `PROBLEM` notes of the run; no named harm
  - `[low]` `[patch]` (edge-case-hunter) the claim that a stop in a cycle gives FAIL to all three cycle steps (hunks of `home` and `ok`) — same defect as the first row; patched there
  - `[low]` `[patch]` (edge-case-hunter) the `.DESCRIPTION` sentence about the cycle — same defect as the first row; patched there
  - `[low]` `[defer]` (verification-gap) the `Stop-CouldNotRun` of `check-moonlight-host`, with its `lock` and `busy` call sites, has no test — pre-verified; the host child is not deterministic (exits after the lock wait depend on the processes of the machine), and the contract fixes the 170 cases; deferred (item in `deferred`)
  - `[false]` `[reject]` (verification-gap, other findings) `check-moonlight-host` still throws on a missing `MediaStation.exe` — the reviewer says it is not a gap of this change; recorded as `DW-NEW-3.13-1`
  - `[low]` `[defer]` (verification-gap, other findings) the live wiring is verified only by a live run — known (3.22, DW-431); the AST wiring script checked it once; deferred with the item above
  - `[false]` `[reject]` (intent-alignment) `NOT-APPLICABLE` only for `M1` and `M10` (host) and only on the `Sunshine not reachable` path (return) — the plan decides it: the steps against the stand-in or against a host that does not exist need no real host; `-StandIn` skips the Sunshine probe
  - `[false]` `[reject]` (intent-alignment) the map reasons have no tie to the `no-hardware:moonlight-host` code — the schema has no such field; the reason says what only a live run sees
  - `[false]` `[reject]` (intent-alignment) `check-moonlight-host#M3` is a `gap` — an honest status from the test review (the notes of Design Notes); the owner closes it
  - `[false]` `[reject]` (intent-alignment) no HDCP step in the two checks — they do not read HDCP (Design Notes), so the kind `hdcp` does not occur
  - `[false]` `[reject]` (intent-alignment) the shared comment and the `verify` of tickets 7 to 19 are not in the diff — not a defect; the plan stage read them and the plan carries the result

## Design Notes

**Decyzje (2026-12-04 (auto), Plan 3.13, ran on ALDER):**
- `check-moonlight-host`: kroki to fazy `M1`–`M12` nagłówka i krok `config` (zdanie nagłówka „After the run `settings.json` and `apps.json` are byte for byte what they were before it”, `Get-ConfigRestoreProblems`). Nagłówek opisuje to sprawdzenie, więc to nazwanie, nie nowy krok (wzór `user-data` w 3.12). Kolejność w `$Steps` to kolejność nagłówka; bieg wykonuje fazy w kolejności M1, M10, M2, M3, M4, M5, M6, M11, M12, M8, M9, M7, a linie `STEP` drukuje na końcu w kolejności `$Steps`.
- `check-moonlight-return`: nagłówek nie numeruje kroków. Kroki to jego części: start strumienia (`start`: OK na kafelku, jedno `appWindowAttached` okna `SDL_app` tego kafelka), trzy części cyklu (`home`, `ok`, `back`, każda przez wszystkie `-Cycles` cykle), sprawdzenia logu całego biegu w `try` (`log`: wpisy hosta, `appLaunch`, okno, `processExited`, `warn`, drugi kafelek DW-40, zapis stand-ina) i sprawdzenia po biegu (`end`: przywrócenie plików, log klienta Moonlight, sesje dźwięku). Krok `end` zaczyna się po `finally`, więc ma wynik także po przerwanym biegu (wzór `user-data` w 3.12).
- Wynik kroku z licznika `$problems`: oba checki zbierają problemy w jednej liście, a fazy dodają je w swoich funkcjach (także w `catch` i `finally` tych funkcji). Liczba problemów przed krokiem i po nim przypisuje problem krokowi bez zmiany funkcji faz. Problem `run aborted` dodaje `catch` całego biegu po kroku, w którym bieg stanął, więc ten krok ma `Begun` bez wyniku i dostaje `FAIL`.
- Kroki cyklu w `check-moonlight-return` dostają wynik dopiero po ostatnim cyklu: bieg przerwany w cyklu daje `FAIL` wszystkim trzem (każdy się zaczął i żaden nie przeszedł wszystkich cykli). Wynik częściowy z cykli przed przerwaniem dałby `PASS` krokowi, który nie przeszedł `-Cycles` cykli.
- Host Moonlight to sprzęt, którego może nie być na maszynie (AD-22, „Żywy bieg”). `check-moonlight-host`: bez odpowiedzi hosta fazy `M1` i `M10` dziś są „not applicable” (`$m1Reason`, exit 0), więc dostają `NOT-APPLICABLE no-hardware:moonlight-host`; reszta biegnie. `check-moonlight-return`: bez odpowiedzi hosta (bez `-StandIn`) bieg kończy się dziś `VERDICT could not run: Sunshine not reachable` (exit 2) przed startem, więc wszystkie 6 kroków dostaje `NOT-APPLICABLE no-hardware:moonlight-host`; kod wyjścia 2 zostaje dla człowieka (L7 czyta tylko linie `STEP`). Żaden krok tych checków nie potrzebuje wyświetlacza z HDCP (checki nie czytają HDCP), więc rodzaj `hdcp` nie występuje. Brak klienta Moonlight to brak programu, nie sprzętu: `COULD-NOT-RUN` bez powodu (reguła 3.12 „każde inne wywołanie → bez powodu”).
- Bez dziecka self-testu na zajętym locku: `-LockWaitMinutes` ma w obu checkach `ValidateRange(1, 1440)`, więc dziecko czekałoby co najmniej 60 s na edycję (zmiana zakresu to zmiana parametru checku, Never). W `check-moonlight-host` każde wyjście preflightu po `throw` stoi za lockiem i za sprawdzeniem procesów, które zależy od maszyny, więc dziecko nie jest deterministyczne. Ścieżki `lock` i `busy` mają przypadki w procesie; `check-moonlight-return` ma trzy dzisiejsze dzieci z liniami `STEP` (brak MediaStation.exe, brak klienta, brak Sunshine). DW-431 zostaje otwarty.
- Instrukcje przed `try` i niechronione instrukcje po `finally` mogą rzucić i zakończyć bieg bez linii `STEP` (ten sam kształt co 3.8–3.12; Never zabrania przenoszenia). Okablowanie żywego biegu (`Begun`, liczniki, `Save-StepResult`, `Update-StepFailure`, powody przy `Stop-CouldNotRun`) nie ma testu w repo poza dziećmi `check-moonlight-return`. Dev sprawdza je raz skryptem AST (Verification).
- `DW-NEW-3.13-1` (nowy wpis, bez numeru; brief): tytuł „`check-moonlight-host.ps1` rzuca wyjątek przy braku `MediaStation.exe`: kod 1 bez linii `VERDICT` i bez linii `STEP`.”; origin: ticket 3.13 (epic-mapa-pokrycia), 2026-12-04 (auto), Plan 3.13; ran on ALDER (B760 Pro RS/D4, Windows 11 Home); location: `tools/check-moonlight-host.ps1` (`throw "MediaStation.exe not found ..."` przed `Wait-ForegroundLock`); source_spec: ten plan (`## Design Notes`); severity: low; reason: DW-258 zmienił ten warunek na `VERDICT could not run` i kod 2 w `check-moonlight-return` i w checkach browserhosta, a `check-moonlight-host.ps1` nie jest na liście reguły `preconditions-could-not-run`. Brak publikacji czyta się tu jako FAIL, a żywy bieg (L7) nie dostaje żadnej linii `STEP` (`no-step-line`). Poprawka: `Stop-CouldNotRun` bez powodu, check na liście reguły, przypadek dziecka; zmienia kod wyjścia, więc nie w tickecie kroków; owner: epic-mapa-pokrycia (Epic Lead decyduje: osobny ticket albo 3.22); status: open.
- Status pozycji (przegląd testów przez subagenta Explore, tylko odczyt; reguła z 3.8–3.12): `covered` tylko wtedy, gdy test bez pulpitu sprawdza całą obserwację kroku: tu żaden (prawdziwy klient Moonlight, host, stand-in jako proces, okna Win32, foreground, log klienta, dźwięk, pliki konfiguracji osoby). `gap`: `check-moonlight-host#M3` (cała obserwacja jest w logu i w pliku `settings.json`; brakuje tylko testu wpisu `moonlightHostEnabled` z `clientExe: null`). Przegląd wskazał też braki częściowe (wpis `moonlightHostEnabled`, dwa kafelki Moonlight z różnymi hostami, DW-40) w krokach z resztą obserwacji tylko na żywo: te kroki zostają `live-only`, a braki są w ich `reason`. Brak `needsPerson`: żaden krok nie czeka na człowieka. Brak `excluded`: oba checki nie mają `$ExcludedSteps` (grep). Klasy z powodów istnieją i nie mają cechy `Desktop` (sprawdził subagent). Właściciel luki: `epic-luki-mapy`.
- `run` pozycji: `tools/check-moonlight-host.ps1` i `tools/check-moonlight-return.ps1` (bez parametrów: prawdziwy klient i host z `apps.json`; bez hosta kroki dostają `NOT-APPLICABLE no-hardware:moonlight-host`). `-StandIn` w `check-moonlight-return` nie jest `run`, bo AD-22 każe uruchomić check najwyżej raz, a bieg z hostem sprawdza prawdziwy strumień.
- Czas bramki: nowe przypadki biegną w procesie (milisekundy), bez nowego dziecka: krok `selftests` ok. +1 s. Etap dev nie uruchamia bramki (brief); Epic Lead mierzy czas w bramce scalającej. Oczekiwane linie tej bramki: `RUNNER selftest passed=2258` (1722 + 2 × (170 + 98)), `MAP covered=2 live-only=128 gap=16`, reszta jak w `3.12-merge-gate.log`.

**Pozycje mapy** (`reason` dokładnie ten tekst, ASCII; `owner` tylko przy `gap`; `run` jak wyżej):

| id | status | `reason` |
|---|---|---|
| `check-moonlight-host#M1` | live-only | the real stream of the Moonlight host through the real client: the SDL_app window with no caption or sizing frame on top, the monitor mode unchanged and Zamknij through quit with the answer of the host; MoonlightHostTests, MoonlightCliTests, MoonlightQuitLoopTests and ProcessTreeStopTests check the arguments, the attach and the quit stop on fakes, and the self-test checks the verdict functions on artificial entries |
| `check-moonlight-host#M2` | live-only | the real client against a host that does not exist: the reason it gives, the real time to failed and MediaStation alive and publishing; MoonlightHostTests, MoonlightFailedStartLoopTests and MoonlightCliTests check windowTimeout, exitedBeforeWindow, the one warning and the deadline on fakes |
| `check-moonlight-host#M3` | gap (`epic-luki-mapy`) | no test checks the moonlightHostEnabled entry with clientExe null when the configured client file is missing; MoonlightHostTests and MoonlightFailedStartLoopTests check clientNotFound, the failed state and the one warning on fakes, so a test of the composition root with a missing client file can cover the rest |
| `check-moonlight-host#M4` | live-only | the real stand-in process and its own record of the stop (quit with the host, quitReceived, no close) and no stand-in left; MoonlightHostTests and MoonlightQuitLoopTests check quit with the client and host of the session and the unmute before quit on fakes |
| `check-moonlight-host#M5` | live-only | a real stand-in that ignores quit and WM_CLOSE, killed 30 to 37 s after moonlightQuit on the wall clock; MoonlightHostTests and MoonlightQuitLoopTests check the kill after the limit on a fake clock |
| `check-moonlight-host#M6` | live-only | a real quit process of the stand-in that ends with exit code 3, and WM_CLOSE that closes the client after the limit; MoonlightHostTests check the one warning without text fields on fakes |
| `check-moonlight-host#M7` | live-only | the real Moonlight client running quit against a host that does not exist: its exit code, time, windows and leftover processes; MoonlightCliTests check only the quit arguments |
| `check-moonlight-host#M8` | live-only | a real kill and an ordinary close of MediaStation while the stand-in streams, the same window and pid adopted by the next real instances, the window minimized and the shell on top; MoonlightHostTests, OrchestratorMoonlightAdoptionTests, OrchestratorAdoptionPendingTests and OrchestratorLoopAdoptionWindowTests check the probe, the adoption and the return on fakes |
| `check-moonlight-host#M9` | live-only | a real stand-in window hidden with SW_HIDE after a kill of MediaStation, the probe that leaves it and a second real stream start; MoonlightHostTests check the probe of a hidden window and the new start on fakes |
| `check-moonlight-host#M10` | live-only | the real stream of the Moonlight host adopted by the next instance after a kill of MediaStation, the return and Zamknij through quit; the test classes of M1 and M8 check the parts on fakes |
| `check-moonlight-host#M11` | live-only | a real stand-in whose window is destroyed after quit while its process stays, killed at the quit stage in under 10 s; MoonlightHostTests and MoonlightQuitLoopTests check moonlightStreamWindowGone and the kill on fakes |
| `check-moonlight-host#M12` | live-only | a real quit process that writes the answer of the host to a log in the temp folder, and the stand-in that ends when quit ends; MoonlightHostTests, MoonlightQuitLoopTests and MoonlightCliTests check the answer in the quit log and the kill of quit on fakes |
| `check-moonlight-host#config` | live-only | the real apps.json and settings.json of the user, copied, changed and put back by the check; the self-test checks Get-ConfigRestoreProblems only on artificial digests |
| `check-moonlight-return#start` | live-only | the real client that hides its Qt window after the handshake with the Moonlight host, and the real SDL_app stream window of the tested tile attached; MoonlightHostTests and MoonlightCliTests check that the window picker skips the Qt window on fakes |
| `check-moonlight-return#home` | live-only | Home on a real stream window: IsIconic, the real shell on top, the foreground handed over by Windows (G2) and no key at the stand-in (G1); OrchestratorMoonlightReturnTests, WindowCommandExecutorTests, AudioRouterEngineTests and OrchestratorBackPolicyTests check the mute, the minimize with show=minimize and the handoff on fakes |
| `check-moonlight-return#ok` | live-only | OK on the real Background tile: the same real window on top, not iconic, over the monitor of the shell, and whether Windows grants direct (G3); OrchestratorMoonlightReturnTests, WindowCommandExecutorTests, Win32MonitorLookupTests and PerMonitorDpiScopeTests check the return, the unlock order and the monitor lookup on fakes |
| `check-moonlight-return#back` | live-only | a real Escape that reaches the stream window, which stays on top; OrchestratorMoonlightReturnTests, OrchestratorBackPolicyTests, BackPolicyTests, OrchestratorLoopTests and KeyInjectionPumpTests check the key policy and the injection on fakes |
| `check-moonlight-return#log` | live-only | the log of a whole real run (one moonlightHostEnabled, one appLaunch from the host, one window, no processExited, no stray warning, the other tile untouched) and the record of the stand-in; HostSelectionTests, CompositionRootStartupOrderTests, MoonlightHostTests and OrchestratorMoonlightReturnTests check parts on fakes, and no test has two moonlight tiles of different hosts |
| `check-moonlight-return#end` | live-only | the real log of the Moonlight client (one RTSP handshake, frames), the real audio sessions of the stream and the real apps.json and settings.json of the user after the run; AudioRouterEngineTests count sessions on a fake backend and the self-test checks the verdict functions on artificial data |

Razem 18 `live-only` i 1 `gap`. Mapa po zmianie: 146 pozycji, `MAP covered=2 live-only=128 gap=16`.

**Liczby kroków i przypadków** (przed: biegi planu na `2ea7417`, logi `3.13-plan-test-1..4.log`; „po” wypełnia dev z faktycznych biegów):

| Check | Kroki przed | Kroki po (plan) | Przypadki przed (5.1 i 7) | Przypadki po (plan) |
|---|---|---|---|---|
| `check-moonlight-host` | 0 (bez `$Steps`; nagłówek M1–M12 i przywrócenie plików) | 13 (`M1`–`M12`, `config`) | 161 (`PASS <przypadek>`), 0 `CASE` | 170 `CASE PASS` |
| `check-moonlight-return` | 0 (bez `$Steps`; nagłówek bez numerów) | 6 (`start`, `home`, `ok`, `back`, `log`, `end`) | 87, 0 `CASE` | 98 `CASE PASS` |

## Verification

**Commands:** (każde z kodem wyjścia i commitem w planie; logi w `%TEMP%\mediastation-briefs\`; pełne wyjście każdego biegu testów do `3.13-dev-test-<k>.log`, każdy czerwony test w planie)
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/<check>.ps1 -SelfTest` i `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/<check>.ps1 -SelfTest` dla `check-moonlight-host` i `check-moonlight-return`, każde wyjście do `3.13-dev-test-<k>.log` -- expected: AC 1 i AC 7 (liczyć linie `CASE PASS`, `CASE FAIL`, `PASS `, `FAIL `, powtórzone nazwy; czas biegu).
- Polecenie AST (`%TEMP%\mediastation-briefs\3.11-ast-steps.ps1`): `pwsh -NoProfile -File $env:TEMP\mediastation-briefs\3.11-ast-steps.ps1 -Files tools/check-moonlight-host.ps1,tools/check-moonlight-return.ps1`, to samo w `powershell -NoProfile -ExecutionPolicy Bypass`, i przypadek ujemny `... -Files tools/check-moonlight-host.ps1 -Replace "Write-StepResult -Id 'M7'" -With "Write-StepResult -Id 'x'"` -- expected: AC 2.
- Jednorazowe sprawdzenie okablowania (AST, skrypt dev `%TEMP%\mediastation-briefs\3.13-wiring.ps1`, log `3.13-dev-wiring.log`): w `check-moonlight-host` każdy z 13 kroków ma jedno `$stepsBegun.Add('<krok>')` i jedno `Save-StepResult -Id '<krok>'`, a `M1` i `M10` mają przypisanie `NOT-APPLICABLE` w bloku `$m1Reason`; w `check-moonlight-return` `start`, `log`, `end` mają jedno `Begun`, jedno `Update-StepFailure` i jedno `Save-StepResult`, a `home`, `ok`, `back` mają `Begun` i `Update-StepFailure` w pętli cykli i `Save-StepResult` po niej; każde `Stop-CouldNotRun` ma powód z Boundaries; w żadnym checku nie zostało `Write-Host 'VERDICT could not run` poza `Stop-CouldNotRun` -- expected: brak odstępstw (zapis w planie, nie test w repo).
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: AC 3.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -InventoryDir $env:TEMP\mediastation-briefs\3.12-merge-gate\inventory`, to samo w `pwsh`, oraz `tools/test-coverage-map.ps1 -SelfTest` w obu edycjach -- expected: AC 4.
- W pwsh: `$inv = "$env:TEMP\mediastation-briefs\3.12-merge-gate\inventory"; $t = Join-Path $env:TEMP ('3.13-map-' + [guid]::NewGuid().ToString('N')); New-Item -ItemType Directory $t | Out-Null; $src = Get-Content tools/coverage-map.json -Raw; $a = $src | ConvertFrom-Json; $a.items = @($a.items | Where-Object { $_.id -cne 'check-moonlight-host#M7' }); [IO.File]::WriteAllText("$t\a.json", ($a | ConvertTo-Json -Depth 10)); $b = $src | ConvertFrom-Json; $b.items = @($b.items) + @([pscustomobject]@{ id = 'check-moonlight-return#home2'; status = 'live-only'; reason = 'x'; run = 'tools/check-moonlight-return.ps1' }); [IO.File]::WriteAllText("$t\b.json", ($b | ConvertTo-Json -Depth 10)); $d = $src | ConvertFrom-Json; ($d.items | Where-Object { $_.id -ceq 'check-moonlight-host#M3' }).PSObject.Properties.Remove('owner'); [IO.File]::WriteAllText("$t\d.json", ($d | ConvertTo-Json -Depth 10)); Copy-Item tools/coverage-map.json "$t\c.json"; foreach ($f in 'a','b','d','c') { pwsh -NoProfile -File tools/test-coverage-map.ps1 -MapPath "$t\$f.json" -InventoryDir $inv; "exit $f=$LASTEXITCODE" }; Remove-Item $t -Recurse -Force` -- expected: AC 5 (`a`, `b`, `d` exit 1 z jedną linią `FAIL` o tym id i `MAPTEST FAIL: 1 problems`; `c` exit 0 i `MAPTEST PASS`).
- `dotnet test --project tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&(FullyQualifiedName~CoverageMapTestScriptTests|FullyQualifiedName~CheckInventoryTests|FullyQualifiedName~RunGatesScriptTests)" *> $env:TEMP\mediastation-briefs\3.13-dev-test-1.log` -- raz, po ostatnim commicie kodu; jedyny bieg `dotnet test` tego stanu w etapie dev; `--project` zamiast `MediaStation.slnx`, bo w 3.12 asembler `MediaStation.App.Tests` bez pasującego testu dał exit 8 -- expected: AC 6. Pełnej bramki dev nie uruchamia (brief: bramka ok. 20 min); uruchamia ją Epic Lead przy scaleniu (oczekiwane linie w Design Notes, „Czas bramki”). Gdy dev zmieni coś poza `tools/check-moonlight-host.ps1`, `tools/check-moonlight-return.ps1`, `tools/coverage-map.json`, `deferred-work.md` i tym planem, uruchamia bramkę raz ze świeżym `-Ref` (folder `<ref>-gate` nie istnieje przed biegiem, DW-421).

**Live (not-applicable: live checks off):**
- Pełny żywy bieg `check-moonlight-host` z hostem i bez niego (13 linii `STEP` przed `Evidence:`; `M1`, `M10 NOT-APPLICABLE no-hardware:moonlight-host` bez hosta; `COULD-NOT-RUN lock`/`busy` przy zajętym locku i działającym MediaStation): `not-applicable`, powód `live checks off`.
- Pełny żywy bieg `check-moonlight-return` z hostem, z `-StandIn` i bez hosta (6 linii `STEP`; bez hosta 6 × `NOT-APPLICABLE no-hardware:moonlight-host` przed `VERDICT could not run: Sunshine not reachable`): `not-applicable`, powód `live checks off`.

**Record of the runs (plan stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, na `2ea741737ae94c928e70bc0277e2ca8a4835dda2`):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor 2ea741737ae94c928e70bc0277e2ca8a4835dda2 HEAD` | 0 | worktree na bazie |
| `powershell -NoProfile -Command "$env:COMPUTERNAME; ..."` | 0 | `ALDER`, `B760 Pro RS/D4`, `B760 Pro RS/D4` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-host.ps1 -SelfTest` (`3.13-plan-test-1.log`) | 0 | 161 × `PASS <przypadek>`, 0 `FAIL`, 0 `CASE`, 0 `STEP`, 0 powtórzonych nazw, `All self-test cases passed.`, 2,7 s; czerwonych brak |
| `pwsh ... tools/check-moonlight-host.ps1 -SelfTest` (`3.13-plan-test-2.log`) | 0 | jw., 2,5 s |
| `powershell ... tools/check-moonlight-return.ps1 -SelfTest` (`3.13-plan-test-3.log`) | 0 | 87 × `PASS` (84 w procesie, 3 dzieci `precondition:`), 0 `FAIL`, 0 `CASE`, 0 powtórzonych nazw, `All self-test cases passed.`, 7,1 s; czerwonych brak |
| `pwsh ... tools/check-moonlight-return.ps1 -SelfTest` (`3.13-plan-test-4.log`) | 0 | jw., 5,3 s |
| `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.11-ast-steps.ps1 -Files tools/check-moonlight-host.ps1,tools/check-moonlight-return.ps1` | 1 | `declarations=0` w każdym (stan przed zmianą), `ASTSTEPS FAIL: 2 file(s)` |
| `pwsh -NoProfile -File tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.12-merge-gate\inventory` | 0 | `MAP covered=2 live-only=110 gap=15`, `MAPTEST PASS`: inwentarz `3.12-merge-gate` wystarcza testowi mapy bez bramki (nowe pozycje nie mają `tests`) |

**Record of the runs (dev stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home; kod na `5d799c4a11807b2cafcef820feee76795d0f7d04`; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor 2ea741737ae94c928e70bc0277e2ca8a4835dda2 HEAD` | 0 | worktree na bazie |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-host.ps1 -SelfTest` (`3.13-dev-test-2.log`) | 0 | 170 × `CASE PASS`, 0 `CASE FAIL`, 0 linii `PASS `/`FAIL `, 0 powtórzonych nazw, 9 przypadków `steps:`, `All self-test cases passed.`, 3,4 s |
| `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-host.ps1 -SelfTest` (`3.13-dev-test-3.log`) | 0 | jw., 3,0 s |
| `powershell ... tools/check-moonlight-return.ps1 -SelfTest` (`3.13-dev-test-4.log`) | 0 | 98 × `CASE PASS`, 0 `CASE FAIL`, 0 linii `PASS `/`FAIL `, 0 powtórzonych nazw, 11 przypadków `steps:`, 12,8 s |
| `pwsh ... tools/check-moonlight-return.ps1 -SelfTest` (`3.13-dev-test-5.log`) | 0 | jw., 8,7 s |
| `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.11-ast-steps.ps1 -Files tools/check-moonlight-host.ps1,tools/check-moonlight-return.ps1` | 0 | `declarations=1` w obu, kroki jak w Boundaries, `missing=[]`, `ASTSTEPS PASS` |
| to samo w `powershell -NoProfile -ExecutionPolicy Bypass` | 0 | jw. |
| `pwsh -NoProfile -File ...\3.11-ast-steps.ps1 -Files tools/check-moonlight-host.ps1 -Replace "Write-StepResult -Id 'M7'" -With "Write-StepResult -Id 'x'"` | 1 | `missing=[M7]`, `ASTSTEPS FAIL: 1 file(s)` |
| `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.13-wiring.ps1` (`3.13-dev-wiring.log`) | 0 | `WIRING PASS: no deviation`: 13 kroków hosta po jednym `Begun` i `Save-StepResult`, `M1` i `M10` z `NOT-APPLICABLE` w bloku `$m1Reason`; `start`, `log`, `end` po jednym `Begun`, `Update-StepFailure`, `Save-StepResult`; `home`, `ok`, `back` z `Begun` i `Update-StepFailure` w pętli i `Save-StepResult` po niej; powody każdego `Stop-CouldNotRun` jak w Boundaries; 0 luźnych `VERDICT could not run` poza `Stop-CouldNotRun` |
| `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` | 0 | `All module cases passed.`, `NODESKTOP excluded=15`; `stop-functions`, `lock-callers`, `lock-required`, `preconditions-could-not-run` `CASE PASS` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` | 0 | jw. |
| `tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.12-merge-gate\inventory` w 5.1 i w pwsh | 0 i 0 | `MAP covered=2 live-only=128 gap=16`, `MAPTEST PASS` |
| `tools/test-coverage-map.ps1 -SelfTest` w 5.1 i w pwsh | 0 i 0 | `SELFTEST PASS: 86 cases` |
| kopie mapy (`3.13-dev-test-mapneg.log`): bez `check-moonlight-host#M7` / z `check-moonlight-return#home2` / `check-moonlight-host#M3` bez `owner` / bez zmian | 1, 1, 1, 0 | po jednej linii `FAIL` z tym id (`the step has no item in the map`, `the item has no step in a $Steps declaration`, `a gap item needs an owner`) i `MAPTEST FAIL: 1 problems`; kopia bez zmian `MAPTEST PASS` |
| `dotnet test --project tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&(FullyQualifiedName~CoverageMapTestScriptTests\|FullyQualifiedName~CheckInventoryTests\|FullyQualifiedName~RunGatesScriptTests)"` (`3.13-dev-test-1.log`) | 0 | 34 testów, 0 czerwonych, 0 pominiętych, 1 m 28 s; czerwonych testów brak |

Polecenia AST, okablowania, `check-checks-module`, testu mapy i kopii mapy biegły na drzewie roboczym tej samej treści co `5d799c4` (po nich był tylko commit, bez zmian kodu). Self-testy i `dotnet test` biegły na `5d799c4`. Pełnej bramki ani żywego checku nie uruchomiono (live checks off, brief).

Etap planu nie uruchomił `dotnet test`, bramki ani żadnego checku poza `-SelfTest`. Liczby bazowe bramki pochodzą z `3.12-merge-gate.log` (`RUNNER selftest passed=1722`, `MAP covered=2 live-only=110 gap=15`, `selftests` 498,9 s, `GATE PASS`). Czasy self-testów zmierzył `Measure-Command` (osobny bieg tych samych poleceń). Przegląd testów pokrywających kroki zrobił subagent Explore (tylko odczyt); wynik jest w Design Notes (statusy i powody pozycji).

## Auto Run Result
Status: ready-for-dev. Etap planu (bmad-build-auto, `3.13 full. Halt after planning.`), 2026-12-04, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `2ea741737ae94c928e70bc0277e2ca8a4835dda2`. Plan przeszedł bramkę READY FOR DEVELOPMENT bez poprawek; route `full` (pinned), risk `medium` (z wpisu; przegląd nie pokazał więcej). Warnings: brak.

Decyzje (auto), szczegóły w Design Notes: `check-moonlight-host` ma kroki `M1`–`M12` i `config` (przywrócenie plików z nagłówka); `check-moonlight-return` ma kroki `start`, `home`, `ok`, `back`, `log`, `end` (części nagłówka, który nie numeruje kroków); wynik kroku z licznika `$problems` przed krokiem i po nim, bez zmiany funkcji faz; kroki cyklu dostają wynik po ostatnim cyklu; brak hosta Moonlight daje `NOT-APPLICABLE no-hardware:moonlight-host` (`M1`, `M10` w hoście; wszystkie 6 kroków w return przy `Sunshine not reachable`, kod 2 bez zmian); żaden krok nie potrzebuje HDCP; bez dziecka na locku (`-LockWaitMinutes` od 1 min); 19 pozycji mapy: 18 `live-only`, 1 `gap` (`check-moonlight-host#M3`, owner `epic-luki-mapy`); nowy wpis `DW-NEW-3.13-1` (`throw` przy braku `MediaStation.exe` w `check-moonlight-host`). Dev nie uruchamia pełnej bramki: self-testy, polecenie AST, skrypt okablowania, `check-checks-module -NoDesktop`, test mapy na inwentarzu `3.12-merge-gate` i jeden `dotnet test --project tests/MediaStation.Core.Tests/... --filter "Category!=Desktop&(...)"`. Etap planu nie uruchomił `dotnet test`, bramki ani żywego checku; pełne wyjście biegów planu: `%TEMP%\mediastation-briefs\3.13-plan-test-1..4.log` (czerwonych testów brak).

### Etap dev (bmad-build-auto, `3.13 full`, 2026-12-04, ran on ALDER: B760 Pro RS/D4, Windows 11 Home)
Status: built. Baza `2ea741737ae94c928e70bc0277e2ca8a4835dda2`, commity kodu: `5d799c4a11807b2cafcef820feee76795d0f7d04` (kroki, przypadki, mapa, DW) i poprawka przeglądu (opis w `.DESCRIPTION` `check-moonlight-return`).

**Zmiana:** oba checki mają `$Steps`, linie `STEP` z `Write-RunSteps` na końcu biegu (wynik kroku z licznika `$problems`, `NOT-APPLICABLE no-hardware:moonlight-host` dla `M1` i `M10` hosta oraz dla 6 kroków return przy `Sunshine not reachable`), `Stop-CouldNotRun` z powodami `lock` i `busy`, self-testy na `Write-CaseResult` (170 i 98 przypadków, 9 i 11 nowych `steps:`), 19 pozycji mapy (146 razem) i wpis `DW-NEW-3.13-1`.

**Pliki:** `tools/check-moonlight-host.ps1` (kroki, przypadki, opis), `tools/check-moonlight-return.ps1` (jw.), `tools/coverage-map.json` (+19 pozycji), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (+`DW-NEW-3.13-1`), ten plan.

**Przegląd (thorough, cztery soczewki, `review_source: pinned`):** 18 ustaleń: high 0, medium 0, low 9, false 9, maybe-false 0. Patch: 1 (opis cyklu w `.DESCRIPTION`; trzy wiersze tej samej przyczyny). Odroczone: 1 pozycja w `deferred` (4 wiersze: brak testu okablowania żywego biegu i `Stop-CouldNotRun` hosta; DW-431, 3.22). Odrzucone: 9 `false` i 2 `low` (kopie helperów, nierówne pozycje mapy), każde z powodem w `## Review Triage Log`. Follow-up review recommended: `false` (patch: 3 wiersze `low` jednej przyczyny, 0 `high`, 0 `medium`).

**Weryfikacja:** polecenia z `## Verification` bez odstępstw (tabela w `Record of the runs (dev stage ...)`): self-testy 170 i 98 × `CASE PASS` w 5.1 i w pwsh, 0 `CASE FAIL`; AST `ASTSTEPS PASS` i przypadek ujemny `missing=[M7]`; okablowanie `WIRING PASS`; `check-checks-module -NoDesktop` zielone w obu edycjach; test mapy `MAP covered=2 live-only=128 gap=16`, `MAPTEST PASS`, `SELFTEST PASS: 86 cases`; trzy kopie mapy czerwone z właściwą linią `FAIL`, kopia bez zmian zielona; `dotnet test` (34 testy, 0 czerwonych, 0 pominiętych; `3.13-dev-test-1.log`). Po poprawce przeglądu powtórzone: self-testy, AST, okablowanie, `check-checks-module`, test mapy (wszystko zielone, logi `3.13-dev-test-patch-*.log`); `dotnet test` nie powtórzony (poprawka zmienia tylko komentarz pomocy skryptu, a żaden test .NET nie czyta tych checków). Żywe punkty: `not-applicable`, powód `live checks off`. Pełnej bramki nie uruchomiono (brief).

**Ryzyka resztkowe:** okablowanie żywego biegu (`Begun`, liczniki, `Save-StepResult`, `Update-StepFailure`, preflight hosta) sprawdził tylko skrypt AST i czytanie; żywy bieg (live checks off) go nie sprawdził. `throw` przy braku `MediaStation.exe` w `check-moonlight-host` zostaje (`DW-NEW-3.13-1`). Zdanie w Design Notes o przerwaniu w cyklu jest nieścisłe dla przerwania w pierwszym cyklu (opis w kodzie jest poprawiony). Czas self-testów `check-moonlight-return` w pojedynczych biegach z zapisu jest wyższy niż w biegach planu, ale w pomiarze naprzemiennym stary i nowy skrypt mieszczą się w szumie (Implementation Notes); bramka mierzy krok `selftests` w biegu scalającym.
