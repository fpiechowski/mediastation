<#
.SYNOPSIS
    Story 7.6 check (AD-1, AD-7, AD-8): arrows and OK from the input path reach the page through the host-to-page transport,
    with the window visible and minimized, Keyboard and Home do not, and Back of a service without a driver is logged by the
    page, answers `handled: false` and goes out to the shell, live on this machine.

.DESCRIPTION
    Windows PowerShell, no elevation. The published app is copied to %TEMP% with the test-only sample driver
    `browserhost-sample` (a public https start page), and runs a throwaway web tile `browserhost-check` (cdpPort 9237, the
    browser from `-Browser`, Edge by default) with its own profile `profiles\browserhost-check`, deleted before and after the run; never `profiles\netflix`. The copy's
    `page\runtime.js` is not changed. The real `apps.json` is put back in `finally`. The harness stays off. While
    `foreground.lock` of the pause measurement names a live process the script waits, because a live browser check needs
    the foreground.

    The check is strictly separate from the product: short CDP connections with one `Runtime.evaluate` each and never
    `Runtime.enable`. Keys are injected with `keybd_event`, using the codes of the user's `input.json`.

      1. Start: OK on the tile, `pageHello {webdriver: false}`. An evaluate installs a recorder on this page, without a new
         global: it wraps `console.info` into an array kept on the wrapper and counts `keydown`. Asserts
         `navigator.webdriver === false` and that `__msDeliver` is not in `window`.
      2. Visible (`visibilityState: visible`): up, down, left, right, ok. Each gives one page entry
         `[MediaStation] action <key>` and one `pageActionDelivered`. Then an arrow held longer than `repeatDelayMs`:
         `action {phase: repeat}` in the log and as many more page entries as `pageActionDelivered`. `keydown` stays 0.
      3. Minimized: `ShowWindow(hwnd, 2)` (`SW_SHOWMINIMIZED`, the window stays active), `IsIconic`,
         `visibilityState: hidden`, an arrow, a new page entry. If Windows hands the foreground to another window, the press
         goes right after `SW_MINIMIZE`, inside `foregroundSettleMs`, while the mode is still `app`, if the foreground is
         then managed. If no variant gives an `action`, the run ends with code 2 and the reason: the transport in that
         state then has only the evidence of the spike's probe.
      4. Restored window: Back gives one page entry `[MediaStation] back`, one `pageBackResult {handled: false}`,
         foreground>background and the shell on top. OK on the tile brings it back. Alt+Tab (`keybd_event`, the shell is the
         previous window) gives `foregroundSwitch {owner: shell}`, foreground>background and `GetForegroundWindow` equal to
         the shell, and OK on the tile brings it back again. Then, in mode app, Keyboard (if `input.json` has the key) and Home.
         `action` entries are in the log, with no new `[MediaStation] action` page entries and no new `pageActionDelivered`.
         After Home the tile goes foreground>background.

    A CDP outage has no live step: a wake shows the shell, so an Action does not go to the page then, and a socket reset
    needs UAC. A unit test covers it (BrowserHostTests.Transport.cs).

    Evidence (`measurements.jsonl`, screenshots after steps 2 and 3) goes to `logs\browserhost-action-evidence-<ts>`.
    Exit code: 0 = PASS, 1 = FAIL, 2 = undecided or could not run.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-action.ps1
#>
param(
    [string]$MediaStation = '',
    [ValidateSet('edge', 'chrome')][string]$Browser = 'edge',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [ValidateRange(10, 120)][int]$HelloSeconds = 45,
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240,
    [string]$EvidenceDir = ''
)

$ErrorActionPreference = 'Stop'

# Started from PowerShell 7, Windows PowerShell inherits a PSModulePath without its own modules (NetTCPIP).
$env:PSModulePath = (@([Environment]::GetEnvironmentVariable('PSModulePath', 'Machine'), [Environment]::GetEnvironmentVariable('PSModulePath', 'User')) | Where-Object { $_ }) -join ';'

$AppId = 'browserhost-check'
$Service = 'browserhost-sample'
$CdpPort = 9237
$StartUrl = 'https://example.com/'
$SW_SHOWMINIMIZED = 2
$SW_MINIMIZE = 6
$SW_RESTORE = 9
$repoRoot = Split-Path -Parent $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
}

if (-not ('BrowserAction.Native' -as [type])) {
    Add-Type -Namespace BrowserAction -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
[DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
[DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
'@
}

$native = [BrowserAction.Native]
# Physical pixels: without DPI awareness a scaled TV output gives logical metrics and the screenshot shows only a corner.
[void]$native::SetProcessDPIAware()
$problems = New-Object System.Collections.Generic.List[string]
$allowed = @('appIconMissing')
$profilesRoot = Join-Path $env:LOCALAPPDATA 'MediaStation\profiles'
$profileDir = Join-Path $profilesRoot $AppId
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('browserhost-action-evidence-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')) } else { $EvidenceDir }
$evidenceJsonl = Join-Path $evidenceDir 'measurements.jsonl'
$configDir = Join-Path $env:LOCALAPPDATA 'MediaStation\config'
$appsPath = Join-Path $configDir 'apps.json'
$inputPath = Join-Path $configDir 'input.json'
$backupPath = $appsPath + '.restore-bak'
$lockPath = Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'
$sampleManifest = Join-Path $PSScriptRoot 'samples\page\drivers\browserhost-sample\manifest.json'
$installRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('mediastation-browserhost-action-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))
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

function Test-ExtendedKey { param([int]$Vk) return @(0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2D, 0x2E) -contains $Vk }

function Send-KeyDown { param([byte]$Vk) $flags = if (Test-ExtendedKey -Vk $Vk) { 1 } else { 0 }; $native::keybd_event($Vk, 0, $flags, [UIntPtr]::Zero) }

function Send-KeyUp { param([byte]$Vk) $flags = if (Test-ExtendedKey -Vk $Vk) { 1 } else { 0 }; $native::keybd_event($Vk, 0, ($flags -bor 2), [UIntPtr]::Zero) }

function Send-Key {
    param([byte]$Vk)
    Send-KeyDown -Vk $Vk
    Start-Sleep -Milliseconds 60
    Send-KeyUp -Vk $Vk
}

function Send-AltTab {
    # Through the real system switcher: Alt held over Tab, then released.
    $native::keybd_event(0x12, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 100
    $native::keybd_event(0x09, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 60
    $native::keybd_event(0x09, 0, 2, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 150
    $native::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
}

function Set-Front {
    param([IntPtr]$Handle)
    if ($native::IsIconic($Handle)) { [void]$native::ShowWindow($Handle, $SW_RESTORE) }
    # No Alt tap when it is already on top: the tap would reach the page as a key.
    if ($native::GetForegroundWindow() -eq $Handle) { return }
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

function Invoke-PageEvaluate {
    # One short-lived CDP connection and one Runtime.evaluate; the reply with id 1 is the only message without Runtime.enable.
    # A tool of this check, not the product's transport.
    param([string]$Expression)
    $cts = New-Object System.Threading.CancellationTokenSource 10000
    $socket = New-Object System.Net.WebSockets.ClientWebSocket
    try {
        $socket.Options.Proxy = $null
        # GetResult on these tasks writes a VoidTaskResult to the pipeline, which would become part of the return value.
        [void]$socket.ConnectAsync([Uri](Get-PageWebSocket), $cts.Token).GetAwaiter().GetResult()
        $request = @{ id = 1; method = 'Runtime.evaluate'; params = @{ expression = $Expression; returnByValue = $true } } | ConvertTo-Json -Compress -Depth 5
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($request)
        [void]$socket.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $cts.Token).GetAwaiter().GetResult()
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
        $socket.Abort(); $socket.Dispose()
        $cts.Dispose()
    }
}

# The recorder lives on the wrapper of console.info, so the check adds no key to window. Alt is the check's own tap in Set-Front.
function Install-Recorder {
    return Invoke-PageEvaluate -Expression "(()=>{const o=console.info;const f=function(...a){f.msEntries.push(a.join(' '));return o.apply(console,a);};f.msEntries=[];f.msKeydown=0;console.info=f;window.addEventListener('keydown',(e)=>{if(e.key!=='Alt')f.msKeydown++;},true);return 'installed';})()"
}

function Get-PageFacts {
    return (Invoke-PageEvaluate -Expression "JSON.stringify({entries:(console.info.msEntries||[]).filter((e)=>e.startsWith('[MediaStation] action ')),backEntries:(console.info.msEntries||[]).filter((e)=>e==='[MediaStation] back').length,keydown:console.info.msKeydown,visibility:document.visibilityState,webdriver:navigator.webdriver,deliverInWindow:'__msDeliver' in window,recorder:Array.isArray(console.info.msEntries)})") | ConvertFrom-Json
}

function Assert-WebdriverFalse {
    param([object]$Facts, [string]$Step)
    if ($Facts.webdriver -ne $false) { Problem "${Step}: navigator.webdriver is not false" }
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

function Assert-ActionDelivered {
    # One press: one new page entry with the key and one new pageActionDelivered with the key.
    param($App, [string]$Key, [int]$EntriesBefore, [int]$DeliveredBefore)
    $arrived = Wait-For -Seconds 5 -Condition { @((Get-PageFacts).entries).Count -gt $EntriesBefore -and (Get-Count -App $App -Msg 'pageActionDelivered') -gt $DeliveredBefore }
    if (-not $arrived) { Problem "${Key}: no page entry or pageActionDelivered within 5 s"; return }
    Start-Sleep -Milliseconds 300
    $entries = @((Get-PageFacts).entries)
    $delivered = @(Get-RunEntries -ProcessId $App.Id -Msg 'pageActionDelivered')
    $newEntries = @($entries | Select-Object -Skip $EntriesBefore)
    $newDelivered = @($delivered | Select-Object -Skip $DeliveredBefore)
    Note ("{0}: page {1}, pageActionDelivered {2}" -f $Key, ($newEntries -join ' | '), ($newDelivered | ForEach-Object { $_.data.key }))
    if ($newEntries.Count -ne 1 -or $newEntries[0] -cne "[MediaStation] action $Key") { Problem "${Key}: page entries are [$($newEntries -join ' | ')], expected one" }
    if ($newDelivered.Count -ne 1 -or $newDelivered[0].data.key -ne $Key) { Problem "${Key}: pageActionDelivered x$($newDelivered.Count)" }
}

function Invoke-Minimized {
    # One pressed arrow in the minimized state; $true when the page recorded it.
    param($App, [IntPtr]$Window, [byte]$Vk, [int]$ShowCommand, [string]$Variant)
    $before = @((Get-PageFacts).entries).Count
    [void]$native::ShowWindow($Window, $ShowCommand)
    if ($ShowCommand -eq $SW_SHOWMINIMIZED) { Start-Sleep -Milliseconds 300 }
    Send-Key -Vk $Vk
    [void](Wait-For -Seconds 3 -Condition { @((Get-PageFacts).entries).Count -gt $before })
    $facts = Get-PageFacts
    $record = [ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'minimized-pass'; variant = $Variant; iconic = $native::IsIconic($Window); visibility = $facts.visibility; foreground = (Get-Foreground); window = $Window.ToInt64(); entriesBefore = $before; entriesAfter = @($facts.entries).Count }
    Add-Jsonl -Record $record
    Note ("minimized {0}: iconic {1}, visibility {2}, foreground {3}, page entries {4} -> {5}" -f $Variant, $record.iconic, $record.visibility, ($record.foreground | ConvertTo-Json -Compress), $before, $record.entriesAfter)
    return [pscustomobject]@{ Hit = (@($facts.entries).Count -gt $before -and $record.iconic -and $facts.visibility -eq 'hidden'); Record = $record }
}

function Restore-Foreground {
    # Back to mode app with the window on top: the external switch rule (AD-15) may have sent the tile to Background, and
    # then only OK on the shell's tile brings it back, without any page entry.
    param($App, [IntPtr]$Window)
    $changes = @(Get-RunEntries -ProcessId $App.Id -Msg 'appStateChanged' | Where-Object { $_.data.appId -eq $AppId })
    $state = if ($changes.Count -gt 0) { [string]$changes[-1].data.to } else { '' }
    if ($state -match '(?i)^background$') {
        Note 'the tile went to Background; OK on the tile brings it back'
        Set-Front -Handle (Get-ShellHandle -App $App)
        Start-Sleep -Milliseconds 800
        Send-Key -Vk $okVk
        if (-not (Wait-For -Seconds 15 -Condition { $last = @(Get-RunEntries -ProcessId $App.Id -Msg 'appStateChanged' | Where-Object { $_.data.appId -eq $AppId })[-1]; [string]$last.data.to -match '(?i)^foreground$' })) { throw 'the tile did not return to Foreground' }
    }
    Set-Front -Handle $Window
    if (-not (Wait-For -Seconds 5 -Condition { -not $native::IsIconic($Window) -and (Get-Foreground).hwnd -eq $Window.ToInt64() })) { throw "the app window did not return to the foreground: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    Start-Sleep -Milliseconds 800
}

function Assert-Levels {
    param([object[]]$Entries)
    foreach ($entry in @($Entries | Where-Object { $_.level -in @('warn', 'error') -and $allowed -notcontains $_.msg })) {
        Problem ("unexpected log {0}: {1} {2}" -f $entry.level, $entry.msg, ($entry.data | ConvertTo-Json -Compress -Depth 4))
    }
}

# --- Preflight. ---
if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun "MediaStation.exe not found: $MediaStation - publish Release first." }
$publishDir = Split-Path -Parent $MediaStation
if (-not (Test-Path -LiteralPath (Join-Path $publishDir 'page\runtime.js'))) { Stop-CouldNotRun "the publish has no page\runtime.js next to $MediaStation" }
if (-not (Test-Path -LiteralPath $sampleManifest)) { Stop-CouldNotRun "no sample driver at $sampleManifest" }
if (-not (Test-Path -LiteralPath $appsPath)) { Stop-CouldNotRun "$appsPath does not exist" }
if (-not (Test-Path -LiteralPath $inputPath)) { Stop-CouldNotRun "$inputPath does not exist" }
# The wait can be long, so the checks of what it may overwrite come after it.
Wait-ForegroundLock
if (Test-Path -LiteralPath $backupPath) { Stop-CouldNotRun "an orphaned $backupPath exists; put it back as apps.json (or delete it) and retry" }
if (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun 'MediaStation is already running; close it and retry' }
if (@(Get-NetTCPConnection -LocalPort $CdpPort -State Listen -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun "port $CdpPort is already listening; free it and retry" }
try {
    if ([Net.ServicePointManager]::SecurityProtocol -ne [Net.SecurityProtocolType]::SystemDefault) { [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12 }
    [void](Invoke-WebRequest -Uri $StartUrl -UseBasicParsing -TimeoutSec 20)
} catch { Stop-CouldNotRun "the sample start URL $StartUrl is unreachable (offline?): $($_.Exception.Message)" }

$inputConfig = Get-Content -LiteralPath $inputPath -Raw -Encoding UTF8 | ConvertFrom-Json
$arrowKeys = 'up', 'down', 'left', 'right'
$vks = @{}
foreach ($kind in @($arrowKeys + 'ok', 'back', 'keyboard', 'home')) { $vks[$kind] = Get-KeyCode -Kind $kind }
foreach ($kind in @($arrowKeys + 'ok', 'back', 'home')) { if ($null -eq $vks[$kind]) { Stop-CouldNotRun "input.json has no key for $kind" } }
$okVk = $vks['ok']
$repeatDelayMs = 400
$repeatIntervalMs = 120
if ($null -ne $inputConfig.timing) {
    if ($null -ne $inputConfig.timing.repeatDelayMs) { $repeatDelayMs = [int]$inputConfig.timing.repeatDelayMs }
    if ($null -ne $inputConfig.timing.repeatIntervalMs) { $repeatIntervalMs = [int]$inputConfig.timing.repeatIntervalMs }
}

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$machine = [ordered]@{ computer = $env:COMPUTERNAME; board = (Get-CimInstance Win32_BaseBoard).Product; model = (Get-CimInstance Win32_ComputerSystem).Model; mediaStation = $MediaStation; browser = $Browser }
Note ('machine ' + ($machine | ConvertTo-Json -Compress))
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'machine'; machine = $machine })

$tile = [ordered]@{ type = 'web'; id = $AppId; category = 'video'; title = 'BrowserHost check'; icon = 'netflix.png'; service = $Service; browser = $Browser; cdpPort = $CdpPort }
$app = $null
$minimizedHit = $false
$minimizedReason = ''
try {
    Note "install copy $installApp"
    [void](New-Item -ItemType Directory -Path $installRoot -Force)
    Copy-Item -LiteralPath $publishDir -Destination $installApp -Recurse -Force
    $driverDir = Join-Path $installApp ('page\drivers\' + $Service)
    [void](New-Item -ItemType Directory -Path $driverDir -Force)
    Copy-Item -LiteralPath $sampleManifest -Destination (Join-Path $driverDir 'manifest.json') -Force

    Copy-Item -LiteralPath $appsPath -Destination $backupPath -Force
    Set-Content -LiteralPath $appsPath -Value (@{ apps = @($tile) } | ConvertTo-Json -Depth 5) -Encoding UTF8
    Remove-Item Env:\MEDIASTATION_DEV_HARNESS -ErrorAction SilentlyContinue
    Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue
    Remove-TestProfile

    # 1. Start.
    Note '=== 1. start ==='
    $app = Start-Run -Exe (Join-Path $installApp (Split-Path -Leaf $MediaStation))
    Start-Sleep -Seconds 2
    Set-Front -Handle (Get-ShellHandle -App $app)
    Start-Sleep -Milliseconds 800
    Note 'injected OK'
    Send-Key -Vk $okVk
    if (-not (Wait-For -Seconds 30 -Condition { (Get-Count -App $app -Msg 'appWindowAttached') -ge 1 })) { throw 'no appWindowAttached within 30s' }
    if (-not (Wait-For -Seconds $HelloSeconds -Condition { (Get-Count -App $app -Msg 'pageHello') -ge 1 })) { throw "no pageHello within ${HelloSeconds}s" }
    if (-not (Wait-For -Seconds 15 -Condition { (Get-Count -App $app -Msg 'cdpConnected') -ge 1 })) { throw 'no cdpConnected within 15s' }
    $window = [IntPtr]([int64](Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached' | Select-Object -First 1).data.hwnd)
    $hello = Get-RunEntries -ProcessId $app.Id -Msg 'pageHello' | Select-Object -Last 1
    if ($hello.data.webdriver -ne $false) { Problem 'pageHello.webdriver is not false' }

    [void](Install-Recorder)
    $facts = Get-PageFacts
    Note ("page: visibility {0}, webdriver {1}, __msDeliver in window {2}, recorder {3}" -f $facts.visibility, $facts.webdriver, $facts.deliverInWindow, $facts.recorder)
    if ($facts.webdriver -ne $false) { Problem 'navigator.webdriver is not false' }
    if ($facts.deliverInWindow -ne $false) { Problem '__msDeliver is in window' }
    if ($facts.recorder -ne $true) { Problem 'the recorder is not on console.info' }

    # 2. Visible.
    Note '=== 2. visible ==='
    Set-Front -Handle $window
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() })) { Problem "the app window is not in the foreground: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    Start-Sleep -Milliseconds 800
    $facts = Get-PageFacts
    if ($facts.visibility -ne 'visible') { Problem "visibilityState is $($facts.visibility), expected visible" }
    foreach ($key in @($arrowKeys + 'ok')) {
        $entriesBefore = @((Get-PageFacts).entries).Count
        $deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
        Note "injected $key"
        Send-Key -Vk $vks[$key]
        Assert-ActionDelivered -App $app -Key $key -EntriesBefore $entriesBefore -DeliveredBefore $deliveredBefore
        # In the app row OK gives press at once (InputPolicy.RequiresLongPress); the pause only keeps the presses apart.
        Start-Sleep -Milliseconds 200
    }

    Note '=== 2. held arrow ==='
    $entriesBefore = @((Get-PageFacts).entries).Count
    $deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
    $repeatsBefore = @(Get-RunEntries -ProcessId $app.Id -Msg 'action' | Where-Object { $_.data.phase -eq 'repeat' }).Count
    $holdMs = $repeatDelayMs + (4 * $repeatIntervalMs) + 150
    Send-KeyDown -Vk $vks['down']
    Start-Sleep -Milliseconds $holdMs
    Send-KeyUp -Vk $vks['down']
    Start-Sleep -Seconds 1
    $facts = Get-PageFacts
    $newEntries = @(@($facts.entries) | Select-Object -Skip $entriesBefore)
    $newDelivered = @(Get-RunEntries -ProcessId $app.Id -Msg 'pageActionDelivered' | Select-Object -Skip $deliveredBefore)
    $repeats = @(Get-RunEntries -ProcessId $app.Id -Msg 'action' | Where-Object { $_.data.phase -eq 'repeat' }).Count - $repeatsBefore
    Note ("held {0} ms: repeat actions {1}, page entries {2}, pageActionDelivered {3}, keydown {4}" -f $holdMs, $repeats, $newEntries.Count, $newDelivered.Count, $facts.keydown)
    if ($repeats -lt 1) { Problem "held arrow: no action {phase: repeat} in the log" }
    if ($newEntries.Count -ne (1 + $repeats)) { Problem "held arrow: $($newEntries.Count) page entries, expected one press and $repeats repeats" }
    if ($newDelivered.Count -ne $newEntries.Count) { Problem "held arrow: pageActionDelivered x$($newDelivered.Count), page entries x$($newEntries.Count)" }
    if (@($newEntries | Where-Object { $_ -cne '[MediaStation] action down' }).Count -gt 0) { Problem "held arrow: other page entries: $($newEntries -join ' | ')" }
    if ($facts.keydown -ne 0) { Problem "the page saw keydown x$($facts.keydown)" }
    Assert-WebdriverFalse -Facts $facts -Step 'step 2'
    Save-Evidence -Stage 'visible' -Window $window -Extra @{ visibility = $facts.visibility; webdriver = $facts.webdriver; entries = @($facts.entries); keydown = $facts.keydown; repeats = $repeats }

    # 3. Minimized.
    Note '=== 3. minimized, SW_SHOWMINIMIZED ==='
    $firstPass = Invoke-Minimized -App $app -Window $window -Vk $vks['up'] -ShowCommand $SW_SHOWMINIMIZED -Variant 'SW_SHOWMINIMIZED'
    $minimizedHit = $firstPass.Hit
    if ($minimizedHit) {
        Save-Evidence -Stage 'minimized' -Window $window -Extra @{ variant = 'SW_SHOWMINIMIZED'; pass = $firstPass.Record }
    }
    else {
        Restore-Foreground -App $app -Window $window
        Note '=== 3. minimized, press inside the foreground settle window ==='
        $secondPass = Invoke-Minimized -App $app -Window $window -Vk $vks['up'] -ShowCommand $SW_MINIMIZE -Variant 'SW_MINIMIZE'
        $minimizedHit = $secondPass.Hit
        if ($minimizedHit) { Save-Evidence -Stage 'minimized' -Window $window -Extra @{ variant = 'SW_MINIMIZE'; pass = $secondPass.Record } }
        else {
            $minimizedReason = 'after SW_SHOWMINIMIZED: iconic {0}, visibility {1}, foreground {2}, page entries {3} -> {4}; after SW_MINIMIZE: iconic {5}, visibility {6}, foreground {7}, page entries {8} -> {9}' -f `
                $firstPass.Record.iconic, $firstPass.Record.visibility, ($firstPass.Record.foreground | ConvertTo-Json -Compress), $firstPass.Record.entriesBefore, $firstPass.Record.entriesAfter, `
                $secondPass.Record.iconic, $secondPass.Record.visibility, ($secondPass.Record.foreground | ConvertTo-Json -Compress), $secondPass.Record.entriesBefore, $secondPass.Record.entriesAfter
            Save-Evidence -Stage 'minimized' -Window $window -Extra @{ variant = 'none'; reason = $minimizedReason }
        }
    }
    Assert-WebdriverFalse -Facts (Get-PageFacts) -Step 'step 3'
    Restore-Foreground -App $app -Window $window

    # 4. Back goes to the page and, without a driver, out to the shell. Then the keys that do not go to the page.
    Note '=== 4. Back, Keyboard, Home ==='
    $facts = Get-PageFacts
    if ($facts.visibility -ne 'visible') { Problem "step 4: visibilityState is $($facts.visibility), expected visible" }
    $entriesBefore = @($facts.entries).Count
    $deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
    $actionsBefore = @(Get-RunEntries -ProcessId $app.Id -Msg 'action').Count
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    $resultsBefore = Get-Count -App $app -Msg 'pageBackResult'
    Note 'injected back'
    Send-Key -Vk $vks['back']
    if (-not (Wait-For -Seconds 5 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'appStateChanged' | Select-Object -Skip $changesMark | Where-Object { $_.data.appId -eq $AppId -and ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() -eq 'foreground>background' }).Count -ge 1 })) { Problem 'Back: no appStateChanged foreground>background within 5 s' }
    $shellHandle = Get-ShellHandle -App $app
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $shellHandle.ToInt64() })) { Problem "Back: the shell is not on top: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Count -App $app -Msg 'pageBackResult') -gt $resultsBefore })) { Problem 'Back: no pageBackResult within 5 s' }
    $backResults = @(Get-RunEntries -ProcessId $app.Id -Msg 'pageBackResult' | Select-Object -Skip $resultsBefore)
    if ($backResults.Count -ne 1 -or $backResults[0].data.handled -ne $false) { Problem "Back: pageBackResult x$($backResults.Count), handled [$(($backResults | ForEach-Object { $_.data.handled }) -join ', ')], expected False" }
    $backFacts = Get-PageFacts
    if (($backFacts.backEntries - $facts.backEntries) -ne 1) { Problem "Back: page entries [MediaStation] back $($facts.backEntries) -> $($backFacts.backEntries), expected one more" }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'back'; results = $backResults.Count; backEntries = $backFacts.backEntries })
    Restore-Foreground -App $app -Window $window

    # Alt+Tab from the tile: Restore-Foreground raised the tile over the shell, so the shell is the previous window. The
    # path of the external switch (AD-15), on which the pause on a switch depends. OK on the tile restores the state.
    Note '=== 4. Alt+Tab to the shell ==='
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    $switchesBefore = Get-Count -App $app -Msg 'foregroundSwitch'
    $shellHandle = Get-ShellHandle -App $app
    Send-AltTab
    if (-not (Wait-For -Seconds 5 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'foregroundSwitch' | Select-Object -Skip $switchesBefore | Where-Object { $_.data.owner -eq 'shell' }).Count -ge 1 })) { Problem 'Alt+Tab: no foregroundSwitch {owner: shell} within 5 s' }
    if (-not (Wait-For -Seconds 5 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'appStateChanged' | Select-Object -Skip $changesMark | Where-Object { $_.data.appId -eq $AppId -and ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() -eq 'foreground>background' }).Count -ge 1 })) { Problem 'Alt+Tab: no appStateChanged foreground>background within 5 s' }
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $shellHandle.ToInt64() })) { Problem "Alt+Tab: the shell is not on top: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    Note ("Alt+Tab: foreground {0}, shell {1}" -f ((Get-Foreground) | ConvertTo-Json -Compress), $shellHandle.ToInt64())
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'alt-tab'; foreground = (Get-Foreground); shell = $shellHandle.ToInt64(); switches = @(Get-RunEntries -ProcessId $app.Id -Msg 'foregroundSwitch' | Select-Object -Skip $switchesBefore | ForEach-Object { $_.data }) })
    Restore-Foreground -App $app -Window $window

    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    $silent = @()
    if ($null -ne $vks['keyboard']) { $silent += 'keyboard' } else { Note 'input.json has no Keyboard key: skipped' }
    foreach ($key in $silent) {
        Note "injected $key"
        Send-Key -Vk $vks[$key]
        Start-Sleep -Milliseconds 500
    }
    $silentFacts = Get-PageFacts
    if (@($silentFacts.entries).Count -ne $entriesBefore) { Problem "Back or Keyboard gave an action entry on the page: $(@($silentFacts.entries) -join ' | ')" }
    Note 'injected home'
    Send-Key -Vk $vks['home']
    if (-not (Wait-For -Seconds 5 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'appStateChanged' | Select-Object -Skip $changesMark | Where-Object { $_.data.appId -eq $AppId -and ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() -eq 'foreground>background' }).Count -ge 1 })) { Problem 'Home: no appStateChanged foreground>background within 5 s' }
    Start-Sleep -Milliseconds 500
    $finalFacts = Get-PageFacts
    $delivered = Get-Count -App $app -Msg 'pageActionDelivered'
    $actionKinds = @(Get-RunEntries -ProcessId $app.Id -Msg 'action' | Select-Object -Skip $actionsBefore | ForEach-Object { [string]$_.data.kind })
    Note ("step 4: action kinds [{0}], page entries {1} -> {2}, pageActionDelivered {3} -> {4}, keydown {5}" -f ($actionKinds -join ', '), $entriesBefore, @($finalFacts.entries).Count, $deliveredBefore, $delivered, $finalFacts.keydown)
    foreach ($key in @('back') + $silent + 'home') { if ($actionKinds -notcontains $key) { Problem "step 4: no action {kind: $key} in the log" } }
    if (@($finalFacts.entries).Count -ne $entriesBefore) { Problem "step 4: new page entries: $(@($finalFacts.entries) -join ' | ')" }
    if ($delivered -ne $deliveredBefore) { Problem "step 4: pageActionDelivered $deliveredBefore -> $delivered" }
    if ($finalFacts.keydown -ne 0) { Problem "the page saw keydown x$($finalFacts.keydown)" }
    Assert-WebdriverFalse -Facts $finalFacts -Step 'step 4'
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'silent-keys'; kinds = $actionKinds; entries = @($finalFacts.entries).Count; delivered = $delivered; keydown = $finalFacts.keydown })

    $dropped = @(Get-RunEntries -ProcessId $app.Id -Msg 'pageActionDropped')
    if ($dropped.Count -gt 0 -and -not $minimizedHit) {
        # A press in a minimized state with the foreground elsewhere can be dropped on the way; the verdict names the state.
        $allowed += 'pageActionDropped'
    }
    Assert-Levels -Entries @(Get-RunEntries -ProcessId $app.Id)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary'; minimizedReached = $minimizedHit; minimizedReason = $minimizedReason; problems = @($problems) })
}
catch {
    $problems.Add('run aborted: ' + $_.Exception.Message)
}
finally {
    try {
        # Its own catch: after a failed close the loop below still stops the app, and the profile still goes.
        try {
            if ($null -ne $app -and -not $app.HasExited) {
                [void]$app.CloseMainWindow()
                if (-not $app.WaitForExit(8000)) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
            }
        }
        catch { $problems.Add('cleanup: ' + $_.Exception.Message) }
        foreach ($process in @(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue)) {
            $path = try { $process.Path } catch { $null }
            if ($null -ne $path -and $path.StartsWith($installApp, [StringComparison]::OrdinalIgnoreCase)) { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue }
        }
        Remove-TestProfile
    }
    catch { $problems.Add('cleanup: ' + $_.Exception.Message) }
    finally {
        if (Test-Path -LiteralPath $backupPath) { Move-Item -LiteralPath $backupPath -Destination $appsPath -Force }
    }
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

if (-not $minimizedHit) {
    Write-Host ("VERDICT undecided: no live input reached the page with the window minimized, so the transport in that state has only the evidence of the spike's probe. {0}" -f $minimizedReason) -ForegroundColor Yellow
    exit 2
}

$silentNames = @($silent + 'home') | ForEach-Object { $_.Substring(0, 1).ToUpperInvariant() + $_.Substring(1) }
Write-Host ('VERDICT PASS: arrows, a held arrow and OK reached the page with the window visible, an arrow reached it minimized, webdriver stayed false, Back answered handled:false and went out to the shell, Alt+Tab switched to the shell, and these did not reach the page: {0}.' -f ($silentNames -join ', ')) -ForegroundColor Green
exit 0
