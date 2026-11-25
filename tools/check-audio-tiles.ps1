<#
.SYNOPSIS
    Ticket 10.11 check: the audio rule of AD-5 across the tiles. Only the foreground app is heard after Netflix and Moonlight are switched with OK and Home, in several rounds.

.DESCRIPTION
    Starts MediaStation with a generated `apps.json` of two tiles in the category `video`: a web tile (Netflix, in a copy of `profiles\netflix`) first and a
    `moonlight` tile second. The real file is copied and put back in `finally` (byte for byte; one that did not exist is removed again), and so is `settings.json`
    when the Moonlight stand-in needs `moonlightExe`. Then it switches: OK on the web tile (start), and -Cycles times Home over the web app, OK on the Moonlight
    tile, Home over Moonlight, OK on the web tile (so 4 switches per cycle, plus the start; at least 8 are required). After each switch it asserts:
      rule    the log has a new `audioRuleApplied` for each tree whose state changed, and the last rule of each tree is the expected one: `muted:false` for the
              app in the foreground, `muted:true` for the app in the background and for both on Home (AD-5; for Netflix after `pauseResolved`);
      mixer   `tools/audio-probe sessions --roots <web>,<moonlight>` (polled every ~200 ms for up to 3 s) shows every session (not Expired) of the foreground
              tree unmuted and every session of the other tree muted; "muted" is the mute flag or all channels at 0 (the product's fallback). Sessions outside the
              two trees are not judged. The mixer agrees with the last `audioRuleApplied` of each tree;
      new     a tone process started with `audio-probe spawn-tone --parent <rootPid>` is a new audio session of that tree; each tone runs from its own copy of the
              exe (`tone-<n>.exe`), because Windows remembers a mute per exe path and would start it muted. Under the app in the background it appears in at most
              3 s in that tree, is muted within 2 s of appearing and still one sweep later, and the log has `audioSessionMuted {rootPid, pid}`; under the app in
              the foreground it is unmuted within 2 s and still one sweep later, and the log has no `audioSessionMuted` for it. On Home both trees get a tone.
              Each tone is unmuted before it is killed; one `newSession` record per tone goes to `audio-tiles.jsonl`.
    Every `appLaunch` of another app than the one switched to, and every `appStateChanged` of a third app, is a problem. At the end the run has at least 8
    switches, no unexpected `warn`/`error` (except `appIconMissing`), the Netflix position is back within 5 s, and after `CloseMainWindow` of MediaStation (which
    unmutes every tree, AD-5) no session of the two trees is muted. The clients are closed only after that: Windows remembers the mute of an application.
    A row per switch: `switch N <from>-><to>: rule=ok mixer fg=<k unmuted>/<k> bg=<k muted>/<k> newBg=<ms> newFg=<ms>`; the numbers go to `<ShotsDir>\audio-tiles.jsonl`.

    The Netflix account is touched only as the other live checks do: `profiles\netflix` is copied (robocopy) to `profiles\netflix-audio-check` with its own tile
    (cdpPort 9230), the profile gate is passed with `Wait-Browse`, the first `progress-card` is opened by address (`/watch/<jbv>`), and the position is put back at
    the end. The real tile and profile are not touched; no title, `jbv` or profile name reaches the output. Netflix is resumed after each return by the product (OK on
    the paused `/watch`, `action ok` -> `video.play()`); the pause path (`SendPagePause` -> `pauseResolved` -> mute) runs as the product gives it.

    Stand-ins (best-effort, each ends the run as "not applicable" with its reason, after the assertions passed):
      Moonlight   the host does not answer on -SunshinePort, there is no client or no `moonlight` entry, or -MoonlightStandIn: `tools/sdl-app-standin` (an SDL_app window)
                  with `SDL_APP_STANDIN_TONE` = a copy of the built `audio-probe.exe` (`standin-tone.exe`), which it starts as its child with a 440 Hz tone.
      Netflix     no `profiles\netflix`, the login or `limit` screen, no `progress-card`, the video does not play within 30 s, or -NetflixStandIn: a second pass with the tile
                  `audio-tone-check` (service `audio-tone-sample`, cdpPort 9231, an empty profile of its own) on https://example.com/, where the script of
                  `tools/fixtures/harness-audio.html` plays the tone (needs the network, as check-browserhost-action.ps1). A Netflix that does not resume after OK is a problem.
    A problem in an aborted or stand-in pass counts too. A pass that went to the stand-in is not repeated.

    Before it starts anything it waits up to -LockWaitMinutes for foreground.lock (AGENTS.md, DW-143); MediaStation or Moonlight already running, no publish, a build of
    audio-probe or the stand-in that fails, no default audio render device, or an `audio-probe selftest` that fails (the reader does not follow a mute written on its own tone
    session, so its readings cannot be trusted) end the run with `VERDICT could not run`. Closes only the processes it started or whose pid
    `appLaunch` gave; no `taskkill` of others.

    Exit code: 0 `VERDICT PASS` (both sides real, no problem); 1 `VERDICT FAIL (n problems)`; 2 `VERDICT not applicable: <reasons>; stand-in assertions passed` or
    `VERDICT could not run: <reason>`.

.PARAMETER Cycles
    Rounds of the four switches (default 3, 2-20).

.PARAMETER MoonlightHost
    The host of the Moonlight tile (default: `host` of the first `moonlight` entry of the real apps.json).

.PARAMETER MoonlightStandIn
    Use the SDL_app stand-in with a tone instead of the real Moonlight client.

.PARAMETER NetflixStandIn
    Use the tone page (audio-tone-sample) instead of Netflix.

.PARAMETER SelfTest
    Runs the verdict functions on fabricated entries and sessions and exits; starts nothing.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1 -NetflixStandIn -MoonlightStandIn
#>
param(
    [ValidateRange(2, 20)][int]$Cycles = 3,
    [string]$MoonlightHost = '',
    [string]$MoonlightApp = '',
    [ValidateRange(1, 65535)][int]$SunshinePort = 47989,
    [switch]$MoonlightStandIn,
    [switch]$NetflixStandIn,
    [string]$MediaStation = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [string]$ShotsDir = '',
    [ValidateRange(10, 120)][int]$HelloSeconds = 45,
    [ValidateRange(10, 300)][int]$CardsSeconds = 60,
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240,
    [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
# Started from PowerShell 7, Windows PowerShell inherits a PSModulePath without its own modules (NetTCPIP, for Get-NetTCPConnection); DW-182.
Set-ChecksPSModulePath

# Known red steps of this check, each named with its DW entry (AGENTS.md); none today. A problem whose text starts with a listed step is left out of the verdict.
$ExcludedSteps = @()
$allowedWarnings = @('appIconMissing')
$MinSwitches = 8
$AppearLimitMs = 3000
$SettleLimitMs = 2000
$StandInHost = 'mediastation-standin.invalid'
$StreamClass = 'SDL_app'

# --- Verdicts: pure functions over log entries and mixer readings, run by -SelfTest. ---

# The last `audioRuleApplied` of a root pid in the entries (the rule that stands at the end of the step), or $null. Copy of Get-LastRule of tools/check-moonlight-return.ps1.
function Get-LastRule {
    param([object[]]$Entries, [int]$RootPid)
    return @($Entries | Where-Object { $_.msg -eq 'audioRuleApplied' -and [int]$_.data.rootPid -eq $RootPid }) | Select-Object -Last 1
}

# A warn or error is expected only when its message is in -Allowed. Copy of Get-UnexpectedLogProblems of tools/check-moonlight-return.ps1.
function Get-UnexpectedLogProblems {
    param([object[]]$Entries, [string[]]$Allowed)
    return @($Entries | Where-Object { $_.level -in @('warn', 'error') -and $Allowed -notcontains $_.msg } | ForEach-Object { 'unexpected log {0}: {1} {2}' -f $_.level, $_.msg, ($_.data | ConvertTo-Json -Compress -Depth 4) })
}

# Hash of a file or 'absent'; the files of the run are compared by it before and after. Copy of Get-FileState of tools/check-moonlight-return.ps1.
function Get-FileState {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return 'absent' }
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($sha.ComputeHash([System.IO.File]::ReadAllBytes($Path))).Replace('-', '') } finally { $sha.Dispose() }
}

function Get-RestoreProblems {
    param([string]$Name, [string]$Before, [string]$After)
    if ($Before -ne $After) { return @("$Name differs after the run: before $Before, after $After") }
    return @()
}

# Which tree is heard in a state: `web`, `moonlight` or `home` (nobody). Roots maps 'web'/'moonlight' to a root pid (0 or missing: the app is not running yet).
# The result maps each running root pid to whether its sessions must be muted.
function Get-ExpectedMutes {
    param([string]$State, [hashtable]$Roots)
    $expect = @{}
    foreach ($kind in @('web', 'moonlight')) {
        $root = if ($Roots.ContainsKey($kind)) { [int]$Roots[$kind] } else { 0 }
        if ($root -gt 0) { $expect[$root] = ($State -ne $kind) }
    }
    return $expect
}

# The roots whose expected state differs from the previous one (or that had none): each needs a new `audioRuleApplied` after the key.
function Get-ChangedRoots {
    param([hashtable]$Expect, [hashtable]$Previous)
    return [int[]]@($Expect.Keys | Where-Object { -not $Previous.ContainsKey($_) -or [bool]$Previous[$_] -ne [bool]$Expect[$_] })
}

# The log against the expected state. -All is every entry of the run so far, -Since the entries after the key. A changed root needs a new rule since the key.
function Get-RuleProblems {
    param([object[]]$All, [object[]]$Since, [hashtable]$Expect, [int[]]$Changed, [string]$Label)
    $problems = @()
    foreach ($root in @($Expect.Keys | Sort-Object)) {
        $want = [bool]$Expect[$root]
        $fresh = Get-LastRule -Entries $Since -RootPid $root
        if (@($Changed) -contains $root -and $null -eq $fresh) { $problems += "${Label}: no new audioRuleApplied for rootPid $root after the key"; continue }
        $last = if ($null -ne $fresh) { $fresh } else { Get-LastRule -Entries $All -RootPid $root }
        if ($null -eq $last) { $problems += "${Label}: no audioRuleApplied for rootPid $root in the run" }
        elseif ([bool]$last.data.muted -ne $want) { $problems += "${Label}: the last audioRuleApplied of rootPid $root has muted:$($last.data.muted), expected $($want.ToString().ToLowerInvariant())" }
    }
    return $problems
}

# The mixer against the expected state: every session (not Expired) of a tree must be muted or unmuted as the tree is. Sessions outside the trees are not judged.
function Get-MixerProblems {
    param([object[]]$Sessions, [hashtable]$Expect, [string]$Label)
    $problems = @()
    foreach ($root in @($Expect.Keys | Sort-Object)) {
        $want = [bool]$Expect[$root]
        foreach ($session in @($Sessions | Where-Object { $null -ne $_.root -and [int]$_.root -eq [int]$root -and [string]$_.state -ne 'expired' })) {
            if ([bool]$session.muted -ne $want) {
                $problems += ('{0}: mixer session pid {1} of rootPid {2} is {3}, expected {4}' -f $Label, $session.pid, $root, $(if ($session.muted) { 'muted' } else { 'unmuted' }), $(if ($want) { 'muted' } else { 'unmuted' }))
            }
        }
    }
    return $problems
}

# The mixer agrees with the last `audioRuleApplied` of the tree: the rule is the state the router asked for.
function Get-AgreementProblems {
    param([object[]]$All, [object[]]$Sessions, [hashtable]$Expect, [string]$Label)
    $problems = @()
    foreach ($root in @($Expect.Keys | Sort-Object)) {
        $last = Get-LastRule -Entries $All -RootPid $root
        if ($null -eq $last) { continue }
        foreach ($session in @($Sessions | Where-Object { $null -ne $_.root -and [int]$_.root -eq [int]$root -and [string]$_.state -ne 'expired' })) {
            if ([bool]$session.muted -ne [bool]$last.data.muted) { $problems += "${Label}: mixer session pid $($session.pid) of rootPid $root is muted:$($session.muted), the log's last rule says muted:$($last.data.muted)" }
        }
    }
    return $problems
}

# A tone process started under a root is a new session of that tree. -AppearMs and -SettledMs are measured from the start of the process (null: never within the limit).
# Under a tree that must be muted: seen in 3 s, muted within 2 s of appearing, still muted one sweep later, `audioSessionMuted {rootPid, pid}` logged. Each tone runs from its own copy of the
# exe, so Windows has no remembered mute for it and a session first seen muted was muted by the product, which logs it (independent review of 10.11: with one shared exe 11 of 17 tones
# started muted by the mute Windows kept from the previous tone, and an exemption for them hid the product's path). Under the foreground tree: unmuted within 2 s, still unmuted one sweep
# later, no `audioSessionMuted` for it. -InTree $false: the tone's session was seen under another root than the one it was started under.
function Get-NewSessionProblems {
    param($AppearMs, $SettledMs, [bool]$ExpectMuted, [bool]$LoggedMuted, [bool]$FirstSeenMuted, [string]$Label, [bool]$InTree = $true, [bool]$Relapsed = $false)
    $kind = if ($ExpectMuted) { 'background' } else { 'foreground' }
    $state = if ($ExpectMuted) { 'muted' } else { 'unmuted' }
    if ($null -eq $AppearMs -or [int]$AppearMs -gt $AppearLimitMs) { return @("${Label}: new session ($kind): no session of the tone within $AppearLimitMs ms") }
    $problems = @()
    if (-not $InTree) { $problems += "${Label}: new session ($kind): the tone's session is not in the tree it was started under" }
    if ($null -eq $SettledMs) { $problems += "${Label}: new session ($kind): not $state within $SettleLimitMs ms of appearing (appeared after $AppearMs ms)" }
    elseif ([int]$SettledMs - [int]$AppearMs -gt $SettleLimitMs) { $problems += "${Label}: new session ($kind): $state after $([int]$SettledMs - [int]$AppearMs) ms, expected within $SettleLimitMs ms of appearing" }
    if ($Relapsed) { $problems += "${Label}: new session ($kind): no longer $state one sweep after it was" }
    if ($ExpectMuted -and -not $LoggedMuted) { $problems += "${Label}: new session ($kind): no audioSessionMuted for it under its root in the log" }
    if (-not $ExpectMuted -and $LoggedMuted) { $problems += "${Label}: new session ($kind): audioSessionMuted logged for a session of the foreground tree" }
    return $problems
}

# Any app other than the ones the switch involves started or changed state.
function Get-OtherAppProblems {
    param([object[]]$Entries, [string[]]$Allowed, [string]$Label)
    $problems = @()
    foreach ($entry in @($Entries | Where-Object { $_.msg -in @('appLaunch', 'appStateChanged') -and $Allowed -notcontains [string]$_.data.appId })) {
        $problems += "${Label}: $($entry.msg) of '$($entry.data.appId)', expected only $($Allowed -join ', ')"
    }
    return $problems
}

function Get-SwitchCountProblems {
    param([int]$Count, [int]$Min)
    if ($Count -lt $Min) { return @("only $Count switches, expected at least $Min") }
    return @()
}

# The output of `audio-probe selftest` (the tool mutes its own tone child and reads it back): '' when the reader followed the write, else the reason to stop.
# Not named $selfTest: PowerShell variables are case-insensitive and the script has a -SelfTest switch.
function Get-ProbeReaderProblem {
    param([string]$Text)
    $reading = $null
    try { $reading = $Text | ConvertFrom-Json } catch { $reading = $null }
    if ($null -eq $reading) { return "unreadable output '$("$Text".Trim())'" }
    if ($null -ne $reading.error) { return [string]$reading.error }
    if ($reading.ok -ne $true) { return "no ok in the output '$("$Text".Trim())'" }
    return ''
}

# After MediaStation closed: AD-5 unmutes every tree with a rule, so no session of a tree is muted.
function Get-CloseProblems {
    param([object[]]$Sessions, [int[]]$Roots)
    $problems = @()
    foreach ($session in @($Sessions | Where-Object { $null -ne $_.root -and @($Roots) -contains [int]$_.root -and [string]$_.state -ne 'expired' -and $_.muted })) {
        $problems += "close: mixer session pid $($session.pid) of rootPid $($session.root) is still muted after MediaStation closed"
    }
    return $problems
}

# Own sessions: those of a tree that are not one of the tone processes of the check. Empty reason when the tree had one.
function Get-OwnSessionReason {
    param([string]$Site, [int]$OwnSeen, [string[]]$ClientLogLines, [bool]$StandIn)
    if ($OwnSeen -gt 0) { return '' }
    if (@($ClientLogLines | Where-Object { $_ -match 'Failed to open audio device' }).Count -gt 0) { return "$Site own audio sessions not applicable: the client log says `"Failed to open audio device`"" }
    if ($StandIn) { return "$Site own audio sessions not applicable: the stand-in's tone child was not seen in the mixer" }
    return "$Site own audio sessions not applicable: no session of the app itself was seen in the mixer (nothing was playing)"
}

# The stand-in's own record: the tone child was started (`tone`) and never failed (`toneFailed`). Events is empty when the stand-in never started.
function Get-StandInToneProblems {
    param([object[]]$Events)
    if (@($Events | Where-Object { $_.event -eq 'start' }).Count -eq 0) { return @() }
    $problems = @()
    foreach ($failed in @($Events | Where-Object { $_.event -eq 'toneFailed' })) { $problems += "the stand-in could not start its tone: $($failed.reason)" }
    if (@($Events | Where-Object { $_.event -eq 'tone' }).Count -eq 0 -and $problems.Count -eq 0) { $problems += 'the stand-in logged no tone event, so the Moonlight side had no audio session of its own' }
    return $problems
}

# A problem of a listed known red step is left out of the verdict.
function Get-VerdictProblems {
    param([string[]]$Problems, [string[]]$Excluded)
    return @($Problems | Where-Object { $text = $_; @($Excluded | Where-Object { $text.StartsWith($_) }).Count -eq 0 })
}

function Get-NotApplicableText {
    param([string]$Netflix, [string]$Moonlight)
    if ($Netflix -eq 'stand-in requested' -and $Moonlight -eq 'stand-in requested') { return 'stand-ins requested' }
    $parts = @()
    if ($Netflix.Length -gt 0) { $parts += "Netflix: $Netflix" }
    if ($Moonlight.Length -gt 0) { $parts += "Moonlight: $Moonlight" }
    return ($parts -join '; ')
}

function Get-Verdict {
    param([int]$ProblemCount, [string]$NotApplicable)
    if ($ProblemCount -gt 0) { return [pscustomobject]@{ Line = "VERDICT FAIL ($ProblemCount problems)"; Code = 1 } }
    if ($NotApplicable.Length -gt 0) { return [pscustomobject]@{ Line = "VERDICT not applicable: $NotApplicable; stand-in assertions passed"; Code = 2 } }
    return [pscustomobject]@{ Line = 'VERDICT PASS'; Code = 0 }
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
    function S {
        param([int]$SessionPid, $Root, [bool]$Muted, [string]$State = 'active')
        return [pscustomobject]@{ pid = $SessionPid; root = $Root; muted = $Muted; state = $State }
    }
    $web = 700
    $ml = 800
    $roots = @{ web = $web; moonlight = $ml }

    # Expected state per switch.
    $e = Get-ExpectedMutes -State 'web' -Roots $roots
    Expect 'expect web foreground' @(if ($e[$web] -eq $false -and $e[$ml] -eq $true) { '' } else { "web=$($e[$web]) ml=$($e[$ml])" })
    $e = Get-ExpectedMutes -State 'home' -Roots $roots
    Expect 'expect home mutes both' @(if ($e[$web] -eq $true -and $e[$ml] -eq $true) { '' } else { 'not both muted' })
    $e = Get-ExpectedMutes -State 'moonlight' -Roots @{ web = $web }
    Expect 'expect skips an app that is not running' @(if ($e.Count -eq 1 -and $e[$web] -eq $true) { '' } else { "count $($e.Count)" })
    Expect 'changed roots: all new' @(if ((Get-ChangedRoots -Expect (Get-ExpectedMutes -State 'web' -Roots $roots) -Previous @{}).Count -eq 2) { '' } else { 'not 2' })
    Expect 'changed roots: only the toggled' @(if (@(Get-ChangedRoots -Expect (Get-ExpectedMutes -State 'moonlight' -Roots $roots) -Previous (Get-ExpectedMutes -State 'web' -Roots $roots)).Count -eq 2) { '' } else { 'not 2' })
    Expect 'changed roots: home to home' @(if (@(Get-ChangedRoots -Expect (Get-ExpectedMutes -State 'home' -Roots $roots) -Previous (Get-ExpectedMutes -State 'home' -Roots $roots)).Count -eq 0) { '' } else { 'not 0' })

    # The log.
    $webOn = E 'audioRuleApplied' @{ rootPid = $web; muted = $false; sessions = 1 }
    $webOff = E 'audioRuleApplied' @{ rootPid = $web; muted = $true; sessions = 1 }
    $mlOn = E 'audioRuleApplied' @{ rootPid = $ml; muted = $false; sessions = 1 }
    $mlOff = E 'audioRuleApplied' @{ rootPid = $ml; muted = $true; sessions = 1 }
    $toMl = Get-ExpectedMutes -State 'moonlight' -Roots $roots
    Expect 'rule pass: both flipped' (Get-RuleProblems -All @($webOn, $webOff, $mlOn) -Since @($webOff, $mlOn) -Expect $toMl -Changed @($web, $ml) -Label 's')
    Expect 'rule fail: no new rule for a changed root' (Get-RuleProblems -All @($webOn, $webOff, $mlOn) -Since @($webOff) -Expect $toMl -Changed @($web, $ml) -Label 's') -Contains "no new audioRuleApplied for rootPid $ml"
    Expect 'rule pass: unchanged root keeps its earlier rule' (Get-RuleProblems -All @($webOn, $webOff, $mlOn) -Since @($webOff) -Expect $toMl -Changed @($web) -Label 's')
    Expect 'rule fail: wrong state' (Get-RuleProblems -All @($webOn, $mlOn) -Since @($webOn, $mlOn) -Expect $toMl -Changed @($web, $ml) -Label 's') -Contains "rootPid $web has muted:False, expected true"
    Expect 'rule fail: no rule at all' (Get-RuleProblems -All @() -Since @() -Expect $toMl -Changed @() -Label 's') -Contains 'no audioRuleApplied for rootPid'
    Expect 'rule pass: Home mutes both' (Get-RuleProblems -All @($webOn, $mlOn, $webOff, $mlOff) -Since @($webOff, $mlOff) -Expect (Get-ExpectedMutes -State 'home' -Roots $roots) -Changed @($web, $ml) -Label 's')

    # The mixer.
    $good = @((S 71 $web $false), (S 72 $ml $true), (S 5 $null $false))
    Expect 'mixer pass: foreground unmuted, background muted' (Get-MixerProblems -Sessions $good -Expect (Get-ExpectedMutes -State 'web' -Roots $roots) -Label 's')
    Expect 'mixer fail: background session unmuted' (Get-MixerProblems -Sessions @((S 71 $web $false), (S 72 $ml $false)) -Expect (Get-ExpectedMutes -State 'web' -Roots $roots) -Label 's') -Contains "pid 72 of rootPid $ml is unmuted, expected muted"
    Expect 'mixer fail: foreground session muted' (Get-MixerProblems -Sessions @((S 71 $web $true)) -Expect (Get-ExpectedMutes -State 'web' -Roots $roots) -Label 's') -Contains "pid 71 of rootPid $web is muted, expected unmuted"
    Expect 'mixer pass: an Expired session is skipped' (Get-MixerProblems -Sessions @((S 71 $web $false), (S 72 $ml $false 'expired')) -Expect (Get-ExpectedMutes -State 'web' -Roots $roots) -Label 's')
    Expect 'mixer pass: a session outside the trees is skipped' (Get-MixerProblems -Sessions @((S 9 $null $false), (S 10 12345 $false)) -Expect (Get-ExpectedMutes -State 'home' -Roots $roots) -Label 's')
    Expect 'mixer fail: Home with an unmuted session in a tree' (Get-MixerProblems -Sessions @((S 71 $web $false), (S 72 $ml $true)) -Expect (Get-ExpectedMutes -State 'home' -Roots $roots) -Label 's') -Contains "pid 71 of rootPid $web is unmuted, expected muted"
    # A session whose channels are all 0 comes from audio-probe as muted:true (the product's fallback for a session without the mute flag); the function reads `muted` only.
    Expect 'mixer pass: muted by channels only' (Get-MixerProblems -Sessions @((S 72 $ml $true)) -Expect (Get-ExpectedMutes -State 'web' -Roots $roots) -Label 's')
    Expect 'agreement pass' (Get-AgreementProblems -All @($webOff, $mlOn) -Sessions @((S 71 $web $true), (S 72 $ml $false)) -Expect $toMl -Label 's')
    Expect 'agreement fail: the mixer differs from the log' (Get-AgreementProblems -All @($webOff, $mlOn) -Sessions @((S 71 $web $false)) -Expect $toMl -Label 's') -Contains "pid 71 of rootPid $web is muted:False, the log's last rule says muted:True"

    # New sessions.
    Expect 'new background pass: 1.2 s after appearing' (Get-NewSessionProblems -AppearMs 400 -SettledMs 1600 -ExpectMuted $true -LoggedMuted $true -FirstSeenMuted $false -Label 's')
    Expect 'new background fail: muted 2.5 s after appearing' (Get-NewSessionProblems -AppearMs 400 -SettledMs 2900 -ExpectMuted $true -LoggedMuted $true -FirstSeenMuted $false -Label 's') -Contains 'muted after 2500 ms'
    Expect 'new background fail: never muted' (Get-NewSessionProblems -AppearMs 400 -SettledMs $null -ExpectMuted $true -LoggedMuted $false -FirstSeenMuted $false -Label 's') -Contains 'not muted within 2000 ms'
    Expect 'new background fail: no audioSessionMuted' (Get-NewSessionProblems -AppearMs 400 -SettledMs 900 -ExpectMuted $true -LoggedMuted $false -FirstSeenMuted $false -Label 's') -Contains 'no audioSessionMuted'
    Expect 'new background fail: first seen muted without audioSessionMuted' (Get-NewSessionProblems -AppearMs 400 -SettledMs 400 -ExpectMuted $true -LoggedMuted $false -FirstSeenMuted $true -Label 's') -Contains 'no audioSessionMuted'
    Expect 'new background pass: first seen muted with audioSessionMuted' (Get-NewSessionProblems -AppearMs 400 -SettledMs 400 -ExpectMuted $true -LoggedMuted $true -FirstSeenMuted $true -Label 's')
    Expect 'new background fail: unmuted again one sweep later' (Get-NewSessionProblems -AppearMs 400 -SettledMs 900 -ExpectMuted $true -LoggedMuted $true -FirstSeenMuted $false -Relapsed $true -Label 's') -Contains 'no longer muted one sweep after'
    Expect 'new fail: the tone is under another root' (Get-NewSessionProblems -AppearMs 400 -SettledMs 900 -ExpectMuted $true -LoggedMuted $true -FirstSeenMuted $false -InTree $false -Label 's') -Contains 'not in the tree it was started under'
    Expect 'new fail: the session never appeared' (Get-NewSessionProblems -AppearMs $null -SettledMs $null -ExpectMuted $true -LoggedMuted $false -FirstSeenMuted $false -Label 's') -Contains 'no session of the tone within 3000 ms'
    Expect 'new fail: the session appeared after 3.4 s' (Get-NewSessionProblems -AppearMs 3400 -SettledMs 3500 -ExpectMuted $true -LoggedMuted $true -FirstSeenMuted $false -Label 's') -Contains 'no session of the tone'
    Expect 'new foreground pass' (Get-NewSessionProblems -AppearMs 500 -SettledMs 900 -ExpectMuted $false -LoggedMuted $false -FirstSeenMuted $false -Label 's')
    Expect 'new foreground fail: muted by the product' (Get-NewSessionProblems -AppearMs 500 -SettledMs 900 -ExpectMuted $false -LoggedMuted $true -FirstSeenMuted $false -Label 's') -Contains 'audioSessionMuted logged for a session of the foreground tree'
    Expect 'new foreground fail: stays muted' (Get-NewSessionProblems -AppearMs 500 -SettledMs $null -ExpectMuted $false -LoggedMuted $false -FirstSeenMuted $true -Label 's') -Contains 'not unmuted within 2000 ms'

    # The stand-in's record.
    $standInStart = [pscustomobject]@{ event = 'start' }
    $standInTone = [pscustomobject]@{ event = 'tone' }
    $standInFailed = [pscustomobject]@{ event = 'toneFailed'; reason = 'AssignProcessToJobObject 5' }
    Expect 'stand-in tone pass: start and tone' (Get-StandInToneProblems -Events @($standInStart, $standInTone))
    Expect 'stand-in tone fail: toneFailed' (Get-StandInToneProblems -Events @($standInStart, $standInFailed)) -Contains 'AssignProcessToJobObject 5'
    Expect 'stand-in tone fail: no tone event' (Get-StandInToneProblems -Events @($standInStart)) -Contains 'no tone event'
    Expect 'stand-in tone pass: never started' (Get-StandInToneProblems -Events @())

    # The run.
    Expect 'reader pass: the selftest followed the write' (Get-ProbeReaderProblem -Text '{"ok":true,"steps":["a","b"]}')
    Expect 'reader fail: an error of the tool' (Get-ProbeReaderProblem -Text '{"error":"selftest: the session of 7 does not answer ISimpleAudioVolume"}') -Contains 'does not answer ISimpleAudioVolume'
    Expect 'reader fail: empty output' (Get-ProbeReaderProblem -Text '') -Contains 'unreadable output'
    Expect 'reader fail: not JSON' (Get-ProbeReaderProblem -Text 'oops') -Contains 'unreadable output'
    Expect 'reader fail: ok is not true' (Get-ProbeReaderProblem -Text '{"ok":false}') -Contains 'no ok in the output'
    Expect 'count pass: 13' (Get-SwitchCountProblems -Count 13 -Min 8)
    Expect 'count pass: 8' (Get-SwitchCountProblems -Count 8 -Min 8)
    Expect 'count fail: 7' (Get-SwitchCountProblems -Count 7 -Min 8) -Contains 'only 7 switches'
    Expect 'close pass: nothing muted' (Get-CloseProblems -Sessions @((S 71 $web $false), (S 72 $ml $false), (S 9 $null $true)) -Roots @($web, $ml))
    Expect 'close pass: an Expired muted session is skipped' (Get-CloseProblems -Sessions @((S 72 $ml $true 'expired')) -Roots @($web, $ml))
    Expect 'close fail: a muted session' (Get-CloseProblems -Sessions @((S 72 $ml $true)) -Roots @($web, $ml)) -Contains 'still muted after MediaStation closed'
    Expect 'other apps pass' (Get-OtherAppProblems -Entries @((E 'appStateChanged' @{ appId = 'a' }), (E 'appLaunch' @{ appId = 'b' })) -Allowed @('a', 'b') -Label 's')
    Expect 'other apps fail' (Get-OtherAppProblems -Entries @((E 'appLaunch' @{ appId = 'c' })) -Allowed @('a', 'b') -Label 's') -Contains "appLaunch of 'c'"
    Expect 'log pass: appIconMissing allowed' (Get-UnexpectedLogProblems -Entries @((E 'appIconMissing' @{} 'warn')) -Allowed $allowedWarnings)
    Expect 'log fail: audioSweepFailed' (Get-UnexpectedLogProblems -Entries @((E 'audioSweepFailed' @{ x = 1 } 'warn')) -Allowed $allowedWarnings) -Contains 'audioSweepFailed'
    Expect 'own sessions pass' (Get-OwnSessionReason -Site 'Moonlight' -OwnSeen 1 -ClientLogLines @() -StandIn $false)
    Expect 'own sessions n/a: no device' (Get-OwnSessionReason -Site 'Moonlight' -OwnSeen 0 -ClientLogLines @('x', 'Failed to open audio device') -StandIn $false) -Contains 'Failed to open audio device'
    Expect 'own sessions n/a: nothing seen' (Get-OwnSessionReason -Site 'Netflix' -OwnSeen 0 -ClientLogLines @() -StandIn $false) -Contains 'nothing was playing'
    Expect 'restore pass' (Get-RestoreProblems -Name 'apps.json' -Before 'AB' -After 'AB')
    Expect 'restore fail' (Get-RestoreProblems -Name 'apps.json' -Before 'AB' -After 'absent') -Contains 'apps.json differs after the run'
    Expect 'excluded step is left out' (Get-VerdictProblems -Problems @('step 5: x', 'switch 2: y') -Excluded @('step 5')) -Contains 'switch 2: y'
    Expect 'excluded step: nothing left' @(Get-VerdictProblems -Problems @('step 5: x') -Excluded @('step 5'))
    Expect 'verdict pass' @(if ((Get-Verdict -ProblemCount 0 -NotApplicable '').Code -eq 0) { '' } else { 'not 0' })
    Expect 'verdict n/a is exit 2' @(if ((Get-Verdict -ProblemCount 0 -NotApplicable 'x').Code -eq 2) { '' } else { 'not 2' })
    Expect 'verdict fail wins over n/a' @(if ((Get-Verdict -ProblemCount 2 -NotApplicable 'x').Code -eq 1) { '' } else { 'not 1' })
    Expect 'n/a text for both stand-ins' (Get-NotApplicableText -Netflix 'stand-in requested' -Moonlight 'stand-in requested') -Contains 'stand-ins requested'
    Expect 'n/a text for one side' (Get-NotApplicableText -Netflix 'the Netflix limit screen is showing' -Moonlight '') -Contains 'Netflix: the Netflix limit screen'

    if ($failures -gt 0) { Write-Host "$failures self-test case(s) failed"; exit 1 }
    Write-Host 'self-test OK'
    exit 0
}

# --- The live run. ---

$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
}
if ([string]::IsNullOrWhiteSpace($ShotsDir)) {
    $ShotsDir = Join-Path $LogsDir ('audio-tiles-{0}' -f [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))
}

Add-Type -AssemblyName System.Windows.Forms
if (-not ('AudioTiles.Native' -as [type])) {
    Add-Type -Namespace AudioTiles -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
[DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassNameW(IntPtr hWnd, System.Text.StringBuilder text, int maxCount);
'@
}
$native = [AudioTiles.Native]

$problems = New-Object System.Collections.Generic.List[string]
$script:notApplicable = ''
$app = $null
$runIds = New-Object System.Collections.Generic.List[int]
$ExcludedProfileDirs = @('Cache', 'Code Cache', 'GPUCache', 'CacheStorage', 'DawnCache', 'DawnGraphiteCache', 'DawnWebGPUCache', 'GraphiteDawnCache', 'ShaderCache', 'GrShaderCache', 'GPUPersistentCache', 'component_crx_cache', 'extensions_crx_cache')
$GateClicks = 8
$GateClickSeconds = 8
$ScreenSeconds = 30
$TileSelector = 'button[data-uia^="profile-selector+tile-"]'
$ProbeLetter = 'a'
$profilesRoot = Join-Path $env:LOCALAPPDATA 'MediaStation\profiles'
$sourceProfile = Join-Path $profilesRoot 'netflix'
$configDir = Join-Path $env:LOCALAPPDATA 'MediaStation\config'
$appsPath = Join-Path $configDir 'apps.json'
$inputPath = Join-Path $configDir 'input.json'
$settingsPath = Join-Path $configDir 'settings.json'
$backupPath = $appsPath + '.restore-bak'
$settingsBackupPath = $settingsPath + '.restore-bak'
$lockPath = Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'
$dpadDir = Join-Path $PSScriptRoot 'check-netflix-dpad'
$evidenceDir = $ShotsDir
$evidenceJsonl = Join-Path $ShotsDir 'audio-tiles.jsonl'

function Problem {
    param([string]$Message)
    $problems.Add($Message)
    Note "  PROBLEM: $Message"
}

function Add-Problems { param([string[]]$Messages) foreach ($message in @($Messages)) { if (-not [string]::IsNullOrEmpty($message)) { Problem $message } } }

function Stop-NotApplicable {
    # Inside a pass: its `finally` still has to clean up, so this leaves through the catch of the pass.
    param([string]$Reason)
    $script:notApplicable = $Reason
    throw "not applicable: $Reason"
}

Set-CheckContext -LogsDir $LogsDir -LockPath $lockPath -LockWaitMinutes $LockWaitMinutes -OnProblem { param($Message) Problem $Message } -Foreground { Get-Foreground } -ProfileProcesses { Get-ProfileProcesses }

# The probe's helpers and page expressions, dot-sourced into this scope (they use the variables above), as tools/check-osk-netflix.ps1 does.
foreach ($borrowed in @('helpers.ps1', 'page-expressions.ps1')) {
    $borrowedPath = Join-Path $dpadDir $borrowed
    if (-not (Test-Path -LiteralPath $borrowedPath)) { Write-Host "VERDICT could not run: missing $borrowedPath"; exit 2 }
    . $borrowedPath
}

# Copy of Test-TcpPort of tools/check-moonlight-return.ps1.
function Test-TcpPort {
    param([string]$HostName, [int]$Port)

    $client = New-Object System.Net.Sockets.TcpClient
    try {
        return ($client.ConnectAsync($HostName, $Port).Wait(2000) -and $client.Connected)
    }
    catch { return $false }
    finally { $client.Dispose() }
}

# --- Preconditions: each ends the run as could-not-run (exit 2) before anything is started. ---
if (-not (Test-Path -LiteralPath $MediaStation)) { Write-Host "VERDICT could not run: MediaStation.exe not found: $MediaStation - publish Release first."; exit 2 }
$publishDir = Split-Path -Parent $MediaStation
if (-not (Test-Path -LiteralPath (Join-Path $publishDir 'page\runtime.js'))) { Write-Host "VERDICT could not run: the publish has no page\runtime.js next to $MediaStation"; exit 2 }
if (-not (Test-Path -LiteralPath (Join-Path $publishDir 'page\drivers\netflix\manifest.json'))) { Write-Host 'VERDICT could not run: the publish has no manifest of the netflix driver'; exit 2 }
foreach ($required in @($appsPath, $inputPath)) { if (-not (Test-Path -LiteralPath $required)) { Write-Host "VERDICT could not run: $required does not exist"; exit 2 } }
$fixturePath = Join-Path $PSScriptRoot 'fixtures\harness-audio.html'
$sampleManifest = Join-Path $PSScriptRoot 'samples\page\drivers\audio-tone-sample\manifest.json'
foreach ($required in @($fixturePath, $sampleManifest)) { if (-not (Test-Path -LiteralPath $required)) { Write-Host "VERDICT could not run: $required does not exist"; exit 2 } }

# The pause measurement holds the foreground while foreground.lock is held (AGENTS.md, DW-143); the wait can be long, so the checks of what it may find running come after it.
$lockReason = Wait-ForegroundLock
if ($lockReason) { Write-Host "VERDICT could not run: $lockReason"; exit 2 }
if (@(Get-Process -Name 'MediaStation', 'Moonlight' -ErrorAction SilentlyContinue).Count -gt 0) { Write-Host 'VERDICT could not run: MediaStation or Moonlight is already running; close it and retry.'; exit 2 }
if ((Test-Path -LiteralPath $backupPath) -or (Test-Path -LiteralPath $settingsBackupPath)) { Write-Host "VERDICT could not run: an orphaned .restore-bak exists next to $appsPath; put it back (or delete it) and retry."; exit 2 }
if (@(Get-NetTCPConnection -LocalPort 9230, 9231 -State Listen -ErrorAction SilentlyContinue).Count -gt 0) { Write-Host 'VERDICT could not run: port 9230 or 9231 is already listening; free it and retry.'; exit 2 }

New-Item -ItemType Directory -Force -Path $ShotsDir | Out-Null
Set-CheckContext -NoteFile (Join-Path $ShotsDir 'run.log') -EvidenceDir $evidenceDir -EvidenceJsonl $evidenceJsonl

# The tools are built to the folder of this run, before any file of the product's configuration is touched.
$probeDir = Join-Path $ShotsDir 'audio-probe'
$standInDir = Join-Path $ShotsDir 'standin'
foreach ($build in @(@{ Project = 'audio-probe\audio-probe.csproj'; Out = $probeDir }, @{ Project = 'sdl-app-standin\sdl-app-standin.csproj'; Out = $standInDir })) {
    $project = Join-Path $PSScriptRoot $build.Project
    Note "building $project -> $($build.Out)"
    $buildOutput = @(& dotnet build $project -c Release -o $build.Out 2>&1 | ForEach-Object { [string]$_ })
    if ($LASTEXITCODE -ne 0) {
        $buildOutput | Select-Object -Last 15 | ForEach-Object { Write-Host $_ }
        Write-Host "VERDICT could not run: $($build.Project) did not build."
        exit 2
    }
}
$probeExe = Join-Path $probeDir 'audio-probe.exe'
$standInExe = Join-Path $standInDir 'sdl-app-standin.exe'
$standInEvents = Join-Path $standInDir 'standin-events.jsonl'
if (-not (Test-Path -LiteralPath $probeExe) -or -not (Test-Path -LiteralPath $standInExe)) { Write-Host 'VERDICT could not run: the built tools are missing.'; exit 2 }

function Get-Mixer {
    # The sessions of every active render device with the nearest of -Roots in the parent chain of each; throws on an error of the tool.
    param([int[]]$Roots)
    $list = (@($Roots) | Where-Object { $_ -gt 0 }) -join ','
    $arguments = @('sessions')
    if ($list.Length -gt 0) { $arguments += @('--roots', $list) }
    $text = (& $probeExe @arguments | Out-String)
    $reading = $text | ConvertFrom-Json
    if ($null -eq $reading) { throw 'audio-probe sessions: empty output' }
    if ($null -ne $reading.error) { throw "audio-probe sessions: $($reading.error)" }
    return $reading
}

$initialMixer = Get-Mixer -Roots @()
if ($initialMixer.defaultRenderDevice -ne $true) { Write-Host 'VERDICT could not run: no default audio render device'; exit 2 }

# The reader must follow a write before any reading of it is trusted (ticket 10.11: a mistyped COM interface id made every session read as unmuted, so the first
# live run reported 61 problems about a product that muted correctly). The tool mutes its own tone child by the flag the product writes and reads it back.
$probeReaderText = (& $probeExe selftest | Out-String)
$probeReaderReason = Get-ProbeReaderProblem -Text $probeReaderText
if ($probeReaderReason) {
    Write-Host "VERDICT could not run: the mixer reader does not follow a write: $probeReaderReason"
    exit 2
}
Note "audio-probe selftest ok: $(@(($probeReaderText | ConvertFrom-Json).steps) -join ' | ')"

$inputConfig = Get-Content -LiteralPath $inputPath -Raw -Encoding UTF8 | ConvertFrom-Json
$vks = @{}
foreach ($kind in 'left', 'right', 'ok', 'home') {
    $vks[$kind] = Get-KeyCode -Kind $kind
    if ($null -eq $vks[$kind]) { Write-Host "VERDICT could not run: input.json has no key for $kind"; exit 2 }
}

# --- The sides of the run. ---
$realApps = @((Get-Content -LiteralPath $appsPath -Raw -Encoding UTF8 | ConvertFrom-Json).apps | Where-Object { $_.type -eq 'moonlight' })
if ([string]::IsNullOrWhiteSpace($MoonlightHost) -and $realApps.Count -gt 0) { $MoonlightHost = [string]$realApps[0].host }
if ([string]::IsNullOrWhiteSpace($MoonlightApp)) { $MoonlightApp = if ($realApps.Count -gt 0 -and [string]$realApps[0].host -eq $MoonlightHost) { [string]$realApps[0].app } else { '' } }
if ([string]::IsNullOrWhiteSpace($MoonlightApp)) { $MoonlightApp = 'Desktop' }
$MoonlightExe = Get-MoonlightClientPath -ConfigDir $configDir
$moonlightReason = ''
if ($MoonlightStandIn) { $moonlightReason = 'stand-in requested' }
elseif ([string]::IsNullOrWhiteSpace($MoonlightHost)) { $moonlightReason = 'no moonlight entry in the real apps.json and no -MoonlightHost' }
elseif (-not (Test-Path -LiteralPath $MoonlightExe)) { $moonlightReason = 'Moonlight.exe not found' }
elseif (-not (Test-TcpPort -HostName $MoonlightHost -Port $SunshinePort)) { $moonlightReason = "the stream host does not answer on port $SunshinePort" }
$useMoonlightStandIn = $moonlightReason.Length -gt 0
if ($useMoonlightStandIn) { $MoonlightHost = $StandInHost }
$netflixReason = ''
if ($NetflixStandIn) { $netflixReason = 'stand-in requested' }
elseif (-not (Test-Path -LiteralPath $sourceProfile)) { $netflixReason = 'no profiles\netflix to copy' }
elseif (@(Get-BrowserProcesses | Where-Object { Test-UsesProfile -CommandLine $_.CommandLine -Dir $sourceProfile }).Count -gt 0) { Write-Host "VERDICT could not run: $sourceProfile is in use; close its browser and retry"; exit 2 }

$passes = @(if ($netflixReason.Length -eq 0) { 'netflix' } else { 'tone' })
$machine = [ordered]@{ computer = $env:COMPUTERNAME; board = (Get-CimInstance Win32_BaseBoard).Product; model = (Get-CimInstance Win32_ComputerSystem).Model
    moonlight = $(if ($useMoonlightStandIn) { 'stand-in' } else { 'real client' }); netflix = $(if ($netflixReason.Length -eq 0) { 'real' } else { 'stand-in' }); cycles = $Cycles }
Note ('machine ' + ($machine | ConvertTo-Json -Compress))
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'machine'; machine = $machine; moonlightReason = $moonlightReason; netflixReason = $netflixReason })

$filesBefore = @{ apps = (Get-FileState -Path $appsPath); settings = (Get-FileState -Path $settingsPath) }
$hadSettings = Test-Path -LiteralPath $settingsPath
$installRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('mediastation-audio-check-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))
$installApp = Join-Path $installRoot 'app'
$moonlightId = 'moonlight-audio-check'
$logsBefore = @(Get-ChildItem -Path $env:TEMP -Filter 'Moonlight-*.log' | ForEach-Object Name)
$clientNames = @('Moonlight', 'sdl-app-standin')
$switchTotal = 0
$newBgTimes = New-Object System.Collections.Generic.List[int]
$toneIndex = 0
$newFgTimes = New-Object System.Collections.Generic.List[int]
$ownSeen = @{ web = 0; moonlight = 0 }
$allPassRoots = New-Object System.Collections.Generic.List[int]
$clientLines = @()
$netflixNotApplicable = $netflixReason
$tonePassNotApplicable = ''
$passIndex = 0

function Get-WindowClass {
    param([IntPtr]$Handle)
    $text = New-Object System.Text.StringBuilder 256
    [void]$native::GetClassNameW($Handle, $text, 256)
    return $text.ToString()
}

# The events the stand-in wrote (one JSON object per line); the file is read while the window may still append to it. Copy of Read-StandInEvents of tools/check-moonlight-return.ps1.
function Read-StandInEvents {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return @() }
    $stream = [System.IO.File]::Open($Path, 'Open', 'Read', 'ReadWrite')
    try { $text = (New-Object System.IO.StreamReader($stream, [System.Text.Encoding]::UTF8)).ReadToEnd() } finally { $stream.Dispose() }
    $events = @()
    foreach ($line in ($text -split "`n")) {
        if ($line.Trim().Length -eq 0) { continue }
        try { $events += ($line | ConvertFrom-Json) } catch { }
    }
    return $events
}

function Get-RunMark { return @(Get-RunEntries -ProcessId $app.Id).Count }

function Get-VideoState { return (Invoke-PageEvaluate -Expression "(()=>{const v=document.querySelector('video');return JSON.stringify(v?{paused:v.paused,t:v.currentTime,readyState:v.readyState}:null);})()") | ConvertFrom-Json }

function Wait-VideoPlaying {
    param([double]$Seconds)
    return Wait-For -Seconds $Seconds -Condition { try { $v = Get-VideoState; $null -ne $v -and $v.readyState -ge 3 -and $v.paused -eq $false } catch { $false } }
}

function Test-VideoTimeGrows {
    param([double]$Seconds)
    $from = [double](Get-VideoState).t
    return Wait-For -Seconds $Seconds -Condition { try { [double](Get-VideoState).t -gt ($from + 0.2) } catch { $false } }
}

# One mixer reading until the sessions of the trees match -Expect or -Seconds pass; returns the last reading and whether it matched.
function Wait-Mixer {
    param([int[]]$Roots, [hashtable]$Expect, [double]$Seconds, [string]$Label)
    $result = @{ Reading = $null; Matched = $false }
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($Seconds)
    do {
        $result.Reading = Get-Mixer -Roots $Roots
        if ((Get-MixerProblems -Sessions @($result.Reading.sessions) -Expect $Expect -Label $Label).Count -eq 0) { $result.Matched = $true; break }
        Start-Sleep -Milliseconds 200
    } while ([DateTimeOffset]::UtcNow -lt $deadline)
    return $result
}

# A tone process under -RootPid is a new audio session of that tree; the times are measured from its start.
function Test-NewSession {
    param([int]$RootPid, [bool]$ExpectMuted, [int[]]$Roots, [string]$Label)
    $mark = Get-RunMark
    # Windows remembers the mute of an application by its exe path, so a tone of a shared exe starts muted after one that ended muted (measured on UM760, independent review
    # of 10.11). Each tone runs from its own copy; the copy loads audio-probe.dll from the same folder.
    $script:toneIndex++
    $toneExe = Join-Path $probeDir ('tone-{0}.exe' -f $script:toneIndex)
    Copy-Item -LiteralPath $probeExe -Destination $toneExe -Force
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    $spawned = (& $toneExe spawn-tone --parent $RootPid --seconds 40 | Out-String) | ConvertFrom-Json
    if ($null -eq $spawned -or $null -ne $spawned.error -or [int]$spawned.pid -le 0) { Problem "${Label}: new session: could not start a tone under ${RootPid}: $(if ($null -ne $spawned.error) { $spawned.error } else { 'no pid in the output of spawn-tone' })"; return $null }
    $tonePid = [int]$spawned.pid
    $appear = $null; $settled = $null; $firstMuted = $false; $inTree = $true; $relapsed = $false; $logged = $false
    $readTone = { @((Get-Mixer -Roots $Roots).sessions | Where-Object { [int]$_.pid -eq $tonePid -and [string]$_.state -ne 'expired' }) | Select-Object -First 1 }
    try {
        while ($clock.ElapsedMilliseconds -lt ($AppearLimitMs + $SettleLimitMs + 500) -and $null -eq $settled) {
            $mine = & $readTone
            if ($null -ne $mine) {
                if ($null -eq $appear) { $appear = [int]$clock.ElapsedMilliseconds; $firstMuted = [bool]$mine.muted; $inTree = ($null -ne $mine.root -and [int]$mine.root -eq $RootPid) }
                if ([bool]$mine.muted -eq $ExpectMuted) { $settled = [int]$clock.ElapsedMilliseconds }
            }
            elseif ($null -eq $appear -and $clock.ElapsedMilliseconds -gt $AppearLimitMs) { break }
            Start-Sleep -Milliseconds 100
        }
        if ($null -ne $settled) {
            # The router sweeps every second: a session in its state now must still be in it after a sweep (a wrong tree would flip it back).
            Start-Sleep -Milliseconds 1500
            $again = & $readTone
            if ($null -ne $again -and [bool]$again.muted -ne $ExpectMuted) { $relapsed = $true }
        }
        $hasLog = { @(Get-RunEntriesSince -ProcessId $app.Id -Mark $mark -Msg 'audioSessionMuted' | Where-Object { [int]$_.data.pid -eq $tonePid -and [int]$_.data.rootPid -eq $RootPid }).Count -gt 0 }
        # The router logs after it set the mute, so the line can come a moment after the mixer showed it.
        if ($ExpectMuted -and $null -ne $settled) { [void](Wait-For -Seconds 1.5 -Condition $hasLog) }
        $logged = & $hasLog
        Add-Problems (Get-NewSessionProblems -AppearMs $appear -SettledMs $settled -ExpectMuted $ExpectMuted -LoggedMuted $logged -FirstSeenMuted $firstMuted -InTree $inTree -Relapsed $relapsed -Label $Label)
    }
    finally {
        # Unmuted before it is killed, so no muted entry of this exe is left in the mixer's memory.
        [void](& $toneExe set-mute --pid $tonePid --mute false | Out-String)
        Stop-Process -Id $tonePid -Force -ErrorAction SilentlyContinue
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'newSession'; label = $Label; rootPid = $RootPid; pid = $tonePid; expectMuted = $ExpectMuted; appearMs = $appear; settledMs = $settled; firstSeenMuted = $firstMuted; logged = $logged; inTree = $inTree; relapsed = $relapsed })
    }
    if ($null -eq $appear -or $null -eq $settled) { return $null }
    return [int]($settled - $appear)
}

# One switch: the key (the action), then the log, the mixer and the new sessions against the state that must follow.
function Invoke-Switch {
    param([string]$From, [string]$To, [string]$State, [scriptblock]$Action, [string[]]$AllowedApps)
    $script:switchTotal++
    $label = "switch $($script:switchTotal) $From->$To"
    $mark = Get-RunMark
    & $Action
    $expect = Get-ExpectedMutes -State $State -Roots $script:treeRoots
    $changed = Get-ChangedRoots -Expect $expect -Previous $script:previousExpect
    $rootList = [int[]]@($expect.Keys)
    $ruleOk = Wait-For -Seconds 15 -Condition { (Get-RuleProblems -All @(Get-RunEntries -ProcessId $app.Id) -Since @(Get-RunEntriesSince -ProcessId $app.Id -Mark $mark) -Expect $expect -Changed $changed -Label $label).Count -eq 0 }
    $entries = @(Get-RunEntries -ProcessId $app.Id)
    $since = @(Get-RunEntriesSince -ProcessId $app.Id -Mark $mark)
    Add-Problems (Get-RuleProblems -All $entries -Since $since -Expect $expect -Changed $changed -Label $label)
    Add-Problems (Get-OtherAppProblems -Entries $since -Allowed $AllowedApps -Label $label)
    # OK on a tile whose app runs returns to it: a second appLaunch is a new process, and the rootPid of the tree would be stale.
    foreach ($launch in @($since | Where-Object { $_.msg -eq 'appLaunch' })) {
        if ($script:launchedApps -contains [string]$launch.data.appId) { Problem "${label}: appLaunch of '$($launch.data.appId)' again, so the app was started a second time" }
        else { $script:launchedApps += [string]$launch.data.appId }
    }
    $mixer = Wait-Mixer -Roots $rootList -Expect $expect -Seconds 3 -Label $label
    $sessions = @($mixer.Reading.sessions)
    Add-Problems (Get-MixerProblems -Sessions $sessions -Expect $expect -Label $label)
    Add-Problems (Get-AgreementProblems -All $entries -Sessions $sessions -Expect $expect -Label $label)
    foreach ($kind in @('web', 'moonlight')) {
        $root = [int]$script:treeRoots[$kind]
        if ($root -gt 0) { $script:ownSeen[$kind] += @($sessions | Where-Object { $null -ne $_.root -and [int]$_.root -eq $root -and [string]$_.state -ne 'expired' }).Count }
    }
    $fg = @(); $bg = @()
    foreach ($root in $rootList) {
        $own = @($sessions | Where-Object { $null -ne $_.root -and [int]$_.root -eq $root -and [string]$_.state -ne 'expired' })
        if ($expect[$root]) { $bg += $own } else { $fg += $own }
    }
    $newBg = $null; $newFg = $null
    foreach ($root in $rootList) {
        $ms = Test-NewSession -RootPid $root -ExpectMuted ([bool]$expect[$root]) -Roots $rootList -Label $label
        if ($null -eq $ms) { continue }
        if ($expect[$root]) { $newBg = if ($null -eq $newBg) { $ms } else { [math]::Max($newBg, $ms) }; $script:newBgTimes.Add($ms) }
        else { $newFg = if ($null -eq $newFg) { $ms } else { [math]::Max($newFg, $ms) }; $script:newFgTimes.Add($ms) }
    }
    $script:previousExpect = $expect
    $fgOk = @($fg | Where-Object { -not $_.muted }).Count
    $bgOk = @($bg | Where-Object { $_.muted }).Count
    Note ('{0}: rule={1} mixer fg={2}/{3} bg={4}/{5} newBg={6} newFg={7}' -f $label, $(if ($ruleOk) { 'ok' } else { 'late' }), $fgOk, $fg.Count, $bgOk, $bg.Count, $(if ($null -eq $newBg) { 'n/a' } else { $newBg }), $(if ($null -eq $newFg) { 'n/a' } else { $newFg }))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'switch'; n = $script:switchTotal; from = $From; to = $To; ruleOk = $ruleOk; fgUnmuted = $fgOk; fgTotal = $fg.Count; bgMuted = $bgOk; bgTotal = $bg.Count; newBgMs = $newBg; newFgMs = $newFg })
}

# Back to the position read at the start, so the account keeps it. Runs in `finally`, so a failure here is a problem and not a throw.
# Shape of Restore-Position of tools/check-netflix-playback.ps1, over the page's own player API ($PlayerSeekTemplate, as tools/check-netflix-dpad).
function Restore-NetflixPosition {
    param([double]$Start)
    try {
        [void](Invoke-PageEvaluate -Expression "(()=>{const v=document.querySelector('video');if(v)v.pause();return !!v;})()")
        $sought = Invoke-PageEvaluate -Expression ($PlayerSeekTemplate.Replace('__MS__', [string][long]($Start * 1000)))
        if ($sought -ne $true) { Problem 'restore: the seek failed, so the position on the account needs checking'; return }
        $back = Wait-For -Seconds 10 -Condition { try { $v = Get-VideoState; $null -ne $v -and [math]::Abs([double]$v.t - $Start) -le 5 } catch { $false } }
        [void](Invoke-PageEvaluate -Expression "(()=>{const v=document.querySelector('video');if(v)v.pause();return !!v;})()")
        $offset = [math]::Round([double](Get-VideoState).t - $Start, 2)
        Note "restore: $offset s from the start, within 5 s: $back"
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'restore'; offset = $offset; within = $back })
        if (-not $back) { Problem "restore: $offset s from the start after the seek, so the position on the account needs checking" }
    }
    catch { Problem 'restore: the way back failed, so the position on the account needs checking' }
}

# The tone of tools/fixtures/harness-audio.html on the page, through the probe's own CDP connection: its <script> in a function, so a second run cannot clash with the first.
function Start-PageTone {
    $html = Get-Content -LiteralPath $fixturePath -Raw -Encoding UTF8
    $match = [regex]::Match($html, '(?s)<script>(.*?)</script>')
    if (-not $match.Success) { throw "no <script> in $fixturePath" }
    # The fixture reads `document.getElementById('status')`; the page of the sample driver has none, so the element is created first.
    $setup = "if(!document.getElementById('status')){const s=document.createElement('div');s.id='status';document.body.appendChild(s);}"
    [void](Invoke-PageEvaluate -Expression ("(function(){" + $setup + $match.Groups[1].Value + "})();'started'"))
}

function Close-Client {
    param([IntPtr]$StreamWindow, [int]$LaunchPid)
    # The client flushes its log when it closes: ask the stream window to close (WM_CLOSE), then stop what is left, by the pid of `appLaunch` only.
    if ($StreamWindow -ne [IntPtr]::Zero -and $native::IsWindow($StreamWindow)) { [void]$native::PostMessageW($StreamWindow, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) }
    if ($LaunchPid -gt 0) {
        $client = Get-Process -Id $LaunchPid -ErrorAction SilentlyContinue | Where-Object { $clientNames -contains $_.ProcessName }
        if ($null -ne $client) {
            [void]$client.WaitForExit(8000)
            if (-not $client.HasExited) { Stop-Process -Id $LaunchPid -Force -ErrorAction SilentlyContinue }
        }
    }
}

[void](New-Item -ItemType Directory -Path $installRoot -Force)
try {
    Note "install copy $installApp"
    Copy-Item -LiteralPath $publishDir -Destination $installApp -Recurse -Force
    $toneDriverDir = Join-Path $installApp 'page\drivers\audio-tone-sample'
    [void](New-Item -ItemType Directory -Path $toneDriverDir -Force)
    Copy-Item -LiteralPath $sampleManifest -Destination (Join-Path $toneDriverDir 'manifest.json') -Force
}
catch {
    Write-Host "VERDICT could not run: the install copy failed: $($_.Exception.Message)"
    exit 2
}

while ($passIndex -lt $passes.Count) {
    $passKind = $passes[$passIndex]
    $passIndex++
    Note "=== pass $passIndex ($passKind) ==="
    $script:notApplicable = ''
    $script:switchTotal = 0
    $script:launchedApps = @()
    $ownSeen['web'] = 0
    $ownSeen['moonlight'] = 0
    Remove-Item Env:\SDL_APP_STANDIN_TONE -ErrorAction SilentlyContinue
    $webId = if ($passKind -eq 'netflix') { 'netflix-audio-check' } else { 'audio-tone-check' }
    $webService = if ($passKind -eq 'netflix') { 'netflix' } else { 'audio-tone-sample' }
    $CdpPort = if ($passKind -eq 'netflix') { 9230 } else { 9231 }
    $profileDir = Join-Path $profilesRoot $webId
    if ((Split-Path -Leaf $profileDir) -notin @('netflix-audio-check', 'audio-tone-check') -or $profileDir -ieq $sourceProfile) { throw "Refusing to use profile $profileDir." }
    $tiles = @(
        [ordered]@{ type = 'web'; id = $webId; category = 'video'; title = 'Audio check web'; icon = 'netflix.png'; service = $webService; browser = 'edge'; cdpPort = $CdpPort },
        [ordered]@{ type = 'moonlight'; id = $moonlightId; category = 'video'; title = 'Audio check Moonlight'; icon = 'return.png'; host = $MoonlightHost; app = $MoonlightApp }
    )
    $script:treeRoots = @{ web = 0; moonlight = 0 }
    $script:previousExpect = @{}
    $script:app = $null
    $app = $null
    $streamWindow = [IntPtr]::Zero
    $launchPid = 0
    $watchStart = $null
    $webWindow = [IntPtr]::Zero
    $closeSessions = $null
    try {
        Remove-TestProfile
        if ($passKind -eq 'netflix') { Note 'copying profiles\netflix'; Copy-Profile }
        Copy-Item -LiteralPath $appsPath -Destination $backupPath -Force
        Set-Content -LiteralPath $appsPath -Value (@{ apps = $tiles } | ConvertTo-Json -Depth 5) -Encoding UTF8
        if ($useMoonlightStandIn) {
            # moonlightExe points at the stand-in, every other setting of the real file stays.
            if ($hadSettings) { Copy-Item -LiteralPath $settingsPath -Destination $settingsBackupPath -Force }
            $settings = [ordered]@{}
            if ($hadSettings) { foreach ($property in (Get-Content -LiteralPath $settingsPath -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties) { $settings[$property.Name] = $property.Value } }
            $settings['moonlightExe'] = $standInExe
            Set-Content -LiteralPath $settingsPath -Value ($settings | ConvertTo-Json -Depth 10) -Encoding UTF8
            if (Test-Path -LiteralPath $standInEvents) { Remove-Item -LiteralPath $standInEvents -Force }
            # Its own exe name, so the mute Windows remembers for the stand-in's tone is not that of the probe or of the spawned tones.
            $standInToneExe = Join-Path $probeDir 'standin-tone.exe'
            Copy-Item -LiteralPath $probeExe -Destination $standInToneExe -Force
            $env:SDL_APP_STANDIN_TONE = $standInToneExe
        }
        Remove-Item Env:\MEDIASTATION_DEV_HARNESS -ErrorAction SilentlyContinue
        Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue

        Start-Run -Exe (Join-Path $installApp (Split-Path -Leaf $MediaStation))
        $app = $script:app
        if ((Get-Count -App $app -Msg 'moonlightHostEnabled') -ne 1) { Problem "moonlightHostEnabled x$(Get-Count -App $app -Msg 'moonlightHostEnabled'), expected 1" }
        $shell = Get-ShellHandle -App $app
        Start-Sleep -Seconds 2

        # Start: OK on the first tile (the web app).
        Invoke-Switch -From 'start' -To $webId -State 'web' -AllowedApps @($webId) -Action {
            Send-ShellTileKey -App $app -Vk $vks['ok'] -Name 'OK (start the web tile)'
            if (-not (Wait-For -Seconds 30 -Condition { (Get-Count -App $app -Msg 'appWindowAttached') -ge 1 })) { throw 'no appWindowAttached of the web tile within 30s' }
            $attached = @(Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached')[0]
            $script:webWindow = [IntPtr]([int64]$attached.data.hwnd)
            $script:treeRoots['web'] = [int]$attached.data.rootPid
            if ([string]$attached.data.appId -ne $webId) { throw "the attached window belongs to '$($attached.data.appId)', expected '$webId'" }
            if (-not (Wait-For -Seconds $HelloSeconds -Condition { (Get-Count -App $app -Msg 'pageHello') -ge 1 })) { Stop-NotApplicable "no pageHello within ${HelloSeconds}s: the page state is unreadable" }
            if (-not (Wait-For -Seconds 15 -Condition { (Get-Count -App $app -Msg 'cdpConnected') -ge 1 })) { Stop-NotApplicable 'no cdpConnected within 15s: the page state is unreadable' }
            if ($passKind -eq 'netflix') {
                # The gate and the first card of the copy, then the episode of the first progress-card by address (not play-button: it started an episode at 0).
                [void](Wait-GateOrBrowse)
                Wait-AppFront -Window $script:webWindow -Step 'netflix gate'
                [void](Wait-Browse)
                [void](Wait-For -Seconds 8 -Condition { try { (Invoke-PageEvaluate -Expression "!!document.querySelector('a[data-uia=""progress-card""]')") -eq $true } catch { $false } })
                $jbv = Invoke-PageEvaluate -Expression $ProgressCardJbvExpression
                if ([string]::IsNullOrEmpty($jbv)) { Stop-NotApplicable 'no progress-card, so no title starts' }
                $screensBefore = Get-Count -App $app -Msg 'pageScreen'
                Invoke-ProbeCommand -Method 'Page.navigate' -Parameters @{ url = (Invoke-PageEvaluate -Expression "location.origin+'/watch/$jbv'") }
                Wait-PageScreen -App $app -Before $screensBefore -Name 'watch' -Step 'watch'
                if (-not (Wait-VideoPlaying -Seconds 30)) {
                    Stop-IfBlocked
                    Stop-NotApplicable 'the video does not play within 30 s'
                }
                if (-not (Test-VideoTimeGrows -Seconds 10)) { Stop-NotApplicable 'the position of the video does not grow within 10 s' }
                $script:watchStart = [double](Get-VideoState).t
                Note 'netflix: the episode is playing'
            }
            else {
                Start-PageTone
                Note 'tone page: the tone was started'
                if (-not (Wait-For -Seconds 15 -Condition { @((Get-Mixer -Roots @($script:treeRoots['web'])).sessions | Where-Object { $null -ne $_.root -and [string]$_.state -ne 'expired' }).Count -gt 0 })) { Stop-NotApplicable 'the tone page has no audio session within 15 s (is https://example.com/ reachable?)' }
            }
        }

        for ($cycle = 1; $cycle -le $Cycles; $cycle++) {
            Invoke-Switch -From $webId -To 'home' -State 'home' -AllowedApps @($webId, $moonlightId) -Action {
                Note "cycle ${cycle}: Home over the web app"
                Send-Key -Vk $vks['home']
            }
            Invoke-Switch -From 'home' -To $moonlightId -State 'moonlight' -AllowedApps @($webId, $moonlightId) -Action {
                Send-ShellTileKey -App $app -Vk $vks['right'] -Name 'right (to the Moonlight tile)'
                Send-ShellTileKey -App $app -Vk $vks['ok'] -Name 'OK (Moonlight tile)'
                if ($script:treeRoots['moonlight'] -eq 0) {
                    if (-not (Wait-For -Seconds 60 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached' | Where-Object { [string]$_.data.appId -eq $moonlightId }).Count -ge 1 })) { throw 'no appWindowAttached of the Moonlight tile within 60s' }
                    $attached = @(Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached' | Where-Object { [string]$_.data.appId -eq $moonlightId })[0]
                    $script:streamWindow = [IntPtr]([int64]$attached.data.hwnd)
                    $script:treeRoots['moonlight'] = [int]$attached.data.rootPid
                    $script:launchPid = [int]$attached.data.rootPid
                    $class = Get-WindowClass -Handle $script:streamWindow
                    Note ('Moonlight window class {0}, rootPid {1}' -f $class, $script:treeRoots['moonlight'])
                    if ($class -ne $StreamClass) { throw "the attached window class is '$class', expected the SDL stream window '$StreamClass'" }
                    # The first seconds of the stream: the client (or the stand-in with its tone) opens its audio session after the window.
                    Start-Sleep -Seconds 4
                }
            }
            Invoke-Switch -From $moonlightId -To 'home' -State 'home' -AllowedApps @($webId, $moonlightId) -Action {
                Note "cycle ${cycle}: Home over Moonlight"
                Send-Key -Vk $vks['home']
            }
            Invoke-Switch -From 'home' -To $webId -State 'web' -AllowedApps @($webId, $moonlightId) -Action {
                Send-ShellTileKey -App $app -Vk $vks['left'] -Name 'left (to the web tile)'
                Send-ShellTileKey -App $app -Vk $vks['ok'] -Name 'OK (web tile)'
            }
            if ($passKind -eq 'netflix') {
                # The product resumes Netflix: OK on the paused /watch is `action ok` -> `video.play()`.
                if (-not (Wait-For -Seconds 5 -Condition { $native::GetForegroundWindow() -eq $webWindow })) { Set-Front -Handle $webWindow }
                Start-Sleep -Milliseconds 800
                Note "cycle ${cycle}: OK on the paused page (resume)"
                Send-Key -Vk $vks['ok']
                if (-not ((Wait-VideoPlaying -Seconds 10) -and (Test-VideoTimeGrows -Seconds 5))) {
                    Stop-IfBlocked
                    Problem "cycle ${cycle}: Netflix did not resume after OK within 10 s (playing, position growing)"
                }
            }
        }

        Add-Problems (Get-SwitchCountProblems -Count $switchTotal -Min $MinSwitches)
    }
    catch {
        if ($script:notApplicable.Length -gt 0) {
            Note "pass $passIndex is not applicable: $($script:notApplicable)"
            if ($passKind -eq 'netflix') { $netflixNotApplicable = $script:notApplicable } else { $tonePassNotApplicable = $script:notApplicable }
        }
        else { Problem "run aborted: $($_.Exception.Message)" }
    }
    finally {
        Remove-Item Env:\SDL_APP_STANDIN_TONE -ErrorAction SilentlyContinue
        $entries = @()
        if ($null -ne $app) {
            try { $entries = @(Get-RunEntries -ProcessId $app.Id) } catch { }
            if ($passKind -eq 'netflix' -and $null -ne $watchStart -and $webWindow -ne [IntPtr]::Zero -and $native::IsWindow($webWindow)) { Restore-NetflixPosition -Start $watchStart }
            $roots = [int[]]@(@($script:treeRoots['web'], $script:treeRoots['moonlight']) | Where-Object { $_ -gt 0 })
            # MediaStation first: closing it unmutes every tree with a rule (AD-5), and Windows remembers the mute of an application, so no client is closed while muted.
            if ($app.HasExited) { Problem "close: MediaStation had already exited (code $($app.ExitCode)), so it did not unmute the trees" }
            else { [void]$app.CloseMainWindow() }
            if (-not $app.WaitForExit(8000)) {
                Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
                Problem 'close: MediaStation did not close within 8 s and was stopped, so it did not unmute the trees; Windows remembers the mute of an application, so check the volume mixer entries of Moonlight and Edge'
            }
            if ($roots.Count -gt 0) {
                $closed = $null
                try {
                    [void](Wait-For -Seconds 3 -Condition { $script:closed = Get-Mixer -Roots $roots; @($script:closed.sessions | Where-Object { $null -ne $_.root -and [string]$_.state -ne 'expired' -and $_.muted }).Count -eq 0 })
                    $closed = Get-Mixer -Roots $roots
                    Add-Problems (Get-CloseProblems -Sessions @($closed.sessions) -Roots $roots)
                    Note ('close: sessions of the trees after MediaStation closed: {0}, muted {1}' -f @($closed.sessions | Where-Object { $null -ne $_.root }).Count, @($closed.sessions | Where-Object { $null -ne $_.root -and $_.muted }).Count)
                    # A tree MediaStation left muted (stopped or crashed) is unmuted here before its client is closed, because Windows would keep that mute for the next start of the app.
                    foreach ($left in @($closed.sessions | Where-Object { $null -ne $_.root -and [string]$_.state -ne 'expired' -and $_.muted })) {
                        $unmuted = (& $probeExe set-mute --pid ([int]$left.pid) --mute false | Out-String)
                        Note "close: unmuted session pid $($left.pid) of rootPid $($left.root) before closing its client: $($unmuted.Trim())"
                    }
                }
                catch { Problem "close: the mixer could not be read: $($_.Exception.Message)" }
            }
            try { $entries = @(Get-RunEntries -ProcessId $app.Id) } catch { }
            Add-Problems (Get-UnexpectedLogProblems -Entries $entries -Allowed $allowedWarnings)
            Close-Client -StreamWindow $streamWindow -LaunchPid $launchPid
            # The pid of appLaunch also when the window never attached.
            foreach ($launched in @($entries | Where-Object { $_.msg -eq 'appLaunch' -and [string]$_.data.appId -eq $moonlightId })) {
                $left = Get-Process -Id ([int]$launched.data.pid) -ErrorAction SilentlyContinue | Where-Object { $clientNames -contains $_.ProcessName }
                if ($null -ne $left) { Stop-Process -Id $left.Id -Force -ErrorAction SilentlyContinue }
            }
        }
        # The files of the product's configuration first: the copy is put back, a file that did not exist is removed again. Then the test profile, whose removal can throw.
        if (Test-Path -LiteralPath $backupPath) { Move-Item -LiteralPath $backupPath -Destination $appsPath -Force }
        if (Test-Path -LiteralPath $settingsBackupPath) { Move-Item -LiteralPath $settingsBackupPath -Destination $settingsPath -Force }
        elseif ($useMoonlightStandIn -and -not $hadSettings -and (Test-Path -LiteralPath $settingsPath)) { Remove-Item -LiteralPath $settingsPath -Force }
        try { Remove-TestProfile } catch { Problem "cleanup: the test profile could not be removed: $($_.Exception.Message)" }
        if (-not $useMoonlightStandIn) {
            Start-Sleep -Seconds 1
            $clientLog = Get-ChildItem -Path $env:TEMP -Filter 'Moonlight-*.log' | Where-Object { $logsBefore -notcontains $_.Name } | Sort-Object LastWriteTime | Select-Object -Last 1
            if ($null -ne $clientLog) { $clientLines = @(Get-Content -LiteralPath $clientLog.FullName) }
        }
    }

    # A pass that went to the Netflix stand-in is followed by the pass with the tone page; the Moonlight side stays as chosen.
    if ($passKind -eq 'netflix' -and $script:notApplicable.Length -gt 0) { $passes += 'tone' }
}

# What each side was heard through: the trees had sessions of their own (not the tone processes of this check) at least once, or the reason they did not.
foreach ($side in @(@{ Kind = 'web'; Site = $(if ($netflixNotApplicable.Length -eq 0) { 'Netflix' } else { 'tone page' }); StandIn = ($netflixNotApplicable.Length -gt 0) }, @{ Kind = 'moonlight'; Site = 'Moonlight'; StandIn = $useMoonlightStandIn })) {
    $reason = Get-OwnSessionReason -Site $side.Site -OwnSeen $ownSeen[$side.Kind] -ClientLogLines $clientLines -StandIn ([bool]$side.StandIn)
    if ($reason.Length -gt 0) { Note "info: $reason" }
}

if ($useMoonlightStandIn) { Add-Problems (Get-StandInToneProblems -Events @(Read-StandInEvents -Path $standInEvents)) }
Add-Problems (Get-RestoreProblems -Name 'apps.json' -Before $filesBefore.apps -After (Get-FileState -Path $appsPath))
if ($useMoonlightStandIn) { Add-Problems (Get-RestoreProblems -Name 'settings.json' -Before $filesBefore.settings -After (Get-FileState -Path $settingsPath)) }
Remove-Item -LiteralPath $installRoot -Recurse -Force -ErrorAction SilentlyContinue

$bgText = if ($newBgTimes.Count -gt 0) { 'min {0} max {1}' -f ($newBgTimes | Measure-Object -Minimum).Minimum, ($newBgTimes | Measure-Object -Maximum).Maximum } else { 'none' }
$fgText = if ($newFgTimes.Count -gt 0) { 'min {0} max {1}' -f ($newFgTimes | Measure-Object -Minimum).Minimum, ($newFgTimes | Measure-Object -Maximum).Maximum } else { 'none' }
Note ("summary: switches={0} newBg(ms, from appearing to the state) {1} newFg {2}" -f $switchTotal, $bgText, $fgText)
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary'; switches = $switchTotal; newBgMs = @($newBgTimes); newFgMs = @($newFgTimes); netflixReason = $netflixNotApplicable; moonlightReason = $moonlightReason })

if ($tonePassNotApplicable.Length -gt 0 -and $problems.Count -eq 0) { Write-Host "VERDICT could not run: the tone page pass is not applicable: $tonePassNotApplicable"; exit 2 }
$counted = @(Get-VerdictProblems -Problems @($problems) -Excluded $ExcludedSteps)
foreach ($text in $counted) { Write-Host "FAIL: $text" }
$verdict = Get-Verdict -ProblemCount $counted.Count -NotApplicable (Get-NotApplicableText -Netflix $netflixNotApplicable -Moonlight $moonlightReason)
Note "$($verdict.Line); evidence in $ShotsDir"
Write-Host $verdict.Line
exit $verdict.Code
