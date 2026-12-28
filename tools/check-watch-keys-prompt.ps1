<#
.SYNOPSIS
    Self-test of step 14 of tools/check-netflix-dpad.ps1 (story 7.34, entry 34): the PowerShell flow of
    tools/check-netflix-dpad/steps-14-watch-keys.ps1 around the guard of the player's buttons, without Netflix.

.DESCRIPTION
    Prints one `CASE PASS|FAIL <case>` line per case (Write-CaseResult of the module, ticket 3.4); the detail of a FAIL is in the lines under it.
    Defines minimal stubs for everything step 14 calls (Enter-Step, Note, Problem, Add-Jsonl, Invoke-PageEvaluate,
    Get-WatchProbe, Get-Count, Get-RunEntries, the key injection, the navigation helpers, Wait-For, Test-TimeGrows,
    Test-Near) over a small simulated player, sets the expression variables to tokens the stub of Invoke-PageEvaluate
    knows, and dot-sources the step file once per case. The simulated player: OK on a playing video sends `Space` and
    pauses, OK on a paused one plays without a key, the side arrows send their key and seek by a fixed number of seconds
    per case, up does nothing, down shows the control bar with the ring on play/pause (ticket 13.6), right and left move the
    ring along its row of eight buttons without a key and without a wrap, OK on the audio and subtitle button opens the panel
    with one inset ring on the subtitle selection, the arrows walk the ring in the open panel without a key (down off the
    selection, up back, left to the audio selection, right back to the subtitle selection), Back closes the panel and puts the
    ring on its button (ticket 12.9, W5), Back on the bar hides it, the idle controls read as hidden, and every
    trusted key adds one `keydown`. Ticket 13.7 adds the speed and the episode panel: OK on `control-speed` or
    `control-episodes` opens it with one inset ring on the speed that is on or the episode that plays, left and right
    (speed) or up and down (episodes) walk it without a key, Back closes it and puts the ring on its button, and an OK
    inside it is counted in `sideOk` (the step must never send one). While a skip button is shown, the guard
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
      speed-not-opened  OK on `control-speed` opens nothing: the problem names it and the step stops there, with no Back and no
                        OK in a panel.
      speed-not-held    the speed panel is gone after 3 s (`panelHeld` false, D5): the problem names it and the step stops
                        before Back, with the record `watch-keys-speed-hold`.
      speed-ring-off    the ring opens on a speed that is not on: the problem names it, the step runs on.
      speed-rate-changed  `playbackRate` changes after OK on the button: a problem names the speed before and after.
      speed-back-no-ring  Back closes the speed panel but the ring is not on `control-speed`: the step stops before the next key.
      episodes-skipped  a film has no `control-episodes`: the record `watch-keys-episodes-skipped`, no problem, no episode OK.
      episodes-not-opened  OK on `control-episodes` opens nothing: the step stops there.
      episodes-ring-off the ring opens on an episode that does not play: the problem names it, the step runs on.

      r5-pass           ticket 13.10 (DW-147): a skip button with the ring on it at the start: one OK, `stopped` 1, no trusted key,
                        `pageActionResult {target: prompt}`, the ring stays; the record `watch-keys-r5` has `checked` true.
      r5-key            the product sends `Space` at that OK: the problem `watch-keys-r5`.
      r5-no-ring        the button has no ring: no OK, `skipped` says why, no problem.
      r5-bar-ring       the bar has the ring: no OK, `skipped` says so.
      next-in-playing-wait  (DW-146) the next-episode button shows in the wait of part e: the wait ends at the read that sees it, no key
                        after it, /browse once.
      next-in-held      the button shows in the series of f: the key is released, no key after it.
      next-in-way-back  the button shows after the skip button, in the way back: the loop stops with no further key, `returnSkipped`.
      next-late         the exit comes more than 5 s after the button: the problem `watch-keys-next-late`.
      way-back-playing  the video plays on after the loop: `offset` is the read that ended the loop (no problem), `offsetAfter` is later.
      r5-panel-open, r5-next-shown  R5 sends no OK while a panel is open, or when a next-episode button is shown too.
      next-in-held-back the button shows in the way back of f: no further key, the branch of that button, `at` `watch-keys-held-back`.
      next-guard-gone   no `nextMs` at the exit: the problem `watch-keys-next-late` (unknown time), no silent pass.
      paused-left-no-key, -played-on, -out-of-bounds  the other outcomes of the arrow, each with its label (DW-156).
      paused-left-no-seek  (DW-156) the arrow reaches the page but does not seek: the problem names `outcome no-seek`, one record.
      r5-late-arrow, r5-not-stopped, r5-ring-lost, r5-guard-gone-after-ok  (review of 13.10) R5 at the OK: a late arrow is no
                        problem; a click the guard did not stop, a lost ring or an unreadable guard is.
      r5-next-in-ring-wait, r5-guard-gone-before-ok  a next-episode button or an unreadable guard during the 2 s ring wait: no OK.
      next-in-timeline-back, next-in-paused-wait, panel-stop-next  the next-episode button in the way back of the timeline, in the
                        5 s wait of c, and at a panel stop with the bar's ring standing: no further key, the exit is timed.
      not-applicable-texts  backlog-54 (DW-500): every reason that the runs above left goes through `Get-PartialStepReason -Step '14'` of verdict.ps1
                        (read from its AST) and gives `no-content`; no reason collected is a failure.

    Every case that leaves the player checks that `keydown` is 0 when /browse opens, because Open-Address reads the
    silence of the page first. Nothing is started: no app, no browser, no log. Exit code 0 only when every case passes, else 1.

.PARAMETER BreakCase
    Test only: the name of a case whose result is turned wrong, to prove that a failing case gives exit code 1.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-watch-keys-prompt.ps1
#>
param([string]$BreakCase = '')

$ErrorActionPreference = 'Stop'
# Ticket 3.4: Write-CaseResult is the one function taken from the module (the stubs of this self-test stay); every case prints one CASE line through it.
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Function Write-CaseResult -DisableNameChecking
$caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
$stepPath = Join-Path $PSScriptRoot 'check-netflix-dpad\steps-14-watch-keys.ps1'
# The functions of the bar and the panel ($stepPath calls them), dot-sourced first as the check does.
$panelPath = Join-Path $PSScriptRoot 'check-netflix-dpad\steps-14-watch-panel.ps1'
# The volume panel and the timeline (ticket 13.8), dot-sourced after the panel file as the check does.
$levelsPath = Join-Path $PSScriptRoot 'check-netflix-dpad\steps-14-watch-levels.ps1'
$failures = 0

function Report {
    param([string]$Name, [bool]$Ok, [string]$Detail = '')
    if ($Name -ceq $BreakCase) { $Ok = -not $Ok; $Detail = "-BreakCase $BreakCase" }
    if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $caseLedger }
    else { $script:failures++; Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $caseLedger }
}

# Backlog-67: a stub below stands in for New-HoldClock of the helpers, so this case takes the real one from the file: it gives a running stopwatch.
$holdAst = [System.Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot 'check-netflix-dpad\helpers.ps1'), [ref]$null, [ref]$null)
$holdSource = @($holdAst.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $_.Name -ceq 'New-HoldClock' })
$realClock = if ($holdSource.Count -eq 1) { & { . ([scriptblock]::Create($holdSource[0].Extent.Text)); New-HoldClock } } else { $null }
Report -Name 'hold-clock-of-the-helpers' -Ok ($realClock -is [System.Diagnostics.Stopwatch] -and $realClock.IsRunning) -Detail "functions $($holdSource.Count), type $(if ($null -ne $realClock) { $realClock.GetType().Name } else { 'none' })"

# --- The simulated page and app. ---
$WatchProbeExpression = 'PROBE'
$WatchDomExpression = 'DOM'
$WatchPromptGuardExpression = 'GUARD-INSTALL'
$WatchPromptStateExpression = 'GUARD-STATE'
$vks = @{ left = 0x25; up = 0x26; right = 0x27; down = 0x28; ok = 0x0D; back = 0xA6 }
$kindOf = @{}
foreach ($pair in $vks.GetEnumerator()) { $kindOf[[int]$pair.Value] = $pair.Key }
# The row of the bar with a ring, in the order of W10 (ticket 13.6; the seek buttons since backlog-28): the seventh place (index 6) is the audio and subtitle button, the eighth speed.
$SimRow = 'control-play-pause-play', 'control-back10', 'control-forward10', 'control-volume-high', 'control-next', 'control-episodes', 'control-audio-subtitle', 'control-speed'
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
        # The speed and the episode panel (ticket 13.7): `side` is `speed`, `episodes` or `$null`, `sidePos` the place of the ring in it
        # (the speeds 0 to 4 with the one that is on last, the back button and the episodes 0 to 12 with the one that plays at 8),
        # `sideOpenFails` names the panel (`speed` or `episodes`) that OK on its button does not open, `sideCloses` says what Back does,
        # `sideLeaves` drops the panel at the first 3 s wait (Netflix closing it: `panelHeld` false), `sideRingBack` that Back puts the
        # ring on its button, `sideRingOff` names the panel whose ring opens on the wrong item, `sideOk` counts the OKs that reached an
        # item of a side panel, `film` says the bar has no `control-episodes`.
        side = $null; sidePos = 0; sideOpenFails = ''; sideCloses = $true; sideLeaves = $false; sideRingBack = $true; sideRingOff = ''; sideOk = 0; film = $false
        rate = 1.0
        # The volume panel and the timeline (ticket 13.8): `volume` and `muted` of the player, `volumeStep` how far a key moves the value (a press lands
        # on the nearest step), `volumeSnap` the extra that each step adds (a drift the step must put back), `volumeOpenFails` that OK on the volume
        # button opens nothing, `volumeLeaves` that Netflix closes the panel at the first 3 s wait, `volumeOk` the OKs that reached the slider,
        # `onTimeline` the ring on the timeline, `rowBefore` the button it left, `timelineMissing` that up does not reach the timeline,
        # `timelineStays` that down leaves the ring there, `restores` the puts back of the volume, `volumeStopped` and `timelineStopped` what
        # the guard reports.
        volume = 0.5; muted = $false; volumeStep = 0.1; volumeSnap = 0.0; volumeOpenFails = $false; volumeLeaves = $false; volumeOk = 0
        onTimeline = $false; rowBefore = 0; timelineMissing = $false; timelineStays = $false; restores = 0; volumeStopped = 0; timelineStopped = 0
        # The memory of the control used last (ticket 13.9): `memory` is the place of that button in $SimRow, or `timeline`, or `$null`; down with no
        # ring puts the ring there. `memoryOff` that nothing is remembered (down goes to play/pause), `memoryTimelineOff` that the keys of the timeline are
        # no use of it (the memory stays on the last button).
        memory = $null; memoryOff = $false; memoryTimelineOff = $false
        # Ticket 13.10: `promptRinged` the ring of the page stands on the shown button, `nextAt` the guard saw a next-episode button, `seenUia` the
        # first button it saw, `nextMsValue` the `nextMs` of the probe, `pending` a button that shows at the next read of the probe,
        # `onHold` and `onRelease` hooks of the held key, `afterKeyUp` the actions after its release, `driftAfterBack` that the video plays on
        # once the way back wrote its `-back` record, `waitPolls` the evaluations of a `Wait-For` condition while a button is shown.
        promptRinged = $false; nextAt = $null; seenUia = $null; nextMsValue = 100; pending = $null; onHold = $null; onRelease = $null; afterKeyUp = -1; driftAfterBack = $false; waitPolls = 0
        # Review of 13.10: `nextT` the position at the next-episode button, `guardThrows` that the guard state cannot be read, `onDom` a hook of each
        # read of the driver's view, `pendingAfter` the probe reads that pass before `pending` shows, `probePolls` the probe reads while a button is shown.
        # `nextAtStop` that the next-episode button shows once a panel stop is thrown.
        nextT = $null; guardThrows = $false; onDom = $null; pendingAfter = 0; probePolls = 0; nextAtStop = $false
        targets = New-Object System.Collections.Generic.List[string]
        backs = New-Object System.Collections.Generic.List[bool]
        evidence = New-Object System.Collections.Generic.List[string]
    }
}

function Show-Prompt {
    # The button shows; the guard notes it at once when it is in place (its 50 ms interval is shorter than any read here).
    param($Sim, [string]$Uia = 'player-skip-intro')
    $Sim.prompt = $Uia
    if ($Sim.guard -and $null -eq $Sim.seenAt) { $Sim.seenAt = 1.0; $Sim.seenT = $Sim.t; $Sim.seenUia = $Uia }
    if ($Sim.guard -and $null -eq $Sim.nextAt -and $Uia -like 'next-episode-seamless-button*') { $Sim.nextAt = 1.0; $Sim.nextT = $Sim.t }
}

function Send-Trusted {
    param($Sim, [string]$Key)
    $Sim.dispatched.Add($Key)
    $Sim.keydown++
}

function Get-SideRing {
    # The inset ring of a side panel as the probe names it: the kind, whether it is the speed that is on, the episode that plays.
    param($Sim)
    if ($null -eq $Sim.side) { return $null }
    if ($Sim.side -ceq 'volume') { return [pscustomobject]@{ kind = 'volume'; column = 'other'; selected = $false; last = $false; active = $null; uia = 'scrubber'; nowPlaying = $null } }
    if ($Sim.side -ceq 'speed') { return [pscustomobject]@{ kind = 'speed'; column = 'other'; selected = $false; last = $false; active = ($Sim.sidePos -eq 4); uia = $null; nowPlaying = $null } }
    return [pscustomobject]@{ kind = 'episodes'; column = 'other'; selected = $false; last = $false; active = $null; uia = $(if ($Sim.sidePos -eq 0) { 'episode-pane-back' } else { 'episode-pane-item' }); nowPlaying = ($Sim.sidePos -eq 8) }
}

function Send-SideKey {
    # A key with a side panel open (ticket 13.7): Back closes it and, as W5 says, puts the ring on its button; the arrows of its axis walk the
    # ring without a key; OK would choose an item, which the step must never send.
    param($Sim, [string]$Kind)
    if ($Kind -ceq 'back') {
        $Sim.backs.Add($true)
        $Sim.afterBack = $Sim.actions.Count
        if ($Sim.sideCloses) {
            $button = if ($Sim.side -ceq 'volume') { 3 } elseif ($Sim.side -ceq 'speed') { 7 } else { 5 }
            $Sim.side = $null
            if ($Sim.sideRingBack) { $Sim.barRing = $button }
        }
        return
    }
    if ($Sim.side -ceq 'volume') {
        # The slider (W3, AD-6 "Suwak"): up and down press it one step, within 0 to 1; left and right and OK do nothing.
        if ($Kind -ceq 'ok') { $Sim.volumeOk++; $Sim.targets.Add('none'); return }
        if ($Kind -ceq 'up' -or $Kind -ceq 'down') {
            $Sim.volume = [math]::Min(1.0, [math]::Max(0.0, $Sim.volume + $(if ($Kind -ceq 'up') { $Sim.volumeStep } else { -$Sim.volumeStep }) + $Sim.volumeSnap))
            $Sim.muted = $false
            $Sim.targets.Add('panel')
        }
        else { $Sim.targets.Add('none') }
        return
    }
    if ($Kind -ceq 'ok') { $Sim.sideOk++; return }
    $axis = if ($Sim.side -ceq 'speed') { @('left', 'right') } else { @('up', 'down') }
    $last = if ($Sim.side -ceq 'speed') { 4 } else { 12 }
    if ($Kind -ceq $axis[0] -and $Sim.sidePos -gt 0) { $Sim.sidePos--; $Sim.targets.Add('ring') }
    elseif ($Kind -ceq $axis[1] -and $Sim.sidePos -lt $last) { $Sim.sidePos++; $Sim.targets.Add('ring') }
    else { $Sim.targets.Add('none') }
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
    if ($null -ne $s.prompt -and $Kind -ceq 'ok') { $s.stopped++; $s.targets.Add('prompt'); return }
    if ($null -ne $s.side) { Send-SideKey -Sim $s -Kind $Kind; return }
    if ($Kind -ceq 'back') {
        $s.backs.Add($true)
        $s.afterBack = $s.actions.Count
        if ($s.panel) {
            # W5: the panel closes and the ring goes to its button on the bar.
            if ($s.closes) { $s.panel = $false; $s.insetRings = 0; $s.panelRing = $null; if ($s.ringAfterPanelBack) { $s.barRing = 6 } }
        }
        elseif ($s.onTimeline -and $s.hidesBar) { $s.onTimeline = $false }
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
    # The ring on the timeline (ticket 13.8): left, right and OK are the player keys, down goes back to the button, up does nothing.
    if ($s.onTimeline) {
        switch ($Kind) {
            'down' { if ($s.timelineStays) { $s.targets.Add('none') } else { $s.onTimeline = $false; $s.barRing = $s.rowBefore; $s.targets.Add('ring') } }
            'right' { $s.targets.Add('player'); Send-Trusted $s 'ArrowRight'; $s.t += $s.rightSkip; Set-SimMemory $s 'timeline' }
            'left' { $s.targets.Add('player'); Send-Trusted $s 'ArrowLeft'; $s.t = [math]::Max(0, $s.t + $s.leftSkip); Set-SimMemory $s 'timeline' }
            'ok' { $s.targets.Add('player'); if ($s.paused) { $s.paused = $false } else { Send-Trusted $s 'Space'; $s.paused = $true }; Set-SimMemory $s 'timeline' }
            default { $s.targets.Add('none') }
        }
        return
    }
    # The ring on the bar (W1, W10): the arrows walk the row without a key and without a wrap, OK is a click on the button.
    if ($null -ne $s.barRing) {
        switch ($Kind) {
            'right' { if ($s.barRing -lt 7 -and -not $s.barStuck) { $s.barRing++; if ($s.film -and $s.barRing -eq 5) { $s.barRing++ }; $s.targets.Add('ring') } else { $s.targets.Add('none') } }
            'left' { if ($s.barRing -gt 0 -and -not $s.barStuck) { $s.barRing--; if ($s.film -and $s.barRing -eq 5) { $s.barRing-- }; $s.targets.Add('ring') } else { $s.targets.Add('none') } }
            'ok' {
                $used = $s.barRing
                if ($s.barRing -eq 6) {
                    if ($s.opens) { $s.targets.Add('panel'); $s.barRing = $null; $s.panel = $true; $s.insetRings = 1; $s.panelRing = [pscustomobject]@{ column = $s.ringColumn; selected = $true; last = $s.selectedLast } }
                    else { $s.targets.Add('none') }
                }
                elseif ($s.barRing -eq 3) {
                    # The volume button (ticket 13.8): the pointer arrives and the panel opens with the ring on the slider.
                    if ($s.volumeOpenFails) { $s.targets.Add('none') }
                    else { $s.targets.Add('panel'); $s.side = 'volume'; $s.sidePos = 0; $s.barRing = $null }
                }
                elseif ($s.barRing -eq 7 -or $s.barRing -eq 5) {
                    $sideName = if ($s.barRing -eq 7) { 'speed' } else { 'episodes' }
                    if ($s.sideOpenFails -cne $sideName) {
                        $s.targets.Add('panel')
                        $s.side = $sideName
                        $s.sidePos = $(if ($sideName -ceq 'speed') { 4 } else { 8 })
                        if ($s.sideRingOff -ceq $sideName) { $s.sidePos = $(if ($sideName -ceq 'speed') { 1 } else { 2 }) }
                        $s.barRing = $null
                    }
                    else { $s.targets.Add('none') }
                }
                else { $s.barClicks++; $s.targets.Add('player') }
                # A button that did something is a use of it (ticket 13.9, D1); an opening that gave `none` is not.
                if ($s.targets[$s.targets.Count - 1] -cne 'none') { Set-SimMemory $s $used }
            }
            'up' { if ($s.timelineMissing) { $s.targets.Add('none') } else { $s.rowBefore = $s.barRing; $s.barRing = $null; $s.onTimeline = $true; $s.targets.Add('ring') } }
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
            if ($s.barShows) {
                $s.targets.Add('ring')
                # Ticket 13.9 (W1): the ring goes to the control used last for this title, and to play/pause without one.
                if ($null -ne $s.memory -and "$($s.memory)" -ceq 'timeline') { $s.onTimeline = $true; $s.rowBefore = 0 }
                elseif ($null -ne $s.memory) { $s.barRing = [int]$s.memory; if ($s.film -and $s.barRing -eq 5) { $s.barRing = 0 } }
                else { $s.barRing = 0 }
            }
            else { $s.targets.Add('none') }
        }
    }
}

function Set-SimMemory {
    # The use of a control (ticket 13.9): the place of a button of the row, or `timeline`.
    param($Sim, $Slot)
    if ($Sim.memoryOff) { return }
    if ("$Slot" -ceq 'timeline' -and $Sim.memoryTimelineOff) { return }
    $Sim.memory = $Slot
}

# --- Stubs of what step 14 calls. ---
function Start-Sleep {
    # The 4 s the step waits for the bar to hold do not pass here: nothing in the simulated player moves with time.
    param([double]$Seconds = 0, [int]$Milliseconds = 0)
    $script:holdMs += 1000 * $Seconds + $Milliseconds
    if ($Seconds -ge 3 -or $Milliseconds -ge 3000) {
        # A side panel that Netflix closes while the step waits for it to stand.
        $s = $script:sim
        if ($null -ne $s.side -and $s.side -ceq 'volume' -and $s.volumeLeaves) { $s.side = $null; $s.barRing = 3 }
        elseif ($null -ne $s.side -and $s.side -cne 'volume' -and $s.sideLeaves) { $button = if ($s.side -ceq 'speed') { 7 } else { 5 }; $s.side = $null; $s.barRing = $button }
        return
    }
    # Shorter waits do not sleep either: nothing in the simulated player moves with time, and the 500 ms after each press added minutes to the run.
}
# The clock of the held key of step 14f (New-HoldClock of the helpers) on simulated time: a wait of the step adds its length and each read adds 1 ms, so the
# step takes no real time and its loop still ends.
$script:holdMs = 0.0
function New-HoldClock {
    $script:holdMs = 0.0
    $clock = New-Object psobject
    $clock | Add-Member ScriptProperty ElapsedMilliseconds { $script:holdMs += 1; [long]$script:holdMs }
    $clock | Add-Member ScriptProperty Elapsed { [TimeSpan]::FromMilliseconds($script:holdMs) }
    return $clock
}
function Enter-Step { param([string]$Id, [string]$Title) }
function Note { param([string]$Message) }
function Problem { param([string]$Message) $script:sim.problems.Add($Message) }
function Add-Jsonl {
    param($Record)
    $script:sim.records.Add($Record)
    # The video plays on after the way back has looked (DW-156, D5): the next read is a little later.
    if ($script:sim.driftAfterBack -and $Record.stage -ceq 'watch-keys-dom' -and "$($Record.at)" -like '*-back') { $script:sim.t += 0.1 }
}
function Wait-For {
    param([scriptblock]$Condition, [double]$Seconds = 10, [string]$What = '')
    for ($waitTry = 0; $waitTry -lt 4; $waitTry++) {
        $met = & $Condition
        if ($null -ne $script:sim.prompt) { $script:sim.waitPolls++ }
        if ($met) { return $true }
        Start-Sleep -Milliseconds 5
    }
    return $false
}
function Test-Near { param([double]$Value, [double]$Target, [double]$Tolerance) return [math]::Abs($Value - $Target) -le $Tolerance }
function Test-TimeGrows { param([double]$From, [double]$Seconds = 5) return -not $script:sim.paused }
function Get-WatchProbe {
    $s = $script:sim
    if ($s.probeFailsAfterStop -and $null -ne $script:watchPanel) { throw 'simulated: the probe failed after the stop' }
    # A button that shows between two reads of the probe: the guard sees it at once.
    if ($null -ne $script:watchPanel -and $s.nextAtStop -and $null -eq $s.nextAt) { Show-Prompt $s 'next-episode-seamless-button-draining' }
    if ($null -ne $s.pending -and $s.pendingAfter -gt 0) { $s.pendingAfter-- }
    elseif ($null -ne $s.pending) { $uiaNow = $s.pending; $s.pending = $null; Show-Prompt $s $uiaNow }
    if ($null -ne $s.prompt) { $s.probePolls++ }
    # A stopped step waits for the ring of the bar to go (the driver drops it 6 s after the last key): by the next read it has.
    if ($null -ne $script:watchPanel -and $s.barExpires) { $s.barRing = $null; $s.onTimeline = $false }
    $ringUia = if ($s.onTimeline) { 'timeline' } elseif ($null -ne $s.barRing) { $script:SimRow[$s.barRing] } else { $null }
    $panelKind = if ($null -ne $s.side) { $s.side } elseif ($s.panel) { 'audio-subtitle' } else { $null }
    $panelRing = if ($null -ne $s.side) { Get-SideRing $s } else { $s.panelRing }
    return [pscustomobject]@{ promptSeen = $s.seenUia; nextSeen = ($null -ne $s.nextAt); nextMs = $(if ($null -ne $s.nextAt) { $s.nextMsValue } else { $null }); seeking = $false; paused = $s.paused; t = $s.t; rate = $s.rate; readyState = 4; rings = $s.rings + $(if ($null -ne $s.barRing -or $s.onTimeline) { 1 } else { 0 }); ringUia = $ringUia; barShown = ($null -ne $s.barRing -or $s.onTimeline); volume = $s.volume; muted = $s.muted; insetRings = $(if ($null -ne $s.side) { 1 } else { $s.insetRings }); panel = $s.panel; panelKind = $panelKind; panelRing = $panelRing; seasonShown = $(if ($s.side -ceq 'episodes') { $false } else { $null }); episodeShown = $(if ($s.side -ceq 'episodes') { $true } else { $null }); keydown = $s.keydown }
}
function Invoke-PageEvaluate {
    param([string]$Expression)
    $s = $script:sim
    if ($Expression -like '!!*progress-card*') { return $true }
    if ($Expression -like '*progress-card*searchParams*') { return '81234567' }
    switch -CaseSensitive ($Expression) {
        'GUARD-INSTALL' {
            $s.guard = $true; $s.installs++; $s.seenAt = $null; $s.seenT = $null; $s.seenUia = $null; $s.nextAt = $null; $s.nextT = $null; $s.stopped = 0
            if ($null -ne $s.prompt) { Show-Prompt $s $s.prompt }
            return $true
        }
        'GUARD-STATE' {
            if ($s.guardThrows) { throw 'simulated: the guard state could not be read' }
            if (-not $s.guard) { return 'null' }
            return ([ordered]@{ seenAt = $s.seenAt; uia = $(if ($null -eq $s.seenAt) { $null } else { $s.seenUia }); t = $s.seenT; nextAt = $s.nextAt; nextT = $s.nextT; stopped = $s.stopped; panelStopped = $s.panelStopped; nextStopped = $s.nextStopped; volumeStopped = $s.volumeStopped; timelineStopped = $s.timelineStopped } | ConvertTo-Json -Compress)
        }
        # The idle controls are hidden (none in the DOM), so down takes the wake path of the driver, unless the case keeps them.
        'DOM' {
            if ($null -ne $s.onDom) { & $s.onDom $s }
            $controls = if ($null -ne $s.barRing -or $s.onTimeline) { @($script:SimRow | Where-Object { -not ($s.film -and $_ -ceq 'control-episodes') }) } else { @() }
            return ([ordered]@{ t = $s.t; paused = $s.paused; prompts = @(); overlay = @(); controls = $controls; controlsInDom = $s.controlsInDom; panel = $s.panel; ring = $(if ($s.promptRinged -and $null -ne $s.prompt) { $s.prompt } else { $null }) } | ConvertTo-Json -Compress)
        }
        'console.info.msKeydown=0;true' { $s.keydown = 0; $s.keydownZeroed++; return $true }
    }
    if ($Expression -like '*__msBridge*trustedKey*') { $s.rejected++; return $true }
    # The put back of the volume (Set-WatchVolume): the values sit in the expression.
    if ($Expression -like '*getVideoPlayerBySessionId*') {
        $s.restores++
        $s.volume = [double]::Parse([regex]::Match($Expression, "apply\('volume', 'setVolume', ([0-9.eE+-]+),").Groups[1].Value, [Globalization.CultureInfo]::InvariantCulture)
        $s.muted = [regex]::Match($Expression, "apply\('muted', 'setMuted', (true|false),").Groups[1].Value -ceq 'true'
        return '{"volume":"api","muted":"api"}'
    }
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
function Send-KeyDown {
    param([int]$Vk)
    $script:sim.held = $kindOf[$Vk]
    if ($null -ne $script:sim.onHold) { & $script:sim.onHold $script:sim }
}
function Send-KeyUp {
    # 8 actions of the held key, each one key; the player merges them into 3 skips, seen in the series after the release.
    param([int]$Vk)
    $s = $script:sim
    for ($i = 0; $i -lt 8; $i++) { $s.actions.Add($kindOf[$Vk]); Send-Trusted $s 'ArrowRight' }
    $s.t += 30
    $s.afterKeyUp = $s.actions.Count
    if ($null -ne $s.onRelease) { & $s.onRelease $s }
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

$notApplicableTexts = New-Object System.Collections.Generic.List[string]
function Invoke-Step {
    # One run of step 14 over $script:sim: what it left behind, and the message of what it threw.
    $thrown = $null
    try { . $panelPath; . $levelsPath; . $stepPath } catch { $thrown = $_.Exception.Message }
    # Every reason of a step 14 that did not run, for the case `not-applicable-texts` at the end (backlog-54).
    if (-not [string]::IsNullOrEmpty($watchKeysNotApplicable)) { $notApplicableTexts.Add([string]$watchKeysNotApplicable) }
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
$ok = $ok -and @(Get-Records 'watch-keys-panel-open').Count -eq 1 -and $barBack.Count -eq 1 -and @($barBack[0].handled)[0] -eq $true -and $sim.backs.Count -eq 7 -and $sim.barClicks -eq 0 -and $null -eq $sim.barRing -and @($sim.actions | Where-Object { $_ -ceq 'ok' }).Count -eq 7 -and $sim.sideOk -eq 0
# Ticket 13.8: the volume panel (OK on the button, the slider's OK a `none`) and the timeline, each record once, the volume of the account as it was and no OK clicked on the volume button.
$levelStages = @('watch-keys-volume-open', 'watch-keys-volume-hold', 'watch-keys-volume-keys', 'watch-keys-volume-step', 'watch-keys-volume-back', 'watch-keys-timeline-up', 'watch-keys-timeline-seek', 'watch-keys-timeline-down')
$ok = $ok -and @($levelStages | Where-Object { @(Get-Records $_).Count -eq 1 }).Count -eq $levelStages.Count -and $sim.volumeOk -eq 1 -and $sim.volume -eq 0.5 -and $sim.muted -eq $false -and $sim.restores -eq 0 -and -not $sim.onTimeline
$seek = @(Get-Records 'watch-keys-timeline-seek')
$ok = $ok -and $seek.Count -eq 1 -and ($seek[0].trustedKeys -join ',') -ceq 'ArrowRight,ArrowLeft' -and ($seek[0].rightTargets -join ',') -ceq 'player' -and ($seek[0].leftTargets -join ',') -ceq 'player' -and @(Get-Records 'watch-keys-volume-hold')[0].panelHeld -eq $true -and @(Get-Records 'watch-keys-volume-held').Count -eq 1
# Ticket 13.9: Back and down after the panel (J5 steps 2 and 6), and down on the timeline after (9): each record once, the ring on the control used last, no new screen, no trusted key.
$memoryStages = @('watch-keys-j5-bar-back', 'watch-keys-j5-memory', 'watch-keys-memory-timeline', 'watch-keys-memory-back')
$ok = $ok -and @($memoryStages | Where-Object { @(Get-Records $_).Count -eq 1 }).Count -eq $memoryStages.Count
$j5Back = @(Get-Records 'watch-keys-j5-bar-back')
$j5 = @(Get-Records 'watch-keys-j5-memory')
$memTimeline = @(Get-Records 'watch-keys-memory-timeline')
$memBack = @(Get-Records 'watch-keys-memory-back')
$ok = $ok -and $j5Back.Count -eq 1 -and $j5Back[0].rings -eq 0 -and @($j5Back[0].handled)[0] -eq $true -and $j5Back[0].screens -eq 0 -and $j5Back[0].dispatched -eq 0
$ok = $ok -and $j5.Count -eq 1 -and $j5[0].ringUia -ceq 'control-audio-subtitle' -and $j5[0].rings -eq 1 -and $j5[0].target -ceq 'ring' -and $j5[0].dispatched -eq 0
$ok = $ok -and $memTimeline.Count -eq 1 -and $memTimeline[0].ringUia -ceq 'timeline' -and $memTimeline[0].rings -eq 1 -and $memTimeline[0].target -ceq 'ring' -and $memTimeline[0].dispatched -eq 0
$ok = $ok -and $memBack.Count -eq 1 -and $memBack[0].rings -eq 0 -and @($memBack[0].handled)[0] -eq $true -and $memBack[0].screens -eq 0 -and $memBack[0].dispatched -eq 0
# The bar record holds the row as the step walked it: play/pause, then the ring along the row, back, and on to the button.
$barKeys = @($bar[0].steps | ForEach-Object { "$($_.key):$($_.ringUia)" })
$ok = $ok -and ($barKeys -join ',') -ceq 'down:control-play-pause-play,right:control-back10,hold:control-back10,left:control-play-pause-play,right:control-back10,right:control-forward10,right:control-volume-high,right:control-next,right:control-episodes,right:control-audio-subtitle' -and ($bar[0].targets -join ',') -ceq 'ring,ring,ring,ring,ring,ring,ring,ring,ring'
# Ticket 13.10 (DW-156): the arrow of c leaves one record with its outcome, and the way back records both reads.
$leftRecord = @(Get-Records 'watch-keys-paused-left')
$ok = $ok -and $leftRecord.Count -eq 1 -and $leftRecord[0].outcome -ceq 'seek' -and $leftRecord[0].inTime -eq $true -and $leftRecord[0].dispatched -eq 1 -and @($leftRecord[0].series).Count -ge 1 -and $leftRecord[0].after.keydown -eq ($leftRecord[0].before.keydown + 1) -and $null -ne $leftRecord[0].sinceRightMs -and $leftRecord[0].bounds.from -eq ($leftRecord[0].landed - 21) -and $null -ne $r.watchKeys.returnOffsetAfter -and @(Get-Records 'watch-keys-r5').Count -eq 0
Report -Name 'no-prompt' -Ok $ok -Detail $why

# Przycisk przy starcie: the button and a ring on it before any key.
$sim = New-Sim -T 12
Show-Prompt $sim
$sim.rings = 1
$sim.promptRinged = $true
$r = Invoke-Step
$na = @(Get-Records 'watch-keys-not-applicable')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), reason '$($r.notApplicable)', records $($na.Count), keys $($sim.actions.Count), rejected $($sim.rejected), browse [$($sim.browse -join ',')]"
$ok = $null -eq $r.thrown -and $sim.problems.Count -eq 0 -and $r.ran -eq $false -and $na.Count -eq 1 -and "$($r.notApplicable)" -like '*player-skip-intro*'
if ($ok) { $ok = $na[0].at -ceq 'watch-keys-a' -and $na[0].uia -ceq 'player-skip-intro' -and [double]$na[0].t -eq 12 -and [double]$na[0].t0 -eq 12 }
# DW-147: the one OK of the run is R5, so one action and no trusted key.
$ok = $ok -and $sim.keydownZeroed -eq 1 -and $sim.keydown -eq 0 -and $sim.browse.Count -eq 1 -and $sim.browse[0] -ceq 'watch-keys-end' -and $sim.rejected -eq 0 -and $sim.actions.Count -eq 1 -and $sim.dispatched.Count -eq 0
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
$r5 = @(Get-Records 'watch-keys-r5')
$ok = $ok -and $r5.Count -eq 1 -and $r5[0].checked -eq $false -and "$($r5[0].skipped)" -like 'not a skip button*' -and $na[0].leftAfterMs -eq 100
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

# The Back after the panel (8b) leaves the ring on the bar: the OKs of the side panels would click that control, so the step stops before them (ticket 13.9).
$sim = New-Sim
$sim.hidesBar = $false
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), Backs $($sim.backs.Count), OKs $(@($sim.actions | Where-Object { $_ -ceq 'ok' }).Count), bar clicks $($sim.barClicks)"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-j5-bar-back' -Problem 'watch-keys-j5-bar-back: within 2 s a ring stays*') -and $sim.backs.Count -eq 2 -and $sim.barClicks -eq 0 -and $sim.sideOk -eq 0 -and @($sim.actions | Where-Object { $_ -ceq 'ok' }).Count -eq 2
Report -Name 'bar-ring-stays' -Ok $ok -Detail $why

# The second Back (9) leaves the ring on the bar: an OK of d would click that control, so the step stops before it.
$sim = New-Sim
$sim.onKey = { param($Sim, $Kind, $N) if ($Kind -ceq 'back' -and $Sim.backs.Count -eq 5) { $Sim.hidesBar = $false } }
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), Backs $($sim.backs.Count), OKs $(@($sim.actions | Where-Object { $_ -ceq 'ok' }).Count), bar clicks $($sim.barClicks)"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-bar-back' -Problem 'watch-keys-bar-back: within 2 s a ring stays*') -and $sim.backs.Count -eq 6 -and $sim.barClicks -eq 0 -and $sim.sideOk -eq 0 -and @($sim.actions | Where-Object { $_ -ceq 'ok' }).Count -eq 6 -and @(Get-Records 'watch-keys-memory-timeline').Count -eq 0
Report -Name 'bar-ring-stays-at-end' -Ok $ok -Detail $why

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
$ok = $null -eq $r.thrown -and $r.ran -eq $true -and ($sim.problems -join '|') -ceq 'watch-keys-panel-back: the guard stopped 1 click(s) on control-next|watch-keys-speed-back: the guard stopped 1 click(s) on control-next|watch-keys-episodes-back: the guard stopped 1 click(s) on control-next|watch-keys-volume-back: the guard stopped 1 click(s) on control-next|watch-keys-timeline-down: the guard stopped 1 click(s) on control-next|watch-keys-bar-back: the guard stopped 1 click(s) on control-next|watch-keys-memory-back: the guard stopped 1 click(s) on control-next'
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
$ok = $null -eq $r.thrown -and $r.ran -eq $true -and ($sim.problems -join '|') -ceq 'watch-keys-panel-back: the guard stopped 1 click(s) on a panel item|watch-keys-speed-back: the guard stopped 1 click(s) or pointer press(es) on a panel item|watch-keys-episodes-back: the guard stopped 1 click(s) or pointer press(es) on a panel item|watch-keys-volume-back: the guard stopped 1 click(s) or pointer press(es) on a panel item'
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

# Ticket 13.7: OK on `control-speed` opens nothing. The step stops there, with no Back (it would hide the bar) and no key in a panel.
$sim = New-Sim
$sim.sideOpenFails = 'speed'
$r = Invoke-Step
$keysAfterOk = $sim.actions.Count - ($sim.actions.LastIndexOf('ok') + 1)
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), Backs $($sim.backs.Count), keys after OK $keysAfterOk, side OK $($sim.sideOk), stopped $(@(Get-Records 'watch-keys-stopped').Count)"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-speed-open' -Problem 'watch-keys-speed-open: within 5 s no open speed panel*') -and $sim.backs.Count -eq 2 -and $keysAfterOk -eq 0 -and $sim.sideOk -eq 0 -and @($sim.actions | Where-Object { $_ -ceq 'ok' }).Count -eq 3
Report -Name 'speed-not-opened' -Ok $ok -Detail $why

# The speed panel is gone 3 s after it opened (panelHeld false, D5): the record says so, and the step stops before the walk and Back.
$sim = New-Sim
$sim.sideLeaves = $true
$r = Invoke-Step
$hold = @(Get-Records 'watch-keys-speed-hold')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), Backs $($sim.backs.Count), hold records $($hold.Count), panelHeld $(if ($hold.Count) { $hold[0].panelHeld }), side OK $($sim.sideOk)"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-speed-hold' -Problem 'watch-keys-speed-hold: panelHeld is false*') -and $hold.Count -eq 1 -and $hold[0].panelHeld -eq $false -and $sim.backs.Count -eq 2 -and $sim.sideOk -eq 0
$ok = $ok -and @(Get-Records 'watch-keys-speed-walk').Count -eq 0
Report -Name 'speed-not-held' -Ok $ok -Detail $why

# The ring opens on a speed that is not the one that is on: the problems name it, and the step runs on.
$sim = New-Sim
$sim.sideRingOff = 'speed'
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran)"
$ok = $null -eq $r.thrown -and $r.ran -eq $true -and $sim.problems.Count -ge 1 -and $sim.problems[0] -like 'watch-keys-speed-open: the inset ring is on *expected the speed that is on' -and @($sim.problems | Where-Object { $_ -like 'watch-keys-episodes-*' }).Count -eq 0 -and $sim.sideOk -eq 0
Report -Name 'speed-ring-off' -Ok $ok -Detail $why

# The speed of the video changes with the OK on the button: the problem names the speed before and after.
$sim = New-Sim
$sim.onKey = { param($Sim, $Kind, $N) if ($Kind -ceq 'ok' -and $Sim.barRing -eq 7) { $Sim.rate = 1.5 } }
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran)"
$ok = $null -eq $r.thrown -and $r.ran -eq $true -and @($sim.problems | Where-Object { $_ -ceq 'watch-keys-speed-open: the speed went from 1 to 1.5' }).Count -eq 1
Report -Name 'speed-rate-changed' -Ok $ok -Detail $why

# Back closes the speed panel but the ring is not on its button: the next key would act on no ring, so the step stops.
$sim = New-Sim
$sim.sideRingBack = $false
$r = Invoke-Step
$keysAfterBack = $sim.actions.Count - $sim.afterBack
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), Backs $($sim.backs.Count), keys after Back $keysAfterBack"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-speed-back' -Problem 'watch-keys-speed-back: the panel closed, but the ring is on*') -and $sim.backs.Count -eq 3 -and $keysAfterBack -eq 0 -and $sim.sideOk -eq 0 -and @($sim.actions | Where-Object { $_ -ceq 'ok' }).Count -eq 3
Report -Name 'speed-back-no-ring' -Ok $ok -Detail $why

# A film: the bar has no `control-episodes`, so the part is skipped with its record, and no OK goes to a place that is not there.
$sim = New-Sim
$sim.film = $true
$r = Invoke-Step
$skipped = @(Get-Records 'watch-keys-episodes-skipped')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), skipped $($skipped.Count), OKs $(@($sim.actions | Where-Object { $_ -ceq 'ok' }).Count), Backs $($sim.backs.Count)"
$ok = $null -eq $r.thrown -and $r.ran -eq $true -and $sim.problems.Count -eq 0 -and $skipped.Count -eq 1 -and @($skipped[0].controls) -notcontains 'control-episodes' -and @(Get-Records 'watch-keys-episodes-open').Count -eq 0
$ok = $ok -and @($sim.actions | Where-Object { $_ -ceq 'ok' }).Count -eq 6 -and $sim.backs.Count -eq 6 -and $sim.barClicks -eq 0 -and $sim.sideOk -eq 0 -and @(Get-Records 'watch-keys-speed-open').Count -eq 1 -and @(Get-Records 'watch-keys-volume-back').Count -eq 1
Report -Name 'episodes-skipped' -Ok $ok -Detail $why

# OK on `control-episodes` opens nothing: the step stops there, the speed part is done.
$sim = New-Sim
$sim.sideOpenFails = 'episodes'
$r = Invoke-Step
$keysAfterOk = $sim.actions.Count - ($sim.actions.LastIndexOf('ok') + 1)
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), Backs $($sim.backs.Count), keys after OK $keysAfterOk"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-episodes-open' -Problem 'watch-keys-episodes-open: within 5 s no open episodes panel*') -and $sim.backs.Count -eq 3 -and $keysAfterOk -eq 0 -and $sim.sideOk -eq 0 -and @(Get-Records 'watch-keys-speed-back').Count -eq 1
Report -Name 'episodes-not-opened' -Ok $ok -Detail $why

# The ring opens on an episode that does not play: the problem names it, the step runs on, and the walk is only up and down.
$sim = New-Sim
$sim.sideRingOff = 'episodes'
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran)"
$ok = $null -eq $r.thrown -and $r.ran -eq $true -and $sim.problems.Count -ge 1 -and $sim.problems[0] -like 'watch-keys-episodes-open: the inset ring is on *expected the episode that plays' -and @($sim.problems | Where-Object { $_ -like 'watch-keys-speed-*' }).Count -eq 0 -and $sim.sideOk -eq 0
$walk = @(Get-Records 'watch-keys-episodes-walk')
$ok = $ok -and $walk.Count -eq 1 -and ($walk[0].keys -join ',') -ceq 'up,down'
Report -Name 'episodes-ring-off' -Ok $ok -Detail $why

# Both side panels, whole: the records the plan names (D7), numbers, booleans and `data-uia` only, and no OK inside a panel.
$sim = New-Sim
$r = Invoke-Step
$stages = @('watch-keys-speed-open', 'watch-keys-speed-hold', 'watch-keys-speed-walk', 'watch-keys-speed-back', 'watch-keys-episodes-open', 'watch-keys-episodes-hold', 'watch-keys-episodes-walk', 'watch-keys-episodes-back')
$have = @($stages | Where-Object { @(Get-Records $_).Count -eq 1 })
$speedWalk = @(Get-Records 'watch-keys-speed-walk')
$held = @(Get-Records 'watch-keys-panel-held')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), records [$($have -join ',')], walk keys [$(if ($speedWalk.Count) { $speedWalk[0].keys -join ',' })]"
$ok = $null -eq $r.thrown -and $r.ran -eq $true -and $sim.problems.Count -eq 0 -and $have.Count -eq $stages.Count -and $sim.sideOk -eq 0 -and $sim.barClicks -eq 0
# The speed starts on the one that is on (the last of five), so the walk goes left first and back by right; the episodes go up and back down.
$ok = $ok -and ($speedWalk[0].keys -join ',') -ceq 'left,right' -and $held.Count -eq 1 -and $held[0].speed -eq $true -and $held[0].episodes -eq $true
$ok = $ok -and (@(Get-Records 'watch-keys-speed-open')[0].after.panelRing.active -eq $true) -and (@(Get-Records 'watch-keys-episodes-open')[0].after.panelRing.nowPlaying -eq $true)
Report -Name 'side-panels-whole' -Ok $ok -Detail $why

# Ticket 13.8: OK on the volume button opens nothing. The step stops there, with no key in a panel; the three panels before it are done.
$sim = New-Sim
$sim.volumeOpenFails = $true
$r = Invoke-Step
$keysAfterOk = $sim.actions.Count - ($sim.actions.LastIndexOf('ok') + 1)
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), Backs $($sim.backs.Count), keys after OK $keysAfterOk, volume OK $($sim.volumeOk), stopped $(@(Get-Records 'watch-keys-stopped').Count)"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-volume-open' -Problem 'watch-keys-volume-open: within 5 s no open volume panel*') -and $sim.backs.Count -eq 4 -and $keysAfterOk -eq 0 -and $sim.volumeOk -eq 0 -and @($sim.actions | Where-Object { $_ -ceq 'ok' }).Count -eq 5
$ok = $ok -and @(Get-Records 'watch-keys-timeline-up').Count -eq 0 -and $sim.volume -eq 0.5
Report -Name 'volume-not-opened' -Ok $ok -Detail $why

# OK on the volume button changes the volume or the mute (a click would toggle it): the problem names both values, and the step runs on.
$sim = New-Sim
$sim.onKey = { param($Sim, $Kind, $N) if ($Kind -ceq 'ok' -and $Sim.barRing -eq 3) { $Sim.muted = $true } }
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran)"
$ok = $null -eq $r.thrown -and $r.ran -eq $true -and $sim.problems.Count -ge 1 -and $sim.problems[0] -like 'watch-keys-volume-open: the volume went from 0.5 (muted False) to 0.5 (muted True)*'
Report -Name 'volume-mute-toggled' -Ok $ok -Detail $why

# The volume panel is gone 3 s after it opened (panelHeld false, D6 of ticket 13.8): the record says so, and the step stops before the keys and Back.
$sim = New-Sim
$sim.volumeLeaves = $true
$r = Invoke-Step
$hold = @(Get-Records 'watch-keys-volume-hold')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), Backs $($sim.backs.Count), hold records $($hold.Count), panelHeld $(if ($hold.Count) { $hold[0].panelHeld }), volume OK $($sim.volumeOk)"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-volume-hold' -Problem 'watch-keys-volume-hold: panelHeld is false*') -and $hold.Count -eq 1 -and $hold[0].panelHeld -eq $false -and $sim.backs.Count -eq 4 -and $sim.volumeOk -eq 0
$ok = $ok -and @(Get-Records 'watch-keys-volume-keys').Count -eq 0 -and @(Get-Records 'watch-keys-timeline-up').Count -eq 0
Report -Name 'volume-not-held' -Ok $ok -Detail $why

# The press lands a little off (0.52 after the way back): within the 0.03 of the step, so no problem, and the step puts the volume of the account back exactly.
$sim = New-Sim
$sim.volumeSnap = 0.01
$r = Invoke-Step
$stepRecord = @(Get-Records 'watch-keys-volume-step')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), restores $($sim.restores), volume $($sim.volume), records $($stepRecord.Count)"
$ok = $null -eq $r.thrown -and $r.ran -eq $true -and $sim.problems.Count -eq 0 -and $sim.restores -eq 1 -and $sim.volume -eq 0.5 -and $sim.muted -eq $false -and $stepRecord.Count -eq 1 -and $null -ne $stepRecord[0].volumeRestored -and [math]::Abs([double]$stepRecord[0].settled - 0.5) -lt 0.001
Report -Name 'volume-restored' -Ok $ok -Detail $why

# The volume starts under 10 %: the step goes up first, then down, so the value never leaves 0 to 1.
$sim = New-Sim
$sim.volume = 0.05
$r = Invoke-Step
$stepRecord = @(Get-Records 'watch-keys-volume-step')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), keys [$(if ($stepRecord.Count) { $stepRecord[0].keys -join ',' })], volume $($sim.volume)"
$ok = $null -eq $r.thrown -and $r.ran -eq $true -and $sim.problems.Count -eq 0 -and $stepRecord.Count -eq 1 -and ($stepRecord[0].keys -join ',') -ceq 'up,down' -and [math]::Abs($sim.volume - 0.05) -lt 0.001
Report -Name 'volume-low-first-up' -Ok $ok -Detail $why

# The guard stopped a click on the volume button, or a pointer event in the timeline: the problem names it after the volume Back and after down.
$sim = New-Sim
$sim.volumeStopped = 1
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran)"
$ok = $null -eq $r.thrown -and $r.ran -eq $true -and ($sim.problems -join '|') -ceq 'watch-keys-volume-back: the guard stopped 1 click(s) on the volume button (a click toggles the mute)|watch-keys-timeline-down: the guard stopped 1 click(s) on the volume button'
Report -Name 'volume-click-stopped' -Ok $ok -Detail $why
$sim = New-Sim
$sim.timelineStopped = 1
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran)"
$ok = $null -eq $r.thrown -and $r.ran -eq $true -and ($sim.problems -join '|') -ceq 'watch-keys-volume-back: the guard stopped 1 pointer event(s) in the timeline|watch-keys-timeline-down: the guard stopped 1 pointer event(s) in the timeline|watch-keys-memory-back: the guard stopped 1 pointer event(s) in the timeline'
Report -Name 'timeline-pointer-stopped' -Ok $ok -Detail $why

# Up does not take the ring to the timeline: the step stops there, with no seek key.
$sim = New-Sim
$sim.timelineMissing = $true
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), Backs $($sim.backs.Count), stopped $(@(Get-Records 'watch-keys-stopped').Count)"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-timeline-up' -Problem 'watch-keys-timeline-up: within 3 s the ring is on*') -and @(Get-Records 'watch-keys-timeline-seek').Count -eq 0 -and $sim.backs.Count -eq 5
Report -Name 'timeline-not-reached' -Ok $ok -Detail $why

# Down on the timeline leaves the ring there: the step stops before Back, which would hide the bar from the wrong place.
$sim = New-Sim
$sim.timelineStays = $true
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), Backs $($sim.backs.Count), stopped $(@(Get-Records 'watch-keys-stopped').Count)"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-timeline-down' -Problem 'watch-keys-timeline-down: within 3 s the ring is on*') -and @(Get-Records 'watch-keys-timeline-seek').Count -eq 1 -and $sim.backs.Count -eq 5
Report -Name 'timeline-down-stays' -Ok $ok -Detail $why

# The seek does not move the position (a player that ignores the key): the problem names the position, and the step runs on.
$sim = New-Sim -RightSkip 0
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran)"
$ok = $null -eq $r.thrown -and @($sim.problems | Where-Object { $_ -like 'watch-keys-timeline-right: t went from *' }).Count -eq 1
Report -Name 'timeline-no-seek' -Ok $ok -Detail $why

# Ticket 13.9: down after the panel puts the ring on play/pause (nothing is remembered): the step stops before any OK of the side panels.
$sim = New-Sim
$sim.memoryOff = $true
$r = Invoke-Step
$keysAfterDown = $sim.actions.Count - ($sim.actions.LastIndexOf('down') + 1)
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), Backs $($sim.backs.Count), OKs $(@($sim.actions | Where-Object { $_ -ceq 'ok' }).Count), keys after down $keysAfterDown"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-j5-memory' -Problem 'watch-keys-j5-memory: within 3 s the ring is on*') -and $sim.backs.Count -eq 2 -and $keysAfterDown -eq 0 -and $sim.sideOk -eq 0 -and $sim.barClicks -eq 0 -and @($sim.actions | Where-Object { $_ -ceq 'ok' }).Count -eq 2
Report -Name 'memory-not-kept' -Ok $ok -Detail $why

# The keys of the timeline are no use of it: down after (9) rings the last button, not the timeline, and the step stops before Back.
$sim = New-Sim
$sim.memoryTimelineOff = $true
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), Backs $($sim.backs.Count), records $(@(Get-Records 'watch-keys-memory-timeline').Count)"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-memory-timeline' -Problem 'watch-keys-memory-timeline: within 3 s the ring is on*') -and $sim.backs.Count -eq 6 -and @(Get-Records 'watch-keys-memory-back').Count -eq 0 -and @(Get-Records 'watch-keys-memory-timeline')[0].ringUia -ceq 'control-volume-high'
Report -Name 'memory-timeline-not-kept' -Ok $ok -Detail $why

# The Back of (32) leaves the ring on the timeline: the step stops, with the problem named.
$sim = New-Sim
$sim.onKey = { param($Sim, $Kind, $N) if ($Kind -ceq 'back' -and $Sim.backs.Count -eq 6) { $Sim.hidesBar = $false } }
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), Backs $($sim.backs.Count)"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-memory-back' -Problem 'watch-keys-memory-back: within 2 s a ring stays*') -and $sim.backs.Count -eq 7
Report -Name 'memory-back-ring-stays' -Ok $ok -Detail $why

# DW-147: a skip button with the ring on it at the start. The one OK of the run reaches the button (`prompt`), the guard stops it, the product sends no key.
$sim = New-Sim -T 12
Show-Prompt $sim
$sim.promptRinged = $true
$r = Invoke-Step
$r5 = @(Get-Records 'watch-keys-r5')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', reason '$($r.notApplicable)', r5 $($r5.Count), actions [$($sim.actions -join ',')], stopped $($sim.stopped), trusted $($sim.dispatched.Count)"
$ok = $null -eq $r.thrown -and $sim.problems.Count -eq 0 -and $r5.Count -eq 1 -and $r5[0].checked -eq $true -and $r5[0].stoppedBefore -eq 0 -and $r5[0].stoppedAfter -eq 1 -and $r5[0].dispatched -eq 0 -and ($r5[0].targets -join ',') -ceq 'prompt' -and $r5[0].ringAfter -eq $true -and "$($r.notApplicable)" -like '*R5 checked: OK clicked player-skip-intro with no trusted key*'
$ok = $ok -and $script:watchR5.checked -eq $true -and $script:watchR5.uia -ceq 'player-skip-intro' -and @(Get-Records 'watch-keys-not-applicable').Count -eq 1 -and @(Get-Records 'watch-keys-not-applicable')[0].stopped -eq 1
Report -Name 'r5-pass' -Ok $ok -Detail $why

# The product sends Space at that OK: the one problem of R5.
$sim = New-Sim -T 12
Show-Prompt $sim
$sim.promptRinged = $true
$sim.onKey = { param($Sim, $Kind, $N) if ($Kind -ceq 'ok') { Send-Trusted $Sim 'Space' } }
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', r5 $(@(Get-Records 'watch-keys-r5').Count)"
$ok = $null -eq $r.thrown -and @($sim.problems).Count -eq 1 -and $sim.problems[0] -like 'watch-keys-r5: trustedKeyDispatched x1 after OK on player-skip-intro*' -and @(Get-Records 'watch-keys-r5')[0].dispatched -eq 1
Report -Name 'r5-key' -Ok $ok -Detail $why

# No ring on the button: no OK.
$sim = New-Sim -T 12
Show-Prompt $sim
$r = Invoke-Step
$r5 = @(Get-Records 'watch-keys-r5')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', r5 $($r5.Count), actions $($sim.actions.Count), reason '$($r.notApplicable)'"
$ok = $null -eq $r.thrown -and $sim.problems.Count -eq 0 -and $sim.actions.Count -eq 0 -and $r5.Count -eq 1 -and $r5[0].checked -eq $false -and "$($r5[0].skipped)" -like 'no ring on the button*' -and "$($r.notApplicable)" -like '*R5 not checked: no ring on the button*'
Report -Name 'r5-no-ring' -Ok $ok -Detail $why

# The ring of the bar stands: OK would belong to the bar, so none goes out.
$sim = New-Sim -T 12
$sim.barRing = 0
Show-Prompt $sim
$sim.promptRinged = $true
$r = Invoke-Step
$r5 = @(Get-Records 'watch-keys-r5')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', r5 $($r5.Count), actions $($sim.actions.Count)"
$ok = $null -eq $r.thrown -and $sim.problems.Count -eq 0 -and $sim.actions.Count -eq 0 -and $r5.Count -eq 1 -and $r5[0].checked -eq $false -and "$($r5[0].skipped)" -like '*bar has the ring*'
Report -Name 'r5-bar-ring' -Ok $ok -Detail $why

# DW-146: the next-episode button shows during the wait of part e (the first right of the playing video with no ring and no panel).
$sim = New-Sim
$sim.onKey = { param($Sim, $Kind, $N) if ($Kind -ceq 'right' -and -not $Sim.paused -and $null -eq $Sim.barRing -and -not $Sim.panel -and $null -eq $Sim.side -and -not $Sim.onTimeline -and $null -eq $Sim.prompt) { $Sim.pending = 'next-episode-seamless-button-draining' } }
$r = Invoke-Step
$na = @(Get-Records 'watch-keys-not-applicable')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), records $($na.Count), last key '$($sim.actions[$sim.actions.Count - 1])', polls $($sim.waitPolls), browse $($sim.browse.Count)"
$ok = $null -eq $r.thrown -and $sim.problems.Count -eq 0 -and $r.ran -eq $false -and $na.Count -eq 1 -and $na[0].at -ceq 'watch-keys-playing-right-assert' -and $na[0].uia -ceq 'next-episode-seamless-button-draining' -and $null -eq $na[0].returnPresses -and "$($na[0].returnSkipped)".Length -gt 0 -and $na[0].leftAfterMs -eq 100
$ok = $ok -and $sim.actions[$sim.actions.Count - 1] -ceq 'right' -and $sim.waitPolls -eq 1 -and $sim.browse.Count -eq 1 -and $sim.keydownZeroed -eq 1 -and $sim.keydownAtBrowse -eq 0
Report -Name 'next-in-playing-wait' -Ok $ok -Detail $why

# The button shows while right is held: the key is released at once, the series is not judged, no key after the release.
$sim = New-Sim
$sim.onHold = { param($Sim) $Sim.pending = 'next-episode-seamless-button-draining' }
$r = Invoke-Step
$na = @(Get-Records 'watch-keys-not-applicable')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), records $($na.Count), actions $($sim.actions.Count), after release $($sim.afterKeyUp), browse $($sim.browse.Count)"
$ok = $null -eq $r.thrown -and $sim.problems.Count -eq 0 -and $r.ran -eq $false -and $na.Count -eq 1 -and $na[0].at -ceq 'watch-keys-held' -and $na[0].uia -ceq 'next-episode-seamless-button-draining' -and $null -eq $na[0].returnPresses -and $na[0].leftAfterMs -eq 100
$ok = $ok -and $sim.afterKeyUp -gt 0 -and $sim.actions.Count -eq $sim.afterKeyUp -and @(Get-Records 'watch-keys-held-series').Count -eq 0 -and $sim.browse.Count -eq 1 -and $sim.keydownAtBrowse -eq 0
# Review of 13.10: both loops end at the read that saw the button; the other three reads are R5 (no skip button, so no OK) and the exit (position, `leftAfterMs`).
$why += ", probe reads with the button $($sim.probePolls)"
$ok = $ok -and $sim.probePolls -eq 4
Report -Name 'next-in-held' -Ok $ok -Detail $why

# The skip button of the paused left, then the next-episode button during the way back: the loop stops with no further key.
$sim = New-Sim -T 94.1 -LeftSkip -20
$sim.onKey = {
    param($Sim, $Kind, $N)
    if ($Kind -ceq 'left' -and $N -eq 1) { $Sim.t += $Sim.leftSkip; Show-Prompt $Sim; $Sim.skip = $true }
    if ($Kind -ceq 'right' -and $Sim.prompt -ceq 'player-skip-intro' -and $null -eq $Sim.nextAt) { $Sim.pending = 'next-episode-seamless-button-draining' }
}
$r = Invoke-Step
$na = @(Get-Records 'watch-keys-not-applicable')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), records $($na.Count), rights $($sim.presses['right']), last key '$($sim.actions[$sim.actions.Count - 1])', browse $($sim.browse.Count)"
$ok = $null -eq $r.thrown -and $sim.problems.Count -eq 0 -and $r.ran -eq $false -and $na.Count -eq 1 -and $na[0].uia -ceq 'player-skip-intro' -and $na[0].returnPresses -eq 1 -and $null -eq $na[0].returnOffset -and "$($na[0].returnSkipped)" -like 'next-episode button on the way back*' -and $null -ne $na[0].exitOffset -and $na[0].leftAfterMs -eq 100
$ok = $ok -and $sim.presses['right'] -eq 2 -and $sim.actions[$sim.actions.Count - 1] -ceq 'right' -and $sim.browse.Count -eq 1 -and $sim.keydownZeroed -eq 1 -and $sim.keydownAtBrowse -eq 0
Report -Name 'next-in-way-back' -Ok $ok -Detail $why

# The exit comes late: the countdown of the button may have started the next episode.
$sim = New-Sim -T 94.1 -LeftSkip -20
$sim.nextMsValue = 6000
$sim.onKey = { param($Sim, $Kind, $N) if ($Kind -ceq 'left' -and $N -eq 1) { $Sim.t += $Sim.leftSkip; Show-Prompt $Sim 'next-episode-seamless-button-draining'; $Sim.skip = $true } }
$r = Invoke-Step
$na = @(Get-Records 'watch-keys-not-applicable')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', records $($na.Count)"
$ok = $null -eq $r.thrown -and @($sim.problems).Count -eq 1 -and $sim.problems[0] -ceq 'watch-keys-next-late: left 6000 ms after the next-episode button, its countdown is 5-10 s' -and $na.Count -eq 1 -and $na[0].leftAfterMs -eq 6000
Report -Name 'next-late' -Ok $ok -Detail $why

# D5: the way back ends in a read 9.95 s from t0 and the video plays on, so the read after the wait is 10.05 s away: no problem.
$sim = New-Sim
$sim.driftAfterBack = $true
$sim.onRelease = { param($Sim) $Sim.t = 3268 + 9.95 }
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), offset $($r.watchKeys.returnOffset), after $($r.watchKeys.returnOffsetAfter), presses $($r.watchKeys.returnPresses)"
$ok = $null -eq $r.thrown -and $sim.problems.Count -eq 0 -and $r.ran -eq $true -and $r.watchKeys.returnPresses -eq 0 -and $r.watchKeys.returnOffset -eq 9.95 -and $r.watchKeys.returnOffsetAfter -eq 10.05
Report -Name 'way-back-playing' -Ok $ok -Detail $why

# DW-156: the arrow reaches the page (a trusted key, a keydown) and the player does not seek: one problem with the outcome, one record, no second arrow.
$sim = New-Sim
$sim.onKey = { param($Sim, $Kind, $N) if ($Kind -ceq 'left' -and $N -eq 1) { Send-Trusted $Sim 'ArrowLeft'; $Sim.skip = $true } }
$r = Invoke-Step
$leftRecord = @(Get-Records 'watch-keys-paused-left')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), records $($leftRecord.Count), outcome '$(if ($leftRecord.Count) { $leftRecord[0].outcome })'"
$ok = $null -eq $r.thrown -and @($sim.problems).Count -eq 1 -and $sim.problems[0] -like 'watch-keys-paused-left: t is *, expected from * to * (outcome no-seek)' -and $leftRecord.Count -eq 1 -and $leftRecord[0].outcome -ceq 'no-seek' -and $leftRecord[0].inTime -eq $false -and $leftRecord[0].dispatched -eq 1
$ok = $ok -and $sim.presses['left'] -ge 1 -and $leftRecord[0].before.t -eq $leftRecord[0].after.t -and $leftRecord[0].after.paused -eq $true
Report -Name 'paused-left-no-seek' -Ok $ok -Detail $why

# R5 keeps its OK back while a panel is open (OK would belong to the panel) and while a next-episode button is shown (review of 13.10).
$sim = New-Sim -T 12
$sim.panel = $true
Show-Prompt $sim
$sim.promptRinged = $true
$r = Invoke-Step
$r5 = @(Get-Records 'watch-keys-r5')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', r5 $($r5.Count), actions $($sim.actions.Count), skipped '$(if ($r5.Count) { $r5[0].skipped })'"
$ok = $null -eq $r.thrown -and $sim.actions.Count -eq 0 -and $r5.Count -eq 1 -and $r5[0].checked -eq $false -and "$($r5[0].skipped)" -like 'a panel is open*'
Report -Name 'r5-panel-open' -Ok $ok -Detail $why

# A skip button with the ring, and a next-episode button that shows before the OK of R5: no OK, and the way back stops at once.
$sim = New-Sim -T 12
Show-Prompt $sim
$sim.promptRinged = $true
$sim.pending = 'next-episode-seamless-button-draining'
$r = Invoke-Step
$r5 = @(Get-Records 'watch-keys-r5')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', r5 $($r5.Count), actions $($sim.actions.Count), skipped '$(if ($r5.Count) { $r5[0].skipped })', browse $($sim.browse.Count)"
$ok = $null -eq $r.thrown -and $sim.problems.Count -eq 0 -and $sim.actions.Count -eq 0 -and $r5.Count -eq 1 -and $r5[0].checked -eq $false -and "$($r5[0].skipped)" -like '*next-episode button is shown too*' -and $sim.browse.Count -eq 1
Report -Name 'r5-next-shown' -Ok $ok -Detail $why

# The next-episode button shows during the way back of the held series (after the key was released): no further key, the branch of that button.
$sim = New-Sim
# The guard stopped 2 clicks before: the record takes that count (and the position at the button) from the guard.
$sim.onRelease = { param($Sim) $Sim.t = 3268 + 40; $Sim.stopped = 2 }
$sim.onKey = { param($Sim, $Kind, $N) if ($Kind -ceq 'left' -and $Sim.afterKeyUp -gt 0 -and $null -eq $Sim.nextAt -and $null -eq $Sim.pending) { $Sim.pending = 'next-episode-seamless-button-draining' } }
$r = Invoke-Step
$na = @(Get-Records 'watch-keys-not-applicable')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), records $($na.Count), at '$(if ($na.Count) { $na[0].at })', stopped '$(if ($na.Count) { $na[0].stopped })', t '$(if ($na.Count) { $na[0].t })', last key '$($sim.actions[$sim.actions.Count - 1])', browse $($sim.browse.Count)"
$ok = $null -eq $r.thrown -and $sim.problems.Count -eq 0 -and $r.ran -eq $false -and $na.Count -eq 1 -and $na[0].at -ceq 'watch-keys-held-back' -and "$($na[0].uia)" -like 'next-episode-seamless-button*' -and $null -eq $na[0].returnPresses -and "$($na[0].returnSkipped)".Length -gt 0 -and $na[0].leftAfterMs -eq 100
$ok = $ok -and $na[0].stopped -eq 2 -and $null -ne $na[0].t
$ok = $ok -and $sim.actions[$sim.actions.Count - 1] -ceq 'left' -and $sim.browse.Count -eq 1 -and $sim.keydownZeroed -eq 1 -and $sim.keydownAtBrowse -eq 0
Report -Name 'next-in-held-back' -Ok $ok -Detail $why

# The guard is gone at the exit: the time since the button showed is unknown, which is a problem and not a silent pass.
$sim = New-Sim -T 94.1 -LeftSkip -20
$sim.nextMsValue = $null
$sim.onKey = { param($Sim, $Kind, $N) if ($Kind -ceq 'left' -and $N -eq 1) { $Sim.t += $Sim.leftSkip; Show-Prompt $Sim 'next-episode-seamless-button-draining'; $Sim.skip = $true } }
$r = Invoke-Step
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)'"
$ok = $null -eq $r.thrown -and @($sim.problems).Count -eq 1 -and $sim.problems[0] -like 'watch-keys-next-late: the guard state of the next-episode button is gone at the exit*'
Report -Name 'next-guard-gone' -Ok $ok -Detail $why

# DW-156: the other three outcomes of the arrow, each with its label in the record and in the problem.
function Test-LeftOutcome {
    param([string]$Name, [string]$Outcome, [scriptblock]$OnKey, [double]$LeftSkip = -15)
    $script:sim = New-Sim -LeftSkip $LeftSkip
    $script:sim.onKey = $OnKey
    $r = Invoke-Step
    $leftRecord = @(Get-Records 'watch-keys-paused-left')
    $why = "problems [$($script:sim.problems -join '; ')], thrown '$($r.thrown)', records $($leftRecord.Count), outcome '$(if ($leftRecord.Count) { $leftRecord[0].outcome })'"
    $ok = $null -eq $r.thrown -and $leftRecord.Count -eq 1 -and $leftRecord[0].outcome -ceq $Outcome -and $leftRecord[0].inTime -eq $false -and @($script:sim.problems | Where-Object { $_ -like "watch-keys-paused-left: t is *(outcome $Outcome)" }).Count -eq 1
    Report -Name $Name -Ok $ok -Detail $why
}
# No key reaches the page: no `trustedKeyDispatched`, `keydown` as before.
Test-LeftOutcome -Name 'paused-left-no-key' -Outcome 'no-key' -OnKey { param($Sim, $Kind, $N) if ($Kind -ceq 'left' -and $N -eq 1) { $Sim.skip = $true } }
# The key arrives and the video plays on.
Test-LeftOutcome -Name 'paused-left-played-on' -Outcome 'played-on' -OnKey { param($Sim, $Kind, $N) if ($Kind -ceq 'left' -and $N -eq 1) { Send-Trusted $Sim 'ArrowLeft'; $Sim.paused = $false; $Sim.skip = $true } }
# A seek of 3 s: the position moved, but not into the bounds of a skip.
Test-LeftOutcome -Name 'paused-left-out-of-bounds' -Outcome 'out-of-bounds' -OnKey { param($Sim, $Kind, $N) } -LeftSkip -3

# Independent review of 13.10. R5 at a ringed skip button at the start, with one change at the OK each: the result in problems and record.
function Test-R5Fault {
    param([string]$Name, [scriptblock]$OnKey, [string[]]$Problems, [scriptblock]$Record)
    $script:sim = New-Sim -T 12
    Show-Prompt $script:sim
    $script:sim.promptRinged = $true
    $script:sim.onKey = $OnKey
    $r = Invoke-Step
    $r5 = @(Get-Records 'watch-keys-r5')
    $why = "problems [$($script:sim.problems -join '; ')], thrown '$($r.thrown)', r5 $($r5.Count)"
    $ok = $null -eq $r.thrown -and ($script:sim.problems -join '|') -ceq ($Problems -join '|') -and $r5.Count -eq 1 -and $r5[0].checked -eq $true -and (& $Record $r5[0])
    Report -Name $Name -Ok $ok -Detail $why
}
# A late arrow of a held series of f comes in after the mark: OK sent no key, so no problem.
Test-R5Fault -Name 'r5-late-arrow' -OnKey { param($Sim, $Kind, $N) if ($Kind -ceq 'ok') { Send-Trusted $Sim 'ArrowRight' } } -Problems @() -Record { param($x) $x.dispatched -eq 0 }
# OK does not reach the button: the guard stops nothing and no result names `prompt`.
Test-R5Fault -Name 'r5-not-stopped' -OnKey { param($Sim, $Kind, $N) if ($Kind -ceq 'ok') { $Sim.skip = $true } } -Problems @('watch-keys-r5: the guard stopped 0 click(s) after OK on player-skip-intro, expected 1', 'watch-keys-r5: pageActionResult target [] after OK on player-skip-intro, expected prompt') -Record { param($x) $x.stoppedAfter -eq 0 }
# The ring leaves the button at the OK.
Test-R5Fault -Name 'r5-ring-lost' -OnKey { param($Sim, $Kind, $N) if ($Kind -ceq 'ok') { $Sim.promptRinged = $false } } -Problems @('watch-keys-r5: the ring is not on player-skip-intro after OK') -Record { param($x) $x.ringAfter -eq $false }
# The guard cannot be read after the OK: a problem, and null (not a count) in the record.
Test-R5Fault -Name 'r5-guard-gone-after-ok' -OnKey { param($Sim, $Kind, $N) if ($Kind -ceq 'ok') { $Sim.guardThrows = $true } } -Problems @('watch-keys-r5: the guard could not be read after OK on player-skip-intro') -Record { param($x) $null -eq $x.stoppedAfter }

# During the 2 s wait of R5 for the ring (the second read of the driver's view) a next-episode button shows, or the guard cannot be read: no OK.
function Test-R5BeforeOk {
    param([string]$Name, [scriptblock]$OnSecondDom, [string]$Skipped, [string]$ReturnSkipped)
    $script:sim = New-Sim -T 12
    Show-Prompt $script:sim
    $script:sim.promptRinged = $true
    $script:sim.domReads = 0
    $script:sim.onSecondDom = $OnSecondDom
    $script:sim.onDom = { param($Sim) $Sim.domReads++; if ($Sim.domReads -eq 2) { & $Sim.onSecondDom $Sim } }
    $r = Invoke-Step
    $r5 = @(Get-Records 'watch-keys-r5')
    $na = @(Get-Records 'watch-keys-not-applicable')
    $why = "problems [$($script:sim.problems -join '; ')], thrown '$($r.thrown)', r5 $($r5.Count), skipped '$(if ($r5.Count) { $r5[0].skipped })', actions $($script:sim.actions.Count), returnSkipped '$(if ($na.Count) { $na[0].returnSkipped })'"
    $ok = $null -eq $r.thrown -and $script:sim.problems.Count -eq 0 -and $script:sim.actions.Count -eq 0 -and $r5.Count -eq 1 -and $r5[0].checked -eq $false -and "$($r5[0].skipped)" -ceq $Skipped -and $na.Count -eq 1 -and "$($na[0].returnSkipped)" -like $ReturnSkipped -and $script:sim.browse.Count -eq 1
    Report -Name $Name -Ok $ok -Detail $why
}
Test-R5BeforeOk -Name 'r5-next-in-ring-wait' -OnSecondDom { param($Sim) $Sim.nextAt = 1.0; $Sim.nextT = $Sim.t } -Skipped 'the next-episode button is shown too' -ReturnSkipped 'next-episode button on the way back*'
Test-R5BeforeOk -Name 'r5-guard-gone-before-ok' -OnSecondDom { param($Sim) $Sim.guardThrows = $true } -Skipped 'the guard could not be read before OK' -ReturnSkipped ''

# DW-146 on the way back of the timeline (ticket 13.8, (29)): the button shows after the last assertion of the left key, so the way back meets it.
$sim = New-Sim
$sim.onKey = { param($Sim, $Kind, $N) if ($Kind -ceq 'left' -and $Sim.onTimeline -and $null -eq $Sim.nextAt -and $null -eq $Sim.pending) { $Sim.pending = 'next-episode-seamless-button-draining'; $Sim.pendingAfter = 2 } }
$r = Invoke-Step
$na = @(Get-Records 'watch-keys-not-applicable')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', ran $($r.ran), records $($na.Count), at '$(if ($na.Count) { $na[0].at })', seek records $(@(Get-Records 'watch-keys-timeline-seek').Count), last key '$($sim.actions[$sim.actions.Count - 1])', browse $($sim.browse.Count)"
$ok = $null -eq $r.thrown -and $sim.problems.Count -eq 0 -and $r.ran -eq $false -and $na.Count -eq 1 -and $na[0].at -ceq 'watch-keys-timeline-restore' -and "$($na[0].uia)" -like 'next-episode-seamless-button*' -and $na[0].leftAfterMs -eq 100
$ok = $ok -and @(Get-Records 'watch-keys-timeline-seek').Count -eq 0 -and $sim.actions[$sim.actions.Count - 1] -ceq 'left' -and $sim.browse.Count -eq 1 -and $sim.keydownAtBrowse -eq 0
Report -Name 'next-in-timeline-back' -Ok $ok -Detail $why

# DW-146 in the 5 s waits of c: the paused right reaches the page, the player does not seek, and the button shows. The wait ends at that read.
$sim = New-Sim
$sim.onKey = { param($Sim, $Kind, $N) if ($Kind -ceq 'right' -and $Sim.paused -and $N -eq 1) { Send-Trusted $Sim 'ArrowRight'; $Sim.skip = $true; $Sim.pending = 'next-episode-seamless-button-draining' } }
$r = Invoke-Step
$na = @(Get-Records 'watch-keys-not-applicable')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', records $($na.Count), at '$(if ($na.Count) { $na[0].at })', polls $($sim.waitPolls), browse $($sim.browse.Count)"
$ok = $null -eq $r.thrown -and $sim.problems.Count -eq 0 -and $na.Count -eq 1 -and $na[0].at -ceq 'watch-keys-paused-right-assert' -and $na[0].leftAfterMs -eq 100 -and $sim.waitPolls -eq 1 -and $sim.browse.Count -eq 1
Report -Name 'next-in-paused-wait' -Ok $ok -Detail $why

# A panel stop with the ring of the bar standing, and a next-episode button: no 8 s wait for the ring, the exit is timed (`leftAfterMs`).
$sim = New-Sim
$sim.opens = $false
$sim.barExpires = $false
$sim.nextAtStop = $true
$r = Invoke-Step
$stopped = @(Get-Records 'watch-keys-stopped')
$why = "problems [$($sim.problems -join '; ')], thrown '$($r.thrown)', stopped $($stopped.Count), returnSkipped '$(if ($stopped.Count) { $stopped[0].returnSkipped })', probe reads with the button $($sim.probePolls), leftAfterMs '$(if ($stopped.Count) { $stopped[0].leftAfterMs })'"
$ok = (Test-PanelStop -Result $r -At 'watch-keys-panel-open' -Problem 'watch-keys-panel-open: within 5 s no open panel*') -and "$($stopped[0].returnSkipped)" -like 'the bar still has the ring*' -and $stopped[0].leftAfterMs -eq 100 -and $sim.probePolls -eq 2 -and $sim.barClicks -eq 0 -and $sim.backs.Count -eq 0
Report -Name 'panel-stop-next' -Ok $ok -Detail $why

# Backlog-54 (DW-500): every reason that the runs above left goes through the real rule of the STEP line, Get-PartialStepReason of verdict.ps1 (read from its AST).
$verdictAst = [System.Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot 'check-netflix-dpad\verdict.ps1'), [ref]$null, [ref]$null)
$ruleDefinitions = @($verdictAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ceq 'Get-PartialStepReason' }, $true))
$found = New-Object System.Collections.Generic.List[string]
if ($ruleDefinitions.Count -ne 1) { $found.Add("$($ruleDefinitions.Count) definitions of Get-PartialStepReason in verdict.ps1, expected 1") }
else {
    . ([scriptblock]::Create($ruleDefinitions[0].Extent.Text))
    $texts = @($notApplicableTexts | Select-Object -Unique)
    if ($texts.Count -eq 0) { $found.Add('no reason was collected') }
    foreach ($text in $texts) {
        $reason = Get-PartialStepReason -Step '14' -WatchKeysNotApplicable $text
        if ($reason -cne 'no-content') { $found.Add("'$text' gives the reason '$reason', expected no-content") }
    }
}
Report -Name 'not-applicable-texts' -Ok ($found.Count -eq 0) -Detail ($found -join '; ')

$names = 'no-prompt', 'prompt-at-start', 'prompt-midway', 'ring-no-prompt', 'new-document', 'next-episode', 'other-exception', 'bar-not-shown', 'bar-ring-stuck', 'bar-ring-stays', 'bar-ring-stays-at-end', 'panel-back-no-ring', 'next-click-stopped', 'panel-not-opened', 'bar-ring-stays-after-stop', 'panel-stays-open', 'panel-stays-open-far', 'panel-state-unknown', 'panel-ring-off', 'panel-click-stopped', 'panel-guard-unreadable', 'panel-closed-in-walk', 'panel-selected-last', 'controls-in-dom', 'speed-not-opened', 'speed-not-held', 'speed-ring-off', 'speed-rate-changed', 'speed-back-no-ring', 'episodes-skipped', 'episodes-not-opened', 'episodes-ring-off', 'side-panels-whole', 'volume-not-opened', 'volume-mute-toggled', 'volume-not-held', 'volume-restored', 'volume-low-first-up', 'volume-click-stopped', 'timeline-pointer-stopped', 'timeline-not-reached', 'timeline-down-stays', 'timeline-no-seek', 'memory-not-kept', 'memory-timeline-not-kept', 'memory-back-ring-stays', 'r5-pass', 'r5-key', 'r5-no-ring', 'r5-bar-ring', 'next-in-playing-wait', 'next-in-held', 'next-in-way-back', 'next-late', 'way-back-playing', 'paused-left-no-seek', 'r5-panel-open', 'r5-next-shown', 'next-in-held-back', 'next-guard-gone', 'paused-left-no-key', 'paused-left-played-on', 'paused-left-out-of-bounds', 'r5-late-arrow', 'r5-not-stopped', 'r5-ring-lost', 'r5-guard-gone-after-ok', 'r5-next-in-ring-wait', 'r5-guard-gone-before-ok', 'next-in-timeline-back', 'next-in-paused-wait', 'panel-stop-next', 'not-applicable-texts'
if ($BreakCase.Length -gt 0 -and $names -cnotcontains $BreakCase) { Report -Name "break-case $BreakCase" -Ok $false -Detail 'no case of that name' }

if ($failures -gt 0) { Write-Host "FAILED: $failures case(s)"; exit 1 }
Write-Host 'All watch-keys prompt cases passed.'
exit 0
