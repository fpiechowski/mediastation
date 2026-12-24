<#
.SYNOPSIS
    Story 7.17, 7.18, 7.19 and 7.29 check (AD-5, AD-6, AD-7, AD-14): leaving Netflix stops the episode, OK resumes it with `video.play()`, an error screen on
    /watch/<id> reloads that address with the episode standing until OK, closing goes through `prepareClose` to /browse, and the tile names a paused title
    only while one is paused, live on this machine, on a copy of the Netflix profile.

.DESCRIPTION
    Windows PowerShell, no elevation. The published app is copied to %TEMP% and runs a throwaway web tile `netflix-pause-check`
    (service netflix, Edge, cdpPort 9235) with its own profile `profiles\netflix-pause-check`, a robocopy of `profiles\netflix` without
    caches. The copy and the install copy are deleted and the real `apps.json` is put back in `finally`. While `foreground.lock` of the
    pause measurement names a live process the script waits.

    The Shell is read the way a person sees it (story 7.29): `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=--remote-debugging-port=9236` is set for the start of
    the app only, and one `Runtime.evaluate` on the Shell's page gives booleans about this check's tile line, never its text. The tile's Edge must not get that port.

    The check is strictly separate from the product: CDP connections with `Runtime.evaluate` only, never `Runtime.enable`. The probe alone
    calls `location.assign`, `netflix...seek` and the `video.pause()` of the way back. The account is real, so /watch goes only to a title of a
    `progress-card` on tile -Tile, with at least -RoomSeconds left, and the title goes back to its start position, so it never gets near the
    end-of-episode button. Titles and ids stay in variables: `measurements.jsonl` gets numbers, states and verdicts, and the end of the
    run scans it for every id that was read.

      1. Start: OK on the tile, `pageHello`, the gate through tile -Tile, /browse with cards. A login form or the limit screen is code 2.
         No `progress-card` with room is code 2.
      2. The episode plays: `readyState` >= 3, `paused` false, `t` grows. The position read here is the one that goes back at the end. The episode id of the player's
         `watch` session is read here too, for step 9c2: it is a secret, kept in a variable and never written.
      3. Home: the shell on top, `video.paused` true, `pauseResolved {outcome: paused}`, and that entry comes before the execution of
         `mute` and `minimize` in the log. With a `pagePlayback` with a title before Home, the tile line has a `.tile__title` within 5 s. Screenshot `shell.png`.
      4. Back from the tile: for 5 s `paused` stays true and `t` stands. Screenshot `paused-player.png`.
      5. OK: `paused` false and `t` grows, with `trustedKeyDispatched` unchanged. The next OK is the player's own toggle, so `Space` has to stop the video with one
         `trustedKeyDispatched` although `video.pause()` and `video.play()` came from outside the player, and the OK after it starts the video with no key.
     5b. Home with the control bar shown (W8, AD-6 "Schowanie", ticket 13.9): the video plays, and down puts the ring on play/pause with the bar shown (`ringUia` starts with
         `control-play-pause-`, one outer ring, `barShown`). Home: `paused` true, `pauseResolved {outcome: paused}`. Back from the tile: for -HoldSeconds samples every 500 ms `paused`
         is true and no ring of the page stands (the driver drops the bar with `onPause`), and in the last one no control of the bar is shown (Netflix hides it 2.5 s after the last
         move). OK resumes the video (`paused` false, `t` grows) with `video.play()` and no key (`trustedKeyDispatched` unchanged). A shown skip or next-episode button skips the step
         (`barHomeRan` false with the reason in the `bar-home` record, no problem): OK after the return would click it on the account. The record holds booleans, numbers and the
         `data-uia` of the ring only.
      6. A hung page: the page's thread is busy, and Home. The shell does not wait for the page: foreground>background and `ShowShell` come
         well before `pauseConfirmMs`, `mute` and `minimize` come at the latest right after it, with one `pauseResolved {outcome: timeout}`. When the
         thread is free the late answer is `staleAnswer` and the video stands. The one allowed warning of the run is that timeout.
      7. A silent reload in `Background` (DW-67, DW-69), with the technique of tools/check-browserhost-reload.ps1: a separate CDP connection reloads the
         page around a synthetic wake, so the commit falls between the end of the old session and the script of the new one. Asserts: `cdpDocumentReplaced`,
         `pageReloaded`, `pageHello`, then `pageSessionReady`, then `pauseResolved {outcome: staleAnswer}`, and for the last 5 s of -ReloadWatchSeconds
         nothing plays and `t` stands. A commit outside the window gives no `cdpDocumentReplaced`, so the pass is repeated, up to -SwapAttempts times, and all of them
         missing leaves `reloadRan` false in the summary and the verdict, because DW-67 and DW-69 then have no live proof. Back from the tile, 5 s of standing, OK resumes.
      8. Home while /watch loads (DW-74): `location.assign` to the same title and Home as soon as the new document has no playable video. `pauseResolved {outcome: paused}`,
         and for the last 5 s of -ReloadWatchSeconds nothing plays. Back from the tile, 5 s of standing, OK resumes. A video that was playable before the key leaves
         `loadingRan` false.
     8b. Back on the tile inside the wait of a hung page: Home, and OK on the tile before the deadline, so the rest of the leave and the activation go out together.
         The window ends on top and not minimized, and the tile does not leave again. An OK that misses the wait leaves `returnRan` false. When the thread is free the video stands, and OK resumes it.
     8c. An error screen on the playing title (story 7.18), with the app on top: the structure of fixtures/error.html goes into the player, because a real D7361 needs 30 min of
         SW_HIDE, which this check may not use. First the probe adds `?ms=1` with `history.replaceState` and reads `history.length`, because only an address with parameters tells
         `location.replace` from `location.assign`. `pageScreen {error}`, a new document, one more `pageHello`, the same pathname (compared here, never written), the same `history.length`, the window on top and not
         minimized, no state change of the tile. For the last 5 s of -ReloadWatchSeconds nothing plays and `t` stands, no further than 60 s from the position before the error. OK resumes
         it with no key. How many samples caught it playing is in the evidence; hearing it belongs to the epic's acceptance.
     8d. The same address again: the view goes in, one more `pageScreen {error}`, 8 s with no new `pageHello`, the page stays on it with the ring on the main action. The probe takes the view out and the video plays on.
     8e. The same on a hidden page: the probe deletes the marker from `sessionStorage`, Home, the view goes in, one more `pageHello`, the same `history.length`, `pauseResolved {outcome: staleAnswer}`, the samples as in 8c.
         The window stays minimized, with no state change of the tile after the leave. Back from the tile, 5 s of standing, OK resumes.
         Every wait for the video before OK (Test-OkResumes) writes a `<step>-video` record (DW-255): `videoMs` from the start of the wait, and for a video that did not come
         in 20 s the extra 20 s as `lateVideoMs` and the probe's state, the `pageHello` count and the last `pageScreen` name; the verdict stays at 20 s, the text says `video after N s` or `none in 40 s`.
      9. The way back: Home, `netflix...seek` to the position of step 2 and `video.pause()`. The seek lands on a key frame at or before its target, and a title
         opened in the document of /browse has other key frames than step 2, so a landing more than 5 s and at most 10 s short seeks once more to 4.5 s
         past the position; any other miss seeks to it again, up to 3 seeks, and the last one always to the position. More than 5 s from it is a FAIL
         naming both positions, the step and the title's place among the progress cards of step 2, saying the account needs checking, and the steps that close do
         not run: the position has to be back first. The `restore` records in `measurements.jsonl` hold both positions and each seek's target and landing (`tries`),
         with how the wait for the landing ended (`how`: `moved`, `sameFrame` or `timeout`) and how long it took (`waitMs`). A seek after the first whose time stands on the landing
         of the seek before for 3 s is the same key frame (`sameFrame`, DW-211) and does not wait the full 10 s; the first seek never gets that, and the verdict still reads the time after the pause.
     9b. Close from /watch (story 7.19): AppMenu on the tile (long OK), Zamknij. In the log, in this order: `pagePrepareCloseDelivered`, a new `pageHello`, `pageScreen`, `pageCloseReady`, `closeResolved {ready}`,
         stopping>notRunning. Under 3 s from background>stopping to `closeResolved`, a key pressed in that time reaches the input path with the shell on top, the document after the move is at /browse (compared here, never written),
         and no process of the profile is left. The step also reads the new document while it loads (DW-230): the `close-watch` record and the `close from /watch` line have `move`, the phases
         in ms from the delivery (`navStartMs`, `firstByteMs`, `interactiveMs`, `memberMs` for `nav-home`, `failedMs`, `seenMs`, `helloMs`, `readyMs`, `resolvedMs`, null when not seen), and `cause`:
         `ready`, `server` (first byte or interactive after 3 s), `render` (no `nav-home` 0.5 s before the deadline), `page` (the page had `browse` and did not answer: the product) or `unknown`
         (no new document read). A cause other than `ready` is a problem line with the phases, so a red step names its reason.
     9c. Restart on /browse: OK on the tile, the gate, /browse, Home (screenshot `shell-browse.png`, story 7.21), AppMenu, Uruchom ponownie. `closeReady` with no new `pageHello` before the stop, and background>stopping, stopping>starting, starting>foreground. No /watch here.
    9c2. Out of /watch in the same document (story 7.29, DW-118), on the restarted app: the probe routes to the title of step 2 with `history.pushState`
         and `popstate` (with nothing playing in -PlayingSeconds, `location.assign`), a `pagePlayback` with a title, the position back (the way back of step 9, on this
         document's key frames, with the same problem when it stays off), Back, /browse in the
         same document with a preview `<video>`, Home. Within 5 s the tile line is the Background line with no `.tile__title`, `W tle \u00b7 wstrzymane`.
         Before the position goes back, Home on /watch in the same document has to put the title on the tile (screenshot `shell-watch.png`), so that read is not vacuous.
         Screenshot `shell-after-watch.png`, then back from the tile. A missing same-document return, title, or preview leaves `browseTitleRan` false with the reason.
         Another title than step 2 (Netflix picks the episode of a series card, DW-169) is told by the episode id of the player's `watch` session, as in
         tools/check-netflix-playback.ps1, and without an episode id on both sides by its length at full precision, more than 0.5 s off. It gets no seek to the position
         of step 2, neither here nor in `finally`: it is paused at once, and when it moved more than 5 s on from the first position read while it played (Netflix's
         resume point) it goes back there with the way back of step 9, which `finally` repeats only once that seek is decided; then the step goes back to /browse.
         Its length is the probe's after the waits, else the first sample's. That is a gap with the card, both lengths and what its way back did, not a problem
         (DW-183): `browseTitleRan` false, the exit code as it is. A way back that misses, on the same title or another one, and another title that played with no
         position read, from a first position under 5 s, or back from it by more than 5 s stay problems, with no seek. The position after the pause counts only from a probe
         on the player (`onWatch` and `view`, up to 3 s of tries, DW-214); a page that is not on it gives `unknown` with `after the pause not on the player`, and the record has `onPlayer`.
     9d. Close on a hung page: Home, the page's thread busy for 6 s through a `Runtime.evaluate` nothing waits for, AppMenu, Zamknij. `closeResolved {timeout}` 3 s after the decision, give or take 1 s, and no process of the profile is left.
     10. Log: `pageMessageRejected` 0, `trustedKeyDispatched` only the one of step 5, no warn or error except `appIconMissing`, that pause timeout, and from step 9d `closeResolved {timeout}` and the late `pagePrepareCloseDropped {sendFailed}` of the delivery the stop ended. No entry but `pagePlayback` holds a title in its `data` (story 7.21).

    -ReloadWatchSeconds reaches past the page's 30 s hold, so the last 5 s of steps 7, 8, 8c and 8e show a video that nothing holds any more.

    A broken CDP on Home is not run here: breaking the socket live needs elevation (tools/check-browserhost-cdp-reset.ps1). `BrowserHostTests.Pause` and
    `OrchestratorLeaveTests` cover it on the same code, and `OrchestratorCloseTests` the same on closing. A real sleep, Alt+Tab, the TV, the plan's slot being freed and the sound of the
    /browse preview before closing belong to the epic's acceptance on UM760.

    Steps (AD-22): the run has 22 steps and prints one STEP line for each, before `Evidence:` and before `VERDICT not applicable`. They are `setup` (the copy of the install, of the
    profile and of the tile, before step 1), the 18 steps of the list above from 1 to 9d, 10, `cleanup` (the close and the clean-up in `finally`) and `end` (the scan of
    measurements.jsonl for the ids that were read). Write-RunSteps gives each step its result from the facts of the run, the first rule that fits: FAIL for a step with a problem, the result
    that a step set itself, for the step that was open when the run stopped the result and reason of Get-StopReason of the module for the stop text (FAIL for a run that was aborted),
    PASS for a step that ended. Any other step has no result of its own: Write-UnfinishedSteps of the module prints it, with the result that goes with the reason of the stop text (COULD-NOT-RUN
    with `limit`, `no-session` or `no-build`; NOT-APPLICABLE with `no-content`; ticket 6.3 and ticket 6.23), or with the reason of a run that stopped before it started (`lock`, `no-profile` or `busy`),
    and FAIL when there is no reason. A step that runs in part (5b, 7, 8, 8b and 9c2) has its own result when its flag stays false, and the exit code does not change: NOT-APPLICABLE with the
    reason `no-content` when the account gave no content for it (5b: a skip or next-episode button; 9c2: another title than step 2), and FAIL when the run did
    not do what it waited for (the video did not play, no ring, no hit in the window, the window was not on top, no preview <video> on /browse; ticket 6.23, AD-22). The way back that `finally` repeats counts for step 9, and the log for step 10.
    tools/coverage-map.json has an item for each step.

    Evidence goes to `logs\netflix-pause-evidence-<ts>`.
    Exit code: 0 = PASS, 1 = FAIL, 2 = not applicable, with the reason: no card with room, the limit screen, no session, the lock still held.

.PARAMETER SelfTest
    Scores recorded steps with the same functions as the live run, passing and failing ones, with no app and no browser.
    It prints one `CASE PASS <case>` or `CASE FAIL <case>` line for each case (Write-CaseResult), with the `steps:`, `reason:`, `wiring:` and `producer texts:` cases.
    The `producer texts:` cases (backlog-54, DW-500) read from the AST of this script every gap text of part 9c2 and every reason of part 5b, run each through
    Get-BrowseTitleResult or Get-BarHomeResult and compare with the row of the table; a text with no row, a row with no producer and a write of `$browseGaps`,
    `$barHomeStep` or the gap functions in a form the collector does not know are problems, and `producer texts: the rule` demands one for each mutation in memory.

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1 -SelfTest
#>
param(
    [switch]$SelfTest,
    [string]$MediaStation = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [ValidateRange(0, 8)][int]$Tile = 1,
    [ValidateRange(60, 1200)][int]$RoomSeconds = 300,
    [ValidateRange(1, 20)][int]$MaxTitles = 6,
    [ValidateRange(10, 120)][int]$HelloSeconds = 45,
    [ValidateRange(10, 300)][int]$CardsSeconds = 60,
    [ValidateRange(10, 120)][int]$PlayingSeconds = 30,
    [ValidateRange(1, 3)][int]$SwapAttempts = 3,
    [ValidateRange(6, 60)][int]$ReloadWatchSeconds = 45,
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240,
    [string]$EvidenceDir = '',
    [switch]$Manual
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
# AD-22: the steps of the run, in the order of the STEP lines. No other variable has this name.
$Steps = @('setup', '1', '2', '3', '4', '5', '5b', '6', '7', '8', '8b', '8c', '8d', '8e', '9', '9b', '9c', '9c2', '9d', '10', 'cleanup', 'end')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }

# --- The score of a step: pure, so -SelfTest runs them with no app. Each returns its problems. ---
$HoldSeconds = 5
$HoldToleranceSeconds = 0.5
$RestoreToleranceSeconds = 5
# Steps 9 and 9c2: the seek lands on the last key frame of the stream at or before the position and stands there. The start of step 2
# is a key frame of its stream, but a title opened from /browse in the same document gets other key frames: on UM760 a seek to 12.459 s
# landed 6.417 s short, on the frame at 6.042 s, so no frame lies between them (ticket 12.2). A landing short by more than the tolerance
# and at most $RestoreShortSeconds (the measured 6.4 s and a margin) seeks again $RestoreAheadSeconds past the position, onto the next
# key frame if it lies there; playing on is no way back, because the page holds the pause until OK. Any other miss seeks to the
# position again, and so does the last seek, so the way back never ends on a seek past the position.
$RestoreShortSeconds = 10
$RestoreAheadSeconds = 4.5
$RestoreAttempts = 3
# After the pause the time is read once more this much later, so a value the player shows before its landing is not taken for it.
$RestoreSettleMs = 500
# DW-211: a seek after the first that lands on the key frame of the seek before it leaves the time where it was, so the wait for a landing
# sees no change and ran the whole 10 s. A time that stands within 0.05 s of the landing of the seek before for this long is that same frame.
# The first seek never gets this: a time from before it is no landing (DW-165). A wrong `sameFrame` costs at most one more seek or a problem,
# because the verdict reads the time after the pause and $RestoreSettleMs.
$RestoreSameFrameMs = 3000
# Milliseconds from one Stopwatch; the self test gives the restore its own clock, one that moves with each read of the player.
$checkStopwatch = [System.Diagnostics.Stopwatch]::StartNew()
$restoreClock = { [long]$checkStopwatch.ElapsedMilliseconds }
$resumeClock = { [long]$checkStopwatch.ElapsedMilliseconds }
# DW-255: Test-OkResumes waits $ResumeVideoSeconds for the video (the verdict), and $LateVideoSeconds more for the record only.
$ResumeVideoSeconds = 20
$LateVideoSeconds = 20
# Step 9c2 (DW-169, ticket 12.13): without an episode id on both sides, the length of the title on /watch/<card> against the one from step 2,
# both at full precision. The same stream gives the same length (1008.71 s in both steps of a run of ticket 12.10), and half the smallest
# difference between two episodes seen so far (1 s) leaves room for a frame.
$TitleLengthToleranceSeconds = 0.5
$ConfirmMs = 500
# The hook, the loop and the executor between the key and the entry, on a machine busy with a player.
$ShellMaxMs = 400
$HideMarginMs = 400
# Step 8c: Netflix remembers the position, and the plan of story 7.18 allows this much. More is a problem, not a reason to widen it without an entry in the plan.
$PageErrorMaxDriftSeconds = 60
# Steps 9b to 9d: the Orchestrator's deadline for `prepareClose`, and the check's margin around it on a busy machine.
$CloseDeadlineMs = 3000
$CloseMarginMs = 1000
# Step 9b (DW-230): the time the page needs after the document of /browse shows `nav-home` to answer `closeReady`: the batch of mutations (100 ms) and the delivery through the binding.
$CloseAnswerMs = 500

function Get-HomeProblems {
    # Step 3. The indexes are positions of the entries after Home in the log; -1 is no entry.
    param([object]$Step)
    $found = New-Object System.Collections.Generic.List[string]
    if ($Step.shellOnTop -ne $true) { $found.Add('home: the shell is not on top') }
    if ($Step.state -cne 'foreground>background') { $found.Add("home: state change $($Step.state), expected foreground>background") }
    if ($Step.paused -ne $true) { $found.Add('home: video.paused is not true') }
    if ($Step.outcome -cne 'paused') { $found.Add("home: pauseResolved outcome $($Step.outcome), expected paused") }
    if ($Step.resolvedAt -lt 0) { $found.Add('home: no pauseResolved in the log') }
    if ($Step.muteAt -lt 0) { $found.Add('home: mute was not executed') }
    elseif ($Step.resolvedAt -gt $Step.muteAt) { $found.Add('home: mute was executed before pauseResolved') }
    if ($Step.minimizeAt -lt 0) { $found.Add('home: minimize was not executed') }
    elseif ($Step.resolvedAt -gt $Step.minimizeAt) { $found.Add('home: minimize was executed before pauseResolved') }
    return $found.ToArray()
}

function Get-BarHomeProblems {
    # Step 5b (W8, ticket 13.9): Home with the bar shown. `samples` are the probes after the return, each `paused`, `rings` and `barShown`.
    param([object]$Step)
    $found = New-Object System.Collections.Generic.List[string]
    if (-not ([string]$Step.ringBefore).StartsWith('control-play-pause-', [StringComparison]::Ordinal)) { $found.Add("bar home: the ring before Home is on '$($Step.ringBefore)', expected play/pause") }
    if ($Step.barShownBefore -ne $true) { $found.Add('bar home: the bar was not shown before Home') }
    if ($Step.pausedAtHome -ne $true) { $found.Add('bar home: video.paused is not true after Home') }
    if ($Step.outcome -cne 'paused') { $found.Add("bar home: pauseResolved outcome $($Step.outcome), expected paused") }
    $samples = @($Step.samples)
    if ($samples.Count -lt 3) { $found.Add("bar home: $($samples.Count) samples after the return, expected at least 3") }
    else {
        if (@($samples | Where-Object { $_.paused -ne $true }).Count -gt 0) { $found.Add('bar home: paused was not true in every sample after the return') }
        if (@($samples | Where-Object { [int]$_.rings -ne 0 }).Count -gt 0) { $found.Add('bar home: a ring stood in a sample after the return') }
        if ($samples[$samples.Count - 1].barShown -ne $false) { $found.Add('bar home: the bar is still shown in the last sample after the return') }
    }
    if ($Step.resumedPaused -ne $false) { $found.Add('bar home: paused is not false after OK') }
    if ([double]$Step.after -le ([double]$Step.before + 0.2)) { $found.Add("bar home: t went from $($Step.before) to $($Step.after) after OK") }
    if ($Step.dispatched -ne 0) { $found.Add("bar home: trustedKeyDispatched +$($Step.dispatched), expected +0") }
    return $found.ToArray()
}

function Get-HoldProblems {
    # Step 4: samples over $HoldSeconds, from the first to the last.
    param([object[]]$Samples, [double]$Seconds)
    $found = New-Object System.Collections.Generic.List[string]
    if ($Samples.Count -lt 3) { $found.Add("return: $($Samples.Count) samples, expected at least 3"); return $found.ToArray() }
    if ($Seconds -lt ($HoldSeconds - 0.5)) { $found.Add("return: the samples cover $Seconds s, expected $HoldSeconds") }
    if (@($Samples | Where-Object { $_.paused -ne $true }).Count -gt 0) { $found.Add('return: paused was not true in every sample') }
    $times = @($Samples | ForEach-Object { [double]$_.t })
    $spread = ($times | Measure-Object -Maximum).Maximum - ($times | Measure-Object -Minimum).Minimum
    if ($spread -gt $HoldToleranceSeconds) { $found.Add("return: t moved by $spread s") }
    return $found.ToArray()
}

function Get-ResumeProblems {
    # Step 5.
    param([object]$Step)
    $found = New-Object System.Collections.Generic.List[string]
    if ($Step.paused -ne $false) { $found.Add('resume: paused is not false after OK') }
    if ([double]$Step.after -le ([double]$Step.before + 0.2)) { $found.Add("resume: t went from $($Step.before) to $($Step.after)") }
    if ($Step.dispatched -ne 0) { $found.Add("resume: trustedKeyDispatched +$($Step.dispatched), expected +0") }
    if ($Step.delivered -ne 1) { $found.Add("resume: pageActionDelivered +$($Step.delivered), expected +1") }
    return $found.ToArray()
}

function Get-ToggleProblems {
    # Step 5, the two OKs after the one that resumed.
    param([object]$Step)
    $found = New-Object System.Collections.Generic.List[string]
    if ($Step.stopped -ne $true) { $found.Add('toggle: OK on the playing video did not stop it') }
    if ($Step.stopKeys -ne 1) { $found.Add("toggle: trustedKeyDispatched +$($Step.stopKeys) on the playing video, expected +1") }
    if ($Step.started -ne $false) { $found.Add('toggle: the OK after it did not start the video') }
    if ([double]$Step.after -le ([double]$Step.before + 0.2)) { $found.Add("toggle: t went from $($Step.before) to $($Step.after)") }
    if ($Step.startKeys -ne 0) { $found.Add("toggle: trustedKeyDispatched +$($Step.startKeys) on the paused video, expected +0") }
    return $found.ToArray()
}

function Get-ReturnInWaitProblems {
    # Step 8b. The indexes are positions of the entries after Home; -1 is no entry.
    param([object]$Step)
    $found = New-Object System.Collections.Generic.List[string]
    if ($Step.iconic -ne $false) { $found.Add('return in the wait: the window is minimized') }
    if ($Step.onTop -ne $true) { $found.Add('return in the wait: the window is not on top') }
    if ($Step.leftAgain -ne 0) { $found.Add("return in the wait: the tile left the foreground $($Step.leftAgain) more times") }
    if ($Step.minimizeAt -lt 0) { $found.Add('return in the wait: minimize was not executed') }
    if ($Step.activateAt -lt 0) { $found.Add('return in the wait: activate was not executed') }
    elseif ($Step.minimizeAt -gt $Step.activateAt) { $found.Add('return in the wait: activate was executed before minimize') }
    return $found.ToArray()
}

function Get-HungProblems {
    # Step 6. Milliseconds from the `action` entry of Home; -1 is no entry.
    param([object]$Step)
    $found = New-Object System.Collections.Generic.List[string]
    if ($Step.shellMs -lt 0) { $found.Add('hung page: no ShowShell') }
    elseif ($Step.shellMs -gt $ShellMaxMs) { $found.Add("hung page: ShowShell $($Step.shellMs) ms after Home, expected at most $ShellMaxMs") }
    if ($Step.stateMs -lt 0) { $found.Add('hung page: no foreground>background') }
    elseif ($Step.stateMs -gt $ShellMaxMs) { $found.Add("hung page: foreground>background $($Step.stateMs) ms after Home, expected at most $ShellMaxMs") }
    if ($Step.outcome -cne 'timeout') { $found.Add("hung page: pauseResolved outcome $($Step.outcome), expected timeout") }
    foreach ($name in 'muteMs', 'minimizeMs') {
        $value = $Step.$name
        if ($value -lt 0) { $found.Add("hung page: no $name") }
        elseif ($value -lt ($ConfirmMs - 50)) { $found.Add("hung page: $name $value is before the deadline of $ConfirmMs ms") }
        elseif ($value -gt ($ConfirmMs + $HideMarginMs)) { $found.Add("hung page: $name $value is over the deadline of $ConfirmMs ms plus $HideMarginMs") }
    }
    if ($Step.stale -ne $true) { $found.Add('hung page: no pauseResolved {outcome: staleAnswer} after the thread was free') }
    if ($Step.paused -ne $true) { $found.Add('hung page: video.paused is not true after the thread was free') }
    return $found.ToArray()
}

function Get-LoadedHoldProblems {
    # Steps 7 and 8: a video that starts can be caught by a sample for a moment before the hold stops it, so what counts is the last $HoldSeconds.
    # A sample without `<video>` plays nothing, and a window in `hidden` may never make one.
    param([object[]]$Samples, [string]$Step)
    $found = New-Object System.Collections.Generic.List[string]
    if ($Samples.Count -lt 3) { $found.Add("${Step}: $($Samples.Count) samples, expected at least 3"); return $found.ToArray() }
    if (@($Samples | Where-Object { $_.video -eq $true -and $_.paused -ne $true }).Count -gt 0) { $found.Add("${Step}: the video was playing in the last $HoldSeconds s") }
    $times = @($Samples | Where-Object { $_.video -eq $true } | ForEach-Object { [double]$_.t })
    if ($times.Count -ge 2) {
        $spread = ($times | Measure-Object -Maximum).Maximum - ($times | Measure-Object -Minimum).Minimum
        if ($spread -gt $HoldToleranceSeconds) { $found.Add("${Step}: t moved by $spread s in the last $HoldSeconds s") }
    }
    return $found.ToArray()
}

function Get-PageErrorProblems {
    # Steps 8c to 8e. `foreground` and `background` are a reload, `guard` is none. `drift` is the distance in seconds from the position before the error, $null with no video
    # in the last samples, which only a hidden window may give.
    param([object]$Step, [ValidateSet('foreground', 'guard', 'background')][string]$Kind)
    $found = New-Object System.Collections.Generic.List[string]
    if ($Kind -ceq 'guard') {
        if ($Step.screens -ne 1) { $found.Add("page error, guard: pageScreen error +$($Step.screens), expected +1") }
        if ($Step.hellos -ne 0) { $found.Add("page error, guard: pageHello +$($Step.hellos), expected +0") }
        if ($Step.stayed -ne $true) { $found.Add('page error, guard: the page did not stay on the error screen') }
        if ($Step.ring -ne $true) { $found.Add('page error, guard: no ring on the main action') }
        if ($Step.playing -ne $true) { $found.Add('page error, guard: the video does not play on after the view went away') }
        return $found.ToArray()
    }
    if ($Step.screens -lt 1) { $found.Add("page error, ${Kind}: no pageScreen error") }
    if ($Step.hellos -ne 1) { $found.Add("page error, ${Kind}: pageHello +$($Step.hellos), expected +1") }
    if ($Step.newDocument -ne $true) { $found.Add("page error, ${Kind}: no new document") }
    if ($Step.samePath -ne $true) { $found.Add("page error, ${Kind}: the new document is at another address") }
    if ($Step.historyDelta -ne 0) { $found.Add("page error, ${Kind}: history.length +$($Step.historyDelta), expected +0") }
    if ($null -eq $Step.drift) {
        if ($Kind -ceq 'foreground') { $found.Add('page error, foreground: no video in the last samples') }
    }
    elseif ([math]::Abs([double]$Step.drift) -gt $PageErrorMaxDriftSeconds) { $found.Add("page error, ${Kind}: t is $($Step.drift) s from the position before the error, expected at most $PageErrorMaxDriftSeconds") }
    if ($Kind -ceq 'foreground') {
        if ($Step.onTop -ne $true) { $found.Add('page error, foreground: the window is not on top') }
        if ($Step.iconic -ne $false) { $found.Add('page error, foreground: the window is minimized') }
        if ($Step.stateChanges -ne 0) { $found.Add("page error, foreground: $($Step.stateChanges) state changes of the tile, expected 0") }
    }
    else {
        if ($Step.stale -ne $true) { $found.Add('page error, background: no pauseResolved {outcome: staleAnswer} after the hello') }
        if ($Step.iconic -ne $true) { $found.Add('page error, background: the window is not minimized') }
        if ($Step.stateChanges -ne 0) { $found.Add("page error, background: $($Step.stateChanges) state changes of the tile, expected 0") }
    }
    return $found.ToArray()
}

function Get-ReloadProblems {
    # Step 7. The indexes are positions of the entries after the wake; -1 is no entry.
    param([object]$Step)
    $found = New-Object System.Collections.Generic.List[string]
    if ($Step.reloadedAt -lt 0) { $found.Add('reload: no pageReloaded') }
    if ($Step.helloAt -lt 0) { $found.Add('reload: no pageHello') }
    if ($Step.readyAt -lt 0) { $found.Add('reload: no pageSessionReady') }
    elseif ($Step.readyAt -lt $Step.helloAt) { $found.Add('reload: pageSessionReady came before the hello of the new document') }
    if ($Step.resolvedAt -lt 0) { $found.Add('reload: no pauseResolved after the ready session') }
    elseif ($Step.resolvedAt -lt $Step.readyAt) { $found.Add('reload: pauseResolved came before the ready session') }
    if ($Step.outcome -cne 'staleAnswer') { $found.Add("reload: pauseResolved outcome $($Step.outcome), expected staleAnswer") }
    return $found.ToArray()
}

function Get-RestoreNext {
    # Steps 9 and 9c2: what the way back does after a seek that landed at -At, with -Attempts seeks done and -Ahead after a seek past
    # the position: `done`, `seekAhead` (to the position plus $RestoreAheadSeconds, once, never as the last seek), `seek` to the position again,
    # or `stop` after the last seek.
    param([double]$Start, [object]$At, [int]$Attempts, [switch]$Ahead)
    if ($null -ne $At -and [math]::Abs($Start - [double]$At) -le $RestoreToleranceSeconds) { return 'done' }
    if ($Attempts -ge $RestoreAttempts) { return 'stop' }
    if (-not $Ahead -and $Attempts -lt $RestoreAttempts - 1 -and $null -ne $At -and $Start - [double]$At -le $RestoreShortSeconds -and $Start -gt [double]$At) { return 'seekAhead' }
    return 'seek'
}

function Test-RestoreLanded {
    # Steps 9 and 9c2 (DW-165, DW-211): whether the seek has landed, from the time -T read now. -Before is the time before the seek, -Seen the time
    # of the poll before this one, -Start the position, -Repeat the landing of the seek before this one ($null for the first seek), -StoodMs how long
    # the time has stood within 0.05 s of -Repeat. `moved`: the time moved from the one before the seek and then stood, or reached the tolerance while it
    # moves; a time from before the seek is no landing, even within the tolerance, and with none read before the tolerance alone decides.
    # `sameFrame`: only for a seek after the first, when the time stands on the landing of the seek before for $RestoreSameFrameMs. An empty string for neither.
    param([object]$T, [object]$Before, [object]$Seen, [double]$Start, [object]$Repeat, [double]$StoodMs)
    if ($null -eq $T) { return '' }
    $moved = $null -eq $Before -or [math]::Abs([double]$T - [double]$Before) -gt 0.05
    if ($moved -and ([math]::Abs([double]$T - $Start) -le $RestoreToleranceSeconds -or ($null -ne $Before -and $T -eq $Seen))) { return 'moved' }
    if ($null -ne $Repeat -and [math]::Abs([double]$T - [double]$Repeat) -le 0.05 -and $StoodMs -ge $RestoreSameFrameMs) { return 'sameFrame' }
    return ''
}

function Get-RestoreProblems {
    # Steps 9 and 9c2. The problem names both positions, the step and the title by its place among the progress cards of step 2, never by name.
    param([object]$Step)
    $found = New-Object System.Collections.Generic.List[string]
    # The order of the cards changes between runs, so the length of the title goes with its place.
    $long = if ($null -eq $Step.duration) { 'of unknown length' } else { "$($Step.duration) s long" }
    $which = "restore ($($Step.stage)): title $($Step.card) of the progress cards of step 2, $long"
    $now = if ($null -eq $Step.at) { 'with no position read' } else { "at $($Step.at) s" }
    $off = if ($null -eq $Step.offset) { 'offset unknown' } else { "$($Step.offset) s" }
    if ($Step.sought -ne $true) { $found.Add("${which}: the seek failed $now, it was at $($Step.start) s before the run, so the position on the account needs checking") }
    elseif ($null -eq $Step.offset -or [math]::Abs([double]$Step.offset) -gt $RestoreToleranceSeconds) { $found.Add("${which}: $now after $($Step.attempts) seeks, it was at $($Step.start) s before the run ($off), so the position on the account needs checking") }
    return $found.ToArray()
}

function ConvertTo-TitleLength {
    # Steps 2 and 9c2: the length of a title as the player reports it, at full precision, or $null for no number, 0 or less, NaN or infinity.
    param([object]$Value)
    if ($null -eq $Value) { return $null }
    $length = 0.0
    if ($Value -is [double] -or $Value -is [single] -or $Value -is [decimal] -or $Value -is [int] -or $Value -is [long]) { $length = [double]$Value }
    elseif (-not [double]::TryParse([string]$Value, [System.Globalization.NumberStyles]::Float, [System.Globalization.CultureInfo]::InvariantCulture, [ref]$length)) { return $null }
    if ([double]::IsNaN($length) -or [double]::IsInfinity($length) -or $length -le 0) { return $null }
    return $length
}

function Get-TitleLengthMatch {
    # Step 9c2 (DW-169): the length part of Get-TitleMatch, for a title without an episode id on both sides. `same` within
    # $TitleLengthToleranceSeconds of -Chosen, `other` beyond it, `unknown` with no length on either side (then the step goes on as before).
    param([object]$Probed, [object]$Chosen)
    $length = ConvertTo-TitleLength -Value $Probed
    $chosenLength = ConvertTo-TitleLength -Value $Chosen
    if ($null -eq $length -or $null -eq $chosenLength) { return 'unknown' }
    if ([math]::Abs($length - $chosenLength) -le $TitleLengthToleranceSeconds) { return 'same' }
    return 'other'
}

function Get-TitleMatch {
    # Step 9c2 (DW-169, ticket 12.13): whether /watch/<card> plays the title of step 2. A progress card of a series leads to the series and
    # Netflix picks the episode itself, so after steps 3 to 9 it may play another one, which the way back would seek to the position of step 2.
    # The episode id of the player's `watch` session decides when both sides have one (it tells apart episodes of the same length); otherwise
    # the length does (Get-TitleLengthMatch), because that session API is undocumented.
    param([object]$ProbedId, [object]$ChosenId, [object]$Probed, [object]$Chosen)
    # Equal ids with both lengths known and beyond the tolerance stay `other`: an id that names the series and not the episode must not seek
    # another episode to the position of step 2.
    if (-not [string]::IsNullOrEmpty([string]$ProbedId) -and -not [string]::IsNullOrEmpty([string]$ChosenId)) {
        if ([string]$ProbedId -cne [string]$ChosenId) { return 'other' }
        if ((Get-TitleLengthMatch -Probed $Probed -Chosen $Chosen) -ceq 'other') { return 'other' }
        return 'same'
    }
    return Get-TitleLengthMatch -Probed $Probed -Chosen $Chosen
}

function Test-BrowseTitleSeek {
    # Step 9c2 (DW-169): whether the way back seeks the title to the position of step 2, here and in `finally`: only one that played and is
    # not another title. Another title has its own way back (Invoke-OtherTitleWayBack).
    param([bool]$Played, [string]$Length)
    return $Played -and $Length -cne 'other'
}

function Get-OtherTitleWayBack {
    # Step 9c2 (ticket 12.13): what the way back of another title does. -First is the first position read while it played (Netflix's resume
    # point), -Now the one after the pause. `kept` within $RestoreToleranceSeconds: no seek, because a seek lands on a key frame at or before its
    # target and could move it more than the playing did. `restore` beyond it, `unknown` with either position not read, or beyond it from a
    # first position under 5 s: as in step 2, a start near 0 on a progress card is a position not read yet, and a seek there would wipe the account's.
    # Back from -First by more than the tolerance is `unknown` too: playing never goes back, so Netflix sought after the first sample, and a seek
    # forward to -First would leave the title further along than Netflix put it.
    param([object]$First, [object]$Now)
    if ($null -eq $First -or $null -eq $Now) { return 'unknown' }
    if ([math]::Abs([double]$Now - [double]$First) -le $RestoreToleranceSeconds) { return 'kept' }
    if ([double]$First -lt 5) { return 'unknown' }
    if ([double]$Now -lt [double]$First) { return 'unknown' }
    return 'restore'
}

function Get-PausedPosition {
    # Step 9c2 (DW-214, second half): the position after the pause of another title, only from a probe that shows the player: onWatch and view,
    # with a time. A probe of /browse or of a view that is gone gives no position, so the way back is `unknown` and no seek goes there.
    param([object]$Probe)
    if ($null -ne $Probe -and $Probe.onWatch -eq $true -and $Probe.view -eq $true -and $null -ne $Probe.t) { return [double]$Probe.t }
    return $null
}

function Test-PlayingProbe {
    # Step 9c2 (DW-214): the probe shows the player on /watch playing with a length: onWatch and view, readyState >= 3, not paused, d above 0.
    param([object]$Probe)
    return $null -ne $Probe -and $Probe.onWatch -eq $true -and $Probe.view -eq $true -and $Probe.readyState -ge 3 -and $Probe.paused -eq $false -and $null -ne $Probe.d -and [double]$Probe.d -gt 0
}

function Update-FirstPlaying {
    # Step 9c2 (DW-214): the first sample that played is kept (-Kept), because its position is Netflix's resume point. Returns what to keep after
    # -Probe: the kept sample, even at t = 0, else -Probe when it plays, else $null (a probe that does not play writes nothing).
    param([object]$Kept, [object]$Probe)
    if ($null -ne $Kept) { return $Kept }
    if (Test-PlayingProbe -Probe $Probe) { return $Probe }
    return $null
}

function Get-OtherTitleStart {
    # Step 9c2 (ticket 12.13): the position another title goes back to: the first sample that played (-FirstPlaying), or with none the probe after
    # the waits (-OpenProbe) while it plays on /watch, or $null.
    param([object]$FirstPlaying, [object]$OpenProbe)
    if ($null -ne $FirstPlaying -and $null -ne $FirstPlaying.t) { return [double]$FirstPlaying.t }
    if ($null -ne $OpenProbe -and $OpenProbe.onWatch -eq $true -and $OpenProbe.paused -eq $false -and $null -ne $OpenProbe.t) { return [double]$OpenProbe.t }
    return $null
}

function Get-OpenTitleLength {
    # Step 9c2 (ticket 12.13): the length of the title /watch/<card> plays: the probe after the waits (-OpenProbe) while it shows the player on
    # /watch, else the first sample that played (-FirstPlaying, which has a length), else $null. One failed probe after the waits must not make
    # another title `unknown`, which Test-BrowseTitleSeek would seek to the position of step 2.
    param([object]$OpenProbe, [object]$FirstPlaying)
    if ($null -ne $OpenProbe -and $OpenProbe.onWatch -eq $true -and $OpenProbe.view -eq $true) {
        $length = ConvertTo-TitleLength -Value $OpenProbe.d
        if ($null -ne $length) { return $length }
    }
    if ($null -ne $FirstPlaying) { return ConvertTo-TitleLength -Value $FirstPlaying.d }
    return $null
}

function Get-TitleLengthGap {
    # Step 9c2 (DW-183): the gap for `other`, with the lengths and the place of the card among the progress cards of step 2, never the title or its id.
    # Netflix picks the episode of a series card itself, so another episode is the account's state and no problem of the product or the check;
    # it leaves `browseTitleRan` false and the exit code as it is. -WayBack is the record of Invoke-OtherTitleWayBack, named at the end. A missed
    # way back, on the same title or another, and another title with no position read stay problems (Get-RestoreProblems, Invoke-OtherTitleWayBack).
    param([object]$Probed, [object]$Chosen, [object]$Card, [object]$WayBack)
    $tail = ''
    if ($null -ne $WayBack) {
        $tail = switch ([string]$WayBack.wayBack) {
            'kept' { "it played from $($WayBack.first) s to $($WayBack.now) s and stays there"; break }
            'restore' {
                if ($null -ne $WayBack.restore -and @(Get-RestoreProblems -Step $WayBack.restore).Count -eq 0) { "its position went back to $($WayBack.restore.at) s" }
                else { 'its way back missed, see the restore problem' }
                break
            }
            default { 'it played with no position to go back to, see the problem' }
        }
    }
    $length = ConvertTo-TitleLength -Value $Probed
    $chosenLength = ConvertTo-TitleLength -Value $Chosen
    if ($null -eq $length -or $null -eq $chosenLength -or $null -eq $Card) {
        if ($tail) { return "another title than step 2: $tail (DW-169, DW-183)" }
        return 'another title than step 2 (DW-169, DW-183)'
    }
    $text = "another title than step 2: /watch of title $Card of the progress cards of step 2 plays another episode, $([math]::Round($length, 2)) s long against the $([math]::Round($chosenLength, 2)) s of step 2, so the step does not seek it to the position of step 2"
    if ($tail) { $text += "; $tail" }
    return "$text (DW-169, DW-183)"
}

function Restore-Position {
    # Back to the position read at the start, so the account keeps it. Runs in `finally`, so a failure here is a problem and not a throw.
    # A seek that misses seeks again (Get-RestoreNext), up to $RestoreAttempts seeks. Above Invoke-SelfTest, which runs it on a simulated player.
    # -Duration is the length of the title that goes back, by default the one of step 2; another title of step 9c2 gives its own.
    param([double]$Start, [string]$Stage, [object]$Duration)
    $length = if ($PSBoundParameters.ContainsKey('Duration')) { $Duration } else { $chosenDuration }
    if ($null -ne $length) { $length = [math]::Round([double]$length, 2) }
    # Each seek's target, the time before it and its landing go to `tries`, so a miss that a later seek heals stays in the record (DW-165).
    # `how` and `waitMs` of each try say what ended the wait for the landing (DW-211): `moved`, `sameFrame` or `timeout`, and its length.
    $record = [ordered]@{ stage = $Stage; card = $chosenVisited; duration = $length; start = [math]::Round($Start, 2); sought = $false; at = $null; offset = $null; attempts = 0; ahead = $false; tries = @() }
    $readAt = { $now = Get-Probe; if ($null -ne $now -and $null -ne $now.t) { [double]$now.t } else { $null } }
    $round = { param($Value) if ($null -eq $Value) { $null } else { [math]::Round([double]$Value, 2) } }
    try {
        try { [void](Invoke-PageEvaluate -Expression $PauseExpression) } catch { Note 'restore: the first pause failed' }
        $next = 'seek'
        while ($next -ceq 'seek' -or $next -ceq 'seekAhead') {
            $record.attempts++
            if ($next -ceq 'seekAhead') { $record.ahead = $true }
            $target = if ($next -ceq 'seekAhead') { $Start + $RestoreAheadSeconds } else { $Start }
            $before = & $readAt
            # The landing of the seek before, for the test of the same key frame: none for the first seek.
            $repeat = if ($record.attempts -ge 2) { $record.at } else { $null }
            $record.sought = $false
            $record.sought = (Invoke-PageEvaluate -Expression ($SeekTemplate.Replace('__MS__', [string][long]($target * 1000)))) -eq $true
            if (-not $record.sought) { break }
            # The landing (Test-RestoreLanded): a time that moved from the one before the seek and then stood, or reached the tolerance while it moves,
            # or, after the first seek, a time that stands on the landing of the seek before.
            $seen = @{ t = $before; sinceMs = $null; how = '' }
            $waitFrom = & $restoreClock
            [void](Wait-For -Seconds 10 -Condition {
                $t = & $readAt
                $nowMs = & $restoreClock
                if ($null -ne $repeat -and $null -ne $t -and [math]::Abs($t - [double]$repeat) -le 0.05) { if ($null -eq $seen.sinceMs) { $seen.sinceMs = $nowMs } }
                else { $seen.sinceMs = $null }
                $stood = if ($null -eq $seen.sinceMs) { 0 } else { $nowMs - $seen.sinceMs }
                $seen.how = Test-RestoreLanded -T $t -Before $before -Seen $seen.t -Start $Start -Repeat $repeat -StoodMs $stood
                $seen.t = $t
                $seen.how -cne ''
            })
            $how = if ($seen.how -cne '') { $seen.how } else { 'timeout' }
            $waitMs = (& $restoreClock) - $waitFrom
            [void](Invoke-PageEvaluate -Expression $PauseExpression)
            if ($RestoreSettleMs -gt 0) { Start-Sleep -Milliseconds $RestoreSettleMs }
            $record.at = & $readAt
            $record.tries += , ([ordered]@{ target = (& $round $target); before = (& $round $before); at = (& $round $record.at); how = $how; waitMs = $waitMs })
            $next = Get-RestoreNext -Start $Start -At $record.at -Attempts $record.attempts -Ahead:$record.ahead
        }
    }
    catch {
        # A throw after a seek leaves the landing of the seek before it in `at`, so the time is read again.
        Note 'restore: the way back failed'
        $record.at = & $readAt
    }
    if ($null -ne $record.at) { $record.offset = [math]::Round($record.at - $Start, 2); $record.at = [math]::Round($record.at, 2) }
    $tried = @($record.tries | ForEach-Object { "$($_.target) s to $($_.at) s, $($_.how) after $($_.waitMs) ms" }) -join '; '
    Note ("restore ({0}): sought {1}, {2} s from the start after {3} seeks, ahead {4} ({5})" -f $Stage, $record.sought, $record.offset, $record.attempts, $record.ahead, $tried)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'restore'; sought = $record.sought; offset = $record.offset; step = $record })
    Add-Problems (Get-RestoreProblems -Step $record)
    $script:restored = $record
}

function Invoke-OtherTitleWayBack {
    # Step 9c2 (ticket 12.13): /watch/<card> plays another title than step 2, from Netflix's resume point, read as -First (the first position
    # read while it played). It is paused at once and its position read after $RestoreSettleMs; Get-OtherTitleWayBack decides, so a title that
    # moved beyond the tolerance goes back to -First with Restore-Position, never to the position of step 2. No position read is a problem: the
    # account needs checking. The record holds numbers and states only; the caller puts it into the step and sets `$script:restored` back.
    # Only once the decision is `restore` does `finally` get the title as its fallback ($startPosition, $startLength, $startOther), so a stop
    # before it never seeks a title the rule leaves where it is; the caller clears the fallback afterwards.
    param([object]$First, [object]$Length)
    $round = { param($Value) if ($null -eq $Value) { $null } else { [math]::Round([double]$Value, 2) } }
    try { [void](Invoke-PageEvaluate -Expression $PauseExpression) } catch { Note 'browse title, another title: the pause failed' }
    if ($RestoreSettleMs -gt 0) { Start-Sleep -Milliseconds $RestoreSettleMs }
    # DW-214: the sample after the pause counts only on the player (Get-PausedPosition); the page can still be on its way out of /watch, so it
    # is read again for up to 3 s. A probe that never shows the player gives no position, so no seek.
    $last = @{ probe = $null }
    [void](Wait-For -Seconds 3 -Condition { $last.probe = Get-Probe; $null -ne (Get-PausedPosition -Probe $last.probe) })
    $probe = $last.probe
    $now = Get-PausedPosition -Probe $probe
    $onPlayer = $null -ne $probe -and $probe.onWatch -eq $true -and $probe.view -eq $true
    $wayBack = Get-OtherTitleWayBack -First $First -Now $now
    $record = [ordered]@{ first = (& $round $First); now = (& $round $now); onPlayer = $onPlayer; wayBack = $wayBack; restore = $null }
    if ($wayBack -ceq 'restore') {
        $script:startPosition = [double]$First
        $script:startLength = $Length
        $script:startOther = $true
        $null = Restore-Position -Start ([double]$First) -Stage 'browse title, another title' -Duration $Length
        $record.restore = $script:restored
    }
    elseif ($wayBack -ceq 'unknown') {
        $firstText = if ($null -eq $record.first) { 'not read' } else { "$($record.first) s" }
        $afterText = if ($null -ne $record.now) { "$($record.now) s" } elseif ($record.onPlayer) { 'not read' } else { 'not on the player' }
        $long = if ($null -eq $Length) { 'of unknown length' } else { "$(& $round $Length) s long" }
        Add-Problems @("browse title, another title: /watch of title $chosenVisited of the progress cards of step 2 played another title, $long, with no position it can go back to (first $firstText, after the pause $afterText), so its position on the account needs checking")
    }
    Note ("browse title, another title: first {0} s, after the pause {1} s, on the player {2}, way back {3}" -f $record.first, $record.now, $onPlayer, $wayBack)
    return $record
}

function Get-ShellTileProblems {
    # Steps 3 and 9c2 (story 7.29): the booleans of Read-ShellTile for this check's tile. `home` is step 3, where a fact with a title before Home has to put it on the tile,
    # and `browse` is step 9c2, where nothing is paused after the way out of /watch to /browse, so the line has no title.
    param([object]$Step, [ValidateSet('home', 'browse')][string]$Kind)
    $found = New-Object System.Collections.Generic.List[string]
    if ($Step.read -ne $true) { $found.Add("shell tile, ${Kind}: the Shell did not answer on port $ShellCdpPort"); return $found.ToArray() }
    if ($Step.found -ne $true) { $found.Add("shell tile, ${Kind}: the tile of this check is not in the shell"); return $found.ToArray() }
    if ($Step.background -ne $true) { $found.Add("shell tile, ${Kind}: the line is not the Background line") }
    if ($Kind -ceq 'home') {
        if ($Step.titleBefore -eq $true -and $Step.titled -ne $true) { $found.Add('shell tile, home: no content title on the tile after a fact with a title') }
        return $found.ToArray()
    }
    if ($Step.titled -eq $true) { $found.Add('shell tile, browse: a content title on the tile after the way out of /watch, so it says paused with nothing paused') }
    elseif ($Step.background -eq $true -and $Step.untitled -ne $true) { $found.Add('shell tile, browse: the line is not the one with no title') }
    return $found.ToArray()
}

function Get-BrowseTitleGaps {
    # Step 9c2: why the run is no live proof of DW-118, or nothing. Gaps leave `browseTitleRan` false and do not change the exit code.
    param([object]$Step)
    $found = New-Object System.Collections.Generic.List[string]
    # A broken link ends the list: what comes after it did not run.
    if ($Step.spa -ne $true) { $found.Add('the open in the same document did not play, so /watch came through location.assign') }
    # Another title is the reason the start was not usable, so it is named instead of `no usable start` (DW-183: a gap, not a problem).
    if ($Step.length -ceq 'other') { $found.Add((Get-TitleLengthGap -Probed $Step.openLength -Chosen $Step.chosenLength -Card $Step.card -WayBack $Step.other)); return $found.ToArray() }
    if ($Step.usable -ne $true) { $found.Add('no usable start'); return $found.ToArray() }
    if ($Step.titleBefore -ne $true) { $found.Add('no pagePlayback with a title before Home') }
    if ($Step.onBrowse -ne $true) { $found.Add('Back did not reach /browse'); return $found.ToArray() }
    if ($Step.preview -ne $true) { $found.Add('no preview <video> on /browse') }
    if ($Step.sameDocument -ne $true) { $found.Add('a new document before the answer to pause') }
    return $found.ToArray()
}

function Get-BrowseTitleResult {
    # Step 9c2 that did not run (ticket 6.23, AD-22): the result and reason of -Gaps, the list of Get-BrowseTitleGaps (with the gap of the window that was not on top).
    # Another title than step 2 is what the account gives, so the step is NOT-APPLICABLE with no-content when every gap is that one. Any other gap is a fact of the run
    # (no usable start, the window not on top, a new document, no Back to /browse, and no preview <video> on /browse, which comes from a wait of 10 s and AD-22 says
    # no-content never comes from elapsed time; review of 6.23): FAIL. No gap at all is FAIL too.
    param([string[]]$Gaps = @())
    $gaps = @($Gaps)
    if ($gaps.Count -eq 0) { return 'FAIL' }
    foreach ($gap in $gaps) {
        if (-not $gap.StartsWith('another title than step 2', [StringComparison]::Ordinal)) { return 'FAIL' }
    }
    return 'NOT-APPLICABLE:no-content'
}

function Get-BarHomeResult {
    # Step 5b that did not run (ticket 6.23, AD-22): a skip or next-episode button on the playing video is content the account does not give: NOT-APPLICABLE with
    # no-content. The video that does not play and the bar that did not come up are facts of the run: FAIL.
    # The text is read with Get-StopReason of the module, so the check keeps no copy of the row of the skip button (ticket 6.3, DW-452).
    param([string]$Reason = '')
    $stop = Get-StopReason -Text $Reason
    if ($stop.Result -ceq 'NOT-APPLICABLE' -and $stop.Reason -ceq 'no-content') { return 'NOT-APPLICABLE:no-content' }
    return 'FAIL'
}

function Get-CloseMove {
    # Step 9b (DW-230): the phases of the move from /watch to the document of /browse, in milliseconds from the entry `pagePrepareCloseDelivered`; $null for a
    # phase not seen. -Entries are the log entries of the step. -Document is what Wait-BrowseDocument -Move read: failedAt (the first evaluate that failed), seenAt
    # (the first read of /browse) and memberAt (the first read with `nav-home`), all UTC, and from the navigation entry of the new document origin (epoch ms),
    # responseStart and domInteractive (ms from origin). The page and the log keep the clock of one machine. Numbers only: no title, path or address.
    param([object[]]$Entries, [object]$Document)
    $move = [ordered]@{ navStartMs = $null; firstByteMs = $null; interactiveMs = $null; memberMs = $null; failedMs = $null; seenMs = $null; helloMs = $null; readyMs = $null; resolvedMs = $null }
    $index = -1
    for ($i = 0; $i -lt $Entries.Count; $i++) { if ($Entries[$i].msg -ceq 'pagePrepareCloseDelivered') { $index = $i; break } }
    if ($index -lt 0) { return $move }
    $epoch = { param($At) ([DateTimeOffset]::Parse([string]$At, [Globalization.CultureInfo]::InvariantCulture).UtcTicks - 621355968000000000) / 10000.0 }
    $zero = & $epoch $Entries[$index].ts
    $since = { param($EpochMs) if ($null -eq $EpochMs) { $null } else { [long][math]::Round([double]$EpochMs - $zero) } }
    $later = @($Entries | Select-Object -Skip $index)
    $entryMs = { param($Name) $hit = @($later | Where-Object { $_.msg -ceq $Name }) | Select-Object -First 1; if ($null -eq $hit) { $null } else { & $since (& $epoch $hit.ts) } }
    $move.helloMs = & $entryMs 'pageHello'
    $move.readyMs = & $entryMs 'pageCloseReady'
    $move.resolvedMs = & $entryMs 'closeResolved'
    if ($null -eq $Document) { return $move }
    $readMs = { param($At) if ($null -eq $At) { $null } else { & $since ((([DateTimeOffset]$At).UtcTicks - 621355968000000000) / 10000.0) } }
    $move.failedMs = & $readMs $Document.failedAt
    $move.seenMs = & $readMs $Document.seenAt
    $move.memberMs = & $readMs $Document.memberAt
    if ($null -ne $Document.origin) {
        $move.navStartMs = & $since ([double]$Document.origin)
        if ($null -ne $Document.responseStart -and [double]$Document.responseStart -gt 0) { $move.firstByteMs = & $since ([double]$Document.origin + [double]$Document.responseStart) }
        if ($null -ne $Document.domInteractive -and [double]$Document.domInteractive -gt 0) { $move.interactiveMs = & $since ([double]$Document.origin + [double]$Document.domInteractive) }
    }
    return $move
}

function Get-CloseWatchCause {
    # Step 9b (DW-230): why `closeReady` did or did not come under $CloseDeadlineMs, from Get-CloseMove. In order: `ready` (it came in time); `unknown` (no read of the
    # new document before the stop); `server` (the document of Netflix came after the deadline: first byte or interactive); `render` (Netflix drew no `nav-home`
    # before the deadline less $CloseAnswerMs, the time the page needs to answer); `page` (the page could have known `browse` and did not answer: the product).
    param([object]$Move)
    if ($null -ne $Move.readyMs -and $Move.readyMs -ge 0 -and $Move.readyMs -lt $CloseDeadlineMs) { return 'ready' }
    if ($null -eq $Move.seenMs) { return 'unknown' }
    if (($null -ne $Move.firstByteMs -and $Move.firstByteMs -ge $CloseDeadlineMs) -or ($null -ne $Move.interactiveMs -and $Move.interactiveMs -ge $CloseDeadlineMs)) { return 'server' }
    if ($null -eq $Move.memberMs -or $Move.memberMs -ge $CloseDeadlineMs - $CloseAnswerMs) { return 'render' }
    return 'page'
}

function Get-CloseProblems {
    # Steps 9b to 9d. The indexes are positions of the entries after the choice in the AppMenu; -1 is no entry. Milliseconds from the decision; -1 is no entry.
    param([object]$Step, [ValidateSet('watch', 'restart', 'hung')][string]$Kind)
    $found = New-Object System.Collections.Generic.List[string]
    if ($Step.state -cne 'background>stopping') { $found.Add("close, ${Kind}: state change $($Step.state), expected background>stopping") }
    if ($Kind -ceq 'hung') {
        if ($Step.outcome -cne 'timeout') { $found.Add("close, hung: closeResolved outcome $($Step.outcome), expected timeout") }
        if ($Step.closeMs -lt 0) { $found.Add('close, hung: no closeResolved') }
        elseif ([math]::Abs([double]$Step.closeMs - $CloseDeadlineMs) -gt $CloseMarginMs) { $found.Add("close, hung: closeResolved $($Step.closeMs) ms after the decision, expected $CloseDeadlineMs give or take $CloseMarginMs") }
        if ($Step.gone -ne $true) { $found.Add('close, hung: processes of the profile are left') }
        return $found.ToArray()
    }
    if ($Step.outcome -cne 'ready') { $found.Add("close, ${Kind}: closeResolved outcome $($Step.outcome), expected ready") }
    if ($Kind -ceq 'restart') {
        if ($Step.readyAt -lt 0) { $found.Add('close, restart: no pageCloseReady') }
        if ($Step.hellos -ne 0) { $found.Add("close, restart: pageHello +$($Step.hellos) before the stop, expected +0") }
        if ($Step.changes -cne 'background>stopping stopping>starting starting>foreground') { $found.Add("close, restart: state changes [$($Step.changes)], expected background>stopping stopping>starting starting>foreground") }
        return $found.ToArray()
    }
    $order = @(@('pagePrepareCloseDelivered', $Step.deliveredAt), @('pageHello', $Step.helloAt), @('pageScreen', $Step.screenAt), @('pageCloseReady', $Step.readyAt), @('closeResolved', $Step.resolvedAt), @('stopping>notRunning', $Step.stoppedAt))
    for ($i = 0; $i -lt $order.Count; $i++) {
        if ($order[$i][1] -lt 0) { $found.Add("close, watch: no $($order[$i][0])") }
        elseif ($i -gt 0 -and $order[$i][1] -lt $order[$i - 1][1]) { $found.Add("close, watch: $($order[$i][0]) came before $($order[$i - 1][0])") }
    }
    if ($Step.closeMs -lt 0) { $found.Add('close, watch: no time to closeResolved') }
    elseif ($Step.closeMs -ge $CloseDeadlineMs) { $found.Add("close, watch: closeResolved $($Step.closeMs) ms after the decision, expected under $CloseDeadlineMs") }
    # DW-230: a step that did not get `closeReady` in time names its cause, with the phases of the move.
    if ($null -ne $Step.cause -and $Step.cause -cne 'ready') {
        $phase = { param($V) if ($null -eq $V) { 'none' } else { "$V ms" } }
        if ($Step.cause -ceq 'unknown') { $found.Add('close, watch: cause unknown (no new document read before the stop)') }
        else { $found.Add("close, watch: cause $($Step.cause) (first byte $(& $phase $Step.move.firstByteMs), interactive $(& $phase $Step.move.interactiveMs), nav-home $(& $phase $Step.move.memberMs), hello $(& $phase $Step.move.helloMs) after the delivery, deadline $CloseDeadlineMs ms)") }
    }
    if ($Step.keyInWait -ne $true) { $found.Add('close, watch: no key reached the input path during the wait') }
    if ($Step.shellOnTop -ne $true) { $found.Add('close, watch: the shell is not on top during the wait') }
    if ($Step.onBrowse -ne $true) { $found.Add('close, watch: the document after the move is not at /browse') }
    if ($Step.gone -ne $true) { $found.Add('close, watch: processes of the profile are left') }
    return $found.ToArray()
}

function Get-ResumeVideoProblem {
    # Step 8e and the other returns (DW-255): the problem of a video that did not come within the 20 s of Test-OkResumes, or $null when it did. -Record is
    # Wait-ResumeVideo's. A video that came in the $LateVideoSeconds after, says `video after N s`: the pace of the step. None says `none in 40 s` with the page's state.
    param([string]$Step, [object]$Record)
    if ($null -ne $Record.videoMs) { return $null }
    $head = "${Step}: no video to resume $ResumeVideoSeconds s after the return"
    if ($null -ne $Record.lateVideoMs) { return "$head, video after $([math]::Round([double]$Record.lateVideoMs / 1000, 1)) s" }
    $show = { param($V) if ($null -eq $V) { 'none' } else { [string]$V } }
    return "$head, none in $($ResumeVideoSeconds + $LateVideoSeconds) s (video $(& $show $Record.video), readyState $(& $show $Record.readyState), paused $(& $show $Record.paused), onWatch $(& $show $Record.onWatch), view $(& $show $Record.view), visibility $(& $show $Record.visibility), prompt $(& $show $Record.prompt), hellos +$(& $show $Record.hellos), last screen $(& $show $Record.screen))"
}

function Wait-ResumeVideo {
    # Test-OkResumes (DW-255): waits 20 s for the video of the player (readyState >= 2) and, only for the record, $LateVideoSeconds more. The record has `videoMs` (from the
    # start of the wait, $null when it did not come in 20 s), `lateVideoMs`, the last probe's booleans and states, the `pageHello` count since the start and the name of
    # the last `pageScreen` since then. Numbers, booleans and screen names only.
    # -Read gives the log entries of a message; the self test passes its own, because Get-RunEntries has one definition (the module).
    param($App, [string]$Step, [scriptblock]$Read = { param([string]$Msg) @(Get-RunEntries -ProcessId $App.Id -Msg $Msg) })
    $hellosMark = @(& $Read 'pageHello').Count
    $screensMark = @(& $Read 'pageScreen').Count
    $from = & $resumeClock
    $ready = { $now = Get-Probe; $null -ne $now -and $now.video -eq $true -and $now.readyState -ge 2 }
    $videoMs = $null
    $lateVideoMs = $null
    if (Wait-For -Seconds $ResumeVideoSeconds -Condition $ready) { $videoMs = (& $resumeClock) - $from }
    elseif (Wait-For -Seconds $LateVideoSeconds -Condition $ready) { $lateVideoMs = (& $resumeClock) - $from }
    $last = Get-Probe
    $names = @(@(& $Read 'pageScreen') | Select-Object -Skip $screensMark)
    return [ordered]@{
        videoMs = $videoMs
        lateVideoMs = $lateVideoMs
        video = $last.video
        readyState = $last.readyState
        paused = $last.paused
        onWatch = $last.onWatch
        view = $last.view
        visibility = $last.visibility
        prompt = $last.prompt
        hellos = @(& $Read 'pageHello').Count - $hellosMark
        screen = $(if ($names.Count -gt 0) { [string]$names[-1].data.name } else { $null })
    }
}

function Get-LogProblems {
    # Step 10: entries with `level` and `msg`, `outcome` for `pauseResolved` and `closeResolved`, and `reason` for `pagePrepareCloseDropped`.
    param([object[]]$Entries, [bool]$HungRan, [int]$Keys = 0, [int]$ExtraTimeouts = 0, [int]$CloseTimeouts = 0)
    $found = New-Object System.Collections.Generic.List[string]
    $timeouts = 0
    $dispatched = 0
    $closeTimeoutsSeen = 0
    $lateDrops = 0
    foreach ($entry in $Entries) {
        if ($entry.msg -ceq 'pageMessageRejected') { $found.Add('log: pageMessageRejected') }
        if ($entry.msg -ceq 'trustedKeyDispatched') { $dispatched++ }
        if (@('warn', 'error') -notcontains $entry.level -or $entry.msg -ceq 'appIconMissing') { continue }
        if ($entry.msg -ceq 'pauseResolved' -and $entry.outcome -ceq 'timeout') { $timeouts++; continue }
        if ($entry.msg -ceq 'closeResolved' -and $entry.outcome -ceq 'timeout') { $closeTimeoutsSeen++; continue }
        # The delivery of a hung page hangs too, so the stop after the deadline ends it. The Orchestrator takes that as `staleAnswer`.
        if ($entry.msg -ceq 'pagePrepareCloseDropped' -and $entry.reason -ceq 'sendFailed') { $lateDrops++; continue }
        $found.Add("log: unexpected $($entry.level) $($entry.msg)")
    }
    if ($closeTimeoutsSeen -ne $CloseTimeouts) { $found.Add("log: closeResolved timeout x$closeTimeoutsSeen, expected $CloseTimeouts") }
    if ($lateDrops -gt $CloseTimeouts) { $found.Add("log: pagePrepareCloseDropped sendFailed x$lateDrops, expected at most $CloseTimeouts") }
    if ($dispatched -ne $Keys) { $found.Add("log: trustedKeyDispatched x$dispatched, expected $Keys") }
    $expected = $ExtraTimeouts + $(if ($HungRan) { 1 } else { 0 })
    if ($timeouts -ne $expected) { $found.Add("log: pauseResolved timeout x$timeouts, expected $expected") }
    return $found.ToArray()
}

function Get-StringsIn {
    # Every string inside the `data` of a log entry, however deep. Values, not JSON text, so no escaping hides a title.
    param([object]$Value)
    if ($null -eq $Value) { return }
    if ($Value -is [string]) { return $Value }
    if ($Value -is [System.Collections.IDictionary]) { foreach ($item in $Value.Values) { Get-StringsIn -Value $item }; return }
    if ($Value -is [System.Collections.IEnumerable]) { foreach ($item in $Value) { Get-StringsIn -Value $item }; return }
    if ($Value -is [System.Management.Automation.PSCustomObject]) { foreach ($property in $Value.PSObject.Properties) { Get-StringsIn -Value $property.Value } }
}

function Get-TitleLeakProblems {
    # Step 10, story 7.21: entries with `msg` and `data`. The titles come from the `pagePlayback` entries, and no other entry may hold one. A problem names the entry, never the title.
    param([object[]]$Entries)
    $found = New-Object System.Collections.Generic.List[string]
    $titles = @($Entries | Where-Object { $_.msg -ceq 'pagePlayback' -and -not [string]::IsNullOrEmpty([string]$_.data.title) } | ForEach-Object { [string]$_.data.title } | Select-Object -Unique)
    foreach ($entry in $Entries) {
        if ($entry.msg -ceq 'pagePlayback') { continue }
        $strings = @(Get-StringsIn -Value $entry.data)
        if (@($titles | Where-Object { $title = $_; @($strings | Where-Object { $_.Contains($title) }).Count -gt 0 }).Count -gt 0) { $found.Add("log: a title in $($entry.msg)") }
    }
    return $found.ToArray()
}

# Steps 2 and 9c2 (ticket 12.13): the episode id of the player's sessions whose id starts with `watch`, as in tools/check-netflix-playback.ps1
# (a number becomes a string, two different ones are none). The probe's own, never the product's; the id names a title, so the result stays in variables.
# Above Invoke-SelfTest, which runs it under node on a stubbed player (Get-TitleId reads it).
$TitleIdExpression = @'
(() => {
  let found = null;
  try {
    const v = window.netflix.appContext.state.playerApp.getAPI().videoPlayer;
    for (const s of v.getAllPlayerSessionIds()) {
      if (typeof s !== 'string' || s.indexOf('watch') !== 0) continue;
      const m = v.getVideoPlayerBySessionId(s)?.getMovieId?.();
      const movie = typeof m === 'number' ? String(m) : typeof m === 'string' && m.trim() !== '' ? m : null;
      if (movie === null) continue;
      if (found !== null && found !== movie) { found = null; break; }
      found = movie;
    }
  } catch (e) { found = null; }
  return JSON.stringify({ id: found });
})()
'@

function Get-TitleId {
    # The episode id of the player's `watch` session, or $null. It names a title: the caller passes it to Add-Secret and never writes it.
    try {
        $read = (Invoke-PageEvaluate -Expression $TitleIdExpression) | ConvertFrom-Json
        if ($null -ne $read -and -not [string]::IsNullOrEmpty([string]$read.id)) { return [string]$read.id }
    }
    catch { }
    return $null
}

function Wait-BrowseDocument {
    # The window between the move and the close is short and the path can name a title, so only the comparison leaves here. A failed evaluate during the move is fine.
    # -Move (step 9b, DW-230) reads $MoveDocumentExpression instead and polls on after /browse, until `nav-home` shows, 3 evaluates in a row fail once /browse was seen, or
    # -Seconds have passed. Above Invoke-SelfTest, which runs it on a stubbed page. It returns what Get-CloseMove takes: onBrowse and the UTC times of the first failed evaluate, the first read of /browse and the first
    # read with `nav-home`, with the navigation numbers of the last read of /browse.
    param([double]$Seconds, [switch]$Move)
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    $doc = [ordered]@{ onBrowse = $false; failedAt = $null; seenAt = $null; memberAt = $null; origin = $null; responseStart = $null; domInteractive = $null }
    $failed = 0
    while ($clock.Elapsed.TotalSeconds -lt $Seconds) {
        try {
            if ($Move) {
                $read = (Invoke-PageEvaluate -Expression $MoveDocumentExpression) | ConvertFrom-Json
                $failed = 0
                if ($read.browse -eq $true) {
                    $doc.onBrowse = $true
                    if ($null -eq $doc.seenAt) { $doc.seenAt = [DateTimeOffset]::UtcNow }
                    $doc.origin = $read.origin
                    $doc.responseStart = $read.responseStart
                    $doc.domInteractive = $read.domInteractive
                    if ($read.member -eq $true) { $doc.memberAt = [DateTimeOffset]::UtcNow; break }
                }
            }
            elseif ((Invoke-PageEvaluate -Expression 'location.pathname') -match '^(/[a-zA-Z]{2}(-[a-zA-Z]{2})?)?/browse(/|$)') { return $true }
        }
        catch {
            Note 'path: an evaluate failed during the move'
            if ($Move) {
                if ($null -eq $doc.failedAt) { $doc.failedAt = [DateTimeOffset]::UtcNow }
                # One failed evaluate after /browse is no reason to stop reading: a navigation can drop one. The stop of the app fails every one after it.
                $failed++
                if ($null -ne $doc.seenAt -and $failed -ge 3) { break }
            }
        }
        Start-Sleep -Milliseconds 50
    }
    if ($Move) { return [pscustomobject]$doc }
    return $false
}

function Write-RunSteps {
    # AD-22: one STEP line for each step of $Steps, from the facts of the run; it prints nothing else and starts nothing, so -SelfTest runs it on artificial facts.
    # -Failed: the steps that had a problem. -Results: step -> result of a step that has one of its own: `FAIL`, `PASS`, or `NOT-APPLICABLE:<reason>` with the reason after the colon (ticket 6.23: a part of the run that did not run and a fact of the run is FAIL; content the account does not give is NOT-APPLICABLE:no-content). -Done: the steps that ended. -Open: the step that was running when the run stopped.
    # -StopText: the text of the stop that ended the run ('' for a run that was aborted). The rule "stop text -> result and reason" is in Get-StopReason of the module only (ticket 6.3, DW-452).
    # -Reason: the reason of a run that stopped before it started anything ('' or a reason of the list, e.g. 'lock', 'no-profile', 'busy', 'no-build', 'no-content'). For each step, the first rule that fits:
    #   in -Failed: FAIL; in -Results: that result; the -Open step: the result and reason of Get-StopReason for -StopText, FAIL when there is no text; in -Done: PASS;
    #   any other step has no result of its own: Write-UnfinishedSteps of the module prints it, with the result that goes with the reason of -StopText (else -Reason), and FAIL when there is none.
    param(
        [System.Collections.Generic.Dictionary[string,string]]$Results = $null,
        [System.Collections.Generic.HashSet[string]]$Failed = $null,
        [System.Collections.Generic.HashSet[string]]$Done = $null,
        [string]$Open = '',
        [string]$StopText = '',
        [string]$Reason = '',
        [System.Collections.Generic.HashSet[string]]$Ledger = $null
    )
    if ($null -eq $Ledger) { $Ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal) }
    $stop = if ($StopText.Length -gt 0) { Get-StopReason -Text $StopText } else { $null }
    $unfinishedReason = if ($null -ne $stop) { $stop.Reason } else { $Reason }
    $result = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    $why = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    foreach ($id in $Steps) {
        if ($null -ne $Failed -and $Failed.Contains($id)) { $result[$id] = 'FAIL'; $why[$id] = '' }
        elseif ($null -ne $Results -and $Results.ContainsKey($id)) { $resultAndReason = $Results[$id].Split(':', 2); $result[$id] = $resultAndReason[0]; $why[$id] = $(if ($resultAndReason.Count -gt 1) { $resultAndReason[1] } else { '' }) }
        elseif ($id -ceq $Open) {
            if ($null -ne $stop) { $result[$id] = $stop.Result; $why[$id] = $stop.Reason } else { $result[$id] = 'FAIL'; $why[$id] = '' }
        }
        elseif ($null -ne $Done -and $Done.Contains($id)) { $result[$id] = 'PASS'; $why[$id] = '' }
    }
    if ($result.ContainsKey('setup')) { Write-StepResult -Id 'setup' -Result $result['setup'] -Reason $why['setup'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('setup') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('1')) { Write-StepResult -Id '1' -Result $result['1'] -Reason $why['1'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('1') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('2')) { Write-StepResult -Id '2' -Result $result['2'] -Reason $why['2'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('2') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('3')) { Write-StepResult -Id '3' -Result $result['3'] -Reason $why['3'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('3') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('4')) { Write-StepResult -Id '4' -Result $result['4'] -Reason $why['4'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('4') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('5')) { Write-StepResult -Id '5' -Result $result['5'] -Reason $why['5'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('5') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('5b')) { Write-StepResult -Id '5b' -Result $result['5b'] -Reason $why['5b'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('5b') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('6')) { Write-StepResult -Id '6' -Result $result['6'] -Reason $why['6'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('6') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('7')) { Write-StepResult -Id '7' -Result $result['7'] -Reason $why['7'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('7') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('8')) { Write-StepResult -Id '8' -Result $result['8'] -Reason $why['8'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('8') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('8b')) { Write-StepResult -Id '8b' -Result $result['8b'] -Reason $why['8b'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('8b') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('8c')) { Write-StepResult -Id '8c' -Result $result['8c'] -Reason $why['8c'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('8c') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('8d')) { Write-StepResult -Id '8d' -Result $result['8d'] -Reason $why['8d'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('8d') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('8e')) { Write-StepResult -Id '8e' -Result $result['8e'] -Reason $why['8e'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('8e') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('9')) { Write-StepResult -Id '9' -Result $result['9'] -Reason $why['9'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('9') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('9b')) { Write-StepResult -Id '9b' -Result $result['9b'] -Reason $why['9b'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('9b') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('9c')) { Write-StepResult -Id '9c' -Result $result['9c'] -Reason $why['9c'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('9c') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('9c2')) { Write-StepResult -Id '9c2' -Result $result['9c2'] -Reason $why['9c2'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('9c2') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('9d')) { Write-StepResult -Id '9d' -Result $result['9d'] -Reason $why['9d'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('9d') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('10')) { Write-StepResult -Id '10' -Result $result['10'] -Reason $why['10'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('10') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('cleanup')) { Write-StepResult -Id 'cleanup' -Result $result['cleanup'] -Reason $why['cleanup'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('cleanup') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('end')) { Write-StepResult -Id 'end' -Result $result['end'] -Reason $why['end'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('end') -Ledger $Ledger -Reason $unfinishedReason }
}

function Invoke-SelfTest {
    $factLog = @(@{ msg = 'pagePlayback'; data = @{ title = 'Secret Show'; state = 'playing' } })
    $goodHome = @{ shellOnTop = $true; state = 'foreground>background'; paused = $true; outcome = 'paused'; resolvedAt = 3; muteAt = 5; minimizeAt = 6 }
    $goodSamples = @(@{ paused = $true; t = 100.0 }, @{ paused = $true; t = 100.0 }, @{ paused = $true; t = 100.1 })
    $goodResume = @{ paused = $false; before = 100.0; after = 103.0; dispatched = 0; delivered = 1 }
    $goodToggle = @{ stopped = $true; stopKeys = 1; started = $false; before = 100.0; after = 102.0; startKeys = 0 }
    $goodBarSamples = @(@{ paused = $true; rings = 0; barShown = $true }, @{ paused = $true; rings = 0; barShown = $true }, @{ paused = $true; rings = 0; barShown = $false })
    $goodBarHome = @{ ringBefore = 'control-play-pause-pause'; barShownBefore = $true; pausedAtHome = $true; outcome = 'paused'; samples = $goodBarSamples; resumedPaused = $false; before = 100.0; after = 103.0; dispatched = 0 }
    $goodReturn = @{ iconic = $false; onTop = $true; leftAgain = 0; minimizeAt = 3; activateAt = 5 }
    $goodHung = @{ shellMs = 40; stateMs = 30; outcome = 'timeout'; muteMs = 520; minimizeMs = 530; stale = $true; paused = $true }
    $goodRestore = @{ stage = 'way back'; card = 3; duration = 2149; start = 12.46; sought = $true; at = 13.96; offset = 1.5; attempts = 1; ahead = $false }
    # Restore-Position on a simulated player: a seek lands on the last of -Frames at or before its target, and the time reads the value from
    # before the seek -Lag more times first. Stubs of the page and the module, found by Restore-Position through the caller's scope. The record,
    # the problems and the seek targets come back.
    $restoreRun = {
        param([double]$Start, [double]$From, [double[]]$Frames, [bool]$SeekFails = $false, [int]$Lag = 0, [bool]$NoTime = $false, [int]$PauseThrowsAfter = 0)
        $player = @{ t = $From; landing = $From; lag = 0; clock = 0; targets = New-Object System.Collections.Generic.List[double] }
        $raised = New-Object System.Collections.Generic.List[string]
        $SeekTemplate = 'seek(__MS__)'
        $PauseExpression = 'pause'
        $RestoreSettleMs = 0
        # The clock of the run moves 1000 ms with each read of the player, so a wait of N reads is N seconds (DW-211).
        $restoreClock = { [long]$player.clock }
        $chosenVisited = 3
        $chosenDuration = 2149
        function Note { param([string]$Message) }
        function Add-Jsonl { param($Record) }
        function Add-Problems { param([string[]]$Found) foreach ($item in @($Found)) { if ($item) { $raised.Add($item) } } }
        function Get-Probe {
            $player.clock += 1000
            if ($NoTime) { return [pscustomobject]@{ t = $null } }
            if ($player.lag -gt 0) { $player.lag-- } else { $player.t = $player.landing }
            return [pscustomobject]@{ t = $player.t }
        }
        function Wait-For { param([scriptblock]$Condition, [double]$Seconds = 10, [string]$What = '') for ($i = 0; $i -lt 5; $i++) { if (& $Condition) { return $true } }; return $false }
        function Invoke-PageEvaluate {
            param([string]$Expression)
            if ($Expression -match '^seek\((\d+)\)$') {
                if ($SeekFails) { return $false }
                $target = [double]$Matches[1] / 1000
                $player.targets.Add($target)
                $player.landing = @($Frames | Where-Object { $_ -le $target } | Sort-Object)[-1]
                $player.lag = $Lag
            }
            elseif ($PauseThrowsAfter -gt 0 -and $player.targets.Count -ge $PauseThrowsAfter) { throw 'the page went away' }
            return $true
        }
        Restore-Position -Start $Start -Stage 'browse title'
        return @{ record = $script:restored; problems = $raised.ToArray(); targets = $player.targets.ToArray() }
    }
    # Invoke-OtherTitleWayBack on the same kind of simulated player (ticket 12.13): another title played from -First and stands at -After once
    # paused; a seek lands on the last of -Frames at or before its target. -NoTime reads no position after the pause. The record, the problems,
    # the seek targets and the number of pauses come back. -AccountStart is the script's `$accountStart`, the position of step 2 (the names are one variable).
    # `atPauses` and `atSeeks` hold the fallback of `finally` ($startPosition, $startLength, $startOther) at each pause and each seek, `after` once it returns.
    $otherRun = {
        param([object]$First, [double]$After, [double[]]$Frames = @(0.0), [bool]$NoTime = $false, [object]$AccountStart = $null, [object]$Length = 2003.29, [string]$Mode = 'on')
        $player = @{ t = $After; landing = $After; reads = 0; targets = New-Object System.Collections.Generic.List[double]; pauses = 0; atPauses = New-Object System.Collections.Generic.List[object]; atSeeks = New-Object System.Collections.Generic.List[object] }
        $fallback = { [pscustomobject]@{ position = $script:startPosition; length = $script:startLength; other = $script:startOther } }
        $script:startPosition = $null
        $script:startLength = $null
        $script:startOther = $false
        $raised = New-Object System.Collections.Generic.List[string]
        $SeekTemplate = 'seek(__MS__)'
        $PauseExpression = 'pause'
        $RestoreSettleMs = 0
        $chosenVisited = 2
        $chosenDuration = 2150
        function Note { param([string]$Message) }
        function Add-Jsonl { param($Record) }
        function Add-Problems { param([string[]]$Found) foreach ($item in @($Found)) { if ($item) { $raised.Add($item) } } }
        # -Mode: `on` shows the player, `offWatch` a page that is not /watch, `noView` a /watch with no player view, `offThenOn` a page that is off /watch for
        # its first 2 reads and on the player after them (DW-214).
        function Get-Probe {
            $player.reads++
            if ($NoTime) { return [pscustomobject]@{ t = $null; onWatch = $true; view = $true } }
            $player.t = $player.landing
            return [pscustomobject]@{ t = $player.t; onWatch = ($Mode -cne 'offWatch' -and -not ($Mode -ceq 'offThenOn' -and $player.reads -le 2)); view = ($Mode -cne 'noView') }
        }
        function Wait-For { param([scriptblock]$Condition, [double]$Seconds = 10, [string]$What = '') for ($i = 0; $i -lt 5; $i++) { if (& $Condition) { return $true } }; return $false }
        function Invoke-PageEvaluate {
            param([string]$Expression)
            if ($Expression -match '^seek\((\d+)\)$') {
                $target = [double]$Matches[1] / 1000
                $player.targets.Add($target)
                $player.atSeeks.Add((& $fallback))
                $player.landing = @($Frames | Where-Object { $_ -le $target } | Sort-Object)[-1]
            }
            elseif ($Expression -ceq 'pause') { $player.pauses++; $player.atPauses.Add((& $fallback)) }
            return $true
        }
        $record = Invoke-OtherTitleWayBack -First $First -Length $Length
        $leftOver = & $fallback
        $script:startPosition = $null
        $script:startLength = $null
        $script:startOther = $false
        return @{ record = $record; problems = $raised.ToArray(); targets = $player.targets.ToArray(); pauses = $player.pauses; atPauses = $player.atPauses.ToArray(); atSeeks = $player.atSeeks.ToArray(); after = $leftOver }
    }
    # Get-TitleId on a player stubbed under node (ticket 12.13): -Sessions are `@{ id; movie }` (a movie of $null is no getMovieId), -Throws makes
    # getMovieId throw, -NoApi leaves no window.netflix. The id comes back as Get-TitleId gives it, or 'no node' without node.
    $titleIdHarness = @'
var c = JSON.parse(process.env.MS_CASE);
var players = {};
(c.sessions || []).forEach(function (s) { players[s.id] = s.movie === null ? {} : { getMovieId: function () { if (c.throws) { throw new Error('stub'); } return s.movie; } }; });
globalThis.window = c.noApi ? {} : { netflix: { appContext: { state: { playerApp: { getAPI: function () { return { videoPlayer: {
  getAllPlayerSessionIds: function () { return (c.sessions || []).map(function (s) { return s.id; }); },
  getVideoPlayerBySessionId: function (id) { return players[id]; } } }; } } } } } };
process.stdout.write(String((0, eval)(process.env.MS_EXPR)));
'@
    $hasNode = $null -ne (Get-Command node -ErrorAction SilentlyContinue)
    $titleIdRun = {
        param([object[]]$Sessions = @(), [bool]$Throws = $false, [bool]$NoApi = $false)
        if (-not $hasNode) { return 'no node' }
        function Invoke-PageEvaluate {
            param([string]$Expression)
            $env:MS_CASE = [ordered]@{ sessions = @($Sessions); throws = $Throws; noApi = $NoApi } | ConvertTo-Json -Compress -Depth 5
            $env:MS_EXPR = $Expression
            $env:MS_SCRIPT = $titleIdHarness
            try { return (& node -e 'eval(process.env.MS_SCRIPT)' | Out-String) }
            finally { foreach ($name in 'MS_CASE', 'MS_EXPR', 'MS_SCRIPT') { Remove-Item -LiteralPath "Env:$name" -ErrorAction SilentlyContinue } }
        }
        return Get-TitleId
    }
    # Get-TitleLengthGap of a run of $otherRun, as the step names it.
    $otherGap = { param($Record) Get-TitleLengthGap -Probed 2003.29 -Chosen 2150 -Card 2 -WayBack $Record }
    # Get-RestoreNext: the answer, or what came instead.
    $restoreNext = { param([double]$Start, $At, [int]$Attempts, [bool]$Ahead, [string]$Expect) $got = Get-RestoreNext -Start $Start -At $At -Attempts $Attempts -Ahead:$Ahead; if ($got -cne $Expect) { "got $got, expected $Expect" } }
    $goodReload = @{ reloadedAt = 2; helloAt = 4; readyAt = 5; resolvedAt = 8; outcome = 'staleAnswer' }
    $goodLoaded = @(@{ video = $false; paused = $null; t = $null }, @{ video = $true; paused = $true; t = 50.0 }, @{ video = $true; paused = $true; t = 50.1 })
    $goodPageError = @{ screens = 1; hellos = 1; newDocument = $true; samePath = $true; historyDelta = 0; drift = -12.5; onTop = $true; iconic = $false; stateChanges = 0 }
    $goodGuard = @{ screens = 1; hellos = 0; stayed = $true; ring = $true; playing = $true }
    $goodHidden = @{ screens = 1; hellos = 1; newDocument = $true; samePath = $true; historyDelta = 0; drift = $null; stale = $true; iconic = $true; stateChanges = 0 }
    $goodLog = @(@{ level = 'info'; msg = 'pauseResolved'; outcome = 'paused' }, @{ level = 'warn'; msg = 'appIconMissing' }, @{ level = 'warn'; msg = 'pauseResolved'; outcome = 'timeout' })
    $goodClose = @{ state = 'background>stopping'; outcome = 'ready'; deliveredAt = 1; helloAt = 3; screenAt = 4; readyAt = 5; resolvedAt = 6; stoppedAt = 9; closeMs = 1400; keyInWait = $true; shellOnTop = $true; onBrowse = $true; gone = $true }
    $goodRestart = @{ state = 'background>stopping'; outcome = 'ready'; readyAt = 2; hellos = 0; changes = 'background>stopping stopping>starting starting>foreground' }
    $goodHungClose = @{ state = 'background>stopping'; outcome = 'timeout'; closeMs = 3010; gone = $true }
    $goodTileHome = @{ read = $true; found = $true; background = $true; titled = $true; untitled = $false; titleBefore = $true }
    $goodTileBrowse = @{ read = $true; found = $true; background = $true; titled = $false; untitled = $true }
    $goodBrowseTitle = @{ spa = $true; usable = $true; titleBefore = $true; onBrowse = $true; preview = $true; sameDocument = $true }
    $with = { param($Base, $Name, $Value) $copy = $Base.Clone(); $copy[$Name] = $Value; $copy }
    # Step 9b (DW-230): a log of one move and the document read for it, 100 ms after the start of the log's first entry. The delivery is the zero of every phase.
    $closeZero = [DateTimeOffset]::Parse('2026-11-28T10:00:00.100Z', [Globalization.CultureInfo]::InvariantCulture)
    $closeLog = @(
        @{ ts = '2026-11-28T10:00:00.000Z'; msg = 'appStateChanged' },
        @{ ts = '2026-11-28T10:00:00.100Z'; msg = 'pagePrepareCloseDelivered' },
        @{ ts = '2026-11-28T10:00:01.400Z'; msg = 'pageHello' },
        @{ ts = '2026-11-28T10:00:01.500Z'; msg = 'pageScreen' },
        @{ ts = '2026-11-28T10:00:01.900Z'; msg = 'pageCloseReady' },
        @{ ts = '2026-11-28T10:00:02.000Z'; msg = 'closeResolved' }
    )
    $closeDoc = [pscustomobject]@{ onBrowse = $true; failedAt = $closeZero.AddMilliseconds(300); seenAt = $closeZero.AddMilliseconds(1700); memberAt = $closeZero.AddMilliseconds(1800); origin = (($closeZero.UtcTicks - 621355968000000000) / 10000.0) + 500; responseStart = 900.0; domInteractive = 1200.0 }
    $moveGood = @{ navStartMs = 400; firstByteMs = 1500; interactiveMs = 1700; memberMs = 1900; failedMs = 300; seenMs = 1750; helloMs = 2000; readyMs = 2000; resolvedMs = 2100 }
    $causeIs = { param($Move, [string]$Expect) $got = Get-CloseWatchCause -Move $Move; if ($got -cne $Expect) { "got $got, expected $Expect" } }
    # Wait-BrowseDocument on a stubbed page (DW-230): -Reads are the answers of $MoveDocumentExpression in turn (the last one stays), a string `throw` is an
    # evaluate that fails; any other expression answers /browse. The document it returns and the number of evaluates come back.
    $browseRun = {
        param([object[]]$Reads, [bool]$Move = $true)
        $sim = @{ i = 0 }
        $MoveDocumentExpression = 'move'
        function Note { param([string]$Message) }
        function Start-Sleep { param($Milliseconds) }
        function Invoke-PageEvaluate {
            param([string]$Expression)
            if ($Expression -cne 'move') { return '/browse' }
            $r = $Reads[[math]::Min($sim.i, $Reads.Count - 1)]
            $sim.i++
            if ($r -is [string]) { throw 'Runtime.evaluate failed' }
            return ($r | ConvertTo-Json -Compress)
        }
        $got = if ($Move) { Wait-BrowseDocument -Seconds 1 -Move } else { Wait-BrowseDocument -Seconds 1 }
        return @{ doc = $got; calls = $sim.i }
    }
    $readOff = @{ browse = $false; member = $false; origin = 1000.0; responseStart = 0; domInteractive = 0 }
    $readSeen = @{ browse = $true; member = $false; origin = 1000.0; responseStart = 900.0; domInteractive = 0 }
    $readMember = @{ browse = $true; member = $true; origin = 1000.0; responseStart = 900.0; domInteractive = 1200.0 }
    # Test-RestoreLanded: the answer, or what came instead.
    $landedIs = { param($T, $Before, $Seen, [double]$Start, $Repeat, [double]$StoodMs, [string]$Expect) $got = Test-RestoreLanded -T $T -Before $Before -Seen $Seen -Start $Start -Repeat $Repeat -StoodMs $StoodMs; if ($got -cne $Expect) { "got '$got', expected '$Expect'" } }
    # Wait-ResumeVideo on a simulated player (DW-255): the video comes at the -VideoAtPoll-th read (0 never), each read takes 1000 ms of the run's clock, and Wait-For waits
    # for as many reads as its seconds. -Hellos and -Screens are what the log gets while it waits.
    $resumeRun = {
        param([int]$VideoAtPoll = 0, [int]$Hellos = 0, [string[]]$Screens = @())
        $sim = @{ clock = 0; polls = 0 }
        $resumeClock = { [long]$sim.clock }
        function Get-Probe {
            $sim.polls++
            $sim.clock += 1000
            $here = $VideoAtPoll -gt 0 -and $sim.polls -ge $VideoAtPoll
            return [pscustomobject]@{ video = $here; readyState = $(if ($here) { 4 } else { 0 }); paused = $true; onWatch = $true; view = $true; visibility = 'visible'; prompt = $false }
        }
        function Wait-For { param([scriptblock]$Condition, [double]$Seconds = 10, [string]$What = '') $limit = $sim.clock + [long]($Seconds * 1000); while ($sim.clock -lt $limit) { if (& $Condition) { return $true } }; return $false }
        $read = {
            param([string]$Msg)
            if ($sim.polls -eq 0) { return @() }
            if ($Msg -ceq 'pageHello') { return @(for ($i = 0; $i -lt $Hellos; $i++) { @{ data = @{} } }) }
            return @($Screens | ForEach-Object { @{ data = @{ name = $_ } } })
        }
        return Wait-ResumeVideo -App @{ Id = 1 } -Step 'page-error-hidden' -Read $read
    }

    # AD-22: the STEP lines of Write-RunSteps for artificial facts, read back from its output (`6>&1`) and counted by Get-StepLineProblems against $Steps.
    $partIds = @('setup', '1', '2', '3', '4', '5', '5b', '6', '7', '8', '8b', '8c', '8d', '8e', '9', '9b', '9c', '9c2', '9d')
    $allDone = @($partIds + @('10', 'end'))
    $runStepLines = {
        # -Done, -Failed and -Open are the facts of the run, -Results is step -> result, -StopText is the text of the stop that ended the run, and -Why is the reason of a run that stopped before it started anything.
        param([string[]]$Done = @(), [string[]]$Failed = @(), [string]$Open = '', [hashtable]$Results = @{}, [string]$StopText = '', [string]$Why = '')
        $resultMap = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
        foreach ($key in $Results.Keys) { $resultMap[[string]$key] = [string]$Results[$key] }
        $doneSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        foreach ($id in $Done) { [void]$doneSet.Add($id) }
        $failedSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        foreach ($id in $Failed) { [void]$failedSet.Add($id) }
        $ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        return @(& { Write-RunSteps -Results $resultMap -Failed $failedSet -Done $doneSet -Open $Open -StopText $StopText -Reason $Why -Ledger $ledger } 6>&1 | ForEach-Object { [string]$_ })
    }
    $stepsMismatch = {
        # -Default is the end of the line of each step (for example 'PASS'), -Tail the end of the line of the steps that differ, by step.
        param([string[]]$Lines, [string]$Default, [hashtable]$Tail = @{})
        $want = @(foreach ($id in $Steps) { if ($Tail.ContainsKey($id)) { "STEP $id $($Tail[$id])" } else { "STEP $id $Default" } })
        $found = @(Get-StepLineProblems -Lines $Lines -Steps $Steps)
        if ($found.Count -gt 0 -or ($Lines -join "`n") -cne ($want -join "`n")) { "STEP lines [$($Lines -join ' | ')], expected [$($want -join ' | ')], problems [$($found -join ' | ')]" }
    }
    $tails = {
        # The same tail for each step of -Ids, with -Over on top.
        param([string[]]$Ids, [string]$Tail, [hashtable]$Over = @{})
        $map = @{}
        foreach ($id in $Ids) { $map[$id] = $Tail }
        foreach ($key in $Over.Keys) { $map[$key] = $Over[$key] }
        return $map
    }
    # The steps from -First to -Last, in the order of $Steps.
    $range = { param([string]$First, [string]$Last) $a = [array]::IndexOf($Steps, $First); $b = [array]::IndexOf($Steps, $Last); return @($Steps[$a..$b]) }
    $reasonMismatch = { param([string]$Text, [string]$Want) $stop = Get-StopReason -Text $Text; $got = "$($stop.Result) $($stop.Reason)".TrimEnd(); if ($got -cne $Want) { "the result is '$got', expected '$Want'" } }
    # AD-22 wiring: this script as an AST, parsed once and read by the `wiring:` cases (no -Io seam, DW-431).
    $wiringCache = @{}
    $getAst = {
        if (-not $wiringCache.ContainsKey('ast')) {
            $tokens = $null
            $errors = $null
            $wiringCache['ast'] = [System.Management.Automation.Language.Parser]::ParseFile($PSCommandPath, [ref]$tokens, [ref]$errors)
        }
        return $wiringCache['ast']
    }
    $inFunction = {
        param($Node)
        for ($parent = $Node.Parent; $null -ne $parent; $parent = $parent.Parent) { if ($parent -is [System.Management.Automation.Language.FunctionDefinitionAst]) { return $true } }
        return $false
    }
    # The text of the constant that follows the parameter -Name in a command, or $null.
    $namedValue = {
        param($Command, [string]$Name)
        $elements = @($Command.CommandElements)
        for ($i = 1; $i -lt $elements.Count - 1; $i++) {
            if ($elements[$i] -is [System.Management.Automation.Language.CommandParameterAst] -and $elements[$i].ParameterName -ceq $Name -and $elements[$i + 1] -is [System.Management.Automation.Language.StringConstantExpressionAst]) { return [string]$elements[$i + 1].Value }
        }
        return $null
    }
    # Backlog-54 (DW-500): the gap texts of part 9c2 and the reasons of part 5b are read from the AST of this script and go through Get-BrowseTitleResult and
    # Get-BarHomeResult. A row holds the template of a text (the Value of its AST node), samples for its variables and the expected result.
    $getStatementExpression = {
        # The expression of a statement that is only an expression, else $null.
        param($Statement)
        if ($Statement -is [System.Management.Automation.Language.PipelineAst] -and $Statement.PipelineElements.Count -eq 1) { $Statement = $Statement.PipelineElements[0] }
        if ($Statement -is [System.Management.Automation.Language.CommandExpressionAst]) { return $Statement.Expression }
        return $null
    }
    $getCommandName = {
        # The name of the command of a statement that is one command, else $null.
        param($Statement)
        if ($Statement -is [System.Management.Automation.Language.PipelineAst] -and $Statement.PipelineElements.Count -eq 1) { $Statement = $Statement.PipelineElements[0] }
        if ($Statement -is [System.Management.Automation.Language.CommandAst]) { return $Statement.GetCommandName() }
        return $null
    }
    $getWrites = {
        # Every method call on the variable -Name and every assignment to it, or to a member or an item of it, in -Root. A read is not a write.
        param($Root, [string]$Name)
        foreach ($variable in @($Root.FindAll({ param($n) $n -is [System.Management.Automation.Language.VariableExpressionAst] -and $n.VariablePath.UserPath -match "^(script:)?$Name\z" }, $true))) {
            $target = $variable
            while ($true) {
                $above = $target.Parent
                $climbs = ($above -is [System.Management.Automation.Language.MemberExpressionAst] -and $above -isnot [System.Management.Automation.Language.InvokeMemberExpressionAst] -and $above.Expression -eq $target) -or ($above -is [System.Management.Automation.Language.IndexExpressionAst] -and $above.Target -eq $target) -or $above -is [System.Management.Automation.Language.ConvertExpressionAst] -or $above -is [System.Management.Automation.Language.ArrayLiteralAst]
                if (-not $climbs) { break }
                $target = $above
            }
            if ($variable.Parent -is [System.Management.Automation.Language.InvokeMemberExpressionAst] -and $variable.Parent.Expression -eq $variable) {
                $call = $variable.Parent
                $member = if ($call.Member -is [System.Management.Automation.Language.StringConstantExpressionAst]) { [string]$call.Member.Value } else { '' }
                $arguments = @(if ($null -ne $call.Arguments) { $call.Arguments })
                [pscustomobject]@{ statement = $call; method = $member; arguments = $arguments; operator = ''; right = $null; part = '' }
            }
            elseif ($target.Parent -is [System.Management.Automation.Language.AssignmentStatementAst] -and $target.Parent.Left -eq $target) {
                $assignment = $target.Parent
                $part = if ($target -eq $variable) { '' } elseif ($target -is [System.Management.Automation.Language.MemberExpressionAst] -and $target.Expression -eq $variable) { [string]$target.Member.Value } else { '?' }
                [pscustomobject]@{ statement = $assignment; method = ''; arguments = @(); operator = [string]$assignment.Operator; right = $assignment.Right; part = $part }
            }
        }
    }
    $getProducers = {
        # The producers of parts 9c2 and 5b in -Ast, this script or a mutation of it: { part; statement; node }, the node is the text. Invoke-SelfTest does not count.
        # A write of `$browseGaps`, `$barHomeStep` or the two gap functions that is neither a producer nor one of the known forms is a problem { part; text }.
        param($Ast)
        $producers = New-Object System.Collections.Generic.List[object]
        $problems = New-Object System.Collections.Generic.List[object]
        $add = {
            param([string]$Part, $Statement, $Node)
            $isText = $Node -is [System.Management.Automation.Language.ExpandableStringExpressionAst] -or ($Node -is [System.Management.Automation.Language.StringConstantExpressionAst] -and $Node.StringConstantType -ne [System.Management.Automation.Language.StringConstantType]::BareWord)
            if ($isText) { $producers.Add([pscustomobject]@{ part = $Part; statement = $Statement; node = $Node }) }
            else { & $unknown $Part $Statement }
        }
        $unknown = { param([string]$Part, $Statement) $problems.Add([pscustomobject]@{ part = $Part; text = "check-netflix-pause.ps1 line $($Statement.Extent.StartLineNumber): a form the collector does not know: $($Statement.Extent.Text)" }) }
        $outside = @(@('browseGaps', '9c2'), @('barHomeStep', '5b'))
        foreach ($pair in $outside) {
            foreach ($write in @(& $getWrites $Ast $pair[0])) {
                $owner = $write.statement.Parent
                while ($null -ne $owner -and -not ($owner -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $owner.Name -ceq 'Invoke-SelfTest')) { $owner = $owner.Parent }
                if ($null -ne $owner) { continue }
                if ($write.method.Length -gt 0 -or $write.operator.Length -eq 0) { & $unknown $pair[1] $write.statement; continue }
                $expression = & $getStatementExpression $write.right
                if ($pair[0] -ceq 'browseGaps') {
                    if ($write.part.Length -eq 0 -and $write.operator -ceq 'PlusEquals') { & $add $pair[1] $write.statement $expression; continue }
                    if ($write.part.Length -eq 0 -and $write.operator -ceq 'Equals' -and $expression -is [System.Management.Automation.Language.ArrayExpressionAst]) {
                        $inner = @($expression.SubExpression.Statements)
                        if ($inner.Count -eq 0 -or ($inner.Count -eq 1 -and (& $getCommandName $inner[0]) -ceq 'Get-BrowseTitleGaps')) { continue }
                    }
                }
                else {
                    if ($write.part -ceq 'reason' -and $write.operator -ceq 'Equals') { & $add $pair[1] $write.statement $expression; continue }
                    if ($write.part.Length -eq 0 -and $write.operator -ceq 'Equals') {
                        if ($expression -is [System.Management.Automation.Language.VariableExpressionAst] -and $expression.VariablePath.UserPath -eq 'null') { continue }
                        if ($expression -is [System.Management.Automation.Language.ConvertExpressionAst] -and $expression.Child -is [System.Management.Automation.Language.HashtableAst]) {
                            $empty = @($expression.Child.KeyValuePairs | Where-Object { $_.Item1.Value -ceq 'reason' } | ForEach-Object { & $getStatementExpression $_.Item2 } | Where-Object { $_ -is [System.Management.Automation.Language.StringConstantExpressionAst] -and $_.Value -ceq '' })
                            if ($empty.Count -eq 1) { continue }
                        }
                    }
                }
                & $unknown $pair[1] $write.statement
            }
        }
        foreach ($name in 'Get-TitleLengthGap', 'Get-BrowseTitleGaps') {
            $definitions = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ceq $name }, $true))
            if ($definitions.Count -ne 1) { $problems.Add([pscustomobject]@{ part = '9c2'; text = "$($definitions.Count) definitions of $name, expected 1" }); continue }
            $returns = @($definitions[0].FindAll({ param($n) $n -is [System.Management.Automation.Language.ReturnStatementAst] }, $true))
            if ($name -ceq 'Get-TitleLengthGap') {
                foreach ($return in $returns) { & $add '9c2' $return (& $getStatementExpression $return.Pipeline) }
                # `$text +=` and `$tail` are no producers: no rule reads their words.
                foreach ($write in @(& $getWrites $definitions[0] 'text')) {
                    if ($write.method.Length -gt 0 -or $write.part.Length -gt 0) { & $unknown '9c2' $write.statement }
                    elseif ($write.operator -ceq 'Equals') { & $add '9c2' $write.statement (& $getStatementExpression $write.right) }
                    elseif ($write.operator -cne 'PlusEquals') { & $unknown '9c2' $write.statement }
                }
                continue
            }
            foreach ($return in $returns) { if ($return.Extent.Text -cne 'return $found.ToArray()') { & $unknown '9c2' $return } }
            $calls = 0
            foreach ($write in @(& $getWrites $definitions[0] 'found')) {
                if ($write.method -ceq 'ToArray' -and $write.arguments.Count -eq 0) { continue }
                if ($write.method -ceq 'Add' -and $write.arguments.Count -eq 1) {
                    $argument = $write.arguments[0]
                    if ($argument -is [System.Management.Automation.Language.ParenExpressionAst] -and (& $getCommandName $argument.Pipeline) -ceq 'Get-TitleLengthGap') { $calls++; continue }
                    & $add '9c2' $write.statement $argument
                    continue
                }
                if ($write.method.Length -eq 0 -and $write.part.Length -eq 0 -and $write.operator -ceq 'Equals' -and (& $getCommandName $write.right) -ceq 'New-Object') { continue }
                & $unknown '9c2' $write.statement
            }
            if ($calls -ne 1) { $problems.Add([pscustomobject]@{ part = '9c2'; text = "$calls calls of Get-TitleLengthGap in the gaps of Get-BrowseTitleGaps, expected 1" }) }
        }
        return New-Object PSObject -Property ([ordered]@{ producers = [object[]]$producers.ToArray(); problems = [object[]]$problems.ToArray() })
    }
    $producerProblems = {
        # The producers of part -Part in -Ast against -Rows ({ Part; Text; Samples; Result }): each sample of the row of a producer gives its variables, the text node
        # is run, and the rule of the part must give the result of the row. Every row needs a producer.
        param($Ast, [string]$Part, [object[]]$Rows)
        $collected = & $getProducers $Ast
        foreach ($entry in @($collected.problems | Where-Object { $_.part -ceq $Part })) { $entry.text }
        $partRows = @($Rows | Where-Object { $_.Part -ceq $Part })
        $used = New-Object 'System.Collections.Generic.HashSet[int]'
        foreach ($producer in @($collected.producers | Where-Object { $_.part -ceq $Part })) {
            $where = "check-netflix-pause.ps1 line $($producer.node.Extent.StartLineNumber)"
            $index = -1
            for ($i = 0; $i -lt $partRows.Count; $i++) { if ($partRows[$i].Text -ceq $producer.node.Value) { $index = $i; break } }
            if ($index -lt 0) { "${where}: no row of part $Part for the text '$($producer.node.Value)'"; continue }
            [void]$used.Add($index)
            $variables = @($producer.node.FindAll({ param($n) $n -is [System.Management.Automation.Language.VariableExpressionAst] }, $true) | ForEach-Object { $_.VariablePath.UserPath } | Select-Object -Unique)
            foreach ($sample in @($partRows[$index].Samples)) {
                $missing = @($variables | Where-Object { -not $sample.ContainsKey($_) })
                if ($missing.Count -gt 0) { "${where}: no sample for $($missing -join ', ') in the row of '$($partRows[$index].Text)'"; continue }
                $value = [string](& {
                        foreach ($key in $sample.Keys) { Set-Variable -Name $key -Value $sample[$key] }
                        & ([scriptblock]::Create($producer.node.Extent.Text))
                    })
                $result = if ($Part -ceq '9c2') { Get-BrowseTitleResult -Gaps @($value) } else { Get-BarHomeResult -Reason $value }
                if ($result -cne $partRows[$index].Result) { "${where}: the text '$value' gives '$result', expected '$($partRows[$index].Result)'" }
            }
        }
        for ($i = 0; $i -lt $partRows.Count; $i++) { if (-not $used.Contains($i)) { "no producer for the row of part $Part '$($partRows[$i].Text)'" } }
    }
    $noContent = 'NOT-APPLICABLE:no-content'
    $lengthGap = 'another title than step 2: /watch of title $Card of the progress cards of step 2 plays another episode, $([math]::Round($length, 2)) s long against the $([math]::Round($chosenLength, 2)) s of step 2, so the step does not seek it to the position of step 2'
    $producerRows = @(
        @{ Part = '9c2'; Text = 'another title than step 2: $tail (DW-169, DW-183)'; Samples = @(@{ tail = 'it played from 1 s to 2 s and stays there' }); Result = $noContent },
        @{ Part = '9c2'; Text = 'another title than step 2 (DW-169, DW-183)'; Samples = @(@{}); Result = $noContent },
        @{ Part = '9c2'; Text = $lengthGap; Samples = @(@{ Card = 2; length = 2003.29; chosenLength = 2150 }); Result = $noContent },
        @{ Part = '9c2'; Text = '$text (DW-169, DW-183)'; Samples = @(@{ text = 'another title than step 2: /watch of title 2 of the progress cards of step 2 plays another episode' }); Result = $noContent },
        @{ Part = '9c2'; Text = 'the open in the same document did not play, so /watch came through location.assign'; Samples = @(@{}); Result = 'FAIL' },
        @{ Part = '9c2'; Text = 'no usable start'; Samples = @(@{}); Result = 'FAIL' },
        @{ Part = '9c2'; Text = 'no pagePlayback with a title before Home'; Samples = @(@{}); Result = 'FAIL' },
        @{ Part = '9c2'; Text = 'Back did not reach /browse'; Samples = @(@{}); Result = 'FAIL' },
        @{ Part = '9c2'; Text = 'no preview <video> on /browse'; Samples = @(@{}); Result = 'FAIL' },
        @{ Part = '9c2'; Text = 'a new document before the answer to pause'; Samples = @(@{}); Result = 'FAIL' },
        @{ Part = '9c2'; Text = 'the app window was not on top for Home'; Samples = @(@{}); Result = 'FAIL' },
        @{ Part = '9c2'; Text = 'no Home on /watch before the way out, so the title on the tile is not shown'; Samples = @(@{}); Result = 'FAIL' },
        @{ Part = '5b'; Text = 'a skip or next-episode button is showing, so OK after the return would click it'; Samples = @(@{}); Result = $noContent },
        @{ Part = '5b'; Text = 'the video is not playing, so down has no bar to show over it'; Samples = @(@{}); Result = 'FAIL' },
        @{ Part = '5b'; Text = 'down did not show the bar with the ring on play/pause'; Samples = @(@{}); Result = 'FAIL' }
    )
    $producerRule = {
        # Each mutation of the text of this script (in memory) gives the problem that -Want names. The producer of -At (its text) is where the change goes: `node`
        # replaces the text, `statement` the statement, `before` puts a line above its line, `end` appends one. The text is also in the table, so the place comes from the AST.
        $scriptText = [IO.File]::ReadAllText($PSCommandPath)
        $errors = $null
        $clean = & $getProducers ([System.Management.Automation.Language.Parser]::ParseInput($scriptText, [ref]$null, [ref]$errors))
        $rowsWith = { param([string]$Old, [string]$New) foreach ($row in $producerRows) { $copy = $row.Clone(); $copy.Text = $copy.Text.Replace($Old, $New); $copy } }
        $barButton = 'a skip or next-episode button is showing, so OK after the return would click it'
        $homeGap = 'no Home on /watch before the way out, so the title on the tile is not shown'
        $mutations = @(
            @{ Name = 'a new text added to the browse gaps'; Part = '9c2'; Where = 'end'; New = '$browseGaps += ''x'''; Want = "check-netflix-pause.ps1 line *: no row of part 9c2 for the text 'x'" },
            @{ Name = 'a method on the browse gaps'; Part = '9c2'; Where = 'end'; New = '$browseGaps.Add(''x'')'; Want = 'check-netflix-pause.ps1 line *: a form the collector does not know*' },
            @{ Name = 'a variable added to the browse gaps'; Part = '9c2'; Where = 'end'; New = '$browseGaps += $x'; Want = 'check-netflix-pause.ps1 line *: a form the collector does not know*' },
            @{ Name = 'a new bar reason'; Part = '5b'; Where = 'end'; New = '$barHomeStep.reason = ''x'''; Want = "check-netflix-pause.ps1 line *: no row of part 5b for the text 'x'" },
            @{ Name = 'a bar reason through an index'; Part = '5b'; Where = 'end'; New = '$barHomeStep[''reason''] = ''x'''; Want = 'check-netflix-pause.ps1 line *: a form the collector does not know*' },
            @{ Name = 'a variable in the gaps of Get-BrowseTitleGaps'; Part = '9c2'; Where = 'before'; At = 'no preview <video> on /browse'; New = '$found.Add($x)'; Want = 'check-netflix-pause.ps1 line *: a form the collector does not know*' },
            @{ Name = 'a text joined in the gaps of Get-BrowseTitleGaps'; Part = '9c2'; Where = 'before'; At = 'no preview <video> on /browse'; New = '$found.Add(''a'' + ''b'')'; Want = 'check-netflix-pause.ps1 line *: a form the collector does not know*' },
            @{ Name = 'a return of a variable in Get-TitleLengthGap'; Part = '9c2'; Where = 'before'; At = 'another title than step 2 (DW-169, DW-183)'; New = 'return $tail'; Want = 'check-netflix-pause.ps1 line *: a form the collector does not know*' },
            @{ Name = 'a producer of the browse gaps removed'; Part = '9c2'; Where = 'statement'; At = $homeGap; New = '$null = 0'; Want = "no producer for the row of part 9c2 '$homeGap'" },
            @{ Name = 'a producer of the bar reason removed'; Part = '5b'; Where = 'statement'; At = $barButton; New = '$null = 0'; Want = "no producer for the row of part 5b '$barButton'" },
            @{ Name = 'a word of part 9c2 changed'; Part = '9c2'; Where = 'node'; At = 'another title than step 2 (DW-169, DW-183)'; New = '''another film than step 2 (DW-169, DW-183)'''; Want = "check-netflix-pause.ps1 line *: no row of part 9c2 for the text 'another film than*" },
            @{ Name = 'a word of part 9c2 changed in the producer and the row'; Part = '9c2'; Where = 'node'; At = 'another title than step 2 (DW-169, DW-183)'; New = '''another film than step 2 (DW-169, DW-183)'''; Rows = { & $rowsWith 'another title than step 2 (' 'another film than step 2 (' }; Want = "check-netflix-pause.ps1 line *: the text 'another film than*' gives 'FAIL', expected '$noContent'" },
            @{ Name = 'a word of part 5b changed in the producer and the row'; Part = '5b'; Where = 'node'; At = $barButton; New = '''a skip or next-episode button is visible, so OK after the return would click it'''; Rows = { & $rowsWith 'button is showing' 'button is visible' }; Want = "check-netflix-pause.ps1 line *: the text '*button is visible*' gives 'FAIL', expected '$noContent'" },
            @{ Name = 'a variable with no sample'; Part = '9c2'; Where = 'none'; Rows = { foreach ($row in $producerRows) { $copy = $row.Clone(); if ($copy.Text -clike '*$tail*') { $copy.Samples = @(@{}) }; $copy } }; Want = 'check-netflix-pause.ps1 line *: no sample for tail*' }
        )
        foreach ($mutation in $mutations) {
            $mutated = $scriptText
            if ($mutation.Where -ceq 'end') { $mutated = $scriptText + "`r`n" + $mutation.New + "`r`n" }
            elseif ($mutation.Where -cne 'none') {
                $found = @($clean.producers | Where-Object { $_.node.Value -ceq $mutation.At })
                if ($found.Count -ne 1) { "$($mutation.Name): $($found.Count) producers of '$($mutation.At)', expected 1"; continue }
                $extent = if ($mutation.Where -ceq 'statement') { $found[0].statement.Extent } else { $found[0].node.Extent }
                if ($mutation.Where -ceq 'before') {
                    $lineStart = $scriptText.LastIndexOf("`n", $extent.StartOffset) + 1
                    $mutated = $scriptText.Substring(0, $lineStart) + $mutation.New + "`r`n" + $scriptText.Substring($lineStart)
                }
                else { $mutated = $scriptText.Substring(0, $extent.StartOffset) + $mutation.New + $scriptText.Substring($extent.EndOffset) }
            }
            $errors = $null
            $mutatedAst = [System.Management.Automation.Language.Parser]::ParseInput($mutated, [ref]$null, [ref]$errors)
            if ($errors.Count -gt 0) { "$($mutation.Name): the mutation does not parse: $($errors[0].Message)"; continue }
            $rows = if ($null -ne $mutation.Rows) { @(& $mutation.Rows) } else { $producerRows }
            $problems = @(& $producerProblems $mutatedAst $mutation.Part $rows)
            if (@($problems | Where-Object { $_ -like $mutation.Want }).Count -lt 1) { "$($mutation.Name): no problem like '$($mutation.Want)', found [$($problems -join ' | ')]" }
        }
    }
    $cases = @(
        @{ name = 'home passes'; expect = 0; run = { Get-HomeProblems -Step $goodHome } },
        @{ name = 'home: the shell not on top'; expect = 1; run = { Get-HomeProblems -Step (& $with $goodHome 'shellOnTop' $false) } },
        @{ name = 'home: still playing'; expect = 1; run = { Get-HomeProblems -Step (& $with $goodHome 'paused' $false) } },
        @{ name = 'home: another outcome'; expect = 1; run = { Get-HomeProblems -Step (& $with $goodHome 'outcome' 'timeout') } },
        @{ name = 'home: mute before the result'; expect = 1; run = { Get-HomeProblems -Step (& $with $goodHome 'muteAt' 1) } },
        @{ name = 'home: minimize before the result'; expect = 1; run = { Get-HomeProblems -Step (& $with $goodHome 'minimizeAt' 2) } },
        @{ name = 'home: no minimize'; expect = 1; run = { Get-HomeProblems -Step (& $with $goodHome 'minimizeAt' -1) } },
        @{ name = 'return passes'; expect = 0; run = { Get-HoldProblems -Samples $goodSamples -Seconds 5 } },
        @{ name = 'return: playing in one sample'; expect = 1; run = { Get-HoldProblems -Samples @($goodSamples[0], $goodSamples[1], @{ paused = $false; t = 100.1 }) -Seconds 5 } },
        @{ name = 'return: t moves'; expect = 1; run = { Get-HoldProblems -Samples @($goodSamples[0], $goodSamples[1], @{ paused = $true; t = 102.0 }) -Seconds 5 } },
        @{ name = 'return: too few samples'; expect = 1; run = { Get-HoldProblems -Samples @($goodSamples[0]) -Seconds 5 } },
        @{ name = 'return: too short'; expect = 1; run = { Get-HoldProblems -Samples $goodSamples -Seconds 1 } },
        @{ name = 'resume passes'; expect = 0; run = { Get-ResumeProblems -Step $goodResume } },
        @{ name = 'resume: still paused'; expect = 1; run = { Get-ResumeProblems -Step (& $with $goodResume 'paused' $true) } },
        @{ name = 'resume: t stands'; expect = 1; run = { Get-ResumeProblems -Step (& $with $goodResume 'after' 100.1) } },
        @{ name = 'resume: through Space'; expect = 1; run = { Get-ResumeProblems -Step (& $with $goodResume 'dispatched' 1) } },
        @{ name = 'bar home passes'; expect = 0; run = { Get-BarHomeProblems -Step $goodBarHome } },
        @{ name = 'bar home: no ring before Home'; expect = 1; run = { Get-BarHomeProblems -Step (& $with $goodBarHome 'ringBefore' '') } },
        @{ name = 'bar home: the ring is on another control'; expect = 1; run = { Get-BarHomeProblems -Step (& $with $goodBarHome 'ringBefore' 'control-next') } },
        @{ name = 'bar home: the bar was not shown'; expect = 1; run = { Get-BarHomeProblems -Step (& $with $goodBarHome 'barShownBefore' $false) } },
        @{ name = 'bar home: still playing after Home'; expect = 1; run = { Get-BarHomeProblems -Step (& $with $goodBarHome 'pausedAtHome' $false) } },
        @{ name = 'bar home: another outcome'; expect = 1; run = { Get-BarHomeProblems -Step (& $with $goodBarHome 'outcome' 'staleAnswer') } },
        @{ name = 'bar home: too few samples'; expect = 1; run = { Get-BarHomeProblems -Step (& $with $goodBarHome 'samples' @($goodBarSamples[0])) } },
        @{ name = 'bar home: playing in one sample'; expect = 1; run = { Get-BarHomeProblems -Step (& $with $goodBarHome 'samples' @($goodBarSamples[0], @{ paused = $false; rings = 0; barShown = $true }, $goodBarSamples[2])) } },
        @{ name = 'bar home: a ring in one sample'; expect = 1; run = { Get-BarHomeProblems -Step (& $with $goodBarHome 'samples' @($goodBarSamples[0], @{ paused = $true; rings = 1; barShown = $true }, $goodBarSamples[2])) } },
        @{ name = 'bar home: the bar stays'; expect = 1; run = { Get-BarHomeProblems -Step (& $with $goodBarHome 'samples' @($goodBarSamples[0], $goodBarSamples[1], @{ paused = $true; rings = 0; barShown = $true })) } },
        @{ name = 'bar home: OK did not resume'; expect = 1; run = { Get-BarHomeProblems -Step (& $with $goodBarHome 'resumedPaused' $true) } },
        @{ name = 'bar home: t stands after OK'; expect = 1; run = { Get-BarHomeProblems -Step (& $with $goodBarHome 'after' 100.1) } },
        @{ name = 'bar home: OK through a key'; expect = 1; run = { Get-BarHomeProblems -Step (& $with $goodBarHome 'dispatched' 1) } },
        @{ name = 'toggle passes'; expect = 0; run = { Get-ToggleProblems -Step $goodToggle } },
        @{ name = 'toggle: Space did not stop it'; expect = 1; run = { Get-ToggleProblems -Step (& $with $goodToggle 'stopped' $false) } },
        @{ name = 'toggle: no key on the playing video'; expect = 1; run = { Get-ToggleProblems -Step (& $with $goodToggle 'stopKeys' 0) } },
        @{ name = 'toggle: the next OK did not start it'; expect = 1; run = { Get-ToggleProblems -Step (& $with $goodToggle 'started' $true) } },
        @{ name = 'toggle: t stands'; expect = 1; run = { Get-ToggleProblems -Step (& $with $goodToggle 'after' 100.1) } },
        @{ name = 'toggle: a key on the paused video'; expect = 1; run = { Get-ToggleProblems -Step (& $with $goodToggle 'startKeys' 1) } },
        @{ name = 'return in the wait passes'; expect = 0; run = { Get-ReturnInWaitProblems -Step $goodReturn } },
        @{ name = 'return in the wait: minimized'; expect = 1; run = { Get-ReturnInWaitProblems -Step (& $with $goodReturn 'iconic' $true) } },
        @{ name = 'return in the wait: not on top'; expect = 1; run = { Get-ReturnInWaitProblems -Step (& $with $goodReturn 'onTop' $false) } },
        @{ name = 'return in the wait: left again'; expect = 1; run = { Get-ReturnInWaitProblems -Step (& $with $goodReturn 'leftAgain' 1) } },
        @{ name = 'return in the wait: no minimize'; expect = 1; run = { Get-ReturnInWaitProblems -Step (& $with $goodReturn 'minimizeAt' ([int]-1)) } },
        @{ name = 'return in the wait: activate first'; expect = 1; run = { Get-ReturnInWaitProblems -Step (& $with $goodReturn 'activateAt' 1) } },
        @{ name = 'hung page passes'; expect = 0; run = { Get-HungProblems -Step $goodHung } },
        @{ name = 'hung page: the shell waited'; expect = 1; run = { Get-HungProblems -Step (& $with $goodHung 'shellMs' 600) } },
        @{ name = 'hung page: hidden before the deadline'; expect = 1; run = { Get-HungProblems -Step (& $with $goodHung 'muteMs' 100) } },
        @{ name = 'hung page: hidden long after the deadline'; expect = 1; run = { Get-HungProblems -Step (& $with $goodHung 'minimizeMs' 2000) } },
        @{ name = 'hung page: the page answered in time'; expect = 1; run = { Get-HungProblems -Step (& $with $goodHung 'outcome' 'paused') } },
        @{ name = 'hung page: no stale answer'; expect = 1; run = { Get-HungProblems -Step (& $with $goodHung 'stale' $false) } },
        @{ name = 'reload passes'; expect = 0; run = { Get-ReloadProblems -Step $goodReload } },
        @{ name = 'reload: ready before hello'; expect = 1; run = { Get-ReloadProblems -Step (& $with $goodReload 'readyAt' 3) } },
        @{ name = 'reload: no ready session'; expect = 1; run = { Get-ReloadProblems -Step (& $with $goodReload 'readyAt' -1) } },
        @{ name = 'reload: another outcome'; expect = 1; run = { Get-ReloadProblems -Step (& $with $goodReload 'outcome' 'dropped') } },
        @{ name = 'loaded passes, also before the video exists'; expect = 0; run = { Get-LoadedHoldProblems -Samples $goodLoaded -Step 'reload' } },
        @{ name = 'loaded: no video at all passes'; expect = 0; run = { Get-LoadedHoldProblems -Samples @($goodLoaded[0], $goodLoaded[0], $goodLoaded[0]) -Step 'reload' } },
        @{ name = 'loaded: playing'; expect = 1; run = { Get-LoadedHoldProblems -Samples @($goodLoaded[0], $goodLoaded[1], @{ video = $true; paused = $false; t = 50.1 }) -Step 'reload' } },
        @{ name = 'loaded: t moves'; expect = 1; run = { Get-LoadedHoldProblems -Samples @($goodLoaded[0], $goodLoaded[1], @{ video = $true; paused = $true; t = 58.0 }) -Step 'reload' } },
        @{ name = 'page error passes'; expect = 0; run = { Get-PageErrorProblems -Step $goodPageError -Kind 'foreground' } },
        @{ name = 'page error: no screen'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodPageError 'screens' 0) -Kind 'foreground' } },
        @{ name = 'page error: no new hello'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodPageError 'hellos' 0) -Kind 'foreground' } },
        @{ name = 'page error: two reloads'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodPageError 'hellos' 2) -Kind 'foreground' } },
        @{ name = 'page error: the old document'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodPageError 'newDocument' $false) -Kind 'foreground' } },
        @{ name = 'page error: another address'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodPageError 'samePath' $false) -Kind 'foreground' } },
        @{ name = 'page error: a new history entry'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodPageError 'historyDelta' 1) -Kind 'foreground' } },
        @{ name = 'page error: history not read'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodPageError 'historyDelta' $null) -Kind 'foreground' } },
        @{ name = 'page error: the limit of the distance'; expect = 0; run = { Get-PageErrorProblems -Step (& $with $goodPageError 'drift' ([double]-60)) -Kind 'foreground' } },
        @{ name = 'page error: too far back'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodPageError 'drift' ([double]-60.5)) -Kind 'foreground' } },
        @{ name = 'page error: too far ahead'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodPageError 'drift' ([double]61)) -Kind 'foreground' } },
        @{ name = 'page error: no video on top'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodPageError 'drift' $null) -Kind 'foreground' } },
        @{ name = 'page error: not on top'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodPageError 'onTop' $false) -Kind 'foreground' } },
        @{ name = 'page error: minimized'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodPageError 'iconic' $true) -Kind 'foreground' } },
        @{ name = 'page error: a state change'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodPageError 'stateChanges' 1) -Kind 'foreground' } },
        @{ name = 'page error guard passes'; expect = 0; run = { Get-PageErrorProblems -Step $goodGuard -Kind 'guard' } },
        @{ name = 'page error guard: no screen'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodGuard 'screens' 0) -Kind 'guard' } },
        @{ name = 'page error guard: it reloaded'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodGuard 'hellos' 1) -Kind 'guard' } },
        @{ name = 'page error guard: the page left the screen'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodGuard 'stayed' $false) -Kind 'guard' } },
        @{ name = 'page error guard: no ring'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodGuard 'ring' $false) -Kind 'guard' } },
        @{ name = 'page error guard: the video stopped'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodGuard 'playing' $false) -Kind 'guard' } },
        @{ name = 'page error hidden passes, with no video'; expect = 0; run = { Get-PageErrorProblems -Step $goodHidden -Kind 'background' } },
        @{ name = 'page error hidden: no new hello'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodHidden 'hellos' 0) -Kind 'background' } },
        @{ name = 'page error hidden: a new history entry'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodHidden 'historyDelta' 1) -Kind 'background' } },
        @{ name = 'page error hidden: not minimized'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodHidden 'iconic' $false) -Kind 'background' } },
        @{ name = 'page error hidden: a state change'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodHidden 'stateChanges' 1) -Kind 'background' } },
        @{ name = 'page error hidden: too far'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodHidden 'drift' ([double]-90)) -Kind 'background' } },
        @{ name = 'page error hidden: no stale answer'; expect = 1; run = { Get-PageErrorProblems -Step (& $with $goodHidden 'stale' $false) -Kind 'background' } },
        @{ name = 'restore passes'; expect = 0; run = { Get-RestoreProblems -Step $goodRestore } },
        @{ name = 'restore: far off'; expect = 1; run = { Get-RestoreProblems -Step (& $with $goodRestore 'offset' 9) } },
        @{ name = 'restore: no seek'; expect = 1; run = { Get-RestoreProblems -Step (& $with $goodRestore 'sought' $false) } },
        @{ name = 'restore: a problem names both positions, the step and the card'; expect = 0; run = { $got = @(Get-RestoreProblems -Step (& $with (& $with (& $with $goodRestore 'stage' 'browse title') 'at' 6.04) 'offset' -6.42)); if ($got.Count -ne 1 -or -not ($got[0].Contains('(browse title)') -and $got[0].Contains('title 3 of the progress cards') -and $got[0].Contains('at 6.04 s') -and $got[0].Contains('12.46 s before the run'))) { "got [$($got -join '; ')]" } } },
        # Ticket 12.2, step 9c2 on UM760: the seek to 12.459 s landed on the key frame at 6.042 s and stood there.
        @{ name = 'restore next: a key frame 6.4 s short seeks past the position'; expect = 0; run = { & $restoreNext 12.459 6.042 1 $false 'seekAhead' } },
        @{ name = 'restore next: a landing within the tolerance is done'; expect = 0; run = { & $restoreNext 6.417 6.042 1 $false 'done' } },
        @{ name = 'restore next: the next key frame past the position is done'; expect = 0; run = { & $restoreNext 12.459 12.9 2 $true 'done' } },
        @{ name = 'restore next: exactly the tolerance short is done'; expect = 0; run = { & $restoreNext 12.0 7.0 1 $false 'done' } },
        @{ name = 'restore next: exactly 10 s short seeks past the position'; expect = 0; run = { & $restoreNext 30.0 20.0 1 $false 'seekAhead' } },
        @{ name = 'restore next: more than 10 s short seeks to the position'; expect = 0; run = { & $restoreNext 30.0 19.9 1 $false 'seek' } },
        @{ name = 'restore next: still far short after the seek past it seeks to the position'; expect = 0; run = { & $restoreNext 30.0 21.0 2 $true 'seek' } },
        @{ name = 'restore next: the last seek is never past the position'; expect = 0; run = { & $restoreNext 12.459 6.042 2 $false 'seek' } },
        @{ name = 'restore: a seek with no position read after it'; expect = 0; run = { $got = @(Get-RestoreProblems -Step (& $with (& $with $goodRestore 'at' $null) 'offset' $null)); if ($got.Count -ne 1 -or -not ($got[0].Contains('with no position read after 1 seeks') -and $got[0].Contains('(offset unknown)'))) { "got [$($got -join '; ')]" } } },
        # Restore-Position itself, on the key frames of step 9c2 on UM760: 6.042 s, and the next one somewhere after 12.459 s (not measured; 12.6 s here).
        @{ name = 'restore run: a key frame short, then the next one past the position'; expect = 0; run = { $r = & $restoreRun 12.459 39.7 @(0.0, 6.042, 12.6, 19.0); $rec = $r.record; if ($r.problems.Count -ne 0 -or $rec.attempts -ne 2 -or $rec.ahead -ne $true -or $rec.at -ne 12.6 -or $rec.offset -ne 0.14 -or $rec.card -ne 3 -or $rec.duration -ne 2149 -or $rec.stage -cne 'browse title' -or $r.targets.Count -ne 2 -or $r.targets[0] -ne 12.459 -or $r.targets[1] -ne 16.959 -or @($rec.tries).Count -ne 2 -or $rec.tries[0].at -ne 6.04 -or $rec.tries[1].target -ne 16.96) { "got $($rec | ConvertTo-Json -Compress -Depth 4), targets [$($r.targets -join ',')], problems [$($r.problems -join '; ')]" } } },
        # The time from before the seek is within the tolerance and the player shows it two reads longer: it is no landing.
        @{ name = 'restore run: a late landing is read after it lands, not the time before the seek'; expect = 0; run = { $r = & $restoreRun 12.459 14.0 @(0.0, 6.042, 12.6, 19.0) $false 2; $rec = $r.record; if ($r.problems.Count -ne 0 -or $rec.attempts -ne 2 -or $rec.at -ne 12.6 -or $rec.tries[0].before -ne 14.0 -or $rec.tries[0].at -ne 6.04) { "got $($rec | ConvertTo-Json -Compress -Depth 4), problems [$($r.problems -join '; ')]" } } },
        @{ name = 'restore run: the next key frame beyond the seek past the position stops with a problem'; expect = 0; run = { $r = & $restoreRun 12.459 39.7 @(0.0, 6.042, 17.1) $false 1; if ($r.problems.Count -ne 1 -or $r.record.attempts -ne 3 -or $r.targets[2] -ne 12.459 -or -not $r.problems[0].Contains('at 6.04 s after 3 seeks')) { "got $($r.record | ConvertTo-Json -Compress -Depth 4), problems [$($r.problems -join '; ')]" } } },
        @{ name = 'restore run: no time read after the seeks is a problem'; expect = 0; run = { $r = & $restoreRun 12.459 39.7 @(0.0, 12.459) $false 0 $true; if ($r.problems.Count -ne 1 -or $r.record.attempts -ne 3 -or -not $r.problems[0].Contains('with no position read after 3 seeks')) { "got $($r.record | ConvertTo-Json -Compress -Depth 4), problems [$($r.problems -join '; ')]" } } },
        @{ name = 'restore run: a throw after a seek reads the time again'; expect = 0; run = { $r = & $restoreRun 12.459 39.7 @(0.0, 6.042, 12.6, 19.0) $false 0 $false 2; if ($r.problems.Count -ne 0 -or $r.record.attempts -ne 2 -or $r.record.at -ne 12.6) { "got $($r.record | ConvertTo-Json -Compress -Depth 4), problems [$($r.problems -join '; ')]" } } },
        @{ name = 'restore run: the S2 miss stops after 3 seeks with both positions'; expect = 0; run = { $r = & $restoreRun 1948.32 1950.1 @(0.41) $false 1; if ($r.problems.Count -ne 1 -or $r.record.attempts -ne 3 -or $r.record.ahead -ne $false -or -not $r.problems[0].Contains('at 0.41 s after 3 seeks, it was at 1948.32 s before the run (-1947.91 s)')) { "got $($r.record | ConvertTo-Json -Compress -Depth 4), problems [$($r.problems -join '; ')]" } } },
        @{ name = 'restore run: a seek onto the position is one seek'; expect = 0; run = { $r = & $restoreRun 12.459 39.7 @(0.0, 6.042, 12.459, 19.0); if ($r.problems.Count -ne 0 -or $r.record.attempts -ne 1 -or $r.record.ahead -ne $false -or $r.record.offset -ne 0) { "got $($r.record | ConvertTo-Json -Compress)" } } },
        @{ name = 'restore run: no key frame within the tolerance stops with a problem'; expect = 0; run = { $r = & $restoreRun 12.459 39.7 @(0.0, 6.042, 30.0); if ($r.problems.Count -ne 1 -or $r.record.attempts -ne 3 -or -not $r.problems[0].Contains('at 6.04 s after 3 seeks')) { "got $($r.record | ConvertTo-Json -Compress), problems [$($r.problems -join '; ')]" } } },
        @{ name = 'restore run: a failed seek is one attempt and a problem'; expect = 0; run = { $r = & $restoreRun 12.459 39.7 @(0.0) $true; if ($r.problems.Count -ne 1 -or $r.record.attempts -ne 1 -or $r.record.sought -ne $false -or -not $r.problems[0].Contains('the seek failed with no position read')) { "got $($r.record | ConvertTo-Json -Compress), problems [$($r.problems -join '; ')]" } } },
        @{ name = 'restore next: ahead onto the same key frame seeks to the position'; expect = 0; run = { & $restoreNext 12.459 6.042 2 $true 'seek' } },
        # S2 of the epic-7 acceptance: 1948.32 s landed at 0.41 s, no key frame miss.
        @{ name = 'restore next: far short seeks to the position again'; expect = 0; run = { & $restoreNext 1948.32 0.41 1 $false 'seek' } },
        @{ name = 'restore next: past the position seeks to it again'; expect = 0; run = { & $restoreNext 12.459 19.0 1 $false 'seek' } },
        @{ name = 'restore next: no time seeks again'; expect = 0; run = { & $restoreNext 12.459 $null 1 $false 'seek' } },
        @{ name = 'restore next: the last seek still off stops'; expect = 0; run = { & $restoreNext 12.459 6.042 3 $false 'stop' } },
        @{ name = 'restore next: the last seek within the tolerance is done'; expect = 0; run = { & $restoreNext 12.459 16.0 3 $true 'done' } },
        # Step 9c2 (DW-169): the length of the title on /watch/<card> against step 2.
        @{ name = 'title length: the same title'; expect = 0; run = { $got = Get-TitleLengthMatch -Probed 2149.4 -Chosen 2149; if ($got -cne 'same') { "got $got" } } },
        @{ name = 'title length: exactly the tolerance is the same title'; expect = 0; run = { $got = Get-TitleLengthMatch -Probed 2149.5 -Chosen 2149; if ($got -cne 'same') { "got $got" } } },
        @{ name = 'title length: more than 0.5 s off is another title'; expect = 0; run = { $got = Get-TitleLengthMatch -Probed 2149.6 -Chosen 2149; if ($got -cne 'other') { "got $got" } } },
        @{ name = 'title length: another episode'; expect = 0; run = { $got = Get-TitleLengthMatch -Probed 3169.1 -Chosen 2149; if ($got -cne 'other') { "got $got" } } },
        @{ name = 'title length: no length read is unknown'; expect = 0; run = { $got = Get-TitleLengthMatch -Probed $null -Chosen 2149; if ($got -cne 'unknown') { "got $got" } } },
        @{ name = 'title length: a zero length is unknown'; expect = 0; run = { $got = Get-TitleLengthMatch -Probed 0 -Chosen 2149; if ($got -cne 'unknown') { "got $got" } } },
        @{ name = 'title length: no length from step 2 is unknown'; expect = 0; run = { $got = Get-TitleLengthMatch -Probed 2149 -Chosen $null; if ($got -cne 'unknown') { "got $got" } } },
        @{ name = 'title length: another title is a gap with the card and both lengths'; expect = 0; run = { $got = Get-TitleLengthGap -Probed 3169.123 -Chosen 2149 -Card 3; if (-not ($got.StartsWith('another title than step 2') -and $got.Contains('title 3 of the progress cards') -and $got.Contains('3169.12 s long') -and $got.Contains('2149 s of step 2') -and $got.Contains('DW-183'))) { "got $got" } } },
        @{ name = 'title length: another title with no length read is a gap with no lengths'; expect = 0; run = { $got = Get-TitleLengthGap -Probed $null -Chosen 2149 -Card 3; if ($got -cne 'another title than step 2 (DW-169, DW-183)') { "got $got" } } },
        # DW-183, both ways of step 9c2 as the run scores them: another episode is a gap and no problem; a missed way back on the same title is a problem.
        @{ name = 'browse title (DW-183): another episode is one gap with the lengths, no problem, and no seek'; expect = 0; run = {
            $step = & $with (& $with (& $with (& $with (& $with $goodBrowseTitle 'usable' $false) 'length' (Get-TitleMatch -ProbedId $null -ChosenId $null -Probed 2003.29 -Chosen 2150)) 'openLength' 2003.29) 'chosenLength' 2150) 'card' 2
            $gaps = @(Get-BrowseTitleGaps -Step $step)
            $out = @()
            if ($gaps.Count -ne 1 -or -not ($gaps[0].Contains('title 2 of the progress cards') -and $gaps[0].Contains('2003.29 s long') -and $gaps[0].Contains('2150 s of step 2') -and $gaps[0].Contains('DW-183'))) { $out += "gaps [$($gaps -join '; ')]" }
            if (Test-BrowseTitleSeek -Played $true -Length $step.length) { $out += 'sought' }
            $out } },
        @{ name = 'browse title (DW-183): a missed way back on the same title stays a problem'; expect = 1; run = {
            if ((Get-TitleMatch -ProbedId $null -ChosenId $null -Probed 2150.4 -Chosen 2150) -cne 'same') { return 'not the same title' }
            if (-not (Test-BrowseTitleSeek -Played $true -Length 'same')) { return 'not sought' }
            Get-RestoreProblems -Step (& $with (& $with (& $with $goodRestore 'stage' 'browse title') 'at' 0.41) 'offset' -12.05) } },
        @{ name = 'title length: a chosen length that is not a number is unknown'; expect = 0; run = { foreach ($chosen in @([double]::NaN, [double]::PositiveInfinity)) { $got = Get-TitleLengthMatch -Probed 2149 -Chosen $chosen; if ($got -cne 'unknown') { "got $got for $chosen" } } } },
        @{ name = 'browse title seek: another title is not sought'; expect = 0; run = { if (Test-BrowseTitleSeek -Played $true -Length 'other') { 'sought' } } },
        @{ name = 'browse title seek: the same title is sought'; expect = 0; run = { if (-not (Test-BrowseTitleSeek -Played $true -Length 'same')) { 'not sought' } } },
        @{ name = 'browse title seek: an unknown length is sought as before'; expect = 0; run = { if (-not (Test-BrowseTitleSeek -Played $true -Length 'unknown')) { 'not sought' } } },
        @{ name = 'browse title seek: nothing played is not sought'; expect = 0; run = { if (Test-BrowseTitleSeek -Played $false -Length 'same') { 'sought' } } },
        @{ name = 'browse title: another title is the gap, not no usable start'; expect = 0; run = { $got = @(Get-BrowseTitleGaps -Step (& $with (& $with $goodBrowseTitle 'usable' $false) 'length' 'other')); if ($got.Count -ne 1 -or $got[0] -cne 'another title than step 2 (DW-169, DW-183)') { "got [$($got -join '; ')]" } } },
        @{ name = 'browse title: the same or an unknown title is no length gap'; expect = 0; run = { foreach ($m in @('same', 'unknown')) { $got = @(Get-BrowseTitleGaps -Step (& $with $goodBrowseTitle 'length' $m)); if ($got.Count -ne 0) { "got [$($got -join '; ')] for $m" } } } },
        # Ticket 12.13, criterion 1: episodes 1 to 1.5 s apart, the length of step 2 as step 2 keeps it. Each is another title, a gap with the card and both lengths, and no seek.
        @{ name = 'title (12.13): 2580.6 s in step 2 and 2581.9 s in 9c2 are another title'; expect = 0; run = { $chosen = ConvertTo-TitleLength -Value 2580.6; $got = Get-TitleMatch -ProbedId $null -ChosenId $null -Probed 2581.9 -Chosen $chosen; $gap = Get-TitleLengthGap -Probed 2581.9 -Chosen $chosen -Card 2; if ($got -cne 'other' -or (Test-BrowseTitleSeek -Played $true -Length $got) -or -not ($gap.Contains('title 2 of the progress cards') -and $gap.Contains('2581.9 s long') -and $gap.Contains('2580.6 s of step 2'))) { "got $got, gap $gap" } } },
        @{ name = 'title (12.13): 2149.0 s in step 2 and 2150.0 s in 9c2 are another title'; expect = 0; run = { $chosen = ConvertTo-TitleLength -Value 2149.0; $got = Get-TitleMatch -ProbedId $null -ChosenId $null -Probed 2150.0 -Chosen $chosen; $gap = Get-TitleLengthGap -Probed 2150.0 -Chosen $chosen -Card 2; if ($got -cne 'other' -or (Test-BrowseTitleSeek -Played $true -Length $got) -or -not ($gap.Contains('2150 s long') -and $gap.Contains('2149 s of step 2'))) { "got $got, gap $gap" } } },
        @{ name = 'title (12.13): 2580.4 s in step 2 and 2579.0 s in 9c2 are another title'; expect = 0; run = { $chosen = ConvertTo-TitleLength -Value 2580.4; $got = Get-TitleMatch -ProbedId $null -ChosenId $null -Probed 2579.0 -Chosen $chosen; $gap = Get-TitleLengthGap -Probed 2579.0 -Chosen $chosen -Card 2; if ($got -cne 'other' -or (Test-BrowseTitleSeek -Played $true -Length $got) -or -not ($gap.Contains('2579 s long') -and $gap.Contains('2580.4 s of step 2'))) { "got $got, gap $gap" } } },
        @{ name = 'title (12.13): another episode id with the same length is another title'; expect = 0; run = { $got = Get-TitleMatch -ProbedId '81234568' -ChosenId '81234567' -Probed 2150.0 -Chosen 2150.0; if ($got -cne 'other') { "got $got" } } },
        # Criterion 2: the same title stays the same, and no length on a side with no id stays unknown.
        @{ name = 'title (12.13): the same episode id with lengths 0.3 s apart is the same title'; expect = 0; run = { $got = Get-TitleMatch -ProbedId '81234567' -ChosenId '81234567' -Probed 2150.3 -Chosen 2150.0; if ($got -cne 'same') { "got $got" } } },
        @{ name = 'title (12.13): the same episode id with lengths 2 s apart is another title'; expect = 0; run = { $got = Get-TitleMatch -ProbedId '81234567' -ChosenId '81234567' -Probed 2152.0 -Chosen 2150.0; if ($got -cne 'other') { "got $got" } } },
        @{ name = 'title (12.13): the same episode id with a length missing is the same title'; expect = 0; run = { $got = Get-TitleMatch -ProbedId '81234567' -ChosenId '81234567' -Probed $null -Chosen 2150.0; if ($got -cne 'same') { "got $got" } } },
        @{ name = 'title (12.13): lengths within 0.5 s at full precision are the same title'; expect = 0; run = { foreach ($pair in @(@(2149.416, 2149.416), @(2149.9, 2149.416))) { $got = Get-TitleMatch -ProbedId $null -ChosenId $null -Probed $pair[0] -Chosen (ConvertTo-TitleLength -Value $pair[1]); if ($got -cne 'same' -or -not (Test-BrowseTitleSeek -Played $true -Length $got)) { "got $got for $($pair -join '/')" } } } },
        @{ name = 'title (12.13): no length, 0, NaN or infinity on either side with no id is unknown'; expect = 0; run = { foreach ($bad in @($null, 0, [double]::NaN, [double]::PositiveInfinity)) { foreach ($got in @((Get-TitleMatch -ProbedId $null -ChosenId $null -Probed $bad -Chosen 2149.416), (Get-TitleMatch -ProbedId $null -ChosenId $null -Probed 2149.416 -Chosen (ConvertTo-TitleLength -Value $bad)))) { if ($got -cne 'unknown') { "got $got for $bad" } } } } },
        @{ name = 'title (12.13): one id missing falls back to the length'; expect = 0; run = { $a = Get-TitleMatch -ProbedId '81234568' -ChosenId $null -Probed 2003.29 -Chosen 2150.0; $b = Get-TitleMatch -ProbedId '' -ChosenId '81234567' -Probed 2150.2 -Chosen 2150.0; if ($a -cne 'other' -or $b -cne 'same') { "got $a and $b" } } },
        @{ name = 'title length (12.13): the length keeps its full precision, and no number is none'; expect = 0; run = { $out = @(); foreach ($v in @(2149.416, '2149.416', [decimal]2149.416)) { if ((ConvertTo-TitleLength -Value $v) -ne 2149.416) { $out += "got $(ConvertTo-TitleLength -Value $v) for $v" } }; foreach ($v in @($null, 0, -3, 'abc', [double]::NaN, [double]::NegativeInfinity)) { if ($null -ne (ConvertTo-TitleLength -Value $v)) { $out += "a length for $v" } }; $out } },
        # Criterion 3: another title that played is paused at once and goes back to where it started playing when it moved beyond the tolerance.
        @{ name = 'other title way back (12.13): the three answers'; expect = 0; run = { foreach ($c in @(@(39.54, 39.64, 'kept'), @(39.54, 47.2, 'restore'), @(39.54, 34.0, 'unknown'), @(39.54, 34.6, 'kept'), @($null, 39.64, 'unknown'), @(39.54, $null, 'unknown'), @(0.4, 39.6, 'unknown'), @(0.13, 0.4, 'kept'))) { $got = Get-OtherTitleWayBack -First $c[0] -Now $c[1]; if ($got -cne $c[2]) { "got $got for $($c[0])/$($c[1]), expected $($c[2])" } } } },
        @{ name = 'other title run (12.13): a quick pause is no seek and no problem, and the gap says it stays'; expect = 0; run = { $r = & $otherRun 39.54 39.64; $gap = & $otherGap $r.record; if ($r.problems.Count -ne 0 -or $r.targets.Count -ne 0 -or $r.pauses -lt 1 -or $r.record.wayBack -cne 'kept' -or $r.record.first -ne 39.54 -or $r.record.now -ne 39.64 -or $null -ne $r.record.restore -or -not $gap.Contains('it played from 39.54 s to 39.64 s and stays there') -or -not $gap.Contains('2003.29 s long')) { "got $($r.record | ConvertTo-Json -Compress -Depth 5), targets [$($r.targets -join ',')], problems [$($r.problems -join '; ')], gap $gap" } } },
        @{ name = 'other title run (12.13): a long play goes back to its first position with its own length'; expect = 0; run = { $r = & $otherRun 39.54 47.2 @(0.0, 36.0, 39.5, 44.0); $rest = $r.record.restore; $gap = & $otherGap $r.record; if ($r.problems.Count -ne 0 -or $r.record.wayBack -cne 'restore' -or $r.pauses -lt 1 -or $r.targets.Count -lt 1 -or $r.targets[0] -ne 39.54 -or $null -eq $rest -or $rest.stage -cne 'browse title, another title' -or $rest.duration -ne 2003.29 -or $rest.card -ne 2 -or $rest.start -ne 39.54 -or [math]::Abs([double]$rest.at - 39.54) -gt 5 -or -not $gap.Contains("its position went back to $($rest.at) s")) { "got $($r.record | ConvertTo-Json -Compress -Depth 5), targets [$($r.targets -join ',')], problems [$($r.problems -join '; ')], gap $gap" } } },
        @{ name = 'other title run (12.13): a missed way back is the restore problem, and the gap points to it'; expect = 0; run = { $r = & $otherRun 39.54 47.2 @(0.41); $gap = & $otherGap $r.record; if ($r.problems.Count -ne 1 -or -not ($r.problems[0].Contains('restore (browse title, another title)') -and $r.problems[0].Contains('2003.29 s long') -and $r.problems[0].Contains('at 0.41 s after 3 seeks')) -or -not $gap.Contains('its way back missed, see the restore problem')) { "got $($r.record | ConvertTo-Json -Compress -Depth 5), problems [$($r.problems -join '; ')], gap $gap" } } },
        @{ name = 'other title run (12.13): played with no first position is no seek and a problem'; expect = 0; run = { $r = & $otherRun $null 39.64; $gap = & $otherGap $r.record; if ($r.targets.Count -ne 0 -or $r.pauses -lt 1 -or $r.record.wayBack -cne 'unknown' -or $r.problems.Count -ne 1 -or -not ($r.problems[0].Contains('title 2 of the progress cards') -and $r.problems[0].Contains('with no position it can go back to (first not read, after the pause 39.64 s)') -and $r.problems[0].Contains('needs checking')) -or -not $gap.Contains('it played with no position to go back to, see the problem')) { "got $($r.record | ConvertTo-Json -Compress -Depth 5), targets [$($r.targets -join ',')], problems [$($r.problems -join '; ')], gap $gap" } } },
        @{ name = 'other title run (12.13): no position after the pause is no seek and a problem'; expect = 0; run = { $r = & $otherRun 39.54 39.64 @(0.0) $true; if ($r.targets.Count -ne 0 -or $r.record.wayBack -cne 'unknown' -or $r.problems.Count -ne 1 -or -not $r.problems[0].Contains('(first 39.54 s, after the pause not read)')) { "got $($r.record | ConvertTo-Json -Compress -Depth 5), problems [$($r.problems -join '; ')]" } } },
        @{ name = 'other title run (12.13): a first position near 0 with a long play is no seek and a problem'; expect = 0; run = { $r = & $otherRun 0.4 39.6 @(0.0, 39.5); if ($r.targets.Count -ne 0 -or $r.record.wayBack -cne 'unknown' -or $r.problems.Count -ne 1 -or -not $r.problems[0].Contains('with no position it can go back to (first 0.4 s, after the pause 39.6 s)')) { "got $($r.record | ConvertTo-Json -Compress -Depth 5), targets [$($r.targets -join ',')], problems [$($r.problems -join '; ')]" } } },
        @{ name = 'other title run (12.13): a first position near 0 within the tolerance is kept'; expect = 0; run = { $r = & $otherRun 0.13 0.4; if ($r.targets.Count -ne 0 -or $r.record.wayBack -cne 'kept' -or $r.problems.Count -ne 0) { "got $($r.record | ConvertTo-Json -Compress -Depth 5), problems [$($r.problems -join '; ')]" } } },
        @{ name = 'other title run (12.13): the way back never seeks to the position of step 2'; expect = 0; run = { $r = & $otherRun 39.54 47.2 @(0.0, 39.5, 1948.0) $false 1948.32; if ($r.record.wayBack -cne 'restore' -or $r.targets.Count -lt 1 -or @($r.targets | Where-Object { [math]::Abs($_ - 1948.32) -lt 0.01 }).Count -ne 0 -or $r.record.restore.start -ne 39.54) { "got $($r.record | ConvertTo-Json -Compress -Depth 5), targets [$($r.targets -join ',')]" } } },
        @{ name = 'other title start (12.13): the first sample that played'; expect = 0; run = { $got = Get-OtherTitleStart -FirstPlaying ([pscustomobject]@{ t = 39.54 }) -OpenProbe ([pscustomobject]@{ t = 40.1; onWatch = $true; paused = $false }); if ($got -ne 39.54) { "got $got" } } },
        @{ name = 'other title start (12.13): no sample, the open probe playing on /watch'; expect = 0; run = { $got = Get-OtherTitleStart -FirstPlaying $null -OpenProbe ([pscustomobject]@{ t = 40.1; onWatch = $true; paused = $false }); if ($got -ne 40.1) { "got $got" } } },
        @{ name = 'other title start (12.13): no sample and a paused or off-/watch probe is none'; expect = 0; run = { foreach ($p in @([pscustomobject]@{ t = 40.1; onWatch = $true; paused = $true }, [pscustomobject]@{ t = 40.1; onWatch = $false; paused = $false }, $null)) { $got = Get-OtherTitleStart -FirstPlaying $null -OpenProbe $p; if ($null -ne $got) { "got $got for $($p | ConvertTo-Json -Compress)" } } } },
        # Review of 12.13: `finally` gets another title only once its way back decides `restore`, and then only its first position and its own length.
        @{ name = 'other title run (12.13, review): finally gets no fallback while the way back decides, nor for kept or unknown'; expect = 0; run = {
            $out = @()
            foreach ($c in @(@(39.54, 39.64), @(0.4, 39.6), @(39.54, 34.0), @($null, 39.64), @(0.13, 0.4))) {
                $r = & $otherRun $c[0] $c[1] @(0.0, 39.5)
                if ($r.targets.Count -ne 0 -or @($r.atPauses | Where-Object { $null -ne $_.position -or $_.other }).Count -ne 0 -or $null -ne $r.after.position -or $r.after.other) { $out += "fallback for $($c[0])/$($c[1]): pauses $($r.atPauses | ConvertTo-Json -Compress), after $($r.after | ConvertTo-Json -Compress)" }
            }
            $out } },
        @{ name = 'other title run (12.13, review): finally falls back to the first position with its own length only during the seeks of restore'; expect = 0; run = {
            $r = & $otherRun 39.54 47.2 @(0.0, 36.0, 39.5, 44.0)
            $before = @($r.atPauses)[0]
            if ($r.record.wayBack -cne 'restore' -or $null -ne $before.position -or $before.other -or $r.atSeeks.Count -lt 1 -or @($r.atSeeks | Where-Object { $_.position -ne 39.54 -or $_.length -ne 2003.29 -or $_.other -ne $true }).Count -ne 0) { "got pauses $($r.atPauses | ConvertTo-Json -Compress), seeks $($r.atSeeks | ConvertTo-Json -Compress)" } } },
        @{ name = 'other title run (12.13, review): back from the first position beyond the tolerance is no seek and a problem'; expect = 0; run = { $r = & $otherRun 39.54 34.0 @(0.0, 39.5); if ($r.targets.Count -ne 0 -or $r.record.wayBack -cne 'unknown' -or $r.problems.Count -ne 1 -or -not $r.problems[0].Contains('(first 39.54 s, after the pause 34 s)')) { "got $($r.record | ConvertTo-Json -Compress -Depth 5), targets [$($r.targets -join ',')], problems [$($r.problems -join '; ')]" } } },
        @{ name = 'other title run (12.13, review): with no length the problems say of unknown length'; expect = 0; run = {
            $out = @()
            $r = & $otherRun $null 39.64 @(0.0) $false $null $null
            if ($r.problems.Count -ne 1 -or -not $r.problems[0].Contains('played another title, of unknown length, with no position')) { $out += "way back problems [$($r.problems -join '; ')]" }
            $restore = @(Get-RestoreProblems -Step (& $with (& $with (& $with $goodRestore 'stage' 'finally, another title') 'duration' $null) 'sought' $false))
            if ($restore.Count -ne 1 -or -not $restore[0].Contains('title 3 of the progress cards of step 2, of unknown length: the seek failed')) { $out += "restore problems [$($restore -join '; ')]" }
            $out } },
        @{ name = 'open title length (12.13, review): the probe on /watch, else the first sample that played'; expect = 0; run = {
            $first = [pscustomobject]@{ t = 39.54; d = 2003.29 }
            $out = @()
            foreach ($c in @(
                    @([pscustomobject]@{ onWatch = $true; view = $true; d = 2003.4 }, $first, 2003.4),
                    @($null, $first, 2003.29),
                    @([pscustomobject]@{ onWatch = $true; view = $true; d = $null }, $first, 2003.29),
                    @([pscustomobject]@{ onWatch = $true; view = $false; d = 31.0 }, $first, 2003.29),
                    @([pscustomobject]@{ onWatch = $false; view = $true; d = 31.0 }, $first, 2003.29),
                    @([pscustomobject]@{ onWatch = $true; view = $true; d = 2003.4 }, $null, 2003.4),
                    @($null, $null, $null))) {
                $got = Get-OpenTitleLength -OpenProbe $c[0] -FirstPlaying $c[1]
                if ($got -ne $c[2] -or ($null -eq $c[2]) -ne ($null -eq $got)) { $out += "got $got for $($c[0] | ConvertTo-Json -Compress), expected $($c[2])" }
            }
            # The DW-169 harm: a failed probe after the waits leaves no ids and still no seek of another title to the position of step 2.
            $match = Get-TitleMatch -ProbedId $null -ChosenId $null -Probed (Get-OpenTitleLength -OpenProbe $null -FirstPlaying $first) -Chosen 2150
            if ($match -cne 'other' -or (Test-BrowseTitleSeek -Played $true -Length $match)) { $out += "a failed probe gives $match" }
            $out } },
        @{ name = 'first playing sample (DW-214): the first that plays is kept, a later one or a probe that does not play changes nothing'; expect = 0; run = {
            $playing = { param($T) [pscustomobject]@{ onWatch = $true; view = $true; readyState = 4; paused = $false; d = 2003.29; t = $T } }
            $out = @()
            $first = & $playing 39.54
            $got = Update-FirstPlaying -Kept $null -Probe $first
            if ($got -ne $first) { $out += 'the first playing sample was not kept' }
            $got = Update-FirstPlaying -Kept $first -Probe (& $playing 41.0)
            if ($got -ne $first -or $got.t -ne 39.54) { $out += 'a later playing sample replaced the first' }
            # t = 0 is a sample like any other: it stays, and a later one does not replace it.
            $zero = & $playing 0
            $got = Update-FirstPlaying -Kept $null -Probe $zero
            if ($got -ne $zero) { $out += 't = 0 was not kept' }
            $got = Update-FirstPlaying -Kept $zero -Probe (& $playing 12.0)
            if ($got -ne $zero -or $got.t -ne 0) { $out += 'a later sample replaced t = 0' }
            foreach ($c in @(
                    @{ name = 'paused'; probe = [pscustomobject]@{ onWatch = $true; view = $true; readyState = 4; paused = $true; d = 2003.29; t = 40.0 } },
                    @{ name = 'not on watch'; probe = [pscustomobject]@{ onWatch = $false; view = $true; readyState = 4; paused = $false; d = 2003.29; t = 40.0 } },
                    @{ name = 'no view'; probe = [pscustomobject]@{ onWatch = $true; view = $false; readyState = 4; paused = $false; d = 2003.29; t = 40.0 } },
                    @{ name = 'readyState 2'; probe = [pscustomobject]@{ onWatch = $true; view = $true; readyState = 2; paused = $false; d = 2003.29; t = 40.0 } },
                    @{ name = 'no length'; probe = [pscustomobject]@{ onWatch = $true; view = $true; readyState = 4; paused = $false; d = $null; t = 40.0 } },
                    @{ name = 'no probe'; probe = $null })) {
                if (Test-PlayingProbe -Probe $c.probe) { $out += "$($c.name) counts as playing" }
                $got = Update-FirstPlaying -Kept $null -Probe $c.probe
                if ($null -ne $got) { $out += "$($c.name) was kept" }
                $got = Update-FirstPlaying -Kept $first -Probe $c.probe
                if ($got -ne $first) { $out += "$($c.name) changed the kept sample" }
            }
            if (-not (Test-PlayingProbe -Probe $first)) { $out += 'a playing probe does not count as playing' }
            $out } },
        @{ name = 'title id (12.13, review): the watch session rule of ticket 12.4, run under node'; expect = 0; run = {
            # Report prints a detail only on FAIL, so the reason goes out as an info line (as in check-checks-module.ps1); no node is not a problem.
            if (-not $hasNode) { Write-Host 'info: title id not applicable: node is not available'; return }
            $out = @()
            foreach ($c in @(
                    @{ name = 'a number'; sessions = @(@{ id = 'watch-1'; movie = 81234567 }); expect = '81234567' },
                    @{ name = 'text, beside a preview session'; sessions = @(@{ id = 'motion-x'; movie = 999 }, @{ id = 'watch-1'; movie = '81234567' }); expect = '81234567' },
                    @{ name = 'only a preview session'; sessions = @(@{ id = 'motion-x'; movie = 999 }); expect = $null },
                    @{ name = 'two watch sessions, one title'; sessions = @(@{ id = 'watch-1'; movie = 81234567 }, @{ id = 'watch-2'; movie = '81234567' }); expect = '81234567' },
                    @{ name = 'two watch sessions, two titles'; sessions = @(@{ id = 'watch-1'; movie = 81234567 }, @{ id = 'watch-2'; movie = 81234568 }); expect = $null },
                    @{ name = 'a blank id and a session with no getMovieId'; sessions = @(@{ id = 'watch-1'; movie = ' ' }, @{ id = 'watch-2'; movie = $null }); expect = $null },
                    @{ name = 'getMovieId throws'; sessions = @(@{ id = 'watch-1'; movie = 81234567 }); throws = $true; expect = $null },
                    @{ name = 'no player API'; sessions = @(); noApi = $true; expect = $null })) {
                $got = & $titleIdRun $c.sessions ([bool]$c.throws) ([bool]$c.noApi)
                if ($got -cne $c.expect -or ($null -eq $c.expect) -ne ($null -eq $got)) { $out += "$($c.name): got $got, expected $($c.expect)" }
            }
            $out } },
        @{ name = 'browse title (12.13): the gap of another title names its way back, and only one gap'; expect = 0; run = { $r = & $otherRun 39.54 39.64; $step = & $with (& $with (& $with (& $with (& $with (& $with $goodBrowseTitle 'usable' $false) 'length' 'other') 'openLength' 2003.29) 'chosenLength' 2150) 'card' 2) 'other' $r.record; $gaps = @(Get-BrowseTitleGaps -Step $step); if ($gaps.Count -ne 1 -or -not ($gaps[0].Contains('2003.29 s long against the 2150 s of step 2') -and $gaps[0].Contains('it played from 39.54 s to 39.64 s and stays there') -and $gaps[0].EndsWith('(DW-169, DW-183)'))) { "gaps [$($gaps -join '; ')]" } } },
        @{ name = 'browse title (12.13): another title by its id with no length still names its way back'; expect = 0; run = { $r = & $otherRun 39.54 39.64; $got = Get-TitleLengthGap -Probed $null -Chosen 2150 -Card 2 -WayBack $r.record; if ($got -cne 'another title than step 2: it played from 39.54 s to 39.64 s and stays there (DW-169, DW-183)') { "got $got" } } },
        @{ name = 'close passes'; expect = 0; run = { Get-CloseProblems -Step $goodClose -Kind 'watch' } },
        @{ name = 'close: stopped from another state'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodClose 'state' 'foreground>stopping') -Kind 'watch' } },
        @{ name = 'close: the deadline closed it'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodClose 'outcome' 'timeout') -Kind 'watch' } },
        @{ name = 'close: not delivered'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodClose 'deliveredAt' ([int]-1)) -Kind 'watch' } },
        @{ name = 'close: no new document'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodClose 'helloAt' ([int]-1)) -Kind 'watch' } },
        @{ name = 'close: the old document answered'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodClose 'readyAt' 2) -Kind 'watch' } },
        @{ name = 'close: answered before the screen'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodClose 'screenAt' 8) -Kind 'watch' } },
        @{ name = 'close: stopped before the result'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodClose 'stoppedAt' 5) -Kind 'watch' } },
        @{ name = 'close: never stopped'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodClose 'stoppedAt' ([int]-1)) -Kind 'watch' } },
        @{ name = 'close: just under the deadline'; expect = 0; run = { Get-CloseProblems -Step (& $with $goodClose 'closeMs' 2999) -Kind 'watch' } },
        @{ name = 'close: at the deadline'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodClose 'closeMs' 3000) -Kind 'watch' } },
        @{ name = 'close: no time read'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodClose 'closeMs' ([int]-1)) -Kind 'watch' } },
        @{ name = 'close: the key missed the wait'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodClose 'keyInWait' $false) -Kind 'watch' } },
        @{ name = 'close: the shell not on top'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodClose 'shellOnTop' $false) -Kind 'watch' } },
        @{ name = 'close: not at /browse'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodClose 'onBrowse' $false) -Kind 'watch' } },
        @{ name = 'close: processes left'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodClose 'gone' $false) -Kind 'watch' } },
        @{ name = 'close restart passes'; expect = 0; run = { Get-CloseProblems -Step $goodRestart -Kind 'restart' } },
        @{ name = 'close restart: no answer'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodRestart 'readyAt' ([int]-1)) -Kind 'restart' } },
        @{ name = 'close restart: a new document'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodRestart 'hellos' 1) -Kind 'restart' } },
        @{ name = 'close restart: did not come back'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodRestart 'changes' 'background>stopping stopping>notRunning') -Kind 'restart' } },
        @{ name = 'close restart: the deadline'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodRestart 'outcome' 'timeout') -Kind 'restart' } },
        @{ name = 'close hung passes'; expect = 0; run = { Get-CloseProblems -Step $goodHungClose -Kind 'hung' } },
        @{ name = 'close hung: the page answered'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodHungClose 'outcome' 'ready') -Kind 'hung' } },
        @{ name = 'close hung: the low end of the margin'; expect = 0; run = { Get-CloseProblems -Step (& $with $goodHungClose 'closeMs' 2000) -Kind 'hung' } },
        @{ name = 'close hung: too early'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodHungClose 'closeMs' 1999) -Kind 'hung' } },
        @{ name = 'close hung: the high end of the margin'; expect = 0; run = { Get-CloseProblems -Step (& $with $goodHungClose 'closeMs' 4000) -Kind 'hung' } },
        @{ name = 'close hung: too late'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodHungClose 'closeMs' 4001) -Kind 'hung' } },
        @{ name = 'close hung: no entry'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodHungClose 'closeMs' ([int]-1)) -Kind 'hung' } },
        @{ name = 'close hung: processes left'; expect = 1; run = { Get-CloseProblems -Step (& $with $goodHungClose 'gone' $false) -Kind 'hung' } },
        @{ name = 'shell tile, home passes'; expect = 0; run = { Get-ShellTileProblems -Step $goodTileHome -Kind 'home' } },
        @{ name = 'shell tile, home: no title after a fact with one'; expect = 1; run = { Get-ShellTileProblems -Step (& $with (& $with $goodTileHome 'titled' $false) 'untitled' $true) -Kind 'home' } },
        @{ name = 'shell tile, home: no title known before Home'; expect = 0; run = { Get-ShellTileProblems -Step (& $with (& $with $goodTileHome 'titled' $false) 'titleBefore' $false) -Kind 'home' } },
        @{ name = 'shell tile, home: the Shell did not answer'; expect = 0; run = { $got = @(Get-ShellTileProblems -Step (& $with $goodTileHome 'read' $false) -Kind 'home'); if ($got.Count -ne 1 -or -not $got[0].Contains('did not answer on port')) { "got [$($got -join '; ')]" } } },
        @{ name = 'shell tile, home: the tile not found'; expect = 1; run = { Get-ShellTileProblems -Step (& $with $goodTileHome 'found' $false) -Kind 'home' } },
        @{ name = 'shell tile, home: not the Background line'; expect = 1; run = { Get-ShellTileProblems -Step (& $with $goodTileHome 'background' $false) -Kind 'home' } },
        @{ name = 'shell tile, browse passes'; expect = 0; run = { Get-ShellTileProblems -Step $goodTileBrowse -Kind 'browse' } },
        @{ name = 'shell tile, browse: a title after the way out of /watch'; expect = 1; run = { Get-ShellTileProblems -Step (& $with (& $with $goodTileBrowse 'titled' $true) 'untitled' $false) -Kind 'browse' } },
        @{ name = 'shell tile, browse: the tile not found'; expect = 1; run = { Get-ShellTileProblems -Step (& $with $goodTileBrowse 'found' $false) -Kind 'browse' } },
        @{ name = 'shell tile, browse: not the Background line'; expect = 1; run = { Get-ShellTileProblems -Step (& $with (& $with $goodTileBrowse 'background' $false) 'untitled' $false) -Kind 'browse' } },
        @{ name = 'shell tile, browse: another line with no title'; expect = 1; run = { Get-ShellTileProblems -Step (& $with $goodTileBrowse 'untitled' $false) -Kind 'browse' } },
        @{ name = 'browse title: no gaps'; expect = 0; run = { Get-BrowseTitleGaps -Step $goodBrowseTitle } },
        @{ name = 'browse title: through location.assign'; expect = 1; run = { Get-BrowseTitleGaps -Step (& $with $goodBrowseTitle 'spa' $false) } },
        @{ name = 'browse title: no usable start'; expect = 1; run = { Get-BrowseTitleGaps -Step (& $with $goodBrowseTitle 'usable' $false) } },
        @{ name = 'browse title: no title before Home'; expect = 1; run = { Get-BrowseTitleGaps -Step (& $with $goodBrowseTitle 'titleBefore' $false) } },
        @{ name = 'browse title: Back did not reach /browse'; expect = 1; run = { Get-BrowseTitleGaps -Step (& $with $goodBrowseTitle 'onBrowse' $false) } },
        @{ name = 'browse title: no preview'; expect = 1; run = { Get-BrowseTitleGaps -Step (& $with $goodBrowseTitle 'preview' $false) } },
        @{ name = 'browse title: a new document'; expect = 1; run = { Get-BrowseTitleGaps -Step (& $with $goodBrowseTitle 'sameDocument' $false) } },
        @{ name = 'browse title: no usable start ends the list'; expect = 0; run = { $got = @(Get-BrowseTitleGaps -Step @{ spa = $true; usable = $false; titleBefore = $false; onBrowse = $false; preview = $false; sameDocument = $false }); if ($got.Count -ne 1 -or $got[0] -cne 'no usable start') { "got [$($got -join '; ')]" } } },
        @{ name = 'browse title: Back that missed /browse ends the list'; expect = 0; run = { $got = @(Get-BrowseTitleGaps -Step (& $with (& $with $goodBrowseTitle 'onBrowse' $false) 'preview' $false)); if ($got.Count -ne 1 -or $got[0] -cne 'Back did not reach /browse') { "got [$($got -join '; ')]" } } },
        @{ name = 'log passes'; expect = 0; run = { Get-LogProblems -Entries $goodLog -HungRan $true } },
        @{ name = 'log: the close timeout of the hung step'; expect = 0; run = { Get-LogProblems -Entries ($goodLog + @(@{ level = 'warn'; msg = 'closeResolved'; outcome = 'timeout' })) -HungRan $true -CloseTimeouts 1 } },
        @{ name = 'log: a close timeout outside that step'; expect = 1; run = { Get-LogProblems -Entries ($goodLog + @(@{ level = 'warn'; msg = 'closeResolved'; outcome = 'timeout' })) -HungRan $true } },
        @{ name = 'log: no close timeout from that step'; expect = 1; run = { Get-LogProblems -Entries $goodLog -HungRan $true -CloseTimeouts 1 } },
        @{ name = 'log: a dropped close'; expect = 1; run = { Get-LogProblems -Entries ($goodLog + @(@{ level = 'warn'; msg = 'closeResolved'; outcome = 'dropped' })) -HungRan $true } },
        @{ name = 'log: the late drop of the hung step'; expect = 0; run = { Get-LogProblems -Entries ($goodLog + @(@{ level = 'warn'; msg = 'closeResolved'; outcome = 'timeout' }, @{ level = 'warn'; msg = 'pagePrepareCloseDropped'; reason = 'sendFailed' })) -HungRan $true -CloseTimeouts 1 } },
        @{ name = 'log: a late drop with no hung step'; expect = 1; run = { Get-LogProblems -Entries ($goodLog + @(@{ level = 'warn'; msg = 'pagePrepareCloseDropped'; reason = 'sendFailed' })) -HungRan $true } },
        @{ name = 'log: another drop reason'; expect = 1; run = { Get-LogProblems -Entries ($goodLog + @(@{ level = 'warn'; msg = 'closeResolved'; outcome = 'timeout' }, @{ level = 'warn'; msg = 'pagePrepareCloseDropped'; reason = 'noRuntime' })) -HungRan $true -CloseTimeouts 1 } },
        @{ name = 'log: no timeout when the hung page ran'; expect = 1; run = { Get-LogProblems -Entries @($goodLog[0]) -HungRan $true } },
        @{ name = 'log: a timeout when it did not'; expect = 1; run = { Get-LogProblems -Entries $goodLog -HungRan $false } },
        @{ name = 'log: another warning'; expect = 1; run = { Get-LogProblems -Entries ($goodLog + @(@{ level = 'warn'; msg = 'pagePauseDropped' })) -HungRan $true } },
        @{ name = 'log: a key through the host'; expect = 1; run = { Get-LogProblems -Entries ($goodLog + @(@{ level = 'info'; msg = 'trustedKeyDispatched' })) -HungRan $true } },
        @{ name = 'log: the key of the toggle'; expect = 0; run = { Get-LogProblems -Entries ($goodLog + @(@{ level = 'info'; msg = 'trustedKeyDispatched' })) -HungRan $true -Keys 1 } },
        @{ name = 'log: no key when the toggle ran'; expect = 1; run = { Get-LogProblems -Entries $goodLog -HungRan $true -Keys 1 } },
        @{ name = 'log: the timeout of a return that missed the wait'; expect = 0; run = { Get-LogProblems -Entries ($goodLog + @(@{ level = 'warn'; msg = 'pauseResolved'; outcome = 'timeout' })) -HungRan $true -ExtraTimeouts 1 } },
        @{ name = 'titles: only in pagePlayback'; expect = 0; run = { Get-TitleLeakProblems -Entries @($factLog + @(@{ msg = 'pagePlaybackHandled'; data = @{ appId = 'a'; state = 'playing' } }, @{ msg = 'start' })) } },
        @{ name = 'titles: a fact with no title'; expect = 0; run = { Get-TitleLeakProblems -Entries @(@{ msg = 'pagePlayback'; data = @{ title = $null } }, @{ msg = 'pagePlaybackHandled'; data = @{ state = 'playing' } }) } },
        @{ name = 'titles: in another entry'; expect = 1; run = { Get-TitleLeakProblems -Entries @($factLog + @(@{ msg = 'pagePlaybackHandled'; data = @{ state = 'Secret Show' } })) } },
        @{ name = 'titles: inside a longer value'; expect = 1; run = { Get-TitleLeakProblems -Entries @($factLog + @(@{ msg = 'snapshotPublished'; data = @{ note = 'W tle: Secret Show, x' } })) } },
        @{ name = 'titles: deep in parsed JSON'; expect = 1; run = { Get-TitleLeakProblems -Entries @($factLog + @(@{ msg = 'snapshotPublished'; data = ('{"apps":[{"contentTitle":"Secret Show"}]}' | ConvertFrom-Json) })) } },
        @{ name = 'titles: a problem never prints the title'; expect = 0; run = { @(Get-TitleLeakProblems -Entries @($factLog + @(@{ msg = 'pagePlaybackHandled'; data = @{ state = 'Secret Show' } }))) | Where-Object { $_.Contains('Secret') } } },
        @{ name = 'close move (DW-230): the phases in ms from the delivery'; expect = 0; run = { $m = Get-CloseMove -Entries $closeLog -Document $closeDoc; $want = @{ navStartMs = 500; firstByteMs = 1400; interactiveMs = 1700; memberMs = 1800; failedMs = 300; seenMs = 1700; helloMs = 1300; readyMs = 1800; resolvedMs = 1900 }; foreach ($k in $want.Keys) { if ($m[$k] -ne $want[$k]) { "$k got $($m[$k]), expected $($want[$k])" } } } },
        @{ name = 'close move (DW-230): no delivery gives no phase'; expect = 0; run = { $m = Get-CloseMove -Entries @($closeLog | Where-Object { $_.msg -cne 'pagePrepareCloseDelivered' }) -Document $closeDoc; foreach ($k in @($m.Keys)) { if ($null -ne $m[$k]) { "$k got $($m[$k])" } } } },
        @{ name = 'close move (DW-230): no document read keeps the log phases and leaves the page phases empty'; expect = 0; run = { $m = Get-CloseMove -Entries $closeLog -Document $null; if ($m.helloMs -ne 1300 -or $m.readyMs -ne 1800 -or $m.resolvedMs -ne 1900) { "log phases $($m | ConvertTo-Json -Compress)" }; foreach ($k in 'navStartMs', 'firstByteMs', 'interactiveMs', 'memberMs', 'failedMs', 'seenMs') { if ($null -ne $m[$k]) { "$k got $($m[$k])" } } } },
        @{ name = 'close move (DW-230): a phase that has not come is empty, not 0'; expect = 0; run = { $d = [pscustomobject]@{ onBrowse = $true; failedAt = $null; seenAt = $closeZero.AddMilliseconds(900); memberAt = $null; origin = (($closeZero.UtcTicks - 621355968000000000) / 10000.0) + 200; responseStart = 0; domInteractive = 0 }; $m = Get-CloseMove -Entries $closeLog -Document $d; if ($m.navStartMs -ne 200 -or $null -ne $m.firstByteMs -or $null -ne $m.interactiveMs -or $null -ne $m.memberMs -or $null -ne $m.failedMs -or $m.seenMs -ne 900) { "got $($m | ConvertTo-Json -Compress)" } } },
        @{ name = 'close move (DW-230): a record holds numbers only'; expect = 0; run = { $m = Get-CloseMove -Entries $closeLog -Document $closeDoc; foreach ($k in @($m.Keys)) { if ($null -ne $m[$k] -and $m[$k] -isnot [long]) { "$k is $($m[$k].GetType().Name)" } } } },
        @{ name = 'close cause (DW-230): closeReady before the deadline is ready'; expect = 0; run = { & $causeIs (& $with $moveGood 'readyMs' 2999) 'ready' } },
        @{ name = 'close cause (DW-230): ready wins over a late phase'; expect = 0; run = { & $causeIs (& $with (& $with $moveGood 'readyMs' 1800) 'firstByteMs' 3500) 'ready' } },
        @{ name = 'close cause (DW-230): closeReady at the deadline is no ready'; expect = 0; run = { & $causeIs (& $with $moveGood 'readyMs' 3000) 'page' } },
        @{ name = 'close cause (DW-230): no closeReady and a late first byte is the server'; expect = 0; run = { & $causeIs (& $with (& $with $moveGood 'readyMs' $null) 'firstByteMs' 3000) 'server' } },
        @{ name = 'close cause (DW-230): no closeReady and a late interactive is the server'; expect = 0; run = { & $causeIs (& $with (& $with $moveGood 'readyMs' $null) 'interactiveMs' 3200) 'server' } },
        @{ name = 'close cause (DW-230): no nav-home is the render of Netflix'; expect = 0; run = { & $causeIs (& $with (& $with $moveGood 'readyMs' $null) 'memberMs' $null) 'render' } },
        @{ name = 'close cause (DW-230): nav-home too late to answer is the render of Netflix'; expect = 0; run = { & $causeIs (& $with (& $with $moveGood 'readyMs' $null) 'memberMs' 2500) 'render' } },
        @{ name = 'close cause (DW-230): nav-home with time to answer and no closeReady is the page'; expect = 0; run = { & $causeIs (& $with (& $with $moveGood 'readyMs' $null) 'memberMs' 2499) 'page' } },
        @{ name = 'close cause (DW-230): no read of the new document is unknown'; expect = 0; run = { & $causeIs (& $with (& $with $moveGood 'readyMs' $null) 'seenMs' $null) 'unknown' } },
        @{ name = 'close cause (DW-230): a red step names its cause and its phases'; expect = 0; run = { $step = & $with (& $with $goodClose 'cause' 'server') 'move' (& $with (& $with $moveGood 'readyMs' $null) 'firstByteMs' 3200); $got = @(Get-CloseProblems -Step $step -Kind 'watch') | Where-Object { $_ -like 'close, watch: cause server *' }; if (@($got).Count -ne 1 -or -not $got.Contains('(first byte 3200 ms, interactive 1700 ms, nav-home 1900 ms, hello 2000 ms after the delivery, deadline 3000 ms)')) { "got [$($got -join '; ')]" } } },
        @{ name = 'close cause (DW-230): a phase that has not come reads none'; expect = 0; run = { $step = & $with (& $with $goodClose 'cause' 'render') 'move' (& $with (& $with $moveGood 'readyMs' $null) 'memberMs' $null); $got = @(Get-CloseProblems -Step $step -Kind 'watch') | Where-Object { $_ -like 'close, watch: cause render *' }; if (@($got).Count -ne 1 -or -not $got.Contains('nav-home none,')) { "got [$($got -join '; ')]" } } },
        @{ name = 'close cause (DW-230): unknown says no document was read'; expect = 0; run = { $step = & $with (& $with $goodClose 'cause' 'unknown') 'move' $moveGood; $got = @(Get-CloseProblems -Step $step -Kind 'watch') | Where-Object { $_ -like 'close, watch: cause unknown*' }; if (@($got).Count -ne 1 -or $got -cne 'close, watch: cause unknown (no new document read before the stop)') { "got [$($got -join '; ')]" } } },
        @{ name = 'close cause (DW-230): a ready step has no cause line'; expect = 0; run = { Get-CloseProblems -Step (& $with (& $with $goodClose 'cause' 'ready') 'move' $moveGood) -Kind 'watch' } },
        @{ name = 'restore landing (DW-211): a time that moved and stood is moved'; expect = 0; run = { & $landedIs 6.042 39.7 6.042 12.459 $null 0 'moved' } },
        @{ name = 'restore landing (DW-211): a time that reached the tolerance while it moves is moved'; expect = 0; run = { & $landedIs 12.0 39.7 39.7 12.459 $null 0 'moved' } },
        @{ name = 'restore landing (DW-211): a time that moved but did not stand yet is no landing'; expect = 0; run = { & $landedIs 6.042 39.7 39.7 12.459 $null 0 '' } },
        @{ name = 'restore landing (DW-211): the first seek never gets sameFrame, however long the time stands'; expect = 0; run = { & $landedIs 6.042 6.042 6.042 12.459 $null 60000 '' } },
        @{ name = 'restore landing (DW-211): the time from before the first seek is no landing within the tolerance either (DW-165)'; expect = 0; run = { & $landedIs 12.0 12.0 12.0 12.459 $null 0 '' } },
        @{ name = 'restore landing (DW-211): a repeat seek that stands on the landing before it for the time is sameFrame'; expect = 0; run = { & $landedIs 6.042 6.042 6.042 12.459 6.042 3000 'sameFrame' } },
        @{ name = 'restore landing (DW-211): just under the time is no sameFrame yet'; expect = 0; run = { & $landedIs 6.042 6.042 6.042 12.459 6.042 2999 '' } },
        @{ name = 'restore landing (DW-211): a time off the landing before is no sameFrame'; expect = 0; run = { & $landedIs 6.2 6.042 6.1 12.459 6.042 3000 '' } },
        @{ name = 'restore landing (DW-211): no time read is no landing'; expect = 0; run = { & $landedIs $null 6.042 6.042 12.459 6.042 3000 '' } },
        @{ name = 'restore run (DW-211): a repeat seek that stays on the key frame ends after about 3 s, not 10'; expect = 0; run = { $r = & $restoreRun 12.459 39.7 @(0.0, 6.042, 19.0); $t = @($r.record.tries); if ($t.Count -ne 3 -or $r.record.attempts -ne 3 -or $t[0].how -cne 'moved' -or $t[1].how -cne 'sameFrame' -or $t[2].how -cne 'sameFrame' -or $t[1].waitMs -lt 3000 -or $t[1].waitMs -ge 5000 -or $t[2].waitMs -lt 3000 -or $t[2].waitMs -ge 5000 -or $r.targets.Count -ne 3 -or $r.targets[2] -ne 12.459 -or $r.problems.Count -ne 1 -or -not $r.problems[0].Contains('at 6.04 s after 3 seeks')) { "got $($r.record | ConvertTo-Json -Compress -Depth 4), targets [$($r.targets -join ',')], problems [$($r.problems -join '; ')]" } } },
        @{ name = 'restore run (DW-211): a first seek that does not move waits out its 10 s as a timeout'; expect = 0; run = { $r = & $restoreRun 12.459 6.042 @(0.0, 6.042); $t = @($r.record.tries); if ($t.Count -lt 1 -or $t[0].how -cne 'timeout' -or $t[0].waitMs -lt 4000 -or $t.Count -ne $r.record.attempts -or $r.problems.Count -ne 1) { "got $($r.record | ConvertTo-Json -Compress -Depth 4), problems [$($r.problems -join '; ')]" } } },
        @{ name = 'restore run (DW-211): every try has how and waitMs, and a landing that moves is moved'; expect = 0; run = { $r = & $restoreRun 12.459 39.7 @(0.0, 6.042, 12.6, 19.0); $t = @($r.record.tries); if ($t.Count -ne $r.record.attempts -or $t.Count -ne 2 -or $r.problems.Count -ne 0) { "got $($r.record | ConvertTo-Json -Compress -Depth 4)" } else { foreach ($try in $t) { if (@('moved', 'sameFrame', 'timeout') -cnotcontains $try.how -or $null -eq $try.waitMs) { "try $($try | ConvertTo-Json -Compress)" } }; if ($t[0].how -cne 'moved' -or $t[1].how -cne 'moved') { "hows $($t[0].how), $($t[1].how)" } } } },
        @{ name = 'close read (DW-230): the first read of /browse and of nav-home are kept, with the numbers of the last read'; expect = 0; run = { $r = & $browseRun @($readOff, $readSeen, $readMember); $d = $r.doc; if ($d.onBrowse -ne $true -or $null -eq $d.seenAt -or $null -eq $d.memberAt -or $d.memberAt -lt $d.seenAt -or $null -ne $d.failedAt -or $d.origin -ne 1000 -or $d.responseStart -ne 900 -or $d.domInteractive -ne 1200 -or $r.calls -ne 3) { "got $($d | ConvertTo-Json -Compress), calls $($r.calls)" } } },
        @{ name = 'close read (DW-230): the first read of /browse stays when it is read again'; expect = 0; run = { $r = & $browseRun @($readSeen, $readSeen, $readMember); $d = $r.doc; if ($null -eq $d.seenAt -or $null -eq $d.memberAt -or $r.calls -ne 3 -or ($d.memberAt - $d.seenAt) -lt [timespan]::Zero) { "got $($d | ConvertTo-Json -Compress), calls $($r.calls)" } } },
        @{ name = 'close read (DW-230): one failed evaluate after /browse does not end the read'; expect = 0; run = { $r = & $browseRun @($readSeen, 'throw', $readMember); $d = $r.doc; if ($null -eq $d.memberAt -or $null -eq $d.failedAt -or $r.calls -ne 3) { "got $($d | ConvertTo-Json -Compress), calls $($r.calls)" } } },
        @{ name = 'close read (DW-230): three failed evaluates in a row after /browse end the read with no nav-home'; expect = 0; run = { $r = & $browseRun @($readSeen, 'throw'); $d = $r.doc; if ($d.onBrowse -ne $true -or $null -ne $d.memberAt -or $null -eq $d.failedAt -or $null -eq $d.seenAt -or $r.calls -ne 4) { "got $($d | ConvertTo-Json -Compress), calls $($r.calls)" } } },
        @{ name = 'close read (DW-230): failed evaluates before /browse are recorded and the read goes on'; expect = 0; run = { $r = & $browseRun @('throw', 'throw', 'throw', 'throw', $readMember); $d = $r.doc; if ($null -eq $d.failedAt -or $null -eq $d.memberAt -or $r.calls -ne 5) { "got $($d | ConvertTo-Json -Compress), calls $($r.calls)" } } },
        @{ name = 'close read (DW-230): no -Move keeps the read of the path'; expect = 0; run = { $r = & $browseRun @($readOff) $false; if ($r.doc -ne $true -or $r.calls -ne 0) { "got $($r.doc), calls $($r.calls)" } } },
        @{ name = 'paused position (DW-214): a probe on the player gives its time'; expect = 0; run = { $got = Get-PausedPosition -Probe ([pscustomobject]@{ onWatch = $true; view = $true; t = 47.2 }); if ($got -ne 47.2) { "got $got" } } },
        @{ name = 'paused position (DW-214): a probe off /watch gives none'; expect = 0; run = { $got = Get-PausedPosition -Probe ([pscustomobject]@{ onWatch = $false; view = $true; t = 47.2 }); if ($null -ne $got) { "got $got" } } },
        @{ name = 'paused position (DW-214): a probe with no player view gives none'; expect = 0; run = { $got = Get-PausedPosition -Probe ([pscustomobject]@{ onWatch = $true; view = $false; t = 47.2 }); if ($null -ne $got) { "got $got" } } },
        @{ name = 'paused position (DW-214): a probe with no time gives none'; expect = 0; run = { $got = Get-PausedPosition -Probe ([pscustomobject]@{ onWatch = $true; view = $true; t = $null }); if ($null -ne $got) { "got $got" } } },
        @{ name = 'paused position (DW-214): no probe gives none'; expect = 0; run = { $got = Get-PausedPosition -Probe $null; if ($null -ne $got) { "got $got" } } },
        @{ name = 'other title run (DW-214): a sample on the player is on the player and decides as before'; expect = 0; run = { $r = & $otherRun 39.54 39.64; if ($r.record.onPlayer -ne $true -or $r.record.wayBack -cne 'kept' -or $r.record.now -ne 39.64 -or $r.problems.Count -ne 0 -or $r.targets.Count -ne 0) { "got $($r.record | ConvertTo-Json -Compress -Depth 5), problems [$($r.problems -join '; ')]" } } },
        @{ name = 'other title run (DW-214): off /watch after the pause is unknown, no seek and a problem'; expect = 0; run = { $r = & $otherRun 39.54 47.2 @(0.0, 36.0, 39.5, 44.0) $false $null 2003.29 'offWatch'; if ($r.record.onPlayer -ne $false -or $null -ne $r.record.now -or $r.record.wayBack -cne 'unknown' -or $r.targets.Count -ne 0 -or $r.problems.Count -ne 1 -or -not $r.problems[0].Contains('(first 39.54 s, after the pause not on the player)')) { "got $($r.record | ConvertTo-Json -Compress -Depth 5), targets [$($r.targets -join ',')], problems [$($r.problems -join '; ')]" } } },
        @{ name = 'other title run (DW-214): no player view after the pause is unknown, no seek and a problem'; expect = 0; run = { $r = & $otherRun 39.54 47.2 @(0.0, 36.0, 39.5, 44.0) $false $null 2003.29 'noView'; if ($r.record.onPlayer -ne $false -or $null -ne $r.record.now -or $r.record.wayBack -cne 'unknown' -or $r.targets.Count -ne 0 -or $r.problems.Count -ne 1 -or -not $r.problems[0].Contains('after the pause not on the player')) { "got $($r.record | ConvertTo-Json -Compress -Depth 5), targets [$($r.targets -join ',')], problems [$($r.problems -join '; ')]" } } },
        @{ name = 'other title run (DW-214): a page that comes back to the player within the tries is read there'; expect = 0; run = { $r = & $otherRun 39.54 39.64 @(0.0) $false $null 2003.29 'offThenOn'; if ($r.record.onPlayer -ne $true -or $r.record.now -ne 39.64 -or $r.record.wayBack -cne 'kept' -or $r.problems.Count -ne 0 -or $r.targets.Count -ne 0) { "got $($r.record | ConvertTo-Json -Compress -Depth 5), problems [$($r.problems -join '; ')]" } } },
        @{ name = 'resume video (DW-255): a video in time has videoMs and no problem'; expect = 0; run = { $rec = & $resumeRun 3 1 @('browse'); $problem = Get-ResumeVideoProblem -Step 'page-error-hidden' -Record $rec; if ($rec.videoMs -ne 3000 -or $null -ne $rec.lateVideoMs -or $null -ne $problem -or $rec.hellos -ne 1 -or $rec.screen -cne 'browse') { "got $($rec | ConvertTo-Json -Compress), problem $problem" } } },
        @{ name = 'resume video (DW-255): a late video is video after N s'; expect = 0; run = { $rec = & $resumeRun 25; $problem = Get-ResumeVideoProblem -Step 'page-error-hidden' -Record $rec; if ($null -ne $rec.videoMs -or $rec.lateVideoMs -ne 25000 -or $problem -cne 'page-error-hidden: no video to resume 20 s after the return, video after 25 s') { "got $($rec | ConvertTo-Json -Compress), problem $problem" } } },
        @{ name = 'resume video (DW-255): no video is none in 40 s with the state of the page'; expect = 0; run = { $rec = & $resumeRun 0 2 @('browse', 'watch'); $problem = Get-ResumeVideoProblem -Step 'page-error-hidden' -Record $rec; if ($null -ne $rec.videoMs -or $null -ne $rec.lateVideoMs -or $rec.hellos -ne 2 -or $rec.screen -cne 'watch' -or $null -eq $problem -or -not $problem.Contains('none in 40 s (video False, readyState 0, paused True, onWatch True, view True, visibility visible, prompt False, hellos +2, last screen watch)')) { "got $($rec | ConvertTo-Json -Compress), problem $problem" } } },
        @{ name = 'resume video (DW-255): the record holds numbers, booleans and a screen name only'; expect = 0; run = { $rec = & $resumeRun 0 0 @('browse'); foreach ($k in @($rec.Keys)) { $v = $rec[$k]; if ($null -ne $v -and $v -isnot [long] -and $v -isnot [int] -and $v -isnot [bool] -and $v -isnot [string]) { "$k is $($v.GetType().Name)" } } } },
        @{ name = 'reason: the limit screen'; expect = 0; run = { & $reasonMismatch 'the Netflix limit screen is showing: too many screens in use' 'COULD-NOT-RUN limit' } },
        @{ name = 'reason: limit seen in a wait'; expect = 0; run = { & $reasonMismatch 'limit was seen: too many screens in use' 'COULD-NOT-RUN limit' } },
        @{ name = 'reason: no Netflix session'; expect = 0; run = { & $reasonMismatch 'no Netflix session in profiles\netflix: the copy shows the login page' 'COULD-NOT-RUN no-session' } },
        @{ name = 'reason: no title with room is busy'; expect = 0; run = { & $reasonMismatch 'no title with 300 s left and a known position among 6 progress cards' 'NOT-APPLICABLE no-content' } },
        @{ name = 'reason: a skip button is busy'; expect = 0; run = { & $reasonMismatch 'a skip or next-episode button is showing, so OK would click it instead of resuming' 'NOT-APPLICABLE no-content' } },
        @{ name = 'steps: a full run'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done $allDone -Results @{ cleanup = 'PASS' }) 'PASS' } },
        @{ name = 'steps: the parts that did not run'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done $allDone -Results @{ '5b' = 'NOT-APPLICABLE:no-content'; '7' = 'FAIL'; '8' = 'FAIL'; '8b' = 'FAIL'; '9c2' = 'NOT-APPLICABLE:no-content'; cleanup = 'PASS' }) 'PASS' @{ '5b' = 'NOT-APPLICABLE no-content'; '7' = 'FAIL'; '8' = 'FAIL'; '8b' = 'FAIL'; '9c2' = 'NOT-APPLICABLE no-content' } } },
        @{ name = 'steps: a problem in step 8c'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done $allDone -Failed @('8c') -Results @{ cleanup = 'PASS' }) 'PASS' @{ '8c' = 'FAIL' } } },
        @{ name = 'steps: a problem wins over a part that did not run'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done $allDone -Failed @('7') -Results @{ '7' = 'NOT-APPLICABLE:no-content'; cleanup = 'PASS' }) 'PASS' @{ '7' = 'FAIL' } } },
        @{ name = 'steps: run aborted in step 6'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done @('setup', '1', '2', '3', '4', '5', '5b', '10', 'end') -Open '6' -Results @{ cleanup = 'PASS' }) 'PASS' (& $tails (& $range '6' '9d') 'FAIL') } },
        @{ name = 'steps: run aborted in setup'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done @('end') -Open 'setup' -Results @{ cleanup = 'PASS' }) 'PASS' (& $tails (& $range 'setup' '10') 'FAIL') } },
        @{ name = 'steps: the limit screen in step 3'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done @('setup', '1', '2', 'end') -Open '3' -StopText 'the Netflix limit screen is showing: too many screens in use' -Results @{ cleanup = 'PASS' }) 'PASS' (& $tails (& $range '3' '10') 'COULD-NOT-RUN limit') } },
        @{ name = 'steps: no session in step 1'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done @('setup', 'end') -Open '1' -StopText 'no Netflix session in profiles\netflix: the copy shows the login page' -Results @{ cleanup = 'PASS' }) 'PASS' (& $tails (& $range '1' '10') 'COULD-NOT-RUN no-session') } },
        @{ name = 'steps: a stop with a text of a content state'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done @('setup', '1', 'end') -Open '2' -StopText 'no title with 300 s left and a known position among 6 progress cards' -Results @{ cleanup = 'PASS' }) 'PASS' (& $tails (& $range '2' '10') 'NOT-APPLICABLE no-content') } },
        @{ name = 'steps: a way back in finally that missed'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done @('setup', '1', '2', '3', '4', 'end') -Open '5' -StopText 'a skip or next-episode button is showing, so OK would click it instead of resuming' -Failed @('9') -Results @{ cleanup = 'PASS' }) 'PASS' (& $tails (& $range '5' '10') 'NOT-APPLICABLE no-content' @{ '9' = 'FAIL' }) } },
        @{ name = 'steps: no cards within the wait'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done @('setup', 'end') -Open '1' -StopText 'no cards within 60s (last screen: other)' -Results @{ cleanup = 'PASS' }) 'PASS' (& $tails (& $range '1' '10') 'FAIL') } },
        @{ name = 'steps: a log problem'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done $allDone -Failed @('10') -Results @{ cleanup = 'PASS' }) 'PASS' @{ '10' = 'FAIL' } } },
        @{ name = 'steps: a cleanup problem'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done $allDone -Results @{ cleanup = 'FAIL' }) 'PASS' @{ cleanup = 'FAIL' } } },
        @{ name = 'steps: a title in measurements.jsonl'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done $allDone -Failed @('end') -Results @{ cleanup = 'PASS' }) 'PASS' @{ end = 'FAIL' } } },
        @{ name = 'steps: lock'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Why 'lock') 'COULD-NOT-RUN lock' } },
        @{ name = 'steps: busy'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Why 'busy') 'COULD-NOT-RUN busy' } },
        @{ name = 'steps: no profile'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Why 'no-profile') 'COULD-NOT-RUN no-profile' } },
        @{ name = 'steps: a missing file'; expect = 0; run = { & $stepsMismatch (& $runStepLines) 'FAIL' } },
        @{ name = 'steps: a stop for the missing build is no-build (no busy, no hardware)'; expect = 0; run = {
            $lines = & $runStepLines -Done @('setup', 'end') -Open '1' -StopText 'MediaStation.exe not found: C:\x\MediaStation.exe - publish Release first.' -Results @{ cleanup = 'PASS' }
            $bad = @($lines | Where-Object { $_ -like '* busy' -or $_ -like '*no-hardware*' })
            if ($bad.Count -gt 0) { "lines with busy or no-hardware: [$($bad -join ' | ')]" }
            else { & $stepsMismatch $lines 'PASS' (& $tails (& $range '1' '10') 'COULD-NOT-RUN no-build') } } },
        @{ name = 'steps: a gate with too few tiles has no no-profile'; expect = 0; run = {
            $lines = & $runStepLines -Done @('setup', 'end') -Open '1' -StopText 'the gate has 1 tile, so no tile 2' -Results @{ cleanup = 'PASS' }
            $bad = @($lines | Where-Object { $_ -like '*no-profile*' })
            if ($bad.Count -gt 0) { "lines with no-profile: [$($bad -join ' | ')]" }
            else { & $stepsMismatch $lines 'PASS' (& $tails (& $range '1' '10') 'NOT-APPLICABLE no-content') } } },
        @{ name = 'part 9c2: the app window was not on top for Home is FAIL, not busy'; expect = 0; run = {
            $got = Get-BrowseTitleResult -Gaps @('the app window was not on top for Home')
            $mixed = Get-BrowseTitleResult -Gaps @('another title than step 2 (DW-169, DW-183)', 'a new document before the answer to pause')
            $empty = Get-BrowseTitleResult -Gaps @()
            if ($got -cne 'FAIL' -or $mixed -cne 'FAIL' -or $empty -cne 'FAIL') { "got '$got' / '$mixed' / '$empty', expected FAIL for each" } } },
        @{ name = 'part 9c2: another title and no preview are no-content'; expect = 0; run = {
            $a = Get-BrowseTitleResult -Gaps @('another title than step 2: it played from 1 s to 2 s and stays there (DW-169, DW-183)')
            $b = Get-BrowseTitleResult -Gaps @('no preview <video> on /browse')
            $c = Get-BrowseTitleResult -Gaps @('another title than step 2 (DW-169, DW-183)', 'no preview <video> on /browse')
            # Review of 6.23: no preview comes from a wait of 10 s, so it is FAIL (AD-22); the name of the case stays (plan 6.23, Always).
            if ($a -cne 'NOT-APPLICABLE:no-content' -or $b -cne 'FAIL' -or $c -cne 'FAIL') { "got '$a' / '$b' / '$c', expected no-content / FAIL / FAIL" } } },
        @{ name = 'part 9c2: a missing preview from Get-BrowseTitleGaps is FAIL'; expect = 0; run = {
            $previewStep = @{ spa = $true; usable = $true; titleBefore = $true; onBrowse = $true; preview = $false; sameDocument = $true }
            $got = Get-BrowseTitleResult -Gaps @(Get-BrowseTitleGaps -Step $previewStep)
            if ($got -cne 'FAIL') { "got '$got', expected FAIL" } } },
        @{ name = 'part 5b: a skip button is no-content, a video that does not play is FAIL'; expect = 0; run = {
            $a = Get-BarHomeResult -Reason 'a skip or next-episode button is showing, so OK after the return would click it'
            $b = Get-BarHomeResult -Reason 'the video is not playing, so down has no bar to show over it'
            $c = Get-BarHomeResult -Reason 'down did not show the bar with the ring on play/pause'
            $d = Get-BarHomeResult -Reason ''
            if ($a -cne 'NOT-APPLICABLE:no-content' -or $b -cne 'FAIL' -or $c -cne 'FAIL' -or $d -cne 'FAIL') { "got '$a' / '$b' / '$c' / '$d'" } } },
        @{ name = 'producer texts: part 9c2'; expect = 0; run = { & $producerProblems (& $getAst) '9c2' $producerRows } },
        @{ name = 'producer texts: part 5b'; expect = 0; run = { & $producerProblems (& $getAst) '5b' $producerRows } },
        @{ name = 'producer texts: another title through Get-BrowseTitleGaps'; expect = 0; run = {
            $wayBacks = @($null,
                @{ wayBack = 'kept'; first = 1.0; now = 2.0; restore = $null },
                @{ wayBack = 'restore'; first = 12.46; now = 40.0; restore = $goodRestore },
                @{ wayBack = 'restore'; first = 12.46; now = 40.0; restore = (& $with $goodRestore 'sought' $false) },
                @{ wayBack = 'unknown'; first = $null; now = $null; restore = $null })
            foreach ($wayBack in $wayBacks) {
                foreach ($lengths in @(@{ open = 2003.29; chosen = 2150; card = 2 }, @{ open = $null; chosen = 2150; card = 2 }, @{ open = 2003.29; chosen = 2150; card = $null })) {
                    $gapStep = @{ spa = $true; length = 'other'; openLength = $lengths.open; chosenLength = $lengths.chosen; card = $lengths.card; other = $wayBack }
                    $gaps = @(Get-BrowseTitleGaps -Step $gapStep)
                    $got = Get-BrowseTitleResult -Gaps $gaps
                    if ($gaps.Count -ne 1 -or $got -cne $noContent) { "way back '$($wayBack.wayBack)', card '$($lengths.card)', length '$($lengths.open)': '$got' for [$($gaps -join ' | ')]" }
                }
            } } },
        @{ name = 'producer texts: the rule'; expect = 0; run = { & $producerRule } },
        @{ name = 'wiring: the run passes its stop text to Write-RunSteps'; expect = 0; run = {
            $ast = & $getAst
            $out = @()
            $writes = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ieq 'Write-RunSteps' }, $true) | Where-Object { -not (& $inFunction $_) })
            if ($writes.Count -ne 1) { return "$($writes.Count) Write-RunSteps calls outside functions, expected 1" }
            $elements = @($writes[0].CommandElements)
            $stopAt = @(for ($i = 1; $i -lt $elements.Count - 1; $i++) { if ($elements[$i] -is [System.Management.Automation.Language.CommandParameterAst] -and $elements[$i].ParameterName -ceq 'StopText') { $i } })
            if ($stopAt.Count -ne 1) { $out += "the call has $($stopAt.Count) parameters -StopText, expected 1" }
            elseif ($elements[$stopAt[0] + 1].Extent.Text -cne '$script:notApplicable') { $out += "the -StopText of the call is [$($elements[$stopAt[0] + 1].Extent.Text)], expected [`$script:notApplicable]" }
            if (@($elements | Where-Object { $_ -is [System.Management.Automation.Language.CommandParameterAst] -and $_.ParameterName -ceq 'StoppedNotApplicable' }).Count -gt 0) { $out += 'the call still has the parameter -StoppedNotApplicable' }
            $out } },
        @{ name = 'wiring: the parts of the run follow $Steps'; expect = 0; run = {
            $ast = & $getAst
            $out = @()
            $tries = @($ast.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.TryStatementAst] })
            if ($tries.Count -ne 1) { return "$($tries.Count) try statements at the top level, expected 1" }
            $body = $tries[0].Body
            $calls = @($body.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and (@('Start-StepPart', 'Complete-StepPart') -contains $n.GetCommandName()) }, $true) | Sort-Object { $_.Extent.StartOffset })
            $got = @($calls | ForEach-Object { $kind = if ($_.GetCommandName() -ieq 'Start-StepPart') { 'Start' } else { 'Complete' }; "$kind $(& $namedValue $_ 'Id')" })
            $want = @(foreach ($id in $partIds) { "Start $id"; "Complete $id" })
            if (($got -join ', ') -cne ($want -join ', ')) { $out += "the calls are [$($got -join ', ')], expected [$($want -join ', ')]" }
            $last = @($body.Statements)[-1]
            if ($null -eq $last -or $last.Extent.Text -cne "Complete-StepPart -Id '9d'") { $out += "the last statement of the try is [$($last.Extent.Text)], expected [Complete-StepPart -Id '9d']" }
            $namedText = { param($Command, [string]$Name) $el = @($Command.CommandElements); for ($i = 1; $i -lt $el.Count - 1; $i++) { if ($el[$i] -is [System.Management.Automation.Language.CommandParameterAst] -and $el[$i].ParameterName -ceq $Name) { return $el[$i + 1].Extent.Text } }; return $null }
            $assigns = @($body.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ieq 'Save-StepResult' -and (& $namedText $n 'Result') -cmatch "^('FAIL'|\(Get-(BarHome|BrowseTitle)Result -(Reason|Gaps) .+\))\z" }, $true) | Sort-Object { $_.Extent.StartOffset })
            $keys = @($assigns | ForEach-Object { [string](& $namedValue $_ 'Id') })
            if (($keys -join ', ') -cne '5b, 7, 8, 8b, 9c2') { $out += "the results of a part that did not run are set for [$($keys -join ', ')], expected [5b, 7, 8, 8b, 9c2]" }
            # Ticket 6.23: 7, 8 and 8b are FAIL, never NOT-APPLICABLE with a reason that fits no state of the account; 5b and 9c2 choose with the pure functions.
            $wantRight = @{ '5b' = '(Get-BarHomeResult -Reason $barHomeStep.reason)'; '7' = "'FAIL'"; '8' = "'FAIL'"; '8b' = "'FAIL'"; '9c2' = '(Get-BrowseTitleResult -Gaps $browseGaps)' }
            foreach ($assign in $assigns) {
                $assignKey = [string](& $namedValue $assign 'Id')
                $assignText = & $namedText $assign 'Result'
                if ($assignText -cne $wantRight[$assignKey]) { $out += "the result of part $assignKey is [$assignText], expected [$($wantRight[$assignKey])]" }
            }
            $writes = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ieq 'Write-RunSteps' }, $true) | Where-Object { -not (& $inFunction $_) })
            if ($writes.Count -ne 1) { $out += "$($writes.Count) Write-RunSteps calls outside functions, expected 1" }
            $out } },
        @{ name = 'wiring: the step reasons of Stop-CouldNotRun'; expect = 0; run = {
            $ast = & $getAst
            $out = @()
            $calls = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ieq 'Stop-CouldNotRun' }, $true) | Where-Object { -not (& $inFunction $_) })
            $reasons = @($calls | ForEach-Object { $found = & $namedValue $_ 'StepReason'; if ($null -eq $found) { '(none)' } else { $found } })
            $count = { param([string]$Code) @($reasons | Where-Object { $_ -ceq $Code }).Count }
            if ($calls.Count -ne 16) { $out += "$($calls.Count) calls outside functions, expected 16" }
            foreach ($pair in @(@('lock', 1), @('no-profile', 1), @('busy', 4), @('no-build', 1), @('(none)', 9))) {
                $have = & $count $pair[0]
                if ($have -ne $pair[1]) { $out += "$have calls with the reason $($pair[0]), expected $($pair[1])" }
            }
            $lockCalls = @($calls | Where-Object { (& $namedValue $_ 'StepReason') -ceq 'lock' })
            foreach ($lockCall in $lockCalls) {
                $viaLock = @($lockCall.CommandElements | Where-Object { $_ -is [System.Management.Automation.Language.VariableExpressionAst] -and $_.VariablePath.UserPath -ceq 'lockReason' }).Count
                if ($viaLock -ne 1) { $out += 'the call with the reason lock is not the one of $lockReason' }
            }
            $defs = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ceq 'Stop-CouldNotRun' }, $true))
            if ($defs.Count -ne 1) { $out += "$($defs.Count) definitions of Stop-CouldNotRun, expected 1" }
            else {
                $statements = @($defs[0].Body.EndBlock.Statements)
                $first = if ($statements.Count -gt 0) { $statements[0] } else { $null }
                $firstName = if ($first -is [System.Management.Automation.Language.PipelineAst] -and $first.PipelineElements[0] -is [System.Management.Automation.Language.CommandAst]) { $first.PipelineElements[0].GetCommandName() } else { '' }
                if ($firstName -ine 'Write-RunSteps') { $out += "the first statement of Stop-CouldNotRun is [$($first.Extent.Text)], expected a call of Write-RunSteps" }
                $end = if ($statements.Count -gt 0) { $statements[-1] } else { $null }
                if ($end -isnot [System.Management.Automation.Language.ExitStatementAst] -or $end.Extent.Text -cne 'exit 2') { $out += "the last statement of Stop-CouldNotRun is [$($end.Extent.Text)], expected [exit 2]" }
            }
            $out } }
    )

    $failed = 0
    $caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    foreach ($case in $cases) {
        $problems = @(& $case.run)
        $ok = if ($case.expect -eq 0) { $problems.Count -eq 0 } else { $problems.Count -ge 1 }
        if (-not $ok) { $failed++; Write-CaseResult -Name $case.name -Result 'FAIL' -Detail ("[{0}]" -f ($problems -join '; ')) -Ledger $caseLedger }
        else { Write-CaseResult -Name $case.name -Result 'PASS' -Ledger $caseLedger }
    }

    if ($failed -gt 0) { Write-Host ("SELFTEST FAIL: {0} of {1}" -f $failed, $cases.Count) -ForegroundColor Red; return 1 }
    Write-Host ("SELFTEST PASS: {0} cases" -f $cases.Count) -ForegroundColor Green
    return 0
}

if ($SelfTest) { exit (Invoke-SelfTest) }

# Started from PowerShell 7, Windows PowerShell inherits a PSModulePath without its own modules (NetTCPIP).
$env:PSModulePath = (@([Environment]::GetEnvironmentVariable('PSModulePath', 'Machine'), [Environment]::GetEnvironmentVariable('PSModulePath', 'User')) | Where-Object { $_ }) -join ';'

$AppId = 'netflix-pause-check'
$Service = 'netflix'
$Browser = 'edge'
$CdpPort = 9235
# Story 7.29: the Shell's WebView2 takes this port from WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS, so the check reads the tile line the way a person sees it.
$ShellCdpPort = 9236
$ShellArgumentsVariable = 'WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS'
$ShellHost = 'shell.mediastation.example'
$GateClicks = 8
$GateClickSeconds = 8
# The hung page: longer than Home plus the deadline, so the answer can only come after it.
$BusyMs = 2000
# The hung page on closing: longer than the 3 s deadline of `prepareClose`.
$CloseBusyMs = 6000
# Back on the tile this long after Home: the shell is up, and the deadline is still far.
$ReturnAfterHomeMs = 150
$repoRoot = Split-Path -Parent $PSScriptRoot

# tools/pause-measure.ps1: the same caches stay out of a profile copy.
$ExcludedProfileDirs = @('Cache', 'Code Cache', 'GPUCache', 'CacheStorage', 'DawnCache', 'DawnGraphiteCache', 'DawnWebGPUCache', 'GraphiteDawnCache', 'ShaderCache', 'GrShaderCache', 'GPUPersistentCache', 'component_crx_cache', 'extensions_crx_cache')

if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
}

if (-not ('NetflixPause.Native' -as [type])) {
    Add-Type -Namespace NetflixPause -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
[DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
[DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
[DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
[DllImport("user32.dll", SetLastError = true)] public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
'@
}

$native = [NetflixPause.Native]
$SW_RESTORE = 9
$WM_POWERBROADCAST = 0x0218
$PBT_APMRESUMEAUTOMATIC = 0x0012
# The product's gate drops a second wake within 5 s.
$WakeGateSeconds = 6
# How long before the wake the reload goes out: the server's first byte decides when it commits, and the commit has to fall just after the wake.
$SwapLeadsMs = @(0, 150, 300)
$problems = New-Object System.Collections.Generic.List[string]
$secrets = New-Object System.Collections.Generic.HashSet[string]
# The facts of the run that Write-RunSteps reads: the STEP lines printed, the result of each step that has one (NOT-APPLICABLE of a part that did not run, and `cleanup`),
# the steps that had a problem or ended, and the open part with the place of its first problem.
$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
$stepRecord = New-StepRecord -Problems $problems
$stepResults = $stepRecord.Results
$stepsFailed = $stepRecord.Failed
$stepsDone = $stepRecord.Done
$profilesRoot = Join-Path $env:LOCALAPPDATA 'MediaStation\profiles'
$sourceProfile = Join-Path $profilesRoot 'netflix'
$profileDir = Join-Path $profilesRoot $AppId
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('netflix-pause-evidence-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')) } else { $EvidenceDir }
$evidenceJsonl = Join-Path $evidenceDir 'measurements.jsonl'
$configDir = Join-Path $env:LOCALAPPDATA 'MediaStation\config'
$appsPath = Join-Path $configDir 'apps.json'
$inputPath = Join-Path $configDir 'input.json'
$backupPath = $appsPath + '.restore-bak'
$lockPath = Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'
$installRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('mediastation-netflix-pause-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))
$installApp = Join-Path $installRoot 'app'
$utf8 = New-Object System.Text.UTF8Encoding $false
Set-CheckContext -LogsDir $LogsDir -EvidenceDir $evidenceDir -EvidenceJsonl $evidenceJsonl -LockPath $lockPath -LockWaitMinutes $LockWaitMinutes `
    -OnProblem { param($Message) $problems.Add($Message) } -Foreground { Get-Foreground } -ProfileProcesses { Get-ProfileProcesses }
$script:notApplicable = ''
$script:reloadRan = $false
$script:loadingRan = $false
$script:toggleRan = $false
$script:barHomeRan = $false
$script:returnRan = $false
$script:returnTimeouts = 0
$script:pageErrorRan = $false
$script:closeHungRan = $false
$script:restored = $null
$script:browseTitleRan = $false

# Guard: this script only ever writes to its own copy of the profile.
function Assert-OwnProfile {
    if ((Split-Path -Leaf $profileDir) -ne 'netflix-pause-check' -or $profileDir -ieq $sourceProfile) { throw "Refusing to use profile $profileDir." }
}
Assert-OwnProfile

function Stop-CouldNotRun {
    # Before the run starts anything: -StepReason ('lock', 'no-profile', 'busy' or 'no-build', else none) is the reason of the STEP lines (AD-22), which come before the VERDICT line.
    param([string]$Reason, [string]$StepReason = '')
    Write-RunSteps -Reason $StepReason -Ledger $stepLedger
    Write-Host "VERDICT not applicable: $Reason"
    exit 2
}

function Stop-NotApplicable {
    # Inside the run: `finally` still has to clean up, so this leaves through the catch.
    param([string]$Reason)
    $script:notApplicable = $Reason
    throw "not applicable: $Reason"
}

# The cleanup actions call it: a log that cannot be written must not skip the rest of an action.
function Problem { param([string]$Message) $problems.Add($Message); try { Note "  PROBLEM: $Message" } catch { Write-Host "  PROBLEM: $Message" } }

function Add-Problems { param([string[]]$Found) foreach ($item in @($Found)) { if (-not [string]::IsNullOrEmpty($item)) { Problem $item } } }

function Test-ExtendedKey { param([int]$Vk) return @(0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2D, 0x2E) -contains $Vk }

function Get-Count {
    param($App, [string]$Msg)
    return @(Get-RunEntries -ProcessId $App.Id -Msg $Msg).Count
}

function Get-Foreground {
    $window = $native::GetForegroundWindow()
    [uint32]$owner = 0
    [void]$native::GetWindowThreadProcessId($window, [ref]$owner)
    return [ordered]@{ hwnd = $window.ToInt64(); pid = [int]$owner }
}

function Get-BrowserProcesses {
    return @(Get-CimInstance Win32_Process -Filter "Name='msedge.exe' OR Name='chrome.exe'" | Where-Object { $_.CommandLine })
}

function Test-UsesProfile {
    # An exact directory: `profiles\netflix` must not match `profiles\netflix-pause-check`.
    param([string]$CommandLine, [string]$Dir)
    return $CommandLine.Replace('"', '') -match ('(?i)--user-data-dir=' + [regex]::Escape($Dir) + '(\s|$)')
}

function Get-ProfileProcesses {
    return @(Get-BrowserProcesses | Where-Object { Test-UsesProfile -CommandLine $_.CommandLine -Dir $profileDir })
}

function Remove-TestProfile {
    Stop-Profile
    if (Test-Path -LiteralPath $profileDir) {
        [void](Wait-For -Seconds 15 -Condition { Remove-Item -LiteralPath $profileDir -Recurse -Force -ErrorAction SilentlyContinue; -not (Test-Path -LiteralPath $profileDir) })
        if (Test-Path -LiteralPath $profileDir) { throw "Could not delete $profileDir." }
    }
}

function Copy-Profile {
    $arguments = @($sourceProfile, $profileDir, '/E', '/XJ', '/R:1', '/W:1', '/NFL', '/NDL', '/NJH', '/NJS', '/NP', '/XD') + $ExcludedProfileDirs + @('/XF', 'lockfile', 'SingletonLock', 'SingletonCookie', 'SingletonSocket')
    $null = & robocopy @arguments
    # Robocopy exit codes below 8 mean success.
    if ($LASTEXITCODE -ge 8) { throw "robocopy exit code $LASTEXITCODE" }
    $global:LASTEXITCODE = 0
}

function Start-Run {
    param([string]$Exe)
    # In script scope right away: after a throw below `finally` still has to stop the process, and the path sweep can miss it,
    # because GetTempPath can give an 8.3 path while Process.Path is long.
    $script:app = Start-Process -FilePath $Exe -PassThru
    # The app has its copy of the environment now; nothing else this script starts gets the Shell's port.
    [Environment]::SetEnvironmentVariable($ShellArgumentsVariable, $null)
    Note ("MediaStation pid {0}" -f $script:app.Id)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'mediastation-start'; pid = $script:app.Id })
    if (-not (Wait-For -Seconds 30 -Condition { $script:app.Refresh(); $script:app.MainWindowHandle -ne 0 })) { throw 'MediaStation window did not appear within 30s.' }
    if (-not (Wait-For -Seconds 30 -Condition { (Get-Count -App $script:app -Msg 'snapshotPublished') -ge 1 })) { throw 'No snapshotPublished within 30s.' }
    if ((Get-Count -App $script:app -Msg 'browserHostEnabled') -ne 1) { throw 'No browserHostEnabled entry: BrowserHost is not wired.' }
    if ((Get-Count -App $script:app -Msg 'devHarnessEnabled') -ne 0) { throw 'The dev harness is enabled.' }
}

function Get-ShellHandle {
    param($App)
    $shell = [IntPtr]$App.MainWindowHandle
    $managed = @(Get-RunEntries -ProcessId $App.Id -Msg 'managedShell') | Select-Object -Last 1
    if ($null -ne $managed) { $shell = [IntPtr]([int64]$managed.data.hwnd) }
    return $shell
}

function Get-PageWebSocket {
    $client = New-Object System.Net.WebClient
    $client.Proxy = $null
    try { $json = $client.DownloadString("http://127.0.0.1:$CdpPort/json/list") } finally { $client.Dispose() }
    $pages = @(($json | ConvertFrom-Json) | Where-Object { $_.type -eq 'page' -and -not ([string]$_.url).StartsWith('devtools://') })
    if ($pages.Count -ne 1) { throw "expected one page target on port $CdpPort, found $($pages.Count)" }
    return [string]$pages[0].webSocketDebuggerUrl
}

function Invoke-Cdp {
    # One short-lived CDP connection and one method. A tool of this check, not the product's transport.
    param([string]$Method, [hashtable]$Parameters = @{}, [string]$WebSocket = '')
    if ([string]::IsNullOrEmpty($WebSocket)) { $WebSocket = Get-PageWebSocket }
    $cts = New-Object System.Threading.CancellationTokenSource 10000
    $socket = New-Object System.Net.WebSockets.ClientWebSocket
    try {
        $socket.Options.Proxy = $null
        # GetResult on these tasks writes a VoidTaskResult to the pipeline, which would become part of the return value.
        [void]$socket.ConnectAsync([Uri]$WebSocket, $cts.Token).GetAwaiter().GetResult()
        $request = @{ id = 1; method = $Method; params = $Parameters } | ConvertTo-Json -Compress -Depth 5
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($request)
        [void]$socket.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $cts.Token).GetAwaiter().GetResult()
        $buffer = New-Object byte[] 65536
        $text = New-Object System.Text.StringBuilder
        do {
            $received = $socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $cts.Token).GetAwaiter().GetResult()
            [void]$text.Append([System.Text.Encoding]::UTF8.GetString($buffer, 0, $received.Count))
        } while (-not $received.EndOfMessage)
        return $text.ToString() | ConvertFrom-Json
    }
    finally {
        $socket.Abort()
        $socket.Dispose()
        $cts.Dispose()
    }
}

function Invoke-PageEvaluate {
    param([string]$Expression)
    $reply = Invoke-Cdp -Method 'Runtime.evaluate' -Parameters @{ expression = $Expression; returnByValue = $true }
    if ($null -eq $reply.result -or $null -ne $reply.result.exceptionDetails) { throw 'Runtime.evaluate failed' }
    return $reply.result.result.value
}

# Story 7.29: booleans only about the tile named __NAME__, never its text. `\u00b7`, because Windows PowerShell reads this BOM-less file in the ANSI code page.
$ShellTileTemplate = @'
(() => {
  const tile = [...document.querySelectorAll('.tile')].find((t) => { const n = t.querySelector('.tile__name'); return !!n && n.textContent === __NAME__; });
  const line = tile ? tile.querySelector('.tile__line') : null;
  const text = line ? (line.textContent || '').trim() : '';
  return JSON.stringify({ found: !!tile, background: text.indexOf('W tle') === 0, titled: !!(line && line.querySelector('.tile__title')), untitled: text === 'W tle \u00b7 wstrzymane' });
})()
'@

function Read-ShellTile {
    # The Shell's page on $ShellCdpPort, one `Runtime.evaluate`, no `Runtime.enable`. $null when the port or the page does not answer.
    try {
        $client = New-Object System.Net.WebClient
        $client.Proxy = $null
        try { $json = $client.DownloadString("http://127.0.0.1:$ShellCdpPort/json/list") } finally { $client.Dispose() }
        $page = @(($json | ConvertFrom-Json) | Where-Object { $_.type -eq 'page' -and ([string]$_.url) -match ('^https?://' + [regex]::Escape($ShellHost) + '(/|$)') }) | Select-Object -First 1
        if ($null -eq $page) { return $null }
        $expression = $ShellTileTemplate.Replace('__NAME__', ($tileEntry.title | ConvertTo-Json -Compress))
        $reply = Invoke-Cdp -Method 'Runtime.evaluate' -Parameters @{ expression = $expression; returnByValue = $true } -WebSocket ([string]$page.webSocketDebuggerUrl)
        if ($null -eq $reply.result -or $null -ne $reply.result.exceptionDetails) { return $null }
        return [string]$reply.result.result.value | ConvertFrom-Json
    }
    catch { return $null }
}

function Wait-ShellTile {
    # Up to $Seconds for a read that fits; the last read either way, with `read` false when the Shell never answered.
    param([scriptblock]$Fits, [double]$Seconds = 5)
    $last = $null
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($Seconds)
    do {
        $now = Read-ShellTile
        if ($null -ne $now) { $last = $now; if (& $Fits $now) { break } }
        Start-Sleep -Milliseconds 200
    } while ([DateTimeOffset]::UtcNow -lt $deadline)
    if ($null -eq $last) { return @{ read = $false; found = $false; background = $false; titled = $false; untitled = $false } }
    return @{ read = $true; found = [bool]$last.found; background = [bool]$last.background; titled = [bool]$last.titled; untitled = [bool]$last.untitled }
}

function Test-TitleInFact {
    # The last `pagePlayback` among $Entries has a title. Only the boolean leaves here.
    param([object[]]$Entries)
    $fact = @($Entries | Where-Object { $_.msg -ceq 'pagePlayback' }) | Select-Object -Last 1
    return $null -ne $fact -and -not [string]::IsNullOrEmpty([string]$fact.data.title)
}

# Facts of the screen; the same selectors and rules as tools/check-netflix-playback.ps1. Only the verdict leaves this script.
$ScreenFactsExpression = @'
(function () {
  var path = location.pathname.replace(/^\/[a-z]{2}(-[a-z]{2})?(?=\/|$)/i, '') || '/';
  var gate = ['[data-uia="profile-gate-screen"]', '[data-uia="profile-selector"]', '.profiles-gate-container', '[data-uia="profile-choices-page"]', '.list-profiles', '[data-uia="profile-link"]', 'button[data-uia^="profile-selector+tile-"]'].some(function (s) { return !!document.querySelector(s); });
  var err = '';
  var errs = document.querySelectorAll('.nfp-fatal-error-view, .error-page, [data-uia*="error"], [class*="ErrorView"]');
  for (var i = 0; i < errs.length && !err; i++) { err = (errs[i].innerText || '').trim().slice(0, 400); }
  return JSON.stringify({
    path: path,
    hasProfileGate: gate,
    profileButtons: document.querySelectorAll('button[data-uia^="profile-selector+tile-"]').length,
    limitText: err,
    hasError: err.length > 0,
    hasLoginForm: !!document.querySelector('input[name="userLoginId"], [data-uia="login-page-container"], [data-uia="header-login-link"], input[data-uia="field-userLoginId"]'),
    cards: document.querySelectorAll('a[data-uia$="-card"]').length
  });
})()
'@

function Get-Screen {
    param([object]$Facts)
    # Escapes, not letters: Windows PowerShell reads this BOM-less file in the ANSI code page, and the Polish words would not match.
    $limitPattern = '(?i)too many (people|devices|screens)|more (devices|screens)|in use on (too many|another)|zbyt wiel\w* (os|urządz|ekran)|zbyt dużo (os|urządz|ekran)|limit (ekran\w*|urządzeń)'
    if ([string]$Facts.limitText -match $limitPattern) { return 'limit' }
    if ([string]$Facts.path -match '(?i)^/login' -or $Facts.hasLoginForm -eq $true) { return 'login' }
    if ($Facts.hasError -eq $true) { return 'error' }
    if ($Facts.hasProfileGate -eq $true) { return 'profiles' }
    if ([string]$Facts.path -match '(?i)^/browse') { return 'browse' }
    return 'other'
}

function Get-Facts {
    try { return (Invoke-PageEvaluate -Expression $ScreenFactsExpression) | ConvertFrom-Json } catch { return $null }
}

function Stop-IfBlocked {
    # Code 2 when the page says why a step cannot go on; anything else is for the caller.
    $facts = Get-Facts
    if ($null -eq $facts) { return }
    $screen = Get-Screen -Facts $facts
    if ($screen -eq 'limit') { Stop-NotApplicable 'the Netflix limit screen is showing: too many screens in use' }
    if ($screen -eq 'login') { Stop-NotApplicable 'no Netflix session in profiles\netflix: the copy shows the login page' }
}

function Wait-Browse {
    # To /browse with cards, on tile -Tile of the gate: its first click right after it appears did nothing when measured.
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($CardsSeconds)
    $clicks = 0
    $nextClick = [DateTimeOffset]::UtcNow
    $last = 'unread'
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        $facts = Get-Facts
        if ($null -eq $facts) { $last = 'unread'; Start-Sleep -Seconds 1; continue }
        $last = Get-Screen -Facts $facts
        if ($last -eq 'limit') { Stop-NotApplicable 'the Netflix limit screen is showing: too many screens in use' }
        if ($last -eq 'login') { Stop-NotApplicable 'no Netflix session in profiles\netflix: the copy shows the login page' }
        if ($last -eq 'browse' -and $facts.cards -gt 0) { Note "browse with $($facts.cards) cards, after $clicks gate clicks"; return $clicks }
        if ($facts.profileButtons -gt 0 -and [DateTimeOffset]::UtcNow -ge $nextClick) {
            if ($facts.profileButtons -le $Tile) { Stop-NotApplicable "the gate has $($facts.profileButtons) tiles, so no tile $Tile" }
            if ($clicks -ge $GateClicks) { Stop-NotApplicable "the profile gate is still showing after $GateClicks clicks" }
            try { [void](Invoke-PageEvaluate -Expression "(()=>{const b=document.querySelectorAll('button[data-uia^=""profile-selector+tile-""]')[$Tile];if(b)b.click();return !!b;})()") }
            catch { $last = 'unread'; Start-Sleep -Seconds 1; continue }
            $clicks++
            Note "gate click $clicks"
            $nextClick = [DateTimeOffset]::UtcNow.AddSeconds($GateClickSeconds)
            # Time for the page after the click, on top of the waiting for it.
            $deadline = [DateTimeOffset]::UtcNow.AddSeconds($CardsSeconds)
        }
        Start-Sleep -Seconds 1
    }
    Stop-NotApplicable "no cards within ${CardsSeconds}s (last screen: $last)"
}

function Get-Timestamp { param($Entry) return [DateTimeOffset]::Parse([string]$Entry.ts, [Globalization.CultureInfo]::InvariantCulture) }

function Assert-NoLimit {
    # A real `limit` is not a failure: the pause measurement can hold the plan's screens.
    param($App)
    if (@(Get-RunEntries -ProcessId $App.Id -Msg 'pageScreen' | Where-Object { $_.data.name -ceq 'limit' }).Count -ge 1) { Stop-NotApplicable 'limit was seen: too many screens in use' }
}

function Add-Secret {
    param([object]$Value)
    if ($null -eq $Value) { return }
    $text = [string]$Value
    if ($text.Length -ge 3) { [void]$secrets.Add($text) }
}

# Numbers and booleans only. `prompt`: the product's rule for a visible button, because OK clicks one instead of resuming.
$ProbeExpression = @'
(() => {
  const v = document.querySelector('video');
  const view = document.querySelector('[data-uia="watch-video"]');
  const prompts = view ? [...view.querySelectorAll('[data-uia^="player-skip-"], [data-uia^="next-episode-seamless-button"]')] : [];
  const prompt = prompts.some((b) => { const r = b.getBoundingClientRect(); return r.width > 0 && r.height > 0 && getComputedStyle(b).visibility !== 'hidden'; });
  const onWatch = /^(\/[a-z]{2}(-[a-z]{2})?)?\/watch\//i.test(location.pathname);
  return JSON.stringify({ video: !!v, paused: v ? v.paused : null, ended: v ? v.ended : null, t: v ? v.currentTime : null, d: v && Number.isFinite(v.duration) ? v.duration : null, readyState: v ? v.readyState : null, visibility: document.visibilityState, prompt: prompt, onWatch: onWatch, view: !!view });
})()
'@
# Step 9b (DW-230): what the new document says about its own load. Numbers, booleans and the visibility only: the path is compared in the page and never leaves it.
# `origin` is the epoch time of the navigation start, the rest are the navigation entry's times from it (0 until the phase has come).
$MoveDocumentExpression = @'
(() => {
  const nav = performance.getEntriesByType('navigation')[0] || {};
  const browse = /^(\/[a-z]{2}(-[a-z]{2})?)?\/browse(\/|$)/i.test(location.pathname);
  return JSON.stringify({ browse: browse, origin: performance.timeOrigin, responseStart: nav.responseStart || 0, domInteractive: nav.domInteractive || 0, member: !!document.querySelector('a[data-uia="nav-home"]'), visibility: document.visibilityState });
})()
'@
# The probe's own, never the product's: the undocumented player API, as in tools/check-netflix-playback.ps1, in milliseconds.
$SeekTemplate = @'
(() => { try { const v = window.netflix.appContext.state.playerApp.getAPI().videoPlayer; const ids = v.getAllPlayerSessionIds(); v.getVideoPlayerBySessionId(ids.find((i) => i.indexOf('watch') === 0) || ids[0]).seek(__MS__); return true; } catch (e) { return false; } })()
'@
# $TitleIdExpression (steps 2 and 9c2) is above Invoke-SelfTest, which runs it under node.
$PauseExpression = "(()=>{const v=document.querySelector('video');if(v)v.pause();return !!v;})()"
# The structure of web/page/drivers/netflix/fixtures/error.html with its placeholders, on top of the player. createElement, because Trusted Types can refuse innerHTML on a page.
$InsertErrorExpression = @'
(() => {
  const view = document.querySelector('[data-uia="watch-video"]');
  if (!view) return false;
  const make = (tag, className, parent, text) => { const e = document.createElement(tag); if (className) e.className = className; if (text) e.textContent = text; parent.appendChild(e); return e; };
  const root = make('div', 'watch-video--error-view', view);
  root.setAttribute('data-ms-check-error', '1');
  root.style.cssText = 'position:fixed;inset:0;z-index:2147483000;background:#000;color:#fff';
  const content = make('div', 'error-page--content', make('div', 'error-page player', root));
  make('h1', '', content, 'Akcja 3');
  make('div', 'error-page--content--body', content, 'Akcja 2');
  const link = make('a', '', make('div', 'error-page--content--buttons', content));
  link.href = '/';
  link.tabIndex = -1;
  make('button', '', link, 'Akcja 1').type = 'button';
  return true;
})()
'@
$ErrorViewExpression = "JSON.stringify((()=>{const b=document.querySelector('[data-ms-check-error] .error-page--content--buttons button');return {stayed:!!b,ring:!!b&&b.style.getPropertyValue('box-shadow')!==''};})())"
$RemoveErrorExpression = "(()=>{const e=document.querySelector('[data-ms-check-error]');if(e)e.remove();return !!e;})()"
$DropReloadMarkExpression = "sessionStorage.removeItem('ms-paused-reload');true"
$CardsExpression = "JSON.stringify([...document.querySelectorAll('a[data-uia=""progress-card""]')].map((a)=>new URL(a.href).searchParams.get('jbv')).filter(Boolean))"
# Step 9c2: a route in the same document, as a link in the page makes one. The path names a title, so the expression is never printed.
$SpaOpenTemplate = "(()=>{history.pushState(null,'',__PATH__);window.dispatchEvent(new PopStateEvent('popstate',{state:null}));return true;})()"

function Get-Probe { try { return (Invoke-PageEvaluate -Expression $ProbeExpression) | ConvertFrom-Json } catch { return $null } }
# Step 5b (ticket 13.9): the ring of the page and the bar, by the rules of `$WatchProbeTemplate` in tools/check-netflix-dpad/page-expressions.ps1. Numbers, booleans and the
# `data-uia` of the ring (a `control-*` or the `timeline`) only. The CSS of the ring comes from web/page/runtime/focus.ts, as in tools/check-netflix-dpad.ps1.
$BarProbeTemplate = @'
(() => {
  const want = (() => { const p = document.createElement('div'); p.style.setProperty('box-shadow', '__RING__'); return p.style.getPropertyValue('box-shadow'); })();
  const outer = [...document.querySelectorAll('[style*="box-shadow"]')].filter((c) => c.style.getPropertyValue('box-shadow') === want && c.style.getPropertyPriority('box-shadow') === 'important');
  const ringUia = outer.length === 1 && /^(control-|timeline$)/.test(outer[0].getAttribute('data-uia') || '') ? outer[0].getAttribute('data-uia') : null;
  const view = document.querySelector('[data-uia="watch-video"]');
  const barShown = !!view && [...view.querySelectorAll('[data-uia^="control-"]')].some((c) => { const r = c.getBoundingClientRect(); return c.isConnected && r.width > 0 && getComputedStyle(c).visibility !== 'hidden'; });
  return JSON.stringify({ rings: outer.length, ringUia: ringUia, barShown: barShown });
})()
'@
$focusSource = Join-Path $repoRoot 'web\page\runtime\focus.ts'
if (-not (Test-Path -LiteralPath $focusSource)) { Stop-CouldNotRun "$focusSource does not exist" }
$ringMatch = [regex]::Match((Get-Content -LiteralPath $focusSource -Raw -Encoding UTF8), "FOCUS_RING = '([^']+)'")
if (-not $ringMatch.Success) { Stop-CouldNotRun "no FOCUS_RING in $focusSource" }
$BarProbeExpression = $BarProbeTemplate.Replace('__RING__', $ringMatch.Groups[1].Value)
function Get-BarProbe { try { return (Invoke-PageEvaluate -Expression $BarProbeExpression) | ConvertFrom-Json } catch { return $null } }

function Open-Path {
    # A failed evaluate during a navigation is fine: the wait decides. The path can name a title, so it is not printed.
    param([string]$Path)
    $literal = $Path | ConvertTo-Json -Compress
    try { [void](Invoke-PageEvaluate -Expression "location.assign($literal)") } catch { Note 'location.assign failed during a navigation' }
}

function Go-Browse {
    param($App)
    Open-Path -Path '/browse'
    if (-not (Wait-For -Seconds $CardsSeconds -Condition { $facts = Get-Facts; $null -ne $facts -and (Get-Screen -Facts $facts) -eq 'browse' -and $facts.cards -gt 0 })) { Note 'no cards on /browse in time' }
    Assert-NoLimit -App $App
}

function Send-Wake {
    param([IntPtr]$Window)
    if (-not $native::PostMessage($Window, $WM_POWERBROADCAST, [IntPtr]$PBT_APMRESUMEAUTOMATIC, [IntPtr]::Zero)) { throw "PostMessage(WM_POWERBROADCAST) failed (Win32: $([System.Runtime.InteropServices.Marshal]::GetLastWin32Error()))." }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'synthetic-resume'; hwnd = $Window.ToInt64(); source = 'PBT_APMRESUMEAUTOMATIC'; synthetic = $true })
}

function Invoke-SwapPass {
    # One reload around one wake; $true when the commit fell between the end of the old session and the script of the new one.
    param($App, [IntPtr]$Window, [int]$LeadMs, [int]$Pass)
    $replacedMark = Get-Count -App $App -Msg 'cdpDocumentReplaced'
    $reconnects = @(Get-RunEntries -ProcessId $App.Id -Msg 'cdpReconnected' | Where-Object { $_.data.trigger -eq 'renewSession' }).Count
    $cts = New-Object System.Threading.CancellationTokenSource 10000
    $socket = New-Object System.Net.WebSockets.ClientWebSocket
    try {
        $socket.Options.Proxy = $null
        [void]$socket.ConnectAsync([Uri](Get-PageWebSocket), $cts.Token).GetAwaiter().GetResult()
        $request = @{ id = 1; method = 'Runtime.evaluate'; params = @{ expression = "setTimeout(()=>location.reload(),0);'sent'"; returnByValue = $true } } | ConvertTo-Json -Compress -Depth 5
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($request)
        [void]$socket.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $cts.Token).GetAwaiter().GetResult()
        # The reply proves the page ran it; closing earlier could drop the command.
        [void]$socket.ReceiveAsync([ArraySegment[byte]]::new((New-Object byte[] 65536)), $cts.Token).GetAwaiter().GetResult()
        if ($LeadMs -gt 0) { Start-Sleep -Milliseconds $LeadMs }
        Send-Wake -Window $Window
    }
    finally { $socket.Abort(); $socket.Dispose(); $cts.Dispose() }
    if (-not (Wait-For -Seconds 35 -Condition { @(Get-RunEntries -ProcessId $App.Id -Msg 'cdpReconnected' | Where-Object { $_.data.trigger -eq 'renewSession' }).Count -gt $reconnects })) { throw 'no cdpReconnected {trigger: renewSession} within 35 s' }
    $hit = Wait-For -Seconds 2 -Condition { (Get-Count -App $App -Msg 'cdpDocumentReplaced') -gt $replacedMark }
    Note ("swap pass {0}, reload {1} ms before the wake: hit {2}" -f $Pass, $LeadMs, $hit)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'swap-pass'; pass = $Pass; leadMs = $LeadMs; hit = $hit })
    return $hit
}

function Get-LoadedSamples {
    # Samples over $Seconds, of which the last $HoldSeconds count: a record of each for the evidence, and what was seen.
    param([int]$Seconds)
    $all = @()
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    while ($clock.Elapsed.TotalSeconds -lt $Seconds) {
        $now = Get-Probe
        if ($null -ne $now) { $all += @{ s = [math]::Round($clock.Elapsed.TotalSeconds, 1); video = $now.video; paused = $now.paused; t = $now.t; readyState = $now.readyState } }
        Start-Sleep -Milliseconds 500
    }
    return $all
}

function Test-Standing {
    # 5 s back on the tile with the video standing, and OK resumes it with no key. Returns the problems of both.
    param($App, [IntPtr]$Shell, [IntPtr]$Window, [string]$Step)
    $changesMark = Get-Count -App $App -Msg 'appStateChanged'
    Resume-FromTile -App $App -Shell $Shell -Window $Window -ChangesMark $changesMark
    $samples = @(Get-LoadedSamples -Seconds $HoldSeconds)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "$Step-return"; samples = $samples })
    Add-Problems (Get-LoadedHoldProblems -Samples $samples -Step "$Step-return")
    Save-Evidence -Stage "$Step-return" -Window $Window
    Test-OkResumes -App $App -Step $Step
}

function Test-OkResumes {
    # The video stands, and OK resumes it with no key.
    param($App, [string]$Step)

    # The player can take a moment to make its video after the window shows, and OK is for the video. DW-255: the record of the wait is in the evidence.
    $video = Wait-ResumeVideo -App $App -Step $Step
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "$Step-video"; step = $video })
    Note ("{0}: video {1}" -f $Step, ($video | ConvertTo-Json -Compress))
    $videoProblem = Get-ResumeVideoProblem -Step $Step -Record $video
    if ($null -ne $videoProblem) { Problem $videoProblem; return }
    $before = Get-Probe
    if ($null -eq $before -or $before.video -ne $true) { Problem "${Step}: the video was gone when OK was about to resume it"; return }
    if ($before.prompt -eq $true) { Stop-NotApplicable 'a skip or next-episode button is showing, so OK would click it instead of resuming' }
    if ($before.paused -ne $true) { Problem "${Step}: the video plays before OK" }
    $dispatchedMark = Get-Count -App $App -Msg 'trustedKeyDispatched'
    $deliveredMark = Get-Count -App $App -Msg 'pageActionDelivered'
    Note "injected OK, $Step"
    Send-Key -Vk $vks['ok']
    [void](Wait-For -Seconds 5 -Condition { $now = Get-Probe; $null -ne $now -and $now.paused -eq $false })
    [void](Wait-For -Seconds 10 -Condition { $now = Get-Probe; $null -ne $now -and [double]$now.t -gt ([double]$before.t + 0.5) })
    $resumed = Get-Probe
    [void](Wait-For -Seconds 3 -Condition { ((Get-Count -App $App -Msg 'pageActionDelivered') - $deliveredMark) -ge 1 })
    Start-Sleep -Milliseconds 500
    $resume = @{ paused = $resumed.paused; before = $before.t; after = $resumed.t; dispatched = (Get-Count -App $App -Msg 'trustedKeyDispatched') - $dispatchedMark; delivered = (Get-Count -App $App -Msg 'pageActionDelivered') - $deliveredMark }
    Note ("{0}: {1}" -f $Step, ($resume | ConvertTo-Json -Compress))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "$Step-resume"; step = $resume })
    Add-Problems (Get-ResumeProblems -Step $resume)
}

function Get-ErrorScreens { param($App) return @(Get-RunEntries -ProcessId $App.Id -Msg 'pageScreen' | Where-Object { $_.data.name -ceq 'error' }).Count }

function Invoke-PageErrorReload {
    # Steps 8c and 8e: the error view on the title, the new document at the same address, and its samples. Returns what Get-PageErrorProblems scores and the last samples.
    # The address stays in this function: only the comparison leaves it.
    param($App, [string]$Step)
    $before = Get-Probe
    if ($null -eq $before -or $before.video -ne $true) { throw "${Step}: no video before the error view" }
    $mark = 'ms' + [Guid]::NewGuid().ToString('N')
    [void](Invoke-PageEvaluate -Expression "document.documentElement.setAttribute('data-$mark','1');true")
    $here = Invoke-PageEvaluate -Expression 'location.pathname'
    Add-Secret $here
    # A parameter makes the old address differ from the reload's, and only then `location.assign` adds an entry where `location.replace` does not.
    [void](Invoke-PageEvaluate -Expression "history.replaceState(history.state,'',location.pathname+'?ms=1');true")
    $historyBefore = [int](Invoke-PageEvaluate -Expression 'history.length')
    $hellosMark = Get-Count -App $App -Msg 'pageHello'
    $screensMark = Get-ErrorScreens -App $App
    if ((Invoke-PageEvaluate -Expression $InsertErrorExpression) -ne $true) { throw "${Step}: no player to put the error view in" }
    Note "${Step}: the error view went in"
    [void](Wait-For -Seconds 30 -Condition { (Get-Count -App $App -Msg 'pageHello') -gt $hellosMark })
    $newDocument = Wait-For -Seconds 15 -Condition { try { (Invoke-PageEvaluate -Expression "!document.documentElement.hasAttribute('data-$mark')") -eq $true } catch { $false } }
    $there = try { Invoke-PageEvaluate -Expression 'location.pathname' } catch { $null }
    $historyDelta = try { [int](Invoke-PageEvaluate -Expression 'history.length') - $historyBefore } catch { $null }
    $all = @(Get-LoadedSamples -Seconds $ReloadWatchSeconds)
    $last = @($all | Where-Object { $_.s -ge ($ReloadWatchSeconds - $HoldSeconds) })
    $standing = @($last | Where-Object { $_.video -eq $true })
    $drift = if ($standing.Count -gt 0) { [math]::Round([double]$standing[$standing.Count - 1].t - [double]$before.t, 2) } else { $null }
    $caught = @($all | Where-Object { $_.video -eq $true -and $_.paused -eq $false }).Count
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Step; samples = $all; driftSeconds = $drift; caughtPlaying = $caught })
    return @{
        last = $last
        step = @{ screens = (Get-ErrorScreens -App $App) - $screensMark; hellos = (Get-Count -App $App -Msg 'pageHello') - $hellosMark; newDocument = $newDocument; samePath = $there -ceq $here; historyDelta = $historyDelta; drift = $drift; caught = $caught; samples = $all.Count }
    }
}

function Get-KeyCode {
    # The code of $Kind in input.json: the keyboard entry ("*") first, because keybd_event has no remote device.
    param([string]$Kind)
    foreach ($device in @($inputConfig.devices | Sort-Object { if ($_.signature -eq '*') { 0 } else { 1 } })) {
        foreach ($property in $device.keys.PSObject.Properties) {
            if ($property.Value -eq $Kind) { return [byte][Convert]::ToInt32($property.Name, 16) }
        }
    }
    return $null
}

function Get-StateChange {
    # The first state change of this tile after $Mark, as `from>to`, or an empty string.
    param($App, [int]$Mark)
    $entry = @(Get-RunEntries -ProcessId $App.Id -Msg 'appStateChanged' | Select-Object -Skip $Mark | Where-Object { $_.data.appId -eq $AppId }) | Select-Object -First 1
    if ($null -eq $entry) { return '' }
    return ('{0}>{1}' -f $entry.data.from, $entry.data.to).ToLowerInvariant()
}

function Find-Index {
    # The position of the first entry that fits, or -1. The log order is the order of the writes.
    param([object[]]$Entries, [scriptblock]$Filter, [int]$From = 0)
    for ($i = $From; $i -lt $Entries.Count; $i++) {
        $_entry = $Entries[$i]
        if (& $Filter $_entry) { return $i }
    }
    return -1
}

function Test-MuteEntry { param($Entry) return $Entry.msg -ceq 'audioRuleApplied' -and $Entry.data.muted -eq $true }

function Test-MinimizeEntry { param($Entry) return $Entry.msg -ceq 'windowCommand' -and $Entry.data.type -ceq 'MinimizeWindow' }

function Test-ShowShellEntry { param($Entry) return $Entry.msg -ceq 'windowCommand' -and $Entry.data.type -ceq 'ShowShell' }

function Test-ActivateEntry { param($Entry) return $Entry.msg -ceq 'windowCommand' -and $Entry.data.type -ceq 'ActivateWindow' }

function Wait-Hidden {
    # After Home: the state change and the two executed commands.
    param($App, [int]$EntriesMark, [int]$ChangesMark, [double]$Seconds = 5)
    return Wait-For -Seconds $Seconds -Condition {
        $after = @(Get-RunEntries -ProcessId $App.Id | Select-Object -Skip $EntriesMark)
        (Get-StateChange -App $App -Mark $ChangesMark) -ceq 'foreground>background' -and (Find-Index -Entries $after -Filter { param($e) Test-MuteEntry $e }) -ge 0 -and (Find-Index -Entries $after -Filter { param($e) Test-MinimizeEntry $e }) -ge 0
    }
}

function Resume-FromTile {
    # OK on the shell, the tile comes back on top.
    param($App, [IntPtr]$Shell, [IntPtr]$Window, [int]$ChangesMark)
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $Shell.ToInt64() })) { Problem "return: the shell is not on top before OK: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    Start-Sleep -Milliseconds 300
    Note 'injected OK on the tile'
    Send-Key -Vk $vks['ok']
    if (-not (Wait-For -Seconds 8 -Condition { @(Get-RunEntries -ProcessId $App.Id -Msg 'appStateChanged' | Select-Object -Skip $ChangesMark | Where-Object { $_.data.appId -eq $AppId -and ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() -eq 'background>foreground' }).Count -ge 1 })) { throw 'return: no appStateChanged background>foreground within 8 s' }
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $Window.ToInt64() -and -not $native::IsIconic($Window) })) { throw "return: the app window is not on top: $((Get-Foreground) | ConvertTo-Json -Compress)" }
}

function Open-TileMenu {
    # Long OK on the tile with the shell on top, and Zamknij with -OnClose. The screenshot shows the item in focus.
    param($App, [string]$Stage, [switch]$OnClose)
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $shell.ToInt64() })) { throw "${Stage}: the shell is not on top before the AppMenu: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    Start-Sleep -Milliseconds 300
    $mark = @(Get-RunEntries -ProcessId $App.Id -Msg 'action').Count
    Note 'injected long OK on the tile'
    Send-Key -Vk $vks['ok'] -HoldMs ($LongPressMs + 300)
    if (-not (Wait-For -Seconds 3 -Condition { @(Get-RunEntries -ProcessId $App.Id -Msg 'action' | Select-Object -Skip $mark | Where-Object { $_.data.kind -ceq 'ok' -and $_.data.phase -ceq 'long' }).Count -ge 1 })) { throw "${Stage}: no action {ok, long}" }
    Start-Sleep -Milliseconds 500
    if ($OnClose) {
        Note 'injected down in the AppMenu'
        Send-Key -Vk $vks['down']
        Start-Sleep -Milliseconds 500
    }
    Save-Evidence -Stage $Stage -Window $window
}

function Get-TileChanges {
    # The state changes of this tile after a log position, as `from>to`, in order.
    param([object[]]$Entries)
    return @($Entries | Where-Object { $_.msg -ceq 'appStateChanged' -and $_.data.appId -eq $AppId } | ForEach-Object { '{0}>{1}' -f (Get-StateName $_.data.from), (Get-StateName $_.data.to) })
}

function Get-StateName {
    # The log has the state as a camelCase name, or a pascalCase one from an older writer.
    param([string]$Name)
    return $Name.Substring(0, 1).ToLowerInvariant() + $Name.Substring(1)
}

function Get-CloseMs {
    # Milliseconds from the decision (this tile's first state change after the choice) to `closeResolved`; -1 with no entry.
    param([object[]]$Entries)
    $decision = @($Entries | Where-Object { $_.msg -ceq 'appStateChanged' -and $_.data.appId -eq $AppId }) | Select-Object -First 1
    $resolved = @($Entries | Where-Object { $_.msg -ceq 'closeResolved' }) | Select-Object -First 1
    if ($null -eq $decision -or $null -eq $resolved) { return -1 }
    return [math]::Round(((Get-Timestamp $resolved) - (Get-Timestamp $decision)).TotalMilliseconds)
}

function Start-BusyPage {
    # The page's thread busy for $Ms in the evaluate itself, so a throttled timer of the hidden window cannot delay it. Nothing waits for the reply: it comes when the thread is free.
    param([int]$Ms)
    $cts = New-Object System.Threading.CancellationTokenSource 10000
    $socket = New-Object System.Net.WebSockets.ClientWebSocket
    try {
        $socket.Options.Proxy = $null
        [void]$socket.ConnectAsync([Uri](Get-PageWebSocket), $cts.Token).GetAwaiter().GetResult()
        $request = @{ id = 1; method = 'Runtime.evaluate'; params = @{ expression = "(()=>{const e=performance.now()+$Ms;while(performance.now()<e);return true;})()"; returnByValue = $true } } | ConvertTo-Json -Compress -Depth 5
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($request)
        [void]$socket.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $cts.Token).GetAwaiter().GetResult()
        Start-Sleep -Milliseconds 200
    }
    finally { $socket.Abort(); $socket.Dispose(); $cts.Dispose() }
}

# --- Preflight. ---
if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun "MediaStation.exe not found: $MediaStation - publish Release first." -StepReason 'no-build' }
$publishDir = Split-Path -Parent $MediaStation
if (-not (Test-Path -LiteralPath (Join-Path $publishDir 'page\runtime.js'))) { Stop-CouldNotRun "the publish has no page\runtime.js next to $MediaStation" }
if (-not (Test-Path -LiteralPath (Join-Path $publishDir "page\drivers\$Service\manifest.json"))) { Stop-CouldNotRun "the publish has no manifest of the $Service driver" }
if (-not (Test-Path -LiteralPath $appsPath)) { Stop-CouldNotRun "$appsPath does not exist" }
if (-not (Test-Path -LiteralPath $inputPath)) { Stop-CouldNotRun "$inputPath does not exist" }
# The wait can be long, so the checks of what it may overwrite come after it.
$lockReason = Wait-ForegroundLock
if ($lockReason) { Stop-CouldNotRun $lockReason -StepReason 'lock' }
if (-not (Test-Path -LiteralPath $sourceProfile)) { Stop-CouldNotRun "no profile to copy: $sourceProfile" -StepReason 'no-profile' }
if (@(Get-BrowserProcesses | Where-Object { Test-UsesProfile -CommandLine $_.CommandLine -Dir $sourceProfile }).Count -gt 0) { Stop-CouldNotRun "$sourceProfile is in use; close its browser and retry" -StepReason 'busy' }
if (Test-Path -LiteralPath $backupPath) { Stop-CouldNotRun "an orphaned $backupPath exists; put it back as apps.json (or delete it) and retry" }
if (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun 'MediaStation is already running; close it and retry' -StepReason 'busy' }
if (@(Get-NetTCPConnection -LocalPort $CdpPort -State Listen -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun "port $CdpPort is already listening; free it and retry" -StepReason 'busy' }
if (@(Get-NetTCPConnection -LocalPort $ShellCdpPort -State Listen -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun "port $ShellCdpPort is already listening; free it and retry" -StepReason 'busy' }
if (-not [string]::IsNullOrEmpty([Environment]::GetEnvironmentVariable($ShellArgumentsVariable))) { Stop-CouldNotRun "$ShellArgumentsVariable is already set; this check sets it for the Shell itself" }

$inputConfig = Get-Content -LiteralPath $inputPath -Raw -Encoding UTF8 | ConvertFrom-Json
$vks = @{}
foreach ($kind in 'ok', 'home', 'down', 'right', 'back') {
    $vks[$kind] = Get-KeyCode -Kind $kind
    if ($null -eq $vks[$kind]) { Stop-CouldNotRun "input.json has no key for $kind" }
}
$LongPressMs = if ($null -ne $inputConfig.timing -and $null -ne $inputConfig.timing.longPressMs) { [int]$inputConfig.timing.longPressMs } else { 600 }

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$machine = [ordered]@{ computer = $env:COMPUTERNAME; board = (Get-CimInstance Win32_BaseBoard).Product; model = (Get-CimInstance Win32_ComputerSystem).Model; browser = $Browser }
Note ('machine ' + ($machine | ConvertTo-Json -Compress))
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'machine'; machine = $machine })

$tileEntry = [ordered]@{ type = 'web'; id = $AppId; category = 'video'; title = 'Netflix pause check'; icon = 'netflix.png'; service = $Service; browser = $Browser; cdpPort = $CdpPort }
$app = $null
$startPosition = $null
$accountStart = $null
$chosenCard = $null
$chosenVisited = $null
$chosenDuration = $null
# The episode id of step 2's `watch` session: a secret, kept in this variable only.
$chosenId = $null
# When $startOther is true, $startPosition is another title of step 9c2 (Invoke-OtherTitleWayBack sets them), and $startLength its length.
$startLength = $null
$startOther = $false
$homeTile = $null
$browseStep = $null
$browseGaps = @()
$summary = $null
$barHomeStep = $null
$hungRan = $false
try {
    Start-StepPart -Id 'setup'
    Note "install copy $installApp"
    [void](New-Item -ItemType Directory -Path $installRoot -Force)
    Copy-Item -LiteralPath $publishDir -Destination $installApp -Recurse -Force

    Remove-TestProfile
    Note 'copying profiles\netflix'
    Copy-Profile

    Copy-Item -LiteralPath $appsPath -Destination $backupPath -Force
    Set-Content -LiteralPath $appsPath -Value (@{ apps = @($tileEntry) } | ConvertTo-Json -Depth 5) -Encoding UTF8
    Remove-Item Env:\MEDIASTATION_DEV_HARNESS -ErrorAction SilentlyContinue
    Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue

    Complete-StepPart -Id 'setup'
    Start-StepPart -Id '1'
    # 1. Start.
    Note '=== 1. start ==='
    # Story 7.29: the Shell's WebView2 reads the variable when it makes its environment; Start-Run removes it once the process has its copy.
    [Environment]::SetEnvironmentVariable($ShellArgumentsVariable, "--remote-debugging-port=$ShellCdpPort")
    Start-Run -Exe (Join-Path $installApp (Split-Path -Leaf $MediaStation))
    Start-Sleep -Seconds 2
    $shell = Get-ShellHandle -App $app
    Set-Front -Handle $shell
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $shell.ToInt64() })) { throw "the shell is not in the foreground, so no key goes out: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    Start-Sleep -Milliseconds 800
    Note 'injected OK'
    Send-Key -Vk $vks['ok']
    if (-not (Wait-For -Seconds 30 -Condition { (Get-Count -App $app -Msg 'appWindowAttached') -ge 1 })) { throw 'no appWindowAttached within 30s' }
    if (-not (Wait-For -Seconds $HelloSeconds -Condition { (Get-Count -App $app -Msg 'pageHello') -ge 1 })) { throw "no pageHello within ${HelloSeconds}s: the bundle or the bridge is broken" }
    if (-not (Wait-For -Seconds 15 -Condition { (Get-Count -App $app -Msg 'cdpConnected') -ge 1 })) { throw 'no cdpConnected within 15s' }
    $window = [IntPtr]([int64](Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached' | Select-Object -First 1).data.hwnd)
    Set-Front -Handle $window
    # The tile's Edge inherits the app's environment; the Shell's port in its command line would make this check change the product it checks.
    $tileHasShellPort = @(Get-ProfileProcesses | Where-Object { $_.CommandLine -match ('--remote-debugging-port=' + $ShellCdpPort + '(\D|$)') }).Count -gt 0
    $shellAnswers = $null -ne (Read-ShellTile)
    Note ("shell read: answers {0}, the tile's Edge has the Shell's port {1}" -f $shellAnswers, $tileHasShellPort)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'shell-read'; port = $ShellCdpPort; answers = $shellAnswers; tileHasShellPort = $tileHasShellPort })
    if ($tileHasShellPort) { Problem "the tile's Edge got --remote-debugging-port=$ShellCdpPort from $ShellArgumentsVariable" }

    $gateClicksUsed = Wait-Browse
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'browse'; tile = $Tile; gateClicks = $gateClicksUsed })
    Assert-NoLimit -App $app

    # The rows of cards are drawn after the page.
    [void](Wait-For -Seconds 15 -Condition { try { [int](Invoke-PageEvaluate -Expression "document.querySelectorAll('a[data-uia=""progress-card""]').length") -ge 1 } catch { $false } })
    $cards = @((Invoke-PageEvaluate -Expression $CardsExpression) | ConvertFrom-Json | ForEach-Object { $_ } | Select-Object -Unique)
    foreach ($card in $cards) { Add-Secret $card }
    Note ("{0} different progress cards" -f $cards.Count)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'cards'; progressCards = $cards.Count })
    if ($cards.Count -eq 0) { Stop-NotApplicable 'no progress-card on /browse, so no title starts' }

    Complete-StepPart -Id '1'
    Start-StepPart -Id '2'
    # 2. A title that plays, with room left and a start position that can go back.
    Note '=== 2. the episode plays ==='
    $visited = 0
    foreach ($card in $cards) {
        if ($visited -ge $MaxTitles) { break }
        $visited++
        Open-Path -Path "/watch/$card"
        $playing = Wait-For -Seconds $PlayingSeconds -Condition { Assert-NoLimit -App $app; $probe = Get-Probe; $null -ne $probe -and $probe.readyState -ge 3 -and $probe.paused -eq $false -and $null -ne $probe.d -and [double]$probe.d -gt 0 }
        $probe = Get-Probe
        if (-not $playing -or $null -eq $probe) {
            Stop-IfBlocked
            Note ("title {0}: not playing within {1} s" -f $visited, $PlayingSeconds)
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'title'; visited = $visited; playing = $false })
            try { [void](Invoke-PageEvaluate -Expression $PauseExpression) } catch { Note 'pause failed' }
            Go-Browse -App $app
            continue
        }

        $start = [double]$probe.t
        $room = [double]$probe.d - $start
        # A start near 0 on a progress card is a position not read yet, and the way back would send the real account there.
        $usable = $room -ge $RoomSeconds -and $start -ge 5 -and $probe.prompt -ne $true
        Note ("title {0}: {1} s left, position known {2}, no button {3}" -f $visited, [math]::Round($room), ($start -ge 5), ($probe.prompt -ne $true))
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'title'; visited = $visited; playing = $true; usable = $usable; roomSeconds = [math]::Round($room); readyState = $probe.readyState })
        if (-not $usable) {
            try { [void](Invoke-PageEvaluate -Expression $PauseExpression) } catch { Note 'pause failed' }
            Go-Browse -App $app
            continue
        }

        $startPosition = $start
        $chosenCard = $card
        $chosenVisited = $visited
        $chosenDuration = ConvertTo-TitleLength -Value $probe.d
        # Step 9c2 tells the title by this id; it names a title, so it stays a secret and is never written.
        $chosenId = Get-TitleId
        Add-Secret $chosenId
        Note ("title {0}: episode id read {1}" -f $visited, ($null -ne $chosenId))
        break
    }
    if ($null -eq $startPosition) { Stop-NotApplicable "no title with $RoomSeconds s left and a known position among $visited progress cards" }
    if (-not (Wait-For -Seconds 10 -Condition { $now = Get-Probe; $null -ne $now -and [double]$now.t -gt ($startPosition + 0.2) })) { Stop-IfBlocked; throw 't does not grow while the title plays' }
    Set-Front -Handle $window
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() })) { throw 'the app window is not on top before Home' }

    Complete-StepPart -Id '2'
    Start-StepPart -Id '3'
    # 3. Home.
    Note '=== 3. Home ==='
    $entriesMark = @(Get-RunEntries -ProcessId $app.Id).Count
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    Note 'injected home'
    Send-Key -Vk $vks['home']
    $hidden = Wait-Hidden -App $app -EntriesMark $entriesMark -ChangesMark $changesMark
    if (-not $hidden) { Note 'home: the state change, mute and minimize did not all come within 5 s' }
    [void](Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $shell.ToInt64() })
    [void](Wait-For -Seconds 3 -Condition { $now = Get-Probe; $null -ne $now -and $now.paused -eq $true })
    $homeProbe = Get-Probe
    $after = @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $entriesMark)
    $resolved = @($after | Where-Object { $_.msg -ceq 'pauseResolved' }) | Select-Object -First 1
    $homeStep = @{
        shellOnTop = (Get-Foreground).hwnd -eq $shell.ToInt64()
        state = Get-StateChange -App $app -Mark $changesMark
        paused = if ($null -ne $homeProbe) { $homeProbe.paused } else { $null }
        outcome = if ($null -ne $resolved) { [string]$resolved.data.outcome } else { '' }
        resolvedAt = Find-Index -Entries $after -Filter { param($e) $e.msg -ceq 'pauseResolved' }
        muteAt = Find-Index -Entries $after -Filter { param($e) Test-MuteEntry $e }
        minimizeAt = Find-Index -Entries $after -Filter { param($e) Test-MinimizeEntry $e }
    }
    Note ("home: {0}" -f ($homeStep | ConvertTo-Json -Compress))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'home'; step = $homeStep; visibility = $homeProbe.visibility })
    Add-Problems (Get-HomeProblems -Step $homeStep)
    # Story 7.29, the counter-case of step 9c2: a fact with a title before Home puts it on the tile, so the read there is not vacuous.
    $homeTile = Wait-ShellTile -Fits { param($t) $t.titled -eq $true }
    $homeTile.titleBefore = Test-TitleInFact -Entries @(Get-RunEntries -ProcessId $app.Id | Select-Object -First $entriesMark)
    Note ("shell tile after Home: {0}" -f ($homeTile | ConvertTo-Json -Compress))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'shell-tile-home'; tile = $homeTile })
    Add-Problems (Get-ShellTileProblems -Step $homeTile -Kind 'home')
    Save-Evidence -Stage 'shell' -Window $window

    Complete-StepPart -Id '3'
    Start-StepPart -Id '4'
    # 4. Back from the tile: nothing starts on its own.
    Note '=== 4. back from the tile ==='
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    Resume-FromTile -App $app -Shell $shell -Window $window -ChangesMark $changesMark
    $samples = New-Object System.Collections.Generic.List[object]
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    while ($clock.Elapsed.TotalSeconds -lt $HoldSeconds) {
        $now = Get-Probe
        if ($null -ne $now) { $samples.Add(@{ paused = $now.paused; t = $now.t }) }
        Start-Sleep -Milliseconds 500
    }
    $heldFor = [math]::Round($clock.Elapsed.TotalSeconds, 2)
    Note ("return: {0} samples over {1} s, t {2} to {3}" -f $samples.Count, $heldFor, $samples[0].t, $samples[$samples.Count - 1].t)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'return'; seconds = $heldFor; samples = $samples.ToArray() })
    Add-Problems (Get-HoldProblems -Samples $samples.ToArray() -Seconds $heldFor)
    Save-Evidence -Stage 'paused-player' -Window $window

    Complete-StepPart -Id '4'
    Start-StepPart -Id '5'
    # 5. OK resumes.
    Note '=== 5. OK ==='
    $before = Get-Probe
    if ($null -eq $before) { throw 'resume: no probe before OK' }
    if ($before.prompt -eq $true) { Stop-NotApplicable 'a skip or next-episode button is showing, so OK would click it instead of resuming' }
    $dispatchedMark = Get-Count -App $app -Msg 'trustedKeyDispatched'
    $deliveredMark = Get-Count -App $app -Msg 'pageActionDelivered'
    Note 'injected OK on the paused video'
    Send-Key -Vk $vks['ok']
    [void](Wait-For -Seconds 5 -Condition { $now = Get-Probe; $null -ne $now -and $now.paused -eq $false })
    [void](Wait-For -Seconds 10 -Condition { $now = Get-Probe; $null -ne $now -and [double]$now.t -gt ([double]$before.t + 0.5) })
    $resumed = Get-Probe
    # The delivery entry can come after the page acted, and a late key would come with it.
    [void](Wait-For -Seconds 3 -Condition { ((Get-Count -App $app -Msg 'pageActionDelivered') - $deliveredMark) -ge 1 })
    Start-Sleep -Milliseconds 500
    $resumeStep = @{ paused = $resumed.paused; before = $before.t; after = $resumed.t; dispatched = (Get-Count -App $app -Msg 'trustedKeyDispatched') - $dispatchedMark; delivered = (Get-Count -App $app -Msg 'pageActionDelivered') - $deliveredMark }
    Note ("resume: {0}" -f ($resumeStep | ConvertTo-Json -Compress))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'resume'; step = $resumeStep })
    Add-Problems (Get-ResumeProblems -Step $resumeStep)
    Assert-NoLimit -App $app

    # The next OK is the player's own toggle, and the one after it goes through `video.play()` again.
    Note '=== 5. the next two OKs ==='
    $playing = Get-Probe
    if ($null -eq $playing) { throw 'toggle: no probe before OK' }
    if ($playing.prompt -eq $true) { Stop-NotApplicable 'a skip or next-episode button is showing, so OK would click it instead of pausing' }
    $dispatchedMark = Get-Count -App $app -Msg 'trustedKeyDispatched'
    Note 'injected OK on the playing video'
    Send-Key -Vk $vks['ok']
    [void](Wait-For -Seconds 5 -Condition { $now = Get-Probe; $null -ne $now -and $now.paused -eq $true })
    $stopped = Get-Probe
    [void](Wait-For -Seconds 3 -Condition { ((Get-Count -App $app -Msg 'trustedKeyDispatched') - $dispatchedMark) -ge 1 })
    Start-Sleep -Milliseconds 500
    $stopKeys = (Get-Count -App $app -Msg 'trustedKeyDispatched') - $dispatchedMark
    $standing = Get-Probe
    Note 'injected OK on the paused video'
    Send-Key -Vk $vks['ok']
    [void](Wait-For -Seconds 5 -Condition { $now = Get-Probe; $null -ne $now -and $now.paused -eq $false })
    [void](Wait-For -Seconds 10 -Condition { $now = Get-Probe; $null -ne $now -and [double]$now.t -gt ([double]$standing.t + 0.5) })
    $started = Get-Probe
    Start-Sleep -Milliseconds 500
    $toggleStep = @{ stopped = $stopped.paused; stopKeys = $stopKeys; started = $started.paused; before = $standing.t; after = $started.t; startKeys = (Get-Count -App $app -Msg 'trustedKeyDispatched') - $dispatchedMark - $stopKeys }
    Note ("toggle: {0}" -f ($toggleStep | ConvertTo-Json -Compress))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'toggle'; step = $toggleStep })
    Add-Problems (Get-ToggleProblems -Step $toggleStep)
    $script:toggleRan = $true
    Assert-NoLimit -App $app

    Complete-StepPart -Id '5'
    Start-StepPart -Id '5b'
    # 5b. Home with the control bar shown (W8, ticket 13.9): the driver drops the bar with `onPause`, so the return finds the episode paused with no bar and no ring.
    Note '=== 5b. Home with the bar shown ==='
    $barHomeStep = [ordered]@{ ran = $false; reason = '' }
    $barPlaying = Get-Probe
    if ($null -eq $barPlaying) { throw 'bar home: no probe before down' }
    if ($barPlaying.prompt -eq $true) { $barHomeStep.reason = 'a skip or next-episode button is showing, so OK after the return would click it' }
    elseif ($barPlaying.paused -ne $false) { $barHomeStep.reason = 'the video is not playing, so down has no bar to show over it' }
    else {
        Note 'injected down on the playing video'
        Send-Key -Vk $vks['down']
        $barUp = Wait-For -Seconds 3 -Condition { $bar = Get-BarProbe; $null -ne $bar -and $bar.barShown -eq $true -and $bar.rings -eq 1 -and ([string]$bar.ringUia).StartsWith('control-play-pause-', [StringComparison]::Ordinal) }
        $barBefore = Get-BarProbe
        if (-not $barUp) {
            $barHomeStep.reason = 'down did not show the bar with the ring on play/pause'
            Problem "bar home: within 3 s no ring on play/pause with the bar shown: ring on '$(if ($null -ne $barBefore) { $barBefore.ringUia })', outer rings $(if ($null -ne $barBefore) { $barBefore.rings }), bar shown $(if ($null -ne $barBefore) { $barBefore.barShown })"
        }
        else {
            $entriesMark = @(Get-RunEntries -ProcessId $app.Id).Count
            $changesMark = Get-Count -App $app -Msg 'appStateChanged'
            $dispatchedMark = Get-Count -App $app -Msg 'trustedKeyDispatched'
            Note 'injected home, the bar is shown'
            Send-Key -Vk $vks['home']
            if (-not (Wait-Hidden -App $app -EntriesMark $entriesMark -ChangesMark $changesMark)) { Note 'bar home: the state change, mute and minimize did not all come within 5 s' }
            [void](Wait-For -Seconds 3 -Condition { $now = Get-Probe; $null -ne $now -and $now.paused -eq $true })
            $barHomeProbe = Get-Probe
            $barAfterHome = @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $entriesMark)
            $barResolved = @($barAfterHome | Where-Object { $_.msg -ceq 'pauseResolved' }) | Select-Object -First 1
            Resume-FromTile -App $app -Shell $shell -Window $window -ChangesMark $changesMark
            $barSamples = New-Object System.Collections.Generic.List[object]
            $barClock = [System.Diagnostics.Stopwatch]::StartNew()
            while ($barClock.Elapsed.TotalSeconds -lt $HoldSeconds) {
                $now = Get-Probe
                $bar = Get-BarProbe
                if ($null -ne $now -and $null -ne $bar) { $barSamples.Add(@{ paused = $now.paused; rings = $bar.rings; barShown = $bar.barShown }) }
                Start-Sleep -Milliseconds 500
            }
            $barOkBefore = Get-Probe
            if ($null -eq $barOkBefore) { throw 'bar home: no probe before OK' }
            if ($barOkBefore.prompt -eq $true) { Stop-NotApplicable 'a skip or next-episode button is showing, so OK would click it instead of resuming' }
            Note 'injected OK on the paused video'
            Send-Key -Vk $vks['ok']
            [void](Wait-For -Seconds 5 -Condition { $now = Get-Probe; $null -ne $now -and $now.paused -eq $false })
            [void](Wait-For -Seconds 10 -Condition { $now = Get-Probe; $null -ne $now -and [double]$now.t -gt ([double]$barOkBefore.t + 0.5) })
            $barOkAfter = Get-Probe
            Start-Sleep -Milliseconds 500
            $barHomeStep = [ordered]@{
                ran = $true
                reason = ''
                ringBefore = [string]$barBefore.ringUia
                barShownBefore = [bool]$barBefore.barShown
                pausedAtHome = if ($null -ne $barHomeProbe) { $barHomeProbe.paused } else { $null }
                outcome = if ($null -ne $barResolved) { [string]$barResolved.data.outcome } else { '' }
                samples = $barSamples.ToArray()
                resumedPaused = if ($null -ne $barOkAfter) { $barOkAfter.paused } else { $null }
                before = $barOkBefore.t
                after = if ($null -ne $barOkAfter) { $barOkAfter.t } else { $null }
                dispatched = (Get-Count -App $app -Msg 'trustedKeyDispatched') - $dispatchedMark
            }
            Add-Problems (Get-BarHomeProblems -Step $barHomeStep)
            $script:barHomeRan = $true
        }
    }
    Note ("bar home: {0}" -f ($barHomeStep | ConvertTo-Json -Compress -Depth 4))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'bar-home'; step = $barHomeStep })
    Assert-NoLimit -App $app

    Complete-StepPart -Id '5b'
    if (-not $script:barHomeRan) { Save-StepResult -Id '5b' -Result (Get-BarHomeResult -Reason $barHomeStep.reason) }
    Start-StepPart -Id '6'
    # 6. A hung page does not hold the shell, and the deadline hides the window.
    Note '=== 6. a hung page ==='
    $entriesMark = @(Get-RunEntries -ProcessId $app.Id).Count
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    [void](Invoke-PageEvaluate -Expression "setTimeout(()=>{const e=performance.now()+$BusyMs;while(performance.now()<e);},0);true")
    Start-Sleep -Milliseconds 100
    Note 'injected home, the page is busy'
    $hungRan = $true
    Send-Key -Vk $vks['home']
    if (-not (Wait-Hidden -App $app -EntriesMark $entriesMark -ChangesMark $changesMark)) { Note 'hung page: the state change, mute and minimize did not all come within 5 s' }
    $stale = Wait-For -Seconds 8 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'pauseResolved' | Where-Object { $_.data.outcome -ceq 'staleAnswer' }).Count -ge 1 }
    [void](Wait-For -Seconds 3 -Condition { $now = Get-Probe; $null -ne $now -and $now.paused -eq $true })
    $hungProbe = Get-Probe
    $after = @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $entriesMark)
    $homeAction = @($after | Where-Object { $_.msg -ceq 'action' -and $_.data.kind -ceq 'home' }) | Select-Object -First 1
    if ($null -eq $homeAction) { throw 'hung page: no action entry of Home' }
    $at = Get-Timestamp $homeAction
    $since = { param([int]$Index) if ($Index -lt 0) { -1 } else { [math]::Round(((Get-Timestamp $after[$Index]) - $at).TotalMilliseconds) } }
    $stateEntry = @($after | Where-Object { $_.msg -ceq 'appStateChanged' -and $_.data.appId -eq $AppId }) | Select-Object -First 1
    $resolved = @($after | Where-Object { $_.msg -ceq 'pauseResolved' }) | Select-Object -First 1
    $hungStep = @{
        shellMs = & $since (Find-Index -Entries $after -Filter { param($e) Test-ShowShellEntry $e })
        stateMs = if ($null -ne $stateEntry) { [math]::Round(((Get-Timestamp $stateEntry) - $at).TotalMilliseconds) } else { -1 }
        outcome = if ($null -ne $resolved) { [string]$resolved.data.outcome } else { '' }
        muteMs = & $since (Find-Index -Entries $after -Filter { param($e) Test-MuteEntry $e })
        minimizeMs = & $since (Find-Index -Entries $after -Filter { param($e) Test-MinimizeEntry $e })
        stale = $stale
        paused = if ($null -ne $hungProbe) { $hungProbe.paused } else { $null }
    }
    Note ("hung page: {0}" -f ($hungStep | ConvertTo-Json -Compress))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'hung-page'; busyMs = $BusyMs; step = $hungStep })
    Add-Problems (Get-HungProblems -Step $hungStep)
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $shell.ToInt64() })) { Problem "hung page: the shell is not on top: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    Assert-NoLimit -App $app

    Complete-StepPart -Id '6'
    Start-StepPart -Id '7'
    # 7. A silent reload in the background (DW-67, DW-69).
    Note '=== 7. a silent reload in the background ==='
    $msWindow = [IntPtr]$app.MainWindowHandle
    $reloadStep = $null
    for ($pass = 1; $pass -le $SwapAttempts -and $null -eq $reloadStep; $pass++) {
        Start-Sleep -Seconds $WakeGateSeconds
        $entriesMark = @(Get-RunEntries -ProcessId $app.Id).Count
        $hellosMark = Get-Count -App $app -Msg 'pageHello'
        $hit = Invoke-SwapPass -App $app -Window $msWindow -LeadMs $SwapLeadsMs[$pass - 1] -Pass $pass
        if (-not $hit) {
            # Not this run's case, so the page gets ready for the next pass: the new document can play on its own.
            [void](Wait-For -Seconds 8 -Condition { (Get-Count -App $app -Msg 'pageHello') -gt $hellosMark })
            Start-Sleep -Seconds 2
            try { [void](Invoke-PageEvaluate -Expression $PauseExpression) } catch { Note 'pause failed' }
            continue
        }

        [void](Wait-For -Seconds 30 -Condition { (Get-Count -App $app -Msg 'pageHello') -gt $hellosMark })
        [void](Wait-For -Seconds 5 -Condition { @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $entriesMark | Where-Object { $_.msg -ceq 'pauseResolved' }).Count -ge 1 })
        $all = @(Get-LoadedSamples -Seconds $ReloadWatchSeconds)
        $after = @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $entriesMark)
        $resolved = @($after | Where-Object { $_.msg -ceq 'pauseResolved' }) | Select-Object -First 1
        $reloadStep = @{
            reloadedAt = Find-Index -Entries $after -Filter { param($e) $e.msg -ceq 'pageReloaded' }
            helloAt = Find-Index -Entries $after -Filter { param($e) $e.msg -ceq 'pageHello' }
            readyAt = Find-Index -Entries $after -Filter { param($e) $e.msg -ceq 'pageSessionReady' }
            resolvedAt = Find-Index -Entries $after -Filter { param($e) $e.msg -ceq 'pauseResolved' }
            outcome = if ($null -ne $resolved) { [string]$resolved.data.outcome } else { '' }
        }
        $last = @($all | Where-Object { $_.s -ge ($ReloadWatchSeconds - $HoldSeconds) })
        $seen = @($all | Where-Object { $_.video -eq $true -and $_.paused -eq $false }).Count
        Note ("reload: {0}, {1} samples, {2} caught playing before the hold stopped them" -f ($reloadStep | ConvertTo-Json -Compress), $all.Count, $seen)
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'reload'; step = $reloadStep; samples = $all })
        Add-Problems (Get-ReloadProblems -Step $reloadStep)
        Add-Problems (Get-LoadedHoldProblems -Samples $last -Step 'reload')
        Save-Evidence -Stage 'reload' -Window $window
        $script:reloadRan = $true
    }
    if ($script:reloadRan) { Test-Standing -App $app -Shell $shell -Window $window -Step 'reload' }
    else {
        Note 'reload: no pass fell into the window, so DW-67 and DW-69 have no live proof'
        Test-Standing -App $app -Shell $shell -Window $window -Step 'no-reload'
    }
    Assert-NoLimit -App $app

    Complete-StepPart -Id '7'
    if (-not $script:reloadRan) { Save-StepResult -Id '7' -Result 'FAIL' }
    Start-StepPart -Id '8'
    # 8. Home while /watch loads (DW-74). The app is on top and playing.
    Note '=== 8. Home while /watch loads ==='
    $mark = 'ms' + [Guid]::NewGuid().ToString('N')
    [void](Invoke-PageEvaluate -Expression "document.documentElement.setAttribute('data-$mark','1');true")
    $entriesMark = @(Get-RunEntries -ProcessId $app.Id).Count
    $here = Invoke-PageEvaluate -Expression 'location.pathname'
    Add-Secret $here
    Open-Path -Path $here
    $loading = Wait-For -Seconds 15 -Condition { try { (Invoke-PageEvaluate -Expression "!document.documentElement.hasAttribute('data-$mark')") -eq $true } catch { $false } }
    $beforeKey = Get-Probe
    $playable = $null -ne $beforeKey -and $beforeKey.video -eq $true -and $beforeKey.readyState -ge 2
    Note ("loading: new document {0}, playable before the key {1}" -f $loading, $playable)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'loading-before'; newDocument = $loading; playable = $playable })
    Note 'injected home, /watch loads'
    Send-Key -Vk $vks['home']
    [void](Wait-For -Seconds 5 -Condition { @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $entriesMark | Where-Object { $_.msg -ceq 'pauseResolved' }).Count -ge 1 })
    if ($loading -and -not $playable) {
        $all = @(Get-LoadedSamples -Seconds $ReloadWatchSeconds)
        $after = @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $entriesMark)
        # `hello` of the new document can take over the wait from the Home `pause`, so that answer is `staleAnswer` and the first other entry closes the leave.
        $resolved = @($after | Where-Object { $_.msg -ceq 'pauseResolved' -and $_.data.outcome -cne 'staleAnswer' }) | Select-Object -First 1
        $outcome = if ($null -ne $resolved) { [string]$resolved.data.outcome } else { '' }
        $last = @($all | Where-Object { $_.s -ge ($ReloadWatchSeconds - $HoldSeconds) })
        $seen = @($all | Where-Object { $_.video -eq $true }).Count
        $caught = @($all | Where-Object { $_.video -eq $true -and $_.paused -eq $false }).Count
        Note ("loading: outcome {0}, {1} samples with a video in the hidden window, {2} caught playing" -f $outcome, $seen, $caught)
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'loading'; outcome = $outcome; samples = $all })
        if ($outcome -cne 'paused') { Problem "loading: pauseResolved outcome $outcome, expected paused" }
        Add-Problems (Get-LoadedHoldProblems -Samples $last -Step 'loading')
        $script:loadingRan = $true
    }
    else { Note 'loading: the video was playable before the key, so DW-74 has no live proof in this run' }
    Test-Standing -App $app -Shell $shell -Window $window -Step 'loading'
    Assert-NoLimit -App $app

    Complete-StepPart -Id '8'
    if (-not $script:loadingRan) { Save-StepResult -Id '8' -Result 'FAIL' }
    Start-StepPart -Id '8b'
    # 8b. Back on the tile inside the wait of a hung page. The app is on top and playing.
    Note '=== 8b. back on the tile inside the wait ==='
    $entriesMark = @(Get-RunEntries -ProcessId $app.Id).Count
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    $changes = { param([string]$Change) @(Get-RunEntries -ProcessId $app.Id -Msg 'appStateChanged' | Select-Object -Skip $changesMark | Where-Object { $_.data.appId -eq $AppId -and ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() -ceq $Change }).Count }
    [void](Invoke-PageEvaluate -Expression "setTimeout(()=>{const e=performance.now()+$BusyMs;while(performance.now()<e);},0);true")
    Start-Sleep -Milliseconds 100
    Note 'injected home, the page is busy, then OK on the tile'
    Send-Key -Vk $vks['home']
    Start-Sleep -Milliseconds $ReturnAfterHomeMs
    Send-Key -Vk $vks['ok']
    $returned = Wait-For -Seconds 3 -Condition { (& $changes 'background>foreground') -ge 1 }
    # A minimize that lands after the activation, and the foreground policy after it, need a moment.
    Start-Sleep -Milliseconds 1500
    $after = @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $entriesMark)
    $script:returnTimeouts = @($after | Where-Object { $_.msg -ceq 'pauseResolved' -and $_.data.outcome -ceq 'timeout' }).Count
    $returnStep = @{
        returned = $returned
        timeouts = $script:returnTimeouts
        iconic = [bool]$native::IsIconic($window)
        onTop = (Get-Foreground).hwnd -eq $window.ToInt64()
        leftAgain = (& $changes 'foreground>background') - 1
        minimizeAt = Find-Index -Entries $after -Filter { param($e) Test-MinimizeEntry $e }
        activateAt = Find-Index -Entries $after -Filter { param($e) Test-ActivateEntry $e }
    }
    Note ("return in the wait: {0}" -f ($returnStep | ConvertTo-Json -Compress))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'return-in-wait'; step = $returnStep })
    if ($returned) {
        Add-Problems (Get-ReturnInWaitProblems -Step $returnStep)
        $script:returnRan = $script:returnTimeouts -eq 0
        Save-Evidence -Stage 'return-in-wait' -Window $window
    }
    else {
        Note 'return in the wait: OK did not bring the tile back, so this path has no live proof in this run'
        Resume-FromTile -App $app -Shell $shell -Window $window -ChangesMark $changesMark
    }
    # The late `pause` stops the video when the thread is free.
    [void](Wait-For -Seconds 5 -Condition { $now = Get-Probe; $null -ne $now -and $now.paused -eq $true })
    Test-OkResumes -App $app -Step 'return-in-wait'
    Assert-NoLimit -App $app

    Complete-StepPart -Id '8b'
    if (-not $script:returnRan) { Save-StepResult -Id '8b' -Result 'FAIL' }
    Start-StepPart -Id '8c'
    # 8c. An error screen on the title, with the app on top and playing (story 7.18).
    Note '=== 8c. an error screen on top ==='
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    $pageError = Invoke-PageErrorReload -App $app -Step 'page-error'
    Assert-NoLimit -App $app
    $pageErrorStep = $pageError.step
    $pageErrorStep.onTop = (Get-Foreground).hwnd -eq $window.ToInt64()
    $pageErrorStep.iconic = [bool]$native::IsIconic($window)
    $pageErrorStep.stateChanges = (Get-Count -App $app -Msg 'appStateChanged') - $changesMark
    Note ("page error: {0}" -f ($pageErrorStep | ConvertTo-Json -Compress))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'page-error-step'; step = $pageErrorStep })
    Add-Problems (Get-PageErrorProblems -Step $pageErrorStep -Kind 'foreground')
    Add-Problems (Get-LoadedHoldProblems -Samples $pageError.last -Step 'page-error')
    Save-Evidence -Stage 'page-error' -Window $window
    Test-OkResumes -App $app -Step 'page-error'
    Assert-NoLimit -App $app

    Complete-StepPart -Id '8c'
    Start-StepPart -Id '8d'
    # 8d. The same address again: the guard holds, and the title plays on when the view goes away.
    Note '=== 8d. the same address again ==='
    $hellosMark = Get-Count -App $app -Msg 'pageHello'
    $screensMark = Get-ErrorScreens -App $app
    if ((Invoke-PageEvaluate -Expression $InsertErrorExpression) -ne $true) { throw 'page error, guard: no player to put the error view in' }
    [void](Wait-For -Seconds 10 -Condition { (Get-ErrorScreens -App $app) -gt $screensMark })
    Start-Sleep -Seconds 8
    $view = (Invoke-PageEvaluate -Expression $ErrorViewExpression) | ConvertFrom-Json
    Save-Evidence -Stage 'page-error-guard' -Window $window
    [void](Invoke-PageEvaluate -Expression $RemoveErrorExpression)
    $guardBefore = Get-Probe
    $guardPlaying = Wait-For -Seconds 5 -Condition { $now = Get-Probe; $null -ne $now -and $null -ne $guardBefore -and $now.paused -eq $false -and [double]$now.t -gt ([double]$guardBefore.t + 0.5) }
    $guardStep = @{ screens = (Get-ErrorScreens -App $app) - $screensMark; hellos = (Get-Count -App $app -Msg 'pageHello') - $hellosMark; stayed = $view.stayed; ring = $view.ring; playing = $guardPlaying }
    Note ("page error, guard: {0}" -f ($guardStep | ConvertTo-Json -Compress))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'page-error-guard-step'; step = $guardStep })
    Add-Problems (Get-PageErrorProblems -Step $guardStep -Kind 'guard')
    Assert-NoLimit -App $app

    Complete-StepPart -Id '8d'
    Start-StepPart -Id '8e'
    # 8e. The same on a hidden page. The guard would refuse this address, so the probe deletes the marker first.
    Note '=== 8e. an error screen on a hidden page ==='
    [void](Invoke-PageEvaluate -Expression $DropReloadMarkExpression)
    $entriesMark = @(Get-RunEntries -ProcessId $app.Id).Count
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    Note 'injected home'
    Send-Key -Vk $vks['home']
    if (-not (Wait-Hidden -App $app -EntriesMark $entriesMark -ChangesMark $changesMark)) { Problem 'page error, background: the state change, mute and minimize did not all come within 5 s' }
    [void](Wait-For -Seconds 3 -Condition { $now = Get-Probe; $null -ne $now -and $now.paused -eq $true })
    $hiddenChangesMark = Get-Count -App $app -Msg 'appStateChanged'
    $pageErrorHidden = Invoke-PageErrorReload -App $app -Step 'page-error-hidden'
    $hiddenStep = $pageErrorHidden.step
    $hiddenStep.iconic = [bool]$native::IsIconic($window)
    $hiddenStep.stateChanges = (Get-Count -App $app -Msg 'appStateChanged') - $hiddenChangesMark
    Assert-NoLimit -App $app
    $hiddenStep.stale = @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $entriesMark | Where-Object { $_.msg -ceq 'pauseResolved' -and $_.data.outcome -ceq 'staleAnswer' }).Count -ge 1
    Note ("page error, background: {0}" -f ($hiddenStep | ConvertTo-Json -Compress))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'page-error-hidden-step'; step = $hiddenStep })
    Add-Problems (Get-PageErrorProblems -Step $hiddenStep -Kind 'background')
    Add-Problems (Get-LoadedHoldProblems -Samples $pageErrorHidden.last -Step 'page-error-hidden')
    Test-Standing -App $app -Shell $shell -Window $window -Step 'page-error-hidden'
    $script:pageErrorRan = $true
    Assert-NoLimit -App $app

    Complete-StepPart -Id '8e'
    Start-StepPart -Id '9'
    # The way back runs on a tile in the background, like the rest of the leaving.
    $entriesMark = @(Get-RunEntries -ProcessId $app.Id).Count
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    Note 'injected home'
    Send-Key -Vk $vks['home']
    if (-not (Wait-Hidden -App $app -EntriesMark $entriesMark -ChangesMark $changesMark)) { Problem 'final home: the state change, mute and minimize did not all come within 5 s' }

    # 9. The way back, here and not only in `finally`: the steps that close need the position back on the account first.
    Note '=== 9. the way back ==='
    Restore-Position -Start $startPosition -Stage 'way back'
    # The player saves the position while it plays and on the way out, so it gets a moment on the position it went back to.
    Start-Sleep -Seconds 2
    # Step 9c2 opens the same title again, and its way back goes to this position too.
    $accountStart = $startPosition
    $startPosition = $null
    if (@(Get-RestoreProblems -Step $script:restored).Count -gt 0) { throw 'the position is not back, so the steps that close do not run' }

    Complete-StepPart -Id '9'
    Start-StepPart -Id '9b'
    # 9b. Close from /watch: the episode stands in the background at its start position.
    Note '=== 9b. close from /watch ==='
    Open-TileMenu -App $app -Stage 'close-appmenu' -OnClose
    $entriesMark = @(Get-RunEntries -ProcessId $app.Id).Count
    Note 'injected OK on Zamknij'
    Send-Key -Vk $vks['ok']
    # The intent has to reach the Orchestrator first, and the page cannot be on /browse this soon.
    Start-Sleep -Milliseconds 250
    Note 'injected right, during the wait'
    Send-Key -Vk $vks['right']
    $shellDuringWait = (Get-Foreground).hwnd -eq $shell.ToInt64()
    $moveRead = Wait-BrowseDocument -Seconds 5 -Move
    $onBrowse = $moveRead.onBrowse
    $closed = Wait-For -Seconds 20 -Condition { @(Get-TileChanges -Entries @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $entriesMark)) -contains 'stopping>notRunning' }
    $gone = Wait-For -Seconds 10 -Condition { (Get-ProfileProcesses).Count -eq 0 }
    $after = @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $entriesMark)
    Assert-NoLimit -App $app
    $changes = @(Get-TileChanges -Entries $after)
    $helloAt = Find-Index -Entries $after -Filter { param($e) $e.msg -ceq 'pageHello' }
    $resolved = @($after | Where-Object { $_.msg -ceq 'closeResolved' }) | Select-Object -First 1
    $decision = @($after | Where-Object { $_.msg -ceq 'appStateChanged' -and $_.data.appId -eq $AppId }) | Select-Object -First 1
    $key = @($after | Where-Object { $_.msg -ceq 'action' -and $_.data.kind -ceq 'right' }) | Select-Object -First 1
    # DW-230: the phases of the move and the cause, as Get-CloseWatchCause names it; a red step is told by it, never wished away.
    $closeMove = Get-CloseMove -Entries $after -Document $moveRead
    $closeStep = @{
        move = $closeMove
        cause = Get-CloseWatchCause -Move $closeMove
        state = if ($changes.Count -ge 1) { $changes[0] } else { '' }
        outcome = if ($null -ne $resolved) { [string]$resolved.data.outcome } else { '' }
        deliveredAt = Find-Index -Entries $after -Filter { param($e) $e.msg -ceq 'pagePrepareCloseDelivered' }
        helloAt = $helloAt
        screenAt = if ($helloAt -ge 0) { Find-Index -Entries $after -From $helloAt -Filter { param($e) $e.msg -ceq 'pageScreen' } } else { -1 }
        readyAt = Find-Index -Entries $after -Filter { param($e) $e.msg -ceq 'pageCloseReady' }
        resolvedAt = Find-Index -Entries $after -Filter { param($e) $e.msg -ceq 'closeResolved' }
        stoppedAt = Find-Index -Entries $after -Filter { param($e) $e.msg -ceq 'appStateChanged' -and $e.data.appId -eq $AppId -and (Get-StateName $e.data.to) -ceq 'notRunning' }
        closeMs = Get-CloseMs -Entries $after
        keyInWait = $null -ne $key -and $null -ne $resolved -and $null -ne $decision -and (Get-Timestamp $key) -ge (Get-Timestamp $decision) -and (Get-Timestamp $key) -le (Get-Timestamp $resolved)
        shellOnTop = $shellDuringWait
        onBrowse = $onBrowse
        gone = $gone
        closed = $closed
    }
    Note ("close from /watch: {0}" -f ($closeStep | ConvertTo-Json -Compress))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'close-watch'; step = $closeStep; changes = $changes })
    Add-Problems (Get-CloseProblems -Step $closeStep -Kind 'watch')
    Save-Evidence -Stage 'close-watch' -Window ([IntPtr]::Zero)

    Complete-StepPart -Id '9b'
    Start-StepPart -Id '9c'
    # 9c. Restart on /browse. No /watch here.
    Note '=== 9c. restart on /browse ==='
    $hellosMark = Get-Count -App $app -Msg 'pageHello'
    $attachedMark = Get-Count -App $app -Msg 'appWindowAttached'
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $shell.ToInt64() })) { throw "restart: the shell is not on top before OK: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    Start-Sleep -Milliseconds 500
    Note 'injected OK on the tile'
    Send-Key -Vk $vks['ok']
    if (-not (Wait-For -Seconds 30 -Condition { (Get-Count -App $app -Msg 'appWindowAttached') -gt $attachedMark })) { throw 'restart: no appWindowAttached within 30 s' }
    if (-not (Wait-For -Seconds $HelloSeconds -Condition { (Get-Count -App $app -Msg 'pageHello') -gt $hellosMark })) { throw "restart: no pageHello within ${HelloSeconds}s" }
    $window = [IntPtr]([int64](Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached' | Select-Object -Last 1).data.hwnd)
    Set-Front -Handle $window
    [void](Wait-Browse)
    Assert-NoLimit -App $app
    # As in 9d: a page still running its bundle answers `pause` after the deadline (measured here: Home 2.7 s after `hello`, the answer 1.09 s after Home), and that timeout is not the one of step 6.
    Start-Sleep -Seconds 3
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() })) { throw 'restart: the app window is not on top before Home' }
    $entriesMark = @(Get-RunEntries -ProcessId $app.Id).Count
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    Note 'injected home'
    Send-Key -Vk $vks['home']
    if (-not (Wait-Hidden -App $app -EntriesMark $entriesMark -ChangesMark $changesMark)) { Problem 'restart: the state change, mute and minimize did not all come within 5 s' }
    # Story 7.21: nothing is paused on /browse, so the tile has no content title. Looked at by a person, like `shell.png`.
    Save-Evidence -Stage 'shell-browse' -Window $window
    Open-TileMenu -App $app -Stage 'restart-appmenu'
    $entriesMark = @(Get-RunEntries -ProcessId $app.Id).Count
    Note 'injected OK on Uruchom ponownie'
    Send-Key -Vk $vks['ok']
    $back = Wait-For -Seconds 30 -Condition { @(Get-TileChanges -Entries @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $entriesMark)) -contains 'starting>foreground' }
    if (-not $back) { Note 'restart: no starting>foreground within 30 s' }
    $after = @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $entriesMark)
    $changes = @(Get-TileChanges -Entries $after)
    $resolvedAt = Find-Index -Entries $after -Filter { param($e) $e.msg -ceq 'closeResolved' }
    $resolved = if ($resolvedAt -ge 0) { $after[$resolvedAt] } else { $null }
    $restartStep = @{
        state = if ($changes.Count -ge 1) { $changes[0] } else { '' }
        outcome = if ($null -ne $resolved) { [string]$resolved.data.outcome } else { '' }
        readyAt = Find-Index -Entries $after -Filter { param($e) $e.msg -ceq 'pageCloseReady' }
        hellos = if ($resolvedAt -ge 0) { @($after | Select-Object -First $resolvedAt | Where-Object { $_.msg -ceq 'pageHello' }).Count } else { -1 }
        changes = ($changes -join ' ')
        closeMs = Get-CloseMs -Entries $after
    }
    Note ("restart on /browse: {0}" -f ($restartStep | ConvertTo-Json -Compress))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'close-restart'; step = $restartStep })
    Add-Problems (Get-CloseProblems -Step $restartStep -Kind 'restart')
    if ($restartStep.changes -cne 'background>stopping stopping>starting starting>foreground') { throw 'restart: the tile did not come back, so the hung page has no live proof' }

    Complete-StepPart -Id '9c'
    Start-StepPart -Id '9c2'
    # 9c2. Out of /watch to /browse in the same document, then Home (story 7.29, DW-118): the page answers `pause` with no position, so the tile has no title.
    # On the restarted app, so its history starts at /browse. Its own marks: 9d reads `$entriesMark` of 9c.
    Note '=== 9c2. /watch, Back and Home on /browse ==='
    $browseProblemsMark = $problems.Count
    $browseStep = [ordered]@{ spa = $false; usable = $false; length = ''; byId = $false; sameId = $null; card = $chosenVisited; chosenLength = $chosenDuration; openLength = $null; other = $null; titleBefore = $false; onBrowse = $false; preview = $false; sameDocument = $false; home = $false; backHandled = $null; outcome = ''; watchTile = $null; tile = $null; restore = $null }
    if (-not (Wait-For -Seconds $HelloSeconds -Condition { @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $entriesMark | Where-Object { $_.msg -ceq 'pageHello' }).Count -ge 1 })) { throw "browse title: no pageHello within ${HelloSeconds}s" }
    $window = [IntPtr]([int64](Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached' | Select-Object -Last 1).data.hwnd)
    Set-Front -Handle $window
    [void](Wait-Browse)
    Assert-NoLimit -App $app
    # As in 9c and 9d: a page still running its bundle answers `pause` after the deadline.
    Start-Sleep -Seconds 3
    if ($null -eq $chosenCard -or $null -eq $accountStart) { throw 'browse title: no title from step 2' }
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() })) { throw 'browse title: the app window is not on top before the open' }
    $step9Restored = $script:restored
    $openMark = @(Get-RunEntries -ProcessId $app.Id).Count
    $watchPath = '/watch/' + $chosenCard
    # The player's view too: a route the page did not take leaves /watch in the address over a playing preview of /browse.
    # The first sample that plays is kept: its position is Netflix's resume point, where another title goes back (Invoke-OtherTitleWayBack).
    $firstPlaying = @{ probe = $null }
    $playingNow = {
        Assert-NoLimit -App $app
        $now = Get-Probe
        $firstPlaying.probe = Update-FirstPlaying -Kept $firstPlaying.probe -Probe $now
        Test-PlayingProbe -Probe $now
    }
    # (1) The probe routes in the same document; with nothing playing, the address as in step 2.
    try { [void](Invoke-PageEvaluate -Expression ($SpaOpenTemplate.Replace('__PATH__', ($watchPath | ConvertTo-Json -Compress)))) } catch { Note 'browse title: the open in the same document failed' }
    $browseStep.spa = Wait-For -Seconds $PlayingSeconds -Condition $playingNow
    $assignPlayed = $false
    if (-not $browseStep.spa) {
        Note 'browse title: nothing played after the open in the same document, so location.assign'
        Open-Path -Path $watchPath
        $assignPlayed = Wait-For -Seconds $PlayingSeconds -Condition $playingNow
    }
    # (2) Anything that played goes back to the account's position, here or in `finally` after a throw.
    $openProbe = Get-Probe
    # The waits saw it play, so a probe that fails right now cannot skip the way back.
    $played = $browseStep.spa -or $assignPlayed -or ($null -ne $openProbe -and $openProbe.onWatch -eq $true -and $openProbe.view -eq $true -and $openProbe.paused -eq $false)
    # Another title than step 2 (DW-169), told by the episode id or, with none, the length (Get-TitleMatch): no seek to the position of step 2,
    # here or in `finally`. It is paused at once and goes back to where it started playing when it moved beyond the tolerance of the way back
    # (Invoke-OtherTitleWayBack). It is a gap of this step with the card, both lengths and its way back, not a problem (DW-183,
    # Get-BrowseTitleGaps); a missed way back of it or no position read is one. Nothing played: no title to compare.
    $openLength = Get-OpenTitleLength -OpenProbe $openProbe -FirstPlaying $firstPlaying.probe
    $browseStep.openLength = $openLength
    $openId = if ($played) { Get-TitleId } else { $null }
    Add-Secret $openId
    $browseStep.byId = $null -ne $openId -and $null -ne $chosenId
    # A boolean, never the ids: with ids on both sides, whether they agree, so a run tells "another id" from "the same id, lengths apart".
    $browseStep.sameId = if ($browseStep.byId) { $openId -ceq $chosenId } else { $null }
    $browseStep.length = if ($played) { Get-TitleMatch -ProbedId $openId -ChosenId $chosenId -Probed $openLength -Chosen $chosenDuration } else { 'unknown' }
    $seekTitle = Test-BrowseTitleSeek -Played $played -Length $browseStep.length
    if ($seekTitle) { $startPosition = $accountStart }
    $browseStep.usable = $seekTitle -and $null -ne $openProbe.t -and [double]$openProbe.t -ge 5 -and $openProbe.prompt -ne $true
    Note ("browse title: same document {0}, playing {1}, title {2} (by id {3}), usable {4}" -f $browseStep.spa, $played, $browseStep.length, $browseStep.byId, $browseStep.usable)
    if ($browseStep.usable) {
        # (3) The fact with the title, so the tile has one before Home; then the position goes back before the page leaves /watch.
        $browseStep.titleBefore = Wait-For -Seconds 35 -Condition { @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $openMark | Where-Object { $_.msg -ceq 'pagePlayback' -and -not [string]::IsNullOrEmpty([string]$_.data.title) }).Count -ge 1 }
        # The counter-case in the same document, so the read after /browse is not vacuous: Home on /watch keeps the title on the tile.
        if ($browseStep.titleBefore -and (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() })) {
            $watchHomeMark = @(Get-RunEntries -ProcessId $app.Id).Count
            $watchChangesMark = Get-Count -App $app -Msg 'appStateChanged'
            Note 'injected home on /watch'
            Send-Key -Vk $vks['home']
            if (-not (Wait-Hidden -App $app -EntriesMark $watchHomeMark -ChangesMark $watchChangesMark)) { Problem 'browse title, /watch: the state change, mute and minimize did not all come within 5 s' }
            $browseStep.watchTile = Wait-ShellTile -Fits { param($t) $t.titled -eq $true }
            $browseStep.watchTile.titleBefore = $true
            Note ("browse title: tile after Home on /watch {0}" -f ($browseStep.watchTile | ConvertTo-Json -Compress))
            Add-Problems (Get-ShellTileProblems -Step $browseStep.watchTile -Kind 'home')
            Save-Evidence -Stage 'shell-watch' -Window $window
            Resume-FromTile -App $app -Shell $shell -Window $window -ChangesMark (Get-Count -App $app -Msg 'appStateChanged')
        }
        Restore-Position -Start $accountStart -Stage 'browse title'
        $browseStep.restore = $script:restored
        $script:restored = $step9Restored
        $startPosition = $null
        Start-Sleep -Seconds 2

        # (4) Back: the driver's `history.back()` on /watch, then the preview of /browse.
        $resultsMark = Get-Count -App $app -Msg 'pageBackResult'
        Note 'injected back on /watch'
        Send-Key -Vk $vks['back']
        [void](Wait-For -Seconds 5 -Condition { (Get-Count -App $app -Msg 'pageBackResult') -gt $resultsMark })
        $backResult = @(Get-RunEntries -ProcessId $app.Id -Msg 'pageBackResult' | Select-Object -Skip $resultsMark) | Select-Object -First 1
        $browseStep.backHandled = if ($null -ne $backResult) { $backResult.data.handled } else { $null }
        $browseStep.onBrowse = Wait-BrowseDocument -Seconds 10
        if ($browseStep.onBrowse) { $browseStep.preview = Wait-For -Seconds 10 -Condition { $now = Get-Probe; $null -ne $now -and $now.video -eq $true -and $now.onWatch -ne $true } }
        Note ("browse title: back handled {0}, on /browse {1}, preview {2}" -f $browseStep.backHandled, $browseStep.onBrowse, $browseStep.preview)
        if (-not $browseStep.onBrowse) { Go-Browse -App $app }
    }
    else {
        if ($seekTitle) {
            Restore-Position -Start $accountStart -Stage 'browse title'
            $browseStep.restore = $script:restored
            $script:restored = $step9Restored
            $startPosition = $null
            Start-Sleep -Seconds 2
        }
        elseif ($played -and $browseStep.length -ceq 'other') {
            $otherFirst = Get-OtherTitleStart -FirstPlaying $firstPlaying.probe -OpenProbe $openProbe
            # Once it decides `restore`, a throw or a stop takes it back in `finally` to that position, with its own length; never to the
            # position of step 2, and no seek at all of a title it leaves where it is.
            $browseStep.other = Invoke-OtherTitleWayBack -First $otherFirst -Length $openLength
            $script:restored = $step9Restored
            # As after the way back of step 9: the player saves the position it went back to.
            if ($null -ne $browseStep.other.restore) { Start-Sleep -Seconds 2 }
            $startPosition = $null
            $startLength = $null
            $startOther = $false
        }
        else { try { [void](Invoke-PageEvaluate -Expression $PauseExpression) } catch { Note 'pause failed' } }
        Go-Browse -App $app
    }

    # (5) Home on /browse, with the app on top.
    if ($browseStep.usable -and (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() })) {
        $homeMark = @(Get-RunEntries -ProcessId $app.Id).Count
        $browseChangesMark = Get-Count -App $app -Msg 'appStateChanged'
        Note 'injected home on /browse'
        Send-Key -Vk $vks['home']
        $browseStep.home = $true
        if (-not (Wait-Hidden -App $app -EntriesMark $homeMark -ChangesMark $browseChangesMark)) { Problem 'browse title: the state change, mute and minimize did not all come within 5 s' }
        [void](Wait-For -Seconds 5 -Condition { @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $homeMark | Where-Object { $_.msg -ceq 'pauseResolved' }).Count -ge 1 })
        $resolved = @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $homeMark | Where-Object { $_.msg -ceq 'pauseResolved' }) | Select-Object -First 1
        $browseStep.outcome = if ($null -ne $resolved) { [string]$resolved.data.outcome } else { '' }
        if ($browseStep.outcome -cne 'paused') { Problem "browse title: pauseResolved outcome $($browseStep.outcome), expected paused" }
        $browseStep.tile = Wait-ShellTile -Fits { param($t) $t.untitled -eq $true }
        Save-Evidence -Stage 'shell-after-watch' -Window $window
        # The same document from the open to the answer: no `hello` in between, so no `PageSessionReady` took the title away.
        $fromOpen = @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $openMark)
        $answerAt = Find-Index -Entries $fromOpen -From ($homeMark - $openMark) -Filter { param($e) $e.msg -ceq 'pauseResolved' }
        $browseStep.sameDocument = $answerAt -ge 0 -and @($fromOpen | Select-Object -First $answerAt | Where-Object { $_.msg -ceq 'pageHello' }).Count -eq 0
        Note ("browse title: outcome {0}, same document {1}, tile {2}" -f $browseStep.outcome, $browseStep.sameDocument, ($browseStep.tile | ConvertTo-Json -Compress))
        Add-Problems (Get-ShellTileProblems -Step $browseStep.tile -Kind 'browse')
        # (6) Back from the tile, so 9d finds the app on top on /browse.
        Resume-FromTile -App $app -Shell $shell -Window $window -ChangesMark (Get-Count -App $app -Msg 'appStateChanged')
    }
    $browseGaps = @(Get-BrowseTitleGaps -Step $browseStep)
    if (-not $browseStep.home -and $browseStep.usable) { $browseGaps += 'the app window was not on top for Home' }
    if ($browseStep.titleBefore -and $null -eq $browseStep.watchTile) { $browseGaps += 'no Home on /watch before the way out, so the title on the tile is not shown' }
    $script:browseTitleRan = $browseStep.home -and $browseGaps.Count -eq 0 -and $problems.Count -eq $browseProblemsMark
    Note ("browse title: ran {0}, gaps [{1}]" -f $script:browseTitleRan, ($browseGaps -join '; '))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'browse-title'; step = $browseStep; gaps = $browseGaps; ran = $script:browseTitleRan })
    Assert-NoLimit -App $app

    Complete-StepPart -Id '9c2'
    if (-not $script:browseTitleRan) { Save-StepResult -Id '9c2' -Result (Get-BrowseTitleResult -Gaps $browseGaps) }
    Start-StepPart -Id '9d'
    # 9d. Close on a hung page. The restarted app is on top.
    Note '=== 9d. close on a hung page ==='
    if (-not (Wait-For -Seconds $HelloSeconds -Condition { @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $entriesMark | Where-Object { $_.msg -ceq 'pageHello' }).Count -ge 1 })) { throw "hung close: no pageHello within ${HelloSeconds}s" }
    $window = [IntPtr]([int64](Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached' | Select-Object -Last 1).data.hwnd)
    Set-Front -Handle $window
    # A page still running its bundle answers `pause` after the deadline (measured: Home 405 ms after `hello`), and that timeout would not be the one this step is about.
    [void](Wait-Browse)
    Start-Sleep -Seconds 3
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() })) { throw 'hung close: the app window is not on top before Home' }
    $entriesMark = @(Get-RunEntries -ProcessId $app.Id).Count
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    Note 'injected home'
    Send-Key -Vk $vks['home']
    if (-not (Wait-Hidden -App $app -EntriesMark $entriesMark -ChangesMark $changesMark)) { Problem 'hung close: the state change, mute and minimize did not all come within 5 s' }
    Open-TileMenu -App $app -Stage 'hung-close-appmenu' -OnClose
    Start-BusyPage -Ms $CloseBusyMs
    $entriesMark = @(Get-RunEntries -ProcessId $app.Id).Count
    Note 'injected OK on Zamknij, the page is busy'
    $script:closeHungRan = $true
    Send-Key -Vk $vks['ok']
    [void](Wait-For -Seconds 20 -Condition { @(Get-TileChanges -Entries @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $entriesMark)) -contains 'stopping>notRunning' })
    $gone = Wait-For -Seconds 10 -Condition { (Get-ProfileProcesses).Count -eq 0 }
    $after = @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $entriesMark)
    $changes = @(Get-TileChanges -Entries $after)
    $resolved = @($after | Where-Object { $_.msg -ceq 'closeResolved' }) | Select-Object -First 1
    $hungCloseStep = @{
        state = if ($changes.Count -ge 1) { $changes[0] } else { '' }
        outcome = if ($null -ne $resolved) { [string]$resolved.data.outcome } else { '' }
        closeMs = Get-CloseMs -Entries $after
        gone = $gone
        changes = ($changes -join ' ')
        late = @($after | Where-Object { $_.msg -ceq 'closeResolved' } | Select-Object -Skip 1 | ForEach-Object { [string]$_.data.outcome })
    }
    Note ("close on a hung page: {0}" -f ($hungCloseStep | ConvertTo-Json -Compress))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'close-hung'; busyMs = $CloseBusyMs; step = $hungCloseStep })
    Add-Problems (Get-CloseProblems -Step $hungCloseStep -Kind 'hung')
    Save-Evidence -Stage 'close-hung' -Window ([IntPtr]::Zero)

    $summary = [ordered]@{ home = $homeStep; heldSeconds = $heldFor; samples = $samples.Count; resume = $resumeStep; toggle = $toggleStep; barHomeRan = $script:barHomeRan; barHome = $barHomeStep; hung = $hungStep; reloadRan = $script:reloadRan; reload = $reloadStep; loadingRan = $script:loadingRan; returnRan = $script:returnRan; returnInWait = $returnStep; pageErrorRan = $script:pageErrorRan; pageError = $pageErrorStep; pageErrorDriftSeconds = $pageErrorStep.drift; pageErrorGuard = $guardStep; pageErrorHidden = $hiddenStep; restore = $script:restored; closeWatch = $closeStep; closeRestart = $restartStep; shellTileHome = $homeTile; browseTitleRan = $script:browseTitleRan; browseTitle = $browseStep; browseTitleGaps = $browseGaps; closeHung = $hungCloseStep }
    Complete-StepPart -Id '9d'
}
catch {
    if ($stepRecord.Open.Length -gt 0) { Add-StepFailure -Id $stepRecord.Open -Since $stepRecord.At }
    # Stop-NotApplicable leaves through here with its reason; anything else is a failure.
    if (-not $_.Exception.Message.StartsWith('not applicable:')) { $problems.Add('run aborted: ' + $_.Exception.Message) }
}
finally {
    [Environment]::SetEnvironmentVariable($ShellArgumentsVariable, $null)
    # 9. A run that stopped before its own way back goes back here first: after it the app and the copy can go. Failing to close counts, and the profile copy still goes.
    $wayBackAt = $problems.Count
    if ($null -ne $startPosition) {
        Note '=== 9. the way back ==='
        Invoke-RunCleanup -Actions @({
                if ($startOther) { Restore-Position -Start $startPosition -Stage 'finally, another title' -Duration $startLength }
                else { Restore-Position -Start $startPosition -Stage 'finally' }
            })
        # The player saves the position while it plays and on the way out, so it gets a moment on the position it went back to.
        Start-Sleep -Seconds 2
    }
    Add-StepFailure -Id '9' -Since $wayBackAt

    # 10. The verdict on the log, with the app still there.
    $logAt = $problems.Count
    if ($null -ne $app) {
        try {
            $all = @(Get-RunEntries -ProcessId $app.Id)
            $scored = @($all | ForEach-Object { @{ level = [string]$_.level; msg = [string]$_.msg; outcome = if ($_.msg -ceq 'pauseResolved' -or $_.msg -ceq 'closeResolved') { [string]$_.data.outcome } else { '' }; reason = if ($_.msg -ceq 'pagePrepareCloseDropped') { [string]$_.data.reason } else { '' } } })
            # A step that did not run has no count to hold, so a run that stopped early is scored by what it says, not by what is missing.
            if ([string]::IsNullOrEmpty($script:notApplicable)) { Add-Problems (Get-LogProblems -Entries $scored -HungRan $hungRan -Keys $(if ($script:toggleRan) { 1 } else { 0 }) -ExtraTimeouts $script:returnTimeouts -CloseTimeouts $(if ($script:closeHungRan) { 1 } else { 0 })) }
            Add-Problems (Get-TitleLeakProblems -Entries $all)
            foreach ($entry in @($all | Where-Object { $_.msg -ceq 'pagePlayback' })) { foreach ($value in @($entry.data.title, $entry.data.videoId, $entry.data.seriesId)) { Add-Secret $value } }
            $counts = [ordered]@{ pauseResolved = @($all | Where-Object { $_.msg -ceq 'pauseResolved' } | ForEach-Object { [string]$_.data.outcome }); pagePauseDelivered = @($all | Where-Object { $_.msg -ceq 'pagePauseDelivered' }).Count; pagePauseResult = @($all | Where-Object { $_.msg -ceq 'pagePauseResult' }).Count; closeResolved = @($all | Where-Object { $_.msg -ceq 'closeResolved' } | ForEach-Object { [string]$_.data.outcome }); pageCloseReady = @($all | Where-Object { $_.msg -ceq 'pageCloseReady' }).Count; warnings = @($all | Where-Object { $_.level -ceq 'warn' } | ForEach-Object { [string]$_.msg }); errors = @($all | Where-Object { $_.level -ceq 'error' } | ForEach-Object { [string]$_.msg }) }
            Note ("log: {0}" -f ($counts | ConvertTo-Json -Compress -Depth 4))
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'log'; counts = $counts })
        }
        catch { $problems.Add('log: ' + $_.Exception.Message) }
    }
    if ($problems.Count -gt $logAt) { Add-StepFailure -Id '10' -Since $logAt } elseif ($null -ne $app -and $script:notApplicable.Length -eq 0) { Complete-StepPart -Id '10' -Since $logAt }

    $cleanupAt = $problems.Count
    Invoke-RunCleanup -Actions @(
        {
            try {
                # Its own catch: after a failed close the loop below still stops the app, and the profile copy still goes.
                try {
                    if ($null -ne $app -and -not $app.HasExited) {
                        [void]$app.CloseMainWindow()
                        if (-not $app.WaitForExit(8000)) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue; Problem 'the app did not close within 8 s' }
                        elseif ($app.ExitCode -ne 0) { Problem "the app exited with code $($app.ExitCode)" }
                        else { Note 'the app exited with code 0' }
                    }
                }
                catch { Problem ('cleanup: ' + $_.Exception.Message) }
                foreach ($process in @(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue)) {
                    $path = try { $process.Path } catch { $null }
                    if ($null -ne $path -and $path.StartsWith($installApp, [StringComparison]::OrdinalIgnoreCase)) { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue }
                }
                Remove-TestProfile
            }
            catch { Problem ('cleanup: ' + $_.Exception.Message) }
        },
        {
            if (Test-Path -LiteralPath $backupPath) { Move-Item -LiteralPath $backupPath -Destination $appsPath -Force }
        },
        {
            if (Test-Path -LiteralPath $installRoot) {
                [void](Wait-For -Seconds 15 -Condition { Remove-Item -LiteralPath $installRoot -Recurse -Force -ErrorAction SilentlyContinue; -not (Test-Path -LiteralPath $installRoot) })
                if (Test-Path -LiteralPath $installRoot) { Note "install copy left behind: $installRoot" }
            }
        }
    )
    Save-StepResult -Id 'cleanup' -Since $cleanupAt
}

# The scan names no value: the evidence is what must stay free of them, and so does the console.
function Test-Leak {
    param([string]$Text)
    foreach ($secret in $secrets) {
        $escaped = ($secret | ConvertTo-Json -Compress).Trim('"')
        if ($Text.Contains($secret) -or $Text.Contains($escaped)) { return $true }
    }
    return $false
}

$summaryRecord = [ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary'; notApplicable = $script:notApplicable; problems = @($problems); results = $summary }
$written = if (Test-Path -LiteralPath $evidenceJsonl) { [System.IO.File]::ReadAllText($evidenceJsonl, $utf8) } else { '' }
if (Test-Leak -Text ($written + ($summaryRecord | ConvertTo-Json -Compress -Depth 8))) {
    Add-StepFailure -Id 'end'
    $problems.Add('measurements.jsonl holds a title or an id that the run read')
    $summaryRecord.problems = @($problems)
    $summaryRecord.results = $null
}
Complete-StepPart -Id 'end'
Add-Jsonl -Record $summaryRecord
Write-RunSteps -Results $stepResults -Failed $stepsFailed -Done $stepsDone -Open $stepRecord.Open -StopText $script:notApplicable -Ledger $stepLedger

Write-Host ''
Write-Host ('Evidence: ' + $evidenceDir)
if ($problems.Count -gt 0) {
    Write-Host ('VERDICT FAIL ({0} problems)' -f $problems.Count) -ForegroundColor Red
    $problems | ForEach-Object { Write-Host ('  - ' + $_) }
    exit 1
}

if ($script:notApplicable.Length -gt 0) {
    Write-Host ("VERDICT not applicable: {0}" -f $script:notApplicable) -ForegroundColor Yellow
    exit 2
}

$reloadWords = if ($script:reloadRan) { 'a silent reload in the background stayed paused after its hello' } else { 'the silent reload did not fall into the window, so DW-67 and DW-69 have no live proof in this run' }
$loadingWords = if ($script:loadingRan) { 'Home while /watch loaded left nothing playing' } else { 'the video was playable before the key, so DW-74 has no live proof in this run' }
$browseWords = if ($script:browseTitleRan) { 'In one document, Home on /watch put the content title on the tile, and after Back and Home on /browse with a preview the tile line had none.' } else { "The way out of /watch to /browse has no live proof of DW-118 in this run: $($browseGaps -join '; ')." }
$barHomeWords = if ($script:barHomeRan) { 'Home with the control bar shown dropped the bar and its ring, so the return found the episode paused with no ring, and OK resumed it with video.play() and no key' } else { "Home with the control bar shown has no live proof in this run: $($barHomeStep.reason)" }
$returnWords = if ($script:returnRan) { 'a return inside the wait of a hung page ended with the window on top' } else { 'OK missed the wait of a hung page, so the return inside it has no live proof in this run' }
Write-Host "VERDICT PASS: Home stopped the episode before mute and minimize, it stood for 5 s after the return from the tile, OK resumed it with video.play() and no key, a hung page held neither the shell nor, past the deadline, the rest of the leave, $reloadWords, $loadingWords, and $returnWords. The next OK after a resume stopped the video with one key, and the one after it started it with none. $barHomeWords. An error screen on /watch reloaded that address with the window on top and the title standing until OK, the same address did not reload again, and the same on a hidden page stood after the return from the tile. With the position back on the account, Zamknij on /watch went through /browse and closed under 3 s with the shell answering, Uruchom ponownie on /browse answered from the same document and came back, and a hung page closed at the deadline. $browseWords" -ForegroundColor Green
exit 0
