<#
.SYNOPSIS
    Stories 7.22 and 7.23 check: `MediaStation.exe --smoke <appId>` as a real process, on the Release publish and the real config.

.DESCRIPTION
    Windows PowerShell, no elevation. The script only reads `apps.json`, and it needs no key input. Steps:
      1. `--smoke " "` and `--smoke "a b"`: code 2, `invalidArguments` with the kebab-case reason, no `instanceRejected`.
      2. An app outside `apps.json` and `moonlight-pc`: code 8, one `smokeReport` with `unknownApp` / `notWebApp`, no
         `browserHostEnabled`, no `appLaunch`, no new browser on a MediaStation profile. With no `apps.json` or no such
         entry the step is skipped with the reason.
      3. While the main instance runs: `--smoke netflix` gives code 3 with `instanceRejected {mode: smoke}` and no browser,
         `--smoke "a b"` still gives code 2 (the mutex is not read for bad arguments), and the instance stays alive.
      4. After it closes: -LiveRuns runs of `--smoke netflix` in a row, each with code 0, one `appLaunch` and, in this order,
         `appWindowAttached`, `pageHello {service: netflix, webdriver: false}`,
         `pageScreen profiles` (only when the report says `profileGate: shown`), `pageActionDelivered`, `pageScreen watch`,
         then `pagePlayback playing` and `pageMedia` with `height >= 1080` in either order, `pagePlayback paused`,
         `pageBackResult {handled: true}`, the last `pageBackResult {handled: false}`, `smokeReport {passed: true}` with a
         non-empty `keySystem`, `maxHeight >= 1080` and the steps of its `profileGate`, and `stop {exitCode: 0}`; the
         `appLaunch` is followed by its completed `windowCommand ActivateWindow` (in any order with `pageHello`), no process is left on `profiles\netflix` and there is
         no `warn` or `error`. A screenshot is taken as soon as the check sees the first `pageScreen watch` of the run (the
         video area of DRM content may be black). A run that fails with `navigationStuck` or `navigationTimeout` gets one more
         problem naming its `lastScreen` and the `target` of every `pageActionResult` of the last screen visit, which starts at
         the last `pageScreen` named `lastScreen` that differs from the one before it, so a screen logged while the browser
         stops does not count (what each OK on that screen hit, a kind of element only:
         no titles, addresses or account data). A run that fails with `unexpectedScreen` or `errorScreen` gets no OK on
         that screen, so its problem names the targets of the visit before it ("OK targets on the screen before
         '<lastScreen>'"), and none when no screen came before (DW-163). The screenshot is in physical pixels (DW-139).
    Netflix sometimes skips the profile gate (remembered profile), and the gate comes back unpredictably on Netflix's side:
    neither a restart alone, nor a session through `/watch` and `prepareClose`, nor a 35 min pause restored it (17 starts,
    UM760, 2026-11-05). The user decided (2026-11-05) that such a run passes without the `profile` step:
      - `profileGate: shown`: steps `window,hello,profile,play,quality,pause,back,stop`, `pageScreen profiles` followed by
        `pageActionDelivered`;
      - `profileGate: skipped`: steps `window,hello,play,quality,pause,back,stop`.
    Any other value, or none, in a passed report is a problem. The verdict names the runs without the gate, and when no
    run had it a remark says that the `profile` step was not checked live; the epic acceptance on UM760 checks it.
    A run picks the highlighted profile, plays the first card of `/browse` for about a second, pauses it with OK and backs
    out to `/browse`. The account is real: the position of that title moves by about a second per run.

    The run waits for `foreground.lock` of the pause measurement to be free before the "MediaStation is already running" test
    (DW-184): gone, naming a dead pid or a pid that started after the lock, or an unreadable file older than 5 s
    (`Wait-ForegroundLock` in `tools/MediaStation.Checks.psm1`). A lock still held after -LockWaitMinutes is could not run
    (exit 2) before any step. Steps 3 and 4 check it again before each live run. A browser already on `profiles\netflix`, a busy
    CDP port, a lock taken again meanwhile, a Netflix `limit` screen (`failure: limit`) or a missing Netflix session
    (`failure: errorScreen` with `profileGate: null`) behind a failed run make them not applicable, with the reason, and
    end the live runs. Steps 1 and 2 still run then.

    Evidence goes to `logs\smoke-evidence-<ts>`: `steps.jsonl` (with `keySystem`, `maxHeight` and `profileGate`, no
    titles or ids), one log slice per process and `watching-<n>.png` per live run.
    Exit code: 0 = PASS, 1 = FAIL, 2 = not applicable, skipped or could not run, with the reason named in the verdict.

.PARAMETER Publish
    Runs `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` first.

.PARAMETER LiveRuns
    Live `--smoke netflix` runs of step 4, one straight after the other (default 2).

.PARAMETER RunSeconds
    Budget of one `--smoke` process. The longest path is about 289 s: 60 (hello) + 60 (navigation) + 90 (playback) + 9 (pause)
    + 22 (back) + 3 (prepareClose) + 45 (stop at the `stoppingTimeout` of UM760), hence 360.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1 -Publish
#>
param(
    [switch]$Publish,
    [string]$MediaStation = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [string]$LockPath = (Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'),
    [ValidateRange(0, 1440)][int]$LockWaitMinutes = 30,
    [ValidateRange(30, 900)][int]$RunSeconds = 360,
    [ValidateRange(1, 10)][int]$LiveRuns = 2,
    [string]$EvidenceDir = ''
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
Set-ChecksPSModulePath

$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
}

$LiveAppId = 'netflix'
$MissingAppId = 'smoke-check-absent'
$MoonlightAppId = 'moonlight-pc'
$profilesRoot = Join-Path $env:LOCALAPPDATA 'MediaStation\profiles'
$profileDir = Join-Path $profilesRoot $LiveAppId
$appsPath = Join-Path $env:LOCALAPPDATA 'MediaStation\config\apps.json'
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('smoke-evidence-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')) } else { $EvidenceDir }
$stepsJsonl = Join-Path $evidenceDir 'steps.jsonl'
$utf8 = New-Object System.Text.UTF8Encoding $false
Set-CheckContext -LogsDir $LogsDir -EvidenceDir $evidenceDir -EvidenceJsonl $stepsJsonl -LockPath $LockPath -LockWaitMinutes $LockWaitMinutes

$failures = New-Object System.Collections.Generic.List[string]
$notApplicable = New-Object System.Collections.Generic.List[string]
$remarks = New-Object System.Collections.Generic.List[string]
$main = $null
$liveStarted = $false
$liveGateShown = New-Object System.Collections.Generic.List[string]
$liveGateSkipped = New-Object System.Collections.Generic.List[string]

function Stop-CouldNotRun { param([string]$Reason) Write-Host "VERDICT could not run: $Reason" -ForegroundColor Yellow; exit 2 }

function New-Found { return , (New-Object System.Collections.Generic.List[string]) }

function Complete-Step {
    # One record per step: pass, fail, notApplicable or skipped, always with what was seen.
    param([string]$Name, [System.Collections.Generic.List[string]]$Found, [string]$Status = '', [string]$Reason = '', [object]$Detail = $null)
    if ($Status.Length -eq 0) { $Status = if ($Found.Count -gt 0) { 'fail' } else { 'pass' } }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = $Name; status = $Status; reason = $Reason; problems = @($Found); detail = $Detail })
    $suffix = if ($Reason.Length -gt 0) { ": $Reason" } else { '' }
    Note ("{0}: {1}{2}" -f $Name, $Status, $suffix)
    if ($null -ne $Found) { foreach ($problem in $Found) { $failures.Add("${Name}: $problem"); Note "  PROBLEM: $problem" } }
    if ($Status -eq 'notApplicable') { $notApplicable.Add("${Name}: $Reason") }
    if ($Status -eq 'skipped') { $notApplicable.Add("${Name} (skipped): $Reason") }
}

function Save-RunLog {
    param([string]$Name, [int]$ProcessId)
    [System.IO.File]::WriteAllLines((Join-Path $evidenceDir ("run-$Name.jsonl")), [string[]]@(Get-RunEntries -ProcessId $ProcessId -ThroughOtherStarts -Raw), $utf8)
}

function Get-MediaStationBrowsers {
    # Browsers on a MediaStation profile; the user's own Edge and foreign browsers do not count.
    param([string]$Under = $profilesRoot)
    return @(Get-CimInstance Win32_Process -Filter "Name='msedge.exe' OR Name='chrome.exe'" |
        Where-Object { $_.CommandLine -and $_.CommandLine.Replace('"', '').IndexOf("--user-data-dir=$Under", [StringComparison]::OrdinalIgnoreCase) -ge 0 } |
        ForEach-Object { [int]$_.ProcessId })
}

function Start-App {
    # Process.Start and not Start-Process: an argument with a space stays one argument, and ExitCode is always readable.
    param([string]$Arguments)
    $info = New-Object System.Diagnostics.ProcessStartInfo
    $info.FileName = $MediaStation
    $info.Arguments = $Arguments
    $info.UseShellExecute = $false
    $info.WorkingDirectory = Split-Path -Parent $MediaStation
    return [System.Diagnostics.Process]::Start($info)
}

function Invoke-App {
    # $While runs every 500 ms with the process while it lives (e.g. a screenshot at a log entry).
    param([string]$Arguments, [string]$Name, [scriptblock]$While = $null)
    $process = Start-App -Arguments $Arguments
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($RunSeconds)
    $finished = $false
    while (-not $finished -and [DateTimeOffset]::UtcNow -lt $deadline) {
        $finished = $process.WaitForExit(500)
        if (-not $finished -and $null -ne $While) { try { & $While $process } catch { Note "while-hook failed: $($_.Exception.Message)" } }
    }
    if (-not $finished) { $finished = $process.WaitForExit(0) }
    if (-not $finished) { try { $process.Kill() } catch { } }
    $code = if ($finished) { $process.ExitCode } else { $null }
    Note ("{0} [{1}] -> code {2}" -f $Arguments, $process.Id, $code)
    Save-RunLog -Name $Name -ProcessId $process.Id
    return [pscustomobject]@{ Id = $process.Id; Code = $code; Arguments = $Arguments }
}

function Test-Exit {
    # The code of the process and the `stop` entry with the same code.
    param([object]$Run, [int]$Code, [System.Collections.Generic.List[string]]$Found)
    if ($Run.Code -ne $Code) { $Found.Add("$($Run.Arguments): code '$($Run.Code)', expected $Code") }
    $stops = @(Get-RunEntries -ThroughOtherStarts -ProcessId $Run.Id -Msg 'stop')
    if ($stops.Count -ne 1) { $Found.Add("$($Run.Arguments): $($stops.Count) stop entries, expected 1") }
    elseif ($stops[0].data.exitCode -ne $Code) { $Found.Add("$($Run.Arguments): stop exitCode $($stops[0].data.exitCode), expected $Code") }
}

function Test-NoBrowser {
    param([object]$Run, [object[]]$Before, [System.Collections.Generic.List[string]]$Found)
    foreach ($msg in @('appLaunch', 'browserHostEnabled')) {
        $count = @(Get-RunEntries -ThroughOtherStarts -ProcessId $Run.Id -Msg $msg).Count
        if ($count -ne 0) { $Found.Add("$($Run.Arguments): $msg x$count, expected none") }
    }
    $new = @(Get-MediaStationBrowsers | Where-Object { $Before -notcontains $_ })
    if ($new.Count -ne 0) { $Found.Add("$($Run.Arguments): new browser processes $($new -join ',')") }
}

function Test-BadArgument {
    param([string]$Arguments, [string]$Name, [System.Collections.Generic.List[string]]$Found)
    $run = Invoke-App -Arguments $Arguments -Name $Name
    Test-Exit -Run $run -Code 2 -Found $Found
    $entries = @(Get-RunEntries -ThroughOtherStarts -ProcessId $run.Id -Msg 'invalidArguments')
    if ($entries.Count -ne 1) { $Found.Add("${Arguments}: $($entries.Count) invalidArguments entries, expected 1") }
    elseif ([string]$entries[0].data.reason -notmatch 'kebab-case') { $Found.Add("${Arguments}: reason '$($entries[0].data.reason)' does not name kebab-case") }
    foreach ($msg in @('instanceRejected', 'smokeReport')) {
        $count = @(Get-RunEntries -ThroughOtherStarts -ProcessId $run.Id -Msg $msg).Count
        if ($count -ne 0) { $Found.Add("${Arguments}: $msg x$count, expected none") }
    }
}

function Test-Rejected {
    param([string]$AppId, [string]$Failure, [string]$Name, [string]$RunLog)
    $found = New-Found
    $before = @(Get-MediaStationBrowsers)
    $run = Invoke-App -Arguments "--smoke $AppId" -Name $RunLog
    Test-Exit -Run $run -Code 8 -Found $found
    Test-NoBrowser -Run $run -Before $before -Found $found
    $reports = @(Get-RunEntries -ThroughOtherStarts -ProcessId $run.Id -Msg 'smokeReport')
    if ($reports.Count -ne 1) { $found.Add("$($reports.Count) smokeReport entries, expected 1") }
    else {
        if ($reports[0].data.failure -cne $Failure) { $found.Add("smokeReport failure '$($reports[0].data.failure)', expected $Failure") }
        if ($reports[0].data.passed -ne $false) { $found.Add('smokeReport passed is not false') }
        if ($reports[0].data.exitCode -ne 8) { $found.Add("smokeReport exitCode $($reports[0].data.exitCode), expected 8") }
    }
    Complete-Step -Name $Name -Found $found -Detail ([ordered]@{ pid = $run.Id; code = $run.Code; report = @($reports | ForEach-Object { $_.data }) })
}

function Save-Screenshot {
    # The primary screen as PNG; the video area of DRM content may come out black, the window order still shows.
    # Physical pixels for the capture only, as Save-Evidence does: the thread DPI context -4 (per monitor v2) around it,
    # restored in `finally`, and the size from GetSystemMetrics (SM_CXSCREEN, SM_CYSCREEN); a DPI-unaware process gets
    # the top left quarter at 200% (DW-139). The type comes from the imported module.
    param([string]$Path)
    Add-Type -AssemblyName System.Drawing
    $native = [MediaStationChecks.Native]
    $dpiBefore = [IntPtr]::Zero
    try {
        $dpiBefore = $native::SetThreadDpiAwarenessContext([IntPtr](-4))
        # Zero is a failed call: the capture would be DPI-virtualized again, so it is an error (shotError), not a quarter of the screen.
        if ($dpiBefore -eq [IntPtr]::Zero) { throw 'SetThreadDpiAwarenessContext failed, so the screenshot would be DPI-virtualized (DW-139)' }
        $width = $native::GetSystemMetrics(0)
        $height = $native::GetSystemMetrics(1)
        $bitmap = New-Object System.Drawing.Bitmap $width, $height
        try {
            $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
            try { $graphics.CopyFromScreen(0, 0, 0, 0, (New-Object System.Drawing.Size($width, $height))) } finally { $graphics.Dispose() }
            $bitmap.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
        } finally { $bitmap.Dispose() }
    }
    finally { if ($dpiBefore -ne [IntPtr]::Zero) { [void]$native::SetThreadDpiAwarenessContext($dpiBefore) } }
}

function Find-InOrder {
    # Index of the first entry after $After that matches $Match, or -1.
    param([object[]]$Entries, [int]$After, [scriptblock]$Match)
    for ($i = $After + 1; $i -lt $Entries.Count; $i++) { if (& $Match $Entries[$i]) { return $i } }
    return -1
}

function Get-LiveBlocker {
    # The lock wait of the module (AGENTS.md: free when gone, dead, reused or an old unreadable file), then the profile and the port.
    param([int]$CdpPort)
    $lockReason = Wait-ForegroundLock
    if ($lockReason) { return $lockReason }

    $held = @(Get-MediaStationBrowsers -Under $profileDir)
    if ($held.Count -gt 0) { return "a browser already holds $profileDir (pids $($held -join ','))" }
    if (@(Get-NetTCPConnection -LocalPort $CdpPort -State Listen -ErrorAction SilentlyContinue).Count -gt 0) { return "CDP port $CdpPort is already listening" }
    return $null
}

function Find-FirstWatch {
    # The first `pageScreen watch` of the run, or -1: a run plays once, with the profile gate or without it.
    param([object[]]$Entries)
    return Find-InOrder -Entries $Entries -After -1 -Match { param($e) $e.msg -ceq 'pageScreen' -and $e.data.name -ceq 'watch' }
}

function Find-Sequence {
    # Walks $Steps in log order after $After and returns the index of the last match; a missing step is a problem and the
    # walk goes on from the previous match.
    param([object[]]$Entries, [int]$After, [object[]]$Steps, [System.Collections.Generic.List[string]]$Found, [string]$Label)
    $previous = $After
    foreach ($step in $Steps) {
        $at = Find-InOrder -Entries $Entries -After $previous -Match $step.match
        if ($at -lt 0) { $Found.Add("no $($step.name) after the previous step of $Label") } else { $previous = $at }
    }
    return $previous
}

function Get-LastScreenTargets {
    # The `target` of every `pageActionResult` of the last screen visit of the run, in log order: what the OKs on the screen the
    # run ended on hit. The visit starts at the last `pageScreen`, skipping back over a `pageScreen` equal (name and root) to the one
    # before it, because SmokeFlow ignores such a repeat and keeps counting the OKs of that visit. SmokeFlow stops reading screens
    # at the failure, so with -LastScreen (the report's `lastScreen`) the trailing `pageScreen` entries of another name, logged while
    # the browser stopped (a late modal), are skipped. Only the kind of element leaves the page (AD-6), so nothing else is read.
    # -PreviousVisit gives the targets of the visit before that one instead, up to the `pageScreen` that started it: a run that
    # fails on arrival (`unexpectedScreen`, `errorScreen`) gets no OK on its last screen, so what led there is the OK of the
    # screen before (DW-163). Its own repeats are skipped the same way. Without a screen before, there is no such visit: $null.
    # A -LastScreen that no `pageScreen` of the log carries gives $null in both modes (DW-210), never the last screen of another name.
    param([object[]]$Entries, [string]$LastScreen = '', [switch]$PreviousVisit)
    $screens = @(for ($i = 0; $i -lt $Entries.Count; $i++) { if ($Entries[$i].msg -ceq 'pageScreen') { $i } })
    $sameAsBefore = { param([int]$At) $Entries[$screens[$At]].data.name -ceq $Entries[$screens[$At - 1]].data.name -and $Entries[$screens[$At]].data.root -eq $Entries[$screens[$At - 1]].data.root }
    $from = 0
    $to = $Entries.Count
    # No pageScreen at all carries no -LastScreen either (DW-210): no targets, not every target of the log.
    if ($screens.Count -eq 0 -and $LastScreen.Length -gt 0) { return $null }
    if ($screens.Count -gt 0) {
        $k = $screens.Count - 1
        if ($LastScreen.Length -gt 0) {
            $j = $k
            while ($j -ge 0 -and $Entries[$screens[$j]].data.name -cne $LastScreen) { $j-- }
            # The screen the run ended on is not in the log, so which visit it was, and which came before it, is not known: no
            # targets rather than those of another screen (DW-210; the caller words it).
            if ($j -lt 0) { return $null }
            $k = $j
        }
        while ($k -gt 0 -and (& $sameAsBefore $k)) { $k-- }
        $from = $screens[$k] + 1
        if ($PreviousVisit) {
            if ($k -eq 0) { return $null }
            $p = $k - 1
            while ($p -gt 0 -and (& $sameAsBefore $p)) { $p-- }
            $to = $screens[$k]
            $from = $screens[$p] + 1
        }
    }
    elseif ($PreviousVisit) { return $null }
    return , @(for ($i = $from; $i -lt $to; $i++) { if ($Entries[$i].msg -ceq 'pageActionResult') { [string]$Entries[$i].data.target } })
}

function Test-LiveRun {
    # One live `--smoke netflix` run as step `live run <n>`; returns $false when the account makes the next run pointless.
    param([int]$Index)
    $found = New-Found
    $screenshot = Join-Path $evidenceDir "watching-$Index.png"
    $script:shot = $null
    $script:shotError = $null
    $liveStartedAt = [DateTimeOffset]::UtcNow
    $live = Invoke-App -Arguments "--smoke $LiveAppId" -Name "live-$Index" -While {
        param($process)
        if ($null -ne $script:shot -or $null -ne $script:shotError) { return }
        # At once on `pageScreen watch`: pause and Back follow `playing` within ~1 s (UM760, 2026-11-05), so the earlier
        # 1.5 s delay showed `/browse` again.
        if ((Find-FirstWatch -Entries @(Get-RunEntries -ThroughOtherStarts -ProcessId $process.Id)) -ge 0) {
            try {
                Save-Screenshot -Path $screenshot
                $script:shot = $screenshot
                Note "screenshot while watching: $screenshot"
            } catch {
                $script:shotError = $_.Exception.Message
                Note "screenshot failed: $($script:shotError)"
            }
        }
    }
    $liveSeconds = [Math]::Round(([DateTimeOffset]::UtcNow - $liveStartedAt).TotalSeconds, 1)
    $entries = @(Get-RunEntries -ThroughOtherStarts -ProcessId $live.Id)
    $reports = @($entries | Where-Object { $_.msg -ceq 'smokeReport' })
    $report = if ($reports.Count -eq 1) { $reports[0].data } else { $null }
    $gateValue = if ($null -ne $report) { $report.profileGate } else { $null }
    $skipped = $gateValue -ceq 'skipped'
    $naReason = $null
    if ($live.Code -ne 0 -and $null -ne $report) {
        if ($report.failure -ceq 'limit') { $naReason = "the Netflix limit screen is showing: code $($live.Code)" }
        elseif ($report.failure -ceq 'errorScreen' -and $null -eq $gateValue) { $naReason = "no Netflix session (error screen before the profile gate): code $($live.Code)" }
    }
    $detail = [ordered]@{ pid = $live.Id; code = $live.Code; seconds = $liveSeconds; keySystem = $report.keySystem; maxHeight = $report.maxHeight; profileGate = $gateValue; report = $report }
    if ($null -ne $naReason) {
        Complete-Step -Name "live run $Index" -Found (New-Found) -Status 'notApplicable' -Reason $naReason -Detail $detail
        return $false
    }

    Test-Exit -Run $live -Code 0 -Found $found

    # The full pass in log order; every match must come after the previous one. `playing` and `pageMedia` both follow
    # `watch` in either order (the page sends `media` first on the same check), and `paused` follows the later of them.
    # Without the gate (`profileGate: skipped`) the pass is the same minus `pageScreen profiles`.
    # (PowerShell names ignore case: no `$index` here, it would overwrite `$Index`.)
    $isWatch = { param($e) $e.msg -ceq 'pageScreen' -and $e.data.name -ceq 'watch' }
    $isProfiles = { param($e) $e.msg -ceq 'pageScreen' -and $e.data.name -ceq 'profiles' }
    $window = @{ name = 'appWindowAttached'; match = { param($e) $e.msg -ceq 'appWindowAttached' } }
    $hello = @{ name = 'pageHello {webdriver:false}'; match = { param($e) $e.msg -ceq 'pageHello' -and $e.data.webdriver -eq $false } }
    $gate = @{ name = 'pageScreen profiles'; match = $isProfiles }
    $action = @{ name = 'pageActionDelivered'; match = { param($e) $e.msg -ceq 'pageActionDelivered' } }
    $watch = @{ name = 'pageScreen watch'; match = $isWatch }
    # `ActivateWindow` runs on the WindowManager thread next to `hello`, so it is checked after `appLaunch` below, not here.
    $before = if ($skipped) { @($window, $hello, $action, $watch) } else { @($window, $hello, $gate, $action, $watch) }
    $playing = @(
        @{ name = 'pagePlayback playing'; match = { param($e) $e.msg -ceq 'pagePlayback' -and $e.data.state -ceq 'playing' } },
        @{ name = 'pageMedia height>=1080'; match = { param($e) $e.msg -ceq 'pageMedia' -and [int]$e.data.height -ge 1080 } }
    )
    $after = @(
        @{ name = 'pagePlayback paused'; match = { param($e) $e.msg -ceq 'pagePlayback' -and $e.data.state -ceq 'paused' } },
        @{ name = 'pageBackResult true'; match = { param($e) $e.msg -ceq 'pageBackResult' -and $e.data.handled -eq $true } },
        @{ name = 'pageBackResult false'; match = { param($e) $e.msg -ceq 'pageBackResult' -and $e.data.handled -eq $false } },
        @{ name = 'smokeReport'; match = { param($e) $e.msg -ceq 'smokeReport' } },
        @{ name = 'stop'; match = { param($e) $e.msg -ceq 'stop' } }
    )
    $previous = Find-Sequence -Entries $entries -After -1 -Steps $before -Found $found -Label 'the full pass'
    $watchAt = $previous
    foreach ($step in $playing) {
        $at = Find-InOrder -Entries $entries -After $watchAt -Match $step.match
        if ($at -lt 0) { $found.Add("no $($step.name) after pageScreen watch") } elseif ($at -gt $previous) { $previous = $at }
    }
    [void](Find-Sequence -Entries $entries -After $previous -Steps $after -Found $found -Label 'the full pass')
    $backs = @($entries | Where-Object { $_.msg -ceq 'pageBackResult' })
    if ($backs.Count -gt 0 -and $backs[-1].data.handled -ne $false) { $found.Add('the last pageBackResult is not handled:false') }

    # One browser per run, and its window comes to the front (AD-15).
    $launches = @(for ($i = 0; $i -lt $entries.Count; $i++) { if ($entries[$i].msg -ceq 'appLaunch') { $i } })
    if ($launches.Count -ne 1) { $found.Add("$($launches.Count) appLaunch entries, expected 1") }
    elseif ((Find-InOrder -Entries $entries -After $launches[0] -Match { param($e) $e.msg -ceq 'windowCommand' -and $e.data.type -ceq 'ActivateWindow' -and $e.data.result -ceq 'completed' }) -lt 0) {
        $found.Add('no completed windowCommand ActivateWindow after the browser start')
    }

    $hellos = @($entries | Where-Object { $_.msg -ceq 'pageHello' })
    foreach ($hello in $hellos) {
        if ($hello.data.service -cne $LiveAppId) { $found.Add("pageHello service '$($hello.data.service)'") }
        if ($hello.data.webdriver -ne $false) { $found.Add("pageHello webdriver=$($hello.data.webdriver), expected false") }
    }

    if ($null -eq $report) { $found.Add("$($reports.Count) smokeReport entries, expected 1") }
    else {
        if ($report.passed -ne $true) { $found.Add('smokeReport passed is not true: ' + ($report | ConvertTo-Json -Compress)) }
        $expectedSteps = if ($skipped) { 'window,hello,play,quality,pause,back,stop' } else { 'window,hello,profile,play,quality,pause,back,stop' }
        if (@($report.steps) -join ',' -cne $expectedSteps) { $found.Add("smokeReport steps '$(@($report.steps) -join ',')', expected $expectedSteps") }
        if ([string]::IsNullOrWhiteSpace([string]$report.keySystem)) { $found.Add('smokeReport has no keySystem') }
        if ($null -eq $report.maxHeight -or [int]$report.maxHeight -lt 1080) { $found.Add("smokeReport maxHeight '$($report.maxHeight)', expected >= 1080") }
        if ($report.passed -eq $true -and $gateValue -cne 'shown' -and $gateValue -cne 'skipped') { $found.Add("smokeReport profileGate '$gateValue', expected shown or skipped") }
        if ($report.failure -ceq 'navigationStuck' -or $report.failure -ceq 'navigationTimeout') {
            $targets = Get-LastScreenTargets -Entries $entries -LastScreen ([string]$report.lastScreen)
            if ($null -eq $targets) { $found.Add("$($report.failure) on lastScreen '$($report.lastScreen)': that screen is not in the log, OK targets unknown") }
            else {
                $detail['okTargets'] = $targets
                $listed = if ($targets.Count -gt 0) { $targets -join ',' } else { 'no pageActionResult' }
                $found.Add("$($report.failure) on lastScreen '$($report.lastScreen)': OK targets on that screen [$listed]")
            }
        }
        elseif ($report.failure -ceq 'unexpectedScreen' -or $report.failure -ceq 'errorScreen') {
            # The run failed on arrival, so the OKs that led there belong to the screen before (DW-163).
            $targets = Get-LastScreenTargets -Entries $entries -LastScreen ([string]$report.lastScreen) -PreviousVisit
            if ($null -ne $targets) {
                $detail['okTargets'] = $targets
                $listed = if ($targets.Count -gt 0) { $targets -join ',' } else { 'no pageActionResult' }
                $found.Add("$($report.failure) on lastScreen '$($report.lastScreen)': OK targets on the screen before '$($report.lastScreen)' [$listed]")
            }
        }
    }
    if ($null -eq $script:shot) {
        if ($null -ne $script:shotError) { $found.Add("the screenshot while watching failed: $($script:shotError)") }
        elseif ((Find-FirstWatch -Entries $entries) -lt 0) { $found.Add('no screenshot while watching: no pageScreen watch in the run') }
        else { $found.Add('no screenshot while watching: the process ended before the check saw pageScreen watch') }
    }
    foreach ($entry in @($entries | Where-Object { $_.level -in @('warn', 'error') })) {
        $found.Add("log $($entry.level): $($entry.msg) $($entry.data | ConvertTo-Json -Compress -Depth 4)")
    }

    if (-not (Wait-For -Seconds 10 -Condition { @(Get-MediaStationBrowsers -Under $profileDir).Count -eq 0 })) {
        $found.Add("processes left on $profileDir`: $(@(Get-MediaStationBrowsers -Under $profileDir) -join ',')")
    }

    if ($gateValue -ceq 'shown') { $script:liveGateShown.Add("live run $Index") }
    elseif ($skipped) { $script:liveGateSkipped.Add("live run $Index") }

    # No titles and no ids: the report and the hello carry none, and the playback entries stay in the log slice only.
    $detail['hello'] = @($hellos | ForEach-Object { $_.data })
    $detail['screenshot'] = $script:shot
    Complete-Step -Name "live run $Index" -Found $found -Detail $detail
    return $true
}

function Stop-Main {
    if ($null -eq $script:main -or $script:main.HasExited) { return }
    $script:main.Refresh()
    [void]$script:main.CloseMainWindow()
    if (-not $script:main.WaitForExit(8000)) {
        Note 'the main instance did not close within 8s; killing it'
        Stop-Process -Id $script:main.Id -Force -ErrorAction SilentlyContinue
        [void]$script:main.WaitForExit(5000)
    }
}

# --- Preflight ---

if ($Publish) {
    Note 'dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained'
    & dotnet publish (Join-Path $repoRoot 'src\MediaStation.App') -c Release -r win-x64 --self-contained
    if ($LASTEXITCODE -ne 0) { Stop-CouldNotRun "dotnet publish failed (exit $LASTEXITCODE)" }
}

if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun "MediaStation.exe not found: $MediaStation - publish Release first (or pass -Publish)" }
if (-not (Test-Path -LiteralPath (Join-Path (Split-Path -Parent $MediaStation) 'page\runtime.js'))) { Stop-CouldNotRun "the publish has no page\runtime.js next to $MediaStation" }
# The lock wait comes before the "already running" test (DW-184): while the pause measurement holds the lock, its own
# MediaStation is the one that runs, and the check waits for it instead of stopping at once.
$lockReason = Wait-ForegroundLock
if ($lockReason) { Stop-CouldNotRun $lockReason }
if (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun 'MediaStation is already running; close it and retry' }
Remove-Item Env:\MEDIASTATION_DEV_HARNESS -ErrorAction SilentlyContinue

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$board = Get-CimInstance Win32_BaseBoard
$system = Get-CimInstance Win32_ComputerSystem
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = 'machine'; computer = $env:COMPUTERNAME; board = $board.Product; model = $system.Model; exe = $MediaStation; sha256 = (Get-FileHash -LiteralPath $MediaStation -Algorithm SHA256).Hash })
Note ("machine {0} / {1} / {2}" -f $env:COMPUTERNAME, $board.Product, $system.Model)

$apps = @()
$configReason = ''
if (Test-Path -LiteralPath $appsPath) {
    try { $apps = @((Get-Content -LiteralPath $appsPath -Raw -Encoding UTF8 | ConvertFrom-Json).apps) }
    catch { $configReason = "apps.json does not parse: $($_.Exception.Message)" }
} else { $configReason = "$appsPath does not exist" }

try {
    # --- 1. Bad arguments ---
    $found = New-Found
    Test-BadArgument -Arguments '--smoke " "' -Name 'bad-space' -Found $found
    Test-BadArgument -Arguments '--smoke "a b"' -Name 'bad-inner-space' -Found $found
    Complete-Step -Name 'bad arguments' -Found $found

    # --- 2. Apps the mode cannot run ---
    if ($configReason.Length -gt 0) {
        Complete-Step -Name 'unknown app' -Found (New-Found) -Status 'skipped' -Reason $configReason
    } elseif (@($apps | Where-Object { $_.id -ceq $MissingAppId }).Count -gt 0) {
        Complete-Step -Name 'unknown app' -Found (New-Found) -Status 'skipped' -Reason "apps.json has an entry $MissingAppId"
    } else {
        Test-Rejected -AppId $MissingAppId -Failure 'unknownApp' -Name 'unknown app' -RunLog 'unknown-app'
    }

    if ($configReason.Length -gt 0) {
        Complete-Step -Name 'not web' -Found (New-Found) -Status 'skipped' -Reason $configReason
    } elseif (@($apps | Where-Object { $_.id -ceq $MoonlightAppId -and $_.type -cne 'web' }).Count -eq 0) {
        Complete-Step -Name 'not web' -Found (New-Found) -Status 'skipped' -Reason "apps.json has no non-web entry $MoonlightAppId"
    } else {
        Test-Rejected -AppId $MoonlightAppId -Failure 'notWebApp' -Name 'not web' -RunLog 'not-web'
    }

    # --- 3 and 4. The live steps ---
    $liveApp = @($apps | Where-Object { $_.id -ceq $LiveAppId -and $_.type -ceq 'web' }) | Select-Object -First 1
    $blocker = if ($configReason.Length -gt 0) { $configReason }
        elseif ($null -eq $liveApp) { "apps.json has no web entry $LiveAppId" }
        else { Get-LiveBlocker -CdpPort ([int]$liveApp.cdpPort) }

    if ($null -ne $blocker) {
        Complete-Step -Name 'live instance' -Found (New-Found) -Status 'notApplicable' -Reason $blocker
        Complete-Step -Name 'live run' -Found (New-Found) -Status 'notApplicable' -Reason $blocker
    } else {
        # A live main instance owns the mutex.
        $found = New-Found
        $main = Start-App -Arguments ''
        Note ("main instance pid {0}" -f $main.Id)
        if (-not (Wait-For -Seconds 30 -Condition { @(Get-RunEntries -ThroughOtherStarts -ProcessId $main.Id -Msg 'snapshotPublished').Count -ge 1 })) { throw 'the main instance gave no snapshotPublished within 30s' }

        $before = @(Get-MediaStationBrowsers)
        $rejected = Invoke-App -Arguments "--smoke $LiveAppId" -Name 'instance-held'
        Test-Exit -Run $rejected -Code 3 -Found $found
        Test-NoBrowser -Run $rejected -Before $before -Found $found
        $entries = @(Get-RunEntries -ThroughOtherStarts -ProcessId $rejected.Id -Msg 'instanceRejected')
        if ($entries.Count -ne 1) { $found.Add("$($entries.Count) instanceRejected entries, expected 1") }
        elseif ($entries[0].data.mode -cne 'smoke') { $found.Add("instanceRejected mode '$($entries[0].data.mode)', expected smoke") }
        if (@(Get-RunEntries -ThroughOtherStarts -ProcessId $rejected.Id -Msg 'smokeReport').Count -ne 0) { $found.Add('smokeReport after instanceRejected') }

        # Bad arguments end before the mutex, so a held mutex does not turn code 2 into code 3.
        Test-BadArgument -Arguments '--smoke "a b"' -Name 'bad-with-instance' -Found $found

        Start-Sleep -Seconds 2
        if ($main.HasExited) { $found.Add("the main instance exited with $($main.ExitCode)") }
        elseif (-not $main.Responding) { $found.Add('the main instance does not respond') }
        if (@(Get-RunEntries -ThroughOtherStarts -ProcessId $main.Id -Msg 'appLaunch').Count -ne 0) { $found.Add('the main instance launched an app') }
        Complete-Step -Name 'live instance' -Found $found -Detail ([ordered]@{ mainPid = $main.Id; code = $rejected.Code })

        Stop-Main
        Save-RunLog -Name 'main-instance' -ProcessId $main.Id
        $main = $null

        # The full passes on the real profile, one straight after the other. The pause measurement can take the lock while
        # the main instance or a previous run is on screen, so each run checks the blockers again.
        for ($n = 1; $n -le $LiveRuns; $n++) {
            $blocker = Get-LiveBlocker -CdpPort ([int]$liveApp.cdpPort)
            if ($null -ne $blocker) {
                Complete-Step -Name "live run $n" -Found (New-Found) -Status 'notApplicable' -Reason $blocker
                break
            }
            $liveStarted = $true
            if (-not (Test-LiveRun -Index $n)) { break }
        }
    }
}
catch {
    $failures.Add('run aborted: ' + $_.Exception.Message)
}
finally {
    Stop-Main
    if ($liveStarted) {
        foreach ($browserPid in @(Get-MediaStationBrowsers -Under $profileDir)) { & { $ErrorActionPreference = 'Continue'; & taskkill.exe /PID $browserPid /T /F 2>&1 | Out-Null } }
    }
}

if ($liveStarted) {
    $gateNote = $null
    if ($liveGateShown.Count -eq 0 -and $liveGateSkipped.Count -gt 0) {
        $gateNote = 'the profile step was not checked live: Netflix skipped the gate; the epic acceptance on UM760 checks it'
        $remarks.Add($gateNote)
    }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = 'profile gate'; liveRuns = $LiveRuns; shown = @($liveGateShown); skipped = @($liveGateSkipped); remark = $gateNote })
    Note ("profile gate shown in: {0}; skipped in: {1}" -f (@($liveGateShown) -join ', '), (@($liveGateSkipped) -join ', '))
}

Write-Host ''
Write-Host ('Evidence: ' + $evidenceDir)
foreach ($remark in $remarks) { Write-Host ('REMARK: ' + $remark) -ForegroundColor Yellow }
if ($failures.Count -gt 0) {
    Write-Host ('VERDICT FAIL ({0} problems)' -f $failures.Count) -ForegroundColor Red
    $failures | ForEach-Object { Write-Host ('  - ' + $_) }
    exit 1
}

if ($notApplicable.Count -gt 0) {
    Write-Host ('VERDICT not applicable or skipped: ' + ($notApplicable -join '; ')) -ForegroundColor Yellow
    exit 2
}

$gateText = if ($liveGateSkipped.Count -gt 0) { " (without the profile gate, which Netflix skipped: $($liveGateSkipped -join ', '); such a run passes without the profile step, which the epic acceptance on UM760 checks)" } else { '' }
Write-Host ("VERDICT PASS: --smoke rejects bad arguments before the mutex, respects a live instance, and $LiveRuns runs in a row pass the profile gate or its skip, play >= 1080p, pause, back out to browse, close the browser and exit 0" + $gateText + '.') -ForegroundColor Green
