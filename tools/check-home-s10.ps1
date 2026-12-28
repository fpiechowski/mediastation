<#
.SYNOPSIS
    S10 acceptance run for the Home key: every target x every press must produce exactly one
    `action {kind: home}` in the application log and no new browser window, with the shell UI
    thread hung. A second pass presses the same Home with the shell on top, not hung.

.DESCRIPTION
    The measurement reads only the application log (%LOCALAPPDATA%\MediaStation\logs\mediastation-*.jsonl)
    through FileShare.ReadWrite, and counts only entries of the current process (boundary: the last
    `start {pid}`). For each press the script records `From` (UTC) just before the beep, waits up to
    -PressTimeoutSeconds for a new `action home`, settles for -SettleSeconds and then scores the window
    [From, To): exactly one `action home`, no new browser window and the target window in the foreground are
    a pass; zero actions is "no action", more than one is "double action", a new window is "browser window"
    and another foreground window is "target not foreground". A browser window is every visible top-level
    `msedge`/`chrome` window of class `Chrome_WidgetWin_*`, identified as `pid:handle`, so a second window in
    an existing process is a new window too. The foreground check compares the target handle with the
    foreground handle, not the process, so another window of the same process is not a pass; one shell
    exception is named: the desktop window (`Progman`/`WorkerW` owned by `explorer`, target `desktop`). A DWM
    ghost window (`dwm`) over the shell is a failure ("target not foreground (DWM ghost over the shell)"):
    the keyboard hook receives no input while the ghost has the foreground.
    -EdgeTitle is a regular expression matched against the window title. Without it the Edge target is the
    first ownerless `Chrome_WidgetWin_*` window whose title ends with "Microsoft Edge" and is not DevTools, so
    DevTools and app/PWA windows of the same process are never picked (DW-32); -EdgeTitle replaces that rule.

    Targets run in the order of -Targets (default `shell-hung, edge, moonlight, desktop`): the hung shell goes
    first and the desktop last, because MinimizeAll leaves a hung shell behind and Windows then replaces it
    with a ghost. Before the first press the script opens an `about:blank` Edge window when none is open
    (-EdgeTitle narrows the Edge window by title); Moonlight is not started by the script: open it
    (borderless) before the run, otherwise its presses fail with "no target window".

    The person only presses Home after each beep and touches nothing else.

    Pass 1 starts MediaStation with MEDIASTATION_DEBUG_HANG_UI=<HangSeconds>, waits for the `debugHangUi`
    entry (proof of the hang; the hang expires at `ts` + `seconds`) and runs -Targets in order. Every
    pass-1 press (not only `shell-hung`) must finish before the hang expires, otherwise it fails with
    "hang expired". A hung shell does not process WM_CLOSE, so the instance is force-stopped after the
    pass. Pass 2 starts the application without the variable, waits for `snapshotPublished`, presses Home
    -Presses times and closes the application via CloseMainWindow (expected `stop {exitCode: 0}`).

    The run log goes to -Out (default under the logs directory, never into the repository). Exit code 0
    only when pass 1 is X/<targets*presses> and pass 2 is Y/<presses> (unless -SkipShellTopPass).

    -SelfTest scores the recorded fixture without any hardware: four windows must give counts
    0/1/2/1 and verdicts fail/pass/fail/pass, and a correct count plus a new browser window must fail.
    It also exercises the clean decision cases (window ids, new ids, foreground) with fake windows, so
    the rules that used to need a live desktop (DW-13, DW-14, the Edge window choice, the ghost and the target
    order of 3.13) are covered before Add-Type.
    The self-test prints one line `CASE PASS <name>` (or `CASE FAIL <name>`) for each case (AD-20). It also covers the STEP lines (AD-22): the cases `steps:` run
    Write-HomeSteps on fake facts, the cases `wiring:` read the AST of this file (where the run begins and ends each step, and the facts of each call that prints
    the lines), and the cases `entry:` run this check as a child of the same edition: without MediaStation.exe, and with stand-ins of the executable, of the Moonlight client
    and of the config folder through the real -Restore to its end (.PARAMETER SeamProcessName).

    Steps (AD-22): the run prints one line `STEP <id> <result> [<reason>]` for each of the 9 steps of $Steps, in its order (Write-HomeSteps, Get-HomeStepResults). The
    two modes share the list. A step of S10 is `s10-<target>`: all the presses of pass 1 over the target; `s10-shell-top` is the whole of pass 2. A step of -Restore is
    `restore-<target>`: one call of Invoke-RestoreTarget. The steps of the mode that does not run, and the targets that -Targets does not name, are NOT-APPLICABLE not-selected. A target
    that -InjectHome skips (DW-75) is NOT-APPLICABLE needs-person: Home over a foreign window needs a person at the remote. A step is FAIL when the run has a problem of its
    target or stopped in it, and PASS when it ended; a step that the run did not reach is COULD-NOT-RUN with the reason `lock` after the lock wait, and FAIL when no reason fits. Moonlight with no
    client or no -MoonlightHost in -Restore is NOT-APPLICABLE no-hardware:moonlight-client, and an unreachable Sunshine port is no-hardware:moonlight-host. A missing MediaStation.exe is
    COULD-NOT-RUN no-build for each step of the mode (exit 2, `VERDICT could not run`), and the refusal of -InjectHome over edge is NOT-APPLICABLE needs-person (ticket 6.23). The lines come before the lines `FAIL:` and the final note, and before
    `VERDICT could not run`. An `Add-Type` error or an exception outside the `try` ends the run with no STEP line (DW-431).
    tools/coverage-map.json has an item for each step.

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.

.PARAMETER SeamProcessName
    For -SelfTest only: the one seam of this check (DW-444, tools/adr-live-checks-have-no-io-seam.md), for its cases `entry:`. It is the process name that -Restore looks
    for when it refuses to run beside a running application (default `MediaStation`). A run that passes this parameter never starts the application: a target that would
    start it stops with `run aborted: the seam -SeamProcessName starts no application`, and without -Restore the check stops with that text before its first action.
    A live run and a person do not pass it.

.NOTES
    -InjectHome replaces the beep and the wait for a person with a `SendInput` `VK_HOME` (extended key, no
    `dwExtraInfo` marker), so the product sees a real keyboard press.
    -InjectHome only affects the S10 passes; -Restore always injects Home (and OK), with or without the switch.
    -InjectHome over `edge`, `moonlight` or `desktop` (any target but `shell-hung`) cannot pass: the AD-8 gate drops a
    keyboard Home over a foreign window, and a Home from the `remote` device cannot be injected (DW-75). So explicit
    -Targets with such a target are refused before the foreground is taken ("VERDICT could not run", exit 2), and
    -InjectHome without -Targets runs only `shell-hung` with a note. Home from the remote over a foreign window is
    checked at the UM760 epic acceptance.

    The run waits for foreground.lock of the pause measurement first (-LockWaitMinutes, default 240; AGENTS.md,
    DW-143); a lock still held at the deadline stops it with "VERDICT could not run", exit 2.

    -Restore runs the shell-restore pass (no log counting): for each target in -Targets (default
    `edge, chrome, moonlight, desktop`) a fresh MediaStation instance starts with MEDIASTATION_DEV_HARNESS=1 and a
    generated `apps.json` with one tile (the real file is copied and put back in `finally`; an orphaned copy
    of an interrupted run is put back first). The variable stays on for every target: `web` tiles (edge, chrome,
    desktop) must go through BrowserHost anyway, and `moonlight` goes through MoonlightHost whether the variable is set or not (ticket 10.3: the product
    ignores it), so one pass proves Home over the window and the host choice. An injected OK opens the tile, the script waits for the
    `appWindowAttached` entry (target window = `hwnd`/`rootPid` of that entry, filtered by the OS window list)
    and then, -Presses times: target to the front, injected Home, verdict from the OS: shell in the foreground,
    target `IsIconic` and visible, no new browser window (desktop: no target-window condition). `windowCommand`
    entries are listed as extra evidence only. After the presses the log must show the expected host
    (Get-RestoreHostProblems): `web` has `browserHostEnabled`, `appLaunch` with `src=browser`, `cdpConnected`, `pageHello` of the tile and no
    no `devHarnessEnabled` of any type; `moonlight` has one `moonlightHostEnabled`, no `devHarnessEnabled` and `appLaunch` with
    `src=host`. Moonlight needs the client (`Get-MoonlightClientPath`: `moonlightExe` of settings.json, else the default
    installation), -MoonlightHost and a reachable Sunshine port (-SunshinePort), otherwise it is "n/a" with the reason
    ("Moonlight.exe not found: <path>", ...) and is not counted.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-home-s10.ps1 -SelfTest

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-home-s10.ps1 -Restore -InjectHome

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-home-s10.ps1
#>
param(
    [string[]]$Targets = @('shell-hung', 'edge', 'moonlight', 'desktop'),
    [string]$EdgeTitle = '',
    [int]$Presses = 4,
    [string]$MediaStation = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [string]$Out = '',
    [int]$HangSeconds = 600,
    [int]$PressTimeoutSeconds = 45,
    [int]$SettleSeconds = 2,
    [switch]$SkipShellTopPass,
    [switch]$Restore,
    [switch]$InjectHome,
    [string]$MoonlightHost = '',
    [string]$MoonlightApp = 'Desktop',
    [int]$SunshinePort = 47989,
    [switch]$SelfTest,
    [string]$Fixture = '',
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240,
    [switch]$Manual,
    [ValidateNotNullOrEmpty()][string]$SeamProcessName = 'MediaStation'
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking

# The steps (AD-22): one STEP line each, from the facts of the run (Write-HomeSteps, Get-HomeStepResults). The two modes share this one list (S10: s10-<target>; -Restore:
# restore-<target>); the steps of the mode that does not run are NOT-APPLICABLE.
# tools/coverage-map.json has an item for each step here (tools/test-coverage-map.ps1).
$Steps = @('s10-shell-hung', 's10-edge', 's10-moonlight', 's10-desktop', 's10-shell-top', 'restore-edge', 'restore-chrome', 'restore-moonlight', 'restore-desktop')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }
$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
# The steps that began and the steps that ended (for the STEP lines): a step that began and did not end is the one in which the run stopped. They are in the step record of the module;
# its list of problems is a dummy, because this check keeps one list of problems for each run function (Invoke-RestoreRun and the script), and no step here is judged by its count.
$stepRecord = New-StepRecord -Problems (New-Object 'System.Collections.Generic.List[string]')
$stepBegun = $stepRecord.Begun
$stepEnded = $stepRecord.Done

$script:TargetsBound = $PSBoundParameters.ContainsKey('Targets')
# The only seam of this check (DW-444, .PARAMETER SeamProcessName): a run that passes it starts no application.
$script:SeamBound = $PSBoundParameters.ContainsKey('SeamProcessName')
# The S10 pass does not read the seam and has no guard of its own, so it does not run with it.
if ($script:SeamBound -and -not $Restore -and -not $SelfTest) { throw 'the seam -SeamProcessName starts no application' }

if ([string]::IsNullOrWhiteSpace($Fixture)) {
    $Fixture = Join-Path $PSScriptRoot 'fixtures\check-home-s10.fixture.jsonl'
}

if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $repoRoot = Split-Path -Parent $PSScriptRoot
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
}

if ([string]::IsNullOrWhiteSpace($Out)) {
    $Out = Join-Path $LogsDir ('check-home-s10-{0}.log' -f [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))
}
# [System.IO.File] resolves a relative path against the process directory, not the PowerShell location.
$Out = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out)
$lockPath = Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'
Set-CheckContext -LogsDir $LogsDir -NoteFile $Out -LockPath $lockPath -LockWaitMinutes $LockWaitMinutes

function Stop-CouldNotRun {
    # The verdict goes to the run log too, so a refused or lock-blocked run is told from a crash there; the console line stays bare.
    param([string]$Reason, [string]$StepReason = '')
    # The STEP lines come first (AD-22): -StepReason is `lock` for the lock wait, else none.
    Write-HomeSteps -Facts @{ Restore = [bool]$Restore; Targets = @($injectPlan.Targets); AllTargets = ($Restore -and -not $script:TargetsBound); NeedsPerson = @($injectPlan.Skipped); SkipShellTop = [bool]$SkipShellTopPass; CouldNotRun = $true; Reason = $StepReason } -Ledger $stepLedger
    $line = "VERDICT could not run: $Reason"
    if (Test-Path -LiteralPath $Out) { [System.IO.File]::AppendAllText($Out, $line + [Environment]::NewLine, (New-Object System.Text.UTF8Encoding $false)) }
    Write-Host $line
    exit 2
}

# "edge,moonlight" and @('edge','moonlight') are both accepted.
$Targets = @($Targets | ForEach-Object { $_ -split ',' } | Where-Object { $_.Trim().Length -gt 0 } | ForEach-Object { $_.Trim() })

$script:AppProcessId = 0

# ---------------------------------------------------------------------------
# Log reading and scoring (the same functions serve the live run and -SelfTest)
# ---------------------------------------------------------------------------

function ConvertTo-Utc {
    param([string]$Value)

    if ([string]::IsNullOrWhiteSpace($Value)) {
        return $null
    }

    return [DateTimeOffset]::Parse(
        $Value,
        [System.Globalization.CultureInfo]::InvariantCulture,
        [System.Globalization.DateTimeStyles]::AssumeUniversal)
}

function Read-LogEntries {
    param([string[]]$Path)

    $entries = @()
    foreach ($file in $Path) {
        if (-not (Test-Path -LiteralPath $file)) {
            continue
        }

        # FileShare.ReadWrite: the application opens the log per write, so the handle must be shared.
        $stream = [System.IO.File]::Open($file, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite)
        try {
            $reader = New-Object System.IO.StreamReader($stream, [System.Text.Encoding]::UTF8)
            try {
                $lines = @($reader.ReadToEnd() -split "`n" | Where-Object { $_.Trim().Length -gt 0 })
            }
            finally {
                $reader.Dispose()
            }
        }
        finally {
            $stream.Dispose()
        }

        foreach ($line in $lines) {
            try {
                $entries += ($line | ConvertFrom-Json -ErrorAction Stop)
            }
            catch {
                # The application is still writing this line: skip it and read it on the next attempt.
            }
        }
    }

    return $entries
}

function Get-HomeActions {
    param([object[]]$Entries)

    $homes = @()
    foreach ($entry in $Entries) {
        if ($entry.msg -ne 'action' -or $null -eq $entry.data -or $entry.data.kind -ne 'home') {
            continue
        }

        $ts = ConvertTo-Utc ([string]$entry.ts)
        if ($null -eq $ts) {
            continue
        }

        $homes += [pscustomobject]@{
            Ts    = $ts
            Entry = $entry
        }
    }

    return $homes
}

function Get-PressCount {
    param(
        [object[]]$Homes,
        [DateTimeOffset]$From,
        [DateTimeOffset]$To
    )

    # `From` inclusive, `To` exclusive; `ts` is the only order shared by all logging threads.
    return @($Homes | Where-Object { $_.Ts -ge $From -and $_.Ts -lt $To }).Count
}

function Test-HasOwner {
    param($Window)

    # `Owner` is the GW_OWNER handle; windows built without it (older callers, fixtures) have no owner.
    if ($null -eq $Window.Owner) {
        return $false
    }

    return ([int64]$Window.Owner) -ne 0
}

function Get-BrowserWindowIds {
    param([object[]]$Windows)

    # Unswallowed Home opens a new browser window, so one `pid:handle` per window (not per process) makes a second
    # window in an existing Edge/Chrome process visible (DW-13). EnumWindows also returns tooltips and popups of
    # the same process; they appear and vanish by themselves between `before` and `after`, so only real browser
    # windows (`Chrome_WidgetWin_*`, the Chromium window class) count.
    $ids = @()
    foreach ($window in $Windows) {
        if ($window.ProcessName -notin @('msedge', 'chrome')) {
            continue
        }

        if (-not ([string]$window.Class).StartsWith('Chrome_WidgetWin_', [System.StringComparison]::Ordinal)) {
            continue
        }

        # Owned windows are popups/dialogs of a main window, not new browser windows.
        if (Test-HasOwner $window) {
            continue
        }

        $ids += '{0}:{1}' -f $window.ProcessId, ([IntPtr]$window.Handle).ToInt64()
    }

    return $ids
}

function Get-NewWindowIds {
    param(
        [string[]]$Before = @(),
        [string[]]$After = @()
    )

    return @($After | Where-Object { $Before -notcontains $_ })
}

function Select-EdgeWindow {
    param(
        [object[]]$Windows,
        [string]$TitlePattern = '',
        [int[]]$TreePids = $null
    )

    # The first (topmost) real Edge window with a title; the title is not part of the contract, so the default
    # accepts any (3.13: the window of the person was not called "Netflix"). A tooltip/popup has another class.
    # Without -TitlePattern a DevTools window and a window whose title does not end with "Microsoft Edge" (an
    # app/PWA window) are skipped; -TitlePattern replaces that rule.
    # Owned windows are skipped. With -TreePids (the process tree of the `rootPid` of `appWindowAttached`) only the
    # visible, ownerless `Chrome_WidgetWin_1` window of that tree counts, whatever its title (DW-15, DW-32).
    foreach ($window in $Windows) {
        if ($window.ProcessName -ne 'msedge') {
            continue
        }

        if (Test-HasOwner $window) {
            continue
        }

        if ($null -ne $TreePids) {
            if ($window.Class -cne 'Chrome_WidgetWin_1' -or $TreePids -notcontains [int]$window.ProcessId) {
                continue
            }
        }
        else {
            if (-not ([string]$window.Class).StartsWith('Chrome_WidgetWin_', [System.StringComparison]::Ordinal)) {
                continue
            }

            if ([string]::IsNullOrWhiteSpace([string]$window.Title)) {
                continue
            }

            # Without -EdgeTitle only a real browser window of the person counts: a DevTools window and an
            # app/PWA window of the same process are foreign (DW-32). The browser title ends with the product name;
            # an explicit -EdgeTitle is the person's own choice and replaces these rules.
            if ($TitlePattern.Length -eq 0 -and (($window.Title -match '^DevTools(\s|$)') -or ($window.Title -notmatch 'Microsoft[\s\u200B]*Edge\s*$'))) {
                continue
            }
        }

        if ($TitlePattern.Length -gt 0 -and $window.Title -notmatch $TitlePattern) {
            continue
        }

        return [IntPtr]$window.Handle
    }

    return [IntPtr]::Zero
}

function Get-ProcessTree {
    param(
        [int]$RootPid,
        [hashtable]$ParentOf
    )

    # Root and all descendants from a pid -> ppid map; the visited list keeps cycles (reused pids) from looping.
    $tree = New-Object 'System.Collections.Generic.List[int]'
    $tree.Add($RootPid)
    $index = 0
    while ($index -lt $tree.Count) {
        $current = $tree[$index]
        $index++
        foreach ($key in @($ParentOf.Keys)) {
            if ([int]$ParentOf[$key] -eq $current -and -not $tree.Contains([int]$key)) {
                $tree.Add([int]$key)
            }
        }
    }

    return [int[]]$tree.ToArray()
}

function Get-AttachedTarget {
    param(
        [object[]]$Entries,
        [string]$AppId
    )

    # The last `appWindowAttached` of the app wins: a restarted app gets a new window and root.
    $found = $null
    foreach ($entry in $Entries) {
        if ($entry.msg -eq 'appWindowAttached' -and $null -ne $entry.data -and $entry.data.appId -eq $AppId) {
            $found = [pscustomobject]@{ Hwnd = [int64]$entry.data.hwnd; RootPid = [int]$entry.data.rootPid }
        }
    }

    return $found
}

function Select-RestoreTargetWindow {
    param(
        [object[]]$Windows,
        $Attached,
        [int[]]$TreePids,
        [switch]$AnyClass
    )

    # Only a visible (the enumeration lists visible windows), ownerless window of the `rootPid` tree; browsers need
    # the main window class `Chrome_WidgetWin_1`, Moonlight (SDL/Qt) takes any class. The `hwnd` from the log is
    # preferred when it still qualifies. No `Attached` entry means no target.
    if ($null -eq $Attached) {
        return [IntPtr]::Zero
    }

    $candidates = @()
    foreach ($window in $Windows) {
        if (Test-HasOwner $window) {
            continue
        }

        if ($TreePids -notcontains [int]$window.ProcessId) {
            continue
        }

        if (-not $AnyClass -and $window.Class -cne 'Chrome_WidgetWin_1') {
            continue
        }

        $candidates += $window
    }

    foreach ($window in $candidates) {
        if (([IntPtr]$window.Handle).ToInt64() -eq $Attached.Hwnd) {
            return [IntPtr]$window.Handle
        }
    }

    if ($candidates.Count -gt 0) {
        return [IntPtr]$candidates[0].Handle
    }

    return [IntPtr]::Zero
}

function Test-RestoreVerdict {
    param(
        [string]$Target,
        [bool]$ShellForeground,
        [bool]$TargetIconic,
        [bool]$TargetVisible,
        [string[]]$NewBrowserWindow = @()
    )

    # The verdict comes from the OS window state after Home, not from the log (`windowCommand` is extra evidence).
    if (-not $ShellForeground) {
        return [pscustomobject]@{ Ok = $false; Reason = 'shell not foreground' }
    }

    if ($Target -ne 'desktop') {
        if (-not $TargetIconic) {
            return [pscustomobject]@{ Ok = $false; Reason = 'target not minimized' }
        }

        if (-not $TargetVisible) {
            return [pscustomobject]@{ Ok = $false; Reason = 'target not visible' }
        }
    }

    if ($null -ne $NewBrowserWindow -and @($NewBrowserWindow).Count -gt 0) {
        return [pscustomobject]@{ Ok = $false; Reason = 'browser window' }
    }

    return [pscustomobject]@{ Ok = $true; Reason = 'ok' }
}

function Get-RestoreSkipReason {
    param(
        [string]$Target,
        [string]$MoonlightExe = '',
        [string]$MoonlightHostName = '',
        [bool]$SunshineReachable = $false
    )

    # Only Moonlight can be "n/a": it needs the client, a host and a reachable Sunshine. Returns '' when it applies.
    if ($Target -ne 'moonlight') {
        return ''
    }

    if ([string]::IsNullOrWhiteSpace($MoonlightExe) -or -not (Test-Path -LiteralPath $MoonlightExe)) {
        return "Moonlight.exe not found: $MoonlightExe"
    }

    if ([string]::IsNullOrWhiteSpace($MoonlightHostName)) {
        return 'no -MoonlightHost'
    }

    if (-not $SunshineReachable) {
        return 'Sunshine port not reachable'
    }

    return ''
}

function Get-RestoreHostProblems {
    param(
        [string]$Target,
        [string]$AppId,
        [object[]]$Entries = @()
    )

    # Which host served the tile, from the log of this run. MEDIASTATION_DEV_HARNESS=1 is on for every target, and the product ignores it
    # (ticket 10.3): no `devHarnessEnabled` of any type may appear. `moonlightHostEnabled` is logged once per run for the tile set (apps 0 in
    # a web run), so it is judged for the moonlight target only.
    $problems = @()
    $harness = @($Entries | Where-Object { $_.msg -eq 'devHarnessEnabled' }).Count
    if ($harness -ne 0) {
        $problems += ('devHarnessEnabled x{0}, expected 0' -f $harness)
    }

    $launches = @($Entries | Where-Object { $_.msg -eq 'appLaunch' -and $_.data.appId -eq $AppId })
    if ($launches.Count -eq 0) {
        $problems += 'no appLaunch entry'
    }

    if ($Target -eq 'moonlight') {
        $hostEnabled = @($Entries | Where-Object { $_.msg -eq 'moonlightHostEnabled' }).Count
        if ($hostEnabled -ne 1) {
            $problems += ('moonlightHostEnabled x{0}, expected 1' -f $hostEnabled)
        }

        foreach ($launch in $launches) {
            if ($launch.src -ne 'host') {
                $problems += ("appLaunch src is '{0}', expected 'host'" -f $launch.src)
            }
        }

        return $problems
    }

    if (@($Entries | Where-Object { $_.msg -eq 'browserHostEnabled' }).Count -eq 0) {
        $problems += 'no browserHostEnabled entry'
    }

    foreach ($launch in $launches) {
        if ($launch.src -ne 'browser') {
            $problems += ("appLaunch src is '{0}', expected 'browser'" -f $launch.src)
        }
    }

    if (@($Entries | Where-Object { $_.msg -eq 'cdpConnected' -and $_.data.appId -eq $AppId }).Count -eq 0) {
        $problems += 'no cdpConnected entry'
    }

    # `pageHello` comes from PageRuntime itself: the page really has it, not only an open CDP channel.
    if (@($Entries | Where-Object { $_.msg -eq 'pageHello' -and $_.data.appId -eq $AppId }).Count -eq 0) {
        $problems += 'no pageHello entry'
    }

    return $problems
}

function New-RestoreAppsJson {
    param(
        [string]$Target,
        [string]$MoonlightHostName = '',
        [string]$MoonlightAppName = 'Desktop'
    )

    # One tile per target. The desktop target uses an Edge tile: the app only has to exist before MinimizeAll.
    # Every tile is in the `video` category: a lone `game` tile is not what this pass checks (bug 5.8).
    # `tools/check-browserhost-tracer.ps1 -Category game` checks it (DW-48: the start focus reached no tile, so OK started nothing).
    $id = "restore-$Target"
    switch ($Target) {
        'moonlight' {
            $entry = [ordered]@{ type = 'moonlight'; id = $id; category = 'video'; title = 'Restore'; icon = 'restore.png'; host = $MoonlightHostName; app = $MoonlightAppName }
        }
        'chrome' {
            $entry = [ordered]@{ type = 'web'; id = $id; category = 'video'; title = 'Restore'; icon = 'restore.png'; service = 'netflix'; browser = 'chrome'; cdpPort = 9224 }
        }
        default {
            $entry = [ordered]@{ type = 'web'; id = $id; category = 'video'; title = 'Restore'; icon = 'restore.png'; service = 'netflix'; browser = 'edge'; cdpPort = 9224 }
        }
    }

    return (@{ apps = @($entry) } | ConvertTo-Json -Depth 5)
}

function Test-TargetForeground {
    param(
        [string]$Target,
        [IntPtr]$ForegroundHandle,
        [IntPtr]$TargetHandle,
        [string]$ForegroundProcessName = '',
        [string]$ForegroundClass = ''
    )

    if ($ForegroundHandle -eq [IntPtr]::Zero -or $TargetHandle -eq [IntPtr]::Zero) {
        return $false
    }

    # The strict rule: the target window itself is in the foreground, so another window of the same process fails.
    if ($ForegroundHandle -eq $TargetHandle) {
        return $true
    }

    # A DWM ghost (dwm.exe) over the hung shell is not "shell on top": the keyboard hook receives no input while the
    # ghost has the foreground (no keyEnter/action in the application log, Home then opens a browser), so a press
    # measured there would test Windows, not the product (3.13).
    # After MinimizeAll the desktop window is `Progman` (FindWindow) or `WorkerW` (GetForegroundWindow); both belong
    # to explorer. The class name is not reserved, so the process gate keeps a `WorkerW` window of another app
    # (e.g. a wallpaper app) from passing.
    if ($Target -eq 'desktop' -and $ForegroundProcessName -eq 'explorer' -and
        ($ForegroundClass -eq 'Progman' -or $ForegroundClass -eq 'WorkerW')) {
        return $true
    }

    return $false
}

function Get-NotForegroundReason {
    param(
        [string]$Target,
        [string]$ForegroundProcessName = ''
    )

    # Names the DWM ghost over the shell (hung or on top), so the log says why the press never measured the product.
    if ($Target -in @('shell-hung', 'shell-top') -and $ForegroundProcessName -eq 'dwm') {
        return 'target not foreground (DWM ghost over the shell)'
    }

    return 'target not foreground'
}

function Test-Press {
    param(
        [object[]]$Homes,
        [DateTimeOffset]$From,
        [DateTimeOffset]$To,
        [string[]]$NewBrowserWindow = @()
    )

    $count = Get-PressCount -Homes $Homes -From $From -To $To

    # A new browser window wins over the action count: the Home was not swallowed.
    if ($null -ne $NewBrowserWindow -and @($NewBrowserWindow).Count -gt 0) {
        return [pscustomobject]@{ Ok = $false; Count = $count; Reason = 'browser window' }
    }

    if ($count -eq 0) {
        return [pscustomobject]@{ Ok = $false; Count = 0; Reason = 'no action' }
    }

    if ($count -gt 1) {
        return [pscustomobject]@{ Ok = $false; Count = $count; Reason = 'double action' }
    }

    return [pscustomobject]@{ Ok = $true; Count = 1; Reason = 'ok' }
}

function Resolve-InjectHomeTargets {
    param(
        [string[]]$Targets,
        [switch]$InjectHome,
        [switch]$Restore,
        [switch]$TargetsBound
    )

    # DW-75: an injected Home is a keyboard press, and the AD-8 gate drops it over a foreign window (every target
    # but the hung shell), so those S10 presses would fail without a product regression. A Home from the `remote`
    # device cannot be injected (SendInput has no HID device), so the S10 pass refuses them: explicit -Targets with
    # such a target are refused before the foreground is taken, and the default targets shrink to the hung shell.
    # Only the S10 passes; -Restore measures the shell restore instead. Returns Targets, Refusal and Note.
    $result = [pscustomobject]@{ Targets = @($Targets); Refusal = $null; Note = $null; Skipped = @() }
    if (-not $InjectHome -or $Restore) {
        return $result
    }

    $foreign = @($Targets | Where-Object { $_ -ne 'shell-hung' })
    if ($foreign.Count -eq 0) {
        return $result
    }

    if ($TargetsBound) {
        $result.Refusal = ('-InjectHome over {0}: the AD-8 gate (foregroundGate {{managed:false}}) turns a keyboard Home over a foreign window into no action, so these presses cannot pass (DW-75); run -InjectHome -Targets shell-hung, or press Home from the remote (Home over a foreign window is checked at the UM760 epic acceptance)' -f ($foreign -join ', '))
        return $result
    }

    $result.Targets = @('shell-hung')
    $result.Skipped = $foreign
    $result.Note = ('-InjectHome without -Targets: only shell-hung; {0} skipped, because the AD-8 gate drops a keyboard Home over a foreign window (DW-75); Home from the remote over a foreign window is checked at the UM760 epic acceptance' -f ($foreign -join ', '))
    return $result
}

function Get-PassLine {
    # The last line of a passing run: a code 0 over the hung shell alone says which targets did not run, so it is not read as all of S10.
    param([object[]]$Skipped)
    $names = @($Skipped | Where-Object { $null -ne $_ })
    if ($names.Count -eq 0) { return 'OK' }
    return ('OK (shell-hung only; {0} not run: DW-75)' -f ($names -join ', '))
}

function Get-HomeStepResults {
    # Pure (AD-22): the result of each step of -Steps for its STEP line, from the facts of the run: step -> { result, reason }.
    # The mode of the run is `restore` with -Restore, else `s10`; a step `<mode>-<target>` belongs to the mode in its name. -Targets are the targets that the run measures;
    # -AllTargets (the lock stop of -Restore, which does not know its default list) means every target of the mode; -NeedsPerson are the targets that -InjectHome skipped (DW-75);
    # -SkipShellTop is -SkipShellTopPass; -Problems are the problems of the run; -Begun and -Ended are the steps that began and that ended; -NoHost and -NoClient are the targets that -Restore
    # skipped for want of hardware (the Sunshine host that does not answer; the Moonlight client or its host name); -CouldNotRun is a run that stopped before its first step, with -Reason.
    # The owner of a problem is the text before its first space or colon, as a target: the step is `<mode>-<target>`. A problem that starts with `run aborted: ` belongs to each step
    # of -Begun that is not in -Ended. A problem with no step of -Steps as its owner belongs to no step.
    # For each step, the first rule that fits:
    #   a step of the other mode: NOT-APPLICABLE with `not-selected` (the parameters of the call did not choose it; ticket 6.22);
    #   `s10-shell-top` with -SkipShellTop: NOT-APPLICABLE with `not-selected`;
    #   any other step whose target is not in -Targets (and no -AllTargets): NOT-APPLICABLE with `needs-person` when the target is in -NeedsPerson, else with `not-selected`;
    #   -CouldNotRun: the result that goes with -Reason (Get-StepReasonResult: COULD-NOT-RUN lock, NOT-APPLICABLE needs-person for the refusal of -InjectHome), and FAIL when there is no -Reason;
    #   a target in -NoHost: NOT-APPLICABLE with `no-hardware:moonlight-host`; a target in -NoClient (no Moonlight client, or no -MoonlightHost): `no-hardware:moonlight-client`;
    #   a problem of the step, or a problem that belongs to no step: FAIL;
    #   a step in -Begun and not in -Ended: FAIL;
    #   a step in -Ended: PASS;
    #   else FAIL (a step that the run did not reach, with no reason of the list).
    param(
        [string[]]$Steps = @(),
        [switch]$Restore,
        [string[]]$Targets = @(),
        [switch]$AllTargets,
        [string[]]$NeedsPerson = @(),
        [switch]$SkipShellTop,
        [string[]]$Problems = @(),
        [string[]]$Begun = @(),
        [string[]]$Ended = @(),
        [string[]]$NoHost = @(),
        [string[]]$NoClient = @(),
        [switch]$CouldNotRun,
        [string]$Reason = ''
    )
    $results = New-Object 'System.Collections.Generic.Dictionary[string,object]' ([System.StringComparer]::Ordinal)
    $mode = if ($Restore) { 'restore' } else { 's10' }
    $problemSteps = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    $orphan = $false
    foreach ($problem in $Problems) {
        $problemText = [string]$problem
        if ($problemText.StartsWith('run aborted: ', [StringComparison]::Ordinal)) {
            $owned = $false
            foreach ($begunStep in $Begun) {
                if (@($Steps) -ccontains $begunStep -and @($Ended) -cnotcontains $begunStep) { [void]$problemSteps.Add($begunStep); $owned = $true }
            }
            if (-not $owned) { $orphan = $true }
            continue
        }
        $owner = [regex]::Match($problemText, '^[^ :]+').Value
        if ($owner.Length -gt 0 -and @($Steps) -ccontains ($mode + '-' + $owner)) { [void]$problemSteps.Add($mode + '-' + $owner) }
        else { $orphan = $true }
    }
    foreach ($step in $Steps) {
        $result = 'NOT-APPLICABLE'; $why = ''
        $dash = $step.IndexOf('-')
        $stepMode = if ($dash -gt 0) { $step.Substring(0, $dash) } else { '' }
        $target = if ($dash -gt 0) { $step.Substring($dash + 1) } else { $step }
        if ($stepMode -cne $mode) { $result = 'NOT-APPLICABLE'; $why = 'not-selected' }
        elseif ($step -ceq 's10-shell-top' -and $SkipShellTop) { $result = 'NOT-APPLICABLE'; $why = 'not-selected' }
        elseif ($step -cne 's10-shell-top' -and -not $AllTargets -and @($Targets) -cnotcontains $target) {
            $result = 'NOT-APPLICABLE'
            $why = if (@($NeedsPerson) -ccontains $target) { 'needs-person' } else { 'not-selected' }
        }
        elseif ($CouldNotRun) { if ((Get-StepReasonResult -Reason $Reason).Length -gt 0) { $result = Get-StepReasonResult -Reason $Reason; $why = $Reason } else { $result = 'FAIL' } }
        elseif (@($NoHost) -ccontains $target) { $result = 'NOT-APPLICABLE'; $why = 'no-hardware:moonlight-host' }
        elseif (@($NoClient) -ccontains $target) { $result = 'NOT-APPLICABLE'; $why = 'no-hardware:moonlight-client' }
        elseif ($orphan -or $problemSteps.Contains($step)) { $result = 'FAIL' }
        elseif (@($Begun) -ccontains $step -and @($Ended) -cnotcontains $step) { $result = 'FAIL' }
        elseif (@($Ended) -ccontains $step) { $result = 'PASS' }
        else { $result = 'FAIL' }
        $results[$step] = [pscustomobject]@{ result = $result; reason = $why }
    }
    return , $results
}

function Write-HomeSteps {
    # AD-22: one STEP line for each step of $Steps, in its order, from the facts of the run (Get-HomeStepResults); it prints nothing else.
    # -Facts are the named parameters of Get-HomeStepResults after -Steps.
    param([hashtable]$Facts, [System.Collections.Generic.HashSet[string]]$Ledger = $null)
    $r = Get-HomeStepResults -Steps $Steps @Facts
    Write-StepResult -Id 's10-shell-hung' -Result $r['s10-shell-hung'].result -Reason $r['s10-shell-hung'].reason -Ledger $Ledger
    Write-StepResult -Id 's10-edge' -Result $r['s10-edge'].result -Reason $r['s10-edge'].reason -Ledger $Ledger
    Write-StepResult -Id 's10-moonlight' -Result $r['s10-moonlight'].result -Reason $r['s10-moonlight'].reason -Ledger $Ledger
    Write-StepResult -Id 's10-desktop' -Result $r['s10-desktop'].result -Reason $r['s10-desktop'].reason -Ledger $Ledger
    Write-StepResult -Id 's10-shell-top' -Result $r['s10-shell-top'].result -Reason $r['s10-shell-top'].reason -Ledger $Ledger
    Write-StepResult -Id 'restore-edge' -Result $r['restore-edge'].result -Reason $r['restore-edge'].reason -Ledger $Ledger
    Write-StepResult -Id 'restore-chrome' -Result $r['restore-chrome'].result -Reason $r['restore-chrome'].reason -Ledger $Ledger
    Write-StepResult -Id 'restore-moonlight' -Result $r['restore-moonlight'].result -Reason $r['restore-moonlight'].reason -Ledger $Ledger
    Write-StepResult -Id 'restore-desktop' -Result $r['restore-desktop'].result -Reason $r['restore-desktop'].reason -Ledger $Ledger
}

# ---------------------------------------------------------------------------
# Self-test: score the fixture without hardware
# ---------------------------------------------------------------------------

function Invoke-SelfTest {
    param([string]$FixturePath)

    $failed = New-Object System.Collections.Generic.List[string]
    # One CASE line for each case (AD-20); the name of a case is unique in the run (-Ledger).
    $caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    $report = {
        param([string]$Name, [bool]$Ok, [string]$Detail = '')
        if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $caseLedger }
        else { $failed.Add($Name); Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $caseLedger }
    }

    # Absolute windows in the fixture timeline, asserted in this order: 0/1/2/1.
    # The fourth window has one Home inside and two Home presses outside it (one exactly at `To`).
    $windows = @(
        [pscustomobject]@{ Name = 'missing'; From = '2026-10-21T12:00:01.000Z'; To = '2026-10-21T12:00:03.000Z'; Count = 0; Verdict = 'fail' }
        [pscustomobject]@{ Name = 'correct'; From = '2026-10-21T12:00:07.000Z'; To = '2026-10-21T12:00:09.000Z'; Count = 1; Verdict = 'pass' }
        [pscustomobject]@{ Name = 'double'; From = '2026-10-21T12:00:04.000Z'; To = '2026-10-21T12:00:06.000Z'; Count = 2; Verdict = 'fail' }
        [pscustomobject]@{ Name = 'outside'; From = '2026-10-21T12:00:10.000Z'; To = '2026-10-21T12:00:12.000Z'; Count = 1; Verdict = 'pass' }
    )

    if (-not (Test-Path -LiteralPath $FixturePath)) {
        & $report 'fixture' $false ("fixture not found: {0}" -f $FixturePath)
        Write-Host 'Self-test FAILED.'
        return 1
    }

    try {
        $entries = @(Read-LogEntries -Path @($FixturePath))
    }
    catch {
        & $report 'fixture' $false ("fixture unreadable: {0}" -f $_.Exception.Message)
        Write-Host 'Self-test FAILED.'
        return 1
    }

    # The run of the module's Get-RunEntries, from the fixture file; it includes the start line.
    $run = @(Get-RunEntries -ProcessId 4242 -Path @($FixturePath))

    $homes = @(Get-HomeActions -Entries $run)
    Write-Host ("fixture: {0} lines, {1} run entries, {2} action home" -f $entries.Count, $run.Count, $homes.Count)
    & $report 'fixture' ($run.Count -gt 0) 'fixture has no start entry for pid 4242, so no measurement window can be built'

    foreach ($window in $windows) {
        $result = Test-Press -Homes $homes -From (ConvertTo-Utc $window.From) -To (ConvertTo-Utc $window.To)

        $verdict = 'pass'
        if (-not $result.Ok) {
            $verdict = 'fail'
        }

        $details = New-Object System.Collections.Generic.List[string]
        if ($result.Count -ne $window.Count) {
            $details.Add(("SelfTest '{0}': count {1} instead of {2}" -f $window.Name, $result.Count, $window.Count))
        }

        if ($verdict -ne $window.Verdict) {
            $details.Add(("SelfTest '{0}': verdict {1} instead of {2}" -f $window.Name, $verdict, $window.Verdict))
        }

        & $report $window.Name ($details.Count -eq 0) ($details -join "`n")
    }

    # A correct action count plus a new browser window is still a failure.
    $correct = $windows | Where-Object { $_.Name -eq 'correct' } | Select-Object -First 1
    $browser = Test-Press -Homes $homes -From (ConvertTo-Utc $correct.From) -To (ConvertTo-Utc $correct.To) -NewBrowserWindow @('4242:1111')
    & $report 'browser window' (-not ($browser.Ok -or $browser.Reason -ne 'browser window')) "SelfTest 'browser window': expected failure reason 'browser window', got '$($browser.Reason)'"

    # Clean decision cases without Add-Type: window ids, new ids and the foreground rule (DW-13, DW-14).
    $expect = {
        param([string]$Name, $Actual, $Expected)
        & $report $Name (-not ($Actual -ne $Expected)) ("got '{0}' instead of '{1}'" -f $Actual, $Expected)
    }

    $decisionWindows = @(
        [pscustomobject]@{ Handle = [IntPtr]273; ProcessId = 4242; ProcessName = 'msedge'; Class = 'Chrome_WidgetWin_1'; Title = 'Netflix' }
        [pscustomobject]@{ Handle = [IntPtr]546; ProcessId = 4242; ProcessName = 'msedge'; Class = 'Chrome_WidgetWin_1'; Title = 'Second window' }
        [pscustomobject]@{ Handle = [IntPtr]777; ProcessId = 4242; ProcessName = 'msedge'; Class = 'Chrome_Tooltip_Window'; Title = '' }
        [pscustomobject]@{ Handle = [IntPtr]888; ProcessId = 5353; ProcessName = 'notepad'; Class = 'Chrome_WidgetWin_1'; Title = 'Other app' }
        [pscustomobject]@{ Handle = [IntPtr]1365; ProcessId = 4343; ProcessName = 'chrome'; Class = 'Chrome_WidgetWin_0'; Title = 'Chrome' }
    )

    & $expect 'two windows of one pid give two ids' ((Get-BrowserWindowIds -Windows $decisionWindows) -join ',') '4242:273,4242:546,4343:1365'
    & $expect 'tooltip window gives no id' ((Get-BrowserWindowIds -Windows @($decisionWindows[2])) -join ',') ''
    & $expect 'new window in the same process is new' ((Get-NewWindowIds -Before @('4242:273') -After @('4242:273', '4242:546')) -join ',') '4242:546'
    & $expect 'same handle is foreground' (Test-TargetForeground -Target 'edge' -ForegroundHandle ([IntPtr]273) -TargetHandle ([IntPtr]273) -ForegroundProcessName 'msedge' -ForegroundClass 'Chrome_WidgetWin_1') $true
    & $expect 'other window of the same process is not foreground' (Test-TargetForeground -Target 'edge' -ForegroundHandle ([IntPtr]546) -TargetHandle ([IntPtr]273) -ForegroundProcessName 'msedge' -ForegroundClass 'Chrome_WidgetWin_1') $false
    & $expect 'dwm ghost does not pass for a hung shell' (Test-TargetForeground -Target 'shell-hung' -ForegroundHandle ([IntPtr]900) -TargetHandle ([IntPtr]273) -ForegroundProcessName 'dwm' -ForegroundClass 'Ghost') $false
    & $expect 'real hung shell window passes for a hung shell' (Test-TargetForeground -Target 'shell-hung' -ForegroundHandle ([IntPtr]273) -TargetHandle ([IntPtr]273) -ForegroundProcessName 'MediaStation' -ForegroundClass 'HwndWrapper') $true

    & $expect 'ghost reason for the hung shell' (Get-NotForegroundReason -Target 'shell-hung' -ForegroundProcessName 'dwm') 'target not foreground (DWM ghost over the shell)'
    & $expect 'ghost reason for the shell on top' (Get-NotForegroundReason -Target 'shell-top' -ForegroundProcessName 'dwm') 'target not foreground (DWM ghost over the shell)'
    & $expect 'plain reason for edge' (Get-NotForegroundReason -Target 'edge' -ForegroundProcessName 'dwm') 'target not foreground'
    & $expect 'plain reason for another foreground process' (Get-NotForegroundReason -Target 'shell-hung' -ForegroundProcessName 'msedge') 'target not foreground'

    # Edge target (3.13): any titled Edge window, not only "Netflix"; tooltips, other processes and untitled windows are skipped.
    $edgeWindows = @(
        [pscustomobject]@{ Handle = [IntPtr]777; ProcessId = 4242; ProcessName = 'msedge'; Class = 'Chrome_Tooltip_Window'; Title = 'tip' }
        [pscustomobject]@{ Handle = [IntPtr]888; ProcessId = 5353; ProcessName = 'notepad'; Class = 'Chrome_WidgetWin_1'; Title = 'Other app' }
        [pscustomobject]@{ Handle = [IntPtr]999; ProcessId = 4242; ProcessName = 'msedge'; Class = 'Chrome_WidgetWin_1'; Title = '' }
        [pscustomobject]@{ Handle = [IntPtr]1111; ProcessId = 4242; ProcessName = 'msedge'; Class = 'Chrome_WidgetWin_1'; Title = 'Nowa karta - Microsoft Edge' }
        [pscustomobject]@{ Handle = [IntPtr]2222; ProcessId = 4242; ProcessName = 'msedge'; Class = 'Chrome_WidgetWin_1'; Title = 'Netflix - Microsoft Edge' }
    )
    & $expect 'edge window without Netflix in the title is found' ((Select-EdgeWindow -Windows $edgeWindows).ToInt64()) 1111
    & $expect 'edge title pattern selects the matching window' ((Select-EdgeWindow -Windows $edgeWindows -TitlePattern 'Netflix').ToInt64()) 2222
    & $expect 'edge title pattern without a match gives no window' ((Select-EdgeWindow -Windows $edgeWindows -TitlePattern 'Disney').ToInt64()) 0
    & $expect 'no edge window gives no window' ((Select-EdgeWindow -Windows @($edgeWindows[0], $edgeWindows[1])).ToInt64()) 0

    # Foreign Edge windows of the same process (DW-32): DevTools and PWA/app windows are not the default target.
    $foreignEdge = @(
        [pscustomobject]@{ Handle = [IntPtr]3001; ProcessId = 4242; ProcessName = 'msedge'; Class = 'Chrome_WidgetWin_1'; Title = 'DevTools - netflix.com/browse' }
        [pscustomobject]@{ Handle = [IntPtr]3002; ProcessId = 4242; ProcessName = 'msedge'; Class = 'Chrome_WidgetWin_1'; Title = 'DevTools - Microsoft Edge' }
        [pscustomobject]@{ Handle = [IntPtr]3003; ProcessId = 4242; ProcessName = 'msedge'; Class = 'Chrome_WidgetWin_1'; Title = 'Spotify' }
        [pscustomobject]@{ Handle = [IntPtr]3004; ProcessId = 4242; ProcessName = 'msedge'; Class = 'Chrome_WidgetWin_1'; Title = ('Netflix and 2 more pages - Osobiste - Microsoft{0} Edge' -f [char]0x200B) }
    )
    & $expect 'default edge target skips DevTools and PWA windows' ((Select-EdgeWindow -Windows $foreignEdge).ToInt64()) 3004
    & $expect 'only DevTools and PWA windows give no default target' ((Select-EdgeWindow -Windows @($foreignEdge[0], $foreignEdge[1], $foreignEdge[2])).ToInt64()) 0
    & $expect 'explicit edge title may select a PWA window' ((Select-EdgeWindow -Windows $foreignEdge -TitlePattern 'Spotify').ToInt64()) 3003

    # Order of the default targets (3.13): the hung shell is measured first (before any MinimizeAll can leave it
    # behind a DWM ghost) and the desktop last.
    if (-not $script:TargetsBound) {
        & $expect 'default targets start with the hung shell' $Targets[0] 'shell-hung'
        & $expect 'default targets end with the desktop' $Targets[$Targets.Count - 1] 'desktop'
    }
    & $expect 'dwm ghost does not pass for edge' (Test-TargetForeground -Target 'edge' -ForegroundHandle ([IntPtr]900) -TargetHandle ([IntPtr]273) -ForegroundProcessName 'dwm' -ForegroundClass 'Ghost') $false
    & $expect 'explorer WorkerW passes for desktop' (Test-TargetForeground -Target 'desktop' -ForegroundHandle ([IntPtr]901) -TargetHandle ([IntPtr]902) -ForegroundProcessName 'explorer' -ForegroundClass 'WorkerW') $true
    & $expect 'explorer Progman passes for desktop' (Test-TargetForeground -Target 'desktop' -ForegroundHandle ([IntPtr]901) -TargetHandle ([IntPtr]902) -ForegroundProcessName 'explorer' -ForegroundClass 'Progman') $true
    & $expect 'explorer window of another class does not pass for desktop' (Test-TargetForeground -Target 'desktop' -ForegroundHandle ([IntPtr]901) -TargetHandle ([IntPtr]902) -ForegroundProcessName 'explorer' -ForegroundClass 'CabinetWClass') $false
    & $expect 'foreign WorkerW does not pass for desktop' (Test-TargetForeground -Target 'desktop' -ForegroundHandle ([IntPtr]901) -TargetHandle ([IntPtr]902) -ForegroundProcessName 'wallpaperapp' -ForegroundClass 'WorkerW') $false
    & $expect 'explorer WorkerW does not pass for edge' (Test-TargetForeground -Target 'edge' -ForegroundHandle ([IntPtr]901) -TargetHandle ([IntPtr]902) -ForegroundProcessName 'explorer' -ForegroundClass 'WorkerW') $false

    # -InjectHome over foreign windows (DW-75): explicit targets are refused, the default ones shrink to the hung
    # shell with a note; -Restore, the hung shell alone and a run without -InjectHome are unchanged.
    $plan = Resolve-InjectHomeTargets -Targets @('edge') -InjectHome -TargetsBound
    & $expect 'inject over explicit edge is refused naming DW-75' ($plan.Refusal -like '-InjectHome over edge: the AD-8 gate*(DW-75)*') $true
    $plan = Resolve-InjectHomeTargets -Targets @('shell-hung', 'edge', 'moonlight', 'desktop') -InjectHome -TargetsBound
    & $expect 'inject over explicit foreign targets names all three' ($plan.Refusal -like '-InjectHome over edge, moonlight, desktop:*') $true
    $plan = Resolve-InjectHomeTargets -Targets @('shell-hung', 'edge', 'moonlight', 'desktop') -InjectHome
    & $expect 'inject over the default targets keeps only the hung shell' (($plan.Targets -join ',') + '|' + ($null -eq $plan.Refusal)) 'shell-hung|True'
    & $expect 'inject over the default targets notes the skipped ones' ($plan.Note -like '-InjectHome without -Targets: only shell-hung; edge, moonlight, desktop skipped*(DW-75)*') $true
    & $expect 'inject over the default targets names the skipped ones for the final line' (@($plan.Skipped) -join ',') 'edge,moonlight,desktop'
    & $expect 'the final line names the skipped targets' (Get-PassLine -Skipped $plan.Skipped) 'OK (shell-hung only; edge, moonlight, desktop not run: DW-75)'
    & $expect 'the final line with nothing skipped' (Get-PassLine -Skipped @()) 'OK'
    $plan = Resolve-InjectHomeTargets -Targets @('shell-hung') -InjectHome -TargetsBound
    & $expect 'inject over the hung shell only is unchanged' (($plan.Targets -join ',') + '|' + ($null -eq $plan.Refusal) + '|' + ($null -eq $plan.Note)) 'shell-hung|True|True'
    $plan = Resolve-InjectHomeTargets -Targets @('edge', 'moonlight', 'desktop') -InjectHome -Restore -TargetsBound
    & $expect 'restore with inject is unchanged' (($plan.Targets -join ',') + '|' + ($null -eq $plan.Refusal) + '|' + ($null -eq $plan.Note)) 'edge,moonlight,desktop|True|True'
    $plan = Resolve-InjectHomeTargets -Targets @('edge', 'moonlight', 'desktop') -TargetsBound
    & $expect 'no inject is unchanged' (($plan.Targets -join ',') + '|' + ($null -eq $plan.Refusal) + '|' + ($null -eq $plan.Note)) 'edge,moonlight,desktop|True|True'

    # Target selection from `appWindowAttached` (DW-13/14/15/32): last entry, tree of `rootPid`, ownerless
    # `Chrome_WidgetWin_1`; a foreign msedge, another profile, owned windows and `Chrome_WidgetWin_0` are skipped.
    $attachedLines = @(
        '{"ts":"2026-10-27T10:00:00.000Z","level":"info","src":"host","msg":"appWindowAttached","data":{"appId":"restore-edge","hwnd":100,"rootPid":500}}'
        '{"ts":"2026-10-27T10:00:01.000Z","level":"info","src":"host","msg":"appWindowAttached","data":{"appId":"other","hwnd":150,"rootPid":900}}'
        '{"ts":"2026-10-27T10:00:02.000Z","level":"info","src":"host","msg":"appWindowAttached","data":{"appId":"restore-edge","hwnd":200,"rootPid":600}}'
    )
    $attachedEntries = @($attachedLines | ForEach-Object { $_ | ConvertFrom-Json })
    $attached = Get-AttachedTarget -Entries $attachedEntries -AppId 'restore-edge'
    & $expect 'last appWindowAttached gives hwnd' $attached.Hwnd 200
    & $expect 'last appWindowAttached gives rootPid' $attached.RootPid 600
    & $expect 'no appWindowAttached gives no target' ($null -eq (Get-AttachedTarget -Entries $attachedEntries -AppId 'missing')) $true
    & $expect 'no attached target gives no window' (Select-RestoreTargetWindow -Windows @() -Attached $null -TreePids @(600)).ToInt64() 0

    $parents = @{ 601 = 600; 602 = 601; 700 = 1; 603 = 700 }
    $tree = @(Get-ProcessTree -RootPid 600 -ParentOf $parents)
    & $expect 'process tree holds root and descendants' (($tree | Sort-Object) -join ',') '600,601,602'
    & $expect 'process tree survives a cycle' ((Get-ProcessTree -RootPid 10 -ParentOf @{ 10 = 11; 11 = 10 } | Sort-Object) -join ',') '10,11'

    $restoreWindows = @(
        [pscustomobject]@{ Handle = [IntPtr]1; ProcessId = 600; ProcessName = 'msedge'; Owner = 77; Class = 'Chrome_WidgetWin_1'; Title = 'owned popup' }
        [pscustomobject]@{ Handle = [IntPtr]2; ProcessId = 600; ProcessName = 'msedge'; Owner = 0; Class = 'Chrome_WidgetWin_0'; Title = 'helper' }
        [pscustomobject]@{ Handle = [IntPtr]3; ProcessId = 999; ProcessName = 'msedge'; Owner = 0; Class = 'Chrome_WidgetWin_1'; Title = 'other profile' }
        [pscustomobject]@{ Handle = [IntPtr]4; ProcessId = 5353; ProcessName = 'notepad'; Owner = 0; Class = 'Chrome_WidgetWin_1'; Title = 'foreign' }
        [pscustomobject]@{ Handle = [IntPtr]5; ProcessId = 602; ProcessName = 'msedge'; Owner = 0; Class = 'Chrome_WidgetWin_1'; Title = '' }
        [pscustomobject]@{ Handle = [IntPtr]6; ProcessId = 600; ProcessName = 'msedge'; Owner = 0; Class = 'Chrome_WidgetWin_1'; Title = 'second in tree' }
    )
    & $expect 'restore target: only ownerless Chrome_WidgetWin_1 of the tree, first match' (Select-RestoreTargetWindow -Windows $restoreWindows -Attached $attached -TreePids $tree).ToInt64() 5
    $loggedHwnd = [pscustomobject]@{ Hwnd = 6; RootPid = 600 }
    & $expect 'restore target prefers the logged hwnd when it qualifies' (Select-RestoreTargetWindow -Windows $restoreWindows -Attached $loggedHwnd -TreePids $tree).ToInt64() 6
    $ownedHwnd = [pscustomobject]@{ Hwnd = 1; RootPid = 600 }
    & $expect 'restore target ignores a logged hwnd that has an owner' (Select-RestoreTargetWindow -Windows $restoreWindows -Attached $ownedHwnd -TreePids $tree).ToInt64() 5
    & $expect 'restore target: only foreign and other-profile windows gives none' (Select-RestoreTargetWindow -Windows @($restoreWindows[2], $restoreWindows[3]) -Attached $attached -TreePids $tree).ToInt64() 0
    $moonWindows = @([pscustomobject]@{ Handle = [IntPtr]8; ProcessId = 600; ProcessName = 'Moonlight'; Owner = 0; Class = 'SDL_app'; Title = 'Moonlight' })
    & $expect 'moonlight target takes any class' (Select-RestoreTargetWindow -Windows $moonWindows -Attached $attached -TreePids $tree -AnyClass).ToInt64() 8
    & $expect 'browser target rejects a non-browser class' (Select-RestoreTargetWindow -Windows $moonWindows -Attached $attached -TreePids $tree).ToInt64() 0
    & $expect 'edge selector with a tree skips owners, helpers and other processes' (Select-EdgeWindow -Windows $restoreWindows -TreePids $tree).ToInt64() 5
    & $expect 'edge selector without a tree skips owned windows' (Select-EdgeWindow -Windows @($restoreWindows[0], $restoreWindows[5]) -TitlePattern 'second').ToInt64() 6
    & $expect 'owned browser window gives no id' ((Get-BrowserWindowIds -Windows @($restoreWindows[0])) -join ',') ''

    # Restore verdict (OS state after Home).
    $okVerdict = Test-RestoreVerdict -Target 'edge' -ShellForeground $true -TargetIconic $true -TargetVisible $true
    & $expect 'restore verdict pass' ('{0}/{1}' -f $okVerdict.Ok, $okVerdict.Reason) 'True/ok'
    & $expect 'restore verdict: shell not foreground' (Test-RestoreVerdict -Target 'edge' -ShellForeground $false -TargetIconic $true -TargetVisible $true).Reason 'shell not foreground'
    & $expect 'restore verdict: target not minimized' (Test-RestoreVerdict -Target 'chrome' -ShellForeground $true -TargetIconic $false -TargetVisible $true).Reason 'target not minimized'
    & $expect 'restore verdict: target not visible' (Test-RestoreVerdict -Target 'edge' -ShellForeground $true -TargetIconic $true -TargetVisible $false).Reason 'target not visible'
    & $expect 'restore verdict: browser window' (Test-RestoreVerdict -Target 'edge' -ShellForeground $true -TargetIconic $true -TargetVisible $true -NewBrowserWindow @('600:9')).Reason 'browser window'
    & $expect 'restore verdict: desktop needs no target window' (Test-RestoreVerdict -Target 'desktop' -ShellForeground $true -TargetIconic $false -TargetVisible $false).Ok $true

    # Which host served the tile (log of the run).
    $hostEntry = { param($msg, $src = 'host', $data = @{}) [pscustomobject]@{ msg = $msg; src = $src; data = [pscustomobject]$data } }
    $browserHost = & $hostEntry 'browserHostEnabled' 'app' @{ apps = 1 }
    $moonHost = & $hostEntry 'moonlightHostEnabled' 'app' @{ apps = 0; programSource = $null }
    $moonHarness = & $hostEntry 'devHarnessEnabled' 'app' @{ type = 'Moonlight'; apps = 0 }
    $webHarness = & $hostEntry 'devHarnessEnabled' 'app' @{ type = 'Web'; apps = 1 }
    $browserLaunch = & $hostEntry 'appLaunch' 'browser' @{ appId = 'restore-edge' }
    $hostLaunch = & $hostEntry 'appLaunch' 'host' @{ appId = 'restore-edge' }
    $cdp = & $hostEntry 'cdpConnected' 'browser' @{ appId = 'restore-edge' }
    $hello = & $hostEntry 'pageHello' 'browser' @{ appId = 'restore-edge'; service = 'netflix' }
    $otherHello = & $hostEntry 'pageHello' 'browser' @{ appId = 'other'; service = 'netflix' }
    $webOk = @($browserHost, $moonHost, $browserLaunch, $cdp, $hello)
    & $expect 'host check: web through BrowserHost passes, the Moonlight host entry is allowed' (@(Get-RestoreHostProblems -Target 'edge' -AppId 'restore-edge' -Entries $webOk) -join ';') ''
    & $expect 'host check: desktop and chrome are web tiles too' (@(Get-RestoreHostProblems -Target 'desktop' -AppId 'restore-edge' -Entries $webOk) -join ';') ''
    & $expect 'host check: web without browserHostEnabled' (@(Get-RestoreHostProblems -Target 'edge' -AppId 'restore-edge' -Entries @($browserLaunch, $cdp, $hello)) -join ';') 'no browserHostEnabled entry'
    & $expect 'host check: web without appLaunch' (@(Get-RestoreHostProblems -Target 'edge' -AppId 'restore-edge' -Entries @($browserHost, $cdp, $hello)) -join ';') 'no appLaunch entry'
    & $expect 'host check: web launched by another source' (@(Get-RestoreHostProblems -Target 'chrome' -AppId 'restore-edge' -Entries @($browserHost, $hostLaunch, $cdp, $hello)) -join ';') "appLaunch src is 'host', expected 'browser'"
    & $expect 'host check: web without cdpConnected' (@(Get-RestoreHostProblems -Target 'edge' -AppId 'restore-edge' -Entries @($browserHost, $browserLaunch, $hello)) -join ';') 'no cdpConnected entry'
    & $expect 'host check: cdpConnected of another app does not count' (@(Get-RestoreHostProblems -Target 'edge' -AppId 'other' -Entries @($browserHost, (& $hostEntry 'appLaunch' 'browser' @{ appId = 'other' }), $cdp, $otherHello)) -join ';') 'no cdpConnected entry'
    & $expect 'host check: web with a harness entry fails' (@(Get-RestoreHostProblems -Target 'edge' -AppId 'restore-edge' -Entries @($browserHost, $webHarness, $browserLaunch, $cdp, $hello)) -join ';') 'devHarnessEnabled x1, expected 0'
    & $expect 'host check: web with a Moonlight harness entry fails too' (@(Get-RestoreHostProblems -Target 'edge' -AppId 'restore-edge' -Entries @($browserHost, $moonHarness, $browserLaunch, $cdp, $hello)) -join ';') 'devHarnessEnabled x1, expected 0'
    & $expect 'host check: web without pageHello' (@(Get-RestoreHostProblems -Target 'edge' -AppId 'restore-edge' -Entries @($browserHost, $browserLaunch, $cdp)) -join ';') 'no pageHello entry'
    & $expect 'host check: pageHello of another app does not count' (@(Get-RestoreHostProblems -Target 'edge' -AppId 'restore-edge' -Entries @($browserHost, $browserLaunch, $cdp, $otherHello)) -join ';') 'no pageHello entry'
    $moonLaunch = & $hostEntry 'appLaunch' 'host' @{ appId = 'restore-moonlight' }
    & $expect 'host check: moonlight through MoonlightHost passes' (@(Get-RestoreHostProblems -Target 'moonlight' -AppId 'restore-moonlight' -Entries @($browserHost, $moonHost, $moonLaunch)) -join ';') ''
    & $expect 'host check: moonlight without moonlightHostEnabled' (@(Get-RestoreHostProblems -Target 'moonlight' -AppId 'restore-moonlight' -Entries @($browserHost, $moonLaunch)) -join ';') 'moonlightHostEnabled x0, expected 1'
    & $expect 'host check: moonlight with two host entries' (@(Get-RestoreHostProblems -Target 'moonlight' -AppId 'restore-moonlight' -Entries @($moonHost, $moonHost, $moonLaunch)) -join ';') 'moonlightHostEnabled x2, expected 1'
    & $expect 'host check: moonlight with a harness entry (the old route)' (@(Get-RestoreHostProblems -Target 'moonlight' -AppId 'restore-moonlight' -Entries @($moonHost, $moonHarness, $moonLaunch)) -join ';') 'devHarnessEnabled x1, expected 0'
    & $expect 'host check: moonlight launched by another source' (@(Get-RestoreHostProblems -Target 'moonlight' -AppId 'restore-moonlight' -Entries @($moonHost, (& $hostEntry 'appLaunch' 'browser' @{ appId = 'restore-moonlight' }))) -join ';') "appLaunch src is 'browser', expected 'host'"

    # Moonlight "n/a" (not counted) and the generated apps.json.
    $existingFile = $Fixture
    & $expect 'moonlight n/a without a client path' (Get-RestoreSkipReason -Target 'moonlight' -MoonlightExe '' -MoonlightHostName 'pc' -SunshineReachable $true) 'Moonlight.exe not found: '
    & $expect 'moonlight n/a without the file' ((Get-RestoreSkipReason -Target 'moonlight' -MoonlightExe 'Z:\no\Moonlight.exe' -MoonlightHostName 'pc' -SunshineReachable $true) -like 'Moonlight.exe not found*') $true
    & $expect 'moonlight n/a without the host' (Get-RestoreSkipReason -Target 'moonlight' -MoonlightExe $existingFile -MoonlightHostName '' -SunshineReachable $true) 'no -MoonlightHost'
    & $expect 'moonlight n/a without Sunshine' (Get-RestoreSkipReason -Target 'moonlight' -MoonlightExe $existingFile -MoonlightHostName 'pc' -SunshineReachable $false) 'Sunshine port not reachable'
    & $expect 'moonlight applies with everything present' (Get-RestoreSkipReason -Target 'moonlight' -MoonlightExe $existingFile -MoonlightHostName 'pc' -SunshineReachable $true) ''
    & $expect 'edge never n/a' (Get-RestoreSkipReason -Target 'edge') ''
    # Ticket 6.23: the skips of the restore run split into the Sunshine host and the Moonlight client, with the real texts of Get-RestoreSkipReason.
    $skipSummary = @(
        [pscustomobject]@{ Target = 'edge'; Skipped = $false; Reason = '' },
        [pscustomobject]@{ Target = 'moonlight'; Skipped = $true; Reason = (Get-RestoreSkipReason -Target 'moonlight' -MoonlightExe $existingFile -MoonlightHostName 'pc' -SunshineReachable $false) })
    $splitHost = Get-RestoreSkipTargets -Summary $skipSummary
    & $expect 'skip split: an unreachable Sunshine port is the host' ('host=[{0}] client=[{1}]' -f (@($splitHost.NoHost) -join ','), (@($splitHost.NoClient) -join ',')) 'host=[moonlight] client=[]'
    foreach ($skipCase in @(@{ Name = 'no client file'; Exe = 'Z:\no\Moonlight.exe'; HostName = 'pc' }, @{ Name = 'no host name'; Exe = $existingFile; HostName = '' })) {
        $splitClient = Get-RestoreSkipTargets -Summary @([pscustomobject]@{ Target = 'moonlight'; Skipped = $true; Reason = (Get-RestoreSkipReason -Target 'moonlight' -MoonlightExe $skipCase.Exe -MoonlightHostName $skipCase.HostName -SunshineReachable $true) })
        & $expect ('skip split: ' + $skipCase.Name + ' is the client') ('host=[{0}] client=[{1}]' -f (@($splitClient.NoHost) -join ','), (@($splitClient.NoClient) -join ',')) 'host=[] client=[moonlight]'
    }
    & $expect 'skip split: no skip is in neither list' (@((Get-RestoreSkipTargets -Summary @($skipSummary[0])).NoHost).Count + @((Get-RestoreSkipTargets -Summary @($skipSummary[0])).NoClient).Count) 0
    $splitOther = Get-RestoreSkipTargets -Summary @([pscustomobject]@{ Target = 'moonlight'; Skipped = $true; Reason = 'a skip with another text' })
    & $expect 'skip split: a skip with another text is in neither list' (@($splitOther.NoHost).Count + @($splitOther.NoClient).Count) 0

    $edgeJson = New-RestoreAppsJson -Target 'edge' | ConvertFrom-Json
    & $expect 'generated edge apps.json has one web tile off the agent client port 9222' ('{0}/{1}/{2}/{3}/{4}' -f @($edgeJson.apps).Count, $edgeJson.apps[0].type, $edgeJson.apps[0].id, $edgeJson.apps[0].browser, $edgeJson.apps[0].cdpPort) '1/web/restore-edge/edge/9224'
    $chromeJson = New-RestoreAppsJson -Target 'chrome' | ConvertFrom-Json
    & $expect 'generated chrome apps.json uses chrome' ('{0}/{1}/{2}' -f $chromeJson.apps[0].id, $chromeJson.apps[0].browser, $chromeJson.apps[0].cdpPort) 'restore-chrome/chrome/9224'
    $moonJson = New-RestoreAppsJson -Target 'moonlight' -MoonlightHostName 'pc' -MoonlightAppName 'Desktop' | ConvertFrom-Json
    & $expect 'generated moonlight apps.json has host and app' ('{0}/{1}/{2}/{3}' -f @($moonJson.apps).Count, $moonJson.apps[0].type, $moonJson.apps[0].host, $moonJson.apps[0].app) '1/moonlight/pc/Desktop'
    $desktopJson = New-RestoreAppsJson -Target 'desktop' | ConvertFrom-Json
    & $expect 'generated desktop apps.json uses an edge tile' ('{0}/{1}/{2}' -f $desktopJson.apps[0].id, $desktopJson.apps[0].browser, $desktopJson.apps[0].cdpPort) 'restore-desktop/edge/9224'

    # ---------------------------------------------------------------------------
    # Ticket 3.19 (AD-22): the STEP lines of this check, with its two modes and one `$Steps` of 9 steps.
    # steps: Write-HomeSteps on fake facts, the lines compared with the lists of this test (not with the list of the check) and with Get-StepLineProblems.
    # wiring: what the real run puts into the facts, read from the AST of this file; fake facts cannot reach it (DW-431 stays open).
    # entry: this check as a child of the same edition. Without MediaStation.exe it stops at its first check, after the real calls of Write-HomeSteps. With stand-ins and
    # -SeamProcessName the real -Restore runs to its end (DW-444): its exit code and STEP lines come from Invoke-RestoreRun, not from fake facts.
    # ---------------------------------------------------------------------------
    $s10Steps = @('s10-shell-hung', 's10-edge', 's10-moonlight', 's10-desktop', 's10-shell-top')
    $restoreSteps = @('restore-edge', 'restore-chrome', 'restore-moonlight', 'restore-desktop')

    $with = {
        param([hashtable]$Base, [hashtable]$Extra)
        $copy = $Base.Clone()
        foreach ($key in $Extra.Keys) { $copy[$key] = $Extra[$key] }
        return $copy
    }

    $stepCase = {
        # -Expect: step -> `RESULT` or `RESULT reason`. A step that it does not name is PASS in the mode of the run and NOT-APPLICABLE not-selected in the other mode.
        param([string]$Name, [hashtable]$Facts, [hashtable]$Expect = @{})
        $own = if ($Facts.ContainsKey('Restore') -and $Facts['Restore']) { $restoreSteps } else { $s10Steps }
        $wantLines = New-Object System.Collections.Generic.List[string]
        foreach ($one in ($s10Steps + $restoreSteps)) {
            $what = if ($Expect.ContainsKey($one)) { [string]$Expect[$one] } elseif ($own -ccontains $one) { 'PASS' } else { 'NOT-APPLICABLE not-selected' }
            $wantLines.Add("STEP $one $what")
        }
        $want = ($wantLines -join '; ') + ' | line problems: 0'
        try {
            $ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
            $lines = @(& { Write-HomeSteps -Facts $Facts -Ledger $ledger } 6>&1 | ForEach-Object { [string]$_ })
            $lineProblems = @(Get-StepLineProblems -Lines $lines -Steps $Steps)
            $got = ($lines -join '; ') + ' | line problems: ' + $lineProblems.Count + $(if ($lineProblems.Count -gt 0) { ' (' + ($lineProblems -join ' / ') + ')' } else { '' })
        }
        catch { $got = 'THROW: ' + $_.Exception.Message }
        & $report $Name ($got -ceq $want) ("got: {0}`nexpected: {1}" -f $got, $want)
    }

    $declared = ($s10Steps + $restoreSteps) -join ','
    & $report 'steps: the declared steps' ($declared -ceq (@($Steps) -join ',')) ("`$Steps of the check: {0}`nexpected: {1}" -f (@($Steps) -join ','), $declared)

    $sFull = @{ Targets = @('shell-hung', 'edge', 'moonlight', 'desktop'); Begun = $s10Steps; Ended = $s10Steps }
    $rFull = @{ Restore = $true; Targets = @('edge', 'chrome', 'moonlight', 'desktop'); Begun = $restoreSteps; Ended = $restoreSteps }
    $sInjected = @{ Targets = @('shell-hung'); NeedsPerson = @('edge', 'moonlight', 'desktop'); Begun = @('s10-shell-hung', 's10-shell-top'); Ended = @('s10-shell-hung', 's10-shell-top') }
    $needsPerson = @{ 's10-edge' = 'NOT-APPLICABLE needs-person'; 's10-moonlight' = 'NOT-APPLICABLE needs-person'; 's10-desktop' = 'NOT-APPLICABLE needs-person' }

    & $stepCase 'steps: a full S10 run' $sFull
    & $stepCase 'steps: S10 presses that failed' (& $with $sFull @{ Problems = @('edge press 2: no action', 'shell-top press 1: browser window') }) @{ 's10-edge' = 'FAIL'; 's10-shell-top' = 'FAIL' }
    & $stepCase 'steps: S10 stop of pass 2' (& $with $sFull @{ Problems = @('shell-top: no stop entry') }) @{ 's10-shell-top' = 'FAIL' }
    & $stepCase 'steps: S10 injected over the default targets' $sInjected $needsPerson
    & $stepCase 'steps: S10 explicit targets' @{ Targets = @('edge', 'desktop'); Begun = @('s10-edge', 's10-desktop', 's10-shell-top'); Ended = @('s10-edge', 's10-desktop', 's10-shell-top') } @{ 's10-shell-hung' = 'NOT-APPLICABLE not-selected'; 's10-moonlight' = 'NOT-APPLICABLE not-selected' }
    & $stepCase 'steps: S10 without the shell-top pass' (& $with $sFull @{ SkipShellTop = $true; Begun = @('s10-shell-hung', 's10-edge', 's10-moonlight', 's10-desktop'); Ended = @('s10-shell-hung', 's10-edge', 's10-moonlight', 's10-desktop') }) @{ 's10-shell-top' = 'NOT-APPLICABLE not-selected' }
    & $stepCase 'steps: S10 run aborted in edge' (& $with $sFull @{ Problems = @('run aborted: x'); Begun = @('s10-shell-hung', 's10-edge'); Ended = @('s10-shell-hung') }) @{ 's10-edge' = 'FAIL'; 's10-moonlight' = 'FAIL'; 's10-desktop' = 'FAIL'; 's10-shell-top' = 'FAIL' }
    & $stepCase 'steps: S10 run aborted in pass 2' (& $with $sFull @{ Problems = @('run aborted: MediaStation window did not appear within 30s in pass 2.'); Ended = @('s10-shell-hung', 's10-edge', 's10-moonlight', 's10-desktop') }) @{ 's10-shell-top' = 'FAIL' }
    $allFail = @{}; foreach ($one in $s10Steps) { $allFail[$one] = 'FAIL' }
    & $stepCase 'steps: S10 run aborted before the first press' (& $with $sFull @{ Problems = @('run aborted: MediaStation.exe not found: x'); Begun = @(); Ended = @() }) $allFail
    & $stepCase 'steps: S10 a problem of an unknown target' @{ Targets = @('shell-hung', 'chrome'); Problems = @('chrome press 1: no target window'); Begun = @('s10-shell-hung', 's10-chrome', 's10-shell-top'); Ended = @('s10-shell-hung', 's10-chrome', 's10-shell-top') } @{ 's10-shell-hung' = 'FAIL'; 's10-shell-top' = 'FAIL'; 's10-edge' = 'NOT-APPLICABLE not-selected'; 's10-moonlight' = 'NOT-APPLICABLE not-selected'; 's10-desktop' = 'NOT-APPLICABLE not-selected' }
    $allNoBuild = @{}; foreach ($one in $s10Steps) { $allNoBuild[$one] = 'COULD-NOT-RUN no-build' }
    & $stepCase 'steps: S10 no build' @{ Targets = @('shell-hung', 'edge', 'moonlight', 'desktop'); CouldNotRun = $true; Reason = 'no-build' } $allNoBuild
    $allLock = @{}; foreach ($one in $s10Steps) { $allLock[$one] = 'COULD-NOT-RUN lock' }
    & $stepCase 'steps: S10 lock' @{ Targets = @('shell-hung', 'edge', 'moonlight', 'desktop'); CouldNotRun = $true; Reason = 'lock' } $allLock
    & $stepCase 'steps: S10 lock injected over the default targets' @{ Targets = @('shell-hung'); NeedsPerson = @('edge', 'moonlight', 'desktop'); CouldNotRun = $true; Reason = 'lock' } (& $with $needsPerson @{ 's10-shell-hung' = 'COULD-NOT-RUN lock'; 's10-shell-top' = 'COULD-NOT-RUN lock' })
    # A refusal that no reason of the list fits is FAIL; the targets that -Targets does not name are not-selected (ticket 6.22).
    & $stepCase 'steps: S10 refused over edge' @{ Targets = @('edge'); CouldNotRun = $true; Reason = 'needs-person' } @{ 's10-edge' = 'NOT-APPLICABLE needs-person'; 's10-shell-top' = 'NOT-APPLICABLE needs-person'; 's10-shell-hung' = 'NOT-APPLICABLE not-selected'; 's10-moonlight' = 'NOT-APPLICABLE not-selected'; 's10-desktop' = 'NOT-APPLICABLE not-selected' }
    & $stepCase 'steps: S10 refused' @{ Targets = @('edge'); CouldNotRun = $true; Reason = '' } @{ 's10-edge' = 'FAIL'; 's10-shell-top' = 'FAIL'; 's10-shell-hung' = 'NOT-APPLICABLE not-selected'; 's10-moonlight' = 'NOT-APPLICABLE not-selected'; 's10-desktop' = 'NOT-APPLICABLE not-selected' }

    & $stepCase 'steps: a full restore run' $rFull
    & $stepCase 'steps: restore without a Moonlight host' (& $with $rFull @{ NoHost = @('moonlight') }) @{ 'restore-moonlight' = 'NOT-APPLICABLE no-hardware:moonlight-host' }
    & $stepCase 'steps: restore without a Moonlight client' (& $with $rFull @{ NoClient = @('moonlight') }) @{ 'restore-moonlight' = 'NOT-APPLICABLE no-hardware:moonlight-client' }
    & $stepCase 'steps: restore problems' (& $with $rFull @{ Problems = @('chrome press 2: target not minimized', 'edge host: no pageHello entry', 'desktop: 3/4') }) @{ 'restore-chrome' = 'FAIL'; 'restore-edge' = 'FAIL'; 'restore-desktop' = 'FAIL' }
    & $stepCase 'steps: restore target aborted' (& $with $rFull @{ Problems = @('moonlight: run aborted: x') }) @{ 'restore-moonlight' = 'FAIL' }
    $restoreFail = @{}; foreach ($one in $restoreSteps) { $restoreFail[$one] = 'FAIL' }
    & $stepCase 'steps: restore run aborted before the first target' (& $with $rFull @{ Problems = @('run aborted: MediaStation.exe not found: x'); Begun = @(); Ended = @() }) $restoreFail
    $restoreNoBuild = @{}; foreach ($one in $restoreSteps) { $restoreNoBuild[$one] = 'COULD-NOT-RUN no-build' }
    & $stepCase 'steps: restore no build' @{ Restore = $true; AllTargets = $true; Targets = @(); CouldNotRun = $true; Reason = 'no-build' } $restoreNoBuild
    $restoreLock = @{}; foreach ($one in $restoreSteps) { $restoreLock[$one] = 'COULD-NOT-RUN lock' }
    & $stepCase 'steps: restore lock with the default targets' @{ Restore = $true; AllTargets = $true; Targets = @(); CouldNotRun = $true; Reason = 'lock' } $restoreLock
    & $stepCase 'steps: restore explicit targets' @{ Restore = $true; Targets = @('edge'); Begun = @('restore-edge'); Ended = @('restore-edge') } @{ 'restore-chrome' = 'NOT-APPLICABLE not-selected'; 'restore-moonlight' = 'NOT-APPLICABLE not-selected'; 'restore-desktop' = 'NOT-APPLICABLE not-selected' }
    # A chosen mode that does not start (a resource in use) has the reason of the cause on the steps it chose, and no step of its mode has not-selected by mistake; the steps of the other mode and the other targets are not-selected, as the call chose (ticket 6.22).
    & $stepCase 'steps: restore that does not start (busy)' @{ Restore = $true; Targets = @('edge'); CouldNotRun = $true; Reason = 'busy' } @{ 'restore-edge' = 'COULD-NOT-RUN busy'; 'restore-chrome' = 'NOT-APPLICABLE not-selected'; 'restore-moonlight' = 'NOT-APPLICABLE not-selected'; 'restore-desktop' = 'NOT-APPLICABLE not-selected' }

    # --- wiring: the AST of this file ---
    $selfAst = [System.Management.Automation.Language.Parser]::ParseFile($PSCommandPath, [ref]$null, [ref]$null)

    $placeOf = {
        # The name of the function that holds the node, or `script`.
        param($Node)
        $up = $Node.Parent
        while ($null -ne $up -and $up -isnot [System.Management.Automation.Language.FunctionDefinitionAst]) { $up = $up.Parent }
        if ($null -eq $up) { return 'script' }
        return $up.Name
    }

    $slotOf = {
        # The statement that holds the node directly in a block, with all the statements of that block and its place in them.
        param($Node)
        $statement = $Node
        while ($null -ne $statement.Parent) {
            $parent = $statement.Parent
            if ($parent -is [System.Management.Automation.Language.StatementBlockAst] -or $parent -is [System.Management.Automation.Language.NamedBlockAst]) {
                $list = @($parent.Statements)
                for ($k = 0; $k -lt $list.Count; $k++) { if ([object]::ReferenceEquals($list[$k], $statement)) { return [pscustomobject]@{ list = $list; index = $k } } }
                return $null
            }
            $statement = $parent
        }
        return $null
    }

    $callsOf = {
        param([string]$CommandName)
        return , @($selfAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq $CommandName }, $true))
    }

    $argOf = {
        # The text of the argument of -Parameter in a command, or $null.
        param($Call, [string]$Parameter)
        $elements = @($Call.CommandElements)
        for ($k = 0; $k -lt $elements.Count - 1; $k++) {
            if ($elements[$k] -is [System.Management.Automation.Language.CommandParameterAst] -and $elements[$k].ParameterName -ceq $Parameter) { return $elements[$k + 1].Extent.Text }
        }
        return $null
    }

    # Each step begins and ends in the places of the plan, and nowhere else.
    $addCalls = @($selfAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and @('Add-StepBegin', 'Complete-StepPart') -ccontains $n.GetCommandName() }, $true))
    $loops = @($selfAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.ForEachStatementAst] -and $n.Variable.VariablePath.UserPath -ceq 'target' }, $true))
    $pass1Ok = 0; $restoreOk = 0
    foreach ($loop in $loops) {
        $body = @($loop.Body.Statements)
        $place = & $placeOf $loop
        if ($place -ceq 'script' -and $loop.Condition.Extent.Text -ceq '$Targets') {
            if ($body.Count -ge 3 -and $body[0].Extent.Text -ceq 'Add-StepBegin -Id "s10-$target"' -and $body[$body.Count - 2].Extent.Text -ceq "Note ('  {0}: done' -f `$target)" -and $body[$body.Count - 1].Extent.Text -ceq 'Complete-StepPart -Id "s10-$target"') { $pass1Ok++ }
        }
        elseif ($place -ceq 'Invoke-RestoreRun' -and $loop.Condition.Extent.Text -ceq '$restoreTargets') {
            if ($body.Count -eq 3 -and $body[0].Extent.Text -ceq 'Add-StepBegin -Id "restore-$target"' -and $body[1].Extent.Text -ceq '$summary += Invoke-RestoreTarget -Target $target' -and $body[2].Extent.Text -ceq 'Complete-StepPart -Id "restore-$target"') { $restoreOk++ }
        }
    }
    $topBegin = "Add-StepBegin -Id 's10-shell-top'"
    $topEnd = "Complete-StepPart -Id 's10-shell-top'"
    $topOk = 0
    foreach ($ifAst in @($selfAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.IfStatementAst] -and $n.Clauses[0].Item1.Extent.Text -ceq '-not $SkipShellTopPass' }, $true))) {
        $body = @($ifAst.Clauses[0].Item2.Statements)
        if ($body.Count -ge 3 -and $body[0].Extent.Text -ceq $topBegin -and $body[$body.Count - 2].Extent.Text -ceq '$app = $null' -and $body[$body.Count - 1].Extent.Text -ceq $topEnd) { $topOk++ }
    }
    & $expect 'wiring: each step begins and ends' ('adds={0} pass1={1} shell-top={2} restore={3}' -f $addCalls.Count, $pass1Ok, $topOk, $restoreOk) 'adds=6 pass1=1 shell-top=1 restore=1'

    # The facts of each Write-HomeSteps: the three calls (Stop-CouldNotRun, the end of the S10 run and Invoke-RestoreRun) and the two calls of Stop-CouldNotRun.
    $factsStop = '@{ Restore = [bool]$Restore; Targets = @($injectPlan.Targets); AllTargets = ($Restore -and -not $script:TargetsBound); NeedsPerson = @($injectPlan.Skipped); SkipShellTop = [bool]$SkipShellTopPass; CouldNotRun = $true; Reason = $StepReason }'
    $factsRun = '@{ Targets = @($Targets); NeedsPerson = @($injectPlan.Skipped); SkipShellTop = [bool]$SkipShellTopPass; Problems = $problems.ToArray(); Begun = @($stepBegun); Ended = @($stepEnded) }'
    $factsRestore = '@{ Restore = $true; Targets = @($restoreTargets); Problems = $problems.ToArray(); Begun = @($stepBegun); Ended = @($stepEnded); NoHost = $noHostTargets; NoClient = $noClientTargets }'
    $homeParts = New-Object System.Collections.Generic.List[string]
    $homeCalls = & $callsOf 'Write-HomeSteps'
    foreach ($call in $homeCalls) {
        $place = & $placeOf $call
        # The cases `steps:` of this function call Write-HomeSteps on fake facts: they are not the calls of the run.
        if ($place -ceq 'Invoke-SelfTest') { continue }
        $facts = & $argOf $call 'Facts'
        $slot = & $slotOf $call
        $good = $false
        if ((& $argOf $call 'Ledger') -ceq '$stepLedger' -and $null -ne $slot) {
            $before = if ($slot.index -gt 0) { $slot.list[$slot.index - 1] } else { $null }
            $after = if ($slot.index + 1 -lt $slot.list.Count) { $slot.list[$slot.index + 1] } else { $null }
            if ($place -ceq 'Stop-CouldNotRun') { $good = ($slot.index -eq 0 -and $facts -ceq $factsStop) }
            elseif ($place -ceq 'Invoke-RestoreRun') { $good = ($facts -ceq $factsRestore -and $before -is [System.Management.Automation.Language.ForEachStatementAst] -and $before.Condition.Extent.Text -ceq '$summary' -and $after -is [System.Management.Automation.Language.IfStatementAst] -and $after.Clauses[0].Item1.Extent.Text -ceq '$problems.Count -gt 0') }
            elseif ($place -ceq 'script') { $good = ($facts -ceq $factsRun -and $before -is [System.Management.Automation.Language.TryStatementAst] -and $null -ne $after -and $after.Extent.Text -ceq "Note ''") }
        }
        $homeParts.Add(('{0}={1}' -f $place, $good))
    }
    $homeSorted = [string[]]$homeParts.ToArray(); [Array]::Sort($homeSorted, [System.StringComparer]::Ordinal)
    $stopParts = New-Object System.Collections.Generic.List[string]
    foreach ($call in (& $callsOf 'Stop-CouldNotRun')) {
        $reasonText = & $argOf $call 'StepReason'
        $up = $call.Parent
        while ($null -ne $up -and $up -isnot [System.Management.Automation.Language.IfStatementAst]) { $up = $up.Parent }
        $stopParts.Add(('{0}@{1}' -f $(if ($null -eq $reasonText) { 'none' } else { $reasonText }), $(if ($null -ne $up) { $up.Clauses[0].Item1.Extent.Text } else { '' })))
    }
    $stopSorted = [string[]]$stopParts.ToArray(); [Array]::Sort($stopSorted, [System.StringComparer]::Ordinal)
    & $expect 'wiring: the facts of each Write-HomeSteps' ('write={0} | stop={1}' -f ($homeSorted -join ','), ($stopSorted -join ';')) ("write=Invoke-RestoreRun=True,Stop-CouldNotRun=True,script=True | stop='lock'@`$lockReason;'needs-person'@`$null -ne `$injectPlan.Refusal;'no-build'@-not (Test-Path -LiteralPath `$MediaStation)")

    # The seam of the refusal (DW-444): its default, its place in Invoke-RestoreRun, no other use of it, the guard of a restore target (before it stops processes, writes
    # the test apps.json or starts the application) and the guard of the S10 pass.
    $seamDefault = @($selfAst.ParamBlock.Parameters | Where-Object { $_.Name.VariablePath.UserPath -ceq 'SeamProcessName' } | ForEach-Object { $_.DefaultValue.Extent.Text }) -join ','
    $functionOf = { param([string]$FunctionName) return @($selfAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ceq $FunctionName }, $true))[0] }
    $runTry = @((& $functionOf 'Invoke-RestoreRun').Body.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.TryStatementAst] })
    $first = if ($runTry.Count -eq 1) { $runTry[0].Body.Statements[0] } else { $null }
    $refusalOk = $first -is [System.Management.Automation.Language.IfStatementAst] -and
        $first.Clauses[0].Item1.Extent.Text -ceq '@(Get-Process -Name $SeamProcessName -ErrorAction SilentlyContinue).Count -gt 0' -and
        $first.Clauses[0].Item2.Statements.Count -eq 1 -and
        $first.Clauses[0].Item2.Statements[0].Extent.Text -ceq "throw 'A MediaStation instance is already running; close it and retry.'"
    $seamUses = [string[]]@($selfAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.VariableExpressionAst] -and $n.VariablePath.UserPath -match '(^|:)SeamProcessName$' }, $true) |
            ForEach-Object { '{0}:{1}' -f (& $placeOf $_), $_.Parent.GetType().Name } | Where-Object { -not $_.StartsWith('Invoke-SelfTest:') })
    [Array]::Sort($seamUses, [System.StringComparer]::Ordinal)
    $targetBody = @((& $functionOf 'Invoke-RestoreTarget').Body.EndBlock.Statements)
    $guardOk = $false
    for ($k = 0; $k -lt $targetBody.Count - 1; $k++) {
        if ($targetBody[$k + 1].Extent.Text -ceq '$appId = "restore-$Target"') {
            $guardOk = $targetBody[$k] -is [System.Management.Automation.Language.IfStatementAst] -and
                $targetBody[$k].Clauses[0].Item1.Extent.Text -ceq '$script:SeamBound' -and
                $targetBody[$k].Clauses[0].Item2.Statements[0].Extent.Text -ceq "throw 'the seam -SeamProcessName starts no application'"
        }
    }
    $boundOk = @($selfAst.EndBlock.Statements | Where-Object { $_.Extent.Text -ceq '$script:SeamBound = $PSBoundParameters.ContainsKey(''SeamProcessName'')' }).Count -eq 1
    $s10GuardOk = @($selfAst.EndBlock.Statements | Where-Object { $_.Extent.Text -ceq 'if ($script:SeamBound -and -not $Restore -and -not $SelfTest) { throw ''the seam -SeamProcessName starts no application'' }' }).Count -eq 1
    & $expect 'wiring: the seam of the running-application refusal' ('default={0} refusal={1} uses={2} guard={3} bound={4} s10={5}' -f $seamDefault, $refusalOk, ($seamUses -join ','), $guardOk, $boundOk, $s10GuardOk) "default='MediaStation' refusal=True uses=Invoke-RestoreRun:CommandAst,script:ParameterAst guard=True bound=True s10=True"

    # --- entry: a real run of this check, without MediaStation.exe or with stand-ins ---
    $readConfig = {
        # Each file of the config folder of a child, with its text; '' for no folder.
        param([string]$ConfigDir)
        return (@(Get-ChildItem -LiteralPath $ConfigDir -Recurse -File -ErrorAction SilentlyContinue | Sort-Object FullName | ForEach-Object { '{0}={1}' -f $_.FullName, [System.IO.File]::ReadAllText($_.FullName) }) -join '|')
    }

    $runEntry = {
        # A child of this edition with LOCALAPPDATA in a temporary folder, so nothing real is read or changed; the folder is deleted. The output does not go to the console.
        # Without -StandIns the child finds no MediaStation.exe. With -StandIns the folder holds a file for MediaStation.exe and one for the Moonlight client (neither is a
        # program), a settings.json that names that client and an apps.json with a control text. ConfigSame: the files of the config folder are the same after the child.
        param([string[]]$ChildArgs, [bool]$StandIns)
        $dir = Join-Path ([System.IO.Path]::GetTempPath()) ('check-home-s10-entry-' + [guid]::NewGuid().ToString('N'))
        [void](New-Item -ItemType Directory -Path $dir -Force)
        $configDir = Join-Path $dir 'MediaStation\config'
        $savedLocalAppData = $env:LOCALAPPDATA
        try {
            $exe = Join-Path $dir 'missing\MediaStation.exe'
            if ($StandIns) {
                $exe = Join-Path $dir 'MediaStation.exe'
                $client = Join-Path $dir 'Moonlight.exe'
                [void](New-Item -ItemType Directory -Path $configDir -Force)
                [System.IO.File]::WriteAllText($exe, 'stand-in')
                [System.IO.File]::WriteAllText($client, 'stand-in')
                [System.IO.File]::WriteAllText((Join-Path $configDir 'settings.json'), (@{ moonlightExe = $client } | ConvertTo-Json))
                [System.IO.File]::WriteAllText((Join-Path $configDir 'apps.json'), '{ "control": "check-home-s10" }')
            }
            $configBefore = & $readConfig $configDir
            $env:LOCALAPPDATA = $dir
            $out = @(& (Get-Process -Id $PID).Path -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'check-home-s10.ps1') -Manual @ChildArgs -LogsDir $dir -Out (Join-Path $dir 'run.log') -MediaStation $exe 2>&1 | ForEach-Object { [string]$_ })
            $code = $LASTEXITCODE
            $configSame = ($configBefore -ceq (& $readConfig $configDir))
        }
        finally {
            $env:LOCALAPPDATA = $savedLocalAppData
            Remove-Item -LiteralPath $dir -Recurse -Force -ErrorAction SilentlyContinue
        }
        return [pscustomobject]@{ Code = $code; Lines = $out; ConfigSame = $configSame }
    }

    $stepString = {
        # `<id>:<result>[:<reason>]` of each step in the order of the two lists; a step that the map does not name is NOT-APPLICABLE not-selected.
        param([hashtable]$Map)
        return (@(foreach ($one in ($s10Steps + $restoreSteps)) { if ($Map.ContainsKey($one)) { $one + ':' + $Map[$one] } else { $one + ':NOT-APPLICABLE:not-selected' } }) -join ' ')
    }

    $entryCase = {
        # The exit code, the STEP lines (`steps=`), the first line `FAIL: ` or `VERDICT could not run: ` (`tail=`, cut after -Tail), whether every STEP line is before it
        # (`order=`; with an empty -Tail: whether there is no such line) and whether the config folder stayed the same (`config=`).
        param([string]$Name, [string[]]$ChildArgs, [int]$Code, [hashtable]$Map, [string]$Tail, [bool]$StandIns = $false)
        $child = & $runEntry $ChildArgs $StandIns
        $lines = @($child.Lines)
        $stepParts = New-Object System.Collections.Generic.List[string]
        $lastStep = -1; $firstTail = -1
        for ($k = 0; $k -lt $lines.Count; $k++) {
            if ($lines[$k].StartsWith('STEP ', [System.StringComparison]::Ordinal)) { $stepParts.Add((($lines[$k].Substring(5) -split ' ') -join ':')); $lastStep = $k }
            elseif ($firstTail -lt 0 -and ($lines[$k].StartsWith('FAIL: ', [System.StringComparison]::Ordinal) -or $lines[$k].StartsWith('VERDICT could not run: ', [System.StringComparison]::Ordinal))) { $firstTail = $k }
        }
        $tailText = ''
        if ($firstTail -ge 0) { $tailText = $lines[$firstTail]; if ($Tail.Length -gt 0 -and $tailText.StartsWith($Tail, [System.StringComparison]::Ordinal)) { $tailText = $Tail } }
        $lineProblems = @(Get-StepLineProblems -Lines $lines -Steps $Steps)
        $order = if ($Tail.Length -gt 0) { $firstTail -ge 0 -and $lastStep -lt $firstTail } else { $firstTail -lt 0 }
        $config = if ($child.ConfigSame) { 'same' } else { 'changed' }
        $got = 'exit={0} steps=[{1}] tail=[{2}] order={3} line problems={4} config={5}' -f $child.Code, ($stepParts -join ' '), $tailText, $order, $lineProblems.Count, $config
        $want = 'exit={0} steps=[{1}] tail=[{2}] order=True line problems=0 config=same' -f $Code, (& $stepString $Map), $Tail
        & $report $Name ($got -ceq $want) ("got: {0}`nexpected: {1}`noutput of the child:`n{2}" -f $got, $want, ($lines -join "`n"))
    }

    $exeTail = 'VERDICT could not run: MediaStation.exe not found: '
    $s10Fail = @{}; foreach ($one in $s10Steps) { $s10Fail[$one] = 'COULD-NOT-RUN:no-build' }
    $restoreFailMap = @{}; foreach ($one in $restoreSteps) { $restoreFailMap[$one] = 'COULD-NOT-RUN:no-build' }
    & $entryCase 'entry: S10 without MediaStation.exe' @() 2 $s10Fail $exeTail
    & $entryCase 'entry: S10 injected over the default targets without MediaStation.exe' @('-InjectHome') 2 @{ 's10-shell-hung' = 'COULD-NOT-RUN:no-build'; 's10-shell-top' = 'COULD-NOT-RUN:no-build'; 's10-edge' = 'NOT-APPLICABLE:needs-person'; 's10-moonlight' = 'NOT-APPLICABLE:needs-person'; 's10-desktop' = 'NOT-APPLICABLE:needs-person' } $exeTail
    & $entryCase 'entry: restore without MediaStation.exe' @('-Restore') 2 $restoreFailMap $exeTail
    & $entryCase 'entry: injection over edge is refused' @('-InjectHome', '-Targets', 'edge') 2 @{ 's10-edge' = 'NOT-APPLICABLE:needs-person'; 's10-shell-top' = 'NOT-APPLICABLE:needs-person' } 'VERDICT could not run: -InjectHome over edge:'

    # The real -Restore to its end (DW-444). The child asks for the process name of -SeamProcessName, so a running MediaStation does not change the result, and no
    # process with that name is started. The port of Sunshine is a socket that is bound and does not listen: the connection is refused and no one else can take the port.
    $deafSocket = New-Object System.Net.Sockets.Socket -ArgumentList ([System.Net.Sockets.AddressFamily]::InterNetwork), ([System.Net.Sockets.SocketType]::Stream), ([System.Net.Sockets.ProtocolType]::Tcp)
    try {
        $deafSocket.Bind((New-Object System.Net.IPEndPoint -ArgumentList ([System.Net.IPAddress]::Loopback), 0))
        $restoreArgs = @('-Restore', '-MoonlightHost', '127.0.0.1', '-SunshinePort', [string]$deafSocket.LocalEndPoint.Port)
        $noProcess = 'check-home-s10-no-process-' + [guid]::NewGuid().ToString('N')
        $ownProcess = (Get-Process -Id $PID).ProcessName
        & $entryCase 'entry: restore to its end without a Moonlight host' ($restoreArgs + @('-Targets', 'moonlight', '-SeamProcessName', $noProcess)) 0 @{ 'restore-moonlight' = 'NOT-APPLICABLE:no-hardware:moonlight-host' } '' $true
        & $entryCase 'entry: restore refused while the application runs' ($restoreArgs + @('-Targets', 'moonlight', '-SeamProcessName', $ownProcess)) 1 @{ 'restore-moonlight' = 'FAIL' } 'FAIL: run aborted: A MediaStation instance is already running; close it and retry.' $true
        & $entryCase 'entry: the seam starts no application' ($restoreArgs + @('-Targets', 'edge', '-SeamProcessName', $noProcess)) 1 @{ 'restore-edge' = 'FAIL' } 'FAIL: run aborted: the seam -SeamProcessName starts no application' $true
    }
    finally { $deafSocket.Dispose() }

    if ($failed.Count -gt 0) {
        Write-Host 'Self-test FAILED.'
        return 1
    }

    Write-Host 'Self-test passed.'
    return 0
}

# ---------------------------------------------------------------------------
# Live run helpers
# ---------------------------------------------------------------------------

function Set-FrontWindow {
    param([IntPtr]$Handle)

    if ($Handle -eq [IntPtr]::Zero) {
        return $false
    }

    if ([MediaStationHomeS10.Native]::IsIconic($Handle)) {
        [void][MediaStationHomeS10.Native]::ShowWindow($Handle, 9)
    }

    # Alt unlock: Windows lets a process take focus right after it received an Alt press.
    [MediaStationHomeS10.Native]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero)
    [MediaStationHomeS10.Native]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
    return [MediaStationHomeS10.Native]::SetForegroundWindow($Handle)
}

function Get-WindowTitle {
    param([IntPtr]$Handle)

    if ($Handle -eq [IntPtr]::Zero) {
        return ''
    }

    $buffer = New-Object System.Text.StringBuilder 512
    [void][MediaStationHomeS10.Native]::GetWindowTextW($Handle, $buffer, $buffer.Capacity)
    return $buffer.ToString()
}

function Get-ProcessName {
    param([int]$ProcessId)

    if ($ProcessId -eq 0) {
        return ''
    }

    $process = Get-Process -Id $ProcessId -ErrorAction SilentlyContinue
    if ($null -ne $process) {
        return $process.ProcessName
    }

    return ''
}

function Get-TopLevelWindows {
    # EnumWindows gives every visible top-level window (including tooltips and popups), not one per process, so a
    # second browser window in an existing process is visible (DW-13). Process names are cached per PID.
    $handles = New-Object 'System.Collections.Generic.List[IntPtr]'
    [void][MediaStationHomeS10.Native]::EnumWindows({
            param([IntPtr]$handle, [IntPtr]$state)

            if ([MediaStationHomeS10.Native]::IsWindowVisible($handle)) {
                $handles.Add($handle)
            }

            return $true
        }, [IntPtr]::Zero)

    $names = @{}
    $windows = @()
    foreach ($handle in $handles) {
        $processId = Get-WindowProcessId -Handle $handle
        if ($processId -eq 0) {
            continue
        }

        if (-not $names.ContainsKey($processId)) {
            $names[$processId] = Get-ProcessName -ProcessId $processId
        }

        $windows += [pscustomobject]@{
            Handle      = $handle
            ProcessId   = $processId
            ProcessName = $names[$processId]
            Owner       = [MediaStationHomeS10.Native]::GetWindow($handle, 4).ToInt64()
            Class       = Get-WindowClass -Handle $handle
            Title       = Get-WindowTitle -Handle $handle
        }
    }

    return $windows
}

function Send-KeyPress {
    param(
        [int]$VirtualKey,
        [bool]$Extended = $false
    )

    # SendInput without a marker: down, short hold, up. Home is an extended key (VK_HOME 0x24).
    [void][MediaStationHomeS10.Native]::SendKey([uint16]$VirtualKey, $Extended, $false)
    Start-Sleep -Milliseconds 60
    [void][MediaStationHomeS10.Native]::SendKey([uint16]$VirtualKey, $Extended, $true)
}

function Get-BrowserWindows {
    # The live wrapper over the clean decision: one `pid:handle` per real browser window.
    return @(Get-BrowserWindowIds -Windows @(Get-TopLevelWindows))
}

function Get-WindowProcessId {
    param([IntPtr]$Handle)

    if ($Handle -eq [IntPtr]::Zero) {
        return 0
    }

    [uint32]$windowProcessId = 0
    [void][MediaStationHomeS10.Native]::GetWindowThreadProcessId($Handle, [ref]$windowProcessId)
    return [int]$windowProcessId
}

function Find-WindowProcess {
    param(
        [string]$Name = '',
        [int]$ProcessId = 0,
        [string]$TitlePattern = ''
    )

    # The same top-level enumeration as the browser-window set: the result is a real top-level handle, so the
    # foreground check can compare handles instead of processes (DW-14).
    foreach ($window in @(Get-TopLevelWindows)) {
        if ($ProcessId -ne 0) {
            if ($window.ProcessId -ne $ProcessId) {
                continue
            }
        }
        elseif ($Name.Length -gt 0) {
            if ($window.ProcessName -ne $Name) {
                continue
            }
        }
        else {
            continue
        }

        if ($TitlePattern.Length -gt 0 -and $window.Title -notmatch $TitlePattern) {
            continue
        }

        return [IntPtr]$window.Handle
    }

    return [IntPtr]::Zero
}

function TargetWindow {
    param(
        [string]$Target,
        [int]$ProcessId = 0
    )

    switch ($Target) {
        'desktop' {
            # Desktop: minimise every window; Progman is then the target window.
            $shell = New-Object -ComObject Shell.Application
            try {
                $shell.MinimizeAll()
            }
            finally {
                [void][System.Runtime.InteropServices.Marshal]::ReleaseComObject($shell)
            }

            Start-Sleep -Milliseconds 800
            return [MediaStationHomeS10.Native]::FindWindow('Progman', [NullString]::Value)
        }
        'edge' {
            return Select-EdgeWindow -Windows @(Get-TopLevelWindows) -TitlePattern $EdgeTitle
        }
        'moonlight' {
            return Find-WindowProcess -Name 'Moonlight'
        }
        'shell-hung' {
            if ($ProcessId -eq 0) {
                return [IntPtr]::Zero
            }

            return Find-WindowProcess -ProcessId $ProcessId
        }
        default {
            return [IntPtr]::Zero
        }
    }
}

function Initialize-Targets {
    # Edge is prepared here (a new `about:blank` window when none is open); Moonlight cannot be started
    # reliably, so the person opens it borderless before the run (3.13). Both happen before the first press, so
    # the window the script opens is part of the baseline and never counts as a "new browser window".
    $desktopAt = [array]::IndexOf($Targets, 'desktop')
    $shellAt = [array]::IndexOf($Targets, 'shell-hung')
    if ($desktopAt -ge 0 -and $shellAt -ge 0 -and $desktopAt -lt $shellAt) {
        Note 'WARN: desktop runs before shell-hung; MinimizeAll leaves the hung shell behind a DWM ghost and its presses fail'
    }

    if ($Targets -contains 'edge' -and (Select-EdgeWindow -Windows @(Get-TopLevelWindows) -TitlePattern $EdgeTitle) -eq [IntPtr]::Zero) {
        Note 'edge: no Edge window; opening about:blank'
        try {
            Start-Process -FilePath 'msedge' -ArgumentList '--new-window', 'about:blank' | Out-Null
        }
        catch {
            Note ('WARN: cannot start Edge: {0}' -f $_.Exception.Message)
        }

        if (Wait-For -What 'Edge window' -Seconds 20 -Condition {
                (Select-EdgeWindow -Windows @(Get-TopLevelWindows) -TitlePattern $EdgeTitle) -ne [IntPtr]::Zero
            }) {
            # Session restore may add windows right after the first one; they belong to the baseline, not to a press.
            Start-Sleep -Seconds 2
        }
        else {
            Note 'WARN: no Edge window appeared; the edge presses will fail (open Edge by hand or use -EdgeTitle)'
        }
    }

    if ($Targets -contains 'moonlight' -and (Find-WindowProcess -Name 'Moonlight') -eq [IntPtr]::Zero) {
        Note 'WARN: no Moonlight window; open Moonlight (borderless) before the run, otherwise the moonlight presses fail'
    }
}

function Measure-Press {
    param(
        [string]$Target,
        [int]$Index,
        [IntPtr]$Handle,
        [DateTimeOffset]$HangExpires,
        [bool]$RequiresHung
    )

    if ($Handle -eq [IntPtr]::Zero) {
        Note ('  {0} #{1}: FAIL (no target window)' -f $Target, $Index)
        return [pscustomobject]@{ Ok = $false; Count = 0; Reason = 'no target window' }
    }

    if ($RequiresHung -and [DateTimeOffset]::UtcNow -ge $HangExpires) {
        Note ('  {0} #{1}: FAIL (hang expired; increase -HangSeconds)' -f $Target, $Index)
        return [pscustomobject]@{ Ok = $false; Count = 0; Reason = 'hang expired (increase -HangSeconds)' }
    }

    $front = Set-FrontWindow -Handle $Handle
    Start-Sleep -Milliseconds 700
    $foreground = [MediaStationHomeS10.Native]::GetForegroundWindow()
    $targetProcessId = Get-WindowProcessId -Handle $Handle
    $foregroundProcessId = Get-WindowProcessId -Handle $foreground
    $foregroundProcess = if ($foregroundProcessId -ne 0) { Get-Process -Id $foregroundProcessId -ErrorAction SilentlyContinue } else { $null }
    $foregroundProcessName = if ($null -ne $foregroundProcess) { $foregroundProcess.ProcessName } else { '' }
    $foregroundClass = Get-WindowClass -Handle $foreground

    # Exact handle, not the process: another window of the same process must not pass (DW-14). The shell exceptions
    # (DWM ghost of a hung shell, explorer's desktop window) live in Test-TargetForeground.
    $targetIsForeground = Test-TargetForeground -Target $Target -ForegroundHandle $foreground -TargetHandle $Handle `
        -ForegroundProcessName $foregroundProcessName -ForegroundClass $foregroundClass

    Note ('  {0} #{1}: foreground 0x{2:X} pid={3} class={4} (target 0x{5:X} pid={6}, SetForegroundWindow={7})' -f
        $Target, $Index, $foreground.ToInt64(), $foregroundProcessId, $foregroundClass, $Handle.ToInt64(), $targetProcessId, $front)

    # Focus is advisory: a press delivered to another window must not count as a pass for the target.
    if (-not $targetIsForeground) {
        $reason = Get-NotForegroundReason -Target $Target -ForegroundProcessName $foregroundProcessName
        Note ('  {0} #{1}: FAIL ({2})' -f $Target, $Index, $reason)
        return [pscustomobject]@{ Ok = $false; Count = 0; Reason = $reason }
    }

    $before = @(Get-BrowserWindows)
    $from = [DateTimeOffset]::UtcNow

    if ($InjectHome) {
        Note ('  {0} #{1}: injected Home' -f $Target, $Index)
        Send-KeyPress -VirtualKey 0x24 -Extended $true
    }
    else {
        Note ('  {0} #{1}: beep' -f $Target, $Index)
        [Console]::Beep(880, 250)
    }

    # Wait for the first `action home` inside the window; no action in -PressTimeoutSeconds is a failure.
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($PressTimeoutSeconds)
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        $homes = @(Get-HomeActions -Entries @(Get-RunEntries -ProcessId $script:AppProcessId))
        if ((Get-PressCount -Homes $homes -From $from -To ([DateTimeOffset]::MaxValue)) -ge 1) {
            break
        }

        Start-Sleep -Milliseconds 200
    }

    # Settle: a double `action home` must have a chance to land inside the measurement window.
    Start-Sleep -Seconds $SettleSeconds
    $to = [DateTimeOffset]::UtcNow

    $after = @(Get-BrowserWindows)
    $newBrowserWindows = @(Get-NewWindowIds -Before $before -After $after)
    $homes = @(Get-HomeActions -Entries @(Get-RunEntries -ProcessId $script:AppProcessId))
    $result = Test-Press -Homes $homes -From $from -To $to -NewBrowserWindow $newBrowserWindows

    $detail = $result.Reason
    if ($newBrowserWindows.Count -gt 0 -and $result.Reason -eq 'browser window') {
        $detail = 'browser window {0}' -f ($newBrowserWindows -join ',')
    }

    if ($RequiresHung -and $to -ge $HangExpires) {
        $result = [pscustomobject]@{ Ok = $false; Count = $result.Count; Reason = 'hang expired (increase -HangSeconds)' }
        $detail = $result.Reason
    }

    $verdict = 'PASS'
    if (-not $result.Ok) {
        $verdict = 'FAIL'
    }

    Note ('  {0} #{1}: {2} count={3} ({4})' -f $Target, $Index, $verdict, $result.Count, $detail)
    return $result
}

# ---------------------------------------------------------------------------
# Shell-restore pass (-Restore)
# ---------------------------------------------------------------------------

function Get-ConfigDirectory {
    return (Join-Path $env:LOCALAPPDATA 'MediaStation\config')
}

function Get-ParentMap {
    $map = @{}
    foreach ($process in @(Get-CimInstance -ClassName Win32_Process -ErrorAction SilentlyContinue)) {
        $map[[int]$process.ProcessId] = [int]$process.ParentProcessId
    }

    return $map
}

function Restore-AppsJson {
    # Puts the real apps.json back from the copy of this (or an interrupted earlier) run.
    $appsPath = Join-Path (Get-ConfigDirectory) 'apps.json'
    $backupPath = $appsPath + '.restore-bak'
    if (Test-Path -LiteralPath $backupPath) {
        Move-Item -LiteralPath $backupPath -Destination $appsPath -Force
        return $true
    }

    return $false
}

function Stop-RestoreProcesses {
    param([int[]]$RootPids = @())

    # Only what the run started: process trees of the logged roots and browsers with a `profiles\restore-*` profile.
    # taskkill reports an already gone child on stderr; with $ErrorActionPreference Stop that would abort the run.
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        foreach ($rootPid in $RootPids) {
            if ($rootPid -gt 0) {
                & taskkill.exe /PID $rootPid /T /F 2>&1 | Out-Null
            }
        }

        foreach ($process in @(Get-CimInstance -ClassName Win32_Process -ErrorAction SilentlyContinue |
                Where-Object { $_.CommandLine -like '*\profiles\restore-*' })) {
            & taskkill.exe /PID ([int]$process.ProcessId) /T /F 2>&1 | Out-Null
        }
    }
    finally {
        $ErrorActionPreference = $previous
    }
}

function Get-RestoreEvidence {
    param(
        [object[]]$Entries,
        [DateTimeOffset]$From
    )

    # `windowCommand` entries since `From` (extra evidence only; the verdict is the OS window state).
    $lines = @()
    foreach ($entry in $Entries) {
        if ($entry.msg -ne 'windowCommand') {
            continue
        }

        $ts = ConvertTo-Utc ([string]$entry.ts)
        if ($null -ne $ts -and $ts -ge $From) {
            $lines += ('{0}:{1}' -f $entry.data.type, $entry.data.result)
        }
    }

    return $lines
}

function Get-RestoreSkipTargets {
    # Pure (ticket 6.23): the targets that -Restore skipped, split by the reason of the skip (Get-RestoreSkipReason). A skip for a Sunshine port that does not answer is
    # no-hardware:moonlight-host (NoHost); a skip for no Moonlight.exe or no -MoonlightHost is no-hardware:moonlight-client (NoClient). A target that was not skipped, and a skip
    # with any other text, is in neither list, so its step is FAIL (review of 6.23: an unknown skip is not hidden as a missing client).
    param([object[]]$Summary = @())
    $skipped = @($Summary | Where-Object { $_.Skipped })
    $noHost = @($skipped | Where-Object { ([string]$_.Reason).StartsWith('Sunshine port', [StringComparison]::Ordinal) } | ForEach-Object { [string]$_.Target })
    $noClient = @($skipped | Where-Object { (Get-StopReason -Text ([string]$_.Reason)).Reason -ceq 'no-hardware:moonlight-client' -or ([string]$_.Reason) -ceq 'no -MoonlightHost' } | ForEach-Object { [string]$_.Target })
    return [pscustomobject]@{ NoHost = $noHost; NoClient = $noClient }
}

function Invoke-RestoreTarget {
    param([string]$Target)

    $result = [pscustomobject]@{ Target = $Target; Skipped = $false; Reason = ''; Passed = 0; Total = 0; Problems = @() }
    $moonlightExe = Get-MoonlightClientPath -ConfigDir (Get-ConfigDirectory)
    if ($Target -eq 'moonlight') {
        $reachable = $false
        if (-not [string]::IsNullOrWhiteSpace($MoonlightHost)) {
            $reachable = Test-TcpPort -HostName $MoonlightHost -Port $SunshinePort
        }

        $skip = Get-RestoreSkipReason -Target $Target -MoonlightExe $moonlightExe -MoonlightHostName $MoonlightHost -SunshineReachable $reachable
        if ($skip.Length -gt 0) {
            $result.Skipped = $true
            $result.Reason = $skip
            Note ('== {0}: n/a ({1})' -f $Target, $skip)
            return $result
        }
    }

    # A self-test child with the seam never reaches the stop of the processes, the start of the application or a key press.
    if ($script:SeamBound) { throw 'the seam -SeamProcessName starts no application' }

    $appId = "restore-$Target"
    $configDir = Get-ConfigDirectory
    $appsPath = Join-Path $configDir 'apps.json'
    $backupPath = $appsPath + '.restore-bak'
    $app = $null
    $rootPid = 0
    try {
        Stop-RestoreProcesses
        Copy-Item -LiteralPath $appsPath -Destination $backupPath -Force
        Set-Content -LiteralPath $appsPath -Value (New-RestoreAppsJson -Target $Target -MoonlightHostName $MoonlightHost -MoonlightAppName $MoonlightApp) -Encoding UTF8

        $env:MEDIASTATION_DEV_HARNESS = '1'
        $app = Start-Process -FilePath $MediaStation -PassThru
        $script:AppProcessId = $app.Id
        Note ('== {0}: pid {1}, MEDIASTATION_DEV_HARNESS=1, tile {2}' -f $Target, $app.Id, $appId)

        if (-not (Wait-For -What 'MediaStation window' -Seconds 30 -Condition { $app.Refresh(); $app.MainWindowHandle -ne 0 })) {
            throw 'MediaStation window did not appear within 30s.'
        }

        if (-not (Wait-For -What 'snapshotPublished' -Seconds 30 -Condition {
                    @(Get-RunEntries -ProcessId $app.Id | Where-Object { $_.msg -eq 'snapshotPublished' }).Count -ge 1
                })) {
            throw 'No snapshotPublished within 30s.'
        }

        $shell = [IntPtr]$app.MainWindowHandle
        $managed = @(Get-RunEntries -ProcessId $app.Id | Where-Object { $_.msg -eq 'managedShell' }) | Select-Object -Last 1
        if ($null -ne $managed) {
            $shell = [IntPtr]([int64]$managed.data.hwnd)
        }

        # OK on the only tile (the focus starts on the first tile).
        Start-Sleep -Seconds 2
        [void](Set-FrontWindow -Handle $shell)
        Start-Sleep -Milliseconds 800
        Note ('  {0}: injected OK' -f $Target)
        Send-KeyPress -VirtualKey 0x0D

        if (-not (Wait-For -What 'appWindowAttached' -Seconds 40 -Condition {
                    $null -ne (Get-AttachedTarget -Entries @(Get-RunEntries -ProcessId $app.Id) -AppId $appId)
                })) {
            throw "No appWindowAttached for $appId within 40s (OK did not start the tile)."
        }

        $attached = Get-AttachedTarget -Entries @(Get-RunEntries -ProcessId $app.Id) -AppId $appId
        $rootPid = $attached.RootPid
        Note ('  {0}: appWindowAttached hwnd=0x{1:X} rootPid={2}' -f $Target, $attached.Hwnd, $attached.RootPid)
        Start-Sleep -Seconds 2

        for ($index = 1; $index -le $Presses; $index++) {
            $result.Total++
            $label = '  {0} #{1}' -f $Target, $index

            if ($index -gt 1) {
                # Back into the app through the product: after Home the Orchestrator is in shell mode, so only OK on
                # the tile resumes the app (an external SetForegroundWindow would leave Home unhandled).
                [void](Set-FrontWindow -Handle $shell)
                Start-Sleep -Milliseconds 800
                Send-KeyPress -VirtualKey 0x0D
                Start-Sleep -Seconds 2
            }

            $handle = [IntPtr]::Zero
            if ($Target -eq 'desktop') {
                $handle = TargetWindow -Target 'desktop'
                # MinimizeAll skips borderless/kiosk windows (no minimize box): minimise the app window itself too.
                $appTree = Get-ProcessTree -RootPid $attached.RootPid -ParentOf (Get-ParentMap)
                $appWindow = Select-RestoreTargetWindow -Windows @(Get-TopLevelWindows) -Attached $attached -TreePids $appTree
                if ($appWindow -ne [IntPtr]::Zero -and -not [MediaStationHomeS10.Native]::IsIconic($appWindow)) {
                    [void][MediaStationHomeS10.Native]::ShowWindow($appWindow, 6)
                    Start-Sleep -Milliseconds 800
                }
            }
            else {
                $tree = Get-ProcessTree -RootPid $attached.RootPid -ParentOf (Get-ParentMap)
                $handle = Select-RestoreTargetWindow -Windows @(Get-TopLevelWindows) -Attached $attached -TreePids $tree -AnyClass:($Target -eq 'moonlight')
                if ($handle -ne [IntPtr]::Zero) {
                    [void](Set-FrontWindow -Handle $handle)
                }
            }

            if ($handle -eq [IntPtr]::Zero) {
                Note ('{0}: FAIL (no target window)' -f $label)
                $result.Problems += ('{0} press {1}: no target window' -f $Target, $index)
                continue
            }

            Start-Sleep -Milliseconds 1200
            $foreground = [MediaStationHomeS10.Native]::GetForegroundWindow()
            $foregroundProcessId = Get-WindowProcessId -Handle $foreground
            $foregroundClass = Get-WindowClass -Handle $foreground
            $targetOnTop = Test-TargetForeground -Target $Target -ForegroundHandle $foreground -TargetHandle $handle `
                -ForegroundProcessName (Get-ProcessName -ProcessId $foregroundProcessId) -ForegroundClass $foregroundClass
            # Desktop: no target-window condition (the minimised app window may keep the foreground handle, which is
            # exactly what the product sees); the verdict below is the shell on top and no new browser window.
            if (-not $targetOnTop -and $Target -ne 'desktop') {
                Note ('{0}: FAIL (target not foreground: 0x{1:X} class={2})' -f $label, $foreground.ToInt64(), $foregroundClass)
                $result.Problems += ('{0} press {1}: target not foreground' -f $Target, $index)
                continue
            }

            $before = @(Get-BrowserWindows)
            $from = [DateTimeOffset]::UtcNow
            Note ('{0}: injected Home (target 0x{1:X})' -f $label, $handle.ToInt64())
            Send-KeyPress -VirtualKey 0x24 -Extended $true

            # Poll the OS state until it is a pass (then settle and re-check for late windows) or the time is up.
            $verdict = $null
            $deadline = [DateTimeOffset]::UtcNow.AddSeconds(10)
            do {
                Start-Sleep -Milliseconds 250
                $verdict = Test-RestoreVerdict -Target $Target `
                    -ShellForeground ([MediaStationHomeS10.Native]::GetForegroundWindow() -eq $shell) `
                    -TargetIconic ([MediaStationHomeS10.Native]::IsIconic($handle)) `
                    -TargetVisible ([MediaStationHomeS10.Native]::IsWindowVisible($handle)) `
                    -NewBrowserWindow @(Get-NewWindowIds -Before $before -After @(Get-BrowserWindows))
            } while (-not $verdict.Ok -and [DateTimeOffset]::UtcNow -lt $deadline)

            if ($verdict.Ok) {
                Start-Sleep -Seconds $SettleSeconds
                $verdict = Test-RestoreVerdict -Target $Target `
                    -ShellForeground ([MediaStationHomeS10.Native]::GetForegroundWindow() -eq $shell) `
                    -TargetIconic ([MediaStationHomeS10.Native]::IsIconic($handle)) `
                    -TargetVisible ([MediaStationHomeS10.Native]::IsWindowVisible($handle)) `
                    -NewBrowserWindow @(Get-NewWindowIds -Before $before -After @(Get-BrowserWindows))
            }

            $evidence = @(Get-RestoreEvidence -Entries @(Get-RunEntries -ProcessId $app.Id) -From $from)
            if ($verdict.Ok) {
                $result.Passed++
                Note ('{0}: PASS (windowCommand: {1})' -f $label, ($evidence -join ', '))
            }
            else {
                $result.Problems += ('{0} press {1}: {2}' -f $Target, $index, $verdict.Reason)
                Note ('{0}: FAIL ({1}; windowCommand: {2})' -f $label, $verdict.Reason, ($evidence -join ', '))
            }
        }

        foreach ($problem in @(Get-RestoreHostProblems -Target $Target -AppId $appId -Entries @(Get-RunEntries -ProcessId $app.Id))) {
            $result.Problems += ('{0} host: {1}' -f $Target, $problem)
            Note ('  {0}: FAIL host ({1})' -f $Target, $problem)
        }
    }
    catch {
        $result.Problems += ('{0}: run aborted: {1}' -f $Target, $_.Exception.Message)
        Note ('  {0}: ABORTED {1}' -f $Target, $_.Exception.Message)
    }
    finally {
        Invoke-RunCleanup -Actions @(
            {
                Remove-Item Env:\MEDIASTATION_DEV_HARNESS -ErrorAction SilentlyContinue
            },
            {
                if ($null -ne $app) {
                    try {
                        [void]$app.CloseMainWindow()
                        if (-not $app.WaitForExit(8000)) {
                            Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
                            [void]$app.WaitForExit(5000)
                        }
                    }
                    catch {
                        Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
                    }
                }
            },
            {
                Stop-RestoreProcesses -RootPids @($rootPid)
            },
            {
                [void](Restore-AppsJson)
            }
        ) -OnProblem { param($Message) $result.Problems += $Message }
    }

    return $result
}

function Invoke-RestoreRun {
    $restoreTargets = $Targets
    if (-not $script:TargetsBound) {
        $restoreTargets = @('edge', 'chrome', 'moonlight', 'desktop')
    }

    New-Item -ItemType Directory -Force -Path $LogsDir | Out-Null
    Note ('S10 restore: targets={0}; presses={1}; injectHome={2}; exe={3}' -f ($restoreTargets -join ','), $Presses, $InjectHome.IsPresent, $MediaStation)

    $problems = New-Object System.Collections.Generic.List[string]
    $summary = @()
    try {
        if (@(Get-Process -Name $SeamProcessName -ErrorAction SilentlyContinue).Count -gt 0) {
            throw 'A MediaStation instance is already running; close it and retry.'
        }

        if (Restore-AppsJson) {
            Note 'WARN: put back apps.json from an interrupted earlier run'
        }

        foreach ($target in $restoreTargets) {
            Add-StepBegin -Id "restore-$target"
            $summary += Invoke-RestoreTarget -Target $target
            Complete-StepPart -Id "restore-$target"
        }
    }
    catch {
        $problems.Add(('run aborted: {0}' -f $_.Exception.Message))
    }
    finally {
        Invoke-RunCleanup -Actions @({ [void](Restore-AppsJson) }) -OnProblem { param($Message) $problems.Add($Message) }
    }

    # A target that -Restore skipped: no Moonlight client or no -MoonlightHost is no-hardware:moonlight-client, an unreachable Sunshine port no-hardware:moonlight-host (ticket 6.23).
    $skipSplit = Get-RestoreSkipTargets -Summary @($summary)
    $noHostTargets = @($skipSplit.NoHost)
    $noClientTargets = @($skipSplit.NoClient)

    Note ''
    foreach ($item in $summary) {
        if ($item.Skipped) {
            Note ('{0}: n/a ({1})' -f $item.Target, $item.Reason)
            continue
        }

        Note ('{0}: {1}/{2}' -f $item.Target, $item.Passed, $Presses)
        foreach ($problem in $item.Problems) {
            $problems.Add($problem)
        }

        if ($item.Passed -ne $Presses -and $item.Problems.Count -eq 0) {
            $problems.Add(('{0}: {1}/{2}' -f $item.Target, $item.Passed, $Presses))
        }
    }

    Write-HomeSteps -Facts @{ Restore = $true; Targets = @($restoreTargets); Problems = $problems.ToArray(); Begun = @($stepBegun); Ended = @($stepEnded); NoHost = $noHostTargets; NoClient = $noClientTargets } -Ledger $stepLedger

    if ($problems.Count -gt 0) {
        $problems | ForEach-Object { Write-Host "FAIL: $_" }
        Note ('FAILED: {0} problem(s)' -f $problems.Count)
        return 1
    }

    Note 'OK'
    return 0
}

# ---------------------------------------------------------------------------
# Entry point
# ---------------------------------------------------------------------------

if ($SelfTest) {
    exit (Invoke-SelfTest -FixturePath $Fixture)
}

# The run log starts empty here, once, so the notes of the refusal and of the lock wait stay in it; an empty file without BOM in
# both editions, like Note's lines (DW-141).
New-Item -ItemType Directory -Force -Path $LogsDir | Out-Null
[System.IO.File]::WriteAllText($Out, '')

# Before the lock wait and the foreground: a run that cannot pass is refused at once (DW-75).
$injectPlan = Resolve-InjectHomeTargets -Targets $Targets -InjectHome:$InjectHome -Restore:$Restore -TargetsBound:$script:TargetsBound
if ($null -ne $injectPlan.Refusal) { Stop-CouldNotRun $injectPlan.Refusal -StepReason 'needs-person' }
$Targets = @($injectPlan.Targets)

# No build is "could not run" (exit 2), like in the other checks (ticket 6.23): the steps are COULD-NOT-RUN no-build. It comes before the lock wait, which can last hours.
if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun "MediaStation.exe not found: $MediaStation - build/publish Release first." -StepReason 'no-build' }

# The pause measurement holds the foreground while foreground.lock is held (AGENTS.md, DW-143).
$lockReason = Wait-ForegroundLock
if ($lockReason) { Stop-CouldNotRun $lockReason -StepReason 'lock' }

if (-not ('MediaStationHomeS10.Native' -as [type])) {
    Add-Type -Namespace MediaStationHomeS10 -Name Native -MemberDefinition @'
public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
[DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
[DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowTextW(IntPtr hWnd, System.Text.StringBuilder text, int maxCount);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassNameW(IntPtr hWnd, System.Text.StringBuilder text, int maxCount);
[DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);
[StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort wVk; public ushort wScan; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }
[StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT { public int dx; public int dy; public uint mouseData; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }
[StructLayout(LayoutKind.Explicit)] public struct INPUT { [FieldOffset(0)] public uint type; [FieldOffset(8)] public KEYBDINPUT ki; [FieldOffset(8)] public MOUSEINPUT mi; }
[DllImport("user32.dll", SetLastError = true)] public static extern uint SendInput(uint count, INPUT[] inputs, int size);
// One key transition through SendInput, no dwExtraInfo marker (the product treats it as a real keyboard press).
public static uint SendKey(ushort vk, bool extended, bool up)
{
    INPUT[] input = new INPUT[1];
    input[0].type = 1;
    input[0].ki.wVk = vk;
    input[0].ki.dwFlags = (extended ? 1u : 0u) | (up ? 2u : 0u);
    return SendInput(1, input, Marshal.SizeOf(typeof(INPUT)));
}
'@
}

if ($Restore) {
    exit (Invoke-RestoreRun)
}

$problems = New-Object System.Collections.Generic.List[string]
$total = 0
$passed = 0
$shellTopPassed = 0
$expectedTotal = @($Targets).Count * $Presses
$app = $null

New-Item -ItemType Directory -Force -Path $LogsDir | Out-Null
Note ('S10 check: targets={0}; presses={1}; hang={2}s; exe={3}' -f ($Targets -join ','), $Presses, $HangSeconds, $MediaStation)
if ($null -ne $injectPlan.Note) {
    Note $injectPlan.Note
}

try {
    Initialize-Targets

    # ---- Pass 1: hung shell ---------------------------------------------------------------
    $env:MEDIASTATION_DEBUG_HANG_UI = [string]$HangSeconds
    $app = Start-Process -FilePath $MediaStation -PassThru
    $script:AppProcessId = $app.Id
    Note ('== pass 1: hung shell, pid {0}, MEDIASTATION_DEBUG_HANG_UI={1}' -f $app.Id, $HangSeconds)

    if (-not (Wait-For -What 'MediaStation window' -Seconds 30 -Condition {
                $app.Refresh()
                $app.MainWindowHandle -ne 0
            })) {
        $rejected = @(Get-RunEntries -ProcessId $app.Id | Where-Object { $_.msg -eq 'instanceRejected' }) | Select-Object -First 1
        if ($null -ne $rejected) {
            throw 'MediaStation refused to start (instanceRejected); close the running instance and retry.'
        }

        throw 'MediaStation window did not appear within 30s.'
    }

    if (-not (Wait-For -What 'debugHangUi entry' -Seconds 30 -Condition {
                @(Get-RunEntries -ProcessId $app.Id | Where-Object { $_.msg -eq 'debugHangUi' }).Count -ge 1
            })) {
        throw 'No debugHangUi entry within 30s - publish a Release build with the debug hang code and retry.'
    }

    $hangEntry = @(Get-RunEntries -ProcessId $app.Id | Where-Object { $_.msg -eq 'debugHangUi' }) | Select-Object -Last 1
    $hangSeconds = [double]$hangEntry.data.seconds
    $hangExpires = (ConvertTo-Utc ([string]$hangEntry.ts)).AddSeconds($hangSeconds)
    Note ('hang entry: {0}s, expires {1}' -f $hangSeconds, $hangExpires.ToString('HH:mm:ss.fff'))
    Note 'pass 1: every press must end before the hang expires, otherwise it fails with "hang expired"'
    foreach ($target in $Targets) {
        Add-StepBegin -Id "s10-$target"
        for ($index = 1; $index -le $Presses; $index++) {
            $handle = TargetWindow -Target $target -ProcessId $app.Id
            $result = Measure-Press -Target $target -Index $index -Handle $handle -HangExpires $hangExpires -RequiresHung $true
            $total++
            if ($result.Ok) {
                $passed++
            }
            else {
                $problems.Add(('{0} press {1}: {2}' -f $target, $index, $result.Reason))
            }
        }

        Note ('  {0}: done' -f $target)
        Complete-StepPart -Id "s10-$target"
    }

    # A hung shell does not process WM_CLOSE, so the instance is force-stopped after the pass.
    Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
    $app.WaitForExit(5000) | Out-Null
    $app = $null
    Note 'pass 1: hung instance stopped'

    # ---- Pass 2: shell on top, not hung ---------------------------------------------------
    if (-not $SkipShellTopPass) {
        Add-StepBegin -Id 's10-shell-top'
        Remove-Item Env:\MEDIASTATION_DEBUG_HANG_UI -ErrorAction SilentlyContinue
        $app = Start-Process -FilePath $MediaStation -PassThru
        $script:AppProcessId = $app.Id
        Note ('== pass 2: shell on top, pid {0}' -f $app.Id)

        if (-not (Wait-For -What 'MediaStation window' -Seconds 30 -Condition {
                    $app.Refresh()
                    $app.MainWindowHandle -ne 0
                })) {
            throw 'MediaStation window did not appear within 30s in pass 2.'
        }

        if (-not (Wait-For -What 'snapshotPublished' -Seconds 30 -Condition {
                    @(Get-RunEntries -ProcessId $app.Id | Where-Object { $_.msg -eq 'snapshotPublished' }).Count -ge 1
                })) {
            throw 'No snapshotPublished within 30s in pass 2.'
        }

        for ($index = 1; $index -le $Presses; $index++) {
            $handle = TargetWindow -Target 'shell-hung' -ProcessId $app.Id
            $result = Measure-Press -Target 'shell-top' -Index $index -Handle $handle -HangExpires ([DateTimeOffset]::MaxValue) -RequiresHung $false
            if ($result.Ok) {
                $shellTopPassed++
            }
            else {
                $problems.Add(('shell-top press {0}: {1}' -f $index, $result.Reason))
            }
        }

        $app.CloseMainWindow() | Out-Null
        if (-not $app.WaitForExit(10000)) {
            Note 'WARN: pass 2 did not close gracefully - killing the process'
            Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
            $app.WaitForExit(5000) | Out-Null
            $problems.Add('shell-top: application did not close gracefully')
        }

        $stop = @(Get-RunEntries -ProcessId $app.Id | Where-Object { $_.msg -eq 'stop' }) | Select-Object -Last 1
        if ($null -eq $stop) {
            $problems.Add('shell-top: no stop entry')
        }
        elseif ($stop.data.exitCode -ne 0) {
            $problems.Add(('shell-top: stop exitCode {0}' -f $stop.data.exitCode))
        }
        else {
            Note 'pass 2: stop exitCode 0'
        }

        $app = $null
        Complete-StepPart -Id 's10-shell-top'
    }
}
catch {
    $problems.Add(('run aborted: {0}' -f $_.Exception.Message))
}
finally {
    Invoke-RunCleanup -Actions @(
        {
            Remove-Item Env:\MEDIASTATION_DEBUG_HANG_UI -ErrorAction SilentlyContinue
        },
        {
            if ($null -ne $app) {
                Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
                $app = $null
            }
        }
    ) -OnProblem { param($Message) $problems.Add($Message) }
}

Write-HomeSteps -Facts @{ Targets = @($Targets); NeedsPerson = @($injectPlan.Skipped); SkipShellTop = [bool]$SkipShellTopPass; Problems = $problems.ToArray(); Begun = @($stepBegun); Ended = @($stepEnded) } -Ledger $stepLedger

Note ''
Note ('shell hung: {0}/{1}' -f $passed, $expectedTotal)
if (-not $SkipShellTopPass) {
    Note ('shell on top: {0}/{1}' -f $shellTopPassed, $Presses)
}

if ($problems.Count -gt 0) {
    $problems | ForEach-Object { Write-Host "FAIL: $_" }
    Note ('FAILED: {0} problem(s)' -f $problems.Count)
    exit 1
}

if ($passed -ne $expectedTotal) {
    Note ('FAILED: shell hung {0}/{1}' -f $passed, $expectedTotal)
    exit 1
}

if (-not $SkipShellTopPass -and $shellTopPassed -ne $Presses) {
    Note ('FAILED: shell on top {0}/{1}' -f $shellTopPassed, $Presses)
    exit 1
}

Note (Get-PassLine -Skipped $injectPlan.Skipped)
exit 0
