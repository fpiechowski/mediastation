<#
.SYNOPSIS
    Self-test of the login of step 17 of tools/check-netflix-dpad.ps1 (story 7.39, DW-113): the paths after the cookies of
    the copy are cleared, without Netflix.

.DESCRIPTION
    Prints one `CASE PASS|FAIL <case>` line per case (Write-CaseResult of the module, ticket 3.4); the detail of a FAIL is in the lines under it.
    Takes `Wait-LoginTry` and `Invoke-LoginStep` from the AST of tools/check-netflix-dpad/steps-16-17-home-restart.ps1,
    `Assert-Ring` from tools/check-netflix-dpad/helpers.ps1, `Stop-NotApplicable` from tools/check-netflix-dpad.ps1 and `Get-DpadVerdict`,
    `Find-StepExclusion` and `Test-StepCovered` from tools/check-netflix-dpad/verdict.ps1 (they moved there in ticket 3.16). `Wait-For` is the one of
    tools/MediaStation.Checks.psm1; `Note`, `Add-Jsonl` and `Save-Evidence` of the module are stubs (listed in
    tools/check-self-test-stubs.psd1), and so are `Problem`, `Invoke-ProbeCommand`, `Open-Address`, `Get-Count`,
    `Get-ScreensSince`, `Confirm-Recorder`, `Get-State` and `Assert-PageSilent`. The run's `pageScreen` log is one list
    per case, seeded with the names before the login (`browse`, then the restart's `profiles`); each try's new document
    appends the names of its case, `Get-Count` gives the list's length and `Get-ScreensSince` skips `-Before` of them, so a
    `$before` read at the wrong time takes another path. $ScreenSeconds is short, so a try without `error` or `profiles`
    ends at once. One case
    per row of the plan's I/O matrix of step 17, and a few more; each case with a path checks the `login-path` record and
    the code of `Get-DpadVerdict` with `-LoginGap`:

      error-at-once        `error`: path `error`, one clearing, the ring checked, `ring-login` saved, the page silent,
                           no `loginGap`, code 0.
      profiles-then-error  `profiles`, then `error`: path `profiles-then-error`, two clearings, the same check, code 0.
      profiles-twice       `profiles` twice: path `gap`, no ring read, no problem, the `loginGap` reason, code 2 with that
                           reason alone.
      other-screen         `browse`: path `other`, the problem `login: pageScreen [browse] within <s> s, expected error or
                           profiles`, no ring read, code 1; `other-no-screen` the same with no name at all.
      other-after-retry    `profiles`, then `browse`: path `other`, the same problem of `login-retry`, code 1.
      limit                `limit`: not applicable with the reason of today, no `login-path` record, code 2;
                           `limit-in-retry` the same in the second try.
      ring-wrong           `error` with the ring on `login-button`: the problem of today, code 1.
      ring-missing         `error` with no ring: after the step's 5 s wait `login: no ring within 5 s of pageScreen
                           error`, code 1.
      field-focus          `error` with the focus in a form field: `login: the field <activeUia> has focus`, code 1.
      guard                the profile is not the copy: a throw before any clearing, so the run is aborted, code 1.
      first-name-decides   `error` before `profiles` in one try: path `error`, no second try.

    Nothing is started: no app, no browser, no log. Exit code 0 only when every case passes, else 1.

.PARAMETER BreakCase
    Test only: the name of a case whose result is turned wrong, to prove that a failing case gives exit code 1.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-login-step.ps1

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-login-step.ps1 -BreakCase profiles-twice
#>
param([string]$BreakCase = '')

$ErrorActionPreference = 'Stop'
# Wait-For comes from the module, as in the script; the stubs below replace the module's Note, Add-Jsonl and Save-Evidence.
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
# Ticket 3.4: every case prints one CASE line through Write-CaseResult; one ledger for the run, so a case name cannot be printed twice.
$caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
$failures = 0
$caseNames = New-Object System.Collections.Generic.List[string]

function Report {
    param([string]$Name, [bool]$Ok, [string]$Detail = '')
    $caseNames.Add($Name)
    if ($Name -ceq $BreakCase) { $Ok = -not $Ok; $Detail = "-BreakCase $BreakCase" }
    if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $caseLedger }
    else { $script:failures++; Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $caseLedger }
}

function Get-FunctionText {
    param([string]$Path, [string]$Name)
    $tokens = $null; $errors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($Path, [ref]$tokens, [ref]$errors)
    if ($errors.Count -gt 0) { throw "parse errors in ${Path}: $($errors[0].Message)" }
    $found = @($ast.FindAll({ param($node) $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -ceq $Name }, $true))
    if ($found.Count -ne 1) { throw "expected one function $Name in $Path, found $($found.Count)" }
    return $found[0].Extent.Text
}

$stepFile = Join-Path $PSScriptRoot 'check-netflix-dpad\steps-16-17-home-restart.ps1'
$helpers = Join-Path $PSScriptRoot 'check-netflix-dpad\helpers.ps1'
$scriptPath = Join-Path $PSScriptRoot 'check-netflix-dpad.ps1'
$verdictPath = Join-Path (Join-Path $PSScriptRoot 'check-netflix-dpad') 'verdict.ps1'
foreach ($pair in @(@($stepFile, 'Wait-LoginTry'), @($stepFile, 'Invoke-LoginStep'), @($helpers, 'Assert-Ring'), @($scriptPath, 'Stop-NotApplicable'), @($verdictPath, 'Get-DpadVerdict'), @($verdictPath, 'Find-StepExclusion'), @($verdictPath, 'Test-StepCovered'))) {
    . ([ScriptBlock]::Create((Get-FunctionText -Path $pair[0] -Name $pair[1])))
}

# --- The values the step reads from the script. ---
$AppId = 'netflix-dpad-check'
$ScreenSeconds = 0.3
$profilesRoot = Join-Path $env:LOCALAPPDATA 'MediaStation\profiles'
$copyDir = Join-Path $profilesRoot $AppId
$profileDir = $copyDir
$app = [pscustomobject]@{ Id = 4242 }
$LimitReason = 'the Netflix limit screen is showing: too many screens in use'
$script:loginGap = ''
$script:notApplicable = ''

# --- The simulated page: try n of a case gives the names of its n-th part (`profiles;error`: `profiles`, then `error`). ---
# The run's `pageScreen` log is one list per case, seeded with the names of the steps before the login (the restart's
# `profiles` of Open-Gate among them, as live), and each new document of a try appends its names: a `$before` read at
# the wrong time, or not read, sees those older names and takes another path.
$EarlierScreens = @('browse', 'profiles')
$sim = $null
function New-Sim {
    param([string]$Tries, [object]$State)
    $parts = @($Tries.Split(';') | ForEach-Object { , @($_.Split(',') | Where-Object { $_.Length -gt 0 }) })
    $log = New-Object System.Collections.Generic.List[string]
    foreach ($name in $EarlierScreens) { $log.Add($name) }
    return @{
        tries = $parts; try = 0; clears = 0; stateReads = 0; state = $State; log = $log
        opened = New-Object System.Collections.Generic.List[string]
        problems = New-Object System.Collections.Generic.List[string]
        records = New-Object System.Collections.Generic.List[object]
        evidence = New-Object System.Collections.Generic.List[string]
        silent = New-Object System.Collections.Generic.List[string]
    }
}

function New-State {
    param([string]$Uia = 'continue-button', [int]$Rings = 1, [bool]$InField = $false, [string]$ActiveUia = '')
    return [pscustomobject]@{ ringCount = $Rings; uia = $Uia; index = 0; visible = 1; rowIndex = $null; fromLast = $null; scrollY = 0; onScreen = $true; foreignShadow = 0; radius = '4px'; transform = 'none'; activeInField = $InField; activeUia = $ActiveUia }
}

# --- Stubs of what the login calls. ---
function Note { param([string]$Message) }
function Add-Jsonl { param([object]$Record, [string]$Path = '') $script:sim.records.Add($Record) }
function Save-Evidence { param([string]$Stage, [IntPtr]$Window = [IntPtr]::Zero, [hashtable]$Extra = @{}, [string]$Shot = '', [switch]$PassThru) $script:sim.evidence.Add($Stage) }
function Problem { param([string]$Message) $script:sim.problems.Add($Message) }
function Invoke-ProbeCommand {
    param([string]$Method, [hashtable]$Parameters)
    if ($Method -ceq 'Network.clearBrowserCookies') { $script:sim.clears++ } else { throw "unexpected CDP method $Method" }
}
function Open-Address {
    param([string]$Path, [string]$Step)
    $script:sim.opened.Add("$Step $Path")
    $index = $script:sim.try
    $script:sim.try++
    if ($index -lt $script:sim.tries.Count) { foreach ($name in $script:sim.tries[$index]) { $script:sim.log.Add($name) } }
}
function Get-Count {
    param($App, [string]$Msg)
    if ($Msg -cne 'pageScreen') { throw "unexpected Get-Count of $Msg" }
    return $script:sim.log.Count
}
function Get-ScreensSince { param($App, [int]$Before) return @($script:sim.log | Select-Object -Skip $Before) }
function Confirm-Recorder { }
function Get-State { $script:sim.stateReads++; return $script:sim.state }
function Assert-PageSilent { param([string]$Step) $script:sim.silent.Add($Step) }

function Invoke-Case {
    # The login of one case, then the verdict as the script's end would give it: a throw that is not `not applicable` is
    # the run's abort, as in the script's catch.
    param([string]$Tries, [object]$State = (New-State), [string]$ProfileDir = $copyDir)
    $script:sim = New-Sim -Tries $Tries -State $State
    $script:profileDir = $ProfileDir
    $script:loginGap = ''
    $script:notApplicable = ''
    $output = @()
    $thrown = ''
    try { $output = @(Invoke-LoginStep -App $app -Window ([IntPtr]::Zero)) } catch { $thrown = $_.Exception.Message }
    $records = New-Object System.Collections.Generic.List[object]
    foreach ($message in $script:sim.problems) { $records.Add([pscustomobject]@{ step = '17'; message = $message; abort = $false }) }
    if ($thrown.Length -gt 0 -and $script:notApplicable.Length -eq 0) { $records.Add([pscustomobject]@{ step = '17'; message = 'run aborted: ' + $thrown; abort = $true }) }
    $verdict = Get-DpadVerdict -Problems $records.ToArray() -Entered @('17') -StoppedIn $(if ($thrown.Length -gt 0) { '17' } else { '' }) -NotApplicable $script:notApplicable -LoginGap $script:loginGap
    $pathRecords = @($script:sim.records | Where-Object { $_.stage -ceq 'login-path' })
    $screenStages = @($script:sim.records | Where-Object { [string]$_.stage -clike '*-screens' } | ForEach-Object { $_.stage }) -join ','
    return [pscustomobject]@{ output = $output; thrown = $thrown; verdict = $verdict; sim = $script:sim; pathRecords = $pathRecords; screenStages = $screenStages; loginGap = $script:loginGap; notApplicable = $script:notApplicable }
}

function Test-Path17 {
    # The path came back as the only output, and the one `login-path` record names it with the names of each try.
    param([object]$Result, [string]$Path, [hashtable]$Screens)
    $detail = New-Object System.Collections.Generic.List[string]
    if ($Result.thrown.Length -gt 0) { $detail.Add("threw: $($Result.thrown)") }
    if ($Result.output.Count -ne 1 -or $Result.output[0] -isnot [string] -or $Result.output[0] -cne $Path) { $detail.Add("output [$($Result.output -join ', ')], expected '$Path'") }
    if ($Result.pathRecords.Count -ne 1) { $detail.Add("$($Result.pathRecords.Count) login-path records") }
    else {
        $record = $Result.pathRecords[0]
        if ($record.path -cne $Path) { $detail.Add("login-path path '$($record.path)'") }
        $got = @($record.screens.Keys | ForEach-Object { '{0}=[{1}]' -f $_, (@($record.screens[$_]) -join ',') }) -join ' '
        $want = @($Screens.Keys | Sort-Object { if ($_ -ceq 'login') { 0 } else { 1 } } | ForEach-Object { '{0}=[{1}]' -f $_, (@($Screens[$_]) -join ',') }) -join ' '
        if ($got -cne $want) { $detail.Add("login-path screens $got, expected $want") }
        # Through JSON too, as Add-Jsonl writes it: each try's names stay a list, also with one name or none.
        $json = $record | ConvertTo-Json -Compress -Depth 8
        foreach ($key in $Screens.Keys) { if ($json -cnotlike ('*"{0}":`[*' -f $key)) { $detail.Add("login-path JSON has no list for ${key}: $json") } }
    }
    # The list itself, not its items: the caller adds to it.
    return , $detail
}

# --- Cases. ---
$r = Invoke-Case -Tries 'error'
$d = Test-Path17 -Result $r -Path 'error' -Screens @{ login = @('error') }
if ($r.sim.clears -ne 1 -or ($r.sim.opened -join ',') -cne 'login /browse') { $d.Add("clears $($r.sim.clears), opened [$($r.sim.opened -join ',')]") }
if ($r.screenStages -cne 'login-screens') { $d.Add("screen records [$($r.screenStages)]") }
if (($r.sim.evidence -join ',') -cne 'ring-login' -or ($r.sim.silent -join ',') -cne 'login' -or $r.sim.stateReads -lt 1) { $d.Add("evidence [$($r.sim.evidence -join ',')], silent [$($r.sim.silent -join ',')], state reads $($r.sim.stateReads)") }
if ($r.sim.problems.Count -ne 0 -or $r.loginGap.Length -ne 0 -or $r.verdict.code -ne 0) { $d.Add("problems [$($r.sim.problems -join ' | ')], loginGap '$($r.loginGap)', code $($r.verdict.code)") }
Report -Name 'error-at-once' -Ok ($d.Count -eq 0) -Detail ($d -join '; ')

$r = Invoke-Case -Tries 'profiles;error'
$d = Test-Path17 -Result $r -Path 'profiles-then-error' -Screens @{ login = @('profiles'); 'login-retry' = @('error') }
if ($r.sim.clears -ne 2 -or ($r.sim.opened -join ',') -cne 'login /browse,login-retry /browse') { $d.Add("clears $($r.sim.clears), opened [$($r.sim.opened -join ',')]") }
if ($r.screenStages -cne 'login-screens,login-retry-screens') { $d.Add("screen records [$($r.screenStages)]") }
if (($r.sim.evidence -join ',') -cne 'ring-login' -or ($r.sim.silent -join ',') -cne 'login') { $d.Add("evidence [$($r.sim.evidence -join ',')], silent [$($r.sim.silent -join ',')]") }
if ($r.sim.problems.Count -ne 0 -or $r.loginGap.Length -ne 0 -or $r.verdict.code -ne 0) { $d.Add("problems [$($r.sim.problems -join ' | ')], loginGap '$($r.loginGap)', code $($r.verdict.code)") }
Report -Name 'profiles-then-error' -Ok ($d.Count -eq 0) -Detail ($d -join '; ')

$r = Invoke-Case -Tries 'profiles;profiles'
$d = Test-Path17 -Result $r -Path 'gap' -Screens @{ login = @('profiles'); 'login-retry' = @('profiles') }
if ($r.sim.clears -ne 2) { $d.Add("clears $($r.sim.clears)") }
if ($r.sim.stateReads -ne 0 -or $r.sim.evidence.Count -ne 0 -or $r.sim.silent.Count -ne 0) { $d.Add("state reads $($r.sim.stateReads), evidence [$($r.sim.evidence -join ',')], silent [$($r.sim.silent -join ',')]") }
if ($r.sim.problems.Count -ne 0) { $d.Add("problems [$($r.sim.problems -join ' | ')]") }
if ($r.loginGap -cnotmatch 'profile gate' -or $r.loginGap -cnotmatch 'DW-113') { $d.Add("loginGap '$($r.loginGap)'") }
if ($r.verdict.code -ne 2 -or $r.verdict.status -cne 'not applicable' -or (@($r.verdict.reasons) -join ' | ') -cne $r.loginGap -or $r.verdict.headline -cne 'VERDICT not applicable: the other steps passed') { $d.Add("code $($r.verdict.code), headline '$($r.verdict.headline)', reasons [$(@($r.verdict.reasons) -join ' | ')]") }
Report -Name 'profiles-twice' -Ok ($d.Count -eq 0) -Detail ($d -join '; ')

foreach ($oc in @(
        @{ name = 'other-screen'; tries = 'browse'; screens = @{ login = @('browse') }; problem = "login: pageScreen [browse] within $ScreenSeconds s, expected error or profiles"; clears = 1 },
        @{ name = 'other-no-screen'; tries = ''; screens = @{ login = @() }; problem = "login: pageScreen [] within $ScreenSeconds s, expected error or profiles"; clears = 1 },
        @{ name = 'other-after-retry'; tries = 'profiles;browse'; screens = @{ login = @('profiles'); 'login-retry' = @('browse') }; problem = "login-retry: pageScreen [browse] within $ScreenSeconds s, expected error or profiles"; clears = 2 })) {
    $r = Invoke-Case -Tries $oc.tries
    $d = Test-Path17 -Result $r -Path 'other' -Screens $oc.screens
    if ($r.sim.clears -ne $oc.clears) { $d.Add("clears $($r.sim.clears), expected $($oc.clears)") }
    if (($r.sim.problems -join ' | ') -cne $oc.problem) { $d.Add("problems [$($r.sim.problems -join ' | ')]") }
    if ($r.sim.stateReads -ne 0 -or $r.sim.evidence.Count -ne 0 -or $r.sim.silent.Count -ne 0) { $d.Add("state reads $($r.sim.stateReads), evidence [$($r.sim.evidence -join ',')]") }
    if ($r.loginGap.Length -ne 0 -or $r.verdict.code -ne 1) { $d.Add("loginGap '$($r.loginGap)', code $($r.verdict.code)") }
    Report -Name $oc.name -Ok ($d.Count -eq 0) -Detail ($d -join '; ')
}

foreach ($lc in @(@{ name = 'limit'; tries = 'limit'; clears = 1 }, @{ name = 'limit-in-retry'; tries = 'profiles;limit'; clears = 2 })) {
    $r = Invoke-Case -Tries $lc.tries
    $d = New-Object System.Collections.Generic.List[string]
    if ($r.thrown -cne "not applicable: $LimitReason" -or $r.notApplicable -cne $LimitReason) { $d.Add("threw '$($r.thrown)', notApplicable '$($r.notApplicable)'") }
    if ($r.pathRecords.Count -ne 0 -or $r.sim.clears -ne $lc.clears -or $r.sim.problems.Count -ne 0) { $d.Add("login-path records $($r.pathRecords.Count), clears $($r.sim.clears), problems [$($r.sim.problems -join ' | ')]") }
    if ($r.verdict.code -ne 2 -or $r.verdict.headline -cne "VERDICT not applicable: $LimitReason") { $d.Add("code $($r.verdict.code), headline '$($r.verdict.headline)'") }
    Report -Name $lc.name -Ok ($d.Count -eq 0) -Detail ($d -join '; ')
}

$r = Invoke-Case -Tries 'error' -State (New-State -Uia 'login-button')
$d = Test-Path17 -Result $r -Path 'error' -Screens @{ login = @('error') }
if (($r.sim.problems -join ' | ') -cne 'login: the ring is on login-button, expected continue-button' -or $r.verdict.code -ne 1) { $d.Add("problems [$($r.sim.problems -join ' | ')], code $($r.verdict.code)") }
Report -Name 'ring-wrong' -Ok ($d.Count -eq 0) -Detail ($d -join '; ')

# The step's own 5 s wait for a ring runs out here.
$r = Invoke-Case -Tries 'error' -State (New-State -Rings 0)
$d = Test-Path17 -Result $r -Path 'error' -Screens @{ login = @('error') }
if (@($r.sim.problems) -cnotcontains 'login: no ring within 5 s of pageScreen error' -or $r.verdict.code -ne 1) { $d.Add("problems [$($r.sim.problems -join ' | ')], code $($r.verdict.code)") }
Report -Name 'ring-missing' -Ok ($d.Count -eq 0) -Detail ($d -join '; ')

$r = Invoke-Case -Tries 'error' -State (New-State -InField $true -ActiveUia 'login-field')
$d = Test-Path17 -Result $r -Path 'error' -Screens @{ login = @('error') }
if (($r.sim.problems -join ' | ') -cne 'login: the field login-field has focus' -or $r.verdict.code -ne 1) { $d.Add("problems [$($r.sim.problems -join ' | ')], code $($r.verdict.code)") }
Report -Name 'field-focus' -Ok ($d.Count -eq 0) -Detail ($d -join '; ')

$realProfile = Join-Path $profilesRoot 'netflix'
$r = Invoke-Case -Tries 'error' -ProfileDir $realProfile
$d = New-Object System.Collections.Generic.List[string]
if ($r.thrown -cne "Refusing to clear the cookies of $realProfile.") { $d.Add("threw '$($r.thrown)'") }
if ($r.sim.clears -ne 0 -or $r.sim.opened.Count -ne 0 -or $r.pathRecords.Count -ne 0) { $d.Add("clears $($r.sim.clears), opened [$($r.sim.opened -join ',')], login-path records $($r.pathRecords.Count)") }
if ($r.verdict.code -ne 1 -or @($r.verdict.counted) -cnotcontains "[17] run aborted: Refusing to clear the cookies of $realProfile.") { $d.Add("code $($r.verdict.code), counted [$(@($r.verdict.counted) -join ' | ')]") }
Report -Name 'guard' -Ok ($d.Count -eq 0) -Detail ($d -join '; ')

$r = Invoke-Case -Tries 'error,profiles'
$d = Test-Path17 -Result $r -Path 'error' -Screens @{ login = @('error', 'profiles') }
if ($r.sim.clears -ne 1 -or $r.sim.problems.Count -ne 0 -or $r.verdict.code -ne 0) { $d.Add("clears $($r.sim.clears), problems [$($r.sim.problems -join ' | ')], code $($r.verdict.code)") }
Report -Name 'first-name-decides' -Ok ($d.Count -eq 0) -Detail ($d -join '; ')

if ($BreakCase.Length -gt 0 -and $caseNames -cnotcontains $BreakCase) { Report -Name "break-case $BreakCase" -Ok $false -Detail 'no case of that name' }
if ($failures -gt 0) { Write-Host "FAILED: $failures case(s)"; exit 1 }
Write-Host 'All login-step cases passed.'
exit 0
