---
title: 'Kroki i mapa: check-audio-tiles (bez $ExcludedSteps)'
type: feature
ticket: 14
created: '2026-12-04'
status: built
baseline_revision: '88d4e630214396544884baf7de7d2d9bbacf3aff'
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
      Okablowanie krokow (Start-PassPart, Complete-PassPart, Save-StepResult, petla przejsc) nie ma testu w repo: self-test sprawdza tylko Get-PassStepResult i Write-RunSteps na sztucznych faktach.
    evidence: |-
      Funkcje zyja po bloku `if ($SelfTest)`, a zywy bieg jest wylaczony (live checks off). Bez szwu `-Io` (DW-431) nie da sie ich uruchomic na falszywych faktach. Dev sprawdzil okablowanie raz skryptem AST (`3.14-wiring.ps1`, `3.14-dev-wiring.log`). To znany przeniesiony dlug (brief: DW-431 nie do naprawy w 3.14).
    location: >-
      tools/check-audio-tiles.ps1 (Start-PassPart, Complete-PassPart, Save-StepResult)
    severity: medium (known: DW-431)
---

<intent-contract>

## Intent

**Problem:** `tools/check-audio-tiles.ps1` nie deklaruje `$Steps` i nie drukuje linii `STEP`, jego self-test drukuje stary format `PASS <przypadek>`, a check ma jeszcze własną listę wykluczeń `$ExcludedSteps = @()`. Bramka nie ma więc jego przypadków w inwentarzu, mapa nie ma pozycji jego kroków, a wykluczenie ma dwóch właścicieli (AD-22, R1).

**Approach:** Check dostaje literał `$Steps` z 10 częściami, które dziś opisuje nagłówek (Design Notes). Linie `STEP` drukuje na końcu biegu jedna lokalna, czysta funkcja `Write-RunSteps` z faktów biegu (wzór 3.11–3.13); wynik części przełączeń liczy czysta funkcja `Get-PassStepResult` (FAIL, PASS, `NOT-APPLICABLE` z powodem zastępstwa, `COULD-NOT-RUN`). Self-test przechodzi na `Write-CaseResult` i dostaje przypadki `pass step:` i `steps:`. `$ExcludedSteps` znika, `Get-VerdictProblems` dostaje domyślną pustą listę. `tools/coverage-map.json` dostaje 10 pozycji `live-only`.

## Boundaries & Constraints

**Always:**
- Kod, komentarze i wyjście po angielsku, ASD-STE100, tylko ASCII w `.ps1` i w mapie, CRLF i brak BOM jak dziś. Skrypt działa w Windows PowerShell 5.1 i w pwsh 7.
- Kroki (decyzje w Design Notes), literał raz, na najwyższym poziomie, zaraz po `Set-ChecksPSModulePath`: `$Steps = @('install', 'start', 'home', 'moonlight', 'web', 'end', 'K', 'D', 'T', 'isolation')`.
- Obok `$Steps` (najwyższy poziom): `$stepLedger` (HashSet ordinal), `$stepResults` (`Dictionary[string,string]` ordinal), `$stepReasons` (`Dictionary[string,string]` ordinal), `$stepsBegun`, `$stepsFailed`, `$stepsDone` (HashSet ordinal), `$stepOpen = ''`, `$partAt = 0`, `$script:couldNotRunStep = ''` i `$stepsNotApplicable = @(if ($CrashRecovery) { @('start', 'home', 'moonlight', 'web', 'end') } else { @('K', 'D', 'T') })`.
- **`Write-RunSteps -Results -Reasons -Begun -NotApplicable -Reason -Ledger`** (przed `if ($SelfTest)`; jedyne wyjście to linie `STEP`; każdy krok ma jawne `Write-StepResult -Id '<krok>' ...` ze stałym tekstem). Reguła po kolei: krok w `-Results` → ten wynik, z powodem z `-Reasons` tylko przy `NOT-APPLICABLE` i `COULD-NOT-RUN`; krok w `-Begun` bez wyniku → `FAIL`; krok w `-NotApplicable` → `NOT-APPLICABLE` bez powodu; reszta → `COULD-NOT-RUN` z `-Reason`.
- **`Get-PassStepResult -Failed -Done -Netflix -Moonlight -WebOnly`** (czysta, przed `if ($SelfTest)`), zwraca `{ Result; Reason }`: `-Failed` → `FAIL`; inaczej `-not -Done` → `COULD-NOT-RUN` bez powodu; inaczej, gdy tekst strony jest niepusty (`-Netflix`, a bez `-WebOnly` także `-Moonlight`) → `NOT-APPLICABLE` z powodem z `Get-AudioStepReason`; inaczej `PASS`.
- **`Get-AudioStepReason -Netflix -Moonlight`** (czysta): pierwszy pasujący kod, najpierw tekst Netflixa, potem Moonlighta: `the Netflix limit screen is showing` → `limit`; `no Netflix session in profiles\netflix` → `no-session`; `no profiles\netflix to copy` → `no-profile`; `the stream host does not answer on port` → `no-hardware:moonlight-host`; porównanie `StartsWith` ordinal; inny tekst → `''`.
- **Wyniki w żywym biegu** (lokalne funkcje zaraz po `Add-Problems`): `Save-StepResult -Id -Since [-Result 'PASS'] [-Reason '']` (`FAIL`, gdy `$problems.Count -gt $Since`, inaczej `-Result`; `-Reason` zapisany tylko bez `FAIL`); `Start-PassPart -Id` (`Begun`, `$script:stepOpen = $Id`, `$script:partAt = $problems.Count`); `Complete-PassPart -Id` (krok do `$stepsFailed`, gdy `$problems.Count -gt $script:partAt`; krok do `$stepsDone`; `$script:stepOpen = ''`).
- **Okablowanie** (miejsca w Code Map):
  - `install`: `Begun` i `$installAt` przed zewnętrznym `try`; `Save-StepResult -Id 'install' -Since $installAt` po rekordzie `machine` (przed `if ($CrashRecovery)`). Zewnętrzny `catch`: gałąź z `$script:couldNotRun` zapisuje `Save-StepResult -Id 'install' -Since $installAt -Result 'COULD-NOT-RUN' -Reason $script:couldNotRunStep`.
  - `K`, `D`, `T`: wokół każdego wywołania `Invoke-CrashRunK` / `Invoke-CrashRunLastChance`: `Begun`, licznik, wywołanie, `Save-StepResult`.
  - Przejścia: `start` od pierwszej instrukcji `try` przejścia do końca pierwszego `Invoke-Switch`; `home` wokół każdego z dwóch `Invoke-Switch ... -To 'home'`; `moonlight` wokół `Invoke-Switch -From 'home' -To $moonlightId`; `web` wokół `Invoke-Switch -From 'home' -To $webId` razem z blokiem wznowienia Netflixa; `end`: `Start-PassPart -Id 'end'` przed `Add-Problems (Get-SwitchCountProblems ...)`, w `finally` przejścia na początku `if ($script:stepOpen -cne 'end') { Start-PassPart -Id 'end' }` i `Complete-PassPart -Id 'end'` na końcu. `catch` przejścia: w gałęzi `run aborted` po `Problem` krok `$script:stepOpen` (gdy niepusty) idzie do `$stepsFailed`.
  - Po pętli przejść, w bloku `if (-not $CrashRecovery)`: `Start-PassPart -Id 'end'` przed liniami o stand-inie i `Complete-PassPart -Id 'end'` po nich; potem dla `start`, `home`, `moonlight`, `web`, `end` wynik i powód z `Get-PassStepResult` (`-Netflix $netflixNotApplicable -Moonlight $moonlightReason`, `-WebOnly` tylko dla `start`) do `$stepResults` i `$stepReasons`.
  - `isolation`: `Begun` i `$isolationAt` na początku zewnętrznego `finally`, `Save-StepResult -Id 'isolation' -Since $isolationAt` na jego końcu.
  - Jedno wywołanie `Write-RunSteps -Results $stepResults -Reasons $stepReasons -Begun $stepsBegun -NotApplicable $stepsNotApplicable -Reason $script:couldNotRunStep -Ledger $stepLedger` przed pierwszą linią `VERDICT` na końcu (przed `if ($script:couldNotRun.Length -gt 0 ...)`).
- **Wyjścia „could not run” na najwyższym poziomie** (6 bloków: linie 732 i 739 w pętlach `foreach`, 743, 748, 749, 750): przed każdym `Write-Host "VERDICT could not run: ..."` w tym samym bloku `Write-RunSteps -NotApplicable $stepsNotApplicable -Reason <powód> -Ledger $stepLedger`; `exit 2` zostaje własną instrukcją bloku (reguły `lock-required` i `preconditions-could-not-run`). Powody: zajęty lock → `lock`; `$preflight`, „Moonlight is already running”, port 9230/9231 → `busy`; brakujący plik pomocniczy, fixture albo manifest → bez powodu.
- Rzucający `Stop-CouldNotRun` zostaje rzucający: `throw` zostaje własną instrukcją ciała funkcji, ostatnią (reguła `stop-functions`). Dostaje `[string]$StepReason = ''`, zapisany w `$script:couldNotRunStep` przed `throw`. Wywołanie „`$sourceProfile` is in use” dostaje `-StepReason 'busy'`; inne bez powodu.
- `$ExcludedSteps` i jego komentarz znikają. `Get-VerdictProblems` ma `[string[]]$Excluded = @()`, komentarz mówi, że mapa jest jedynym właścicielem znanego czerwonego kroku (AD-22), a wywołanie na końcu to `Get-VerdictProblems -Problems @($problems)`. Tekst `ExcludedSteps` nie występuje w pliku (także w komentarzach).
- Self-test: `Expect` drukuje przez `Write-CaseResult` (`PASS`, albo `FAIL` z `-Detail "got [...], expected ..."`) z jednym ledgerem na bieg; nazwy 119 dzisiejszych przypadków, licznik `$failures`, linie `self-test OK` / `<n> self-test case(s) failed` i kody wyjścia zostają. Nowe przypadki: 11 `pass step: ...` i 10 `steps: ...` (I/O Matrix). Przypadki `steps:` łapią linie przez `& { ... } 6>&1` (świeży ledger), porównują je z listą oczekiwaną w kolejności `$Steps` i sprawdzają przez `Get-StepLineProblems -Steps $Steps` (bez problemów).
- `.DESCRIPTION` dostaje akapit „Steps (AD-22)” (kroki, reguła wyniku, powody, zastępstwa, tryby, miejsce linii, „the coverage map has one item for each step”), a `.PARAMETER SelfTest` zdanie o liniach `CASE`. Reszta nagłówka bez zmian.
- `tools/coverage-map.json`: 10 pozycji z tabeli w Design Notes, na końcu `items`. `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: jeden wpis `DW-NEW-3.14-1` na końcu (treść w Design Notes).

**Never:**
- Bez zmiany tego, co krok robi i sprawdza: te same działania, problemy i ich teksty, notatki, rekordy `audio-tiles.jsonl`, pliki dowodów, kody wyjścia (0, 1, 2), te same linie `VERDICT ...`, `FAIL: ...`. Bez zmiany ciał `Invoke-Switch`, `Test-NewSession`, `Invoke-CrashRunK`, `Invoke-CrashRunLastChance`, `Restore-NetflixPosition`, `Close-Client` i funkcji werdyktu (poza parametrem `-Excluded` w `Get-VerdictProblems`).
- Bez przenoszenia instrukcji między `try`, `catch` i `finally` i bez nowych `try`. Bez zmiany kolejności przejść i przełączeń.
- Bez nowego kroku bramki, nowego testu xUnit, zmiany `tools/run-gates.ps1`, `tools/MediaStation.Checks.psm1`, `tools/coverage-map.schema.md`, `tools/check-checks-module.ps1`, `tools/test-coverage-map.ps1`, innych checków, `AGENTS.md` i architektury.
- Bez szwu `-Io` (DW-431), bez dziecka self-testu (Design Notes), bez zamykania DW-429, DW-430, DW-431, DW-432, DW-433, bez lintu na zagnieżdżone `$steps` (3.22), bez stałego testu `could-not-run`.
- Bez pozycji `covered`, `gap`, `needsPerson` i `excluded` (Design Notes).
- Bez pól `tracker_id`/`remote` i narzędzi trackera.
- Bez żywego checku (bieg bez `-SelfTest`), aplikacji, Edge z oknem, Moonlighta i niczego na Netflix: live checks off. Bez pełnej bramki w etapie dev (Verification).

## I/O & Edge-Case Matrix

Dzisiejsze przypadki (`-SelfTest`, 5.1 i pwsh):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| 119 dzisiejszych przypadków | jak dziś | po jednej linii `CASE PASS <nazwa>`, nazwy jak dziś | `CASE FAIL <nazwa>` ze szczegółem pod nią, `<n> self-test case(s) failed`, exit 1 |

`Get-PassStepResult` (przypadki `pass step:`; `N` = `-Netflix`, `M` = `-Moonlight`; `limit` = `the Netflix limit screen is showing: too many screens in use`, `host` = `the stream host does not answer on port 47989`):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `pass step: a problem` | `Failed`, `Done`, N `limit` | `FAIL`, bez powodu | inny wynik: `CASE FAIL` z wynikiem i oczekiwanym |
| `pass step: both sides real` | `Done`, N i M puste | `PASS` | jw. |
| `pass step: the Netflix limit screen` | `Done`, N `limit` | `NOT-APPLICABLE limit` | jw. |
| `pass step: no Netflix session` | `Done`, N `no Netflix session in profiles\netflix: the copy shows the login page` | `NOT-APPLICABLE no-session` | jw. |
| `pass step: no Netflix profile` | `Done`, N `no profiles\netflix to copy` | `NOT-APPLICABLE no-profile` | jw. |
| `pass step: no Moonlight host` | `Done`, M `host` | `NOT-APPLICABLE no-hardware:moonlight-host` | jw. |
| `pass step: stand-ins requested` | `Done`, N i M `stand-in requested` | `NOT-APPLICABLE`, bez powodu | jw. |
| `pass step: the start judges the web side only` | `Done`, `WebOnly`, N pusty, M `host` | `PASS` | jw. |
| `pass step: a Netflix reason without a code` | `Done`, N `the video does not play within 30 s`, M `host` | `NOT-APPLICABLE no-hardware:moonlight-host` | jw. |
| `pass step: the Netflix code comes first` | `Done`, N `limit`, M `host` | `NOT-APPLICABLE limit` | jw. |
| `pass step: never completed` | ani `Failed`, ani `Done` | `COULD-NOT-RUN`, bez powodu | jw. |

`Write-RunSteps` (przypadki `steps:`; `R` = `-Results`, `RR` = `-Reasons`, `B` = `-Begun`, `NA` = `-NotApplicable`; „przejścia” = `start`, `home`, `moonlight`, `web`, `end`; „crash” = `K`, `D`, `T`):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `steps: a full run` | `R` `install`, przejścia, `isolation` `PASS`; `NA` crash | 7 × `PASS`, `K`, `D`, `T NOT-APPLICABLE` | inna lista: `CASE FAIL` z listą i oczekiwaną |
| `steps: a crash recovery run` | `R` `install`, crash, `isolation` `PASS`; `NA` przejścia | przejścia `NOT-APPLICABLE`, reszta `PASS` | jw. |
| `steps: stand-ins` | `R` `install`, `isolation` `PASS`, `start` `NOT-APPLICABLE`, `home`, `moonlight`, `web`, `end` `NOT-APPLICABLE`; `RR` `start` `limit`, cztery pozostałe `no-hardware:moonlight-host`; `NA` crash | `start NOT-APPLICABLE limit`, cztery `NOT-APPLICABLE no-hardware:moonlight-host`, crash `NOT-APPLICABLE`, reszta `PASS` | jw. |
| `steps: a problem in moonlight` | jak pełny, `R` `moonlight` `FAIL` | `moonlight FAIL`, reszta jak pełny | jw. |
| `steps: run aborted in K` | `R` `install`, `isolation` `PASS`; `B` `install`, `K`, `isolation`; `NA` przejścia | `K FAIL`; `D`, `T COULD-NOT-RUN`; przejścia `NOT-APPLICABLE`; `install`, `isolation PASS` | jw. |
| `steps: run aborted after the passes` | `R` `install`, `isolation` `PASS`; `B` `install`, przejścia, `isolation`; `NA` crash | przejścia `FAIL`, crash `NOT-APPLICABLE`, `install`, `isolation PASS` | jw. |
| `steps: the install could not run` | `R` `install` `COULD-NOT-RUN`, `isolation` `PASS`; `B` `install`, `isolation`; `NA` crash | `install COULD-NOT-RUN`; przejścia `COULD-NOT-RUN`; crash `NOT-APPLICABLE`; `isolation PASS` | jw. |
| `steps: the Netflix profile is in use` | jw., `RR` `install` `busy`, `Reason` `busy` | `install` i przejścia `COULD-NOT-RUN busy`; crash `NOT-APPLICABLE`; `isolation PASS` | jw. |
| `steps: lock` / `steps: busy` | brak faktów, `NA` crash, `Reason` `lock` / `busy` | `install`, przejścia, `isolation COULD-NOT-RUN lock` / `busy`; crash `NOT-APPLICABLE` | jw. |

Razem linii `CASE` na edycję: 140 (119 + 11 + 10).

Żywy bieg (tylko kontrakt, `not-applicable`: live checks off): po jednej linii `STEP` na krok przed liniami `FAIL:` i `VERDICT`; w każdym wyjściu `VERDICT could not run` z najwyższego poziomu linie `STEP` stoją przed linią `VERDICT`.

</intent-contract>

## Code Map

Numery linii na `88d4e63`.

- `tools/check-moonlight-return.ps1` (95–108 zmienne, 310–360 `Write-RunSteps` i `Stop-CouldNotRun`, `Update-StepFailure` i `Save-StepResult` po `Add-Problems`, przypadki `steps:` z `6>&1`), `tools/check-supervise.ps1` (183–224, 1237–1270, 1790–1815) -- wzór 3.12 i 3.13, bez zmian: zmienne kroków, `Write-RunSteps` z jawnymi `Write-StepResult`, `-NotApplicable` bez powodu (kroki 12 i 14 bez `-Netflix`), przypadki `steps:`, `Expect` na `Write-CaseResult`.
- `tools/MediaStation.Checks.psm1` -- tylko użycie: `Write-StepResult` (1599; rzuca przy złym polu i przy drugiej linii w ledgerze; powody z listy 1578 i `no-hardware:<rodzaj>`), `Get-StepLineProblems` (1614), `Write-CaseResult` (1661; `-Detail` tylko z FAIL; rzuca przy drugiej nazwie w ledgerze).
- `tools/check-audio-tiles.ps1` (1509 linii):
  - `.DESCRIPTION` 5–65 (akapit „Steps (AD-22)” po kodach wyjścia, 65); `.PARAMETER SelfTest` 85–86.
  - `Set-ChecksPSModulePath` 116; `$ExcludedSteps` i komentarz 118–119 (usunąć; `$Steps` i zmienne w tym miejscu).
  - `Get-VerdictProblems` 277–281 (parametr i komentarz). Nowe `Get-AudioStepReason`, `Get-PassStepResult`, `Write-RunSteps` przed `if ($SelfTest)` (427).
  - Self-test 427–638: `Expect` 429–435; nowe przypadki przed 635; koniec 635–637 bez zmian.
  - `Problem` 705, `Add-Problems` 711 (nowe `Save-StepResult`, `Start-PassPart`, `Complete-PassPart` po nim); `Stop-CouldNotRun` 720–725.
  - Wyjścia najwyższego poziomu: 732 (brak pliku pomocniczego, w `foreach`), 739 (fixture i manifest, w `foreach`), 742–743 (lock), 748 (`$preflight`), 749 (Moonlight działa), 750 (porty).
  - Zewnętrzny `try` 1165; część `install` 1166–1240 (`Stop-CouldNotRun` 1175, 1178, 1181, 1187, 1195, 1199, 1201, 1202, 1214, 1233 — ta ostatnia z `-StepReason 'busy'`); `Save` przed 1242.
  - Tryb `-CrashRecovery` 1242–1251 (wywołania 1248, 1249, 1250).
  - Pętla przejść 1253–1453: `try` 1281; `Start-Run` 1297; pierwsze `Invoke-Switch` 1304–1337; cykle 1339–1379 (`home` 1340 i 1360, `moonlight` 1344, `web` 1364 z wznowieniem 1368–1378); licznik przełączeń 1381; `catch` 1383–1389; `finally` 1390–1449.
  - Po przejściach 1456–1462 (stand-in 1461); zewnętrzny `catch` 1464–1466; zewnętrzny `finally` 1467–1495; `Write-RunSteps` przed 1502; `Get-VerdictProblems` 1504.
- `tools/coverage-map.json` -- 10 nowych pozycji na końcu `items`; dzisiejsze 146 bez zmian; ASCII, bez BOM, CRLF.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis `DW-NEW-3.14-1` po DW-435 (format pól jak DW-432; plik UTF-8, LF).
- `tools/test-coverage-map.ps1` -- tylko odczyt: `-MapPath`, `-InventoryDir`, `-SelfTest`; bijekcja z literałów `$Steps` (AST, najwyższy poziom); `run` musi zaczynać się od `tools/check-audio-tiles.ps1`.
- `tools/check-checks-module.ps1` -- tylko odczyt: `$stopCommands` (260), `Get-LooseStopDefinitions` (322–331), `$foregroundChecks` (372–378, z tym checkiem), `Get-LockGaps` i `Test-StopsWithTwo` (379–445: ciało ifa locka musi mieć własne `exit 2` albo wołać funkcję stopu, której każda definicja kończy się `exit 2`; rzucający `Stop-CouldNotRun` tu nie przechodzi), `$psModulePathScripts` (485), `Get-PreconditionThrows` (507–533: ten check na liście; ciało warunku pliku, procesu albo portu bez `throw`, innego `exit` i `return`).
- `tools/check-dpad-verdict.ps1` -- tylko odczyt: czyta `$ExcludedSteps` z `check-netflix-dpad.ps1`, nie z tego checku.
- `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs`, `CheckInventoryTests.cs`, `RunGatesScriptTests.cs` -- tylko odczyt: testy .NET mapy i inwentarza. Żaden test .NET nie czyta `check-audio-tiles.ps1`.

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-audio-tiles.ps1` -- `$Steps` i zmienne kroków, `Get-AudioStepReason`, `Get-PassStepResult`, `Write-RunSteps`, `Save-StepResult`, `Start-PassPart`, `Complete-PassPart`, okablowanie 10 kroków, `Write-RunSteps` przed 6 wyjściami najwyższego poziomu i przed werdyktem, `-StepReason` w `Stop-CouldNotRun`, usunięcie `$ExcludedSteps`, `Get-VerdictProblems` z pustą listą domyślną, `Expect` na `Write-CaseResult`, 21 nowych przypadków, `.DESCRIPTION` i `.PARAMETER SelfTest` -- protokół kroków i `CASE` (AD-22).
- [x] `tools/coverage-map.json` -- 10 pozycji z tabeli Design Notes -- bijekcja kroków w teście mapy (R1).
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis `DW-NEW-3.14-1` -- dwa wykluczające się tryby checku w żywym biegu.
- [x] Ten plan -- liczby „po” z faktycznych biegów i zapis poleceń -- dowód.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when self-test checku biegnie w 5.1 i w pwsh, then exit 0, 140 linii `CASE PASS`, każda nazwa raz, 0 `CASE FAIL`, żadnej linii, która zaczyna się od `PASS ` albo `FAIL `, a przypadki `pass step:` i `steps:` są `PASS`.
- Given ta sama gałąź, when biegnie `grep -rn ExcludedSteps tools/check-audio-tiles.ps1`, then brak trafień (exit 1).
- Given ta sama gałąź, when biegnie polecenie AST z `## Verification`, then `declarations=1`, kroki jak w Boundaries, `missing=[]`, `ASTSTEPS PASS`, exit 0; when to samo biegnie z `-Replace "Write-StepResult -Id 'K'" -With "Write-StepResult -Id 'x'"`, then `missing=[K]`, `ASTSTEPS FAIL`, exit 1.
- Given ta sama gałąź, when biegnie `tools/check-checks-module.ps1 -NoDesktop` w pwsh i w 5.1, then exit 0 i `All module cases passed.`; reguły `stop-functions`, `lock-callers`, `lock-required`, `psmodulepath-callers` i `preconditions-could-not-run` zielone.
- Given ta sama gałąź i inwentarz `3.13-merge-gate\inventory`, when biegnie `tools/test-coverage-map.ps1` na mapie repo w 5.1 i w pwsh, then exit 0, `MAP covered=2 live-only=138 gap=16`, `MAPTEST PASS`; `tools/test-coverage-map.ps1 -SelfTest` w obu edycjach daje `SELFTEST PASS`, exit 0.
- Given ten sam inwentarz i kopie mapy w folderze tymczasowym, when kopia nie ma pozycji `check-audio-tiles#K` albo ma dodatkową pozycję `check-audio-tiles#home2`, then test mapy daje exit 1 i jedną linię `FAIL` z tym id (`the step has no item in the map`, `the item has no step in a $Steps declaration`); kopia bez zmian daje exit 0.
- Given ta sama gałąź, when biegnie raz polecenie `dotnet test` z `## Verification`, then exit 0, 0 testów czerwonych, 0 pominiętych; pełne wyjście w `3.14-dev-test-1.log`.
- Given biegi self-testu z AC 1, when porównać czas z biegami planu (1,0 s w 5.1 i 1,1 s w pwsh), then każdy rośnie najwyżej o ok. 2 s; więcej dev zapisuje w planie dla Epic Leada (nie porażka ticketu).

## Implementation Notes

Etap dev, 2026-12-05, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `88d4e630214396544884baf7de7d2d9bbacf3aff`. Dev pisal sam, w tej sesji (bez podagenta implementacji, jak mowi krok 3 tego przebiegu).

- Pliki: `tools/check-audio-tiles.ps1` (commit `f0bb9cfc93749a7f71df2c09969ef1cc93fa23a6`, poprawka z przegladu `42e54c6d94edac0541d70e9dd582ac7651104b3a`), `tools/coverage-map.json` (10 pozycji `live-only` na koncu `items`, 156 razem; tekst `reason` dokladnie z tabeli Design Notes), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wpis `DW-NEW-3.14-1`, na koncu).
- Skrypt: `$Steps` zaraz po `Set-ChecksPSModulePath` (`$Steps` i zmienne krokow zastapily `$ExcludedSteps`); nowe czyste funkcje `Get-AudioStepReason`, `Get-PassStepResult` i `Write-RunSteps` (przed `if ($SelfTest)`); `Save-StepResult`, `Start-PassPart`, `Complete-PassPart` zaraz po `Add-Problems`; `Stop-CouldNotRun` z `-StepReason`; `Write-RunSteps` w szesciu wyjsciach `VERDICT could not run` najwyzszego poziomu (kazde z wlasnym `exit 2`) i raz przed werdyktem; `Get-VerdictProblems` z domyslna pusta lista, wywolanie bez parametru. `Expect` drukuje przez `Write-CaseResult`; 21 nowych przypadkow (11 `pass step:`, 10 `steps:`). `.DESCRIPTION` i `.PARAMETER SelfTest` zgodnie z planem.
- Plik skryptu zostal zapisany z CRLF, bez BOM, tylko ASCII (jak przed zmiana; edycja szla na kopii LF, na koniec `\r\n` przywrocone).
- Poza planem (jedna zmiana, z przegladu): w galezi `Stop-NotApplicable` `catch` przejscia krok `$script:stepOpen` idzie do `$stepsFailed`, gdy ma problem po `$script:partAt`. Plan nazywa tylko galaz `run aborted`, ale Design Notes mowia, ze problem w przejsciu przerwanym albo na zastepstwie liczy sie tez; bez tego problem otwartej czesci znika z linii `STEP` przy przejsciu `Stop-NotApplicable` (patrz wiersz 1 w Review Triage Log). Zmienia tylko ksiegowanie krokow, nie to, co check robi i sprawdza.
- Nie zmieniono: `Invoke-Switch`, `Invoke-CrashRunK`, `Invoke-CrashRunLastChance`, `Restore-NetflixPosition`, `Close-Client`, funkcji werdyktu (poza `-Excluded`), `tools/run-gates.ps1`, `tools/MediaStation.Checks.psm1`, mapy schematu, innych checkow, `AGENTS.md`, architektury. Zadne pole `tracker_id`/`remote`, zadne narzedzie trackera.
- `-CrashRecovery` zastepuje przejscia: `$stepsNotApplicable` daje `K`, `D`, `T` albo piec krokow przejsc `NOT-APPLICABLE` bez powodu (DW-NEW-3.14-1).
- Przeniesione, nienaprawiane (brief): DW-429, DW-430, DW-431, DW-433, DW-432, brak lintu na zagniezdzone `$steps` (3.22), brak stalego testu `could-not-run` dla `action` i `reload`.

## Plan Change Log

## Review Triage Log

### 2026-12-05 — Review pass
- verdicts: 20 findings — high 0, medium 1, low 2, false 17, maybe-false 0 (patched 1, deferred 1, rejected 18; sześć wierszy to opisy soczewki intent-alignment, ocenione tak samo jak reszta)
- findings:
  - `[low]` `[patch]` (edge-case 1, 2 i 4; blind-hunter 1 w czesci) problem otwartej czesci przejscia, ktore konczy `Stop-NotApplicable`, nie trafia do `$stepsFailed` — w galezi `Stop-NotApplicable` `catch` nic nie dopisuje; po tej galezi `finally` restartuje `end` i zeruje `$partAt`. Zweryfikowane: problem przed `Stop-NotApplicable` (np. `moonlightHostEnabled x...` w `start`) liczy sie w werdykcie (`VERDICT FAIL`), a linia `STEP start` moze byc `PASS` albo `NOT-APPLICABLE` po przejsciu tonu. Naprawa (commit `42e54c6`): jedna linia w galezi `Stop-NotApplicable` `catch`, `if ($script:stepOpen.Length -gt 0 -and $problems.Count -gt $script:partAt) { [void]$stepsFailed.Add($script:stepOpen) }`. Rzadkie w zywym biegu (maly zakres kodu miedzy `Start-PassPart` a `Stop-NotApplicable`), stad `low`.
  - `[false]` `[reject]` (blind-hunter 1, reszta) przerwanie miedzy czesciami nie jest przypisane zadnemu krokowi — miedzy `Complete-PassPart` a nastepnym `Start-PassPart` nie ma instrukcji, ktora moze rzucic; `Start-PassPart 'end'` przed `Add-Problems` stoi w `try`, a przerwanie wewnatrz `end` ma `$stepOpen = 'end'`, wiec idzie do `$stepsFailed`.
  - `[false]` `[reject]` (blind-hunter 2) pozne `could not run` nadpisuje `install` — wszystkie wywolania `Stop-CouldNotRun` stoja przed `Save-StepResult -Id 'install'` (ostatnie w linii z `input.json`/`$sourceProfile`, przed rekordem `machine`); po nim nie ma wywolania.
  - `[false]` `[reject]` (blind-hunter 3) ukonczone kroki dostaja `FAIL` po przerwaniu po przejsciach — to wiersz `steps: run aborted after the passes` I/O Matrix i Design Notes („znane ksztalty ... gruby wynik”); to decyzja planu, nie blad.
  - `[false]` `[reject]` (blind-hunter 6) `Write-RunSteps` pisze dziesiec jawnych `Write-StepResult` — wymaga tego plan (kazdy krok ma jawne `Write-StepResult -Id '<krok>'`; test mapy czyta literaly przez AST).
  - `[false]` `[reject]` (blind-hunter 7) `NOT-APPLICABLE` bez kodu ukrywa regresje — `VERDICT not applicable` (exit 2) przy braku problemu to dzisiejszy werdykt checku; wiersz `pass step: a Netflix reason without a code` I/O Matrix opisuje to wprost.
  - `[false]` `[reject]` (blind-hunter 8) wpis bez numeru, data origin — brief wymaga `DW-NEW-3.14-<k>`; data zgodna z planem.
  - `[false]` `[reject]` (blind-hunter 9; verification-gap, inne ustalenie) martwy parametr `-Excluded`, dokumentacja `AGENTS.md` — plan: `Get-VerdictProblems` zostaje z pusta lista domyslna (dwa dzisiejsze przypadki self-testu go uzywaja); `AGENTS.md` poza zakresem (Never).
  - `[false]` `[reject]` (blind-hunter 10) pozycje `install` i `isolation` nie maja notatki o trybie — oba kroki biegna w obu trybach, `run` bez parametrow jest wlasciwy; nie ma bledu.
  - `[low]` `[reject]` (blind-hunter 5; verification-gap 2) kody powodow zalezne od literalow tekstow zastepstw bez testu na tekstach producentow — realne, ale rzadkie: zmiana tekstu w `helpers.ps1` (wspolny dla ok. 10 checkow) wymagalaby tez innych checkow; ten sam wzor ma `check-smoke.ps1` (`StartsWith`); naprawa dodalaby 22. przypadek i zmienilaby liczby planu (140, 2300).
  - `[false]` `[reject]` (edge-case 3) `end` ma wynik, gdy przejscie tonu stanelo w `start` — `end` w przejsciu przerwanym naprawde biegnie (zamkniecie, log, licznik) i jej wynik jest prawdziwy; Design Notes: „`Stop-NotApplicable` nie zamyka czesci: przejscie tonu ja powtarza”.
  - `[false]` `[reject]` (edge-case 4, claim) opis „FAIL, gdy problem w dowolnym przejsciu” — po poprawce z wiersza 1 jest zgodny z kodem.
  - `[medium]` `[defer]` (blind-hunter 4; verification-gap 1; intent-alignment, powierzchnia testow) okablowanie krokow (`Start-PassPart`, `Complete-PassPart`, `Save-StepResult`, petla przejsc) nie ma testu w repo — zweryfikowane: funkcje sa po `exit` self-testu, a zywy bieg jest wylaczony. To DW-431 (brak szwu `-Io`), brief zabrania naprawy w 3.14; dev sprawdzil okablowanie jednorazowo skryptem AST (`3.14-dev-wiring.log`, `WIRING PASS`). Wpis w `deferred` planu.
  - `[false]` `[reject]` (intent-alignment, R-C) `Get-VerdictProblems` zachowuje parametr `-Excluded` — plan: „Get-VerdictProblems zostaje z pusta lista domyslna” (brief: „drop the parameter” w wywolaniu, nie w funkcji); wywolanie biegu idzie bez parametru.
  - `[false]` `[reject]` (intent-alignment, R-D) powod pozycji mapy to angielskie „sound” a nie „dzwiek” — mapa jest ASCII, pozycje 3.7–3.13 pisza powod po angielsku; plan podaje tekst `reason` dokladnie.
  - `[false]` `[reject]` (intent-alignment, R-E) nie widzi komentarza nad tabela wpisow 7–19 — to nie ustalenie o zmianie; komentarz czytal Plan i dev.
  - `[false]` `[reject]` (intent-alignment, mapa a `$Steps`) brak testu zgodnosci pozycji mapy z `$Steps` w diffie — ten test to `tools/test-coverage-map.ps1` (bijekcja z AST), uruchomiony w Verification (`MAPTEST PASS` i dwie kopie ujemne).
  - `[false]` `[reject]` (intent-alignment, dwa tryby) tryb `-CrashRecovery` wymaga drugiego biegu — to `DW-NEW-3.14-1`, nie blad zmiany.
  - `[false]` `[reject]` (verification-gap, inne ustalenie 2) wpis `DW-NEW-3.14-1` — opis zgodny z kodem (`$stepsNotApplicable`); brak akcji.
  - `[false]` `[reject]` (intent-alignment, powierzchnia) liczy sie tylko `grep ExcludedSteps` — AC 2 spelnione (exit 1, bez trafien); opis zakresu to wyjscie zywego biegu i mapa, oba dostarczone.

## Design Notes

**Decyzje (2026-12-04 (auto), Plan 3.14, ran on ALDER):**
- Nagłówek nie numeruje kroków. Kroki to jego części: `install` (narzędzia, czytnik miksera `audio-probe selftest`, paczka i instalacja checku, `install.json`, klawisze, wybór stron), pięć części przełączeń (`start`: OK na kafelku web i odtwarzanie; `home`: oba Home cyklu; `moonlight`: OK na kafelku Moonlight; `web`: OK na kafelku web i wznowienie Netflixa; `end`: licznik przełączeń, powrót pozycji Netflixa, zamknięcie MediaStation, które odcisza drzewa, log, zamknięcie klienta, rekord tonu stand-ina), trzy biegi `-CrashRecovery` z nagłówka (`K`, `D`, `T`) i `isolation` (sprzątanie i dane użytkownika po biegu: config, log, foldery, zadanie, folder tymczasowy). Asercje `rule`, `mixer`, `new` nagłówka biegną w każdym przełączeniu, więc krok to część biegu, a nie rodzaj asercji (wzór `home`, `ok`, `back` w 3.13); `Invoke-Switch` zostaje bez zmian.
- Wynik części z licznika `$problems` (wzór 3.13). Części przełączeń wracają w cyklach i w dwóch przejściach (Netflix, potem strona tonu), więc wynik powstaje po wszystkich przejściach: krok z co najmniej jednym problemem w dowolnym przejściu to `FAIL` („A problem in an aborted or stand-in pass counts too”); krok, który nie skończył się w żadnym przejściu, to `COULD-NOT-RUN`. `run aborted` w przejściu daje `FAIL` części, w której przejście stanęło (`$stepOpen`). `Stop-NotApplicable` nie zamyka części: przejście tonu ją powtarza.
- Zastępstwo (stand-in) ma ten sam sens co werdykt: `VERDICT not applicable` (exit 2) przy braku problemu. Część przełączeń bez problemu dostaje więc `NOT-APPLICABLE`, gdy strona, którą ocenia, biegła na zastępstwie; powód z zamkniętej listy, gdy tekst go wskazuje (`limit`, `no-session`, `no-profile`, `no-hardware:moonlight-host`; AD-22, „Żywy bieg”: brak hosta Moonlight to `not-applicable` z powodem), inaczej bez powodu. `start` ocenia tylko drzewo web (drzewo Moonlight jeszcze nie istnieje), więc patrzy tylko na stronę Netflixa. Przy dwóch kodach wygrywa kod Netflixa (stała kolejność; L7 czyta jeden powód).
- Dwa tryby checku wykluczają się: bez `-CrashRecovery` kroki `K`, `D`, `T` są `NOT-APPLICABLE` bez powodu, z `-CrashRecovery` przejścia są `NOT-APPLICABLE` bez powodu (wzór kroków 12 i 14 `check-supervise` bez `-Netflix`). `install` i `isolation` biegną w obu trybach. Pozycje `K`, `D`, `T` mają `run` z `-CrashRecovery` („the live check as a person starts it”, schemat mapy), reszta bez parametrów. AD-22 mówi „każdy check najwyżej raz na bieg”, a tryby wykluczają się, więc żywy bieg uruchomi ten check dwa razy albo zostawi jedne kroki `NOT-APPLICABLE`: decyzja należy do skryptu żywego biegu (`DW-NEW-3.14-1`, jak DW-432).
- „Could not run”: na najwyższym poziomie check kończy się `Write-Host` i `exit 2` w miejscu (reguła `lock-required` przyjmuje tylko własne `exit 2` albo funkcję stopu, której każda definicja kończy się `exit 2`, a dzisiejszy `Stop-CouldNotRun` rzuca). Dlatego linie `STEP` drukuje wywołanie `Write-RunSteps` w każdym z tych bloków, a nie nowa funkcja stopu. Rzucający `Stop-CouldNotRun` biegnie tylko w części `install`: zewnętrzny `catch` zapisuje `install` jako `COULD-NOT-RUN` (albo `FAIL`, gdy w części był już problem), reszta kroków dostaje `COULD-NOT-RUN` z tym samym powodem, a `isolation` swój wynik ze sprzątania.
- Znane kształty bez linii `STEP` albo z grubym wynikiem (ten sam kształt co 3.8–3.13; Never zabrania przenoszenia instrukcji): wyjątek w niechronionej instrukcji `finally` przejścia albo po pętli przejść kończy bieg w zewnętrznym `catch`, wtedy każda rozpoczęta część przejść bez wyniku dostaje `FAIL`; wyjątek przed zewnętrznym `try` (np. `Set-CheckContext`) kończy bieg bez linii `STEP`. Okablowanie nie ma testu w repo (DW-431); dev sprawdza je raz skryptem AST (Verification).
- Bez dziecka self-testu: wyjścia przed lockiem wymagają usunięcia pliku repo (`helpers.ps1`, fixture), a po locku zależą od maszyny (`-LockWaitMinutes` ma `ValidateRange(1, 1440)`, mutex, procesy, porty). Ścieżki `lock` i `busy` mają przypadki w procesie.
- `$ExcludedSteps`: lista była pusta, więc werdykt się nie zmienia. `Get-VerdictProblems` zostaje (dwa dzisiejsze przypadki self-testu go używają) z pustą listą domyślną; wywołanie biegu idzie bez parametru (brief: „drop the parameter”).
- Status pozycji (przegląd testów: grep klas testów audio w `tests/`, tylko odczyt; reguła z 3.8–3.13): `covered` tylko wtedy, gdy test bez pulpitu sprawdza całą obserwację kroku: tu żaden, bo każda część czyta prawdziwy mikser Windows (dźwięk), prawdziwe procesy, okna i foreground, prawdziwy Netflix albo Moonlight, prawdziwą instalację albo prawdziwe dane użytkownika. Klasy z powodów istnieją w `tests/MediaStation.Core.Tests/` i nie mają cechy `Desktop` (grep). Bez `gap`: brak części, której cała obserwacja jest w logu albo w pliku. Bez `needsPerson`: żaden krok nie czeka na człowieka. Bez `excluded`: lista była pusta.
- `DW-NEW-3.14-1` (nowy wpis, bez numeru; brief): tytuł „`check-audio-tiles.ps1` ma dwa wykluczające się tryby: żywy bieg uruchomi go dwa razy albo zostawi kroki `K`, `D`, `T` albo kroki przełączeń jako `NOT-APPLICABLE`.”; origin: 3.14 (kroki i mapa: check-audio-tiles), 2026-12-04 (auto), Plan 3.14; ran on ALDER (B760 Pro RS/D4, Windows 11 Home); location: `tools/check-audio-tiles.ps1` (`-CrashRecovery`), `tools/coverage-map.json` (pozycje `check-audio-tiles#K`, `#D`, `#T` z `run` `tools/check-audio-tiles.ps1 -CrashRecovery`); source_spec: ten plan (`## Design Notes`); severity: low; reason: AD-22 każe uruchomić każdy check najwyżej raz na bieg, ze wszystkimi krokami. Ten check ma dwa tryby: przełączenia Netflix–Moonlight (bez parametru) i trzy awarie K, D, T (`-CrashRecovery`), a każdy bieg daje kroki drugiego trybu `NOT-APPLICABLE` bez powodu. Pozycje mają więc dwie wartości `run`. Decyzja (dwa biegi tego checku, połączenie wyników albo jeden tryb na bieg) należy do skryptu żywego biegu, nie do epiki mapy; zmiana checku na jeden bieg z oboma trybami zmienia to, co check robi (Boundaries epiki); owner: epic-zywy-bieg-raz-na-epike (skrypt żywego biegu); status: open.
- Czas bramki: nowe przypadki biegną w procesie (milisekundy), bez dziecka: krok `selftests` ok. +1 s. Etap dev nie uruchamia bramki (brief); Epic Lead mierzy ją w bramce scalającej. Oczekiwane linie tej bramki: `RUNNER selftest passed=2300` (2258 + 2 × 21), `MAP covered=2 live-only=138 gap=16`, reszta jak w `3.13-merge-gate.log`.

**Pozycje mapy** (`reason` dokładnie ten tekst, ASCII; `run` `tools/check-audio-tiles.ps1`, przy `K`, `D`, `T` `tools/check-audio-tiles.ps1 -CrashRecovery`; wszystkie `live-only`):

| id | `reason` |
|---|---|
| `check-audio-tiles#install` | the real build of audio-probe and the SDL_app stand-in, the real default audio render device and the audio-probe selftest that mutes its own tone session on it (sound), and the real package and install of the check; the self-test checks Get-ProbeReaderProblem only on artificial output |
| `check-audio-tiles#start` | OK on the real web tile (a copy of the Netflix profile, or the tone page): its window attached, the video or the tone playing and its tree heard in the real mixer (sound); AudioRouterEngineTests and OrchestratorForegroundTests check the rule of a tree on fakes, and the self-test checks the verdict functions on artificial entries and sessions |
| `check-audio-tiles#home` | Home over the real web app and over the real Moonlight stream: both trees muted in the real mixer and a new tone session under each tree muted within 2 s with audioSessionMuted logged (sound); OrchestratorHomeTests, AudioRouterEngineTests and AudioChangeContextTests check the mute of the trees and of a new session on fakes |
| `check-audio-tiles#moonlight` | OK on the real Moonlight tile (the client, or the SDL_app stand-in with its tone): the stream window attached, its tree heard and the web tree muted in the real mixer, and new tone sessions in both trees (sound); OrchestratorForegroundTests, OrchestratorLeaveTests and AudioRouterEngineTests check the switch of the rule on fakes |
| `check-audio-tiles#web` | OK on the real web tile after Home: the web tree heard and the Moonlight tree muted in the real mixer, new tone sessions in both trees (sound), and Netflix resumed by OK on the paused page; OrchestratorForegroundTests, OrchestratorLeaveTests and AudioRouterEngineTests check the rule on fakes, and no test plays a real Netflix video |
| `check-audio-tiles#end` | the end of each pass with the real apps: at least 8 switches, the Netflix position put back on the account, no unexpected warning in the log, CloseMainWindow that unmutes every tree in the real mixer (sound), and the record of the tone of the stand-in; the self-test checks Get-CloseProblems, Get-CloseCoverageLines and Get-StandInToneProblems only on artificial data |
| `check-audio-tiles#K` | a real hard kill of MediaStation with three real tone sessions muted, the journal audio-muted.json on disk and the cleanup of the next start in the real mixer (sound); AudioMuteJournalTests, AudioRouterEngineTests and OrchestratorStaleMuteTests check the journal and the cleanup on fakes, and the self-test checks Get-CrashKProblems and the journal functions on artificial data |
| `check-audio-tiles#D` | a real unhandled exception of the dispatcher (MEDIASTATION_DEBUG_CRASH=dispatcher:30) that ends the process, and the last chance that unmutes a real tone session within 500 ms (sound); LastChanceUnmuteTests and DebugCrashTests check the last chance and the switch on fakes, and the self-test checks Get-LastChanceProblems on artificial entries |
| `check-audio-tiles#T` | a real unhandled exception of a thread (MEDIASTATION_DEBUG_CRASH=thread:30) that ends the process, and the last chance that unmutes a real tone session within 500 ms (sound); LastChanceUnmuteTests and DebugCrashTests check the last chance and the switch on fakes, and the self-test checks Get-LastChanceProblems on artificial entries |
| `check-audio-tiles#isolation` | the real config folder, log and data folders of the user, the test task and the temp folder of the check after the run; no test reads them, and the self-test does not check the cleanup |

Razem 10 `live-only`. Mapa po zmianie: 156 pozycji, `MAP covered=2 live-only=138 gap=16`.

**Liczby kroków i przypadków** (przed: biegi planu na `88d4e63`, logi `3.14-plan-test-1..2.log`; „po” wypełnia dev z faktycznych biegów):

| Check | Kroki przed | Kroki po (plan) | Przypadki przed (5.1 i 7) | Przypadki po (plan) |
|---|---|---|---|---|
| `check-audio-tiles` | 0 (bez `$Steps`; `$ExcludedSteps = @()`) | 10 | 119 (`PASS <przypadek>`), 0 `CASE` | 140 `CASE PASS` |

Po (dev, z faktycznych biegow na ALDER): kroki 10 (`declarations=1`, `missing=[]`); przypadki 140 `CASE PASS` w 5.1 i w pwsh (0 `CASE FAIL`, 0 linii `PASS `/`FAIL `, 0 powtorzonych nazw, 0 `STEP` w self-tescie), czas 1,1 s w 5.1 i 1,1 s w pwsh (przed: 1,0 s i 1,1 s; wzrost w granicy AC 8); mapa 156 pozycji, `MAP covered=2 live-only=138 gap=16`.

## Verification

**Commands:** (każde z kodem wyjścia i commitem w planie; logi w `%TEMP%\mediastation-briefs\`; pełne wyjście każdego biegu testów do `3.14-dev-test-<k>.log`, każdy czerwony test w planie)
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1 -SelfTest` i `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1 -SelfTest`, każde wyjście do `3.14-dev-test-<k>.log` -- expected: AC 1 i AC 8 (liczyć linie `CASE PASS`, `CASE FAIL`, `PASS `, `FAIL `, powtórzone nazwy; czas biegu).
- `git grep -n ExcludedSteps -- tools/check-audio-tiles.ps1` -- expected: AC 2 (brak trafień, exit 1).
- Polecenie AST: `pwsh -NoProfile -File $env:TEMP\mediastation-briefs\3.11-ast-steps.ps1 -Files tools/check-audio-tiles.ps1`, to samo w `powershell -NoProfile -ExecutionPolicy Bypass`, i przypadek ujemny `... -Replace "Write-StepResult -Id 'K'" -With "Write-StepResult -Id 'x'"` -- expected: AC 3.
- Jednorazowe sprawdzenie okablowania (AST, skrypt dev `%TEMP%\mediastation-briefs\3.14-wiring.ps1`, log `3.14-dev-wiring.log`): `install`, `K`, `D`, `T`, `isolation` mają po jednym `$stepsBegun.Add('<krok>')` i `Save-StepResult -Id '<krok>'` (`install` dwa `Save-StepResult`: w biegu i w zewnętrznym `catch`); `start`, `home`, `moonlight`, `web` mają `Start-PassPart` i `Complete-PassPart` (`home` po dwa); `end` ma `Start-PassPart` przed licznikiem, w `finally` przejścia i po przejściach oraz `Complete-PassPart` w `finally` i po przejściach; każde wyjście `VERDICT could not run` najwyższego poziomu ma w swoim bloku `Write-RunSteps` przed `Write-Host` i powód z Boundaries; `Write-RunSteps` biegu stoi przed pierwszą linią `VERDICT` na końcu -- expected: brak odstępstw (zapis w planie, nie test w repo).
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: AC 4.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -InventoryDir $env:TEMP\mediastation-briefs\3.13-merge-gate\inventory`, to samo w `pwsh`, oraz `tools/test-coverage-map.ps1 -SelfTest` w obu edycjach -- expected: AC 5.
- W pwsh: `$inv = "$env:TEMP\mediastation-briefs\3.13-merge-gate\inventory"; $t = Join-Path $env:TEMP ('3.14-map-' + [guid]::NewGuid().ToString('N')); New-Item -ItemType Directory $t | Out-Null; $src = Get-Content tools/coverage-map.json -Raw; $a = $src | ConvertFrom-Json; $a.items = @($a.items | Where-Object { $_.id -cne 'check-audio-tiles#K' }); [IO.File]::WriteAllText("$t\a.json", ($a | ConvertTo-Json -Depth 10)); $b = $src | ConvertFrom-Json; $b.items = @($b.items) + @([pscustomobject]@{ id = 'check-audio-tiles#home2'; status = 'live-only'; reason = 'x'; run = 'tools/check-audio-tiles.ps1' }); [IO.File]::WriteAllText("$t\b.json", ($b | ConvertTo-Json -Depth 10)); Copy-Item tools/coverage-map.json "$t\c.json"; foreach ($f in 'a','b','c') { pwsh -NoProfile -File tools/test-coverage-map.ps1 -MapPath "$t\$f.json" -InventoryDir $inv; "exit $f=$LASTEXITCODE" }; Remove-Item $t -Recurse -Force` -- expected: AC 6 (`a`, `b` exit 1 z jedną linią `FAIL` o tym id i `MAPTEST FAIL: 1 problems`; `c` exit 0 i `MAPTEST PASS`).
- `dotnet test --project tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&(FullyQualifiedName~CoverageMapTestScriptTests|FullyQualifiedName~CheckInventoryTests|FullyQualifiedName~RunGatesScriptTests)" *> $env:TEMP\mediastation-briefs\3.14-dev-test-1.log` -- raz, po ostatnim commicie kodu; jedyny bieg `dotnet test` tego stanu w etapie dev; `--project` zamiast `MediaStation.slnx` (wzór 3.12, 3.13) -- expected: AC 7. Pełnej bramki dev nie uruchamia (brief: bramka ok. 20 min); uruchamia ją Epic Lead przy scaleniu (oczekiwane linie w Design Notes, „Czas bramki”). Gdy dev zmieni coś poza `tools/check-audio-tiles.ps1`, `tools/coverage-map.json`, `deferred-work.md` i tym planem, uruchamia bramkę raz ze świeżym `-Ref` (folder `<ref>-gate` nie istnieje przed biegiem, DW-421); `FAIL gate-mutex` to could-not-run, nie czerwień.

**Live (not-applicable: live checks off):**
- Pełny żywy bieg `check-audio-tiles` z prawdziwym Netflixem i Moonlightem (7 linii `STEP` `PASS`, `K`, `D`, `T NOT-APPLICABLE` przed `VERDICT PASS`), z zastępstwami (`NOT-APPLICABLE` z powodem `limit`, `no-session`, `no-profile` albo `no-hardware:moonlight-host`) i przy zajętym locku (`COULD-NOT-RUN lock`): `not-applicable`, powód `live checks off`.
- Pełny żywy bieg `check-audio-tiles -CrashRecovery` (`install`, `K`, `D`, `T`, `isolation` `PASS`, przejścia `NOT-APPLICABLE`): `not-applicable`, powód `live checks off`.

**Record of the runs (plan stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, na `88d4e630214396544884baf7de7d2d9bbacf3aff`):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor 88d4e630214396544884baf7de7d2d9bbacf3aff HEAD` | 0 | worktree na bazie |
| `powershell -NoProfile -Command "$env:COMPUTERNAME; ..."` | 0 | `ALDER`, `B760 Pro RS/D4`, `B760 Pro RS/D4` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1 -SelfTest` (`3.14-plan-test-1.log`) | 0 | 119 × `PASS <przypadek>`, 0 `FAIL`, 0 `CASE`, 0 `STEP`, 0 powtórzonych nazw, `self-test OK`, 1,0 s; czerwonych brak |
| `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1 -SelfTest` (`3.14-plan-test-2.log`) | 0 | jw., 1,1 s |
| `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.11-ast-steps.ps1 -Files tools/check-audio-tiles.ps1` | 1 | `declarations=0` (stan przed zmianą), `ASTSTEPS FAIL: 1 file(s)` |
| `pwsh -NoProfile -File tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.13-merge-gate\inventory` | 0 | `MAP covered=2 live-only=128 gap=16`, `MAPTEST PASS`: inwentarz `3.13-merge-gate` wystarcza testowi mapy bez bramki (nowe pozycje nie mają `tests`) |

Etap planu nie uruchomił `dotnet test`, bramki ani żadnego checku poza `-SelfTest`. Liczby bazowe bramki pochodzą z `3.13-merge-gate.log` (`RUNNER selftest passed=2258`, `MAP covered=2 live-only=128 gap=16`, `selftests` 651,6 s, `GATE PASS`). Czasy self-testów zmierzył `Stopwatch` w tym samym biegu.

**Record of the runs (dev stage, 2026-12-05, ran on ALDER, B760 Pro RS/D4, Windows 11 Home; `A` = commit `f0bb9cfc93749a7f71df2c09969ef1cc93fa23a6`, `B` = commit `42e54c6d94edac0541d70e9dd582ac7651104b3a` po poprawce z przegladu; logi w `%TEMP%\mediastation-briefs\`):**

| Polecenie (jak uruchomione) | Commit | Exit | Wynik |
|---|---|---|---|
| `git merge-base --is-ancestor 88d4e630214396544884baf7de7d2d9bbacf3aff HEAD` | baza | 0 | worktree na bazie |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1 -SelfTest` (`3.14-dev-test-1.log`) | A | 0 | 140 × `CASE PASS`, 0 `CASE FAIL`, 0 linii `PASS `/`FAIL `, 0 powtorzonych nazw, `self-test OK`, 1,1 s; czerwonych brak |
| `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1 -SelfTest` (`3.14-dev-test-2.log`) | A | 0 | jw., 1,1 s |
| to samo w 5.1 (`3.14-dev-test-4.log`) i w pwsh (`3.14-dev-test-5.log`) | B | 0 i 0 | jw., 140 × `CASE PASS`, 0 `CASE FAIL` |
| `git grep -n ExcludedSteps -- tools/check-audio-tiles.ps1` | B | 1 | brak trafien (AC 2) |
| `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.11-ast-steps.ps1 -Files tools/check-audio-tiles.ps1`, to samo w `powershell -NoProfile -ExecutionPolicy Bypass`, przypadek ujemny `-Replace "Write-StepResult -Id 'K'" -With "Write-StepResult -Id 'x'"` | B | 0, 0, 1 | `declarations=1`, kroki jak w Boundaries, `missing=[]`, `ASTSTEPS PASS`; ujemny: `missing=[K]`, `ASTSTEPS FAIL: 1 file(s)` (AC 3) |
| `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.14-wiring.ps1` (`3.14-dev-wiring.log`) | B | 0 | `WIRING PASS`: `Begun` i `Save-StepResult` po jednym (`install` dwa), `Start-PassPart`/`Complete-PassPart` wedlug planu (`end` 3 i 2), 6 wyjsc `VERDICT could not run` z `Write-RunSteps` przed `Write-Host` i `exit 2` na koncu bloku (powody `lock`, `busy` ×3, bez powodu ×2), `Write-RunSteps` biegu przed pierwszym koncowym `VERDICT` (skrypt dev, nie test w repo) |
| `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` (`3.14-dev-cm-pwsh.log`) i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` (`3.14-dev-cm-51.log`) | B | 0 i 0 | `All module cases passed.`, 0 `CASE FAIL` (AC 4). Uwaga: pierwszy bieg 5.1 uruchomiony z procesu pwsh dziedziczyl jego `PSModulePath` i padl na `Import-PowerShellDataFile` (srodowisko, nie zmiana); powtorzony z powloki bez tego dziedziczenia dal exit 0 |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.13-merge-gate\inventory` i to samo w `pwsh` | B | 0 i 0 | `MAP covered=2 live-only=138 gap=16`, `MAPTEST PASS` (AC 5) |
| `tools/test-coverage-map.ps1 -SelfTest` w 5.1 i w pwsh | B | 0 i 0 | `SELFTEST PASS: 86 cases` |
| kopie mapy `a` (bez `check-audio-tiles#K`), `b` (dodatkowa `check-audio-tiles#home2`), `c` (bez zmian) w folderze tymczasowym | A | 1, 1, 0 | `a`: `FAIL check-audio-tiles#K: the step has no item in the map`, `MAPTEST FAIL: 1 problems`; `b`: `FAIL check-audio-tiles#home2: the item has no step in a $Steps declaration`, `MAPTEST FAIL: 1 problems`; `c`: `MAPTEST PASS` (AC 6; mapa nie zmienila sie w B) |
| `dotnet test --project tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&(FullyQualifiedName~CoverageMapTestScriptTests\|FullyQualifiedName~CheckInventoryTests\|FullyQualifiedName~RunGatesScriptTests)"` (`3.14-dev-test-3.log`) | A | 0 | 34 testow, 34 passed, 0 failed, 0 skipped, 53,8 s; czerwonych brak |
| to samo polecenie po poprawce z przegladu (`3.14-dev-test-6.log`) | B | 0 | 34 passed, 0 failed, 0 skipped, 58,3 s; czerwonych brak. Drugi bieg wynika z reguły „po zmianie kodu uruchom ponownie” (poprawka z Review Triage Log); AC 7 spelnione tez przez bieg 1 |

Pelnej bramki dev nie uruchomil (brief; bramka ok. 20 min, uruchamia ja Epic Lead). Dev nie zmienil nic poza `tools/check-audio-tiles.ps1`, `tools/coverage-map.json`, `deferred-work.md` i tym planem, wiec `-Ref` bramki nie byl potrzebny. Oczekiwane linie bramki scalajacej: `RUNNER selftest passed=2300`, `MAP covered=2 live-only=138 gap=16`.

Live (not-applicable: live checks off): oba punkty z listy powyzej maja wynik `not-applicable`, powod `live checks off`.

## Auto Run Result
Status: built (etap dev, bmad-build-auto `3.14 full`, 2026-12-05, ran on ALDER, baza `88d4e630214396544884baf7de7d2d9bbacf3aff`). Ponizej wynik etapu planu (status wtedy: ready-for-dev):

Status: ready-for-dev. Etap planu (bmad-build-auto, `3.14 full. Halt after planning.`), 2026-12-04, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `88d4e630214396544884baf7de7d2d9bbacf3aff`. Plan przeszedł bramkę READY FOR DEVELOPMENT bez poprawek; route `full` (pinned), risk `medium` (z wpisu; przegląd nie pokazał więcej). Warnings: brak.

Decyzje (auto), szczegóły w Design Notes: 10 kroków z części nagłówka (`install`, `start`, `home`, `moonlight`, `web`, `end`, `K`, `D`, `T`, `isolation`); wynik części z licznika `$problems`, części przełączeń po wszystkich przejściach (`FAIL` przy problemie w dowolnym przejściu, `COULD-NOT-RUN` bez zakończenia); zastępstwo daje `NOT-APPLICABLE` z powodem `limit`, `no-session`, `no-profile` albo `no-hardware:moonlight-host` (czysta funkcja `Get-PassStepResult`); kroki drugiego trybu (`-CrashRecovery` albo przełączenia) `NOT-APPLICABLE` bez powodu; linie `STEP` przed każdym `VERDICT could not run` najwyższego poziomu przez `Write-RunSteps` w bloku (reguła `lock-required` nie przyjmuje rzucającego `Stop-CouldNotRun`); `$ExcludedSteps` znika, `Get-VerdictProblems` z pustą listą domyślną; 21 nowych przypadków (140 `CASE` na edycję); 10 pozycji mapy `live-only` (powód: dźwięk i prawdziwe aplikacje), `K`, `D`, `T` z `run` `-CrashRecovery`; nowy wpis `DW-NEW-3.14-1` (dwa wykluczające się tryby w żywym biegu; owner epic-zywy-bieg-raz-na-epike). Dev nie uruchamia pełnej bramki. Etap planu nie uruchomił `dotnet test`, bramki ani żywego checku; pełne wyjście biegów planu: `%TEMP%\mediastation-briefs\3.14-plan-test-1..2.log` (czerwonych testów brak).

### Wynik etapu dev (2026-12-05)
Status: built. Ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `88d4e630214396544884baf7de7d2d9bbacf3aff`.

- Zmiana: `tools/check-audio-tiles.ps1` ma `$Steps` (10 kroków), linie `STEP` z `Write-RunSteps` (też przed sześcioma wyjściami `VERDICT could not run` najwyższego poziomu), wynik części przełączeń z `Get-PassStepResult`, self-test na `Write-CaseResult` (140 przypadków: 119 + 11 `pass step:` + 10 `steps:`), bez `$ExcludedSteps`.
- Pliki: `tools/check-audio-tiles.ps1` (kroki, funkcje, okablowanie, self-test, nagłówek), `tools/coverage-map.json` (10 pozycji `live-only`, razem 156), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (`DW-NEW-3.14-1`), ten plan.
- Commity: `f0bb9cfc93749a7f71df2c09969ef1cc93fa23a6` (zmiana), `42e54c6d94edac0541d70e9dd582ac7651104b3a` (poprawka z przeglądu), plus commit planu na końcu etapu.
- Przegląd (thorough, 4 soczewki): 20 ustaleń, 1 poprawka (`low`), 1 odroczone (`medium`, znane DW-431, wpis w `deferred`), 18 odrzuconych z powodami w `## Review Triage Log`. Poprawki z `high`: 0; z `medium`: 0. `followup_review_recommended: false`.
- Weryfikacja: wszystkie polecenia z `## Verification` zielone na commicie `42e54c6` (self-test 5.1 i pwsh: 140 `CASE PASS`, 0 `CASE FAIL`, 1,1 s; AST i okablowanie `PASS`, ujemny `FAIL` z `missing=[K]`; `check-checks-module -NoDesktop` w obu edycjach exit 0; mapa `MAP covered=2 live-only=138 gap=16` i `MAPTEST PASS`, `SELFTEST PASS: 86 cases`, kopie `a`/`b` exit 1, `c` exit 0; `dotnet test` filtr bez Desktop: 34 z 34, 0 czerwonych, 0 pominiętych). Logi: `%TEMP%\mediastation-briefs\3.14-dev-test-1..6.log`, `3.14-dev-wiring.log`, `3.14-dev-cm-pwsh.log`, `3.14-dev-cm-51.log`. Każdy punkt „Live” jest `not-applicable`, powód `live checks off`. Pełnej bramki dev nie uruchomił (Epic Lead).
- Ryzyka: okablowanie kroków nie ma testu w repo (DW-431, jednorazowy skrypt AST); żywy bieg wyłączony, więc wiersz `STEP` na prawdziwym biegu nie był widziany. Oczekiwane linie bramki scalającej: `RUNNER selftest passed=2300`, `MAP covered=2 live-only=138 gap=16`.
