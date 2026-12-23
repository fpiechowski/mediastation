<#
.SYNOPSIS
    Story 6.2 check: a web tile starts Edge through the real BrowserHost (kiosk, raw CDP on loopback, page hello).

.DESCRIPTION
    Starts the published MediaStation WITHOUT the dev harness and with a generated `apps.json` holding one web tile
    (the real file is copied and put back in `finally`). Then:
      1. injects OK on the shell: the log must have `appLaunch` (args with `--kiosk` and `--remote-debugging-port=<port>`,
         without `--remote-allow-origins`), `appWindowAttached`, `cdpConnected` and `pageHello` with `webdriver=false`;
         the Edge window must be foreground and cover its monitor;
      2. checks the browser: TCP port <port> listens only on 127.0.0.1 and the WMI command line has no
         `--remote-allow-origins`;
      3. (story 6.6) injects F5 into the foreground Edge: a new `pageHello` (fresh PageRuntime of the new document)
         must arrive within 15 s;
      4. injects Home: the MediaStation shell must be foreground, the Edge window IsIconic and IsWindowVisible (no SW_HIDE);
      5. re-entry, 3 cycles: shell to the front, injected OK, a new `windowCommand` ActivateWindow; the window must be
         foreground, not iconic, with the geometry of the after-start record and covering its monitor (`re-entry` records in
         `measurements.jsonl`); then injected Home: minimized and visible again.
    Before the start it checks that the published `page\runtime.js` begins with the esbuild bundle banner and records
    its SHA256. Screenshots after start and after Home plus `measurements.jsonl` go to
    `logs\browserhost-tracer-evidence-<ts>`.
    The verdict also requires no `warn`/`error` in the run except `appIconMissing`. MediaStation and the Edge tree are
    closed at the end. Exit code 0 = PASS, 1 = FAIL, 2 = could not run (MediaStation.exe or a publish asset missing; foreground.lock still held, MediaStation already running, a browser already on the profile, or the CDP port already listening; DW-185, DW-258).

    Steps (AD-22): `$Steps` is `runtime` (the banner check before the start), `1` to `5` (the numbered items above) and `log` (no
    `warn`/`error` except the allowed one and no `processExited` in the whole run), then `cleanup` (the end of the run (the final `finally` block): a problem that the block adds gives this step FAIL and changes no other step). The run prints one `STEP <id> PASS|FAIL|COULD-NOT-RUN`
    line for each step, before the `VERDICT`, `FAIL (<n> problems)` or `PASS:` line and before the `Evidence:` line. A run that ends early
    prints the lines it lacks: the step at work gets FAIL (after `run aborted`), each other step COULD-NOT-RUN (with the reason `lock` while
    foreground.lock is held). `cleanup` has its own result when the run reached the final `finally` block. tools/coverage-map.json has an item for each step.

.PARAMETER Service
    The `service` of the generated tile (default `netflix`); the published `page\drivers\<service>\manifest.json` must
    exist and every `pageHello` must carry this service. The e2e suite (`check-browserhost-e2e.ps1`) passes its test-only sample driver here.

.PARAMETER Category
    The `category` of the generated tile (default `video`). With `game` or `audio` the config has no Video tile, so the
    run also proves that the start focus reaches the only tile: otherwise OK starts nothing (DW-48).

.PARAMETER EvidenceDir
    The evidence folder (default `logs\browserhost-tracer-evidence-<ts>`).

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
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-tracer.ps1

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-tracer.ps1 -AppId restore-game -Category game
#>
param(
    [string]$AppId = 'netflix',
    [ValidateSet('video', 'audio', 'game', IgnoreCase = $false)][string]$Category = 'video',
    [ValidateRange(9220, 9239)][int]$CdpPort = 9224,
    [string]$MediaStation = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [ValidateRange(10, 120)][int]$HelloSeconds = 45,
    [string]$Service = 'netflix',
    [string]$EvidenceDir = '',
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240,
    [switch]$SelfTest,
    [switch]$Manual
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking

# The steps of the live run, in order (AD-22): the run prints one STEP line for each, and tools/coverage-map.json has an item for each.
$Steps = @('runtime', '1', '2', '3', '4', '5', 'log', 'cleanup')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }

Set-ChecksPSModulePath

if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $repoRoot = Split-Path -Parent $PSScriptRoot
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
}

if (-not ('BrowserTracer.Native' -as [type])) {
    Add-Type -Namespace BrowserTracer -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
[DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
[DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
[DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
[DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);
[DllImport("user32.dll")] public static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);
[StructLayout(LayoutKind.Sequential)] public struct RECT { public int left, top, right, bottom; }
[StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint flags; }
'@
}

$native = [BrowserTracer.Native]
$problems = New-Object System.Collections.Generic.List[string]
$stepRecord = New-StepRecord -Problems $problems
$allowedWarnings = @('appIconMissing')
$profileDir = Join-Path $env:LOCALAPPDATA ('MediaStation\profiles\' + $AppId)
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('browserhost-tracer-evidence-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')) } else { $EvidenceDir }
$evidenceJsonl = Join-Path $evidenceDir 'measurements.jsonl'
$lockPath = Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'
Set-CheckContext -LogsDir $LogsDir -EvidenceDir $evidenceDir -EvidenceJsonl $evidenceJsonl -LockPath $lockPath -LockWaitMinutes $LockWaitMinutes `
    -OnProblem { param($Message) $problems.Add($Message) } -Foreground { Get-ForegroundPid } -Geometry { param($Window) Get-Geometry -Window $Window } -ProfileProcesses { Get-ProfileProcesses -ProfileDir $profileDir }
$appsPath = Join-Path (Join-Path $env:LOCALAPPDATA 'MediaStation\config') 'apps.json'
$backupPath = $appsPath + '.restore-bak'

function Get-ForegroundPid {
    $window = $native::GetForegroundWindow()
    [uint32]$owner = 0
    [void]$native::GetWindowThreadProcessId($window, [ref]$owner)
    return [ordered]@{ hwnd = $window.ToInt64(); pid = [int]$owner }
}

function Get-Geometry {
    param([IntPtr]$Window)
    $rect = New-Object BrowserTracer.Native+RECT
    if (-not $native::IsWindow($Window) -or -not $native::GetWindowRect($Window, [ref]$rect)) { throw "GetWindowRect failed for $Window" }
    $monitor = $native::MonitorFromWindow($Window, 2)
    $info = New-Object BrowserTracer.Native+MONITORINFO
    $info.cbSize = [Runtime.InteropServices.Marshal]::SizeOf($info)
    if (-not $native::GetMonitorInfo($monitor, [ref]$info)) { throw 'GetMonitorInfo failed.' }
    $covers = ($rect.left -le $info.rcMonitor.left -and $rect.top -le $info.rcMonitor.top -and
        $rect.right -ge $info.rcMonitor.right -and $rect.bottom -ge $info.rcMonitor.bottom)
    return [ordered]@{ hwnd = $Window.ToInt64(); left = $rect.left; top = $rect.top; right = $rect.right; bottom = $rect.bottom; monitorLeft = $info.rcMonitor.left; monitorTop = $info.rcMonitor.top; monitorRight = $info.rcMonitor.right; monitorBottom = $info.rcMonitor.bottom; coversMonitor = $covers }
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
    $temp = Join-Path ([System.IO.Path]::GetTempPath()) ('check-browserhost-tracer-selftest-' + [Guid]::NewGuid().ToString('N'))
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
$runtimePath = Join-Path (Split-Path -Parent $MediaStation) 'page\runtime.js'
$runtimeBanner = '// MediaStation PageRuntime (esbuild IIFE, AD-6)'
$runtimeFirstLine = [System.IO.File]::ReadLines($runtimePath) | Select-Object -First 1
$runtimeHash = (Get-FileHash -LiteralPath $runtimePath -Algorithm SHA256).Hash
# The pause measurement holds the foreground while foreground.lock is held (AGENTS.md, DW-143); the wait can be long,
# so the checks of what it may find running come after it.
$lockReason = Wait-ForegroundLock
if ($lockReason) { Stop-CouldNotRun -Reason $lockReason -StepReason 'lock' }
if (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun -Reason 'MediaStation is already running; close it and retry.' -StepReason 'busy' }
if ((Get-ProfileProcesses -ProfileDir $profileDir).Count -gt 0) { Stop-CouldNotRun -Reason "A browser already holds $profileDir; close it and retry." -StepReason 'busy' }
if (@(Get-NetTCPConnection -LocalPort $CdpPort -State Listen -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun -Reason "Port $CdpPort is already listening; free it and retry." -StepReason 'busy' }
if (Test-Path -LiteralPath $backupPath) { Move-Item -LiteralPath $backupPath -Destination $appsPath -Force }

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
# Step runtime. Story 6.6: the published page\runtime.js is the esbuild IIFE bundle (banner on line 1); its hash identifies the run.
Start-StepPart -Id 'runtime'
$bannerOk = $runtimeFirstLine -eq $runtimeBanner
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'runtime'; category = $Category; path = $runtimePath; firstLine = $runtimeFirstLine; bannerOk = $bannerOk; sha256 = $runtimeHash; bytes = (Get-Item -LiteralPath $runtimePath).Length })
Note ("page\runtime.js sha256={0} banner={1}" -f $runtimeHash, $bannerOk)
if (-not $bannerOk) { $problems.Add("published page\runtime.js does not start with the banner '$runtimeBanner' (first line: '$runtimeFirstLine')") }
Write-StepResult -Id 'runtime' -Result (Get-StepPartResult -Id 'runtime') -Ledger $stepLedger
$tile = [ordered]@{ type = 'web'; id = $AppId; category = $Category; title = 'Netflix'; icon = "$AppId.png"; service = $Service; browser = 'edge'; cdpPort = $CdpPort }
$app = $null
try {
    # Step 1: start, OK, appLaunch, cdpConnected, pageHello, foreground after the start.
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

    Start-Sleep -Seconds 2
    Set-Front -Handle $shell
    Start-Sleep -Milliseconds 800
    Note 'injected OK'
    Send-Key -Vk 0x0D

    if (-not (Wait-For -Seconds 30 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached').Count -ge 1 })) {
        foreach ($f in @(Get-RunEntries -ProcessId $app.Id | Where-Object { $_.level -in @('warn', 'error') })) { Note ('  log {0}: {1}' -f $f.msg, ($f.data | ConvertTo-Json -Compress -Depth 4)) }
        throw 'No appWindowAttached within 30s.'
    }
    $attached = @(Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached')[0]
    $window = [IntPtr]([int64]$attached.data.hwnd)
    $rootPid = [int]$attached.data.rootPid
    Note ("appWindowAttached hwnd=0x{0:X} rootPid={1}" -f $window.ToInt64(), $rootPid)

    $launch = @(Get-RunEntries -ProcessId $app.Id -Msg 'appLaunch')[0]
    if ($null -eq $launch) { $problems.Add('no appLaunch entry') }
    else {
        $launchArgs = @($launch.data.args)
        Note ('appLaunch args: ' + ($launchArgs -join ' '))
        if ($launch.src -ne 'browser') { $problems.Add("appLaunch src is '$($launch.src)', expected 'browser'") }
        if ($launchArgs -notcontains '--kiosk') { $problems.Add('appLaunch args lack --kiosk') }
        if ($launchArgs -notcontains "--remote-debugging-port=$CdpPort") { $problems.Add("appLaunch args lack --remote-debugging-port=$CdpPort") }
        if (@($launchArgs | Where-Object { $_ -like '--remote-allow-origins*' }).Count -gt 0) { $problems.Add('appLaunch args contain --remote-allow-origins') }
    }

    if (-not (Wait-For -Seconds 20 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'cdpConnected').Count -ge 1 })) { $problems.Add('no cdpConnected within 20s') }
    $helloOk = Wait-For -Seconds $HelloSeconds -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'pageHello').Count -ge 1 }
    $hellos = @(Get-RunEntries -ProcessId $app.Id -Msg 'pageHello')
    if (-not $helloOk) { $problems.Add("no pageHello within ${HelloSeconds}s") }
    foreach ($hello in $hellos) {
        Note ('pageHello ' + ($hello.data | ConvertTo-Json -Compress))
        if ($hello.data.webdriver -ne $false) { $problems.Add("pageHello webdriver=$($hello.data.webdriver), expected false") }
        if ($hello.data.service -ne $Service) { $problems.Add("pageHello service=$($hello.data.service)") }
    }

    # Foreground after start: ActivateWindow from the Orchestrator, Edge on top covering the monitor.
    $onTop = Wait-For -Seconds 10 -Condition { $native::GetForegroundWindow() -eq $window }
    Start-Sleep -Seconds 2
    $start = Save-Evidence -PassThru -Stage 'after-start' -Window $window
    Note ("after start: foreground pid={0} onTop={1} covers={2} iconic={3}" -f $start.foreground.pid, $onTop, $start.geometry.coversMonitor, $start.iconic)
    if (-not $onTop) { $problems.Add('Edge window is not foreground after start') }
    if (-not $start.geometry.coversMonitor) { $problems.Add('Edge window does not cover its monitor') }
    if ($start.iconic) { $problems.Add('Edge window is minimized after start') }
    Write-StepResult -Id '1' -Result (Get-StepPartResult -Id '1') -Ledger $stepLedger

    # Step 2: loopback-only listener and command line of the running browser.
    Start-StepPart -Id '2'
    $listeners = @(Get-NetTCPConnection -LocalPort $CdpPort -State Listen -ErrorAction SilentlyContinue)
    $addresses = @($listeners | ForEach-Object { $_.LocalAddress } | Sort-Object -Unique)
    $owners = @($listeners | ForEach-Object { [int]$_.OwningProcess } | Sort-Object -Unique)
    Note ("port ${CdpPort} listeners: " + ($addresses -join ',') + ' owners: ' + ($owners -join ','))
    if ($listeners.Count -eq 0) { $problems.Add("nothing listens on port $CdpPort") }
    if (@($addresses | Where-Object { $_ -ne '127.0.0.1' }).Count -gt 0) { $problems.Add("port $CdpPort listens on non-loopback: $($addresses -join ',')") }
    if ($owners.Count -gt 0 -and $owners -notcontains $rootPid) { $problems.Add("port $CdpPort is not owned by the browser root $rootPid") }
    $rootLine = (Get-CimInstance Win32_Process -Filter "ProcessId=$rootPid").CommandLine
    $profileLines = @(Get-ProfileProcesses -ProfileDir $profileDir | ForEach-Object { $_.CommandLine })
    if ($rootLine -notmatch '--kiosk') { $problems.Add('browser root command line lacks --kiosk') }
    if (@($profileLines | Where-Object { $_ -match '--remote-allow-origins' }).Count -gt 0) { $problems.Add('a browser command line contains --remote-allow-origins') }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'browser'; listenAddresses = $addresses; listenOwners = $owners; rootPid = $rootPid; rootCommandLine = $rootLine })
    Write-StepResult -Id '2' -Result (Get-StepPartResult -Id '2') -Ledger $stepLedger

    # Step 3. Story 6.6: F5 in the foreground Edge reloads the page; the new document runs a fresh PageRuntime and says hello again.
    Start-StepPart -Id '3'
    Start-Sleep -Seconds 3
    $hellosBefore = @(Get-RunEntries -ProcessId $app.Id -Msg 'pageHello').Count
    $edgeOnTop = $native::GetForegroundWindow() -eq $window
    $reloaded = $false
    if (-not $edgeOnTop) { $problems.Add('Edge window is not foreground before F5') }
    else {
        Note ("injected F5 (pageHello before: {0})" -f $hellosBefore)
        Send-Key -Vk 0x74
        $reloaded = Wait-For -Seconds 15 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'pageHello').Count -gt $hellosBefore }
    }
    $hellosAfter = @(Get-RunEntries -ProcessId $app.Id -Msg 'pageHello')
    $newHellos = @($hellosAfter | Select-Object -Skip $hellosBefore)
    foreach ($hello in $newHellos) {
        Note ('pageHello after F5 ' + ($hello.data | ConvertTo-Json -Compress))
        if ($hello.data.webdriver -ne $false) { $problems.Add("pageHello after F5 webdriver=$($hello.data.webdriver), expected false") }
    }
    if ($edgeOnTop -and -not $reloaded) { $problems.Add('no new pageHello within 15s after F5') }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'reload'; key = 'F5'; edgeOnTop = $edgeOnTop; pageHelloBefore = $hellosBefore; pageHelloAfter = $hellosAfter.Count; newPageHello = @($newHellos | ForEach-Object { $_.data }) })
    Write-StepResult -Id '3' -Result (Get-StepPartResult -Id '3') -Ledger $stepLedger

    # Step 4. Home: shell on top, Edge minimized but visible (never SW_HIDE).
    Start-StepPart -Id '4'
    Note 'injected Home'
    Send-Key -Vk 0x24 -Extended $true
    $shellOnTop = Wait-For -Seconds 10 -Condition { (Get-ForegroundPid).pid -eq $app.Id }
    [void](Wait-For -Seconds 5 -Condition { $native::IsIconic($window) })
    Start-Sleep -Seconds 2
    $afterHome = Save-Evidence -PassThru -Stage 'after-home' -Window $window
    Note ("after Home: foreground pid={0} (MediaStation {1}) iconic={2} visible={3}" -f $afterHome.foreground.pid, $app.Id, $afterHome.iconic, $afterHome.visible)
    if (-not $shellOnTop -or $afterHome.foreground.pid -ne $app.Id) { $problems.Add('shell is not foreground after Home') }
    if (-not ($afterHome.iconic -and $afterHome.visible)) { $problems.Add('Edge window is not minimized and visible after Home') }
    Write-StepResult -Id '4' -Result (Get-StepPartResult -Id '4') -Ledger $stepLedger

    # Step 5. Re-entry through the tile: the same window comes back on top with the geometry it had after the start, every time.
    Start-StepPart -Id '5'
    for ($cycle = 1; $cycle -le 3; $cycle++) {
        $label = "re-entry $cycle"
        $activateBefore = @(Get-RunEntries -ProcessId $app.Id -Msg 'windowCommand' | Where-Object { $_.data.type -eq 'ActivateWindow' }).Count
        Set-Front -Handle $shell
        Start-Sleep -Milliseconds 800
        Send-Key -Vk 0x0D
        $activated = Wait-For -Seconds 10 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'windowCommand' | Where-Object { $_.data.type -eq 'ActivateWindow' }).Count -gt $activateBefore }
        $back = Wait-For -Seconds 10 -Condition { $native::GetForegroundWindow() -eq $window -and -not $native::IsIconic($window) }
        Start-Sleep -Seconds 2
        $entry = Save-Evidence -PassThru -Stage 're-entry' -Shot "re-entry-$cycle" -Window $window -Extra @{ cycle = $cycle }
        Note ("{0}: OK -> logged={1} onTop={2} covers={3} iconic={4}" -f $label, $activated, $back, $entry.geometry.coversMonitor, $entry.iconic)
        if (-not $activated) { $problems.Add("${label}: no ActivateWindow in the log") }
        if (-not $back -or $native::GetForegroundWindow() -ne $window -or $entry.iconic) { $problems.Add("${label}: Edge window is not foreground and restored") }
        if (-not $entry.geometry.coversMonitor) { $problems.Add("${label}: Edge window does not cover its monitor") }
        foreach ($edge in @('left', 'top', 'right', 'bottom', 'monitorLeft', 'monitorTop', 'monitorRight', 'monitorBottom')) {
            if ($entry.geometry[$edge] -ne $start.geometry[$edge]) { $problems.Add("${label}: geometry $edge is $($entry.geometry[$edge]), after start it was $($start.geometry[$edge])") }
        }

        Send-Key -Vk 0x24 -Extended $true
        $hidden = Wait-For -Seconds 10 -Condition { $native::IsIconic($window) -and (Get-ForegroundPid).pid -eq $app.Id }
        Start-Sleep -Seconds 1
        Note ("{0}: Home -> shellOnTop+iconic={1} iconic={2} visible={3}" -f $label, $hidden, $native::IsIconic($window), $native::IsWindowVisible($window))
        if (-not $hidden) { $problems.Add("${label}: shell not foreground with the Edge window minimized after Home") }
        if (-not ($native::IsIconic($window) -and $native::IsWindowVisible($window))) { $problems.Add("${label}: Edge window is not minimized and visible after Home") }
    }
    Write-StepResult -Id '5' -Result (Get-StepPartResult -Id '5') -Ledger $stepLedger

    # Step log: no warn/error in the whole run except the allowed one, and no processExited.
    Start-StepPart -Id 'log'
    $entries = @(Get-RunEntries -ProcessId $app.Id)
    $badLevel = @($entries | Where-Object { $_.level -in @('warn', 'error') -and $allowedWarnings -notcontains $_.msg })
    foreach ($entry in $badLevel) { $problems.Add("log $($entry.level): $($entry.msg) $($entry.data | ConvertTo-Json -Compress -Depth 4)") }
    $exited = @($entries | Where-Object { $_.msg -eq 'processExited' }).Count
    if ($exited -ne 0) { $problems.Add("processExited x$exited, expected 0") }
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

Write-Host "PASS: BrowserHost starts Edge in kiosk with loopback CDP, the bundled PageRuntime says hello (webdriver=false) and again after F5, Home minimizes without SW_HIDE. Category: $Category." -ForegroundColor Green
