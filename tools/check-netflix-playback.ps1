<#
.SYNOPSIS
    Story 7.15 check (AD-6, AD-7): facts `playback` of the real Netflix player reach the host and the Orchestrator in the AD-7 shape,
    live on this machine, on a copy of the Netflix profile.

.DESCRIPTION
    Windows PowerShell, no elevation. The published app is copied to %TEMP% and runs a throwaway web tile `netflix-playback-check`
    (service netflix, Edge, cdpPort 9236) with its own profile `profiles\netflix-playback-check`, a robocopy of `profiles\netflix`
    without caches. The copy and the install copy are deleted and the real `apps.json` is put back in `finally`. The harness
    stays off. While `foreground.lock` of the pause measurement names a live process the script waits.

    The check is strictly separate from the product: CDP connections with `Runtime.evaluate` only, never `Runtime.enable`. The probe
    alone calls `video.pause()`, `video.play()`, `netflix...seek` and `location.assign`. The account is real, so /watch goes only to
    titles of a `progress-card`, a few seconds each, and the episode that plays longer goes back to its start position.
    Titles and ids stay in variables: `measurements.jsonl` gets only kinds, states, gaps and verdicts, and the end of the run scans
    it for every title and id that was read. The full entries are in the app's log.

      1. Start: OK on the tile, `pageHello`. The probe clicks tile -Tile of the gate, because the film of the measurement is on that
         profile, and waits for /browse with cards. A login form or the limit screen ends the run with code 2. No `progress-card` is code 2.
      2. Different `jbv` of `progress-card`, from the end of the list, /watch/<jbv> by `location.assign`, with /browse between them, so
         `history.back()` never reopens a title. After each one, up to -FactSeconds for a `pagePlayback` with `state: playing`.
         The first of a kind is compared with the model entry of the `watch...` player session, in variables (the driver's rule, DW-170). A title of a kind already known, an
         episode too close to its end for the play below, or an episode whose first fact has no duration, so its position may not be
         where it started and the way back could overwrite the account's: `video.pause()` and the next one. Stops at one episode and one film, or after -MaxTitles.
      3. On the episode: -PlaySeconds of play and two facts `playing` 25-35 s apart. `video.pause()`: one `paused` within 3 s.
         `video.play()`: one `playing`. Then `netflix...seek` to the position read at the start and `video.pause()`: more than 5 s from it is a
         FAIL saying the account needs checking.
      4. The final fact: `video.play()`, `history.back()`, up to 5 s for a `paused`. The result is a measurement in `measurements.jsonl`,
         not a verdict, because `pagehide` of a new document may not get through the binding in time.
      5. The film as in step 2, with its four `null`.
      6. `pagePlaybackHandled` equals `pagePlayback` in the log, `pageMessageRejected` 0, no warn or error except `appIconMissing`, no
         `appStateChanged` from the facts, the app window still in the foreground. Home: foreground>background. The scan of the evidence.

    Evidence goes to `logs\netflix-playback-evidence-<ts>\measurements.jsonl`.
    Exit code: 0 = PASS, 1 = FAIL, 2 = not applicable, with the reason: no card of a series or of a film, the limit screen, no session.

    Steps (AD-22): the steps of the check are the six numbered steps above and `cleanup` (the close of the app, the deletion of the profile copy and of the install copy, and the real
    `apps.json` put back, in `finally`). A run prints one `STEP <id> <result> [<reason>]` line for each of them (`Write-RunSteps`, in the order of $Steps, after the summary record and
    before the `Evidence:` and `VERDICT` lines; also before each `VERDICT not applicable` of a run that stops before it starts). A step is FAIL when a problem came up while it ran, and PASS
    when it ran with no problem. The loop of the titles runs the parts of steps 2 to 5 for each title: step 2 is the entry on a title and its first fact, step 3 the play, pause and resume of
    the episode, step 4 the final fact (a measurement, so PASS when it ended) and step 5 the film. Without an episode steps 2, 3 and 4 are NOT-APPLICABLE, and without a film step 5 is,
    with the reason `no-content` (the content of the account is not a choice of the check; tickets 6.22 and 6.23, AD-22). A leak of a title or an id into the evidence is a FAIL of step 6. A run that ends in an exception is FAIL in the step it was in, and so are the steps after it, because they have
    no reason. A run that ends with code 2 inside a step takes the result of the step it was in from `Get-StopReason` of the module for the text of the stop (ticket 6.3): COULD-NOT-RUN with the
    reason `limit`, `no-session` or `no-build`, NOT-APPLICABLE with `no-content` (a gate with too few tiles), FAIL for a text of the product (no cards, the profile gate, no progress-card) or a text with no row.
    The steps after it have the result that goes with the reason of that text, or are FAIL when it has none (`Write-UnfinishedSteps` of the module). A run that stops before it starts is COULD-NOT-RUN in each step,
    with the reason `lock` (the foreground lock), `no-profile` or `busy` (the profile, the app or the port is in use), and FAIL when it has no reason. `cleanup` has its own result in every run that reaches the `finally`.
    tools/coverage-map.json has an item for each step.
    The check has no -SelfTest (it is on the LiveOnly list of CheckInventoryTests).

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-playback.ps1
#>
param(
    [string]$MediaStation = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [ValidateRange(0, 8)][int]$Tile = 1,
    [ValidateRange(31, 120)][int]$PlaySeconds = 35,
    [ValidateRange(1, 20)][int]$MaxTitles = 8,
    [ValidateRange(10, 120)][int]$HelloSeconds = 45,
    [ValidateRange(10, 300)][int]$CardsSeconds = 60,
    [ValidateRange(10, 120)][int]$FactSeconds = 30,
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240,
    [string]$EvidenceDir = '',
    [switch]$Manual
)

$ErrorActionPreference = 'Stop'

# Started from PowerShell 7, Windows PowerShell inherits a PSModulePath without its own modules (NetTCPIP).
$env:PSModulePath = (@([Environment]::GetEnvironmentVariable('PSModulePath', 'Machine'), [Environment]::GetEnvironmentVariable('PSModulePath', 'User')) | Where-Object { $_ }) -join ';'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking

$Steps = @('1', '2', '3', '4', '5', '6', 'cleanup')
if (-not (Test-UnderRunner -Steps $Steps -Manual:$Manual)) { exit 2 }

$AppId = 'netflix-playback-check'
$Service = 'netflix'
$Browser = 'edge'
$CdpPort = 9236
$GateClicks = 8
$GateClickSeconds = 8
# AD-7: one fact every ~30 s in `playing`, on a timer of 1 s.
$HeartbeatMinSeconds = 25
$HeartbeatMaxSeconds = 35
$FinalFactSeconds = 5
$RestoreToleranceSeconds = 5
$repoRoot = Split-Path -Parent $PSScriptRoot

# tools/pause-measure.ps1: the same caches stay out of a profile copy.
$ExcludedProfileDirs = @('Cache', 'Code Cache', 'GPUCache', 'CacheStorage', 'DawnCache', 'DawnGraphiteCache', 'DawnWebGPUCache', 'GraphiteDawnCache', 'ShaderCache', 'GrShaderCache', 'GPUPersistentCache', 'component_crx_cache', 'extensions_crx_cache')

if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
}

if (-not ('NetflixPlayback.Native' -as [type])) {
    Add-Type -Namespace NetflixPlayback -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
[DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
'@
}

$native = [NetflixPlayback.Native]
$SW_RESTORE = 9
$problems = New-Object System.Collections.Generic.List[string]
# The facts of the run that Write-RunSteps reads: the STEP lines printed, the result of each step that has one (NOT-APPLICABLE:no-content of the steps without an episode or a film, and `cleanup`),
# the steps that had a problem or ended, and the open part with the place of its first problem.
$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
$stepResults = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
$stepsFailed = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
$stepsDone = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
$script:stepOpen = ''
$script:partAt = 0
$secrets = New-Object System.Collections.Generic.HashSet[string]
$allowed = @('appIconMissing')
$profilesRoot = Join-Path $env:LOCALAPPDATA 'MediaStation\profiles'
$sourceProfile = Join-Path $profilesRoot 'netflix'
$profileDir = Join-Path $profilesRoot $AppId
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('netflix-playback-evidence-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')) } else { $EvidenceDir }
$evidenceJsonl = Join-Path $evidenceDir 'measurements.jsonl'
$configDir = Join-Path $env:LOCALAPPDATA 'MediaStation\config'
$appsPath = Join-Path $configDir 'apps.json'
$inputPath = Join-Path $configDir 'input.json'
$backupPath = $appsPath + '.restore-bak'
$lockPath = Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'
$installRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('mediastation-netflix-playback-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))
$installApp = Join-Path $installRoot 'app'
$utf8 = New-Object System.Text.UTF8Encoding $false
Set-CheckContext -LogsDir $LogsDir -EvidenceDir $evidenceDir -EvidenceJsonl $evidenceJsonl -LockPath $lockPath -LockWaitMinutes $LockWaitMinutes `
    -OnProblem { param($Message) $problems.Add($Message) } -Foreground { Get-Foreground } -ProfileProcesses { Get-ProfileProcesses }
$script:notApplicable = ''

# Guard: this script only ever writes to its own copy of the profile.
function Assert-OwnProfile {
    if ((Split-Path -Leaf $profileDir) -ne 'netflix-playback-check' -or $profileDir -ieq $sourceProfile) { throw "Refusing to use profile $profileDir." }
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
# The loop of the titles runs the parts of steps 2 to 5 more than once, so a part can be opened and closed again.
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
    if ($result.ContainsKey('cleanup')) { Write-StepResult -Id 'cleanup' -Result $result['cleanup'] -Reason $why['cleanup'] -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('cleanup') -Ledger $Ledger -Reason $unfinishedReason }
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
    # An exact directory: `profiles\netflix` must not match `profiles\netflix-playback-check`.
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
    # To /browse with cards, on tile -Tile of the gate: its first click right after it appears did nothing when measured.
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
            if ($facts.profileButtons -le $Tile) { Stop-NotApplicable "the gate has $($facts.profileButtons) tiles, so no tile $Tile" }
            if ($clicks -ge $GateClicks) { Stop-NotApplicable "the profile gate is still showing after $GateClicks clicks" }
            try { [void](Invoke-PageEvaluate -Expression "(()=>{const b=document.querySelectorAll('button[data-uia^=""profile-selector+tile-""]')[$Tile];if(b)b.click();return !!b;})()") }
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

function Get-Playback { param($App) return @(Get-RunEntries -ProcessId $App.Id -Msg 'pagePlayback') }

function Assert-NoLimit {
    # A real `limit` is not a failure: the pause measurement can hold the plan's screens.
    param($App)
    if (@(Get-RunEntries -ProcessId $App.Id -Msg 'pageScreen' | Where-Object { $_.data.name -ceq 'limit' }).Count -ge 1) { Stop-NotApplicable 'limit was seen: too many screens in use' }
}

function Add-Secret {
    param([object]$Value)
    if ($null -eq $Value) { return }
    $text = [string]$Value
    if ($text.Length -ge 3) { [void]$secrets.Add($text) }
}

function Test-Number {
    param([object]$Value)
    return $Value -is [int] -or $Value -is [long] -or $Value -is [double] -or $Value -is [decimal]
}

function Test-WholeFromOne {
    param([object]$Value)
    return (Test-Number $Value) -and [double]$Value -ge 1 -and [math]::Floor([double]$Value) -eq [double]$Value
}

# The model of the measurement, in the main world, by the driver's rule (`playingTitleId` and `playbackInfo` in
# web/page/drivers/netflix/driver.ts, AD-6 "Metadane `playback`"): the entry is the one of the title that the `watch...` player session
# plays, and the id in the address only gates `/watch/<id>`. `sessionId` is that title, null without a `watch...` session that knows it
# or with two of them naming different titles. `soleType` is the `type` of the only entry of the model, read without the session API,
# so a change of that API still shows as a playing video with a known model and no fact. The result stays in variables: it names a title.
$ModelExpression = @'
(() => {
  const id = (location.pathname.match(/\/watch\/(\d+)/) || [])[1] || '';
  const el = document.querySelector('video');
  const facts = { addressId: id, sessionId: null, type: null, title: null, modelId: null, soleType: null, video: !!el, paused: el ? el.paused : null, t: el ? el.currentTime : null, d: el && Number.isFinite(el.duration) ? el.duration : null };
  let app = null;
  try {
    app = window.netflix.appContext.state.playerApp;
    const entries = Object.values(app.getState().videoPlayer.videoMetadata);
    if (entries.length === 1) facts.soleType = entries[0]._metadataObject.video.type;
  } catch (e) { }
  try {
    const v = app.getAPI().videoPlayer;
    let found = null;
    for (const s of v.getAllPlayerSessionIds()) {
      if (typeof s !== 'string' || s.indexOf('watch') !== 0) continue;
      const m = v.getVideoPlayerBySessionId(s)?.getMovieId?.();
      const movie = typeof m === 'number' ? String(m) : typeof m === 'string' && m.trim() !== '' ? m : null;
      if (movie === null) continue;
      if (found !== null && found !== movie) { found = null; break; }
      found = movie;
    }
    facts.sessionId = found;
    if (id === '' || found === null) return JSON.stringify(facts);
    const video = app.getState().videoPlayer.videoMetadata[found]._metadataObject.video;
    facts.type = video.type;
    facts.title = video.title;
    facts.modelId = String(video.id);
  } catch (e) { }
  return JSON.stringify(facts);
})()
'@
$PauseExpression = "(()=>{const v=document.querySelector('video');if(v)v.pause();return !!v;})()"
# `play()` gives a promise, which `returnByValue` would turn into an empty object.
$PlayExpression = "(()=>{const v=document.querySelector('video');if(v)void v.play();return !!v;})()"
# The probe's own, never the product's: the undocumented player API, as in tools/check-netflix-dpad.ps1, in milliseconds.
$SeekTemplate = @'
(() => { try { const v = window.netflix.appContext.state.playerApp.getAPI().videoPlayer; const ids = v.getAllPlayerSessionIds(); v.getVideoPlayerBySessionId(ids.find((i) => i.indexOf('watch') === 0) || ids[0]).seek(__MS__); return true; } catch (e) { return false; } })()
'@
$CardsExpression = "JSON.stringify([...document.querySelectorAll('a[data-uia=""progress-card""]')].map((a)=>new URL(a.href).searchParams.get('jbv')).filter(Boolean))"

function Get-Model {
    try {
        $model = (Invoke-PageEvaluate -Expression $ModelExpression) | ConvertFrom-Json
        Add-Secret $model.addressId
        Add-Secret $model.sessionId
        Add-Secret $model.title
        Add-Secret $model.modelId
        return $model
    }
    catch { return $null }
}

function Invoke-Probe {
    # A failed evaluate is the probe's problem, and the wait on the log decides anyway.
    param([string]$Expression, [string]$Step)
    try { return (Invoke-PageEvaluate -Expression $Expression) } catch { Note "${Step}: the evaluate failed"; return $null }
}

function Open-Path {
    # A failed evaluate during a navigation is fine: the wait on the log decides. The path can name a title, so it is not printed.
    param([string]$Path)
    $literal = $Path | ConvertTo-Json -Compress
    try { [void](Invoke-PageEvaluate -Expression "location.assign($literal)") } catch { Note 'location.assign failed during a navigation' }
}

function Go-Browse {
    param($App)
    Open-Path -Path '/browse'
    if (-not (Wait-For -Seconds $CardsSeconds -Condition { $facts = Get-Facts; $null -ne $facts -and (Get-Screen -Facts $facts) -eq 'browse' -and $facts.cards -gt 0 })) { Note 'no cards on /browse in time' }
    Assert-NoLimit -App $App
}

function Wait-PlayingFact {
    # The first `playing` after $Mark, and a fact with a known duration: a fresh `<video>` can be not paused before its metadata, and then only the next fact knows it.
    param($App, [int]$Mark)
    $find = { @(Get-Playback -App $App | Select-Object -Skip $Mark | Where-Object { $_.data.state -ceq 'playing' }) }
    if (-not (Wait-For -Seconds $FactSeconds -Condition { Assert-NoLimit -App $App; @(& $find).Count -ge 1 })) { return $null }
    $first = @(& $find)[0]
    if ([double]$first.data.duration -gt 0) { return [ordered]@{ first = $first; known = $first; firstDurationKnown = $true } }
    [void](Wait-For -Seconds ($HeartbeatMaxSeconds + 2) -Condition { @(& $find | Where-Object { [double]$_.data.duration -gt 0 }).Count -ge 1 })
    $known = @(& $find | Where-Object { [double]$_.data.duration -gt 0 }) | Select-Object -First 1
    return [ordered]@{ first = $first; known = $known; firstDurationKnown = $false }
}

function Test-Fact {
    # Against the model and the address, in variables. The texts of the problems and the record name no value.
    param([object]$Fact, [string]$Kind, [string]$Step)
    $data = $Fact.data
    foreach ($value in @($data.title, $data.videoId, $data.seriesId)) { Add-Secret $value }
    $names = @($data.PSObject.Properties.Name)
    foreach ($name in 'appId', 'state', 'position', 'duration', 'title', 'kind', 'videoId', 'seriesId', 'season', 'episode', 'lastInSeason') {
        if ($names -notcontains $name) { Problem "${Step}: the entry has no $name" }
    }
    if ($data.kind -cne $Kind) { Problem "${Step}: kind is $($data.kind), expected $Kind" }
    if (-not (Test-Number $data.position) -or [double]$data.position -lt 0) { Problem "${Step}: position is not a number >= 0" }
    if (-not (Test-Number $data.duration) -or [double]$data.duration -le 0) { Problem "${Step}: duration is not > 0" }
    if ([string]::IsNullOrWhiteSpace([string]$data.title)) { Problem "${Step}: no title" }

    # The fact names the title of the `watch...` session, not the address: a /watch loaded from its address keeps the series id in the
    # address, while the session and the only entry of the model are the episode (measurement 2026-11-09, DW-135, DW-170).
    $script:lastModel = $null
    [void](Wait-For -Seconds 10 -Condition { $script:lastModel = Get-Model; $null -ne $script:lastModel -and $script:lastModel.sessionId -ceq [string]$data.videoId -and $script:lastModel.title -ceq [string]$data.title })
    $model = $script:lastModel
    $sameSession = $null -ne $model -and $model.sessionId -ceq [string]$data.videoId
    $sameTitle = $null -ne $model -and $model.title -ceq [string]$data.title
    if (-not $sameSession) { Problem "${Step}: videoId differs from the title of the watch... session" }
    if (-not $sameTitle) { Problem "${Step}: title differs from the model" }

    if ($Kind -ceq 'episode') {
        if ([string]::IsNullOrEmpty([string]$data.seriesId) -or [string]$data.seriesId -ceq [string]$data.videoId) { Problem "${Step}: seriesId is empty or equal to videoId" }
        if ($null -ne $model -and [string]$data.seriesId -cne [string]$model.modelId) { Problem "${Step}: seriesId differs from the id of the model" }
        if (-not (Test-WholeFromOne $data.season)) { Problem "${Step}: season is not a whole number >= 1" }
        if (-not (Test-WholeFromOne $data.episode)) { Problem "${Step}: episode is not a whole number >= 1" }
        if ($data.lastInSeason -isnot [bool]) { Problem "${Step}: lastInSeason is not a bool" }
    }
    else {
        foreach ($name in 'seriesId', 'season', 'episode', 'lastInSeason') {
            if ($null -ne $data.$name) { Problem "${Step}: $name is not null on a film" }
        }
    }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Step; kind = $data.kind; state = $data.state; durationKnown = ([double]$data.duration -gt 0); sameSession = $sameSession; sameTitle = $sameTitle; season = (Test-WholeFromOne $data.season); episode = (Test-WholeFromOne $data.episode); lastInSeasonBool = ($data.lastInSeason -is [bool]) })
}

function Get-PlaybackStatesSince {
    # The states after $Mark: the only field of a fact that may leave this script as it is.
    param($App, [int]$Mark)
    return @(Get-Playback -App $App | Select-Object -Skip $Mark | ForEach-Object { $_.data.state })
}

function Test-Playing {
    # Step 3 on the episode that is playing; $Mark points before its first fact.
    param($App, [int]$Mark, [string]$VideoId)
    $started = Get-Timestamp (Get-Playback -App $App | Select-Object -Skip $Mark | Where-Object { $_.data.state -ceq 'playing' } | Select-Object -First 1)
    $remaining = $PlaySeconds - ([DateTimeOffset]::UtcNow - $started).TotalSeconds
    if ($remaining -gt 0) { Start-Sleep -Seconds ([math]::Ceiling($remaining)) }
    Assert-NoLimit -App $App

    $during = @(Get-Playback -App $App | Select-Object -Skip $Mark)
    # The player can settle right after its start, so the gaps count the `playing` facts after its last other state.
    $lastOther = -1
    for ($i = 0; $i -lt $during.Count; $i++) { if ($during[$i].data.state -cne 'playing') { $lastOther = $i } }
    $settled = @($during | Select-Object -Skip ($lastOther + 1))
    $gaps = @()
    for ($i = 1; $i -lt $settled.Count; $i++) { $gaps += [math]::Round(((Get-Timestamp $settled[$i]) - (Get-Timestamp $settled[$i - 1])).TotalSeconds, 2) }
    Note ("play: {0} facts in {1} s, states [{2}], gaps [{3}]" -f $during.Count, $PlaySeconds, (@($during | ForEach-Object { $_.data.state }) -join ', '), ($gaps -join ', '))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'play'; states = @($during | ForEach-Object { $_.data.state }); gaps = $gaps; playSeconds = $PlaySeconds })
    if ($settled.Count -lt 2) { Problem "play: fewer than 2 facts playing in a row in $PlaySeconds s" }
    foreach ($gap in $gaps) { if ($gap -lt $HeartbeatMinSeconds -or $gap -gt $HeartbeatMaxSeconds) { Problem "play: a gap of $gap s between facts playing, expected $HeartbeatMinSeconds-$HeartbeatMaxSeconds" } }
    if ($settled.Count -ge 2 -and [double]$settled[-1].data.position -le [double]$settled[0].data.position) { Problem 'play: the position did not grow between the facts' }

    # Pause and resume: one fact each, read after the whole wait, so a second one would show.
    $mark = @(Get-Playback -App $App).Count
    if ((Invoke-Probe -Expression $PauseExpression -Step 'pause') -ne $true) { Problem 'pause: no video' }
    Start-Sleep -Seconds 3
    $afterPause = @(Get-PlaybackStatesSince -App $App -Mark $mark)
    $mark = @(Get-Playback -App $App).Count
    if ((Invoke-Probe -Expression $PlayExpression -Step 'resume') -ne $true) { Problem 'resume: no video' }
    Start-Sleep -Seconds 3
    $afterResume = @(Get-PlaybackStatesSince -App $App -Mark $mark)
    Note ("pause: [{0}], resume: [{1}]" -f ($afterPause -join ', '), ($afterResume -join ', '))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'pause-resume'; afterPause = $afterPause; afterResume = $afterResume })
    if (($afterPause -join ',') -cne 'paused') { Problem "pause: facts [$($afterPause -join ', ')] within 3 s, expected one paused" }
    if (($afterResume -join ',') -cne 'playing') { Problem "resume: facts [$($afterResume -join ', ')] within 3 s, expected one playing" }
    $model = Get-Model
    if ($null -eq $model -or $model.sessionId -cne $VideoId) { Problem 'play: the watch... session plays another episode, so the account needs checking' }
}

function Restore-Position {
    # Back to the position read at the start, so the account keeps it. Runs in `finally`, so a failure here is a problem and not a throw.
    param([double]$Start)
    try {
        [void](Invoke-Probe -Expression $PauseExpression -Step 'restore-pause')
        $sought = Invoke-Probe -Expression ($SeekTemplate.Replace('__MS__', [string][long]($Start * 1000))) -Step 'restore-seek'
        if ($sought -ne $true) { Problem 'restore: the seek failed, so the position on the account needs checking'; return }
        $back = Wait-For -Seconds 10 -Condition { $model = Get-Model; $null -ne $model -and $null -ne $model.t -and [math]::Abs([double]$model.t - $Start) -le $RestoreToleranceSeconds }
        [void](Invoke-Probe -Expression $PauseExpression -Step 'restore-pause')
        $model = Get-Model
        $offset = if ($null -ne $model -and $null -ne $model.t) { [math]::Round([double]$model.t - $Start, 2) } else { $null }
        Note ("restore: {0} s from the start, within {1} s: {2}" -f $offset, $RestoreToleranceSeconds, $back)
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'restore'; offset = $offset; within = $back })
        if (-not $back) { Problem "restore: $offset s from the start after the seek, so the position on the account needs checking" }
    }
    catch { Problem 'restore: the way back failed, so the position on the account needs checking' }
}

function Measure-FinalFact {
    # A measurement, not a verdict: `pagehide` of a new document may not get through the binding in time.
    param($App)
    $mark = @(Get-Playback -App $App).Count
    [void](Invoke-Probe -Expression $PlayExpression -Step 'final-play')
    $resumed = Wait-For -Seconds 5 -Condition { @(Get-PlaybackStatesSince -App $App -Mark $mark) -ccontains 'playing' }
    $mark = @(Get-Playback -App $App).Count
    $hellos = @(Get-RunEntries -ProcessId $App.Id -Msg 'pageHello').Count
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    [void](Invoke-Probe -Expression 'history.back()' -Step 'final-back')
    $found = Wait-For -Seconds $FinalFactSeconds -Condition { @(Get-PlaybackStatesSince -App $App -Mark $mark) -ccontains 'paused' }
    $elapsed = $clock.ElapsedMilliseconds
    $newDocument = @(Get-RunEntries -ProcessId $App.Id -Msg 'pageHello').Count -gt $hellos
    $states = @(Get-PlaybackStatesSince -App $App -Mark $mark)
    Note ("final fact: found {0} after {1} ms, facts [{2}], new document {3}" -f $found, $elapsed, ($states -join ', '), $newDocument)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'final-fact'; resumedFirst = $resumed; found = $found; waitedMs = $elapsed; states = $states; newDocument = $newDocument })
    return $found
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

# --- Preflight. ---
if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun "MediaStation.exe not found: $MediaStation - publish Release first." -StepReason 'no-build' }
$publishDir = Split-Path -Parent $MediaStation
if (-not (Test-Path -LiteralPath (Join-Path $publishDir 'page\runtime.js'))) { Stop-CouldNotRun "the publish has no page\runtime.js next to $MediaStation" }
if (-not (Test-Path -LiteralPath (Join-Path $publishDir "page\drivers\$Service\manifest.json"))) { Stop-CouldNotRun "the publish has no manifest of the $Service driver" }
if (-not (Test-Path -LiteralPath $appsPath)) { Stop-CouldNotRun "$appsPath does not exist" }
if (-not (Test-Path -LiteralPath $inputPath)) { Stop-CouldNotRun "$inputPath does not exist" }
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

$tileEntry = [ordered]@{ type = 'web'; id = $AppId; category = 'video'; title = 'Netflix playback check'; icon = 'netflix.png'; service = $Service; browser = $Browser; cdpPort = $CdpPort }
$app = $null
$summary = $null
$episodeDone = $false
$filmDone = $false
$finalFound = $null
$stoppedNotApplicable = $false
try {
    Start-StepPart -Id '1'
    Note "install copy $installApp"
    [void](New-Item -ItemType Directory -Path $installRoot -Force)
    Copy-Item -LiteralPath $publishDir -Destination $installApp -Recurse -Force

    Remove-TestProfile
    Note 'copying profiles\netflix'
    Copy-Profile

    Copy-Item -LiteralPath $appsPath -Destination $backupPath -Force
    Set-Content -LiteralPath $appsPath -Value (@{ apps = @($tileEntry) } | ConvertTo-Json -Depth 5) -Encoding UTF8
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

    $gateClicksUsed = Wait-Browse
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'browse'; tile = $Tile; gateClicks = $gateClicksUsed })
    Assert-NoLimit -App $app
    # After the start: no fact can change the state of the app from here on.
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'

    # The rows of cards are drawn after the page.
    [void](Wait-For -Seconds 15 -Condition { try { [int](Invoke-PageEvaluate -Expression "document.querySelectorAll('a[data-uia=""progress-card""]').length") -ge 1 } catch { $false } })
    $cards = @((Invoke-PageEvaluate -Expression $CardsExpression) | ConvertFrom-Json | ForEach-Object { $_ } | Select-Object -Unique)
    foreach ($card in $cards) { Add-Secret $card }
    Note ("{0} different progress cards" -f $cards.Count)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'cards'; progressCards = $cards.Count })
    if ($cards.Count -eq 0) { Stop-NotApplicable 'no progress-card on /browse, so no title starts' }
    [array]::Reverse($cards)
    Complete-StepPart -Id '1'

    # 2-5. The titles, from the end of the list.
    $visited = 0
    foreach ($card in $cards) {
        if (($episodeDone -and $filmDone) -or $visited -ge $MaxTitles) { break }
        $visited++
        Start-StepPart -Id '2'
        Note ("=== 2. title {0} ===" -f $visited)
        $mark = @(Get-Playback -App $app).Count
        Open-Path -Path "/watch/$card"
        $fact = Wait-PlayingFact -App $app -Mark $mark
        if ($null -eq $fact) {
            $model = Get-Model
            # `soleType` too: a playing title with one entry of a known type and no fact is a miss also when the session API is gone.
            $wouldReport = $null -ne $model -and (@('movie', 'show') -ccontains $model.type -or @('movie', 'show') -ccontains $model.soleType) -and $model.video -eq $true -and $model.paused -eq $false
            Note ("title {0}: no fact in {1} s, model type known and video playing: {2}" -f $visited, $FactSeconds, $wouldReport)
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'title'; visited = $visited; fact = $false; videoPlayingWithModel = $wouldReport })
            if ($wouldReport) { Problem "title ${visited}: no pagePlayback within ${FactSeconds}s while the video plays and the model is known" }
            [void](Invoke-Probe -Expression $PauseExpression -Step 'no-fact-pause')
            Go-Browse -App $app
            Complete-StepPart -Id '2'
            continue
        }
        $kind = [string]$fact.first.data.kind
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'title'; visited = $visited; fact = $true; kind = $kind; firstDurationKnown = $fact.firstDurationKnown })
        Note ("title {0}: {1}, duration known in the first fact: {2}" -f $visited, $kind, $fact.firstDurationKnown)
        if ($null -eq $fact.known) { Problem "title ${visited}: no fact with duration > 0 after the next heartbeat" }

        $model = Get-Model
        $alreadyKnown = ($kind -ceq 'episode' -and $episodeDone) -or ($kind -ceq 'film' -and $filmDone)
        $start = [double]$fact.first.data.position
        $length = if ($null -ne $model -and $null -ne $model.d) { [double]$model.d } else { [double]$fact.first.data.duration }
        # The end of an episode starts the next one on its own after 5-10 s, on the real account.
        $tooLate = $kind -ceq 'episode' -and ($length - $start) -lt ($PlaySeconds + 60)
        # A first fact without a duration can also have position 0, and Restore-Position would send the real account there.
        $unknownStart = $kind -ceq 'episode' -and -not $fact.firstDurationKnown
        if ($alreadyKnown -or $tooLate -or $unknownStart -or $null -eq $fact.known) {
            Note ("title {0}: skipped, already known {1}, too close to its end {2}, start position unknown {3}" -f $visited, $alreadyKnown, $tooLate, $unknownStart)
            [void](Invoke-Probe -Expression $PauseExpression -Step 'skip-pause')
            Go-Browse -App $app
            Complete-StepPart -Id '2'
            continue
        }

        if ($kind -ceq 'film') { Complete-StepPart -Id '2'; Start-StepPart -Id '5' }
        Test-Fact -Fact $fact.known -Kind $kind -Step "fact-$kind"
        if ($kind -ceq 'film') {
            $filmDone = $true
            [void](Invoke-Probe -Expression $PauseExpression -Step 'film-pause')
            Go-Browse -App $app
            Complete-StepPart -Id '5'
            continue
        }

        # 3. Only the episode plays longer, and it goes back to where it started.
        $episodeDone = $true
        Complete-StepPart -Id '2'; Start-StepPart -Id '3'
        Note '=== 3. play, pause, resume ==='
        $videoId = [string]$fact.known.data.videoId
        try { Test-Playing -App $app -Mark $mark -VideoId $videoId }
        finally { Restore-Position -Start $start }
        Complete-StepPart -Id '3'; Start-StepPart -Id '4'
        Note '=== 4. final fact ==='
        $finalFound = Measure-FinalFact -App $app
        Go-Browse -App $app
        Complete-StepPart -Id '4'
    }

    if (-not $episodeDone) { $script:notApplicable = 'no card of a series with room to play and a known start position among the progress cards, so the facts of an episode did not run' }
    if (-not $filmDone) {
        $missing = 'no card of a film among the progress cards, so the film part does not apply'
        $script:notApplicable = if ($script:notApplicable.Length -gt 0) { $script:notApplicable + '; ' + $missing } else { $missing }
    }
    if ($script:notApplicable.Length -gt 0) { Note ("not applicable: {0}" -f $script:notApplicable) }
    if (-not $episodeDone) { foreach ($id in '2', '3', '4') { $stepResults[$id] = 'NOT-APPLICABLE:no-content' } }
    if (-not $filmDone) { $stepResults['5'] = 'NOT-APPLICABLE:no-content' }

    Start-StepPart -Id '6'
    # 6. The verdict on the log and Home.
    Note '=== 6. log and Home ==='
    Assert-NoLimit -App $app
    Set-Front -Handle $window
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() })) { Problem 'the app window is not in the foreground at the end' }
    $changes = (Get-Count -App $app -Msg 'appStateChanged') - $changesMark
    if ($changes -ne 0) { Problem "$changes appStateChanged entries while facts arrived, expected 0" }
    Start-Sleep -Milliseconds 300
    Note 'injected home'
    Send-Key -Vk $vks['home']
    if (-not (Wait-For -Seconds 5 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'appStateChanged' | Select-Object -Skip ($changesMark + $changes) | Where-Object { $_.data.appId -eq $AppId -and ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() -eq 'foreground>background' }).Count -ge 1 })) { Problem 'Home: no appStateChanged foreground>background within 5 s' }
    # The loop handles the queue on its own thread.
    [void](Wait-For -Seconds 5 -Condition { (Get-Count -App $app -Msg 'pagePlayback') -eq (Get-Count -App $app -Msg 'pagePlaybackHandled') })
    Start-Sleep -Milliseconds 500

    $all = @(Get-RunEntries -ProcessId $app.Id)
    $facts = @($all | Where-Object { $_.msg -ceq 'pagePlayback' })
    $handled = @($all | Where-Object { $_.msg -ceq 'pagePlaybackHandled' })
    $rejected = @($all | Where-Object { $_.msg -ceq 'pageMessageRejected' }).Count
    foreach ($entry in $facts) { foreach ($value in @($entry.data.title, $entry.data.videoId, $entry.data.seriesId)) { Add-Secret $value } }
    if ($facts.Count -ne $handled.Count) { Problem "pagePlayback x$($facts.Count), pagePlaybackHandled x$($handled.Count)" }
    if ($rejected -ne 0) { Problem "pageMessageRejected x$rejected" }
    # The level and name only: `data` can hold a title, and problems go to measurements.jsonl. The full entry is in the app log.
    foreach ($entry in @($all | Where-Object { $_.level -in @('warn', 'error') -and $allowed -notcontains $_.msg })) {
        Problem ("unexpected log {0}: {1}" -f $entry.level, $entry.msg)
    }
    Note ("pagePlayback {0}, pagePlaybackHandled {1}, pageMessageRejected {2}, states [{3}]" -f $facts.Count, $handled.Count, $rejected, (@($facts | ForEach-Object { $_.data.state }) -join ', '))
    $summary = [ordered]@{ visited = $visited; episode = $episodeDone; film = $filmDone; finalFact = $finalFound; pagePlayback = $facts.Count; pagePlaybackHandled = $handled.Count; rejected = $rejected; appStateChangedByFacts = $changes; states = @($facts | ForEach-Object { $_.data.state }) }
    Complete-StepPart -Id '6'
}
catch {
    if ($script:stepOpen.Length -gt 0 -and $problems.Count -gt $script:partAt) { [void]$stepsFailed.Add($script:stepOpen) }
    $stoppedNotApplicable = $_.Exception.Message.StartsWith('not applicable:')
    # Stop-NotApplicable leaves through here with its reason; anything else is a failure, also after a part that did not apply.
    if (-not $_.Exception.Message.StartsWith('not applicable:')) { $problems.Add('run aborted: ' + $_.Exception.Message) }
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

# The scan names no value: the evidence is what must stay free of them, and so does the console.
function Test-Leak {
    param([string]$Text)
    foreach ($secret in $secrets) {
        $escaped = ($secret | ConvertTo-Json -Compress).Trim('"')
        if ($Text.Contains($secret) -or $Text.Contains($escaped)) { return $true }
    }
    return $false
}

$summaryRecord = [ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary'; notApplicable = $script:notApplicable; problems = @($problems); results = $summary }
$written = if (Test-Path -LiteralPath $evidenceJsonl) { [System.IO.File]::ReadAllText($evidenceJsonl, $utf8) } else { '' }
if (Test-Leak -Text ($written + ($summaryRecord | ConvertTo-Json -Compress -Depth 8))) {
    [void]$stepsFailed.Add('6')
    $problems.Add('measurements.jsonl holds a title or an id that the run read')
    $summaryRecord.problems = @($problems)
    $summaryRecord.results = $null
}
Add-Jsonl -Record $summaryRecord
Write-RunSteps -Results $stepResults -Failed $stepsFailed -Done $stepsDone -Open $script:stepOpen -StopText $(if ($stoppedNotApplicable) { $script:notApplicable } else { '' }) -Ledger $stepLedger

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

Write-Host 'VERDICT PASS: facts playback of an episode and a film reached the host and the Orchestrator in the AD-7 shape, at the AD-7 rhythm, with no rejected message and no change of the state of the app.' -ForegroundColor Green
exit 0
