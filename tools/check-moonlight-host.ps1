<#
.SYNOPSIS
    Ticket 10.3 and 10.4 check: a `moonlight` tile starts the stream through MoonlightHost, borderless, with the SDL stream window attached, and Zamknij closes it; an unreachable host or a missing client ends in `Failed` with one warn, and Zamknij leaves it in seconds, live on this machine.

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
          `startingTimeout` (of the real `settings.json`, 30 by default) after `starting`. The one warn of the attempt is the loop's
          `commandFailed {errorCode: windowNotFound}`. No `appWindowAttached`, no Moonlight process, and MediaStation is alive and still
          publishes snapshots. Screenshot `m2-failed.png`. Then OK on the Failed tile opens the AppMenu, Down, OK ("Zamknij"):
          `failed>stopping>notRunning` within 10 s and no new warn.
      M3  (ticket 10.4; runs whenever the check runs, needs no reachable stream host: the tile points at the missing host; the check still needs an installed client and a moonlight entry or -MoonlightHost, else exit 2 before M1) `settings.json` with `moonlightExe` = `<evidence>\no-such-client\Moonlight.exe`,
          the tile of M1: OK, and within 5 s `starting>failed` with `cause: CommandFailed`, one info `moonlightStartFailed {reason:
          clientNotFound, path}`, `moonlightHostEnabled.clientExe` null, no `appLaunch`, no Moonlight process, and one warn
          `commandFailed {errorCode: clientNotFound}`. Screenshot `m3-failed.png`. Zamknij as in M2.
    Each phase starts its own MediaStation and checks its own log run: no warn/error but `appIconMissing` (and, in M2,
    the `commandFailed` with `errorCode` `windowNotFound`; in M3 the one with `clientNotFound`). Evidence (`measurements.jsonl`, screenshots) goes to `logs\moonlight-host-evidence-<ts>`.
    Exit code 0 = PASS, 1 = FAIL, 2 = could not run (foreground.lock still held, MediaStation or Moonlight already running, no `moonlight`
    entry and no -MoonlightHost, no client). Exit 0 with M1 not applicable is a pass on M2 alone and says so.

    Before it starts anything it waits up to -LockWaitMinutes (default 240) for foreground.lock of the pause measurement.
    It never uses `taskkill`: the only close it makes is the product's own (`WM_CLOSE` to the attached window, then the host's tree kill); a Moonlight left behind by an aborted phase is closed by its window, then stopped, in `finally`.

.PARAMETER MoonlightHost
    The host of the M1 tile (default: `host` of the first `moonlight` entry of the real apps.json).

.PARAMETER MoonlightApp
    The app of the M1 tile (default: `app` of that entry, else `Desktop`).

.PARAMETER SunshinePort
    The port that decides whether the host answers (default 47989).

.PARAMETER SelfTest
    Runs the verdict functions on fabricated log entries and exits; starts nothing.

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
    [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
Set-ChecksPSModulePath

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

# Ticket 10.4: exactly one warn or error in the entries (`appIconMissing` aside), and it is the loop's `commandFailed` with the expected error code.
function Get-SingleWarnProblems {
    param([object[]]$Entries, [string]$ErrorCode)
    $bad = @($Entries | Where-Object { $_.level -in @('warn', 'error') -and $_.msg -ne 'appIconMissing' })
    if ($bad.Count -ne 1) { return @("warn/error entries x$($bad.Count) [$((@($bad | ForEach-Object { $_.msg }) -join ', '))], expected exactly 1 commandFailed") }
    if ($bad[0].msg -ne 'commandFailed') { return @("the one warn/error is '$($bad[0].msg)', expected commandFailed") }
    if ([string]$bad[0].data.errorCode -ne $ErrorCode) { return @("commandFailed errorCode is '$($bad[0].data.errorCode)', expected $ErrorCode") }
    if ($bad[0].level -ne 'warn') { return @("commandFailed level is '$($bad[0].level)', expected warn") }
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

# Ticket 10.4, M3: the client file is missing, so nothing was started and the host named the path it looked for.
function Get-NoClientProblems {
    param([object[]]$Entries, [string]$ExpectedPath)
    $problems = @()
    $enabled = @($Entries | Where-Object { $_.msg -eq 'moonlightHostEnabled' })
    $failed = @($Entries | Where-Object { $_.msg -eq 'moonlightStartFailed' })
    $launch = @($Entries | Where-Object { $_.msg -eq 'appLaunch' })
    if ($enabled.Count -ne 1) { $problems += "moonlightHostEnabled x$($enabled.Count), expected 1" }
    elseif ($null -ne $enabled[0].data.clientExe) { $problems += "moonlightHostEnabled clientExe is '$($enabled[0].data.clientExe)', expected null" }
    if ($failed.Count -eq 1 -and [string]$failed[0].data.path -ne $ExpectedPath) { $problems += "moonlightStartFailed path is '$($failed[0].data.path)', expected '$ExpectedPath'" }
    if ($launch.Count -ne 0) { $problems += "appLaunch x$($launch.Count), expected 0" }
    return $problems
}

# A warn or error is expected when its message is in -Allowed, or when it is a `commandFailed` whose `errorCode` is in
# -AllowedCommandErrors (M2: the Orchestrator logs the host's CommandFailed(WindowNotFound) as warn `commandFailed`).
function Get-UnexpectedLogProblems {
    param([object[]]$Entries, [string[]]$Allowed, [string[]]$AllowedCommandErrors = @())
    return @($Entries | Where-Object { $_.level -in @('warn', 'error') -and $Allowed -notcontains $_.msg -and -not ($_.msg -eq 'commandFailed' -and $AllowedCommandErrors -contains [string]$_.data.errorCode) } | ForEach-Object { 'unexpected log {0}: {1} {2}' -f $_.level, $_.msg, ($_.data | ConvertTo-Json -Compress -Depth 4) })
}

if ($SelfTest) {
    $failures = 0
    function Expect {
        param([string]$Name, [object[]]$Got, [string]$Contains = '')
        $items = @(@($Got) | Where-Object { $null -ne $_ -and [string]$_ -ne '' })
        $text = ($items -join ' | ')
        $ok = if ($Contains.Length -eq 0) { $items.Count -eq 0 } else { $text.Contains($Contains) }
        if ($ok) { Write-Host "PASS $Name" } else { $script:failures++; Write-Host "FAIL ${Name}: got [$text], expected $(if ($Contains) { "'$Contains'" } else { 'no problem' })" }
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
    $toFailed = E 'appStateChanged' @{ appId = 'x'; from = 'starting'; to = 'failed' }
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
    Expect 'log: another command failure in M2' (@(Get-UnexpectedLogProblems -Entries @((E 'commandFailed' @{ cmdId = 4; errorCode = 'unexpected' } 'warn')) -Allowed @('appIconMissing') -AllowedCommandErrors @('windowNotFound'))) 'unexpected log warn: commandFailed'
    $winFail = E 'commandFailed' @{ cmdId = 4; errorCode = 'windowNotFound' } 'warn'
    $noClientFail = E 'commandFailed' @{ cmdId = 4; errorCode = 'clientNotFound' } 'warn'
    Expect 'single warn: the one commandFailed' (@(Get-SingleWarnProblems -Entries @($winFail, (E 'appIconMissing' @{} 'warn'), $failedEntry) -ErrorCode 'windowNotFound'))
    Expect 'single warn: two warns' (@(Get-SingleWarnProblems -Entries @($winFail, (E 'moonlightStartFailed' @{ reason = 'windowTimeout' } 'warn')) -ErrorCode 'windowNotFound')) 'x2'
    Expect 'single warn: none' (@(Get-SingleWarnProblems -Entries @($failedEntry) -ErrorCode 'windowNotFound')) 'x0'
    Expect 'single warn: wrong code' (@(Get-SingleWarnProblems -Entries @($noClientFail) -ErrorCode 'windowNotFound')) "errorCode is 'clientNotFound'"
    Expect 'single warn: unexpected code' (@(Get-SingleWarnProblems -Entries @((E 'commandFailed' @{ errorCode = 'unexpected' } 'warn')) -ErrorCode 'clientNotFound')) "errorCode is 'unexpected'"
    Expect 'single warn: another message' (@(Get-SingleWarnProblems -Entries @((E 'boom' @{} 'warn')) -ErrorCode 'clientNotFound')) "'boom'"
    function T { param([string]$Msg, [string]$From, [string]$To, [double]$At, [string]$Cause = 'CommandFailed') $e = E $Msg @{ appId = 'x'; from = $From; to = $To; cause = $Cause }; $e | Add-Member -NotePropertyName ts -NotePropertyValue ([DateTimeOffset]::Parse('2026-11-24T12:00:00Z').AddSeconds($At).ToString('o')) -PassThru }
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
    $enabledNull = E 'moonlightHostEnabled' @{ apps = 1; clientExe = $null }
    Expect 'no client: nothing started' (@(Get-NoClientProblems -Entries @($enabledNull, (E 'moonlightStartFailed' @{ reason = 'clientNotFound'; path = 'C:\none\Moonlight.exe' })) -ExpectedPath 'C:\none\Moonlight.exe'))
    Expect 'no client: client resolved' (@(Get-NoClientProblems -Entries @((E 'moonlightHostEnabled' @{ clientExe = 'C:\real\Moonlight.exe' })) -ExpectedPath 'C:\none\Moonlight.exe')) 'clientExe is'
    Expect 'no client: other path' (@(Get-NoClientProblems -Entries @($enabledNull, (E 'moonlightStartFailed' @{ reason = 'clientNotFound'; path = 'C:\other\Moonlight.exe' })) -ExpectedPath 'C:\none\Moonlight.exe')) 'path is'
    Expect 'no client: no moonlightHostEnabled' (@(Get-NoClientProblems -Entries @((E 'moonlightStartFailed' @{ reason = 'clientNotFound'; path = 'C:\none\Moonlight.exe' })) -ExpectedPath 'C:\none\Moonlight.exe')) 'moonlightHostEnabled x0'
    Expect 'no client: a launch' (@(Get-NoClientProblems -Entries @($enabledNull, $launch) -ExpectedPath 'C:\none\Moonlight.exe')) 'appLaunch x1'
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
'@
}

$native = [MoonlightHostCheck.Native]
$problems = New-Object System.Collections.Generic.List[string]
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

function Get-WindowClass {
    param([IntPtr]$Handle)
    $text = New-Object System.Text.StringBuilder 256
    [void]$native::GetClassNameW($Handle, $text, 256)
    return $text.ToString()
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

function Test-TcpPort {
    param([string]$HostName, [int]$Port)
    $client = New-Object System.Net.Sockets.TcpClient
    try { return ($client.ConnectAsync($HostName, $Port).Wait(2000) -and $client.Connected) }
    catch { return $false }
    finally { $client.Dispose() }
}

# Phase marker: the number of the run's entries so far; Get-Since returns only what the phase added.
function Get-Mark { param($App) return @(Get-RunEntries -ProcessId $App.Id).Count }

function Get-Since {
    param($App, [int]$Mark, [string]$Msg = '')
    $all = @(Get-RunEntries -ProcessId $App.Id)
    $out = @()
    for ($i = $Mark; $i -lt $all.Count; $i++) {
        if ($Msg.Length -eq 0 -or $all[$i].msg -eq $Msg) { $out += $all[$i] }
    }
    return $out
}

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

# A fresh MediaStation with the tile; the dev harness variable is on for the whole run (the product must ignore it).
function Start-MediaStation {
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
if (-not (Test-Path -LiteralPath $MediaStation)) { throw "MediaStation.exe not found: $MediaStation - publish Release first." }

# The pause measurement holds the foreground while foreground.lock is held (AGENTS.md, DW-143); the wait can be long,
# so the checks of what it may find running come after it.
$lockReason = Wait-ForegroundLock
if ($lockReason) { Write-Host "VERDICT could not run: $lockReason"; exit 2 }
if (@(Get-Process -Name 'MediaStation', 'Moonlight' -ErrorAction SilentlyContinue).Count -gt 0) { Write-Host 'VERDICT could not run: MediaStation or Moonlight is already running; close it and retry.'; exit 2 }

# The host and app of M1: the parameters, else the first `moonlight` entry of the real apps.json.
if ($hadApps -and ([string]::IsNullOrWhiteSpace($MoonlightHost) -or [string]::IsNullOrWhiteSpace($MoonlightApp))) {
    $real = @((Get-Content -LiteralPath $appsPath -Raw -Encoding UTF8 | ConvertFrom-Json).apps | Where-Object { $_.type -eq 'moonlight' })
    if ($real.Count -gt 0) {
        if ([string]::IsNullOrWhiteSpace($MoonlightHost)) { $MoonlightHost = [string]$real[0].host }
        if ([string]::IsNullOrWhiteSpace($MoonlightApp)) { $MoonlightApp = [string]$real[0].app }
    }
}
if ([string]::IsNullOrWhiteSpace($MoonlightApp)) { $MoonlightApp = 'Desktop' }
if ([string]::IsNullOrWhiteSpace($MoonlightHost)) { Write-Host 'VERDICT could not run: no moonlight entry in the real apps.json and no -MoonlightHost.'; exit 2 }

# The client is resolved as the product does; without it neither M1 nor M2 has a stream to start.
$clientPath = Get-MoonlightClientPath -ConfigDir $configDir
if (-not (Test-Path -LiteralPath $clientPath)) { Write-Host "VERDICT could not run: Moonlight.exe not found: $clientPath"; exit 2 }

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
if ($m1Reason.Length -gt 0) { Note "M1 not applicable: $m1Reason" }

if (Test-Path -LiteralPath $backupPath) { Move-Item -LiteralPath $backupPath -Destination $appsPath -Force }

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
      try {
        $AppId = 'moonlight-host'
        Note '=== M1. OK on the tile ==='
        Write-Apps -AppId $AppId -StreamHost $MoonlightHost -App $MoonlightApp
        $app = Start-MediaStation
        Note ('MediaStation pid {0}, tile {1} -> {2}/{3}, client {4}' -f $app.Id, $AppId, $MoonlightHost, $MoonlightApp, $clientPath)
        Add-Problems (Get-HostLogProblems -Entries @(Get-RunEntries -ProcessId $app.Id))
        $beforeAttached = @(Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached').Count
        if ($beforeAttached -ne 0) { Problem "M1: appWindowAttached x$beforeAttached before OK" }
        if ((Get-MoonlightCount) -ne 0) { Problem 'M1: a Moonlight process runs before OK' }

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
        if (-not (Wait-State -App $app -Mark $mark -AppId $AppId -To 'notRunning' -Seconds 40)) { Problem 'M1: the tile did not reach notRunning after Zamknij' }
        $gone = Wait-For -Seconds 15 -Condition { (Get-MoonlightCount) -eq 0 }
        $windowGone = Wait-For -Seconds 5 -Condition { -not $native::IsWindow($window) }
        $modeAfter = Get-MonitorMode
        Add-Problems (Get-CloseProblems -Entries @(Get-Since -App $app -Mark $mark) -AppId $AppId)
        if (-not $gone) { Problem 'M1: a Moonlight process is left after Zamknij' }
        if (-not $windowGone) { Problem 'M1: the stream window still exists after Zamknij' }
        Add-Problems (Get-ModeProblems -Before $modeBefore -After $modeAfter -When 'after Zamknij')
        Note "M1: Moonlight gone $gone, window gone $windowGone, monitor mode after [$modeAfter]"
        [void](Save-Evidence -Stage 'm1-closed' -Extra @{ moonlightGone = $gone; windowGone = $windowGone; modeAfter = $modeAfter })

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

    # M2: a host that does not exist ends in an error state, not a hang.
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
    Add-Problems (Get-SingleWarnProblems -Entries $entries -ErrorCode 'windowNotFound')
    if (-not $gone) { Problem 'M2: a Moonlight process is left after the failed start' }
    if (-not $alive) { Problem 'M2: MediaStation is not running after the failed start' }
    if ($snapshotsSince -lt 1) { Problem 'M2: MediaStation published no snapshot after OK' }
    [void](Save-Evidence -Stage 'm2-failed' -Extra @{ reason = $reason; moonlightGone = $gone; mediaStationAlive = $alive; snapshotsSinceOk = $snapshotsSince; startingTimeout = $startingTimeout })
    Note '=== M2. Zamknij from Failed ==='
    Add-Problems (Get-CloseFromFailedProblems -Entries (Close-FailedTile -App $app -AppId $AppId -Phase 'M2') -AppId $AppId)
    $all = @(Get-RunEntries -ProcessId $app.Id)
    Add-Problems (Get-HostLogProblems -Entries $all)
    Add-Problems (Get-UnexpectedLogProblems -Entries $all -Allowed @('appIconMissing') -AllowedCommandErrors @('windowNotFound'))
    Stop-MediaStation -App $app
    $app = $null

    # M3 (ticket 10.4): the client file does not exist, whatever the host does. Only `moonlightExe` of settings.json changes, and `finally` puts the file back.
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
    Add-Problems (Get-SingleWarnProblems -Entries $entries -ErrorCode 'clientNotFound')
    Add-Problems (Get-NoClientProblems -Entries @(Get-RunEntries -ProcessId $app.Id) -ExpectedPath $missingClient)
    if (-not $gone) { Problem 'M3: a Moonlight process runs although the client does not exist' }
    [void](Save-Evidence -Stage 'm3-failed' -Extra @{ moonlightExe = $missingClient; moonlightGone = $gone })
    Note '=== M3. Zamknij from Failed ==='
    Add-Problems (Get-CloseFromFailedProblems -Entries (Close-FailedTile -App $app -AppId $AppId -Phase 'M3') -AppId $AppId)
    $all = @(Get-RunEntries -ProcessId $app.Id)
    Add-Problems (Get-HostLogProblems -Entries $all)
    Add-Problems (Get-UnexpectedLogProblems -Entries $all -Allowed @('appIconMissing') -AllowedCommandErrors @('clientNotFound'))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary'; m1 = $(if ($m1Reason.Length -gt 0) { "not applicable: $m1Reason" } else { 'run' }); problems = @($problems) })
}
catch {
    $problems.Add('run aborted: ' + $_.Exception.Message)
}
finally {
    Remove-Item Env:\MEDIASTATION_DEV_HARNESS -ErrorAction SilentlyContinue
    Stop-MediaStation -App $app
    Close-LeftoverMoonlight
    if (Test-Path -LiteralPath $backupPath) { Move-Item -LiteralPath $backupPath -Destination $appsPath -Force }
    elseif (-not $hadApps -and (Test-Path -LiteralPath $appsPath)) { Remove-Item -LiteralPath $appsPath -Force -ErrorAction SilentlyContinue }
    if (Test-Path -LiteralPath $settingsBackupPath) { Move-Item -LiteralPath $settingsBackupPath -Destination $settingsPath -Force }
    elseif (-not $hadSettings -and (Test-Path -LiteralPath $settingsPath)) { Remove-Item -LiteralPath $settingsPath -Force -ErrorAction SilentlyContinue }
}

Write-Host ''
Write-Host ('Evidence: ' + $evidenceDir)
if ($problems.Count -gt 0) {
    Write-Host ('FAIL ({0} problems)' -f $problems.Count) -ForegroundColor Red
    $problems | ForEach-Object { Write-Host ('  - ' + $_) }
    exit 1
}

if ($m1Reason.Length -gt 0) {
    Write-Host "PASS (M1 not applicable: $m1Reason): M2 a tile of a host that does not exist and M3 a client that does not exist each ended in starting>failed before the Starting deadline with one warn commandFailed, no window and no Moonlight process, and Zamknij left Failed in seconds." -ForegroundColor Green
}
else {
    Write-Host 'PASS: M1 OK on a moonlight tile started the stream borderless through MoonlightHost (one appLaunch with the CLI arguments, one appWindowAttached of the SDL_app window with the launch pid, foreground, no caption, the monitor mode unchanged) and Zamknij closed it with one processExited; M2 a host that does not exist and M3 a client that does not exist each ended in starting>failed before the Starting deadline with one warn commandFailed, and Zamknij left Failed in seconds.' -ForegroundColor Green
}
exit 0
