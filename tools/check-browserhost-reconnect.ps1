<#
.SYNOPSIS
    Story 6.3 check: a lost CDP page target with a live Edge ends in `cdpLost` -> `Failed` after cdpReconnectTimeout,
    and Home keeps returning to the shell before and after the limit.

.DESCRIPTION
    Starts the published MediaStation WITHOUT the dev harness and with a generated `apps.json` holding one web tile
    (the real file is copied and put back in `finally`). Then:
      1. injects OK on the shell and waits for `appWindowAttached`, `cdpConnected` and `pageHello`;
      2. takes the host's page target from `/json/list` (the only `page` target), opens a second target first
         (`PUT /json/new?about:blank`, fallback browser-level `Target.createTarget`) so Edge stays alive, and closes
         the original one (`/json/close/<id>`);
      3. expects `cdpClosed` (with `timeoutSeconds`), injects Home before the limit: the MediaStation shell must be
         foreground within 2 s;
      4. expects `cdpLost` at cdpReconnectTimeout (+-2 s after `cdpClosed`), `cdpLostHandled` with `state: failed`, no
         `cdpReconnected`, no `processExited`, the browser root still alive; injects Home again: shell foreground
         within 2 s.
    Screenshots before and after the limit plus `measurements.jsonl` go to `logs\browserhost-reconnect-evidence-<ts>`.
    The verdict also requires no `warn`/`error` in the run except `appIconMissing`, `cdpLost`, the warn `appStateChanged` to `failed` (ticket 11.4,
    DW-175; found by `data.to`) and one `pagePauseDropped` with its
    `pauseResolved {outcome: dropped, reason: noChannel}`, because Home before the limit sends `pause` with no channel (AD-14). MediaStation and
    the Edge tree are closed at the end. Exit code 0 = PASS, 1 = FAIL, 2 = could not run (MediaStation.exe or a publish asset missing; foreground.lock still held, MediaStation already running, a browser already on the profile, or the CDP port already listening; DW-185, DW-258).

    The recovery path (socket drop with the target still there) needs an elevated TCP reset and is covered by the
    BrowserHost unit tests and the connector test on a real loopback socket.

    Steps (AD-22): `$Steps` is `1` to `4` (the numbered items above) and `log` (the allowed `warn`/`error` entries, the single
    `pagePauseDropped` and `pauseResolved`, and no `processExited` in the whole run), then `cleanup` (the end of the run (the final `finally` block): a problem that the block adds gives this step FAIL and changes no other step). The run prints one
    `STEP <id> PASS|FAIL|COULD-NOT-RUN` line for each step, before the `FAIL (<n> problems)` or `PASS:` line and before the `Evidence:` line.
    A run that ends early prints the lines it lacks: the step at work gets FAIL (after `run aborted`), each other step COULD-NOT-RUN
    (with the reason `lock` while foreground.lock is held). `cleanup` has its own result when the run reached the final `finally` block. tools/coverage-map.json has an item for each step.

.PARAMETER Service
    The `service` of the generated tile (default `netflix`); the published `page\drivers\<service>\manifest.json` must
    exist. The e2e suite (`check-browserhost-e2e.ps1`) passes its test-only sample driver here.

.PARAMETER EvidenceDir
    The evidence folder (default `logs\browserhost-reconnect-evidence-<ts>`).

.PARAMETER LockWaitMinutes
    How long to wait for foreground.lock of the pause measurement before the run (default 240); a lock still held
    then stops the run with "VERDICT could not run", exit 2 (AGENTS.md, DW-143).

.PARAMETER SelfTest
    Runs this script as a child for each missing prerequisite (no MediaStation.exe, no page\runtime.js, no driver manifest)
    in a temp folder and checks exit 2 and the `VERDICT could not run` line (DW-258). For each of these runs a second case,
    `steps: <the same name>`, checks that the output of the child has exactly one `STEP <id> FAIL` line for each step, in the
    order of `$Steps` and before the `VERDICT` line (AD-22). Each case prints one `CASE PASS|FAIL <case>` line (Write-CaseResult).
    It starts no app and no browser, and exits 0 when every case passes.

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-reconnect.ps1
#>
param(
    [string]$AppId = 'netflix',
    [ValidateRange(9220, 9239)][int]$CdpPort = 9224,
    [string]$MediaStation = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [ValidateRange(10, 120)][int]$HelloSeconds = 45,
    [ValidateRange(5, 600)][int]$ReconnectTimeoutSeconds = 30,
    [ValidateRange(1, 25)][int]$HomeBeforeLimitSeconds = 10,
    [string]$Service = 'netflix',
    [string]$EvidenceDir = '',
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240,
    [switch]$SelfTest,
    [switch]$Manual
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking

# The steps of the live run, in order (AD-22): the run prints one STEP line for each, and tools/coverage-map.json has an item for each.
$Steps = @('1', '2', '3', '4', 'log', 'cleanup')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }

Set-ChecksPSModulePath

if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $repoRoot = Split-Path -Parent $PSScriptRoot
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
}

if (-not ('BrowserReconnect.Native' -as [type])) {
    Add-Type -Namespace BrowserReconnect -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
[DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
[DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
'@
}

$native = [BrowserReconnect.Native]
# Physical pixels: without DPI awareness a scaled TV output gives logical metrics and the screenshot shows only a corner.
[void]$native::SetProcessDPIAware()
$problems = New-Object System.Collections.Generic.List[string]
$stepRecord = New-StepRecord -Problems $problems
$allowedWarnings = @('appIconMissing', 'cdpLost', 'pagePauseDropped', 'pauseResolved')
$profileDir = Join-Path $env:LOCALAPPDATA ('MediaStation\profiles\' + $AppId)
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('browserhost-reconnect-evidence-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')) } else { $EvidenceDir }
$evidenceJsonl = Join-Path $evidenceDir 'measurements.jsonl'
$lockPath = Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'
Set-CheckContext -LogsDir $LogsDir -EvidenceDir $evidenceDir -EvidenceJsonl $evidenceJsonl -LockPath $lockPath -LockWaitMinutes $LockWaitMinutes `
    -OnProblem { param($Message) $problems.Add($Message) } -Foreground { Get-ForegroundPid } -ProfileProcesses { Get-ProfileProcesses -ProfileDir $profileDir }
$appsPath = Join-Path (Join-Path $env:LOCALAPPDATA 'MediaStation\config') 'apps.json'
$backupPath = $appsPath + '.restore-bak'
$cdpBase = "http://127.0.0.1:$CdpPort"

function Get-ForegroundPid {
    $window = $native::GetForegroundWindow()
    [uint32]$owner = 0
    [void]$native::GetWindowThreadProcessId($window, [ref]$owner)
    return [ordered]@{ hwnd = $window.ToInt64(); pid = [int]$owner }
}

function New-CdpClient {
    # Without a proxy: CDP lives on loopback only.
    $client = New-Object System.Net.WebClient
    $client.Proxy = $null
    return $client
}

function Get-PageTargets {
    $client = New-CdpClient
    try { $json = $client.DownloadString("$cdpBase/json/list") } finally { $client.Dispose() }
    return @(($json | ConvertFrom-Json) | Where-Object { $_.type -eq 'page' -and -not ([string]$_.url).StartsWith('devtools://') })
}

function Invoke-BrowserCdp {
    # One call on the browser-level target (/json/version), used only when /json/new is not available.
    param([string]$Method, [hashtable]$Params)
    $client = New-CdpClient
    try { $version = $client.DownloadString("$cdpBase/json/version") | ConvertFrom-Json } finally { $client.Dispose() }
    $socket = New-Object System.Net.WebSockets.ClientWebSocket
    $socket.Options.Proxy = $null
    $cts = New-Object System.Threading.CancellationTokenSource 10000
    try {
        $socket.ConnectAsync([Uri]$version.webSocketDebuggerUrl, $cts.Token).GetAwaiter().GetResult()
        $bytes = [System.Text.Encoding]::UTF8.GetBytes((@{ id = 1; method = $Method; params = $Params } | ConvertTo-Json -Compress -Depth 5))
        $socket.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $cts.Token).GetAwaiter().GetResult()
        $buffer = New-Object byte[] 65536
        $result = $socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $cts.Token).GetAwaiter().GetResult()
        return ([System.Text.Encoding]::UTF8.GetString($buffer, 0, $result.Count) | ConvertFrom-Json)
    }
    finally { $socket.Abort(); $socket.Dispose(); $cts.Dispose() }
}

$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]'

function Write-MissingSteps {
    # A run that ends early still gives every declared step its line (AD-22), by the rule of Write-UnfinishedSteps in the module: -InProgress (the step at work,
    # '' for none) FAIL, each other step without a line COULD-NOT-RUN with -Reason ('lock' or 'busy'), or FAIL when there is no -Reason. After a full run it writes nothing.
    # -Except is a step that has its own line later (cleanup, the finally block).
    param([string]$InProgress = '', [string]$Reason = '', [string]$Except = '')
    Write-UnfinishedSteps -Steps @($Steps | Where-Object { $_ -cne $Except }) -Ledger $stepLedger -InProgress $InProgress -Reason $Reason
}

function Stop-CouldNotRun {
    # Every "could not run" of this script ends here: the missing STEP lines, then the VERDICT line, then exit 2.
    param([string]$Reason, [string]$StepReason = '')
    Write-MissingSteps -InProgress '' -Reason $StepReason
    Write-Host "VERDICT could not run: $Reason"
    exit 2
}

function Invoke-SelfTest {
    # DW-258: every missing prerequisite of this script is "could not run" (exit 2, a VERDICT line with the reason), never a throw
    # (exit 1 reads as FAIL). Each case runs this script as a child of this edition with LOCALAPPDATA, -LogsDir and -MediaStation
    # in a temp folder; the child stops before the lock wait, so no app, no browser and no config of the user is touched.
    # AD-22: the same child run gives a second case, `steps: <case>`: one STEP FAIL line for each step, in order, before the VERDICT line.
    # Every case prints one CASE line (Write-CaseResult); one ledger for the run, so a case name cannot be printed twice.
    $ErrorActionPreference = 'Continue'
    $caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    $temp = Join-Path ([System.IO.Path]::GetTempPath()) ('check-browserhost-reconnect-selftest-' + [Guid]::NewGuid().ToString('N'))
    $pub = Join-Path $temp 'pub'
    $drivers = Join-Path $pub 'page\drivers\netflix'
    $pubExe = Join-Path $pub 'MediaStation.exe'
    $edition = (Get-Process -Id $PID).Path
    $self = $PSCommandPath
    $savedLocalAppData = $env:LOCALAPPDATA
    function Invoke-Case {
        param([string]$Case, [string]$Media, [string[]]$More, [string]$Reason)
        $out = @(& $edition -NoProfile -ExecutionPolicy Bypass -File $self -Manual -MediaStation $Media -LogsDir (Join-Path $temp 'logs') @More 2>&1 | ForEach-Object { [string]$_ })
        $code = $LASTEXITCODE
        $lines = @($out | Where-Object { $_ -like "VERDICT could not run: $Reason*" })
        $bad = 0
        if ($code -eq 2 -and $lines.Count -eq 1) { Write-CaseResult -Name $Case -Result PASS -Ledger $caseLedger }
        else { Write-CaseResult -Name $Case -Result FAIL -Detail "exit $code, output [$($out -join ' | ')]" -Ledger $caseLedger; $bad++ }
        $stepLines = @($out | Where-Object { $_.StartsWith('STEP ', [StringComparison]::Ordinal) })
        # A missing build or Edge has the result of its reason (AD-22, ticket 6.23); the other missing files have no reason of the list: FAIL.
        $stepWant = if ($Reason -ceq 'MediaStation.exe not found') { 'COULD-NOT-RUN no-build' } elseif ($Reason -ceq 'msedge.exe not found') { 'NOT-APPLICABLE no-hardware:edge' } else { 'FAIL' }
        $expected = @($Steps | ForEach-Object { "STEP $_ $stepWant" })
        $lineProblems = @(Get-StepLineProblems -Lines $out -Steps $Steps)
        $seenVerdict = $false
        $late = $false
        foreach ($line in $out) {
            if ($line.StartsWith('VERDICT ', [StringComparison]::Ordinal)) { $seenVerdict = $true }
            elseif ($seenVerdict -and $line.StartsWith('STEP ', [StringComparison]::Ordinal)) { $late = $true }
        }
        if (($stepLines -join "`n") -ceq ($expected -join "`n") -and $seenVerdict -and -not $late -and $lineProblems.Count -eq 0) { Write-CaseResult -Name "steps: $Case" -Result PASS -Ledger $caseLedger }
        else {
            Write-CaseResult -Name "steps: $Case" -Result FAIL -Detail "STEP lines [$($stepLines -join ' | ')], expected [$($expected -join ' | ')], VERDICT seen $seenVerdict, a STEP line after it $late, STEP line problems [$($lineProblems -join '; ')]" -Ledger $caseLedger
            $bad++
        }
        return $bad
    }
    $failed = 0
    try {
        [void](New-Item -ItemType Directory -Path $drivers -Force)
        $env:LOCALAPPDATA = $temp
        $failed += Invoke-Case 'no MediaStation.exe' (Join-Path $temp 'missing.exe') @() 'MediaStation.exe not found'
        Set-Content -LiteralPath $pubExe -Value ''
        $failed += Invoke-Case 'no page\runtime.js' $pubExe @() 'the publish has no page\runtime.js'
        Set-Content -LiteralPath (Join-Path $pub 'page\runtime.js') -Value '// stand-in'
        $failed += Invoke-Case 'no driver manifest' $pubExe @() 'the publish has no page\drivers\netflix\manifest.json'
    }
    finally {
        $env:LOCALAPPDATA = $savedLocalAppData
        Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue
    }
    if ($failed -gt 0) { Write-Host "FAILED: $failed case(s)"; exit 1 }
    Write-Host 'All self-test cases passed.'
    exit 0
}

if ($SelfTest) { Invoke-SelfTest }

# A missing prerequisite is "could not run" (exit 2), not a FAIL (DW-258).
if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun -Reason "MediaStation.exe not found: $MediaStation - publish Release first." -StepReason 'no-build' }
foreach ($asset in @('page\runtime.js', "page\drivers\$Service\manifest.json")) {
    if (-not (Test-Path -LiteralPath (Join-Path (Split-Path -Parent $MediaStation) $asset))) { Stop-CouldNotRun -Reason "the publish has no $asset next to MediaStation.exe." }
}
# The pause measurement holds the foreground while foreground.lock is held (AGENTS.md, DW-143); the wait can be long,
# so the checks of what it may find running come after it.
$lockReason = Wait-ForegroundLock
if ($lockReason) { Stop-CouldNotRun -Reason $lockReason -StepReason 'lock' }
if (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun -Reason 'MediaStation is already running; close it and retry.' -StepReason 'busy' }
if ((Get-ProfileProcesses -ProfileDir $profileDir).Count -gt 0) { Stop-CouldNotRun -Reason "A browser already holds $profileDir; close it and retry." -StepReason 'busy' }
if (@(Get-NetTCPConnection -LocalPort $CdpPort -State Listen -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun -Reason "Port $CdpPort is already listening; free it and retry." -StepReason 'busy' }
if (Test-Path -LiteralPath $backupPath) { Move-Item -LiteralPath $backupPath -Destination $appsPath -Force }

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$tile = [ordered]@{ type = 'web'; id = $AppId; category = 'video'; title = 'Netflix'; icon = "$AppId.png"; service = $Service; browser = 'edge'; cdpPort = $CdpPort }
$app = $null
try {
    Start-StepPart -Id '1'
    Copy-Item -LiteralPath $appsPath -Destination $backupPath -Force
    Set-Content -LiteralPath $appsPath -Value (@{ apps = @($tile) } | ConvertTo-Json -Depth 5) -Encoding UTF8
    Remove-Item Env:\MEDIASTATION_DEV_HARNESS -ErrorAction SilentlyContinue

    $app = Start-Process -FilePath $MediaStation -PassThru
    Note ("MediaStation pid {0}" -f $app.Id)
    if (-not (Wait-For -Seconds 30 -Condition { $app.Refresh(); $app.MainWindowHandle -ne 0 })) { throw 'MediaStation window did not appear within 30s.' }
    if (-not (Wait-For -Seconds 30 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'snapshotPublished').Count -ge 1 })) { throw 'No snapshotPublished within 30s.' }
    if (@(Get-RunEntries -ProcessId $app.Id -Msg 'browserHostEnabled').Count -ne 1) { $problems.Add('no browserHostEnabled entry: BrowserHost is not wired') }
    if (@(Get-RunEntries -ProcessId $app.Id -Msg 'devHarnessEnabled').Count -ne 0) { $problems.Add('dev harness is enabled') }

    $shell = [IntPtr]$app.MainWindowHandle
    $managed = @(Get-RunEntries -ProcessId $app.Id -Msg 'managedShell') | Select-Object -Last 1
    if ($null -ne $managed) { $shell = [IntPtr]([int64]$managed.data.hwnd) }

    # 1. Start the tile and wait for the page's hello.
    Start-Sleep -Seconds 2
    Set-Front -Handle $shell
    Start-Sleep -Milliseconds 800
    Note 'injected OK'
    Send-Key -Vk 0x0D

    if (-not (Wait-For -Seconds 30 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached').Count -ge 1 })) { throw 'No appWindowAttached within 30s.' }
    $attached = @(Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached')[0]
    $window = [IntPtr]([int64]$attached.data.hwnd)
    $rootPid = [int]$attached.data.rootPid
    Note ("appWindowAttached hwnd=0x{0:X} rootPid={1}" -f $window.ToInt64(), $rootPid)
    if (-not (Wait-For -Seconds 20 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'cdpConnected').Count -ge 1 })) { throw 'No cdpConnected within 20s.' }
    if (-not (Wait-For -Seconds $HelloSeconds -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'pageHello').Count -ge 1 })) { throw "No pageHello within ${HelloSeconds}s." }
    Note ('pageHello ' + (@(Get-RunEntries -ProcessId $app.Id -Msg 'pageHello')[0].data | ConvertTo-Json -Compress))
    Write-StepResult -Id '1' -Result (Get-StepPartResult -Id '1') -Ledger $stepLedger

    # 2. The host's target is the only page target; open a second one first so Edge stays alive, then close it.
    Start-StepPart -Id '2'
    $pages = @(Get-PageTargets)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'targets-before'; targets = @($pages | ForEach-Object { [ordered]@{ id = $_.id; url = $_.url } }) })
    if ($pages.Count -ne 1) { throw "Expected exactly one page target before the drop, found $($pages.Count)." }
    $original = $pages[0]
    Note ("host target id={0} url={1}" -f $original.id, $original.url)

    $opened = 'json/new'
    try {
        $client = New-CdpClient
        try { [void]$client.UploadString("$cdpBase/json/new?about:blank", 'PUT', '') } finally { $client.Dispose() }
    }
    catch {
        Note ("PUT /json/new failed ({0}); falling back to Target.createTarget" -f $_.Exception.Message)
        $opened = 'Target.createTarget'
        $created = Invoke-BrowserCdp -Method 'Target.createTarget' -Params @{ url = 'about:blank' }
        if ($null -eq $created.result.targetId) { throw ('Target.createTarget failed: ' + ($created | ConvertTo-Json -Compress -Depth 5)) }
    }
    if (-not (Wait-For -Seconds 10 -Condition { @(Get-PageTargets | Where-Object { $_.id -ne $original.id }).Count -ge 1 })) { throw 'The second page target did not appear.' }
    Note ("second target opened via $opened")

    $client = New-CdpClient
    try { $closeReply = $client.DownloadString("$cdpBase/json/close/$($original.id)") } finally { $client.Dispose() }
    $closedUtc = [DateTimeOffset]::UtcNow
    Note ("closed host target: $closeReply")
    $after = @(Get-PageTargets)
    Add-Jsonl -Record ([ordered]@{ utc = $closedUtc.ToString('o'); stage = 'target-closed'; opened = $opened; closedId = $original.id; targets = @($after | ForEach-Object { [ordered]@{ id = $_.id; url = $_.url } }) })
    Write-StepResult -Id '2' -Result (Get-StepPartResult -Id '2') -Ledger $stepLedger

    # 3. cdpClosed, then Home before the limit.
    Start-StepPart -Id '3'
    if (-not (Wait-For -Seconds 10 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'cdpClosed').Count -ge 1 })) { throw 'No cdpClosed within 10s of closing the target.' }
    $cdpClosed = @(Get-RunEntries -ProcessId $app.Id -Msg 'cdpClosed')[0]
    $closedTs = [DateTimeOffset]::Parse($cdpClosed.ts)
    Note ('cdpClosed ' + ($cdpClosed.data | ConvertTo-Json -Compress))
    if ([double]$cdpClosed.data.timeoutSeconds -ne $ReconnectTimeoutSeconds) { $problems.Add("cdpClosed timeoutSeconds=$($cdpClosed.data.timeoutSeconds), expected $ReconnectTimeoutSeconds") }

    $homeAt = $closedTs.AddSeconds($HomeBeforeLimitSeconds)
    while ([DateTimeOffset]::UtcNow -lt $homeAt) { Start-Sleep -Milliseconds 100 }
    if (@(Get-RunEntries -ProcessId $app.Id -Msg 'cdpLost').Count -ne 0) { $problems.Add('cdpLost before the Home that should precede the limit') }
    Note 'injected Home (before the limit)'
    $homeSent = [DateTimeOffset]::UtcNow
    Send-Key -Vk 0x24 -Extended $true
    $shellBefore = Wait-For -Seconds 2 -Condition { (Get-ForegroundPid).pid -eq $app.Id }
    $shellBeforeMs = [int]([DateTimeOffset]::UtcNow - $homeSent).TotalMilliseconds
    Start-Sleep -Milliseconds 500
    $before = Save-Evidence -PassThru -Stage 'before-limit' -Window $window -Extra @{ shellForegroundWithin2s = $shellBefore; shellForegroundMs = $shellBeforeMs }
    Note ("before limit: shell foreground={0} ({1} ms), foreground pid={2}" -f $shellBefore, $shellBeforeMs, $before.foreground.pid)
    if (-not $shellBefore) { $problems.Add('shell is not foreground within 2 s of Home before the limit') }
    Write-StepResult -Id '3' -Result (Get-StepPartResult -Id '3') -Ledger $stepLedger

    # 4. cdpLost at the limit, Failed in the Orchestrator, Edge still alive; Home again.
    Start-StepPart -Id '4'
    if (-not (Wait-For -Seconds ($ReconnectTimeoutSeconds + 10) -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'cdpLostHandled').Count -ge 1 })) { throw 'No cdpLostHandled within the limit + 10 s.' }
    $lost = @(Get-RunEntries -ProcessId $app.Id -Msg 'cdpLost')
    $handled = @(Get-RunEntries -ProcessId $app.Id -Msg 'cdpLostHandled')
    if ($lost.Count -ne 1) { $problems.Add("cdpLost x$($lost.Count), expected 1") }
    if ($handled.Count -ne 1) { $problems.Add("cdpLostHandled x$($handled.Count), expected 1") }
    $lostAfter = if ($lost.Count -ge 1) { ([DateTimeOffset]::Parse($lost[0].ts) - $closedTs).TotalSeconds } else { -1 }
    Note ("cdpLost {0} after {1:N2} s; cdpLostHandled {2}" -f ($lost[0].data | ConvertTo-Json -Compress), $lostAfter, ($handled[0].data | ConvertTo-Json -Compress))
    if ([Math]::Abs($lostAfter - $ReconnectTimeoutSeconds) -gt 2) { $problems.Add(("cdpLost {0:N2} s after cdpClosed, expected {1} +- 2 s" -f $lostAfter, $ReconnectTimeoutSeconds)) }
    if ($handled.Count -ge 1 -and $handled[0].data.state -ne 'failed') { $problems.Add("cdpLostHandled state=$($handled[0].data.state), expected failed") }
    if (@(Get-RunEntries -ProcessId $app.Id -Msg 'cdpReconnected').Count -ne 0) { $problems.Add('cdpReconnected logged although the target is gone') }
    $rootAlive = $null -ne (Get-Process -Id $rootPid -ErrorAction SilentlyContinue)
    if (-not $rootAlive) { $problems.Add('browser root exited; the check needs a live process') }

    Start-Sleep -Seconds 1
    $limit = Save-Evidence -PassThru -Stage 'after-limit' -Window $window -Extra @{ cdpLostAfterSeconds = $lostAfter; rootAlive = $rootAlive; handledState = $handled[0].data.state }
    Note ("after limit: foreground pid={0} (MediaStation {1}) rootAlive={2}" -f $limit.foreground.pid, $app.Id, $rootAlive)
    if ($limit.foreground.pid -ne $app.Id) { $problems.Add('shell is not foreground after the limit') }

    Note 'injected Home (after the limit)'
    $homeSent = [DateTimeOffset]::UtcNow
    Send-Key -Vk 0x24 -Extended $true
    $shellAfter = Wait-For -Seconds 2 -Condition { (Get-ForegroundPid).pid -eq $app.Id }
    $shellAfterMs = [int]([DateTimeOffset]::UtcNow - $homeSent).TotalMilliseconds
    Start-Sleep -Milliseconds 500
    $afterHome = Save-Evidence -PassThru -Stage 'after-limit-home' -Window $window -Extra @{ shellForegroundWithin2s = $shellAfter; shellForegroundMs = $shellAfterMs }
    Note ("after limit Home: shell foreground={0} ({1} ms), foreground pid={2}" -f $shellAfter, $shellAfterMs, $afterHome.foreground.pid)
    if (-not $shellAfter) { $problems.Add('shell is not foreground within 2 s of Home after the limit') }
    Write-StepResult -Id '4' -Result (Get-StepPartResult -Id '4') -Ledger $stepLedger

    # Step log: the log of the whole run.
    Start-StepPart -Id 'log'
    $entries = @(Get-RunEntries -ProcessId $app.Id)
    $badLevel = @($entries | Where-Object { $_.level -in @('warn', 'error') -and $allowedWarnings -notcontains $_.msg -and -not (Test-FailedStateEntry -Entry $_) })
    foreach ($entry in $badLevel) { $problems.Add("log $($entry.level): $($entry.msg) $($entry.data | ConvertTo-Json -Compress -Depth 4)") }
    # Home before the limit, in the outage: the only `pause` of the run, and it has no channel. After the limit the tile is `failed`, so no second one goes.
    $pauseDrops = @($entries | Where-Object { $_.msg -ceq 'pagePauseDropped' })
    if ($pauseDrops.Count -ne 1 -or $pauseDrops[0].data.reason -cne 'noChannel') { $problems.Add("pagePauseDropped x$($pauseDrops.Count), expected one with reason noChannel") }
    $pauseResolved = @($entries | Where-Object { $_.msg -ceq 'pauseResolved' })
    if ($pauseResolved.Count -ne 1 -or $pauseResolved[0].data.outcome -cne 'dropped') { $problems.Add("pauseResolved x$($pauseResolved.Count), expected one with outcome dropped") }
    $exited = @($entries | Where-Object { $_.msg -eq 'processExited' }).Count
    if ($exited -ne 0) { $problems.Add("processExited x$exited, expected 0") }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'log'; cdpClosed = $cdpClosed; cdpLost = $lost; cdpLostHandled = $handled; cdpLostAfterSeconds = $lostAfter })
    Write-StepResult -Id 'log' -Result (Get-StepPartResult -Id 'log') -Ledger $stepLedger
}
catch {
    $problems.Add('run aborted: ' + $_.Exception.Message)
}
finally {
    # Step cleanup (AD-22) counts the problems of this block only.
    Add-StepBegin -Id 'cleanup'
    Invoke-RunCleanup -Actions @(
        {
            if ($null -ne $app) {
                [void]$app.CloseMainWindow()
                if (-not $app.WaitForExit(8000)) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
            }
        },
        {
            Stop-Profile
        },
        {
            if (Test-Path -LiteralPath $backupPath) { Move-Item -LiteralPath $backupPath -Destination $appsPath -Force }
        }
    )
}

# A run that stopped in a step still gives every step its line: the step at work FAIL, the rest FAIL too (no reason is known).
Write-MissingSteps -InProgress $stepRecord.Open -Except 'cleanup'
Write-StepResult -Id 'cleanup' -Result (Get-StepPartResult -Id 'cleanup') -Ledger $stepLedger
Write-Host ''
Write-Host ('Evidence: ' + $evidenceDir)
if ($problems.Count -gt 0) {
    Write-Host ('FAIL ({0} problems)' -f $problems.Count) -ForegroundColor Red
    $problems | ForEach-Object { Write-Host ('  - ' + $_) }
    exit 1
}

Write-Host 'PASS: a lost page target with a live Edge ends in cdpLost -> Failed at cdpReconnectTimeout; Home shows the shell before and after the limit.' -ForegroundColor Green
