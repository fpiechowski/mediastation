<#
    Functions of step 14 of tools/check-netflix-dpad.ps1 for the control bar and the audio and subtitle panel of /watch (tickets 12.9 and
    13.6): `Test-WatchPanel` (the way down, right, OK, the walk, Back, Back of part c), `Send-WatchBack`, `Get-GuardCounts` and `Get-BarSlot`.
    The check dot-sources this file inside its try, right before steps-14-watch-keys.ps1, which calls them; the description of the step
    is at the top of that file. Split from it for its line limit (check-dpad-verdict.ps1, case split-files).
#>
if ($MyInvocation.InvocationName -ne '.') { throw 'steps-14-watch-panel.ps1 is dot-sourced by tools/check-netflix-dpad.ps1; run that script.' }
# The row of buttons of the control bar that take a ring (W10, ticket 13.6), by the start of their `data-uia`, in the order of the bar.
$script:WatchBarRow = @('control-play-pause-', 'control-volume-', 'control-next', 'control-episodes', 'control-audio-subtitle', 'control-speed')

function Get-BarSlot {
    # The place of a ringed control in the row of the bar, or -1 for no ring and for a control outside the row.
    param($Uia)
    if ([string]::IsNullOrEmpty([string]$Uia)) { return -1 }
    for ($slot = 0; $slot -lt $script:WatchBarRow.Count; $slot++) { if (([string]$Uia).StartsWith($script:WatchBarRow[$slot], [StringComparison]::Ordinal)) { return $slot } }
    return -1
}

function Get-GuardCounts {
    # What the guard stopped since it went in: a click on a panel item and a click on `control-next`. `$null` when its state cannot be read.
    try { $state = (Invoke-PageEvaluate -Expression $WatchPromptStateExpression) | ConvertFrom-Json } catch { return $null }
    if ($null -eq $state -or $null -eq $state.panelStopped) { return $null }
    return [pscustomobject]@{ panelStopped = [int]$state.panelStopped; nextStopped = $(if ($null -ne $state.nextStopped) { [int]$state.nextStopped } else { 0 }) }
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

    # (5) right, at most 5 times, to the audio and subtitle button. Each key must change the ring: a key that does nothing is a stop,
    # because OK on any other control must never be sent (`control-next` would start another episode).
    $reached = $false
    $at = $back
    for ($press5 = 1; $press5 -le 5 -and -not $reached; $press5++) {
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
        Problem "watch-keys-bar-walk: the ring is on '$($at.ringUia)' after 5 presses of right, expected control-audio-subtitle"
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
}
