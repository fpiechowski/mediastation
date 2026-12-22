---
title: '`check-browserhost-cdp-reset`: tylko odmowa UAC daje `needs-person`, a kroki po odmowie zgadzają się z mapą'
type: bugfix
ticket: '46'
created: '2026-12-22'
status: ready-for-dev
baseline_revision: '4fa49f3115a561cbc80ce710d59e64f4d7e38855'
route: full
route_source: pinned
risk: low
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - tools/coverage-map.schema.md
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** REQ-01, REQ-02, REQ-03, REQ-04, REQ-05

**Problem:** W `tools/check-browserhost-cdp-reset.ps1` `catch` wokół `Start-Elevated` (krok 3) zamienia każdy wyjątek na `NOT-APPLICABLE needs-person`, także wyjątek, który nie jest odmową UAC. Po odmowie kroki 4-6 też dostają `needs-person`, a w `tools/coverage-map.json` tylko `#3` ma `needsPerson: true`, więc skrypt biegu uruchamia to wywołanie bez człowieka i monit UAC czeka na nikogo (DW-504).

**Approach:** Tylko `Win32Exception` z kodem 1223 w łańcuchu wyjątków daje `needs-person`; inny wyjątek daje `FAIL`. `Start-Elevated` startuje proces przez `[System.Diagnostics.Process]::Start`, bo `Start-Process` gubi kod 1223 (dowód w Design Notes). Pozycje żywe `#1`, `#2`, `#5`, `#6` dostają `needsPerson: true`, więc `-ShowPlan` daje `PLAN SKIP needs-person` dla tego wywołania. DW-504 dostaje `status: done`.

## Boundaries & Constraints

**Always:**
- Kroki 1-6 i to, co sprawdzają, zostają bez zmiany; `$Steps` zostaje `@('1', '2', '3', '4', '5', '6')`; nazwa i argumenty wywołania w mapie (`tools/check-browserhost-cdp-reset.ps1 -AppId netflix -Port 9224`) zostają bez zmiany.
- Plik checku ma dokładnie jedno wystąpienie tekstu ` -StepReason 'needs-person' }`, w wywołaniu `Stop-CouldNotRun "elevation refused (...)." -StepReason 'needs-person' }`: mutacja R4 w `tools/check-checks-module.ps1:4445` (`Count = 1`) i reguła `Get-ReasonStopProblems` (tekst `elevation refused` wymaga stałej `needs-person`) czytają ten tekst.
- Linia `Stop-CouldNotRun` z liczbą procesów (`:325`, mutacje R5 i R6) zostaje bez zmiany, znak po znaku.
- Nowy kod checku nie woła `.StartsWith('<stała>')` z tekstem, który zaczyna się prefiksem z tabeli `Get-StopReason` (reguła `stop-reason-copies`), i nie pisze linii `STEP` sam: tylko przez `Write-UnfinishedSteps`/`Write-StepResult` modułu.
- Każdy przypadek self-testu drukuje jedną linię `CASE` przez `$assert` (`Write-CaseResult`), z unikalną nazwą.
- Pliki CRLF (`tools/check-browserhost-cdp-reset.ps1`, `tools/coverage-map.json`) zostają CRLF; `deferred-work.md` zostaje LF. Po każdej edycji `git diff --stat` pokazuje tylko twoje linie.

**Never:**
- Żadnego żywego checku, prawdziwego monitu UAC, `-SelfTest -Elevate`, `tools/live-run.ps1` bez `-SelfTest`/`-ShowPlan`; przełącznik `live_run` zostaje false.
- Nie zmieniaj `tools/live-run.ps1`, `tools/live-run/`, `$script:StepReasons`, `tools/MediaStation.Checks.psm1`, tekstu AD-22, `tools/check-checks-module.ps1` (backlog-43), `tools/test-coverage-map.ps1` (backlog-41), `tools/coverage-map.schema.md` i `tools/check-netflix-dpad.ps1` (backlog-48).
- Nie zmieniaj gałęzi `-SelfTest -Elevate` (`:144-151`): to nie jest krok, a jej monit UAC uruchamia tylko osoba.
- Nie zmieniaj `reason`, `status` ani `run` pozycji mapy; pozycja `#4` (`covered`) nie dostaje `needsPerson` (schemat na to nie pozwala).
- Inna praca na tym checku należy do ticketu 47 (buduje się po tym tickecie).

## I/O & Edge-Case Matrix

Kontekst każdego wiersza: kroki 1 i 2 mają już linię (jak w żywym biegu w kroku 3), a fałszywy `Start-Elevated` rzuca podany wyjątek.

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| REQ-01 | odmowa UAC, sam wyjątek | `Win32Exception(1223)` | `STEP 3 NOT-APPLICABLE needs-person` i to samo dla 4, 5, 6; `VERDICT could not run: elevation refused (` | stop jak dziś (exit 2 w żywym biegu) |
| REQ-01 | odmowa UAC, opakowana | `InvalidOperationException('…', Win32Exception(1223))`, też dwa poziomy opakowania | jak wyżej | jak wyżej |
| REQ-02 | inny kod Win32 | `Win32Exception(2)` | `STEP 3 FAIL`, `STEP 4..6 FAIL`; linia `VERDICT could not run: elevation failed (` z tekstem wyjątku | stop bez powodu kroku |
| REQ-02 | wyjątek bez kodu w łańcuchu | `InvalidOperationException('<tekst>')` bez wyjątku wewnętrznego (kształt `Start-Process`), `FileNotFoundException` | jak wyżej, z `<tekst>` w wyjściu | jak wyżej |
| REQ-02 | opakowany inny kod | `InvalidOperationException('…', Win32Exception(5))` | jak wyżej | jak wyżej |
| REQ-01 | prawdziwy launcher zachowuje kod | `Start-Elevated -FilePath <brak pliku> -Verb open` (bez UAC, bez okna) | wyjątek ma w łańcuchu `Win32Exception` z kodem 2; filtr go nie uznaje za odmowę | brak monitu: verb `open`, nie `runas` |
| REQ-03, REQ-04 | mapa po zmianie | `tools/coverage-map.json` | `#1`, `#2`, `#3`, `#5`, `#6` mają `needsPerson: true`, `#4` `covered`; `-ShowPlan` daje `PLAN SKIP needs-person tools/check-browserhost-cdp-reset.ps1 -AppId netflix -Port 9224` | `test-coverage-map.ps1` zielony |

</intent-contract>

## Code Map

- `tools/check-browserhost-cdp-reset.ps1:120-125` -- `Start-Elevated`: dziś `Start-Process -Verb RunAs -WindowStyle Hidden -PassThru -Wait`; do zmiany na `[System.Diagnostics.Process]::Start` z `ProcessStartInfo` (te same argumenty, `UseShellExecute = $true`, `WindowStyle = Hidden`, `WaitForExit()`, zwraca obiekt `Process`, bo `:149-150` czyta `$child.ExitCode`). Nowe parametry `-FilePath` (domyślnie `powershell.exe`) i `-Verb` (domyślnie `runas`), tylko dla przypadku self-testu.
- `tools/check-browserhost-cdp-reset.ps1:143-233` -- self-test: `$assert` (`:159-164`), wzór przypadku; nowe przypadki idą przed przypadkiem `steps: a run that could not start` (`:209`), przed `VERDICT` (`:230`).
- `tools/check-browserhost-cdp-reset.ps1:236-249` -- `$stepLedger`, `Write-MissingSteps`, `Stop-CouldNotRun`, `trap`: dwie funkcje i `$stepLedger` idą nad blok self-testu (self-test je woła); `trap` zostaje w części żywej.
- `tools/check-browserhost-cdp-reset.ps1:347-352` -- krok 3: `try { [void](Start-Elevated ...) } catch { Stop-CouldNotRun "elevation refused ..." -StepReason 'needs-person' }`; do zamiany na wywołanie nowej funkcji kroku (Design Notes).
- `tools/check-browserhost-cdp-reset.ps1:1-49` -- pomoc: `.DESCRIPTION` (kody wyjścia `:24-25`, reguła kroków `:27-29`) i `.PARAMETER SelfTest` (`:31-35`) opisują nowe zachowanie i nowe przypadki; po angielsku.
- `tools/MediaStation.Checks.psm1:2147-2176` -- `Write-UnfinishedSteps` (bez zmiany): z `-Reason needs-person` daje `NOT-APPLICABLE needs-person`, bez powodu `FAIL`.
- `tools/check-checks-module.ps1:4406-4450` -- `Get-ReasonStopProblems` i mutacje R4-R6 na tym checku (tylko czytaj; plik należy do backlog-43).
- `tools/check-checks-module.ps1:4581-4646` -- `Get-StopRuleCopies` (tylko czytaj).
- `tools/coverage-map.json:98-136` -- pozycje `check-browserhost-cdp-reset#1`..`#6`; wzór pola: `#3` (`:111-116`, `"needsPerson": true,` między `reason` i `run`).
- `tools/live-run/plan.ps1:101-106`, `:268-270` -- wywołanie, którego wszystkie pozycje mają `needsPerson`, ma `SkipReason needs-person`; pozycja `covered` (`#4`) bez wywołania w planie nie ma wyniku (`:287-299`). Tylko czytaj.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:5352-5361` -- wpis DW-504 (LF); wzór zamknięcia: DW-503 (`:5347`, `:5350`).

## Tasks & Acceptance

**Execution:**
- [ ] `tools/check-browserhost-cdp-reset.ps1` -- `Start-Elevated` przez `[System.Diagnostics.Process]::Start` z parametrami `-FilePath`/`-Verb` (Design Notes, „Launcher”) -- `Start-Process` gubi kod 1223, więc bez tej zmiany prawdziwa odmowa dałaby `FAIL`.
- [ ] `tools/check-browserhost-cdp-reset.ps1` -- dodaj `Test-UacDeclined` i funkcję kroku 3 `Invoke-ElevationStep` nad blokiem self-testu; przenieś tam `$stepLedger`, `Write-MissingSteps`, `Stop-CouldNotRun`; krok 3 woła `Invoke-ElevationStep` (Design Notes, „Filtr i krok 3”) -- REQ-01, REQ-02.
- [ ] `tools/check-browserhost-cdp-reset.ps1` -- przypadki self-testu dla każdego wiersza macierzy (Design Notes, „Przypadki”) -- REQ-01, REQ-02; czerwone na starej logice na asercji z nazwą przypadku.
- [ ] `tools/check-browserhost-cdp-reset.ps1` -- pomoc (`.DESCRIPTION`, `.PARAMETER SelfTest`): odmowa UAC to `NOT-APPLICABLE needs-person` kroków 3-6, inny wyjątek podniesienia to `FAIL` (exit 2); nowe przypadki -- dokumentacja checku.
- [ ] `tools/coverage-map.json` -- dodaj `"needsPerson": true,` do `#1`, `#2`, `#5`, `#6` (w tym samym miejscu co w `#3`); nic poza tym -- REQ-03, REQ-04; mniejsza szansa konfliktu z backlog-41.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-504: `status: done 2026-12-22` i linia `Update` (Design Notes, „DW-504”) -- REQ-05.
- [ ] `_bmad-output/backlog/story-check-browserhost-cdp-reset-tylko-odmowa-uac-daje-needs-pers-plan.md` -- linie `-ShowPlan` przed i po, decyzja dla każdej pozycji, rekord komend -- REQ-03, REQ-04.

**Acceptance Criteria:**
- REQ-01: WHEN fałszywy `Start-Elevated` rzuca `Win32Exception` 1223, sam albo opakowany, the self-test shall wypisać `CASE PASS` przypadków, które widzą `STEP 3 NOT-APPLICABLE needs-person` w wyjściu kroku 3.
- REQ-02: WHEN fałszywy `Start-Elevated` rzuca wyjątek bez kodu 1223 w łańcuchu, the self-test shall wypisać `CASE PASS` przypadków, które widzą `STEP 3 FAIL` i tekst wyjątku w wyjściu.
- REQ-01, REQ-02: WHEN filtr wraca do starej logiki (każdy wyjątek to odmowa) albo czyta tylko wyjątek zewnętrzny, the self-test shall wypisać `CASE FAIL <nazwa przypadku>` i wyjść z kodem 1, bez błędu składni (plan zapisuje obie próby).
- REQ-03: WHEN plan jest gotowy, the plan shall podać decyzję dla każdej z pozycji `#1`..`#6` (tabela w Design Notes), a każdy krok, który po odmowie ma `needs-person` (3-6), ma pozycję z `needsPerson: true` albo `covered`.
- REQ-04: WHEN biegnie `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan`, the output shall mieć linię `PLAN SKIP needs-person tools/check-browserhost-cdp-reset.ps1 -AppId netflix -Port 9224` i żadnej linii `PLAN RUN` dla tego checku.
- REQ-05: WHEN ticket się kończy, DW-504 shall mieć `status: done 2026-12-22` i linię `Update` z odnośnikiem do backlog-46 i punktem L8: prawdziwy kształt wyjątku z monitem UAC.
- WHEN biegną `tools/test-coverage-map.ps1`, `tools/run-all-check-selftests.ps1`, `tools/check-checks-module.ps1 -NoDesktop` i `tools/run-gates.ps1 -SelfTest` (PS 5.1 i 7), each shall skończyć się zielono (w tym `reason-stop-wiring-rule`).

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**Dowód kształtu wyjątku (ALDER, 2026-12-22, bez UAC, plik, którego nie ma, verb `open`).** `Start-Process` daje `System.InvalidOperationException` **bez** wyjątku wewnętrznego (PS 7.7.1 i 5.1): kod Win32 jest tylko w tekście. `[System.Diagnostics.Process]::Start($psi)` daje `MethodInvocationException` z wewnętrznym `Win32Exception` (`NativeErrorCode` 2) w obu edycjach. Filtr po łańcuchu (decyzja z Notes ticketu) działa więc tylko z `Process.Start`. Decyzja (auto, 2026-12-22): `Start-Elevated` przechodzi na `Process.Start`; odmowa UAC to `ERROR_CANCELLED` (1223) z `ShellExecuteEx`. Prawdziwy monit to punkt L8 (REQ-05).

**Launcher.**
```powershell
function Start-Elevated {
    # ShellExecute returns once the user answered; a declined or timed-out prompt throws Win32Exception 1223 (inside MethodInvocationException).
    # Process.Start, not Start-Process: Start-Process drops the Win32Exception and keeps only its text (DW-504).
    param([string[]]$Arguments, [string]$FilePath = 'powershell.exe', [string]$Verb = 'runas')
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $FilePath; $psi.Verb = $Verb; $psi.UseShellExecute = $true; $psi.WindowStyle = [System.Diagnostics.ProcessWindowStyle]::Hidden
    $psi.Arguments = (@('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ('"{0}"' -f $PSCommandPath)) + $Arguments) -join ' '
    $process = [System.Diagnostics.Process]::Start($psi)
    $process.WaitForExit()
    return $process
}
```

**Filtr i krok 3.** `Test-UacDeclined -Exception` idzie po `InnerException` od wyjątku zewnętrznego i daje `$true` tylko dla `[System.ComponentModel.Win32Exception]` z `NativeErrorCode -eq 1223`. Funkcja kroku:
```powershell
function Invoke-ElevationStep {
    # Step 3's UAC prompt (DW-504): only a declined prompt is needs-person; any other exception is a fact of the run with no known cause: FAIL.
    param([scriptblock]$Elevate, [string[]]$Arguments)
    try { [void](& $Elevate $Arguments) }
    catch {
        if (Test-UacDeclined -Exception $_.Exception) { Stop-CouldNotRun "elevation refused ($($_.Exception.Message))." -StepReason 'needs-person' }
        Stop-CouldNotRun "elevation failed ($($_.Exception.Message))."
    }
}
```
Krok 3 w części żywej: `Invoke-ElevationStep -Elevate ${function:Start-Elevated} -Arguments @('-Port', $Port, '-ResetLocalPort', $localPort, '-ResultFile', ('"{0}"' -f $resultPath), '-Manual')`. Wywołanie skryptbloku przekazuje tablicę jako jeden argument pozycyjny; jeśli `$Arguments` w `Start-Elevated` dostaje ją inaczej, użyj `& $Elevate -Arguments $Arguments`.

Decyzja (auto, 2026-12-22): inny wyjątek to `Stop-CouldNotRun` bez powodu kroku: kroki 3-6 `FAIL`, linia `VERDICT could not run: elevation failed (<tekst>).`, exit 2. Tak samo robi dziś `trap` (nieoczekiwany błąd), a skrypt biegu czyta tylko linie `STEP` (AD-22: fakt biegu bez przyczyny z listy to `FAIL`). Tekst `elevation failed` nie pasuje do żadnego wiersza `Get-StopReason` ani reguły `Get-ReasonStopProblems`.

**Przypadki.** Każdy przypadek woła prawdziwe `Invoke-ElevationStep` z fałszywym `-Elevate`. Jedyny dubel to `Stop-CouldNotRun` przypadku: robi to samo co prawdziwy (`Write-MissingSteps -StepReason`, linia `VERDICT could not run: <tekst>`), ale zamiast `exit 2` rzuca znacznik, który przypadek łapie. `$stepLedger` przypadku ma już `1` i `2`. Wyjście zbierz przez `6>&1`. Nazwy, np.: `step 3: a declined UAC prompt is needs-person`, `step 3: a wrapped declined UAC prompt is needs-person`, `step 3: a Win32 error other than 1223 is FAIL`, `step 3: an exception with no Win32 code is FAIL`, `step 3: a wrapped Win32 error other than 1223 is FAIL`, `step 3: the launcher keeps the Win32 code in the exception chain`. Asercja porównuje całe linie `STEP` (`-ceq`) i sprawdza tekst wyjątku w linii `VERDICT`; znacznik inny niż oczekiwany wyjątek to `CASE FAIL` z tekstem.
```powershell
$elevationCase = {
    param([string]$Name, [scriptblock]$Fake, [string[]]$ExpectedSteps, [string]$VerdictStart, [string]$Text)
    $stepLedger = New-Object 'System.Collections.Generic.HashSet[string]'; [void]$stepLedger.Add('1'); [void]$stepLedger.Add('2')
    function Stop-CouldNotRun { param([string]$Reason, [string]$StepReason = ''); Write-MissingSteps -StepReason $StepReason; Write-Host "VERDICT could not run: $Reason"; throw 'elevation-case-stop' }
    $out = @(); $error1 = ''
    try { $out = @(Invoke-ElevationStep -Elevate $Fake -Arguments @() 6>&1 | ForEach-Object { [string]$_ }) } catch { if ([string]$_.Exception.Message -cne 'elevation-case-stop') { $error1 = [string]$_ } }
    # ... & $assert (<STEP lines -ceq $ExpectedSteps> -and <one VERDICT line -clike "$VerdictStart*$Text*">) $Name "<lines>, <error1>"
}
```
Uwaga: z `throw` w środku potoku wyjście zebrane przez `6>&1` przed wyjątkiem może się zgubić; zbierz je tak, żeby przetrwało wyjątek (np. `$out = New-Object List[string]` i `... 6>&1 | ForEach-Object { $out.Add([string]$_) }` w `try`). Przypadek launchera nie używa `Stop-CouldNotRun`: woła `Start-Elevated -Arguments @() -FilePath (Join-Path $env:TEMP ('missing-' + [Guid]::NewGuid().ToString('N') + '.exe')) -Verb open`, łapie wyjątek i sprawdza, że łańcuch ma `Win32Exception` z kodem 2 i `Test-UacDeclined` daje `$false`.

**REQ-03: decyzja dla każdej pozycji wywołania (auto, 2026-12-22, kierunek z Notes ticketu).**

| Pozycja | Status | Po odmowie | Decyzja |
|---|---|---|---|
| `#1` | `live-only` | `PASS` (biegł przed monitem) | `needsPerson: true`: wywołanie czeka na monit kroku 3 |
| `#2` | `live-only` | `PASS` | `needsPerson: true`, jak `#1` |
| `#3` | `live-only` | `NOT-APPLICABLE needs-person` | `needsPerson: true` zostaje |
| `#4` | `covered` | `NOT-APPLICABLE needs-person` | bez zmiany; `covered` spełnia REQ-03, schemat nie pozwala na `needsPerson` |
| `#5` | `live-only` | `NOT-APPLICABLE needs-person` | `needsPerson: true` |
| `#6` | `live-only` | `NOT-APPLICABLE needs-person` | `needsPerson: true` |

Skutek: wszystkie pozycje żywe mają `needsPerson`, więc wywołanie nie biegnie (`PLAN SKIP needs-person`), a całe wywołanie z człowiekiem należy do L8. `#4` nie dostaje wyniku, bo jego check nie ma wywołania w planie (`tools/live-run/plan.ps1:287-299`). Wynik po odmowie w checku zostaje: kroki 3-6 `NOT-APPLICABLE needs-person` (zgodne z mapą).

**`-ShowPlan` przed zmianą (ALDER, baza `4fa49f3`):** `PLAN RUN tools/check-browserhost-cdp-reset.ps1 -AppId netflix -Port 9224`; `PLAN invocations=34 run=33 skip=1 bad=0 l5=2`. Po zmianie oczekiwane `PLAN SKIP needs-person tools/check-browserhost-cdp-reset.ps1 -AppId netflix -Port 9224` i `skip` większe o 1 (liczby mogą się zmienić po scaleniu backlog-41; zapisz to, co widać).

**DW-504.** Linię `status: open` zmień na `status: done 2026-12-22`. Dodaj na końcu wpisu linię: `Update 2026-12-22 (auto), Dev backlog-46 (MED-158), ran on <maszyna>: zamknięty przez ticket backlog-46 (`_bmad-output/backlog/story-check-browserhost-cdp-reset-tylko-odmowa-uac-daje-needs-pers.md`). ...` z: filtrem 1223 w łańcuchu, `Start-Elevated` przez `Process.Start` (dowód: `Start-Process` gubi `Win32Exception`), innym wyjątkiem jako `FAIL`, `needsPerson: true` dla `#1`, `#2`, `#5`, `#6`, i punktem do sprawdzenia w odbiorze albo w żywym biegu z człowiekiem (L8): prawdziwy kształt wyjątku z odrzuconym monitem UAC (oczekiwany `Win32Exception` 1223 w łańcuchu, czyli `STEP 3 NOT-APPLICABLE needs-person`).

## Verification

Maszyna planu: **ALDER** (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Etap dev identyfikuje maszynę jeszcze raz poleceniem z `AGENTS.md` i zapisuje ją przy rekordzie.

Rekord każdej komendy: komenda, kod wyjścia, commit. Nie startuj komend, gdy działa prawdziwa bramka (proces `run-gates.ps1` bez `-SelfTest`).

**Commands:**
- `pwsh -NoProfile -File tools/check-browserhost-cdp-reset.ps1 -SelfTest` -- expected: exit 0, `CASE PASS` dla 6 nowych przypadków i starych, `VERDICT PASS`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-cdp-reset.ps1 -SelfTest` -- expected: to samo w PS 5.1.
- Dowód czerwieni na starej logice (dwie próby na kopii roboczej, potem przywróć i sprawdź `git diff`): (a) `Test-UacDeclined` zwraca `$true` dla każdego wyjątku (stara logika) -- expected: exit 1, `CASE FAIL` przypadków REQ-02 po nazwie; (b) `Test-UacDeclined` czyta tylko wyjątek zewnętrzny -- expected: exit 1, `CASE FAIL step 3: a wrapped declined UAC prompt is needs-person`. Zapisz linie `CASE FAIL` w planie.
- `pwsh -NoProfile -File tools/test-coverage-map.ps1` -- expected: exit 0, `MAPTEST PASS`.
- `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` -- expected: exit 0, linia `PLAN SKIP needs-person tools/check-browserhost-cdp-reset.ps1 -AppId netflix -Port 9224`, żadnej `PLAN RUN` tego checku; zapisz linie przed (wyżej) i po.
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- expected: exit 0.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: exit 0, `All module cases passed.`, w tym `reason-stop-wiring`, `reason-stop-wiring-rule`, `stop-reason-copies`, `runner-gate-wiring`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` -- expected: exit 0; raz na edycję.
- `dotnet test --filter "Category!=Desktop"` -- nie w tym buildzie: zmiana nie dotyka `src/` ani `tests/` (brief). Jeśli dev jednak dotknie `src/` lub `tests/`, uruchom raz i zapisz log do `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\backlog-46-dev-test-<k>.log`.
- Bramka pełna `tools/run-gates.ps1 -Ref backlog-46` (z `verify` ticketu) -- nie w tym buildzie: kolejkuje ją Backlog Lead (brief).

**Live (not-applicable: live checks off):**
- Prawdziwy monit UAC odrzucony w kroku 3 `tools/check-browserhost-cdp-reset.ps1 -AppId netflix -Port 9224 -Manual` (osoba, MediaStation z kafelkiem `netflix` na porcie 9224): oczekiwane `STEP 3 NOT-APPLICABLE needs-person`, `STEP 4..6 NOT-APPLICABLE needs-person`, `VERDICT could not run: elevation refused (...)` -- `not-applicable`, powód `live checks off`; punkt L8 w odbiorze.
- Prawdziwy monit UAC przyjęty, ten sam check z `-Manual`: kroki 1-6 `PASS`, `VERDICT PASS` -- `not-applicable`, powód `live checks off`.
- `tools/check-browserhost-cdp-reset.ps1 -SelfTest -Elevate` (monit UAC) -- `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: ready-for-dev

Etap plan (bmad-build-auto, route `full`, zatrzymanie po planowaniu), ran on ALDER (B760 Pro RS/D4), baza `4fa49f3115a561cbc80ce710d59e64f4d7e38855`. Bez zmian kodu. Jedyne komendy poza odczytem: `tools/live-run.ps1 -ShowPlan` (linia „przed” w Design Notes) i dwie próby kształtu wyjątku `Start-Process` i `Process.Start` na pliku, którego nie ma (verb `open`, bez UAC i bez okna).
