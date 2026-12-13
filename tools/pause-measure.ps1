#Requires -Version 7.0
<#
.SYNOPSIS
    Multi-hour Netflix pause measurement (spec open question, repeats spike S8 for hours). Runs in the background as a
    one-shot scheduled task and survives the end of the session and the removal of the worktree.

.DESCRIPTION
    -Action Install copies this file to %LOCALAPPDATA%\MediaStation\pause-measure\runner\ and registers a one-shot task
    that runs the copy with -Action Run. Everything the run produces stays outside the repository:

      runner\pause-measure.ps1   the copy the task runs
      runner\MediaStation.Checks.psm1  the shared module of tools/ that the copy imports (the lock state, read only)
      profile\                   copy of profiles\netflix without cache directories, removed at the end of the run
      foreground.lock            only read here: the live-run script (tools/live-run.ps1, AD-21) writes it; a live foreign pid in it makes this run refuse (exit 4)
      results-<label>.jsonl      one row per event; every variant that starts ends with exactly one phase=result row and every run that passes the mutex ends with a phase=end row
      snapshots\                 DOM of error screens for later fixtures, local only, scripts stripped

    Variants run one after the other, never at once (the Netflix plan has 2 screens):
      product   flags of BrowserLaunch.BuildArguments including --kiosk, video.pause(), ShowWindow minimize-no-activate
      s8a       run A of S8: the same flags without --kiosk, Netflix player API pause, Browser.setWindowBounds minimize
    Both add --mute-audio, the only departure from the AD-1 flags: the episode must not play at night and the measurement
    is not about sound. The AD-1 method list binds BrowserHost and not this tool; the only page method used is one-shot
    Runtime.evaluate on short loopback connections.

    Result rows carry no e-mail address, profile name or auth token; page text is only used to recognise the screen.

    Exit codes of -Action Run: 0 = every variant measured, 1 = a variant ended with an error (see its result row),
    2 = could not run, 3 = no Netflix session, 4 = foreground.lock held by a live process (the live run, not this script) or another run in progress,
    5 = profiles\netflix still in use after the wait, 6 = CDP port busy. -Action Install: 0 = registered, 7 = refused because the task is running or a run is in progress.

.PARAMETER Action
    Run or Install. Omit together with -SelfTest.

.PARAMETER Variants
    Variants in order: product, s8a. A comma-separated string works too, which is what `pwsh -File` passes.

.PARAMETER HoldMinutes
    Minutes each variant holds the pause with the window minimized. -SampleMinutes sets how often a sample is taken.

.PARAMETER PlaySeconds
    Seconds of playback after video.play() before the last sample.

.PARAMETER SampleMinutes
    Minutes between samples during the hold.

.PARAMETER SourceProfileWaitMinutes
    -Action Run: how long to wait for a browser on profiles\netflix to leave before refusing with exit code 5. The
    one-shot task always uses the default.

.PARAMETER RunLabel
    Names the results file.

.PARAMETER TaskName
    -Action Install: name of the scheduled task.

.PARAMETER StartDelayMinutes
    -Action Install: minutes until the one-shot trigger.

.PARAMETER SelfTest
    Runs the decision matrix without a browser or Netflix. Exit code 0 = PASS.

.EXAMPLE
    pwsh -NoProfile -File tools/pause-measure.ps1 -SelfTest

.EXAMPLE
    pwsh -NoProfile -File tools/pause-measure.ps1 -Action Install -RunLabel full -StartDelayMinutes 2
#>
param(
    [ValidateSet('Run', 'Install')][string]$Action,
    [string[]]$Variants = @('product', 's8a'),
    [ValidateRange(1, 300)][int]$HoldMinutes = 240,
    [ValidateRange(1, 3600)][int]$PlaySeconds = 30,
    [ValidateRange(1, 240)][int]$SampleMinutes = 15,
    [ValidateRange(0, 720)][int]$SourceProfileWaitMinutes = 120,
    [ValidatePattern('^[A-Za-z0-9_-]{1,40}$')][string]$RunLabel = 'full',
    [ValidatePattern('^[A-Za-z0-9_-]{1,80}$')][string]$TaskName = 'MediaStation-PauseMeasure',
    [ValidateRange(0, 1440)][int]$StartDelayMinutes = 2,
    [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'
# Get-ForegroundLockState and Test-LockOwnerAlive live in the module; -Action Install copies it next to the runner copy.
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking

if (-not ('PauseMeasure.Native' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
namespace PauseMeasure {
    public static class Native {
        [DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint flags);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    }
}
'@
}

# ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED; bound to this thread, so it ends with the process.
$ES_KEEP_AWAKE = 0x80000003u
$SW_SHOWMINNOACTIVE = 7
$SW_RESTORE = 9
$VK_MENU = [byte]0x12
$KEYEVENTF_KEYUP = [uint32]2

$CdpPort = 9340
$MediaStationWaitMinutes = 20
$LimitAttempts = 3
$LimitRetryMinutes = 10
# S8 run B showed D7361 about a minute after play, so the last sample comes later than that.
$LateSampleSeconds = 90
# The hold loop sleeps 30 s at most, so a longer gap means the PC was not running.
$SuspectedSleepGapSeconds = 120
$RunMutexName = 'Global\MediaStation-PauseMeasure'
$NetflixBase = 'https://www.netflix.com'
$EpisodeId = '81771640'
$AllVariants = @('product', 's8a')
$ResultKeys = @('phase', 'variant', 'time', 'heldMinutes', 'videoPaused', 'currentTimeBefore', 'currentTimeAfter', 'resumed', 'screen', 'error', 'suspectedSleepSeconds', 'firstHoldError', 'firstHoldErrorMinutes')
$FatalExitCodes = @{ 'no-session' = 3; 'lock-held' = 4; 'source-profile-in-use' = 5; 'cdp-port-busy' = 6 }
$ExcludedProfileDirs = @('Cache', 'Code Cache', 'GPUCache', 'CacheStorage', 'DawnCache', 'DawnGraphiteCache', 'DawnWebGPUCache', 'GraphiteDawnCache', 'ShaderCache', 'GrShaderCache', 'GPUPersistentCache', 'component_crx_cache', 'extensions_crx_cache')

$DataRoot = Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure'
$RunnerDir = Join-Path $DataRoot 'runner'
$RunnerCopy = Join-Path $RunnerDir 'pause-measure.ps1'
$RunnerModule = Join-Path $RunnerDir 'MediaStation.Checks.psm1'
$ProfileCopy = Join-Path $DataRoot 'profile'
$LockPath = Join-Path $DataRoot 'foreground.lock'
$SnapshotDir = Join-Path $DataRoot 'snapshots'
$SourceProfile = Join-Path $env:LOCALAPPDATA 'MediaStation\profiles\netflix'
$Utf8 = New-Object System.Text.UTF8Encoding $false

# One expression evaluated in the page; the same selectors and path normalisation as spike/extension/probe.js.
$PageFactsExpression = @'
(function () {
  var path = location.pathname.replace(/^\/[a-z]{2}(-[a-z]{2})?(?=\/|$)/i, '') || '/';
  var gate = ['[data-uia="profile-gate-screen"]', '[data-uia="profile-selector"]', '.profiles-gate-container', '[data-uia="profile-choices-page"]', '.list-profiles', '[data-uia="profile-link"]'].some(function (s) { return !!document.querySelector(s); });
  var err = '';
  var errs = document.querySelectorAll('.nfp-fatal-error-view, .error-page, [data-uia*="error"], [class*="ErrorView"]');
  for (var i = 0; i < errs.length && !err; i++) { err = (errs[i].innerText || '').trim().slice(0, 400); }
  var video = document.querySelector('video');
  var limitText = err;
  if (!limitText && !video && /^\/watch/.test(path) && document.body) { limitText = (document.body.innerText || '').slice(0, 2000); }
  return JSON.stringify({
    path: path,
    hasProfileGate: gate,
    errorText: err,
    limitText: limitText,
    hasLoginForm: !!document.querySelector('input[name="userLoginId"], [data-uia="login-page-container"], [data-uia="header-login-link"]'),
    titleLinks: document.querySelectorAll('a[href*="/watch/"], a[href*="/title/"]').length,
    visibility: document.visibilityState,
    hasVideo: !!video,
    paused: video ? video.paused : null,
    currentTime: video ? video.currentTime : null,
    readyState: video ? video.readyState : null
  });
})()
'@

# probe.js nfPlayer(): undocumented Netflix player API, the pause of S8 run A.
$PlayerPauseExpression = @'
(function () {
  try {
    var vp = window.netflix.appContext.state.playerApp.getAPI().videoPlayer;
    var ids = vp.getAllPlayerSessionIds();
    var id = ids.find(function (s) { return s.indexOf('watch') === 0; }) || ids[0];
    if (!id) { return 'no-player'; }
    vp.getVideoPlayerBySessionId(id).pause();
    return 'paused';
  } catch (e) { return 'no-player'; }
})()
'@
$VideoPauseExpression = "(function () { var v = document.querySelector('video'); if (!v) { return 'no-video'; } v.pause(); return 'paused'; })()"
$VideoPlayExpression = "(function () { var v = document.querySelector('video'); if (!v) { return 'no-video'; } v.play().catch(function () {}); return 'play'; })()"
$ClickFirstProfileExpression = @'
(function () {
  var a = document.querySelector('[data-uia^="profile-selector+tile-"], [data-uia="profile-link"], .profile-link, .list-profiles a, .profiles-gate-container a');
  if (!a) { return false; }
  a.click();
  return true;
})()
'@
# /browse of 2026-10 links its tiles as /title/<id> and has no /watch/ link; /watch/<id> plays the same title.
$FirstWatchLinkExpression = "(function () { var a = document.querySelector('a[href*=""/watch/""]') || document.querySelector('a[href*=""/title/""]'); return a ? new URL(a.href).pathname.replace('/title/', '/watch/') : null; })()"
$SnapshotExpression = "(function () { var c = document.documentElement.cloneNode(true); c.querySelectorAll('script, noscript').forEach(function (e) { e.remove(); }); return c.outerHTML.slice(0, 2000000); })()"

# --- Pure decisions, covered by -SelfTest. ---

function Get-ScreenFromFacts {
    # Page facts to the screen name and the error code; the code is null on a healthy screen.
    param([object]$Facts)
    $path = [string]$Facts.path
    $errorText = [string]$Facts.errorText
    $limitPattern = '(?i)too many (people|devices|screens)|more (devices|screens)|in use on (too many|another)|zbyt wiel\w* (os|urz\u0105dz|ekran)|zbyt du\u017co (os|urz\u0105dz|ekran)|limit (ekran\w*|urz\u0105dze\u0144)'
    if ([string]$Facts.limitText -match $limitPattern) { return [pscustomobject]@{ screen = 'limit'; code = 'limit' } }
    if ($path -match '(?i)^/login' -or $Facts.hasLoginForm -eq $true) { return [pscustomobject]@{ screen = 'login'; code = 'no-session' } }
    if (-not [string]::IsNullOrWhiteSpace($errorText)) {
        # Netflix codes look like D7361-1254-C026251E, UI-800-3 or NSES-UHX; the first two parts name the error.
        $found = [regex]::Match($errorText, '\b((?:[A-Z]\d{3,5}|[A-Z]{2,5})-[0-9A-Z]{1,5})\b')
        $code = if ($found.Success) { $found.Groups[1].Value } else { 'page-error' }
        return [pscustomobject]@{ screen = 'error'; code = $code }
    }
    if ($Facts.hasProfileGate -eq $true) { return [pscustomobject]@{ screen = 'profiles'; code = $null } }
    if ($path -match '(?i)^/watch') { return [pscustomobject]@{ screen = 'watch'; code = $null } }
    if ($path -match '(?i)^/browse') { return [pscustomobject]@{ screen = 'browse'; code = $null } }
    return [pscustomobject]@{ screen = 'other'; code = 'other-screen' }
}

function Get-BrowserArguments {
    # The order of BrowserLaunch.BuildArguments; --mute-audio goes just before the initial URL.
    param([string]$Variant, [string]$ProfileDir, [int]$Port)
    $list = New-Object System.Collections.Generic.List[string]
    $list.Add("--user-data-dir=$ProfileDir")
    $list.Add("--remote-debugging-port=$Port")
    $list.Add('--no-first-run')
    $list.Add('--no-default-browser-check')
    $list.Add('--autoplay-policy=no-user-gesture-required')
    if ($Variant -eq 'product') { $list.Add('--kiosk') }
    $list.Add('--mute-audio')
    $list.Add('about:blank')
    return , $list.ToArray()
}

function ConvertTo-VariantList {
    # `pwsh -File` hands over "product,s8a" as one string.
    param([string[]]$Value)
    $list = @($Value | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    if ($list.Count -eq 0) { throw 'No variant given.' }
    foreach ($item in $list) {
        if ($item -cnotin $AllVariants) { throw "Unknown variant '$item'." }
    }
    return , $list
}

function New-ResultRow {
    param([string]$Variant, [string]$Time, [object]$HeldMinutes, [object]$VideoPaused, [object]$CurrentTimeBefore, [object]$CurrentTimeAfter, [bool]$Resumed, [object]$Screen, [object]$ErrorCode, [double]$SuspectedSleepSeconds = 0, [object]$FirstHoldError = $null, [object]$FirstHoldErrorMinutes = $null)
    return [ordered]@{
        phase = 'result'; variant = $Variant; time = $Time; heldMinutes = $HeldMinutes; videoPaused = $VideoPaused
        currentTimeBefore = $CurrentTimeBefore; currentTimeAfter = $CurrentTimeAfter; resumed = $Resumed; screen = $Screen; error = $ErrorCode
        suspectedSleepSeconds = $SuspectedSleepSeconds; firstHoldError = $FirstHoldError; firstHoldErrorMinutes = $FirstHoldErrorMinutes
    }
}

function New-SampleRow {
    # Only named facts reach the file: page text stays out, it can carry an address or a profile name.
    param([string]$Variant, [string]$Stage, [string]$Time, [object]$HeldMinutes, [object]$Facts, [object]$Classified)
    return [ordered]@{
        phase = 'sample'; variant = $Variant; time = $Time; stage = $Stage; heldMinutes = $HeldMinutes
        visibility = $Facts.visibility; videoPaused = $Facts.paused; currentTime = $Facts.currentTime; readyState = $Facts.readyState
        screen = $Classified.screen; error = $Classified.code
    }
}

function Test-CommandLineUsesProfile {
    # Same rule as BrowserLaunch.CommandLineMatchesProfile: a subdirectory or a longer name does not match.
    param([string]$CommandLine, [string]$ProfileDir)
    if ([string]::IsNullOrEmpty($CommandLine)) { return $false }
    $line = $CommandLine.Replace('"', '')
    $needle = '--user-data-dir=' + $ProfileDir.TrimEnd('\', '/')
    $from = 0
    while ($from -lt $line.Length) {
        $at = $line.IndexOf($needle, $from, [StringComparison]::OrdinalIgnoreCase)
        if ($at -lt 0) { return $false }
        $tail = $at + $needle.Length
        while ($tail -lt $line.Length -and $line[$tail] -in @('\', '/')) { $tail++ }
        if ($tail -eq $line.Length -or [char]::IsWhiteSpace($line[$tail])) { return $true }
        $from = $at + $needle.Length
    }
    return $false
}

function Test-LoopbackUrl {
    param([string]$Url)
    $uri = [Uri]$null
    if (-not [Uri]::TryCreate($Url, [UriKind]::Absolute, [ref]$uri)) { return $false }
    return $uri.Host -eq '127.0.0.1'
}

function Get-VariantStopCode {
    param([string]$Message)
    $found = [regex]::Match([string]$Message, '^variant-stop:(.+)$')
    if ($found.Success) { return $found.Groups[1].Value }
    return $null
}

function Get-TaskArguments {
    param([string]$ScriptPath, [string[]]$VariantList, [int]$Hold, [int]$Play, [int]$Sample, [string]$Label)
    return ('-NoProfile -WindowStyle Hidden -File "{0}" -Action Run -Variants {1} -HoldMinutes {2} -PlaySeconds {3} -SampleMinutes {4} -RunLabel {5}' -f $ScriptPath, ($VariantList -join ','), $Hold, $Play, $Sample, $Label)
}

function Get-TaskSpec {
    # What Invoke-Install registers: the copy outside the checkout, never the file that is running.
    param([string[]]$VariantList, [int]$Hold, [int]$Play, [int]$Sample, [string]$Label)
    return [pscustomobject]@{
        ScriptPath = $RunnerCopy
        WorkingDirectory = $RunnerDir
        Arguments = Get-TaskArguments -ScriptPath $RunnerCopy -VariantList $VariantList -Hold $Hold -Play $Play -Sample $Sample -Label $Label
        LogonType = 'Interactive'
        RunLevel = 'Limited'
        ExecutionTimeLimit = New-TimeSpan -Hours 14
    }
}

function Get-InstallExitCode {
    # A running task is still writing its result, so it is not replaced.
    param([object]$TaskState)
    if ([string]$TaskState -eq 'Running') { return 7 }
    return 0
}

function Test-RunInProgress {
    # A run holds a handle to the mutex for its whole life and the handle dies with the process, so existing is enough.
    $open = $null
    if (-not [System.Threading.Mutex]::TryOpenExisting($RunMutexName, [ref]$open)) { return $false }
    $open.Dispose()
    return $true
}

function Test-PathUnder {
    param([string]$Path, [string]$Root)
    $base = [IO.Path]::GetFullPath($Root).TrimEnd('\', '/') + '\'
    return [IO.Path]::GetFullPath($Path).StartsWith($base, [StringComparison]::OrdinalIgnoreCase)
}

function Find-CheckoutRoot {
    # The nearest parent with .git (a directory in a clone, a file in a worktree); null outside a checkout.
    param([string]$From)
    for ($dir = $From; -not [string]::IsNullOrEmpty($dir); $dir = [IO.Path]::GetDirectoryName($dir)) {
        if (Test-Path -LiteralPath (Join-Path $dir '.git')) { return $dir }
    }
    return $null
}

function Get-Now { return [DateTimeOffset]::UtcNow }

function Invoke-IoRetry {
    # A reader holding a file open for a moment must not end a measurement.
    param([scriptblock]$Action)
    for ($attempt = 1; ; $attempt++) {
        try { & $Action; return }
        catch [System.IO.IOException] {
            if ($attempt -ge 50) { throw }
            Start-Sleep -Milliseconds 200
        }
    }
}

function Get-CdpResult {
    # Without this check a reply that parses to null looks like success to every caller.
    param([object]$Reply, [string]$Method)
    if ($null -ne $Reply -and $null -ne $Reply.error) { throw "CDP $Method failed: $($Reply.error.message)" }
    if ($null -eq $Reply -or $null -eq $Reply.result) { throw 'CDP reply without result' }
    return $Reply.result
}

# --- Foreground lock: only read here. Since ticket 6.12 (AD-21) the live-run script writes foreground.lock (tools/live-run/lock.ps1); its state is Get-ForegroundLockState in tools/MediaStation.Checks.psm1. ---

# --- Result file. ---

function Add-Row {
    param([object]$Row)
    $line = ($Row | ConvertTo-Json -Compress -Depth 6) + "`n"
    Invoke-IoRetry -Action { [System.IO.File]::AppendAllText($script:ResultsPath, $line, $Utf8) }
}

function Get-UtcNow { return [DateTimeOffset]::UtcNow.ToString('o') }

function Add-EventRow {
    param([string]$Variant, [string]$EventName, [hashtable]$Data = @{})
    $row = [ordered]@{ phase = 'event'; variant = $Variant; time = (Get-UtcNow); event = $EventName }
    foreach ($key in $Data.Keys) { $row[$key] = $Data[$key] }
    Add-Row -Row $row
}

# --- Profile copy and processes. ---

function Get-BrowserProcesses {
    return @(Get-CimInstance Win32_Process -Filter "Name='msedge.exe' OR Name='chrome.exe'")
}

function Test-ProfileInUse {
    param([string]$ProfileDir)
    return @(Get-BrowserProcesses | Where-Object { Test-CommandLineUsesProfile -CommandLine $_.CommandLine -ProfileDir $ProfileDir }).Count -gt 0
}

function Stop-ProfileProcesses {
    # A killed runner leaves its browser behind; this directory belongs to the runner alone.
    param([string]$ProfileDir)
    foreach ($process in @(Get-BrowserProcesses | Where-Object { Test-CommandLineUsesProfile -CommandLine $_.CommandLine -ProfileDir $ProfileDir })) {
        Stop-Process -Id $process.ProcessId -Force -ErrorAction SilentlyContinue
    }
}

function Copy-ProfileTree {
    param([string]$Source, [string]$Destination)
    $robocopyArguments = @($Source, $Destination, '/E', '/XJ', '/R:1', '/W:1', '/NFL', '/NDL', '/NJH', '/NJS', '/NP', '/XD') + $ExcludedProfileDirs + @('/XF', 'lockfile', 'SingletonLock', 'SingletonCookie', 'SingletonSocket')
    $null = & robocopy @robocopyArguments
    # Robocopy exit codes below 8 mean success.
    if ($LASTEXITCODE -ge 8) { throw "robocopy exit code $LASTEXITCODE" }
    $global:LASTEXITCODE = 0
}

function Remove-ProfileCopy {
    param([string]$Path)
    for ($attempt = 0; $attempt -lt 10 -and (Test-Path -LiteralPath $Path); $attempt++) {
        try { Remove-Item -LiteralPath $Path -Recurse -Force -ErrorAction Stop }
        catch { Start-Sleep -Seconds 3 }
    }
    return -not (Test-Path -LiteralPath $Path)
}

function Test-PortFree {
    param([int]$Port)
    $listener = New-Object System.Net.Sockets.TcpListener ([System.Net.IPAddress]::Loopback, $Port)
    try { $listener.Start(); return $true }
    catch { return $false }
    finally { $listener.Stop() }
}

function Find-EdgeExecutable {
    foreach ($root in @(${env:ProgramFiles(x86)}, $env:ProgramFiles, $env:LOCALAPPDATA)) {
        if ([string]::IsNullOrWhiteSpace($root)) { continue }
        $candidate = Join-Path $root 'Microsoft\Edge\Application\msedge.exe'
        if (Test-Path -LiteralPath $candidate) { return $candidate }
    }
    return $null
}

# --- CDP: short connections on loopback only. ---

function Invoke-CdpCommand {
    # One short-lived connection and one command. No domain is enabled, so the reply with id 1 is the only message.
    param([string]$WebSocketUrl, [string]$Method, [hashtable]$CommandParams = @{}, [int]$TimeoutMs = 15000)
    if (-not (Test-LoopbackUrl -Url $WebSocketUrl)) { throw "CDP URL is not on loopback: $WebSocketUrl" }
    $socket = New-Object System.Net.WebSockets.ClientWebSocket
    $socket.Options.Proxy = $null
    $cts = New-Object System.Threading.CancellationTokenSource $TimeoutMs
    try {
        # GetResult on these tasks writes a VoidTaskResult to the pipeline, which would become part of the return value.
        [void]$socket.ConnectAsync([Uri]$WebSocketUrl, $cts.Token).GetAwaiter().GetResult()
        $request = @{ id = 1; method = $Method; params = $CommandParams } | ConvertTo-Json -Compress -Depth 6
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($request)
        [void]$socket.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $cts.Token).GetAwaiter().GetResult()
        $buffer = New-Object byte[] 65536
        $message = New-Object System.IO.MemoryStream
        try {
            do {
                $received = $socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $cts.Token).GetAwaiter().GetResult()
                $message.Write($buffer, 0, $received.Count)
            } while (-not $received.EndOfMessage)
            $reply = [System.Text.Encoding]::UTF8.GetString($message.ToArray()) | ConvertFrom-Json
        }
        finally { $message.Dispose() }
        return Get-CdpResult -Reply $reply -Method $Method
    }
    finally { $socket.Abort(); $socket.Dispose(); $cts.Dispose() }
}

function Get-CdpJson {
    param([string]$Path)
    return Invoke-RestMethod -Uri "http://127.0.0.1:$CdpPort$Path" -NoProxy -TimeoutSec 5
}

function Assert-BrowserAlive {
    if ($null -eq $script:BrowserProcess -or $script:BrowserProcess.HasExited) { throw 'variant-stop:browser-exited' }
}

function Update-PageTarget {
    # The target this runner knows, or the first page when it is gone: a root handover replaces the targets.
    $targets = @(@(Get-CdpJson -Path '/json/list') | Where-Object { $_.type -eq 'page' -and ([string]$_.url) -match '^(about:blank|https?://)' })
    $target = @($targets | Where-Object { $_.id -eq $script:PageTargetId }) + $targets | Select-Object -First 1
    if ($null -eq $target) { return $false }
    $script:PageWebSocket = [string]$target.webSocketDebuggerUrl
    $script:PageTargetId = [string]$target.id
    return $true
}

function Invoke-Page {
    # The value of one Runtime.evaluate on the page. The socket of a page can refuse with 500 for seconds on the first
    # start of a profile and a root handover replaces the targets, so a failed call is tried again on a fresh target.
    param([string]$Expression)
    Assert-BrowserAlive
    $evaluate = @{ expression = $Expression; returnByValue = $true }
    $result = $null
    for ($attempt = 1; $null -eq $result; $attempt++) {
        try {
            $result = Invoke-CdpCommand -WebSocketUrl $script:PageWebSocket -Method 'Runtime.evaluate' -CommandParams $evaluate
        }
        catch {
            Assert-BrowserAlive
            if ($attempt -ge 8) { throw }
            Start-Sleep -Seconds 2
            try { $null = Update-PageTarget } catch { Assert-BrowserAlive }
        }
    }
    if ($null -ne $result.exceptionDetails) { throw "Runtime.evaluate failed: $($result.exceptionDetails.text)" }
    return $result.result.value
}

function Read-Screen {
    # Page facts with their classification; null only when the page cannot answer three times in a row.
    for ($attempt = 0; $attempt -lt 3; $attempt++) {
        try {
            $facts = (Invoke-Page -Expression $PageFactsExpression) | ConvertFrom-Json
            $classified = Get-ScreenFromFacts -Facts $facts
            $script:LastScreen = $classified.screen
            return [pscustomobject]@{ Facts = $facts; Screen = $classified.screen; Code = $classified.code; Classified = $classified }
        }
        catch {
            if ($_.Exception.Message -eq 'variant-stop:browser-exited') { throw }
            Start-Sleep -Seconds 1
        }
    }
    return $null
}

function Save-Snapshot {
    # One file per screen and code in a variant: a screen that stays for hours is not worth one file per sample.
    param([string]$Variant, [string]$Stage, [string]$Screen, [object]$Code, [hashtable]$Seen)
    $key = "$Screen|$Code"
    if ($Seen.ContainsKey($key)) { return }
    try {
        $html = Invoke-Page -Expression $SnapshotExpression
        $name = '{0}-{1}-{2}-{3}-{4}.html' -f $script:Label, $Variant, $Stage, $Screen, [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')
        [System.IO.File]::WriteAllText((Join-Path $SnapshotDir $name), [string]$html, $Utf8)
        $Seen[$key] = $true
        Add-EventRow -Variant $Variant -EventName 'snapshot' -Data @{ file = $name; screen = $Screen; error = $Code }
    }
    catch {
        if ($_.Exception.Message -eq 'variant-stop:browser-exited') { throw }
        Add-EventRow -Variant $Variant -EventName 'snapshot-failed' -Data @{ screen = $Screen; error = $Code }
    }
}

function Write-Sample {
    param([string]$Variant, [string]$Stage, [object]$HoldStart, [hashtable]$Seen)
    $read = Read-Screen
    $held = if ($null -eq $HoldStart) { $null } else { [math]::Round(((Get-Now) - $HoldStart).TotalMinutes, 1) }
    if ($null -eq $read) {
        $read = [pscustomobject]@{
            Facts = [pscustomobject]@{ visibility = $null; paused = $null; currentTime = $null; readyState = $null }
            Screen = 'other'; Code = 'no-page-facts'; Classified = [pscustomobject]@{ screen = 'other'; code = 'no-page-facts' }
        }
        $script:LastScreen = 'other'
    }
    Add-Row -Row (New-SampleRow -Variant $Variant -Stage $Stage -Time (Get-UtcNow) -HeldMinutes $held -Facts $read.Facts -Classified $read.Classified)
    if ($read.Screen -in @('error', 'other', 'limit')) { Save-Snapshot -Variant $Variant -Stage $Stage -Screen $read.Screen -Code $read.Code -Seen $Seen }
    return $read
}

function Set-BrowserWindowState {
    # The Browser domain lives on the browser target, so it gets its own short connection (spike/harness/drivers.mjs).
    param([string]$WindowState)
    $browserSocket = (Get-CdpJson -Path '/json/version').webSocketDebuggerUrl
    $window = Invoke-CdpCommand -WebSocketUrl $browserSocket -Method 'Browser.getWindowForTarget' -CommandParams @{ targetId = $script:PageTargetId }
    $null = Invoke-CdpCommand -WebSocketUrl $browserSocket -Method 'Browser.setWindowBounds' -CommandParams @{ windowId = $window.windowId; bounds = @{ windowState = $WindowState } }
}

# --- The steps of one variant. ---

function Wait-MediaStationGone {
    param([string]$Variant, [string]$Phase)
    $deadline = [DateTimeOffset]::UtcNow.AddMinutes($MediaStationWaitMinutes)
    while (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) {
        if ([DateTimeOffset]::UtcNow -ge $deadline) {
            Add-Row -Row ([ordered]@{ phase = 'foregroundContended'; variant = $Variant; time = (Get-UtcNow); lockPhase = $Phase; waitedMinutes = $MediaStationWaitMinutes })
            return
        }
        Start-Sleep -Seconds 15
    }
}

function Enter-Foreground {
    # The run takes the foreground only while no live process holds foreground.lock. This script only reads the lock (ticket 6.12, AD-21): the live-run script writes it.
    param([string]$Variant, [string]$Phase)
    Wait-MediaStationGone -Variant $Variant -Phase $Phase
    if ((Get-ForegroundLockState -Path $LockPath -OwnerPid $PID) -eq 'held') { throw 'variant-stop:lock-held' }
}

function Update-BrowserRoot {
    # Follows the browser's root process: the one with the copy as its profile and no --type= of a helper.
    param([string]$Variant)
    $root = @(Get-BrowserProcesses | Where-Object { $_.CommandLine -notmatch ' --type=' -and (Test-CommandLineUsesProfile -CommandLine $_.CommandLine -ProfileDir $ProfileCopy) }) | Select-Object -First 1
    if ($null -ne $root -and $root.ProcessId -ne $script:BrowserProcess.Id) {
        $script:BrowserProcess = Get-Process -Id $root.ProcessId
        Add-EventRow -Variant $Variant -EventName 'browser-root-changed' -Data @{ browserPid = $root.ProcessId }
    }
}

function Start-VariantBrowser {
    param([string]$Variant)
    if (-not (Test-PortFree -Port $CdpPort)) { throw 'variant-stop:cdp-port-busy' }
    $edge = Find-EdgeExecutable
    if ($null -eq $edge) { throw 'variant-stop:browser-missing' }

    $startInfo = New-Object System.Diagnostics.ProcessStartInfo
    $startInfo.FileName = $edge
    $startInfo.UseShellExecute = $false
    foreach ($argument in (Get-BrowserArguments -Variant $Variant -ProfileDir $ProfileCopy -Port $CdpPort)) { $startInfo.ArgumentList.Add($argument) }
    $script:BrowserProcess = [System.Diagnostics.Process]::Start($startInfo)
    Add-EventRow -Variant $Variant -EventName 'browser-started' -Data @{ browserPid = $script:BrowserProcess.Id }

    # The launched process is not yet proof of anything: msedge.exe can hand over to another root and exit.
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds(60)
    $target = $null
    while ($null -eq $target) {
        try {
            $target = @(Get-CdpJson -Path '/json/list') | Where-Object { $_.type -eq 'page' -and ([string]$_.url) -match '^(about:blank|https?://)' } | Select-Object -First 1
        }
        catch { $target = $null }
        if ($null -eq $target) {
            if ([DateTimeOffset]::UtcNow -ge $deadline) {
                Update-BrowserRoot -Variant $Variant
                Assert-BrowserAlive
                throw 'variant-stop:cdp-unavailable'
            }
            Start-Sleep -Milliseconds 500
        }
    }
    $script:PageWebSocket = [string]$target.webSocketDebuggerUrl
    $script:PageTargetId = [string]$target.id
    Update-BrowserRoot -Variant $Variant

    $deadline = [DateTimeOffset]::UtcNow.AddSeconds(30)
    $script:BrowserWindow = [IntPtr]::Zero
    while ($script:BrowserWindow -eq [IntPtr]::Zero) {
        Update-BrowserRoot -Variant $Variant
        Assert-BrowserAlive
        $script:BrowserProcess.Refresh()
        $script:BrowserWindow = $script:BrowserProcess.MainWindowHandle
        if ($script:BrowserWindow -eq [IntPtr]::Zero) {
            if ([DateTimeOffset]::UtcNow -ge $deadline) { throw 'variant-stop:no-browser-window' }
            Start-Sleep -Milliseconds 500
        }
    }

    # A window that opens behind another one has visibility=hidden, and Netflix then never creates the video.
    $inFront = Set-BrowserForeground
    Add-EventRow -Variant $Variant -EventName 'foreground-at-start' -Data @{ foreground = $inFront }
}

function Stop-VariantBrowser {
    # /browse first, so the closed variant does not keep a screen of the plan; never throws.
    param([string]$Variant)
    if ($null -eq $script:BrowserProcess) { return }
    try {
        if (-not $script:BrowserProcess.HasExited) {
            try {
                $null = Invoke-Page -Expression ("location.assign({0}); 'ok'" -f (ConvertTo-Json "$NetflixBase/browse"))
                Start-Sleep -Seconds 5
                $read = Read-Screen
                Add-EventRow -Variant $Variant -EventName 'browse-before-close' -Data @{ screen = $read.Screen }
            }
            catch { Add-EventRow -Variant $Variant -EventName 'browse-before-close-failed' }
            $script:BrowserProcess.Refresh()
            [void]$script:BrowserProcess.CloseMainWindow()
            if (-not $script:BrowserProcess.WaitForExit(30000)) {
                Add-EventRow -Variant $Variant -EventName 'browser-killed'
                $script:BrowserProcess.Kill($true)
                [void]$script:BrowserProcess.WaitForExit(10000)
            }
        }
    }
    catch { Add-EventRow -Variant $Variant -EventName 'browser-stop-failed' }
    finally {
        # Whatever failed above, a browser left on the copy would stop the next variant with cdp-port-busy.
        try { Stop-ProfileProcesses -ProfileDir $ProfileCopy } catch { Add-EventRow -Variant $Variant -EventName 'profile-processes-stop-failed' }
        $script:BrowserProcess = $null
        $script:PageWebSocket = $null
    }
}

function Open-Url {
    param([string]$Url)
    $null = Invoke-Page -Expression ("location.assign({0}); 'ok'" -f (ConvertTo-Json $Url))
    Start-Sleep -Seconds 2
}

function Wait-BrowseSettled {
    # Netflix draws the gate or the rows after the path is already /browse.
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds(45)
    do {
        $read = Read-Screen
        if ($null -ne $read) {
            if ($read.Screen -in @('login', 'limit', 'error', 'profiles')) { return $read }
            if ($read.Screen -eq 'browse' -and $read.Facts.titleLinks -gt 0) { return $read }
        }
        Start-Sleep -Seconds 1
    } while ([DateTimeOffset]::UtcNow -lt $deadline)
    return $read
}

function Wait-Playing {
    # Playing means the position moved by 3 s: a paused or stalled player must not count.
    param([string]$Variant)
    $deadline = (Get-Now).AddSeconds(90)
    $firstTime = $null
    $lastPlayCall = [DateTimeOffset]::MinValue
    do {
        $read = Read-Screen
        if ($null -ne $read) {
            if ($read.Screen -in @('login', 'limit', 'error')) { return [pscustomobject]@{ Playing = $false; Read = $read } }
            # Something covered the window after the start; the lock is held, so taking the foreground again is allowed.
            if ($read.Facts.visibility -eq 'hidden') { $null = Set-BrowserForeground }
            if ($read.Screen -eq 'watch' -and $read.Facts.hasVideo -and $read.Facts.readyState -ge 2) {
                if ($read.Facts.paused) {
                    if (((Get-Now) - $lastPlayCall).TotalSeconds -ge 5) {
                        $null = Invoke-Page -Expression $VideoPlayExpression
                        $lastPlayCall = Get-Now
                    }
                    $firstTime = $null
                }
                elseif ($null -eq $firstTime) { $firstTime = $read.Facts.currentTime }
                elseif (($read.Facts.currentTime - $firstTime) -ge 3) { return [pscustomobject]@{ Playing = $true; Read = $read } }
            }
        }
        Start-Sleep -Seconds 1
    } while ((Get-Now) -lt $deadline)
    # Only named player facts: enough to tell a missing video from a stalled one.
    if ($null -ne $read) {
        Add-EventRow -Variant $Variant -EventName 'not-playing' -Data @{ screen = $read.Screen; hasVideo = $read.Facts.hasVideo; videoPaused = $read.Facts.paused; currentTime = $read.Facts.currentTime; readyState = $read.Facts.readyState; visibility = $read.Facts.visibility }
    }
    return [pscustomobject]@{ Playing = $false; Read = $read }
}

function Open-Episode {
    # 'playing' or 'limit'; every other outcome stops the variant.
    param([string]$Variant, [hashtable]$Seen)
    Open-Url -Url "$NetflixBase/browse"
    $read = Wait-BrowseSettled
    if ($null -ne $read -and $read.Screen -eq 'profiles') {
        # The first entry of the list, as in S8: the product rule against choosing a profile does not bind the measurement.
        if (-not (Invoke-Page -Expression $ClickFirstProfileExpression)) {
            Save-Snapshot -Variant $Variant -Stage 'profile-gate' -Screen 'profiles' -Code 'profile-gate' -Seen $Seen
            throw 'variant-stop:profile-gate'
        }
        Add-EventRow -Variant $Variant -EventName 'first-profile-clicked'
        Start-Sleep -Seconds 3
        $read = Wait-BrowseSettled
    }
    if ($null -ne $read) {
        if ($read.Screen -eq 'login') { throw 'variant-stop:no-session' }
        if ($read.Screen -eq 'limit') {
            Save-Snapshot -Variant $Variant -Stage 'open' -Screen 'limit' -Code 'limit' -Seen $Seen
            return 'limit'
        }
    }

    $episode = "/watch/$EpisodeId"
    Add-EventRow -Variant $Variant -EventName 'episode' -Data @{ path = $episode }
    Open-Url -Url "$NetflixBase$episode"
    $outcome = Wait-Playing -Variant $Variant
    if ($outcome.Playing) { return 'playing' }
    if ($null -ne $outcome.Read) {
        if ($outcome.Read.Screen -eq 'login') { throw 'variant-stop:no-session' }
        if ($outcome.Read.Screen -eq 'limit') {
            Save-Snapshot -Variant $Variant -Stage 'open' -Screen 'limit' -Code 'limit' -Seen $Seen
            return 'limit'
        }
        if ($outcome.Read.Screen -in @('error', 'other')) { Save-Snapshot -Variant $Variant -Stage 'open-episode' -Screen $outcome.Read.Screen -Code $outcome.Read.Code -Seen $Seen }
    }

    # The S8 episode does not work: the first title of /browse.
    Open-Url -Url "$NetflixBase/browse"
    $read = Wait-BrowseSettled
    $fallback = Invoke-Page -Expression $FirstWatchLinkExpression
    if ([string]::IsNullOrEmpty($fallback)) {
        if ($null -ne $read -and $read.Screen -in @('error', 'other')) {
            Save-Snapshot -Variant $Variant -Stage 'open-browse' -Screen $read.Screen -Code $read.Code -Seen $Seen
            throw "variant-stop:$($read.Code)"
        }
        throw 'variant-stop:no-playback'
    }
    Add-EventRow -Variant $Variant -EventName 'episode' -Data @{ path = [string]$fallback; fallback = $true }
    Open-Url -Url "$NetflixBase$fallback"
    $outcome = Wait-Playing -Variant $Variant
    if ($outcome.Playing) { return 'playing' }
    if ($null -ne $outcome.Read) {
        if ($outcome.Read.Screen -eq 'login') { throw 'variant-stop:no-session' }
        if ($outcome.Read.Screen -eq 'limit') {
            Save-Snapshot -Variant $Variant -Stage 'open' -Screen 'limit' -Code 'limit' -Seen $Seen
            return 'limit'
        }
        if ($outcome.Read.Screen -in @('error', 'other')) {
            Save-Snapshot -Variant $Variant -Stage 'open-fallback' -Screen $outcome.Read.Screen -Code $outcome.Read.Code -Seen $Seen
            throw "variant-stop:$($outcome.Read.Code)"
        }
    }
    throw 'variant-stop:no-playback'
}

function Enter-Playback {
    param([string]$Variant, [hashtable]$Seen)
    for ($attempt = 1; $attempt -le $LimitAttempts; $attempt++) {
        if ((Open-Episode -Variant $Variant -Seen $Seen) -eq 'playing') { return }
        Add-EventRow -Variant $Variant -EventName 'limit' -Data @{ attempt = $attempt }
        if ($attempt -lt $LimitAttempts) {
            $until = [DateTimeOffset]::UtcNow.AddMinutes($LimitRetryMinutes)
            while ([DateTimeOffset]::UtcNow -lt $until) {
                Assert-BrowserAlive
                Start-Sleep -Seconds 15
            }
        }
    }
    throw 'variant-stop:limit'
}

function Suspend-Video {
    param([string]$Variant)
    $answer = Invoke-Page -Expression $(if ($Variant -eq 'product') { $VideoPauseExpression } else { $PlayerPauseExpression })
    if ($answer -ne 'paused') { throw "variant-stop:$answer" }
    $deadline = (Get-Now).AddSeconds(10)
    do {
        $read = Read-Screen
        if ($null -ne $read -and $read.Facts.paused -eq $true) { return }
        Start-Sleep -Milliseconds 500
    } while ((Get-Now) -lt $deadline)
    throw 'variant-stop:pause-failed'
}

function Hide-BrowserWindow {
    param([string]$Variant)
    if ($Variant -eq 'product') { [void][PauseMeasure.Native]::ShowWindow($script:BrowserWindow, $SW_SHOWMINNOACTIVE) }
    else { Set-BrowserWindowState -WindowState 'minimized' }
}

function Set-BrowserForeground {
    # A background process may not take the foreground; a synthetic Alt unlocks SetForegroundWindow (spike S10).
    [PauseMeasure.Native]::keybd_event($VK_MENU, 0, 0, [UIntPtr]::Zero)
    [PauseMeasure.Native]::keybd_event($VK_MENU, 0, $KEYEVENTF_KEYUP, [UIntPtr]::Zero)
    [void][PauseMeasure.Native]::SetForegroundWindow($script:BrowserWindow)
    Start-Sleep -Seconds 2
    return [PauseMeasure.Native]::GetForegroundWindow() -eq $script:BrowserWindow
}

function Restore-BrowserWindow {
    param([string]$Variant)
    if ($Variant -eq 'product') { [void][PauseMeasure.Native]::ShowWindow($script:BrowserWindow, $SW_RESTORE) }
    else { Set-BrowserWindowState -WindowState 'normal' }
    return Set-BrowserForeground
}

function Update-FirstHoldError {
    # The time to failure is the question being measured, so the first code seen in the hold is kept with its minutes.
    param([hashtable]$State, [object]$Sample, [object]$HoldStart)
    if ($null -eq $State.Code -and $null -ne $Sample.Code -and $Sample.Screen -in @('error', 'limit', 'login')) {
        $State.Code = $Sample.Code
        $State.Minutes = [math]::Round(((Get-Now) - $HoldStart).TotalMinutes, 1)
    }
}

function Invoke-Variant {
    # Sets $script:VariantExit; the finally block writes the one result row of this variant whatever happened.
    param([string]$Variant)
    $script:VariantExit = 0
    $script:LastScreen = $null
    $seen = @{}
    $holdStart = $null
    $holdError = @{ Code = $null; Minutes = $null }
    $suspectedSleep = 0.0
    $heldMinutes = $null
    $videoPaused = $null
    $timeBefore = $null
    $timeAfter = $null
    $resumed = $false
    $errorCode = $null
    try {
        Enter-Foreground -Variant $Variant -Phase 'open'
        Start-VariantBrowser -Variant $Variant
        Enter-Playback -Variant $Variant -Seen $seen
        $null = Write-Sample -Variant $Variant -Stage 'playing' -Seen $seen
        Suspend-Video -Variant $Variant
        $paused = Write-Sample -Variant $Variant -Stage 'paused' -Seen $seen
        $videoPaused = $paused.Facts.paused
        $timeBefore = $paused.Facts.currentTime
        Hide-BrowserWindow -Variant $Variant
        $holdStart = Get-Now
        Start-Sleep -Seconds 3
        $minimized = Write-Sample -Variant $Variant -Stage 'minimized' -HoldStart $holdStart -Seen $seen
        Update-FirstHoldError -State $holdError -Sample $minimized -HoldStart $holdStart

        # The hold: samples only, the window stays untouched.
        $due = $holdStart.AddMinutes($HoldMinutes)
        $nextSample = $holdStart.AddMinutes($SampleMinutes)
        while ((Get-Now) -lt $due) {
            Assert-BrowserAlive
            if ((Get-Now) -ge $nextSample) {
                $holdSample = Write-Sample -Variant $Variant -Stage 'hold' -HoldStart $holdStart -Seen $seen
                Update-FirstHoldError -State $holdError -Sample $holdSample -HoldStart $holdStart
                $nextSample = $nextSample.AddMinutes($SampleMinutes)
            }
            $remaining = ($due - (Get-Now)).TotalSeconds
            # Only the sleep is timed: a slow CDP sample on a running PC is not a sleeping PC.
            $beforeSleep = Get-Now
            Start-Sleep -Seconds ([math]::Max(1, [math]::Ceiling([math]::Min(30, $remaining))))
            $gap = ((Get-Now) - $beforeSleep).TotalSeconds
            if ($gap -gt $SuspectedSleepGapSeconds) {
                $suspectedSleep += [math]::Round($gap)
                Add-EventRow -Variant $Variant -EventName 'suspected-sleep' -Data @{ seconds = [math]::Round($gap) }
            }
        }

        Enter-Foreground -Variant $Variant -Phase 'restore'
        $endOfHold = Write-Sample -Variant $Variant -Stage 'end-of-hold' -HoldStart $holdStart -Seen $seen
        Update-FirstHoldError -State $holdError -Sample $endOfHold -HoldStart $holdStart
        $heldMinutes = [math]::Round(((Get-Now) - $holdStart).TotalMinutes, 1)
        $inFront = Restore-BrowserWindow -Variant $Variant
        Add-EventRow -Variant $Variant -EventName 'restored' -Data @{ foreground = $inFront }
        $restored = Write-Sample -Variant $Variant -Stage 'after-restore' -HoldStart $holdStart -Seen $seen
        $videoPaused = $restored.Facts.paused
        $timeAfter = $restored.Facts.currentTime
        $errorCode = $restored.Code
        $null = Invoke-Page -Expression $VideoPlayExpression
        Start-Sleep -Seconds $PlaySeconds
        $played = Write-Sample -Variant $Variant -Stage 'after-play' -HoldStart $holdStart -Seen $seen
        if ($null -eq $errorCode) { $errorCode = $played.Code }
        Start-Sleep -Seconds $LateSampleSeconds
        $late = Write-Sample -Variant $Variant -Stage 'after-play-late' -HoldStart $holdStart -Seen $seen
        if ($null -eq $errorCode) { $errorCode = $late.Code }
        $advanced = $null -ne $timeAfter -and $null -ne $played.Facts.currentTime -and ($played.Facts.currentTime - $timeAfter) -ge ($PlaySeconds / 2)
        $resumed = $null -eq $errorCode -and $late.Screen -eq 'watch' -and $late.Facts.paused -eq $false -and $advanced -and $null -ne $late.Facts.currentTime -and $late.Facts.currentTime -gt $played.Facts.currentTime
        if ($null -eq $errorCode) { $errorCode = $holdError.Code }
        if (-not $resumed -and $null -eq $errorCode) { $errorCode = 'not-resumed' }
    }
    catch {
        $errorCode = Get-VariantStopCode -Message $_.Exception.Message
        if ($null -eq $errorCode) {
            # Anything else that kills the browser under a call is still a dead browser.
            if ($null -ne $script:BrowserProcess -and $script:BrowserProcess.HasExited) { $errorCode = 'browser-exited' }
            else {
                $errorCode = 'runner-failed'
                $failure = [string]$_.Exception.Message
                Add-EventRow -Variant $Variant -EventName 'runner-failed' -Data @{ message = $failure.Substring(0, [math]::Min(300, $failure.Length)); line = $_.InvocationInfo.ScriptLineNumber }
            }
        }
    }
    finally {
        if ($null -eq $heldMinutes -and $null -ne $holdStart) { $heldMinutes = [math]::Round(((Get-Now) - $holdStart).TotalMinutes, 1) }
        $finalScreen = $script:LastScreen
        # The DOM of a failed resume is what the later fixtures are made from; the browser must still be there.
        if (-not $resumed -and $null -ne $script:BrowserProcess -and -not $script:BrowserProcess.HasExited) {
            try { Save-Snapshot -Variant $Variant -Stage 'not-resumed' -Screen $finalScreen -Code $errorCode -Seen $seen }
            catch { Add-EventRow -Variant $Variant -EventName 'snapshot-failed' -Data @{ screen = $finalScreen; error = $errorCode } }
        }
        Stop-VariantBrowser -Variant $Variant
        Add-Row -Row (New-ResultRow -Variant $Variant -Time (Get-UtcNow) -HeldMinutes $heldMinutes -VideoPaused $videoPaused -CurrentTimeBefore $timeBefore -CurrentTimeAfter $timeAfter -Resumed $resumed -Screen $finalScreen -ErrorCode $errorCode -SuspectedSleepSeconds $suspectedSleep -FirstHoldError $holdError.Code -FirstHoldErrorMinutes $holdError.Minutes)
        if ($null -ne $errorCode) { $script:VariantExit = if ($FatalExitCodes.ContainsKey($errorCode)) { $FatalExitCodes[$errorCode] } else { 1 } }
    }
}

function Add-RefusedResult {
    param([string]$Variant, [string]$Code)
    Add-Row -Row (New-ResultRow -Variant $Variant -Time (Get-UtcNow) -HeldMinutes $null -VideoPaused $null -CurrentTimeBefore $null -CurrentTimeAfter $null -Resumed $false -Screen $null -ErrorCode $Code)
}

function Stop-RefusedRun {
    # A refusal before the inner try of Invoke-RunOwned, which writes the end row itself; a reader waits for its exitCode.
    param([string]$Variant, [string]$Code, [int]$ExitCode)
    Add-RefusedResult -Variant $Variant -Code $Code
    Add-Row -Row ([ordered]@{ phase = 'end'; time = (Get-UtcNow); exitCode = $ExitCode })
    return $ExitCode
}

function Wait-SourceProfileFree {
    # The trigger fires once, so a browser left by a parallel live check must not end the measurement for good.
    param([string]$Variant)
    $deadline = (Get-Now).AddMinutes($SourceProfileWaitMinutes)
    $noted = $false
    while (Test-ProfileInUse -ProfileDir $SourceProfile) {
        if ((Get-Now) -ge $deadline) { return $false }
        if (-not $noted) {
            Add-EventRow -Variant $Variant -EventName 'source-profile-wait'
            $noted = $true
        }
        Start-Sleep -Seconds 30
    }
    return $true
}

function Invoke-Run {
    # The lock is free during a hold, so only this mutex stops a second run from killing the browser and its copy.
    $variantList = ConvertTo-VariantList -Value $Variants
    foreach ($dir in @($DataRoot, $SnapshotDir)) { [void](New-Item -ItemType Directory -Path $dir -Force) }
    $script:Label = $RunLabel
    $script:ResultsPath = Join-Path $DataRoot "results-$RunLabel.jsonl"
    $mutex = [System.Threading.Mutex]::new($false, $RunMutexName)
    $owned = $false
    try {
        # A run that was killed leaves the mutex abandoned, and the wait that reports it has taken ownership.
        try { $owned = $mutex.WaitOne(0) }
        catch [System.Threading.AbandonedMutexException] { $owned = $true }
        if (-not $owned) {
            # An event and no result or end row: with the same label this file belongs to the run in progress.
            Add-EventRow -Variant $variantList[0] -EventName 'already-running'
            return 4
        }
        return Invoke-RunOwned -VariantList $variantList
    }
    finally {
        if ($owned) { $mutex.ReleaseMutex() }
        $mutex.Dispose()
    }
}

function Invoke-RunOwned {
    param([string[]]$VariantList)
    $keepAwake = [PauseMeasure.Native]::SetThreadExecutionState($ES_KEEP_AWAKE)
    $edge = Find-EdgeExecutable
    $edgeVersion = if ($null -eq $edge) { $null } else { (Get-Item -LiteralPath $edge).VersionInfo.FileVersion }
    $scriptSha256 = (Get-FileHash -LiteralPath $PSCommandPath -Algorithm SHA256).Hash
    Add-Row -Row ([ordered]@{ phase = 'start'; time = (Get-UtcNow); computer = $env:COMPUTERNAME; runnerPid = $PID; variants = $variantList; holdMinutes = $HoldMinutes; playSeconds = $PlaySeconds; sampleMinutes = $SampleMinutes; keepAwakeResult = $keepAwake; edgeVersion = $edgeVersion; scriptSha256 = $scriptSha256 })

    $first = $variantList[0]
    if ((Get-ForegroundLockState -Path $LockPath -OwnerPid $PID) -eq 'held') {
        return Stop-RefusedRun -Variant $first -Code 'lock-held' -ExitCode 4
    }
    # The same app may have the profile open for a moment; refusing is only right once it had time to leave.
    Wait-MediaStationGone -Variant $first -Phase 'copy'
    if (-not (Wait-SourceProfileFree -Variant $first)) {
        return Stop-RefusedRun -Variant $first -Code 'source-profile-in-use' -ExitCode 5
    }
    if (-not (Test-PortFree -Port $CdpPort)) {
        Stop-ProfileProcesses -ProfileDir $ProfileCopy
        Start-Sleep -Seconds 2
        if (-not (Test-PortFree -Port $CdpPort)) {
            return Stop-RefusedRun -Variant $first -Code 'cdp-port-busy' -ExitCode 6
        }
    }

    Stop-ProfileProcesses -ProfileDir $ProfileCopy
    if (-not (Remove-ProfileCopy -Path $ProfileCopy)) {
        return Stop-RefusedRun -Variant $first -Code 'profile-copy-failed' -ExitCode 2
    }
    $exitCode = 0
    try {
        try { Copy-ProfileTree -Source $SourceProfile -Destination $ProfileCopy }
        catch {
            Add-EventRow -Variant $first -EventName 'profile-copy-failed' -Data @{ message = [string]$_.Exception.Message }
            Add-RefusedResult -Variant $first -Code 'profile-copy-failed'
            $exitCode = 2
            return $exitCode
        }
        if (-not (Test-Path -LiteralPath (Join-Path $ProfileCopy 'Local State'))) {
            Add-RefusedResult -Variant $first -Code 'profile-copy-failed'
            $exitCode = 2
            return $exitCode
        }
        Add-EventRow -Variant $first -EventName 'profile-copied'
        foreach ($variant in $variantList) {
            Invoke-Variant -Variant $variant
            if ($script:VariantExit -gt 1) { $exitCode = $script:VariantExit; break }
            if ($script:VariantExit -eq 1) { $exitCode = 1 }
        }
    }
    finally {
        $removed = Remove-ProfileCopy -Path $ProfileCopy
        Add-Row -Row ([ordered]@{ phase = 'end'; time = (Get-UtcNow); exitCode = $exitCode; profileCopyRemoved = $removed })
    }
    return $exitCode
}

function Invoke-Install {
    $variantList = ConvertTo-VariantList -Value $Variants
    $existing = Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
    $installExit = Get-InstallExitCode -TaskState $(if ($null -ne $existing) { $existing.State })
    if ($installExit -ne 0) {
        Write-Host "Refused: task $TaskName is running. Its result is still being written."
        return $installExit
    }
    # A run under another task name would lose its runner copy, and the new one-shot would only find it running.
    if (Test-RunInProgress) {
        Write-Host 'Refused: a measurement run is in progress.'
        return 7
    }
    [void](New-Item -ItemType Directory -Path $RunnerDir -Force)
    if ($PSCommandPath -ne $RunnerCopy) { Copy-Item -LiteralPath $PSCommandPath -Destination $RunnerCopy -Force }
    # The copy imports the shared module from its own directory.
    $moduleSource = Join-Path $PSScriptRoot 'MediaStation.Checks.psm1'
    if ($moduleSource -ne $RunnerModule) { Copy-Item -LiteralPath $moduleSource -Destination $RunnerModule -Force }

    $spec = Get-TaskSpec -VariantList $variantList -Hold $HoldMinutes -Play $PlaySeconds -Sample $SampleMinutes -Label $RunLabel
    $pwshPath = (Get-Command pwsh.exe).Source
    $taskAction = New-ScheduledTaskAction -Execute $pwshPath -Argument $spec.Arguments -WorkingDirectory $spec.WorkingDirectory
    $trigger = New-ScheduledTaskTrigger -Once -At ((Get-Date).AddMinutes($StartDelayMinutes).AddSeconds(15))
    $principal = New-ScheduledTaskPrincipal -UserId "$env:USERDOMAIN\$env:USERNAME" -LogonType $spec.LogonType -RunLevel $spec.RunLevel
    $settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit $spec.ExecutionTimeLimit -MultipleInstances IgnoreNew
    $null = Register-ScheduledTask -TaskName $TaskName -Action $taskAction -Trigger $trigger -Principal $principal -Settings $settings -Force
    $registered = Get-ScheduledTask -TaskName $TaskName
    Write-Host ("Task {0}: state {1}, first run {2}, action {3} {4}" -f $TaskName, $registered.State, $trigger.StartBoundary, $registered.Actions[0].Execute, $registered.Actions[0].Arguments)
    return 0
}

# --- Self-test. ---

function Invoke-StubbedSelfTest {
    # Runs the real Invoke-Run, Invoke-Variant, Enter-Playback and lock code with the browser steps replaced. PowerShell
    # resolves functions and variables through the call stack, so what is defined here wins for the callees only.
    param([scriptblock]$Assert, [string]$Temp, [int]$ForeignPid)

    $DataRoot = $Temp
    $SnapshotDir = Join-Path $Temp 'snapshots'
    $ProfileCopy = Join-Path $Temp 'profile'
    $LockPath = Join-Path $Temp 'foreground.lock'
    $RunMutexName = 'Global\MediaStation-PauseMeasure-selftest-' + [Guid]::NewGuid().ToString('N')
    $Variants = @('product', 's8a')
    $RunLabel = 'stub'
    $HoldMinutes = 2
    $SampleMinutes = 1
    $PlaySeconds = 30
    $LimitRetryMinutes = 0
    $SourceProfileWaitMinutes = 0
    $stub = @{}
    $script:StubNow = [DateTimeOffset]::new(2026, 1, 1, 0, 0, 0, [TimeSpan]::Zero)
    [void](New-Item -ItemType Directory -Path $SnapshotDir -Force)

    function Get-Now { return $script:StubNow }
    function Start-Sleep {
        param([int]$Seconds = 0, [int]$Milliseconds = 0)
        $extra = 0
        if ($stub.InHold -and $stub.SuspendSeconds -gt 0) {
            $extra = $stub.SuspendSeconds
            $stub.SuspendSeconds = 0
        }
        $script:StubNow = $script:StubNow.AddSeconds($Seconds + $extra)
        $stub.Sleeps++
        if ($null -ne $stub.OnSleep) { & $stub.OnSleep }
    }
    function Wait-MediaStationGone { param([string]$Variant, [string]$Phase) }
    function Test-ProfileInUse {
        param([string]$ProfileDir)
        if ($stub.InUse -gt 0) { $stub.InUse--; return $true }
        return $false
    }
    function Test-PortFree { param([int]$Port) return -not $stub.PortBusy }
    function Stop-ProfileProcesses { param([string]$ProfileDir) }
    function Copy-ProfileTree {
        param([string]$Source, [string]$Destination)
        $stub.Copies++
        if ($stub.CopyMode -eq 'throw') { throw 'robocopy exit code 8' }
        [void](New-Item -ItemType Directory -Path $Destination -Force)
        if ($stub.CopyMode -ne 'no-local-state') { Set-Content -LiteralPath (Join-Path $Destination 'Local State') -Value '{}' }
    }
    function Start-VariantBrowser {
        param([string]$Variant)
        $stub.Started += @($Variant)
        $stub.LockAt['open'] = Test-Path -LiteralPath $LockPath
        $script:BrowserProcess = [pscustomobject]@{ HasExited = $false }
    }
    function Stop-VariantBrowser { param([string]$Variant) $script:BrowserProcess = $null }
    function Open-Episode {
        param([string]$Variant, [hashtable]$Seen)
        if (@($stub.Episodes).Count -eq 0) { return 'playing' }
        $next = @($stub.Episodes)[0]
        $stub.Episodes = @(@($stub.Episodes) | Select-Object -Skip 1)
        if ($next -like 'variant-stop:*') { throw $next }
        return $next
    }
    function Suspend-Video { param([string]$Variant) }
    function Hide-BrowserWindow { param([string]$Variant) }
    function Restore-BrowserWindow { param([string]$Variant) return $true }
    function Invoke-Page { param([string]$Expression) return 'play' }
    function Save-Snapshot {
        param([string]$Variant, [string]$Stage, [string]$Screen, [object]$Code, [hashtable]$Seen)
        $stub.Snapshots += @($Stage)
    }
    function Write-Sample {
        # A healthy run by default; $stub.Stages overrides one stage with Screen, Code, Paused, Time or Throw (with HasExited).
        param([string]$Variant, [string]$Stage, [object]$HoldStart, [hashtable]$Seen)
        $stub.LockAt[$Stage] = Test-Path -LiteralPath $LockPath
        if ($Stage -eq 'minimized') { $stub.InHold = $true }
        $over = $stub.Stages[$Stage]
        if ($null -ne $over -and $over.ContainsKey('Throw')) {
            $script:BrowserProcess = [pscustomobject]@{ HasExited = $(if ($over.ContainsKey('HasExited')) { $over.HasExited } else { $true }) }
            throw $over.Throw
        }
        $paused = $Stage -notin @('playing', 'after-play', 'after-play-late')
        $position = switch ($Stage) { 'after-play' { 25 } 'after-play-late' { 115 } default { 10 } }
        $screen = 'watch'
        $code = $null
        if ($null -ne $over) {
            if ($over.ContainsKey('Paused')) { $paused = $over.Paused }
            if ($over.ContainsKey('Time')) { $position = $over.Time }
            if ($over.ContainsKey('Screen')) { $screen = $over.Screen }
            if ($over.ContainsKey('Code')) { $code = $over.Code }
        }
        $script:LastScreen = $screen
        return [pscustomobject]@{ Facts = [pscustomobject]@{ paused = $paused; currentTime = $position }; Screen = $screen; Code = $code }
    }
    function Reset-Stub {
        param([hashtable]$Stages = @{}, [object[]]$Episodes = @(), [int]$InUse = 0, [int]$SuspendSeconds = 0, [switch]$PortBusy, [string]$CopyMode = '')
        $stub.Clear()
        $stub.Stages = $Stages; $stub.Episodes = $Episodes; $stub.InUse = $InUse; $stub.SuspendSeconds = $SuspendSeconds; $stub.PortBusy = [bool]$PortBusy; $stub.CopyMode = $CopyMode
        $stub.LockAt = @{}; $stub.Started = @(); $stub.Snapshots = @(); $stub.Copies = 0; $stub.Sleeps = 0; $stub.InHold = $false; $stub.OnSleep = $null
        foreach ($name in 'variant.jsonl', 'results-stub.jsonl') { [IO.File]::Delete((Join-Path $Temp $name)) }
        $script:Label = 'stub'
        $script:ResultsPath = Join-Path $Temp 'variant.jsonl'
    }
    function Read-Rows { return @(Get-Content -LiteralPath $script:ResultsPath -ErrorAction SilentlyContinue | ForEach-Object { $_ | ConvertFrom-Json }) }
    function Read-Results { return @(Read-Rows | Where-Object { $_.phase -eq 'result' }) }
    function Test-OneEnd {
        param([int]$ExitCode)
        $ends = @(Read-Rows | Where-Object { $_.phase -eq 'end' })
        return $ends.Count -eq 1 -and $ends[0].exitCode -eq $ExitCode
    }
    function Invoke-StubVariant {
        param([hashtable]$Stages = @{}, [object[]]$Episodes = @(), [int]$SuspendSeconds = 0)
        Reset-Stub -Stages $Stages -Episodes $Episodes -SuspendSeconds $SuspendSeconds
        Invoke-Variant -Variant 'product'
        return @(Read-Results)[0]
    }

    # The verdict of one variant.
    $result = Invoke-StubVariant
    & $Assert ($result.resumed -eq $true -and $null -eq $result.error -and $script:VariantExit -eq 0) 'variant: a healthy path gives resumed=true and error=null'
    & $Assert ($result.suspectedSleepSeconds -eq 0 -and $null -eq $result.firstHoldError -and $null -eq $result.firstHoldErrorMinutes) 'variant: no sleep and no hold error are reported on a healthy path'
    & $Assert (@((Read-Rows) | Where-Object { $_.event -eq 'suspected-sleep' }).Count -eq 0) 'variant: no suspected-sleep event on a healthy path'
    & $Assert (@($stub.LockAt.Values | Where-Object { $_ }).Count -eq 0 -and $stub.LockAt.ContainsKey('open') -and $stub.LockAt.ContainsKey('hold') -and $stub.LockAt.ContainsKey('after-play-late')) 'lock: this script writes no foreground.lock at any stage (ticket 6.12)'
    & $Assert (-not (Test-Path -LiteralPath $LockPath)) 'lock: no file after the variant'
    & $Assert (@($stub.Snapshots).Count -eq 0) 'variant: a resumed variant saves no snapshot'

    # Every field of the row, with a distinct position and paused state per stage so that swapped fields fail.
    $result = Invoke-StubVariant -Stages @{ 'playing' = @{ Time = 90; Paused = $false }; 'paused' = @{ Time = 100; Paused = $true }; 'after-restore' = @{ Time = 107; Paused = $false }; 'after-play' = @{ Time = 130; Paused = $false }; 'after-play-late' = @{ Time = 220; Paused = $false } }
    & $Assert ($result.variant -ceq 'product' -and $null -ne $result.time -and $result.screen -ceq 'watch') 'row: variant, time and screen'
    & $Assert ($result.currentTimeBefore -eq 100 -and $result.currentTimeAfter -eq 107) 'row: currentTimeBefore is the paused stage, currentTimeAfter the restore'
    & $Assert ($result.videoPaused -eq $false) 'row: videoPaused is the state after the restore'
    & $Assert ($result.heldMinutes -eq 2) 'row: heldMinutes is the hold on the stubbed clock'
    $result = Invoke-StubVariant -Stages @{ 'paused' = @{ Time = 100; Paused = $true }; 'hold' = @{ Throw = 'variant-stop:browser-exited' } }
    & $Assert ($result.videoPaused -eq $true -and $result.currentTimeBefore -eq 100 -and $null -eq $result.currentTimeAfter -and $result.heldMinutes -ge 1 -and $result.heldMinutes -lt 2) 'row: a stop in the hold keeps the paused stage and the minutes so far'

    $result = Invoke-StubVariant -Stages @{ 'after-restore' = @{ Screen = 'error'; Code = 'D7361-1254' } }
    & $Assert ($result.error -ceq 'D7361-1254' -and $result.resumed -eq $false) 'variant: an error screen after restore gives its code and resumed=false despite a healthy late sample'
    $result = Invoke-StubVariant -Stages @{ 'after-play' = @{ Screen = 'error'; Code = 'D7361-1254' } }
    & $Assert ($result.error -ceq 'D7361-1254' -and $result.resumed -eq $false) 'variant: an error screen after play gives its code and resumed=false despite a healthy late sample'
    $result = Invoke-StubVariant -Stages @{ 'after-restore' = @{ Screen = 'login'; Code = 'no-session' } }
    & $Assert ($result.error -ceq 'no-session' -and $script:VariantExit -eq 3) 'variant: no-session in a sample after the hold, without a throw, exits 3'

    $result = Invoke-StubVariant -Stages @{ 'after-play' = @{ Paused = $true; Time = 10 }; 'after-play-late' = @{ Paused = $true; Time = 10 } }
    & $Assert ($result.resumed -eq $false -and $result.error -ceq 'not-resumed') 'variant: paused with no position change is not-resumed'
    & $Assert (@($stub.Snapshots) -contains 'not-resumed') 'variant: a failed resume with a live browser saves a snapshot'

    $result = Invoke-StubVariant -Stages @{ 'after-play' = @{ Time = 11 } }
    & $Assert ($result.resumed -eq $false -and $result.error -ceq 'not-resumed') 'variant: playing but stalled at after-play is not-resumed'

    $result = Invoke-StubVariant -Stages @{ 'after-play' = @{ Time = 25 } }
    & $Assert ($result.resumed -eq $true) 'variant: an advance of half of PlaySeconds is resumed'

    $result = Invoke-StubVariant -Stages @{ 'after-play' = @{ Time = 25 }; 'after-play-late' = @{ Time = 25 } }
    & $Assert ($result.resumed -eq $false -and $result.error -ceq 'not-resumed') 'variant: frozen between after-play and the late sample is not-resumed'

    $result = Invoke-StubVariant -Stages @{ 'after-play-late' = @{ Screen = 'error'; Code = 'D7361-1254'; Paused = $true } }
    & $Assert ($result.resumed -eq $false -and $result.error -ceq 'D7361-1254' -and $result.screen -ceq 'error') 'variant: an error in the late sample gives that code'

    # The first hold sample comes 63 s after the start of the hold on the stubbed clock (3 s settle + 30 + 30): 1.05 minutes, on the rounding midpoint. The expected value is the same
    # expression on this runtime (1.1 on PowerShell 7.7.1; 1 on .NET Framework), so the assertion stays exact: a sample timed from 60 s gives 1 and is red here (review of 6.12).
    $firstHoldMinutes = [math]::Round([TimeSpan]::FromSeconds(63).TotalMinutes, 1)
    $result = Invoke-StubVariant -Stages @{ 'hold' = @{ Screen = 'error'; Code = 'H7361-1253' } }
    & $Assert ($result.firstHoldError -ceq 'H7361-1253' -and $result.firstHoldErrorMinutes -eq $firstHoldMinutes -and $result.error -ceq 'H7361-1253') 'variant: the first hold error keeps its minutes and becomes the error'
    $result = Invoke-StubVariant -Stages @{ 'hold' = @{ Screen = 'error'; Code = 'H7361-1253' }; 'after-restore' = @{ Code = 'D7361-1254' } }
    & $Assert ($result.firstHoldError -ceq 'H7361-1253' -and $result.error -ceq 'D7361-1254') 'variant: a later code wins as error, the hold code stays'
    $result = Invoke-StubVariant -Stages @{ 'hold' = @{ Screen = 'other'; Code = 'no-page-facts' } }
    & $Assert ($null -eq $result.firstHoldError -and $null -eq $result.error -and $result.resumed -eq $true -and $script:VariantExit -eq 0) 'variant: a transient hold sample without an error screen stays out of the result'

    $result = Invoke-StubVariant -SuspendSeconds 600
    & $Assert ($result.suspectedSleepSeconds -eq 630 -and @((Read-Rows) | Where-Object { $_.event -eq 'suspected-sleep' -and $_.seconds -eq 630 }).Count -eq 1) 'variant: a gap in the hold is a suspected sleep with its seconds'

    $result = Invoke-StubVariant -Stages @{ 'playing' = @{ Throw = 'variant-stop:pause-failed' } }
    & $Assert ($result.error -ceq 'pause-failed' -and -not (Test-Path -LiteralPath $LockPath)) 'lock: gone after a thrown stop'
    & $Assert (@($stub.Snapshots).Count -eq 0) 'variant: no snapshot once the browser has exited'

    # A throw without a stop code.
    $result = Invoke-StubVariant -Stages @{ 'playing' = @{ Throw = 'boom'; HasExited = $true } }
    & $Assert ($result.error -ceq 'browser-exited' -and @((Read-Rows) | Where-Object { $_.event -eq 'runner-failed' }).Count -eq 0) 'variant: a plain throw with the browser gone is browser-exited'
    $result = Invoke-StubVariant -Stages @{ 'playing' = @{ Throw = 'boom'; HasExited = $false } }
    & $Assert ($result.error -ceq 'runner-failed' -and @(Read-Results).Count -eq 1 -and @((Read-Rows) | Where-Object { $_.event -eq 'runner-failed' }).Count -eq 1 -and $script:VariantExit -eq 1) 'variant: a plain throw with the browser alive is runner-failed, one result row and its event'

    # The limit row of the matrix.
    $result = Invoke-StubVariant -Episodes @('limit', 'limit', 'limit')
    & $Assert (@((Read-Rows) | Where-Object { $_.event -eq 'limit' }).Count -eq 3 -and $result.error -ceq 'limit' -and $result.resumed -eq $false) 'limit: three times gives three events and error=limit'
    $result = Invoke-StubVariant -Episodes @('limit', 'playing')
    & $Assert (@((Read-Rows) | Where-Object { $_.event -eq 'limit' }).Count -eq 1 -and $result.resumed -eq $true -and $null -eq $result.error) 'limit: limit then playing succeeds'

    # Runs.
    Reset-Stub -Stages @{ 'hold' = @{ Throw = 'variant-stop:browser-exited' } }
    $code = Invoke-Run | Select-Object -Last 1
    $results = @(Read-Results)
    & $Assert ($results.Count -eq 2 -and $results[0].error -ceq 'browser-exited' -and $results[1].variant -ceq 's8a' -and @($stub.Started).Count -eq 2 -and $code -eq 1) 'run: browser-exited gives one result row and the next variant runs'
    $start = @((Read-Rows) | Where-Object { $_.phase -eq 'start' })[0]
    & $Assert ($null -ne $start.keepAwakeResult -and $start.scriptSha256 -cmatch '^[0-9A-F]{64}$' -and $start.PSObject.Properties.Name -contains 'edgeVersion') 'run: the start row has keepAwakeResult, edgeVersion and scriptSha256'
    & $Assert (-not (Test-Path -LiteralPath $ProfileCopy)) 'run: the copy is removed at the end'

    Reset-Stub -Episodes @('limit', 'limit', 'limit')
    $code = Invoke-Run | Select-Object -Last 1
    $results = @(Read-Results)
    & $Assert ($results.Count -eq 2 -and $results[0].error -ceq 'limit' -and $results[1].variant -ceq 's8a' -and $results[1].resumed -eq $true -and @($stub.Started).Count -eq 2 -and $code -eq 1 -and (Test-OneEnd -ExitCode 1)) 'run: error=limit in the first variant, the second still starts'

    Reset-Stub -Episodes @('variant-stop:no-session')
    $code = Invoke-Run | Select-Object -Last 1
    & $Assert ($code -eq 3 -and @(Read-Results).Count -eq 1 -and @($stub.Started).Count -eq 1) 'run: no-session stops further variants with 3'

    Reset-Stub
    Set-Content -LiteralPath $LockPath -Value (@{ pid = $ForeignPid; variant = 's8a'; phase = 'open'; startedAt = [DateTimeOffset]::UtcNow.AddMinutes(5).ToString('o') } | ConvertTo-Json -Compress)
    $code = Invoke-Run | Select-Object -Last 1
    & $Assert ($code -eq 4 -and $stub.Copies -eq 0 -and @(Read-Results)[0].error -ceq 'lock-held' -and (Test-OneEnd -ExitCode 4)) 'run: a held lock gives 4, no copy and an end row'
    [IO.File]::Delete($LockPath)

    # Under the live run (MS_FOREGROUND_LOCK_OWNER names the pid in the lock) the measurement starts, and it leaves the lock file exactly as it was: it never writes or removes it.
    Reset-Stub
    $heldText = @{ pid = $ForeignPid; variant = 'live-run'; phase = 'run'; startedAt = [DateTimeOffset]::UtcNow.AddMinutes(5).ToString('o') } | ConvertTo-Json -Compress
    Set-Content -LiteralPath $LockPath -Value $heldText
    $envBefore = [Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER')
    Set-ForegroundLockEnvOwner -Value $ForeignPid
    try { $code = Invoke-Run | Select-Object -Last 1 } finally { Set-ForegroundLockEnvOwner -Value $envBefore }
    & $Assert ($code -eq 0 -and @($stub.Started).Count -eq 2 -and (Get-Content -LiteralPath $LockPath -Raw).Trim() -ceq $heldText) 'run: under the live run the measurement starts and leaves the lock file as it is'
    [IO.File]::Delete($LockPath)

    # A live foreign pid holds the lock when a variant opens (Enter-Foreground, not the start refusal of Invoke-Run): the variant stops before its browser starts, and the file is left as it is.
    Set-Content -LiteralPath $LockPath -Value $heldText
    $result = Invoke-StubVariant
    & $Assert ($result.error -ceq 'lock-held' -and @($stub.Started).Count -eq 0 -and $script:VariantExit -eq 4 -and (Get-Content -LiteralPath $LockPath -Raw).Trim() -ceq $heldText) 'variant: a live foreign pid in the lock stops the variant before its browser starts'
    [IO.File]::Delete($LockPath)

    # A live foreign pid takes the lock during the hold: Enter-Foreground of the restore stops the variant before it restores the window or reads the end of the hold (review of 6.12).
    Reset-Stub
    $stub.OnSleep = { if ($stub.InHold -and -not (Test-Path -LiteralPath $LockPath)) { Set-Content -LiteralPath $LockPath -Value $heldText } }
    Invoke-Variant -Variant 'product'
    $result = @(Read-Results)[0]
    & $Assert ($result.error -ceq 'lock-held' -and $script:VariantExit -eq 4 -and @($stub.Started).Count -eq 1 -and $stub.LockAt.ContainsKey('hold') -and -not $stub.LockAt.ContainsKey('end-of-hold') -and -not $stub.LockAt.ContainsKey('after-restore') -and (Get-Content -LiteralPath $LockPath -Raw).Trim() -ceq $heldText) 'variant: a live foreign pid that takes the lock during the hold stops the variant before the restore'
    [IO.File]::Delete($LockPath)

    Reset-Stub -InUse 1000
    $code = Invoke-Run | Select-Object -Last 1
    & $Assert ($code -eq 5 -and $stub.Copies -eq 0 -and @(Read-Results)[0].error -ceq 'source-profile-in-use' -and (Test-OneEnd -ExitCode 5)) 'run: a profile in use gives 5, no copy and an end row'

    Reset-Stub -PortBusy
    $code = Invoke-Run | Select-Object -Last 1
    & $Assert ($code -eq 6 -and $stub.Copies -eq 0 -and @(Read-Results)[0].error -ceq 'cdp-port-busy' -and (Test-OneEnd -ExitCode 6)) 'run: a busy port gives 6, no copy and an end row'

    foreach ($mode in 'throw', 'no-local-state') {
        Reset-Stub -CopyMode $mode
        $code = Invoke-Run | Select-Object -Last 1
        & $Assert ($code -eq 2 -and @(Read-Results).Count -eq 1 -and @(Read-Results)[0].error -ceq 'profile-copy-failed' -and @($stub.Started).Count -eq 0 -and (Test-OneEnd -ExitCode 2)) "run: a copy with $mode gives 2, the refused row and one end row"
    }

    & {
        function Remove-ProfileCopy { param([string]$Path) return $false }
        Reset-Stub
        $code = Invoke-Run | Select-Object -Last 1
        & $Assert ($code -eq 2 -and $stub.Copies -eq 0 -and @(Read-Results)[0].error -ceq 'profile-copy-failed' -and (Test-OneEnd -ExitCode 2)) 'run: an old copy that cannot go gives 2, no copy and an end row'
    }

    $SourceProfileWaitMinutes = 120
    Reset-Stub -InUse 3
    $code = Invoke-Run | Select-Object -Last 1
    & $Assert ($code -eq 0 -and $stub.Copies -eq 1) 'run: a browser that leaves within the wait does not end the run'
    $SourceProfileWaitMinutes = 0

    # A second run during the first: another thread owns the mutex, as another process would.
    & $Assert (-not (Test-RunInProgress)) 'run: no run in progress without the mutex'
    $ready =[System.Threading.ManualResetEventSlim]::new($false)
    $release = [System.Threading.ManualResetEventSlim]::new($false)
    $holder = Start-ThreadJob -ScriptBlock {
        param($Name, $Ready, $Release)
        $mutex = [System.Threading.Mutex]::new($false, $Name)
        [void]$mutex.WaitOne(0)
        $Ready.Set()
        [void]$Release.Wait(30000)
        $mutex.ReleaseMutex()
        $mutex.Dispose()
    } -ArgumentList $RunMutexName, $ready, $release
    try {
        [void]$ready.Wait(10000)
        Reset-Stub
        $code = Invoke-Run | Select-Object -Last 1
        $rows = @(Read-Rows)
        & $Assert ($code -eq 4 -and $rows.Count -eq 1 -and $rows[0].phase -ceq 'event' -and $rows[0].event -ceq 'already-running' -and $stub.Copies -eq 0) 'run: a second run writes one already-running event, no result or end row, and gives 4'
        & $Assert (Test-RunInProgress) 'run: a run in progress is seen through its mutex'
    }
    finally {
        $release.Set()
        [void](Wait-Job -Job $holder -Timeout 10)
        Remove-Job -Job $holder -Force
    }
    & $Assert (-not (Test-RunInProgress)) 'run: no run in progress after the mutex is gone'

    # A reader holding the file: the first sleep lets it go and the write goes through.
    Reset-Stub
    [IO.File]::WriteAllText($script:ResultsPath, '')
    $reader = [IO.File]::Open($script:ResultsPath, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::None)
    $stub.OnSleep = { $reader.Dispose() }
    Add-Row -Row @{ phase = 'retry' }
    $reader.Dispose()
    & $Assert ($stub.Sleeps -eq 1 -and @(Read-Rows)[0].phase -ceq 'retry') 'files: Add-Row retries while a reader holds the file'

}

function Invoke-StepSelfTest {
    # The real browser steps and Invoke-Install with only what they call replaced, resolved as in Invoke-StubbedSelfTest.
    param([scriptblock]$Assert, [string]$Temp)

    $RunnerDir = Join-Path $Temp 'runner'
    $RunnerCopy = Join-Path $RunnerDir 'pause-measure.ps1'
    $RunnerModule = Join-Path $RunnerDir 'MediaStation.Checks.psm1'
    $stub = @{}
    $script:StubNow = [DateTimeOffset]::new(2026, 1, 1, 0, 0, 0, [TimeSpan]::Zero)
    $script:ResultsPath = Join-Path $Temp 'steps.jsonl'
    $script:BrowserWindow = [IntPtr]::Zero

    function Get-Now { return $script:StubNow }
    function Start-Sleep {
        param([int]$Seconds = 0, [int]$Milliseconds = 0)
        $script:StubNow = $script:StubNow.AddMilliseconds(1000 * $Seconds + $Milliseconds)
    }
    function Invoke-Page {
        param([string]$Expression)
        $stub.Pages += @($Expression)
        $stub.Calls += @('page')
        if ($stub.PageThrows) { throw 'page gone' }
        return $stub.PageAnswer
    }
    function Read-Screen {
        # The scripted reads in order; the last one repeats.
        $stub.Calls += @('read')
        if ($stub.ReadThrows) { throw 'no answer' }
        $at = [math]::Min($stub.ReadCount, @($stub.Reads).Count - 1)
        $stub.ReadCount++
        if ($at -lt 0) { return $null }
        return @($stub.Reads)[$at]
    }
    function Save-Snapshot {
        param([string]$Variant, [string]$Stage, [string]$Screen, [object]$Code, [hashtable]$Seen)
        $stub.Snapshots += @($Stage)
    }
    function Set-BrowserWindowState { param([string]$WindowState) $stub.WindowStates += @($WindowState) }
    function Stop-ProfileProcesses { param([string]$ProfileDir) $stub.Calls += @('stop-profile') }
    function New-Read {
        param([string]$Screen = 'watch', [object]$Code = $null, [object]$Paused = $false, [object]$Time = 10)
        return [pscustomobject]@{
            Screen = $Screen; Code = $Code; Classified = [pscustomobject]@{ screen = $Screen; code = $Code }
            Facts = [pscustomobject]@{ visibility = 'visible'; hasVideo = $true; readyState = 4; paused = $Paused; currentTime = $Time }
        }
    }
    function Reset-Step {
        param([object[]]$Reads = @(), [object]$PageAnswer = 'paused', [bool]$PageThrows = $false, [bool]$ReadThrows = $false)
        $stub.Clear()
        $stub.Reads = $Reads; $stub.ReadCount = 0; $stub.PageAnswer = $PageAnswer; $stub.PageThrows = $PageThrows; $stub.ReadThrows = $ReadThrows
        $stub.Pages = @(); $stub.Calls = @(); $stub.Snapshots = @(); $stub.WindowStates = @(); $stub.Urls = @(); $stub.Plays = @(); $stub.Browse = $null
        [IO.File]::Delete($script:ResultsPath)
    }
    function Read-Rows { return @(Get-Content -LiteralPath $script:ResultsPath -ErrorAction SilentlyContinue | ForEach-Object { $_ | ConvertFrom-Json }) }
    function Get-Thrown {
        param([scriptblock]$Call)
        try { $null = & $Call; return $null }
        catch { return $_.Exception.Message }
    }

    # The pause method and the window method of each variant.
    Reset-Step -Reads @((New-Read -Paused $true))
    Suspend-Video -Variant 'product'
    & $Assert (@($stub.Pages).Count -eq 1 -and $stub.Pages[0] -ceq $VideoPauseExpression) 'suspend: product sends the video pause'
    Reset-Step -Reads @((New-Read -Paused $true))
    Suspend-Video -Variant 's8a'
    & $Assert (@($stub.Pages).Count -eq 1 -and $stub.Pages[0] -ceq $PlayerPauseExpression) 'suspend: s8a sends the player API pause'
    Reset-Step -Reads @((New-Read -Paused $false))
    & $Assert ((Get-Thrown { Suspend-Video -Variant 'product' }) -ceq 'variant-stop:pause-failed') 'suspend: a video that never reports paused is pause-failed'
    Reset-Step -PageAnswer 'no-player'
    & $Assert ((Get-Thrown { Suspend-Video -Variant 's8a' }) -ceq 'variant-stop:no-player') 'suspend: the answer of a page without a player stops the variant'

    Reset-Step
    Hide-BrowserWindow -Variant 'product'
    & $Assert (@($stub.WindowStates).Count -eq 0) 'hide: product does not use Browser.setWindowBounds'
    Hide-BrowserWindow -Variant 's8a'
    & $Assert (($stub.WindowStates -join ',') -ceq 'minimized') 'hide: s8a minimizes with Browser.setWindowBounds'

    # Wait-Playing on a scripted player.
    Reset-Step -Reads @((New-Read -Time 10), (New-Read -Time 11), (New-Read -Time 13))
    $outcome = Wait-Playing -Variant 'product'
    & $Assert ($outcome.Playing -eq $true -and $stub.ReadCount -eq 3) 'playing: a position moving 3 s is playing'
    Reset-Step -Reads @((New-Read -Paused $true -Time 10), (New-Read -Paused $true -Time 20), (New-Read -Paused $true -Time 30)) -PageAnswer 'play'
    $outcome = Wait-Playing -Variant 'product'
    & $Assert ($outcome.Playing -eq $false -and @($stub.Pages) -ccontains $VideoPlayExpression) 'playing: a paused video is not playing and gets a play call'
    & $Assert (@((Read-Rows) | Where-Object { $_.event -eq 'not-playing' }).Count -eq 1) 'playing: the timeout leaves a not-playing event'
    Reset-Step -Reads @((New-Read -Time 10))
    & $Assert ((Wait-Playing -Variant 'product').Playing -eq $false) 'playing: a stalled position is not playing'
    Reset-Step -Reads @((New-Read -Time 10), (New-Read -Screen 'limit' -Code 'limit'))
    $outcome = Wait-Playing -Variant 'product'
    & $Assert ($outcome.Playing -eq $false -and $outcome.Read.Screen -ceq 'limit' -and $stub.ReadCount -eq 2) 'playing: the limit screen ends the wait at once'

    # Open-Episode on scripted outcomes.
    & {
        function Open-Url { param([string]$Url) $stub.Urls += @($Url) }
        function Wait-BrowseSettled { return $stub.Browse }
        function Wait-Playing {
            param([string]$Variant)
            $next = @($stub.Plays)[0]
            $stub.Plays = @(@($stub.Plays) | Select-Object -Skip 1)
            return $next
        }
        function Reset-Episode {
            param([object]$Browse, [object[]]$Plays = @(), [object]$PageAnswer = $null)
            Reset-Step -PageAnswer $PageAnswer
            $stub.Browse = $Browse; $stub.Plays = $Plays
        }
        $browse = New-Read -Screen 'browse'
        $playing = [pscustomobject]@{ Playing = $true; Read = (New-Read) }
        $episodeUrl = "$NetflixBase/watch/$EpisodeId"

        Reset-Episode -Browse $browse -Plays @($playing)
        & $Assert ((Open-Episode -Variant 'product' -Seen @{}) -ceq 'playing' -and $stub.Urls[-1] -ceq $episodeUrl) 'episode: the S8 episode that plays is playing'
        Reset-Episode -Browse (New-Read -Screen 'limit' -Code 'limit')
        & $Assert ((Open-Episode -Variant 'product' -Seen @{}) -ceq 'limit' -and @($stub.Urls).Count -eq 1) 'episode: limit on /browse is limit and opens no episode'
        Reset-Episode -Browse $browse -Plays @([pscustomobject]@{ Playing = $false; Read = (New-Read -Screen 'limit' -Code 'limit') })
        & $Assert ((Open-Episode -Variant 'product' -Seen @{}) -ceq 'limit') 'episode: limit on /watch is limit'
        Reset-Episode -Browse (New-Read -Screen 'login' -Code 'no-session')
        & $Assert ((Get-Thrown { Open-Episode -Variant 'product' -Seen @{} }) -ceq 'variant-stop:no-session') 'episode: login on /browse is no-session'
        Reset-Episode -Browse $browse -Plays @([pscustomobject]@{ Playing = $false; Read = (New-Read -Screen 'login' -Code 'no-session') })
        & $Assert ((Get-Thrown { Open-Episode -Variant 'product' -Seen @{} }) -ceq 'variant-stop:no-session') 'episode: login on /watch is no-session'
        Reset-Episode -Browse $browse -Plays @([pscustomobject]@{ Playing = $false; Read = (New-Read -Screen 'error' -Code 'D7361-1254') }, $playing) -PageAnswer '/watch/99'
        $answer = Open-Episode -Variant 'product' -Seen @{}
        & $Assert ($answer -ceq 'playing' -and $stub.Urls[-1] -ceq "$NetflixBase/watch/99" -and @($stub.Pages) -ccontains $FirstWatchLinkExpression) 'episode: a failed episode falls back to the first title'
        & $Assert (@((Read-Rows) | Where-Object { $_.event -eq 'episode' -and $_.fallback -eq $true -and $_.path -ceq '/watch/99' }).Count -eq 1 -and @($stub.Snapshots) -ccontains 'open-episode') 'episode: the fallback leaves its event and the failed screen a snapshot'
        Reset-Episode -Browse $browse -Plays @([pscustomobject]@{ Playing = $false; Read = (New-Read -Screen 'error' -Code 'D7361-1254') })
        & $Assert ((Get-Thrown { Open-Episode -Variant 'product' -Seen @{} }) -ceq 'variant-stop:no-playback') 'episode: no title to fall back to is no-playback'
    }

    # Stop-VariantBrowser with a recording process.
    function New-StubProcess {
        param([bool]$CloseThrows = $false)
        $process = [pscustomobject]@{ HasExited = $false; CloseThrows = $CloseThrows }
        $process | Add-Member -MemberType ScriptMethod -Name Refresh -Value { }
        $process | Add-Member -MemberType ScriptMethod -Name CloseMainWindow -Value {
            $stub.Calls += @('close')
            if ($this.CloseThrows) { throw 'close failed' }
            return $true
        }
        $process | Add-Member -MemberType ScriptMethod -Name WaitForExit -Value { param($Milliseconds) return $true }
        return $process
    }
    Reset-Step -Reads @((New-Read -Screen 'browse'))
    $script:BrowserProcess = New-StubProcess
    Stop-VariantBrowser -Variant 'product'
    & $Assert (($stub.Calls -join ',') -ceq 'page,read,close,stop-profile' -and $stub.Pages[0] -clike "*$NetflixBase/browse*") 'stop: /browse comes before the close, the profile stop last'
    & $Assert (@((Read-Rows) | Where-Object { $_.event -eq 'browse-before-close' -and $_.screen -ceq 'browse' }).Count -eq 1) 'stop: the event browse-before-close names the screen'
    & $Assert ($null -eq $script:BrowserProcess) 'stop: the process is forgotten'

    Reset-Step -Reads @((New-Read -Screen 'browse'))
    $script:BrowserProcess = New-StubProcess -CloseThrows $true
    Stop-VariantBrowser -Variant 'product'
    & $Assert (($stub.Calls -join ',') -ceq 'page,read,close,stop-profile' -and @((Read-Rows) | Where-Object { $_.event -eq 'browser-stop-failed' }).Count -eq 1) 'stop: the profile stop runs even when the close throws'

    Reset-Step -ReadThrows $true
    $script:BrowserProcess = New-StubProcess
    Stop-VariantBrowser -Variant 'product'
    & $Assert (($stub.Calls -join ',') -ceq 'page,read,close,stop-profile' -and @((Read-Rows) | Where-Object { $_.event -eq 'browse-before-close-failed' }).Count -eq 1) 'stop: a failed read does not stop the close'

    Reset-Step -PageThrows $true
    $script:BrowserProcess = New-StubProcess
    Stop-VariantBrowser -Variant 'product'
    & $Assert (($stub.Calls -join ',') -ceq 'page,close,stop-profile' -and @((Read-Rows) | Where-Object { $_.event -eq 'browse-before-close-failed' }).Count -eq 1) 'stop: a failed /browse does not stop the close'

    # Write-Sample.
    Reset-Step -Reads @((New-Read -Paused $true -Time 42))
    $read = Write-Sample -Variant 's8a' -Stage 'hold' -HoldStart $script:StubNow.AddMinutes(-2) -Seen @{}
    $row = @(Read-Rows)[-1]
    & $Assert ($row.phase -ceq 'sample' -and $row.variant -ceq 's8a' -and $row.stage -ceq 'hold' -and $row.heldMinutes -eq 2 -and $row.videoPaused -eq $true -and $row.currentTime -eq 42 -and $row.screen -ceq 'watch' -and $null -eq $row.error) 'sample: the row has the facts of the read'
    & $Assert ($read.Screen -ceq 'watch' -and @($stub.Snapshots).Count -eq 0) 'sample: a healthy screen saves no snapshot'
    Reset-Step -Reads @((New-Read -Screen 'error' -Code 'D7361-1254'))
    $null = Write-Sample -Variant 'product' -Stage 'after-play' -Seen @{}
    & $Assert (@(Read-Rows)[-1].error -ceq 'D7361-1254' -and @($stub.Snapshots) -ccontains 'after-play') 'sample: an error screen gives its code and saves a snapshot'
    Reset-Step -Reads @($null)
    $read = Write-Sample -Variant 'product' -Stage 'hold' -Seen @{}
    & $Assert ($read.Code -ceq 'no-page-facts' -and $read.Screen -ceq 'other' -and @(Read-Rows)[-1].error -ceq 'no-page-facts') 'sample: a null read gives no-page-facts'

    # Invoke-Install with the task cmdlets replaced.
    & {
        function Test-RunInProgress { return [bool]$stub.RunInProgress }
        function Get-ScheduledTask {
            param([string]$TaskName)
            if ($null -eq $stub.TaskState) { return }
            return [pscustomobject]@{ State = $stub.TaskState; Actions = @([pscustomobject]@{ Execute = 'e'; Arguments = 'a' }) }
        }
        function Register-ScheduledTask {
            param([string]$TaskName, [object]$Action)
            $stub.Calls += @('register')
            $stub.RegisteredAction = $Action
            $stub.TaskState = 'Ready'
        }
        function Copy-Item {
            param([string]$LiteralPath, [string]$Destination)
            $stub.Calls += @('copy')
            $stub.Copies += @("$LiteralPath>$Destination")
        }
        function New-ScheduledTaskAction {
            param([string]$Execute, [string]$Argument, [string]$WorkingDirectory)
            return [pscustomobject]@{ Argument = $Argument; WorkingDirectory = $WorkingDirectory }
        }
        function New-ScheduledTaskTrigger { return [pscustomobject]@{ StartBoundary = 'soon' } }
        function New-ScheduledTaskPrincipal { return 'principal' }
        function New-ScheduledTaskSettingsSet { return 'settings' }
        function Get-Command { return [pscustomobject]@{ Source = 'pwsh.exe' } }

        Reset-Step
        $stub.TaskState = 'Running'
        $code = Invoke-Install | Select-Object -Last 1
        & $Assert ($code -eq 7 -and @($stub.Calls).Count -eq 0) 'install: a running task gives 7, no copy and no register'
        Reset-Step
        $stub.TaskState = 'Ready'
        $stub.RunInProgress = $true
        $code = Invoke-Install | Select-Object -Last 1
        & $Assert ($code -eq 7 -and @($stub.Calls).Count -eq 0) 'install: a run in progress gives 7, no copy and no register'
        Reset-Step
        $stub.TaskState = 'Ready'
        $code = Invoke-Install | Select-Object -Last 1
        & $Assert ($code -eq 0 -and ($stub.Calls -join ',') -ceq 'copy,copy,register') 'install: a ready task copies first, then registers'
        & $Assert (@($stub.Copies)[0] -ceq "$PSCommandPath>$RunnerCopy") 'install: this file goes to the runner copy'
        & $Assert (@($stub.Copies)[1] -ceq "$(Join-Path $PSScriptRoot 'MediaStation.Checks.psm1')>$RunnerModule") 'install: the shared module goes next to the runner copy'
        & $Assert ($stub.RegisteredAction.Argument.Contains("-File `"$RunnerCopy`"") -and $stub.RegisteredAction.WorkingDirectory -ceq $RunnerDir) 'install: the registered action runs the copy'
        Reset-Step
        $code = Invoke-Install | Select-Object -Last 1
        & $Assert ($code -eq 0 -and ($stub.Calls -join ',') -ceq 'copy,copy,register') 'install: no task yet copies and registers'
    }
}

function Invoke-SelfTest {
    $script:failed = 0
    $assert = {
        param([bool]$Condition, [string]$Name)
        if ($Condition) { Write-Host "ok   $Name" } else { Write-Host "FAIL $Name"; $script:failed++ }
    }
    $screenOf = { param([hashtable]$Facts) Get-ScreenFromFacts -Facts ([pscustomobject]$Facts) }
    $o = [char]0x00F3
    $a = [char]0x0105
    $z = [char]0x017C

    # Screen recognition.
    $case = & $screenOf @{ path = '/login'; hasProfileGate = $false; errorText = ''; limitText = '' }
    & $assert ($case.screen -eq 'login' -and $case.code -eq 'no-session') 'screen: /login is login with no-session'
    $case = & $screenOf @{ path = '/'; hasLoginForm = $true; errorText = ''; limitText = '' }
    & $assert ($case.screen -eq 'login') 'screen: a login form on the landing page is login'
    $case = & $screenOf @{ path = '/login'; errorText = 'Incorrect password'; limitText = 'Incorrect password' }
    & $assert ($case.screen -eq 'login') 'screen: a form error on /login stays login'
    $case = & $screenOf @{ path = '/browse'; hasProfileGate = $false; errorText = ''; limitText = '' }
    & $assert ($case.screen -eq 'browse' -and $null -eq $case.code) 'screen: /browse'
    $case = & $screenOf @{ path = '/browse'; hasProfileGate = $true; errorText = ''; limitText = '' }
    & $assert ($case.screen -eq 'profiles') 'screen: the gate on /browse is profiles'
    $case = & $screenOf @{ path = '/profiles'; hasProfileGate = $true; errorText = ''; limitText = '' }
    & $assert ($case.screen -eq 'profiles') 'screen: the gate outside /browse is profiles'
    $case = & $screenOf @{ path = '/watch/81771640'; hasProfileGate = $false; errorText = ''; limitText = '' }
    & $assert ($case.screen -eq 'watch' -and $null -eq $case.code) 'screen: /watch'
    $case = & $screenOf @{ path = '/watch/81771640'; errorText = 'Pardon the interruption. Error Code D7361-1254-C026251E'; limitText = 'Pardon the interruption. Error Code D7361-1254-C026251E' }
    & $assert ($case.screen -eq 'error' -and $case.code -eq 'D7361-1254') 'screen: D7361 on /watch is error with its code'
    $case = & $screenOf @{ path = '/browse'; errorText = 'Something went wrong. UI-800-3'; limitText = 'Something went wrong. UI-800-3' }
    & $assert ($case.code -eq 'UI-800') 'screen: code UI-800'
    $case = & $screenOf @{ path = '/watch/1'; errorText = 'Something went wrong'; limitText = 'Something went wrong' }
    & $assert ($case.screen -eq 'error' -and $case.code -eq 'page-error') 'screen: an error without a code is page-error'
    $case = & $screenOf @{ path = '/watch/1'; errorText = 'Too many people are using your account right now.'; limitText = 'Too many people are using your account right now.' }
    & $assert ($case.screen -eq 'limit' -and $case.code -eq 'limit') 'screen: English screen limit'
    $case = & $screenOf @{ path = '/watch/1'; errorText = ''; limitText = "Zbyt wiele os$($o)b korzysta teraz z Twojego konta." }
    & $assert ($case.screen -eq 'limit') 'screen: Polish screen limit text'
    $case = & $screenOf @{ path = '/watch/1'; errorText = ''; limitText = "Konto jest u$($z)ywane na zbyt wielu urz$($a)dzeniach." }
    & $assert ($case.screen -eq 'limit') 'screen: an inflected Polish limit text'
    $case = & $screenOf @{ path = '/watch/1'; errorText = ''; limitText = "Zbyt du$($z)o ekran$($o)w jest w u$($z)yciu." }
    & $assert ($case.screen -eq 'limit') 'screen: Polish limit text with zbyt duzo'
    $case = & $screenOf @{ path = '/watch/1'; hasProfileGate = $true; errorText = ''; limitText = '' }
    & $assert ($case.screen -eq 'profiles') 'screen: a gate on /watch is profiles, not a healthy watch'
    $case = & $screenOf @{ path = '/YourAccount'; errorText = ''; limitText = '' }
    & $assert ($case.screen -eq 'other' -and $null -ne $case.code) 'screen: anything else is other with a code'

    # Browser flags.
    $product = Get-BrowserArguments -Variant 'product' -ProfileDir 'C:\p' -Port 9340
    $s8a = Get-BrowserArguments -Variant 's8a' -ProfileDir 'C:\p' -Port 9340
    $expectedProduct = '--user-data-dir=C:\p|--remote-debugging-port=9340|--no-first-run|--no-default-browser-check|--autoplay-policy=no-user-gesture-required|--kiosk|--mute-audio|about:blank'
    & $assert (($product -join '|') -ceq $expectedProduct) 'flags: product is AD-1 plus --mute-audio'
    & $assert (($s8a -join '|') -ceq $expectedProduct.Replace('--kiosk|', '')) 'flags: s8a is product without --kiosk'
    & $assert ((ConvertTo-VariantList -Value @('product,s8a')).Count -eq 2) 'variants: a comma-separated string is split'
    $rejected = $false
    try { $null = ConvertTo-VariantList -Value @('hide') } catch { $rejected = $true }
    & $assert $rejected 'variants: an unknown one is rejected'

    # Result and sample rows.
    $row = New-ResultRow -Variant 'product' -Time '2026-10-30T00:00:00Z' -HeldMinutes 240 -VideoPaused $true -CurrentTimeBefore 482.5 -CurrentTimeAfter 482.5 -Resumed $true -Screen 'watch' -ErrorCode $null
    & $assert ((@($row.Keys) -join ',') -ceq ($ResultKeys -join ',')) 'result: the row has exactly the agreed fields'
    $parsed = ($row | ConvertTo-Json -Compress) | ConvertFrom-Json
    & $assert ($parsed.phase -ceq 'result' -and $parsed.resumed -eq $true -and $null -eq $parsed.error) 'result: the row survives JSON'
    $facts = [pscustomobject]@{ path = '/login'; errorText = 'kto@example.com'; limitText = 'kto@example.com'; visibility = 'hidden'; paused = $true; currentTime = 1.5; readyState = 4 }
    $sample = (New-SampleRow -Variant 's8a' -Stage 'hold' -Time 't' -HeldMinutes 15 -Facts $facts -Classified ([pscustomobject]@{ screen = 'login'; code = 'no-session' })) | ConvertTo-Json -Compress
    & $assert ($sample -notmatch '@' -and $sample -match '"screen":"login"') 'sample: page text stays out of the row'

    # Exit codes and stop codes.
    & $assert ($FatalExitCodes['no-session'] -eq 3 -and $FatalExitCodes['lock-held'] -eq 4 -and $FatalExitCodes['source-profile-in-use'] -eq 5) 'exit codes: 3, 4 and 5 as agreed'
    & $assert (-not $FatalExitCodes.ContainsKey('limit') -and -not $FatalExitCodes.ContainsKey('browser-exited')) 'exit codes: limit and browser-exited go on to the next variant'
    & $assert ((Get-VariantStopCode -Message 'variant-stop:browser-exited') -ceq 'browser-exited') 'stop code: read from the message'
    & $assert ($null -eq (Get-VariantStopCode -Message 'other failure')) 'stop code: anything else has none'

    # Profile in use.
    $source = 'C:\Users\U\AppData\Local\MediaStation\profiles\netflix'
    & $assert (Test-CommandLineUsesProfile -CommandLine "msedge.exe --user-data-dir=$source --kiosk" -ProfileDir $source) 'profile in use: plain argument'
    & $assert (Test-CommandLineUsesProfile -CommandLine "msedge.exe `"--user-data-dir=$source`" --type=renderer" -ProfileDir $source) 'profile in use: quoted argument'
    & $assert (Test-CommandLineUsesProfile -CommandLine "msedge.exe --user-data-dir=`"$($source.ToUpperInvariant())\`"" -ProfileDir $source) 'profile in use: another case and a trailing slash'
    & $assert (-not (Test-CommandLineUsesProfile -CommandLine "msedge.exe --user-data-dir=$source\child" -ProfileDir $source)) 'profile in use: a subdirectory is not the profile'
    & $assert (-not (Test-CommandLineUsesProfile -CommandLine "msedge.exe --user-data-dir=$source-copy" -ProfileDir $source)) 'profile in use: a longer name is not the profile'
    & $assert (-not (Test-CommandLineUsesProfile -CommandLine '' -ProfileDir $source)) 'profile in use: an empty line'

    # Loopback, port, task arguments.
    & $assert (Test-LoopbackUrl -Url 'ws://127.0.0.1:9340/devtools/page/x') 'cdp: 127.0.0.1 is allowed'
    & $assert (-not (Test-LoopbackUrl -Url 'ws://192.168.1.2:9340/devtools/page/x')) 'cdp: any other address is refused'
    $taskArguments = Get-TaskArguments -ScriptPath 'C:\d\runner\pause-measure.ps1' -VariantList @('product', 's8a') -Hold 240 -Play 30 -Sample 15 -Label 'full'
    & $assert ($taskArguments -ceq '-NoProfile -WindowStyle Hidden -File "C:\d\runner\pause-measure.ps1" -Action Run -Variants product,s8a -HoldMinutes 240 -PlaySeconds 30 -SampleMinutes 15 -RunLabel full') 'task: the action line'
    & $assert ((Test-PathUnder -Path 'C:\a\b\c.ps1' -Root 'C:\a\B\') -and -not (Test-PathUnder -Path 'C:\a\bc\d.ps1' -Root 'C:\a\b')) 'task: Test-PathUnder compares whole directory names'
    $spec = Get-TaskSpec -VariantList @('product', 's8a') -Hold 240 -Play 30 -Sample 15 -Label 'full'
    & $assert ($spec.ScriptPath -ceq $RunnerCopy -and (Test-PathUnder -Path $spec.ScriptPath -Root $DataRoot)) 'task: the script is the runner copy under the data root'
    & $assert ($spec.WorkingDirectory -ceq $RunnerDir) 'task: the working directory is the runner directory'
    & $assert ($spec.Arguments.Contains("-File `"$RunnerCopy`"")) 'task: the action line runs the copy'
    $checkout = Find-CheckoutRoot -From $PSScriptRoot
    if ($null -ne $checkout) {
        & $assert (Test-PathUnder -Path $PSCommandPath -Root $checkout) 'task: the checkout root contains this script'
        & $assert (-not (Test-PathUnder -Path $spec.ScriptPath -Root $checkout) -and -not (Test-PathUnder -Path $spec.WorkingDirectory -Root $checkout)) 'task: script and working directory are outside the checkout'
    }
    & $assert ($spec.ExecutionTimeLimit.TotalHours -eq 14 -and $spec.LogonType -ceq 'Interactive' -and $spec.RunLevel -ceq 'Limited') 'task: 14 h limit, Interactive, Limited'
    & $assert ((Get-InstallExitCode -TaskState 'Running') -eq 7 -and (Get-InstallExitCode -TaskState 'Ready') -eq 0 -and (Get-InstallExitCode -TaskState $null) -eq 0) 'task: only a running task refuses with 7'
    & $assert ($RunMutexName -ceq 'Global\MediaStation-PauseMeasure') 'run: the mutex name'

    # CDP replies.
    $noResult = $null
    try { $null = Get-CdpResult -Reply $null -Method 'm' } catch { $noResult = $_.Exception.Message }
    & $assert ($noResult -ceq 'CDP reply without result') 'cdp: a null reply throws'
    $noResult = $null
    try { $null = Get-CdpResult -Reply ([pscustomobject]@{ id = 1 }) -Method 'm' } catch { $noResult = $_.Exception.Message }
    & $assert ($noResult -ceq 'CDP reply without result') 'cdp: a reply without result throws'
    $noResult = $null
    try { $null = Get-CdpResult -Reply ([pscustomobject]@{ id = 1; error = [pscustomobject]@{ message = 'nope' } }) -Method 'm' } catch { $noResult = $_.Exception.Message }
    & $assert ($noResult -ceq 'CDP m failed: nope') 'cdp: an error reply throws its message'
    & $assert ($null -ne (Get-CdpResult -Reply ('{"id":1,"result":{}}' | ConvertFrom-Json) -Method 'm')) 'cdp: an empty result is a result'

    # The page expression itself, under node with stubbed location and document, classified like a live page.
    $nodeHarness = @'
var c = JSON.parse(process.env.PM_CASE);
globalThis.location = { pathname: c.path };
globalThis.document = {
  visibilityState: 'visible',
  body: { innerText: c.body || '' },
  querySelector: function (s) { return s === 'video' && c.video ? { paused: false, currentTime: 1, readyState: 4 } : null; },
  querySelectorAll: function () { return []; }
};
var text = (0, eval)(process.env.PM_EXPR);
process.stdout.write(text.replace(/[\u0080-\uffff]/g, function (m) { return '\\u' + ('0000' + m.charCodeAt(0).toString(16)).slice(-4); }));
'@
    $classifyPage = {
        param([hashtable]$PageCase)
        $env:PM_CASE = $PageCase | ConvertTo-Json -Compress
        $env:PM_EXPR = $PageFactsExpression
        $env:PM_SCRIPT = $nodeHarness
        try { return Get-ScreenFromFacts -Facts ((& node -e 'eval(process.env.PM_SCRIPT)' | Out-String) | ConvertFrom-Json) }
        finally { foreach ($name in 'PM_CASE', 'PM_EXPR', 'PM_SCRIPT') { Remove-Item -LiteralPath "Env:$name" } }
    }
    $hasNode = $null -ne (Get-Command node -ErrorAction SilentlyContinue)
    & $assert $hasNode 'page: node is available'
    if ($hasNode) {
        & $assert ((& $classifyPage @{ path = '/pl/watch/1'; video = $true }).screen -ceq 'watch') 'page: /pl/watch/1 is watch'
        & $assert ((& $classifyPage @{ path = '/pl-pl/browse' }).screen -ceq 'browse') 'page: /pl-pl/browse is browse'
        & $assert ((& $classifyPage @{ path = '/watch/1'; body = "Zbyt wiele os$($o)b korzysta teraz z Twojego konta." }).screen -ceq 'limit') 'page: limit text in the body of /watch without a video is limit'
    }

    $listener = New-Object System.Net.Sockets.TcpListener ([System.Net.IPAddress]::Loopback, 0)
    $listener.Start()
    $busyPort = ([System.Net.IPEndPoint]$listener.LocalEndpoint).Port
    & $assert (-not (Test-PortFree -Port $busyPort)) 'port: a listener makes it busy'
    $listener.Stop()
    & $assert (Test-PortFree -Port $busyPort) 'port: free after the listener stops'

    # The lock, on real files and processes.
    $temp = Join-Path ([IO.Path]::GetTempPath()) ('pause-measure-selftest-' + [Guid]::NewGuid().ToString('N'))
    [void](New-Item -ItemType Directory -Path $temp)
    $foreign = $null
    try {
        $lock = Join-Path $temp 'foreground.lock'
        & $assert ((Get-ForegroundLockState -Path $lock -OwnerPid $PID) -eq 'free') 'lock: free without a file'
        # This script never writes the lock (ticket 6.12): the test writes the files it reads.
        Set-Content -LiteralPath $lock -Value (@{ pid = $PID; variant = 'live-run'; phase = 'run'; startedAt = [DateTimeOffset]::UtcNow.ToString('o') } | ConvertTo-Json -Compress)
        & $assert ((Get-ForegroundLockState -Path $lock -OwnerPid $PID) -eq 'own') 'lock: own'
        Remove-Item -LiteralPath $lock -Force

        $finished = New-Object System.Diagnostics.ProcessStartInfo 'cmd.exe', '/c exit'
        $finished.CreateNoWindow = $true
        $finished.UseShellExecute = $false
        $done = [System.Diagnostics.Process]::Start($finished)
        $done.WaitForExit()
        $deadPid = $done.Id
        Set-Content -LiteralPath $lock -Value (@{ pid = $deadPid; variant = 's8a'; phase = 'open'; startedAt = [DateTimeOffset]::UtcNow.ToString('o') } | ConvertTo-Json -Compress)
        & $assert ((Get-ForegroundLockState -Path $lock -OwnerPid $PID) -eq 'dead') 'lock: a dead pid is dead'

        $sleeper = New-Object System.Diagnostics.ProcessStartInfo 'cmd.exe', '/c ping -n 600 127.0.0.1 >NUL'
        $sleeper.CreateNoWindow = $true
        $sleeper.UseShellExecute = $false
        $foreign = [System.Diagnostics.Process]::Start($sleeper)
        Start-Sleep -Milliseconds 200
        $held = @{ pid = $foreign.Id; variant = 's8a'; phase = 'open'; startedAt = [DateTimeOffset]::UtcNow.ToString('o') } | ConvertTo-Json -Compress
        Set-Content -LiteralPath $lock -Value $held
        & $assert ((Get-ForegroundLockState -Path $lock -OwnerPid $PID) -eq 'held') 'lock: a live foreign pid is held'
        # The pid of the live-run script in MS_FOREGROUND_LOCK_OWNER makes the lock its own: a measurement under the live run is not held up by it.
        $envBefore = [Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER')
        Set-ForegroundLockEnvOwner -Value $null
        try {
            $notUnderRun = Get-ForegroundLockState -Path $lock -OwnerPid $PID
            Set-ForegroundLockEnvOwner -Value $foreign.Id
            $underRun = Get-ForegroundLockState -Path $lock -OwnerPid $PID
        }
        finally { Set-ForegroundLockEnvOwner -Value $envBefore }
        & $assert ($underRun -eq 'own' -and $notUnderRun -eq 'held') 'lock: the pid in MS_FOREGROUND_LOCK_OWNER makes the lock own, and only while it is set'
        Set-Content -LiteralPath $lock -Value (@{ pid = $foreign.Id; variant = 's8a'; phase = 'open'; startedAt = [DateTimeOffset]::UtcNow.AddHours(-1).ToString('o') } | ConvertTo-Json -Compress)
        & $assert ((Get-ForegroundLockState -Path $lock -OwnerPid $PID) -eq 'dead') 'lock: a pid reused after the lock was written is dead'

        Set-Content -LiteralPath $lock -Value ''
        & $assert ((Get-ForegroundLockState -Path $lock -OwnerPid $PID) -eq 'held') 'lock: an empty new file is a writer at work'
        (Get-Item -LiteralPath $lock).LastWriteTimeUtc = [DateTime]::UtcNow.AddMinutes(-1)
        & $assert ((Get-ForegroundLockState -Path $lock -OwnerPid $PID) -eq 'dead') 'lock: an old empty file is dead'

        # The profile copy.
        $tree = Join-Path $temp 'source'
        foreach ($dir in @('Default\Network', 'Default\Cache\Cache_Data', 'Default\Code Cache\js', 'GrShaderCache', 'WidevineCdm')) { [void](New-Item -ItemType Directory -Path (Join-Path $tree $dir) -Force) }
        foreach ($file in @('Local State', 'lockfile', 'Default\Network\Cookies', 'Default\Cache\Cache_Data\x', 'Default\Code Cache\js\y', 'GrShaderCache\z', 'WidevineCdm\w')) { Set-Content -LiteralPath (Join-Path $tree $file) -Value 'x' }
        $copy = Join-Path $temp 'copy'
        Copy-ProfileTree -Source $tree -Destination $copy
        & $assert ((Test-Path -LiteralPath (Join-Path $copy 'Local State')) -and (Test-Path -LiteralPath (Join-Path $copy 'Default\Network\Cookies')) -and (Test-Path -LiteralPath (Join-Path $copy 'WidevineCdm\w'))) 'copy: Local State, cookies and the CDM come along'
        & $assert (-not (Test-Path -LiteralPath (Join-Path $copy 'Default\Cache')) -and -not (Test-Path -LiteralPath (Join-Path $copy 'Default\Code Cache')) -and -not (Test-Path -LiteralPath (Join-Path $copy 'GrShaderCache')) -and -not (Test-Path -LiteralPath (Join-Path $copy 'lockfile'))) 'copy: cache directories and the lock file stay behind'
        & $assert (Remove-ProfileCopy -Path $copy) 'copy: removed'

        # The variant and run lifecycle with the browser steps stubbed.
        $stubRoot = Join-Path $temp 'stubbed'
        [void](New-Item -ItemType Directory -Path $stubRoot)
        Invoke-StubbedSelfTest -Assert $assert -Temp $stubRoot -ForeignPid $foreign.Id

        # The real browser steps and Invoke-Install.
        $stepRoot = Join-Path $temp 'steps'
        [void](New-Item -ItemType Directory -Path $stepRoot)
        Invoke-StepSelfTest -Assert $assert -Temp $stepRoot
    }
    catch {
        # A case that throws still has to end in a VERDICT line.
        & $assert $false "self-test stopped: $($_.Exception.Message)"
    }
    finally {
        if ($null -ne $foreign -and -not $foreign.HasExited) { $foreign.Kill($true) }
        Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue
    }

    # The source itself. The forbidden words are assembled here, so this check does not find itself.
    $bytes = [IO.File]::ReadAllBytes($PSCommandPath)
    & $assert (@($bytes | Where-Object { $_ -gt 127 }).Count -eq 0) 'source: ASCII only'
    $text = [Text.Encoding]::ASCII.GetString($bytes)
    & $assert (-not $text.Contains('SW_' + 'HIDE')) 'source: the forbidden window command is absent'
    & $assert (-not $text.Contains('Runtime.' + 'enable')) 'source: the forbidden CDP method is absent'
    $calls = [regex]::Matches($text, '::ShowWindow\(([^)]*)\)')
    & $assert ($calls.Count -eq 2 -and @($calls | Where-Object { $_.Groups[1].Value -notmatch '\$SW_(SHOWMINNOACTIVE|RESTORE)$' }).Count -eq 0) 'source: ShowWindow only minimizes without activation or restores'
    & $assert ($SW_SHOWMINNOACTIVE -eq 7 -and $SW_RESTORE -eq 9 -and $ES_KEEP_AWAKE -eq 0x80000003u) 'source: the native constants'

    Write-Host $(if ($script:failed -eq 0) { 'VERDICT PASS' } else { "VERDICT FAIL ($($script:failed))" })
    return [int]($script:failed -ne 0)
}

# --- Entry point. ---

if ($SelfTest) {
    $selfTestExit = Invoke-SelfTest | Select-Object -Last 1
    exit $selfTestExit
}
if ($Action -eq 'Install') {
    $installExit = Invoke-Install | Select-Object -Last 1
    exit $installExit
}
if ($Action -eq 'Run') {
    try {
        $runExit = Invoke-Run | Select-Object -Last 1
        exit $runExit
    }
    catch {
        if ($script:ResultsPath) { Add-Row -Row ([ordered]@{ phase = 'end'; time = (Get-UtcNow); exitCode = 2; message = [string]$_.Exception.Message }) }
        Write-Host "VERDICT could not run: $($_.Exception.Message)"
        exit 2
    }
}
Write-Host 'Use -Action Run, -Action Install or -SelfTest. See Get-Help for the parameters.'
exit 2
