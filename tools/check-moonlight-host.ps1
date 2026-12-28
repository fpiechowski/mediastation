<#
.SYNOPSIS
    Ticket 10.3, 10.4, 10.6, 10.7 and 10.13 check: a `moonlight` tile starts the stream through MoonlightHost, borderless, with the SDL stream window attached, and Zamknij ends it through `Moonlight.exe quit <host>` with a 30 s limit; an unreachable host or a missing client ends in `Failed` with one warn, and Zamknij leaves it in seconds; a MediaStation that goes away leaves the stream alone and the next instance adopts it (M8-M10), live on this machine.

.DESCRIPTION
    The published MediaStation runs with MEDIASTATION_DEV_HARNESS=1 for the whole run on purpose: the product no longer reads
    that variable, so every run must still log one `moonlightHostEnabled` and no `devHarnessEnabled` (AC 2). A generated
    `apps.json` has one `moonlight` tile per phase (id `moonlight-host`, the host and app of the first `moonlight` entry of the real
    `apps.json` or of -MoonlightHost/-MoonlightApp); the real file is copied and put back in `finally`. `settings.json` is copied the
    same way and only M3 writes it (`moonlightExe` pointing at a file that does not exist, every other field kept); `finally` puts it back byte for byte. The client is resolved like the product does (`Get-MoonlightClientPath`: `moonlightExe` of `settings.json`, else the default
    installation). The monitor mode (`Win32_VideoController`: resolution and refresh rate of every monitor) is recorded before the start and
    compared later; the check never changes it.

      M1  (not applicable, with the reason, when the host does not answer on -SunshinePort, or when `Moonlight.exe` is missing)
          OK on the tile. Within 45 s one `appLaunch` whose `args` are `stream <host> <app> --display-mode borderless
          --mute-on-focus-loss`, one `appWindowAttached` with `class: SDL_app`, `adopted: false` and `rootPid` equal to the `appLaunch`
          pid. The window of that `hwnd` has the class `SDL_app`, is the foreground window and has neither `WS_CAPTION` nor
          `WS_THICKFRAME`. The monitor mode 5 s after the attach equals the one before the start. Screenshot `m1-stream.png`.
          Home, long-press OK on the tile (`timing.longPressMs` of input.json + 300 ms) opens the AppMenu, Down, OK ("Zamknij"):
          `appStopped`, one `processExited {cause: stop}`, `appStateChanged` through `stopping` to `notRunning`, no Moonlight process
          is left, and the monitor mode is again the one from before. Screenshot `m1-closed.png`.
      M2  A tile whose host is `mediastation-no-such-host.invalid`: OK, and within 60 s an info `moonlightStartFailed` with `reason`
          `windowTimeout` or `exitedBeforeWindow` and `appStateChanged` `starting>failed` with `cause: CommandFailed`, less than
          `startingTimeout` (of the real `settings.json`, 30 by default) after `starting`. The two warns of the attempt (ticket 11.4, DW-175, AD-14
          "Wejscie w Failed": entering `Failed` is a warn on its own) are the loop's `commandFailed {errorCode: windowNotFound}` and its
          `appStateChanged {to: failed, cause: CommandFailed}`, and nothing else. No `appWindowAttached`, no Moonlight process, and MediaStation is alive and still
          publishes snapshots. Screenshot `m2-failed.png`. Then OK on the Failed tile opens the AppMenu, Down, OK ("Zamknij"):
          `failed>stopping>notRunning` within 10 s and no new warn.
      M3  (ticket 10.4; runs whenever the check runs, needs no reachable stream host: the tile points at the missing host; the check still needs an installed client and a moonlight entry or -MoonlightHost, else exit 2 before M1) `settings.json` with `moonlightExe` = `<evidence>\no-such-client\Moonlight.exe`,
          the tile of M1: OK, and within 5 s `starting>failed` with `cause: CommandFailed`, one info `moonlightStartFailed {reason:
          clientNotFound, programSource: given}`, `moonlightHostEnabled.programSource` null, the path in neither of them, no `appLaunch`, no Moonlight process, and two warns
          `commandFailed {errorCode: clientNotFound}` and `appStateChanged {to: failed}` (ticket 11.4, as in M2). Screenshot `m3-failed.png`. Zamknij as in M2.
      M1 (ticket 10.6): the close is `quit`. In the log of the stop: one `moonlightQuit {args: quit <host>}` and one `processExited {cause: stop}` less than 30 s later,
          `appStopped {stage: quit}`, `audioRuleApplied {rootPid, muted: false}` before `processExited`, `stopping>notRunning` with the cause `ProcessExited`; the shell is the
          foreground 2 s after Zamknij, no Moonlight process is left and the monitor mode is unchanged.
          Ticket 10.13 (DW-309): the stop is `stage: quit` in under 29.9 s without `moonlightQuitTimedOut` and on the first attempt (no repeat, `close` fails). The signal that ended it
          (`answered`: the host's answer in the log of `quit`, `windowGone`: the stream window disappeared, `rootExit`: the client ended by itself) is written, with its time, to `measurements.jsonl` and the note,
          and the client logs created since the OK are kept in the evidence folder.
      M4  (ticket 10.6; needs no stream host: the stand-in `tools/sdl-app-standin`, built to `<evidence>\standin`, is the client; `moonlightExe` in `settings.json`, the host is
          `mediastation-standin.invalid`) Home, Zamknij: `moonlightQuit` then `processExited` in under 10 s, `stage: quit`; the stand-in recorded `quit <host>` and
          `quitReceived {ignored: false}` and no `close`; `muted: false` before `processExited`; no warn; no `sdl-app-standin` process left (the `quit` instance too, which the host kills);
          `stopping>notRunning` at most 1 s after `processExited`. Screenshot `m4-closed.png` (evidence for the eye: the tile without the "Zamykanie" badge; the verdict is the log).
      M5  (stand-in mode `ignore-close` through `SDL_APP_STANDIN_MODE`) `processExited` 30-37 s after `moonlightQuit`, one `moonlightQuitTimedOut`, `stage: kill`,
          the stand-in logged `close {ignored: true}`; no warn, `notRunning` at most 1 s after `processExited`, nothing left.
      M6  (stand-in mode `quit-fails`: `quit` ends with exit code 3) the only warn is `moonlightQuitFailed {reason: exitCode, exitCode: 3}` with no other field of text;
          `processExited` 30-32 s after `moonlightQuit` with `stage: close`, then `notRunning`.
      M7  (needs the real client; an observation) `Moonlight.exe quit mediastation-no-such-host.invalid`, hidden, at most 40 s: the exit code and time (or "alive after 40 s")
          and the windows of its tree (class, no titles) after 3 s are written to `measurements.jsonl`; only a process left behind fails it.
      M8  (ticket 10.7; the stand-in, after M4-M6) A starts the tile (`appWindowAttached {adopted: false}`) and is killed with the stream on top. The stand-in lives on (its pid, its window).
          B starts: within 20 s of its first `snapshotPublished` one `appWindowAttached {adopted: true, class: SDL_app}` with the same `hwnd` and `rootPid`, `audioRuleApplied {rootPid, muted: true}`,
          `appStateChanged` to `background`, no `appLaunch`, no change to `starting`; the window is minimized and the shell is on top. Screenshot `m8-adopted.png`. OK: `foreground` within 10 s,
          `windowCommand ActivateWindow` of that `hwnd` completed, `audioRuleApplied {muted: false}`, the same `hwnd` on top, still no `appLaunch`. Screenshot `m8-returned.png`. Home, and B closes the
          ordinary way (its log has `stop`); the stand-in lives on, and C adopts it from the minimized window and returns the same way. The stand-in logs exactly one `stream` start. Home, Zamknij:
          `moonlightQuit`, `stage: quit`, one `processExited {cause: stop}` in under 10 s, no stand-in left.
      M9  (the stand-in, after M8) D starts and is killed, then the stand-in window is hidden (`SW_HIDE`). E starts: for 15 s no `appWindowAttached` and no state change of the tile, and one info
          `moonlightAdoptionSkipped {pid: hidden, reason: noStreamWindow, trigger: probe}`. OK: one more `moonlightAdoptionSkipped {trigger: start}`, one `appLaunch` with a new `pid`, one
          `appWindowAttached {adopted: false}` of that `pid`, `foreground`; the stand-in logs two `stream` starts. Screenshot `m9-new-stream.png`.
      M10 (the real client and the real settings.json, after M1; not applicable, with the reason of M1, when the host does not answer) The M8 sequence with the real stream: A starts it, is killed,
          B adopts it (`m10-adopted.png`), OK returns, Home, Zamknij is judged exactly as in M1 since ticket 10.13 (`stage: quit` under 29.9 s, no `moonlightQuitTimedOut`, the shell on top 2 s after Zamknij),
          and no Moonlight process is left.
      M11 (ticket 10.13; the stand-in in mode `linger`: after `quit` its window is destroyed and the process stays) Home, Zamknij: `processExited` less than 10 s after `moonlightQuit`, one `moonlightStreamWindowGone`,
          `appStopped {graceful: false, stage: quit}`, no `moonlightQuitTimedOut`, no warn; the stand-in logged `quitReceived {ignored: false}` and `linger` and no `close`; nothing left.
      M12 (ticket 10.13; the stand-in in mode `wait-quit`: the client ends only when `quit` has ended, and `quit` writes the host's answer to a log in %TEMP%) Home, Zamknij: `processExited` less than 10 s after `moonlightQuit`,
          one `moonlightQuitAnswered`, `appStopped {graceful: true, stage: quit}`, no `moonlightQuitTimedOut`; the stand-in logged `quitLog`, `quitReceived`, `quitEnded` and no `close`; nothing left, and the log file is removed.
      After the run `settings.json` and `apps.json` are byte for byte what they were before it (SHA-256).
    Each phase starts its own MediaStation and checks its own log run: no warn/error but `appIconMissing` (and, in M2,
    the `commandFailed` with `errorCode` `windowNotFound`; in M3 the one with `clientNotFound`). Evidence (`measurements.jsonl`, screenshots) goes to `logs\moonlight-host-evidence-<ts>`.
    Exit code 0 = PASS, 1 = FAIL, 2 = could not run (foreground.lock still held, MediaStation or Moonlight already running, no `moonlight`
    entry and no -MoonlightHost, no client). Exit 0 with M1 not applicable is a pass on M2 alone and says so.

    Before it starts anything it waits up to -LockWaitMinutes (default 240) for foreground.lock of the pause measurement.
    It never uses `taskkill`: the only close it makes is the product's own (`WM_CLOSE` to the attached window, then the host's tree kill); a Moonlight left behind by an aborted phase is closed by its window, then stopped, in `finally`.

    Steps (AD-22): `$Steps` is M1 to M12, `cleanup` (the end of the run, the `finally` block: a problem that the block adds gives this step FAIL and changes no earlier step; `config` runs after it and can fail from the same fault) and `config` (the check of the two configuration files after the run), and a live run prints one
    `STEP <id> <result> [<reason>]` line for each of them at its end (`Write-RunSteps`, after the check of the configuration files, before the blank line and `Evidence:`).
    The result of a step comes from the list of problems: FAIL when the list grew while the step ran, else PASS (`Save-StepResult`). M1 and M10 are NOT-APPLICABLE with the
    reason `no-hardware:moonlight-host` when the host does not answer. A step that began and has no result (the run stopped in it, `run aborted`, or for M4 the stand-in did not
    build) is FAIL. A step that did not begin is COULD-NOT-RUN with the reason `lock` (foreground.lock held) or `busy` (MediaStation, Moonlight or sdl-app-standin already
    running) when the run stops before M1 for one of them, and FAIL when no reason fits (no host, no Moonlight client). The coverage map has one item for each step.

.PARAMETER MoonlightHost
    The host of the M1 tile (default: `host` of the first `moonlight` entry of the real apps.json).

.PARAMETER MoonlightApp
    The app of the M1 tile (default: `app` of that entry, else `Desktop`).

.PARAMETER SunshinePort
    The port that decides whether the host answers (default 47989).

.PARAMETER SelfTest
    Runs the verdict functions on fabricated log entries and exits; starts nothing. Every case prints one `CASE PASS <case>` or `CASE FAIL <case>` line
    (`Write-CaseResult`, AD-20).

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-host.ps1
#>
param(
    [string]$MoonlightHost = '',
    [string]$MoonlightApp = '',
    [ValidateRange(1, 65535)][int]$SunshinePort = 47989,
    [string]$MediaStation = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [string]$EvidenceDir = '',
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240,
    [switch]$SelfTest,
    [switch]$Manual
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
Set-ChecksPSModulePath

$Steps = @('M1', 'M2', 'M3', 'M4', 'M5', 'M6', 'M7', 'M8', 'M9', 'M10', 'M11', 'M12', 'cleanup', 'config')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }
# The facts of the run that Write-RunSteps reads: the STEP lines printed, the result of each step that has one (PASS, FAIL or NOT-APPLICABLE), the reason code of a
# NOT-APPLICABLE step, and the steps that began.
$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)

$StreamClass = 'SDL_app'
$MissingHost = 'mediastation-no-such-host.invalid'
$WsCaption = 0x00C00000
$WsThickFrame = 0x00040000

# --- Verdicts: pure functions over log entries and measured values, run by -SelfTest. ---

function Get-ExpectedArgs {
    param([string]$StreamHost, [string]$App)
    return @('stream', $StreamHost, $App, '--display-mode', 'borderless', '--mute-on-focus-loss')
}

function Join-Args { param([object[]]$Values) return (@($Values) | ForEach-Object { [string]$_ }) -join [string][char]31 }

# AC 2: the product ignores the dev harness variable, and the Moonlight host announces itself once.
function Get-HostLogProblems {
    param([object[]]$Entries)
    $problems = @()
    $harness = @($Entries | Where-Object { $_.msg -eq 'devHarnessEnabled' })
    $enabled = @($Entries | Where-Object { $_.msg -eq 'moonlightHostEnabled' })
    if ($harness.Count -ne 0) { $problems += "devHarnessEnabled x$($harness.Count), expected 0 (MEDIASTATION_DEV_HARNESS=1 must change nothing)" }
    if ($enabled.Count -ne 1) { $problems += "moonlightHostEnabled x$($enabled.Count), expected 1" }
    return $problems
}

# AC 3, the log part: one appLaunch with the borderless arguments and one appWindowAttached of the SDL window with the launch pid as its root.
function Get-StartProblems {
    param([object[]]$Entries, [string]$StreamHost, [string]$App)
    $problems = @()
    $launch = @($Entries | Where-Object { $_.msg -eq 'appLaunch' })
    $attached = @($Entries | Where-Object { $_.msg -eq 'appWindowAttached' })
    if ($launch.Count -ne 1) { $problems += "appLaunch x$($launch.Count), expected 1" }
    elseif ((Join-Args $launch[0].data.args) -ne (Join-Args (Get-ExpectedArgs -StreamHost $StreamHost -App $App))) {
        $problems += ("appLaunch args [{0}], expected [{1}]" -f (@($launch[0].data.args) -join ' '), ((Get-ExpectedArgs -StreamHost $StreamHost -App $App) -join ' '))
    }
    if ($attached.Count -ne 1) { $problems += "appWindowAttached x$($attached.Count), expected 1" }
    else {
        if ([string]$attached[0].data.class -ne $StreamClass) { $problems += "appWindowAttached class is '$($attached[0].data.class)', expected $StreamClass" }
        if ($attached[0].data.adopted -ne $false) { $problems += "appWindowAttached adopted is '$($attached[0].data.adopted)', expected false" }
        if ($launch.Count -eq 1 -and [int]$attached[0].data.rootPid -ne [int]$launch[0].data.pid) { $problems += "appWindowAttached rootPid $($attached[0].data.rootPid) differs from the appLaunch pid $($launch[0].data.pid)" }
    }
    return $problems
}

# AC 3, the window part: a borderless window has neither a caption nor a sizing frame.
function Get-StyleProblems {
    param([int64]$Style, [string]$Class)
    $problems = @()
    if ($Class -ne $StreamClass) { $problems += "the window class is '$Class', expected $StreamClass" }
    if (($Style -band $WsCaption) -ne 0) { $problems += ('the window has WS_CAPTION (style 0x{0:X8})' -f $Style) }
    if (($Style -band $WsThickFrame) -ne 0) { $problems += ('the window has WS_THICKFRAME (style 0x{0:X8})' -f $Style) }
    return $problems
}

# The monitor mode as the text `<name> <w>x<h>@<hz>` per monitor; the same text before and after means the mode was not changed.
function Get-ModeProblems {
    param([string]$Before, [string]$After, [string]$When)
    if ([string]::IsNullOrWhiteSpace($Before)) { return @("no monitor mode was read before the start ($When)") }
    if ($Before -ne $After) { return @("the monitor mode changed ${When}: before [$Before], after [$After]") }
    return @()
}

# AC 4: Zamknij is a graceful stop with one exit, through stopping to notRunning.
function Get-CloseProblems {
    param([object[]]$Entries, [string]$AppId)
    $problems = @()
    $stopped = @($Entries | Where-Object { $_.msg -eq 'appStopped' -and $_.data.appId -eq $AppId })
    $exited = @($Entries | Where-Object { $_.msg -eq 'processExited' -and $_.data.appId -eq $AppId })
    $transitions = [string[]]@($Entries | Where-Object { $_.msg -eq 'appStateChanged' -and $_.data.appId -eq $AppId } | ForEach-Object { '{0}>{1}' -f $_.data.from, $_.data.to })
    $stoppingAt = [Array]::FindIndex($transitions, [Predicate[string]]{ param($t) $t -like '*>stopping' })
    $notRunningAt = [Array]::FindLastIndex($transitions, [Predicate[string]]{ param($t) $t -like '*>notRunning' })
    if ($stopped.Count -ne 1) { $problems += "appStopped x$($stopped.Count), expected 1" }
    if ($exited.Count -ne 1 -or $exited[0].data.cause -ne 'stop') { $problems += "processExited x$($exited.Count) cause [$(@($exited | ForEach-Object { $_.data.cause }) -join ',')], expected one {cause: stop}" }
    if ($stoppingAt -lt 0 -or $notRunningAt -le $stoppingAt) { $problems += ("appStateChanged [{0}], expected stopping and then notRunning" -f ($transitions -join ', ')) }
    return $problems
}

# Ticket 10.4: the start failed for one of -Reasons: one `moonlightStartFailed` (info, the diagnostics only; any level is accepted here, because
# the single-warn verdict below is the one that counts warnings), starting>failed, no window.
function Get-FailureProblems {
    param([object[]]$Entries, [string]$AppId, [string[]]$Reasons = @('windowTimeout', 'exitedBeforeWindow'))
    $problems = @()
    $failed = @($Entries | Where-Object { $_.msg -eq 'moonlightStartFailed' })
    $transitions = @($Entries | Where-Object { $_.msg -eq 'appStateChanged' -and $_.data.appId -eq $AppId } | ForEach-Object { '{0}>{1}' -f $_.data.from, $_.data.to })
    $attached = @($Entries | Where-Object { $_.msg -eq 'appWindowAttached' })
    if ($failed.Count -ne 1) { $problems += "moonlightStartFailed x$($failed.Count), expected 1" }
    elseif ($Reasons -notcontains [string]$failed[0].data.reason) { $problems += "moonlightStartFailed reason is '$($failed[0].data.reason)', expected $($Reasons -join ' or ')" }
    if ($transitions -notcontains 'starting>failed') { $problems += ("appStateChanged [{0}], expected starting>failed" -f ($transitions -join ', ')) }
    if ($attached.Count -ne 0) { $problems += "appWindowAttached x$($attached.Count), expected 0" }
    return $problems
}

# Ticket 10.4, changed by ticket 11.4 (DW-175, AD-14 "Wejscie w Failed"): exactly two warn or error entries (`appIconMissing` aside): the loop's
# `commandFailed` with the expected error code, and its `appStateChanged` to `failed` (a warn, `cause: CommandFailed`). The state entry is
# found by Test-FailedStateEntry (msg, level and `data.to`), never by the message name alone.
function Get-FailedStartWarnProblems {
    param([object[]]$Entries, [string]$ErrorCode)
    $bad = @($Entries | Where-Object { $_.level -in @('warn', 'error') -and $_.msg -ne 'appIconMissing' })
    if ($bad.Count -ne 2) { return @("warn/error entries x$($bad.Count) [$((@($bad | ForEach-Object { $_.msg }) -join ', '))], expected exactly 2 (commandFailed and appStateChanged to failed)") }
    $state = @($bad | Where-Object { Test-FailedStateEntry -Entry $_ })
    $others = @($bad | Where-Object { -not (Test-FailedStateEntry -Entry $_) })
    if ($state.Count -ne 1) { return @("warn/error entries [$((@($bad | ForEach-Object { $_.msg }) -join ', '))] hold $($state.Count) appStateChanged to failed on warn, expected 1") }
    if ($others[0].msg -ne 'commandFailed') { return @("the other warn/error is '$($others[0].msg)', expected commandFailed") }
    if ([string]$others[0].data.errorCode -ne $ErrorCode) { return @("commandFailed errorCode is '$($others[0].data.errorCode)', expected $ErrorCode") }
    if ($others[0].level -ne 'warn') { return @("commandFailed level is '$($others[0].level)', expected warn") }
    if ([string]$state[0].data.cause -ne 'CommandFailed') { return @("appStateChanged to failed cause is '$($state[0].data.cause)', expected CommandFailed") }
    return @()
}

function Get-EntryTime {
    param($Entry)
    if ($Entry.ts -is [DateTime]) { return [DateTimeOffset]::new([DateTime]::SpecifyKind($Entry.ts, 'Utc')) }
    return [DateTimeOffset]::Parse([string]$Entry.ts, [Globalization.CultureInfo]::InvariantCulture)
}

# Ticket 10.4: starting>failed comes from the host's CommandFailed (not TimerElapsed), less than -LimitSeconds after starting (the Starting deadline).
function Get-FailTimingProblems {
    param([object[]]$Entries, [string]$AppId, [double]$LimitSeconds)
    $changes = @($Entries | Where-Object { $_.msg -eq 'appStateChanged' -and $_.data.appId -eq $AppId })
    $starting = @($changes | Where-Object { $_.data.to -eq 'starting' }) | Select-Object -First 1
    $failed = @($changes | Where-Object { $_.data.from -eq 'starting' -and $_.data.to -eq 'failed' }) | Select-Object -First 1
    if ($null -eq $starting) { return @('no appStateChanged to starting') }
    if ($null -eq $failed) { return @('no appStateChanged starting>failed') }
    $problems = @()
    if ([string]$failed.data.cause -ne 'CommandFailed') { $problems += "starting>failed cause is '$($failed.data.cause)', expected CommandFailed" }
    $seconds = ((Get-EntryTime -Entry $failed) - (Get-EntryTime -Entry $starting)).TotalSeconds
    if ($seconds -ge $LimitSeconds) { $problems += ('starting>failed after {0:N1} s, expected under {1} s' -f $seconds, $LimitSeconds) }
    return $problems
}

# Ticket 10.4: Zamknij from Failed goes failed>stopping>notRunning within -LimitSeconds and logs no new warn or error.
function Get-CloseFromFailedProblems {
    param([object[]]$Entries, [string]$AppId, [double]$LimitSeconds = 10)
    $problems = @()
    $changes = @($Entries | Where-Object { $_.msg -eq 'appStateChanged' -and $_.data.appId -eq $AppId })
    $transitions = [string[]]@($changes | ForEach-Object { '{0}>{1}' -f $_.data.from, $_.data.to })
    $stoppingAt = [Array]::FindIndex($transitions, [Predicate[string]]{ param($t) $t -eq 'failed>stopping' })
    $notRunningAt = [Array]::FindIndex($transitions, [Predicate[string]]{ param($t) $t -eq 'stopping>notRunning' })
    if ($stoppingAt -lt 0 -or $notRunningAt -le $stoppingAt) { return @(("appStateChanged [{0}], expected failed>stopping and then stopping>notRunning" -f ($transitions -join ', '))) }
    $seconds = ((Get-EntryTime -Entry $changes[$notRunningAt]) - (Get-EntryTime -Entry $changes[$stoppingAt])).TotalSeconds
    if ($seconds -ge $LimitSeconds) { $problems += ('Zamknij took {0:N1} s, expected under {1} s' -f $seconds, $LimitSeconds) }
    $warns = @($Entries | Where-Object { $_.level -in @('warn', 'error') })
    if ($warns.Count -gt 0) { $problems += "warn/error after Zamknij: $((@($warns | ForEach-Object { $_.msg }) -join ', '))" }
    return $problems
}

# Ticket 10.4, M3: the client file is missing, so nothing was started. The host names only where the path comes from, never the path (DW-660).
function Get-NoClientProblems {
    param([object[]]$Entries, [string]$MissingPath)
    $problems = @()
    $enabled = @($Entries | Where-Object { $_.msg -eq 'moonlightHostEnabled' })
    $failed = @($Entries | Where-Object { $_.msg -eq 'moonlightStartFailed' })
    $launch = @($Entries | Where-Object { $_.msg -eq 'appLaunch' })
    if ($enabled.Count -ne 1) { $problems += "moonlightHostEnabled x$($enabled.Count), expected 1" }
    elseif ($enabled[0].data.PSObject.Properties.Name -notcontains 'programSource') { $problems += 'moonlightHostEnabled has no programSource' }
    elseif ($null -ne $enabled[0].data.programSource) { $problems += "moonlightHostEnabled programSource is '$($enabled[0].data.programSource)', expected null" }
    if ($failed.Count -eq 1 -and [string]$failed[0].data.programSource -ne 'given') { $problems += "moonlightStartFailed programSource is '$($failed[0].data.programSource)', expected 'given'" }
    # The values of the two entries, so that the check does not depend on the JSON escapes.
    $values = @(@($enabled) + @($failed) | ForEach-Object { $_.data.PSObject.Properties.Value })
    if (@($values | Where-Object { ([string]$_).IndexOf($MissingPath, [StringComparison]::OrdinalIgnoreCase) -ge 0 }).Count -gt 0) { $problems += 'the path of the client is in the log' }
    if ($launch.Count -ne 0) { $problems += "appLaunch x$($launch.Count), expected 0" }
    return $problems
}

function Get-EntryIndex {
    param([object[]]$Entries, [scriptblock]$Where)
    $all = @($Entries)
    for ($i = 0; $i -lt $all.Count; $i++) { if (& $Where $all[$i]) { return $i } }
    return -1
}

# Ticket 10.6: seconds with one decimal and a point, whatever the culture of the machine.
function Format-Seconds { param([double]$Value) return $Value.ToString('0.0', [Globalization.CultureInfo]::InvariantCulture) }

# Ticket 10.6: the seconds from one log entry to another.
function Get-SecondsBetween {
    param($From, $To)
    return ((Get-EntryTime -Entry $To) - (Get-EntryTime -Entry $From)).TotalSeconds
}

# Ticket 10.6 (AD-10, AD-5, DW-266): Zamknij of a live session is `quit <host>` with a 30 s limit. The log of the stop, from the OK on Zamknij:
# one moonlightQuit with the arguments `quit <host>`, one processExited {cause: stop} that comes -MinSeconds..-MaxSeconds after it, one appStopped
# whose `stage` is one of -Stages, -TimedOut moonlightQuitTimedOut, the unmute of the tree (audioRuleApplied {rootPid, muted: false}) before processExited,
# and stopping>notRunning with the cause ProcessExited (at most -NotRunningLagSeconds after processExited when that is not negative).
function Get-QuitStopProblems {
    param([object[]]$Entries, [string]$AppId, [string]$StreamHost, [int]$RootPid, [string[]]$Stages, [double]$MinSeconds, [double]$MaxSeconds, [int]$TimedOut, [double]$NotRunningLagSeconds = -1)
    $problems = @()
    $quit = @($Entries | Where-Object { $_.msg -eq 'moonlightQuit' -and $_.data.appId -eq $AppId })
    $exited = @($Entries | Where-Object { $_.msg -eq 'processExited' -and $_.data.appId -eq $AppId })
    $stopped = @($Entries | Where-Object { $_.msg -eq 'appStopped' -and $_.data.appId -eq $AppId })
    $timedOutEntries = @($Entries | Where-Object { $_.msg -eq 'moonlightQuitTimedOut' -and $_.data.appId -eq $AppId })
    if ($quit.Count -ne 1) { return @("moonlightQuit x$($quit.Count), expected 1") }
    if ((Join-Args $quit[0].data.args) -ne (Join-Args @('quit', $StreamHost))) { $problems += ("moonlightQuit args [{0}], expected [quit {1}]" -f (@($quit[0].data.args) -join ' '), $StreamHost) }
    if ($exited.Count -ne 1 -or [string]$exited[0].data.cause -ne 'stop') { return $problems + @("processExited x$($exited.Count) cause [$(@($exited | ForEach-Object { $_.data.cause }) -join ',')], expected one {cause: stop}") }
    $seconds = Get-SecondsBetween -From $quit[0] -To $exited[0]
    if ($seconds -lt $MinSeconds -or $seconds -gt $MaxSeconds) { $problems += ('processExited came {0} s after moonlightQuit, expected {1}..{2} s' -f (Format-Seconds $seconds), $MinSeconds, $MaxSeconds) }
    if ($stopped.Count -ne 1) { $problems += "appStopped x$($stopped.Count), expected 1" }
    elseif ($Stages -notcontains [string]$stopped[0].data.stage) { $problems += "appStopped stage is '$($stopped[0].data.stage)', expected $($Stages -join ' or ')" }
    if ($timedOutEntries.Count -ne $TimedOut) { $problems += "moonlightQuitTimedOut x$($timedOutEntries.Count), expected $TimedOut" }
    $exitAt = Get-EntryIndex -Entries $Entries -Where { param($e) $e.msg -eq 'processExited' -and $e.data.appId -eq $AppId }
    $unmuteAt = Get-EntryIndex -Entries $Entries -Where { param($e) $e.msg -eq 'audioRuleApplied' -and $e.data.muted -eq $false -and [int]$e.data.rootPid -eq $RootPid }
    if ($unmuteAt -lt 0) { $problems += "no audioRuleApplied {rootPid: $RootPid, muted: false} (the unmute of the tree before the stop)" }
    elseif ($unmuteAt -gt $exitAt) { $problems += 'audioRuleApplied {muted: false} came after processExited, expected before' }
    $notRunning = @($Entries | Where-Object { $_.msg -eq 'appStateChanged' -and $_.data.appId -eq $AppId -and $_.data.from -eq 'stopping' -and $_.data.to -eq 'notRunning' })
    if ($notRunning.Count -lt 1) { $problems += 'no appStateChanged stopping>notRunning' }
    else {
        if ([string]$notRunning[0].data.cause -ne 'ProcessExited') { $problems += "stopping>notRunning cause is '$($notRunning[0].data.cause)', expected ProcessExited" }
        if ($NotRunningLagSeconds -ge 0) {
            $lag = Get-SecondsBetween -From $exited[0] -To $notRunning[0]
            if ($lag -gt $NotRunningLagSeconds) { $problems += ('stopping>notRunning came {0} s after processExited, expected at most {1} s' -f (Format-Seconds $lag), $NotRunningLagSeconds) }
        }
    }
    return $problems
}

# Ticket 10.6, M6: the one warn of the run is moonlightQuitFailed {reason: exitCode, exitCode} with no field that carries text.
function Get-QuitFailedWarnProblems {
    param([object[]]$Entries, [int]$ExitCode)
    $bad = @($Entries | Where-Object { $_.level -in @('warn', 'error') -and $_.msg -ne 'appIconMissing' })
    if ($bad.Count -ne 1) { return @("warn/error entries x$($bad.Count) [$((@($bad | ForEach-Object { $_.msg }) -join ', '))], expected exactly 1 moonlightQuitFailed") }
    if ($bad[0].msg -ne 'moonlightQuitFailed') { return @("the one warn/error is '$($bad[0].msg)', expected moonlightQuitFailed") }
    $problems = @()
    if ($bad[0].level -ne 'warn') { $problems += "moonlightQuitFailed level is '$($bad[0].level)', expected warn" }
    if ([string]$bad[0].data.reason -ne 'exitCode') { $problems += "moonlightQuitFailed reason is '$($bad[0].data.reason)', expected exitCode" }
    if ([string]$bad[0].data.exitCode -ne [string]$ExitCode) { $problems += "moonlightQuitFailed exitCode is '$($bad[0].data.exitCode)', expected $ExitCode" }
    $names = @($bad[0].data.PSObject.Properties | ForEach-Object { $_.Name } | Sort-Object)
    if (($names -join ',') -ne 'appId,cmdId,exitCode,reason') { $problems += "moonlightQuitFailed fields [$($names -join ',')], expected appId,cmdId,exitCode,reason" }
    return $problems
}

# Ticket 10.6: the stand-in's own record of a stop. -Scenario `quit` (no mode): the quit instance ran with `quit <host>`, the window got the signal and ended
# without a close event. `ignore-close`: the signal and WM_CLOSE both arrived and were ignored. `quit-fails`: the quit instance ran, no signal came, WM_CLOSE
# closed the window.
function Get-StandInEventProblems {
    param([object[]]$Events, [string]$Scenario, [string]$StreamHost)
    $problems = @()
    $quit = @($Events | Where-Object { $_.event -eq 'quit' })
    $received = @($Events | Where-Object { $_.event -eq 'quitReceived' })
    $closes = @($Events | Where-Object { $_.event -eq 'close' })
    if ($quit.Count -ne 1) { return @("stand-in quit x$($quit.Count), expected 1") }
    if ((Join-Args $quit[0].args) -ne (Join-Args @('quit', $StreamHost))) { $problems += ("stand-in quit args [{0}], expected [quit {1}]" -f (@($quit[0].args) -join ' '), $StreamHost) }
    switch ($Scenario) {
        'quit' {
            if ($received.Count -ne 1 -or $received[0].ignored -ne $false) { $problems += "stand-in quitReceived x$($received.Count), expected one {ignored: false}" }
            if ($closes.Count -ne 0) { $problems += "stand-in close x$($closes.Count), expected 0 (the window ended on quit, not on WM_CLOSE)" }
        }
        'ignore-close' {
            if ($received.Count -ne 1 -or $received[0].ignored -ne $true) { $problems += "stand-in quitReceived x$($received.Count), expected one {ignored: true}" }
            if ($closes.Count -lt 1 -or @($closes | Where-Object { $_.ignored -ne $true }).Count -ne 0) { $problems += "stand-in close x$($closes.Count), expected at least one and all {ignored: true}" }
        }
        'quit-fails' {
            if ($received.Count -ne 0) { $problems += "stand-in quitReceived x$($received.Count), expected 0 (the failing quit sends no signal)" }
            if ($closes.Count -ne 1 -or $closes[0].ignored -ne $false) { $problems += "stand-in close x$($closes.Count), expected one {ignored: false}" }
        }
        'linger' {
            # Ticket 10.13: the window is destroyed on the signal and the process lives on (no WM_QUIT), so only the host's kill ends it.
            $lingers = @($Events | Where-Object { $_.event -eq 'linger' })
            if ($received.Count -ne 1 -or $received[0].ignored -ne $false) { $problems += "stand-in quitReceived x$($received.Count), expected one {ignored: false}" }
            if ($lingers.Count -ne 1) { $problems += "stand-in linger x$($lingers.Count), expected 1" }
            if ($closes.Count -ne 0) { $problems += "stand-in close x$($closes.Count), expected 0 (the client was not closed by WM_CLOSE: its window was already gone)" }
        }
        'wait-quit' {
            # Ticket 10.13: `quit` wrote the answer log, and the client ended only after `quit` had ended (quitEnded).
            $logs = @($Events | Where-Object { $_.event -eq 'quitLog' })
            $ended = @($Events | Where-Object { $_.event -eq 'quitEnded' })
            if ($logs.Count -ne 1) { $problems += "stand-in quitLog x$($logs.Count), expected 1" }
            if ($received.Count -ne 1 -or $received[0].ignored -ne $false) { $problems += "stand-in quitReceived x$($received.Count), expected one {ignored: false}" }
            if ($ended.Count -ne 1) { $problems += "stand-in quitEnded x$($ended.Count), expected 1" }
            if ($closes.Count -ne 0) { $problems += "stand-in close x$($closes.Count), expected 0 (the client ended with quit, not on WM_CLOSE)" }
        }
        default { $problems += "unknown stand-in scenario '$Scenario'" }
    }
    return $problems
}

# Ticket 10.13 (DW-309): the signal that ended a stop. Exactly one entry of the signal (`windowGone`: moonlightStreamWindowGone, `answered`: moonlightQuitAnswered) and the
# `graceful` of appStopped as expected (a client that had to be killed after its window went is not graceful).
function Get-QuitSignalProblems {
    param([object[]]$Entries, [string]$AppId, [ValidateSet('windowGone', 'answered')][string]$Signal, [bool]$Graceful)
    $problems = @()
    $message = if ($Signal -eq 'windowGone') { 'moonlightStreamWindowGone' } else { 'moonlightQuitAnswered' }
    $signals = @($Entries | Where-Object { $_.msg -eq $message -and $_.data.appId -eq $AppId })
    $stopped = @($Entries | Where-Object { $_.msg -eq 'appStopped' -and $_.data.appId -eq $AppId })
    if ($signals.Count -ne 1) { $problems += "$message x$($signals.Count), expected 1" }
    elseif ($signals[0].level -ne 'info') { $problems += "$message level is '$($signals[0].level)', expected info" }
    if ($stopped.Count -eq 1 -and [bool]$stopped[0].data.graceful -ne $Graceful) { $problems += "appStopped graceful is '$($stopped[0].data.graceful)', expected $Graceful" }
    return $problems
}

# Ticket 10.13: what ended a stop, as text for the note and measurements.jsonl: `answered@<ms>`, `windowGone@<ms>` (both when both happened) or `rootExit` (neither: the client ended by itself).
function Get-StopSignals {
    param([object[]]$Entries, [string]$AppId)
    $found = @()
    foreach ($pair in @(@('moonlightQuitAnswered', 'answered'), @('moonlightStreamWindowGone', 'windowGone'))) {
        $entry = @($Entries | Where-Object { $_.msg -eq $pair[0] -and $_.data.appId -eq $AppId }) | Select-Object -First 1
        if ($null -ne $entry) { $found += ('{0}@{1}' -f $pair[1], $entry.data.afterMs) }
    }
    if ($found.Count -eq 0) { return @('rootExit') }
    return $found
}

# Ticket 10.13: the client logs created from -SinceUtc on (minus one second), newest first.
function Get-ClientLogsSince {
    param([DateTime]$SinceUtc)
    return @(Get-ChildItem -Path $env:TEMP -Filter 'Moonlight-*.log' -ErrorAction SilentlyContinue | Where-Object { $_.CreationTimeUtc -ge $SinceUtc.AddSeconds(-1) } | Sort-Object LastWriteTimeUtc -Descending)
}

# Ticket 10.6, M7: a client left behind by the observation (any pid of the tree that still exists) is the only thing the observation gates.
function Get-QuitCleanupProblems {
    param([int[]]$LeftPids)
    if (@($LeftPids).Count -gt 0) { return @("the quit observation left the process(es) $(@($LeftPids) -join ', ')") }
    return @()
}

# Ticket 10.6: sdl-app-standin or Moonlight processes still alive after a scenario.
function Get-LeftoverClientProblems {
    param([string]$Phase, [object[]]$Names)
    if (@($Names).Count -gt 0) { return @("${Phase}: client process(es) left after Zamknij: $(@($Names) -join ', ')") }
    return @()
}

# Ticket 10.6: the settings.json and apps.json of the run compared with their state before it (`absent` or the SHA-256 of the bytes).
function Get-ConfigRestoreProblems {
    param([hashtable]$Before, [hashtable]$After)
    $problems = @()
    foreach ($name in @($Before.Keys | Sort-Object)) {
        if ($Before[$name] -ne $After[$name]) { $problems += "$name differs after the run: before [$($Before[$name])], after [$($After[$name])]" }
    }
    return $problems
}

# Ticket 10.7 (AD-10, AD-5): a MediaStation instance that starts while a client of the instance before it still streams takes that client over. In the log of the
# new instance (whole run): within -LimitSeconds of its first snapshotPublished exactly one appWindowAttached of the app with adopted true, class SDL_app and the
# window and root pid the old instance reported, the audio rule of the tree (audioRuleApplied {rootPid, muted: true}), the tile in background, and no appLaunch
# and no state change to starting.
function Get-AdoptionProblems {
    param([object[]]$Entries, [string]$AppId, [int64]$Hwnd, [int]$RootPid, [double]$LimitSeconds = 20)
    $problems = @()
    $firsts = @($Entries | Where-Object { $_.msg -eq 'snapshotPublished' })
    $attached = @($Entries | Where-Object { $_.msg -eq 'appWindowAttached' -and $_.data.appId -eq $AppId })
    $launches = @($Entries | Where-Object { $_.msg -eq 'appLaunch' -and $_.data.appId -eq $AppId })
    $changes = @($Entries | Where-Object { $_.msg -eq 'appStateChanged' -and $_.data.appId -eq $AppId })
    if ($firsts.Count -eq 0) { $problems += 'no snapshotPublished in the log of the new instance' }
    if ($attached.Count -ne 1) { $problems += "appWindowAttached x$($attached.Count), expected 1 (the adoption)" }
    else {
        $window = $attached[0].data
        if ($window.adopted -ne $true) { $problems += "appWindowAttached adopted is '$($window.adopted)', expected true" }
        if ([string]$window.class -ne $StreamClass) { $problems += "appWindowAttached class is '$($window.class)', expected $StreamClass" }
        if ([int64]$window.hwnd -ne $Hwnd) { $problems += "appWindowAttached hwnd is $($window.hwnd), expected $Hwnd (the window before the restart)" }
        if ([int]$window.rootPid -ne $RootPid) { $problems += "appWindowAttached rootPid is $($window.rootPid), expected $RootPid (the process before the restart)" }
        if ($firsts.Count -gt 0) {
            $seconds = Get-SecondsBetween -From $firsts[0] -To $attached[0]
            if ($seconds -gt $LimitSeconds) { $problems += ('appWindowAttached came {0} s after the first snapshotPublished, expected at most {1} s' -f (Format-Seconds $seconds), $LimitSeconds) }
        }
    }
    $muted = @($Entries | Where-Object { $_.msg -eq 'audioRuleApplied' -and $_.data.muted -eq $true -and [int]$_.data.rootPid -eq $RootPid })
    if ($muted.Count -lt 1) { $problems += "no audioRuleApplied {rootPid: $RootPid, muted: true} (the audio rule of an adopted app in the background)" }
    if (@($changes | Where-Object { $_.data.to -eq 'background' }).Count -lt 1) { $problems += ("appStateChanged [{0}], expected one to background" -f (@($changes | ForEach-Object { '{0}>{1}' -f $_.data.from, $_.data.to }) -join ', ')) }
    if (@($changes | Where-Object { $_.data.to -eq 'starting' }).Count -gt 0) { $problems += 'appStateChanged to starting, expected none (an adoption is not a start)' }
    if ($launches.Count -ne 0) { $problems += "appLaunch x$($launches.Count), expected 0 (no second stream)" }
    return $problems
}

# Ticket 10.7: OK on the adopted tile returns to the same window: foreground, ActivateWindow of the adopted hwnd completed, the tree unmuted, and still no appLaunch
# (whole run of the new instance). The 10 s limit is the caller's wait for the state.
function Get-AdoptedReturnProblems {
    param([object[]]$Entries, [string]$AppId, [int64]$Hwnd, [int]$RootPid)
    $problems = @()
    $changes = @($Entries | Where-Object { $_.msg -eq 'appStateChanged' -and $_.data.appId -eq $AppId })
    $activations = @($Entries | Where-Object { $_.msg -eq 'windowCommand' -and [string]$_.data.type -eq 'ActivateWindow' -and [int64]$_.data.hwnd -eq $Hwnd -and [string]$_.data.result -eq 'completed' })
    $unmuted = @($Entries | Where-Object { $_.msg -eq 'audioRuleApplied' -and $_.data.muted -eq $false -and [int]$_.data.rootPid -eq $RootPid })
    $launches = @($Entries | Where-Object { $_.msg -eq 'appLaunch' -and $_.data.appId -eq $AppId })
    if (@($changes | Where-Object { $_.data.to -eq 'foreground' }).Count -lt 1) { $problems += ("appStateChanged [{0}], expected one to foreground" -f (@($changes | ForEach-Object { '{0}>{1}' -f $_.data.from, $_.data.to }) -join ', ')) }
    if ($activations.Count -lt 1) { $problems += "no windowCommand ActivateWindow {hwnd: $Hwnd} completed" }
    if ($unmuted.Count -lt 1) { $problems += "no audioRuleApplied {rootPid: $RootPid, muted: false}" }
    if ($launches.Count -ne 0) { $problems += "appLaunch x$($launches.Count), expected 0 (OK returned to the adopted window)" }
    return $problems
}

# Ticket 10.7, M9, before OK: the client lives but its stream window is hidden (the session ended on the host side), so the probe leaves it: one info
# moonlightAdoptionSkipped {pid, reason: noStreamWindow, trigger: probe}, no appWindowAttached and no state change of the app.
function Get-NoWindowProbeProblems {
    param([object[]]$Entries, [string]$AppId, [int]$HiddenPid)
    $problems = @()
    $skipped = @($Entries | Where-Object { $_.msg -eq 'moonlightAdoptionSkipped' -and [string]$_.data.trigger -eq 'probe' })
    $attached = @($Entries | Where-Object { $_.msg -eq 'appWindowAttached' -and $_.data.appId -eq $AppId })
    $changes = @($Entries | Where-Object { $_.msg -eq 'appStateChanged' -and $_.data.appId -eq $AppId })
    $launches = @($Entries | Where-Object { $_.msg -eq 'appLaunch' -and $_.data.appId -eq $AppId })
    if ($skipped.Count -ne 1) { $problems += "moonlightAdoptionSkipped {trigger: probe} x$($skipped.Count), expected 1" }
    else {
        if ([int]$skipped[0].data.pid -ne $HiddenPid) { $problems += "moonlightAdoptionSkipped pid is $($skipped[0].data.pid), expected $HiddenPid (the client with the hidden window)" }
        if ([string]$skipped[0].data.reason -ne 'noStreamWindow') { $problems += "moonlightAdoptionSkipped reason is '$($skipped[0].data.reason)', expected noStreamWindow" }
        if ($skipped[0].level -ne 'info') { $problems += "moonlightAdoptionSkipped level is '$($skipped[0].level)', expected info" }
    }
    if ($attached.Count -ne 0) { $problems += "appWindowAttached x$($attached.Count) before OK, expected 0 (a client without a stream window is not adopted)" }
    if ($changes.Count -ne 0) { $problems += ("appStateChanged [{0}] before OK, expected none" -f (@($changes | ForEach-Object { '{0}>{1}' -f $_.data.from, $_.data.to }) -join ', ')) }
    if ($launches.Count -ne 0) { $problems += "appLaunch x$($launches.Count) before OK, expected 0" }
    return $problems
}

# Ticket 10.7, M9, after OK: the start found the same client without a window and started a new stream: one more moonlightAdoptionSkipped {trigger: start},
# one appLaunch whose pid is not the hidden one, one appWindowAttached {adopted: false} of that pid, and the tile in foreground.
function Get-NoWindowStartProblems {
    param([object[]]$Entries, [string]$AppId, [int]$HiddenPid)
    $problems = @()
    $skipped = @($Entries | Where-Object { $_.msg -eq 'moonlightAdoptionSkipped' -and [string]$_.data.trigger -eq 'start' })
    $launches = @($Entries | Where-Object { $_.msg -eq 'appLaunch' -and $_.data.appId -eq $AppId })
    $attached = @($Entries | Where-Object { $_.msg -eq 'appWindowAttached' -and $_.data.appId -eq $AppId })
    $changes = @($Entries | Where-Object { $_.msg -eq 'appStateChanged' -and $_.data.appId -eq $AppId })
    if ($skipped.Count -ne 1) { $problems += "moonlightAdoptionSkipped {trigger: start} x$($skipped.Count), expected 1" }
    elseif ([int]$skipped[0].data.pid -ne $HiddenPid -or [string]$skipped[0].data.reason -ne 'noStreamWindow') { $problems += "moonlightAdoptionSkipped {trigger: start} is pid $($skipped[0].data.pid) reason '$($skipped[0].data.reason)', expected pid $HiddenPid noStreamWindow" }
    if ($launches.Count -ne 1) { $problems += "appLaunch x$($launches.Count), expected 1 (a new stream)" }
    elseif ([int]$launches[0].data.pid -eq $HiddenPid) { $problems += "appLaunch pid is the hidden client $HiddenPid, expected a new process" }
    if ($attached.Count -ne 1) { $problems += "appWindowAttached x$($attached.Count), expected 1" }
    else {
        if ($attached[0].data.adopted -ne $false) { $problems += "appWindowAttached adopted is '$($attached[0].data.adopted)', expected false" }
        if ([int]$attached[0].data.rootPid -eq $HiddenPid) { $problems += "appWindowAttached rootPid is the hidden client $HiddenPid, expected the new process" }
        if ($launches.Count -eq 1 -and [int]$attached[0].data.rootPid -ne [int]$launches[0].data.pid) { $problems += "appWindowAttached rootPid $($attached[0].data.rootPid) differs from the appLaunch pid $($launches[0].data.pid)" }
    }
    if (@($changes | Where-Object { $_.data.to -eq 'foreground' }).Count -lt 1) { $problems += ("appStateChanged [{0}], expected one to foreground" -f (@($changes | ForEach-Object { '{0}>{1}' -f $_.data.from, $_.data.to }) -join ', ')) }
    return $problems
}

# Ticket 10.7: the stand-in recorded -Expected `stream` instances (the `quit` instances are not counted): an adoption starts no second one.
function Get-StandInStartProblems {
    param([object[]]$Events, [int]$Expected)
    $streams = @($Events | Where-Object { $_.event -eq 'start' -and @($_.args).Count -gt 0 -and [string]@($_.args)[0] -eq 'stream' })
    if ($streams.Count -ne $Expected) { return @("stand-in start of a stream x$($streams.Count), expected $Expected") }
    return @()
}

function Write-RunSteps {
    # AD-22: one STEP line for each step of $Steps, from the facts of the run; it prints nothing else and starts nothing, so -SelfTest runs it on artificial facts.
    # -Results: step -> PASS, FAIL or NOT-APPLICABLE. -Reasons: step -> reason code of a NOT-APPLICABLE step ('' = no reason). -Begun: the steps that began.
    # A step in -Results has that result. A step in -Begun and not in -Results is FAIL (the run stopped in it, or the stand-in did not build for M4).
    # Any other step has the result that goes with -Reason (Get-StepReasonResult: COULD-NOT-RUN for 'lock', 'busy' or 'no-build'; NOT-APPLICABLE for 'no-hardware:moonlight-client'), and FAIL when there is no -Reason.
    param(
        [System.Collections.Generic.Dictionary[string,string]]$Results = $null,
        [System.Collections.Generic.Dictionary[string,string]]$Reasons = $null,
        [System.Collections.Generic.HashSet[string]]$Begun = $null,
        [string]$Reason = '',
        [System.Collections.Generic.HashSet[string]]$Ledger = $null
    )
    $result = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    $why = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    foreach ($id in $Steps) {
        $why[$id] = ''
        if ($null -ne $Results -and $Results.ContainsKey($id)) {
            $result[$id] = $Results[$id]
            if ($result[$id] -ceq 'NOT-APPLICABLE' -and $null -ne $Reasons -and $Reasons.ContainsKey($id)) { $why[$id] = $Reasons[$id] }
        }
        elseif ($null -ne $Begun -and $Begun.Contains($id)) { $result[$id] = 'FAIL' }
        elseif ((Get-StepReasonResult -Reason $Reason).Length -gt 0) { $result[$id] = Get-StepReasonResult -Reason $Reason; $why[$id] = $Reason }
        else { $result[$id] = 'FAIL' }
    }
    Write-StepResult -Id 'M1' -Result $result['M1'] -Reason $why['M1'] -Ledger $Ledger
    Write-StepResult -Id 'M2' -Result $result['M2'] -Reason $why['M2'] -Ledger $Ledger
    Write-StepResult -Id 'M3' -Result $result['M3'] -Reason $why['M3'] -Ledger $Ledger
    Write-StepResult -Id 'M4' -Result $result['M4'] -Reason $why['M4'] -Ledger $Ledger
    Write-StepResult -Id 'M5' -Result $result['M5'] -Reason $why['M5'] -Ledger $Ledger
    Write-StepResult -Id 'M6' -Result $result['M6'] -Reason $why['M6'] -Ledger $Ledger
    Write-StepResult -Id 'M7' -Result $result['M7'] -Reason $why['M7'] -Ledger $Ledger
    Write-StepResult -Id 'M8' -Result $result['M8'] -Reason $why['M8'] -Ledger $Ledger
    Write-StepResult -Id 'M9' -Result $result['M9'] -Reason $why['M9'] -Ledger $Ledger
    Write-StepResult -Id 'M10' -Result $result['M10'] -Reason $why['M10'] -Ledger $Ledger
    Write-StepResult -Id 'M11' -Result $result['M11'] -Reason $why['M11'] -Ledger $Ledger
    Write-StepResult -Id 'M12' -Result $result['M12'] -Reason $why['M12'] -Ledger $Ledger
    Write-StepResult -Id 'cleanup' -Result $result['cleanup'] -Reason $why['cleanup'] -Ledger $Ledger
    Write-StepResult -Id 'config' -Result $result['config'] -Reason $why['config'] -Ledger $Ledger
}

function Stop-CouldNotRun {
    # Every "could not run" before M1 that has a VERDICT line ends here: the STEP lines (the result of -StepReason: COULD-NOT-RUN with 'lock', 'busy' or 'no-build', NOT-APPLICABLE with 'no-hardware:moonlight-client', else FAIL), then the VERDICT line, then exit 2.
    param([string]$Reason, [string]$StepReason = '')
    Write-RunSteps -Reason $StepReason -Ledger $stepLedger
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
        param([string]$Msg, $Data = @{}, [string]$Level = 'info')
        return [pscustomobject]@{ msg = $Msg; level = $Level; data = [pscustomobject]$Data }
    }
    $expectedArgs = Get-ExpectedArgs -StreamHost 'alder' -App 'Desktop'
    $launch = E 'appLaunch' @{ appId = 'x'; args = $expectedArgs; pid = 700 }
    $attached = E 'appWindowAttached' @{ appId = 'x'; hwnd = 5; class = 'SDL_app'; rootPid = 700; adopted = $false }
    Expect 'start: good run' (@(Get-StartProblems -Entries @($launch, $attached) -StreamHost 'alder' -App 'Desktop'))
    Expect 'start: no borderless' (@(Get-StartProblems -Entries @((E 'appLaunch' @{ args = @('stream', 'alder', 'Desktop'); pid = 700 }), $attached) -StreamHost 'alder' -App 'Desktop')) 'appLaunch args'
    Expect 'start: wrong host in the args' (@(Get-StartProblems -Entries @($launch, $attached) -StreamHost 'other' -App 'Desktop')) 'appLaunch args'
    Expect 'start: Qt window attached' (Get-StartProblems -Entries @($launch, (E 'appWindowAttached' @{ class = 'Qt6QWindowIcon'; rootPid = 700; adopted = $false })) -StreamHost 'alder' -App 'Desktop') "class is 'Qt6QWindowIcon'"
    Expect 'start: adopted' (@(Get-StartProblems -Entries @($launch, (E 'appWindowAttached' @{ class = 'SDL_app'; rootPid = 700; adopted = $true })) -StreamHost 'alder' -App 'Desktop')) 'adopted'
    Expect 'start: other root' (@(Get-StartProblems -Entries @($launch, (E 'appWindowAttached' @{ class = 'SDL_app'; rootPid = 701; adopted = $false })) -StreamHost 'alder' -App 'Desktop')) 'rootPid 701'
    Expect 'start: two launches' (@(Get-StartProblems -Entries @($launch, $launch, $attached) -StreamHost 'alder' -App 'Desktop')) 'appLaunch x2'
    Expect 'start: no window' (@(Get-StartProblems -Entries @($launch) -StreamHost 'alder' -App 'Desktop')) 'appWindowAttached x0'
    Expect 'host log: one enabled, no harness' (@(Get-HostLogProblems -Entries @((E 'moonlightHostEnabled'))))
    Expect 'host log: harness entry' (@(Get-HostLogProblems -Entries @((E 'moonlightHostEnabled'), (E 'devHarnessEnabled' @{ type = 'Moonlight' } 'warn')))) 'devHarnessEnabled x1'
    Expect 'host log: no enabled entry' (@(Get-HostLogProblems -Entries @())) 'moonlightHostEnabled x0'
    Expect 'style: borderless SDL window' (@(Get-StyleProblems -Style 0x16000000 -Class 'SDL_app'))
    Expect 'style: caption' (@(Get-StyleProblems -Style 0x16C80000 -Class 'SDL_app')) 'WS_CAPTION'
    Expect 'style: sizing frame' (@(Get-StyleProblems -Style 0x16040000 -Class 'SDL_app')) 'WS_THICKFRAME'
    Expect 'style: wrong class' (@(Get-StyleProblems -Style 0 -Class 'Qt6QWindowIcon')) 'expected SDL_app'
    Expect 'mode: equal' (@(Get-ModeProblems -Before 'a 3840x2160@60' -After 'a 3840x2160@60' -When 'during the stream'))
    Expect 'mode: changed' (@(Get-ModeProblems -Before 'a 3840x2160@60' -After 'a 1920x1080@60' -When 'during the stream')) 'changed during the stream'
    Expect 'mode: nothing read' (@(Get-ModeProblems -Before '' -After '' -When 'x')) 'no monitor mode'
    $transitions = @((E 'appStateChanged' @{ appId = 'x'; from = 'foreground'; to = 'stopping' }), (E 'appStateChanged' @{ appId = 'x'; from = 'stopping'; to = 'notRunning' }))
    $closeOk = @((E 'appStopped' @{ appId = 'x'; graceful = $true }), (E 'processExited' @{ appId = 'x'; cause = 'stop' })) + $transitions
    Expect 'close: graceful stop' (@(Get-CloseProblems -Entries $closeOk -AppId 'x'))
    Expect 'close: exit by itself' (@(Get-CloseProblems -Entries (@((E 'appStopped' @{ appId = 'x' }), (E 'processExited' @{ appId = 'x'; cause = 'exit' })) + $transitions) -AppId 'x')) 'processExited'
    Expect 'close: no stopping' (@(Get-CloseProblems -Entries @((E 'appStopped' @{ appId = 'x' }), (E 'processExited' @{ appId = 'x'; cause = 'stop' }), (E 'appStateChanged' @{ appId = 'x'; from = 'foreground'; to = 'notRunning' })) -AppId 'x')) 'stopping and then notRunning'
    $failedEntry = E 'moonlightStartFailed' @{ reason = 'windowTimeout' } 'info'
    $toFailed = E 'appStateChanged' @{ appId = 'x'; from = 'starting'; to = 'failed' } 'warn'
    Expect 'failure: window timeout' (@(Get-FailureProblems -Entries @($failedEntry, $toFailed) -AppId 'x'))
    Expect 'failure: exited before the window' (@(Get-FailureProblems -Entries @((E 'moonlightStartFailed' @{ reason = 'exitedBeforeWindow' } 'info'), $toFailed) -AppId 'x'))
    Expect 'failure: another reason' (@(Get-FailureProblems -Entries @((E 'moonlightStartFailed' @{ reason = 'clientNotFound' } 'info'), $toFailed) -AppId 'x')) 'clientNotFound'
    Expect 'failure: no client reason' (@(Get-FailureProblems -Entries @((E 'moonlightStartFailed' @{ reason = 'clientNotFound' } 'info'), $toFailed) -AppId 'x' -Reasons @('clientNotFound')))
    Expect 'failure: two host entries' (@(Get-FailureProblems -Entries @($failedEntry, $failedEntry, $toFailed) -AppId 'x')) 'moonlightStartFailed x2'
    Expect 'failure: still starting' (@(Get-FailureProblems -Entries @($failedEntry) -AppId 'x')) 'starting>failed'
    Expect 'failure: a window attached' (@(Get-FailureProblems -Entries @($failedEntry, $toFailed, (E 'appWindowAttached' @{ class = 'SDL_app' })) -AppId 'x')) 'appWindowAttached x1'
    Expect 'log: warn outside the allowed' (@(Get-UnexpectedLogProblems -Entries @((E 'boom' @{ a = 1 } 'warn'), (E 'appIconMissing' @{} 'warn')) -Allowed @('appIconMissing'))) 'unexpected log warn: boom'
    Expect 'log: only allowed warns' (@(Get-UnexpectedLogProblems -Entries @((E 'appIconMissing' @{} 'warn')) -Allowed @('appIconMissing')))
    $windowNotFound = E 'commandFailed' @{ cmdId = 4; errorCode = 'windowNotFound' } 'warn'
    Expect 'log: windowNotFound command failure allowed in M2' (@(Get-UnexpectedLogProblems -Entries @($windowNotFound) -Allowed @('appIconMissing') -AllowedCommandErrors @('windowNotFound')))
    Expect 'log: a host warn moonlightStartFailed is not allowed in M2' (@(Get-UnexpectedLogProblems -Entries @((E 'moonlightStartFailed' @{ reason = 'windowTimeout' } 'warn')) -Allowed @('appIconMissing') -AllowedCommandErrors @('windowNotFound'))) 'unexpected log warn: moonlightStartFailed'
    Expect 'log: windowNotFound command failure not allowed in M3' (@(Get-UnexpectedLogProblems -Entries @($windowNotFound) -Allowed @('appIconMissing') -AllowedCommandErrors @('clientNotFound'))) 'unexpected log warn: commandFailed'
    Expect 'log: windowNotFound command failure not allowed elsewhere' (@(Get-UnexpectedLogProblems -Entries @($windowNotFound) -Allowed @('appIconMissing'))) 'unexpected log warn: commandFailed'
    $failedState = E 'appStateChanged' @{ appId = 'x'; from = 'starting'; to = 'failed'; cause = 'CommandFailed' } 'warn'
    Expect 'log: appStateChanged to failed allowed in M2 and M3' (@(Get-UnexpectedLogProblems -Entries @($windowNotFound, $failedState) -Allowed @('appIconMissing') -AllowedCommandErrors @('windowNotFound') -AllowFailedState))
    Expect 'log: appStateChanged to failed not allowed elsewhere' (@(Get-UnexpectedLogProblems -Entries @($failedState) -Allowed @('appIconMissing'))) 'unexpected log warn: appStateChanged'
    Expect 'log: appStateChanged to background on warn is not allowed in M2' (@(Get-UnexpectedLogProblems -Entries @((E 'appStateChanged' @{ appId = 'x'; to = 'background' } 'warn')) -Allowed @('appIconMissing') -AllowedCommandErrors @('windowNotFound') -AllowFailedState)) 'unexpected log warn: appStateChanged'
    Expect 'log: another command failure in M2' (@(Get-UnexpectedLogProblems -Entries @((E 'commandFailed' @{ cmdId = 4; errorCode = 'unexpected' } 'warn')) -Allowed @('appIconMissing') -AllowedCommandErrors @('windowNotFound'))) 'unexpected log warn: commandFailed'
    $winFail = E 'commandFailed' @{ cmdId = 4; errorCode = 'windowNotFound' } 'warn'
    $noClientFail = E 'commandFailed' @{ cmdId = 4; errorCode = 'clientNotFound' } 'warn'
    $failedCmd = E 'appStateChanged' @{ appId = 'x'; from = 'starting'; to = 'failed'; cause = 'CommandFailed' } 'warn'
    Expect 'failed start warns: commandFailed and the state entry' (@(Get-FailedStartWarnProblems -Entries @($winFail, (E 'appIconMissing' @{} 'warn'), $failedEntry, $failedCmd) -ErrorCode 'windowNotFound'))
    Expect 'failed start warns: the state entry in front' (@(Get-FailedStartWarnProblems -Entries @($failedCmd, $noClientFail) -ErrorCode 'clientNotFound'))
    Expect 'failed start warns: commandFailed alone' (@(Get-FailedStartWarnProblems -Entries @($winFail, $failedEntry) -ErrorCode 'windowNotFound')) 'x1'
    Expect 'failed start warns: three warns' (@(Get-FailedStartWarnProblems -Entries @($winFail, $failedCmd, (E 'moonlightStartFailed' @{ reason = 'windowTimeout' } 'warn')) -ErrorCode 'windowNotFound')) 'x3'
    Expect 'failed start warns: the state entry to background on warn' (@(Get-FailedStartWarnProblems -Entries @($winFail, (E 'appStateChanged' @{ appId = 'x'; from = 'starting'; to = 'background'; cause = 'CommandFailed' } 'warn')) -ErrorCode 'windowNotFound')) 'hold 0 appStateChanged to failed'
    Expect 'failed start warns: two state entries to failed' (@(Get-FailedStartWarnProblems -Entries @($failedCmd, $failedCmd) -ErrorCode 'windowNotFound')) 'hold 2 appStateChanged to failed'
    Expect 'failed start warns: the state entry on info' (@(Get-FailedStartWarnProblems -Entries @($winFail, (E 'appStateChanged' @{ appId = 'x'; to = 'failed'; cause = 'CommandFailed' } 'info')) -ErrorCode 'windowNotFound')) 'x1'
    Expect 'failed start warns: none' (@(Get-FailedStartWarnProblems -Entries @($failedEntry) -ErrorCode 'windowNotFound')) 'x0'
    Expect 'failed start warns: wrong code' (@(Get-FailedStartWarnProblems -Entries @($noClientFail, $failedCmd) -ErrorCode 'windowNotFound')) "errorCode is 'clientNotFound'"
    Expect 'failed start warns: unexpected code' (@(Get-FailedStartWarnProblems -Entries @((E 'commandFailed' @{ errorCode = 'unexpected' } 'warn'), $failedCmd) -ErrorCode 'clientNotFound')) "errorCode is 'unexpected'"
    Expect 'failed start warns: another message' (@(Get-FailedStartWarnProblems -Entries @((E 'boom' @{} 'warn'), $failedCmd) -ErrorCode 'clientNotFound')) "'boom'"
    Expect 'failed start warns: the cause is not CommandFailed' (@(Get-FailedStartWarnProblems -Entries @($winFail, (E 'appStateChanged' @{ appId = 'x'; to = 'failed'; cause = 'ProcessExited' } 'warn')) -ErrorCode 'windowNotFound')) "cause is 'ProcessExited'"
    function T { param([string]$Msg, [string]$From, [string]$To, [double]$At, [string]$Cause = 'CommandFailed') $level = if ($To -ceq 'failed') { 'warn' } else { 'info' }; $e = E $Msg @{ appId = 'x'; from = $From; to = $To; cause = $Cause } $level; $e | Add-Member -NotePropertyName ts -NotePropertyValue ([DateTimeOffset]::Parse('2026-11-24T12:00:00Z').AddSeconds($At).ToString('o')) -PassThru }
    $startingAt = T 'appStateChanged' 'notRunning' 'starting' 0 'LaunchApp'
    Expect 'timing: failed in 21 s' (@(Get-FailTimingProblems -Entries @($startingAt, (T 'appStateChanged' 'starting' 'failed' 21)) -AppId 'x' -LimitSeconds 30))
    Expect 'timing: failed at the deadline by TimerElapsed' (@(Get-FailTimingProblems -Entries @($startingAt, (T 'appStateChanged' 'starting' 'failed' 30 'TimerElapsed')) -AppId 'x' -LimitSeconds 30)) 'cause is ''TimerElapsed'''
    Expect 'timing: too late' (@(Get-FailTimingProblems -Entries @($startingAt, (T 'appStateChanged' 'starting' 'failed' 31)) -AppId 'x' -LimitSeconds 30)) 'expected under 30 s'
    Expect 'timing: never failed' (@(Get-FailTimingProblems -Entries @($startingAt) -AppId 'x' -LimitSeconds 30)) 'no appStateChanged starting>failed'
    Expect 'timing: never started' (@(Get-FailTimingProblems -Entries @() -AppId 'x' -LimitSeconds 30)) 'no appStateChanged to starting'
    $stopping = T 'appStateChanged' 'failed' 'stopping' 100 'CloseApp'
    Expect 'close from failed: in 2 s' (@(Get-CloseFromFailedProblems -Entries @($stopping, (T 'appStateChanged' 'stopping' 'notRunning' 102 'ProcessExited')) -AppId 'x'))
    Expect 'close from failed: after stoppingTimeout' (@(Get-CloseFromFailedProblems -Entries @($stopping, (T 'appStateChanged' 'stopping' 'notRunning' 145 'TimerElapsed')) -AppId 'x')) 'Zamknij took 45'
    Expect 'close from failed: a warn after Zamknij' (@(Get-CloseFromFailedProblems -Entries @($stopping, (T 'appStateChanged' 'stopping' 'notRunning' 102 'ProcessExited'), (E 'boom' @{} 'warn')) -AppId 'x')) 'warn/error after Zamknij: boom'
    Expect 'close from failed: no notRunning' (@(Get-CloseFromFailedProblems -Entries @($stopping) -AppId 'x')) 'failed>stopping and then stopping>notRunning'
    Expect 'close from failed: not from failed' (@(Get-CloseFromFailedProblems -Entries @((T 'appStateChanged' 'foreground' 'stopping' 100), (T 'appStateChanged' 'stopping' 'notRunning' 102)) -AppId 'x')) 'failed>stopping'
    $enabledNull = E 'moonlightHostEnabled' @{ apps = 1; programSource = $null }
    $noClient = E 'moonlightStartFailed' @{ reason = 'clientNotFound'; programSource = 'given' }
    Expect 'no client: nothing started' (@(Get-NoClientProblems -Entries @($enabledNull, $noClient) -MissingPath 'C:\none\Moonlight.exe'))
    Expect 'no client: client resolved' (@(Get-NoClientProblems -Entries @((E 'moonlightHostEnabled' @{ programSource = 'settings' })) -MissingPath 'C:\none\Moonlight.exe')) 'programSource is'
    Expect 'no client: no programSource' (@(Get-NoClientProblems -Entries @((E 'moonlightHostEnabled' @{ apps = 1 })) -MissingPath 'C:\none\Moonlight.exe')) 'has no programSource'
    Expect 'no client: other source' (@(Get-NoClientProblems -Entries @($enabledNull, (E 'moonlightStartFailed' @{ reason = 'clientNotFound'; programSource = 'default' })) -MissingPath 'C:\none\Moonlight.exe')) 'programSource is'
    Expect 'no client: the path in the log' (@(Get-NoClientProblems -Entries @($enabledNull, (E 'moonlightStartFailed' @{ reason = 'clientNotFound'; programSource = 'given'; path = 'C:\none\Moonlight.exe' })) -MissingPath 'C:\none\Moonlight.exe')) 'is in the log'
    Expect 'no client: no moonlightHostEnabled' (@(Get-NoClientProblems -Entries @($noClient) -MissingPath 'C:\none\Moonlight.exe')) 'moonlightHostEnabled x0'
    Expect 'no client: a launch' (@(Get-NoClientProblems -Entries @($enabledNull, $launch) -MissingPath 'C:\none\Moonlight.exe')) 'appLaunch x1'
    # Ticket 10.6: the stop of a live session through `quit`.
    function S { param([string]$Msg, [double]$At, $Data = @{}, [string]$Level = 'info') $e = E $Msg $Data $Level; $e | Add-Member -NotePropertyName ts -NotePropertyValue ([DateTimeOffset]::Parse('2026-11-24T12:00:00Z').AddSeconds($At).ToString('o')) -PassThru }
    function QuitRun {
        param([double]$QuitAt = 100, [double]$ExitAfter = 2, [string]$Stage = 'quit', [double]$NotRunningAfter = 0.2, [bool]$Unmute = $true, [int]$TimedOut = 0)
        $run = @()
        if ($Unmute) { $run += S 'audioRuleApplied' ($QuitAt - 0.5) @{ rootPid = 700; muted = $false } }
        $run += S 'moonlightQuit' $QuitAt @{ appId = 'x'; cmdId = 9; host = 'h'; args = @('quit', 'h'); pid = 800 }
        for ($i = 0; $i -lt $TimedOut; $i++) { $run += S 'moonlightQuitTimedOut' ($QuitAt + 30) @{ appId = 'x'; cmdId = 9; timeoutSeconds = 30 } }
        $run += S 'appStopped' ($QuitAt + $ExitAfter) @{ appId = 'x'; cmdId = 9; graceful = $true; stage = $Stage }
        $run += S 'processExited' ($QuitAt + $ExitAfter) @{ appId = 'x'; cause = 'stop' }
        $run += S 'appStateChanged' ($QuitAt + $ExitAfter + $NotRunningAfter) @{ appId = 'x'; from = 'stopping'; to = 'notRunning'; cause = 'ProcessExited' }
        return $run
    }
    $quitArgs = @{ AppId = 'x'; StreamHost = 'h'; RootPid = 700 }
    Expect 'quit stop: M4 in 2 s' (@(Get-QuitStopProblems -Entries (QuitRun) @quitArgs -Stages @('quit') -MinSeconds 0 -MaxSeconds 10 -TimedOut 0 -NotRunningLagSeconds 1))
    Expect 'quit stop: M4 too slow' (@(Get-QuitStopProblems -Entries (QuitRun -ExitAfter 12) @quitArgs -Stages @('quit') -MinSeconds 0 -MaxSeconds 10 -TimedOut 0)) 'came 12.0 s after moonlightQuit'
    Expect 'quit stop: M1 under 30 s' (@(Get-QuitStopProblems -Entries (QuitRun -ExitAfter 8) @quitArgs -Stages @('quit', 'close') -MinSeconds 0 -MaxSeconds 29.9 -TimedOut 0))
    Expect 'quit stop: M1 stage close allowed once' (@(Get-QuitStopProblems -Entries (QuitRun -ExitAfter 31 -Stage 'close' -TimedOut 1) @quitArgs -Stages @('quit', 'close') -MinSeconds 0 -MaxSeconds 40 -TimedOut 1))
    Expect 'quit stop: M1 stage close not allowed again' (@(Get-QuitStopProblems -Entries (QuitRun -ExitAfter 8 -Stage 'close') @quitArgs -Stages @('quit') -MinSeconds 0 -MaxSeconds 29.9 -TimedOut 0)) "stage is 'close'"
    Expect 'quit stop: M5 kill after 35 s' (@(Get-QuitStopProblems -Entries (QuitRun -ExitAfter 35 -Stage 'kill' -TimedOut 1) @quitArgs -Stages @('kill') -MinSeconds 30 -MaxSeconds 37 -TimedOut 1 -NotRunningLagSeconds 1))
    Expect 'quit stop: M5 exit before the limit' (@(Get-QuitStopProblems -Entries (QuitRun -ExitAfter 5 -Stage 'kill' -TimedOut 1) @quitArgs -Stages @('kill') -MinSeconds 30 -MaxSeconds 37 -TimedOut 1)) 'expected 30..37 s'
    Expect 'quit stop: M5 no timed out entry' (@(Get-QuitStopProblems -Entries (QuitRun -ExitAfter 35 -Stage 'kill') @quitArgs -Stages @('kill') -MinSeconds 30 -MaxSeconds 37 -TimedOut 1)) 'moonlightQuitTimedOut x0'
    Expect 'quit stop: M6 close after 31 s' (@(Get-QuitStopProblems -Entries (QuitRun -ExitAfter 31 -Stage 'close' -TimedOut 1) @quitArgs -Stages @('close') -MinSeconds 30 -MaxSeconds 32 -TimedOut 1))
    Expect 'quit stop: wrong quit args' (@(Get-QuitStopProblems -Entries (@(S 'moonlightQuit' 100 @{ appId = 'x'; args = @('quit', 'other') }) + (QuitRun | Select-Object -Skip 2)) @quitArgs -Stages @('quit') -MinSeconds 0 -MaxSeconds 10 -TimedOut 0)) 'moonlightQuit args'
    Expect 'quit stop: no quit entry' (@(Get-QuitStopProblems -Entries @((S 'processExited' 100 @{ appId = 'x'; cause = 'stop' })) @quitArgs -Stages @('quit') -MinSeconds 0 -MaxSeconds 10 -TimedOut 0)) 'moonlightQuit x0'
    Expect 'quit stop: no unmute' (@(Get-QuitStopProblems -Entries (QuitRun -Unmute $false) @quitArgs -Stages @('quit') -MinSeconds 0 -MaxSeconds 10 -TimedOut 0)) 'no audioRuleApplied'
    Expect 'quit stop: unmute after the exit' (@(Get-QuitStopProblems -Entries ((QuitRun -Unmute $false) + @(S 'audioRuleApplied' 103 @{ rootPid = 700; muted = $false })) @quitArgs -Stages @('quit') -MinSeconds 0 -MaxSeconds 10 -TimedOut 0)) 'came after processExited'
    Expect 'quit stop: unmute of another tree' (@(Get-QuitStopProblems -Entries ((QuitRun -Unmute $false) + @(S 'audioRuleApplied' 99 @{ rootPid = 701; muted = $false })) @quitArgs -Stages @('quit') -MinSeconds 0 -MaxSeconds 10 -TimedOut 0)) 'no audioRuleApplied'
    Expect 'quit stop: notRunning after 5 s' (@(Get-QuitStopProblems -Entries (QuitRun -NotRunningAfter 5) @quitArgs -Stages @('quit') -MinSeconds 0 -MaxSeconds 10 -TimedOut 0 -NotRunningLagSeconds 1)) 'stopping>notRunning came 5.0 s'
    Expect 'quit stop: notRunning by the timer' (@(Get-QuitStopProblems -Entries ((QuitRun | Select-Object -SkipLast 1) + @(S 'appStateChanged' 102 @{ appId = 'x'; from = 'stopping'; to = 'notRunning'; cause = 'TimerElapsed' })) @quitArgs -Stages @('quit') -MinSeconds 0 -MaxSeconds 10 -TimedOut 0)) "cause is 'TimerElapsed'"
    Expect 'quit stop: exit by itself' (@(Get-QuitStopProblems -Entries ((QuitRun | Where-Object { $_.msg -ne 'processExited' }) + @(S 'processExited' 102 @{ appId = 'x'; cause = 'exit' })) @quitArgs -Stages @('quit') -MinSeconds 0 -MaxSeconds 10 -TimedOut 0)) 'cause [exit]'
    $quitFailed = S 'moonlightQuitFailed' 100 @{ appId = 'x'; cmdId = 9; reason = 'exitCode'; exitCode = 3 } 'warn'
    Expect 'quit failed: the one warn' (@(Get-QuitFailedWarnProblems -Entries @($quitFailed, (E 'appIconMissing' @{} 'warn')) -ExitCode 3))
    Expect 'quit failed: another exit code' (@(Get-QuitFailedWarnProblems -Entries @($quitFailed) -ExitCode 4)) "exitCode is '3'"
    Expect 'quit failed: an extra field' (@(Get-QuitFailedWarnProblems -Entries @((S 'moonlightQuitFailed' 100 @{ appId = 'x'; cmdId = 9; reason = 'exitCode'; exitCode = 3; output = 'text' } 'warn')) -ExitCode 3)) 'fields'
    Expect 'quit failed: info level' (@(Get-QuitFailedWarnProblems -Entries @((S 'moonlightQuitFailed' 100 @{ appId = 'x'; cmdId = 9; reason = 'exitCode'; exitCode = 3 } 'info')) -ExitCode 3)) 'x0'
    Expect 'quit failed: a second warn' (@(Get-QuitFailedWarnProblems -Entries @($quitFailed, (E 'processKillTimedOut' @{} 'warn')) -ExitCode 3)) 'x2'
    Expect 'quit failed: start failed reason' (@(Get-QuitFailedWarnProblems -Entries @((S 'moonlightQuitFailed' 100 @{ appId = 'x'; cmdId = 9; reason = 'startFailed' } 'warn')) -ExitCode 3)) "reason is 'startFailed'"
    function V { param([string]$Kind, $Fields = @{}) return [pscustomobject](@{ event = $Kind } + $Fields) }
    $standQuit = V 'quit' @{ pid = 9; args = @('quit', 'h') }
    Expect 'stand-in: quit received and window ended' (@(Get-StandInEventProblems -Events @((V 'start'), $standQuit, (V 'quitReceived' @{ ignored = $false })) -Scenario 'quit' -StreamHost 'h'))
    Expect 'stand-in: quit but WM_CLOSE came' (@(Get-StandInEventProblems -Events @($standQuit, (V 'quitReceived' @{ ignored = $false }), (V 'close' @{ ignored = $false })) -Scenario 'quit' -StreamHost 'h')) 'close x1'
    Expect 'stand-in: quit not received' (@(Get-StandInEventProblems -Events @($standQuit) -Scenario 'quit' -StreamHost 'h')) 'quitReceived x0'
    Expect 'stand-in: ignore-close' (@(Get-StandInEventProblems -Events @($standQuit, (V 'quitReceived' @{ ignored = $true }), (V 'close' @{ ignored = $true })) -Scenario 'ignore-close' -StreamHost 'h'))
    Expect 'stand-in: ignore-close that closed' (@(Get-StandInEventProblems -Events @($standQuit, (V 'quitReceived' @{ ignored = $true }), (V 'close' @{ ignored = $false })) -Scenario 'ignore-close' -StreamHost 'h')) 'all {ignored: true}'
    Expect 'stand-in: quit-fails closed by WM_CLOSE' (@(Get-StandInEventProblems -Events @($standQuit, (V 'close' @{ ignored = $false })) -Scenario 'quit-fails' -StreamHost 'h'))
    Expect 'stand-in: quit-fails with a signal' (@(Get-StandInEventProblems -Events @($standQuit, (V 'quitReceived' @{ ignored = $false }), (V 'close' @{ ignored = $false })) -Scenario 'quit-fails' -StreamHost 'h')) 'quitReceived x1'
    Expect 'stand-in: other host' (@(Get-StandInEventProblems -Events @((V 'quit' @{ args = @('quit', 'other') }), (V 'quitReceived' @{ ignored = $false })) -Scenario 'quit' -StreamHost 'h')) 'stand-in quit args'
    Expect 'stand-in: no quit instance' (@(Get-StandInEventProblems -Events @((V 'start')) -Scenario 'quit' -StreamHost 'h')) 'stand-in quit x0'
    # Ticket 10.13: the new stand-in scenarios, the stop signal and its note.
    $lingerEvents = @($standQuit, (V 'quitReceived' @{ ignored = $false }), (V 'linger' @{ pid = 9 }))
    Expect 'stand-in: linger' (@(Get-StandInEventProblems -Events $lingerEvents -Scenario 'linger' -StreamHost 'h'))
    Expect 'stand-in: linger without the linger event' (@(Get-StandInEventProblems -Events @($standQuit, (V 'quitReceived' @{ ignored = $false })) -Scenario 'linger' -StreamHost 'h')) 'linger x0'
    Expect 'stand-in: linger closed by WM_CLOSE' (@(Get-StandInEventProblems -Events ($lingerEvents + @(V 'close' @{ ignored = $false })) -Scenario 'linger' -StreamHost 'h')) 'close x1'
    Expect 'stand-in: linger without a signal' (@(Get-StandInEventProblems -Events @($standQuit, (V 'linger' @{ pid = 9 })) -Scenario 'linger' -StreamHost 'h')) 'quitReceived x0'
    $waitEvents = @($standQuit, (V 'quitLog' @{ path = 'C:\t\Moonlight-1-standin.log' }), (V 'quitReceived' @{ ignored = $false }), (V 'quitEnded'))
    Expect 'stand-in: wait-quit' (@(Get-StandInEventProblems -Events $waitEvents -Scenario 'wait-quit' -StreamHost 'h'))
    Expect 'stand-in: wait-quit without quitEnded' (@(Get-StandInEventProblems -Events @($waitEvents | Where-Object { $_.event -ne 'quitEnded' }) -Scenario 'wait-quit' -StreamHost 'h')) 'quitEnded x0'
    Expect 'stand-in: wait-quit without the log' (@(Get-StandInEventProblems -Events @($waitEvents | Where-Object { $_.event -ne 'quitLog' }) -Scenario 'wait-quit' -StreamHost 'h')) 'quitLog x0'
    Expect 'stand-in: wait-quit closed by WM_CLOSE' (@(Get-StandInEventProblems -Events ($waitEvents + @(V 'close' @{ ignored = $false })) -Scenario 'wait-quit' -StreamHost 'h')) 'close x1'
    $goneEntry = S 'moonlightStreamWindowGone' 101 @{ appId = 'x'; cmdId = 9; afterMs = 1100 }
    $answeredEntry = S 'moonlightQuitAnswered' 101 @{ appId = 'x'; cmdId = 9; afterMs = 1000 }
    function Stopped { param([bool]$Graceful) return S 'appStopped' 103 @{ appId = 'x'; cmdId = 9; graceful = $Graceful; stage = 'quit' } }
    Expect 'signal: windowGone, not graceful' (@(Get-QuitSignalProblems -Entries @($goneEntry, (Stopped $false)) -AppId 'x' -Signal 'windowGone' -Graceful $false))
    Expect 'signal: windowGone but graceful' (@(Get-QuitSignalProblems -Entries @($goneEntry, (Stopped $true)) -AppId 'x' -Signal 'windowGone' -Graceful $false)) 'graceful is'
    Expect 'signal: windowGone missing' (@(Get-QuitSignalProblems -Entries @((Stopped $false)) -AppId 'x' -Signal 'windowGone' -Graceful $false)) 'moonlightStreamWindowGone x0'
    Expect 'signal: windowGone twice' (@(Get-QuitSignalProblems -Entries @($goneEntry, $goneEntry, (Stopped $false)) -AppId 'x' -Signal 'windowGone' -Graceful $false)) 'x2'
    Expect 'signal: answered, graceful' (@(Get-QuitSignalProblems -Entries @($answeredEntry, (Stopped $true)) -AppId 'x' -Signal 'answered' -Graceful $true))
    Expect 'signal: answered of another app' (@(Get-QuitSignalProblems -Entries @((S 'moonlightQuitAnswered' 101 @{ appId = 'y'; afterMs = 1000 }), (Stopped $true)) -AppId 'x' -Signal 'answered' -Graceful $true)) 'moonlightQuitAnswered x0'
    Expect 'signal: a warn level' (@(Get-QuitSignalProblems -Entries @((S 'moonlightQuitAnswered' 101 @{ appId = 'x'; afterMs = 1000 } 'warn'), (Stopped $true)) -AppId 'x' -Signal 'answered' -Graceful $true)) 'level is'
    Expect 'stop signals: answered' (@(Get-StopSignals -Entries @($answeredEntry) -AppId 'x') -join ',') 'answered@1000'
    Expect 'stop signals: both' (@(Get-StopSignals -Entries @($goneEntry, $answeredEntry) -AppId 'x') -join ',') 'answered@1000,windowGone@1100'
    Expect 'stop signals: root exit' (@(Get-StopSignals -Entries @((Stopped $true)) -AppId 'x') -join ',') 'rootExit'
    Expect 'quit cleanup: nothing left' (@(Get-QuitCleanupProblems -LeftPids @()))
    Expect 'quit cleanup: a pid left' (@(Get-QuitCleanupProblems -LeftPids @(4242))) '4242'
    Expect 'leftover: none' (@(Get-LeftoverClientProblems -Phase 'M4' -Names @()))
    Expect 'leftover: a quit instance' (@(Get-LeftoverClientProblems -Phase 'M4' -Names @('sdl-app-standin'))) 'sdl-app-standin'
    Expect 'config: unchanged' (@(Get-ConfigRestoreProblems -Before @{ 'settings.json' = 'AA'; 'apps.json' = 'absent' } -After @{ 'settings.json' = 'AA'; 'apps.json' = 'absent' }))
    Expect 'config: settings changed' (@(Get-ConfigRestoreProblems -Before @{ 'settings.json' = 'AA'; 'apps.json' = 'BB' } -After @{ 'settings.json' = 'CC'; 'apps.json' = 'BB' })) 'settings.json differs'
    Expect 'config: apps left behind' (@(Get-ConfigRestoreProblems -Before @{ 'settings.json' = 'AA'; 'apps.json' = 'absent' } -After @{ 'settings.json' = 'AA'; 'apps.json' = 'BB' })) 'apps.json differs'
    # Ticket 10.7: adoption after a restart.
    $adoptLog = @(
        (S 'snapshotPublished' 0 @{ rev = 1 }),
        (S 'appWindowAttached' 1.5 @{ appId = 'x'; hwnd = 4660; class = 'SDL_app'; rootPid = 700; adopted = $true }),
        (S 'audioRuleApplied' 1.6 @{ rootPid = 700; muted = $true; sessions = 1 }),
        (S 'appStateChanged' 1.7 @{ appId = 'x'; from = 'notRunning'; to = 'background'; cause = 'AppWindowAttached' }))
    $adoptArgs = @{ AppId = 'x'; Hwnd = 4660; RootPid = 700 }
    Expect 'adoption: good run' (@(Get-AdoptionProblems -Entries $adoptLog @adoptArgs))
    Expect 'adoption: not flagged adopted' (@(Get-AdoptionProblems -Entries (@($adoptLog[0], (S 'appWindowAttached' 1.5 @{ appId = 'x'; hwnd = 4660; class = 'SDL_app'; rootPid = 700; adopted = $false })) + @($adoptLog | Select-Object -Skip 2)) @adoptArgs)) 'adopted is'
    Expect 'adoption: another window' (@(Get-AdoptionProblems -Entries (@($adoptLog[0], (S 'appWindowAttached' 1.5 @{ appId = 'x'; hwnd = 99; class = 'SDL_app'; rootPid = 700; adopted = $true })) + @($adoptLog | Select-Object -Skip 2)) @adoptArgs)) 'hwnd is 99'
    Expect 'adoption: another process' (@(Get-AdoptionProblems -Entries (@($adoptLog[0], (S 'appWindowAttached' 1.5 @{ appId = 'x'; hwnd = 4660; class = 'SDL_app'; rootPid = 701; adopted = $true })) + @($adoptLog | Select-Object -Skip 2)) @adoptArgs)) 'rootPid is 701'
    Expect 'adoption: the Qt window class' (@(Get-AdoptionProblems -Entries (@($adoptLog[0], (S 'appWindowAttached' 1.5 @{ appId = 'x'; hwnd = 4660; class = 'Qt6QWindowIcon'; rootPid = 700; adopted = $true })) + @($adoptLog | Select-Object -Skip 2)) @adoptArgs)) 'class is'
    Expect 'adoption: after 25 s' (@(Get-AdoptionProblems -Entries (@($adoptLog[0], (S 'appWindowAttached' 25 @{ appId = 'x'; hwnd = 4660; class = 'SDL_app'; rootPid = 700; adopted = $true })) + @($adoptLog | Select-Object -Skip 2)) @adoptArgs)) 'came 25.0 s after'
    Expect 'adoption: no attach' (@(Get-AdoptionProblems -Entries @($adoptLog[0], $adoptLog[2], $adoptLog[3]) @adoptArgs)) 'appWindowAttached x0'
    Expect 'adoption: attached twice' (@(Get-AdoptionProblems -Entries (@($adoptLog) + @($adoptLog[1])) @adoptArgs)) 'appWindowAttached x2'
    Expect 'adoption: no mute' (@(Get-AdoptionProblems -Entries @($adoptLog[0], $adoptLog[1], $adoptLog[3]) @adoptArgs)) 'muted: true'
    Expect 'adoption: mute of another tree' (@(Get-AdoptionProblems -Entries @($adoptLog[0], $adoptLog[1], (S 'audioRuleApplied' 1.6 @{ rootPid = 701; muted = $true }), $adoptLog[3]) @adoptArgs)) 'muted: true'
    Expect 'adoption: not in the background' (@(Get-AdoptionProblems -Entries @($adoptLog[0], $adoptLog[1], $adoptLog[2], (S 'appStateChanged' 1.7 @{ appId = 'x'; from = 'notRunning'; to = 'foreground' })) @adoptArgs)) 'to background'
    Expect 'adoption: went through starting' (@(Get-AdoptionProblems -Entries (@($adoptLog) + @(S 'appStateChanged' 1.2 @{ appId = 'x'; from = 'notRunning'; to = 'starting' })) @adoptArgs)) 'to starting'
    Expect 'adoption: a second stream' (@(Get-AdoptionProblems -Entries (@($adoptLog) + @(S 'appLaunch' 1.1 @{ appId = 'x'; pid = 800 })) @adoptArgs)) 'appLaunch x1'
    Expect 'adoption: no snapshot' (@(Get-AdoptionProblems -Entries @($adoptLog | Select-Object -Skip 1) @adoptArgs)) 'no snapshotPublished'
    $returnLog = @($adoptLog) + @(
        (S 'windowCommand' 30 @{ type = 'ActivateWindow'; cmdId = 12; hwnd = 4660; result = 'completed' }),
        (S 'audioRuleApplied' 30.1 @{ rootPid = 700; muted = $false; sessions = 1 }),
        (S 'appStateChanged' 30.2 @{ appId = 'x'; from = 'background'; to = 'foreground'; cause = 'LaunchApp' }))
    Expect 'return: good run' (@(Get-AdoptedReturnProblems -Entries $returnLog @adoptArgs))
    Expect 'return: no activation' (@(Get-AdoptedReturnProblems -Entries @($returnLog | Where-Object { $_.msg -ne 'windowCommand' }) @adoptArgs)) 'ActivateWindow {hwnd: 4660}'
    Expect 'return: activation of another window' (@(Get-AdoptedReturnProblems -Entries (@($returnLog | Where-Object { $_.msg -ne 'windowCommand' }) + @(S 'windowCommand' 30 @{ type = 'ActivateWindow'; hwnd = 5; result = 'completed' })) @adoptArgs)) 'ActivateWindow {hwnd: 4660}'
    Expect 'return: activation failed' (@(Get-AdoptedReturnProblems -Entries (@($returnLog | Where-Object { $_.msg -ne 'windowCommand' }) + @(S 'windowCommand' 30 @{ type = 'ActivateWindow'; hwnd = 4660; result = 'WindowNotFound' } 'warn')) @adoptArgs)) 'ActivateWindow {hwnd: 4660}'
    Expect 'return: no unmute' (@(Get-AdoptedReturnProblems -Entries @($returnLog | Where-Object { -not ($_.msg -eq 'audioRuleApplied' -and $_.data.muted -eq $false) }) @adoptArgs)) 'muted: false'
    Expect 'return: still background' (@(Get-AdoptedReturnProblems -Entries @($returnLog | Where-Object { -not ($_.msg -eq 'appStateChanged' -and $_.data.to -eq 'foreground') }) @adoptArgs)) 'to foreground'
    Expect 'return: a new stream' (@(Get-AdoptedReturnProblems -Entries (@($returnLog) + @(S 'appLaunch' 31 @{ appId = 'x'; pid = 800 })) @adoptArgs)) 'appLaunch x1'
    $skippedProbe = S 'moonlightAdoptionSkipped' 1 @{ appId = 'x'; pid = 700; reason = 'noStreamWindow'; trigger = 'probe' }
    Expect 'no window probe: good run' (@(Get-NoWindowProbeProblems -Entries @((S 'snapshotPublished' 0), $skippedProbe) -AppId 'x' -HiddenPid 700))
    Expect 'no window probe: nothing logged' (@(Get-NoWindowProbeProblems -Entries @((S 'snapshotPublished' 0)) -AppId 'x' -HiddenPid 700)) 'x0'
    Expect 'no window probe: another pid' (@(Get-NoWindowProbeProblems -Entries @($skippedProbe) -AppId 'x' -HiddenPid 701)) 'pid is 700'
    Expect 'no window probe: another reason' (@(Get-NoWindowProbeProblems -Entries @((S 'moonlightAdoptionSkipped' 1 @{ pid = 700; reason = 'processGone'; trigger = 'probe' })) -AppId 'x' -HiddenPid 700)) "reason is 'processGone'"
    Expect 'no window probe: a warn' (@(Get-NoWindowProbeProblems -Entries @((S 'moonlightAdoptionSkipped' 1 @{ pid = 700; reason = 'noStreamWindow'; trigger = 'probe' } 'warn')) -AppId 'x' -HiddenPid 700)) 'level is'
    Expect 'no window probe: adopted anyway' (@(Get-NoWindowProbeProblems -Entries @($skippedProbe, (S 'appWindowAttached' 2 @{ appId = 'x'; adopted = $true })) -AppId 'x' -HiddenPid 700)) 'appWindowAttached x1'
    Expect 'no window probe: the tile changed state' (@(Get-NoWindowProbeProblems -Entries @($skippedProbe, (S 'appStateChanged' 2 @{ appId = 'x'; from = 'notRunning'; to = 'background' })) -AppId 'x' -HiddenPid 700)) 'appStateChanged [notRunning>background]'
    Expect 'no window probe: a launch' (@(Get-NoWindowProbeProblems -Entries @($skippedProbe, (S 'appLaunch' 2 @{ appId = 'x'; pid = 9 })) -AppId 'x' -HiddenPid 700)) 'appLaunch x1'
    $startLog = @(
        (S 'moonlightAdoptionSkipped' 20 @{ appId = 'x'; pid = 700; reason = 'noStreamWindow'; trigger = 'start' }),
        (S 'appLaunch' 20.1 @{ appId = 'x'; pid = 800 }),
        (S 'appWindowAttached' 21 @{ appId = 'x'; hwnd = 5; class = 'SDL_app'; rootPid = 800; adopted = $false }),
        (S 'appStateChanged' 21.1 @{ appId = 'x'; from = 'starting'; to = 'foreground' }))
    Expect 'no window start: good run' (@(Get-NoWindowStartProblems -Entries $startLog -AppId 'x' -HiddenPid 700))
    Expect 'no window start: no skip entry' (@(Get-NoWindowStartProblems -Entries @($startLog | Select-Object -Skip 1) -AppId 'x' -HiddenPid 700)) 'trigger: start} x0'
    Expect 'no window start: the hidden client launched again' (@(Get-NoWindowStartProblems -Entries @($startLog[0], (S 'appLaunch' 20 @{ appId = 'x'; pid = 700 }), $startLog[2], $startLog[3]) -AppId 'x' -HiddenPid 700)) 'hidden client 700'
    Expect 'no window start: adopted the hidden client' (@(Get-NoWindowStartProblems -Entries @($startLog[0], $startLog[1], (S 'appWindowAttached' 21 @{ appId = 'x'; class = 'SDL_app'; rootPid = 700; adopted = $true }), $startLog[3]) -AppId 'x' -HiddenPid 700)) 'adopted is'
    Expect 'no window start: no new stream' (@(Get-NoWindowStartProblems -Entries @($startLog[0]) -AppId 'x' -HiddenPid 700)) 'appLaunch x0'
    Expect 'no window start: not foreground' (@(Get-NoWindowStartProblems -Entries @($startLog | Select-Object -First 3) -AppId 'x' -HiddenPid 700)) 'to foreground'
    $standStream = V 'start' @{ pid = 800; args = @('stream', 'h', 'Desktop', '--display-mode', 'borderless') }
    $standQuitStart = V 'start' @{ pid = 801; args = @('quit', 'h') }
    Expect 'stand-in starts: one stream' (@(Get-StandInStartProblems -Events @($standStream, $standQuitStart) -Expected 1))
    Expect 'stand-in starts: a second stream' (@(Get-StandInStartProblems -Events @($standStream, $standStream) -Expected 1)) 'x2'
    Expect 'stand-in starts: two expected' (@(Get-StandInStartProblems -Events @($standStream, $standStream, $standQuitStart) -Expected 2))
    Expect 'stand-in starts: none' (@(Get-StandInStartProblems -Events @() -Expected 1)) 'x0'

    # AD-22: the STEP lines of Write-RunSteps for the facts of a run, read back from its output (`6>&1`) and counted by Get-StepLineProblems against $Steps.
    # -Result and -Code are step -> result and step -> reason code, -Started the steps that began, -Why the reason of the steps that did not.
    function Get-RunStepLines {
        param([hashtable]$Result = @{}, [hashtable]$Code = @{}, [string[]]$Started = @(), [string]$Why = '')
        $results = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
        foreach ($key in $Result.Keys) { $results[[string]$key] = [string]$Result[$key] }
        $reasons = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
        foreach ($key in $Code.Keys) { $reasons[[string]$key] = [string]$Code[$key] }
        $begunSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        foreach ($id in $Started) { [void]$begunSet.Add($id) }
        $ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        return @(& { Write-RunSteps -Results $results -Reasons $reasons -Begun $begunSet -Reason $Why -Ledger $ledger } 6>&1 | ForEach-Object { [string]$_ })
    }
    function Assert-StepLines {
        # -Default is the end of the line of each step (for example 'PASS'), -Tail the end of the line of the steps that differ, by step.
        param([string]$Name, [string[]]$Lines, [string]$Default, [hashtable]$Tail = @{})
        $expected = @($Steps | ForEach-Object { if ($Tail.ContainsKey($_)) { "STEP $_ $($Tail[$_])" } else { "STEP $_ $Default" } })
        $problems = @(Get-StepLineProblems -Lines $Lines -Steps $Steps)
        Assert-Case $Name (($Lines -join "`n") -ceq ($expected -join "`n") -and $problems.Count -eq 0) "STEP lines [$($Lines -join ' | ')], expected [$($expected -join ' | ')], problems [$($problems -join ' | ')]"
    }
    function Get-FullResult {
        $all = @{}
        foreach ($id in $Steps) { $all[$id] = 'PASS' }
        return $all
    }
    $naHost = 'no-hardware:moonlight-host'
    Assert-StepLines 'steps: a full run' (Get-RunStepLines -Result (Get-FullResult) -Started $Steps) 'PASS'
    $noHost = Get-FullResult
    $noHost['M1'] = 'NOT-APPLICABLE'
    $noHost['M10'] = 'NOT-APPLICABLE'
    Assert-StepLines 'steps: the host does not answer' (Get-RunStepLines -Result $noHost -Code @{ M1 = $naHost; M10 = $naHost } -Started $Steps) 'PASS' @{ M1 = "NOT-APPLICABLE $naHost"; M10 = "NOT-APPLICABLE $naHost" }
    $failFive = Get-FullResult
    $failFive['M5'] = 'FAIL'
    Assert-StepLines 'steps: a problem in M5' (Get-RunStepLines -Result $failFive -Started $Steps) 'PASS' @{ M5 = 'FAIL' }
    $noBuild = @{}
    foreach ($id in @('M1', 'M2', 'M3', 'M7', 'M10', 'cleanup', 'config')) { $noBuild[$id] = 'PASS' }
    Assert-StepLines 'steps: the stand-in did not build' (Get-RunStepLines -Result $noBuild -Started @('M1', 'M10', 'M2', 'M3', 'M4', 'M7', 'cleanup', 'config')) 'PASS' @{
        M4 = 'FAIL'; M5 = 'FAIL'; M6 = 'FAIL'; M8 = 'FAIL'; M9 = 'FAIL'; M11 = 'FAIL'; M12 = 'FAIL' }
    $abortedTwo = @{}
    foreach ($id in @('M1', 'M10', 'cleanup', 'config')) { $abortedTwo[$id] = 'PASS' }
    Assert-StepLines 'steps: run aborted in M2' (Get-RunStepLines -Result $abortedTwo -Started @('M1', 'M10', 'M2', 'cleanup', 'config')) 'FAIL' @{
        M1 = 'PASS'; M2 = 'FAIL'; M10 = 'PASS'; cleanup = 'PASS'; config = 'PASS' }
    $failCleanup = Get-FullResult
    $failCleanup['cleanup'] = 'FAIL'
    Assert-StepLines 'steps: a problem of the cleanup' (Get-RunStepLines -Result $failCleanup -Started $Steps) 'PASS' @{ cleanup = 'FAIL' }
    $failConfig = Get-FullResult
    $failConfig['config'] = 'FAIL'
    Assert-StepLines 'steps: a problem with the config files' (Get-RunStepLines -Result $failConfig -Started $Steps) 'PASS' @{ config = 'FAIL' }
    Assert-StepLines 'steps: lock' (Get-RunStepLines -Why 'lock') 'COULD-NOT-RUN lock'
    Assert-StepLines 'steps: busy' (Get-RunStepLines -Why 'busy') 'COULD-NOT-RUN busy'
    Assert-StepLines 'steps: no client' (Get-RunStepLines) 'FAIL'
    Assert-StepLines 'steps: no build' (Get-RunStepLines -Why 'no-build') 'COULD-NOT-RUN no-build'
    Assert-StepLines 'steps: no Moonlight client' (Get-RunStepLines -Why 'no-hardware:moonlight-client') 'NOT-APPLICABLE no-hardware:moonlight-client'

    if ($failures -gt 0) { Write-Host "FAILED: $failures case(s)"; exit 1 }
    Write-Host 'All self-test cases passed.'
    exit 0
}

# --- The live run. ---

if (-not ('MoonlightHostCheck.Native' -as [type])) {
    Add-Type -Namespace MoonlightHostCheck -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassNameW(IntPtr hWnd, System.Text.StringBuilder text, int maxCount);
[DllImport("user32.dll", EntryPoint = "GetWindowLongW")] public static extern int GetWindowLong(IntPtr hWnd, int index);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
public delegate bool EnumProc(IntPtr hWnd, IntPtr param);
[DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback, IntPtr param);
// The windows (class and visibility, no titles) of the given processes, for the M7 observation of the real client's quit.
public static string[] WindowsOfPids(int[] pids) {
    var found = new System.Collections.Generic.List<string>();
    EnumWindows(delegate (IntPtr hWnd, IntPtr param) {
        uint owner;
        GetWindowThreadProcessId(hWnd, out owner);
        if (Array.IndexOf(pids, (int)owner) >= 0) {
            var text = new System.Text.StringBuilder(256);
            GetClassNameW(hWnd, text, 256);
            found.Add(text.ToString() + " visible=" + IsWindowVisible(hWnd));
        }
        return true;
    }, IntPtr.Zero);
    return found.ToArray();
}
'@
}

$native = [MoonlightHostCheck.Native]
$problems = New-Object System.Collections.Generic.List[string]
$stepRecord = New-StepRecord -Problems $problems
$stepResults = $stepRecord.Results
$stepReasons = $stepRecord.Reasons
$stepsBegun = $stepRecord.Begun
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('moonlight-host-evidence-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')) } else { $EvidenceDir }
$lockPath = Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'
Set-CheckContext -LogsDir $LogsDir -EvidenceDir $evidenceDir -EvidenceJsonl (Join-Path $evidenceDir 'measurements.jsonl') -LockPath $lockPath -LockWaitMinutes $LockWaitMinutes `
    -OnProblem { param($Message) $problems.Add($Message) } -Foreground { Get-Foreground }
$configDir = Join-Path $env:LOCALAPPDATA 'MediaStation\config'
$appsPath = Join-Path $configDir 'apps.json'
$backupPath = $appsPath + '.restore-bak'
# Whether a real apps.json exists is decided before anything is written: `finally` deletes a generated file only when there was none.
$hadApps = Test-Path -LiteralPath $appsPath
# Same for settings.json (ticket 10.4): only M3 writes it, and `finally` puts the copy back, so its bytes are the ones from before the run.
$settingsPath = Join-Path $configDir 'settings.json'
$settingsBackupPath = $settingsPath + '.restore-bak'
# A backup left by an aborted M3 is put back first, so the run starts from, and `$hadSettings` describes, the real file.
if (Test-Path -LiteralPath $settingsBackupPath) { Move-Item -LiteralPath $settingsBackupPath -Destination $settingsPath -Force }
$hadSettings = Test-Path -LiteralPath $settingsPath

function Problem { param([string]$Message) $problems.Add($Message); Note "  PROBLEM: $Message" }
function Add-Problems { param([string[]]$Messages) foreach ($message in @($Messages)) { Problem $message } }

function Get-Foreground {
    $window = $native::GetForegroundWindow()
    [uint32]$owner = 0
    [void]$native::GetWindowThreadProcessId($window, [ref]$owner)
    return [ordered]@{ hwnd = $window.ToInt64(); pid = [int]$owner }
}

# The mode of every monitor that reports one, e.g. `NVIDIA GeForce 3840x2160@60`, in name order.
function Get-MonitorMode {
    return (@(Get-CimInstance Win32_VideoController | Where-Object { $_.CurrentHorizontalResolution } | Sort-Object Name |
            ForEach-Object { '{0} {1}x{2}@{3}' -f $_.Name, $_.CurrentHorizontalResolution, $_.CurrentVerticalResolution, $_.CurrentRefreshRate }) -join '; ')
}

# The run starts only when no Moonlight runs, so any Moonlight left after a phase is the run's own: close its window the polite way first.
function Close-LeftoverMoonlight {
    foreach ($left in @(Get-Process -Name 'Moonlight' -ErrorAction SilentlyContinue)) {
        [void]$left.CloseMainWindow()
        if (-not $left.WaitForExit(8000)) { Stop-Process -Id $left.Id -Force -ErrorAction SilentlyContinue }
    }
}

function Get-MoonlightCount { return @(Get-Process -Name 'Moonlight' -ErrorAction SilentlyContinue).Count }

function Wait-State {
    param($App, [int]$Mark, [string]$AppId, [string]$To, [double]$Seconds)
    return Wait-For -Seconds $Seconds -Condition { @(Get-Since -App $App -Mark $Mark -Msg 'appStateChanged' | Where-Object { $_.data.appId -eq $AppId -and $_.data.to -eq $To }).Count -ge 1 }
}

function Get-ShellHandle {
    param($App)
    $shell = [IntPtr]$App.MainWindowHandle
    $managed = @(Get-RunEntries -ProcessId $App.Id -Msg 'managedShell') | Select-Object -Last 1
    if ($null -ne $managed) { $shell = [IntPtr]([int64]$managed.data.hwnd) }
    return $shell
}

# A key on the shell: brings the shell window to the front first, then presses it (-HoldMs > 60 for a long press).
function Send-ShellKey {
    param($App, [byte]$Vk, [string]$Name, [int]$HoldMs = 60)
    Start-Sleep -Seconds 2
    Set-Front -Handle (Get-ShellHandle -App $App)
    Start-Sleep -Milliseconds 800
    Note "injected $Name"
    Send-Key -Vk $Vk -HoldMs $HoldMs
}

# A key inside the open AppMenu: the shell is foreground, so no Set-Front (its Alt tap) between menu keys.
function Send-MenuKey {
    param([byte]$Vk, [string]$Name)
    Start-Sleep -Milliseconds 700
    Note "injected $Name"
    Send-Key -Vk $Vk
}

function Write-Apps {
    param([string]$AppId, [string]$StreamHost, [string]$App)
    $tile = [ordered]@{ type = 'moonlight'; id = $AppId; category = 'game'; title = 'Moonlight host check'; icon = 'pc.png'; host = $StreamHost; app = $App }
    [void](New-Item -ItemType Directory -Path $configDir -Force)
    Set-Content -LiteralPath $appsPath -Value (@{ apps = @($tile) } | ConvertTo-Json -Depth 5) -Encoding UTF8
}

# M3: the real settings.json (or an empty object) with `moonlightExe` set and every other field kept.
function Write-SettingsWithClient {
    param([string]$ClientExe)
    $settings = [ordered]@{}
    if ($hadSettings) {
        $real = Get-Content -LiteralPath $settingsPath -Raw -Encoding UTF8 | ConvertFrom-Json
        foreach ($property in $real.PSObject.Properties) { $settings[$property.Name] = $property.Value }
    }
    $settings['moonlightExe'] = $ClientExe
    Set-Content -LiteralPath $settingsPath -Value ($settings | ConvertTo-Json -Depth 10) -Encoding UTF8
}

# Zamknij on a Failed tile: OK opens the AppMenu with the focus on "Uruchom ponownie", Down moves to "Zamknij", OK closes. Returns the entries since the OK.
function Close-FailedTile {
    param($App, [string]$AppId, [string]$Phase)
    $mark = Get-Mark -App $App
    Send-ShellKey -App $App -Vk 0x0D -Name "OK (AppMenu of the Failed tile, $Phase)"
    Start-Sleep -Milliseconds 1200
    Send-MenuKey -Vk 0x28 -Name 'Down'
    Send-MenuKey -Vk 0x0D -Name 'OK (Zamknij)'
    if (-not (Wait-State -App $App -Mark $mark -AppId $AppId -To 'notRunning' -Seconds 10)) { Problem "${Phase}: the tile did not reach notRunning within 10 s of Zamknij" }
    return @(Get-Since -App $App -Mark $mark)
}

# --- Ticket 10.6: the stop through `quit` on the stand-in (M4-M6) and the real client (M7). ---

$StandInHost = 'mediastation-standin.invalid'
$StandInModeVariable = 'SDL_APP_STANDIN_MODE'
$ClientProcessNames = @('Moonlight', 'sdl-app-standin')

function Get-FileDigest {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return 'absent' }
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash
}

function Get-ClientProcessNames { return @(Get-Process -Name $ClientProcessNames -ErrorAction SilentlyContinue | ForEach-Object { '{0}#{1}' -f $_.ProcessName, $_.Id }) }

# Builds the stand-in once; $null and a problem when it does not build.
function Build-StandIn {
    $dir = Join-Path $evidenceDir 'standin'
    $project = Join-Path $PSScriptRoot 'sdl-app-standin\sdl-app-standin.csproj'
    Note "building the stand-in: $project -> $dir"
    $output = @(& dotnet build $project -c Release -o $dir 2>&1 | ForEach-Object { [string]$_ })
    $exe = Join-Path $dir 'sdl-app-standin.exe'
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $exe)) {
        $output | Select-Object -Last 15 | ForEach-Object { Note $_ }
        Problem 'M4-M6: the stand-in did not build'
        return $null
    }
    return $exe
}

# The settings.json of the run, with the first copy kept as the one `finally` puts back.
function Use-Client {
    param([string]$ClientExe)
    if ($hadSettings -and -not (Test-Path -LiteralPath $settingsBackupPath)) { Copy-Item -LiteralPath $settingsPath -Destination $settingsBackupPath -Force }
    Write-SettingsWithClient -ClientExe $ClientExe
}

# One stop on the stand-in: Home, then Zamknij from the AppMenu; the verdicts are the AC of the scenario. Returns the entries since the OK on Zamknij.
function Invoke-StandInScenario {
    param([string]$Phase, [string]$Mode, [string[]]$Stages, [double]$MinSeconds, [double]$MaxSeconds, [int]$TimedOut, [string]$Scenario, [int]$ExitCode = 0, [double]$NotRunningLagSeconds = 1, [string]$Signal = '', [bool]$Graceful = $true)
    $appId = 'moonlight-standin'
    $clientPids = New-Object System.Collections.Generic.List[int]
    try {
        Note "=== $Phase. stand-in, mode [$Mode] ==="
        Write-Apps -AppId $appId -StreamHost $StandInHost -App $MoonlightApp
        Use-Client -ClientExe $script:StandInExe
        if (Test-Path -LiteralPath $script:StandInEvents) { Remove-Item -LiteralPath $script:StandInEvents -Force }
        if ($Mode.Length -gt 0) { Set-Item -Path "Env:$StandInModeVariable" -Value $Mode } else { Remove-Item "Env:$StandInModeVariable" -ErrorAction SilentlyContinue }
        $script:app = Start-MediaStation
        Add-Problems (Get-HostLogProblems -Entries @(Get-RunEntries -ProcessId $script:app.Id))
        $mark = Get-Mark -App $script:app
        Send-ShellKey -App $script:app -Vk 0x0D -Name "OK (start the stand-in, $Phase)"
        if (-not (Wait-For -Seconds 30 -Condition { @(Get-Since -App $script:app -Mark $mark -Msg 'appWindowAttached').Count -ge 1 })) { throw "${Phase}: no appWindowAttached within 30s (the stand-in window never appeared)." }
        [void](Wait-State -App $script:app -Mark $mark -AppId $appId -To 'foreground' -Seconds 15)
        $attached = @(Get-Since -App $script:app -Mark $mark -Msg 'appWindowAttached')[0]
        $rootPid = [int]$attached.data.rootPid
        $clientPids.Add($rootPid)

        Start-Sleep -Seconds 2
        Note 'injected Home'
        Send-Key -Vk 0x24
        if (-not (Wait-State -App $script:app -Mark $mark -AppId $appId -To 'background' -Seconds 10)) { throw "${Phase}: the tile did not reach background on Home" }
        Send-ShellKey -App $script:app -Vk 0x0D -Name ('long OK ({0} ms, AppMenu)' -f ($LongPressMs + 300)) -HoldMs ($LongPressMs + 300)
        Start-Sleep -Milliseconds 1200
        $mark = Get-Mark -App $script:app
        Send-MenuKey -Vk 0x28 -Name 'Down'
        Send-MenuKey -Vk 0x0D -Name 'OK (Zamknij)'
        if (-not (Wait-State -App $script:app -Mark $mark -AppId $appId -To 'notRunning' -Seconds ($MaxSeconds + 20))) { Problem "${Phase}: the tile did not reach notRunning within $($MaxSeconds + 20) s of Zamknij" }
        Start-Sleep -Milliseconds 500
        $entries = @(Get-Since -App $script:app -Mark $mark)
        foreach ($entry in @($entries | Where-Object { $_.msg -eq 'moonlightQuit' })) { $clientPids.Add([int]$entry.data.pid) }
        [void](Wait-For -Seconds 10 -Condition { (Get-ClientProcessNames).Count -eq 0 })
        Add-Problems (Get-QuitStopProblems -Entries $entries -AppId $appId -StreamHost $StandInHost -RootPid $rootPid -Stages $Stages -MinSeconds $MinSeconds -MaxSeconds $MaxSeconds -TimedOut $TimedOut -NotRunningLagSeconds $NotRunningLagSeconds)
        Add-Problems (Get-LeftoverClientProblems -Phase $Phase -Names @(Get-ClientProcessNames))
        Add-Problems (Get-StandInEventProblems -Events (Read-StandInEvents -Path $script:StandInEvents) -Scenario $Scenario -StreamHost $StandInHost)
        if ($Signal.Length -gt 0) { Add-Problems (Get-QuitSignalProblems -Entries $entries -AppId $appId -Signal $Signal -Graceful $Graceful) }
        if ($Scenario -eq 'quit-fails') { Add-Problems (Get-QuitFailedWarnProblems -Entries $entries -ExitCode $ExitCode) }
        else { Add-Problems (Get-UnexpectedLogProblems -Entries @(Get-RunEntries -ProcessId $script:app.Id) -Allowed @('appIconMissing')) }
        $exitedAt = @($entries | Where-Object { $_.msg -eq 'processExited' })
        $quitAt = @($entries | Where-Object { $_.msg -eq 'moonlightQuit' })
        $seconds = if ($exitedAt.Count -eq 1 -and $quitAt.Count -eq 1) { [math]::Round((Get-SecondsBetween -From $quitAt[0] -To $exitedAt[0]), 1) } else { $null }
        $stages = (@($entries | Where-Object { $_.msg -eq 'appStopped' } | ForEach-Object { $_.data.stage }) -join ',')
        $leftNames = (Get-ClientProcessNames) -join ','
        Note "${Phase}: quit to processExited $seconds s, stage [$stages], left [$leftNames]"
        [void](Save-Evidence -Stage ($Phase.ToLowerInvariant() + '-closed') -Extra @{ phase = $Phase; mode = $Mode; quitToExitedSeconds = $seconds })
        Add-Problems (Get-CloseProblems -Entries $entries -AppId $appId)
        return $entries
    }
    catch {
        $problems.Add("$Phase aborted: " + $_.Exception.Message)
        return @()
    }
    finally {
        Invoke-RunCleanup -Actions @(
            {
                Remove-Item "Env:$StandInModeVariable" -ErrorAction SilentlyContinue
            },
            {
                Stop-MediaStation -App $script:app
            },
            {
                $script:app = $null
            },
            {
                Stop-RunClients -Pids $clientPids
            },
            {
                Remove-StandInQuitLogs
            }
        )
    }
}

# Ticket 10.13 (M12): the stand-in `quit` writes `Moonlight-<unix s>-standin.log` to %TEMP%; the product's start diagnostics read the newest client log there, so the check removes them.
# Only the stand-in writes a log with this name, so every one in %TEMP% is the check's own, whether its `quitLog` event was written or not.
function Remove-StandInQuitLogs {
    foreach ($file in @(Get-ChildItem -Path $env:TEMP -Filter 'Moonlight-*-standin.log' -ErrorAction SilentlyContinue)) { Remove-Item -LiteralPath $file.FullName -Force -ErrorAction SilentlyContinue }
}

# Only pids this scenario saw in its own log (appLaunch root, quit instance) are stopped, and only while they are still a client of the run.
function Stop-RunClients {
    param([int[]]$Pids)
    foreach ($id in @($Pids | Where-Object { $_ -gt 0 })) {
        $process = Get-Process -Id $id -ErrorAction SilentlyContinue
        if ($null -ne $process -and $ClientProcessNames -contains $process.ProcessName) { Stop-Process -Id $id -Force -ErrorAction SilentlyContinue }
    }
}

function Get-ProcessTreePids {
    param([int]$RootPid)
    $all = @(Get-CimInstance Win32_Process | ForEach-Object { [pscustomobject]@{ Id = [int]$_.ProcessId; Parent = [int]$_.ParentProcessId } })
    $seen = New-Object System.Collections.Generic.List[int]
    $queue = New-Object System.Collections.Generic.Queue[int]
    $queue.Enqueue($RootPid)
    while ($queue.Count -gt 0) {
        $id = $queue.Dequeue()
        if ($seen.Contains($id)) { continue }
        $seen.Add($id)
        foreach ($child in @($all | Where-Object { $_.Parent -eq $id })) { $queue.Enqueue($child.Id) }
    }
    return @($seen)
}

# The windows of the pids as `class visible=<bool>`, no titles.
function Get-WindowsOfPids {
    param([int[]]$Pids)
    return @([MoonlightHostCheck.Native]::WindowsOfPids($Pids))
}

# M7: the real client runs `quit <missing host>` by itself, hidden, for at most 40 s. An observation: the exit code and time (or alive after 40 s) and the windows
# of its tree after 3 s are recorded; only a process left behind fails the phase.
function Invoke-RealQuitObservation {
    Note '=== M7. the real client: quit against a host that does not exist ==='
    $treePids = @()
    $started = $null
    try {
        Remove-Item Env:\MEDIASTATION_DEV_HARNESS -ErrorAction SilentlyContinue
        $started = Start-Process -FilePath $clientPath -ArgumentList @('quit', $MissingHost) -WorkingDirectory (Split-Path -Parent $clientPath) -WindowStyle Hidden -PassThru
        # Reading the handle keeps it open, so ExitCode is not lost when the process ends before WaitForExit (a known Start-Process -PassThru quirk).
        $null = $started.Handle
        $clock = [Diagnostics.Stopwatch]::StartNew()
        Start-Sleep -Seconds 3
        $treePids = @(Get-ProcessTreePids -RootPid $started.Id)
        $windows = @(Get-WindowsOfPids -Pids $treePids)
        $exited = $started.WaitForExit(37000)
        $clock.Stop()
        $outcome = if ($exited) { 'exitCode {0} after {1:N1} s' -f $started.ExitCode, $clock.Elapsed.TotalSeconds } else { 'alive after 40 s' }
        Note ("M7: quit {0}, tree [{1}], windows after 3 s [{2}]" -f $outcome, ($treePids -join ','), ($windows -join '; '))
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'm7-real-quit'; host = $MissingHost; outcome = $outcome; exited = $exited
                exitCode = $(if ($exited) { $started.ExitCode } else { $null }); treePids = $treePids; windowsAfter3s = $windows })
    }
    catch { Note ('M7: the observation aborted: ' + $_.Exception.Message) }
    finally {
        Invoke-RunCleanup -Actions @(
            {
                foreach ($id in @($treePids)) {
                    $process = Get-Process -Id $id -ErrorAction SilentlyContinue
                    if ($null -ne $process) { Stop-Process -Id $id -Force -ErrorAction SilentlyContinue }
                }
            },
            {
                if ($null -ne $started -and -not $started.HasExited) { Stop-Process -Id $started.Id -Force -ErrorAction SilentlyContinue }
            },
            {
                Start-Sleep -Milliseconds 500
                $left = @(@($treePids) + @($(if ($null -ne $started) { $started.Id })) | Where-Object { $_ -gt 0 -and $null -ne (Get-Process -Id $_ -ErrorAction SilentlyContinue) } | Sort-Object -Unique)
                Add-Problems (Get-QuitCleanupProblems -LeftPids $left)
            }
        )
    }
}

# --- Ticket 10.7: a MediaStation that goes away leaves the stream alone, and the next instance takes it over (M8-M10). ---

# The warn/error and host-entry verdicts of one instance's own log (a killed instance has no `stop`, which is fine here).
function Add-InstanceLogProblems {
    param($Instance)
    $all = @(Get-RunEntries -ProcessId $Instance.Id)
    Add-Problems (Get-HostLogProblems -Entries $all)
    Add-Problems (Get-UnexpectedLogProblems -Entries $all -Allowed @('appIconMissing'))
}

# Instance A: OK on the tile starts the stream. Returns the window and the root the next instance must take over.
function Start-AdoptionClient {
    param([string]$Phase, [string]$AppId, [string]$StreamHost, [System.Collections.Generic.List[int]]$ClientPids = $null)
    $script:app = Start-MediaStation
    Note ('{0}: MediaStation A pid {1}, tile {2} -> {3}/{4}' -f $Phase, $script:app.Id, $AppId, $StreamHost, $MoonlightApp)
    $mark = Get-Mark -App $script:app
    Send-ShellKey -App $script:app -Vk 0x0D -Name "OK (start the stream, $Phase A)"
    # The pid of the stream is kept as soon as the log has it, so a phase that fails before the window shows still stops its own client.
    if ((Wait-For -Seconds 20 -Condition { @(Get-Since -App $script:app -Mark $mark -Msg 'appLaunch').Count -ge 1 }) -and $null -ne $ClientPids) {
        foreach ($launch in @(Get-Since -App $script:app -Mark $mark -Msg 'appLaunch')) { $ClientPids.Add([int]$launch.data.pid) }
    }
    if (-not (Wait-For -Seconds 45 -Condition { @(Get-Since -App $script:app -Mark $mark -Msg 'appWindowAttached').Count -ge 1 })) { throw "${Phase}: no appWindowAttached within 45 s (the stream window never appeared)." }
    [void](Wait-State -App $script:app -Mark $mark -AppId $AppId -To 'foreground' -Seconds 15)
    $entries = @(Get-Since -App $script:app -Mark $mark)
    Add-Problems (Get-StartProblems -Entries $entries -StreamHost $StreamHost -App $MoonlightApp)
    $attached = @($entries | Where-Object { $_.msg -eq 'appWindowAttached' })[0]
    return [pscustomobject]@{ Hwnd = [int64]$attached.data.hwnd; RootPid = [int]$attached.data.rootPid }
}

# A crash: the MediaStation that runs is killed with the stream on top. The client is not a child job of it, so it must still be there.
function Stop-InstanceByKill {
    param([string]$Phase, $Client)
    $dead = $script:app
    Note "${Phase}: killing MediaStation pid $($dead.Id) (a crash; the client keeps streaming)"
    Stop-Process -Id $dead.Id -Force
    [void]$dead.WaitForExit(8000)
    $script:app = $null
    Add-InstanceLogProblems -Instance $dead
    if ($null -eq (Get-Process -Id $Client.RootPid -ErrorAction SilentlyContinue)) { Problem "${Phase}: the client $($Client.RootPid) did not survive the kill of MediaStation" }
    if (-not $native::IsWindow([IntPtr]$Client.Hwnd)) { Problem "${Phase}: the stream window 0x$($Client.Hwnd.ToString('X')) is gone after the kill of MediaStation" }
}

# A new MediaStation instance with the same tile: it must adopt the client (AC 2) with the window minimized and the shell on top.
function Start-AdoptingInstance {
    param([string]$Phase, [string]$Instance, [string]$AppId, $Client, [string]$Shot = '')
    $script:app = Start-MediaStation
    Note ('{0}: MediaStation {1} pid {2} adopts the client {3} (window 0x{4})' -f $Phase, $Instance, $script:app.Id, $Client.RootPid, $Client.Hwnd.ToString('X'))
    $adopted = Wait-For -Seconds 20 -Condition { @(Get-RunEntries -ProcessId $script:app.Id -Msg 'appStateChanged' | Where-Object { $_.data.appId -eq $AppId -and $_.data.to -eq 'background' }).Count -ge 1 }
    if (-not $adopted) { Problem "${Phase} ${Instance}: the tile did not reach background within 20 s of the first snapshot (no adoption)" }
    Start-Sleep -Seconds 2
    $entries = @(Get-RunEntries -ProcessId $script:app.Id)
    Add-Problems (Get-HostLogProblems -Entries $entries)
    Add-Problems (Get-AdoptionProblems -Entries $entries -AppId $AppId -Hwnd $Client.Hwnd -RootPid $Client.RootPid)
    $iconic = Wait-For -Seconds 5 -Condition { $native::IsIconic([IntPtr]$Client.Hwnd) }
    $shellFront = Wait-For -Seconds 10 -Condition { (Get-Foreground).pid -eq $script:app.Id }
    Note "${Phase} ${Instance}: adopted $adopted, window minimized $iconic, shell foreground $shellFront"
    if (-not $iconic) { Problem "${Phase} ${Instance}: the adopted window is not minimized" }
    if (-not $shellFront) { Problem ("${Phase} ${Instance}: the shell is not the foreground window after the adoption ({0})" -f ((Get-Foreground) | ConvertTo-Json -Compress)) }
    if ($Shot.Length -gt 0) { [void](Save-Evidence -Stage $Shot -Extra @{ phase = $Phase; instance = $Instance; adopted = $adopted; windowMinimized = $iconic; shellForeground = $shellFront; hwnd = $Client.Hwnd; rootPid = $Client.RootPid }) }
}

# OK on the adopted tile (AC 3): foreground within 10 s, the same window on top, no second stream.
function Confirm-ReturnToAdopted {
    param([string]$Phase, [string]$Instance, [string]$AppId, $Client, [string]$Shot = '')
    $mark = Get-Mark -App $script:app
    Send-ShellKey -App $script:app -Vk 0x0D -Name "OK (return to the adopted stream, $Phase $Instance)"
    if (-not (Wait-State -App $script:app -Mark $mark -AppId $AppId -To 'foreground' -Seconds 10)) { Problem "${Phase} ${Instance}: the tile did not reach foreground within 10 s of OK" }
    $front = Wait-For -Seconds 10 -Condition { (Get-Foreground).hwnd -eq $Client.Hwnd }
    Start-Sleep -Seconds 1
    $entries = @(Get-RunEntries -ProcessId $script:app.Id)
    Add-Problems (Get-AdoptedReturnProblems -Entries $entries -AppId $AppId -Hwnd $Client.Hwnd -RootPid $Client.RootPid)
    Note "${Phase} ${Instance}: the adopted window is the foreground window $front"
    if (-not $front) { Problem ("${Phase} ${Instance}: the adopted window is not the foreground window after OK ({0})" -f ((Get-Foreground) | ConvertTo-Json -Compress)) }
    if ($Shot.Length -gt 0) { [void](Save-Evidence -Stage $Shot -Window ([IntPtr]$Client.Hwnd) -Extra @{ phase = $Phase; instance = $Instance; windowForeground = $front; hwnd = $Client.Hwnd; rootPid = $Client.RootPid }) }
}

# Home: the tile goes to background (the stream is muted and minimized by the Orchestrator).
function Send-HomeToBackground {
    param([string]$Phase, [string]$AppId)
    $mark = Get-Mark -App $script:app
    Start-Sleep -Seconds 2
    Note 'injected Home'
    Send-Key -Vk 0x24
    if (-not (Wait-State -App $script:app -Mark $mark -AppId $AppId -To 'background' -Seconds 10)) { Problem "${Phase}: the tile did not reach background on Home" }
}

# Home, then Zamknij from the AppMenu of the adopted tile (AC 4). Returns the entries since the OK on Zamknij; the caller judges them.
function Close-AdoptedTile {
    param([string]$Phase, [string]$AppId, [double]$WaitSeconds)
    Send-HomeToBackground -Phase $Phase -AppId $AppId
    Send-ShellKey -App $script:app -Vk 0x0D -Name ('long OK ({0} ms, AppMenu)' -f ($LongPressMs + 300)) -HoldMs ($LongPressMs + 300)
    Start-Sleep -Milliseconds 1200
    $mark = Get-Mark -App $script:app
    Send-MenuKey -Vk 0x28 -Name 'Down'
    Send-MenuKey -Vk 0x0D -Name 'OK (Zamknij)'
    if (-not (Wait-State -App $script:app -Mark $mark -AppId $AppId -To 'notRunning' -Seconds $WaitSeconds)) { Problem "${Phase}: the tile did not reach notRunning within $WaitSeconds s of Zamknij" }
    Start-Sleep -Milliseconds 500
    return @(Get-Since -App $script:app -Mark $mark)
}

# M8 (stand-in): the stream outlives MediaStation (a crash and an ordinary close), every next instance adopts it, OK returns to it without a second start, and
# Zamknij ends it through `quit`.
function Invoke-StandInAdoption {
    $phase = 'M8'
    $appId = 'moonlight-adopt'
    $clientPids = New-Object System.Collections.Generic.List[int]
    try {
        Note '=== M8. stand-in: a MediaStation restart leaves the stream alone and the next instance adopts it ==='
        Write-Apps -AppId $appId -StreamHost $StandInHost -App $MoonlightApp
        Use-Client -ClientExe $script:StandInExe
        if (Test-Path -LiteralPath $script:StandInEvents) { Remove-Item -LiteralPath $script:StandInEvents -Force }
        Remove-Item "Env:$StandInModeVariable" -ErrorAction SilentlyContinue
        $client = Start-AdoptionClient -Phase $phase -AppId $appId -StreamHost $StandInHost -ClientPids $clientPids

        # A crashed, B adopts.
        Stop-InstanceByKill -Phase $phase -Client $client
        Start-AdoptingInstance -Phase $phase -Instance 'B' -AppId $appId -Client $client -Shot 'm8-adopted'
        Confirm-ReturnToAdopted -Phase $phase -Instance 'B' -AppId $appId -Client $client -Shot 'm8-returned'

        # B is closed the ordinary way with the stream in the background; C adopts it from the minimized window.
        Send-HomeToBackground -Phase $phase -AppId $appId
        $closing = $script:app
        Stop-MediaStation -App $closing
        $script:app = $null
        $stopLogged = Wait-For -Seconds 5 -Condition { @(Get-RunEntries -ProcessId $closing.Id -Msg 'stop').Count -ge 1 }
        if (-not $stopLogged) { Problem 'M8: the log of the ordinary close of B has no `stop` entry' }
        Add-InstanceLogProblems -Instance $closing
        if ($null -eq (Get-Process -Id $client.RootPid -ErrorAction SilentlyContinue)) { Problem "M8: the client $($client.RootPid) did not survive the ordinary close of MediaStation" }
        Start-AdoptingInstance -Phase $phase -Instance 'C' -AppId $appId -Client $client
        Confirm-ReturnToAdopted -Phase $phase -Instance 'C' -AppId $appId -Client $client
        Add-Problems (Get-StandInStartProblems -Events (Read-StandInEvents -Path $script:StandInEvents) -Expected 1)

        $entries = Close-AdoptedTile -Phase $phase -AppId $appId -WaitSeconds 30
        foreach ($entry in @($entries | Where-Object { $_.msg -eq 'moonlightQuit' })) { $clientPids.Add([int]$entry.data.pid) }
        [void](Wait-For -Seconds 10 -Condition { (Get-ClientProcessNames).Count -eq 0 })
        Add-Problems (Get-QuitStopProblems -Entries $entries -AppId $appId -StreamHost $StandInHost -RootPid $client.RootPid -Stages @('quit') -MinSeconds 0 -MaxSeconds 10 -TimedOut 0 -NotRunningLagSeconds 1)
        Add-Problems (Get-CloseProblems -Entries $entries -AppId $appId)
        Add-Problems (Get-LeftoverClientProblems -Phase $phase -Names @(Get-ClientProcessNames))
        Add-Problems (Get-StandInEventProblems -Events (Read-StandInEvents -Path $script:StandInEvents) -Scenario 'quit' -StreamHost $StandInHost)
        Add-Problems (Get-StandInStartProblems -Events (Read-StandInEvents -Path $script:StandInEvents) -Expected 1)
        Add-InstanceLogProblems -Instance $script:app
        Note "M8: adopted twice (crash, ordinary close), returned twice, closed through quit; left [$((Get-ClientProcessNames) -join ',')]"
    }
    catch { $problems.Add('M8 aborted: ' + $_.Exception.Message) }
    finally {
        Invoke-RunCleanup -Actions @(
            {
                Stop-MediaStation -App $script:app
            },
            {
                $script:app = $null
            },
            {
                Stop-RunClients -Pids $clientPids
            }
        )
    }
}

# M9 (stand-in): the client lives but its stream window is hidden, as when the session ended on the host side. The probe leaves it, and OK starts a new stream.
function Invoke-StandInHiddenWindow {
    $phase = 'M9'
    $appId = 'moonlight-hidden'
    $clientPids = New-Object System.Collections.Generic.List[int]
    try {
        Note '=== M9. stand-in: a live client without a stream window is not adopted ==='
        Write-Apps -AppId $appId -StreamHost $StandInHost -App $MoonlightApp
        Use-Client -ClientExe $script:StandInExe
        if (Test-Path -LiteralPath $script:StandInEvents) { Remove-Item -LiteralPath $script:StandInEvents -Force }
        Remove-Item "Env:$StandInModeVariable" -ErrorAction SilentlyContinue
        $client = Start-AdoptionClient -Phase $phase -AppId $appId -StreamHost $StandInHost -ClientPids $clientPids
        Stop-InstanceByKill -Phase $phase -Client $client
        [void]$native::ShowWindow([IntPtr]$client.Hwnd, 0)
        if (-not (Wait-For -Seconds 5 -Condition { -not $native::IsWindowVisible([IntPtr]$client.Hwnd) })) { Problem 'M9: the stand-in window could not be hidden' }

        $script:app = Start-MediaStation
        Note "M9: MediaStation E pid $($script:app.Id); watching 15 s for an adoption that must not come"
        Start-Sleep -Seconds 15
        Add-Problems (Get-NoWindowProbeProblems -Entries @(Get-RunEntries -ProcessId $script:app.Id) -AppId $appId -HiddenPid $client.RootPid)

        $mark = Get-Mark -App $script:app
        Send-ShellKey -App $script:app -Vk 0x0D -Name 'OK (start a new stream beside the hidden client)'
        if (-not (Wait-For -Seconds 45 -Condition { @(Get-Since -App $script:app -Mark $mark -Msg 'appWindowAttached').Count -ge 1 })) { throw 'M9: no appWindowAttached within 45 s (the new stream never showed a window).' }
        [void](Wait-State -App $script:app -Mark $mark -AppId $appId -To 'foreground' -Seconds 15)
        $all = @(Get-RunEntries -ProcessId $script:app.Id)
        foreach ($entry in @($all | Where-Object { $_.msg -eq 'appLaunch' })) { $clientPids.Add([int]$entry.data.pid) }
        Add-Problems (Get-NoWindowStartProblems -Entries $all -AppId $appId -HiddenPid $client.RootPid)
        Add-Problems (Get-StandInStartProblems -Events (Read-StandInEvents -Path $script:StandInEvents) -Expected 2)
        [void](Save-Evidence -Stage 'm9-new-stream' -Extra @{ phase = $phase; hiddenPid = $client.RootPid })
        Add-InstanceLogProblems -Instance $script:app
    }
    catch { $problems.Add('M9 aborted: ' + $_.Exception.Message) }
    finally {
        Invoke-RunCleanup -Actions @(
            {
                Stop-MediaStation -App $script:app
            },
            {
                $script:app = $null
            },
            {
                Stop-RunClients -Pids $clientPids
            }
        )
    }
}

# M10 (real client, real settings.json): the same restart as M8 with the real stream: adoption, return and Zamknij, as M1 judges the stop.
function Invoke-RealAdoption {
    $phase = 'M10'
    $appId = 'moonlight-host'
    try {
        Note '=== M10. the real client: a MediaStation restart leaves the stream alone and the next instance adopts it ==='
        Write-Apps -AppId $appId -StreamHost $MoonlightHost -App $MoonlightApp
        $client = Start-AdoptionClient -Phase $phase -AppId $appId -StreamHost $MoonlightHost
        Stop-InstanceByKill -Phase $phase -Client $client
        Start-AdoptingInstance -Phase $phase -Instance 'B' -AppId $appId -Client $client -Shot 'm10-adopted'
        Confirm-ReturnToAdopted -Phase $phase -Instance 'B' -AppId $appId -Client $client
        $m10StartedUtc = [DateTime]::UtcNow
        $entries = Close-AdoptedTile -Phase $phase -AppId $appId -WaitSeconds 45
        $gone = Wait-For -Seconds 15 -Condition { (Get-MoonlightCount) -eq 0 }
        $stopStage = [string](@($entries | Where-Object { $_.msg -eq 'appStopped' } | ForEach-Object { $_.data.stage }) | Select-Object -First 1)
        # Ticket 10.13: judged exactly as M1 (no `close`, under 29.9 s, no moonlightQuitTimedOut) and the shell is on top 2 s after Zamknij (DW-307).
        Add-Problems (Get-QuitStopProblems -Entries $entries -AppId $appId -StreamHost $MoonlightHost -RootPid $client.RootPid -Stages @('quit') -MinSeconds 0 -MaxSeconds 29.9 -TimedOut 0)
        Add-Problems (Get-CloseProblems -Entries $entries -AppId $appId)
        if (-not $gone) { Problem 'M10: a Moonlight process is left after Zamknij' }
        Start-Sleep -Seconds 2
        $shellFront = (Get-Foreground).pid -eq $script:app.Id
        if (-not $shellFront) { Problem ("M10: the shell is not the foreground 2 s after Zamknij ({0})" -f ((Get-Foreground) | ConvertTo-Json -Compress)) }
        $signals = @(Get-StopSignals -Entries $entries -AppId $appId)
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'm10-stop'; stopStage = $stopStage; stopSignals = $signals; shellForeground = $shellFront })
        foreach ($log in @(Get-ClientLogsSince -SinceUtc $m10StartedUtc)) { Copy-Item -LiteralPath $log.FullName -Destination (Join-Path $evidenceDir ('m10-client-' + $log.Name)) -Force -ErrorAction SilentlyContinue }
        Add-InstanceLogProblems -Instance $script:app
        Note "M10: Moonlight gone $gone, shell foreground $shellFront, stage [$stopStage], stop signal [$($signals -join ', ')]"
    }
    catch { $problems.Add('M10 aborted: ' + $_.Exception.Message) }
    finally {
        Invoke-RunCleanup -Actions @(
            {
                Stop-MediaStation -App $script:app
            },
            {
                $script:app = $null
            },
            {
                Close-LeftoverMoonlight
            }
        )
    }
}

# A fresh MediaStation with the tile; the dev harness variable is on for the whole run (the product must ignore it).
function Start-MediaStation {
    # The single-instance lock is released when the previous process is gone; a start before that is rejected (instanceRejected, exit 3).
    if (-not (Wait-For -Seconds 15 -Condition { @(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -eq 0 })) {
        throw ('MediaStation is still running (pid {0}); a new instance would be rejected.' -f ((Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue | ForEach-Object { $_.Id }) -join ','))
    }
    $env:MEDIASTATION_DEV_HARNESS = '1'
    $started = Start-Process -FilePath $MediaStation -PassThru
    if (-not (Wait-For -Seconds 30 -Condition { $started.Refresh(); $started.MainWindowHandle -ne 0 })) { throw 'MediaStation window did not appear within 30s.' }
    if (-not (Wait-For -Seconds 30 -Condition { @(Get-RunEntries -ProcessId $started.Id -Msg 'snapshotPublished').Count -ge 1 })) { throw 'No snapshotPublished within 30s.' }
    return $started
}

function Stop-MediaStation {
    param($App)
    if ($null -ne $App -and -not $App.HasExited) {
        [void]$App.CloseMainWindow()
        if (-not $App.WaitForExit(8000)) { Stop-Process -Id $App.Id -Force -ErrorAction SilentlyContinue }
    }
}

if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $repoRoot = Split-Path -Parent $PSScriptRoot
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
}
if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun -Reason "MediaStation.exe not found: $MediaStation - publish Release first." -StepReason 'no-build' }

# The pause measurement holds the foreground while foreground.lock is held (AGENTS.md, DW-143); the wait can be long,
# so the checks of what it may find running come after it.
$lockReason = Wait-ForegroundLock
if ($lockReason) { Stop-CouldNotRun -Reason $lockReason -StepReason 'lock' }
if (@(Get-Process -Name 'MediaStation', 'Moonlight', 'sdl-app-standin' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun -Reason 'MediaStation, Moonlight or sdl-app-standin is already running; close it and retry.' -StepReason 'busy' }

# The host and app of M1: the parameters, else the first `moonlight` entry of the real apps.json.
if ($hadApps -and ([string]::IsNullOrWhiteSpace($MoonlightHost) -or [string]::IsNullOrWhiteSpace($MoonlightApp))) {
    $real = @((Get-Content -LiteralPath $appsPath -Raw -Encoding UTF8 | ConvertFrom-Json).apps | Where-Object { $_.type -eq 'moonlight' })
    if ($real.Count -gt 0) {
        if ([string]::IsNullOrWhiteSpace($MoonlightHost)) { $MoonlightHost = [string]$real[0].host }
        if ([string]::IsNullOrWhiteSpace($MoonlightApp)) { $MoonlightApp = [string]$real[0].app }
    }
}
if ([string]::IsNullOrWhiteSpace($MoonlightApp)) { $MoonlightApp = 'Desktop' }
if ([string]::IsNullOrWhiteSpace($MoonlightHost)) { Stop-CouldNotRun -Reason 'no moonlight entry in the real apps.json and no -MoonlightHost.' -StepReason 'no-hardware:moonlight-client' }

# The client is resolved as the product does; without it neither M1 nor M2 has a stream to start.
$clientPath = Get-MoonlightClientPath -ConfigDir $configDir
if (-not (Test-Path -LiteralPath $clientPath)) { Stop-CouldNotRun -Reason "Moonlight.exe not found: $clientPath" -StepReason 'no-hardware:moonlight-client' }

$inputPath = Join-Path $configDir 'input.json'
if (-not (Test-Path -LiteralPath $inputPath)) { $inputPath = Join-Path $PSScriptRoot 'samples\config\input.json' }
$inputConfig = Get-Content -LiteralPath $inputPath -Raw -Encoding UTF8 | ConvertFrom-Json
$LongPressMs = if ($null -ne $inputConfig.timing -and $null -ne $inputConfig.timing.longPressMs) { [int]$inputConfig.timing.longPressMs } else { 600 }

$m1Reason = ''
if (-not (Test-TcpPort -HostName $MoonlightHost -Port $SunshinePort)) { $m1Reason = "the host ${MoonlightHost}:$SunshinePort does not answer" }

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$modeBefore = Get-MonitorMode
$machine = [ordered]@{ computer = $env:COMPUTERNAME; board = (Get-CimInstance Win32_BaseBoard).Product; model = (Get-CimInstance Win32_ComputerSystem).Model; mediaStation = $MediaStation; client = $clientPath
    host = $MoonlightHost; app = $MoonlightApp; monitorMode = $modeBefore }
Note ('machine ' + ($machine | ConvertTo-Json -Compress))
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'machine'; machine = $machine })
if ($m1Reason.Length -gt 0) {
    Note "M1 not applicable: $m1Reason"
    # AD-22: the host is hardware that this machine may not have, so M1 and M10, the steps that need it, are NOT-APPLICABLE and not a pass.
    Save-StepResult -Id 'M1' -Result 'NOT-APPLICABLE' -Reason 'no-hardware:moonlight-host'
    Save-StepResult -Id 'M10' -Result 'NOT-APPLICABLE' -Reason 'no-hardware:moonlight-host'
}

if (Test-Path -LiteralPath $backupPath) { Move-Item -LiteralPath $backupPath -Destination $appsPath -Force }
$configBefore = @{ 'apps.json' = (Get-FileDigest -Path $appsPath); 'settings.json' = (Get-FileDigest -Path $settingsPath) }

# The Starting deadline of M2 and the real timeouts: `startingTimeout` of the real settings.json (30 when missing), read before M3 touches the file.
$startingTimeout = 30
if ($hadSettings) {
    try {
        $realSettings = Get-Content -LiteralPath $settingsPath -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($null -ne $realSettings.startingTimeout) { $startingTimeout = [int]$realSettings.startingTimeout }
    }
    catch { Write-Host "settings.json is unreadable, startingTimeout 30 assumed: $($_.Exception.Message)" }
}
$app = $null
try {
    if ($hadApps) { Copy-Item -LiteralPath $appsPath -Destination $backupPath -Force }

    # M1: the stream starts borderless with the SDL window attached; Zamknij closes it. An abort of M1 is a problem of its own and does not skip M2.
    if ($m1Reason.Length -eq 0) {
     Add-StepBegin -Id 'M1'
     $m1At = $problems.Count
     # Ticket 10.13 (DW-309): one attempt. The stop is `stage: quit` in under 29.9 s; a `close` (the 30 s limit of an old client behavior) fails and is not repeated.
     for ($attempt = 1; $attempt -le 1; $attempt++) {
      try {
        $AppId = 'moonlight-host'
        Note "=== M1 (attempt $attempt). OK on the tile ==="
        Write-Apps -AppId $AppId -StreamHost $MoonlightHost -App $MoonlightApp
        $app = Start-MediaStation
        Note ('MediaStation pid {0}, tile {1} -> {2}/{3}, client {4}' -f $app.Id, $AppId, $MoonlightHost, $MoonlightApp, $clientPath)
        Add-Problems (Get-HostLogProblems -Entries @(Get-RunEntries -ProcessId $app.Id))
        $beforeAttached = @(Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached').Count
        if ($beforeAttached -ne 0) { Problem "M1: appWindowAttached x$beforeAttached before OK" }
        if ((Get-MoonlightCount) -ne 0) { Problem 'M1: a Moonlight process runs before OK' }

        $m1StartedUtc = [DateTime]::UtcNow
        $mark = Get-Mark -App $app
        Send-ShellKey -App $app -Vk 0x0D -Name 'OK (start the stream)'
        if (-not (Wait-For -Seconds 45 -Condition { @(Get-Since -App $app -Mark $mark -Msg 'appWindowAttached').Count -ge 1 })) { throw 'M1: no appWindowAttached within 45s (the stream window never appeared).' }
        [void](Wait-State -App $app -Mark $mark -AppId $AppId -To 'foreground' -Seconds 15)
        $entries = @(Get-Since -App $app -Mark $mark)
        Add-Problems (Get-StartProblems -Entries $entries -StreamHost $MoonlightHost -App $MoonlightApp)
        $attached = @($entries | Where-Object { $_.msg -eq 'appWindowAttached' })[0]
        $window = [IntPtr]([int64]$attached.data.hwnd)
        $rootPid = [int]$attached.data.rootPid
        $class = if ($native::IsWindow($window)) { Get-WindowClass -Handle $window } else { '' }
        $style = if ($native::IsWindow($window)) { [int64]$native::GetWindowLong($window, -16) } else { 0 }
        $front = Wait-For -Seconds 10 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() }
        Note ('M1: window 0x{0:X} class {1}, style 0x{2:X8}, root {3}, foreground {4}' -f $window.ToInt64(), $class, $style, $rootPid, $front)
        if (-not $native::IsWindow($window)) { Problem 'M1: the attached window no longer exists' }
        else { Add-Problems (Get-StyleProblems -Style $style -Class $class) }
        if (-not $front) { Problem ("M1: the stream window is not the foreground window ({0})" -f ((Get-Foreground) | ConvertTo-Json -Compress)) }
        Start-Sleep -Seconds 5
        $modeDuring = Get-MonitorMode
        Note "M1: monitor mode before [$modeBefore], 5 s after the attach [$modeDuring]"
        Add-Problems (Get-ModeProblems -Before $modeBefore -After $modeDuring -When 'during the stream')
        [void](Save-Evidence -Stage 'm1-stream' -Window $window -Extra @{ class = $class; style = $style; rootPid = $rootPid; windowForeground = $front; modeBefore = $modeBefore; modeDuring = $modeDuring })

        # Home, then Zamknij from the AppMenu of the tile.
        Note '=== M1. Home, then Zamknij ==='
        $mark = Get-Mark -App $app
        Start-Sleep -Seconds 2
        Note 'injected Home'
        Send-Key -Vk 0x24
        if (-not (Wait-State -App $app -Mark $mark -AppId $AppId -To 'background' -Seconds 10)) { Problem 'M1: the tile did not reach background on Home' }
        Send-ShellKey -App $app -Vk 0x0D -Name ('long OK ({0} ms, AppMenu)' -f ($LongPressMs + 300)) -HoldMs ($LongPressMs + 300)
        Start-Sleep -Milliseconds 1200
        $mark = Get-Mark -App $app
        Send-MenuKey -Vk 0x28 -Name 'Down'
        Send-MenuKey -Vk 0x0D -Name 'OK (Zamknij)'
        if (-not (Wait-State -App $app -Mark $mark -AppId $AppId -To 'notRunning' -Seconds 45)) { Problem 'M1: the tile did not reach notRunning after Zamknij' }
        $gone = Wait-For -Seconds 15 -Condition { (Get-MoonlightCount) -eq 0 }
        $windowGone = Wait-For -Seconds 5 -Condition { -not $native::IsWindow($window) }
        $modeAfter = Get-MonitorMode
        $closeEntries = @(Get-Since -App $app -Mark $mark)
        Add-Problems (Get-CloseProblems -Entries $closeEntries -AppId $AppId)
        # The stop is `quit` on a signal (ticket 10.13): processExited comes less than 29.9 s after it, with no moonlightQuitTimedOut, on the first attempt.
        $stopStage = [string](@($closeEntries | Where-Object { $_.msg -eq 'appStopped' } | ForEach-Object { $_.data.stage }) | Select-Object -First 1)
        Add-Problems (Get-QuitStopProblems -Entries $closeEntries -AppId $AppId -StreamHost $MoonlightHost -RootPid $rootPid -Stages @('quit') -MinSeconds 0 -MaxSeconds 29.9 -TimedOut 0)
        if (-not $gone) { Problem 'M1: a Moonlight process is left after Zamknij' }
        if (-not $windowGone) { Problem 'M1: the stream window still exists after Zamknij' }
        Add-Problems (Get-ModeProblems -Before $modeBefore -After $modeAfter -When 'after Zamknij')
        Start-Sleep -Seconds 2
        $shellFront = (Get-Foreground).pid -eq $app.Id
        if (-not $shellFront) { Problem ("M1: the shell is not the foreground 2 s after Zamknij ({0})" -f ((Get-Foreground) | ConvertTo-Json -Compress)) }
        $signals = @(Get-StopSignals -Entries $closeEntries -AppId $AppId)
        Note "M1: Moonlight gone $gone, window gone $windowGone, shell foreground $shellFront, stage [$stopStage], stop signal [$($signals -join ', ')], monitor mode after [$modeAfter]"
        [void](Save-Evidence -Stage 'm1-closed' -Extra @{ moonlightGone = $gone; windowGone = $windowGone; shellForeground = $shellFront; stage = $stopStage; stopSignals = $signals; modeAfter = $modeAfter })
        # The client logs of the run (the `stream` and the `quit` of Zamknij) go to the evidence every time, so the next diagnosis does not depend on a failure.
        foreach ($log in @(Get-ClientLogsSince -SinceUtc $m1StartedUtc)) { Copy-Item -LiteralPath $log.FullName -Destination (Join-Path $evidenceDir ('m1-client-' + $log.Name)) -Force -ErrorAction SilentlyContinue }

        $all = @(Get-RunEntries -ProcessId $app.Id)
        Add-Problems (Get-HostLogProblems -Entries $all)
        Add-Problems (Get-UnexpectedLogProblems -Entries $all -Allowed @('appIconMissing'))
        Stop-MediaStation -App $app
        $app = $null
      }
      catch {
        $problems.Add('M1 aborted: ' + $_.Exception.Message)
        Stop-MediaStation -App $app
        $app = $null
        Close-LeftoverMoonlight
      }
     }
     Save-StepResult -Id 'M1' -Since $m1At
    }

    # M10 (ticket 10.7): the real stream outlives a killed MediaStation and the next instance adopts it. It uses the real settings.json, so it runs before M3.
    if ($m1Reason.Length -eq 0) {
        Add-StepBegin -Id 'M10'
        $m10At = $problems.Count
        Invoke-RealAdoption
        Save-StepResult -Id 'M10' -Since $m10At
    }
    else { Note "M10 not applicable: $m1Reason" }

    # M2: a host that does not exist ends in an error state, not a hang.
    Add-StepBegin -Id 'M2'
    $m2At = $problems.Count
    Note '=== M2. a host that does not exist ==='
    $AppId = 'moonlight-host-missing'
    Write-Apps -AppId $AppId -StreamHost $MissingHost -App $MoonlightApp
    $app = Start-MediaStation
    Note ('MediaStation pid {0}, tile {1} -> {2}/{3}' -f $app.Id, $AppId, $MissingHost, $MoonlightApp)
    Add-Problems (Get-HostLogProblems -Entries @(Get-RunEntries -ProcessId $app.Id))
    $mark = Get-Mark -App $app
    Send-ShellKey -App $app -Vk 0x0D -Name 'OK (start the stream of a missing host)'
    $failedSeen = Wait-For -Seconds 60 -Condition { @(Get-Since -App $app -Mark $mark -Msg 'moonlightStartFailed').Count -ge 1 }
    if (-not $failedSeen) { Problem 'M2: no moonlightStartFailed within 60s (the start hangs)' }
    [void](Wait-State -App $app -Mark $mark -AppId $AppId -To 'failed' -Seconds 15)
    $gone = Wait-For -Seconds 15 -Condition { (Get-MoonlightCount) -eq 0 }
    $snapshotsSince = @(Get-Since -App $app -Mark $mark -Msg 'snapshotPublished').Count
    $app.Refresh()
    $alive = -not $app.HasExited
    $entries = @(Get-Since -App $app -Mark $mark)
    $reason = @($entries | Where-Object { $_.msg -eq 'moonlightStartFailed' } | ForEach-Object { $_.data.reason }) -join ','
    Note ('M2: moonlightStartFailed reason [{0}], Moonlight gone {1}, MediaStation alive {2}, snapshots since OK {3}' -f $reason, $gone, $alive, $snapshotsSince)
    Add-Problems (Get-FailureProblems -Entries $entries -AppId $AppId)
    Add-Problems (Get-FailTimingProblems -Entries $entries -AppId $AppId -LimitSeconds $startingTimeout)
    Add-Problems (Get-FailedStartWarnProblems -Entries $entries -ErrorCode 'windowNotFound')
    if (-not $gone) { Problem 'M2: a Moonlight process is left after the failed start' }
    if (-not $alive) { Problem 'M2: MediaStation is not running after the failed start' }
    if ($snapshotsSince -lt 1) { Problem 'M2: MediaStation published no snapshot after OK' }
    [void](Save-Evidence -Stage 'm2-failed' -Extra @{ reason = $reason; moonlightGone = $gone; mediaStationAlive = $alive; snapshotsSinceOk = $snapshotsSince; startingTimeout = $startingTimeout })
    Note '=== M2. Zamknij from Failed ==='
    Add-Problems (Get-CloseFromFailedProblems -Entries (Close-FailedTile -App $app -AppId $AppId -Phase 'M2') -AppId $AppId)
    $all = @(Get-RunEntries -ProcessId $app.Id)
    Add-Problems (Get-HostLogProblems -Entries $all)
    Add-Problems (Get-UnexpectedLogProblems -Entries $all -Allowed @('appIconMissing') -AllowedCommandErrors @('windowNotFound') -AllowFailedState)
    Stop-MediaStation -App $app
    $app = $null
    Save-StepResult -Id 'M2' -Since $m2At

    # M3 (ticket 10.4): the client file does not exist, whatever the host does. Only `moonlightExe` of settings.json changes, and `finally` puts the file back.
    Add-StepBegin -Id 'M3'
    $m3At = $problems.Count
    Note '=== M3. a client that does not exist ==='
    $missingClient = Join-Path $evidenceDir 'no-such-client\Moonlight.exe'
    $AppId = 'moonlight-host'
    # The client is checked before any connection, so the stream host of this tile is never contacted.
    Write-Apps -AppId $AppId -StreamHost $MissingHost -App $MoonlightApp
    if ($hadSettings) { Copy-Item -LiteralPath $settingsPath -Destination $settingsBackupPath -Force }
    Write-SettingsWithClient -ClientExe $missingClient
    $app = Start-MediaStation
    Note ('MediaStation pid {0}, tile {1} -> {2}/{3}, moonlightExe {4}' -f $app.Id, $AppId, $MissingHost, $MoonlightApp, $missingClient)
    Add-Problems (Get-HostLogProblems -Entries @(Get-RunEntries -ProcessId $app.Id))
    $mark = Get-Mark -App $app
    Send-ShellKey -App $app -Vk 0x0D -Name 'OK (start with a missing client)'
    if (-not (Wait-State -App $app -Mark $mark -AppId $AppId -To 'failed' -Seconds 5)) { Problem 'M3: the tile did not reach failed within 5 s' }
    $gone = (Get-MoonlightCount) -eq 0
    $entries = @(Get-Since -App $app -Mark $mark)
    Add-Problems (Get-FailureProblems -Entries $entries -AppId $AppId -Reasons @('clientNotFound'))
    Add-Problems (Get-FailTimingProblems -Entries $entries -AppId $AppId -LimitSeconds 5)
    Add-Problems (Get-FailedStartWarnProblems -Entries $entries -ErrorCode 'clientNotFound')
    Add-Problems (Get-NoClientProblems -Entries @(Get-RunEntries -ProcessId $app.Id) -MissingPath $missingClient)
    if (-not $gone) { Problem 'M3: a Moonlight process runs although the client does not exist' }
    [void](Save-Evidence -Stage 'm3-failed' -Extra @{ moonlightExe = $missingClient; moonlightGone = $gone })
    Note '=== M3. Zamknij from Failed ==='
    Add-Problems (Get-CloseFromFailedProblems -Entries (Close-FailedTile -App $app -AppId $AppId -Phase 'M3') -AppId $AppId)
    $all = @(Get-RunEntries -ProcessId $app.Id)
    Add-Problems (Get-HostLogProblems -Entries $all)
    Add-Problems (Get-UnexpectedLogProblems -Entries $all -Allowed @('appIconMissing') -AllowedCommandErrors @('clientNotFound') -AllowFailedState)
    # MediaStation is a single instance: the M3 one must be gone before M4 starts its own (a second one is rejected with instanceRejected, exit 3).
    Stop-MediaStation -App $app
    $app = $null
    Save-StepResult -Id 'M3' -Since $m3At
    # M4-M6 (ticket 10.6): Zamknij of a stand-in session, over `quit <host>` with the 30 s limit; no stream host is needed.
    # M4 begins before the build: a build that fails is a problem of M4, and M5, M6, M8, M9, M11 and M12 do not begin.
    Add-StepBegin -Id 'M4'
    $m4At = $problems.Count
    $script:StandInExe = Build-StandIn
    if ($null -ne $script:StandInExe) {
        $script:StandInEvents = Join-Path (Split-Path -Parent $script:StandInExe) 'standin-events.jsonl'
        [void](Invoke-StandInScenario -Phase 'M4' -Mode '' -Scenario 'quit' -Stages @('quit') -MinSeconds 0 -MaxSeconds 10 -TimedOut 0)
        Save-StepResult -Id 'M4' -Since $m4At
        Add-StepBegin -Id 'M5'
        $m5At = $problems.Count
        [void](Invoke-StandInScenario -Phase 'M5' -Mode 'ignore-close' -Scenario 'ignore-close' -Stages @('kill') -MinSeconds 30 -MaxSeconds 37 -TimedOut 1)
        Save-StepResult -Id 'M5' -Since $m5At
        Add-StepBegin -Id 'M6'
        $m6At = $problems.Count
        [void](Invoke-StandInScenario -Phase 'M6' -Mode 'quit-fails' -Scenario 'quit-fails' -Stages @('close') -MinSeconds 30 -MaxSeconds 32 -TimedOut 1 -ExitCode 3)
        Save-StepResult -Id 'M6' -Since $m6At
        # M11-M12 (ticket 10.13, DW-309): the two ways the real client behaves after the host answered `quit`; the stop ends on a signal, long before the 30 s limit.
        Add-StepBegin -Id 'M11'
        $m11At = $problems.Count
        [void](Invoke-StandInScenario -Phase 'M11' -Mode 'linger' -Scenario 'linger' -Stages @('quit') -MinSeconds 0 -MaxSeconds 10 -TimedOut 0 -NotRunningLagSeconds 1 -Signal 'windowGone' -Graceful $false)
        Save-StepResult -Id 'M11' -Since $m11At
        Add-StepBegin -Id 'M12'
        $m12At = $problems.Count
        [void](Invoke-StandInScenario -Phase 'M12' -Mode 'wait-quit' -Scenario 'wait-quit' -Stages @('quit') -MinSeconds 0 -MaxSeconds 10 -TimedOut 0 -NotRunningLagSeconds 1 -Signal 'answered' -Graceful $true)
        Save-StepResult -Id 'M12' -Since $m12At
        # M8-M9 (ticket 10.7): a client that outlives MediaStation is adopted by the next instance; one without a stream window is left alone.
        Add-StepBegin -Id 'M8'
        $m8At = $problems.Count
        Invoke-StandInAdoption
        Save-StepResult -Id 'M8' -Since $m8At
        Add-StepBegin -Id 'M9'
        $m9At = $problems.Count
        Invoke-StandInHiddenWindow
        Save-StepResult -Id 'M9' -Since $m9At
    }

    # M7 (ticket 10.6): the real client's own `quit` against a host that does not exist, an observation.
    Add-StepBegin -Id 'M7'
    $m7At = $problems.Count
    Invoke-RealQuitObservation
    Save-StepResult -Id 'M7' -Since $m7At
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary'; m1 = $(if ($m1Reason.Length -gt 0) { "not applicable: $m1Reason" } else { 'run' }); m10 = $(if ($m1Reason.Length -gt 0) { "not applicable: $m1Reason" } else { 'run' }); problems = @($problems) })
}
catch {
    $problems.Add('run aborted: ' + $_.Exception.Message)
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
            Remove-Item "Env:$StandInModeVariable" -ErrorAction SilentlyContinue
        },
        {
            Stop-MediaStation -App $app
        },
        {
            Close-LeftoverMoonlight
        },
        {
            if (Test-Path -LiteralPath $backupPath) { Move-Item -LiteralPath $backupPath -Destination $appsPath -Force }
            elseif (-not $hadApps -and (Test-Path -LiteralPath $appsPath)) { Remove-Item -LiteralPath $appsPath -Force -ErrorAction SilentlyContinue }
        },
        {
            if (Test-Path -LiteralPath $settingsBackupPath) { Move-Item -LiteralPath $settingsBackupPath -Destination $settingsPath -Force }
            elseif (-not $hadSettings -and (Test-Path -LiteralPath $settingsPath)) { Remove-Item -LiteralPath $settingsPath -Force -ErrorAction SilentlyContinue }
        }
    )
    Save-StepResult -Id 'cleanup' -Since $cleanupAt
}

# AC 5: the configuration files are what they were before the run.
Add-StepBegin -Id 'config'
$configAt = $problems.Count
Add-Problems (Get-ConfigRestoreProblems -Before $configBefore -After @{ 'apps.json' = (Get-FileDigest -Path $appsPath); 'settings.json' = (Get-FileDigest -Path $settingsPath) })
Save-StepResult -Id 'config' -Since $configAt

Write-RunSteps -Results $stepResults -Reasons $stepReasons -Begun $stepsBegun -Ledger $stepLedger
Write-Host ''
Write-Host ('Evidence: ' + $evidenceDir)
if ($problems.Count -gt 0) {
    Write-Host ('FAIL ({0} problems)' -f $problems.Count) -ForegroundColor Red
    $problems | ForEach-Object { Write-Host ('  - ' + $_) }
    exit 1
}

if ($m1Reason.Length -gt 0) {
    Write-Host "PASS (M1 not applicable: $m1Reason): M2 a tile of a host that does not exist and M3 a client that does not exist each ended in starting>failed before the Starting deadline with one warn commandFailed, no window and no Moonlight process, and Zamknij left Failed in seconds. M4-M6 on the stand-in: Zamknij ran quit with the 30 s limit (M4 quit ended the client at once, M5 a client that ignores quit and WM_CLOSE was killed after the limit, M6 a quit that fails warned once and WM_CLOSE closed the client after the limit); M11-M12 on the stand-in: a client whose window went and stayed alive was killed after the settle time at the quit stage (M11), and a client that waits for the end of quit ended when quit was killed on the answer of the host (M12), both in under 10 s; M7 observed the real quit. M8-M9 on the stand-in: a stream that outlived a killed or closed MediaStation was adopted (adopted, background, muted, window minimized, no second start), OK returned to the same window, Zamknij ended it through quit, and a client with a hidden window was left alone until OK started a new stream. M10 not applicable (the real client was not exercised)." -ForegroundColor Green
}
else {
    Write-Host 'PASS: M1 OK on a moonlight tile started the stream borderless through MoonlightHost (one appLaunch with the CLI arguments, one appWindowAttached of the SDL_app window with the launch pid, foreground, no caption, the monitor mode unchanged) and Zamknij closed it through quit, at the quit stage and in under 30 s with one processExited and the tree unmuted first, with the shell on top 2 s later; M2 a host that does not exist and M3 a client that does not exist each ended in starting>failed before the Starting deadline with one warn commandFailed, and Zamknij left Failed in seconds. M4-M6 on the stand-in: Zamknij ran quit with the 30 s limit (M4 quit ended the client at once, M5 a client that ignores quit and WM_CLOSE was killed after the limit, M6 a quit that fails warned once and WM_CLOSE closed the client after the limit); M11-M12 on the stand-in: a client whose window went and stayed alive was killed after the settle time at the quit stage (M11), and a client that waits for the end of quit ended when quit was killed on the answer of the host (M12), both in under 10 s; M7 observed the real quit. M8-M10: a stream that outlived a killed or closed MediaStation was adopted (adopted, background, muted, window minimized, no second start), OK returned to the same window, Zamknij ended it through quit (in M10 as strictly as in M1: quit stage, under 29.9 s, the shell on top), and a client with a hidden window was left alone until OK started a new stream (the real client in M10).' -ForegroundColor Green
}
exit 0
