<#
    Steps 8-10 of tools/check-netflix-dpad.ps1, which dot-sources this file inside its try, in step order. The functions here
    are the ones only these steps call. The description of the step(s), moved here from the script's help:

      8. Raw keys on /browse: trusted `ArrowDown`, `Tab`, `Enter` leave `scrollY`, `activeElement` and the address unchanged and
         the page's `keydown` counter at 0, while a control `Shift` reaches it, which proves these keys arrive.
      9. Cursor: `GetCursorInfo.hCursor` is 0 after 4 s still, not 0 300 ms after a 5 px `mouse_event`, 0 again 4 s later.
     10. Mouse: with the cursor hidden `mouse_event` clicks the ringed card: within 8 s `jbv` and the modal. Screenshot `mouse.png`.
         The probe closes the modal.
#>
if ($MyInvocation.InvocationName -ne '.') { throw 'steps-08-10-keys-cursor-mouse.ps1 is dot-sourced by tools/check-netflix-dpad.ps1; run that script.' }

function Get-CursorHandle {
    $info = New-Object 'NetflixDpad.Native+CURSORINFO'
    $info.cbSize = [System.Runtime.InteropServices.Marshal]::SizeOf($info)
    if (-not $native::GetCursorInfo([ref]$info)) { throw 'GetCursorInfo failed' }
    return $info.hCursor.ToInt64()
}

# 8. Raw keys on /browse.
Enter-Step -Id '8' -Title 'raw keys'
$keydownBefore = (Get-PageFacts).keydown
$scrollBefore = Invoke-PageEvaluate -Expression $PageSnapshotExpression
Send-TrustedKey -Key 'ArrowDown' -Vk 40
Send-TrustedKey -Key 'Tab' -Vk 9
Send-TrustedKey -Key 'Enter' -Vk 13 -Text "`r"
Start-Sleep -Milliseconds 500
$same = (Invoke-PageEvaluate -Expression $PageSnapshotSameExpression) | ConvertFrom-Json
$controlBefore = (Get-PageFacts).control
Send-TrustedKey -Key 'Shift' -Vk 16
Start-Sleep -Milliseconds 100
$rawFacts = Get-PageFacts
$rawKeydown = $rawFacts.keydown - $keydownBefore
Note ("raw keys: page keydown {0}, control keydown {1}, scrollY {2} -> {3}, same active element {4}, same address {5}" -f $rawKeydown, ($rawFacts.control - $controlBefore), $scrollBefore, $same.scrollY, $same.sameActive, $same.sameHref)
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'raw-keys-browse'; keydown = $rawKeydown; control = ($rawFacts.control - $controlBefore); scrollYBefore = $scrollBefore; scrollYAfter = $same.scrollY; sameActive = $same.sameActive; sameHref = $same.sameHref })
if ($rawKeydown -ne 0) { Problem (Get-PageKeysProblem -Step 'raw keys' -Keydown $rawKeydown -Facts $rawFacts -Last $rawKeydown) }
if (($rawFacts.control - $controlBefore) -lt 1) { Problem 'raw keys: the control Shift did not reach the page, so the probe keys prove nothing' }
if ($same.scrollY -ne $scrollBefore) { Problem "raw keys: scrollY moved from $scrollBefore to $($same.scrollY)" }
if ($same.sameActive -ne $true) { Problem 'raw keys: activeElement changed' }
if ($same.sameHref -ne $true) { Problem 'raw keys: the address changed' }

# 9. Idle cursor.
Enter-Step -Id '9' -Title 'cursor'
$rect = New-Object 'NetflixDpad.Native+RECT'
if (-not $native::GetWindowRect($window, [ref]$rect)) { throw 'GetWindowRect failed' }
[void]$native::SetCursorPos([int](($rect.Left + $rect.Right) / 2), [int](($rect.Top + $rect.Bottom) / 2))
Start-Sleep -Seconds $CursorHiddenSeconds
$stillHandle = Get-CursorHandle
$native::mouse_event($MOUSEEVENTF_MOVE, 5, 0, 0, [UIntPtr]::Zero)
Start-Sleep -Milliseconds 300
$movedHandle = Get-CursorHandle
Start-Sleep -Seconds $CursorHiddenSeconds
$againHandle = Get-CursorHandle
Note ("cursor: still {0}, after a move {1}, still again {2}" -f $stillHandle, $movedHandle, $againHandle)
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'cursor'; still = $stillHandle; moved = $movedHandle; again = $againHandle })
if ($stillHandle -ne 0) { Problem "cursor: hCursor is $stillHandle after $CursorHiddenSeconds s still, expected 0" }
if ($movedHandle -eq 0) { Problem 'cursor: hCursor is 0 right after a move' }
if ($againHandle -ne 0) { Problem "cursor: hCursor is $againHandle $CursorHiddenSeconds s after the move, expected 0" }

# 10. The physical mouse. Parked first: step 9 left a real move over a card, which opens Netflix's hover preview over its neighbours.
Enter-Step -Id '10' -Title 'mouse'
[void]$native::SetCursorPos($rect.Left + 2, $rect.Top + 2)
Start-Sleep -Seconds $CursorHiddenSeconds
$parkedHandle = Get-CursorHandle
if ($parkedHandle -ne 0) { Problem "mouse: the cursor is not hidden before the click, hCursor $parkedHandle" }
$mouseTarget = (Invoke-PageEvaluate -Expression $MouseTargetExpression) | ConvertFrom-Json
if ($null -eq $mouseTarget) { throw 'mouse: no card inside the screen to click' }
[void]$native::SetCursorPos($rect.Left + [int]([double]$mouseTarget.x * [double]$mouseTarget.dpr), $rect.Top + [int]([double]$mouseTarget.y * [double]$mouseTarget.dpr))
Start-Sleep -Milliseconds 120
$native::mouse_event($MOUSEEVENTF_LEFTDOWN, 0, 0, 0, [UIntPtr]::Zero)
Start-Sleep -Milliseconds 40
$native::mouse_event($MOUSEEVENTF_LEFTUP, 0, 0, 0, [UIntPtr]::Zero)
$mouseOpened = Wait-For -Seconds 8 -Condition { $state = Get-State; $state.jbv -and $state.modal }
$state = Get-State
Note ("mouse: opened {0}, watch {1}" -f $mouseOpened, $state.watch)
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'mouse'; parked = $parkedHandle; opened = $mouseOpened; watch = $state.watch })
if (-not $mouseOpened) { Problem 'mouse: no jbv in location.search and detail modal within 8 s of the click' }
if ($state.watch -eq $true) { throw 'mouse: the click started a title' }
Start-Sleep -Milliseconds 1500
if ($mouseOpened) {
    $state = Get-State
    Assert-Ring -State $state -Step 'mouse-opened'
    if ($state.uia -cne 'play-button' -or $state.inModal -ne $true) { Problem "mouse-opened: the ring is on $($state.uia), in the modal $($state.inModal), expected play-button in the modal" }
}
# A real click also gives the card DOM focus, which the product never does: the page's own style of it can show under the modal.
$activeStyle = (Invoke-PageEvaluate -Expression "(()=>{const a=document.activeElement,c=getComputedStyle(a);return JSON.stringify({tag:a.localName,focusVisible:a.matches(':focus-visible'),outline:c.outlineStyle,inlineShadow:a.style.getPropertyValue('box-shadow')!==''});})()") | ConvertFrom-Json
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'mouse-active'; active = $activeStyle })
Note ("mouse: active {0}, focus-visible {1}, outline {2}, inline shadow {3}" -f $activeStyle.tag, $activeStyle.focusVisible, $activeStyle.outline, $activeStyle.inlineShadow)
Save-Evidence -Stage 'mouse' -Window $window
if ($mouseOpened) {
    if ((Invoke-PageEvaluate -Expression $CloseModalExpression) -ne $true) { Problem 'mouse: no close button on the modal' }
    if (-not (Wait-For -Seconds 8 -Condition { -not (Get-State).modal })) { Problem 'mouse: the modal did not close within 8 s' }
}
