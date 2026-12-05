---
title: 'Kroki i mapa: check-home-s10 (needsPerson)'
type: feature
ticket: 19
created: '2026-12-05'
status: built
baseline_revision: '7195b150025ec18effb0d1414c90fe44b1946272'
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
      No test runs the real `-Restore` path to its end, so the `NoHost` fact (the `Skipped` property of `Invoke-RestoreTarget`) and the end of each restore step are pinned by source text and fake facts only.
    evidence: |-
      The four `entry:` cases stop at `MediaStation.exe not found` (exit 1) or at the DW-75 refusal (exit 2). The `wiring:` case compares the text of the `Write-HomeSteps` facts. A rename of `Skipped` that misses the `NoHost` expression would print `restore-moonlight PASS` on a machine with no Moonlight host. A case with `-Restore -Targets moonlight` and a dummy `-MediaStation` file would reach it, but it needs a machine with no running MediaStation process and a fifth `entry:` case (the contract fixes four and 116 cases; DW-431 stays open).
    location: >- # optional
      tools/check-home-s10.ps1 (Invoke-RestoreRun, Write-HomeSteps call)
    severity: medium
---

<intent-contract>

## Intent

**Problem:** `tools/check-home-s10.ps1` nie deklaruje `$Steps` i nie drukuje linii `STEP`, więc mapa nie ma pozycji jego kroków (AD-22, R1). `-SelfTest` drukuje stare linie `SelfTest '<przypadek>': ...`, a nie linie `CASE`, więc inwentarz bramki nie zna jego przypadków. Kroki Home nad obcym oknem czekają na człowieka (pilot, DW-75): ich pozycje potrzebują `needsPerson`. Check nie ma `$ExcludedSteps`.

**Approach:** Jeden literał `$Steps` z 9 krokami dwóch trybów (`s10-<cel>` i `restore-<cel>`; kroki trybu, który nie biegnie, to `NOT-APPLICABLE`, wzór `check-audio-tiles`). Wynik liczy czysta `Get-HomeStepResults` z faktów, które check już ma (problemy z prefiksem celu, cele, `Skipped` planu `-InjectHome`, podsumowanie `-Restore`) i z dwóch nowych (`$stepBegun`, `$stepEnded`), a drukuje `Write-HomeSteps` z 9 jawnymi wywołaniami `Write-StepResult` (wzór `Write-OskSteps`, 3.18). Self-test przechodzi na `Write-CaseResult` i dostaje przypadki kroków na fałszywych faktach, dwa przypadki AST okablowania i cztery prawdziwe biegi bez `MediaStation.exe`. Mapa dostaje 9 pozycji `live-only`, w tym 3 z `needsPerson`. Test mapy dostaje przypadek `needsPerson` bez `status`.

## Boundaries & Constraints

**Always:**
- Kod, komentarze i wyjście po angielsku, ASD-STE100, nowy tekst tylko ASCII. Pliki `.ps1`, `.cs` i mapa: bez BOM, CRLF; `deferred-work.md`: UTF-8, LF. Skrypty działają w Windows PowerShell 5.1 i w pwsh 7.
- **Kroki** (kolejność literału): `s10-shell-hung`, `s10-edge`, `s10-moonlight`, `s10-desktop`, `s10-shell-top`, `restore-edge`, `restore-chrome`, `restore-moonlight`, `restore-desktop`. Krok `s10-<cel>` to wszystkie naciśnięcia przebiegu 1 nad celem `<cel>` (pętla `foreach ($target in $Targets)`); `s10-shell-top` to cały przebieg 2 (start, naciśnięcia, zamknięcie, wpis `stop`); `restore-<cel>` to jedno wywołanie `Invoke-RestoreTarget -Target <cel>`.
- **`tools/check-home-s10.ps1`:**
  - Zaraz po `Import-Module` (109): komentarz AD-22, `$Steps = @(...)` (9 kroków jak wyżej) w jednej linii, `$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)`, `$stepBegun = New-Object 'System.Collections.Generic.List[string]'`, `$stepEnded = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)`, z komentarzem (kroki, które zaczęły się i skończyły). Żadna inna zmienna nie ma nazwy `$steps` (bez względu na wielkość liter).
  - Po `Get-PassLine` (668–674), przed sekcją self-testu, dwie nowe funkcje:
    - `Get-HomeStepResults` (czysta, bez zmiennych z zewnątrz; reguła w I/O Matrix; parametry `-Steps`, `[switch]-Restore`, `-Targets`, `[switch]-AllTargets`, `-NeedsPerson`, `[switch]-SkipShellTop`, `-Problems`, `-Begun`, `-Ended`, `-NoHost`, `[switch]-CouldNotRun`, `-Reason`): zwraca `Dictionary[string,object]` (Ordinal) krok → `[pscustomobject]@{ result; reason }` dla każdego kroku `-Steps`.
    - `Write-HomeSteps -Facts [hashtable] -Ledger`: `$r = Get-HomeStepResults -Steps $Steps @Facts`, potem 9 wywołań `Write-StepResult -Id '<krok>' -Result $r['<krok>'].result -Reason $r['<krok>'].reason -Ledger $Ledger`, każde ze stałym id, w kolejności `$Steps`. Innego wyjścia nie ma.
  - `Stop-CouldNotRun` (130) dostaje `[string]$StepReason = ''`; pierwsza instrukcja ciała: `Write-HomeSteps -Facts @{ Restore = [bool]$Restore; Targets = @($injectPlan.Targets); AllTargets = ($Restore -and -not $script:TargetsBound); NeedsPerson = @($injectPlan.Skipped); SkipShellTop = [bool]$SkipShellTopPass; CouldNotRun = $true; Reason = $StepReason } -Ledger $stepLedger`; reszta bez zmian (`exit 2` ostatnia). Wywołanie przy locku (1611): `if ($lockReason) { Stop-CouldNotRun $lockReason -StepReason 'lock' }`; odmowa DW-75 (1606) bez `-StepReason`.
  - Pętla przebiegu 1 (1697): pierwsza instrukcja ciała `[void]$stepBegun.Add("s10-$target")`; zaraz po `Note ('  {0}: done' -f $target)` instrukcja `[void]$stepEnded.Add("s10-$target")`.
  - Blok `if (-not $SkipShellTopPass) {` (1720): pierwsza instrukcja `[void]$stepBegun.Add('s10-shell-top')`, ostatnia (po `$app = $null`) `[void]$stepEnded.Add('s10-shell-top')`.
  - Po bloku `finally` biegu S10 (po 1781), przed `Note ''` (1783), jedno wywołanie: `Write-HomeSteps -Facts @{ Targets = @($Targets); NeedsPerson = @($injectPlan.Skipped); SkipShellTop = [bool]$SkipShellTopPass; Problems = $problems.ToArray(); Begun = $stepBegun.ToArray(); Ended = @($stepEnded) } -Ledger $stepLedger`.
  - `Invoke-RestoreRun`: pętla (1553) ma dokładnie trzy instrukcje: `[void]$stepBegun.Add("restore-$target")`, `$summary += Invoke-RestoreTarget -Target $target`, `[void]$stepEnded.Add("restore-$target")`. Po pętli podsumowania (po 1579), przed `if ($problems.Count -gt 0)` (1581): `Write-HomeSteps -Facts @{ Restore = $true; Targets = @($restoreTargets); Problems = $problems.ToArray(); Begun = $stepBegun.ToArray(); Ended = @($stepEnded); NoHost = @($summary | Where-Object { $_.Skipped } | ForEach-Object { [string]$_.Target }) } -Ledger $stepLedger`.
  - `Invoke-SelfTest` (680–944) na `Write-CaseResult` z `$caseLedger` (HashSet Ordinal): przypadek `fixture` (PASS, gdy plik jest, czyta się i `Get-RunEntries` daje wpisy; przy braku albo błędzie odczytu `CASE FAIL fixture` z powodem, `Self-test FAILED.`, `return 1` jak dziś; przy braku wpisów `CASE FAIL fixture` i dalej); 4 okna (nazwa okna: `missing`, `correct`, `double`, `outside`; FAIL z oboma dzisiejszymi tekstami problemów w `-Detail`); `browser window`; 83 przypadki `& $expect` z dzisiejszymi nazwami (FAIL z `got '<x>' instead of '<y>'` w `-Detail`). Linie `SelfTest '...'` i końcowe linie `FAIL: ...` znikają; linia `fixture: ...`, ostatnia linia (`Self-test passed.` / `Self-test FAILED.`) i kod 0/1 bez zmian. Nowe przypadki (I/O Matrix): 21 `steps: ...`, 2 `wiring: ...`, 4 `entry: ...`. Razem 116.
  - Przypadki `entry:` uruchamiają ten check jako dziecko tej samej edycji (`(Get-Process -Id $PID).Path -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'check-home-s10.ps1')`, wzór `home-s10-inject-refusal` w `check-checks-module.ps1` 670–686) z `-LogsDir`, `-Out` i `-MediaStation <brak>.exe` w folderze tymczasowym i `$env:LOCALAPPDATA` na ten folder (przywrócone w `finally`, folder usunięty). Wyjście dziecka nie idzie na konsolę.
  - Nagłówek: `.DESCRIPTION` dostaje na końcu akapit „Steps (AD-22)”: 9 kroków dwóch trybów, kroki drugiego trybu i celów spoza `-Targets` to `NOT-APPLICABLE`, cele pominięte przez `-InjectHome` (DW-75) to `NOT-APPLICABLE needs-person`, reguła wyniku, powody (`lock`, `needs-person`, `no-hardware:moonlight-host`), linie `STEP` przed liniami `FAIL:` i notatką końcową oraz przed `VERDICT could not run`; błąd `Add-Type` albo wyjątek poza `try` kończy bieg bez linii `STEP` (kształt DW-431); „tools/coverage-map.json has an item for each step”. Akapit `-SelfTest` dostaje zdanie o przypadkach `steps:`, `wiring:` i `entry:`.
- **`tools/coverage-map.json`:** 9 pozycji z tabeli Design Notes na końcu `items`.
- **`tools/test-coverage-map.ps1`:** jeden przypadek self-testu po `needs-person-true` (565): `needs-person-without-status` (kopia mapy, `check-release-package#4` z `needsPerson = $true` i bez `status`; `Code = 1`, `Fail = @('check-release-package#4')`, `Text = 'the item has no status'`). Nic innego.
- **`tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs`:** `MinimumCases` 86 → 87, komentarz nad nim dostaje „ticket 3.19: 1 for needsPerson without status”.
- **`_bmad-output/initiative-mediastation-mvp/deferred-work.md`:** wpis `### DW-NEW-3.19-1` na końcu (tekst w Design Notes), w formacie DW-440.

**Never:**
- Bez zmiany tego, co kroki robią i sprawdzają: te same działania, notatki, problemy i ich teksty, liczniki, linie `FAIL:` biegu, `VERDICT`, linia końcowa (`Get-PassLine`), kody 0, 1, 2. Bez zmiany ciał funkcji poza `Stop-CouldNotRun`, `Invoke-SelfTest` i `Invoke-RestoreRun` (w nim tylko linie z Boundaries); bez zmiany `Resolve-InjectHomeTargets`, `Measure-Press`, `Invoke-RestoreTarget`.
- Bez przenoszenia instrukcji między `try`, `catch` i `finally`, bez nowych `try` w biegu i bez zmiany kolejności przebiegów i celów.
- Bez zmiany `tools/MediaStation.Checks.psm1`, `tools/run-gates.ps1`, `tools/run-all-check-selftests.ps1`, `tools/run-check-selftests.ps1`, `tools/check-checks-module.ps1`, `tools/coverage-map.schema.md`, innych checków, `src/`, `web/`, `AGENTS.md`, architektury. Bez nowego `tools/check-*.ps1`, nowego kroku bramki i nowego testu xUnit.
- Bez `covered`, `gap`, `excluded` w nowych pozycjach. Bez `$ExcludedSteps`.
- Bez szwu `-Io` (DW-431), bez zamykania DW-429, DW-430, DW-431, DW-432, DW-433.
- Bez pól `tracker_id`/`remote` i narzędzi trackera.
- Bez żywego checku (bieg bez `-SelfTest` poza przypadkami `entry:`, które stają na braku `MediaStation.exe` albo na odmowie DW-75 przed czymkolwiek innym), aplikacji, Edge, Moonlighta, pulpitu i konta: live checks off.

## I/O & Edge-Case Matrix

**Reguła `Get-HomeStepResults`.** Tryb biegu: `restore` z `-Restore`, inaczej `s10`. Krok `<m>-<cel>` należy do trybu `<m>`. Właściciel problemu: tekst przed pierwszą spacją albo `:` (`^[^ :]+`) to `<cel>`, krok `<tryb biegu>-<cel>`; problem, który zaczyna się od `run aborted: ` (Ordinal), należy do każdego kroku z `-Begun`, którego nie ma w `-Ended`. Problem bez kroku z `-Steps` jako właściciela jest „bez kroku”. Dla kroku `s`, pierwsza pasująca:
1. `s` innego trybu → `NOT-APPLICABLE`.
2. `s` = `s10-shell-top`: `-SkipShellTop` → `NOT-APPLICABLE`. Inny `s`: cel poza `-Targets` i bez `-AllTargets` → `NOT-APPLICABLE needs-person`, gdy cel jest w `-NeedsPerson`, inaczej `NOT-APPLICABLE`.
3. `-CouldNotRun` → `COULD-NOT-RUN` z `-Reason` (pusty: bez powodu).
4. cel w `-NoHost` → `NOT-APPLICABLE no-hardware:moonlight-host`.
5. problem kroku `s` → `FAIL`; 6. jest problem bez kroku → `FAIL`; 7. `s` w `-Begun`, nie w `-Ended` → `FAIL`; 8. `s` w `-Ended` → `PASS`; 9. → `COULD-NOT-RUN` bez powodu.

**Przypadki `steps:`** (5.1 i pwsh; linie z `& { Write-HomeSteps -Facts $f -Ledger <nowy> } 6>&1`; lista oczekiwana z jawnych tablic testu `$s10Steps`, `$restoreSteps`; „S pełny” = 4 cele domyślne, `-Begun`/`-Ended` 5 kroków `s10-*`; „R pełny” = `-Restore`, 4 cele `edge, chrome, moonlight, desktop`, `-Begun`/`-Ended` 4 kroki `restore-*`; krok niewymieniony trybu biegu = `PASS`, drugiego trybu = `NOT-APPLICABLE`; inna lista albo problem `Get-StepLineProblems -Steps $Steps` = `CASE FAIL` z obiema listami):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `steps: the declared steps` | `$s10Steps + $restoreSteps` wobec `$Steps` | ta sama lista i kolejność (9) | `CASE FAIL` |
| `steps: a full S10 run` | S pełny | 5 × `PASS`, 4 × `NOT-APPLICABLE` | jw. |
| `steps: S10 presses that failed` | S pełny, `edge press 2: no action`, `shell-top press 1: browser window` | `s10-edge FAIL`, `s10-shell-top FAIL` | jw. |
| `steps: S10 stop of pass 2` | S pełny, `shell-top: no stop entry` | `s10-shell-top FAIL` | jw. |
| `steps: S10 injected over the default targets` | `-Targets shell-hung`, `-NeedsPerson edge, moonlight, desktop`, `-Begun`/`-Ended` `s10-shell-hung`, `s10-shell-top` | trzy `NOT-APPLICABLE needs-person`, reszta S `PASS` | jw. |
| `steps: S10 explicit targets` | `-Targets edge, desktop`, oba i `s10-shell-top` zaczęte i skończone | `s10-shell-hung`, `s10-moonlight NOT-APPLICABLE` | jw. |
| `steps: S10 without the shell-top pass` | S pełny bez `s10-shell-top`, `-SkipShellTop` | `s10-shell-top NOT-APPLICABLE` | jw. |
| `steps: S10 run aborted in edge` | `-Begun` `s10-shell-hung`, `s10-edge`, `-Ended` `s10-shell-hung`, `run aborted: x` | `s10-edge FAIL`; `s10-moonlight`, `s10-desktop`, `s10-shell-top COULD-NOT-RUN` | jw. |
| `steps: S10 run aborted in pass 2` | wszystkie 5 zaczęte, 4 `s10-*` celów skończone, `run aborted: MediaStation window did not appear within 30s in pass 2.` | `s10-shell-top FAIL` | jw. |
| `steps: S10 run aborted before the first press` | nic zaczęte, `run aborted: MediaStation.exe not found: x` | 5 × `FAIL` | jw. |
| `steps: S10 a problem of an unknown target` | `-Targets shell-hung, chrome`, zaczęte i skończone `s10-shell-hung`, `s10-chrome`, `s10-shell-top`, `chrome press 1: no target window` | `s10-shell-hung FAIL`, `s10-shell-top FAIL`, 3 cele `NOT-APPLICABLE` | jw. |
| `steps: S10 lock` | 4 cele, `-CouldNotRun`, `lock` | 5 × `COULD-NOT-RUN lock` | jw. |
| `steps: S10 lock injected over the default targets` | jak „injected”, `-CouldNotRun`, `lock` | `s10-shell-hung`, `s10-shell-top COULD-NOT-RUN lock`; 3 × `NOT-APPLICABLE needs-person` | jw. |
| `steps: S10 refused` | `-Targets edge`, `-CouldNotRun`, `''` | `s10-edge`, `s10-shell-top COULD-NOT-RUN`; inne S `NOT-APPLICABLE` | jw. |
| `steps: a full restore run` | R pełny | 4 × `PASS`, 5 × `NOT-APPLICABLE` | jw. |
| `steps: restore without a Moonlight host` | R pełny, `-NoHost moonlight` | `restore-moonlight NOT-APPLICABLE no-hardware:moonlight-host` | jw. |
| `steps: restore problems` | R pełny, `chrome press 2: target not minimized`, `edge host: no pageHello entry`, `desktop: 3/4` | `restore-chrome`, `restore-edge`, `restore-desktop FAIL` | jw. |
| `steps: restore target aborted` | R pełny, `moonlight: run aborted: x` | `restore-moonlight FAIL` | jw. |
| `steps: restore run aborted before the first target` | `-Restore`, 4 cele, nic zaczęte, `run aborted: MediaStation.exe not found: x` | 4 × `FAIL` | jw. |
| `steps: restore lock with the default targets` | `-Restore`, `-AllTargets`, `-Targets` puste, `-CouldNotRun`, `lock` | 4 × `COULD-NOT-RUN lock` | jw. |
| `steps: restore explicit targets` | `-Restore`, `-Targets edge`, zaczęty i skończony `restore-edge` | `restore-edge PASS`, 3 R `NOT-APPLICABLE` | jw. |

**Przypadki `wiring:`** (AST tego pliku; inny wynik `CASE FAIL` z tym, co znalazł):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `wiring: each step begins and ends` | pętla przebiegu 1, blok `if (-not $SkipShellTopPass)`, pętla `Invoke-RestoreRun` | instrukcje `$stepBegun`/`$stepEnded` dokładnie w miejscach z Boundaries (tekst instrukcji równy) i nigdzie indziej | `CASE FAIL` |
| `wiring: the facts of each Write-HomeSteps` | wywołania `Write-HomeSteps` i `Stop-CouldNotRun` | 3 wywołania `Write-HomeSteps` (pierwsza instrukcja `Stop-CouldNotRun`; najwyższy poziom po głównym `try`; `Invoke-RestoreRun` po pętli podsumowania, przed `if ($problems.Count -gt 0)`), klucze i teksty wyrażeń `-Facts` równe tym z Boundaries; 2 wywołania `Stop-CouldNotRun`: w `if ($lockReason)` z `-StepReason 'lock'`, odmowa bez `-StepReason` | jw. |

**Przypadki `entry:`** (prawdziwy bieg dziecka, 5.1 i pwsh; `steps=` to `<id>:<wynik>[:<powód>]` każdej linii `STEP`; zawsze `Get-StepLineProblems` pusta i wszystkie linie `STEP` przed pierwszą linią `FAIL: ` albo `VERDICT could not run: `):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `entry: S10 without MediaStation.exe` | bez parametrów trybu | kod 1; 5 S `FAIL`, 4 R `NOT-APPLICABLE` | `CASE FAIL` z wyjściem |
| `entry: S10 injected over the default targets without MediaStation.exe` | `-InjectHome` | kod 1; `s10-shell-hung`, `s10-shell-top FAIL`; `s10-edge`, `s10-moonlight`, `s10-desktop NOT-APPLICABLE needs-person`; 4 R `NOT-APPLICABLE` | jw. |
| `entry: restore without MediaStation.exe` | `-Restore` | kod 1; 4 R `FAIL`, 5 S `NOT-APPLICABLE` | jw. |
| `entry: injection over edge is refused` | `-InjectHome -Targets edge` | kod 2; `s10-edge`, `s10-shell-top COULD-NOT-RUN`; reszta `NOT-APPLICABLE`; potem `VERDICT could not run: -InjectHome over edge:` | jw. |

</intent-contract>

## Code Map

Numery linii na `7195b15`. Maszyna planu: ALDER (B760 Pro RS/D4, Windows 11 Home).

- `tools/check-home-s10.ps1` (1806 linii, bez BOM, CRLF, tylko ASCII): nagłówek 1–86 (`.DESCRIPTION` 7–47, akapit `-SelfTest` 43–47; `.NOTES` 49–76), `param` 87–106, `Import-Module` 109, `$script:TargetsBound` 111, `Stop-CouldNotRun` 130–137, podział `-Targets` 140; funkcje czyste 148–674 (`Test-Press` 608, `Resolve-InjectHomeTargets` 634–666: `Skipped` tylko bez `-Targets`, przy odmowie `Targets` bez zmian, `Get-PassLine` 668); `Invoke-SelfTest` 680–944 (`$expect` 754, 83 wywołania; 88 linii `SelfTest '...'`, nazwy unikalne); pomocniki żywe 950–1262 (`TargetWindow` 1096: nieznany cel → `Zero`, `Measure-Press` 1170); `-Restore`: `Invoke-RestoreTarget` 1339–1527 (łapie swoje wyjątki: problemy `<cel> press n: ...`, `<cel> host: ...`, `<cel>: run aborted: ...`), `Invoke-RestoreRun` 1529–1589 (domyślne cele `edge, chrome, moonlight, desktop`; `run aborted: ...`; pętla podsumowania dodaje `<cel>: x/y`; `Skipped` tylko Moonlight); wejście: `if ($SelfTest)` 1595, plan `-InjectHome` 1605–1607 (odmowa 1606), lock 1610–1611, `Add-Type` 1613–1642, `exit (Invoke-RestoreRun)` 1645, bieg S10 1648–1806 (`try` 1661, pętla przebiegu 1 1697–1711, `Note done` 1710, przebieg 2 1720–1770, `catch` 1772 `run aborted: ...`, `finally` 1775–1781, notatki 1783–1787, `FAIL:` i kod 1 1789–1803, `exit 0` 1806).
- `tools/MediaStation.Checks.psm1` -- tylko użycie: `Write-StepResult` 1601 (id `^[0-9A-Za-z][0-9A-Za-z-]*\z`; powód `no-hardware:<rodzaj>` albo z listy 1581), `Get-StepLineProblems` 1616, `Write-CaseResult` 1661.
- `tools/check-checks-module.ps1` 670–686 -- tylko odczyt: przypadek `home-s10-inject-refusal` liczy linie `-like 'VERDICT could not run: ...'`, więc linie `STEP` go nie zmieniają; `stop-functions`, `lock-required` czytają ciało `Stop-CouldNotRun` (`exit 2` zostaje).
- `tools/check-audio-tiles.ps1` 474–508, 740–790 i `tools/check-osk-netflix.ps1` (`Get-OskStepResults`, `Write-OskSteps`) -- wzory; `tools/check-run-entries.ps1` (przypadki `osk-steps/wiring:`, `entry/`) -- wzór AST i biegu dziecka.
- `tools/coverage-map.json` (1602 linie) -- 258 pozycji, `MAP covered=2 live-only=225 gap=31`; 9 nowych na końcu `items`. Pozycje z `needsPerson` dziś: `check-browserhost-cdp-reset#3`, `check-netflix-preflight#sound`.
- `tools/test-coverage-map.ps1` -- przypadki 520–600 (`needs-person-not-true` 535, `needs-person-string` 564, `needs-person-true` 565, reguła `the item has no status` 103); `SELFTEST PASS: 86 cases`. `-SelfTest` biegnie w `CoverageMapTestScriptTests` (krok `dotnet-test`), `MinimumCases = 86` (linia 21).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (4761 linii, LF) -- wpis na końcu, po DW-440.

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-home-s10.ps1` -- `$Steps`, ledger, `$stepBegun`/`$stepEnded`, `Get-HomeStepResults`, `Write-HomeSteps`, `Stop-CouldNotRun -StepReason`, linie faktów w obu przebiegach i w `Invoke-RestoreRun`, dwa wywołania `Write-HomeSteps`, nagłówek -- protokół kroków (AD-22).
- [x] `tools/check-home-s10.ps1` (`Invoke-SelfTest`) -- `Write-CaseResult` dla 89 dzisiejszych przypadków, 21 `steps:`, 2 `wiring:`, 4 `entry:` z I/O Matrix -- jedna linia `STEP` na krok na fałszywych faktach i w prawdziwym biegu do pierwszej odmowy.
- [x] `tools/coverage-map.json` -- 9 pozycji z Design Notes -- bijekcja kroków (R1), `needsPerson`.
- [x] `tools/test-coverage-map.ps1`, `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs` -- przypadek `needs-person-without-status`, `MinimumCases` 87 -- verify ticketu.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- `DW-NEW-3.19-1` -- trzy wartości `run` jednego checku.
- [x] Ten plan -- liczby „po”, zapis poleceń i bramki -- dowód.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when `tools/check-home-s10.ps1 -SelfTest` biegnie w 5.1 i w pwsh, then exit 0, 116 linii `CASE PASS`, 0 `CASE FAIL`, 0 `CASE SKIP`, każda nazwa raz, 0 linii `STEP`, 0 linii `SelfTest '`, wśród nich 21 `steps: `, 2 `wiring: `, 4 `entry: `, ostatnia linia `Self-test passed.`.
- Given kopia `tools/` w folderze tymczasowym, when biegnie `check-home-s10.ps1 -SelfTest` kopii w pwsh z jedną mutacją naraz, then: bez `[void]$stepEnded.Add('s10-shell-top')` → `CASE FAIL wiring: each step begins and ends`; bez klucza `NeedsPerson` w wywołaniu `Write-HomeSteps` najwyższego poziomu → `CASE FAIL wiring: the facts of each Write-HomeSteps`; bez `-StepReason 'lock'` przy locku → ten sam przypadek; bez `Write-StepResult -Id 'restore-chrome'` w `Write-HomeSteps` → `CASE FAIL` przypadków `steps:` i 4 `entry:`; każda mutacja exit 1, przy trzech pierwszych żaden inny `CASE FAIL`; kopia bez mutacji exit 0; folder usunięty.
- Given ta sama gałąź, when biegnie `3.11-ast-steps.ps1` na `tools/check-home-s10.ps1` w pwsh i w 5.1, then `declarations=1`, 9 kroków jak w Boundaries, `missing=[]`, `ASTSTEPS PASS`; z `-Replace "Write-StepResult -Id 'restore-chrome'" -With "Write-StepResult -Id 'x'"` `missing=[restore-chrome]`, exit 1.
- Given ta sama gałąź, when `tools/check-checks-module.ps1 -NoDesktop` biegnie w pwsh i w 5.1, then exit 0, `All module cases passed.`, `home-s10-inject-refusal`, `stop-functions`, `lock-required` zielone.
- Given inwentarz `3.18-merge-gate\inventory`, when `tools/test-coverage-map.ps1` biegnie na mapie repo w 5.1 i w pwsh, then exit 0, `MAP covered=2 live-only=234 gap=31`, `MAPTEST PASS`; kopia bez `check-home-s10#s10-edge` i kopia z dodatkową `check-home-s10#s10-chrome` dają exit 1 i jedną linię `FAIL` z tym id; kopia bez zmian exit 0.
- Given ta sama gałąź, when `tools/test-coverage-map.ps1 -SelfTest` biegnie w 5.1 i w pwsh, then `SELFTEST PASS: 87 cases`, w tym `PASS needs-person-without-status`, `needs-person-not-true`, `needs-person-string`, `needs-person-true`.
- Given ta sama gałąź, when sprawdzić bajty zmienionych plików, then `.ps1`, `.cs` i mapa bez BOM, CRLF, tylko ASCII; `deferred-work.md` LF; when `git diff 7195b150025ec18effb0d1414c90fe44b1946272 --stat`, then zmienione są tylko pliki z Tasks i ten plan.
- Given ta sama gałąź, when jednorazowy skrypt AST porównuje funkcje `check-home-s10.ps1` z `7195b15`, then ciała wszystkich dzisiejszych funkcji poza `Stop-CouldNotRun`, `Invoke-SelfTest` i `Invoke-RestoreRun` są te same; w `Invoke-RestoreRun` `git diff -U0` nie usuwa żadnej linii i dodaje tylko linie z Boundaries; w `Stop-CouldNotRun` usunięta jest tylko linia `param`; na najwyższym poziomie usunięte są tylko linia wywołania przy locku (1611) i zmienione linie nagłówka.
- Given ta sama gałąź po ostatnim commicie kodu, when bramka biegnie raz ze świeżym `-Ref` (z PowerShell, nie z Bash), then `GATE PASS`, kroki `selftests` i `coverage-map` `PASS`, `RUNNER selftest failed=0 skipped=0` i `passed` większe o 232 od `3.18-merge-gate.log` (4888; 116 × 2 edycje), `RUNNER check passed` bez zmiany (1346), `DOTNET passed=6162` (bez zmiany liczby testów), `cases.jsonl` ma 232 wiersze `runner=selftest`, `check=check-home-s10`, `MAP covered=2 live-only=234 gap=31`. `FAIL gate-mutex` to could-not-run: nowy `-Ref` i jeszcze jeden bieg. Gdy `master` zmienił inne liczby, plan zapisuje różnicę z powodem.
- Given biegi z AC 1, when porównać czas z biegami planu (0,8 s i 0,9 s), then wzrost (4 biegi dziecka z `Add-Type`) jest zapisany; ponad 30 s na edycję dev zapisuje dla Epic Leada (nie porażka ticketu).

## Implementation Notes

Etap dev (bmad-build-auto, `3.19 full`), 2026-12-05, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `7195b150025ec18effb0d1414c90fe44b1946272`. Commit kodu: `d9655a80fae0a4079a711a882d0c09c23805e1b3` (jeden commit, bez poprawek po review).

- `tools/check-home-s10.ps1`: `$Steps` (9 kroków), `$stepLedger`, `$stepBegun`, `$stepEnded`; `Get-HomeStepResults` (reguła z I/O Matrix) i `Write-HomeSteps` (9 jawnych `Write-StepResult`); `Stop-CouldNotRun -StepReason`; instrukcje `$stepBegun`/`$stepEnded` w pętli przebiegu 1, w bloku przebiegu 2 i w pętli `Invoke-RestoreRun`; trzy wywołania `Write-HomeSteps` (pierwsza instrukcja `Stop-CouldNotRun`, po `finally` biegu S10, po pętli podsumowania `-Restore`); nagłówek (`-SelfTest` i akapit „Steps (AD-22)”). `Invoke-SelfTest` na `Write-CaseResult` z `$caseLedger`: 89 dzisiejszych przypadków (`fixture`, 4 okna, `browser window`, 83 `& $expect`) plus 21 `steps:`, 2 `wiring:`, 4 `entry:` = 116.
- Ciała funkcji poza `Stop-CouldNotRun`, `Invoke-SelfTest` i `Invoke-RestoreRun` bez zmian (skrypt AST, `3.19-dev-bodies.log`). W `Invoke-RestoreRun` żadna linia nie jest usunięta. W `Stop-CouldNotRun` usunięta jest tylko linia `param`; na najwyższym poziomie tylko linia wywołania przy locku.
- `tools/coverage-map.json`: 9 pozycji `live-only` (3 z `needsPerson`), teksty z Design Notes. `tools/test-coverage-map.ps1`: przypadek `needs-person-without-status`. `CoverageMapTestScriptTests.cs`: `MinimumCases` 87. `deferred-work.md`: `DW-NEW-3.19-1` (znacznik zostaje, decyzja Ticket Leada).
- Decyzje dev: (1) Przypadek `wiring: the facts of each Write-HomeSteps` pomija wywołania `Write-HomeSteps` w `Invoke-SelfTest` (przypadki `steps:` wołają tę funkcję na fałszywych faktach); inaczej liczyłby 4 wywołania. (2) Ścieżka biegu dziecka ma `-LogsDir`, `-Out` i `-MediaStation <brak>` w folderze tymczasowym, `LOCALAPPDATA` na ten folder (przywrócone w `finally`, folder usunięty). (3) `$expect` zachowuje porównanie `-ne` z dzisiejszego kodu (`-not ($Actual -ne $Expected)`).
- Odchylenie od AC 2 (zapis dla Ticket Leada): usunięcie klucza `NeedsPerson` z wywołania `Write-HomeSteps` najwyższego poziomu daje `CASE FAIL wiring: the facts of each Write-HomeSteps` i też `CASE FAIL entry: S10 injected over the default targets without MediaStation.exe`, bo ten bieg dziecka przechodzi przez to wywołanie i traci powód `needs-person`. AC mówi „żaden inny CASE FAIL”. Tej drugiej czerwieni nie da się uniknąć bez osłabienia przypadku `entry:`; przypadek `wiring:` jest czerwony sam, jak AC chce. Mutacje `[void]$stepEnded.Add('s10-shell-top')` i `-StepReason 'lock'` dają dokładnie jeden `CASE FAIL`.

## Plan Change Log

## Review Triage Log

### 2026-12-05 — Review pass
- verdicts: 24 findings — high 0, medium 2, low 12, false 10, maybe-false 0
- findings:
  - `[low]` `[reject]` blind-hunter: `needs-person-without-status` duplicates the rule of `no-status` — the contract orders this case (ticket verify: an item with the field has a status); the fix would edit the plan; harm is none, the case only adds coverage.
  - `[low]` `[reject]` blind-hunter: the header does not name the rule that a problem with no owner step turns each applicable step to FAIL — real but cosmetic; a header-only commit would move the code commit that the gate ran on; the rule is in the comment of `Get-HomeStepResults` and in three `steps:` cases.
  - `[low]` `[reject]` blind-hunter: the owner of a problem comes from free text (`^[^ :]+`) — the rule is the contract's (I/O Matrix); every real problem text of the check starts with the target; no new complexity is worth it.
  - `[false]` `[reject]` blind-hunter: `Write-HomeSteps` repeats the nine ids by hand — the contract orders nine explicit calls with constant ids (`3.11-ast-steps.ps1` reads them from the AST; a loop would give `missing=[...]`).
  - `[low]` `[reject]` blind-hunter: the `wiring:` cases are change detectors — the contract orders them (text of the statements and of the facts); that is their job.
  - `[low]` `[reject]` blind-hunter: `entry:` children have no timeout — a child cannot pass the exe check (`missing\MediaStation.exe` in a new temp folder) and the lock folder is empty, so no wait is reachable; the C# test and the gate keep their own limits.
  - `[low]` `[reject]` blind-hunter: the self-test lost the `SelfTest '<name>': ...` diagnostic lines and uses double negation — the contract removes those lines; `-not (... -ne ...)` keeps the old `-ne` semantics on purpose.
  - `[low]` `[reject]` blind-hunter: no floor for the case count of `check-home-s10` — the contract forbids a new xUnit test; the gate pins the count (AC 9: `RUNNER selftest passed` +232) in this plan.
  - `[low]` `[reject]` blind-hunter: `DW-NEW-3.19-1` keeps a placeholder and is rated low — the placeholder is the Ticket Lead's decision (brief); severity follows DW-436.
  - `[low]` `[reject]` blind-hunter: the map `reason` texts of the `s10-*` items do not name the other mode — the texts are fixed by Design Notes; the DW entry names the three `run` values.
  - `[false]` `[reject]` blind-hunter: duplicates in `$Targets` give different `Begun` and `Ended` collections — the rule only asks whether a step is in each list, so a duplicate changes no result.
  - `[false]` `[reject]` edge-case-hunter: an unowned problem makes steps that never ran FAIL — this is the rule 6 of the contract (3.16: an unknown problem does not disappear); the I/O Matrix rows "run aborted before the first press" expect 5 × FAIL.
  - `[false]` `[reject]` edge-case-hunter: an explicit target with no step could pass with no STEP line — a target outside `$Steps` has no window (`TargetWindow` gives `Zero`), so its presses fail with `no target window` and the problem turns the steps to FAIL (case `S10 a problem of an unknown target`).
  - `[false]` `[reject]` edge-case-hunter: `Write-StepResult` may throw on a duplicate id or a bad field — the ids are constants, the results and reasons come from a closed set, and each path calls `Write-HomeSteps` once (DW-431 shape).
  - `[false]` `[reject]` edge-case-hunter: `NoHost` is always labelled `moonlight-host` — only `Get-RestoreSkipReason` fills `Skipped`, and only for Moonlight; the contract names the reason.
  - `[low]` `[reject]` edge-case-hunter: `needs-person-without-status` duplicates `no-status` — same as the first finding.
  - `[false]` `[reject]` edge-case-hunter: `Get-HomeStepResults` has its own `$Steps` parameter, which shadows the script variable — the contract lists the `-Steps` parameter; the function never reads the script variable.
  - `[medium]` `[defer]` verification-gap: no test runs the real `-Restore` path to its end, so `NoHost` and the restore end are pinned by text only — real (a rename of `Skipped` would print `restore-moonlight PASS`), but the contract fixes four `entry:` cases and 116 cases and keeps DW-431 open; a case needs a machine with no running MediaStation process. Entered in `deferred`.
  - `[low]` `[reject]` verification-gap: `needs-person-without-status` duplicates `no-status` — same as the first finding.
  - `[low]` `[reject]` verification-gap: no count floor for the self-test of `check-home-s10` — same as the blind-hunter finding.
  - `[medium]` `[defer]` intent-alignment: the tests exercise the pure function, the AST text and the first exits, not a completed run — same root cause as the verification-gap finding; entered in `deferred` once.
  - `[false]` `[reject]` intent-alignment: the `-InjectHome` refusal now prints STEP lines before `VERDICT`, and its consumer `home-s10-inject-refusal` may break — the case is green (`3.19-dev-test-3.log`, `3.19-dev-test-4.log`).
  - `[false]` `[reject]` intent-alignment: `MinimumCases` counts the cases of the map test, not those of `check-home-s10` — correct and by the contract (the verify of the ticket is about the map test).
  - `[false]` `[reject]` intent-alignment: the map `run` values and the DW entry carry the three-run shape — as designed; the DW entry records it.

## Design Notes

**Decyzje (2026-12-05 (auto), Plan 3.19, ran on ALDER):**
- **Kroki to przebiegi i cele z nagłówka.** Check nie numeruje kroków; nagłówek opisuje przebieg 1 (cele `-Targets` po kolei, wspólne naciśnięcia), przebieg 2 (shell na wierzchu, zamknięcie z `stop {exitCode: 0}`) i przebieg `-Restore` (cel po celu). Krok = tryb i cel (`s10-<cel>`, `restore-<cel>`): to jedyna granica, na której check już dziś zbiera wynik (problemy z prefiksem celu, notatka `<cel>: done`, element `$summary`). Przygotowanie przebiegu 1 (Edge `about:blank`, start z `MEDIASTATION_DEBUG_HANG_UI`, wpis `debugHangUi`) nie jest osobnym krokiem: jego błąd to `run aborted` przed pierwszym krokiem, więc każdy krok trybu ma `FAIL` (reguła 6; nieznany problem nie znika, 3.16). Odrzucone: krok `all` (AD-22 dopuszcza go tylko dla checku bez osobnych kroków w wyniku) i krok `setup` (nowy krok).
- **`needs-person`.** Home nad obcym oknem (Edge, Moonlight, pulpit) daje akcję tylko z pilota (bramka AD-8, DW-75): wstrzyknięty Home klawiatury jej nie da. Z `-InjectHome` bez `-Targets` check pomija te cele (`Skipped`), a ich kroki mają `NOT-APPLICABLE needs-person` (AD-22: pozycja `needsPerson` dostaje `not-applicable` z powodem `needs-person`, sprawdza ją L8). W biegu z człowiekiem (bez `-InjectHome`) te kroki mają `PASS`/`FAIL` z pomiaru, bo człowiek naciska. `s10-shell-hung` i `s10-shell-top` biegną bez człowieka z `-InjectHome` (`run` tych pozycji), więc nie mają `needsPerson`. Odmowa DW-75 (jawne `-Targets` z obcym celem) to `COULD-NOT-RUN` bez powodu dla celów z `-Targets`: bieg w ogóle nie ruszył, a reguła nie powtarza listy obcych celów `Resolve-InjectHomeTargets`.
- **Fakty.** Nowe są tylko `$stepBegun` i `$stepEnded` (gdzie bieg stanął); resztę check już ma. `run aborted` w biegu S10 i w `Invoke-RestoreRun` nie ma prefiksu celu, więc należy do kroku, który się zaczął i nie skończył (jak `$script:stoppedIn` w 3.18); następne kroki są `COULD-NOT-RUN`. `-AllTargets` zastępuje drugą kopię domyślnej listy `-Restore` przy locku (lista zostaje tylko w `Invoke-RestoreRun`).
- **Moonlight `n/a` w `-Restore`** (brak klienta, hosta albo portu Sunshine) to `NOT-APPLICABLE no-hardware:moonlight-host` (rodzaj jak w `check-audio-tiles`). Brak okna Moonlight w przebiegu 1 zostaje `FAIL` (`no target window`), jak dziś.
- **Linie `STEP` w biegu S10 i `-Restore` stoją przed liniami `FAIL:` i notatką końcową** (wzór `check-audio-tiles`); idą tylko na konsolę (`Write-Host`), nie do pliku `-Out`, jak w innych checkach.
- **Przypadki `entry:` jako tani szew.** Bieg do braku `MediaStation.exe` przechodzi przez `Add-Type` i prawdziwe wywołania `Write-HomeSteps` obu trybów i `Stop-CouldNotRun` (odmowa) bez aplikacji, okna i locka; `LOCALAPPDATA` w folderze tymczasowym chroni prawdziwy `apps.json` (`Restore-AppsJson` w `finally`) i `foreground.lock`. Ścieżki PASS, FAIL po naciśnięciu, `run aborted` w kroku, lock i `n/a` biegną tylko w `Get-HomeStepResults` na fałszywych faktach; okablowanie pilnują dwa przypadki `wiring:` (DW-431 zostaje otwarty). Koszt: 4 biegi dziecka na edycję (start, moduł, `Add-Type`), szacunek 10–20 s na edycję w kroku `selftests`; nowego kroku bramki nie ma.
- **Self-test na `Write-CaseResult`:** nazwy przypadków to dzisiejsze nazwy z `SelfTest '<nazwa>'`; `fixture` staje się przypadkiem, żeby błąd fikstury miał linię `CASE FAIL`. Warunki przypadków bez zmian.
- **Status pozycji** (reguła 3.8–3.18): `covered` tylko przy teście bez pulpitu, który sprawdza całą obserwację kroku; tu żaden. Każdy krok obserwuje prawdziwy Home nad prawdziwym oknem (zawieszony shell, Edge, Moonlight, pulpit), foreground i log prawdziwej aplikacji. Wszystkie 9 to `live-only`.
- **Test mapy i `needsPerson`:** reguły „tylko `true`” pilnują już `needs-person-not-true`, `needs-person-string`, `needs-person-true`; brakuje przypadku, że pozycja z `needsPerson` bez `status` pada. `MinimumCases` rośnie, żeby nikt nie usunął przypadku bez czerwieni.

**`DW-NEW-3.19-1`** (tekst wpisu, po polsku, format DW-440):
- nagłówek: `### DW-NEW-3.19-1: `check-home-s10.ps1` ma trzy wartości `run` w mapie: żywy bieg uruchomi go trzy razy albo zostawi kroki jako `NOT-APPLICABLE`.`
- `origin: 3.19 (kroki i mapa: check-home-s10), 2026-12-05 (auto), Plan 3.19; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)`
- `location: `tools/check-home-s10.ps1` (`-InjectHome`, `-Restore`), `tools/coverage-map.json` (pozycje `check-home-s10#*`)`
- `source_spec:` ten plan (`## Design Notes`)
- `severity: low`
- `reason:` AD-22 każe uruchomić każdy check najwyżej raz na bieg. Ten check ma trzy biegi: `-InjectHome` (`s10-shell-hung`, `s10-shell-top` bez człowieka; obce cele `NOT-APPLICABLE needs-person`), bez parametru (człowiek naciska Home po każdym sygnale; bez człowieka każde naciśnięcie czeka `-PressTimeoutSeconds` i daje FAIL `no action`) i `-Restore` (4 kroki `restore-*`). Skrypt żywego biegu musi wybrać `-InjectHome` i `-Restore` i nie może uruchomić biegu bez parametru bez człowieka; bieg z człowiekiem należy do L8. Ten sam kształt co DW-436.
- `owner: epic-zywy-bieg-raz-na-epike (skrypt żywego biegu)`
- `status: open`

**Pozycje mapy** (`status` `live-only`; `reason` dokładnie ten tekst, ASCII; `run` w kolumnie; `needsPerson: true` tam, gdzie zaznaczone):

| id | `run` | `needsPerson` | `reason` |
|---|---|---|---|
| `check-home-s10#s10-shell-hung` | `tools/check-home-s10.ps1 -InjectHome` | - | Home over the real shell window of the real app while its UI thread hangs (MEDIASTATION_DEBUG_HANG_UI): one action home in the log of a real run, no new browser window and the window in the foreground; the self-test scores the fixture log and fake windows only |
| `check-home-s10#s10-edge` | `tools/check-home-s10.ps1` | true | Home from the remote over a real Edge window while the shell hangs: one action home and no new browser window; a person presses it, because the AD-8 gate drops an injected keyboard Home over a foreign window (DW-75) |
| `check-home-s10#s10-moonlight` | `tools/check-home-s10.ps1` | true | Home from the remote over the real Moonlight client that a person opened borderless, while the shell hangs: one action home and no new browser window; Moonlight, and a person presses it (DW-75) |
| `check-home-s10#s10-desktop` | `tools/check-home-s10.ps1` | true | Home from the remote over the real desktop after MinimizeAll, while the shell hangs: one action home and no new browser window; a person presses it (DW-75) |
| `check-home-s10#s10-shell-top` | `tools/check-home-s10.ps1 -InjectHome` | - | Home over the real shell on top, not hung: one action home for each press, then the real app closes with stop exitCode 0; the self-test scores the fixture log only |
| `check-home-s10#restore-edge` | `tools/check-home-s10.ps1 -Restore` | - | OK on a real web tile opens Edge through BrowserHost, then Home: the shell in the foreground, the real Edge window minimized and visible, no new browser window and the host entries in the log of a real run; the self-test checks the verdict and host rules on fake states only |
| `check-home-s10#restore-chrome` | `tools/check-home-s10.ps1 -Restore` | - | OK on a real web tile opens Chrome through BrowserHost, then Home: the shell in the foreground, the real Chrome window minimized and visible, no new browser window and the host entries in the log of a real run; the self-test checks the verdict and host rules on fake states only |
| `check-home-s10#restore-moonlight` | `tools/check-home-s10.ps1 -Restore` | - | OK on a real Moonlight tile starts the client through MoonlightHost to a reachable Sunshine host, then Home: the shell in the foreground and the client window minimized and visible; Moonlight, no test starts the client |
| `check-home-s10#restore-desktop` | `tools/check-home-s10.ps1 -Restore` | - | the real app window and the desktop minimized after OK on a real web tile, then Home: the shell in the foreground and no new browser window; no test reads the real foreground |

Razem 9 `live-only`, 3 z `needsPerson`. Mapa po zmianie: 267 pozycji, `MAP covered=2 live-only=234 gap=31`.

**Kody wyjścia i kryteria PASS, przed i po:** 0, 1, 2 i ich kryteria bez zmian w obu trybach i przy odmowie; nowe są tylko linie `STEP` (9), które kodu nie zmieniają.

**Liczby kroków i przypadków** (przed: biegi planu na `7195b15`; „po” wypełnia dev):

| Co | Przed | Po (plan) |
|---|---|---|
| kroki `check-home-s10` | 0 (bez `$Steps`, bez `$ExcludedSteps`) | 9 (S10 5, `-Restore` 4); zmierzone: 9 |
| `-SelfTest` (5.1 i 7) | 88 linii `SelfTest '...'` (unikalne), 0 `CASE`, 0 `STEP`, `Self-test passed.`; 0,77 s i 0,88 s | 116 `CASE PASS` (89 dzisiejszych + 21 + 2 + 4), `Self-test passed.`; zmierzone: 116 `CASE PASS` w 5.1 i w pwsh, 0 `CASE FAIL`, 0 `STEP`, 0 `SelfTest '`, 3,57 s i 3,90 s |
| test mapy `-SelfTest` | `SELFTEST PASS: 86 cases` | `SELFTEST PASS: 87 cases`; zmierzone: 87 w 5.1 i w pwsh |
| mapa | 258 pozycji, `MAP covered=2 live-only=225 gap=31` | 267, `MAP covered=2 live-only=234 gap=31`; zmierzone: tak |
| bramka | `RUNNER selftest passed=4888`, `RUNNER check passed=1346 skipped=30`, `DOTNET passed=6162` (`3.18-merge-gate.log`) | selftest +232, check i dotnet bez zmiany; zmierzone: `selftest passed=5120` (+232), `check passed=1346 skipped=30`, `DOTNET passed=6162` |

## Verification

Verification stage: off (`verification stage off`). Live checks: off.

**Commands:** (każde z kodem wyjścia i commitem w planie; logi w `%TEMP%\mediastation-briefs\`; pełne wyjście każdego biegu testów do `3.19-dev-test-<k>.log`, każdy czerwony test w planie; wzór pomiaru `%TEMP%\mediastation-briefs\3.17-plan-baseline.ps1 -Exe <edycja> -Log <log> -Script <skrypt> -Extra <argumenty>`)
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-home-s10.ps1 -SelfTest` i to samo w `pwsh` -- expected: AC 1 (liczyć `CASE PASS`, `CASE FAIL`, `CASE SKIP`, `STEP `, `SelfTest '`, `steps: `, `wiring: `, `entry: `, powtórzone nazwy; czas).
- Jednorazowy skrypt mutacji (`%TEMP%\mediastation-briefs\3.19-wiring.ps1`, log `3.19-dev-wiring.log`): kopiuje `tools/` do folderu tymczasowego, robi mutacje z AC 2 po jednej, uruchamia `check-home-s10.ps1 -SelfTest` kopii w `pwsh`, usuwa folder -- expected: AC 2.
- `pwsh -NoProfile -File $env:TEMP\mediastation-briefs\3.11-ast-steps.ps1 -Files tools/check-home-s10.ps1`, to samo w `powershell -NoProfile -ExecutionPolicy Bypass`, i przypadek ujemny z `-Replace` -- expected: AC 3.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` (z powłoki, która nie przekazuje `PSModulePath` pwsh do 5.1; uwaga 3.14) -- expected: AC 4.
- `tools/test-coverage-map.ps1 -InventoryDir $env:TEMP\mediastation-briefs\3.18-merge-gate\inventory` w 5.1 i w `pwsh`, i kopie mapy (wzór `%TEMP%\mediastation-briefs\3.18-map-neg.ps1` z id `check-home-s10#s10-edge` i `check-home-s10#s10-chrome`; folder w `%TEMP%` usunięty; log `3.19-dev-map-neg.log`) -- expected: AC 5.
- `tools/test-coverage-map.ps1 -SelfTest` w 5.1 i w `pwsh` -- expected: AC 6.
- Bajty i zakres: `uv run --no-project python %TEMP%\mediastation-briefs\3.18-bytes.py <pliki>`; `git diff 7195b150025ec18effb0d1414c90fe44b1946272 --stat`; jednorazowy skrypt AST (wzór `3.18-bodies.ps1`, log `3.19-dev-bodies.log`) -- expected: AC 7 i AC 8.
- Bramka raz, po ostatnim commicie kodu, z PowerShell: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.19-dev-1 *> $env:TEMP\mediastation-briefs\3.19-dev-test-<k>.log` (folder `3.19-dev-1-gate` nie istnieje przed biegiem, DW-421; przy `FAIL gate-mutex` albo istniejącym folderze następny numer `-Ref`) -- expected: AC 9. Krok `dotnet-test` bramki to `dotnet test --filter "Category!=Desktop"` całego rozwiązania raz (w nim `CoverageMapTestScriptTests` z `MinimumCases` 87); osobnego `dotnet test` dev nie uruchamia.

**Live (not-applicable: live checks off):**
- Żywy bieg `-InjectHome` (9 linii `STEP` przed notatką końcową; `s10-shell-hung`, `s10-shell-top` `PASS`, trzy obce cele `NOT-APPLICABLE needs-person`, 4 kroki `restore-*` `NOT-APPLICABLE`; kod 0): `not-applicable`, powód `live checks off`.
- Żywy bieg z człowiekiem (bez parametru; Home z pilota nad obcymi oknami, 5 kroków `s10-*` `PASS`) -- należy do L8 (pozycje `needsPerson`): `not-applicable`, powód `live checks off`.
- Żywy bieg `-Restore` (4 kroki `restore-*` `PASS`, `restore-moonlight` `NOT-APPLICABLE no-hardware:moonlight-host` bez hosta): `not-applicable`, powód `live checks off`.
- Żywy bieg przy zajętym `foreground.lock` (kroki trybu `COULD-NOT-RUN lock`, kod 2) i z przerwaniem w kroku (krok `FAIL`, następne `COULD-NOT-RUN`): `not-applicable`, powód `live checks off`.

**Record of the runs (plan stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, na `7195b150025ec18effb0d1414c90fe44b1946272`):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor 7195b150025ec18effb0d1414c90fe44b1946272 HEAD` | 0 | worktree na bazie (`HEAD` = baza); drzewo czyste po `git add --refresh -- .` |
| `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` | 0 | `ALDER`, `B760 Pro RS/D4`, `B760 Pro RS/D4` |
| `pwsh -NoProfile -File 3.17-plan-baseline.ps1 -Exe powershell -Log 3.19-plan-test-1.log -Script tools/check-home-s10.ps1 -Extra -SelfTest` (`3.19-plan-test-1.log`) | 0 | 90 linii: `fixture: 10 lines, 10 run entries, 6 action home`, 88 linii `SelfTest '...'` (88 unikalnych nazw), `Self-test passed.`; 0 `CASE`, 0 `STEP`; 0,77 s; czerwonych brak |
| to samo z `-Exe pwsh` (`3.19-plan-test-2.log`) | 0 | jw., 0,88 s; czerwonych brak |
| `pwsh -NoProfile -File tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.18-merge-gate\inventory` (`3.19-plan-test-3.log`) | 0 | `MAP covered=2 live-only=225 gap=31`, `MAPTEST PASS`, 4,2 s |
| to samo w `powershell -NoProfile -ExecutionPolicy Bypass` (`3.19-plan-test-4.log`) | 0 | jw., 5,0 s |
| `pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest` (`3.19-plan-test-5.log`) | 0 | `SELFTEST PASS: 86 cases`, 23,6 s; czerwonych brak |
| to samo w `powershell -NoProfile -ExecutionPolicy Bypass` (`3.19-plan-test-6.log`) | 0 | `SELFTEST PASS: 86 cases`, 29,5 s; czerwonych brak |
| `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.11-ast-steps.ps1 -Files tools/check-home-s10.ps1` | 1 | `declarations=0` (stan przed zmianą), `ASTSTEPS FAIL: 1 file(s)` |
| `git grep -n -i ExcludedSteps -- tools/check-home-s10.ps1`; `git grep -n -i '\$steps\b' -- tools/check-home-s10.ps1` | 1, 1 | 0 trafień (check nie ma `$ExcludedSteps` ani zmiennej `$steps`) |
| `uv run --no-project python 3.18-bytes.py` na czterech plikach | 0 | check 1806/1806 CRLF, `test-coverage-map.ps1` 696/696, mapa 1602/1602: bez BOM, tylko ASCII; `deferred-work.md` LF (0 `\r\n`) |
| `grep -E "^(GATE|RUNNER|DOTNET|MAP|PASS selftests|PASS coverage-map)" 3.18-merge-gate.log` | 0 | baza bramki: `GATE PASS`, `selftests` 465,1 s, `coverage-map` 4,4 s, `DOTNET passed=6162`, `RUNNER selftest passed=4888`, `RUNNER check passed=1346 skipped=30`, `MAP covered=2 live-only=225 gap=31` |

Etap planu nie uruchomił `dotnet test`, bramki ani żadnego checku poza `-SelfTest` i testem mapy.

**Record of the runs (dev stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home; kod na `d9655a80fae0a4079a711a882d0c09c23805e1b3`; logi w `%TEMP%\mediastation-briefs\`, bez czerwonych testów):**

| Polecenie (jak uruchomione) | Exit | Commit | Wynik |
|---|---|---|---|
| `pwsh -NoProfile -File 3.19-run.ps1 -Exe powershell -Log 3.19-dev-test-1.log -Script tools/check-home-s10.ps1 -Extra -SelfTest` | 0 | `d9655a8` | AC 1: 116 `CASE PASS` (21 `steps:`, 2 `wiring:`, 4 `entry:`), 0 `CASE FAIL`, 0 `CASE SKIP`, 0 `STEP`, 0 `SelfTest '`, 0 powtórzonych nazw, ostatnia linia `Self-test passed.`; 3,57 s (przed 0,77 s) |
| to samo z `-Exe pwsh` (`3.19-dev-test-2.log`) | 0 | `d9655a8` | jw.; 3,90 s (przed 0,88 s). Wzrost 2,8 s i 3,0 s na edycję (4 biegi dziecka): poniżej 30 s |
| `pwsh -NoProfile -File 3.19-wiring.ps1` (`3.19-dev-wiring.log`) | 0 | `d9655a8` | AC 2: bez `[void]$stepEnded.Add('s10-shell-top')` exit 1, jedyny `CASE FAIL wiring: each step begins and ends`; bez `-StepReason 'lock'` exit 1, jedyny `CASE FAIL wiring: the facts of each Write-HomeSteps`; bez klucza `NeedsPerson` exit 1, `CASE FAIL wiring: the facts of each Write-HomeSteps` i `CASE FAIL entry: S10 injected over the default targets without MediaStation.exe` (odchylenie, patrz Implementation Notes); bez `Write-StepResult -Id 'restore-chrome'` exit 1, 20 `CASE FAIL steps:` i 4 `CASE FAIL entry:`; kopia bez mutacji exit 0; folder usunięty |
| `3.11-ast-steps.ps1 -Files tools/check-home-s10.ps1` w `pwsh` i w `powershell`, i z `-Replace "Write-StepResult -Id 'restore-chrome'" -With "Write-StepResult -Id 'x'"` w obu (`3.19-dev-ast.log`) | 0, 0, 1, 1 | `d9655a8` | AC 3: `declarations=1`, 9 kroków, `missing=[]`, `ASTSTEPS PASS`; z zamianą `missing=[restore-chrome]`, `ASTSTEPS FAIL` |
| `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` (`3.19-dev-test-3.log`) | 0 | `d9655a8` | AC 4: `All module cases passed.`; `home-s10-inject-refusal`, `stop-functions`, `lock-required` `CASE PASS` |
| to samo w `powershell -NoProfile -ExecutionPolicy Bypass`, z powłoki Bash (`3.19-dev-test-4.log`) | 0 | `d9655a8` | jw. |
| `pwsh -NoProfile -File tools/test-coverage-map.ps1 -InventoryDir 3.18-merge-gate\inventory` (`3.19-dev-test-5.log`) | 0 | `d9655a8` | AC 5: `MAP covered=2 live-only=234 gap=31`, `MAPTEST PASS` |
| to samo w `powershell` (`3.19-dev-test-6.log`) | 0 | `d9655a8` | jw. |
| `3.19-map-neg.ps1 -Inventory ... -Exe pwsh` i `-Exe powershell` (`3.19-dev-map-neg.log`) | 0, 0 | `d9655a8` | AC 5: kopia bez `check-home-s10#s10-edge` exit 1, jedna linia `FAIL check-home-s10#s10-edge: the step has no item in the map`; kopia z `check-home-s10#s10-chrome` exit 1, jedna linia `FAIL ...: the item has no step in a $Steps declaration`; kopia bez zmian exit 0; w obu edycjach |
| `pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest` (`3.19-dev-test-7.log`) | 0 | `d9655a8` | AC 6: `SELFTEST PASS: 87 cases`; `PASS needs-person-without-status`, `needs-person-not-true`, `needs-person-string`, `needs-person-true` |
| to samo w `powershell` (`3.19-dev-test-8.log`) | 0 | `d9655a8` | jw. |
| `uv run --no-project python 3.18-bytes.py <pliki>` (`3.19-dev-bytes.log`); `git diff 7195b150025ec18effb0d1414c90fe44b1946272 --stat` | 0 | `d9655a8` | AC 7: `.ps1`, `.cs`, mapa: bez BOM, CRLF, 0 bajtów spoza ASCII; `deferred-work.md` LF. Zmienione pliki: `check-home-s10.ps1`, `coverage-map.json`, `test-coverage-map.ps1`, `CoverageMapTestScriptTests.cs`, `deferred-work.md` i ten plan |
| `pwsh -NoProfile -File 3.19-bodies.ps1` (`3.19-dev-bodies.log`) | 0 | `d9655a8` | AC 8: ciała 40 dzisiejszych funkcji bez zmian poza `Stop-CouldNotRun`, `Invoke-SelfTest`, `Invoke-RestoreRun`; dodane `Get-HomeStepResults`, `Write-HomeSteps`; poza `Invoke-SelfTest` usunięte tylko linia `param` w `Stop-CouldNotRun` i linia wywołania przy locku; `git diff -U0`: w `Invoke-RestoreRun` zero usuniętych linii; `BODIES PASS` |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.19-dev-1 *> 3.19-dev-test-9.log` (z PowerShell; folder `3.19-dev-1-gate` nie istniał) | 0 | `d9655a8` | AC 9: `GATE PASS`; `selftests` PASS 469,9 s, `coverage-map` PASS 4,4 s; `RUNNER selftest passed=5120 failed=0 skipped=0` (4888 + 232), `RUNNER check passed=1346 skipped=30` (bez zmiany), `DOTNET passed=6162` (bez zmiany), `MAP covered=2 live-only=234 gap=31`; `cases.jsonl` ma 232 wiersze `runner=selftest`, `check=check-home-s10`; `FAIL gate-mutex` nie wystąpiło. Czerwonych testów brak |

AC 10: czas `-SelfTest` 3,57 s (5.1) i 3,90 s (pwsh) przeciw 0,77 s i 0,88 s; wzrost poniżej 30 s na edycję, nic dla Epic Leada.

Żywe biegi (`-InjectHome`, bieg z człowiekiem, `-Restore`, lock i przerwanie w kroku): `not-applicable`, powód `live checks off`. Nie uruchomiono żadnego `tools/check-*` poza `-SelfTest`, ani aplikacji, ani Edge z oknem, ani niczego na koncie Netflix; `dotnet test` biegnie raz, w kroku `dotnet-test` bramki, z `--filter "Category!=Desktop"`.

## Auto Run Result

Status: ready-for-dev. Etap planu (bmad-build-auto, `3.19 full. Halt after planning.`), 2026-12-05, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `7195b150025ec18effb0d1414c90fe44b1946272`. Plan przeszedł bramkę READY FOR DEVELOPMENT; workflow zatrzymał się po planowaniu, jak każe wywołanie. Render skilla dał `[WinError 5]` przy zmianie nazwy; ponowiony przez `tools/render-skill-retry.py` (AGENTS.md).

Decyzje (auto), szczegóły w Design Notes: jeden literał `$Steps` z 9 krokami dwóch trybów (`s10-shell-hung`, `s10-edge`, `s10-moonlight`, `s10-desktop`, `s10-shell-top`, `restore-edge`, `restore-chrome`, `restore-moonlight`, `restore-desktop`; krok = tryb i cel z nagłówka, bez nowych kroków); `Get-HomeStepResults` (czysta reguła) i `Write-HomeSteps` (9 jawnych `Write-StepResult`), wzór 3.18; dwa nowe fakty (`$stepBegun`, `$stepEnded`); cele pominięte przez `-InjectHome` (DW-75) dają `NOT-APPLICABLE needs-person`, a ich 3 pozycje mapy mają `needsPerson: true`; odmowa DW-75 to `COULD-NOT-RUN` bez powodu; Moonlight bez hosta w `-Restore` to `NOT-APPLICABLE no-hardware:moonlight-host`; self-test na `Write-CaseResult` (89 dzisiejszych przypadków) plus 21 `steps:`, 2 `wiring:` (AST) i 4 `entry:` (prawdziwy bieg bez `MediaStation.exe`, `LOCALAPPDATA` tymczasowe); 9 pozycji mapy `live-only`; przypadek `needs-person-without-status` w teście mapy i `MinimumCases` 87 (verify ticketu); nowy wpis `DW-NEW-3.19-1` (trzy wartości `run` jednego checku, właściciel epic-zywy-bieg-raz-na-epike); dev uruchamia bramkę raz ze świeżym `-Ref`.

Biegi planu: `%TEMP%\mediastation-briefs\3.19-plan-test-1..6.log` (wszystkie exit 0, czerwonych testów brak; tabela w `## Verification`). Etap planu nie zmienił kodu, nie uruchomił `dotnet test`, bramki ani żywego checku.

### Etap dev (bmad-build-auto, `3.19 full`), 2026-12-05, ran on ALDER (B760 Pro RS/D4, Windows 11 Home)

Status: built. Kod: `d9655a80fae0a4079a711a882d0c09c23805e1b3`, baza `7195b150025ec18effb0d1414c90fe44b1946272`.

- **Zmiana:** 9 kroków i linie `STEP` w `tools/check-home-s10.ps1` (`Get-HomeStepResults`, `Write-HomeSteps`, `Stop-CouldNotRun -StepReason`, fakty `$stepBegun`/`$stepEnded`); self-test na `Write-CaseResult`: 116 przypadków (89 + 21 `steps:` + 2 `wiring:` + 4 `entry:`); 9 pozycji `live-only` w mapie (3 `needsPerson`); przypadek `needs-person-without-status` i `MinimumCases` 87; `DW-NEW-3.19-1`.
- **Pliki:** `tools/check-home-s10.ps1`, `tools/coverage-map.json`, `tools/test-coverage-map.ps1`, `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md`, ten plan.
- **Review (thorough, 4 soczewki):** 24 uwagi: high 0, medium 2, low 12, false 10. Poprawek (patch): 0. Odroczone (defer): 1 pozycja w `deferred` (brak testu pełnego biegu `-Restore`; dwie uwagi, jedna przyczyna). Odrzucone: 22, każda z powodem w `## Review Triage Log`.
- **Follow-up review recommended:** `false` (0 poprawek).
- **Weryfikacja:** wszystkie polecenia z `## Verification` zielone (tabela „Record of the runs (dev stage ...)”); bramka raz, `GATE PASS`, `selftest passed=5120`. Odchylenie od AC 2 przy mutacji klucza `NeedsPerson` (dodatkowy `CASE FAIL entry:`), opisane w Implementation Notes.
- **Ryzyka resztkowe:** (1) ścieżki PASS, FAIL po naciśnięciu, `run aborted` w kroku, lock i `n/a` biegną tylko na fałszywych faktach, a okablowanie pilnuje tekst AST (DW-431 otwarty; wpis w `deferred`). (2) Zmiana nazwy pola `Skipped` w `Invoke-RestoreTarget` bez zmiany wyrażenia `NoHost` pokazałaby `restore-moonlight PASS` bez hosta Moonlight. (3) `DW-NEW-3.19-1` ma znacznik zamiast numeru (decyzja Ticket Leada).
