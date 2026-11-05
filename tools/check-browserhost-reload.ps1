<#
.SYNOPSIS
    Story 7.3 check (AD-10, DW-56): after a CDP outage BrowserHost leaves the same document alone, even after
    `history.pushState`, gives a document replaced during the outage one silent `Page.reload`, and when that reload brings
    no `hello` the tile fails at the deadline and J4 restores the app, live on this machine.

.DESCRIPTION
    Windows PowerShell, no elevation: the outage is RenewSession after a synthetic wake, not a TCP reset, and both
    triggers use the same reconnect loop. The published app is copied to %TEMP% with the test-only sample driver
    `browserhost-sample` (a public https start page), and runs a throwaway web tile `browserhost-check` (cdpPort 9237) with
    its own profile `profiles\browserhost-check`, deleted before and after the run; never `profiles\netflix`. Only in the
    copy, `page\runtime.js` is wrapped so that a document with `ms-silent=1` in its query stays silent (step 3). The real
    `apps.json` is put back in `finally`. The harness stays off. While `foreground.lock` of the pause measurement names a
    live process the script waits, because a live browser check needs the foreground.

      1. Same document: start up to `pageHello`. A separate short CDP connection reads `performance.timeOrigin` and calls
         `history.pushState`. A synthetic wake gives `cdpReconnected {trigger: renewSession}`. Asserts: no `pageReloaded`
         and no `cdpDocumentReplaced`, the same `timeOrigin`, the changed `location.pathname`, the same `pageHello` count,
         no `cdpLost`, the same `appStateChanged` count and MediaStation in the foreground 5 s later.
      2. Replaced document: past the wake gate's 5 s window, a CDP connection is opened first, the wake follows, and that
         connection at once sends `location.href = <same page with ?swap=N>`, so the commit falls in the 250 ms before the
         first reconnect attempt. A timer in the page cannot do this: the wake hides the window and throttles its timers to
         about 1 s, and the commit then comes after the script registration. Asserts: `cdpDocumentReplaced`, one
         `pageReloaded`, a new `pageHello {webdriver: false}`, navigation type `reload` (`timeOrigin` alone cannot tell: the
         swap changes it too), no `cdpLost`, `background` as the tile's state before the reload, because the wake shows the
         shell, the same `appStateChanged` count and MediaStation in the foreground. A commit outside the window gives no
         `cdpDocumentReplaced`, so such a pass is repeated, up to `-SwapAttempts` times; all of them missing is "undecided",
         not PASS.
      3. Missing hello, only after a hit in step 2: the same technique with `?ms-silent=1`, under the same repeat rule.
         Asserts: new `cdpDocumentReplaced` and `pageReloaded`, no new `pageHello`, one `cdpLost {reason: helloTimeout}`
         `cdpReconnectTimeout` (+-2 s) after `pageReloaded`, `cdpLostHandled {state: failed}`. Then J4: OK on the tile opens
         the AppMenu and OK on "Uruchom ponownie" gives `appStateChanged` failed>stopping, then `closeResolved {outcome: dropped, reason: noChannel}`, because the channel of the Failed tile
         is gone, later starting>foreground, and a new `pageHello {webdriver: false}`. From this step on `pagePrepareCloseDropped` and that `closeResolved` may be warnings, only with `reason: noChannel`.

    Evidence (`measurements.jsonl`, a screenshot after each step) goes to `logs\browserhost-reload-evidence-<ts>`.
    Exit code: 0 = PASS, 1 = FAIL, 2 = undecided or could not run.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-reload.ps1
#>
param(
    [string]$MediaStation = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [ValidateRange(10, 120)][int]$HelloSeconds = 45,
    [ValidateRange(1, 3)][int]$SwapAttempts = 3,
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240,
    [string]$EvidenceDir = ''
)

$ErrorActionPreference = 'Stop'

# Started from PowerShell 7, Windows PowerShell inherits a PSModulePath without its own modules (NetTCPIP).
$env:PSModulePath = (@([Environment]::GetEnvironmentVariable('PSModulePath', 'Machine'), [Environment]::GetEnvironmentVariable('PSModulePath', 'User')) | Where-Object { $_ }) -join ';'

$AppId = 'browserhost-check'
$Service = 'browserhost-sample'
$CdpPort = 9237
$WM_POWERBROADCAST = 0x0218
$PBT_APMRESUMEAUTOMATIC = 0x0012
$WakeGateSeconds = 6
$repoRoot = Split-Path -Parent $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
}

if (-not ('BrowserReload.Native' -as [type])) {
    Add-Type -Namespace BrowserReload -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
[DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
[DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
[DllImport("user32.dll", SetLastError = true)] public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
'@
}

$native = [BrowserReload.Native]
# Physical pixels: without DPI awareness a scaled TV output gives logical metrics and the screenshot shows only a corner.
[void]$native::SetProcessDPIAware()
$problems = New-Object System.Collections.Generic.List[string]
$allowed = @('appIconMissing')
# The log position where step 3 starts; -1 before it.
$step3From = -1
$profilesRoot = Join-Path $env:LOCALAPPDATA 'MediaStation\profiles'
$profileDir = Join-Path $profilesRoot $AppId
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('browserhost-reload-evidence-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')) } else { $EvidenceDir }
$evidenceJsonl = Join-Path $evidenceDir 'measurements.jsonl'
$configDir = Join-Path $env:LOCALAPPDATA 'MediaStation\config'
$appsPath = Join-Path $configDir 'apps.json'
$backupPath = $appsPath + '.restore-bak'
$lockPath = Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'
$sampleManifest = Join-Path $PSScriptRoot 'samples\page\drivers\browserhost-sample\manifest.json'
$installRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('mediastation-browserhost-reload-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))
$installApp = Join-Path $installRoot 'app'
$utf8 = New-Object System.Text.UTF8Encoding $false

# Guard: this script only ever touches its own throwaway profile.
if ($AppId -eq 'netflix' -or (Split-Path -Leaf $profileDir) -ne 'browserhost-check') { throw "Refusing to use profile $profileDir." }

function Stop-CouldNotRun { param([string]$Reason) Write-Host "VERDICT could not run: $Reason"; exit 2 }

function Add-Jsonl {
    param([object]$Record)
    [System.IO.File]::AppendAllText($evidenceJsonl, ($Record | ConvertTo-Json -Compress -Depth 8) + "`n", $utf8)
}

function Note { param([string]$Message) Write-Host ('{0} {1}' -f [DateTimeOffset]::UtcNow.ToString('HH:mm:ss.fff'), $Message) }

function Problem { param([string]$Message) $problems.Add($Message); Note "  PROBLEM: $Message" }

function Send-Key {
    param([byte]$Vk, [bool]$Extended = $false)
    $flags = if ($Extended) { 1 } else { 0 }
    $native::keybd_event($Vk, 0, $flags, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 60
    $native::keybd_event($Vk, 0, ($flags -bor 2), [UIntPtr]::Zero)
}

function Set-Front {
    param([IntPtr]$Handle)
    if ($native::IsIconic($Handle)) { [void]$native::ShowWindow($Handle, 9) }
    $native::keybd_event(0x12, 0, 0, [UIntPtr]::Zero)
    $native::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
    [void]$native::SetForegroundWindow($Handle)
}

function Wait-For {
    param([scriptblock]$Condition, [double]$Seconds)
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($Seconds)
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        if (& $Condition) { return $true }
        Start-Sleep -Milliseconds 100
    }
    return [bool](& $Condition)
}

function Wait-ForegroundLock {
    # Free when the file is gone or names a dead pid (AGENTS.md); an unreadable file is a writer in progress.
    $deadline = [DateTimeOffset]::UtcNow.AddMinutes($LockWaitMinutes)
    $announced = $false
    while (Test-Path -LiteralPath $lockPath) {
        $record = $null
        try { $record = Get-Content -LiteralPath $lockPath -Raw -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop } catch { $record = $null }
        if ($null -ne $record -and $null -ne $record.pid -and $null -eq (Get-Process -Id ([int]$record.pid) -ErrorAction SilentlyContinue)) {
            Note ("foreground.lock names the dead pid {0}" -f $record.pid)
            return
        }
        if (-not $announced) { Note 'foreground.lock is held by the pause measurement; waiting'; $announced = $true }
        if ([DateTimeOffset]::UtcNow -ge $deadline) { Stop-CouldNotRun "foreground.lock still held after $LockWaitMinutes minutes" }
        Start-Sleep -Seconds 15
    }
}

function Get-RunEntries {
    # The run's start line is in the newest log file or, after a UTC midnight, in the one before it (DW-92): then the
    # entries are the older file from the start line on, followed by the whole newest file. At most 2 files are read,
    # because a check run never spans two midnights.
    param([int]$ProcessId, [string]$Msg = '')
    $files = @(Get-ChildItem -LiteralPath $LogsDir -Filter 'mediastation-*.jsonl' | Sort-Object Name | Select-Object -Last 2)
    if ($files.Count -eq 0) { throw "no mediastation-*.jsonl in $LogsDir" }
    $lines = @()
    $startAt = -1
    for ($f = $files.Count - 1; $f -ge 0 -and $startAt -lt 0; $f--) {
        $stream = [System.IO.File]::Open($files[$f].FullName, 'Open', 'Read', 'ReadWrite')
        try { $text = (New-Object System.IO.StreamReader($stream, [System.Text.Encoding]::UTF8)).ReadToEnd() } finally { $stream.Dispose() }
        $fileLines = $text -split "`n"
        for ($i = $fileLines.Count - 1; $i -ge 0; $i--) {
            if ($fileLines[$i] -match '"msg":"start".*"pid":(\d+)' -and [int]$Matches[1] -eq $ProcessId) { $startAt = $i; break }
        }
        $lines = @($fileLines) + @($lines)
    }
    $entries = @()
    if ($startAt -ge 0) {
        for ($i = $startAt; $i -lt $lines.Count; $i++) {
            if ($i -gt $startAt -and $lines[$i] -match '"msg":"start".*"pid":(\d+)' -and [int]$Matches[1] -ne $ProcessId) { break }
            if ($lines[$i].Trim().Length -gt 0 -and ($Msg.Length -eq 0 -or $lines[$i].Contains('"msg":"' + $Msg + '"'))) {
                try { $entries += ($lines[$i] | ConvertFrom-Json) } catch { }
            }
        }
    }
    return $entries
}

function Get-Count {
    param($App, [string]$Msg)
    return @(Get-RunEntries -ProcessId $App.Id -Msg $Msg).Count
}

function Get-Ts {
    param([object]$Entry)
    if ($Entry.ts -is [DateTime]) { return [DateTimeOffset]::new([DateTime]::SpecifyKind($Entry.ts, 'Utc')) }
    return [DateTimeOffset]::Parse([string]$Entry.ts, [Globalization.CultureInfo]::InvariantCulture)
}

function Get-Foreground {
    $window = $native::GetForegroundWindow()
    [uint32]$owner = 0
    [void]$native::GetWindowThreadProcessId($window, [ref]$owner)
    return [ordered]@{ hwnd = $window.ToInt64(); pid = [int]$owner }
}

function Save-Evidence {
    param([string]$Stage, [IntPtr]$Window, [hashtable]$Extra = @{})
    $png = Join-Path $evidenceDir ('{0}.png' -f $Stage)
    try {
        Add-Type -AssemblyName System.Drawing -ErrorAction Stop
        $left = $native::GetSystemMetrics(76); $top = $native::GetSystemMetrics(77)
        $width = $native::GetSystemMetrics(78); $height = $native::GetSystemMetrics(79)
        $bitmap = New-Object System.Drawing.Bitmap($width, $height)
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        $graphics.CopyFromScreen($left, $top, 0, 0, [System.Drawing.Size]::new($width, $height))
        $bitmap.Save($png, [System.Drawing.Imaging.ImageFormat]::Png)
        $graphics.Dispose(); $bitmap.Dispose()
    } catch { $problems.Add("${Stage}: screenshot failed: $($_.Exception.Message)"); $png = $null }
    $record = [ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Stage; screenshot = $png; foreground = (Get-Foreground); iconic = $native::IsIconic($Window); visible = $native::IsWindowVisible($Window) }
    foreach ($key in $Extra.Keys) { $record[$key] = $Extra[$key] }
    Add-Jsonl -Record $record
}

function Get-ProfileProcesses {
    return @(Get-CimInstance Win32_Process -Filter "Name='msedge.exe' OR Name='chrome.exe'" |
        Where-Object { $_.CommandLine -and $_.CommandLine.Replace('"', '') -like "*--user-data-dir=$profileDir*" })
}

function Stop-Profile {
    foreach ($root in @(Get-ProfileProcesses | Where-Object { $_.CommandLine -notmatch '--type=' })) { & { $ErrorActionPreference = 'Continue'; & taskkill.exe /PID $root.ProcessId /T /F 2>&1 | Out-Null } }
    [void](Wait-For -Seconds 10 -Condition { (Get-ProfileProcesses).Count -eq 0 })
}

function Remove-TestProfile {
    Stop-Profile
    if (Test-Path -LiteralPath $profileDir) {
        [void](Wait-For -Seconds 10 -Condition { Remove-Item -LiteralPath $profileDir -Recurse -Force -ErrorAction SilentlyContinue; -not (Test-Path -LiteralPath $profileDir) })
        if (Test-Path -LiteralPath $profileDir) { throw "Could not delete $profileDir." }
    }
}

function Start-Run {
    param([string]$Exe)
    $app = Start-Process -FilePath $Exe -PassThru
    Note ("MediaStation pid {0}" -f $app.Id)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'mediastation-start'; pid = $app.Id })
    if (-not (Wait-For -Seconds 30 -Condition { $app.Refresh(); $app.MainWindowHandle -ne 0 })) { throw 'MediaStation window did not appear within 30s.' }
    if (-not (Wait-For -Seconds 30 -Condition { (Get-Count -App $app -Msg 'snapshotPublished') -ge 1 })) { throw 'No snapshotPublished within 30s.' }
    if ((Get-Count -App $app -Msg 'browserHostEnabled') -ne 1) { throw 'No browserHostEnabled entry: BrowserHost is not wired.' }
    if ((Get-Count -App $app -Msg 'devHarnessEnabled') -ne 0) { throw 'The dev harness is enabled.' }
    return $app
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

function Open-PageSocket {
    param([System.Threading.CancellationToken]$Token)
    $socket = New-Object System.Net.WebSockets.ClientWebSocket
    $socket.Options.Proxy = $null
    # GetResult on these tasks writes a VoidTaskResult to the pipeline, which would become part of the return value.
    [void]$socket.ConnectAsync([Uri](Get-PageWebSocket), $Token).GetAwaiter().GetResult()
    return $socket
}

function Send-PageEvaluate {
    param([System.Net.WebSockets.ClientWebSocket]$Socket, [string]$Expression, [System.Threading.CancellationToken]$Token)
    $request = @{ id = 1; method = 'Runtime.evaluate'; params = @{ expression = $Expression; returnByValue = $true } } | ConvertTo-Json -Compress -Depth 5
    $bytes = [System.Text.Encoding]::UTF8.GetBytes($request)
    [void]$Socket.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $Token).GetAwaiter().GetResult()
}

function Invoke-PageEvaluate {
    # One short-lived CDP connection and one Runtime.evaluate; the reply with id 1 is the only message without Runtime.enable.
    # This connection is the tool's own; the product's only Runtime.evaluate is the AD-7 transport in BrowserHost.Transport.cs.
    param([string]$Expression)
    $cts = New-Object System.Threading.CancellationTokenSource 10000
    $socket = $null
    try {
        $socket = Open-PageSocket -Token $cts.Token
        Send-PageEvaluate -Socket $socket -Expression $Expression -Token $cts.Token
        $buffer = New-Object byte[] 65536
        $text = New-Object System.Text.StringBuilder
        do {
            $received = $socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $cts.Token).GetAwaiter().GetResult()
            [void]$text.Append([System.Text.Encoding]::UTF8.GetString($buffer, 0, $received.Count))
        } while (-not $received.EndOfMessage)
        $reply = $text.ToString() | ConvertFrom-Json
        if ($null -eq $reply.result -or $null -ne $reply.result.exceptionDetails) { throw ('Runtime.evaluate failed: ' + $text.ToString()) }
        return $reply.result.result.value
    }
    finally {
        if ($null -ne $socket) { $socket.Abort(); $socket.Dispose() }
        $cts.Dispose()
    }
}

function Get-DocumentIdentity {
    # timeOrigin as a string: a double through ConvertFrom-Json must not lose digits in the comparison.
    return (Invoke-PageEvaluate -Expression 'JSON.stringify({timeOrigin:String(performance.timeOrigin),path:location.pathname,navType:performance.getEntriesByType("navigation")[0].type})') | ConvertFrom-Json
}

function Send-Wake {
    param([IntPtr]$Window)
    if (-not $native::PostMessage($Window, $WM_POWERBROADCAST, [IntPtr]$PBT_APMRESUMEAUTOMATIC, [IntPtr]::Zero)) { throw "PostMessage(WM_POWERBROADCAST) failed (Win32: $([System.Runtime.InteropServices.Marshal]::GetLastWin32Error()))." }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'synthetic-resume'; hwnd = $Window.ToInt64(); source = 'PBT_APMRESUMEAUTOMATIC'; synthetic = $true })
    return [DateTimeOffset]::UtcNow
}

function Wait-Reconnected {
    param($App, [int]$Before)
    return Wait-For -Seconds 35 -Condition { @(Get-RunEntries -ProcessId $App.Id -Msg 'cdpReconnected' | Where-Object { $_.data.trigger -eq 'renewSession' }).Count -gt $Before }
}

function Wait-WakeGate {
    $wait = $WakeGateSeconds - ([DateTimeOffset]::UtcNow - $script:lastWake).TotalSeconds
    if ($wait -gt 0) { Start-Sleep -Milliseconds ([int]($wait * 1000)) }
}

function Invoke-SwapPass {
    # One pass of the swap technique; $true when the commit fell into the window before the script registration.
    param($App, [IntPtr]$Window, [string]$Query, [string]$Stage, [int]$Pass)
    $hellos = Get-Count -App $App -Msg 'pageHello'
    $replacedBefore = Get-Count -App $App -Msg 'cdpDocumentReplaced'
    $reconnects = @(Get-RunEntries -ProcessId $App.Id -Msg 'cdpReconnected' | Where-Object { $_.data.trigger -eq 'renewSession' }).Count
    $swapCts = New-Object System.Threading.CancellationTokenSource 10000
    $swapSocket = Open-PageSocket -Token $swapCts.Token
    try {
        $script:lastWake = Send-Wake -Window $Window
        Send-PageEvaluate -Socket $swapSocket -Expression "location.href = location.origin + '/?$Query'; 'sent'" -Token $swapCts.Token
        # The reply proves the page ran it; closing earlier could drop the command.
        [void]$swapSocket.ReceiveAsync([ArraySegment[byte]]::new((New-Object byte[] 65536)), $swapCts.Token).GetAwaiter().GetResult()
    }
    finally { $swapSocket.Abort(); $swapSocket.Dispose(); $swapCts.Dispose() }
    if (-not (Wait-Reconnected -App $App -Before $reconnects)) { throw 'no cdpReconnected {trigger: renewSession} within 35s' }
    $passHit = Wait-For -Seconds 2 -Condition { (Get-Count -App $App -Msg 'cdpDocumentReplaced') -gt $replacedBefore }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Stage; pass = $Pass; hit = $passHit })
    if (-not $passHit) {
        Note 'the commit fell outside the window: no cdpDocumentReplaced, repeating'
        [void](Wait-For -Seconds 5 -Condition { (Get-Count -App $App -Msg 'pageHello') -gt $hellos })
    }
    return $passHit
}

function Get-StateBeforeReload {
    # The tile's state after the last change logged ahead of the newest pageReloaded.
    param($App)
    $state = $null
    foreach ($entry in @(Get-RunEntries -ProcessId $App.Id)) {
        if ($entry.msg -eq 'appStateChanged' -and $entry.data.appId -eq $AppId) { $state = [string]$entry.data.to }
        if ($entry.msg -eq 'pageReloaded') { $last = $state }
    }
    return $last
}

function Assert-Levels {
    param([object[]]$Entries)
    for ($i = 0; $i -lt $Entries.Count; $i++) {
        $entry = $Entries[$i]
        if ($entry.level -notin @('warn', 'error') -or $allowed -contains $entry.msg) { continue }
        # Step 3's J4 restarts a tile whose channel is gone, so `prepareClose` cannot be delivered.
        $noChannelClose = $entry.data.reason -ceq 'noChannel' -and ($entry.msg -ceq 'pagePrepareCloseDropped' -or ($entry.msg -ceq 'closeResolved' -and $entry.data.outcome -ceq 'dropped'))
        if ($noChannelClose -and $step3From -ge 0 -and $i -ge $step3From) { continue }
        Problem ("unexpected log {0}: {1} {2}" -f $entry.level, $entry.msg, ($entry.data | ConvertTo-Json -Compress -Depth 4))
    }
}

# --- Preflight. ---
if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun "MediaStation.exe not found: $MediaStation - publish Release first." }
$publishDir = Split-Path -Parent $MediaStation
if (-not (Test-Path -LiteralPath (Join-Path $publishDir 'page\runtime.js'))) { Stop-CouldNotRun "the publish has no page\runtime.js next to $MediaStation" }
if (-not (Test-Path -LiteralPath $sampleManifest)) { Stop-CouldNotRun "no sample driver at $sampleManifest" }
if (-not (Test-Path -LiteralPath $appsPath)) { Stop-CouldNotRun "$appsPath does not exist" }
# The wait can be long, so the checks of what it may overwrite come after it.
Wait-ForegroundLock
if (Test-Path -LiteralPath $backupPath) { Stop-CouldNotRun "an orphaned $backupPath exists; put it back as apps.json (or delete it) and retry" }
if (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun 'MediaStation is already running; close it and retry' }
if (@(Get-NetTCPConnection -LocalPort $CdpPort -State Listen -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun "port $CdpPort is already listening; free it and retry" }

$cdpReconnectTimeout = 30
try {
    $settings = Get-Content -LiteralPath (Join-Path $configDir 'settings.json') -Raw | ConvertFrom-Json
    if ($null -ne $settings.cdpReconnectTimeout) { $cdpReconnectTimeout = [int]$settings.cdpReconnectTimeout }
} catch { }

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$machine = [ordered]@{ computer = $env:COMPUTERNAME; board = (Get-CimInstance Win32_BaseBoard).Product; model = (Get-CimInstance Win32_ComputerSystem).Model; mediaStation = $MediaStation }
Note ('machine ' + ($machine | ConvertTo-Json -Compress))
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'machine'; machine = $machine })

$tile = [ordered]@{ type = 'web'; id = $AppId; category = 'video'; title = 'BrowserHost check'; icon = 'netflix.png'; service = $Service; browser = 'edge'; cdpPort = $CdpPort }
$app = $null
$hit = $false
$silentHit = $false
try {
    Note "install copy $installApp"
    [void](New-Item -ItemType Directory -Path $installRoot -Force)
    Copy-Item -LiteralPath $publishDir -Destination $installApp -Recurse -Force
    $driverDir = Join-Path $installApp ('page\drivers\' + $Service)
    [void](New-Item -ItemType Directory -Path $driverDir -Force)
    Copy-Item -LiteralPath $sampleManifest -Destination (Join-Path $driverDir 'manifest.json') -Force
    # Only in this copy: a document with ms-silent=1 never starts PageRuntime, so its reload brings no hello (step 3).
    $runtimePath = Join-Path $installApp 'page\runtime.js'
    [System.IO.File]::WriteAllText($runtimePath, "if (!/[?&]ms-silent=1/.test(location.search)) {`n" + [System.IO.File]::ReadAllText($runtimePath, $utf8) + "`n}", $utf8)

    Copy-Item -LiteralPath $appsPath -Destination $backupPath -Force
    Set-Content -LiteralPath $appsPath -Value (@{ apps = @($tile) } | ConvertTo-Json -Depth 5) -Encoding UTF8
    Remove-Item Env:\MEDIASTATION_DEV_HARNESS -ErrorAction SilentlyContinue
    Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue
    Remove-TestProfile

    Note '=== start ==='
    $app = Start-Run -Exe (Join-Path $installApp (Split-Path -Leaf $MediaStation))
    # Cached: the main window handle reads 0 while the shell is not the visible main window.
    $msWindow = [IntPtr]$app.MainWindowHandle
    Start-Sleep -Seconds 2
    Set-Front -Handle (Get-ShellHandle -App $app)
    Start-Sleep -Milliseconds 800
    Note 'injected OK'
    Send-Key -Vk 0x0D
    if (-not (Wait-For -Seconds 30 -Condition { (Get-Count -App $app -Msg 'appWindowAttached') -ge 1 })) { throw 'no appWindowAttached within 30s' }
    if (-not (Wait-For -Seconds $HelloSeconds -Condition { (Get-Count -App $app -Msg 'pageHello') -ge 1 })) { throw "no pageHello within ${HelloSeconds}s" }
    $window = [IntPtr]([int64](Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached' | Select-Object -First 1).data.hwnd)

    # 1. Same document, after pushState.
    Note '=== 1. same document after pushState ==='
    $before = Get-DocumentIdentity
    $route = '/dw56-spa-route'
    [void](Invoke-PageEvaluate -Expression "history.pushState({}, '', '$route'); location.pathname")
    $hellos = Get-Count -App $app -Msg 'pageHello'
    $reconnects = @(Get-RunEntries -ProcessId $app.Id -Msg 'cdpReconnected' | Where-Object { $_.data.trigger -eq 'renewSession' }).Count
    $lastWake = Send-Wake -Window $msWindow
    if (-not (Wait-Reconnected -App $app -Before $reconnects)) { throw 'no cdpReconnected {trigger: renewSession} within 35s' }
    $changes = Get-Count -App $app -Msg 'appStateChanged'
    Start-Sleep -Seconds 5
    $changesAfter = Get-Count -App $app -Msg 'appStateChanged'
    if ($changesAfter -ne $changes) { Problem "appStateChanged count changed after the reconnect on the same document: $changes -> $changesAfter" }
    if ((Get-Foreground).pid -ne $app.Id) { Problem "the foreground is not MediaStation on the same document: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    $after = Get-DocumentIdentity
    $reloaded = Get-Count -App $app -Msg 'pageReloaded'
    $replaced = Get-Count -App $app -Msg 'cdpDocumentReplaced'
    $lost = Get-Count -App $app -Msg 'cdpLost'
    $hellosAfter = Get-Count -App $app -Msg 'pageHello'
    Note ("same document: timeOrigin {0} -> {1}, path {2} -> {3}, pageReloaded {4}, cdpDocumentReplaced {5}, pageHello {6} -> {7}, cdpLost {8}" -f $before.timeOrigin, $after.timeOrigin, $before.path, $after.path, $reloaded, $replaced, $hellos, $hellosAfter, $lost)
    if ($reloaded -ne 0) { Problem "pageReloaded x$reloaded on the same document" }
    if ($replaced -ne 0) { Problem "cdpDocumentReplaced x$replaced on the same document" }
    if ($after.timeOrigin -ne $before.timeOrigin) { Problem "timeOrigin changed on the same document: $($before.timeOrigin) -> $($after.timeOrigin)" }
    if ($after.path -ne $route) { Problem "location.pathname is $($after.path), expected $route" }
    if ($hellosAfter -ne $hellos) { Problem "pageHello count changed: $hellos -> $hellosAfter" }
    if ($lost -ne 0) { Problem "cdpLost x$lost on the same document" }
    Save-Evidence -Stage 'same-document' -Window $window -Extra @{ before = $before; after = $after; pageReloaded = $reloaded; cdpDocumentReplaced = $replaced; pageHello = $hellosAfter; cdpLost = $lost }

    # 2. Replaced document: the commit has to fall between the wake and the script registration on the new session.
    for ($swap = 1; $swap -le $SwapAttempts -and -not $hit; $swap++) {
        Note ("=== 2. replaced document, pass {0} of {1} ===" -f $swap, $SwapAttempts)
        Wait-WakeGate
        $before = Get-DocumentIdentity
        $hellos = Get-Count -App $app -Msg 'pageHello'
        $changes = Get-Count -App $app -Msg 'appStateChanged'
        $hit = Invoke-SwapPass -App $app -Window $msWindow -Query "swap=$swap" -Stage 'swap-pass' -Pass $swap
        if (-not $hit) { continue }

        $replacedEntry = Get-RunEntries -ProcessId $app.Id -Msg 'cdpDocumentReplaced' | Select-Object -Last 1
        Note ("cdpDocumentReplaced {0}" -f ($replacedEntry.data | ConvertTo-Json -Compress))
        if ($replacedEntry.data.trigger -ne 'renewSession') { Problem "cdpDocumentReplaced has trigger $($replacedEntry.data.trigger)" }
        if (-not (Wait-For -Seconds 35 -Condition { (Get-Count -App $app -Msg 'pageReloaded') -ge 1 })) { Problem 'no pageReloaded within 35s' }
        $helloBack = Wait-For -Seconds $HelloSeconds -Condition { (Get-Count -App $app -Msg 'pageHello') -gt $hellos }
        if (-not $helloBack) { Problem "no new pageHello within ${HelloSeconds}s" }
        Start-Sleep -Seconds 5
        $after = Get-DocumentIdentity
        $reloaded = Get-Count -App $app -Msg 'pageReloaded'
        $lost = Get-Count -App $app -Msg 'cdpLost'
        $hello = Get-RunEntries -ProcessId $app.Id -Msg 'pageHello' | Select-Object -Last 1
        $stateBefore = Get-StateBeforeReload -App $app
        $changesAfter = Get-Count -App $app -Msg 'appStateChanged'
        Note ("replaced document: timeOrigin {0} -> {1}, navType {2}, pageReloaded {3}, last pageHello {4}, state before reload {5}, cdpLost {6}" -f $before.timeOrigin, $after.timeOrigin, $after.navType, $reloaded, ($hello.data | ConvertTo-Json -Compress), $stateBefore, $lost)
        if ($reloaded -ne 1) { Problem "pageReloaded x$reloaded, expected exactly one" }
        if ($null -ne $hello -and $hello.data.webdriver -ne $false) { Problem 'pageHello.webdriver is not false after the reload' }
        if ($after.navType -ne 'reload') { Problem "the navigation type after the reload is $($after.navType), expected reload" }
        if ($changesAfter -ne $changes) { Problem "appStateChanged count changed around the silent reload: $changes -> $changesAfter" }
        if ((Get-Foreground).pid -ne $app.Id) { Problem "the foreground is not MediaStation after the silent reload: $((Get-Foreground) | ConvertTo-Json -Compress)" }
        if ($lost -ne 0) { Problem "cdpLost x$lost after the reload" }
        if ($stateBefore -notmatch '(?i)^background$') { Problem "the tile's state before the reload is $stateBefore, expected background" }
        Save-Evidence -Stage 'replaced-document' -Window $window -Extra @{ before = $before; after = $after; pass = $swap; pageReloaded = $reloaded; cdpLost = $lost; stateBeforeReload = $stateBefore; pageHello = $hello.data }
    }

    # 3. Missing hello: the reload lands on a silent document, the tile fails at the deadline and J4 restores the app.
    if ($hit) {
        # From here on one cdpLost is expected; steps 1 and 2 asserted a zero count themselves.
        $allowed += 'cdpLost'
        $step3From = @(Get-RunEntries -ProcessId $app.Id).Count
        for ($swap = 1; $swap -le $SwapAttempts -and -not $silentHit; $swap++) {
            Note ("=== 3. missing hello, pass {0} of {1} ===" -f $swap, $SwapAttempts)
            Wait-WakeGate
            $hellos = Get-Count -App $app -Msg 'pageHello'
            $reloadedBefore = Get-Count -App $app -Msg 'pageReloaded'
            $replacedBefore = Get-Count -App $app -Msg 'cdpDocumentReplaced'
            $silentHit = Invoke-SwapPass -App $app -Window $msWindow -Query 'ms-silent=1' -Stage 'silent-pass' -Pass $swap
        }

        if ($silentHit) {
            if ((Get-Count -App $app -Msg 'cdpDocumentReplaced') -ne $replacedBefore + 1) { Problem 'step 3: expected one new cdpDocumentReplaced' }
            if (-not (Wait-For -Seconds 35 -Condition { (Get-Count -App $app -Msg 'pageReloaded') -gt $reloadedBefore })) { Problem 'step 3: no new pageReloaded within 35s' }
            if (-not (Wait-For -Seconds ($cdpReconnectTimeout + 10) -Condition { (Get-Count -App $app -Msg 'cdpLostHandled') -ge 1 })) { Problem "step 3: no cdpLostHandled within $($cdpReconnectTimeout + 10)s" }
            $reloadEntry = Get-RunEntries -ProcessId $app.Id -Msg 'pageReloaded' | Select-Object -Last 1
            $lostEntries = @(Get-RunEntries -ProcessId $app.Id -Msg 'cdpLost')
            $handledEntries = @(Get-RunEntries -ProcessId $app.Id -Msg 'cdpLostHandled' | Where-Object { $_.data.state -eq 'failed' })
            $hellosAtLoss = Get-Count -App $app -Msg 'pageHello'
            $elapsed = $null
            if ($lostEntries.Count -ge 1 -and $null -ne $reloadEntry) { $elapsed = ((Get-Ts -Entry $lostEntries[0]) - (Get-Ts -Entry $reloadEntry)).TotalSeconds }
            Note ("missing hello: cdpLost x{0} {1}, {2} s after pageReloaded, cdpLostHandled failed x{3}, pageHello {4} -> {5}" -f $lostEntries.Count, ($lostEntries | ForEach-Object { $_.data } | ConvertTo-Json -Compress), $elapsed, $handledEntries.Count, $hellos, $hellosAtLoss)
            if ($lostEntries.Count -ne 1) { Problem "step 3: cdpLost x$($lostEntries.Count), expected exactly one" }
            elseif ($lostEntries[0].data.reason -ne 'helloTimeout') { Problem "step 3: cdpLost reason is $($lostEntries[0].data.reason), expected helloTimeout" }
            if ($null -eq $elapsed -or [Math]::Abs($elapsed - $cdpReconnectTimeout) -gt 2) { Problem "step 3: cdpLost came $elapsed s after pageReloaded, expected $cdpReconnectTimeout (+-2 s)" }
            if ($handledEntries.Count -lt 1) { Problem 'step 3: no cdpLostHandled {state: failed}' }
            if ($hellosAtLoss -ne $hellos) { Problem "step 3: a new pageHello came from the silent document: $hellos -> $hellosAtLoss" }
            Save-Evidence -Stage 'missing-hello' -Window $window -Extra @{ cdpLost = @($lostEntries | ForEach-Object { $_.data }); elapsedSeconds = $elapsed; hellos = $hellosAtLoss }

            Note '=== 3. J4 ==='
            $changesMark = Get-Count -App $app -Msg 'appStateChanged'
            $j4Mark = @(Get-RunEntries -ProcessId $app.Id).Count
            # OK on a Failed tile opens the AppMenu with "Uruchom ponownie" focused; the second OK restarts (story 6.7).
            Start-Sleep -Seconds 2
            Set-Front -Handle (Get-ShellHandle -App $app)
            Start-Sleep -Milliseconds 800
            Note 'injected OK (AppMenu)'
            Send-Key -Vk 0x0D
            Start-Sleep -Milliseconds 1900
            Note 'injected OK (Uruchom ponownie)'
            Send-Key -Vk 0x0D
            if (-not (Wait-For -Seconds ($HelloSeconds + 20) -Condition { (Get-Count -App $app -Msg 'pageHello') -gt $hellosAtLoss })) { Problem "J4: no new pageHello within $($HelloSeconds + 20)s" }
            $steps = @(Get-RunEntries -ProcessId $app.Id -Msg 'appStateChanged' | Select-Object -Skip $changesMark | Where-Object { $_.data.appId -eq $AppId } | ForEach-Object { ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() })
            $stoppingAt = [array]::IndexOf($steps, 'failed>stopping')
            $foregroundAt = [array]::LastIndexOf($steps, 'starting>foreground')
            $restartHello = Get-RunEntries -ProcessId $app.Id -Msg 'pageHello' | Select-Object -Last 1
            Note ("J4: appStateChanged [{0}], last pageHello {1}" -f ($steps -join ', '), ($restartHello.data | ConvertTo-Json -Compress))
            if ($stoppingAt -lt 0) { Problem 'J4: no appStateChanged failed>stopping' }
            if ($foregroundAt -le $stoppingAt) { Problem 'J4: no appStateChanged starting>foreground after failed>stopping' }
            $j4Entries = @(Get-RunEntries -ProcessId $app.Id | Select-Object -Skip $j4Mark)
            $stoppingEntry = -1; $closedEntry = -1; $foregroundEntry = -1
            for ($i = 0; $i -lt $j4Entries.Count; $i++) {
                $entry = $j4Entries[$i]
                if ($entry.msg -ceq 'appStateChanged' -and $entry.data.appId -eq $AppId) {
                    $change = ('{0}>{1}' -f $entry.data.from, $entry.data.to).ToLowerInvariant()
                    if ($change -ceq 'failed>stopping' -and $stoppingEntry -lt 0) { $stoppingEntry = $i }
                    if ($change -ceq 'starting>foreground') { $foregroundEntry = $i }
                }
                if ($closedEntry -lt 0 -and $entry.msg -ceq 'closeResolved' -and $entry.data.outcome -ceq 'dropped' -and $entry.data.reason -ceq 'noChannel') { $closedEntry = $i }
            }
            if ($stoppingEntry -lt 0 -or $closedEntry -le $stoppingEntry -or $foregroundEntry -le $closedEntry) { Problem 'J4: no closeResolved {outcome: dropped, reason: noChannel} between failed>stopping and starting>foreground' }
            if ($restartHello.data.webdriver -ne $false) { Problem 'J4: pageHello.webdriver is not false after the restart' }
            if ((Get-Count -App $app -Msg 'cdpLost') -ne 1) { Problem 'J4: another cdpLost after the restart' }
            $newWindow = Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached' | Select-Object -Last 1
            Save-Evidence -Stage 'j4-restored' -Window ([IntPtr]([int64]$newWindow.data.hwnd)) -Extra @{ steps = $steps; pageHello = $restartHello.data }
        }
    }

    $entries = @(Get-RunEntries -ProcessId $app.Id)
    Assert-Levels -Entries $entries
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary'; replacedDocumentReached = $hit; missingHelloReached = $silentHit; problems = @($problems) })
}
catch {
    $problems.Add('run aborted: ' + $_.Exception.Message)
}
finally {
    if ($null -ne $app -and -not $app.HasExited) {
        [void]$app.CloseMainWindow()
        if (-not $app.WaitForExit(8000)) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
    }
    foreach ($process in @(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue)) {
        $path = try { $process.Path } catch { $null }
        if ($null -ne $path -and $path.StartsWith($installApp, [StringComparison]::OrdinalIgnoreCase)) { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue }
    }
    try { Remove-TestProfile } catch { $problems.Add('cleanup: ' + $_.Exception.Message) }
    if (Test-Path -LiteralPath $backupPath) { Move-Item -LiteralPath $backupPath -Destination $appsPath -Force }
    if (Test-Path -LiteralPath $installRoot) {
        [void](Wait-For -Seconds 15 -Condition { Remove-Item -LiteralPath $installRoot -Recurse -Force -ErrorAction SilentlyContinue; -not (Test-Path -LiteralPath $installRoot) })
        if (Test-Path -LiteralPath $installRoot) { Note "install copy left behind: $installRoot" }
    }
}

Write-Host ''
Write-Host ('Evidence: ' + $evidenceDir)
if ($problems.Count -gt 0) {
    Write-Host ('VERDICT FAIL ({0} problems)' -f $problems.Count) -ForegroundColor Red
    $problems | ForEach-Object { Write-Host ('  - ' + $_) }
    exit 1
}

if (-not $hit -or -not $silentHit) {
    $missed = if (-not $hit) { 'replaced-document' } else { 'missing-hello' }
    Write-Host ("VERDICT undecided: in {0} passes no commit fell into the window before the script registration, so the {1} path did not run." -f $SwapAttempts, $missed) -ForegroundColor Yellow
    exit 2
}

Write-Host 'VERDICT PASS: pushState and a successful reconnect gave no reload, a document replaced during the outage got one silent reload and a new hello, and a reload without hello failed the tile at the deadline, from where J4 restored the app.' -ForegroundColor Green
exit 0
