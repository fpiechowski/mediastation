<#
.SYNOPSIS
    Self-test of step 14 of tools/check-netflix-dpad.ps1 (story 7.34, entry 34): the PowerShell flow of
    tools/check-netflix-dpad/steps-14-watch-keys.ps1 around the guard of the player's buttons, without Netflix.

.DESCRIPTION
    Defines minimal stubs for everything step 14 calls (Enter-Step, Note, Problem, Add-Jsonl, Invoke-PageEvaluate,
    Get-WatchProbe, Get-Count, Get-RunEntries, the key injection, the navigation helpers, Wait-For, Test-TimeGrows,
    Test-Near) over a small simulated player, sets the expression variables to tokens the stub of Invoke-PageEvaluate
    knows, and dot-sources the step file once per case. The simulated player: OK on a playing video sends `Space` and
    pauses, OK on a paused one plays without a key, the side arrows send their key and seek by a fixed number of seconds
    per case, up does nothing, down shows the control bar with the ring on play/pause (ticket 13.6), right and left move the
    ring along its row of six buttons without a key and without a wrap, OK on the audio and subtitle button opens the panel
    with one inset ring on the subtitle selection, the arrows walk the ring in the open panel without a key (down off the
    selection, up back, left to the audio selection, right back to the subtitle selection), Back closes the panel and puts the
    ring on its button (ticket 12.9, W5), Back on the bar hides it, the idle controls read as hidden, and every
    trusted key adds one `keydown`. While a skip button is shown, the guard
    stops the click of OK and the player does nothing. Time does not pass on its own, so the bounds over the time
    passed hold. One case per row of the I/O matrix of the plan and more:

      no-prompt         a progress-card in the middle of an episode: no problem, `watchKeysRan` true, g and h run, the way
                        back ends with a `watch-keys-dom` record.
      prompt-at-start   the guard sees `player-skip-intro` already at part a, with a ring on it: no problem, one
                        `watch-keys-not-applicable` record (at, uia, t, t0), `watchKeysRan` false, the reason names the
                        uia, `msKeydown` zeroed, /browse opened once, g and h not run.
      prompt-midway     S3 run 2: the paused left seeks back into the intro, the button shows and that press sends no
                        trusted key: its problems do not count, not applicable from there, the arrows bring t back
                        within 10 s of t0 and a `watch-keys-dom` record ends that way back.
      ring-no-prompt    a ring on a button outside `PROMPTS` after up (an overlay, R18): the problem
                        `watch-keys-up: 1 rings` is still raised and the step runs to its end.
      new-document      a press drops the guard as a new document would: the next read puts it in again, and a later
                        press that shows the button ends the step as not applicable at that press; one
                        `watch-keys-guard-reinstalled` record names the read.
      next-episode      the next-episode button shows: no way back (`returnPresses` and `returnOffset` null, the record
                        says why in `returnSkipped`, `exitOffset` says where the player was left), no key after it,
                        /browse opened once.
      other-exception   a failure that is not the guard's marker leaves the step as it was thrown.
      bar-not-shown     down shows no bar: the problem names the missing ring and the step stops there, with no OK and no
                        Back; the way back with the ring gone, /browse opened once, g and h not run.
      bar-ring-stuck    right leaves the ring where it is: the problem names it and the step stops before any OK and Back.
      bar-ring-stays    the second Back leaves the ring on the bar: the problem names it and the step stops before the OK of d.
      panel-back-no-ring  the panel closes on Back but the ring is not on its button: the step stops before the second Back.
      next-click-stopped  the guard stopped a click on `control-next`: a problem after each Back.
      panel-not-opened  OK on the audio and subtitle button opens nothing: the problem names the missing panel and the step stops
                        there, with no Back (it would leave the player) and no key of d to f. Nothing is thrown (DW-179):
                        one `watch-keys-stopped` record, the way back with the panel closed, /browse opened once with
                        `keydown` 0, g and h not run.
      panel-stays-open  Back answers but the panel stays: the problem names it and the step stops before the OK of d, so
                        no OK goes into the panel, and no arrow of a way back either (`returnSkipped`, `exitOffset`); the
                        rest as in panel-not-opened.
      panel-ring-off    the inset ring opens on an audio item: the problems name the ring and the walk's first move, the
                        step runs on.
      panel-click-stopped  the guard stopped a click on a panel item: exactly that one problem.
      panel-guard-unreadable  the guard is gone when its state is read after Back: exactly the problem that it could not be read.
      panel-closed-in-walk  the panel closes during the walk: the problem names it and the step stops with no Back and no
                        OK after it; the rest as in panel-not-opened.
      panel-selected-last  the subtitle selection is the last of its column: the walk goes up and back down, no problem.
      controls-in-dom   the idle controls never leave the DOM: `controlsHidden` false in the record, no problem.

    Every case that leaves the player checks that `keydown` is 0 when /browse opens, because Open-Address reads the
    silence of the page first. Nothing is started: no app, no browser, no log. Exit code 0 only when every case passes, else 1.

.PARAMETER BreakCase
    Test only: the name of a case whose result is turned wrong, to prove that a failing case gives exit code 1.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-watch-keys-prompt.ps1
#>
param([string]$BreakCase = '')

$ErrorActionPreference = 'Stop'
$stepPath = Join-Path $PSScriptRoot 'check-netflix-dpad\steps-14-watch-keys.ps1'
# The functions of the bar and the panel ($stepPath calls them), dot-sourced first as the check does.
$panelPath = Join-Path $PSScriptRoot 'check-netflix-dpad\steps-14-watch-panel.ps1'
$failures = 0

function Report {
    param([string]$Name, [bool]$Ok, [string]$Detail = '')
    if ($Name -ceq $BreakCase) { $Ok = -not $Ok; $Detail = "-BreakCase $BreakCase" }
    if ($Ok) { Write-Host ('PASS {0}' -f $Name) }
    else { $script:failures++; Write-Host ('FAIL {0}: {1}' -f $Name, $Detail) }
}

# --- The simulated page and app. ---
$WatchProbeExpression = 'PROBE'
$WatchDomExpression = 'DOM'
$WatchPromptGuardExpression = 'GUARD-INSTALL'
$WatchPromptStateExpression = 'GUARD-STATE'
$vks = @{ left = 0x25; up = 0x26; right = 0x27; down = 0x28; ok = 0x0D; back = 0xA6 }
$kindOf = @{}
foreach ($pair in $vks.GetEnumerator()) { $kindOf[[int]$pair.Value] = $pair.Key }
# The row of the bar with a ring, in the order of W10 (ticket 13.6): the fifth place (index 4) is the audio and subtitle button, the sixth speed.
$SimRow = 'control-play-pause-play', 'control-volume-high', 'control-next', 'control-episodes', 'control-audio-subtitle', 'control-speed'
$app = [pscustomobject]@{ Id = 4242 }
$window = [IntPtr]::Zero

function New-Sim {
    param([double]$T = 3268, [double]$RightSkip = 8, [double]$LeftSkip = -15)
    return @{
        t = $T; paused = $false; rings = 0; keydown = 0; rightSkip = $RightSkip; leftSkip = $LeftSkip
        prompt = $null; guard = $false; installs = 0; seenAt = $null; seenT = $null; stopped = 0
        dispatched = New-Object System.Collections.Generic.List[string]
        actions = New-Object System.Collections.Generic.List[string]
        rejected = 0; screens = 0; presses = @{}; keydownZeroed = 0; keydownAtBrowse = -1; browse = New-Object System.Collections.Generic.List[string]
        problems = New-Object System.Collections.Generic.List[string]
        records = New-Object System.Collections.Generic.List[object]
        # { param($Sim, $Kind, $N) } before the player handles a press; `$Sim.skip = $true` keeps the player out of it.
        onKey = $null; skip = $false; throwOn = ''
        # The audio and subtitle panel (ticket 12.9): `opens` and `closes` say what down and Back do, `ringColumn` where the ring lands.
        panel = $false; insetRings = 0; panelRing = $null; opens = $true; closes = $true; ringColumn = 'subtitle'; panelOk = 0; afterBack = -1; panelStopped = 0
        # `selectedLast`: the subtitle selection is the last item of its column; `controlsInDom`: the idle controls never leave the DOM.
        selectedLast = $false; controlsInDom = $false
        # The control bar (ticket 13.6): `barRing` is the place of the ringed button in $SimRow (or `$null`), `barShows` says whether down
        # shows it, `barStuck` that right and left leave the ring where it is, `hidesBar` that Back on the bar takes the ring away,
        # `ringAfterPanelBack` that Back in the panel puts the ring on its button, `barExpires` that the ring has gone by the time a
        # stopped step looks at it (the driver drops it 6 s after the last key), `barClicks` the OKs that reached another button.
        barRing = $null; barShows = $true; barStuck = $false; hidesBar = $true; ringAfterPanelBack = $true; barExpires = $true; barClicks = 0; nextStopped = 0
        # `probeFailsAfterStop`: Get-WatchProbe throws once a panel stop is thrown, so the step cannot tell the panel state.
        probeFailsAfterStop = $false
        targets = New-Object System.Collections.Generic.List[string]
        backs = New-Object System.Collections.Generic.List[bool]
        evidence = New-Object System.Collections.Generic.List[string]
    }
}

function Show-Prompt {
    # The button shows; the guard notes it at once when it is in place (its 50 ms interval is shorter than any read here).
    param($Sim, [string]$Uia = 'player-skip-intro')
    $Sim.prompt = $Uia
    if ($Sim.guard -and $null -eq $Sim.seenAt) { $Sim.seenAt = 1.0; $Sim.seenT = $Sim.t }
}

function Send-Trusted {
    param($Sim, [string]$Key)
    $Sim.dispatched.Add($Key)
    $Sim.keydown++
}

function Send-SimKey {
    param([string]$Kind)
    $s = $script:sim
    if ($s.throwOn -ceq $Kind) { throw "simulated: the CDP socket closed on $Kind" }
    $s.presses[$Kind] = 1 + [int]$s.presses[$Kind]
    $s.actions.Add($Kind)
    # A ring of an overlay lasts until the next key.
    $s.rings = 0
    $s.skip = $false
    if ($null -ne $s.onKey) { & $s.onKey $s $Kind $s.presses[$Kind] }
    if ($s.skip) { return }
    if ($null -ne $s.prompt -and $Kind -ceq 'ok') { $s.stopped++; return }
    if ($Kind -ceq 'back') {
        $s.backs.Add($true)
        $s.afterBack = $s.actions.Count
        if ($s.panel) {
            # W5: the panel closes and the ring goes to its button on the bar.
            if ($s.closes) { $s.panel = $false; $s.insetRings = 0; $s.panelRing = $null; if ($s.ringAfterPanelBack) { $s.barRing = 4 } }
        }
        elseif ($null -ne $s.barRing -and $s.hidesBar) { $s.barRing = $null }
        return
    }
    # The product would choose a panel item with OK; the step must never get there.
    if ($s.panel -and $Kind -ceq 'ok') { $s.panelOk++; return }
    # The walk in the open panel (W3): the arrows move the inset ring and send no key.
    if ($s.panel) {
        $s.targets.Add('ring')
        $ring = $s.panelRing
        # Up and down step between the selection and its neighbour; down stops at the end of the column (no wrap).
        $toSelection = [pscustomobject]@{ column = $ring.column; selected = $true; last = $s.selectedLast }
        $offSelection = [pscustomobject]@{ column = $ring.column; selected = $false; last = $false }
        switch ($Kind) {
            'down' { if (-not $ring.last) { $s.panelRing = $(if ($ring.selected) { $offSelection } else { $toSelection }) } }
            'up' { $s.panelRing = $(if ($ring.selected) { $offSelection } else { $toSelection }) }
            'left' { $s.panelRing = [pscustomobject]@{ column = 'audio'; selected = $true; last = $false } }
            'right' { $s.panelRing = [pscustomobject]@{ column = 'subtitle'; selected = $true; last = $s.selectedLast } }
        }
        return
    }
    # The ring on the bar (W1, W10): the arrows walk the row without a key and without a wrap, OK is a click on the button.
    if ($null -ne $s.barRing) {
        switch ($Kind) {
            'right' { if ($s.barRing -lt 5 -and -not $s.barStuck) { $s.barRing++; $s.targets.Add('ring') } else { $s.targets.Add('none') } }
            'left' { if ($s.barRing -gt 0 -and -not $s.barStuck) { $s.barRing--; $s.targets.Add('ring') } else { $s.targets.Add('none') } }
            'ok' {
                if ($s.barRing -eq 4) {
                    if ($s.opens) { $s.targets.Add('panel'); $s.barRing = $null; $s.panel = $true; $s.insetRings = 1; $s.panelRing = [pscustomobject]@{ column = $s.ringColumn; selected = $true; last = $s.selectedLast } }
                    else { $s.targets.Add('none') }
                }
                else { $s.barClicks++; $s.targets.Add('player') }
            }
            default { $s.targets.Add('none') }
        }
        return
    }
    switch ($Kind) {
        'ok' { $s.targets.Add('player'); if ($s.paused) { $s.paused = $false } else { Send-Trusted $s 'Space'; $s.paused = $true } }
        'right' { $s.targets.Add('player'); Send-Trusted $s 'ArrowRight'; $s.t += $s.rightSkip }
        'left' { $s.targets.Add('player'); Send-Trusted $s 'ArrowLeft'; $s.t = [math]::Max(0, $s.t + $s.leftSkip) }
        'up' { $s.targets.Add('none') }
        'down' {
            if ($s.barShows) { $s.targets.Add('ring'); $s.barRing = 0 }
            else { $s.targets.Add('none') }
        }
    }
}

# --- Stubs of what step 14 calls. ---
function Start-Sleep {
    # The 4 s the step waits for the bar to hold do not pass here: nothing in the simulated player moves with time.
    param([double]$Seconds = 0, [int]$Milliseconds = 0)
    if ($Seconds -ge 3 -or $Milliseconds -ge 3000) { return }
    Microsoft.PowerShell.Utility\Start-Sleep @PSBoundParameters
}
function Enter-Step { param([string]$Id, [string]$Title) }
function Note { param([string]$Message) }
function Problem { param([string]$Message) $script:sim.problems.Add($Message) }
function Add-Jsonl { param($Record) $script:sim.records.Add($Record) }
function Wait-For {
    param([scriptblock]$Condition, [double]$Seconds = 10, [string]$What = '')
    for ($waitTry = 0; $waitTry -lt 4; $waitTry++) { if (& $Condition) { return $true }; Start-Sleep -Milliseconds 5 }
    return $false
}
function Test-Near { param([double]$Value, [double]$Target, [double]$Tolerance) return [math]::Abs($Value - $Target) -le $Tolerance }
function Test-TimeGrows { param([double]$From, [double]$Seconds = 5) return -not $script:sim.paused }
function Get-WatchProbe {
    $s = $script:sim
    if ($s.probeFailsAfterStop -and $null -ne $script:watchPanel) { throw 'simulated: the probe failed after the stop' }
    # A stopped step waits for the ring of the bar to go (the driver drops it 6 s after the last key): by the next read it has.
    if ($null -ne $script:watchPanel -and $s.barExpires) { $s.barRing = $null }
    $ringUia = if ($null -ne $s.barRing) { $script:SimRow[$s.barRing] } else { $null }
    return [pscustomobject]@{ paused = $s.paused; t = $s.t; readyState = 4; rings = $s.rings + $(if ($null -ne $s.barRing) { 1 } else { 0 }); ringUia = $ringUia; barShown = ($null -ne $s.barRing); insetRings = $s.insetRings; panel = $s.panel; panelRing = $s.panelRing; keydown = $s.keydown }
}
function Invoke-PageEvaluate {
    param([string]$Expression)
    $s = $script:sim
    if ($Expression -like '!!*progress-card*') { return $true }
    if ($Expression -like '*progress-card*searchParams*') { return '81234567' }
    switch -CaseSensitive ($Expression) {
        'GUARD-INSTALL' {
            $s.guard = $true; $s.installs++; $s.seenAt = $null; $s.seenT = $null; $s.stopped = 0
            if ($null -ne $s.prompt) { Show-Prompt $s $s.prompt }
            return $true
        }
        'GUARD-STATE' {
            if (-not $s.guard) { return 'null' }
            return ([ordered]@{ seenAt = $s.seenAt; uia = $(if ($null -eq $s.seenAt) { $null } else { $s.prompt }); t = $s.seenT; stopped = $s.stopped; panelStopped = $s.panelStopped; nextStopped = $s.nextStopped } | ConvertTo-Json -Compress)
        }
        # The idle controls are hidden (none in the DOM), so down takes the wake path of the driver, unless the case keeps them.
        'DOM' { return ([ordered]@{ t = $s.t; paused = $s.paused; prompts = @(); overlay = @(); controls = @(); controlsInDom = $s.controlsInDom; panel = $s.panel; ring = $null } | ConvertTo-Json -Compress) }
        'console.info.msKeydown=0;true' { $s.keydown = 0; $s.keydownZeroed++; return $true }
    }
    if ($Expression -like '*__msBridge*trustedKey*') { $s.rejected++; return $true }
    throw "unexpected expression: $Expression"
}
function Get-Count {
    param($App, [string]$Msg)
    $s = $script:sim
    switch -CaseSensitive ($Msg) {
        'trustedKeyDispatched' { return $s.dispatched.Count }
        'action' { return $s.actions.Count }
        'pageActionDelivered' { return $s.actions.Count }
        'trustedKeyRejected' { return $s.rejected }
        'pageScreen' { return $s.screens }
        'pageActionResult' { return $s.targets.Count }
        'pageBackDelivered' { return $s.backs.Count }
        'pageBackResult' { return $s.backs.Count }
    }
    throw "unexpected count: $Msg"
}
function Get-RunEntries {
    param([int]$ProcessId, [string]$Msg)
    $s = $script:sim
    if ($Msg -ceq 'trustedKeyDispatched') { return @($s.dispatched | ForEach-Object { [pscustomobject]@{ data = [pscustomobject]@{ key = $_ } } }) }
    if ($Msg -ceq 'action') { return @($s.actions | ForEach-Object { [pscustomobject]@{ data = [pscustomobject]@{ kind = $_ } } }) }
    if ($Msg -ceq 'pageActionResult') { return @($s.targets | ForEach-Object { [pscustomobject]@{ data = [pscustomobject]@{ target = $_ } } }) }
    if ($Msg -ceq 'pageBackResult') { return @($s.backs | ForEach-Object { [pscustomobject]@{ data = [pscustomobject]@{ handled = $_ } } }) }
    throw "unexpected entries: $Msg"
}
function Send-Key { param([int]$Vk) Send-SimKey -Kind $kindOf[$Vk] }
function Send-KeyDown { param([int]$Vk) $script:sim.held = $kindOf[$Vk] }
function Send-KeyUp {
    # 8 actions of the held key, each one key; the player merges them into 3 skips, seen in the series after the release.
    param([int]$Vk)
    $s = $script:sim
    for ($i = 0; $i -lt 8; $i++) { $s.actions.Add($kindOf[$Vk]); Send-Trusted $s 'ArrowRight' }
    $s.t += 30
}
function Assert-OneDelivered { param($App, [string]$Key, [int]$Before, [string]$Step) }
function Open-Address { param([string]$Path, [string]$Step) }
function Wait-PageScreen { param($App, [int]$Before, [string]$Name, [string]$Step, [double]$Seconds = 25) }
function Confirm-Recorder { }
function Wait-AppFront { param([IntPtr]$Window, [string]$Step) }
function Save-Evidence { param([string]$Stage, $Window) $script:sim.evidence.Add($Stage) }
function Stop-IfBlocked { }
# The keydown left on the page when /browse opens: Open-Address reads its silence, so it has to be 0 by then.
function Open-BrowseWithCards { param([IntPtr]$Window, [string]$Step) $script:sim.browse.Add($Step); $script:sim.keydownAtBrowse = $script:sim.keydown }

function Invoke-Step {
    # One run of step 14 over $script:sim: what it left behind, and the message of what it threw.
    $thrown = $null
    try { . $panelPath; . $stepPath } catch { $thrown = $_.Exception.Message }
    return [pscustomobject]@{ ran = $watchKeysRan; notApplicable = $watchKeysNotApplicable; stopped = $watchKeysStopped; thrown = $thrown; watchKeys = $watchKeys }
}

function Get-Records { param([string]$Stage) return @($script:sim.records | Where-Object { $_.stage -ceq $Stage }) }

# --- Cases. ---

# Bez przycisku.
$sim = New-Sim
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), rejected $($sim.rejected)"
$panelBack = @(Get-Records 'watch-keys-panel-back')
$why += ", panel back [$(@($panelBack | ForEach-Object { $_.handled }) -join ',')], evidence [$($sim.evidence -join ',')], panel OK $($sim.panelOk), bar clicks $($sim.barClicks), backs $($sim.backs.Count)"
$ok = $null -eq $r.thrown -and $sim.problems.Count -eq 0 -and $r.ran -eq $true -and $null -eq $r.notApplicable -and $sim.rejected -eq 1 -and (Get-Records 'watch-keys-not-applicable').Count -eq 0 -and $sim.keydownZeroed -eq 1 -and $sim.browse.Count -eq 1 -and $sim.keydownAtBrowse -eq 0 -and [math]::Abs($r.watchKeys.returnOffset) -le 10 -and @(Get-Records 'watch-keys-dom' | Where-Object { $_.at -ceq 'watch-keys-held-back' }).Count -eq 1
# Tickets 12.9 and 13.6: down showed the bar, right walked the ring to the audio and subtitle button, OK opened the panel, Back closed it
# and the second Back hid the bar; the screenshots were taken, no OK went into the panel and none to another button of the bar.
$bar = @(Get-Records 'watch-keys-bar')
$barBack = @(Get-Records 'watch-keys-bar-back')
$ok = $ok -and @(Get-Records 'watch-keys-panel-walk').Count -eq 1 -and @(@(Get-Records 'watch-keys-panel-walk')[0].walk).Count -eq 4 -and $bar.Count -eq 1 -and $bar[0].controlsHidden -eq $true -and $panelBack.Count -eq 1 -and @($panelBack[0].handled).Count -eq 1 -and @($panelBack[0].handled)[0] -eq $true -and $sim.evidence -ccontains 'watch-panel' -and $sim.evidence -ccontains 'watch-bar' -and $sim.panelOk -eq 0 -and -not $sim.panel
$ok = $ok -and @(Get-Records 'watch-keys-panel-open').Count -eq 1 -and $barBack.Count -eq 1 -and @($barBack[0].handled)[0] -eq $true -and $sim.backs.Count -eq 2 -and $sim.barClicks -eq 0 -and $null -eq $sim.barRing -and @($sim.actions | Where-Object { $_ -ceq 'ok' }).Count -eq 3
# The bar record holds the row as the step walked it: play/pause, then the ring along the row, back, and on to the button.
$barKeys = @($bar[0].steps | ForEach-Object { "$($_.key):$($_.ringUia)" })
$ok = $ok -and ($barKeys -join ',') -ceq 'down:control-play-pause-play,right:control-volume-high,hold:control-volume-high,left:control-play-pause-play,right:control-volume-high,right:control-next,right:control-episodes,right:control-audio-subtitle' -and ($bar[0].targets -join ',') -ceq 'ring,ring,ring,ring,ring,ring,ring'
Report -Name 'no-prompt' -Ok $ok -Detail $why

# Przycisk przy starcie: the button and a ring on it before any key.
$sim = New-Sim -T 12
Show-Prompt $sim
$sim.rings = 1
$r = Invoke-Step
$na = @(Get-Records 'watch-keys-not-applicable')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), reason '$($r.notApplicable)', records $($na.Count), keys $($sim.actions.Count), rejected $($sim.rejected), browse [$($sim.browse -join ',')]"
$ok = $null -eq $r.thrown -and $sim.problems.Count -eq 0 -and $r.ran -eq $false -and $na.Count -eq 1 -and "$($r.notApplicable)" -like '*player-skip-intro*'
if ($ok) { $ok = $na[0].at -ceq 'watch-keys-a' -and $na[0].uia -ceq 'player-skip-intro' -and [double]$na[0].t -eq 12 -and [double]$na[0].t0 -eq 12 }
$ok = $ok -and $sim.keydownZeroed -eq 1 -and $sim.keydown -eq 0 -and $sim.browse.Count -eq 1 -and $sim.browse[0] -ceq 'watch-keys-end' -and $sim.rejected -eq 0 -and $sim.actions.Count -eq 0
Report -Name 'prompt-at-start' -Ok $ok -Detail $why

# Przycisk w trakcie (S3 run 2): the paused left lands 20 s back, in the intro; the button shows and that press sends no key.
$sim = New-Sim -T 94.1 -LeftSkip -20
$sim.onKey = {
    param($Sim, $Kind, $N)
    if ($Kind -ceq 'left' -and $N -eq 1) { $Sim.t += $Sim.leftSkip; Show-Prompt $Sim; $Sim.skip = $true }
}
$r = Invoke-Step
$na = @(Get-Records 'watch-keys-not-applicable')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), reason '$($r.notApplicable)', records $($na.Count), t $($sim.t)"
$ok = $null -eq $r.thrown -and $sim.problems.Count -eq 0 -and $r.ran -eq $false -and $na.Count -eq 1 -and "$($r.notApplicable)" -like '*player-skip-intro*'
if ($ok) {
    $seenOff = [math]::Abs([double]$na[0].t - 94.1)
    $ok = $na[0].at -ceq 'watch-keys-paused-left' -and [double]$na[0].t0 -eq 94.1 -and $seenOff -gt 10 -and $na[0].returnPresses -ge 1 -and [math]::Abs($sim.t - 94.1) -le 10 -and [math]::Abs($sim.t - 94.1) -lt $seenOff
}
$ok = $ok -and $sim.keydownZeroed -eq 1 -and $sim.browse.Count -eq 1 -and $sim.keydownAtBrowse -eq 0 -and $sim.rejected -eq 0 -and -not $sim.presses.ContainsKey('up')
$ok = $ok -and @(Get-Records 'watch-keys-dom' | Where-Object { $_.at -ceq 'watch-keys-not-applicable-back' }).Count -eq 1
Report -Name 'prompt-midway' -Ok $ok -Detail $why

# Pierscien bez przycisku: an overlay ring after up, no button of `PROMPTS`.
$sim = New-Sim
# Only the up of part c: the second up walks the open panel.
$sim.onKey = { param($Sim, $Kind, $N) if ($Kind -ceq 'up' -and $N -eq 1) { $Sim.rings = 1 } }
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), reason '$($r.notApplicable)'"
Report -Name 'ring-no-prompt' -Ok ($null -eq $r.thrown -and ($sim.problems -join '|') -ceq 'watch-keys-up: 1 rings' -and $r.ran -eq $true -and $null -eq $r.notApplicable -and (Get-Records 'watch-keys-not-applicable').Count -eq 0) -Detail $why

# A new document after the guard went in: the paused right drops it, the next read puts it in again, and the paused left
# shows the button, which the guard put in again sees.
$sim = New-Sim -T 94.1
$sim.onKey = {
    param($Sim, $Kind, $N)
    if ($Kind -ceq 'right' -and $N -eq 1) { $Sim.guard = $false }
    if ($Kind -ceq 'left' -and $N -eq 1) { Show-Prompt $Sim }
}
$r = Invoke-Step
$na = @(Get-Records 'watch-keys-not-applicable')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), installs $($sim.installs), records $($na.Count), at '$(if ($na.Count) { $na[0].at })'"
$ok = $null -eq $r.thrown -and $sim.problems.Count -eq 0 -and $r.ran -eq $false -and $sim.installs -eq 2 -and $na.Count -eq 1
if ($ok) { $ok = $na[0].at -ceq 'watch-keys-paused-left' -and $na[0].uia -ceq 'player-skip-intro' -and $sim.browse.Count -eq 1 -and $sim.keydownZeroed -eq 1 -and $sim.keydownAtBrowse -eq 0 }
$reinstalled = @(Get-Records 'watch-keys-guard-reinstalled')
$ok = $ok -and $reinstalled.Count -eq 1 -and $reinstalled[0].at -ceq 'watch-keys-paused-right'
Report -Name 'new-document' -Ok $ok -Detail $why

# The next-episode button: no way back, because its countdown would start the next episode; the player is left at once.
$sim = New-Sim -T 94.1 -LeftSkip -20
$sim.onKey = {
    param($Sim, $Kind, $N)
    if ($Kind -ceq 'left' -and $N -eq 1) { $Sim.t += $Sim.leftSkip; Show-Prompt $Sim 'next-episode-seamless-button-draining'; $Sim.skip = $true }
}
$r = Invoke-Step
$na = @(Get-Records 'watch-keys-not-applicable')
$keysAfter = $sim.actions.Count
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), records $($na.Count), keys $keysAfter, browse $($sim.browse.Count)"
$ok = $null -eq $r.thrown -and $sim.problems.Count -eq 0 -and $r.ran -eq $false -and $na.Count -eq 1 -and "$($r.notApplicable)" -like '*next-episode-seamless-button-draining*'
if ($ok) { $ok = $na[0].at -ceq 'watch-keys-paused-left' -and $null -eq $na[0].returnPresses -and $null -eq $na[0].returnOffset -and "$($na[0].returnSkipped)".Length -gt 0 -and [double]$na[0].exitOffset -eq -12 }
# ok, right, left: no key after the one that showed the button.
$ok = $ok -and $keysAfter -eq 3 -and $sim.browse.Count -eq 1 -and $sim.browse[0] -ceq 'watch-keys-end' -and $sim.keydownZeroed -eq 1 -and $sim.keydownAtBrowse -eq 0 -and $sim.rejected -eq 0
Report -Name 'next-episode' -Ok $ok -Detail $why

# A failure that is not the marker.
$sim = New-Sim
$sim.throwOn = 'right'
$r = Invoke-Step
$why = "thrown '$($r.thrown)', ran $($r.ran), reason '$($r.notApplicable)', browse $($sim.browse.Count)"
Report -Name 'other-exception' -Ok ($r.thrown -ceq 'simulated: the CDP socket closed on right' -and $r.ran -eq $false -and $null -eq $r.notApplicable -and (Get-Records 'watch-keys-not-applicable').Count -eq 0 -and $sim.browse.Count -eq 0) -Detail $why

# A stop at the panel (DW-179): nothing thrown, the step's own problem raised, one `watch-keys-stopped` record with the place and the
# reason, /browse opened once with `keydown` 0, g and h not run, the run goes on. The caller checks that no Back and no OK followed.
function Test-PanelStop {
    param($Result, [string]$At, [string]$Problem)
    $stopped = @(Get-Records 'watch-keys-stopped')
    $ok = $null -eq $Result.thrown -and $Result.ran -eq $false -and $null -eq $Result.notApplicable -and "$($Result.stopped)" -like "${At}: *" -and @($script:sim.problems | Where-Object { $_ -like $Problem }).Count -eq 1
    $ok = $ok -and $stopped.Count -eq 1 -and $stopped[0].at -ceq $At -and "$($stopped[0].reason)".Length -gt 0 -and (Get-Records 'watch-keys-not-applicable').Count -eq 0
    $ok = $ok -and $script:sim.browse.Count -eq 1 -and $script:sim.browse[0] -ceq 'watch-keys-end' -and $script:sim.keydownZeroed -eq 1 -and $script:sim.keydownAtBrowse -eq 0 -and $script:sim.rejected -eq 0
    return $ok
}

# Down shows no bar (a Netflix that does not wake, or a driver of before 13.6): the step stops there, because Back without a ring is
# `history.back`, and an OK would act on the player.
$sim = New-Sim
$sim.barShows = $false
$r = Invoke-Step
$keysAfterDown = $sim.actions.Count - ($sim.actions.LastIndexOf('down') + 1)
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), Backs $($sim.backs.Count), keys after down $keysAfterDown, browse [$($sim.browse -join ',')], stopped $(@(Get-Records 'watch-keys-stopped').Count)"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-down' -Problem 'watch-keys-down: within 3 s no ring on play/pause*') -and $sim.backs.Count -eq 0 -and $keysAfterDown -eq 0 -and @($sim.actions | Where-Object { $_ -ceq 'ok' }).Count -eq 1
$ok = $ok -and @(Get-Records 'watch-keys-stopped')[0].returnPresses -eq 0 -and @(Get-Records 'watch-keys-bar').Count -eq 1
Report -Name 'bar-not-shown' -Ok $ok -Detail $why

# Right leaves the ring where it is: the step stops, with no OK (it could land on `control-next`) and no Back.
$sim = New-Sim
$sim.barStuck = $true
$r = Invoke-Step
$keysAfterRight = $sim.actions.Count - ($sim.actions.LastIndexOf('right') + 1)
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), Backs $($sim.backs.Count), keys after right $keysAfterRight, bar clicks $($sim.barClicks)"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-bar-right' -Problem 'watch-keys-bar-right: the ring is on * after right from *') -and $sim.backs.Count -eq 0 -and $sim.barClicks -eq 0 -and @($sim.actions | Where-Object { $_ -ceq 'ok' }).Count -eq 1
Report -Name 'bar-ring-stuck' -Ok $ok -Detail $why

# The second Back leaves the ring on the bar: an OK of d would click that control, so the step stops before it.
$sim = New-Sim
$sim.hidesBar = $false
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), Backs $($sim.backs.Count), OKs $(@($sim.actions | Where-Object { $_ -ceq 'ok' }).Count), bar clicks $($sim.barClicks)"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-bar-back' -Problem 'watch-keys-bar-back: within 2 s a ring stays*') -and $sim.backs.Count -eq 2 -and $sim.barClicks -eq 0 -and @($sim.actions | Where-Object { $_ -ceq 'ok' }).Count -eq 2
Report -Name 'bar-ring-stays' -Ok $ok -Detail $why

# Back closes the panel but the ring is not on its button: the second Back would leave the player, so it is not sent.
$sim = New-Sim
$sim.ringAfterPanelBack = $false
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), Backs $($sim.backs.Count)"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-panel-back' -Problem 'watch-keys-panel-back: the panel closed, but the ring is on*') -and $sim.backs.Count -eq 1 -and $sim.barClicks -eq 0 -and @($sim.actions | Where-Object { $_ -ceq 'ok' }).Count -eq 2
Report -Name 'panel-back-no-ring' -Ok $ok -Detail $why

# The guard stopped a click on `control-next`: a problem after each Back, and nothing else.
$sim = New-Sim
$sim.nextStopped = 1
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran)"
$ok = $null -eq $r.thrown -and $r.ran -eq $true -and ($sim.problems -join '|') -ceq 'watch-keys-panel-back: the guard stopped 1 click(s) on control-next|watch-keys-bar-back: the guard stopped 1 click(s) on control-next'
Report -Name 'next-click-stopped' -Ok $ok -Detail $why

# OK on the audio and subtitle button opens nothing: the step stops there, because Back without a panel hides the bar and the next one
# would leave the player.
$sim = New-Sim
$sim.opens = $false
$r = Invoke-Step
$keysAfterOk = $sim.actions.Count - ($sim.actions.LastIndexOf('ok') + 1)
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), Backs $($sim.backs.Count), keys after OK $keysAfterOk, browse [$($sim.browse -join ',')], stopped $(@(Get-Records 'watch-keys-stopped').Count)"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-panel-open' -Problem 'watch-keys-panel-open: within 5 s no open panel*') -and $sim.backs.Count -eq 0 -and $keysAfterOk -eq 0
# With the panel closed the way back runs (here within 10 s already, so no press) and ends with its `watch-keys-dom` record.
$ok = $ok -and @(Get-Records 'watch-keys-stopped')[0].returnPresses -eq 0 -and @(Get-Records 'watch-keys-dom' | Where-Object { $_.at -ceq 'watch-keys-stopped-back' }).Count -eq 1
Report -Name 'panel-not-opened' -Ok $ok -Detail $why

# The panel did not open and the ring of the bar does not go (the driver would drop it 6 s after the last key): no arrow of a way back,
# because it would move the ring instead of seeking.
$sim = New-Sim
$sim.opens = $false
$sim.barExpires = $false
$r = Invoke-Step
$stopped = @(Get-Records 'watch-keys-stopped')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', stopped $($stopped.Count), returnSkipped '$(if ($stopped.Count) { $stopped[0].returnSkipped })', keys $($sim.actions.Count)"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-panel-open' -Problem 'watch-keys-panel-open: within 5 s no open panel*') -and "$($stopped[0].returnSkipped)" -like 'the bar still has the ring*' -and $null -eq $stopped[0].returnPresses -and $sim.barClicks -eq 0 -and $sim.backs.Count -eq 0
Report -Name 'bar-ring-stays-after-stop' -Ok $ok -Detail $why
# Back answers, but the panel stays: no OK may follow, because it would choose an item on the real account, and no arrow of a way
# back either, because in the open panel it would move the ring.
$sim = New-Sim
$sim.closes = $false
$r = Invoke-Step
$stopped = @(Get-Records 'watch-keys-stopped')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), keys after Back $($sim.actions.Count - $sim.afterBack), panel OK $($sim.panelOk), browse [$($sim.browse -join ',')], stopped $($stopped.Count)"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-panel-back' -Problem 'watch-keys-panel-back: within 3 s the panel is still there*')
$ok = $ok -and $sim.afterBack -ge 0 -and $sim.actions.Count -eq $sim.afterBack -and $sim.panelOk -eq 0 -and $sim.backs.Count -eq 1
$ok = $ok -and $null -eq $stopped[0].returnPresses -and "$($stopped[0].returnSkipped)".Length -gt 0 -and $null -ne $stopped[0].exitOffset
# Left within 10 s of t0: the panel's problem alone.
$ok = $ok -and $sim.problems.Count -eq 1 -and [math]::Abs([double]$stopped[0].exitOffset) -le 10
Report -Name 'panel-stays-open' -Ok $ok -Detail $why

# The panel stays open and Back moved the player 20 s on (a problem of its own): no way back, so one more problem names where it
# was left, more than 10 s from t0.
$sim = New-Sim
$sim.closes = $false
$sim.onKey = { param($Sim, $Kind, $N) if ($Kind -ceq 'back') { $Sim.t += 20 } }
$r = Invoke-Step
$stopped = @(Get-Records 'watch-keys-stopped')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', keys after Back $($sim.actions.Count - $sim.afterBack), stopped $($stopped.Count), exitOffset $(if ($stopped.Count) { $stopped[0].exitOffset })"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-panel-back' -Problem 'watch-keys-panel-back: within 3 s the panel is still there*')
$ok = $ok -and $sim.actions.Count -eq $sim.afterBack -and $sim.problems.Count -eq 3 -and @($sim.problems | Where-Object { $_ -like 'watch-keys-panel-back: t went from *' }).Count -eq 1 -and @($sim.problems | Where-Object { $_ -like 'watch-keys-stopped: left * s from t0 with the panel open, so no way back' }).Count -eq 1
$ok = $ok -and $null -eq $stopped[0].returnPresses -and [math]::Abs([double]$stopped[0].exitOffset) -gt 10
Report -Name 'panel-stays-open-far' -Ok $ok -Detail $why

# The probe fails right after the stop: the panel state is unknown, so it counts as open and no arrow goes to the page.
$sim = New-Sim
$sim.closes = $false
$sim.probeFailsAfterStop = $true
$r = Invoke-Step
$stopped = @(Get-Records 'watch-keys-stopped')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', keys after Back $($sim.actions.Count - $sim.afterBack), returnSkipped '$(if ($stopped.Count) { $stopped[0].returnSkipped })'"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-panel-back' -Problem 'watch-keys-panel-back: within 3 s the panel is still there*')
$ok = $ok -and $sim.actions.Count -eq $sim.afterBack -and $sim.problems.Count -eq 1 -and "$($stopped[0].returnSkipped)" -like 'the panel state is unknown*' -and $null -eq $stopped[0].returnPresses -and $null -eq $stopped[0].exitOffset
Report -Name 'panel-state-unknown' -Ok $ok -Detail $why

# The inset ring opens on an audio item instead of the subtitle selection.
$sim = New-Sim
$sim.ringColumn = 'audio'
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran)"
# The walk starts from the wrong ring, so its first move is named too; the step runs on.
$ok = $null -eq $r.thrown -and $r.ran -eq $true -and $sim.problems.Count -ge 1 -and $sim.problems[0] -like 'watch-keys-panel-open: the inset ring is on *audio*expected the selected subtitle item'
$ok = $ok -and @($sim.problems | Where-Object { $_ -like 'watch-keys-panel-down: the inset ring is on *audio*' }).Count -eq 1
Report -Name 'panel-ring-off' -Ok $ok -Detail $why

# The guard stopped a click on a panel item: the account-safety problem, and only it.
$sim = New-Sim
$sim.panelStopped = 1
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran)"
$ok = $null -eq $r.thrown -and $r.ran -eq $true -and ($sim.problems -join '|') -ceq 'watch-keys-panel-back: the guard stopped 1 click(s) on a panel item'
Report -Name 'panel-click-stopped' -Ok $ok -Detail $why

# The guard is gone when its state is read after Back (a new document): not read is a problem, never "0 clicks stopped".
$sim = New-Sim
$sim.onKey = { param($Sim, $Kind, $N) if ($Kind -ceq 'back' -and $N -eq 1) { $Sim.guard = $false } }
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran)"
$ok = $null -eq $r.thrown -and ($sim.problems -join '|') -ceq 'watch-keys-panel-back: the guard state could not be read'
Report -Name 'panel-guard-unreadable' -Ok $ok -Detail $why

# The panel closes during the walk: no Back follows, because it would leave the player.
$sim = New-Sim
$sim.onKey = { param($Sim, $Kind, $N) if ($Kind -ceq 'right' -and $Sim.panel) { $Sim.panel = $false; $Sim.insetRings = 0; $Sim.panelRing = $null; $Sim.skip = $true } }
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), Backs $($sim.backs.Count), OKs $(@($sim.actions | Where-Object { $_ -ceq 'ok' }).Count), browse [$($sim.browse -join ',')]"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-panel-walk' -Problem 'watch-keys-panel-walk: the panel closed during the walk')
# Only the OK of part b and the one on the audio and subtitle button; no Back and no OK of d after the stop.
$ok = $ok -and $sim.backs.Count -eq 0 -and @($sim.actions | Where-Object { $_ -ceq 'ok' }).Count -eq 2 -and $sim.panelOk -eq 0
Report -Name 'panel-closed-in-walk' -Ok $ok -Detail $why

# The account's subtitle selection is the last item of its column: the walk goes up and back down, with no problem.
$sim = New-Sim
$sim.selectedLast = $true
$r = Invoke-Step
$walkKeys = @(@(Get-Records 'watch-keys-panel-walk') | ForEach-Object { $_.walk } | ForEach-Object { $_.key })
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), walk [$($walkKeys -join ',')]"
$ok = $null -eq $r.thrown -and $r.ran -eq $true -and $sim.problems.Count -eq 0 -and ($walkKeys -join ',') -ceq 'up,down,left,right'
Report -Name 'panel-selected-last' -Ok $ok -Detail $why

# The idle controls stay in the DOM: down takes the visible button, `controlsHidden` says so, and that alone is no problem.
$sim = New-Sim
$sim.controlsInDom = $true
$r = Invoke-Step
$down = @(Get-Records 'watch-keys-bar')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), controlsHidden $(if ($down.Count) { $down[0].controlsHidden })"
$ok = $null -eq $r.thrown -and $r.ran -eq $true -and $sim.problems.Count -eq 0 -and $down.Count -eq 1 -and $down[0].controlsHidden -eq $false
Report -Name 'controls-in-dom' -Ok $ok -Detail $why

$names = 'no-prompt', 'prompt-at-start', 'prompt-midway', 'ring-no-prompt', 'new-document', 'next-episode', 'other-exception', 'bar-not-shown', 'bar-ring-stuck', 'bar-ring-stays', 'panel-back-no-ring', 'next-click-stopped', 'panel-not-opened', 'bar-ring-stays-after-stop', 'panel-stays-open', 'panel-stays-open-far', 'panel-state-unknown', 'panel-ring-off', 'panel-click-stopped', 'panel-guard-unreadable', 'panel-closed-in-walk', 'panel-selected-last', 'controls-in-dom'
if ($BreakCase.Length -gt 0 -and $names -cnotcontains $BreakCase) { Report -Name "break-case $BreakCase" -Ok $false -Detail 'no case of that name' }

if ($failures -gt 0) { Write-Host "FAILED: $failures case(s)"; exit 1 }
Write-Host 'All watch-keys prompt cases passed.'
exit 0
