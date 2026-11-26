<#
    Step 11 of tools/check-netflix-dpad.ps1, which dot-sources this file inside its try, in step order. The functions here
    are the ones only this step calls. The description of the step, moved here from the script's help:

     11. Header and search, each key with one ring. The page's `focusin` counter is asserted on the keys of a to d, of f up to the
         OK on a result, and of g. No header target or no card in `gallery` is code 2. Before each `Page.navigate` the page's
         `[MediaStation]` entries and `keydown` are read, because the new document resets the recorder. A stray key (`before-search`,
            `before-fresh-search`) is named by the step in which it came (the time `a` of the recorder against the `Enter-Step` times), the
            foreground owner of the log at that time and its class: `product` (a navigation key or a code of input.json), `text` (`other`, a
            typed character, no code) or `device` (a key outside the product's key map, e.g. `AudioVolumeUp`, which the product passes to the
            page by design, AD-8). A `device` key is still a problem: a remote or keyboard in a hand, not the product (ticket 8.19, DW-267).
         a. up until the ring is in the header, then left when the nearest target was the search icon, because the held right of
            step 6 can end on the last column. On a `nav-*` link, whole inside the sticky header. Screenshot `ring-header.png`.
            No `focusin`.
         b. right up to the search icon. Screenshot `ring-search-icon.png`. No `focusin`, the same `activeElement`.
         c. OK: within 1 s the field is visible with the ring and DOM focus, `focusin` +1. Screenshot `ring-search-field.png`.
         d. down: the field has no focus, the ring left the header. up back onto it: no `focusin`, no focus. OK: focus, `focusin` +1.
         e. Probe: `Input.insertText` of one letter. Within 8 s /search with cards in `gallery`, and `pageScreen` search.
         f. down to a card of `gallery`, the focus leaves the field on the way and the ring stops on the suggestions when the page
            has them. Along the line, a line down, back, a line up.
            Screenshot `ring-results.png`. OK: within 8 s the modal with the ring on `play-button`. right to
            `previewModal-closebtn` and OK: 1 s later the ring is on that card without a key, on /search, with no /watch.
         g. On the same /search: up until the ring is on the field, with no `focusin` and no field focus. OK: field focus, `focusin` +1.
        g2. On that field, with results: the last `pageTextFocus` has `active: true`, each entry only `appId` and `active`, each with its
            `pageTextFocusHandled {ignored: false}`, and the values alternate. The product delivered `osk {active: true}` when the keyboard opened
            (`pageOskDelivered`; before ticket 8.4 the probe sent it): `handled`. 1 s later no ring, the field keeps DOM focus, its computed `caret-color` and `box-shadow` are the token. Screenshot `osk-input-active.png`.
            `osk {active: false}`, sent by the product on Back: `handled`, no field focus, the ring on the first card of `gallery`, a new `pageTextFocus {active: false}`. Screenshot
            `osk-closed-results.png`. The `focusin` counter does not move. Both deliveries are counted from a baseline taken right
            before the OK of 11g (exactly one `active: true`, no `active: false`) and right before the Back (exactly one `active: false`).
            Since ticket 8.4 the OSK window is the product's: the remote's Back closes it, and the keys of 11c to 11h that are meant for the
            page wait until it is closed. (Step 13c, in steps-12-13-errors-back.ps1, does the same: it closes the keyboard of a late autofocus
            or of OK on the field with Back before the Back that leaves /search, and no longer asserts "no ring" after it.)
         h. Probe: `Page.navigate` to /search with the same letter, a new document, the recorder installed again. 3 s after its first
            `pageScreen` the field has no focus and there is no ring; the first down sets the ring on the first card of
            `gallery`. Then back to /browse. A field focus that Netflix gives only after that first `pageScreen` is no problem
            (AD-6, DW-129): it is a real `pageTextFocus {active: true}` that keeps the field focused until the first arrow, and in
            epic-osk it opens the OSK without OK. So the field may have focus at the 3 s read when such a fact came after the
            navigation; it is noted and recorded (`lateAutofocus`), and the first down must still take it off.
#>
if ($MyInvocation.InvocationName -ne '.') { throw 'steps-11-search.ps1 is dot-sourced by tools/check-netflix-dpad.ps1; run that script.' }

function Press-OskKey {
    # One key while the keyboard is open: the product's panel takes it (one new `oskActionApplied`) and the page sees nothing. Returns the entry.
    param($App, [string]$Key, [string]$Step)
    $before = Get-Count -App $App -Msg 'oskActionApplied'
    Note "injected $Key, $Step"
    Send-Key -Vk $vks[$Key]
    if (-not (Wait-For -Seconds 3 -Condition { (Get-Count -App $App -Msg 'oskActionApplied') -gt $before })) { Problem "${Step}: no oskActionApplied within 3 s of $Key"; return $null }
    Start-Sleep -Milliseconds 120
    return @(Get-RunEntries -ProcessId $App.Id -Msg 'oskActionApplied' | Select-Object -Skip $before)[0]
}

function Wait-OskOpen {
    # OK on the field gave it focus, so the page said `textFocus {active: true}` and the product opened the keyboard (AD-9): `oskOpened` and `pageOskDelivered {active: true}`.
    param($App, [int]$OpenedBefore, [int]$DeliveredBefore, [string]$Step)
    if (-not (Wait-For -Seconds 4 -Condition { (Get-Count -App $App -Msg 'oskOpened') -gt $OpenedBefore })) { Problem "${Step}: no oskOpened within 4 s of OK on the field"; return }
    if (-not (Wait-For -Seconds 4 -Condition { @(Get-RunEntries -ProcessId $App.Id -Msg 'pageOskDelivered' | Select-Object -Skip $DeliveredBefore | Where-Object { $_.data.active -eq $true }).Count -ge 1 })) { Problem "${Step}: no pageOskDelivered {active: true} within 4 s" }
    Start-Sleep -Milliseconds 700
}

function Close-OskByBack {
    # The remote's Back with the keyboard open closes it (`oskClosed back`) and the product tells the page (`pageOskDelivered {active: false}`); the page then lets the field go and puts the ring on the results, or on the rows.
    param($App, [string]$Step)
    $closedBefore = Get-Count -App $App -Msg 'oskClosed'
    $deliveredBefore = Get-Count -App $App -Msg 'pageOskDelivered'
    [void](Press-OskKey -App $App -Key 'back' -Step $Step)
    if (-not (Wait-For -Seconds 4 -Condition { (Get-Count -App $App -Msg 'oskClosed') -gt $closedBefore })) { Problem "${Step}: no oskClosed within 4 s of Back"; return }
    $last = @(Get-RunEntries -ProcessId $App.Id -Msg 'oskClosed' | Select-Object -Skip $closedBefore)[0]
    if ([string]$last.data.reason -cne 'back') { Problem "${Step}: oskClosed reason $($last.data.reason), expected back" }
    # Ticket 8.21 (DW-285): the entry names what closed the keyboard.
    if ([string]$last.data.action -cne 'back') { Problem "${Step}: oskClosed action $($last.data.action), expected back" }
    if (-not (Wait-For -Seconds 4 -Condition { @(Get-RunEntries -ProcessId $App.Id -Msg 'pageOskDelivered' | Select-Object -Skip $deliveredBefore | Where-Object { $_.data.active -eq $false }).Count -ge 1 })) { Problem "${Step}: no pageOskDelivered {active: false} within 4 s" }
    # Ticket 11.17 (DW-293): the wait is the longest road to `ShowShell` on an idle window manager (Get-ShellAfterBackBudgetMs of the module: the page's 500 ms
    # deadline, the executor's retry with the foreground settle of this config, one reconcile pass), no longer a fixed 1 s; not a hard bound (DW-341).
    $budgetMs = Get-ShellAfterBackBudgetMs -ForegroundSettleMs (Read-ForegroundSettleMs -ConfigDir $configDir)
    Start-Sleep -Milliseconds $budgetMs
    # Ticket 8.21 (DW-285): a Back that closes the keyboard leaves the app in the foreground: neither with the close nor after it does the show of this
    # showId hold a `windowCommand ShowShell` or a foreground>background of the app (Get-ShellAfterOskClose of the module; the loop logs a step's state
    # change before its oskClosed, so the scan starts at the show's opening). Ticket 11.17 (DW-291): nor does it hold a `foregroundChanged owner=shell`.
    $shell = Get-ShellAfterOskClose -Entries @(Get-RunEntries -ProcessId $App.Id) -ShowId ([string]$last.data.showId) -AppId $AppId -WindowMs $budgetMs
    if (-not $shell.found) { Problem "${Step}: the oskClosed of show $($last.data.showId) was not found in the log"; return }
    if ($shell.showShell -gt 0) { Problem "${Step}: ShowShell with or after Back: Back took the app to the shell" }
    if ($shell.leftForeground -gt 0) { Problem "${Step}: $AppId went foreground>background with or after Back" }
    if ($shell.shellForeground -gt 0) { Problem "${Step}: the shell took the foreground (foregroundChanged owner=shell x$($shell.shellForeground)) with or after Back" }
}

function Get-OskSettleDecision {
    # Ticket 11.17 (DW-238), pure: has the keyboard of the product stopped changing? `Samples` are { atMs, opened, closed } in time order: the counts of
    # `oskOpened` and `oskClosed` in the log, each read at `atMs`. The state is `settled` once the last sample is at least -QuietMs after the moment the
    # counts last changed (the first sample counts as that moment), else `waiting`. `open` says the keyboard is open (more opened than closed) in the last sample.
    param([object[]]$Samples = @(), [int]$QuietMs = 1000)
    if (@($Samples).Count -eq 0) { return [pscustomobject]@{ state = 'waiting'; open = $false; quietMs = 0 } }
    $last = $Samples[@($Samples).Count - 1]
    $changedAt = [int64]$Samples[0].atMs
    for ($i = 1; $i -lt @($Samples).Count; $i++) {
        if ([int]$Samples[$i].opened -ne [int]$Samples[$i - 1].opened -or [int]$Samples[$i].closed -ne [int]$Samples[$i - 1].closed) { $changedAt = [int64]$Samples[$i].atMs }
    }
    $quiet = [int64]$last.atMs - $changedAt
    return [pscustomobject]@{ state = $(if ($quiet -ge $QuietMs) { 'settled' } else { 'waiting' }); open = ([int]$last.opened -gt [int]$last.closed); quietMs = $quiet }
}

function Wait-OskSettled {
    # Ticket 11.17 (DW-238): a late autofocus of Netflix opens the keyboard by itself, at any time after a page's first `pageScreen`, and then the keys meant for
    # the page (arrows, Back) go to the keyboard. So before such a key the check waits until `oskOpened` and `oskClosed` have not changed for -QuietMs (it reads
    # them every 100 ms, up to -Seconds). A keyboard that is open then is a late autofocus: it is noted (`late autofocus`) and closed with Back (Close-OskByBack),
    # up to 3 times, unless -NoClose (the caller wants to know and closes it itself). Returns whether the keyboard is open at the end. A keyboard that keeps
    # changing, or is open again after 3 closes, is a problem.
    param([string]$Step, [int]$QuietMs = 1000, [int]$Seconds = 6, [switch]$NoClose)
    $closes = 0
    while ($true) {
        $samples = New-Object System.Collections.Generic.List[object]
        $clock = [System.Diagnostics.Stopwatch]::StartNew()
        $decision = $null
        while ($true) {
            $samples.Add([pscustomobject]@{ atMs = $clock.ElapsedMilliseconds; opened = (Get-Count -App $app -Msg 'oskOpened'); closed = (Get-Count -App $app -Msg 'oskClosed') })
            $decision = Get-OskSettleDecision -Samples $samples.ToArray() -QuietMs $QuietMs
            if ($decision.state -ceq 'settled' -or $clock.Elapsed.TotalSeconds -ge $Seconds) { break }
            Start-Sleep -Milliseconds 100
        }
        if ($decision.state -cne 'settled') { Problem "${Step}: the keyboard did not settle within $Seconds s (oskOpened $($samples[$samples.Count - 1].opened), oskClosed $($samples[$samples.Count - 1].closed) at the end, still changing)"; return $decision.open }
        if (-not $decision.open -or $NoClose) { return $decision.open }
        if ($closes -ge 3) { Problem "${Step}: the keyboard is open again after $closes closes by Back (late autofocus)"; return $true }
        $closes++
        Note "${Step}: late autofocus: the keyboard is open without OK, closing it with Back ($closes)"
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'late-autofocus'; step = $Step; closes = $closes })
        Close-OskByBack -App $app -Step "$Step-late-autofocus"
    }
}

function Walk-RingToField {
    # Up to the header and right to the search field, as the remote does; the ring ends on the field with no focus in it.
    param($App, [string]$Step)
    # Ticket 11.17 (DW-238): a late autofocus of Netflix may have opened the keyboard, and then the arrows would go to it, so it settles (and is closed) first.
    [void](Wait-OskSettled -Step "$Step-walk")
    $state = Get-State
    $guard = 0
    while ($state.inNav -ne $true -and $guard -lt 12) {
        $state = Press-Arrow -App $App -Key 'up'
        Assert-Ring -State $state -Step ('{0}-up-{1}' -f $Step, $guard)
        $guard++
    }
    $guard = 0
    while ($state.uia -cne $FieldUia -and $guard -lt 12) {
        $state = Press-Arrow -App $App -Key 'right'
        Assert-Ring -State $state -Step ('{0}-right-{1}' -f $Step, $guard)
        $guard++
    }
    if ($state.uia -cne $FieldUia) { throw "${Step}: the ring did not reach the field, it is on $($state.uia), so OK is not pressed" }
    return $state
}

function Assert-OskOpenState {
    # The field has DOM focus and the keyboard is open: no ring (input-active), the focus counter moved only by the OK.
    param([object]$State, [string]$Step)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Step; state = $State })
    if ($State.ringCount -ne 0) { Problem "${Step}: $($State.ringCount) rings with the keyboard open" }
    if ($State.activeIsField -ne $true) { Problem "${Step}: the field lost its DOM focus" }
}

function Assert-TextFocusEntries {
    # All the facts of this run so far: the last one has this value, each only `appId` and `active`, each paired with a handled entry that was not ignored, and the values alternate.
    param($App, [bool]$Active, [string]$Step)
    $arrived = Wait-For -Seconds 5 -Condition {
        $facts = @(Get-RunEntries -ProcessId $App.Id -Msg 'pageTextFocus')
        $facts.Count -gt 0 -and $facts[-1].data.active -eq $Active -and @(Get-RunEntries -ProcessId $App.Id -Msg 'pageTextFocusHandled').Count -eq $facts.Count
    }
    $facts = @(Get-RunEntries -ProcessId $App.Id -Msg 'pageTextFocus')
    $handled = @(Get-RunEntries -ProcessId $App.Id -Msg 'pageTextFocusHandled')
    Note ("{0}: pageTextFocus x{1} [{2}], handled x{3}, ignored {4}" -f $Step, $facts.Count, (($facts | ForEach-Object { $_.data.active }) -join ', '), $handled.Count, @($handled | Where-Object { $_.data.ignored -eq $true }).Count)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Step; facts = @($facts | ForEach-Object { $_.data.active }); handled = @($handled | ForEach-Object { [ordered]@{ active = $_.data.active; ignored = $_.data.ignored } }) })
    if (-not $arrived) { Problem "${Step}: within 5 s no pageTextFocus {active: $Active} with its pageTextFocusHandled"; return }
    for ($i = 0; $i -lt $facts.Count; $i++) {
        $keys = (@($facts[$i].data.PSObject.Properties.Name) | Sort-Object) -join ','
        if ($keys -cne 'active,appId') { Problem "${Step}: pageTextFocus $i has the keys $keys" }
        $handledKeys = (@($handled[$i].data.PSObject.Properties.Name) | Sort-Object) -join ','
        if ($handledKeys -cne 'active,appId,ignored') { Problem "${Step}: pageTextFocusHandled $i has the keys $handledKeys" }
        if ($handled[$i].data.active -ne $facts[$i].data.active) { Problem "${Step}: pageTextFocusHandled $i has another value than its fact" }
        if ($handled[$i].data.ignored -ne $false) { Problem "${Step}: pageTextFocusHandled $i was ignored in the foreground" }
        if ($i -gt 0 -and $facts[$i].data.active -eq $facts[$i - 1].data.active) { Problem "${Step}: pageTextFocus $i repeats the value of the one before" }
    }
}

function Assert-Focusin {
    param([object]$State, [int]$Expected, [string]$Step)
    if ($State.focusin -ne $Expected) { Problem "${Step}: page focusin count is $($State.focusin), expected $Expected" }
}

# 11. Header, search field and results.
Enter-Step -Id '11' -Title 'header and search'
# The field takes keys that the rest of the page never sees, so the page's silence up to here is read now.
Assert-PageSilent -Step 'before-search'
$header = (Invoke-PageEvaluate -Expression $HeaderFactsExpression) | ConvertFrom-Json
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'header-facts'; header = $header })
if ($header.links -lt 1 -or $header.icon -ne $true -or $header.field -ne $true) { Stop-NotApplicable "no targets in the header: links $($header.links), icon $($header.icon), field $($header.field)" }
# Step 10 left the cursor over a card, and a card under the cursor opens Netflix's hover preview over its neighbours.
[void]$native::SetCursorPos($rect.Left + 2, $rect.Top + 2)
Start-Sleep -Milliseconds 500

# a. Up to the header.
$rowsFacts = (Invoke-PageEvaluate -Expression $TargetRowExpression) | ConvertFrom-Json
$state = Get-State
$focusin = [int]$state.focusin
$guard = 0
while (($state.inNav -ne $true -or $state.ringCount -ne 1) -and $guard -lt ([int]$rowsFacts.rows + 3)) {
    $state = Press-Arrow -App $app -Key 'up'
    Assert-Ring -State $state -Step ('header-up-{0}' -f $guard)
    Assert-Focusin -State $state -Expected $focusin -Step ('header-up-{0}' -f $guard)
    $guard++
}
if ($state.inNav -ne $true) { throw "header: the ring is not in the header after $guard x up, on $($state.uia)" }
# `up` goes to the nearest x (AD-6), and the column left by the held right depends on the timing of its repeats.
$guard = 0
while ([string]$state.uia -notlike 'nav-*' -and $guard -lt 3) {
    $state = Press-Arrow -App $app -Key 'left'
    Assert-Ring -State $state -Step ('header-left-{0}' -f $guard)
    Assert-Focusin -State $state -Expected $focusin -Step ('header-left-{0}' -f $guard)
    if ($state.inNav -ne $true) { Problem "header-left-${guard}: the ring left the header for $($state.uia)" }
    $guard++
}
if ([string]$state.uia -notlike 'nav-*') { Problem "header: the ring is on $($state.uia), expected a nav-* link" }
if ($state.ringInsideNav -ne $true) { Problem 'header: the ring does not fit inside the sticky header' }
if ($state.ringOnTop -ne $true) { Problem 'header: another element covers the ringed link' }
Save-Evidence -Stage 'ring-header' -Window $window

# b. Right to the icon.
[void](Invoke-PageEvaluate -Expression $PageSnapshotExpression)
$guard = 0
while ($state.uia -cne $IconUia -and $guard -lt 10) {
    $state = Press-Arrow -App $app -Key 'right'
    Assert-Ring -State $state -Step ('header-right-{0}' -f $guard)
    Assert-Focusin -State $state -Expected $focusin -Step ('header-right-{0}' -f $guard)
    if ($state.inNav -ne $true) { Problem "header-right-${guard}: the ring left the header for $($state.uia)" }
    $guard++
}
if ($state.uia -cne $IconUia) { throw "header: the ring did not reach the search icon, it is on $($state.uia), so OK is not pressed" }
if ($state.ringInsideNav -ne $true) { Problem 'search icon: the ring does not fit inside the sticky header' }
if ($state.fieldVisible -eq $true) { Problem 'search icon: the field is visible next to the icon' }
if (((Invoke-PageEvaluate -Expression $PageSnapshotSameExpression) | ConvertFrom-Json).sameActive -ne $true) { Problem 'search icon: activeElement changed under the ring' }
Save-Evidence -Stage 'ring-search-icon' -Window $window

# c. OK on the icon: Netflix itself gives the field its focus.
$deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
$oskOpenedBefore = Get-Count -App $app -Msg 'oskOpened'
$oskDeliveredBefore = Get-Count -App $app -Msg 'pageOskDelivered'
Note 'injected ok on the search icon'
$okAt = [System.Diagnostics.Stopwatch]::StartNew()
Send-Key -Vk $vks['ok']
$entered = Wait-For -Seconds 1 -Condition { $probe = Get-State; $probe.fieldVisible -eq $true -and $probe.activeIsField -eq $true }
$fieldMs = $okAt.ElapsedMilliseconds
Assert-OneDelivered -App $app -Key 'ok' -Before $deliveredBefore -Step 'search-icon-ok'
Wait-OskOpen -App $app -OpenedBefore $oskOpenedBefore -DeliveredBefore $oskDeliveredBefore -Step 'search-icon-ok'
$state = Get-State
# Ticket 8.4 changed this assertion: the ring on the field gave way to `input-active`, because the keyboard opens on the field's focus.
Assert-OskOpenState -State $state -Step 'search-icon-ok'
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'search-icon-ok'; entered = $entered; ms = $fieldMs })
if (-not $entered) { Problem "search icon: within 1 s no visible field with focus: visible $($state.fieldVisible), focus $($state.activeIsField)" }
$focusin++
Assert-Focusin -State $state -Expected $focusin -Step 'search-icon-ok'
if ($state.iconVisible -eq $true) { Problem 'search field: the icon is visible next to the open field' }
Save-Evidence -Stage 'ring-search-field' -Window $window

# d. Out of the field and back in. Ticket 8.4: the keyboard is open on the field, so the first key that leaves it is Back, which closes the keyboard; the page lets the field go.
Close-OskByBack -App $app -Step 'field-back'
$state = Get-State
Assert-Ring -State $state -Step 'field-back'
if ($state.activeIsField -eq $true) { Problem 'field-back: the field still has focus after the keyboard closed' }
Assert-Focusin -State $state -Expected $focusin -Step 'field-back'
$state = Walk-RingToField -App $app -Step 'field'
Assert-Ring -State $state -Step 'field-up'
# Before ticket 8.4 this was asserted at 11c, where the ring now gives way to `input-active`; here the ring is on the field in the header again.
if ($state.ringInsideNav -ne $true) { Problem 'search field: the ring does not fit inside the sticky header' }
if ($state.activeIsField -eq $true) { Problem 'field-up: a ring on the field gave it focus' }
Assert-Focusin -State $state -Expected $focusin -Step 'field-up'
$deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
$oskOpenedBefore = Get-Count -App $app -Msg 'oskOpened'
$oskDeliveredBefore = Get-Count -App $app -Msg 'pageOskDelivered'
Note 'injected ok on the search field'
Send-Key -Vk $vks['ok']
if (-not (Wait-For -Seconds 1 -Condition { (Get-State).activeIsField -eq $true })) { Problem 'field-ok: OK on the field gave it no focus within 1 s' }
Assert-OneDelivered -App $app -Key 'ok' -Before $deliveredBefore -Step 'field-ok'
Wait-OskOpen -App $app -OpenedBefore $oskOpenedBefore -DeliveredBefore $oskDeliveredBefore -Step 'field-ok'
$state = Get-State
Assert-OskOpenState -State $state -Step 'field-ok'
$focusin++
Assert-Focusin -State $state -Expected $focusin -Step 'field-ok'

# e. The keyboard types, with the D-pad (ticket 8.4; before it the probe typed with `Input.insertText`). The focus starts on q: down onto a, OK. One letter, which stays out of the evidence.
$screensBefore = Get-Count -App $app -Msg 'pageScreen'
Note 'keyboard: one letter into the field'
[void](Press-OskKey -App $app -Key 'down' -Step 'type')
$typedEntry = Press-OskKey -App $app -Key 'ok' -Step 'type'
if ($null -ne $typedEntry -and $typedEntry.data.typed -ne $true) { Problem 'typed: OK on the key typed nothing' }
$results = Wait-For -Seconds 8 -Condition { $probe = Get-State; $probe.onSearch -eq $true -and $probe.galleryCards -gt 0 }
$state = Get-State
# No cards says nothing about the driver, but cards on /search without its screen do.
$searchScreen = $results -and (Wait-For -Seconds 8 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'pageScreen' | Select-Object -Skip $screensBefore | Where-Object { $_.data.name -ceq 'search' }).Count -ge 1 })
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'typed'; results = $results; pageScreenSearch = $searchScreen; onSearch = $state.onSearch; galleryCards = $state.galleryCards; galleryLines = $state.galleryLines })
if (-not $results) { Stop-NotApplicable "no results after typing within 8 s: on /search $($state.onSearch), $($state.galleryCards) cards" }
if (-not $searchScreen) { Problem 'typed: cards on /search, but no pageScreen search within 8 s' }
if ($state.galleryLines -lt 2) { Stop-NotApplicable "the results have $($state.galleryLines) line, so the walk between lines cannot run" }

# f. Over the suggestions into the results. Ticket 8.4: Back closes the keyboard and the page puts the ring on the results; the walk to the field and the way down from it are the old ones.
Close-OskByBack -App $app -Step 'results-back-keyboard'
$state = Walk-RingToField -App $app -Step 'results-field'
Assert-Ring -State $state -Step 'results-field'
$suggestionsOnPage = [int]$state.suggestions
$stoppedOnSuggestions = $false
$guard = 0
while ($state.inGallery -ne $true -and $guard -lt 4) {
    $state = Press-Arrow -App $app -Key 'down'
    Assert-Ring -State $state -Step ('results-down-{0}' -f $guard)
    Assert-Focusin -State $state -Expected $focusin -Step ('results-down-{0}' -f $guard)
    if ($state.activeIsField -eq $true) { Problem "results-down-${guard}: the field still has focus" }
    if ($state.inSuggestions -eq $true) { $stoppedOnSuggestions = $true }
    $guard++
}
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'results-suggestions'; suggestions = $suggestionsOnPage; stopped = $stoppedOnSuggestions })
if ($suggestionsOnPage -gt 0 -and -not $stoppedOnSuggestions) { Problem "results: the page has $suggestionsOnPage suggestions, but the ring did not stop on them on the way down" }
if ($state.inGallery -ne $true) { throw "results: the ring is not on a card of gallery, it is on $($state.uia)" }
$column = [int]$state.column
$line = [int]$state.line
# The ring comes in below the field, near the end of the line, so the walk goes the way that has a card.
$along = if ($column -ge ([int]$state.lineLength - 1)) { 'left' } else { 'right' }
$back = if ($along -eq 'right') { 'left' } else { 'right' }
$alongDelta = if ($along -eq 'right') { 1 } else { -1 }
$state = Press-Arrow -App $app -Key $along
Assert-Ring -State $state -Step 'results-along'
Assert-Focusin -State $state -Expected $focusin -Step 'results-along'
if ($state.line -ne $line -or $state.column -ne ($column + $alongDelta)) { Problem "results-along: line $($state.line), column $($state.column), expected line $line, column $($column + $alongDelta)" }
$state = Press-Arrow -App $app -Key 'down'
Assert-Ring -State $state -Step 'results-line-down'
Assert-Focusin -State $state -Expected $focusin -Step 'results-line-down'
if ($state.line -ne ($line + 1) -or $state.column -ne ($column + $alongDelta)) { Problem "results-line-down: line $($state.line), column $($state.column), expected line $($line + 1), column $($column + $alongDelta)" }
$state = Press-Arrow -App $app -Key $back
Assert-Ring -State $state -Step 'results-back'
Assert-Focusin -State $state -Expected $focusin -Step 'results-back'
if ($state.line -ne ($line + 1) -or $state.column -ne $column) { Problem "results-back: line $($state.line), column $($state.column), expected line $($line + 1), column $column" }
$state = Press-Arrow -App $app -Key 'up'
Assert-Ring -State $state -Step 'results-line-up'
Assert-Focusin -State $state -Expected $focusin -Step 'results-line-up'
if ($state.line -ne $line -or $state.column -ne $column) { Problem "results-line-up: line $($state.line), column $($state.column), expected line $line, column $column" }
if ($state.onScreen -ne $true) { Problem 'results-line-up: the ring is not on the screen' }
Save-Evidence -Stage 'ring-results' -Window $window

if ((Invoke-PageEvaluate -Expression $MarkExpression) -ne $true) { throw 'results: no card with the ring to mark, so OK is not pressed' }
$deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
Note 'injected ok on a result'
Send-Key -Vk $vks['ok']
if (-not (Wait-For -Seconds 8 -Condition { $probe = Get-State; $probe.modal -eq $true -and $probe.uia -ceq 'play-button' })) { throw 'result-ok: no modal with the ring on play-button within 8 s' }
Assert-OneDelivered -App $app -Key 'ok' -Before $deliveredBefore -Step 'result-ok'
$state = Get-State
Assert-Ring -State $state -Step 'result-modal'
if ($state.inModal -ne $true) { Problem 'result-modal: the ring is not in the modal' }
if ($state.watch -eq $true) { throw 'result-ok: a title started' }
$guard = 0
while ($state.uia -cne 'previewModal-closebtn' -and $guard -lt 8) {
    $state = Press-Arrow -App $app -Key 'right'
    Assert-Ring -State $state -Step ('result-close-right-{0}' -f $guard)
    if ($state.inModal -ne $true) { throw "result-close: the ring left the modal for $($state.uia), so OK is not pressed" }
    $guard++
}
if ($state.uia -cne 'previewModal-closebtn') { throw "result-close: the ring is on $($state.uia), so OK is not pressed" }
$deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
Note 'injected ok on the close button'
Send-Key -Vk $vks['ok']
if (-not (Wait-For -Seconds 8 -Condition { -not (Get-State).modal })) { Problem 'result-close: OK on the close button did not close the modal within 8 s' }
Start-Sleep -Seconds 1
Assert-OneDelivered -App $app -Key 'ok' -Before $deliveredBefore -Step 'result-closed'
$state = Get-State
Assert-Ring -State $state -Step 'result-closed'
if ($state.isMark -ne $true) { Problem 'result-closed: without a key the ring is not on the clicked result' }
if ($state.onSearch -ne $true) { Problem 'result-closed: the page is not /search any more' }
if ($state.watch -eq $true) { throw 'result-closed: a title started' }

# g. Into the field on the real /search. The modal can move the page's focus, so the counter starts here.
$focusin = [int]$state.focusin
$guard = 0
while ($state.inNav -ne $true -and $guard -lt ([int]$state.line + 4)) {
    $state = Press-Arrow -App $app -Key 'up'
    Assert-Ring -State $state -Step ('search-field-up-{0}' -f $guard)
    Assert-Focusin -State $state -Expected $focusin -Step ('search-field-up-{0}' -f $guard)
    $guard++
}
$guard = 0
while ($state.uia -cne $FieldUia -and $guard -lt 10) {
    $state = Press-Arrow -App $app -Key 'right'
    Assert-Ring -State $state -Step ('search-field-right-{0}' -f $guard)
    Assert-Focusin -State $state -Expected $focusin -Step ('search-field-right-{0}' -f $guard)
    $guard++
}
if ($state.uia -cne $FieldUia) { throw "search-field: the ring did not reach the field, it is on $($state.uia), so OK is not pressed" }
if ($state.activeIsField -eq $true) { Problem 'search-field: a ring on the field gave it focus' }
$deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
$oskOpenedBefore = Get-Count -App $app -Msg 'oskOpened'
$oskDeliveredBefore = Get-Count -App $app -Msg 'pageOskDelivered'
$oskDroppedBefore = Get-Count -App $app -Msg 'pageOskDropped'
Note 'injected ok on the search field on /search'
Send-Key -Vk $vks['ok']
if (-not (Wait-For -Seconds 1 -Condition { (Get-State).activeIsField -eq $true })) { Problem 'search-field-ok: OK on the field gave it no focus within 1 s' }
Assert-OneDelivered -App $app -Key 'ok' -Before $deliveredBefore -Step 'search-field-ok'
Wait-OskOpen -App $app -OpenedBefore $oskOpenedBefore -DeliveredBefore $oskDeliveredBefore -Step 'search-field-ok'
$state = Get-State
Assert-OskOpenState -State $state -Step 'search-field-ok'
$focusin++
Assert-Focusin -State $state -Expected $focusin -Step 'search-field-ok'

# g2. textFocus and osk{active}, on the field with DOM focus above the results.
Assert-TextFocusEntries -App $app -Active $true -Step 'textfocus-field'
$factsBefore = Get-Count -App $app -Msg 'pageTextFocus'
# The keyboard opened by OK on the field above, and the product delivered `osk {active: true}` itself: its host entry is the delivery's result.
# Only the deliveries since the OK of 11g (`$oskDeliveredBefore`): exactly one `active: true` and no `active: false`, so the entries of 11c and 11d do not count.
$openDeliveries = @(Get-RunEntries -ProcessId $app.Id -Msg 'pageOskDelivered' | Select-Object -Skip $oskDeliveredBefore)
$deliveredOpen = if (@($openDeliveries | Where-Object { $_.data.active -eq $true }).Count -eq 1 -and @($openDeliveries | Where-Object { $_.data.active -eq $false }).Count -eq 0) { 'handled' } else { 'none' }
Start-Sleep -Seconds 1
$state = Get-State
$fieldStyle = (Invoke-PageEvaluate -Expression $FieldStyleExpression) | ConvertFrom-Json
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'osk-open'; delivered = $deliveredOpen; ringCount = $state.ringCount; activeIsField = $state.activeIsField; focusin = $state.focusin; style = $fieldStyle })
Note ("osk active: {0}, rings {1}, field focus {2}, caret {3}, shadow {4}, outline {5}" -f $deliveredOpen, $state.ringCount, $state.activeIsField, $fieldStyle.caret, $fieldStyle.shadow, $fieldStyle.outline)
if ($deliveredOpen -cne 'handled') { Problem "osk-open: the delivery gave $deliveredOpen" }
if ($state.ringCount -ne 0) { Problem "osk-open: $($state.ringCount) rings with the OSK open" }
if ($state.activeIsField -ne $true) { Problem 'osk-open: the field lost its DOM focus' }
if ($fieldStyle.caret -cne $InputActiveCaret) { Problem "osk-open: caret-color is $($fieldStyle.caret), expected $InputActiveCaret" }
if ($fieldStyle.shadow -cne $InputActiveShadow) { Problem "osk-open: box-shadow is $($fieldStyle.shadow), expected $InputActiveShadow" }
if ($fieldStyle.outline -cne 'none') { Problem "osk-open: outline-style is $($fieldStyle.outline)" }
Assert-Focusin -State $state -Expected $focusin -Step 'osk-open'
if ((Get-Count -App $app -Msg 'pageTextFocus') -ne $factsBefore) { Problem 'osk-open: a new pageTextFocus with the OSK open' }
Save-Evidence -Stage 'osk-input-active' -Window $window

# The remote's Back closes the keyboard and the product sends `osk {active: false}` (before ticket 8.4 the probe did).
$oskCloseDeliveredBefore = Get-Count -App $app -Msg 'pageOskDelivered'
Close-OskByBack -App $app -Step 'osk-close'
$closeDeliveries = @(Get-RunEntries -ProcessId $app.Id -Msg 'pageOskDelivered' | Select-Object -Skip $oskCloseDeliveredBefore)
$deliveredClose = if ($closeDeliveries.Count -eq 1 -and $closeDeliveries[0].data.active -eq $false) { 'handled' } else { 'none' }
$state = Get-State
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'osk-closed'; delivered = $deliveredClose; state = $state })
Note ("osk closed: {0}, ring on line {1}, column {2}, in gallery {3}, field focus {4}" -f $deliveredClose, $state.line, $state.column, $state.inGallery, $state.activeIsField)
if ($deliveredClose -cne 'handled') { Problem "osk-closed: the delivery gave $deliveredClose" }
Assert-Ring -State $state -Step 'osk-closed'
if ($state.inGallery -ne $true -or $state.line -ne 0 -or $state.column -ne 0) { Problem "osk-closed: the ring is on $($state.uia), line $($state.line), column $($state.column), expected the first card of gallery" }
if ($state.activeIsField -eq $true) { Problem 'osk-closed: the field still has focus' }
Assert-Focusin -State $state -Expected $focusin -Step 'osk-closed'
Assert-TextFocusEntries -App $app -Active $false -Step 'textfocus-closed'
if ((Get-Count -App $app -Msg 'pageTextFocus') -ne ($factsBefore + 1)) { Problem 'osk-closed: not exactly one new pageTextFocus' }
# A delivery that did not reach the page is `pageOskDropped`, which the counts above do not see; its reason goes to the evidence.
$oskDropped = @(Get-RunEntries -ProcessId $app.Id -Msg 'pageOskDropped' | Select-Object -Skip $oskDroppedBefore)
if ($oskDropped.Count -gt 0) { Problem ("osk: {0} x pageOskDropped since the OK of 11g, reasons {1}" -f $oskDropped.Count, (($oskDropped | ForEach-Object { $_.data.reason }) -join ', ')) }
Save-Evidence -Stage 'osk-closed-results' -Window $window

# h. A new document on /search: Netflix focuses the field by itself and the driver takes that back.
Assert-PageSilent -Step 'before-fresh-search'
$screensBefore = Get-Count -App $app -Msg 'pageScreen'
$freshFactsBefore = Get-Count -App $app -Msg 'pageTextFocus'
Note 'probe: a new document on /search'
Invoke-ProbeCommand -Method 'Page.navigate' -Parameters @{ url = (Invoke-PageEvaluate -Expression $SearchUrlExpression) }
Wait-NewDocument -Step 'fresh-search'
if (-not (Wait-For -Seconds 20 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'pageScreen' | Select-Object -Skip $screensBefore | Where-Object { $_.data.name -ceq 'search' }).Count -ge 1 })) { throw 'fresh-search: no pageScreen search within 20 s' }
Start-Sleep -Seconds 3
$state = Get-State
# A fact of the new document: the page sends `textFocus` only for a focus after its first `screen` (AD-6), so this is Netflix's late autofocus.
$lateAutofocus = @(Get-RunEntries -ProcessId $app.Id -Msg 'pageTextFocus' | Select-Object -Skip $freshFactsBefore | Where-Object { $_.data.active -eq $true }).Count -gt 0
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'fresh-search'; activeIsField = $state.activeIsField; lateAutofocus = $lateAutofocus; ringCount = $state.ringCount; focusin = $state.focusin; galleryCards = $state.galleryCards })
Note ("fresh /search after 3 s: field focus {0}, late autofocus {1}, rings {2}, focusin since the recorder {3}, cards {4}" -f $state.activeIsField, $lateAutofocus, $state.ringCount, $state.focusin, $state.galleryCards)
if ($state.activeIsField -eq $true -and -not $lateAutofocus) { Problem 'fresh-search: the field has focus 3 s after the first pageScreen, without a key and without a pageTextFocus {active: true} after it' }
if ($state.ringCount -ne 0) { Problem "fresh-search: $($state.ringCount) rings without a key" }
if ($state.galleryCards -lt 1) { Stop-NotApplicable 'no results on the new /search document' }
# Ticket 11.17 (DW-238): the keyboard may open late, so the counters settle before they are read; Wait-OskSettled does not close it here, the branch below does.
if (Wait-OskSettled -Step 'fresh-search' -NoClose) {
    # Ticket 8.4 (R1): the late autofocus opened the keyboard by itself, so the first key goes to it; Back closes it and the ring is on the first result.
    # Independent review of 11.17: the settle above can wait up to 6 s, so an autofocus that came during it is read again here, not only from before the wait.
    $lateAutofocus = @(Get-RunEntries -ProcessId $app.Id -Msg 'pageTextFocus' | Select-Object -Skip $freshFactsBefore | Where-Object { $_.data.active -eq $true }).Count -gt 0
    if (-not $lateAutofocus) { Problem 'fresh-search: the keyboard is open without a late autofocus' }
    Close-OskByBack -App $app -Step 'fresh-search-back'
    $state = Get-State
    Assert-Ring -State $state -Step 'fresh-search-back'
    if ($state.line -ne 0 -or $state.column -ne 0) { Problem "fresh-search-back: the ring is on line $($state.line), column $($state.column), expected the first result" }
    if ($state.activeIsField -eq $true) { Problem 'fresh-search-back: the field has focus' }
}
else {
    $state = Press-Arrow -App $app -Key 'down'
    Assert-Ring -State $state -Step 'fresh-search-down'
    if ($state.line -ne 0 -or $state.column -ne 0) { Problem "fresh-search-down: the first key put the ring on line $($state.line), column $($state.column), expected the first result" }
    if ($state.activeIsField -eq $true) { Problem 'fresh-search-down: the field has focus' }
}

# Back to a page of cards, which Home expects.
Assert-PageSilent -Step 'before-back-to-browse'
Note 'probe: back to /browse'
Invoke-ProbeCommand -Method 'Page.navigate' -Parameters @{ url = (Invoke-PageEvaluate -Expression $BrowseUrlExpression) }
Wait-NewDocument -Step 'back-to-browse'
[void](Wait-Browse)
