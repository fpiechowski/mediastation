<#
    Step 14 of tools/check-netflix-dpad.ps1, which dot-sources this file inside its try, in step order. The functions here
    are the ones only this step calls. The description of the step, moved here from the script's help:

     14. Keys on /watch, only with `a[data-uia="progress-card"]`: /watch/<jbv> of that card, `pageScreen watch`. Not through OK on
         `play-button`, because the one run that did started its episode at 0 on the real account (evidence 20261101-000340). Without the
         card a "not applicable" entry in the evidence, the exit code stays, and `summary.watchKeysRan` and the verdict say so. The probe
         reads only `paused`, `t`, `readyState`, the rings and `keydown`, and the evidence gets numbers and booleans. The step ends
         within 10 s of where it started, so the position of the account can move by that much.
         A seek lands on the key frame at or before its target, and key frames can be almost 10 s apart, so a right skip is at most
         about 10 s and a left skip at least about 10 s, up to about 20 s.
         a. Within 30 s: `video`, `readyState` >= 3, `paused` false, `t` grows.
         b. OK: within 3 s `paused` true, `trustedKeyDispatched {key: Space}` +1, `keydown` +1. For 2 s `t` stands (0.5 s). Screenshot
            `watch-keys.png`.
         c. Paused, right: within 5 s from + 0.5 < `t` <= from + 10.5. left, from where the right landed: within 5 s
            from - 21 <= `t` <= from - 9.5. `paused` still true. up and down: `t` and `paused` unchanged, no new `trustedKeyDispatched`, 0 rings.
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

# 14. Keys on /watch, on a progress-card only: another title would reach the account's history.
Enter-Step -Id '14' -Title 'watch keys'
$watchKeysRan = $false
$watchKeys = $null
[void](Wait-For -Seconds 8 -Condition { try { (Invoke-PageEvaluate -Expression "!!document.querySelector('a[data-uia=""progress-card""]')") -eq $true } catch { $false } })
$watchJbv = Invoke-PageEvaluate -Expression "(()=>{const a=document.querySelector('a[data-uia=""progress-card""]');return a?new URL(a.href).searchParams.get('jbv'):null;})()"
if ([string]::IsNullOrEmpty($watchJbv)) {
    Note 'watch-keys: not applicable, no progress-card'
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys'; notApplicable = 'no progress-card, so no title starts' })
}
else {
    $screensBefore = Get-Count -App $app -Msg 'pageScreen'
    $dispatchedStart = Get-Count -App $app -Msg 'trustedKeyDispatched'
    # By address, not with OK on `play-button`: the account is real, and the one run through `play-button` started its episode at 0 (evidence 20261101-000340), while the address resumed in all 8 runs.
    Open-Address -Path "/watch/$watchJbv" -Step 'watch-keys'
    Wait-PageScreen -App $app -Before $screensBefore -Name 'watch' -Step 'watch-keys'
    Confirm-Recorder
    Wait-AppFront -Window $window -Step 'watch-keys'

    # a. Playing. Without it the rest measures nothing, and only the state goes to the evidence.
    $playing = Wait-For -Seconds 30 -Condition { try { Confirm-Recorder; $probe = Get-WatchProbe; $probe.readyState -ge 3 -and $probe.paused -eq $false } catch { $false } }
    $probe = Get-WatchProbe
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-a'; probe = $probe })
    if (-not $playing) {
        Stop-IfBlocked
        throw "watch-keys-a: not playing within 30 s: readyState $($probe.readyState), paused $($probe.paused)"
    }
    if (-not (Test-TimeGrows -From ([double]$probe.t) -Seconds 10)) {
        Stop-IfBlocked
        throw "watch-keys-a: t stands at $($probe.t)"
    }
    if ($probe.rings -ne 0) { Problem "watch-keys-a: $($probe.rings) rings" }

    # b. OK pauses.
    $keydownBefore = (Get-WatchProbe).keydown
    Press-WatchKey -App $app -Key 'ok' -Trusted 'Space' -Step 'watch-keys-pause'
    if (-not (Wait-For -Seconds 3 -Condition { (Get-WatchProbe).paused -eq $true })) { Problem 'watch-keys-pause: paused is not true within 3 s of OK' }
    $paused = Get-WatchProbe
    if ($paused.keydown -ne ($keydownBefore + 1)) { Problem "watch-keys-pause: keydown went from $keydownBefore to $($paused.keydown), expected +1" }
    if ($paused.rings -ne 0) { Problem "watch-keys-pause: $($paused.rings) rings" }
    Start-Sleep -Seconds 2
    $still = Get-WatchProbe
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-pause'; before = $paused; after = $still })
    if (-not (Test-Near -Value $still.t -Target $paused.t -Tolerance 0.5)) { Problem "watch-keys-pause: t went from $($paused.t) to $($still.t) on pause" }
    Save-Evidence -Stage 'watch-keys' -Window $window

    # c. Paused: the arrows skip and leave it paused, up and down do nothing.
    # A seek lands on the key frame at or before its target, so the bounds are not symmetric: a right skip is at most about 10 s,
    # and a left skip at least about 10 s and, with key frames almost 10 s apart, up to about 20 s. Together they still pin 10 s from both sides.
    $t0 = [double]$still.t
    Press-WatchKey -App $app -Key 'right' -Trusted 'ArrowRight' -Step 'watch-keys-paused-right'
    if (-not (Wait-For -Seconds 5 -Condition { $t = [double](Get-WatchProbe).t; $t -gt ($t0 + 0.5) -and $t -le ($t0 + 10.5) })) { Problem "watch-keys-paused-right: t is $((Get-WatchProbe).t), expected above $($t0 + 0.5) and at most $($t0 + 10.5)" }
    $skipped = Get-WatchProbe
    $landed = [double]$skipped.t
    Press-WatchKey -App $app -Key 'left' -Trusted 'ArrowLeft' -Step 'watch-keys-paused-left'
    if (-not (Wait-For -Seconds 5 -Condition { $t = [double](Get-WatchProbe).t; $t -le [math]::Max(0.5, $landed - 9.5) -and $t -ge ($landed - 21) })) { Problem "watch-keys-paused-left: t is $((Get-WatchProbe).t), expected from $($landed - 21) to $($landed - 9.5)" }
    $returnedTo = Get-WatchProbe
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-paused'; t0 = $t0; right = $skipped; left = $returnedTo })
    if ($skipped.paused -ne $true -or $returnedTo.paused -ne $true) { Problem 'watch-keys-paused: the arrows ended the pause' }
    foreach ($key in 'up', 'down') {
        $before = Get-WatchProbe
        Press-WatchKey -App $app -Key $key -Step "watch-keys-$key"
        $after = Get-WatchProbe
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "watch-keys-$key"; before = $before; after = $after })
        if (-not (Test-Near -Value $after.t -Target $before.t -Tolerance 0.5)) { Problem "watch-keys-${key}: t went from $($before.t) to $($after.t)" }
        if ($after.paused -ne $true) { Problem "watch-keys-${key}: the pause ended" }
        if ($after.rings -ne 0) { Problem "watch-keys-${key}: $($after.rings) rings" }
        if ($after.keydown -ne $before.keydown) { Problem "watch-keys-${key}: keydown went from $($before.keydown) to $($after.keydown)" }
    }

    # d. OK resumes.
    $before = Get-WatchProbe
    Press-WatchKey -App $app -Key 'ok' -Step 'watch-keys-resume'
    if (-not (Wait-For -Seconds 3 -Condition { (Get-WatchProbe).paused -eq $false })) { Problem 'watch-keys-resume: paused is not false within 3 s of OK' }
    if ((Get-WatchProbe).keydown -ne $before.keydown) { Problem "watch-keys-resume: keydown went from $($before.keydown) to $((Get-WatchProbe).keydown), expected no key: OK on a paused video is video.play()" }
    if (-not (Test-TimeGrows -From ([double]$before.t) -Seconds 10)) { Problem "watch-keys-resume: t stands at $($before.t)" }

    # e. Playing: the jump is what is left over the time passed, with the key-frame bounds of step c.
    foreach ($skip in @(@{ key = 'right'; trusted = 'ArrowRight'; bounds = 'above 0 and at most 11' }, @{ key = 'left'; trusted = 'ArrowLeft'; bounds = 'from -21 to -9' })) {
        $from = [double](Get-WatchProbe).t
        $clock = [System.Diagnostics.Stopwatch]::StartNew()
        Press-WatchKey -App $app -Key $skip.key -Trusted $skip.trusted -Step "watch-keys-playing-$($skip.key)"
        $jumped = Wait-For -Seconds 5 -Condition {
            $over = [double](Get-WatchProbe).t - $from - $clock.Elapsed.TotalSeconds
            if ($skip.key -ceq 'right') { $over -gt 0 -and $over -le 11 } else { $over -ge -21 -and ($over -le -9 -or [double](Get-WatchProbe).t -le 0.5 + $clock.Elapsed.TotalSeconds) }
        }
        $over = [math]::Round([double](Get-WatchProbe).t - $from - $clock.Elapsed.TotalSeconds, 2)
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "watch-keys-playing-$($skip.key)"; overPassed = $over; jumped = $jumped })
        if (-not $jumped) { Problem "watch-keys-playing-$($skip.key): $over s over the time passed, expected $($skip.bounds)" }
    }

    # f. Held right: one key for each action, then back to t0. In `finally`: a key left down would keep repeating.
    $from = [double](Get-WatchProbe).t
    $actionsMark = Get-Count -App $app -Msg 'action'
    $rightMark = Get-DispatchedOf -App $app -Key 'ArrowRight'
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    $series = New-Object System.Collections.Generic.List[object]
    $series.Add([pscustomobject]@{ s = 0; dt = 0 })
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
    if ($heldActions -lt 4) { Problem "watch-keys-held: $heldActions actions of right, expected at least 4" }
    if ($heldKeys -ne $heldActions) { Problem "watch-keys-held: trustedKeyDispatched x$heldKeys for $heldActions actions" }
    if ($heldSkips -lt 3) { Problem "watch-keys-held: $heldSkips skips in the series, at most $heldOver s over the time passed, expected at least 3 skips" }
    # Back in a closed loop, because a left skip can be up to 20 s, so counting the presses does not return to the start.
    $returnMark = Get-Count -App $app -Msg 'trustedKeyDispatched'
    $returnPresses = 0
    while ($returnPresses -lt 12) {
        $now = [double](Get-WatchProbe).t
        if ($now -gt ($t0 + 10)) { $returnKey = 'left' } elseif ($now -lt ($t0 - 10)) { $returnKey = 'right' } else { break }
        Send-Key -Vk $vks[$returnKey]
        $returnPresses++
        [void](Wait-For -Seconds 3 -Condition { [math]::Abs([double](Get-WatchProbe).t - $now) -ge 5 })
    }
    if (-not (Wait-For -Seconds 5 -Condition { ((Get-Count -App $app -Msg 'trustedKeyDispatched') - $returnMark) -ge $returnPresses })) { Problem "watch-keys-held: fewer than $returnPresses trustedKeyDispatched for the way back within 5 s" }
    $returnOffset = [math]::Round([double](Get-WatchProbe).t - $t0, 2)
    if ([math]::Abs($returnOffset) -gt 10) { Problem "watch-keys-held: $returnOffset s from t0 after $returnPresses presses, expected within 10" }
    $watchKeys = [ordered]@{ heldActions = $heldActions; heldKeys = $heldKeys; heldSkips = $heldSkips; heldOverPassed = $heldOver; returnPresses = $returnPresses; returnOffset = $returnOffset }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-held'; result = $watchKeys })
    Note ("held right: {0} actions, {1} trustedKeyDispatched, at most {2} s over the time passed; back in {3} presses, {4} s from t0" -f $heldActions, $heldKeys, $heldOver, $returnPresses, $returnOffset)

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
    if ($after.keydown -ne $dispatchedHere) { Problem "watch-keys: the page saw keydown x$($after.keydown) for $dispatchedHere trustedKeyDispatched" }
    [void](Invoke-PageEvaluate -Expression 'console.info.msKeydown=0;true')
    Open-BrowseWithCards -Window $window -Step 'watch-keys-end'
    $watchKeysRan = $true
}
