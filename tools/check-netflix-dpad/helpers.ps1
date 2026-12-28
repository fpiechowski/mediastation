# The functions of tools/check-netflix-dpad.ps1 that its setup, its end or more than one step file use; it dot-sources this file at the top level.
if ($MyInvocation.InvocationName -ne '.') { throw 'helpers.ps1 is dot-sourced by tools/check-netflix-dpad.ps1; run that script.' }

function Test-ExtendedKey { param([int]$Vk) return @(0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2D, 0x2E) -contains $Vk }

function Send-KeyDown { param([byte]$Vk) $flags = if (Test-ExtendedKey -Vk $Vk) { 1 } else { 0 }; $native::keybd_event($Vk, 0, $flags, [UIntPtr]::Zero) }

function Send-KeyUp { param([byte]$Vk) $flags = if (Test-ExtendedKey -Vk $Vk) { 1 } else { 0 }; $native::keybd_event($Vk, 0, ($flags -bor 2), [UIntPtr]::Zero) }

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
    # An exact directory: `profiles\netflix` must not match `profiles\netflix-dpad-check`.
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
    $runIds.Add($script:app.Id)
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
    return [string](Select-SinglePageTarget -Targets ($json | ConvertFrom-Json)).webSocketDebuggerUrl
}

function Open-CdpSocket {
    param([System.Threading.CancellationToken]$Token)
    $socket = New-Object System.Net.WebSockets.ClientWebSocket
    $socket.Options.Proxy = $null
    # GetResult on these tasks writes a VoidTaskResult to the pipeline, which would become part of the return value.
    [void]$socket.ConnectAsync([Uri](Get-PageWebSocket), $Token).GetAwaiter().GetResult()
    return $socket
}

function Invoke-OnSocket {
    # One Runtime.evaluate on an open connection; without Runtime.enable the reply with this id is the only message.
    param([System.Net.WebSockets.ClientWebSocket]$Socket, [System.Threading.CancellationToken]$Token, [int]$Id, [string]$Expression)
    $request = @{ id = $Id; method = 'Runtime.evaluate'; params = @{ expression = $Expression; returnByValue = $true } } | ConvertTo-Json -Compress -Depth 5
    $bytes = [System.Text.Encoding]::UTF8.GetBytes($request)
    [void]$Socket.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $Token).GetAwaiter().GetResult()
    $buffer = New-Object byte[] 65536
    $text = New-Object System.Text.StringBuilder
    do {
        $received = $Socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $Token).GetAwaiter().GetResult()
        [void]$text.Append([System.Text.Encoding]::UTF8.GetString($buffer, 0, $received.Count))
    } while (-not $received.EndOfMessage)
    $reply = $text.ToString() | ConvertFrom-Json
    if ($null -eq $reply.result -or $null -ne $reply.result.exceptionDetails) { throw 'Runtime.evaluate failed' }
    return $reply.result.result.value
}

function Invoke-PageEvaluate {
    # One short-lived CDP connection and one Runtime.evaluate. A tool of this check, not the product's transport.
    param([string]$Expression)
    $cts = New-Object System.Threading.CancellationTokenSource 10000
    $socket = $null
    try {
        $socket = Open-CdpSocket -Token $cts.Token
        return Invoke-OnSocket -Socket $socket -Token $cts.Token -Id 1 -Expression $Expression
    }
    finally {
        if ($null -ne $socket) { $socket.Abort(); $socket.Dispose() }
        $cts.Dispose()
    }
}

function Send-TrustedKey {
    # A trusted key of the probe through its own CDP connection, the way a keyboard would reach the page; the product never does this.
    param([string]$Key, [int]$Vk, [string]$Text = '')
    $cts = New-Object System.Threading.CancellationTokenSource 10000
    $socket = $null
    try {
        $socket = Open-CdpSocket -Token $cts.Token
        $id = 1
        foreach ($type in 'keyDown', 'keyUp') {
            $parameters = @{ type = $type; key = $Key; code = $Key; windowsVirtualKeyCode = $Vk; nativeVirtualKeyCode = $Vk }
            if ($type -eq 'keyDown' -and $Text.Length -gt 0) { $parameters.text = $Text }
            $request = @{ id = $id; method = 'Input.dispatchKeyEvent'; params = $parameters } | ConvertTo-Json -Compress -Depth 5
            $bytes = [System.Text.Encoding]::UTF8.GetBytes($request)
            [void]$socket.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $cts.Token).GetAwaiter().GetResult()
            $buffer = New-Object byte[] 65536
            $answer = New-Object System.Text.StringBuilder
            do {
                $received = $socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $cts.Token).GetAwaiter().GetResult()
                [void]$answer.Append([System.Text.Encoding]::UTF8.GetString($buffer, 0, $received.Count))
            } while (-not $received.EndOfMessage)
            $reply = $answer.ToString() | ConvertFrom-Json
            if ($null -ne $reply.error) { throw "Input.dispatchKeyEvent failed: $($reply.error.message)" }
            $id++
        }
    }
    finally {
        if ($null -ne $socket) { $socket.Abort(); $socket.Dispose() }
        $cts.Dispose()
    }
}

function Invoke-ProbeCommand {
    # One CDP command of the probe over its own connection: Input.insertText and Page.navigate. The product sends neither.
    param([string]$Method, [hashtable]$Parameters)
    $cts = New-Object System.Threading.CancellationTokenSource 10000
    $socket = $null
    try {
        $socket = Open-CdpSocket -Token $cts.Token
        $request = @{ id = 1; method = $Method; params = $Parameters } | ConvertTo-Json -Compress -Depth 5
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($request)
        [void]$socket.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $cts.Token).GetAwaiter().GetResult()
        $buffer = New-Object byte[] 65536
        $answer = New-Object System.Text.StringBuilder
        do {
            $received = $socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $cts.Token).GetAwaiter().GetResult()
            [void]$answer.Append([System.Text.Encoding]::UTF8.GetString($buffer, 0, $received.Count))
        } while (-not $received.EndOfMessage)
        $reply = $answer.ToString() | ConvertFrom-Json
        # Only the method: the parameters hold the typed letter or an address.
        if ($null -ne $reply.error) { throw "$Method failed" }
    }
    finally {
        if ($null -ne $socket) { $socket.Abort(); $socket.Dispose() }
        $cts.Dispose()
    }
}

function Get-Screen {
    param([object]$Facts)
    # Escapes, not letters: Windows PowerShell reads this BOM-less file in the ANSI code page, and the Polish words would not match.
    $limitPattern = '(?i)too many (people|devices|screens)|more (devices|screens)|in use on (too many|another)|zbyt wiel\w* (os|urz\u0105dz|ekran)|zbyt du\u017co (os|urz\u0105dz|ekran)|limit (ekran\w*|urz\u0105dze\u0144)'
    if ([string]$Facts.limitText -match $limitPattern) { return 'limit' }
    if ([string]$Facts.path -match '(?i)^/login' -or $Facts.hasLoginForm -eq $true) { return 'login' }
    if ($Facts.hasError -eq $true) { return 'error' }
    if ($Facts.hasProfileGate -eq $true) { return 'profiles' }
    if ([string]$Facts.path -match '(?i)^/browse') { return 'browse' }
    return 'other'
}

function Wait-Browse {
    # To /browse with cards: the gate gets the probe's clicks, because its first click right after it appears did nothing when measured.
    # On the tile with the ring, because the driver remembers every click of a tile.
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($CardsSeconds)
    $clicks = 0
    $nextClick = [DateTimeOffset]::UtcNow
    $last = 'unread'
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        $facts = $null
        try { $facts = (Invoke-PageEvaluate -Expression $ScreenFactsExpression) | ConvertFrom-Json } catch { $facts = $null }
        if ($null -eq $facts) { $last = 'unread'; Start-Sleep -Seconds 1; continue }
        $last = Get-Screen -Facts $facts
        if ($last -eq 'limit') { Stop-NotApplicable 'the Netflix limit screen is showing: too many screens in use' }
        if ($last -eq 'login') { Stop-NotApplicable 'no Netflix session in profiles\netflix: the copy shows the login page' }
        if ($last -eq 'browse' -and $facts.cards -gt 0) { Note "browse with $($facts.cards) cards, after $clicks gate clicks"; return $clicks }
        if ($facts.profileButtons -gt 0 -and [DateTimeOffset]::UtcNow -ge $nextClick) {
            if ($clicks -ge $GateClicks) { Stop-NotApplicable "the profile gate is still showing after $GateClicks clicks" }
            try { [void](Invoke-PageEvaluate -Expression "(()=>{const t=[...document.querySelectorAll('$TileSelector')];const b=t.find((c)=>c.style.getPropertyValue('box-shadow')!=='')||t[0];if(b)b.click();return !!b;})()") }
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

function Stop-IfBlocked {
    # Code 2 when the page says why a step cannot go on; anything else is for the caller.
    $facts = $null
    try { $facts = (Invoke-PageEvaluate -Expression $ScreenFactsExpression) | ConvertFrom-Json } catch { $facts = $null }
    if ($null -eq $facts) { return }
    $screen = Get-Screen -Facts $facts
    if ($screen -eq 'limit') { Stop-NotApplicable 'the Netflix limit screen is showing: too many screens in use' }
    if ($screen -eq 'login') { Stop-NotApplicable 'no Netflix session in profiles\netflix: the copy shows the login page' }
}

function Wait-GateOrBrowse {
    # What the start of the tile gives, with no click: `gate` or `browse`. Code 2 for the login form, the limit screen and neither.
    $last = 'unread'
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($CardsSeconds)
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        $facts = $null
        try { $facts = (Invoke-PageEvaluate -Expression $ScreenFactsExpression) | ConvertFrom-Json } catch { $facts = $null }
        if ($null -eq $facts) { $last = 'unread'; Start-Sleep -Seconds 1; continue }
        $last = Get-Screen -Facts $facts
        if ($last -eq 'limit') { Stop-NotApplicable 'the Netflix limit screen is showing: too many screens in use' }
        if ($last -eq 'login') { Stop-NotApplicable 'no Netflix session in profiles\netflix: the copy shows the login page' }
        if ($facts.profileButtons -gt 0) { return 'gate' }
        if ($last -eq 'browse' -and $facts.cards -gt 0) { return 'browse' }
        Start-Sleep -Seconds 1
    }
    Stop-NotApplicable "no gate and no cards within ${CardsSeconds}s (last screen: $last)"
}

# The recorder lives on the wrapper of console.info, so the check adds no key to window. Alt is the check's own tap in Set-Front;
# Shift is the control key of the raw key step. Element references for comparing stay there too, so no title leaves the page.
# Each counted keydown also goes to `msKeys` (story 7.35), the last 500 of them: `k` is the key's name when it is a navigation key of
# web/page/runtime/raw-keys.ts (`SWALLOWED_KEYS`: ArrowUp to End, the space as `Space`), else `other`, so no typed letter leaves the
# page; `t` is `isTrusted`, which the CDP `Input.dispatchKeyEvent` of the product and of the probe also sets, so it is no proof
# of where a key came from; `f` whether the target is a text field. Since story 7.39 (DW-153) also `m`, the modifiers held
# (`ctrl`, `alt`, `shift`, `meta` in that order, joined by `+`, '' without any), and `r`, the key's `repeat`.
# Since ticket 8.19 (DW-267) `k` is also the key's UI Events name (`AudioVolumeUp`, `F5`, `ContextMenu`) when `e.key` is longer than one
# character, starts with a capital and has only letters and digits, so a key of a device is told from a typed one; a key whose `e.key` is
# one character (a letter, a digit, a Polish letter), lower-case text of a layout's ligature, or a key of typing (`Dead`, `Process` of an
# IME, `Compose`) stays `other`: no text leaves the page. Beside `msKeys` (whose entries keep their shape, which
# web/page/drivers/netflix/check-recorder.test.ts pins) two lists of the same length hold each key's time (`msKeyTimes`, `Date.now()`, ms
# UTC) and `keyCode` (`msKeyCodes`, 0 for `other`), so the check can say in which step and over which foreground a key came and whether
# input.json maps it. Get-PageFacts returns them as `keyTimes` and `keyCodes`, Add-PageKeyTimes puts them into the keys.
function Install-Recorder {
    return Invoke-PageEvaluate -Expression "(()=>{const o=console.info;const f=function(...a){f.msEntries.push(a.join(' '));return o.apply(console,a);};f.msEntries=[];f.msKeydown=0;f.msKeys=[];f.msKeyTimes=[];f.msKeyCodes=[];f.msControl=0;f.msFocusin=0;f.msRing=null;f.msMark=null;f.msPage=[];f.msTileClicks=0;console.info=f;const nav=['ArrowUp','ArrowDown','ArrowLeft','ArrowRight','Enter','Escape','Tab',' ','Backspace','PageUp','PageDown','Home','End'];window.addEventListener('keydown',(e)=>{if(e.key==='Shift')f.msControl++;else if(e.key!=='Alt'){f.msKeydown++;const t=e.target;const n=nav.includes(e.key)?(e.key===' '?'Space':e.key):((typeof e.key==='string'&&e.key.length>1&&/^[A-Z]/.test(e.key)&&e.key.replace(/[A-Za-z0-9]/g,'').length===0&&!['Dead','Process','Compose'].includes(e.key))?e.key:'other');f.msKeys.push({k:n,t:e.isTrusted===true,f:!!t&&typeof t.matches==='function'&&(t.matches('input, textarea, select')||t.isContentEditable===true),m:[e.ctrlKey?'ctrl':'',e.altKey?'alt':'',e.shiftKey?'shift':'',e.metaKey?'meta':''].filter((x)=>x!=='').join('+'),r:e.repeat===true});f.msKeyTimes.push(Date.now());f.msKeyCodes.push(n==='other'?0:(Number(e.keyCode)||0));if(f.msKeys.length>500){f.msKeys.shift();f.msKeyTimes.shift();f.msKeyCodes.shift();}}},true);window.addEventListener('focusin',()=>{f.msFocusin++;},true);document.addEventListener('click',(e)=>{if(e.target&&e.target.closest&&e.target.closest('$TileSelector'))f.msTileClicks++;},true);return 'installed';})()"
}

function Get-PageFacts {
    # `keys` are the entries of `msKeys` behind the `keydown` counter: steps 14 and 15 zero the counter, not the list.
    return (Invoke-PageEvaluate -Expression "JSON.stringify({entries:(console.info.msEntries||[]).filter((e)=>String(e).startsWith('[MediaStation]')).length,keydown:console.info.msKeydown,keys:(()=>{const n=console.info.msKeydown||0;return n>0?(console.info.msKeys||[]).slice(-n):[];})(),keyTimes:(()=>{const n=console.info.msKeydown||0;return n>0?(console.info.msKeyTimes||[]).slice(-n):[];})(),keyCodes:(()=>{const n=console.info.msKeydown||0;return n>0?(console.info.msKeyCodes||[]).slice(-n):[];})(),control:console.info.msControl,visibility:document.visibilityState,webdriver:navigator.webdriver,recorder:Array.isArray(console.info.msEntries)})") | ConvertFrom-Json
}

function Get-State { return (Invoke-PageEvaluate -Expression $StateExpression) | ConvertFrom-Json }

function Press-Arrow {
    # One press: one new pageActionDelivered with the key; returns the state after it.
    param($App, [string]$Key)
    $before = Get-Count -App $App -Msg 'pageActionDelivered'
    Note "injected $Key"
    Send-Key -Vk $vks[$Key]
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Count -App $App -Msg 'pageActionDelivered') -gt $before })) { Problem "${Key}: no pageActionDelivered within 5 s" }
    Start-Sleep -Milliseconds 300
    $new = @(Get-RunEntries -ProcessId $App.Id -Msg 'pageActionDelivered' | Select-Object -Skip $before)
    if ($new.Count -ne 1 -or $new[0].data.key -ne $Key) { Problem "${Key}: pageActionDelivered x$($new.Count), keys [$(($new | ForEach-Object { $_.data.key }) -join ', ')]" }
    return Get-State
}

function Assert-Ring {
    # One ring, the token untouched and, on a card, no transform and a radius.
    param([object]$State, [string]$Step)
    Note ("{0}: rings {1}, {2}, index {3}/{4}, row {5}, fromLast {6}, scrollY {7}, on screen {8}" -f $Step, $State.ringCount, $State.uia, $State.index, $State.visible, $State.rowIndex, $State.fromLast, $State.scrollY, $State.onScreen)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Step; state = $State })
    if ($State.ringCount -ne 1) { Problem "${Step}: $($State.ringCount) elements with the ring, expected 1" }
    if ($State.foreignShadow -ne 0) { Problem "${Step}: $($State.foreignShadow) cards with another inline box-shadow" }
    if ([string]::IsNullOrEmpty($State.radius) -or $State.radius -eq '0px') { Problem "${Step}: radius is '$($State.radius)'" }
    if ([string]$State.uia -like '*-card' -and $State.transform -ne 'none') { Problem "${Step}: transform is $($State.transform)" }
}

function Assert-OneDelivered {
    # After a press that does not go through Press-Arrow: exactly one new pageActionDelivered with this key.
    param($App, [string]$Key, [int]$Before, [string]$Step)
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Count -App $App -Msg 'pageActionDelivered') -gt $Before })) { Problem "${Step}: no pageActionDelivered within 5 s" }
    $new = @(Get-RunEntries -ProcessId $App.Id -Msg 'pageActionDelivered' | Select-Object -Skip $Before)
    if ($new.Count -ne 1 -or $new[0].data.key -ne $Key) { Problem "${Step}: pageActionDelivered x$($new.Count)" }
}

function Get-KeysBreakdown {
    # Pure: `[ArrowRight x24; isTrusted 24; field 0; repeat 23; modifiers none]` from the `keys` of Get-PageFacts, keys and
    # modifier sets (`alt x1, ctrl+shift x2`) in the order they first came. `isTrusted` is named as the property it counts:
    # CDP `Input.dispatchKeyEvent` sets it too, so it does not tell a key's source (DW-153).
    param([object[]]$Keys = @())
    # Counted by hand, in the order of the first key: Group-Object of PowerShell 7 sorts its groups by name, Windows PowerShell 5.1 does not.
    $counts = { param([string[]]$Names) $o = [ordered]@{}; foreach ($n in $Names) { $o[$n] = 1 + [int]$o[$n] }; (@($o.Keys | ForEach-Object { '{0} x{1}' -f $_, $o[$_] }) -join ', ') }
    $byKey = & $counts @($Keys | ForEach-Object { [string]$_.k })
    $trusted = @($Keys | Where-Object { $_.t -eq $true }).Count
    $field = @($Keys | Where-Object { $_.f -eq $true }).Count
    $repeat = @($Keys | Where-Object { $_.r -eq $true }).Count
    $byModifiers = & $counts @($Keys | Where-Object { ([string]$_.m).Length -gt 0 } | ForEach-Object { [string]$_.m })
    if ($byModifiers.Length -eq 0) { $byModifiers = 'none' }
    return '[{0}; isTrusted {1}; field {2}; repeat {3}; modifiers {4}]' -f $byKey, $trusted, $field, $repeat, $byModifiers
}

function ConvertTo-UnixMs {
    # A log `ts` as ms since the epoch UTC: pwsh 7 hands ConvertFrom-Json a DateTime, Windows PowerShell 5.1 a string.
    param($Value)
    # The log writes `Z`, but a stamp without a zone is still UTC, not the local time ToUniversalTime would assume.
    if ($Value -is [datetime] -and $Value.Kind -eq [System.DateTimeKind]::Unspecified) { $Value = [datetime]::SpecifyKind($Value, [System.DateTimeKind]::Utc) }
    if ($Value -is [datetime]) { return [int64]([DateTimeOffset]::new($Value.ToUniversalTime())).ToUnixTimeMilliseconds() }
    return [int64]([DateTimeOffset]::Parse([string]$Value, [System.Globalization.CultureInfo]::InvariantCulture, [System.Globalization.DateTimeStyles]::AssumeUniversal)).ToUnixTimeMilliseconds()
}

function Add-PageKeyTimes {
    # Pure: the `keys` of Get-PageFacts with the time `a` (ms UTC) and the `keyCode` `c` of each key put in from the parallel lists `keyTimes` and
    # `keyCodes` of the recorder. A missing list, or a 0 in it (a key with no time, an `other` key), leaves the field out: `other` never has a code.
    param([object[]]$Keys = @(), [object[]]$Times = @(), [object[]]$Codes = @())
    $result = New-Object System.Collections.Generic.List[object]
    for ($i = 0; $i -lt @($Keys).Count; $i++) {
        $entry = [ordered]@{}
        foreach ($property in $Keys[$i].PSObject.Properties) { $entry[$property.Name] = $property.Value }
        if ($i -lt @($Times).Count -and [int64]$Times[$i] -gt 0) { $entry['a'] = [int64]$Times[$i] }
        if ($i -lt @($Codes).Count -and [int]$Codes[$i] -gt 0) { $entry['c'] = [int]$Codes[$i] }
        $result.Add([pscustomobject]$entry)
    }
    return $result.ToArray()
}

function Get-ForegroundTimeline {
    # The `foregroundChanged` entries of the run as { at (ms UTC), owner, appId }, oldest first: who held the foreground, and since when.
    $entries = @(Get-RunEntries -ProcessId $script:app.Id -Msg 'foregroundChanged')
    return @($entries | ForEach-Object { [pscustomobject]@{ at = (ConvertTo-UnixMs $_.ts); owner = [string]$_.data.owner; appId = [string]$_.data.appId } })
}

function Get-MappedKeyCodes {
    # The key codes of input.json (`devices[].keys`, `"0x25"`) as numbers: the keys the product itself acts on. None without the file.
    $codes = New-Object System.Collections.Generic.List[int]
    if (-not (Test-Path -LiteralPath $inputPath)) { return @() }
    $config = Get-Content -LiteralPath $inputPath -Raw -Encoding UTF8 | ConvertFrom-Json
    foreach ($device in @($config.devices)) {
        if ($null -eq $device.keys) { continue }
        foreach ($property in $device.keys.PSObject.Properties) {
            $text = [string]$property.Name
            try { $codes.Add([Convert]::ToInt32($(if ($text -match '^0[xX]') { $text.Substring(2) } else { $text }), $(if ($text -match '^0[xX]') { 16 } else { 10 }))) } catch { }
        }
    }
    return @($codes.ToArray() | Select-Object -Unique)
}

function Get-PageKeyOrigins {
    # Pure (ticket 8.19, DW-267): where each key of the page's recorder came from. `Keys` are the `keys` of Get-PageFacts, `Steps` the
    # { id, at } of every Enter-Step, `Foreground` the { at, owner, appId } of Get-ForegroundTimeline, `MappedCodes` the key codes of input.json.
    # A key's step is the last one entered at or before its time `a` and its owner the last foreground entry at or before it; `unknown` for a key
    # with no time or nothing before it. Its class is `product` (a navigation name the product swallows, or a VK code of any device's `keys` in
    # input.json; the HID usages of `hid` have no browser keyCode and are not compared), `text` (`other`:
    # a typed character) or `device` (any other name, e.g. `AudioVolumeUp`: a key of a device the product never mapped, not the product's own).
    param([object[]]$Keys = @(), [object[]]$Steps = @(), [object[]]$Foreground = @(), [object[]]$MappedCodes = @())
    $nav = @('ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', 'Enter', 'Escape', 'Tab', 'Space', 'Backspace', 'PageUp', 'PageDown', 'Home', 'End')
    $mapped = @($MappedCodes | ForEach-Object { [int]$_ })
    $perKey = New-Object System.Collections.Generic.List[object]
    foreach ($key in @($Keys)) {
        $step = 'unknown'
        $owner = 'unknown'
        if ($null -ne $key.a) {
            $at = [int64]$key.a
            $lastStep = @($Steps | Where-Object { [int64]$_.at -le $at } | Select-Object -Last 1)
            if ($lastStep.Count -gt 0) { $step = [string]$lastStep[0].id }
            $lastForeground = @($Foreground | Where-Object { [int64]$_.at -le $at } | Select-Object -Last 1)
            if ($lastForeground.Count -gt 0) {
                $named = ('{0} {1}' -f $lastForeground[0].owner, $lastForeground[0].appId).Trim()
                if ($named.Length -gt 0) { $owner = $named }
            }
        }
        $name = [string]$key.k
        $class = if ($nav -contains $name -or ($null -ne $key.c -and $mapped -contains [int]$key.c)) { 'product' } elseif ($name -ceq 'other') { 'text' } else { 'device' }
        $perKey.Add([pscustomobject]@{ k = $name; step = $step; owner = $owner; class = $class })
    }
    # Groups by step and owner in the order their first key came: `in step 9 x2 [foreground app netflix-dpad-check; device x2]`.
    # By hand and in the order of the first key (Group-Object of PowerShell 7 sorts by name).
    $byGroup = [ordered]@{}
    foreach ($entry in $perKey) {
        $id = '{0}|{1}' -f $entry.step, $entry.owner
        if (-not $byGroup.Contains($id)) { $byGroup[$id] = New-Object System.Collections.Generic.List[object] }
        $byGroup[$id].Add($entry)
    }
    $groups = New-Object System.Collections.Generic.List[object]
    foreach ($id in $byGroup.Keys) {
        $members = $byGroup[$id]
        $first = $members[0]
        $classCounts = [ordered]@{}
        foreach ($member in $members) { $classCounts[$member.class] = 1 + [int]$classCounts[$member.class] }
        $classes = @($classCounts.Keys | ForEach-Object { '{0} x{1}' -f $_, $classCounts[$_] }) -join ', '
        $groups.Add([pscustomobject]@{ step = $first.step; owner = $first.owner; count = $members.Count; classes = $classes; text = ('in step {0} x{1} [foreground {2}; {3}]' -f $first.step, $members.Count, $first.owner, $classes) })
    }
    return [pscustomobject]@{
        text      = (@($groups | ForEach-Object { $_.text }) -join ', ')
        hasDevice = (@($perKey | Where-Object { $_.class -eq 'device' }).Count -gt 0)
        keys      = $perKey.ToArray()
        groups    = $groups.ToArray()
    }
}

function Assert-PageSilent {
    # A new document resets the recorder, so its counters are read before each one. A keydown gets its keys in the problem and a
    # `page-keys` record (story 7.35), so the next stray key shows its cause. Since ticket 8.19 (DW-267) the problem also names the step
    # in which each key came, the foreground owner and the class (`product`, `device`, `text`), and a key of a device is said to be one.
    param([string]$Step)
    $facts = Get-PageFacts
    if ($facts.entries -ne 0) { Problem "${Step}: console.info got [MediaStation] x$($facts.entries)" }
    if ($facts.keydown -ne 0) { Problem (Get-PageKeysProblem -Step $Step -Keydown $facts.keydown -Facts $facts) }
}

function Get-PageKeysProblem {
    # Ticket 11.17 (DW-272, DW-302): the text and `page-keys` record of a stray keydown, one format for every step and both checks:
    # `<step>: the page saw keydown x<n> <breakdown> <origins>[; <note>]<Suffix>`. `Facts` are those of Get-PageFacts, whose `keys` are the entries behind the
    # counter; `Last` keeps only that many keys from the end (a step that measures a delta). Without a key list the text is the count and `no key list`. The
    # origins are a diagnosis: an unreadable log or input.json loses only its part, never the step or the problem. The caller raises the text with Problem.
    param([string]$Step, [int]$Keydown, [object]$Facts = $null, [int]$Last = 0, [string]$Suffix = '')
    $allKeys = @(); $allTimes = @(); $allCodes = @()
    # Each list as it is, never filtered one by one: Add-PageKeyTimes pairs them by index.
    if ($null -ne $Facts) { if ($null -ne $Facts.keys) { $allKeys = @($Facts.keys) }; if ($null -ne $Facts.keyTimes) { $allTimes = @($Facts.keyTimes) }; if ($null -ne $Facts.keyCodes) { $allCodes = @($Facts.keyCodes) } }
    $skip = if ($Last -gt 0 -and $allKeys.Count -gt $Last) { $allKeys.Count - $Last } else { 0 }
    if ($skip -gt 0) { $allKeys = @($allKeys | Select-Object -Skip $skip); $allTimes = @($allTimes | Select-Object -Skip $skip); $allCodes = @($allCodes | Select-Object -Skip $skip) }
    $keys = @(Add-PageKeyTimes -Keys $allKeys -Times $allTimes -Codes $allCodes)
    if ($keys.Count -eq 0) {
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'page-keys'; step = $Step; keydown = $Keydown; keys = @(); breakdown = 'no key list'; origins = @() })
        return "${Step}: the page saw keydown x$Keydown (no key list)$Suffix"
    }
    $breakdown = Get-KeysBreakdown -Keys $keys
    $foreground = @(); try { $foreground = @(Get-ForegroundTimeline) } catch { Note "page key origins: no foreground timeline: $($_.Exception.Message)" }
    $mapped = @(); try { $mapped = @(Get-MappedKeyCodes) } catch { Note "page key origins: no key map of input.json: $($_.Exception.Message)" }
    $origins = try { Get-PageKeyOrigins -Keys $keys -Steps @($stepStarts.ToArray()) -Foreground $foreground -MappedCodes $mapped }
    catch { Note "page key origins unavailable: $($_.Exception.Message)"; [pscustomobject]@{ text = 'origins unavailable'; hasDevice = $false; groups = @() } }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'page-keys'; step = $Step; keydown = $Keydown; keys = $keys; breakdown = $breakdown; origins = $origins.groups })
    $note = if ($origins.hasDevice) { "; keys outside the product's key map come from a device, not the product" } else { '' }
    return "${Step}: the page saw keydown x$Keydown $breakdown $($origins.text)$note$Suffix"
}

function Wait-RingBack {
    # A state with no ring: Netflix can re-draw the row, and the product puts the ring back within a tick, so the state is read
    # again every 100 ms up to $RingGapMs. The gap goes to a `ring-gap` record; a ring still missing is the caller's Assert-Ring problem.
    param([object]$State, [string]$Step)
    if ($State.ringCount -ne 0) { return $State }
    $gap = [System.Diagnostics.Stopwatch]::StartNew()
    while ($State.ringCount -eq 0 -and $gap.ElapsedMilliseconds -lt $RingGapMs) {
        Start-Sleep -Milliseconds 100
        $State = Get-State
    }
    $ms = [math]::Round($gap.Elapsed.TotalMilliseconds)
    Note ("{0}: no ring at the read, after {1} ms rings {2}" -f $Step, $ms, $State.ringCount)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'ring-gap'; step = $Step; ms = $ms; ringCount = $State.ringCount })
    return $State
}

function Wait-NewDocument {
    # Page.navigate has answered: waits for a document without the recorder and installs it there.
    param([string]$Step)
    $fresh = Wait-For -Seconds 20 -Condition { try { (Get-PageFacts).recorder -eq $false } catch { $false } }
    if (-not $fresh) { throw "${Step}: no new document within 20 s" }
    [void](Install-Recorder)
}

function Confirm-Recorder {
    # A redirect can replace the document right after the recorder went in.
    if ((Get-PageFacts).recorder -ne $true) { [void](Install-Recorder) }
}

function Open-Address {
    # A new document through the probe. The page's silence is read first, because it resets the recorder; without a recorder the
    # new document could not be told from the old one. The address is built on the page, so it stays out of this script's output.
    param([string]$Path, [string]$Step)
    if ((Get-PageFacts).recorder -eq $true) { Assert-PageSilent -Step "before-$Step" } else { [void](Install-Recorder) }
    Note "probe: new document, $Step"
    Invoke-ProbeCommand -Method 'Page.navigate' -Parameters @{ url = (Invoke-PageEvaluate -Expression "location.origin+'$Path'") }
    Wait-NewDocument -Step $Step
}

function Get-ScreensSince {
    param($App, [int]$Before)
    return @(Get-RunEntries -ProcessId $App.Id -Msg 'pageScreen' | Select-Object -Skip $Before | ForEach-Object { [string]$_.data.name })
}

function Wait-PageScreen {
    # A `limit` can show up on any page of this account, and then the step does not apply.
    param($App, [int]$Before, [string]$Name, [string]$Step, [double]$Seconds = $ScreenSeconds)
    $seen = Wait-For -Seconds $Seconds -Condition { $names = @(Get-ScreensSince -App $App -Before $Before); ($names -ccontains $Name) -or ($names -ccontains 'limit') }
    $names = @(Get-ScreensSince -App $App -Before $Before)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "$Step-screens"; screens = $names })
    if ($names -ccontains 'limit' -and $Name -cne 'limit') { Stop-NotApplicable 'the Netflix limit screen is showing: too many screens in use' }
    if (-not $seen) { throw "${Step}: no pageScreen $Name within $Seconds s" }
}

function Wait-GateTiles {
    # The gate with tiles and the recorder in place.
    param([string]$Step)
    $found = Wait-For -Seconds 20 -Condition { try { Confirm-Recorder; (Get-State).tileCount -gt 0 } catch { $false } }
    if ($found) { return }
    Stop-IfBlocked
    throw "${Step}: no tiles of the gate within 20 s"
}

function Open-Gate {
    # A new document with the gate; returns the state 3 s later, which no key and no click may have changed.
    param([string]$Step)
    Open-Address -Path '/profiles' -Step $Step
    Wait-GateTiles -Step $Step
    [void](Invoke-PageEvaluate -Expression $PageSnapshotExpression)
    Start-Sleep -Seconds 3
    return Get-State
}

function Assert-GateRing {
    # The one ring on this tile, with no click of a tile in this document.
    param([object]$State, [int]$Index, [string]$Step)
    Assert-Ring -State $State -Step $Step
    if ($State.tileIndex -ne $Index) { Problem "${Step}: the ring is on tile $($State.tileIndex) of $($State.tileCount), on $($State.uia), expected tile $Index" }
    if ($State.tileClicks -ne 0) { Problem "${Step}: $($State.tileClicks) tile clicks, expected 0" }
}

function Assert-NoProfileId {
    # Only where it was found: the match itself must not reach the output either.
    param([string]$Text, [string]$Where)
    if ($Text -cmatch $ProfileIdPattern) { Problem "${Where}: a 26-character identifier" }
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

function Wait-AppFront {
    param([IntPtr]$Window, [string]$Step)
    Set-Front -Handle $Window
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $Window.ToInt64() })) { throw "${Step}: the app window is not in the foreground, so no key goes out: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    Start-Sleep -Milliseconds 800
}

function Open-BrowseWithCards {
    # /browse with cards, the recorder in place and the window in front: a new document of the probe.
    param([IntPtr]$Window, [string]$Step)
    Open-Address -Path '/browse' -Step $Step
    [void](Wait-Browse)
    if (-not (Wait-For -Seconds 15 -Condition { try { Confirm-Recorder; (Get-State).visible -gt 0 } catch { $false } })) { throw "${Step}: no card inside the screen within 15 s" }
    Wait-AppFront -Window $Window -Step $Step
}

function Get-WatchProbe { return (Invoke-PageEvaluate -Expression $WatchProbeExpression) | ConvertFrom-Json }

function Test-Near {
    param([double]$Value, [double]$Target, [double]$Tolerance)
    return [math]::Abs($Value - $Target) -le $Tolerance
}

function Test-TimeGrows {
    # `t` moves on the player's own clock, which a seek can stall for a moment.
    param([double]$From, [double]$Seconds = 5)
    return Wait-For -Seconds $Seconds -Condition { [double](Get-WatchProbe).t -gt ($From + 0.2) }
}

function Press-WatchKey {
    # One press on /watch: one new delivery and, with $Trusted, one new `trustedKeyDispatched` of that key; without it none.
    param($App, [string]$Key, [string]$Trusted = '', [string]$Step)
    $deliveredBefore = Get-Count -App $App -Msg 'pageActionDelivered'
    $dispatchedBefore = Get-Count -App $App -Msg 'trustedKeyDispatched'
    Note "injected $Key, $Step"
    Send-Key -Vk $vks[$Key]
    Assert-OneDelivered -App $App -Key $Key -Before $deliveredBefore -Step $Step
    if ($Trusted.Length -gt 0) { [void](Wait-For -Seconds 3 -Condition { (Get-Count -App $App -Msg 'trustedKeyDispatched') -gt $dispatchedBefore }) }
    else { Start-Sleep -Milliseconds 500 }
    $new = @(Get-RunEntries -ProcessId $App.Id -Msg 'trustedKeyDispatched' | Select-Object -Skip $dispatchedBefore)
    $expected = if ($Trusted.Length -gt 0) { 1 } else { 0 }
    if ($new.Count -ne $expected -or ($expected -eq 1 -and $new[0].data.key -cne $Trusted)) { Problem "${Step}: trustedKeyDispatched x$($new.Count), keys [$(($new | ForEach-Object { $_.data.key }) -join ', ')], expected $expected of '$Trusted'" }
}

# The clock of the held key of step 14f: a function, so that the self-test of the step can run on simulated time.
function New-HoldClock { return [System.Diagnostics.Stopwatch]::StartNew() }
