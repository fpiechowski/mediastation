<#
.SYNOPSIS
    Stories 7.22 and 7.23 and ticket 11.8 check: `MediaStation.exe --smoke <appId>` as a real process, in a data root of its own.

.DESCRIPTION
    Windows PowerShell, no elevation. The check runs entirely in a data root of its own (ticket 11.8, AD-17): a copy of the
    Release publish under `<tmp>\app\current`, an `install.json` beside it that names `<tmp>\data`, a `config\` of its own
    (a `netflix` tile on `-CdpPort`, a `moonlight-pc` tile and the sample `input.json` and `settings.json`), and profiles and
    log under `<tmp>\data`. It never starts, locks or kills a browser on the user's `profiles\netflix`, never writes to the
    user's `config\`, never installs and never touches the Task Scheduler. It only reads the user's `profiles\netflix` (a copy
    for the live runs), the user's `apps.json` (the ports it must not use) and the user's log folder (to prove that no process of
    the check wrote to it). `<tmp>` is deleted at the end, with the copy of the account's cookies in it. Steps:
      1. `--smoke " "` and `--smoke "a b"`: code 2, `invalidArguments` with the kebab-case reason, no `instanceRejected`.
      2. An app outside the check's `apps.json` and `moonlight-pc`: code 8, one `smokeReport` with `unknownApp` / `notWebApp`, no
         `browserHostEnabled`, no `appLaunch`, no new browser on a profile of the check.
      3. Error codes (`error code 13 portInUse`, `error code 14 profileInUse`, `error code 12 cdpUnavailable`), each with one
         `--smoke netflix` process on an empty profile of the check, one `smokeReport` with the matching `errorCode`, `exitCode`
         and `stop {exitCode}`:
           - 13: a listener of the check on `127.0.0.1:<CdpPort>`; `browserStartFailed {reason: portInUse}`, no `appLaunch`;
           - 14: a browser of the check on the profile (port `<CdpPort>+1`); `browserStartFailed {reason: profileInUse}`, no
             `appLaunch`, and the processes of that profile are the same after the run (they are then killed by the check);
           - 12: `Local State` of the profile turns remote debugging off; one `appLaunch`, one `cdpUnavailable` with a
             `browserVersion`, and no browser is left on the profile of the check after the process ends.
         The assertions are `Get-ErrorCodeRunProblems`, which `-SelfTest` runs on synthetic entries.
      4. While the main instance of the check runs: `--smoke netflix` gives code 3 with `instanceRejected {mode: smoke}` and no
         browser, `--smoke "a b"` still gives code 2 (the mutex is not read for bad arguments), and the instance stays alive.
      5. After it closes: -LiveRuns runs of `--smoke netflix` in a row on a copy of the user's Netflix profile, each with code 0,
         one `appLaunch` and, in this order, `appWindowAttached`, `pageHello {service: netflix, webdriver: false}`,
         `pageScreen profiles` (only when the report says `profileGate: shown`), `pageActionDelivered`, `pageScreen watch`,
         then `pagePlayback playing` and `pageMedia` with `height >= 1080` or `width >= 1920` in either order,
         `pagePlayback paused`, `pageBackResult {handled: true}`, the last `pageBackResult {handled: false}`,
         `smokeReport {passed: true}` with a non-empty `keySystem`, `maxHeight >= 1080` or `maxWidth >= 1920`, equal
         `browserVersionExpected` and `browserVersionActual` (as `System.Version`) and the steps of its `profileGate`, and
         `stop {exitCode: 0}`; the `appLaunch` is followed by its completed `windowCommand ActivateWindow` (in any order with
         `pageHello`), no process is left on the profile of the check and there is no `warn` or `error` (`appIconMissing` excepted:
         the tiles of the check have no icon files). A screenshot is taken as soon as the check sees the first `pageScreen watch`
         of the run (the video area of DRM content may be black). A run that fails with `navigationStuck` or `navigationTimeout`
         gets one more problem naming its `lastScreen` and the `target` of every OK of the last screen visit, which starts at
         the last `pageScreen` named `lastScreen` that differs from the one before it, so a screen logged while the browser
         stops does not count. An OK belongs to the visit that holds its `pageActionDelivered`, and its `target` is the
         `pageActionResult` with the same `cmdId` anywhere in the log, so a late result is not counted on the next screen
         (DW-209). What each OK on that screen hit is a kind of element only: no titles, addresses or account data. A run that
         fails with `unexpectedScreen` or `errorScreen` gets no OK on that screen, so its problem names the targets of the visit
         before it ("OK targets on the screen before '<lastScreen>'"), and none when no screen came before (DW-163). The
         screenshot is in physical pixels (DW-139).
    Netflix sometimes skips the profile gate (remembered profile), and the gate comes back unpredictably on Netflix's side:
    neither a restart alone, nor a session through `/watch` and `prepareClose`, nor a 35 min pause restored it (17 starts,
    UM760, 2026-11-05). The user decided (2026-11-05) that such a run passes without the `profile` step:
      - `profileGate: shown`: steps `window,hello,profile,play,quality,pause,back,stop`, `pageScreen profiles` followed by
        `pageActionDelivered`;
      - `profileGate: skipped`: steps `window,hello,play,quality,pause,back,stop`.
    Any other value, or none, in a passed report is a problem. The verdict names the runs without the gate, and when no
    run had it a remark says that the `profile` step was not checked live; the epic acceptance on UM760 checks it.
    A run picks the highlighted profile, plays the first card of `/browse` for about a second, pauses it with OK and backs
    out to `/browse`. The account is real, and so is the copied profile: the position of that title moves by about a second per run.

    The run waits for `foreground.lock` of the pause measurement to be free before the "MediaStation is already running" test
    (DW-184): gone, naming a dead pid or a pid that started after the lock, or an unreadable file older than 5 s
    (`Wait-ForegroundLock` in `tools/MediaStation.Checks.psm1`). A lock still held after -LockWaitMinutes is could not run
    (exit 2) before any step. Step 3 checks the ports and the lock once for its three cases, and the live runs of step 5 check
    them again before each run. A browser of the user on `profiles\netflix`, a busy
    CDP port, a lock taken again meanwhile, no Netflix profile to copy, a Netflix `limit` screen (`failure: limit`) or a missing
    Netflix session (`failure: errorScreen` with `profileGate: null`) behind a failed run make them not applicable, with the
    reason, and end the live runs. Steps 1 and 2 still run then.

    At the end the check proves that the user's `config\` folder has the same hash as before, that the user's log has no
    `start` entry of a process of the check, and that `<tmp>` is gone. A leftover is a problem.

    Evidence goes to `<LogsDir>\smoke-evidence-<ts>`: `steps.jsonl` (with `keySystem`, `maxHeight`, `maxWidth`, both browser
    versions and `profileGate`, no titles or ids), one log slice per process and `watching-<n>.png` per live run.
    Exit code: 0 = PASS, 1 = FAIL, 2 = not applicable, skipped or could not run, with the reason named in the verdict.

    Steps (AD-22): `$Steps` is the list 1 to 5 above and `user-data` (the three checks of the user's data at the end), and a live run prints one
    `STEP <id> <result> [<reason>]` line for each of them at its end (`Write-RunSteps`, after the checks of the user's data and the record of the profile
    gate, before the blank line, `Evidence:` and `VERDICT`). The result of a step comes from its records (`Complete-SmokeStep` calls `Add-SmokeStepRecord`):
    FAIL when one record failed, else the worst result of the notApplicable and skipped records, else PASS. The result and the reason of such a record come from the text of
    its reason through `Get-StopReason` of the module (ticket 6.2): COULD-NOT-RUN with `lock`, `busy`, `no-profile`, `limit` or `no-session`, NOT-APPLICABLE with
    `no-hardware:<kind>` (`msedge.exe not found` is `no-hardware:edge`; ticket 6.23), and FAIL for any text with no row. `user-data` is FAIL when one
    of the three checks added a problem, else PASS. A step that began and did not end (the run stopped in it, `run aborted`) is FAIL. A step that did not begin has no result:
    `Write-UnfinishedSteps` of the module prints it as COULD-NOT-RUN with the reason `lock` (foreground.lock held), `busy` (MediaStation is already running) or `no-build` (MediaStation.exe is missing) when the run stops
    before step 1 for one of them, and as FAIL when there is no reason. tools/coverage-map.json has one item for each step (`check-smoke#<id>`).

.PARAMETER Publish
    Runs `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` first.

.PARAMETER MediaStation
    The published `MediaStation.exe` to copy into the data root of the check (default: the Release publish of this repository).

.PARAMETER LogsDir
    The user's log folder. The evidence goes into a folder under it, and the check reads it at the end to prove that no process of
    the check wrote to it. The processes of the check log to `<tmp>\data\logs`.

.PARAMETER LockPath
    `foreground.lock` of the pause measurement (default `%LOCALAPPDATA%\MediaStation\pause-measure\foreground.lock`).

.PARAMETER LockWaitMinutes
    How long the check waits for that lock to be free; after it the check could not run (exit 2).

.PARAMETER LiveRuns
    Live `--smoke netflix` runs of step 5, one straight after the other (default 2).

.PARAMETER RunSeconds
    Budget of one `--smoke` process. The longest path is about 289 s: 60 (hello) + 60 (navigation) + 90 (playback) + 9 (pause)
    + 22 (back) + 3 (prepareClose) + 45 (stop at the `stoppingTimeout` of UM760), hence 360.

.PARAMETER CdpPort
    The `cdpPort` of the `netflix` tile of the check (default 9233). It must lie in 9220-9238, so that it and `<CdpPort>+1` (the
    browser of the `profileInUse` case) are both in the range 9220-9239 that `ConfigValidation` accepts (AD-11): a port outside it
    makes every `--smoke` process end with `configInvalid` (6). Neither port may be a `cdpPort` of the user's `apps.json` or listen
    already; otherwise the check could not run.

.PARAMETER EvidenceDir
    Where the evidence goes (default: a new folder under -LogsDir).

.PARAMETER SelfTest
    Runs the pure rules of the check on synthetic entries (error-code assertions for the codes 12, 13 and 14, the quality gate, the
    browser versions of the report, the OK targets by `cmdId` and the rules that `ConfigValidation` applies to the config of the
    check), with no application, browser or Netflix account, and exits. Every case prints one `CASE PASS <case>` or `CASE FAIL <case>` line
    (`Write-CaseResult`, AD-20). Two more cases run this script as a child of the same edition on a `foreground.lock` that this process holds, and
    check the verdict and the STEP lines.

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1 -Publish

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1 -SelfTest
#>
param(
    [switch]$Publish,
    [string]$MediaStation = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [string]$LockPath = (Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'),
    [ValidateRange(0, 1440)][int]$LockWaitMinutes = 30,
    [ValidateRange(30, 900)][int]$RunSeconds = 360,
    [ValidateRange(1, 10)][int]$LiveRuns = 2,
    [ValidateRange(9220, 9238)][int]$CdpPort = 9233,
    [string]$EvidenceDir = '',
    [switch]$SelfTest,
    [switch]$Manual
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
Set-ChecksPSModulePath

$Steps = @('1', '2', '3', '4', '5', 'user-data')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }
# The facts of the run that Write-RunSteps reads: the STEP lines printed, the result of each step from its records (PASS, FAIL, COULD-NOT-RUN or NOT-APPLICABLE), the reason code of a
# COULD-NOT-RUN or NOT-APPLICABLE step, and the steps that began and that ended.
$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)

$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
}

$LiveAppId = 'netflix'
$MissingAppId = 'smoke-check-absent'
$MoonlightAppId = 'moonlight-pc'
# The user's data root: read only, and only what the header names.
$userDataRoot = Join-Path $env:LOCALAPPDATA 'MediaStation'
$userConfigDir = Join-Path $userDataRoot 'config'
$userProfileDir = Join-Path $userDataRoot 'profiles\netflix'
# The data root of the check (AD-17): the copy of the app, its install.json, the config, the profiles and the log all live under $tmp.
$stamp = [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')
$tmp = Join-Path ([System.IO.Path]::GetTempPath()) ("ms-check-smoke-{0}-{1}" -f $stamp, $PID)
$dataRoot = Join-Path $tmp 'data'
$appDir = Join-Path $tmp 'app\current'
$checkLogsDir = Join-Path $dataRoot 'logs'
$profilesRoot = Join-Path $dataRoot 'profiles'
$profileDir = Join-Path $profilesRoot $LiveAppId
$appExe = Join-Path $appDir (Split-Path -Leaf $MediaStation)
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('smoke-evidence-' + $stamp) } else { $EvidenceDir }
$stepsJsonl = Join-Path $evidenceDir 'steps.jsonl'
$utf8 = New-Object System.Text.UTF8Encoding $false
Set-CheckContext -LogsDir $checkLogsDir -EvidenceDir $evidenceDir -EvidenceJsonl $stepsJsonl -LockPath $LockPath -LockWaitMinutes $LockWaitMinutes

# Guard: this script only ever starts, locks and kills things under its own throwaway folder.
if ((Split-Path -Leaf $profileDir) -cne 'netflix' -or -not (Test-PathUnderFolder -Path $profileDir -Folder $tmp) -or $profileDir -ieq $userProfileDir) { throw "Refusing to use profile $profileDir." }

$failures = New-Object System.Collections.Generic.List[string]
$stepRecord = New-StepRecord -Problems $failures
$stepResults = $stepRecord.Results
$stepReasons = $stepRecord.Reasons
$stepsBegun = $stepRecord.Begun
$stepsEnded = $stepRecord.Done
$notApplicable = New-Object System.Collections.Generic.List[string]
$remarks = New-Object System.Collections.Generic.List[string]
$main = $null
$liveStarted = $false
$liveGateShown = New-Object System.Collections.Generic.List[string]
$liveGateSkipped = New-Object System.Collections.Generic.List[string]

function Stop-CouldNotRun {
    # Every "could not run" before step 1 ends here: the STEP COULD-NOT-RUN lines (with -StepReason 'lock', 'busy' or 'no-build'; with none they are FAIL, ticket 6.2), then the VERDICT line, then exit 2.
    param([string]$Reason, [string]$StepReason = '')
    Write-RunSteps -Reason $StepReason -Ledger $stepLedger
    Write-Host "VERDICT could not run: $Reason" -ForegroundColor Yellow
    exit 2
}

function Complete-SmokeStep {
    # One record per step: pass, fail, notApplicable or skipped, always with what was seen.
    param([string]$Name, [System.Collections.Generic.List[string]]$Found, [string]$Status = '', [string]$Reason = '', [object]$Detail = $null)
    if ($Status.Length -eq 0) { $Status = if ($Found.Count -gt 0) { 'fail' } else { 'pass' } }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = $Name; status = $Status; reason = $Reason; problems = @($Found); detail = $Detail })
    $suffix = if ($Reason.Length -gt 0) { ": $Reason" } else { '' }
    Note ("{0}: {1}{2}" -f $Name, $Status, $suffix)
    if ($null -ne $Found) { foreach ($problem in $Found) { $failures.Add("${Name}: $problem"); Note "  PROBLEM: $problem" } }
    if ($Status -eq 'notApplicable') { $notApplicable.Add("${Name}: $Reason") }
    if ($Status -eq 'skipped') { $notApplicable.Add("${Name} (skipped): $Reason") }
    Add-SmokeStepRecord -Results $stepResults -Reasons $stepReasons -Name $Name -Status $Status -Reason $Reason
}

function Get-MediaStationBrowsers {
    # Browsers on a profile of the check; the user's own Edge and foreign browsers do not count.
    param([string]$Under = $profilesRoot)
    return @(Get-CimInstance Win32_Process -Filter "Name='msedge.exe' OR Name='chrome.exe'" |
        Where-Object { $_.CommandLine -and $_.CommandLine.Replace('"', '').IndexOf("--user-data-dir=$Under", [StringComparison]::OrdinalIgnoreCase) -ge 0 } |
        ForEach-Object { [int]$_.ProcessId })
}

function Start-App {
    # Process.Start and not Start-Process: an argument with a space stays one argument, and ExitCode is always readable.
    # Always the copy of the app in the data root of the check.
    param([string]$Arguments)
    $info = New-Object System.Diagnostics.ProcessStartInfo
    $info.FileName = $appExe
    $info.Arguments = $Arguments
    $info.UseShellExecute = $false
    $info.WorkingDirectory = Split-Path -Parent $appExe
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
    Save-RunLog -EvidenceDir $evidenceDir -Name $Name -ProcessId $process.Id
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
    Complete-SmokeStep -Name $Name -Found $found -Detail ([ordered]@{ pid = $run.Id; code = $run.Code; report = @($reports | ForEach-Object { $_.data }) })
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

function Get-CheckConfigProblems {
    # The rules of ConfigValidation (AD-11) that the tiles of this check can break. The app rejects a config that breaks one with
    # `configInvalid` (6) before any browser starts. The port range is the one of ConfigValidation.CdpPortMin/CdpPortMax; a unit
    # test of the repo pins both numbers here to those constants.
    param([object[]]$Apps)
    $cdpPortMin = 9220
    $cdpPortMax = 9239
    $kebab = '^[a-z][a-z0-9]*(-[a-z0-9]+)*\z'
    $problems = New-Object System.Collections.Generic.List[string]
    $ids = @{}
    $ports = @{}
    for ($i = 0; $i -lt $Apps.Count; $i++) {
        $app = $Apps[$i]
        $at = "apps[$i]"
        if ([string]::IsNullOrWhiteSpace([string]$app.title)) { $problems.Add("$at.title is empty") }
        $icon = [string]$app.icon
        if ([string]::IsNullOrWhiteSpace($icon)) { $problems.Add("$at.icon is empty") }
        elseif ($icon.Contains('..') -or $icon.IndexOfAny([char[]]'/\:*?"<>|') -ge 0) { $problems.Add("$at.icon '$icon' is not a plain file name") }
        if ([string]$app.id -cnotmatch $kebab) { $problems.Add("$at.id '$($app.id)' is not kebab-case") }
        elseif ($ids.ContainsKey([string]$app.id)) { $problems.Add("$at.id '$($app.id)' is used twice") }
        else { $ids[[string]$app.id] = $true }
        switch ([string]$app.type) {
            'web' {
                if ([string]$app.service -cnotmatch $kebab) { $problems.Add("$at.service '$($app.service)' is not kebab-case") }
                $port = [int]$app.cdpPort
                if ($port -lt $cdpPortMin -or $port -gt $cdpPortMax) { $problems.Add("$at.cdpPort $port is outside $cdpPortMin-$cdpPortMax") }
                elseif ($ports.ContainsKey($port)) { $problems.Add("$at.cdpPort $port is used twice") }
                else { $ports[$port] = $true }
            }
            'moonlight' {
                if ([string]::IsNullOrWhiteSpace([string]$app.host)) { $problems.Add("$at.host is empty") }
                if ([string]::IsNullOrWhiteSpace([string]$app.app)) { $problems.Add("$at.app is empty") }
            }
            default { $problems.Add("$at.type '$($app.type)' is not a type of this check") }
        }
    }
    return $problems.ToArray()
}

function New-CheckTiles {
    # The two tiles of the config of the check: the web tile on the check's own port, and a moonlight tile that the mode cannot run.
    param([int]$Port)
    $web = [ordered]@{ type = 'web'; id = $LiveAppId; category = 'video'; title = 'Smoke check'; icon = 'netflix.png'; service = 'netflix'; browser = 'edge'; cdpPort = $Port }
    $moonlight = [ordered]@{ type = 'moonlight'; id = $MoonlightAppId; category = 'game'; title = 'PC'; icon = 'pc.png'; host = 'desktop'; app = 'Desktop' }
    return , @($web, $moonlight)
}

function Get-CheckBlocker {
    # The lock wait of the module (AGENTS.md: free when gone, dead, reused or an old unreadable file), then the ports of the check.
    $lockReason = Wait-ForegroundLock
    if ($lockReason) { return $lockReason }
    foreach ($port in @($CdpPort, ($CdpPort + 1))) {
        if (Test-TcpPortListening -Port $port) { return "port $port is already listening" }
    }
    return $null
}

function Get-LiveBlocker {
    # The blockers of the check, then a browser of the user on the profile that the live runs copy.
    $reason = Get-CheckBlocker
    if ($reason) { return $reason }
    $held = @(Get-MediaStationBrowsers -Under $userProfileDir)
    if ($held.Count -gt 0) { return "a browser already holds $userProfileDir (pids $($held -join ','))" }
    if (-not (Test-Path -LiteralPath $userProfileDir -PathType Container)) { return "there is no Netflix profile to copy at $userProfileDir" }
    return $null
}

function Remove-CheckProfile {
    # Only the profile of the check under $tmp: the browsers on it first, then the folder.
    foreach ($browserPid in @(Get-MediaStationBrowsers -Under $profileDir)) { & { $ErrorActionPreference = 'Continue'; try { & taskkill.exe /PID $browserPid /T /F 2>&1 | Out-Null } catch { } } }
    [void](Wait-For -Seconds 10 -Condition { @(Get-MediaStationBrowsers -Under $profileDir).Count -eq 0 })
    if (Test-Path -LiteralPath $profileDir) {
        [void](Wait-For -Seconds 10 -Condition { Remove-Item -LiteralPath $profileDir -Recurse -Force -ErrorAction SilentlyContinue; -not (Test-Path -LiteralPath $profileDir) })
        if (Test-Path -LiteralPath $profileDir) { throw "Could not delete $profileDir." }
    }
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

function Test-QualityOk {
    # The gate of the `quality` step (ticket 11.8, DW-121): a height of at least 1080 or a width of at least 1920, so a panorama cropped to
    # about 1920x800 passes and a 1280x720 stream does not. A missing value (an old PageRuntime sends no width) counts as 0.
    param([object]$Height, [object]$Width)
    $h = 0
    $w = 0
    if ($null -ne $Height) { $h = [int]$Height }
    if ($null -ne $Width) { $w = [int]$Width }
    return ($h -ge 1080 -or $w -ge 1920)
}

function Get-ReportVersionProblems {
    # The browser versions of a passed report (ticket 11.8, AD-13): both present and equal as System.Version.
    param([object]$Report)
    $problems = New-Object System.Collections.Generic.List[string]
    $expected = [string]$Report.browserVersionExpected
    $actual = [string]$Report.browserVersionActual
    if ([string]::IsNullOrWhiteSpace($expected)) { $problems.Add('smokeReport has no browserVersionExpected') }
    if ([string]::IsNullOrWhiteSpace($actual)) { $problems.Add('smokeReport has no browserVersionActual') }
    if ($problems.Count -eq 0) {
        $a = $null
        $b = $null
        if (-not [version]::TryParse($expected, [ref]$a) -or -not [version]::TryParse($actual, [ref]$b)) { $problems.Add("smokeReport browser versions '$expected' and '$actual' do not parse") }
        elseif ($a -ne $b) { $problems.Add("smokeReport browserVersionExpected '$expected' differs from browserVersionActual '$actual'") }
    }
    return $problems.ToArray()
}

function Get-ErrorCodeRunProblems {
    # What a `--smoke netflix` run that has to end on one of the three start errors left in its log (ticket 11.8, AD-13), as a list of problems.
    # -Entries are the parsed entries of the run (Get-RunEntries -ThroughOtherStarts), -Code the exit code of the case (12 cdpUnavailable,
    # 13 portInUse, 14 profileInUse), -ExitCode the code the process gave, -ErrorCode the camelCase name in the report and -Launched whether the
    # browser was started: only cdpUnavailable starts it. portInUse and profileInUse end before the start, with `browserStartFailed {reason}`.
    param([object[]]$Entries, [int]$Code, [object]$ExitCode, [string]$ErrorCode, [bool]$Launched)
    $found = New-Object System.Collections.Generic.List[string]
    if ($null -eq $ExitCode -or [int]$ExitCode -ne $Code) { $found.Add("process code '$ExitCode', expected $Code") }
    $reports = @($Entries | Where-Object { $_.msg -ceq 'smokeReport' })
    if ($reports.Count -ne 1) { $found.Add("$($reports.Count) smokeReport entries, expected 1") }
    else {
        $report = $reports[0].data
        if ($report.passed -ne $false) { $found.Add('smokeReport passed is not false') }
        if ($report.failure -cne 'commandFailed') { $found.Add("smokeReport failure '$($report.failure)', expected commandFailed") }
        if ($report.errorCode -cne $ErrorCode) { $found.Add("smokeReport errorCode '$($report.errorCode)', expected $ErrorCode") }
        if ($report.exitCode -ne $Code) { $found.Add("smokeReport exitCode '$($report.exitCode)', expected $Code") }
    }
    $stops = @($Entries | Where-Object { $_.msg -ceq 'stop' })
    if ($stops.Count -ne 1) { $found.Add("$($stops.Count) stop entries, expected 1") }
    elseif ($stops[0].data.exitCode -ne $Code) { $found.Add("stop exitCode '$($stops[0].data.exitCode)', expected $Code") }
    $expectedLaunches = if ($Launched) { 1 } else { 0 }
    $launches = @($Entries | Where-Object { $_.msg -ceq 'appLaunch' }).Count
    if ($launches -ne $expectedLaunches) { $found.Add("$launches appLaunch entries, expected $expectedLaunches") }
    if ($ErrorCode -ceq 'cdpUnavailable') {
        $unavailable = @($Entries | Where-Object { $_.msg -ceq 'cdpUnavailable' })
        if ($unavailable.Count -ne 1) { $found.Add("$($unavailable.Count) cdpUnavailable entries, expected 1") }
        elseif ([string]::IsNullOrEmpty([string]$unavailable[0].data.browserVersion) -or $unavailable[0].data.browserVersion -ceq 'unknown') { $found.Add('cdpUnavailable has no browserVersion') }
    }
    else {
        $startFailed = @($Entries | Where-Object { $_.msg -ceq 'browserStartFailed' })
        if ($startFailed.Count -ne 1) { $found.Add("$($startFailed.Count) browserStartFailed entries, expected 1") }
        elseif ($startFailed[0].data.reason -cne $ErrorCode) { $found.Add("browserStartFailed reason '$($startFailed[0].data.reason)', expected $ErrorCode") }
    }
    return $found.ToArray()
}

function Get-LastScreenTargets {
    # The `target` of every OK of the last screen visit of the run, in log order: what the OKs on the screen the run ended on hit. The visit starts at
    # the last `pageScreen`, skipping back over a `pageScreen` equal (name and root) to the one before it, because SmokeFlow ignores such a repeat and
    # keeps counting the OKs of that visit. An OK belongs to the visit that holds its `pageActionDelivered`, and its target is the `pageActionResult`
    # with the same `cmdId` anywhere in the log (ticket 11.8, DW-209): a result that comes after the next `pageScreen` is the answer to an OK of the
    # visit before, so it is not counted on the next one. An OK without a result gives no target. SmokeFlow stops reading screens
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
    # The first result of each cmdId in the whole log, wherever it came.
    $results = @{}
    foreach ($entry in $Entries) {
        if ($entry.msg -ceq 'pageActionResult' -and $null -ne $entry.data.cmdId -and -not $results.ContainsKey([long]$entry.data.cmdId)) { $results[[long]$entry.data.cmdId] = [string]$entry.data.target }
    }
    return , @(for ($i = $from; $i -lt $to; $i++) {
            if ($Entries[$i].msg -ceq 'pageActionDelivered' -and $null -ne $Entries[$i].data.cmdId -and $results.ContainsKey([long]$Entries[$i].data.cmdId)) { $results[[long]$Entries[$i].data.cmdId] }
        })
}

function Test-ErrorCode {
    # One case of step 3: a `--smoke netflix` process in the empty profile of the check, which has to end on the error code. -Prepare runs before the
    # process (its ready result is a hashtable for -Cleanup, or a string: a reason to make the case not applicable), -Cleanup after it, with that result.
    param([int]$Code, [string]$ErrorCode, [bool]$Launched, [scriptblock]$Prepare, [scriptblock]$Cleanup)
    $name = "error code $Code ($ErrorCode)"
    $found = New-Found
    $context = $null
    try {
        Remove-CheckProfile
        # A failing -Prepare (a listener that cannot start, a browser that does not come up) makes only this case not applicable.
        try { $context = & $Prepare } catch { $context = "the setup of the case failed: $($_.Exception.Message)" }
        if ($context -is [string]) { Complete-SmokeStep -Name $name -Found $found -Status 'notApplicable' -Reason $context; return }
        $before = @(Get-MediaStationBrowsers -Under $profileDir)
        $run = Invoke-App -Arguments "--smoke $LiveAppId" -Name ("code-$Code")
        $entries = @(Get-RunEntries -ThroughOtherStarts -ProcessId $run.Id)
        foreach ($problem in @(Get-ErrorCodeRunProblems -Entries $entries -Code $Code -ExitCode $run.Code -ErrorCode $ErrorCode -Launched $Launched)) { $found.Add($problem) }
        $after = @(Get-MediaStationBrowsers -Under $profileDir)
        if ($Launched) {
            # The run started the browser and its stop closes it: nothing may be left on the profile of the check.
            if (-not (Wait-For -Seconds 10 -Condition { @(Get-MediaStationBrowsers -Under $profileDir).Count -eq 0 })) { $found.Add("processes left on $profileDir`: $(@(Get-MediaStationBrowsers -Under $profileDir) -join ',')") }
        }
        elseif ($context -is [hashtable] -and $context.ContainsKey('Edge')) {
            # The browser of the check holds the profile (code 14): its root process has to be still there. Its child processes (renderer, GPU,
            # utility) come and go while it settles, so the whole list is not compared; the run must not have stopped the browser.
            $rootPid = [int]$context.Edge.rootPid
            if ($after -notcontains $rootPid) { $found.Add("the browser of the check (pid $rootPid) on $profileDir was stopped: [$($before -join ',')] before, [$($after -join ',')] after") }
        }
        elseif ((($before | Sort-Object) -join ',') -cne (($after | Sort-Object) -join ',')) { $found.Add("the processes on $profileDir changed: [$($before -join ',')] before, [$($after -join ',')] after") }
        Complete-SmokeStep -Name $name -Found $found -Detail ([ordered]@{ pid = $run.Id; code = $run.Code; report = @($entries | Where-Object { $_.msg -ceq 'smokeReport' } | ForEach-Object { $_.data }) })
    }
    finally {
        Invoke-RunCleanup -Actions @(
            {
                if ($null -ne $Cleanup) { try { & $Cleanup $context } catch { Note "cleanup of $name failed: $($_.Exception.Message)" } }
            },
            {
                Remove-CheckProfile
            }
        ) -OnProblem { param($Message) $cleanupFound = New-Found; $cleanupFound.Add($Message); Complete-SmokeStep -Name $name -Found $cleanupFound }
    }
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
    $detail = [ordered]@{ pid = $live.Id; code = $live.Code; seconds = $liveSeconds; keySystem = $report.keySystem; maxHeight = $report.maxHeight; maxWidth = $report.maxWidth; browserVersionExpected = $report.browserVersionExpected; browserVersionActual = $report.browserVersionActual; profileGate = $gateValue; report = $report }
    if ($null -ne $naReason) {
        Complete-SmokeStep -Name "live run $Index" -Found (New-Found) -Status 'notApplicable' -Reason $naReason -Detail $detail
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
        @{ name = 'pageMedia height>=1080 or width>=1920'; match = { param($e) $e.msg -ceq 'pageMedia' -and (Test-QualityOk -Height $e.data.height -Width $e.data.width) } }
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
        if (-not (Test-QualityOk -Height $report.maxHeight -Width $report.maxWidth)) { $found.Add("smokeReport maxHeight '$($report.maxHeight)' and maxWidth '$($report.maxWidth)', expected maxHeight >= 1080 or maxWidth >= 1920") }
        foreach ($problem in @(Get-ReportVersionProblems -Report $report)) { $found.Add($problem) }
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
    # The tiles of the check have no icon files, so `appIconMissing` is expected (as in check-browserhost-adopt.ps1).
    foreach ($entry in @($entries | Where-Object { $_.level -in @('warn', 'error') -and $_.msg -cne 'appIconMissing' })) {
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
    Complete-SmokeStep -Name "live run $Index" -Found $found -Detail $detail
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

function Get-SmokeStepId {
    # AD-22: the step of a record of Complete-SmokeStep, by its name. A name that no step owns throws, so a new record cannot stay without a step.
    param([string]$Name)
    if ($Name -ceq 'bad arguments') { return '1' }
    if ($Name -ceq 'unknown app' -or $Name -ceq 'not web') { return '2' }
    if (@('error code 13 (portInUse)', 'error code 14 (profileInUse)', 'error code 12 (cdpUnavailable)', 'error codes') -ccontains $Name) { return '3' }
    if ($Name -ceq 'live instance') { return '4' }
    if ($Name -cmatch '^live run( [0-9]+)?\z') { return '5' }
    throw "Get-SmokeStepId: the record '$Name' has no step"
}

function Add-SmokeStepRecord {
    # AD-22: joins one record of Complete-SmokeStep into the result of its step (ticket 6.2). A fail record is FAIL; a notApplicable or skipped record takes the result and
    # the reason of its text from Get-StopReason of the module (COULD-NOT-RUN with a reason of a resource, NOT-APPLICABLE with no-hardware:<kind>, FAIL for a text with no row);
    # a pass record is PASS. The worst result of the records wins: FAIL, then COULD-NOT-RUN, then NOT-APPLICABLE, then PASS; with an equal rank the first record keeps its
    # reason. It prints nothing and starts nothing.
    param(
        [System.Collections.Generic.Dictionary[string,string]]$Results,
        [System.Collections.Generic.Dictionary[string,string]]$Reasons,
        [string]$Name,
        [string]$Status,
        [string]$Reason = ''
    )
    $id = Get-SmokeStepId -Name $Name
    $why = ''
    if ($Status -ceq 'fail') { $new = 'FAIL' }
    elseif ($Status -ceq 'notApplicable' -or $Status -ceq 'skipped') { $stop = Get-StopReason -Text $Reason; $new = $stop.Result; $why = $stop.Reason }
    elseif ($Status -ceq 'pass') { $new = 'PASS' }
    else { throw "Add-SmokeStepRecord: the status '$Status' of the record '$Name' is not one of pass, fail, notApplicable, skipped" }
    $rank = @{ 'PASS' = 0; 'NOT-APPLICABLE' = 1; 'COULD-NOT-RUN' = 2; 'FAIL' = 3 }
    if (-not $Results.ContainsKey($id) -or $rank[$new] -gt $rank[$Results[$id]]) { $Results[$id] = $new; $Reasons[$id] = $why }
}

function Write-RunSteps {
    # AD-22: one STEP line for each step of $Steps, from the facts of the run; it prints nothing else and starts nothing, so -SelfTest runs it on artificial facts.
    # -Results: step -> PASS, FAIL, COULD-NOT-RUN or NOT-APPLICABLE from its records (and 'user-data'). -Reasons: step -> reason code of a COULD-NOT-RUN or NOT-APPLICABLE step ('' = no reason).
    # -Begun and -Ended: the steps that began and that ended. A step in -Begun and not in -Ended is FAIL (the run stopped in it). A step in -Results has that result.
    # Any other step has no result: Write-UnfinishedSteps of the module prints it, with the result that goes with -Reason ('lock', 'busy' or 'no-build'), and FAIL with no -Reason (ticket 6.2).
    param(
        [System.Collections.Generic.Dictionary[string,string]]$Results = $null,
        [System.Collections.Generic.Dictionary[string,string]]$Reasons = $null,
        [System.Collections.Generic.HashSet[string]]$Begun = $null,
        [System.Collections.Generic.HashSet[string]]$Ended = $null,
        [string]$Reason = '',
        [System.Collections.Generic.HashSet[string]]$Ledger = $null
    )
    if ($null -eq $Ledger) { $Ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal) }
    $result = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    $why = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    foreach ($id in $Steps) {
        $why[$id] = ''
        if ($null -ne $Begun -and $Begun.Contains($id) -and ($null -eq $Ended -or -not $Ended.Contains($id))) { $result[$id] = 'FAIL' }
        elseif ($null -ne $Results -and $Results.ContainsKey($id)) {
            $result[$id] = $Results[$id]
            if (($result[$id] -ceq 'NOT-APPLICABLE' -or $result[$id] -ceq 'COULD-NOT-RUN') -and $null -ne $Reasons -and $Reasons.ContainsKey($id)) { $why[$id] = $Reasons[$id] }
        }
    }
    if ($result.ContainsKey('1')) { Write-StepResult -Id '1' -Result $result['1'] -Reason $why['1'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('1') -Ledger $Ledger -Reason $Reason }
    if ($result.ContainsKey('2')) { Write-StepResult -Id '2' -Result $result['2'] -Reason $why['2'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('2') -Ledger $Ledger -Reason $Reason }
    if ($result.ContainsKey('3')) { Write-StepResult -Id '3' -Result $result['3'] -Reason $why['3'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('3') -Ledger $Ledger -Reason $Reason }
    if ($result.ContainsKey('4')) { Write-StepResult -Id '4' -Result $result['4'] -Reason $why['4'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('4') -Ledger $Ledger -Reason $Reason }
    if ($result.ContainsKey('5')) { Write-StepResult -Id '5' -Result $result['5'] -Reason $why['5'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('5') -Ledger $Ledger -Reason $Reason }
    if ($result.ContainsKey('user-data')) { Write-StepResult -Id 'user-data' -Result $result['user-data'] -Reason $why['user-data'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('user-data') -Ledger $Ledger -Reason $Reason }
}

function Invoke-SelfTest {
    # No application, no browser and no account: the pure rules of the check on synthetic entries.
    $script:failed = 0
    $caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    function Assert-Case {
        param([string]$Name, [bool]$Ok, [string]$Detail = '')
        if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $caseLedger } else { $script:failed++; Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $caseLedger }
    }
    function E([string]$Msg, [hashtable]$Data = @{}) { [pscustomobject]@{ msg = $Msg; level = 'info'; data = [pscustomobject]$Data } }
    function Run-Entries([int]$Code, [string]$Err, [bool]$Launched) {
        $entries = @(E 'start' @{ pid = 1 })
        if ($Launched) { $entries += @(E 'appLaunch' @{ appId = 'netflix' }) }
        if ($Err -ceq 'cdpUnavailable') { $entries += @(E 'cdpUnavailable' @{ appId = 'netflix'; browserVersion = '156.0.4314.42' }) }
        else { $entries += @(E 'browserStartFailed' @{ appId = 'netflix'; reason = $Err }) }
        $entries += @(E 'smokeReport' @{ appId = 'netflix'; passed = $false; exitCode = $Code; failure = 'commandFailed'; errorCode = $Err })
        $entries += @(E 'stop' @{ exitCode = $Code })
        return , $entries
    }

    # The three codes of the error-code step: a clean run passes, and each rule of the assertions has a case that fails.
    foreach ($case in @(@{ Code = 12; Error = 'cdpUnavailable'; Launched = $true }, @{ Code = 13; Error = 'portInUse'; Launched = $false }, @{ Code = 14; Error = 'profileInUse'; Launched = $false })) {
        $entries = Run-Entries -Code $case.Code -Err $case.Error -Launched $case.Launched
        $problems = @(Get-ErrorCodeRunProblems -Entries $entries -Code $case.Code -ExitCode $case.Code -ErrorCode $case.Error -Launched $case.Launched)
        Assert-Case "exit code $($case.Code) ($($case.Error)): a clean run is no problem" ($problems.Count -eq 0) ($problems -join '; ')
    }
    $entries13 = Run-Entries -Code 13 -Err 'portInUse' -Launched $false
    $wrongExit = @(Get-ErrorCodeRunProblems -Entries $entries13 -Code 13 -ExitCode 8 -ErrorCode 'portInUse' -Launched $false)
    Assert-Case 'exit code 13: the process code 8 is a problem' ($wrongExit.Count -ge 1) 'the assertions let code 8 through'
    $killed = @(Get-ErrorCodeRunProblems -Entries $entries13 -Code 13 -ExitCode $null -ErrorCode 'portInUse' -Launched $false)
    Assert-Case 'exit code 13: a process without a code (killed at the budget) is a problem' ($killed.Count -ge 1) 'the assertions let a missing code through'
    $noReport = @(Get-ErrorCodeRunProblems -Entries @($entries13 | Where-Object { $_.msg -cne 'smokeReport' }) -Code 13 -ExitCode 13 -ErrorCode 'portInUse' -Launched $false)
    Assert-Case 'exit code 13: no smokeReport is a problem' ($noReport.Count -ge 1) 'the assertions let a missing report through'
    $twoReports = @(Get-ErrorCodeRunProblems -Entries @($entries13 + @($entries13 | Where-Object { $_.msg -ceq 'smokeReport' })) -Code 13 -ExitCode 13 -ErrorCode 'portInUse' -Launched $false)
    Assert-Case 'exit code 13: two smokeReport entries are a problem' ($twoReports.Count -ge 1) 'the assertions let two reports through'
    $launched = @(Get-ErrorCodeRunProblems -Entries @($entries13 + @(E 'appLaunch' @{ appId = 'netflix' })) -Code 13 -ExitCode 13 -ErrorCode 'portInUse' -Launched $false)
    Assert-Case 'exit code 13: an appLaunch is a problem' ($launched.Count -ge 1) 'the assertions let an appLaunch through'
    $wrongName = @(Get-ErrorCodeRunProblems -Entries (Run-Entries -Code 14 -Err 'portInUse' -Launched $false) -Code 14 -ExitCode 14 -ErrorCode 'profileInUse' -Launched $false)
    Assert-Case 'exit code 14: the errorCode of the other case is a problem' ($wrongName.Count -ge 1) 'the assertions let a wrong errorCode through'
    $noLaunch12 = @(Get-ErrorCodeRunProblems -Entries @((Run-Entries -Code 12 -Err 'cdpUnavailable' -Launched $true) | Where-Object { $_.msg -cne 'appLaunch' }) -Code 12 -ExitCode 12 -ErrorCode 'cdpUnavailable' -Launched $true)
    Assert-Case 'exit code 12: no appLaunch is a problem' ($noLaunch12.Count -ge 1) 'the assertions let a missing appLaunch through'
    $noVersion12 = @(Get-ErrorCodeRunProblems -Entries @((Run-Entries -Code 12 -Err 'cdpUnavailable' -Launched $true) | ForEach-Object { if ($_.msg -ceq 'cdpUnavailable') { E 'cdpUnavailable' @{ appId = 'netflix'; browserVersion = 'unknown' } } else { $_ } }) -Code 12 -ExitCode 12 -ErrorCode 'cdpUnavailable' -Launched $true)
    Assert-Case 'exit code 12: cdpUnavailable without a browserVersion is a problem' ($noVersion12.Count -ge 1) 'the assertions let an unknown browserVersion through'

    # The quality gate: a height of 1080 or a width of 1920, and nothing else.
    foreach ($case in @(@{ H = 800; W = 1920; Ok = $true }, @{ H = 1080; W = 1280; Ok = $true }, @{ H = 1080; W = $null; Ok = $true }, @{ H = 2160; W = 3840; Ok = $true },
            @{ H = 720; W = 1280; Ok = $false }, @{ H = 534; W = 1280; Ok = $false }, @{ H = 1079; W = 1919; Ok = $false }, @{ H = 800; W = $null; Ok = $false }, @{ H = $null; W = $null; Ok = $false })) {
        Assert-Case ("quality gate: {0}x{1} is {2}" -f $case.W, $case.H, $(if ($case.Ok) { 'enough' } else { 'too low' })) ((Test-QualityOk -Height $case.H -Width $case.W) -eq $case.Ok) 'the gate judged it the other way'
    }

    # The browser versions of a passed report.
    $same = [pscustomobject]@{ browserVersionExpected = '156.0.4314.42'; browserVersionActual = '156.0.4314.42' }
    $differ = [pscustomobject]@{ browserVersionExpected = '156.0.4314.42'; browserVersionActual = '157.0.1.2' }
    $missing = [pscustomobject]@{ browserVersionExpected = $null; browserVersionActual = '156.0.4314.42' }
    $shortForm = [pscustomobject]@{ browserVersionExpected = '156.0.4314'; browserVersionActual = '156.0.4314.0' }
    Assert-Case 'browser versions: equal versions are no problem' (@(Get-ReportVersionProblems -Report $same).Count -eq 0) 'equal versions were a problem'
    Assert-Case 'browser versions: different versions are a problem' (@(Get-ReportVersionProblems -Report $differ).Count -ge 1) 'different versions passed'
    Assert-Case 'browser versions: a missing version is a problem' (@(Get-ReportVersionProblems -Report $missing).Count -ge 1) 'a missing version passed'
    Assert-Case 'browser versions: 156.0.4314 and 156.0.4314.0 differ as System.Version (the host sends four parts)' (@(Get-ReportVersionProblems -Report $shortForm).Count -ge 1) 'the short form was taken as equal'

    # The OK targets bind to their cmdId (DW-209): a result that comes after the next screen is not counted on the next visit.
    function New-ScreenEntry([string]$Name, [bool]$Root = $true) { [pscustomobject]@{ msg = 'pageScreen'; data = [pscustomobject]@{ name = $Name; root = $Root } } }
    function New-DeliveredEntry([long]$Cmd) { [pscustomobject]@{ msg = 'pageActionDelivered'; data = [pscustomobject]@{ cmdId = $Cmd; key = 'ok' } } }
    function New-ResultEntry([long]$Cmd, [string]$Target) { [pscustomobject]@{ msg = 'pageActionResult'; data = [pscustomobject]@{ cmdId = $Cmd; target = $Target } } }
    $late = @((New-ScreenEntry 'browse'), (New-DeliveredEntry 4), (New-ScreenEntry 'modal' $false), (New-ResultEntry 4 'card'), (New-DeliveredEntry 5), (New-ResultEntry 5 'modalAction'))
    $onModal = Get-LastScreenTargets -Entries $late -LastScreen 'modal'
    Assert-Case 'OK targets: the late result of an OK of browse is not counted on modal' ((@($onModal) -join ',') -ceq 'modalAction') "got [$(@($onModal) -join ',')]"
    $onBrowse = Get-LastScreenTargets -Entries $late -LastScreen 'modal' -PreviousVisit
    Assert-Case 'OK targets: the result that comes after the next screen is counted on the visit of its OK (the visit before modal)' ((@($onBrowse) -join ',') -ceq 'card') "got [$(@($onBrowse) -join ',')]"
    $lateOnly = Get-LastScreenTargets -Entries @((New-ScreenEntry 'browse'), (New-DeliveredEntry 4), (New-ScreenEntry 'modal' $false), (New-ResultEntry 4 'card')) -LastScreen 'modal'
    Assert-Case 'OK targets: a late result with no OK on the screen gives no target, and an array' (@($lateOnly).Count -eq 0 -and $lateOnly -is [array]) "got [$(@($lateOnly) -join ',')]"
    $noResult = Get-LastScreenTargets -Entries @((New-ScreenEntry 'browse'), (New-DeliveredEntry 4), (New-DeliveredEntry 5), (New-ResultEntry 5 'ring')) -LastScreen 'browse'
    Assert-Case 'OK targets: an OK without a result gives no target' ((@($noResult) -join ',') -ceq 'ring') "got [$(@($noResult) -join ',')]"

    # The config of the check passes the rules of ConfigValidation. The first default port, 9243, did not: every --smoke process ended with configInvalid.
    $range = @((Get-Command $PSCommandPath).Parameters['CdpPort'].Attributes | Where-Object { $_ -is [System.Management.Automation.ValidateRangeAttribute] })[0]
    $defaultPort = [int]$CdpPort
    Assert-Case "config: the CdpPort $defaultPort and its +1 are in 9220-9239" ($defaultPort -ge 9220 -and ($defaultPort + 1) -le 9239) 'the port or its +1 is outside the range of ConfigValidation'
    Assert-Case "config: the whole -CdpPort range ($($range.MinRange)-$($range.MaxRange)) and its +1 are in 9220-9239" ($range.MinRange -ge 9220 -and ($range.MaxRange + 1) -le 9239) 'a -CdpPort that the parameter accepts can be rejected by ConfigValidation'
    # -Unique: a -CdpPort at the start or the end of the range would give one case name twice, and Write-CaseResult throws on a second line for a name.
    foreach ($port in @(@($range.MinRange, $defaultPort, $range.MaxRange) | Select-Object -Unique)) {
        $own = @(Get-CheckConfigProblems -Apps (New-CheckTiles -Port $port))
        Assert-Case "config: the config of the check on port $port passes ConfigValidation" ($own.Count -eq 0) ($own -join '; ')
    }
    $oldPort = @(Get-CheckConfigProblems -Apps (New-CheckTiles -Port 9243))
    Assert-Case 'config: port 9243 (the first default) is a problem' ($oldPort.Count -ge 1) 'the rules let a port outside 9220-9239 through'
    $webTile = (New-CheckTiles -Port 9233)[0]
    $twice = @(Get-CheckConfigProblems -Apps @($webTile, $webTile))
    Assert-Case 'config: two tiles with one id and one port are problems' ($twice.Count -ge 2) "got [$($twice -join '; ')]"
    $badTile = (New-CheckTiles -Port 9233)[0]; $badTile.id = 'Smoke_Check'; $badTile.icon = '..\x.png'; $badTile.title = ' '
    Assert-Case 'config: a bad id, icon and title are problems' (@(Get-CheckConfigProblems -Apps @($badTile)).Count -ge 3) 'the rules let a bad id, icon or title through'
    $noHost = (New-CheckTiles -Port 9233)[1]; $noHost.host = ''
    Assert-Case 'config: a moonlight tile without a host is a problem' (@(Get-CheckConfigProblems -Apps @($noHost)).Count -ge 1) 'the rules let an empty host through'

    # AD-22: the STEP lines of Write-RunSteps for the facts of a run, read back from its output (`6>&1`) and counted by Get-StepLineProblems against $Steps.
    # -Record is a list of 'name:status' or 'name:status:text' (the text may hold colons), joined by Add-SmokeStepRecord like the run does.
    function Get-RunStepLines {
        param([string[]]$Record = @(), [string[]]$Begun = @(), [string[]]$Ended = @(), [string]$UserData = '', [string]$Reason = '')
        $results = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
        $reasons = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
        foreach ($item in $Record) {
            $part = $item -split ':', 3
            Add-SmokeStepRecord -Results $results -Reasons $reasons -Name $part[0] -Status $part[1] -Reason $(if ($part.Count -gt 2) { $part[2] } else { '' })
        }
        if ($UserData.Length -gt 0) { $results['user-data'] = $UserData }
        # Not `$begun` and `$ended`: a variable name has no case, so they would be the parameters.
        $begunSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        foreach ($id in $Begun) { [void]$begunSet.Add($id) }
        $endedSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        foreach ($id in $Ended) { [void]$endedSet.Add($id) }
        $ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        return @(& { Write-RunSteps -Results $results -Reasons $reasons -Begun $begunSet -Ended $endedSet -Reason $Reason -Ledger $ledger } 6>&1 | ForEach-Object { [string]$_ })
    }
    function Assert-StepLines {
        # -Default is the end of the line of each step (for example 'PASS'), -Tail the end of the line of the steps that differ, by step.
        param([string]$Name, [string[]]$Lines, [string]$Default, [hashtable]$Tail = @{}, [bool]$InOrder = $true)
        $expected = @($Steps | ForEach-Object { if ($Tail.ContainsKey($_)) { "STEP $_ $($Tail[$_])" } else { "STEP $_ $Default" } })
        $problems = @(Get-StepLineProblems -Lines $Lines -Steps $Steps)
        Assert-Case $Name (($Lines -join "`n") -ceq ($expected -join "`n") -and $problems.Count -eq 0 -and $InOrder) "STEP lines [$($Lines -join ' | ')], expected [$($expected -join ' | ')], problems [$($problems -join ' | ')], before the VERDICT line $InOrder"
    }
    $codes3 = @('error code 13 (portInUse)', 'error code 14 (profileInUse)', 'error code 12 (cdpUnavailable)')
    $full = @('bad arguments:pass', 'unknown app:pass', 'not web:pass') + @($codes3 | ForEach-Object { "${_}:pass" }) + @('live instance:pass', 'live run 1:pass', 'live run 2:pass')
    $allSteps = @('1', '2', '3', '4', '5', 'user-data')
    $noProfile = 'there is no Netflix profile to copy at C:\x'
    $limit = 'the Netflix limit screen is showing: code 9'
    Assert-StepLines 'steps: a full run' (Get-RunStepLines -Record $full -Begun $allSteps -Ended $allSteps -UserData 'PASS') 'PASS'
    $failTwo = @($full | ForEach-Object { if ($_ -ceq 'not web:pass') { 'not web:fail' } else { $_ } })
    Assert-StepLines 'steps: a problem in one app of step 2' (Get-RunStepLines -Record $failTwo -Begun $allSteps -Ended $allSteps -UserData 'PASS') 'PASS' @{ '2' = 'FAIL' }
    $oneCode = @($full | ForEach-Object { if ($_ -ceq 'error code 14 (profileInUse):pass') { 'error code 14 (profileInUse):notApplicable:msedge.exe not found, so there is no browser to hold the profile' } else { $_ } })
    Assert-StepLines 'steps: one error code not applicable' (Get-RunStepLines -Record $oneCode -Begun $allSteps -Ended $allSteps -UserData 'PASS') 'PASS' @{ '3' = 'NOT-APPLICABLE no-hardware:edge' }
    $busyPort = @($full | Where-Object { $codes3 -cnotcontains ($_ -replace ':pass\z', '') }) + @('error codes:notApplicable:port 9233 is already listening')
    Assert-StepLines 'steps: the error codes blocked by a busy port' (Get-RunStepLines -Record $busyPort -Begun $allSteps -Ended $allSteps -UserData 'PASS') 'PASS' @{ '3' = 'COULD-NOT-RUN busy' }
    $noLive = @($full | Where-Object { -not $_.StartsWith('live ', [StringComparison]::Ordinal) }) + @("live instance:notApplicable:$noProfile", "live run:notApplicable:$noProfile")
    Assert-StepLines 'steps: the live steps blocked (no Netflix profile)' (Get-RunStepLines -Record $noLive -Begun $allSteps -Ended $allSteps -UserData 'PASS') 'PASS' @{ '4' = 'COULD-NOT-RUN no-profile'; '5' = 'COULD-NOT-RUN no-profile' }
    $limitTwo = @($full | ForEach-Object { if ($_ -ceq 'live run 2:pass') { "live run 2:notApplicable:$limit" } else { $_ } })
    Assert-StepLines 'steps: the limit screen in the second live run' (Get-RunStepLines -Record $limitTwo -Begun $allSteps -Ended $allSteps -UserData 'PASS') 'PASS' @{ '5' = 'COULD-NOT-RUN limit' }
    $failThenLimit = @($full | ForEach-Object { if ($_ -ceq 'live run 1:pass') { 'live run 1:fail' } elseif ($_ -ceq 'live run 2:pass') { "live run 2:notApplicable:$limit" } else { $_ } })
    Assert-StepLines 'steps: a failed live run before a not applicable one' (Get-RunStepLines -Record $failThenLimit -Begun $allSteps -Ended $allSteps -UserData 'PASS') 'PASS' @{ '5' = 'FAIL' }
    Assert-StepLines 'steps: run aborted in step 4' (Get-RunStepLines -Record @($full | Select-Object -First 6) -Begun @('1', '2', '3', '4', 'user-data') -Ended @('1', '2', '3', 'user-data') -UserData 'PASS') 'PASS' @{ '4' = 'FAIL'; '5' = 'FAIL' }
    Assert-StepLines 'steps: a problem with the user data' (Get-RunStepLines -Record $full -Begun $allSteps -Ended $allSteps -UserData 'FAIL') 'PASS' @{ 'user-data' = 'FAIL' }
    Assert-StepLines 'steps: lock' (Get-RunStepLines -Reason 'lock') 'COULD-NOT-RUN lock'
    Assert-StepLines 'steps: busy' (Get-RunStepLines -Reason 'busy') 'COULD-NOT-RUN busy'
    Assert-StepLines 'steps: could not run, no reason' (Get-RunStepLines -Reason '') 'FAIL'
    $noRow = @($full | ForEach-Object { if ($_ -ceq 'error code 14 (profileInUse):pass') { 'error code 14 (profileInUse):notApplicable:the browser of the check did not start: x' } else { $_ } })
    Assert-StepLines 'steps: a stop text with no row' (Get-RunStepLines -Record $noRow -Begun $allSteps -Ended $allSteps -UserData 'PASS') 'PASS' @{ '3' = 'FAIL' }

    # AD-22: the step of each record name, and the reason code of each kind of text.
    $badNames = @()
    foreach ($pair in @(
            @('bad arguments', '1'), @('unknown app', '2'), @('not web', '2'),
            @('error code 13 (portInUse)', '3'), @('error code 14 (profileInUse)', '3'), @('error code 12 (cdpUnavailable)', '3'), @('error codes', '3'),
            @('live instance', '4'), @('live run', '5'), @('live run 1', '5'), @('live run 10', '5'))) {
        $got = Get-SmokeStepId -Name $pair[0]
        if ($got -cne $pair[1]) { $badNames += "'$($pair[0])' gave step '$got', expected $($pair[1])" }
    }
    Assert-Case 'step of a record: every record name of the check has its step' ($badNames.Count -eq 0) ($badNames -join '; ')
    $threw = $false
    try { [void](Get-SmokeStepId -Name 'no such record') } catch { $threw = $true }
    Assert-Case 'step of a record: an unknown name throws' $threw 'Get-SmokeStepId gave a step for a name that no record has'
    foreach ($case in @(
            @{ Name = 'foreground.lock still held'; Text = 'foreground.lock still held after 30 minutes'; Result = 'COULD-NOT-RUN'; Code = 'lock' },
            @{ Name = 'a busy port'; Text = 'port 9233 is already listening'; Result = 'COULD-NOT-RUN'; Code = 'busy' },
            @{ Name = 'a browser on the profile'; Text = 'a browser already holds C:\x\profiles\netflix (pids 1,2)'; Result = 'COULD-NOT-RUN'; Code = 'busy' },
            @{ Name = 'no Netflix profile'; Text = $noProfile; Result = 'COULD-NOT-RUN'; Code = 'no-profile' },
            @{ Name = 'the limit screen'; Text = $limit; Result = 'COULD-NOT-RUN'; Code = 'limit' },
            @{ Name = 'no Netflix session'; Text = 'no Netflix session (error screen before the profile gate): code 9'; Result = 'COULD-NOT-RUN'; Code = 'no-session' },
            @{ Name = 'no browser has no reason'; Text = 'msedge.exe not found, so there is no browser to hold the profile'; Result = 'NOT-APPLICABLE'; Code = 'no-hardware:edge' },
            @{ Name = 'no build'; Text = 'MediaStation.exe not found: C:\x\MediaStation.exe - publish Release first (or pass -Publish)'; Result = 'COULD-NOT-RUN'; Code = 'no-build' })) {
        $stop = Get-StopReason -Text $case.Text
        Assert-Case "step reason: $($case.Name)" ($stop.Result -ceq $case.Result -and $stop.Reason -ceq $case.Code) "'$($case.Text)' gave '$($stop.Result) $($stop.Reason)', expected '$($case.Result) $($case.Code)'"
    }

    # AD-22: this script as a child of this edition on a foreground.lock that this process holds. The lock comes before anything that the run creates, so the child
    # ends at once: exit 2, one VERDICT line, no logs and no evidence folder. The child gets an empty MediaStation.exe and page\runtime.js (the checks before the lock)
    # and a LOCALAPPDATA of its own (no apps.json of the user to read); the variable is restored after the call.
    $lockWork = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) ('Temp\ms-check-smoke-selftest-lock-' + [guid]::NewGuid().ToString('N'))
    try {
        [void](New-Item -ItemType Directory -Path (Join-Path $lockWork 'app\page') -Force)
        [void](New-Item -ItemType Directory -Path (Join-Path $lockWork 'localappdata') -Force)
        $fakeExe = Join-Path $lockWork 'app\MediaStation.exe'
        [System.IO.File]::WriteAllBytes($fakeExe, [byte[]]@())
        [System.IO.File]::WriteAllBytes((Join-Path $lockWork 'app\page\runtime.js'), [byte[]]@())
        $lockFile = Join-Path $lockWork 'foreground.lock'
        [System.IO.File]::WriteAllText($lockFile, (@{ pid = $PID; startedAt = [DateTimeOffset]::UtcNow.ToString('o') } | ConvertTo-Json -Compress))
        $childOut = @()
        $childCode = -1
        $childNote = ''
        if ((Get-ForegroundLockState -Path $lockFile -OwnerPid 0) -cne 'held') { $childNote = 'the lock file is not held; the child was not started' }
        else {
            $edition = (Get-Process -Id $PID).Path
            $savedPreference = $ErrorActionPreference
            $savedLocalAppData = $env:LOCALAPPDATA
            $ErrorActionPreference = 'Continue'
            try {
                $env:LOCALAPPDATA = Join-Path $lockWork 'localappdata'
                $childOut = @(& $edition -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -Manual -MediaStation $fakeExe -LockPath $lockFile -LockWaitMinutes 0 -LogsDir (Join-Path $lockWork 'logs') -EvidenceDir (Join-Path $lockWork 'evidence') 2>&1 | ForEach-Object { [string]$_ })
                $childCode = $LASTEXITCODE
            }
            finally { $env:LOCALAPPDATA = $savedLocalAppData; $ErrorActionPreference = $savedPreference }
            $childNote = "exit $childCode, output [$($childOut -join ' | ')]"
        }
        $verdicts = @($childOut | Where-Object { $_.StartsWith('VERDICT ', [StringComparison]::Ordinal) })
        $stepLines = @($childOut | Where-Object { $_.StartsWith('STEP ', [StringComparison]::Ordinal) })
        $seenVerdict = $false
        $lateStep = $false
        foreach ($line in $childOut) {
            if ($line.StartsWith('VERDICT ', [StringComparison]::Ordinal)) { $seenVerdict = $true }
            elseif ($seenVerdict -and $line.StartsWith('STEP ', [StringComparison]::Ordinal)) { $lateStep = $true }
        }
        $noFolders = -not (Test-Path -LiteralPath (Join-Path $lockWork 'evidence')) -and -not (Test-Path -LiteralPath (Join-Path $lockWork 'logs'))
        Assert-Case 'held foreground.lock' ($childCode -eq 2 -and $verdicts.Count -eq 1 -and $verdicts[0] -ceq 'VERDICT could not run: foreground.lock still held after 0 minutes' -and $noFolders) $(if ($childNote -like 'the lock file is not held*') { $childNote } else { "$childNote, evidence or logs folder left: $(-not $noFolders)" })
        if ($childNote -like 'the lock file is not held*') { Assert-Case 'steps: held foreground.lock' $false $childNote }
        else { Assert-StepLines 'steps: held foreground.lock' $stepLines 'COULD-NOT-RUN lock' @{} ($seenVerdict -and -not $lateStep) }
    }
    finally { if (Test-Path -LiteralPath $lockWork) { Remove-Item -LiteralPath $lockWork -Recurse -Force -ErrorAction SilentlyContinue } }

    if ($script:failed -gt 0) { Write-Host "FAILED: $($script:failed) case(s)"; exit 1 }
    Write-Host 'All self-test cases passed.'
    exit 0
}

if ($SelfTest) { Invoke-SelfTest }

# --- Preflight ---

if ($Publish) {
    Note 'dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained'
    & dotnet publish (Join-Path $repoRoot 'src\MediaStation.App') -c Release -r win-x64 --self-contained
    if ($LASTEXITCODE -ne 0) { Stop-CouldNotRun "dotnet publish failed (exit $LASTEXITCODE)" }
}

if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun "MediaStation.exe not found: $MediaStation - publish Release first (or pass -Publish)" -StepReason 'no-build' }
if (-not (Test-Path -LiteralPath (Join-Path (Split-Path -Parent $MediaStation) 'page\runtime.js'))) { Stop-CouldNotRun "the publish has no page\runtime.js next to $MediaStation" }
# The ports of the check are the check's: never a cdpPort of a tile of the user.
$userPorts = @()
$userAppsPath = Join-Path $userConfigDir 'apps.json'
if (Test-Path -LiteralPath $userAppsPath -PathType Leaf) {
    # An apps.json that cannot be read gives no list of the user's ports, so the check could take one of them: it does not run.
    try { $userPorts = @((Get-Content -LiteralPath $userAppsPath -Raw -Encoding UTF8 | ConvertFrom-Json).apps | Where-Object { $null -ne $_.cdpPort } | ForEach-Object { [int]$_.cdpPort }) }
    catch { Stop-CouldNotRun "the apps.json of the user cannot be read, so the check cannot tell which ports are the user's: $($_.Exception.Message)" }
}
foreach ($port in @($CdpPort, ($CdpPort + 1))) {
    if ($userPorts -contains $port) { Stop-CouldNotRun "port $port is a cdpPort in the apps.json of the user; pass another -CdpPort" -StepReason 'busy' }
}
# The lock wait comes before the "already running" test (DW-184): while the pause measurement holds the lock, its own
# MediaStation is the one that runs, and the check waits for it instead of stopping at once.
$lockReason = Wait-ForegroundLock
if ($lockReason) { Stop-CouldNotRun $lockReason -StepReason 'lock' }
if (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun 'MediaStation is already running; close it and retry' -StepReason 'busy' }
Remove-Item Env:\MEDIASTATION_DEV_HARNESS -ErrorAction SilentlyContinue
Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue
$edgeExe = @(
    (Join-Path ${env:ProgramFiles(x86)} 'Microsoft\Edge\Application\msedge.exe'),
    (Join-Path $env:ProgramFiles 'Microsoft\Edge\Application\msedge.exe'),
    (Join-Path $env:LOCALAPPDATA 'Microsoft\Edge\Application\msedge.exe')
) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$board = Get-CimInstance Win32_BaseBoard
$system = Get-CimInstance Win32_ComputerSystem
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = 'machine'; computer = $env:COMPUTERNAME; board = $board.Product; model = $system.Model; exe = $MediaStation; sha256 = (Get-FileHash -LiteralPath $MediaStation -Algorithm SHA256).Hash })
Note ("machine {0} / {1} / {2}" -f $env:COMPUTERNAME, $board.Product, $system.Model)

$checkTiles = New-CheckTiles -Port $CdpPort
# A config of the check that ConfigValidation would reject ends every --smoke process with configInvalid (6): stop before any process starts.
$configProblems = @(Get-CheckConfigProblems -Apps $checkTiles)
if ($configProblems.Count -gt 0) { Stop-CouldNotRun ('the config of the check would not pass ConfigValidation: ' + ($configProblems -join '; ')) }
$notBefore = [DateTimeOffset]::UtcNow
$userConfigHashBefore = Get-FolderHash -Folder $userConfigDir

try {
    # The copy of the published app and its install.json (AD-17: beside the version folder), then the check's own config.
    [void](New-Item -ItemType Directory -Path (Split-Path -Parent $appDir) -Force)
    Copy-Item -LiteralPath (Split-Path -Parent $MediaStation) -Destination $appDir -Recurse -Force
    [System.IO.File]::WriteAllText((Join-Path $tmp 'app\install.json'), (([ordered]@{ schemaVersion = 1; dataRoot = $dataRoot } | ConvertTo-Json -Compress)), $utf8)
    Write-CheckConfig -DataRoot $dataRoot -Apps $checkTiles
    [void](New-Item -ItemType Directory -Path $checkLogsDir -Force)
    Note "data root $dataRoot, app copy $appDir, CDP port $CdpPort"

    # --- 1. Bad arguments ---
    Add-StepBegin -Id '1'
    $found = New-Found
    Test-BadArgument -Arguments '--smoke " "' -Name 'bad-space' -Found $found
    Test-BadArgument -Arguments '--smoke "a b"' -Name 'bad-inner-space' -Found $found
    Complete-SmokeStep -Name 'bad arguments' -Found $found
    Complete-StepPart -Id '1'

    # --- 2. Apps the mode cannot run ---
    Add-StepBegin -Id '2'
    Test-Rejected -AppId $MissingAppId -Failure 'unknownApp' -Name 'unknown app' -RunLog 'unknown-app'
    Test-Rejected -AppId $MoonlightAppId -Failure 'notWebApp' -Name 'not web' -RunLog 'not-web'
    Complete-StepPart -Id '2'

    # --- 3. The three error codes, on the empty profile of the check ---
    Add-StepBegin -Id '3'
    $blocker = Get-CheckBlocker
    if ($null -ne $blocker) {
        Complete-SmokeStep -Name 'error codes' -Found (New-Found) -Status 'notApplicable' -Reason $blocker
    } else {
        Test-ErrorCode -Code 13 -ErrorCode 'portInUse' -Launched $false -Prepare {
            $listener = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, $CdpPort)
            $listener.Start()
            return @{ Listener = $listener }
        } -Cleanup { param($context) if ($null -ne $context -and $context -is [hashtable]) { $context.Listener.Stop() } }

        Test-ErrorCode -Code 14 -ErrorCode 'profileInUse' -Launched $false -Prepare {
            if ($null -eq $edgeExe) { return 'msedge.exe not found, so there is no browser to hold the profile' }
            try { $edge = Start-CheckBrowser -EdgeExe $edgeExe -ProfileDir $profileDir -Port ($CdpPort + 1) -CheckFolder $tmp -UserConfigDir $userConfigDir }
            catch { return "the browser of the check did not start: $($_.Exception.Message)" }
            return @{ Edge = $edge }
        } -Cleanup {
            param($context)
            # Only the tree of the browser that this case started; Remove-CheckProfile after it kills the rest under the profile of the check.
            if ($null -ne $context -and $context -is [hashtable]) { & { $ErrorActionPreference = 'Continue'; try { & taskkill.exe /PID $context.Edge.rootPid /T /F 2>&1 | Out-Null } catch { } } }
        }

        Test-ErrorCode -Code 12 -ErrorCode 'cdpUnavailable' -Launched $true -Prepare {
            # The same file as scenario E of check-browserhost-errors.ps1: remote debugging is off in the profile of the check.
            [void](New-Item -ItemType Directory -Path $profileDir -Force)
            [System.IO.File]::WriteAllText((Join-Path $profileDir 'Local State'), '{"devtools":{"remote_debugging":{"allowed":false}}}', $utf8)
            return @{}
        } -Cleanup $null
    }
    Complete-StepPart -Id '3'

    # --- 4 and 5. The live steps ---
    Add-StepBegin -Id '4'
    $blocker = Get-LiveBlocker
    if ($null -ne $blocker) {
        Complete-SmokeStep -Name 'live instance' -Found (New-Found) -Status 'notApplicable' -Reason $blocker
        Complete-StepPart -Id '4'
        Add-StepBegin -Id '5'
        Complete-SmokeStep -Name 'live run' -Found (New-Found) -Status 'notApplicable' -Reason $blocker
        Complete-StepPart -Id '5'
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
        Complete-SmokeStep -Name 'live instance' -Found $found -Detail ([ordered]@{ mainPid = $main.Id; code = $rejected.Code })

        Stop-Main
        Save-RunLog -EvidenceDir $evidenceDir -Name 'main-instance' -ProcessId $main.Id
        $main = $null
        Complete-StepPart -Id '4'

        # The full passes on a copy of the user's profile (read only on the source), one straight after the other. The pause measurement
        # can take the lock while the main instance or a previous run is on screen, so each run checks the blockers again.
        Add-StepBegin -Id '5'
        Remove-CheckProfile
        Note "copying the Netflix profile of the user to $profileDir"
        Copy-NetflixProfile -Source $userProfileDir -Destination $profileDir
        for ($n = 1; $n -le $LiveRuns; $n++) {
            $blocker = Get-LiveBlocker
            if ($null -ne $blocker) {
                Complete-SmokeStep -Name "live run $n" -Found (New-Found) -Status 'notApplicable' -Reason $blocker
                break
            }
            $liveStarted = $true
            if (-not (Test-LiveRun -Index $n)) { break }
        }
        Complete-StepPart -Id '5'
    }
}
catch {
    $failures.Add('run aborted: ' + $_.Exception.Message)
}
finally {
    $userDataProblemsBefore = $failures.Count
    Add-StepBegin -Id 'user-data'
    Invoke-RunCleanup -Actions @(
        {
            Stop-Main
        },
        {
            # The pids of the processes the check saw, before the log folder goes with $tmp.
            $script:checkStartPids = @(Get-StartPids -LogsDir $checkLogsDir)
        },
        {
            # Only what runs from under the folder of the check or on a profile under it; then the folder with the copy of the account's cookies.
            try { [void](Stop-ProcessesUnder -Folder $tmp) } catch { Note "stopping the processes of the check failed: $($_.Exception.Message)" }
        },
        {
            if (Test-Path -LiteralPath $tmp) {
                [void](Wait-For -Seconds 20 -Condition { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue; -not (Test-Path -LiteralPath $tmp) })
            }
        }
    )
}

# --- The user's data stays as it was ---
if ((Get-FolderHash -Folder $userConfigDir) -cne $userConfigHashBefore) { $failures.Add("the user's config folder $userConfigDir changed during the run") }
foreach ($problem in @(Get-UserLogStartProblems -LogsDir $LogsDir -Since $notBefore -Pids $checkStartPids)) { $failures.Add($problem) }
if (Test-Path -LiteralPath $tmp) { $failures.Add("the folder of the check is still there: $tmp") }
Save-StepResult -Id 'user-data' -Since $userDataProblemsBefore
Complete-StepPart -Id 'user-data'

if ($liveStarted) {
    $gateNote = $null
    if ($liveGateShown.Count -eq 0 -and $liveGateSkipped.Count -gt 0) {
        $gateNote = 'the profile step was not checked live: Netflix skipped the gate; the epic acceptance on UM760 checks it'
        $remarks.Add($gateNote)
    }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = 'profile gate'; liveRuns = $LiveRuns; shown = @($liveGateShown); skipped = @($liveGateSkipped); remark = $gateNote })
    Note ("profile gate shown in: {0}; skipped in: {1}" -f (@($liveGateShown) -join ', '), (@($liveGateSkipped) -join ', '))
}

Write-RunSteps -Results $stepResults -Reasons $stepReasons -Begun $stepsBegun -Ended $stepsEnded -Ledger $stepLedger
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
Write-Host ("VERDICT PASS: --smoke rejects bad arguments before the mutex, ends on its own exit code for a busy port (13), a busy profile (14) and an unreachable CDP (12), respects a live instance, and $LiveRuns runs in a row pass the profile gate or its skip, play >= 1080p (or full width), pause, back out to browse, close the browser and exit 0, all in a data root of its own" + $gateText + '.') -ForegroundColor Green
