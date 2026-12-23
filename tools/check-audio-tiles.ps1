<#
.SYNOPSIS
    Ticket 10.11 check: the audio rule of AD-5 across the tiles. Only the foreground app is heard after Netflix and Moonlight are switched with OK and Home, in several rounds.

.DESCRIPTION
    Starts MediaStation with a generated `apps.json` of two tiles in the category `video`: a web tile (Netflix, in a copy of `profiles\netflix`) first and a
    `moonlight` tile second. MediaStation runs from an install of its own (tools/package.ps1, then tools/install.ps1 with -DataRoot and a test task of its own that is never started)
    in `%LOCALAPPDATA%\Temp\ms-check-audio-<ts>-<pid>`: its `config\`, log, profiles and journal `audio-muted.json` are in the data root there, and the config of the user is only read
    (its hash is compared after the run, and so is the log of the user, which must hold no `start` entry of a process of the check; `Programs\MediaStation` is never touched). The
    Moonlight stand-in gets `moonlightExe` in the `settings.json` of the check, which holds the values of the user's file. Then it switches: OK on the web tile (start), and -Cycles times Home over the web app, OK on the Moonlight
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
    The reading after the close judges only the sessions that exist then (DW-318, review of 10.11), so before `CloseMainWindow` the run reads the mixer once more and writes
    `close: before CloseMainWindow <tree> (rootPid n) has k session(s)` for each tree, and `info: close not applicable for <tree>: no session` for a tree that has none, to run.log.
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

    Before it starts anything it waits up to -LockWaitMinutes for foreground.lock (AGENTS.md, DW-143); the instance mutex held or a MediaStation.exe running from outside the temporary
    folder of a check, Moonlight already running, a port 9230 or 9231 that is listening, a package or an install that fails, a build of
    audio-probe or the stand-in that fails, no default audio render device, or an `audio-probe selftest` that fails (the reader does not follow a mute written on its own tone
    session, so its readings cannot be trusted) end the run with `VERDICT could not run`. Closes only the processes it started or whose pid
    `appLaunch` gave; no `taskkill` of others.

    -CrashRecovery (ticket 11.3, AD-5, DW-318) runs three crashes of MediaStation in the same install, with two native tiles of the stand-in (`audio-crash-a`, `audio-crash-b`) and tones from copies of
    audio-probe.exe under their own names (`tone-a.exe`..., so Windows remembers a mute only for them; a real `msedge.exe` or `Moonlight.exe` is never muted by this check), and no Netflix and no Moonlight:
      K  the hard kill. A, then B, are started and left with Home, tones A, B and C are muted; `audio-muted.json` has exactly the three of them, each entry with exactly `pid`, `startTime` (the
         start of its process to 1 ms) and `exe` (the path of its tone), no `.tmp` file, and it is not written again for 5 s. Then MediaStation is stopped with `Stop-Process -Force`, tone C
         is stopped, only tile A stays in the config and MediaStation starts again (the tones of A and B are still muted: the condition of the scenario). Within 75 s the log has
         `audioStaleMuteCleanup {entries 3, cleared 1, kept 1, unrecoverable 1}`, `audioStaleMuteCleared` of tone B (once), `audioStaleMuteKeptByRule` of tone A and `audioStaleMuteUnrecoverable`
         of the exe of tone C (once), tile A is adopted (`adopted: true`), the mixer has B unmuted and A muted within 3 s, and the journal has only tone A. `CloseMainWindow` ends with exit
         code 0, tone A unmuted and the journal `[]`.
      D  an unhandled exception of the dispatcher. MediaStation starts with `MEDIASTATION_DEBUG_CRASH=dispatcher:30` (set for that start only), adopts tile A, a tone is started under it and
         is muted by its rule; the process ends within 60 s with exit code -532462766, the log has `debugCrashScheduled`, `dispatcherUnhandledException` and `lastChanceUnmute {outcome completed,
         elapsedMs <= 500}`, the tone is unmuted and the journal is `[]`.
      T  the same with `thread:30`, with `unhandledException {isTerminating: true}` instead of `dispatcherUnhandledException`.
    Branches that do not occur live (the tests of ticket 11.3 hold them): a pid that another process took (a different start time), an unreadable journal, an interrupted or failed write of the
    journal, sessions that only have the channel volume, the repeated check of the adoption window and its ceiling of 60 s (no web adoption here), a last chance that times out or fails, a
    process that cannot be opened. The mixer and the log are the verdict; a real `msedge.exe` or `Moonlight.exe` after a crash is not part of it (the user's batch acceptance on UM760).

    Exit code: 0 `VERDICT PASS` (both sides real, no problem; with -CrashRecovery K, D and T hold); 1 `VERDICT FAIL (n problems)`; 2 `VERDICT not applicable: <reasons>; stand-in assertions passed` or
    `VERDICT could not run: <reason>`.

    Steps (AD-22): the parts of this description are the steps of the check: `install` (tools, mixer reader, package and install, keys, sides), `start`, `home`, `moonlight`, `web` and `end`
    (the parts of the switches), `K`, `D` and `T` (the three crashes of -CrashRecovery) and `isolation` (the cleanup and the data of the user after the run). A live run prints one
    `STEP <id> <result> [<reason>]` line for each of them (`Write-RunSteps`, in the order of $Steps, before the `FAIL:` lines and the `VERDICT` line; also before each `VERDICT could not run`
    that ends the run before it starts). A step is FAIL when a problem came up while it ran (in any pass, a stand-in pass too), and PASS when it ran with no problem. A step of the switches that
    judged a side that ran on a stand-in takes the result of the text of that side from `Get-StopReason` of the module (ticket 6.2): COULD-NOT-RUN with the reason `limit`, `no-session` or `no-profile`,
    NOT-APPLICABLE with `no-hardware:moonlight-host` or `no-hardware:moonlight-client` (ticket 6.23), FAIL for the text of a product that did not do its part or of a text with no row (the worst of the two sides). A side that the call asked to run on
    a stand-in (-NetflixStandIn, -MoonlightStandIn) is NOT-APPLICABLE with the reason `not-selected` (ticket 6.22). The two modes
    exclude each other: without -CrashRecovery K, D and T are NOT-APPLICABLE not-selected, with -CrashRecovery the steps of the switches are. A step that did not run is COULD-NOT-RUN with the reason `lock` or
    `busy` when the run stopped before it started, and FAIL when it has no reason (`Write-UnfinishedSteps` of the module). The coverage map has one item for each step.

.PARAMETER Cycles
    Rounds of the four switches (default 3, 2-20).

.PARAMETER MoonlightHost
    The host of the Moonlight tile (default: `host` of the first `moonlight` entry of the real apps.json).

.PARAMETER MoonlightStandIn
    Use the SDL_app stand-in with a tone instead of the real Moonlight client.

.PARAMETER NetflixStandIn
    Use the tone page (audio-tone-sample) instead of Netflix.

.PARAMETER CrashRecovery
    Runs the three crashes (K, D and T) described above instead of the switches between the Netflix and the Moonlight tile.

.PARAMETER LogsDir
    Where the evidence folder `audio-tiles-<ts>` goes by default, and the log of the user, which is read after the run for a `start` entry of the check's processes (default: the logs of the user's data root).

.PARAMETER SelfTest
    Runs the verdict functions on fabricated entries and sessions and exits; starts nothing. Prints one `CASE PASS <case>` or `CASE FAIL <case>` line for each case.

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1 -NetflixStandIn -MoonlightStandIn

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1 -CrashRecovery
#>
param(
    [ValidateRange(2, 20)][int]$Cycles = 3,
    [string]$MoonlightHost = '',
    [string]$MoonlightApp = '',
    [ValidateRange(1, 65535)][int]$SunshinePort = 47989,
    [switch]$MoonlightStandIn,
    [switch]$NetflixStandIn,
    [switch]$CrashRecovery,
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [string]$ShotsDir = '',
    [ValidateRange(10, 120)][int]$HelloSeconds = 45,
    [ValidateRange(10, 300)][int]$CardsSeconds = 60,
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240,
    [switch]$SelfTest,
    [switch]$Manual
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
# Started from PowerShell 7, Windows PowerShell inherits a PSModulePath without its own modules (NetTCPIP, for Get-NetTCPConnection); DW-182.
Set-ChecksPSModulePath

$Steps = @('install', 'start', 'home', 'moonlight', 'web', 'end', 'K', 'D', 'T', 'isolation')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }
# The facts of the run that Write-RunSteps reads: the STEP lines printed, the result of each step that has one and the reason of a result that has one, the steps that began,
# the steps of a pass part that had a problem or ended, the open pass part, and the steps of the mode that is not run (NOT-APPLICABLE).
$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
$script:couldNotRunStep = ''
$stepsNotApplicable = @(if ($CrashRecovery) { @('start', 'home', 'moonlight', 'web', 'end') } else { @('K', 'D', 'T') })
$allowedWarnings = @('appIconMissing')
$MinSwitches = 8
$AppearLimitMs = 3000
$SettleLimitMs = 2000
# Ticket 11.3 (AD-5): the budget of the last chance, and the exit code of a .NET process that ended with an unhandled exception (0xE0434352).
$LastChanceBudgetMs = 500
$CrashExitCode = -532462766
$StandInHost = 'mediastation-standin.invalid'
$StreamClass = 'SDL_app'

# --- Verdicts: pure functions over log entries and mixer readings, run by -SelfTest. ---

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

# A problem of a listed known red step is left out of the verdict. The list is empty: the coverage map owns the known red steps of a check (AD-22).
function Get-VerdictProblems {
    param([string[]]$Problems, [string[]]$Excluded = @())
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

# --- Ticket 11.3 (AD-5, DW-318): the coverage of the close, the journal audio-muted.json and the crash runs of -CrashRecovery. Pure functions, run by -SelfTest. ---

# AD-5: closing MediaStation unmutes every tree with a rule, and the reading after it judges the sessions that exist then (Get-CloseProblems). A tree that had no session before the close passed
# for nothing (DW-318, review of 10.11), so each tree has a session before the close, or a row says why it was not judged. -Trees maps a tree name to its root pid (0: the app did not run).
function Get-CloseCoverageLines {
    param([object[]]$Sessions, [hashtable]$Trees)
    $lines = @()
    foreach ($name in @($Trees.Keys | Sort-Object)) {
        $root = [int]$Trees[$name]
        if ($root -le 0) { continue }
        if (@($Sessions | Where-Object { $null -ne $_.root -and [int]$_.root -eq $root -and [string]$_.state -ne 'expired' }).Count -eq 0) { $lines += "info: close not applicable for ${name}: no session" }
    }
    return $lines
}

# AD-13: the journal is an array of objects with exactly pid, startTime and exe, and nothing else.
function Get-JournalShapeProblems {
    param([object[]]$Entries, [string]$Label)
    $problems = @()
    foreach ($entry in @($Entries | Where-Object { $null -ne $_ })) {
        $names = @($entry.PSObject.Properties | ForEach-Object { $_.Name } | Sort-Object)
        if (($names -join ',') -cne 'exe,pid,startTime') { $problems += "${Label}: an entry has the fields [$($names -join ', ')], expected exactly pid, startTime and exe" }
    }
    return $problems
}

# The entries against the tones that must be in the journal: -Expected is a list of { Pid, Exe, StartUtc } (the exe path of the tone and the start of its process). The start time is the one of the process to 1 ms.
function Get-JournalContentProblems {
    param([object[]]$Entries, [object[]]$Expected, [string]$Label)
    $problems = @()
    $actual = @($Entries | Where-Object { $null -ne $_ })
    $want = @($Expected | Where-Object { $null -ne $_ })
    if ($actual.Count -ne $want.Count) { $problems += "${Label}: $($actual.Count) entries, expected $($want.Count)" }
    foreach ($tone in $want) {
        $entry = @($actual | Where-Object { [int]$_.pid -eq [int]$tone.Pid }) | Select-Object -First 1
        if ($null -eq $entry) { $problems += "${Label}: no entry for the tone pid $($tone.Pid)"; continue }
        if ([string]$entry.exe -ine [string]$tone.Exe) { $problems += "${Label}: the entry of pid $($tone.Pid) has exe '$($entry.exe)', expected '$($tone.Exe)'" }
        try {
            $diff = [math]::Abs(((ConvertTo-UtcOffset $entry.startTime) - ([DateTimeOffset]$tone.StartUtc)).TotalMilliseconds)
            if ($diff -gt 1) { $problems += "${Label}: the start time of pid $($tone.Pid) differs from its process by $([math]::Round($diff, 1)) ms, expected at most 1 ms" }
        }
        catch { $problems += "${Label}: the start time of pid $($tone.Pid) is not a time: '$($entry.startTime)'" }
    }
    return $problems
}

# Nothing is muted or unmuted for a while, so the journal is not written: its time of writing stays.
function Get-JournalStabilityProblems {
    param($Before, $After, [string]$Label)
    if ($null -eq $Before -or $null -eq $After) { return @("${Label}: there is no journal file to compare the time of writing of") }
    if ($Before -ne $After) { return @("${Label}: the journal was written again while nothing was muted or unmuted ($($Before.ToString('o')) -> $($After.ToString('o')))") }
    return @()
}

# The mixer against the tones: -Expect maps a tone pid to whether its session must be muted; every session of the pid (not Expired) is judged, and a tone with no session is a problem.
function Get-ToneStateProblems {
    param([object[]]$Sessions, [hashtable]$Expect, [string]$Label)
    $problems = @()
    foreach ($key in @($Expect.Keys | Sort-Object)) {
        $own = @($Sessions | Where-Object { [int]$_.pid -eq [int]$key -and [string]$_.state -ne 'expired' })
        if ($own.Count -eq 0) { $problems += "${Label}: no mixer session of the tone pid $key"; continue }
        foreach ($session in $own) {
            if ([bool]$session.muted -ne [bool]$Expect[$key]) { $problems += ('{0}: the tone pid {1} is {2}, expected {3}' -f $Label, $key, $(if ($session.muted) { 'muted' } else { 'unmuted' }), $(if ($Expect[$key]) { 'muted' } else { 'unmuted' })) }
        }
    }
    return $problems
}

# Run K, after the restart: the journal of the killed instance held the tones A (a rule holds its tree), B (nothing holds it) and C (its process is gone). The log of the restarted
# MediaStation says: A kept by its rule, B cleared, C unrecoverable (once, with its exe), the summary counts them, and the app of A was adopted.
function Get-CrashKProblems {
    param([object[]]$Entries, [string]$AppId, [int]$ToneA, [int]$ToneB, [string]$ExeC)
    $problems = @()
    if (@($Entries | Where-Object { $_.msg -eq 'appWindowAttached' -and [string]$_.data.appId -eq $AppId -and $_.data.adopted -eq $true }).Count -eq 0) { $problems += "K: no appWindowAttached of $AppId with adopted:true after the restart" }
    $summary = @($Entries | Where-Object { $_.msg -eq 'audioStaleMuteCleanup' })
    if ($summary.Count -ne 1) { $problems += "K: $($summary.Count) audioStaleMuteCleanup entries, expected 1" }
    elseif ([int]$summary[0].data.entries -ne 3 -or [int]$summary[0].data.cleared -ne 1 -or [int]$summary[0].data.kept -ne 1 -or [int]$summary[0].data.unrecoverable -ne 1) {
        $problems += "K: audioStaleMuteCleanup {entries $($summary[0].data.entries), cleared $($summary[0].data.cleared), kept $($summary[0].data.kept), unrecoverable $($summary[0].data.unrecoverable)}, expected 3, 1, 1, 1"
    }
    $cleared = @($Entries | Where-Object { $_.msg -eq 'audioStaleMuteCleared' })
    if (@($cleared | Where-Object { [int]$_.data.pid -eq $ToneB }).Count -ne 1) { $problems += "K: audioStaleMuteCleared of the tone B (pid $ToneB) is not there exactly once" }
    foreach ($other in @($cleared | Where-Object { [int]$_.data.pid -ne $ToneB })) { $problems += "K: audioStaleMuteCleared of pid $($other.data.pid), which is not the tone B" }
    if (@($Entries | Where-Object { $_.msg -eq 'audioStaleMuteKeptByRule' -and [int]$_.data.pid -eq $ToneA }).Count -ne 1) { $problems += "K: audioStaleMuteKeptByRule of the tone A (pid $ToneA) is not there exactly once" }
    $unrecoverable = @($Entries | Where-Object { $_.msg -eq 'audioStaleMuteUnrecoverable' })
    if (@($unrecoverable | Where-Object { [string]$_.data.exe -ieq $ExeC }).Count -ne 1) { $problems += "K: audioStaleMuteUnrecoverable of the tone C ($ExeC) is not there exactly once" }
    foreach ($other in @($unrecoverable | Where-Object { [string]$_.data.exe -ine $ExeC })) { $problems += "K: audioStaleMuteUnrecoverable of $($other.data.exe), which is not the tone C" }
    return $problems
}

# Runs D and T, before the crash: a rule holds the tree of the tone and the mixer shows the tone muted (otherwise the crash proves nothing).
function Get-CrashPreconditionProblems {
    param([bool]$RuleHeld, [string[]]$MixerProblems, [string]$Label, [int]$RootPid)
    $problems = @()
    if (-not $RuleHeld) { $problems += "${Label}: no audioRuleApplied {rootPid $RootPid, muted:true} before the crash, so the tree was not held by a muting rule" }
    foreach ($text in @($MixerProblems | Where-Object { -not [string]::IsNullOrEmpty($_) })) { $problems += "${Label}: before the crash: $text" }
    return $problems
}

# Runs D (-Mode dispatcher) and T (thread): the switch was planned, the exception reached its handler, the last chance unmuted within the budget, and the process ended with the code of an unhandled .NET exception.
function Get-LastChanceProblems {
    param([object[]]$Entries, [string]$Mode, $ExitCode, [string]$Label)
    $problems = @()
    if (@($Entries | Where-Object { $_.msg -eq 'debugCrashScheduled' -and [string]$_.data.mode -eq $Mode }).Count -ne 1) { $problems += "${Label}: no debugCrashScheduled with mode $Mode" }
    $crashMsg = if ($Mode -eq 'dispatcher') { 'dispatcherUnhandledException' } else { 'unhandledException' }
    $crash = @($Entries | Where-Object { $_.msg -eq $crashMsg -and ($Mode -eq 'dispatcher' -or $_.data.isTerminating -eq $true) })
    if ($crash.Count -eq 0) { $problems += "${Label}: no $crashMsg$(if ($Mode -ne 'dispatcher') { ' with isTerminating:true' }) in the log" }
    $last = @($Entries | Where-Object { $_.msg -eq 'lastChanceUnmute' })
    if ($last.Count -ne 1) { $problems += "${Label}: $($last.Count) lastChanceUnmute entries, expected 1" }
    else {
        if ([string]$last[0].data.outcome -cne 'completed') { $problems += "${Label}: lastChanceUnmute outcome '$($last[0].data.outcome)', expected completed" }
        if ([double]$last[0].data.elapsedMs -gt $LastChanceBudgetMs) { $problems += "${Label}: lastChanceUnmute took $($last[0].data.elapsedMs) ms, expected at most $LastChanceBudgetMs ms" }
        if ($crash.Count -gt 0 -and [array]::IndexOf($Entries, $last[0]) -lt [array]::IndexOf($Entries, $crash[0])) { $problems += "${Label}: lastChanceUnmute is logged before $crashMsg" }
    }
    if ([int]$ExitCode -ne $CrashExitCode) { $problems += "${Label}: the process ended with exit code $ExitCode, expected $CrashExitCode (an unhandled exception)" }
    return $problems
}

# Every file of the probe build except exes (its own and the copies that earlier passes left beside it) and symbols: the dll the apphost starts, the runtime config, the dependency file and the libraries. A tone is a copy of
# audio-probe.exe under its own name (Windows remembers a mute by exe path), and an apphost copy alone fails with "The application to execute does not exist:
# '...\audio-probe.dll'" (E2E of 11.3, attempt 1). Files already in the destination stay.
function Copy-ProbeCompanions {
    param([string]$Source, [string]$Destination)
    foreach ($file in @(Get-ChildItem -LiteralPath $Source -File | Where-Object { $_.Extension -notin @('.exe', '.pdb') })) {
        $target = Join-Path $Destination $file.Name
        if (-not (Test-Path -LiteralPath $target)) { Copy-Item -LiteralPath $file.FullName -Destination $target -Force }
    }
}

# AD-22: the result of a part of the switches, after all the passes (ticket 6.2). FAIL when a pass had a problem in it; no result ($null) when it never ended: Write-RunSteps
# prints it (FAIL when it began, else Write-UnfinishedSteps of the module). Else the worst result of the sides it judges (-Netflix and -Moonlight are the texts of the sides that ran on
# a stand-in; the start judges the web side only, so it takes -WebOnly): a side that the call asked to run on a stand-in (-NetflixRequested, -MoonlightRequested) is NOT-APPLICABLE with
# the reason not-selected (the call did not choose the real side; ticket 6.22); the text of any other side gets its result and reason from Get-StopReason of the module (the worst: FAIL, COULD-NOT-RUN, NOT-APPLICABLE; the reason is the first one
# in that order, the Netflix side first); no text on a side that is judged: PASS.
function Get-PassStepResult {
    param([switch]$Failed, [switch]$Done, [string]$Netflix = '', [string]$Moonlight = '', [switch]$WebOnly, [switch]$NetflixRequested, [switch]$MoonlightRequested)
    if ($Failed) { return [pscustomobject]@{ Result = 'FAIL'; Reason = '' } }
    if (-not $Done) { return $null }
    $sides = New-Object System.Collections.Generic.List[object]
    if ($Netflix.Length -gt 0) { $sides.Add(@{ Text = $Netflix; Requested = [bool]$NetflixRequested }) }
    if (-not $WebOnly -and $Moonlight.Length -gt 0) { $sides.Add(@{ Text = $Moonlight; Requested = [bool]$MoonlightRequested }) }
    $rank = @{ 'FAIL' = 3; 'COULD-NOT-RUN' = 2; 'NOT-APPLICABLE' = 1 }
    $worst = $null
    foreach ($side in $sides) {
        $one = if ($side.Requested) { [pscustomobject]@{ Result = 'NOT-APPLICABLE'; Reason = 'not-selected' } } else { Get-StopReason -Text $side.Text }
        if ($null -eq $worst -or $rank[$one.Result] -gt $rank[$worst.Result]) { $worst = [pscustomobject]@{ Result = $one.Result; Reason = $one.Reason } }
        elseif ($rank[$one.Result] -eq $rank[$worst.Result] -and ($worst.Reason.Length -eq 0 -or $worst.Reason -ceq 'not-selected')) { $worst.Reason = $one.Reason }
    }
    if ($null -eq $worst) { return [pscustomobject]@{ Result = 'PASS'; Reason = '' } }
    return $worst
}

function Write-RunSteps {
    # AD-22: one STEP line for each step of $Steps, from the facts of the run; it prints nothing else and starts nothing, so -SelfTest runs it on artificial facts.
    # -Results: step -> result (the reason of a NOT-APPLICABLE or COULD-NOT-RUN result is in -Reasons). -Begun: the steps that began. A step in -Results has that result.
    # A step in -Begun and not in -Results is FAIL (the run stopped in it). A step in -NotApplicable is NOT-APPLICABLE with the reason not-selected (the mode that is not run; ticket 6.22).
    # Any other step has no result: Write-UnfinishedSteps of the module prints it, with the result that goes with -Reason (Get-StepReasonResult), and FAIL with no -Reason (ticket 6.2).
    param(
        [System.Collections.Generic.Dictionary[string,string]]$Results = $null,
        [System.Collections.Generic.Dictionary[string,string]]$Reasons = $null,
        [System.Collections.Generic.HashSet[string]]$Begun = $null,
        [string[]]$NotApplicable = @(),
        [string]$Reason = '',
        [System.Collections.Generic.HashSet[string]]$Ledger = $null
    )
    if ($null -eq $Ledger) { $Ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal) }
    $result = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    $why = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    foreach ($id in $Steps) {
        $why[$id] = ''
        if ($null -ne $Results -and $Results.ContainsKey($id)) {
            $result[$id] = $Results[$id]
            if (($result[$id] -ceq 'NOT-APPLICABLE' -or $result[$id] -ceq 'COULD-NOT-RUN') -and $null -ne $Reasons -and $Reasons.ContainsKey($id)) { $why[$id] = $Reasons[$id] }
        }
        elseif ($null -ne $Begun -and $Begun.Contains($id)) { $result[$id] = 'FAIL' }
        elseif (@($NotApplicable) -ccontains $id) { $result[$id] = 'NOT-APPLICABLE'; $why[$id] = 'not-selected' }
    }
    if ($result.ContainsKey('install')) { Write-StepResult -Id 'install' -Result $result['install'] -Reason $why['install'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('install') -Ledger $Ledger -Reason $Reason }
    if ($result.ContainsKey('start')) { Write-StepResult -Id 'start' -Result $result['start'] -Reason $why['start'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('start') -Ledger $Ledger -Reason $Reason }
    if ($result.ContainsKey('home')) { Write-StepResult -Id 'home' -Result $result['home'] -Reason $why['home'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('home') -Ledger $Ledger -Reason $Reason }
    if ($result.ContainsKey('moonlight')) { Write-StepResult -Id 'moonlight' -Result $result['moonlight'] -Reason $why['moonlight'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('moonlight') -Ledger $Ledger -Reason $Reason }
    if ($result.ContainsKey('web')) { Write-StepResult -Id 'web' -Result $result['web'] -Reason $why['web'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('web') -Ledger $Ledger -Reason $Reason }
    if ($result.ContainsKey('end')) { Write-StepResult -Id 'end' -Result $result['end'] -Reason $why['end'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('end') -Ledger $Ledger -Reason $Reason }
    if ($result.ContainsKey('K')) { Write-StepResult -Id 'K' -Result $result['K'] -Reason $why['K'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('K') -Ledger $Ledger -Reason $Reason }
    if ($result.ContainsKey('D')) { Write-StepResult -Id 'D' -Result $result['D'] -Reason $why['D'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('D') -Ledger $Ledger -Reason $Reason }
    if ($result.ContainsKey('T')) { Write-StepResult -Id 'T' -Result $result['T'] -Reason $why['T'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('T') -Ledger $Ledger -Reason $Reason }
    if ($result.ContainsKey('isolation')) { Write-StepResult -Id 'isolation' -Result $result['isolation'] -Reason $why['isolation'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('isolation') -Ledger $Ledger -Reason $Reason }
}

if ($SelfTest) {
    $failures = 0
    $caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    function Expect {
        param([string]$Name, [object[]]$Got, [string]$Contains = '')
        $items = @(@($Got) | Where-Object { $null -ne $_ -and [string]$_ -ne '' })
        $text = ($items -join ' | ')
        $ok = if ($Contains.Length -eq 0) { $items.Count -eq 0 } else { $text.Contains($Contains) }
        if ($ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $caseLedger }
        else { $script:failures++; Write-CaseResult -Name $Name -Result FAIL -Detail "got [$text], expected $(if ($Contains) { "'$Contains'" } else { 'no problem' })" -Ledger $caseLedger }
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

    # Ticket 11.3: the coverage of the close (DW-318). A tree with no session before CloseMainWindow gets a row; one with a session, and one that did not run, get none.
    $trees = @{ 'web-tree' = $web; 'ml-tree' = $ml }
    Expect 'close coverage pass: both trees have a session' (Get-CloseCoverageLines -Sessions @((S 71 $web $false), (S 72 $ml $true), (S 5 $null $false)) -Trees $trees)
    Expect 'close coverage: a tree with no session gets the row' (Get-CloseCoverageLines -Sessions @((S 71 $web $false)) -Trees $trees) -Contains 'info: close not applicable for ml-tree: no session'
    Expect 'close coverage: an Expired session is no session' (Get-CloseCoverageLines -Sessions @((S 71 $web $false), (S 72 $ml $false 'expired')) -Trees $trees) -Contains 'close not applicable for ml-tree'
    Expect 'close coverage: a session of another root is no session' (Get-CloseCoverageLines -Sessions @((S 71 $web $false), (S 72 4242 $false)) -Trees $trees) -Contains 'close not applicable for ml-tree'
    Expect 'close coverage: a tree that did not run is not judged' (Get-CloseCoverageLines -Sessions @() -Trees @{ 'web-tree' = 0 })
    Expect 'close coverage: no row for the tree that has a session' @(if (@(Get-CloseCoverageLines -Sessions @((S 71 $web $false)) -Trees $trees).Count -eq 1) { '' } else { 'not one row' })

    # The journal of AD-13.
    $toneX = [pscustomobject]@{ Pid = 9101; Exe = 'C:\t\tone-a.exe'; StartUtc = [DateTime]::new(2026, 11, 25, 10, 0, 0, [DateTimeKind]::Utc) }
    $toneY = [pscustomobject]@{ Pid = 9102; Exe = 'C:\t\tone-b.exe'; StartUtc = [DateTime]::new(2026, 11, 25, 10, 0, 5, [DateTimeKind]::Utc) }
    $jX = [pscustomobject]@{ pid = 9101; startTime = '2026-11-25T10:00:00.0000000Z'; exe = 'C:\t\tone-a.exe' }
    $jY = [pscustomobject]@{ pid = 9102; startTime = '2026-11-25T10:00:05.0004000Z'; exe = 'C:\t\tone-b.exe' }
    Expect 'journal pass: both entries, three fields, the start to 1 ms' (@(Get-JournalShapeProblems -Entries @($jX, $jY) -Label 'j') + @(Get-JournalContentProblems -Entries @($jX, $jY) -Expected @($toneX, $toneY) -Label 'j'))
    Expect 'journal pass: empty journal for no tone' (Get-JournalContentProblems -Entries @() -Expected @() -Label 'j')
    Expect 'journal fail: a fourth field' (Get-JournalShapeProblems -Entries @([pscustomobject]@{ pid = 9101; startTime = '2026-11-25T10:00:00Z'; exe = 'C:\t\tone-a.exe'; schemaVersion = 1 }) -Label 'j') -Contains 'expected exactly pid, startTime and exe'
    Expect 'journal fail: a field missing' (Get-JournalShapeProblems -Entries @([pscustomobject]@{ pid = 9101; exe = 'C:\t\tone-a.exe' }) -Label 'j') -Contains 'expected exactly pid, startTime and exe'
    Expect 'journal fail: another exe' (Get-JournalContentProblems -Entries @([pscustomobject]@{ pid = 9101; startTime = '2026-11-25T10:00:00Z'; exe = 'C:\t\other.exe' }) -Expected @($toneX) -Label 'j') -Contains "has exe 'C:\t\other.exe'"
    Expect 'journal fail: the start differs by 5 ms' (Get-JournalContentProblems -Entries @([pscustomobject]@{ pid = 9101; startTime = '2026-11-25T10:00:00.005Z'; exe = 'C:\t\tone-a.exe' }) -Expected @($toneX) -Label 'j') -Contains 'differs from its process by 5'
    Expect 'journal fail: an entry too many' (Get-JournalContentProblems -Entries @($jX, $jY) -Expected @($toneX) -Label 'j') -Contains '2 entries, expected 1'
    Expect 'journal fail: an entry missing' (Get-JournalContentProblems -Entries @($jX) -Expected @($toneX, $toneY) -Label 'j') -Contains 'no entry for the tone pid 9102'
    Expect 'journal fail: the start is not a time' (Get-JournalContentProblems -Entries @([pscustomobject]@{ pid = 9101; startTime = 'yesterday'; exe = 'C:\t\tone-a.exe' }) -Expected @($toneX) -Label 'j') -Contains 'is not a time'
    $stamp0 = [DateTime]::new(2026, 11, 25, 10, 0, 0, [DateTimeKind]::Utc)
    Expect 'journal stability pass: the same time' (Get-JournalStabilityProblems -Before $stamp0 -After $stamp0 -Label 'j')
    Expect 'journal stability fail: written again' (Get-JournalStabilityProblems -Before $stamp0 -After $stamp0.AddSeconds(1) -Label 'j') -Contains 'written again'
    Expect 'journal stability fail: no file' (Get-JournalStabilityProblems -Before $null -After $null -Label 'j') -Contains 'no journal file'

    # The mixer against the tones.
    $expectX = @{}; $expectX[9101] = $true; $expectX[9102] = $false
    Expect 'tones pass: A muted, B unmuted' (Get-ToneStateProblems -Sessions @((S 9101 700 $true), (S 9102 800 $false)) -Expect $expectX -Label 't')
    Expect 'tones fail: B still muted after the cleanup' (Get-ToneStateProblems -Sessions @((S 9101 700 $true), (S 9102 800 $true)) -Expect $expectX -Label 't') -Contains 'the tone pid 9102 is muted, expected unmuted'
    Expect 'tones fail: no session of a tone' (Get-ToneStateProblems -Sessions @((S 9101 700 $true)) -Expect $expectX -Label 't') -Contains 'no mixer session of the tone pid 9102'
    Expect 'tones fail: an Expired session is none' (Get-ToneStateProblems -Sessions @((S 9101 700 $true), (S 9102 800 $false 'expired')) -Expect $expectX -Label 't') -Contains 'no mixer session of the tone pid 9102'

    # Run K: the log of the restarted MediaStation.
    $exeC = 'C:\t\tone-c.exe'
    $kAdopted = E 'appWindowAttached' @{ appId = 'audio-crash-a'; rootPid = 700; adopted = $true }
    $kKept = E 'audioStaleMuteKeptByRule' @{ pid = 9101; rootPid = 700 }
    $kCleared = E 'audioStaleMuteCleared' @{ pid = 9102; sessions = 1 }
    $kUnrecoverable = E 'audioStaleMuteUnrecoverable' @{ exe = $exeC } 'warn'
    $kSummary = E 'audioStaleMuteCleanup' @{ entries = 3; cleared = 1; kept = 1; unrecoverable = 1 }
    function KProblems { param([object[]]$Entries) return (Get-CrashKProblems -Entries $Entries -AppId 'audio-crash-a' -ToneA 9101 -ToneB 9102 -ExeC $exeC) }
    Expect 'K pass' (KProblems @($kAdopted, $kKept, $kCleared, $kUnrecoverable, $kSummary))
    Expect 'K fail: no audioStaleMuteCleared' (KProblems @($kAdopted, $kKept, $kUnrecoverable, $kSummary)) -Contains 'audioStaleMuteCleared of the tone B'
    Expect 'K fail: the tone A was cleared' (KProblems @($kAdopted, $kKept, $kCleared, (E 'audioStaleMuteCleared' @{ pid = 9101; sessions = 1 }), $kUnrecoverable, $kSummary)) -Contains 'audioStaleMuteCleared of pid 9101, which is not the tone B'
    Expect 'K fail: no audioStaleMuteKeptByRule' (KProblems @($kAdopted, $kCleared, $kUnrecoverable, $kSummary)) -Contains 'audioStaleMuteKeptByRule of the tone A'
    Expect 'K fail: a second audioStaleMuteUnrecoverable' (KProblems @($kAdopted, $kKept, $kCleared, $kUnrecoverable, (E 'audioStaleMuteUnrecoverable' @{ exe = 'C:\t\other.exe' } 'warn'), $kSummary)) -Contains 'audioStaleMuteUnrecoverable of C:\t\other.exe'
    Expect 'K fail: the dead process is not the tone C' (KProblems @($kAdopted, $kKept, $kCleared, (E 'audioStaleMuteUnrecoverable' @{ exe = 'C:\t\other.exe' } 'warn'), $kSummary)) -Contains 'audioStaleMuteUnrecoverable of the tone C'
    Expect 'K fail: the summary counts differ' (KProblems @($kAdopted, $kKept, $kCleared, $kUnrecoverable, (E 'audioStaleMuteCleanup' @{ entries = 4; cleared = 2; kept = 1; unrecoverable = 1 }))) -Contains 'expected 3, 1, 1, 1'
    Expect 'K fail: no summary' (KProblems @($kAdopted, $kKept, $kCleared, $kUnrecoverable)) -Contains '0 audioStaleMuteCleanup entries'
    Expect 'K fail: the app of A was not adopted' (KProblems @((E 'appWindowAttached' @{ appId = 'audio-crash-a'; rootPid = 700; adopted = $false }), $kKept, $kCleared, $kUnrecoverable, $kSummary)) -Contains 'adopted:true'

    # Runs D and T: the last chance.
    $dScheduled = E 'debugCrashScheduled' @{ mode = 'dispatcher'; delayMs = 30000 } 'warn'
    $dCrash = E 'dispatcherUnhandledException' @{} 'error'
    $dLast = E 'lastChanceUnmute' @{ outcome = 'completed'; elapsedMs = 12 }
    Expect 'D pass' (Get-LastChanceProblems -Entries @($dScheduled, $dCrash, $dLast) -Mode 'dispatcher' -ExitCode -532462766 -Label 'D')
    Expect 'D pass: elapsed at the budget' (Get-LastChanceProblems -Entries @($dScheduled, $dCrash, (E 'lastChanceUnmute' @{ outcome = 'completed'; elapsedMs = 500 })) -Mode 'dispatcher' -ExitCode -532462766 -Label 'D')
    Expect 'D fail: elapsed 501 ms' (Get-LastChanceProblems -Entries @($dScheduled, $dCrash, (E 'lastChanceUnmute' @{ outcome = 'completed'; elapsedMs = 501 })) -Mode 'dispatcher' -ExitCode -532462766 -Label 'D') -Contains 'took 501 ms'
    Expect 'D fail: outcome timedOut' (Get-LastChanceProblems -Entries @($dScheduled, $dCrash, (E 'lastChanceUnmute' @{ outcome = 'timedOut'; elapsedMs = 500 } 'warn')) -Mode 'dispatcher' -ExitCode -532462766 -Label 'D') -Contains "outcome 'timedOut'"
    Expect 'D fail: no lastChanceUnmute' (Get-LastChanceProblems -Entries @($dScheduled, $dCrash) -Mode 'dispatcher' -ExitCode -532462766 -Label 'D') -Contains '0 lastChanceUnmute entries'
    Expect 'D fail: the wrong exit code' (Get-LastChanceProblems -Entries @($dScheduled, $dCrash, $dLast) -Mode 'dispatcher' -ExitCode 1 -Label 'D') -Contains 'exit code 1'
    Expect 'D fail: the switch was not planned' (Get-LastChanceProblems -Entries @($dCrash, $dLast) -Mode 'dispatcher' -ExitCode -532462766 -Label 'D') -Contains 'no debugCrashScheduled with mode dispatcher'
    Expect 'D fail: the dispatcher handler did not run' (Get-LastChanceProblems -Entries @($dScheduled, $dLast) -Mode 'dispatcher' -ExitCode -532462766 -Label 'D') -Contains 'no dispatcherUnhandledException'
    Expect 'D fail: the unmuting came before the exception was logged' (Get-LastChanceProblems -Entries @($dScheduled, $dLast, $dCrash) -Mode 'dispatcher' -ExitCode -532462766 -Label 'D') -Contains 'logged before dispatcherUnhandledException'
    $tScheduled = E 'debugCrashScheduled' @{ mode = 'thread'; delayMs = 30000 } 'warn'
    $tCrash = E 'unhandledException' @{ isTerminating = $true } 'error'
    Expect 'T pass' (Get-LastChanceProblems -Entries @($tScheduled, $tCrash, $dLast) -Mode 'thread' -ExitCode -532462766 -Label 'T')
    Expect 'T fail: the exception was not terminating' (Get-LastChanceProblems -Entries @($tScheduled, (E 'unhandledException' @{ isTerminating = $false } 'error'), $dLast) -Mode 'thread' -ExitCode -532462766 -Label 'T') -Contains 'with isTerminating:true'
    Expect 'T fail: the mode of the switch is another' (Get-LastChanceProblems -Entries @($dScheduled, $tCrash, $dLast) -Mode 'thread' -ExitCode -532462766 -Label 'T') -Contains 'no debugCrashScheduled with mode thread'
    Expect 'precondition pass' (Get-CrashPreconditionProblems -RuleHeld $true -MixerProblems @() -Label 'D' -RootPid 700)
    Expect 'precondition fail: no rule' (Get-CrashPreconditionProblems -RuleHeld $false -MixerProblems @() -Label 'D' -RootPid 700) -Contains 'no audioRuleApplied {rootPid 700, muted:true}'
    Expect 'precondition fail: the tone was not muted' (Get-CrashPreconditionProblems -RuleHeld $true -MixerProblems @('D before the crash: the tone pid 9101 is unmuted, expected muted') -Label 'D' -RootPid 700) -Contains 'before the crash: D before the crash'
    Expect 'crash runs: warnings of D and T are named' (Get-UnexpectedLogProblems -Entries @($dScheduled, $dCrash, $tCrash) -Allowed ($allowedWarnings + @('debugCrashScheduled', 'dispatcherUnhandledException', 'unhandledException')))
    Expect 'crash runs: the unmuting that timed out is a problem of the log too' (Get-UnexpectedLogProblems -Entries @((E 'lastChanceUnmute' @{ outcome = 'timedOut'; elapsedMs = 500 } 'warn')) -Allowed ($allowedWarnings + @('debugCrashScheduled', 'dispatcherUnhandledException', 'unhandledException'))) -Contains 'lastChanceUnmute'
    Expect 'crash run K: the unrecoverable warning is named' (Get-UnexpectedLogProblems -Entries @($kUnrecoverable) -Allowed ($allowedWarnings + @('audioStaleMuteUnrecoverable', 'mutexAbandoned')))
    Expect 'crash run K: any other warning is a problem' (Get-UnexpectedLogProblems -Entries @((E 'audioSweepFailed' @{} 'warn')) -Allowed ($allowedWarnings + @('audioStaleMuteUnrecoverable', 'mutexAbandoned'))) -Contains 'audioSweepFailed'

    # The tones: a copy of the probe exe starts only with the files the apphost loads beside it.
    $companionRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('audio-tiles-selftest-' + [guid]::NewGuid().ToString('N'))
    try {
        $companionSource = Join-Path $companionRoot 'probe'
        $companionTarget = Join-Path $companionRoot 'tones'
        [void](New-Item -ItemType Directory -Path $companionSource, $companionTarget -Force)
        foreach ($name in @('audio-probe.exe', 'audio-probe.dll', 'audio-probe.deps.json', 'audio-probe.runtimeconfig.json', 'audio-probe.pdb', 'Other.Library.dll', 'tone-9.exe')) { [System.IO.File]::WriteAllText((Join-Path $companionSource $name), $name) }
        [System.IO.File]::WriteAllText((Join-Path $companionTarget 'tone-a.exe'), 'tone')
        Copy-ProbeCompanions -Source $companionSource -Destination $companionTarget
        Copy-ProbeCompanions -Source $companionSource -Destination $companionTarget
        $copied = @(Get-ChildItem -LiteralPath $companionTarget -File | ForEach-Object Name | Sort-Object)
        Expect 'tone companions pass: dll, runtime config, deps and libraries beside the copy' @(foreach ($need in @('audio-probe.dll', 'audio-probe.deps.json', 'audio-probe.runtimeconfig.json', 'Other.Library.dll', 'tone-a.exe')) { if ($copied -notcontains $need) { "missing $need" } })
        Expect 'tone companions fail: the exe of the probe is not copied under its own name' @(if ($copied -contains 'audio-probe.exe') { 'audio-probe.exe copied' })
        Expect 'tone companions fail: another exe of the probe folder is not copied' @(if ($copied -contains 'tone-9.exe') { 'tone-9.exe copied' })
        Expect 'tone companions fail: the symbols are not copied' @(if ($copied -contains 'audio-probe.pdb') { 'audio-probe.pdb copied' })
    }
    finally { Remove-Item -LiteralPath $companionRoot -Recurse -Force -ErrorAction SilentlyContinue }

    # AD-22: the result of a part of the switches for the texts of the stand-ins.
    function Assert-Case {
        param([string]$Name, [bool]$Ok, [string]$Detail = '')
        if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $caseLedger } else { $script:failures++; Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $caseLedger }
    }
    function Assert-PassStep {
        param([string]$Name, $Got, [string]$Result, [string]$Reason = '')
        $gotText = ("$($Got.Result) $($Got.Reason)").Trim()
        $wantText = ("$Result $Reason").Trim()
        Assert-Case $Name ($gotText -ceq $wantText) "got [$gotText], expected [$wantText]"
    }
    $limitText = 'the Netflix limit screen is showing: too many screens in use'
    $hostText = 'the stream host does not answer on port 47989'
    Assert-PassStep 'pass step: a problem' (Get-PassStepResult -Failed -Done -Netflix $limitText) 'FAIL'
    Assert-PassStep 'pass step: both sides real' (Get-PassStepResult -Done) 'PASS'
    Assert-PassStep 'pass step: the Netflix limit screen' (Get-PassStepResult -Done -Netflix $limitText) 'COULD-NOT-RUN' 'limit'
    Assert-PassStep 'pass step: no Netflix session' (Get-PassStepResult -Done -Netflix 'no Netflix session in profiles\netflix: the copy shows the login page') 'COULD-NOT-RUN' 'no-session'
    Assert-PassStep 'pass step: no Netflix profile' (Get-PassStepResult -Done -Netflix 'no profiles\netflix to copy') 'COULD-NOT-RUN' 'no-profile'
    Assert-PassStep 'pass step: no Moonlight host' (Get-PassStepResult -Done -Moonlight $hostText) 'NOT-APPLICABLE' 'no-hardware:moonlight-host'
    Assert-PassStep 'pass step: stand-ins requested' (Get-PassStepResult -Done -Netflix 'stand-in requested' -NetflixRequested -Moonlight 'stand-in requested' -MoonlightRequested) 'NOT-APPLICABLE' 'not-selected'
    Assert-PassStep 'pass step: the start judges the web side only' (Get-PassStepResult -Done -WebOnly -Moonlight $hostText) 'PASS'
    Assert-PassStep 'pass step: a Netflix reason without a code' (Get-PassStepResult -Done -Netflix 'the video does not play within 30 s' -Moonlight $hostText) 'FAIL'
    Assert-PassStep 'pass step: the Netflix code comes first' (Get-PassStepResult -Done -Netflix $limitText -Moonlight $hostText) 'COULD-NOT-RUN' 'limit'
    Assert-PassStep 'pass step: never completed' (Get-PassStepResult) ''
    Assert-PassStep 'pass step: no pageHello on the Netflix side' (Get-PassStepResult -Done -Netflix 'no pageHello within 30s: the page state is unreadable' -Moonlight $hostText) 'FAIL'
    Assert-PassStep 'pass step: no Moonlight client' (Get-PassStepResult -Done -Moonlight 'Moonlight.exe not found') 'NOT-APPLICABLE' 'no-hardware:moonlight-client'
    Assert-PassStep 'pass step: no moonlight entry' (Get-PassStepResult -Done -Moonlight 'no moonlight entry in the real apps.json and no -MoonlightHost') 'NOT-APPLICABLE' 'no-hardware:moonlight-client'
    Assert-PassStep 'pass step: a requested stand-in beside the host text' (Get-PassStepResult -Done -Netflix 'stand-in requested' -NetflixRequested -Moonlight $hostText) 'NOT-APPLICABLE' 'no-hardware:moonlight-host'
    Assert-PassStep 'pass step: a stand-in text that the call did not request' (Get-PassStepResult -Done -Netflix 'stand-in requested') 'FAIL'

    # Ticket 6.2: the call of Get-PassStepResult in the run (the one with `-WebOnly:`) binds -NetflixRequested to $NetflixStandIn and -MoonlightRequested to $MoonlightStandIn, so a
    # stand-in that the call asked for is NOT-APPLICABLE and not read as a stop text (the text `stand-in requested` has no row in Get-StopReason, so it would be FAIL).
    $selfTokens = $null
    $selfErrors = $null
    $selfAst = [System.Management.Automation.Language.Parser]::ParseFile($PSCommandPath, [ref]$selfTokens, [ref]$selfErrors)
    $runCalls = @($selfAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Get-PassStepResult' -and @($n.CommandElements | Where-Object { $_ -is [System.Management.Automation.Language.CommandParameterAst] -and $_.ParameterName -ceq 'WebOnly' -and $null -ne $_.Argument }).Count -gt 0 }, $true))
    $wiringProblems = @()
    if ($runCalls.Count -ne 1) { $wiringProblems += "$($runCalls.Count) calls of Get-PassStepResult with -WebOnly:<value>, expected 1" }
    else {
        foreach ($pair in @(@('NetflixRequested', '$NetflixStandIn'), @('MoonlightRequested', '$MoonlightStandIn'))) {
            $bound = @($runCalls[0].CommandElements | Where-Object { $_ -is [System.Management.Automation.Language.CommandParameterAst] -and $_.ParameterName -ceq $pair[0] -and $null -ne $_.Argument -and $_.Argument.Extent.Text -ceq $pair[1] })
            if ($bound.Count -ne 1) { $wiringProblems += "-$($pair[0]) is not bound to $($pair[1])" }
        }
    }
    Assert-Case 'pass step: the run passes the stand-in switches of the call' ($wiringProblems.Count -eq 0) ($wiringProblems -join '; ')

    # AD-22: the STEP lines of Write-RunSteps for the facts of a run, read back from its output (`6>&1`) and counted by Get-StepLineProblems against $Steps.
    # -Result is step -> result, -Reasons step -> reason, -Started the steps that began, -NotApplicable the steps of the mode that is not run, -Why the reason of the steps that did not run.
    $passSteps = @('start', 'home', 'moonlight', 'web', 'end')
    $crashSteps = @('K', 'D', 'T')
    function Get-RunStepLines {
        param([hashtable]$Result = @{}, [hashtable]$Reasons = @{}, [string[]]$Started = @(), [string[]]$NotApplicable = @(), [string]$Why = '')
        $results = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
        foreach ($key in $Result.Keys) { $results[[string]$key] = [string]$Result[$key] }
        $reasonMap = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
        foreach ($key in $Reasons.Keys) { $reasonMap[[string]$key] = [string]$Reasons[$key] }
        $begunSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        foreach ($id in $Started) { [void]$begunSet.Add($id) }
        $ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        return @(& { Write-RunSteps -Results $results -Reasons $reasonMap -Begun $begunSet -NotApplicable $NotApplicable -Reason $Why -Ledger $ledger } 6>&1 | ForEach-Object { [string]$_ })
    }
    function Assert-StepLines {
        # -Default is the end of the line of each step (for example 'PASS'), -Tail the end of the line of the steps that differ, by step.
        param([string]$Name, [string[]]$Lines, [string]$Default, [hashtable]$Tail = @{})
        $expected = @($Steps | ForEach-Object { if ($Tail.ContainsKey($_)) { "STEP $_ $($Tail[$_])" } else { "STEP $_ $Default" } })
        $stepProblems = @(Get-StepLineProblems -Lines $Lines -Steps $Steps)
        Assert-Case $Name (($Lines -join "`n") -ceq ($expected -join "`n") -and $stepProblems.Count -eq 0) "STEP lines [$($Lines -join ' | ')], expected [$($expected -join ' | ')], problems [$($stepProblems -join ' | ')]"
    }
    function Get-Tails {
        # The same tail for each step of -Ids, with -Over on top.
        param([string[]]$Ids, [string]$Tail, [hashtable]$Over = @{})
        $tails = @{}
        foreach ($id in $Ids) { $tails[$id] = $Tail }
        foreach ($key in $Over.Keys) { $tails[$key] = $Over[$key] }
        return $tails
    }
    function Get-FullResult {
        $all = @{}
        foreach ($id in @('install') + $passSteps + @('isolation')) { $all[$id] = 'PASS' }
        return $all
    }
    function Get-CrashResult {
        $all = @{}
        foreach ($id in @('install') + $crashSteps + @('isolation')) { $all[$id] = 'PASS' }
        return $all
    }
    $fullBegun = @('install') + $passSteps + @('isolation')
    Assert-StepLines 'steps: a full run' (Get-RunStepLines -Result (Get-FullResult) -Started $fullBegun -NotApplicable $crashSteps) 'PASS' (Get-Tails -Ids $crashSteps -Tail 'NOT-APPLICABLE not-selected')
    Assert-StepLines 'steps: a crash recovery run' (Get-RunStepLines -Result (Get-CrashResult) -Started (@('install') + $crashSteps + @('isolation')) -NotApplicable $passSteps) 'PASS' (Get-Tails -Ids $passSteps -Tail 'NOT-APPLICABLE not-selected')
    $standIns = Get-FullResult
    foreach ($id in $passSteps) { $standIns[$id] = 'NOT-APPLICABLE' }
    $standIns['start'] = 'COULD-NOT-RUN'
    $standInReasons = @{ start = 'limit' }
    foreach ($id in @('home', 'moonlight', 'web', 'end')) { $standInReasons[$id] = 'no-hardware:moonlight-host' }
    Assert-StepLines 'steps: stand-ins' (Get-RunStepLines -Result $standIns -Reasons $standInReasons -Started $fullBegun -NotApplicable $crashSteps) 'PASS' (Get-Tails -Ids $crashSteps -Tail 'NOT-APPLICABLE not-selected' -Over @{
        start = 'COULD-NOT-RUN limit'; home = 'NOT-APPLICABLE no-hardware:moonlight-host'; moonlight = 'NOT-APPLICABLE no-hardware:moonlight-host'; web = 'NOT-APPLICABLE no-hardware:moonlight-host'; end = 'NOT-APPLICABLE no-hardware:moonlight-host' })
    $failMoonlight = Get-FullResult
    $failMoonlight['moonlight'] = 'FAIL'
    Assert-StepLines 'steps: a problem in moonlight' (Get-RunStepLines -Result $failMoonlight -Started $fullBegun -NotApplicable $crashSteps) 'PASS' (Get-Tails -Ids $crashSteps -Tail 'NOT-APPLICABLE not-selected' -Over @{ moonlight = 'FAIL' })
    Assert-StepLines 'steps: run aborted in K' (Get-RunStepLines -Result @{ install = 'PASS'; isolation = 'PASS' } -Started @('install', 'K', 'isolation') -NotApplicable $passSteps) 'PASS' (Get-Tails -Ids $passSteps -Tail 'NOT-APPLICABLE not-selected' -Over @{
        K = 'FAIL'; D = 'FAIL'; T = 'FAIL' })
    Assert-StepLines 'steps: run aborted after the passes' (Get-RunStepLines -Result @{ install = 'PASS'; isolation = 'PASS' } -Started $fullBegun -NotApplicable $crashSteps) 'PASS' (Get-Tails -Ids ($passSteps + $crashSteps) -Tail 'FAIL' -Over @{
        K = 'NOT-APPLICABLE not-selected'; D = 'NOT-APPLICABLE not-selected'; T = 'NOT-APPLICABLE not-selected' })
    $installCouldNotRun = @{ install = 'COULD-NOT-RUN'; isolation = 'PASS' }
    $installBegun = @('install', 'isolation')
    # The install stopped with no reason of the list (a missing file or program): the step is FAIL (ticket 6.22).
    Assert-StepLines 'steps: the install stopped with no reason' (Get-RunStepLines -Result @{ install = 'FAIL'; isolation = 'PASS' } -Started $installBegun -NotApplicable $crashSteps) 'PASS' (Get-Tails -Ids $passSteps -Tail 'FAIL' -Over @{
        install = 'FAIL'; K = 'NOT-APPLICABLE not-selected'; D = 'NOT-APPLICABLE not-selected'; T = 'NOT-APPLICABLE not-selected' })
    Assert-StepLines 'steps: the Netflix profile is in use' (Get-RunStepLines -Result $installCouldNotRun -Reasons @{ install = 'busy' } -Started $installBegun -NotApplicable $crashSteps -Why 'busy') 'PASS' (Get-Tails -Ids ($passSteps + $crashSteps + @('install')) -Tail 'COULD-NOT-RUN busy' -Over @{
        K = 'NOT-APPLICABLE not-selected'; D = 'NOT-APPLICABLE not-selected'; T = 'NOT-APPLICABLE not-selected' })
    Assert-StepLines 'steps: lock' (Get-RunStepLines -NotApplicable $crashSteps -Why 'lock') 'COULD-NOT-RUN lock' (Get-Tails -Ids $crashSteps -Tail 'NOT-APPLICABLE not-selected')
    Assert-StepLines 'steps: busy' (Get-RunStepLines -NotApplicable $crashSteps -Why 'busy') 'COULD-NOT-RUN busy' (Get-Tails -Ids $crashSteps -Tail 'NOT-APPLICABLE not-selected')
    Assert-StepLines 'steps: could not run, no reason' (Get-RunStepLines -NotApplicable $crashSteps -Why '') 'FAIL' (Get-Tails -Ids $crashSteps -Tail 'NOT-APPLICABLE not-selected')

    if ($failures -gt 0) { Write-Host "$failures self-test case(s) failed"; exit 1 }
    Write-Host 'self-test OK'
    exit 0
}

# --- The live run. ---

$stamp = [DateTime]::UtcNow.ToString('yyyyMMddHHmmss')
$unique = "$stamp-$PID"
$localApp = [Environment]::GetFolderPath('LocalApplicationData')
$userDataRoot = Join-Path $localApp 'MediaStation'
# Everything the check writes or starts lives under $tmp (an install of its own with its own data root, AD-17); the user's data root is only read.
$tmp = Join-Path $localApp "Temp\ms-check-audio-$unique"
$taskName = "MediaStation-Check-audio-$unique"
$version = "0.0.0-check.$stamp"
$dataRoot = Join-Path $tmp 'data'
$checkLogsDir = Join-Path $dataRoot 'logs'
$installRoot = Join-Path $tmp 'install'
$versionDir = Join-Path $installRoot $version
$exePath = Join-Path $versionDir 'MediaStation.exe'
$journalPath = Join-Path $dataRoot 'audio-muted.json'
$userConfigDir = Join-Path $userDataRoot 'config'
$MutexName = 'Local\MediaStation.SingleInstance'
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
$stepRecord = New-StepRecord -Problems $problems
$stepResults = $stepRecord.Results
$stepReasons = $stepRecord.Reasons
$stepsBegun = $stepRecord.Begun
$stepsFailed = $stepRecord.Failed
$stepsDone = $stepRecord.Done
$script:notApplicable = ''
$script:couldNotRun = ''
$app = $null
$runIds = New-Object System.Collections.Generic.List[int]
$ExcludedProfileDirs = @('Cache', 'Code Cache', 'GPUCache', 'CacheStorage', 'DawnCache', 'DawnGraphiteCache', 'DawnWebGPUCache', 'GraphiteDawnCache', 'ShaderCache', 'GrShaderCache', 'GPUPersistentCache', 'component_crx_cache', 'extensions_crx_cache')
$GateClicks = 8
$GateClickSeconds = 8
$ScreenSeconds = 30
$TileSelector = 'button[data-uia^="profile-selector+tile-"]'
$ProbeLetter = 'a'
# The user's Netflix profile is only copied from; the copy and every file of the run sit in the data root of the check.
$sourceProfile = Join-Path $userDataRoot 'profiles\netflix'
$profilesRoot = Join-Path $dataRoot 'profiles'
$userAppsPath = Join-Path $userConfigDir 'apps.json'
$userSettingsPath = Join-Path $userConfigDir 'settings.json'
$inputPath = Join-Path $dataRoot 'config\input.json'
$lockPath = Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'
$dpadDir = Join-Path $PSScriptRoot 'check-netflix-dpad'
$evidenceDir = $ShotsDir
$evidenceJsonl = Join-Path $ShotsDir 'audio-tiles.jsonl'
$probeDir = Join-Path $tmp 'audio-probe'
$standInDir = Join-Path $tmp 'standin'
$probeExe = Join-Path $probeDir 'audio-probe.exe'
$standInExe = Join-Path $standInDir 'sdl-app-standin.exe'
$standInEvents = Join-Path $standInDir 'standin-events.jsonl'
$tonesDir = Join-Path $tmp 'tones'
$script:tones = New-Object System.Collections.Generic.List[object]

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

function Stop-CouldNotRun {
    # After the install exists: leaves through the catch of the run, whose `finally` removes everything of the check; the verdict is `could not run` (exit 2).
    param([string]$Reason, [string]$StepReason = '')
    $script:couldNotRun = $Reason
    $script:couldNotRunStep = $StepReason
    throw "could not run: $Reason"
}

Set-CheckContext -LogsDir $checkLogsDir -LockPath $lockPath -LockWaitMinutes $LockWaitMinutes -OnProblem { param($Message) Problem $Message } -Foreground { Get-Foreground } -ProfileProcesses { Get-ProfileProcesses }

# The probe's helpers and page expressions, dot-sourced into this scope (they use the variables above), as tools/check-osk-netflix.ps1 does.
foreach ($borrowed in @('helpers.ps1', 'page-expressions.ps1')) {
    $borrowedPath = Join-Path $dpadDir $borrowed
    if (-not (Test-Path -LiteralPath $borrowedPath)) {
        Write-RunSteps -NotApplicable $stepsNotApplicable -Reason '' -Ledger $stepLedger
        Write-Host "VERDICT could not run: missing $borrowedPath"
        exit 2
    }
    . $borrowedPath
}

# --- Preconditions: each ends the run as could-not-run (exit 2) before anything is built, installed or started. ---
$fixturePath = Join-Path $PSScriptRoot 'fixtures\harness-audio.html'
$sampleManifest = Join-Path $PSScriptRoot 'samples\page\drivers\audio-tone-sample\manifest.json'
foreach ($required in @($fixturePath, $sampleManifest)) {
    if (-not (Test-Path -LiteralPath $required)) {
        Write-RunSteps -NotApplicable $stepsNotApplicable -Reason '' -Ledger $stepLedger
        Write-Host "VERDICT could not run: $required does not exist"
        exit 2
    }
}

# The pause measurement holds the foreground while foreground.lock is held (AGENTS.md, DW-143); the wait can be long, so the checks of what it may find running come after it.
$lockReason = Wait-ForegroundLock
if ($lockReason) {
    Write-RunSteps -NotApplicable $stepsNotApplicable -Reason 'lock' -Ledger $stepLedger
    Write-Host "VERDICT could not run: $lockReason"
    exit 2
}
$mutexProbe = $null
$mutexExists = [System.Threading.Mutex]::TryOpenExisting($MutexName, [ref]$mutexProbe)
if ($mutexExists) { $mutexProbe.Dispose() }
$preflight = Get-PreflightReason -MutexExists $mutexExists -Processes @(Get-CimInstance Win32_Process -Filter "Name='MediaStation.exe'") -TempRoot $tmp
if ($preflight) {
    Write-RunSteps -NotApplicable $stepsNotApplicable -Reason 'busy' -Ledger $stepLedger
    Write-Host "VERDICT could not run: $preflight"
    exit 2
}
if (-not $CrashRecovery -and @(Get-Process -Name 'Moonlight' -ErrorAction SilentlyContinue).Count -gt 0) {
    Write-RunSteps -NotApplicable $stepsNotApplicable -Reason 'busy' -Ledger $stepLedger
    Write-Host 'VERDICT could not run: Moonlight is already running; close it and retry.'
    exit 2
}
if (@(Get-NetTCPConnection -LocalPort 9230, 9231 -State Listen -ErrorAction SilentlyContinue).Count -gt 0) {
    Write-RunSteps -NotApplicable $stepsNotApplicable -Reason 'busy' -Ledger $stepLedger
    Write-Host 'VERDICT could not run: port 9230 or 9231 is already listening; free it and retry.'
    exit 2
}

New-Item -ItemType Directory -Force -Path $ShotsDir | Out-Null
Set-CheckContext -NoteFile (Join-Path $ShotsDir 'run.log') -EvidenceDir $evidenceDir -EvidenceJsonl $evidenceJsonl
$board = Get-CimInstance Win32_BaseBoard
$system = Get-CimInstance Win32_ComputerSystem
$configHashBefore = Get-FolderHash -Folder $userConfigDir
$userFoldersAbsent = @('config', 'logs', 'profiles', 'webview2') | Where-Object { -not (Test-Path -LiteralPath (Join-Path $userDataRoot $_)) }
$programsFolderExisted = Test-Path -LiteralPath (Join-Path $localApp 'Programs\MediaStation')
$notBefore = [DateTimeOffset]::UtcNow.AddSeconds(-1)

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

function Write-RunConfig {
    # The config\ of the check's own under its data root (the user's config\ is only read): apps.json with the tiles, input.json of the samples, and settings.json with the values of
    # the user's file (the Moonlight client the product would start) and, with the stand-in, moonlightExe of the stand-in.
    param([object[]]$Tiles, [string]$MoonlightExeOverride = '')
    Write-CheckConfig -DataRoot $dataRoot -Apps $Tiles
    $source = if (Test-Path -LiteralPath $userSettingsPath) { $userSettingsPath } else { Join-Path $dataRoot 'config\settings.json' }
    $settings = [ordered]@{}
    foreach ($property in (Get-Content -LiteralPath $source -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties) { $settings[$property.Name] = $property.Value }
    if ($MoonlightExeOverride.Length -gt 0) { $settings['moonlightExe'] = $MoonlightExeOverride }
    [System.IO.File]::WriteAllText((Join-Path $dataRoot 'config\settings.json'), ($settings | ConvertTo-Json -Depth 10), (New-Object System.Text.UTF8Encoding $false))
}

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
    $mark = Get-Mark -App $app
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
        Invoke-RunCleanup -Actions @(
            {
                # Unmuted before it is killed, so no muted entry of this exe is left in the mixer's memory.
                [void](& $toneExe set-mute --pid $tonePid --mute false | Out-String)
            },
            {
                Stop-Process -Id $tonePid -Force -ErrorAction SilentlyContinue
            },
            {
                Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'newSession'; label = $Label; rootPid = $RootPid; pid = $tonePid; expectMuted = $ExpectMuted; appearMs = $appear; settledMs = $settled; firstSeenMuted = $firstMuted; logged = $logged; inTree = $inTree; relapsed = $relapsed })
            }
        )
    }
    if ($null -eq $appear -or $null -eq $settled) { return $null }
    return [int]($settled - $appear)
}

# One switch: the key (the action), then the log, the mixer and the new sessions against the state that must follow.
function Invoke-Switch {
    param([string]$From, [string]$To, [string]$State, [scriptblock]$Action, [string[]]$AllowedApps)
    $script:switchTotal++
    $label = "switch $($script:switchTotal) $From->$To"
    $mark = Get-Mark -App $app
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

# --- The crash runs of ticket 11.3 (AD-5, DW-318): the journal audio-muted.json, its cleanup after a hard kill and the last chance of an unhandled exception. ---

function Read-MuteJournal {
    # The journal of the check's data root: $null when there is no file, else the objects of its array (an unreadable file throws).
    if (-not (Test-Path -LiteralPath $journalPath)) { return $null }
    $text = [System.IO.File]::ReadAllText($journalPath, [System.Text.Encoding]::UTF8)
    $parsed = $text | ConvertFrom-Json
    $items = New-Object System.Collections.Generic.List[object]
    foreach ($item in @($parsed)) {
        if ($item -is [array]) { foreach ($inner in $item) { if ($null -ne $inner) { $items.Add($inner) } } }
        elseif ($null -ne $item) { $items.Add($item) }
    }
    return , $items.ToArray()
}

function Start-CrashRun {
    # MediaStation straight from the version folder (not through the task): the switch of the crash runs reaches it only through the environment of its start, and the way a supervisor
    # starts it after a restart is the same file. -CrashSwitch is the value of MEDIASTATION_DEBUG_CRASH for this one start.
    param([string]$CrashSwitch = '')
    if ($CrashSwitch.Length -gt 0) { $env:MEDIASTATION_DEBUG_CRASH = $CrashSwitch }
    try { $script:app = Start-Process -FilePath $exePath -PassThru } finally { Invoke-RunCleanup -Actions @({ Remove-Item Env:\MEDIASTATION_DEBUG_CRASH -ErrorAction SilentlyContinue }) }
    $runIds.Add($script:app.Id)
    Note ("MediaStation pid {0}{1}" -f $script:app.Id, $(if ($CrashSwitch.Length -gt 0) { " with MEDIASTATION_DEBUG_CRASH=$CrashSwitch" } else { '' }))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'mediastation-start'; pid = $script:app.Id; crashSwitch = $CrashSwitch })
    $started = $script:app
    if (-not (Wait-For -Seconds 30 -Condition { $started.Refresh(); $started.MainWindowHandle -ne 0 })) { throw 'MediaStation window did not appear within 30s.' }
    if (-not (Wait-For -Seconds 30 -Condition { (Get-Count -App $started -Msg 'snapshotPublished') -ge 1 })) { throw 'No snapshotPublished within 30s.' }
    if ((Get-Count -App $started -Msg 'devHarnessEnabled') -ne 0) { throw 'The dev harness is enabled.' }
    return $started
}

function Get-AttachedEntry {
    param([int]$ProcessId, [string]$AppId)
    return @(Get-RunEntries -ProcessId $ProcessId -Msg 'appWindowAttached' | Where-Object { [string]$_.data.appId -eq $AppId }) | Select-Object -First 1
}

function Start-Tone {
    # A tone under -RootPid from its own copy of audio-probe.exe: Windows remembers a mute by exe path, so only a copy under its own name is ever muted by this check.
    param([string]$Name, [int]$RootPid)
    [void](New-Item -ItemType Directory -Path $tonesDir -Force)
    $toneExe = Join-Path $tonesDir ($Name + '.exe')
    Copy-Item -LiteralPath $probeExe -Destination $toneExe -Force
    # The copy is an apphost: it starts audio-probe.dll (named in the exe) from its own folder, together with the runtime config and the dependency files.
    Copy-ProbeCompanions -Source $probeDir -Destination $tonesDir
    $spawned = (& $toneExe spawn-tone --parent $RootPid --seconds 900 | Out-String) | ConvertFrom-Json
    if ($null -eq $spawned -or $null -ne $spawned.error -or [int]$spawned.pid -le 0) { throw "could not start the tone $Name under ${RootPid}: $(if ($null -ne $spawned.error) { $spawned.error } else { 'no pid in the output of spawn-tone' })" }
    $tone = [pscustomobject]@{ Name = $Name; Exe = $toneExe; Pid = [int]$spawned.pid; StartUtc = (Get-Process -Id ([int]$spawned.pid)).StartTime.ToUniversalTime(); Root = $RootPid }
    $script:tones.Add($tone)
    Note "tone $Name pid $($tone.Pid) under rootPid $RootPid"
    return $tone
}

function New-ToneExpect {
    # -Expect of Wait-ToneState: tone pid -> muted.
    param([object[]]$Muted = @(), [object[]]$Unmuted = @())
    $expect = @{}
    foreach ($tone in @($Muted)) { $expect[[int]$tone.Pid] = $true }
    foreach ($tone in @($Unmuted)) { $expect[[int]$tone.Pid] = $false }
    return $expect
}

function Wait-ToneState {
    # The mixer until the tones are in the wanted state (-Expect: pid -> muted) or -Seconds pass; returns the problems of the last reading ('' list when it matched).
    param([int[]]$Roots, [hashtable]$Expect, [double]$Seconds, [string]$Label)
    $script:last = @()
    [void](Wait-For -Seconds $Seconds -Condition { $script:last = @(Get-ToneStateProblems -Sessions @((Get-Mixer -Roots $Roots).sessions) -Expect $Expect -Label $Label); $script:last.Count -eq 0 })
    return @($script:last)
}

function Save-Journal {
    param([string]$Name)
    if (Test-Path -LiteralPath $journalPath) { Copy-Item -LiteralPath $journalPath -Destination (Join-Path $ShotsDir ("journal-$Name.json")) -Force }
}

function Invoke-CrashRunK {
    # K: a hard kill of MediaStation leaves tones of two trees muted; the next start clears the one that no rule holds (cleared), leaves the one a rule holds (kept) and
    # reports the one whose process is gone (unrecoverable), and the next close leaves the journal empty.
    Note '=== crash run K: hard kill, restart, cleanup ==='
    Write-RunConfig -Tiles @($tileA, $tileB)
    $m1 = Start-CrashRun
    Send-ShellTileKey -App $m1 -Vk $vks['ok'] -Name 'OK (tile A)'
    if (-not (Wait-For -Seconds 30 -Condition { $null -ne (Get-AttachedEntry -ProcessId $m1.Id -AppId $idA) })) { Problem "K: no appWindowAttached of $idA within 30 s"; return }
    $rootA = [int](Get-AttachedEntry -ProcessId $m1.Id -AppId $idA).data.rootPid
    Start-Sleep -Seconds 2
    $toneA = Start-Tone -Name 'tone-a' -RootPid $rootA
    Send-Key -Vk $vks['home']
    if (-not (Wait-For -Seconds 15 -Condition { $r = Get-LastRule -Entries @(Get-RunEntries -ProcessId $m1.Id) -RootPid $rootA; $null -ne $r -and [bool]$r.data.muted })) { Problem "K: no muted rule of rootPid $rootA after Home"; return }
    Send-ShellTileKey -App $m1 -Vk $vks['right'] -Name 'right (to tile B)'
    Send-ShellTileKey -App $m1 -Vk $vks['ok'] -Name 'OK (tile B)'
    if (-not (Wait-For -Seconds 30 -Condition { $null -ne (Get-AttachedEntry -ProcessId $m1.Id -AppId $idB) })) { Problem "K: no appWindowAttached of $idB within 30 s"; return }
    $rootB = [int](Get-AttachedEntry -ProcessId $m1.Id -AppId $idB).data.rootPid
    Start-Sleep -Seconds 2
    $toneB = Start-Tone -Name 'tone-b' -RootPid $rootB
    $toneC = Start-Tone -Name 'tone-c' -RootPid $rootB
    Send-Key -Vk $vks['home']
    if (-not (Wait-For -Seconds 15 -Condition { $r = Get-LastRule -Entries @(Get-RunEntries -ProcessId $m1.Id) -RootPid $rootB; $null -ne $r -and [bool]$r.data.muted })) { Problem "K: no muted rule of rootPid $rootB after Home"; return }
    $roots = @($rootA, $rootB)
    Add-Problems (Wait-ToneState -Roots $roots -Expect (New-ToneExpect -Muted @($toneA, $toneB, $toneC)) -Seconds 8 -Label 'K before the kill')

    # The journal: the three tones, each with exactly three fields, no temporary file, and no write while nothing changes.
    $expected = @($toneA, $toneB, $toneC) | ForEach-Object { [pscustomobject]@{ Pid = $_.Pid; Exe = $_.Exe; StartUtc = $_.StartUtc } }
    [void](Wait-For -Seconds 8 -Condition { $j = Read-MuteJournal; $null -ne $j -and @($j).Count -eq 3 })
    Save-Journal -Name 'K-before-kill'
    $journal = Read-MuteJournal
    if ($null -eq $journal) { Problem 'K: no audio-muted.json after three sessions were muted' }
    else {
        Add-Problems (Get-JournalShapeProblems -Entries @($journal) -Label 'K journal')
        Add-Problems (Get-JournalContentProblems -Entries @($journal) -Expected $expected -Label 'K journal')
    }
    if (Test-Path -LiteralPath ($journalPath + '.tmp')) { Problem 'K journal: audio-muted.json.tmp is left next to the journal' }
    $writtenBefore = (Get-Item -LiteralPath $journalPath -ErrorAction SilentlyContinue).LastWriteTimeUtc
    Start-Sleep -Seconds 5
    $writtenAfter = (Get-Item -LiteralPath $journalPath -ErrorAction SilentlyContinue).LastWriteTimeUtc
    Add-Problems (Get-JournalStabilityProblems -Before $writtenBefore -After $writtenAfter -Label 'K journal')

    # The kill: only tile A stays in the config, so after the restart a rule holds tree A and nothing holds tree B; tone C is gone.
    Write-RunConfig -Tiles @($tileA)
    Stop-Process -Id $m1.Id -Force
    [void]$m1.WaitForExit(10000)
    Stop-Process -Id $toneC.Pid -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 500
    $condition = @(Get-ToneStateProblems -Sessions @((Get-Mixer -Roots $roots).sessions) -Expect (New-ToneExpect -Muted @($toneA, $toneB)) -Label 'K after the kill')
    if ($condition.Count -gt 0) { Add-Problems $condition; Problem 'K: the condition of the scenario does not hold: the tones of A and B must stay muted after the hard kill'; return }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'crashK-killed'; m1 = $m1.Id; toneA = $toneA.Pid; toneB = $toneB.Pid; toneC = $toneC.Pid })

    # The restart.
    $m2 = Start-CrashRun
    $cleaned = Wait-For -Seconds 75 -Condition { @(Get-RunEntries -ProcessId $m2.Id -Msg 'audioStaleMuteCleanup').Count -ge 1 }
    if (-not $cleaned) { Problem 'K: no audioStaleMuteCleanup within 75 s of the restart' }
    Start-Sleep -Seconds 1
    $entries2 = @(Get-RunEntries -ProcessId $m2.Id)
    Add-Problems (Get-CrashKProblems -Entries $entries2 -AppId $idA -ToneA $toneA.Pid -ToneB $toneB.Pid -ExeC $toneC.Exe)
    Add-Problems (Wait-ToneState -Roots @() -Expect (New-ToneExpect -Muted @($toneA) -Unmuted @($toneB)) -Seconds 3 -Label 'K after the cleanup')
    Save-Journal -Name 'K-after-cleanup'
    $journal = Read-MuteJournal
    if ($null -eq $journal) { Problem 'K: no audio-muted.json after the cleanup' }
    else {
        Add-Problems (Get-JournalShapeProblems -Entries @($journal) -Label 'K journal after the cleanup')
        Add-Problems (Get-JournalContentProblems -Entries @($journal) -Expected @($expected | Where-Object { $_.Pid -eq $toneA.Pid }) -Label 'K journal after the cleanup')
    }
    Add-Problems (Get-UnexpectedLogProblems -Entries @(Get-RunEntries -ProcessId $m1.Id) -Allowed ($allowedWarnings + @('mutexAbandoned')))
    Add-Problems (Get-UnexpectedLogProblems -Entries $entries2 -Allowed ($allowedWarnings + @('audioStaleMuteUnrecoverable', 'mutexAbandoned')))

    # The next close: the rule of tree A ends, the tone is unmuted and the journal is empty.
    $closed = $true
    if ($m2.HasExited) { Problem "K: the restarted MediaStation had already exited (code $($m2.ExitCode))"; $closed = $false }
    else { [void]$m2.CloseMainWindow() }
    if ($closed -and -not $m2.WaitForExit(15000)) { Stop-Process -Id $m2.Id -Force -ErrorAction SilentlyContinue; Problem 'K: the restarted MediaStation did not close within 15 s'; $closed = $false }
    if ($closed -and $m2.ExitCode -ne 0) { Problem "K: the restarted MediaStation closed with exit code $($m2.ExitCode), expected 0" }
    Add-Problems (Wait-ToneState -Roots @() -Expect (New-ToneExpect -Unmuted @($toneA)) -Seconds 5 -Label 'K after the close')
    $journal = Read-MuteJournal
    if ($null -eq $journal) { Problem 'K: no audio-muted.json after the close' }
    else { Add-Problems (Get-JournalContentProblems -Entries @($journal) -Expected @() -Label 'K journal after the close') }
    Save-Journal -Name 'K-after-close'
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'crashK-done'; m2 = $m2.Id; cleaned = $cleaned })
}

function Invoke-CrashRunLastChance {
    # D (Mode dispatcher) and T (Mode thread): an unhandled exception raised by the test switch 30 s after the start ends the process, and the last chance unmutes the tree with a rule
    # within the budget of 500 ms. The tone is started under the tree after MediaStation holds it (an adopted app or a launched one), so no earlier run is needed.
    param([string]$Mode, [string]$ToneName)
    $label = if ($Mode -eq 'dispatcher') { 'D' } else { 'T' }
    Note "=== crash run ${label}: unhandled exception ($Mode) ==="
    Write-RunConfig -Tiles @($tileA)
    $m = Start-CrashRun -CrashSwitch ("{0}:{1}" -f $Mode, $CrashDelaySeconds)
    $attached = $null
    if (Wait-For -Seconds 20 -Condition { $null -ne (Get-AttachedEntry -ProcessId $m.Id -AppId $idA) }) { $attached = Get-AttachedEntry -ProcessId $m.Id -AppId $idA }
    elseif (-not $m.HasExited) {
        # The stand-in did not survive the earlier close: MediaStation starts it, and Home puts its tree under the muting rule.
        Send-ShellTileKey -App $m -Vk $vks['ok'] -Name 'OK (tile A)'
        if (Wait-For -Seconds 20 -Condition { $null -ne (Get-AttachedEntry -ProcessId $m.Id -AppId $idA) }) { $attached = Get-AttachedEntry -ProcessId $m.Id -AppId $idA; Send-Key -Vk $vks['home'] }
    }
    if ($null -eq $attached) { Problem "${label}: tile A is not attached (the process lasted: $(-not $m.HasExited))"; if (-not $m.HasExited) { [void]$m.WaitForExit(60000) }; return }
    $rootA = [int]$attached.data.rootPid
    $tone = Start-Tone -Name $ToneName -RootPid $rootA
    $held = Wait-For -Seconds 12 -Condition { $r = Get-LastRule -Entries @(Get-RunEntries -ProcessId $m.Id) -RootPid $rootA; $null -ne $r -and [bool]$r.data.muted }
    $mutedBefore = @(Wait-ToneState -Roots @($rootA) -Expect (New-ToneExpect -Muted @($tone)) -Seconds 8 -Label "$label before the crash")
    [void](Wait-For -Seconds 8 -Condition { $j = Read-MuteJournal; $null -ne $j -and @($j | Where-Object { [int]$_.pid -eq $tone.Pid }).Count -eq 1 })
    Add-Problems (Get-CrashPreconditionProblems -RuleHeld $held -MixerProblems $mutedBefore -Label $label -RootPid $rootA)
    if (-not $m.WaitForExit(60000)) { Stop-Process -Id $m.Id -Force -ErrorAction SilentlyContinue; Problem "${label}: MediaStation did not end within 60 s of the start with the switch ${Mode}:${CrashDelaySeconds}"; return }
    Start-Sleep -Milliseconds 500
    $entries = @(Get-RunEntries -ProcessId $m.Id)
    Add-Problems (Get-LastChanceProblems -Entries $entries -Mode $Mode -ExitCode $m.ExitCode -Label $label)
    Add-Problems (Wait-ToneState -Roots @() -Expect (New-ToneExpect -Unmuted @($tone)) -Seconds 3 -Label "$label after the crash")
    Save-Journal -Name "$label-after-crash"
    $journal = Read-MuteJournal
    if ($null -eq $journal) { Problem "${label}: no audio-muted.json after the crash" }
    else { Add-Problems (Get-JournalContentProblems -Entries @($journal) -Expected @() -Label "$label journal after the crash") }
    $allowed = $allowedWarnings + @('debugCrashScheduled', 'dispatcherUnhandledException', 'unhandledException')
    Add-Problems (Get-UnexpectedLogProblems -Entries $entries -Allowed $allowed)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "crash$label"; mode = $Mode; exitCode = $m.ExitCode; tone = $tone.Pid; ruleHeld = $held })
}

# --- The run. ---

$idA = 'audio-crash-a'
$idB = 'audio-crash-b'
$CrashDelaySeconds = 30
$tileA = $null
$tileB = $null
$moonlightId = 'moonlight-audio-check'
$clientNames = @('Moonlight', 'sdl-app-standin')
$logsBefore = @(Get-ChildItem -Path $env:TEMP -Filter 'Moonlight-*.log' | ForEach-Object Name)
$switchTotal = 0
$newBgTimes = New-Object System.Collections.Generic.List[int]
$toneIndex = 0
$newFgTimes = New-Object System.Collections.Generic.List[int]
$ownSeen = @{ web = 0; moonlight = 0 }
$clientLines = @()
$netflixReason = ''
$moonlightReason = ''
$useMoonlightStandIn = $false
$netflixNotApplicable = ''
$tonePassNotApplicable = ''
$passes = @()
$passIndex = 0
$taskRegistered = $false

Add-StepBegin -Id 'install'
$installAt = $problems.Count
try {
    [void](New-Item -ItemType Directory -Path $tmp -Force)

    # The tools are built into the folder of this run, before anything of the product is installed.
    foreach ($build in @(@{ Project = 'audio-probe\audio-probe.csproj'; Out = $probeDir }, @{ Project = 'sdl-app-standin\sdl-app-standin.csproj'; Out = $standInDir })) {
        $project = Join-Path $PSScriptRoot $build.Project
        Note "building $project -> $($build.Out)"
        $buildOutput = @(& dotnet build $project -c Release -o $build.Out 2>&1 | ForEach-Object { [string]$_ })
        if ($LASTEXITCODE -ne 0) {
            $buildOutput | Select-Object -Last 15 | ForEach-Object { Write-Host $_ }
            Stop-CouldNotRun "$($build.Project) did not build."
        }
    }
    if (-not (Test-Path -LiteralPath $probeExe) -or -not (Test-Path -LiteralPath $standInExe)) { Stop-CouldNotRun 'the built tools are missing.' }

    $initialMixer = Get-Mixer -Roots @()
    if ($initialMixer.defaultRenderDevice -ne $true) { Stop-CouldNotRun 'no default audio render device' }

    # The reader must follow a write before any reading of it is trusted (ticket 10.11: a mistyped COM interface id made every session read as unmuted, so the first
    # live run reported 61 problems about a product that muted correctly). The tool mutes its own tone child by the flag the product writes and reads it back.
    $probeReaderText = (& $probeExe selftest | Out-String)
    $probeReaderReason = Get-ProbeReaderProblem -Text $probeReaderText
    if ($probeReaderReason) { Stop-CouldNotRun "the mixer reader does not follow a write: $probeReaderReason" }
    Note "audio-probe selftest ok: $(@(($probeReaderText | ConvertFrom-Json).steps) -join ' | ')"

    # --- The install of the check: package, then install.ps1 into a data root of its own (as tools/check-supervise.ps1 does). The task is registered by the installer and never started. ---
    $pkgDir = Join-Path $tmp 'pkg'
    $pkg = Invoke-ToolScript (Join-Path $PSScriptRoot 'package.ps1') @('-Version', $version, '-OutDir', $pkgDir)
    [System.IO.File]::WriteAllLines((Join-Path $ShotsDir 'package-output.txt'), [string[]]$pkg.Output, (New-Object System.Text.UTF8Encoding $false))
    $zip = Join-Path $pkgDir "MediaStation-$version-win-x64.zip"
    if ($pkg.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $zip)) { Stop-CouldNotRun "package.ps1 exit $($pkg.ExitCode), zip at $zip" }
    $install = Invoke-ToolScript (Join-Path $PSScriptRoot 'install.ps1') @('-Package', $zip, '-InstallRoot', $installRoot, '-DataRoot', $dataRoot, '-TaskName', $taskName)
    [System.IO.File]::WriteAllLines((Join-Path $ShotsDir 'install-output.txt'), [string[]]$install.Output, (New-Object System.Text.UTF8Encoding $false))
    $taskRegistered = $null -ne (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue)
    if ($install.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $exePath -PathType Leaf)) { Stop-CouldNotRun "install.ps1 exit $($install.ExitCode), exe at $exePath" }
    Add-Problems (Get-InstallJsonProblems -Path (Join-Path $installRoot 'install.json') -DataRoot $dataRoot -TaskName $taskName)
    if (-not (Test-Path -LiteralPath (Join-Path $versionDir 'page\runtime.js'))) { Stop-CouldNotRun 'the install has no page\runtime.js' }
    if (-not (Test-Path -LiteralPath (Join-Path $versionDir 'page\drivers\netflix\manifest.json'))) { Stop-CouldNotRun 'the install has no manifest of the netflix driver' }
    $toneDriverDir = Join-Path $versionDir 'page\drivers\audio-tone-sample'
    [void](New-Item -ItemType Directory -Path $toneDriverDir -Force)
    Copy-Item -LiteralPath $sampleManifest -Destination (Join-Path $toneDriverDir 'manifest.json') -Force
    Note "install $versionDir, data root $dataRoot, task $taskName"

    # The first config (the samples) gives input.json, from which the keys of the run come.
    Write-RunConfig -Tiles @()
    $inputConfig = Get-Content -LiteralPath $inputPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $vks = @{}
    foreach ($kind in 'left', 'right', 'ok', 'home') {
        $vks[$kind] = Get-KeyCode -Kind $kind
        if ($null -eq $vks[$kind]) { Stop-CouldNotRun "input.json has no key for $kind" }
    }

    # --- The sides of the run (not in -CrashRecovery: it needs neither Netflix nor Moonlight). ---
    if (-not $CrashRecovery) {
        $realApps = @()
        if (Test-Path -LiteralPath $userAppsPath) { try { $realApps = @((Get-Content -LiteralPath $userAppsPath -Raw -Encoding UTF8 | ConvertFrom-Json).apps | Where-Object { $_.type -eq 'moonlight' }) } catch { $realApps = @() } }
        if ([string]::IsNullOrWhiteSpace($MoonlightHost) -and $realApps.Count -gt 0) { $MoonlightHost = [string]$realApps[0].host }
        if ([string]::IsNullOrWhiteSpace($MoonlightApp)) { $MoonlightApp = if ($realApps.Count -gt 0 -and [string]$realApps[0].host -eq $MoonlightHost) { [string]$realApps[0].app } else { '' } }
        if ([string]::IsNullOrWhiteSpace($MoonlightApp)) { $MoonlightApp = 'Desktop' }
        $MoonlightExe = Get-MoonlightClientPath -ConfigDir $userConfigDir
        if ($MoonlightStandIn) { $moonlightReason = 'stand-in requested' }
        elseif ([string]::IsNullOrWhiteSpace($MoonlightHost)) { $moonlightReason = 'no moonlight entry in the real apps.json and no -MoonlightHost' }
        elseif (-not (Test-Path -LiteralPath $MoonlightExe)) { $moonlightReason = 'Moonlight.exe not found' }
        elseif (-not (Test-TcpPort -HostName $MoonlightHost -Port $SunshinePort)) { $moonlightReason = "the stream host does not answer on port $SunshinePort" }
        $useMoonlightStandIn = $moonlightReason.Length -gt 0
        if ($useMoonlightStandIn) { $MoonlightHost = $StandInHost }
        if ($NetflixStandIn) { $netflixReason = 'stand-in requested' }
        elseif (-not (Test-Path -LiteralPath $sourceProfile)) { $netflixReason = 'no profiles\netflix to copy' }
        elseif (@(Get-BrowserProcesses | Where-Object { Test-UsesProfile -CommandLine $_.CommandLine -Dir $sourceProfile }).Count -gt 0) { Stop-CouldNotRun "$sourceProfile is in use; close its browser and retry" -StepReason 'busy' }
        $netflixNotApplicable = $netflixReason
        $passes = @(if ($netflixReason.Length -eq 0) { 'netflix' } else { 'tone' })
    }
    $machine = [ordered]@{ computer = $env:COMPUTERNAME; board = $board.Product; model = $system.Model
        moonlight = $(if ($CrashRecovery) { 'not used' } elseif ($useMoonlightStandIn) { 'stand-in' } else { 'real client' }); netflix = $(if ($CrashRecovery) { 'not used' } elseif ($netflixReason.Length -eq 0) { 'real' } else { 'stand-in' }); cycles = $Cycles; crashRecovery = [bool]$CrashRecovery; version = $version; task = $taskName; tmp = $tmp }
    Note ('machine ' + ($machine | ConvertTo-Json -Compress))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'machine'; machine = $machine; moonlightReason = $moonlightReason; netflixReason = $netflixReason; configHash = $configHashBefore; programsFolderExisted = $programsFolderExisted; userFoldersAbsent = @($userFoldersAbsent) })
    Save-StepResult -Id 'install' -Since $installAt

    if ($CrashRecovery) {
        $standInA = Join-Path $tmp 'standin-a'
        $standInB = Join-Path $tmp 'standin-b'
        foreach ($copy in @($standInA, $standInB)) { Copy-Item -LiteralPath $standInDir -Destination $copy -Recurse -Force }
        $tileA = [ordered]@{ type = 'native'; id = $idA; category = 'video'; title = 'Audio crash A'; icon = 'netflix.png'; exe = (Join-Path $standInA 'sdl-app-standin.exe'); args = @() }
        $tileB = [ordered]@{ type = 'native'; id = $idB; category = 'video'; title = 'Audio crash B'; icon = 'return.png'; exe = (Join-Path $standInB 'sdl-app-standin.exe'); args = @() }
        Add-StepBegin -Id 'K'
        $crashAtK = $problems.Count
        Invoke-CrashRunK
        Save-StepResult -Id 'K' -Since $crashAtK
        Add-StepBegin -Id 'D'
        $crashAtD = $problems.Count
        Invoke-CrashRunLastChance -Mode 'dispatcher' -ToneName 'tone-d'
        Save-StepResult -Id 'D' -Since $crashAtD
        Add-StepBegin -Id 'T'
        $crashAtT = $problems.Count
        Invoke-CrashRunLastChance -Mode 'thread' -ToneName 'tone-t'
        Save-StepResult -Id 'T' -Since $crashAtT
    }

    $passIndex = 0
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
        try {
            Start-StepPart -Id 'start'
            Remove-TestProfile
            if ($passKind -eq 'netflix') { Note 'copying profiles\netflix'; [void](New-Item -ItemType Directory -Path $profilesRoot -Force); Copy-NetflixProfile -Source $sourceProfile -Destination $profileDir }
            if ($useMoonlightStandIn) {
                # moonlightExe points at the stand-in, every other setting of the user's file stays (in the file of the check).
                Write-RunConfig -Tiles $tiles -MoonlightExeOverride $standInExe
                if (Test-Path -LiteralPath $standInEvents) { Remove-Item -LiteralPath $standInEvents -Force }
                # Its own exe name, so the mute Windows remembers for the stand-in's tone is not that of the probe or of the spawned tones.
                $standInToneExe = Join-Path $probeDir 'standin-tone.exe'
                Copy-Item -LiteralPath $probeExe -Destination $standInToneExe -Force
                $env:SDL_APP_STANDIN_TONE = $standInToneExe
            }
            else { Write-RunConfig -Tiles $tiles }
            Remove-Item Env:\MEDIASTATION_DEV_HARNESS -ErrorAction SilentlyContinue
            Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue

            Start-Run -Exe $exePath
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
            Complete-StepPart -Id 'start'

            for ($cycle = 1; $cycle -le $Cycles; $cycle++) {
                Start-StepPart -Id 'home'
                Invoke-Switch -From $webId -To 'home' -State 'home' -AllowedApps @($webId, $moonlightId) -Action {
                    Note "cycle ${cycle}: Home over the web app"
                    Send-Key -Vk $vks['home']
                }
                Complete-StepPart -Id 'home'
                Start-StepPart -Id 'moonlight'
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
                Complete-StepPart -Id 'moonlight'
                Start-StepPart -Id 'home'
                Invoke-Switch -From $moonlightId -To 'home' -State 'home' -AllowedApps @($webId, $moonlightId) -Action {
                    Note "cycle ${cycle}: Home over Moonlight"
                    Send-Key -Vk $vks['home']
                }
                Complete-StepPart -Id 'home'
                Start-StepPart -Id 'web'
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
                Complete-StepPart -Id 'web'
            }

            Start-StepPart -Id 'end'
            Add-Problems (Get-SwitchCountProblems -Count $switchTotal -Min $MinSwitches)
        }
        catch {
            if ($script:notApplicable.Length -gt 0) {
                Note "pass $passIndex is not applicable: $($script:notApplicable)"
                if ($passKind -eq 'netflix') { $netflixNotApplicable = $script:notApplicable } else { $tonePassNotApplicable = $script:notApplicable }
                # The part this pass stopped in does not end here (the next pass repeats it), but a problem it already had counts (a problem in an aborted or stand-in pass counts too).
                if ($stepRecord.Open.Length -gt 0) { Add-StepFailure -Id $stepRecord.Open -Since $stepRecord.At }
            }
            else {
                Problem "run aborted: $($_.Exception.Message)"
                Add-StepFailure -Id $stepRecord.Open
            }
        }
        finally {
            Invoke-RunCleanup -Actions @(
                {
                    if ($stepRecord.Open -cne 'end') { Start-StepPart -Id 'end' }
                },
                {
                    Remove-Item Env:\SDL_APP_STANDIN_TONE -ErrorAction SilentlyContinue
                },
                {
                    $entries = @()
                    if ($null -ne $app) {
                        try { $entries = @(Get-RunEntries -ProcessId $app.Id) } catch { }
                        if ($passKind -eq 'netflix' -and $null -ne $watchStart -and $webWindow -ne [IntPtr]::Zero -and $native::IsWindow($webWindow)) { Restore-NetflixPosition -Start $watchStart }
                        $roots = [int[]]@(@($script:treeRoots['web'], $script:treeRoots['moonlight']) | Where-Object { $_ -gt 0 })
                        # DW-318 (review of 10.11): the reading after the close judges only the sessions that exist then. Before the close each tree has a session, or a row says that it has none.
                        if ($roots.Count -gt 0 -and -not $app.HasExited) {
                            try {
                                $beforeClose = Get-Mixer -Roots $roots
                                $trees = @{}
                                if ([int]$script:treeRoots['web'] -gt 0) { $trees[$webId] = [int]$script:treeRoots['web'] }
                                if ([int]$script:treeRoots['moonlight'] -gt 0) { $trees[$moonlightId] = [int]$script:treeRoots['moonlight'] }
                                foreach ($name in @($trees.Keys | Sort-Object)) {
                                    Note ('close: before CloseMainWindow {0} (rootPid {1}) has {2} session(s)' -f $name, $trees[$name], @($beforeClose.sessions | Where-Object { $null -ne $_.root -and [int]$_.root -eq [int]$trees[$name] -and [string]$_.state -ne 'expired' }).Count)
                                }
                                foreach ($line in (Get-CloseCoverageLines -Sessions @($beforeClose.sessions) -Trees $trees)) { Note $line }
                            }
                            catch { Problem "close: the mixer could not be read before the close: $($_.Exception.Message)" }
                        }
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
                },
                {
                    # The test profile of the pass, whose removal can throw.
                    try { Remove-TestProfile } catch { Problem "cleanup: the test profile could not be removed: $($_.Exception.Message)" }
                },
                {
                    if (-not $useMoonlightStandIn) {
                        Start-Sleep -Seconds 1
                        $clientLog = Get-ChildItem -Path $env:TEMP -Filter 'Moonlight-*.log' | Where-Object { $logsBefore -notcontains $_.Name } | Sort-Object LastWriteTime | Select-Object -Last 1
                        if ($null -ne $clientLog) { $script:clientLines = @(Get-Content -LiteralPath $clientLog.FullName) }
                    }
                },
                {
                    Complete-StepPart -Id 'end'
                }
            )
        }

        # A pass that went to the Netflix stand-in is followed by the pass with the tone page; the Moonlight side stays as chosen.
        if ($passKind -eq 'netflix' -and $script:notApplicable.Length -gt 0) { $passes += 'tone' }
    }

    # What each side was heard through: the trees had sessions of their own (not the tone processes of this check) at least once, or the reason they did not.
    if (-not $CrashRecovery) {
        Start-StepPart -Id 'end'
        foreach ($side in @(@{ Kind = 'web'; Site = $(if ($netflixNotApplicable.Length -eq 0) { 'Netflix' } else { 'tone page' }); StandIn = ($netflixNotApplicable.Length -gt 0) }, @{ Kind = 'moonlight'; Site = 'Moonlight'; StandIn = $useMoonlightStandIn })) {
            $reason = Get-OwnSessionReason -Site $side.Site -OwnSeen $ownSeen[$side.Kind] -ClientLogLines $clientLines -StandIn ([bool]$side.StandIn)
            if ($reason.Length -gt 0) { Note "info: $reason" }
        }
        if ($useMoonlightStandIn) { Add-Problems (Get-StandInToneProblems -Events @(Read-StandInEvents -Path $standInEvents)) }
        Complete-StepPart -Id 'end'
        # The result of each part of the switches, from all the passes: a problem in any pass is FAIL, a side on a stand-in the call asked for is NOT-APPLICABLE, the text of
        # another side goes through Get-StopReason (ticket 6.2). A part that never ended has no result: Write-RunSteps prints it.
        foreach ($id in @('start', 'home', 'moonlight', 'web', 'end')) {
            $partResult = Get-PassStepResult -Failed:($stepsFailed.Contains($id)) -Done:($stepsDone.Contains($id)) -Netflix $netflixNotApplicable -Moonlight $moonlightReason -WebOnly:($id -ceq 'start') -NetflixRequested:$NetflixStandIn -MoonlightRequested:$MoonlightStandIn
            if ($null -ne $partResult) {
                Save-StepResult -Id $id -Result $partResult.Result -Reason $partResult.Reason
            }
        }
    }
}
catch {
    if ($script:couldNotRun.Length -eq 0) { Problem "run aborted: $($_.Exception.Message)" }
    else { Save-StepResult -Id 'install' -Since $installAt -Result $(if ((Get-StepReasonResult -Reason $script:couldNotRunStep).Length -gt 0) { Get-StepReasonResult -Reason $script:couldNotRunStep } else { 'FAIL' }) -Reason $(if ((Get-StepReasonResult -Reason $script:couldNotRunStep).Length -gt 0) { $script:couldNotRunStep } else { '' }) }
}
finally {
    Add-StepBegin -Id 'isolation'
    $isolationAt = $problems.Count
    $cleanupState = @{ CheckPids = @() }
    Invoke-RunCleanup -Actions @(
        {
            # --- Clean up: only what this run created, then the proof that nothing of the user's changed. ---
            foreach ($tone in @($script:tones.ToArray())) {
                # Unmuted before it is killed, so no muted entry of its exe path is left in the mixer's memory.
                try { [void](& $tone.Exe set-mute --pid $tone.Pid --mute false 2>&1 | Out-String) } catch { }
            }
        },
        {
            if ($null -ne (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue)) {
                try { Unregister-ScheduledTask -TaskName $taskName -Confirm:$false } catch { Problem "cleanup: could not remove the test task: $($_.Exception.Message)" }
            }
        },
        {
            if (-not (Stop-ProcessesUnder -Folder $tmp)) { Problem 'cleanup: processes of the temporary folder are still running' }
        },
        {
            $cleanupState.CheckPids = @(Get-StartPids -LogsDir $checkLogsDir)
        },
        {
            try { if (Test-Path -LiteralPath $checkLogsDir) { Copy-Item -LiteralPath $checkLogsDir -Destination (Join-Path $ShotsDir 'check-data-logs') -Recurse -Force } } catch { Note "the log of the check could not be copied: $($_.Exception.Message)" }
        },
        {
            try { if (Test-Path -LiteralPath $journalPath) { Copy-Item -LiteralPath $journalPath -Destination (Join-Path $ShotsDir 'journal-final.json') -Force } } catch { Note "the journal could not be copied: $($_.Exception.Message)" }
        },
        {
            for ($try = 0; $try -lt 10 -and (Test-Path -LiteralPath $tmp); $try++) {
                try { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction Stop } catch { Start-Sleep -Seconds 1 }
            }
        },
        {
            if (Test-Path -LiteralPath $tmp) {
                # With the Netflix pass it holds a copy of the Netflix profile of the user (sign-in cookies): say so loudly, so that the folder is deleted by hand.
                Problem "cleanup: the temporary folder $tmp could not be removed; it may hold a copy of the Netflix profile (sign-in data): delete it"
            }
        },
        {
            if ($null -ne (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue)) { Problem 'cleanup: the test task is still registered' }
        },
        {
            # Isolation: the log, the folders and the config of the user are as before.
            try { Add-Problems (Get-UserLogStartProblems -LogsDir $LogsDir -Since $notBefore -Pids (@($cleanupState.CheckPids) + @($runIds.ToArray()))) }
            catch { Problem "cleanup: the log of the user could not be read after the run: $($_.Exception.Message)" }
        },
        {
            foreach ($name in $userFoldersAbsent) { if (Test-Path -LiteralPath (Join-Path $userDataRoot $name)) { Problem "cleanup: $name\ appeared in the data of the user" } }
        },
        {
            try { if ((Get-FolderHash -Folder $userConfigDir) -cne $configHashBefore) { Problem 'cleanup: the files of the config folder of the user changed during the run' } }
            catch { Problem "cleanup: the config folder of the user could not be hashed after the run: $($_.Exception.Message)" }
        },
        {
            if (-not $programsFolderExisted -and (Test-Path -LiteralPath (Join-Path $localApp 'Programs\MediaStation'))) { Problem 'cleanup: Programs\MediaStation was created' }
        }
    )
    Save-StepResult -Id 'isolation' -Since $isolationAt
}

$bgText = if ($newBgTimes.Count -gt 0) { 'min {0} max {1}' -f ($newBgTimes | Measure-Object -Minimum).Minimum, ($newBgTimes | Measure-Object -Maximum).Maximum } else { 'none' }
$fgText = if ($newFgTimes.Count -gt 0) { 'min {0} max {1}' -f ($newFgTimes | Measure-Object -Minimum).Minimum, ($newFgTimes | Measure-Object -Maximum).Maximum } else { 'none' }
Note ("summary: switches={0} newBg(ms, from appearing to the state) {1} newFg {2}" -f $switchTotal, $bgText, $fgText)
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary'; switches = $switchTotal; newBgMs = @($newBgTimes); newFgMs = @($newFgTimes); netflixReason = $netflixNotApplicable; moonlightReason = $moonlightReason; crashRecovery = [bool]$CrashRecovery })

Write-RunSteps -Results $stepResults -Reasons $stepReasons -Begun $stepsBegun -NotApplicable $stepsNotApplicable -Reason $script:couldNotRunStep -Ledger $stepLedger
if ($script:couldNotRun.Length -gt 0 -and $problems.Count -eq 0) { Write-Host "VERDICT could not run: $($script:couldNotRun)"; exit 2 }
if ($tonePassNotApplicable.Length -gt 0 -and $problems.Count -eq 0) { Write-Host "VERDICT could not run: the tone page pass is not applicable: $tonePassNotApplicable"; exit 2 }
$counted = @(Get-VerdictProblems -Problems @($problems))
foreach ($text in $counted) { Write-Host "FAIL: $text" }
$verdict = Get-Verdict -ProblemCount $counted.Count -NotApplicable $(if ($CrashRecovery) { '' } else { Get-NotApplicableText -Netflix $netflixNotApplicable -Moonlight $moonlightReason })
Note "$($verdict.Line); evidence in $ShotsDir"
Write-Host $verdict.Line
exit $verdict.Code
