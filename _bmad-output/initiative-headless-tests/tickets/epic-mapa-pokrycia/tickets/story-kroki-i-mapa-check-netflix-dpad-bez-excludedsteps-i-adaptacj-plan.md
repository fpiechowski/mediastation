---
title: 'Kroki i mapa: check-netflix-dpad (bez $ExcludedSteps i adaptacja check-dpad-verdict)'
type: feature
ticket: 16
created: '2026-12-05'
status: built
baseline_revision: '574bd7360d2a042b50c066293a2ec5ab76f8ac5b'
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
      `tools/run-check-selftests.ps1` nie ma testu w repo (macierz 6 wierszy sprawdził jednorazowy skrypt dev).
    evidence: |-
      Przed 3.16 runner też nie miał testu, a AC 4 planu każe jednorazowy skrypt. Macierz przeszła w 5.1 i w pwsh (`3.16-dev-runner.log`). Regres parsowania pokazałby się tylko jako zła linia `CASE` w `-SelfTest` checków dpad i osk, które uruchamiają same zielone skrypty dzieci.
    location: >-
      tools/run-check-selftests.ps1
    severity: low
---

<intent-contract>

## Intent

**Problem:** `tools/check-netflix-dpad.ps1` nie deklaruje `$Steps` i nie drukuje linii `STEP`. Jego `-SelfTest` (`tools/run-check-selftests.ps1`) drukuje `ok   <skrypt>: <przypadek>`, a nie linie `CASE`. Check ma własną listę znanych czerwonych kroków `$ExcludedSteps = @()`, którą `tools/check-dpad-verdict.ps1` czyta z AST, więc wykluczenie ma dwóch możliwych właścicieli (AD-22). Mapa nie ma pozycji jego kroków (R1).

**Approach:** Check dostaje literał `$Steps` (20 kroków: `setup`, `1`–`17`, `cleanup`, `end`) i drukuje jedną linię `STEP` na krok: wynik liczy czysta `Get-DpadStepResults` z faktów, które check już zbiera, a drukuje `Write-DpadSteps` z 20 jawnymi wywołaniami `Write-StepResult`. Listę wykluczeń check buduje na starcie z pola `excluded` pozycji `check-netflix-dpad#<krok>` w `tools/coverage-map.json` (`Get-MapExclusions`); `$ExcludedSteps` znika. Funkcje werdyktu przechodzą bez zmian do nowego pliku `tools/check-netflix-dpad/verdict.ps1` (limit 600 linii). `check-dpad-verdict.ps1` dostaje przypadki mapy i kroków, `run-check-selftests.ps1` drukuje linie `CASE` przez `Write-CaseResult`, mapa dostaje 20 pozycji.

## Boundaries & Constraints

**Always:**
- Kod, komentarze i wyjście po angielsku, ASD-STE100, tylko ASCII. Każdy zmieniony albo nowy plik `.ps1` i mapa: ASCII, CRLF, bez BOM. `check-netflix-dpad.ps1` i każdy plik `tools/check-netflix-dpad/*.ps1` ma najwyżej 600 linii (przypadek `split-files`). Skrypty działają w Windows PowerShell 5.1 i w pwsh 7.
- **`tools/check-netflix-dpad.ps1`:**
  - W miejscu linii 232–241 (komentarz i `$ExcludedSteps = @()`): komentarz o krokach (AD-22) i `$Steps = @('setup', '1', '2', '3', '4', '5', '6', '7', '8', '9', '10', '11', '12', '13', '14', '15', '16', '17', 'cleanup', 'end')` w jednej linii, potem `$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)`. Żadna inna zmienna najwyższego poziomu nie ma nazwy `$steps`.
  - Funkcje `Test-StepCovered`, `Find-StepExclusion`, `Get-DpadVerdict` i `Get-PassClaims` (linie 292–393) przechodzą do `verdict.ps1` słowo w słowo; zmienia się tylko komentarz w `Get-DpadVerdict`, który nazywa starą listę (`$Excluded` to wpisy z `Get-MapExclusions`). `Add-ProblemRecord`, `Problem`, `Enter-Step`, `Stop-CouldNotRun`, `Stop-NotApplicable` zostają w skrypcie.
  - Nowa `Write-DpadSteps -Facts [hashtable] -Ledger` obok `Stop-CouldNotRun`: `$r = Get-DpadStepResults -Steps $Steps @Facts`, potem 20 wywołań `Write-StepResult -Id '<krok>' -Result $r['<krok>'].result -Reason $r['<krok>'].reason -Ledger $Ledger`, każde ze stałym id, w kolejności `$Steps` (kilka wywołań w jednej linii wolno). Innego wyjścia nie ma.
  - `Stop-CouldNotRun` dostaje `[string]$StepReason = ''`; ciało: `Write-DpadSteps -Facts @{ CouldNotRun = $true; Reason = $StepReason } -Ledger $stepLedger`, potem dzisiejsze `Write-Host "VERDICT not applicable: $Reason"` i `exit 2` jako ostatnia instrukcja ciała. Wywołania (436–478): `if ($lockReason)` → `-StepReason 'lock'`; „no profile to copy” → `'no-profile'`; „is in use”, „MediaStation is already running”, „is already listening” → `'busy'`; pozostałe 12 bez `-StepReason`.
  - `$dpadFiles` (424) i dot-source na najwyższym poziomie: `verdict.ps1` zaraz po `page-expressions.ps1` (lista i linie `. (Join-Path $dpadDir 'verdict.ps1')` w tej samej kolejności).
  - Zaraz po dot-source `verdict.ps1`, przed `# --- Preflight. ---`: `$mapCheck = Get-MapExclusions -MapText ([System.IO.File]::ReadAllText((Join-Path $PSScriptRoot 'coverage-map.json'))) -Steps $Steps`; przy problemach `Write-Host ('map: ' + (@($mapCheck.problems) -join '; '))` i `exit 1`; potem `$mapExcluded = @($mapCheck.entries)` (jedno przypisanie najwyższego poziomu).
  - `$ExcludedSteps` → `$mapExcluded` w `Problem` (403), w wywołaniu `Get-DpadVerdict` (557), w `if (... .Count -eq 0)` (569) i w `Get-PassClaims` (591).
  - Jedno wywołanie `Write-DpadSteps -Facts @{ Problems = $problems.ToArray(); Entered = $enteredSteps.ToArray(); StoppedIn = $script:stoppedIn; NotApplicable = $script:notApplicable; NoGate = $script:noGate; WatchKeysNotApplicable = [string]$watchKeysNotApplicable; EpisodePrompts = [bool]$EpisodePrompts; PromptGaps = $promptGaps.ToArray(); LoginGap = $script:loginGap } -Ledger $stepLedger` po `Add-Jsonl ... stage = 'summary'` (558), przed `Write-Host ''` (560).
  - Nagłówek: akapit „Known red steps” (64–75) mówi, że wykluczenie pochodzi z pola `excluded` mapy (wpis DW, cały numerowany krok, nigdy `setup`, `cleanup`, `end`; zły wpis albo nieczytelna mapa: linia `map: ...` i kod 1 przed startem); nowy akapit „Steps (AD-22)”: 20 kroków, reguła wyniku z I/O Matrix, linie przed `Evidence:` i przed `VERDICT not applicable`, „tools/coverage-map.json has an item for each step”, linia `STEP` nie zna wykluczenia. Zdanie 86–87 i opis `-BreakStep` (104) mówią o mapie zamiast listy; opis `-SelfTest` (106–111) mówi o liniach `CASE <skrypt>: <przypadek>`. W tekście skryptu nie ma słowa `ExcludedSteps`.
- **`tools/check-netflix-dpad/verdict.ps1` (nowy, plik pomocniczy):** pierwsza instrukcja to strażnik `if ($MyInvocation.InvocationName -ne '.') { throw 'verdict.ps1 is dot-sourced by tools/check-netflix-dpad.ps1; run that script.' }`, potem komentarz o zawartości, cztery przeniesione funkcje i dwie nowe czyste:
  - `Get-MapExclusions -MapText [string] -Steps [string[]] [-Check 'check-netflix-dpad']`: zwraca obiekt `{ entries, problems }` (przez `New-Object PSObject`, wzór `Get-DpadVerdict`). Tekst, który nie jest JSON, daje problem `the map is not JSON: <komunikat>`. Dla każdej pozycji, której `id` zaczyna się od `<Check>#` (Ordinal) i ma pole `excluded`: krok = tekst po `#`; krok spoza `^\d+$` albo spoza `-Steps` daje problem `<id>: excluded needs a numbered step of $Steps`; `excluded` spoza `^DW-\d+$` daje problem `<id>: excluded must be DW-<n>`; inaczej wpis `[ordered]@{ step = '<krok>'; name = '<id>'; dw = '<DW-n>' }` w kolejności pozycji. Pozycje innych checków i bez `excluded` pomija.
  - `Get-DpadStepResults` (parametry i reguła w I/O Matrix): zwraca `Dictionary[string,object]` (Ordinal) krok → `[pscustomobject]@{ result; reason }` dla każdego kroku `-Steps`.
- **`tools/check-dpad-verdict.ps1`:**
  - Wyciąga funkcje z AST skryptu i jego plików (`Get-SplitFiles` przed wyciąganiem): `Test-StepCovered`, `Find-StepExclusion`, `Get-DpadVerdict`, `Get-PassClaims`, `Get-MapExclusions`, `Get-DpadStepResults`, `Add-ProblemRecord`, `Problem`, `Enter-Step`, `Write-DpadSteps`; każda ma dokładnie jedną definicję w skrypcie i plikach razem, inaczej `extract` FAIL i exit 1 jak dziś. `$Steps` bierze z literału najwyższego poziomu skryptu.
  - Blok `list` (174–178) znika; nazwa starej listy powstaje jako `'Excluded' + 'Steps'` z komentarzem, który mówi dlaczego (wtedy `git grep ExcludedSteps tools` trafia tylko w komentarz).
  - `script-list` → `map-list (<n> entries: <step> <name> <dw>, ...)`: `Get-MapExclusions` na prawdziwej mapie, bez problemów, `Get-ListShapeProblems` puste.
  - `Reset-Recording` ustawia `$script:mapExcluded = $list`; `script-call` ustawia `$mapExcluded = $list`. Oczekiwania tych przypadków bez zmian.
  - Nowe przypadki z I/O Matrix. Przypadki `steps:` łapią linie przez `& { ... } 6>&1` ze świeżym ledgerem, porównują listę z oczekiwaną w kolejności `$Steps` i sprawdzają `Get-StepLineProblems -Steps $Steps` (bez problemów).
  - Nagłówek mówi o `verdict.ps1`, mapie, przypadkach `map-*`, `steps:`, `record-steps*` i `stop-step-reasons`. Pozostałe przypadki, nazwy i kody wyjścia bez zmian. `-BreakCase` z nazwą przypadku `steps:` (bez prefiksu `case `, np. `steps: a full run`) psuje jego oczekiwaną listę, tak jak dziś psuje `code` przypadku tabeli `$cases`; sprawdzenie „no case of that name” zna też nazwy `steps:`.
- **`tools/run-check-selftests.ps1`** (wspólny z `check-osk-netflix.ps1`): importuje moduł tak jak checki (linia `PSModulePath`, potem `Import-Module ... -Force -DisableNameChecking`), jeden ledger na bieg. Linia dziecka `(CASE )?PASS <c>` → `Write-CaseResult -Name '<plik>: <c>' -Result PASS`; `(CASE )?FAIL <c>` → `-Result FAIL -Detail` z linii z 4 spacjami pod nią; `CASE SKIP <c>: <r>` → `-Result SKIP -Reason <r>`. Na koniec skryptu dziecka jeden przypadek `<plik>: exit`: PASS przy exit 0, co najmniej jednym PASS i braku FAIL, inaczej FAIL z `-Detail` (dzisiejszy powód i pozostałe linie dziecka przy exit różnym od 0); brak pliku daje ten przypadek jako FAIL. Linie `SELFTEST PASS: <check>: <n> cases in <k> test scripts` i `SELFTEST FAIL: ...` oraz kody wyjścia bez zmian (`<n>` liczy przypadki dzieci, bez `exit`). Brak linii `ok   ` i `FAIL ` w wyjściu.
- **`tools/check-netflix-dpad/steps-14-watch-keys.ps1`:** tylko linia 87 bloku komentarza: „`$ExcludedSteps`” → „the `excluded` field of the map”. Komentarz 214 nie nazywa listy i zostaje.
- **`tools/coverage-map.json`:** 20 pozycji z tabeli Design Notes na końcu `items`, `run` = `tools/check-netflix-dpad.ps1`, bez `excluded`, bez `needsPerson`, `gap` z `owner` `epic-kontrakt-strony-headless`.
- **`_bmad-output/initiative-mediastation-mvp/deferred-work.md`** (UTF-8, LF): linia `Update` w DW-127 i wpis `DW-NEW-3.16-1` na końcu (teksty w Design Notes).

**Never:**
- Bez zmiany tego, co kroki robią i sprawdzają: pliki `steps-*.ps1`, `helpers.ps1`, `page-expressions.ps1` bez zmian (poza linią komentarza 87 wyżej); te same problemy, notatki, rekordy `measurements.jsonl` (także `summary`), linie `VERDICT`, słowa PASS, kody 0, 1, 2 i reguła „1 wygrywa z 2”. Ciała czterech przeniesionych funkcji bez zmian.
- Bez pozycji `excluded` w mapie (Design Notes, decyzja o DW-96) i bez `covered`.
- Bez zmiany `tools/coverage-map.schema.md`, `tools/test-coverage-map.ps1`, `tools/run-gates.ps1`, `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1`, `tools/check-osk-netflix.ps1`, innych checków, `tests/`, `AGENTS.md` i architektury. Bez nowego kroku bramki i bez nowego testu xUnit.
- Bez szwu `-Io` (DW-431), bez zamykania DW-429, DW-430, DW-431, DW-432, DW-433, bez lintu zagnieżdżonych `$steps` (3.22).
- Bez pól `tracker_id`/`remote` i narzędzi trackera.
- Bez żywego checku (bieg bez `-SelfTest`), aplikacji, Edge z oknem i niczego na Netflix: live checks off.

## I/O & Edge-Case Matrix

**Reguła `Get-DpadStepResults`** (parametry: `-Steps`, `-Problems` rekordy `{ step, message, abort }`, `-Entered`, `-StoppedIn`, `-NotApplicable`, `-NoGate`, `-WatchKeysNotApplicable`, `[bool]-EpisodePrompts`, `-PromptGaps`, `-LoginGap`, `[switch]-CouldNotRun`, `-Reason`). Dla każdego kroku `s`, pierwsza pasująca:
1. `-CouldNotRun` → `COULD-NOT-RUN` z `-Reason` (pusty: bez powodu).
2. Problem kroku `s` (`step` równe `s`, albo dla numerowanego `s` `Test-StepCovered -Id <step> -Exclusion s`) → `FAIL`. Wykluczenie z mapy tego nie zmienia (linia `STEP` nie zna `excluded`).
3. Problem, którego `step` nie należy do żadnego kroku → `FAIL` (każdy krok bez innego `FAIL` też; nieznany problem nie znika).
4. Numerowany `s` spoza `-Entered`, albo `s` = `-StoppedIn` przy niepustym `-NotApplicable` → `NOT-APPLICABLE` z kodem tekstu przy niepustym `-NotApplicable` (`StartsWith` Ordinal: `the Netflix limit screen is showing` → `limit`, `no Netflix session` → `no-session`, inny → bez powodu); spoza `-Entered` przy pustym `-NotApplicable` → `COULD-NOT-RUN` bez powodu.
5. `2` przy `-NoGate`; `14` przy `-WatchKeysNotApplicable`; `15` przy `-not -EpisodePrompts` albo niepustym `-PromptGaps`; `17` przy `-LoginGap` → `NOT-APPLICABLE` bez powodu.
6. Reszta (także `setup`, `cleanup`, `end` bez problemu) → `PASS`.

**Przypadki `check-dpad-verdict.ps1`** (5.1 i pwsh; „wszystkie” = `-Entered` 1–17, `-EpisodePrompts` true, gdy nie podano inaczej; wynik niewymieniony = `PASS`; inna lista albo problem z `Get-StepLineProblems` = `CASE FAIL` z listą i oczekiwaną):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `old-list-gone` | AST skryptu i 13 plików | 0 zmiennych o nazwie starej listy (bez względu na wielkość liter i `script:`); 1 przypisanie `$mapExcluded` na najwyższym poziomie skryptu, 0 w plikach | inaczej `CASE FAIL` z liczbami |
| `map-list (0 entries: )` | prawdziwa mapa | 0 wpisów, 0 problemów | jw. |
| `map-exclusions: an excluded step` | `check-netflix-dpad#5` z `DW-94`, `#6` bez `excluded` | 1 wpis `5`, `check-netflix-dpad#5`, `DW-94`; 0 problemów | jw. |
| `map-exclusions: no excluded field` | pozycje bez `excluded` | 0 wpisów, 0 problemów | jw. |
| `map-exclusions: another check` | `check-netflix-screens#5` z `DW-1` | 0 wpisów, 0 problemów | jw. |
| `map-exclusions: a step that is not numbered` | `check-netflix-dpad#cleanup` z `DW-1` | 1 problem z tym id | jw. |
| `map-exclusions: a step not in $Steps` | `check-netflix-dpad#18` z `DW-1` | 1 problem z tym id | jw. |
| `map-exclusions: a dw that is not DW-n` | `#5` z `94` | 1 problem `excluded must be DW-<n>` | jw. |
| `map-exclusions: not JSON` | `{` | 1 problem `the map is not JSON` | jw. |
| `map-exclusions: the verdict` | wpisy pierwszego przypadku, problem `5 right-settled` | `Get-DpadVerdict`: kod 0, linia `excluded 5 check-netflix-dpad#5 (DW-94): right-settled` | jw. |
| `steps: a full run` | wszystkie | 20 × `PASS` | jw. |
| `steps: a run without -EpisodePrompts` | `-EpisodePrompts` false | `15 NOT-APPLICABLE` | jw. |
| `steps: no gate` | `-NoGate` | `2 NOT-APPLICABLE` | jw. |
| `steps: no progress-card for the watch keys` | `-WatchKeysNotApplicable 'no progress-card'` | `14 NOT-APPLICABLE` | jw. |
| `steps: a part of step 15 could not run` | `-PromptGaps 'no intro button'` | `15 NOT-APPLICABLE` | jw. |
| `steps: the login gap of step 17` | `-LoginGap` | `17 NOT-APPLICABLE` | jw. |
| `steps: a problem in step 5` | problem `5` | `5 FAIL` | jw. |
| `steps: a problem of a sub-step` | problem `13e` | `13 FAIL` | jw. |
| `steps: a problem wins over no gate` | `-NoGate`, problem `2` | `2 FAIL` | jw. |
| `steps: run aborted in step 4` | `-Entered` 1–4, problem `4` abort, `-StoppedIn 4` | `4 FAIL`, `5`–`17 COULD-NOT-RUN` | jw. |
| `steps: run aborted in setup` | `-Entered` puste, problem `setup` abort, `-StoppedIn setup` | `setup FAIL`, `1`–`17 COULD-NOT-RUN` | jw. |
| `steps: the limit screen in step 12` | `-Entered` 1–12, `-StoppedIn 12`, `-NotApplicable` limitu | `12`–`17 NOT-APPLICABLE limit` | jw. |
| `steps: no session in step 1` | `-Entered 1`, `-StoppedIn 1`, `no Netflix session in profiles\netflix: ...` | `1`–`17 NOT-APPLICABLE no-session` | jw. |
| `steps: another not applicable stop` | `-Entered` 1–3, `-StoppedIn 3`, `no card inside the screen ...` | `3`–`17 NOT-APPLICABLE` bez powodu | jw. |
| `steps: a problem before a limit in the same step` | jak limit, problem `12` | `12 FAIL`, `13`–`17 NOT-APPLICABLE limit` | jw. |
| `steps: a cleanup problem` | problem `cleanup` | `cleanup FAIL` | jw. |
| `steps: an end problem` | problem `end` | `end FAIL` | jw. |
| `steps: a problem outside every step` | problem `x` | 20 × `FAIL` | jw. |
| `steps: could not run, lock` / `busy` / `no reason` | `-CouldNotRun`, `-Reason` `lock` / `busy` / `''` | 20 × `COULD-NOT-RUN lock` / `busy` / bez powodu | jw. |
| `record-steps` | `Reset-Recording`, `Enter-Step` 1–6, `Problem 'x'` w 6, ciało `catch` skryptu, potem wywołanie `Write-DpadSteps` najwyższego poziomu skryptu (z AST) przy `$EpisodePrompts` false i `$watchKeysNotApplicable` `$null` | `1`–`5 PASS`, `6 FAIL`, `7`–`17 COULD-NOT-RUN`, `setup`, `cleanup`, `end PASS` | jw. |
| `record-steps-could-not-run` | instrukcje ciała `Stop-CouldNotRun` z AST bez `exit`, `$Reason 'x'`, `$StepReason 'lock'` | 20 × `COULD-NOT-RUN lock`, potem `VERDICT not applicable: x`; ostatnia instrukcja ciała to `exit 2` | jw. |
| `stop-step-reasons` | 17 wywołań `Stop-CouldNotRun` najwyższego poziomu (AST) | `-StepReason` jak w Boundaries (1 `lock`, 1 `no-profile`, 3 `busy`, 12 bez) | jw. |

Razem 33 nowe przypadki: 107 linii `CASE PASS` na edycję (dziś 74).

**`run-check-selftests.ps1`** (jednorazowy skrypt dev na kopii w folderze tymczasowym, Verification):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| dziecko zielone | `CASE PASS a`, `CASE PASS b`, exit 0 | `CASE PASS t1.ps1: a`, `CASE PASS t1.ps1: b`, `CASE PASS t1.ps1: exit` | exit 0 runnera |
| dziecko z FAIL | `CASE FAIL c` + `    why`, exit 1 | `CASE FAIL t2.ps1: c` + `    why`, `CASE FAIL t2.ps1: exit` z powodem | exit 1, `SELFTEST FAIL` |
| exit 0 z FAIL | `CASE FAIL c`, exit 0 | `CASE FAIL t3.ps1: exit` („exit 0 but 1 FAIL cases”) | exit 1 |
| exit 0 bez PASS | brak linii, exit 0 | `CASE FAIL t4.ps1: exit` („no PASS case”) | exit 1 |
| SKIP | `CASE SKIP s: why`, `CASE PASS a`, exit 0 | `CASE SKIP t5.ps1: s: why` | exit 0 |
| brak pliku | `missing.ps1` | `CASE FAIL missing.ps1: exit` („does not exist”) | exit 1 |

Żywy bieg (tylko kontrakt, `not-applicable`: live checks off): 20 linii `STEP` przed `Evidence:` i linią `VERDICT`; w każdym wyjściu `Stop-CouldNotRun` 20 linii `STEP` przed `VERDICT not applicable`.

</intent-contract>

## Code Map

Numery linii na `574bd73`.

- `tools/check-netflix-dpad.ps1` (599 linii, ASCII, CRLF):
  - nagłówek 1–121: kroki 30–60, „Known red steps” 64–75, `$ExcludedSteps` w 86–87, `-BreakStep` 99–104, `-SelfTest` 106–111.
  - `if ($SelfTest)` 138–144 (wywołanie runnera, bez zmian); import 148–150.
  - komentarz i `$ExcludedSteps = @()` 232–241; `$problems`, `$enteredSteps`, `$stepStarts` 243–246; `$script:currentStep`, `stoppedIn` 247–249; `$promptGaps` 278.
  - `Stop-CouldNotRun` 283 (jedna linia); `Stop-NotApplicable` 285–290; `Test-StepCovered` 292–302, `Find-StepExclusion` 304–311, `Get-DpadVerdict` 313–378 (komentarz o liście 315), `Get-PassClaims` 380–393 (te cztery do `verdict.ps1`); `Add-ProblemRecord` 395–398; `Problem` 400–406 (lista 403); `Enter-Step` 408–419.
  - `$dpadFiles` 424, pętla plików 425–431, dot-source pomocników 432–433; preflight 436–472 (17 wywołań `Stop-CouldNotRun`: 436–451, 467–472, 478).
  - `try` 489–513 (kroki z plików 503–512); `catch` 514–517; `finally` 518–544; koniec `end` 547–554; werdykt 557; `summary` 558; `Write-Host ''` 560; `if ($ExcludedSteps.Count -eq 0)` 569, `Get-PassClaims` 591; `exit $verdict.code` 599.
- `tools/check-netflix-dpad/*.ps1` -- 12 plików (helpers 598 linii, page-expressions 590; reszta 93–535); każdy zaczyna się strażnikiem (wzór dla `verdict.ps1`); `Enter-Step` tylko w plikach kroków (`1`–`17`). `steps-14-watch-keys.ps1` 87: komentarz o starej liście (214 jej nie nazywa). Fakty dla `Write-DpadSteps`: `$script:noGate` (steps-01-02 69), `$watchKeysNotApplicable` (steps-14-watch-keys 223, 236, 476), `$episodePromptsRan`/`$promptGaps` (steps-15 149–292), `$script:loginGap` (steps-16-17 66).
- `tools/check-dpad-verdict.ps1` (590 linii): import 57, ledger 59; parse 63–66; wyciąganie 68–72 (przenieść po `$parsedFiles`); `Get-SplitFiles` 82–116, `Get-SplitProblems` 131–170 (bez zmian); `$parsedFiles` 172; blok `list` 174–178; `Report` 180–184; `Get-ListShapeProblems` 187–200; `script-list` 202–204; `$list` 293–297; `$cases` 304–410; `Reset-Recording` 468–476; `record-*` 477–546; `script-call` 549–563 (lista 551); `summary-json` 577–584.
- `tools/run-check-selftests.ps1` (54 linie): pętla 31–51 (wzorce 41–44, werdykt skryptu 47–50), podsumowanie 52–53.
- `tools/MediaStation.Checks.psm1` -- tylko użycie: `Write-StepResult` (1599), `Get-StepLineProblems` (1614), `Write-CaseResult` (1661), powody kroku (1581); eksportowane.
- `tools/coverage-map.json` -- 178 pozycji; 20 nowych na końcu `items` (ASCII, CRLF, bez BOM).
- `tools/test-coverage-map.ps1`, `tools/coverage-map.schema.md` -- tylko odczyt (schemat linia 29: `excluded` ocenia skrypt żywego biegu, linia `STEP` dalej `PASS|FAIL`).
- `tools/check-checks-module.ps1` -- tylko odczyt: skanuje też `tools/check-netflix-dpad/*.ps1` (200–209), `$stopCommands` 260, `Get-LooseStopDefinitions` 322–331, `$foregroundChecks` 372–378 (z `check-netflix-dpad.ps1`), `Get-LockGaps`/`Test-StopsWithTwo` 379–445.
- `tools/check-osk-netflix.ps1` 225 -- tylko odczyt: woła ten sam runner (jego wyjście `-SelfTest` też przechodzi na `CASE`).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-127 1303–1312 (linia `Update` po linii `Update 2026-11-09`), ostatni wpis DW-437 4726.
- `web/page/drivers/netflix/focus-gate.test.ts`, `focus-header.test.ts`, `focus-modal.test.ts`, `focus-progress-row.test.ts`, `page-error.test.ts`, `back.test.ts`, `fixtures/` -- tylko odczyt: źródło powodów pozycji.

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-netflix-dpad/verdict.ps1` -- nowy plik: strażnik, cztery funkcje przeniesione słowo w słowo, `Get-MapExclusions`, `Get-DpadStepResults` -- limit 600 linii, czyste reguły dla `check-dpad-verdict`.
- [x] `tools/check-netflix-dpad.ps1` -- `$Steps`, `$stepLedger`, `Write-DpadSteps`, `-StepReason`, `verdict.ps1` w `$dpadFiles` i dot-source, odczyt mapy, `$mapExcluded`, wywołanie na końcu, nagłówek; bez `$ExcludedSteps` -- protokół kroków i jeden właściciel wykluczenia (AD-22).
- [x] `tools/check-netflix-dpad/steps-14-watch-keys.ps1` -- linia komentarza 87 -- tekst bez starej listy.
- [x] `tools/check-dpad-verdict.ps1` -- wyciąganie z plików, `old-list-gone`, `map-list`, `map-exclusions:`, `steps:`, `record-steps*`, `stop-step-reasons`, `$mapExcluded` w nagraniu, nagłówek -- przypadki pola `excluded` w miejscu przypadków listy.
- [x] `tools/run-check-selftests.ps1` -- linie `CASE` przez `Write-CaseResult`, przypadek `<plik>: exit` -- `-SelfTest` na `Write-CaseResult` (AD-20).
- [x] `tools/coverage-map.json` -- 20 pozycji z Design Notes -- bijekcja kroków (R1).
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- `Update` DW-127, wpis `DW-NEW-3.16-1` -- ślad decyzji.
- [x] Ten plan -- liczby „po”, zapis poleceń i bramki -- dowód.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when `tools/check-dpad-verdict.ps1` biegnie w 5.1 i w pwsh, then exit 0, 107 linii `CASE PASS`, każda nazwa raz, 0 `CASE FAIL`, `All verdict cases passed.`; z `-BreakCase 'steps: a full run'` exit 1.
- Given ta sama gałąź, when `tools/check-netflix-dpad.ps1 -SelfTest` biegnie w 5.1 i w pwsh, then exit 0, 477 linii `CASE PASS` (472 przypadki dzieci i 5 `<plik>: exit`), 0 `CASE FAIL`, każda nazwa raz, 0 linii od `ok ` i od `FAIL `, ostatnia linia `SELFTEST PASS: check-netflix-dpad: 472 cases in 5 test scripts`.
- Given ta sama gałąź, when `tools/check-osk-netflix.ps1 -SelfTest` biegnie w 5.1 i w pwsh, then exit 0, 282 linie `CASE PASS`, `SELFTEST PASS: check-osk-netflix: 280 cases in 2 test scripts`.
- Given ta sama gałąź, when biegnie jednorazowy skrypt runnera (Verification), then każdy wiersz macierzy runnera daje oczekiwane linie i kod, `RUNNER PASS`.
- Given ta sama gałąź, when biegnie `3.11-ast-steps.ps1` na `tools/check-netflix-dpad.ps1`, then `declarations=1`, 20 kroków jak w Boundaries, `missing=[]`, `ASTSTEPS PASS`; z `-Replace "Write-StepResult -Id 'end'" -With "Write-StepResult -Id 'x'"` `missing=[end]`, exit 1.
- Given ta sama gałąź, when `tools/check-checks-module.ps1 -NoDesktop` biegnie w pwsh i w 5.1, then exit 0, `All module cases passed.`, `dpad-files-found (13 ...)`, `stop-functions`, `lock-callers`, `lock-required`, `module-calls-exported` zielone.
- Given inwentarz `3.15-merge-gate\inventory`, when `tools/test-coverage-map.ps1` biegnie na mapie repo w 5.1 i w pwsh, then exit 0, `MAP covered=2 live-only=165 gap=31`, `MAPTEST PASS`; `-SelfTest` w obu edycjach `SELFTEST PASS`; kopia bez `check-netflix-dpad#end` i kopia z dodatkowym `check-netflix-dpad#18` dają exit 1 i jedną linię `FAIL` z tym id, kopia bez zmian exit 0.
- Given ta sama gałąź, when biegnie `git grep -n ExcludedSteps -- tools`, then każde trafienie jest linią komentarza w `tools/check-dpad-verdict.ps1`; when biegnie `git diff 574bd73 -- tools/check-netflix-dpad/`, then poza nowym `verdict.ps1` zmieniona jest tylko linia komentarza 87 `steps-14-watch-keys.ps1`; when jednorazowy skrypt porównuje tekst czterech funkcji z `574bd73` i z `verdict.ps1` (AST), then różni się tylko linia komentarza o liście w `Get-DpadVerdict`.
- Given ta sama gałąź, when sprawdzić bajty zmienionych `.ps1` i mapy, then brak BOM, tylko ASCII, CRLF; `check-netflix-dpad.ps1` i `verdict.ps1` mają najwyżej 600 linii.
- Given ta sama gałąź po ostatnim commicie kodu, when bramka biegnie raz ze świeżym `-Ref`, then `GATE PASS`, `DOTNET passed=6087 failed=0 skipped=0`, `RUNNER selftest passed=4144 failed=0 skipped=0`, `RUNNER check passed=1278 failed=0 skipped=30`, `CHECKS runs=14 failed=0 desktopExcluded=30`, `MAP covered=2 live-only=165 gap=31`; pełne wyjście w `3.16-dev-test-<k>.log`. `FAIL gate-mutex` to could-not-run: nowy `-Ref` i jeszcze jeden bieg.
- Given biegi z AC 1–3, when porównać czas z biegami planu (`check-dpad-verdict` 3,2 s; `-SelfTest` dpad 146 s i 145 s; osk 23 s), then każdy rośnie najwyżej o ok. 5 s; więcej dev zapisuje w planie dla Epic Leada (nie porażka ticketu).

## Implementation Notes

- 2026-12-05, Dev 3.16 (bmad-build-auto, `3.16 full`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home). Baza `574bd7360d2a042b50c066293a2ec5ab76f8ac5b`. Commity kodu: `749d687` (zmiana) i `a80d251` (poprawki po przeglądzie).
- Pliki: `tools/check-netflix-dpad/verdict.ps1` (nowy, 190 linii: cztery funkcje przeniesione słowo w słowo, `Get-MapExclusions`, `Get-DpadStepResults`); `tools/check-netflix-dpad.ps1` (543 linie: `$Steps`, `$stepLedger`, `Write-DpadSteps`, `Stop-CouldNotRun -StepReason`, odczyt mapy, `$mapExcluded`, nagłówek; bez `$ExcludedSteps`); `tools/check-netflix-dpad/steps-14-watch-keys.ps1` (jedna linia komentarza); `tools/check-dpad-verdict.ps1` (107 przypadków); `tools/run-check-selftests.ps1` (linie `CASE` przez `Write-CaseResult`); `tools/coverage-map.json` (20 pozycji); `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (linia `Update` w DW-127, wpis `DW-NEW-3.16-1`); `tools/check-dpad-login-step.ps1` (patrz niżej).
- Odstępstwa od planu i decyzje (2026-12-05 (auto)):
  1. **`tools/check-dpad-login-step.ps1` (luka planu).** Ten skrypt wyciąga `Get-DpadVerdict`, `Find-StepExclusion` i `Test-StepCovered` z AST `tools/check-netflix-dpad.ps1`. Po przeniesieniu funkcji do `verdict.ps1` dostał zmienioną ścieżkę tych trzech wywołań (i dwie linie opisu). Bez tego `-SelfTest` checku dpad (AC 2) by nie przeszedł. Inne skrypty testowe checku (`check-watch-keys-prompt`, `check-dpad-title-steps`, `check-run-entries`) nie czytają przeniesionych funkcji (`git grep`; 472 przypadki dzieci zielone).
  2. **`$Steps` w `check-dpad-verdict.ps1` przez `Set-Variable`.** Test mapy (`tools/test-coverage-map.ps1`) czyta każdy `tools/check-*.ps1` w poszukiwaniu przypisania `$Steps` na najwyższym poziomie i wymaga pozycji mapy na krok. Zwykłe przypisanie w tym self-teście dawało `FAIL check-dpad-verdict: $Steps must be a literal`. Self-test czyta literał z AST checku i ustawia `$Steps` przez `Set-Variable -Scope Script`, bo wyciągnięte funkcje czytają `$Steps` z tego zakresu.
  3. **`Get-DpadStepResults`: krok „wszedł” i „stanął” przez `Test-StepCovered`.** Plan mówi „numerowany `s` spoza `-Entered`” i „`s` = `-StoppedIn`”. Kod liczy też podkrok (`13e` należy do `13`), tak jak reguła problemu kroku. Dla ids 1-17 wynik jest ten sam co w planie; nadzbiór jest bezpieczniejszy, gdy kiedyś `Enter-Step` dostanie podkrok.
  4. **`$mapCheck` w `try`.** Po przeglądzie (ECH1) instrukcja odczytu mapy łapie wyjątek `ReadAllText` i daje problem `the map cannot be read: ...`, więc brakujący plik też kończy się linią `map: ...` i kodem 1. Plan podawał instrukcję bez `try`; reszta (jedno przypisanie `$mapExcluded`, `-Steps $Steps`) bez zmian.
  5. **Nazwy zmiennych.** PowerShell nie rozróżnia wielkości liter: `$entered` w `Get-DpadStepResults` nadpisałby parametr `$Entered`, a `$steps` kolidowałoby z `$Steps`. Kod używa `$reached`, a self-test `$stepId` i `$dpadStepList`.
  6. **Przypadki w `check-dpad-verdict.ps1`.** `record-steps` ma po przeglądzie trzy biegi: przerwany w kroku 6, po jednym fakcie luki naraz (2, 14, 15, 17) i zatrzymany w kroku 12 na limicie, więc zamiana nazw faktów w wywołaniu skryptu daje `CASE FAIL`. `map-exclusions: the verdict` uruchamia instrukcje startu skryptu na pliku mapy z `excluded`, na wadliwej mapie i na brakującym pliku. Próby mutacji (zamiana `NoGate` z `LoginGap`, brak `-Steps $Steps`) dały `CASE FAIL`; kopia w `%TEMP%` usunięta.
  7. **Bramka.** Pierwszy bieg (`-Ref 3.16-dev-1`, commit `749d687`) przerwałem po przeglądzie, bo poprawki zmieniły kod; `3.16-dev-test-gate-interrupted.log` (bez czerwonych kroków do przerwania). Bieg do zapisu: `-Ref 3.16-dev-2`, commit `a80d251`. Bieg czekał na `Local\MediaStation.Gate`, bo bramka innej sesji trzymała mutex; po zwolnieniu przeszedł.
- Zaskoczenia: `Write-CaseResult` w runnerze nie dopuszcza powtórzonej nazwy (ledger), więc runner łapie wyjątek i liczy go jako porażkę, a nie przerywa biegu; w biegach 0 powtórzeń. Skrypt Pythona i polecenia z `\` w powłoce traciły podwójny ukośnik (dotyczy tylko narzędzi dev w `%TEMP%`, nie repo).

## Plan Change Log

## Review Triage Log

Lensy: `blind-hunter` (BH1-BH12), `edge-case-hunter` (ECH1-ECH4), `verification-gap` (VG1-VG2 i dwa w „Other findings”: VG3, VG4), `intent-alignment` (IA1-IA7: opis rozbieżności). Wykonane poprawki (6 wpisów `patch`, wszystkie `low`): BH5, BH6, BH8, ECH1 z ECH4, VG1, VG4; jeden `defer` (VG2). Commit poprawek: `a80d251`.

### 2026-12-05 — Review pass
- verdicts: 27 findings — high 0, medium 0, low 14, false 13, maybe-false 0
- findings:
  - `[false]` `[reject]` BH1: powody `limit` i `no-session` zależą od tekstu komunikatu (`StartsWith`) — komunikat w plikach kroków i test mają ten sam tekst; zmiana tekstu w kroku zmieniłaby też wynik `steps: the limit screen in step 12` dopiero po zmianie testu, więc to nie jest ukryta regresja; wzorzec z 3.15 (`Get-NetflixStepReason`). Test czytający teksty z plików kroków dodawałby przypadek i zmieniał liczby AC.
  - `[false]` `[reject]` BH2: `Write-DpadSteps` ma 20 wywołań na sztywno — celowo (AST bijekcji w teście mapy i strażnik 3.22 czytają skrypt); dryf łapią `3.11-ast-steps.ps1`, test mapy i każdy przypadek `steps:` przez `Get-StepLineProblems -Steps $Steps`.
  - `[low]` `[reject]` BH3: brak przypadku `no-profile` w `steps:` — powód `no-profile` pokrywa `stop-step-reasons` (mapowanie wywołań) i moduł go zna; nowy przypadek zmieniłby liczbę 107 z AC.
  - `[low]` `[reject]` BH4: `Get-MapExclusions` przyjmuje JSON `null`, `{}` i mapę bez `items` bez problemu — skutek to brak wykluczeń, więc znany czerwony krok liczy się jako błąd (kod 1, nie ukryty); kształt mapy sprawdza test mapy w bramce. Strażnik dodałby gałąź bez realnego skutku.
  - `[low]` `[patch]` BH5: nagłówek skryptu opisuje wykluczenie podkroku (`13` kryje `13e`, własny `Enter-Step`) obok reguły „cały numerowany krok” z mapy — poprawiony tekst: opis dotyczy czystej `Find-StepExclusion`, mapa ma tylko całe kroki (DW-NEW-3.16-1). Przypadki `Find-StepExclusion` zostają (plan: „pozostałe przypadki bez zmian”).
  - `[low]` `[patch]` BH6: opis `-SelfTest` mówi `CASE <script>: <case>`, a wyjście ma `CASE PASS|FAIL|SKIP <script>: <case>` — tekst poprawiony. Druga część uwagi (`name` wpisu to `id` pozycji) to decyzja planu (linia werdyktu wskazuje pozycję mapy).
  - `[false]` `[reject]` BH7: linia `STEP` pokazuje `FAIL` dla kroku wykluczonego, a `VERDICT` kod 0 — celowo: schemat mapy (linia 29) mówi, że linię `STEP` czyta skrypt żywego biegu i on stosuje `excluded`; rekord `summary` ma zostać bez zmian (plan, Never).
  - `[low]` `[patch]` BH8: nagłówek mówi, że każdy bieg drukuje 20 linii, a `missing <plik>`, `parse errors`, `map: ...` i wyjątek poza `try` nie drukują żadnej — nagłówek dopisuje te wyjątki (DW-431).
  - `[low]` `[reject]` BH9: powtórzona nazwa przypadku zwiększa `$failed` o 1 za przypadek, nie za skrypt, więc podsumowanie „N of M test scripts” może mieć N większe niż M — dziś żaden skrypt nie powtarza nazwy (0 powtórzeń w biegach), a poprawka to osobny licznik i gałąź; wynik i tak jest `SELFTEST FAIL`, kod 1.
  - `[false]` `[reject]` BH10: `LastIndexOf(': ')` dzieli linię `CASE SKIP` — reguła modułu: powód nie ma dwukropka, więc ostatni `: ` dzieli dobrze także nazwę z dwukropkiem; liczenie `SKIP` do `n` i „brak PASS” wynikają z macierzy planu (0 `SKIP` w biegach).
  - `[false]` `[reject]` BH11: runner nadpisuje `PSModulePath` i importuje moduł — plan każe tak jak checki (linia `PSModulePath` i `Import-Module -Force`); biegi w pwsh 7 i 5.1 przechodzą.
  - `[low]` `[reject]` BH12: pozycje mapy (`reason` kroku `cleanup` taki sam jak w `check-netflix-playback`, właściciel `epic-kontrakt-strony-headless`) — teksty są z tabeli planu; powód kroku `cleanup` jest ten sam, bo robi to samo; epika istnieje w inicjatywie.
  - `[low]` `[patch]` ECH1: brak lub blokada `coverage-map.json` rzuca w `ReadAllText` przed `Get-MapExclusions`, więc bez linii `map:` — instrukcja `$mapCheck` łapie wyjątek i daje problem `the map cannot be read: ...`; przypadek `map-exclusions: the verdict` uruchamia instrukcję startu na pliku, na wadliwej mapie i na brakującym pliku.
  - `[low]` `[reject]` ECH2: mapa `null` albo bez `items` — jak BH4 (kod 1 przy znanym czerwonym kroku, test mapy w bramce).
  - `[false]` `[reject]` ECH3: dwie pozycje z tym samym `id` i `excluded` dałyby dwa wpisy — test mapy (`the id is used twice`) odrzuca powtórzone `id` w bramce.
  - `[low]` `[patch]` ECH4: nagłówek twierdzi, że nieczytelna mapa daje linię `map:` — ten sam korzeń co ECH1, naprawiony razem.
  - `[low]` `[patch]` VG1: instrukcje startu (`$mapCheck`, `if ... exit 1`, `$mapExcluded =`) bez testu — przypadek `map-exclusions: the verdict` wyciąga je z AST skryptu i uruchamia na pliku mapy z `excluded`, na mapie z błędnym wpisem i na brakującym pliku, a `if` sprawdza statycznie (`'map: '` i `exit 1`); próba mutacji (bez `-Steps $Steps`) daje `CASE FAIL`.
  - `[low]` `[defer]` VG2: `tools/run-check-selftests.ps1` nie ma testu w repo — to była luka przed zmianą (runner nigdy nie miał testu); plan (AC 4) każe jednorazowy skrypt dev, nie test w repo; zapisany w `deferred` planu. Macierz 6 wierszy przeszła w 5.1 i w pwsh (`3.16-dev-runner.log`).
  - `[low]` `[reject]` VG3 (Other): miejsce wywołania `Write-DpadSteps` (przed `Evidence:`) nie jest sprawdzone przez test — kolejność w skrypcie jest widoczna w AST i w nagłówku; zmiana kolejności nie zmienia kodu wyjścia, a poprawka dodałaby test pozycji.
  - `[low]` `[patch]` VG4 (Other): `record-steps` wchodzi tylko w kroki 1-6 i nie wykryłby zamienionych nazw faktów (`NoGate` z `LoginGap`) — przypadek ma teraz też bieg z jednym faktem naraz (2, 14, 15, 17) i bieg zatrzymany w kroku 12 na limicie; próba mutacji (zamiana `NoGate` i `LoginGap`) daje `CASE FAIL record-steps`.
  - `[false]` `[reject]` IA1: `excluded` dla DW-96 nie ma w mapie — decyzja planu (Ticket Lead 2026-12-05 (auto)): DW-96 i DW-94 są zamknięte od 7.27, a wpis ukryłby regresję kroku 5 w żywym biegu; pole i jego przypadki są (`map-exclusions:`).
  - `[false]` `[reject]` IA2: stare przypadki `Get-DpadVerdict` dalej mają listy ręczne z `problem` i podkrokiem — plan: „pozostałe przypadki bez zmian”; funkcje werdyktu zachowują te reguły (DW-NEW-3.16-1 opisuje brak źródła w mapie).
  - `[false]` `[reject]` IA3: ticket mówi o krokach 1-14, kod ma 1-17 plus `setup`, `cleanup`, `end` — opis ticketu jest nieaktualny od 7.31 (Design Notes, „20 kroków”).
  - `[false]` `[reject]` IA4: nowe wyjście 1 przy złej mapie i linie `STEP` — to wymagania planu i AD-22, a istniejące kody wyjścia i kryteria PASS nie zmieniły się (tabela „Kody wyjścia przed i po”).
  - `[false]` `[reject]` IA5: zakres poza nazwanymi plikami (`verdict.ps1`, wspólny runner, `check-dpad-login-step.ps1`, `deferred-work.md`) — `verdict.ps1` i runner są w planie; `check-dpad-login-step.ps1` bierze trzy funkcje z pliku skryptu, więc po ich przeniesieniu musiał dostać nową ścieżkę (luka planu, zmiana tylko ścieżki; zapis w Implementation Notes); żaden inny test nie czyta przeniesionych funkcji (`git grep`, 472 przypadki zielone).
  - `[false]` `[reject]` IA6: wynik `grep ExcludedSteps tools` nieweryfikowalny z diffu — `git grep -n ExcludedSteps -- tools` daje jedno trafienie, komentarz w `tools/check-dpad-verdict.ps1` (`3.16-dev-moved.log`).
  - `[false]` `[reject]` IA7: strażnik `verdict.ps1` (`InvocationName -ne '.'`) nie jest uruchamiany przez test — przypadek `split-files` sprawdza, że pierwsza instrukcja pliku to strażnik o tym tekście (jak w 12 innych plikach); wykonanie strażnika to ten sam wzorzec bez zmian.

## Design Notes

**Decyzje (2026-12-05 (auto), Plan 3.16, ran on ALDER):**
- **DW-96 nie dostaje `excluded`.** Opis ticketu i brief mówią o znanym czerwonym kroku 5 (DW-96). To nieaktualne: DW-96 jest `done` od 2026-11-05, DW-94 `done` od 2026-11-06 (7.27; żywy bieg na UM760 z pustą listą, kod 0), `$ExcludedSteps` jest `@()`, nagłówek checku mówi „a run counts all steps 1-17”. Przykład w `AGENTS.md` (krok 5, DW-96) jest nieaktualny od 7.26 (DW-127, open). AD-22 daje `excluded` tylko znanemu czerwonemu krokowi, a wpis przy kroku 5 ukryłby w żywym biegu regresję kroku 5 (zmiana tego, co check sprawdza). Mapa nie ma więc żadnego `excluded`; pole i jego przypadki są w `check-dpad-verdict` (`map-exclusions:`) i w teście mapy (3.3). Ticket Lead może tę decyzję odwrócić: wtedy pozycja `check-netflix-dpad#5` dostaje `"excluded": "DW-96"` i AC mapy zostają.
- **Wykluczenie pochodzi z mapy (AD-22: `$ExcludedSteps` „znika albo powstaje z mapy”).** Check czyta pole `excluded` na starcie (`Get-MapExclusions`), więc kod wyjścia dla człowieka wyklucza ten sam krok co skrypt żywego biegu, a mapa jest jedynym właścicielem. Kody wyjścia i ich kryteria zostają (tabela niżej). Linia `STEP` nie zna wykluczenia (schemat, linia 29). Odrzucona druga droga (jak 3.14 `check-audio-tiles`: wywołanie bez listy): tu ticket każe `check-dpad-verdict` brać wykluczenie z mapy, a przypadki nagrania (`record-*`, `script-call`) sprawdzają, że werdykt skryptu dostaje tę listę.
- **Wpis z mapy to cały numerowany krok.** Mapa ma pozycję na krok z `$Steps`, bez podkroku i bez prefiksu `problem` (13.15, DW-373). `Find-StepExclusion` i `Get-DpadVerdict` dalej to obsługują (ich przypadki z własnymi listami zostają), ale źródła nie ma: `DW-NEW-3.16-1`. `name` wpisu to `id` pozycji, więc linia werdyktu wskazuje pozycję mapy (`excluded 5 check-netflix-dpad#5 (DW-94): ...`).
- **20 kroków.** Nagłówek numeruje kroki 1–17 (opis ticketu mówi 1–14, nieaktualne od 7.31) i opisuje problemy przed krokiem 1 (`setup`), w `finally` (`cleanup`) i po nim (`end`: szukanie identyfikatora, `-BreakStep` bez wejścia). Te problemy dają dziś `VERDICT FAIL`, więc dostają kroki (wzór `cleanup` w 3.15, `end` w 3.14); bez nich linie `STEP` byłyby same `PASS` przy werdykcie FAIL. Podkrok (`13e`) należy do kroku 13 (AD-22).
- **Wyniki częściowe:** krok 2 bez bramki, 14 bez `progress-card` albo z przyciskiem R5 (`$watchKeysNotApplicable`), 15 bez `-EpisodePrompts` albo z luką części, 17 z `loginGap` to `NOT-APPLICABLE` bez powodu (nagłówek: „did not run”, kod 2 albo słowa „did not run”; zamknięta lista powodów nie ma kodu). Krok 13 bez gracza (`backWatchRan` false) zostaje `PASS`: reszta kroku biegła, a werdykt to `PASS` ze słowami „the player did not run”. Krok 14 zatrzymany na panelu (`watchKeysStopped`) ma już problem, więc `FAIL`.
- **Nowy plik `verdict.ps1`.** `check-netflix-dpad.ps1` ma 599 linii, a `split-files` zakazuje ponad 600. Wywołania `Write-StepResult` zostają w skrypcie (AST bijekcji i strażnik 3.22 czytają skrypt checku), a cztery czyste funkcje werdyktu (ok. 100 linii) idą do pliku pomocniczego słowo w słowo. Skrypt po zmianie ma ok. 530 linii, `verdict.ps1` ok. 180.
- **Runner `-SelfTest` jest wspólny z `check-osk-netflix` (3.18).** Jeden format na runner: linie `CASE` dostają oba checki w tym tickecie, a 3.18 nie zmienia już runnera. Przełącznik tylko dla dpad dawałby dwa formaty, które 3.18 i tak by usunął. Nazwy dzieci są dziś unikalne w każdym wyjściu (plan, logi 3 i 5: 0 powtórzeń, 0 `SKIP`), więc ledger nie rzuca. Przypadki dzieci trafiają do inwentarza drugi raz (`check:` z tabeli bramki i `selftest:check-netflix-dpad#<plik>: <przypadek>`); to tylko liczby, bez nowego biegu.
- **Status pozycji** (reguła z 3.8–3.15): `covered` tylko wtedy, gdy test bez pulpitu sprawdza całą obserwację kroku: tu żaden. `gap` (`owner` `epic-kontrakt-strony-headless`) to kroki, których obserwacja to ring i stan strony Netflixa po akcji (3, 4, 5, 7, 12): testy `focus-*.test.ts` i `page-error.test.ts` sprawdzają je tylko w jsdom, a test L3 w headless Edge na nagranych fixture'ach może je sprawdzić. Reszta to `live-only`: prawdziwy proces, okno, foreground, kursor, mysz, klawiatura produktu, shell, odtwarzanie DRM, konto, log prawdziwego biegu. Bez `needsPerson`.
- **Znane kształty bez linii `STEP`** (jak 3.8–3.15; DW-431): wyjątek przed `try` (np. `Add-Type`, `Set-CheckContext`, zły `input.json`), brak pliku folderu albo błąd parsowania (exit 1, dziś też bez `VERDICT`), zła mapa (`map: ...`, exit 1), wyjątek w wewnętrznym `finally` (`Move-Item`) albo w instrukcjach `end`. Ścieżki `PASS`, `FAIL`, aborted, limit i lock sprawdzają przypadki `steps:` na fałszywych faktach, a okablowanie końca i `Stop-CouldNotRun` przypadki `record-steps*` i `stop-step-reasons` (szew tani: AST, jak dzisiejsze `record-*`).
- **Czas bramki:** nowe przypadki biegną w procesie (milisekundy); `selftests` i czyste checki ok. +2 s. Oczekiwane linie bramki: `RUNNER selftest passed=4144` (2626 + 2 × (477 + 282)), `RUNNER check passed=1278` (1212 + 2 × 33), `MAP covered=2 live-only=165 gap=31`, reszta jak w `3.15-merge-gate.log`.

**Kody wyjścia i kryteria PASS, przed i po** (verify 3):

| Kryterium | Przed (`574bd73`) | Po |
|---|---|---|
| 0 | każdy krok spoza wykluczeń bez problemu i nic poza krokami | to samo; wykluczenia z pola `excluded` mapy (dziś 0, jak lista `@()`) |
| 1 | co najmniej jeden liczony problem; `run aborted` liczy się też w kroku wykluczonym | to samo |
| 2 | stop „not applicable” (login, `limit`, brak stanu strony), brak bramki, część kroku 15, `loginGap`; przed biegiem lock albo brak buildu; 1 wygrywa z 2 | to samo |
| brak pliku folderu / błąd parsowania | `missing <path>` / `parse errors in <path>`, exit 1, bez `VERDICT` | to samo (13 plików) |
| zła mapa | nie dotyczy | nowe: `map: <problemy>`, exit 1, bez `VERDICT`, przed startem; mapa repo jest dobra |
| `-BreakStep` | problem w kroku, `end`, gdy nie wszedł (notatka przy stopie N/A) | to samo |
| linie `VERDICT`, słowa PASS, `summary` | z listy | te same teksty; lista z mapy |
| działania i problemy kroków | pliki `steps-*` | bez zmian (1 linia komentarza) |
| linie `STEP` | brak | nowe, przed `Evidence:` i przed `VERDICT not applicable`; nie zmieniają kodu |

**Pozycje mapy** (`reason` dokładnie ten tekst, ASCII; `run` = `tools/check-netflix-dpad.ps1`):

| id | status | `reason` |
|---|---|---|
| `check-netflix-dpad#setup` | live-only | the install copy of the real publish, the robocopy of the real netflix profile without caches and the throwaway tile written over the real apps.json; no test reads them |
| `check-netflix-dpad#1` | live-only | the start of the real app on the copy of the profile, and pageHello, cdpConnected and appWindowAttached in the log of a real run; no test starts the app |
| `check-netflix-dpad#2` | live-only | the ring on the remembered profile of the real gate with no key and no click, through a new document and a synthetic wake of inject-power.ps1, and the OK of the remote through the real app in the foreground; focus-gate.test.ts checks the gate rule on profiles.html in jsdom only |
| `check-netflix-dpad#3` | gap | the cards of the real /browse inside the screen, the recorder of the probe and a row with a right button; the focus tests read browse.html in jsdom only, and an L3 test in headless Edge on the recorded browse fixture can check the state that the page reports |
| `check-netflix-dpad#4` | gap | the ring over the rows of the real /browse with the arrows of the remote, the nearest card of the next row within 150 px in x; the focus tests check the engine on browse.html in jsdom only, and an L3 test in headless Edge on the recorded browse fixture can send the same actions and check the ring |
| `check-netflix-dpad#5` | gap | the ring over the cards with the real carousel and its transition, counted in titles, and the ring back on screen after each page turn (DW-94, DW-128); focus-progress-row.test.ts checks the travel on browse-progress-row.html in jsdom only, and an L3 test in headless Edge on the recorded fixture can check the ring with the real CSS transition |
| `check-netflix-dpad#6` | live-only | an arrow key held on the real keyboard through the input of the app: the deliveries of its repeats, one key per action and the last delivery after the release; no test holds a real key |
| `check-netflix-dpad#7` | gap | OK opens the detail modal of the card, the ring stays in the modal and comes back to the clicked card after the close; focus-modal.test.ts checks modal.html in jsdom only, and an L3 test in headless Edge on the recorded modal and browse fixtures can check it |
| `check-netflix-dpad#8` | live-only | raw keys of Input.dispatchKeyEvent do nothing on the real page, and a stray keydown is named by its step, the owner of the real foreground and its class; check-dpad-title-steps checks the breakdown only on artificial facts |
| `check-netflix-dpad#9` | live-only | the system cursor over the real app window hides after 4 s with no input (GetCursorInfo); no test reads the real cursor |
| `check-netflix-dpad#10` | live-only | the physical mouse (SetCursorPos and mouse_event) still moves and clicks on the real page; no test moves the real mouse |
| `check-netflix-dpad#11` | live-only | the ring on the header, the search field and the results of the real /search, the keyboard of the product that opens on the focus of the field and types the letter with the D-pad, and focusin under the ring; focus-header.test.ts and text-focus.test.ts check the rules in jsdom only, and the keyboard is a window of the real app |
| `check-netflix-dpad#12` | gap | the ring on the main action of the real error screens (/watch/1 and an unknown address); page-error.test.ts checks error.html in jsdom only, and an L3 test in headless Edge on the recorded error fixture can check the ring |
| `check-netflix-dpad#13` | live-only | Back of the remote leaves the modal, the title, the search and the player the way a TV remote does, and goes out to the real shell from the root screens and from a busy page; back.test.ts checks the page rule in jsdom only |
| `check-netflix-dpad#14` | live-only | the keys of the remote on the real /watch with DRM playback: OK pauses and resumes, the side arrows skip 10 s, the control bar, the ring on its buttons and the audio and subtitle panel on the real account; the watch tests check the rules on fixtures in jsdom only, and no test plays a real video |
| `check-netflix-dpad#15` | live-only | the skip and next-episode buttons of the real player, found by seeks on the real account; each run moves the position by about 22 s, so the step runs only with -EpisodePrompts and is NOT-APPLICABLE without it; check-watch-keys-prompt checks the rules on artificial facts only |
| `check-netflix-dpad#16` | live-only | Home of the remote over the real app, and no [MediaStation] entry and no keydown outside the player on the documents of a real run; no test reads them |
| `check-netflix-dpad#17` | live-only | a restart of the real app with the ring on the remembered profile, and the ring on the main action of the login page after the cookies of the copy are cleared; check-dpad-login-step checks the paths only on artificial facts |
| `check-netflix-dpad#cleanup` | live-only | the close of the real app, the deletion of the copy of the netflix profile and of the install copy, and the real apps.json put back; no test reads them |
| `check-netflix-dpad#end` | live-only | the search for a 26-character profile identifier in measurements.jsonl and in the app log of a real run, and a -BreakStep step that the run never entered; no test reads them |

Razem 15 `live-only` i 5 `gap`. Mapa po zmianie: 198 pozycji, `MAP covered=2 live-only=165 gap=31`.

**Teksty `deferred-work.md`:**
- DW-127, nowa linia po `Update 2026-11-09 ...`: `Update 2026-12-05 (auto), Plan 3.16, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): od 3.16 listy w skrypcie nie ma; znany czerwony krok to pole `excluded` pozycji `check-netflix-dpad#<krok>` w `tools/coverage-map.json` (AD-22), a check czyta je na starcie. Przykład w AGENTS.md (krok 5, DW-96) dalej cytuje zamknięty wpis; regułę zmienia epic-zywy-bieg-raz-na-epike (AD-22, Done when 7 epiki mapy).`
- `### DW-NEW-3.16-1: Pole `excluded` mapy wyklucza cały numerowany krok `check-netflix-dpad`; podkrok i prefiks problemu (DW-373) nie mają pola w mapie.`; origin: 3.16 (kroki i mapa: check-netflix-dpad), 2026-12-05 (auto), Plan 3.16; ran on ALDER (B760 Pro RS/D4, Windows 11 Home); location: `tools/coverage-map.json`, `tools/coverage-map.schema.md` (pole `excluded`), `tools/check-netflix-dpad/verdict.ps1` (`Get-MapExclusions`, `Find-StepExclusion`); source_spec: ten plan (`## Design Notes`); severity: low; reason: do 3.16 wpis listy mógł mieć podkrok (`13e`) i pole `problem` (prefiks, 13.15). Mapa ma jedną pozycję na krok `$Steps` i `excluded` bez prefiksu, więc znany czerwony problem kroku 14 (np. DW-156) wykluczy cały krok 14 (poza `watch-keys-r5:` i `watch-keys-next-late:`, których `Find-StepExclusion` nigdy nie wyklucza). Funkcje werdyktu to obsługują, brakuje źródła; pole prefiksu to zmiana schematu (architektura); owner: epic-zywy-bieg-raz-na-epike (wynik `excluded` żywego biegu); status: open.

**Liczby kroków i przypadków** (przed: biegi planu na `574bd73`, logi `3.16-plan-test-1..7.log`; „po” wypełnia dev z biegów):

| Co | Przed | Po (plan) |
|---|---|---|
| kroki `check-netflix-dpad` | 0 (bez `$Steps`), `$ExcludedSteps = @()` | 20, bez `$ExcludedSteps` |
| `check-dpad-verdict` (5.1 i 7) | 74 `CASE PASS` | 107 `CASE PASS` |
| `check-netflix-dpad -SelfTest` (5.1 i 7) | 439 + 5 linii `ok   `, 0 `CASE`, `SELFTEST PASS: ... 439 cases in 5 test scripts` | 477 `CASE PASS`, 0 `ok   `, `472 cases in 5 test scripts` |
| `check-osk-netflix -SelfTest` (5.1 i 7) | 280 + 2 linie `ok   `, 0 `CASE` | 282 `CASE PASS`, 0 `ok   `, `280 cases in 2 test scripts` |
| pliki `tools/check-netflix-dpad/` | 12 | 13 |
| mapa | 178 pozycji, `MAP covered=2 live-only=150 gap=26` | 198, `MAP covered=2 live-only=165 gap=31` |

**Liczby po zmianie** (dev, ran on ALDER, na `a80d251`; „po (plan)” z tabeli wyżej sprawdzone w biegach):

| Co | Po (plan) | Po (dev, z biegów) |
|---|---|---|
| kroki `check-netflix-dpad` | 20, bez `$ExcludedSteps` | 20; `git grep -n ExcludedSteps -- tools`: 1 trafienie, komentarz w `check-dpad-verdict.ps1` |
| `check-dpad-verdict` (5.1 i 7) | 107 `CASE PASS` | 107 `CASE PASS`, 0 `CASE FAIL`, 0 powtórzeń |
| `check-netflix-dpad -SelfTest` (5.1 i 7) | 477 `CASE PASS`, `472 cases in 5 test scripts` | 477, 0 `ok   `, 0 `FAIL `, `SELFTEST PASS: check-netflix-dpad: 472 cases in 5 test scripts` |
| `check-osk-netflix -SelfTest` (5.1 i 7) | 282 `CASE PASS`, `280 cases in 2 test scripts` | 282, `SELFTEST PASS: check-osk-netflix: 280 cases in 2 test scripts` |
| pliki `tools/check-netflix-dpad/` | 13 | 13 (`dpad-files-found (13 check-netflix-dpad/*.ps1)`) |
| mapa | 198, `MAP covered=2 live-only=165 gap=31` | 198, `MAP covered=2 live-only=165 gap=31` |
| bramka | `DOTNET passed=6087`, `RUNNER selftest passed=4144`, `RUNNER check passed=1278 skipped=30`, `CHECKS runs=14` | te same liczby, `GATE PASS` |

## Verification

Verification stage: off (`verification stage off`). Live checks: off.

**Commands:** (każde z kodem wyjścia i commitem w planie; logi w `%TEMP%\mediastation-briefs\`; pełne wyjście każdego biegu testów do `3.16-dev-test-<k>.log`, każdy czerwony test w planie)
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1` i to samo w `pwsh`; to samo z `-BreakCase 'steps: a full run'` w `pwsh` -- expected: AC 1 (liczyć `CASE PASS`, `CASE FAIL`, powtórzone nazwy; czas).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1 -SelfTest` i to samo w `pwsh`, potem to samo dla `tools/check-osk-netflix.ps1 -SelfTest` -- expected: AC 2 i AC 3 (liczyć `CASE PASS`, `CASE FAIL`, `ok `, `FAIL `, `STEP `, powtórzone nazwy; czas). Wzór pomiaru: `%TEMP%\mediastation-briefs\3.16-plan-baseline.ps1`.
- Jednorazowy skrypt runnera (`%TEMP%\mediastation-briefs\3.16-runner.ps1`, log `3.16-dev-runner.log`): kopiuje `tools/run-check-selftests.ps1` i `tools/MediaStation.Checks.psm1` do folderu tymczasowego `tools`, pisze tam skrypty dzieci z macierzy runnera (`t1.ps1`–`t5.ps1`), uruchamia runner w `pwsh` i w `powershell` i porównuje linie i kod z macierzą, usuwa folder -- expected: AC 4 (zapis w planie, nie test w repo).
- `pwsh -NoProfile -File $env:TEMP\mediastation-briefs\3.11-ast-steps.ps1 -Files tools/check-netflix-dpad.ps1`, to samo w `powershell -NoProfile -ExecutionPolicy Bypass`, i przypadek ujemny `-Replace "Write-StepResult -Id 'end'" -With "Write-StepResult -Id 'x'"` -- expected: AC 5.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` (z powłoki, która nie przekazuje `PSModulePath` pwsh do 5.1; uwaga 3.14) -- expected: AC 6.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -InventoryDir $env:TEMP\mediastation-briefs\3.15-merge-gate\inventory`, to samo w `pwsh`, `tools/test-coverage-map.ps1 -SelfTest` w obu edycjach, i kopie mapy jak w 3.15 (w `pwsh`: kopia `a` bez `check-netflix-dpad#end`, kopia `b` z `[pscustomobject]@{ id = 'check-netflix-dpad#18'; status = 'live-only'; reason = 'x'; run = 'tools/check-netflix-dpad.ps1' }`, kopia `c` bez zmian; folder `3.16-map-<guid>` w `%TEMP%`, usunięty po biegu; log `3.16-dev-map-neg.log`) -- expected: AC 7.
- `git grep -n ExcludedSteps -- tools`; `git diff 574bd7360d2a042b50c066293a2ec5ab76f8ac5b --stat -- tools/check-netflix-dpad/` i `git diff ... -- tools/check-netflix-dpad/steps-14-watch-keys.ps1`; jednorazowy skrypt AST (`3.16-moved.ps1`, log `3.16-dev-moved.log`): tekst `Test-StepCovered`, `Find-StepExclusion`, `Get-DpadVerdict`, `Get-PassClaims` z `git show 574bd73:tools/check-netflix-dpad.ps1` i z `tools/check-netflix-dpad/verdict.ps1`, różnice linia po linii -- expected: AC 8.
- Bajty: pierwsze trzy bajty, bajty spoza ASCII, liczba `\n` = liczba `\r\n` i liczba linii dla `tools/check-netflix-dpad.ps1`, `tools/check-netflix-dpad/verdict.ps1`, `tools/check-netflix-dpad/steps-14-watch-keys.ps1`, `tools/check-dpad-verdict.ps1`, `tools/run-check-selftests.ps1`, `tools/coverage-map.json` -- expected: AC 9.
- Bramka raz, po ostatnim commicie kodu: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.16-dev-1 *> $env:TEMP\mediastation-briefs\3.16-dev-test-<k>.log` (folder `3.16-dev-1-gate` nie istnieje przed biegiem, DW-421; przy `FAIL gate-mutex` albo istniejącym folderze następny numer `-Ref`) -- expected: AC 10. Krok `dotnet-test` bramki to `dotnet test --filter "Category!=Desktop"` całego rozwiązania raz (reguła AGENTS.md); osobnego `dotnet test` dev nie uruchamia. Bramka jest potrzebna, bo zmiana runnera zmienia to, co krok `selftests` czyta do inwentarza.

**Live (not-applicable: live checks off):**
- Pełny żywy bieg `check-netflix-dpad` (20 linii `STEP` przed `Evidence:` i `VERDICT PASS`; `15 NOT-APPLICABLE` bez `-EpisodePrompts`): `not-applicable`, powód `live checks off`.
- Żywy bieg z `-EpisodePrompts` i z `-BreakStep 8` (`8 FAIL`, kod 1): `not-applicable`, powód `live checks off`.
- Żywy bieg przy zajętym `foreground.lock` (20 × `COULD-NOT-RUN lock`, kod 2) i przy limicie Netflixa (`NOT-APPLICABLE limit` od kroku stopu): `not-applicable`, powód `live checks off`.
- Żywy bieg z kopią mapy, w której krok ma `excluded` (kod 0, linia `excluded <krok> check-netflix-dpad#<krok> (DW-n)`, linia `STEP` dalej `PASS|FAIL`): `not-applicable`, powód `live checks off`.

**Record of the runs (plan stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, na `574bd7360d2a042b50c066293a2ec5ab76f8ac5b`):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor 574bd7360d2a042b50c066293a2ec5ab76f8ac5b HEAD` | 0 | worktree na bazie |
| `powershell -NoProfile -Command "$env:COMPUTERNAME; ..."` | 0 | `ALDER`, `B760 Pro RS/D4`, `B760 Pro RS/D4` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1` (`3.16-plan-test-1.log`) | 0 | 74 `CASE PASS`, 0 `CASE FAIL`, 0 `STEP`, `All verdict cases passed.`, 3,2 s; czerwonych brak |
| `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1` (`3.16-plan-test-2.log`) | 0 | jw., 3,2 s |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1 -SelfTest` (`3.16-plan-test-3.log`) | 0 | 444 linie `ok   ` (439 przypadków: verdict 74, watch-keys-prompt 72, title-steps 45, login-step 13, run-entries 235; 5 `exit 0`), 0 `CASE`, 0 `STEP`, 0 powtórzeń, 0 `SKIP`, `SELFTEST PASS: check-netflix-dpad: 439 cases in 5 test scripts`, 146,4 s |
| `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1 -SelfTest` (`3.16-plan-test-4.log`) | 0 | jw., 144,7 s |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1 -SelfTest` (`3.16-plan-test-5.log`) | 0 | 282 linie `ok   ` (280 przypadków: run-entries 235, title-steps 45; 2 `exit 0`), 0 `CASE`, 0 powtórzeń, `SELFTEST PASS: check-osk-netflix: 280 cases in 2 test scripts`, 23,3 s |
| `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1 -SelfTest` (`3.16-plan-test-6.log`) | 0 | jw., 22,6 s |
| `pwsh -NoProfile -File tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.14-merge-gate\inventory` (`3.16-plan-test-7.log`) i to samo z `3.15-merge-gate\inventory` | 0, 0 | `MAP covered=2 live-only=150 gap=26`, `MAPTEST PASS`; mapa ma 178 pozycji |
| `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.11-ast-steps.ps1 -Files tools/check-netflix-dpad.ps1` | 1 | `declarations=0` (stan przed zmianą), `ASTSTEPS FAIL: 1 file(s)` |
| `git grep -n ExcludedSteps -- tools tests web` | 0 | 17 trafień: `check-dpad-verdict.ps1` 10, 23, 175, 176, 177, 469, 551; `check-netflix-dpad.ps1` 64, 86, 104, 241, 315, 403, 557, 569, 591; `steps-14-watch-keys.ps1` 87 (komentarz 214 nie nazywa listy); `tests/` i `web/` 0 |

**Record of the runs (dev stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, na `a80d251dc8e2fd985e9d2c860ce27366acbcb8f8`; kod: `749d687` i `a80d251`; logi w `%TEMP%\mediastation-briefs\`; czasy z `Stopwatch`, baza z biegów planu):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor 574bd7360d2a042b50c066293a2ec5ab76f8ac5b HEAD` | 0 | worktree na bazie |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1` (`3.16-dev-test-1.log`) | 0 | 107 `CASE PASS`, 0 `CASE FAIL`, 0 powtórzeń, `All verdict cases passed.`, 6,20 s (baza 3,2 s); czerwonych brak |
| `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1` (`3.16-dev-test-2.log`) | 0 | jw., 5,77 s |
| `pwsh ... tools/check-dpad-verdict.ps1 -BreakCase 'steps: a full run'` (`3.16-dev-test-3.log`) | 1 | 106 `CASE PASS`, 1 `CASE FAIL` (`steps: a full run`), `FAILED: 1 case(s)` |
| `powershell ... tools/check-netflix-dpad.ps1 -SelfTest` (`3.16-dev-test-4.log`) | 0 | 477 `CASE PASS` (472 przypadki dzieci i 5 `<plik>: exit`), 0 `CASE FAIL`, 0 `SKIP`, 0 linii `ok   ` i `FAIL `, 0 powtórzeń, `SELFTEST PASS: check-netflix-dpad: 472 cases in 5 test scripts`, 151,38 s (baza 146,4 s; +5,0 s) |
| `pwsh ... tools/check-netflix-dpad.ps1 -SelfTest` (`3.16-dev-test-5.log`) | 0 | jw., 147,96 s (baza 144,7 s; +3,3 s) |
| `powershell ... tools/check-osk-netflix.ps1 -SelfTest` (`3.16-dev-test-6.log`) | 0 | 282 `CASE PASS` (280 i 2 `exit`), 0 `CASE FAIL`, `SELFTEST PASS: check-osk-netflix: 280 cases in 2 test scripts`, 22,55 s (baza 23,3 s) |
| `pwsh ... tools/check-osk-netflix.ps1 -SelfTest` (`3.16-dev-test-7.log`) | 0 | jw., 23,43 s (baza 22,6 s; +0,8 s) |
| `%TEMP%\mediastation-briefs\3.16-runner.ps1` w `pwsh` i w `powershell` (`3.16-dev-runner.log`) | 0, 0 | 6 wierszy macierzy runnera (dziecko zielone, z FAIL, exit 0 z FAIL, exit 0 bez PASS, SKIP, brak pliku): każdy daje oczekiwane linie i kod, 0 linii `ok   ` i `FAIL `, `RUNNER PASS` |
| `3.11-ast-steps.ps1 -Files tools/check-netflix-dpad.ps1` w `pwsh` i w `powershell`; z `-Replace "Write-StepResult -Id 'end'" -With "Write-StepResult -Id 'x'"` w `pwsh` (`3.16-dev-ast.log`) | 0, 0, 1 | `declarations=1`, 20 kroków, `missing=[]`, `ASTSTEPS PASS`; ujemny: `missing=[end]`, `ASTSTEPS FAIL: 1 file(s)` |
| `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` (`3.16-dev-test-8.log`) | 0 | 166 `CASE PASS`, `dpad-files-found (13 check-netflix-dpad/*.ps1)`, `stop-functions`, `lock-callers`, `lock-required`, `module-calls-exported` zielone, `All module cases passed.` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` (`3.16-dev-test-9.log`) | 0 | jw. |
| `tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.15-merge-gate\inventory` w 5.1 i w `pwsh`; `-SelfTest` w obu; kopie `a`, `b`, `c` (`3.16-map-neg.ps1`; `3.16-dev-map-neg.log`) | 0 (6 poleceń); kopie 1, 1, 0 | `MAP covered=2 live-only=165 gap=31`, `MAPTEST PASS`, `SELFTEST PASS: 86 cases`; kopia `a` (bez `check-netflix-dpad#end`): jedna linia `FAIL check-netflix-dpad#end: the step has no item in the map`; kopia `b` (`check-netflix-dpad#18`): jedna linia `FAIL check-netflix-dpad#18: ...`; kopia `c`: `MAPTEST PASS`; folder w `%TEMP%` usunięty |
| `git grep -n ExcludedSteps -- tools`; `git diff 574bd73 --stat -- tools/check-netflix-dpad/`; `3.16-moved.ps1` (AST: tekst czterech funkcji z `574bd73` i z `verdict.ps1`); `3.16-bytes.ps1` (`3.16-dev-moved.log`) | 0 | jedno trafienie (komentarz w `tools/check-dpad-verdict.ps1`); zmienione: nowy `verdict.ps1` i linia komentarza 87 `steps-14-watch-keys.ps1`; różni się tylko linia komentarza o liście w `Get-DpadVerdict` (`MOVED PASS`); bajty: brak BOM, 0 znaków spoza ASCII, CRLF (`\n` = `\r\n`) w 7 plikach, `check-netflix-dpad.ps1` 543 linie, `verdict.ps1` 190 (`BYTES PASS`) |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.16-dev-2` (`3.16-dev-test-10.log`; folder `3.16-dev-2-gate` nie istniał) | 0 | `GATE PASS`; `DOTNET passed=6087 failed=0 skipped=0 desktopExcluded=110`, `RUNNER selftest passed=4144 failed=0 skipped=0`, `RUNNER check passed=1278 failed=0 skipped=30`, `CHECKS runs=14 failed=0 desktopExcluded=30`, `MAP covered=2 live-only=165 gap=31`; `selftests` 455,7 s (baza 451,9 s), `dotnet-test` 270,3 s, `coverage-map` 4,3 s; czerwonych kroków brak. Bieg czekał na `Local\MediaStation.Gate` (bramka innej sesji) |
| `pwsh ... tools/run-gates.ps1 -Ref 3.16-dev-1` (commit `749d687`; `3.16-dev-test-gate-interrupted.log`) | przerwany | zatrzymany przeze mnie po przeglądzie (poprawki zmieniły kod); do tej chwili wszystkie kroki `PASS` |

AC 11 (czas): `check-dpad-verdict` +3,0 s (6,2 s), `-SelfTest` dpad +5,0 s i +3,3 s, osk -0,8 s i +0,8 s: każdy najwyżej o ok. 5 s. Osobnego `dotnet test` dev nie uruchamiał: krok `dotnet-test` bramki to `dotnet test --filter "Category!=Desktop"`, raz (`DOTNET passed=6087`).

**Live (not-applicable: live checks off), wynik dev:** wszystkie cztery pozycje powyżej: `not-applicable`, powód `live checks off`. Żaden żywy check, aplikacja ani Edge z oknem nie biegły; użyto tylko `-SelfTest` i czystych checków.

Etap planu nie uruchomił `dotnet test`, bramki ani żadnego checku poza `-SelfTest` i czystymi checkami. Liczby bazowe bramki pochodzą z `3.15-merge-gate.log` (`RUNNER selftest passed=2626`, `RUNNER check passed=1212 skipped=30`, `DOTNET passed=6087`, `MAP covered=2 live-only=150 gap=26`, `selftests` 451,9 s, `GATE PASS`). Czasy zmierzył `Stopwatch` w tym samym biegu.

## Auto Run Result

Status: ready-for-dev. Etap planu (bmad-build-auto, `3.16 full. Halt after planning.`), 2026-12-05, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `574bd7360d2a042b50c066293a2ec5ab76f8ac5b`. Plan przeszedł bramkę READY FOR DEVELOPMENT; workflow zatrzymał się po planowaniu, jak każe wywołanie.

Decyzje (auto), szczegóły w Design Notes: mapa bez `excluded` (DW-96 i DW-94 są zamknięte, lista jest pusta; Ticket Lead może to odwrócić); check buduje listę wykluczeń z pola `excluded` mapy (`Get-MapExclusions`), a linia `STEP` jej nie zna; 20 kroków (`setup`, `1`–`17`, `cleanup`, `end`); cztery funkcje werdyktu przechodzą do nowego `tools/check-netflix-dpad/verdict.ps1` (limit 600 linii); wspólny runner `run-check-selftests.ps1` przechodzi na `Write-CaseResult` także dla `check-osk-netflix` (3.18); 15 pozycji `live-only` i 5 `gap`; linia `Update` w DW-127 i wpis `DW-NEW-3.16-1`; dev uruchamia bramkę raz ze świeżym `-Ref`, bo zmiana runnera zmienia inwentarz kroku `selftests`.

Biegi planu: `%TEMP%\mediastation-briefs\3.16-plan-test-1..7.log` (wszystkie exit 0, czerwonych testów brak; tabela w `## Verification`). Etap planu nie zmienił kodu, nie uruchomił `dotnet test`, bramki ani żywego checku.

### Dev (bmad-build-auto, `3.16 full`), 2026-12-05, ran on ALDER (B760 Pro RS/D4, Windows 11 Home)

Status: built. Baza `574bd7360d2a042b50c066293a2ec5ab76f8ac5b`; commity kodu `749d687` i `a80d251`.

- Zmiana: `check-netflix-dpad` ma `$Steps` (20 kroków) i drukuje linie `STEP` przez `Write-DpadSteps` (reguły w `Get-DpadStepResults`); `$ExcludedSteps` zniknął, wykluczenie czyta `Get-MapExclusions` z pola `excluded` mapy (dziś 0 wpisów); cztery funkcje werdyktu są w nowym `tools/check-netflix-dpad/verdict.ps1` słowo w słowo; `check-dpad-verdict` ma 107 przypadków (33 nowe); wspólny runner `-SelfTest` drukuje linie `CASE` (477 w dpad, 282 w osk); mapa ma 20 nowych pozycji (15 `live-only`, 5 `gap`).
- Pliki: patrz `## Implementation Notes`. Odstępstwa: `tools/check-dpad-login-step.ps1` dostał nową ścieżkę trzech funkcji (luka planu); `$Steps` w self-teście przez `Set-Variable`; instrukcja odczytu mapy w `try`.
- Przegląd (`thorough`, 4 lensy): 27 uwag — patch 7 uwag w 6 wpisach (wszystkie `low`), defer 1 (`low`), reject 19 (13 `false`, 6 `low` z powodem w logu); nic nie wróciło do planu (`review_loop_iteration` 0). Szczegóły w `## Review Triage Log`.
- `followup_review_recommended`: `false`. Zapatchowane wpisy: 6, wszystkie `low`; 0 `high`, 0 `medium`.
- Weryfikacja: biegi z `## Verification` (rekord w tabeli „dev stage”): wszystkie zielone; bramka `GATE PASS` ze świeżym `-Ref 3.16-dev-2` na `a80d251` i oczekiwanymi liczbami. Pozycje `Live`: `not-applicable`, powód `live checks off`.
- Ryzyka szczątkowe: (1) żywy bieg `check-netflix-dpad` nie biegł (live checks off): linie `STEP`, odczyt mapy i `Stop-CouldNotRun` sprawdzają przypadki `record-*` i `map-exclusions:` na AST skryptu, nie prawdziwy bieg; (2) kształty bez linii `STEP` (DW-431): wyjątek przed `try`, brak pliku folderu, zła mapa, wyjątek w `end`; (3) `tools/run-check-selftests.ps1` nie ma testu w repo (`deferred`); (4) znak pola `excluded`: mapa wyklucza cały numerowany krok (DW-NEW-3.16-1).
- Do Ticket Leada (decyzje w ramach (auto), możliwe do odwrócenia): mapa bez `excluded` dla DW-96 (zgodnie z planem); `check-dpad-login-step.ps1` zmieniony (nie był w planie).
