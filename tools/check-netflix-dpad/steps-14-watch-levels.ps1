<#
    Functions of step 14c of tools/check-netflix-dpad.ps1 for the volume panel and the timeline of the control bar of /watch (ticket 13.8, D4):
    `Test-WatchVolume` (steps (20) to (25)), `Test-WatchTimeline` (steps (26) to (30)) and `Set-WatchVolume`. `Test-WatchSidePanel` of
    steps-14-watch-panel.ps1 calls neither: `Test-WatchPanel` calls them after it, with the ring on `control-episodes` (a film: `control-speed`).
    Ticket 13.9 (D4) adds `Test-WatchMemory` (steps (31) and (32)), which `Test-WatchPanel` calls after (9), with the bar hidden.
    The check dot-sources this file inside its try, after steps-14-watch-panel.ps1 and before steps-14-watch-keys.ps1, which calls them; the
    description of the step is at the top of that file. Split from the panel file for its line limit (check-dpad-verdict.ps1, case split-files).

    (20) left, at most 4 times, to `control-volume-*` (each key changes `ringUia`). (21) OK: within 5 s `panelKind` `volume`, one inset ring on the
    slider (`scrubber`), 0 outer rings, `pageActionResult {target: panel}`, `volume` and `muted` as before, no trusted key. (22) 3 s without a key:
    the same panel and ring (`panelHeld`, D6: the panel does not stand against the move of the bar, so the step stops and the build asks the
    architecture). (23) left, right and OK: each `none`, the value, the mute and the ring as before. (24) down (up when the volume is under 0.1)
    and the opposite key: `panel` twice, the value 0.1 +- 0.03 away and back within 0.03; the step puts the volume of the account back exactly
    through the player API (`setVolume`, else `video.volume`) before Back and records it (`volumeRestored`). (25) Back: within 3 s the panel is
    gone and the ring is on `control-volume-*`, `handled: true`, no new `pageScreen`, `volume` and `muted` as before. (26) up: `ringUia`
    `timeline`, `ring`. (27) up: `none`. (28) right: the trusted `ArrowRight`, `player`, `t` moved, the ring on the timeline, the pause stands.
    (29) left: the trusted `ArrowLeft`, `player`, and the position goes back to where (28) found it. (30) down: the ring is on `control-volume-*`,
    `ring`. The guard stops and counts a click on `control-volume-*` (`volumeStopped`) and the `pointerdown`, `mousedown` and `click` in the
    timeline (`timelineStopped`). Records: `watch-keys-volume-open`, `-volume-hold`, `-volume-keys`, `-volume-step`, `-volume-back`,
    `watch-keys-timeline-up`, `-timeline-seek`, `-timeline-down`: numbers, booleans and `data-uia` only.
    (31) down after (9): within 3 s `ringUia` `timeline` (the last use of a control is (28) and (29)), one outer ring, `ring`, no trusted key, the pause
    as before. (32) Back: within 2 s no ring of either variant, `handled: true`, no new `pageScreen`. Records `watch-keys-memory-timeline` and
    `watch-keys-memory-back`: numbers, booleans and `data-uia` only (the key of the title never goes to the evidence).
#>
if ($MyInvocation.InvocationName -ne '.') { throw 'steps-14-watch-levels.ps1 is dot-sourced by tools/check-netflix-dpad.ps1; run that script.' }

# Puts the volume and the mute of the player back: through the player API when it has the setter, else on the video element (as `apply`
# of tools/netflix-watch-bar-probe.mjs does). Numbers and booleans in, a short word per setting out.
$WatchVolumeRestoreTemplate = @'
(() => {
  const video = document.querySelector('video');
  let api = null;
  try {
    const player = window.netflix.appContext.state.playerApp.getAPI().videoPlayer;
    const ids = player.getAllPlayerSessionIds();
    api = player.getVideoPlayerBySessionId(ids.find((id) => id.indexOf('watch') === 0) || ids[0]);
  } catch (e) { api = null; }
  const done = {};
  const apply = (key, setter, value, direct) => {
    try {
      if (api && typeof api[setter] === 'function') { api[setter](value); done[key] = 'api'; }
      else if (video) { direct(video, value); done[key] = 'video'; }
    } catch (e) { done[key] = 'failed'; }
  };
  apply('volume', 'setVolume', __VOLUME__, (v, value) => { v.volume = value; });
  apply('muted', 'setMuted', __MUTED__, (v, value) => { v.muted = value; });
  return JSON.stringify(done);
})()
'@

function Set-WatchVolume {
    param([double]$Volume, [bool]$Muted)
    $invariant = [Globalization.CultureInfo]::InvariantCulture
    $expression = $WatchVolumeRestoreTemplate.Replace('__VOLUME__', $Volume.ToString('R', $invariant)).Replace('__MUTED__', $Muted.ToString().ToLowerInvariant())
    return (Invoke-PageEvaluate -Expression $expression) | ConvertFrom-Json
}

function Test-WatchVolume {
    # Steps (20) to (25), ticket 13.8 (D4), after the side panels with the ring on `control-episodes` (a film: `control-speed`). The only OK
    # goes onto the volume button, and the pointer arrives on it: a click would toggle the mute of the account. The volume and the mute of the
    # account are the same after the step (`volumeRestored`). Returns `panelHeld`.
    param($App, [scriptblock]$Press, $Before)
    $volume0 = [double]$Before.volume
    $muted0 = [bool]$Before.muted
    $t = [double]$Before.t
    $rate = [double]$Before.rate
    try { $dom = (Invoke-PageEvaluate -Expression $WatchDomExpression) | ConvertFrom-Json } catch { $dom = $null }
    $uia = if ($null -ne $dom) { @($dom.controls | Where-Object { ([string]$_).StartsWith('control-volume-', [StringComparison]::Ordinal) }) | Select-Object -First 1 } else { $null }
    if ([string]::IsNullOrEmpty([string]$uia)) {
        Problem 'watch-keys-volume-bar: no control-volume-* among the shown controls of the bar'
        Stop-WatchPanel -At 'watch-keys-volume-bar' -Reason 'the bar has no volume control, so the step stops before OK'
    }
    # (20) left to the volume button; each key must change the ring, because OK on any other control must never be sent.
    $at = Move-WatchBarTo -Press $Press -Key 'left' -Uia ([string]$uia) -Max 4 -Step 'watch-keys-volume-bar'

    # (21) OK: the panel opens by the pointer arriving, the inset ring stands on the slider and nothing of the player changes.
    $resultsMark = Get-Count -App $App -Msg 'pageActionResult'
    Press-WatchKeyDom -App $App -Key 'ok' -Step 'watch-keys-volume-ok'
    $opened = Wait-For -Seconds 5 -Condition { $p = Get-WatchProbe; $p.panelKind -ceq 'volume' -and $p.insetRings -eq 1 }
    $open = Get-WatchProbe
    $openTargets = @(Get-ActionTargetsAfter -App $App -Before $resultsMark)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-volume-open'; before = $at; after = $open; targets = $openTargets; volume = $open.volume; muted = $open.muted })
    Assert-NoWatchPrompt -Step 'watch-keys-volume-open-assert'
    if (-not $opened) {
        Problem "watch-keys-volume-open: within 5 s no open volume panel with one inset ring: panel kind '$($open.panelKind)', inset rings $($open.insetRings)"
        Stop-WatchPanel -At 'watch-keys-volume-open' -Reason 'the volume panel did not open, so the step stops before Back'
    }
    if ($null -eq $open.panelRing -or $open.panelRing.kind -cne 'volume' -or $open.panelRing.uia -cne 'scrubber') { Problem "watch-keys-volume-open: the inset ring is on $($open.panelRing | ConvertTo-Json -Compress), expected the slider (scrubber)" }
    if ($open.rings -ne 0) { Problem "watch-keys-volume-open: $($open.rings) outer rings" }
    if (($openTargets -join ',') -cne 'panel') { Problem "watch-keys-volume-open: pageActionResult [$($openTargets -join ', ')], expected [panel]" }
    if (-not (Test-Near -Value $open.t -Target $t -Tolerance 0.5)) { Problem "watch-keys-volume-open: t went from $t to $($open.t)" }
    if ($open.paused -ne $true) { Problem 'watch-keys-volume-open: the pause ended' }
    if ($open.rate -ne $rate) { Problem "watch-keys-volume-open: the speed went from $rate to $($open.rate)" }
    if (-not (Test-Near -Value $open.volume -Target $volume0 -Tolerance 0.001) -or $open.muted -ne $muted0) { Problem "watch-keys-volume-open: the volume went from $volume0 (muted $muted0) to $($open.volume) (muted $($open.muted)): OK must open the panel only" }
    Save-Evidence -Stage 'watch-volume' -Window $window

    # (22) 3 s without a key: the panel the pointer opened stands while the driver holds the bar (the measure of AD-6 "OK na kontrolce", D6).
    Start-Sleep -Seconds 3
    $held = Get-WatchProbe
    $panelHeld = ($held.panelKind -ceq 'volume') -and ($held.insetRings -eq 1) -and ($null -ne $held.panelRing) -and ($held.panelRing.uia -ceq 'scrubber')
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-volume-hold'; panelHeld = $panelHeld; after = $held })
    Assert-NoWatchPrompt -Step 'watch-keys-volume-hold'
    if (-not $panelHeld) {
        Problem "watch-keys-volume-hold: panelHeld is false: after 3 s the panel kind is '$($held.panelKind)', inset rings $($held.insetRings), ring $($held.panelRing | ConvertTo-Json -Compress) (D6 of ticket 13.8: the panel does not stand against the move of the bar)"
        Stop-WatchPanel -At 'watch-keys-volume-hold' -Reason 'the volume panel did not stand 3 s while the bar was held, so the step stops before Back'
    }

    # (23) left, right and OK on the slider do nothing: no event, the value, the mute and the ring as they were.
    $keyTargets = New-Object System.Collections.Generic.List[string]
    foreach ($key in @('left', 'right', 'ok')) { $keyTargets.Add([string](& $Press $key "watch-keys-volume-$key")) }
    $keys = Get-WatchProbe
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-volume-keys'; keys = @('left', 'right', 'ok'); targets = $keyTargets.ToArray(); volume = $keys.volume; muted = $keys.muted; panelKind = $keys.panelKind; panelRing = $keys.panelRing })
    Assert-NoWatchPrompt -Step 'watch-keys-volume-keys'
    if ((@($keyTargets) -join ',') -cne 'none,none,none') { Problem "watch-keys-volume-keys: pageActionResult [$(@($keyTargets) -join ', ')] for left, right and OK, expected [none, none, none]" }
    if (-not (Test-Near -Value $keys.volume -Target $volume0 -Tolerance 0.001) -or $keys.muted -ne $muted0) { Problem "watch-keys-volume-keys: the volume went from $volume0 (muted $muted0) to $($keys.volume) (muted $($keys.muted))" }
    if ($keys.panelKind -cne 'volume' -or $keys.insetRings -ne 1 -or $null -eq $keys.panelRing -or $keys.panelRing.uia -cne 'scrubber') {
        Problem "watch-keys-volume-keys: the panel is '$($keys.panelKind)' with inset rings $($keys.insetRings) after left, right and OK, expected the volume panel with the ring on the slider"
        Stop-WatchPanel -At 'watch-keys-volume-keys' -Reason 'no volume panel with the ring on the slider, so the step stops before Back'
    }

    # (24) One step and back: down (up under 10 %), then the opposite key. Each is one press of the pointer on the slider.
    $first, $second = if ($volume0 -lt 0.1) { 'up', 'down' } else { 'down', 'up' }
    $sign = if ($first -ceq 'up') { 1 } else { -1 }
    $restored = $null
    try {
        $firstTarget = & $Press $first "watch-keys-volume-$first"
        [void](Wait-For -Seconds 3 -Condition { [math]::Abs([double](Get-WatchProbe).volume - $volume0) -ge 0.05 })
        $moved = Get-WatchProbe
        $secondTarget = & $Press $second "watch-keys-volume-$second"
        [void](Wait-For -Seconds 3 -Condition { [math]::Abs([double](Get-WatchProbe).volume - $volume0) -le 0.03 })
        $returned = Get-WatchProbe
        if (-not (Test-Near -Value $returned.volume -Target $volume0 -Tolerance 0.001) -or $returned.muted -ne $muted0) {
            # The press takes the mute off and lands on the nearest step, so the volume of the account is put back exactly.
            $restored = Set-WatchVolume -Volume $volume0 -Muted $muted0
            Start-Sleep -Milliseconds 500
        }
    }
    finally {
        # An error between the two keys must not leave the volume of the real account moved: put it back, and ignore a read that fails too.
        try {
            $now = Get-WatchProbe
            if (-not (Test-Near -Value $now.volume -Target $volume0 -Tolerance 0.001) -or $now.muted -ne $muted0) { [void](Set-WatchVolume -Volume $volume0 -Muted $muted0) }
        }
        catch { Note "watch-keys-volume-step: the volume could not be checked after the keys: $($_.Exception.Message)" }
    }
    $settled = Get-WatchProbe
    if ($null -ne $restored -and ($restored.volume -ceq 'failed' -or $restored.muted -ceq 'failed')) { Problem "watch-keys-volume-step: the volume of the account could not be put back through the player API or the video element ($($restored | ConvertTo-Json -Compress))" }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-volume-step'; keys = @($first, $second); targets = @([string]$firstTarget, [string]$secondTarget); before = $volume0; moved = $moved.volume; returned = $returned.volume; mutedBefore = $muted0; mutedAfter = $returned.muted; volumeRestored = $restored; settled = $settled.volume; panelKind = $settled.panelKind })
    Assert-NoWatchPrompt -Step 'watch-keys-volume-step'
    if ($firstTarget -cne 'panel') { Problem "watch-keys-volume-${first}: pageActionResult [$firstTarget], expected [panel]" }
    if ($secondTarget -cne 'panel') { Problem "watch-keys-volume-${second}: pageActionResult [$secondTarget], expected [panel]" }
    if ([math]::Abs(([double]$moved.volume - $volume0) - 0.1 * $sign) -gt 0.03) { Problem "watch-keys-volume-${first}: the volume went from $volume0 to $($moved.volume), expected 0.1 $(if ($sign -gt 0) { 'up' } else { 'down' }) +- 0.03" }
    if ([math]::Abs([double]$returned.volume - $volume0) -gt 0.03) { Problem "watch-keys-volume-${second}: the volume is $($returned.volume) after the way back, expected $volume0 +- 0.03" }
    if ($settled.panelKind -cne 'volume' -or $settled.insetRings -ne 1) {
        Problem "watch-keys-volume-step: the panel is '$($settled.panelKind)' with inset rings $($settled.insetRings) after the steps, expected the volume panel with the ring on the slider"
        Stop-WatchPanel -At 'watch-keys-volume-step' -Reason 'no volume panel, so the step stops before Back'
    }

    # (25) Back (W5): the panel closes, the ring goes to the volume button, and Back stays on /watch with the volume as before.
    $result = Send-WatchBack -App $App -Step 'watch-keys-volume-back' -Seconds 3 -Settled { $p = Get-WatchProbe; $null -eq $p.panelKind -and $p.insetRings -eq 0 -and ([string]$p.ringUia).StartsWith('control-volume-', [StringComparison]::Ordinal) }
    $after = $result.after
    $guard = $result.guard
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-volume-back'; before = $result.before; after = $after; handled = $result.handled; delivered = $result.delivered; screens = $result.screens; volume = $after.volume; muted = $after.muted; volumeStopped = $(if ($null -ne $guard) { $guard.volumeStopped } else { $null }); timelineStopped = $(if ($null -ne $guard) { $guard.timelineStopped } else { $null }); panelStopped = $(if ($null -ne $guard) { $guard.panelStopped } else { $null }); nextStopped = $(if ($null -ne $guard) { $guard.nextStopped } else { $null }) })
    Assert-NoWatchPrompt -Step 'watch-keys-volume-back'
    if ($result.delivered -ne 1) { Problem "watch-keys-volume-back: pageBackDelivered x$($result.delivered)" }
    if ($result.handled.Count -ne 1 -or $result.handled[0] -ne $true) { Problem "watch-keys-volume-back: pageBackResult x$($result.handled.Count), handled [$($result.handled -join ', ')], expected True" }
    if ($result.screens -ne 0) { Problem "watch-keys-volume-back: $($result.screens) new pageScreen, expected none: Back left /watch" }
    if ($result.dispatched -ne 0) { Problem "watch-keys-volume-back: trustedKeyDispatched x$($result.dispatched)" }
    if (-not (Test-Near -Value $after.t -Target $t -Tolerance 0.5)) { Problem "watch-keys-volume-back: t went from $t to $($after.t)" }
    if ($after.paused -ne $true) { Problem 'watch-keys-volume-back: the pause ended' }
    if ($after.rate -ne $rate) { Problem "watch-keys-volume-back: the speed went from $rate to $($after.rate)" }
    if (-not (Test-Near -Value $after.volume -Target $volume0 -Tolerance 0.001) -or $after.muted -ne $muted0) { Problem "watch-keys-volume-back: the volume went from $volume0 (muted $muted0) to $($after.volume) (muted $($after.muted))" }
    if ($null -eq $guard) { Problem 'watch-keys-volume-back: the guard state could not be read' }
    elseif ($guard.volumeStopped -ne 0) { Problem "watch-keys-volume-back: the guard stopped $($guard.volumeStopped) click(s) on the volume button (a click toggles the mute)" }
    elseif ($guard.timelineStopped -ne 0) { Problem "watch-keys-volume-back: the guard stopped $($guard.timelineStopped) pointer event(s) in the timeline" }
    elseif ($guard.panelStopped -ne 0) { Problem "watch-keys-volume-back: the guard stopped $($guard.panelStopped) click(s) or pointer press(es) on a panel item" }
    elseif ($guard.nextStopped -ne 0) { Problem "watch-keys-volume-back: the guard stopped $($guard.nextStopped) click(s) on control-next" }
    if (-not $result.settled) {
        if ($null -ne $after.panelKind -or $after.insetRings -ne 0) {
            Problem "watch-keys-volume-back: within 3 s the panel is still there ('$($after.panelKind)') or rings stay (outer $($after.rings), inset $($after.insetRings))"
            Stop-WatchPanel -At 'watch-keys-volume-back' -Reason 'the volume panel did not close, so the step stops before the timeline'
        }
        Problem "watch-keys-volume-back: the panel closed, but the ring is on '$($after.ringUia)' and not on the volume button"
        Stop-WatchPanel -At 'watch-keys-volume-back' -Reason 'the ring did not come back to the volume button, so the step stops before the timeline'
    }
    return $panelHeld
}

function Test-WatchTimeline {
    # Steps (26) to (30), ticket 13.8 (D4): with the ring on the volume button, up takes it to the timeline, up again does nothing, right and
    # left are the trusted `ArrowRight` and `ArrowLeft` (the same keys as when watching, never a pointer event on the timeline), and down
    # brings the ring back to the button it left. The position of the account goes back to where (28) found it.
    param($App, [scriptblock]$Press, $Before)
    $t = [double]$Before.t
    $buttonUia = [string]$Before.ringUia
    $paused = $Before.paused

    # (26) up: the outer ring is on the whole timeline.
    $dispatchedMark = Get-Count -App $App -Msg 'trustedKeyDispatched'
    $target = & $Press 'up' 'watch-keys-timeline-up'
    $onTimeline = Wait-For -Seconds 3 -Condition { (Get-WatchProbe).ringUia -ceq 'timeline' }
    $up = Get-WatchProbe
    Assert-NoWatchPrompt -Step 'watch-keys-timeline-up-assert'
    # (27) up on the timeline does nothing.
    $again = $null
    if ($onTimeline) { $again = & $Press 'up' 'watch-keys-timeline-up-again' }
    $stays = Get-WatchProbe
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-timeline-up'; from = $buttonUia; target = $target; againTarget = $again; after = $up; ringUiaAfterSecondUp = $stays.ringUia })
    if (-not $onTimeline) {
        Problem "watch-keys-timeline-up: within 3 s the ring is on '$($up.ringUia)' after up from '$buttonUia', expected timeline"
        Stop-WatchPanel -At 'watch-keys-timeline-up' -Reason 'the ring did not reach the timeline, so the step stops before the keys'
    }
    if ($target -cne 'ring') { Problem "watch-keys-timeline-up: pageActionResult [$target], expected [ring]" }
    if ($up.rings -ne 1 -or $up.insetRings -ne 0) { Problem "watch-keys-timeline-up: outer rings $($up.rings), inset rings $($up.insetRings), expected 1 and 0" }
    if ($again -cne 'none') { Problem "watch-keys-timeline-up: the second up gave pageActionResult [$again], expected [none]" }
    if ($stays.ringUia -cne 'timeline') {
        Problem "watch-keys-timeline-up: the ring is on '$($stays.ringUia)' after the second up, expected timeline"
        Stop-WatchPanel -At 'watch-keys-timeline-up' -Reason 'the ring left the timeline, so the step stops before the keys'
    }

    # (28) right is a trusted ArrowRight, and the player seeks. The position comes from the probe, so the pause of the account stands.
    $t1 = [double](Get-WatchProbe).t
    $resultsMark = Get-Count -App $App -Msg 'pageActionResult'
    Press-WatchKeyDom -App $App -Key 'right' -Trusted 'ArrowRight' -Step 'watch-keys-timeline-right'
    [void](Wait-For -Seconds 5 -Condition { [math]::Abs([double](Get-WatchProbe).t - $t1) -ge 0.5 })
    $right = Get-WatchProbe
    $rightTargets = @(Get-ActionTargetsAfter -App $App -Before $resultsMark)
    Assert-NoWatchPrompt -Step 'watch-keys-timeline-right-assert'
    # (29) left is a trusted ArrowLeft; then the position goes back to $t1 (a left skip can be up to 20 s).
    $resultsMark = Get-Count -App $App -Msg 'pageActionResult'
    Press-WatchKeyDom -App $App -Key 'left' -Trusted 'ArrowLeft' -Step 'watch-keys-timeline-left'
    [void](Wait-For -Seconds 5 -Condition { [math]::Abs([double](Get-WatchProbe).t - [double]$right.t) -ge 0.5 })
    $left = Get-WatchProbe
    $leftTargets = @(Get-ActionTargetsAfter -App $App -Before $resultsMark)
    Assert-NoWatchPrompt -Step 'watch-keys-timeline-left-assert'
    $return = Restore-WatchPosition -App $App -Target $t1 -Step 'watch-keys-timeline-restore'
    # A next-episode button on the way back (DW-146): no more keys, the step is not applicable from here.
    if ($null -ne $return.stoppedBy) { Stop-OnNextEpisode -Back $return -At 'watch-keys-timeline-restore' }
    $end = Get-WatchProbe
    $keys = @(Get-RunEntries -ProcessId $App.Id -Msg 'trustedKeyDispatched' | Select-Object -Skip $dispatchedMark | ForEach-Object { [string]$_.data.key })
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-timeline-seek'; t0 = $t1; right = $right.t; left = $left.t; end = $end.t; rightTargets = $rightTargets; leftTargets = $leftTargets; trustedKeys = $keys; ringUiaRight = $right.ringUia; ringUiaLeft = $left.ringUia; returnPresses = $return.presses; returnOffset = $return.offset })
    if (($rightTargets -join ',') -cne 'player') { Problem "watch-keys-timeline-right: pageActionResult [$($rightTargets -join ', ')], expected [player]" }
    if (($leftTargets -join ',') -cne 'player') { Problem "watch-keys-timeline-left: pageActionResult [$($leftTargets -join ', ')], expected [player]" }
    $moved = [double]$right.t - $t1
    if ($moved -le 0.5 -or $moved -gt 25) { Problem "watch-keys-timeline-right: t went from $t1 to $($right.t), expected 0.5 to 25 s on" }
    if ([double]$left.t -ge [double]$right.t - 0.5) { Problem "watch-keys-timeline-left: t went from $($right.t) to $($left.t), expected back" }
    if ($right.ringUia -cne 'timeline' -or $left.ringUia -cne 'timeline') { Problem "watch-keys-timeline-seek: the ring is on '$($right.ringUia)' after right and '$($left.ringUia)' after left, expected timeline" }
    if ($right.paused -ne $paused -or $left.paused -ne $paused) { Problem "watch-keys-timeline-seek: paused went from $paused to $($right.paused) and $($left.paused)" }
    if ($end.ringUia -cne 'timeline') {
        Problem "watch-keys-timeline-seek: the ring is on '$($end.ringUia)' after the way back, expected timeline"
        Stop-WatchPanel -At 'watch-keys-timeline-seek' -Reason 'the ring left the timeline, so the step stops before down'
    }

    # (30) down brings the ring back to the button it left.
    $target = & $Press 'down' 'watch-keys-timeline-down'
    $backOnRow = Wait-For -Seconds 3 -Condition { ([string](Get-WatchProbe).ringUia).StartsWith('control-volume-', [StringComparison]::Ordinal) }
    $down = Get-WatchProbe
    $guard = Get-GuardCounts
    Assert-NoWatchPrompt -Step 'watch-keys-timeline-down-assert'
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-timeline-down'; target = $target; after = $down; volumeStopped = $(if ($null -ne $guard) { $guard.volumeStopped } else { $null }); timelineStopped = $(if ($null -ne $guard) { $guard.timelineStopped } else { $null }); panelStopped = $(if ($null -ne $guard) { $guard.panelStopped } else { $null }); nextStopped = $(if ($null -ne $guard) { $guard.nextStopped } else { $null }) })
    if (-not $backOnRow) {
        Problem "watch-keys-timeline-down: within 3 s the ring is on '$($down.ringUia)' after down from the timeline, expected $buttonUia"
        Stop-WatchPanel -At 'watch-keys-timeline-down' -Reason 'the ring did not come back to the bar, so the step stops before Back'
    }
    if ($target -cne 'ring') { Problem "watch-keys-timeline-down: pageActionResult [$target], expected [ring]" }
    if ($null -eq $guard) { Problem 'watch-keys-timeline-down: the guard state could not be read' }
    elseif ($guard.timelineStopped -ne 0) { Problem "watch-keys-timeline-down: the guard stopped $($guard.timelineStopped) pointer event(s) in the timeline" }
    elseif ($guard.volumeStopped -ne 0) { Problem "watch-keys-timeline-down: the guard stopped $($guard.volumeStopped) click(s) on the volume button" }
    elseif ($guard.nextStopped -ne 0) { Problem "watch-keys-timeline-down: the guard stopped $($guard.nextStopped) click(s) on control-next" }
}

function Test-WatchMemory {
    # Steps (31) and (32), ticket 13.9 (D4), after (9) with the bar hidden: down puts the ring on the timeline, the control used last for this title
    # ((28) and (29) are keys of the timeline), and Back hides it again, on /watch. No OK goes anywhere.
    param($App, [scriptblock]$Press, $Before)
    $t = [double]$Before.t
    # (31) down: the outer ring is on the whole timeline at once, not on play/pause.
    $dispatchedMark = Get-Count -App $App -Msg 'trustedKeyDispatched'
    $target = & $Press 'down' 'watch-keys-memory-down'
    $onTimeline = Wait-For -Seconds 3 -Condition { $p = Get-WatchProbe; $p.ringUia -ceq 'timeline' -and $p.rings -eq 1 -and $p.insetRings -eq 0 }
    $up = Get-WatchProbe
    $dispatched = (Get-Count -App $App -Msg 'trustedKeyDispatched') - $dispatchedMark
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-memory-timeline'; target = $target; after = $up; ringUia = $up.ringUia; rings = $up.rings; insetRings = $up.insetRings; dispatched = $dispatched; paused = $up.paused; t = $up.t })
    Assert-NoWatchPrompt -Step 'watch-keys-memory-timeline'
    if (-not $onTimeline) {
        Problem "watch-keys-memory-timeline: within 3 s the ring is on '$($up.ringUia)' after down, expected timeline (the control used last): outer rings $($up.rings), inset rings $($up.insetRings)"
        Stop-WatchPanel -At 'watch-keys-memory-timeline' -Reason 'the ring did not come to the timeline, so the step stops before Back'
    }
    if ($target -cne 'ring') { Problem "watch-keys-memory-timeline: pageActionResult [$target], expected [ring]" }
    if ($dispatched -ne 0) { Problem "watch-keys-memory-timeline: trustedKeyDispatched x$dispatched" }
    if (-not (Test-Near -Value $up.t -Target $t -Tolerance 0.5)) { Problem "watch-keys-memory-timeline: t went from $t to $($up.t)" }
    if ($up.paused -ne $Before.paused) { Problem "watch-keys-memory-timeline: paused went from $($Before.paused) to $($up.paused)" }

    # (32) Back: the ring and the bar go, and Back stays on /watch.
    $result = Send-WatchBack -App $App -Step 'watch-keys-memory-back' -Seconds 2 -Settled { $p = Get-WatchProbe; $p.rings -eq 0 -and $p.insetRings -eq 0 }
    $after = $result.after
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-memory-back'; before = $result.before; after = $after; handled = $result.handled; delivered = $result.delivered; screens = $result.screens; dispatched = $result.dispatched; rings = $after.rings; insetRings = $after.insetRings; timelineStopped = $(if ($null -ne $result.guard) { $result.guard.timelineStopped } else { $null }) })
    Assert-NoWatchPrompt -Step 'watch-keys-memory-back'
    if ($result.delivered -ne 1) { Problem "watch-keys-memory-back: pageBackDelivered x$($result.delivered)" }
    if ($result.handled.Count -ne 1 -or $result.handled[0] -ne $true) { Problem "watch-keys-memory-back: pageBackResult x$($result.handled.Count), handled [$($result.handled -join ', ')], expected True" }
    if ($result.screens -ne 0) { Problem "watch-keys-memory-back: $($result.screens) new pageScreen, expected none: Back left /watch" }
    if ($result.dispatched -ne 0) { Problem "watch-keys-memory-back: trustedKeyDispatched x$($result.dispatched)" }
    if ($null -eq $result.guard) { Problem 'watch-keys-memory-back: the guard state could not be read' }
    elseif ($result.guard.timelineStopped -ne 0) { Problem "watch-keys-memory-back: the guard stopped $($result.guard.timelineStopped) pointer event(s) in the timeline" }
    elseif ($result.guard.nextStopped -ne 0) { Problem "watch-keys-memory-back: the guard stopped $($result.guard.nextStopped) click(s) on control-next" }
    if (-not $result.settled) {
        Problem "watch-keys-memory-back: within 2 s a ring stays (outer $($after.rings) on '$($after.ringUia)', inset $($after.insetRings))"
        Stop-WatchPanel -At 'watch-keys-memory-back' -Reason 'the bar kept its ring after Back, so the step stops before OK'
    }
}

# DW-146 and DW-147 (ticket 13.10): R5, the exit after a next-episode button and the stop of a way back at it. Step 14 calls them from
# steps-14-watch-keys.ps1, and Test-WatchTimeline above calls the stop; moved here from that file for its line limit (review of 13.10).
function Test-WatchR5 {
    # DW-147: OK on a skip button with the ring on it, once per run, at no cost for the account: the guard stops the click, and the
    # product sends no key. Without the conditions (a panel, the ring of the bar, no ring on the button, a next-episode button) no OK goes out.
    # Returns the `stopped` count of the guard after the OK, or $null when no OK was pressed.
    param($State, [string]$Step)
    if ($null -ne $script:watchR5) { return $null }
    $uia = [string]$State.uia
    $skipped = $null
    $probe = $null
    try { $probe = Get-WatchProbe } catch { $skipped = 'the probe failed'; Note "watch-keys: the probe failed before R5: $($_.Exception.Message)" }
    if ($null -eq $skipped) {
        if ($uia -notlike 'player-skip-*') { $skipped = 'not a skip button' }
        elseif ($null -ne $State.nextAt -or $probe.nextSeen -eq $true) { $skipped = 'the next-episode button is shown too' }
        elseif ($probe.panel -ne $false -or $null -ne $probe.panelKind) { $skipped = 'a panel is open, so OK belongs to it' }
        elseif ($null -ne $probe.ringUia) { $skipped = 'the bar has the ring, so OK belongs to it' }
        elseif (-not (Wait-For -Seconds 2 -Condition { try { ((Invoke-PageEvaluate -Expression $WatchDomExpression) | ConvertFrom-Json).ring -ceq $uia } catch { $false } })) { $skipped = 'no ring on the button within 2 s' }
    }
    # The ring wait above can take 2 s: read the guard again, so a next-episode button that showed meanwhile keeps the OK back.
    $stateNow = $null
    if ($null -eq $skipped) {
        try { $stateNow = (Invoke-PageEvaluate -Expression $WatchPromptStateExpression) | ConvertFrom-Json } catch { Note "watch-keys: the guard could not be read before R5: $($_.Exception.Message)" }
        if ($null -eq $stateNow) { $skipped = 'the guard could not be read before OK' } elseif ($null -ne $stateNow.nextAt) { $skipped = 'the next-episode button is shown too' }
    }
    if ($null -ne $skipped) {
        $script:watchR5 = [ordered]@{ uia = $uia; checked = $false; skipped = $skipped }
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-r5'; at = $Step; uia = $uia; checked = $false; skipped = $skipped })
        return $null
    }
    $stoppedBefore = [int]$stateNow.stopped
    $dispatchedBefore = Get-Count -App $app -Msg 'trustedKeyDispatched'
    $resultsBefore = Get-Count -App $app -Msg 'pageActionResult'
    Note "injected ok, R5 on $uia"
    Send-Key -Vk $vks['ok']
    [void](Wait-For -Seconds 3 -Condition { (Get-Count -App $app -Msg 'pageActionResult') -gt $resultsBefore })
    # A key of the OK can be logged after its result, as Press-WatchKeyDom waits for it.
    Start-Sleep -Milliseconds 500
    $stateAfter = $null
    try { $stateAfter = (Invoke-PageEvaluate -Expression $WatchPromptStateExpression) | ConvertFrom-Json } catch { Note "watch-keys: the guard could not be read after R5: $($_.Exception.Message)" }
    $stoppedAfter = if ($null -ne $stateAfter) { [int]$stateAfter.stopped } else { $null }
    $targets = @(Get-ActionTargetsAfter -App $app -Before $resultsBefore)
    # The arrows of a held series of f (R5 from `watch-keys-held`) can still come in after the mark; OK never sends an arrow.
    $dispatched = @(Get-RunEntries -ProcessId $app.Id -Msg 'trustedKeyDispatched' | Select-Object -Skip $dispatchedBefore | Where-Object { [string]$_.data.key -cnotlike 'Arrow*' }).Count
    $ringAfter = $false
    try { $ringAfter = ((Invoke-PageEvaluate -Expression $WatchDomExpression) | ConvertFrom-Json).ring -ceq $uia } catch { Note "watch-keys: the ring could not be read after R5: $($_.Exception.Message)" }
    if ($null -eq $stoppedAfter) { Problem "watch-keys-r5: the guard could not be read after OK on $uia" }
    elseif ($stoppedAfter -ne ($stoppedBefore + 1)) { Problem "watch-keys-r5: the guard stopped $($stoppedAfter - $stoppedBefore) click(s) after OK on $uia, expected 1" }
    if ($dispatched -ne 0) { Problem "watch-keys-r5: trustedKeyDispatched x$dispatched after OK on $uia, expected 0" }
    if ($targets.Count -lt 1 -or $targets[$targets.Count - 1] -cne 'prompt') { Problem "watch-keys-r5: pageActionResult target [$($targets -join ', ')] after OK on $uia, expected prompt" }
    if (-not $ringAfter) { Problem "watch-keys-r5: the ring is not on $uia after OK" }
    $script:watchR5 = [ordered]@{ uia = $uia; checked = $true; skipped = $null }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-r5'; at = $Step; uia = $uia; checked = $true; stoppedBefore = $stoppedBefore; stoppedAfter = $stoppedAfter; dispatched = $dispatched; targets = $targets; ringAfter = $ringAfter })
    return $stoppedAfter
}

function Test-NextLeft {
    # DW-146: the countdown of a next-episode button starts the next episode in 5-10 s: `leftAfterMs` is the time since the guard saw it.
    param($Record)
    $ms = $null
    try { $ms = (Get-WatchProbe).nextMs } catch { Note "watch-keys: the probe failed at the exit: $($_.Exception.Message)" }
    $Record['leftAfterMs'] = $ms
    if ($null -eq $ms) { Problem 'watch-keys-next-late: the guard state of the next-episode button is gone at the exit, so the time since it showed is unknown (a new document?)' }
    elseif ($ms -gt 5000) { Problem "watch-keys-next-late: left $ms ms after the next-episode button, its countdown is 5-10 s" }
}

function Stop-OnNextEpisode {
    # A way back that met a next-episode button (DW-146): no more keys. The marker `watch-prompt:` takes the step to the branch of that
    # button (no way back, /browse at once); the guard's own count of stopped clicks is read here.
    param($Back, [string]$At)
    # A guard that cannot be read gives null, not 0: the record then says the count is unknown.
    $guard = $null
    try { $guard = (Invoke-PageEvaluate -Expression $WatchPromptStateExpression) | ConvertFrom-Json } catch { Note "watch-keys: the guard could not be read at ${At}: $($_.Exception.Message)" }
    $script:watchPrompt = [ordered]@{ at = $At; uia = $Back.stoppedBy; t = $(if ($null -ne $guard) { $guard.nextT } else { $null }); stopped = $(if ($null -ne $guard) { [int]$guard.stopped } else { $null }) }
    throw "watch-prompt: $($Back.stoppedBy) at $At"
}
