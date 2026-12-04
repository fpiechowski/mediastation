---
title: 'Kroki i mapa: check-install, -hotfix-driver i -update'
type: feature
ticket: 11
created: '2026-12-04'
status: built
baseline_revision: '728c1aa618ecb101e3b435233f8c252de7aa773b'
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
      The wiring of the live run (Save-StepResult after each Complete-Step, stepsBegun.Add at the start of each step, the Stop-CouldNotRun -StepReason at each call site) is not pinned by a test that is in the repo.
    evidence: |-
      The in-process steps: cases feed Write-RunSteps by hand and the child case reaches only the lock exit. A wrong id or a missing stepsBegun.Add passes every committed test. The dev stage checked the wiring once with an AST script (3.11-wiring.ps1, log 3.11-dev-wiring.log: every Complete-Step is followed by its Save-StepResult, the begun marks match $Steps, each Stop-CouldNotRun call has the intended reason). The intent fixes the case counts (AC 1 and 5), so more cases here would break it. It is the carry-over of DW-431 (no -Io seam) and of the lint of 3.22.
    location: >-
      tools/check-install.ps1, tools/check-hotfix-driver.ps1, tools/check-update.ps1
    severity: medium
  - summary: >-
      Statements between the preflight check and the step 0 record, and the unprotected statements of the finally block, can throw and end the run with no STEP lines.
    evidence: |-
      The same shape as 3.8 to 3.10. The Never list forbids moving instructions into the try block. A throw there gives a non-2 exit code and no STEP lines, so the gate sees no steps for that run.
    location: >-
      tools/check-install.ps1 (preflight tail, finally), same in the other two checks
    severity: low
---

<intent-contract>

## Intent

**Problem:** Trzy żywe checki (`check-install`, `check-hotfix-driver`, `check-update`) nie deklarują `$Steps` i nie drukują linii `STEP`. Ich self-testy drukują stary format `PASS <przypadek>`, więc bramka nie ma ich przypadków w inwentarzu, a mapa nie ma pozycji ich kroków (AD-22, R1).

**Approach:** Każdy check dostaje literał `$Steps` z krokami, które dziś zapisuje przez `Complete-Step`, w tym krok `0` (preflight). Linie `STEP` drukuje na końcu biegu jedna lokalna, czysta funkcja `Write-RunSteps` z faktów biegu (wynik każdego `Complete-Step`, kroki rozpoczęte), więc self-test sprawdza każdą regułę w procesie. Self-testy przechodzą na `Write-CaseResult` i dostają przypadek dziecka na zajętym `foreground.lock`. `tools/coverage-map.json` dostaje 29 pozycji.

## Boundaries & Constraints

**Always:**
- Kod, komentarze i wyjście po angielsku, ASD-STE100, tylko ASCII w `.ps1` i w mapie, CRLF i brak BOM jak dziś. Każdy zmieniony skrypt działa w Windows PowerShell 5.1 i w pwsh 7.
- Kroki (decyzja i tabela nagłówek ↔ kod w Design Notes), literał raz, na najwyższym poziomie, zaraz po `Set-ChecksPSModulePath`:
  - `check-install`: `$Steps = @('0', '1', '2', '3', '4', '5', '6', '7')`;
  - `check-hotfix-driver`: `$Steps = @('0', '1', '2', '3', '4', '5', '6', '7', '8')`;
  - `check-update`: `$Steps = @('0', '1', '2', '3', 'A', 'B', 'C', 'R', 'S', 'D', 'G', 'Z')`.
- Obok `$Steps` (najwyższy poziom, przed każdą funkcją, która ich używa): `$stepLedger` (HashSet dla `-Ledger`), `$stepResults` (`Dictionary[string,string]`, porównanie ordinal: krok → `PASS`|`FAIL`), `$stepsBegun` (HashSet ordinal); w `check-update` także `$stepsNotApplicable = if ($GitHub) { @() } else { @('G') }`.
- Lokalna funkcja `Save-StepResult -Id <krok> -Found <lista>`: `FAIL` przy co najmniej jednym problemie, inaczej `PASS` (ta sama reguła co status `Complete-Step`). Wywołanie zaraz po każdym `Complete-Step`, przed każdym `throw` po nim. Na początku bloku każdego kroku (przed `$found = New-Found`, w `finally` jako pierwsza instrukcja) `[void]$stepsBegun.Add('<krok>')`. Krok `0`: `$stepResults['0'] = 'PASS'` zaraz po rekordzie `Add-Jsonl` `step = '0 preflight'`.
- `Write-RunSteps -Results -Begun -Reason -Ledger` (`check-update` także `-NotApplicable`) drukuje po jednej linii na krok, w kolejności `$Steps`. Reguła, po kolei: krok w `-Results` → ten wynik; krok w `-Begun` bez wyniku → `FAIL` (bieg przerwany w nim, `run aborted`); krok w `-NotApplicable` → `NOT-APPLICABLE` bez powodu; reszta → `COULD-NOT-RUN` z `-Reason` (`''`, `lock` albo `busy`). Funkcja stoi przed self-testem; jej jedyne wyjście to linie `STEP`; każdy krok ma w niej jawne `Write-StepResult -Id '<krok>' ...` ze stałym tekstem (wzór 3.10).
- Bieg woła `Write-RunSteps` raz, po bloku `finally`, przed `Write-Host ''`, z `$stepResults`, `$stepsBegun` (i `$stepsNotApplicable`) i `$stepLedger`.
- `Stop-CouldNotRun`: `param([string]$Reason, [string]$StepReason = '')`, potem `Write-RunSteps` z pustymi wynikami, `-Reason $StepReason` (w `check-update` także `-NotApplicable $stepsNotApplicable`), potem ta sama linia `VERDICT could not run: <Reason>` (żółta jak dziś), potem `exit 2` jako własna instrukcja bloku funkcji (reguła `stop-functions`). Para `$lockReason = Wait-ForegroundLock` / `if ($lockReason) { Stop-CouldNotRun ... }` zostaje obok siebie (`lock-callers`). Powody kroków: zajęty lock → `lock`; `Get-PreflightReason` (mutex, działający `MediaStation.exe`) → `busy`; w `check-hotfix-driver` port 9232 nasłuchuje → `busy`, brak Edge i port w `apps.json` użytkownika → bez powodu.
- Self-testy: `Assert-Case` drukuje przez `Write-CaseResult` (`PASS`, albo `FAIL` z `-Detail`) z jednym ledgerem na bieg; nazwy przypadków zostają; licznik `$script:caseNo` i linie `SELFTEST PASS|FAIL: ...` oraz kody wyjścia zostają. Nowe przypadki idą przez `Assert-Case`. Przypadki `steps:` w procesie łapią linie przez `& { ... } 6>&1` i sprawdzają je też przez `Get-StepLineProblems -Steps $Steps` (bez problemów).
- Przypadek dziecka (wzór `Invoke-Case` z `check-browserhost-restart`): folder `<LocalApplicationData>\Temp\ms-<check>-selftest-lock-<guid>` usunięty w `finally`; plik `foreground.lock` z `{"pid": <PID self-testu>, "startedAt": <teraz, 'o'>}`. Strażnik: dziecko startuje tylko wtedy, gdy `Get-ForegroundLockState -Path <lock> -OwnerPid 0` daje `held`; inaczej oba przypadki to `FAIL` ze szczegółem `the lock file is not held; the child was not started`. Dziecko: ta edycja (`(Get-Process -Id $PID).Path`), `-File $PSCommandPath -LockPath <lock> -LockWaitMinutes 0 -LogsDir <tmp>\logs -EvidenceDir <tmp>\evidence`, `$ErrorActionPreference = 'Continue'` na czas wywołania.
- `.DESCRIPTION` każdego checku dostaje akapit „Steps (AD-22)” (kroki, reguła wyniku, powody, miejsce linii) i zdanie o liniach `CASE` w miejsce „Every case prints PASS or FAIL”. Nagłówek `check-hotfix-driver` dostaje numerację kroków kodu, a nagłówek `check-update` dostaje krok `S` (Design Notes); treść kroków bez zmian.

**Never:**
- Bez zmiany tego, co krok robi i sprawdza: te same działania, te same problemy i ich teksty, te same nazwy i rekordy `Complete-Step` w `steps.jsonl`, te same kody wyjścia (0, 1, 2), te same linie `VERDICT ...`, `  - <problem>`, `Evidence:`, `REMARK:` i pliki dowodów.
- Bez przenoszenia instrukcji spoza `try` do `try` i bez nowych `try` w `finally`.
- Bez nowego kroku bramki, nowego testu xUnit, zmiany `tools/run-gates.ps1`, `tools/MediaStation.Checks.psm1`, `tools/coverage-map.schema.md`, `tools/check-checks-module.ps1`, `tools/test-coverage-map.ps1`, `tools/install.ps1`, `tools/package.ps1`, innych checków, `AGENTS.md`, architektury i `deferred-work.md`.
- Bez szwu `-Io` (DW-431), bez zamykania DW-429, DW-430, DW-431, DW-432, DW-433, bez lintu na zagnieżdżone `$steps` (3.22).
- Bez pozycji `covered` i bez `needsPerson` (Design Notes).
- Bez pól `tracker_id`/`remote` i narzędzi trackera.
- Bez żywego checku (bieg bez `-SelfTest`), aplikacji, Edge i niczego na Netflix: live checks off. Dziecko self-testu kończy się na locku, przed czymkolwiek innym.

## I/O & Edge-Case Matrix

Wspólne dla trzech self-testów (`-SelfTest`, w 5.1 i w pwsh):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| dzisiejsze przypadki | jak dziś (fikstury, sztuczne fakty, `install.ps1` na złych paczkach) | po jednej linii `CASE PASS <nazwa>`, nazwy jak dziś: `check-install` 44, `check-hotfix-driver` 41, `check-update` 84 | `CASE FAIL <nazwa>` ze szczegółem, `SELFTEST FAIL: <n> of <m> cases`, exit 1 |
| `held foreground.lock` | dziecko z zajętym lockiem (Boundaries) | exit 2, dokładnie jedna linia `VERDICT could not run: foreground.lock still held after 0 minutes`, brak `<tmp>\evidence` i `<tmp>\logs` po biegu | inny kod, inna liczba linii albo folder: `CASE FAIL` z wyjściem dziecka |
| `steps: held foreground.lock` | wyjście tego samego dziecka | linie `STEP` dokładnie jak niżej, w kolejności `$Steps`, każda przed `VERDICT` | brakująca, podwójna, inna albo późniejsza linia: `CASE FAIL` |

`check-install` (8 kroków; `R` = wyniki, `B` = rozpoczęte):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `steps: a full run` | `R` `0`..`7` = PASS | 8 × `PASS` | inna lista: `CASE FAIL` z listą i oczekiwaną |
| `steps: a problem in step 4` | jw., `4` = FAIL | `4 FAIL`, reszta `PASS` | jw. |
| `steps: no package` | `R` `0` PASS, `1` FAIL, `7` PASS; `B` `1`, `7` | `0 PASS`, `1 FAIL`, `2`..`6 COULD-NOT-RUN`, `7 PASS` | jw. |
| `steps: run aborted in step 5` | `R` `0`..`4`, `7` PASS; `B` `1`..`5`, `7` | `0`..`4 PASS`, `5 FAIL`, `6 COULD-NOT-RUN`, `7 PASS` | jw. |
| `steps: a cleanup problem` | `R` `0`..`6` PASS, `7` FAIL | `7 FAIL`, reszta `PASS` | jw. |
| `steps: lock` / `steps: busy` | brak wyników, `Reason` `lock` / `busy` | 8 × `COULD-NOT-RUN lock` / `busy` | jw. |
| dziecko | zajęty lock | 8 × `STEP <id> COULD-NOT-RUN lock` | jw. |

`check-hotfix-driver` (9 kroków):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `steps: a full run` | `R` `0`..`8` = PASS | 9 × `PASS` | `CASE FAIL` z listą |
| `steps: a problem in step 7` | jw., `7` = FAIL | `7 FAIL`, reszta `PASS` | jw. |
| `steps: the first start failed` | `R` `0`..`3` PASS, `4` FAIL, `8` PASS; `B` `1`..`4`, `8` | `0`..`3 PASS`, `4 FAIL`, `5`..`7 COULD-NOT-RUN`, `8 PASS` | jw. |
| `steps: run aborted in step 5` | `R` `0`..`4`, `8` PASS; `B` `1`..`5`, `8` | `5 FAIL`, `6`, `7 COULD-NOT-RUN`, reszta `PASS` | jw. |
| `steps: a cleanup problem` | `R` `0`..`7` PASS, `8` FAIL | `8 FAIL`, reszta `PASS` | jw. |
| `steps: lock` / `steps: busy` | brak wyników | 9 × `COULD-NOT-RUN lock` / `busy` | jw. |
| dziecko | zajęty lock | 9 × `STEP <id> COULD-NOT-RUN lock` | jw. |

`check-update` (12 kroków; `NA` = `-NotApplicable`):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `steps: a full run with -GitHub` | `R` wszystkie 12 PASS, `NA` puste | 12 × `PASS` | `CASE FAIL` z listą |
| `steps: a full run without -GitHub` | `R` 11 PASS bez `G`, `NA` `G` | `G NOT-APPLICABLE`, reszta `PASS` | jw. |
| `steps: a problem in run B` | jw., `B` = FAIL | `B FAIL`, `G NOT-APPLICABLE`, reszta `PASS` | jw. |
| `steps: the stand-in server does not work` | `R` `0`..`2` PASS, `3` FAIL, `Z` PASS; `B` `1`..`3`, `Z`; `NA` `G` | `3 FAIL`, `A`,`B`,`C`,`R`,`S`,`D` `COULD-NOT-RUN`, `G NOT-APPLICABLE`, `Z PASS` | jw. |
| `steps: run aborted in run D` | `R` `0`..`S`, `Z` PASS; `B` `1`..`D`, `Z`; `NA` `G` | `D FAIL`, `G NOT-APPLICABLE`, reszta `PASS` | jw. |
| `steps: a cleanup problem` | `R` 11 PASS bez `G`, `Z` FAIL; `NA` `G` | `Z FAIL`, `G NOT-APPLICABLE`, reszta `PASS` | jw. |
| `steps: lock` / `steps: busy` | brak wyników, `NA` `G` | 11 × `COULD-NOT-RUN lock` / `busy`, `G NOT-APPLICABLE` | jw. |
| dziecko | zajęty lock, bez `-GitHub` | 11 × `STEP <id> COULD-NOT-RUN lock`, `STEP G NOT-APPLICABLE` | jw. |

Razem linii `CASE` na edycję: `check-install` 53 (44 + 7 + 2), `check-hotfix-driver` 50 (41 + 7 + 2), `check-update` 94 (84 + 8 + 2).

Żywy bieg (tylko kontrakt, `not-applicable`: live checks off): po jednej linii `STEP` na krok przed pustą linią, `Evidence:` i werdyktem; problem sprzątania daje `FAIL` kroku sprzątania; `run aborted` daje `FAIL` kroku, w którym bieg stanął, i `COULD-NOT-RUN` dalszym krokom przed sprzątaniem.

</intent-contract>

## Code Map

Numery linii na `728c1aa`.

- `tools/check-browserhost-restart.ps1` -- wzór, bez zmian: `Invoke-Case` (dwa przypadki z jednego dziecka, 387–409), `$edition`, `$caseLedger`.
- `tools/check-native-tracer.ps1` -- wzór, bez zmian: `Write-RunSteps` (152–186: słownik wyników ordinal, potem jawne `Write-StepResult -Id '<krok>'`), `Stop-CouldNotRun -StepReason` (188–194).
- `tools/MediaStation.Checks.psm1` -- tylko użycie: `Complete-Step` (1565; status `fail` przy problemie), `Write-StepResult` (1599; rzuca przy złym polu i przy drugiej linii w ledgerze), `Get-StepLineProblems` (1614), `Write-CaseResult` (1661; `-Detail` tylko z FAIL), `Get-ForegroundLockState` (318), `Wait-ForegroundLock` (334; przy `-LockWaitMinutes 0` i żywym obcym PID od razu zwraca `foreground.lock still held after 0 minutes`), `Get-PreflightReason` (820), `Note` (79; bez `NoteFile` tylko `Write-Host`), `Set-CheckContext` (62; nic nie tworzy).
- `tools/check-install.ps1` -- `.DESCRIPTION` (6–48: kroki 0–7 w 10–36, „Every case prints PASS or FAIL” w 46; akapit „Steps (AD-22)” po kodach wyjścia, 48). `$Steps` i zmienne po `Set-ChecksPSModulePath` (76). `Stop-CouldNotRun` (83, dziś jedna linia). `Invoke-SelfTest` (149–303): `Assert-Case` (152–156), nowe przypadki przed `Write-Host ''` (299). Preflight 348–356 (349 `lock`, 356 `busy`); rekord kroku 0 (365). Kroki w `try` (371–532): `1` 374–387, `2` 389–409, `3` 411–437, `4` 439–468, `5` 471–500, `6` 503–528; `catch` 533–535; `finally` = krok `7` (536–563). Wywołanie `Write-RunSteps` przed 565.
- `tools/check-hotfix-driver.ps1` -- `.DESCRIPTION` (5–39: kroki 0–8 w 11–30 z inną numeracją niż kod, „Every case prints PASS or FAIL” w 37). `$Steps` po `Set-ChecksPSModulePath` (67). `Stop-CouldNotRun` (77). `Invoke-SelfTest` (187–294): `Assert-Case` (190–194), przypadek „every command the script calls resolves” (282–288) musi zostać zielony z nowymi funkcjami; nowe przypadki przed 290. Preflight 348–360 (349 `lock`, 355 `busy`, 357 bez powodu, 358 `busy`, 360 bez powodu); rekord kroku 0 (370). Kroki w `try` (376–507): `1` 379–388, `2` 390–404, `3` 406–423, `4` 425–445, `5` 447–468 (`throw` 461 przed `Complete-Step`), `6` 470–490, `7` 492–504; `catch` 508–510; `finally` = krok `8` (511–549). Wywołanie przed 551.
- `tools/check-update.ps1` -- `.DESCRIPTION` (7–48: kroki 0–3, A, B, C, R, D, G, Z; krok `S` tylko w kodzie). `$Steps` po `Set-ChecksPSModulePath` (94). `Stop-CouldNotRun` (102). `Invoke-SelfTest` (483–687): `Assert-Case` (486–490), nowe przypadki przed 683. Preflight 952–959 (953 `lock`, 959 `busy`); rekord kroku 0 (968). Kroki w `try` (973–1206): `1` 976–989, `2` 991–1003, `3` 1005–1024, `A` 1026–1086 (wewnętrzny `catch` dodaje `run A aborted` do problemów kroku), `B` 1090–1118, `C` 1120–1134, `R` 1136–1152, `S` 1154–1168, `D` 1170–1183, `G` 1185–1203 (tylko z `-GitHub`; `else` pisze rekord `notApplicable`); `catch` 1207–1209; `finally` = krok `Z` (1210–1235). Wywołanie przed 1237.
- `tools/coverage-map.json` -- 29 nowych pozycji na końcu `items` (Design Notes); dzisiejsze 75 bez zmian; ASCII, bez BOM, CRLF.
- `tools/test-coverage-map.ps1` -- tylko odczyt: linie `FAIL <id>: ...`, `MAP ...`, `MAPTEST PASS|FAIL`; parametry `-MapPath`, `-InventoryDir`, `-SelfTest` (86 przypadków).
- `tools/check-checks-module.ps1` -- tylko odczyt: `$stopCommands` (260), `Get-LooseLockCalls` (285–308), `Get-LooseStopDefinitions` (322–331). Te trzy checki nie są na `$foregroundChecks` (372–378).
- `tools/run-gates.ps1` -- tylko odczyt: linie `CASE` idą do `cases.jsonl`.

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-install.ps1` -- `$Steps` i zmienne kroków, `Save-StepResult`, `Write-RunSteps`, wpisy do `$stepsBegun` i `Save-StepResult` na granicach 8 kroków, wywołanie po `finally`, `Stop-CouldNotRun` z `-StepReason` (`lock`, `busy`), `Assert-Case` na `Write-CaseResult`, 9 nowych przypadków, `.DESCRIPTION` -- protokół kroków i `CASE` (AD-22).
- [x] `tools/check-hotfix-driver.ps1` -- to samo dla 9 kroków i 5 wyjść preflightu, nagłówek z numeracją kodu, 9 nowych przypadków -- jw.
- [x] `tools/check-update.ps1` -- to samo dla 12 kroków, `$stepsNotApplicable`, krok `S` w nagłówku, 10 nowych przypadków -- jw.
- [x] `tools/coverage-map.json` -- 29 pozycji z tabeli Design Notes -- bijekcja kroków w teście mapy (R1).
- [x] Ten plan -- liczby „po” z faktycznych biegów i zapis poleceń -- dowód.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when self-test każdego z trzech checków biegnie w 5.1 i w pwsh, then exit 0, liczba linii `CASE PASS` 53, 50 i 94, każda nazwa raz, 0 `CASE FAIL`, żadnej linii, która zaczyna się od `PASS ` albo `FAIL `, a przypadki `steps:` i przypadki dzieci są `PASS`.
- Given ta sama gałąź, when biegnie polecenie AST z `## Verification` na trzech checkach, then każdy ma `declarations=1`, kroki jak w Boundaries, `missing=[]` i `ASTSTEPS PASS`, exit 0; when to samo biegnie na `check-update` z `-Replace "Write-StepResult -Id 'Z'" -With "Write-StepResult -Id 'x'"`, then `missing=[Z]`, `ASTSTEPS FAIL`, exit 1.
- Given ta sama gałąź, when biegnie `tools/check-checks-module.ps1 -NoDesktop` w pwsh i w 5.1, then exit 0 i `All module cases passed.`; reguły `stop-functions` i `lock-callers` zielone.
- Given ta sama gałąź, when biegnie `tools/test-coverage-map.ps1 -SelfTest` w 5.1 i w pwsh, then `SELFTEST PASS: 86 cases`, exit 0.
- Given ta sama gałąź, when bramka biegnie raz w pwsh ze świeżym `-Ref`, then exit 0 i `GATE PASS`; `DOTNET ... failed=0 skipped=0`; `RUNNER selftest passed=954 failed=0 skipped=0` (560 + 2 × (53 + 50 + 94)); `MAP covered=2 live-only=89 gap=13`; linie `RUNNER dotnet|vitest|node|check` i `CHECKS` jak w `3.10-merge-gate.log` (inna liczba: dev zapisuje ją z powodem); `inventory\cases.jsonl` ma 53, 50 i 94 rekordy `PASS` tych checków w `5.1` i w `7`, 0 innych.
- Given inwentarz tego biegu i kopie mapy w folderze tymczasowym, when kopia nie ma pozycji `check-install#6`, ma dodatkową pozycję `check-update#T` albo ma pozycję `check-hotfix-driver#2` bez `owner`, then test mapy daje exit 1 i jedną linię `FAIL` z tym id (`the step has no item in the map`, `the item has no step in a $Steps declaration`, `a gap item needs an owner`); kopia bez zmian daje exit 0.
- Given ten sam bieg bramki, when porównać czasy z `3.10-merge-gate.log` (`selftests` 490,8 s), then `selftests` rośnie najwyżej o ok. 20 s; więcej dev zapisuje w planie dla Epic Leada (nie porażka ticketu).

## Implementation Notes

Etap dev, 2026-12-04, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `728c1aa618ecb101e3b435233f8c252de7aa773b`. Commit kodu: `3b2884b224c954d84f9ac60cae73c8c523cc0265`.

- `tools/check-install.ps1`, `tools/check-hotfix-driver.ps1`, `tools/check-update.ps1`: `$Steps` (8, 9 i 12 kroków jak w Boundaries), `$stepLedger`, `$stepResults`, `$stepsBegun` (w `check-update` także `$stepsNotApplicable`), `Save-StepResult` po każdym `Complete-Step` (przed `throw`), `[void]$stepsBegun.Add('<krok>')` na początku bloku kroku, `$stepResults['0'] = 'PASS'` po rekordzie kroku 0, `Write-RunSteps` raz po `finally`, `Stop-CouldNotRun -StepReason` (`lock`, `busy`, w `check-hotfix-driver` port 9232 zajęty `busy`; brak Edge i port w `apps.json` użytkownika bez powodu), `Assert-Case` na `Write-CaseResult` z jednym ledgerem, `.DESCRIPTION` z akapitem „Steps (AD-22)” i zdaniem o liniach `CASE`. Nagłówek `check-hotfix-driver` ma numerację kodu (kroki 1 i 2 rozdzielone, krok 5 łączy fakty przed i hotfix); nagłówek `check-update` ma krok `S`.
- Przypadki `steps:` w procesie: pomocnik `Get-RunStepLines` (fakty → linie przez `& { ... } 6>&1`) i `Assert-StepLines` (kolejność `$Steps`, `Get-StepLineProblems -Steps $Steps` bez problemów). Przypadek dziecka: `held foreground.lock` i `steps: held foreground.lock`, strażnik `Get-ForegroundLockState -OwnerPid 0` = `held`, folder `<LocalApplicationData>\Temp\ms-check-<install|hotfix|update>-selftest-lock-<guid>` usuwany w `finally`.
- Pułapka (naprawiona w trakcie): nazwa zmiennej w PowerShellu nie rozróżnia wielkości liter, więc lokalne `$begun` przesłaniało parametr `$Begun` pomocnika; pomocnik używa `$begunSet`.
- `tools/coverage-map.json`: 29 pozycji z tabeli Design Notes (24 `live-only`, 5 `gap` z `owner` `epic-luki-mapy`); `run` `check-update.ps1 -GitHub`. Skrypt wstawiający czytał tabelę z tego planu, więc tekst `reason` jest dokładnie ten z planu.
- Bez zmian: `tools/run-gates.ps1`, moduł, schemat mapy, `check-checks-module.ps1`, `test-coverage-map.ps1`, `install.ps1`, `package.ps1`, `deferred-work.md`. Bez nowego wpisu DW. Żywy bieg, aplikacja i Edge nie uruchomione (live checks off).

## Plan Change Log

## Review Triage Log

### 2026-12-04 - Review pass
- verdicts: 26 findings - high 0, medium 5, low 18, false 3, maybe-false 0
- findings:
  - `[low]` `[patch]` Blind Hunter: the log paths in the run record of the plan were mangled (a control character in place of the backslash and the 3) - fixed in the evidence text of the plan; the paths now read `%TEMP%` + `\mediastation-briefs\3.11-dev-gate.log` and `3.11-dev-test-1.log`. This corrects the record, not the spec.
  - `[low]` `[patch]` Blind Hunter: the plan file was stale (open checkboxes, Auto Run Result of the plan stage, status) - the checkboxes are ticked, Auto Run Result has the dev result, status is `built`. The "dev:" numbers in the table of Design Notes are the values that the plan asked the dev stage to fill.
  - `[medium]` `[defer]` Blind Hunter: the wiring of the live run is checked by a script outside the repo - same root as the verification-gap finding 1; see `deferred` item 1 (the one-off AST check ran, log `3.11-dev-wiring.log`).
  - `[low]` `[reject]` Blind Hunter: Save-StepResult copies the rule of Complete-Step - the plan prescribes the same rule ("ta sama regula") and the module stays unchanged (Never); a shared result would add a parameter to the module.
  - `[medium]` `[defer]` Blind Hunter: the busy, no-reason and `-GitHub` lock paths of Stop-CouldNotRun are not run - same root as the verification-gap finding 2 (DW-431); see `deferred` item 1.
  - `[low]` `[defer]` Blind Hunter: a throw between the preflight and the step 0 record ends the run with no STEP lines - the Never list forbids moving instructions; see `deferred` item 2.
  - `[low]` `[reject]` Blind Hunter: Write-RunSteps after the finally block is not guarded - it throws only on a code error (a bad reason or a repeated id), which the self-test cases would show; a guard adds a branch.
  - `[low]` `[reject]` Blind Hunter: the parameter name -Begun can shadow a local - the local was renamed with a comment; only the test helper is concerned and it works.
  - `[low]` `[reject]` Blind Hunter: the detail of Assert-StepLines says "before the VERDICT line True" in in-process cases - cosmetic text of a failure that does not happen now.
  - `[low]` `[reject]` Blind Hunter: about 60 lines are copied three times - the plan and the Never list keep the module and the gate files unchanged; the copies follow the pattern of 3.8 to 3.10.
  - `[low]` `[reject]` Blind Hunter: the AC 7 time budget was missed - AC 7 says a larger value is written for the Epic Lead and is not a failure; the plan records +43.8 s and the likely causes.
  - `[low]` `[reject]` Blind Hunter: package builds as `live-only` instead of `gap` - the table of Design Notes is the decision (dotnet publish for minutes, no test runs package.ps1); a change would edit the spec.
  - `[false]` `[reject]` Blind Hunter: map reasons name test classes that were not shown to exist - all 18 named classes were found with `class <name>` in tests or src (check run in the review).
  - `[low]` `[patch]` Blind Hunter: the code comment of step 1 of check-hotfix-driver still said "Package and install" - split into "1. Package" and "2. Install" comments; no executable change (commit a97e16a).
  - `[low]` `[reject]` Blind Hunter: some new sentences are long for ASD-STE100 - cosmetic; the sentences name one rule each in a comment block.
  - `[low]` `[reject]` Edge Case Hunter: a throw between the Save-StepResult of one step and the begun mark of the next leaves that step PASS and VERDICT FAIL - the statements between steps are Wait-For and Remove-Item with SilentlyContinue; a fix adds a state to the catch.
  - `[low]` `[defer]` Edge Case Hunter: unprotected statements after the lock check and in finally can end the run with no STEP lines - same root as the Blind Hunter finding; `deferred` item 2.
  - `[low]` `[reject]` Edge Case Hunter: the child has no time limit - the child stops at the lock (the held guard runs first) and the lock exit takes about 1 to 3 s; a time limit adds a branch.
  - `[low]` `[reject]` Edge Case Hunter: -StepReason has no ValidateSet - Write-StepResult already rejects a reason that is not on the list of the module.
  - `[low]` `[patch]` Edge Case Hunter: the detail of the case `held foreground.lock` differed from the plan text when the lock is not held - the case now uses `the lock file is not held; the child was not started` in that branch (commit a97e16a).
  - `[low]` `[patch]` Edge Case Hunter: the plan log paths were wrong - same fix as the first Blind Hunter row.
  - `[medium]` `[defer]` Verification Gap: the wiring of the live run is not pinned by a gate test - `deferred` item 1 (DW-431, 3.22; intent fixes the case counts).
  - `[medium]` `[defer]` Verification Gap: the -StepReason mapping at the call sites is untested except `lock` - `deferred` item 1; the AST log shows the mapping is as designed.
  - `[medium]` `[defer]` Intent Alignment: the live STEP output is not exercised by any run - live checks are off; the same root as the verification-gap findings; `deferred` item 1.
  - `[false]` `[reject]` Intent Alignment: the header is not an independent source of the step list - the ticket asks for the list of the header and the names in `$Steps`; the table in Design Notes maps each header step to its code step, and the header was changed only where the plan says.
  - `[false]` `[reject]` Intent Alignment: step 0 reasons are two of three (`no-session` is never emitted) - the plan decides that none of these checks uses a session, and the ticket text names `no-session` as one possible reason.


## Design Notes

**Decyzje (2026-12-04 (auto), Plan 3.11, ran on ALDER):**
- Kroki to wywołania `Complete-Step` kodu, bo ich nazwy są już w `steps.jsonl` dowodów; krok `0` (preflight) jest krokiem, jak mówi opis ticketu. Podkroków nie ma. W `check-hotfix-driver` nagłówek numeruje inaczej niż kod (nagłówek 1 = kod `1` i `2`; nagłówek 2 = kod `3`; nagłówek 3 = kod `4`; nagłówek 4 i 5 = kod `5`); nagłówek dostaje numerację kodu, bez zmiany treści. W `check-update` kod ma krok `S` (żądania serwera), którego nagłówek nie numeruje; nagłówek dostaje linię `S.` z dzisiejszym zdaniem o żądaniach i liczbami z kodu (1159–1166).
- Linie na końcu biegu z faktów (wzór 3.10): problem z `finally` daje `FAIL` kroku sprzątania, bo sprzątanie to krok z nagłówka (wzór kroku `10` z 3.9). Reguła „rozpoczęty bez wyniku → `FAIL`” obejmuje `throw` przed `Complete-Step` (np. `check-hotfix-driver` 461, `Start-StandInServer`, `Invoke-Run`). `throw` po `Complete-Step` (np. „no package”) zostawia wynik kroku, a dalsze kroki są `COULD-NOT-RUN`.
- Krok `G` bez `-GitHub` to `NOT-APPLICABLE` bez powodu (lista powodów modułu nie ma „not requested”; AD-22 dopuszcza brak powodu), także na wyjściu `could not run`. Z `-GitHub` krok `G` jest zwykłym krokiem.
- Powody preflightu: `lock` i `busy` z listy modułu. `no-session` z opisu ticketu w tych checkach nie występuje: żaden nie używa sesji Netflixa. Brak Edge i port w `apps.json` użytkownika to `COULD-NOT-RUN` bez powodu (lista nie ma pasującego powodu).
- Przypadek dziecka na zajętym locku jest tani i deterministyczny: lock to pierwszy krok preflightu, a przed nim bieg nic nie tworzy. Sprawdzone w etapie planu w procesie (bez uruchomienia checku): lock z żywym obcym PID-em daje `held` i `foreground.lock still held after 0 minutes` w ok. 35 ms w obu edycjach (`%TEMP%\mediastation-briefs\3.11-lock-probe.ps1`). Strażnik `held` przed startem dziecka nie dopuszcza biegu dalej niż lock, gdyby reguła locku się zmieniła. Ścieżka `busy` (mutex) zostaje w procesie: dziecko z trzymanym mutexem aplikacji mogłoby odrzucić prawdziwy start MediaStation na tej maszynie. To pokrywa ścieżkę `lock` z DW-431 dla tych trzech checków; DW-431 zostaje otwarty (inne checki, szew `-Io`).
- Instrukcje przed `try` i niechronione instrukcje w `finally` mogą rzucić i zakończyć bieg bez linii `STEP` (ten sam kształt co 3.8–3.10; Never zabrania przenoszenia). Bez nowego wpisu DW.
- Status pozycji (przegląd testów przez subagenta Explore, tylko odczyt; reguła z 3.8–3.10): `covered` tylko wtedy, gdy test bez pulpitu sprawdza całą obserwację kroku: tu żaden (prawdziwy Harmonogram zadań, drzewo procesów, WebView2, Edge, sieć). `gap`, gdy dla odrębnego przypadku zachowania produktu brakuje testu bez pulpitu na każdym poziomie, a taki test może go sprawdzić: dobra instalacja `install.ps1` (pliki), druga instalacja i instalacja bez `-DataRoot`, dziecko po zabitym supervisorze. Kroki instalacji w `check-hotfix-driver` i `check-update` to ten sam przypadek co `check-install#2`, więc też `gap`. Brak `needsPerson`. Właściciel luk: `epic-luki-mapy`.
- `run` pozycji: `tools/check-install.ps1`, `tools/check-hotfix-driver.ps1`, `tools/check-update.ps1 -GitHub` (jeden bieg z wszystkimi krokami, AD-22: „każdy check biegnie najwyżej raz na bieg”).
- Czas bramki: trzy dzieci na edycję (każde ok. 1–3 s: import modułu i preflight) i przypadki w procesie (milisekundy).

**Kroki: nagłówek ↔ `$Steps` ↔ nazwa `Complete-Step`** (dowód z `verify`):

| Check | Krok w nagłówku (dziś) | `$Steps` | `Complete-Step -Name` / rekord |
|---|---|---|---|
| `check-install` | 0 Preflight | `0` | rekord `0 preflight` |
| | 1 package | `1` | `1 package` |
| | 2 install | `2` | `2 install` |
| | 3 second install | `3` | `3 reinstall` |
| | 4 Run A | `4` | `4 run A (home screen)` |
| | 5 Run B | `5` | `5 run B (mutex held)` |
| | 6 Run C | `6` | `6 run C (supervisor killed)` |
| | 7 finally | `7` | `7 cleanup` |
| `check-hotfix-driver` | 0 Preflight | `0` | rekord `0 preflight` |
| | 1 package, install | `1`, `2` | `1 package`, `2 install` |
| | 2 config, tile, browser, interceptor | `3` | `3 tile and browser` |
| | 3 task, adoption, pageHello | `4` | `4 first start (old driver)` |
| | 4 facts before; 5 hotfix | `5` | `5 hotfix of page\` |
| | 6 Restart | `6` | `6 Restart from the AppMenu` |
| | 7 score | `7` | `7 hotfix in place (log and facts)` |
| | 8 finally | `8` | `8 cleanup` |
| `check-update` | 0, 1, 2, 3 | `0`..`3` | rekord `0 preflight`, `1 packages`, `2 install`, `3 server` |
| | A, B, C, R | `A`, `B`, `C`, `R` | `A run A (one OK under a supervisor)`, `B run B (wrong sum, retry)`, `C run C (same version)`, `R run R (rejected version)` |
| | (brak; zdanie o żądaniach) | `S` | `S requests of the server` |
| | D, G, Z | `D`, `G`, `Z` | `D run D (no network)`, `G run G (public API)` (rekord `G run G` `notApplicable` bez `-GitHub`), `Z cleanup` |

**Pozycje mapy** (`reason` dokładnie ten tekst, ASCII; `owner` tylko przy `gap`):

| id | status | `reason` |
|---|---|---|
| `check-install#0` | live-only | the real state of the machine before the run (foreground.lock, the instance mutex, a running MediaStation.exe); the self-test checks Get-PreflightReason on artificial process lists |
| `check-install#1` | live-only | builds the package with tools/package.ps1 (dotnet publish, minutes) and reads the ProductVersion of the published exe; no test runs package.ps1, ReleaseWorkflowTests reads only its text |
| `check-install#2` | gap (`epic-luki-mapy`) | no test runs a good tools/install.ps1 (the version folder, install.json with dataRoot, the four data folders in the data root and none in the version folder); InstallFileReaderTests and DataRootResolutionTests read install.json on fakes and the self-test runs install.ps1 only on bad packages; a test with a small zip and a stand-in for the task registration can check the files, the shape of the task needs the real Task Scheduler |
| `check-install#3` | gap (`epic-luki-mapy`) | no test runs tools/install.ps1 twice on one version (already installed, the exe kept) or without -DataRoot (install.json without dataRoot, the folders in the default data root); a test with a small zip and a stand-in for the task registration can check it |
| `check-install#4` | live-only | the real task starts the real supervisor and its one child, the WebView2 home screen, the window close and LastTaskResult 0; SupervisorRunTests, SuperviseStartInfoTests, SuperviseModeSourceTests and ShellBridgeTests check the child start, the exit code and the first snapshot on fakes |
| `check-install#5` | live-only | the real instance mutex held by another process, the real child that exits 3 and the task result 3; StartDecisionTests, SingleInstanceTests and SupervisorRunTests check the rejection and the passed-on code on fakes |
| `check-install#6` | gap (`epic-luki-mapy`) | no test kills a supervisor and sees its child live on with no restart (SuperviseStartInfoTests checks only that Kill ends the child); a test with real processes without a window can show it |
| `check-install#7` | live-only | the real task, processes and folders of this run and the log and config of the user after it; the self-test checks Get-ProcessesUnder and Get-UserLogStartProblems on artificial data |
| `check-hotfix-driver#0` | live-only | the real state of the machine before the run (foreground.lock, the instance mutex, a running MediaStation.exe, Edge, port 9232 and the cdpPorts of the user); the self-test checks Get-PreflightReason on artificial process lists |
| `check-hotfix-driver#1` | live-only | builds the package with tools/package.ps1 (dotnet publish, minutes); no test runs package.ps1, ReleaseWorkflowTests reads only its text |
| `check-hotfix-driver#2` | gap (`epic-luki-mapy`) | the same tools/install.ps1 run with -DataRoot as check-install#2: no test runs a good install (the version folder, install.json, the data folders); the shape of the task needs the real Task Scheduler |
| `check-hotfix-driver#3` | live-only | the own tile, driver manifest, Edge on port 9232 and fetch interceptor of the check in the real version folder; the self-test checks that the check shares no appId or port with the apps of the user |
| `check-hotfix-driver#4` | live-only | a real Edge adopted by the real child, the pageHello of the real page runtime and the tile in background; BrowserHostTests check the adoption, the hello and the ready session on a fake transport |
| `check-hotfix-driver#5` | live-only | the write of the page runtime and the driver manifest in the real version folder; BrowserHostTests check that changed files on disk reach the next start without a rebuild |
| `check-hotfix-driver#6` | live-only | a real long OK and OK in the AppMenu through the hook give background>stopping with cause RestartApp; the AppMenu tests in focus.test.ts and OrchestratorCloseTests check the menu and the restart decision on fakes |
| `check-hotfix-driver#7` | live-only | the hello of the hotfixed runtime in a real Edge within 60 s and the same real supervisor, child and exe after the restart; BrowserHostTests check that the new manifest version reaches cdpConnected and that a restart brings a new root on a fake transport |
| `check-hotfix-driver#8` | live-only | the real task, processes and folders of this run, the certificate stores, the Edge policies and the log and config of the user after it; no test reads them |
| `check-update#0` | live-only | the real state of the machine before the run (foreground.lock, the instance mutex, a running MediaStation.exe); the self-test checks Get-PreflightReason on artificial process lists |
| `check-update#1` | live-only | builds two packages with tools/package.ps1 (dotnet publish, minutes) with their .sha256 files; no test runs package.ps1, UpdateLogicTests read a .sha256 file |
| `check-update#2` | gap (`epic-luki-mapy`) | the same tools/install.ps1 run with -DataRoot as check-install#2: no test runs a good install, and the Updater needs the install.json that it writes |
| `check-update#3` | live-only | the stand-in server of the check on a real loopback port, reached by the real exe through MEDIASTATION_UPDATE_API; UpdaterSetupTests and UpdateLogicTests check the loopback override and the offer from it |
| `check-update#A` | live-only | one real OK through the hook on the WebView2 update button, the real handoff of the supervisor to N+1 and the repointed task; UpdaterTests, OrchestratorUpdateTests, ApplyUpdateExecutorTests, SupervisorRunTests, SupervisorHandoffTests and the shell tests of the update button check each part on fakes |
| `check-update#B` | live-only | the error state of the real WebView2 button and a real process alive after two failures; UpdaterTests and OrchestratorUpdateTests check the checksum mismatch, the clean staging and the retry, updateButton.test.ts the error view |
| `check-update#C` | live-only | the real exe on the same version and the WebView2 home screen with no button; UpdaterTests check that the same or an older release posts nothing, Header.test.tsx the header with no offer |
| `check-update#R` | live-only | the real exe with a real rejected-versions.json and the stand-in; UpdaterTests and UpdateLogicTests check that a rejected version is not offered |
| `check-update#S` | live-only | the requests that the real exes of runs A to R made to the stand-in, with the User-Agent of N+1 as the proof that the new version ran; HttpUpdateTransportTests check the headers and no Authorization on a loopback listener |
| `check-update#D` | live-only | the real exe with the stand-in stopped and the process alive 10 s after updateCheckFailed; UpdaterTests and HttpUpdateTransportTests check the network error as a warning |
| `check-update#G` | live-only | one real read-only request to the public GitHub API of the default repo (best effort, -GitHub); UpdaterSetupTests and UpdateLogicTests check that an installed build uses the GitHub endpoint |
| `check-update#Z` | live-only | the real task, server, processes and folders of this run and the log and config of the user after it; the self-test checks Get-UserLogStartProblems on artificial data |

Razem 24 `live-only` i 5 `gap`. Mapa po zmianie: 104 pozycje, `MAP covered=2 live-only=89 gap=13`.

**Liczby kroków i przypadków** (przed: biegi planu na `728c1aa`, logi `3.11-plan-test-1..6.log`; „po” wypełnia dev z faktycznych biegów):

| Check | Kroki przed | Kroki po (plan) | Przypadki przed (5.1 i 7) | Przypadki po (plan) |
|---|---|---|---|---|
| `check-install` | 0 (bez `$Steps`; nagłówek 0–7) | 8 (dev: 8) | 44 (`PASS <przypadek>`), 0 `CASE` | 53 (`CASE PASS`; dev: 53 w 5.1 i w pwsh) |
| `check-hotfix-driver` | 0 (bez `$Steps`; nagłówek 0–8, inna numeracja niż kod) | 9 (dev: 9) | 41, 0 `CASE` | 50 (dev: 50 w obu) |
| `check-update` | 0 (bez `$Steps`; nagłówek 0–3, A–D, G, Z bez `S`) | 12 (dev: 12) | 84, 0 `CASE` | 94 (dev: 94 w obu) |

## Verification

**Commands:** (każde z kodem wyjścia i commitem w planie; logi w `%TEMP%\mediastation-briefs\`, pełne wyjście każdego biegu testów do `3.11-dev-test-<k>.log`, każdy czerwony test w planie)
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/<check>.ps1 -SelfTest` i `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/<check>.ps1 -SelfTest` dla `check-install`, `check-hotfix-driver`, `check-update` -- expected: AC 1 (liczyć linie `CASE PASS`, `CASE FAIL`, `PASS `, `FAIL `, `STEP `).
- Polecenie AST (`%TEMP%\mediastation-briefs\3.11-ast-steps.ps1`, zapisane przez etap planu): `pwsh -NoProfile -File $env:TEMP\mediastation-briefs\3.11-ast-steps.ps1 -Files tools/check-install.ps1,tools/check-hotfix-driver.ps1,tools/check-update.ps1`, to samo w `powershell -NoProfile -ExecutionPolicy Bypass`, i przypadek ujemny `... -Files tools/check-update.ps1 -Replace "Write-StepResult -Id 'Z'" -With "Write-StepResult -Id 'x'"` -- expected: AC 2.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: AC 3.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -SelfTest` i to samo w `pwsh` -- expected: AC 4.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.11-dev *> $env:TEMP\mediastation-briefs\3.11-dev-gate.log` -- raz, po ostatnim commicie kodu; świeży `-Ref` (folder `<ref>-gate` nie istnieje przed biegiem, DW-421; inaczej `3.11-dev-2`); `FAIL gate-mutex` to could-not-run: powtórzyć raz z nowym `-Ref`. Krok `dotnet-test` bramki to jedyny bieg `dotnet test --filter "Category!=Desktop"` tego stanu kodu (linia `DOTNET`); osobnego biegu nie ma -- expected: AC 5 i AC 7.
- Po bramce, w pwsh: `$inv = "$env:TEMP\mediastation-briefs\3.11-dev-gate\inventory"; $t = Join-Path $env:TEMP ('3.11-map-' + [guid]::NewGuid().ToString('N')); New-Item -ItemType Directory $t | Out-Null; $src = Get-Content tools/coverage-map.json -Raw; $a = $src | ConvertFrom-Json; $a.items = @($a.items | Where-Object { $_.id -cne 'check-install#6' }); [IO.File]::WriteAllText("$t\a.json", ($a | ConvertTo-Json -Depth 10)); $b = $src | ConvertFrom-Json; $b.items = @($b.items) + @([pscustomobject]@{ id = 'check-update#T'; status = 'live-only'; reason = 'x'; run = 'tools/check-update.ps1' }); [IO.File]::WriteAllText("$t\b.json", ($b | ConvertTo-Json -Depth 10)); $d = $src | ConvertFrom-Json; ($d.items | Where-Object { $_.id -ceq 'check-hotfix-driver#2' }).PSObject.Properties.Remove('owner'); [IO.File]::WriteAllText("$t\d.json", ($d | ConvertTo-Json -Depth 10)); Copy-Item tools/coverage-map.json "$t\c.json"; foreach ($f in 'a','b','d','c') { pwsh -NoProfile -File tools/test-coverage-map.ps1 -MapPath "$t\$f.json" -InventoryDir $inv; "exit $f=$LASTEXITCODE" }; Remove-Item $t -Recurse -Force` -- expected: AC 6 (`a`, `b`, `d` exit 1 z jedną linią `FAIL` o tym id i `MAPTEST FAIL: 1 problems`; `c` exit 0 i `MAPTEST PASS`).
- `Get-Content "$env:TEMP\mediastation-briefs\3.11-dev-gate\inventory\cases.jsonl" | ConvertFrom-Json | Where-Object { $_.check -in 'check-install','check-hotfix-driver','check-update' } | Group-Object check, edition, result | Select-Object Name, Count` -- expected: 53, 50 i 94 rekordy `PASS` w każdej edycji, 0 innych.

**Live (not-applicable: live checks off):**
- Pełny żywy bieg `check-install` (8 linii `STEP` przed `Evidence:`; `FAIL` kroku sprzątania przy jego problemie; `COULD-NOT-RUN` po `run aborted`; `COULD-NOT-RUN busy` przy trzymanym mutexie): `not-applicable`, powód `live checks off`.
- Pełny żywy bieg `check-hotfix-driver` (9 linii `STEP`; `COULD-NOT-RUN busy` przy zajętym porcie 9232): `not-applicable`, powód `live checks off`.
- Pełny żywy bieg `check-update` z `-GitHub` i bez niego (12 linii `STEP`; `G NOT-APPLICABLE` bez `-GitHub`): `not-applicable`, powód `live checks off`.

**Record of the runs (plan stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, na `728c1aa618ecb101e3b435233f8c252de7aa773b`):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor 728c1aa618ecb101e3b435233f8c252de7aa773b HEAD` | 0 | worktree na bazie |
| `powershell -NoProfile -Command "$env:COMPUTERNAME; ..."` | 0 | `ALDER`, `B760 Pro RS/D4`, `B760 Pro RS/D4` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1 -SelfTest` (`3.11-plan-test-1.log`) | 0 | 44 × `PASS <przypadek>`, 0 `FAIL`, 0 `CASE`, 0 `STEP`, `SELFTEST PASS: 44 cases`; czerwonych brak |
| `pwsh ... tools/check-install.ps1 -SelfTest` (`3.11-plan-test-2.log`) | 0 | jw. |
| `powershell ... tools/check-hotfix-driver.ps1 -SelfTest` (`3.11-plan-test-3.log`) | 0 | 41 × `PASS`, 0 `FAIL`, 0 `CASE`, `SELFTEST PASS: 41 cases`; czerwonych brak |
| `pwsh ... tools/check-hotfix-driver.ps1 -SelfTest` (`3.11-plan-test-4.log`) | 0 | jw. |
| `powershell ... tools/check-update.ps1 -SelfTest` (`3.11-plan-test-5.log`) | 0 | 84 × `PASS`, 0 `FAIL`, 0 `CASE`, `SELFTEST PASS: 84 cases`; czerwonych brak |
| `pwsh ... tools/check-update.ps1 -SelfTest` (`3.11-plan-test-6.log`) | 0 | jw. Nazwy przypadków w każdym logu bez powtórzeń (ledger `Write-CaseResult` ich nie odrzuci) |
| `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.11-ast-steps.ps1 -Files <trzy checki>` | 1 | `declarations=0` w każdym (stan przed zmianą), `ASTSTEPS FAIL: 3 file(s)` |
| `powershell ... 3.11-lock-probe.ps1` i `pwsh ... 3.11-lock-probe.ps1` (moduł w procesie; lock z PID-em rodzica) | 0, 0 | `state=held`, `reason='foreground.lock still held after 0 minutes'`, 38 ms i 32 ms |

**Record of the runs (dev stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home; commit `3b2884b224c954d84f9ac60cae73c8c523cc0265` dla wszystkich poniżej; pierwsze biegi self-testów poszły na tym samym kodzie przed commitem, bo między biegiem a commitem nie zmieniono pliku):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1 -SelfTest` (`3.11-dev-selftest-install-powershell.log`) | 0 | 53 × `CASE PASS`, 0 `CASE FAIL`, 0 linii `PASS `/`FAIL `, 0 `STEP`, 0 powtórzonych nazw; `SELFTEST PASS: 53 cases`. (Pierwszy bieg: 1 `CASE FAIL steps: run aborted in step 5` przez błąd pomocnika testu, patrz Implementation Notes; naprawiony przed commitem.) |
| `pwsh ... tools/check-install.ps1 -SelfTest` (`3.11-dev-selftest-install-pwsh.log`) | 0 | jw., 53 |
| `powershell ... tools/check-hotfix-driver.ps1 -SelfTest` i `pwsh ...` (`3.11-dev-selftest-hotfix-*.log`) | 0, 0 | 50 × `CASE PASS`, 0 `CASE FAIL`, 0 `PASS `/`FAIL `, `SELFTEST PASS: 50 cases` |
| `powershell ... tools/check-update.ps1 -SelfTest` i `pwsh ...` (`3.11-dev-selftest-update-*.log`) | 0, 0 | 94 × `CASE PASS`, 0 `CASE FAIL`, 0 `PASS `/`FAIL `, `SELFTEST PASS: 94 cases` |
| `pwsh -NoProfile -File 3.11-ast-steps.ps1 -Files <trzy checki>` i to samo w `powershell -NoProfile -ExecutionPolicy Bypass` | 0, 0 | `declarations=1`, kroki jak w Boundaries, `missing=[]`, `ASTSTEPS PASS` |
| `pwsh ... 3.11-ast-steps.ps1 -Files tools/check-update.ps1 -Replace "Write-StepResult -Id 'Z'" -With "Write-StepResult -Id 'x'"` | 1 | `missing=[Z]`, `ASTSTEPS FAIL: 1 file(s)` |
| `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` (`3.11-dev-module-pwsh.log`) i `powershell -NoProfile -ExecutionPolicy Bypass -File ...` (`3.11-dev-module-51.log`) | 0, 0 | `All module cases passed.`, `NODESKTOP excluded=15` |
| `powershell ... tools/test-coverage-map.ps1 -SelfTest` i `pwsh ...` | 0, 0 | `SELFTEST PASS: 86 cases` |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.11-dev *> %TEMP%\mediastation-briefs\3.11-dev-gate.log` (raz; start na `3b2884b`) | 0 | `GATE PASS`. `DOTNET passed=6084 failed=0 skipped=0 desktopExcluded=110` (`dotnet test --filter "Category!=Desktop"`, krok `dotnet-test` bramki; jej pełne wyjście: `%TEMP%\mediastation-briefs\3.11-dev-test-1.log`, kopia `3.11-dev-gate\dotnet-test.log`; czerwonych testów brak). `RUNNER dotnet passed=3661`, `vitest passed=2452`, `node passed=44`, `selftest passed=954 failed=0 skipped=0`, `check passed=1212 failed=0 skipped=30`, `CHECKS runs=14 failed=0 desktopExcluded=30`: jak w `3.10-merge-gate.log` poza `selftest` (560 → 954 = 560 + 2 × (53 + 50 + 94)). `MAP covered=2 live-only=89 gap=13`. |
| polecenie z kopiami mapy (AC 6), pwsh, inwentarz `3.11-dev-gate\inventory` | `a` 1, `b` 1, `d` 1, `c` 0 | `a`: `FAIL check-install#6: the step has no item in the map`; `b`: `FAIL check-update#T: the item has no step in a $Steps declaration`; `d`: `FAIL check-hotfix-driver#2: a gap item needs an owner`; każdy `MAPTEST FAIL: 1 problems`; `c`: `MAPTEST PASS` |
| `Get-Content ...\inventory\cases.jsonl | ... | Group-Object check, edition, result` | 0 | `check-install` 53 `PASS` w `5.1` i w `7`; `check-hotfix-driver` 50 i 50; `check-update` 94 i 94; 0 innych wyników, 0 innych checków tych trzech |

**Czas bramki (AC 7):** `selftests` 534,6 s wobec 490,8 s w `3.10-merge-gate.log`: +43,8 s, więcej niż ok. 20 s z planu. Powód: trzy dzieci na edycję (każde importuje moduł i staje na locku, ok. 1–3 s) plus 2 × 197 przypadków więcej; część różnicy to szum maszyny (`dotnet-test` tego samego stanu: 434,0 s wobec 318,3 s w 3.10, a ten krok nie zmienił się). Do wiadomości Epic Leada, nie porażka ticketu (zgodnie z AC 7). Pozostałe kroki: `check-watch-keys-prompt` 120,9 s i 112,8 s, reszta bez zmian rzędu wielkości.

Etap planu nie uruchomił `dotnet test`, bramki ani żadnego checku poza `-SelfTest`. Liczby bazowe bramki pochodzą z `3.10-merge-gate.log` (`RUNNER selftest passed=560`, `MAP covered=2 live-only=65 gap=8`, `selftests` 490,8 s, `GATE PASS`). Przegląd testów pokrywających kroki zrobił subagent Explore (tylko odczyt); wynik jest w Design Notes (statusy i powody pozycji).

## Auto Run Result
Status: built. Etap dev (bmad-build-auto, `3.11 full`), 2026-12-04, ran on ALDER (B760 Pro RS/D4, Windows 11 Home). Baza `728c1aa618ecb101e3b435233f8c252de7aa773b`. Commity: `3b2884b224c954d84f9ac60cae73c8c523cc0265` (kod i mapa), `a97e16a11cb937d5505b7312ccf5955a206ec57b` (poprawki z przeglądu: komentarze i tekst szczegółu przypadku).

Zmiana: trzy żywe checki (`check-install`, `check-hotfix-driver`, `check-update`) mają `$Steps` (8, 9, 12 kroków), `Write-RunSteps`, linie `STEP`, `Write-CaseResult` w self-testach, po 9, 9 i 10 nowych przypadków (53, 50, 94 linii `CASE PASS`) i 29 pozycji w `tools/coverage-map.json` (24 `live-only`, 5 `gap`).

Przegląd (thorough, cztery soczewki): 26 uwag - high 0, medium 5, low 18, false 3. Naniesiono 5 poprawek (low): ścieżki logów w dowodach planu, stan pliku planu, komentarz numeracji kroków w `check-hotfix-driver`, tekst szczegółu przypadku `held foreground.lock` (kod: komentarze i tekst błędu, bez zmiany wykonywalnej ścieżki PASS). Odroczone: 2 pozycje w `deferred` (okablowanie biegu na żywo i powody `-StepReason` bez testu w repo - DW-431 i 3.22, w tym jedno sprawdzenie AST wykonane w dev: `3.11-dev-wiring.log`; wyjątki przed krokiem 0 i w `finally` - ten sam kształt co 3.8-3.10). Odrzucone: 16 z zapisanym powodem w Review Triage Log. `followup_review_recommended`: false (5 poprawek low, brak high, brak medium).

Weryfikacja: self-testy trzech checków w 5.1 i w pwsh po kodzie (53, 50, 94, 0 `CASE FAIL`), po poprawkach z przeglądu uruchomione jeszcze raz w obu edycjach (te same liczby); polecenie AST i przypadek ujemny; `check-checks-module.ps1 -NoDesktop` w obu edycjach; `test-coverage-map.ps1 -SelfTest` w obu (86); bramka raz na `3b2884b`: `GATE PASS`, `DOTNET failed=0 skipped=0`, `RUNNER selftest passed=954`, `MAP covered=2 live-only=89 gap=13`; kopie mapy (AC 6) i `cases.jsonl` (53, 50, 94 w `5.1` i w `7`). Bramka nie biegła po commicie `a97e16a` (zmiana: dwa komentarze i tekst szczegółu przypadku; ścieżka PASS bez zmian); jej uruchomi Epic Lead przy scaleniu. Żywe pozycje: `not-applicable`, powód `live checks off`.

Czas bramki (AC 7): `selftests` 534,6 s wobec 490,8 s w `3.10-merge-gate.log` (+43,8 s, więcej niż ok. 20 s): do wiadomości Epic Leada, nie porażka. Szum maszyny: `dotnet-test` tego stanu 434,0 s wobec 318,3 s.

Ryzyka: patrz `deferred`. Pełne wyjście biegu testów: `%TEMP%` + `\mediastation-briefs\3.11-dev-test-1.log` (krok `dotnet-test` bramki; czerwonych brak).

Poprzedni wpis (etap planu):
Status: ready-for-dev. Etap planu (bmad-build-auto, `3.11 full. Halt after planning.`), 2026-12-04, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `728c1aa618ecb101e3b435233f8c252de7aa773b`. Plan przeszedł bramkę READY FOR DEVELOPMENT za pierwszym razem; route `full` (pinned), risk `medium` (z wpisu; przegląd nie pokazał więcej). Warnings: brak.

Decyzje (auto), szczegóły w Design Notes: kroki to wywołania `Complete-Step` kodu z krokiem `0` (preflight): `check-install` `0`–`7`, `check-hotfix-driver` `0`–`8` (nagłówek dostaje numerację kodu), `check-update` `0`–`3`, `A`, `B`, `C`, `R`, `S`, `D`, `G`, `Z` (nagłówek dostaje krok `S`); linie `STEP` drukuje na końcu biegu lokalna funkcja `Write-RunSteps` z wyników `Complete-Step` i kroków rozpoczętych; preflight: `lock` i `busy`, brak Edge i port w `apps.json` użytkownika bez powodu, `no-session` nie występuje; `G` bez `-GitHub` to `NOT-APPLICABLE`; przypadek dziecka na zajętym `foreground.lock` ze strażnikiem `held` (ścieżka `lock` z DW-431 dla tych checków, bez szwu `-Io`); 29 pozycji mapy: 24 `live-only`, 5 `gap` (owner `epic-luki-mapy`: dobra, powtórna i domyślna instalacja `install.ps1`, dziecko po zabitym supervisorze); `run` `check-update` z `-GitHub`. Bez nowego wpisu DW. Dev uruchamia bramkę raz (jej krok `dotnet-test` to jedyny bieg `dotnet test` tego stanu kodu). Etap nie uruchomił `dotnet test`, bramki ani żywego checku.
