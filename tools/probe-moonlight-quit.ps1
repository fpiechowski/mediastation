<#
.SYNOPSIS
    Diagnostic probe of DW-309 (ticket 10.13): what the real Moonlight client does after the host answers `quit`.

.DESCRIPTION
    Not a check and without a product verdict: it observes and classifies. The product (MoonlightHost) answers Zamknij with `Moonlight.exe quit <host>`;
    on the real client the host answers (`Quit response ... status_code="200"`) but the `quit` process and the `stream` client live to the 30 s limit.
    The probe runs two real sessions against the stream host and writes what happens, every 100 ms, to `quit-probe.jsonl`:

      run A  stream, 5 s after the SDL window `quit <host>`, no interference for 35 s.
      run B  the same, but the `quit` process is killed by its pid when its own log holds the host's answer (or after 5 s without an answer).

    The class (Get-QuitProbeClass) tells the fix which signal to use:
      exitsAlone            A: the `stream` client ends by itself before 30 s.
      windowGone            A: the SDL window disappears before 30 s while `stream` lives.
      waitsForQuit          B: `stream` ends within 5 s of the kill of `quit` that came after the host's answer.
      waitsForQuitNoAnswer  B: the same, but the answer was never seen in the log, so the kill came after 5 s.
      streamStays           none of the above: window and client stay.

    Only the sessions the probe started are ended: `WM_CLOSE` to the window (up to 5 s), then Stop-Process of the probe's own pids; no `taskkill`.
    Window titles are never recorded. Exit 0 when both runs happened, 2 when the probe could not run (reason printed).

.PARAMETER MoonlightHost
    The stream host (default `alder`).

.PARAMETER MoonlightApp
    The host's app (default `Desktop`).

.PARAMETER SunshinePort
    The port that decides whether the host answers (default 47989).

.PARAMETER EvidenceDir
    Where `quit-probe.jsonl`, `summary.json` and the client logs go (default: a new folder under %LOCALAPPDATA%\MediaStation\logs).

.PARAMETER LockWaitMinutes
    How long to wait for foreground.lock of the pause measurement (default 240).

.PARAMETER SelfTest
    Runs the pure functions on fabricated runs and exits; starts nothing.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-moonlight-quit.ps1
#>
param(
    [string]$MoonlightHost = 'alder',
    [string]$MoonlightApp = 'Desktop',
    [ValidateRange(1, 65535)][int]$SunshinePort = 47989,
    [string]$EvidenceDir = '',
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240,
    [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
Set-ChecksPSModulePath

$StreamClass = 'SDL_app'
$LimitMs = 30000
$ObserveMs = 35000
$NoAnswerKillMs = 5000
$EndWithinMs = 5000

# --- Pure functions, run by -SelfTest. ---

# The host's answer in the client log of `quit`: a `Quit response:` line whose status_code is 200 (the log shows it escaped, status_code=\"200\"; plain quotes and none are read too).
function Test-QuitAnswered {
    param([string[]]$Lines)
    foreach ($line in @($Lines)) {
        if ($line -match 'Quit response:' -and $line -match 'status_code=\\?"?200(?![0-9])') { return $true }
    }
    return $false
}

# The class of the two runs. Each run is an object with milliseconds from the start of `quit` (or $null when it did not happen within the observation):
# StreamEndedMs, WindowGoneMs, AnsweredMs, QuitKilledMs (run B only), QuitKilledAfterAnswer (bool).
function Get-QuitProbeClass {
    param($RunA, $RunB)
    if ($null -ne $RunA.StreamEndedMs -and $RunA.StreamEndedMs -lt $LimitMs) { return 'exitsAlone' }
    if ($null -ne $RunA.WindowGoneMs -and $RunA.WindowGoneMs -lt $LimitMs) { return 'windowGone' }
    if ($null -ne $RunB.QuitKilledMs -and $null -ne $RunB.StreamEndedMs -and ($RunB.StreamEndedMs - $RunB.QuitKilledMs) -le $EndWithinMs -and $RunB.StreamEndedMs -ge $RunB.QuitKilledMs) {
        if ($RunB.QuitKilledAfterAnswer) { return 'waitsForQuit' }
        return 'waitsForQuitNoAnswer'
    }
    return 'streamStays'
}

if ($SelfTest) {
    $failures = 0
    function Expect {
        param([string]$Name, $Actual, $Expected)
        if ($Actual -ne $Expected) { Write-Host "FAIL: $Name - got [$Actual], expected [$Expected]"; $script:failures++ } else { Write-Host "ok: $Name" }
    }
    $line200 = '00:00:01 - Qt Info: Quit response: "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<root status_code=\"200\"><cancel>1</cancel></root>"'
    Expect 'answer: escaped quotes' (Test-QuitAnswered -Lines @('x', $line200)) $true
    Expect 'answer: plain quotes' (Test-QuitAnswered -Lines @('Qt Info: Quit response: <root status_code="200"><cancel>1</cancel></root>')) $true
    Expect 'answer: no quotes' (Test-QuitAnswered -Lines @('Qt Info: Quit response: <root status_code=200>')) $true
    Expect 'answer: cancel 0 is still an answer' (Test-QuitAnswered -Lines @('Qt Info: Quit response: <root status_code="200"><cancel>0</cancel></root>')) $true
    Expect 'answer: 503' (Test-QuitAnswered -Lines @('Qt Info: Quit response: <root status_code="503">')) $false
    Expect 'answer: 2000 is not 200' (Test-QuitAnswered -Lines @('Qt Info: Quit response: <root status_code="2000">')) $false
    Expect 'answer: no response line' (Test-QuitAnswered -Lines @('Qt Info: Sent WoL packet', 'status_code="200"')) $false
    Expect 'answer: empty' (Test-QuitAnswered -Lines @()) $false
    $none = [pscustomobject]@{ StreamEndedMs = $null; WindowGoneMs = $null; AnsweredMs = 1000; QuitKilledMs = $null; QuitKilledAfterAnswer = $false }
    function Run { param($Ended = $null, $Gone = $null, $Killed = $null, $After = $false) return [pscustomobject]@{ StreamEndedMs = $Ended; WindowGoneMs = $Gone; AnsweredMs = 1000; QuitKilledMs = $Killed; QuitKilledAfterAnswer = $After } }
    Expect 'class: exitsAlone' (Get-QuitProbeClass -RunA (Run -Ended 2000 -Gone 1900) -RunB $none) 'exitsAlone'
    Expect 'class: windowGone' (Get-QuitProbeClass -RunA (Run -Gone 2000) -RunB $none) 'windowGone'
    Expect 'class: waitsForQuit' (Get-QuitProbeClass -RunA (Run) -RunB (Run -Ended 1300 -Killed 1100 -After $true)) 'waitsForQuit'
    Expect 'class: waitsForQuitNoAnswer' (Get-QuitProbeClass -RunA (Run) -RunB (Run -Ended 5400 -Killed 5000 -After $false)) 'waitsForQuitNoAnswer'
    Expect 'class: streamStays' (Get-QuitProbeClass -RunA (Run) -RunB (Run -Killed 1100 -After $true)) 'streamStays'
    Expect 'class: stream ended long after the kill stays' (Get-QuitProbeClass -RunA (Run) -RunB (Run -Ended 30500 -Killed 1100 -After $true)) 'streamStays'
    Expect 'class: window gone only at 31 s is not windowGone' (Get-QuitProbeClass -RunA (Run -Gone 31000) -RunB (Run)) 'streamStays'
    if ($failures -gt 0) { Write-Host "FAILED: $failures case(s)"; exit 1 }
    Write-Host 'All self-test cases passed.'
    exit 0
}

# --- The live probe. ---

if (-not ('MoonlightQuitProbe.Native' -as [type])) {
    Add-Type -Namespace MoonlightQuitProbe -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassNameW(IntPtr hWnd, System.Text.StringBuilder text, int maxCount);
[DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
public delegate bool EnumProc(IntPtr hWnd, IntPtr param);
[DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback, IntPtr param);
public static string ClassOf(IntPtr hWnd) {
    var text = new System.Text.StringBuilder(256);
    GetClassNameW(hWnd, text, 256);
    return text.ToString();
}
// Top-level windows of the given processes as "hwnd;class;visible;pid" (class and visibility only, no titles).
public static string[] WindowsOfPids(int[] pids) {
    var found = new System.Collections.Generic.List<string>();
    EnumWindows(delegate (IntPtr hWnd, IntPtr param) {
        uint owner;
        GetWindowThreadProcessId(hWnd, out owner);
        if (Array.IndexOf(pids, (int)owner) >= 0) found.Add(hWnd.ToInt64() + ";" + ClassOf(hWnd) + ";" + IsWindowVisible(hWnd) + ";" + owner);
        return true;
    }, IntPtr.Zero);
    return found.ToArray();
}
'@
}
$native = [MoonlightQuitProbe.Native]

$configDir = Join-Path $env:LOCALAPPDATA 'MediaStation\config'
$logsDir = Join-Path $env:LOCALAPPDATA 'MediaStation\logs'
if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { $EvidenceDir = Join-Path $logsDir ('moonlight-quit-probe-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')) }
$lockPath = Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'
Set-CheckContext -LogsDir $logsDir -EvidenceDir $EvidenceDir -EvidenceJsonl (Join-Path $EvidenceDir 'measurements.jsonl') -LockPath $lockPath -LockWaitMinutes $LockWaitMinutes `
    -OnProblem { param($Message) Write-Host "PROBLEM: $Message" } -Foreground { @{ hwnd = 0; pid = 0 } }

function Stop-Probe { param([string]$Reason) Write-Host "VERDICT could not run: $Reason"; exit 2 }

function Test-TcpPort {
    param([string]$HostName, [int]$Port)
    $client = New-Object System.Net.Sockets.TcpClient
    try { return ($client.ConnectAsync($HostName, $Port).Wait(2000) -and $client.Connected) }
    catch { return $false }
    finally { $client.Dispose() }
}

# The pid and its descendants (by parent pid), from one process list.
function Get-TreePids {
    param([int[]]$Roots)
    $all = @(Get-CimInstance Win32_Process -ErrorAction SilentlyContinue | Select-Object ProcessId, ParentProcessId)
    $tree = New-Object System.Collections.Generic.HashSet[int]
    foreach ($root in $Roots) { [void]$tree.Add($root) }
    $grew = $true
    while ($grew) {
        $grew = $false
        foreach ($p in $all) { if ($tree.Contains([int]$p.ParentProcessId) -and $tree.Add([int]$p.ProcessId)) { $grew = $true } }
    }
    return @($tree)
}

function Get-Foreground {
    $window = $native::GetForegroundWindow()
    [uint32]$owner = 0
    [void]$native::GetWindowThreadProcessId($window, [ref]$owner)
    return [ordered]@{ pid = [int]$owner; class = $(if ($window -eq [IntPtr]::Zero) { '' } else { $native::ClassOf($window) }) }
}

function Stop-OwnPids {
    param([int[]]$Pids)
    foreach ($id in @($Pids)) { Stop-Process -Id $id -Force -ErrorAction SilentlyContinue }
}

# The Moonlight client logs created from $SinceUtc on, newest first.
function Get-ClientLogsSince {
    param([DateTime]$SinceUtc)
    return @(Get-ChildItem -Path $env:TEMP -Filter 'Moonlight-*.log' -ErrorAction SilentlyContinue | Where-Object { $_.CreationTimeUtc -ge $SinceUtc.AddSeconds(-1) } | Sort-Object LastWriteTimeUtc -Descending)
}

function Read-LogLinesShared {
    param([string]$Path)
    try {
        $stream = [IO.File]::Open($Path, 'Open', 'Read', 'ReadWrite,Delete')
        try { $reader = New-Object IO.StreamReader($stream); return @($reader.ReadToEnd() -split "`r?`n") }
        finally { $stream.Dispose() }
    }
    catch { return @() }
}

function Write-ProbeEvent {
    param([string]$Run, [double]$Ms, [string]$Kind, $Data = @{})
    $record = [ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); run = $Run; ms = [math]::Round($Ms); kind = $Kind; data = $Data }
    Add-Content -LiteralPath $script:JsonlPath -Value ($record | ConvertTo-Json -Compress -Depth 5) -Encoding UTF8
    Write-Host ('  [{0}] {1,6} ms  {2}  {3}' -f $Run, [math]::Round($Ms), $Kind, ($Data | ConvertTo-Json -Compress -Depth 5))
}

# One session: stream, SDL window, 5 s, `quit`, 35 s of observation. -KillQuitOnAnswer is run B.
function Invoke-ProbeRun {
    param([string]$Run, [switch]$KillQuitOnAnswer)
    Write-Host "=== run $Run ==="
    $startedUtc = [DateTime]::UtcNow
    $stream = $null
    $quit = $null
    $ownPids = New-Object System.Collections.Generic.HashSet[int]
    $result = [ordered]@{ Run = $Run; StreamEndedMs = $null; WindowGoneMs = $null; AnsweredMs = $null; QuitKilledMs = $null; QuitKilledAfterAnswer = $false; QuitEndedMs = $null; QuitExitCode = $null; Window = $null; Skipped = '' }
    try {
        $stream = Start-Process -FilePath $script:ClientPath -ArgumentList @('stream', $MoonlightHost, $MoonlightApp, '--display-mode', 'borderless', '--mute-on-focus-loss') -PassThru
        [void]$ownPids.Add($stream.Id)
        Write-Host "  stream pid $($stream.Id)"
        $window = [IntPtr]::Zero
        $found = Wait-For -Seconds 45 -Condition {
            $stream.Refresh()
            if ($stream.HasExited) { return $true }
            $tree = Get-TreePids -Roots @($stream.Id)
            foreach ($id in $tree) { [void]$ownPids.Add($id) }
            foreach ($w in $native::WindowsOfPids([int[]]$tree)) {
                $parts = $w -split ';'
                if ($parts[1] -eq $StreamClass -and $parts[2] -eq 'True') { $script:Candidate = [IntPtr][int64]$parts[0]; return $true }
            }
            return $false
        }
        if ($stream.HasExited) { $result.Skipped = 'the stream client exited before its window appeared'; Write-Host "  $($result.Skipped)"; return [pscustomobject]$result }
        if (-not $found) { $result.Skipped = 'no visible SDL_app window within 45 s'; Write-Host "  $($result.Skipped)"; return [pscustomobject]$result }
        $window = $script:Candidate
        $result.Window = ('0x{0:X}' -f $window.ToInt64())
        Write-Host "  SDL window $($result.Window); 5 s settle"
        Start-Sleep -Seconds 5

        $clock = [Diagnostics.Stopwatch]::StartNew()
        $quitStartUtc = [DateTime]::UtcNow
        $quit = Start-Process -FilePath $script:ClientPath -ArgumentList @('quit', $MoonlightHost) -PassThru
        [void]$ownPids.Add($quit.Id)
        Write-ProbeEvent -Run $Run -Ms 0 -Kind 'quitStarted' -Data @{ quitPid = $quit.Id; streamPid = $stream.Id; windowIsWindow = [bool]$native::IsWindow($window) }

        $last = ''
        $treeAt = -1000
        $tree = @($stream.Id, $quit.Id)
        $quitLog = ''
        $quitKilled = $false
        $answered = $false
        while ($clock.ElapsedMilliseconds -lt $ObserveMs) {
            $ms = $clock.ElapsedMilliseconds
            if ($ms - $treeAt -ge 500) {
                $tree = @(Get-TreePids -Roots @($stream.Id, $quit.Id))
                foreach ($id in $tree) { [void]$ownPids.Add($id) }
                $treeAt = $ms
            }
            $stream.Refresh(); $quit.Refresh()
            $streamAlive = -not $stream.HasExited
            $quitAlive = -not $quit.HasExited
            $isWindow = [bool]$native::IsWindow($window)
            $visible = $isWindow -and [bool]$native::IsWindowVisible($window)
            if (-not $streamAlive -and $null -eq $result.StreamEndedMs) { $result.StreamEndedMs = $ms; Write-ProbeEvent -Run $Run -Ms $ms -Kind 'streamEnded' -Data @{ exitCode = $stream.ExitCode } }
            if (-not $quitAlive -and $null -eq $result.QuitEndedMs) {
                $result.QuitEndedMs = $ms; $result.QuitExitCode = $quit.ExitCode
                Write-ProbeEvent -Run $Run -Ms $ms -Kind 'quitEnded' -Data @{ exitCode = $quit.ExitCode; byProbe = $quitKilled }
            }
            if ((-not $isWindow -or -not $visible) -and $null -eq $result.WindowGoneMs) {
                # Two reads in a row, as the product will judge it (a single invisible read is not a disappearance).
                Start-Sleep -Milliseconds 100
                if (-not [bool]$native::IsWindow($window) -or -not [bool]$native::IsWindowVisible($window)) { $result.WindowGoneMs = $ms; Write-ProbeEvent -Run $Run -Ms $ms -Kind 'windowGone' -Data @{ isWindow = $isWindow; visible = $visible } }
            }
            if (-not $answered) {
                if ($quitLog.Length -eq 0) {
                    $logs = @(Get-ClientLogsSince -SinceUtc $quitStartUtc)
                    if ($logs.Count -gt 0) { $quitLog = $logs[0].FullName; Write-ProbeEvent -Run $Run -Ms $ms -Kind 'quitLog' -Data @{ file = $logs[0].Name } }
                }
                if ($quitLog.Length -gt 0 -and (Test-QuitAnswered -Lines (Read-LogLinesShared -Path $quitLog))) {
                    $answered = $true; $result.AnsweredMs = $ms
                    Write-ProbeEvent -Run $Run -Ms $ms -Kind 'hostAnswered' -Data @{ file = (Split-Path -Leaf $quitLog) }
                }
            }
            if ($KillQuitOnAnswer -and -not $quitKilled -and $quitAlive -and ($answered -or $ms -ge $NoAnswerKillMs)) {
                $quitKilled = $true
                $result.QuitKilledMs = $ms; $result.QuitKilledAfterAnswer = $answered
                $killPids = @(Get-TreePids -Roots @($quit.Id))
                Write-ProbeEvent -Run $Run -Ms $ms -Kind 'quitKilled' -Data @{ afterAnswer = $answered; pids = $killPids }
                Stop-OwnPids -Pids $killPids
            }
            $foreground = Get-Foreground
            $classes = @($native::WindowsOfPids([int[]]$tree) | ForEach-Object { $p = $_ -split ';'; '{0}{1}@{2}' -f $p[1], $(if ($p[2] -eq 'True') { '' } else { '(hidden)' }), $p[3] } | Sort-Object)
            $state = '{0}|{1}|{2}|{3}|{4}|{5}' -f $streamAlive, $quitAlive, $isWindow, $visible, ($classes -join ','), ('{0}:{1}' -f $foreground.pid, $foreground.class)
            if ($state -ne $last) {
                Write-ProbeEvent -Run $Run -Ms $ms -Kind 'state' -Data ([ordered]@{ streamAlive = $streamAlive; quitAlive = $quitAlive; isWindow = $isWindow; visible = $visible; windows = $classes; foreground = $foreground })
                $last = $state
            }
            # A session that has nothing left to show ends the observation early: the stream gone, `quit` gone and the answer seen or the kill done.
            if (-not $streamAlive -and -not $quitAlive -and $clock.ElapsedMilliseconds -gt 8000) { break }
            Start-Sleep -Milliseconds 100
        }
    }
    finally {
        # Only this run's own pids: the polite close of the window first, then Stop-Process.
        if ($null -ne $stream) {
            $stream.Refresh()
            if (-not $stream.HasExited -and $null -ne $script:Candidate -and $native::IsWindow($script:Candidate)) {
                [void]$native::PostMessageW($script:Candidate, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero)
                [void]$stream.WaitForExit(5000)
            }
        }
        Stop-OwnPids -Pids @($ownPids)
        Start-Sleep -Milliseconds 500
        $copied = @()
        foreach ($log in @(Get-ClientLogsSince -SinceUtc $startedUtc)) {
            $target = Join-Path $EvidenceDir ('run-{0}-{1}' -f $Run, $log.Name)
            Copy-Item -LiteralPath $log.FullName -Destination $target -Force -ErrorAction SilentlyContinue
            $copied += (Split-Path -Leaf $target)
        }
        Write-Host ('  client logs kept: {0}' -f ($copied -join ', '))
        $script:Candidate = $null
    }
    return [pscustomobject]$result
}

$lockReason = Wait-ForegroundLock
if ($lockReason) { Write-Host "VERDICT could not run: $lockReason"; exit 2 }
if (@(Get-Process -Name 'MediaStation', 'Moonlight', 'sdl-app-standin' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-Probe 'MediaStation, Moonlight or sdl-app-standin is already running; close it and retry.' }
$ClientPath = Get-MoonlightClientPath -ConfigDir $configDir
if (-not (Test-Path -LiteralPath $ClientPath)) { Stop-Probe "Moonlight.exe not found: $ClientPath" }
if (-not (Test-TcpPort -HostName $MoonlightHost -Port $SunshinePort)) { Stop-Probe "the host ${MoonlightHost}:$SunshinePort does not answer" }

[void](New-Item -ItemType Directory -Path $EvidenceDir -Force)
$JsonlPath = Join-Path $EvidenceDir 'quit-probe.jsonl'
$Candidate = $null
$machine = [ordered]@{ computer = $env:COMPUTERNAME; board = (Get-CimInstance Win32_BaseBoard).Product; model = (Get-CimInstance Win32_ComputerSystem).Model; client = $ClientPath; host = $MoonlightHost; app = $MoonlightApp }
Write-Host ('machine ' + ($machine | ConvertTo-Json -Compress))
Add-Content -LiteralPath $JsonlPath -Value (([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); kind = 'machine'; data = $machine } | ConvertTo-Json -Compress -Depth 4)) -Encoding UTF8

$runA = Invoke-ProbeRun -Run 'A'
Start-Sleep -Seconds 3
if (-not (Test-TcpPort -HostName $MoonlightHost -Port $SunshinePort)) { Stop-Probe "the host stopped answering after run A (evidence in $EvidenceDir)" }
$runB = Invoke-ProbeRun -Run 'B' -KillQuitOnAnswer

if ($runA.Skipped.Length -gt 0 -or $runB.Skipped.Length -gt 0) {
    Write-Host ("VERDICT could not run: run A [{0}], run B [{1}] (evidence in $EvidenceDir)" -f $runA.Skipped, $runB.Skipped)
    exit 2
}
$class = Get-QuitProbeClass -RunA $runA -RunB $runB
$summary = [ordered]@{ class = $class; runA = $runA; runB = $runB; evidence = $EvidenceDir }
Set-Content -LiteralPath (Join-Path $EvidenceDir 'summary.json') -Value ($summary | ConvertTo-Json -Depth 5) -Encoding UTF8
Write-Host ('SUMMARY ' + ($summary | ConvertTo-Json -Compress -Depth 5))
Write-Host "CLASS $class"
exit 0
