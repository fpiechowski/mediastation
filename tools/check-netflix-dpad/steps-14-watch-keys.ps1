<#
    Step 14 of tools/check-netflix-dpad.ps1, which dot-sources this file inside its try, in step order. The functions here
    are the ones only this step calls. The description of the step, moved here from the script's help:

     14. Keys on /watch, only with `a[data-uia="progress-card"]`: /watch/<jbv> of that card, `pageScreen watch`. Not through OK on
         `play-button`, because the one run that did started its episode at 0 on the real account (evidence 20261101-000340). Without the
         card a "not applicable" entry in the evidence, the exit code stays, and `summary.watchKeysRan`, `summary.watchKeysNotApplicable`
         and the verdict say so. The probe reads only `paused`, `t`, `readyState`, the rings, `keydown` and the `data-uia` of the
         player's buttons, and the evidence gets numbers, booleans and those `data-uia`. Before and after each press a `watch-keys-dom`
         record holds what the driver sees (`prompts`, `overlay`, `controls`, `ring`, `t`, `paused`). The step ends within 10 s of where it
         started, so the position of the account can move by that much.
         A seek lands on the key frame at or before its target, and key frames can be almost 10 s apart, so a right skip is at most
         about 10 s and a left skip at least about 10 s, up to about 20 s.
         Right after `pageScreen watch` a guard goes on the page: it notes the first skip or next-episode button (`PROMPTS` of the
         driver) shown in `watch-video` and stops every click on one, so the account does not skip its intro. Where such a button
         shows, the ring stands on it and OK clicks it (R5), so the keys measure no pause and no skip any more; step 15 checks that
         branch. The guard is read before and after each press and before the assertions of each part from a to f: once it saw a
         button, the rest of the step is not applicable, the problems of the press that showed it do not count (except its
         delivery to the page, which no button changes), a `watch-keys-not-applicable` entry (`at`, `uia`, `t`, `t0`) goes to the
         evidence, the arrows bring the position back within 10 s of t0 (the paused position of c, or before c where a started),
         `keydown` is zeroed and /browse with cards leaves the player. "Not applicable" by itself leaves the exit code unchanged; a
         way back that ends more than 10 s from t0 is still a problem. A next-episode button gets no way back (`returnSkipped`,
         with the `exitOffset` from t0 at which the player is left): its countdown starts the next episode within 5-10 s, also
         when paused. A click on a button of `PROMPTS` that is not shown is stopped but not noted, so the press misses its trusted
         key as a problem. A ring on a button outside `PROMPTS` (an overlay, R18) is still a problem.
         A part's own read of the guard is `<press>-assert`, the reads around a press `<press>-before` and `<press>`; a read that
         fails leaves a `watch-keys-guard-unreadable` record, a guard put in again on a new document a `watch-keys-guard-reinstalled`
         record, and each way back ends with a `watch-keys-dom` record `<step>-back`. Self-test without Netflix: tools/check-watch-keys-prompt.ps1, next
         to tools/check-dpad-verdict.ps1; run both after a change of this step.
         a. Within 30 s: `video`, `readyState` >= 3, `paused` false, `t` grows.
         b. OK: within 3 s `paused` true, `trustedKeyDispatched {key: Space}` +1, `keydown` +1. For 2 s `t` stands (0.5 s). Screenshot
            `watch-keys.png`.
         c. Paused, right: within 5 s from + 0.5 < `t` <= from + 10.5. left, from where the right landed: within 5 s
            from - 21 <= `t` <= from - 9.5. `paused` still true. up: `t` and `paused` unchanged, no new `trustedKeyDispatched`, 0 rings.
            down (ticket 12.9, EXPERIENCE W1): first up to 10 s for Netflix to hide its idle controls (the shown `controls` of the
            `watch-keys-dom` read empty), so down takes the product's wake path as a user's remote does; controls that never hide
            are no problem, and the `watch-keys-down` record says which it was (`controlsHidden`). Then within 5 s (the driver
            waits up to 2 s for the button and 2 s for the panel) the audio and subtitle panel is open with one inset ring, on the
            selected subtitle item (the evidence names its column and `selected`, never its language), 0 outer rings, `paused`
            and `t` unchanged, no new `trustedKeyDispatched`, `keydown` unchanged, `pageActionResult {target: panel}`, screenshot
            `watch-panel.png`. A panel that does not open stops the step before Back, which would leave the player. The walk
            (W3), no OK: down, up, left, right, each without a trusted key, put the inset ring on `{subtitle, not selected}`,
            `{subtitle, selected}`, `{audio, selected}`, `{subtitle, selected}`, with one inset ring, 0 outer rings, `paused` and
            `t` unchanged throughout; one `watch-keys-panel-walk` record. Back (W5): `pageBackDelivered` +1,
            `pageBackResult {handled: true}`, within 3 s the panel is gone and no ring of either variant stays, no new
            `pageScreen`, `paused` and `t` unchanged. No OK goes into the panel, and the guard stops a click on its items
            (`panelStopped`, a problem when not 0, and a guard state that cannot be read is a problem too), so a live run never
            changes the account's audio or subtitles; a panel still open after Back stops the step before the OK of d. Parts d
            to f then show that OK and the player's trusted keys still work after the panel closed.
            Each of the three panel stops (no panel after down, the panel closed in the walk, still open after Back) raises its
            problem and throws the marker `watch-panel:` (DW-179), which the step takes before `watch-prompt:`: no Back and no
            OK after it, the arrows bring the position back within 10 s of t0 only while the panel is closed (in an open one
            they would move its ring; then `returnSkipped` and `exitOffset`, and a problem beyond 10 s), a
            `watch-keys-stopped` record (`at`, `reason`, `t0`), `keydown` zeroed, /browse with cards, and g and h skipped.
            The run goes on to step 15, so a known red panel is excluded by the step id `14` in `$ExcludedSteps` and not by
            `run aborted`; `14c` alone does not cover it, because 14c has no `Enter-Step` of its own.
         d. OK: within 3 s `paused` false, `t` grows, through `video.play()`: no new `trustedKeyDispatched`, `keydown` unchanged.
         e. Playing, over the time passed: right 0 < over <= 11, left -21 <= over <= -9.
         f. right held for 1200 ms: N new `action` of right, `trustedKeyDispatched {key: ArrowRight}` = N, N >= 4, and at least 3 skips
            counted from the jumps of `t` over the time passed, a jump of more than 10 s counting for more. Then back: left while `t` > t0 + 10 and right while `t` < t0 - 10, t0 being
            the paused position of c, waiting for each seek, at most 12 presses, ending within 10 s of t0.
         g. The probe calls `__msBridge` with `trustedKey {key: Escape}`: `trustedKeyRejected` +1, `keydown` unchanged, no new
            `pageScreen`. `trustedKeyRejected` is an allowed warning, exactly once in the run.
         h. `keydown` equals the `trustedKeyDispatched` of this document. The probe zeroes it, because the player's keys are expected
            here and step 16 still checks silence, and /browse with cards leaves the player.
#>
if ($MyInvocation.InvocationName -ne '.') { throw 'steps-14-watch-keys.ps1 is dot-sourced by tools/check-netflix-dpad.ps1; run that script.' }

function Get-DispatchedOf {
    # This run's `trustedKeyDispatched` of one key.
    param($App, [string]$Key)
    return @(Get-RunEntries -ProcessId $App.Id -Msg 'trustedKeyDispatched' | Where-Object { $_.data.key -ceq $Key }).Count
}

function Save-WatchDom {
    # AC 1 of story 7.34: what the driver sees at the moment of each press of this step, so a red run names its cause.
    param([string]$Stage)
    try { $dom = (Invoke-PageEvaluate -Expression $WatchDomExpression) | ConvertFrom-Json } catch { $dom = "unreadable: $($_.Exception.Message)" }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-dom'; at = $Stage; dom = $dom })
}

function Assert-NoWatchPrompt {
    # Throws the marker `watch-prompt:` once the guard saw a button of `PROMPTS`; the catch of the step turns it into "not applicable".
    # A document without the guard came after it went in (a redirect), so the guard goes in again, with nothing seen.
    param([string]$Step)
    try { $state = (Invoke-PageEvaluate -Expression $WatchPromptStateExpression) | ConvertFrom-Json }
    catch {
        # Not read is not "no button": the trace says which press went unguarded.
        Note "watch-keys: the guard could not be read at ${Step}: $($_.Exception.Message)"
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-guard-unreadable'; at = $Step; error = $_.Exception.Message })
        return
    }
    if ($null -eq $state) {
        Note "watch-keys: no guard on the page at $Step, a new document; the guard goes in again"
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-guard-reinstalled'; at = $Step })
        [void](Invoke-PageEvaluate -Expression $WatchPromptGuardExpression)
        return
    }
    if ($null -eq $state.seenAt) { return }
    $script:watchPrompt = [ordered]@{ at = $Step; uia = [string]$state.uia; t = $state.t; stopped = [int]$state.stopped }
    throw "watch-prompt: $($state.uia) at $Step"
}

function Press-WatchKeyDom {
    # Press-WatchKey of helpers.ps1 (step 15 keeps it as it is), with the driver's view of /watch just before and just after the
    # press, and the guard read before the press and after it, ahead of its own assertion: the problems of a press that showed a
    # button of `PROMPTS` do not count.
    param($App, [string]$Key, [string]$Trusted = '', [string]$Step)
    Save-WatchDom -Stage "$Step-before"
    Assert-NoWatchPrompt -Step "$Step-before"
    $deliveredBefore = Get-Count -App $App -Msg 'pageActionDelivered'
    $dispatchedBefore = Get-Count -App $App -Msg 'trustedKeyDispatched'
    Note "injected $Key, $Step"
    Send-Key -Vk $vks[$Key]
    Assert-OneDelivered -App $App -Key $Key -Before $deliveredBefore -Step $Step
    if ($Trusted.Length -gt 0) { [void](Wait-For -Seconds 3 -Condition { (Get-Count -App $App -Msg 'trustedKeyDispatched') -gt $dispatchedBefore }) }
    else { Start-Sleep -Milliseconds 500 }
    Save-WatchDom -Stage "$Step-after"
    Assert-NoWatchPrompt -Step $Step
    $new = @(Get-RunEntries -ProcessId $App.Id -Msg 'trustedKeyDispatched' | Select-Object -Skip $dispatchedBefore)
    $expected = if ($Trusted.Length -gt 0) { 1 } else { 0 }
    if ($new.Count -ne $expected -or ($expected -eq 1 -and $new[0].data.key -cne $Trusted)) { Problem "${Step}: trustedKeyDispatched x$($new.Count), keys [$(($new | ForEach-Object { $_.data.key }) -join ', ')], expected $expected of '$Trusted'" }
}

function Restore-WatchPosition {
    # Back to $Target in a closed loop, because a left skip can be up to 20 s, so counting the presses does not return to the start:
    # left while `t` > $Target + 10 and right while `t` < $Target - 10, waiting for each seek, at most 12 presses.
    param($App, [double]$Target, [string]$Step)
    $returnMark = Get-Count -App $App -Msg 'trustedKeyDispatched'
    $presses = 0
    while ($presses -lt 12) {
        $now = [double](Get-WatchProbe).t
        if ($now -gt ($Target + 10)) { $returnKey = 'left' } elseif ($now -lt ($Target - 10)) { $returnKey = 'right' } else { break }
        Send-Key -Vk $vks[$returnKey]
        $presses++
        [void](Wait-For -Seconds 3 -Condition { [math]::Abs([double](Get-WatchProbe).t - $now) -ge 5 })
    }
    # A way back into an intro shows a button the problems below would not name.
    Save-WatchDom -Stage "$Step-back"
    if (-not (Wait-For -Seconds 5 -Condition { ((Get-Count -App $App -Msg 'trustedKeyDispatched') - $returnMark) -ge $presses })) { Problem "${Step}: fewer than $presses trustedKeyDispatched for the way back within 5 s" }
    $offset = [math]::Round([double](Get-WatchProbe).t - $Target, 2)
    if ([math]::Abs($offset) -gt 10) { Problem "${Step}: $offset s from t0 after $presses presses, expected within 10" }
    return [pscustomobject]@{ presses = $presses; offset = $offset }
}

function Get-ActionTargetsAfter {
    # The `target` of each `pageActionResult` after a mark, in log order.
    param($App, [int]$Before)
    return @(Get-RunEntries -ProcessId $App.Id -Msg 'pageActionResult' | Select-Object -Skip $Before | ForEach-Object { [string]$_.data.target })
}

function Stop-WatchPanel {
    # Throws the marker `watch-panel:` after a panel failure whose problem is already raised (DW-179). The catch of the step takes it
    # before `watch-prompt:`: the problems stay, no Back and no OK go to the page, the player is left by address and the run goes on,
    # so a known red panel is excluded by the step id `14` and not by `run aborted` (14c has no `Enter-Step` of its own).
    param([string]$At, [string]$Reason)
    $script:watchPanel = [ordered]@{ at = $At; reason = $Reason }
    throw "watch-panel: ${At}: $Reason"
}

function Test-WatchPanel {
    # Part c, ticket 12.9: down on the paused video opens the audio and subtitle panel with one inset ring on the subtitle selection,
    # Back closes it and stays on /watch. Neither changes `paused` or `t`, neither is a trusted key or a `keydown`.
    param($App)
    # The user's usual case: Netflix has hidden its idle controls, so down goes through the driver's wake of the player. Hidden is the
    # driver's own test (no `control-*` in the view), not "none shown", so `controlsHidden` proves which path down took.
    $controlsHidden = Wait-For -Seconds 10 -Condition {
        try { $dom = (Invoke-PageEvaluate -Expression $WatchDomExpression) | ConvertFrom-Json } catch { return $false }
        $null -ne $dom -and $dom.controlsInDom -eq $false
    }
    if (-not $controlsHidden) { Note 'watch-keys-down: the controls did not hide within 10 s, so down takes the visible button' }
    $before = Get-WatchProbe
    $resultsMark = Get-Count -App $App -Msg 'pageActionResult'
    Press-WatchKeyDom -App $App -Key 'down' -Step 'watch-keys-down'
    $opened = Wait-For -Seconds 5 -Condition { $p = Get-WatchProbe; $p.panel -eq $true -and $p.insetRings -eq 1 }
    $open = Get-WatchProbe
    $targets = @(Get-ActionTargetsAfter -App $App -Before $resultsMark)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-down'; controlsHidden = $controlsHidden; before = $before; after = $open; targets = $targets })
    Assert-NoWatchPrompt -Step 'watch-keys-down-assert'
    if (-not $opened) {
        Problem "watch-keys-down: within 5 s no open panel with one inset ring: panel $($open.panel), inset rings $($open.insetRings)"
        # Back without a panel is `history.back`: it would leave the player, and d to f would press keys off it on the real account.
        Stop-WatchPanel -At 'watch-keys-down' -Reason 'the panel did not open, so the step stops before Back'
    }
    if ($null -eq $open.panelRing -or $open.panelRing.column -cne 'subtitle' -or $open.panelRing.selected -ne $true) { Problem "watch-keys-down: the inset ring is on $($open.panelRing | ConvertTo-Json -Compress), expected the selected subtitle item" }
    if ($open.rings -ne 0) { Problem "watch-keys-down: $($open.rings) outer rings" }
    if (-not (Test-Near -Value $open.t -Target $before.t -Tolerance 0.5)) { Problem "watch-keys-down: t went from $($before.t) to $($open.t)" }
    if ($open.paused -ne $true) { Problem 'watch-keys-down: the pause ended' }
    if ($open.keydown -ne $before.keydown) { Problem "watch-keys-down: keydown went from $($before.keydown) to $($open.keydown)" }
    if (($targets -join ',') -cne 'panel') { Problem "watch-keys-down: pageActionResult [$($targets -join ', ')], expected [panel]" }
    Save-Evidence -Stage 'watch-panel' -Window $window

    # The walk (W3), no OK: each arrow moves the inset ring and is no trusted key (Press-WatchKeyDom checks that). A selection at the end of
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
        # The same reason as after down: Back without a panel would leave the player.
        Stop-WatchPanel -At 'watch-keys-panel-walk' -Reason 'no panel, so the step stops before Back'
    }

    $before = Get-WatchProbe
    $screensMark = Get-Count -App $App -Msg 'pageScreen'
    $deliveredMark = Get-Count -App $App -Msg 'pageBackDelivered'
    $backMark = Get-Count -App $App -Msg 'pageBackResult'
    $dispatchedMark = Get-Count -App $App -Msg 'trustedKeyDispatched'
    Save-WatchDom -Stage 'watch-keys-panel-back-before'
    Assert-NoWatchPrompt -Step 'watch-keys-panel-back-before'
    Note 'injected back, watch-keys-panel-back'
    Send-Key -Vk $vks['back']
    [void](Wait-For -Seconds 5 -Condition { (Get-Count -App $App -Msg 'pageBackResult') -gt $backMark -and (Get-Count -App $App -Msg 'pageBackDelivered') -gt $deliveredMark })
    $closed = Wait-For -Seconds 3 -Condition { $p = Get-WatchProbe; $p.panel -eq $false -and $p.rings -eq 0 -and $p.insetRings -eq 0 }
    $after = Get-WatchProbe
    Save-WatchDom -Stage 'watch-keys-panel-back-after'
    $handled = @(Get-RunEntries -ProcessId $App.Id -Msg 'pageBackResult' | Select-Object -Skip $backMark | ForEach-Object { $_.data.handled })
    $delivered = (Get-Count -App $App -Msg 'pageBackDelivered') - $deliveredMark
    $screens = (Get-Count -App $App -Msg 'pageScreen') - $screensMark
    $dispatched = (Get-Count -App $App -Msg 'trustedKeyDispatched') - $dispatchedMark
    $state = $null
    try { $state = (Invoke-PageEvaluate -Expression $WatchPromptStateExpression) | ConvertFrom-Json } catch { $state = $null }
    # Not read is not "no click stopped".
    $panelStopped = if ($null -ne $state -and $null -ne $state.panelStopped) { [int]$state.panelStopped } else { $null }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-panel-back'; before = $before; after = $after; handled = $handled; delivered = $delivered; screens = $screens; panelStopped = $panelStopped })
    Assert-NoWatchPrompt -Step 'watch-keys-panel-back'
    if ($delivered -ne 1) { Problem "watch-keys-panel-back: pageBackDelivered x$delivered" }
    if ($handled.Count -ne 1 -or $handled[0] -ne $true) { Problem "watch-keys-panel-back: pageBackResult x$($handled.Count), handled [$($handled -join ', ')], expected True" }
    if ($screens -ne 0) { Problem "watch-keys-panel-back: $screens new pageScreen, expected none: Back left /watch" }
    if ($dispatched -ne 0) { Problem "watch-keys-panel-back: trustedKeyDispatched x$dispatched" }
    if (-not (Test-Near -Value $after.t -Target $before.t -Tolerance 0.5)) { Problem "watch-keys-panel-back: t went from $($before.t) to $($after.t)" }
    if ($after.paused -ne $true) { Problem 'watch-keys-panel-back: the pause ended' }
    if ($after.keydown -ne $before.keydown) { Problem "watch-keys-panel-back: keydown went from $($before.keydown) to $($after.keydown)" }
    if ($null -eq $panelStopped) { Problem 'watch-keys-panel-back: the guard state could not be read' }
    elseif ($panelStopped -ne 0) { Problem "watch-keys-panel-back: the guard stopped $panelStopped click(s) on a panel item" }
    if (-not $closed) {
        Problem "watch-keys-panel-back: within 3 s the panel is still there ($($after.panel)) or rings stay (outer $($after.rings), inset $($after.insetRings))"
        # An OK of part d would choose an item of the open panel on the real account; the step stops here instead.
        Stop-WatchPanel -At 'watch-keys-panel-back' -Reason 'the panel did not close, so the step stops before OK'
    }
}

# 14. Keys on /watch, on a progress-card only: another title would reach the account's history.
Enter-Step -Id '14' -Title 'watch keys'
$watchKeysRan = $false
$watchKeysNotApplicable = $null
$watchKeys = $null
# Set when a panel failure stopped the step (DW-179): g and h are skipped, and the verdict names the reason.
$watchKeysStopped = $null
$script:watchPrompt = $null
$script:watchPanel = $null
[void](Wait-For -Seconds 8 -Condition { try { (Invoke-PageEvaluate -Expression "!!document.querySelector('a[data-uia=""progress-card""]')") -eq $true } catch { $false } })
$watchJbv = Invoke-PageEvaluate -Expression "(()=>{const a=document.querySelector('a[data-uia=""progress-card""]');return a?new URL(a.href).searchParams.get('jbv'):null;})()"
if ([string]::IsNullOrEmpty($watchJbv)) {
    Note 'watch-keys: not applicable, no progress-card'
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys'; notApplicable = 'no progress-card, so no title starts' })
    $watchKeysNotApplicable = 'no progress-card'
}
else {
    $screensBefore = Get-Count -App $app -Msg 'pageScreen'
    $dispatchedStart = Get-Count -App $app -Msg 'trustedKeyDispatched'
    # By address, not with OK on `play-button`: the account is real, and the one run through `play-button` started its episode at 0 (evidence 20261101-000340), while the address resumed in all 8 runs.
    Open-Address -Path "/watch/$watchJbv" -Step 'watch-keys'
    Wait-PageScreen -App $app -Before $screensBefore -Name 'watch' -Step 'watch-keys'
    Confirm-Recorder
    # The guard of the player's buttons, before any key: a skip button shown at the start is noted and its click stopped. After
    # Confirm-Recorder, because a recorder put in afterwards replaces console.info and would orphan the guard's state.
    [void](Invoke-PageEvaluate -Expression $WatchPromptGuardExpression)
    Wait-AppFront -Window $window -Step 'watch-keys'
    $watchStart = $null
    $t0 = $null

    try {
        # a. Playing. Without it the rest measures nothing, and only the state goes to the evidence.
        $playing = Wait-For -Seconds 30 -Condition { try { Confirm-Recorder; $probe = Get-WatchProbe; $probe.readyState -ge 3 -and $probe.paused -eq $false } catch { $false } }
        $probe = Get-WatchProbe
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-a'; probe = $probe })
        Save-WatchDom -Stage 'watch-keys-a'
        if (-not $playing) {
            Stop-IfBlocked
            throw "watch-keys-a: not playing within 30 s: readyState $($probe.readyState), paused $($probe.paused)"
        }
        $watchStart = [double]$probe.t
        if (-not (Test-TimeGrows -From ([double]$probe.t) -Seconds 10)) {
            Stop-IfBlocked
            throw "watch-keys-a: t stands at $($probe.t)"
        }
        Assert-NoWatchPrompt -Step 'watch-keys-a'
        if ($probe.rings -ne 0) { Problem "watch-keys-a: $($probe.rings) rings" }

        # b. OK pauses.
        $keydownBefore = (Get-WatchProbe).keydown
        Press-WatchKeyDom -App $app -Key 'ok' -Trusted 'Space' -Step 'watch-keys-pause'
        $pausedInTime = Wait-For -Seconds 3 -Condition { (Get-WatchProbe).paused -eq $true }
        $paused = Get-WatchProbe
        Assert-NoWatchPrompt -Step 'watch-keys-pause-assert'
        if (-not $pausedInTime) { Problem 'watch-keys-pause: paused is not true within 3 s of OK' }
        if ($paused.keydown -ne ($keydownBefore + 1)) { Problem "watch-keys-pause: keydown went from $keydownBefore to $($paused.keydown), expected +1" }
        if ($paused.rings -ne 0) { Problem "watch-keys-pause: $($paused.rings) rings" }
        Start-Sleep -Seconds 2
        $still = Get-WatchProbe
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-pause'; before = $paused; after = $still })
        Assert-NoWatchPrompt -Step 'watch-keys-pause-still'
        if (-not (Test-Near -Value $still.t -Target $paused.t -Tolerance 0.5)) { Problem "watch-keys-pause: t went from $($paused.t) to $($still.t) on pause" }
        Save-Evidence -Stage 'watch-keys' -Window $window

        # c. Paused: the arrows skip and leave it paused, up does nothing, down opens the audio and subtitle panel and Back closes it.
        # A seek lands on the key frame at or before its target, so the bounds are not symmetric: a right skip is at most about 10 s,
        # and a left skip at least about 10 s and, with key frames almost 10 s apart, up to about 20 s. Together they still pin 10 s from both sides.
        $t0 = [double]$still.t
        Press-WatchKeyDom -App $app -Key 'right' -Trusted 'ArrowRight' -Step 'watch-keys-paused-right'
        $rightInTime = Wait-For -Seconds 5 -Condition { $t = [double](Get-WatchProbe).t; $t -gt ($t0 + 0.5) -and $t -le ($t0 + 10.5) }
        $skipped = Get-WatchProbe
        $landed = [double]$skipped.t
        Assert-NoWatchPrompt -Step 'watch-keys-paused-right-assert'
        if (-not $rightInTime) { Problem "watch-keys-paused-right: t is $((Get-WatchProbe).t), expected above $($t0 + 0.5) and at most $($t0 + 10.5)" }
        Press-WatchKeyDom -App $app -Key 'left' -Trusted 'ArrowLeft' -Step 'watch-keys-paused-left'
        $leftInTime = Wait-For -Seconds 5 -Condition { $t = [double](Get-WatchProbe).t; $t -le [math]::Max(0.5, $landed - 9.5) -and $t -ge ($landed - 21) }
        $returnedTo = Get-WatchProbe
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-paused'; t0 = $t0; right = $skipped; left = $returnedTo })
        Assert-NoWatchPrompt -Step 'watch-keys-paused-left-assert'
        if (-not $leftInTime) { Problem "watch-keys-paused-left: t is $((Get-WatchProbe).t), expected from $($landed - 21) to $($landed - 9.5)" }
        if ($skipped.paused -ne $true -or $returnedTo.paused -ne $true) { Problem 'watch-keys-paused: the arrows ended the pause' }
        $before = Get-WatchProbe
        Press-WatchKeyDom -App $app -Key 'up' -Step 'watch-keys-up'
        $after = Get-WatchProbe
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-up'; before = $before; after = $after })
        Assert-NoWatchPrompt -Step 'watch-keys-up-assert'
        if (-not (Test-Near -Value $after.t -Target $before.t -Tolerance 0.5)) { Problem "watch-keys-up: t went from $($before.t) to $($after.t)" }
        if ($after.paused -ne $true) { Problem 'watch-keys-up: the pause ended' }
        if ($after.rings -ne 0) { Problem "watch-keys-up: $($after.rings) rings" }
        if ($after.keydown -ne $before.keydown) { Problem "watch-keys-up: keydown went from $($before.keydown) to $($after.keydown)" }

        # Down opens the audio and subtitle panel (W1) and Back closes it (W5), with page events only. No OK while it is open: the
        # guard also stops a click on its items, so the account's audio and subtitles never change.
        Test-WatchPanel -App $app

        # d. OK resumes.
        $before = Get-WatchProbe
        Press-WatchKeyDom -App $app -Key 'ok' -Step 'watch-keys-resume'
        $resumedInTime = Wait-For -Seconds 3 -Condition { (Get-WatchProbe).paused -eq $false }
        $resumed = Get-WatchProbe
        $grows = Test-TimeGrows -From ([double]$before.t) -Seconds 10
        Assert-NoWatchPrompt -Step 'watch-keys-resume-assert'
        if (-not $resumedInTime) { Problem 'watch-keys-resume: paused is not false within 3 s of OK' }
        if ($resumed.keydown -ne $before.keydown) { Problem "watch-keys-resume: keydown went from $($before.keydown) to $($resumed.keydown), expected no key: OK on a paused video is video.play()" }
        if (-not $grows) { Problem "watch-keys-resume: t stands at $($before.t)" }

        # e. Playing: the jump is what is left over the time passed, with the key-frame bounds of step c.
        foreach ($skip in @(@{ key = 'right'; trusted = 'ArrowRight'; bounds = 'above 0 and at most 11' }, @{ key = 'left'; trusted = 'ArrowLeft'; bounds = 'from -21 to -9' })) {
            $from = [double](Get-WatchProbe).t
            $clock = [System.Diagnostics.Stopwatch]::StartNew()
            Press-WatchKeyDom -App $app -Key $skip.key -Trusted $skip.trusted -Step "watch-keys-playing-$($skip.key)"
            $jumped = Wait-For -Seconds 5 -Condition {
                $over = [double](Get-WatchProbe).t - $from - $clock.Elapsed.TotalSeconds
                if ($skip.key -ceq 'right') { $over -gt 0 -and $over -le 11 } else { $over -ge -21 -and ($over -le -9 -or [double](Get-WatchProbe).t -le 0.5 + $clock.Elapsed.TotalSeconds) }
            }
            $over = [math]::Round([double](Get-WatchProbe).t - $from - $clock.Elapsed.TotalSeconds, 2)
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "watch-keys-playing-$($skip.key)"; overPassed = $over; jumped = $jumped })
            Assert-NoWatchPrompt -Step "watch-keys-playing-$($skip.key)-assert"
            if (-not $jumped) { Problem "watch-keys-playing-$($skip.key): $over s over the time passed, expected $($skip.bounds)" }
        }

        # f. Held right: one key for each action, then back to t0. In `finally`: a key left down would keep repeating.
        $from = [double](Get-WatchProbe).t
        $actionsMark = Get-Count -App $app -Msg 'action'
        $rightMark = Get-DispatchedOf -App $app -Key 'ArrowRight'
        $clock = [System.Diagnostics.Stopwatch]::StartNew()
        $series = New-Object System.Collections.Generic.List[object]
        $series.Add([pscustomobject]@{ s = 0; dt = 0 })
        Save-WatchDom -Stage 'watch-keys-held-before'
        Assert-NoWatchPrompt -Step 'watch-keys-held-before'
        Note 'injected right, held for 1200 ms'
        try {
            Send-KeyDown -Vk $vks['right']
            while ($clock.ElapsedMilliseconds -lt 1200) {
                $series.Add([pscustomobject]@{ s = [math]::Round($clock.Elapsed.TotalSeconds, 3); dt = [math]::Round([double](Get-WatchProbe).t - $from, 2) })
                Start-Sleep -Milliseconds 40
            }
        }
        finally { Send-KeyUp -Vk $vks['right'] }
        while ($clock.ElapsedMilliseconds -lt 4000) {
            $series.Add([pscustomobject]@{ s = [math]::Round($clock.Elapsed.TotalSeconds, 3); dt = [math]::Round([double](Get-WatchProbe).t - $from, 2) })
            Start-Sleep -Milliseconds 80
        }
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-held-series'; series = $series.ToArray() })
        $heldActions = @(Get-RunEntries -ProcessId $app.Id -Msg 'action' | Select-Object -Skip $actionsMark | Where-Object { $_.data.kind -ceq 'right' }).Count
        [void](Wait-For -Seconds 5 -Condition { ((Get-DispatchedOf -App $app -Key 'ArrowRight') - $rightMark) -ge $heldActions })
        $heldKeys = (Get-DispatchedOf -App $app -Key 'ArrowRight') - $rightMark
        # The player takes a skip about every 0.6 s of the 8 keys a second it gets. Seconds do not count skips, because a skip lands on the key frame at or
        # before its target (3.08 to 9.95 s measured), so the jumps of the series do. A jump never exceeds about 10 s per skip, so a merged one counts for more (17.5 s is 2).
        $heldSkips = 0
        $previous = $null
        foreach ($sample in $series) {
            if ($null -ne $previous) {
                $jump = ($sample.dt - $previous.dt) - ($sample.s - $previous.s)
                if ($jump -gt 1) { $heldSkips += [math]::Max(1, [int][math]::Ceiling(($jump - 0.5) / 10)) }
            }
            $previous = $sample
        }
        $heldOver = [math]::Round((@($series | ForEach-Object { $_.dt - $_.s }) | Measure-Object -Maximum).Maximum, 2)
        Assert-NoWatchPrompt -Step 'watch-keys-held'
        if ($heldActions -lt 4) { Problem "watch-keys-held: $heldActions actions of right, expected at least 4" }
        if ($heldKeys -ne $heldActions) { Problem "watch-keys-held: trustedKeyDispatched x$heldKeys for $heldActions actions" }
        if ($heldSkips -lt 3) { Problem "watch-keys-held: $heldSkips skips in the series, at most $heldOver s over the time passed, expected at least 3 skips" }
        $back = Restore-WatchPosition -App $app -Target $t0 -Step 'watch-keys-held'
        $watchKeys = [ordered]@{ heldActions = $heldActions; heldKeys = $heldKeys; heldSkips = $heldSkips; heldOverPassed = $heldOver; returnPresses = $back.presses; returnOffset = $back.offset }
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-held'; result = $watchKeys })
        Note ("held right: {0} actions, {1} trustedKeyDispatched, at most {2} s over the time passed; back in {3} presses, {4} s from t0" -f $heldActions, $heldKeys, $heldOver, $back.presses, $back.offset)
    }
    catch {
        # Only the two markers; anything else, a not applicable of the page among it, is the run's.
        $message = $_.Exception.Message
        if ($null -ne $script:watchPanel -and $message.StartsWith('watch-panel:', [StringComparison]::Ordinal)) {
            # A panel failure (DW-179): its problem is raised already. No Back (with no panel it leaves the player) and no OK (with an open
            # panel it chooses an item on the real account). The position goes back as after a button of `PROMPTS`, but only with the panel
            # closed: the way back is arrows, and in an open panel they move its ring instead of seeking, so then the player is left where it is.
            $stop = $script:watchPanel
            $watchKeysStopped = "$($stop.at): $($stop.reason)"
            $reference = if ($null -ne $t0) { $t0 } elseif ($null -ne $watchStart) { $watchStart } else { [double](Get-WatchProbe).t }
            $record = [ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-stopped'; at = $stop.at; reason = $stop.reason; t0 = $reference; returnPresses = $null; returnOffset = $null; returnSkipped = $null; exitOffset = $null }
            # A probe that fails or a panel state it cannot tell is treated as an open panel: no arrows then.
            $here = $null
            try { $here = Get-WatchProbe } catch { Note "watch-keys: the probe failed after the stop: $($_.Exception.Message)" }
            if ($null -eq $here -or $here.panel -ne $false) {
                $record.returnSkipped = if ($null -ne $here -and $here.panel -eq $true) { 'the panel is open, so an arrow would move its ring instead of seeking' } else { 'the panel state is unknown, so an arrow might move its ring instead of seeking' }
                if ($null -ne $here.t) { $record.exitOffset = [math]::Round([double]$here.t - $reference, 2) }
                if ($null -ne $record.exitOffset -and [math]::Abs($record.exitOffset) -gt 10) { Problem "watch-keys-stopped: left $($record.exitOffset) s from t0 with the panel open, so no way back" }
                Note "watch-keys: stopped at $($stop.at), no way back ($($record.returnSkipped)); left $($record.exitOffset) s from t0"
            }
            else {
                $back = Restore-WatchPosition -App $app -Target $reference -Step 'watch-keys-stopped'
                $record.returnPresses = $back.presses
                $record.returnOffset = $back.offset
                Note ("watch-keys: stopped at {0}; back in {1} presses, {2} s from t0" -f $stop.at, $back.presses, $back.offset)
            }
            Add-Jsonl -Record $record
            # As after a button: the player's keys are expected on this document, and step 16 reads the silence of the next one.
            [void](Invoke-PageEvaluate -Expression 'console.info.msKeydown=0;true')
            Open-BrowseWithCards -Window $window -Step 'watch-keys-end'
            $watchKeysRan = $false
        }
        else {
            if ($null -eq $script:watchPrompt -or -not $message.StartsWith('watch-prompt:', [StringComparison]::Ordinal)) { throw }
            $seen = $script:watchPrompt
            # Before c the position to keep is where a found it playing.
            $reference = if ($null -ne $t0) { $t0 } elseif ($null -ne $watchStart) { $watchStart } else { [double](Get-WatchProbe).t }
            $seenT = if ($null -eq $seen.t) { 'unknown' } else { [string][math]::Round([double]$seen.t, 2) }
            $watchKeysNotApplicable = "the player showed $($seen.uia) at $($seen.at) (t $seenT s), where OK goes to that button (R5), whose branch step 15 checks with -EpisodePrompts"
            Note "watch-keys: not applicable from $($seen.at), $watchKeysNotApplicable; the guard stopped $($seen.stopped) click(s) on it"
            $record = [ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-not-applicable'; at = $seen.at; uia = $seen.uia; t = $seen.t; t0 = $reference; stopped = $seen.stopped; returnPresses = $null; returnOffset = $null; returnSkipped = $null; exitOffset = $null }
            if ($seen.uia -like 'next-episode-seamless-button*') {
                # Its countdown starts the next episode within 5-10 s, also when paused (step 15), and the way back can take ~40 s:
                # the player is left at once, so the account stays on this episode. Where it is left goes to the evidence, not to the
                # problems: the 10 s bound gives way here to the next episode it would start.
                $record.returnSkipped = 'next-episode button: its countdown starts the next episode within 5-10 s, so the player is left at once'
                $exitT = (Get-WatchProbe).t
                if ($null -ne $exitT) { $record.exitOffset = [math]::Round([double]$exitT - $reference, 2) }
                Note "watch-keys: no way back, $($record.returnSkipped); left $($record.exitOffset) s from t0"
            }
            else {
                $back = Restore-WatchPosition -App $app -Target $reference -Step 'watch-keys-not-applicable'
                $record.returnPresses = $back.presses
                $record.returnOffset = $back.offset
                Note ("watch-keys: back in {0} presses, {1} s from t0" -f $back.presses, $back.offset)
            }
            Add-Jsonl -Record $record
            # The player's keys are expected on this document, and step 16 reads the silence of the next one.
            [void](Invoke-PageEvaluate -Expression 'console.info.msKeydown=0;true')
            Open-BrowseWithCards -Window $window -Step 'watch-keys-end'
            $watchKeysRan = $false
        }
    }

    # A step stopped at the panel has left the player already, so g and h have nothing to read.
    if ($null -eq $watchKeysNotApplicable -and $null -eq $watchKeysStopped) {
        # g. The page asks by itself, the way a foreign page can.
        $before = Get-WatchProbe
        $screensBefore = Get-Count -App $app -Msg 'pageScreen'
        $rejectedBefore = Get-Count -App $app -Msg 'trustedKeyRejected'
        [void](Invoke-PageEvaluate -Expression "window.__msBridge(JSON.stringify({v:1,type:'trustedKey',id:null,payload:{key:'Escape'}}));true")
        if (-not (Wait-For -Seconds 3 -Condition { (Get-Count -App $app -Msg 'trustedKeyRejected') -gt $rejectedBefore })) { Problem 'watch-keys-escape: no trustedKeyRejected within 3 s' }
        Start-Sleep -Milliseconds 500
        $after = Get-WatchProbe
        $rejected = Get-Count -App $app -Msg 'trustedKeyRejected'
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-escape'; rejected = $rejected; keydownBefore = $before.keydown; keydownAfter = $after.keydown })
        if ($rejected -ne 1) { Problem "watch-keys-escape: trustedKeyRejected x$rejected in the run, expected 1" }
        if ($after.keydown -ne $before.keydown) { Problem "watch-keys-escape: keydown went from $($before.keydown) to $($after.keydown)" }
        if ((Get-Count -App $app -Msg 'pageScreen') -ne $screensBefore) { Problem 'watch-keys-escape: a new pageScreen' }

        # h. The player's keys are the only ones expected here. Open-Address reads this document's silence, and step 16 reads the next one's.
        $dispatchedHere = (Get-Count -App $app -Msg 'trustedKeyDispatched') - $dispatchedStart
        if ($after.keydown -ne $dispatchedHere) { $watchFacts = Get-PageFacts; Problem (Get-PageKeysProblem -Step 'watch-keys' -Keydown $watchFacts.keydown -Facts $watchFacts -Suffix " for $dispatchedHere trustedKeyDispatched") }
        [void](Invoke-PageEvaluate -Expression 'console.info.msKeydown=0;true')
        Open-BrowseWithCards -Window $window -Step 'watch-keys-end'
        $watchKeysRan = $true
    }
}
