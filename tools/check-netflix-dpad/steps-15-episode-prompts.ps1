<#
    Step 15 of tools/check-netflix-dpad.ps1, which dot-sources this file inside its try, in step order. The functions here
    are the ones only this step calls. The description of the step, moved here from the script's help:

     15. Episode prompts, only with -EpisodePrompts, because the step seeks on the real account; without it a "not applicable" entry
         in the evidence and the exit code stays. With it, a part that cannot run has its reason in the evidence and in the verdict,
         and the exit code is 2. It needs a `progress-card` of a series: `control-episodes` or `control-next` in the player after the
         mouse moves, or `dropdown-toggle` on /title. A film, or no seek API of the player, does not apply. The evidence gets numbers,
         booleans and the `data-uia` of the buttons; the numbers of the episodes stay in variables, and -IntroEpisodeId comes only from
         the command line. Run it at most 3 times per implementation: each run moves the account's position by about 22 s.
         The check runs on the remembered tile of step 2, not necessarily the profile the id of -IntroEpisodeId came from, and that id on
         an episode with no history in the check's profile adds a continue-watching entry there.
         a. /watch/<jbv> of the card: the episode from the address and its start position t0.
         b. Intro, on -IntroEpisodeId or else on the card's episode: seek every 15 s up to 340 s, 2.2 s a step from the landing, up to
            a visible `player-skip-*`, with a sample of each step in the evidence. None: that part does not apply. Found: within 1 s one
            ring on it with no key and no click, its coordinates within 1 px before and after the ring. Screenshot
            `prompt-intro.png`. OK: `pageActionDelivered` +1, `trustedKeyDispatched` +0, `paused` unchanged, `t` grows over the time
            passed, the button goes. Within 1 s 0 rings. OK: `paused` true, `Space` +1. OK: `paused` false. Back to that episode's
            start and 22 s of play.
         c. Next episode, on the card's episode: the probe's capture on `window` stops only clicks on
            `[data-uia^="next-episode-seamless-button"]`, because otherwise the episode would change on the real account. Seek from
            d - 300 every 15 s up to the button; its countdown starts the next episode after 5-10 s, even after `video.pause()`, so from
            there the probe has 4 s. Within 2 s one ring on it with no key, its coordinates within 1 px before and after the ring.
            Screenshot `prompt-next.png`. OK: 1 caught click, `trustedKeyDispatched` +0, the same address. The probe clicks
            `watch-credits-seamless-button` in `finally`, and a timer on the page does it at 3.5 s whatever this script is doing.
            Within 1 s 0 rings. OK: `paused` true. OK: `paused` false.
         d. Back to t0 and 22 s of play: the same episode in the address and `t` within 30 s of t0, or FAIL saying that the account
            needs checking. When the next episode did start: back to the card's episode, t0, 22 s of play and a problem saying that
            the position of the next episode needs checking. Then /browse with cards.
         No physical remote and no TV here, and the next episode itself does not start: the whole-epic acceptance checks those.
#>
if ($MyInvocation.InvocationName -ne '.') { throw 'steps-15-episode-prompts.ps1 is dot-sourced by tools/check-netflix-dpad.ps1; run that script.' }

function Get-PromptState { return (Invoke-PageEvaluate -Expression $PromptStateExpression) | ConvertFrom-Json }

function Install-PromptWatch {
    # A second call on the same document replaces the first: the capture stays one listener.
    param([string]$Selector, [bool]$Guarded, [double]$SeekBack)
    $guard = if ($Guarded) { 'true' } else { 'false' }
    [void](Invoke-PageEvaluate -Expression $PromptWatchExpression.Replace('__SELECTOR__', $Selector).Replace('__GUARDED__', $guard).Replace('__SEEK_MS__', [string][long]($SeekBack * 1000)))
}

function Invoke-PlayerSeek {
    param([double]$Seconds)
    return (Invoke-PageEvaluate -Expression $PlayerSeekTemplate.Replace('__MS__', [string][long]($Seconds * 1000))) -eq $true
}

function Get-EpisodeNumber { return [string](Invoke-PageEvaluate -Expression $EpisodeNumberExpression) }

function Clear-PageKeydown {
    # The player's keys are expected on this document, and Open-Address reads its silence.
    [void](Invoke-PageEvaluate -Expression 'if(Array.isArray(console.info.msEntries))console.info.msKeydown=0;true')
}

function Open-PromptEpisode {
    # A new document on /watch, playing, with the window in front; returns its probe. The address stays out of every output.
    param($App, [IntPtr]$Window, [string]$Path, [string]$Step)
    Clear-PageKeydown
    $screensBefore = Get-Count -App $App -Msg 'pageScreen'
    Open-Address -Path $Path -Step $Step
    Wait-PageScreen -App $App -Before $screensBefore -Name 'watch' -Step $Step
    Confirm-Recorder
    Wait-AppFront -Window $Window -Step $Step
    $playing = Wait-For -Seconds 30 -Condition { try { Confirm-Recorder; $probe = Get-WatchProbe; $probe.readyState -ge 3 -and $probe.paused -eq $false } catch { $false } }
    $probe = Get-WatchProbe
    if (-not $playing) {
        Stop-IfBlocked
        throw "${Step}: not playing within 30 s: readyState $($probe.readyState), paused $($probe.paused)"
    }
    if (-not (Test-TimeGrows -From ([double]$probe.t) -Seconds 10)) {
        Stop-IfBlocked
        throw "${Step}: t stands at $($probe.t)"
    }
    return Get-WatchProbe
}

function Test-SeriesControls {
    # The player's controls show after the mouse moves; `control-episodes` and `control-next` exist only on a series.
    param([IntPtr]$Window)
    $rect = New-Object 'NetflixDpad.Native+RECT'
    if (-not $native::GetWindowRect($Window, [ref]$rect)) { throw 'prompts: GetWindowRect failed' }
    [void]$native::SetCursorPos([int](($rect.Left + $rect.Right) / 2), [int](($rect.Top + $rect.Bottom) / 2))
    $found = Wait-For -Seconds 4 -Condition {
        $native::mouse_event($MOUSEEVENTF_MOVE, 5, 0, 0, [UIntPtr]::Zero)
        (Invoke-PageEvaluate -Expression $SeriesControlsExpression) -eq $true
    }
    [void]$native::SetCursorPos($rect.Left + 2, $rect.Top + 2)
    return $found
}

function Wait-PromptSeen {
    # One step of a scan: the watch on the page reports the button. Without its state the document changed under the scan.
    param([double]$Seconds, [string]$Step)
    $seen = Wait-For -Seconds $Seconds -Condition { $null -ne (Get-PromptState).seenAt }
    if ($null -eq (Get-PromptState)) { throw "${Step}: the document changed during the scan" }
    return $seen
}

function Restore-EpisodePosition {
    # Back to the start position and 22 s of play, so the account keeps it. Runs in `finally`, so a failure here is a problem and not a throw.
    param($App, [IntPtr]$Window, [string]$Episode, [double]$Start, [string]$Step)
    try {
        if ((Get-EpisodeNumber) -cne $Episode) {
            Problem "${Step}: another episode started, so the position of the next episode on the account needs checking"
            [void](Open-PromptEpisode -App $App -Window $Window -Path "/watch/$Episode" -Step "$Step-reopen")
        }
        if (-not (Invoke-PlayerSeek -Seconds $Start)) { Problem "${Step}: the seek back failed, so the position on the account needs checking"; return }
        if (-not (Wait-For -Seconds 10 -Condition { Test-Near -Value ([double](Get-WatchProbe).t) -Target $Start -Tolerance 15 })) { Problem "${Step}: t is $((Get-WatchProbe).t) after the seek to $Start, so the position on the account needs checking" }
        if ((Get-WatchProbe).paused -eq $true) { Send-Key -Vk $vks['ok']; [void](Wait-For -Seconds 3 -Condition { (Get-WatchProbe).paused -eq $false }) }
        Start-Sleep -Seconds $ReturnPlaySeconds
        $probe = Get-WatchProbe
        $offset = [math]::Round([double]$probe.t - $Start, 2)
        $same = (Get-EpisodeNumber) -ceq $Episode
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Step; start = $Start; probe = $probe; offset = $offset; sameEpisode = $same })
        Note ("{0}: {1} s from the start after {2} s of play, same episode {3}" -f $Step, $offset, $ReturnPlaySeconds, $same)
        if (-not $same) { Problem "${Step}: the address is another episode, so the account needs checking" }
        if ([math]::Abs($offset) -gt $ReturnToleranceSeconds) { Problem "${Step}: $offset s from the start, expected within $ReturnToleranceSeconds, so the account needs checking" }
        if ($probe.paused -ne $false) { Problem "${Step}: paused after the way back, so the position on the account needs checking" }
    }
    catch { Problem "${Step}: the way back failed, so the account needs checking: $($_.Exception.Message)" }
}

function Assert-PromptBox {
    # The ring must not move the player: `scrollIntoView` of the ring once moved all of it by 45 px (evidence 20261101-011545).
    param([object]$State, [string]$Step)
    if ($null -eq $State.before -or $null -eq $State.after) { Problem "${Step}: no coordinates of the button before and after the ring"; return }
    foreach ($name in 'x', 'y', 'w', 'h') {
        if (-not (Test-Near -Value ([double]$State.before.$name) -Target ([double]$State.after.$name) -Tolerance 1)) { Problem "${Step}: $name of the button went from $($State.before.$name) to $($State.after.$name) with the ring" }
    }
}

function Assert-PromptEnd {
    # After OK used the button: 0 rings within 1 s, then OK pauses through `Space` and resumes through `video.play()`.
    param($App, [string]$Step)
    if (-not (Wait-For -Seconds 1 -Condition { (Get-WatchProbe).rings -eq 0 })) { Problem "${Step}: $((Get-WatchProbe).rings) rings 1 s after the button went" }
    $keydownBefore = (Get-WatchProbe).keydown
    Press-WatchKey -App $App -Key 'ok' -Trusted 'Space' -Step "$Step-pause"
    if (-not (Wait-For -Seconds 3 -Condition { (Get-WatchProbe).paused -eq $true })) { Problem "${Step}: paused is not true within 3 s of OK" }
    Press-WatchKey -App $App -Key 'ok' -Step "$Step-resume"
    if (-not (Wait-For -Seconds 3 -Condition { (Get-WatchProbe).paused -eq $false })) { Problem "${Step}: paused is not false within 3 s of OK" }
    $probe = Get-WatchProbe
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "$Step-end"; keydownBefore = $keydownBefore; probe = $probe })
    if ($probe.keydown -ne ($keydownBefore + 1)) { Problem "${Step}: keydown went from $keydownBefore to $($probe.keydown), expected +1" }
    if ($probe.rings -ne 0) { Problem "${Step}: $($probe.rings) rings after OK" }
}

# 15. The prompts of an episode, only on request, because this step seeks on the real account.
Enter-Step -Id '15' -Title 'episode prompts'
$episodePromptsRan = $false
$promptResult = [ordered]@{ requested = [bool]$EpisodePrompts; intro = $null; next = $null }
if (-not $EpisodePrompts) {
    Note 'episode-prompts: not applicable, no -EpisodePrompts'
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'episode-prompts'; notApplicable = 'the run has no -EpisodePrompts' })
}
else {
    [void](Wait-For -Seconds 8 -Condition { try { (Invoke-PageEvaluate -Expression "!!document.querySelector('a[data-uia=""progress-card""]')") -eq $true } catch { $false } })
    $promptJbv = Invoke-PageEvaluate -Expression $ProgressCardJbvExpression
    if ([string]::IsNullOrEmpty($promptJbv)) { $promptGaps.Add('no progress-card, so no title starts') }
    else {
        # a. The card's episode and where it stands. A film has neither control, and /title is the second look for a season list.
        $probe = Open-PromptEpisode -App $app -Window $window -Path "/watch/$promptJbv" -Step 'prompts-open'
        $cardEpisode = Get-EpisodeNumber
        $cardStart = [double]$probe.t
        if ($cardEpisode.Length -eq 0) { throw 'prompts-open: no episode number in the address' }
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'prompts-open'; start = $cardStart; probe = $probe })
        $isSeries = Test-SeriesControls -Window $window
        if (-not $isSeries) {
            $screensBefore = Get-Count -App $app -Msg 'pageScreen'
            Open-Address -Path "/title/$promptJbv" -Step 'prompts-title'
            Wait-PageScreen -App $app -Before $screensBefore -Name 'title' -Step 'prompts-title'
            $isSeries = Wait-For -Seconds 8 -Condition { try { Confirm-Recorder; (Invoke-PageEvaluate -Expression "!!document.querySelector('[data-uia=""dropdown-toggle""]')") -eq $true } catch { $false } }
            if ($isSeries) { [void](Open-PromptEpisode -App $app -Window $window -Path "/watch/$cardEpisode" -Step 'prompts-reopen') }
        }
        if (-not $isSeries) { $promptGaps.Add('the title of the progress-card is not a series') }
        elseif ((Invoke-PageEvaluate -Expression $PlayerApiExpression) -ne $true) { $promptGaps.Add('the player API for the seek is missing') }
        else {
            # b. The intro. The start is read before the first seek, and everything after that seek ends in the way back.
            $introOnCard = $IntroEpisodeId.Length -eq 0 -or $IntroEpisodeId -ceq $cardEpisode
            $introEpisode = if ($introOnCard) { $cardEpisode } else { $IntroEpisodeId }
            $introStart = $cardStart
            if (-not $introOnCard) { $introStart = [double](Open-PromptEpisode -App $app -Window $window -Path "/watch/$introEpisode" -Step 'prompts-intro-open').t }
            Install-PromptWatch -Selector $SkipSelector -Guarded $false -SeekBack $introStart
            try {
                $deliveredMark = Get-Count -App $app -Msg 'pageActionDelivered'
                $dispatchedMark = Get-Count -App $app -Msg 'trustedKeyDispatched'
                $found = $false
                # The 2.2 s count from the landing: an episode with nothing buffered can take longer than that to reach the target. The samples say why a scan found nothing.
                $scan = New-Object System.Collections.Generic.List[object]
                # No capture on this part, so the scan stays out of the credits of a short episode: their countdown would start the next episode. NaN comes back as null.
                $introDuration = Invoke-PageEvaluate -Expression $VideoDurationExpression
                $durationKnown = $null -ne $introDuration -and [double]$introDuration -gt 0
                $scanLast = if ($durationKnown) { [math]::Min($IntroScanLastSeconds, [double]$introDuration - $NextScanStopFromEndSeconds) } else { -1 }
                for ($at = 0; $at -le $scanLast -and -not $found; $at += $IntroScanStepSeconds) {
                    if (-not (Invoke-PlayerSeek -Seconds $at)) { throw 'prompts-intro: the seek failed' }
                    [void](Wait-For -Seconds 6 -Condition { $landing = Get-WatchProbe; $landing.readyState -ge 3 -and (Test-Near -Value ([double]$landing.t) -Target $at -Tolerance 12) })
                    $found = Wait-PromptSeen -Seconds $PromptScanStepWaitSeconds -Step 'prompts-intro'
                    $landing = Get-WatchProbe
                    $scan.Add([pscustomobject]@{ at = $at; t = $landing.t; readyState = $landing.readyState; inDom = (Get-PromptState).inDom; seen = $found })
                }
                Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'prompt-intro-scan'; duration = $introDuration; scanLast = $scanLast; samples = $scan.ToArray() })
                if (-not $found) {
                    # An episode too short for the scan read nothing, so it is not a gap of content (review of 6.23): its text has no reason in Get-PartialStepReason (FAIL).
                    if ($durationKnown -and $scan.Count -eq 0) { $promptGaps.Add('the episode is too short, so the intro scan did not run') }
                    elseif ($durationKnown) { $promptGaps.Add("no intro button in the first $([math]::Max(0, $scanLast)) s of the episode") }
                    else { $promptGaps.Add('the duration of the episode is unknown, so the intro scan did not run') }
                    $promptResult['intro'] = [ordered]@{ ran = $false; steps = $scan.Count }
                }
                else {
                    $ringed = Wait-For -Seconds 1.5 -Condition { $null -ne (Get-PromptState).ringAt }
                    $state = Get-PromptState
                    Save-Evidence -Stage 'prompt-intro' -Window $window -Extra @{ prompt = $state }
                    if (-not $ringed) { Problem 'prompts-intro: no ring on the button within 1.5 s' }
                    elseif ([double]$state.ringMs -gt 1000) { Problem "prompts-intro: the ring came $($state.ringMs) ms after the button, expected within 1000" }
                    if ($state.rings -ne 1 -or [string]$state.ringUia -notlike 'player-skip-*') { Problem "prompts-intro: rings $($state.rings), on $($state.ringUia), expected 1 on the button" }
                    if ($state.clicks -ne 0) { Problem "prompts-intro: $($state.clicks) clicks on the button with no OK" }
                    Assert-PromptBox -State $state -Step 'prompts-intro'
                    if ((Get-Count -App $app -Msg 'pageActionDelivered') -ne $deliveredMark) { Problem 'prompts-intro: a delivery before OK' }
                    if ((Get-Count -App $app -Msg 'trustedKeyDispatched') -ne $dispatchedMark) { Problem 'prompts-intro: a trustedKeyDispatched before OK' }
                    $before = Get-WatchProbe
                    $clock = [System.Diagnostics.Stopwatch]::StartNew()
                    Press-WatchKey -App $app -Key 'ok' -Step 'prompts-intro-ok'
                    $skipped = Wait-For -Seconds 5 -Condition { ([double](Get-WatchProbe).t - [double]$before.t - $clock.Elapsed.TotalSeconds) -gt 1 }
                    $gone = Wait-For -Seconds 5 -Condition { (Get-PromptState).visible -eq $false }
                    $after = Get-WatchProbe
                    $state = Get-PromptState
                    $overPassed = [math]::Round([double]$after.t - [double]$before.t - $clock.Elapsed.TotalSeconds, 2)
                    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'prompt-intro-ok'; before = $before; after = $after; overPassed = $overPassed; gone = $gone; prompt = $state })
                    if (-not $skipped) { Problem "prompts-intro-ok: t is $overPassed s over the time passed, expected a skip" }
                    if (-not $gone) { Problem 'prompts-intro-ok: the button is still there 5 s after the skip' }
                    if ($after.paused -ne $before.paused) { Problem "prompts-intro-ok: paused went from $($before.paused) to $($after.paused)" }
                    if ($after.keydown -ne $before.keydown) { Problem "prompts-intro-ok: keydown went from $($before.keydown) to $($after.keydown)" }
                    if ($state.clicks -ne 1) { Problem "prompts-intro-ok: $($state.clicks) clicks on the button, expected 1" }
                    Assert-PromptEnd -App $app -Step 'prompts-intro'
                    $promptResult['intro'] = [ordered]@{ ran = $true; ringMs = $state.ringMs; overPassed = $overPassed }
                    $episodePromptsRan = $true
                }
            }
            finally { Restore-EpisodePosition -App $app -Window $window -Episode $introEpisode -Start $introStart -Step 'prompts-intro-return' }

            # c. The next episode. Everything from the first seek on is on the card's episode, under the capture and the timer on the page.
            $nextRead = [double](Open-PromptEpisode -App $app -Window $window -Path "/watch/$cardEpisode" -Step 'prompts-next-open').t
            Install-PromptWatch -Selector $NextSelector -Guarded $true -SeekBack $cardStart
            try {
                $deliveredMark = Get-Count -App $app -Msg 'pageActionDelivered'
                $dispatchedMark = Get-Count -App $app -Msg 'trustedKeyDispatched'
                $keydownMark = (Get-WatchProbe).keydown
                $duration = [double](Invoke-PageEvaluate -Expression $VideoDurationExpression)
                Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'prompts-next-start'; start = $cardStart; readAgain = $nextRead; duration = $duration })
                $at = [math]::Max(0, [math]::Floor($duration - $NextScanFromEndSeconds))
                $found = $null -ne (Get-PromptState).seenAt
                while (-not $found -and $at -le ($duration - $NextScanStopFromEndSeconds)) {
                    if (-not (Invoke-PlayerSeek -Seconds $at)) { throw 'prompts-next: the seek failed' }
                    $found = Wait-PromptSeen -Seconds $PromptScanStepWaitSeconds -Step 'prompts-next'
                    $at += $IntroScanStepSeconds
                }
                if (-not $found) {
                    $promptGaps.Add('no next-episode button near the end of the episode')
                    $promptResult['next'] = [ordered]@{ ran = $false; duration = $duration }
                }
                else {
                    # From here the button's 4 s run: no log reads before the credits, only what the page can answer at once.
                    try {
                        $ringed = Wait-For -Seconds 2 -Condition { $null -ne (Get-PromptState).ringAt }
                        $ringState = Get-PromptState
                        Save-Evidence -Stage 'prompt-next' -Window $window -Extra @{ prompt = $ringState }
                        Note 'injected ok, prompts-next-ok'
                        Send-Key -Vk $vks['ok']
                        [void](Wait-For -Seconds 1 -Condition { (Get-PromptState).intercepted -ge 1 })
                        $okState = Get-PromptState
                    }
                    finally {
                        try { [void](Invoke-PageEvaluate -Expression 'console.info.msCredits(false)') }
                        catch { Problem "prompts-next: the probe's click on the credits failed: $($_.Exception.Message)" }
                    }
                    [void](Wait-For -Seconds 1 -Condition { (Get-PromptState).visible -eq $false })
                    $state = Get-PromptState
                    $sameEpisode = (Get-EpisodeNumber) -ceq $cardEpisode
                    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'prompt-next-ok'; ring = $ringState; ok = $okState; end = $state; sameEpisode = $sameEpisode })
                    if (-not $ringed) { Problem 'prompts-next: no ring on the button within 2 s' }
                    elseif ([double]$ringState.ringMs -gt 2000) { Problem "prompts-next: the ring came $($ringState.ringMs) ms after the button, expected within 2000" }
                    if ($ringState.rings -ne 1 -or [string]$ringState.ringUia -notlike 'next-episode-seamless-button*') { Problem "prompts-next: rings $($ringState.rings), on $($ringState.ringUia), expected 1 on the button" }
                    if ($ringState.clicks -ne 0) { Problem "prompts-next: $($ringState.clicks) clicks on the button with no OK" }
                    Assert-PromptBox -State $ringState -Step 'prompts-next'
                    if ($okState.intercepted -ne 1 -or [string]$okState.interceptedUia -notlike 'next-episode-seamless-button*') { Problem "prompts-next-ok: $($okState.intercepted) caught clicks, on $($okState.interceptedUia), expected 1 on the button" }
                    if ($state.creditsAuto -eq $true) { Problem 'prompts-next: the timer on the page had to end the button, so this script was too slow' }
                    if ($null -eq $state.creditsMs -or [double]$state.creditsMs -gt 4000) { Problem "prompts-next: the credits were clicked $($state.creditsMs) ms after the button, expected within 4000" }
                    if ($state.visible -ne $false) { Problem 'prompts-next: the button is still there 1 s after the click on the credits' }
                    if (-not $sameEpisode) { Problem 'prompts-next-ok: the address changed' }
                    Assert-OneDelivered -App $app -Key 'ok' -Before $deliveredMark -Step 'prompts-next-ok'
                    if ((Get-Count -App $app -Msg 'trustedKeyDispatched') -ne $dispatchedMark) { Problem 'prompts-next-ok: a trustedKeyDispatched' }
                    if ((Get-WatchProbe).keydown -ne $keydownMark) { Problem "prompts-next-ok: keydown went from $keydownMark to $((Get-WatchProbe).keydown)" }
                    Assert-PromptEnd -App $app -Step 'prompts-next'
                    $promptResult['next'] = [ordered]@{ ran = $true; ringMs = $ringState.ringMs; creditsMs = $state.creditsMs; duration = $duration }
                    $episodePromptsRan = $true
                }
            }
            # d. Back to the start of this step: the position read again in c can already hold the seconds played in a and b.
            finally { Restore-EpisodePosition -App $app -Window $window -Episode $cardEpisode -Start $cardStart -Step 'prompts-next-return' }
        }
        Clear-PageKeydown
        Open-BrowseWithCards -Window $window -Step 'prompts-end'
    }
    foreach ($gap in $promptGaps) { Note "episode-prompts: not applicable: $gap" }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'episode-prompts'; ran = $episodePromptsRan; gaps = @($promptGaps); result = $promptResult })
}
