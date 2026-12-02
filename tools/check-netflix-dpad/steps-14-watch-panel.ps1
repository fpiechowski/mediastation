<#
    Functions of step 14 of tools/check-netflix-dpad.ps1 for the control bar and the panels of /watch (tickets 12.9, 13.6 and 13.7):
    `Test-WatchPanel` (the way down, right, OK, the walk, Back, Back of part c), `Test-WatchSidePanel` (the speed and episode panels, steps
    (10) to (19)), `Send-WatchBack`, `Get-GuardCounts` and `Get-BarSlot`. Ticket 13.8 adds steps (20) to (30), the volume panel and the
    timeline, which `Test-WatchPanel` calls from steps-14-watch-levels.ps1. Ticket 13.9 adds (8b) and (8c), Back and down with the ring back
    on the control used last (J5 step 6), here, and (31) and (32), the memory of the timeline, in steps-14-watch-levels.ps1.
    The check dot-sources this file inside its try, right before steps-14-watch-keys.ps1, which calls them; the description of the step
    is at the top of that file. Split from it for its line limit (check-dpad-verdict.ps1, case split-files).
#>
if ($MyInvocation.InvocationName -ne '.') { throw 'steps-14-watch-panel.ps1 is dot-sourced by tools/check-netflix-dpad.ps1; run that script.' }
# The row of buttons of the control bar that take a ring (W10, ticket 13.6; the seek buttons since backlog-28), by the start of their `data-uia`, in the order of the bar.
$script:WatchBarRow = @('control-play-pause-', 'control-back10', 'control-forward10', 'control-volume-', 'control-next', 'control-episodes', 'control-audio-subtitle', 'control-speed')

function Get-BarSlot {
    # The place of a ringed control in the row of the bar, or -1 for no ring and for a control outside the row.
    param($Uia)
    if ([string]::IsNullOrEmpty([string]$Uia)) { return -1 }
    for ($slot = 0; $slot -lt $script:WatchBarRow.Count; $slot++) { if (([string]$Uia).StartsWith($script:WatchBarRow[$slot], [StringComparison]::Ordinal)) { return $slot } }
    return -1
}

function Get-GuardCounts {
    # What the guard stopped since it went in: a click on a panel item, a click on `control-next` and, from ticket 13.8, a click on the volume button and the pointer in the timeline. `$null` when its state cannot be read.
    try { $state = (Invoke-PageEvaluate -Expression $WatchPromptStateExpression) | ConvertFrom-Json } catch { return $null }
    if ($null -eq $state -or $null -eq $state.panelStopped) { return $null }
    return [pscustomobject]@{ panelStopped = [int]$state.panelStopped; nextStopped = $(if ($null -ne $state.nextStopped) { [int]$state.nextStopped } else { 0 }); volumeStopped = $(if ($null -ne $state.volumeStopped) { [int]$state.volumeStopped } else { 0 }); timelineStopped = $(if ($null -ne $state.timelineStopped) { [int]$state.timelineStopped } else { 0 }) }
}

function Send-WatchBack {
    # One Back to the page and what came of it: the probe before and after, the answers counted from before the press, and the wait of
    # `$Settled` (a scriptblock over `Get-WatchProbe`) for up to `$Seconds`.
    param($App, [string]$Step, [scriptblock]$Settled, [double]$Seconds)
    $before = Get-WatchProbe
    $screensMark = Get-Count -App $App -Msg 'pageScreen'
    $deliveredMark = Get-Count -App $App -Msg 'pageBackDelivered'
    $backMark = Get-Count -App $App -Msg 'pageBackResult'
    $dispatchedMark = Get-Count -App $App -Msg 'trustedKeyDispatched'
    Save-WatchDom -Stage "$Step-before"
    Assert-NoWatchPrompt -Step "$Step-before"
    Note "injected back, $Step"
    Send-Key -Vk $vks['back']
    [void](Wait-For -Seconds 5 -Condition { (Get-Count -App $App -Msg 'pageBackResult') -gt $backMark -and (Get-Count -App $App -Msg 'pageBackDelivered') -gt $deliveredMark })
    $inTime = Wait-For -Seconds $Seconds -Condition $Settled
    $after = Get-WatchProbe
    Save-WatchDom -Stage "$Step-after"
    return [pscustomobject]@{
        before = $before; after = $after; settled = $inTime
        handled = @(Get-RunEntries -ProcessId $App.Id -Msg 'pageBackResult' | Select-Object -Skip $backMark | ForEach-Object { $_.data.handled })
        delivered = (Get-Count -App $App -Msg 'pageBackDelivered') - $deliveredMark
        screens = (Get-Count -App $App -Msg 'pageScreen') - $screensMark
        dispatched = (Get-Count -App $App -Msg 'trustedKeyDispatched') - $dispatchedMark
        guard = Get-GuardCounts
    }
}

function Move-WatchBarTo {
    # Keys along the row until the ring stands on `$Uia`, at most `$Max` presses. Each key must change the ring: a key that does nothing is a
    # stop, because OK on any other control must never be sent (`control-next` would start another episode).
    param([scriptblock]$Press, [string]$Key, [string]$Uia, [int]$Max, [string]$Step)
    $at = Get-WatchProbe
    for ($n = 1; $n -le $Max -and $at.ringUia -cne $Uia; $n++) {
        $previous = $at.ringUia
        $target = & $Press $Key "$Step-$n"
        [void](Wait-For -Seconds 3 -Condition { $uia = (Get-WatchProbe).ringUia; -not [string]::IsNullOrEmpty($uia) -and $uia -cne $previous })
        $at = Get-WatchProbe
        Assert-NoWatchPrompt -Step "$Step-$n-assert"
        if ($at.ringUia -ceq $previous -or (Get-BarSlot $at.ringUia) -lt 0) {
            Problem "${Step}-${n}: the ring is on '$($at.ringUia)' after $Key from '$previous', expected the next control of the row"
            Stop-WatchPanel -At $Step -Reason "the ring did not move to $Uia, so the step stops before OK"
        }
        if ($target -cne 'ring') { Problem "${Step}-${n}: pageActionResult [$target], expected [ring]" }
    }
    if ($at.ringUia -cne $Uia) {
        Problem "${Step}: the ring is on '$($at.ringUia)' after $Max presses of $Key, expected $Uia"
        Stop-WatchPanel -At $Step -Reason "the ring did not reach $Uia, so the step stops before OK"
    }
    return $at
}

function Test-WatchSideKind {
    # One panel of steps (10) to (19), by its `$Kind` (name, button, route key, walk keys, ring tests): the way to its button, OK, the ring
    # in the panel, 3 s without a key (`panelHeld`: Netflix keeps a panel that the pointer opened while the bar is held, AD-6), a walk and
    # back that picks nothing, and Back to its button. The only OK is the one on the button of the bar: the guard stops a click, a
    # `pointerdown` or a `mousedown` on a speed or an item of the episode panel and counts it in `panelStopped`.
    param($App, [scriptblock]$Press, $Kind, [double]$Rate, [double]$T)
    $name = $Kind.name
    # Each part ends with a problem and the marker when the panel is not what the next key needs: Back without a panel hides the bar, and
    # the second one leaves the player.
    $at = Move-WatchBarTo -Press $Press -Key $Kind.route -Uia $Kind.button -Max 2 -Step "watch-keys-$name-bar"
    $resultsMark = Get-Count -App $App -Msg 'pageActionResult'
    Press-WatchKeyDom -App $App -Key 'ok' -Step "watch-keys-$name-ok"
    $opened = Wait-For -Seconds 5 -Condition { $p = Get-WatchProbe; $p.panelKind -ceq $name -and $p.insetRings -eq 1 }
    $open = Get-WatchProbe
    $openTargets = @(Get-ActionTargetsAfter -App $App -Before $resultsMark)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "watch-keys-$name-open"; before = $at; after = $open; targets = $openTargets; seasonShown = $open.seasonShown; episodeShown = $open.episodeShown })
    Assert-NoWatchPrompt -Step "watch-keys-$name-open-assert"
    if (-not $opened) {
        Problem "watch-keys-${name}-open: within 5 s no open $name panel with one inset ring: panel kind '$($open.panelKind)', inset rings $($open.insetRings)"
        Stop-WatchPanel -At "watch-keys-$name-open" -Reason "the $name panel did not open, so the step stops before Back"
    }
    if (-not (& $Kind.atStart $open.panelRing)) { Problem "watch-keys-${name}-open: the inset ring is on $($open.panelRing | ConvertTo-Json -Compress), expected $($Kind.startText)" }
    if ($open.rings -ne 0) { Problem "watch-keys-${name}-open: $($open.rings) outer rings" }
    if (($openTargets -join ',') -cne 'panel') { Problem "watch-keys-${name}-open: pageActionResult [$($openTargets -join ', ')], expected [panel]" }
    if (-not (Test-Near -Value $open.t -Target $T -Tolerance 0.5)) { Problem "watch-keys-${name}-open: t went from $T to $($open.t)" }
    if ($open.paused -ne $true) { Problem "watch-keys-${name}-open: the pause ended" }
    if ($open.rate -ne $Rate) { Problem "watch-keys-${name}-open: the speed went from $Rate to $($open.rate)" }
    Save-Evidence -Stage "watch-$name" -Window $window

    # 3 s without a key: the panel the pointer opened stands while the driver holds the bar (the measure of AD-6 "OK na kontrolce").
    Start-Sleep -Seconds 3
    $held = Get-WatchProbe
    $panelHeld = ($held.panelKind -ceq $name) -and ($held.insetRings -eq 1) -and (($held.panelRing | ConvertTo-Json -Compress) -ceq ($open.panelRing | ConvertTo-Json -Compress))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "watch-keys-$name-hold"; panelHeld = $panelHeld; after = $held })
    Assert-NoWatchPrompt -Step "watch-keys-$name-hold"
    if (-not $panelHeld) {
        Problem "watch-keys-${name}-hold: panelHeld is false: after 3 s the panel kind is '$($held.panelKind)', inset rings $($held.insetRings), ring $($held.panelRing | ConvertTo-Json -Compress) (D5 of ticket 13.7)"
        Stop-WatchPanel -At "watch-keys-$name-hold" -Reason "the $name panel did not stand 3 s while the bar was held, so the step stops before Back"
    }

    # The walk (W3), no OK: one key away and the other one back. At the end of its list a key is `none`, so the other one goes first.
    $away = $Kind.keys[0]
    $returnKey = $Kind.keys[1]
    $target = & $Press $away "watch-keys-$name-$away"
    if ($target -cne 'ring') {
        $away = $Kind.keys[1]
        $returnKey = $Kind.keys[0]
        $target = & $Press $away "watch-keys-$name-$away"
    }
    $moved = Get-WatchProbe
    if ($target -cne 'ring') { Problem "watch-keys-${name}-walk: pageActionResult [$target] for $away, expected [ring]" }
    if (-not (& $Kind.moved $moved.panelRing) -or $moved.insetRings -ne 1 -or $moved.rings -ne 0) { Problem "watch-keys-${name}-walk: after $away the inset ring is on $($moved.panelRing | ConvertTo-Json -Compress), inset rings $($moved.insetRings), outer rings $($moved.rings), expected $($Kind.movedText)" }
    $target = & $Press $returnKey "watch-keys-$name-$returnKey"
    $returned = Get-WatchProbe
    if ($target -cne 'ring') { Problem "watch-keys-${name}-walk: pageActionResult [$target] for $returnKey, expected [ring]" }
    if (-not (& $Kind.atStart $returned.panelRing) -or $returned.insetRings -ne 1 -or $returned.rings -ne 0) { Problem "watch-keys-${name}-walk: after $returnKey the inset ring is on $($returned.panelRing | ConvertTo-Json -Compress), expected $($Kind.startText)" }
    if ($returned.rate -ne $Rate) { Problem "watch-keys-${name}-walk: the speed went from $Rate to $($returned.rate)" }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "watch-keys-$name-walk"; keys = @($away, $returnKey); moved = $moved.panelRing; returned = $returned.panelRing; rate = $returned.rate })
    Assert-NoWatchPrompt -Step "watch-keys-$name-walk"
    if ((Get-WatchProbe).panelKind -cne $name) {
        Problem "watch-keys-${name}-walk: the panel closed during the walk"
        Stop-WatchPanel -At "watch-keys-$name-walk" -Reason "no $name panel, so the step stops before Back"
    }

    # Back (W5): the panel closes and the ring goes to its button on the bar; Back stays on /watch and the speed is as before.
    $result = Send-WatchBack -App $App -Step "watch-keys-$name-back" -Seconds 3 -Settled { $p = Get-WatchProbe; $null -eq $p.panelKind -and $p.insetRings -eq 0 -and $p.ringUia -ceq $Kind.button }
    $after = $result.after
    $panelStopped = if ($null -ne $result.guard) { $result.guard.panelStopped } else { $null }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "watch-keys-$name-back"; before = $result.before; after = $after; handled = $result.handled; delivered = $result.delivered; screens = $result.screens; panelStopped = $panelStopped; nextStopped = $(if ($null -ne $result.guard) { $result.guard.nextStopped } else { $null }); rate = $after.rate })
    Assert-NoWatchPrompt -Step "watch-keys-$name-back"
    if ($result.delivered -ne 1) { Problem "watch-keys-${name}-back: pageBackDelivered x$($result.delivered)" }
    if ($result.handled.Count -ne 1 -or $result.handled[0] -ne $true) { Problem "watch-keys-${name}-back: pageBackResult x$($result.handled.Count), handled [$($result.handled -join ', ')], expected True" }
    if ($result.screens -ne 0) { Problem "watch-keys-${name}-back: $($result.screens) new pageScreen, expected none: Back left /watch" }
    if ($result.dispatched -ne 0) { Problem "watch-keys-${name}-back: trustedKeyDispatched x$($result.dispatched)" }
    if (-not (Test-Near -Value $after.t -Target $T -Tolerance 0.5)) { Problem "watch-keys-${name}-back: t went from $T to $($after.t)" }
    if ($after.paused -ne $true) { Problem "watch-keys-${name}-back: the pause ended" }
    if ($after.rate -ne $Rate) { Problem "watch-keys-${name}-back: the speed went from $Rate to $($after.rate)" }
    if ($null -eq $result.guard) { Problem "watch-keys-${name}-back: the guard state could not be read" }
    elseif ($result.guard.panelStopped -ne 0) { Problem "watch-keys-${name}-back: the guard stopped $($result.guard.panelStopped) click(s) or pointer press(es) on a panel item" }
    elseif ($result.guard.nextStopped -ne 0) { Problem "watch-keys-${name}-back: the guard stopped $($result.guard.nextStopped) click(s) on control-next" }
    if (-not $result.settled) {
        if ($null -ne $after.panelKind -or $after.insetRings -ne 0) {
            Problem "watch-keys-${name}-back: within 3 s the panel is still there ('$($after.panelKind)') or rings stay (outer $($after.rings), inset $($after.insetRings))"
            Stop-WatchPanel -At "watch-keys-$name-back" -Reason "the $name panel did not close, so the step stops before OK"
        }
        Problem "watch-keys-${name}-back: the panel closed, but the ring is on '$($after.ringUia)' and not on $($Kind.button)"
        Stop-WatchPanel -At "watch-keys-$name-back" -Reason "the ring did not come back to $($Kind.button), so the step stops before the next Back"
    }
    return $panelHeld
}

function Test-WatchSidePanel {
    # Steps (10) to (19), ticket 13.7 (D7), after Back from the audio and subtitle panel with the ring on its button: the speed panel (to
    # `control-speed`, OK, the ring on the speed that is on, 3 s, a walk, Back) and the episode panel (to `control-episodes`, OK, the ring
    # on the episode that plays, 3 s, up and down, Back). A film has no `control-episodes`: `watch-keys-episodes-skipped`. No OK goes
    # anywhere but onto the button of a bar, and the speed of the account is the same before and after the step.
    param($App, [scriptblock]$Press, $Before)
    $rate = [double]$Before.rate
    $t = [double]$Before.t
    $speed = @{
        name = 'speed'; button = 'control-speed'; route = 'right'; keys = @('left', 'right')
        atStart = { param($r) $null -ne $r -and $r.kind -ceq 'speed' -and $r.active -eq $true }
        startText = 'the speed that is on'
        moved = { param($r) $null -ne $r -and $r.kind -ceq 'speed' -and $r.active -eq $false }
        movedText = 'another speed'
    }
    $episodes = @{
        name = 'episodes'; button = 'control-episodes'; route = 'left'; keys = @('up', 'down')
        atStart = { param($r) $null -ne $r -and $r.kind -ceq 'episodes' -and $r.uia -ceq 'episode-pane-item' -and $r.nowPlaying -eq $true }
        startText = 'the episode that plays'
        moved = { param($r) $null -ne $r -and $r.kind -ceq 'episodes' -and $r.nowPlaying -eq $false }
        movedText = 'another item of the list'
    }
    $heldSpeed = Test-WatchSideKind -App $App -Press $Press -Kind $speed -Rate $rate -T $t
    # (15) A film has no episodes button: the row has none, so the ring never reaches it and the part is skipped, not failed.
    $dom = $null
    try { $dom = (Invoke-PageEvaluate -Expression $WatchDomExpression) | ConvertFrom-Json } catch { $dom = $null }
    if ($null -ne $dom -and @($dom.controls) -contains 'control-speed' -and @($dom.controls) -notcontains 'control-episodes') {
        Note 'watch-keys-episodes: skipped, no control-episodes in the bar (a film)'
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-episodes-skipped'; reason = 'no control-episodes in the bar'; controls = @($dom.controls) })
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-panel-held'; speed = $heldSpeed; episodes = $null })
        return
    }
    $heldEpisodes = Test-WatchSideKind -App $App -Press $Press -Kind $episodes -Rate $rate -T $t
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-panel-held'; speed = $heldSpeed; episodes = $heldEpisodes })
}

function Test-WatchPanel {
    # Part c, tickets 12.9 and 13.6 (EXPERIENCE W1, W3, W5, W10, W11): down shows the control bar with the ring on play/pause, right moves
    # the ring along the row, 4 s without a key leave it where it is, left brings it back, right walks to the audio and subtitle button,
    # OK on it opens the panel, Back closes the panel and puts the ring on its button, and a second Back hides the bar and stays on
    # /watch. None of them changes `paused` or `t`, none is a trusted key or a `keydown`. The one OK of the way is the one on the audio and
    # subtitle button: an OK on `control-next` would start another episode on the real account, so every failure of the bar raises its
    # problem and throws the marker before any OK or Back, and the guard stops and counts a click on `control-next`.
    param($App)
    # The user's usual case: Netflix has hidden its idle controls, so down goes through the driver's wake of the player. Hidden is the
    # driver's own test (no `control-*` in the view), not "none shown", so `controlsHidden` proves which path down took.
    $controlsHidden = Wait-For -Seconds 10 -Condition {
        try { $dom = (Invoke-PageEvaluate -Expression $WatchDomExpression) | ConvertFrom-Json } catch { return $false }
        $null -ne $dom -and $dom.controlsInDom -eq $false
    }
    if (-not $controlsHidden) { Note 'watch-keys-down: the controls did not hide within 10 s, so down takes the visible bar' }
    $before = Get-WatchProbe
    $steps = New-Object System.Collections.Generic.List[object]
    $targets = New-Object System.Collections.Generic.List[string]
    # A key of the bar: the press with its checks, and the `target` of its `pageActionResult` ('' without one).
    $press = {
        param([string]$Key, [string]$Step)
        $mark = Get-Count -App $App -Msg 'pageActionResult'
        Press-WatchKeyDom -App $App -Key $Key -Step $Step
        $last = @(Get-ActionTargetsAfter -App $App -Before $mark)
        $targets.Add($last -join ',')
        return ($last -join ',')
    }
    $note = { param([string]$Key, $Probe) $steps.Add([ordered]@{ key = $Key; ringUia = $Probe.ringUia; barShown = $Probe.barShown; rings = $Probe.rings; insetRings = $Probe.insetRings; paused = $Probe.paused; t = $Probe.t }) }
    $saveBar = { Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-bar'; controlsHidden = $controlsHidden; before = $before; steps = $steps.ToArray(); targets = $targets.ToArray() }) }

    # (1) down shows the bar with the ring on play/pause (W1), an outer ring and no inset one.
    $target = & $press 'down' 'watch-keys-down'
    $shown = Wait-For -Seconds 3 -Condition { $p = Get-WatchProbe; (Get-BarSlot $p.ringUia) -eq 0 -and $p.rings -eq 1 -and $p.insetRings -eq 0 }
    $bar = Get-WatchProbe
    & $note 'down' $bar
    Assert-NoWatchPrompt -Step 'watch-keys-down-assert'
    if (-not $shown) {
        Problem "watch-keys-down: within 3 s no ring on play/pause: ring on '$($bar.ringUia)', outer rings $($bar.rings), inset rings $($bar.insetRings)"
        & $saveBar
        # Back without the bar is `history.back`: it would leave the player, and d to f would press keys off it on the real account.
        Stop-WatchPanel -At 'watch-keys-down' -Reason 'the bar did not show, so the step stops before Back'
    }
    if ($target -cne 'ring') { Problem "watch-keys-down: pageActionResult [$target], expected [ring]" }
    if (-not (Test-Near -Value $bar.t -Target $before.t -Tolerance 0.5)) { Problem "watch-keys-down: t went from $($before.t) to $($bar.t)" }
    if ($bar.paused -ne $true) { Problem 'watch-keys-down: the pause ended' }
    if ($bar.keydown -ne $before.keydown) { Problem "watch-keys-down: keydown went from $($before.keydown) to $($bar.keydown)" }
    Save-Evidence -Stage 'watch-bar' -Window $window

    # (2) right moves the ring to another control of the row (W10), (3) 4 s without a key leave it there and the bar shown (W11: the moves
    # of the driver hold the bar past the 2.5 s of Netflix), (4) left brings it back to play/pause.
    $from = $bar.ringUia
    # The 4 s are counted from the key, not from the end of its checks: the driver moves for 2.5 s after the key and Netflix hides the bar
    # 2.5-2.9 s after the last move, so the bar is gone about 5 s after the key and a read later than that is a false red (run 2, 2026-11-28).
    $keyClock = [System.Diagnostics.Stopwatch]::StartNew()
    $target = & $press 'right' 'watch-keys-bar-right'
    $moved = Wait-For -Seconds 3 -Condition { (Get-BarSlot (Get-WatchProbe).ringUia) -gt 0 }
    $second = Get-WatchProbe
    & $note 'right' $second
    Assert-NoWatchPrompt -Step 'watch-keys-bar-right-assert'
    if (-not $moved) {
        Problem "watch-keys-bar-right: the ring is on '$($second.ringUia)' after right from '$from', expected another control of the row"
        & $saveBar
        Stop-WatchPanel -At 'watch-keys-bar-right' -Reason 'the ring did not move along the row, so the step stops before OK and Back'
    }
    if ($target -cne 'ring') { Problem "watch-keys-bar-right: pageActionResult [$target], expected [ring]" }
    Start-Sleep -Milliseconds ([math]::Max(0, 4000 - [int]$keyClock.ElapsedMilliseconds))
    $held = Get-WatchProbe
    & $note 'hold' $held
    Assert-NoWatchPrompt -Step 'watch-keys-bar-hold'
    if ($held.ringUia -cne $second.ringUia -or $held.barShown -ne $true) {
        Problem "watch-keys-bar-hold: 4 s after the key the ring is on '$($held.ringUia)' (expected '$($second.ringUia)') and the bar is $(if ($held.barShown) { 'shown' } else { 'hidden' })"
        & $saveBar
        Stop-WatchPanel -At 'watch-keys-bar-hold' -Reason 'the ring or the bar did not hold, so the step stops before OK and Back'
    }
    $target = & $press 'left' 'watch-keys-bar-left'
    $back = $null
    [void](Wait-For -Seconds 3 -Condition { (Get-BarSlot (Get-WatchProbe).ringUia) -eq 0 })
    $back = Get-WatchProbe
    & $note 'left' $back
    Assert-NoWatchPrompt -Step 'watch-keys-bar-left-assert'
    if ((Get-BarSlot $back.ringUia) -ne 0) {
        Problem "watch-keys-bar-left: the ring is on '$($back.ringUia)' after left from '$($second.ringUia)', expected play/pause"
        & $saveBar
        Stop-WatchPanel -At 'watch-keys-bar-left' -Reason 'the ring did not come back to play/pause, so the step stops before OK and Back'
    }
    if ($target -cne 'ring') { Problem "watch-keys-bar-left: pageActionResult [$target], expected [ring]" }

    # (5) right, at most 6 times (-10 s, +10 s, volume, next episode, episodes, audio and subtitles), to the audio and subtitle button. Each key must change the ring: a key that does nothing is a stop,
    # because OK on any other control must never be sent (`control-next` would start another episode).
    $reached = $false
    $at = $back
    for ($press5 = 1; $press5 -le 6 -and -not $reached; $press5++) {
        $previous = $at.ringUia
        $target = & $press 'right' "watch-keys-bar-right-$press5"
        [void](Wait-For -Seconds 3 -Condition { $uia = (Get-WatchProbe).ringUia; -not [string]::IsNullOrEmpty($uia) -and $uia -cne $previous })
        $at = Get-WatchProbe
        & $note 'right' $at
        Assert-NoWatchPrompt -Step "watch-keys-bar-right-$press5-assert"
        if ($at.ringUia -ceq $previous -or (Get-BarSlot $at.ringUia) -lt 0) {
            Problem "watch-keys-bar-right-${press5}: the ring is on '$($at.ringUia)' after right from '$previous', expected the next control of the row"
            & $saveBar
            Stop-WatchPanel -At 'watch-keys-bar-right' -Reason "the ring did not move to the audio and subtitle button, so the step stops before OK and Back"
        }
        if ($target -cne 'ring') { Problem "watch-keys-bar-right-${press5}: pageActionResult [$target], expected [ring]" }
        $reached = $at.ringUia -ceq 'control-audio-subtitle'
    }
    if (-not $reached) {
        Problem "watch-keys-bar-walk: the ring is on '$($at.ringUia)' after 6 presses of right, expected control-audio-subtitle"
        & $saveBar
        Stop-WatchPanel -At 'watch-keys-bar-walk' -Reason 'the ring did not reach the audio and subtitle button, so the step stops before OK and Back'
    }
    & $saveBar

    # (6) OK on that button opens the panel (W1, ticket 12.9): the panel is open with one inset ring on the selected subtitle item, no outer ring.
    $resultsMark = Get-Count -App $App -Msg 'pageActionResult'
    Press-WatchKeyDom -App $App -Key 'ok' -Step 'watch-keys-panel-ok'
    $opened = Wait-For -Seconds 5 -Condition { $p = Get-WatchProbe; $p.panel -eq $true -and $p.insetRings -eq 1 }
    $open = Get-WatchProbe
    $openTargets = @(Get-ActionTargetsAfter -App $App -Before $resultsMark)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-panel-open'; before = $at; after = $open; targets = $openTargets })
    Assert-NoWatchPrompt -Step 'watch-keys-panel-open-assert'
    if (-not $opened) {
        Problem "watch-keys-panel-open: within 5 s no open panel with one inset ring: panel $($open.panel), inset rings $($open.insetRings)"
        # Back without a panel hides the bar, and a second one leaves the player: the step stops here instead.
        Stop-WatchPanel -At 'watch-keys-panel-open' -Reason 'the panel did not open, so the step stops before Back'
    }
    if ($null -eq $open.panelRing -or $open.panelRing.column -cne 'subtitle' -or $open.panelRing.selected -ne $true) { Problem "watch-keys-panel-open: the inset ring is on $($open.panelRing | ConvertTo-Json -Compress), expected the selected subtitle item" }
    if ($open.rings -ne 0) { Problem "watch-keys-panel-open: $($open.rings) outer rings" }
    if (-not (Test-Near -Value $open.t -Target $before.t -Tolerance 0.5)) { Problem "watch-keys-panel-open: t went from $($before.t) to $($open.t)" }
    if ($open.paused -ne $true) { Problem 'watch-keys-panel-open: the pause ended' }
    if ($open.keydown -ne $before.keydown) { Problem "watch-keys-panel-open: keydown went from $($before.keydown) to $($open.keydown)" }
    if (($openTargets -join ',') -cne 'panel') { Problem "watch-keys-panel-open: pageActionResult [$($openTargets -join ', ')], expected [panel]" }
    Save-Evidence -Stage 'watch-panel' -Window $window

    # (7) The walk (W3), no OK: each arrow moves the inset ring and is no trusted key (Press-WatchKeyDom checks that). A selection at the end of
    # its column (the account's choice) has nothing below it, so the walk goes up and back down there instead.
    $walk = New-Object System.Collections.Generic.List[object]
    $walkAway, $walkBack = if ($null -ne $open.panelRing -and $open.panelRing.last -eq $true) { 'up', 'down' } else { 'down', 'up' }
    foreach ($move in @(@{ key = $walkAway; column = 'subtitle'; selected = $false }, @{ key = $walkBack; column = 'subtitle'; selected = $true }, @{ key = 'left'; column = 'audio'; selected = $true }, @{ key = 'right'; column = 'subtitle'; selected = $true })) {
        Press-WatchKeyDom -App $App -Key $move.key -Step "watch-keys-panel-$($move.key)"
        $p = Get-WatchProbe
        $walk.Add([ordered]@{ key = $move.key; panelRing = $p.panelRing; insetRings = $p.insetRings; rings = $p.rings; paused = $p.paused; t = $p.t })
        if ($null -eq $p.panelRing -or $p.panelRing.column -cne $move.column -or $p.panelRing.selected -ne $move.selected) { Problem "watch-keys-panel-$($move.key): the inset ring is on $($p.panelRing | ConvertTo-Json -Compress), expected {column: $($move.column), selected: $($move.selected)}" }
        if ($p.insetRings -ne 1 -or $p.rings -ne 0) { Problem "watch-keys-panel-$($move.key): inset rings $($p.insetRings), outer rings $($p.rings), expected 1 and 0" }
        if (-not (Test-Near -Value $p.t -Target $before.t -Tolerance 0.5)) { Problem "watch-keys-panel-$($move.key): t went from $($before.t) to $($p.t)" }
        if ($p.paused -ne $true) { Problem "watch-keys-panel-$($move.key): the pause ended" }
    }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-panel-walk'; walk = $walk.ToArray() })
    Assert-NoWatchPrompt -Step 'watch-keys-panel-walk'
    if ((Get-WatchProbe).panel -ne $true) {
        Problem 'watch-keys-panel-walk: the panel closed during the walk'
        # The same reason as after OK: Back without a panel would hide the bar, and the next one would leave the player.
        Stop-WatchPanel -At 'watch-keys-panel-walk' -Reason 'no panel, so the step stops before Back'
    }

    # (8) Back (W5): the panel closes, the ring goes to its button on the bar, and Back stays on /watch.
    $result = Send-WatchBack -App $App -Step 'watch-keys-panel-back' -Seconds 3 -Settled { $p = Get-WatchProbe; $p.panel -eq $false -and $p.insetRings -eq 0 -and $p.ringUia -ceq 'control-audio-subtitle' }
    $after = $result.after
    $panelStopped = if ($null -ne $result.guard) { $result.guard.panelStopped } else { $null }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-panel-back'; before = $result.before; after = $after; handled = $result.handled; delivered = $result.delivered; screens = $result.screens; panelStopped = $panelStopped; nextStopped = $(if ($null -ne $result.guard) { $result.guard.nextStopped } else { $null }) })
    Assert-NoWatchPrompt -Step 'watch-keys-panel-back'
    if ($result.delivered -ne 1) { Problem "watch-keys-panel-back: pageBackDelivered x$($result.delivered)" }
    if ($result.handled.Count -ne 1 -or $result.handled[0] -ne $true) { Problem "watch-keys-panel-back: pageBackResult x$($result.handled.Count), handled [$($result.handled -join ', ')], expected True" }
    if ($result.screens -ne 0) { Problem "watch-keys-panel-back: $($result.screens) new pageScreen, expected none: Back left /watch" }
    if ($result.dispatched -ne 0) { Problem "watch-keys-panel-back: trustedKeyDispatched x$($result.dispatched)" }
    if (-not (Test-Near -Value $after.t -Target $result.before.t -Tolerance 0.5)) { Problem "watch-keys-panel-back: t went from $($result.before.t) to $($after.t)" }
    if ($after.paused -ne $true) { Problem 'watch-keys-panel-back: the pause ended' }
    if ($after.keydown -ne $result.before.keydown) { Problem "watch-keys-panel-back: keydown went from $($result.before.keydown) to $($after.keydown)" }
    if ($null -eq $result.guard) { Problem 'watch-keys-panel-back: the guard state could not be read' }
    elseif ($result.guard.panelStopped -ne 0) { Problem "watch-keys-panel-back: the guard stopped $($result.guard.panelStopped) click(s) on a panel item" }
    elseif ($result.guard.nextStopped -ne 0) { Problem "watch-keys-panel-back: the guard stopped $($result.guard.nextStopped) click(s) on control-next" }
    if (-not $result.settled) {
        if ($after.panel -ne $false -or $after.insetRings -ne 0) {
            Problem "watch-keys-panel-back: within 3 s the panel is still there ($($after.panel)) or rings stay (outer $($after.rings), inset $($after.insetRings))"
            # An OK of part d would choose an item of the open panel on the real account; the step stops here instead.
            Stop-WatchPanel -At 'watch-keys-panel-back' -Reason 'the panel did not close, so the step stops before OK'
        }
        Problem "watch-keys-panel-back: the panel closed, but the ring is on '$($after.ringUia)' and not on control-audio-subtitle"
        # Without the ring on the bar the next Back would leave the player, and an OK would act on the player, not on the bar.
        Stop-WatchPanel -At 'watch-keys-panel-back' -Reason 'the ring did not come back to the button of the bar, so the step stops before the second Back'
    }

    # (8b) Back on the bar (J5 step 2, W5): the ring and the bar go, and Back stays on /watch. (8c) down (W1, ticket 13.9, D4): within 3 s the ring
    # is back on `control-audio-subtitle`, the control used last for this title (J5 step 6), not on play/pause; no trusted key, no pause change.
    $result = Send-WatchBack -App $App -Step 'watch-keys-j5-bar-back' -Seconds 2 -Settled { $p = Get-WatchProbe; $p.rings -eq 0 -and $p.insetRings -eq 0 }
    $after = $result.after
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-j5-bar-back'; before = $result.before; after = $after; handled = $result.handled; delivered = $result.delivered; screens = $result.screens; dispatched = $result.dispatched; rings = $after.rings; insetRings = $after.insetRings })
    Assert-NoWatchPrompt -Step 'watch-keys-j5-bar-back'
    if ($result.delivered -ne 1) { Problem "watch-keys-j5-bar-back: pageBackDelivered x$($result.delivered)" }
    if ($result.handled.Count -ne 1 -or $result.handled[0] -ne $true) { Problem "watch-keys-j5-bar-back: pageBackResult x$($result.handled.Count), handled [$($result.handled -join ', ')], expected True" }
    if ($result.screens -ne 0) { Problem "watch-keys-j5-bar-back: $($result.screens) new pageScreen, expected none: Back left /watch" }
    if ($result.dispatched -ne 0) { Problem "watch-keys-j5-bar-back: trustedKeyDispatched x$($result.dispatched)" }
    if (-not (Test-Near -Value $after.t -Target $result.before.t -Tolerance 0.5)) { Problem "watch-keys-j5-bar-back: t went from $($result.before.t) to $($after.t)" }
    if ($after.paused -ne $true) { Problem 'watch-keys-j5-bar-back: the pause ended' }
    if (-not $result.settled) {
        Problem "watch-keys-j5-bar-back: within 2 s a ring stays (outer $($after.rings) on '$($after.ringUia)', inset $($after.insetRings))"
        Stop-WatchPanel -At 'watch-keys-j5-bar-back' -Reason 'the bar kept its ring after Back, so the step stops before down'
    }
    $dispatchedMark = Get-Count -App $App -Msg 'trustedKeyDispatched'
    $target = & $press 'down' 'watch-keys-j5-down'
    $remembered = Wait-For -Seconds 3 -Condition { $p = Get-WatchProbe; $p.ringUia -ceq 'control-audio-subtitle' -and $p.rings -eq 1 -and $p.insetRings -eq 0 }
    $memory = Get-WatchProbe
    $dispatched = (Get-Count -App $App -Msg 'trustedKeyDispatched') - $dispatchedMark
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-j5-memory'; target = $target; after = $memory; ringUia = $memory.ringUia; rings = $memory.rings; insetRings = $memory.insetRings; dispatched = $dispatched; paused = $memory.paused; t = $memory.t })
    Assert-NoWatchPrompt -Step 'watch-keys-j5-memory'
    if (-not $remembered) {
        Problem "watch-keys-j5-memory: within 3 s the ring is on '$($memory.ringUia)' after down, expected control-audio-subtitle (the control used last): outer rings $($memory.rings), inset rings $($memory.insetRings)"
        # An OK of the steps (10) to (19) would act on the control that has the ring; the step stops here instead.
        Stop-WatchPanel -At 'watch-keys-j5-memory' -Reason 'the ring did not come back to the control used last, so the step stops before OK'
    }
    if ($target -cne 'ring') { Problem "watch-keys-j5-memory: pageActionResult [$target], expected [ring]" }
    if ($dispatched -ne 0) { Problem "watch-keys-j5-memory: trustedKeyDispatched x$dispatched" }
    if (-not (Test-Near -Value $memory.t -Target $before.t -Tolerance 0.5)) { Problem "watch-keys-j5-memory: t went from $($before.t) to $($memory.t)" }
    if ($memory.paused -ne $true) { Problem 'watch-keys-j5-memory: the pause ended' }

    # (10) to (19): the speed and the episode panel (ticket 13.7, D7). The ring stands on `control-audio-subtitle` after (8c).
    Test-WatchSidePanel -App $App -Press $press -Before (Get-WatchProbe)
    # (20) to (30): the volume panel and the timeline (ticket 13.8, D4, steps-14-watch-levels.ps1). The ring stands on `control-episodes` (a film: `control-speed`).
    $heldVolume = Test-WatchVolume -App $App -Press $press -Before (Get-WatchProbe)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-volume-held'; volume = $heldVolume })
    Test-WatchTimeline -App $App -Press $press -Before (Get-WatchProbe)

    # (9) Back on the bar (W5): the ring and the bar go, the player stays on /watch.
    $result = Send-WatchBack -App $App -Step 'watch-keys-bar-back' -Seconds 2 -Settled { $p = Get-WatchProbe; $p.rings -eq 0 -and $p.insetRings -eq 0 }
    $after = $result.after
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-bar-back'; before = $result.before; after = $after; handled = $result.handled; delivered = $result.delivered; screens = $result.screens; nextStopped = $(if ($null -ne $result.guard) { $result.guard.nextStopped } else { $null }) })
    Assert-NoWatchPrompt -Step 'watch-keys-bar-back'
    if ($result.delivered -ne 1) { Problem "watch-keys-bar-back: pageBackDelivered x$($result.delivered)" }
    if ($result.handled.Count -ne 1 -or $result.handled[0] -ne $true) { Problem "watch-keys-bar-back: pageBackResult x$($result.handled.Count), handled [$($result.handled -join ', ')], expected True" }
    if ($result.screens -ne 0) { Problem "watch-keys-bar-back: $($result.screens) new pageScreen, expected none: Back left /watch" }
    if ($result.dispatched -ne 0) { Problem "watch-keys-bar-back: trustedKeyDispatched x$($result.dispatched)" }
    if (-not (Test-Near -Value $after.t -Target $result.before.t -Tolerance 0.5)) { Problem "watch-keys-bar-back: t went from $($result.before.t) to $($after.t)" }
    if ($after.paused -ne $true) { Problem 'watch-keys-bar-back: the pause ended' }
    if ($after.keydown -ne $result.before.keydown) { Problem "watch-keys-bar-back: keydown went from $($result.before.keydown) to $($after.keydown)" }
    if ($null -eq $result.guard) { Problem 'watch-keys-bar-back: the guard state could not be read' }
    elseif ($result.guard.nextStopped -ne 0) { Problem "watch-keys-bar-back: the guard stopped $($result.guard.nextStopped) click(s) on control-next" }
    if (-not $result.settled) {
        Problem "watch-keys-bar-back: within 2 s a ring stays (outer $($after.rings) on '$($after.ringUia)', inset $($after.insetRings))"
        # An OK of part d would click the control that still has the ring; the step stops here instead.
        Stop-WatchPanel -At 'watch-keys-bar-back' -Reason 'the bar kept its ring after Back, so the step stops before OK'
    }
    # (31) and (32), ticket 13.9 (D4, steps-14-watch-levels.ps1): down brings the ring to the timeline, the control used last, and Back hides it.
    Test-WatchMemory -App $App -Press $press -Before (Get-WatchProbe)
}
