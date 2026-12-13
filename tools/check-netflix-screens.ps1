<#
.SYNOPSIS
    Story 7.8 check (AD-6, AD-7): the Netflix driver recognizes the screens of the real page and the host logs `pageScreen`,
    live on this machine, on a copy of the Netflix profile.

.DESCRIPTION
    Windows PowerShell, no elevation. The published app is copied to %TEMP% and runs a throwaway web tile `netflix-screens-check`
    (service netflix, Edge, cdpPort 9239) with its own profile `profiles\netflix-screens-check`, a robocopy of `profiles\netflix`
    without caches. The copy and the install copy are deleted and the real `apps.json` is put back in `finally`. The harness
    stays off. While `foreground.lock` of the pause measurement names a live process the script waits.

    The check is strictly separate from the product: CDP connections with `Runtime.evaluate` only, never `Runtime.enable`, and one
    `Network.clearBrowserCookies` on the copy. Navigation is `location.assign` and clicks of this probe; the product navigates
    only in the reload of step 7. /watch goes only to the title of a `progress-card`, because a new title would enter the account's history.
    Titles, profile names, ids and addresses do not reach `measurements.jsonl`: only the screen name and `root` do.

      1. Start: OK on the tile, first `pageHello`, then `profiles`, root true. No gate: the step is not applicable.
         A login form or the limit screen at the start ends the run with code 2.
      2. The probe's clicks on the gate: `browse`, root true. The time of the first `pageScreen` after `pageHello` is recorded.
      3. Click a `progress-card`, or the first card without one: `modal`, root false. Click the close button: `browse`. The same
         card again: `modal`, then `history.back()`: `browse`. These changes stay inside one document.
      4. /title/<jbv>: `title`, root false. Closed the way the driver's Back closes it for `title` (DW-229, ticket 13.12): the selector
         is the `const CLOSE` of web\page\drivers\netflix\driver.ts (the same one steps 3 and 6 click). When the page has that element: click it,
         `modal` during its exit animation, then `browse`. When it has none (today's /title/<jbv> has no close button): `location.assign('/browse')`,
         and only `browse`, root true, in the new document. The route (`click` or `navigate`) goes to `measurements.jsonl` as stage
         `title-close-route`. A driver.ts without exactly one `const CLOSE = '...'` line is not applicable (exit code 2), before the start.
      5. /search?q=a: `search`, root false. Click `nav-home`: `browse`. Inside that document the search icon and a typed value:
         `search`, then `nav-home`: `browse`.
      6. Only with a `progress-card`: /watch/<jbv>: `watch`, root false, `visibilityState` and the `video` element are recorded,
         after 3 s /browse. Then inside one document the card, the modal's play button: `watch`, `history.back()`: `modal`, in
         some runs after `browse` for a moment, and its close button: `browse`. Without the card: not applicable, and no title starts.
      7. /watch/1: `error`, root true, and the driver's reload of that address gives `error` once more in a new document (story 7.18). Back to /browse.
         /definitely-not-a-page: `error`, root true. Back to /browse.
      8. `Network.clearBrowserCookies` on this copy, /browse: `error`, root true, about 10 s after `pageHello`, on the login page.
      9. Home: foreground>background. The full sequence of name and root goes to `measurements.jsonl`. It must equal the expected
         entries exactly, with two tolerances: `watch`, root false, directly next to each `error` of /watch/1, and the optional
         `browse` of step `watch-history-back`, which may be missing but not replaced by anything else. No document logs
         the same screen twice in a row (a new document starts over, so `pageHello` separates), `pageMessageRejected` 0,
         `webdriver` false, no warn or error in the log except `appIconMissing`. `limit` is not applicable, because it cannot
         be triggered without supervision; the whole-epic acceptance checks it. A real `limit` during any wait ends the run
         with code 2, recorded in `measurements.jsonl`. No `pageHello` or `cdpConnected` is a failure, code 1.

    Evidence goes to `logs\netflix-screens-evidence-<ts>\measurements.jsonl`. No jbv reaches it.
    Exit code: 0 = PASS, 1 = FAIL, 2 = not applicable, with the reason.

    Steps (AD-22): the steps of the check are the nine numbered steps above and `cleanup` (the close of the app, the deletion of the profile copy and of the install copy,
    and the real `apps.json` put back, in `finally`). A run prints one `STEP <id> <result> [<reason>]` line for each of them (`Write-RunSteps`, in the order of $Steps,
    after the summary record and before the `Evidence:` and `VERDICT` lines; also before each `VERDICT not applicable` of a run that stops before it starts). A step is FAIL
    when a problem came up while it ran, and PASS when it ran with no problem. Step 1 without a gate and step 6 without a progress-card are NOT-APPLICABLE with the reason `no-content` (the account gives no gate or no title; tickets 6.22 and 6.23, AD-22: `no-profile` is only a missing profiles\netflix).
    A run that ends in an exception is FAIL in the step it was in, and so are the steps after it, because they have no reason. A run that ends with code 2 inside a step takes the result
    of the step it was in from `Get-StopReason` of the module for the text of the stop (ticket 6.3): COULD-NOT-RUN with the reason `limit`, `no-session` or `no-build`, FAIL for a text of the product
    (no cards, the profile gate) or a text with no row. The steps after it have the result that goes with the reason of that text, or are FAIL when it has none (`Write-UnfinishedSteps` of the module);
    a problem that came up in that step before the stop keeps it FAIL. A run that stops before it starts is COULD-NOT-RUN in each step, with the reason `lock` (the foreground lock),
    `no-profile` or `busy` (the profile, the app or the port is in use), and FAIL when it has no reason. `cleanup` has its own result in every run that reaches the `finally`.
    tools/coverage-map.json has an item for each step.

.PARAMETER SelfTest
    Runs the pure parts on stubs and exits (0 = every case as expected, 1 = a case failed), before the preflight: no app, no Edge, no Netflix,
    no config. Cases: the close selector read from the real driver.ts and from texts with no line or two lines (and a wrong line in a copy,
    which must be caught), the expected sequence of step 4 for both routes and their swap, and the title close expression under node on a stub
    of `document` (without node: an `info` line), and the results and reasons of Get-StopReason and the STEP lines of Write-RunSteps on artificial facts. The first live run of step 4 waits
    for the whole-epic acceptance (ticket 13.12). It prints one `CASE PASS <case>` or `CASE FAIL <case>` line for each case.

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-screens.ps1
#>
param(
    [string]$MediaStation = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [ValidateRange(10, 120)][int]$HelloSeconds = 45,
    [ValidateRange(10, 300)][int]$CardsSeconds = 60,
    [ValidateRange(15, 120)][int]$ScreenSeconds = 30,
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240,
    [string]$EvidenceDir = '',
    [switch]$SelfTest,
    [switch]$Manual
)

$ErrorActionPreference = 'Stop'

# Started from PowerShell 7, Windows PowerShell inherits a PSModulePath without its own modules (NetTCPIP).
$env:PSModulePath = (@([Environment]::GetEnvironmentVariable('PSModulePath', 'Machine'), [Environment]::GetEnvironmentVariable('PSModulePath', 'User')) | Where-Object { $_ }) -join ';'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking

$Steps = @('1', '2', '3', '4', '5', '6', '7', '8', '9', 'cleanup')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }

$AppId = 'netflix-screens-check'
$Service = 'netflix'
$Browser = 'edge'
$CdpPort = 9239
$GateClicks = 8
$GateClickSeconds = 8
$repoRoot = Split-Path -Parent $PSScriptRoot

# tools/pause-measure.ps1: the same caches stay out of a profile copy.
$ExcludedProfileDirs = @('Cache', 'Code Cache', 'GPUCache', 'CacheStorage', 'DawnCache', 'DawnGraphiteCache', 'DawnWebGPUCache', 'GraphiteDawnCache', 'ShaderCache', 'GrShaderCache', 'GPUPersistentCache', 'component_crx_cache', 'extensions_crx_cache')

if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
}

if (-not ('NetflixScreens.Native' -as [type])) {
    Add-Type -Namespace NetflixScreens -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
[DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
'@
}

$native = [NetflixScreens.Native]
$SW_RESTORE = 9
$problems = New-Object System.Collections.Generic.List[string]
$notApplicableSteps = New-Object System.Collections.Generic.List[string]
# The facts of the run that Write-RunSteps reads: the STEP lines printed, the result of each step that has one (NOT-APPLICABLE:no-content of a step 1 without a gate, a step 6 without a card, and `cleanup`),
# the steps that had a problem or ended, and the open part with the place of its first problem.
$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
$stepResults = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
$stepsFailed = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
$stepsDone = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
$script:stepOpen = ''
$script:partAt = 0
$expected = New-Object System.Collections.Generic.List[object]
$allowed = @('appIconMissing')
$profilesRoot = Join-Path $env:LOCALAPPDATA 'MediaStation\profiles'
$sourceProfile = Join-Path $profilesRoot 'netflix'
$profileDir = Join-Path $profilesRoot $AppId
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('netflix-screens-evidence-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')) } else { $EvidenceDir }
$evidenceJsonl = Join-Path $evidenceDir 'measurements.jsonl'
$configDir = Join-Path $env:LOCALAPPDATA 'MediaStation\config'
$appsPath = Join-Path $configDir 'apps.json'
$inputPath = Join-Path $configDir 'input.json'
$backupPath = $appsPath + '.restore-bak'
$lockPath = Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'
$installRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('mediastation-netflix-screens-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))
$installApp = Join-Path $installRoot 'app'
$utf8 = New-Object System.Text.UTF8Encoding $false
Set-CheckContext -LogsDir $LogsDir -EvidenceDir $evidenceDir -EvidenceJsonl $evidenceJsonl -LockPath $lockPath -LockWaitMinutes $LockWaitMinutes `
    -OnProblem { param($Message) $problems.Add($Message) } -Foreground { Get-Foreground } -ProfileProcesses { Get-ProfileProcesses }
$script:notApplicable = ''

# Guard: this script only ever writes to its own copy of the profile, and clears the cookies of that copy alone.
function Assert-OwnProfile {
    if ((Split-Path -Leaf $profileDir) -ne 'netflix-screens-check' -or $profileDir -ieq $sourceProfile) { throw "Refusing to use profile $profileDir." }
}
Assert-OwnProfile

function Stop-CouldNotRun {
    # Before the run starts anything: -StepReason ('lock', 'no-profile', 'busy' or 'no-build', else none) is the reason of the STEP lines (AD-22), which come before the VERDICT line.
    param([string]$Reason, [string]$StepReason = '')
    Write-RunSteps -Reason $StepReason -Ledger $stepLedger
    Write-Host "VERDICT not applicable: $Reason"
    exit 2
}

function Stop-NotApplicable {
    # Inside the run: `finally` still has to clean up, so this leaves through the catch.
    param([string]$Reason)
    $script:notApplicable = $Reason
    throw "not applicable: $Reason"
}

function Problem { param([string]$Message) $problems.Add($Message); Note "  PROBLEM: $Message" }

# AD-22: a step is one range of the run. Start-StepPart opens it and Complete-StepPart closes it: a problem that came up inside it marks the step failed, and the step is done.
function Start-StepPart {
    param([string]$Id)
    $script:stepOpen = $Id
    $script:partAt = $problems.Count
}
function Complete-StepPart {
    param([string]$Id)
    if ($problems.Count -gt $script:partAt) { [void]$stepsFailed.Add($Id) }
    [void]$stepsDone.Add($Id)
    $script:stepOpen = ''
}

function Test-ExtendedKey { param([int]$Vk) return @(0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2D, 0x2E) -contains $Vk }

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
    # An exact directory: `profiles\netflix` must not match `profiles\netflix-screens-check`.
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
    # One CDP method on an open connection; without Runtime.enable and Network.enable the reply with this id is the only message.
    param([System.Net.WebSockets.ClientWebSocket]$Socket, [System.Threading.CancellationToken]$Token, [string]$Method, [hashtable]$Parameters)
    $request = @{ id = 1; method = $Method; params = $Parameters } | ConvertTo-Json -Compress -Depth 5
    $bytes = [System.Text.Encoding]::UTF8.GetBytes($request)
    [void]$Socket.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $Token).GetAwaiter().GetResult()
    $buffer = New-Object byte[] 65536
    $text = New-Object System.Text.StringBuilder
    do {
        $received = $Socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $Token).GetAwaiter().GetResult()
        [void]$text.Append([System.Text.Encoding]::UTF8.GetString($buffer, 0, $received.Count))
    } while (-not $received.EndOfMessage)
    return $text.ToString() | ConvertFrom-Json
}

function Invoke-Cdp {
    # One short-lived CDP connection and one method. A tool of this check, not the product's transport.
    param([string]$Method, [hashtable]$Parameters = @{})
    $cts = New-Object System.Threading.CancellationTokenSource 10000
    $socket = $null
    try {
        $socket = Open-CdpSocket -Token $cts.Token
        return Invoke-OnSocket -Socket $socket -Token $cts.Token -Method $Method -Parameters $Parameters
    }
    finally {
        if ($null -ne $socket) { $socket.Abort(); $socket.Dispose() }
        $cts.Dispose()
    }
}

function Invoke-PageEvaluate {
    param([string]$Expression)
    $reply = Invoke-Cdp -Method 'Runtime.evaluate' -Parameters @{ expression = $Expression; returnByValue = $true }
    if ($null -eq $reply.result -or $null -ne $reply.result.exceptionDetails) { throw 'Runtime.evaluate failed' }
    return $reply.result.result.value
}

function Clear-CopyCookies {
    Assert-OwnProfile
    # The target on this port is the browser this script started, and its command line must name the copy.
    $owners = @(Get-ProfileProcesses | Where-Object { $_.CommandLine -match ('--remote-debugging-port=' + $CdpPort + '(\s|$)') })
    if ($owners.Count -eq 0) { throw "no browser of $profileDir on port $CdpPort; the cookies stay" }
    $reply = Invoke-Cdp -Method 'Network.clearBrowserCookies'
    if ($null -ne $reply.error) { throw 'Network.clearBrowserCookies failed' }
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
    hasLoginForm: !!document.querySelector('input[name="userLoginId"], [data-uia="login-page-container"], [data-uia="header-login-link"], input[data-uia="field-userLoginId"]'),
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

function Get-Facts {
    try { return (Invoke-PageEvaluate -Expression $ScreenFactsExpression) | ConvertFrom-Json } catch { return $null }
}

function Wait-Browse {
    # To /browse with cards: the gate gets the probe's clicks, because its first click right after it appears did nothing when measured.
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($CardsSeconds)
    $clicks = 0
    $nextClick = [DateTimeOffset]::UtcNow
    $last = 'unread'
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        $facts = Get-Facts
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

function Get-Timestamp { param($Entry) return [DateTimeOffset]::Parse([string]$Entry.ts, [Globalization.CultureInfo]::InvariantCulture) }

function Get-ScreenEntries { param($App) return @(Get-RunEntries -ProcessId $App.Id -Msg 'pageScreen') }

function Wait-Screen {
    # A new `pageScreen` with this name and root, after $Mark entries. Records only the name, root and the time it took.
    # A real `limit` in the wait is not a failure: the pause measurement can hold the plan's screens. It counts from the start
    # of the run, not from $Mark, because it can also come in a sleep between two waits.
    param($App, [string]$Step, [string]$Name, [bool]$Root, [int]$Mark, [int]$Seconds = $ScreenSeconds)
    $expected.Add([ordered]@{ step = $Step; name = $Name; root = $Root })
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    $found = Wait-For -Seconds $Seconds -Condition { $entries = @(Get-ScreenEntries -App $App); @($entries | Where-Object { $_.data.name -ceq 'limit' }).Count -ge 1 -or @($entries | Select-Object -Skip $Mark | Where-Object { $_.data.name -ceq $Name -and $_.data.root -eq $Root }).Count -ge 1 }
    $seen = @(Get-ScreenEntries -App $App | Select-Object -Skip $Mark | ForEach-Object { '{0}/{1}' -f $_.data.name, $_.data.root })
    $limitSeen = @(Get-ScreenEntries -App $App | Where-Object { $_.data.name -ceq 'limit' }).Count -ge 1
    Note ("{0}: {1}, root {2}: found {3} after {4} ms, new entries [{5}]" -f $Step, $Name, $Root, $found, $watch.ElapsedMilliseconds, ($seen -join ', '))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Step; name = $Name; root = $Root; found = $found; waitedMs = $watch.ElapsedMilliseconds; newEntries = $seen; limitSeen = $limitSeen })
    if ($limitSeen) { Stop-NotApplicable "limit was seen while waiting for $Name in step ${Step}: too many screens in use" }
    if (-not $found) { Problem "${Step}: no pageScreen $Name, root $Root within ${Seconds}s; new entries [$($seen -join ', ')]" }
}

function Open-Path {
    # A failed evaluate during a navigation is fine: the wait on the log decides.
    param([string]$Path)
    $literal = $Path | ConvertTo-Json -Compress
    try { [void](Invoke-PageEvaluate -Expression "location.assign($literal)") } catch { Note "location.assign: $($_.Exception.Message)" }
}

function Go-AndWait {
    param($App, [string]$Step, [string]$Path, [string]$Name, [bool]$Root)
    $mark = @(Get-ScreenEntries -App $App).Count
    Open-Path -Path $Path
    Wait-Screen -App $App -Step $Step -Name $Name -Root $Root -Mark $mark
}

function Click-AndWait {
    # A click on the page and a change inside this document.
    param($App, [string]$Step, [string]$Selector, [string]$Name, [bool]$Root)
    $mark = @(Get-ScreenEntries -App $App).Count
    $literal = $Selector | ConvertTo-Json -Compress
    if ((Invoke-PageEvaluate -Expression "(()=>{const e=document.querySelector($literal);if(e)e.click();return !!e;})()") -ne $true) { Problem "${Step}: nothing to click" }
    Wait-Screen -App $App -Step $Step -Name $Name -Root $Root -Mark $mark
}

function Get-SequenceMismatch {
    # Empty when the log equals the expected entries. Two tolerances: `watch`, root false, directly next to the `error` of
    # steps `watch-bad-id` and `watch-bad-id-reloaded`, because each of those documents shows its loading view before the error and again
    # as it goes away; and an entry marked `optional`, which may be missing but may not be replaced by anything other than the entry after it.
    param([object[]]$Actual, [object[]]$Wanted)
    $at = 0
    $isExtraWatch = { param($Index) $Index -lt $Actual.Count -and $Actual[$Index].name -ceq 'watch' -and $Actual[$Index].root -eq $false }
    foreach ($want in $Wanted) {
        if ($want.optional -eq $true -and ($at -ge $Actual.Count -or $Actual[$at].name -cne $want.name -or $Actual[$at].root -ne $want.root)) { continue }
        $tolerant = @('watch-bad-id', 'watch-bad-id-reloaded') -ccontains $want.step
        if ($tolerant -and (& $isExtraWatch $at)) { $at++ }
        if ($at -ge $Actual.Count) { return "step $($want.step): no entry, expected $($want.name)/$($want.root)" }
        if ($Actual[$at].name -cne $want.name -or $Actual[$at].root -ne $want.root) { return "step $($want.step): entry $at is $($Actual[$at].name)/$($Actual[$at].root), expected $($want.name)/$($want.root)" }
        $at++
        if ($tolerant -and (& $isExtraWatch $at)) { $at++ }
    }
    if ($at -ne $Actual.Count) { return "extra entry $at after the last expected one: $($Actual[$at].name)/$($Actual[$at].root)" }
    return ''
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

# --- Step 4 (DW-229, ticket 13.12): the close of /title/<jbv> as the driver's Back does it for `title`. Above Invoke-SelfTest, which runs it. ---
$DriverPath = Join-Path $repoRoot 'web\page\drivers\netflix\driver.ts'

function Get-DriverCloseSelector {
    # The selector of `const CLOSE = '...';` in the text of driver.ts, which `onBack` clicks and steps 3 and 6 click. $null unless exactly one such line is there.
    param([string]$Text)
    $found = @([regex]::Matches($Text, '(?m)^const CLOSE = ''([^''\r\n]+)'';[ \t]*\r?$'))
    if ($found.Count -ne 1) { return $null }
    return $found[0].Groups[1].Value
}

# The close of the title: the button when the page has it, else the address, as `onBack` of the driver does (click CLOSE, else navigate('/browse')).
# It answers which route it took, and only that.
$TitleCloseExpression = @'
(function () { var e = document.querySelector(__SELECTOR__); if (e) { e.click(); return 'click'; } location.assign('/browse'); return 'navigate'; })()
'@

function Get-TitleCloseExpression {
    param([string]$Selector)
    return $TitleCloseExpression.Replace('__SELECTOR__', ($Selector | ConvertTo-Json -Compress))
}

function Get-TitleCloseSteps {
    # The `pageScreen` entries that follow each route. The button leaves the modal in its exit animation before `browse`; the address goes to
    # /browse in a new document with `browse` only.
    param([string]$Route)
    if ($Route -ceq 'click') { return @([ordered]@{ step = 'title-closing'; name = 'modal'; root = $false }, [ordered]@{ step = 'title-closed'; name = 'browse'; root = $true }) }
    return @([ordered]@{ step = 'title-closed'; name = 'browse'; root = $true })
}

function Write-RunSteps {
    # AD-22: one STEP line for each step of $Steps, from the facts of the run; it prints nothing else and starts nothing, so -SelfTest runs it on artificial facts.
    # -Failed: the steps that had a problem. -Results: step -> result of a step that has one of its own (`NOT-APPLICABLE:<reason>` has its reason after the colon). -Done: the steps that ended. -Open: the step that was running when the run stopped.
    # -StopText: the text of the stop that ended the run ('' for a run that was aborted). The rule "stop text -> result and reason" is in Get-StopReason of the module only (ticket 6.3, DW-452).
    # -Reason: the reason of a run that stopped before it started anything ('' or a reason of the list, e.g. 'lock', 'no-profile', 'busy', 'no-build', 'no-content'). For each step, the first rule that fits:
    #   in -Failed: FAIL; in -Results: that result; the -Open step: the result and reason of Get-StopReason for -StopText, FAIL when there is no text; in -Done: PASS;
    #   any other step has no result of its own: Write-UnfinishedSteps of the module prints it, with the result that goes with the reason of -StopText (else -Reason), and FAIL when there is none.
    param(
        [System.Collections.Generic.Dictionary[string,string]]$Results = $null,
        [System.Collections.Generic.HashSet[string]]$Failed = $null,
        [System.Collections.Generic.HashSet[string]]$Done = $null,
        [string]$Open = '',
        [string]$StopText = '',
        [string]$Reason = '',
        [System.Collections.Generic.HashSet[string]]$Ledger = $null
    )
    if ($null -eq $Ledger) { $Ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal) }
    $stop = if ($StopText.Length -gt 0) { Get-StopReason -Text $StopText } else { $null }
    $unfinishedReason = if ($null -ne $stop) { $stop.Reason } else { $Reason }
    $result = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    $why = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    foreach ($id in $Steps) {
        if ($null -ne $Failed -and $Failed.Contains($id)) { $result[$id] = 'FAIL'; $why[$id] = '' }
        elseif ($null -ne $Results -and $Results.ContainsKey($id)) { $resultAndReason = $Results[$id].Split(':', 2); $result[$id] = $resultAndReason[0]; $why[$id] = $(if ($resultAndReason.Count -gt 1) { $resultAndReason[1] } else { '' }) }
        elseif ($id -ceq $Open) {
            if ($null -ne $stop) { $result[$id] = $stop.Result; $why[$id] = $stop.Reason } else { $result[$id] = 'FAIL'; $why[$id] = '' }
        }
        elseif ($null -ne $Done -and $Done.Contains($id)) { $result[$id] = 'PASS'; $why[$id] = '' }
    }
    if ($result.ContainsKey('1')) { Write-StepResult -Id '1' -Result $result['1'] -Reason $why['1'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('1') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('2')) { Write-StepResult -Id '2' -Result $result['2'] -Reason $why['2'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('2') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('3')) { Write-StepResult -Id '3' -Result $result['3'] -Reason $why['3'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('3') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('4')) { Write-StepResult -Id '4' -Result $result['4'] -Reason $why['4'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('4') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('5')) { Write-StepResult -Id '5' -Result $result['5'] -Reason $why['5'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('5') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('6')) { Write-StepResult -Id '6' -Result $result['6'] -Reason $why['6'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('6') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('7')) { Write-StepResult -Id '7' -Result $result['7'] -Reason $why['7'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('7') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('8')) { Write-StepResult -Id '8' -Result $result['8'] -Reason $why['8'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('8') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('9')) { Write-StepResult -Id '9' -Result $result['9'] -Reason $why['9'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('9') -Ledger $Ledger -Reason $unfinishedReason }
    if ($result.ContainsKey('cleanup')) { Write-StepResult -Id 'cleanup' -Result $result['cleanup'] -Reason $why['cleanup'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('cleanup') -Ledger $Ledger -Reason $unfinishedReason }
}

function Invoke-SelfTest {
    $realText = if (Test-Path -LiteralPath $DriverPath) { Get-Content -LiteralPath $DriverPath -Raw -Encoding UTF8 } else { '' }
    $realSelector = Get-DriverCloseSelector -Text $realText
    $closeLine = "const CLOSE = '[data-uia=`"x-close`"]';"
    $titleStep = [ordered]@{ step = 'title'; name = 'title'; root = $false }
    $wantedFor = { param([string]$Route) @(@($titleStep) + @(Get-TitleCloseSteps -Route $Route)) }
    $entry = { param([string]$Name, [bool]$Root) @{ name = $Name; root = $Root } }
    $clickLog = @((& $entry 'title' $false), (& $entry 'modal' $false), (& $entry 'browse' $true))
    $navigateLog = @((& $entry 'title' $false), (& $entry 'browse' $true))
    $mismatch = { param($Actual, [string]$Route) $got = Get-SequenceMismatch -Actual $Actual -Wanted (& $wantedFor $Route); if ($got -ne '') { "mismatch: $got" } }
    $expectClean = { param($Actual, [string]$Route) $got = Get-SequenceMismatch -Actual $Actual -Wanted (& $wantedFor $Route); if ($got -ne '') { "unexpected mismatch: $got" } }
    # What a drift in the driver would look like: a problem for the selector that does not read as the one the check clicks.
    $drift = {
        param([string]$Text, [string]$Want)
        $got = Get-DriverCloseSelector -Text $Text
        if ($null -eq $got) { return 'no single CLOSE line' }
        if ($got -cne $Want) { return "CLOSE is $got, expected $Want" }
    }
    $hasNode = $null -ne (Get-Command node -ErrorAction SilentlyContinue)
    # The expression under node on a stub of `document` and `location`: the route, the clicks, the addresses and the selector it asked for.
    $harness = @'
var c = JSON.parse(process.env.MS_CASE);
var log = { clicks: 0, assigned: [], asked: null };
globalThis.document = { querySelector: function (s) { log.asked = s; return c.present ? { click: function () { log.clicks++; } } : null; } };
globalThis.location = { assign: function (p) { log.assigned.push(p); } };
var route = (0, eval)(process.env.MS_EXPR);
process.stdout.write(JSON.stringify({ route: route, clicks: log.clicks, assigned: log.assigned, asked: log.asked }));
'@
    $runExpression = {
        param([bool]$Present, [string]$Selector)
        $env:MS_CASE = [ordered]@{ present = $Present } | ConvertTo-Json -Compress
        $env:MS_EXPR = Get-TitleCloseExpression -Selector $Selector
        $env:MS_SCRIPT = $harness
        try { return ((& node -e 'eval(process.env.MS_SCRIPT)' | Out-String) | ConvertFrom-Json) }
        finally { foreach ($name in 'MS_CASE', 'MS_EXPR', 'MS_SCRIPT') { Remove-Item -LiteralPath "Env:$name" -ErrorAction SilentlyContinue } }
    }
    # AD-22: the STEP lines of Write-RunSteps for artificial facts, read back from its output (`6>&1`) and counted by Get-StepLineProblems against $Steps.
    $nine = @('1', '2', '3', '4', '5', '6', '7', '8', '9')
    $runStepLines = {
        # -Done, -Failed and -Open are the facts of the run, -Results is step -> result, -StopText is the text of the stop that ended the run, and -Why is the reason of a run that stopped before it started anything.
        param([string[]]$Done = @(), [string[]]$Failed = @(), [string]$Open = '', [hashtable]$Results = @{}, [string]$StopText = '', [string]$Why = '')
        $resultMap = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
        foreach ($key in $Results.Keys) { $resultMap[[string]$key] = [string]$Results[$key] }
        $doneSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        foreach ($id in $Done) { [void]$doneSet.Add($id) }
        $failedSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        foreach ($id in $Failed) { [void]$failedSet.Add($id) }
        $ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        return @(& { Write-RunSteps -Results $resultMap -Failed $failedSet -Done $doneSet -Open $Open -StopText $StopText -Reason $Why -Ledger $ledger } 6>&1 | ForEach-Object { [string]$_ })
    }
    $stepsMismatch = {
        # -Default is the end of the line of each step (for example 'PASS'), -Tail the end of the line of the steps that differ, by step.
        param([string[]]$Lines, [string]$Default, [hashtable]$Tail = @{})
        $want = @(foreach ($id in $Steps) { if ($Tail.ContainsKey($id)) { "STEP $id $($Tail[$id])" } else { "STEP $id $Default" } })
        $found = @(Get-StepLineProblems -Lines $Lines -Steps $Steps)
        if ($found.Count -gt 0 -or ($Lines -join "`n") -cne ($want -join "`n")) { "STEP lines [$($Lines -join ' | ')], expected [$($want -join ' | ')], problems [$($found -join ' | ')]" }
    }
    $tails = {
        # The same tail for each step of -Ids, with -Over on top.
        param([string[]]$Ids, [string]$Tail, [hashtable]$Over = @{})
        $map = @{}
        foreach ($id in $Ids) { $map[$id] = $Tail }
        foreach ($key in $Over.Keys) { $map[$key] = $Over[$key] }
        return $map
    }
    $reasonMismatch = { param([string]$Text, [string]$Want) $stop = Get-StopReason -Text $Text; $got = "$($stop.Result) $($stop.Reason)".TrimEnd(); if ($got -cne $Want) { "the result is '$got', expected '$Want'" } }
    $cases = @(
        @{ name = 'driver.ts: exactly one CLOSE line, and it reads as a selector'; expect = 0; run = { if ($null -eq $realSelector -or $realSelector.Length -lt 3) { "no CLOSE selector in $DriverPath" } } },
        @{ name = 'driver.ts: the selector is the text of its own line'; expect = 0; run = { if ($null -ne $realSelector -and -not $realText.Contains("const CLOSE = '$realSelector';")) { "the line for $realSelector is not in the text" } } },
        @{ name = 'driver.ts: onBack clicks CLOSE and else navigates to /browse (the rule step 4 copies)'; expect = 0; run = { if ($realText -notmatch '(?s)querySelector<HTMLElement>\(CLOSE\);\s*if \(close\) close\.click\(\);\s*else navigate\(''/browse''\);') { 'the last branch of onBack is not click CLOSE, else navigate(/browse) any more: step 4 must follow it' } } },
        @{ name = 'selector: a copy with the line as it is gives the same selector'; expect = 0; run = { & $drift "// x`r`n$closeLine`r`nconst OTHER = 1;`r`n" '[data-uia="x-close"]' } },
        @{ name = 'selector: the same line with LF endings and at the end of the text'; expect = 0; run = { & $drift "a`n$closeLine" '[data-uia="x-close"]' } },
        @{ name = 'selector: a text with no CLOSE line is none'; expect = 1; run = { & $drift "const OTHER = 'x';`r`n" 'x' } },
        @{ name = 'selector: a commented, an indented and a longer name do not count'; expect = 1; run = { & $drift "// const CLOSE = 'a';`r`n  const CLOSE = 'b';`r`nconst CLOSE_ALL = 'c';`r`n" 'a' } },
        @{ name = 'selector: two CLOSE lines are none, not the first'; expect = 1; run = { & $drift "const CLOSE = 'a';`r`nconst CLOSE = 'b';`r`n" 'a' } },
        @{ name = 'selector: a wrong line in a copy of the real text is caught'; expect = 1; run = { if ($realText.Length -eq 0 -or $null -eq $realSelector) { return 'no driver.ts text' }; & $drift ($realText.Replace("const CLOSE = '$realSelector';", "const CLOSE = '.gone';")) $realSelector } },
        @{ name = 'selector: the real text gives the selector it gave'; expect = 0; run = { & $drift $realText $realSelector } },
        @{ name = 'sequence: the click route ends title, modal, browse'; expect = 0; run = { & $expectClean $clickLog 'click' } },
        @{ name = 'sequence: the navigate route ends title, browse (no modal)'; expect = 0; run = { & $expectClean $navigateLog 'navigate' } },
        @{ name = 'sequence: a navigate log does not pass for the click route'; expect = 1; run = { & $mismatch $navigateLog 'click' } },
        @{ name = 'sequence: a click log does not pass for the navigate route'; expect = 1; run = { & $mismatch $clickLog 'navigate' } },
        @{ name = 'steps: the click route has title-closing and title-closed, the navigate route only title-closed'; expect = 0; run = { $c = @(Get-TitleCloseSteps -Route 'click' | ForEach-Object { $_.step }) -join ','; $n = @(Get-TitleCloseSteps -Route 'navigate' | ForEach-Object { $_.step }) -join ','; if ($c -cne 'title-closing,title-closed' -or $n -cne 'title-closed') { "click [$c], navigate [$n]" } } },
        @{ name = 'expression: the selector is put in as one JSON string, and no placeholder is left'; expect = 0; run = { $text = Get-TitleCloseExpression -Selector '[data-uia="x-close"]'; if ($text.Contains('__SELECTOR__') -or -not $text.Contains('querySelector("[data-uia=\"x-close\"]")')) { $text } } },
        @{ name = 'reason: the limit screen'; expect = 0; run = { & $reasonMismatch 'the Netflix limit screen is showing: too many screens in use' 'COULD-NOT-RUN limit' } },
        @{ name = 'reason: limit seen in a wait'; expect = 0; run = { & $reasonMismatch 'limit was seen while waiting for modal in step modal: too many screens in use' 'COULD-NOT-RUN limit' } },
        @{ name = 'reason: no Netflix session'; expect = 0; run = { & $reasonMismatch 'no Netflix session in profiles\netflix: the copy shows the login page' 'COULD-NOT-RUN no-session' } },
        @{ name = 'reason: the profile gate has no code'; expect = 0; run = { & $reasonMismatch 'the profile gate is still showing after 8 clicks' 'FAIL' } },
        @{ name = 'reason: no cards has no code'; expect = 0; run = { & $reasonMismatch 'no cards within 60s (last screen: other)' 'FAIL' } },
        @{ name = 'steps: a full run'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done $nine -Results @{ cleanup = 'PASS' }) 'PASS' } },
        @{ name = 'steps: no gate and no progress card'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done $nine -Results @{ '1' = 'NOT-APPLICABLE:no-content'; '6' = 'NOT-APPLICABLE:no-content'; cleanup = 'PASS' }) 'PASS' @{ '1' = 'NOT-APPLICABLE no-content'; '6' = 'NOT-APPLICABLE no-content' } } },
        @{ name = 'steps: a stop for the missing build is no-build, not busy or no-profile'; expect = 0; run = {
            $lines = & $runStepLines -Open '1' -StopText 'MediaStation.exe not found: C:\x\MediaStation.exe - publish Release first.' -Results @{ cleanup = 'PASS' }
            $bad = @($lines | Where-Object { $_ -like '* busy' -or $_ -like '*no-profile*' -or $_ -like '*no-hardware*' })
            if ($bad.Count -gt 0) { "lines with busy, no-profile or no-hardware: [$($bad -join ' | ')]" }
            else { & $stepsMismatch $lines 'PASS' (& $tails $nine 'COULD-NOT-RUN no-build') } } },
        @{ name = 'steps: a gate with too few tiles has no no-profile'; expect = 0; run = {
            $lines = & $runStepLines -Open '1' -StopText 'the gate has 1 tile, so no tile 2' -Results @{ cleanup = 'PASS' }
            $bad = @($lines | Where-Object { $_ -like '*no-profile*' })
            if ($bad.Count -gt 0) { "lines with no-profile: [$($bad -join ' | ')]" }
            else { & $stepsMismatch $lines 'PASS' (& $tails $nine 'NOT-APPLICABLE no-content') } } },
        @{ name = 'steps: a problem in step 3'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done $nine -Failed @('3') -Results @{ cleanup = 'PASS' }) 'PASS' @{ '3' = 'FAIL' } } },
        @{ name = 'steps: run aborted in step 4'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done @('1', '2', '3') -Open '4' -Results @{ cleanup = 'PASS' }) 'PASS' (& $tails @('4', '5', '6', '7', '8', '9') 'FAIL') } },
        @{ name = 'steps: the limit screen in step 5'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done @('1', '2', '3', '4') -Open '5' -StopText 'the Netflix limit screen is showing: too many screens in use' -Results @{ cleanup = 'PASS' }) 'PASS' (& $tails @('5', '6', '7', '8', '9') 'COULD-NOT-RUN limit') } },
        @{ name = 'steps: no session at the start'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Open '1' -StopText 'no Netflix session in profiles\netflix: the copy shows the login page' -Results @{ cleanup = 'PASS' }) 'PASS' (& $tails $nine 'COULD-NOT-RUN no-session') } },
        @{ name = 'steps: a problem before a limit in the same step'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done @('1') -Failed @('2') -Open '2' -StopText 'the Netflix limit screen is showing: too many screens in use' -Results @{ cleanup = 'PASS' }) 'PASS' (& $tails @('3', '4', '5', '6', '7', '8', '9') 'COULD-NOT-RUN limit' @{ '2' = 'FAIL' }) } },
        @{ name = 'steps: no cards within the wait'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done @('1') -Open '2' -StopText 'no cards within 60s (last screen: other)' -Results @{ cleanup = 'PASS' }) 'PASS' (& $tails @('2', '3', '4', '5', '6', '7', '8', '9') 'FAIL') } },
        @{ name = 'steps: a cleanup problem'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Done $nine -Results @{ cleanup = 'FAIL' }) 'PASS' @{ cleanup = 'FAIL' } } },
        @{ name = 'steps: lock'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Why 'lock') 'COULD-NOT-RUN lock' } },
        @{ name = 'steps: busy'; expect = 0; run = { & $stepsMismatch (& $runStepLines -Why 'busy') 'COULD-NOT-RUN busy' } },
        @{ name = 'steps: a missing file'; expect = 0; run = { & $stepsMismatch (& $runStepLines) 'FAIL' } },
        @{ name = 'wiring: the run passes its stop text to Write-RunSteps'; expect = 0; run = {
            $tokens = $null
            $errors = $null
            $ast = [System.Management.Automation.Language.Parser]::ParseFile($PSCommandPath, [ref]$tokens, [ref]$errors)
            $inFunction = {
                param($Node)
                for ($parent = $Node.Parent; $null -ne $parent; $parent = $parent.Parent) { if ($parent -is [System.Management.Automation.Language.FunctionDefinitionAst]) { return $true } }
                return $false
            }
            $out = @()
            $writes = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ieq 'Write-RunSteps' }, $true) | Where-Object { -not (& $inFunction $_) })
            if ($writes.Count -ne 1) { return "$($writes.Count) Write-RunSteps calls outside functions, expected 1" }
            $elements = @($writes[0].CommandElements)
            $stopAt = @(for ($i = 1; $i -lt $elements.Count - 1; $i++) { if ($elements[$i] -is [System.Management.Automation.Language.CommandParameterAst] -and $elements[$i].ParameterName -ceq 'StopText') { $i } })
            if ($stopAt.Count -ne 1) { $out += "the call has $($stopAt.Count) parameters -StopText, expected 1" }
            elseif ($elements[$stopAt[0] + 1].Extent.Text -cne '$script:notApplicable') { $out += "the -StopText of the call is [$($elements[$stopAt[0] + 1].Extent.Text)], expected [`$script:notApplicable]" }
            if (@($elements | Where-Object { $_ -is [System.Management.Automation.Language.CommandParameterAst] -and $_.ParameterName -ceq 'StoppedNotApplicable' }).Count -gt 0) { $out += 'the call still has the parameter -StoppedNotApplicable' }
            $out } }
    )
    if ($hasNode) {
        $cases += @(
            @{ name = 'expression (node): the element is there: click, no navigation, and the selector asked for is the driver one'; expect = 0; run = { $r = & $runExpression $true '[data-uia="x-close"]'; if ($r.route -cne 'click' -or $r.clicks -ne 1 -or @($r.assigned).Count -ne 0 -or $r.asked -cne '[data-uia="x-close"]') { $r | ConvertTo-Json -Compress } } },
            @{ name = 'expression (node): no element: /browse by location.assign, no click'; expect = 0; run = { $r = & $runExpression $false '[data-uia="x-close"]'; if ($r.route -cne 'navigate' -or $r.clicks -ne 0 -or @($r.assigned).Count -ne 1 -or $r.assigned[0] -cne '/browse') { $r | ConvertTo-Json -Compress } } }
        )
    }
    else { Write-Host 'info: title close expression not run: node is not available' }

    $failed = 0
    $caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    foreach ($case in $cases) {
        $problems = @(& $case.run)
        $ok = if ($case.expect -eq 0) { $problems.Count -eq 0 } else { $problems.Count -ge 1 }
        if (-not $ok) { $failed++; Write-CaseResult -Name $case.name -Result 'FAIL' -Detail ("[{0}]" -f ($problems -join '; ')) -Ledger $caseLedger }
        else { Write-CaseResult -Name $case.name -Result 'PASS' -Ledger $caseLedger }
    }
    if ($failed -gt 0) { Write-Host ("SELFTEST FAIL: {0} of {1}" -f $failed, $cases.Count) -ForegroundColor Red; return 1 }
    Write-Host ("SELFTEST PASS: {0} cases" -f $cases.Count) -ForegroundColor Green
    return 0
}

if ($SelfTest) { exit (Invoke-SelfTest) }

# --- Preflight. ---
if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun "MediaStation.exe not found: $MediaStation - publish Release first." -StepReason 'no-build' }
$publishDir = Split-Path -Parent $MediaStation
if (-not (Test-Path -LiteralPath (Join-Path $publishDir 'page\runtime.js'))) { Stop-CouldNotRun "the publish has no page\runtime.js next to $MediaStation" }
if (-not (Test-Path -LiteralPath (Join-Path $publishDir "page\drivers\$Service\manifest.json"))) { Stop-CouldNotRun "the publish has no manifest of the $Service driver" }
if (-not (Test-Path -LiteralPath $appsPath)) { Stop-CouldNotRun "$appsPath does not exist" }
if (-not (Test-Path -LiteralPath $inputPath)) { Stop-CouldNotRun "$inputPath does not exist" }
if (-not (Test-Path -LiteralPath $DriverPath)) { Stop-CouldNotRun "$DriverPath does not exist: no close selector to follow" }
$driverCloseSelector = Get-DriverCloseSelector -Text (Get-Content -LiteralPath $DriverPath -Raw -Encoding UTF8)
if ($null -eq $driverCloseSelector) { Stop-CouldNotRun 'driver.ts has no single const CLOSE line, so the close selector is unknown' }
# The wait can be long, so the checks of what it may overwrite come after it.
$lockReason = Wait-ForegroundLock
if ($lockReason) { Stop-CouldNotRun $lockReason -StepReason 'lock' }
if (-not (Test-Path -LiteralPath $sourceProfile)) { Stop-CouldNotRun "no profile to copy: $sourceProfile" -StepReason 'no-profile' }
if (@(Get-BrowserProcesses | Where-Object { Test-UsesProfile -CommandLine $_.CommandLine -Dir $sourceProfile }).Count -gt 0) { Stop-CouldNotRun "$sourceProfile is in use; close its browser and retry" -StepReason 'busy' }
if (Test-Path -LiteralPath $backupPath) { Stop-CouldNotRun "an orphaned $backupPath exists; put it back as apps.json (or delete it) and retry" }
if (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun 'MediaStation is already running; close it and retry' -StepReason 'busy' }
if (@(Get-NetTCPConnection -LocalPort $CdpPort -State Listen -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun "port $CdpPort is already listening; free it and retry" -StepReason 'busy' }

$inputConfig = Get-Content -LiteralPath $inputPath -Raw -Encoding UTF8 | ConvertFrom-Json
$vks = @{}
foreach ($kind in 'ok', 'home') {
    $vks[$kind] = Get-KeyCode -Kind $kind
    if ($null -eq $vks[$kind]) { Stop-CouldNotRun "input.json has no key for $kind" }
}

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$machine = [ordered]@{ computer = $env:COMPUTERNAME; board = (Get-CimInstance Win32_BaseBoard).Product; model = (Get-CimInstance Win32_ComputerSystem).Model; browser = $Browser }
Note ('machine ' + ($machine | ConvertTo-Json -Compress))
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'machine'; machine = $machine })

$tile = [ordered]@{ type = 'web'; id = $AppId; category = 'video'; title = 'Netflix screens check'; icon = 'netflix.png'; service = $Service; browser = $Browser; cdpPort = $CdpPort }
$app = $null
$summary = $null
try {
    Start-StepPart -Id '1'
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
    if (-not (Wait-For -Seconds $HelloSeconds -Condition { (Get-Count -App $app -Msg 'pageHello') -ge 1 })) { throw "no pageHello within ${HelloSeconds}s: the bundle or the bridge is broken" }
    if (-not (Wait-For -Seconds 15 -Condition { (Get-Count -App $app -Msg 'cdpConnected') -ge 1 })) { throw 'no cdpConnected within 15s' }
    $window = [IntPtr]([int64](Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached' | Select-Object -First 1).data.hwnd)
    Set-Front -Handle $window

    # The unrecognized fallback needs 10 s, so this wait also covers a login page, which the facts below name.
    if (-not (Wait-For -Seconds $ScreenSeconds -Condition { @(Get-ScreenEntries -App $app).Count -ge 1 })) { Problem "no pageScreen within ${ScreenSeconds}s of pageHello" }
    $first = Get-ScreenEntries -App $app | Select-Object -First 1
    $firstHello = Get-RunEntries -ProcessId $app.Id -Msg 'pageHello' | Select-Object -First 1
    $firstScreenMs = $null
    if ($null -ne $first) { $firstScreenMs = [math]::Round(((Get-Timestamp $first) - (Get-Timestamp $firstHello)).TotalMilliseconds, 0) }
    if ($null -ne $first -and $first.data.name -ceq 'limit') { Stop-NotApplicable 'limit was seen at the start: too many screens in use' }
    $startFacts = Get-Facts
    if ($null -ne $startFacts) {
        $startScreen = Get-Screen -Facts $startFacts
        if ($startScreen -eq 'limit') { Stop-NotApplicable 'the Netflix limit screen is showing: too many screens in use' }
        if ($startScreen -eq 'login') { Stop-NotApplicable 'no Netflix session in profiles\netflix: the copy shows the login page' }
    }
    Note ("first pageScreen {0}, root {1}, {2} ms after pageHello" -f $first.data.name, $first.data.root, $firstScreenMs)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'first-screen'; name = $first.data.name; root = $first.data.root; afterHelloMs = $firstScreenMs })
    $gate = $first.data.name -ceq 'profiles'
    if ($gate) {
        if ($first.data.root -ne $true) { Problem 'profiles: root is not true' }
        $expected.Add([ordered]@{ step = 'first-screen'; name = 'profiles'; root = $true })
    }
    else {
        $notApplicableSteps.Add('1: no profile gate at the start')
        Note 'step 1 gate: not applicable, no gate at the start'
    }
    Complete-StepPart -Id '1'
    if (-not $gate) { $stepResults['1'] = 'NOT-APPLICABLE:no-content' }

    Start-StepPart -Id '2'
    # 2. The gate's clicks, to /browse with cards.
    Note '=== 2. browse ==='
    $mark = if ($gate) { 1 } else { 0 }
    $gateClicksUsed = Wait-Browse
    Wait-Screen -App $app -Step 'browse-after-gate' -Name 'browse' -Root $true -Mark $mark
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'browse'; gateClicks = $gateClicksUsed })

    # The jbv stays in this script: it names a title.
    $progressJbv = Invoke-PageEvaluate -Expression "(()=>{const a=document.querySelector('a[data-uia=""progress-card""]');return a?new URL(a.href).searchParams.get('jbv'):null;})()"
    $firstJbv = Invoke-PageEvaluate -Expression "(()=>{const a=document.querySelector('a[data-uia`$=""-card""]');return a?new URL(a.href).searchParams.get('jbv'):null;})()"
    $hasProgress = -not [string]::IsNullOrEmpty($progressJbv)
    $cardJbv = if ($hasProgress) { $progressJbv } else { $firstJbv }
    if ([string]::IsNullOrEmpty($cardJbv)) { Stop-NotApplicable 'no card with a jbv on /browse' }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'cards'; progressCard = $hasProgress })

    Complete-StepPart -Id '2'
    Start-StepPart -Id '3'
    # 3. Modal.
    Note '=== 3. modal ==='
    $cardSelector = if ($hasProgress) { 'a[data-uia="progress-card"]' } else { 'a[data-uia$="-card"]' }
    $closeSelector = $driverCloseSelector
    Click-AndWait -App $app -Step 'modal' -Selector $cardSelector -Name 'modal' -Root $false
    # The modal fades in; its close button can come after the container.
    Start-Sleep -Milliseconds 1500
    Click-AndWait -App $app -Step 'modal-closed' -Selector $closeSelector -Name 'browse' -Root $true
    Start-Sleep -Milliseconds 500
    # The same card again, closed by history.back(): the change stays inside this document.
    Click-AndWait -App $app -Step 'modal-again' -Selector $cardSelector -Name 'modal' -Root $false
    Start-Sleep -Milliseconds 1500
    $mark = @(Get-ScreenEntries -App $app).Count
    [void](Invoke-PageEvaluate -Expression 'history.back()')
    Wait-Screen -App $app -Step 'modal-history-back' -Name 'browse' -Root $true -Mark $mark

    Complete-StepPart -Id '3'
    Start-StepPart -Id '4'
    # 4. Title, closed by its button.
    Note '=== 4. title ==='
    Go-AndWait -App $app -Step 'title' -Path "/title/$cardJbv" -Name 'title' -Root $false
    Start-Sleep -Milliseconds 1500
    # DW-229: closed as the driver's Back closes `title`: the close button when the page has it, else /browse by address. With the button the address
    # goes to /browse first and the modal leaves the DOM after its animation, so `modal` comes between (measured); by address only `browse`
    # follows, in a new document. The route is the page's answer, never an id.
    $mark = @(Get-ScreenEntries -App $app).Count
    # A failed evaluate (the context can go with the navigation) is no route, not the end of the run.
    $closeRoute = $null
    try { $closeRoute = Invoke-PageEvaluate -Expression (Get-TitleCloseExpression -Selector $closeSelector) } catch { Note ('title close evaluate: ' + $_.Exception.Message) }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'title-close-route'; route = $(if ($closeRoute -ceq 'click' -or $closeRoute -ceq 'navigate') { $closeRoute } else { 'none' }) })
    if ($closeRoute -cne 'click' -and $closeRoute -cne 'navigate') {
        # Which way the page went is unknown, so no wait on a guess: the sequence verdict at the end names what the log holds.
        Problem 'title-closing: the close expression gave no route'
    }
    else {
        Note "title close route: $closeRoute"
        foreach ($closeStep in @(Get-TitleCloseSteps -Route $closeRoute)) {
            Wait-Screen -App $app -Step $closeStep.step -Name $closeStep.name -Root $closeStep.root -Mark $mark
        }
    }

    Complete-StepPart -Id '4'
    Start-StepPart -Id '5'
    # 5. Search. Back and in again through the page's own controls, inside one document.
    Note '=== 5. search ==='
    $homeSelector = 'a[data-uia="nav-home"]'
    Go-AndWait -App $app -Step 'search' -Path '/search?q=a' -Name 'search' -Root $false
    Start-Sleep -Milliseconds 1500
    $hellosInDocument = Get-Count -App $app -Msg 'pageHello'
    Click-AndWait -App $app -Step 'search-home' -Selector $homeSelector -Name 'browse' -Root $true
    Start-Sleep -Milliseconds 1500
    $mark = @(Get-ScreenEntries -App $app).Count
    if ((Invoke-PageEvaluate -Expression "(()=>{const e=document.querySelector('[data-uia=""navigation+actions+search+icon""]');if(e)e.click();return !!e;})()") -ne $true) { Problem 'search-typed: no search icon' }
    # The value is the check's own: React reads it through the native setter and an input event.
    if (-not (Wait-For -Seconds 5 -Condition { (Invoke-PageEvaluate -Expression "(()=>{const i=document.querySelector('input[data-uia=""navigation+actions+search+input""]');if(!i)return false;Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(i,'a');i.dispatchEvent(new Event('input',{bubbles:true}));return true;})()") -eq $true })) { Problem 'search-typed: no search input' }
    Wait-Screen -App $app -Step 'search-typed' -Name 'search' -Root $false -Mark $mark
    Start-Sleep -Milliseconds 1500
    Click-AndWait -App $app -Step 'search-typed-home' -Selector $homeSelector -Name 'browse' -Root $true
    $sameDocumentSearch = (Get-Count -App $app -Msg 'pageHello') -eq $hellosInDocument
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'search-same-document'; sameDocument = $sameDocumentSearch })
    if (-not $sameDocumentSearch) { Problem 'search: the steps through the controls left the document, so they do not check a change inside one' }

    Complete-StepPart -Id '5'
    Start-StepPart -Id '6'
    # 6. Player: a progress-card only, so no new title reaches the account's history.
    Note '=== 6. watch ==='
    if ($hasProgress) {
        Go-AndWait -App $app -Step 'watch' -Path "/watch/$progressJbv" -Name 'watch' -Root $false
        Start-Sleep -Seconds 3
        $player = (Invoke-PageEvaluate -Expression "JSON.stringify({visibility:document.visibilityState,video:!!document.querySelector('video')})") | ConvertFrom-Json
        Note ("watch: visibility {0}, video {1}" -f $player.visibility, $player.video)
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-facts'; visibility = $player.visibility; video = $player.video })
        Go-AndWait -App $app -Step 'watch-back' -Path '/browse' -Name 'browse' -Root $true

        # The way a remote gets there: the same card, the modal's play button, and back. Inside one document.
        if (-not (Wait-For -Seconds $CardsSeconds -Condition { (Invoke-PageEvaluate -Expression "!!document.querySelector('a[data-uia=""progress-card""]')") -eq $true })) { Problem 'watch-card: no progress-card on /browse after the player' }
        Start-Sleep -Milliseconds 1500
        $hellosInDocument = Get-Count -App $app -Msg 'pageHello'
        Click-AndWait -App $app -Step 'watch-card' -Selector $cardSelector -Name 'modal' -Root $false
        Start-Sleep -Milliseconds 1500
        Click-AndWait -App $app -Step 'watch-played' -Selector '[data-uia="modal-motion-container-DETAIL_MODAL"] [data-uia="play-button"]' -Name 'watch' -Root $false
        Start-Sleep -Seconds 3
        # Back goes to the entry with ?jbv=: the page ends on its modal. /browse between them lasts 162-193 ms when it is drawn, and
        # some runs report no `browse` at all (measured on the baseline bundle too), so only `modal` is waited for.
        $mark = @(Get-ScreenEntries -App $app).Count
        [void](Invoke-PageEvaluate -Expression 'history.back()')
        $expected.Add([ordered]@{ step = 'watch-history-back'; name = 'browse'; root = $true; optional = $true })
        Wait-Screen -App $app -Step 'watch-history-modal' -Name 'modal' -Root $false -Mark $mark
        Start-Sleep -Milliseconds 1500
        Click-AndWait -App $app -Step 'watch-modal-closed' -Selector $closeSelector -Name 'browse' -Root $true
        $sameDocumentWatch = (Get-Count -App $app -Msg 'pageHello') -eq $hellosInDocument
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-same-document'; sameDocument = $sameDocumentWatch })
        if (-not $sameDocumentWatch) { Problem 'watch: the steps through the modal left the document, so they do not check a change inside one' }
    }
    else {
        $notApplicableSteps.Add('6: no progress-card, so no title starts')
        Note 'step 6: not applicable, no progress-card'
    }
    Complete-StepPart -Id '6'
    if (-not $hasProgress) { $stepResults['6'] = 'NOT-APPLICABLE:no-content' }

    Start-StepPart -Id '7'
    # 7. Real error pages. /browse between them, so across documents only the reload of /watch/1 repeats an entry.
    Note '=== 7. error pages ==='
    $mark = @(Get-ScreenEntries -App $app).Count
    Go-AndWait -App $app -Step 'watch-bad-id' -Path '/watch/1' -Name 'error' -Root $true
    # The error reloads this address (story 7.18). /browse waits for the error of that new document, or two `location.assign` race.
    $newEntries = @(Get-ScreenEntries -App $app | Select-Object -Skip $mark)
    $firstError = 0
    while ($firstError -lt $newEntries.Count -and $newEntries[$firstError].data.name -cne 'error') { $firstError++ }
    Wait-Screen -App $app -Step 'watch-bad-id-reloaded' -Name 'error' -Root $true -Mark ($mark + $firstError + 1)
    Go-AndWait -App $app -Step 'watch-bad-id-back' -Path '/browse' -Name 'browse' -Root $true
    Go-AndWait -App $app -Step 'unknown-path' -Path '/definitely-not-a-page' -Name 'error' -Root $true
    Go-AndWait -App $app -Step 'unknown-path-back' -Path '/browse' -Name 'browse' -Root $true

    Complete-StepPart -Id '7'
    Start-StepPart -Id '8'
    # 8. Logged out, on the copy only.
    Note '=== 8. logged out ==='
    Clear-CopyCookies
    $hellosBefore = Get-Count -App $app -Msg 'pageHello'
    $mark = @(Get-ScreenEntries -App $app).Count
    Open-Path -Path '/browse'
    Wait-Screen -App $app -Step 'signed-out' -Name 'error' -Root $true -Mark $mark -Seconds ($ScreenSeconds + 15)
    $loggedOut = Get-Facts
    $onLogin = ($null -ne $loggedOut) -and ((Get-Screen -Facts $loggedOut) -eq 'login')
    if (-not $onLogin) { Problem 'signed-out: the page is not the login page' }
    # Time from the hello of the document that shows the login page: redirects make several documents.
    $screenEntry = Get-ScreenEntries -App $app | Select-Object -Skip $mark | Where-Object { $_.data.name -ceq 'error' } | Select-Object -First 1
    $loginErrorMs = $null
    if ($null -ne $screenEntry) {
        # The hello just before the entry: a later document must not make the time negative.
        $helloEntry = Get-RunEntries -ProcessId $app.Id -Msg 'pageHello' | Select-Object -Skip $hellosBefore | Where-Object { (Get-Timestamp $_) -le (Get-Timestamp $screenEntry) } | Select-Object -Last 1
        if ($null -ne $helloEntry) { $loginErrorMs = [math]::Round(((Get-Timestamp $screenEntry) - (Get-Timestamp $helloEntry)).TotalMilliseconds, 0) }
    }
    Note ("signed-out: on the login page {0}, error {1} ms after its pageHello" -f $onLogin, $loginErrorMs)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'signed-out-facts'; onLogin = $onLogin; errorAfterHelloMs = $loginErrorMs })
    if ($null -eq $loginErrorMs -or $loginErrorMs -lt 9000 -or $loginErrorMs -gt 13000) { Problem "signed-out: error came $loginErrorMs ms after pageHello, expected about 10000" }

    Complete-StepPart -Id '8'
    Start-StepPart -Id '9'
    # 9. Home and the verdict on the whole sequence.
    Note '=== 9. Home ==='
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    Set-Front -Handle $window
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() })) { throw "the app window is not in the foreground, so no key goes out: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    Start-Sleep -Milliseconds 300
    Note 'injected home'
    Send-Key -Vk $vks['home']
    if (-not (Wait-For -Seconds 5 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'appStateChanged' | Select-Object -Skip $changesMark | Where-Object { $_.data.appId -eq $AppId -and ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() -eq 'foreground>background' }).Count -ge 1 })) { Problem 'Home: no appStateChanged foreground>background within 5 s' }
    Start-Sleep -Milliseconds 500

    $all = @(Get-RunEntries -ProcessId $app.Id)
    $sequence = @($all | Where-Object { $_.msg -ceq 'pageScreen' } | ForEach-Object { [ordered]@{ name = $_.data.name; root = $_.data.root } })
    if (@($sequence | Where-Object { $_.name -ceq 'limit' }).Count -ge 1) { Stop-NotApplicable 'limit was seen after the last wait: too many screens in use' }
    # Exact, so an `error` outside the steps that expect one is a mismatch too.
    $mismatch = Get-SequenceMismatch -Actual $sequence -Wanted $expected.ToArray()
    if ($mismatch.Length -gt 0) { Problem "the pageScreen sequence differs: $mismatch" }

    # A document logs a screen only when it changes; a new document starts over, so `pageHello` separates.
    $duplicates = 0
    $crossDocument = 0
    $previous = $null
    $newDocument = $false
    foreach ($entry in $all) {
        if ($entry.msg -ceq 'pageHello') { $newDocument = $true; continue }
        if ($entry.msg -cne 'pageScreen') { continue }
        if ($null -ne $previous -and $previous.name -ceq $entry.data.name -and $previous.root -eq $entry.data.root) {
            if ($newDocument) { $crossDocument++ } else { $duplicates++ }
        }
        $previous = $entry.data
        $newDocument = $false
    }
    if ($duplicates -ne 0) { Problem "$duplicates pageScreen entries repeat the previous one within a document" }

    $rejected = @($all | Where-Object { $_.msg -ceq 'pageMessageRejected' }).Count
    if ($rejected -ne 0) { Problem "pageMessageRejected x$rejected" }
    $hellos = @($all | Where-Object { $_.msg -ceq 'pageHello' })
    foreach ($hello in $hellos) {
        if ($hello.data.service -ne $Service) { Problem "pageHello.service is $($hello.data.service)" }
        if ($hello.data.webdriver -ne $false) { Problem 'pageHello.webdriver is not false' }
    }
    # The level and name only: `data` can hold an address, and problems go to measurements.jsonl. The full entry is in the app log.
    foreach ($entry in @($all | Where-Object { $_.level -in @('warn', 'error') -and $allowed -notcontains $_.msg })) {
        Problem ("unexpected log {0}: {1}" -f $entry.level, $entry.msg)
    }

    $summary = [ordered]@{ limit = 'not applicable: it cannot be triggered without supervision; the whole-epic acceptance checks it'; firstScreenAfterHelloMs = $firstScreenMs; loginErrorAfterHelloMs = $loginErrorMs; onLogin = $onLogin; sequence = $sequence; repeatsAcrossDocuments = $crossDocument; pageHello = $hellos.Count; rejected = $rejected; steps = @($notApplicableSteps) }
    Note ('sequence: ' + (($sequence | ForEach-Object { '{0}/{1}' -f $_.name, $_.root }) -join ' '))
    Note ("repeats across documents {0}, pageHello {1}" -f $crossDocument, $hellos.Count)
    Complete-StepPart -Id '9'
}
catch {
    if ($script:stepOpen.Length -gt 0 -and $problems.Count -gt $script:partAt) { [void]$stepsFailed.Add($script:stepOpen) }
    if ($script:notApplicable.Length -eq 0) { $problems.Add('run aborted: ' + $_.Exception.Message) }
}
finally {
    $cleanupAt = $problems.Count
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
    $stepResults['cleanup'] = if ($problems.Count -gt $cleanupAt) { 'FAIL' } else { 'PASS' }
}

Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary'; notApplicable = $script:notApplicable; problems = @($problems); results = $summary })
Write-RunSteps -Results $stepResults -Failed $stepsFailed -Done $stepsDone -Open $script:stepOpen -StopText $script:notApplicable -Ledger $stepLedger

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

foreach ($step in $notApplicableSteps) { Write-Host ("step not applicable: {0}" -f $step) -ForegroundColor Yellow }
Write-Host 'limit: not applicable, it cannot be triggered without supervision; the whole-epic acceptance checks it.' -ForegroundColor Yellow
Write-Host 'VERDICT PASS: the host logged the expected pageScreen sequence on the real page, with no rejected message, no error on a healthy screen and no repeat within a document.' -ForegroundColor Green
exit 0
