<#
.SYNOPSIS
    Story 6.4 check: BrowserHost logs the browser version and tells its start errors apart (AD-13), live on this machine.

.DESCRIPTION
    Uses a throwaway web tile `browserhost-check` (service `-Service`, default netflix; cdpPort 9237) with its own profile
    `profiles\browserhost-check`, deleted before and after the run (never `profiles\netflix`). The real `apps.json` is
    copied and put back in `finally`. MediaStation is started with `__COMPAT_LAYER=DetectorsAppHealth`, so every run
    proves that BrowserHost strips it from Edge (otherwise Edge relaunches itself and the launched root exits at once);
    the variable is removed from the script's own environment right after, so the Edge started in D runs without it.

    Each scenario starts the published MediaStation (harness off), injects OK on the shell, asserts the log, then closes
    MediaStation and the profile's browser tree:
      A   `Last Version` = 155.0.4283.45: `browserVersionChanged {from 155.0.4283.45, to <exe FileVersion>}` before
          `appLaunch`, `cdpConnected.browserVersion` = to, no `browserVersionMismatch`, `pageHello`, no `processExited`
          and the `appWindowAttached` rootPid still alive (A, A2 and B alike); screenshot.
      A2  rerun on the same profile: `browserVersion` with version = previous and no change entry.
      B   `Last Version` = garbage: `browserVersion.previous` = unknown, no change entry.
      C   a TcpListener on 127.0.0.1:9237: `browserStartFailed {portInUse}`, `commandFailed {PortInUse}`, no `appLaunch`,
          no browser on the profile.
      D   an Edge started by this script on the profile after the startup probe logged `probeExisting {notRunning}`
          (an Edge already there at startup is adopted since story 6.5): `browserStartFailed {profileInUse}`,
          `commandFailed {ProfileInUse}`, no `appLaunch`, the profile's browser processes unchanged.
      E   `devtools.remote_debugging.allowed=false` in the profile's `Local State`: `appWindowAttached`, then
          (>= cdpConnectTimeout after `appLaunch`) `cdpUnavailable` with `browserVersion` and `commandFailed
          {CdpUnavailable}`, no `processExited`; the Edge root alive, its window IsIconic and IsWindowVisible, the shell
          foreground and `audioRuleApplied {rootPid, muted: true}`; screenshot.
    Evidence (`measurements.jsonl`, screenshots) goes to `logs\browserhost-errors-evidence-<ts>`. Exit code 0 = PASS, 1 = FAIL, 2 = could not run (MediaStation.exe, a publish asset or msedge.exe missing; foreground.lock still held, MediaStation already running, or the CDP port already listening; DW-185, DW-258).

    Steps (AD-22): `$Steps` is `A`, `A2`, `B`, `C`, `D` and `E` (the scenarios above; each scenario checks its own log, so there is no `log` step), then `cleanup` (the end of the run (the final `finally` block): a problem that the block adds gives this step FAIL and changes no other step).
    The run prints one `STEP <id> PASS|FAIL|COULD-NOT-RUN` line for each step, before the `Evidence:` line and the `FAIL (<n> problems)` or
    `PASS:` line. The problem "Edge did not write Last Version" belongs to `A2`. A run that ends early prints the lines it lacks: the step at
    work gets FAIL (after `run aborted`), and so does each other step (no reason is known), except `cleanup` when the run reached the final `finally` block (it then has its own result). A run that could not run prints a line for each step before the `VERDICT could not run` line (COULD-NOT-RUN with the reason `lock` while foreground.lock is held, `busy` when MediaStation or a port is in use, else FAIL). tools/coverage-map.json has an item for each step.

.PARAMETER Service
    The `service` of the generated tile (default `netflix`); the published `page\drivers\<service>\manifest.json` must
    exist. The e2e suite (`check-browserhost-e2e.ps1`) passes its test-only sample driver here.

.PARAMETER EvidenceDir
    The evidence folder (default `logs\browserhost-errors-evidence-<ts>`).

.PARAMETER LockWaitMinutes
    How long to wait for foreground.lock of the pause measurement before the first scenario (default 240); a lock
    still held then stops the run with "VERDICT could not run", exit 2 (AGENTS.md, DW-143).

.PARAMETER EdgeRoots
    The folders searched for `Microsoft\Edge\Application\msedge.exe` (default: Program Files (x86), Program Files and
    LOCALAPPDATA). Internal: -SelfTest points it at an empty folder.

.PARAMETER SelfTest
    Runs this script as a child for each missing prerequisite (no MediaStation.exe, no page\runtime.js, no driver manifest,
    no msedge.exe) in a temp folder and checks exit 2 and the `VERDICT could not run` line (DW-258). For each of these runs a second case,
    `steps: <the same name>`, checks that the output of the child has exactly one `STEP <id> FAIL` line for each step, in the
    order of `$Steps` and before the `VERDICT` line (AD-22). Each case prints one `CASE PASS|FAIL <case>` line (Write-CaseResult).
    It starts no app and no browser, and exits 0 when every case passes.

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-errors.ps1

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-errors.ps1 -SelfTest
#>
param(
    [string]$MediaStation = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [ValidateRange(10, 120)][int]$HelloSeconds = 45,
    [string]$Service = 'netflix',
    [string]$EvidenceDir = '',
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240,
    [string[]]$EdgeRoots = @(${env:ProgramFiles(x86)}, $env:ProgramFiles, $env:LOCALAPPDATA),
    [switch]$SelfTest,
    [switch]$Manual
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking

# The steps of the live run, in order (AD-22): the run prints one STEP line for each, and tools/coverage-map.json has an item for each.
$Steps = @('A', 'A2', 'B', 'C', 'D', 'E', 'cleanup')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }

Set-ChecksPSModulePath

$AppId = 'browserhost-check'
$CdpPort = 9237
$CompatLayer = 'DetectorsAppHealth'

if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $repoRoot = Split-Path -Parent $PSScriptRoot
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
}

if (-not ('BrowserErrors.Native' -as [type])) {
    Add-Type -Namespace BrowserErrors -Name Native -MemberDefinition @'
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

$native = [BrowserErrors.Native]
$problems = New-Object System.Collections.Generic.List[string]
$stepRecord = New-StepRecord -Problems $problems
$baseAllowed = @('appIconMissing')
$profilesRoot = Join-Path $env:LOCALAPPDATA 'MediaStation\profiles'
$profileDir = Join-Path $profilesRoot $AppId
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('browserhost-errors-evidence-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')) } else { $EvidenceDir }
$evidenceJsonl = Join-Path $evidenceDir 'measurements.jsonl'
$lockPath = Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'
Set-CheckContext -LogsDir $LogsDir -EvidenceDir $evidenceDir -EvidenceJsonl $evidenceJsonl -LockPath $lockPath -LockWaitMinutes $LockWaitMinutes `
    -OnProblem { param($Message) $problems.Add($Message) } -Foreground { Get-ForegroundPid } -Geometry { param($Window) Get-Geometry -Window $Window } -ProfileProcesses { Get-ProfileProcesses -ProfileDir $profileDir }
$configDir = Join-Path $env:LOCALAPPDATA 'MediaStation\config'
$appsPath = Join-Path $configDir 'apps.json'
$backupPath = $appsPath + '.restore-bak'
$utf8 = New-Object System.Text.UTF8Encoding $false

# Guard: this script only ever touches its own throwaway profile.
if ($AppId -eq 'netflix' -or (Split-Path -Leaf $profileDir) -ne 'browserhost-check') { throw "Refusing to use profile $profileDir." }

function Problem { param([string]$Scenario, [string]$Message) $problems.Add("${Scenario}: $Message"); Note "  PROBLEM ${Scenario}: $Message" }

function Get-Ts {
    param([object]$Entry)
    if ($Entry.ts -is [DateTime]) { return [DateTimeOffset]::new([DateTime]::SpecifyKind($Entry.ts, 'Utc')) }
    return [DateTimeOffset]::Parse([string]$Entry.ts, [Globalization.CultureInfo]::InvariantCulture)
}

function Index-Of {
    param([object[]]$Entries, [string]$Msg)
    for ($i = 0; $i -lt $Entries.Count; $i++) { if ($Entries[$i].msg -eq $Msg) { return $i } }
    return -1
}

function Get-ForegroundPid {
    $window = $native::GetForegroundWindow()
    [uint32]$owner = 0
    [void]$native::GetWindowThreadProcessId($window, [ref]$owner)
    return [ordered]@{ hwnd = $window.ToInt64(); pid = [int]$owner }
}

function Get-Geometry {
    param([IntPtr]$Window)
    $rect = New-Object BrowserErrors.Native+RECT
    if (-not $native::IsWindow($Window) -or -not $native::GetWindowRect($Window, [ref]$rect)) { return $null }
    $monitor = $native::MonitorFromWindow($Window, 2)
    $info = New-Object BrowserErrors.Native+MONITORINFO
    $info.cbSize = [Runtime.InteropServices.Marshal]::SizeOf($info)
    if (-not $native::GetMonitorInfo($monitor, [ref]$info)) { return $null }
    $covers = ($rect.left -le $info.rcMonitor.left -and $rect.top -le $info.rcMonitor.top -and
        $rect.right -ge $info.rcMonitor.right -and $rect.bottom -ge $info.rcMonitor.bottom)
    return [ordered]@{ hwnd = $Window.ToInt64(); left = $rect.left; top = $rect.top; right = $rect.right; bottom = $rect.bottom; coversMonitor = $covers }
}

function Remove-TestProfile {
    Stop-Profile
    if (Test-Path -LiteralPath $profileDir) {
        [void](Wait-For -Seconds 10 -Condition { Remove-Item -LiteralPath $profileDir -Recurse -Force -ErrorAction SilentlyContinue; -not (Test-Path -LiteralPath $profileDir) })
        if (Test-Path -LiteralPath $profileDir) { throw "Could not delete $profileDir." }
    }
}

function Test-LockHeld {
    $lock = Join-Path $profileDir 'lockfile'
    try { $fs = [System.IO.File]::Open($lock, 'Open', 'Write', 'ReadWrite, Delete'); $fs.Dispose(); return $false }
    catch [System.IO.FileNotFoundException] { return $false }
    catch [System.IO.DirectoryNotFoundException] { return $false }
    catch { return $true }
}

function Get-FileVersionText {
    param([string]$Path)
    $info = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($Path)
    return '{0}.{1}.{2}.{3}' -f $info.FileMajorPart, $info.FileMinorPart, $info.FileBuildPart, $info.FilePrivatePart
}

function Write-TextFile {
    param([string]$Path, [string]$Text)
    [void](New-Item -ItemType Directory -Path (Split-Path -Parent $Path) -Force)
    [System.IO.File]::WriteAllText($Path, $Text, $utf8)
}

function Start-Run {
    # Only MediaStation gets the compat layer: the launcher must strip it before starting Edge.
    $env:__COMPAT_LAYER = $CompatLayer
    try { $app = Start-Process -FilePath $MediaStation -PassThru }
    finally { Invoke-RunCleanup -Actions @({ Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue }) }
    Note ("MediaStation pid {0} (__COMPAT_LAYER={1})" -f $app.Id, $CompatLayer)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'mediastation-start'; pid = $app.Id; compatLayerGivenToMediaStation = $CompatLayer })
    if (-not (Wait-For -Seconds 30 -Condition { $app.Refresh(); $app.MainWindowHandle -ne 0 })) { throw 'MediaStation window did not appear within 30s.' }
    if (-not (Wait-For -Seconds 30 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'snapshotPublished').Count -ge 1 })) { throw 'No snapshotPublished within 30s.' }
    if (@(Get-RunEntries -ProcessId $app.Id -Msg 'browserHostEnabled').Count -ne 1) { throw 'No browserHostEnabled entry: BrowserHost is not wired.' }
    if (@(Get-RunEntries -ProcessId $app.Id -Msg 'devHarnessEnabled').Count -ne 0) { throw 'The dev harness is enabled.' }
    return $app
}

function Get-ShellHandle {
    param($App)
    $shell = [IntPtr]$App.MainWindowHandle
    $managed = @(Get-RunEntries -ProcessId $App.Id -Msg 'managedShell') | Select-Object -Last 1
    if ($null -ne $managed) { $shell = [IntPtr]([int64]$managed.data.hwnd) }
    return $shell
}

function Send-Ok {
    param($App)
    Start-Sleep -Seconds 2
    Set-Front -Handle (Get-ShellHandle -App $App)
    Start-Sleep -Milliseconds 800
    Note 'injected OK'
    Send-Key -Vk 0x0D
}

function Stop-Run {
    param($App)
    if ($null -ne $App) {
        [void]$App.CloseMainWindow()
        if (-not $App.WaitForExit(8000)) { Stop-Process -Id $App.Id -Force -ErrorAction SilentlyContinue }
    }
    Stop-Profile
}

function Assert-Levels {
    param([string]$Scenario, [object[]]$Entries, [string[]]$Allowed, [switch]$AllowFailedState)
    $all = $baseAllowed + $Allowed
    foreach ($entry in @($Entries | Where-Object { $_.level -in @('warn', 'error') -and $all -notcontains $_.msg -and -not ($AllowFailedState -and (Test-FailedStateEntry -Entry $_)) })) {
        Problem $Scenario ("unexpected log {0}: {1} {2}" -f $entry.level, $entry.msg, ($entry.data | ConvertTo-Json -Compress -Depth 4))
    }
}

function Wait-Log {
    param($App, [string]$Msg, [int]$Seconds)
    return Wait-For -Seconds $Seconds -Condition { @(Get-RunEntries -ProcessId $App.Id -Msg $Msg).Count -ge 1 }
}

# Scenarios A, A2, B: a normal start whose version entries are checked against the exe's FileVersion.
function Invoke-VersionScenario {
    param([string]$Scenario, [string]$LastVersion, [string]$ExpectPrevious, [bool]$ExpectChanged, [bool]$Screenshot)
    Note "=== $Scenario ==="
    # Empty = keep whatever the previous run's browser wrote (A2).
    if (-not [string]::IsNullOrEmpty($LastVersion)) { Write-TextFile -Path (Join-Path $profileDir 'Last Version') -Text $LastVersion }
    $app = $null
    try {
        $app = Start-Run
        Send-Ok -App $app
        if (-not (Wait-Log -App $app -Msg 'appWindowAttached' -Seconds 30)) { Problem $Scenario 'no appWindowAttached within 30s'; return }
        if (-not (Wait-Log -App $app -Msg 'cdpConnected' -Seconds 20)) { Problem $Scenario 'no cdpConnected within 20s' }
        if (-not (Wait-Log -App $app -Msg 'pageHello' -Seconds $HelloSeconds)) { Problem $Scenario "no pageHello within ${HelloSeconds}s" }

        $entries = @(Get-RunEntries -ProcessId $app.Id)
        $launch = $entries | Where-Object { $_.msg -eq 'appLaunch' } | Select-Object -First 1
        $version = $entries | Where-Object { $_.msg -eq 'browserVersion' } | Select-Object -First 1
        $changed = @($entries | Where-Object { $_.msg -eq 'browserVersionChanged' })
        $connected = $entries | Where-Object { $_.msg -eq 'cdpConnected' } | Select-Object -First 1
        $mismatch = @($entries | Where-Object { $_.msg -eq 'browserVersionMismatch' })
        if ($null -eq $launch -or $null -eq $version) { Problem $Scenario 'missing appLaunch or browserVersion'; return }

        $exe = if ($launch.data.commandLine -match '^"([^"]+)"') { $Matches[1] } else { '' }
        $exeVersion = Get-FileVersionText -Path $exe
        Note ("browserVersion {0}; exe {1} FileVersion {2}" -f ($version.data | ConvertTo-Json -Compress), $exe, $exeVersion)
        if ($version.data.version -ne $exeVersion) { Problem $Scenario "browserVersion.version=$($version.data.version), exe FileVersion $exeVersion" }
        if ($version.data.previous -ne $ExpectPrevious) { Problem $Scenario "browserVersion.previous=$($version.data.previous), expected $ExpectPrevious" }
        if ((Index-Of $entries 'browserVersion') -gt (Index-Of $entries 'appLaunch')) { Problem $Scenario 'browserVersion is not before appLaunch' }
        if ($ExpectChanged) {
            if ($changed.Count -ne 1) { Problem $Scenario "browserVersionChanged x$($changed.Count), expected 1" }
            else {
                Note ('browserVersionChanged ' + ($changed[0].data | ConvertTo-Json -Compress))
                if ($changed[0].data.from -ne $LastVersion) { Problem $Scenario "browserVersionChanged.from=$($changed[0].data.from)" }
                if ($changed[0].data.to -ne $exeVersion) { Problem $Scenario "browserVersionChanged.to=$($changed[0].data.to), exe FileVersion $exeVersion" }
                if ((Index-Of $entries 'browserVersionChanged') -gt (Index-Of $entries 'appLaunch')) { Problem $Scenario 'browserVersionChanged is not before appLaunch' }
            }
        }
        elseif ($changed.Count -ne 0) { Problem $Scenario "unexpected browserVersionChanged $($changed[0].data | ConvertTo-Json -Compress)" }
        if ($null -ne $connected) {
            Note ('cdpConnected browserVersion=' + $connected.data.browserVersion)
            if ($connected.data.browserVersion -ne $exeVersion) { Problem $Scenario "cdpConnected.browserVersion=$($connected.data.browserVersion), expected $exeVersion" }
        }
        if ($mismatch.Count -ne 0) { Problem $Scenario 'browserVersionMismatch logged' }

        # MediaStation runs with __COMPAT_LAYER: an unstripped Edge would relaunch itself and the root would exit.
        $attachedEntry = $entries | Where-Object { $_.msg -eq 'appWindowAttached' } | Select-Object -First 1
        $rootPid = if ($null -ne $attachedEntry) { [int]$attachedEntry.data.rootPid } else { 0 }
        $rootAlive = $rootPid -gt 0 -and $null -ne (Get-Process -Id $rootPid -ErrorAction SilentlyContinue)
        $exitedCount = @($entries | Where-Object { $_.msg -eq 'processExited' }).Count
        Note ("rootPid {0} alive={1}, processExited x{2}" -f $rootPid, $rootAlive, $exitedCount)
        if (-not $rootAlive) { Problem $Scenario "Edge root $rootPid from appWindowAttached is not alive" }
        if ($exitedCount -ne 0) { Problem $Scenario "processExited x$exitedCount, expected 0" }

        $record = [ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Scenario; lastVersionWritten = $LastVersion; exe = $exe; exeFileVersion = $exeVersion; browserVersion = $version.data; browserVersionChanged = @($changed | ForEach-Object { $_.data }); cdpConnected = $connected.data; rootPid = $rootPid; rootAlive = $rootAlive; processExited = $exitedCount; compatLayerGivenToMediaStation = $CompatLayer; pageHello = @($entries | Where-Object { $_.msg -eq 'pageHello' } | ForEach-Object { $_.data }) }
        Add-Jsonl -Record $record

        if ($Screenshot) {
            $attached = $entries | Where-Object { $_.msg -eq 'appWindowAttached' } | Select-Object -First 1
            $window = [IntPtr]([int64]$attached.data.hwnd)
            [void](Wait-For -Seconds 10 -Condition { $native::GetForegroundWindow() -eq $window })
            Start-Sleep -Seconds 2
            $shot = Save-Evidence -PassThru -Stage "$Scenario-after-start" -Window $window
            Note ("after start: foreground pid={0} covers={1} iconic={2}" -f $shot.foreground.pid, $shot.geometry.coversMonitor, $shot.iconic)
            if ($null -eq $shot.geometry -or -not $shot.geometry.coversMonitor) { Problem $Scenario 'Edge window does not cover its monitor' }
        }

        Assert-Levels -Scenario $Scenario -Entries @(Get-RunEntries -ProcessId $app.Id) -Allowed @()
    }
    finally { Invoke-RunCleanup -Actions @({ Stop-Run -App $app }) }
}

# Scenarios C and D: a held resource gives a distinguishable CommandFailed and nothing is launched.
function Invoke-HeldScenario {
    param([string]$Scenario, [string]$Reason, [string]$ErrorCode, [scriptblock]$ProcessSnapshot, [scriptblock]$AfterProbe = $null)
    $app = $null
    try {
        $app = Start-Run
        # Story 6.5: the startup probe adopts a live browser on the profile, so a held profile is set up only after
        # the probe found nothing; the scenario then checks the start path's own ProfileInUse.
        if (-not (Wait-Log -App $app -Msg 'probeExisting' -Seconds 20)) { Problem $Scenario 'no probeExisting within 20s'; return }
        $probe = @(Get-RunEntries -ProcessId $app.Id -Msg 'probeExisting')[0]
        if ($probe.data.outcome -ne 'notRunning') { Problem $Scenario "probeExisting outcome $($probe.data.outcome), expected notRunning" }
        if ($null -ne $AfterProbe) { & $AfterProbe }
        $before = & $ProcessSnapshot
        Send-Ok -App $app
        if (-not (Wait-Log -App $app -Msg 'commandFailed' -Seconds 20)) { Problem $Scenario 'no commandFailed within 20s'; return }
        Start-Sleep -Seconds 3
        $entries = @(Get-RunEntries -ProcessId $app.Id)
        $failed = @($entries | Where-Object { $_.msg -eq 'commandFailed' })
        $startFailed = @($entries | Where-Object { $_.msg -eq 'browserStartFailed' })
        foreach ($f in $startFailed) { Note ('browserStartFailed ' + ($f.data | ConvertTo-Json -Compress)) }
        foreach ($f in $failed) { Note ('commandFailed ' + ($f.data | ConvertTo-Json -Compress)) }
        if ($startFailed.Count -ne 1 -or $startFailed[0].data.reason -ne $Reason) { Problem $Scenario "expected one browserStartFailed {reason: $Reason}" }
        if ($failed.Count -ne 1 -or $failed[0].data.errorCode -cne $ErrorCode) { Problem $Scenario "expected one commandFailed {errorCode: $ErrorCode}" }
        foreach ($msg in @('appLaunch', 'browserVersion', 'appWindowAttached')) {
            if (@($entries | Where-Object { $_.msg -eq $msg }).Count -ne 0) { Problem $Scenario "unexpected $msg" }
        }
        $after = & $ProcessSnapshot
        Note ("profile processes before={0} after={1}" -f ($before -join ','), ($after -join ','))
        if (($before -join ',') -ne ($after -join ',')) { Problem $Scenario "profile processes changed: before [$($before -join ',')] after [$($after -join ',')]" }
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Scenario; browserStartFailed = @($startFailed | ForEach-Object { $_.data }); commandFailed = @($failed | ForEach-Object { $_.data }); profileProcessesBefore = $before; profileProcessesAfter = $after })
        Assert-Levels -Scenario $Scenario -Entries $entries -Allowed @('browserStartFailed', 'commandFailed') -AllowFailedState
    }
    finally { Invoke-RunCleanup -Actions @({ Stop-Run -App $app }) }
}

function Get-ProfilePids { return @(Get-ProfileProcesses -ProfileDir $profileDir | ForEach-Object { [int]$_.ProcessId } | Sort-Object) }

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
    $temp = Join-Path ([System.IO.Path]::GetTempPath()) ('check-browserhost-errors-selftest-' + [Guid]::NewGuid().ToString('N'))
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
        # A complete fake publish, no msedge.exe under -EdgeRoots: the run stops before the lock wait.
        Set-Content -LiteralPath (Join-Path $drivers 'manifest.json') -Value '{}'
        $failed += Invoke-Case 'no msedge.exe' $pubExe @('-EdgeRoots', (Join-Path $temp 'none')) 'msedge.exe not found'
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

# A missing prerequisite is "could not run" (exit 2), not a FAIL (DW-258); msedge.exe is looked for before the lock wait, as in check-browserhost-adopt.ps1.
if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun -Reason "MediaStation.exe not found: $MediaStation - publish Release first." -StepReason 'no-build' }
foreach ($asset in @('page\runtime.js', "page\drivers\$Service\manifest.json")) {
    if (-not (Test-Path -LiteralPath (Join-Path (Split-Path -Parent $MediaStation) $asset))) { Stop-CouldNotRun -Reason "the publish has no $asset next to MediaStation.exe." }
}
$edgeExe = @($EdgeRoots | Where-Object { $_ } | ForEach-Object { Join-Path $_ 'Microsoft\Edge\Application\msedge.exe' }) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if ($null -eq $edgeExe) { Stop-CouldNotRun -Reason 'msedge.exe not found.' -StepReason 'no-hardware:edge' }
# The pause measurement holds the foreground while foreground.lock is held (AGENTS.md, DW-143); the wait can be long,
# so the checks of what it may find running come after it.
$lockReason = Wait-ForegroundLock
if ($lockReason) { Stop-CouldNotRun -Reason $lockReason -StepReason 'lock' }
if (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun -Reason 'MediaStation is already running; close it and retry.' -StepReason 'busy' }
if (@(Get-NetTCPConnection -LocalPort $CdpPort -State Listen -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun -Reason "Port $CdpPort is already listening; free it and retry." -StepReason 'busy' }
if (Test-Path -LiteralPath $backupPath) { Move-Item -LiteralPath $backupPath -Destination $appsPath -Force }

$cdpConnectTimeout = 15
try {
    $settings = Get-Content -LiteralPath (Join-Path $configDir 'settings.json') -Raw | ConvertFrom-Json
    if ($null -ne $settings.cdpConnectTimeout) { $cdpConnectTimeout = [int]$settings.cdpConnectTimeout }
} catch { }

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$machine = [ordered]@{ computer = $env:COMPUTERNAME; board = (Get-CimInstance Win32_BaseBoard).Product; model = (Get-CimInstance Win32_ComputerSystem).Model; edge = $edgeExe; edgeFileVersion = (Get-FileVersionText -Path $edgeExe); cdpConnectTimeout = $cdpConnectTimeout; compatLayerInherited = [Environment]::GetEnvironmentVariable('__COMPAT_LAYER') }
Note ('machine ' + ($machine | ConvertTo-Json -Compress))
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'machine'; machine = $machine })

$tile = [ordered]@{ type = 'web'; id = $AppId; category = 'video'; title = 'BrowserHost check'; icon = 'netflix.png'; service = $Service; browser = 'edge'; cdpPort = $CdpPort }
$listener = $null
$foreignEdge = $null
try {
    Start-StepPart -Id 'A'
    Copy-Item -LiteralPath $appsPath -Destination $backupPath -Force
    Set-Content -LiteralPath $appsPath -Value (@{ apps = @($tile) } | ConvertTo-Json -Depth 5) -Encoding UTF8
    Remove-Item Env:\MEDIASTATION_DEV_HARNESS -ErrorAction SilentlyContinue
    # Start-Run sets it only for MediaStation; the script itself (and the Edge it starts in D) runs without it.
    Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue
    Remove-TestProfile

    Invoke-VersionScenario -Scenario 'A' -LastVersion '155.0.4283.45' -ExpectPrevious '155.0.4283.45' -ExpectChanged $true -Screenshot $true
    Write-StepResult -Id 'A' -Result (Get-StepPartResult -Id 'A') -Ledger $stepLedger
    Start-StepPart -Id 'A2'
    $written = if (Test-Path -LiteralPath (Join-Path $profileDir 'Last Version')) { (Get-Content -LiteralPath (Join-Path $profileDir 'Last Version') -Raw).Trim() } else { $null }
    Note "Last Version after A: $written"
    if ([string]::IsNullOrEmpty($written)) { Problem 'A2' 'Edge did not write Last Version in A' }
    Invoke-VersionScenario -Scenario 'A2' -LastVersion '' -ExpectPrevious $written -ExpectChanged $false -Screenshot $false
    Write-StepResult -Id 'A2' -Result (Get-StepPartResult -Id 'A2') -Ledger $stepLedger
    Start-StepPart -Id 'B'
    Invoke-VersionScenario -Scenario 'B' -LastVersion 'garbage' -ExpectPrevious 'unknown' -ExpectChanged $false -Screenshot $false
    Write-StepResult -Id 'B' -Result (Get-StepPartResult -Id 'B') -Ledger $stepLedger

    Start-StepPart -Id 'C'
    Note '=== C ==='
    $listener = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, $CdpPort)
    $listener.Start()
    Invoke-HeldScenario -Scenario 'C' -Reason 'portInUse' -ErrorCode 'portInUse' -ProcessSnapshot { Get-ProfilePids }
    $listener.Stop(); $listener = $null
    Write-StepResult -Id 'C' -Result (Get-StepPartResult -Id 'C') -Ledger $stepLedger

    Start-StepPart -Id 'D'
    Note '=== D ==='
    $startForeignEdge = {
        $script:foreignEdge = Start-Process -FilePath $edgeExe -ArgumentList @("--user-data-dir=`"$profileDir`"", '--no-first-run', '--no-default-browser-check', 'about:blank') -PassThru
        if (-not (Wait-For -Seconds 20 -Condition { Test-LockHeld })) { Problem 'D' 'the script-started Edge did not take the profile lockfile within 20s' }
        # Let the child set settle so the before/after comparison reflects BrowserHost, not Edge's own startup.
        $stable = Get-ProfilePids
        for ($i = 0; $i -lt 30; $i++) {
            Start-Sleep -Seconds 1
            $now = Get-ProfilePids
            if (($now -join ',') -eq ($stable -join ',') -and $i -ge 4) { break }
            $stable = $now
        }
        Note ("script Edge pid {0}, profile processes {1}" -f $script:foreignEdge.Id, ($stable -join ','))
    }
    Invoke-HeldScenario -Scenario 'D' -Reason 'profileInUse' -ErrorCode 'profileInUse' -ProcessSnapshot { Get-ProfilePids } -AfterProbe $startForeignEdge
    $foreignEdge = $null
    Write-StepResult -Id 'D' -Result (Get-StepPartResult -Id 'D') -Ledger $stepLedger

    Start-StepPart -Id 'E'
    Note '=== E ==='
    Remove-TestProfile
    Write-TextFile -Path (Join-Path $profileDir 'Local State') -Text '{"devtools":{"remote_debugging":{"allowed":false}}}'
    $app = $null
    try {
        $app = Start-Run
        Send-Ok -App $app
        if (-not (Wait-Log -App $app -Msg 'appWindowAttached' -Seconds 30)) { Problem 'E' 'no appWindowAttached within 30s' }
        if (-not (Wait-Log -App $app -Msg 'commandFailed' -Seconds ($cdpConnectTimeout + 20))) { Problem 'E' 'no commandFailed in time' }
        [void](Wait-Log -App $app -Msg 'audioRuleApplied' -Seconds 5)
        Start-Sleep -Seconds 2
        $entries = @(Get-RunEntries -ProcessId $app.Id)
        $launch = $entries | Where-Object { $_.msg -eq 'appLaunch' } | Select-Object -First 1
        $attached = $entries | Where-Object { $_.msg -eq 'appWindowAttached' } | Select-Object -First 1
        $unavailable = @($entries | Where-Object { $_.msg -eq 'cdpUnavailable' })
        $failed = @($entries | Where-Object { $_.msg -eq 'commandFailed' })
        $exited = @($entries | Where-Object { $_.msg -eq 'processExited' })
        $version = $entries | Where-Object { $_.msg -eq 'browserVersion' } | Select-Object -First 1
        if ($null -eq $launch -or $null -eq $attached) { throw 'E: missing appLaunch or appWindowAttached.' }
        $rootPid = [int]$attached.data.rootPid
        $window = [IntPtr]([int64]$attached.data.hwnd)
        $mutes = @($entries | Where-Object { $_.msg -eq 'audioRuleApplied' -and [int]$_.data.rootPid -eq $rootPid -and $_.data.muted -eq $true })

        if ($unavailable.Count -ne 1) { Problem 'E' "cdpUnavailable x$($unavailable.Count), expected 1" }
        else {
            Note ('cdpUnavailable ' + ($unavailable[0].data | ConvertTo-Json -Compress))
            $elapsed = ((Get-Ts $unavailable[0]) - (Get-Ts $launch)).TotalSeconds
            Note ("cdpUnavailable {0:N3}s after appLaunch (cdpConnectTimeout {1}s)" -f $elapsed, $cdpConnectTimeout)
            if ($elapsed -lt $cdpConnectTimeout - 0.5) { Problem 'E' "cdpUnavailable only ${elapsed}s after appLaunch" }
            if ([string]::IsNullOrEmpty([string]$unavailable[0].data.browserVersion) -or $unavailable[0].data.browserVersion -eq 'unknown') { Problem 'E' 'cdpUnavailable has no browserVersion' }
            elseif ($null -ne $version -and $unavailable[0].data.browserVersion -ne $version.data.version) { Problem 'E' "cdpUnavailable.browserVersion=$($unavailable[0].data.browserVersion), browserVersion.version=$($version.data.version)" }
            if ((Index-Of $entries 'appWindowAttached') -gt (Index-Of $entries 'cdpUnavailable')) { Problem 'E' 'appWindowAttached is not before cdpUnavailable' }
        }
        if ($failed.Count -ne 1 -or $failed[0].data.errorCode -cne 'cdpUnavailable') { Problem 'E' ('expected one commandFailed {errorCode: cdpUnavailable}, got ' + (@($failed | ForEach-Object { $_.data.errorCode }) -join ',')) }
        if ($exited.Count -ne 0) { Problem 'E' "processExited x$($exited.Count), expected 0" }
        if ($mutes.Count -lt 1) { Problem 'E' "no audioRuleApplied {rootPid: $rootPid, muted: true}" }

        $rootAlive = $null -ne (Get-Process -Id $rootPid -ErrorAction SilentlyContinue)
        [void](Wait-For -Seconds 5 -Condition { $native::IsIconic($window) })
        $shell = Save-Evidence -PassThru -Stage 'E-after-cdp-unavailable' -Window $window -Extra @{ rootPid = $rootPid; rootAlive = $rootAlive }
        Note ("after E: rootAlive={0} iconic={1} visible={2} foreground pid={3} (MediaStation {4})" -f $rootAlive, $shell.iconic, $shell.visible, $shell.foreground.pid, $app.Id)
        if (-not $rootAlive) { Problem 'E' "Edge root $rootPid is not alive" }
        if (-not ($shell.iconic -and $shell.visible)) { Problem 'E' 'Edge window is not IsIconic and IsWindowVisible' }
        if ($shell.foreground.pid -ne $app.Id) { Problem 'E' 'the shell is not foreground' }
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'E'; browserVersion = $version.data; cdpUnavailable = @($unavailable | ForEach-Object { $_.data }); commandFailed = @($failed | ForEach-Object { $_.data }); mutes = @($mutes | ForEach-Object { $_.data }); processExited = $exited.Count })
        Assert-Levels -Scenario 'E' -Entries $entries -Allowed @('cdpUnavailable', 'commandFailed') -AllowFailedState
    }
    finally { Invoke-RunCleanup -Actions @({ Stop-Run -App $app }) }
    Write-StepResult -Id 'E' -Result (Get-StepPartResult -Id 'E') -Ledger $stepLedger
}
catch {
    $problems.Add('run aborted: ' + $_.Exception.Message)
}
finally {
    # Step cleanup (AD-22) counts the problems of this block only.
    Add-StepBegin -Id 'cleanup'
    Invoke-RunCleanup -Actions @(
        {
            if ($null -ne $listener) { $listener.Stop() }
        },
        {
            if (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) { Get-Process -Name 'MediaStation' | Stop-Process -Force -ErrorAction SilentlyContinue }
        },
        {
            try { Remove-TestProfile } catch { $problems.Add('cleanup: ' + $_.Exception.Message) }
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

Write-Host 'PASS: version logged and confirmed (A, A2, B), PortInUse (C), ProfileInUse (D) and CdpUnavailable without ProcessExited (E).' -ForegroundColor Green
