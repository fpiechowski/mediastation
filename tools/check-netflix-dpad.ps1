<#
.SYNOPSIS
    Story 7.7 check (AD-6, AD-7): arrows move the injected focus ring over the cards of one /browse row on Netflix, and OK
    opens the card, live on this machine, on a copy of the Netflix profile.

.DESCRIPTION
    Windows PowerShell, no elevation. The published app is copied to %TEMP% and runs a throwaway web tile `netflix-dpad-check`
    (service netflix, Edge, cdpPort 9238) with its own profile `profiles\netflix-dpad-check`, a robocopy of `profiles\netflix`
    without caches. The copy and the install copy are deleted and the real `apps.json` is put back in `finally`. The harness
    stays off. While `foreground.lock` of the pause measurement names a live process the script waits.

    The check is strictly separate from the product: CDP connections with `Runtime.evaluate` only, never `Runtime.enable`.
    Keys are injected with `keybd_event`, using the codes of the user's `input.json`. Picking a profile on the gate is a click
    of this probe, in the copy only; the product never picks one. The check starts no title itself; the detail modal plays its
    own preview while open. Titles, profile names and addresses are not read into `measurements.jsonl`; the screenshots show
    them, so they stay outside the repo.

      1. Start: OK on the tile, `pageHello {service: netflix, webdriver: false}`. Gate: up to 8 clicks, 8 s apart. A login form
         or the limit screen ends the run with code 2, and so do no cards after 60 s.
      2. Recorder on the wrapper of `console.info` (no new global) and `keydown` counter.
      3. right: ring on index 0, screenshot `ring.png`. right: index 1, which needs 2 visible cards. left: index 0. Each: one new
         `pageActionDelivered {key}`, one card with the ring, the same row, the size and x of the row's cards unchanged,
         `transform: none`.
      4. Held right: repeats match `pageActionDelivered`, the index does not move after 500 ms from the release. Meanwhile the
         RTT of `evaluate` is sampled every 100 ms over its own connection, and the delay of the last `pageActionDelivered`
         after the release comes from the `ts` field of the log.
      5. OK: one new `pageActionDelivered {ok}`, within 8 s `jbv` in `location.search` and the detail modal in the DOM, no ring.
         Screenshot `opened.png`. right with the modal: no ring. The probe closes the modal, right: the ring is back on the clicked card.
      6. Home: foreground>background. No `[MediaStation]` page entry, `keydown` 0, `navigator.webdriver` false, no warn or error
         in the log except `appIconMissing`.

    Evidence (`measurements.jsonl`, screenshots) goes to `logs\netflix-dpad-evidence-<ts>`.
    Exit code: 0 = PASS, 1 = FAIL, 2 = not applicable, with the reason.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1
#>
param(
    [string]$MediaStation = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [ValidateRange(10, 120)][int]$HelloSeconds = 45,
    [ValidateRange(10, 300)][int]$CardsSeconds = 60,
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240,
    [string]$EvidenceDir = ''
)

$ErrorActionPreference = 'Stop'

# Started from PowerShell 7, Windows PowerShell inherits a PSModulePath without its own modules (NetTCPIP).
$env:PSModulePath = (@([Environment]::GetEnvironmentVariable('PSModulePath', 'Machine'), [Environment]::GetEnvironmentVariable('PSModulePath', 'User')) | Where-Object { $_ }) -join ';'

$AppId = 'netflix-dpad-check'
$Service = 'netflix'
$Browser = 'edge'
$CdpPort = 9238
$GateClicks = 8
$GateClickSeconds = 8
$repoRoot = Split-Path -Parent $PSScriptRoot

# tools/pause-measure.ps1: the same caches stay out of a profile copy.
$ExcludedProfileDirs = @('Cache', 'Code Cache', 'GPUCache', 'CacheStorage', 'DawnCache', 'DawnGraphiteCache', 'DawnWebGPUCache', 'GraphiteDawnCache', 'ShaderCache', 'GrShaderCache', 'GPUPersistentCache', 'component_crx_cache', 'extensions_crx_cache')

if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
}

if (-not ('NetflixDpad.Native' -as [type])) {
    Add-Type -Namespace NetflixDpad -Name Native -MemberDefinition @'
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

$native = [NetflixDpad.Native]
# Physical pixels: without DPI awareness a scaled TV output gives logical metrics and the screenshot shows only a corner.
[void]$native::SetProcessDPIAware()
$SW_RESTORE = 9
$problems = New-Object System.Collections.Generic.List[string]
$allowed = @('appIconMissing')
$profilesRoot = Join-Path $env:LOCALAPPDATA 'MediaStation\profiles'
$sourceProfile = Join-Path $profilesRoot 'netflix'
$profileDir = Join-Path $profilesRoot $AppId
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('netflix-dpad-evidence-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')) } else { $EvidenceDir }
$evidenceJsonl = Join-Path $evidenceDir 'measurements.jsonl'
$configDir = Join-Path $env:LOCALAPPDATA 'MediaStation\config'
$appsPath = Join-Path $configDir 'apps.json'
$inputPath = Join-Path $configDir 'input.json'
$backupPath = $appsPath + '.restore-bak'
$lockPath = Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'
$focusSource = Join-Path $repoRoot 'web\page\runtime\focus.ts'
$installRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('mediastation-netflix-dpad-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))
$installApp = Join-Path $installRoot 'app'
$utf8 = New-Object System.Text.UTF8Encoding $false
$script:notApplicable = ''

# Guard: this script only ever writes to its own copy of the profile.
if ((Split-Path -Leaf $profileDir) -ne 'netflix-dpad-check' -or $profileDir -ieq $sourceProfile) { throw "Refusing to use profile $profileDir." }

function Stop-CouldNotRun { param([string]$Reason) Write-Host "VERDICT not applicable: $Reason"; exit 2 }

function Stop-NotApplicable {
    # Inside the run: `finally` still has to clean up, so this leaves through the catch.
    param([string]$Reason)
    $script:notApplicable = $Reason
    throw "not applicable: $Reason"
}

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
    param([int]$ProcessId, [string]$Msg = '')
    $path = Get-ChildItem -LiteralPath $LogsDir -Filter 'mediastation-*.jsonl' | Sort-Object Name | Select-Object -Last 1
    $stream = [System.IO.File]::Open($path.FullName, 'Open', 'Read', 'ReadWrite')
    try { $text = (New-Object System.IO.StreamReader($stream, [System.Text.Encoding]::UTF8)).ReadToEnd() } finally { $stream.Dispose() }
    $lines = $text -split "`n"
    $startAt = -1
    for ($i = $lines.Count - 1; $i -ge 0; $i--) {
        if ($lines[$i] -match '"msg":"start".*"pid":(\d+)' -and [int]$Matches[1] -eq $ProcessId) { $startAt = $i; break }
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

function Stop-Profile {
    foreach ($root in @(Get-ProfileProcesses | Where-Object { $_.CommandLine -notmatch '--type=' })) { & { $ErrorActionPreference = 'Continue'; & taskkill.exe /PID $root.ProcessId /T /F 2>&1 | Out-Null } }
    [void](Wait-For -Seconds 10 -Condition { (Get-ProfileProcesses).Count -eq 0 })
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

# Facts of the screen; the same selectors and rules as tools/pause-measure.ps1 (Get-ScreenFromFacts). Only the verdict leaves this script.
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
    hasLoginForm: !!document.querySelector('input[name="userLoginId"], [data-uia="login-page-container"], [data-uia="header-login-link"]'),
    cards: document.querySelectorAll('a[data-uia$="-card"]').length
  });
})()
'@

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
            try { [void](Invoke-PageEvaluate -Expression "(()=>{const b=document.querySelector('button[data-uia^=""profile-selector+tile-""]');if(b)b.click();return !!b;})()") }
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

# The recorder lives on the wrapper of console.info, so the check adds no key to window. Alt is the check's own tap in Set-Front.
function Install-Recorder {
    return Invoke-PageEvaluate -Expression "(()=>{const o=console.info;const f=function(...a){f.msEntries.push(a.join(' '));return o.apply(console,a);};f.msEntries=[];f.msKeydown=0;console.info=f;window.addEventListener('keydown',(e)=>{if(e.key!=='Alt')f.msKeydown++;},true);return 'installed';})()"
}

function Get-PageFacts {
    return (Invoke-PageEvaluate -Expression "JSON.stringify({entries:(console.info.msEntries||[]).filter((e)=>String(e).startsWith('[MediaStation]')).length,keydown:console.info.msKeydown,visibility:document.visibilityState,webdriver:navigator.webdriver,recorder:Array.isArray(console.info.msEntries)})") | ConvertFrom-Json
}

# State of the ring: numbers and the row's data-uia, no title. The token goes through a detached element, because the browser
# serializes the value itself. `rects` holds the visible cards of the row with the ring, or of the first row when there is no ring.
$StateTemplate = @'
(() => {
  const CARD = 'a[data-uia$="-card"]', ROW = '[data-uia^="carousel-row-section"]';
  const probe = document.createElement('div');
  probe.style.setProperty('box-shadow', '__RING__');
  const want = probe.style.getPropertyValue('box-shadow');
  const cards = [...document.querySelectorAll(CARD)];
  const ringed = cards.filter((c) => c.style.getPropertyValue('box-shadow') === want && c.style.getPropertyPriority('box-shadow') === 'important');
  const foreign = cards.filter((c) => c.style.getPropertyValue('box-shadow') !== '' && !ringed.includes(c)).length;
  const visible = (row) => [...row.querySelectorAll(CARD)].filter((c) => { const b = c.getBoundingClientRect(); return b.width > 0 && b.left >= 0 && b.right <= innerWidth; });
  const el = ringed[0] || null;
  const row = el ? el.closest(ROW) : [...document.querySelectorAll(ROW)].find((r) => visible(r).length > 0) || null;
  const list = row ? visible(row) : [];
  return JSON.stringify({
    ringCount: ringed.length,
    foreignShadow: foreign,
    modal: !!document.querySelector('[data-uia="modal-motion-container-DETAIL_MODAL"]'),
    jbv: new URLSearchParams(location.search).has('jbv'),
    row: row ? row.getAttribute('data-uia') : null,
    visible: list.length,
    index: el ? list.indexOf(el) : -1,
    transform: el ? getComputedStyle(el).transform : null,
    radius: el ? getComputedStyle(el).borderRadius : null,
    rects: list.map((c) => { const b = c.getBoundingClientRect(); return { x: b.x, w: b.width, h: b.height }; })
  });
})()
'@

function Get-State { return (Invoke-PageEvaluate -Expression $StateExpression) | ConvertFrom-Json }

# The ringed card's jbv, apart from the state, because the state goes to the evidence and this number names a title: compare only.
$RingedJbvTemplate = @'
(() => {
  const probe = document.createElement('div');
  probe.style.setProperty('box-shadow', '__RING__');
  const want = probe.style.getPropertyValue('box-shadow');
  const el = [...document.querySelectorAll('a[data-uia$="-card"]')].find((c) => c.style.getPropertyValue('box-shadow') === want);
  return el ? new URL(el.href).searchParams.get('jbv') : null;
})()
'@
$OpenedJbvExpression = "new URLSearchParams(location.search).get('jbv')"

function Test-SameRects {
    # Size and horizontal position of the row's cards; y moves with scrollIntoView, on purpose.
    param([object[]]$Before, [object[]]$After)
    if (@($Before).Count -ne @($After).Count) { return $false }
    for ($i = 0; $i -lt @($Before).Count; $i++) {
        foreach ($name in 'x', 'w', 'h') { if ([math]::Abs([double]$Before[$i].$name - [double]$After[$i].$name) -gt 0.5) { return $false } }
    }
    return $true
}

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
    param([object]$State, [string]$Step, [int]$Index, [string]$Row, [object[]]$Rects)
    Note ("{0}: rings {1}, index {2}/{3}, row {4}, transform {5}, radius {6}" -f $Step, $State.ringCount, $State.index, $State.visible, $State.row, $State.transform, $State.radius)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Step; state = $State })
    if ($State.ringCount -ne 1) { Problem "${Step}: $($State.ringCount) cards with the ring, expected 1" }
    if ($State.foreignShadow -ne 0) { Problem "${Step}: $($State.foreignShadow) cards with another inline box-shadow" }
    if ($State.index -ne $Index) { Problem "${Step}: ring on index $($State.index), expected $Index" }
    if ($State.row -cne $Row) { Problem "${Step}: ring in row $($State.row), expected $Row" }
    if ($State.transform -ne 'none') { Problem "${Step}: transform is $($State.transform)" }
    if ([string]::IsNullOrEmpty($State.radius) -or $State.radius -eq '0px') { Problem "${Step}: radius is '$($State.radius)'" }
    if (-not (Test-SameRects -Before $Rects -After $State.rects)) { Problem "${Step}: the size or x of the row's cards changed" }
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

function Get-Percentile {
    param([double[]]$Values, [double]$Share)
    if ($Values.Count -eq 0) { return $null }
    $sorted = @($Values | Sort-Object)
    return [math]::Round($sorted[[math]::Min($sorted.Count - 1, [int][math]::Floor($Share * $sorted.Count))], 2)
}

function Assert-Levels {
    # The level and name only: `data` can hold an address, and problems go to measurements.jsonl. The full entry is in the app log.
    param([object[]]$Entries)
    foreach ($entry in @($Entries | Where-Object { $_.level -in @('warn', 'error') -and $allowed -notcontains $_.msg })) {
        Problem ("unexpected log {0}: {1}" -f $entry.level, $entry.msg)
    }
}

# --- Preflight. ---
if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun "MediaStation.exe not found: $MediaStation - publish Release first." }
$publishDir = Split-Path -Parent $MediaStation
if (-not (Test-Path -LiteralPath (Join-Path $publishDir 'page\runtime.js'))) { Stop-CouldNotRun "the publish has no page\runtime.js next to $MediaStation" }
if (-not (Test-Path -LiteralPath (Join-Path $publishDir "page\drivers\$Service\manifest.json"))) { Stop-CouldNotRun "the publish has no manifest of the $Service driver" }
if (-not (Test-Path -LiteralPath $appsPath)) { Stop-CouldNotRun "$appsPath does not exist" }
if (-not (Test-Path -LiteralPath $inputPath)) { Stop-CouldNotRun "$inputPath does not exist" }
if (-not (Test-Path -LiteralPath $focusSource)) { Stop-CouldNotRun "$focusSource does not exist" }
$ringMatch = [regex]::Match((Get-Content -LiteralPath $focusSource -Raw -Encoding UTF8), "FOCUS_RING = '([^']+)'")
if (-not $ringMatch.Success) { Stop-CouldNotRun "no FOCUS_RING in $focusSource" }
$StateExpression = $StateTemplate.Replace('__RING__', $ringMatch.Groups[1].Value)
$RingedJbvExpression = $RingedJbvTemplate.Replace('__RING__', $ringMatch.Groups[1].Value)
# The wait can be long, so the checks of what it may overwrite come after it.
Wait-ForegroundLock
if (-not (Test-Path -LiteralPath $sourceProfile)) { Stop-CouldNotRun "no profile to copy: $sourceProfile" }
if (@(Get-BrowserProcesses | Where-Object { Test-UsesProfile -CommandLine $_.CommandLine -Dir $sourceProfile }).Count -gt 0) { Stop-CouldNotRun "$sourceProfile is in use; close its browser and retry" }
if (Test-Path -LiteralPath $backupPath) { Stop-CouldNotRun "an orphaned $backupPath exists; put it back as apps.json (or delete it) and retry" }
if (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun 'MediaStation is already running; close it and retry' }
if (@(Get-NetTCPConnection -LocalPort $CdpPort -State Listen -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun "port $CdpPort is already listening; free it and retry" }

$inputConfig = Get-Content -LiteralPath $inputPath -Raw -Encoding UTF8 | ConvertFrom-Json
$vks = @{}
foreach ($kind in 'left', 'right', 'ok', 'home') {
    $vks[$kind] = Get-KeyCode -Kind $kind
    if ($null -eq $vks[$kind]) { Stop-CouldNotRun "input.json has no key for $kind" }
}
$repeatDelayMs = 400
$repeatIntervalMs = 120
if ($null -ne $inputConfig.timing) {
    if ($null -ne $inputConfig.timing.repeatDelayMs) { $repeatDelayMs = [int]$inputConfig.timing.repeatDelayMs }
    if ($null -ne $inputConfig.timing.repeatIntervalMs) { $repeatIntervalMs = [int]$inputConfig.timing.repeatIntervalMs }
}

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$machine = [ordered]@{ computer = $env:COMPUTERNAME; board = (Get-CimInstance Win32_BaseBoard).Product; model = (Get-CimInstance Win32_ComputerSystem).Model; browser = $Browser }
Note ('machine ' + ($machine | ConvertTo-Json -Compress))
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'machine'; machine = $machine })

$tile = [ordered]@{ type = 'web'; id = $AppId; category = 'video'; title = 'Netflix D-pad check'; icon = 'netflix.png'; service = $Service; browser = $Browser; cdpPort = $CdpPort }
$app = $null
$summary = $null
try {
    Note "install copy $installApp"
    [void](New-Item -ItemType Directory -Path $installRoot -Force)
    Copy-Item -LiteralPath $publishDir -Destination $installApp -Recurse -Force

    Remove-TestProfile
    Note 'copying profiles\netflix'
    Copy-Profile

    Copy-Item -LiteralPath $appsPath -Destination $backupPath -Force
    Set-Content -LiteralPath $appsPath -Value (@{ apps = @($tile) } | ConvertTo-Json -Depth 5) -Encoding UTF8
    Remove-Item Env:\MEDIASTATION_DEV_HARNESS -ErrorAction SilentlyContinue
    Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue

    # 1. Start.
    Note '=== 1. start ==='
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
    $gateClicksUsed = Wait-Browse
    # The gate's click can bring a new document; hello is read after it.
    $hello = Get-RunEntries -ProcessId $app.Id -Msg 'pageHello' | Select-Object -Last 1
    if ($hello.data.service -ne $Service) { Problem "pageHello.service is $($hello.data.service)" }
    if ($hello.data.webdriver -ne $false) { Problem 'pageHello.webdriver is not false' }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'browse'; gateClicks = $gateClicksUsed; pageHello = $hello.data })

    # 2. Recorder and the baseline.
    Note '=== 2. recorder ==='
    if (-not (Wait-For -Seconds 15 -Condition { try { (Get-State).visible -gt 0 } catch { $false } })) { Stop-NotApplicable 'no card inside the screen, or the page state unreadable, within 15 s' }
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
    if ($baseline.visible -lt 2) { Stop-NotApplicable "the first row has $($baseline.visible) visible card: left and right need 2" }

    # 3. Arrows.
    Note '=== 3. right, right, left ==='
    $row = [string]$baseline.row
    Assert-Ring -State (Press-Arrow -App $app -Key 'right') -Step 'right-1' -Index 0 -Row $row -Rects $baseline.rects
    Save-Evidence -Stage 'ring' -Window $window
    Assert-Ring -State (Press-Arrow -App $app -Key 'right') -Step 'right-2' -Index 1 -Row $row -Rects $baseline.rects
    Assert-Ring -State (Press-Arrow -App $app -Key 'left') -Step 'left' -Index 0 -Row $row -Rects $baseline.rects

    # 4. Held arrow, with the RTT of evaluate over its own connection.
    Note '=== 4. held right ==='
    $deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
    $repeatsBefore = @(Get-RunEntries -ProcessId $app.Id -Msg 'action' | Where-Object { $_.data.phase -eq 'repeat' }).Count
    $holdMs = $repeatDelayMs + (4 * $repeatIntervalMs) + 150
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
    $at500 = Get-State
    Start-Sleep -Milliseconds 1000
    $later = Get-State
    $newDelivered = @(Get-RunEntries -ProcessId $app.Id -Msg 'pageActionDelivered' | Select-Object -Skip $deliveredBefore)
    $repeats = @(Get-RunEntries -ProcessId $app.Id -Msg 'action' | Where-Object { $_.data.phase -eq 'repeat' }).Count - $repeatsBefore
    $lastDelayMs = $null
    if ($newDelivered.Count -gt 0) {
        $lastDelayMs = [math]::Round(([DateTimeOffset]::Parse([string]$newDelivered[-1].ts, [Globalization.CultureInfo]::InvariantCulture) - $released).TotalMilliseconds, 1)
    }
    $rtt = [ordered]@{ samples = $samples.Count; p50Ms = (Get-Percentile -Values $samples.ToArray() -Share 0.5); maxMs = if ($samples.Count -gt 0) { [math]::Round(($samples | Measure-Object -Maximum).Maximum, 2) } else { $null } }
    Note ("held {0} ms: repeat actions {1}, pageActionDelivered {2}, index {3} -> {4}, RTT p50 {5} ms, max {6} ms over {7}, last delivered {8} ms after the release" -f $holdMs, $repeats, $newDelivered.Count, $at500.index, $later.index, $rtt.p50Ms, $rtt.maxMs, $rtt.samples, $lastDelayMs)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'held'; holdMs = $holdMs; repeats = $repeats; delivered = $newDelivered.Count; rtt = $rtt; lastDeliveredAfterReleaseMs = $lastDelayMs; indexAt500 = $at500.index; indexLater = $later.index })
    if ($repeats -lt 1) { Problem 'held arrow: no action {phase: repeat} in the log' }
    if ($newDelivered.Count -ne (1 + $repeats)) { Problem "held arrow: pageActionDelivered x$($newDelivered.Count), expected one press and $repeats repeats" }
    if (@($newDelivered | Where-Object { $_.data.key -ne 'right' }).Count -gt 0) { Problem 'held arrow: pageActionDelivered with another key' }
    if ($at500.index -ne $later.index) { Problem "held arrow: the index moved after the release, $($at500.index) -> $($later.index)" }
    if ($later.ringCount -ne 1) { Problem "held arrow: $($later.ringCount) cards with the ring" }

    # 5. OK and the modal.
    Note '=== 5. OK ==='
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
    $state = Get-State
    Note ("ok: opened {0} after {1} ms, jbv {2}, modal {3}, rings {4}" -f $opened, $openedMs, $state.jbv, $state.modal, $state.ringCount)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'ok'; opened = $opened; openedMs = $openedMs; jbv = $state.jbv; modal = $state.modal; ringCount = $state.ringCount })
    if (-not $opened) { Problem 'ok: no jbv in location.search and detail modal within 8 s' }
    elseif ((Invoke-PageEvaluate -Expression $OpenedJbvExpression) -cne $ringedJbv) { Problem 'ok: the jbv in location.search is not the one of the ringed card' }
    if ($state.ringCount -ne 0) { Problem "ok: $($state.ringCount) cards with the ring under the modal" }
    # The modal fades in; right after it enters the DOM the screenshot shows little of it.
    Start-Sleep -Milliseconds 1500
    Save-Evidence -Stage 'opened' -Window $window

    $state = Press-Arrow -App $app -Key 'right'
    Note ("right with the modal: rings {0}, modal {1}" -f $state.ringCount, $state.modal)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'right-modal'; ringCount = $state.ringCount; modal = $state.modal })
    if ($state.ringCount -ne 0) { Problem "right with the modal: $($state.ringCount) cards with the ring" }
    if ($state.modal -ne $true) { Problem 'right with the modal: the modal is gone' }

    if ((Invoke-PageEvaluate -Expression "(()=>{const b=document.querySelector('[data-uia=""previewModal-closebtn""]');if(b)b.click();return !!b;})()") -ne $true) { Problem 'no close button on the modal' }
    if (-not (Wait-For -Seconds 8 -Condition { -not (Get-State).modal })) { Problem 'the modal did not close within 8 s' }
    Start-Sleep -Milliseconds 500
    $state = Press-Arrow -App $app -Key 'right'
    Note ("right after the modal: rings {0}, index {1}, row {2}" -f $state.ringCount, $state.index, $state.row)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'right-after-modal'; state = $state })
    if ($state.ringCount -ne 1) { Problem "right after the modal: $($state.ringCount) cards with the ring, expected 1" }
    if ((Invoke-PageEvaluate -Expression $RingedJbvExpression) -cne $ringedJbv) { Problem 'right after the modal: the ring is not on the clicked card' }

    # 6. Home and the page's silence.
    Note '=== 6. Home ==='
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    Note 'injected home'
    Send-Key -Vk $vks['home']
    if (-not (Wait-For -Seconds 5 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'appStateChanged' | Select-Object -Skip $changesMark | Where-Object { $_.data.appId -eq $AppId -and ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() -eq 'foreground>background' }).Count -ge 1 })) { Problem 'Home: no appStateChanged foreground>background within 5 s' }
    Start-Sleep -Milliseconds 500
    $finalFacts = Get-PageFacts
    Note ("final: [MediaStation] entries {0}, keydown {1}, webdriver {2}" -f $finalFacts.entries, $finalFacts.keydown, $finalFacts.webdriver)
    if ($finalFacts.recorder -ne $true) { Problem 'the recorder is gone: the page got a new document during the run' }
    if ($finalFacts.entries -ne 0) { Problem "console.info got [MediaStation] x$($finalFacts.entries)" }
    if ($finalFacts.keydown -ne 0) { Problem "the page saw keydown x$($finalFacts.keydown)" }
    if ($finalFacts.webdriver -ne $false) { Problem 'navigator.webdriver is not false' }
    Assert-Levels -Entries @(Get-RunEntries -ProcessId $app.Id)
    $summary = [ordered]@{ entries = $finalFacts.entries; keydown = $finalFacts.keydown; webdriver = $finalFacts.webdriver; rtt = $rtt; lastDeliveredAfterReleaseMs = $lastDelayMs; openedMs = $openedMs }
}
catch {
    if ($script:notApplicable.Length -eq 0) { $problems.Add('run aborted: ' + $_.Exception.Message) }
}
finally {
    try {
        # Its own catch: after a failed close the loop below still stops the app, and the profile copy still goes.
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

Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary'; notApplicable = $script:notApplicable; problems = @($problems); results = $summary })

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

Write-Host 'VERDICT PASS: the ring moved over the cards of one /browse row, a held arrow matched its deliveries, OK opened the card, the ring came back to the clicked card after the modal, and the page saw no [MediaStation] entry and no keydown.' -ForegroundColor Green
exit 0
