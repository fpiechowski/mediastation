<#
    Steps 3-7 of tools/check-netflix-dpad.ps1, which dot-sources this file inside its try, in step order. The functions here
    are the ones only these steps call. The description of the step(s), moved here from the script's help:

      3. To /browse with cards: up to 8 clicks of the probe, 8 s apart; no cards after 60 s, or no row with a right button, is code 2.
         Recorder on the wrapper of `console.info` (no new global), `keydown` and tile click counters. No ring before a key.
      4. Rows: the first arrow sets the ring on the first row. down to the first row with a right button, up one, down back. Each
         step: one new `pageActionDelivered {key}`, the ring one row further, x close to the previous one, the same size and x of
         the row's cards. Screenshot `ring-row.png`.
      5. Carousel: 8 x right, each one title further, the left button appears, on screen after 1200 ms, 8 titles from the mark. 8 x
         left back to the marked title, on screen after 1200 ms.
      6. Held right for at least 3 s: repeats match `pageActionDelivered`, one ring, on screen 1200 ms after the release, in the
         same row, at least 8 titles further, `scrollWidth` unchanged, no move after 500 ms from the release. Meanwhile the RTT
         of `evaluate` is sampled every 100 ms over its own connection.
         Steps 5 and 6 count in titles (story 7.35, DW-128): Netflix re-draws a row with new elements and the same `href`, and a
         circular row re-bases by a cycle, so a DOM distance is no move of the ring. The mark starts a title walk on the page
         ($MarkTemplate): the distinct `href` of the marked row in DOM order, one step every 50 ms and at each read, modulo their
         count. `titleStep` is the move since the previous read, `titleWalk` since the mark; an unknown title distance (null) or a
         broken walk (the previous title left the row) is a problem. A read with no ring waits up to $RingGapMs for it to come back
         (Wait-RingBack, record `ring-gap`) before it counts. The DOM fields stay in the records as evidence.
      7. Modal: OK, after 2 s the ring is on `play-button`. right over the actions up to `previewModal-closebtn`, left back, down
         into the content (`scrollY` changes, element on screen), up back; after every key one ring, in the modal. Screenshots
         `ring-modal.png`, `ring-modal-content.png`. With a `dropdown-toggle`: OK opens the season menu, down and up return to
         the toggle and OK closes it without a choice; opened again, down puts the ring on a `dropdown-menu-item` (screenshot
         `ring-season-item.png`), OK picks it, the menu is gone, the ring is on the toggle, no title starts. The probe's trusted
         `Escape` and `ArrowDown` change nothing, as do `scrollY`, `activeElement` and the address. right to
         `previewModal-closebtn` and OK close the modal: 1 s later the ring is
         on the clicked card, without another key. OK is pressed only on the toggle, a menu item and the close button.
#>
if ($MyInvocation.InvocationName -ne '.') { throw 'steps-03-07-browse.ps1 is dot-sourced by tools/check-netflix-dpad.ps1; run that script.' }

function Test-SameRects {
    # Size and horizontal position of the row's cards; y moves with scrollIntoView, on purpose.
    param([object[]]$Before, [object[]]$After)
    if (@($Before).Count -ne @($After).Count) { return $false }
    for ($i = 0; $i -lt @($Before).Count; $i++) {
        foreach ($name in 'x', 'w', 'h') { if ([math]::Abs([double]$Before[$i].$name - [double]$After[$i].$name) -gt 0.5) { return $false } }
    }
    return $true
}

function Get-RowRects {
    param([string]$Row)
    # Through a variable: Windows PowerShell's ConvertFrom-Json puts a JSON array in the pipeline as one object.
    $rects = (Invoke-PageEvaluate -Expression $RowRectsTemplate.Replace('__ROW__', $Row)) | ConvertFrom-Json
    return $rects
}

function Step-Row {
    # One press of up or down from the row $From, whose cards must keep their size and x; returns the state after it.
    param($App, [string]$Key, [object]$From, [string]$Step)
    $rowIndexes = (Invoke-PageEvaluate -Expression "JSON.stringify([...document.querySelectorAll('[data-uia^=""carousel-row-section""]')].map((r)=>r.getAttribute('data-uia')))") | ConvertFrom-Json
    $delta = if ($Key -eq 'down') { 1 } else { -1 }
    $nextRow = [string]$rowIndexes[$From.rowIndex + $delta]
    $before = Get-RowRects -Row $nextRow
    $state = Press-Arrow -App $App -Key $Key
    Assert-Ring -State $state -Step $Step
    if ($state.rowIndex -ne ($From.rowIndex + $delta)) { Problem "${Step}: ring in row $($state.rowIndex), expected $($From.rowIndex + $delta)" }
    if ($null -ne $state.middleX -and [math]::Abs([double]$state.middleX - [double]$From.middleX) -gt $RowStepToleranceX) { Problem "${Step}: x moved from $($From.middleX) to $($state.middleX)" }
    if (-not (Test-SameRects -Before $before -After $state.rects)) { Problem "${Step}: the size or x of the row's cards changed" }
    if ($state.onScreen -ne $true) { Problem "${Step}: the ring is not on the screen" }
    return $state
}

function Assert-TitleStep {
    # The ring moved $Expected titles of the marked row since the previous read.
    param([object]$State, [int]$Expected, [string]$Step)
    if ($null -eq $State.titleStep) { Problem "${Step}: title distance unknown (no ring with a title in the marked row, or the previous title left the row)" }
    elseif ([int]$State.titleStep -ne $Expected) { Problem "${Step}: the ring moved $($State.titleStep) titles, expected $Expected" }
}

function Assert-TitleWalk {
    # At a settled read: the walk is whole, and the ring stood still since the previous read.
    param([object]$State, [string]$Step)
    if ($State.walkBroken -ne $false) { Problem "${Step}: the title walk broke (walkBroken $($State.walkBroken)): a title of the ring left the marked row" }
    Assert-TitleStep -State $State -Expected 0 -Step $Step
}

function Get-Percentile {
    param([double[]]$Values, [double]$Share)
    if ($Values.Count -eq 0) { return $null }
    $sorted = @($Values | Sort-Object)
    return [math]::Round($sorted[[math]::Min($sorted.Count - 1, [int][math]::Floor($Share * $sorted.Count))], 2)
}

# 3. To /browse, the recorder and the baseline.
Enter-Step -Id '3' -Title 'browse and recorder'
$gateClicksUsed = Wait-Browse
# The gate's click can bring a new document; hello is read after it.
$hello = Get-RunEntries -ProcessId $app.Id -Msg 'pageHello' | Select-Object -Last 1
if ($hello.data.service -ne $Service) { Problem "pageHello.service is $($hello.data.service)" }
if ($hello.data.webdriver -ne $false) { Problem 'pageHello.webdriver is not false' }
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'browse'; gateClicks = $gateClicksUsed; pageHello = $hello.data })

if (-not (Wait-For -Seconds 15 -Condition { try { (Get-State).visible -gt 0 } catch { $false } })) { Stop-NotApplicable 'no card inside the screen, or the page state unreadable, within 15 s' }
# A pick of a profile can keep the document, and then the counters so far are read before they start again.
if ((Get-PageFacts).recorder -eq $true) { Assert-PageSilent -Step 'after-gate' }
[void](Install-Recorder)
Set-Front -Handle $window
if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() })) { throw "the app window is not in the foreground, so no key goes out: $((Get-Foreground) | ConvertTo-Json -Compress)" }
Start-Sleep -Milliseconds 800
$facts = Get-PageFacts
if ($facts.visibility -ne 'visible') { Problem "visibilityState is $($facts.visibility), expected visible" }
if ($facts.recorder -ne $true) { Problem 'the recorder is not on console.info' }
$baseline = Get-State
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'baseline'; state = $baseline })
if ($baseline.ringCount -ne 0) { Problem "a ring before any key: $($baseline.ringCount)" }
$target = (Invoke-PageEvaluate -Expression $TargetRowExpression) | ConvertFrom-Json
Note ("target row {0} of {1}: {2}" -f $target.index, $target.rows, $target.row)
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'target-row'; target = $target })
if ($target.index -lt 0) { Stop-NotApplicable 'no row with a right button of a width above 0' }

# 4. Rows.
Enter-Step -Id '4' -Title 'rows'
$state = Press-Arrow -App $app -Key 'down'
Assert-Ring -State $state -Step 'enter'
if ($state.rowIndex -ne $baseline.rowIndex -or $state.index -ne 0) { Problem "enter: the first arrow set the ring on row $($state.rowIndex), index $($state.index), expected row $($baseline.rowIndex), index 0" }
$guard = 0
while ($state.rowIndex -lt $target.index -and $guard -lt 20) {
    $state = Step-Row -App $app -Key 'down' -From $state -Step ('down-to-target-{0}' -f $guard)
    $guard++
}
if ($state.rowIndex -ne $target.index) { throw "the ring did not reach the target row: row $($state.rowIndex), expected $($target.index)" }
# From the first row there is no up, so the walk goes the other way.
$away = if ($target.index -gt 0) { 'up' } else { 'down' }
$back = if ($away -eq 'up') { 'down' } else { 'up' }
$state = Step-Row -App $app -Key $away -From $state -Step 'row-away'
$state = Step-Row -App $app -Key $back -From $state -Step 'row-back'
if ($state.rowIndex -ne $target.index) { Problem "row-back: ring in row $($state.rowIndex), expected $($target.index)" }
Save-Evidence -Stage 'ring-row' -Window $window

# 5. Carousel.
Enter-Step -Id '5' -Title 'carousel'
# The ring first: a mark in a ring gap would leave the walk without a title, and every read after it without a step.
[void](Wait-RingBack -State (Get-State) -Step 'before-mark')
if ((Invoke-PageEvaluate -Expression $MarkExpression) -ne $true) { Problem 'mark: no card with the ring to mark' }
$state = Get-State
for ($i = 1; $i -le $CarouselSteps; $i++) {
    $state = Wait-RingBack -State (Press-Arrow -App $app -Key 'right') -Step ('right-{0}' -f $i)
    Assert-Ring -State $state -Step ('right-{0}' -f $i)
    if ($state.rowIndex -ne $target.index) { Problem "right-${i}: ring in row $($state.rowIndex), expected $($target.index)" }
    Assert-TitleStep -State $state -Expected 1 -Step ('right-{0}' -f $i)
}
Start-Sleep -Milliseconds $SettleMs
$state = Wait-RingBack -State (Get-State) -Step 'right-settled'
Assert-Ring -State $state -Step 'right-settled'
if ($state.onScreen -ne $true) { Problem "right-settled: the ring is not on the screen $SettleMs ms after the last key" }
Assert-TitleWalk -State $state -Step 'right-settled'
if ($state.titleWalk -ne $CarouselSteps) { Problem "right-settled: the ring is $($state.titleWalk) titles from the mark, expected $CarouselSteps" }
if (-not ([double]$state.leftWidth -gt 0)) { Problem "right-settled: the left button has width $($state.leftWidth) after the carousel moved" }
for ($i = 1; $i -le $CarouselSteps; $i++) {
    $state = Wait-RingBack -State (Press-Arrow -App $app -Key 'left') -Step ('left-{0}' -f $i)
    Assert-Ring -State $state -Step ('left-{0}' -f $i)
    if ($state.rowIndex -ne $target.index) { Problem "left-${i}: ring in row $($state.rowIndex), expected $($target.index)" }
    Assert-TitleStep -State $state -Expected -1 -Step ('left-{0}' -f $i)
}
Start-Sleep -Milliseconds $SettleMs
$state = Wait-RingBack -State (Get-State) -Step 'left-settled'
Assert-Ring -State $state -Step 'left-settled'
if ($state.onScreen -ne $true) { Problem "left-settled: the ring is not on the screen $SettleMs ms after the last key" }
Assert-TitleWalk -State $state -Step 'left-settled'
if ($state.titleWalk -ne 0 -or $state.onMarkTitle -ne $true) { Problem "left-settled: the ring is $($state.titleWalk) titles from the mark, on the marked title $($state.onMarkTitle), expected 0 and true" }

# 6. Held arrow, with the RTT of evaluate over its own connection.
Enter-Step -Id '6' -Title 'held right'
[void](Wait-RingBack -State (Get-State) -Step 'before-held-mark')
if ((Invoke-PageEvaluate -Expression $MarkExpression) -ne $true) { Problem 'mark: no card with the ring to mark' }
$heldFrom = Get-State
$deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
$repeatsBefore = @(Get-RunEntries -ProcessId $app.Id -Msg 'action' | Where-Object { $_.data.phase -eq 'repeat' }).Count
$holdMs = 3100
$samples = New-Object System.Collections.Generic.List[double]
$cts = New-Object System.Threading.CancellationTokenSource 30000
$rttSocket = Open-CdpSocket -Token $cts.Token
try {
    $hold = [System.Diagnostics.Stopwatch]::StartNew()
    Send-KeyDown -Vk $vks['right']
    $id = 1
    while ($hold.ElapsedMilliseconds -lt $holdMs) {
        $sample = [System.Diagnostics.Stopwatch]::StartNew()
        [void](Invoke-OnSocket -Socket $rttSocket -Token $cts.Token -Id $id -Expression '1')
        $samples.Add($sample.Elapsed.TotalMilliseconds)
        $id++
        $wait = [math]::Min(100 - $sample.ElapsedMilliseconds, $holdMs - $hold.ElapsedMilliseconds)
        if ($wait -gt 0) { Start-Sleep -Milliseconds $wait }
    }
}
finally {
    # In `finally`: a key left down would keep repeating for the rest of the run.
    $released = [DateTimeOffset]::UtcNow
    Send-KeyUp -Vk $vks['right']
    $rttSocket.Abort(); $rttSocket.Dispose()
    $cts.Dispose()
}
Start-Sleep -Milliseconds 500
$at500 = Wait-RingBack -State (Get-State) -Step 'held-500'
# Without a ring here the next read's `titleStep` would span the whole hold and read as a move after the release.
Assert-Ring -State $at500 -Step 'held-500'
Start-Sleep -Milliseconds ($SettleMs - 500)
$later = Wait-RingBack -State (Get-State) -Step 'held-settled'
$newDelivered = @(Get-RunEntries -ProcessId $app.Id -Msg 'pageActionDelivered' | Select-Object -Skip $deliveredBefore)
$repeats = @(Get-RunEntries -ProcessId $app.Id -Msg 'action' | Where-Object { $_.data.phase -eq 'repeat' }).Count - $repeatsBefore
$lastDelayMs = $null
if ($newDelivered.Count -gt 0) {
    $lastDelayMs = [math]::Round(([DateTimeOffset]::Parse([string]$newDelivered[-1].ts, [Globalization.CultureInfo]::InvariantCulture) - $released).TotalMilliseconds, 1)
}
$rtt = [ordered]@{ samples = $samples.Count; p50Ms = (Get-Percentile -Values $samples.ToArray() -Share 0.5); maxMs = if ($samples.Count -gt 0) { [math]::Round(($samples | Measure-Object -Maximum).Maximum, 2) } else { $null } }
Note ("held {0} ms: repeat actions {1}, pageActionDelivered {2}, titles from the mark {3}, moved after 500 ms {4} titles, RTT p50 {5} ms, max {6} ms over {7}, last delivered {8} ms after the release" -f $holdMs, $repeats, $newDelivered.Count, $later.titleWalk, $later.titleStep, $rtt.p50Ms, $rtt.maxMs, $rtt.samples, $lastDelayMs)
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'held'; holdMs = $holdMs; repeats = $repeats; delivered = $newDelivered.Count; rtt = $rtt; lastDeliveredAfterReleaseMs = $lastDelayMs; titleWalk = $later.titleWalk; titlesAfter500 = $later.titleStep; fromMark = $later.fromMark; movedAfter500 = $later.fromLast; at500 = $at500; state = $later })
if ($repeats -lt 1) { Problem 'held arrow: no action {phase: repeat} in the log' }
if ($newDelivered.Count -ne (1 + $repeats)) { Problem "held arrow: pageActionDelivered x$($newDelivered.Count), expected one press and $repeats repeats" }
if (@($newDelivered | Where-Object { $_.data.key -ne 'right' }).Count -gt 0) { Problem 'held arrow: pageActionDelivered with another key' }
if ($later.ringCount -ne 1) { Problem "held arrow: $($later.ringCount) elements with the ring" }
if ($later.onScreen -ne $true) { Problem "held arrow: the ring is not on the screen $SettleMs ms after the release" }
if ($later.rowIndex -ne $target.index) { Problem "held arrow: ring in row $($later.rowIndex), expected $($target.index)" }
# `titleStep` 0: no move between the read 500 ms after the release and this one.
Assert-TitleWalk -State $later -Step 'held arrow'
if ($null -eq $later.titleWalk -or $later.titleWalk -lt 8) { Problem "held arrow: the ring is only $($later.titleWalk) titles further" }
if ($later.scrollWidth -ne $heldFrom.scrollWidth) { Problem "held arrow: scrollWidth changed from $($heldFrom.scrollWidth) to $($later.scrollWidth)" }

# 7. OK and the modal.
Enter-Step -Id '7' -Title 'modal'
$deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
$ringedJbv = Invoke-PageEvaluate -Expression $RingedJbvExpression
if ([string]::IsNullOrEmpty($ringedJbv)) { Problem 'ok: the ringed card has no jbv in its href' }
Note 'injected ok'
$okAt = [System.Diagnostics.Stopwatch]::StartNew()
Send-Key -Vk $vks['ok']
$opened = Wait-For -Seconds 8 -Condition { $state = Get-State; $state.jbv -and $state.modal }
$openedMs = $okAt.ElapsedMilliseconds
$newDelivered = @(Get-RunEntries -ProcessId $app.Id -Msg 'pageActionDelivered' | Select-Object -Skip $deliveredBefore)
if ($newDelivered.Count -ne 1 -or $newDelivered[0].data.key -ne 'ok') { Problem "ok: pageActionDelivered x$($newDelivered.Count)" }
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'ok'; opened = $opened; openedMs = $openedMs })
if (-not $opened) { throw 'ok: no jbv in location.search and detail modal within 8 s' }
if ((Invoke-PageEvaluate -Expression $OpenedJbvExpression) -cne $ringedJbv) { Problem 'ok: the jbv in location.search is not the one of the ringed card' }
$wait = 2000 - $okAt.ElapsedMilliseconds
if ($wait -gt 0) { Start-Sleep -Milliseconds $wait }
# The modal fades in; right after it enters the DOM the screenshot shows little of it.
Start-Sleep -Milliseconds 1000
$state = Get-State
Assert-Ring -State $state -Step 'modal-opened'
if ($state.uia -cne 'play-button' -or $state.inModal -ne $true) { Problem "modal-opened: the ring is on $($state.uia), in the modal $($state.inModal), expected play-button in the modal" }
Save-Evidence -Stage 'ring-modal' -Window $window

# Through a variable: Windows PowerShell's ConvertFrom-Json puts a JSON array in the pipeline as one object.
$actionList = (Invoke-PageEvaluate -Expression $ActionsExpression) | ConvertFrom-Json
$actions = @($actionList)
Note ("actions: {0}" -f ($actions -join ', '))
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'modal-actions'; actions = $actions })
if ($actions.Count -lt 2 -or [string]$actions[0] -cne 'play-button' -or [string]$actions[-1] -cne 'previewModal-closebtn') { Problem "modal: the action row is [$($actions -join ', ')]" }
for ($i = 1; $i -lt $actions.Count; $i++) {
    $state = Press-Arrow -App $app -Key 'right'
    Assert-Ring -State $state -Step ('modal-right-{0}' -f $i)
    if ($state.uia -cne [string]$actions[$i] -or $state.inModal -ne $true) { Problem "modal-right-${i}: the ring is on $($state.uia), in the modal $($state.inModal), expected $($actions[$i])" }
}
$state = Press-Arrow -App $app -Key 'right'
Assert-Ring -State $state -Step 'modal-right-edge'
if ($state.uia -cne [string]$actions[-1] -or $state.inModal -ne $true) { Problem "modal-right-edge: the ring is on $($state.uia), in the modal $($state.inModal), expected $($actions[-1])" }
for ($i = $actions.Count - 2; $i -ge 0; $i--) {
    $state = Press-Arrow -App $app -Key 'left'
    Assert-Ring -State $state -Step ('modal-left-{0}' -f $i)
    if ($state.uia -cne [string]$actions[$i] -or $state.inModal -ne $true) { Problem "modal-left-${i}: the ring is on $($state.uia), in the modal $($state.inModal), expected $($actions[$i])" }
}
$beforeDown = $state
$state = Press-Arrow -App $app -Key 'down'
Assert-Ring -State $state -Step 'modal-down'
if ($state.inModal -ne $true) { Problem 'modal-down: the ring left the modal' }
if (@('titleCard--container', 'dropdown-toggle', 'section-expand') -cnotcontains [string]$state.uia) { Problem "modal-down: the ring is on $($state.uia)" }
if ($state.scrollY -eq $beforeDown.scrollY) { Problem "modal-down: scrollY stayed at $($state.scrollY)" }
if ($state.onScreen -ne $true) { Problem 'modal-down: the element is not on the screen' }
Save-Evidence -Stage 'ring-modal-content' -Window $window

# The season menu of a series. OK only on the toggle and on a menu item, which starts no title.
if ((Invoke-PageEvaluate -Expression $HasToggleExpression) -eq $true) {
    if ($state.uia -cne 'dropdown-toggle') { Problem "season menu: down put the ring on $($state.uia), not on the toggle, so the step did not run" }
    else {
        $state = Press-Arrow -App $app -Key 'ok'
        Assert-Ring -State $state -Step 'season-toggle-ok'
        if ($state.inModal -ne $true) { Problem 'season menu: OK on the toggle took the ring out of the modal' }
        $menuOpen = Wait-For -Seconds 3 -Condition { $menu = (Invoke-PageEvaluate -Expression $MenuFactsExpression) | ConvertFrom-Json; $menu.expanded -and $menu.items -gt 0 }
        if (-not $menuOpen) { Problem 'season menu: OK on the toggle did not open it within 3 s' }
        else {
            # Out without a choice: down, up back to the toggle, OK closes it and no season changes.
            $state = Press-Arrow -App $app -Key 'down'
            Assert-Ring -State $state -Step 'season-exit-item'
            if ($state.uia -cne 'dropdown-menu-item' -or $state.inModal -ne $true) { throw "season menu: the ring is on $($state.uia), in the modal $($state.inModal), so OK is not pressed" }
            $state = Press-Arrow -App $app -Key 'up'
            Assert-Ring -State $state -Step 'season-exit-toggle'
            if ($state.uia -cne 'dropdown-toggle' -or $state.inModal -ne $true) { throw "season menu: up put the ring on $($state.uia), in the modal $($state.inModal), so OK is not pressed" }
            $state = Press-Arrow -App $app -Key 'ok'
            $menuClosed = Wait-For -Seconds 3 -Condition { $menu = (Invoke-PageEvaluate -Expression $MenuFactsExpression) | ConvertFrom-Json; -not $menu.expanded -and $menu.items -eq 0 }
            $state = Get-State
            Assert-Ring -State $state -Step 'season-exit-closed'
            if (-not $menuClosed) { Problem 'season menu: OK on the open toggle did not close it within 3 s' }
            if ($state.uia -cne 'dropdown-toggle' -or $state.inModal -ne $true) { Problem "season menu: after closing the ring is on $($state.uia), in the modal $($state.inModal), expected the toggle" }

            # Opened again, and this time a season is picked.
            $state = Press-Arrow -App $app -Key 'ok'
            $menuOpen = Wait-For -Seconds 3 -Condition { $menu = (Invoke-PageEvaluate -Expression $MenuFactsExpression) | ConvertFrom-Json; $menu.expanded -and $menu.items -gt 0 }
            if (-not $menuOpen) { throw 'season menu: OK on the toggle did not open it again within 3 s' }
            $state = Press-Arrow -App $app -Key 'down'
            Assert-Ring -State $state -Step 'season-item'
            if ($state.uia -cne 'dropdown-menu-item' -or $state.inModal -ne $true) { throw "season menu: the ring is on $($state.uia), in the modal $($state.inModal), so OK is not pressed" }
            Save-Evidence -Stage 'ring-season-item' -Window $window
            $state = Press-Arrow -App $app -Key 'ok'
            $menuGone = Wait-For -Seconds 3 -Condition { $menu = (Invoke-PageEvaluate -Expression $MenuFactsExpression) | ConvertFrom-Json; -not $menu.expanded -and $menu.items -eq 0 }
            $state = Get-State
            Assert-Ring -State $state -Step 'season-picked'
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'season-menu'; opened = $menuOpen; closedWithoutChoice = $menuClosed; closed = $menuGone; uia = $state.uia; watch = $state.watch })
            if (-not $menuGone) { Problem 'season menu: the menu is still there 3 s after OK on an item' }
            if ($state.uia -cne 'dropdown-toggle' -or $state.inModal -ne $true) { Problem "season menu: after OK the ring is on $($state.uia), in the modal $($state.inModal), expected the toggle" }
            if ($state.watch -eq $true) { throw 'season menu: a title started' }
        }
    }
}
else { Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'season-menu'; notApplicable = 'no dropdown-toggle in this modal' }) }

$state = Press-Arrow -App $app -Key 'up'
Assert-Ring -State $state -Step 'modal-up'
if ($state.inModal -ne $true -or $actions -cnotcontains [string]$state.uia) { Problem "modal-up: the ring is on $($state.uia), in the modal $($state.inModal), expected an action" }

# The probe's own trusted keys with the modal open.
$beforeRaw = Get-State
[void](Invoke-PageEvaluate -Expression $PageSnapshotExpression)
Note 'trusted Escape and ArrowDown'
Send-TrustedKey -Key 'Escape' -Vk 27
Send-TrustedKey -Key 'ArrowDown' -Vk 40
Start-Sleep -Milliseconds 500
$afterRaw = Get-State
$sameRaw = (Invoke-PageEvaluate -Expression $PageSnapshotSameExpression) | ConvertFrom-Json
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'raw-keys-modal'; modal = $afterRaw.modal; scrollYBefore = $beforeRaw.scrollY; scrollYAfter = $afterRaw.scrollY; sameActive = $sameRaw.sameActive; sameHref = $sameRaw.sameHref; ringCount = $afterRaw.ringCount; uia = $afterRaw.uia })
if ($afterRaw.modal -ne $true) { throw 'raw keys: the modal closed' }
if ($afterRaw.scrollY -ne $beforeRaw.scrollY) { Problem "raw keys: scrollY moved from $($beforeRaw.scrollY) to $($afterRaw.scrollY) with the modal open" }
if ($sameRaw.sameActive -ne $true) { Problem 'raw keys: activeElement changed with the modal open' }
if ($sameRaw.sameHref -ne $true) { Problem 'raw keys: the address changed with the modal open' }
if ($afterRaw.uia -cne $beforeRaw.uia) { Problem "raw keys: the ring moved from $($beforeRaw.uia) to $($afterRaw.uia)" }

# Closed by the D-pad, which is also the one live OK on a modal action. Never OK anywhere else on this row.
$state = $afterRaw
$guard = 0
while ($state.uia -cne 'previewModal-closebtn' -and $guard -lt $actions.Count) {
    $state = Press-Arrow -App $app -Key 'right'
    Assert-Ring -State $state -Step ('modal-close-right-{0}' -f $guard)
    if ($state.inModal -ne $true) { throw "modal-close: the ring left the modal for $($state.uia), so OK is not pressed" }
    $guard++
}
if ($state.uia -cne 'previewModal-closebtn') { throw "modal-close: the ring is on $($state.uia), so OK is not pressed" }
$deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
Note 'injected ok on the close button'
Send-Key -Vk $vks['ok']
if (-not (Wait-For -Seconds 5 -Condition { (Get-Count -App $app -Msg 'pageActionDelivered') -gt $deliveredBefore })) { Problem 'modal-close: no pageActionDelivered within 5 s' }
if (-not (Wait-For -Seconds 8 -Condition { -not (Get-State).modal })) { Problem 'modal-close: OK on the close button did not close the modal within 8 s' }
Start-Sleep -Seconds 1
$state = Get-State
Assert-Ring -State $state -Step 'modal-closed'
if ((Invoke-PageEvaluate -Expression $RingedJbvExpression) -cne $ringedJbv) { Problem 'modal-closed: without a key the ring is not on the clicked card' }
if ((Get-Count -App $app -Msg 'pageActionDelivered') -ne ($deliveredBefore + 1)) { Problem 'modal-closed: another key went out after OK, so this proves nothing' }
