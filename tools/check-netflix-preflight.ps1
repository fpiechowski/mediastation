<#
.SYNOPSIS
    Acceptance gate for the Netflix audio scenarios (S15-S27).

.DESCRIPTION
    The check succeeds only when the Edge process uses profiles\netflix, its attached
    window is visible, the run log contains appWindowAttached for netflix, the window
    title or launch URL identifies netflix.com, and the operator confirms audible playback.
    Non-Netflix pages never satisfy the gate.

    Steps (AD-22): the five conditions above are the steps of the check: `profile` (the Edge process of the profile), `attached` (appWindowAttached in the log),
    `window` (the attached window is visible), `address` (the title or the launch address names netflix.com) and `sound` (the operator confirms audible playback).
    A run prints one `STEP <id> <result> [<reason>]` line for each of them (`Write-PreflightSteps`, in the order of $Steps, after the JSON and before the exit code).
    The result comes from the reasons of `Test-NetFlixPreflightState`: a step with a reason of its own is FAIL, and the other steps are PASS. When the log has no
    appWindowAttached entry, the window cannot be judged and `window` is FAIL (no reason on the list fits it). When nobody was asked about the sound (-NonInteractive without
    -PlaybackConfirmed), `sound` is NOT-APPLICABLE with the reason `needs-person`. A reason that no step knows makes each step that is not FAIL a FAIL.
    tools/coverage-map.json has an item for each step.

    Use -SelfTest for the regression matrix without touching the desktop. It prints one `CASE PASS <case>` or `CASE FAIL <case>` line for each case.

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.
#>
param(
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [string]$ProfileDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\profiles\netflix'),
    [string]$LogPath = '',
    [switch]$PlaybackConfirmed,
    [switch]$NonInteractive,
    [switch]$SelfTest,
    [switch]$Manual
)

$ErrorActionPreference = 'Stop'

# Started from PowerShell 7, Windows PowerShell inherits a PSModulePath without its own modules (NetTCPIP).
$env:PSModulePath = (@([Environment]::GetEnvironmentVariable('PSModulePath', 'Machine'), [Environment]::GetEnvironmentVariable('PSModulePath', 'User')) | Where-Object { $_ }) -join ';'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking

$Steps = @('profile', 'attached', 'window', 'address', 'sound')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }
# The STEP lines that Write-PreflightSteps printed: a second line for the same step throws.
$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)

if (-not ('NetflixPreflight.Native' -as [type])) {
    Add-Type -Namespace NetflixPreflight -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
'@
}

function Read-JsonLines {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return @() }
    $items = @()
    foreach ($line in Get-Content -LiteralPath $Path) {
        if ([string]::IsNullOrWhiteSpace($line)) { continue }
        try { $items += ($line | ConvertFrom-Json) } catch { }
    }
    return $items
}

function Normalize-PathText {
    param([string]$Value)
    if ([string]::IsNullOrWhiteSpace($Value)) { return '' }
    try { return [IO.Path]::GetFullPath($Value).TrimEnd('\').ToLowerInvariant() }
    catch { return '' }
}

function Test-NetflixUrl {
    param([string]$Value)
    if ([string]::IsNullOrWhiteSpace($Value)) { return $false }
    $uri = [Uri]$null
    if (-not [Uri]::TryCreate($Value.Trim(), [UriKind]::Absolute, [ref]$uri)) { return $false }
    return $uri.Host -ieq 'netflix.com' -or $uri.Host.EndsWith('.netflix.com', [StringComparison]::OrdinalIgnoreCase)
}

function Test-NetFlixPreflightState {
    param(
        [object[]]$Entries,
        [object[]]$Processes,
        [string]$ExpectedProfile,
        [bool]$Playback
    )
    $reasons = [Collections.Generic.List[string]]::new()
    $profile = Normalize-PathText $ExpectedProfile
    $matching = @($Processes | Where-Object {
        (Normalize-PathText $_.ProfileDir) -eq $profile -and $_.Name -ieq 'msedge'
    })
    if ($matching.Count -eq 0) { [void]$reasons.Add("brak procesu Edge z profilem $ExpectedProfile") }

    $attach = @($Entries | Where-Object {
        $_.msg -eq 'appWindowAttached' -and $_.data.appId -eq 'netflix'
    } | Select-Object -Last 1)
    if ($attach.Count -eq 0) {
        [void]$reasons.Add('brak appWindowAttached dla netflix')
    }

    $root = $matching | Where-Object { [int64]$_.Id -eq [int64]$attach[0].data.rootPid } | Select-Object -First 1
    if ($null -eq $root) { [void]$reasons.Add('appWindowAttached rootPid nie należy do profilu netflix') }
    $window = $null
    if ($attach.Count -gt 0) {
        $window = $matching | Where-Object {
            $_.Hwnd -eq [int64]$attach[0].data.hwnd
        } | Select-Object -First 1
        if ($null -eq $window) { [void]$reasons.Add('attached window is not owned by the netflix profile') }
        elseif (-not $window.Visible) { [void]$reasons.Add('okno Edge jest niewidoczne') }
    }

    $urlEvidence = @($Entries | Where-Object {
        $_.msg -in @('appLaunch','appLaunchStage') -and $_.data.appId -eq 'netflix' -and
        (Test-NetflixUrl ([string]$_.data.url)) -or (([string]$_.data.commandLine) -match '(?i)(^|[\s/])netflix\.com([/\s]|$)')
    })
    $titleEvidence = @($window | Where-Object { ([string]$_.Title) -match '(?i)(netflix(?:\.com)?)' })
    $urlFallback = ($titleEvidence.Count -eq 0 -and $window -and [string]::IsNullOrWhiteSpace([string]$window.Title) -and $urlEvidence.Count -gt 0)
    if ($titleEvidence.Count -eq 0 -and -not $urlFallback) {
        [void]$reasons.Add('brak adresu lub tytulu wskazujacego netflix.com')
    }
    if (-not $Playback) { [void]$reasons.Add('operator did not confirm visible and audible playback') }

    [pscustomobject]@{
        ready = ($reasons.Count -eq 0)
        reasons = @($reasons)
        profile = $ExpectedProfile
        appWindowAttached = ($attach.Count -gt 0)
        playbackConfirmed = $Playback
    }
}

function Write-PreflightSteps {
    # AD-22: one STEP line for each step of $Steps, from the reason texts of Test-NetFlixPreflightState; it prints nothing else and starts nothing, so -SelfTest runs it on artificial reasons.
    # -Asked: a person was asked about the sound, or gave -PlaybackConfirmed. The texts are matched by prefix (ordinal) and only by their ASCII start:
    # this file is UTF-8 without BOM, and Windows PowerShell 5.1 does not read its other characters as UTF-8.
    param(
        [string[]]$Reasons = @(),
        [bool]$Asked = $true,
        [System.Collections.Generic.HashSet[string]]$Ledger = $null
    )
    $prefixes = @{
        profile = @('brak procesu Edge z profilem ', 'ProfileDir ')
        attached = @('brak appWindowAttached dla netflix', 'appWindowAttached rootPid ')
        window = @('attached window is not owned by the netflix profile', 'okno Edge jest niewidoczne')
        address = @('brak adresu lub tytulu wskazujacego netflix.com')
        sound = @('operator did not confirm visible and audible playback')
    }
    $result = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    $why = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    foreach ($id in $Steps) { $result[$id] = 'PASS'; $why[$id] = '' }
    $unknown = $false
    $noAttach = $false
    foreach ($text in @($Reasons)) {
        $known = $false
        foreach ($id in $Steps) {
            foreach ($prefix in $prefixes[$id]) {
                if ($text.StartsWith($prefix, [StringComparison]::Ordinal)) { $known = $true; $result[$id] = 'FAIL' }
            }
        }
        if ($text.StartsWith('brak appWindowAttached dla netflix', [StringComparison]::Ordinal)) { $noAttach = $true }
        if (-not $known) { $unknown = $true }
    }
    # Without an appWindowAttached entry nothing names the window, so its visibility cannot be judged: FAIL (a COULD-NOT-RUN line would need a reason, and none fits; ticket 6.22).
    if ($noAttach -and $result['window'] -ceq 'PASS') { $result['window'] = 'FAIL' }
    # Nobody was asked: the sound needs a person (AD-22), and the reason keeps the exit code 1.
    if ($result['sound'] -ceq 'FAIL' -and -not $Asked) { $result['sound'] = 'NOT-APPLICABLE'; $why['sound'] = 'needs-person' }
    # A reason that no step knows must not vanish: each step that is not FAIL becomes FAIL.
    if ($unknown) { foreach ($id in $Steps) { if ($result[$id] -cne 'FAIL') { $result[$id] = 'FAIL'; $why[$id] = '' } } }
    Write-StepResult -Id 'profile' -Result $result['profile'] -Reason $why['profile'] -Ledger $Ledger
    Write-StepResult -Id 'attached' -Result $result['attached'] -Reason $why['attached'] -Ledger $Ledger
    Write-StepResult -Id 'window' -Result $result['window'] -Reason $why['window'] -Ledger $Ledger
    Write-StepResult -Id 'address' -Result $result['address'] -Reason $why['address'] -Ledger $Ledger
    Write-StepResult -Id 'sound' -Result $result['sound'] -Reason $why['sound'] -Ledger $Ledger
}

function Get-LatestLogPath {
    if (-not [string]::IsNullOrWhiteSpace($LogPath)) { return $LogPath }
    return (Get-ChildItem -LiteralPath $LogsDir -Filter 'mediastation-*.jsonl' -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime | Select-Object -Last 1).FullName
}

function Get-EdgeProfileProcesses {
    $rows = @()
    try { $cim = @(Get-CimInstance Win32_Process -Filter "Name='msedge.exe'") } catch { return @() }
    foreach ($p in $cim) {
        if ([string]::IsNullOrWhiteSpace($p.CommandLine)) { continue }
        $match = [regex]::Match($p.CommandLine, '(?i)--user-data-dir=(?:"([^"]+)"|([^\s]+))')
        if (-not $match.Success) { continue }
        $profile = if ($match.Groups[1].Success) { $match.Groups[1].Value } else { $match.Groups[2].Value }
        $proc = Get-Process -Id $p.ProcessId -ErrorAction SilentlyContinue
        $hwnd = if ($null -eq $proc) { 0 } else { $proc.MainWindowHandle.ToInt64() }
        [bool]$visible = $false
        if ($hwnd -ne 0) { $visible = [NetflixPreflight.Native]::IsWindowVisible([IntPtr]$hwnd) }
        $rows += [pscustomobject]@{ Name = 'msedge'; Id = [int]$p.ProcessId; ProfileDir = $profile; Hwnd = $hwnd; Visible = $visible; Title = if ($null -eq $proc) { '' } else { $proc.MainWindowTitle } }
    }
    return $rows
}

function Invoke-Preflight {
    $path = Get-LatestLogPath
    $entries = if ([string]::IsNullOrWhiteSpace($path)) { @() } else { @(Read-JsonLines $path) }
    $processes = @(Get-EdgeProfileProcesses)
    $confirmed = [bool]$PlaybackConfirmed
    if (-not $confirmed -and -not $NonInteractive) {
        $answer = Read-Host 'Is netflix.com signed in, visible, and playing audible media? (y/n)'
        $confirmed = $answer -match '^(?i:y|yes|t|tak)$'
    }
    $requiredProfile = Normalize-PathText (Join-Path $env:LOCALAPPDATA 'MediaStation\profiles\netflix')
    $result = Test-NetFlixPreflightState -Entries $entries -Processes $processes -ExpectedProfile $requiredProfile -Playback $confirmed
    if ((Normalize-PathText $ProfileDir) -ne $requiredProfile) {
        $result.reasons = @($result.reasons) + 'ProfileDir musi wskazywac profiles\\netflix'
        $result.ready = $false
    }
    $result | Add-Member -NotePropertyName computer -NotePropertyValue $env:COMPUTERNAME
    $result | ConvertTo-Json -Depth 5
    Write-PreflightSteps -Reasons @($result.reasons) -Asked ([bool]$PlaybackConfirmed -or -not $NonInteractive) -Ledger $stepLedger
    if ($result.ready) { exit 0 }
    exit 1
}

if ($SelfTest) {
    $okEntries = @(
        [pscustomobject]@{ msg = 'appWindowAttached'; data = [pscustomobject]@{ appId='netflix'; hwnd=100; rootPid=7 } },
        [pscustomobject]@{ msg = 'appLaunch'; data = [pscustomobject]@{ appId='netflix'; url='https://www.netflix.com/watch/123' } },
        [pscustomobject]@{ msg = 'audioRuleApplied'; data = [pscustomobject]@{ muted=$false; sessions=0 } }
    )
    $okProc = @([pscustomobject]@{ Name='msedge'; Id=7; ProfileDir='C:\profiles\netflix'; Hwnd=100; Visible=$true; Title='netflix.com - Edge' })
    $failures = 0
    $caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    function Assert-Case {
        param([string]$Name, [bool]$Ok, [string]$Detail = '')
        if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $caseLedger }
        else { $script:failures++; Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $caseLedger }
    }
    $good = Test-NetFlixPreflightState -Entries $okEntries -Processes $okProc -ExpectedProfile 'C:\profiles\netflix' -Playback $true
    Assert-Case 'state: a ready state is ready' ([bool]$good.ready) "ready $($good.ready), reasons: $($good.reasons -join '; ')"
    $bad = Test-NetFlixPreflightState -Entries @($okEntries[2]) -Processes @() -ExpectedProfile 'C:\profiles\netflix' -Playback $false
    Assert-Case 'state: no process, no attach and no confirmation is blocked' (-not $bad.ready -and $bad.reasons.Count -ge 2) "ready $($bad.ready), $($bad.reasons.Count) reason(s): $($bad.reasons -join '; ')"
    $wrongTitle = @([pscustomobject]@{ Name='msedge'; Id=7; ProfileDir='C:\profiles\netflix'; Hwnd=100; Visible=$true; Title='example.com - Edge' },
        [pscustomobject]@{ Name='msedge'; Id=8; ProfileDir='C:\profiles\netflix'; Hwnd=200; Visible=$true; Title='netflix.com - Edge' })
    $wrong = Test-NetFlixPreflightState -Entries $okEntries -Processes $wrongTitle -ExpectedProfile 'C:\profiles\netflix' -Playback $true
    Assert-Case 'state: Netflix evidence from a different window is not accepted' (-not $wrong.ready) "ready $($wrong.ready), reasons: $($wrong.reasons -join '; ')"

    # AD-22: the STEP lines of Write-PreflightSteps for the reasons of the artificial states, read back from its output (`6>&1`) and counted by Get-StepLineProblems against $Steps.
    # -Tail is the end of the line of each step, in the order of $Steps (for example 'PASS').
    function Assert-StepLines {
        param([string]$Name, [string[]]$Reasons, [bool]$Asked, [string[]]$Tail)
        $ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        $lines = @(& { Write-PreflightSteps -Reasons $Reasons -Asked $Asked -Ledger $ledger } 6>&1 | ForEach-Object { [string]$_ })
        $expected = @(for ($i = 0; $i -lt $Steps.Count; $i++) { "STEP $($Steps[$i]) $($Tail[$i])" })
        $stepProblems = @(Get-StepLineProblems -Lines $lines -Steps $Steps)
        Assert-Case $Name ((($lines -join "`n") -ceq ($expected -join "`n")) -and $stepProblems.Count -eq 0) "STEP lines [$($lines -join ' | ')], expected [$($expected -join ' | ')], problems [$($stepProblems -join ' | ')]"
    }
    $notConfirmed = Test-NetFlixPreflightState -Entries $okEntries -Processes $okProc -ExpectedProfile 'C:\profiles\netflix' -Playback $false
    $hiddenProc = @([pscustomobject]@{ Name='msedge'; Id=7; ProfileDir='C:\profiles\netflix'; Hwnd=100; Visible=$false; Title='netflix.com - Edge' })
    $hidden = Test-NetFlixPreflightState -Entries $okEntries -Processes $hiddenProc -ExpectedProfile 'C:\profiles\netflix' -Playback $true
    $wrongProfile = @($good.reasons) + 'ProfileDir musi wskazywac profiles\\netflix'
    Assert-StepLines 'steps: a ready state' @($good.reasons) $true @('PASS', 'PASS', 'PASS', 'PASS', 'PASS')
    Assert-StepLines 'steps: no process, no attach and nobody asked' @($bad.reasons) $false @('FAIL', 'FAIL', 'FAIL', 'FAIL', 'NOT-APPLICABLE needs-person')
    Assert-StepLines 'steps: the person did not confirm' @($notConfirmed.reasons) $true @('PASS', 'PASS', 'PASS', 'PASS', 'FAIL')
    Assert-StepLines 'steps: Netflix evidence from a different window' @($wrong.reasons) $true @('PASS', 'PASS', 'PASS', 'FAIL', 'PASS')
    Assert-StepLines 'steps: a hidden window' @($hidden.reasons) $true @('PASS', 'PASS', 'FAIL', 'PASS', 'PASS')
    Assert-StepLines 'steps: a wrong ProfileDir' $wrongProfile $true @('FAIL', 'PASS', 'PASS', 'PASS', 'PASS')
    Assert-StepLines 'steps: an unknown reason' @('x') $true @('FAIL', 'FAIL', 'FAIL', 'FAIL', 'FAIL')

    if ($failures -gt 0) { Write-Host "$failures self-test case(s) failed"; exit 1 }
    Write-Host 'self-test OK'
    exit 0
}

Invoke-Preflight
