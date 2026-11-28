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
         DW-146: the probe carries the guard's state (`promptSeen`, `nextSeen`, `nextMs`), so the waits of e, the series of f and the way
         back end at the next read after a button showed, with no more keys (f releases its key in `finally`). A next-episode button there
         takes the branch above; `leftAfterMs` (its sighting to the exit) above 5000 is the problem `watch-keys-next-late`. DW-147
         (`Test-WatchR5`): at the first skip button with the ring, no panel and no ring of the bar, one OK: the guard stops the click
         (`stopped` +1), no new `trustedKeyDispatched`, `pageActionResult {target: prompt}`, the ring stays; record `watch-keys-r5`,
         `summary.watchKeysR5`, problem `watch-keys-r5`. DW-156: c writes `watch-keys-paused-left` in every run (`before`, `sinceRightMs`,
         `series`, `after`, `dispatched`, `landed`, `bounds`, `inTime`, `outcome`: `seek`, `no-key`, `no-seek`, `played-on`,
         `out-of-bounds`); the arrow is never pressed twice. The way back's `offset` is the read that ended its loop, `offsetAfter` evidence.
         a. Within 30 s: `video`, `readyState` >= 3, `paused` false, `t` grows.
         b. OK: within 3 s `paused` true, `trustedKeyDispatched {key: Space}` +1, `keydown` +1. For 2 s `t` stands (0.5 s). Screenshot
            `watch-keys.png`.
         c. Paused, right: within 5 s from + 0.5 < `t` <= from + 10.5. left, from where the right landed: within 5 s
            from - 21 <= `t` <= from - 9.5. `paused` still true. up: `t` and `paused` unchanged, no new `trustedKeyDispatched`, 0 rings.
            down, right, left, right..., OK, the walk, Back, Back (tickets 12.9 and 13.6, EXPERIENCE W1, W3, W5, W10, W11), with page
            events and clicks only. First up to 10 s for Netflix to hide its idle controls (the shown `controls` of the `watch-keys-dom`
            read empty), so down takes the product's wake path as a user's remote does; controls that never hide are no problem, and
            the `watch-keys-bar` record says which it was (`controlsHidden`).
            (1) down: within 3 s one outer ring on play/pause (`ringUia` starts with `control-play-pause-`), no inset ring, `paused`
            and `t` unchanged, no new `trustedKeyDispatched`, `keydown` unchanged, `pageActionResult {target: ring}`, screenshot
            `watch-bar.png`. (2) right: the ring is on another control of the row of W10 (play/pause, volume, next episode, episodes,
            audio and subtitles, speed), `ring`. (3) 4 s after the key (counted from the key, not from the end of its checks): the same ring and a shown bar (the moves of the driver hold the
            bar past the 2.5 s of Netflix). (4) left: the ring is back on play/pause. (5) right, at most 5 times, until `ringUia` is
            `control-audio-subtitle`; each key must change the ring. (6) OK, only now: within 5 s the audio and subtitle panel is open
            with one inset ring, on the selected subtitle item (the evidence names its column and `selected`, never its language), 0
            outer rings, `paused` and `t` unchanged, no new `trustedKeyDispatched`, `keydown` unchanged, `pageActionResult {target:
            panel}`, screenshot `watch-panel.png`. (7) The walk (W3), no OK: down, up, left, right, each without a trusted key, put the
            inset ring on `{subtitle, not selected}`, `{subtitle, selected}`, `{audio, selected}`, `{subtitle, selected}`, with one inset
            ring, 0 outer rings, `paused` and `t` unchanged throughout; one `watch-keys-panel-walk` record. (8) Back (W5):
            `pageBackDelivered` +1, `pageBackResult {handled: true}`, within 3 s the panel is gone, no inset ring stays and the ring is
            on `control-audio-subtitle`, no new `pageScreen`, `paused` and `t` unchanged. (9) Back again: `handled: true`, within 2 s no
            ring of either variant stays, no new `pageScreen`, `paused` and `t` unchanged (`watch-keys-bar-back`).
            Between (8) and (9), ticket 13.7 (D7, `Test-WatchSidePanel` in steps-14-watch-panel.ps1) opens the speed panel and the episode
            panel from their buttons on the bar, each with the pointer arriving on the button, never a click: (10) right to `control-speed`
            (each key changes `ringUia`); (11) OK: within 5 s `panelKind` `speed`, one inset ring on the speed that is on, 0 outer
            rings, `pageActionResult {target: panel}`, `rate` as before; (12) 3 s without a key: the same panel and ring (`panelHeld`,
            the measure of AD-6 "OK na kontrolce"); (13) left or right and back: the ring leaves the speed that is on and returns,
            `ring`, `rate` as before; (14) Back: within 3 s the panel is gone and the ring is on `control-speed`, `handled: true`, no
            new `pageScreen`. (15) left, at most 2 times, to `control-episodes` (a film has none: `watch-keys-episodes-skipped` and on to
            (9)); (16) OK: `panelKind` `episodes`, the inset ring on the episode with `nowPlaying` true, the record holds
            `seasonShown` and `episodeShown`; (17) 3 s: `panelHeld`; (18) up and down: the ring leaves that episode and returns, no OK;
            (19) Back: the ring is on `control-episodes`, `handled: true`. Records `watch-keys-speed-open`, `-speed-hold`, `-speed-walk`,
            `-speed-back`, `watch-keys-episodes-open`, `-episodes-hold`, `-episodes-walk`, `-episodes-back` and `watch-keys-panel-held`
            hold numbers, booleans and `data-uia` only. A failure before an OK or a Back (`panelHeld` false included: D5) raises its
            problem and the marker `watch-panel:`. The guard also stops a click on a speed and the `pointerdown`, `mousedown` and `click`
            on an item of the episode panel, so a live run never changes the speed of the account or starts another episode.
            No OK goes anywhere
            but onto the audio and subtitle button: the guard stops a click on a panel item (`panelStopped`) and on `control-next`
            (`nextStopped`), both a problem when not 0, and a guard state that cannot be read is a problem too, so a live run never
            changes the account's audio or subtitles and never starts another episode. Each of the stops (no ring after down, a ring
            that does not move, hold or walk, no panel after OK, the panel closed in the walk, still open after Back, no ring on the
            button after Back, a ring that stays after the second Back) raises its problem and throws the marker `watch-panel:`
            (DW-179), which the step takes before `watch-prompt:`: no OK and no Back after it, the arrows bring the position back
            within 10 s of t0 only while the panel is closed and the ring of the bar is gone (the driver drops it 6 s after the
            last key, and the step waits up to 8 s; with an open panel or a ring they would move the ring; then `returnSkipped` and
            `exitOffset`, and a problem beyond 10 s), a `watch-keys-stopped` record (`at`, `reason`, `t0`), `keydown` zeroed, /browse
            with cards, and g and h skipped. The run goes on to step 15, so a known red panel is excluded by the step id `14` in
            `$ExcludedSteps` and not by `run aborted`; `14c` alone does not cover it, because 14c has no `Enter-Step` of its own.
            Ticket 13.8 (D4, `Test-WatchVolume` and `Test-WatchTimeline` in steps-14-watch-levels.ps1) goes on after the side panels:
            (20) left, at most 4 times, to `control-volume-*`; (21) OK: `panelKind` `volume`, one inset ring on the slider (`scrubber`),
            0 outer rings, `pageActionResult {target: panel}`, `volume` and `muted` as before; (22) 3 s: `panelHeld` (false stops the step:
            D6); (23) left, right and OK: `none`, nothing changes; (24) down (up under 10 %) and the other key: `panel` twice, the value
            0.1 +- 0.03 away and back, the volume of the account put back exactly (`volumeRestored`, also when a key throws); (25) Back: the
            panel is gone, the ring is on `control-volume-*`, `handled: true`; (26) up: `ringUia` `timeline`, `ring`; (27) up: `none`;
            (28) right: the trusted `ArrowRight`, `player`, `t` on; (29) left: the trusted `ArrowLeft`, `player`, then the way back to
            the position of (28); (30) down: the ring is on `control-volume-*`, `ring`. The guard counts a click on `control-volume-*`
            (`volumeStopped`) and the pointer in the timeline (`timelineStopped`), both a problem when not 0. Records `watch-keys-volume-open`,
            `-volume-hold`, `-volume-keys`, `-volume-step`, `-volume-back`, `watch-keys-volume-held`, `watch-keys-timeline-up`, `-timeline-seek`,
            `-timeline-down`. OK on the timeline is not pressed live (it would change the pause of the account): Vitest covers it.
            Ticket 13.9 (D4) adds the memory of the control used last and J5 through the bar. After (8), (8b) Back (`Send-WatchBack`): `handled:
            true`, within 2 s no ring, no new `pageScreen`, no trusted key, `t` and the pause as before (`watch-keys-j5-bar-back`); (8c) down:
            within 3 s `ringUia` `control-audio-subtitle` (the control used last, J5 step 6), one outer ring, `ring`, no trusted key
            (`watch-keys-j5-memory`). After (9), `Test-WatchMemory` in steps-14-watch-levels.ps1: (31) down: within 3 s `ringUia` `timeline`
            (the last use is (28) and (29)), one outer ring, `ring`, no trusted key, the pause as before (`watch-keys-memory-timeline`); (32)
            Back: within 2 s no ring, `handled: true`, no new `pageScreen` (`watch-keys-memory-back`). Each failure before an OK or a Back
            raises its problem and the marker `watch-panel:`; the key of the title never goes to the evidence.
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

function Test-WatchR5 {
    # DW-147: OK on a skip button with the ring on it, once per run, at no cost for the account: the guard stops the click, and the
    # product sends no key. Without the conditions (a panel, the ring of the bar, no ring on the button, a next-episode button) no OK goes out.
    # Returns the `stopped` count of the guard after the OK, or $null when no OK was pressed.
    param($State, [string]$Step)
    if ($null -ne $script:watchR5) { return $null }
    $uia = [string]$State.uia
    $skipped = $null
    $probe = $null
    try { $probe = Get-WatchProbe } catch { $skipped = "the probe failed: $($_.Exception.Message)" }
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
    $stateAfter = $null
    try { $stateAfter = (Invoke-PageEvaluate -Expression $WatchPromptStateExpression) | ConvertFrom-Json } catch { Note "watch-keys: the guard could not be read after R5: $($_.Exception.Message)" }
    $stoppedAfter = if ($null -ne $stateAfter) { [int]$stateAfter.stopped } else { $null }
    $targets = @(Get-ActionTargetsAfter -App $app -Before $resultsBefore)
    $dispatched = (Get-Count -App $app -Msg 'trustedKeyDispatched') - $dispatchedBefore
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
    # R5 (DW-147) goes before the marker: the one OK of the run, then the step is not applicable as before.
    $stoppedNow = Test-WatchR5 -State $state -Step $Step
    $script:watchPrompt = [ordered]@{ at = $Step; uia = [string]$state.uia; t = $state.t; stopped = $(if ($null -ne $stoppedNow) { $stoppedNow } else { [int]$state.stopped }) }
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
    $script:lastPressTicks = [System.Diagnostics.Stopwatch]::GetTimestamp()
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
    # left while `t` > $Target + 10 and right while `t` < $Target - 10, waiting for each seek, at most 12 presses. A next-episode button
    # seen by the guard (DW-146) ends the loop with no further key: its countdown starts the next episode, so `stoppedBy` names it and
    # the caller leaves the player. `offset` is the distance of the read that ended the loop (D5); `offsetAfter` is the read after the wait.
    param($App, [double]$Target, [string]$Step)
    $returnMark = Get-Count -App $App -Msg 'trustedKeyDispatched'
    $presses = 0
    $stoppedBy = $null
    while ($true) {
        $end = Get-WatchProbe
        if ($end.nextSeen -eq $true) { $stoppedBy = 'next-episode-seamless-button'; break }
        $now = [double]$end.t
        if ($presses -ge 12) { break }
        if ($now -gt ($Target + 10)) { $returnKey = 'left' } elseif ($now -lt ($Target - 10)) { $returnKey = 'right' } else { break }
        Send-Key -Vk $vks[$returnKey]
        $presses++
        [void](Wait-For -Seconds 3 -Condition { $read = Get-WatchProbe; $read.nextSeen -eq $true -or [math]::Abs([double]$read.t - $now) -ge 5 })
    }
    # A way back into an intro shows a button the problems below would not name.
    Save-WatchDom -Stage "$Step-back"
    if (-not (Wait-For -Seconds 5 -Condition { ((Get-Count -App $App -Msg 'trustedKeyDispatched') - $returnMark) -ge $presses })) { Problem "${Step}: fewer than $presses trustedKeyDispatched for the way back within 5 s" }
    $offset = [math]::Round([double]$end.t - $Target, 2)
    $offsetAfter = [math]::Round([double](Get-WatchProbe).t - $Target, 2)
    if ($null -eq $stoppedBy -and [math]::Abs($offset) -gt 10) { Problem "${Step}: $offset s from t0 after $presses presses, expected within 10" }
    return [pscustomobject]@{ presses = $presses; offset = $offset; offsetAfter = $offsetAfter; stoppedBy = $stoppedBy }
}

function Stop-OnNextEpisode {
    # A way back that met a next-episode button (DW-146): no more keys. The marker `watch-prompt:` takes the step to the branch of that
    # button (no way back, /browse at once); the guard's own count of stopped clicks is read here.
    param($Back, [string]$At)
    $stopped = 0
    try { $stopped = [int]((Invoke-PageEvaluate -Expression $WatchPromptStateExpression) | ConvertFrom-Json).stopped } catch { Note "watch-keys: the guard could not be read at ${At}: $($_.Exception.Message)" }
    $script:watchPrompt = [ordered]@{ at = $At; uia = $Back.stoppedBy; t = $null; stopped = $stopped }
    throw "watch-prompt: $($Back.stoppedBy) at $At"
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

# 14. Keys on /watch, on a progress-card only: another title would reach the account's history.
Enter-Step -Id '14' -Title 'watch keys'
$watchKeysRan = $false
$watchKeysNotApplicable = $null
$watchKeys = $null
# Set when a panel failure stopped the step (DW-179): g and h are skipped, and the verdict names the reason.
$watchKeysStopped = $null
$script:watchPrompt = $null
$script:watchPanel = $null
$script:watchR5 = $null
$script:lastPressTicks = 0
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
        $skippedTicks = [System.Diagnostics.Stopwatch]::GetTimestamp()
        $landed = [double]$skipped.t
        Assert-NoWatchPrompt -Step 'watch-keys-paused-right-assert'
        if (-not $rightInTime) { Problem "watch-keys-paused-right: t is $((Get-WatchProbe).t), expected above $($t0 + 0.5) and at most $($t0 + 10.5)" }
        $leftBefore = Get-WatchProbe
        $leftMark = Get-DispatchedOf -App $app -Key 'ArrowLeft'
        Press-WatchKeyDom -App $app -Key 'left' -Trusted 'ArrowLeft' -Step 'watch-keys-paused-left'
        $leftSeries = New-Object System.Collections.Generic.List[object]
        $leftClock = [System.Diagnostics.Stopwatch]::StartNew()
        $leftInTime = Wait-For -Seconds 5 -Condition {
            $read = Get-WatchProbe
            $leftSeries.Add([pscustomobject]@{ s = [math]::Round($leftClock.Elapsed.TotalSeconds, 2); t = $read.t; paused = $read.paused; seeking = $read.seeking; readyState = $read.readyState })
            $t = [double]$read.t
            $t -le [math]::Max(0.5, $landed - 9.5) -and $t -ge ($landed - 21)
        }
        $returnedTo = Get-WatchProbe
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-paused'; t0 = $t0; right = $skipped; left = $returnedTo })
        # DW-156: what the arrow did, from the reads around it. The arrow is not pressed again: a second press would hide the failure from the gate.
        $leftDispatched = (Get-DispatchedOf -App $app -Key 'ArrowLeft') - $leftMark
        $leftMoved = [math]::Abs([double]$returnedTo.t - [double]$leftBefore.t)
        $leftOutcome = if ($leftInTime) { 'seek' } elseif ($leftDispatched -eq 0 -or $returnedTo.keydown -eq $leftBefore.keydown) { 'no-key' } elseif ($returnedTo.paused -eq $true -and $leftMoved -lt 0.5) { 'no-seek' } elseif ($returnedTo.paused -eq $false -or [double]$returnedTo.t -gt ([double]$leftBefore.t + 0.5)) { 'played-on' } else { 'out-of-bounds' }
        $leftState = { param($read) [ordered]@{ t = $read.t; paused = $read.paused; readyState = $read.readyState; seeking = $read.seeking; keydown = $read.keydown } }
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-paused-left'; before = (& $leftState $leftBefore); sinceRightMs = [int][math]::Round(($script:lastPressTicks - $skippedTicks) * 1000.0 / [System.Diagnostics.Stopwatch]::Frequency); series = $leftSeries.ToArray(); after = (& $leftState $returnedTo); dispatched = $leftDispatched; landed = $landed; bounds = [ordered]@{ from = $landed - 21; to = [math]::Max(0.5, $landed - 9.5) }; inTime = $leftInTime; outcome = $leftOutcome })
        # The record is written first, also when a button showed at this press: the problem below is not raised then (the assertion throws).
        Assert-NoWatchPrompt -Step 'watch-keys-paused-left-assert'
        if (-not $leftInTime) { Problem "watch-keys-paused-left: t is $($returnedTo.t), expected from $($landed - 21) to $($landed - 9.5) (outcome $leftOutcome)" }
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
            # DW-146: a button seen by the guard ends the wait at once, the assertion below takes the marker.
            $jumped = Wait-For -Seconds 5 -Condition {
                $read = Get-WatchProbe
                if ($null -ne $read.promptSeen) { return $true }
                $over = [double]$read.t - $from - $clock.Elapsed.TotalSeconds
                if ($skip.key -ceq 'right') { $over -gt 0 -and $over -le 11 } else { $over -ge -21 -and ($over -le -9 -or [double]$read.t -le 0.5 + $clock.Elapsed.TotalSeconds) }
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
        $heldPrompt = $null
        $series.Add([pscustomobject]@{ s = 0; dt = 0 })
        Save-WatchDom -Stage 'watch-keys-held-before'
        Assert-NoWatchPrompt -Step 'watch-keys-held-before'
        Note 'injected right, held for 1200 ms'
        try {
            Send-KeyDown -Vk $vks['right']
            while ($clock.ElapsedMilliseconds -lt 1200 -and $null -eq $heldPrompt) {
                $read = Get-WatchProbe
                $series.Add([pscustomobject]@{ s = [math]::Round($clock.Elapsed.TotalSeconds, 3); dt = [math]::Round([double]$read.t - $from, 2) })
                $heldPrompt = $read.promptSeen
                Start-Sleep -Milliseconds 40
            }
        }
        finally { Send-KeyUp -Vk $vks['right'] }
        # DW-146: a button seen by the guard ends both loops; the marker is taken before the series is judged.
        while ($clock.ElapsedMilliseconds -lt 4000 -and $null -eq $heldPrompt) {
            $read = Get-WatchProbe
            $series.Add([pscustomobject]@{ s = [math]::Round($clock.Elapsed.TotalSeconds, 3); dt = [math]::Round([double]$read.t - $from, 2) })
            $heldPrompt = $read.promptSeen
            Start-Sleep -Milliseconds 80
        }
        Assert-NoWatchPrompt -Step 'watch-keys-held'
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
        # A next-episode button on the way back (DW-146): the catch below leaves the player at once, with no more keys.
        if ($null -ne $back.stoppedBy) { Stop-OnNextEpisode -Back $back -At 'watch-keys-held-back' }
        $watchKeys = [ordered]@{ heldActions = $heldActions; heldKeys = $heldKeys; heldSkips = $heldSkips; heldOverPassed = $heldOver; returnPresses = $back.presses; returnOffset = $back.offset; returnOffsetAfter = $back.offsetAfter }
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
            # The ring of the bar (ticket 13.6) goes by itself 6 s after the last key; while it stands an arrow moves it instead of seeking.
            if ($null -ne $here -and $null -ne $here.ringUia) {
                [void](Wait-For -Seconds 8 -Condition { try { $null -eq (Get-WatchProbe).ringUia } catch { $false } })
                try { $here = Get-WatchProbe } catch { $here = $null; Note "watch-keys: the probe failed after the stop: $($_.Exception.Message)" }
            }
            if ($null -eq $here -or $here.panel -ne $false -or $null -ne $here.ringUia) {
                $record.returnSkipped = if ($null -ne $here -and $here.panel -eq $true) { 'the panel is open, so an arrow would move its ring instead of seeking' } elseif ($null -ne $here -and $null -ne $here.ringUia) { 'the bar still has the ring, so an arrow would move it instead of seeking' } else { 'the panel state is unknown, so an arrow might move its ring instead of seeking' }
                if ($null -ne $here -and $null -ne $here.t) { $record.exitOffset = [math]::Round([double]$here.t - $reference, 2) }
                if ($null -ne $record.exitOffset -and [math]::Abs($record.exitOffset) -gt 10) { Problem "watch-keys-stopped: left $($record.exitOffset) s from t0 with the panel open, so no way back" }
                Note "watch-keys: stopped at $($stop.at), no way back ($($record.returnSkipped)); left $($record.exitOffset) s from t0"
            }
            else {
                $back = Restore-WatchPosition -App $app -Target $reference -Step 'watch-keys-stopped'
                $record.returnPresses = $back.presses
                if ($null -ne $back.stoppedBy) {
                    $record.returnSkipped = 'next-episode button on the way back: its countdown starts the next episode within 5-10 s, so the player is left at once'
                    $record.exitOffset = $back.offset
                    Test-NextLeft -Record $record
                    Note "watch-keys: stopped at $($stop.at); no more way back, $($record.returnSkipped); left $($record.exitOffset) s from t0"
                }
                else {
                    $record.returnOffset = $back.offset
                    Note ("watch-keys: stopped at {0}; back in {1} presses, {2} s from t0" -f $stop.at, $back.presses, $back.offset)
                }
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
            $r5Note = if ($null -eq $script:watchR5) { '' } elseif ($script:watchR5.checked) { "; R5 checked: OK clicked $($script:watchR5.uia) with no trusted key" } else { "; R5 not checked: $($script:watchR5.skipped)" }
            $watchKeysNotApplicable = "the player showed $($seen.uia) at $($seen.at) (t $seenT s), where OK goes to that button (R5), whose branch step 15 checks with -EpisodePrompts$r5Note"
            Note "watch-keys: not applicable from $($seen.at), $watchKeysNotApplicable; the guard stopped $($seen.stopped) click(s) on it"
            $record = [ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-not-applicable'; at = $seen.at; uia = $seen.uia; t = $seen.t; t0 = $reference; stopped = $seen.stopped; returnPresses = $null; returnOffset = $null; returnSkipped = $null; exitOffset = $null }
            if ($seen.uia -like 'next-episode-seamless-button*') {
                # Its countdown starts the next episode within 5-10 s, also when paused (step 15), and the way back can take ~40 s:
                # the player is left at once, so the account stays on this episode. Where it is left goes to the evidence, not to the
                # problems: the 10 s bound gives way here to the next episode it would start.
                $record.returnSkipped = 'next-episode button: its countdown starts the next episode within 5-10 s, so the player is left at once'
                $exitT = (Get-WatchProbe).t
                if ($null -ne $exitT) { $record.exitOffset = [math]::Round([double]$exitT - $reference, 2) }
                Test-NextLeft -Record $record
                Note "watch-keys: no way back, $($record.returnSkipped); left $($record.exitOffset) s from t0"
            }
            else {
                $back = Restore-WatchPosition -App $app -Target $reference -Step 'watch-keys-not-applicable'
                $record.returnPresses = $back.presses
                if ($null -ne $back.stoppedBy) {
                    # A next-episode button on the way back (DW-146): no more keys, the player is left at once.
                    $record.returnSkipped = 'next-episode button on the way back: its countdown starts the next episode within 5-10 s, so the player is left at once'
                    $record.exitOffset = $back.offset
                    Test-NextLeft -Record $record
                    Note "watch-keys: no more way back, $($record.returnSkipped); left $($record.exitOffset) s from t0"
                }
                else {
                    $record.returnOffset = $back.offset
                    Note ("watch-keys: back in {0} presses, {1} s from t0" -f $back.presses, $back.offset)
                }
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
