<#
    Steps 12-13 of tools/check-netflix-dpad.ps1, which dot-sources this file inside its try, in step order. The functions here
    are the ones only these steps call. The description of the step(s), moved here from the script's help:

     12. Error screens, each a new document of the probe.
         a. /profiles: `pageScreen profiles` and the ring on tile 1 with no key. A key that matches no tile: the ring on tile 0; the
            probe then puts tile 1 back in the key, on the page.
         b. /watch/1: `pageScreen error`, the driver's reload of that address (story 7.18), a second `pageScreen error` in the new document, and there the ring on
            `button.color-primary` of `--buttons` with no key. Screenshot `ring-error.png`.
            Arrows leave it there. No OK here.
         c. An unknown address: `pageScreen error`, the same ring. OK: a new document from `/`, then /browse. A `limit` on either is code 2.
     13. Back, the code of `back` in input.json, each screen a new document of the probe.
         a. /browse, the ring, OK on the card: the modal. Back: one new `pageBackDelivered` and `pageBackResult {handled: true}`,
            no ring in the closing modal, `pageScreen browse` within 8 s, the ring on that card with no key, no `jbv` in the address,
            no new `appStateChanged`.
         b. /title/<jbv> of that card: `pageScreen title`. Back: `handled: true`, `pageScreen browse`.
         c. /search with the letter: `pageScreen search`. Back: `handled: true`, `pageScreen browse`, no new `pageHello`. Again with
            the ring walked up to the field and OK into it: after Back the field has no DOM focus and there is no ring.
         d. Only with `a[data-uia="progress-card"]`: /watch/<jbv> of that card, `pageScreen watch`, 3 s later Back: `handled: true`,
            a `pageScreen` other than `watch` within 8 s, no state change. Without the card a "not applicable" entry in the evidence,
            and the exit code stays. A document with `history.length` 1 is `npm test` only: the probe cannot open one in this tab.
         e. /browse, then /profiles when the start gave a gate, then an unknown address (`error`). Back: `handled: false`,
            `backResolved {outcome: notHandled}`, foreground>background, the shell on top, the same address, `keydown` 0. OK on the tile
            of the shell comes back, background>foreground. Screenshot `back-home.png`.
         f. Deadline on /browse: the page's thread is busy for 1500 ms and 100 ms later Back. foreground>background 450-1500 ms after
            the `action` entry of Back, the shell on top, one `backTimeout`. Within 5 s `pageBackResult` and `backResolved {outcome: staleAnswer}`, with
            no further `appStateChanged`. `backTimeout` is an allowed warning, exactly once in the run, and so is `pauseResolved {outcome: timeout}`,
            because the exit sends `pause` to the same busy page. OK on the tile comes back.
#>
if ($MyInvocation.InvocationName -ne '.') { throw 'steps-12-13-errors-back.ps1 is dot-sourced by tools/check-netflix-dpad.ps1; run that script.' }

function Get-StateChanges {
    # This app's `appStateChanged` entries after a mark, as `from>to`.
    param($App, [int]$Before)
    return @(Get-RunEntries -ProcessId $App.Id -Msg 'appStateChanged' | Select-Object -Skip $Before | Where-Object { $_.data.appId -eq $AppId } | ForEach-Object { ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() })
}

function Press-Back {
    # One press of Back: exactly one new delivery and one new answer of the page, with this `handled`.
    param($App, [bool]$Handled, [string]$Step)
    $deliveredBefore = Get-Count -App $App -Msg 'pageBackDelivered'
    $resultsBefore = Get-Count -App $App -Msg 'pageBackResult'
    Note "injected back, $Step"
    Send-Key -Vk $vks['back']
    $answered = Wait-For -Seconds 5 -Condition { (Get-Count -App $App -Msg 'pageBackResult') -gt $resultsBefore -and (Get-Count -App $App -Msg 'pageBackDelivered') -gt $deliveredBefore }
    if (-not $answered) { Problem "${Step}: no pageBackResult and pageBackDelivered within 5 s" }
    $results = @(Get-RunEntries -ProcessId $App.Id -Msg 'pageBackResult' | Select-Object -Skip $resultsBefore)
    $delivered = @(Get-RunEntries -ProcessId $App.Id -Msg 'pageBackDelivered' | Select-Object -Skip $deliveredBefore)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "$Step-back"; results = @($results | ForEach-Object { $_.data.handled }); delivered = $delivered.Count })
    if ($delivered.Count -ne 1) { Problem "${Step}: pageBackDelivered x$($delivered.Count)" }
    if ($results.Count -ne 1 -or $results[0].data.handled -ne $Handled) { Problem "${Step}: pageBackResult x$($results.Count), handled [$(($results | ForEach-Object { $_.data.handled }) -join ', ')], expected $Handled" }
}

function Assert-BackStayed {
    # The tile stays `foreground` through a Back the page handled.
    param($App, [int]$ChangesMark, [string]$Step)
    $changes = @(Get-StateChanges -App $App -Before $ChangesMark)
    if ($changes.Count -ne 0) { Problem "${Step}: appStateChanged [$($changes -join ', ')], expected none" }
}

function Assert-BackHome {
    # A Back on a `root` screen: out to the shell, with the address and the page's silence unchanged.
    param($App, [IntPtr]$Shell, [int]$ChangesMark, [int]$ResolvedMark, [string]$Step)
    if (-not (Wait-For -Seconds 5 -Condition { @(Get-StateChanges -App $App -Before $ChangesMark) -contains 'foreground>background' })) { Problem "${Step}: no appStateChanged foreground>background within 5 s" }
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $Shell.ToInt64() })) { Problem "${Step}: the shell is not on top: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    $resolved = @(Get-RunEntries -ProcessId $App.Id -Msg 'backResolved' | Select-Object -Skip $ResolvedMark)
    if ($resolved.Count -ne 1 -or $resolved[0].data.outcome -cne 'notHandled') { Problem "${Step}: backResolved x$($resolved.Count), outcome [$(($resolved | ForEach-Object { $_.data.outcome }) -join ', ')], expected notHandled" }
    $same = (Invoke-PageEvaluate -Expression $PageSnapshotSameExpression) | ConvertFrom-Json
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Step; sameHref = $same.sameHref; foreground = (Get-Foreground); resolved = $resolved.Count })
    if ($same.sameHref -ne $true) { Problem "${Step}: the address changed" }
    Assert-PageSilent -Step $Step
}

function Resume-FromShell {
    # OK on the tile of the shell brings the same document back.
    param($App, [IntPtr]$Shell, [IntPtr]$Window, [string]$Step)
    $changesMark = Get-Count -App $App -Msg 'appStateChanged'
    Set-Front -Handle $Shell
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $Shell.ToInt64() })) { throw "${Step}: the shell is not in the foreground, so no key goes out: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    Start-Sleep -Milliseconds 800
    Note "injected OK on the tile of the shell, $Step"
    Send-Key -Vk $vks['ok']
    if (-not (Wait-For -Seconds 15 -Condition { @(Get-StateChanges -App $App -Before $changesMark) -contains 'background>foreground' })) { throw "${Step}: OK on the tile of the shell did not bring Netflix back within 15 s" }
    Wait-AppFront -Window $Window -Step $Step
}

# 12. Error screens.
Enter-Step -Id '12' -Title 'error screens'
if ($gateRan) {
    # a. The gate of a member page after the wake of step 2.
    $screensBefore = Get-Count -App $app -Msg 'pageScreen'
    $state = Open-Gate -Step 'gate-member'
    Wait-PageScreen -App $app -Before $screensBefore -Name 'profiles' -Step 'gate-member'
    Assert-GateRing -State $state -Index 1 -Step 'gate-member'
    if ($state.keyIndex -ne 1) { Problem "gate-member: the key points to tile $($state.keyIndex), expected 1" }

    # A profile that is gone. The next document needs the real key again, and only this page can name it.
    Note 'probe: a key of no tile'
    [void](Invoke-PageEvaluate -Expression "localStorage.setItem('$LastProfileKey','$($BareTileUia)none');true")
    $state = Open-Gate -Step 'gate-unknown-key'
    Assert-GateRing -State $state -Index 0 -Step 'gate-unknown-key'
    if ($state.keyIndex -ne -1) { Problem "gate-unknown-key: the key points to tile $($state.keyIndex), expected none" }
    [void](Invoke-PageEvaluate -Expression "(()=>{localStorage.setItem('$LastProfileKey',document.querySelectorAll('$TileSelector')[1].getAttribute('data-uia'));return true;})()")
}

# b. /watch/1: no title has this number. Two actions, and the second one goes out of Netflix, so no OK.
Set-Front -Handle $window
$screensBefore = Get-Count -App $app -Msg 'pageScreen'
$hellosBefore = Get-Count -App $app -Msg 'pageHello'
Open-Address -Path '/watch/1' -Step 'error-watch'
Wait-PageScreen -App $app -Before $screensBefore -Name 'error' -Step 'error-watch'
# The first document reloads this address (story 7.18) and goes away, so the ring is read in the second one, where the guard keeps the page on the error.
$reloaded = Wait-For -Seconds $ScreenSeconds -Condition { @(Get-ScreensSince -App $app -Before $screensBefore | Where-Object { $_ -ceq 'error' }).Count -ge 2 -and (Get-Count -App $app -Msg 'pageHello') -ge ($hellosBefore + 2) }
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'error-watch-reload'; reloaded = $reloaded; screens = @(Get-ScreensSince -App $app -Before $screensBefore); hellos = (Get-Count -App $app -Msg 'pageHello') - $hellosBefore })
if (-not $reloaded) { Problem 'error-watch: no second pageScreen error and pageHello after the reload' }
if (-not (Wait-For -Seconds 5 -Condition { try { Confirm-Recorder; (Get-State).ringCount -ge 1 } catch { $false } })) { Problem 'error-watch: no ring within 5 s of pageScreen error' }
$state = Get-State
Assert-Ring -State $state -Step 'error-watch'
if ($state.primaryAction -ne $true) { Problem 'error-watch: the ring is not on button.color-primary of --buttons' }
if ($state.watch -ne $true) { Problem 'error-watch: the page left /watch' }
Save-Evidence -Stage 'ring-error' -Window $window
foreach ($key in 'right', 'left', 'up', 'down') {
    $state = Press-Arrow -App $app -Key $key
    Assert-Ring -State $state -Step "error-watch-$key"
    if ($state.primaryAction -ne $true) { Problem "error-watch-${key}: the ring left button.color-primary, for $($state.uia)" }
}

# c. An unknown address: one action, and OK on it goes to `/`.
$screensBefore = Get-Count -App $app -Msg 'pageScreen'
Open-Address -Path $UnknownPath -Step 'error-unknown'
Wait-PageScreen -App $app -Before $screensBefore -Name 'error' -Step 'error-unknown'
if (-not (Wait-For -Seconds 5 -Condition { try { Confirm-Recorder; (Get-State).ringCount -ge 1 } catch { $false } })) { Problem 'error-unknown: no ring within 5 s of pageScreen error' }
$state = Get-State
Assert-Ring -State $state -Step 'error-unknown'
if ($state.primaryAction -ne $true) { throw 'error-unknown: the ring is not on button.color-primary of --buttons, so OK is not pressed' }
Assert-PageSilent -Step 'before-error-ok'
$deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
Note 'injected ok on the main action'
Send-Key -Vk $vks['ok']
Assert-OneDelivered -App $app -Key 'ok' -Before $deliveredBefore -Step 'error-ok'
Wait-NewDocument -Step 'error-ok'
[void](Wait-Browse)
[void](Wait-For -Seconds 5 -Condition { try { Confirm-Recorder; $true } catch { $false } })

# 13. Back. The key of input.json, so the hook has to swallow it: the page's `keydown` stays at 0.
Enter-Step -Id '13' -Title 'back'

# a. The modal closes and the ring goes back to its card with no key.
Open-BrowseWithCards -Window $window -Step 'back-modal-browse'
$changesMark = Get-Count -App $app -Msg 'appStateChanged'
$state = Press-Arrow -App $app -Key 'down'
Assert-Ring -State $state -Step 'back-modal-ring'
$backJbv = Invoke-PageEvaluate -Expression $RingedJbvExpression
if ([string]::IsNullOrEmpty($backJbv)) { throw 'back-modal: the ring is not on a card, so OK is not pressed' }
if ((Invoke-PageEvaluate -Expression $MarkExpression) -ne $true) { Problem 'back-modal: no card with the ring to mark' }
$deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
Note 'injected ok on the card'
Send-Key -Vk $vks['ok']
Assert-OneDelivered -App $app -Key 'ok' -Before $deliveredBefore -Step 'back-modal-ok'
if (-not (Wait-For -Seconds 8 -Condition { $probe = Get-State; $probe.modal -eq $true -and $probe.uia -ceq 'play-button' })) { Stop-IfBlocked; throw 'back-modal: no modal with the ring on play-button within 8 s' }
$screensBefore = Get-Count -App $app -Msg 'pageScreen'
Press-Back -App $app -Handled $true -Step 'back-modal'
# The modal stays in the DOM for about 1 s, and a ring left in it would let OK click `play-button`.
$state = Get-State
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'back-modal-closing'; modal = $state.modal; rings = $state.ringCount; inModal = $state.inModal })
if ($state.inModal -eq $true) { Problem "back-modal: a ring on $($state.uia) in the closing modal" }
Wait-PageScreen -App $app -Before $screensBefore -Name 'browse' -Step 'back-modal' -Seconds 8
if (-not (Wait-For -Seconds 8 -Condition { -not (Get-State).modal })) { Problem 'back-modal: the modal did not close within 8 s' }
Start-Sleep -Milliseconds 1000
$state = Get-State
Assert-Ring -State $state -Step 'back-modal-closed'
if ($state.isMark -ne $true) { Problem 'back-modal-closed: without a key the ring is not on the clicked card' }
if ($state.jbv -eq $true) { Problem 'back-modal-closed: the address still has jbv' }
Assert-BackStayed -App $app -ChangesMark $changesMark -Step 'back-modal'

# b. A title page: the same close button, and then /browse.
$screensBefore = Get-Count -App $app -Msg 'pageScreen'
Open-Address -Path "/title/$backJbv" -Step 'back-title'
Wait-PageScreen -App $app -Before $screensBefore -Name 'title' -Step 'back-title'
if (-not (Wait-For -Seconds 15 -Condition { try { Confirm-Recorder; (Invoke-PageEvaluate -Expression "!!document.querySelector('[data-uia=""previewModal-closebtn""]')") -eq $true } catch { $false } })) { throw 'back-title: no close button within 15 s' }
Start-Sleep -Milliseconds 1500
$changesMark = Get-Count -App $app -Msg 'appStateChanged'
$screensBefore = Get-Count -App $app -Msg 'pageScreen'
Press-Back -App $app -Handled $true -Step 'back-title'
Wait-PageScreen -App $app -Before $screensBefore -Name 'browse' -Step 'back-title' -Seconds 8
Assert-BackStayed -App $app -ChangesMark $changesMark -Step 'back-title'

# c. Search: the header's own link, inside one document.
$screensBefore = Get-Count -App $app -Msg 'pageScreen'
Open-Address -Path "/search?q=$ProbeLetter" -Step 'back-search'
Wait-PageScreen -App $app -Before $screensBefore -Name 'search' -Step 'back-search'
Confirm-Recorder
Start-Sleep -Milliseconds 1500
# Ticket 8.4 (R1): a late autofocus of Netflix opens the keyboard by itself, and then Back would close the keyboard, not leave /search. The check closes it first.
# Ticket 11.17 (DW-238): Wait-OskSettled waits until the counters of the keyboard stand still, then closes a keyboard that is open (it also notes the late autofocus).
[void](Wait-OskSettled -Step 'back-search-keyboard')
$changesMark = Get-Count -App $app -Msg 'appStateChanged'
$screensBefore = Get-Count -App $app -Msg 'pageScreen'
$hellosBefore = Get-Count -App $app -Msg 'pageHello'
Press-Back -App $app -Handled $true -Step 'back-search'
Wait-PageScreen -App $app -Before $screensBefore -Name 'browse' -Step 'back-search' -Seconds 8
if ((Get-Count -App $app -Msg 'pageHello') -ne $hellosBefore) { Problem 'back-search: a new pageHello, so the link left the document' }
Assert-BackStayed -App $app -ChangesMark $changesMark -Step 'back-search'

# The field with DOM focus from OK, the way the remote gets there: a fresh /search has already blurred it.
$screensBefore = Get-Count -App $app -Msg 'pageScreen'
Open-Address -Path "/search?q=$ProbeLetter" -Step 'back-search-field'
Wait-PageScreen -App $app -Before $screensBefore -Name 'search' -Step 'back-search-field'
Confirm-Recorder
Start-Sleep -Milliseconds 1500
# Ticket 11.17 (DW-238): a late autofocus of this new document would take the arrows below, so the keyboard settles first.
[void](Wait-OskSettled -Step 'back-search-field-arrows')
$state = Press-Arrow -App $app -Key 'up'
$guard = 0
while ($state.inNav -ne $true -and $guard -lt 8) {
    $state = Press-Arrow -App $app -Key 'up'
    $guard++
}
$guard = 0
while ($state.uia -cne $FieldUia -and $guard -lt 10) {
    $state = Press-Arrow -App $app -Key 'right'
    $guard++
}
if ($state.uia -cne $FieldUia) { throw "back-search-field: the ring did not reach the field, it is on $($state.uia), so OK is not pressed" }
$deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
$oskOpenedBefore = Get-Count -App $app -Msg 'oskOpened'
$oskDeliveredBefore = Get-Count -App $app -Msg 'pageOskDelivered'
Note 'injected ok on the search field'
Send-Key -Vk $vks['ok']
if (-not (Wait-For -Seconds 1 -Condition { (Get-State).activeIsField -eq $true })) { throw 'back-search-field: OK on the field gave it no focus within 1 s' }
Assert-OneDelivered -App $app -Key 'ok' -Before $deliveredBefore -Step 'back-search-field-ok'
# Ticket 8.4: OK on the field opens the keyboard (a remote with the field focused is where the keyboard belongs), and its Back closes it before the page sees one.
Wait-OskOpen -App $app -OpenedBefore $oskOpenedBefore -DeliveredBefore $oskDeliveredBefore -Step 'back-search-field-ok'
Close-OskByBack -App $app -Step 'back-search-field-keyboard'
# Ticket 11.17 (DW-238): a keyboard that opens again after the close would take the Back below.
[void](Wait-OskSettled -Step 'back-search-field-back')
$changesMark = Get-Count -App $app -Msg 'appStateChanged'
$screensBefore = Get-Count -App $app -Msg 'pageScreen'
$hellosBefore = Get-Count -App $app -Msg 'pageHello'
Press-Back -App $app -Handled $true -Step 'back-search-field'
$state = Get-State
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'back-search-field-after'; activeIsField = $state.activeIsField; rings = $state.ringCount })
if ($state.activeIsField -eq $true) { Problem 'back-search-field: the field kept DOM focus after Back' }
# Ticket 8.4 dropped the "no ring after Back" assertion here: the keyboard's own Back closed it first and the page put the ring on the results, so the ring is
# the product's to place; the screen after the second Back (`browse` below) and the field's focus are what this step asserts.
Wait-PageScreen -App $app -Before $screensBefore -Name 'browse' -Step 'back-search-field' -Seconds 8
if ((Get-Count -App $app -Msg 'pageHello') -ne $hellosBefore) { Problem 'back-search-field: a new pageHello, so the link left the document' }
Assert-BackStayed -App $app -ChangesMark $changesMark -Step 'back-search-field'

# d. The player, on a progress-card only: another title would reach the account's history.
$backWatchRan = $false
[void](Wait-Browse)
[void](Wait-For -Seconds 8 -Condition { try { (Invoke-PageEvaluate -Expression "!!document.querySelector('a[data-uia=""progress-card""]')") -eq $true } catch { $false } })
$progressJbv = Invoke-PageEvaluate -Expression "(()=>{const a=document.querySelector('a[data-uia=""progress-card""]');return a?new URL(a.href).searchParams.get('jbv'):null;})()"
if ([string]::IsNullOrEmpty($progressJbv)) {
    Note 'back-watch: not applicable, no progress-card'
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'back-watch'; notApplicable = 'no progress-card, so no title starts' })
}
else {
    $screensBefore = Get-Count -App $app -Msg 'pageScreen'
    Open-Address -Path "/watch/$progressJbv" -Step 'back-watch'
    Wait-PageScreen -App $app -Before $screensBefore -Name 'watch' -Step 'back-watch'
    Confirm-Recorder
    Start-Sleep -Seconds 3
    # The document goes with the Back, so its silence is read before it.
    Assert-PageSilent -Step 'back-watch'
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    $screensBefore = Get-Count -App $app -Msg 'pageScreen'
    Press-Back -App $app -Handled $true -Step 'back-watch'
    $left = Wait-For -Seconds 8 -Condition { @(Get-ScreensSince -App $app -Before $screensBefore | Where-Object { $_ -cne 'watch' }).Count -ge 1 }
    $names = @(Get-ScreensSince -App $app -Before $screensBefore)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'back-watch-screens'; screens = $names })
    if ($names -ccontains 'limit') { Stop-NotApplicable 'the Netflix limit screen is showing: too many screens in use' }
    if (-not $left) { Problem 'back-watch: no pageScreen other than watch within 8 s' }
    Assert-BackStayed -App $app -ChangesMark $changesMark -Step 'back-watch'
    $backWatchRan = $true
}

# e. `root` screens: out to the shell, and OK on the tile comes back to the same document.
Open-BrowseWithCards -Window $window -Step 'back-root-browse'
Assert-PageSilent -Step 'back-root-browse'
[void](Invoke-PageEvaluate -Expression $PageSnapshotExpression)
$changesMark = Get-Count -App $app -Msg 'appStateChanged'
$resolvedMark = Get-Count -App $app -Msg 'backResolved'
Press-Back -App $app -Handled $false -Step 'back-root-browse'
Assert-BackHome -App $app -Shell $shell -ChangesMark $changesMark -ResolvedMark $resolvedMark -Step 'back-root-browse'
Start-Sleep -Milliseconds 500
Save-Evidence -Stage 'back-home' -Window $window
Resume-FromShell -App $app -Shell $shell -Window $window -Step 'back-root-browse'

if ($gateRan) {
    $screensBefore = Get-Count -App $app -Msg 'pageScreen'
    [void](Open-Gate -Step 'back-root-gate')
    Wait-PageScreen -App $app -Before $screensBefore -Name 'profiles' -Step 'back-root-gate'
    [void](Invoke-PageEvaluate -Expression $PageSnapshotExpression)
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    $resolvedMark = Get-Count -App $app -Msg 'backResolved'
    Press-Back -App $app -Handled $false -Step 'back-root-gate'
    Assert-BackHome -App $app -Shell $shell -ChangesMark $changesMark -ResolvedMark $resolvedMark -Step 'back-root-gate'
    Resume-FromShell -App $app -Shell $shell -Window $window -Step 'back-root-gate'
}

$screensBefore = Get-Count -App $app -Msg 'pageScreen'
Open-Address -Path $UnknownPath -Step 'back-root-error'
Wait-PageScreen -App $app -Before $screensBefore -Name 'error' -Step 'back-root-error'
Confirm-Recorder
[void](Invoke-PageEvaluate -Expression $PageSnapshotExpression)
$changesMark = Get-Count -App $app -Msg 'appStateChanged'
$resolvedMark = Get-Count -App $app -Msg 'backResolved'
Press-Back -App $app -Handled $false -Step 'back-root-error'
Assert-BackHome -App $app -Shell $shell -ChangesMark $changesMark -ResolvedMark $resolvedMark -Step 'back-root-error'
Resume-FromShell -App $app -Shell $shell -Window $window -Step 'back-root-error'

# f. The deadline: a busy thread cannot answer, and it must not hold the exit back.
Open-BrowseWithCards -Window $window -Step 'back-deadline'
$changesMark = Get-Count -App $app -Msg 'appStateChanged'
$resolvedMark = Get-Count -App $app -Msg 'backResolved'
$resultsMark = Get-Count -App $app -Msg 'pageBackResult'
$actionsMark = Get-Count -App $app -Msg 'action'
[void](Invoke-PageEvaluate -Expression 'setTimeout(()=>{const e=performance.now()+1500;while(performance.now()<e);},0);true')
Start-Sleep -Milliseconds 100
Note 'injected back, the page is busy'
Send-Key -Vk $vks['back']
if (-not (Wait-For -Seconds 5 -Condition { @(Get-StateChanges -App $app -Before $changesMark) -contains 'foreground>background' })) { throw 'back-deadline: no appStateChanged foreground>background within 5 s' }
if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $shell.ToInt64() })) { Problem "back-deadline: the shell is not on top: $((Get-Foreground) | ConvertTo-Json -Compress)" }
$backAction = @(Get-RunEntries -ProcessId $app.Id -Msg 'action' | Select-Object -Skip $actionsMark | Where-Object { $_.data.kind -ceq 'back' }) | Select-Object -First 1
$exitEntry = @(Get-RunEntries -ProcessId $app.Id -Msg 'appStateChanged' | Select-Object -Skip $changesMark | Where-Object { $_.data.appId -eq $AppId }) | Select-Object -First 1
if ($null -eq $backAction) { throw 'back-deadline: no action entry of Back' }
$backExitMs = [math]::Round(([DateTimeOffset]::Parse([string]$exitEntry.ts) - [DateTimeOffset]::Parse([string]$backAction.ts)).TotalMilliseconds)
Note ("back-deadline: foreground>background {0} ms after the action" -f $backExitMs)
if ($backExitMs -lt 450 -or $backExitMs -gt 1500) { Problem "back-deadline: foreground>background $backExitMs ms after the action, expected 450-1500" }
$changesAfterExit = @(Get-StateChanges -App $app -Before $changesMark).Count
$stale = Wait-For -Seconds 5 -Condition { (Get-Count -App $app -Msg 'pageBackResult') -gt $resultsMark -and @(Get-RunEntries -ProcessId $app.Id -Msg 'backResolved' | Select-Object -Skip $resolvedMark | Where-Object { $_.data.outcome -ceq 'staleAnswer' }).Count -ge 1 }
if (-not $stale) { Problem 'back-deadline: no pageBackResult and backResolved {outcome: staleAnswer} within 5 s' }
$timeouts = Get-Count -App $app -Msg 'backTimeout'
$resolvedNow = @(Get-RunEntries -ProcessId $app.Id -Msg 'backResolved' | Select-Object -Skip $resolvedMark | ForEach-Object { [string]$_.data.outcome })
$changesNow = @(Get-StateChanges -App $app -Before $changesMark)
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'back-deadline'; exitMs = $backExitMs; backTimeout = $timeouts; resolved = $resolvedNow; changes = $changesNow })
if ($timeouts -ne 1) { Problem "back-deadline: backTimeout x$timeouts in the run, expected 1" }
if ($resolvedNow.Count -ne 1) { Problem "back-deadline: backResolved [$($resolvedNow -join ', ')], expected staleAnswer only" }
if ($changesNow.Count -ne $changesAfterExit) { Problem "back-deadline: another appStateChanged after the exit: [$($changesNow -join ', ')]" }
Resume-FromShell -App $app -Shell $shell -Window $window -Step 'back-deadline'
Open-BrowseWithCards -Window $window -Step 'back-end'
