<#
    Steps 1-2 of tools/check-netflix-dpad.ps1, which dot-sources this file inside its try, in step order. The functions here
    are the ones only these steps call. The description of the step(s), moved here from the script's help:

      1. Start: OK on the tile, `pageHello {service: netflix, webdriver: false}`. A login form or the limit screen ends the run
         with code 2.
      2. Gate, when the start gives one; without it steps 2, 12a, the gate of 13e and the gate of 17 do not apply and the exit code is 2.
         First the document the start gave: 3 s with no key, the ring on the tile of the stored key or, without one, on tile 0, the
         same address, 0 tile clicks, 0 cards.
         Then the probe removes the key and opens /profiles, a new document. 3 s later, with no key: the ring on tile 0, the same address,
         0 tile clicks, 0 cards. Screenshot `ring-profile.png`. right along the tiles and left back, the edges stand, down and up
         stand, `add` and `manage` get no ring. right to tile 1. OK, at most 3 times 8 s apart: /browse. /profiles again: the key
         points to tile 1 and the ring stands on it. Screenshot `ring-profile-remembered.png`. `inject-power.ps1 -KeepRunning`:
         code 0, `cdpReconnected {trigger: renewSession}` after its marker, the ring on tile 1, 0 clicks. OK on the shell's tile
         comes back with the ring on tile 1, and OK gives /browse. A gate with fewer than 2 tiles is code 2.
#>
if ($MyInvocation.InvocationName -ne '.') { throw 'steps-01-02-start-gate.ps1 is dot-sourced by tools/check-netflix-dpad.ps1; run that script.' }

function Invoke-GateOk {
    # OK on the ringed tile, again when a click did nothing. True once /browse has cards.
    param($App, [int]$Index, [string]$Step)
    $browseWithCards = {
        try { $facts = (Invoke-PageEvaluate -Expression $ScreenFactsExpression) | ConvertFrom-Json; (Get-Screen -Facts $facts) -eq 'browse' -and $facts.cards -gt 0 } catch { $false }
    }
    for ($try = 1; $try -le $GateOkTries; $try++) {
        $state = $null
        try { $state = Get-State } catch { $state = $null }
        # The last OK did pick, and only the cards are slower than the wait for them: another OK has nothing to press.
        if ($try -gt 1 -and ($null -eq $state -or $state.tileCount -eq 0)) {
            $picked = Wait-For -Seconds $CardsSeconds -Condition $browseWithCards
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Step; try = $try; gateGone = $true; picked = $picked })
            if (-not $picked) { Stop-IfBlocked }
            return $picked
        }
        if ($state.tileIndex -ne $Index) { throw "${Step}: the ring is on tile $($state.tileIndex), expected $Index, so OK is not pressed" }
        $deliveredBefore = Get-Count -App $App -Msg 'pageActionDelivered'
        Note "injected ok on tile $Index, try $try"
        Send-Key -Vk $vks['ok']
        Assert-OneDelivered -App $App -Key 'ok' -Before $deliveredBefore -Step $Step
        $picked = Wait-For -Seconds $GateOkSeconds -Condition $browseWithCards
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Step; try = $try; picked = $picked })
        if ($picked) { return $true }
    }
    Stop-IfBlocked
    return $false
}

# 1. Start.
Enter-Step -Id '1' -Title 'start'
Start-Run -Exe (Join-Path $installApp (Split-Path -Leaf $MediaStation))
Start-Sleep -Seconds 2
$shell = Get-ShellHandle -App $app
Set-Front -Handle $shell
if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $shell.ToInt64() })) { throw "the shell is not in the foreground, so no key goes out: $((Get-Foreground) | ConvertTo-Json -Compress)" }
Start-Sleep -Milliseconds 800
Note 'injected OK'
Send-Key -Vk $vks['ok']
if (-not (Wait-For -Seconds 30 -Condition { (Get-Count -App $app -Msg 'appWindowAttached') -ge 1 })) { throw 'no appWindowAttached within 30s' }
if (-not (Wait-For -Seconds $HelloSeconds -Condition { (Get-Count -App $app -Msg 'pageHello') -ge 1 })) { Stop-NotApplicable "no pageHello within ${HelloSeconds}s: the page state is unreadable" }
if (-not (Wait-For -Seconds 15 -Condition { (Get-Count -App $app -Msg 'cdpConnected') -ge 1 })) { Stop-NotApplicable 'no cdpConnected within 15s: the page state is unreadable' }
$window = [IntPtr]([int64](Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached' | Select-Object -First 1).data.hwnd)

# 2. Gate. Before any click of the probe, which would count as the last profile.
Enter-Step -Id '2' -Title 'gate'
$startScreen = Wait-GateOrBrowse
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'start-screen'; screen = $startScreen })
$gateRan = $startScreen -eq 'gate'
if (-not $gateRan) {
    $script:noGate = 'the start gave no profile gate, so the steps of the gate did not run'
    Note $script:noGate
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'gate'; notApplicable = $script:noGate })
}
else {
    Set-Front -Handle $window
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() })) { throw "the app window is not in the foreground, so no key goes out: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    Start-Sleep -Milliseconds 800

    # The document the tile really gave, before the probe touches anything. The source profile can hold a key from real use.
    Wait-GateTiles -Step 'gate-start'
    if (-not (Wait-For -Seconds 5 -Condition { try { Confirm-Recorder; (Get-State).ringCount -ge 1 } catch { $false } })) { Problem 'gate-start: no ring within 5 s of the tiles' }
    [void](Invoke-PageEvaluate -Expression $PageSnapshotExpression)
    Start-Sleep -Seconds 3
    $state = Get-State
    Assert-GateRing -State $state -Index ([math]::Max([int]$state.keyIndex, 0)) -Step 'gate-start'
    if ($state.cards -ne 0) { Problem "gate-start: $($state.cards) cards under the gate" }
    if (((Invoke-PageEvaluate -Expression $PageSnapshotSameExpression) | ConvertFrom-Json).sameHref -ne $true) { Problem 'gate-start: the address changed with no key' }

    # No key, on a page that has never seen it.
    Note 'probe: the key is removed'
    [void](Invoke-PageEvaluate -Expression "localStorage.removeItem('$LastProfileKey');true")
    $state = Open-Gate -Step 'gate-first'
    Assert-GateRing -State $state -Index 0 -Step 'gate-first'
    if ($state.keyStored -eq $true) { Problem 'gate-first: the key is back, with no click' }
    if ($state.cards -ne 0) { Problem "gate-first: $($state.cards) cards under the gate" }
    if (((Invoke-PageEvaluate -Expression $PageSnapshotSameExpression) | ConvertFrom-Json).sameHref -ne $true) { Problem 'gate-first: the address changed with no key' }
    Save-Evidence -Stage 'ring-profile' -Window $window
    $tileCount = [int]$state.tileCount
    if ($tileCount -lt 2) { Stop-NotApplicable "the gate has $tileCount tile, so there is no other profile to pick" }

    # Along the tiles, and the edges stand: `add` is the next button in this line.
    for ($i = 1; $i -le $tileCount; $i++) {
        $state = Press-Arrow -App $app -Key 'right'
        Assert-GateRing -State $state -Index ([math]::Min($i, $tileCount - 1)) -Step ('gate-right-{0}' -f $i)
    }
    for ($i = $tileCount - 2; $i -ge -1; $i--) {
        $state = Press-Arrow -App $app -Key 'left'
        Assert-GateRing -State $state -Index ([math]::Max($i, 0)) -Step ('gate-left-{0}' -f $i)
    }
    # `manage` is the next button under this line.
    foreach ($key in 'down', 'up') {
        $state = Press-Arrow -App $app -Key $key
        Assert-GateRing -State $state -Index 0 -Step "gate-$key"
    }
    $state = Press-Arrow -App $app -Key 'right'
    Assert-GateRing -State $state -Index 1 -Step 'gate-second'

    if (-not (Invoke-GateOk -App $app -Index 1 -Step 'gate-ok')) { throw "gate-ok: no /browse with cards after $GateOkTries x OK" }

    # Back on the gate: only this document has the tiles the key can be compared with.
    $state = Open-Gate -Step 'gate-remembered'
    Assert-GateRing -State $state -Index 1 -Step 'gate-remembered'
    if ($state.keyIndex -ne 1) { Problem "gate-remembered: the key points to tile $($state.keyIndex), expected 1" }
    Save-Evidence -Stage 'ring-profile-remembered' -Window $window

    # A synthetic wake with the gate on the screen.
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    Note 'inject-power -KeepRunning'
    $injected = & powershell -NoProfile -ExecutionPolicy Bypass -File $injectPower -KeepRunning
    $injectExit = $LASTEXITCODE
    $global:LASTEXITCODE = 0
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'inject-power'; exit = $injectExit })
    if ($injectExit -ne 0) { Problem ("inject-power: exit code {0}: {1}" -f $injectExit, (@($injected | Where-Object { ([string]$_).StartsWith('FAIL') }) -join '; ')) }
    $reconnected = Wait-For -Seconds 15 -Condition {
        $run = @(Get-RunEntries -ProcessId $app.Id)
        $marker = 0..($run.Count - 1) | Where-Object { $run[$_].msg -ceq 'powerSignalInjected' } | Select-Object -First 1
        $null -ne $marker -and @($run | Select-Object -Skip $marker | Where-Object { $_.msg -ceq 'cdpReconnected' -and $_.data.trigger -ceq 'renewSession' }).Count -ge 1
    }
    if (-not $reconnected) { Problem 'wake: no cdpReconnected {trigger: renewSession} after the marker' }
    $state = Get-State
    Assert-GateRing -State $state -Index 1 -Step 'gate-woken'

    # The wake went to the shell; its tile brings the same document back.
    if (@(Get-RunEntries -ProcessId $app.Id -Msg 'appStateChanged' | Select-Object -Skip $changesMark | Where-Object { $_.data.appId -eq $AppId -and ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() -eq 'foreground>background' }).Count -lt 1) { Problem 'wake: no appStateChanged foreground>background' }
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    Set-Front -Handle $shell
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $shell.ToInt64() })) { throw "the shell is not in the foreground, so no key goes out: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    Start-Sleep -Milliseconds 800
    Note 'injected OK on the tile of the shell'
    Send-Key -Vk $vks['ok']
    if (-not (Wait-For -Seconds 15 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'appStateChanged' | Select-Object -Skip $changesMark | Where-Object { $_.data.appId -eq $AppId -and ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() -eq 'background>foreground' }).Count -ge 1 })) { throw 'wake: OK on the tile of the shell did not bring Netflix back within 15 s' }
    Set-Front -Handle $window
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() })) { throw "the app window is not in the foreground, so no key goes out: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    Start-Sleep -Milliseconds 800
    $state = Get-State
    Assert-GateRing -State $state -Index 1 -Step 'gate-back'
    if (-not (Invoke-GateOk -App $app -Index 1 -Step 'gate-back-ok')) { throw "gate-back-ok: no /browse with cards after $GateOkTries x OK" }
}
