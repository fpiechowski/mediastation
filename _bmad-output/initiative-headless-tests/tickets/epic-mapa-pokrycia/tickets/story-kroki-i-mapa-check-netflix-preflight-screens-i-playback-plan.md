---
title: 'Kroki i mapa: check-netflix-preflight, -screens i -playback'
type: feature
ticket: 15
created: '2026-12-05'
status: built
baseline_revision: 'f6519037b003dce05d14b32e415a319f95172270'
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
      Okablowanie linii STEP (Start-StepPart, Complete-StepPart, -StepReason, wyrażenie -Asked, wiersz cleanup w finally) w check-netflix-preflight, -screens i -playback nie ma testu w repo; sprawdza je tylko jednorazowy skrypt AST.
    evidence: |-
      Skrypty 3.15-wiring.ps1 i 3.15-playback-steps.ps1 leżą w %TEMP%, nie w repo, i nie biegną w bramce. Brak szwu -Io (DW-431) i Boundaries planu zakazują nowego testu w tym tickecie. Usunięcie jednego Complete-StepPart albo -StepReason zostawia wszystkie self-testy zielone, a żywy bieg drukuje zły wynik kroku.
    location: >-
      tools/check-netflix-screens.ps1, tools/check-netflix-playback.ps1, tools/check-netflix-preflight.ps1
    severity: low
  - summary: >-
      Kopia Write-RunSteps i Get-NetflixStepReason w check-netflix-playback.ps1 nie ma testu w repo, bo check nie ma -SelfTest (lista LiveOnly).
    evidence: |-
      Kopia w screens ma 16 przypadków self-testu, kopia w playback tylko jednorazowy skrypt dev. Rozjazd kopii (reguła w jednej, nie w drugiej) nie zmienia żadnego testu na czerwono.
    location: >-
      tools/check-netflix-playback.ps1 (Write-RunSteps, Get-NetflixStepReason)
    severity: low
---

<intent-contract>

## Intent

**Problem:** `tools/check-netflix-preflight.ps1`, `tools/check-netflix-screens.ps1` i `tools/check-netflix-playback.ps1` nie deklarują `$Steps` i nie drukują linii `STEP`. Self-testy dwóch pierwszych drukują stare formaty (`PASS: ...`, `ok   ...`, `FAIL ...`), więc bramka nie ma ich przypadków w inwentarzu, a mapa nie ma pozycji ich kroków (AD-22, R1).

**Approach:** Każdy check dostaje literał `$Steps` z krokami, które dziś numeruje albo opisuje jego nagłówek (Design Notes), i drukuje jedną linię `STEP` na krok przez jedną lokalną funkcję z faktów biegu (wzór 3.10 i 3.14). Self-testy preflight i screens przechodzą na `Write-CaseResult` i dostają przypadki `steps:` (i `reason:` w screens). Playback nie ma `-SelfTest` (lista `LiveOnly`). `tools/coverage-map.json` dostaje 22 pozycje.

## Boundaries & Constraints

**Always:**
- Kod, komentarze i wyjście po angielsku, ASD-STE100. Nowy tekst tylko ASCII. `check-netflix-screens.ps1`, `check-netflix-playback.ps1` i mapa zostają ASCII, CRLF, bez BOM. `check-netflix-preflight.ps1` zostaje UTF-8 bez BOM, CRLF: jego dzisiejsze bajty spoza ASCII (`należy` w linii 78) zostają bez zmiany. Skrypty działają w Windows PowerShell 5.1 i w pwsh 7.
- Literały (raz, na najwyższym poziomie skryptu, stałe teksty):
  - preflight: `$Steps = @('profile', 'attached', 'window', 'address', 'sound')`, zaraz po `Import-Module`;
  - screens: `$Steps = @('1', '2', '3', '4', '5', '6', '7', '8', '9', 'cleanup')`, zaraz po `Import-Module` (linia 70);
  - playback: `$Steps = @('1', '2', '3', '4', '5', '6', 'cleanup')`, zaraz po `Import-Module` (linia 57).
  Żadna inna zmienna najwyższego poziomu nie ma nazwy `$steps` (PowerShell nie rozróżnia wielkości liter).
- **Preflight:** przed `if ($SelfTest)` dwie linie importu modułu, te same co w screens (linie 68–70: `PSModulePath`, potem `Import-Module ... -Force -DisableNameChecking`), potem `$Steps` i `$stepLedger` (HashSet ordinal). Nowa czysta funkcja **`Write-PreflightSteps -Reasons [string[]] -Asked [bool] -Ledger`** (jedyne wyjście to 5 linii `STEP`, każdy krok ma jawne `Write-StepResult -Id '<krok>' ...` ze stałym id). Reguła na tekstach powodów (`StartsWith`, ordinal):
  - `profile`: `FAIL`, gdy powód zaczyna się od `brak procesu Edge z profilem ` albo od `ProfileDir `;
  - `attached`: `FAIL` przy `brak appWindowAttached dla netflix` albo przy powodzie, który zaczyna się od `appWindowAttached rootPid `;
  - `window`: `FAIL` przy `attached window is not owned by the netflix profile` albo `okno Edge jest niewidoczne`; inaczej `COULD-NOT-RUN` bez powodu, gdy jest `brak appWindowAttached dla netflix` (okna nie dało się ocenić);
  - `address`: `FAIL` przy `brak adresu lub tytulu wskazujacego netflix.com`;
  - `sound`: przy `operator did not confirm visible and audible playback`: `FAIL`, gdy `-Asked`, inaczej `NOT-APPLICABLE needs-person`;
  - powód spoza tej listy: każdy krok, który byłby `PASS`, `NOT-APPLICABLE` albo `COULD-NOT-RUN`, dostaje `FAIL` (nieznany problem nie znika);
  - reszta: `PASS`.
  W `Invoke-Preflight` jedno wywołanie `Write-PreflightSteps -Reasons @($result.reasons) -Asked ([bool]$PlaybackConfirmed -or -not $NonInteractive) -Ledger $stepLedger` zaraz po `$result | ConvertTo-Json -Depth 5`, przed `if ($result.ready)`.
- **Screens i playback, wspólne zmienne** (najwyższy poziom, obok `$problems`): `$stepLedger` (HashSet ordinal), `$stepResults` (`Dictionary[string,string]` ordinal), `$stepsFailed`, `$stepsDone` (HashSet ordinal), `$script:stepOpen = ''`, `$script:partAt = 0`; w playback także `$stoppedNotApplicable = $false` (przed `try`).
- **Wspólne funkcje** (w każdym z dwóch checków jego własna kopia, ta sama logika, inne id kroków):
  - `Get-NetflixStepReason -Text` (czysta): `StartsWith` ordinal: `the Netflix limit screen is showing` → `limit`; `limit was seen` → `limit`; `no Netflix session` → `no-session`; inny tekst → `''`.
  - `Write-RunSteps -Results -Failed -Done -Open -StoppedNotApplicable -Reason -Ledger` (czysta, puste kolekcje domyślnie; jedyne wyjście to linie `STEP`; każdy krok ma jawne `Write-StepResult -Id '<krok>' ...` ze stałym id). Reguła na krok, pierwsza pasująca: w `-Failed` → `FAIL`; w `-Results` → ta wartość, bez powodu; `-ceq -Open` → `NOT-APPLICABLE` z `-Reason` przy `-StoppedNotApplicable`, inaczej `FAIL`; w `-Done` → `PASS`; przy `-StoppedNotApplicable` → `NOT-APPLICABLE` z `-Reason`; reszta → `COULD-NOT-RUN` z `-Reason`. Pusty `-Reason` to linia bez powodu.
  - `Start-StepPart -Id` (`$script:stepOpen = $Id`, `$script:partAt = $problems.Count`) i `Complete-StepPart -Id` (krok do `$stepsFailed`, gdy `$problems.Count -gt $script:partAt`; krok do `$stepsDone`; `$script:stepOpen = ''`), po funkcji `Problem`.
  - `Stop-CouldNotRun` dostaje `[string]$StepReason = ''` i jako pierwszą instrukcję `Write-RunSteps -Reason $StepReason -Ledger $stepLedger`; `Write-Host "VERDICT not applicable: $Reason"` i `exit 2` zostają, `exit 2` jest ostatnią instrukcją ciała. Powody wywołań (screens 512–534, playback 563–582): lock → `-StepReason 'lock'`; „no profile to copy” → `'no-profile'`; „`$sourceProfile` is in use”, „MediaStation is already running”, „port ... is already listening” → `'busy'`; reszta (brak pliku, osierocony `apps.json.restore-bak`, brak klawisza) bez powodu.
- **Okablowanie screens** (numery na `f651903`):
  - krok `1`: `Start-StepPart -Id '1'` jako pierwsza instrukcja `try` (przed `Note "install copy ..."`, 546); `Complete-StepPart -Id '1'` po bloku `if ($gate) {...} else {...}` (598), potem `if (-not $gate) { $stepResults['1'] = 'NOT-APPLICABLE' }`;
  - kroki `2`–`8`: `Complete-StepPart` poprzedniego zakresu jest zaraz przed `Start-StepPart` następnego; `Start-StepPart -Id '<n>'` stoi bezpośrednio przed komentarzem `# <n>. ...` kroku (600, 615, 631, 654, 673, 708, 721); każdy zakres kończy się `Complete-StepPart` przed komentarzem następnego kroku; krok `6`: po `Complete-StepPart -Id '6'` instrukcja `if (-not $hasProgress) { $stepResults['6'] = 'NOT-APPLICABLE' }`;
  - krok `9`: `Start-StepPart -Id '9'` przed komentarzem `# 9. Home ...` (743), `Complete-StepPart -Id '9'` jako ostatnia instrukcja `try` (po linii 791);
  - `catch`: pierwsza instrukcja `if ($script:stepOpen.Length -gt 0 -and $problems.Count -gt $script:partAt) { [void]$stepsFailed.Add($script:stepOpen) }`; `$script:stepOpen` zostaje bez zmiany;
  - `cleanup`: pierwsza instrukcja zewnętrznego `finally` to `$cleanupAt = $problems.Count`, ostatnia (po bloku `if (Test-Path -LiteralPath $installRoot)`) to `$stepResults['cleanup'] = if ($problems.Count -gt $cleanupAt) { 'FAIL' } else { 'PASS' }`;
  - jedno wywołanie `Write-RunSteps -Results $stepResults -Failed $stepsFailed -Done $stepsDone -Open $script:stepOpen -StoppedNotApplicable ($script:notApplicable.Length -gt 0) -Reason (Get-NetflixStepReason -Text $script:notApplicable) -Ledger $stepLedger` po `Add-Jsonl ... stage = 'summary'` (822), przed `Write-Host ''`.
- **Okablowanie playback** (numery na `f651903`):
  - krok `1`: `Start-StepPart -Id '1'` jako pierwsza instrukcja `try` (przed 597); `Complete-StepPart -Id '1'` po `[array]::Reverse($cards)` (639);
  - pętla: `Start-StepPart -Id '2'` zaraz po `$visited++` (645); `Complete-StepPart -Id '2'` przed każdym z dwóch `continue` gałęzi „no fact” (659) i „skipped” (678); przed `Test-Fact` (681) `if ($kind -ceq 'film') { Complete-StepPart -Id '2'; Start-StepPart -Id '5' }`; w gałęzi filmu `Complete-StepPart -Id '5'` przed `continue` (686); po `$episodeDone = $true` (690) `Complete-StepPart -Id '2'; Start-StepPart -Id '3'`; przed `Note '=== 4. final fact ==='` (695) `Complete-StepPart -Id '3'; Start-StepPart -Id '4'`; po ostatnim `Go-Browse -App $app` pętli (697) `Complete-StepPart -Id '4'`;
  - po linii 705: `if (-not $episodeDone) { foreach ($id in '2', '3', '4') { $stepResults[$id] = 'NOT-APPLICABLE' } }` i `if (-not $filmDone) { $stepResults['5'] = 'NOT-APPLICABLE' }` (pętla po stałych id nie woła `Write-StepResult`);
  - krok `6`: `Start-StepPart -Id '6'` przed komentarzem `# 6. The verdict ...` (707), `Complete-StepPart -Id '6'` jako ostatnia instrukcja `try` (po 734);
  - `catch`: pierwsze instrukcje to ta sama linia `$stepsFailed` co w screens i `$stoppedNotApplicable = $_.Exception.Message.StartsWith('not applicable:')`; reszta `catch` bez zmiany;
  - `cleanup`: jak w screens (zewnętrzny `finally`, 740–764);
  - w bloku `if (Test-Leak ...)` (778) nowa pierwsza instrukcja `[void]$stepsFailed.Add('6')`;
  - jedno wywołanie `Write-RunSteps -Results $stepResults -Failed $stepsFailed -Done $stepsDone -Open $script:stepOpen -StoppedNotApplicable $stoppedNotApplicable -Reason $(if ($stoppedNotApplicable) { Get-NetflixStepReason -Text $script:notApplicable } else { '' }) -Ledger $stepLedger` po `Add-Jsonl -Record $summaryRecord` (783), przed `Write-Host ''`.
- **Self-test preflight:** trzy dzisiejsze sprawdzenia z `throw` stają się przypadkami `state: ...` (nazwy w I/O Matrix), z tymi samymi warunkami. Każdy przypadek drukuje `Write-CaseResult` (`PASS`, albo `FAIL` z `-Detail`) z jednym ledgerem na bieg. Linia `PASS: Netflix preflight self-test ...` znika; na końcu `self-test OK` i `exit 0`, albo `<n> self-test case(s) failed` i `exit 1`. Nowe przypadki `steps:` z I/O Matrix łapią linie przez `& { ... } 6>&1` (świeży ledger), porównują je z listą oczekiwaną w kolejności `$Steps` i sprawdzają przez `Get-StepLineProblems -Steps $Steps` (bez problemów). Fakty biorą z `Test-NetFlixPreflightState` na sztucznych stanach self-testu.
- **Self-test screens:** pętla przypadków drukuje `Write-CaseResult -Name $case.name -Result 'PASS'` w miejscu `ok   <nazwa>` i `Write-CaseResult -Name $case.name -Result 'FAIL' -Detail "[<problemy>]"` w miejscu `FAIL <nazwa>: [...]`, z jednym ledgerem na bieg. Nazwy 18 dzisiejszych przypadków, linie `info: ...`, `SELFTEST PASS: <n> cases`, `SELFTEST FAIL: <f> of <n>` i kody wyjścia zostają. Nowe przypadki `reason:` i `steps:` (I/O Matrix) w tej samej tabeli `$cases`, przed blokiem `if ($hasNode)`; `steps:` jak w preflight (`6>&1`, lista oczekiwana, `Get-StepLineProblems`).
- `.DESCRIPTION` każdego checku dostaje akapit „Steps (AD-22)”: kroki, reguła wyniku, powody, miejsce linii, „tools/coverage-map.json has an item for each step”; w playback też „The check has no -SelfTest (it is on the LiveOnly list of CheckInventoryTests)”. `.PARAMETER SelfTest` screens i opis `-SelfTest` w nagłówku preflight dostają zdanie o liniach `CASE`. Reszta nagłówków bez zmian.
- `tools/coverage-map.json`: 22 pozycje z tabeli w Design Notes, na końcu `items`. `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: jeden wpis `DW-NEW-3.15-1` na końcu (treść w Design Notes).

**Never:**
- Bez zmiany tego, co krok robi i sprawdza: te same działania, problemy i ich teksty, notatki, rekordy `measurements.jsonl`, wyjście JSON preflight, kody wyjścia (0, 1, 2), te same linie `VERDICT ...`, `step not applicable: ...`, `limit: ...`. Bez zmiany ciał `Test-NetFlixPreflightState`, `Wait-Screen`, `Wait-Browse`, `Get-SequenceMismatch`, `Test-Fact`, `Test-Playing`, `Restore-Position`, `Measure-FinalFact`, `Test-Leak`.
- Bez przenoszenia instrukcji między `try`, `catch` i `finally` i bez nowych `try`. Bez zmiany kolejności kroków.
- Bez `-SelfTest` w playback (lista `LiveOnly` zostaje). Bez nowego kroku bramki, nowego testu xUnit, zmiany `tools/run-gates.ps1`, `tools/MediaStation.Checks.psm1`, `tools/coverage-map.schema.md`, `tools/check-checks-module.ps1`, `tools/test-coverage-map.ps1`, `tests/`, innych checków, `AGENTS.md` i architektury.
- Bez szwu `-Io` (DW-431), bez zamykania DW-429, DW-430, DW-431, DW-432, DW-433, bez lintu na zagnieżdżone `$steps` (3.22).
- Bez pozycji `covered` i `excluded` (Design Notes). Bez `$ExcludedSteps` (żaden z trzech checków go nie ma).
- Bez pól `tracker_id`/`remote` i narzędzi trackera.
- Bez żywego checku (bieg bez `-SelfTest`), aplikacji, Edge z oknem i niczego na Netflix: live checks off. Bez pełnej bramki w etapie dev (Verification).

## I/O & Edge-Case Matrix

**Preflight** (`-SelfTest`, 5.1 i pwsh; stany: `ok` = `$okEntries` i `$okProc` self-testu, `bad` = sam wpis `audioRuleApplied`, bez procesów; `wrong` = `$wrongTitle`; kolejność linii: `profile`, `attached`, `window`, `address`, `sound`):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `state: a ready state is ready` | `ok`, `Playback` true | `ready` true | inny wynik: `CASE FAIL` z powodami |
| `state: no process, no attach and no confirmation is blocked` | `bad`, `Playback` false | `ready` false, co najmniej 2 powody | jw. |
| `state: Netflix evidence from a different window is not accepted` | `wrong`, `Playback` true | `ready` false | jw. |
| `steps: a ready state` | powody `ok`, `Asked` true | 5 × `PASS` | inna lista: `CASE FAIL` z listą i oczekiwaną |
| `steps: no process, no attach and nobody asked` | powody `bad`, `Asked` false | `profile FAIL`, `attached FAIL`, `window COULD-NOT-RUN`, `address FAIL`, `sound NOT-APPLICABLE needs-person` | jw. |
| `steps: the person did not confirm` | powody `ok` z `Playback` false, `Asked` true | 4 × `PASS`, `sound FAIL` | jw. |
| `steps: Netflix evidence from a different window` | powody `wrong`, `Asked` true | `address FAIL`, reszta `PASS` | jw. |
| `steps: a hidden window` | `ok` z `Visible` false, `Asked` true | `window FAIL`, reszta `PASS` | jw. |
| `steps: a wrong ProfileDir` | powody `ok` + `ProfileDir musi wskazywac profiles\\netflix`, `Asked` true | `profile FAIL`, reszta `PASS` | jw. |
| `steps: an unknown reason` | powody `@('x')`, `Asked` true | 5 × `FAIL` | jw. |

Razem 10 linii `CASE` na edycję.

**Screens** (`-SelfTest`, 5.1 i pwsh). `reason:` (`Get-NetflixStepReason`):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `reason: the limit screen` | `the Netflix limit screen is showing: too many screens in use` | `limit` | inny kod: `CASE FAIL` z kodem |
| `reason: limit seen in a wait` | `limit was seen while waiting for modal in step modal: too many screens in use` | `limit` | jw. |
| `reason: no Netflix session` | `no Netflix session in profiles\netflix: the copy shows the login page` | `no-session` | jw. |
| `reason: the profile gate has no code` | `the profile gate is still showing after 8 clicks` | `''` | jw. |
| `reason: no cards has no code` | `no cards within 60s (last screen: other)` | `''` | jw. |

`steps:` (`Write-RunSteps`; `F` = `-Failed`, `R` = `-Results`, `D` = `-Done`, `O` = `-Open`, `NA` = `-StoppedNotApplicable`; „1–9” = kroki `1` do `9`):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `steps: a full run` | `D` 1–9, `R` `cleanup` `PASS` | 10 × `PASS` | inna lista: `CASE FAIL` z listą i oczekiwaną |
| `steps: no gate and no progress card` | jw., `R` `1`, `6` `NOT-APPLICABLE` | `1`, `6 NOT-APPLICABLE`, reszta `PASS` | jw. |
| `steps: a problem in step 3` | jak pełny, `F` `3` | `3 FAIL`, reszta `PASS` | jw. |
| `steps: run aborted in step 4` | `D` 1–3, `O` `4`, `R` `cleanup` `PASS` | `1`–`3 PASS`, `4 FAIL`, `5`–`9 COULD-NOT-RUN`, `cleanup PASS` | jw. |
| `steps: the limit screen in step 5` | `D` 1–4, `O` `5`, `NA`, `Reason` `limit`, `R` `cleanup` `PASS` | `1`–`4 PASS`, `5`–`9 NOT-APPLICABLE limit`, `cleanup PASS` | jw. |
| `steps: no session at the start` | `O` `1`, `NA`, `Reason` `no-session`, `R` `cleanup` `PASS` | `1`–`9 NOT-APPLICABLE no-session`, `cleanup PASS` | jw. |
| `steps: a problem before a limit in the same step` | `D` `1`, `F` `2`, `O` `2`, `NA`, `Reason` `limit`, `R` `cleanup` `PASS` | `1 PASS`, `2 FAIL`, `3`–`9 NOT-APPLICABLE limit`, `cleanup PASS` | jw. |
| `steps: a cleanup problem` | `D` 1–9, `R` `cleanup` `FAIL` | `1`–`9 PASS`, `cleanup FAIL` | jw. |
| `steps: lock` / `steps: busy` / `steps: a missing file` | brak faktów, `Reason` `lock` / `busy` / `''` | 10 × `COULD-NOT-RUN lock` / `busy` / bez powodu | jw. |

Razem linii `CASE` na edycję: 34 z `node` (18 + 5 + 11), 32 bez `node`.

**Playback** (bez `-SelfTest`): jednorazowy skrypt dev (Verification) wykonuje funkcje `Get-NetflixStepReason` i `Write-RunSteps` z AST playback na tej samej macierzy, z krokami `1`–`6` i `cleanup` (np. `run aborted in step 4`: `1`–`3 PASS`, `4 FAIL`, `5`, `6 COULD-NOT-RUN`, `cleanup PASS`; `no episode and no film`: `R` `2`–`5` `NOT-APPLICABLE`, `D` `1`, `2`, `6` → `1 PASS`, `2`–`5 NOT-APPLICABLE`, `6`, `cleanup PASS`; `a leak`: `F` `6` → `6 FAIL`).

Żywy bieg (tylko kontrakt, `not-applicable`: live checks off): po jednej linii `STEP` na krok przed `Evidence:` i `VERDICT` (screens, playback), przed kodem wyjścia (preflight); w każdym wyjściu `Stop-CouldNotRun` linie `STEP` przed linią `VERDICT not applicable`.

</intent-contract>

## Code Map

Numery linii na `f651903`.

- `tools/check-browserhost-action.ps1` (64–65 `$Steps`, 121–140 `Write-MissingSteps` i `Stop-CouldNotRun` z `-StepReason`, 572) i `tools/check-audio-tiles.ps1` (`Write-RunSteps`, `Start-PassPart`, `Complete-PassPart`, przypadki `steps:` z `6>&1`, `Expect` na `Write-CaseResult`) -- wzór 3.10 i 3.14, bez zmian.
- `tools/MediaStation.Checks.psm1` -- tylko użycie: `Write-StepResult` (1599; rzuca przy złym polu i przy drugiej linii w ledgerze; powody z listy 1581 i `no-hardware:<rodzaj>`), `Get-StepLineProblems` (1614), `Write-CaseResult` (1661; `-Detail` tylko z FAIL; rzuca przy drugiej nazwie w ledgerze). Wszystkie trzy są eksportowane (1711).
- `tools/check-netflix-preflight.ps1` (171 linii, UTF-8 bez BOM, CRLF; bez importu modułu dziś):
  - nagłówek 1–12 (opis `-SelfTest` w linii 11); `param` 13–20; `$ErrorActionPreference` 22 (import, `$Steps`, `$stepLedger` po nim).
  - `Test-NetFlixPreflightState` 56–106: powody 68, 74, 78 (non-ASCII), 84, 85, 95, 97; bez zmian.
  - `Invoke-Preflight` 131–150: powód `ProfileDir` 143; `ConvertTo-Json` 147 (wywołanie `Write-PreflightSteps` po nim); exit 148–149.
  - Self-test 152–169 (trzy `throw` 160, 162, 166; linia `PASS:` 167).
- `tools/check-netflix-screens.ps1` (840 linii):
  - `.DESCRIPTION` 6–44 (kroki 17–41; akapit „Steps (AD-22)” po 44); `.PARAMETER SelfTest` 46–50.
  - Import 68–70 (`$Steps` po 70); `$problems` 100, `$notApplicableSteps` 101 (zmienne kroków obok).
  - `Stop-CouldNotRun` 127; `Stop-NotApplicable` 129–134 (bez zmian); `Problem` 136 (`Start-StepPart`, `Complete-StepPart` po nim).
  - Nowe `Get-NetflixStepReason`, `Write-RunSteps` przed `Invoke-SelfTest` (435). Self-test 435–507: `$cases` 471–488 (nowe przypadki po 487), node 489–495, pętla 497–503.
  - Wyjścia `Stop-CouldNotRun` 512–520, 523 (lock), 524 (profil), 525–528, 534.
  - `try` 545–792 (kroki jak w Boundaries); `catch` 793–795; `finally` 796–820; summary 822; `Write-Host ''` 824; werdykt 826–840.
- `tools/check-netflix-playback.ps1` (799 linii, bez `-SelfTest`):
  - `.DESCRIPTION` 6–35 (kroki 18–32; akapit „Steps (AD-22)” po 35).
  - Import 55–57 (`$Steps` po 57); `$problems` 92.
  - `Stop-CouldNotRun` 118; `Problem` 127. Nowe `Get-NetflixStepReason`, `Write-RunSteps` przed `Stop-CouldNotRun` albo zaraz po `Problem`.
  - Wyjścia `Stop-CouldNotRun` 563–568, 571 (lock), 572 (profil), 573–576, 582.
  - `try` 596–735 (krok 1 597–639; pętla 643–698; 700–705; krok 6 707–734); `catch` 736–739; `finally` 740–764; `Test-Leak` 767–774; leak 778–782; summary 783; `Write-Host ''` 785.
- `tools/coverage-map.json` -- 22 nowe pozycje na końcu `items` (dziś 156); ASCII, bez BOM, CRLF.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis `DW-NEW-3.15-1` po DW-436 (format pól jak DW-436; plik UTF-8, LF).
- `tools/test-coverage-map.ps1` -- tylko odczyt: `-MapPath`, `-InventoryDir`, `-SelfTest`; bijekcja z literałów `$Steps` (AST, najwyższy poziom); `run` musi zaczynać się od `tools/<check>.ps1`.
- `tools/check-checks-module.ps1` -- tylko odczyt: `$stopCommands` (260), `Get-LooseStopDefinitions` (322–331: ciało każdej definicji `Stop-CouldNotRun` musi mieć własne `exit`), `$foregroundChecks` (372–378, z screens i playback), `Get-LockGaps` i `Test-StopsWithTwo` (379–445: ciało `if` locka woła `Stop-CouldNotRun`, którego każda definicja ma `exit 2` w swoich instrukcjach), `module-calls-exported`. Lista `$preconditionScripts` nie ma tych checków.
- `tests/MediaStation.Core.Tests/CheckInventoryTests.cs` (17: `LiveOnly` z playback), `CoverageMapTestScriptTests.cs`, `RunGatesScriptTests.cs` -- tylko odczyt.
- `web/page/drivers/netflix/screens.test.ts`, `playback.test.ts`, `fixtures/` -- tylko odczyt: źródło powodów pozycji `gap` (jsdom, fixture'y).

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-netflix-preflight.ps1` -- import modułu, `$Steps`, `$stepLedger`, `Write-PreflightSteps`, wywołanie w `Invoke-Preflight`, self-test na `Write-CaseResult` z 10 przypadkami, nagłówek -- protokół kroków i `CASE` (AD-22).
- [x] `tools/check-netflix-screens.ps1` -- `$Steps` i zmienne kroków, `Get-NetflixStepReason`, `Write-RunSteps`, `Start-StepPart`, `Complete-StepPart`, `-StepReason` w `Stop-CouldNotRun` i w jego wywołaniach, okablowanie 10 kroków, pętla self-testu na `Write-CaseResult`, 16 nowych przypadków, nagłówek -- protokół kroków i `CASE` (AD-22).
- [x] `tools/check-netflix-playback.ps1` -- `$Steps` i zmienne kroków, te same funkcje, `-StepReason`, okablowanie 7 kroków, nagłówek -- protokół kroków (AD-22, `LiveOnly`).
- [x] `tools/coverage-map.json` -- 22 pozycje z tabeli Design Notes -- bijekcja kroków w teście mapy (R1).
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis `DW-NEW-3.15-1` -- bieg preflight w żywym biegu bez człowieka.
- [x] Ten plan -- liczby „po” z faktycznych biegów i zapis poleceń -- dowód.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when self-test preflight biegnie w 5.1 i w pwsh, then exit 0, 10 linii `CASE PASS`, każda nazwa raz, 0 `CASE FAIL`, 0 linii `STEP`, żadnej linii, która zaczyna się od `PASS` albo `FAIL `, i linia `self-test OK`.
- Given ta sama gałąź, when self-test screens biegnie w 5.1 i w pwsh, then exit 0, 34 linie `CASE PASS` (32 bez `node`), każda nazwa raz, 0 `CASE FAIL`, 0 linii `STEP`, żadnej linii, która zaczyna się od `ok `, `PASS ` albo `FAIL `, i linia `SELFTEST PASS: 34 cases`.
- Given ta sama gałąź, when biegnie polecenie AST z `## Verification` na trzech plikach, then każdy plik ma `declarations=1`, kroki jak w Boundaries, `missing=[]`, i `ASTSTEPS PASS`, exit 0; when to samo biegnie z `-Replace "Write-StepResult -Id 'sound'" -With "Write-StepResult -Id 'x'"`, then preflight ma `missing=[sound]`, `ASTSTEPS FAIL`, exit 1.
- Given ta sama gałąź, when biegnie jednorazowy skrypt dev funkcji playback (Verification), then każdy przypadek macierzy playback daje oczekiwane linie i `PLAYBACKSTEPS PASS`, exit 0.
- Given ta sama gałąź, when biegnie jednorazowy skrypt okablowania (Verification), then brak odstępstw od Boundaries i `WIRING PASS`.
- Given ta sama gałąź, when biegnie `tools/check-checks-module.ps1 -NoDesktop` w pwsh i w 5.1, then exit 0 i `All module cases passed.`; reguły `stop-functions`, `lock-callers`, `lock-required` i `module-calls-exported` zielone.
- Given ta sama gałąź i inwentarz `3.14-merge-gate\inventory`, when biegnie `tools/test-coverage-map.ps1` na mapie repo w 5.1 i w pwsh, then exit 0, `MAP covered=2 live-only=150 gap=26`, `MAPTEST PASS`; `tools/test-coverage-map.ps1 -SelfTest` w obu edycjach daje `SELFTEST PASS`, exit 0.
- Given ten sam inwentarz i kopie mapy w folderze tymczasowym, when kopia nie ma pozycji `check-netflix-screens#4` albo ma dodatkową pozycję `check-netflix-playback#7`, then test mapy daje exit 1 i jedną linię `FAIL` z tym id (`the step has no item in the map`, `the item has no step in a $Steps declaration`); kopia bez zmian daje exit 0.
- Given ta sama gałąź, when biegnie `git grep -n ExcludedSteps` na trzech checkach, then brak trafień (exit 1); when biegnie `git diff f651903 -- tools/check-netflix-preflight.ps1`, then linia z `należy` nie jest zmieniona, a plik nie ma BOM.
- Given ta sama gałąź, when biegnie raz polecenie `dotnet test` z `## Verification`, then exit 0, 0 testów czerwonych, 0 pominiętych; pełne wyjście w `3.15-dev-test-<k>.log`.
- Given biegi self-testów z AC 1 i 2, when porównać czas z biegami planu (preflight 0,4 s w 5.1 i 0,6 s w pwsh; screens 0,7 s i 1,4 s), then każdy rośnie najwyżej o ok. 2 s; więcej dev zapisuje w planie dla Epic Leada (nie porażka ticketu).

## Implementation Notes

Etap dev (bmad-build-auto, `3.15 full`), 2026-12-05, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `f6519037b003dce05d14b32e415a319f95172270`. Kod i mapa w jednym commicie `2d91ff0765f9da3750ee700160d1e7b23d353024`.

Pliki:
- `tools/check-netflix-preflight.ps1`: import modułu (te same dwie linie co w screens), `$Steps` (5), `$stepLedger`, `Write-PreflightSteps` (czysta; reguła prefiksów z Boundaries, nieznany powód daje `FAIL` kroków bez `FAIL`), wywołanie w `Invoke-Preflight` po `ConvertTo-Json`, self-test na `Write-CaseResult` (3 przypadki `state:` i 7 `steps:`), akapit „Steps (AD-22)” w nagłówku. Linia z `należy` i bajty spoza ASCII bez zmiany; plik bez BOM, CRLF.
- `tools/check-netflix-screens.ps1`: `$Steps` (10), zmienne kroków, `Get-NetflixStepReason`, `Write-RunSteps`, `Start-StepPart`, `Complete-StepPart`, `-StepReason` w `Stop-CouldNotRun` i w jego pięciu wywołaniach z powodem (`lock`, `no-profile`, trzy razy `busy`), okablowanie kroków `1`–`9` w `try`, pierwsza linia `catch`, `$cleanupAt` i wynik `cleanup` w zewnętrznym `finally`, jedno wywołanie `Write-RunSteps` po rekordzie `summary`; pętla self-testu na `Write-CaseResult`, 16 nowych przypadków (5 `reason:` i 11 `steps:`).
- `tools/check-netflix-playback.ps1`: to samo dla `$Steps` (7); części `2`–`5` w pętli tytułów według Boundaries (jeden `Start-StepPart -Id '2'`, cztery `Complete-StepPart -Id '2'`); `$stoppedNotApplicable` w `catch`; blok `Test-Leak` dodaje krok `6` do `$stepsFailed`; bez `-SelfTest`.
- `tools/coverage-map.json`: 22 pozycje na końcu `items` (12 `live-only`, w tym `check-netflix-preflight#sound` z `needsPerson`, i 10 `gap` z właścicielem `epic-kontrakt-strony-headless`); mapa ma 178 pozycji.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: wpis `DW-NEW-3.15-1` na końcu (bez numeru, brief).

Decyzje i uwagi z dev:
- Edycje plików `.ps1` i mapy przez skrypt, który zachowuje CRLF i brak BOM (jeden bajtowy odczyt, jedna zamiana, test liczby trafień równej 1); po edycji sprawdzone: bez BOM, `lf` = `crlf`, 0 bajtów spoza ASCII w screens, playback i mapie, 2 bajty (`ż`) w preflight jak przed zmianą.
- Szkic `Write-RunSteps` jest w obu checkach identyczny poza listą ośmiu wywołań `Write-StepResult` (jawne stałe id, bo AST bijekcji czyta tylko literały); `Get-NetflixStepReason` jest identyczny.
- Okablowanie sprawdza jednorazowy skrypt AST (`3.15-wiring.ps1`), funkcje playback jednorazowy skrypt (`3.15-playback-steps.ps1`); żaden nie jest testem w repo (DW-431). Pierwszy bieg okablowania dał jedną czerwoną linię: moje oczekiwanie kolejności `Start-StepPart` w skrypcie dev (`1,2,3,4,5,6`), a w tekście checku `Start-StepPart -Id '5'` stoi przed `'3'` (gałąź filmu jest pierwsza w pętli). Poprawiłem oczekiwanie w skrypcie dev (`1,2,5,3,4,6`) i kolejność wszystkich 15 wywołań części; kod checku bez zmiany. To zgodne z planem (`Complete-StepPart -Id '2'; Start-StepPart -Id '5'` przed `Test-Fact`).
- Bez zmiany: `tools/MediaStation.Checks.psm1`, `tools/coverage-map.schema.md`, `tools/run-gates.ps1`, `tools/check-checks-module.ps1`, `tools/test-coverage-map.ps1`, `tests/`, inne checki, `AGENTS.md`, architektura. Bez nowego testu xUnit i bez kroku bramki.
- Czas self-testów po zmianie (Stopwatch w jednym biegu): preflight 0,65 s w 5.1 i 1,39 s w pwsh (przed: 0,4 s i 0,6 s); screens 0,99 s i 1,65 s (przed: 0,7 s i 1,4 s). Wzrost najwyżej 0,8 s, w granicy 2 s z AC 11.
- Liczby po zmianie: preflight 5 kroków, 10 `CASE PASS` (przed: 1 linia `PASS: ...`); screens 10 kroków, 34 `CASE PASS` (przed: 18 linii `ok   ...`); playback 7 kroków, bez `-SelfTest`. Liczby z planu zgadzają się z biegami.
- Oczekiwane linie bramki scalającej bez zmiany względem planu: `RUNNER selftest passed=2626` i `MAP covered=2 live-only=150 gap=26`. Dev nie uruchomił bramki (plan i brief); `MAP covered=2 live-only=150 gap=26` potwierdził test mapy na inwentarzu `3.14-merge-gate`.

## Plan Change Log

## Review Triage Log

### 2026-12-05 — Review pass
- verdicts: 25 findings — high 0, medium 0, low 17, false 8, maybe-false 0
- findings:
  - `[low]` `[reject]` BH: Błąd w przerwie między częściami (playback: kod po pętli przed `Start-StepPart -Id '6'`) daje `FAIL` werdyktu bez kroku `FAIL` — w przerwach są tylko przypisania, które nie rzucają (`$missing`, `$stepResults[...]`, `Note`); naprawa dodaje gałąź do `catch` (więcej niż poprawka wprost), a plan zostawia `catch` poza dwiema liniami.
  - `[low]` `[defer]` BH: Okablowanie nie ma testu w repo (tylko jednorazowe skrypty w `%TEMP%`) — to DW-431 i Boundaries planu (bez szwu `-Io`, bez nowego testu); zapisane w `deferred` planu.
  - `[low]` `[reject]` BH: `Get-NetflixStepReason`, `Write-RunSteps`, `Start-StepPart`, `Complete-StepPart` skopiowane do screens i playback — decyzja planu („w każdym z dwóch checków jego własna kopia”): bijekcja AST czyta tylko literały, a `tools/MediaStation.Checks.psm1` jest w Never; przeniesienie to nowa powierzchnia.
  - `[low]` `[reject]` BH: Prefiksy tekstów powodów to literały w trzech miejscach, przeróbka tekstu producenta zmienia wynik — preflight kończy wtedy `FAIL` wszystkich kroków (głośno, nie po cichu), a `Get-NetflixStepReason` wraca do pustego powodu; naprawa (wspólna stała) dodaje powierzchnię w funkcjach, których Never zakazuje zmieniać.
  - `[low]` `[reject]` BH: Preflight: prefiksy `appWindowAttached rootPid ` i `attached window is not owned by the netflix profile` bez przypadku — jednorazowy skrypt `3.15-preflight-prefixes.ps1` (log `3.15-dev-preflight-prefixes.log`, 5.1 i pwsh) pokazał `attached FAIL` i `window FAIL` dla obu powodów; dodanie przypadków zmieniłoby liczbę 10 `CASE` z AC 1 i `RUNNER selftest passed=2626`.
  - `[false]` `[reject]` BH: Linie `STEP` po JSON preflight psują konsumenta, który czyta całe wyjście jako JSON — `git grep` po `check-netflix-preflight` poza `_bmad-output` i mapą nie znajduje żadnego wywołującego; AD-22 wymaga linii `STEP` w wyjściu checku.
  - `[low]` `[reject]` BH: `sound` `NOT-APPLICABLE needs-person` przy kodzie wyjścia 1, wpis DW z numerem `NEW`, pozycja mapy `run` bez parametrów czeka na `Read-Host` — to treść `DW-NEW-3.15-1` (owner `epic-zywy-bieg-raz-na-epike`); zmiana kodu wyjścia zmienia to, co check sprawdza (Never).
  - `[false]` `[reject]` BH: Plan po etapie dev jest nieaktualny (`Auto Run Result`, pola wyboru, logi) — naprawa edytuje plan tego buildu; `Auto Run Result` i logi uzupełnia Finalize tego kroku.
  - `[low]` `[reject]` BH: `dotnet test` węższy niż `dotnet test --filter "Category!=Desktop"` — AC 10 planu podaje to polecenie; dev uruchomił dodatkowo pełne `dotnet test --filter "Category!=Desktop"` raz (`3.15-dev-test-6.log`, wynik w `## Auto Run Result`), więc reguła z AGENTS.md jest spełniona bez zmiany kodu.
  - `[low]` `[reject]` BH: `RUNNER selftest passed=2626` zależy od `node` (34 przypadki z `node`, 32 bez) — plan podaje obie liczby (Design Notes i AC 2); maszyna bramki ma `node`.
  - `[false]` `[reject]` BH: Blok `Test-Leak` dodaje krok `6` do `$stepsFailed`, także gdy bieg stanął przed krokiem `6` — plan tak każe (wyciek to `FAIL` kroku `6`, bo skan dowodów to krok `6` z nagłówka), a wyciek zawsze daje `VERDICT FAIL`, więc `FAIL` kroku `6` zgadza się z werdyktem.
  - `[low]` `[reject]` BH: `catch` playback liczy `StartsWith('not applicable:')` dwa razy — kosmetyka; plan: „reszta `catch` bez zmiany”.
  - `[low]` `[reject]` BH: Nowe akapity nagłówków i komentarze nie trzymają ASD-STE100 (długie zdania) — ten sam styl ma scalony nagłówek `check-audio-tiles.ps1` z 3.14; brak nazwanej szkody, a przepisanie wymaga ponownego biegu całej weryfikacji.
  - `[low]` `[reject]` EC: Wyjątek poza otwartą częścią daje werdykt `FAIL` bez kroku `FAIL` — to samo co pierwszy wiersz Blind Huntera (przerwy zawierają tylko przypisania bez rzucania).
  - `[false]` `[reject]` EC: `Test-Leak` dodaje krok `6` przy stopie przed krokiem `6` — jak wiersz wyżej: plan tak każe, a wyciek daje `VERDICT FAIL`.
  - `[false]` `[reject]` EC: Krok `2` jest `NOT-APPLICABLE`, choć tytuły filmów przeszły część `2` — reguła planu `-Results` przed `-Done` i „brak odcinka daje `2`, `3`, `4` `NOT-APPLICABLE`”; krok `2` to fakt odcinka, film to krok `5`.
  - `[false]` `[reject]` EC: Nieznany powód z `-Asked` fałszywym zamienia `sound` z `NOT-APPLICABLE needs-person` na `FAIL` — reguła planu mówi, że nieznany powód daje `FAIL` każdemu krokowi, który nie jest `FAIL` (nieznany problem nie znika); przypadek `steps: an unknown reason`.
  - `[low]` `[reject]` EC: `Read-Host` bez konsoli rzuca i nie ma linii `STEP` — „znany kształt” z Design Notes (wyjątek przed `try`); Never zakazuje nowych `try`.
  - `[low]` `[reject]` VG: Brak przypadku dla prefiksów `rootPid` i „window is not owned” — jak wiersz Blind Huntera o prefiksach: bieg jednorazowy pokazał poprawne linie; nowe przypadki zmieniłyby liczby z AC.
  - `[low]` `[reject]` VG: Tekst powodu `ProfileDir ...` z `Invoke-Preflight` jest literałem skopiowanym w przypadku — przypadek sprawdza regułę na tekście producenta; wspólna stała zmieniłaby `Invoke-Preflight` poza zakres (JSON i powody bez zmiany).
  - `[low]` `[defer]` VG: Kopia `Write-RunSteps` i `Get-NetflixStepReason` w playback nie ma testu w repo (brak `-SelfTest`, `LiveOnly`) — Boundaries i AD-20; sprawdza ją jednorazowy skrypt, zapis w `deferred` planu (DW-431).
  - `[low]` `[defer]` VG: Okablowanie (`Start-StepPart`, `-StepReason`, wyrażenie `-Asked`) bez testu w gate — to samo co drugi wiersz Blind Huntera (DW-431); zapisane w `deferred` planu.
  - `[false]` `[reject]` IA: Brak pozycji `epic-luki-mapy` (czytanie D1) — reguła z 3.8–3.14: `gap` tylko gdy test bez pulpitu sprawdza całą obserwację; kroki spoza strony Netflixa obserwują prawdziwe procesy, okna, log i konto, więc są `live-only` (Design Notes).
  - `[low]` `[defer]` IA: Powierzchnia testów to funkcje czyste, a okablowanie ścieżki żywej nie ma testu w repo — jak drugi wiersz Blind Huntera (DW-431); zapisane w `deferred` planu.
  - `[false]` `[reject]` IA: Wspólny komentarz i `verify` ticketów 7–19 nie są w diffie — plan je spełnia: self-test w 5.1 i pwsh, test mapy i przypadek ujemny na kopii, `dotnet test --filter "Category!=Desktop"`, pozycje żywe `not-applicable` (`live checks off`); bramkę uruchamia Epic Lead.


## Design Notes

**Decyzje (2026-12-05 (auto), Plan 3.15, ran on ALDER):**
- Kroki z nagłówków. Preflight nie numeruje kroków; nagłówek wymienia pięć warunków (proces Edge z profilem, wpis `appWindowAttached`, widoczne okno, adres albo tytuł netflix.com, potwierdzenie osoby), więc pięć kroków. Screens i playback numerują kroki 1–9 i 1–6. Oba opisują też w nagłówku sprzątanie w `finally` (kopia profilu, kopia instalacji, `apps.json`); problem `cleanup: ...` daje dziś `VERDICT FAIL`, więc dostaje krok `cleanup` (wzór `isolation` w 3.14). Bez tego kroku linie `STEP` byłyby same `PASS` przy werdykcie FAIL.
- Preflight: wynik kroku z tekstów powodów, bo `Test-NetFlixPreflightState` zwraca tylko listę tekstów, a jego ciało i wyjście JSON zostają (Never). Tekst spoza listy daje `FAIL` każdego kroku bez `FAIL`, więc nowy powód bez kroku nie ukryje porażki; przypadek `steps: an unknown reason` to pokazuje. Brak wpisu `appWindowAttached` nie daje dziś powodu okna, więc `window` jest wtedy `COULD-NOT-RUN`, a nie `PASS`. `sound` bez pytania (`-NonInteractive` bez `-PlaybackConfirmed`) to `NOT-APPLICABLE needs-person` (AD-22: pozycja `needsPerson` należy do L8); kod wyjścia zostaje 1, bo powód zostaje (`DW-NEW-3.15-1`). Prefiksy są ASCII: linia 78 ma `należy`, którego 5.1 nie czyta jako UTF-8 w pliku bez BOM, więc reguła patrzy na prefiks `appWindowAttached rootPid `.
- Screens i playback: wynik części z licznika `$problems` (wzór 3.13, 3.14). Krok, w którym bieg stanął przez `Stop-NotApplicable`, i kroki po nim to `NOT-APPLICABLE` z kodem tekstu (`limit`, `no-session`, inaczej bez powodu), bo werdykt checku to wtedy `not applicable` (exit 2) i AD-22 każe dać limitowi `not-applicable` z powodem (wzór `check-smoke`, 3.12). Krok z problemem przed tym stopem to `FAIL`. `run aborted` daje `FAIL` kroku w pracy i `COULD-NOT-RUN` kroków po nim (wzór 3.10). `cleanup` ma zawsze własny wynik.
- Screens: krok `1` bez bramki i krok `6` bez `progress-card` to `NOT-APPLICABLE` bez powodu, jak mówi nagłówek („No gate: the step is not applicable”, „Without the card: not applicable”). Krok `9` niesie werdykt całej sekwencji: niezgodność sekwencji, która pochodzi z wcześniejszego kroku, daje `FAIL` kroku `9` (krok sprawdza sekwencję, nie ekran).
- Playback: pętla tytułów wraca do kroków `2`–`5` (wzór części w 3.14). Część `2` to każde wejście na tytuł i fakt odcinka; fakt filmu to krok `5`; gra, pauza, wznowienie i powrót pozycji to `3`; ostatni fakt to `4` (pomiar, nie werdykt, więc `PASS`, gdy się skończył). Brak odcinka daje `2`, `3`, `4` `NOT-APPLICABLE` bez powodu, brak filmu `5` (nagłówek: exit 2 „no card of a series or of a film”); kod nie ma powodu z listy. Wyciek tytułu albo id w dowodach to `FAIL` kroku `6` (nagłówek: „The scan of the evidence” w kroku 6). Wyjście `catch` przy `Stop-NotApplicable` pozna się po tekście wyjątku (`not applicable:`), jak dziś, bo `$script:notApplicable` playback ustawia też bez stopu (linie 700–704).
- „Could not run”: dzisiejszy `Stop-CouldNotRun` obu checków kończy się `exit 2` (nie rzuca), więc linie `STEP` drukuje on sam, pierwszą instrukcją (wzór 3.10). Reguły `stop-functions` i `lock-required` zostają zielone, bo `exit 2` zostaje instrukcją ciała. Wszystkie wywołania są przed `try`, więc fakty kroków są wtedy puste.
- Znane kształty bez linii `STEP` (ten sam kształt co 3.8–3.14; Never zabrania przenoszenia instrukcji): wyjątek przed `try` (np. `Import-Module`, `Set-CheckContext`, `Read-Host` w preflight bez konsoli) albo wyjątek z wewnętrznego `finally` sprzątania (`Move-Item`) kończy bieg bez linii `STEP`. Okablowanie nie ma testu w repo (DW-431); dev sprawdza je raz skryptem AST, a funkcje playback raz skryptem, który wykonuje je z AST (Verification).
- Status pozycji (reguła z 3.8–3.14): `covered` tylko wtedy, gdy test bez pulpitu sprawdza całą obserwację kroku: tu żaden. Kroki, których obserwacja to ekran albo fakt strony Netflixa (screens `1`–`8`, playback `2`, `5`), to `gap` z właścicielem `epic-kontrakt-strony-headless` (AD-22; opis epiki: kontrakt drivera Netflixa w headless Edge na fixture'ach, Done when 6): `screens.test.ts` i `playback.test.ts` sprawdzają ekrany i fakty tylko w jsdom, a test L3 w headless Edge na nagranych fixture'ach może je sprawdzić. Reszta to `live-only`: prawdziwe procesy, okna, foreground, log prawdziwego biegu, konto, odtwarzanie DRM, dźwięk, prawdziwe `apps.json`. Bez pozycji `epic-luki-mapy`: brak kroku spoza strony Netflixa, którego cała obserwacja jest w logu albo w pliku. `needsPerson` tylko `check-netflix-preflight#sound`. Bez `excluded`: żaden check nie ma znanego czerwonego kroku.
- `DW-NEW-3.15-1` (nowy wpis, bez numeru; brief): tytuł „`check-netflix-preflight.ps1` w żywym biegu: bez `-NonInteractive` czeka na `Read-Host`, a z nim krok `sound` jest `NOT-APPLICABLE needs-person`, kod wyjścia 1.”; origin: 3.15 (kroki i mapa: check-netflix-preflight, -screens i -playback), 2026-12-05 (auto), Plan 3.15; ran on ALDER (B760 Pro RS/D4, Windows 11 Home); location: `tools/check-netflix-preflight.ps1` (`Invoke-Preflight`, `-NonInteractive`, `-PlaybackConfirmed`), `tools/coverage-map.json` (pozycja `check-netflix-preflight#sound`); source_spec: ten plan (`## Design Notes`); severity: low; reason: pozycja `run` to check, jak go uruchamia osoba (pyta o odtwarzanie). Skrypt żywego biegu nie ma osoby: musi dodać `-NonInteractive`, a wtedy krok `sound` daje `NOT-APPLICABLE needs-person` i check kończy się kodem 1 (powód „operator did not confirm” zostaje, bo zmiana kodu wyjścia zmienia to, co check sprawdza). AD-22 mówi, że skrypt czyta tylko linie `STEP`, a kod wyjścia jest dla człowieka; skrypt żywego biegu musi to uwzględnić; owner: epic-zywy-bieg-raz-na-epike (skrypt żywego biegu); status: open.
- Czas bramki: nowe przypadki biegną w procesie (milisekundy), bez dziecka: krok `selftests` ok. +1 s. Etap dev nie uruchamia bramki (brief); Epic Lead mierzy ją w bramce scalającej. Oczekiwane linie tej bramki: `RUNNER selftest passed=2626` (2538 + 2 × 10 + 2 × 34; dziś preflight i screens nie drukują linii `CASE`), `MAP covered=2 live-only=150 gap=26`, reszta jak w `3.14-merge-gate.log`.

**Pozycje mapy** (`reason` dokładnie ten tekst, ASCII; `run` to `tools/<check>.ps1` bez parametrów):

| id | status | `reason` |
|---|---|---|
| `check-netflix-preflight#profile` | live-only | the command lines of the real Edge processes that use the netflix profile of MediaStation, and the -ProfileDir parameter; the self-test checks Test-NetFlixPreflightState only on artificial processes |
| `check-netflix-preflight#attached` | live-only | appWindowAttached of the netflix tile in the newest log of a real run, and its rootPid among the real Edge processes of the profile; the self-test checks the rule only on artificial entries |
| `check-netflix-preflight#window` | live-only | IsWindowVisible of the real Edge window that appWindowAttached names, owned by the profile; the self-test checks the rule only on artificial windows |
| `check-netflix-preflight#address` | live-only | the title of the real Edge window on netflix.com, or the launch address in the log of a real run; the self-test checks the rule only on artificial titles and entries |
| `check-netflix-preflight#sound` (`needsPerson`) | live-only | a person sees and hears real Netflix playback (sound, DRM) and answers the question or gives -PlaybackConfirmed; no test can hear it |
| `check-netflix-screens#1` | gap | the first pageScreen of the real page on a copy of the real profile: profiles, root true, on the profile gate; screens.test.ts checks recognizeScreen on profiles.html in jsdom only, and an L3 test in headless Edge on the recorded fixture can check the screen and root that the page reports |
| `check-netflix-screens#2` | gap | browse, root true, after the clicks of the probe on the real profile gate; screens.test.ts checks browse.html in jsdom only, and an L3 test in headless Edge on the recorded gate and browse fixtures can check the change |
| `check-netflix-screens#3` | gap | modal, root false, and browse again by the close button and by history.back inside one real document; screens.test.ts checks modal.html in jsdom only, and an L3 test in headless Edge on the recorded modal fixture can check the changes inside one document |
| `check-netflix-screens#4` | gap | title, root false, on the real title page and its close by the CLOSE selector of driver.ts or by the address (DW-229); the self-test checks the selector, the close expression and the expected sequence on stubs, and screens.test.ts checks title.html in jsdom only; an L3 test in headless Edge on the recorded title fixture can check the close |
| `check-netflix-screens#5` | gap | search, root false, by the address and by the search icon and a typed value inside one real document, and nav-home back to browse; screens.test.ts checks search.html in jsdom only, and an L3 test in headless Edge on the recorded search fixture can check it |
| `check-netflix-screens#6` | gap | watch, root false, of a real progress-card title (visibilityState and the video element), and the play button of the modal and history.back inside one document; screens.test.ts checks watch.html in jsdom only, and an L3 test in headless Edge on the recorded watch and modal fixtures can check the screens, while the real playback stays live |
| `check-netflix-screens#7` | gap | error, root true, on the real /watch/1 and its reload by the driver (story 7.18), and on an unknown path; screens.test.ts checks error.html in jsdom only, and an L3 test in headless Edge on the recorded error fixture can check the error and the reload |
| `check-netflix-screens#8` | gap | error, root true, about 10 s after pageHello on the real login page after the cookies of the copy are cleared; screens.test.ts checks only that login.html is no screen in jsdom, and an L3 test in headless Edge on the recorded login fixture can check the fallback error of the runtime and its time |
| `check-netflix-screens#9` | live-only | Home over the real app (appStateChanged foreground>background), and the whole pageScreen sequence, pageMessageRejected, webdriver and the warn and error entries in the log of a real run; the self-test checks Get-SequenceMismatch only on artificial logs |
| `check-netflix-screens#cleanup` | live-only | the close of the real app, the deletion of the copy of the netflix profile and of the install copy, and the real apps.json put back; no test reads them |
| `check-netflix-playback#1` | live-only | the start of the real app on a copy of the real Netflix profile, the tile -Tile of the real profile gate and the progress cards of the real account; no test reads the account |
| `check-netflix-playback#2` | gap | the first pagePlayback of a real episode in the real player, with the AD-7 fields compared with the model of the watch player session (DW-170); playback.test.ts checks the facts of an episode on a fixture of the player model in jsdom only, and an L3 test in headless Edge on the recorded player model can check them, while the real DRM playback stays live |
| `check-netflix-playback#3` | live-only | 35 s of real DRM playback of an episode: two playing facts 25-35 s apart, one paused and one playing fact after pause and play, and the seek back to the start position on the real account; no test plays a real video |
| `check-netflix-playback#4` | live-only | a measurement, not a verdict: the last fact on history.back of the real player, which the pagehide of a new document may not let through the binding in time; no test runs a real pagehide |
| `check-netflix-playback#5` | gap | the first pagePlayback of a real film in the real player: kind film and four null fields, compared with the model of the watch player session; playback.test.ts checks a film on a fixture of the player model in jsdom only, and an L3 test in headless Edge on the recorded player model can check it, while the real DRM playback stays live |
| `check-netflix-playback#6` | live-only | pagePlaybackHandled equal to pagePlayback, pageMessageRejected 0, the warn and error entries and appStateChanged in the log of a real run, the app window in the real foreground, Home over the real app and the scan of the evidence for titles and ids of the real account; no test reads them |
| `check-netflix-playback#cleanup` | live-only | the close of the real app, the deletion of the copy of the netflix profile and of the install copy, and the real apps.json put back; no test reads them |

Każda pozycja `gap` ma `owner` `epic-kontrakt-strony-headless`. Pozycja `check-netflix-preflight#sound` ma `"needsPerson": true`. Razem 12 `live-only` i 10 `gap`. Mapa po zmianie: 178 pozycji, `MAP covered=2 live-only=150 gap=26`.

**Liczby kroków i przypadków** (przed: biegi planu na `f651903`, logi `3.15-plan-test-1..4.log`; „po” wypełnia dev z faktycznych biegów):

| Check | Kroki przed | Kroki po (plan) | Przypadki przed (5.1 i 7) | Przypadki po (plan) |
|---|---|---|---|---|
| `check-netflix-preflight` | 0 (bez `$Steps`) | 5 | 1 linia `PASS: ...`, 0 `CASE` | 10 `CASE PASS` |
| `check-netflix-screens` | 0 (bez `$Steps`) | 10 | 18 × `ok   <przypadek>`, 0 `CASE` | 34 `CASE PASS` |
| `check-netflix-playback` | 0 (bez `$Steps`) | 7 | brak `-SelfTest` (`LiveOnly`) | brak `-SelfTest` |

## Verification

Verification stage: off (`verification stage off`). Live checks: off.

**Commands:** (każde z kodem wyjścia i commitem w planie; logi w `%TEMP%\mediastation-briefs\`; pełne wyjście każdego biegu testów do `3.15-dev-test-<k>.log`, każdy czerwony test w planie)
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-preflight.ps1 -SelfTest` i to samo w `pwsh`, potem to samo dla `tools/check-netflix-screens.ps1`, każde wyjście do `3.15-dev-test-<k>.log` -- expected: AC 1, AC 2 i AC 11 (liczyć linie `CASE PASS`, `CASE FAIL`, `ok `, `PASS `, `FAIL `, `STEP `, powtórzone nazwy; czas biegu).
- Polecenie AST: `pwsh -NoProfile -File $env:TEMP\mediastation-briefs\3.11-ast-steps.ps1 -Files tools/check-netflix-preflight.ps1,tools/check-netflix-screens.ps1,tools/check-netflix-playback.ps1`, to samo w `powershell -NoProfile -ExecutionPolicy Bypass`, i przypadek ujemny `... -Replace "Write-StepResult -Id 'sound'" -With "Write-StepResult -Id 'x'"` -- expected: AC 3.
- Jednorazowy skrypt funkcji playback (skrypt dev `%TEMP%\mediastation-briefs\3.15-playback-steps.ps1`, log `3.15-dev-playback-steps.log`): importuje moduł, czyta AST `tools/check-netflix-playback.ps1`, definiuje jego `$Steps` oraz funkcje `Get-NetflixStepReason` i `Write-RunSteps` z ich tekstu i wykonuje macierz playback z I/O Matrix (pełny bieg, problem, `run aborted`, limit, brak sesji, brak odcinka i filmu, wyciek, `cleanup` FAIL, `lock`, `busy`, brak pliku), z `Get-StepLineProblems` -- expected: AC 4 (zapis w planie, nie test w repo).
- Jednorazowe sprawdzenie okablowania (AST, skrypt dev `%TEMP%\mediastation-briefs\3.15-wiring.ps1`, log `3.15-dev-wiring.log`): screens: kroki `1`–`9` mają po jednym `Start-StepPart` i `Complete-StepPart` w `try`, w kolejności kroków; `catch` zaczyna się od linii `$stepsFailed`; `finally` zaczyna się od `$cleanupAt` i kończy zapisem `cleanup`; playback: `1`, `3`, `4`, `5`, `6` po jednym `Start-StepPart`, `2` jeden `Start-StepPart` i cztery `Complete-StepPart`, `3`, `4`, `5`, `1`, `6` po jednym `Complete-StepPart`; `catch` zaczyna się od linii `$stepsFailed` i `$stoppedNotApplicable`; blok wycieku dodaje `6`; w obu każde wywołanie `Stop-CouldNotRun` ma `-StepReason` według Boundaries, a ciało `Stop-CouldNotRun` zaczyna się od `Write-RunSteps` i kończy `exit 2`; `Write-RunSteps` biegu stoi przed `Write-Host ''` na końcu; preflight: jedno wywołanie `Write-PreflightSteps` w `Invoke-Preflight` przed `if ($result.ready)` -- expected: `WIRING PASS` (AC 5, zapis w planie, nie test w repo).
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` (uruchomione z powłoki, która nie przekazuje `PSModulePath` pwsh do 5.1; patrz uwaga 3.14) -- expected: AC 6.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -InventoryDir $env:TEMP\mediastation-briefs\3.14-merge-gate\inventory`, to samo w `pwsh`, oraz `tools/test-coverage-map.ps1 -SelfTest` w obu edycjach -- expected: AC 7.
- W pwsh: `$inv = "$env:TEMP\mediastation-briefs\3.14-merge-gate\inventory"; $t = Join-Path $env:TEMP ('3.15-map-' + [guid]::NewGuid().ToString('N')); New-Item -ItemType Directory $t | Out-Null; $src = Get-Content tools/coverage-map.json -Raw; $a = $src | ConvertFrom-Json; $a.items = @($a.items | Where-Object { $_.id -cne 'check-netflix-screens#4' }); [IO.File]::WriteAllText("$t\a.json", ($a | ConvertTo-Json -Depth 10)); $b = $src | ConvertFrom-Json; $b.items = @($b.items) + @([pscustomobject]@{ id = 'check-netflix-playback#7'; status = 'live-only'; reason = 'x'; run = 'tools/check-netflix-playback.ps1' }); [IO.File]::WriteAllText("$t\b.json", ($b | ConvertTo-Json -Depth 10)); Copy-Item tools/coverage-map.json "$t\c.json"; foreach ($f in 'a','b','c') { pwsh -NoProfile -File tools/test-coverage-map.ps1 -MapPath "$t\$f.json" -InventoryDir $inv; "exit $f=$LASTEXITCODE" }; Remove-Item $t -Recurse -Force` -- expected: AC 8 (`a`, `b` exit 1 z jedną linią `FAIL` o tym id i `MAPTEST FAIL: 1 problems`; `c` exit 0 i `MAPTEST PASS`).
- `git grep -n ExcludedSteps -- tools/check-netflix-preflight.ps1 tools/check-netflix-screens.ps1 tools/check-netflix-playback.ps1`; `git diff f6519037b003dce05d14b32e415a319f95172270 -- tools/check-netflix-preflight.ps1` (linia 78 bez zmiany) i sprawdzenie pierwszych trzech bajtów trzech checków i mapy (brak `EF BB BF`) -- expected: AC 9.
- `dotnet test --project tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&(FullyQualifiedName~CoverageMapTestScriptTests|FullyQualifiedName~CheckInventoryTests|FullyQualifiedName~RunGatesScriptTests)" *> $env:TEMP\mediastation-briefs\3.15-dev-test-<k>.log` -- raz, po ostatnim commicie kodu; jedyny bieg `dotnet test` tego stanu w etapie dev; `--project` zamiast `MediaStation.slnx` (wzór 3.12–3.14) -- expected: AC 10. Pełnej bramki dev nie uruchamia (brief: bramka ok. 20 min); uruchamia ją Epic Lead przy scaleniu (oczekiwane linie w Design Notes, „Czas bramki”). Gdy dev zmieni coś poza trzema checkami, `tools/coverage-map.json`, `deferred-work.md` i tym planem, uruchamia bramkę raz ze świeżym `-Ref` (folder `<ref>-gate` nie istnieje przed biegiem, DW-421); `FAIL gate-mutex` to could-not-run, nie czerwień.

**Live (not-applicable: live checks off):**
- Pełny żywy bieg `check-netflix-preflight` na prawdziwym Netflixie z osobą (5 linii `STEP PASS`) i z `-NonInteractive` (`sound NOT-APPLICABLE needs-person`): `not-applicable`, powód `live checks off`.
- Pełny żywy bieg `check-netflix-screens` (10 linii `STEP` przed `VERDICT PASS`; `1`, `6 NOT-APPLICABLE` bez bramki albo karty; `NOT-APPLICABLE limit` przy ekranie limitu; `COULD-NOT-RUN lock` przy zajętym locku): `not-applicable`, powód `live checks off`.
- Pełny żywy bieg `check-netflix-playback` (7 linii `STEP` przed `VERDICT`; `2`–`5 NOT-APPLICABLE` bez odcinka albo filmu): `not-applicable`, powód `live checks off`.

**Record of the runs (plan stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, na `f6519037b003dce05d14b32e415a319f95172270`):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor f6519037b003dce05d14b32e415a319f95172270 HEAD` | 0 | worktree na bazie |
| `powershell -NoProfile -Command "$env:COMPUTERNAME; ..."` | 0 | `ALDER`, `B760 Pro RS/D4`, `B760 Pro RS/D4` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-preflight.ps1 -SelfTest` (`3.15-plan-test-1.log`) | 0 | 1 linia `PASS: Netflix preflight self-test distinguishes ready and blocked states.`, 0 `CASE`, 0 `STEP`, 0,4 s; czerwonych brak |
| `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-preflight.ps1 -SelfTest` (`3.15-plan-test-2.log`) | 0 | jw., 0,6 s |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-screens.ps1 -SelfTest` (`3.15-plan-test-3.log`) | 0 | 18 × `ok   <przypadek>` (z 2 przypadkami `node`), `SELFTEST PASS: 18 cases`, 0 `CASE`, 0 `STEP`, 0,7 s; czerwonych brak |
| `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-screens.ps1 -SelfTest` (`3.15-plan-test-4.log`) | 0 | jw., 1,4 s |
| `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.11-ast-steps.ps1 -Files <trzy checki>` | 1 | każdy plik `declarations=0` (stan przed zmianą), `ASTSTEPS FAIL: 3 file(s)` |
| `pwsh -NoProfile -File tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.14-merge-gate\inventory` | 0 | `MAP covered=2 live-only=138 gap=16`, `MAPTEST PASS`; mapa ma 156 pozycji; inwentarz `3.14-merge-gate` wystarcza testowi mapy bez bramki (nowe pozycje nie mają `tests`) |

Etap planu nie uruchomił `dotnet test`, bramki ani żadnego checku poza `-SelfTest`. Liczby bazowe bramki pochodzą z `3.14-merge-gate.log` (`RUNNER selftest passed=2538`, `MAP covered=2 live-only=138 gap=16`, `selftests` 469,4 s, `GATE PASS`). Czasy self-testów zmierzył `Stopwatch` w tym samym biegu.

**Record of the runs (dev stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home; kod na `2d91ff0765f9da3750ee700160d1e7b23d353024`, baza `f6519037b003dce05d14b32e415a319f95172270`):**

Logi w `%TEMP%\mediastation-briefs\` (`3.15-dev-test-<k>.log`: 1–4 self-testy, 5 `dotnet test`). Czerwonych testów brak.

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor f6519037b003dce05d14b32e415a319f95172270 HEAD` | 0 | worktree na bazie |
| `powershell -NoProfile -Command "$env:COMPUTERNAME; ..."` | 0 | `ALDER`, `B760 Pro RS/D4`, `B760 Pro RS/D4` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-preflight.ps1 -SelfTest` (`3.15-dev-test-1.log`) | 0 | 10 `CASE PASS`, 0 `CASE FAIL`, 0 `STEP`, 0 linii `PASS`/`FAIL ` na początku, `self-test OK`, każda nazwa raz; 0,65 s |
| `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-preflight.ps1 -SelfTest` (`3.15-dev-test-2.log`) | 0 | jw., 1,39 s |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-screens.ps1 -SelfTest` (`3.15-dev-test-3.log`) | 0 | 34 `CASE PASS` (z 2 przypadkami `node`), 0 `CASE FAIL`, 0 `STEP`, 0 linii `ok `/`PASS `/`FAIL `, `SELFTEST PASS: 34 cases`, każda nazwa raz; 0,99 s |
| `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-screens.ps1 -SelfTest` (`3.15-dev-test-4.log`) | 0 | jw., 1,65 s |
| `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.11-ast-steps.ps1 -Files <trzy checki>` (`3.15-dev-ast-1.log`) i to samo w `powershell -NoProfile -ExecutionPolicy Bypass` (`3.15-dev-ast-2.log`) | 0, 0 | `declarations=1` w każdym pliku, kroki `[profile,attached,window,address,sound]`, `[1..9,cleanup]`, `[1..6,cleanup]`, `missing=[]`, `ASTSTEPS PASS` |
| to samo z `-Replace "Write-StepResult -Id 'sound'" -With "Write-StepResult -Id 'x'"` (`3.15-dev-ast-3.log`) | 1 | preflight `missing=[sound]`, `ASTSTEPS FAIL: 1 file(s)` |
| `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.15-playback-steps.ps1` i to samo w `powershell` (`3.15-dev-playback-steps*.log`) | 0, 0 | 21 `CASE PASS` (6 `reason:` i 15 `steps:`), `PLAYBACKSTEPS PASS` |
| `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.15-wiring.ps1` i to samo w `powershell` (`3.15-dev-wiring*.log`) | 0, 0 | `WIRING PASS` (drugi bieg po poprawie oczekiwania kolejności w skrypcie dev; pierwszy dał 1 czerwoną linię, patrz Implementation Notes) |
| `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` (`3.15-dev-module-1.log`) i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` (`3.15-dev-module-2.log`) | 0, 0 | `All module cases passed.`, 0 `CASE FAIL`; `stop-functions`, `lock-callers`, `lock-required`, `module-calls-exported` `CASE PASS` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.14-merge-gate\inventory` i to samo w `pwsh` (`3.15-dev-map-1.log`, `-2.log`) | 0, 0 | `MAP covered=2 live-only=150 gap=26`, `MAPTEST PASS` |
| `tools/test-coverage-map.ps1 -SelfTest` w `powershell` i w `pwsh` (`3.15-dev-map-3.log`, `-4.log`) | 0, 0 | `SELFTEST PASS: 86 cases` |
| skrypt z Verification (kopie mapy w folderze tymczasowym, `3.15-dev-map-neg.log`) | `a` 1, `b` 1, `c` 0 | `a` (bez `check-netflix-screens#4`): `FAIL check-netflix-screens#4: the step has no item in the map`, `MAPTEST FAIL: 1 problems`; `b` (dodatkowe `check-netflix-playback#7`): `FAIL check-netflix-playback#7: the item has no step in a $Steps declaration`, `MAPTEST FAIL: 1 problems`; `c` (bez zmian): `MAPTEST PASS` |
| `git grep -n ExcludedSteps -- <trzy checki>` | 1 | brak trafień |
| `git diff f6519037b003dce05d14b32e415a319f95172270 -- tools/check-netflix-preflight.ps1` (grep `nale`) i bajty plików | 1 (grep) | linia z `należy` nie jest w diffie; checki i mapa bez BOM (`EF BB BF`), CRLF w całym pliku |
| `dotnet test --project tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&(FullyQualifiedName~CoverageMapTestScriptTests\|FullyQualifiedName~CheckInventoryTests\|FullyQualifiedName~RunGatesScriptTests)"` (`3.15-dev-test-5.log`) | 0 | total 34, failed 0, succeeded 34, skipped 0; 65 s |

| `dotnet test --filter "Category!=Desktop"` (całe rozwiązanie, `3.15-dev-test-6.log`; dodatkowy bieg z reguły AGENTS.md i wspólnego `verify` ticketów 7–19) | 0 | total 6087, failed 0, succeeded 6087, skipped 0; 275 s |

Dev nie uruchomił pełnej bramki, żywego checku, aplikacji, Edge ani niczego na Netflix; nie zmienił niczego poza trzema checkami, `tools/coverage-map.json`, `deferred-work.md` i tym planem. Każda pozycja listy `Live (not-applicable: live checks off)` to `not-applicable`, powód `live checks off` / `verification stage off`.

## Auto Run Result

Status: built. Etap dev (bmad-build-auto, `3.15 full`, przegląd `thorough`), 2026-12-05, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `f6519037b003dce05d14b32e415a319f95172270`, kod na `2d91ff0765f9da3750ee700160d1e7b23d353024`.

Zmiana: trzy checki Netflixa mają literał `$Steps` i jedną linię `STEP` na krok (preflight: `profile`, `attached`, `window`, `address`, `sound`; screens: `1`–`9`, `cleanup`; playback: `1`–`6`, `cleanup`). Self-testy preflight (10 przypadków) i screens (34 przypadki, 32 bez `node`) drukują linie `CASE` przez `Write-CaseResult`. Playback nie ma `-SelfTest` (lista `LiveOnly`). `tools/coverage-map.json` ma 22 nowe pozycje (12 `live-only`, w tym `check-netflix-preflight#sound` z `needsPerson`; 10 `gap` z właścicielem `epic-kontrakt-strony-headless`). `deferred-work.md` ma wpis `DW-NEW-3.15-1`.

Pliki: `tools/check-netflix-preflight.ps1`, `tools/check-netflix-screens.ps1`, `tools/check-netflix-playback.ps1` (kroki, funkcje wyniku, okablowanie, self-testy), `tools/coverage-map.json` (22 pozycje), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (`DW-NEW-3.15-1`), ten plan.

Przegląd: 25 ustaleń (high 0, medium 0, low 17, false 8, maybe-false 0). Poprawek (patch): 0. Odroczone (defer): 2 pozycje w `deferred` planu (okablowanie bez testu w repo i kopia `Write-RunSteps` w playback bez testu, DW-431); trzy wiersze triage trafiły do tych dwóch pozycji. Odrzucone: pozostałe wiersze z uzasadnieniem w `## Review Triage Log` (m.in. przerwy między częściami bez kodu rzucającego, prefiksy powodów sprawdzone jednorazowym skryptem, brak konsumenta JSON preflight, `RUNNER selftest` zależny od `node`, styl nagłówków jak w scalonym `check-audio-tiles.ps1`).

Follow-up review recommended: `false` (0 poprawek).

Weryfikacja: polecenia i wyniki w `## Verification` (rekord dev). Self-testy preflight 10 i screens 34 `CASE PASS` w 5.1 i pwsh; AST `ASTSTEPS PASS` i przypadek ujemny `FAIL`; okablowanie `WIRING PASS`; funkcje playback `PLAYBACKSTEPS PASS` (21 przypadków); `check-checks-module.ps1 -NoDesktop` w obu edycjach zielony; test mapy `MAP covered=2 live-only=150 gap=26`, `MAPTEST PASS`, `-SelfTest` 86 przypadków, przypadki ujemne na kopiach mapy dają jedną linię `FAIL`; `dotnet test` (34 testy wąskie i 6087 testów pełne) zielone. Wzrost czasu self-testów najwyżej 0,8 s. Pozycje żywe: `not-applicable`, powód `live checks off` / `verification stage off`.

Ryzyka resztkowe: wynik kroku zależy od tekstów powodów (preflight) i od okablowania, których nie pilnuje test w repo (DW-431, `deferred`); bramka scalająca nie była uruchomiona w etapie dev (oczekiwane `RUNNER selftest passed=2626`, `MAP covered=2 live-only=150 gap=26`; Epic Lead mierzy ją przy scaleniu); preflight w żywym biegu bez osoby: `DW-NEW-3.15-1`.

Plan stage (historia): ready-for-dev, 2026-12-05, `3.15 full. Halt after planning.` Plan przeszedł bramkę READY FOR DEVELOPMENT; decyzje (auto) w Design Notes; pełne wyjście biegów planu: `%TEMP%\mediastation-briefs\3.15-plan-test-1..4.log`.
