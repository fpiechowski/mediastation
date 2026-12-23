<#
.SYNOPSIS
    Ticket 5.8 and 10.5 check: the Moonlight stream keeps running after Home and a return through the tile, every time, and Back reaches the stream window as a key.

.DESCRIPTION
    Starts MediaStation with a generated `apps.json` of two `moonlight` tiles in the category `video` (the real file is copied and put back
    in `finally`; one that did not exist is removed again): `moonlight-return` is the tested host and `moonlight-other` has the host
    `mediastation-other-host.invalid`. MEDIASTATION_DEV_HARNESS=1 stays set on purpose: since ticket 10.3 the product ignores it and always
    hosts a `moonlight` tile with MoonlightHost, which the log must show (`moonlightHostEnabled` once, `devHarnessEnabled` never).
    The client is the one the product starts (`Get-MoonlightClientPath`: `moonlightExe` of `settings.json`, else the default installation);
    a missing client stops the run as could-not-run. An injected OK opens the first tile and the script waits for the single
    `appWindowAttached`. The attached window must belong to `moonlight-return` and be the SDL stream window (class `SDL_app`), not the Qt
    connecting window that Moonlight hides once the stream is up. Then -Cycles times (16 by default), each with its own verdict:
      Home    an injected Home. In the log, new since the key: `audioRuleApplied {rootPid, muted: true}` as the last rule of the stream's
              root pid, `appStateChanged` foreground>background, `windowCommand` MinimizeWindow and ShowShell, all `completed`. On screen: the
              stream window is `IsIconic` and visible, the shell is on top. Cycle 1 also saves the whole shell as `cycle1-home.png`
              (the tile has the line "W tle · wyciszony"). Gate G2: exactly one `MinimizeWindow` of the stream window with `show=minimize`
              (SW_MINIMIZE of the window on top, which hands the foreground over itself) and every `ShowShell` with `unlock` handoff,
              direct or attach, never alt.
      OK      an injected OK on the tile. New: `appStateChanged` background>foreground, `windowCommand` ActivateWindow with the `hwnd` of
              the attached window, `completed`, and `audioRuleApplied {muted: false}` as the last rule of that root pid. On screen: the same
              `hwnd` is the foreground window, not iconic, covers its whole monitor (GetWindowRect against the monitor rectangle, per-monitor
              DPI) and stands on the monitor of the shell. One monitor: `info: several monitors not applicable`. Gate G3: no
              `ActivateWindow` of the stream window with `unlock=alt`. The check calls Set-FrontWindow (an Alt to the shell) only when the
              shell is not on top, and says why in a `Note`, because that Alt would take the product's right to `direct` away.
      Back    an injected Escape (0x1B) while the stream window is on top, with no Set-FrontWindow before it. Within 5 s exactly one new
              `action {kind: back}`, one `backPolicyApplied {policy: key, vk: 27, cmdId}` and a `keyInjection` of that `cmdId`. A second
              later the same `hwnd` is still on top and not iconic, and the app has no new `appStateChanged`. With -StandIn the stand-in
              got exactly one new `key {vk: 27}`; the real client does not log keys: `info: key arrival ... not applicable`.
    The second tile gets no `appStateChanged` and no `appLaunch` during the run (tiles per host, DW-40). At the end: `sessions >= 1` in an
    `audioRuleApplied` of the stream's root pid, unless the Moonlight client log has `Failed to open audio device` or -StandIn runs
    (then an `info: audio sessions not applicable` row with the reason; the `muted` assertions stay); `appLaunch` exactly once from `src`
    `host`; `appWindowAttached` exactly once; no `processExited`; no `warn`/`error` except `appIconMissing`. The real client's log
    (`%TEMP%\Moonlight-*.log`, flushed when the client closes) must show one RTSP handshake, one "Starting input stream..." and a non-zero
    incoming and rendering frame rate.

    -StandIn is the path for a stream host that does not answer: `tools/sdl-app-standin` is built to `<ShotsDir>\standin` and is started by
    MediaStation as the client (`settings.json` `moonlightExe` points at it; the file is copied first and put back in `finally`, or removed
    when there was none). It opens one black borderless window of the class `SDL_app` over the primary monitor and writes `start`, `key`,
    `activate` and `close` events to `standin-events.jsonl`; the check demands one `start` with the stream arguments and exactly -Cycles
    `key` events with `vk` 27 and nothing else (gate G1): no key at all on Home, which the product leaves to the shell (an Alt there would
    be the product's foreground unlock reaching the stream window, DW-306), and exactly one Escape on Back. There is no client log and no
    audio session. The host of the tile is `mediastation-standin.invalid`, so the Sunshine probe is skipped.

    Without -StandIn, a host that does not answer on -SunshinePort ends the run with `VERDICT could not run: Sunshine not reachable:
    <host>:<port>` (exit 2) before MediaStation starts. Before it starts anything else it waits up to -LockWaitMinutes (default 240)
    for foreground.lock of the pause measurement; a lock still held then stops the run with "VERDICT could not run", exit 2 (AGENTS.md,
    DW-143). MediaStation or Moonlight already running ends the same way (DW-185). The check closes only processes it started or whose
    pid `appLaunch` gave (WM_CLOSE to the stream window, then Stop-Process of that pid); it never uses `taskkill`.
    Exit code 0 = PASS, 1 = FAIL, 2 = could not run (also a missing MediaStation.exe, DW-258).

    Steps (AD-22): `$Steps` is `start` (OK on the tile and the one `appWindowAttached` of the stream window), `home`, `ok` and `back` (the three parts of the cycle,
    each through all -Cycles cycles), `log` (the checks of the log of the whole run, in `try`), `cleanup` (the end of the run, the `finally` block: a problem that the block adds gives this step FAIL and changes no earlier step; `end` runs after it and can fail from the same fault) and `end` (the checks after the run: the configuration files, the Moonlight
    client log and the audio sessions). A live run prints one `STEP <id> <result> [<reason>]` line for each of them at its end (`Write-RunSteps`, after the checks of `end`,
    before the `FAIL:` and `OK:` lines). The result of a step comes from the list of problems: FAIL when the list grew while the step ran, else PASS. `home`, `ok` and `back` get
    their result after the last cycle. A step that began and has no result (the run stopped in it, `run aborted`) is FAIL. A cycle step begins in its own part of the cycle, so a
    run that stops in cycle 2 or later gives FAIL to all three; a run that stops in `home` of cycle 1 gives FAIL to `home`, `ok` and `back`, and a stop in `ok` of
    cycle 1 gives FAIL to `ok` and `back`. A step that did not begin is COULD-NOT-RUN with the reason `lock` (foreground.lock held) or `busy` (MediaStation or Moonlight already running) when
    the cause is one of them, and FAIL when no reason fits. When the host does not answer (`Sunshine not reachable`), every step is NOT-APPLICABLE with the reason `no-hardware:moonlight-host`; the exit
    code stays 2. The coverage map has one item for each step.

.PARAMETER MoonlightHost
    The host of the tested tile (default: `host` of the first `moonlight` entry of the real apps.json; none: exit 2).

.PARAMETER StandIn
    Use the SDL_app stand-in window instead of the real Moonlight client (no stream host needed).

.PARAMETER SelfTest
    Runs the verdict functions on fabricated log entries, then this script as a child for each missing prerequisite (no
    MediaStation.exe with -StandIn, no Moonlight, no Sunshine; DW-258) in a temp folder, and exits; starts no app and no client.
    Every case prints one `CASE PASS <case>` or `CASE FAIL <case>` line (`Write-CaseResult`, AD-20). The children also check the STEP lines of their output.

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-return.ps1 -MoonlightHost alder

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-return.ps1 -StandIn
#>
param(
    [string]$MoonlightHost = '',
    [string]$MoonlightApp = '',
    [ValidateRange(1, 100)][int]$Cycles = 16,
    [ValidateRange(1, 65535)][int]$SunshinePort = 47989,
    [string]$MediaStation = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [string]$ShotsDir = '',
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240,
    [switch]$StandIn,
    [switch]$SelfTest,
    [switch]$Manual
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking

$Steps = @('start', 'home', 'ok', 'back', 'log', 'cleanup', 'end')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }
# The facts of the run that Write-RunSteps reads: the STEP lines printed, the result of each step that has one (PASS or FAIL), the steps that began, and the steps that had
# at least one problem (a cycle step gets its result after the last cycle). All but the ledger are in the step record ($stepRecord).
$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)

$StreamClass = 'SDL_app'
$StandInHost = 'mediastation-standin.invalid'
$OtherHost = 'mediastation-other-host.invalid'
$EscapeVk = 27
$allowedWarnings = @('appIconMissing')

# --- Verdicts: pure functions over log entries and measured values, run by -SelfTest. ---

function Get-ExpectedArgs {
    param([string]$StreamHost, [string]$App)
    return @('stream', $StreamHost, $App, '--display-mode', 'borderless', '--mute-on-focus-loss')
}

function Join-Args { param([object[]]$Values) return (@($Values) | ForEach-Object { [string]$_ }) -join [string][char]31 }

function Get-WindowCommandsOf {
    param([object[]]$Entries, [string]$Type)
    return @($Entries | Where-Object { $_.msg -eq 'windowCommand' -and [string]$_.data.type -eq $Type })
}

function Get-TransitionsOf {
    param([object[]]$Entries, [string]$AppId)
    return [string[]]@($Entries | Where-Object { $_.msg -eq 'appStateChanged' -and $_.data.appId -eq $AppId } | ForEach-Object { '{0}>{1}' -f $_.data.from, $_.data.to })
}

# Home: the AD-5 sequence ran for the stream (mute, minimize, shell) and the screen agrees.
function Get-HomeCycleProblems {
    param([object[]]$Entries, [string]$AppId, [int]$RootPid, [bool]$Iconic, [bool]$Visible, [bool]$ShellTop, [string]$Label)
    $problems = @()
    $rule = Get-LastRule -Entries $Entries -RootPid $RootPid
    if ($null -eq $rule) { $problems += "$Label Home: no audioRuleApplied for rootPid $RootPid" }
    elseif ($rule.data.muted -ne $true) { $problems += "$Label Home: the last audioRuleApplied of rootPid $RootPid has muted:$($rule.data.muted), expected true" }
    if ((Get-TransitionsOf -Entries $Entries -AppId $AppId) -notcontains 'foreground>background') { $problems += "$Label Home: no appStateChanged foreground>background" }
    foreach ($type in @('MinimizeWindow', 'ShowShell')) {
        $commands = @(Get-WindowCommandsOf -Entries $Entries -Type $type)
        if ($commands.Count -lt 1) { $problems += "$Label Home: no $type in the log" }
        elseif (@($commands | Where-Object { $_.data.result -ne 'completed' }).Count -gt 0) { $problems += "$Label Home: $type not completed" }
    }
    if (-not ($Iconic -and $Visible)) { $problems += "$Label Home: stream window not minimized and visible (iconic=$Iconic visible=$Visible)" }
    if (-not $ShellTop) { $problems += "$Label Home: shell not on top" }
    return $problems
}

# OK on the Background tile: the stored window is activated and unmuted; no new stream is started.
function Get-ReturnCycleProblems {
    param([object[]]$Entries, [string]$AppId, [int]$RootPid, [int64]$Hwnd, [int64]$ForegroundHwnd, [bool]$Iconic, [string]$Label)
    $problems = @()
    $rule = Get-LastRule -Entries $Entries -RootPid $RootPid
    if ($null -eq $rule) { $problems += "$Label OK: no audioRuleApplied for rootPid $RootPid" }
    elseif ($rule.data.muted -ne $false) { $problems += "$Label OK: the last audioRuleApplied of rootPid $RootPid has muted:$($rule.data.muted), expected false" }
    $transitions = Get-TransitionsOf -Entries $Entries -AppId $AppId
    if ($transitions -notcontains 'background>foreground') { $problems += "$Label OK: no appStateChanged background>foreground [$($transitions -join ', ')]" }
    if ($transitions -contains 'notRunning>starting') { $problems += "$Label OK: the app was started again (notRunning>starting)" }
    $activate = @(Get-WindowCommandsOf -Entries $Entries -Type 'ActivateWindow' | Where-Object { [int64]$_.data.hwnd -eq $Hwnd })
    if ($activate.Count -lt 1) { $problems += ('{0} OK: no ActivateWindow of hwnd 0x{1:X} in the log' -f $Label, $Hwnd) }
    elseif (@($activate | Where-Object { $_.data.result -ne 'completed' }).Count -gt 0) { $problems += "$Label OK: ActivateWindow not completed" }
    if (@($Entries | Where-Object { $_.msg -eq 'appLaunch' }).Count -gt 0) { $problems += "$Label OK: an appLaunch (a new client was started)" }
    if ($ForegroundHwnd -ne $Hwnd) { $problems += ('{0} OK: the foreground window is 0x{1:X}, expected the stream window 0x{2:X}' -f $Label, $ForegroundHwnd, $Hwnd) }
    if ($Iconic) { $problems += "$Label OK: the stream window is still iconic" }
    return $problems
}

# Back: one Escape to the stream window by the key policy, and nothing else happens to the app. -StandInKeyDelta is -1 when the stand-in is not used.
function Get-BackCycleProblems {
    param([object[]]$Entries, [string]$AppId, [int64]$Hwnd, [int64]$ForegroundHwnd, [bool]$Iconic, [int]$StandInKeyDelta, [string]$Label)
    $problems = @()
    $actions = @($Entries | Where-Object { $_.msg -eq 'action' -and [string]$_.data.kind -eq 'back' })
    $applied = @($Entries | Where-Object { $_.msg -eq 'backPolicyApplied' })
    $injected = @($Entries | Where-Object { $_.msg -eq 'keyInjection' })
    if ($actions.Count -ne 1) { $problems += "$Label Back: action back x$($actions.Count), expected 1" }
    if ($applied.Count -ne 1) { $problems += "$Label Back: backPolicyApplied x$($applied.Count), expected 1" }
    else {
        $data = $applied[0].data
        if ([string]$data.appId -ne $AppId -or [string]$data.policy -ne 'key' -or [int]$data.vk -ne 27 -or $null -eq $data.cmdId) {
            $problems += "$Label Back: backPolicyApplied is $($data | ConvertTo-Json -Compress), expected {appId: $AppId, policy: key, vk: 27, cmdId}"
        }
        elseif (@($injected | Where-Object { [int64]$_.data.cmdId -eq [int64]$data.cmdId }).Count -ne 1) { $problems += "$Label Back: no single keyInjection of cmdId $($data.cmdId)" }
    }
    if ($injected.Count -ne 1) { $problems += "$Label Back: keyInjection x$($injected.Count), expected 1" }
    $transitions = Get-TransitionsOf -Entries $Entries -AppId $AppId
    if ($transitions.Count -gt 0) { $problems += "$Label Back: the app changed state [$($transitions -join ', ')], expected no change" }
    if ($ForegroundHwnd -ne $Hwnd) { $problems += ('{0} Back: the foreground window is 0x{1:X}, expected the stream window 0x{2:X}' -f $Label, $ForegroundHwnd, $Hwnd) }
    if ($Iconic) { $problems += "$Label Back: the stream window is iconic" }
    if ($StandInKeyDelta -ge 0 -and $StandInKeyDelta -ne 1) { $problems += "$Label Back: the stand-in got $StandInKeyDelta new key events, expected 1" }
    return $problems
}

# The stream window covers its monitor and stands on the monitor of the shell. Rectangles are hashtables with Left, Top, Right, Bottom.
function Get-MonitorProblems {
    param([hashtable]$Window, [hashtable]$Monitor, [int64]$WindowMonitor, [int64]$ShellMonitor, [string]$Label)
    $problems = @()
    if ($Window.Left -gt $Monitor.Left -or $Window.Top -gt $Monitor.Top -or $Window.Right -lt $Monitor.Right -or $Window.Bottom -lt $Monitor.Bottom) {
        $problems += ("$Label OK: the stream window [{0},{1},{2},{3}] does not cover its monitor [{4},{5},{6},{7}]" -f $Window.Left, $Window.Top, $Window.Right, $Window.Bottom, $Monitor.Left, $Monitor.Top, $Monitor.Right, $Monitor.Bottom)
    }
    if ($WindowMonitor -ne $ShellMonitor) { $problems += "$Label OK: the stream window is on monitor $WindowMonitor, the shell on $ShellMonitor" }
    return $problems
}

# DW-40, tiles per host: the tile of another host does not change state and is never launched.
function Get-OtherTileProblems {
    param([object[]]$Entries, [string]$OtherId)
    $problems = @()
    $changes = @($Entries | Where-Object { $_.msg -eq 'appStateChanged' -and $_.data.appId -eq $OtherId })
    $launches = @($Entries | Where-Object { $_.msg -eq 'appLaunch' -and $_.data.appId -eq $OtherId })
    if ($changes.Count -gt 0) { $problems += "the tile $OtherId changed state [$((Get-TransitionsOf -Entries $Entries -AppId $OtherId) -join ', ')]" }
    if ($launches.Count -gt 0) { $problems += "the tile $OtherId was launched x$($launches.Count)" }
    return $problems
}

# The whole run: one host announcement, one start from the host, one SDL window of the tested tile, no exit, no unexpected warn.
function Get-RunLogProblems {
    param([object[]]$Entries, [string]$AppId, [string[]]$Allowed)
    $problems = @()
    $harness = @($Entries | Where-Object { $_.msg -eq 'devHarnessEnabled' })
    $enabled = @($Entries | Where-Object { $_.msg -eq 'moonlightHostEnabled' })
    $launches = @($Entries | Where-Object { $_.msg -eq 'appLaunch' })
    $attached = @($Entries | Where-Object { $_.msg -eq 'appWindowAttached' })
    $exited = @($Entries | Where-Object { $_.msg -eq 'processExited' })
    $notCompleted = @($Entries | Where-Object { $_.msg -eq 'windowCommand' -and $_.data.result -ne 'completed' })
    if ($harness.Count -ne 0) { $problems += "devHarnessEnabled x$($harness.Count), expected 0 (MEDIASTATION_DEV_HARNESS=1 must change nothing)" }
    if ($enabled.Count -ne 1) { $problems += "moonlightHostEnabled x$($enabled.Count), expected 1" }
    if ($launches.Count -ne 1 -or [string]$launches[0].src -ne 'host') { $problems += "appLaunch entries: $($launches.Count) from [$(@($launches | ForEach-Object { $_.src }) -join ',')], expected one from host" }
    if ($attached.Count -ne 1) { $problems += "appWindowAttached x$($attached.Count), expected 1" }
    else {
        if ([string]$attached[0].data.class -ne $StreamClass) { $problems += "appWindowAttached class is '$($attached[0].data.class)', expected $StreamClass" }
        if ([string]$attached[0].data.appId -ne $AppId) { $problems += "appWindowAttached belongs to '$($attached[0].data.appId)', expected $AppId" }
    }
    if ($exited.Count -ne 0) { $problems += "processExited x$($exited.Count), expected 0" }
    if ($notCompleted.Count -gt 0) { $problems += "$($notCompleted.Count) windowCommand entries not completed" }
    $problems += @(Get-UnexpectedLogProblems -Entries $Entries -Allowed $Allowed)
    return $problems
}

# At the end of the run: the router found at least one audio session of the stream's process tree.
function Get-AudioSessionProblems {
    param([object[]]$Entries, [int]$RootPid)
    $rules = @($Entries | Where-Object { $_.msg -eq 'audioRuleApplied' -and [int]$_.data.rootPid -eq $RootPid })
    if ($rules.Count -eq 0) { return @("no audioRuleApplied for rootPid $RootPid in the whole run") }
    if (@($rules | Where-Object { [int]$_.data.sessions -ge 1 }).Count -eq 0) { return @("audioRuleApplied of rootPid $RootPid had sessions 0 every time ($($rules.Count) entries), expected at least one audio session") }
    return @()
}

# Why the audio session count cannot be asserted: the client log says it opened no device, or the stand-in has no audio. Empty when it can.
function Get-AudioNotApplicableReason {
    param([bool]$UsedStandIn, [string[]]$ClientLogLines)
    if ($UsedStandIn) { return 'the stand-in window has no audio' }
    if (@($ClientLogLines | Where-Object { $_ -match 'Failed to open audio device' }).Count -gt 0) { return 'the Moonlight client log says "Failed to open audio device"' }
    return ''
}

# The stand-in's own record: one start with the stream arguments, exactly -Cycles Escape key events and no other key.
function Get-StandInProblems {
    param([object[]]$Events, [int]$Cycles, [string[]]$ExpectedArgs)
    $problems = @()
    $starts = @($Events | Where-Object { $_.event -eq 'start' })
    $keys = @($Events | Where-Object { $_.event -eq 'key' })
    if ($starts.Count -ne 1) { $problems += "the stand-in logged start x$($starts.Count), expected 1" }
    elseif ((Join-Args $starts[0].args) -ne (Join-Args $ExpectedArgs)) { $problems += ("the stand-in started with [{0}], expected [{1}]" -f (@($starts[0].args) -join ' '), ($ExpectedArgs -join ' ')) }
    $others = @($keys | Where-Object { [int]$_.vk -ne 27 })
    if ($others.Count -gt 0) { $problems += "the stand-in got keys other than Escape: [$((@($others | ForEach-Object { $_.vk }) -join ', '))]" }
    if ($keys.Count -ne $Cycles) { $problems += "the stand-in got $($keys.Count) key events, expected exactly $Cycles Escape" }
    return $problems
}

# Home takes the foreground from the stream window without sending it any key: the window on top is minimized with SW_MINIMIZE and hands the
# foreground over itself (K1; direct, AttachThreadInput and Alt stay as a fallback, DW-306), so the stand-in must see none on Home (G1).
# -KeyDelta is -1 when the stand-in is not used.
function Get-HomeKeyProblems {
    param([int]$KeyDelta, [string]$Label)
    if ($KeyDelta -gt 0) { return @("$Label Home: the stand-in got $KeyDelta key events, expected none (the product must not send a key to the window it leaves)") }
    return @()
}

# G2 (K1, ticket 10.5): Home hands the foreground over by minimizing the stream window on top with SW_MINIMIZE. The log has exactly one
# MinimizeWindow of the stream window with show=minimize, and every ShowShell took the foreground by handoff (the shell was already on
# top), direct or attach; `alt` or no `unlock` at all fails the run (Alt would reach the window that is left).
function Get-HomeUnlockProblems {
    param([object[]]$Entries, [int64]$Hwnd, [string]$Label)
    $problems = @()
    $minimize = @(Get-WindowCommandsOf -Entries $Entries -Type 'MinimizeWindow' | Where-Object { [int64]$_.data.hwnd -eq $Hwnd })
    if ($minimize.Count -ne 1) { $problems += ('{0} Home: MinimizeWindow of hwnd 0x{1:X} x{2}, expected 1' -f $Label, $Hwnd, $minimize.Count) }
    elseif ([string]$minimize[0].data.show -ne 'minimize') { $problems += ("$Label Home: MinimizeWindow show='$($minimize[0].data.show)', expected 'minimize' (SW_MINIMIZE of the window on top)") }
    $shells = @(Get-WindowCommandsOf -Entries $Entries -Type 'ShowShell')
    foreach ($shell in $shells) {
        $unlock = [string]$shell.data.unlock
        if ($unlock -eq '') { $problems += "$Label Home: ShowShell has no unlock" }
        elseif (@('handoff', 'direct', 'attach') -notcontains $unlock) { $problems += "$Label Home: ShowShell unlock=$unlock, expected handoff, direct or attach" }
    }
    return $problems
}

# G3: the return does not need an Alt either.
function Get-ReturnUnlockProblems {
    param([object[]]$Entries, [int64]$Hwnd, [string]$Label)
    $problems = @()
    foreach ($activate in @(Get-WindowCommandsOf -Entries $Entries -Type 'ActivateWindow' | Where-Object { [int64]$_.data.hwnd -eq $Hwnd })) {
        if ([string]$activate.data.unlock -eq 'alt') { $problems += "$Label OK: ActivateWindow unlock=alt" }
    }
    return $problems
}

function Get-RestoreProblems {
    param([string]$Name, [string]$Before, [string]$After)
    if ($Before -ne $After) { return @("$Name differs after the run: before $Before, after $After") }
    return @()
}

function Write-RunSteps {
    # AD-22: one STEP line for each step of $Steps, from the facts of the run; it prints nothing else and starts nothing, so -SelfTest runs it on artificial facts.
    # -Results: step -> PASS or FAIL. -Begun: the steps that began. A step in -Results has that result. A step in -Begun and not in -Results is FAIL (the run stopped in it).
    # Any other step is NOT-APPLICABLE with -NotApplicableReason when that is not empty, else COULD-NOT-RUN with -Reason ('lock', 'busy' or 'no-build'), and FAIL when there is no -Reason.
    param(
        [System.Collections.Generic.Dictionary[string,string]]$Results = $null,
        [System.Collections.Generic.HashSet[string]]$Begun = $null,
        [string]$Reason = '',
        [string]$NotApplicableReason = '',
        [System.Collections.Generic.HashSet[string]]$Ledger = $null
    )
    $result = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    $why = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    foreach ($id in $Steps) {
        $why[$id] = ''
        if ($null -ne $Results -and $Results.ContainsKey($id)) { $result[$id] = $Results[$id] }
        elseif ($null -ne $Begun -and $Begun.Contains($id)) { $result[$id] = 'FAIL' }
        elseif ($NotApplicableReason.Length -gt 0) { $result[$id] = 'NOT-APPLICABLE'; $why[$id] = $NotApplicableReason }
        elseif ($Reason.Length -gt 0) { $result[$id] = 'COULD-NOT-RUN'; $why[$id] = $Reason }
        else { $result[$id] = 'FAIL' }
    }
    Write-StepResult -Id 'start' -Result $result['start'] -Reason $why['start'] -Ledger $Ledger
    Write-StepResult -Id 'home' -Result $result['home'] -Reason $why['home'] -Ledger $Ledger
    Write-StepResult -Id 'ok' -Result $result['ok'] -Reason $why['ok'] -Ledger $Ledger
    Write-StepResult -Id 'back' -Result $result['back'] -Reason $why['back'] -Ledger $Ledger
    Write-StepResult -Id 'log' -Result $result['log'] -Reason $why['log'] -Ledger $Ledger
    Write-StepResult -Id 'cleanup' -Result $result['cleanup'] -Reason $why['cleanup'] -Ledger $Ledger
    Write-StepResult -Id 'end' -Result $result['end'] -Reason $why['end'] -Ledger $Ledger
}

function Stop-CouldNotRun {
    # Every "could not run" before the run starts ends here: the STEP lines (COULD-NOT-RUN with -StepReason 'lock', 'busy' or 'no-build', NOT-APPLICABLE with -NotApplicableReason ('no-hardware:moonlight-host' or 'no-hardware:moonlight-client'), else FAIL),
    # then the VERDICT line, then exit 2.
    param([string]$Reason, [string]$StepReason = '', [string]$NotApplicableReason = '')
    Write-RunSteps -Reason $StepReason -NotApplicableReason $NotApplicableReason -Ledger $stepLedger
    Write-Host "VERDICT could not run: $Reason"
    exit 2
}

if ($SelfTest) {
    $failures = 0
    $caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    function Assert-Case {
        param([string]$Name, [bool]$Ok, [string]$Detail = '')
        if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $caseLedger } else { $script:failures++; Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $caseLedger }
    }
    function Expect {
        param([string]$Name, [object[]]$Got, [string]$Contains = '')
        $items = @(@($Got) | Where-Object { $null -ne $_ -and [string]$_ -ne '' })
        $text = ($items -join ' | ')
        $ok = if ($Contains.Length -eq 0) { $items.Count -eq 0 } else { $text.Contains($Contains) }
        Assert-Case $Name $ok "got [$text], expected $(if ($Contains) { "'$Contains'" } else { 'no problem' })"
    }
    function E {
        param([string]$Msg, $Data = @{}, [string]$Level = 'info', [string]$Src = '')
        return [pscustomobject]@{ msg = $Msg; level = $Level; src = $Src; data = [pscustomobject]$Data }
    }
    $app = 'moonlight-return'
    $other = 'moonlight-other'
    $rootPid = 700
    $hwnd = 0x1A2B
    $muteOn = E 'audioRuleApplied' @{ rootPid = $rootPid; muted = $true; sessions = 0 }
    $muteOff = E 'audioRuleApplied' @{ rootPid = $rootPid; muted = $false; sessions = 1 }
    $toBackground = E 'appStateChanged' @{ appId = $app; from = 'foreground'; to = 'background' }
    $toForeground = E 'appStateChanged' @{ appId = $app; from = 'background'; to = 'foreground' }
    function WindowCommand {
        param([string]$Type, [int64]$At = 0, [string]$Result = 'completed', [string]$Unlock = '', [string]$Show = '')
        $d = @{ type = $Type; cmdId = 1; result = $Result }
        if ($At -ne 0) { $d['hwnd'] = $At }
        if ($Unlock -ne '') { $d['unlock'] = $Unlock }
        if ($Show -ne '') { $d['show'] = $Show }
        return (E 'windowCommand' $d)
    }
    $homeOk = @($muteOn, $toBackground, (WindowCommand 'MinimizeWindow' $hwnd), (WindowCommand 'ShowShell'))
    $returnOk = @((WindowCommand 'ActivateWindow' $hwnd), $muteOff, $toForeground)

    Expect 'home: good cycle' (@(Get-HomeCycleProblems -Entries $homeOk -AppId $app -RootPid $rootPid -Iconic $true -Visible $true -ShellTop $true -Label 'cycle 1'))
    Expect 'home: no audio rule' (@(Get-HomeCycleProblems -Entries @($toBackground, (WindowCommand 'MinimizeWindow' $hwnd), (WindowCommand 'ShowShell')) -AppId $app -RootPid $rootPid -Iconic $true -Visible $true -ShellTop $true -Label 'cycle 1')) 'no audioRuleApplied for rootPid 700'
    Expect 'home: unmuted last' (@(Get-HomeCycleProblems -Entries @($muteOn, $muteOff, $toBackground, (WindowCommand 'MinimizeWindow' $hwnd), (WindowCommand 'ShowShell')) -AppId $app -RootPid $rootPid -Iconic $true -Visible $true -ShellTop $true -Label 'cycle 1')) 'muted:False'
    Expect 'home: rule of another root pid' (@(Get-HomeCycleProblems -Entries @((E 'audioRuleApplied' @{ rootPid = 9; muted = $true; sessions = 0 }), $toBackground, (WindowCommand 'MinimizeWindow' $hwnd), (WindowCommand 'ShowShell')) -AppId $app -RootPid $rootPid -Iconic $true -Visible $true -ShellTop $true -Label 'cycle 1')) 'no audioRuleApplied for rootPid 700'
    Expect 'home: no state change' (@(Get-HomeCycleProblems -Entries @($muteOn, (WindowCommand 'MinimizeWindow' $hwnd), (WindowCommand 'ShowShell')) -AppId $app -RootPid $rootPid -Iconic $true -Visible $true -ShellTop $true -Label 'cycle 1')) 'foreground>background'
    Expect 'home: no minimize' (@(Get-HomeCycleProblems -Entries @($muteOn, $toBackground, (WindowCommand 'ShowShell')) -AppId $app -RootPid $rootPid -Iconic $true -Visible $true -ShellTop $true -Label 'cycle 1')) 'no MinimizeWindow'
    Expect 'home: minimize failed' (@(Get-HomeCycleProblems -Entries @($muteOn, $toBackground, (WindowCommand 'MinimizeWindow' $hwnd 'WindowNotFound'), (WindowCommand 'ShowShell')) -AppId $app -RootPid $rootPid -Iconic $true -Visible $true -ShellTop $true -Label 'cycle 1')) 'MinimizeWindow not completed'
    Expect 'home: window not iconic' (@(Get-HomeCycleProblems -Entries $homeOk -AppId $app -RootPid $rootPid -Iconic $false -Visible $true -ShellTop $true -Label 'cycle 1')) 'not minimized'
    Expect 'home: shell not on top' (@(Get-HomeCycleProblems -Entries $homeOk -AppId $app -RootPid $rootPid -Iconic $true -Visible $true -ShellTop $false -Label 'cycle 1')) 'shell not on top'

    Expect 'return: good cycle' (@(Get-ReturnCycleProblems -Entries $returnOk -AppId $app -RootPid $rootPid -Hwnd $hwnd -ForegroundHwnd $hwnd -Iconic $false -Label 'cycle 1'))
    Expect 'return: still muted' (@(Get-ReturnCycleProblems -Entries @((WindowCommand 'ActivateWindow' $hwnd), $muteOn, $toForeground) -AppId $app -RootPid $rootPid -Hwnd $hwnd -ForegroundHwnd $hwnd -Iconic $false -Label 'cycle 1')) 'muted:True'
    Expect 'return: no unmute' (@(Get-ReturnCycleProblems -Entries @((WindowCommand 'ActivateWindow' $hwnd), $toForeground) -AppId $app -RootPid $rootPid -Hwnd $hwnd -ForegroundHwnd $hwnd -Iconic $false -Label 'cycle 1')) 'no audioRuleApplied'
    Expect 'return: another hwnd activated' (@(Get-ReturnCycleProblems -Entries @((WindowCommand 'ActivateWindow' 99), $muteOff, $toForeground) -AppId $app -RootPid $rootPid -Hwnd $hwnd -ForegroundHwnd $hwnd -Iconic $false -Label 'cycle 1')) 'no ActivateWindow of hwnd 0x1A2B'
    Expect 'return: a new stream' (@(Get-ReturnCycleProblems -Entries @($muteOff, (E 'appStateChanged' @{ appId = $app; from = 'notRunning'; to = 'starting' }), (E 'appLaunch' @{ appId = $app })) -AppId $app -RootPid $rootPid -Hwnd $hwnd -ForegroundHwnd $hwnd -Iconic $false -Label 'cycle 1')) 'started again'
    Expect 'return: another foreground window' (@(Get-ReturnCycleProblems -Entries $returnOk -AppId $app -RootPid $rootPid -Hwnd $hwnd -ForegroundHwnd 77 -Iconic $false -Label 'cycle 1')) 'the foreground window is 0x4D'
    Expect 'return: still iconic' (@(Get-ReturnCycleProblems -Entries $returnOk -AppId $app -RootPid $rootPid -Hwnd $hwnd -ForegroundHwnd $hwnd -Iconic $true -Label 'cycle 1')) 'still iconic'

    $backOk = @((E 'action' @{ kind = 'back'; phase = 'press'; source = 'keyboard' }), (E 'backPolicyApplied' @{ appId = $app; policy = 'key'; vk = 27; cmdId = 40 }), (E 'keyInjection' @{ cmdId = 40 }))
    Expect 'back: good cycle' (@(Get-BackCycleProblems -Entries $backOk -AppId $app -Hwnd $hwnd -ForegroundHwnd $hwnd -Iconic $false -StandInKeyDelta -1 -Label 'cycle 1'))
    Expect 'back: good cycle with the stand-in' (@(Get-BackCycleProblems -Entries $backOk -AppId $app -Hwnd $hwnd -ForegroundHwnd $hwnd -Iconic $false -StandInKeyDelta 1 -Label 'cycle 1'))
    Expect 'back: the stand-in got no key' (@(Get-BackCycleProblems -Entries $backOk -AppId $app -Hwnd $hwnd -ForegroundHwnd $hwnd -Iconic $false -StandInKeyDelta 0 -Label 'cycle 1')) 'got 0 new key events'
    Expect 'back: the stand-in got two keys' (@(Get-BackCycleProblems -Entries $backOk -AppId $app -Hwnd $hwnd -ForegroundHwnd $hwnd -Iconic $false -StandInKeyDelta 2 -Label 'cycle 1')) 'got 2 new key events'
    Expect 'back: no action' (@(Get-BackCycleProblems -Entries @($backOk[1], $backOk[2]) -AppId $app -Hwnd $hwnd -ForegroundHwnd $hwnd -Iconic $false -StandInKeyDelta -1 -Label 'cycle 1')) 'action back x0'
    Expect 'back: home policy' (@(Get-BackCycleProblems -Entries @($backOk[0], (E 'backPolicyApplied' @{ appId = $app; policy = 'home' }), $toBackground) -AppId $app -Hwnd $hwnd -ForegroundHwnd $hwnd -Iconic $false -StandInKeyDelta -1 -Label 'cycle 1')) 'backPolicyApplied is'
    Expect 'back: injection of another cmdId' (@(Get-BackCycleProblems -Entries @($backOk[0], $backOk[1], (E 'keyInjection' @{ cmdId = 41 })) -AppId $app -Hwnd $hwnd -ForegroundHwnd $hwnd -Iconic $false -StandInKeyDelta -1 -Label 'cycle 1')) 'no single keyInjection of cmdId 40'
    Expect 'back: no injection' (@(Get-BackCycleProblems -Entries @($backOk[0], $backOk[1]) -AppId $app -Hwnd $hwnd -ForegroundHwnd $hwnd -Iconic $false -StandInKeyDelta -1 -Label 'cycle 1')) 'keyInjection x0'
    Expect 'back: state change' (@(Get-BackCycleProblems -Entries ($backOk + @($toBackground)) -AppId $app -Hwnd $hwnd -ForegroundHwnd $hwnd -Iconic $false -StandInKeyDelta -1 -Label 'cycle 1')) 'changed state'
    Expect 'back: window lost the foreground' (@(Get-BackCycleProblems -Entries $backOk -AppId $app -Hwnd $hwnd -ForegroundHwnd 5 -Iconic $false -StandInKeyDelta -1 -Label 'cycle 1')) 'the foreground window is 0x5'
    Expect 'back: window iconic' (@(Get-BackCycleProblems -Entries $backOk -AppId $app -Hwnd $hwnd -ForegroundHwnd $hwnd -Iconic $true -StandInKeyDelta -1 -Label 'cycle 1')) 'iconic'

    $monitor = @{ Left = 0; Top = 0; Right = 3840; Bottom = 2160 }
    Expect 'monitor: covered, same monitor' (@(Get-MonitorProblems -Window @{ Left = 0; Top = 0; Right = 3840; Bottom = 2160 } -Monitor $monitor -WindowMonitor 1 -ShellMonitor 1 -Label 'cycle 1'))
    Expect 'monitor: a bit larger than the monitor' (@(Get-MonitorProblems -Window @{ Left = -1; Top = -1; Right = 3841; Bottom = 2161 } -Monitor $monitor -WindowMonitor 1 -ShellMonitor 1 -Label 'cycle 1'))
    Expect 'monitor: not covering' (@(Get-MonitorProblems -Window @{ Left = 0; Top = 0; Right = 1920; Bottom = 1080 } -Monitor $monitor -WindowMonitor 1 -ShellMonitor 1 -Label 'cycle 1')) 'does not cover'
    Expect 'monitor: shell elsewhere' (@(Get-MonitorProblems -Window @{ Left = 0; Top = 0; Right = 3840; Bottom = 2160 } -Monitor $monitor -WindowMonitor 1 -ShellMonitor 2 -Label 'cycle 1')) 'on monitor 1, the shell on 2'

    Expect 'other tile: untouched' (@(Get-OtherTileProblems -Entries @($toBackground, (E 'appLaunch' @{ appId = $app })) -OtherId $other))
    Expect 'other tile: changed state' (@(Get-OtherTileProblems -Entries @((E 'appStateChanged' @{ appId = $other; from = 'notRunning'; to = 'starting' })) -OtherId $other)) 'changed state [notRunning>starting]'
    Expect 'other tile: launched' (@(Get-OtherTileProblems -Entries @((E 'appLaunch' @{ appId = $other })) -OtherId $other)) 'was launched x1'

    $launch = E 'appLaunch' @{ appId = $app; pid = $rootPid } 'info' 'host'
    $attached = E 'appWindowAttached' @{ appId = $app; hwnd = $hwnd; class = 'SDL_app'; rootPid = $rootPid }
    $enabled = E 'moonlightHostEnabled' @{ apps = 2 }
    $run = @($enabled, $launch, $attached)
    Expect 'run: good' (@(Get-RunLogProblems -Entries $run -AppId $app -Allowed $allowedWarnings))
    Expect 'run: only the allowed warn' (@(Get-RunLogProblems -Entries ($run + @((E 'appIconMissing' @{} 'warn'))) -AppId $app -Allowed $allowedWarnings))
    Expect 'run: harness entry' (@(Get-RunLogProblems -Entries ($run + @((E 'devHarnessEnabled' @{} 'warn'))) -AppId $app -Allowed $allowedWarnings)) 'devHarnessEnabled x1'
    Expect 'run: no host entry' (@(Get-RunLogProblems -Entries @($launch, $attached) -AppId $app -Allowed $allowedWarnings)) 'moonlightHostEnabled x0'
    Expect 'run: a second launch' (@(Get-RunLogProblems -Entries ($run + @($launch)) -AppId $app -Allowed $allowedWarnings)) 'appLaunch entries: 2'
    Expect 'run: launch from another source' (@(Get-RunLogProblems -Entries @($enabled, (E 'appLaunch' @{ appId = $app } 'info' 'harness'), $attached) -AppId $app -Allowed $allowedWarnings)) 'from [harness]'
    Expect 'run: Qt window attached' (@(Get-RunLogProblems -Entries @($enabled, $launch, (E 'appWindowAttached' @{ appId = $app; class = 'Qt6QWindowIcon' })) -AppId $app -Allowed $allowedWarnings)) "class is 'Qt6QWindowIcon'"
    Expect 'run: window of the other tile' (@(Get-RunLogProblems -Entries @($enabled, $launch, (E 'appWindowAttached' @{ appId = $other; class = 'SDL_app' })) -AppId $app -Allowed $allowedWarnings)) "belongs to 'moonlight-other'"
    Expect 'run: two windows' (@(Get-RunLogProblems -Entries ($run + @($attached)) -AppId $app -Allowed $allowedWarnings)) 'appWindowAttached x2'
    Expect 'run: process exited' (@(Get-RunLogProblems -Entries ($run + @((E 'processExited' @{ appId = $app; cause = 'exit' }))) -AppId $app -Allowed $allowedWarnings)) 'processExited x1'
    Expect 'run: a window command failed' (@(Get-RunLogProblems -Entries ($run + @((WindowCommand 'ActivateWindow' $hwnd 'ForegroundDenied'))) -AppId $app -Allowed $allowedWarnings)) 'not completed'
    Expect 'run: a stray warn' (@(Get-RunLogProblems -Entries ($run + @((E 'boom' @{ a = 1 } 'warn'))) -AppId $app -Allowed $allowedWarnings)) 'unexpected log warn: boom'

    Expect 'audio: a session found' (@(Get-AudioSessionProblems -Entries @($muteOn, $muteOff) -RootPid $rootPid))
    Expect 'audio: never a session' (@(Get-AudioSessionProblems -Entries @($muteOn, (E 'audioRuleApplied' @{ rootPid = $rootPid; muted = $false; sessions = 0 })) -RootPid $rootPid)) 'sessions 0 every time'
    Expect 'audio: no rule' (@(Get-AudioSessionProblems -Entries @() -RootPid $rootPid)) 'no audioRuleApplied'
    Expect 'audio: n/a for the stand-in' (@(Get-AudioNotApplicableReason -UsedStandIn $true -ClientLogLines @())) 'no audio'
    Expect 'audio: n/a without a device' (@(Get-AudioNotApplicableReason -UsedStandIn $false -ClientLogLines @('x', 'SDL: Failed to open audio device: No default audio device available'))) 'Failed to open audio device'
    Expect 'audio: applicable with a device' (@(Get-AudioNotApplicableReason -UsedStandIn $false -ClientLogLines @('Starting RTSP handshake')))

    $expectedArgs = Get-ExpectedArgs -StreamHost $StandInHost -App 'Desktop'
    $standStart = [pscustomobject]@{ event = 'start'; pid = 5; args = $expectedArgs }
    $standKey = [pscustomobject]@{ event = 'key'; vk = 27 }
    $standKeys = @(1..4 | ForEach-Object { $standKey })
    Expect 'stand-in: good run' (@(Get-StandInProblems -Events (@($standStart) + $standKeys) -Cycles 4 -ExpectedArgs $expectedArgs))
    Expect 'stand-in: one key short' (@(Get-StandInProblems -Events (@($standStart) + @($standKeys[0..2])) -Cycles 4 -ExpectedArgs $expectedArgs)) 'got 3 key events, expected exactly 4'
    Expect 'stand-in: an extra key' (@(Get-StandInProblems -Events (@($standStart) + $standKeys + @($standKey)) -Cycles 4 -ExpectedArgs $expectedArgs)) 'got 5 key events'
    Expect 'stand-in: another key' (@(Get-StandInProblems -Events (@($standStart) + @($standKeys[0..2]) + @([pscustomobject]@{ event = 'key'; vk = 36 })) -Cycles 4 -ExpectedArgs $expectedArgs)) 'other than Escape: [36]'
    $standAlt = [pscustomobject]@{ event = 'key'; vk = 18 }
    Expect 'stand-in: an Alt next to the Escapes fails' (@(Get-StandInProblems -Events (@($standStart) + $standKeys + @($standAlt)) -Cycles 4 -ExpectedArgs $expectedArgs)) 'other than Escape: [18]'
    Expect 'stand-in: an Alt on every Home fails' (@(Get-StandInProblems -Events (@($standStart) + @(1..4 | ForEach-Object { $standKey; $standAlt })) -Cycles 4 -ExpectedArgs $expectedArgs)) 'other than Escape: [18, 18, 18, 18]'
    $minimizeOn = WindowCommand 'MinimizeWindow' $hwnd 'completed' '' 'minimize'
    Expect 'home unlock: handoff' (@(Get-HomeUnlockProblems -Entries @($minimizeOn, (WindowCommand 'ShowShell' 0 'completed' 'handoff')) -Hwnd $hwnd -Label 'cycle 2'))
    Expect 'home unlock: direct is allowed' (@(Get-HomeUnlockProblems -Entries @($minimizeOn, (WindowCommand 'ShowShell' 0 'completed' 'direct')) -Hwnd $hwnd -Label 'cycle 2'))
    Expect 'home unlock: attach is allowed' (@(Get-HomeUnlockProblems -Entries @($minimizeOn, (WindowCommand 'ShowShell' 0 'completed' 'attach')) -Hwnd $hwnd -Label 'cycle 2'))
    Expect 'home unlock: ShowShell alt fails' (@(Get-HomeUnlockProblems -Entries @($minimizeOn, (WindowCommand 'ShowShell' 0 'completed' 'alt')) -Hwnd $hwnd -Label 'cycle 2')) 'ShowShell unlock=alt'
    Expect 'home unlock: ShowShell without unlock fails' (@(Get-HomeUnlockProblems -Entries @($minimizeOn, (WindowCommand 'ShowShell')) -Hwnd $hwnd -Label 'cycle 2')) 'ShowShell has no unlock'
    Expect 'home unlock: minimize without activation fails' (@(Get-HomeUnlockProblems -Entries @((WindowCommand 'MinimizeWindow' $hwnd 'completed' '' 'minimizeNoActivate'), (WindowCommand 'ShowShell' 0 'completed' 'handoff')) -Hwnd $hwnd -Label 'cycle 2')) "show='minimizeNoActivate'"
    Expect 'home unlock: minimize without show fails' (@(Get-HomeUnlockProblems -Entries @((WindowCommand 'MinimizeWindow' $hwnd), (WindowCommand 'ShowShell' 0 'completed' 'handoff')) -Hwnd $hwnd -Label 'cycle 2')) "show='', expected 'minimize'"
    Expect 'home unlock: no MinimizeWindow of the stream fails' (@(Get-HomeUnlockProblems -Entries @((WindowCommand 'MinimizeWindow' 99 'completed' '' 'minimize'), (WindowCommand 'ShowShell' 0 'completed' 'handoff')) -Hwnd $hwnd -Label 'cycle 2')) 'MinimizeWindow of hwnd 0x1A2B x0'
    Expect 'home unlock: two MinimizeWindow fail' (@(Get-HomeUnlockProblems -Entries @($minimizeOn, $minimizeOn, (WindowCommand 'ShowShell' 0 'completed' 'handoff')) -Hwnd $hwnd -Label 'cycle 2')) 'x2, expected 1'
    Expect 'return unlock: direct' (@(Get-ReturnUnlockProblems -Entries @((WindowCommand 'ActivateWindow' $hwnd 'completed' 'direct')) -Hwnd $hwnd -Label 'cycle 2'))
    Expect 'return unlock: alt fails' (@(Get-ReturnUnlockProblems -Entries @((WindowCommand 'ActivateWindow' $hwnd 'completed' 'alt')) -Hwnd $hwnd -Label 'cycle 2')) 'ActivateWindow unlock=alt'
    Expect 'return unlock: an alt of another window is not this return' (@(Get-ReturnUnlockProblems -Entries @((WindowCommand 'ActivateWindow' 99 'completed' 'alt')) -Hwnd $hwnd -Label 'cycle 2'))
    Expect 'home keys: none' (@(Get-HomeKeyProblems -KeyDelta 0 -Label 'cycle 2'))
    Expect 'home keys: not measured (no stand-in)' (@(Get-HomeKeyProblems -KeyDelta -1 -Label 'cycle 2'))
    Expect 'home keys: one Alt' (@(Get-HomeKeyProblems -KeyDelta 1 -Label 'cycle 2')) 'cycle 2 Home: the stand-in got 1 key events'
    Expect 'back: an Alt next to the Escape' (@(Get-BackCycleProblems -Entries $backOk -AppId $app -Hwnd $hwnd -ForegroundHwnd $hwnd -Iconic $false -StandInKeyDelta 2 -Label 'cycle 3')) 'got 2 new key events'
    Expect 'stand-in: no start' (@(Get-StandInProblems -Events $standKeys -Cycles 4 -ExpectedArgs $expectedArgs)) 'start x0'
    Expect 'stand-in: started twice' (@(Get-StandInProblems -Events (@($standStart, $standStart) + $standKeys) -Cycles 4 -ExpectedArgs $expectedArgs)) 'start x2'
    Expect 'stand-in: other arguments' (@(Get-StandInProblems -Events (@([pscustomobject]@{ event = 'start'; pid = 5; args = @('stream', 'x') }) + $standKeys) -Cycles 4 -ExpectedArgs $expectedArgs)) 'started with [stream x]'

    Expect 'files: the same' (@(Get-RestoreProblems -Name 'apps.json' -Before 'AB' -After 'AB'))
    Expect 'files: absent before and after' (@(Get-RestoreProblems -Name 'settings.json' -Before 'absent' -After 'absent'))
    Expect 'files: changed' (@(Get-RestoreProblems -Name 'settings.json' -Before 'AB' -After 'CD')) 'settings.json differs after the run'
    Expect 'files: left behind' (@(Get-RestoreProblems -Name 'settings.json' -Before 'absent' -After 'CD')) 'differs'
    $tempFile = Join-Path ([System.IO.Path]::GetTempPath()) ('check-moonlight-return-selftest-' + [Guid]::NewGuid().ToString('N'))
    Expect 'file state: absent' (@(if ((Get-FileState -Path $tempFile) -eq 'absent') { '' } else { 'not absent' }))
    [System.IO.File]::WriteAllText($tempFile, 'x')
    Expect 'file state: a hash' (@(if ((Get-FileState -Path $tempFile) -match '^[0-9A-F]{64}$') { '' } else { 'not a hash' }))
    Remove-Item -LiteralPath $tempFile -Force
    Expect 'args: the stream arguments' (@(if ((Join-Args (Get-ExpectedArgs -StreamHost 'h' -App 'Desktop')) -eq (Join-Args @('stream', 'h', 'Desktop', '--display-mode', 'borderless', '--mute-on-focus-loss'))) { '' } else { 'differ' }))

    # AD-22: the STEP lines of Write-RunSteps for the facts of a run, read back from its output (`6>&1`) and counted by Get-StepLineProblems against $Steps.
    # -Result is step -> result, -Started the steps that began, -Why the reason of the steps that did not, -NotApplicable the reason that makes them NOT-APPLICABLE.
    function Get-RunStepLines {
        param([hashtable]$Result = @{}, [string[]]$Started = @(), [string]$Why = '', [string]$NotApplicable = '')
        $results = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
        foreach ($key in $Result.Keys) { $results[[string]$key] = [string]$Result[$key] }
        $begunSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        foreach ($id in $Started) { [void]$begunSet.Add($id) }
        $ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        return @(& { Write-RunSteps -Results $results -Begun $begunSet -Reason $Why -NotApplicableReason $NotApplicable -Ledger $ledger } 6>&1 | ForEach-Object { [string]$_ })
    }
    function Assert-StepLines {
        # -Default is the end of the line of each step (for example 'PASS'), -Tail the end of the line of the steps that differ, by step.
        param([string]$Name, [string[]]$Lines, [string]$Default, [hashtable]$Tail = @{})
        $expected = @($Steps | ForEach-Object { if ($Tail.ContainsKey($_)) { "STEP $_ $($Tail[$_])" } else { "STEP $_ $Default" } })
        $stepProblems = @(Get-StepLineProblems -Lines $Lines -Steps $Steps)
        Assert-Case $Name (($Lines -join "`n") -ceq ($expected -join "`n") -and $stepProblems.Count -eq 0) "STEP lines [$($Lines -join ' | ')], expected [$($expected -join ' | ')], problems [$($stepProblems -join ' | ')]"
    }
    function Get-FullResult {
        $all = @{}
        foreach ($id in $Steps) { $all[$id] = 'PASS' }
        return $all
    }
    Assert-StepLines 'steps: a full run' (Get-RunStepLines -Result (Get-FullResult) -Started $Steps) 'PASS'
    $failBack = Get-FullResult
    $failBack['back'] = 'FAIL'
    Assert-StepLines 'steps: a problem in one Back' (Get-RunStepLines -Result $failBack -Started $Steps) 'PASS' @{ back = 'FAIL' }
    Assert-StepLines 'steps: run aborted in a cycle' (Get-RunStepLines -Result @{ start = 'PASS'; cleanup = 'PASS'; end = 'PASS' } -Started @('start', 'home', 'ok', 'back', 'cleanup', 'end')) 'FAIL' @{
        start = 'PASS'; log = 'FAIL'; cleanup = 'PASS'; end = 'PASS' }
    Assert-StepLines 'steps: run aborted before the stream window' (Get-RunStepLines -Result @{ cleanup = 'PASS'; end = 'PASS' } -Started @('start', 'cleanup', 'end')) 'FAIL' @{
        start = 'FAIL'; cleanup = 'PASS'; end = 'PASS' }
    $failCleanup = Get-FullResult
    $failCleanup['cleanup'] = 'FAIL'
    Assert-StepLines 'steps: a problem of the cleanup' (Get-RunStepLines -Result $failCleanup -Started $Steps) 'PASS' @{ cleanup = 'FAIL' }
    $failEnd = Get-FullResult
    $failEnd['end'] = 'FAIL'
    Assert-StepLines 'steps: a problem at the end' (Get-RunStepLines -Result $failEnd -Started $Steps) 'PASS' @{ end = 'FAIL' }
    Assert-StepLines 'steps: lock' (Get-RunStepLines -Why 'lock') 'COULD-NOT-RUN lock'
    Assert-StepLines 'steps: busy' (Get-RunStepLines -Why 'busy') 'COULD-NOT-RUN busy'
    Assert-StepLines 'steps: no step began and no reason fits' (Get-RunStepLines) 'FAIL'
    Assert-StepLines 'steps: the host does not answer' (Get-RunStepLines -NotApplicable 'no-hardware:moonlight-host') 'NOT-APPLICABLE no-hardware:moonlight-host'

    # DW-258: a missing prerequisite is "could not run" (exit 2, a VERDICT line with the reason), not a throw (exit 1 reads as FAIL). Each case
    # runs this script as a child of this edition with LOCALAPPDATA, -LogsDir and -ShotsDir in a temp folder; the child stops before the lock
    # wait, so no app, client or window starts and nothing of the user's config is read or written.
    function Invoke-PreconditionChild {
        param([string[]]$Arguments)
        $ErrorActionPreference = 'Continue'
        $out = @(& (Get-Process -Id $PID).Path -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -Manual @Arguments -LogsDir (Join-Path $preTemp 'logs') -ShotsDir (Join-Path $preTemp 'shots') 2>&1 | ForEach-Object { [string]$_ })
        return [pscustomobject]@{ Code = $LASTEXITCODE; Output = $out }
    }
    function Get-CouldNotRunProblems {
        param($Child, [string]$Reason)
        if ($Child.Code -eq 2 -and @($Child.Output | Where-Object { $_ -like "VERDICT could not run: $Reason*" }).Count -eq 1) { return @() }
        return @("exit $($Child.Code), output [$($Child.Output -join ' | ')]")
    }
    # AD-22: the STEP lines of the output of a child: one line for each step in the order of $Steps, each ending in -Tail, all before the VERDICT line.
    function Get-ChildStepProblems {
        param($Child, [string]$Tail)
        $expected = @($Steps | ForEach-Object { "STEP $_ $Tail" })
        $lines = @($Child.Output | Where-Object { $_.StartsWith('STEP ', [StringComparison]::Ordinal) })
        $verdictAt = -1
        $lateStep = $false
        for ($i = 0; $i -lt $Child.Output.Count; $i++) {
            if ($Child.Output[$i].StartsWith('VERDICT ', [StringComparison]::Ordinal)) { if ($verdictAt -lt 0) { $verdictAt = $i } }
            elseif ($verdictAt -ge 0 -and $Child.Output[$i].StartsWith('STEP ', [StringComparison]::Ordinal)) { $lateStep = $true }
        }
        $stepProblems = @(Get-StepLineProblems -Lines $lines -Steps $Steps)
        if (($lines -join "`n") -ceq ($expected -join "`n") -and $stepProblems.Count -eq 0 -and $verdictAt -ge 0 -and -not $lateStep) { return @() }
        return @("exit $($Child.Code), STEP lines [$($lines -join ' | ')], expected [$($expected -join ' | ')], problems [$($stepProblems -join ' | ')], a STEP line after VERDICT $lateStep, output [$($Child.Output -join ' | ')]")
    }
    $preTemp = Join-Path ([System.IO.Path]::GetTempPath()) ('check-moonlight-return-precondition-' + [Guid]::NewGuid().ToString('N'))
    $preConfig = Join-Path $preTemp 'MediaStation\config'
    $savedLocalAppData = $env:LOCALAPPDATA
    try {
        [void](New-Item -ItemType Directory -Path $preConfig -Force)
        $env:LOCALAPPDATA = $preTemp
        $missingExe = Join-Path $preTemp 'missing\MediaStation.exe'
        $child = Invoke-PreconditionChild -Arguments @('-StandIn', '-MediaStation', $missingExe)
        Expect 'precondition: no MediaStation.exe (-StandIn)' (@(Get-CouldNotRunProblems -Child $child -Reason 'MediaStation.exe not found'))
        Expect 'steps: precondition: no MediaStation.exe (-StandIn)' (@(Get-ChildStepProblems -Child $child -Tail 'COULD-NOT-RUN no-build'))
        $noClient = Join-Path $preTemp 'no-moonlight.exe'
        [System.IO.File]::WriteAllText((Join-Path $preConfig 'settings.json'), (@{ moonlightExe = $noClient } | ConvertTo-Json))
        $child = Invoke-PreconditionChild -Arguments @('-MoonlightHost', '127.0.0.1', '-MediaStation', $missingExe)
        Expect 'precondition: no Moonlight' (@(Get-CouldNotRunProblems -Child $child -Reason 'Moonlight.exe not found'))
        Expect 'steps: precondition: no Moonlight' (@(Get-ChildStepProblems -Child $child -Tail 'NOT-APPLICABLE no-hardware:moonlight-client'))
        $client = Join-Path $preTemp 'moonlight.exe'
        [System.IO.File]::WriteAllText($client, '')
        [System.IO.File]::WriteAllText((Join-Path $preConfig 'settings.json'), (@{ moonlightExe = $client } | ConvertTo-Json))
        # The port stays bound (no Listen) for the whole case: a connect to it is refused, and no other process can take it and answer in the meantime.
        $holder = New-Object System.Net.Sockets.Socket([System.Net.Sockets.AddressFamily]::InterNetwork, [System.Net.Sockets.SocketType]::Stream, [System.Net.Sockets.ProtocolType]::Tcp)
        try {
            $holder.Bind((New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Loopback, 0)))
            $closedPort = ([System.Net.IPEndPoint]$holder.LocalEndPoint).Port
            $child = Invoke-PreconditionChild -Arguments @('-MoonlightHost', '127.0.0.1', '-SunshinePort', [string]$closedPort, '-MediaStation', $missingExe)
            Expect 'precondition: no Sunshine' (@(Get-CouldNotRunProblems -Child $child -Reason 'Sunshine not reachable'))
            Expect 'steps: precondition: no Sunshine' (@(Get-ChildStepProblems -Child $child -Tail 'NOT-APPLICABLE no-hardware:moonlight-host'))
        }
        finally {
            $holder.Close()
        }
    }
    finally {
        $env:LOCALAPPDATA = $savedLocalAppData
        Remove-Item -LiteralPath $preTemp -Recurse -Force -ErrorAction SilentlyContinue
    }

    if ($failures -gt 0) { Write-Host "FAILED: $failures case(s)"; exit 1 }
    Write-Host 'All self-test cases passed.'
    exit 0
}

# --- The live run. ---

$lockPath = Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'
Set-CheckContext -LogsDir $LogsDir -LockPath $lockPath -LockWaitMinutes $LockWaitMinutes
$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
}

if ([string]::IsNullOrWhiteSpace($ShotsDir)) {
    $ShotsDir = Join-Path $LogsDir ('moonlight-return-{0}' -f [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))
}

Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
if (-not ('MoonlightReturn.Native' -as [type])) {
    Add-Type -Namespace MoonlightReturn -Name Native -MemberDefinition @'
public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
[DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
[DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
[DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfoW(IntPtr monitor, ref MONITORINFO info);
[DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassNameW(IntPtr hWnd, System.Text.StringBuilder text, int maxCount);
[StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
[StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public uint cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }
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

$native = [MoonlightReturn.Native]
$problems = New-Object System.Collections.Generic.List[string]
$stepRecord = New-StepRecord -Problems $problems
$stepResults = $stepRecord.Results
$stepsBegun = $stepRecord.Begun

function Problem { param([string]$Message) $problems.Add($Message); Note "  PROBLEM: $Message" }
function Add-Problems { param([string[]]$Messages) foreach ($message in @($Messages)) { if (-not [string]::IsNullOrEmpty($message)) { Problem $message } } }

function Send-KeyPress {
    param([int]$VirtualKey, [bool]$Extended = $false)

    [void]$native::SendKey([uint16]$VirtualKey, $Extended, $false)
    Start-Sleep -Milliseconds 60
    [void]$native::SendKey([uint16]$VirtualKey, $Extended, $true)
}

function Set-FrontWindow {
    param([IntPtr]$Handle)

    if ($native::IsIconic($Handle)) {
        [void]$native::ShowWindow($Handle, 9)
    }

    # Alt unlock: Windows lets a process take focus right after it received an Alt press.
    $native::keybd_event(0x12, 0, 0, [UIntPtr]::Zero)
    $native::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
    return $native::SetForegroundWindow($Handle)
}

# Set-FrontWindow sends an Alt to the shell, which takes the product's right to `direct` away on the next return. A real remote does not,
# so the check calls it only when the shell is not on top, and says why.
function Set-FrontWindowIfNeeded {
    param([IntPtr]$Handle, [string]$Label)

    $top = $native::GetForegroundWindow()
    if ($top -eq $Handle) {
        Note "${Label}: shell already on top, no Set-FrontWindow"
        return $true
    }

    Note ('{0}: shell not on top (foreground 0x{1:X}, class {2}), Set-FrontWindow' -f $Label, $top.ToInt64(), (Get-WindowClass -Handle $top))
    return (Set-FrontWindow -Handle $Handle)
}

# The screenshot of a window as a 480x270 PNG (the hash is returned), or the whole window with -Full.
function Save-Shot {
    param([IntPtr]$Handle, [string]$Name, [switch]$Full)

    if ($native::IsIconic($Handle)) {
        # A minimized window has no pixels on screen (rect near -32000): the missing restore is reported by the caller.
        return 'iconic'
    }

    # Physical pixels for the rect and the capture only (-4 = per monitor v2), as in check-netflix-pause.ps1: an unaware
    # process on a 200% screen gets a logical rect and the top left quarter of the window (DW-120).
    $dpiBefore = $native::SetThreadDpiAwarenessContext([IntPtr](-4))
    try {
        $rect = New-Object MoonlightReturn.Native+RECT
        [void]$native::GetWindowRect($Handle, [ref]$rect)
        $width = [Math]::Max(1, $rect.Right - $rect.Left)
        $height = [Math]::Max(1, $rect.Bottom - $rect.Top)
        $bitmap = New-Object System.Drawing.Bitmap $width, $height
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        $graphics.CopyFromScreen($rect.Left, $rect.Top, 0, 0, $bitmap.Size)
    }
    finally { [void]$native::SetThreadDpiAwarenessContext($dpiBefore) }
    # Variable names are case-insensitive in PowerShell: the bitmap must not be called $full next to the -Full switch.
    $image = if ($Full) { $bitmap } else { New-Object System.Drawing.Bitmap $bitmap, 480, 270 }
    $path = Join-Path $ShotsDir ($Name + '.png')
    $image.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $graphics.Dispose(); $bitmap.Dispose()
    if (-not $Full) { $image.Dispose() }
    $sha = [System.Security.Cryptography.SHA1]::Create()
    return [BitConverter]::ToString($sha.ComputeHash([System.IO.File]::ReadAllBytes($path))).Replace('-', '').Substring(0, 12)
}

# The window rectangle and the rectangle of its monitor, in physical pixels (per monitor v2), and the monitor's handle.
function Get-WindowGeometry {
    param([IntPtr]$Handle)

    $dpiBefore = $native::SetThreadDpiAwarenessContext([IntPtr](-4))
    try {
        $rect = New-Object MoonlightReturn.Native+RECT
        if (-not $native::GetWindowRect($Handle, [ref]$rect)) { throw ('GetWindowRect failed for 0x{0:X}' -f $Handle.ToInt64()) }
        $monitor = $native::MonitorFromWindow($Handle, 2)
        $info = New-Object MoonlightReturn.Native+MONITORINFO
        $info.cbSize = [System.Runtime.InteropServices.Marshal]::SizeOf([type]'MoonlightReturn.Native+MONITORINFO')
        if ($monitor -eq [IntPtr]::Zero -or -not $native::GetMonitorInfoW($monitor, [ref]$info)) { throw ('no monitor of window 0x{0:X}' -f $Handle.ToInt64()) }
    }
    finally { [void]$native::SetThreadDpiAwarenessContext($dpiBefore) }
    return @{
        Window = @{ Left = $rect.Left; Top = $rect.Top; Right = $rect.Right; Bottom = $rect.Bottom }
        Monitor = @{ Left = $info.rcMonitor.Left; Top = $info.rcMonitor.Top; Right = $info.rcMonitor.Right; Bottom = $info.rcMonitor.Bottom }
        MonitorHandle = $monitor.ToInt64()
    }
}

$configDir = Join-Path $env:LOCALAPPDATA 'MediaStation\config'
$appsPath = Join-Path $configDir 'apps.json'
$backupPath = $appsPath + '.restore-bak'
$settingsPath = Join-Path $configDir 'settings.json'
$settingsBackupPath = $settingsPath + '.restore-bak'
# A backup left by an aborted run holds the real file: it is read from there now and put back after the checks of what already runs
# (a live run of another check owns its backups until then).
$realAppsPath = if (Test-Path -LiteralPath $backupPath) { $backupPath } else { $appsPath }
$hadApps = Test-Path -LiteralPath $realAppsPath

# The host and app of the tested tile: the parameters, else the first `moonlight` entry of the real apps.json.
if ($StandIn) {
    $MoonlightHost = $StandInHost
}
elseif ($hadApps -and ([string]::IsNullOrWhiteSpace($MoonlightHost) -or [string]::IsNullOrWhiteSpace($MoonlightApp))) {
    $real = @((Get-Content -LiteralPath $realAppsPath -Raw -Encoding UTF8 | ConvertFrom-Json).apps | Where-Object { $_.type -eq 'moonlight' })
    if ($real.Count -gt 0) {
        if ([string]::IsNullOrWhiteSpace($MoonlightHost)) { $MoonlightHost = [string]$real[0].host }
        # The app name of an entry belongs to its own host: another -MoonlightHost keeps the default app.
        if ([string]::IsNullOrWhiteSpace($MoonlightApp) -and [string]$real[0].host -eq $MoonlightHost) { $MoonlightApp = [string]$real[0].app }
    }
}
if ([string]::IsNullOrWhiteSpace($MoonlightApp)) { $MoonlightApp = 'Desktop' }
if ([string]::IsNullOrWhiteSpace($MoonlightHost)) { Stop-CouldNotRun -Reason 'no moonlight entry in the real apps.json and no -MoonlightHost.' -NotApplicableReason 'no-hardware:moonlight-client' }

if (-not $StandIn) {
    # The client is resolved as the product does (ticket 10.3); without it there is no stream to test.
    $MoonlightExe = Get-MoonlightClientPath -ConfigDir $configDir
    if (-not (Test-Path -LiteralPath $MoonlightExe)) { Stop-CouldNotRun -Reason "Moonlight.exe not found: $MoonlightExe" -NotApplicableReason 'no-hardware:moonlight-client' }
    if (-not (Test-TcpPort -HostName $MoonlightHost -Port $SunshinePort)) { Stop-CouldNotRun -Reason "Sunshine not reachable: ${MoonlightHost}:$SunshinePort" -NotApplicableReason 'no-hardware:moonlight-host' }
}

if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun -Reason "MediaStation.exe not found: $MediaStation - publish Release first." -StepReason 'no-build' }

# The pause measurement holds the foreground while foreground.lock is held (AGENTS.md, DW-143); the wait can be long,
# so the checks of what it may find running come after it.
$lockReason = Wait-ForegroundLock
if ($lockReason) { Stop-CouldNotRun -Reason $lockReason -StepReason 'lock' }
if (@(Get-Process -Name 'MediaStation', 'Moonlight' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun -Reason 'MediaStation or Moonlight is already running; close it and retry.' -StepReason 'busy' }

# Backups of an aborted earlier run are put back, so this run starts from, and the `$had*` flags describe, the real files.
if (Test-Path -LiteralPath $backupPath) { Move-Item -LiteralPath $backupPath -Destination $appsPath -Force }
if (Test-Path -LiteralPath $settingsBackupPath) { Move-Item -LiteralPath $settingsBackupPath -Destination $settingsPath -Force }
$hadSettings = Test-Path -LiteralPath $settingsPath

New-Item -ItemType Directory -Force -Path $ShotsDir | Out-Null
Set-CheckContext -NoteFile (Join-Path $ShotsDir 'run.log')

# The stand-in is built before any file of the product's configuration is touched.
$standInExe = ''
$standInEventsPath = ''
if ($StandIn) {
    $standInDir = Join-Path $ShotsDir 'standin'
    $standInProject = Join-Path $PSScriptRoot 'sdl-app-standin\sdl-app-standin.csproj'
    Note "building the stand-in: $standInProject -> $standInDir"
    $buildOutput = @(& dotnet build $standInProject -c Release -o $standInDir 2>&1 | ForEach-Object { [string]$_ })
    $standInExe = Join-Path $standInDir 'sdl-app-standin.exe'
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $standInExe)) {
        $buildOutput | Select-Object -Last 15 | ForEach-Object { Write-Host $_ }
        Stop-CouldNotRun -Reason 'the stand-in did not build.'
    }
    $standInEventsPath = Join-Path $standInDir 'standin-events.jsonl'
    if (Test-Path -LiteralPath $standInEventsPath) { Remove-Item -LiteralPath $standInEventsPath -Force }
}

$appId = 'moonlight-return'
$otherId = 'moonlight-other'
$tiles = @(
    [ordered]@{ type = 'moonlight'; id = $appId; category = 'video'; title = 'Return'; icon = 'return.png'; host = $MoonlightHost; app = $MoonlightApp },
    [ordered]@{ type = 'moonlight'; id = $otherId; category = 'video'; title = 'Other host'; icon = 'other.png'; host = $OtherHost; app = $MoonlightApp }
)
$filesBefore = @{ apps = (Get-FileState -Path $appsPath); settings = (Get-FileState -Path $settingsPath) }
$machine = [ordered]@{ computer = $env:COMPUTERNAME; board = (Get-CimInstance Win32_BaseBoard).Product; model = (Get-CimInstance Win32_ComputerSystem).Model
    mode = $(if ($StandIn) { 'standin' } else { 'real client' }); host = $MoonlightHost; app = $MoonlightApp; cycles = $Cycles; monitors = [System.Windows.Forms.Screen]::AllScreens.Length }
Note ('machine ' + ($machine | ConvertTo-Json -Compress))

# A pid is stopped only while it still belongs to a client of this run (a pid can be reused after an exit).
$clientNames = @('Moonlight', 'sdl-app-standin')
$app = $null
$streamWindow = [IntPtr]::Zero
$rootPid = 0
$launchPid = 0
$entries = @()
$logsBefore = @(Get-ChildItem -Path $env:TEMP -Filter 'Moonlight-*.log' | ForEach-Object Name)
try {
    Add-StepBegin -Id 'start'
    $startAt = $problems.Count
    if ($hadApps) { Copy-Item -LiteralPath $appsPath -Destination $backupPath -Force }
    [void](New-Item -ItemType Directory -Path $configDir -Force)
    Set-Content -LiteralPath $appsPath -Value (@{ apps = $tiles } | ConvertTo-Json -Depth 5) -Encoding UTF8
    if ($StandIn) {
        # moonlightExe points at the stand-in, every other setting of the real file stays.
        if ($hadSettings) { Copy-Item -LiteralPath $settingsPath -Destination $settingsBackupPath -Force }
        $settings = [ordered]@{}
        if ($hadSettings) {
            $realSettings = Get-Content -LiteralPath $settingsPath -Raw -Encoding UTF8 | ConvertFrom-Json
            foreach ($property in $realSettings.PSObject.Properties) { $settings[$property.Name] = $property.Value }
        }
        $settings['moonlightExe'] = $standInExe
        Set-Content -LiteralPath $settingsPath -Value ($settings | ConvertTo-Json -Depth 10) -Encoding UTF8
    }

    # Set on purpose: the product no longer reads it, and the run must show that (no `devHarnessEnabled`, one `moonlightHostEnabled`).
    $env:MEDIASTATION_DEV_HARNESS = '1'
    $app = Start-Process -FilePath $MediaStation -PassThru
    Note ('MediaStation pid {0}, tiles {1} -> {2}/{3} and {4} -> {5}' -f $app.Id, $appId, $MoonlightHost, $MoonlightApp, $otherId, $OtherHost)

    if (-not (Wait-For -Seconds 30 -Condition { $app.Refresh(); $app.MainWindowHandle -ne 0 })) { throw 'MediaStation window did not appear within 30s.' }
    if (-not (Wait-For -Seconds 30 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'snapshotPublished').Count -ge 1 })) { throw 'No snapshotPublished within 30s.' }

    $shell = [IntPtr]$app.MainWindowHandle
    $managed = @(Get-RunEntries -ProcessId $app.Id -Msg 'managedShell') | Select-Object -Last 1
    if ($null -ne $managed) { $shell = [IntPtr]([int64]$managed.data.hwnd) }

    Start-Sleep -Seconds 2
    [void](Set-FrontWindowIfNeeded -Handle $shell -Label 'start')
    Start-Sleep -Milliseconds 800
    Note 'injected OK (start the stream)'
    Send-KeyPress -VirtualKey 0x0D

    if (-not (Wait-For -Seconds 45 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached').Count -ge 1 })) {
        throw 'No appWindowAttached within 45s (the stream window never appeared).'
    }

    $attached = @(Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached')[0]
    $streamWindow = [IntPtr]([int64]$attached.data.hwnd)
    $rootPid = [int]$attached.data.rootPid
    $launchPid = $rootPid
    $class = Get-WindowClass -Handle $streamWindow
    Note ('appWindowAttached appId={0} hwnd=0x{1:X} class={2} rootPid={3}' -f $attached.data.appId, $streamWindow.ToInt64(), $class, $rootPid)
    if ($class -ne $StreamClass) { throw "attached window class is '$class', expected the SDL stream window '$StreamClass'; the cycles would test the wrong window" }
    if ([string]$attached.data.appId -ne $appId) { throw "the attached window belongs to '$($attached.data.appId)', expected '$appId'" }
    Start-Sleep -Seconds 4

    $hwndValue = $streamWindow.ToInt64()
    $oneMonitor = [System.Windows.Forms.Screen]::AllScreens.Length -eq 1
    if ($oneMonitor) { Note 'info: several monitors not applicable: 1 monitor; TV is in the UM760 acceptance' }
    if ($StandIn) { Note 'info: audio sessions not applicable until the end of the run: the stand-in window has no audio' }
    else { Note 'info: key arrival in the Moonlight client not applicable: the client does not log keys' }
    Add-StepFailure -Id 'start' -Since $startAt
    Save-StepResult -Id 'start'

    for ($cycle = 1; $cycle -le $Cycles; $cycle++) {
        $label = "cycle $cycle"

        # Home.
        Add-StepBegin -Id 'home'
        $homeAt = $problems.Count
        $mark = Get-Mark -App $app
        $homeKeysBefore = if ($StandIn) { @(Read-StandInEvents -Path $standInEventsPath | Where-Object { $_.event -eq 'key' }).Count } else { -1 }
        Send-KeyPress -VirtualKey 0x24 -Extended $true
        $homeDone = Wait-For -Seconds 10 -Condition {
            $since = @(Get-Since -App $app -Mark $mark)
            @(Get-WindowCommandsOf -Entries $since -Type 'MinimizeWindow').Count -gt 0 -and
            @(Get-WindowCommandsOf -Entries $since -Type 'ShowShell').Count -gt 0 -and
            $null -ne (Get-LastRule -Entries $since -RootPid $rootPid)
        }
        Start-Sleep -Seconds 2
        $iconic = $native::IsIconic($streamWindow)
        $visible = $native::IsWindowVisible($streamWindow)
        $shellTop = ($native::GetForegroundWindow() -eq $shell)
        $homeKeyDelta = if ($StandIn) { @(Read-StandInEvents -Path $standInEventsPath | Where-Object { $_.event -eq 'key' }).Count - $homeKeysBefore } else { -1 }
        $homeEntries = @(Get-Since -App $app -Mark $mark)
        $homeUnlock = (@(Get-WindowCommandsOf -Entries $homeEntries -Type 'ShowShell' | ForEach-Object { [string]$_.data.unlock }) -join ',')
        $homeShow = (@(Get-WindowCommandsOf -Entries $homeEntries -Type 'MinimizeWindow' | Where-Object { [int64]$_.data.hwnd -eq $hwndValue } | ForEach-Object { [string]$_.data.show }) -join ',')
        Note ('{0}: Home -> logged={1} IsIconic={2} IsWindowVisible={3} shellOnTop={4} show={5} unlock={6} standInKeys+{7}' -f $label, $homeDone, $iconic, $visible, $shellTop, $homeShow, $homeUnlock, $homeKeyDelta)
        Add-Problems (Get-HomeKeyProblems -KeyDelta $homeKeyDelta -Label $label)
        Add-Problems (Get-HomeUnlockProblems -Entries $homeEntries -Hwnd $hwndValue -Label $label)
        if ($cycle -eq 1) { Note ('{0}: shell shot {1}' -f $label, (Save-Shot -Handle $shell -Name 'cycle1-home' -Full)) }
        Add-Problems (Get-HomeCycleProblems -Entries @(Get-Since -App $app -Mark $mark) -AppId $appId -RootPid $rootPid -Iconic $iconic -Visible $visible -ShellTop $shellTop -Label $label)
        Add-StepFailure -Id 'home' -Since $homeAt

        # OK on the Background tile: back to the same session, not a new stream.
        Add-StepBegin -Id 'ok'
        $okAt = $problems.Count
        [void](Set-FrontWindowIfNeeded -Handle $shell -Label $label)
        Start-Sleep -Milliseconds 800
        $mark = Get-Mark -App $app
        Send-KeyPress -VirtualKey 0x0D
        $okDone = Wait-For -Seconds 10 -Condition {
            $since = @(Get-Since -App $app -Mark $mark)
            @(Get-WindowCommandsOf -Entries $since -Type 'ActivateWindow').Count -gt 0 -and
            $null -ne (Get-LastRule -Entries $since -RootPid $rootPid)
        }
        Start-Sleep -Seconds 3
        $iconic = $native::IsIconic($streamWindow)
        $foregroundHandle = $native::GetForegroundWindow().ToInt64()
        Note ('{0}: OK -> logged={1} IsIconic={2} foreground=0x{3:X} (stream 0x{4:X})' -f $label, $okDone, $iconic, $foregroundHandle, $hwndValue)
        $returnEntries = @(Get-Since -App $app -Mark $mark)
        $returnUnlock = (@(Get-WindowCommandsOf -Entries $returnEntries -Type 'ActivateWindow' | ForEach-Object { [string]$_.data.unlock }) -join ',')
        Note ('{0}: OK unlock={1}' -f $label, $returnUnlock)
        Add-Problems (Get-ReturnCycleProblems -Entries $returnEntries -AppId $appId -RootPid $rootPid -Hwnd $hwndValue -ForegroundHwnd $foregroundHandle -Iconic $iconic -Label $label)
        Add-Problems (Get-ReturnUnlockProblems -Entries $returnEntries -Hwnd $hwndValue -Label $label)
        if (-not $native::IsWindow($streamWindow)) { Problem "$label OK: stream window is gone" }
        $geometry = Get-WindowGeometry -Handle $streamWindow
        $shellGeometry = Get-WindowGeometry -Handle $shell
        Add-Problems (Get-MonitorProblems -Window $geometry.Window -Monitor $geometry.Monitor -WindowMonitor $geometry.MonitorHandle -ShellMonitor $shellGeometry.MonitorHandle -Label $label)
        if ($cycle -eq 1 -or $cycle -eq $Cycles) {
            $shotA = Save-Shot -Handle $streamWindow -Name ('cycle{0}-a' -f $cycle)
            Start-Sleep -Seconds 4
            $shotB = Save-Shot -Handle $streamWindow -Name ('cycle{0}-b' -f $cycle)
            Note ('{0}: stream shots {1} / {2} ({3})' -f $label, $shotA, $shotB, $(if ($shotA -ne $shotB) { 'differ' } else { 'same' }))
        }
        Add-StepFailure -Id 'ok' -Since $okAt

        # Back: one Escape, no Set-FrontWindow, so it goes to the stream window that is on top.
        Add-StepBegin -Id 'back'
        $backAt = $problems.Count
        $keysBefore = if ($StandIn) { @(Read-StandInEvents -Path $standInEventsPath | Where-Object { $_.event -eq 'key' }).Count } else { -1 }
        $mark = Get-Mark -App $app
        Send-KeyPress -VirtualKey $EscapeVk
        $backDone = Wait-For -Seconds 5 -Condition {
            $since = @(Get-Since -App $app -Mark $mark)
            @($since | Where-Object { $_.msg -eq 'keyInjection' }).Count -ge 1 -and @($since | Where-Object { $_.msg -eq 'backPolicyApplied' }).Count -ge 1
        }
        Start-Sleep -Seconds 1
        $iconic = $native::IsIconic($streamWindow)
        $foregroundHandle = $native::GetForegroundWindow().ToInt64()
        $keyDelta = -1
        if ($StandIn) {
            [void](Wait-For -Seconds 2 -Condition { @(Read-StandInEvents -Path $standInEventsPath | Where-Object { $_.event -eq 'key' }).Count -gt $keysBefore })
            $keyDelta = @(Read-StandInEvents -Path $standInEventsPath | Where-Object { $_.event -eq 'key' }).Count - $keysBefore
        }

        Note ('{0}: Back -> logged={1} IsIconic={2} foreground=0x{3:X} standInKeys+{4}' -f $label, $backDone, $iconic, $foregroundHandle, $keyDelta)
        Add-Problems (Get-BackCycleProblems -Entries @(Get-Since -App $app -Mark $mark) -AppId $appId -Hwnd $hwndValue -ForegroundHwnd $foregroundHandle -Iconic $iconic -StandInKeyDelta $keyDelta -Label $label)
        Add-StepFailure -Id 'back' -Since $backAt
    }
    # A cycle step ends after the last cycle: a run that stopped in a cycle never gets here, so its three steps stay FAIL.
    Save-StepResult -Id 'home'
    Save-StepResult -Id 'ok'
    Save-StepResult -Id 'back'

    # The whole run, from the log.
    Add-StepBegin -Id 'log'
    $logAt = $problems.Count
    $entries = @(Get-RunEntries -ProcessId $app.Id)
    $attachedCount = @($entries | Where-Object { $_.msg -eq 'appWindowAttached' }).Count
    $exited = @($entries | Where-Object { $_.msg -eq 'processExited' }).Count
    $badLevel = @($entries | Where-Object { $_.level -in @('warn', 'error') -and $allowedWarnings -notcontains $_.msg }).Count
    Note ('log: appWindowAttached={0} processExited={1} warnOrError={2} entries={3}' -f $attachedCount, $exited, $badLevel, $entries.Count)
    Add-Problems (Get-RunLogProblems -Entries $entries -AppId $appId -Allowed $allowedWarnings)
    Add-Problems (Get-OtherTileProblems -Entries $entries -OtherId $otherId)
    if ($StandIn) {
        Add-Problems (Get-StandInProblems -Events @(Read-StandInEvents -Path $standInEventsPath) -Cycles $Cycles -ExpectedArgs (Get-ExpectedArgs -StreamHost $MoonlightHost -App $MoonlightApp))
    }
    Add-StepFailure -Id 'log' -Since $logAt
    Save-StepResult -Id 'log'
}
catch {
    $problems.Add(('run aborted: {0}' -f $_.Exception.Message))
}
finally {
    # Step cleanup (AD-22) counts the problems of this block only.
    Add-StepBegin -Id 'cleanup'
    $cleanupAt = $problems.Count
    Invoke-RunCleanup -Actions @(
        {
            Remove-Item Env:\MEDIASTATION_DEV_HARNESS -ErrorAction SilentlyContinue
        },
        {
            # The client flushes its log when it closes: ask the stream window to close (WM_CLOSE), then stop what is left, by the pid of `appLaunch` only.
            if ($streamWindow -ne [IntPtr]::Zero -and $native::IsWindow($streamWindow)) { [void]$native::PostMessageW($streamWindow, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) }
        },
        {
            if ($launchPid -gt 0) {
                $client = Get-Process -Id $launchPid -ErrorAction SilentlyContinue | Where-Object { $clientNames -contains $_.ProcessName }
                if ($null -ne $client) {
                    [void]$client.WaitForExit(8000)
                    if (-not $client.HasExited) { Stop-Process -Id $launchPid -Force -ErrorAction SilentlyContinue }
                }
            }
        },
        {
            if ($null -ne $app) {
                [void]$app.CloseMainWindow()
                if (-not $app.WaitForExit(8000)) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
                # The pid of appLaunch also when the window never attached.
                foreach ($launched in @(Get-RunEntries -ProcessId $app.Id -Msg 'appLaunch')) {
                    $left = Get-Process -Id ([int]$launched.data.pid) -ErrorAction SilentlyContinue | Where-Object { $clientNames -contains $_.ProcessName }
                    if ($null -ne $left) { Stop-Process -Id $left.Id -Force -ErrorAction SilentlyContinue }
                }
            }
        },
        {
            # The files of the product's configuration: the copy is put back, a file that did not exist is removed again.
            if (Test-Path -LiteralPath $backupPath) { Move-Item -LiteralPath $backupPath -Destination $appsPath -Force }
            elseif (-not $hadApps -and (Test-Path -LiteralPath $appsPath)) { Remove-Item -LiteralPath $appsPath -Force }
        },
        {
            if (Test-Path -LiteralPath $settingsBackupPath) { Move-Item -LiteralPath $settingsBackupPath -Destination $settingsPath -Force }
            elseif ($StandIn -and -not $hadSettings -and (Test-Path -LiteralPath $settingsPath)) { Remove-Item -LiteralPath $settingsPath -Force }
        }
    )
    Save-StepResult -Id 'cleanup' -Since $cleanupAt
}

# The step `end` begins after `finally`, so it has a result also when the run stopped before it.
Add-StepBegin -Id 'end'
$endAt = $problems.Count
Add-Problems (Get-RestoreProblems -Name 'apps.json' -Before $filesBefore.apps -After (Get-FileState -Path $appsPath))
# settings.json is the product's own file in a real-client run, which the check never writes: only the stand-in run has to leave it as it was.
if ($StandIn) { Add-Problems (Get-RestoreProblems -Name 'settings.json' -Before $filesBefore.settings -After (Get-FileState -Path $settingsPath)) }

# Moonlight client log of this run: one connection that went through the input stream establishment and carried frames.
$clientLines = @()
if ($StandIn) {
    Note 'info: the Moonlight client log not applicable: the stand-in is not the client'
}
else {
    Start-Sleep -Seconds 2
    $clientLog = Get-ChildItem -Path $env:TEMP -Filter 'Moonlight-*.log' | Where-Object { $logsBefore -notcontains $_.Name } | Sort-Object LastWriteTime | Select-Object -Last 1
    if ($null -eq $clientLog) {
        Problem 'no Moonlight client log for this run'
    }
    else {
        $clientLines = @(Get-Content -LiteralPath $clientLog.FullName)
        $handshakes = @($clientLines | Where-Object { $_ -match 'Starting RTSP handshake' }).Count
        $inputStarts = @($clientLines | Where-Object { $_ -match 'Starting input stream\.\.\.' }).Count
        $incoming = ($clientLines | Where-Object { $_ -match 'Incoming frame rate from network: ([\d.]+) FPS' } | ForEach-Object { [double]$Matches[1] } | Select-Object -First 1)
        $rendering = ($clientLines | Where-Object { $_ -match 'Rendering frame rate: ([\d.]+) FPS' } | ForEach-Object { [double]$Matches[1] } | Select-Object -First 1)
        Note ('Moonlight log {0}: RTSP handshakes={1} input stream starts={2} incoming={3} FPS rendering={4} FPS' -f $clientLog.Name, $handshakes, $inputStarts, $incoming, $rendering)
        if ($handshakes -ne 1 -or $inputStarts -ne 1) { Problem "Moonlight connected $handshakes time(s) (input stream $inputStarts), expected one uninterrupted connection" }
        if (-not ($incoming -gt 0 -and $rendering -gt 0)) { Problem 'Moonlight log shows no incoming/rendered frames' }
    }
}

# Audio sessions of the stream's process tree: asserted unless the client had no device or the stand-in has none.
if ($rootPid -gt 0 -and $entries.Count -gt 0) {
    $audioReason = Get-AudioNotApplicableReason -UsedStandIn ([bool]$StandIn) -ClientLogLines $clientLines
    if ($audioReason.Length -gt 0) { Note "info: audio sessions not applicable: $audioReason" }
    else { Add-Problems (Get-AudioSessionProblems -Entries $entries -RootPid $rootPid) }
}
Add-StepFailure -Id 'end' -Since $endAt
Save-StepResult -Id 'end'

Write-RunSteps -Results $stepResults -Begun $stepsBegun -Ledger $stepLedger
if ($problems.Count -gt 0) {
    $problems | ForEach-Object { Write-Host "FAIL: $_" }
    Note ('FAILED: {0} problem(s); shots in {1}' -f $problems.Count, $ShotsDir)
    exit 1
}

Note ('OK: {0}/{0} cycles; shots in {1}' -f $Cycles, $ShotsDir)
exit 0
