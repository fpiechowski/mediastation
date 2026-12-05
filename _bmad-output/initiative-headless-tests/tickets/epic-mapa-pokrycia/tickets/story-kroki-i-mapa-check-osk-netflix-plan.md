---
title: 'Kroki i mapa: check-osk-netflix'
type: feature
ticket: 18
created: '2026-12-05'
status: built
baseline_revision: '44c93814a514e2117e3cace3293da9abf379d2ec'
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
deferred: []
---

<intent-contract>

## Intent

**Problem:** `tools/check-osk-netflix.ps1` i jego dwa scenariusze w `tools/check-osk-netflix/` (`foreground.ps1`: Notepad, `moonlight-ui.ps1`: klient Moonlight) nie deklarują `$Steps` i nie drukują linii `STEP`, więc mapa nie ma pozycji ich kroków (AD-22, R1). `-SelfTest` drukuje już linie `CASE` (runner `tools/run-check-selftests.ps1`, 3.16), ale żaden przypadek nie sprawdza linii `STEP`. Check nie ma `$ExcludedSteps`.

**Approach:** Jeden literał `$Steps` z 38 krokami trzech scenariuszy (wzór dwóch trybów `check-audio-tiles`: kroki scenariusza, który nie biegnie, to `NOT-APPLICABLE`). Wynik liczy czysta `Get-OskStepResults` z faktów, które check już zbiera (`[krok]` w tekście problemu, `$stepStarts` z `Enter-Step`, powód stopu), a drukuje `Write-OskSteps` z 38 jawnymi wywołaniami `Write-StepResult` (wzór `Write-DpadSteps`, 3.16). Przypadki `osk-steps/` w `tools/check-run-entries.ps1` (już dziś test kroków tego checku) i nowe oczekiwania przypadków `entry/` (prawdziwy bieg checku bez `MediaStation.exe`) sprawdzają linie `STEP`. Mapa dostaje 38 pozycji `live-only`.

## Boundaries & Constraints

**Always:**
- Kod, komentarze i wyjście po angielsku, ASD-STE100. Nowy tekst tylko ASCII. Pliki `.ps1` i mapa zostają bez BOM, CRLF; w `check-osk-netflix.ps1` 8 dzisiejszych bajtów spoza ASCII (linia 1504, komentarz „Przestrzeń”) zostaje bez zmiany. Skrypty działają w Windows PowerShell 5.1 i w pwsh 7.
- **Kroki** (kolejność literału): web `setup`, `1`, `1b`, `2`, `3`, `4`, `4b`, `4c`, `5`, `5b`, `6`, `6b`, `6c`, `6d`, `7`, `cleanup`, `end` (17); foreground `F-setup`, `F1`, `F2`, `F3`, `F3v`, `F3p`, `F4`, `F5`, `F6`, `F-end` (10); moonlight `M-setup`, `M1`, `M2a`, `M2`, `M3`, `M4`, `M5`, `M6`, `M7`, `M-cleanup`, `M-end` (11).
- **`tools/check-osk-netflix.ps1`:**
  - Zaraz po `Import-Module` (linia 241): komentarz AD-22, potem `$Steps = @('setup', ..., 'M-end')` (38 kroków jak wyżej) w jednej linii; `$OskScenario = if ($Target -eq 'foreground') { if ($ForegroundApp -eq 'moonlight') { 'moonlight' } else { 'foreground' } } else { 'web' }`; `$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)`. Żadna inna zmienna (w checku, w obu plikach scenariuszy i w dot-source `check-netflix-dpad/helpers.ps1`, `page-expressions.ps1`) nie ma nazwy `$steps` (bez względu na wielkość liter; parametr `-Steps` funkcji w `helpers.ps1` 376 to nie zmienna skryptu i zostaje).
  - Stan (po `$stepsNotApplicable`, linia 318): `$script:stoppedIn = ''` i `$stepsPartNotApplicable = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)`, z komentarzem: krok, w którym bieg stanął, i kroki, które dodały pozycję do `$stepsNotApplicable` (wewnętrzne id `Enter-Step`).
  - Przed `function Stop-CouldNotRun` (340) dwie nowe funkcje:
    - `Get-OskStepResults` (czysta, bez zmiennych z zewnątrz; reguła w I/O Matrix): zwraca `Dictionary[string,object]` (Ordinal) krok → `[pscustomobject]@{ result; reason }` dla każdego kroku `-Steps`.
    - `Write-OskSteps -Facts [hashtable] -Ledger`: `$r = Get-OskStepResults -Steps $Steps @Facts`, potem 38 wywołań `Write-StepResult -Id '<krok>' -Result $r['<krok>'].result -Reason $r['<krok>'].reason -Ledger $Ledger`, każde ze stałym id, w kolejności `$Steps`. Innego wyjścia nie ma.
  - `Stop-CouldNotRun` dostaje `[string]$StepReason = ''`; ciało: `Write-OskSteps -Facts @{ Scenario = $OskScenario; CouldNotRun = $true; Reason = $StepReason } -Ledger $stepLedger`, potem dzisiejsze `Write-Host "VERDICT not applicable: $Reason"` i `exit 2` jako ostatnia instrukcja.
  - Wywołania `Stop-CouldNotRun` (28 w trzech plikach): `if ($lockReason)` → `-StepReason 'lock'` (check 454, `foreground.ps1` 349, `moonlight-ui.ps1` 184); „no profile to copy” (455) → `'no-profile'`; „is in use” (456), „MediaStation is already running” (458, fg 351, ml 186), „port $CdpPort is already listening” (459), „Notepad is already running” (fg 353), „Moonlight is already running” (ml 188) → `'busy'`; pozostałe 17 bez `-StepReason`.
  - `catch` biegu web (2710): nowa pierwsza instrukcja `$script:stoppedIn = $script:currentStep`; reszta bez zmian.
  - Każde `$stepsNotApplicable.Add(...)` (web 2007, 2134, 2205, 2328, 2416, 2649) ma zaraz po sobie, w tym samym bloku, instrukcję `[void]$stepsPartNotApplicable.Add($script:currentStep)` (w bloku jednoliniowym przez `; `).
  - Po `Assert-NoProfileId ...` (2780), przed `Write-Host ''` (2782), jedno wywołanie: `Write-OskSteps -Facts @{ Scenario = $OskScenario; Problems = $problems.ToArray(); Entered = @($stepStarts | ForEach-Object { [string]$_.id }); StoppedIn = $script:stoppedIn; NotApplicable = $script:notApplicable; PartNotApplicable = @($stepsPartNotApplicable) } -Ledger $stepLedger`.
  - Nagłówek: `.DESCRIPTION` dostaje akapit „Steps (AD-22)” przed `Exit code:` (180): 38 kroków trzech scenariuszy (`setup` to kopia instalacji i profilu przed krokiem 1; `end` web to krok 8 listy; `cleanup` to `finally`; `F-setup`, `M-setup` to preflight i przygotowanie scenariusza, `F-end`, `M-end` to krok `end` scenariusza, `M-cleanup` to `finally` Moonlighta), kroki innego scenariusza to `NOT-APPLICABLE`, reguła wyniku, powody (`limit`, `no-session`, `lock`, `no-profile`, `busy`), linie `STEP` przed `Evidence:` i przed `VERDICT not applicable`; zdanie: bramka `-ForegroundApp` i brak pliku `check-netflix-dpad` (388) kończą bieg bez linii `STEP` (`DW-NEW-3.18-1`); „tools/coverage-map.json has an item for each step”. `.PARAMETER SelfTest` dostaje zdanie: the `osk-steps/` cases of check-run-entries.ps1 check the STEP lines (one per declared step) on fake facts and the wiring in the AST, and its `entry/` cases check the STEP lines of a real run that stops at its first preflight check.
- **`tools/check-osk-netflix/foreground.ps1` i `moonlight-ui.ps1`:** w każdym `catch` funkcji scenariusza (fg 766, ml 417) nowa pierwsza instrukcja `$script:stoppedIn = $script:currentStep`; po każdym `$stepsNotApplicable.Add($reason)` (fg 559, 627, 640, 654; ml 295) linia `[void]$stepsPartNotApplicable.Add($script:currentStep)`; po bloku `finally`, przed `Write-Host ''` (fg 787, ml 449), jedno wywołanie `Write-OskSteps` z tymi samymi faktami co w web; `-StepReason` jak wyżej. Komentarz na górze (linie 3–5) wymienia też `Write-OskSteps`, `$OskScenario`, `$stepLedger`, `$stepsPartNotApplicable`.
- **`tools/check-run-entries.ps1`:**
  - Po bloku `steps` (po linii 671 albo na końcu przypadków osk, przed przypadkami `entry/`) nowa sekcja `osk-steps`: z `$oskAst` wyciąga `Get-OskStepResults` i `Write-OskSteps` (każda dokładnie jedna definicja, inaczej przypadek `osk-steps/step-function <nazwa>` FAIL) i przypisanie `$Steps` najwyższego poziomu (dot-source jego tekstu). Pomocnik łapie linie przez `& { Write-OskSteps -Facts $f -Ledger $ledger } 6>&1` ze świeżym ledgerem. Lista oczekiwana powstaje z jawnych tablic `$webSteps`, `$fgSteps`, `$mlSteps` w teście (nie z literału checku): kroki scenariusza z wynikiem przypadku, kroki innych scenariuszy `NOT-APPLICABLE`. Przypadek: lista linii równa oczekiwanej i `Get-StepLineProblems -Steps $Steps` pusta, inaczej `CASE FAIL` z listą i oczekiwaną.
  - Przypadki `entry/` (741–789): `Invoke-EntryWithMissingExe` zwraca `exit=<kod> first-line=[<pierwsza niepusta linia, która nie zaczyna się od 'STEP '>] steps=[<id>:<wynik>[:<powód>] każdej linii STEP, spacjami>] order=<True, gdy każda linia STEP stoi przed tą pierwszą linią>`; linia zaczynająca się od `VERDICT not applicable: MediaStation.exe not found: ` jest ucięta po tym tekście (ścieżka tymczasowa). Oczekiwania w I/O Matrix. Nazwy 8 przypadków (`entry/osk-entry-<powłoka>-<n>`) bez zmian.
  - Nagłówek `.DESCRIPTION` mówi o przypadkach `osk-steps/` i o liniach `STEP` przypadków `entry/`. Pozostałe przypadki, ich nazwy i kod wyjścia bez zmian.
- **`tools/coverage-map.json`:** 38 pozycji z tabeli Design Notes na końcu `items`, `status` `live-only`, `run` = `tools/check-osk-netflix.ps1`, bez `owner`, `excluded`, `needsPerson`, `tests`.
- **`_bmad-output/initiative-mediastation-mvp/deferred-work.md`** (UTF-8, LF): wpis `### DW-NEW-3.18-1` na końcu (tekst w Design Notes), w formacie wpisów DW-435 i DW-439.

**Never:**
- Bez zmiany tego, co kroki robią i sprawdzają: te same działania, problemy i ich teksty, notatki, rekordy `measurements.jsonl` (także `summary`), linie `KNOWN RED` i `VERDICT`, słowa PASS, kody wyjścia 0, 1, 2 i reguła „1 wygrywa z 2”. Bez zmiany ciał funkcji poza `Stop-CouldNotRun`, `Invoke-ForegroundScenario` i `Invoke-MoonlightUiScenario` (w tych dwóch tylko linie z Boundaries); bez zmiany `Enter-Step`, `Problem`, `Add-KnownRed`, `Stop-NotApplicable` i id `Enter-Step`.
- Bez przenoszenia instrukcji między `try`, `catch` i `finally`, bez nowych `try` i bez zmiany kolejności kroków ani bramki `-ForegroundApp` (234).
- Bez zmiany `tools/run-check-selftests.ps1`, `tools/run-gates.ps1`, `tools/run-all-check-selftests.ps1`, `tools/MediaStation.Checks.psm1`, `tools/coverage-map.schema.md`, `tools/test-coverage-map.ps1`, `tools/check-checks-module.ps1`, `tools/check-dpad-title-steps.ps1`, plików `tools/check-netflix-dpad/`, innych checków, `tests/`, `src/`, `web/`, `AGENTS.md` i architektury. Bez nowego pliku `tools/check-*.ps1`, bez nowego kroku bramki i bez nowego testu xUnit.
- Bez `covered`, `gap`, `excluded`, `needsPerson` w nowych pozycjach. Bez `$ExcludedSteps` (check go nie ma).
- Bez szwu `-Io` (DW-431), bez zamykania DW-429, DW-430, DW-431, DW-432, DW-433, bez lintu zagnieżdżonych `$steps` (3.22).
- Bez pól `tracker_id`/`remote` i narzędzi trackera.
- Bez żywego checku (bieg bez `-SelfTest` poza przypadkami `entry/`, które stają na braku `MediaStation.exe` przed czymkolwiek innym), aplikacji, Edge z oknem, Notepada, Moonlighta i niczego na Netflix: live checks off.

## I/O & Edge-Case Matrix

**Reguła `Get-OskStepResults`** (parametry: `-Steps`, `-Scenario` `web|foreground|moonlight`, `-Problems` teksty `[<id>] <tekst>`, `-Entered` id `Enter-Step`, `-StoppedIn`, `-NotApplicable` tekst stopu, `-PartNotApplicable` id, `[switch]-CouldNotRun`, `-Reason`):
- Kroki scenariusza: web = kroki bez prefiksu `F`/`M`; foreground = od `F`; moonlight = od `M`. Krok innego scenariusza → `NOT-APPLICABLE` bez powodu, zawsze (także przy `-CouldNotRun`).
- Wewnętrzne id na krok (problemy, `-Entered`, `-StoppedIn`, `-PartNotApplicable`): web bez zmiany; foreground `setup` → `F-setup`, `end` → `F-end`; moonlight `setup` → `M-setup`, `cleanup` → `M-cleanup`, `end` → `M-end`; reszta bez zmiany. Krok problemu to tekst w `[...]` na początku (`^\[([^\]]*)\] `).
- Kroki ramy (biegną zawsze, gdy bieg ruszył): `setup`, `cleanup`, `end`, `F-setup`, `M-setup`, `M-cleanup`. Pozostałe kroki biegną tylko przez `Enter-Step`.
- Dla kroku `s` scenariusza, pierwsza pasująca: (1) `-CouldNotRun` → `COULD-NOT-RUN` z `-Reason` (pusty: bez powodu); (2) problem kroku `s` albo problem, którego krok nie należy do kroków scenariusza (także bez `[...]`) → `FAIL`; (3) `s` = krok `-StoppedIn` i niepusty `-NotApplicable` → `NOT-APPLICABLE` z kodem; (4) krok `Enter-Step` spoza `-Entered` → `NOT-APPLICABLE` z kodem przy niepustym `-NotApplicable`, inaczej `COULD-NOT-RUN` bez powodu; (5) `s` w `-PartNotApplicable` → `NOT-APPLICABLE` bez powodu; (6) → `PASS`.
- Kod tekstu stopu (`StartsWith` Ordinal): `the Netflix limit screen is showing` → `limit`; `no Netflix session` → `no-session`; inny → bez powodu.

**Przypadki `osk-steps/` w `check-run-entries.ps1`** (5.1 i pwsh; „web pełny” = `-Scenario web`, `-Entered` 14 kroków `1`–`7`; „fg pełny” = `-Scenario foreground`, `-Entered` `F1`–`F6`, `end`; „ml pełny” = `-Scenario moonlight`, `-Entered` `M1`–`M7`, `end`; wynik niewymieniony kroku scenariusza = `PASS`; kroki innych scenariuszy zawsze `NOT-APPLICABLE`; inna lista albo problem z `Get-StepLineProblems` = `CASE FAIL`):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `the scenarios split $Steps` | `$webSteps + $fgSteps + $mlSteps` testu wobec `$Steps` z AST | ta sama lista, ta sama kolejność (38) | `CASE FAIL` z obiema listami |
| `web: a full run` | web pełny | 17 × `PASS`, 21 × `NOT-APPLICABLE` | `CASE FAIL` |
| `web: the parts that did not run` | web pełny, `-PartNotApplicable` `5b`, `6b`, `6c`, `6d`, `7` | te 5 `NOT-APPLICABLE` bez powodu | jw. |
| `web: a problem in step 4` | web pełny, `[4] cursor: x` | `4 FAIL` | jw. |
| `web: a problem wins over a part that did not run` | web pełny, part `6c`, `[6c] x` | `6c FAIL` | jw. |
| `web: run aborted in step 3` | `-Entered` `1`–`3`, `[3] run aborted: x`, `-StoppedIn 3` | `3 FAIL`, `4`–`7 COULD-NOT-RUN` | jw. |
| `web: run aborted in setup` | `-Entered` puste, `[setup] run aborted: x`, `-StoppedIn setup` | `setup FAIL`, `1`–`7 COULD-NOT-RUN` | jw. |
| `web: the limit screen in step 1` | `-Entered 1`, `-StoppedIn 1`, `the Netflix limit screen is showing: too many screens in use` | `1`–`7 NOT-APPLICABLE limit` | jw. |
| `web: no session in step 1` | jak wyżej, `no Netflix session in profiles\netflix: the copy shows the login page` | `1`–`7 NOT-APPLICABLE no-session` | jw. |
| `web: another not applicable stop` | `-Entered` `1`–`6b`, `-StoppedIn 6b`, `no results of /search within 20 s on x` | `6b`–`7 NOT-APPLICABLE` bez powodu | jw. |
| `web: a cleanup problem` | web pełny, `[cleanup] x` | `cleanup FAIL` | jw. |
| `web: an end problem` | web pełny, `[end] the typed marker is in the app log` | `end FAIL` | jw. |
| `web: a problem outside every step` | web pełny, `x` | 17 × `FAIL` | jw. |
| `web: a problem of a foreground step` | web pełny, `[F3] x` | 17 × `FAIL` | jw. |
| `web: lock` / `busy` / `no profile` / `no reason` | `-CouldNotRun`, `-Reason` `lock` / `busy` / `no-profile` / `''` | 17 × `COULD-NOT-RUN lock` / `busy` / `no-profile` / bez powodu | jw. |
| `foreground: a full run` | fg pełny | 10 × `PASS`, 28 × `NOT-APPLICABLE` | jw. |
| `foreground: the parts that did not run` | fg pełny, part `F4`, `F5` | `F4`, `F5 NOT-APPLICABLE` | jw. |
| `foreground: run aborted in F3` | `-Entered` `F1`–`F3`, `[F3] run aborted: x`, `-StoppedIn F3` | `F3 FAIL`, `F3v`–`F6`, `F-end COULD-NOT-RUN` | jw. |
| `foreground: no foreground in F1` | `-Entered F1`, `-StoppedIn F1`, `F1: the system did not put the Notepad window in the foreground (foreground lock)` | `F1`–`F-end NOT-APPLICABLE` bez powodu | jw. |
| `foreground: an end problem` | fg pełny, `[end] x` | `F-end FAIL` | jw. |
| `foreground: run aborted in setup` | `-Entered` puste, `[setup] run aborted: x`, `-StoppedIn setup` | `F-setup FAIL`, `F1`–`F-end COULD-NOT-RUN` | jw. |
| `foreground: lock` | `-CouldNotRun`, `lock` | 10 × `COULD-NOT-RUN lock` | jw. |
| `moonlight: a full run` | ml pełny | 11 × `PASS`, 27 × `NOT-APPLICABLE` | jw. |
| `moonlight: a part that did not run` | ml pełny, part `M3` | `M3 NOT-APPLICABLE` | jw. |
| `moonlight: no field in M2` | `-Entered` `M1`, `M2a`, `M2`, `-StoppedIn M2`, `M2: Ctrl+N opened no empty field ...` | `M2`–`M7`, `M-end NOT-APPLICABLE`; `M-cleanup PASS` | jw. |
| `moonlight: a cleanup problem` | ml pełny, `[cleanup] the host list of the client changed ...` | `M-cleanup FAIL` | jw. |
| `moonlight: an end problem` | ml pełny, `[end] x` | `M-end FAIL` | jw. |
| `moonlight: busy` | `-CouldNotRun`, `busy` | 11 × `COULD-NOT-RUN busy` | jw. |

**Przypadki `osk-steps/wiring:`** (AST trzech plików; inny wynik: `CASE FAIL` z tym, co znalazł):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `wiring: every part not applicable is recorded` | każde wywołanie `$stepsNotApplicable.Add(...)` | 11 miejsc (6 web, 4 fg, 1 ml); następna instrukcja tego samego bloku to dokładnie `[void]$stepsPartNotApplicable.Add($script:currentStep)` | `CASE FAIL` z liczbami |
| `wiring: each scenario writes its steps once` | wywołania `Write-OskSteps` i bloki `catch` głównych `try` | 4 wywołania: w ciele `Stop-CouldNotRun`, na najwyższym poziomie checku oraz w ciele `Invoke-ForegroundScenario` i `Invoke-MoonlightUiScenario`, każde z tych trzech po swoim `try` i przed swoim `Write-Host ''`; pierwsza instrukcja każdego z 3 `catch` to `$script:stoppedIn = $script:currentStep` | jw. |
| `wiring: the step reasons of Stop-CouldNotRun` | wywołania `Stop-CouldNotRun` w trzech plikach | 28: 3 `lock` (każde w `if ($lockReason)`), 1 `no-profile`, 7 `busy`, 17 bez `-StepReason`; pierwsza instrukcja ciała funkcji to wywołanie `Write-OskSteps`, ostatnia `exit 2` | jw. |

**Przypadki `entry/` po zmianie** (prawdziwy bieg checku z nieistniejącym `-MediaStation`, 5.1 i pwsh; `C(x)` = kroki scenariusza `x` z `COULD-NOT-RUN` bez powodu, reszta `NOT-APPLICABLE`, w kolejności `$Steps`):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `osk-entry-<powłoka>-web` | `-Target web` | `exit=2 first-line=[VERDICT not applicable: MediaStation.exe not found: ] steps=[C(web)] order=True` | `CASE FAIL` z wyjściem |
| `osk-entry-<powłoka>-foreground` | `-Target foreground` | jw. z `C(foreground)` | jw. |
| `osk-entry-<powłoka>-foreground-moonlight` | `-Target foreground -ForegroundApp moonlight` | jw. z `C(moonlight)` | jw. |
| `osk-entry-<powłoka>-web-foregroundapp-gate` | `-Target web -ForegroundApp moonlight` | `exit=2 first-line=[VERDICT not applicable: -ForegroundApp applies to -Target foreground only] steps=[] order=True` (bramka przed importem modułu, `DW-NEW-3.18-1`) | jw. |

Razem 34 nowe przypadki `check-run-entries.ps1` (1 podział, 30 `steps`, 3 `wiring:`): 269 przypadków na bieg (dziś 235). `-SelfTest` checku: `SELFTEST PASS: check-osk-netflix: 314 cases in 2 test scripts` (dziś 280). Żywy bieg (tylko kontrakt, `not-applicable`: live checks off): 38 linii `STEP` przed `Evidence:` w każdym scenariuszu i 38 linii przed każdym `VERDICT not applicable` z `Stop-CouldNotRun`.

</intent-contract>

## Code Map

Numery linii na `44c9381`. Maszyna planu: ALDER (B760 Pro RS/D4, Windows 11 Home).

- `tools/check-osk-netflix.ps1` (2808 linii, bez BOM, CRLF, 8 bajtów spoza ASCII w linii 1504):
  - nagłówek 1–206: kroki web 24–148 (krok `8. end` 142), scenariusz Moonlight 152–156, foreground 158–178, `Exit code:` 180, `.PARAMETER SelfTest` 184–190, `.PARAMETER StrictKnownRed` 192–196.
  - `if ($SelfTest)` 223–229: `run-check-selftests.ps1 -Scripts check-run-entries.ps1, check-dpad-title-steps.ps1` (bez zmian); bramka `-ForegroundApp` 234–237 (przed importem); `Import-Module` 241.
  - stan 312–338: `$problems` 312, `$stepStarts` 314 (`{ id, at }` z `Enter-Step`, czyta go `Get-PageKeysProblem`), `$script:currentStep = 'setup'` 315, `$script:notApplicable` 316, `$stepsNotApplicable` 318, `$knownRed` 320.
  - `Stop-CouldNotRun` 340 (jedna linia), `Stop-NotApplicable` 342–347, `Problem` 349–353 (prefiks `[<currentStep>]`), `Add-KnownRed` 355–363 (dziś bez wywołań), `Enter-Step` 365–370; `Set-CheckContext -OnProblem { Problem }` 372.
  - dot-source scenariuszy 376–383 (`exit (Invoke-ForegroundScenario)`, `exit (Invoke-MoonlightUiScenario)`); dot-source `check-netflix-dpad/helpers.ps1`, `page-expressions.ps1` 386–390 (`exit 1` przy braku pliku, 388); preflight 393–471 (`Stop-CouldNotRun` 13 razy; `throw "Refusing to use profile"` 460).
  - bieg web: `try` 1325–2709 (`Enter-Step` 1338 `1`, 1383 `1b`, 1439 `2`, 1474 `3`, 1499 `4`, 1894 `4b`, 1949 `4c`, 1988 `5`, 2005 `5b`, 2071 `6`, 2108 `6b`, 2170 `6c`, 2261 `6d`, 2422 `7`); `catch` 2710–2712; `finally` 2713–2739 (`currentStep = 'cleanup'`, `[cleanup]` 2722, 2731); `currentStep = 'end'` 2742, skan 2743–2779, `Assert-NoProfileId` 2780, `Write-Host ''` 2782, werdykty 2783–2808.
  - pozycje `Stop-NotApplicable` z kodem: `helpers.ps1` 205, 206, 229, 230, 242, 243, 508 (teksty limitu i sesji; inne stopy bez kodu).
- `tools/check-osk-netflix/foreground.ps1` (814 linii): komentarz 1–5; `Invoke-ForegroundScenario` 323: lokalne `$stepsNotApplicable` 329, `Stop-CouldNotRun` 346–364 (7), `try` 375, `Enter-Step` `F1` 383 … `F6` 705, `end` 734, `Add` 559, 627, 640, 654, `catch` 766, `finally` 771, `Write-Host ''` 787, `return 1|2|0`.
- `tools/check-osk-netflix/moonlight-ui.ps1` (476 linii): `Invoke-MoonlightUiScenario` 160: lokalne `$stepsNotApplicable` 165, `Stop-CouldNotRun` 181–218 (8), `try` 224, `Enter-Step` `M1` 231, `M2a` 258, `M2` 273 … `M7` 347, `end` 395, `Add` 295, `catch` 417, `finally` 422 (`[cleanup]` problem listy hostów), `Write-Host ''` 449.
- `tools/check-run-entries.ps1` (805 linii) -- test kroków tego checku: `Report` 103 (porównanie `-eq`), `$oskAst` 422, wyciąganie funkcji z AST 508–512 (wzór), przypadki `steps/` 506–688, `entry/` 741–789 (`Invoke-EntryWithMissingExe` 748, `$exeGate` 771, `$entryCases` 772). Biegnie w bramce trzy razy: wiersz czystego checku (`RUNNER check`), `-SelfTest` `check-osk-netflix` i `-SelfTest` `check-netflix-dpad` (`RUNNER selftest`). Brak zmiennej `$steps`.
- `tools/check-netflix-dpad.ps1` -- tylko odczyt, wzór: `Write-DpadSteps`, `Stop-CouldNotRun -StepReason`; `tools/check-netflix-dpad/verdict.ps1` `Get-DpadStepResults`. `tools/check-audio-tiles.ps1` 126, 474–508 -- wzór dwóch trybów (`NOT-APPLICABLE` kroków trybu, który nie biegnie).
- `tools/MediaStation.Checks.psm1` -- tylko użycie: `Write-StepResult` 1599 (id `^[0-9A-Za-z][0-9A-Za-z-]*$`: `F-setup`, `M2a` są dobre; powody 1581), `Get-StepLineProblems` 1614, `Write-CaseResult`.
- `tools/check-checks-module.ps1` -- tylko odczyt: `stop-functions`, `lock-required` (`Test-StopsWithTwo`: `exit 2` wśród instrukcji ciała) przechodzą z nowym ciałem `Stop-CouldNotRun`.
- `tools/coverage-map.json` -- 220 pozycji (ostatnia `check-netflix-pause#end`), `MAP covered=2 live-only=187 gap=31`; 38 nowych na końcu `items`.
- `tools/test-coverage-map.ps1`, `tools/coverage-map.schema.md` -- tylko odczyt: test mapy czyta `$Steps` najwyższego poziomu każdego `tools/check-*.ps1` (AST) i wymaga pozycji na krok.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (4752 linie, UTF-8, LF) -- wpis na końcu, po DW-438.

## Tasks & Acceptance

**Execution:**
- [ ] `tools/check-osk-netflix.ps1` -- `$Steps`, `$OskScenario`, `$stepLedger`, stan, `Get-OskStepResults`, `Write-OskSteps`, `Stop-CouldNotRun -StepReason` i 5 wywołań z powodem, `catch`, 6 linii `$stepsPartNotApplicable`, wywołanie `Write-OskSteps`, nagłówek -- protokół kroków (AD-22).
- [ ] `tools/check-osk-netflix/foreground.ps1`, `tools/check-osk-netflix/moonlight-ui.ps1` -- `catch`, linie `$stepsPartNotApplicable`, wywołanie `Write-OskSteps`, 6 wywołań z powodem, komentarz -- te same kroki w scenariuszach.
- [ ] `tools/check-run-entries.ps1` -- 34 przypadki `osk-steps/` z I/O Matrix, nowe oczekiwania `entry/`, nagłówek -- jedna linia `STEP` na krok na fałszywych faktach i w prawdziwym biegu do pierwszego preflightu.
- [ ] `tools/coverage-map.json` -- 38 pozycji z Design Notes -- bijekcja kroków (R1).
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- `DW-NEW-3.18-1` -- dwa wczesne wyjścia bez linii `STEP`.
- [ ] Ten plan -- liczby „po”, zapis poleceń i bramki -- dowód.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when `tools/check-osk-netflix.ps1 -SelfTest` biegnie w 5.1 i w pwsh, then exit 0, 316 linii `CASE PASS` (314 przypadków i 2 `exit`), 0 `CASE FAIL`, 0 `CASE SKIP`, każda nazwa raz, 0 linii `STEP`, wśród nich 34 `CASE PASS check-run-entries.ps1: osk-steps/...` i 8 `CASE PASS check-run-entries.ps1: entry/osk-entry-...`, ostatnia linia `SELFTEST PASS: check-osk-netflix: 314 cases in 2 test scripts`.
- Given ta sama gałąź, when `tools/check-run-entries.ps1` biegnie sam w 5.1 i w pwsh, then exit 0, 269 linii `CASE PASS`, `All Get-RunEntries cases passed.`.
- Given kopia `tools/` i dwóch plików `src` z `check-run-entries.ps1` (`BackPolicy.cs`, `Win32WindowManagerPort.cs`) w folderze tymczasowym, when biegnie `check-run-entries.ps1` kopii w pwsh z jedną mutacją naraz, then: bez jednej linii `[void]$stepsPartNotApplicable.Add(...)` w `foreground.ps1` → `CASE FAIL osk-steps/wiring: every part not applicable is recorded`; bez `$script:stoppedIn = ...` w `catch` `moonlight-ui.ps1` → `CASE FAIL osk-steps/wiring: each scenario writes its steps once`; jedno `-StepReason 'busy'` zmienione na `'lock'` → `CASE FAIL osk-steps/wiring: the step reasons of Stop-CouldNotRun`; bez jednego wywołania `Write-StepResult` w `Write-OskSteps` → co najmniej jeden `CASE FAIL osk-steps/...` z problemem `Get-StepLineProblems` i `CASE FAIL` przypadków `entry/` trzech scenariuszy; każda mutacja exit 1, a przy trzech pierwszych żaden inny `CASE FAIL`; kopia bez mutacji exit 0; folder usunięty.
- Given ta sama gałąź, when biegnie `3.11-ast-steps.ps1` na `tools/check-osk-netflix.ps1` w pwsh i w 5.1, then `declarations=1`, 38 kroków jak w Boundaries, `missing=[]`, `ASTSTEPS PASS`; z `-Replace "Write-StepResult -Id 'F3v'" -With "Write-StepResult -Id 'x'"` `missing=[F3v]`, exit 1.
- Given ta sama gałąź, when `tools/check-checks-module.ps1 -NoDesktop` biegnie w pwsh i w 5.1, then exit 0, `All module cases passed.`, `stop-functions`, `lock-callers`, `lock-required`, `module-calls-exported` zielone.
- Given inwentarz `3.17-merge-gate\inventory`, when `tools/test-coverage-map.ps1` biegnie na mapie repo w 5.1 i w pwsh, then exit 0, `MAP covered=2 live-only=225 gap=31`, `MAPTEST PASS`; kopia bez `check-osk-netflix#F3v` i kopia z dodatkową pozycją `check-osk-netflix#9` dają exit 1 i jedną linię `FAIL` z tym id, kopia bez zmian exit 0.
- Given ta sama gałąź, when sprawdzić bajty zmienionych plików `.ps1` i mapy, then brak BOM, CRLF (`\n` = `\r\n`), mapa i nowe linie tylko ASCII, w checku bajty spoza ASCII tylko w linii komentarza „Przestrzeń” (8, jak dziś); `deferred-work.md` zostaje LF; when `git diff 44c9381 --stat`, then zmienione są tylko pliki z Tasks i ten plan.
- Given ta sama gałąź, when jednorazowy skrypt AST porównuje funkcje trzech plików checku z `44c9381` z gałęzią, then ciała wszystkich dzisiejszych funkcji poza `Stop-CouldNotRun`, `Invoke-ForegroundScenario` i `Invoke-MoonlightUiScenario` są te same; w tych dwóch `git diff -U0` usuwa tylko linie z `-StepReason`, a dodaje tylko linie z Boundaries; w głównym skrypcie usunięte linie diffu to tylko stary `Stop-CouldNotRun`, 5 wywołań z powodem i 4 linie jednoliniowych bloków `$stepsNotApplicable.Add` (2007, 2134, 2416, 2649) oraz zmienione linie nagłówka.
- Given ta sama gałąź po ostatnim commicie kodu, when bramka biegnie raz ze świeżym `-Ref`, then `GATE PASS`, kroki `selftests` i `coverage-map` `PASS`, `RUNNER selftest failed=0 skipped=0` i `passed` większe o 136 od `3.17-merge-gate.log` (4752; `check-run-entries` w `-SelfTest` dwóch checków, 34 × 2 edycje × 2), `RUNNER check passed` większe o 68 (1278; wiersz czystego checku), `cases.jsonl` inwentarza ma 68 wierszy `runner=selftest`, `check=check-osk-netflix` z nazwą `check-run-entries.ps1: osk-steps/...`, `MAP covered=2 live-only=225 gap=31`; pełne wyjście w `%TEMP%\mediastation-briefs\3.18-dev-test-<k>.log`. `FAIL gate-mutex` to could-not-run: nowy `-Ref` i jeszcze jeden bieg. Gdy `master` zmienił inne liczby, plan zapisuje różnicę z powodem.
- Given biegi z AC 1, when porównać czas z biegami planu (`-SelfTest` 22,6 s w 5.1 i w pwsh), then każdy rośnie najwyżej o ok. 5 s; więcej dev zapisuje w planie dla Epic Leada (nie porażka ticketu).

## Implementation Notes

Dev 3.18, 2026-12-05, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `44c93814a514e2117e3cace3293da9abf379d2ec`. Wszystkie zadania z `## Tasks & Acceptance` zrobione zgodnie z `<intent-contract>`; bez odchyleń od planu poza dwoma poprawkami po przeglądzie (niżej).

- `tools/check-osk-netflix.ps1`: `$Steps` (38), `$OskScenario`, `$stepLedger` po `Import-Module`; `$script:stoppedIn`, `$stepsPartNotApplicable` po `$stepsNotApplicable`; `Get-OskStepResults` (czysta) i `Write-OskSteps` (38 jawnych `Write-StepResult`) przed `Stop-CouldNotRun`; `Stop-CouldNotRun -StepReason` (5 wywołań z powodem: `lock`, `no-profile`, `busy` x3); pierwsza instrukcja `catch` biegu web; 6 linii `[void]$stepsPartNotApplicable.Add(...)` (w blokach jednoliniowych przez `; `); wywołanie `Write-OskSteps` po `Assert-NoProfileId`; akapit „Steps (AD-22)" w `.DESCRIPTION` przed `Exit code:` i zdanie w `.PARAMETER SelfTest`.
- `tools/check-osk-netflix/foreground.ps1`, `moonlight-ui.ps1`: `$script:stoppedIn` w `catch`, linie `$stepsPartNotApplicable` (4 + 1), `Write-OskSteps` po `finally`, `-StepReason` (fg: `lock`, `busy` x2; ml: `lock`, `busy` x2), komentarz na górze.
- `tools/check-run-entries.ps1`: sekcja `osk-steps/` (34 przypadki: 1 podział, 30 `steps`, 3 `wiring:`; funkcje i `$Steps` z AST checku; lista oczekiwana z tablic `$webSteps`, `$fgSteps`, `$mlSteps` testu), nowe oczekiwania `entry/` (`exit= first-line= steps= order=`), nagłówek.
- `tools/coverage-map.json`: 38 pozycji `live-only` (tekst `reason` z Design Notes, odczytany z planu skryptem, bez ręcznego przepisywania). `deferred-work.md`: `DW-NEW-3.18-1`.
- Bez szwu `-Io` (DW-431), bez zmian w `Enter-Step`, `Problem`, `Add-KnownRed`, `Stop-NotApplicable`; ciała pozostałych funkcji bez zmian (skrypt AST, `3.18-dev-bodies.log`: `BODIES PASS`).
- Komenda `git commit` w worktree, po ścieżkach (brief: Commit in the worktree only, by path); narzędzie propozycji commita nie było użyte, bo sesja nie ma użytkownika.
- Błąd w moim pierwszym uruchomieniu bramki: `*>` w Bash to glob powłoki, nie przekierowanie; bramka nie ruszyła (błąd parametru `StepTimeoutMinutes`, nic nie zapisała). Bramka biegła potem z PowerShell. Wynik pierwszego biegu bramki (`3.18-dev-1`, commit `d14dead`) jest w tabeli niżej obok biegu po poprawkach (`3.18-dev-2`).

## Plan Change Log

## Review Triage Log

### 2026-12-05 — Review pass
- verdicts: 21 findings — high 0, medium 1, low 9, false 11, maybe-false 0 (Blind 12, Edge 4, Verification-gap 2, Intent-alignment 3 wiersze opisu); patch 4 wiersze (3 poprawki), reject 17
- findings:
  - `[false]` `[reject]` Blind: `Write-OskSteps` ma 38 ręcznych linii zamiast pętli — plan i test mapy wymagają jawnych `Write-StepResult -Id '<krok>'` (AST `3.11-ast-steps.ps1` czyta stałe id); `Write-DpadSteps` (3.16) ma ten sam kształt.
  - `[low]` `[reject]` Blind: błąd w `Write-OskSteps` w `Stop-CouldNotRun` ukryje `VERDICT` — `Write-StepResult` rzuca tylko na zły kształt pola, a test przechodzi przez wszystkie 38 kroków i listy `Get-StepLineProblems`; ten sam kształt co `Stop-CouldNotRun` w `check-netflix-dpad` (3.16). Osłona `try/catch` dodałaby gałąź bez pokazanego przypadku.
  - `[false]` `[reject]` Blind: linie `STEP` po `Assert-NoProfileId` giną przy wycieku id profilu — `Assert-NoProfileId` (`check-netflix-dpad/helpers.ps1:539`) wywołuje `Problem`, nie rzuca; problem ma prefiks `[end]`, więc krok `end` jest `FAIL` i linie `STEP` się drukują. Miejsce wywołania podaje plan.
  - `[low]` `[patch]` Blind: komentarz `Get-OskStepResults` odwraca id `Enter-Step` (fg `F-setup`, `F-end`) — komentarz miał mylące zdanie; naprawione: komentarz mówi, które kroki trzymają id `setup`, `end`, `cleanup` (commit po przeglądzie).
  - `[low]` `[patch]` Blind: nagłówek mówi „krok, do którego bieg nie doszedł, to COULD-NOT-RUN", a kod daje `NOT-APPLICABLE` po stopie `NOT-APPLICABLE` i nie mówi, że `cleanup` i `end` web zostają `PASS` — naprawione: nagłówek opisuje oba przypadki i kroki ramy (wspólna poprawka z poprzednim wierszem).
  - `[low]` `[reject]` Blind: prefiksy `the Netflix limit screen is showing`, `no Netflix session` nie są sprawdzane przez żaden test wobec komunikatów produkcyjnych — zmiana komunikatu zostawi powód pusty (nie błąd); `Get-DpadStepResults` ma ten sam kształt; poprawka to nowy przypadek AST, a kod wyjścia i werdykt się nie zmieniają.
  - `[false]` `[reject]` Blind: przypadki `wiring:` liczą wywołania i nie wychwycą zamiany powodów — liczby są częścią planu (I/O Matrix); przypadek `lock` sprawdza warunek `if ($lockReason)`, a mutacja `busy`→`lock` z AC 3 jest wychwycona (`3.18-dev-wiring.log`). Brak powodu przy `an orphaned $backupPath` i `MediaStation.exe not found` to decyzja planu (lista powodów zamknięta).
  - `[low]` `[reject]` Blind: brakuje przypadków (stop w `setup`/`cleanup`, problem razem ze stopem, `limit` poza web, nieznany `-Scenario`) — macierz planu jest zamknięta (34 przypadki); `-Scenario` ma `ValidateSet`-ową rolę tylko wewnętrznie (trzy wywołania ze stałych `$OskScenario`).
  - `[false]` `[reject]` Blind: przypadki `entry/` tylko dla braku `MediaStation.exe` — decyzja planu i DW-431 (bez szwu `-Io`); żywe ścieżki `lock`, `busy` są poza zakresem przy wyłączonych live checks.
  - `[false]` `[reject]` Blind: `DW-NEW-3.18-1` to numer tymczasowy — reguła briefu (nowy wpis bez numeru, `DW-NEW-<ref>-<k>`); numer nada Epic Lead przy scaleniu.
  - `[low]` `[reject]` Blind: teksty `reason` pozycji mapy mają szczegóły, które zestarzeją się — tekst pochodzi z planu (Design Notes) i ma pasować do tego, co kroki obserwują; nie zmienia kodu ani testów.
  - `[false]` `[reject]` Blind: kroki częściowe `6c`, `6d` oznaczają cały krok — decyzja planu (Design Notes, „Kroki częściowe"): dziś te kroki dają `VERDICT not applicable` (kod 2) przy reszcie zielonej; tekst pozycji zostaje w `$stepsNotApplicable` i w werdykcie.
  - `[false]` `[reject]` Edge: linie `STEP` nie drukują się, gdy rzuci kod po `finally` (skan, `Assert-NoProfileId`) — `Assert-NoProfileId` nie rzuca (jw.); rzut w skanie to kształt DW-431 (wyjątek poza `try`), opisany w planie, nie zmiana tego ticketu.
  - `[false]` `[reject]` Edge: `end` jest `PASS`, choć skan `end` nie biegł, gdy nie ruszyła aplikacja — reguła ramy to decyzja planu (I/O Matrix: kroki `setup`, `cleanup`, `end` „biegną zawsze, gdy bieg ruszył"; przypadki `limit` i `no-session` żądają `PASS` ramy).
  - `[low]` `[reject]` Edge: `Write-OskSteps` rzucający w `Stop-CouldNotRun` zamienia could-not-run w błąd — jw. (drugi wiersz Blind).
  - `[low]` `[patch]` Edge: akapit „Steps (AD-22)" stoi po akapicie `Exit code:`, plan mówi przed nim — naprawione: akapit przeniesiony przed `Exit code:`.
  - `[medium]` `[patch]` Verification-gap: żaden test nie sprawdza faktów trzech końcowych wywołań `Write-OskSteps` (klucze i wyrażenia), więc usunięcie `Entered` albo `PartNotApplicable` z jednego pliku nie zmieniłoby żadnego przypadku, a żywy bieg dałby złe linie `STEP` — naprawione: przypadek `osk-steps/wiring: each scenario writes its steps once` czyta z AST tablicę `-Facts` trzech wywołań i porównuje klucze i wyrażenia (`facts=3`); liczba przypadków bez zmiany (269, 314).
  - `[false]` `[reject]` Verification-gap, inne: problem w `finally` fg/ml dostaje stary `currentStep` — fg nie dodaje problemów w `finally`, a ml używa literału `[cleanup]` (`moonlight-ui.ps1`); przypadek `moonlight: a cleanup problem` i krok `M-cleanup` to odzwierciedlają (Design Notes planu).
  - `[low]` `[reject]` Intent-alignment: dwa opisowe rozbieżności powierzchni (żywy bieg niewykonywany, brak testu łączącego literały `Enter-Step` z tablicami testu) — bez nazwanej szkody; żywy bieg jest `not-applicable` (live checks off), a literały `Enter-Step` pilnuje wiązanie `$Steps` (AST) i mapa; poprawka dodałaby nowy przypadek poza macierzą.
  - `[false]` `[reject]` Intent-alignment: odczyt zgodny z planem w R-B, R-C, R-D, R-E — brak rozbieżności; wiersz opisowy.
  - `[false]` `[reject]` Intent-alignment: powierzchnie bez linii `STEP` (bramka `-ForegroundApp`, brak pliku `check-netflix-dpad`) — zapisane w planie i w `DW-NEW-3.18-1`, przypadek `entry/` je przypina (`steps=[]`).

## Design Notes

**Decyzje (2026-12-05 (auto), Plan 3.18, ran on ALDER):**
- **38 kroków w trzech scenariuszach, jeden literał.** Check ma trzy scenariusze w jednym pliku (`-Target web`, `-Target foreground`, `-Target foreground -ForegroundApp moonlight`), a test mapy czyta tylko `$Steps` najwyższego poziomu `tools/check-*.ps1`. Wzór `check-audio-tiles` (3.14, DW-436): jeden literał, kroki scenariusza, który nie biegnie, to `NOT-APPLICABLE` bez powodu. Odrzucone: osobne checki na scenariusz (zmiana tego, jak check się uruchamia; poza Boundaries epiki).
- **Kroki to dzisiejsze `Enter-Step`** (web 14, foreground 9 z `end`, moonlight 10 z `end`), plus rama: web `setup` (kopia instalacji i profilu w `try` przed krokiem 1), `cleanup` (`finally`, problemy `[cleanup]`), `end` (skan po `finally`; krok 8 listy w nagłówku); foreground `F-setup` (preflight i przygotowanie), `F-end`; moonlight `M-setup`, `M-cleanup` (`finally`: problem `[cleanup]` listy hostów), `M-end`. Foreground nie ma kroku `cleanup`, bo jego `finally` nie dodaje problemów. Podkroki 4.0–4.7f należą do kroku `4`, runda „6 (round 1)” do `6` (jeden `Enter-Step`). `M2a` („information only”) ma krok, bo ma `Enter-Step`. Id `Enter-Step` zostają bez zmiany (są w tekstach problemów); `Get-OskStepResults` tłumaczy `setup`, `cleanup`, `end` scenariuszy na `F-*`, `M-*`.
- **Wynik z faktów, które check już ma** (wzór `Get-DpadStepResults`, 3.16): `Problem` daje każdemu problemowi prefiks `[<krok>]` (także problemom modułu przez `-OnProblem`, `run aborted` w `catch` i `[cleanup]`), a `$stepStarts` zna wejścia w kroki. Nowe są tylko dwa fakty: `$script:stoppedIn` (krok przy wyjściu do `catch`, bo `finally` zmienia `currentStep`) i `$stepsPartNotApplicable` (krok, w którym bieg dodał pozycję do `$stepsNotApplicable`; tekst tej pozycji nie zawsze zaczyna się od id kroku, np. `results-back: reopen-open-back ...` kroku `7`). Problem bez kroku scenariusza daje `FAIL` wszystkich kroków scenariusza (reguła 3 z 3.16: nieznany problem nie znika).
- **Kroki częściowe** (web `5b`, `6b`, `6c`, `6d`, `7`; foreground `F4`, `F5`; moonlight `M3`): `NOT-APPLICABLE` bez powodu, bo dziś dają `VERDICT not applicable` (kod 2) przy reszcie zielonej; problem w tym samym kroku wygrywa (`FAIL`). Zamknięta lista nie ma kodu dla blokady foreground, więc stop `F1:`/`M1:`/`M2:` jest bez powodu.
- **`Add-KnownRed`** nie ma dziś wywołań i nie jest problemem; linia `STEP` go nie zna (jak `excluded` w 3.16). Mechanizm zostaje (Never).
- **Przypadki w `check-run-entries.ps1`, nie w nowym pliku.** `check-run-entries.ps1` już dziś jest testem kroków tego checku (funkcje z AST `$oskAst`, przypadki `steps/` i `entry/`). Nowy `tools/check-*.ps1` zmieniłby liczbę 28 żywych checków ticketu 3.22 i wymagałby nowego wiersza bramki (brief: bez nowego kroku). Koszt: przypadki biegną w bramce trzy razy (wiersz czystego checku i `-SelfTest` dwóch checków), w procesie, ułamek sekundy.
- **Przypadki `entry/` jako tani szew.** Dziś czytają pierwszą linię wyjścia, a `Stop-CouldNotRun` drukuje teraz 38 linii `STEP` przed `VERDICT`, więc ich oczekiwania muszą się zmienić. Nowe oczekiwania sprawdzają linie `STEP` prawdziwego biegu wszystkich trzech scenariuszy do pierwszego preflightu (ścieżka `COULD-NOT-RUN`). Ścieżki PASS, FAIL, aborted i limit biegną tylko w `Get-OskStepResults` na fałszywych faktach; okablowanie sprawdzają trzy przypadki AST `wiring:` (DW-431 zostaje otwarty).
- **Wczesne wyjścia bez linii `STEP`:** bramka `-ForegroundApp` (234, `exit 2` przed importem modułu: przeniesienie zmieniłoby kolejność instrukcji) i brak pliku `check-netflix-dpad/*.ps1` (388, `exit 1`). Wyjątki przed `try` (`Add-Type`, `throw "Refusing to use profile"` 460, `throw` w preflighcie scenariuszy) to kształt DW-431. Zapis: `DW-NEW-3.18-1`.
- **Status pozycji** (reguła 3.8–3.17): `covered` tylko wtedy, gdy test bez pulpitu sprawdza całą obserwację kroku; tu żaden. Każdy krok obserwuje prawdziwe okno klawiatury, kursor i clip systemu, foreground, wstrzyknięte klawisze, stronę Netflixa na koncie, Notepada, klienta Moonlight albo log prawdziwego biegu; `check-run-entries.ps1` sprawdza tylko decyzje na syntetycznych pomiarach. Wszystkie 38 to `live-only`. Bez `needsPerson`.
- **Czas bramki:** 34 przypadki w procesie (milisekundy) i jedno parsowanie AST dwóch plików scenariuszy na bieg `check-run-entries.ps1`; ok. +1–2 s na bieg, trzy biegi na edycję. Nowy krok bramki nie powstaje.

**`DW-NEW-3.18-1`** (tekst wpisu, po polsku, format DW-435):
- nagłówek: `### DW-NEW-3.18-1: Dwa wczesne wyjścia `check-osk-netflix.ps1` nie drukują linii `STEP`: bramka `-ForegroundApp` (kod 2) i brak pliku `check-netflix-dpad` (kod 1).`
- `origin: 3.18 (kroki i mapa: check-osk-netflix), 2026-12-05 (auto), Plan 3.18; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)`
- `location: `tools/check-osk-netflix.ps1` (bramka `-ForegroundApp` przed `Import-Module`; pętla dot-source `helpers.ps1`, `page-expressions.ps1`, `exit 1`)`
- `source_spec:` ten plan (`## Design Notes`)
- `severity: low`
- `reason:` bramka stoi przed importem modułu (bez `Write-StepResult`), a przeniesienie importu zmienia kolejność instrukcji checku; brak pliku pomocnika to zepsuty checkout. Oba wyjścia nie są biegiem, ale AD-22 chce linii `STEP` w każdym wyjściu żywego checku. Ten sam kształt co wyjątki przed `try` (DW-431, DW-435).
- `owner: epic-mapa-pokrycia (ticket 3.22, strażnik L0, razem z DW-431, DW-433, DW-435)`
- `status: open`

**Pozycje mapy** (`status` `live-only`; `reason` dokładnie ten tekst, ASCII; `run` = `tools/check-osk-netflix.ps1`):

| id | `reason` |
|---|---|
| `check-osk-netflix#setup` | the install copy of the real publish, the robocopy of the real netflix profile without caches and the throwaway tile written over the real apps.json; no test reads them |
| `check-osk-netflix#1` | the start of the real app: oskWindowCreated, the hidden keyboard window with WS_EX_NOACTIVATE and WS_EX_TOOLWINDOW, OK on the tile, pageHello and cdpConnected in the log of a real run, and the gate and /browse of the real account; no test starts the app |
| `check-osk-netflix#1b` | F2 over the real /browse without a field: the real keyboard window shown 86 stage pixels higher with the hint, the injected D-pad keys, no keydown on the real page and the ring kept on the same card; check-run-entries checks Get-BareRingProblems on synthetic records only |
| `check-osk-netflix#2` | the way to the real search icon and OK: oskOpened, the window shown by the WindowManager and under the pointer at 5 points, the foreground and the page focus unchanged and the cursor not moved; no test reads the real windows |
| `check-osk-netflix#3` | a marker of 4 letters typed with the injected D-pad into the real search field of Netflix and read in /search?q= within 3 s; no test types into the real page |
| `check-osk-netflix#4` | the real cursor over the real keyboard window: the clip in the per-monitor DPI space, the pushes to the edges and corners, the clicks typed and swallowed, and the holds on a, Gotowe and Usun; check-run-entries checks the landing, band, corner and hold decisions on synthetic measurements only |
| `check-osk-netflix#4b` | a word with a digit, a space and a Polish letter typed through 123, Usun, Spacja and long OK into the real search field, and the letter nowhere in the log of a real run; check-run-entries checks Get-OskReplayText on synthetic walks only |
| `check-osk-netflix#4c` | OK held on Usun over the real field: as many deletions as oskActionApplied entries and nothing more lost after the key-up; no test holds a real key |
| `check-osk-netflix#5` | Back closes the real keyboard: oskClosed back, osk false delivered to the real page, the window hidden, the field blurred, no shell and the cursor not moved; check-run-entries checks Get-ShellAfterOskClose on synthetic entries only |
| `check-osk-netflix#5b` | F2 on the real results: the real Netflix page gives the search field the focus, oskFieldGained, the window height kept and a letter in ?q=; check-run-entries checks Get-SearchFieldGivenProblems on synthetic records only |
| `check-osk-netflix#6` | Home with the real keyboard open, again and again, and F2 over the real home screen: the shell on top, oskClosed exit, the window hidden, the cursor not moved and OK on the tile back to the real page; no test reads the real foreground |
| `check-osk-netflix#6b` | the same real address opened again with the keyboard open: a second osk true to the new document of the real page and the keyboard still open; no test loads a real document |
| `check-osk-netflix#6c` | the desktop window put in the real foreground with the keyboard open: no textFocus false from the real page and the clip released and back with the app; check-run-entries checks Test-ClipInsetOfWindow on synthetic rectangles only |
| `check-osk-netflix#6d` | Home and the way back by the tile and by a switch from outside with the focus recorder of the real page: a field fact in Background is remembered and F2 opens the keyboard; no test reads the real foreground |
| `check-osk-netflix#7` | Gotowe and Back on the real results: the ring on the first result, the real cursor not moved, hidden and with no hover or preview in the samples, the reopen and the click gate; check-run-entries checks the sample and preview control decisions on synthetic samples only |
| `check-osk-netflix#cleanup` | the close of the real app, the release of the cursor clip, the deletion of the copy of the netflix profile and of the install copy, and the real apps.json put back; no test reads them |
| `check-osk-netflix#end` | the log of a real run of the real app: no oskWindowActivated, no marker, no Polish letter and no panel key sequence inside a show, and the evidence without them; check-run-entries checks Get-OskShowLeaks on synthetic entries only |
| `check-osk-netflix#F-setup` | the preflight and set-up of -Target foreground: no Notepad of a person running, the throwaway native tile written over the real apps.json and the empty temporary file; no test reads them |
| `check-osk-netflix#F1` | OK on the native tile starts the real Notepad on its own file and its window is the foreground window; no test starts Notepad |
| `check-osk-netflix#F2` | the Keyboard key over the real Notepad: oskOpened with a field and oskPanelShown foreground in the log of a real run, and the foreground stays; no test reads the real foreground |
| `check-osk-netflix#F3` | the injected D-pad types a marker, a Polish variant and Usun into the real document of Notepad, read with WM_GETTEXT, with one foregroundTextSent per call; no test types into Notepad |
| `check-osk-netflix#F3v` | OK on a variant puts the focus back on the base key over the real Notepad, with the real mouse over q; no test reads the real panel |
| `check-osk-netflix#F3p` | the phrase of the fixture walk fg-phrase-walk typed into the real document of Notepad, one sink call per character, and nowhere in the log; check-run-entries checks the walk on the fixture only |
| `check-osk-netflix#F4` | a foreign window in the real foreground and a real mouse click on a key: oskTextDropped targetNotForeground, oskClosed targetLost and no character in the foreign window; no test takes the real foreground |
| `check-osk-netflix#F5` | Save As of the real Notepad on top: the keyboard opened over it and OK give targetNotForeground and targetLost, and nothing is typed; no test opens a real dialog |
| `check-osk-netflix#F6` | Ctrl+S saves the file of the check, and Home and Zamknij of the real AppMenu close the real Notepad through the product; no test starts Notepad |
| `check-osk-netflix#F-end` | the log of a real run of the real app and the evidence: no marker, phrase or Polish letter, no activation, no queue timeout, and oskTextDropped only as measured in F4 and F5; no test reads them |
| `check-osk-netflix#M-setup` | the preflight and set-up of -ForegroundApp moonlight: the real Moonlight client found, no client of a person running, the reg export of its host list and the throwaway native tile over the real apps.json; no test reads them |
| `check-osk-netflix#M1` | OK on the native tile starts the real Moonlight client UI and its window is the foreground window; Moonlight, no test starts the client |
| `check-osk-netflix#M2a` | one arrow up in the real client UI and the UI Automation focus on a toolbar button, information only; Moonlight, no test starts the client |
| `check-osk-netflix#M2` | Ctrl+N opens the Add computer dialog of the real client with an empty field that has the keyboard focus; Moonlight, no test starts the client |
| `check-osk-netflix#M3` | the real keyboard window over the full-screen client: the window under 5 of 5 points, the client above it and the foreground kept; Moonlight, no test reads real windows |
| `check-osk-netflix#M4` | the host address typed with the injected D-pad into the field of the real dialog and read with UI Automation; Moonlight, check-run-entries checks the walk on the fixture only |
| `check-osk-netflix#M5` | a Polish letter by long OK and Usun in the field of the real dialog; Moonlight, check-run-entries checks the walks on the fixture only |
| `check-osk-netflix#M6` | the Keyboard key closes the real keyboard and the field of the real dialog keeps the focus and the text; Moonlight, no test reads the real dialog |
| `check-osk-netflix#M7` | the dialog cancelled, Zamknij closes the real client through the product and the host list in the registry unchanged; Moonlight, no test starts the client |
| `check-osk-netflix#M-cleanup` | the close of the real app and client, the real apps.json put back and the host list of the real client compared and put back from the copy; no test reads them |
| `check-osk-netflix#M-end` | the log of a real run of the real app and the evidence: no address and no Polish letter, no activation, no queue timeout and no oskTextDropped; no test reads them |

Razem 38 `live-only`. Mapa po zmianie: 258 pozycji, `MAP covered=2 live-only=225 gap=31`.

**Kody wyjścia i kryteria PASS, przed i po:** 0, 1, 2 i ich kryteria bez zmian we wszystkich trzech scenariuszach; nowe są tylko linie `STEP` (38, przed `Evidence:` i przed `VERDICT not applicable` z `Stop-CouldNotRun`), które nie zmieniają kodu. Wyjścia bez linii `STEP`: `DW-NEW-3.18-1` i kształty DW-431.

**Liczby kroków i przypadków** (przed: biegi planu na `44c9381`; „po” wypełnia dev z biegów):

| Co | Przed | Po (plan) |
|---|---|---|
| kroki `check-osk-netflix` | 0 (bez `$Steps`, bez `$ExcludedSteps`) | 38 (web 17, foreground 10, moonlight 11) |
| `-SelfTest` (5.1 i 7) | 282 `CASE PASS` (280 przypadków: `check-run-entries.ps1` 235, `check-dpad-title-steps.ps1` 45; 2 `exit`), 0 `STEP`, `SELFTEST PASS: check-osk-netflix: 280 cases in 2 test scripts`, 22,6 s | 316 `CASE PASS`, `SELFTEST PASS: check-osk-netflix: 314 cases in 2 test scripts` |
| mapa | 220 pozycji, `MAP covered=2 live-only=187 gap=31` | 258, `MAP covered=2 live-only=225 gap=31` |
| bramka | `RUNNER selftest passed=4752`, `RUNNER check passed=1278 skipped=30` (`3.17-merge-gate.log`) | selftest +136, check +68 przy tym samym zestawie innych checków |

## Verification

Verification stage: off (`verification stage off`). Live checks: off.

**Commands:** (każde z kodem wyjścia i commitem w planie; logi w `%TEMP%\mediastation-briefs\`; pełne wyjście każdego biegu testów do `3.18-dev-test-<k>.log`, każdy czerwony test w planie; wzór pomiaru `%TEMP%\mediastation-briefs\3.17-plan-baseline.ps1 -Exe <edycja> -Log <log> -Script <skrypt> -Extra <argumenty>`)
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1 -SelfTest` i to samo w `pwsh` -- expected: AC 1 (liczyć `CASE PASS`, `CASE FAIL`, `CASE SKIP`, `STEP `, `osk-steps/`, `entry/`, powtórzone nazwy; czas).
- `tools/check-run-entries.ps1` w obu edycjach -- expected: AC 2.
- Jednorazowy skrypt mutacji (`%TEMP%\mediastation-briefs\3.18-wiring.ps1`, log `3.18-dev-wiring.log`): kopiuje `tools/` oraz `src/MediaStation.Core/Orchestrator/BackPolicy.cs` i `src/MediaStation.App/Platform/Window/Win32WindowManagerPort.cs` do folderu tymczasowego z tą samą strukturą, robi mutacje z AC 3 po jednej, uruchamia `check-run-entries.ps1` kopii w `pwsh`, usuwa folder -- expected: AC 3.
- `pwsh -NoProfile -File $env:TEMP\mediastation-briefs\3.11-ast-steps.ps1 -Files tools/check-osk-netflix.ps1`, to samo w `powershell -NoProfile -ExecutionPolicy Bypass`, i przypadek ujemny z `-Replace` -- expected: AC 4.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` (z powłoki, która nie przekazuje `PSModulePath` pwsh do 5.1; uwaga 3.14) -- expected: AC 5.
- `tools/test-coverage-map.ps1 -InventoryDir $env:TEMP\mediastation-briefs\3.17-merge-gate\inventory` w 5.1 i w `pwsh`, i kopie mapy (wzór `%TEMP%\mediastation-briefs\3.16-map-neg.ps1` z id `check-osk-netflix#F3v` i `check-osk-netflix#9`; folder w `%TEMP%` usunięty; log `3.18-dev-map-neg.log`) -- expected: AC 6.
- Bajty i zakres: `uv run --no-project python %TEMP%\mediastation-briefs\3.18-bytes.py <pliki>` (BOM, `\n`, `\r\n`, linie spoza ASCII); `git diff 44c93814a514e2117e3cace3293da9abf379d2ec --stat`; jednorazowy skrypt AST (wzór `3.17-bodies.ps1`, z `[Console]::OutputEncoding` UTF-8; log `3.18-dev-bodies.log`) dla trzech plików checku -- expected: AC 7 i AC 8.
- Bramka raz, po ostatnim commicie kodu: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.18-dev-1 *> $env:TEMP\mediastation-briefs\3.18-dev-test-<k>.log` (folder `3.18-dev-1-gate` nie istnieje przed biegiem, DW-421; przy `FAIL gate-mutex` albo istniejącym folderze następny numer `-Ref`) -- expected: AC 9. Krok `dotnet-test` bramki to `dotnet test --filter "Category!=Desktop"` całego rozwiązania raz (reguła AGENTS.md); osobnego `dotnet test` dev nie uruchamia. Bramka jest potrzebna, bo zmiana `check-run-entries.ps1` zmienia to, co kroki `selftests` i czystych checków czytają do inwentarza.

**Live (not-applicable: live checks off):**
- Pełny żywy bieg `-Target web` (38 linii `STEP` przed `Evidence:`; 17 kroków web `PASS` albo, dla `5b`, `6b`, `6c`, `6d`, `7`, `NOT-APPLICABLE` według biegu; 21 `NOT-APPLICABLE`; `VERDICT PASS` albo `not applicable`): `not-applicable`, powód `live checks off`.
- Pełny żywy bieg `-Target foreground` (Notepad) i `-Target foreground -ForegroundApp moonlight` (klient Moonlight): 38 linii `STEP`, kroki scenariusza `PASS`, reszta `NOT-APPLICABLE`: `not-applicable`, powód `live checks off`.
- Żywy bieg przy zajętym `foreground.lock` (kroki scenariusza `COULD-NOT-RUN lock`, kod 2), przy limicie Netflixa (`NOT-APPLICABLE limit` od kroku stopu, kod 2), z problemem w kroku (np. `4 FAIL`, kod 1) i z przerwaniem (`run aborted`: krok `FAIL`, następne `COULD-NOT-RUN`): `not-applicable`, powód `live checks off`.

**Record of the runs (plan stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, na `44c93814a514e2117e3cace3293da9abf379d2ec`):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor 44c93814a514e2117e3cace3293da9abf379d2ec HEAD` | 0 | worktree na bazie (`HEAD` = baza); drzewo czyste po `git add --refresh -- .` |
| `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` | 0 | `ALDER`, `B760 Pro RS/D4`, `B760 Pro RS/D4` |
| `pwsh -NoProfile -File 3.17-plan-baseline.ps1 -Exe powershell -Log 3.18-plan-test-1.log -Script tools/check-osk-netflix.ps1 -Extra -SelfTest` (`3.18-plan-test-1.log`) | 0 | 283 linie: 282 `CASE PASS` (236 `check-run-entries.ps1`, 46 `check-dpad-title-steps.ps1`, z 2 `exit`), 0 `CASE FAIL`, 0 `CASE SKIP`, 0 `STEP`, 0 powtórzeń, 8 `entry/osk-entry-...` PASS, `SELFTEST PASS: check-osk-netflix: 280 cases in 2 test scripts`, 22,6 s; czerwonych brak |
| to samo z `-Exe pwsh` (`3.18-plan-test-2.log`) | 0 | jw., 22,63 s; czerwonych brak |
| `pwsh -NoProfile -File tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.17-merge-gate\inventory` (`3.18-plan-test-3.log`) | 0 | `MAP covered=2 live-only=187 gap=31`, `MAPTEST PASS`, 4,7 s; mapa ma 220 pozycji |
| to samo w `powershell -NoProfile -ExecutionPolicy Bypass` (`3.18-plan-test-4.log`) | 0 | jw., 5,3 s |
| `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.11-ast-steps.ps1 -Files tools/check-osk-netflix.ps1` | 1 | `declarations=0` (stan przed zmianą), `ASTSTEPS FAIL: 1 file(s)` |
| `git grep -n -i ExcludedSteps -- tools/check-osk-netflix.ps1 tools/check-osk-netflix/` | 1 | 0 trafień (check nie ma `$ExcludedSteps`) |
| `uv run --no-project python 3.18-bytes.py` na pięciu plikach | 0 | check: bez BOM, 2808 `\n` = 2808 `\r\n`, 8 bajtów spoza ASCII w linii 1504; `foreground.ps1` 814/814, `moonlight-ui.ps1` 476/476, `check-run-entries.ps1` 805/805, mapa 1374/1374: bez BOM, CRLF, tylko ASCII; `deferred-work.md`: LF (0 `\r\n`) |
| `grep -E "^(GATE|RUNNER|DOTNET|MAP)" 3.17-merge-gate.log` | 0 | baza bramki: `GATE PASS`, `selftests` 457,5 s, `coverage-map` 4,4 s, `DOTNET passed=6162`, `RUNNER selftest passed=4752`, `RUNNER check passed=1278 skipped=30`, `MAP covered=2 live-only=187 gap=31` |

Etap planu nie uruchomił `dotnet test`, bramki ani żadnego checku poza `-SelfTest` (z przypadkami `entry/`, które stają na braku `MediaStation.exe`) i testem mapy.

**Record of the dev runs (ran on ALDER, B760 Pro RS/D4, Windows 11 Home; commity: kod `d14dead9d1be41a18e2f81f5af2cc18376826240`, poprawki po przeglądzie `2b83a8b10d176c0bee3a1767b412853044d1c4cf`; logi w `%TEMP%\mediastation-briefs\`; czerwonych testów brak we wszystkich biegach):**

| Polecenie (jak uruchomione) | Commit | Exit | Wynik |
|---|---|---|---|
| `3.17-plan-baseline.ps1 -Exe powershell -Script tools/check-osk-netflix.ps1 -Extra -SelfTest` (`3.18-dev-test-1.log`) | `d14dead` | 0 | 316 `CASE PASS` (314 przypadków + 2 `exit`), 0 `CASE FAIL`, 0 `CASE SKIP`, 0 `STEP`, 0 powtórzeń; 34 `osk-steps/` i 8 `entry/osk-entry-...` PASS; `SELFTEST PASS: check-osk-netflix: 314 cases in 2 test scripts`; 24,41 s (+1,8 s wobec 22,6 s) |
| to samo z `-Exe pwsh` (`3.18-dev-test-2.log`) | `d14dead` | 0 | jw., 23,71 s (+1,1 s) |
| `check-run-entries.ps1` w 5.1 (`3.18-dev-test-3.log`) i w pwsh (`3.18-dev-test-4.log`) | `d14dead` | 0 | 269 `CASE PASS`, `All Get-RunEntries cases passed.`; 17,95 s i 16,4 s |
| `pwsh -File tools/run-gates.ps1 -Ref 3.18-dev-1` z PowerShell (`3.18-dev-test-5.log`) | `d14dead` | 0 | `GATE PASS`; `DOTNET passed=6162`, `RUNNER selftest passed=4888 failed=0 skipped=0` (+136), `RUNNER check passed=1346 skipped=30` (+68), `MAP covered=2 live-only=225 gap=31`; `selftests` 464,3 s, `coverage-map` 4,5 s; `cases.jsonl`: 68 wierszy `runner=selftest`, `check=check-osk-netflix`, `check-run-entries.ps1: osk-steps/...` |
| `3.18-wiring.ps1` (mutacje w kopii `tools/` i dwóch plików `src`; `3.18-dev-wiring.log`) | `2b83a8b` | 0 | `WIRING PASS`: a (bez linii `$stepsPartNotApplicable` w `foreground.ps1`), b (bez `$script:stoppedIn` w `catch` `moonlight-ui.ps1`), c (`busy`→`lock`): każda exit 1 i dokładnie jeden `CASE FAIL osk-steps/wiring: ...` z właściwą nazwą; d (bez `Write-StepResult -Id 'F3v'`): exit 1, 30 `CASE FAIL osk-steps/...` i 6 `CASE FAIL entry/osk-entry-...` (3 scenariusze x 2 powłoki); e (bez mutacji): exit 0; folder usunięty |
| `3.11-ast-steps.ps1 -Files tools/check-osk-netflix.ps1` w pwsh i w 5.1, oraz z `-Replace "Write-StepResult -Id 'F3v'" -With "Write-StepResult -Id 'x'"` (`3.18-dev-ast.log`) | `2b83a8b` (pierwszy bieg `d14dead`) | 0 / 1 | `declarations=1`, 38 kroków jak w Boundaries, `missing=[]`, `ASTSTEPS PASS`; z `-Replace`: `missing=[F3v]`, exit 1 (w obu edycjach) |
| `tools/check-checks-module.ps1 -NoDesktop` w pwsh i w 5.1 (`3.18-dev-module.log`) | `d14dead` (po poprawkach: `tail` biegu w `3.18-dev-ast.log`) | 0 | `All module cases passed.`; `stop-functions`, `lock-callers`, `lock-required`, `module-calls-exported` PASS |
| `tools/test-coverage-map.ps1 -InventoryDir ...\3.17-merge-gate\inventory` w pwsh i 5.1, plus `3.18-map-neg.ps1` (kopie mapy; `3.18-dev-map-neg.log`) | `d14dead` | 0 | `MAP covered=2 live-only=225 gap=31`, `MAPTEST PASS`; bez `check-osk-netflix#F3v`: exit 1 i jedna linia `FAIL check-osk-netflix#F3v`; z `check-osk-netflix#9`: exit 1 i jedna linia `FAIL check-osk-netflix#9`; kopia bez zmian: exit 0 |
| `uv run --no-project python 3.18-bytes.py` na sześciu plikach | `2b83a8b` | 0 | check: bez BOM, 2952 `\n` = 2952 `\r\n`, 8 bajtów spoza ASCII w jednej linii („Przestrzeń", jak dziś); `foreground.ps1`, `moonlight-ui.ps1`, `check-run-entries.ps1`, mapa: bez BOM, CRLF, tylko ASCII; `deferred-work.md` LF |
| `3.18-bodies.ps1` (AST funkcji trzech plików wobec `44c9381` i `git diff -U0`; `3.18-dev-bodies.log`) | `2b83a8b` | 0 | `BODIES PASS`: poza `Stop-CouldNotRun`, `Invoke-ForegroundScenario`, `Invoke-MoonlightUiScenario` ciała funkcji te same; w tych dwóch usunięte tylko linie z `Stop-CouldNotRun` i komentarz z listą nazw, dodane tylko linie z Boundaries; w głównym skrypcie usunięte: stary `Stop-CouldNotRun`, 5 wywołań z powodem, 4 linie jednoliniowych `$stepsNotApplicable.Add` (2007, 2134, 2416, 2649) i zmienione linie nagłówka |
| `3.17-plan-baseline.ps1` `-SelfTest` w 5.1 i pwsh, `check-run-entries.ps1` w 5.1 i pwsh po poprawkach (`3.18-dev-test-6..9.log`) | `2b83a8b` | 0 | 316 `CASE PASS` i `SELFTEST PASS: ... 314 cases ...` (24,35 s, 23,29 s); 269 `CASE PASS` (17,99 s, 16,36 s) |
| `pwsh -File tools/run-gates.ps1 -Ref 3.18-dev-2` z PowerShell (`3.18-dev-test-10.log`) | `2b83a8b` | 0 | `GATE PASS`; `DOTNET passed=6162`, `RUNNER selftest passed=4888` (+136 wobec `3.17-merge-gate.log`), `RUNNER check passed=1346 skipped=30` (+68), `MAP covered=2 live-only=225 gap=31`; `selftests` 464,9 s, `coverage-map` 4,4 s; 68 wierszy `osk-steps/` w `cases.jsonl` |

Różnice wobec planu: brak. Czas `-SelfTest` rośnie o 1,1 do 1,8 s (limit planu 5 s). Pierwsze uruchomienie bramki w Bash (`*>` jako glob) nie ruszyło (błąd parametru, nic nie zapisane); bieg `3.18-dev-1` poszedł z PowerShell. Bramkę uruchomiono drugi raz (`3.18-dev-2`), bo po przeglądzie zmienił się kod (komentarze, nagłówek i jeden przypadek `wiring:`).

**Live (not-applicable: live checks off):** bez zmian względem planu (żywe biegi `-Target web`, `-Target foreground`, `-Target foreground -ForegroundApp moonlight`, lock, limit, problem w kroku, przerwanie): `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: ready-for-dev. Etap planu (bmad-build-auto, `3.18 full. Halt after planning.`), 2026-12-05, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `44c93814a514e2117e3cace3293da9abf379d2ec`. Plan przeszedł bramkę READY FOR DEVELOPMENT; workflow zatrzymał się po planowaniu, jak każe wywołanie.

Decyzje (auto), szczegóły w Design Notes: jeden literał `$Steps` z 38 krokami trzech scenariuszy (web 17, foreground 10, moonlight 11; kroki scenariusza, który nie biegnie, to `NOT-APPLICABLE`, wzór `check-audio-tiles`); wynik z faktów, które check już ma (prefiks `[krok]` problemu, `$stepStarts`), plus dwa nowe fakty (`$script:stoppedIn`, `$stepsPartNotApplicable`); `Get-OskStepResults` i `Write-OskSteps` (wzór `Get-DpadStepResults`, `Write-DpadSteps` z 3.16); przypadki w istniejącym `tools/check-run-entries.ps1` (34 nowe `osk-steps/`), bez nowego `tools/check-*.ps1` i bez nowego wiersza bramki; przypadki `entry/` sprawdzają linie `STEP` prawdziwego biegu do pierwszego preflightu (tani szew ścieżki `COULD-NOT-RUN`; DW-431 zostaje otwarty); 38 pozycji mapy, wszystkie `live-only`; nowy wpis `DW-NEW-3.18-1` (bramka `-ForegroundApp` i brak pliku pomocnika kończą bieg bez linii `STEP`); dev uruchamia bramkę raz ze świeżym `-Ref`.

Biegi planu: `%TEMP%\mediastation-briefs\3.18-plan-test-1..4.log` (wszystkie exit 0, czerwonych testów brak; tabela w `## Verification`). Etap planu nie zmienił kodu, nie uruchomił `dotnet test`, bramki ani żywego checku.

### Etap dev (bmad-build-auto, `3.18 full`), 2026-12-05, ran on ALDER (B760 Pro RS/D4, Windows 11 Home)

Status: built. Baza `44c93814a514e2117e3cace3293da9abf379d2ec`; commity: kod `d14dead9d1be41a18e2f81f5af2cc18376826240`, poprawki po przeglądzie `2b83a8b10d176c0bee3a1767b412853044d1c4cf`, plan w osobnym commicie (ostatni na gałęzi).

- **Zmiana:** `tools/check-osk-netflix.ps1` ma `$Steps` (38 kroków trzech scenariuszy), `Get-OskStepResults` (czysta reguła z faktów biegu), `Write-OskSteps` (38 jawnych `Write-StepResult`) i `Stop-CouldNotRun -StepReason`; linie `STEP` idą przed `Evidence:` i przed `VERDICT not applicable` z `Stop-CouldNotRun`. Scenariusze `foreground.ps1` i `moonlight-ui.ps1` zapisują `$script:stoppedIn` i `$stepsPartNotApplicable` i drukują linie tak samo. Nie zmieniono tego, co kroki robią ani kodów wyjścia.
- **Pliki:** `tools/check-osk-netflix.ps1`, `tools/check-osk-netflix/foreground.ps1`, `tools/check-osk-netflix/moonlight-ui.ps1` (kroki i okablowanie), `tools/check-run-entries.ps1` (34 przypadki `osk-steps/`, nowe oczekiwania 8 przypadków `entry/`), `tools/coverage-map.json` (38 pozycji `live-only`), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (`DW-NEW-3.18-1`), ten plan.
- **Przegląd (thorough, 4 soczewki, 21 wierszy):** patch 4 wiersze (3 poprawki: komentarz `Get-OskStepResults`, nagłówek `.DESCRIPTION` przeniesiony przed `Exit code:` i poprawiony, sprawdzenie faktów trzech końcowych wywołań `Write-OskSteps` w przypadku `wiring:`); defer 0; reject 17 (każdy z powodem w `## Review Triage Log`); pętla `bad_plan` nie wystąpiła (`review_loop_iteration` 0).
- **`followup_review_recommended`: false** (jedna poprawka `medium`, żadna `high`).
- **Weryfikacja:** `-SelfTest` 316 `CASE PASS` i `SELFTEST PASS: check-osk-netflix: 314 cases in 2 test scripts` w 5.1 i w pwsh; `check-run-entries.ps1` 269 `CASE PASS`; mutacje a–e zgodnie z AC 3; AST kroków `ASTSTEPS PASS` (i `missing=[F3v]` dla negatywu); `check-checks-module.ps1 -NoDesktop` zielony; test mapy `MAP covered=2 live-only=225 gap=31` i kopie ujemne; bajty i zakres zgodne; bramka dwa razy (`3.18-dev-1` na `d14dead`, `3.18-dev-2` na `2b83a8b`) `GATE PASS`, `RUNNER selftest passed=4888` (+136), `RUNNER check passed=1346` (+68). Czerwonych testów brak. Szczegóły w `## Verification`. Wszystkie pozycje live: `not-applicable`, powód `live checks off`.
- **Ryzyka resztkowe:** linie `STEP` żywego biegu (wynik z faktów prawdziwego biegu) nie są wykonane przez żaden test, bo live checks są wyłączone: ścieżki PASS, FAIL, aborted i limit biegną tylko na fałszywych faktach, a okablowanie (fakty, `catch`, linie `$stepsPartNotApplicable`, powody) sprawdza AST (DW-431 zostaje otwarty). Bramka `-ForegroundApp` i brak pliku `check-netflix-dpad` kończą bieg bez linii `STEP` (`DW-NEW-3.18-1`).
- **Do Epic Leada:** `DW-NEW-3.18-1` czeka na numer w `deferred-work.md`; commit dev zrobiony `git commit` po ścieżkach w worktree (nie narzędziem propozycji commita).
