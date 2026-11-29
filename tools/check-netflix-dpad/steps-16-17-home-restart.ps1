<#
    Steps 16-17 of tools/check-netflix-dpad.ps1, which dot-sources this file inside its try, in step order. The functions here
    are the ones only these steps call. The description of the step(s), moved here from the script's help:

     16. Home: foreground>background. No `[MediaStation]` page entry, `keydown` 0, `navigator.webdriver` false, no warn or error
         in the log except `appIconMissing`, that `backTimeout`, its `pauseResolved {outcome: timeout}` and that `trustedKeyRejected`.
     17. Restart on the same copy: the app closes, a second run starts the tile, the gate has the ring on the remembered tile with no
         key; a start that draws no gate gets /profiles, a new document of the probe, for the same check, and the verdict and `summary` say so. Then `Network.clearBrowserCookies` on the copy and /browse: after the deadline `pageScreen error` on the login page, the
         ring on `continue-button`, no click and no focus in a form field. Screenshot `ring-login.png`.
         The login takes one of four paths (story 7.39, DW-113), in a `login-path` record and `summary.results.loginPath`, decided
         by the first `error` or `profiles` among the `pageScreen` names of a try: `error` checks the login page as above;
         `profiles` (Netflix brought the session back and redirected to the gate) clears the cookies once more and opens /browse
         again, and then `error` is `profiles-then-error` with the same check, while a second `profiles` is `gap`: no check of the
         ring, a `loginGap` reason on its own line of the verdict and code 2 when nothing else failed. Any other screen, or none
         within $ScreenSeconds, is `other`: a problem, and `Assert-Levels` still runs. A `limit` in either try is not applicable.
#>
if ($MyInvocation.InvocationName -ne '.') { throw 'steps-16-17-home-restart.ps1 is dot-sourced by tools/check-netflix-dpad.ps1; run that script.' }

function Assert-Levels {
    # The level and name only: `data` can hold an address, and problems go to measurements.jsonl. The full entry is in the app log.
    param([object[]]$Entries)
    foreach ($entry in @($Entries | Where-Object { $_.level -in @('warn', 'error') -and $allowed -notcontains $_.msg })) {
        Problem ("unexpected log {0}: {1}" -f $entry.level, $entry.msg)
    }
}

function Wait-LoginTry {
    # One try of the login: the cookies of the copy cleared, /browse, and the `pageScreen` names of the run since then, up to
    # $ScreenSeconds or the first `error`, `profiles` or `limit`. The names go to a `<Step>-screens` record and are returned;
    # a `limit` makes the step not applicable.
    param($App, [string]$Step)
    # The copy loses its session, which this check never does to the real profile.
    if ((Split-Path -Leaf $profileDir) -cne $AppId) { throw "Refusing to clear the cookies of $profileDir." }
    Note 'probe: the cookies of the copy are cleared'
    Invoke-ProbeCommand -Method 'Network.clearBrowserCookies' -Parameters @{}
    $before = Get-Count -App $App -Msg 'pageScreen'
    Open-Address -Path '/browse' -Step $Step
    [void](Wait-For -Seconds $ScreenSeconds -Condition { $seen = @(Get-ScreensSince -App $App -Before $before); ($seen -ccontains 'error') -or ($seen -ccontains 'profiles') -or ($seen -ccontains 'limit') })
    $names = @(Get-ScreensSince -App $App -Before $before)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "$Step-screens"; screens = $names })
    if ($names -ccontains 'limit') { Stop-NotApplicable 'the Netflix limit screen is showing: too many screens in use' }
    return $names
}

function Invoke-LoginStep {
    # The login of step 17 (story 7.39, DW-113): one try, a second one after `profiles`, then the path (see the header).
    # Only `error` and `profiles-then-error` read the ring, so a page without the recorder is never read as silent or not.
    param($App, [IntPtr]$Window)
    $screens = [ordered]@{}
    $step = 'login'
    $names = @(Wait-LoginTry -App $App -Step $step)
    $screens[$step] = $names
    $first = [string]($names | Where-Object { $_ -ceq 'error' -or $_ -ceq 'profiles' } | Select-Object -First 1)
    if ($first -ceq 'profiles') {
        Note 'login: the profile gate after the cookies were cleared, so they are cleared once more'
        $step = 'login-retry'
        $names = @(Wait-LoginTry -App $App -Step $step)
        $screens[$step] = $names
        $first = [string]($names | Where-Object { $_ -ceq 'error' -or $_ -ceq 'profiles' } | Select-Object -First 1)
        $path = if ($first -ceq 'error') { 'profiles-then-error' } elseif ($first -ceq 'profiles') { 'gap' } else { 'other' }
    }
    else { $path = if ($first -ceq 'error') { 'error' } else { 'other' } }
    Note "login: path $path"
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'login-path'; path = $path; screens = $screens })
    if ($path -ceq 'gap') {
        $script:loginGap = 'step 17: after the cookies of the copy were cleared twice Netflix showed the profile gate both times, not the login page, so the ring of the login page was not checked (DW-113)'
    }
    elseif ($path -ceq 'other') { Problem ("${step}: pageScreen [{0}] within $ScreenSeconds s, expected error or profiles" -f ($names -join ', ')) }
    else {
        if (-not (Wait-For -Seconds 5 -Condition { try { Confirm-Recorder; (Get-State).ringCount -ge 1 } catch { $false } })) { Problem 'login: no ring within 5 s of pageScreen error' }
        $state = Get-State
        Assert-Ring -State $state -Step 'login'
        if ($state.uia -cne 'continue-button') { Problem "login: the ring is on $($state.uia), expected continue-button" }
        if ($state.activeInField -eq $true) { Problem "login: the field $($state.activeUia) has focus" }
        Save-Evidence -Stage 'ring-login' -Window $Window
        Assert-PageSilent -Step 'login'
    }
    return $path
}

# 16. Home and the page's silence.
Enter-Step -Id '16' -Title 'Home'
$changesMark = Get-Count -App $app -Msg 'appStateChanged'
Note 'injected home'
Send-Key -Vk $vks['home']
if (-not (Wait-For -Seconds 5 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'appStateChanged' | Select-Object -Skip $changesMark | Where-Object { $_.data.appId -eq $AppId -and ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() -eq 'foreground>background' }).Count -ge 1 })) { Problem 'Home: no appStateChanged foreground>background within 5 s' }
Start-Sleep -Milliseconds 500
$finalFacts = Get-PageFacts
Note ("final: [MediaStation] entries {0}, keydown {1}, webdriver {2}" -f $finalFacts.entries, $finalFacts.keydown, $finalFacts.webdriver)
if ($finalFacts.recorder -ne $true) { Problem 'the recorder is gone: the page got a new document during the run' }
if ($finalFacts.entries -ne 0) { Problem "console.info got [MediaStation] x$($finalFacts.entries)" }
if ($finalFacts.keydown -ne 0) { Problem (Get-PageKeysProblem -Step 'final' -Keydown $finalFacts.keydown -Facts $finalFacts) }
if ($finalFacts.webdriver -ne $false) { Problem 'navigator.webdriver is not false' }
Assert-Levels -Entries @(Get-RunEntries -ProcessId $app.Id)
# `$allowed` holds for the whole run, so the one rejection of step 14g is counted here too.
$rejectedExpected = if ($watchKeysRan) { 1 } else { 0 }
$rejectedInRun = Get-Count -App $app -Msg 'trustedKeyRejected'
if ($rejectedInRun -ne $rejectedExpected) { Problem "trustedKeyRejected x$rejectedInRun in the run, expected $rejectedExpected" }
# `$allowed` holds for the whole run too: the only `pauseResolved` warning is the timeout of the busy page in step 13f.
$pauseWarnings = @(Get-RunEntries -ProcessId $app.Id -Msg 'pauseResolved' | Where-Object { $_.level -ceq 'warn' } | ForEach-Object { [string]$_.data.outcome })
if (($pauseWarnings -join ',') -cne 'timeout') { Problem "pauseResolved warnings [$($pauseWarnings -join ', ')] in the run, expected one timeout" }
$summary = [ordered]@{ entries = $finalFacts.entries; keydown = $finalFacts.keydown; webdriver = $finalFacts.webdriver; rtt = $rtt; lastDeliveredAfterReleaseMs = $lastDelayMs; openedMs = $openedMs; cursor = @{ still = $stillHandle; moved = $movedHandle; again = $againHandle }; mouseOpened = $mouseOpened; backDeadlineExitMs = $backExitMs; backWatchRan = $backWatchRan; watchKeysRan = $watchKeysRan; watchKeysNotApplicable = $watchKeysNotApplicable; watchKeysStopped = $watchKeysStopped; watchKeys = $watchKeys; watchKeysR5 = $script:watchR5; episodePromptsRan = $episodePromptsRan; episodePrompts = $promptResult; episodePromptGaps = @($promptGaps) }

# 17. Restart on the same copy, whose key has to survive it, and at the very end a copy without a session.
Enter-Step -Id '17' -Title 'restart'
[void]$app.CloseMainWindow()
if (-not $app.WaitForExit(15000)) { throw 'restart: the app did not close within 15 s' }
if (-not (Wait-For -Seconds 15 -Condition { (Get-ProfileProcesses).Count -eq 0 })) { Stop-Profile }
Start-Run -Exe (Join-Path $installApp (Split-Path -Leaf $MediaStation))
Start-Sleep -Seconds 2
$shell = Get-ShellHandle -App $app
Set-Front -Handle $shell
if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $shell.ToInt64() })) { throw "restart: the shell is not in the foreground, so no key goes out: $((Get-Foreground) | ConvertTo-Json -Compress)" }
Start-Sleep -Milliseconds 800
Note 'injected OK'
Send-Key -Vk $vks['ok']
if (-not (Wait-For -Seconds 30 -Condition { (Get-Count -App $app -Msg 'appWindowAttached') -ge 1 })) { throw 'restart: no appWindowAttached within 30s' }
if (-not (Wait-For -Seconds $HelloSeconds -Condition { (Get-Count -App $app -Msg 'pageHello') -ge 1 })) { Stop-NotApplicable "restart: no pageHello within ${HelloSeconds}s" }
if (-not (Wait-For -Seconds 15 -Condition { (Get-Count -App $app -Msg 'cdpConnected') -ge 1 })) { Stop-NotApplicable 'restart: no cdpConnected within 15s' }
$window = [IntPtr]([int64](Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached' | Select-Object -First 1).data.hwnd)
$startScreen = Wait-GateOrBrowse
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'restart-screen'; screen = $startScreen })
$summary['restartScreen'] = $startScreen
if ($gateRan) {
    # Since step 13 exists the start has drawn no gate on any run, with or without the /watch of 13d (DW-89); the cause is not known, and the key has to survive either way.
    if ($startScreen -eq 'gate') {
        Wait-GateTiles -Step 'restart'
        Start-Sleep -Seconds 3
        $state = Get-State
    }
    else {
        Note 'restart: no gate on the start, so the probe opens /profiles'
        $state = Open-Gate -Step 'restart'
    }
    Assert-GateRing -State $state -Index 1 -Step 'restart'
    if ($state.keyIndex -ne 1) { Problem "restart: the key points to tile $($state.keyIndex), expected 1" }
}

# At the very end a copy without a session: the login page, or the profile gate twice (see the header).
$summary['loginPath'] = Invoke-LoginStep -App $app -Window $window
Assert-Levels -Entries @(Get-RunEntries -ProcessId $app.Id)
